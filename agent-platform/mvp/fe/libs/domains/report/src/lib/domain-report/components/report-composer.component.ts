import { Component, Input, OnChanges, Output, EventEmitter, SimpleChanges, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzDrawerModule } from 'ng-zorro-antd/drawer';
import { NzIconModule } from 'ng-zorro-antd/icon';
import { NzInputModule } from 'ng-zorro-antd/input';
import { NzMessageService } from 'ng-zorro-antd/message';
import { NzSelectModule } from 'ng-zorro-antd/select';
import { NzSpinModule } from 'ng-zorro-antd/spin';
import { AuthService } from '@fe/core-auth';
import { DEPARTMENTS, DepartmentCode } from '@fe/core-models';
import { ReportApiService } from '../report-api.service';
import { ReportDataService } from '../report-data.service';
import {
  REPORT_PERIOD_OPTIONS,
  Report,
  ReportBlock,
  ReportContent,
  ReportKpiBlock,
  ReportPeriod,
  ReportTableBlock,
} from '../models';
import {
  DEFAULT_KPI_KEYS,
  REPORT_KPI_CATALOG,
  REPORT_TABLE_SOURCES,
  ReportDashboardData,
  ReportTableSource,
  buildKpiItems,
  buildTableBlock,
  formatReportValue,
  kpiItemChange,
  newBlockId,
  tableColumnsFor,
} from '../report-blocks';

@Component({
  selector: 'fe-report-composer',
  standalone: true,
  imports: [
    FormsModule,
    NzButtonModule,
    NzDrawerModule,
    NzIconModule,
    NzInputModule,
    NzSelectModule,
    NzSpinModule,
  ],
  templateUrl: './report-composer.component.html',
  styleUrl: './report-composer.component.scss',
})
export class ReportComposerComponent implements OnChanges {
  private readonly api = inject(ReportApiService);
  private readonly dataApi = inject(ReportDataService);
  private readonly auth = inject(AuthService);
  private readonly message = inject(NzMessageService);

  @Input() visible = false;
  @Input() report: Report | null = null;
  @Output() readonly visibleChange = new EventEmitter<boolean>();
  @Output() readonly saved = new EventEmitter<Report>();

  protected readonly isAdmin = computed(
    () => this.auth.hasRole('tenant_admin') || this.auth.hasRole('sub_tenant_admin'),
  );
  protected readonly editing = computed(() => !!this.report);

  protected readonly periodOptions = REPORT_PERIOD_OPTIONS;
  protected readonly departments = DEPARTMENTS;
  protected readonly kpiCatalog = REPORT_KPI_CATALOG;
  protected readonly tableSources = REPORT_TABLE_SOURCES;
  protected readonly formatReportValue = formatReportValue;
  protected readonly kpiItemChange = kpiItemChange;

  protected title = '';
  protected description = '';
  protected period: ReportPeriod = '30d';
  protected departmentCode: DepartmentCode | null = null;

  protected readonly blocks = signal<ReportBlock[]>([]);
  protected readonly kpiKeys = signal<Record<string, string[]>>({});

  protected readonly dashboardData = signal<ReportDashboardData | null>(null);
  protected readonly loadingData = signal(false);
  protected readonly saving = signal(false);

  ngOnChanges(changes: SimpleChanges): void {
    if (changes['visible'] && this.visible) this.init();
  }

  private init(): void {
    const editing = this.report;
    this.title = editing?.title ?? '';
    this.description = editing?.description ?? '';
    this.period = (editing?.period as ReportPeriod) ?? '30d';
    this.departmentCode = (this.auth.localProfile()?.departmentCode as DepartmentCode | undefined) ?? null;

    if (editing?.content?.blocks) {
      this.blocks.set(this.cloneBlocks(editing.content.blocks));
      this.kpiKeys.set(this.extractKpiKeys(editing.content.blocks));
      this.dashboardData.set(null);
    } else {
      this.blocks.set([]);
      this.kpiKeys.set({});
      this.dashboardData.set(null);
    }

    this.loadData(!editing);
  }

  private cloneBlocks(blocks: ReportBlock[]): ReportBlock[] {
    return blocks.map((b) => ({ ...b, id: b.id || newBlockId() }));
  }

  private extractKpiKeys(blocks: ReportBlock[]): Record<string, string[]> {
    const map: Record<string, string[]> = {};
    for (const block of blocks) {
      if (block.type === 'kpi') map[block.id] = block.items.map((i) => i.key);
    }
    return map;
  }

