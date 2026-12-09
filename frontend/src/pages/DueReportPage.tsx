import React from 'react';
import { useTranslation } from 'react-i18next';
import { useDueReportQuery } from '@/api/queries';
import { TableSkeleton } from '@/components/LoadingSkeleton';
import { ReportShell, useReportBranch } from '@/components/ReportShell';
import { Empty, QueryError, cardCls, tdCls, thCls } from '@/components/ui';
import { useLang } from '@/hooks/useLang';
import { formatMoney, formatNumber } from '@/utils/formatters';

export const DueReportPage: React.FC = () => {
  const { t } = useTranslation();
  const lang = useLang();
  const { branchId, branches, setOverride } = useReportBranch();
  const query = useDueReportQuery(branchId);
  const r = query.data;

  return (
    <ReportShell title={t('dueReport.title')} branchId={branchId} branches={branches} onBranch={setOverride}>
      {query.isLoading && <TableSkeleton rows={4} />}
      {query.isError && <QueryError error={query.error} onRetry={() => query.refetch()} />}
      {r && (
        <section className={`${cardCls} overflow-x-auto`}>
          {r.programs.length === 0 ? <Empty text={t('dueReport.empty')} /> : (
            <table className="w-full">
              <thead><tr>{['program', 'students', 'totalPayable', 'totalPaid', 'totalDue'].map((k) => <th key={k} className={thCls}>{t(`dueReport.${k}`)}</th>)}</tr></thead>
              <tbody className="divide-y divide-slate-100">
                {r.programs.map((p) => (
                  <tr key={p.programId}>
                    <td className={tdCls}>{p.programName}</td>
                    <td className={tdCls}>{formatNumber(p.studentCount, lang)}</td>
                    <td className={tdCls}>{formatMoney(p.totalPayable, lang)}</td>
                    <td className={tdCls}>{formatMoney(p.totalPaid, lang)}</td>
                    <td className={`${tdCls} font-semibold text-red-600`}>{formatMoney(p.totalDue, lang)}</td>
                  </tr>
                ))}
              </tbody>
              <tfoot>
                <tr className="border-t-2 border-slate-300 font-bold">
                  <td className={tdCls}>{t('dueReport.grandTotal')}</td>
                  <td className={tdCls}>{formatNumber(r.totals.studentCount, lang)}</td>
                  <td className={tdCls}>{formatMoney(r.totals.totalPayable, lang)}</td>
                  <td className={tdCls}>{formatMoney(r.totals.totalPaid, lang)}</td>
                  <td className={`${tdCls} text-red-600`}>{formatMoney(r.totals.totalDue, lang)}</td>
                </tr>
              </tfoot>
            </table>
          )}
        </section>
      )}
    </ReportShell>
  );
};
