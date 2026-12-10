import React, { useEffect, useRef, useState } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { useProgramsQuery, useStudentsQuery } from '@/api/queries';
import { TableSkeleton } from '@/components/LoadingSkeleton';
import { Empty, Field, PageContainer, QueryError, cardCls, inputCls, tdCls, thCls } from '@/components/ui';
import { useCurrentBranch } from '@/hooks/useCurrentBranch';
import { useLang } from '@/hooks/useLang';
import { getErrorMessage } from '@/utils/errors';
import { formatMoney } from '@/utils/formatters';

export const StudentsPage: React.FC = () => {
  const { t } = useTranslation();
  const lang = useLang();
  const [params, setParams] = useSearchParams();
  const urlName = params.get('name') ?? '';
  const urlMobile = params.get('mobile') ?? '';
  const urlProgramId = params.get('programId') ?? '';
  const [nameInput, setNameInput] = useState(urlName);
  const [mobileInput, setMobileInput] = useState(urlMobile);
  const committed = useRef({ name: urlName, mobile: urlMobile });
  const { branch, query: branchesQuery } = useCurrentBranch();
  const query = useStudentsQuery({
    name: urlName,
    mobile: urlMobile,
    branchId: branch?.id ?? '',
    programId: urlProgramId,
  });
  const programsQuery = useProgramsQuery();
  const hasFilter = !!(urlName.trim() || urlMobile.trim() || urlProgramId);

  const patchParams = (patch: Record<string, string>) =>
    setParams(
      (prev) => {
        const next = new URLSearchParams(prev);
        for (const [key, value] of Object.entries(patch)) {
          if (value) next.set(key, value);
          else next.delete(key);
        }
        return next;
      },
      { replace: true }
    );

  // Sync from the URL only on external changes (not our own debounce commits,
  // which update `committed` first), so untrimmed in-progress typing survives.
  useEffect(() => {
    if (urlName !== committed.current.name) {
      committed.current.name = urlName;
      setNameInput(urlName);
    }
    if (urlMobile !== committed.current.mobile) {
      committed.current.mobile = urlMobile;
      setMobileInput(urlMobile);
    }
  }, [urlName, urlMobile]);

  useEffect(() => {
    const id = setTimeout(() => {
      const name = nameInput.trim();
      const mobile = mobileInput.trim();
      if (name !== urlName || mobile !== urlMobile) {
        committed.current = { name, mobile };
        patchParams({ name, mobile });
      }
    }, 350);
    return () => clearTimeout(id);
  }, [nameInput, mobileInput, urlName, urlMobile, setParams]);

  return (
    <PageContainer title={t('students.title')}>
      <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
        <Field label={t('student.name')} htmlFor="f-name">
          <input
            id="f-name"
            type="text"
            className={inputCls}
            value={nameInput}
            onChange={(e) => setNameInput(e.target.value)}
          />
        </Field>
        <Field label={t('student.mobile')} htmlFor="f-mobile">
          <input
            id="f-mobile"
            type="text"
            className={inputCls}
            value={mobileInput}
            onChange={(e) => setMobileInput(e.target.value)}
          />
        </Field>
        <Field
          label={t('student.program')}
          htmlFor="f-program"
          error={programsQuery.isError ? getErrorMessage(programsQuery.error) : undefined}
        >
          <select
            id="f-program"
            className={inputCls}
            disabled={programsQuery.isError}
            value={urlProgramId}
            onChange={(e) => patchParams({ programId: e.target.value })}
          >
            <option value="">{t('students.allPrograms')}</option>
            {programsQuery.data?.map((p) => (
              <option key={p.id} value={p.id}>{p.name}</option>
            ))}
          </select>
        </Field>
      </div>
      <div className={`${cardCls} overflow-x-auto p-0`}>
        {branchesQuery.isLoading && <TableSkeleton />}
        {query.isLoading && <TableSkeleton />}
        {query.isError && <div className="p-4"><QueryError error={query.error} onRetry={() => query.refetch()} /></div>}
        {query.data?.length === 0 && <Empty text={hasFilter ? t('students.noMatch') : t('students.empty')} />}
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
