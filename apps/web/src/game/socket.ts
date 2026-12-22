import { toastManager } from '@/components/ui/toast'
import i18n from '@/i18n'
import { type ConnectionDialog, useConnectionStore } from '@/stores/connection'
import { getGuestId } from './guest-id'
import { GAME_URL } from './health'
import { CLOSE_CODES, type GameMessage, PROTOCOL_VERSION, parseGameMessage } from './protocol'

/** How long to wait before each automatic retry after the connection drops. */
const RETRY_DELAYS_MS = [1000, 3000, 3000, 3000]

/** An attempt without a `ServerHello` by then has failed; a browser may wait minutes on its own. */
const HELLO_TIMEOUT_MS = 10_000

/** How often to measure the round-trip time while connected. */
const PING_INTERVAL_MS = 10_000

/** One toast that changes from "Reconnecting…" to "Reconnected". */
const TOAST_ID = 'connection'

/** Close codes that retrying can't fix, and the modal each one opens. */
const DIALOG_BY_CLOSE_CODE: Partial<Record<number, ConnectionDialog>> = {
  [CLOSE_CODES.policyViolation]: 'clientError',
  [CLOSE_CODES.messageTooBig]: 'clientError',
  [CLOSE_CODES.unsupportedProtocol]: 'outdated',
  [CLOSE_CODES.replaced]: 'replaced',
}

type SocketFactory = (url: string) => WebSocket
type Timer = ReturnType<typeof setTimeout>

const { getState, setState } = useConnectionStore

/**
 * The connection to the game service: the identify handshake, the round-trip time and recovery after
 * a drop (ADR 0009). It knows nothing about React: it writes to the connection store and raises
 * toasts, and the components in src/features/connection show the rest.
 *
 * How the store's `status` moves:
 *
 *     idle ─start→ connecting ─hello→ connected
 *                      └──── closed ─────┴→ reconnecting ─hello→ connected
 *                                                └─ 4 retries failed → offline ─retry(), hello→ connected
 *
 * A close code in DIALOG_BY_CLOSE_CODE goes to `offline` from anywhere, and stop() goes to `idle`.
 */
export class GameSocketClient {
  private readonly url: string
  private readonly openSocket: SocketFactory
  private socket: WebSocket | null = null
  private retriesUsed = 0
  private retryTimer: Timer | undefined
  private helloTimer: Timer | undefined
  private pingTimer: Timer | undefined

  /** @param openSocket creates the WebSocket; tests pass one from mock-socket. */
  constructor(url: string, openSocket: SocketFactory = (u) => new WebSocket(u)) {
    this.url = url
    this.openSocket = openSocket
  }

  /** Connects, and keeps the connection alive until `stop`. */
  start() {
    window.addEventListener('online', this.retryAutomatically)
    document.addEventListener('visibilitychange', this.retryWhenVisible)
    this.retriesUsed = 0
    setState({ status: 'connecting' })
    this.connect()
  }

  /** Disconnects and clears everything the player sees about the connection. */
  stop() {
    window.removeEventListener('online', this.retryAutomatically)
    document.removeEventListener('visibilitychange', this.retryWhenVisible)
    clearTimeout(this.retryTimer)
    this.dropSocket()
    toastManager.close(TOAST_ID)
    setState({ status: 'idle', dialog: null, retrying: false, roundTripMs: null })
  }

  /** While offline: makes a single attempt. The modal or banner stays until it succeeds. */
  retry() {
    const { status, retrying } = getState()
    if (status !== 'offline' || retrying) return
    setState({ retrying: true })
    this.connect()
  }

  /** Closes the "Connection lost" modal without a connection. */
  continueOffline() {
    setState({ dialog: null })
  }

  // Arrow functions, so they keep `this` as event listeners and can be removed again.
  private readonly retryAutomatically = () => {
    // Not for the other modals: reconnecting by itself would e.g. steal the connection back from
    // the tab that replaced this one.
    const { dialog } = getState()
    if (dialog === null || dialog === 'lost' || dialog === 'stillLost') this.retry()
  }

