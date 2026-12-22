import { create } from 'zustand'
import { devtools } from 'zustand/middleware'

/**
 * - `idle`: no socket was asked for, or it closed normally.
 * - `connecting`: the first attempt after entering an app route.
 * - `reconnecting`: the connection dropped and the automatic retries are running.
 * - `offline`: we stopped retrying. It stays `offline` during a single manual attempt (`retrying`).
 */
export type ConnectionStatus = 'idle' | 'connecting' | 'connected' | 'reconnecting' | 'offline'

/**
 * - `lost`: all automatic retries failed. `stillLost`: a manual attempt failed too.
 * - `clientError`: the server rejected something we sent (1008, 1009), a bug in this app.
 * - `outdated`: the server speaks another protocol version (4000).
 * - `replaced`: the same Guest connected in another tab or on another device (4001).
 */
export type ConnectionDialog = 'lost' | 'stillLost' | 'clientError' | 'outdated' | 'replaced'

interface ConnectionState {
  /** Anything that sends to the server (Create, Join) must be disabled unless this is `connected`. */
  status: ConnectionStatus
  /** The modal to show. `offline` without one means the player chose to go on offline. */
  dialog: ConnectionDialog | null
  /** Whether a single attempt is running while `offline`. */
  retrying: boolean
  /** `CloseEvent.code` of the last close (see CLOSE_CODES in src/socket/protocol.ts); null if there was none. */
  lastCloseCode: number | null
  /** Latest `Ping` round-trip time in milliseconds. */
  roundTripMs: number | null
}

/**
 * State of the one app-wide game socket. Written by the socket client (src/socket/socket.ts) from
 * outside React with `useConnectionStore.setState(...)`; components only read it.
 */
export const useConnectionStore = create<ConnectionState>()(
  devtools(
    (): ConnectionState => ({
      status: 'idle',
      dialog: null,
      retrying: false,
      lastCloseCode: null,
      roundTripMs: null,
    }),
    { name: 'connection', enabled: import.meta.env.DEV },
  ),
)
