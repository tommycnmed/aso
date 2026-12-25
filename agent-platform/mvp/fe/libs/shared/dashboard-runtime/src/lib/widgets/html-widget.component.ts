import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { DomSanitizer, SafeHtml } from '@angular/platform-browser';
import { buildTemplateContext, renderTemplate } from '../adapters/template';
import { TabularResult, WidgetConfig, WidgetRenderer } from '../models';

@Component({
  selector: 'fe-dd-html-widget',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<div class="fe-dd-html" [class.fe-dd-html--text]="config().type === 'text'" [innerHTML]="html()"></div>`,
  styles: [`
    :host { display: block; height: 100%; overflow: auto; }
    .fe-dd-html { color: var(--fe-ink, #1f1f1f); line-height: 1.6; }
    .fe-dd-html--text { font-size: 15px; }
    .fe-dd-html :is(img) { max-width: 100%; }
  `],
})
export class HtmlWidgetComponent implements WidgetRenderer {
  private readonly sanitizer = inject(DomSanitizer);

  readonly config = input.required<WidgetConfig>();
  readonly data = input<TabularResult | null>(null);

  protected readonly html = computed<SafeHtml>(() => {
    const template = this.config().visual?.template ?? '';
    const clean = renderTemplate(template, buildTemplateContext(this.data()));
    return this.sanitizer.bypassSecurityTrustHtml(clean);
  });
}
