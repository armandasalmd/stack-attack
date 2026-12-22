import { useTranslation } from 'react-i18next'
import { useParams } from 'react-router'

/** `/r/:code`: the lobby (#8), then the match on the same URL (#22). A placeholder for now. */
export function RoomPage() {
  const { t } = useTranslation()
  const { code = '' } = useParams()
  return (
    <>
      <h1 className="text-3xl font-bold">{t('room.title', { code })}</h1>
      <p>{t('room.placeholder')}</p>
    </>
  )
}
