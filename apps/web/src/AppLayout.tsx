import { useEffect } from 'react'
import { Outlet } from 'react-router'
import { ConnectionBadge } from './features/connection/ConnectionBadge'
import { ConnectionDialogs } from './features/connection/ConnectionDialogs'
import { OfflineBanner } from './features/connection/OfflineBanner'
import { gameSocket } from './socket/socket'

/**
 * Wraps every route that needs the game service and owns the one app-wide socket: because it stays
 * mounted when you move between `/play` and `/r/:code`, the connection does too. Routes outside this
 * layout must never open a socket.
 *
 * Every Guest counts as signed in for now. Stage 3 checks for a signed-in user here instead.
 */
export function AppLayout() {
  useEffect(() => {
    gameSocket.start()
    return () => gameSocket.stop()
  }, [])

  return (
    <div className="flex min-h-dvh flex-col">
      <OfflineBanner />
      <main className="mx-auto grid w-full max-w-md flex-1 place-content-center gap-4 p-6 text-center">
        <Outlet />
      </main>
      <ConnectionDialogs />
      {import.meta.env.DEV && <ConnectionBadge />}
    </div>
  )
}
