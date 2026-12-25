import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { ThemeService } from '@fe/core-ui';
import { NgxEchartsDirective, provideEchartsCore } from 'ngx-echarts';
import { tabularToEChartsOption } from '../adapters/echarts.adapter';
import { ChartPoint, TabularResult, WidgetConfig, WidgetRenderer } from '../models';

@Component({
  selector: 'fe-dd-chart-widget',
  standalone: true,
  imports: [NgxEchartsDirective],
  providers: [provideEchartsCore({ echarts: () => import('echarts') })],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<div class="fe-dd-chart" echarts [options]="option()" [theme]="echartsTheme()" [autoResize]="true" (chartClick)="onChartClick($event)"></div>`,
  styles: [`
    :host { display: block; height: 100%; min-height: 160px; }
    .fe-dd-chart { width: 100%; height: 100%; min-height: 160px; }
  `],
})
export class ChartWidgetComponent implements WidgetRenderer {
  readonly config = input.required<WidgetConfig>();
  readonly data = input<TabularResult | null>(null);
  readonly onPointClick = input<((point: ChartPoint) => void) | null>(null);

  private readonly themeService = inject(ThemeService);

  protected readonly echartsTheme = computed(() => (this.themeService.isDark() ? 'dark' : 'default'));

  protected readonly option = computed(() => {
    const data = this.data();
    if (!data) return {};
    const option = tabularToEChartsOption(this.config().type, data, this.config().visual);
    return this.themeService.isDark() ? { ...option, backgroundColor: 'transparent' } : option;
  });

  protected onChartClick(event: unknown): void {
    const handler = this.onPointClick();
    const result = this.data();
    if (!handler || !result) return;

    const params = event as { dataIndex?: number; name?: string; seriesName?: string };
    if (params.dataIndex === undefined) return;

    const groups = result.columns.map((c, i) => ({ c, i })).filter((x) => x.c.role !== 'measure');
    const primary = groups[0];
    const value = groups.length > 1 && params.seriesName
      ? params.seriesName
      : result.rows[params.dataIndex]?.[primary?.i ?? 0] ?? params.name;
    handler({
      field: primary?.c.key,
      value,
      label: params.name ?? String(value ?? ''),
      series: params.seriesName,
    });
  }
}
