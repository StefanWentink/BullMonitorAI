import { Routes } from '@angular/router';

export const routes: Routes = [
  { path: '', redirectTo: 'stocks', pathMatch: 'full' },
  {
    path: 'stocks',
    loadComponent: () =>
      import('./features/stock-list/stock-list.component').then(m => m.StockListComponent),
  },
  {
    path: 'stocks/:symbol',
    loadComponent: () =>
      import('./features/stock-detail/stock-detail.component').then(m => m.StockDetailComponent),
  },
  { path: '**', redirectTo: 'stocks' },
];
