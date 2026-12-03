import { Routes } from '@angular/router';
import { Placeholder } from './pages/placeholder';

// Placeholders until groups 10-11 replace them with lazy-loaded feature routes (design D10).
export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'quotes/new' },
  { path: 'quotes/new', component: Placeholder, data: { title: 'New quote' } },
  { path: 'quotes', component: Placeholder, data: { title: 'Quotes' } },
  { path: 'quotes/:quoteNumber', component: Placeholder, data: { title: 'Quote' } },
  { path: 'policies', component: Placeholder, data: { title: 'Policies' } },
  { path: 'policies/:policyNumber', component: Placeholder, data: { title: 'Policy' } },
  { path: '**', component: Placeholder, data: { title: 'Page not found' } },
];
