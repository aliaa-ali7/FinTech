import { Component, computed, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatTooltipModule } from '@angular/material/tooltip';
import { RouterLink } from '@angular/router';
import { AccountsApi } from '../../core/api/accounts-api';
import { Account, Currency, Transaction, TransactionSummary } from '../../core/api/models';
import { TransactionsApi } from '../../core/api/transactions-api';
import { FriendlyError, toFriendlyError } from '../../core/errors/friendly-error';
import { I18n, TranslatePipe } from '../../core/i18n/i18n';
import { MessageKey } from '../../core/i18n/messages-en';
import { MoneyPipe } from '../../core/money/money-pipe';
import { PreferencesService } from '../../core/preferences/preferences';
import { ProfileService } from '../../core/session/profile';
import { BankCard } from '../../shared/bank-card';
import { DonutChart, DonutSegment } from '../../shared/charts/donut-chart';
import { FlowChart } from '../../shared/charts/flow-chart';
import { EmptyState } from '../../shared/empty-state';
import { ErrorAlert } from '../../shared/error-alert';
import { TransactionList } from '../../shared/transaction-list';

const CURRENCY_ORDER: readonly Currency[] = ['EGP', 'USD', 'EUR'];
const CURRENCY_COLORS: Readonly<Record<Currency, string>> = {
  EGP: 'var(--c-egp)',
  USD: 'var(--c-usd)',
  EUR: 'var(--c-eur)',
};

interface QuickAction {
  path: string;
  label: MessageKey;
  icon: string;
  tone: string;
}

@Component({
  selector: 'app-dashboard-page',
  imports: [
    RouterLink,
    MatButtonModule,
    MatIconModule,
    MatTooltipModule,
    MoneyPipe,
    TranslatePipe,
    BankCard,
    DonutChart,
    EmptyState,
    ErrorAlert,
    FlowChart,
    TransactionList,
  ],
  templateUrl: './dashboard-page.html',
  styleUrl: './dashboard-page.scss',
})
export class DashboardPage {
  private readonly i18n = inject(I18n);
  protected readonly prefs = inject(PreferencesService);
  protected readonly profile = inject(ProfileService);

  protected readonly accounts = signal<Account[] | null>(null);
  protected readonly recent = signal<Transaction[] | null>(null);
  protected readonly summary = signal<TransactionSummary | null>(null);
  protected readonly error = signal<FriendlyError | null>(null);
  private readonly chosen = signal<Currency | null>(null);

  protected readonly actions: readonly QuickAction[] = [
    { path: '/deposit', label: 'action.deposit', icon: 'deposit', tone: 'in' },
    { path: '/withdraw', label: 'action.withdraw', icon: 'withdraw', tone: 'out' },
    { path: '/transfer', label: 'action.transfer', icon: 'transfer', tone: '' },
    { path: '/accounts/new', label: 'action.openAccount', icon: 'add', tone: 'neutral' },
  ];

  /** One open account per currency (the API enforces it), so its balance is the currency's total. */
  protected readonly byCurrency = computed(() => {
    const open = (this.accounts() ?? []).filter((a) => a.status !== 'Closed');
    return CURRENCY_ORDER.map((currency) => open.find((a) => a.currency === currency)).filter(
      (a): a is Account => a !== undefined,
    );
  });

  protected readonly currency = computed<Currency | null>(() => {
    const available = this.byCurrency().map((a) => a.currency);
    const chosen = this.chosen();
    return chosen !== null && available.includes(chosen) ? chosen : (available[0] ?? null);
  });

  protected readonly selected = computed(() => this.byCurrency().find((a) => a.currency === this.currency()) ?? null);
  protected readonly totals = computed(
    () => this.summary()?.totals.find((t) => t.currency === this.currency()) ?? { moneyIn: 0, moneyOut: 0 },
  );
  protected readonly myAccountIds = computed(() => new Set((this.accounts() ?? []).map((a) => a.id)));
  protected readonly recentReady = computed(() => (this.accounts() === null ? null : this.recent()));

  protected readonly greeting = computed(() => {
    const hour = new Date().getHours();
    const key: MessageKey = hour < 12 ? 'greeting.morning' : hour < 18 ? 'greeting.afternoon' : 'greeting.evening';
    return this.i18n.t(key, { name: this.profile.user()?.firstName ?? '' });
  });

  protected readonly segments = computed<DonutSegment[]>(() =>
    this.byCurrency().map((account) => ({
      label: this.i18n.t(`currency.${account.currency}` as MessageKey),
      value: 1,
      color: CURRENCY_COLORS[account.currency],
      detail: this.prefs.hideBalances() ? '••••' : this.i18n.money(account.balance, account.currency),
    })),
  );

  constructor() {
    const fail = (error: unknown) => this.error.set(toFriendlyError(error));
    inject(AccountsApi).list().subscribe({ next: (a) => this.accounts.set(a), error: fail });
    const transactions = inject(TransactionsApi);
    transactions.list({ page: 1, pageSize: 6 }).subscribe({ next: (p) => this.recent.set(p.items), error: fail });
    transactions.summary().subscribe({ next: (s) => this.summary.set(s), error: fail });
  }

  protected choose(currency: Currency): void {
    this.chosen.set(currency);
  }

  protected toggleHidden(): void {
    this.prefs.update({ hideBalances: !this.prefs.hideBalances() });
  }
}
