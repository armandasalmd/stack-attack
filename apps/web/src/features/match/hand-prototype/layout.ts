import { type Column, idOf } from './cards'
import type { Hit, Landing } from './gesture'

export type Variant = 'browse' | 'two-rows' | 'scroll'

export interface Target {
  x: number
  y: number
  rotate: number
  scale: number
  z: number
}

interface Zone {
  rank: number
  /** Position in the row, for z order. */
  index: number
  x0: number
  x1: number
  /** Top edge of each card, back card first. */
  tops: number[]
  rotate: number
  playable: boolean
}

export interface HandLayout {
  cardW: number
  cardH: number
  /** One entry per row of columns, front row first. */
  rows: Zone[][]
  top: number
  maxScroll: number
}

const EDGE = 8

function spread(
  columns: Column[],
  width: number,
  cardW: number,
  playable: Set<number>,
  favour: number,
) {
  const weights = columns.slice(0, -1).map((c) => (playable.has(c.rank) ? favour : 1))
  const total = weights.reduce((a, b) => a + b, 0) || 1
  const room = width - 2 * EDGE - cardW
  const steps = weights.map((w) => Math.min(cardW + 6, (room * w) / total))
  const used = steps.reduce((a, b) => a + b, 0) + cardW
  let x = (width - used) / 2
  return columns.map((column, i) => {
    const x0 = x
    x += steps[i] ?? cardW
    return { column, x0, x1: x }
  })
}

/** Where the hand rests. The visible part of each card is its touch zone. */
export function restingHand(
  variant: Variant,
  columns: Column[],
  playable: Set<number>,
  width: number,
  height: number,
  bottomGap: number,
): HandLayout {
  const n = columns.length
  const bottom = height - bottomGap

  const zones = (
    placed: { column: Column; x0: number; x1: number }[],
    frontTop: number,
    peek: number,
    fan: number,
  ): Zone[] =>
    placed.map(({ column, x0, x1 }, index) => {
      const t = placed.length > 1 ? (index / (placed.length - 1)) * 2 - 1 : 0
      const drop = fan * 1.6 * t * t
      const rows = column.cards.length
      return {
        rank: column.rank,
        index,
        x0,
        x1,
        rotate: fan * t,
        tops: column.cards.map((_, r) => frontTop + drop - (rows - 1 - r) * peek),
        playable: playable.has(column.rank),
      }
    })
  const topOf = (row: Zone[]) => Math.min(...row.map((z) => z.tops[0]), bottom)

  if (variant === 'scroll') {
    const cardW = 72
    const cardH = 102
    const step = 56
    const content = 2 * EDGE + step * (n - 1) + cardW
    const start = Math.max(EDGE, (width - content) / 2 + EDGE)
    const placed = columns.map((column, i) => ({
      column,
      x0: start + i * step,
      x1: start + (i + 1) * step + (i === n - 1 ? cardW - step : 0),
    }))
    const row = zones(placed, bottom - cardH, 28, 0)
    return { cardW, cardH, rows: [row], top: topOf(row), maxScroll: Math.max(0, content - width) }
  }

  const cardW = n <= 4 ? 84 : n <= 7 ? 72 : 62
  const cardH = Math.round(cardW * 1.42)

  if (variant === 'two-rows' && n > 7) {
    const split = Math.floor(n / 2)
    const front = zones(
      spread(columns.slice(split), width, cardW, playable, 1),
      bottom - cardH,
      24,
      0,
    )
    const backTop = topOf(front) - Math.round(cardH * 0.62)
    const back = zones(spread(columns.slice(0, split), width, cardW, playable, 1), backTop, 24, 0)
    return { cardW, cardH, rows: [front, back], top: topOf(back), maxScroll: 0 }
  }

  const favour = variant === 'browse' ? 1.9 : 1
  const row = zones(
    spread(columns, width, cardW, playable, favour),
    bottom - cardH - 6,
    26,
    Math.min(5, n),
  )
  return { cardW, cardH, rows: [row], top: topOf(row), maxScroll: 0 }
}

