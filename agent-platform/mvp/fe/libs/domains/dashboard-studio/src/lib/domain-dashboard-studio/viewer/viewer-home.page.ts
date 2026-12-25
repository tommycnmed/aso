import { ChangeDetectionStrategy, Component, effect, inject, untracked } from '@angular/core';
import { Router } from '@angular/router';
import { NzEmptyModule } from 'ng-zorro-antd/empty';
import { NzSpinModule } from 'ng-zorro-antd/spin';
import { firstDashboard } from './viewer-menu';
import { ViewerStateService } from './viewer-state.service';

@Component({
  selector: 'fe-dv-viewer-home',
  standalone: true,
  imports: [NzEmptyModule, NzSpinModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="fe-vh">
      @if (!state.menuLoaded()) {
        <nz-spin nzSimple />
      } @else {
        <nz-empty [nzNotFoundContent]="state.app() ? 'Ứng dụng chưa có dashboard nào đã xuất bản.' : 'Bạn chưa được cấp ứng dụng dashboard nào.'" />
      }
    </div>
  `,
  styles: [`.fe-vh { display: flex; align-items: center; justify-content: center; min-height: 60vh; padding: 24px; }`],
})
export class ViewerHomePage {
  protected readonly state = inject(ViewerStateService);
  private readonly router = inject(Router);

  constructor() {
    this.state.currentSlug.set(null);
    effect(() => {
      if (!this.state.menuLoaded()) return;
      const page = firstDashboard(this.state.menu());
      const app = this.state.app()?.code ?? null;
      if (page?.targetCode) untracked(() => this.router.navigate(['/d', page.targetCode], { queryParams: { app }, replaceUrl: true }));
    });
  }
}
