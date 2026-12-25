import { Component, computed, effect, inject, input, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { AccountsApi } from '../../core/api/accounts-api';
import { Account, Transaction } from '../../core/api/models';
import { TransactionsApi } from '../../core/api/transactions-api';
import { FriendlyError, toFriendlyError } from '../../core/errors/friendly-error';
import { I18n, TranslatePipe } from '../../core/i18n/i18n';
import { IbanPipe } from '../../core/money/money-pipe';
import { PreferencesService } from '../../core/preferences/preferences';
import { BankCard } from '../../shared/bank-card';
import { EmptyState } from '../../shared/empty-state';
import { ErrorAlert } from '../../shared/error-alert';
import { StatusBadge } from '../../shared/status-badge';
import { TransactionList } from '../../shared/transaction-list';

const PAGE_SIZE = 10;

@Component({
  selector: 'app-account-details-page',
  imports: [
    RouterLink,
    MatButtonModule,
    MatIconModule,
    IbanPipe,
    TranslatePipe,
    BankCard,
    EmptyState,
    ErrorAlert,
    StatusBadge,
    TransactionList,
  ],
  templateUrl: './account-details-page.html',
  styleUrl: './account-details-page.scss',
})
export class AccountDetailsPage {
  /** Route parameter :id. */
  readonly id = input.required<string>();

  private readonly accountsApi = inject(AccountsApi);
  private readonly transactionsApi = inject(TransactionsApi);
  protected readonly i18n = inject(I18n);
  protected readonly prefs = inject(PreferencesService);

  protected readonly account = signal<Account | null>(null);
  protected readonly items = signal<Transaction[] | null>(null);
  protected readonly total = signal(0);
  protected readonly loadingMore = signal(false);
  protected readonly error = signal<FriendlyError | null>(null);
  private page = 1;

  protected readonly hasMore = computed(() => (this.items()?.length ?? 0) < this.total());
  protected readonly perspectiveIds = computed(() => new Set([this.id()]));

  constructor() {
    // Runs again when the route moves to another account.
    effect(() => {
      const id = this.id();
      this.account.set(null);
      this.items.set(null);
      this.error.set(null);
      this.page = 1;
      this.accountsApi.get(id).subscribe({
        next: (account) => this.account.set(account),
        error: (error: unknown) => this.error.set(toFriendlyError(error)),
      });
      this.load();
    });
  }

  protected loadMore(): void {
    this.page += 1;
    this.load();
  }

  private load(): void {
    this.loadingMore.set(this.page > 1);
    this.transactionsApi.list({ accountId: this.id(), page: this.page, pageSize: PAGE_SIZE }).subscribe({
      next: (result) => {
        this.items.update((current) => [...(this.page > 1 ? (current ?? []) : []), ...result.items]);
        this.total.set(result.totalCount);
        this.loadingMore.set(false);
      },
      error: (error: unknown) => {
        this.error.set(toFriendlyError(error));
        this.loadingMore.set(false);
      },
    });
  }
}
