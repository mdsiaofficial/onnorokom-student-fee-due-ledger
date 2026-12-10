import React, { useRef, useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { CheckCircle2, Undo2 } from 'lucide-react';
import { useCreatePayment, useReversePayment, useStudentQuery } from '@/api/queries';
import { PaymentItem, PaymentResult, StudentDetail } from '@/api/types';
import { TableSkeleton } from '@/components/LoadingSkeleton';
import { Modal } from '@/components/Modal';
import { toast } from '@/components/ToastContainer';
import {
  Empty, Field, FormError, NoBranchNotice, PageContainer, QueryError, btnPrimary, btnSecondary, cardCls, inputCls, tdCls, thCls,
} from '@/components/ui';
import { useCurrentBranch } from '@/hooks/useCurrentBranch';
import { useLang } from '@/hooks/useLang';
import { dhakaInputToIso, formatBranchCode, formatDhakaDateTime, formatMoney, nowInDhakaInput } from '@/utils/formatters';
import { newIdempotencyKey } from '@/utils/idempotency';
import { buildPaymentRows } from '@/utils/paymentRows';

const PaymentForm: React.FC<{ student: StudentDetail }> = ({ student }) => {
  const { t } = useTranslation();
  const lang = useLang();
  const { branch } = useCurrentBranch();
  const pay = useCreatePayment(student.id);
  const busy = useRef(false);
  // One key per attempt: reused for retries of the same {branch, amount, time}, rotated when any of them changes.
  const attempt = useRef({ sig: '', key: newIdempotencyKey() });
  const [amount, setAmount] = useState('');
  const [receivedAt, setReceivedAt] = useState('');
  const [errors, setErrors] = useState<{ amount?: string; receivedAt?: string }>({});
  const [receipt, setReceipt] = useState<PaymentResult | null>(null);

  const due = student.totals.due;

  const submit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (busy.current || !branch) return;
    const errs: typeof errors = {};
    const amt = amount.trim();
    if (!/^\d+$/.test(amt) || Number(amt) < 1 || Number(amt) > 1_000_000_000) errs.amount = t('validation.amount');
    let iso: string | undefined;
    if (receivedAt) {
      const converted = dhakaInputToIso(receivedAt);
      if (!converted) errs.receivedAt = t('validation.dateInvalid');
      else if (receivedAt > nowInDhakaInput()) errs.receivedAt = t('validation.futureTime');
      else iso = converted;
    }
    setErrors(errs);
    if (errs.amount || errs.receivedAt) return;

    const sig = `${branch.id}|${amt}|${iso ?? ''}`;
    if (attempt.current.sig !== sig) attempt.current = { sig, key: newIdempotencyKey() };

    busy.current = true;
    try {
      const r = await pay.mutateAsync({
        body: { branchId: branch.id, amount: Number(amt), receivedAt: iso },
        key: attempt.current.key,
      });
      setReceipt(r);
      toast.success(t(r.replayed ? 'payment.replayed' : 'payment.success', { receiptNo: r.receiptNo }), 8000);
      setAmount('');
      setReceivedAt('');
      attempt.current = { sig: '', key: newIdempotencyKey() };
    } catch {
      /* shown via pay.error; input and key are kept so a retry is idempotent */
    } finally {
      busy.current = false;
    }
  };

  return (
    <section className={cardCls} aria-labelledby="pay-h">
      <h2 id="pay-h" className="mb-3 text-lg font-semibold">{t('payment.title')}</h2>
      {receipt && (
        <div role="status" className="mb-4 flex items-start gap-3 rounded-xl border-2 border-emerald-400 bg-emerald-50 p-4">
          <CheckCircle2 className="mt-1 h-6 w-6 shrink-0 text-emerald-600" />
          <div>
            <p className="text-sm text-emerald-900">{t(receipt.replayed ? 'payment.replayedLong' : 'payment.successLong')}</p>
            <p className="text-2xl font-bold tracking-wider text-emerald-800">{t('payment.receiptNo')}: <span className="font-mono">{receipt.receiptNo}</span></p>
            <p className="text-sm">{formatMoney(receipt.amount, lang)} · {formatDhakaDateTime(receipt.receivedAt, lang)}</p>
          </div>
        </div>
      )}
      {!branch && <NoBranchNotice />}
      {due === 0 ? (
        <p className="text-sm text-emerald-700">{t('payment.fullyPaid')}</p>
      ) : (
        <form onSubmit={submit} noValidate className="space-y-3">
          <p className="text-sm text-slate-600">{t('payment.branchInfo', { branch: branch?.name ?? '—' })}</p>
          <Field label={t('payment.amount')} htmlFor="pay-amount" error={errors.amount}>
            <input id="pay-amount" className={inputCls} inputMode="numeric" value={amount} onChange={(e) => { pay.reset(); setAmount(e.target.value); }} />
          </Field>
          <Field label={t('payment.receivedAt')} htmlFor="pay-time" error={errors.receivedAt}>
            <input id="pay-time" type="datetime-local" className={inputCls} value={receivedAt} max={nowInDhakaInput()} onChange={(e) => { pay.reset(); setReceivedAt(e.target.value); }} />
          </Field>
          <p className="-mt-2 text-xs text-slate-500">{t('payment.receivedAtHint')}</p>
          <FormError error={pay.error} />
          <button type="submit" className={btnPrimary} disabled={pay.isPending || !branch}>
            {pay.isPending ? t('common.saving') : t('payment.submit')}
          </button>
        </form>
      )}
    </section>
  );
};

