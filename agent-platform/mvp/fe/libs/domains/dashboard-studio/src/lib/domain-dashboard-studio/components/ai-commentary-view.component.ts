import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { NzIconModule } from 'ng-zorro-antd/icon';
import { NzTagModule } from 'ng-zorro-antd/tag';
import { AiCommentaryContent } from '../models';

const PRIORITY: Record<string, { label: string; color: string }> = {
  high: { label: 'Ưu tiên cao', color: 'red' },
  medium: { label: 'Ưu tiên vừa', color: 'orange' },
  low: { label: 'Ưu tiên thấp', color: 'blue' },
};

const TREND: Record<string, { icon: string; label: string }> = {
  up: { icon: 'rise', label: 'Tăng' },
  down: { icon: 'fall', label: 'Giảm' },
  flat: { icon: 'line', label: 'Đi ngang' },
  mixed: { icon: 'swap', label: 'Trái chiều' },
};

@Component({
  selector: 'fe-ds-ai-commentary-view',
  standalone: true,
  imports: [NzIconModule, NzTagModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (content(); as c) {
      <div class="fe-acv">
        <p class="fe-acv__headline">
          @if (trend(); as t) {
            <span class="fe-acv__trend" [class]="'is-' + c.trend" [title]="t.label"><span nz-icon [nzType]="t.icon"></span></span>
          }
          {{ c.headline }}
        </p>
        @if (c.highlights.length > 0) {
          <div class="fe-acv__label">Điểm chính</div>
          <ul class="fe-acv__list">
            @for (h of c.highlights; track $index) {
              <li>{{ h }}</li>
            }
          </ul>
        }
        @if (c.risks.length > 0) {
          <div class="fe-acv__label">Rủi ro</div>
          <ul class="fe-acv__list fe-acv__list--risk">
            @for (r of c.risks; track $index) {
              <li>{{ r }}</li>
            }
          </ul>
        }
        <div class="fe-acv__label">Gợi ý cải thiện</div>
        @for (i of c.improvements; track $index) {
          <div class="fe-acv__improve">
            <div class="fe-acv__improve-head">
              <strong>{{ i.title }}</strong>
              <nz-tag [nzColor]="priority(i.priority).color">{{ priority(i.priority).label }}</nz-tag>
            </div>
            <div class="fe-acv__reason">{{ i.reason }}</div>
            <div class="fe-acv__action"><span nz-icon nzType="arrow-right"></span> {{ i.action }}</div>
          </div>
        }
        @if (c.followUp) {
          <div class="fe-acv__follow"><span nz-icon nzType="history"></span> <span><b>Theo dõi gợi ý kỳ trước:</b> {{ c.followUp }}</span></div>
        }
      </div>
    } @else {
      <div class="fe-acv__raw">{{ markdown() }}</div>
    }
  `,
  styles: [`
    .fe-acv { display: flex; flex-direction: column; gap: 6px; font-size: 13px; color: var(--fe-ink, #1f1f1f); }
    .fe-acv__headline { margin: 0 0 4px; font-size: 14px; font-weight: 600; display: flex; gap: 6px; align-items: flex-start; }
    .fe-acv__trend { flex: none; display: inline-flex; width: 22px; height: 22px; align-items: center; justify-content: center; border-radius: 50%;
      background: var(--fe-fill, #f5f5f5); color: var(--fe-ink-3, #8c8c8c); }
    .fe-acv__trend.is-up { background: #f6ffed; color: #389e0d; }
    .fe-acv__trend.is-down { background: #fff1f0; color: #cf1322; }
    .fe-acv__label { margin-top: 6px; font-size: 12px; font-weight: 600; color: var(--fe-ink-3, #8c8c8c); text-transform: uppercase; letter-spacing: .02em; }
    .fe-acv__list { margin: 0; padding-left: 18px; display: flex; flex-direction: column; gap: 2px; }
    .fe-acv__list--risk li::marker { color: #cf1322; }
    .fe-acv__improve { padding: 8px 10px; border: 1px solid var(--fe-border, #f0f0f0); border-radius: 6px; background: var(--fe-surface, #fff); }
    .fe-acv__improve-head { display: flex; justify-content: space-between; gap: 8px; align-items: flex-start; }
    .fe-acv__improve-head nz-tag { margin: 0; flex: none; }
    .fe-acv__reason { margin-top: 2px; color: var(--fe-ink-2, #595959); }
    .fe-acv__action { margin-top: 4px; color: var(--fe-primary, #1677ff); }
    .fe-acv__follow { margin-top: 6px; display: flex; gap: 6px; padding: 6px 8px; border-radius: 6px; background: var(--fe-fill, #f5f5f5); color: var(--fe-ink-2, #595959); }
    .fe-acv__raw { white-space: pre-wrap; font-size: 13px; }
  `],
})
export class AiCommentaryViewComponent {
  readonly content = input<AiCommentaryContent | null | undefined>(null);
  readonly markdown = input('');

  protected readonly trend = computed(() => {
    const t = this.content()?.trend;
    return t ? TREND[t] ?? null : null;
  });

  protected priority(p: string): { label: string; color: string } {
    return PRIORITY[p] ?? PRIORITY['medium'];
  }
}
