import { Component, DestroyRef, OnInit, computed, inject, input, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatDatepickerModule } from '@angular/material/datepicker';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import {
  EMPTY,
  Observable,
  Subject,
  catchError,
  debounceTime,
  distinctUntilChanged,
  map,
  merge,
  startWith,
  switchMap,
} from 'rxjs';
import { AccountsApi } from '../../core/api/accounts-api';
import {
  Account,
  TRANSACTION_STATUSES,
  TRANSACTION_TYPES,
  Transaction,
  TransactionQuery,
  TransactionStatus,
  TransactionType,
} from '../../core/api/models';
import { TransactionsApi } from '../../core/api/transactions-api';
import { FriendlyError, toFriendlyError } from '../../core/errors/friendly-error';
import { I18n, TranslatePipe, normalizeDigits } from '../../core/i18n/i18n';
import { MessageKey } from '../../core/i18n/messages-en';
import { MaskedIbanPipe } from '../../core/money/money-pipe';
import { EmptyState } from '../../shared/empty-state';
import { ErrorAlert } from '../../shared/error-alert';
import { TransactionList } from '../../shared/transaction-list';

const PAGE_SIZE = 20;

/** "YYYY-MM-DD" of the day the user picked (the picker gives local midnight). */
export function toIsoDay(date: Date | null): string | null {
  if (date === null) {
    return null;
  }
  const month = String(date.getMonth() + 1).padStart(2, '0');
  const day = String(date.getDate()).padStart(2, '0');
  return `${date.getFullYear()}-${month}-${day}`;
}

/**
 * All transactions, filtered on the server (filtering one loaded page in the browser would hide
 * matches on other pages). Search waits for a pause in typing; every change starts again at page 1.
 */
@Component({
  selector: 'app-history-page',
  imports: [
    ReactiveFormsModule,
    MatButtonModule,
    MatDatepickerModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatSelectModule,
    MaskedIbanPipe,
    TranslatePipe,
    EmptyState,
    ErrorAlert,
    TransactionList,
  ],
  templateUrl: './history-page.html',
  styleUrl: './history-page.scss',
})
export class HistoryPage implements OnInit {
  /** From ?accountId=, to open the history of one account. */
  readonly accountId = input<string>();

  private readonly transactionsApi = inject(TransactionsApi);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly i18n = inject(I18n);

  protected readonly types = TRANSACTION_TYPES;
  protected readonly statuses = TRANSACTION_STATUSES;
  protected readonly accounts = signal<Account[]>([]);
  protected readonly myAccountIds = computed(() => new Set(this.accounts().map((a) => a.id)));
  protected readonly items = signal<Transaction[] | null>(null);
  protected readonly total = signal(0);
  protected readonly loadingMore = signal(false);
  protected readonly error = signal<FriendlyError | null>(null);
  protected readonly filtered = signal(false);
  protected readonly hasMore = computed(() => (this.items()?.length ?? 0) < this.total());

  protected readonly filters = inject(NonNullableFormBuilder).group({
    search: [''],
    accountId: [''],
    type: ['' as TransactionType | ''],
    status: ['' as TransactionStatus | ''],
    from: [null as Date | null],
    to: [null as Date | null],
  });

  private readonly loadMore$ = new Subject<void>();
  private query: TransactionQuery = { page: 1, pageSize: PAGE_SIZE };

  constructor() {
    inject(AccountsApi)
      .list()
      .subscribe({ next: (accounts) => this.accounts.set(accounts) });
  }

  ngOnInit(): void {
    if (this.accountId()) {
      this.filters.controls.accountId.setValue(this.accountId()!);
    }

    const search$ = this.filters.controls.search.valueChanges.pipe(debounceTime(300));
    const others$ = merge(
      this.filters.controls.accountId.valueChanges,
      this.filters.controls.type.valueChanges,
      this.filters.controls.status.valueChanges,
      this.filters.controls.from.valueChanges,
      this.filters.controls.to.valueChanges,
    );

    merge(search$, others$)
      .pipe(
        startWith(null),
        map(() => this.toQuery()),
        distinctUntilChanged((a, b) => JSON.stringify(a) === JSON.stringify(b)),
        switchMap((query) => {
          this.query = query;
          this.items.set(null);
          this.error.set(null);
          this.filtered.set(isFiltered(query));
          // A failed request must not end the stream: the next filter change tries again.
          return this.transactionsApi.list(query).pipe(catchError((error: unknown) => this.fail(error)));
        }),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((result) => {
        this.items.set(result.items);
        this.total.set(result.totalCount);
      });

    this.loadMore$
      .pipe(
        switchMap(() => {
          this.loadingMore.set(true);
          return this.transactionsApi
            .list({ ...this.query, page: this.query.page + 1 })
            .pipe(catchError((error: unknown) => this.fail(error)));
        }),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((result) => {
        this.query = { ...this.query, page: result.page };
        this.items.update((current) => [...(current ?? []), ...result.items]);
        this.total.set(result.totalCount);
        this.loadingMore.set(false);
      });
  }

  protected loadMore(): void {
    if (!this.loadingMore()) {
      this.loadMore$.next();
    }
  }

  protected clear(): void {
    this.filters.reset();
  }

  protected typeName(type: TransactionType): MessageKey {
    return `type.${type}`;
  }

  protected statusName(status: TransactionStatus): MessageKey {
    return `status.${status}`;
  }

  private fail(error: unknown): Observable<never> {
    this.loadingMore.set(false);
    this.items.update((current) => current ?? []);
    this.error.set(toFriendlyError(error));
    return EMPTY;
  }

  private toQuery(): TransactionQuery {
    const value = this.filters.getRawValue();
    return {
      page: 1,
      pageSize: PAGE_SIZE,
      accountId: value.accountId || null,
      type: value.type || null,
      status: value.status || null,
      from: toIsoDay(value.from),
      to: toIsoDay(value.to),
      search: normalizeDigits(value.search.trim()) || null,
    };
  }
}

function isFiltered(query: TransactionQuery): boolean {
  return Boolean(query.accountId || query.type || query.status || query.from || query.to || query.search);
}