const ReverseModal: React.FC<{ payment: PaymentItem; onClose: () => void; onStale: () => void }> = ({ payment, onClose, onStale }) => {
  const { t } = useTranslation();
  const lang = useLang();
  const reverse = useReversePayment();
  const busy = useRef(false);
  const [reason, setReason] = useState('');
  const [error, setError] = useState('');

  const submit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (busy.current) return;
    if (!reason.trim()) return setError(t('validation.reasonRequired'));
    setError('');
    busy.current = true;
    try {
      const r = await reverse.mutateAsync({ paymentId: payment.id, reason: reason.trim() });
      toast.success(t('reversal.success', { receiptNo: r.receiptNo }), 8000);
      onClose();
    } catch (err) {
      if ((err as { code?: string })?.code === 'ALREADY_REVERSED') {
        onStale();
        onClose();
      }
    } finally {
      busy.current = false;
    }
  };

  return (
    <Modal isOpen onClose={onClose} title={t('reversal.title', { receiptNo: payment.receiptNo })}>
      <form onSubmit={submit} noValidate className="space-y-3">
        <p className="text-sm">{formatMoney(payment.amount, lang)}</p>
        <Field label={t('reversal.reason')} htmlFor="rev-reason" error={error}>
          <textarea id="rev-reason" className={inputCls} rows={3} maxLength={500} value={reason} onChange={(e) => setReason(e.target.value)} />
        </Field>
        <FormError error={reverse.error} />
        <div className="flex justify-end gap-2">
          <button type="button" className={btnSecondary} onClick={onClose}>{t('common.cancel')}</button>
          <button type="submit" className={btnPrimary} disabled={reverse.isPending}>
            {reverse.isPending ? t('common.saving') : t('reversal.submit')}
          </button>
        </div>
      </form>
    </Modal>
  );
};

