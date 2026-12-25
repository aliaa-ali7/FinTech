import { HttpErrorResponse, HttpHeaders } from '@angular/common/http';
import { toFriendlyError } from './friendly-error';

describe('toFriendlyError', () => {
  it('uses the message for the errorCode and the correlation id from the problem', () => {
    const error = new HttpErrorResponse({
      status: 409,
      error: { errorCode: 'Account.InsufficientFunds', detail: 'raw', correlationId: 'abc123' },
    });

    expect(toFriendlyError(error)).toEqual({
      message: 'The balance is too low for this amount.',
      key: 'errors.Account.InsufficientFunds',
      code: 'Account.InsufficientFunds',
      correlationId: 'abc123',
      details: [],
    });
  });

  it('falls back to the status and to the X-Correlation-ID header', () => {
    const error = new HttpErrorResponse({
      status: 502,
      headers: new HttpHeaders({ 'X-Correlation-ID': 'from-header' }),
    });

    const friendly = toFriendlyError(error);
    expect(friendly.message).toContain('temporarily unavailable');
    expect(friendly.correlationId).toBe('from-header');
  });

  it('lists validation messages', () => {
    const error = new HttpErrorResponse({
      status: 400,
      error: { errorCode: 'Validation.Failed', errors: { Amount: ['Must be positive.'], Iban: ['Invalid.'] } },
    });

    expect(toFriendlyError(error).details).toEqual(['Must be positive.', 'Invalid.']);
  });

  it('explains a missing connection', () => {
    expect(toFriendlyError(new HttpErrorResponse({ status: 0 })).message).toContain('could not reach');
  });
});
