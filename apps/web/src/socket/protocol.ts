// The game WebSocket protocol as a discriminated union.
//
// The message types are generated from the C# records in backend/game/Game.Messages (Tapper,
// `task gen`), but Tapper does not emit the "type" discriminator that System.Text.Json writes, so
// this file adds it by hand. Two tests keep it honest:
// - backend GameMessageTests: every discriminator is the record name in camelCase.
// - protocol.test.ts: every generated message type has an entry in MESSAGE_TYPES below, and
//   CLOSE_CODES and PROTOCOL_VERSION match the C# GameCloseCode enum and GameProtocol.Version.
import type { Identify, Ping, ServerHello } from '@/gen/game-messages'

/** The wire protocol version we speak. Copied from the C# GameProtocol.Version (tested, see above). */
export const PROTOCOL_VERSION = 1

/** Discriminator value → generated message type. Add a line for each new message record. */
interface MessageTypes {
  identify: Identify
  serverHello: ServerHello
  ping: Ping
}

export type GameMessageType = keyof MessageTypes

/** Any message on the game socket, narrowed by `type`, e.g. `if (msg.type === 'ping') msg.sentAt`. */
export type GameMessage = {
  [K in GameMessageType]: { type: K } & MessageTypes[K]
}[GameMessageType]

// A Record over GameMessageType: the compiler fails if a key is missing or unknown.
const KNOWN: Record<GameMessageType, true> = { identify: true, serverHello: true, ping: true }

/** Every discriminator value the web app understands. */
export const MESSAGE_TYPES = Object.keys(KNOWN) as GameMessageType[]

/** Parses one socket frame; undefined when it is not JSON or its `type` is unknown. */
export function parseGameMessage(data: string): GameMessage | undefined {
  try {
    const value: unknown = JSON.parse(data)
    if (typeof value !== 'object' || value === null || !('type' in value)) return undefined
    return MESSAGE_TYPES.includes(value.type as GameMessageType)
      ? (value as GameMessage)
      : undefined
  } catch {
    return undefined
  }
}

/**
 * Codes the server closes the socket with (`CloseEvent.code`). Copied from the C# GameCloseCode enum
 * because Tapper can only emit it as a TS `enum`, which `erasableSyntaxOnly` forbids.
 */
export const CLOSE_CODES = {
  /** The connection ended normally. Do nothing. */
  normal: 1000,
  /** The server is shutting down. Reconnect later. */
  goingAway: 1001,
  /** Missing, late, malformed or invalid identify, an unparseable frame or an unknown type: a client bug. */
  policyViolation: 1008,
  /** A message over the server's size limit: a client bug. */
  messageTooBig: 1009,
  /** The server failed while handling a message. Reconnecting may help. */
  internalError: 1011,
  /** The protocol version is not the server's: reload the app. */
  unsupportedProtocol: 4000,
  /** The same player connected again elsewhere. Don't reconnect. */
  replaced: 4001,
} as const

export type CloseCode = (typeof CLOSE_CODES)[keyof typeof CLOSE_CODES]
