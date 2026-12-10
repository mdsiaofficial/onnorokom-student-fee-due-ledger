import React from 'react';
import { NavLink } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { useCurrentBranch } from '@/hooks/useCurrentBranch';
import { NoBranchNotice, PageContainer } from './ui';

export const ReportShell: React.FC<{
  title: string;
  extra?: React.ReactNode;
  children: React.ReactNode;
}> = ({ title, extra, children }) => {
  const { t } = useTranslation();
  const { branch, query } = useCurrentBranch();
  const tab = ({ isActive }: { isActive: boolean }) =>
    `rounded-lg px-3 py-1.5 text-sm font-medium ${isActive ? 'bg-emerald-600 text-white' : 'bg-white text-slate-700 border border-slate-300'}`;
  return (
    <PageContainer title={title}>
      <div className="flex gap-2">
        <NavLink to="/collections" className={tab}>{t('app.nav.collections')}</NavLink>
        <NavLink to="/due-report" className={tab}>{t('app.nav.dueReport')}</NavLink>
      </div>
      {extra && <div className="flex flex-wrap items-end gap-4">{extra}</div>}
      {query.isSuccess && !branch && <NoBranchNotice />}
      {children}
    </PageContainer>
  );
};
