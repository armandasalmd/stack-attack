import type { Card } from '@/gen/game-messages'

export const RANKS = [
  'two',
  'three',
  'four',
  'five',
  'six',
  'seven',
  'eight',
  'nine',
  'ten',
  'jack',
  'queen',
  'king',
  'ace',
] as const
const SUITS = ['clubs', 'diamonds', 'hearts', 'spades'] as const
const LABELS = ['2', '3', '4', '5', '6', '7', '8', '9', '10', 'J', 'Q', 'K', 'A']
const NAMES = ['2', '3', '4', '5', '6', '7', '8', '9', '10', 'Jack', 'Queen', 'King', 'Ace']
const COUNTS = ['no', 'one', 'two', 'three', 'four']

export const SUIT_SYMBOL = { clubs: '♣', diamonds: '♦', hearts: '♥', spades: '♠' } as const

export const DECK: Card[] = RANKS.flatMap((rank) => SUITS.map((suit) => ({ rank, suit })))
export const idOf = (c: Card) => `${c.rank}-${c.suit}`
export const rankIndex = (c: Card) => RANKS.indexOf(c.rank)
export const label = (rank: number) => LABELS[rank]
export const describe = (rank: number, count: number) =>
  `${COUNTS[count]} ${NAMES[rank]}${count > 1 ? 's' : ''}`

export interface Column {
  rank: number
  /** Back of the column (highest on screen) first. */
  cards: Card[]
}

export function toColumns(hand: Card[]): Column[] {
  const columns: Column[] = []
  for (let rank = 0; rank < RANKS.length; rank++) {
    const cards = hand.filter((c) => rankIndex(c) === rank)
    if (cards.length) columns.push({ rank, cards })
  }
  return columns
}
