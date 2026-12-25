import { Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { NzTabsModule } from 'ng-zorro-antd/tabs';
import { SourcesPanelComponent } from '../components/sources-panel.component';
import { DatasetsPanelComponent } from '../components/datasets-panel.component';
import { ManagePanelComponent } from '../components/manage-panel.component';
import { SyncFlowPanelComponent } from '../components/sync-flow-panel.component';
import { DepartmentsPanelComponent } from '../components/departments-panel.component';

export type DataHubTabKey = 'sources' | 'datasets' | 'manage' | 'sync' | 'departments';

@Component({
  selector: 'fe-data-hub-page',
  standalone: true,
  imports: [
    NzTabsModule,
    SourcesPanelComponent,
    DatasetsPanelComponent,
    ManagePanelComponent,
    SyncFlowPanelComponent,
    DepartmentsPanelComponent,
  ],
  templateUrl: './data-hub.page.html',
  styleUrl: './data-hub.page.scss',
})
export class DataHubPage {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);

  protected readonly tabs: { key: DataHubTabKey; label: string }[] = [
    { key: 'sources', label: 'Nguồn dữ liệu' },
    { key: 'datasets', label: 'Dữ liệu thu thập' },
    { key: 'manage', label: 'Quản lý dữ liệu' },
    { key: 'sync', label: 'Luồng đồng bộ' },
    { key: 'departments', label: 'Dữ liệu theo phòng ban' },
  ];

  protected readonly activeTab = signal<DataHubTabKey>(this.initialTab());

  protected readonly activeTabIndex = computed(() => {
    const index = this.tabs.findIndex((tab) => tab.key === this.activeTab());
    return index < 0 ? 0 : index;
  });

  onTabIndexChange(index: number): void {
    const tab = this.tabs[index];
    if (!tab) return;

    this.activeTab.set(tab.key);
    this.router.navigate([], {
      queryParams: { tab: tab.key },
      queryParamsHandling: 'merge',
      replaceUrl: true,
    });
  }

  private initialTab(): DataHubTabKey {
    const value = this.route.snapshot.queryParamMap.get('tab');
    return this.tabs.some((tab) => tab.key === value) ? (value as DataHubTabKey) : 'sources';
  }
}
