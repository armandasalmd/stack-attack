// The game WebSocket protocol as a discriminated union.
//
// The message types are generated from the C# records in backend/game/Game.Messages (Tapper,
// `task gen`), but Tapper does not emit the "type" discriminator that System.Text.Json writes, so
// this file adds it by hand. Two tests keep it honest:
// - backend GameMessageTests: every discriminator is the record name in camelCase.
// - protocol.test.ts: every generated message type has an entry in MESSAGE_TYPES below, every
//   generated match event has one in MATCH_EVENT_TYPES, and
//   CLOSE_CODES and PROTOCOL_VERSION match the C# GameCloseCode enum and GameProtocol.Version.
import type {
  BlindCardFlipped,
  CardsDrawn,
  CardsPlayed,
  CardsSwapped,
  ConfirmSwap,
  CreateRoom,
  EndTurn,
  FlipBlindCard,
  Forfeit,
  Identify,
  IntentRejected,
  JoinRoom,
  LeaveRoom,
  MatchEnded,
  MatchFinished,
  MatchView,
  PickUp,
  Ping,
  PlayCards,
  PlayerFinished,
  PlayerForfeited,
  PlayStarted,
  RoomLeft,
  RoomState,
  ServerHello,
  SetReady,
  StackBurned,
  StackPickedUp,
  SwapCards,
  SwapConfirmed,
} from '@/gen/game-messages'

/** The wire protocol version we speak. Copied from the C# GameProtocol.Version (tested, see above). */
export const PROTOCOL_VERSION = 1

/** Discriminator value → generated message type. Add a line for each new message record. */
interface MessageTypes {
  identify: Identify
  serverHello: ServerHello
  ping: Ping
  createRoom: CreateRoom
  joinRoom: JoinRoom
  leaveRoom: LeaveRoom
  setReady: SetReady
  swapCards: SwapCards
  confirmSwap: ConfirmSwap
  playCards: PlayCards
  flipBlindCard: FlipBlindCard
  endTurn: EndTurn
  pickUp: PickUp
  forfeit: Forfeit
  intentRejected: IntentRejected
  roomState: RoomState
  roomLeft: RoomLeft
  // The generated events have no `type` either, so swap in the union below.
  matchView: Omit<MatchView, 'events'> & { events: MatchEvent[] }
  matchFinished: MatchFinished
}

/** Discriminator value → generated event type. Add a line for each new match event record. */
interface MatchEventTypes {
  playStarted: PlayStarted
  cardsSwapped: CardsSwapped
  swapConfirmed: SwapConfirmed
  blindCardFlipped: BlindCardFlipped
  cardsPlayed: CardsPlayed
  stackBurned: StackBurned
  stackPickedUp: StackPickedUp
  cardsDrawn: CardsDrawn
  playerFinished: PlayerFinished
  playerForfeited: PlayerForfeited
  matchEnded: MatchEnded
}

type MatchEventType = keyof MatchEventTypes

/** Something that happened in the match, narrowed by `type` like a message. */
export type MatchEvent = {
  [K in MatchEventType]: { type: K } & MatchEventTypes[K]
}[MatchEventType]

export type GameMessageType = keyof MessageTypes

/** Any message on the game socket, narrowed by `type`, e.g. `if (msg.type === 'ping') msg.sentAt`. */
export type GameMessage = {
  [K in GameMessageType]: { type: K } & MessageTypes[K]
}[GameMessageType]

// A Record over GameMessageType: the compiler fails if a key is missing or unknown.
const KNOWN: Record<GameMessageType, true> = {
  identify: true,
  serverHello: true,
  ping: true,
  createRoom: true,
  joinRoom: true,
  leaveRoom: true,
  setReady: true,
  swapCards: true,
  confirmSwap: true,
  playCards: true,
  flipBlindCard: true,
  endTurn: true,
  pickUp: true,
  forfeit: true,
  intentRejected: true,
  roomState: true,
  roomLeft: true,
  matchView: true,
  matchFinished: true,
}

const KNOWN_EVENTS: Record<MatchEventType, true> = {
  playStarted: true,
  cardsSwapped: true,
  swapConfirmed: true,
  blindCardFlipped: true,
  cardsPlayed: true,
  stackBurned: true,
  stackPickedUp: true,
  cardsDrawn: true,
  playerFinished: true,
  playerForfeited: true,
  matchEnded: true,
}

/** Every discriminator value the web app understands. */
export const MESSAGE_TYPES = Object.keys(KNOWN) as GameMessageType[]

/** Every discriminator value of an event in a match view. */
export const MATCH_EVENT_TYPES = Object.keys(KNOWN_EVENTS) as MatchEventType[]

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
