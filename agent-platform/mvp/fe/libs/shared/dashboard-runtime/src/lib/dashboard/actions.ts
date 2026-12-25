import { InjectionToken } from '@angular/core';

export type ActionType = 'open_url' | 'open_dashboard' | 'open_form' | 'set_filter' | 'refresh' | 'export' | 'cross_filter' | 'drilldown';

export interface DashboardAction {
  type: ActionType;
  url?: string;
  target?: '_self' | '_blank';
  dashboard?: string;
  passFilters?: Record<string, string>;
  form?: string;
  mode?: 'create' | 'update';
  recordId?: string;
  prefill?: Record<string, string>;
  filter?: string;
  value?: unknown;
  targets?: string[];
  levels?: string[];
  format?: 'xlsx' | 'csv';
  confirm?: string;
}

export const ACTION_LABELS: Record<ActionType, string> = {
  open_url: 'Mở liên kết',
  open_dashboard: 'Mở dashboard khác',
  open_form: 'Mở form',
  set_filter: 'Đặt giá trị filter',
  refresh: 'Tải lại dữ liệu',
  export: 'Xuất dữ liệu',
  cross_filter: 'Lọc chéo',
  drilldown: 'Đi sâu',
};

export interface ActionVariables {
  row?: Record<string, unknown>;
  filter?: Record<string, unknown>;
  user?: Record<string, unknown>;
  dashboard?: Record<string, unknown>;
  now?: string;
  point?: Record<string, unknown>;
}

export interface DashboardActionHandler {
  openUrl(url: string, target: '_self' | '_blank'): void;
  openDashboard(slug: string, filters: Record<string, unknown>): void;
  openForm(form: string, mode: 'create' | 'update', prefill: Record<string, unknown>, recordId?: string | null): void;
  setFilter(key: string, value: unknown): void;
  crossFilter(key: string, value: unknown): void;
  drilldown(levels: string[], point: Record<string, unknown>): void;
  refresh(targets: string[]): void;
  exportData(format: 'xlsx' | 'csv'): void;
  notify(message: string): void;
}

export const DASHBOARD_ACTION_HANDLER = new InjectionToken<DashboardActionHandler>('DASHBOARD_ACTION_HANDLER');

export function interpolate(template: unknown, vars: ActionVariables): unknown {
  if (typeof template !== 'string') return template;
  const whole = /^\s*\{\{\s*([\w.]+)\s*\}\}\s*$/.exec(template);
  if (whole) return lookup(vars, whole[1]) ?? null;
  return template.replace(/\{\{\s*([\w.]+)\s*\}\}/g, (_, path: string) => {
    const v = lookup(vars, path);
    return v === null || v === undefined ? '' : Array.isArray(v) ? v.join(',') : String(v);
  });
}

function lookup(vars: ActionVariables, path: string): unknown {
  const [head, ...rest] = path.split('.');
  let current: unknown = (vars as Record<string, unknown>)[head];
  if (rest.length > 0 && current && typeof current === 'object' && rest.join('.') in (current as object)) {
    return (current as Record<string, unknown>)[rest.join('.')];
  }
  for (const part of rest) {
    if (current === null || current === undefined || typeof current !== 'object') return undefined;
    current = (current as Record<string, unknown>)[part];
  }
  return current;
}

export function isSafeUrl(url: string | null | undefined): boolean {
  if (!url) return false;
  const u = url.trim();
  if (u.startsWith('/') && !u.startsWith('//')) return true;
  return /^(https:\/\/|mailto:|tel:)/i.test(u);
}

export function runAction(action: DashboardAction | null | undefined, vars: ActionVariables, handler: DashboardActionHandler): string | null {
  if (!action?.type) return null;
  const resolve = (map?: Record<string, string>) =>
    Object.fromEntries(Object.entries(map ?? {}).map(([k, v]) => [k, interpolate(v, vars)]));

  switch (action.type) {
    case 'open_url': {
      const url = String(interpolate(action.url ?? '', vars) ?? '');
      if (!isSafeUrl(url)) return 'Liên kết phải bắt đầu bằng https:// hoặc là đường dẫn nội bộ.';
      handler.openUrl(url, action.target ?? (url.startsWith('/') ? '_self' : '_blank'));
      return null;
    }
    case 'open_dashboard':
      if (!action.dashboard) return 'Chưa chọn dashboard đích.';
      handler.openDashboard(action.dashboard, resolve(action.passFilters));
      return null;
    case 'open_form':
    {
      if (!action.form) return 'Chưa chọn form.';
      const recordId = action.mode === 'update' ? interpolate(action.recordId ?? '', vars) : null;
      if (action.mode === 'update' && (recordId === null || recordId === '')) return 'Không xác định được bản ghi cần cập nhật.';
      handler.openForm(action.form, action.mode ?? 'create', resolve(action.prefill), recordId === null ? null : String(recordId));
      return null;
    }
    case 'set_filter':
      if (!action.filter) return 'Chưa chọn filter.';
      handler.setFilter(action.filter, interpolate(action.value, vars));
      return null;
    case 'refresh':
      handler.refresh(action.targets ?? []);
      return null;
    case 'export':
      handler.exportData(action.format ?? 'xlsx');
      return null;
    case 'cross_filter': {
      const key = action.filter;
      if (!key) return 'Chưa chọn filter để lọc chéo.';
      const value = vars.point?.['value'] ?? vars.row?.[key] ?? null;
      if (value === null || value === undefined) return 'Không xác định được giá trị để lọc.';
      handler.crossFilter(key, value);
      return null;
    }
    case 'drilldown':
      if (!action.levels?.length) return 'Chưa khai báo cấp đi sâu.';
      handler.drilldown(action.levels, vars.point ?? {});
      return null;
    default:
      handler.notify(`Hành động "${ACTION_LABELS[action.type] ?? action.type}" chưa hỗ trợ ở đây.`);
      return null;
  }
}
