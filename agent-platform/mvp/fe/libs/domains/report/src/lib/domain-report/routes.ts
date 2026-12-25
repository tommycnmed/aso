import { Route } from '@angular/router';

export const REPORT_ROUTES: Route[] = [
  {
    path: 'reports',
    loadComponent: () => import('./pages/reports.page').then((m) => m.ReportsPage),
  },
];