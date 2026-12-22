import { useTranslation } from 'react-i18next'
import { Button } from '@/components/ui/button'
import { gameSocket } from '@/socket/socket'
import { useConnectionStore } from '@/stores/connection'

/** Shown after the player chose to go on without a connection. */
export function OfflineBanner() {
  const { t } = useTranslation()
  const offline = useConnectionStore((s) => s.status === 'offline' && s.dialog === null)
  const retrying = useConnectionStore((s) => s.retrying)
  if (!offline) return null

  return (
    <div className="sticky top-0 flex items-center justify-center gap-4 border-b border-border bg-muted px-4 py-2 text-sm font-semibold">
      <p role="status">{t('connection.offline.message')}</p>
      <Button
        size="sm"
        disabled={retrying}
        focusableWhenDisabled
        onClick={() => gameSocket.retry()}
      >
        {t('connection.offline.reconnect')}
      </Button>
    </div>
  )
}
