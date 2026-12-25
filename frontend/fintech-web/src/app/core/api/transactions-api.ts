import { HttpClient, HttpHeaders, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { MoneyRequest, Paged, Transaction, TransactionQuery, TransactionSummary, TransferRequest } from './models';

export const IDEMPOTENCY_KEY_HEADER = 'Idempotency-Key';

@Injectable({ providedIn: 'root' })
export class TransactionsApi {
  private readonly http = inject(HttpClient);

  /** Newest first. Empty filters are left out of the URL. */
  list(query: TransactionQuery): Observable<Paged<Transaction>> {
    let params = new HttpParams();
    for (const [name, value] of Object.entries(query)) {
      if (value !== null && value !== undefined && value !== '') {
        params = params.set(name, value);
      }
    }
    return this.http.get<Paged<Transaction>>('/api/transactions', { params });
  }

  /** Last 30 days by default. */
  summary(): Observable<TransactionSummary> {
    return this.http.get<TransactionSummary>('/api/transactions/summary');
  }

  deposit(request: MoneyRequest, idempotencyKey: string): Observable<Transaction> {
    return this.post('/api/transactions/deposit', request, idempotencyKey);
  }

  withdraw(request: MoneyRequest, idempotencyKey: string): Observable<Transaction> {
    return this.post('/api/transactions/withdraw', request, idempotencyKey);
  }

  transfer(request: TransferRequest, idempotencyKey: string): Observable<Transaction> {
    return this.post('/api/transactions/transfer', request, idempotencyKey);
  }

  // 201 means completed, 202 means pending: the body's status says the same, so the body is enough.
  private post(url: string, body: unknown, idempotencyKey: string): Observable<Transaction> {
    const headers = new HttpHeaders({ [IDEMPOTENCY_KEY_HEADER]: idempotencyKey });
    return this.http.post<Transaction>(url, body, { headers });
  }
}
