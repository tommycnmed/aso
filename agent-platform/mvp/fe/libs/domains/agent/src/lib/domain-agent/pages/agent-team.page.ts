import { AfterViewInit, Component, TemplateRef, ViewChild, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Observable } from 'rxjs';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzDrawerModule } from 'ng-zorro-antd/drawer';
import { NzDropDownModule } from 'ng-zorro-antd/dropdown';
import { NzIconModule } from 'ng-zorro-antd/icon';
import { NzInputModule } from 'ng-zorro-antd/input';
import { NzMenuModule } from 'ng-zorro-antd/menu';
import { NzMessageService } from 'ng-zorro-antd/message';
import { NzModalModule } from 'ng-zorro-antd/modal';
import { NzPopconfirmModule } from 'ng-zorro-antd/popconfirm';
import { NzSelectModule } from 'ng-zorro-antd/select';
import { NzTabsModule } from 'ng-zorro-antd/tabs';
import { NzTagModule } from 'ng-zorro-antd/tag';
import { AuthService } from '@fe/core-auth';
import { DEPARTMENTS } from '@fe/core-models';
import { DataTableColumn, DataTableComponent, StatusBadgeComponent } from '@fe/shared-ui';
import { AgentApiService } from '../agent-api.service';
import { AiConnectionsPage } from './ai-connections.page';
import {
  AGENT_STATUS_OPTIONS,
  AGENT_TYPE_OPTIONS,
  Agent,
  AgentStatus,
  AgentTeam,
  AiConnection,
  AiProviderModel,
  AiProviderPreset,
  EffectiveAiConfig,
  SubTenantLite,
} from '../models';

interface TeamRow extends Record<string, unknown> {
  id: string;
  name: string;
  scopeLabel: string;
  departmentLabel: string;
  providerConnectionLabel?: string | null;
  model?: string | null;
  status: AgentStatus;
  agentCount: number;
  isManageable: boolean;
}

interface TeamForm {
  name: string;
  description: string;
  subTenantId: string | null;
  departmentCode: string | null;
  providerConnectionId: string | null;
  model: string;
  systemInstruction: string;
  status: AgentStatus;
}

interface AgentForm {
  id: string | null;
  name: string;
  agentType: string;
  role: string;
  providerConnectionId: string | null;
  model: string;
  systemInstruction: string;
  status: AgentStatus;
}

@Component({
  selector: 'fe-agent-team-page',
  standalone: true,
  imports: [
    FormsModule,
    NzButtonModule,
    NzDrawerModule,
    NzDropDownModule,
    NzIconModule,
    NzInputModule,
    NzMenuModule,
    NzModalModule,
    NzPopconfirmModule,
    NzSelectModule,
    NzTabsModule,
    NzTagModule,
    AiConnectionsPage,
    DataTableComponent,
    StatusBadgeComponent,
  ],
  templateUrl: './agent-team.page.html',
  styleUrl: './agent-team.page.scss',
})
export class AgentTeamPage implements AfterViewInit {
  private readonly api = inject(AgentApiService);
  private readonly auth = inject(AuthService);
  private readonly message = inject(NzMessageService);

  @ViewChild('connectionTpl') connectionTpl?: TemplateRef<{ $implicit: Record<string, unknown> }>;
  @ViewChild('statusTpl') statusTpl?: TemplateRef<{ $implicit: Record<string, unknown> }>;
  @ViewChild('teamActionsTpl') teamActionsTpl?: TemplateRef<{ $implicit: Record<string, unknown> }>;

  protected readonly teams = signal<TeamRow[]>([]);
  protected readonly connections = signal<AiConnection[]>([]);
  protected readonly catalog = signal<AiProviderPreset[]>([]);
  protected readonly effective = signal<EffectiveAiConfig | null>(null);
  protected readonly subTenants = signal<SubTenantLite[]>([]);
  protected readonly loading = signal(false);
  protected readonly saving = signal(false);

  protected readonly departments = DEPARTMENTS;
  protected readonly statusOptions = AGENT_STATUS_OPTIONS;
  protected readonly typeOptions = AGENT_TYPE_OPTIONS;

  protected filterSubTenantId: string | null = null;
  protected filterDepartmentCode: string | null = null;

  protected showTeamModal = false;
  protected editingTeamId: string | null = null;
  protected teamForm: TeamForm = {
    name: '',
    description: '',
    subTenantId: null,
    departmentCode: null,
    providerConnectionId: null,
    model: '',
    systemInstruction: '',
    status: 'active',
  };

  protected showAgentsDrawer = false;
  protected drawerTeam = signal<AgentTeam | null>(null);
  protected drawerAgents = signal<Agent[]>([]);
  protected drawerLoading = signal(false);

  protected showAgentModal = false;
  protected agentForm: AgentForm = this.emptyAgentForm();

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

