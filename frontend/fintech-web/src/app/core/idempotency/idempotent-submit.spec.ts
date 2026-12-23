import { HttpErrorResponse, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { TransactionsApi } from '../api/transactions-api';
import { IdempotentSubmit, isFinalAnswer } from './idempotent-submit';

describe('IdempotentSubmit', () => {
  let counter: number;
  let submit: IdempotentSubmit;

  beforeEach(() => {
    counter = 0;
    submit = new IdempotentSubmit(() => `key-${++counter}`);
  });

  it('reuses the key when the same details are sent again before a final answer', () => {
    const first = submit.keyFor({ accountId: 'a', amount: 100 });
    const retry = submit.keyFor({ accountId: 'a', amount: 100 });

    expect(retry).toBe(first);
  });

  it('creates a new key when the details change', () => {
    const first = submit.keyFor({ accountId: 'a', amount: 100 });
    const changed = submit.keyFor({ accountId: 'a', amount: 200 });

    expect(changed).not.toBe(first);
  });

  it('creates a new key for the next submit after a final answer', () => {
    const first = submit.keyFor({ accountId: 'a', amount: 100 });
    submit.settle();

    expect(submit.keyFor({ accountId: 'a', amount: 100 })).not.toBe(first);
  });

  it('uses random UUIDs by default', () => {
    const key = new IdempotentSubmit().keyFor({});

    expect(key).toMatch(/^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/);
  });

  it.each([
    [0, false], // no connection: unknown whether it ran
    [408, false],
    [429, false],
    [500, false],
    [503, false],
    [504, false],
    [400, true],
    [404, true],
    [409, true], // e.g. insufficient funds: the server decided
  ])('status %i is a final answer: %s', (status, expected) => {
    expect(isFinalAnswer(new HttpErrorResponse({ status }))).toBe(expected);
  });
});

describe('TransactionsApi', () => {
  it('sends the Idempotency-Key header with money requests', async () => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    const http = TestBed.inject(HttpTestingController);

    const done = firstValueFrom(TestBed.inject(TransactionsApi).deposit({ accountId: 'a', amount: 5 }, 'key-1'));
    const request = http.expectOne({ method: 'POST', url: '/api/transactions/deposit' });
    expect(request.request.headers.get('Idempotency-Key')).toBe('key-1');
    expect(request.request.body).toEqual({ accountId: 'a', amount: 5 });
    request.flush({ id: 't', status: 'Completed' });
    await done;
    http.verify();
  });
});
