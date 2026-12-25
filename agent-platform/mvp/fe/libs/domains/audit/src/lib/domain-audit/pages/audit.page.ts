import { Component, inject, signal, TemplateRef, ViewChild } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzDescriptionsModule } from 'ng-zorro-antd/descriptions';
import { NzDrawerModule } from 'ng-zorro-antd/drawer';
import { NzIconModule } from 'ng-zorro-antd/icon';
import { NzInputModule } from 'ng-zorro-antd/input';
import { NzSelectModule } from 'ng-zorro-antd/select';
import { NzSpinModule } from 'ng-zorro-antd/spin';
import { NzMessageService } from 'ng-zorro-antd/message';
import { DataTableColumn, DataTableComponent, StatusBadgeComponent } from '@fe/shared-ui';
import { AuditApiService } from '../audit-api.service';
import { AuditLog, AuditLogDetail } from '../models';

interface AuditRow extends Record<string, unknown> {
  id: string;
  actor: string;
  action: string;
  target: string;
  result: string;
  createdAt: string;
}

@Component({
  selector: 'fe-audit-page',
  standalone: true,
  imports: [
    CommonModule,
    FormsModule,
    NzButtonModule,
    NzDescriptionsModule,
    NzDrawerModule,
    NzIconModule,
    NzInputModule,
    NzSelectModule,
    NzSpinModule,
    DataTableComponent,
    StatusBadgeComponent,
  ],
  templateUrl: './audit.page.html',
  styleUrl: './audit.page.scss',
})
export class AuditPage {
  private readonly api = inject(AuditApiService);
  private readonly message = inject(NzMessageService);

  @ViewChild('actionsTpl') actionsTpl?: TemplateRef<{ $implicit: AuditRow }>;

  protected readonly rows = signal<AuditRow[]>([]);
  protected readonly loading = signal(false);
  protected readonly total = signal(0);
  protected readonly page = signal(1);
  protected readonly pageSize = signal(10);

  protected search = '';
  protected resultFilter = '';
  protected selectedLog: AuditLog | null = null;
  protected drawerVisible = false;

  protected readonly detail = signal<AuditLogDetail | null>(null);
  protected readonly detailLoading = signal(false);

  protected readonly columns: DataTableColumn[] = [
    { key: 'createdAt', title: 'Thời gian', type: 'datetime', width: '170px' },
    { key: 'actor', title: 'Người thực hiện', width: '200px' },
    { key: 'action', title: 'Hành động', width: '200px' },
    { key: 'target', title: 'Đối tượng', width: '160px' },
    { key: 'result', title: 'Kết quả', type: 'status', width: '120px' },
  ];

  constructor() {
    this.load();
  }

  load(): void {
    this.loading.set(true);
    const params = {
      pageNumber: this.page(),
      pageSize: this.pageSize(),
      search: this.search || undefined,
      result: this.resultFilter || undefined,
    };
    this.api.listTenant(params).subscribe({
      next: (res) => {
        this.rows.set(res.items as AuditRow[]);
        this.total.set(res.total);
        this.loading.set(false);
      },
      error: () => this.loading.set(false),
    });
  }

  applyFilters(): void {
    this.page.set(1);
    this.load();
  }

  onPage(p: number): void {
    this.page.set(p);
    this.load();
  }

  onPageSize(s: number): void {
    this.pageSize.set(s);
    this.page.set(1);
    this.load();
  }

  openDetail(row: AuditRow): void {
    this.selectedLog = row as unknown as AuditLog;
    this.detail.set(null);
    this.drawerVisible = true;
    this.detailLoading.set(true);
    this.api.getById(row.id).subscribe({
      next: (log) => {
        this.detail.set(log);
        this.detailLoading.set(false);
      },
      error: (err: unknown) => {
        this.detailLoading.set(false);
        this.message.error(
          err instanceof Error ? err.message : 'Không tải được chi tiết audit',
        );
      },
    });
  }

  protected formatPayload(payload?: Record<string, unknown>): string {
    if (!payload || Object.keys(payload).length === 0) return '';
    return JSON.stringify(payload, null, 2);
  }

  protected hasPayload(log: AuditLogDetail | null): boolean {
    if (!log) return false;
    return !!(
      this.formatPayload(log.inputData) ||
      this.formatPayload(log.outputData) ||
      this.formatPayload(log.changes)
    );
  }
}