import { NgComponentOutlet, NgTemplateOutlet } from '@angular/common';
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
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzIconModule } from 'ng-zorro-antd/icon';
import { WidgetConfig, WidgetMode } from '../models';
import { WidgetHostComponent } from '../widget-host.component';
import { DASHBOARD_ACTION_HANDLER, DashboardAction, runAction } from './actions';
import { Breakpoint, BREAKPOINT_COLUMNS, DashboardDraft, DashboardItem, GRID_GAP, GridRect, ResolvedWidget, ROW_HEIGHT } from './dashboard-models';
import { ElementHostComponent } from './element-host.component';
import { FilterControlComponent } from './filter-control.component';
import { FormEmbedComponent } from '../forms/form-embed.component';
import { FilterOptionsLoader, FilterStateStore } from './filter-state';
import { breakpointFor, isVisible, layoutAt } from './layout';
import { AI_FILTER_PERIOD, aiChatEnabled, AiDataSnapshot, AiWidgetSource, DASHBOARD_AI, DashboardAiRegistry, MAX_SNAPSHOT_ROWS, PAGED_AI_TYPES } from '../ai';
import { WIDGET_DATA_LOADER, WidgetDataService } from '../widget-data.service';

@Component({
  selector: 'fe-dd-dashboard-view',
  standalone: true,
  imports: [NgComponentOutlet, NgTemplateOutlet, NzButtonModule, NzIconModule, WidgetHostComponent, ElementHostComponent, FilterControlComponent, FormEmbedComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  providers: [DashboardAiRegistry],
  template: `
    <div class="fe-dv" [class.is-fixed]="draft().settings?.width === 'fixed'">
      @if (showFilterBar() && barFilters().length > 0) {
        <div class="fe-dv__filters">
          @for (f of barFilters(); track f.key) {
            <fe-dd-filter-control [filter]="f" [value]="store().values()[f.key]" [allValues]="store().values()" [loader]="optionsLoader()"
              (valueChange)="store().set(f.key, $event)" />
          }
          @if (hasSelection()) {
            <button nz-button nzType="link" nzSize="small" class="fe-dv__reset" (click)="store().reset()">Đặt lại</button>
          }
        </div>
      }
      <ng-container *ngTemplateOutlet="grid; context: { $implicit: topItems(), cols: columns() }" />
      @if (dashboardChat(); as chat) {
        <div class="fe-dv__ai" (click)="prefetchForAi()">
          <ng-container *ngComponentOutlet="chat; inputs: { title: title() || 'Toàn bộ dashboard', snapshot: dashboardSnapshot(), period: aiPeriod }" />
        </div>
      }
    </div>

    <ng-template #grid let-items let-cols="cols">
      <div class="fe-dv__grid" [style.grid-template-columns]="'repeat(' + cols + ', minmax(0, 1fr))'" [style.grid-auto-rows.px]="rowHeight" [style.gap.px]="gap">
        @for (item of items; track item.id) {
          @let rect = rectOf(item);
          <div class="fe-dv__cell" [style.grid-column]="(rect.x + 1) + ' / span ' + rect.w" [style.grid-row]="(rect.y + 1) + ' / span ' + rect.h">
            @switch (item.type) {
              @case ('widget') {
                @if (widgetConfig(item); as cfg) {
                  <fe-dd-widget-host [widget]="cfg" [mode]="mode()" [dashboardSlug]="slug()" [itemId]="item.id" [filters]="store().requestValues()"
                    [exportable]="canExport()" [refreshKey]="refreshKey()" [aiChat]="aiOn()" />
                } @else {
                  <div class="fe-dv__missing">Widget không còn tồn tại</div>
                }
              }
              @case ('filter') {
                @if (filterOf(item.filterKey); as f) {
                  <div class="fe-dv__inline-filter">
                    <fe-dd-filter-control [filter]="f" [value]="store().values()[f.key]" [allValues]="store().values()" [loader]="optionsLoader()"
                      (valueChange)="store().set(f.key, $event)" />
                  </div>
                }
              }
              @case ('element') {
                <fe-dd-element [item]="item" [activeTab]="activeTabs()[item.id] || null" (action)="run($event)" (tabChange)="setTab(item.id, $event)">
                  @if (item.elementType === 'section' || item.elementType === 'tabs') {
                    <div class="fe-dv__nested">
                      <ng-container *ngTemplateOutlet="grid; context: { $implicit: childrenOf(item), cols: columns() }" />
                    </div>
                  }
                </fe-dd-element>
              }
              @default {
                @if (item.formId) {
                  <fe-dd-form-embed [formRef]="item.formId" [preview]="mode() !== 'view'" [sourceDashboard]="slug()"
                    [showTitle]="item.config?.['showTitle'] !== false" [context]="{ filter: store().values(), user: user() }" (submitted)="onFormSubmitted()" />
                } @else {
                  <div class="fe-dv__missing">Chưa chọn form</div>
                }
              }
            }
          </div>
        }
      </div>
    </ng-template>
  `,
  styles: [`
    :host { display: block; }
    .fe-dv.is-fixed { max-width: 1440px; margin: 0 auto; }
    .fe-dv__filters { position: sticky; top: 0; z-index: 5; display: flex; flex-wrap: wrap; align-items: flex-end; gap: 12px;
      padding: 10px 12px; margin-bottom: 12px; background: var(--fe-surface, #fff); border: 1px solid var(--fe-border, #f0f0f0); border-radius: 8px; }
    .fe-dv__reset { margin-left: auto; }
    .fe-dv__ai { display: contents; }
    .fe-dv__grid { display: grid; }
    .fe-dv__cell { min-width: 0; min-height: 0; }
    .fe-dv__nested { flex: 1; min-height: 0; overflow: auto; }
    .fe-dv__inline-filter { display: flex; align-items: center; height: 100%; }
    .fe-dv__missing { display: flex; align-items: center; justify-content: center; height: 100%; border: 1px dashed var(--fe-border, #d9d9d9);
      border-radius: 8px; color: var(--fe-ink-muted, #8c8c8c); font-size: 12px; }
  `],
})
export class DashboardViewComponent implements AfterViewInit {
  private readonly host = inject(ElementRef<HTMLElement>);
  private readonly destroyRef = inject(DestroyRef);
  private readonly actionHandler = inject(DASHBOARD_ACTION_HANDLER, { optional: true });
  private readonly ai = inject(DASHBOARD_AI, { optional: true });
  private readonly aiRegistry = inject(DashboardAiRegistry);
  private readonly injector = inject(Injector);
  protected readonly aiPeriod = AI_FILTER_PERIOD;

  readonly draft = input.required<DashboardDraft>();
  readonly widgets = input<Record<string, ResolvedWidget>>({});
  readonly store = input.required<FilterStateStore>();
  readonly mode = input<WidgetMode>('view');
  readonly slug = input<string | null>(null);
  readonly optionsLoader = input<FilterOptionsLoader | null>(null);
  readonly breakpoint = input<Breakpoint | null>(null);
  readonly departments = input<string[] | null>(null);
  readonly roles = input<string[] | null>(null);
  readonly user = input<Record<string, unknown>>({});
  readonly canExport = input(false);
  readonly refreshKey = input(0);
  readonly showFilterBar = input(true);
  readonly title = input<string | null>(null);

  protected readonly aiOn = computed(() => this.mode() === 'view' && !!this.ai && aiChatEnabled(this.draft().settings));
  protected readonly dashboardChat = computed(() => (this.aiOn() ? this.ai!.dashboardChat : null));
  protected readonly dashboardSnapshot = computed<AiDataSnapshot>(() => ({
    widgetKey: `dd:${this.slug() ?? 'preview'}`,
    title: this.title() || 'Dashboard',
    widgetType: 'panel',
    period: 'filter',
    scope: { filters: this.aiRegistry.describeFilters(this.store().requestValues()) },
    generatedAt: new Date().toISOString(),
    data: { widgets: this.aiRegistry.widgets() },
  }));

  constructor() {
    effect(() => this.aiRegistry.filterLabels.set(Object.fromEntries(this.draft().filters.map((f) => [f.key, f.label]))));
    effect(() => {
      this.store().requestValues();
      if (untracked(() => this.aiPrefetched())) untracked(() => this.prefetchForAi());
    });
  }

  private readonly aiSources = computed<AiWidgetSource[]>(() =>
    this.visibleItems()
      .filter((i) => i.type === 'widget')
      .map((i) => ({ item: i, widget: this.widgetConfig(i) }))
      .filter((x): x is { item: DashboardItem; widget: WidgetConfig } => !!x.widget?.modelId && !!x.widget.query && aiChatEnabled(x.widget.interactions))
      .map(({ item, widget }) => ({ itemId: item.id, title: widget.visual?.title || 'Widget', widget })));

  private readonly aiPrefetched = signal(false);

  protected prefetchForAi(): void {
    if (!this.aiOn()) return;
    this.aiPrefetched.set(true);
    const loader = this.injector.get(WIDGET_DATA_LOADER, null) ?? this.injector.get(WidgetDataService);
    const filters = this.store().requestValues();
    this.aiRegistry.ensureAll(this.aiSources(), filters, (s) => loader.load({
      widget: s.widget,
      mode: this.mode(),
      dashboardSlug: this.slug(),
      itemId: s.itemId,
      filters,
      ...(PAGED_AI_TYPES.has(s.widget.type) ? { offset: 0, limit: MAX_SNAPSHOT_ROWS } : {}),
    })).subscribe();
  }

  protected readonly rowHeight = ROW_HEIGHT;
  protected readonly gap = GRID_GAP;
  private readonly width = signal(1280);
  protected readonly activeTabs = signal<Record<string, string>>({});

  protected readonly current = computed<Breakpoint>(() => this.breakpoint() ?? breakpointFor(this.width()));
  protected readonly columns = computed(() => BREAKPOINT_COLUMNS[this.current()]);

  private readonly visibleItems = computed(() => {
    const ctx = { breakpoint: this.current(), departments: this.departments(), roles: this.roles(), filters: this.store().values() };
    return this.draft().items.filter((i) => isVisible(i.visibility, ctx));
  });

  private readonly rects = computed(() => {
    const items = this.visibleItems();
    const map = new Map<string, GridRect>();
    const groups = new Map<string, DashboardItem[]>();
    for (const item of items) {
      const key = item.parentId ? `${item.parentId}|${item.tabKey ?? ''}` : '';
      groups.set(key, [...(groups.get(key) ?? []), item]);
    }
    for (const group of groups.values()) for (const [id, rect] of layoutAt(group, this.current())) map.set(id, rect);
    return map;
  });

  protected readonly topItems = computed(() => this.visibleItems().filter((i) => !i.parentId));
  protected readonly barFilters = computed(() => this.draft().filters.filter((f) => (f.placement ?? 'bar') === 'bar'));
  protected readonly hasSelection = computed(() => Object.keys(this.store().toQueryParams()).some((k) => this.store().toQueryParams()[k] !== null));

  ngAfterViewInit(): void {
    const el = this.host.nativeElement;
    this.width.set(el.clientWidth || 1280);
    if (typeof ResizeObserver === 'undefined') return;
    const observer = new ResizeObserver((entries) => this.width.set(entries[0]?.contentRect.width || el.clientWidth));
    observer.observe(el);
    this.destroyRef.onDestroy(() => observer.disconnect());
  }

  protected rectOf(item: DashboardItem): GridRect {
    const rect = this.rects().get(item.id) ?? item.layout.lg;
    const cols = this.columns();
    const w = Math.min(rect.w, cols);
    return { x: Math.min(rect.x, cols - w), y: rect.y, w, h: rect.h };
  }

  protected childrenOf(container: DashboardItem): DashboardItem[] {
    const tab = container.elementType === 'tabs'
      ? this.activeTabs()[container.id] ?? ((container.config?.['tabs'] as { key: string }[] | undefined)?.[0]?.key ?? null)
      : null;
    return this.visibleItems().filter((i) => i.parentId === container.id && (container.elementType !== 'tabs' || i.tabKey === tab));
  }

  protected setTab(itemId: string, key: string): void {
    this.activeTabs.update((t) => ({ ...t, [itemId]: key }));
  }

  protected widgetConfig(item: DashboardItem): WidgetConfig | null {
    const w = item.widgetId ? this.widgets()[item.widgetId] : undefined;
    if (!w) return null;
    const override = item.config ?? {};
    const interactions = { ...(w.interactions ?? {}) };
    const pointAction = override['onPointClick'];
    if (pointAction && typeof pointAction === 'object') interactions['onPointClick'] = pointAction;
    return {
      id: w.id,
      type: w.widgetType,
      modelId: w.modelId,
      query: w.query,
      visual: { ...(w.visual ?? {}), ...(override['title'] ? { title: String(override['title']) } : {}), ...(override['subtitle'] ? { subtitle: String(override['subtitle']) } : {}) },
      interactions,
    };
  }

  protected filterOf(key: string | null | undefined) {
    return this.draft().filters.find((f) => f.key === key) ?? null;
  }

  protected onFormSubmitted(): void {
    this.actionHandler?.refresh([]);
  }

  protected run(action: DashboardAction): void {
    if (!this.actionHandler) return;
    const error = runAction(action, { filter: this.store().values(), user: this.user(), dashboard: { code: this.slug() }, now: new Date().toISOString() }, this.actionHandler);
    if (error) this.actionHandler.notify(error);
  }
}
