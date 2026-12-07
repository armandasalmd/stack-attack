import { useEffect, useState } from 'react'
import { Button } from '@/components/ui/button'
import { cn } from '@/lib/utils'
import { checkGameHealth, type HealthState } from './health'

const LABELS: Record<HealthState, string> = {
  checking: 'Checking game service…',
  ok: 'Game service is up',
  down: 'Game service is unreachable',
}

const STATUS_STYLES: Record<HealthState, string> = {
  checking: 'text-foreground/60',
  ok: 'text-success',
  down: 'text-danger',
}

export default function App() {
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
    <main className="mx-auto grid min-h-dvh max-w-md place-content-center gap-4 p-6 text-center">
      <h1 className="text-3xl font-bold">Stack Attack</h1>
      <p className="text-foreground/70">A multiplayer card game. Nothing playable yet.</p>
      <p
        role="status"
        className={cn('rounded-full border border-current px-4 py-2', STATUS_STYLES[health])}
      >
        {LABELS[health]}
      </p>
      <Button variant="outline" onClick={refresh}>
        Check again
      </Button>
    </main>
  )
}
