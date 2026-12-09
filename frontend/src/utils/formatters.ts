export type Lang = 'bn' | 'en';

const TZ = 'Asia/Dhaka';
// Bangladesh has no DST, so the offset is a constant +06:00.
const DHAKA_OFFSET_MS = 6 * 60 * 60 * 1000;

const locale = (lang: Lang) => (lang === 'bn' ? 'bn-BD' : 'en-GB');

export const formatDhakaDate = (iso: string | null | undefined, lang: Lang = 'bn'): string => {
  if (!iso) return '-';
  // Plain YYYY-MM-DD is a calendar day, not an instant: anchor it at Dhaka noon.
  const d = new Date(/^\d{4}-\d{2}-\d{2}$/.test(iso) ? `${iso}T12:00:00+06:00` : iso);
  if (Number.isNaN(d.getTime())) return '-';
  return new Intl.DateTimeFormat(locale(lang), {
    timeZone: TZ,
    year: 'numeric',
    month: 'short',
    day: 'numeric',
  }).format(d);
};

export const formatDhakaDateTime = (iso: string | null | undefined, lang: Lang = 'bn'): string => {
  if (!iso) return '-';
  const d = new Date(iso);
  if (Number.isNaN(d.getTime())) return '-';
  return new Intl.DateTimeFormat(locale(lang), {
    timeZone: TZ,
    year: 'numeric',
    month: 'short',
    day: 'numeric',
    hour: '2-digit',
    minute: '2-digit',
    hour12: true,
  }).format(d);
};

/** Today's calendar date in Dhaka as YYYY-MM-DD. */
export const todayInDhaka = (now: Date = new Date()): string =>
  new Date(now.getTime() + DHAKA_OFFSET_MS).toISOString().slice(0, 10);

/** Current Dhaka wall-clock as a datetime-local value (YYYY-MM-DDTHH:mm), used as `max`. */
export const nowInDhakaInput = (now: Date = new Date()): string =>
  new Date(now.getTime() + DHAKA_OFFSET_MS).toISOString().slice(0, 16);

/** Converts a datetime-local value typed as Bangladesh time to ISO UTC; null if invalid. */
export const dhakaInputToIso = (value: string): string | null => {
  const m = /^(\d{4}-\d{2}-\d{2})T(\d{2}:\d{2})(?::(\d{2}))?$/.exec(value);
  if (!m) return null;
  const d = new Date(`${m[1]}T${m[2]}:${m[3] ?? '00'}+06:00`);
  return Number.isNaN(d.getTime()) ? null : d.toISOString();
};

export const formatNumber = (n: number, lang: Lang = 'bn'): string =>
  new Intl.NumberFormat(locale(lang)).format(n);

export const formatMoney = (n: number, lang: Lang = 'bn'): string => `৳ ${formatNumber(n, lang)}`;

/** Backend returns the branch code as a number; show it as the 3-digit code. */
export const formatBranchCode = (c: string | number): string => String(c).padStart(3, '0');