export function hitTest(hand: HandLayout, x: number, y: number): Hit {
  const nearest = (row: Zone[]) => row.find((z) => x < z.x1) ?? row[row.length - 1]
  let zone = nearest(hand.rows[0])
  const back = hand.rows[1]
  // Two rows: above the front column's cards, the finger is on the back row.
  if (back && y < zone.tops[0]) zone = nearest(back)
  const above = zone.tops.findIndex(
    (top, i) => y < (zone.tops[i + 1] ?? Number.POSITIVE_INFINITY) && y >= top,
  )
  return {
    rank: zone.rank,
    row: above === -1 ? 0 : above,
    rows: zone.tops.length,
    playable: zone.playable,
  }
}

/** The card you can see at a point, or the nearest one just outside the hand. */
export function landOnCard(hand: HandLayout, x: number, y: number): Landing {
  let best: { zone: Zone; row: number; distance: number } | null = null
  // Topmost card first, so a covered part of a card is never picked: front row, then right to left, front to back.
  for (const zones of hand.rows) {
    for (const zone of [...zones].reverse()) {
      for (let row = zone.tops.length - 1; row >= 0; row--) {
        const distance = distanceToCard(hand, zone, row, x, y)
        if (!best || distance < best.distance) best = { zone, row, distance }
      }
    }
  }
  const front = hand.rows[0]
  const below = y > Math.max(...front.map((z) => z.tops[z.tops.length - 1])) + hand.cardH / 2
  // Under the cards the strips are what lines up with the finger.
  if (!best || (best.distance > 0 && below)) return { hit: hitTest(hand, x, y), shift: 0 }
  const { zone, row } = best
  return {
    hit: { rank: zone.rank, row, rows: zone.tops.length, playable: zone.playable },
    shift: Math.min(zone.x1 - 1, Math.max(zone.x0, x)) - x,
  }
}

/** 0 inside the card. Cards turn about their centre, so turn the point back instead. */
function distanceToCard(hand: HandLayout, zone: Zone, row: number, x: number, y: number) {
  const a = (-zone.rotate * Math.PI) / 180
  const dx = x - (zone.x0 + hand.cardW / 2)
  const dy = y - (zone.tops[row] + hand.cardH / 2)
  const outX = Math.abs(dx * Math.cos(a) - dy * Math.sin(a)) - hand.cardW / 2
  const outY = Math.abs(dx * Math.sin(a) + dy * Math.cos(a)) - hand.cardH / 2
  return Math.hypot(Math.max(0, outX), Math.max(0, outY))
}

export interface Lifted {
  rank: number
  count: number
  why: 'browse' | 'slide' | 'selected'
}

/** Resting places plus whatever is lifted: the browsed column, the cards being slid, the selected cards. */
export function placeHand(
  variant: Variant,
  hand: HandLayout,
  columns: Column[],
  lifted: Lifted | null,
  width: number,
): Map<string, Target> {
  const byRank = new Map(columns.map((c) => [c.rank, c]))
  const big = variant === 'browse' && lifted !== null && lifted.why !== 'selected'
  const places = new Map<string, Target>()
  hand.rows.forEach((row, rowIndex) => {
    const active = row.find((z) => z.rank === lifted?.rank && z.playable)
    for (const zone of row) {
      const cards = byRank.get(zone.rank)?.cards ?? []
      const isActive = zone === active && lifted !== null
      const push = big && active && zone !== active ? Math.sign(zone.index - active.index) * 10 : 0
      cards.forEach((card, r) => {
        const z = (rowIndex === 0 ? 400 : 300) + zone.index * 5 + r
        if (!isActive || r >= lifted.count) {
          places.set(idOf(card), {
            x: zone.x0 + push,
            y: zone.tops[r],
            rotate: zone.rotate,
            scale: 1,
            z,
          })
          return
        }
        const centred = (zone.x0 + zone.x1 - hand.cardW) / 2
        const x = big ? Math.min(width - hand.cardW - 14, Math.max(14, centred)) : zone.x0
        // Lift the front-most taken card clear of the thumb and open the column so each rank stays readable.
        const lead = zone.tops[lifted.count - 1] - (big ? 62 : 28)
        places.set(idOf(card), {
          x,
          y: lead - (lifted.count - 1 - r) * (big ? 36 : 28),
          rotate: 0,
          scale: big ? 1.2 : 1.06,
          z: (lifted.why === 'slide' ? 1000 : 600) + r,
        })
      })
    }
  })
  return places
}
