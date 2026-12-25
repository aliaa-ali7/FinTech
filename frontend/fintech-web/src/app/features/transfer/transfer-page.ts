import { Clipboard } from '@angular/cdk/clipboard';
import { Component, computed, inject, input, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { RouterLink } from '@angular/router';
import { finalize } from 'rxjs';
import { AccountsApi } from '../../core/api/accounts-api';
import { Account, Currency, Transaction, TransferRequest } from '../../core/api/models';
import { TransactionsApi } from '../../core/api/transactions-api';
import { FriendlyError, toFriendlyError } from '../../core/errors/friendly-error';
import { I18n, TranslatePipe } from '../../core/i18n/i18n';
import { MessageKey } from '../../core/i18n/messages-en';
import { IdempotentSubmit, isFinalAnswer } from '../../core/idempotency/idempotent-submit';
import { compactIban, parseAmount, positiveAmount, validIban } from '../../core/money/amount';
import { IbanPipe, MaskedIbanPipe, MoneyPipe, formatIban, shortReference } from '../../core/money/money-pipe';
import { PreferencesService } from '../../core/preferences/preferences';
import { ToastService } from '../../core/ui/toast';
import { EmptyState } from '../../shared/empty-state';
import { ErrorAlert } from '../../shared/error-alert';
import { StatusBadge } from '../../shared/status-badge';

export type TransferStep = 0 | 1 | 2 | 3;

const STEPS: readonly MessageKey[] = [
  'transfer.step.account',
  'transfer.step.details',
  'transfer.step.review',
  'transfer.step.done',
];

/**
 * A transfer in four steps: account → recipient and amount → review → receipt. Nothing is sent
 * before the review step. The Idempotency-Key is kept while the outcome of a send is unknown, so
 * pressing Send again after a network error cannot move the money twice.
 */
@Component({
  selector: 'app-transfer-page',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    MatButtonModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatProgressBarModule,
    IbanPipe,
    MaskedIbanPipe,
    MoneyPipe,
    TranslatePipe,
    EmptyState,
    ErrorAlert,
    StatusBadge,
  ],
  templateUrl: './transfer-page.html',
  styleUrl: './transfer-page.scss',
})
export class TransferPage {
  /** From ?accountId=, to start with that account chosen. */
  readonly accountId = input<string>();

  private readonly accountsApi = inject(AccountsApi);
  private readonly transactionsApi = inject(TransactionsApi);
  private readonly clipboard = inject(Clipboard);
  private readonly toast = inject(ToastService);
  protected readonly i18n = inject(I18n);
  protected readonly prefs = inject(PreferencesService);
  private readonly submitter = new IdempotentSubmit();

  protected readonly steps = STEPS;
  protected readonly step = signal<TransferStep>(0);
  protected readonly accounts = signal<Account[] | null>(null);
  protected readonly sourceId = signal<string | null>(null);
  protected readonly busy = signal(false);
  protected readonly error = signal<FriendlyError | null>(null);
  protected readonly retryHint = signal(false);
  protected readonly result = signal<Transaction | null>(null);
  protected readonly canShare = typeof navigator !== 'undefined' && typeof navigator.share === 'function';

  protected readonly form = inject(NonNullableFormBuilder).group({
    destinationIban: ['', [Validators.required, validIban]],
    amount: ['', [Validators.required, positiveAmount]],
  });

  private readonly value = toSignal(this.form.valueChanges, { initialValue: this.form.getRawValue() });
  protected readonly source = computed(() => this.accounts()?.find((a) => a.id === this.sourceId()) ?? null);
  protected readonly amount = computed(() => parseAmount(this.value().amount ?? ''));
  protected readonly recipient = computed(() => compactIban(this.value().destinationIban ?? ''));
  /** A hint only: the API decides. */
  protected readonly overBalance = computed(() => {
    const source = this.source();
    return source !== null && Number.isFinite(this.amount()) && this.amount() > source.balance;
  });
  protected readonly reference = computed(() => {
    const result = this.result();
    return result ? shortReference(result.id) : '';
  });

  constructor() {
    this.loadAccounts(true);
  }

  protected currencyName(currency: Currency): MessageKey {
    return `currency.${currency}`;
  }

  protected chooseAccount(id: string): void {
    this.sourceId.set(id);
  }

  protected goTo(step: TransferStep): void {
    if (this.busy() || this.step() === 3) {
      return;
    }
    if (step >= 1 && this.source() === null) {
      return;
    }
    if (step >= 2 && this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    this.error.set(null);
    this.step.set(step);
  }

  protected send(): void {
    const source = this.source();
    if (source === null || this.form.invalid || this.busy()) {
      return;
    }
    const request: TransferRequest = {
      sourceAccountId: source.id,
      destinationIban: this.recipient(),
      amount: this.amount(),
    };
    this.busy.set(true);
    this.error.set(null);
    this.transactionsApi
      .transfer(request, this.submitter.keyFor({ action: 'transfer', ...request }))
      .pipe(finalize(() => this.busy.set(false)))
      .subscribe({
        next: (transaction) => {
          this.submitter.settle();
          this.retryHint.set(false);
          this.result.set(transaction);
          this.step.set(3);
          this.loadAccounts(false); // fresh balances for "Send another"
        },
        error: (error: unknown) => {
          const final = isFinalAnswer(error);
          if (final) {
            this.submitter.settle();
          }
          this.retryHint.set(!final);
          this.error.set(toFriendlyError(error));
        },
      });
  }

  protected receiptText(): string {
    const result = this.result();
    const source = this.source();
    if (result === null || source === null) {
      return '';
    }
    const t = (key: MessageKey) => this.i18n.t(key);
    return [
      t('transfer.receipt'),
      `${t('confirm.amount')}: ${this.i18n.money(result.amount, result.currency)}`,
      `${t('confirm.to')}: ${formatIban(this.recipient())}`,
      `${t('confirm.from')}: ${formatIban(source.iban)}`,
      `${t('transfer.reference')}: ${this.reference()}`,
      `${t('transfer.date')}: ${this.i18n.dateTime(result.createdAtUtc)}`,
      `${t('transfer.status')}: ${t(`status.${result.status}`)}`,
    ].join('\n');
  }

  protected copyReceipt(): void {
    if (this.clipboard.copy(this.receiptText())) {
      this.toast.show('transfer.detailsCopied');
    }
  }

  protected share(): void {
    if (!this.canShare) {
      this.copyReceipt();
      return;
    }
    // Cancelling the share sheet rejects: nothing to report then.
    navigator.share({ title: this.i18n.t('transfer.receipt'), text: this.receiptText() }).catch(() => undefined);
  }

  protected another(): void {
    this.result.set(null);
    this.retryHint.set(false);
    this.error.set(null);
    this.form.reset();
    this.step.set(this.source()?.status === 'Active' ? 1 : 0);
  }

  private loadAccounts(first: boolean): void {
    this.accountsApi.list().subscribe({
      next: (accounts) => {
        const active = accounts.filter((account) => account.status === 'Active');
        this.accounts.set(active);
        if (first) {
          const preselect =
            active.find((a) => a.id === this.accountId()) ?? (active.length === 1 ? active[0] : null);
          if (preselect) {
            this.sourceId.set(preselect.id);
            if (this.accountId() === preselect.id) {
              this.step.set(1);
            }
          }
        }
      },
      error: (error: unknown) => this.error.set(toFriendlyError(error)),
    });
  }
}
