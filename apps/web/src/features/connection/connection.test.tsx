import { act, fireEvent, render, screen } from '@testing-library/react'
import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import App from '@/App'
import { FakeGameServer } from '@/game/fake-game-server'
import { CLOSE_CODES } from '@/game/protocol'

// The whole app against a fake game service: what the player sees when the connection drops.

let server: FakeGameServer

/** Lets time pass, and React render what came of it. */
const wait = (ms: number) => act(() => vi.advanceTimersByTimeAsync(ms))
const click = (name: string) => fireEvent.click(screen.getByRole('button', { name }))

async function openApp(path = '/play') {
  window.history.pushState(null, '', path)
  render(<App />)
  await wait(500)
}

async function closeWith(code: number) {
  server.closeAll(code)
  await wait(500)
}

async function loseConnection() {
  server.mode = 'down'
  await closeWith(1006)
  await wait(11_000)
}

beforeEach(() => {
  vi.useFakeTimers()
  vi.stubGlobal('fetch', vi.fn().mockResolvedValue({ ok: true }))
  server = new FakeGameServer('ws://localhost:8080/ws', { mockGlobal: true })
})

afterEach(() => {
  server.stop()
  vi.useRealTimers()
  vi.unstubAllGlobals()
  vi.restoreAllMocks()
})

it('connects on an app route and shows the state in the dev badge', async () => {
  await openApp()
  expect(server.openConnections).toBe(1)
  expect(screen.getByText(/^Connected · \d+ ms$/)).toBeTruthy()
})

it('opens no socket on a route outside the app layout, and closes it on the way out', async () => {
  await openApp('/nope/nothing')
  expect(server.attempts).toBe(0)

  fireEvent.click(screen.getByRole('link', { name: 'Go home' }))
  await wait(500)
  expect(server.openConnections).toBe(1)

  act(() => {
    // Not history.back(): jsdom runs that on real timers.
    window.history.pushState(null, '', '/nope/nothing')
    window.dispatchEvent(new PopStateEvent('popstate'))
  })
  await wait(500)
  expect(screen.getByRole('heading', { name: 'Page not found' })).toBeTruthy()
  expect(server.openConnections).toBe(0)
})

it('shows "Reconnecting…" while retrying, then "Reconnected"', async () => {
  await openApp('/r/abc123')
  await closeWith(1006)
  expect(screen.getByText('Reconnecting…')).toBeTruthy()

  await wait(1_000)
  expect(screen.getByText('Reconnected')).toBeTruthy()
  expect(screen.queryByText('Reconnecting…')).toBeNull()

  await wait(4_000)
  expect(screen.queryByText('Reconnected')).toBeNull()
})

it('"Connection lost": Retry keeps the modal on failure and closes it on success', async () => {
  await openApp()
  await loseConnection()
  expect(screen.getByRole('alertdialog', { name: 'Connection lost' })).toBeTruthy()
  expect(screen.queryByText('Reconnecting…')).toBeNull()

  click('Retry')
  await wait(500)
  expect(screen.getByRole('alertdialog', { name: 'Connection lost' })).toBeTruthy()
  expect(screen.getByText("Still can't connect")).toBeTruthy()

  fireEvent.keyDown(screen.getByRole('alertdialog'), { key: 'Escape' })
  await wait(500)
  expect(screen.getByRole('alertdialog')).toBeTruthy()

  server.mode = 'up'
  click('Retry')
  await wait(1_000)
  expect(screen.queryByRole('alertdialog')).toBeNull()
  expect(server.openConnections).toBe(1)
})

it('"Go home" leads to /play with an offline banner, whose Reconnect button reconnects', async () => {
  await openApp('/r/abc123')
  await loseConnection()
  click('Go home')
  await wait(500)
  expect(window.location.pathname).toBe('/play')
  expect(screen.queryByRole('alertdialog')).toBeNull()
  expect(screen.getByText("You're offline")).toBeTruthy()

  server.mode = 'up'
  click('Reconnect')
  await wait(500)
  expect(screen.queryByText("You're offline")).toBeNull()
  expect(server.openConnections).toBe(1)
})

it.each([
  [CLOSE_CODES.policyViolation, 'Something went wrong', 'Reload'],
  [CLOSE_CODES.messageTooBig, 'Something went wrong', 'Reload'],
  [CLOSE_CODES.unsupportedProtocol, 'A new version is available', 'Reload'],
  [CLOSE_CODES.replaced, 'Playing in another tab', 'Use here'],
])('close code %i shows "%s" with a "%s" button', async (code, title, button) => {
  vi.spyOn(console, 'error').mockImplementation(() => {})
  await openApp()
  await closeWith(code)
  expect(screen.getByRole('alertdialog', { name: title })).toBeTruthy()
  expect(screen.getByRole('button', { name: button })).toBeTruthy()
  expect(screen.queryByText('Reconnecting…')).toBeNull()
})

it('"Use here" reconnects', async () => {
  await openApp()
  await closeWith(CLOSE_CODES.replaced)
  click('Use here')
  await wait(1_000)
  expect(screen.queryByRole('alertdialog')).toBeNull()
  expect(server.openConnections).toBe(1)
})
