import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, DestroyRef, effect, inject, Injectable, input, signal, untracked } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { catchError, from, map, Observable, of, switchMap, throwError } from 'rxjs';
import { NzBreadCrumbModule } from 'ng-zorro-antd/breadcrumb';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzDrawerModule } from 'ng-zorro-antd/drawer';
import { NzIconModule } from 'ng-zorro-antd/icon';
import { NzMessageService } from 'ng-zorro-antd/message';
import { NzResultModule } from 'ng-zorro-antd/result';
import { NzSkeletonModule } from 'ng-zorro-antd/skeleton';
import { NzToolTipModule } from 'ng-zorro-antd/tooltip';
import { apiErrorOf } from '@fe/core-http';
import { AuthService } from '@fe/core-auth';
import {
  DASHBOARD_ACTION_HANDLER,
  DashboardActionHandler,
  DashboardViewComponent,
  FilterControlComponent,
  FilterOptionsLoader,
  FilterStateStore,
  FormDrawerService,
  TabularResult,
  WIDGET_AI_COMMENTARY,
  WIDGET_DATA_LOADER,
  WIDGET_EXPORTER,
  WidgetDataLoader,
  WidgetDataRequest,
  WidgetExporter,
  WidgetExportRequest,
} from '@fe/shared-dashboard-runtime';
import { AiCommentaryTriggerComponent } from './ai-commentary-trigger.component';
import { VIEWER_ERRORS, ViewerApiService, ViewerDashboard, withAiCommentaryFlags } from './viewer-api.service';
import { ViewerStateService } from './viewer-state.service';

@Injectable()
export class ViewerPageContext {
  slug = '';
  app: string | null = null;
  readonly store = new FilterStateStore();
  readonly refreshKey = signal(0);
}

@Injectable()
export class ViewerDataLoader implements WidgetDataLoader {
  private readonly api = inject(ViewerApiService);
  private readonly ctx = inject(ViewerPageContext);

  load(request: WidgetDataRequest): Observable<TabularResult | null> {
    if (!request.itemId) return of(null);
    return this.api.itemData(this.ctx.slug, request.itemId, this.ctx.app, {
      filters: request.filters ?? {},
      offset: request.offset,
      limit: request.limit,
      sort: request.sort,
    });
  }
}

@Injectable()
export class ViewerExporter implements WidgetExporter {
  private readonly api = inject(ViewerApiService);
  private readonly ctx = inject(ViewerPageContext);
  private readonly message = inject(NzMessageService);

  export(request: WidgetExportRequest): Observable<void> {
    return this.api.exportItem(request.dashboardSlug, request.itemId, this.ctx.app, request.format, { filters: request.filters, sort: request.sort }).pipe(
      map((file) => {
        const url = URL.createObjectURL(file.blob);
        const a = document.createElement('a');
        a.href = url;
        a.download = file.fileName;
        a.click();
        setTimeout(() => URL.revokeObjectURL(url), 1000);
        if (file.truncated) this.message.warning('Dữ liệu quá lớn — chỉ xuất 100.000 dòng đầu.');
      }),
      catchError((err: { error?: unknown; message?: string }) =>
        from(err?.error instanceof Blob ? err.error.text() : Promise.resolve('')).pipe(
          switchMap((text) => {
            let description = err?.message || 'Không xuất được dữ liệu.';
            try {
              description = (JSON.parse(text) as { errors?: { description?: string }[] }).errors?.[0]?.description ?? description;
            } catch {
              description = err?.message || 'Không xuất được dữ liệu.';
            }
            this.message.error(description);
            return throwError(() => err);
          }),
        ),
      ),
    );
  }
}

@Injectable()
export class ViewerActionHandler implements DashboardActionHandler {
  private readonly router = inject(Router);
  private readonly forms = inject(FormDrawerService);
  private readonly message = inject(NzMessageService);
  private readonly ctx = inject(ViewerPageContext);

  openUrl(url: string, target: '_self' | '_blank'): void {
    if (target === '_self' && url.startsWith('/') && !url.startsWith('//')) this.router.navigateByUrl(url);
    else window.open(url, target, 'noopener,noreferrer');
  }

  openDashboard(slug: string, filters: Record<string, unknown>): void {
    const params: Record<string, string | null> = { app: this.ctx.app };
    for (const [key, value] of Object.entries(filters)) {
      if (value === null || value === undefined || value === '') continue;
      params[`f.${key}`] = Array.isArray(value) ? value.join(',') : String(value);
    }
    this.router.navigate(['/d', slug], { queryParams: params });
  }

  openForm(form: string, mode: 'create' | 'update', prefill: Record<string, unknown>, recordId?: string | null): void {
    this.forms
      .open({ form, mode, prefill, recordId, sourceDashboard: this.ctx.slug, context: { filter: this.ctx.store.values() } })
      .subscribe((result) => {
        if (result) this.refresh();
      });
  }

  setFilter(key: string, value: unknown): void {
    this.ctx.store.set(key, value);
  }

  crossFilter(key: string, value: unknown): void {
    this.ctx.store.set(key, value);
  }

  drilldown(): void {
    this.message.info('Bấm vào một điểm trên biểu đồ để đi sâu.');
  }

  refresh(): void {
    this.ctx.refreshKey.update((k) => k + 1);
  }

  exportData(): void {
    this.message.info('Dùng nút tải xuống ở góc phải mỗi widget để xuất dữ liệu.');
  }

  notify(message: string): void {
    this.message.warning(message);
  }
}

type ViewerError = { kind: 'hidden' | 'denied' | 'missing' | 'other'; message: string };

const MOBILE_QUERY = '(max-width: 768px)';

