import { afterEach, beforeEach, expect, it, vi } from 'vitest'

beforeEach(() => localStorage.clear())
afterEach(() => vi.resetModules())

it('Should create a UUID once and keep it across a reload', async () => {
  const { getGuestId } = await import('../guest-id')
  const id = getGuestId()
  expect(id).toMatch(/^[0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12}$/)
  expect(getGuestId()).toBe(id)

  // A reload runs the module again; only localStorage survives.
  vi.resetModules()
  const reloaded = await import('../guest-id')
  expect(reloaded.getGuestId).not.toBe(getGuestId)
  expect(reloaded.getGuestId()).toBe(id)
})
