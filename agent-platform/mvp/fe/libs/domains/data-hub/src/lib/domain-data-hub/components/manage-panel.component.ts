import {
  AfterViewInit,
  Component,
  computed,
  inject,
  signal,
  TemplateRef,
  ViewChild,
} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzIconModule } from 'ng-zorro-antd/icon';
import { NzInputModule } from 'ng-zorro-antd/input';
import { NzMessageService } from 'ng-zorro-antd/message';
import { NzSelectModule } from 'ng-zorro-antd/select';
import { NzTagModule } from 'ng-zorro-antd/tag';
import { forkJoin } from 'rxjs';
import { AuthService } from '@fe/core-auth';
import { DEPARTMENTS, departmentLabel } from '@fe/core-models';
import { DataTableColumn, DataTableComponent } from '@fe/shared-ui';
import { formatNumber, getStatusMeta } from '@fe/shared-utils';
import { ConnectionApiService } from '../connection-api.service';
import { DataHubApiService } from '../data-hub-api.service';
import {
  Connection,
  Dataset,
  EXTERNAL_PUSH_CONNECTOR_TYPE,
  datasetKindLabel,
} from '../models';
import {
  AssignDepartmentsModalComponent,
  AssignDepartmentsTarget,
} from './assign-departments-modal.component';
import { BatchesDrawerComponent, BatchesDrawerTarget } from './batches-drawer.component';
import { RecordsDrawerComponent, RecordsDrawerTarget } from './records-drawer.component';

interface ManageRow extends Record<string, unknown> {
  id: string;
  sourceId: string;
  name: string;
  code: string;
  sourceName: string;
  kind: string;
  kindLabel: string;
  rowCount: number;
  lastSyncedAt?: string;
  lastSyncStatus: string;
  departmentSummary: string;
  departmentCodes: string[];
  isPushSource: boolean;
  connected: boolean;
}

@Component({
  selector: 'fe-data-hub-manage-panel',
  standalone: true,
  imports: [
    FormsModule,
    NzButtonModule,
    NzIconModule,
    NzInputModule,
    NzSelectModule,
    NzTagModule,
    DataTableComponent,
    AssignDepartmentsModalComponent,
    BatchesDrawerComponent,
    RecordsDrawerComponent,
  ],
  templateUrl: './manage-panel.component.html',
  styleUrl: './manage-panel.component.scss',
})
export class ManagePanelComponent implements AfterViewInit {
  private readonly api = inject(ConnectionApiService);
  private readonly hubApi = inject(DataHubApiService);
  private readonly auth = inject(AuthService);
  private readonly message = inject(NzMessageService);

  @ViewChild('nameTpl') nameTpl?: TemplateRef<{ $implicit: Record<string, unknown> }>;
  @ViewChild('actionsTpl') actionsTpl?: TemplateRef<{ $implicit: Record<string, unknown> }>;

  protected readonly canAssign = this.auth.hasRole('tenant_admin');

  protected readonly connections = signal<Connection[]>([]);
  protected readonly datasets = signal<Dataset[]>([]);
  protected readonly loading = signal(false);

  protected readonly search = signal('');
  protected readonly filterSourceId = signal<string | null>(null);
  protected readonly filterKind = signal<string | null>(null);
  protected readonly filterStatus = signal<string | null>(null);
  protected readonly filterDepartment = signal<string | null>(null);
  protected readonly pushOnly = signal(false);

  protected readonly page = signal(1);
  protected readonly pageSize = signal(10);
  protected readonly columns = signal<DataTableColumn[]>([]);

  protected readonly departments = DEPARTMENTS;
  protected readonly fmtNumber = formatNumber;

  protected readonly recordsTarget = signal<RecordsDrawerTarget | null>(null);
  protected readonly assignTarget = signal<AssignDepartmentsTarget | null>(null);
  protected readonly batchesTarget = signal<BatchesDrawerTarget | null>(null);

  private readonly connectionMap = computed(
    () => new Map(this.connections().map((connection) => [connection.id, connection])),
  );

  protected readonly rows = computed<ManageRow[]>(() => {
    const map = this.connectionMap();
    return this.datasets().map((dataset) => this.toRow(dataset, map.get(dataset.connectionId)));
  });

  protected readonly filteredRows = computed<ManageRow[]>(() => {
    const term = this.search().trim().toLowerCase();
    const sourceId = this.filterSourceId();
    const kind = this.filterKind();
    const status = this.filterStatus();
    const department = this.filterDepartment();
    const pushOnly = this.pushOnly();

    return this.rows().filter((row) => {
      if (pushOnly && !row.isPushSource) return false;
      if (sourceId && row.sourceId !== sourceId) return false;
      if (kind && row.kind !== kind) return false;
      if (status && row.lastSyncStatus !== status) return false;
      if (department && !row.departmentCodes.includes(department)) return false;
      if (term && !`${row.name} ${row.code}`.toLowerCase().includes(term)) return false;
      return true;
    });
  });

  protected readonly pagedRows = computed<ManageRow[]>(() => {
    const start = (this.page() - 1) * this.pageSize();
    return this.filteredRows().slice(start, start + this.pageSize());
  });

  protected readonly stats = computed(() => {
    const rows = this.rows();
    return {
      datasets: rows.length,
      records: rows.reduce((sum, row) => sum + row.rowCount, 0),
      sources: new Set(rows.map((row) => row.sourceId)).size,
      pushDatasets: rows.filter((row) => row.isPushSource).length,
    };
  });

