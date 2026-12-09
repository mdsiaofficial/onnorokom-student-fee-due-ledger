import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { PageContainer } from '@/components/ui';

export const NotFoundPage = () => {
  const { t } = useTranslation();
  return (
    <PageContainer title={t('notFound.title')}>
      <Link to="/students" className="text-emerald-700 underline">
        {t('notFound.back')}
      </Link>
    </PageContainer>
  );
};
