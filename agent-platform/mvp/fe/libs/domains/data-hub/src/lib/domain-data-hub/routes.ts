import { Route } from '@angular/router';

export const DATA_HUB_ROUTES: Route[] = [
  {
    path: 'data-hub',
    loadComponent: () => import('./pages/data-hub.page').then((m) => m.DataHubPage),
  },
];
