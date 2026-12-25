import { HttpClient, HttpResponse } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { map, Observable } from 'rxjs';
import { BaseApiService } from '@fe/core-http';
import { DashboardDraft, FilterOption, QuerySort, ResolvedWidget, TabularResult } from '@fe/shared-dashboard-runtime';
import { MenuNode, StudioApp, ViewerAiCommentary } from '../models';

export interface MyAppGroup {
  departmentCode: string;
  departmentName: string;
  apps: StudioApp[];
}

export interface ViewerDashboard {
  id: string;
  code: string;
  name: string;
  description?: string | null;
  icon?: string | null;
  status: string;
  version: number;
  publishedAt: string;
  draft: DashboardDraft;
  widgets: Record<string, ResolvedWidget>;
  app?: { code: string; name: string } | null;
  breadcrumb: string[];
  canExport: boolean;
  aiCommentaryWidgetIds?: string[];
}

export function withAiCommentaryFlags(dashboard: ViewerDashboard): ViewerDashboard {
  const ids = new Set(dashboard.aiCommentaryWidgetIds ?? []);
  const widgets = Object.fromEntries(Object.entries(dashboard.widgets).map(([id, w]) => {
    const interactions = { ...(w.interactions ?? {}) };
    const current = (interactions['aiCommentary'] ?? {}) as Record<string, unknown>;
    interactions['aiCommentary'] = { ...current, enabled: ids.has(id) };
    return [id, { ...w, interactions }];
  }));
  return { ...dashboard, widgets };
}

export interface ExportedFile {
  blob: Blob;
  fileName: string;
  truncated: boolean;
}

export const VIEWER_ERRORS = { notFound: 2, noPermission: 5011, hidden: 5012 } as const;

@Injectable({ providedIn: 'root' })
export class ViewerApiService extends BaseApiService {
  protected readonly basePath = '';
  private readonly httpClient = inject(HttpClient);

  myApps(): Observable<MyAppGroup[]> {
    return this.get<MyAppGroup[]>('/api/me/apps');
  }

  appMenu(appCode: string): Observable<MenuNode[]> {
    return this.get<MenuNode[]>(`/api/me/apps/${encodeURIComponent(appCode)}/menu`);
  }

  dashboard(slug: string, app: string | null): Observable<ViewerDashboard> {
    return this.get<ViewerDashboard>(`/api/dashboards/${encodeURIComponent(slug)}`, app ? { app } : undefined);
  }

  itemData(slug: string, itemId: string, app: string | null, body: { filters?: Record<string, unknown>; offset?: number; limit?: number; sort?: QuerySort[] }): Observable<TabularResult> {
    return this.post<TabularResult>(`/api/dashboards/${encodeURIComponent(slug)}/items/${itemId}/data${appQuery(app)}`, body);
  }

  filterOptions(slug: string, key: string, app: string | null, search: string, parentValues: Record<string, unknown>): Observable<FilterOption[]> {
    return this.post<FilterOption[]>(`/api/dashboards/${encodeURIComponent(slug)}/filters/${encodeURIComponent(key)}/options${appQuery(app)}`, {
      search: search || null,
      parentValues,
      pageSize: 50,
    });
  }

  itemAiCommentary(slug: string, itemId: string, app: string | null, department: string | null): Observable<ViewerAiCommentary> {
    return this.get<ViewerAiCommentary>(`/api/dashboards/${encodeURIComponent(slug)}/items/${itemId}/ai-commentary`, {
      app: app ?? undefined,
      department: department ?? undefined,
      limit: 12,
    });
  }

  exportItem(slug: string, itemId: string, app: string | null, format: 'xlsx' | 'csv', body: { filters: Record<string, unknown>; sort?: QuerySort[] }): Observable<ExportedFile> {
    const query = new URLSearchParams({ format, ...(app ? { app } : {}) });
    return this.httpClient
      .post(`/api/dashboards/${encodeURIComponent(slug)}/items/${itemId}/export?${query}`, body, { observe: 'response', responseType: 'blob' })
      .pipe(map((res: HttpResponse<Blob>) => ({
        blob: res.body ?? new Blob(),
        fileName: fileNameOf(res.headers.get('Content-Disposition')) ?? `export.${format}`,
        truncated: res.headers.get('X-Export-Truncated') === 'true',
      })));
  }
}

function appQuery(app: string | null): string {
  return app ? `?app=${encodeURIComponent(app)}` : '';
}

export function fileNameOf(disposition: string | null): string | null {
  if (!disposition) return null;
  const star = /filename\*=UTF-8''([^;]+)/i.exec(disposition);
  if (star) {
    try {
      return decodeURIComponent(star[1].trim());
    } catch {
      return star[1].trim();
    }
  }
  const plain = /filename="?([^";]+)"?/i.exec(disposition);
  return plain ? plain[1].trim() : null;
}