  protected readonly tabs = [
    { key: 'teams' as const, label: 'Đội agent' },
    { key: 'connections' as const, label: 'Kết nối AI' },
  ];
  protected readonly activeTab = signal<'teams' | 'connections'>('teams');
  protected readonly activeTabIndex = computed(() => this.tabs.findIndex((tab) => tab.key === this.activeTab()));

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
      { key: 'name', title: 'Đội agent', type: 'text' },
      { key: 'scopeLabel', title: 'Phạm vi', type: 'text', width: '220px' },
      { key: 'connection', title: 'Kết nối AI / Model', type: 'custom', custom: this.connectionTpl },
      { key: 'status', title: 'Trạng thái', type: 'custom', custom: this.statusTpl, width: '130px' },
      { key: 'agentCount', title: 'Agent', type: 'number', align: 'center', width: '90px' },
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
      .listTeams({ subTenantId: this.filterSubTenantId, departmentCode: this.filterDepartmentCode })
      .subscribe({
        next: (teams) => {
          this.teams.set(teams.map((t) => this.toRow(t)));
          this.loading.set(false);
        },
        error: (err) => {
          this.loading.set(false);
          this.fail(err, 'Không tải được danh sách đội agent');
        },
      });
    this.api
      .listConnections({ subTenantId: this.filterSubTenantId, departmentCode: this.filterDepartmentCode })
      .subscribe({ next: (items) => this.connections.set(items), error: () => this.connections.set([]) });
    this.loadEffective();
  }

  loadEffective(): void {
    this.api
      .getEffective({ subTenantId: this.filterSubTenantId, departmentCode: this.filterDepartmentCode })
      .subscribe({ next: (eff) => this.effective.set(eff), error: () => this.effective.set(null) });
  }

  private toRow(t: AgentTeam): TeamRow {
    return {
      id: t.id,
      name: t.name,
      scopeLabel: t.scopeLabel,
      departmentLabel: t.departmentLabel,
      providerConnectionLabel: t.providerConnectionLabel,
      model: t.model,
      status: t.status,
      agentCount: t.agentCount,
      isManageable: t.isManageable,
    };
  }

  private emptyTeamForm(): TeamForm {
    return {
      name: '',
      description: '',
      subTenantId: null,
      departmentCode: null,
      providerConnectionId: null,
      model: '',
      systemInstruction: '',
      status: 'active',
    };
  }

  openCreateTeam(): void {
    this.editingTeamId = null;
    this.teamForm = { ...this.emptyTeamForm(), departmentCode: this.lockedDepartment() };
    this.showTeamModal = true;
  }

  openEditTeam(row: Record<string, unknown>): void {
    const team = row as unknown as TeamRow;
    const source = this.teams().find((t) => t.id === team.id);
    if (!source) return;
    this.editingTeamId = source.id;
    this.teamForm = {
      name: source.name,
      description: '',
      subTenantId: null,
      departmentCode: null,
      providerConnectionId: null,
      model: source.model ?? '',
      systemInstruction: '',
      status: source.status,
    };
    this.api.listTeams({ subTenantId: this.filterSubTenantId, departmentCode: this.filterDepartmentCode }).subscribe({
      next: (teams) => {
        const full = teams.find((t) => t.id === source.id);
        if (full) {
          this.teamForm = {
            name: full.name,
            description: full.description ?? '',
            subTenantId: full.subTenantId ?? null,
            departmentCode: full.departmentCode ?? null,
            providerConnectionId: full.providerConnectionId ?? null,
            model: full.model ?? '',
            systemInstruction: full.systemInstruction ?? '',
            status: full.status,
          };
        }
      },
    });
    this.showTeamModal = true;
  }

  saveTeam(): void {
    if (!this.teamForm.name.trim()) {
      this.message.warning('Nhập tên đội agent');
      return;
    }
    this.saving.set(true);
    const body = {
      name: this.teamForm.name.trim(),
      description: this.teamForm.description || null,
      subTenantId: this.teamForm.subTenantId,
      departmentCode: this.teamForm.departmentCode,
      providerConnectionId: this.teamForm.providerConnectionId,
      model: this.teamForm.model || null,
      systemInstruction: this.teamForm.systemInstruction || null,
      status: this.teamForm.status,
    };
    const request$: Observable<unknown> = this.editingTeamId
      ? this.api.updateTeam(this.editingTeamId, body)
      : this.api.createTeam(body);
    request$.subscribe({
      next: () => {
        this.saving.set(false);
        this.showTeamModal = false;
        this.message.success(this.editingTeamId ? 'Đã lưu đội agent' : 'Đã tạo đội agent');
        this.reload();
      },
      error: (err: unknown) => {
        this.saving.set(false);
        this.fail(err, 'Không lưu được đội agent');
      },
    });
  }

  deleteTeam(row: Record<string, unknown>): void {
    const team = row as unknown as TeamRow;
    this.api.deleteTeam(team.id).subscribe({
      next: () => {
        this.message.success('Đã xoá đội agent');
        this.reload();
      },
      error: (err) => this.fail(err, 'Không xoá được đội agent'),
    });
  }

  openAgents(row: Record<string, unknown>): void {
    const team = row as unknown as TeamRow;
    this.api.listTeams({ subTenantId: this.filterSubTenantId, departmentCode: this.filterDepartmentCode }).subscribe({
      next: (teams) => {
        const full = teams.find((t) => t.id === team.id) ?? null;
        this.drawerTeam.set(full);
        this.showAgentsDrawer = true;
        this.loadDrawerAgents(team.id);
      },
      error: () => {
        this.drawerTeam.set(null);
        this.showAgentsDrawer = true;
        this.loadDrawerAgents(team.id);
      },
    });
  }

  private loadDrawerAgents(teamId: string): void {
    this.drawerLoading.set(true);
    this.api.listAgents({ teamId }).subscribe({
      next: (agents) => {
        this.drawerAgents.set(agents);
        this.drawerLoading.set(false);
      },
      error: (err) => {
        this.drawerLoading.set(false);
        this.fail(err, 'Không tải được danh sách agent');
      },
    });
  }

  private emptyAgentForm(): AgentForm {
    return {
      id: null,
      name: '',
      agentType: 'assistant',
      role: '',
      providerConnectionId: null,
      model: '',
      systemInstruction: '',
      status: 'active',
    };
  }

  openCreateAgent(): void {
    this.agentForm = this.emptyAgentForm();
    this.showAgentModal = true;
  }

  openEditAgent(agent: Agent): void {
    this.agentForm = {
      id: agent.id,
      name: agent.name,
      agentType: agent.agentType,
      role: agent.role,
      providerConnectionId: agent.providerConnectionId ?? null,
      model: agent.model ?? '',
      systemInstruction: agent.systemInstruction ?? '',
      status: agent.status,
    };
    this.showAgentModal = true;
  }

  saveAgent(): void {
    const team = this.drawerTeam();
    if (!team) return;
    if (!this.agentForm.name.trim()) {
      this.message.warning('Nhập tên agent');
      return;
    }
    this.saving.set(true);
    const body = {
      teamId: team.id,
      name: this.agentForm.name.trim(),
      role: this.agentForm.role || null,
      agentType: this.agentForm.agentType,
      systemInstruction: this.agentForm.systemInstruction || null,
      providerConnectionId: this.agentForm.providerConnectionId,
      model: this.agentForm.model || null,
      status: this.agentForm.status,
    };
    const request$: Observable<unknown> = this.agentForm.id
      ? this.api.updateAgent(this.agentForm.id, body)
      : this.api.createAgent(body);
    request$.subscribe({
      next: () => {
        this.saving.set(false);
        this.showAgentModal = false;
        this.message.success(this.agentForm.id ? 'Đã lưu agent' : 'Đã tạo agent');
        this.loadDrawerAgents(team.id);
        this.reload();
      },
      error: (err: unknown) => {
        this.saving.set(false);
        this.fail(err, 'Không lưu được agent');
      },
    });
  }

  deleteAgent(agent: Agent): void {
    const team = this.drawerTeam();
    this.api.deleteAgent(agent.id).subscribe({
      next: () => {
        this.message.success('Đã xoá agent');
        if (team) this.loadDrawerAgents(team.id);
        this.reload();
      },
      error: (err) => this.fail(err, 'Không xoá được agent'),
    });
  }

  toggleAgentStatus(agent: Agent): void {
    const next: AgentStatus = agent.status === 'active' ? 'paused' : 'active';
    this.api.setAgentStatus(agent.id, next).subscribe({
      next: () => {
        this.message.success(next === 'active' ? 'Đã kích hoạt agent' : 'Đã tạm dừng agent');
        const team = this.drawerTeam();
        if (team) this.loadDrawerAgents(team.id);
      },
      error: (err) => this.fail(err, 'Không đổi được trạng thái agent'),
    });
  }

  goConnections(): void {
    this.activeTab.set('connections');
  }

  onTabIndexChange(index: number): void {
    const tab = this.tabs[index];
    if (tab) this.activeTab.set(tab.key);
  }

  modelSuggestions(connectionId: string | null | undefined): AiProviderModel[] {
    if (!connectionId) return [];
    const connection = this.connections().find((c) => c.id === connectionId);
    if (!connection) return [];
    return this.catalog().find((p) => p.code === connection.providerCode)?.models ?? [];
  }

  typeLabel(agentType: string): string {
    return this.typeOptions.find((t) => t.value === agentType)?.label ?? agentType;
  }

  protected readonly deptLabel = (code: string | null | undefined): string => {
    if (!code) return 'Toàn công ty';
    return this.departments.find((d) => d.code === code)?.label ?? code;
  };

  private fail(err: unknown, fallback: string): void {
    this.message.error(err instanceof Error ? err.message : fallback);
  }
}