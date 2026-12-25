import { Component, computed, input } from '@angular/core';

export interface DonutSegment {
  label: string;
  value: number;
  color: string;
  /** Shown in the legend next to the label. */
  detail: string;
}

const RADIUS = 52;
const CIRCUMFERENCE = 2 * Math.PI * RADIUS;
const GAP = 3;

/** A ring of segments with a legend; plain SVG, theme colors. */
@Component({
  selector: 'app-donut-chart',
  template: `
    <div class="donut">
      <svg viewBox="0 0 140 140" role="img" [attr.aria-label]="ariaLabel()">
        <circle cx="70" cy="70" [attr.r]="radius" class="track" />
        @for (arc of arcs(); track arc.segment.label) {
          <circle
            cx="70" cy="70" [attr.r]="radius" class="arc"
            [attr.stroke]="arc.segment.color"
            [attr.stroke-dasharray]="arc.length + ' ' + circumference"
            [attr.stroke-dashoffset]="-arc.offset"
          />
        }
        <text x="70" y="68" class="value">{{ centerValue() }}</text>
        <text x="70" y="88" class="label">{{ centerLabel() }}</text>
      </svg>
      <ul class="legend">
        @for (segment of segments(); track segment.label) {
          <li>
            <span class="dot" [style.background]="segment.color"></span>
            <span class="name">{{ segment.label }}</span>
            <span class="detail tabular">{{ segment.detail }}</span>
          </li>
        }
      </ul>
    </div>
  `,
  styles: `
    .donut { display: flex; align-items: center; gap: var(--s-6); flex-wrap: wrap; justify-content: center; }
    svg { width: 150px; height: 150px; flex: none; transform: rotate(-90deg); }
    .track { fill: none; stroke: var(--c-surface-3); stroke-width: 14; }
    .arc { fill: none; stroke-width: 14; stroke-linecap: round; animation: fade-in var(--t-slow) ease both; }
    text { transform: rotate(90deg); transform-origin: 70px 70px; text-anchor: middle; fill: var(--c-text); }
    .value { font-size: 26px; font-weight: 700; }
    .label { font-size: 11px; fill: var(--c-text-muted); }
    .legend { list-style: none; margin: 0; padding: 0; display: grid; gap: var(--s-3); min-width: 180px; flex: 1; }
    li { display: grid; grid-template-columns: auto 1fr auto; align-items: center; gap: var(--s-2); }
    .dot { width: 10px; height: 10px; border-radius: 3px; }
    .name { font-weight: var(--fw-medium); }
    .detail { color: var(--c-text-muted); font-size: var(--fs-sm); }
  `,
})
export class DonutChart {
  readonly segments = input.required<readonly DonutSegment[]>();
  readonly centerValue = input('');
  readonly centerLabel = input('');
  readonly ariaLabel = input('');

  protected readonly radius = RADIUS;
  protected readonly circumference = CIRCUMFERENCE;

  protected readonly arcs = computed(() => {
    const segments = this.segments();
    const total = segments.reduce((sum, s) => sum + s.value, 0) || 1;
    let offset = 0;
    return segments.map((segment) => {
      const full = (segment.value / total) * CIRCUMFERENCE;
      const arc = { segment, offset, length: Math.max(full - GAP, 0.01) };
      offset += full;
      return arc;
    });
  });
}
