import { AfterViewInit, Component, TemplateRef, ViewChild, computed, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Observable } from 'rxjs';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzDropDownModule } from 'ng-zorro-antd/dropdown';
import { NzIconModule } from 'ng-zorro-antd/icon';
import { NzInputModule } from 'ng-zorro-antd/input';
import { NzMenuModule } from 'ng-zorro-antd/menu';
import { NzMessageService } from 'ng-zorro-antd/message';
import { NzModalModule } from 'ng-zorro-antd/modal';
import { NzPopconfirmModule } from 'ng-zorro-antd/popconfirm';
import { NzSelectModule } from 'ng-zorro-antd/select';
import { NzSwitchModule } from 'ng-zorro-antd/switch';
import { NzTagModule } from 'ng-zorro-antd/tag';
import { AuthService } from '@fe/core-auth';
import { DEPARTMENTS } from '@fe/core-models';
import { DataTableColumn, DataTableComponent } from '@fe/shared-ui';
import { AgentApiService } from '../agent-api.service';
import {
  AiConnection,
  AiProviderPreset,
  EffectiveAiConfig,
  SubTenantLite,
} from '../models';

interface ConnectionRow extends Record<string, unknown> {
  id: string;
  label: string;
  providerCode: string;
  providerName: string;
  scopeLabel: string;
  apiKeyHint?: string | null;
  defaultModel?: string | null;
  isManageable: boolean;
  isInherited: boolean;
  isEnabled: boolean;
  lastTestStatus?: string | null;
  lastTestMessage?: string | null;
  lastTestedAtUtc?: string | null;
}

interface ConnectionForm {
  id: string | null;
  label: string;
  providerCode: string;
  baseUrl: string;
  apiKey: string;
  defaultModel: string;
  subTenantId: string | null;
  departmentCode: string | null;
  isEnabled: boolean;
}

@Component({
  selector: 'fe-ai-connections-page',
  standalone: true,
  imports: [
    DatePipe,
    FormsModule,
    NzButtonModule,
    NzDropDownModule,
    NzIconModule,
    NzInputModule,
    NzMenuModule,
    NzModalModule,
    NzPopconfirmModule,
    NzSelectModule,
    NzSwitchModule,
    NzTagModule,
    DataTableComponent,
  ],
  templateUrl: './ai-connections.page.html',
  styleUrl: './ai-connections.page.scss',
})
export class AiConnectionsPage implements AfterViewInit {
  private readonly api = inject(AgentApiService);
  private readonly auth = inject(AuthService);
  private readonly message = inject(NzMessageService);

  @ViewChild('lastTestTpl') lastTestTpl?: TemplateRef<{ $implicit: Record<string, unknown> }>;
  @ViewChild('actionsTpl') actionsTpl?: TemplateRef<{ $implicit: Record<string, unknown> }>;

  protected readonly connections = signal<AiConnection[]>([]);
  protected readonly rows = computed<ConnectionRow[]>(() => this.connections().map((c) => this.toRow(c)));
  protected readonly catalog = signal<AiProviderPreset[]>([]);
  protected readonly effective = signal<EffectiveAiConfig | null>(null);
  protected readonly subTenants = signal<SubTenantLite[]>([]);
  protected readonly loading = signal(false);
  protected readonly saving = signal(false);
  protected readonly testingId = signal<string | null>(null);

  protected readonly departments = DEPARTMENTS;

  protected filterSubTenantId: string | null = null;
  protected filterDepartmentCode: string | null = null;

  protected showModal = false;
  protected form: ConnectionForm = {
    id: null,
    label: '',
    providerCode: '',
    baseUrl: '',
    apiKey: '',
    defaultModel: '',
    subTenantId: null,
    departmentCode: null,
    isEnabled: true,
  };

  protected readonly isAdmin = computed(() => this.auth.hasRole('tenant_admin'));
  protected readonly isSubAdmin = computed(() => this.auth.hasRole('sub_tenant_admin'));
  protected readonly canManage = computed(
    () => this.isAdmin() || this.isSubAdmin() || this.auth.hasRole('department_manager'),
  );

  protected readonly lockedDepartment = computed<string | null>(() => {
    if (this.isAdmin() || this.isSubAdmin()) return null;
    return this.auth.localProfile()?.departmentCode ?? null;
  });

  protected readonly columns = signal<DataTableColumn[]>([]);

  constructor() {
    const profile = this.auth.localProfile();
    if (profile?.departmentCode && !this.auth.hasRole('tenant_admin') && !this.auth.hasRole('sub_tenant_admin')) {
      this.filterDepartmentCode = profile.departmentCode;
    }
    this.loadCatalog();
    this.loadSubTenants();
    this.reload();
  }

  ngAfterViewInit(): void {
    this.columns.set([
      { key: 'label', title: 'Tên kết nối', type: 'text' },
      { key: 'providerName', title: 'Provider', type: 'text' },
      { key: 'scopeLabel', title: 'Phạm vi', type: 'text', width: '220px' },
      { key: 'apiKeyHint', title: 'API key', type: 'text', width: '130px' },
      { key: 'lastTest', title: 'Kiểm tra gần nhất', type: 'custom', custom: this.lastTestTpl, width: '260px' },
    ]);
  }

  private loadCatalog(): void {
    this.api.catalog().subscribe({
      next: (items) => this.catalog.set(items),
      error: () => this.catalog.set([]),
    });
  }

