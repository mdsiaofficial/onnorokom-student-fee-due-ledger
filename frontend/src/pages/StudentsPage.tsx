import React, { useEffect, useState } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { Search } from 'lucide-react';
import { useStudentsQuery } from '@/api/queries';
import { TableSkeleton } from '@/components/LoadingSkeleton';
import { Empty, PageContainer, QueryError, cardCls, inputCls, tdCls, thCls } from '@/components/ui';
import { useLang } from '@/hooks/useLang';
import { formatMoney } from '@/utils/formatters';

export const StudentsPage: React.FC = () => {
  const { t } = useTranslation();
  const lang = useLang();
  const [params, setParams] = useSearchParams();
  const urlSearch = params.get('search') ?? '';
  const [input, setInput] = useState(urlSearch);
  const query = useStudentsQuery(urlSearch);

  useEffect(() => {
    const id = setTimeout(() => {
      const v = input.trim();
      if (v !== urlSearch) setParams(v ? { search: v } : {}, { replace: true });
    }, 350);
    return () => clearTimeout(id);
  }, [input, urlSearch, setParams]);

  return (
    <PageContainer title={t('students.title')}>
      <div className="relative max-w-md">
        <Search className="pointer-events-none absolute left-3 top-2.5 h-4 w-4 text-slate-400" />
        <input
          type="search"
          aria-label={t('students.search')}
          placeholder={t('students.search')}
          className={`${inputCls} pl-9`}
          value={input}
          onChange={(e) => setInput(e.target.value)}
        />
      </div>
      <div className={`${cardCls} overflow-x-auto p-0`}>
        {query.isLoading && <TableSkeleton />}
        {query.isError && <div className="p-4"><QueryError error={query.error} onRetry={() => query.refetch()} /></div>}
        {query.data?.length === 0 && <Empty text={urlSearch ? t('students.noMatch') : t('students.empty')} />}
        {!!query.data?.length && (
          <table className="w-full">
            <thead>
              <tr>
                {['name', 'mobile', 'branch', 'program', 'totalPayable', 'totalPaid', 'due'].map((k) => (
                  <th key={k} className={thCls}>{t(`student.${k}`)}</th>
                ))}
                <th className={thCls}><span className="sr-only">{t('students.details')}</span></th>
              </tr>
            </thead>
            <tbody className="divide-y divide-slate-100">
              {query.data.map((s) => (
                <tr key={s.id}>
                  <td className={`${tdCls} font-medium`}>{s.name}</td>
                  <td className={tdCls}>{s.mobile}</td>
                  <td className={tdCls}>{s.branch.name}</td>
                  <td className={tdCls}>{s.program.name}</td>
                  <td className={tdCls}>{formatMoney(s.totalPayable, lang)}</td>
                  <td className={tdCls}>{formatMoney(s.totalPaid, lang)}</td>
                  <td className={`${tdCls} font-semibold ${s.due > 0 ? 'text-red-600' : 'text-emerald-700'}`}>
                    {formatMoney(s.due, lang)}
                  </td>
                  <td className={tdCls}>
                    <Link to={`/students/${s.id}`} className="text-emerald-700 underline">{t('students.details')}</Link>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
      </div>
    </PageContainer>
  );
};
