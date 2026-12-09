import { useLanguageStore } from '@/stores/languageStore';

export const useLang = () => useLanguageStore((s) => s.language);
