import React, { useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Plus, Trash2 } from 'lucide-react';
import {
  useBranchesQuery,
  useCreateBranch,
  useCreateProgram,
  useProgramsQuery,
  useUpdateCourseFee,
} from '@/api/queries';
import { Program } from '@/api/types';
import { TableSkeleton } from '@/components/LoadingSkeleton';
import { toast } from '@/components/ToastContainer';
import {
  Empty, Field, FormError, PageContainer, QueryError, btnPrimary, btnSecondary, cardCls, inputCls, tdCls, thCls,
} from '@/components/ui';
import { useLang } from '@/hooks/useLang';
import { formatBranchCode, formatMoney } from '@/utils/formatters';

const MAX_FEE = 100_000_000;
const validFee = (v: string) => /^\d+$/.test(v.trim()) && Number(v) >= 1 && Number(v) <= MAX_FEE;

const BranchSection: React.FC = () => {
  const { t } = useTranslation();
  const query = useBranchesQuery();
  const create = useCreateBranch();
  const busy = useRef(false);
  const [name, setName] = useState('');
  const [fieldError, setFieldError] = useState('');

  const submit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (busy.current) return;
    if (!name.trim()) return setFieldError(t('validation.nameRequired'));
    setFieldError('');
    busy.current = true;
    try {
      const b = await create.mutateAsync(name.trim());
      toast.success(t('setup.branchCreated', { name: b.name, code: formatBranchCode(b.code) }));
      setName('');
    } catch {
      /* shown via create.error */
    } finally {
      busy.current = false;
    }
  };

  return (
    <section className={cardCls} aria-labelledby="branches-h">
      <h2 id="branches-h" className="mb-4 text-lg font-semibold">{t('setup.branches')}</h2>
      <form onSubmit={submit} className="mb-4 space-y-3" noValidate>
        <Field label={t('setup.branchName')} htmlFor="branch-name" error={fieldError}>
          <input id="branch-name" className={inputCls} value={name} maxLength={100} onChange={(e) => setName(e.target.value)} />
        </Field>
        <FormError error={create.error} />
        <button type="submit" className={btnPrimary} disabled={create.isPending}>
          {t('setup.createBranch')}
        </button>
      </form>
      {query.isLoading && <TableSkeleton rows={3} />}
      {query.isError && <QueryError error={query.error} onRetry={() => query.refetch()} />}
      {query.data?.length === 0 && <Empty text={t('setup.noBranches')} />}
      {!!query.data?.length && (
        <table className="w-full">
          <thead><tr><th className={thCls}>{t('setup.branchName')}</th><th className={thCls}>{t('setup.code')}</th></tr></thead>
          <tbody className="divide-y divide-slate-100">
            {query.data.map((b) => (
              <tr key={b.id}><td className={tdCls}>{b.name}</td><td className={`${tdCls} font-mono`}>{formatBranchCode(b.code)}</td></tr>
            ))}
          </tbody>
        </table>
      )}
    </section>
  );
};

interface Row { name: string; fee: string }
const emptyRow = (): Row => ({ name: '', fee: '' });

const ProgramForm: React.FC = () => {
  const { t } = useTranslation();
  const create = useCreateProgram();
  const busy = useRef(false);
  const [name, setName] = useState('');
  const [rows, setRows] = useState<Row[]>([emptyRow()]);
  const [errors, setErrors] = useState<{ name?: string; rows: Record<number, { name?: string; fee?: string }> } | null>(null);

  const setRow = (i: number, patch: Partial<Row>) =>
    setRows((rs) => rs.map((r, j) => (j === i ? { ...r, ...patch } : r)));

  const submit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (busy.current) return;
    const errs: NonNullable<typeof errors> = { rows: {} };
    if (!name.trim()) errs.name = t('validation.nameRequired');
    rows.forEach((r, i) => {
      const re: { name?: string; fee?: string } = {};
      if (!r.name.trim()) re.name = t('validation.nameRequired');
      if (!validFee(r.fee)) re.fee = t('validation.feeRange');
      if (re.name || re.fee) errs.rows[i] = re;
    });
    if (errs.name || Object.keys(errs.rows).length) return setErrors(errs);
    setErrors(null);
    busy.current = true;
    try {
      const p = await create.mutateAsync({
        name: name.trim(),
        courses: rows.map((r) => ({ name: r.name.trim(), fee: Number(r.fee) })),
      });
      toast.success(t('setup.programCreated', { name: p.name }));
      setName('');
      setRows([emptyRow()]);
    } catch {
      /* shown via create.error */
    } finally {
      busy.current = false;
    }
  };

  return (
    <form onSubmit={submit} className="space-y-3" noValidate>
      <Field label={t('setup.programName')} htmlFor="program-name" error={errors?.name}>
        <input id="program-name" className={inputCls} value={name} maxLength={150} onChange={(e) => setName(e.target.value)} />
      </Field>
      <fieldset className="space-y-2">
        <legend className="text-sm font-medium text-slate-700">{t('setup.courses')}</legend>
        {rows.map((r, i) => (
          <div key={i} className="grid grid-cols-[1fr_8rem_auto] items-start gap-2">
            <Field label={t('setup.courseName')} htmlFor={`course-name-${i}`} error={errors?.rows[i]?.name}>
              <input id={`course-name-${i}`} className={inputCls} value={r.name} maxLength={150} onChange={(e) => setRow(i, { name: e.target.value })} />
            </Field>
            <Field label={t('setup.fee')} htmlFor={`course-fee-${i}`} error={errors?.rows[i]?.fee}>
              <input id={`course-fee-${i}`} className={inputCls} inputMode="numeric" value={r.fee} onChange={(e) => setRow(i, { fee: e.target.value })} />
            </Field>
            <button
              type="button"
              className={`${btnSecondary} mt-6`}
              disabled={rows.length === 1}
              onClick={() => setRows((rs) => rs.filter((_, j) => j !== i))}
              aria-label={t('setup.removeCourse')}
            >
              <Trash2 className="h-4 w-4" />
            </button>
          </div>
        ))}
        <button type="button" className={btnSecondary} onClick={() => setRows((rs) => [...rs, emptyRow()])}>
          <Plus className="h-4 w-4" /> {t('setup.addCourse')}
        </button>
      </fieldset>
      <FormError error={create.error} />
      <button type="submit" className={btnPrimary} disabled={create.isPending}>
        {t('setup.createProgram')}
      </button>
    </form>
  );
};

