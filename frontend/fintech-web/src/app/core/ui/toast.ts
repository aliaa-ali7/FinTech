import { Injectable, inject } from '@angular/core';
import { MatSnackBar } from '@angular/material/snack-bar';
import { I18n, TextParams } from '../i18n/i18n';
import { MessageKey } from '../i18n/messages-en';

export type ToastKind = 'success' | 'error' | 'info';

/** Short notifications, translated and in the current reading direction. */
@Injectable({ providedIn: 'root' })
export class ToastService {
  private readonly snackBar = inject(MatSnackBar);
  private readonly i18n = inject(I18n);

  show(key: MessageKey, kind: ToastKind = 'success', params?: TextParams): void {
    this.snackBar.open(this.i18n.t(key, params), undefined, {
      duration: kind === 'error' ? 5000 : 2500,
      direction: this.i18n.dir(),
      panelClass: ['app-toast', `app-toast-${kind}`],
      politeness: kind === 'error' ? 'assertive' : 'polite',
    });
  }
}
