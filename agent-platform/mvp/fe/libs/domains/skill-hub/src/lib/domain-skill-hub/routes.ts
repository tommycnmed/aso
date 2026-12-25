import { Route } from '@angular/router';

export const SKILL_HUB_ROUTES: Route[] = [
  {
    path: 'skills',
    data: { pageTitle: 'Skill AI' },
    loadComponent: () => import('./pages/skills.page').then((m) => m.SkillsPage),
  },
  {
    path: 'skills/:id',
    data: { pageTitle: 'Chi tiết skill' },
    loadComponent: () => import('./pages/skill-detail.page').then((m) => m.SkillDetailPage),
  },
];

export const MY_SKILLS_ROUTES: Route[] = [
  {
    path: 'my-skills',
    data: { pageTitle: 'Skill của tôi' },
    loadComponent: () => import('./pages/my-skills.page').then((m) => m.MySkillsPage),
  },
];
