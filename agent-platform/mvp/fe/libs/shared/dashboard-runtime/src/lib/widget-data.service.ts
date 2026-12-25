import { Injectable, InjectionToken } from '@angular/core';
import { Observable, of } from 'rxjs';
import { BaseApiService } from '@fe/core-http';
import { QuerySort, QuerySpec, TabularResult, WidgetConfig, WidgetMode } from './models';

export interface WidgetDataRequest {
  widget: WidgetConfig;
  mode: WidgetMode;
  dashboardSlug?: string | null;
  itemId?: string | null;
  filters?: Record<string, unknown>;
  offset?: number;
  limit?: number;
  sort?: QuerySort[];
}

export abstract class WidgetDataLoader {
  abstract load(request: WidgetDataRequest): Observable<TabularResult | null>;
}

export const WIDGET_DATA_LOADER = new InjectionToken<WidgetDataLoader>('WIDGET_DATA_LOADER');

export interface WidgetExportRequest {
  dashboardSlug: string;
  itemId: string;
  format: 'xlsx' | 'csv';
  filters: Record<string, unknown>;
  sort?: QuerySort[];
  title: string;
}

export abstract class WidgetExporter {
  abstract export(request: WidgetExportRequest): Observable<void>;
}

export const WIDGET_EXPORTER = new InjectionToken<WidgetExporter>('WIDGET_EXPORTER');

export function exportFormatsOf(interactions: Record<string, unknown> | null | undefined): ('xlsx' | 'csv')[] {
  const value = interactions?.['export'];
  if (!Array.isArray(value)) return ['xlsx', 'csv'];
  return value.filter((f): f is 'xlsx' | 'csv' => f === 'xlsx' || f === 'csv');
}

@Injectable({ providedIn: 'root' })
export class WidgetDataService extends BaseApiService implements WidgetDataLoader {
  protected readonly basePath = '';

  load(request: WidgetDataRequest): Observable<TabularResult | null> {
    const { widget } = request;
    if (!widget.modelId || !widget.query) return of(null);

    if (request.mode === 'view' && request.dashboardSlug && request.itemId) {
      return this.post<TabularResult>(`/api/dashboards/${encodeURIComponent(request.dashboardSlug)}/items/${request.itemId}/data`, {
        filters: request.filters ?? {},
        offset: request.offset,
        limit: request.limit,
        sort: request.sort,
      });
    }
    return this.adminQuery(widget.modelId, applyPaging(widget.query, request));
  }

  adminQuery(modelId: string, spec: QuerySpec, useDraft = false): Observable<TabularResult> {
    return this.post<TabularResult>('/api/datastudio/query', { modelId, useDraft, spec });
  }
}

export function applyPaging(spec: QuerySpec, request: Pick<WidgetDataRequest, 'offset' | 'limit' | 'sort'>): QuerySpec {
  return {
    ...spec,
    ...(request.offset !== undefined ? { offset: request.offset } : {}),
    ...(request.limit !== undefined ? { limit: request.limit } : {}),
    ...(request.sort && request.sort.length > 0 ? { sort: request.sort } : {}),
  };
}
