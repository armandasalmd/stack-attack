import { create } from 'zustand'
import { devtools } from 'zustand/middleware'

/** `idle` means no socket was asked for yet; `offline` means we stopped retrying. */
export type ConnectionStatus = 'idle' | 'connecting' | 'connected' | 'reconnecting' | 'offline'

interface ConnectionState {
  status: ConnectionStatus
  /** `CloseEvent.code` of the last close (see CLOSE_CODES in src/game/protocol.ts). */
  lastCloseCode: number | null
  /** Latest `Ping` round-trip time in milliseconds. */
  roundTripMs: number | null
}

/**
 * State of the one app-wide game socket. Written by the socket client (#32) from outside React with
 * `useConnectionStore.setState(...)`; components only read it.
 */
export const useConnectionStore = create<ConnectionState>()(
  devtools((): ConnectionState => ({ status: 'idle', lastCloseCode: null, roundTripMs: null }), {
    name: 'connection',
    enabled: import.meta.env.DEV,
  }),
)
