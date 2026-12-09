import i18n from '@/i18n/i18n';
import { NormalizedError } from '@/api/types';

export const isNetworkError = (e: unknown) => {
  const k = (e as NormalizedError | undefined)?.kind;
  return k === 'network' || k === 'timeout';
};

/** Localized, user-readable message for any error thrown by the API layer. */
export const getErrorMessage = (error: unknown): string => {
  const e = error as NormalizedError | undefined;
  if (!e || typeof e !== 'object') return i18n.t('errors.GENERIC');
  if (e.kind === 'network') return i18n.t('errors.NETWORK_ERROR');
  if (e.kind === 'timeout') return i18n.t('errors.TIMEOUT');

  if (e.code && i18n.exists(`errors.${e.code}`)) {
    // Backend detail: "Amount X exceeds the current due of Y."
    const due = /current due of (\d+)/.exec(e.detail ?? '')?.[1];
    if (e.code === 'AMOUNT_EXCEEDS_DUE' && due) {
      return i18n.t('errors.AMOUNT_EXCEEDS_DUE_WITH', {
        due: new Intl.NumberFormat(i18n.language === 'bn' ? 'bn-BD' : 'en-GB').format(Number(due)),
      });
    }
    return i18n.t(`errors.${e.code}`);
  }
  if (e.status && e.status >= 500) return i18n.t('errors.SERVER_ERROR');
  return i18n.t('errors.GENERIC');
};
