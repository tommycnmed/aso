import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { ThemeService } from '@fe/core-ui';
import { AgGridAngular } from 'ag-grid-angular';
import {
  AllCommunityModule,
  CellClassParams,
  ColDef,
  ModuleRegistry,
  SortChangedEvent,
  themeQuartz,
  ValueFormatterParams,
} from 'ag-grid-community';
import { NzPaginationModule } from 'ng-zorro-antd/pagination';
import { formatValue } from '../format';
import { Cell, QuerySort, TabularColumn, TabularResult, WidgetConfig, WidgetRenderer, WidgetVisual } from '../models';

ModuleRegistry.registerModules([AllCommunityModule]);

export type TablePageRequest = (page: { offset: number; limit: number; sort: QuerySort[] }) => void;

type Row = Cell[];

const NUMERIC = new Set(['integer', 'decimal', 'money', 'percent']);
const SUMMABLE = new Set(['integer', 'money']);

export const DEFAULT_PAGE_SIZE = 50;

export function columnDef(col: TabularColumn, index: number, visual: WidgetVisual | null | undefined, sortable: boolean): ColDef<Row> {
  const rules = (visual?.conditionalFormat ?? []).filter((r) => r.field === col.key);
  const isNumber = NUMERIC.has(col.type);
  return {
    colId: col.key,
    headerName: col.label,
    valueGetter: (p) => p.data?.[index] ?? null,
    valueFormatter: (p: ValueFormatterParams<Row>) =>
      formatValue(p.value, isNumber && col.role === 'measure' ? visual?.numberFormat ?? col.format : col.format, col.type),
    type: isNumber ? 'rightAligned' : undefined,
    sortable,
    minWidth: 100,
    cellClassRules: rules.length === 0 ? undefined : Object.fromEntries(
      (['success', 'warning', 'danger'] as const).map((style) => [
        `fe-dd-cell--${style}`,
        (p: CellClassParams<Row>) => rules.some((r) => r.style === style && compare(p.value, r.op, r.value)),
      ]),
    ),
  };
}

function compare(value: unknown, op: string, target: number | string): boolean {
  if (value === null || value === undefined) return false;
  const a = typeof target === 'number' ? Number(value) : String(value);
  switch (op) {
    case '>': return a > target;
    case '>=': return a >= target;
    case '<': return a < target;
    case '<=': return a <= target;
    case '=': return a === target;
    case '!=': return a !== target;
    default: return false;
  }
}

export function pivotResult(result: TabularResult, rowDimCount: number): { columns: TabularColumn[]; rows: Row[] } {
  const breakdownIndex = rowDimCount;
  const measureIndexes = result.columns.map((c, i) => (c.role === 'measure' ? i : -1)).filter((i) => i >= 0);
  const pivotValues: string[] = [];
  for (const row of result.rows) {
    const v = String(row[breakdownIndex] ?? '(trống)');
    if (!pivotValues.includes(v)) pivotValues.push(v);
  }
  const columns: TabularColumn[] = [
    ...result.columns.slice(0, rowDimCount),
    ...pivotValues.flatMap((pv) => measureIndexes.map((mi) => ({
      ...result.columns[mi],
      key: `${pv}__${result.columns[mi].key}`,
      label: measureIndexes.length > 1 ? `${pv} · ${result.columns[mi].label}` : pv,
    }))),
  ];
  const byKey = new Map<string, Row>();
  for (const row of result.rows) {
    const key = JSON.stringify(row.slice(0, rowDimCount));
    const out = byKey.get(key) ?? [...row.slice(0, rowDimCount), ...new Array(pivotValues.length * measureIndexes.length).fill(null)];
    byKey.set(key, out);
    const pi = pivotValues.indexOf(String(row[breakdownIndex] ?? '(trống)'));
    measureIndexes.forEach((mi, k) => (out[rowDimCount + pi * measureIndexes.length + k] = row[mi]));
  }
  return { columns, rows: [...byKey.values()] };
}

