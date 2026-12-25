import { NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, DestroyRef, effect, inject, OnInit, signal, untracked } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink, RouterOutlet } from '@angular/router';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzDrawerModule } from 'ng-zorro-antd/drawer';
import { NzIconModule } from 'ng-zorro-antd/icon';
import { NzInputModule } from 'ng-zorro-antd/input';
import { NzMenuModule } from 'ng-zorro-antd/menu';
import { NzSelectModule } from 'ng-zorro-antd/select';
import { NzSpinModule } from 'ng-zorro-antd/spin';
import { NzToolTipModule } from 'ng-zorro-antd/tooltip';
import { AuthService } from '@fe/core-auth';
import { ThemeService } from '@fe/core-ui';
import { FormDrawerService } from '@fe/shared-dashboard-runtime';
import { MenuNode } from '../models';
import { filterMenu, groupKeys, nodeKey, pathTo } from './viewer-menu';
import { ViewerStateService } from './viewer-state.service';

const MOBILE_QUERY = '(max-width: 768px)';

@Component({
  selector: 'fe-dv-viewer-layout',
  standalone: true,
  imports: [FormsModule, NgTemplateOutlet, RouterLink, RouterOutlet, NzButtonModule, NzDrawerModule, NzIconModule, NzInputModule, NzMenuModule, NzSelectModule, NzSpinModule, NzToolTipModule],
  providers: [ViewerStateService],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './viewer-layout.component.html',
  styleUrl: './viewer-layout.component.scss',
})
export class ViewerLayoutComponent implements OnInit {
  protected readonly state = inject(ViewerStateService);
  protected readonly theme = inject(ThemeService);
  private readonly auth = inject(AuthService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  private readonly forms = inject(FormDrawerService);

  protected readonly search = signal('');
  protected readonly isMobile = signal(typeof matchMedia !== 'undefined' && matchMedia(MOBILE_QUERY).matches);
  protected readonly drawerOpen = signal(false);
  protected readonly userName = computed(() => this.auth.user()?.name ?? '');

  protected readonly visibleMenu = computed(() => filterMenu(this.state.menu(), this.search()));
  protected readonly openKeys = computed(() => (this.search().trim() ? new Set(groupKeys(this.visibleMenu())) : new Set(this.state.openKeys())));
  protected readonly nodeKey = nodeKey;

  constructor() {
    effect(() => {
      const slug = this.state.currentSlug();
      const menu = this.state.menu();
      if (!slug || menu.length === 0) return;
      const path = pathTo(menu, slug);
      if (path) untracked(() => this.state.ensureOpen(path));
    });
  }

  ngOnInit(): void {
    this.state.load(this.route.snapshot.queryParamMap.get('app'));
    if (typeof matchMedia !== 'undefined') {
      const media = matchMedia(MOBILE_QUERY);
      const listener = (e: MediaQueryListEvent) => this.isMobile.set(e.matches);
      media.addEventListener('change', listener);
      this.destroyRef.onDestroy(() => media.removeEventListener('change', listener));
    }
  }

  protected chooseDepartment(code: string): void {
    this.state.selectDepartment(code);
    this.goHome();
  }

  protected chooseApp(code: string): void {
    this.state.selectApp(code);
    this.goHome();
  }

  private goHome(): void {
    this.router.navigate(['/d'], { queryParams: { app: this.state.app()?.code ?? null } });
  }

  protected openLink(node: MenuNode): void {
    const url = node.url?.trim();
    if (!url) return;
    if (url.startsWith('/') && !url.startsWith('//')) this.router.navigateByUrl(url);
    else window.open(url, '_blank', 'noopener,noreferrer');
    this.drawerOpen.set(false);
  }

  protected openForm(node: MenuNode): void {
    if (!node.targetCode) return;
    this.drawerOpen.set(false);
    const user = this.auth.user();
    this.forms.open({ form: node.targetCode, context: { user: { id: user?.id, name: user?.name, departmentCode: this.auth.departmentCode() } } }, node.title).subscribe();
  }

  protected onNavigate(): void {
    this.drawerOpen.set(false);
  }

  protected toggle(node: MenuNode, open: boolean): void {
    if (!this.search().trim()) this.state.setOpen(nodeKey(node), open);
  }
}
