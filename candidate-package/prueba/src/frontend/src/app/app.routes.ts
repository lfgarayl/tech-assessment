import { Routes } from '@angular/router';
import { Placeholder } from './pages/placeholder';
import { policyRoutes } from './policies/policies.routes';
import { quoteRoutes } from './quotes/quotes.routes';

export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'quotes/new' },
  ...quoteRoutes,
  ...policyRoutes,
  { path: '**', component: Placeholder, data: { title: 'Page not found' } },
];