const PaymentsTable: React.FC<{ payments: PaymentItem[]; onReverse: (p: PaymentItem) => void }> = ({ payments, onReverse }) => {
  const { t } = useTranslation();
  const lang = useLang();
  if (!payments.length) return <Empty text={t('payment.none')} />;
  return (
    <div className="overflow-x-auto">
      <table className="w-full">
        <thead>
          <tr>
            {['receiptNo', 'amount', 'branch', 'receivedAt', 'status'].map((k) => <th key={k} className={thCls}>{t(`payment.${k}`)}</th>)}
            <th className={thCls}><span className="sr-only">{t('reversal.button')}</span></th>
          </tr>
        </thead>
        <tbody className="divide-y divide-slate-100">
          {buildPaymentRows(payments).map((row) => (
            <tr key={row.id}>
              <td className={`${tdCls} font-mono`}>{row.receiptNo}</td>
              <td className={`${tdCls} ${row.kind === 'reversal' ? 'text-red-700' : ''}`}>
                {row.kind === 'reversal' ? '−' : '+'}{formatMoney(Math.abs(row.amount), lang)}
              </td>
              <td className={tdCls}>{row.branchName}</td>
              <td className={tdCls}>{formatDhakaDateTime(row.at, lang)}</td>
              <td className={tdCls}>
                {row.kind === 'reversal' ? (
                  <div>
                    <span className="rounded-full border border-red-200 bg-red-50 px-2 py-0.5 text-xs font-semibold text-red-700">{t('payment.reversed')}</span>
                    <p className="mt-1 text-xs">{t('reversal.reversesReceipt', { receiptNo: row.reversesReceiptNo })}</p>
                    <p className="mt-1 text-xs">{t('reversal.reasonLabel')}: {row.reason}</p>
                  </div>
                ) : !row.payment.reversal ? (
                  <span className="rounded-full border border-emerald-200 bg-emerald-50 px-2 py-0.5 text-xs font-semibold text-emerald-700">{t('payment.valid')}</span>
                ) : null}
              </td>
              <td className={tdCls}>
                {row.kind === 'payment' && !row.payment.reversal && (
                  <button type="button" className={btnSecondary} onClick={() => onReverse(row.payment)}>
                    <Undo2 className="h-4 w-4" /> {t('reversal.button')}
                  </button>
                )}
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
};

export const StudentDetailPage: React.FC = () => {
  const { t } = useTranslation();
  const lang = useLang();
  const { id = '' } = useParams();
  const query = useStudentQuery(id);
  const [reversing, setReversing] = useState<PaymentItem | null>(null);
  const s = query.data;

  return (
    <PageContainer title={t('student.title')}>
      <Link to="/students" className="text-sm text-emerald-700 underline">← {t('students.title')}</Link>
      {query.isLoading && <TableSkeleton rows={4} />}
      {query.isError && <QueryError error={query.error} onRetry={() => query.refetch()} />}
      {s && (
        <>
          <section className={cardCls}>
            <h2 className="text-xl font-bold">{s.name}</h2>
            <p className="mb-4 text-sm text-slate-600">{s.mobile} · {s.program.name} · {s.branch.name} ({formatBranchCode(s.branch.code)}) · {formatDhakaDateTime(s.createdAt, lang)}</p>
            <table className="mb-4 w-full">
              <thead>
                <tr>{['course', 'fee', 'discount', 'payable'].map((k) => <th key={k} className={thCls}>{t(`student.${k}`)}</th>)}</tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {s.courses.map((c) => (
                  <tr key={c.courseId}>
                    <td className={tdCls}>{c.name}</td>
                    <td className={tdCls}>{formatMoney(c.fee, lang)}</td>
                    <td className={tdCls}>{formatMoney(c.discountShare, lang)}</td>
                    <td className={tdCls}>{formatMoney(c.payable, lang)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
            <dl className="grid grid-cols-3 gap-3 text-center">
              <div className="rounded-xl bg-slate-100 p-3"><dt className="text-xs text-slate-500">{t('student.totalPayable')}</dt><dd className="text-lg font-bold">{formatMoney(s.totals.totalPayable, lang)}</dd></div>
              <div className="rounded-xl bg-emerald-50 p-3"><dt className="text-xs text-slate-500">{t('student.totalPaid')}</dt><dd className="text-lg font-bold text-emerald-700">{formatMoney(s.totals.totalPaid, lang)}</dd></div>
              <div className={`rounded-xl p-3 ${s.totals.due > 0 ? 'bg-red-50' : 'bg-emerald-50'}`}><dt className="text-xs text-slate-500">{t('student.due')}</dt><dd className={`text-lg font-bold ${s.totals.due > 0 ? 'text-red-600' : 'text-emerald-700'}`}>{formatMoney(s.totals.due, lang)}</dd></div>
            </dl>
          </section>
          <PaymentForm key={s.id} student={s} />
          <section className={cardCls}>
            <h2 className="mb-3 text-lg font-semibold">{t('payment.history')}</h2>
            <PaymentsTable payments={s.payments} onReverse={setReversing} />
          </section>
        </>
      )}
      {reversing && <ReverseModal payment={reversing} onClose={() => setReversing(null)} onStale={() => query.refetch()} />}
    </PageContainer>
  );
};
