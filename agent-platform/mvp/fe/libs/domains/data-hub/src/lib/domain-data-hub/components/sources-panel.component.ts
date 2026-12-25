import { AfterViewInit, Component, inject, signal, TemplateRef, ViewChild } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzDrawerModule } from 'ng-zorro-antd/drawer';
import { NzDropDownModule } from 'ng-zorro-antd/dropdown';
import { NzIconModule } from 'ng-zorro-antd/icon';
import { NzInputModule } from 'ng-zorro-antd/input';
import { NzMessageService } from 'ng-zorro-antd/message';
import { NzModalModule, NzModalService } from 'ng-zorro-antd/modal';
import { NzSelectModule } from 'ng-zorro-antd/select';
import { NzSpinModule } from 'ng-zorro-antd/spin';
import { NzSwitchModule } from 'ng-zorro-antd/switch';
import { DataTableColumn, DataTableComponent } from '@fe/shared-ui';
import { ConnectionApiService } from '../connection-api.service';
import { DataHubApiService } from '../data-hub-api.service';
import { SubTenantApiService, SubTenantOption } from '../sub-tenant-api.service';
import {
  Connection,
  ConnectionPreviewDataset,
  ConnectionRequestLog,
  DataSourceType,
  SYNC_FREQUENCY_OPTIONS,
  datasetKindLabel,
  sourceTypeLabel,
} from '../models';

interface ConnectionRow extends Record<string, unknown> {
  id: string;
  name: string;
  accountName?: string;
  type: DataSourceType;
  typeLabel: string;
  status: string;
  lastSyncAt?: string;
  scheduleLabel: string;
  connected: boolean;
}

@Component({
  selector: 'fe-data-hub-sources-panel',
  standalone: true,
  imports: [
    DatePipe,
    FormsModule,
    NzButtonModule,
    NzDrawerModule,
    NzDropDownModule,
    NzIconModule,
    NzInputModule,
    NzModalModule,
    NzSelectModule,
    NzSpinModule,
    NzSwitchModule,
    DataTableComponent,
  ],
  templateUrl: './sources-panel.component.html',
  styleUrl: './sources-panel.component.scss',
})
export class SourcesPanelComponent implements AfterViewInit {
  private readonly api = inject(ConnectionApiService);
  private readonly hubApi = inject(DataHubApiService);
  private readonly subTenantApi = inject(SubTenantApiService);
  private readonly message = inject(NzMessageService);
  private readonly modal = inject(NzModalService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);

  @ViewChild('nameTpl') nameTpl?: TemplateRef<{ $implicit: Record<string, unknown> }>;
  @ViewChild('actionsTpl') actionsTpl?: TemplateRef<{ $implicit: Record<string, unknown> }>;

  protected readonly rows = signal<ConnectionRow[]>([]);
  protected readonly loading = signal(false);
  protected readonly total = signal(0);
  protected readonly page = signal(1);
  protected readonly pageSize = signal(10);
  protected readonly columns = signal<DataTableColumn[]>([]);

  protected readonly subTenants = signal<SubTenantOption[]>([]);
  protected readonly freqOptions = SYNC_FREQUENCY_OPTIONS;

  protected showCreate = false;
  protected saving = false;
  protected newName = '';
  protected newType: DataSourceType = 'tiktok';
  protected newSubTenantId = '';
  protected newFrequency = 360;
  protected newSourceToken = '';
  protected newIncludeSheets = true;

  protected showEdit = false;
  protected editId = '';
  protected editName = '';
  protected editType: DataSourceType = 'lark';
  protected editSubTenantId = '';
  protected editFrequency = 360;
  protected editSourceToken = '';
  protected editIncludeSheets = true;

  protected showPreview = false;
  protected previewLoading = false;
  protected previewName = '';
  protected previewItems: ConnectionPreviewDataset[] = [];
  protected previewError = '';
  protected readonly previewKindLabel = datasetKindLabel;

  protected showLogs = false;
  protected logsLoading = false;
  protected logsForName = '';
  protected logRows: ConnectionRequestLog[] = [];
  private logsConnectionId = '';

  private readonly connectionMap = new Map<string, Connection>();

  constructor() {
    this.handleConnectResult();
    this.load();
    this.subTenantApi.list().subscribe({
      next: (items) => this.subTenants.set(items),
      error: () => this.subTenants.set([]),
    });
  }

