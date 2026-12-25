import { Route } from '@angular/router';
import { authGuard, roleGuard } from '@fe/core-auth';
import { Role } from '@fe/core-models';
import { AppShellComponent } from '@fe/core-ui';
import { ORG_ROUTES } from '@fe/domain-user';
import { DATA_HUB_ROUTES } from '@fe/domain-data-hub';
import { MY_SKILLS_ROUTES, SKILL_HUB_ROUTES } from '@fe/domain-skill-hub';
import { DASHBOARD_VIEWER_ROUTES } from '@fe/domain-dashboard-studio';
import { AGENT_ROUTES } from '@fe/domain-agent';
import { REPORT_ROUTES } from '@fe/domain-report';
import { TENANT_AUDIT_ROUTES } from '@fe/domain-audit';

const ADMIN_ROLES: Role[] = ['tenant_admin', 'sub_tenant_admin'];

const MANAGE_ROLES: Role[] = ['tenant_admin', 'sub_tenant_admin', 'department_manager'];

const AI_CONNECTION_ROLES: Role[] = ['tenant_admin'];

const SHELL_ROLES: Role[] = ['tenant_admin', 'sub_tenant_admin', 'department_manager', 'member'];

const DASHBOARD_ROLES: Role[] = ['tenant_admin', 'sub_tenant_admin', 'department_manager', 'member'];

function guarded(routes: Route[], roles: Role[], fallback?: string): Route[] {
  return routes.map((route) => (route.redirectTo !== undefined ? route : {
    ...route,
    canActivate: [...(route.canActivate ?? []), roleGuard(roles, fallback)],
  }));
}

export const appRoutes: Route[] = [
  {
    path: 'login',
    loadComponent: () => import('./pages/login/login.page').then((m) => m.LoginPage),
  },
  {
    path: 'forbidden',
    loadComponent: () =>
      import('./pages/forbidden/forbidden.page').then((m) => m.ForbiddenPage),
  },
  { path: 'dashboard', redirectTo: 'd', pathMatch: 'full' },
  ...DASHBOARD_VIEWER_ROUTES.map((route) => ({ ...route, canActivate: [authGuard, roleGuard(DASHBOARD_ROLES)] })),
  {
    path: '',
    component: AppShellComponent,
    canActivate: [authGuard, roleGuard(SHELL_ROLES, '/d')],
    children: [
      ...guarded(ORG_ROUTES, MANAGE_ROLES, '/reports'),
      ...guarded(DATA_HUB_ROUTES, ADMIN_ROLES),
      ...guarded(SKILL_HUB_ROUTES, ['tenant_admin']),
      ...guarded(MY_SKILLS_ROUTES, SHELL_ROLES),
      {
        path: 'daily-work',
        data: { pageTitle: 'Công việc hằng ngày' },
        loadComponent: () =>
          import('./pages/placeholder/tenant-placeholder.page').then((m) => m.TenantPlaceholderPage),
      },
      {
        path: 'formulas',
        canActivate: [roleGuard(['tenant_admin'])],
        data: { pageTitle: 'Quản lý công thức' },
        loadComponent: () =>
          import('./pages/placeholder/tenant-placeholder.page').then((m) => m.TenantPlaceholderPage),
      },
      { path: 'agents/connections', redirectTo: 'agents', pathMatch: 'full' },
      ...guarded(AGENT_ROUTES, AI_CONNECTION_ROLES),
      ...guarded(REPORT_ROUTES, SHELL_ROLES),
      ...guarded(TENANT_AUDIT_ROUTES, ADMIN_ROLES),
      { path: '', redirectTo: 'organization', pathMatch: 'full' },
    ],
  },
  { path: '**', redirectTo: '' },
];
