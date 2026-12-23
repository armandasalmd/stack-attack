import type { Card } from '@/gen/game-messages'
import { DECK, idOf, rankIndex, toColumns } from './cards'

// Stands in for the game service. "Playable" is made up: everything from a random rank upwards. No rules here.

export type Playable = 'all' | 'half' | 'few'
export type HandSize = 3 | 7 | 15 | 22

export interface Goal {
  rank: number
  count: number
}

const pick = <T>(items: T[]) => items[Math.floor(Math.random() * items.length)]
const shuffled = <T>(items: T[]) =>
  items
    .map((item) => [Math.random(), item] as const)
    .sort((a, b) => a[0] - b[0])
    .map(([, item]) => item)

// Cards per rank for the first deal, so each size has pairs, threes or fours to try.
const DEALS: Record<HandSize, number[]> = {
  3: [2, 1],
  7: [1, 3, 1, 2],
  15: [2, 1, 3, 1, 2, 1, 2, 1, 2],
  22: [2, 1, 3, 1, 2, 1, 4, 1, 2, 1, 2, 1, 1],
}

export function deal(size: HandSize): Card[] {
  const ranks = shuffled([...Array(13).keys()])
    .slice(0, DEALS[size].length)
    .sort((a, b) => a - b)
  return ranks.flatMap((rank, i) =>
    shuffled(DECK.filter((c) => rankIndex(c) === rank)).slice(0, DEALS[size][i]),
  )
}

/** Tops the hand up to its size, so a test keeps the same crowding from play to play. */
export function refill(hand: Card[], size: HandSize, onTable: Card[]): Card[] {
  const taken = new Set([...hand, ...onTable].map(idOf))
  const deck = shuffled(DECK.filter((c) => !taken.has(idOf(c))))
  return [...hand, ...deck.slice(0, Math.max(0, size - hand.length))]
}

export function playableRanks(hand: Card[], how: Playable): Set<number> {
  const ranks = toColumns(hand).map((c) => c.rank)
  if (how === 'all') return new Set(ranks)
  const share = how === 'half' ? 0.35 + Math.random() * 0.3 : 0.2
  return new Set(ranks.slice(-Math.max(1, Math.round(ranks.length * share))))
}

export function nextGoal(hand: Card[], playable: Set<number>): Goal {
  const column = pick(toColumns(hand).filter((c) => playable.has(c.rank)))
  return { rank: column.rank, count: 1 + Math.floor(Math.random() * column.cards.length) }
}
