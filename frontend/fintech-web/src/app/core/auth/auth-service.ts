import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import {
  Observable,
  catchError,
  defer,
  finalize,
  firstValueFrom,
  map,
  of,
  shareReplay,
  tap,
} from 'rxjs';
import { AccessTokenResponse, RegisterRequest } from '../api/models';

const REFRESH_LOCK = 'fintech-auth-refresh';

/**
 * Holds the session. The access token lives only in this signal (memory): it is never written to
 * localStorage or sessionStorage, so a script injected into the page cannot read it from storage, and it is
 * gone when the tab closes. The refresh token is an HttpOnly cookie that only the browser and the
 * server see; a page reload gets a new access token by calling refresh (see restoreSession).
 */
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly token = signal<string | null>(null);
  private refreshInFlight: Observable<string> | null = null;

  readonly accessToken = this.token.asReadonly();
  readonly isAuthenticated = computed(() => this.token() !== null);

  register(request: RegisterRequest): Observable<void> {
    return this.http.post<unknown>('/api/auth/register', request).pipe(map(() => undefined));
  }

  login(email: string, password: string): Observable<void> {
    return this.http
      .post<AccessTokenResponse>('/api/auth/login', { email, password })
      .pipe(map((response) => this.token.set(response.accessToken)));
  }

  /**
   * Gets a new access token with the refresh cookie. Only one refresh runs at a time: callers that
   * arrive while it runs share its result. Each refresh token works once, so two parallel refreshes
   * would look like token theft to the server and end the session.
   */
  refresh(): Observable<string> {
    this.refreshInFlight ??= defer(() => this.sendRefresh()).pipe(
      map((response) => response.accessToken),
      tap({
        next: (accessToken) => this.token.set(accessToken),
        error: () => this.token.set(null),
      }),
      finalize(() => (this.refreshInFlight = null)),
      shareReplay({ bufferSize: 1, refCount: false }),
    );
    return this.refreshInFlight;
  }

  /** On app start: a valid refresh cookie means the user stays logged in after a reload. */
  restoreSession(): Promise<void> {
    return firstValueFrom(this.refresh()).then(
      () => undefined,
      () => undefined, // no cookie or an expired one: stay logged out
    );
  }

  /** Ends the session on the server (revokes the refresh token, clears the cookie) and here. */
  logout(): Observable<void> {
    return this.http.post<unknown>('/api/auth/logout', null).pipe(
      catchError(() => of(null)), // logged out locally either way
      map(() => undefined),
      finalize(() => this.endSession(false)),
    );
  }

  /** Forgets the token and goes to the login page, e.g. when a refresh failed. */
  endSession(rememberPage = true): void {
    this.token.set(null);
    const returnUrl = rememberPage ? this.router.url : undefined;
    void this.router.navigate(['/login'], {
      queryParams: returnUrl && returnUrl !== '/login' ? { returnUrl } : {},
    });
  }

  // Other tabs share the cookie. The Web Locks API makes them refresh one after the other, so the
  // second tab sends the cookie the first one just received instead of the used one.
  private sendRefresh(): Promise<AccessTokenResponse> {
    const send = () =>
      firstValueFrom(this.http.post<AccessTokenResponse>('/api/auth/refresh', null));
    return 'locks' in navigator ? navigator.locks.request(REFRESH_LOCK, send) : send();
  }
}
