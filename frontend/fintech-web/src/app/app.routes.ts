import { Routes } from '@angular/router';
import { authGuard, guestGuard } from './core/auth/auth-guards';

// Every page is loaded on demand, so the first download stays small.
export const routes: Routes = [
  {
    path: 'login',
    canActivate: [guestGuard],
    title: 'Log in · FinTech',
    loadComponent: () => import('./features/auth/login-page').then((m) => m.LoginPage),
  },
  {
    path: 'register',
    canActivate: [guestGuard],
    title: 'Create account · FinTech',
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
        title: 'Accounts · FinTech',
        loadComponent: () => import('./features/dashboard/dashboard-page').then((m) => m.DashboardPage),
      },
      {
        path: 'accounts/new',
        title: 'Open account · FinTech',
        loadComponent: () =>
          import('./features/accounts/open-account-page').then((m) => m.OpenAccountPage),
      },
      {
        path: 'accounts/:id',
        title: 'Account · FinTech',
        loadComponent: () =>
          import('./features/accounts/account-details-page').then((m) => m.AccountDetailsPage),
      },
      ...(['deposit', 'withdraw', 'transfer'] as const).map((action) => ({
        path: action,
        title: `${action[0].toUpperCase()}${action.slice(1)} · FinTech`,
        data: { action },
        loadComponent: () =>
          import('./features/transactions/money-form-page').then((m) => m.MoneyFormPage),
      })),
    ],
  },
  { path: '**', redirectTo: '' },
];
