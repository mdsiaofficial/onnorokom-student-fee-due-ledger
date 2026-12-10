import { PaymentItem } from '@/api/types';

export type PaymentRow =
  | {
      kind: 'payment';
      id: string;
      receiptNo: string;
      amount: number;
      branchName: string;
      at: string;
      payment: PaymentItem;
    }
  | {
      kind: 'reversal';
      id: string;
      receiptNo: string;
      reversesReceiptNo: string;
      amount: number;
      branchName: string;
      at: string;
      reason: string;
      payment: PaymentItem;
    };

export const buildPaymentRows = (payments: PaymentItem[]): PaymentRow[] =>
  payments
    .flatMap<PaymentRow>((p) => [
      {
        kind: 'payment',
        id: p.id,
        receiptNo: p.receiptNo,
        amount: p.amount,
        branchName: p.branch.name,
        at: p.receivedAt,
        payment: p,
      },
      ...(p.reversal
        ? [
            {
              kind: 'reversal' as const,
              id: p.reversal.id,
              receiptNo: p.reversal.receiptNo ?? p.receiptNo,
              reversesReceiptNo: p.receiptNo,
              amount: -p.amount,
              branchName: p.reversal.branch.name,
              at: p.reversal.reversedAt,
              reason: p.reversal.reason,
              payment: p,
            },
          ]
        : []),
    ])
    .sort((a, b) => {
      const diff = Date.parse(b.at) - Date.parse(a.at);
      if (diff !== 0) return diff;
      return a.kind !== b.kind ? (a.kind === 'reversal' ? -1 : 1) : 0;
    });
