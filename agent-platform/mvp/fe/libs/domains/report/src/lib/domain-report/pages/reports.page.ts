import { AfterViewInit, Component, TemplateRef, ViewChild, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzIconModule } from 'ng-zorro-antd/icon';
import { NzInputModule } from 'ng-zorro-antd/input';
import { NzMessageService } from 'ng-zorro-antd/message';
import { NzModalModule } from 'ng-zorro-antd/modal';
import { NzPopconfirmModule } from 'ng-zorro-antd/popconfirm';
import { NzSelectModule } from 'ng-zorro-antd/select';
import { NzTabsModule } from 'ng-zorro-antd/tabs';
import { NzTagModule } from 'ng-zorro-antd/tag';
import { AuthService } from '@fe/core-auth';
import { DEPARTMENTS, DepartmentCode, departmentLabel } from '@fe/core-models';
import { DataTableColumn, DataTableComponent } from '@fe/shared-ui';
import { ReportApiService } from '../report-api.service';
import { REPORT_STATUS_LABELS, Report, reportPeriodLabel, sendableDepartments } from '../models';
import { ReportComposerComponent } from '../components/report-composer.component';
import { ReportDetailComponent } from '../components/report-detail.component';

type ReportTab = 'all' | 'inbox';

interface ReportRow extends Report, Record<string, unknown> {}

@Component({
  selector: 'fe-reports-page',
  standalone: true,
  imports: [
    FormsModule,
    NzButtonModule,
    NzIconModule,
    NzInputModule,
    NzModalModule,
    NzPopconfirmModule,
    NzSelectModule,
    NzTabsModule,
    NzTagModule,
    DataTableComponent,
    ReportComposerComponent,
    ReportDetailComponent,
  ],
  templateUrl: './reports.page.html',
  styleUrl: './reports.page.scss',
})
export class ReportsPage implements AfterViewInit {
  private readonly api = inject(ReportApiService);
  private readonly auth = inject(AuthService);
  private readonly message = inject(NzMessageService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);

  @ViewChild('actionsTpl') actionsTpl?: TemplateRef<{ $implicit: Record<string, unknown> }>;
  @ViewChild('titleTpl') titleTpl?: TemplateRef<{ $implicit: Record<string, unknown> }>;
  @ViewChild('departmentTpl') departmentTpl?: TemplateRef<{ $implicit: Record<string, unknown> }>;
  @ViewChild('sharesTpl') sharesTpl?: TemplateRef<{ $implicit: Record<string, unknown> }>;
  @ViewChild(ReportDetailComponent) detail?: ReportDetailComponent;

  protected readonly isAdmin = computed(
    () => this.auth.hasRole('tenant_admin') || this.auth.hasRole('sub_tenant_admin'),
  );

  protected readonly rows = signal<ReportRow[]>([]);
  protected readonly loading = signal(false);
  protected readonly total = signal(0);
  protected readonly page = signal(1);
  protected readonly pageSize = signal(10);
  protected readonly inboxCount = signal(0);

  protected readonly activeTab = signal<ReportTab>('all');
  protected readonly activeTabIndex = computed(() => (this.activeTab() === 'inbox' ? 1 : 0));

  protected deptFilter: string | null = null;
  protected statusFilter: string | null = null;
  protected search = '';

  protected readonly columns = signal<DataTableColumn[]>([]);
  protected readonly departments = DEPARTMENTS;
  protected readonly statusOptions: { value: string; label: string }[] = [
    { value: 'draft', label: REPORT_STATUS_LABELS.draft },
    { value: 'pending', label: REPORT_STATUS_LABELS.pending },
    { value: 'approved', label: REPORT_STATUS_LABELS.approved },
    { value: 'rejected', label: REPORT_STATUS_LABELS.rejected },
  ];

  protected readonly detailId = signal<string | null>(null);
  protected detailVisible = false;

