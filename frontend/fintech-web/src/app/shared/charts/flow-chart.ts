import { Component, computed, inject, input, signal } from '@angular/core';
import { TransactionSummary } from '../../core/api/models';
import { I18n, TranslatePipe } from '../../core/i18n/i18n';
import { MoneyPipe } from '../../core/money/money-pipe';

interface Day {
  date: string;
  moneyIn: number;
  moneyOut: number;
}

interface Bar {
  day: Day;
  x: number;
  inHeight: number;
  outHeight: number;
}

const WIDTH = 640;
const HEIGHT = 220;
const TOP = 8;
const AXIS = 24;
const BASELINE = TOP + (HEIGHT - TOP - AXIS) / 2;
const HALF = (HEIGHT - TOP - AXIS) / 2;

/**
 * Money in (up, green) and out (down, red) per day, as plain SVG: no chart library, so it is small,
 * uses the theme colors and mirrors in right-to-left. The numbers only set bar heights; amounts shown
 * come from the API. Keyboard: focus the chart and use the arrow keys. Screen readers get a table.
 */
@Component({
  selector: 'app-flow-chart',
  imports: [MoneyPipe, TranslatePipe],
  template: `
    @if (hasData()) {
      <div class="chart">
        <svg
          [attr.viewBox]="'0 0 ' + width + ' ' + height"
          preserveAspectRatio="none"
          role="img"
          tabindex="0"
          [attr.aria-label]="description()"
          (keydown)="onKey($event)"
          (mouseleave)="active.set(null)"
          (blur)="active.set(null)"
        >
          <line [attr.x1]="0" [attr.x2]="width" [attr.y1]="baseline" [attr.y2]="baseline" class="base" />
          @for (bar of bars(); track bar.day.date; let i = $index) {
            <g [class.dim]="active() !== null && active() !== i" (mouseenter)="active.set(i)">
              <rect [attr.x]="bar.x" [attr.y]="top" [attr.width]="slot()" [attr.height]="height - top - axis" class="hit" />
              @if (bar.inHeight > 0) {
                <rect
                  [attr.x]="bar.x + slot() * 0.2" [attr.y]="baseline - bar.inHeight"
                  [attr.width]="slot() * 0.6" [attr.height]="bar.inHeight" rx="2" class="in"
                />
              }
              @if (bar.outHeight > 0) {
                <rect
                  [attr.x]="bar.x + slot() * 0.2" [attr.y]="baseline"
                  [attr.width]="slot() * 0.6" [attr.height]="bar.outHeight" rx="2" class="out"
                />
              }
            </g>
          }
        </svg>
        <div class="axis" aria-hidden="true">
          @for (label of labels(); track label.date) {
            <span [style.inset-inline-start.%]="label.at">{{ i18n.day(label.date, 'short') }}</span>
          }
        </div>
        @if (activeBar(); as bar) {
          <div class="tip" [style.inset-inline-start.%]="bar.at" aria-hidden="true">
            <strong>{{ i18n.day(bar.day.date) }}</strong>
            <span class="in-text">{{ bar.day.moneyIn | money: currency() : 'in' }}</span>
            <span class="out-text">{{ bar.day.moneyOut | money: currency() : 'out' }}</span>
          </div>
        }
        <p class="sr-only" aria-live="polite">
          @if (activeBar(); as bar) {
            {{ i18n.day(bar.day.date) }}: {{ 'chart.in' | t }} {{ bar.day.moneyIn | money: currency() }},
            {{ 'chart.out' | t }} {{ bar.day.moneyOut | money: currency() }}
          }
        </p>
        <!-- A table does not shrink to 1px, so the wrapper hides it (else it widens a phone layout). -->
        <div class="sr-only">
          <table>
            <caption>{{ description() }}</caption>
            <tr><th>{{ 'transfer.date' | t }}</th><th>{{ 'chart.in' | t }}</th><th>{{ 'chart.out' | t }}</th></tr>
            @for (day of activeDays(); track day.date) {
              <tr>
                <td>{{ i18n.day(day.date) }}</td>
                <td>{{ day.moneyIn | money: currency() }}</td>
                <td>{{ day.moneyOut | money: currency() }}</td>
              </tr>
            }
          </table>
        </div>
      </div>
    } @else {
      <p class="empty">{{ 'chart.empty' | t }}</p>
    }
  `,
  styles: `
    :host { display: block; }
    .chart { position: relative; padding-bottom: 22px; }
    svg { display: block; width: 100%; height: 200px; overflow: visible; border-radius: var(--r-sm); }
    .base { stroke: var(--c-border-strong); stroke-width: 1; vector-effect: non-scaling-stroke; }
    .hit { fill: transparent; }
    .in { fill: var(--c-success); }
    .out { fill: var(--c-danger); }
    g { transition: opacity var(--t-fast) ease; }
    g.dim { opacity: 0.35; }
    .axis { position: absolute; inset-inline: 0; bottom: 0; height: 18px; }
    .axis span {
      position: absolute; transform: translateX(-50%); font-size: var(--fs-xs);
      color: var(--c-text-subtle); white-space: nowrap;
    }
    :host-context([dir='rtl']) .axis span, :host-context([dir='rtl']) .tip { transform: translateX(50%); }
    .tip {
      position: absolute; top: 0; transform: translateX(-50%); z-index: 2; pointer-events: none;
      display: flex; flex-direction: column; gap: 2px; padding: var(--s-2) var(--s-3);
      background: var(--c-surface); border: 1px solid var(--c-border); border-radius: var(--r-md);
      box-shadow: var(--sh-md); font-size: var(--fs-sm); white-space: nowrap;
    }
    .in-text { color: var(--c-success); font-variant-numeric: tabular-nums; }
    .out-text { color: var(--c-danger); font-variant-numeric: tabular-nums; }
    .empty { margin: 0; padding: var(--s-10) var(--s-4); text-align: center; color: var(--c-text-muted); }
  `,
})
export class FlowChart {
  readonly summary = input.required<TransactionSummary>();
  readonly currency = input.required<string>();

