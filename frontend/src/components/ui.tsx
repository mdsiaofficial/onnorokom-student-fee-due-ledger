import React from 'react';
import { useTranslation } from 'react-i18next';
import { AlertCircle, RefreshCw } from 'lucide-react';
import { getErrorMessage, isNetworkError } from '@/utils/errors';

export const inputCls =
  'w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm focus:border-emerald-500 focus:outline-hidden focus:ring-2 focus:ring-emerald-200 disabled:bg-slate-100';
export const btnPrimary =
  'inline-flex items-center justify-center gap-2 rounded-xl bg-emerald-600 px-4 py-2 text-sm font-semibold text-white shadow-xs transition hover:bg-emerald-700 disabled:cursor-not-allowed disabled:opacity-50';
export const btnSecondary =
  'inline-flex items-center justify-center gap-2 rounded-xl border border-slate-300 bg-white px-3 py-2 text-sm font-medium text-slate-700 transition hover:bg-slate-50 disabled:cursor-not-allowed disabled:opacity-50';
export const cardCls = 'rounded-2xl border border-slate-200 bg-white p-5 shadow-xs';
export const thCls = 'px-3 py-2 text-left text-xs font-semibold uppercase tracking-wide text-slate-500';
export const tdCls = 'px-3 py-2 text-sm';

export const PageContainer: React.FC<{ title: string; children: React.ReactNode }> = ({
  title,
  children,
}) => (
  <div className="mx-auto max-w-7xl space-y-6 px-4 py-6 sm:px-6 lg:px-8">
    <h1 className="text-2xl font-bold text-slate-900">{title}</h1>
    {children}
  </div>
);

export const Field: React.FC<{
  label: string;
  error?: string;
  htmlFor: string;
  children: React.ReactNode;
}> = ({ label, error, htmlFor, children }) => (
  <div>
    <label htmlFor={htmlFor} className="mb-1 block text-sm font-medium text-slate-700">
      {label}
    </label>
    {error && React.isValidElement<React.HTMLAttributes<HTMLElement>>(children)
      ? React.cloneElement(children, { 'aria-invalid': true, 'aria-describedby': `${htmlFor}-err` })
      : children}
    {error && (
      <p id={`${htmlFor}-err`} role="alert" className="mt-1 text-xs text-red-600">
        {error}
      </p>
    )}
  </div>
);

/** Inline error from a failed action (form submit, mutation). */
export const FormError: React.FC<{ error: unknown }> = ({ error }) =>
  error ? (
    <div role="alert" className="flex items-start gap-2 rounded-lg border border-red-200 bg-red-50 p-3 text-sm text-red-800">
      <AlertCircle className="mt-0.5 h-4 w-4 shrink-0" />
      <span>{typeof error === 'string' ? error : getErrorMessage(error)}</span>
    </div>
  ) : null;

/** Replaces content when a query fails; never leaves a blank area. */
export const QueryError: React.FC<{ error: unknown; onRetry: () => void }> = ({ error, onRetry }) => {
  const { t } = useTranslation();
  return (
    <div role="alert" className="rounded-2xl border border-red-200 bg-red-50 p-5 text-red-800">
      <p className="mb-3 font-medium">{getErrorMessage(error)}</p>
      <button type="button" onClick={onRetry} className={btnSecondary}>
        <RefreshCw className="h-4 w-4" />
        {isNetworkError(error) ? t('common.retryConnect') : t('common.retry')}
      </button>
    </div>
  );
};

export const Empty: React.FC<{ text: string }> = ({ text }) => (
  <p className="px-3 py-8 text-center text-sm text-slate-500">{text}</p>
);

export const NoBranchNotice: React.FC = () => {
  const { t } = useTranslation();
  return (
    <div role="alert" className="rounded-xl border border-amber-300 bg-amber-50 p-3 text-sm text-amber-900">
      {t('branch.selectNotice')}
    </div>
  );
};
