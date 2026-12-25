import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Account, Transaction } from '../../core/api/models';
import { settle } from '../../testing';
import { TransferPage } from './transfer-page';

const ACCOUNT: Account = {
  id: '11111111-1111-1111-1111-111111111111',
  iban: 'EG380019000500000000263180002',
  currency: 'EGP',
  balance: 1000,
  status: 'Active',
  createdAtUtc: '2026-12-01T10:00:00Z',
};
const RECIPIENT = 'EG800019000500000000263180003';
const DONE: Transaction = {
  id: '0193f2c4-7b1a-7c3d-9e8f-a1b2c3d4e5f6',
  type: 'Transfer',
  status: 'Completed',
  amount: 250.5,
  currency: 'EGP',
  sourceAccountId: ACCOUNT.id,
  destinationAccountId: '22222222-2222-2222-2222-222222222222',
  failureReason: null,
  createdAtUtc: '2030-01-01T12:00:00Z',
  completedAtUtc: '2030-01-01T12:00:01Z',
};

describe('TransferPage', () => {
  let fixture: ComponentFixture<TransferPage>;
  let http: HttpTestingController;
  const el = () => fixture.nativeElement as HTMLElement;
  const current = () => el().querySelector('[aria-current="step"] .label')?.textContent?.trim();

  async function type(name: string, value: string) {
    const input = el().querySelector(`input[formcontrolname="${name}"]`) as HTMLInputElement;
    input.value = value;
    input.dispatchEvent(new Event('input'));
    await fixture.whenStable();
  }

  async function click(selector: string) {
    (el().querySelector(selector) as HTMLElement).click();
    await fixture.whenStable();
  }

  async function sendRequest() {
    await click('button.send');
    return http.expectOne({ method: 'POST', url: '/api/transactions/transfer' });
  }

  beforeEach(async () => {
    TestBed.configureTestingModule({
      imports: [TransferPage],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(TransferPage);
    await fixture.whenStable();
    http.expectOne('/api/accounts').flush([ACCOUNT]);
    await fixture.whenStable();
  });

  afterEach(() => http.verify());

  it('goes through account, details and review before anything is sent', async () => {
    expect(current()).toBe('Account');
    expect(el().querySelector('[role="radio"][aria-checked="true"]')).not.toBeNull(); // the only account

    await click('.actions-row button[matButton="filled"]');
    expect(current()).toBe('Details');

    await click('button[type="submit"]'); // empty form: stays
    expect(current()).toBe('Details');

    await type('destinationIban', 'eg80 0019 0005 0000 0000 2631 8000 3');
    await type('amount', '٢٥٠٫٥'); // typed on an Arabic keyboard
    await click('button[type="submit"]');

    expect(current()).toBe('Review');
    expect(el().textContent).toContain('EG80 0019 0005 0000 0000 2631 8000 3');
    http.expectNone('/api/transactions/transfer');
  });

  it('keeps the idempotency key when the outcome is unknown, and shows a receipt', async () => {
    await click('.actions-row button[matButton="filled"]');
    await type('destinationIban', RECIPIENT);
    await type('amount', '250.50');
    await click('button[type="submit"]');

    const first = await sendRequest();
    expect(first.request.body).toEqual({ sourceAccountId: ACCOUNT.id, destinationIban: RECIPIENT, amount: 250.5 });
    first.error(new ProgressEvent('error')); // connection lost: did it run?
    await settle();
    await fixture.whenStable();
    expect(current()).toBe('Review');
    expect(el().textContent).toContain('Sending again with the same details is safe');

    const retry = await sendRequest();
    expect(retry.request.headers.get('Idempotency-Key')).toBe(first.request.headers.get('Idempotency-Key'));
    retry.flush(DONE);
    await settle();
    await fixture.whenStable();
    http.expectOne('/api/accounts').flush([{ ...ACCOUNT, balance: 749.5 }]);
    await fixture.whenStable();

    expect(current()).toBe('Done');
    const receipt = el().querySelector('.receipt')!.textContent!;
    expect(receipt).toContain('Money sent');
    expect(receipt).toContain('A1B2C3D4E5F6'.slice(-10)); // the reference
    expect(receipt).toContain('EG80 0019 0005 0000 0000 2631 8000 3');
  });

  it('starts a new operation with a new key after "Send another"', async () => {
    await click('.actions-row button[matButton="filled"]');
    await type('destinationIban', RECIPIENT);
    await type('amount', '10');
    await click('button[type="submit"]');
    const first = await sendRequest();
    first.flush({ ...DONE, amount: 10 });
    await settle();
    await fixture.whenStable();
    http.expectOne('/api/accounts').flush([ACCOUNT]);
    await fixture.whenStable();

    await click('.receipt .actions-row button');
    expect(current()).toBe('Details');
    await type('destinationIban', RECIPIENT);
    await type('amount', '10');
    await click('button[type="submit"]');
    const second = await sendRequest();

    expect(second.request.headers.get('Idempotency-Key')).not.toBe(first.request.headers.get('Idempotency-Key'));
    second.flush({ ...DONE, amount: 10 });
    await settle();
    http.expectOne('/api/accounts').flush([ACCOUNT]);
  });
});
