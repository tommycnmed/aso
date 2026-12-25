import { Route } from '@angular/router';

export const TENANT_AUDIT_ROUTES: Route[] = [
  {
    path: 'audit',
    loadComponent: () => import('./pages/audit.page').then((m) => m.AuditPage),
  },
];