  protected composerVisible = false;
  protected readonly composerReport = signal<Report | null>(null);

  protected readonly sendTarget = signal<Report | null>(null);
  protected sendVisible = false;
  protected sendDepartments: DepartmentCode[] = [];
  protected sendMessage = '';
  protected readonly sending = signal(false);

  protected readonly departmentLabel = departmentLabel;
  protected readonly periodLabel = reportPeriodLabel;

  constructor() {
    const tabParam = this.route.snapshot.queryParamMap.get('tab');
    if (tabParam === 'inbox') this.activeTab.set('inbox');
    if (this.isAdmin()) {
      const deptParam = this.route.snapshot.queryParamMap.get('dept');
      if (deptParam && DEPARTMENTS.some((d) => d.code === deptParam)) this.deptFilter = deptParam;
    }

    const openParam = this.route.snapshot.queryParamMap.get('open');
    if (openParam) {
      this.detailId.set(openParam);
      this.detailVisible = true;
    }

    this.load();
    this.loadInboxCount();
  }

  ngAfterViewInit(): void {
    this.columns.set([
      { key: 'title', title: 'Tiêu đề', type: 'custom', custom: this.titleTpl },
      { key: 'departmentCode', title: 'Phòng ban', type: 'custom', custom: this.departmentTpl, width: '180px' },
      { key: 'period', title: 'Kỳ', type: 'text', width: '110px' },
      { key: 'status', title: 'Trạng thái', type: 'status', width: '120px' },
      { key: 'shares', title: 'Gửi đến', type: 'custom', custom: this.sharesTpl, width: '230px' },
      { key: 'updatedAt', title: 'Cập nhật', type: 'datetime', width: '150px' },
    ]);
  }

  load(): void {
    this.loading.set(true);
    this.api
      .list({
        tab: this.activeTab(),
        departmentCode: this.deptFilter,
        status: this.statusFilter,
        search: this.search || null,
        page: this.page(),
        pageSize: this.pageSize(),
      })
      .subscribe({
        next: (res) => {
          this.rows.set(
            res.items.map(
              (r) =>
                ({
                  ...r,
                  period: reportPeriodLabel(r.period),
                  updatedAt: r.updatedAt ?? r.createdAt,
                }) as ReportRow,
            ),
          );
          this.total.set(res.total);
          if (this.activeTab() === 'inbox') this.inboxCount.set(res.total);
          this.loading.set(false);
        },
        error: (err: unknown) => {
          this.loading.set(false);
          this.message.error(err instanceof Error ? err.message : 'Không tải được danh sách báo cáo.');
        },
      });
  }

  private loadInboxCount(): void {
    this.api.list({ tab: 'inbox', page: 1, pageSize: 1 }).subscribe({
      next: (res) => this.inboxCount.set(res.total),
      error: () => this.inboxCount.set(0),
    });
  }

  onTabIndex(index: number): void {
    const tab: ReportTab = index === 1 ? 'inbox' : 'all';
    if (tab === this.activeTab()) return;
    this.activeTab.set(tab);
    this.page.set(1);
    void this.router.navigate([], {
      queryParams: { tab: tab === 'inbox' ? 'inbox' : null },
      queryParamsHandling: 'merge',
      replaceUrl: true,
    });
    this.load();
  }

  applyFilters(): void {
    this.page.set(1);
    this.load();
  }

  resetFilters(): void {
    this.deptFilter = null;
    this.statusFilter = null;
    this.search = '';
    this.applyFilters();
  }

  onPage(p: number): void {
    this.page.set(p);
    this.load();
  }

  onPageSize(size: number): void {
    this.pageSize.set(size);
    this.page.set(1);
    this.load();
  }

  openDetail(id: string): void {
    this.detailId.set(id);
    this.detailVisible = true;
    void this.router.navigate([], {
      queryParams: { open: id },
      queryParamsHandling: 'merge',
      replaceUrl: true,
    });
  }