  private loadData(addDefaultKpiBlock: boolean): void {
    this.loadingData.set(true);
    this.dataApi.overview({ period: this.period }).subscribe({
      next: (data) => {
        this.dashboardData.set(data);
        this.loadingData.set(false);
        if (addDefaultKpiBlock && !this.blocks().length) this.addKpiBlock(DEFAULT_KPI_KEYS);
      },
      error: () => {
        this.dashboardData.set(null);
        this.loadingData.set(false);
        this.message.warning('Chưa tải được số liệu dashboard — có thể thêm khối nhận xét và nhập tay.');
      },
    });
  }

  protected addKpiBlock(keys: string[] = DEFAULT_KPI_KEYS): void {
    const data = this.dashboardData();
    const block: ReportKpiBlock = {
      id: newBlockId(),
      type: 'kpi',
      title: 'Chỉ số tổng quan',
      items: data ? buildKpiItems(data.kpis, keys) : [],
    };
    this.blocks.update((list) => [...list, block]);
    this.kpiKeys.update((map) => ({ ...map, [block.id]: keys }));
  }

  protected addTextBlock(): void {
    this.blocks.update((list) => [
      ...list,
      { id: newBlockId(), type: 'text', title: 'Nhận xét', content: '' },
    ]);
  }

  protected addTableBlock(source: ReportTableSource = 'topProducts'): void {
    const data = this.dashboardData();
    if (!data) {
      this.message.warning('Chưa tải được số liệu dashboard — thử lại sau khi dữ liệu sẵn sàng.');
      return;
    }
    this.blocks.update((list) => [...list, buildTableBlock(source, data)]);
  }

  protected removeBlock(id: string): void {
    this.blocks.update((list) => list.filter((b) => b.id !== id));
    this.kpiKeys.update((map) => {
      const next = { ...map };
      delete next[id];
      return next;
    });
  }

  protected updateKpiKeys(blockId: string, keys: string[]): void {
    this.kpiKeys.update((map) => ({ ...map, [blockId]: keys }));
    const data = this.dashboardData();
    this.blocks.update((list) =>
      list.map((b) => (b.id === blockId && b.type === 'kpi' ? { ...b, items: data ? buildKpiItems(data.kpis, keys) : [] } : b)),
    );
  }

  protected updateTableSource(blockId: string, source: ReportTableSource): void {
    const data = this.dashboardData();
    this.blocks.update((list) =>
      list.map((b) =>
        b.id === blockId && b.type === 'table'
          ? {
              ...b,
              source,
              columns: tableColumnsFor(source),
              rows: data ? buildTableBlock(source, data).rows : [],
            }
          : b,
      ),
    );
  }

  protected updateTextContent(blockId: string, content: string): void {
    this.blocks.update((list) =>
      list.map((b) => (b.id === blockId && b.type === 'text' ? { ...b, content } : b)),
    );
  }

  protected updateBlockTitle(blockId: string, title: string): void {
    this.blocks.update((list) => list.map((b) => (b.id === blockId ? { ...b, title } : b)));
  }

  protected onPeriodChange(): void {
    this.loadData(false);
  }

  protected refreshSnapshots(): void {
    const data = this.dashboardData();
    if (!data) {
      this.message.warning('Chưa có dữ liệu dashboard để chụp lại.');
      return;
    }
    const keys = this.kpiKeys();
    this.blocks.update((list) =>
      list.map((b) => {
        if (b.type === 'kpi') return { ...b, items: buildKpiItems(data.kpis, keys[b.id] ?? DEFAULT_KPI_KEYS) };
        if (b.type === 'table' && b.source) {
          const rebuilt = buildTableBlock(b.source as ReportTableSource, data);
          return { ...b, columns: rebuilt.columns, rows: rebuilt.rows };
        }
        return b;
      }),
    );
    this.message.success('Đã chụp lại số liệu mới nhất từ dashboard.');
  }

  protected rowPreview(block: ReportTableBlock): Record<string, unknown>[] {
    return block.rows.slice(0, 3);
  }

  protected save(): void {
    if (!this.title.trim()) {
      this.message.warning('Nhập tiêu đề báo cáo.');
      return;
    }
    if (this.isAdmin() && !this.editing() && !this.departmentCode) {
      this.message.warning('Chọn phòng ban sở hữu báo cáo.');
      return;
    }

    const content: ReportContent = { blocks: this.blocks() };
    const payload = {
      title: this.title.trim(),
      description: this.description.trim() || null,
      period: this.period,
      content,
      departmentCode: this.isAdmin() && !this.editing() ? this.departmentCode : null,
    };

    this.saving.set(true);
    const op = this.report ? this.api.update(this.report.id, payload) : this.api.create(payload);
    op.subscribe({
      next: (report) => {
        this.saving.set(false);
        this.saved.emit(report);
      },
      error: (err: unknown) => {
        this.saving.set(false);
        this.message.error(err instanceof Error ? err.message : 'Không lưu được báo cáo.');
      },
    });
  }

  protected close(): void {
    this.visibleChange.emit(false);
  }
}
