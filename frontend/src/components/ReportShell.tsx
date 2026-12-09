import React, { useState } from 'react';
import { NavLink } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { useCurrentBranch } from '@/hooks/useCurrentBranch';
import { NoBranchNotice, PageContainer, Field, inputCls } from './ui';

/** Report branch defaults to the header branch but can be changed locally. */
export const useReportBranch = () => {
  const { branch, branches } = useCurrentBranch();
  const [override, setOverride] = useState<string | null>(null);
  const id = override && branches?.some((b) => b.id === override) ? override : branch?.id ?? null;
  return { branchId: id, branches, setOverride };
};

export const ReportShell: React.FC<{
  title: string;
  branchId: string | null;
  branches: { id: string; name: string }[] | undefined;
  onBranch: (id: string) => void;
  extra?: React.ReactNode;
  children: React.ReactNode;
}> = ({ title, branchId, branches, onBranch, extra, children }) => {
  const { t } = useTranslation();
  const tab = ({ isActive }: { isActive: boolean }) =>
    `rounded-lg px-3 py-1.5 text-sm font-medium ${isActive ? 'bg-emerald-600 text-white' : 'bg-white text-slate-700 border border-slate-300'}`;
  return (
    <PageContainer title={title}>
      <div className="flex gap-2">
        <NavLink to="/collections" className={tab}>{t('app.nav.collections')}</NavLink>
        <NavLink to="/due-report" className={tab}>{t('app.nav.dueReport')}</NavLink>
      </div>
      <div className="flex flex-wrap items-end gap-4">
        <Field label={t('branch.label')} htmlFor="report-branch">
          <select id="report-branch" className={inputCls} value={branchId ?? ''} onChange={(e) => onBranch(e.target.value)}>
            {!branchId && <option value="">{t('branch.select')}</option>}
            {branches?.map((b) => <option key={b.id} value={b.id}>{b.name}</option>)}
          </select>
        </Field>
        {extra}
      </div>
      {!branchId && <NoBranchNotice />}
      {children}
    </PageContainer>
  );
};
