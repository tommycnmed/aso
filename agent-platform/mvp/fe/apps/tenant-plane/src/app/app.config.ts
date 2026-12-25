import {
  ApplicationConfig,
  provideBrowserGlobalErrorListeners,
  provideZoneChangeDetection,
  APP_INITIALIZER,
} from '@angular/core';
import { provideRouter, withComponentInputBinding } from '@angular/router';
import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { provideAnimations } from '@angular/platform-browser/animations';
import { provideOAuthClient } from 'angular-oauth2-oidc';
import { appBaseUrl } from '@fe/core-models';
import { registerLocaleData } from '@angular/common';
import vi from '@angular/common/locales/vi';
import { NZ_I18N, vi_VN } from 'ng-zorro-antd/i18n';
import { provideNzIcons } from 'ng-zorro-antd/icon';
import * as AllIcons from '@ant-design/icons-angular/icons';
import { IconDefinition } from '@ant-design/icons-angular';
import {
  authInterceptor,
  errorInterceptor,
  mockApiInterceptor,
  tenantContextInterceptor,
} from '@fe/core-http';
import { provideAppI18n } from '@fe/core-i18n';
import { Role } from '@fe/core-models';
import { TenantContextService } from '@fe/core-tenant';
import { SHELL_LOGO, SHELL_NAV, SHELL_TITLE, ShellNavItem } from '@fe/core-ui';
import { APP_ENVIRONMENT } from '@fe/core-config';
import { AuthService, provideScopedOAuthStorage } from '@fe/core-auth';
import { DASHBOARD_AI } from '@fe/shared-dashboard-runtime';
import { AiDashboardChatComponent, AiWidgetTriggerComponent } from '@fe/domain-ai';
import { appRoutes } from './app.routes';

const icons = Object.values(AllIcons) as IconDefinition[];

registerLocaleData(vi);
const origin = window.location.origin;

const ADMIN_ROLES: Role[] = ['tenant_admin', 'sub_tenant_admin'];

const MANAGE_ROLES: Role[] = ['tenant_admin', 'sub_tenant_admin', 'department_manager'];
const AI_CONNECTION_ROLES: Role[] = ['tenant_admin'];

const DYNAMIC_DASHBOARD_ROUTE = '/d';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideZoneChangeDetection({ eventCoalescing: true }),
    provideRouter(appRoutes, withComponentInputBinding()),
    provideHttpClient(
      withInterceptors([
        mockApiInterceptor,
        authInterceptor,
        tenantContextInterceptor,
        errorInterceptor,
      ]),
    ),
    provideAnimations(),
    provideNzIcons(icons),
    provideOAuthClient(),
    provideScopedOAuthStorage(),
    { provide: NZ_I18N, useValue: vi_VN },
    provideAppI18n(),
    {
      provide: APP_INITIALIZER,
      useFactory: (auth: AuthService, tenantContext: TenantContextService) => async () => {
        await auth.init();
        const profile = auth.localProfile();
        if (profile?.tenantCode) {
          tenantContext.switchTenantCode(profile.tenantCode);
        }
        if (profile?.subTenantId && !auth.hasRole('tenant_admin') && !auth.hasRole('sub_tenant_admin')) {
          tenantContext.switchSubTenant(profile.subTenantId);
        }
      },
      deps: [AuthService, TenantContextService],
      multi: true,
    },
    {
      provide: SHELL_NAV,
      useValue: [
        { label: 'Dashboard', icon: 'dashboard', routerLink: DYNAMIC_DASHBOARD_ROUTE },
        { label: 'Tổ chức', icon: 'team', routerLink: '/organization', roles: MANAGE_ROLES },
        { label: 'Kho dữ liệu', icon: 'database', routerLink: '/data-hub', roles: ADMIN_ROLES },
        { label: 'Kết nối AI', icon: 'api', routerLink: '/agents', roles: AI_CONNECTION_ROLES },
        { label: 'Skill AI', icon: 'thunderbolt', routerLink: '/skills', roles: ['tenant_admin'] },
        { label: 'Skill của tôi', icon: 'bulb', routerLink: '/my-skills' },
        { label: 'Báo cáo', icon: 'file-text', routerLink: '/reports' },
        { label: 'Audit', icon: 'audit', routerLink: '/audit', roles: ADMIN_ROLES },
      ] satisfies ShellNavItem[],
    },
    { provide: DASHBOARD_AI, useValue: { widgetTrigger: AiWidgetTriggerComponent, dashboardChat: AiDashboardChatComponent } },
    { provide: SHELL_TITLE, useValue: 'CN MED' },
    { provide: SHELL_LOGO, useValue: 'C' },
    {
      provide: APP_ENVIRONMENT,
      useValue: {
        production: false,
        appName: 'CN MED',
        apiBaseUrl: '/api',
        defaultLanguage: 'vi',
        useMock: false,
        oidc: {
          issuer: `${origin}/sso/realms/platform`,
          clientId: 'tenant-plane',
          redirectUri: appBaseUrl(),
        },
      },
    },
  ],
};
