import { Component, computed, input } from '@angular/core';
import { TranslatePipe } from '../core/i18n/i18n';
import { MessageKey } from '../core/i18n/messages-en';

const TONES: Readonly<Record<string, string>> = {
  Active: 'success',
  Completed: 'success',
  Pending: 'warning',
  Failed: 'danger',
  Frozen: '',
  Closed: '',
};

/** Account or transaction status as a colored chip; the color repeats what the text says. */
@Component({
  selector: 'app-status-badge',
  imports: [TranslatePipe],
  template: `<span class="chip" [class]="tone()" [class.on-dark]="onDark()">{{ key() | t }}</span>`,
})
export class StatusBadge {
  readonly status = input.required<string>();
  /** On a gradient card. */
  readonly onDark = input(false);

  protected readonly tone = computed(() => TONES[this.status()] ?? '');
  protected readonly key = computed(() => `status.${this.status()}` as MessageKey);
}
