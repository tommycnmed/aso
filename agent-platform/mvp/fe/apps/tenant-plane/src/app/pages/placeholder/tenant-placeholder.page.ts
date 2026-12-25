import { Component, input } from '@angular/core';
import { NzEmptyModule } from 'ng-zorro-antd/empty';

@Component({
  selector: 'tapp-tenant-placeholder-page',
  standalone: true,
  imports: [NzEmptyModule],
  template: `
    <main class="tenant-placeholder">
      <h1>{{ pageTitle() }}</h1>
      <nz-empty nzNotFoundContent="Chức năng đang được hoàn thiện." />
    </main>
  `,
  styles: [
    `
      .tenant-placeholder {
        padding: 24px;
      }

      h1 {
        margin: 0 0 24px;
        color: var(--fe-ink);
        font-size: 22px;
        font-weight: 600;
      }
    `,
  ],
})
export class TenantPlaceholderPage {
  readonly pageTitle = input.required<string>();
}