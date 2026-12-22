const STORAGE_KEY = 'stack-attack.guest-id'

/**
 * The Guest ID of this browser: created on first use, then kept in `localStorage`, so every tab and
 * every reload is the same Guest. The server expects a UUID.
 *
 * `crypto.randomUUID` only exists on https and localhost, so a phone opening the dev server by its
 * LAN address over http can't use it.
 */
export function getGuestId(): string {
  const stored = localStorage.getItem(STORAGE_KEY)
  if (stored) return stored
  const created = crypto.randomUUID()
  localStorage.setItem(STORAGE_KEY, created)
  return created
}
