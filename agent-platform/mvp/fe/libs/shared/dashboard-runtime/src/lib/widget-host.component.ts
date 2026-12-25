import { NgComponentOutlet } from '@angular/common';
import {
  AfterViewInit,
  ChangeDetectionStrategy,
  Component,
  computed,
  DestroyRef,
  effect,
  ElementRef,
  inject,
  Injector,
  input,
  signal,
  untracked,
} from '@angular/core';
import { Subscription } from 'rxjs';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzDropDownModule } from 'ng-zorro-antd/dropdown';
import { NzIconModule } from 'ng-zorro-antd/icon';
import { NzSkeletonModule } from 'ng-zorro-antd/skeleton';
import { NzToolTipModule } from 'ng-zorro-antd/tooltip';
import './builtins';
import { QuerySort, ChartPoint, QuerySpec, TabularResult, WidgetConfig, WidgetMode } from './models';
import { getWidget } from './registry';
import { exportFormatsOf, WIDGET_DATA_LOADER, WIDGET_EXPORTER, WidgetDataLoader, WidgetDataService } from './widget-data.service';
import { TablePageRequest } from './widgets/table-widget.component';
import { DASHBOARD_ACTION_HANDLER, DashboardAction, runAction } from './dashboard/actions';
import { AI_FILTER_PERIOD, aiChatEnabled, aiCommentaryEnabled, DASHBOARD_AI, DashboardAiRegistry, WIDGET_AI_COMMENTARY, widgetAiSnapshot } from './ai';

export type WidgetStatus = 'idle' | 'loading' | 'ready' | 'empty' | 'error';

const PAGED_TYPES = new Set(['table', 'summary_table', 'pivot']);
const CLICKABLE_TYPES = new Set(['line', 'area', 'bar', 'combo', 'pie', 'funnel', 'scatter', 'heatmap', 'treemap', 'gauge']);

