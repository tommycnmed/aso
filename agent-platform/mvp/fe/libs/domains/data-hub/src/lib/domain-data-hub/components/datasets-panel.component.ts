import { Component, computed, DestroyRef, inject, signal, TemplateRef, ViewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzDatePickerModule } from 'ng-zorro-antd/date-picker';
import { NzIconModule } from 'ng-zorro-antd/icon';
import { NzInputModule } from 'ng-zorro-antd/input';
import { NzMessageService } from 'ng-zorro-antd/message';
import { NzSelectModule } from 'ng-zorro-antd/select';
import { Subject, debounceTime, distinctUntilChanged, switchMap, catchError, of } from 'rxjs';
import { AuthService } from '@fe/core-auth';
import { departmentLabel } from '@fe/core-models';
import {
  DataTableColumn,
  DataTableComponent,
  DataTableSelectionChange,
  DataTableSort,
  StatusBadgeComponent,
} from '@fe/shared-ui';
import { getStatusMeta } from '@fe/shared-utils';
import { ConnectionApiService } from '../connection-api.service';
import { DataHubApiService, DatasetListParams } from '../data-hub-api.service';
import {
  Connection,
  Dataset,
  DatasetFacets,
  EXTERNAL_PUSH_CONNECTOR_TYPE,
  SyncRunResult,
  datasetKindLabel,
  sourceTypeLabel,
} from '../models';
import {
  AssignDepartmentsModalComponent,
  AssignDepartmentsTarget,
} from './assign-departments-modal.component';
import { BatchesDrawerComponent, BatchesDrawerTarget } from './batches-drawer.component';
import {
  BulkAssignDepartmentsModalComponent,
  BulkAssignTarget,
} from './bulk-assign-departments-modal.component';
import { RecordsDrawerComponent, RecordsDrawerTarget } from './records-drawer.component';

interface DatasetRow extends Record<string, unknown> {
  id: string;
  name: string;
  code: string;
  kindLabel: string;
  rowCount: number;
  lastSyncedAt?: string;
  lastSyncStatus: string;
  departmentSummary: string;
  departmentCodes: string[];
  connected: boolean;
  isPushSource: boolean;
}

interface SourceItem {
  id: string;
  name: string;
  typeLabel: string;
  icon: string;
  hasToken: boolean;
  isPush: boolean;
  datasetCount: number;
}

interface FilterOption {
  value: string;
  label: string;
}

type SortKey = NonNullable<DatasetListParams['sortBy']>;
const SORTABLE_KEYS: SortKey[] = ['name', 'rowCount', 'lastSyncedAt'];

