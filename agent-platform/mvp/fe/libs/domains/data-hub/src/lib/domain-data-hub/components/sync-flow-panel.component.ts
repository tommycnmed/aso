import {
  AfterViewInit,
  Component,
  inject,
  signal,
  TemplateRef,
  ViewChild,
} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzIconModule } from 'ng-zorro-antd/icon';
import { NzMessageService } from 'ng-zorro-antd/message';
import { NzModalModule } from 'ng-zorro-antd/modal';
import { NzSelectModule } from 'ng-zorro-antd/select';
import { NzSwitchModule } from 'ng-zorro-antd/switch';
import { DataTableColumn, DataTableComponent } from '@fe/shared-ui';
import { ConnectionApiService } from '../connection-api.service';
import { DataHubApiService } from '../data-hub-api.service';
import {
  Connection,
  SYNC_FREQUENCY_OPTIONS,
  SyncJob,
  syncJobTypeLabel,
  syncTriggerLabel,
} from '../models';

interface ScheduleRow extends Record<string, unknown> {
  id: string;
  name: string;
  status: string;
  syncEnabled: boolean;
  connected: boolean;
  syncFrequencyMinutes: number;
  nextRunLabel: string;
  lastSyncAt?: string;
}

interface JobRow extends Record<string, unknown> {
  id: string;
  startedAt?: string;
  connectionName: string;
  scopeLabel: string;
  triggerLabel: string;
  jobTypeLabel: string;
  status: string;
  recordsProcessed: number;
  durationLabel: string;
  errorMessage?: string;
}

@Component({
  selector: 'fe-data-hub-sync-flow-panel',
  standalone: true,
  imports: [
    FormsModule,
    NzButtonModule,
    NzIconModule,
    NzModalModule,
    NzSelectModule,
    NzSwitchModule,
    DataTableComponent,
  ],
  templateUrl: './sync-flow-panel.component.html',
  styleUrl: './sync-flow-panel.component.scss',
})
export class SyncFlowPanelComponent implements AfterViewInit {
  private readonly api = inject(ConnectionApiService);
  private readonly hubApi = inject(DataHubApiService);
  private readonly message = inject(NzMessageService);

  @ViewChild('enabledTpl') enabledTpl?: TemplateRef<{ $implicit: Record<string, unknown> }>;
  @ViewChild('freqTpl') freqTpl?: TemplateRef<{ $implicit: Record<string, unknown> }>;
  @ViewChild('errorTpl') errorTpl?: TemplateRef<{ $implicit: Record<string, unknown> }>;

  protected readonly freqOptions = SYNC_FREQUENCY_OPTIONS;

  protected readonly connections = signal<Connection[]>([]);
  protected readonly scheduleRows = signal<ScheduleRow[]>([]);
  protected readonly scheduleLoading = signal(false);
  protected readonly savingId = signal<string | null>(null);
  protected readonly scheduleColumns = signal<DataTableColumn[]>([]);

  protected readonly jobs = signal<JobRow[]>([]);
  protected readonly jobsLoading = signal(false);
  protected readonly jobsTotal = signal(0);
  protected readonly jobsPage = signal(1);
  protected readonly jobsPageSize = signal(10);
  protected readonly jobColumns = signal<DataTableColumn[]>([]);

  protected filterConnectionId: string | null = null;
  protected filterStatus: string | null = null;

  protected errorVisible = false;
  protected errorMessage = '';

  constructor() {
    this.loadSchedule();
    this.loadJobs();
  }

  ngAfterViewInit(): void {
    this.scheduleColumns.set([
      { key: 'name', title: 'Nguồn', width: '220px' },
      { key: 'status', title: 'Trạng thái', type: 'status', width: '120px' },
      { key: 'syncEnabled', title: 'Tự động', width: '100px', type: 'custom', custom: this.enabledTpl },
      { key: 'syncFrequencyMinutes', title: 'Tần suất', width: '180px', type: 'custom', custom: this.freqTpl },
      { key: 'nextRunLabel', title: 'Chạy kế tiếp', width: '140px' },
      { key: 'lastSyncAt', title: 'Sync cuối', type: 'datetime', width: '170px' },
    ]);

    this.jobColumns.set([
      { key: 'startedAt', title: 'Thời gian', type: 'datetime', width: '160px' },
      { key: 'connectionName', title: 'Nguồn', width: '150px' },
      { key: 'scopeLabel', title: 'Dataset', width: '150px' },
      { key: 'jobTypeLabel', title: 'Kiểu', width: '100px' },
      { key: 'triggerLabel', title: 'Kích hoạt', width: '100px' },
      { key: 'status', title: 'Trạng thái', type: 'status', width: '120px' },
      { key: 'recordsProcessed', title: 'Bản ghi', type: 'number', width: '90px', align: 'right' },
      { key: 'durationLabel', title: 'Thời lượng', width: '100px' },
      { key: 'error', title: 'Lỗi', width: '70px', type: 'custom', custom: this.errorTpl },
    ]);
  }

