import { Route } from '@angular/router';

export const AGENT_ROUTES: Route[] = [
  {
    path: 'agents',
    loadComponent: () => import('./pages/ai-connections.page').then((m) => m.AiConnectionsPage),
  },
];