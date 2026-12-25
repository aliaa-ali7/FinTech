import { Clipboard } from '@angular/cdk/clipboard';
import { Component, computed, inject, input } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { Account } from '../core/api/models';
import { TranslatePipe } from '../core/i18n/i18n';
import { MessageKey } from '../core/i18n/messages-en';
import { MaskedIbanPipe, MoneyPipe, IbanPipe } from '../core/money/money-pipe';
import { ToastService } from '../core/ui/toast';
import { StatusBadge } from './status-badge';

const SYMBOLS: Readonly<Record<string, string>> = { EGP: 'E£', USD: '$', EUR: '€' };

/**
 * An account as a bank card: gradient per currency, balance (or •••• when hidden), masked IBAN with
 * copy, and status. The whole card links to the account; the copy button sits above that link
 * (a button inside a link would be invalid HTML).
 */
@Component({
  selector: 'app-bank-card',
  imports: [RouterLink, MatButtonModule, MatIconModule, MoneyPipe, MaskedIbanPipe, IbanPipe, StatusBadge, TranslatePipe],
  template: `
    <article
      [class]="'card ' + account().currency.toLowerCase()"
      [class.large]="large()"
      [class.inactive]="account().status !== 'Active'"
    >
      <span class="symbol" aria-hidden="true">{{ symbol() }}</span>
      <div class="top">
        <span class="brand">{{ 'app.name' | t }}</span>
        <app-status-badge [status]="account().status" [onDark]="true" />
      </div>
      <div class="middle">
        <span class="chip-art" aria-hidden="true"></span>
        <span class="name">{{ currencyName() | t }}</span>
      </div>
      <p class="balance tabular">
        @if (hidden()) {
          <span aria-hidden="true">••••••</span>
          <span class="sr-only">{{ 'dashboard.hideBalances' | t }}</span>
        } @else {
          {{ account().balance | money: account().currency }}
        }
      </p>
      <div class="bottom">
        <span class="iban ltr" [title]="account().iban | iban">
          {{ large() ? (account().iban | iban) : (account().iban | maskedIban) }}
        </span>
        <button
          matIconButton
          type="button"
          class="copy"
          [attr.aria-label]="'account.copyIban' | t"
          [title]="'account.copyIban' | t"
          (click)="copyIban()"
        >
          <mat-icon svgIcon="copy" />
        </button>
      </div>
      @if (linked()) {
        <a class="stretched" [routerLink]="['/accounts', account().id]">
          <span class="sr-only">{{ 'account.title' | t: { currency: account().currency } }}</span>
        </a>
      }
    </article>
  `,
  styles: `
    :host { display: block; }
    .card {
      position: relative;
      overflow: hidden;
      isolation: isolate;
      display: flex;
      flex-direction: column;
      gap: var(--s-3);
      aspect-ratio: 1.586;
      min-height: 184px;
      padding: var(--s-5);
      border-radius: var(--r-xl);
      color: #fff;
      background: var(--g-usd);
      box-shadow: var(--sh-lg);
      transition: transform var(--t-med) var(--ease-out), box-shadow var(--t-med) var(--ease-out);
    }
    .card.egp { background: var(--g-egp); }
    .card.eur { background: var(--g-eur); }
    .card.large { aspect-ratio: auto; min-height: 220px; padding: var(--s-6); }
    .card.inactive { filter: saturate(0.35); }
    .card:has(.stretched:hover), .card:has(.stretched:focus-visible) { transform: translateY(-3px); }
    .symbol {
      position: absolute; inset-inline-end: -8px; bottom: -36px; z-index: -1;
      font-size: 9rem; font-weight: 800; line-height: 1; opacity: 0.08;
    }
    .top, .bottom, .middle { display: flex; align-items: center; justify-content: space-between; gap: var(--s-2); }
    .middle { justify-content: flex-start; gap: var(--s-3); }
    .brand { font-weight: var(--fw-bold); letter-spacing: 0.04em; font-size: var(--fs-sm); opacity: 0.95; }
    .chip-art {
      width: 38px; height: 28px; border-radius: 6px;
      background: linear-gradient(135deg, #f8e7a1, #d4a74a 60%, #f3dc8a);
      box-shadow: inset 0 0 0 1px rgb(0 0 0 / 0.15);
    }
    .name { font-size: var(--fs-sm); opacity: 0.9; }
    .balance { margin: auto 0 0; font-size: var(--fs-xl); font-weight: var(--fw-bold); letter-spacing: -0.01em; }
    .large .balance { font-size: var(--fs-3xl); }
    .iban { font-size: var(--fs-sm); letter-spacing: 0.06em; opacity: 0.92; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
    .copy { position: relative; z-index: 2; color: #fff; --mat-icon-button-state-layer-color: #fff; }
    .stretched { position: absolute; inset: 0; z-index: 1; border-radius: inherit; }
    .stretched:focus-visible { outline: 3px solid #fff; outline-offset: -4px; }
    @media (prefers-reduced-motion: reduce) { .card { transition: none; } }
  `,
})
export class BankCard {
  readonly account = input.required<Account>();
  readonly hidden = input(false);
  readonly large = input(false);
  /** Links to the account page; off on that page itself. */
  readonly linked = input(true);

  private readonly clipboard = inject(Clipboard);
  private readonly toast = inject(ToastService);

  protected readonly symbol = computed(() => SYMBOLS[this.account().currency] ?? '');
  protected readonly currencyName = computed(() => `currency.${this.account().currency}` as MessageKey);

  protected copyIban(): void {
    this.clipboard.copy(this.account().iban);
    this.toast.show('account.ibanCopied', 'info');
  }
}
