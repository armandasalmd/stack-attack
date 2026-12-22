import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { useNavigate } from 'react-router'
import { Button } from '@/components/ui/button'
import { AlertDialog, DialogContent, DialogDescription, DialogTitle } from '@/components/ui/dialog'
import { gameSocket } from '@/socket/socket'
import { type ConnectionDialog, useConnectionStore } from '@/stores/connection'

/** The modal for a connection that won't come back by itself. Only its buttons close it. */
export function ConnectionDialogs() {
  const dialog = useConnectionStore((s) => s.dialog)

  // Keep the last content while the modal fades out, when `dialog` is already null.
  const [shown, setShown] = useState(dialog)
  if (dialog && dialog !== shown) setShown(dialog)

  return (
    <AlertDialog open={dialog !== null}>
      <DialogContent>{shown && <Content dialog={shown} />}</DialogContent>
    </AlertDialog>
  )
}

function Content({ dialog }: { dialog: ConnectionDialog }) {
  const { t } = useTranslation()
  const navigate = useNavigate()
  const retrying = useConnectionStore((s) => s.retrying)

  switch (dialog) {
    case 'lost':
    case 'stillLost':
      return (
        <>
          <DialogTitle>{t('connection.lost.title')}</DialogTitle>
          <DialogDescription aria-live="polite">
            {t(dialog === 'lost' ? 'connection.lost.description' : 'connection.lost.stillLost')}
          </DialogDescription>
          <div className="flex justify-end gap-2">
            <Button
              variant="outline"
              onClick={() => {
                gameSocket.continueOffline()
                navigate('/play')
              }}
            >
              {t('connection.lost.goHome')}
            </Button>
            <RetryButton retrying={retrying} label={t('connection.lost.retry')} />
          </div>
        </>
      )
    case 'clientError':
    case 'outdated':
      return (
        <>
          <DialogTitle>{t(`connection.${dialog}.title`)}</DialogTitle>
          <DialogDescription>{t(`connection.${dialog}.description`)}</DialogDescription>
          <Button className="self-end" onClick={() => window.location.reload()}>
            {t(`connection.${dialog}.reload`)}
          </Button>
        </>
      )
    case 'replaced':
      return (
        <>
          <DialogTitle>{t('connection.replaced.title')}</DialogTitle>
          <DialogDescription>{t('connection.replaced.description')}</DialogDescription>
          <div className="flex justify-end">
            <RetryButton retrying={retrying} label={t('connection.replaced.useHere')} />
          </div>
        </>
      )
  }
}

/** Makes one attempt. Keeps the focus while it is disabled, so keyboard users don't lose their place. */
function RetryButton({ retrying, label }: { retrying: boolean; label: string }) {
  return (
    <Button disabled={retrying} focusableWhenDisabled onClick={() => gameSocket.retry()}>
      {label}
    </Button>
  )
}