@Component({
  selector: 'fe-dd-table-widget',
  standalone: true,
  imports: [AgGridAngular, NzPaginationModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="fe-dd-table">
      <ag-grid-angular
        class="fe-dd-table__grid"
        [theme]="theme()"
        [rowData]="grid().rows"
        [columnDefs]="grid().columns"
        [pinnedBottomRowData]="grid().totals"
        [defaultColDef]="defaultColDef"
        [suppressMultiSort]="true"
        [animateRows]="false"
        (sortChanged)="onSort($event)"
      />
      @if (serverPaging() && (data()?.total ?? 0) > pageSize()) {
        <nz-pagination
          class="fe-dd-table__pager"
          nzSize="small"
          [nzTotal]="data()?.total ?? 0"
          [nzPageSize]="pageSize()"
          [nzPageIndex]="pageIndex()"
          (nzPageIndexChange)="goTo($event)"
          [nzShowTotal]="totalTpl"
        />
        <ng-template #totalTpl let-total>{{ total }} dòng</ng-template>
      }
    </div>
  `,
  styles: [`
    :host { display: block; height: 100%; }
    .fe-dd-table { display: flex; flex-direction: column; height: 100%; min-height: 200px; gap: 8px; }
    .fe-dd-table__grid { flex: 1; min-height: 160px; }
    .fe-dd-table__pager { align-self: flex-end; }
    :host ::ng-deep .fe-dd-cell--success { color: var(--fe-success, #389e0d); font-weight: 500; }
    :host ::ng-deep .fe-dd-cell--warning { color: var(--fe-warning, #d48806); font-weight: 500; }
    :host ::ng-deep .fe-dd-cell--danger { color: var(--fe-danger, #cf1322); font-weight: 500; }
  `],
})
export class TableWidgetComponent implements WidgetRenderer {
  readonly config = input.required<WidgetConfig>();
  readonly data = input<TabularResult | null>(null);
  readonly pageRequest = input<TablePageRequest | null>(null);

  private readonly themeService = inject(ThemeService);

  protected readonly theme = computed(() => themeQuartz.withParams({
    fontSize: 13,
    headerFontWeight: 600,
    rowHeight: 36,
    headerHeight: 38,
    backgroundColor: 'var(--fe-surface)',
    foregroundColor: 'var(--fe-ink)',
    headerBackgroundColor: 'var(--fe-surface-2)',
    headerTextColor: 'var(--fe-ink)',
    borderColor: 'var(--fe-border)',
    accentColor: 'var(--fe-primary)',
    browserColorScheme: this.themeService.isDark() ? 'dark' : 'light',
  }));
  protected readonly defaultColDef: ColDef<Row> = { resizable: true, flex: 1 };

  private sort: QuerySort[] = [];

  protected readonly serverPaging = computed(() => this.config().type === 'table' && !!this.pageRequest());

  protected readonly pageSize = computed(() => this.config().query?.limit ?? DEFAULT_PAGE_SIZE);

  protected readonly pageIndex = computed(() => Math.floor((this.config().query?.offset ?? 0) / this.pageSize()) + 1);

  protected readonly grid = computed(() => {
    const data = this.data();
    const config = this.config();
    if (!data) return { columns: [] as ColDef<Row>[], rows: [] as Row[], totals: [] as Row[] };

    const shaped = config.type === 'pivot' && !data.meta?.pivoted
      ? pivotResult(data, config.query?.dimensions?.length ?? 1)
      : { columns: data.columns, rows: data.rows };
    const sortable = config.type !== 'table' || !!this.pageRequest();
    const columns = shaped.columns.map((c, i) => ({
      ...columnDef(c, i, config.visual, sortable),
      ...(config.type === 'table' && this.pageRequest() ? { comparator: () => 0 } : {}),
    }));

    let totals: Row[] = [];
    if (config.type !== 'table' && shaped.rows.length > 1) {
      const total: Row = shaped.columns.map((c, i) =>
        c.role === 'measure' && SUMMABLE.has(c.type) ? shaped.rows.reduce((s, r) => s + (Number(r[i]) || 0), 0) : null);
      const firstLabel = shaped.columns.findIndex((c) => c.role !== 'measure');
      if (firstLabel >= 0) total[firstLabel] = 'Tổng';
      totals = [total];
    }
    return { columns, rows: shaped.rows, totals };
  });

  protected onSort(event: SortChangedEvent<Row>): void {
    const request = this.pageRequest();
    if (!request || this.config().type !== 'table') return;
    this.sort = event.api.getColumnState()
      .filter((c) => c.sort)
      .map((c) => ({ field: c.colId, dir: c.sort as 'asc' | 'desc' }));
    request({ offset: 0, limit: this.pageSize(), sort: this.sort });
  }

  protected goTo(page: number): void {
    this.pageRequest()?.({ offset: (page - 1) * this.pageSize(), limit: this.pageSize(), sort: this.sort });
  }
}
