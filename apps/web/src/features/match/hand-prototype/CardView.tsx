import { animate, type MotionValue, motion, useMotionValue, useTransform } from 'motion/react'
import { memo, type RefObject, useLayoutEffect, useRef } from 'react'
import type { Card } from '@/gen/game-messages'
import { label, rankIndex, SUIT_SYMBOL } from './cards'
import type { Target } from './layout'

export type Feel = 'settle' | 'lift' | 'throw'

// Starting values from the old game: stiff under the finger, medium going home, soft once thrown.
const SPRINGS = {
  lift: { type: 'spring', stiffness: 900, damping: 54 },
  settle: { type: 'spring', stiffness: 480, damping: 38 },
  throw: { type: 'spring', stiffness: 200, damping: 24 },
} as const

export interface Shared {
  dragX: MotionValue<number>
  dragY: MotionValue<number>
  scroll: MotionValue<number>
  /** Finger speed at the last release, px/s. */
  release: RefObject<{ x: number; y: number }>
}

interface Props {
  card: Card
  target: Target
  feel: Feel
  /** Follows the finger. */
  held: boolean
  /** Moves with the sideways-scrolling hand. */
  scrolls: boolean
  dim: boolean
  mark: 'none' | 'taken' | 'armed'
  from: { x: number; y: number }
  delay: number
  still: boolean
  shared: Shared
}

export const CardView = memo(function CardView(props: Props) {
  const { card, target, feel, held, scrolls, dim, mark, from, delay, still, shared } = props
  const x = useMotionValue(from.x)
  const y = useMotionValue(from.y)
  const rotate = useMotionValue(0)
  const scale = useMotionValue(0.7)
  const flags = useRef({ held: false, scrolls: false })
  const firstRun = useRef(true)

  // The card's own spring plus whatever carries it (finger, scrolled hand). The finger part is set directly, so a
  // held card never lags behind the thumb while its own spring is still finishing.
  const shownX = useTransform([x, shared.dragX, shared.scroll], ([own, drag, scroll]: number[]) => {
    return own + (flags.current.held ? drag : 0) - (flags.current.scrolls ? scroll : 0)
  })
  const shownY = useTransform([y, shared.dragY], ([own, drag]: number[]) => {
    return own + (flags.current.held ? drag : 0)
  })

  useLayoutEffect(() => {
    const was = flags.current
    const carried = (f: { held: boolean; scrolls: boolean }) => ({
      x: (f.held ? shared.dragX.get() : 0) - (f.scrolls ? shared.scroll.get() : 0),
      y: f.held ? shared.dragY.get() : 0,
    })
    const before = carried(was)
    const now = { held, scrolls }
    const after = carried(now)
    const speed =
      was.held && !held ? shared.release.current : { x: x.getVelocity(), y: y.getVelocity() }
    flags.current = now
    // Hand the carried distance over to the card's own spring, so it neither jumps nor loses speed.
    if (before.x !== after.x) x.set(x.get() + before.x - after.x)
    if (before.y !== after.y) y.set(y.get() + before.y - after.y)

    const spring = still
      ? { duration: 0 }
      : { ...SPRINGS[feel], delay: firstRun.current ? delay : 0 }
    firstRun.current = false
    const running = [
      animate(x, target.x, { ...spring, velocity: speed.x }),
      animate(y, target.y, { ...spring, velocity: speed.y }),
      animate(rotate, target.rotate, spring),
      animate(scale, target.scale, spring),
    ]
    return () => {
      for (const a of running) a.stop()
    }
  }, [
    target.x,
    target.y,
    target.rotate,
    target.scale,
    held,
    scrolls,
    feel,
    still,
    delay,
    shared,
    x,
    y,
    rotate,
    scale,
  ])

  const red = card.suit === 'hearts' || card.suit === 'diamonds'
  return (
    <motion.div
      className="card"
      data-card={`${card.rank}-${card.suit}`}
      data-red={red || undefined}
      data-dim={dim || undefined}
      data-mark={mark}
      style={{ x: shownX, y: shownY, rotate, scale, zIndex: target.z }}
    >
      <span className="corner">
        <b>{label(rankIndex(card))}</b>
        <i>{SUIT_SYMBOL[card.suit]}</i>
      </span>
      <span className="pip">{SUIT_SYMBOL[card.suit]}</span>
    </motion.div>
  )
})
