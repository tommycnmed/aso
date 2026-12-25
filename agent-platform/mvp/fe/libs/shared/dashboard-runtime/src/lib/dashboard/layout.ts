import { Breakpoint, BREAKPOINT_COLUMNS, DashboardItem, GridRect, ItemVisibility } from './dashboard-models';

export function minSize(item: Pick<DashboardItem, 'type' | 'elementType'>, widgetType?: string | null): { w: number; h: number } {
  if (item.type === 'widget') {
    switch (widgetType) {
      case 'kpi':
      case 'gauge': return { w: 4, h: 3 };
      case 'table':
      case 'summary_table':
      case 'pivot': return { w: 8, h: 6 };
      case 'list': return { w: 6, h: 4 };
      case 'text': return { w: 2, h: 1 };
      case 'html': return { w: 2, h: 2 };
      default: return { w: 6, h: 6 };
    }
  }
  if (item.type === 'filter') return { w: 3, h: 2 };
  if (item.type === 'form_embed') return { w: 8, h: 6 };
  switch (item.elementType) {
    case 'banner': return { w: 12, h: 4 };
    case 'section':
    case 'tabs': return { w: 6, h: 4 };
    case 'iframe': return { w: 6, h: 6 };
    case 'image':
    case 'rich_text':
    case 'html': return { w: 2, h: 2 };
    default: return { w: 1, h: 1 };
  }
}

export function readingOrder<T extends Pick<DashboardItem, 'layout'>>(items: T[]): T[] {
  return [...items].sort((a, b) => a.layout.lg.y - b.layout.lg.y || a.layout.lg.x - b.layout.lg.x);
}

export function autoLayout(items: DashboardItem[], breakpoint: Exclude<Breakpoint, 'lg'>): Map<string, GridRect> {
  const result = new Map<string, GridRect>();
  const ordered = readingOrder(items);
  if (breakpoint === 'sm') {
    let y = 0;
    for (const item of ordered) {
      const h = item.layout.sm?.h ?? item.layout.lg.h;
      result.set(item.id, { x: 0, y, w: 1, h });
      y += h;
    }
    return result;
  }

  const columns = BREAKPOINT_COLUMNS.md;
  const heights = new Array<number>(columns).fill(0);
  for (const item of ordered) {
    const w = Math.min(columns, Math.max(1, Math.round(item.layout.lg.w / 2)));
    let bestX = 0;
    let bestY = Number.MAX_SAFE_INTEGER;
    for (let x = 0; x + w <= columns; x++) {
      const y = Math.max(...heights.slice(x, x + w));
      if (y < bestY) {
        bestY = y;
        bestX = x;
      }
    }
    const h = item.layout.lg.h;
    result.set(item.id, { x: bestX, y: bestY, w, h });
    for (let x = bestX; x < bestX + w; x++) heights[x] = bestY + h;
  }
  return result;
}

export function layoutAt(items: DashboardItem[], breakpoint: Breakpoint): Map<string, GridRect> {
  if (breakpoint === 'lg') return new Map(items.map((i) => [i.id, i.layout.lg]));
  const auto = autoLayout(items, breakpoint);
  if (items.some((i) => i.layout[breakpoint])) {
    for (const item of items) {
      const override = item.layout[breakpoint];
      if (override) auto.set(item.id, override);
    }
  }
  return auto;
}

export interface VisibilityContext {
  breakpoint: Breakpoint;
  now?: Date;
  departments?: string[] | null;
  roles?: string[] | null;
  filters?: Record<string, unknown>;
  editor?: boolean;
}

export function isVisible(visibility: ItemVisibility | null | undefined, ctx: VisibilityContext): boolean {
  if (!visibility) return true;
  if (visibility.hidden) return false;
  if (visibility.hideOn?.includes(ctx.breakpoint)) return false;
  if (visibility.departments?.length && ctx.departments && !visibility.departments.some((d) => ctx.departments?.includes(d))) return false;
  if (visibility.roles?.length && ctx.roles && !visibility.roles.some((r) => ctx.roles?.includes(r))) return false;
  const now = ctx.now ?? new Date();
  if (visibility.from && new Date(visibility.from) > now) return false;
  if (visibility.to && new Date(visibility.to) < now) return false;
  const cond = visibility.filterCondition;
  if (cond?.filter) {
    const value = ctx.filters?.[cond.filter];
    const values = Array.isArray(value) ? value : value === null || value === undefined || value === '' ? [] : [value];
    if (cond.op === 'has_value' && values.length === 0) return false;
    if (cond.op === 'single' && values.length !== 1) return false;
    if (cond.op === 'eq' && !values.some((v) => String(v) === String(cond.value))) return false;
  }
  return true;
}

export function breakpointFor(width: number): Breakpoint {
  return width >= 1024 ? 'lg' : width >= 640 ? 'md' : 'sm';
}