@Component({
  selector: 'fe-dv-viewer-dashboard-page',
  standalone: true,
  imports: [DatePipe, DashboardViewComponent, FilterControlComponent, NzBreadCrumbModule, NzButtonModule, NzDrawerModule, NzIconModule, NzResultModule, NzSkeletonModule, NzToolTipModule],
  providers: [
    ViewerPageContext,
    { provide: WIDGET_DATA_LOADER, useClass: ViewerDataLoader },
    { provide: WIDGET_EXPORTER, useClass: ViewerExporter },
    { provide: DASHBOARD_ACTION_HANDLER, useClass: ViewerActionHandler },
    { provide: WIDGET_AI_COMMENTARY, useValue: AiCommentaryTriggerComponent },
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './viewer-dashboard.page.html',
  styleUrl: './viewer-dashboard.page.scss',
})
export class ViewerDashboardPage {
  private readonly api = inject(ViewerApiService);
  private readonly state = inject(ViewerStateService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly auth = inject(AuthService);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly ctx = inject(ViewerPageContext);

  readonly slug = input.required<string>();

  protected readonly dashboard = signal<ViewerDashboard | null>(null);
  protected readonly loading = signal(true);
  protected readonly error = signal<ViewerError | null>(null);
  protected readonly filtersOpen = signal(false);
  protected readonly isMobile = signal(typeof matchMedia !== 'undefined' && matchMedia(MOBILE_QUERY).matches);
  protected readonly lastRefresh = signal(new Date());

  protected readonly barFilters = computed(() => (this.dashboard()?.draft.filters ?? []).filter((f) => (f.placement ?? 'bar') === 'bar'));
  protected readonly activeFilterCount = computed(() => Object.keys(this.ctx.store.requestValues()).length);
  protected readonly hasSelection = computed(() => Object.values(this.ctx.store.toQueryParams()).some((v) => v !== null));
  protected readonly autoRefreshMinutes = computed(() => {
    const minutes = Number(this.dashboard()?.draft.settings?.autoRefreshMinutes ?? 0);
    return Number.isFinite(minutes) && minutes > 0 ? Math.max(1, minutes) : null;
  });
  protected readonly user = computed<Record<string, unknown>>(() => {
    const u = this.auth.user();
    return { id: u?.id, name: u?.name, email: u?.email, department: this.auth.departmentCode() ?? null };
  });

  protected readonly optionsLoader: FilterOptionsLoader = (key, search, parents) =>
    this.api.filterOptions(this.ctx.slug, key, this.ctx.app, search, parents);

  constructor() {
    effect(() => {
      const slug = this.slug();
      untracked(() => this.load(slug));
    });

    effect(() => {
      const params = this.ctx.store.toQueryParams();
      if (!this.dashboard()) return;
      untracked(() => {
        const current = this.route.snapshot.queryParamMap;
        const changed = Object.entries(params).some(([k, v]) => (current.get(k) ?? null) !== v);
        if (changed) this.router.navigate([], { relativeTo: this.route, queryParams: params, queryParamsHandling: 'merge', replaceUrl: true });
      });
    });

    effect((onCleanup) => {
      const minutes = this.autoRefreshMinutes();
      if (!minutes) return;
      const timer = setInterval(() => {
        if (typeof document === 'undefined' || document.visibilityState === 'visible') this.refresh();
      }, minutes * 60_000);
      onCleanup(() => clearInterval(timer));
    });

    if (typeof matchMedia !== 'undefined') {
      const media = matchMedia(MOBILE_QUERY);
      const listener = (e: MediaQueryListEvent) => this.isMobile.set(e.matches);
      media.addEventListener('change', listener);
      this.destroyRef.onDestroy(() => media.removeEventListener('change', listener));
    }
    this.destroyRef.onDestroy(() => this.state.currentSlug.set(null));
  }

  private load(slug: string): void {
    const app = this.route.snapshot.queryParamMap.get('app') ?? this.state.app()?.code ?? null;
    this.ctx.slug = slug;
    this.ctx.app = app;
    this.state.currentSlug.set(slug);
    this.loading.set(true);
    this.error.set(null);
    this.api.dashboard(slug, app).subscribe({
      next: (d) => {
        this.ctx.app = d.app?.code ?? app;
        this.ctx.store.setDefinitions(d.draft.filters);
        this.ctx.store.fromQueryParams(this.queryParams());
        this.dashboard.set(withAiCommentaryFlags(d));
        this.loading.set(false);
        this.lastRefresh.set(new Date());
        if (d.app && d.app.code !== this.state.app()?.code) this.state.selectApp(d.app.code);
      },
      error: (err: unknown) => {
        this.dashboard.set(null);
        this.loading.set(false);
        this.error.set(toViewerError(err));
      },
    });
  }

  private queryParams(): Record<string, string | null> {
    const map = this.route.snapshot.queryParamMap;
    return Object.fromEntries(map.keys.map((k) => [k, map.get(k)]));
  }

  protected refresh(): void {
    this.ctx.refreshKey.update((k) => k + 1);
    this.lastRefresh.set(new Date());
  }

  protected resetFilters(): void {
    this.ctx.store.reset();
  }

  protected retry(): void {
    this.load(this.slug());
  }
}

function toViewerError(err: unknown): ViewerError {
  const e = apiErrorOf(err);
  const message = e?.message || 'Không tải được dashboard.';
  if (e?.errorCode === VIEWER_ERRORS.hidden) return { kind: 'hidden', message };
  if (e?.errorCode === VIEWER_ERRORS.noPermission || e?.status === 403) return { kind: 'denied', message };
  if (e?.errorCode === VIEWER_ERRORS.notFound || e?.status === 404) return { kind: 'missing', message };
  return { kind: 'other', message };
}
