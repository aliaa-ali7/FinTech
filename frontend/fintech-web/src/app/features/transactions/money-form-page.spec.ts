import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MatDialog } from '@angular/material/dialog';
import { Router, provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { Account } from '../../core/api/models';
import { settle } from '../../testing';
import { MoneyFormPage } from './money-form-page';

const ACCOUNT: Account = {
  id: '11111111-1111-1111-1111-111111111111',
  iban: 'EG380019000500000000263180002',
  currency: 'EGP',
  balance: 1000,
  status: 'Active',
  createdAtUtc: '2026-12-01T10:00:00Z',
};

describe('MoneyFormPage idempotency', () => {
  let fixture: ComponentFixture<MoneyFormPage>;
  let http: HttpTestingController;

  beforeEach(async () => {
    TestBed.configureTestingModule({
      imports: [MoneyFormPage],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        // Confirm every dialog, so the test can focus on the requests.
        { provide: MatDialog, useValue: { open: () => ({ afterClosed: () => of(true) }) } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);

    fixture = TestBed.createComponent(MoneyFormPage);
    fixture.componentRef.setInput('action', 'deposit');
    fixture.componentRef.setInput('accountId', ACCOUNT.id);
    await fixture.whenStable();
    http.expectOne('/api/accounts').flush([ACCOUNT]);
    await fixture.whenStable();

    const amount = fixture.nativeElement.querySelector('input[formcontrolname="amount"]') as HTMLInputElement;
    amount.value = '250.50';
    amount.dispatchEvent(new Event('input'));
    await fixture.whenStable();
  });

  afterEach(() => {
    http.verify();
    vi.restoreAllMocks();
  });

  const button = () => fixture.nativeElement.querySelector('button[type="submit"]') as HTMLButtonElement;

  async function submit() {
    button().click();
    await fixture.whenStable();
    const request = http.expectOne({ method: 'POST', url: '/api/transactions/deposit' });
    return { request, key: request.request.headers.get('Idempotency-Key') };
  }

  it('disables the button while the request runs', async () => {
    const { request } = await submit();
    expect(button().disabled).toBe(true);

    request.flush({ id: 't1', status: 'Completed', amount: 250.5, currency: 'EGP' });
    await fixture.whenStable();
    expect(button().disabled).toBe(false);
  });

  it('reuses the key when a submit with an unknown outcome is retried, and not after a final answer', async () => {
    const first = await submit();
    expect(first.request.request.body).toEqual({ accountId: ACCOUNT.id, amount: 250.5 });
    first.request.error(new ProgressEvent('error')); // connection lost: did it run?
    await settle();
    await fixture.whenStable();

    const retry = await submit();
    expect(retry.key).toBe(first.key);
    retry.request.flush({ id: 't1', status: 'Completed', amount: 250.5, currency: 'EGP' });
    await settle();

    const next = await submit();
    expect(next.key).not.toBe(first.key);
    next.request.flush(
      { errorCode: 'Account.InsufficientFunds' },
      { status: 409, statusText: 'Conflict' },
    );
    await settle();

    const afterRejection = await submit();
    expect(afterRejection.key).not.toBe(next.key);
    afterRejection.request.flush({ id: 't3', status: 'Completed', amount: 250.5, currency: 'EGP' });
    await settle();
  });
});
