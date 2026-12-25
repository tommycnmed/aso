import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzIconModule } from 'ng-zorro-antd/icon';
import { NzPopoverModule } from 'ng-zorro-antd/popover';
import { NzSelectModule } from 'ng-zorro-antd/select';
import { NzSpinModule } from 'ng-zorro-antd/spin';
import { NzToolTipModule } from 'ng-zorro-antd/tooltip';
import { FormsModule } from '@angular/forms';
import { AiCommentaryViewComponent } from '../components/ai-commentary-view.component';
import { AiCommentary, ViewerAiCommentary } from '../models';
import { ViewerApiService } from './viewer-api.service';

@Component({
  selector: 'fe-dv-ai-commentary-trigger',
  standalone: true,
  imports: [DatePipe, FormsModule, NzButtonModule, NzIconModule, NzPopoverModule, NzSelectModule, NzSpinModule, NzToolTipModule, AiCommentaryViewComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <button nz-button nzType="text" nzSize="small" class="fe-act__btn" aria-label="Nhận xét AI"
      nz-popover nzPopoverTrigger="click" nzPopoverPlacement="bottomRight" [nzPopoverContent]="panel"
      [nzPopoverTitle]="'Nhận xét AI · ' + title()" nzPopoverOverlayClassName="fe-act__overlay"
      (nzPopoverVisibleChange)="onOpen($event)"
      nz-tooltip nzTooltipTitle="Nhận xét AI hằng ngày">
      <span nz-icon nzType="bulb" nzTheme="outline"></span>
    </button>
    <ng-template #panel>
      <div class="fe-act">
        @if (loading()) {
          <nz-spin nzSimple class="fe-act__spin" />
        } @else if (error()) {
          <div class="fe-act__empty">{{ error() }}</div>
        } @else if (data(); as d) {
          @if (d.departments.length > 1) {
            <nz-select nzSize="small" class="fe-act__dept" [ngModel]="d.department" (ngModelChange)="load($event)">
              @for (dep of d.departments; track dep.code) {
                <nz-option [nzValue]="dep.code" [nzLabel]="dep.label" />
              }
            </nz-select>
          }
          @if (current(); as c) {
            <div class="fe-act__meta">
              {{ c.periodLabel }}
              @if (c.departmentLabel) { · {{ c.departmentLabel }} }
              @if (c.outdated) { · <span class="fe-act__warn">widget đã sửa sau kỳ này</span> }
            </div>
            <fe-ds-ai-commentary-view [content]="c.content" [markdown]="c.markdown" />
            <div class="fe-act__foot">
              AI: {{ c.connectionLabel || c.providerCode || 'không rõ' }}@if (c.model) { · {{ c.model }} } · tạo {{ c.generatedAt | date: 'HH:mm dd/MM/yyyy' }}
            </div>
            @if (d.items.length > 1) {
              <div class="fe-act__history-title">Các kỳ trước</div>
              <div class="fe-act__history">
                @for (item of d.items; track item.id) {
                  <button type="button" class="fe-act__period" [class.is-active]="item.id === c.id" (click)="selected.set(item.id)">
                    <span>{{ item.periodLabel }}</span>
                    @if (item.content?.headline; as h) {
                      <span class="fe-act__period-headline">{{ h }}</span>
                    }
                  </button>
                }
              </div>
            }
          } @else {
            <div class="fe-act__empty">Chưa có nhận xét. Nhận xét được tạo lúc 06:00 theo tần suất cấu hình của widget.</div>
          }
        }
      </div>
    </ng-template>
  `,
  styles: [`
    .fe-act__btn { color: var(--fe-ink-3, #8c8c8c); }
    .fe-act { width: min(420px, calc(100vw - 48px)); max-height: 70vh; overflow-y: auto; display: flex; flex-direction: column; gap: 8px; }
    .fe-act__spin { display: block; padding: 24px 0; text-align: center; }
    .fe-act__dept { width: 100%; }
    .fe-act__meta, .fe-act__foot { font-size: 12px; color: var(--fe-ink-3, #8c8c8c); }
    .fe-act__warn { color: #d46b08; }
    .fe-act__empty { padding: 16px 0; font-size: 13px; color: var(--fe-ink-3, #8c8c8c); text-align: center; }
    .fe-act__history-title { margin-top: 4px; font-size: 12px; font-weight: 600; color: var(--fe-ink-3, #8c8c8c); }
    .fe-act__history { display: flex; flex-direction: column; gap: 2px; }
    .fe-act__period { display: flex; flex-direction: column; align-items: flex-start; gap: 1px; width: 100%; padding: 4px 8px; text-align: left;
      border: 0; border-radius: 4px; background: transparent; cursor: pointer; font-size: 12px; color: var(--fe-ink-2, #595959); }
    .fe-act__period:hover { background: var(--fe-fill, #f5f5f5); }
    .fe-act__period.is-active { background: var(--fe-primary-bg, #e6f4ff); color: var(--fe-primary, #1677ff); }
    .fe-act__period-headline { color: var(--fe-ink-3, #8c8c8c); overflow: hidden; text-overflow: ellipsis; white-space: nowrap; max-width: 100%; }
  `],
})
export class AiCommentaryTriggerComponent {
  private readonly api = inject(ViewerApiService);
  private readonly route = inject(ActivatedRoute);

  readonly dashboardSlug = input.required<string>();
  readonly itemId = input.required<string>();
  readonly title = input('Widget');

  protected readonly data = signal<ViewerAiCommentary | null>(null);
  protected readonly loading = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly selected = signal<string | null>(null);
  private loaded = false;

  protected readonly current = computed<AiCommentary | null>(() => {
    const items = this.data()?.items ?? [];
    const id = this.selected();
    return items.find((i) => i.id === id) ?? items[0] ?? null;
  });

  protected onOpen(visible: boolean): void {
    if (visible && !this.loaded) this.load(null);
  }

  protected load(department: string | null): void {
    this.loaded = true;
    this.loading.set(true);
    this.error.set(null);
    this.selected.set(null);
    const app = this.route.snapshot.queryParamMap.get('app');
    this.api.itemAiCommentary(this.dashboardSlug(), this.itemId(), app, department).subscribe({
      next: (d) => {
        this.data.set(d);
        this.loading.set(false);
      },
      error: (err: Error) => {
        this.loaded = false;
        this.error.set(err.message);
        this.loading.set(false);
      },
    });
  }
}
