import { Transaction } from '../api/models';
import { groupByDay, viewOf } from './transaction-view';

const A = 'account-a';
const B = 'account-b';
const OTHER = 'someone-else';

function tx(change: Partial<Transaction>): Transaction {
  return {
    id: 'id',
    type: 'Transfer',
    status: 'Completed',
    amount: 10,
    currency: 'EGP',
    sourceAccountId: null,
    destinationAccountId: null,
    failureReason: null,
    createdAtUtc: '2030-01-01T12:00:00Z',
    completedAtUtc: null,
    ...change,
  };
}

describe('viewOf', () => {
  const mine = new Set([A, B]);

  it('shows deposits as money in and withdrawals as money out', () => {
    expect(viewOf(tx({ type: 'Deposit', destinationAccountId: A }), mine).flow).toBe('in');
    expect(viewOf(tx({ type: 'Withdrawal', sourceAccountId: A }), mine).flow).toBe('out');
  });

  it('tells transfers sent, received and between own accounts apart', () => {
    expect(viewOf(tx({ sourceAccountId: A, destinationAccountId: OTHER }), mine)).toMatchObject({
      kind: 'sent',
      flow: 'out',
      title: 'tx.sent',
    });
    expect(viewOf(tx({ sourceAccountId: OTHER, destinationAccountId: A }), mine)).toMatchObject({
      kind: 'received',
      flow: 'in',
    });
    expect(viewOf(tx({ sourceAccountId: A, destinationAccountId: B }), mine)).toMatchObject({
      kind: 'internal',
      flow: 'neutral',
    });
  });

  it('on an account page, an own-account transfer is money in or out of that account', () => {
    const internal = tx({ sourceAccountId: A, destinationAccountId: B });

    expect(viewOf(internal, mine, A).flow).toBe('out');
    expect(viewOf(internal, mine, B).flow).toBe('in');
  });
});

describe('groupByDay', () => {
  it('groups by local day and keeps the newest-first order', () => {
    // Midday UTC is the same calendar day in every time zone from UTC-11 to UTC+11.
    const views = [
      tx({ id: '1', createdAtUtc: '2030-01-02T12:00:00Z' }),
      tx({ id: '2', createdAtUtc: '2030-01-02T11:00:00Z' }),
      tx({ id: '3', createdAtUtc: '2030-01-01T12:00:00Z' }),
    ].map((t) => viewOf(t, new Set()));

    const groups = groupByDay(views);

    expect(groups.map((g) => g.day)).toEqual(['2030-01-02', '2030-01-01']);
    expect(groups[0].items.map((v) => v.transaction.id)).toEqual(['1', '2']);
  });
});
