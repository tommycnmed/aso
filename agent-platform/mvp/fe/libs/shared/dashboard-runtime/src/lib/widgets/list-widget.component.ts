import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { NzTagModule } from 'ng-zorro-antd/tag';
import { displayText, formatValue } from '../format';
import { TabularResult, WidgetConfig, WidgetRenderer } from '../models';

interface ListItem {
  title: string;
  subtitle: string | null;
  image: string | null;
  badge: string | null;
  extra: { label: string; value: string }[];
}

@Component({
  selector: 'fe-dd-list-widget',
  standalone: true,
  imports: [NzTagModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <ul class="fe-dd-list">
      @for (item of items(); track $index) {
        <li class="fe-dd-list__item">
          @if (item.image) {
            <img class="fe-dd-list__img" [src]="item.image" alt="" loading="lazy" />
          }
          <div class="fe-dd-list__body">
            <div class="fe-dd-list__title">
              <span>{{ item.title }}</span>
              @if (item.badge) {
                <nz-tag>{{ item.badge }}</nz-tag>
              }
            </div>
            @if (item.subtitle) {
              <div class="fe-dd-list__sub">{{ item.subtitle }}</div>
            }
            @if (item.extra.length > 0) {
              <div class="fe-dd-list__extra">
                @for (e of item.extra; track e.label) {
                  <span><b>{{ e.label }}:</b> {{ e.value }}</span>
                }
              </div>
            }
          </div>
        </li>
      }
    </ul>
  `,
  styles: [`
    :host { display: block; height: 100%; overflow: auto; }
    .fe-dd-list { list-style: none; margin: 0; padding: 0; }
    .fe-dd-list__item { display: flex; gap: 12px; padding: 10px 0; border-bottom: 1px solid var(--fe-border, #f0f0f0); }
    .fe-dd-list__item:last-child { border-bottom: none; }
    .fe-dd-list__img { width: 44px; height: 44px; border-radius: 6px; object-fit: cover; flex: none; }
    .fe-dd-list__body { min-width: 0; flex: 1; }
    .fe-dd-list__title { display: flex; gap: 8px; align-items: center; font-weight: 500; color: var(--fe-ink, #1f1f1f); }
    .fe-dd-list__sub { color: var(--fe-ink-2, #595959); font-size: 13px; }
    .fe-dd-list__extra { display: flex; flex-wrap: wrap; gap: 4px 12px; color: var(--fe-ink-3, #8c8c8c); font-size: 12px; margin-top: 2px; }
  `],
})
export class ListWidgetComponent implements WidgetRenderer {
  readonly config = input.required<WidgetConfig>();
  readonly data = input<TabularResult | null>(null);

  protected readonly items = computed<ListItem[]>(() => {
    const data = this.data();
    if (!data || data.columns.length === 0) return [];
    const visual = this.config().visual ?? {};
    const idx = (key: unknown) => (typeof key === 'string' && key ? data.columns.findIndex((c) => c.key === key) : -1);
    const sub = idx(visual.subtitleField);
    const img = idx(visual.imageField);
    const badge = idx(visual.badgeField);
    const special = new Set([0, sub, img, badge]);

    return data.rows.map((row) => {
      const image = img >= 0 ? imageUrl(row[img]) : null;
      return {
        title: formatValue(row[0], data.columns[0].format, data.columns[0].type) || '(không tên)',
        subtitle: sub >= 0 ? formatValue(row[sub], data.columns[sub].format, data.columns[sub].type) : null,
        image,
        badge: badge >= 0 ? formatValue(row[badge], data.columns[badge].format, data.columns[badge].type) || null : null,
        extra: data.columns
          .map((c, i) => ({ c, i }))
          .filter(({ i }) => !special.has(i))
          .map(({ c, i }) => ({ label: c.label, value: formatValue(row[i], c.format, c.type) }))
          .filter((e) => e.value !== ''),
      };
    });
  });
}

function imageUrl(value: unknown): string | null {
  const first = Array.isArray(value) ? value[0] : value;
  const url = typeof first === 'object' && first !== null ? (first as Record<string, unknown>)['url'] ?? (first as Record<string, unknown>)['tmp_url'] : first;
  const text = displayText(url);
  return /^https:\/\//i.test(text) ? text : null;
}
