import { Routes } from '@angular/router';

export const routes: Routes = [
  { path: '', redirectTo: 'dashboard', pathMatch: 'full' },
  {
    path: 'dashboard',
    loadComponent: () =>
      import('./features/dashboard/dashboard.component').then(m => m.DashboardComponent),
  },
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
  {
    path: 'stocks/by-id/:id',
    loadComponent: () =>
      import('./features/stock-detail/stock-detail.component').then(m => m.StockDetailComponent),
  },
  {
    path: 'track-record',
    loadComponent: () =>
      import('./features/track-record/track-record.component').then(m => m.TrackRecordComponent),
  },
  {
    path: 'admin/ml',
    loadComponent: () =>
      import('./features/ml-admin/ml-admin.component').then(m => m.MlAdminComponent),
  },
  {
    path: 'portfolio/actions',
    loadComponent: () =>
      import('./features/portfolio-actions/portfolio-actions.component').then(m => m.PortfolioActionsComponent),
  },
  {
    path: 'guide',
    loadComponent: () =>
      import('./features/guide/guide.component').then(m => m.GuideComponent),
  },
  { path: '**', redirectTo: 'dashboard' },
];