  protected readonly hasFilters = computed(
    () =>
      !!(
        this.search() ||
        this.filterSourceId() ||
        this.filterKind() ||
        this.filterStatus() ||
        this.filterDepartment() ||
        this.pushOnly()
      ),
  );

  protected readonly sourceOptions = computed(() =>
    this.connections().map((connection) => ({
      value: connection.id,
      label:
        connection.connectorType === EXTERNAL_PUSH_CONNECTOR_TYPE
          ? `${connection.name} · đẩy vào qua API`
          : connection.name,
    })),
  );

  protected readonly kindOptions = computed(() => {
    const kinds = new Map<string, string>();
    for (const dataset of this.datasets()) {
      kinds.set(dataset.kind, datasetKindLabel(dataset.kind));
    }
    return [...kinds].map(([value, label]) => ({ value, label }));
  });

  protected readonly statusOptions = computed(() => {
    const statuses = new Set(
      this.datasets()
        .map((dataset) => dataset.lastSyncStatus)
        .filter((status): status is string => !!status),
    );
    return [...statuses].map((value) => ({ value, label: getStatusMeta(value).fallback }));
  });

  constructor() {
    this.load();
  }

  ngAfterViewInit(): void {
    this.columns.set([
      { key: 'name', title: 'Dataset', width: '240px', type: 'custom', custom: this.nameTpl },
      { key: 'sourceName', title: 'Nguồn', width: '160px' },
      { key: 'kindLabel', title: 'Loại', width: '140px' },
      { key: 'rowCount', title: 'Số dòng', type: 'number', width: '90px', align: 'right' },
      { key: 'lastSyncedAt', title: 'Sync cuối', type: 'datetime', width: '150px' },
      { key: 'lastSyncStatus', title: 'Trạng thái', type: 'status', width: '130px' },
      { key: 'departmentSummary', title: 'Phòng ban' },
    ]);
  }

  load(): void {
    this.loading.set(true);
    forkJoin({
      connections: this.api.list({ pageNumber: 1, pageSize: 100 }),
      datasets: this.hubApi.listDatasets({ pageNumber: 1, pageSize: 500 }),
    }).subscribe({
      next: ({ connections, datasets }) => {
        this.connections.set(connections.items);
        this.datasets.set(datasets.items);
        this.loading.set(false);
      },
      error: () => this.loading.set(false),
    });
  }

  onSearch(value: string): void {
    this.search.set(value ?? '');
    this.page.set(1);
  }

  onSourceFilter(value: string | null): void {
    this.filterSourceId.set(value ?? null);
    this.page.set(1);
  }

  onKindFilter(value: string | null): void {
    this.filterKind.set(value ?? null);
    this.page.set(1);
  }

  onStatusFilter(value: string | null): void {
    this.filterStatus.set(value ?? null);
    this.page.set(1);
  }

  onDepartmentFilter(value: string | null): void {
    this.filterDepartment.set(value ?? null);
    this.page.set(1);
  }

  togglePushOnly(): void {
    this.pushOnly.update((value) => !value);
    this.page.set(1);
  }

  clearFilters(): void {
    this.search.set('');
    this.filterSourceId.set(null);
    this.filterKind.set(null);
    this.filterStatus.set(null);
    this.filterDepartment.set(null);
    this.pushOnly.set(false);
    this.page.set(1);
  }

  onPage(page: number): void {
    this.page.set(page);
  }

  onPageSize(size: number): void {
    this.pageSize.set(size);
    this.page.set(1);
  }

  viewRecords(row: Record<string, unknown>): void {
    const target = row as unknown as ManageRow;
    this.recordsTarget.set({ id: target.id, name: target.name });
  }

  resync(row: Record<string, unknown>): void {
    const target = row as unknown as ManageRow;
    if (!target.connected) {
      this.message.warning('Nguồn dữ liệu chưa được kết nối — hãy kết nối SSO trước.');
      return;
    }

    this.hubApi.syncDataset(target.id).subscribe({
      next: (res) => {
        if (res.success) this.message.success(`Đồng bộ xong ${res.recordsProcessed} bản ghi`);
        else this.message.warning('Đồng bộ có lỗi — xem chi tiết ở tab "Luồng đồng bộ"');
        this.load();
      },
      error: (err) =>
        this.message.error(
          err instanceof Error && err.message ? err.message : 'Thao tác thất bại.',
        ),
    });
  }

  openBatches(row: Record<string, unknown>): void {
    const target = row as unknown as ManageRow;
    if (!target.isPushSource) return;
    this.batchesTarget.set({ id: target.id, name: target.name });
  }

  openAssign(row: Record<string, unknown>): void {
    if (!this.canAssign) return;
    const target = row as unknown as ManageRow;
    this.assignTarget.set({ id: target.id, name: target.name, codes: target.departmentCodes });
  }

  private toRow(dataset: Dataset, connection?: Connection): ManageRow {
    const isPushSource = connection?.connectorType === EXTERNAL_PUSH_CONNECTOR_TYPE;
    return {
      id: dataset.id,
      sourceId: dataset.connectionId,
      name: dataset.name,
      code: dataset.code,
      sourceName: connection?.name ?? '—',
      kind: dataset.kind,
      kindLabel: datasetKindLabel(dataset.kind),
      rowCount: dataset.rowCount,
      lastSyncedAt: dataset.lastSyncedAt,
      lastSyncStatus: dataset.lastSyncStatus,
      departmentSummary: dataset.departmentCodes.length
        ? dataset.departmentCodes.map((code) => departmentLabel(code)).join(', ')
        : '—',
      departmentCodes: [...dataset.departmentCodes],
      isPushSource,
      connected: !isPushSource && !!connection?.hasToken,
    };
  }
}
