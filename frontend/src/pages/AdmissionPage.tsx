import React, { useRef, useState } from 'react';
import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { useCreateStudent, useProgramsQuery } from '@/api/queries';
import { StudentDetail } from '@/api/types';
import { TableSkeleton } from '@/components/LoadingSkeleton';
import { toast } from '@/components/ToastContainer';
import {
  Field, FormError, NoBranchNotice, PageContainer, QueryError, btnPrimary, btnSecondary, cardCls, inputCls, tdCls, thCls,
} from '@/components/ui';
import { useCurrentBranch } from '@/hooks/useCurrentBranch';
import { useLang } from '@/hooks/useLang';
import { formatMoney } from '@/utils/formatters';

type Errors = Partial<Record<'name' | 'mobile' | 'program' | 'courses' | 'discount', string>>;

const Result: React.FC<{ student: StudentDetail; onNew: () => void }> = ({ student, onNew }) => {
  const { t } = useTranslation();
  const lang = useLang();
  return (
    <section className={`${cardCls} border-emerald-300 bg-emerald-50/40`} role="status">
      <h2 className="mb-1 text-lg font-semibold text-emerald-800">{t('admission.saved')}</h2>
      <p className="mb-4 text-sm">{student.name} · {student.mobile} · {student.program.name}</p>
      <table className="mb-4 w-full">
        <thead>
          <tr>
            <th className={thCls}>{t('student.course')}</th>
            <th className={thCls}>{t('student.fee')}</th>
            <th className={thCls}>{t('student.discount')}</th>
            <th className={thCls}>{t('student.payable')}</th>
          </tr>
        </thead>
        <tbody className="divide-y divide-slate-100">
          {student.courses.map((c) => (
            <tr key={c.courseId}>
              <td className={tdCls}>{c.name}</td>
              <td className={tdCls}>{formatMoney(c.fee, lang)}</td>
              <td className={tdCls}>{formatMoney(c.discountShare, lang)}</td>
              <td className={tdCls}>{formatMoney(c.payable, lang)}</td>
            </tr>
          ))}
        </tbody>
      </table>
      <p className="mb-4 text-lg font-bold">{t('student.totalPayable')}: {formatMoney(student.totals.totalPayable, lang)}</p>
      <div className="flex gap-2">
        <Link to={`/students/${student.id}`} className={btnPrimary}>{t('admission.viewStudent')}</Link>
        <button type="button" className={btnSecondary} onClick={onNew}>{t('admission.newAdmission')}</button>
      </div>
    </section>
  );
};

export const AdmissionPage: React.FC = () => {
  const { t } = useTranslation();
  const lang = useLang();
  const { branch } = useCurrentBranch();
  const programs = useProgramsQuery();
  const create = useCreateStudent();
  const busy = useRef(false);

  const [name, setName] = useState('');
  const [mobile, setMobile] = useState('');
  const [programId, setProgramId] = useState('');
  const [courseIds, setCourseIds] = useState<string[]>([]);
  const [discount, setDiscount] = useState('0');
  const [errors, setErrors] = useState<Errors>({});
  const [saved, setSaved] = useState<StudentDetail | null>(null);

  const program = programs.data?.find((p) => p.id === programId);

  const validate = (): Errors => {
    const e: Errors = {};
    if (!name.trim()) e.name = t('validation.nameRequired');
    if (!/^\+?\d{7,15}$/.test(mobile.trim())) e.mobile = t('validation.mobile');
    if (!programId) e.program = t('validation.programRequired');
    else if (!courseIds.length) e.courses = t('validation.coursesRequired');
    const d = discount.trim();
    if (!/^\d{1,3}(\.\d{1,2})?$/.test(d) || Number(d) > 100) e.discount = t('validation.discount');
    return e;
  };

  const submit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (busy.current || !branch || !program) return;
    const errs = validate();
    setErrors(errs);
    if (Object.keys(errs).length) return;
    busy.current = true;
    try {
      const s = await create.mutateAsync({
        name: name.trim(),
        mobile: mobile.trim(),
        branchId: branch.id,
        programId,
        courseIds,
        discountPercent: Number(discount),
      });
      setSaved(s);
      toast.success(t('admission.saved'));
    } catch {
      /* shown via create.error; form keeps its input */
    } finally {
      busy.current = false;
    }
  };

  const reset = () => {
    setSaved(null);
    setName('');
    setMobile('');
    setProgramId('');
    setCourseIds([]);
    setDiscount('0');
    setErrors({});
    create.reset();
  };

  if (saved) return <PageContainer title={t('admission.title')}><Result student={saved} onNew={reset} /></PageContainer>;

  const toggle = (id: string) =>
    setCourseIds((ids) => (ids.includes(id) ? ids.filter((x) => x !== id) : [...ids, id]));

  return (
    <PageContainer title={t('admission.title')}>
      {!branch && <NoBranchNotice />}
      {programs.isLoading && <TableSkeleton rows={3} />}
      {programs.isError && <QueryError error={programs.error} onRetry={() => programs.refetch()} />}
      {programs.data && (
        <form onSubmit={submit} noValidate className={`${cardCls} max-w-2xl space-y-4`}>
          <p className="text-sm text-slate-600">{t('admission.branchInfo', { branch: branch?.name ?? '—' })}</p>
          <Field label={t('admission.name')} htmlFor="st-name" error={errors.name}>
            <input id="st-name" className={inputCls} value={name} maxLength={150} onChange={(e) => setName(e.target.value)} />
          </Field>
          <Field label={t('admission.mobile')} htmlFor="st-mobile" error={errors.mobile}>
            <input id="st-mobile" className={inputCls} inputMode="tel" value={mobile} maxLength={16} onChange={(e) => setMobile(e.target.value)} />
          </Field>
          <Field label={t('admission.program')} htmlFor="st-program" error={errors.program}>
            <select id="st-program" className={inputCls} value={programId} onChange={(e) => { setProgramId(e.target.value); setCourseIds([]); }}>
              <option value="">{t('admission.selectProgram')}</option>
              {programs.data.map((p) => <option key={p.id} value={p.id}>{p.name}</option>)}
            </select>
          </Field>
          {program && (
            <fieldset>
              <legend className="mb-1 text-sm font-medium text-slate-700">{t('admission.courses')}</legend>
              {program.courses.map((c) => (
                <label key={c.id} className="flex items-center gap-2 py-1 text-sm">
                  <input type="checkbox" checked={courseIds.includes(c.id)} onChange={() => toggle(c.id)} />
                  {c.name} — {formatMoney(c.currentFee, lang)}
                </label>
              ))}
              {errors.courses && <p role="alert" className="mt-1 text-xs text-red-600">{errors.courses}</p>}
            </fieldset>
          )}
          <Field label={t('admission.discount')} htmlFor="st-discount" error={errors.discount}>
            <input id="st-discount" className={`${inputCls} w-32`} inputMode="decimal" value={discount} onChange={(e) => setDiscount(e.target.value)} />
          </Field>
          <FormError error={create.error} />
          <button type="submit" className={btnPrimary} disabled={create.isPending || !branch}>
            {t('admission.save')}
          </button>
        </form>
      )}
    </PageContainer>
  );
};
