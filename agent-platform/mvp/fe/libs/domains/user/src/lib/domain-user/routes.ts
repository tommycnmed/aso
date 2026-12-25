import { Route } from '@angular/router';

export const ORG_ROUTES: Route[] = [
  {
    path: 'organization',
    loadComponent: () => import('./pages/org.page').then((m) => m.OrgPage),
  },
];