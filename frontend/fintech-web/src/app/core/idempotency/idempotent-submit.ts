import { HttpErrorResponse } from '@angular/common/http';

/**
 * Chooses the Idempotency-Key for a money form. Each new submit gets a new key. When the outcome of
 * a submit is unknown (no connection, timeout, 5xx), sending the same details again reuses its key,
 * so the server runs the operation at most once and answers with the original result.
 */
export class IdempotentSubmit {
  private attempt: { key: string; fingerprint: string } | null = null;

  constructor(private readonly createKey: () => string = () => crypto.randomUUID()) {}

  keyFor(payload: unknown): string {
    const fingerprint = JSON.stringify(payload);
    if (this.attempt?.fingerprint !== fingerprint) {
      // Different details are a different operation: reusing the key would get a 409.
      this.attempt = { key: this.createKey(), fingerprint };
    }
    return this.attempt.key;
  }

  /** The server gave a final answer, so the next submit is a new operation. */
  settle(): void {
    this.attempt = null;
  }
}

/**
 * True when the server definitely answered (2xx or a 4xx rejection). False when we cannot know
 * whether the operation ran: then the key must be kept for a retry.
 */
export function isFinalAnswer(error: unknown): boolean {
  if (!(error instanceof HttpErrorResponse)) {
    return false;
  }
  return error.status >= 400 && error.status < 500 && error.status !== 408 && error.status !== 429;
}
