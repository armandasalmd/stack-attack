import { useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Button } from '@/components/ui/button'
import { cn } from '@/lib/utils'
import { checkGameHealth, type HealthState } from '@/socket/health'

const STATUS_STYLES: Record<HealthState, string> = {
  checking: 'text-foreground/80',
  ok: 'text-success',
  down: 'text-danger',
}

/** Shows whether the game service answers its health check. */
export function GameHealth() {
  const { t } = useTranslation()
  const [health, setHealth] = useState<HealthState>('checking')

  const refresh = () => {
    setHealth('checking')
    void checkGameHealth().then(setHealth)
  }

  // biome-ignore lint/correctness/useExhaustiveDependencies: run the first check once on mount
  useEffect(() => {
    refresh()
  }, [])

  return (
    <>
      <p
        role="status"
        className={cn('rounded-full border border-current px-4 py-2', STATUS_STYLES[health])}
      >
        {t(`gameHealth.${health}`)}
      </p>
      <Button variant="outline" onClick={refresh}>
        {t('gameHealth.checkAgain')}
      </Button>
    </>
  )
}
