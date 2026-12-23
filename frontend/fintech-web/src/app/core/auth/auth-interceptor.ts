import {
  HttpContextToken,
  HttpErrorResponse,
  HttpInterceptorFn,
  HttpRequest,
} from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, of, switchMap, throwError } from 'rxjs';
import { AuthService } from './auth-service';

const RETRIED_AFTER_REFRESH = new HttpContextToken<boolean>(() => false);

// These work without an access token; refresh must never trigger another refresh.
const AUTH_ENDPOINTS = /^\/api\/auth\/(login|register|refresh|logout)$/;

/**
 * Adds the access token to API calls. On 401 it gets a new token (one shared refresh for all
 * requests that fail at the same time) and repeats the request once. If the refresh fails, the
 * session is over and the user goes to the login page.
 */
export const authInterceptor: HttpInterceptorFn = (request, next) => {
  if (!request.url.startsWith('/api/') || AUTH_ENDPOINTS.test(request.url)) {
    return next(request);
  }

  const auth = inject(AuthService);
  const sentToken = auth.accessToken();

  return next(withToken(request, sentToken)).pipe(
    catchError((error: unknown) => {
      if (
        !(error instanceof HttpErrorResponse) ||
        error.status !== 401 ||
        request.context.get(RETRIED_AFTER_REFRESH)
      ) {
        return throwError(() => error);
      }

      // Another request already refreshed while this one was on its way: use the newer token.
      const current = auth.accessToken();
      const newToken$ = current !== null && current !== sentToken ? of(current) : auth.refresh();

      return newToken$.pipe(
        catchError(() => {
          auth.endSession();
          return throwError(() => error);
        }),
        switchMap((token) => {
          const retry = request.clone({ context: request.context.set(RETRIED_AFTER_REFRESH, true) });
          return next(withToken(retry, token));
        }),
      );
    }),
  );
};

function withToken(request: HttpRequest<unknown>, token: string | null): HttpRequest<unknown> {
  return token === null
    ? request
    : request.clone({ setHeaders: { Authorization: `Bearer ${token}` } });
}
