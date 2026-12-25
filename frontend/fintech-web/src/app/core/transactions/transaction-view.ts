import { Transaction } from '../api/models';
import { localDayKey } from '../i18n/i18n';
import { MessageKey } from '../i18n/messages-en';

export type TransactionKind = 'deposit' | 'withdrawal' | 'sent' | 'received' | 'internal';
export type Flow = 'in' | 'out' | 'neutral';

export interface TransactionView {
  transaction: Transaction;
  kind: TransactionKind;
  flow: Flow;
  title: MessageKey;
  icon: string;
}

export interface DayGroup {
  /** Local calendar day, "YYYY-MM-DD". */
  day: string;
  items: TransactionView[];
}

const TITLES: Readonly<Record<TransactionKind, MessageKey>> = {
  deposit: 'tx.deposit',
  withdrawal: 'tx.withdrawal',
  sent: 'tx.sent',
  received: 'tx.received',
  internal: 'tx.internal',
};

const ICONS: Readonly<Record<TransactionKind, string>> = {
  deposit: 'deposit',
  withdrawal: 'withdraw',
  sent: 'sent',
  received: 'received',
  internal: 'transfer',
};

const FLOWS: Readonly<Record<TransactionKind, Flow>> = {
  deposit: 'in',
  withdrawal: 'out',
  sent: 'out',
  received: 'in',
  internal: 'neutral',
};

/**
 * What a transaction means for this user. A transfer between two of the user's own accounts is
 * "internal", unless the page looks at one account (perspective): then it is money in or out of that one.
 */
export function viewOf(
  transaction: Transaction,
  myAccountIds: ReadonlySet<string>,
  perspective?: string,
): TransactionView {
  const kind = kindOf(transaction, myAccountIds, perspective);
  return { transaction, kind, flow: FLOWS[kind], title: TITLES[kind], icon: ICONS[kind] };
}

function kindOf(t: Transaction, mine: ReadonlySet<string>, perspective?: string): TransactionKind {
  switch (t.type) {
    case 'Deposit':
      return 'deposit';
    case 'Withdrawal':
      return 'withdrawal';
    case 'Transfer': {
      if (perspective !== undefined) {
        return t.destinationAccountId === perspective ? 'received' : 'sent';
      }
      const fromMine = t.sourceAccountId !== null && mine.has(t.sourceAccountId);
      const toMine = t.destinationAccountId !== null && mine.has(t.destinationAccountId);
      if (fromMine && toMine) {
        return 'internal';
      }
      return toMine ? 'received' : 'sent';
    }
  }
}

/** Groups (newest first, as the API sends them) by the user's local day, keeping the order. */
export function groupByDay(views: readonly TransactionView[]): DayGroup[] {
  const groups: DayGroup[] = [];
  for (const view of views) {
    const day = localDayKey(view.transaction.createdAtUtc);
    const last = groups.at(-1);
    if (last?.day === day) {
      last.items.push(view);
    } else {
      groups.push({ day, items: [view] });
    }
  }
  return groups;
}