  private loadSubTenants(): void {
    if (!this.isAdmin()) return;
    this.api.listSubTenants().subscribe({
      next: (items) => this.subTenants.set(items.map((s) => ({ id: s.id, name: s.name }))),
      error: () => this.subTenants.set([]),
    });
  }

  reload(): void {
    this.loading.set(true);
    this.api
      .listConnections({ subTenantId: this.filterSubTenantId, departmentCode: this.filterDepartmentCode })
      .subscribe({
        next: (items) => {
          this.connections.set(items);
          this.loading.set(false);
        },
        error: (err) => {
          this.loading.set(false);
          this.fail(err, 'Không tải được danh sách kết nối AI');
        },
      });
    this.loadEffective();
  }

  loadEffective(): void {
    this.api
      .getEffective({ subTenantId: this.filterSubTenantId, departmentCode: this.filterDepartmentCode })
      .subscribe({ next: (eff) => this.effective.set(eff), error: () => this.effective.set(null) });
  }

  private toRow(c: AiConnection): ConnectionRow {
    return {
      id: c.id,
      label: c.label,
      providerCode: c.providerCode,
      providerName: c.providerName,
      scopeLabel: c.scopeLabel,
      apiKeyHint: c.apiKeyHint ?? (c.hasApiKey ? null : 'Không cần key'),
      defaultModel: c.defaultModel,
      isManageable: c.isManageable,
      isInherited: c.isInherited,
      isEnabled: c.isEnabled,
      lastTestStatus: c.lastTestStatus,
      lastTestMessage: c.lastTestMessage,
      lastTestedAtUtc: c.lastTestedAtUtc,
    };
  }

  private emptyForm(): ConnectionForm {
    return {
      id: null,
      label: '',
      providerCode: '',
      baseUrl: '',
      apiKey: '',
      defaultModel: '',
      subTenantId: null,
      departmentCode: null,
      isEnabled: true,
    };
  }

  protected preset(): AiProviderPreset | null {
    return this.catalog().find((p) => p.code === this.form.providerCode) ?? null;
  }

  openCreate(): void {
    this.form = { ...this.emptyForm(), departmentCode: this.lockedDepartment() };
    this.showModal = true;
  }

  openEdit(row: Record<string, unknown>): void {
    const source = this.connections().find((c) => c.id === row['id']);
    if (!source) return;
    this.form = {
      id: source.id,
      label: source.label,
      providerCode: source.providerCode,
      baseUrl: source.baseUrlOverride ?? source.baseUrl,
      apiKey: '',
      defaultModel: source.defaultModel ?? '',
      subTenantId: source.subTenantId ?? null,
      departmentCode: source.departmentCode ?? null,
      isEnabled: source.isEnabled,
    };
    this.showModal = true;
  }

  onProviderChange(code: string | null): void {
    const preset = this.catalog().find((p) => p.code === code);
    if (preset) {
      this.form.baseUrl = preset.baseUrl;
      this.form.defaultModel = preset.defaultModel ?? '';
    }
  }

  modelSuggestions(): { id: string; label: string }[] {
    const preset = this.preset();
    return preset ? preset.models : [];
  }

  save(): void {
    if (!this.form.label.trim()) {
      this.message.warning('Nhập tên gợi nhớ cho kết nối');
      return;
    }
    if (!this.form.providerCode) {
      this.message.warning('Chọn provider AI');
      return;
    }
    this.saving.set(true);

    const isEdit = !!this.form.id;
    const body = {
      label: this.form.label.trim(),
      providerCode: this.form.providerCode,
      baseUrl: this.form.baseUrl || null,
      apiKey: isEdit ? (this.form.apiKey ? this.form.apiKey : null) : this.form.apiKey,
      defaultModel: this.form.defaultModel || null,
      subTenantId: this.form.subTenantId,
      departmentCode: this.form.departmentCode,
      isEnabled: this.form.isEnabled,
    };

    const request$: Observable<unknown> = this.form.id
      ? this.api.updateConnection(this.form.id, body)
      : this.api.createConnection(body);

    request$.subscribe({
      next: () => {
        this.saving.set(false);
        this.showModal = false;
        this.message.success(isEdit ? 'Đã lưu kết nối AI' : 'Đã tạo kết nối AI');
        this.reload();
      },
      error: (err: unknown) => {
        this.saving.set(false);
        this.fail(err, 'Không lưu được kết nối AI');
      },
    });
  }

  remove(row: Record<string, unknown>): void {
    this.api.deleteConnection(row['id'] as string).subscribe({
      next: () => {
        this.message.success('Đã xoá kết nối AI');
        this.reload();
      },
      error: (err) => this.fail(err, 'Không xoá được kết nối AI'),
    });
  }

  test(row: Record<string, unknown>): void {
    const id = row['id'] as string;
    this.testingId.set(id);
    this.api.testConnection(id).subscribe({
      next: (result) => {
        this.testingId.set(null);
        if (result.success) {
          this.message.success(result.message);
        } else {
          this.message.error(result.message);
        }
        this.reload();
      },
      error: (err) => {
        this.testingId.set(null);
        this.fail(err, 'Không kiểm tra được kết nối');
      },
    });
  }

  private fail(err: unknown, fallback: string): void {
    this.message.error(err instanceof Error ? err.message : fallback);
  }
}
