import { Outlet } from 'react-router'

/**
 * Wraps every route that needs the game service. It will own the one app-wide socket (#32): because
 * it stays mounted when you move between `/play` and `/r/:code`, the connection does too. Routes
 * outside this layout must never open a socket.
 */
export function AppLayout() {
  return (
    <main className="mx-auto grid min-h-dvh max-w-md place-content-center gap-4 p-6 text-center">
      <Outlet />
    </main>
  )
}
