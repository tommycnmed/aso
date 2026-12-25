import { ChangeDetectionStrategy, Component, computed, inject, input, output } from '@angular/core';
import { DomSanitizer, SafeHtml, SafeResourceUrl } from '@angular/platform-browser';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzIconModule } from 'ng-zorro-antd/icon';
import { sanitizeHtml } from '../adapters/template';
import { DashboardAction } from './actions';
import { DashboardItem } from './dashboard-models';
import { isAllowedIframe } from './elements';

interface BannerButton {
  label: string;
  style?: 'primary' | 'default';
  action?: DashboardAction;
}

@Component({
  selector: 'fe-dd-element',
  standalone: true,
  imports: [NzButtonModule, NzIconModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @switch (item().elementType) {
      @case ('label') {
        <div class="fe-el-label" [class]="'fe-el-label--' + (cfg()['level'] ?? 'h2')" [style.color]="cfg()['color'] || null" [style.justify-content]="flexAlign()" [style.text-align]="cfg()['align'] ?? 'left'">
          {{ cfg()['text'] }}
        </div>
      }
      @case ('rich_text') {
        <div class="fe-el-rich" [innerHTML]="html()"></div>
      }
      @case ('html') {
        <div class="fe-el-html" [innerHTML]="html()"></div>
      }
      @case ('banner') {
        <div class="fe-el-banner" [style.background-image]="bannerImage()" [style.text-align]="cfg()['align'] ?? 'left'">
          <div class="fe-el-banner__overlay" [style.background]="cfg()['overlayColor'] ?? '#0b2a5b'" [style.opacity]="cfg()['overlayOpacity'] ?? 0.45"></div>
          <div class="fe-el-banner__body">
            @if (cfg()['title']) {
              <h2 class="fe-el-banner__title">{{ cfg()['title'] }}</h2>
            }
            @if (cfg()['description']) {
              <p class="fe-el-banner__desc">{{ cfg()['description'] }}</p>
            }
            @if (bannerButtons().length > 0) {
              <div class="fe-el-banner__actions">
                @for (b of bannerButtons(); track $index) {
                  <button nz-button [nzType]="b.style === 'default' ? 'default' : 'primary'" (click)="act(b.action)">{{ b.label }}</button>
                }
              </div>
            }
          </div>
        </div>
      }
      @case ('image') {
        @if (imageUrl(); as src) {
          <img class="fe-el-image" [src]="src" [alt]="cfg()['alt'] ?? ''" [style.object-fit]="cfg()['fit'] ?? 'cover'"
            [class.is-clickable]="!!cfg()['action']" (click)="act(cfgAction())" />
        } @else {
          <div class="fe-el-placeholder"><span nz-icon nzType="file-image"></span> Chưa chọn ảnh</div>
        }
      }
      @case ('button') {
        <div class="fe-el-button" [style.justify-content]="cfg()['block'] ? 'stretch' : 'flex-start'">
          <button nz-button [nzType]="buttonType()" [nzBlock]="!!cfg()['block']" (click)="act(cfgAction())">
            @if (cfg()['icon']) {
              <span nz-icon [nzType]="$any(cfg()['icon'])"></span>
            }
            {{ cfg()['label'] ?? 'Nút bấm' }}
          </button>
        </div>
      }
      @case ('link') {
        <a class="fe-el-link" href="javascript:void(0)" (click)="act(cfgAction())">{{ cfg()['text'] ?? 'Liên kết' }} <span nz-icon nzType="right"></span></a>
      }
      @case ('iframe') {
        @if (iframeUrl(); as src) {
          <iframe class="fe-el-iframe" [src]="src" [title]="cfg()['title'] ?? 'Nội dung nhúng'" loading="lazy"
            sandbox="allow-scripts allow-same-origin allow-popups allow-forms" referrerpolicy="no-referrer"></iframe>
        } @else {
          <div class="fe-el-placeholder"><span nz-icon nzType="global"></span> {{ cfg()['url'] ? 'Domain chưa được phép nhúng' : 'Nhập địa chỉ https' }}</div>
        }
      }
      @case ('icon') {
        <div class="fe-el-icon" [style.justify-content]="flexAlign()">
          <span nz-icon [nzType]="$any(cfg()['icon'] ?? 'star')" [style.font-size.px]="cfg()['size'] ?? 32" [style.color]="cfg()['color'] || null"></span>
        </div>
      }
      @case ('divider') {
        <div class="fe-el-divider" [class.is-dashed]="!!cfg()['dashed']">
          @if (cfg()['text']) {
            <span>{{ cfg()['text'] }}</span>
          }
        </div>
      }
      @case ('spacer') {
        <div class="fe-el-spacer"></div>
      }
      @case ('section') {}
      @case ('tabs') {}
      @default {
        <div class="fe-el-placeholder">Phần tử "{{ item().elementType }}" chưa hỗ trợ.</div>
      }
    }
    @if (isContainer()) {
      <div class="fe-el-container" [class.fe-el-section]="item().elementType === 'section'" [class.fe-el-tabs]="item().elementType === 'tabs'"
        [style.background]="cfg()['background'] || null">
        @if (item().elementType === 'section' && cfg()['title']) {
          <div class="fe-el-section__title">{{ cfg()['title'] }}</div>
        }
        @if (item().elementType === 'tabs') {
          <div class="fe-el-tabs__bar">
            @for (t of tabs(); track t.key) {
              <span class="fe-el-tabs__tab" [class.is-active]="t.key === (activeTab() ?? tabs()[0]?.key)" (click)="tabChange.emit(t.key)">{{ t.title }}</span>
            }
          </div>
        }
        <ng-content />
      </div>
    }
  `,
  styles: [`
    :host { display: block; height: 100%; }
    .fe-el-label { display: flex; align-items: center; height: 100%; margin: 0; color: var(--fe-ink, #1f1f1f); font-weight: 600; }
    .fe-el-label--h1 { font-size: 28px; }
    .fe-el-label--h2 { font-size: 22px; }
    .fe-el-label--h3 { font-size: 18px; }
    .fe-el-label--h4 { font-size: 15px; }
    .fe-el-label--body { font-size: 14px; font-weight: 400; }
    .fe-el-rich, .fe-el-html { height: 100%; overflow: auto; color: var(--fe-ink, #1f1f1f); line-height: 1.6; }
    .fe-el-banner { position: relative; height: 100%; border-radius: 8px; overflow: hidden; background: #0b2a5b center / cover no-repeat; color: #fff; display: flex; align-items: center; }
    .fe-el-banner__overlay { position: absolute; inset: 0; }
    .fe-el-banner__body { position: relative; padding: 16px 24px; width: 100%; }
    .fe-el-banner__title { margin: 0 0 4px; font-size: 24px; font-weight: 700; color: inherit; }
    .fe-el-banner__desc { margin: 0; opacity: 0.9; white-space: pre-line; }
    .fe-el-banner__actions { display: flex; gap: 8px; margin-top: 12px; justify-content: inherit; }
    .fe-el-image { width: 100%; height: 100%; border-radius: 8px; display: block; }
    .fe-el-image.is-clickable { cursor: pointer; }
    .fe-el-button { display: flex; align-items: center; height: 100%; }
    .fe-el-link { display: inline-flex; align-items: center; gap: 4px; height: 100%; }
    .fe-el-iframe { width: 100%; height: 100%; border: 0; border-radius: 8px; }
    .fe-el-icon { display: flex; align-items: center; height: 100%; }
    .fe-el-divider { display: flex; align-items: center; gap: 12px; height: 100%; color: var(--fe-ink-muted, #8c8c8c); font-size: 12px; }
    .fe-el-divider::before, .fe-el-divider::after { content: ''; flex: 1; border-top: 1px solid var(--fe-border, #e8e8e8); }
    .fe-el-divider.is-dashed::before, .fe-el-divider.is-dashed::after { border-top-style: dashed; }
    .fe-el-spacer { height: 100%; }
    .fe-el-container { display: flex; flex-direction: column; height: 100%; box-sizing: border-box; }
    .fe-el-section { border: 1px solid var(--fe-border, #f0f0f0); border-radius: 8px; padding: 12px; }
    .fe-el-section__title { font-weight: 600; margin-bottom: 8px; color: var(--fe-ink, #1f1f1f); }
    .fe-el-tabs__bar { display: flex; gap: 16px; border-bottom: 1px solid var(--fe-border, #f0f0f0); margin-bottom: 8px; overflow-x: auto; }
    .fe-el-tabs__tab { padding: 6px 2px; cursor: pointer; white-space: nowrap; color: var(--fe-ink-muted, #8c8c8c); }
    .fe-el-tabs__tab.is-active { color: var(--fe-primary, #1677ff); border-bottom: 2px solid var(--fe-primary, #1677ff); }
    .fe-el-placeholder { display: flex; align-items: center; justify-content: center; gap: 6px; height: 100%; min-height: 40px;
      border: 1px dashed var(--fe-border, #d9d9d9); border-radius: 8px; color: var(--fe-ink-muted, #8c8c8c); font-size: 12px; }
  `],
})
export class ElementHostComponent {
  private readonly sanitizer = inject(DomSanitizer);

  readonly item = input.required<DashboardItem>();
  readonly activeTab = input<string | null>(null);
  readonly iframeDomains = input<string[]>([]);
  readonly action = output<DashboardAction>();
  readonly tabChange = output<string>();

  protected readonly cfg = computed<Record<string, unknown>>(() => this.item().config ?? {});
  protected readonly cfgAction = computed(() => (this.cfg()['action'] as DashboardAction | undefined) ?? null);

  protected readonly html = computed<SafeHtml>(() =>
    this.sanitizer.bypassSecurityTrustHtml(sanitizeHtml(String(this.cfg()['html'] ?? ''))),
  );

  protected readonly imageUrl = computed(() => safeImage(this.cfg()['url']));
  protected readonly bannerImage = computed(() => {
    const url = safeImage(this.cfg()['imageUrl']);
    return url ? `url("${url.replace(/"/g, '%22')}")` : null;
  });
  protected readonly bannerButtons = computed(() => ((this.cfg()['buttons'] as BannerButton[] | undefined) ?? []).slice(0, 2));
  protected readonly buttonType = computed(() => {
    const style = this.cfg()['style'];
    return style === 'default' ? 'default' : style === 'dashed' ? 'dashed' : style === 'link' ? 'link' : 'primary';
  });
  protected readonly flexAlign = computed(() => ({ left: 'flex-start', center: 'center', right: 'flex-end' })[String(this.cfg()['align'] ?? 'left')] ?? 'flex-start');
  protected readonly isContainer = computed(() => this.item().elementType === 'section' || this.item().elementType === 'tabs');
  protected readonly tabs = computed(() => ((this.cfg()['tabs'] as { key: string; title: string }[] | undefined) ?? []));

  protected readonly iframeUrl = computed<SafeResourceUrl | null>(() => {
    const url = String(this.cfg()['url'] ?? '');
    return isAllowedIframe(url, this.iframeDomains()) ? this.sanitizer.bypassSecurityTrustResourceUrl(url) : null;
  });

  protected act(action: DashboardAction | null | undefined): void {
    if (action?.type) this.action.emit(action);
  }
}

function safeImage(value: unknown): string | null {
  const url = typeof value === 'string' ? value.trim() : '';
  return /^https:\/\//i.test(url) || (url.startsWith('/') && !url.startsWith('//')) ? url : null;
}
