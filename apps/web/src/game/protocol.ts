// The game WebSocket protocol as a discriminated union.
//
// The message types are generated from the C# records in backend/game/Game.Messages (Tapper,
// `task gen`), but Tapper does not emit the "type" discriminator that System.Text.Json writes, so
// this file adds it by hand. Two tests keep it honest:
// - backend GameMessageTests: every discriminator is the record name in camelCase.
// - protocol.test.ts: every generated message type has an entry in MESSAGE_TYPES below.
import type { Ping, ServerHello } from '@/gen/game-messages/StackAttack.Game.Messages'

/** Discriminator value → generated message type. Add a line for each new message record. */
interface MessageTypes {
  serverHello: ServerHello
  ping: Ping
}

export type GameMessageType = keyof MessageTypes

/** Any message on the game socket, narrowed by `type`, e.g. `if (msg.type === 'ping') msg.sentAt`. */
export type GameMessage = {
  [K in GameMessageType]: { type: K } & MessageTypes[K]
}[GameMessageType]

// A Record over GameMessageType: the compiler fails if a key is missing or unknown.
const KNOWN: Record<GameMessageType, true> = { serverHello: true, ping: true }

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
