import { useTranslation } from 'react-i18next';
import { LanguageSwitcher } from '@/components/ui/language-switcher';

const NotFound = () => {
  const { t } = useTranslation();

  return (
    <div className="min-h-screen flex flex-col items-center justify-center bg-background p-4">
      <div className="mb-6">
        <LanguageSwitcher />
      </div>
      <div className="text-center">
        <h1 className="text-4xl font-bold mb-4">{t('common.notFoundTitle')}</h1>
        <p className="text-xl text-muted-foreground mb-4">{t('common.notFoundMessage')}</p>
        <a href="/" className="underline text-primary hover:opacity-80">
          {t('common.returnHome')}
        </a>
      </div>
    </div>
  );
};

export default NotFound;
