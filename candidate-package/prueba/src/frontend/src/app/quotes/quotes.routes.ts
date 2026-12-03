import { Routes } from '@angular/router';

export const quoteRoutes: Routes = [
  { path: 'quotes/new', loadComponent: () => import('./quote-form').then((m) => m.QuoteForm) },
  { path: 'quotes', loadComponent: () => import('./quote-list').then((m) => m.QuoteList) },
  { path: 'quotes/:quoteNumber', loadComponent: () => import('./quote-detail').then((m) => m.QuoteDetail) },
];