  onDetailVisibleChange(visible: boolean): void {
    this.detailVisible = visible;
    if (!visible) {
      this.detailId.set(null);
      void this.router.navigate([], {
        queryParams: { open: null },
        queryParamsHandling: 'merge',
        replaceUrl: true,
      });
    }
  }

  onReviewed(): void {
    this.load();
    this.loadInboxCount();
  }

  openCreate(): void {
    this.composerReport.set(null);
    this.composerVisible = true;
  }

  openEdit(report: Report): void {
    this.api.getById(report.id).subscribe({
      next: (detail) => {
        this.composerReport.set(detail);
        this.composerVisible = true;
      },
      error: (err: unknown) =>
        this.message.error(err instanceof Error ? err.message : 'Không tải được báo cáo.'),
    });
  }

  onEditFromDetail(report: Report): void {
    this.openEdit(report);
  }

  onComposerSaved(saved: Report): void {
    this.composerVisible = false;
    this.composerReport.set(null);
    this.message.success('Đã lưu báo cáo.');
    this.load();
    this.loadInboxCount();
    if (this.detailId() === saved.id) this.detail?.reload();
  }

  onComposerVisibleChange(visible: boolean): void {
    this.composerVisible = visible;
    if (!visible) this.composerReport.set(null);
  }

  openSend(report: Report): void {
    this.onSendFromDetail(report);
  }

  onSendFromDetail(report: Report): void {
    this.sendTarget.set(report);
    this.sendDepartments = [];
    this.sendMessage = '';
    this.sendVisible = true;
  }

  protected sendableForTarget(): { code: DepartmentCode; label: string }[] {
    const target = this.sendTarget();
    if (!target) return [];
    return sendableDepartments(target.departmentCode).map((d) => ({ code: d.code, label: d.label }));
  }

  protected sendBlockReason(code: string): string | null {
    const target = this.sendTarget();
    if (!target) return null;
    const latest = target.shares
      .filter((s) => s.toDepartmentCode === code)
      .sort((a, b) => (a.sentAtUtc < b.sentAtUtc ? 1 : -1))[0];
    if (!latest) return null;
    if (latest.status === 'pending') return 'Đang chờ duyệt';
    if (!latest.canResend)
      return latest.status === 'rejected' ? 'Cần chỉnh sửa trước khi gửi lại' : 'Nội dung chưa thay đổi';
    return null;
  }

  protected blockedSendHints(): { code: DepartmentCode; label: string; reason: string }[] {
    return this.sendableForTarget()
      .map((d) => ({ code: d.code, label: d.label, reason: this.sendBlockReason(d.code) }))
      .filter((d): d is { code: DepartmentCode; label: string; reason: string } => !!d.reason);
  }

  submitSend(): void {
    const target = this.sendTarget();
    if (!target) return;
    if (!this.sendDepartments.length) {
      this.message.warning('Chọn ít nhất một phòng ban nhận báo cáo.');
      return;
    }
    this.sending.set(true);
    this.api
      .send(target.id, { toDepartmentCodes: this.sendDepartments, message: this.sendMessage || null })
      .subscribe({
        next: () => {
          this.sending.set(false);
          this.sendVisible = false;
          this.message.success('Đã gửi báo cáo cho phòng ban được chọn.');
          this.load();
          this.loadInboxCount();
          if (this.detailId() === target.id) this.detail?.reload();
        },
        error: (err: unknown) => {
          this.sending.set(false);
          this.message.error(err instanceof Error ? err.message : 'Không gửi được báo cáo.');
        },
      });
  }

  remove(report: Report): void {
    this.api.remove(report.id).subscribe({
      next: () => {
        this.message.success('Đã xóa báo cáo.');
        this.load();
        this.loadInboxCount();
      },
      error: (err: unknown) =>
        this.message.error(err instanceof Error ? err.message : 'Không xóa được báo cáo.'),
    });
  }
}
