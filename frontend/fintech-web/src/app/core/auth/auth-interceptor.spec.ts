import { HttpClient, HttpErrorResponse, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, TestRequest, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { settle } from '../../testing';
import { authInterceptor } from './auth-interceptor';
import { AuthService } from './auth-service';

const UNAUTHORIZED = { status: 401, statusText: 'Unauthorized' };

describe('authInterceptor', () => {
  let client: HttpClient;
  let http: HttpTestingController;
  let auth: AuthService;
  let navigate: ReturnType<typeof vi.spyOn>;

  beforeEach(async () => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([authInterceptor])),
        provideHttpClientTesting(),
        provideRouter([]),
      ],
    });
    client = TestBed.inject(HttpClient);
    http = TestBed.inject(HttpTestingController);
    auth = TestBed.inject(AuthService);
    navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);

    const login = firstValueFrom(auth.login('alice@example.com', 'Passw0rd!'));
    http.expectOne('/api/auth/login').flush({ accessToken: 'old' });
    await login;
  });

  afterEach(() => {
    http.verify();
    vi.restoreAllMocks();
  });

  const bearer = (request: TestRequest) => request.request.headers.get('Authorization');

  it('adds the access token to API calls but not to the auth endpoints', async () => {
    const accounts = firstValueFrom(client.get('/api/accounts'));
    const refresh = firstValueFrom(client.post('/api/auth/refresh', null));

    const accountsRequest = http.expectOne('/api/accounts');
    const refreshRequest = http.expectOne('/api/auth/refresh');
    expect(bearer(accountsRequest)).toBe('Bearer old');
    expect(bearer(refreshRequest)).toBeNull();

    accountsRequest.flush([]);
    refreshRequest.flush({ accessToken: 'x' });
    await Promise.all([accounts, refresh]);
  });

  it('runs one refresh for parallel 401s and retries each request with the new token', async () => {
    const results = Promise.all([
      firstValueFrom(client.get('/api/accounts')),
      firstValueFrom(client.get('/api/transactions')),
      firstValueFrom(client.get('/api/auth/me')),
    ]);

    for (const request of http.match((r) => r.url !== '/api/auth/refresh')) {
      expect(bearer(request)).toBe('Bearer old');
      request.flush(null, UNAUTHORIZED);
    }

    const refreshes = http.match('/api/auth/refresh');
    expect(refreshes).toHaveLength(1);
    refreshes[0].flush({ accessToken: 'new' });
    await settle();

    const retries = http.match((r) => r.url !== '/api/auth/refresh');
    expect(retries.map((r) => r.request.url).sort()).toEqual(['/api/accounts', '/api/auth/me', '/api/transactions']);
    for (const retry of retries) {
      expect(bearer(retry)).toBe('Bearer new');
      retry.flush({ ok: retry.request.url });
    }

    expect(await results).toEqual([{ ok: '/api/accounts' }, { ok: '/api/transactions' }, { ok: '/api/auth/me' }]);
  });

  it('logs out and passes the 401 on when the refresh fails', async () => {
    const result = firstValueFrom(client.get('/api/accounts')).catch((error: unknown) => error);

    http.expectOne('/api/accounts').flush(null, UNAUTHORIZED);
    http.expectOne('/api/auth/refresh').flush({ errorCode: 'Auth.InvalidRefreshToken' }, UNAUTHORIZED);

    const error = await result;
    expect(error).toBeInstanceOf(HttpErrorResponse);
    expect((error as HttpErrorResponse).url).toBe('/api/accounts');
    expect(auth.isAuthenticated()).toBe(false);
    expect(navigate).toHaveBeenCalledWith(['/login'], expect.anything());
    http.expectNone('/api/accounts'); // no retry
  });

  it('retries only once: a second 401 does not start another refresh', async () => {
    const result = firstValueFrom(client.get('/api/accounts')).catch((error: unknown) => error);

    http.expectOne('/api/accounts').flush(null, UNAUTHORIZED);
    http.expectOne('/api/auth/refresh').flush({ accessToken: 'new' });
    await settle();
    http.expectOne('/api/accounts').flush(null, UNAUTHORIZED);

    expect(((await result) as HttpErrorResponse).status).toBe(401);
    http.expectNone('/api/auth/refresh');
  });

  it('uses a token that another request already refreshed, without refreshing again', async () => {
    const slow = firstValueFrom(client.get('/api/accounts'));
    const slowRequest = http.expectOne('/api/accounts');

    // Meanwhile another request refreshed the token.
    const refreshed = firstValueFrom(auth.refresh());
    http.expectOne('/api/auth/refresh').flush({ accessToken: 'new' });
    await refreshed;

    slowRequest.flush(null, UNAUTHORIZED); // it was sent with the old token
    await settle();
    http.expectNone('/api/auth/refresh');
    const retry = http.expectOne('/api/accounts');
    expect(bearer(retry)).toBe('Bearer new');
    retry.flush([]);
    await slow;
  });

  it('does not refresh when the refresh call itself returns 401', async () => {
    const result = firstValueFrom(client.post('/api/auth/refresh', null)).catch((error: unknown) => error);
    http.expectOne('/api/auth/refresh').flush(null, UNAUTHORIZED);

    expect(((await result) as HttpErrorResponse).status).toBe(401);
    http.expectNone('/api/auth/refresh');
  });
});
