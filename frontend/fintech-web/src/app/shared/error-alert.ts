import { Clipboard } from '@angular/cdk/clipboard';
import { Component, inject, input } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { TranslatePipe } from '../core/i18n/i18n';
import { FriendlyError } from '../core/errors/friendly-error';
import { ToastService } from '../core/ui/toast';

/** A failed request: the message in the user's language and the reference for support. */
@Component({
  selector: 'app-error-alert',
  imports: [MatButtonModule, MatIconModule, TranslatePipe],
  template: `
    @if (error(); as e) {
      <div class="alert" role="alert">
        <mat-icon svgIcon="error" />
        <div class="body">
          <p class="message">{{ e.key | t }}</p>
          @if (e.details.length) {
            <ul>
              @for (detail of e.details; track $index) {
                <li>{{ detail }}</li>
              }
            </ul>
          }
          @if (e.correlationId) {
            <p class="reference">
              {{ 'error.reference' | t }}: <code class="ltr">{{ e.correlationId }}</code>
              <button matButton type="button" class="copy" (click)="copy(e.correlationId)">
                <mat-icon svgIcon="copy" />{{ 'common.copy' | t }}
              </button>
            </p>
          }
        </div>
      </div>
    }
  `,
  styles: `
    .alert {
      display: flex;
      gap: var(--s-3);
      padding: var(--s-3) var(--s-4);
      border-radius: var(--r-md);
      border: 1px solid color-mix(in srgb, var(--c-danger) 30%, transparent);
      background: var(--c-danger-soft);
      color: var(--c-text);
      animation: fade-up var(--t-med) var(--ease-out) both;
    }
    .alert > .mat-icon { flex: none; color: var(--c-danger); }
    .body { min-width: 0; }
    .message { margin: 0; font-weight: var(--fw-semibold); }
    ul { margin: var(--s-2) 0 0; padding-inline-start: var(--s-5); }
    .reference {
      margin: var(--s-2) 0 0;
      font-size: var(--fs-sm);
      color: var(--c-text-muted);
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: var(--s-1);
    }
    code { word-break: break-all; font-size: var(--fs-xs); }
    .copy { --mat-button-text-container-height: 32px; }
  `,
})
export class ErrorAlert {
  readonly error = input<FriendlyError | null>(null);

  private readonly clipboard = inject(Clipboard);
  private readonly toast = inject(ToastService);

  protected copy(value: string): void {
    this.clipboard.copy(value);
    this.toast.show('error.referenceCopied', 'info');
  }
}
