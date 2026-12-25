import { Component, EventEmitter, Output, TemplateRef, ViewChild, inject } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Observable } from 'rxjs';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzIconModule } from 'ng-zorro-antd/icon';
import { NzInputModule } from 'ng-zorro-antd/input';
import { NzMessageService } from 'ng-zorro-antd/message';
import { NzModalModule } from 'ng-zorro-antd/modal';
import { NzPopconfirmModule } from 'ng-zorro-antd/popconfirm';
import { NzSelectModule } from 'ng-zorro-antd/select';
import { NzSwitchModule } from 'ng-zorro-antd/switch';
import { DataTableColumn, DataTableComponent } from '@fe/shared-ui';
import { OrgApiService } from '../org-api.service';
import { SubTenantDetail, SubTenantPayload } from '../models';

interface SubTenantRow extends Record<string, unknown> {
  id: string;
  name: string;
  code: string;
  status: string;
  contact: string;
  inheritsLabel: string;
  createdLabel: string;
}

interface SubTenantForm {
  name: string;
  code: string;
  status: string;
  inheritsFromTenant: boolean;
  shortName: string;
  taxCode: string;
  contactEmail: string;
  contactPhone: string;
  website: string;
  address: string;
  logoUrl: string;
  description: string;
}

@Component({
  selector: 'fe-org-sub-tenants-panel',
  standalone: true,
  imports: [
    FormsModule,
    NzButtonModule,
    NzIconModule,
    NzInputModule,
    NzModalModule,
    NzPopconfirmModule,
    NzSelectModule,
    NzSwitchModule,
    DataTableComponent,
  ],
  templateUrl: './org-sub-tenants-panel.component.html',
  styleUrl: './org-sub-tenants-panel.component.scss',
})
export class OrgSubTenantsPanelComponent {
  @Output() changed = new EventEmitter<void>();

  @ViewChild('actionsTpl') actionsTpl?: TemplateRef<{ $implicit: SubTenantRow }>;

  private readonly api = inject(OrgApiService);
  private readonly message = inject(NzMessageService);

  protected readonly columns: DataTableColumn[] = [
    { key: 'name', title: 'Tên công ty con', width: '220px' },
    { key: 'code', title: 'Mã', width: '140px' },
    { key: 'status', title: 'Trạng thái', type: 'status', width: '120px' },
    { key: 'contact', title: 'Liên hệ', width: '200px' },
    { key: 'inheritsLabel', title: 'Kế thừa cấu hình', width: '150px' },
    { key: 'createdLabel', title: 'Ngày tạo', width: '120px' },
  ];

  protected readonly statusOptions = [
    { value: 'Active', label: 'Đang hoạt động' },
    { value: 'Inactive', label: 'Tạm dừng' },
  ];

  protected rows: SubTenantRow[] = [];
  protected loading = false;  protected total = 0;
  protected page = 1;
  protected pageSize = 10;
  protected search = '';
  protected statusFilter = '';

  protected showForm = false;
  protected saving = false;
  protected editingId: string | null = null;
  protected form: SubTenantForm = this.emptyForm();

  private items: SubTenantDetail[] = [];

  constructor() {
    this.load();
  }

  load(): void {
    this.loading = true;
    this.api
      .listSubTenants({ pageNumber: this.page, pageSize: this.pageSize, status: this.statusFilter })
      .subscribe({
        next: (res) => {
          this.items = res.items;
          this.rows = res.items.map((item) => this.toRow(item));
          this.total = res.total;
          this.loading = false;
        },
        error: (err: unknown) => {
          this.loading = false;
          this.message.error(this.describe(err, 'Không tải được danh sách công ty con'));
        },
      });
  }

  protected get visibleRows(): SubTenantRow[] {
    const term = this.search.trim().toLowerCase();
    if (!term) return this.rows;
    return this.rows.filter(
      (row) => row.name.toLowerCase().includes(term) || row.code.toLowerCase().includes(term),
    );
  }

  onPage(page: number): void {
    this.page = page;
    this.load();
  }

  onPageSize(pageSize: number): void {
    this.pageSize = pageSize;
    this.page = 1;
    this.load();
  }

  onFilterChange(): void {
    this.page = 1;
    this.load();
  }

  openCreate(): void {
    this.editingId = null;
    this.form = this.emptyForm();
    this.showForm = true;
  }

  openEdit(row: SubTenantRow): void {
    const item = this.items.find((i) => i.id === row.id);
    if (!item) return;

    this.editingId = row.id;
    this.form = this.toForm(item);
    this.showForm = true;
  }

  save(): void {
    if (!this.form.name.trim()) {
      this.message.warning('Nhập tên công ty con');
      return;
    }
    if (!this.editingId && !this.form.code.trim()) {
      this.message.warning('Nhập mã công ty con');
      return;
    }

    const payload: SubTenantPayload = { ...this.form };
    const request$: Observable<unknown> = this.editingId
      ? this.api.updateSubTenant(this.editingId, payload)
      : this.api.createSubTenant(payload);

    this.saving = true;
    request$.subscribe({
      next: () => {
        this.saving = false;
        this.showForm = false;
        this.message.success(this.editingId ? 'Đã cập nhật công ty con' : 'Đã thêm công ty con');
        this.load();
        this.changed.emit();
      },
      error: (err: unknown) => {
        this.saving = false;
        this.message.error(this.describe(err, 'Không lưu được công ty con'));
      },
    });
  }

  remove(row: SubTenantRow): void {
    this.api.deleteSubTenant(row.id).subscribe({
      next: () => {
        this.message.success('Đã xoá công ty con');
        this.load();
        this.changed.emit();
      },
      error: (err: unknown) => this.message.error(this.describe(err, 'Không xoá được công ty con')),
    });
  }

  private toRow(item: SubTenantDetail): SubTenantRow {
    const contact = [item.contactEmail, item.contactPhone].filter(Boolean).join(' · ');
    return {
      id: item.id,
      name: item.name,
      code: item.code,
      status: item.status.toLowerCase() === 'active' ? 'active' : 'inactive',
      contact: contact || '—',
      inheritsLabel: item.inheritsFromTenant ? 'Kế thừa công ty mẹ' : 'Cấu hình riêng',
      createdLabel: new Date(item.created).toLocaleDateString('vi-VN'),
    };
  }

  private emptyForm(): SubTenantForm {
    return {
      name: '',
      code: '',
      status: 'Active',
      inheritsFromTenant: true,
      shortName: '',
      taxCode: '',
      contactEmail: '',
      contactPhone: '',
      website: '',
      address: '',
      logoUrl: '',
      description: '',
    };
  }

  private toForm(item: SubTenantDetail): SubTenantForm {
    return {
      name: item.name ?? '',
      code: item.code ?? '',
      status: item.status || 'Active',
      inheritsFromTenant: item.inheritsFromTenant ?? true,
      shortName: item.shortName ?? '',
      taxCode: item.taxCode ?? '',
      contactEmail: item.contactEmail ?? '',
      contactPhone: item.contactPhone ?? '',
      website: item.website ?? '',
      address: item.address ?? '',
      logoUrl: item.logoUrl ?? '',
      description: item.description ?? '',
    };
  }

  private describe(err: unknown, fallback: string): string {
    return err instanceof Error ? err.message : fallback;
  }
}
