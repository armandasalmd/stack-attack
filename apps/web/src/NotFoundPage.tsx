import { useTranslation } from 'react-i18next'
import { Link } from 'react-router'
import { buttonVariants } from './components/ui/button'

export function NotFoundPage() {
  const { t } = useTranslation()
  return (
    <main className="mx-auto grid min-h-dvh max-w-md place-content-center gap-4 p-6 text-center">
      <h1 className="text-3xl font-bold">{t('notFound.title')}</h1>
      <p>{t('notFound.description')}</p>
      <Link to="/play" className={buttonVariants()}>
        {t('notFound.goHome')}
      </Link>
    </main>
  )
}
