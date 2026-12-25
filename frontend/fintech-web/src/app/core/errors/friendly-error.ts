import { HttpErrorResponse } from '@angular/common/http';
import { EN, MessageKey } from '../i18n/messages-en';

/** What the UI shows for a failed request. */
export interface FriendlyError {
  /** English text; the UI shows the translation of key. */
  message: string;
  /** Message key, so the text can be shown in the current language. */
  key: MessageKey;
  /** Stable code from the API's ProblemDetails (errorCode), if there was one. */
  code: string | null;
  /** Lets support find the request in the logs (Seq: CorrelationId = '...'). */
  correlationId: string | null;
  /** Field messages of a 400 validation problem. */
  details: string[];
}

// One place for user-facing wording: the message file, by the API's stable errorCode. The API's own
// "detail" text is written for developers and may change, so it is never shown.
export function toFriendlyError(error: unknown): FriendlyError {
  if (!(error instanceof HttpErrorResponse)) {
    return { message: EN['errors.unknown'], key: 'errors.unknown', code: null, correlationId: null, details: [] };
  }

  const problem = asProblem(error.error);
  const code = typeof problem['errorCode'] === 'string' ? problem['errorCode'] : null;
  const correlationId =
    (typeof problem['correlationId'] === 'string' ? problem['correlationId'] : null) ??
    error.headers?.get('X-Correlation-ID') ??
    null;

  const byCode = code ? `errors.${code}` : null;
  const key = byCode !== null && byCode in EN ? (byCode as MessageKey) : byStatus(error.status);

  return {
    message: EN[key],
    key,
    code,
    correlationId,
    details: error.status === 400 ? validationMessages(problem['errors']) : [],
  };
}

const BY_STATUS: Readonly<Record<number, MessageKey>> = {
  0: 'errors.status.0',
  400: 'errors.status.400',
  401: 'errors.status.401',
  403: 'errors.status.403',
  404: 'errors.status.404',
  409: 'errors.status.409',
  429: 'errors.status.429',
  502: 'errors.status.503',
  503: 'errors.status.503',
  504: 'errors.status.503',
};

function byStatus(status: number): MessageKey {
  return BY_STATUS[status] ?? 'errors.status.500';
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
