import { Component, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { AccountsApi } from '../../core/api/accounts-api';
import { Account } from '../../core/api/models';
import { FriendlyError, toFriendlyError } from '../../core/errors/friendly-error';
import { TranslatePipe } from '../../core/i18n/i18n';
import { PreferencesService } from '../../core/preferences/preferences';
import { BankCard } from '../../shared/bank-card';
import { ErrorAlert } from '../../shared/error-alert';

/** All accounts as cards, and a card to open a new one. */
@Component({
  selector: 'app-accounts-page',
  imports: [RouterLink, MatButtonModule, MatIconModule, TranslatePipe, BankCard, ErrorAlert],
  template: `
    <div class="page">
      <header class="page-head">
        <p class="page-subtitle">{{ 'accounts.subtitle' | t }}</p>
        <a matButton="filled" routerLink="/accounts/new"><mat-icon svgIcon="add" />{{ 'action.openAccount' | t }}</a>
      </header>

      <app-error-alert [error]="error()" />

      <div class="card-grid stagger">
        @if (accounts(); as list) {
          @for (account of list; track account.id; let i = $index) {
            <app-bank-card [account]="account" [hidden]="prefs.hideBalances()" [style.--i]="i" />
          }
          <a class="new-card" routerLink="/accounts/new" [style.--i]="list.length">
            <span class="plus"><mat-icon svgIcon="add" /></span>
            <strong>{{ 'accounts.openNew' | t }}</strong>
            <span class="muted">{{ 'accounts.openNewText' | t }}</span>
          </a>
        } @else {
          @for (i of [0, 1, 2]; track i) {
            <span class="skeleton" style="aspect-ratio: 1.586; border-radius: 24px"></span>
          }
        }
      </div>
    </div>
  `,
  styles: `
    .page-head { align-items: center; }
    .new-card {
      display: flex; flex-direction: column; align-items: center; justify-content: center; gap: var(--s-2);
      aspect-ratio: 1.586; min-height: 184px; border-radius: var(--r-xl); border: 2px dashed var(--c-border-strong);
      color: var(--c-text); text-decoration: none; text-align: center; padding: var(--s-4);
      transition: border-color var(--t-fast) ease, background-color var(--t-fast) ease;
    }
    .new-card:hover { border-color: var(--c-primary); background: var(--c-primary-soft); }
    .plus { display: grid; place-items: center; width: 48px; height: 48px; border-radius: 50%; background: var(--c-primary); color: var(--c-on-primary); }
  `,
})
export class AccountsPage {
  protected readonly prefs = inject(PreferencesService);
  protected readonly accounts = signal<Account[] | null>(null);
  protected readonly error = signal<FriendlyError | null>(null);

  constructor() {
    inject(AccountsApi)
      .list()
      .subscribe({
        next: (accounts) => this.accounts.set(accounts),
        error: (error: unknown) => this.error.set(toFriendlyError(error)),
      });
  }
}
