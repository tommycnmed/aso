import { Type } from '@angular/core';
import { ColumnRole, PropertySchema, SlotDefinition, WidgetDefinition, WidgetGroup, WidgetType } from './models';

const registry = new Map<WidgetType, WidgetDefinition>();

export function registerWidget(definition: WidgetDefinition): void {
  registry.set(definition.type, definition);
}

export function registerWidgetComponent(type: WidgetType, component: Type<unknown>): void {
  const def = registry.get(type);
  if (def) registry.set(type, { ...def, component });
}

export function getWidget(type: WidgetType | string): WidgetDefinition | undefined {
  return registry.get(type as WidgetType);
}

export function listWidgets(): WidgetDefinition[] {
  return [...registry.values()];
}

export function listByGroup(): { group: WidgetGroup; widgets: WidgetDefinition[] }[] {
  const order: WidgetGroup[] = ['kpi', 'chart', 'table', 'list', 'content'];
  return order
    .map((group) => ({ group, widgets: listWidgets().filter((w) => w.group === group) }))
    .filter((g) => g.widgets.length > 0);
}

const GROUPING: ColumnRole[] = ['time', 'dimension', 'id', 'attribute'];
const ANY: ColumnRole[] = ['time', 'dimension', 'measure', 'id', 'attribute'];
const MEASURE: ColumnRole[] = ['measure', 'dimension', 'id', 'attribute', 'time'];

const slot = (key: SlotDefinition['key'], label: string, accepts: ColumnRole[], min: number, max: number | null,
  extra: Partial<SlotDefinition> = {}): SlotDefinition => ({ key, label, accepts, min, max, ...extra });

const TITLE: PropertySchema[] = [
  { key: 'title', label: 'Tiêu đề', kind: 'text' },
  { key: 'subtitle', label: 'Mô tả ngắn', kind: 'text' },
];
const FORMAT: PropertySchema = { key: 'numberFormat', label: 'Định dạng số', kind: 'format' };
const LEGEND: PropertySchema = {
  key: 'legend', label: 'Chú thích', kind: 'select', default: 'bottom',
  options: [{ value: 'top', label: 'Trên' }, { value: 'bottom', label: 'Dưới' }, { value: 'right', label: 'Phải' }, { value: 'none', label: 'Ẩn' }],
};
const EMPTY: PropertySchema = { key: 'emptyText', label: 'Chữ khi không có dữ liệu', kind: 'text' };

const CHART_X = (label = 'Trục X') => slot('dimensions', label, GROUPING, 1, 1);

