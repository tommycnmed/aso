import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { NzButtonModule } from 'ng-zorro-antd/button';
import { NzIconModule } from 'ng-zorro-antd/icon';
import { NzInputModule } from 'ng-zorro-antd/input';
import { NzMessageService } from 'ng-zorro-antd/message';
import { AuthService, AUTH_MOCK_USERS_REF } from '@fe/core-auth';
import { TenantContextService } from '@fe/core-tenant';

@Component({
  selector: 'tapp-login-page',
  standalone: true,
  imports: [FormsModule, NzButtonModule, NzIconModule, NzInputModule],
  templateUrl: './login.page.html',
  styleUrl: './login.page.scss',
})
export class LoginPage {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly message = inject(NzMessageService);
  private readonly tenantContext = inject(TenantContextService);

  protected email = 'admin@cnmed.example';
  protected password = 'demo123';
  protected loading = signal(false);

  protected readonly demoAccounts = AUTH_MOCK_USERS_REF.filter((u) => u.plane === 'tenant');

  protected readonly isOidc = this.auth.isOidc;

  constructor() {
    if (this.isOidc) {
      this.loading.set(true);
      this.auth.login(this.email, this.password, 'tenant').subscribe();
    }
  }

  login(): void {
    if (!this.email || !this.password) {
      this.message.warning('Nhập email và mật khẩu');
      return;
    }
    this.loading.set(true);
    this.auth.login(this.email, this.password, 'tenant').subscribe({
      next: (user) => {
        this.loading.set(false);
        if (user.tenantId) this.tenantContext.switchTenant(user.tenantId);
        if (user.subTenantId) this.tenantContext.switchSubTenant(user.subTenantId);
        const redirect = this.route.snapshot.queryParamMap.get('redirect');
        this.router.navigate([redirect ?? '/']);
      },
      error: () => {
        this.loading.set(false);
        this.message.error('Đăng nhập thất bại');
      },
    });
  }

  fill(email: string): void {
    this.email = email;
    this.password = 'demo123';
  }
}