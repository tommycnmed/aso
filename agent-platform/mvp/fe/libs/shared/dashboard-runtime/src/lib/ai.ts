import { Injectable, InjectionToken, Type, computed, signal } from '@angular/core';
import { Observable, forkJoin, map, of, catchError } from 'rxjs';
import { TabularResult, WidgetConfig, WidgetType } from './models';

export interface AiDataSnapshot {
  widgetKey: string;
  title: string;
  widgetType: 'kpi' | 'line' | 'bar' | 'doughnut' | 'table' | 'list' | 'panel';
  period: string;
  scope: Record<string, unknown>;
  generatedAt: string;
  data: unknown;
}

export interface DashboardAiComponents {
  widgetTrigger: Type<unknown>;
  dashboardChat: Type<unknown>;
}

export const DASHBOARD_AI = new InjectionToken<DashboardAiComponents>('DASHBOARD_AI');

export const WIDGET_AI_COMMENTARY = new InjectionToken<Type<unknown>>('WIDGET_AI_COMMENTARY');

export function aiCommentaryEnabled(config: Record<string, unknown> | null | undefined): boolean {
  const commentary = config?.['aiCommentary'] as { enabled?: unknown } | null | undefined;
  return commentary?.enabled === true;
}

export const AI_FILTER_PERIOD = 'filter';

export function aiChatEnabled(config: Record<string, unknown> | null | undefined): boolean {
  return config?.['aiChat'] !== false;
}

export const MAX_SNAPSHOT_ROWS = 60;

export const PAGED_AI_TYPES: ReadonlySet<WidgetType> = new Set<WidgetType>(['table', 'summary_table', 'pivot']);

const SNAPSHOT_TYPES: Partial<Record<WidgetType, AiDataSnapshot['widgetType']>> = {
  kpi: 'kpi',
  gauge: 'kpi',
  line: 'line',
  area: 'line',
  bar: 'bar',
  combo: 'bar',
  pie: 'doughnut',
  table: 'table',
  summary_table: 'table',
  pivot: 'table',
  list: 'list',
};

export function toAiData(result: TabularResult | null): unknown {
  if (!result) return null;
  const labels = result.columns.map((c) => c.label || c.key);
  const toRecord = (row: unknown[]) => Object.fromEntries(labels.map((label, i) => [label, row[i] ?? null]));
  return {
    columns: result.columns.map((c) => ({ label: c.label || c.key, type: c.type, role: c.role, ...(c.format ? { format: c.format } : {}) })),
    rows: result.rows.slice(0, MAX_SNAPSHOT_ROWS).map(toRecord),
    totalRows: result.total ?? result.rows.length,
    truncated: (result.total ?? result.rows.length) > Math.min(result.rows.length, MAX_SNAPSHOT_ROWS),
    ...(result.comparison
      ? { previousPeriod: { from: result.comparison.from, to: result.comparison.to, rows: result.comparison.rows.map(toRecord) } }
      : {}),
  };
}

export function widgetAiSnapshot(key: string, title: string, type: WidgetType, filters: Record<string, unknown>,
  result: TabularResult | null): AiDataSnapshot {
  return {
    widgetKey: key,
    title,
    widgetType: SNAPSHOT_TYPES[type] ?? 'panel',
    period: AI_FILTER_PERIOD,
    scope: { filters },
    generatedAt: new Date().toISOString(),
    data: toAiData(result),
  };
}

export interface AiWidgetSource {
  itemId: string;
  title: string;
  widget: WidgetConfig;
}

interface RegistryEntry {
  title: string;
  type: WidgetType;
  data: unknown;
  filtersKey: string;
}

@Injectable()
export class DashboardAiRegistry {
  private readonly entries = signal<Record<string, RegistryEntry>>({});
  readonly filterLabels = signal<Record<string, string>>({});

  readonly widgets = computed(() => Object.values(this.entries()).map(({ title, type, data }) => ({ title, widgetType: type, data })));

  report(itemId: string, title: string, type: WidgetType, result: TabularResult | null, filters: Record<string, unknown>): void {
    this.entries.update((all) => ({ ...all, [itemId]: { title, type, data: toAiData(result), filtersKey: JSON.stringify(filters) } }));
  }

  remove(itemId: string): void {
    this.entries.update((all) => {
      const { [itemId]: _, ...rest } = all;
      return rest;
    });
  }

  describeFilters(filters: Record<string, unknown>): Record<string, unknown> {
    const labels = this.filterLabels();
    return Object.fromEntries(
      Object.entries(filters)
        .filter(([, v]) => v !== null && v !== undefined && v !== '' && !(Array.isArray(v) && v.length === 0))
        .map(([k, v]) => [labels[k] ?? k, v]),
    );
  }

  ensureAll(sources: AiWidgetSource[], filters: Record<string, unknown>,
    load: (source: AiWidgetSource) => Observable<TabularResult | null>): Observable<void> {
    const key = JSON.stringify(filters);
    const current = this.entries();
    const missing = sources.filter((s) => current[s.itemId]?.filtersKey !== key);
    if (missing.length === 0) return of(undefined);
    return forkJoin(missing.map((s) => load(s).pipe(
      map((result) => this.report(s.itemId, s.title, s.widget.type, result, filters)),
      catchError(() => of(undefined)),
    ))).pipe(map(() => undefined));
  }
}