@Component({
  selector: 'fe-dd-widget-host',
  standalone: true,
  imports: [NgComponentOutlet, NzButtonModule, NzDropDownModule, NzIconModule, NzSkeletonModule, NzToolTipModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="fe-dd-host" [class.is-edit]="mode() === 'edit'">
      @if (drillPath().length > 0) {
        <div class="fe-dd-host__drill">
          <button nz-button nzType="link" nzSize="small" (click)="drillBack()"><span nz-icon nzType="arrow-left"></span> Quay lại</button>
          @for (label of drillPath(); track $index) {
            <span class="fe-dd-host__crumb">{{ label }}</span>
          }
        </div>
      }
      @if ((showTitle() && (title() || subtitle())) || sourceNote() || commentaryTrigger() || aiTrigger() || exportFormats().length > 0) {
        <header class="fe-dd-host__head">
          <div class="fe-dd-host__titles">
            @if (showTitle() && title()) {
              <h3 class="fe-dd-host__title">{{ title() }}</h3>
            }
            @if (showTitle() && subtitle()) {
              <p class="fe-dd-host__sub">{{ subtitle() }}</p>
            }
          </div>
          @if (sourceNote()) {
            <span nz-icon nzType="info-circle" nzTheme="outline" class="fe-dd-host__source"
              nz-tooltip [nzTooltipTitle]="sourceNote()" nzTooltipPlacement="topRight" [attr.aria-label]="sourceNote()"></span>
          }
          @if (commentaryTrigger(); as commentary) {
            <span class="fe-dd-host__ai">
              <ng-container *ngComponentOutlet="commentary; inputs: commentaryInputs()" />
            </span>
          }
          @if (aiTrigger(); as trigger) {
            <span class="fe-dd-host__ai">
              <ng-container *ngComponentOutlet="trigger; inputs: aiInputs()" />
            </span>
          }
          @if (exportFormats().length > 0) {
            <button nz-button nzType="text" nzSize="small" class="fe-dd-host__export" [nzLoading]="exporting()"
              nz-dropdown [nzDropdownMenu]="exportMenu" nzTrigger="click" nzPlacement="bottomRight"
              nz-tooltip nzTooltipTitle="Xuất dữ liệu" aria-label="Xuất dữ liệu">
              @if (!exporting()) {
                <span nz-icon nzType="download"></span>
              }
            </button>
            <nz-dropdown-menu #exportMenu="nzDropdownMenu">
              <ul nz-menu>
                @for (f of exportFormats(); track f) {
                  <li nz-menu-item (click)="exportAs(f)">{{ f === 'xlsx' ? 'Excel (.xlsx)' : 'CSV (.csv)' }}</li>
                }
              </ul>
            </nz-dropdown-menu>
          }
        </header>
      }
      <div class="fe-dd-host__body">
        @switch (status()) {
          @case ('error') {
            <div class="fe-dd-host__state fe-dd-host__state--error" role="alert">
              <span nz-icon nzType="exclamation-circle" nzTheme="outline"></span>
              <span class="fe-dd-host__msg">{{ error() }}</span>
              <button nz-button nzSize="small" (click)="retry()">Thử lại</button>
            </div>
          }
          @case ('empty') {
            <div class="fe-dd-host__state">
              <span nz-icon nzType="inbox" nzTheme="outline"></span>
              <span class="fe-dd-host__msg">{{ emptyText() }}</span>
            </div>
          }
          @case ('ready') {
            @if (component(); as cmp) {
              <ng-container *ngComponentOutlet="cmp; inputs: rendererInputs()" />
            } @else {
              <div class="fe-dd-host__state">Loại widget "{{ widget().type }}" chưa được hỗ trợ.</div>
            }
          }
          @default {
            <nz-skeleton class="fe-dd-host__skeleton" [nzActive]="true" [nzTitle]="false" [nzParagraph]="{ rows: 3 }" />
          }
        }
      </div>
    </section>
  `,
  styles: [`
    :host { display: block; height: 100%; }
    .fe-dd-host { display: flex; flex-direction: column; height: 100%; padding: 12px 16px; background: var(--fe-surface, #fff);
      border: 1px solid var(--fe-border, #f0f0f0); border-radius: 8px; box-sizing: border-box; }
    .fe-dd-host__head { display: flex; align-items: flex-start; gap: 8px; margin-bottom: 8px; }
    .fe-dd-host__drill { display: flex; flex-wrap: wrap; align-items: center; gap: 4px; margin: -4px 0 6px -8px; font-size: 12px; }
    .fe-dd-host__crumb { padding: 0 6px; border-radius: 10px; background: var(--fe-fill, #f5f5f5); color: var(--fe-ink-2, #595959); }
    .fe-dd-host__titles { flex: 1; min-width: 0; }
    .fe-dd-host__source { margin-top: 3px; font-size: 13px; color: var(--fe-ink-3, #8c8c8c); cursor: help; }
    .fe-dd-host__ai { margin: -4px 0 0; flex: none; }
    .fe-dd-host__export { margin: -4px -8px 0 auto; color: var(--fe-ink-3, #8c8c8c); }
    .fe-dd-host__title { margin: 0; font-size: 14px; font-weight: 600; color: var(--fe-ink, #1f1f1f); }
    .fe-dd-host__sub { margin: 2px 0 0; font-size: 12px; color: var(--fe-ink-3, #8c8c8c); }
    .fe-dd-host__body { flex: 1; min-height: 0; position: relative; }
    .fe-dd-host__state { display: flex; flex-direction: column; align-items: center; justify-content: center; gap: 8px;
      height: 100%; min-height: 96px; color: var(--fe-ink-3, #8c8c8c); text-align: center; font-size: 13px; }
    .fe-dd-host__state [nz-icon] { font-size: 22px; }
    .fe-dd-host__state--error { color: #cf1322; }
    .fe-dd-host__msg { max-width: 360px; }
  `],
})
export class WidgetHostComponent implements AfterViewInit {
  private readonly host = inject(ElementRef<HTMLElement>);
  private readonly destroyRef = inject(DestroyRef);
  private readonly injector = inject(Injector);
  private get loader(): WidgetDataLoader {
    return this.injector.get(WIDGET_DATA_LOADER, null) ?? this.injector.get(WidgetDataService);
  }

  readonly widget = input.required<WidgetConfig>();
  readonly mode = input<WidgetMode>('view');
  readonly dashboardSlug = input<string | null>(null);
  readonly itemId = input<string | null>(null);
  readonly filters = input<Record<string, unknown>>({});
  readonly data = input<TabularResult | null | undefined>(undefined);
  readonly showTitle = input(true);
  readonly lazy = input(true);
  readonly exportable = input(false);
  readonly refreshKey = input(0);
  readonly aiChat = input(false);

  private readonly exporter = inject(WIDGET_EXPORTER, { optional: true });
  private readonly actionHandler = inject(DASHBOARD_ACTION_HANDLER, { optional: true });
  private readonly ai = inject(DASHBOARD_AI, { optional: true });
  private readonly aiRegistry = inject(DashboardAiRegistry, { optional: true });
  private readonly aiCommentary = inject(WIDGET_AI_COMMENTARY, { optional: true });
  protected readonly exporting = signal(false);

  protected readonly status = signal<WidgetStatus>('idle');
  protected readonly error = signal<string | null>(null);
  private readonly result = signal<TabularResult | null>(null);
  private readonly visible = signal(false);
  private readonly paging = signal<{ offset: number; limit: number; sort: QuerySort[] } | null>(null);
  private readonly drillStack = signal<{ query: QuerySpec; label: string }[]>([]);
  protected readonly drillPath = computed(() => this.drillStack().map((d) => d.label));
  private readonly drillQuery = computed(() => {
    const stack = this.drillStack();
    return stack.length === 0 ? null : stack[stack.length - 1].query;
  });
  private subscription?: Subscription;
  private lastKey: string | null = null;

  protected readonly title = computed(() => this.widget().visual?.title ?? '');
  protected readonly subtitle = computed(() => this.widget().visual?.subtitle ?? '');
  protected readonly sourceNote = computed(() => this.widget().visual?.sourceNote ?? '');
  protected readonly emptyText = computed(() => this.widget().visual?.emptyText || 'Chưa có dữ liệu trong khoảng thời gian này');
  protected readonly component = computed(() => getWidget(this.widget().type)?.component ?? null);
  protected readonly exportFormats = computed(() => {
    const widget = this.widget();
    if (this.mode() !== 'view' || !this.exportable() || !this.exporter || !this.dashboardSlug() || !this.itemId() || !widget.modelId) return [];
    return exportFormatsOf(widget.interactions);
  });

  protected readonly aiTrigger = computed(() => {
    const widget = this.widget();
    if (this.mode() !== 'view' || !this.ai || !this.aiChat() || !aiChatEnabled(widget.interactions)) return null;
    if (!widget.modelId || this.status() !== 'ready') return null;
    return this.ai.widgetTrigger;
  });

  protected readonly commentaryTrigger = computed(() => {
    const widget = this.widget();
    if (this.mode() !== 'view' || !this.aiCommentary || !this.dashboardSlug() || !this.itemId() || !widget.modelId) return null;
    return aiCommentaryEnabled(widget.interactions) ? this.aiCommentary : null;
  });

  protected readonly commentaryInputs = computed(() => ({
    dashboardSlug: this.dashboardSlug(),
    itemId: this.itemId(),
    title: this.title() || 'Widget',
  }));

  protected readonly aiInputs = computed(() => {
    const key = `dd:${this.dashboardSlug() ?? 'preview'}:${this.itemId() ?? this.widget().id ?? 'widget'}`;
    const title = this.title() || this.widget().visual?.title || 'Widget';
    const filters = this.aiRegistry?.describeFilters(this.filters()) ?? this.filters();
    return {
      title,
      contextKey: key,
      period: AI_FILTER_PERIOD,
      snapshot: widgetAiSnapshot(key, title, this.widget().type, filters, this.result()),
    };
  });

  private readonly effectiveConfig = computed<WidgetConfig>(() => {
    const widget = this.widget();
    const drill = this.drillQuery();
    const base = drill ? { ...widget, query: drill } : widget;
    const paging = this.paging();
    return paging && base.query ? { ...base, query: { ...base.query, offset: paging.offset, limit: paging.limit, sort: paging.sort } } : base;
  });

  private readonly pageRequest: TablePageRequest = (page) => this.paging.set(page);

  protected readonly rendererInputs = computed(() => ({
    config: this.effectiveConfig(),
    data: this.result(),
    ...(CLICKABLE_TYPES.has(this.widget().type) ? { onPointClick: (point: ChartPoint) => this.onPoint(point) } : {}),
    ...(PAGED_TYPES.has(this.widget().type) && this.mode() !== 'edit' ? { pageRequest: this.pageRequest } : {}),
  }));

  constructor() {
    effect(() => {
      const provided = this.data();
      const widget = this.effectiveConfig();
      const filters = this.filters();
      const refresh = this.refreshKey();
      const visible = this.visible() || !this.lazy();
      untracked(() => {
        if (provided !== undefined) {
          this.subscription?.unsubscribe();
          this.lastKey = null;
          this.apply(provided);
          return;
        }
        if (!visible) return;
        const key = JSON.stringify([widget, filters, this.mode(), this.itemId(), refresh]);
        if (key === this.lastKey) return;
        this.lastKey = key;
        this.load(widget, filters);
      });
    });
    this.destroyRef.onDestroy(() => {
      this.subscription?.unsubscribe();
      const itemId = this.itemId();
      if (itemId) this.aiRegistry?.remove(itemId);
    });
    effect(() => {
      const id = this.widget().id;
      untracked(() => {
        if (id !== this.drilledWidgetId) {
          this.drilledWidgetId = id ?? null;
          this.drillStack.set([]);
        }
      });
    });
  }

  private drilledWidgetId: string | null = null;

  ngAfterViewInit(): void {
    if (typeof IntersectionObserver === 'undefined') {
      this.visible.set(true);
      return;
    }
    const observer = new IntersectionObserver((entries) => {
      if (entries.some((e) => e.isIntersecting)) {
        this.visible.set(true);
        observer.disconnect();
      }
    }, { rootMargin: '200px' });
    observer.observe(this.host.nativeElement);
    this.destroyRef.onDestroy(() => observer.disconnect());
  }

  protected exportAs(format: 'xlsx' | 'csv'): void {
    const slug = this.dashboardSlug();
    const itemId = this.itemId();
    if (!this.exporter || !slug || !itemId || this.exporting()) return;
    this.exporting.set(true);
    this.exporter
      .export({ dashboardSlug: slug, itemId, format, filters: this.filters(), sort: this.paging()?.sort, title: this.title() })
      .subscribe({ complete: () => this.exporting.set(false), error: () => this.exporting.set(false) });
  }

  protected retry(): void {
    this.load(this.effectiveConfig(), this.filters());
  }

  protected onPoint(point: ChartPoint): void {
    if (this.mode() === 'edit') return;
    const raw = this.widget().interactions?.['onPointClick'] as
      | (DashboardAction & { action?: string })
      | undefined;
    if (!raw) return;
    const action: DashboardAction = { ...raw, type: raw.type ?? (raw.action as DashboardAction['type']) };

    if (action.type === 'drilldown') {
      this.drill(action, point);
      return;
    }
    if (!this.actionHandler) return;
    const error = runAction(action, { filter: this.filters(), point: point as unknown as Record<string, unknown> }, this.actionHandler);
    if (error) this.actionHandler.notify(error);
  }

  protected drillBack(): void {
    this.drillStack.update((stack) => stack.slice(0, -1));
  }

  private drill(action: DashboardAction, point: ChartPoint): void {
    const levels = action.levels ?? [];
    const step = this.drillStack().length;
    const next = levels[step + 1];
    if (!next) return;

    const base = this.drillQuery() ?? this.widget().query;
    if (!base) return;

    const dimensions = [...(base.dimensions ?? [])];
    if (dimensions.length === 0) dimensions.push({ field: next });
    else dimensions[0] = { field: next };

    const filters = [...(base.filters ?? [])];
    if (point.field && point.value !== undefined && point.value !== null)
      filters.push({ field: point.field, op: 'eq', value: point.value });

    this.drillStack.update((stack) => [...stack, {
      query: { ...base, dimensions, filters, offset: 0 },
      label: point.label ?? String(point.value ?? next),
    }]);
  }

  private load(widget: WidgetConfig, filters: Record<string, unknown>): void {
    const def = getWidget(widget.type);
    if (!widget.modelId || !widget.query) {
      this.status.set(def?.modelOptional ? 'ready' : 'empty');
      this.result.set(null);
      return;
    }
    this.subscription?.unsubscribe();
    this.status.set('loading');
    this.error.set(null);
    const paging = this.paging();
    this.subscription = this.loader.load({
      widget,
      mode: this.mode(),
      dashboardSlug: this.dashboardSlug(),
      itemId: this.itemId(),
      filters,
      ...(paging ?? {}),
    }).subscribe({
      next: (result) => this.apply(result),
      error: (err: unknown) => {
        this.status.set('error');
        this.error.set(err instanceof Error && err.message ? err.message : 'Không tải được dữ liệu.');
      },
    });
  }

  private apply(result: TabularResult | null): void {
    this.result.set(result);
    const isStatic = !!getWidget(this.widget().type)?.modelOptional;
    this.status.set(!result ? (isStatic ? 'ready' : 'empty') : result.rows.length === 0 && !isStatic ? 'empty' : 'ready');
    const itemId = this.itemId();
    if (itemId && this.aiRegistry && this.mode() === 'view' && !isStatic && aiChatEnabled(this.widget().interactions))
      this.aiRegistry.report(itemId, this.title() || this.widget().visual?.title || 'Widget', this.widget().type, result, this.filters());
  }
}
