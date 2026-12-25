import { ECHART_TYPES } from './adapters/echarts.adapter';
import { registerWidgetComponent } from './registry';
import { ChartWidgetComponent } from './widgets/chart-widget.component';
import { HtmlWidgetComponent } from './widgets/html-widget.component';
import { KpiWidgetComponent } from './widgets/kpi-widget.component';
import { ListWidgetComponent } from './widgets/list-widget.component';
import { TableWidgetComponent } from './widgets/table-widget.component';

export function registerBuiltInWidgetComponents(): void {
  registerWidgetComponent('kpi', KpiWidgetComponent);
  for (const type of ECHART_TYPES) registerWidgetComponent(type, ChartWidgetComponent);
  for (const type of ['table', 'summary_table', 'pivot'] as const) registerWidgetComponent(type, TableWidgetComponent);
  registerWidgetComponent('list', ListWidgetComponent);
  registerWidgetComponent('html', HtmlWidgetComponent);
  registerWidgetComponent('text', HtmlWidgetComponent);
}

registerBuiltInWidgetComponents();
