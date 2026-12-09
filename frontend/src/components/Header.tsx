import React from 'react';
import { NavLink } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { Globe, GraduationCap } from 'lucide-react';
import { useLanguageStore } from '@/stores/languageStore';
import { useCurrentBranch } from '@/hooks/useCurrentBranch';
import { NoBranchNotice } from './ui';
import { formatBranchCode } from '@/utils/formatters';

const links = [
  ['/setup', 'setup'],
  ['/admission', 'admission'],
  ['/students', 'students'],
  ['/collections', 'collections'],
  ['/due-report', 'dueReport'],
] as const;

export const Header: React.FC = () => {
  const { t } = useTranslation();
  const { language, toggleLanguage } = useLanguageStore();
  const { branch, branches, query, setBranchId } = useCurrentBranch();

  return (
    <header className="sticky top-0 z-40 border-b border-slate-200 bg-white shadow-xs">
      <div className="mx-auto flex max-w-7xl flex-wrap items-center justify-between gap-3 px-4 py-3 sm:px-6 lg:px-8">
        <NavLink to="/students" className="flex items-center gap-2 text-lg font-bold text-slate-900">
          <span className="flex h-9 w-9 items-center justify-center rounded-xl bg-emerald-600 text-white">
            <GraduationCap className="h-5 w-5" />
          </span>
          {t('app.title')}
        </NavLink>

        <div className="flex items-center gap-2">
          <label htmlFor="branch-select" className="text-sm font-medium text-slate-600">
            {t('branch.label')}
          </label>
          <select
            id="branch-select"
            value={branch?.id ?? ''}
            onChange={(e) => setBranchId(e.target.value)}
            disabled={!branches?.length}
            className="rounded-lg border border-slate-300 bg-white px-2 py-1.5 text-sm"
          >
            {!branch && <option value="">{t('branch.select')}</option>}
            {branches?.map((b) => (
              <option key={b.id} value={b.id}>
                {b.name} ({formatBranchCode(b.code)})
              </option>
            ))}
          </select>
          <button
            type="button"
            onClick={toggleLanguage}
            className="flex items-center gap-1.5 rounded-xl border border-slate-300 px-3 py-1.5 text-xs font-semibold text-slate-700 hover:bg-slate-50"
            title={language === 'bn' ? t('app.switchToEn') : t('app.switchToBn')}
          >
            <Globe className="h-3.5 w-3.5" />
            {language === 'bn' ? 'English' : 'বাংলা'}
          </button>
        </div>
      </div>

      <nav aria-label={t('app.nav.label')} className="mx-auto flex max-w-7xl gap-1 overflow-x-auto px-4 pb-2 sm:px-6 lg:px-8">
        {links.map(([to, key]) => (
          <NavLink
            key={to}
            to={to}
            className={({ isActive }) =>
              `whitespace-nowrap rounded-xl px-3 py-1.5 text-sm font-medium transition ${
                isActive ? 'bg-emerald-50 font-semibold text-emerald-800' : 'text-slate-600 hover:bg-slate-100'
              }`
            }
          >
            {t(`app.nav.${key}`)}
          </NavLink>
        ))}
      </nav>

      {query.isError && (
        <div role="alert" className="bg-red-50 px-4 py-2 text-center text-sm text-red-800">
          {t('branch.loadFailed')}{' '}
          <button type="button" className="font-semibold underline" onClick={() => query.refetch()}>
            {t('common.retry')}
          </button>
        </div>
      )}
      {query.isSuccess && !branch && (
        <div className="px-4 pb-2 sm:px-6 lg:px-8">
          <NoBranchNotice />
        </div>
      )}
    </header>
  );
};
