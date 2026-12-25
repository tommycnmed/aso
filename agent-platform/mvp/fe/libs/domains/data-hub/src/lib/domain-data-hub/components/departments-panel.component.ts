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
import { NzCheckboxModule } from 'ng-zorro-antd/checkbox';
import { NzIconModule } from 'ng-zorro-antd/icon';
import { NzMessageService } from 'ng-zorro-antd/message';
import { NzModalModule } from 'ng-zorro-antd/modal';
import { NzTagModule } from 'ng-zorro-antd/tag';
import { concatMap, forkJoin, from } from 'rxjs';
import { AuthService } from '@fe/core-auth';
import { DEPARTMENTS, departmentLabel } from '@fe/core-models';
import { DataTableColumn, DataTableComponent } from '@fe/shared-ui';
import { ConnectionApiService } from '../connection-api.service';
import { DataHubApiService } from '../data-hub-api.service';
import { Dataset, datasetKindLabel } from '../models';

interface DatasetRow extends Record<string, unknown> {
  id: string;
  name: string;
  sourceName: string;
  kindLabel: string;
  rowCount: number;
  departmentCodes: string[];
}

@Component({
  selector: 'fe-data-hub-departments-panel',
  standalone: true,
  imports: [
    FormsModule,
    NzButtonModule,
    NzCheckboxModule,
    NzIconModule,
    NzModalModule,
    NzTagModule,
    DataTableComponent,
  ],
  templateUrl: './departments-panel.component.html',
  styleUrl: './departments-panel.component.scss',
})
export class DepartmentsPanelComponent implements AfterViewInit {
  private readonly api = inject(ConnectionApiService);
  private readonly hubApi = inject(DataHubApiService);
  private readonly auth = inject(AuthService);
  private readonly message = inject(NzMessageService);

  @ViewChild('departmentsTpl') departmentsTpl?: TemplateRef<{ $implicit: Record<string, unknown> }>;
  @ViewChild('selectTpl') selectTpl?: TemplateRef<{ $implicit: Record<string, unknown> }>;
  @ViewChild('editTpl') editTpl?: TemplateRef<{ $implicit: Record<string, unknown> }>;

  protected readonly canEdit = this.auth.hasRole('tenant_admin');
  protected readonly departments = DEPARTMENTS;

  protected readonly rows = signal<DatasetRow[]>([]);
  protected readonly loading = signal(false);
  protected readonly filterCode = signal<string | null>(null);
  protected readonly columns = signal<DataTableColumn[]>([]);

  protected readonly counts = computed<Partial<Record<string, number>>>(() => {
    const counts: Partial<Record<string, number>> = {};
    for (const dataset of this.rows()) {
      for (const code of dataset.departmentCodes) {
        counts[code] = (counts[code] ?? 0) + 1;
      }
    }
    return counts;
  });

  protected readonly filteredRows = computed(() => {
    const code = this.filterCode();
    if (!code) return this.rows();
    return this.rows().filter((row) => row.departmentCodes.includes(code));
  });

  protected readonly selectedIds = signal<ReadonlySet<string>>(new Set<string>());
  protected readonly selectedCount = computed(() => this.selectedIds().size);
  protected readonly allVisibleSelected = computed(() => {
    const visible = this.filteredRows();
    return visible.length > 0 && visible.every((row) => this.selectedIds().has(row.id));
  });

  protected editVisible = false;
  protected editTarget: DatasetRow | null = null;
  protected editCodes: string[] = [];
  protected savingEdit = false;

  protected bulkVisible = false;
  protected bulkCodes: string[] = [];
  protected savingBulk = false;

  constructor() {
    this.load();
  }

  ngAfterViewInit(): void {
    const columns: DataTableColumn[] = [
      { key: 'name', title: 'Dataset', width: '220px' },
      { key: 'sourceName', title: 'Nguồn', width: '170px' },
      { key: 'kindLabel', title: 'Loại', width: '140px' },
      { key: 'rowCount', title: 'Số dòng', type: 'number', width: '100px', align: 'right' },
      { key: 'departments', title: 'Phòng ban được dùng', type: 'custom', custom: this.departmentsTpl },
    ];

    if (this.canEdit)
      columns.unshift({ key: 'select', title: '', width: '44px', type: 'custom', custom: this.selectTpl });

    this.columns.set(columns);
  }

