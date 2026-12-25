import { Type } from '@angular/core';

export type TimeGrain = 'hour' | 'day' | 'week' | 'month' | 'quarter' | 'year';
export type Aggregation = 'sum' | 'avg' | 'min' | 'max' | 'count' | 'count_distinct';
export type FilterOperator =
  | 'eq' | 'neq' | 'in' | 'not_in' | 'contains' | 'starts_with'
  | 'gt' | 'gte' | 'lt' | 'lte' | 'between' | 'is_null' | 'not_null' | 'relative';

export interface QueryDimension {
  field: string;
  grain?: TimeGrain | null;
}

export interface QueryBreakdown {
  field: string;
  top?: number | null;
  othersLabel?: string | null;
}

export interface QueryMeasure {
  field?: string | null;
  agg?: Aggregation | null;
  metric?: string | null;
  key?: string | null;
}

export interface QueryFilter {
  field: string;
  op: FilterOperator;
  value?: unknown;
}

export interface QuerySort {
  field: string;
  dir?: 'asc' | 'desc' | null;
}

export interface QuerySpec {
  mode?: 'aggregate' | 'rows' | null;
  dimensions?: QueryDimension[];
  breakdown?: QueryBreakdown | null;
  measures?: QueryMeasure[];
  filters?: QueryFilter[];
  sort?: QuerySort[];
  limit?: number | null;
  offset?: number | null;
  comparison?: { type: 'previous_period'; timeField?: string | null } | null;
}

export type ColumnRole = 'time' | 'dimension' | 'measure' | 'id' | 'attribute';

export interface TabularColumn {
  key: string;
  label: string;
  type: string;
  role: ColumnRole;
  format?: string | null;
  displayType?: string | null;
}

export type Cell = string | number | boolean | null | Record<string, unknown> | unknown[];

export interface TabularResult {
  columns: TabularColumn[];
  rows: Cell[][];
  total?: number | null;
  comparison?: { from: string; to: string; rows: Cell[][] } | null;
  meta?: {
    modelVersion?: number | null;
    cached?: boolean;
    generatedAt?: string;
    truncated?: boolean;
    pivoted?: boolean;
    durationMs?: number;
  };
}

export type WidgetType =
  | 'kpi' | 'gauge' | 'line' | 'area' | 'bar' | 'combo' | 'pie' | 'funnel' | 'scatter' | 'heatmap' | 'treemap'
  | 'table' | 'summary_table' | 'pivot' | 'list' | 'html' | 'text';

export type WidgetGroup = 'kpi' | 'chart' | 'table' | 'list' | 'content';

export interface WidgetVisual {
  title?: string;
  subtitle?: string;
  sourceNote?: string;
  legend?: 'top' | 'bottom' | 'right' | 'none';
  numberFormat?: string;
  emptyText?: string;
  stack?: 'none' | 'stacked' | 'percent';
  horizontal?: boolean;
  donut?: boolean;
  secondaryAxis?: boolean;
  smooth?: boolean;
  target?: number | null;
  higherIsBetter?: boolean;
  sparkline?: boolean;
  template?: string;
  subtitleField?: string;
  imageField?: string;
  badgeField?: string;
  conditionalFormat?: { field: string; op: '>' | '>=' | '<' | '<=' | '=' | '!='; value: number | string; style: 'success' | 'warning' | 'danger' }[];
  [key: string]: unknown;
}

export interface WidgetConfig {
  id?: string;
  type: WidgetType;
  modelId?: string | null;
  query?: QuerySpec | null;
  visual?: WidgetVisual | null;
  interactions?: Record<string, unknown> | null;
}

export type WidgetMode = 'edit' | 'preview' | 'view';

export interface ChartPoint {
  field?: string;
  value: unknown;
  label?: string;
  series?: string;
}

export interface SlotDefinition {
  key: 'dimensions' | 'measures' | 'breakdown';
  label: string;
  accepts: ColumnRole[];
  min: number;
  max: number | null;
  timeOnly?: boolean;
  hint?: string;
}

export interface PropertySchema {
  key: keyof WidgetVisual & string;
  label: string;
  kind: 'text' | 'number' | 'boolean' | 'select' | 'textarea' | 'format';
  options?: { value: string; label: string }[];
  default?: unknown;
}

export interface WidgetRenderer {
  config: () => WidgetConfig;
  data: () => TabularResult | null;
}

export interface WidgetDefinition {
  type: WidgetType;
  label: string;
  icon: string;
  group: WidgetGroup;
  mode: 'aggregate' | 'rows';
  slots: SlotDefinition[];
  properties: PropertySchema[];
  modelOptional?: boolean;
  component?: Type<unknown>;
}

export const WIDGET_GROUP_LABELS: Record<WidgetGroup, string> = {
  kpi: 'KPI',
  chart: 'Biểu đồ',
  table: 'Bảng',
  list: 'Danh sách',
  content: 'Nội dung động',
};
