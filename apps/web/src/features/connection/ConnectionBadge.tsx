import { useTranslation } from 'react-i18next'
import { useConnectionStore } from '@/stores/connection'

/** Connection state and round-trip time, for development only (see AppLayout). */
export function ConnectionBadge() {
  const { t } = useTranslation()
  const status = useConnectionStore((s) => s.status)
  const roundTripMs = useConnectionStore((s) => s.roundTripMs)

  return (
    <div className="pointer-events-none fixed top-2 left-2 rounded-md border border-border bg-background px-2 py-1 text-xs">
      {t(`connection.status.${status}`)}
      {roundTripMs !== null && ` · ${t('connection.roundTrip', { ms: roundTripMs })}`}
    </div>
  )
}
