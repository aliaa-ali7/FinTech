import { DatePipe } from '@angular/common';
import { Clipboard } from '@angular/cdk/clipboard';
import { Component, effect, inject, input, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatIconModule } from '@angular/material/icon';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSnackBar } from '@angular/material/snack-bar';
import { RouterLink } from '@angular/router';
import { AccountsApi } from '../../core/api/accounts-api';
import { Account, Paged, Transaction } from '../../core/api/models';
import { TransactionsApi } from '../../core/api/transactions-api';
import { FriendlyError, toFriendlyError } from '../../core/errors/friendly-error';
import { IbanPipe, MoneyPipe } from '../../core/money/money-pipe';
import { ErrorAlert } from '../../shared/error-alert';
import { StatusBadge } from '../../shared/status-badge';

const PAGE_SIZE = 10;

@Component({
  selector: 'app-account-details-page',
  imports: [
    DatePipe,
    RouterLink,
    MatButtonModule,
    MatCardModule,
    MatIconModule,
    MatPaginatorModule,
    MatProgressBarModule,
    MoneyPipe,
    IbanPipe,
    ErrorAlert,
    StatusBadge,
  ],
  templateUrl: './account-details-page.html',
  styleUrl: './account-details-page.scss',
})
export class AccountDetailsPage {
  /** Route parameter :id. */
  readonly id = input.required<string>();

  private readonly accountsApi = inject(AccountsApi);
  private readonly transactionsApi = inject(TransactionsApi);
  private readonly clipboard = inject(Clipboard);
  private readonly snackBar = inject(MatSnackBar);

  protected readonly pageSize = PAGE_SIZE;
  protected readonly account = signal<Account | null>(null);
  protected readonly history = signal<Paged<Transaction> | null>(null);
  protected readonly loadingHistory = signal(false);
  protected readonly error = signal<FriendlyError | null>(null);

  constructor() {
    // Runs again when the route moves to another account.
    effect(() => {
      const id = this.id();
      this.account.set(null);
      this.history.set(null);
      this.error.set(null);
      this.accountsApi.get(id).subscribe({
        next: (account) => this.account.set(account),
        error: (error: unknown) => this.error.set(toFriendlyError(error)),
      });
      this.loadPage(1);
    });
  }

  protected onPage(event: PageEvent): void {
    this.loadPage(event.pageIndex + 1);
  }

  protected copyIban(iban: string): void {
    this.clipboard.copy(iban);
    this.snackBar.open('IBAN copied', undefined, { duration: 2000 });
  }

  /** Direction from this account's point of view. */
  protected isIncoming(transaction: Transaction): boolean {
    return transaction.type === 'Deposit' || transaction.destinationAccountId === this.id();
  }

  protected describe(transaction: Transaction): string {
    switch (transaction.type) {
      case 'Deposit':
        return 'Cash deposit';
      case 'Withdrawal':
        return 'Cash withdrawal';
      case 'Transfer':
        return this.isIncoming(transaction) ? 'Transfer received' : 'Transfer sent';
    }
  }

  private loadPage(page: number): void {
    this.loadingHistory.set(true);
    this.transactionsApi.list(this.id(), page, PAGE_SIZE).subscribe({
      next: (history) => {
        this.history.set(history);
        this.loadingHistory.set(false);
      },
      error: (error: unknown) => {
        this.error.set(toFriendlyError(error));
        this.loadingHistory.set(false);
      },
    });
  }
}
