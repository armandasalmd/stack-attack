/** Base URL of the game service. Set VITE_GAME_URL at build time to override. */
export const GAME_URL: string = import.meta.env.VITE_GAME_URL ?? 'http://localhost:8080'

export type HealthState = 'checking' | 'ok' | 'down'

/** Calls the game service's GET /healthz (plain text "Healthy"); any 2xx counts as up. */
export async function checkGameHealth(
  baseUrl: string = GAME_URL,
  fetchFn: typeof fetch = fetch,
): Promise<HealthState> {
  try {
    const res = await fetchFn(`${baseUrl}/healthz`)
    return res.ok ? 'ok' : 'down'
  } catch {
    return 'down'
  }
}
