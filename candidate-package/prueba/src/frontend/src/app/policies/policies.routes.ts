import { Routes } from '@angular/router';

export const policyRoutes: Routes = [
  { path: 'policies', loadComponent: () => import('./policy-list').then((m) => m.PolicyList) },
  { path: 'policies/:policyNumber', loadComponent: () => import('./policy-detail').then((m) => m.PolicyDetailPage) },
];
