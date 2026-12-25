import { Routes } from '@angular/router';
import { authGuard, guestGuard } from './core/auth/auth-guards';

// Every page is loaded on demand, so the first download stays small. Titles are message keys,
// translated by AppTitleStrategy.
export const routes: Routes = [
  {
    path: 'login',
    canActivate: [guestGuard],
    title: 'page.login',
    loadComponent: () => import('./features/auth/login-page').then((m) => m.LoginPage),
  },
  {
    path: 'register',
    canActivate: [guestGuard],
    title: 'page.register',
    loadComponent: () => import('./features/auth/register-page').then((m) => m.RegisterPage),
  },
  {
    path: '',
    canActivate: [authGuard],
    canActivateChild: [authGuard],
    loadComponent: () => import('./layout/shell').then((m) => m.Shell),
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'dashboard' },
      {
        path: 'dashboard',
        title: 'nav.dashboard',
        loadComponent: () => import('./features/dashboard/dashboard-page').then((m) => m.DashboardPage),
      },
      {
        path: 'accounts',
        title: 'nav.accounts',
        loadComponent: () => import('./features/accounts/accounts-page').then((m) => m.AccountsPage),
      },
      {
        path: 'accounts/new',
        title: 'page.openAccount',
        loadComponent: () =>
          import('./features/accounts/open-account-page').then((m) => m.OpenAccountPage),
      },
      {
        path: 'accounts/:id',
        title: 'page.account',
        loadComponent: () =>
          import('./features/accounts/account-details-page').then((m) => m.AccountDetailsPage),
      },
      {
        path: 'transfer',
        title: 'nav.transfer',
        loadComponent: () => import('./features/transfer/transfer-page').then((m) => m.TransferPage),
      },
      {
        path: 'history',
        title: 'nav.history',
        loadComponent: () => import('./features/history/history-page').then((m) => m.HistoryPage),
      },
      {
        path: 'settings',
        title: 'nav.settings',
        loadComponent: () => import('./features/settings/settings-page').then((m) => m.SettingsPage),
      },
      ...(['deposit', 'withdraw'] as const).map((action) => ({
        path: action,
        title: action === 'deposit' ? 'page.deposit' : 'page.withdraw',
        data: { action },
        loadComponent: () =>
          import('./features/transactions/money-form-page').then((m) => m.MoneyFormPage),
      })),
    ],
  },
  { path: '**', redirectTo: '' },
];