const FeeEditor: React.FC<{ courseId: string; fee: number }> = ({ courseId, fee }) => {
  const { t } = useTranslation();
  const lang = useLang();
  const update = useUpdateCourseFee();
  const busy = useRef(false);
  const [editing, setEditing] = useState(false);
  const [value, setValue] = useState('');
  const [error, setError] = useState('');

  const save = async () => {
    if (busy.current) return;
    if (!validFee(value)) return setError(t('validation.feeRange'));
    setError('');
    busy.current = true;
    try {
      await update.mutateAsync({ id: courseId, fee: Number(value) });
      toast.success(t('setup.feeUpdated'));
      setEditing(false);
    } catch {
      /* shown via update.error */
    } finally {
      busy.current = false;
    }
  };

  if (!editing)
    return (
      <span className="flex items-center gap-3">
        {formatMoney(fee, lang)}
        <button type="button" className="text-xs text-emerald-700 underline" onClick={() => { setValue(String(fee)); setEditing(true); update.reset(); }}>
          {t('setup.editFee')}
        </button>
      </span>
    );
  return (
    <div className="space-y-1">
      <div className="flex items-center gap-2">
        <input aria-label={t('setup.fee')} className={`${inputCls} w-32`} inputMode="numeric" value={value} onChange={(e) => setValue(e.target.value)} autoFocus />
        <button type="button" className={btnPrimary} disabled={update.isPending} onClick={save}>{t('common.save')}</button>
        <button type="button" className={btnSecondary} onClick={() => setEditing(false)}>{t('common.cancel')}</button>
      </div>
      {error && <p role="alert" className="text-xs text-red-600">{error}</p>}
      <FormError error={update.error} />
    </div>
  );
};

const ProgramList: React.FC<{ programs: Program[] }> = ({ programs }) => {
  const { t } = useTranslation();
  if (!programs.length) return <Empty text={t('setup.noPrograms')} />;
  return (
    <div className="space-y-4">
      {programs.map((p) => (
        <div key={p.id} className="rounded-xl border border-slate-200 p-3">
          <h3 className="mb-2 font-semibold">{p.name}</h3>
          <table className="w-full">
            <thead><tr><th className={thCls}>{t('setup.courseName')}</th><th className={thCls}>{t('setup.currentFee')}</th></tr></thead>
            <tbody className="divide-y divide-slate-100">
              {p.courses.map((c) => (
                <tr key={c.id}><td className={tdCls}>{c.name}</td><td className={tdCls}><FeeEditor courseId={c.id} fee={c.currentFee} /></td></tr>
              ))}
            </tbody>
          </table>
        </div>
      ))}
    </div>
  );
};

export const SetupPage: React.FC = () => {
  const { t } = useTranslation();
  const programs = useProgramsQuery();
  return (
    <PageContainer title={t('setup.title')}>
      <div className="grid gap-6 lg:grid-cols-2">
        <BranchSection />
        <section className={cardCls} aria-labelledby="programs-h">
          <h2 id="programs-h" className="mb-4 text-lg font-semibold">{t('setup.programs')}</h2>
          <ProgramForm />
        </section>
      </div>
      <section className={cardCls}>
        <h2 className="mb-4 text-lg font-semibold">{t('setup.programList')}</h2>
        <p className="mb-3 text-xs text-slate-500">{t('setup.feeNote')}</p>
        {programs.isLoading && <TableSkeleton rows={3} />}
        {programs.isError && <QueryError error={programs.error} onRetry={() => programs.refetch()} />}
        {programs.data && <ProgramList programs={programs.data} />}
      </section>
    </PageContainer>
  );
};
