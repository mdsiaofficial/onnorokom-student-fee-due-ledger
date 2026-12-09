import { create } from 'zustand';
import { persist } from 'zustand/middleware';
import i18n from '@/i18n/i18n';

export type SupportedLanguage = 'bn' | 'en';

// Screen readers pick a voice from the document language; the tab title must follow it too.
const applyDocumentLanguage = (lang: SupportedLanguage) => {
  document.documentElement.lang = lang;
  document.title = i18n.t('app.documentTitle', { lng: lang });
};

interface LanguageState {
  language: SupportedLanguage;
  toggleLanguage: () => void;
}

export const useLanguageStore = create<LanguageState>()(
  persist(
    (set, get) => ({
      language: 'bn',
      toggleLanguage: () => {
        const next = get().language === 'bn' ? 'en' : 'bn';
        i18n.changeLanguage(next);
        applyDocumentLanguage(next);
        set({ language: next });
      },
    }),
    {
      name: 'fee-ledger-language',
      onRehydrateStorage: () => (state) => {
        if (state?.language) {
          i18n.changeLanguage(state.language);
          applyDocumentLanguage(state.language);
        }
      },
    }
  )
);
