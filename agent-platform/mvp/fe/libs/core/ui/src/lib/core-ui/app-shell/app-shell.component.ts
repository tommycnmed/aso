import { Component, computed, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { Router, RouterModule } from '@angular/router';
import { NzAvatarModule } from 'ng-zorro-antd/avatar';
import { NzDropDownModule } from 'ng-zorro-antd/dropdown';
import { NzIconModule } from 'ng-zorro-antd/icon';
import { NzLayoutModule } from 'ng-zorro-antd/layout';
import { NzMenuModule } from 'ng-zorro-antd/menu';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { AuthService } from '@fe/core-auth';
import { SHELL_LOGO, SHELL_NAV, SHELL_TITLE } from '../shell-nav';
import { ThemeService } from '../../theme/theme.service';

@Component({
  selector: 'fe-app-shell',
  standalone: true,
  imports: [
    CommonModule,
    RouterModule,
    NzLayoutModule,
    NzMenuModule,
    NzAvatarModule,
    NzDropDownModule,
    NzIconModule,
    TranslateModule,
  ],
  templateUrl: './app-shell.component.html',
  styleUrl: './app-shell.component.scss',
})
export class AppShellComponent {
  protected readonly auth = inject(AuthService);
  protected readonly theme = inject(ThemeService);
  private readonly allNavItems = inject(SHELL_NAV, { optional: true }) ?? [];

  protected readonly navItems = computed(() =>
    this.allNavItems.filter((item) => !item.roles || item.roles.some((r) => this.auth.hasRole(r))),
  );

  protected readonly title = inject(SHELL_TITLE, { optional: true }) ?? 'CN MED';

  protected readonly logo = inject(SHELL_LOGO, { optional: true }) ?? 'A';

  private readonly router = inject(Router);
  private readonly translate = inject(TranslateService);
  protected readonly currentLang = signal(this.translate.currentLang || 'vi');

  setLang(lang: 'vi' | 'en'): void {
    this.translate.use(lang);
    this.currentLang.set(lang);
  }

  logout(): void {
    this.auth.logout().subscribe(() => {
      this.router.navigate(['/login']);
    });
  }
}
