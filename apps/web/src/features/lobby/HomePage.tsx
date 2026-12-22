import { useTranslation } from 'react-i18next'
import { GameHealth } from './GameHealth'

/** `/play`: create or join a room (#8). A placeholder with the game service status for now. */
export function HomePage() {
  const { t } = useTranslation()
  return (
    <>
      <h1 className="text-3xl font-bold">{t('common.appName')}</h1>
      <p>{t('home.tagline')}</p>
      <GameHealth />
    </>
  )
}
