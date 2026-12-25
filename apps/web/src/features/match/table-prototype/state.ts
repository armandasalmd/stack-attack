import type { Card } from '@/gen/game-messages'
import { DECK, idOf, rankIndex } from '../hand-prototype/cards'
import {
  deal,
  type HandSize,
  type Playable,
  playableRanks,
  refill,
} from '../hand-prototype/fake-server'

// PROTOTYPE (issue #60): a fake match, just enough to see a table move. No rules here: the game service owns those.

export const NAMES = ['You', 'Brave Otter', 'Calm Fox', 'Quick Owl', 'Sly Hare']
export const STACK_KEPT = 5

export interface Seat {
  name: string
  /** Cards in hand. For you, the real hand is `Match.hand`. */
  hand: number
  /** Face-up Reserve cards. */
  up: Card[]
  /** Blind Reserve cards left. */
  down: number
  /** 1st, 2nd, ... once finished. */
  place: number | null
}

export interface StackCard {
  card: Card
  rotate: number
  dx: number
  dy: number
  order: number
}

export interface Match {
  seats: Seat[]
  hand: Card[]
  stack: StackCard[]
  stackCount: number
  draw: number
  burned: number
  /** Seat whose turn it is. -1 while the server is deciding after your play. */
  turn: number
  playable: Set<number>
  message: string
  /** Counts every move, so a timer can restart. */
  moves: number
  /** Opponent opened by touch (focus layout). */
  peek: number | null
  /** Seat that moved last. */
  last: number | null
}

const shuffled = <T>(items: T[]) =>
  items
    .map((item) => [Math.random(), item] as const)
    .sort((a, b) => a[0] - b[0])
    .map(([, item]) => item)

export function newMatch(players: number, size: HandSize, how: Playable): Match {
  const hand = deal(size)
  const seats: Seat[] = NAMES.slice(0, players).map((name, i) => ({
    name,
    hand: i === 0 ? hand.length : 3,
    up: shuffled(DECK).slice(0, 3),
    down: 3,
    place: null,
  }))
  return {
    seats,
    hand,
    stack: [],
    stackCount: 0,
    draw: 34 - players * 3,
    burned: 0,
    turn: 0,
    playable: playableRanks(hand, how),
    message: 'Your turn',
    moves: 0,
    peek: null,
    last: null,
  }
}

/** Next seat in turn order that has not finished. */
export function nextTurn(seats: Seat[], from: number): number {
  for (let step = 1; step <= seats.length; step++) {
    const i = (from + step) % seats.length
    if (seats[i].place === null) return i
  }
  return 0
}

const landed = (card: Card, order: number): StackCard => ({
  card,
  rotate: Math.random() * 24 - 12,
  dx: Math.random() * 14 - 7,
  dy: Math.random() * 10 - 5,
  order,
})

/** What an opponent does on their turn: usually plays one card, sometimes picks up, now and then burns. */
export function opponentMove(m: Match): Match {
  const seats = m.seats.map((s) => ({ ...s }))
  const seat = seats[m.turn]
  let { stack, stackCount, draw, burned } = m
  let message: string
  if (stackCount > 0 && Math.random() < 0.2) {
    seat.hand += stackCount
    message = `${seat.name} picked up ${stackCount}`
    stack = []
    stackCount = 0
  } else {
    const taken = new Set([...m.hand, ...stack.map((s) => s.card)].map(idOf))
    const card = shuffled(DECK.filter((c) => !taken.has(idOf(c))))[0]
    if (draw > 0) draw -= 1
    else seat.hand = Math.max(1, seat.hand - 1)
    stack = [...stack, landed(card, m.moves + 1000)].slice(-STACK_KEPT)
    stackCount += 1
    message = `${seat.name} played a ${NAMES_OF_RANK[rankIndex(card)]}`
    if (rankIndex(card) === 8 || m.moves % 5 === 4) {
      burned += stackCount
      stack = []
      stackCount = 0
      message += ' and burned the pile'
    }
  }
  const turn = nextTurn(seats, m.turn)
  return {
    ...m,
    seats,
    stack,
    stackCount,
    draw,
    burned,
    message,
    turn,
    last: m.turn,
    moves: m.moves + 1,
  }
}

const NAMES_OF_RANK = ['2', '3', '4', '5', '6', '7', '8', '9', '10', 'Jack', 'Queen', 'King', 'Ace']

/** After your cards landed: draw back up, pass the turn. */
export function afterMyPlay(m: Match, size: HandSize, how: Playable): Match {
  const hand = refill(
    m.hand,
    size,
    m.stack.map((s) => s.card),
  )
  const drawn = Math.min(m.draw, hand.length - m.hand.length)
  const trimmed = hand.slice(0, m.hand.length + drawn)
  const seats = m.seats.map((s, i) => (i === 0 ? { ...s, hand: trimmed.length } : s))
  return {
    ...m,
    seats,
    hand: trimmed,
    draw: m.draw - drawn,
    playable: playableRanks(trimmed, how),
    turn: nextTurn(seats, 0),
    moves: m.moves + 1,
  }
}

/** You pick up the Stack. */
export function afterMyPickUp(m: Match, how: Playable): Match {
  const hand = [...m.hand, ...m.stack.map((s) => s.card)]
  const seats = m.seats.map((s, i) => (i === 0 ? { ...s, hand: hand.length } : s))
  return {
    ...m,
    seats,
    hand,
    stack: [],
    stackCount: 0,
    playable: playableRanks(hand, how),
    message: 'You picked up the pile',
    turn: nextTurn(seats, 0),
    moves: m.moves + 1,
  }
}

export function finishOpponent(m: Match): Match {
  const open = m.seats.findIndex((s, i) => i > 0 && s.place === null)
  if (open < 1 || m.seats.filter((s) => s.place === null).length <= 2) return m
  const place = m.seats.filter((s) => s.place !== null).length + 1
  const seats = m.seats.map((s, i) => (i === open ? { ...s, place, hand: 0, up: [], down: 0 } : s))
  const turn = m.turn === open ? nextTurn(seats, open) : m.turn
  return { ...m, seats, turn, message: `${m.seats[open].name} is out`, moves: m.moves + 1 }
}
