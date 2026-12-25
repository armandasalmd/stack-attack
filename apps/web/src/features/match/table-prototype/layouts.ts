// PROTOTYPE (issue #60): where everything sits for each layout. All numbers are stage pixels (0,0 is the stage's top left).

export type LayoutKey = 'arc' | 'strip' | 'focus'

export interface Rect {
  x: number
  y: number
  w: number
  h: number
}

export interface Geometry {
  /** Opponents in turn order, clockwise from you. */
  seats: Rect[]
  /** Middle of the Stack, and how much bigger or smaller than a hand card it is drawn. */
  stack: { x: number; y: number; scale: number }
  draw: Rect
  burned: Rect
  /** Focus layout only: the open panel for one opponent. */
  detail: Rect | null
  /** Your Reserve, and the row with the prompt and the action button. */
  row: Rect
  reserve: Rect
  /** The Stack plus a margin: the part of the screen that takes the Pick up slide. */
  stackZone: Rect
  /** The table region ran out of height: something overlaps. */
  fits: boolean
  /** Bottom of the table region (stage y), for reference. */
  tableBottom: number
}

export const BAR = 26
export const ROW_H = 58
const GAP = 4
const clamp = (v: number, lo: number, hi: number) => Math.min(hi, Math.max(lo, v))

/**
 * @param k opponents, 1 to 4
 * @param handTop top edge of the hand (stage y)
 * @param cw card width of the hand, so the Stack matches it
 */
export function geometry(
  key: LayoutKey,
  k: number,
  W: number,
  handTop: number,
  cw: number,
  ch: number,
): Geometry {
  const cx = W / 2
  const row: Rect = { x: 6, y: handTop - ROW_H - 6, w: W - 12, h: ROW_H }
  const reserve: Rect = { x: row.x + 6, y: row.y + 4, w: 92, h: row.h - 8 }
  const tableBottom = row.y - GAP
  const y0 = BAR + 1

  let seats: Rect[] = []
  let detail: Rect | null = null
  let topBottom = y0 // bottom of everything in the middle column
  let sideBottom = y0 // bottom of everything at the sides
  let maxScale = 1

  if (key === 'arc') {
    const w = 100
    const h = 64
    maxScale = 0.95
    if (k === 1) seats = [{ x: cx - w / 2, y: y0, w, h }]
    if (k === 2)
      seats = [
        { x: cx - w - GAP, y: y0, w, h },
        { x: cx + GAP, y: y0, w, h },
      ]
    if (k === 3)
      seats = [
        { x: 4, y: y0 + 30, w, h },
        { x: cx - w / 2, y: y0, w, h },
        { x: W - w - 4, y: y0 + 30, w, h },
      ]
    if (k === 4)
      seats = [
        { x: 4, y: y0 + h + 8, w, h },
        { x: cx - w - GAP, y: y0, w, h },
        { x: cx + GAP, y: y0, w, h },
        { x: W - w - 4, y: y0 + h + 8, w, h },
      ]
    topBottom = y0 + h
    sideBottom = Math.max(...seats.map((s) => s.y + s.h))
  }

  if (key === 'strip') {
    const h = 78
    const w = Math.min(112, (W - 8 - GAP * (k - 1)) / k)
    const left = (W - (w * k + GAP * (k - 1))) / 2
    seats = Array.from({ length: k }, (_, i) => ({ x: left + i * (w + GAP), y: y0, w, h }))
    topBottom = sideBottom = y0 + h
    maxScale = 1.15
  }

  if (key === 'focus') {
    const h = 46
    const w = Math.min(96, (W - 8 - GAP * (k - 1)) / k)
    const left = (W - (w * k + GAP * (k - 1))) / 2
    seats = Array.from({ length: k }, (_, i) => ({ x: left + i * (w + GAP), y: y0, w, h }))
    detail = { x: 6, y: y0 + h + GAP, w: W - 12, h: 54 }
    topBottom = sideBottom = detail.y + detail.h
    maxScale = 1.3
  }

  // The Stack takes the room that is left, down to the thumb's side of the table.
  const free = tableBottom - topBottom - 10
  const scale = clamp(free / ch, 0.6, maxScale)
  const sh = ch * scale
  const sw = cw * scale
  let cy = tableBottom - sh / 2 - 4
  // Arc: beside the side seats the middle is narrow, so keep clear of them.
  const clearOf = key === 'arc' && k >= 3 ? sideBottom : topBottom
  cy = Math.max(cy, clearOf + 6 + sh / 2)
  // Piles hang a label under them.
  const fits = Math.max(cy + sh / 2, cy + (ch * 0.62) / 2 + 13) <= tableBottom + 4

  const pw = cw * 0.62
  const ph = ch * 0.62
  const draw: Rect = { x: cx - sw / 2 - 12 - pw, y: cy - ph / 2, w: pw, h: ph }
  const burned: Rect = { x: cx + sw / 2 + 12, y: cy - ph / 2, w: pw, h: ph }
  const stackZone: Rect = { x: cx - sw / 2 - 12, y: cy - sh / 2 - 12, w: sw + 24, h: sh + 24 }
  return {
    seats,
    stack: { x: cx, y: cy, scale },
    draw,
    burned,
    detail,
    row,
    reserve,
    stackZone,
    fits,
    tableBottom,
  }
}
