import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { Account, Currency } from './models';

@Injectable({ providedIn: 'root' })
export class AccountsApi {
  private readonly http = inject(HttpClient);

  list(): Observable<Account[]> {
    return this.http.get<Account[]>('/api/accounts');
  }

  get(id: string): Observable<Account> {
    return this.http.get<Account>(`/api/accounts/${encodeURIComponent(id)}`);
  }

  open(currency: Currency): Observable<Account> {
    return this.http.post<Account>('/api/accounts', { currency });
  }
}
