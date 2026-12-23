import { Component, LOCALE_ID, OnInit, computed, inject, input, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import {
  AbstractControl,
  NonNullableFormBuilder,
  ReactiveFormsModule,
  ValidationErrors,
  Validators,
} from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { MatSnackBar } from '@angular/material/snack-bar';
import { Router, RouterLink } from '@angular/router';
import { Observable, filter, finalize, switchMap } from 'rxjs';
import { AccountsApi } from '../../core/api/accounts-api';
import { Account, Transaction } from '../../core/api/models';
import { TransactionsApi } from '../../core/api/transactions-api';
import { FriendlyError, toFriendlyError } from '../../core/errors/friendly-error';
import { IdempotentSubmit, isFinalAnswer } from '../../core/idempotency/idempotent-submit';
import { IbanPipe, MoneyPipe, formatIban, formatMoney } from '../../core/money/money-pipe';
import { ConfirmDialog, ConfirmDialogData } from '../../shared/confirm-dialog';
import { ErrorAlert } from '../../shared/error-alert';

export type MoneyAction = 'deposit' | 'withdraw' | 'transfer';

const TEXT: Record<MoneyAction, { title: string; verb: string; done: string }> = {
  deposit: { title: 'Deposit cash', verb: 'Deposit', done: 'Deposit completed' },
  withdraw: { title: 'Withdraw cash', verb: 'Withdraw', done: 'Withdrawal completed' },
  transfer: { title: 'Transfer money', verb: 'Transfer', done: 'Transfer completed' },
};

// Up to 2 decimals, like the currencies the API supports, and at most 12 whole digits, so the value
// stays exact as a JavaScript number (about 15 significant digits). The API checks again.
const AMOUNT_PATTERN = /^\d{1,12}([.,]\d{1,2})?$/;
// Country code and digits (Egyptian IBANs: EG + 27 digits). The API validates the checksum.
const IBAN_PATTERN = /^[A-Z]{2}\d{27}$/;

function positiveAmount(control: AbstractControl<string>): ValidationErrors | null {
  const value = control.value.trim();
  if (value === '') {
    return null;
  }
  return AMOUNT_PATTERN.test(value) && /[1-9]/.test(value) ? null : { amount: true };
}

function compactIban(value: string): string {
  return value.replace(/\s+/g, '').toUpperCase();
}

@Component({
  selector: 'app-money-form-page',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    MatButtonModule,
    MatCardModule,
    MatFormFieldModule,
    MatInputModule,
    MatProgressBarModule,
    MatSelectModule,
    MoneyPipe,
    IbanPipe,
    ErrorAlert,
  ],
  templateUrl: './money-form-page.html',
  styleUrl: './money-form-page.scss',
})
export class MoneyFormPage implements OnInit {
  /** From the route's data. */
  readonly action = input.required<MoneyAction>();
  /** From ?accountId=, to preselect an account. */
  readonly accountId = input<string>();

  private readonly transactionsApi = inject(TransactionsApi);
  private readonly dialog = inject(MatDialog);
  private readonly router = inject(Router);
  private readonly snackBar = inject(MatSnackBar);
  private readonly locale = inject(LOCALE_ID);
  private readonly submitter = new IdempotentSubmit();

  protected readonly text = computed(() => TEXT[this.action()]);
  protected readonly accounts = signal<Account[] | null>(null);
  protected readonly busy = signal(false);
  protected readonly error = signal<FriendlyError | null>(null);
  protected readonly retryHint = signal(false);
  protected readonly pending = signal<Transaction | null>(null);

  protected readonly form = inject(NonNullableFormBuilder).group({
    accountId: ['', Validators.required],
    amount: ['', [Validators.required, positiveAmount]],
    destinationIban: [''],
  });

  private readonly selectedId = toSignal(this.form.controls.accountId.valueChanges, { initialValue: '' });
  protected readonly selected = computed(
    () => this.accounts()?.find((account) => account.id === this.selectedId()) ?? null,
  );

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

  ngOnInit(): void {
    if (this.action() === 'transfer') {
      this.form.controls.destinationIban.addValidators([
        Validators.required,
        (control: AbstractControl<string>) =>
          control.value === '' || IBAN_PATTERN.test(compactIban(control.value)) ? null : { iban: true },
      ]);
    }
  }

  protected submit(): void {
    const account = this.selected();
    if (this.form.invalid || account === null || this.busy()) {
      this.form.markAllAsTouched();
      return;
    }

    const value = this.form.getRawValue();
    const amount = Number(value.amount.trim().replace(',', '.'));
    const destinationIban = compactIban(value.destinationIban);

    const rows = [
      { label: this.action() === 'deposit' ? 'To' : 'From', value: `${account.currency} · ${formatIban(account.iban)}` },
      ...(this.action() === 'transfer' ? [{ label: 'To IBAN', value: formatIban(destinationIban) }] : []),
      { label: 'Amount', value: formatMoney(amount, account.currency, this.locale) },
    ];

    this.busy.set(true); // also blocks a second click while the dialog is open
    this.dialog
      .open<ConfirmDialog, ConfirmDialogData, boolean>(ConfirmDialog, {
        data: { title: `${this.text().verb}?`, rows, confirmLabel: this.text().verb },
        autoFocus: 'dialog',
        width: 'min(440px, 92vw)',
      })
      .afterClosed()
      .pipe(
        filter((confirmed) => {
          if (!confirmed) {
            this.busy.set(false);
          }
          return confirmed === true;
        }),
        switchMap(() => this.send(account, amount, destinationIban)),
        finalize(() => this.busy.set(false)),
      )
      .subscribe({
        next: (transaction) => this.onAnswer(transaction),
        error: (error: unknown) => this.onError(error),
      });
  }

  // Same details as an attempt with unknown outcome: same key. Anything else: a new key.
  private send(account: Account, amount: number, destinationIban: string): Observable<Transaction> {
    this.error.set(null);
    this.pending.set(null);
    switch (this.action()) {
      case 'deposit': {
        const request = { accountId: account.id, amount };
        return this.transactionsApi.deposit(request, this.submitter.keyFor({ action: 'deposit', ...request }));
      }
      case 'withdraw': {
        const request = { accountId: account.id, amount };
        return this.transactionsApi.withdraw(request, this.submitter.keyFor({ action: 'withdraw', ...request }));
      }
      case 'transfer': {
        const request = { sourceAccountId: account.id, destinationIban, amount };
        return this.transactionsApi.transfer(request, this.submitter.keyFor({ action: 'transfer', ...request }));
      }
    }
  }

  private onAnswer(transaction: Transaction): void {
    this.submitter.settle();
    this.retryHint.set(false);
    if (transaction.status === 'Pending') {
      // Accepted, but the accounts service has not confirmed it yet.
      this.pending.set(transaction);
      return;
    }
    this.snackBar.open(this.text().done, undefined, { duration: 3000 });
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
