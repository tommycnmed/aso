import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { NzIconModule } from 'ng-zorro-antd/icon';
import { NgxEchartsDirective, provideEchartsCore } from 'ngx-echarts';
import type { EChartsOption } from 'echarts';
import { formatValue, percentChange } from '../format';
import { Cell, TabularResult, WidgetConfig, WidgetRenderer } from '../models';

@Component({
  selector: 'fe-dd-kpi-widget',
  standalone: true,
  imports: [NzIconModule, NgxEchartsDirective],
  providers: [provideEchartsCore({ echarts: () => import('echarts') })],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="fe-dd-kpi">
      <div class="fe-dd-kpi__value" [title]="rawValue()">{{ display() }}</div>
      @if (delta(); as d) {
        <div class="fe-dd-kpi__delta" [class.is-good]="d.good" [class.is-bad]="!d.good">
          <span nz-icon [nzType]="d.up ? 'arrow-up' : 'arrow-down'"></span>
          {{ d.text }} <span class="fe-dd-kpi__muted">so với kỳ trước</span>
        </div>
      }
      @if (target(); as t) {
        <div class="fe-dd-kpi__target">
          <div class="fe-dd-kpi__bar"><span [style.width.%]="t.width"></span></div>
          <span class="fe-dd-kpi__muted">{{ t.text }}</span>
        </div>
      }
      @if (sparkline(); as option) {
        <div class="fe-dd-kpi__spark" echarts [options]="option" [autoResize]="true"></div>
      }
    </div>
  `,
  styles: [`
    :host { display: block; height: 100%; }
    .fe-dd-kpi { display: flex; flex-direction: column; justify-content: center; height: 100%; gap: 6px; }
    .fe-dd-kpi__value { font-size: 28px; font-weight: 600; line-height: 1.2; color: var(--fe-ink, #1f1f1f); }
    .fe-dd-kpi__delta { font-size: 13px; }
    .fe-dd-kpi__delta.is-good { color: #389e0d; }
    .fe-dd-kpi__delta.is-bad { color: #cf1322; }
    .fe-dd-kpi__muted { color: var(--fe-ink-3, #8c8c8c); font-size: 12px; }
    .fe-dd-kpi__target { display: flex; align-items: center; gap: 8px; }
    .fe-dd-kpi__bar { flex: 1; height: 6px; border-radius: 3px; background: var(--fe-border, #f0f0f0); overflow: hidden; }
    .fe-dd-kpi__bar span { display: block; height: 100%; background: var(--fe-primary, #1677ff); }
    .fe-dd-kpi__spark { height: 40px; }
  `],
})
export class KpiWidgetComponent implements WidgetRenderer {
  readonly config = input.required<WidgetConfig>();
  readonly data = input<TabularResult | null>(null);

  private readonly measureIndexes = computed(() =>
    (this.data()?.columns ?? []).map((c, i) => (c.role === 'measure' ? i : -1)).filter((i) => i >= 0),
  );

  private aggregate(rows: Cell[][] | undefined, index: number | undefined): number | null {
    if (!rows || index === undefined || rows.length === 0) return null;
    const num = (v: Cell) => (v === null || v === undefined || v === '' || Number.isNaN(Number(v)) ? null : Number(v));
    if (rows.length === 1) return num(rows[0][index]);
    return rows.reduce((s, r) => s + (num(r[index]) ?? 0), 0);
  }

  protected readonly value = computed(() => this.aggregate(this.data()?.rows, this.measureIndexes()[0]));

  protected readonly rawValue = computed(() => String(this.value() ?? ''));

  private readonly column = computed(() => this.data()?.columns[this.measureIndexes()[0]]);

  protected readonly display = computed(() => {
    const v = this.value();
    if (v === null) return '—';
    return formatValue(v, this.config().visual?.numberFormat ?? this.column()?.format, this.column()?.type);
  });

  protected readonly delta = computed(() => {
    const previous = this.aggregate(this.data()?.comparison?.rows, this.measureIndexes()[0]);
    const change = percentChange(this.value(), previous);
    if (change === null) return null;
    const up = change >= 0;
    const higherIsBetter = this.config().visual?.higherIsBetter !== false;
    return { up, good: up === higherIsBetter, text: formatValue(Math.abs(change), 'percent:1') };
  });

  protected readonly target = computed(() => {
    const second = this.measureIndexes()[1];
    const target = (second !== undefined ? this.aggregate(this.data()?.rows, second) : null) ?? this.config().visual?.target ?? null;
    const value = this.value();
    if (!target || value === null) return null;
    const ratio = value / target;
    const col = this.column();
    const fmt = this.config().visual?.numberFormat ?? col?.format;
    return {
      width: Math.min(100, Math.max(0, ratio * 100)),
      text: `${formatValue(ratio, 'percent:0')} mục tiêu ${formatValue(target, fmt, col?.type)}`,
    };
  });

  protected readonly sparkline = computed<EChartsOption | null>(() => {
    const data = this.data();
    const timeIndex = data?.columns.findIndex((c) => c.role !== 'measure') ?? -1;
    const m = this.measureIndexes()[0];
    if (!data || timeIndex < 0 || m === undefined || data.rows.length < 2 || this.config().visual?.sparkline === false) return null;
    return {
      grid: { left: 0, right: 0, top: 4, bottom: 0 },
      xAxis: { type: 'category', show: false, data: data.rows.map((r) => String(r[timeIndex])) },
      yAxis: { type: 'value', show: false, scale: true },
      tooltip: { show: false },
      series: [{ type: 'line', data: data.rows.map((r) => Number(r[m]) || 0), showSymbol: false, smooth: true, areaStyle: { opacity: 0.15 }, lineStyle: { width: 2 } }],
    };
  });
}
