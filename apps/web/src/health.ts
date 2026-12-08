import type { components } from './gen/game'

/** Base URL of the game service. Set VITE_GAME_URL at build time to override. */
export const GAME_URL: string = import.meta.env.VITE_GAME_URL ?? 'http://localhost:8080'

export type HealthState = 'checking' | 'ok' | 'down'

/** Body of GET /healthz, generated from the TypeSpec contract (`task gen`). */
type Health = components['schemas']['Health']

/** Calls the game service's GET /healthz and reports whether it answered 200 with status "ok". */
export async function checkGameHealth(
  baseUrl: string = GAME_URL,
  fetchFn: typeof fetch = fetch,
): Promise<HealthState> {
  try {
    const res = await fetchFn(`${baseUrl}/healthz`)
    if (!res.ok) return 'down'
    const body = (await res.json()) as Health
    return body.status === 'ok' ? 'ok' : 'down'
  } catch {
    return 'down'
  }
}
