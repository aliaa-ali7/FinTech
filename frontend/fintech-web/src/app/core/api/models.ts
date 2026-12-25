// Shapes of the gateway's JSON responses. Amounts arrive as JSON numbers and are only displayed:
// balances are always computed by the backend, never in the browser.

export type Currency = 'EGP' | 'USD' | 'EUR';
export const CURRENCIES: readonly Currency[] = ['EGP', 'USD', 'EUR'];

export type AccountStatus = 'Active' | 'Frozen' | 'Closed';

export interface Account {
  id: string;
  iban: string;
  currency: Currency;
  balance: number;
  status: AccountStatus;
  createdAtUtc: string;
}

export type TransactionType = 'Deposit' | 'Withdrawal' | 'Transfer';
export type TransactionStatus = 'Pending' | 'Completed' | 'Failed';

export interface Transaction {
  id: string;
  type: TransactionType;
  status: TransactionStatus;
  amount: number;
  currency: Currency;
  sourceAccountId: string | null;
  destinationAccountId: string | null;
  failureReason: string | null;
  createdAtUtc: string;
  completedAtUtc: string | null;
}

export interface Paged<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
}

export interface UserProfile {
  id: string;
  email: string;
  firstName: string;
  lastName: string;
  roles: string[];
}

export interface AccessTokenResponse {
  accessToken: string;
  accessTokenExpiresAtUtc: string;
}

export interface RegisterRequest {
  email: string;
  password: string;
  firstName: string;
  lastName: string;
}

export interface MoneyRequest {
  accountId: string;
  amount: number;
}

export interface TransferRequest {
  sourceAccountId: string;
  destinationIban: string;
  amount: number;
}

export const TRANSACTION_TYPES: readonly TransactionType[] = ['Deposit', 'Withdrawal', 'Transfer'];
export const TRANSACTION_STATUSES: readonly TransactionStatus[] = ['Completed', 'Pending', 'Failed'];

/** Optional history filters; days are "YYYY-MM-DD" (UTC days on the server). */
export interface TransactionQuery {
  page: number;
  pageSize: number;
  accountId?: string | null;
  type?: TransactionType | null;
  status?: TransactionStatus | null;
  from?: string | null;
  to?: string | null;
  search?: string | null;
}

/** GET /api/transactions/summary: completed money in and out per UTC day and currency. */
export interface TransactionSummary {
  from: string;
  to: string;
  /** Whole period per currency, added up by the API. */
  totals: { currency: Currency; moneyIn: number; moneyOut: number }[];
  /** Only days with movement, oldest first. */
  days: { date: string; currency: Currency; moneyIn: number; moneyOut: number }[];
}
