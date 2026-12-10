import React, { useState } from 'react';
import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { useCollectionsQuery } from '@/api/queries';
import { TableSkeleton } from '@/components/LoadingSkeleton';
import { ReportShell } from '@/components/ReportShell';
import { Empty, Field, QueryError, cardCls, inputCls, tdCls, thCls } from '@/components/ui';
import { useCurrentBranch } from '@/hooks/useCurrentBranch';
import { useLang } from '@/hooks/useLang';
import { formatDhakaDate, formatDhakaDateTime, formatMoney, todayInDhaka } from '@/utils/formatters';

export const CollectionsPage: React.FC = () => {
  const { t } = useTranslation();
  const lang = useLang();
  const { branch } = useCurrentBranch();
  const branchId = branch?.id ?? null;
  const [date, setDate] = useState(todayInDhaka());
  const query = useCollectionsQuery(branchId, date);
  const r = query.data;

  const stat = (label: string, value: string, cls = '') => (
    <div className="rounded-xl bg-slate-100 p-3 text-center">
      <dt className="text-xs text-slate-500">{label}</dt>
      <dd className={`text-lg font-bold ${cls}`}>{value}</dd>
    </div>
  );

  return (
    <ReportShell
      title={t('collections.title')}
      extra={
        <Field label={t('collections.date')} htmlFor="col-date">
          <input id="col-date" type="date" className={inputCls} value={date} max={todayInDhaka()} onChange={(e) => setDate(e.target.value)} />
        </Field>
      }
    >
      {!date && <p role="alert" className="text-sm text-red-600">{t('validation.dateInvalid')}</p>}
      {query.isLoading && <TableSkeleton rows={4} />}
      {query.isError && <QueryError error={query.error} onRetry={() => query.refetch()} />}
      {r && (
        <>
          <p className="text-sm text-slate-600">{r.branch.name} · {formatDhakaDate(r.date, lang)}</p>
          <dl className="grid grid-cols-1 gap-3 sm:grid-cols-3">
            {stat(`${t('collections.payments')} (${r.totals.paymentsCount})`, formatMoney(r.totals.paymentsTotal, lang), 'text-emerald-700')}
            {stat(`${t('collections.reversals')} (${r.totals.reversalsCount})`, formatMoney(r.totals.reversalsTotal, lang), 'text-red-600')}
            {stat(t('collections.net'), formatMoney(r.totals.netTotal, lang))}
          </dl>
          <section className={`${cardCls} overflow-x-auto`}>
            <h2 className="mb-3 text-lg font-semibold">{t('collections.payments')}</h2>
            {r.payments.length === 0 ? <Empty text={t('collections.noPayments')} /> : (
              <table className="w-full">
                <thead><tr>{['receiptNo', 'name', 'amount', 'receivedAt'].map((k) => <th key={k} className={thCls}>{t(`collections.col.${k}`)}</th>)}</tr></thead>
                <tbody className="divide-y divide-slate-100">
                  {r.payments.map((p) => (
                    <tr key={p.id}>
                      <td className={`${tdCls} font-mono`}>{p.receiptNo}</td>
                      <td className={tdCls}><Link className="text-emerald-700 underline" to={`/students/${p.studentId}`}>{p.studentName}</Link></td>
                      <td className={tdCls}>{formatMoney(p.amount, lang)}</td>
                      <td className={tdCls}>{formatDhakaDateTime(p.receivedAt, lang)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            )}
          </section>
          <section className={`${cardCls} overflow-x-auto`}>
            <h2 className="mb-3 text-lg font-semibold">{t('collections.reversals')}</h2>
            {r.reversals.length === 0 ? <Empty text={t('collections.noReversals')} /> : (
              <table className="w-full">
                <thead><tr>{['receiptNo', 'name', 'amount', 'reason', 'reversedAt', 'paymentReceivedAt'].map((k) => <th key={k} className={thCls}>{t(`collections.col.${k}`)}</th>)}</tr></thead>
                <tbody className="divide-y divide-slate-100">
                  {r.reversals.map((p) => (
                    <tr key={p.id}>
                      <td className={`${tdCls} font-mono`}>
                        {p.receiptNo ?? p.paymentReceiptNo}
                        <p className="text-xs font-normal">{t('reversal.reversesReceipt', { receiptNo: p.paymentReceiptNo })}</p>
                      </td>
                      <td className={tdCls}><Link className="text-emerald-700 underline" to={`/students/${p.studentId}`}>{p.studentName}</Link></td>
                      <td className={tdCls}>{formatMoney(p.amount, lang)}</td>
                      <td className={tdCls}>{p.reason}</td>
                      <td className={tdCls}>{formatDhakaDateTime(p.reversedAt, lang)}</td>
                      <td className={tdCls}>{formatDhakaDateTime(p.paymentReceivedAt, lang)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            )}
          </section>
        </>
      )}
    </ReportShell>
  );
};
