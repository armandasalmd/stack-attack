import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { useConnectionStore } from '@/stores/connection'
import { getGuestId } from '../guest-id'
import { CLOSE_CODES, PROTOCOL_VERSION } from '../protocol'
import { GameSocketClient } from '../socket'
import { FAKE_LATENCY_MS, FakeGameServer } from './fake-game-server'

const URL = 'ws://game.test/ws'
/** Enough for mock-socket to deliver a connect, a message or a close, and less than any retry delay. */
const SETTLE_MS = 100

let server: FakeGameServer
let client: GameSocketClient

const state = () => useConnectionStore.getState()
const settle = () => vi.advanceTimersByTimeAsync(SETTLE_MS)

async function connect() {
  client.start()
  await settle()
  expect(state().status).toBe('connected')
}

/** Drops the connection with the server down, and lets all four retries fail. */
async function loseConnection() {
  server.mode = 'down'
  server.closeAll(1006)
  await vi.advanceTimersByTimeAsync(11_000)
  expect(state()).toMatchObject({ status: 'offline', dialog: 'lost' })
}

function becomeVisible(visibility: DocumentVisibilityState) {
  vi.spyOn(document, 'visibilityState', 'get').mockReturnValue(visibility)
  document.dispatchEvent(new Event('visibilitychange'))
}

beforeEach(() => {
  vi.useFakeTimers()
  server = new FakeGameServer(URL)
  client = new GameSocketClient(URL, server.openSocket)
})

afterEach(() => {
  client.stop()
  server.stop()
  vi.useRealTimers()
  vi.restoreAllMocks()
  useConnectionStore.setState(useConnectionStore.getInitialState(), true)
})

describe('handshake', () => {
  it('Should send identify first, with the Guest ID, and be connected after ServerHello', async () => {
    client.start()
    expect(state().status).toBe('connecting')
    await settle()

    expect(server.received[0]).toEqual({
      type: 'identify',
      protocolVersion: PROTOCOL_VERSION,
      guestId: getGuestId(),
    })
    expect(state().status).toBe('connected')
  })

  it('Should not be connected before ServerHello, and retry when it never comes', async () => {
    server.mode = 'silent'
    client.start()
    await vi.advanceTimersByTimeAsync(9_900)
    expect(server.received).toHaveLength(1)
    expect(state().status).toBe('connecting')

    server.mode = 'up'
    await vi.advanceTimersByTimeAsync(1_200)
    expect(state()).toMatchObject({ status: 'connected', lastCloseCode: null })
    expect(server.attempts).toBe(2)
    expect(server.openConnections).toBe(1)
  })

  it('Should measure the round-trip time, again and again', async () => {
    await connect()
    const roundTrip = state().roundTripMs
    expect(roundTrip).toBeGreaterThanOrEqual(FAKE_LATENCY_MS)
    expect(roundTrip).toBeLessThan(FAKE_LATENCY_MS + 20)

    const pings = () => server.received.filter((m) => m?.type === 'ping').length
    expect(pings()).toBe(1)
    await vi.advanceTimersByTimeAsync(10_000)
    expect(pings()).toBe(2)
  })
})

describe('automatic retries', () => {
  it('Should wait 1, 3, 3 and 3 seconds, then give up', async () => {
    await connect()
    server.mode = 'down'
    server.closeAll(1006)
    await vi.advanceTimersByTimeAsync(10) // the close arrives
    expect(state()).toMatchObject({ status: 'reconnecting', roundTripMs: null })

    let attempts = 1
    for (const delay of [1000, 3000, 3000, 3000]) {
      expect(state().status).toBe('reconnecting')
      await vi.advanceTimersByTimeAsync(delay - 50)
      expect(server.attempts).toBe(attempts)
      await vi.advanceTimersByTimeAsync(70)
      expect(server.attempts).toBe(++attempts)
    }
    expect(state()).toMatchObject({ status: 'offline', dialog: 'lost', lastCloseCode: 1006 })

    await vi.advanceTimersByTimeAsync(60_000)
    expect(server.attempts).toBe(5)
  })

  it.each([1006, CLOSE_CODES.goingAway, CLOSE_CODES.internalError])(
    'Should reconnect after %i',
    async (code) => {
      await connect()
      server.closeAll(code)
      await vi.advanceTimersByTimeAsync(1_100)
      expect(state()).toMatchObject({ status: 'connected', lastCloseCode: code })
      expect(server.attempts).toBe(2)
    },
  )

  it('Should have all four retries again after a recovery', async () => {
    await connect()
    server.mode = 'down'
    server.closeAll(1006)
    await vi.advanceTimersByTimeAsync(5_000) // two retries fail
    server.mode = 'up'
    await vi.advanceTimersByTimeAsync(3_000)
    expect(state().status).toBe('connected')

    const before = server.attempts
    await loseConnection()
    expect(server.attempts - before).toBe(4)
  })

  it('Should also retry when the first connection fails', async () => {
    server.mode = 'down'
    client.start()
    await settle()
    expect(state().status).toBe('reconnecting')
  })
})

