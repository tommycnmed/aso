import { QuerySpec, WidgetType, WidgetVisual } from '../models';

export type Breakpoint = 'lg' | 'md' | 'sm';

export const BREAKPOINT_COLUMNS: Record<Breakpoint, number> = { lg: 24, md: 12, sm: 1 };
export const BREAKPOINT_LABELS: Record<Breakpoint, { label: string; icon: string; width: number | null }> = {
  lg: { label: 'Máy tính', icon: 'desktop', width: null },
  md: { label: 'Máy tính bảng', icon: 'tablet', width: 820 },
  sm: { label: 'Điện thoại', icon: 'mobile', width: 400 },
};

export const ROW_HEIGHT = 32;
export const GRID_GAP = 12;

export interface GridRect {
  x: number;
  y: number;
  w: number;
  h: number;
}

export interface ItemLayout {
  lg: GridRect;
  md?: GridRect | null;
  sm?: GridRect | null;
}

export interface ItemVisibility {
  hidden?: boolean;
  hideOn?: Breakpoint[];
  departments?: string[];
  roles?: string[];
  from?: string | null;
  to?: string | null;
  filterCondition?: { filter: string; op: 'has_value' | 'single' | 'eq'; value?: unknown } | null;
}

export type DashboardItemType = 'widget' | 'element' | 'filter' | 'form_embed';

export type ElementType =
  | 'label' | 'rich_text' | 'banner' | 'image' | 'button' | 'link' | 'html' | 'iframe' | 'icon'
  | 'divider' | 'spacer' | 'section' | 'tabs';

export interface DashboardItem {
  id: string;
  type: DashboardItemType;
  widgetId?: string | null;
  widgetVersion?: number | null;
  elementType?: ElementType | null;
  filterKey?: string | null;
  formId?: string | null;
  parentId?: string | null;
  tabKey?: string | null;
  config?: Record<string, unknown> | null;
  layout: ItemLayout;
  visibility?: ItemVisibility | null;
  locked?: boolean;
}

export type DashboardFilterType = 'date_range' | 'select' | 'multi_select' | 'number_range' | 'text' | 'boolean';

export interface FilterMapping {
  itemId: string;
  field?: string | null;
  ignore?: boolean;
}

export interface DashboardFilterDef {
  key: string;
  label: string;
  type: DashboardFilterType;
  optionsSource?: { modelId?: string | null; field?: string | null; options?: { value: string; label: string }[] | null } | null;
  default?: unknown;
  dependsOn?: string[];
  required?: boolean;
  placement?: 'bar' | 'inline';
  mappings: FilterMapping[];
}

export interface DashboardSettings {
  theme?: 'auto' | 'light' | 'dark';
  accentColor?: string;
  autoRefreshMinutes?: number | null;
  width?: 'fixed' | 'full';
  allowExport?: boolean;
  aiChat?: boolean;
  [key: string]: unknown;
}

export interface DashboardDraft {
  items: DashboardItem[];
  filters: DashboardFilterDef[];
  settings?: DashboardSettings | null;
}

export interface ResolvedWidget {
  id: string;
  code?: string;
  name: string;
  widgetType: WidgetType;
  version: number;
  modelId?: string | null;
  query?: QuerySpec | null;
  visual?: WidgetVisual | null;
  interactions?: Record<string, unknown> | null;
}

export const FILTER_TYPE_LABELS: Record<DashboardFilterType, string> = {
  date_range: 'Khoảng thời gian',
  select: 'Chọn một',
  multi_select: 'Chọn nhiều',
  number_range: 'Khoảng số',
  text: 'Tìm chữ',
  boolean: 'Có / Không',
};

export function newItemId(): string {
  if (typeof crypto !== 'undefined' && 'randomUUID' in crypto) return crypto.randomUUID();
  return 'xxxxxxxx-xxxx-4xxx-yxxx-xxxxxxxxxxxx'.replace(/[xy]/g, (c) => {
    const r = (Math.random() * 16) | 0;
    return (c === 'x' ? r : (r & 0x3) | 0x8).toString(16);
  });
}
