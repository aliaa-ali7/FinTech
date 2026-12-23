import { HttpErrorResponse } from '@angular/common/http';

/** What the UI shows for a failed request. */
export interface FriendlyError {
  message: string;
  /** Stable code from the API's ProblemDetails (errorCode), if there was one. */
  code: string | null;
  /** Lets support find the request in the logs (Seq: CorrelationId = '...'). */
  correlationId: string | null;
  /** Field messages of a 400 validation problem. */
  details: string[];
}

// One place for user-facing wording, by the API's stable errorCode. The API's own "detail" text is
// written for developers and may change, so it is only a fallback.
const MESSAGES: Readonly<Record<string, string>> = {
  'Auth.InvalidCredentials': 'The email or password is not correct.',
  'Auth.EmailTaken': 'An account with this email already exists. Try logging in instead.',
  'Auth.InvalidRefreshToken': 'Your session has ended. Please log in again.',
  'Account.NotFound': 'We could not find this account.',
  'Account.CurrencyAlreadyUsed': 'You already have an open account in this currency.',
  'Account.InsufficientFunds': 'The balance is too low for this amount.',
  'Account.Frozen': 'This account is frozen. Please contact support.',
  'Account.Closed': 'This account is closed.',
  'Account.BalanceNotZero': 'Only an account with a zero balance can be closed.',
  'Account.DestinationUnavailable': 'The receiving account cannot accept this transfer.',
  'Account.ConcurrencyConflict': 'The account changed at the same moment. Please try again.',
  'Transaction.AccountNotFound': 'We could not find this account.',
  'Transaction.DestinationNotFound': 'No account was found with this IBAN.',
  'Transaction.SameAccount': 'You cannot transfer money to the same account.',
  'Transaction.DailyLimitExceeded': 'This would go over the daily limit for this account.',
  'Transaction.AccountBusy': 'This account is busy right now. Please try again in a moment.',
  'Transaction.NotFound': 'We could not find this transaction.',
  'Money.CurrencyMismatch': 'Both accounts must use the same currency.',
  'Money.Zero': 'The amount must be more than zero.',
  'Money.Negative': 'The amount must be more than zero.',
  'Money.OutOfRange': 'The amount is not valid (at most 2 decimals).',
  'Iban.Invalid': 'This IBAN is not valid.',
  'Idempotency.KeyReused': 'This request was already sent with different details. Please try again.',
};

export function toFriendlyError(error: unknown): FriendlyError {
  if (!(error instanceof HttpErrorResponse)) {
    return { message: 'Something went wrong. Please try again.', code: null, correlationId: null, details: [] };
  }

  const problem = asProblem(error.error);
  const code = typeof problem['errorCode'] === 'string' ? problem['errorCode'] : null;
  const correlationId =
    (typeof problem['correlationId'] === 'string' ? problem['correlationId'] : null) ??
    error.headers?.get('X-Correlation-ID') ??
    null;

  return {
    message: (code && MESSAGES[code]) || byStatus(error.status),
    code,
    correlationId,
    details: error.status === 400 ? validationMessages(problem['errors']) : [],
  };
}

function byStatus(status: number): string {
  switch (status) {
    case 0:
      return 'We could not reach the server. Check your connection and try again.';
    case 400:
      return 'Please check the highlighted details.';
    case 401:
      return 'Your session has ended. Please log in again.';
    case 403:
      return 'You are not allowed to do this.';
    case 404:
      return 'We could not find what you are looking for.';
    case 409:
      return 'This could not be completed.';
    case 429:
      return 'Too many requests. Please wait a moment and try again.';
    case 502:
    case 503:
    case 504:
      return 'The service is temporarily unavailable. Please try again in a moment.';
    default:
      return 'Something went wrong on our side. Please try again.';
  }
}

function asProblem(body: unknown): Record<string, unknown> {
  return typeof body === 'object' && body !== null ? (body as Record<string, unknown>) : {};
}

function validationMessages(errors: unknown): string[] {
  if (typeof errors !== 'object' || errors === null) {
    return [];
  }
  return Object.values(errors as Record<string, unknown>)
    .flatMap((messages) => (Array.isArray(messages) ? messages : []))
    .filter((message): message is string => typeof message === 'string');
}