  protected readonly i18n = inject(I18n);
  protected readonly width = WIDTH;
  protected readonly height = HEIGHT;
  protected readonly top = TOP;
  protected readonly axis = AXIS;
  protected readonly baseline = BASELINE;
  protected readonly active = signal<number | null>(null);

  /** Every day of the period, with zero where nothing moved. */
  private readonly days = computed<Day[]>(() => {
    const summary = this.summary();
    const byDate = new Map(
      summary.days.filter((d) => d.currency === this.currency()).map((d) => [d.date, d] as const),
    );
    const days: Day[] = [];
    for (let date = summary.from; date <= summary.to; date = nextDay(date)) {
      const found = byDate.get(date);
      days.push({ date, moneyIn: found?.moneyIn ?? 0, moneyOut: found?.moneyOut ?? 0 });
    }
    return days;
  });

  protected readonly activeDays = computed(() => this.days().filter((d) => d.moneyIn > 0 || d.moneyOut > 0));
  protected readonly hasData = computed(() => this.activeDays().length > 0);
  protected readonly slot = computed(() => WIDTH / Math.max(this.days().length, 1));

  protected readonly bars = computed<Bar[]>(() => {
    const days = this.days();
    const max = Math.max(...days.map((d) => Math.max(d.moneyIn, d.moneyOut)), 1);
    const rtl = this.i18n.dir() === 'rtl';
    return days.map((day, i) => ({
      day,
      x: (rtl ? days.length - 1 - i : i) * this.slot(),
      inHeight: (day.moneyIn / max) * HALF,
      outHeight: (day.moneyOut / max) * HALF,
    }));
  });

  /** About five dates under the chart. */
  protected readonly labels = computed(() => {
    const days = this.days();
    const step = Math.max(1, Math.ceil(days.length / 5));
    return days
      .map((day, i) => ({ date: day.date, at: ((i + 0.5) / days.length) * 100 }))
      .filter((_, i) => i % step === 0 || i === days.length - 1);
  });

  protected readonly activeBar = computed(() => {
    const index = this.active();
    const days = this.days();
    return index === null ? null : { day: days[index], at: ((index + 0.5) / days.length) * 100 };
  });

  protected readonly description = computed(() => {
    const summary = this.summary();
    return this.i18n.t('chart.description', {
      from: this.i18n.day(summary.from),
      to: this.i18n.day(summary.to),
      currency: this.currency(),
    });
  });

  /** Arrow keys move through the days, in the reading direction. */
  protected onKey(event: KeyboardEvent): void {
    const count = this.days().length;
    const forward = this.i18n.dir() === 'rtl' ? 'ArrowLeft' : 'ArrowRight';
    const backward = this.i18n.dir() === 'rtl' ? 'ArrowRight' : 'ArrowLeft';
    const current = this.active() ?? count;
    if (event.key === forward) {
      this.active.set(Math.min(count - 1, current === count ? 0 : current + 1));
    } else if (event.key === backward) {
      this.active.set(Math.max(0, current - 1));
    } else {
      return;
    }
    event.preventDefault();
  }
}

function nextDay(isoDay: string): string {
  const date = new Date(`${isoDay}T00:00:00Z`);
  date.setUTCDate(date.getUTCDate() + 1);
  return date.toISOString().slice(0, 10);
}
