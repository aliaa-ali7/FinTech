import { Component, input } from '@angular/core';
import { TranslatePipe } from '../core/i18n/i18n';
import { MessageKey } from '../core/i18n/messages-en';

export type EmptyIllustration = 'accounts' | 'transactions' | 'search';

/**
 * Nothing to show yet: a small illustration, what it means and (projected) what to do next.
 * The drawings use the theme colors, so they work in light and dark.
 */
@Component({
  selector: 'app-empty-state',
  imports: [TranslatePipe],
  template: `
    <div class="empty">
      <svg viewBox="0 0 160 120" aria-hidden="true" class="art">
        <ellipse cx="80" cy="108" rx="56" ry="6" class="shadow" />
        @switch (illustration()) {
          @case ('accounts') {
            <rect x="36" y="30" width="88" height="56" rx="10" class="back" transform="rotate(-8 80 58)" />
            <rect x="32" y="36" width="96" height="60" rx="10" class="front" />
            <rect x="44" y="50" width="16" height="12" rx="3" class="accent" />
            <rect x="44" y="76" width="44" height="6" rx="3" class="line" />
            <circle cx="112" cy="80" r="12" class="plus" />
            <path d="M112 74v12M106 80h12" class="plus-sign" />
          }
          @case ('transactions') {
            <rect x="44" y="18" width="72" height="84" rx="10" class="front" />
            <rect x="56" y="34" width="48" height="6" rx="3" class="line" />
            <rect x="56" y="50" width="36" height="6" rx="3" class="line" />
            <rect x="56" y="66" width="44" height="6" rx="3" class="line" />
            <circle cx="112" cy="84" r="14" class="accent" />
            <path d="M106 84l4 4 8-8" class="tick" />
          }
          @case ('search') {
            <rect x="34" y="26" width="72" height="72" rx="10" class="back" />
            <rect x="46" y="42" width="44" height="6" rx="3" class="line" />
            <rect x="46" y="58" width="32" height="6" rx="3" class="line" />
            <circle cx="104" cy="66" r="20" class="lens" />
            <path d="M118 80l14 14" class="handle" />
          }
        }
      </svg>
      <p class="title">{{ heading() | t }}</p>
      <p class="text">{{ message() | t }}</p>
      <div class="actions"><ng-content /></div>
    </div>
  `,
  styles: `
    .empty {
      display: flex;
      flex-direction: column;
      align-items: center;
      text-align: center;
      padding: var(--s-8) var(--s-4);
      animation: fade-in var(--t-slow) ease both;
    }
    .art { width: 160px; height: 120px; margin-bottom: var(--s-3); }
    .shadow { fill: var(--c-surface-3); }
    .back { fill: var(--c-surface-3); }
    .front { fill: var(--c-surface); stroke: var(--c-border-strong); stroke-width: 1.5; }
    .line { fill: var(--c-surface-3); }
    .accent { fill: var(--c-primary); opacity: 0.9; }
    .plus { fill: var(--c-primary); }
    .plus-sign, .tick { stroke: var(--c-on-primary); stroke-width: 3; stroke-linecap: round; fill: none; }
    .lens { fill: var(--c-primary-soft); stroke: var(--c-primary); stroke-width: 5; }
    .handle { stroke: var(--c-primary); stroke-width: 7; stroke-linecap: round; }
    .title { margin: 0; font-weight: var(--fw-semibold); font-size: var(--fs-lg); }
    .text { margin: var(--s-1) 0 0; color: var(--c-text-muted); max-width: 36ch; }
    .actions:not(:empty) { margin-top: var(--s-4); }
  `,
})
export class EmptyState {
  readonly illustration = input<EmptyIllustration>('transactions');
  readonly heading = input.required<MessageKey>();
  readonly message = input.required<MessageKey>();
}
