import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AuthService } from './auth-service';

describe('AuthService', () => {
  let auth: AuthService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
    auth = TestBed.inject(AuthService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
    vi.restoreAllMocks();
  });

  it('keeps the access token in memory only, never in web storage', async () => {
    const setItem = vi.spyOn(Storage.prototype, 'setItem');

    const login = firstValueFrom(auth.login('alice@example.com', 'Passw0rd!'));
    http.expectOne({ method: 'POST', url: '/api/auth/login' }).flush({ accessToken: 'access-1' });
    await login;

    expect(auth.accessToken()).toBe('access-1');
    expect(auth.isAuthenticated()).toBe(true);
    expect(setItem).not.toHaveBeenCalled();
    expect(localStorage.length).toBe(0);
    expect(sessionStorage.length).toBe(0);
  });

  it('sends one refresh for callers that ask at the same time', async () => {
    const first = firstValueFrom(auth.refresh());
    const second = firstValueFrom(auth.refresh());

    const requests = http.match('/api/auth/refresh');
    expect(requests).toHaveLength(1);
    expect(requests[0].request.body).toBeNull(); // the refresh token is the cookie, not the body
    requests[0].flush({ accessToken: 'access-2' });

    expect(await first).toBe('access-2');
    expect(await second).toBe('access-2');
    expect(auth.accessToken()).toBe('access-2');
  });

  it('starts a new refresh once the previous one finished', async () => {
    const first = firstValueFrom(auth.refresh());
    http.expectOne('/api/auth/refresh').flush({ accessToken: 'access-1' });
    await first;

    const second = firstValueFrom(auth.refresh());
    http.expectOne('/api/auth/refresh').flush({ accessToken: 'access-2' });

    expect(await second).toBe('access-2');
  });

  it('restores the session on start when the refresh cookie is valid', async () => {
    const restore = auth.restoreSession();
    http.expectOne('/api/auth/refresh').flush({ accessToken: 'restored' });
    await restore;

    expect(auth.isAuthenticated()).toBe(true);
  });

  it('stays logged out on start without a valid cookie, without failing', async () => {
    const restore = auth.restoreSession();
    http.expectOne('/api/auth/refresh').flush(
      { errorCode: 'Auth.InvalidRefreshToken' },
      { status: 401, statusText: 'Unauthorized' },
    );

    await expect(restore).resolves.toBeUndefined();
    expect(auth.isAuthenticated()).toBe(false);
  });

  it('logs out on the server, forgets the token and goes to the login page', async () => {
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const login = firstValueFrom(auth.login('alice@example.com', 'Passw0rd!'));
    http.expectOne('/api/auth/login').flush({ accessToken: 'access-1' });
    await login;

    const logout = firstValueFrom(auth.logout());
    http.expectOne({ method: 'POST', url: '/api/auth/logout' }).flush(null, { status: 204, statusText: 'No Content' });
    await logout;

    expect(auth.isAuthenticated()).toBe(false);
    expect(navigate).toHaveBeenCalledWith(['/login'], { queryParams: {} });
  });
});