describe('offline', () => {
  it('Should make one attempt on retry, keeping the modal on failure and closing it on success', async () => {
    await connect()
    await loseConnection()
    const before = server.attempts

    client.retry()
    client.retry() // ignored: one attempt at a time
    expect(state()).toMatchObject({ dialog: 'lost', retrying: true })
    await vi.advanceTimersByTimeAsync(20_000)
    expect(server.attempts).toBe(before + 1)
    expect(state()).toMatchObject({ status: 'offline', dialog: 'stillLost', retrying: false })

    server.mode = 'up'
    client.retry()
    await settle()
    expect(state()).toMatchObject({ status: 'connected', dialog: null, retrying: false })
  })

  it('Should close the modal on continueOffline, and not bring it back after a failed attempt', async () => {
    await connect()
    await loseConnection()
    client.continueOffline()
    expect(state()).toMatchObject({ status: 'offline', dialog: null })

    client.retry()
    await settle()
    expect(state()).toMatchObject({ status: 'offline', dialog: null, retrying: false })
  })

  it.each(['modal', 'offline state'])(
    'Should try once on "online" and when the tab becomes visible (%s)',
    async (shown) => {
      await connect()
      await loseConnection()
      if (shown === 'offline state') client.continueOffline()
      const before = server.attempts

      window.dispatchEvent(new Event('online'))
      await vi.advanceTimersByTimeAsync(20_000)
      expect(server.attempts).toBe(before + 1)

      becomeVisible('hidden')
      await settle()
      expect(server.attempts).toBe(before + 1)

      server.mode = 'up'
      becomeVisible('visible')
      await settle()
      expect(server.attempts).toBe(before + 2)
      expect(state()).toMatchObject({ status: 'connected', dialog: null })
    },
  )
})

describe('close codes that must not reconnect', () => {
  it.each([
    [CLOSE_CODES.policyViolation, 'clientError'],
    [CLOSE_CODES.messageTooBig, 'clientError'],
    [CLOSE_CODES.unsupportedProtocol, 'outdated'],
    [CLOSE_CODES.replaced, 'replaced'],
  ])('Should answer %i with the %s modal', async (code, dialog) => {
    const logError = vi.spyOn(console, 'error').mockImplementation(() => {})
    await connect()
    server.closeAll(code)
    await settle()
    expect(state()).toMatchObject({ status: 'offline', dialog, lastCloseCode: code })
    expect(logError).toHaveBeenCalledTimes(dialog === 'clientError' ? 1 : 0)

    window.dispatchEvent(new Event('online'))
    becomeVisible('visible')
    await vi.advanceTimersByTimeAsync(60_000)
    expect(server.attempts).toBe(1)
  })

  it('Should do nothing after 1000', async () => {
    await connect()
    server.closeAll(CLOSE_CODES.normal)
    await vi.advanceTimersByTimeAsync(60_000)
    expect(state()).toMatchObject({ status: 'idle', dialog: null })
    expect(server.attempts).toBe(1)
  })

  it('Should take the connection back after being replaced', async () => {
    await connect()
    server.closeAll(CLOSE_CODES.replaced)
    await settle()
    client.retry()
    await settle()
    expect(state()).toMatchObject({ status: 'connected', dialog: null })
  })
})

describe('stop', () => {
  it('Should close the socket and cancel a planned retry', async () => {
    await connect()
    client.stop()
    await settle()
    expect(server.openConnections).toBe(0)
    expect(state()).toMatchObject({ status: 'idle', roundTripMs: null })

    await connect()
    server.closeAll(1006)
    await settle()
    client.stop()
    await vi.advanceTimersByTimeAsync(60_000)
    expect(server.attempts).toBe(2)
  })

  it('Should survive stop and start in a row, as React StrictMode does', async () => {
    client.start()
    client.stop()
    client.start()
    await settle()
    expect(state().status).toBe('connected')
    expect(server.openConnections).toBe(1)
  })
})