export const BUILT_IN_WIDGETS: WidgetDefinition[] = [
  {
    type: 'kpi', label: 'Thẻ KPI', icon: 'fund', group: 'kpi', mode: 'aggregate',
    slots: [
      slot('measures', 'Giá trị (+ mục tiêu)', MEASURE, 1, 2, { hint: 'Chỉ số thứ 2 (nếu có) là mục tiêu' }),
      slot('dimensions', 'Sparkline theo thời gian', ['time'], 0, 1, { timeOnly: true }),
    ],
    properties: [...TITLE, FORMAT, { key: 'target', label: 'Mục tiêu cố định', kind: 'number' },
      { key: 'higherIsBetter', label: 'Tăng là tốt', kind: 'boolean', default: true }, EMPTY],
  },
  {
    type: 'gauge', label: 'Gauge / Tiến độ', icon: 'dashboard', group: 'kpi', mode: 'aggregate',
    slots: [slot('measures', 'Giá trị (+ mục tiêu)', MEASURE, 1, 2)],
    properties: [...TITLE, FORMAT, { key: 'target', label: 'Mục tiêu cố định', kind: 'number' }],
  },
  {
    type: 'line', label: 'Đường', icon: 'line-chart', group: 'chart', mode: 'aggregate',
    slots: [CHART_X(), slot('measures', 'Chỉ số', MEASURE, 1, null), slot('breakdown', 'Chia series', GROUPING, 0, 1)],
    properties: [...TITLE, FORMAT, LEGEND, { key: 'smooth', label: 'Đường cong', kind: 'boolean' },
      { key: 'secondaryAxis', label: 'Trục Y phụ cho chỉ số thứ 2', kind: 'boolean' }, EMPTY],
  },
  {
    type: 'area', label: 'Vùng', icon: 'area-chart', group: 'chart', mode: 'aggregate',
    slots: [CHART_X(), slot('measures', 'Chỉ số', MEASURE, 1, null), slot('breakdown', 'Chia series', GROUPING, 0, 1)],
    properties: [...TITLE, FORMAT, LEGEND, { key: 'smooth', label: 'Đường cong', kind: 'boolean' },
      { key: 'stack', label: 'Xếp chồng', kind: 'select', default: 'none', options: [{ value: 'none', label: 'Không' }, { value: 'stacked', label: 'Xếp chồng' }] }, EMPTY],
  },
  {
    type: 'bar', label: 'Cột / Thanh', icon: 'bar-chart', group: 'chart', mode: 'aggregate',
    slots: [CHART_X('Trục danh mục'), slot('measures', 'Chỉ số', MEASURE, 1, null), slot('breakdown', 'Chia series', GROUPING, 0, 1)],
    properties: [...TITLE, FORMAT, LEGEND,
      { key: 'stack', label: 'Kiểu', kind: 'select', default: 'none', options: [{ value: 'none', label: 'Thường' }, { value: 'stacked', label: 'Xếp chồng' }, { value: 'percent', label: '100%' }] },
      { key: 'horizontal', label: 'Thanh ngang', kind: 'boolean' }, EMPTY],
  },
  {
    type: 'combo', label: 'Cột + đường', icon: 'sliders', group: 'chart', mode: 'aggregate',
    slots: [CHART_X(), slot('measures', 'Chỉ số (cột, đường…)', MEASURE, 2, null)],
    properties: [...TITLE, FORMAT, LEGEND, { key: 'secondaryAxis', label: 'Trục Y phụ cho đường', kind: 'boolean', default: true }, EMPTY],
  },
  {
    type: 'pie', label: 'Tròn / Donut', icon: 'pie-chart', group: 'chart', mode: 'aggregate',
    slots: [slot('dimensions', 'Phân loại', GROUPING, 1, 1), slot('measures', 'Chỉ số', MEASURE, 1, 1)],
    properties: [...TITLE, FORMAT, LEGEND, { key: 'donut', label: 'Donut', kind: 'boolean' }, EMPTY],
  },
  {
    type: 'funnel', label: 'Phễu', icon: 'filter', group: 'chart', mode: 'aggregate',
    slots: [slot('dimensions', 'Bước', GROUPING, 1, 1), slot('measures', 'Chỉ số', MEASURE, 1, 1)],
    properties: [...TITLE, FORMAT, LEGEND, EMPTY],
  },
  {
    type: 'scatter', label: 'Phân tán', icon: 'dot-chart', group: 'chart', mode: 'aggregate',
    slots: [slot('measures', 'X, Y (+ kích thước)', MEASURE, 2, 3), slot('dimensions', 'Nhãn điểm', GROUPING, 0, 1)],
    properties: [...TITLE, FORMAT, EMPTY],
  },
  {
    type: 'heatmap', label: 'Bản đồ nhiệt', icon: 'table', group: 'chart', mode: 'aggregate',
    slots: [slot('dimensions', 'Hàng, cột', GROUPING, 2, 2), slot('measures', 'Chỉ số', MEASURE, 1, 1)],
    properties: [...TITLE, FORMAT, EMPTY],
  },
  {
    type: 'treemap', label: 'Treemap', icon: 'appstore', group: 'chart', mode: 'aggregate',
    slots: [slot('dimensions', 'Cấp phân loại', GROUPING, 1, 2), slot('measures', 'Chỉ số', MEASURE, 1, 1)],
    properties: [...TITLE, FORMAT, EMPTY],
  },
  {
    type: 'table', label: 'Bảng chi tiết', icon: 'table', group: 'table', mode: 'rows',
    slots: [slot('dimensions', 'Cột', ANY, 1, null)],
    properties: [...TITLE, FORMAT, EMPTY],
  },
  {
    type: 'summary_table', label: 'Bảng tổng hợp', icon: 'calculator', group: 'table', mode: 'aggregate',
    slots: [slot('dimensions', 'Nhóm theo', GROUPING, 1, null), slot('measures', 'Chỉ số', MEASURE, 1, null)],
    properties: [...TITLE, FORMAT, EMPTY],
  },
  {
    type: 'pivot', label: 'Pivot', icon: 'border-outer', group: 'table', mode: 'aggregate',
    slots: [slot('dimensions', 'Hàng', GROUPING, 1, 3), slot('breakdown', 'Cột', GROUPING, 1, 1), slot('measures', 'Giá trị', MEASURE, 1, null)],
    properties: [...TITLE, FORMAT, EMPTY],
  },
  {
    type: 'list', label: 'Danh sách', icon: 'unordered-list', group: 'list', mode: 'rows',
    slots: [slot('dimensions', 'Tiêu đề + cột phụ', ANY, 1, null, { hint: 'Trường đầu tiên là tiêu đề' })],
    properties: [...TITLE,
      { key: 'subtitleField', label: 'Trường mô tả', kind: 'text' },
      { key: 'imageField', label: 'Trường ảnh', kind: 'text' },
      { key: 'badgeField', label: 'Trường badge', kind: 'text' }, EMPTY],
  },
  {
    type: 'html', label: 'HTML / Template', icon: 'code', group: 'content', mode: 'aggregate', modelOptional: true,
    slots: [slot('dimensions', 'Trường', ANY, 0, null), slot('measures', 'Chỉ số', MEASURE, 0, null)],
    properties: [{ key: 'template', label: 'Template (Mustache)', kind: 'textarea' }],
  },
  {
    type: 'text', label: 'Text động', icon: 'font-size', group: 'content', mode: 'aggregate', modelOptional: true,
    slots: [slot('measures', 'Giá trị', MEASURE, 0, 1)],
    properties: [{ key: 'template', label: 'Nội dung ({{value | money}})', kind: 'textarea' }, FORMAT],
  },
];

BUILT_IN_WIDGETS.forEach(registerWidget);

export function slotCount(def: SlotDefinition, query: { dimensions?: unknown[]; measures?: unknown[]; breakdown?: unknown | null } | null | undefined): number {
  if (!query) return 0;
  if (def.key === 'breakdown') return query.breakdown ? 1 : 0;
  return (query[def.key] ?? []).length;
}

export function missingSlots(type: WidgetType, query: Parameters<typeof slotCount>[1]): string[] {
  const def = getWidget(type);
  if (!def) return [`Loại widget '${type}' không được hỗ trợ.`];
  return def.slots
    .map((s) => ({ s, n: slotCount(s, query) }))
    .filter(({ s, n }) => n < s.min || (s.max !== null && n > s.max))
    .map(({ s, n }) => (n < s.min ? `Ô "${s.label}" cần ít nhất ${s.min} trường.` : `Ô "${s.label}" tối đa ${s.max} trường.`));
}