  ngAfterViewInit(): void {
    this.columns.set([
      { key: 'name', title: 'Nguồn dữ liệu', width: '260px', type: 'custom', custom: this.nameTpl },
      { key: 'typeLabel', title: 'Loại', width: '130px' },
      { key: 'status', title: 'Trạng thái', type: 'status', width: '140px' },
      { key: 'lastSyncAt', title: 'Sync gần nhất', type: 'datetime', width: '170px' },
      { key: 'scheduleLabel', title: 'Lịch đồng bộ', width: '150px' },
    ]);
  }

  load(): void {
    this.loading.set(true);
    this.api.list({ pageNumber: this.page(), pageSize: this.pageSize() }).subscribe({
      next: (res) => {
        this.connectionMap.clear();
        for (const connection of res.items) {
          this.connectionMap.set(connection.id, connection);
        }
        this.rows.set(res.items.map((connection) => this.toRow(connection)));
        this.total.set(res.total);
        this.loading.set(false);
      },
      error: () => this.loading.set(false),
    });
  }

  onPage(page: number): void {
    this.page.set(page);
    this.load();
  }

  onPageSize(size: number): void {
    this.pageSize.set(size);
    this.page.set(1);
    this.load();
  }

  openCreate(): void {
    this.newName = '';
    this.newType = 'tiktok';
    this.newSubTenantId = '';
    this.newFrequency = 360;
    this.newSourceToken = '';
    this.newIncludeSheets = true;
    this.showCreate = true;
  }

  create(): void {
    if (!this.newName) {
      this.message.warning('Nhập tên kết nối');
      return;
    }

    this.saving = true;
    this.api
      .create({
        name: this.newName,
        type: this.newType,
        subTenantId: this.newSubTenantId || undefined,
        syncFrequencyMinutes: this.newFrequency,
        sourceToken: this.newType === 'lark' ? this.newSourceToken.trim() || undefined : undefined,
        includeSheets: this.newType === 'lark' ? this.newIncludeSheets : undefined,
      })
      .subscribe({
        next: () => {
          this.saving = false;
          this.showCreate = false;
          this.message.success(
            'Đã tạo nguồn dữ liệu — bấm nút Kết nối trên dòng vừa tạo để đăng nhập ' +
              sourceTypeLabel(this.newType) +
              '.',
          );
          this.load();
        },
        error: (err) => {
          this.saving = false;
          this.notifyError(err);
        },
      });
  }

  connect(row: ConnectionRow): void {
    this.hubApi.getAuthUrl(row.type, row.id).subscribe({
      next: (res) => {
        if (res.configured && res.url) {
          window.location.href = res.url;
          return;
        }
        this.message.info(res.message ?? 'BE chưa cấu hình app — không thể kết nối nguồn.');
      },
      error: (err) => this.notifyError(err),
    });
  }

  edit(row: ConnectionRow): void {
    const connection = this.connectionMap.get(row.id);
    if (!connection) return;

    this.editId = connection.id;
    this.editName = connection.name;
    this.editType = connection.type;
    this.editSubTenantId = connection.subTenantId ?? '';
    this.editFrequency = connection.syncFrequencyMinutes;
    this.editSourceToken = connection.sourceToken ?? '';
    this.editIncludeSheets = connection.includeSheets ?? true;
    this.showEdit = true;
  }

  saveEdit(): void {
    const connection = this.connectionMap.get(this.editId);
    if (!connection) return;
    if (!this.editName) {
      this.message.warning('Nhập tên kết nối');
      return;
    }

    this.saving = true;
    this.api
      .update(connection.id, {
        name: this.editName,
        connectorType: connection.connectorType,
        credentialRef: connection.credentialRef,
        subTenantId: this.editSubTenantId || null,
        sourceToken:
          this.editType === 'lark'
            ? this.editSourceToken.trim() || null
            : (connection.sourceToken ?? null),
        includeSheets:
          this.editType === 'lark'
            ? this.editIncludeSheets
            : (connection.includeSheets ?? null),
        scopes: connection.scopes ?? null,
        syncEnabled: connection.syncEnabled,
        syncFrequencyMinutes: this.editFrequency,
      })
      .subscribe({
        next: () => {
          this.saving = false;
          this.showEdit = false;
          this.message.success('Đã cập nhật thông tin nguồn dữ liệu');
          this.load();
        },
        error: (err) => {
          this.saving = false;
          this.notifyError(err);
        },
      });
  }

  test(row: ConnectionRow): void {
    this.api.test(row.id).subscribe({
      next: (res) => {
        if (res.success) {
          this.message.success(res.message);
        } else {
          this.message.error(res.message);
        }
        this.load();
      },
      error: (err) => this.notifyError(err),
    });
  }

