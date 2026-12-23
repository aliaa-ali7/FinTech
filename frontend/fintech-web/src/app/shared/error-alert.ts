import { Clipboard } from '@angular/cdk/clipboard';
import { Component, inject, input } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatSnackBar } from '@angular/material/snack-bar';
import { FriendlyError } from '../core/errors/friendly-error';

@Component({
  selector: 'app-error-alert',
  imports: [MatButtonModule],
  template: `
    @if (error(); as e) {
      <div class="alert" role="alert">
        <p class="message">{{ e.message }}</p>
        @if (e.details.length) {
          <ul>
            @for (detail of e.details; track $index) {
              <li>{{ detail }}</li>
            }
          </ul>
        }
        @if (e.correlationId) {
          <p class="reference">
            Reference: <code>{{ e.correlationId }}</code>
            <button matButton type="button" (click)="copy(e.correlationId)">Copy</button>
          </p>
        }
      </div>
    }
  `,
  styles: `
    .alert {
      border-radius: 12px;
      padding: 12px 16px;
      margin-bottom: 16px;
      background: var(--mat-sys-error-container);
      color: var(--mat-sys-on-error-container);
    }
    .message { margin: 0; font-weight: 500; }
    ul { margin: 8px 0 0; padding-left: 20px; }
    .reference { margin: 8px 0 0; font-size: 0.85rem; display: flex; flex-wrap: wrap; align-items: center; gap: 4px; }
    code { word-break: break-all; }
  `,
})
export class ErrorAlert {
  readonly error = input<FriendlyError | null>(null);

  private readonly clipboard = inject(Clipboard);
  private readonly snackBar = inject(MatSnackBar);

  protected copy(value: string): void {
    this.clipboard.copy(value);
    this.snackBar.open('Reference copied. Please include it when you contact support.', undefined, {
      duration: 3000,
    });
  }
}
