import { Component, computed, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { Router, RouterLink } from '@angular/router';
import { finalize } from 'rxjs';
import { AccountsApi } from '../../core/api/accounts-api';
import { Account, CURRENCIES, Currency } from '../../core/api/models';
import { FriendlyError, toFriendlyError } from '../../core/errors/friendly-error';
import { TranslatePipe } from '../../core/i18n/i18n';
import { MessageKey } from '../../core/i18n/messages-en';
import { ToastService } from '../../core/ui/toast';
import { ErrorAlert } from '../../shared/error-alert';

const SYMBOLS: Readonly<Record<Currency, string>> = { EGP: 'E£', USD: '$', EUR: '€' };

/** Currency as selectable tiles (a radio group); currencies with an open account are disabled. */
@Component({
  selector: 'app-open-account-page',
  imports: [RouterLink, MatButtonModule, MatIconModule, TranslatePipe, ErrorAlert],
  template: `
    <div class="page narrow">
      <header>
        <h2 class="section-title">{{ 'open.title' | t }}</h2>
        <p class="page-subtitle">{{ 'open.subtitle' | t }}</p>
      </header>

      <app-error-alert [error]="error()" />

      <div class="tiles stagger" role="radiogroup" [attr.aria-label]="'open.title' | t">
        @for (code of currencies; track code; let i = $index) {
          <button
            type="button"
            role="radio"
            class="tile"
            [class]="'tile ' + code.toLowerCase()"
            [class.selected]="currency() === code"
            [attr.aria-checked]="currency() === code"
            [disabled]="taken().has(code)"
            [style.--i]="i"
            (click)="currency.set(code)"
          >
            <span class="symbol" aria-hidden="true">{{ symbols[code] }}</span>
            <span class="text">
              <strong>{{ code }}</strong>
              <span class="muted">{{ name(code) | t }}</span>
            </span>
            @if (taken().has(code)) {
              <span class="chip">{{ 'open.alreadyOpen' | t }}</span>
            } @else {
              <span class="check" aria-hidden="true"><mat-icon svgIcon="check" /></span>
            }
          </button>
        }
      </div>

      <div class="actions-row">
        <a matButton routerLink="/accounts">{{ 'common.cancel' | t }}</a>
        <button matButton="filled" type="button" [disabled]="busy() || currency() === null" (click)="open()">
          {{ 'open.submit' | t }}
        </button>
      </div>
    </div>
  `,
  styles: `
    .narrow { max-width: 640px; }
    .tiles { display: grid; gap: var(--s-3); }
    .tile {
      display: flex; align-items: center; gap: var(--s-4); width: 100%; padding: var(--s-4);
      border: 2px solid var(--c-border); border-radius: var(--r-lg); background: var(--c-surface);
      color: var(--c-text); font: inherit; text-align: start; cursor: pointer;
      transition: border-color var(--t-fast) ease, box-shadow var(--t-fast) ease, transform var(--t-fast) ease;
    }
    .tile:hover:not(:disabled) { border-color: var(--c-border-strong); transform: translateY(-1px); }
    .tile.selected { border-color: var(--c-primary); box-shadow: 0 0 0 4px var(--c-primary-soft); }
    .tile:disabled { cursor: not-allowed; opacity: 0.6; }
    .symbol {
      display: grid; place-items: center; width: 48px; height: 48px; flex: none; border-radius: var(--r-md);
      color: #fff; font-weight: 800; background: var(--g-usd);
    }
    .egp .symbol { background: var(--g-egp); }
    .eur .symbol { background: var(--g-eur); }
    .text { display: flex; flex-direction: column; flex: 1; }
    .check {
      display: grid; place-items: center; width: 24px; height: 24px; border-radius: 50%;
      border: 2px solid var(--c-border-strong); color: transparent;
    }
    .check .mat-icon { width: 16px; height: 16px; }
    .selected .check { background: var(--c-primary); border-color: var(--c-primary); color: var(--c-on-primary); }
  `,
})
export class OpenAccountPage {
  private readonly api = inject(AccountsApi);
  private readonly router = inject(Router);
  private readonly toast = inject(ToastService);
  private readonly existing = signal<Account[]>([]);

  protected readonly currencies = CURRENCIES;
  protected readonly symbols = SYMBOLS;
  protected readonly taken = computed(
    () => new Set(this.existing().filter((a) => a.status !== 'Closed').map((a) => a.currency)),
  );
  protected readonly currency = signal<Currency | null>(null);
  protected readonly busy = signal(false);
  protected readonly error = signal<FriendlyError | null>(null);

  constructor() {
    this.api.list().subscribe({ next: (accounts) => this.existing.set(accounts) });
  }

  protected name(code: Currency): MessageKey {
    return `currency.${code}`;
  }

  protected open(): void {
    const currency = this.currency();
    if (currency === null || this.busy()) {
      return;
    }
    this.busy.set(true);
    this.error.set(null);
    this.api
      .open(currency)
      .pipe(finalize(() => this.busy.set(false)))
      .subscribe({
        next: (account) => {
          this.toast.show('open.done', 'success', { currency: account.currency });
          void this.router.navigate(['/accounts', account.id]);
        },
        error: (error: unknown) => this.error.set(toFriendlyError(error)),
      });
  }
}
