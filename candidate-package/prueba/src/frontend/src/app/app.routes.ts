import { Routes } from '@angular/router';
import { Placeholder } from './pages/placeholder';
import { quoteRoutes } from './quotes/quotes.routes';

// Quote pages are real (group 10); policy pages stay placeholders until group 11 (design D10).
export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'quotes/new' },
  ...quoteRoutes,
  { path: 'policies', component: Placeholder, data: { title: 'Policies' } },
  { path: 'policies/:policyNumber', component: Placeholder, data: { title: 'Policy' } },
  { path: '**', component: Placeholder, data: { title: 'Page not found' } },
];
