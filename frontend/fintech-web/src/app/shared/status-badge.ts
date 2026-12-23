import { Component, input } from '@angular/core';

@Component({
  selector: 'app-status-badge',
  template: `<span class="badge" [class]="status().toLowerCase()">{{ status() }}</span>`,
  styles: `
    .badge { display: inline-block; padding: 2px 10px; border-radius: 999px; font-size: 0.75rem; font-weight: 600; }
    .active, .completed { background: var(--app-success-container); color: var(--app-on-success-container); }
    .pending { background: var(--mat-sys-tertiary-container); color: var(--mat-sys-on-tertiary-container); }
    .frozen, .closed { background: var(--mat-sys-surface-container-highest); color: var(--mat-sys-on-surface-variant); }
    .failed { background: var(--mat-sys-error-container); color: var(--mat-sys-on-error-container); }
  `,
})
export class StatusBadge {
  readonly status = input.required<string>();
}