  loadSchedule(): void {
    this.scheduleLoading.set(true);
    this.api.list({ pageNumber: 1, pageSize: 100 }).subscribe({
      next: (res) => {
        this.connections.set(res.items);
        this.scheduleRows.set(res.items.map((connection) => this.toScheduleRow(connection)));
        this.scheduleLoading.set(false);
      },
      error: () => this.scheduleLoading.set(false),
    });
  }

  onToggle(row: Record<string, unknown>, enabled: boolean): void {
    const connection = this.findConnection(row);
    if (!connection) return;

    if (enabled && !connection.hasToken) {
      this.message.warning('Nguồn dữ liệu chưa được kết nối — hãy kết nối SSO trước.');
      this.loadSchedule();
      return;
    }

    this.savingId.set(connection.id);
    this.api
      .update(connection.id, {
        name: connection.name,
        connectorType: connection.connectorType,
        credentialRef: connection.credentialRef,
        subTenantId: connection.subTenantId ?? null,
        scopes: connection.scopes ?? null,
        syncEnabled: enabled,
        syncFrequencyMinutes: connection.syncFrequencyMinutes,
      })
      .subscribe({
        next: () => {
          this.savingId.set(null);
          this.message.success(enabled ? 'Đã bật đồng bộ tự động' : 'Đã tắt đồng bộ tự động');
          this.loadSchedule();
        },
        error: () => this.savingId.set(null),
      });
  }

  onFrequency(row: Record<string, unknown>, minutes: number): void {
    const connection = this.findConnection(row);
    if (!connection || connection.syncFrequencyMinutes === minutes) return;

    this.savingId.set(connection.id);
    this.api
      .update(connection.id, {
        name: connection.name,
        connectorType: connection.connectorType,
        credentialRef: connection.credentialRef,
        subTenantId: connection.subTenantId ?? null,
        scopes: connection.scopes ?? null,
        syncEnabled: connection.syncEnabled,
        syncFrequencyMinutes: minutes,
      })
      .subscribe({
        next: () => {
          this.savingId.set(null);
          this.message.success('Đã cập nhật tần suất đồng bộ');
          this.loadSchedule();
        },
        error: () => this.savingId.set(null),
      });
  }

  loadJobs(): void {
    this.jobsLoading.set(true);
    this.hubApi
      .listSyncJobs({
        connectionId: this.filterConnectionId ?? undefined,
        status: this.filterStatus ?? undefined,
        pageNumber: this.jobsPage(),
        pageSize: this.jobsPageSize(),
      })
      .subscribe({
        next: (res) => {
          this.jobs.set(res.items.map((job) => this.toJobRow(job)));
          this.jobsTotal.set(res.total);
          this.jobsLoading.set(false);
        },
        error: () => this.jobsLoading.set(false),
      });
  }

  onJobFilterChange(): void {
    this.jobsPage.set(1);
    this.loadJobs();
  }

  onJobsPage(page: number): void {
    this.jobsPage.set(page);
    this.loadJobs();
  }

  onJobsPageSize(size: number): void {
    this.jobsPageSize.set(size);
    this.jobsPage.set(1);
    this.loadJobs();
  }

  openError(row: Record<string, unknown>): void {
    const job = row as unknown as JobRow;
    this.errorMessage = job.errorMessage ?? '';
    this.errorVisible = true;
  }

  private findConnection(row: Record<string, unknown>): Connection | undefined {
    const schedule = row as unknown as ScheduleRow;
    return this.connections().find((connection) => connection.id === schedule.id);
  }

  private toScheduleRow(connection: Connection): ScheduleRow {
    return {
      id: connection.id,
      name: connection.name,
      status: connection.status,
      syncEnabled: connection.syncEnabled,
      connected: connection.hasToken,
      syncFrequencyMinutes: connection.syncFrequencyMinutes,
      nextRunLabel: this.nextRunLabel(connection),
      lastSyncAt: connection.lastSyncAt,
    };
  }

  private nextRunLabel(connection: Connection): string {
    if (!connection.hasToken || !connection.syncEnabled || connection.syncFrequencyMinutes <= 0)
      return '—';
    if (!connection.lastSyncAt) return 'Sắp chạy';

    const next = new Date(
      new Date(connection.lastSyncAt).getTime() + connection.syncFrequencyMinutes * 60_000,
    );
    if (next.getTime() <= Date.now()) return 'Sắp chạy';

    const hours = String(next.getHours()).padStart(2, '0');
    const minutes = String(next.getMinutes()).padStart(2, '0');
    return `~${hours}:${minutes}`;
  }

  private toJobRow(job: SyncJob): JobRow {
    return {
      id: job.id,
      startedAt: job.startedAt,
      connectionName: job.connectionName ?? '—',
      scopeLabel: job.datasetName ?? job.targetEntity,
      jobTypeLabel: syncJobTypeLabel(job.jobType),
      triggerLabel: syncTriggerLabel(job.triggeredBy),
      status: job.status,
      recordsProcessed: job.recordsProcessed,
      durationLabel: job.durationMs == null ? '—' : `${(job.durationMs / 1000).toFixed(1)}s`,
      errorMessage: job.errorMessage,
    };
  }
}