@Component({
  selector: 'fe-data-hub-datasets-panel',
  standalone: true,
  imports: [
    FormsModule,
    NzButtonModule,
    NzDatePickerModule,
    NzIconModule,
    NzInputModule,
    NzSelectModule,
    DataTableComponent,
    StatusBadgeComponent,
    AssignDepartmentsModalComponent,
    BatchesDrawerComponent,
    BulkAssignDepartmentsModalComponent,
    RecordsDrawerComponent,
  ],
  templateUrl: './datasets-panel.component.html',
  styleUrl: './datasets-panel.component.scss',
})
export class DatasetsPanelComponent {
  private readonly api = inject(ConnectionApiService);
  private readonly hubApi = inject(DataHubApiService);
  private readonly auth = inject(AuthService);
  private readonly message = inject(NzMessageService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly canAssign = this.auth.hasRole('tenant_admin');

  protected readonly recordsTarget = signal<RecordsDrawerTarget | null>(null);
  protected readonly assignTarget = signal<AssignDepartmentsTarget | null>(null);
  protected readonly batchesTarget = signal<BatchesDrawerTarget | null>(null);
  protected readonly bulkAssignTarget = signal<BulkAssignTarget | null>(null);

  protected readonly selection = signal<Map<string, string>>(new Map());
  protected readonly selectedKeys = computed(() => [...this.selection().keys()]);

  @ViewChild('actionsTpl') actionsTpl?: TemplateRef<{ $implicit: Record<string, unknown> }>;

  protected readonly connections = signal<Connection[]>([]);
  protected readonly facets = signal<DatasetFacets | null>(null);
  protected readonly loadingSources = signal(false);
  protected readonly typeLabel = sourceTypeLabel;

  protected readonly selectedId = signal<string | null>(null);

  protected readonly selected = computed<Connection | null>(
    () => this.connections().find((connection) => connection.id === this.selectedId()) ?? null,
  );

  protected readonly selectedIsPush = computed(
    () => this.selected()?.connectorType === EXTERNAL_PUSH_CONNECTOR_TYPE,
  );

  protected readonly sources = computed<SourceItem[]>(() => {
    const counts = new Map(
      (this.facets()?.connections ?? []).map((item) => [item.connectionId, item.count]),
    );
    return this.connections().map((connection) => {
      const isPush = connection.connectorType === EXTERNAL_PUSH_CONNECTOR_TYPE;
      return {
        id: connection.id,
        name: connection.name,
        typeLabel: isPush ? 'Đẩy vào qua API' : sourceTypeLabel(connection.type),
        icon: isPush ? 'cloud-upload' : connection.type === 'lark' ? 'table' : 'shopping',
        hasToken: connection.hasToken,
        isPush,
        datasetCount: counts.get(connection.id) ?? 0,
      };
    });
  });

  protected readonly selectedDatasetCount = computed(
    () => this.sources().find((source) => source.id === this.selectedId())?.datasetCount ?? 0,
  );

  protected readonly search = signal('');
  protected readonly filterSource = signal<string | null>(null);
  protected readonly filterDataType = signal<string | null>(null);
  protected readonly filterStatus = signal<string | null>(null);
  protected readonly filterSyncedRange = signal<Date[]>([]);
  protected readonly sortBy = signal<SortKey>('name');
  protected readonly sortDesc = signal(false);

  protected readonly sourceOptions = computed<FilterOption[]>(() =>
    (this.facets()?.sources ?? []).map((f) => ({ value: f.value, label: `${f.value} (${f.count})` })),
  );
  protected readonly dataTypeOptions = computed<FilterOption[]>(() =>
    (this.facets()?.dataTypes ?? []).map((f) => ({ value: f.value, label: `${f.value} (${f.count})` })),
  );
  protected readonly statusOptions = computed<FilterOption[]>(() =>
    (this.facets()?.statuses ?? []).map((f) => ({
      value: f.value,
      label: `${getStatusMeta(f.value).fallback} (${f.count})`,
    })),
  );

  protected readonly hasFilters = computed(
    () =>
      !!(
        this.search() ||
        this.filterSource() ||
        this.filterDataType() ||
        this.filterStatus() ||
        this.filterSyncedRange().length
      ),
  );

  protected readonly rows = signal<DatasetRow[]>([]);
  protected readonly total = signal(0);
  protected readonly loading = signal(false);
  protected readonly dsPage = signal(1);
  protected readonly dsPageSize = signal(10);

  protected readonly datasetColumns: DataTableColumn[] = [
    { key: 'name', title: 'Dataset', width: '200px', sortable: true },
    { key: 'kindLabel', title: 'Loại', width: '110px' },
    { key: 'rowCount', title: 'Số dòng', type: 'number', width: '90px', align: 'right', sortable: true },
    { key: 'lastSyncedAt', title: 'Sync cuối', type: 'datetime', width: '150px', sortable: true },
    { key: 'lastSyncStatus', title: 'Trạng thái', type: 'status', width: '110px' },
    { key: 'departmentSummary', title: 'Phòng ban' },
  ];

  private readonly reload$ = new Subject<void>();
  private readonly searchInput$ = new Subject<string>();

  constructor() {
    this.reload$
      .pipe(
        switchMap(() => {
          const connectionId = this.selectedId();
          if (!connectionId) return of(null);
          this.loading.set(true);
          return this.hubApi
            .listDatasets(this.buildParams(connectionId))
            .pipe(catchError(() => of(null)));
        }),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((res) => {
        this.loading.set(false);
        if (!res) {
          this.rows.set([]);
          this.total.set(0);
          return;
        }
        const connected = !!this.selected()?.hasToken;
        this.rows.set(res.items.map((dataset) => this.toRow(dataset, connected)));
        this.total.set(res.total);
      });

    this.searchInput$
      .pipe(debounceTime(300), distinctUntilChanged(), takeUntilDestroyed(this.destroyRef))
      .subscribe((term) => {
        this.search.set(term);
        this.reloadFirstPage();
      });

    this.load();
  }

  load(): void {
    this.loadingSources.set(true);
    this.api.list({ pageNumber: 1, pageSize: 100 }).subscribe({
      next: (connections) => {
        this.connections.set(connections.items);

        const current = this.selectedId();
        if (!current || !connections.items.some((connection) => connection.id === current)) {
          this.selectedId.set(connections.items[0]?.id ?? null);
          this.resetFilters();
        }
        this.loadingSources.set(false);
        this.loadFacets();
        this.reload$.next();
      },
      error: () => this.loadingSources.set(false),
    });
  }

  select(connectionId: string): void {
    if (this.selectedId() === connectionId) return;
    this.selectedId.set(connectionId);
    this.clearSelection();
    this.resetFilters();
    this.loadFacets();
    this.reload$.next();
  }

  onSearch(value: string): void {
    this.searchInput$.next(value?.trim() ?? '');
  }

  onSourceFilter(value: string | null): void {
    this.filterSource.set(value ?? null);
    this.reloadFirstPage();
  }

  onDataTypeFilter(value: string | null): void {
    this.filterDataType.set(value ?? null);
    this.reloadFirstPage();
  }

  onStatusFilter(value: string | null): void {
    this.filterStatus.set(value ?? null);
    this.reloadFirstPage();
  }

  onSyncedRange(value: Date[] | null): void {
    this.filterSyncedRange.set(value ?? []);
    this.reloadFirstPage();
  }

  clearFilters(): void {
    this.resetFilters();
    this.reload$.next();
  }

  onDsPage(page: number): void {
    this.dsPage.set(page);
    this.reload$.next();
  }

  onDsPageSize(size: number): void {
    this.dsPageSize.set(size);
    this.reloadFirstPage();
  }

  onSort(sort: DataTableSort): void {
    const key = SORTABLE_KEYS.find((k) => k === sort.sortBy);
    if (!key || !sort.sortOrder) {
      this.sortBy.set('name');
      this.sortDesc.set(false);
    } else {
      this.sortBy.set(key);
      this.sortDesc.set(sort.sortOrder === 'desc');
    }
    this.reloadFirstPage();
  }

  onSelectionChange(change: DataTableSelectionChange): void {
    if (!this.canAssign) return;
    const next = new Map(this.selection());
    for (const row of change.rows) {
      const id = String(row['id']);
      if (change.checked) next.set(id, String(row['name']));
      else next.delete(id);
    }
    this.selection.set(next);
  }

  clearSelection(): void {
    this.selection.set(new Map());
  }

  openBulkAssign(): void {
    if (!this.canAssign || !this.selection().size) return;
    this.bulkAssignTarget.set({
      datasets: [...this.selection()].map(([id, name]) => ({ id, name })),
    });
  }

  onBulkAssigned(): void {
    this.clearSelection();
    this.load();
  }

  syncDataset(row: DatasetRow): void {
    if (!row.connected) {
      this.message.warning('Nguồn dữ liệu chưa được kết nối — hãy kết nối SSO trước.');
      return;
    }

    this.hubApi.syncDataset(row.id).subscribe({
      next: (res) => {
        this.notifySync(res, `Đồng bộ xong ${res.recordsProcessed} bản ghi`);
        this.load();
      },
      error: (err) => this.notifyError(err),
    });
  }

  syncAll(): void {
    const connection = this.selected();
    if (!connection) return;
    if (!connection.hasToken) {
      this.message.warning('Nguồn dữ liệu chưa được kết nối — hãy kết nối SSO trước.');
      return;
    }

    this.api.runSync(connection.id).subscribe({
      next: (res) => {
        this.notifySync(
          res,
          `Đồng bộ xong ${res.recordsProcessed} bản ghi / ${res.datasetsSynced} dataset`,
        );
        this.load();
      },
      error: (err) => this.notifyError(err),
    });
  }

  openRecords(row: DatasetRow): void {
    this.recordsTarget.set({ id: row.id, name: row.name });
  }

  openBatches(row: DatasetRow): void {
    if (!row.isPushSource) return;
    this.batchesTarget.set({ id: row.id, name: row.name });
  }

  openAssign(row: DatasetRow): void {
    if (!this.canAssign) return;
    this.assignTarget.set({ id: row.id, name: row.name, codes: row.departmentCodes });
  }

  private reloadFirstPage(): void {
    this.dsPage.set(1);
    this.reload$.next();
  }

  private resetFilters(): void {
    this.search.set('');
    this.filterSource.set(null);
    this.filterDataType.set(null);
    this.filterStatus.set(null);
    this.filterSyncedRange.set([]);
    this.dsPage.set(1);
  }

  private loadFacets(): void {
    const connectionId = this.selectedId() ?? undefined;
    this.hubApi.getDatasetFacets(connectionId).subscribe({
      next: (facets) => {
        if ((this.selectedId() ?? undefined) !== connectionId) return;
        this.facets.set(facets);
      },
      error: () => this.facets.set(null),
    });
  }

  private buildParams(connectionId: string): DatasetListParams {
    const [from, to] = this.filterSyncedRange();
    return {
      connectionId,
      pageNumber: this.dsPage(),
      pageSize: this.dsPageSize(),
      search: this.search() || undefined,
      source: this.selectedIsPush() ? (this.filterSource() ?? undefined) : undefined,
      dataType: this.selectedIsPush() ? (this.filterDataType() ?? undefined) : undefined,
      status: this.filterStatus() ?? undefined,
      syncedFrom: from ? startOfDay(from).toISOString() : undefined,
      syncedTo: to ? addDays(startOfDay(to), 1).toISOString() : undefined,
      sortBy: this.sortBy(),
      sortDesc: this.sortDesc(),
    };
  }

  private toRow(dataset: Dataset, connected: boolean): DatasetRow {
    return {
      id: dataset.id,
      name: dataset.name,
      code: dataset.code,
      kindLabel: datasetKindLabel(dataset.kind),
      rowCount: dataset.rowCount,
      lastSyncedAt: dataset.lastSyncedAt,
      lastSyncStatus: dataset.lastSyncStatus,
      departmentSummary: dataset.departmentCodes.length
        ? dataset.departmentCodes.map((code) => departmentLabel(code)).join(', ')
        : '—',
      departmentCodes: [...dataset.departmentCodes],
      connected,
      isPushSource: dataset.kind === 'external_json',
    };
  }

  private notifySync(result: SyncRunResult, successMessage: string): void {
    if (result.success) {
      this.message.success(successMessage);
      return;
    }
    this.message.warning('Đồng bộ có lỗi — xem chi tiết ở tab "Luồng đồng bộ"');
  }

  private notifyError(err: unknown): void {
    this.message.error(err instanceof Error && err.message ? err.message : 'Thao tác thất bại.');
  }
}

function startOfDay(date: Date): Date {
  const d = new Date(date);
  d.setHours(0, 0, 0, 0);
  return d;
}

function addDays(date: Date, days: number): Date {
  const d = new Date(date);
  d.setDate(d.getDate() + days);
  return d;
}