  private readonly retryWhenVisible = () => {
    if (document.visibilityState === 'visible') this.retryAutomatically()
  }

  private connect() {
    const socket = this.openSocket(this.url)
    this.socket = socket
    // A dropped socket can still deliver events; only the current one counts.
    const ifCurrent =
      <E>(handle: (event: E) => void) =>
      (event: E) => {
        if (this.socket === socket) handle(event)
      }

    socket.onopen = ifCurrent(() =>
      this.send({
        type: 'identify',
        protocolVersion: PROTOCOL_VERSION,
        guestId: getGuestId(),
      }),
    )
    socket.onmessage = ifCurrent((event: MessageEvent) => this.handleMessage(event.data))
    socket.onclose = ifCurrent((event: CloseEvent) => this.handleClose(event.code))
    this.helloTimer = setTimeout(() => this.handleClose(null), HELLO_TIMEOUT_MS)
  }

  private send(message: GameMessage) {
    this.socket?.send(JSON.stringify(message))
  }

  private handleMessage(data: unknown) {
    const message = typeof data === 'string' ? parseGameMessage(data) : undefined
    switch (message?.type) {
      case 'serverHello':
        this.handleHello()
        break
      case 'ping': // our own ping, echoed
        setState({ roundTripMs: Date.now() - message.sentAt })
        break
      default:
        console.warn('Ignored an unexpected message from the game service', data)
    }
  }

  private handleHello() {
    clearTimeout(this.helloTimer)
    this.retriesUsed = 0
    const recovered = getState().status !== 'connecting'
    setState({ status: 'connected', dialog: null, retrying: false })
    if (recovered) {
      // Every field the "Reconnecting…" toast set, because adding with the same id merges them.
      toastManager.add({
        id: TOAST_ID,
        type: 'success',
        title: i18n.t('connection.toast.reconnected'),
        timeout: 3000,
      })
    }

    const ping = () => this.send({ type: 'ping', sentAt: Date.now() })
    ping()
    this.pingTimer = setInterval(ping, PING_INTERVAL_MS)
  }

  /** @param code the close code, or null when we gave up waiting for `ServerHello`. */
  private handleClose(code: number | null) {
    this.dropSocket()
    setState({ lastCloseCode: code, roundTripMs: null })

    if (code === CLOSE_CODES.normal) {
      toastManager.close(TOAST_ID)
      setState({ status: 'idle', dialog: null, retrying: false })
      return
    }

    const fatal = code === null ? undefined : DIALOG_BY_CLOSE_CODE[code]
    if (fatal) {
      if (fatal === 'clientError') {
        console.error(`The game service closed the connection with ${code}: this is a client bug`)
      }
      this.goOffline(fatal)
      return
    }

    const { status, dialog } = getState()
    if (status === 'offline') {
      // The single attempt failed. Without a modal the player chose to be offline, so don't open one.
      this.goOffline(dialog && 'stillLost')
    } else {
      this.scheduleRetry()
    }
  }

  private scheduleRetry() {
    if (this.retriesUsed === RETRY_DELAYS_MS.length) {
      this.goOffline('lost')
      return
    }

    if (this.retriesUsed === 0) {
      setState({ status: 'reconnecting' })
      toastManager.add({
        id: TOAST_ID,
        type: 'loading',
        title: i18n.t('connection.toast.reconnecting'),
        timeout: 0,
      })
    }
    this.retryTimer = setTimeout(() => this.connect(), RETRY_DELAYS_MS[this.retriesUsed])
    this.retriesUsed++
  }

  private goOffline(dialog: ConnectionDialog | null) {
    toastManager.close(TOAST_ID)
    setState({ status: 'offline', dialog, retrying: false })
  }

  private dropSocket() {
    clearTimeout(this.helloTimer)
    clearInterval(this.pingTimer)
    const socket = this.socket
    this.socket = null
    socket?.close(CLOSE_CODES.normal) // does nothing if it has closed already
  }
}

/** The one app-wide connection. AppLayout starts and stops it. */
export const gameSocket = new GameSocketClient(`${GAME_URL.replace(/^http/, 'ws')}/ws`)
