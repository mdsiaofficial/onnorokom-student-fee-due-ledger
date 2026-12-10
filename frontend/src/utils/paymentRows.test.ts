import { describe, expect, it } from 'vitest';
import { PaymentItem } from '@/api/types';
import { buildPaymentRows } from './paymentRows';

const branch = (name: string) => ({ id: name, name, code: 1, createdAt: '2026-01-01T00:00:00Z' });

const payment = (overrides: Partial<PaymentItem> = {}): PaymentItem => ({
  id: 'pay-1',
  receiptNo: 'R-1',
  amount: 3000,
  branch: branch('Main'),
  receivedAt: '2026-01-01T10:00:00Z',
  createdAt: '2026-01-01T10:00:00Z',
  reversal: null,
  ...overrides,
});

const reversal = (overrides: Partial<NonNullable<PaymentItem['reversal']>> = {}) => ({
  id: 'rev-1',
  receiptNo: 'R-2',
  reason: 'Duplicate payment',
  reversedAt: '2026-01-02T10:00:00Z',
  branch: branch('Reversing'),
  ...overrides,
});

describe('buildPaymentRows', () => {
  it('returns one payment row for a single unreversed payment', () => {
    const p = payment();
    const rows = buildPaymentRows([p]);
    expect(rows).toHaveLength(1);
    expect(rows[0]).toMatchObject({
      kind: 'payment',
      id: 'pay-1',
      receiptNo: 'R-1',
      amount: 3000,
      branchName: 'Main',
      at: '2026-01-01T10:00:00Z',
      payment: p,
    });
  });

  it('splits a reversed payment into reversal and payment rows, newest first', () => {
    const rows = buildPaymentRows([payment({ reversal: reversal() })]);
    expect(rows).toHaveLength(2);
    expect(rows[0]).toMatchObject({
      kind: 'reversal',
      id: 'rev-1',
      receiptNo: 'R-2',
      reversesReceiptNo: 'R-1',
      amount: -3000,
      branchName: 'Reversing',
      at: '2026-01-02T10:00:00Z',
      reason: 'Duplicate payment',
    });
    expect(rows[1]).toMatchObject({
      kind: 'payment',
      id: 'pay-1',
      receiptNo: 'R-1',
      amount: 3000,
      branchName: 'Main',
      at: '2026-01-01T10:00:00Z',
    });
  });

  it('interleaves a later reversal before newer payments', () => {
    const older = payment({
      id: 'pay-old',
      receiptNo: 'R-old',
      receivedAt: '2026-01-01T10:00:00Z',
      reversal: reversal({ reversedAt: '2026-01-10T10:00:00Z' }),
    });
    const newer = payment({
      id: 'pay-new',
      receiptNo: 'R-new',
      receivedAt: '2026-01-05T10:00:00Z',
      createdAt: '2026-01-05T10:00:00Z',
    });
    const rows = buildPaymentRows([older, newer]);
    expect(rows.map((r) => r.id)).toEqual(['rev-1', 'pay-new', 'pay-old']);
    expect(rows.map((r) => r.kind)).toEqual(['reversal', 'payment', 'payment']);
  });

  it('puts a reversal before its payment on equal timestamps', () => {
    const at = '2026-01-01T10:00:00Z';
    const rows = buildPaymentRows([payment({ reversal: reversal({ reversedAt: at }) })]);
    expect(rows.map((r) => r.kind)).toEqual(['reversal', 'payment']);
  });

  it('falls back to the payment receipt for a legacy reversal without its own receipt', () => {
    const rows = buildPaymentRows([payment({ reversal: reversal({ receiptNo: null }) })]);
    expect(rows[0]).toMatchObject({
      kind: 'reversal',
      receiptNo: 'R-1',
      reversesReceiptNo: 'R-1',
    });
  });

  it('returns [] for no payments', () => {
    expect(buildPaymentRows([])).toEqual([]);
  });
});
