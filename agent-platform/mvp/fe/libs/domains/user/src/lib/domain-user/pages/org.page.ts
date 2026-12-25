import { Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { NzIconModule } from 'ng-zorro-antd/icon';
import { NzMessageService } from 'ng-zorro-antd/message';
import { NzTabsModule } from 'ng-zorro-antd/tabs';
import { NzTreeModule, NzTreeNode, NzTreeNodeOptions } from 'ng-zorro-antd/tree';
import { AuthService } from '@fe/core-auth';
import { OrgApiService } from '../org-api.service';
import { OrgScope, OrgTreeNode, OrgUnitType } from '../models';
import { OrgProfilePanelComponent } from '../components/org-profile-panel.component';
import { OrgSubTenantsPanelComponent } from '../components/org-sub-tenants-panel.component';
import { OrgUsersPanelComponent } from '../components/org-users-panel.component';

interface OrgTab {
  key: string;
  label: string;
}

interface SelectedUnit {
  key: string;
  type: OrgUnitType;
  id: string;
  name: string;
  subTenantId: string | null;
  departmentCode: string | null;
}

@Component({
  selector: 'fe-org-page',
  standalone: true,
  imports: [
    NzIconModule,
    NzTabsModule,
    NzTreeModule,
    OrgProfilePanelComponent,
    OrgSubTenantsPanelComponent,
    OrgUsersPanelComponent,
  ],
  templateUrl: './org.page.html',
  styleUrl: './org.page.scss',
})
export class OrgPage {
  private readonly api = inject(OrgApiService);
  private readonly auth = inject(AuthService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly message = inject(NzMessageService);

  protected readonly isTenantAdmin = this.auth.hasRole('tenant_admin');
  protected readonly isSubTenantAdmin = this.auth.hasRole('sub_tenant_admin');
  protected readonly isAdmin = this.isTenantAdmin || this.isSubTenantAdmin;
  protected readonly isDeptManager = !this.isAdmin && this.auth.hasRole('department_manager');

  protected readonly treeNodes = signal<NzTreeNodeOptions[]>([]);
  protected readonly loadingTree = signal(false);
  protected readonly treeVersion = signal(0);
  protected readonly treeRenderKeys = computed(() => [`v${this.treeVersion()}`]);
  protected readonly selected = signal<SelectedUnit | null>(null);
  protected readonly activeTab = signal('profile');

  private readonly units = new Map<string, SelectedUnit>();

  protected readonly tabs = computed<OrgTab[]>(() => {
    const unit = this.selected();
    if (!unit) return [];

    if (unit.type === 'tenant') {
      return this.isTenantAdmin
        ? [
            { key: 'profile', label: 'Thông tin' },
            { key: 'sub-tenants', label: 'Công ty con' },
            { key: 'users', label: 'Người dùng' },
          ]
        : [{ key: 'users', label: 'Người dùng' }];
    }

    if (unit.type === 'sub_tenant') {
      return [
        { key: 'profile', label: 'Thông tin' },
        { key: 'users', label: 'Người dùng' },
      ];
    }

    return [{ key: 'users', label: 'Người dùng' }];
  });

  protected readonly userScope = computed<OrgScope>(() => {
    const unit = this.selected();
    if (!unit) return { type: 'tenant' };
    return {
      type: unit.type,
      subTenantId: unit.subTenantId,
      departmentCode: unit.departmentCode,
    };
  });

  constructor() {
    this.loadTree();
  }

  loadTree(): void {
    this.loadingTree.set(true);
    this.api.tree().subscribe({
      next: (root) => {
        this.units.clear();
        this.treeNodes.set([this.toTreeNode(root)]);
        this.treeVersion.update((version) => version + 1);
        this.loadingTree.set(false);
        this.restoreSelection();
      },
      error: (err: unknown) => {
        this.loadingTree.set(false);
        this.message.error(err instanceof Error ? err.message : 'Không tải được cây tổ chức');
      },
    });
  }

  onTreeClick(node: NzTreeNode | null | undefined): void {
    if (!node) return;
    this.selectByKey(String(node.key));
  }

  protected readonly activeTabIndex = computed(() => {
    const index = this.tabs().findIndex((tab) => tab.key === this.activeTab());
    return index < 0 ? 0 : index;
  });

  onTabIndexChange(index: number): void {
    const tab = this.tabs()[index];
    if (tab) this.activeTab.set(tab.key);
  }

  private selectByKey(key: string): void {
    const unit = this.units.get(key);
    if (!unit) return;

    this.selected.set(unit);
    const tabs = this.tabs();
    if (!tabs.some((tab) => tab.key === this.activeTab())) {
      this.activeTab.set(tabs[0]?.key ?? 'users');
    }

    void this.router.navigate([], {
      relativeTo: this.route,
      queryParams: { node: key },
      replaceUrl: true,
    });
  }

  private restoreSelection(): void {
    const requested = this.route.snapshot.queryParamMap.get('node');
    if (requested && this.units.has(requested)) {
      this.selectByKey(requested);
      return;
    }

    const first = this.treeNodes()[0];
    if (first) this.selectByKey(String(first.key));
  }

  private toTreeNode(node: OrgTreeNode): NzTreeNodeOptions {
    const key = this.buildKey(node);
    this.units.set(key, {
      key,
      type: node.type,
      id: node.id,
      name: node.name,
      subTenantId: node.subTenantId ?? (node.type === 'sub_tenant' ? node.id : null),
      departmentCode: node.type === 'department' ? node.code : null,
    });

    const children = (node.children ?? []).map((child) => this.toTreeNode(child));
    return {
      title: `${node.name} (${node.userCount})`,
      key,
      isLeaf: children.length === 0,
      children,
      expanded: true,
    };
  }

  private buildKey(node: OrgTreeNode): string {
    if (node.type === 'department') {
      return `dept:${node.code}:${node.subTenantId ?? 'all'}`;
    }
    return `${node.type}:${node.id}`;
  }
}