  sync(row: ConnectionRow): void {
    this.api.runSync(row.id).subscribe({
      next: (res) => {
        if (res.success) {
          this.message.success(
            `Đồng bộ xong ${res.recordsProcessed} bản ghi / ${res.datasetsSynced} dataset`,
          );
        } else {
          this.message.warning('Đồng bộ có lỗi — xem chi tiết ở tab "Luồng đồng bộ"');
        }
        this.load();
      },
      error: (err) => this.notifyError(err),
    });
  }

  togglePause(row: ConnectionRow): void {
    if (!row.connected) {
      this.message.warning('Nguồn dữ liệu chưa được kết nối — hãy kết nối SSO trước.');
      return;
    }

    const next = row.status === 'paused' ? 'connected' : 'paused';
    this.api.setStatus(row.id, next).subscribe({
      next: () => {
        this.message.success(next === 'paused' ? 'Đã tạm dừng đồng bộ' : 'Đã bật đồng bộ định kỳ');
        this.load();
      },
      error: (err) => this.notifyError(err),
    });
  }

  disconnect(row: ConnectionRow): void {
    this.api.disconnect(row.id).subscribe({
      next: () => {
        this.message.success('Đã ngắt kết nối nguồn dữ liệu — đồng bộ định kỳ đã dừng.');
        this.load();
      },
      error: (err) => this.notifyError(err),
    });
  }

  confirmDisconnect(row: ConnectionRow): void {
    this.modal.confirm({
      nzTitle: 'Ngắt kết nối nguồn này?',
      nzContent: 'Đồng bộ định kỳ sẽ dừng — cần kết nối lại để đồng bộ tiếp.',
      nzOkText: 'Ngắt kết nối',
      nzOkDanger: true,
      nzCancelText: 'Hủy',
      nzOnOk: () => this.disconnect(row),
    });
  }

  confirmRemove(row: ConnectionRow): void {
    this.modal.confirm({
      nzTitle: 'Xóa nguồn dữ liệu này?',
      nzContent: `Kết nối "${row.name}" sẽ bị xoá khỏi danh sách nguồn dữ liệu.`,
      nzOkText: 'Xóa',
      nzOkDanger: true,
      nzCancelText: 'Hủy',
      nzOnOk: () => this.remove(row),
    });
  }

  preview(row: ConnectionRow): void {
    this.previewName = row.name;
    this.previewItems = [];
    this.previewError = '';
    this.previewLoading = true;
    this.showPreview = true;

    this.api.preview(row.id).subscribe({
      next: (res) => {
        this.previewItems = res.datasets ?? [];
        this.previewLoading = false;
      },
      error: (err) => {
        this.previewError =
          err instanceof Error && err.message ? err.message : 'Xem trước thất bại.';
        this.previewLoading = false;
      },
    });
  }

  openLogs(row: ConnectionRow): void {
    this.logsForName = row.name;
    this.logsConnectionId = row.id;
    this.showLogs = true;
    this.reloadLogs();
  }

  reloadLogs(): void {
    if (!this.logsConnectionId) return;

    this.logsLoading = true;
    this.api.requestLogs(this.logsConnectionId).subscribe({
      next: (res) => {
        this.logRows = res ?? [];
        this.logsLoading = false;
      },
      error: () => {
        this.logRows = [];
        this.logsLoading = false;
      },
    });
  }

  remove(row: ConnectionRow): void {
    this.api.remove(row.id).subscribe({
      next: () => {
        this.message.success('Đã xóa kết nối');
        this.load();
      },
      error: (err) => this.notifyError(err),
    });
  }

  private toRow(connection: Connection): ConnectionRow {
    return {
      id: connection.id,
      name: connection.name,
      accountName: connection.externalAccountName,
      type: connection.type,
      typeLabel: sourceTypeLabel(connection.type),
      status: connection.status,
      lastSyncAt: connection.lastSyncAt,
      scheduleLabel: connection.scheduleLabel,
      connected: connection.hasToken,
    };
  }

  private handleConnectResult(): void {
    const result = this.route.snapshot.queryParamMap.get('connect');
    if (!result) return;

    if (result === 'success') {
      this.message.success('Đã kết nối nguồn dữ liệu thành công — giờ có thể kiểm tra và đồng bộ.');
    } else {
      this.message.error(
        this.route.snapshot.queryParamMap.get('message') ?? 'Kết nối nguồn dữ liệu thất bại.',
      );
    }

    void this.router.navigate([], {
      queryParams: { connect: null, message: null, connectionId: null },
      queryParamsHandling: 'merge',
      replaceUrl: true,
    });
  }

  private notifyError(err: unknown): void {
    this.message.error(err instanceof Error && err.message ? err.message : 'Thao tác thất bại.');
  }
}
