import { Component, computed, inject, input, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { Router, RouterLink } from '@angular/router';
import { Observable, filter, finalize, switchMap } from 'rxjs';
import { AccountsApi } from '../../core/api/accounts-api';
import { Account, Transaction } from '../../core/api/models';
import { TransactionsApi } from '../../core/api/transactions-api';
import { FriendlyError, toFriendlyError } from '../../core/errors/friendly-error';
import { I18n, TranslatePipe } from '../../core/i18n/i18n';
import { IdempotentSubmit, isFinalAnswer } from '../../core/idempotency/idempotent-submit';
import { parseAmount, positiveAmount } from '../../core/money/amount';
import { MaskedIbanPipe, MoneyPipe, formatIban } from '../../core/money/money-pipe';
import { ToastService } from '../../core/ui/toast';
import { ConfirmDialog, ConfirmDialogData } from '../../shared/confirm-dialog';
import { ErrorAlert } from '../../shared/error-alert';

export type MoneyAction = 'deposit' | 'withdraw';

const QUICK_AMOUNTS = [100, 500, 1000, 5000] as const;

@Component({
  selector: 'app-money-form-page',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    MatButtonModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatProgressBarModule,
    MatSelectModule,
    MoneyPipe,
    MaskedIbanPipe,
    TranslatePipe,
    ErrorAlert,
  ],
  templateUrl: './money-form-page.html',
  styleUrl: './money-form-page.scss',
})
export class MoneyFormPage {
  /** From the route's data. */
  readonly action = input.required<MoneyAction>();
  /** From ?accountId=, to preselect an account. */
  readonly accountId = input<string>();

  private readonly transactionsApi = inject(TransactionsApi);
  private readonly dialog = inject(MatDialog);
  private readonly router = inject(Router);
  private readonly toast = inject(ToastService);
  protected readonly i18n = inject(I18n);
  private readonly submitter = new IdempotentSubmit();

  protected readonly quickAmounts = QUICK_AMOUNTS;
  protected readonly isDeposit = computed(() => this.action() === 'deposit');
  protected readonly accounts = signal<Account[] | null>(null);
  protected readonly busy = signal(false);
  protected readonly error = signal<FriendlyError | null>(null);
  protected readonly retryHint = signal(false);
  protected readonly pending = signal<Transaction | null>(null);

  protected readonly form = inject(NonNullableFormBuilder).group({
    accountId: ['', Validators.required],
    amount: ['', [Validators.required, positiveAmount]],
  });

  private readonly selectedId = toSignal(this.form.controls.accountId.valueChanges, { initialValue: '' });
  private readonly amountText = toSignal(this.form.controls.amount.valueChanges, { initialValue: '' });
  protected readonly selected = computed(
    () => this.accounts()?.find((account) => account.id === this.selectedId()) ?? null,
  );
  /** A hint only: the API decides. */
  protected readonly overBalance = computed(() => {
    const account = this.selected();
    const amount = parseAmount(this.amountText());
    return !this.isDeposit() && account !== null && Number.isFinite(amount) && amount > account.balance;
  });

  constructor() {
    inject(AccountsApi)
      .list()
      .subscribe({
        next: (accounts) => {
          const active = accounts.filter((account) => account.status === 'Active');
          this.accounts.set(active);
          const preselect = active.find((a) => a.id === this.accountId()) ?? (active.length === 1 ? active[0] : null);
          if (preselect) {
            this.form.controls.accountId.setValue(preselect.id);
          }
        },
        error: (error: unknown) => this.error.set(toFriendlyError(error)),
      });
  }

  protected setAmount(value: number): void {
    this.form.controls.amount.setValue(String(value));
    this.form.controls.amount.markAsTouched();
  }

  protected submit(): void {
    const account = this.selected();
    if (this.form.invalid || account === null || this.busy()) {
      this.form.markAllAsTouched();
      return;
    }

    const amount = parseAmount(this.form.getRawValue().amount);
    const t = (key: Parameters<I18n['t']>[0]) => this.i18n.t(key);
    const rows = [
      {
        label: t(this.isDeposit() ? 'confirm.to' : 'confirm.from'),
        value: `${account.currency} · ${formatIban(account.iban)}`,
        ltr: true,
      },
      { label: t('confirm.amount'), value: this.i18n.money(amount, account.currency) },
    ];

    this.busy.set(true); // also blocks a second click while the dialog is open
    this.dialog
      .open<ConfirmDialog, ConfirmDialogData, boolean>(ConfirmDialog, {
        data: {
          title: t(this.isDeposit() ? 'money.confirmDeposit' : 'money.confirmWithdraw'),
          rows,
          confirmLabel: t(this.isDeposit() ? 'action.deposit' : 'action.withdraw'),
        },
        autoFocus: 'dialog',
        width: 'min(440px, 92vw)',
        direction: this.i18n.dir(),
      })
      .afterClosed()
      .pipe(
        filter((confirmed) => {
          if (!confirmed) {
            this.busy.set(false);
          }
          return confirmed === true;
        }),
        switchMap(() => this.send(account, amount)),
        finalize(() => this.busy.set(false)),
      )
      .subscribe({
        next: (transaction) => this.onAnswer(transaction),
        error: (error: unknown) => this.onError(error),
      });
  }

  // Same details as an attempt with unknown outcome: same key. Anything else: a new key.
  private send(account: Account, amount: number): Observable<Transaction> {
    this.error.set(null);
    this.pending.set(null);
    const request = { accountId: account.id, amount };
    return this.isDeposit()
      ? this.transactionsApi.deposit(request, this.submitter.keyFor({ action: 'deposit', ...request }))
      : this.transactionsApi.withdraw(request, this.submitter.keyFor({ action: 'withdraw', ...request }));
  }

  private onAnswer(transaction: Transaction): void {
    this.submitter.settle();
    this.retryHint.set(false);
    if (transaction.status === 'Pending') {
      // Accepted, but the accounts service has not confirmed it yet.
      this.pending.set(transaction);
      return;
    }
    this.toast.show(this.isDeposit() ? 'money.depositDone' : 'money.withdrawDone');
    void this.router.navigate(['/accounts', this.selected()?.id ?? '']);
  }

  private onError(error: unknown): void {
    const final = isFinalAnswer(error);
    if (final) {
      this.submitter.settle();
    }
    this.retryHint.set(!final);
    this.error.set(toFriendlyError(error));
  }
}
