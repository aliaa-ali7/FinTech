import { Component, computed, inject, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { Transaction } from '../core/api/models';
import { I18n, TranslatePipe } from '../core/i18n/i18n';
import { MoneyPipe, shortReference } from '../core/money/money-pipe';
import { DayGroup, TransactionView, groupByDay, viewOf } from '../core/transactions/transaction-view';
import { StatusBadge } from './status-badge';

/**
 * Transactions as rows: icon and color by direction (green in, red out), relative time, reference and
 * status. Grouped by day for history pages. Shows skeleton rows while transactions is null.
 */
@Component({
  selector: 'app-transaction-list',
  imports: [MatIconModule, MoneyPipe, StatusBadge, TranslatePipe],
  template: `
    @if (groups(); as list) {
      @for (group of list; track group.day) {
        @if (grouped()) {
          <h3 class="day">{{ i18n.dayHeading(group.day) }}</h3>
        }
        <ul class="rows stagger">
          @for (view of group.items; track view.transaction.id; let i = $index) {
            <li class="row" [style.--i]="i">
              <span class="icon-bubble" [class]="'icon-bubble ' + view.flow">
                <mat-icon [svgIcon]="view.icon" />
              </span>
              <div class="what">
                <span class="title">{{ view.title | t }}</span>
                <span class="sub">
                  {{ grouped() ? i18n.dateTime(view.transaction.createdAtUtc, 'time') : i18n.relative(view.transaction.createdAtUtc) }}
                  · <span class="ltr">{{ reference(view) }}</span>
                </span>
                @if (view.transaction.status === 'Failed' && view.transaction.failureReason) {
                  <span class="reason">{{ view.transaction.failureReason }}</span>
                }
              </div>
              <div class="end">
                <span
                  class="amount"
                  [class.in]="view.flow === 'in' && view.transaction.status !== 'Failed'"
                  [class.out]="view.flow === 'out' && view.transaction.status !== 'Failed'"
                  [class.failed]="view.transaction.status === 'Failed'"
                >
                  {{ view.transaction.amount | money: view.transaction.currency : sign(view) }}
                </span>
                @if (view.transaction.status !== 'Completed') {
                  <app-status-badge [status]="view.transaction.status" />
                }
              </div>
            </li>
          }
        </ul>
      }
    } @else {
      <ul class="rows" [attr.aria-label]="'common.loading' | t" aria-busy="true">
        @for (i of skeletons(); track i) {
          <li class="row">
            <span class="skeleton" style="width: 40px; height: 40px; border-radius: 12px"></span>
            <div class="what">
              <span class="skeleton" style="width: 45%; height: 14px"></span>
              <span class="skeleton" style="width: 30%; height: 12px; margin-top: 6px"></span>
            </div>
            <span class="skeleton" style="width: 72px; height: 16px"></span>
          </li>
        }
      </ul>
    }
  `,
  styles: `
    :host { display: block; }
    .rows { list-style: none; margin: 0; padding: 0; }
    .row {
      display: flex;
      align-items: center;
      gap: var(--s-3);
      padding: var(--s-3) var(--s-2);
      border-radius: var(--r-md);
      transition: background-color var(--t-fast) ease;
    }
    .row:hover { background: var(--c-surface-2); }
    .what { display: flex; flex-direction: column; min-width: 0; flex: 1; }
    .title { font-weight: var(--fw-semibold); }
    .sub { font-size: var(--fs-sm); color: var(--c-text-muted); white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
    .reason { font-size: var(--fs-xs); color: var(--c-danger); }
    .end { display: flex; flex-direction: column; align-items: flex-end; gap: var(--s-1); }
    .day {
      margin: var(--s-4) var(--s-2) var(--s-1);
      font-size: var(--fs-xs);
      font-weight: var(--fw-semibold);
      letter-spacing: 0.06em;
      text-transform: uppercase;
      color: var(--c-text-subtle);
    }
    :host-context([dir='rtl']) .day { letter-spacing: 0; }
    .day:first-child { margin-top: 0; }
  `,
})
export class TransactionList {
  /** Null while loading. */
  readonly transactions = input<readonly Transaction[] | null>(null);
  /** Ids of the user's accounts, to tell transfers received from transfers sent. */
  readonly myAccountIds = input<ReadonlySet<string>>(new Set());
  /** On an account page: in or out of this account. */
  readonly perspective = input<string>();
  readonly grouped = input(false);
  readonly skeletonRows = input(5);

  protected readonly i18n = inject(I18n);

  protected readonly skeletons = computed(() => Array.from({ length: this.skeletonRows() }, (_, i) => i));
  protected readonly groups = computed<DayGroup[] | null>(() => {
    const transactions = this.transactions();
    if (transactions === null) {
      return null;
    }
    const views = transactions.map((t) => viewOf(t, this.myAccountIds(), this.perspective()));
    return this.grouped() ? groupByDay(views) : [{ day: 'all', items: views }];
  });

  protected reference(view: TransactionView): string {
    return this.i18n.t('tx.reference', { reference: shortReference(view.transaction.id) });
  }

  protected sign(view: TransactionView): 'in' | 'out' | undefined {
    return view.flow === 'neutral' ? undefined : view.flow;
  }
}
