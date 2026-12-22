import { WebSocket as MockWebSocket, Server } from 'mock-socket'
import { type GameMessage, PROTOCOL_VERSION, parseGameMessage } from '../protocol'

/** How long the fake server takes to echo a ping. */
export const FAKE_LATENCY_MS = 40

/**
 * Test stand-in for the game service's `/ws`, on mock-socket. Use with fake timers.
 * Pass `openSocket` to a GameSocketClient, or `mockGlobal: true` to replace the global WebSocket.
 */
export class FakeGameServer {
  /**
   * `down` closes every new connection with 1006, `silent` never answers. (mock-socket reports a
   * missing server as 1000, a normal close, which no browser does.)
   */
  mode: 'up' | 'down' | 'silent' = 'up'
  /** Connections attempted so far. */
  attempts = 0
  /** Everything clients sent, in order. */
  readonly received: (GameMessage | undefined)[] = []
  readonly openSocket = (url: string) => new MockWebSocket(url) as unknown as WebSocket
  private readonly server: Server

  constructor(url: string, { mockGlobal = false } = {}) {
    this.server = new Server(url, { mock: mockGlobal })
    this.server.on('connection', (socket) => {
      this.attempts++
      if (this.mode === 'down') {
        socket.close({ code: 1006, reason: '', wasClean: false })
        return
      }
      socket.on('message', (data) => {
        const message = parseGameMessage(String(data))
        this.received.push(message)
        if (this.mode === 'silent') return
        if (message?.type === 'identify') {
          const hello = { protocolVersion: PROTOCOL_VERSION, connectionId: 'c1' }
          socket.send(JSON.stringify({ type: 'serverHello', ...hello }))
        } else if (message?.type === 'ping') {
          setTimeout(() => socket.send(String(data)), FAKE_LATENCY_MS)
        }
      })
    })
  }

  get openConnections() {
    return this.server.clients().length
  }

  /** Closes every open connection with `code`. */
  closeAll(code: number) {
    for (const socket of this.server.clients()) {
      socket.close({ code, reason: '', wasClean: code !== 1006 })
    }
  }

  stop() {
    this.server.stop()
  }
}
