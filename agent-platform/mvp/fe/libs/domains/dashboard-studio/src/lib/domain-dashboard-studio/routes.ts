import { Route } from '@angular/router';

export const DASHBOARD_VIEWER_ROUTES: Route[] = [
  {
    path: 'd',
    loadComponent: () => import('./viewer/viewer-layout.component').then((m) => m.ViewerLayoutComponent),
    children: [
      { path: '', loadComponent: () => import('./viewer/viewer-home.page').then((m) => m.ViewerHomePage) },
      { path: ':slug', loadComponent: () => import('./viewer/viewer-dashboard.page').then((m) => m.ViewerDashboardPage) },
    ],
  },
];
