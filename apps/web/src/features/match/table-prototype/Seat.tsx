import type { Card } from '@/gen/game-messages'
import { label, rankIndex, SUIT_SYMBOL } from '../hand-prototype/cards'
import type { Seat } from './state'

// PROTOTYPE (issue #60): opponent seats and the Reserve, drawn small. Plain DOM, no animation.

const PLACES = ['', '1st', '2nd', '3rd', '4th', '5th']

export function Mini({ card, w }: { card: Card; w: number }) {
  const red = card.suit === 'hearts' || card.suit === 'diamonds'
  return (
    <span
      className="mini"
      data-red={red || undefined}
      style={{ width: w, height: Math.round(w * 1.4), fontSize: Math.max(10, w * 0.56) }}
    >
      <b>{label(rankIndex(card))}</b>
      <i>{SUIT_SYMBOL[card.suit]}</i>
    </span>
  )
}

/** Three Face-up cards, each on top of a Blind card that peeks out underneath. */
export function Reserve({ up, down, w }: { up: Card[]; down: number; w: number }) {
  const h = Math.round(w * 1.4)
  const peek = Math.max(6, Math.round(w * 0.3))
  const count = Math.max(up.length, down)
  return (
    <div className="reserve" style={{ height: h + peek }}>
      {Array.from({ length: count }, (_, i) => (
        // biome-ignore lint/suspicious/noArrayIndexKey: three fixed columns
        <div className="col" key={i} style={{ width: w }}>
          {i < down && <span className="mini back" style={{ width: w, height: h, top: peek }} />}
          {up[i] && <Mini card={up[i]} w={w} />}
        </div>
      ))}
    </div>
  )
}

export function HandCount({ n }: { n: number }) {
  return (
    <span className="count" title="Cards in hand">
      <span className="mini back tiny" />
      {n}
    </span>
  )
}

export function Done({ place }: { place: number }) {
  return <span className="done">{PLACES[place]} ✓</span>
}

interface SeatProps {
  seat: Seat
  turn: boolean
  /** Restart key for the timer bar. */
  moves: number
  /** Width of one Reserve card. */
  mini: number
  /** Compact: name and count only, as in the focus strip. */
  chip?: boolean
  open?: boolean
  onTap?: () => void
  style: React.CSSProperties
}

export function SeatView({ seat, turn, moves, mini, chip, open, onTap, style }: SeatProps) {
  const done = seat.place !== null
  const body = chip ? (
    <>
      <span className="who">
        <b className="name">{seat.name}</b>
      </span>
      <span className="chipline">
        {done ? <Done place={seat.place ?? 1} /> : <HandCount n={seat.hand} />}
        {!done && (
          <span className="pips" title="Reserve cards left">
            {Array.from({ length: seat.up.length }, (_, i) => (
              // biome-ignore lint/suspicious/noArrayIndexKey: fixed pips
              <i key={i} />
            ))}
          </span>
        )}
      </span>
    </>
  ) : (
    <>
      <span className="who">
        <b className="name">{seat.name}</b>
        {done ? <Done place={seat.place ?? 1} /> : <HandCount n={seat.hand} />}
      </span>
      {!done && <Reserve up={seat.up} down={seat.down} w={mini} />}
    </>
  )
  const Tag = onTap ? 'button' : 'div'
  return (
    <Tag
      type={onTap ? 'button' : undefined}
      className="seat glass"
      data-turn={turn || undefined}
      data-done={done || undefined}
      data-open={open || undefined}
      data-chip={chip || undefined}
      onClick={onTap}
      style={style}
    >
      {body}
      {turn && (
        <span className="timer" key={moves} style={{ '--ms': '1.3s' } as React.CSSProperties} />
      )}
    </Tag>
  )
}