  load(): void {
    this.loading.set(true);
    forkJoin({
      connections: this.api.list({ pageNumber: 1, pageSize: 100 }),
      datasets: this.hubApi.listDatasets({ pageNumber: 1, pageSize: 200 }),
    }).subscribe({
      next: ({ connections, datasets }) => {
        const connectionNames = new Map(connections.items.map((c) => [c.id, c.name]));
        this.rows.set(
          datasets.items.map((dataset) =>
            this.toRow(dataset, connectionNames.get(dataset.connectionId)),
          ),
        );

        const existingIds = new Set(datasets.items.map((dataset) => dataset.id));
        const kept = [...this.selectedIds()].filter((id) => existingIds.has(id));
        if (kept.length !== this.selectedIds().size)
          this.selectedIds.set(new Set(kept));

        this.loading.set(false);
      },
      error: () => this.loading.set(false),
    });
  }

  toggleFilter(code: string | null): void {
    this.filterCode.set(code);
  }

  isSelected(row: Record<string, unknown>): boolean {
    return this.selectedIds().has((row as unknown as DatasetRow).id);
  }

  toggleSelected(row: Record<string, unknown>, checked: boolean): void {
    const id = (row as unknown as DatasetRow).id;
    const next = new Set(this.selectedIds());
    if (checked) next.add(id);
    else next.delete(id);
    this.selectedIds.set(next);
  }

  toggleSelectAllVisible(): void {
    const visible = this.filteredRows().map((row) => row.id);
    const next = new Set(this.selectedIds());
    if (this.allVisibleSelected()) visible.forEach((id) => next.delete(id));
    else visible.forEach((id) => next.add(id));
    this.selectedIds.set(next);
  }

  clearSelection(): void {
    this.selectedIds.set(new Set<string>());
  }

  openBulk(): void {
    if (this.selectedCount() === 0) {
      this.message.warning('Chọn ít nhất một dataset');
      return;
    }
    const current = this.filterCode();
    this.bulkCodes = current ? [current] : [];
    this.bulkVisible = true;
  }

  saveBulk(): void {
    const targetCodes = [...this.bulkCodes];
    if (targetCodes.length === 0) {
      this.message.warning('Chọn ít nhất một phòng ban');
      return;
    }

    const targets = this.rows().filter((row) => this.selectedIds().has(row.id));
    if (targets.length === 0) {
      this.bulkVisible = false;
      return;
    }

    this.savingBulk = true;
    from(targets)
      .pipe(
        concatMap((row) =>
          this.hubApi.setDatasetDepartments(
            row.id,
            Array.from(new Set([...row.departmentCodes, ...targetCodes])),
          ),
        ),
      )
      .subscribe({
        next: () => undefined,
        error: () => {
          this.savingBulk = false;
          this.message.error('Có lỗi khi gán phòng ban — kiểm tra lại danh sách');
          this.load();
        },
        complete: () => {
          this.savingBulk = false;
          this.bulkVisible = false;
          const deptNames = targetCodes.map((code) => departmentLabel(code)).join(', ');
          this.message.success(`Đã thêm ${targets.length} dataset vào: ${deptNames}`);
          this.clearSelection();
          this.load();
        },
      });
  }

  deptLabel(code: string): string {
    return departmentLabel(code);
  }

  chipCodes(row: Record<string, unknown>): string[] {
    return (row as unknown as DatasetRow).departmentCodes;
  }

  openEdit(row: Record<string, unknown>): void {
    const target = row as unknown as DatasetRow;
    this.editTarget = target;
    this.editCodes = [...target.departmentCodes];
    this.editVisible = true;
  }

  saveEdit(): void {
    if (!this.editTarget) return;

    this.savingEdit = true;
    this.hubApi.setDatasetDepartments(this.editTarget.id, this.editCodes).subscribe({
      next: () => {
        this.savingEdit = false;
        this.editVisible = false;
        this.message.success('Đã lưu gán phòng ban');
        this.load();
      },
      error: () => (this.savingEdit = false),
    });
  }

  private toRow(dataset: Dataset, connectionName?: string): DatasetRow {
    return {
      id: dataset.id,
      name: dataset.name,
      sourceName: connectionName ?? '—',
      kindLabel: datasetKindLabel(dataset.kind),
      rowCount: dataset.rowCount,
      departmentCodes: [...dataset.departmentCodes],
    };
  }
}
