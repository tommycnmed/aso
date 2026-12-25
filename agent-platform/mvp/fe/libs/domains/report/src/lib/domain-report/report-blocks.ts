import { formatCurrencyVnd, formatNumber } from '@fe/shared-utils';
import {
  ReportBlock,
  ReportBlockColumn,
  ReportKpiItem,
  ReportTableBlock,
  ReportValueFormat,
} from './models';

export interface ReportDashboardKpis {
  revenue: number;
  revenueChange: number;
  profit: number;
  profitChange: number;
  gmv: number;
  gmvChange: number;
  roas: number;
  roasChange: number;
  orders: number;
  ordersChange: number;
  aov: number;
  aovChange: number;
}

export interface ReportDashboardProduct {
  name: string;
  revenue: number;
  orders: number;
  trend: number;
}

export interface ReportDashboardCampaign {
  name: string;
  gmv: number;
  roas: number;
  profit: number;
}

export interface ReportDashboardData {
  kpis: ReportDashboardKpis;
  topProducts: ReportDashboardProduct[];
  campaigns: ReportDashboardCampaign[];
}

export const REPORT_KPI_CATALOG: {
  key: keyof ReportDashboardKpis & string;
  label: string;
  format: ReportValueFormat;
  changeKey: keyof ReportDashboardKpis;
}[] = [
  { key: 'revenue', label: 'Doanh thu', format: 'money', changeKey: 'revenueChange' },
  { key: 'profit', label: 'Lợi nhuận', format: 'money', changeKey: 'profitChange' },
  { key: 'gmv', label: 'GMV', format: 'money', changeKey: 'gmvChange' },
  { key: 'orders', label: 'Đơn hàng', format: 'number', changeKey: 'ordersChange' },
  { key: 'aov', label: 'Giá trị đơn TB', format: 'money', changeKey: 'aovChange' },
  { key: 'roas', label: 'ROAS', format: 'number', changeKey: 'roasChange' },
];

export const DEFAULT_KPI_KEYS = ['revenue', 'profit', 'orders'];

export type ReportTableSource = 'topProducts' | 'campaigns';

export const REPORT_TABLE_SOURCES: { value: ReportTableSource; label: string }[] = [
  { value: 'topProducts', label: 'Top sản phẩm' },
  { value: 'campaigns', label: 'Chiến dịch' },
];

export function newBlockId(): string {
  return Math.random().toString(36).slice(2, 10);
}

export function buildKpiItems(kpis: ReportDashboardKpis, selectedKeys: string[]): ReportKpiItem[] {
  return REPORT_KPI_CATALOG.filter((def) => selectedKeys.includes(def.key)).map((def) => ({
    key: def.key,
    label: def.label,
    value: Number(kpis[def.key] ?? 0),
    change: Number(kpis[def.changeKey] ?? 0),
    format: def.format,
  }));
}

export function kpiItemValue(item: ReportKpiItem): string {
  return formatReportValue(item.value, item.format ?? 'number');
}

export function kpiItemChange(item: ReportKpiItem): string {
  if (item.change === null || item.change === undefined) return '';
  const sign = item.change > 0 ? '+' : '';
  return `${sign}${formatNumber(item.change)}%`;
}

export function tableColumnsFor(source: ReportTableSource): ReportBlockColumn[] {
  return source === 'topProducts'
    ? [
        { key: 'name', label: 'Sản phẩm', format: 'text' },
        { key: 'revenue', label: 'Doanh thu', format: 'money' },
        { key: 'orders', label: 'Đơn hàng', format: 'number' },
        { key: 'trend', label: 'Xu hướng', format: 'percent' },
      ]
    : [
        { key: 'name', label: 'Chiến dịch', format: 'text' },
        { key: 'gmv', label: 'GMV', format: 'money' },
        { key: 'roas', label: 'ROAS', format: 'number' },
        { key: 'profit', label: 'Lợi nhuận', format: 'money' },
      ];
}

export function buildTableRows(
  source: ReportTableSource,
  data: ReportDashboardData,
): Record<string, unknown>[] {
  const limit = 5;
  if (source === 'topProducts') {
    return (data.topProducts ?? []).slice(0, limit).map((p) => ({
      name: p.name,
      revenue: p.revenue,
      orders: p.orders,
      trend: p.trend,
    }));
  }
  return (data.campaigns ?? []).slice(0, limit).map((c) => ({
    name: c.name,
    gmv: c.gmv,
    roas: c.roas,
    profit: c.profit,
  }));
}

export function buildTableBlock(source: ReportTableSource, data: ReportDashboardData): ReportTableBlock {
  const label = REPORT_TABLE_SOURCES.find((s) => s.value === source)?.label ?? source;
  return {
    id: newBlockId(),
    type: 'table',
    title: label,
    source,
    columns: tableColumnsFor(source),
    rows: buildTableRows(source, data),
  };
}

export function formatReportValue(value: unknown, format: ReportValueFormat = 'text'): string {
  if (value === null || value === undefined) return '-';
  switch (format) {
    case 'money':
      return formatCurrencyVnd(Number(value));
    case 'number':
      return formatNumber(Number(value));
    case 'percent': {
      const num = Number(value);
      return `${num > 0 ? '+' : ''}${formatNumber(num)}%`;
    }
    default:
      return String(value);
  }
}

export function blockTitle(block: ReportBlock): string {
  if (block.title) return block.title;
  return block.type === 'kpi' ? 'Chỉ số' : block.type === 'table' ? 'Bảng số liệu' : 'Nội dung';
}
