import { animate, useMotionValue, useReducedMotion } from 'motion/react'
import {
  type PointerEvent,
  useCallback,
  useEffect,
  useLayoutEffect,
  useMemo,
  useRef,
  useState,
} from 'react'
import type { Card } from '@/gen/game-messages'
import { CardView, type Feel, type Shared } from './CardView'
import { describe, idOf, label, rankIndex, toColumns } from './cards'
import {
  deal,
  type Goal,
  type HandSize,
  nextGoal,
  type Playable,
  playableRanks,
  refill,
} from './fake-server'
import * as gesture from './gesture'
import {
  hitTest,
  type Lifted,
  landOnCard,
  placeHand,
  restingHand,
  type Target,
  type Variant,
} from './layout'

const VARIANTS: { key: Variant; name: string; help: string }[] = [
  { key: 'browse', name: 'A. Browse, then slide', help: 'Move sideways, then slide up' },
  { key: 'two-rows', name: 'B. Two rows', help: 'Touch a card, slide up' },
  {
    key: 'scroll',
    name: 'C. Sideways scrolling',
    help: 'Swipe sideways, slide a card up',
  },
]
const SIZES: HandSize[] = [3, 7, 15, 22]
const REPLY_MS = 350
const STACK_KEPT = 5

interface StackCard {
  card: Card
  rotate: number
  dx: number
  dy: number
  order: number
}
interface Table {
  hand: Card[]
  stack: StackCard[]
  playable: Set<number>
  goal: Goal | null
}
interface Tally {
  right: number
  slips: number
  cancels: number
  times: number[]
}

function newTable(size: HandSize, playable: Playable): Table {
  const hand = deal(size)
  const ranks = playableRanks(hand, playable)
  return { hand, stack: [], playable: ranks, goal: nextGoal(hand, ranks) }
}

const variantFromHash = () =>
  VARIANTS.find((v) => `#${v.key}` === window.location.hash)?.key ?? 'browse'
const median = (xs: number[]) => [...xs].sort((a, b) => a - b)[Math.floor(xs.length / 2)] ?? 0

export function HandPrototype() {
  const [variant, setVariant] = useState<Variant>(variantFromHash)
  const [size, setSize] = useState<HandSize>(15)
  const [playable, setPlayable] = useState<Playable>('half')
  const [countBy, setCountBy] = useState<'touch' | 'pull'>('pull')
  const [pullStep, setPullStep] = useState(55)
  const [firstTouch, setFirstTouch] = useState<'card' | 'strip'>('card')
  const [playDistance, setPlayDistance] = useState(90)
  const [flickSpeed, setFlickSpeed] = useState(0.6)
  const [bottomGap, setBottomGap] = useState(36)
  const [rejectNext, setRejectNext] = useState(false)
  const [backdrop, setBackdrop] = useState<'warm' | 'cool'>('warm')
  const [open, setOpen] = useState(false)

  const [table, setTable] = useState(() => newTable(15, 'half'))
  const [touch, setTouch] = useState<
    (Omit<Lifted, 'why'> & { mode: string; armed: boolean }) | null
  >(null)
  const [selected, setSelected] = useState<Goal | null>(null)
  const [message, setMessage] = useState('')
  const [tallies, setTallies] = useState<Record<string, Tally>>({})
  const [copied, setCopied] = useState(false)

  const still = useReducedMotion() ?? false
  const stage = useRef<HTMLDivElement>(null)
  const [box, setBox] = useState({ w: 390, h: 700 })
  useLayoutEffect(() => {
    const el = stage.current
    if (!el) return
    const measure = () => setBox({ w: el.clientWidth, h: el.clientHeight })
    measure()
    const watch = new ResizeObserver(measure)
    watch.observe(el)
    return () => watch.disconnect()
  }, [])

  const dragX = useMotionValue(0)
  const dragY = useMotionValue(0)
  const scroll = useMotionValue(0)
  const release = useRef({ x: 0, y: 0 })
  const shared: Shared = useMemo(() => ({ dragX, dragY, scroll, release }), [dragX, dragY, scroll])

  const columns = useMemo(() => toColumns(table.hand), [table.hand])
  const hand = useMemo(
    () => restingHand(variant, columns, table.playable, box.w, box.h, bottomGap),
    [variant, columns, table.playable, box, bottomGap],
  )

  useEffect(() => {
    if (scroll.get() > hand.maxScroll) {
      animate(scroll, hand.maxScroll, { type: 'spring', stiffness: 400, damping: 40 })
    }
  }, [hand.maxScroll, scroll])

  const tallyKey = `${variant} ${size}${variant === 'browse' ? ` ${countBy}` : ''}, touch by ${firstTouch}`
  const goalSince = useRef(performance.now())
  const orders = useRef(0)
  const timers = useRef(new Set<number>())

  // --- The fake server's replies ---------------------------------------------------------------------------------
  // A reply that lands while a finger is down waits for it to lift: the touch zones must not move under a thumb.
  const waiting = useRef<(() => void)[]>([])
  const live = useRef<{
    g: gesture.Gesture
    config: gesture.Config
    id: number
    left: number
    top: number
    scroll0: number
  } | null>(null)

  const redeal = useCallback(
    (nextSize: HandSize, nextPlayable: Playable) => {
      for (const t of timers.current) window.clearTimeout(t)
      timers.current.clear()
      waiting.current = []
      setSelected(null)
      setMessage('')
      setTable(newTable(nextSize, nextPlayable))
      scroll.set(0)
      goalSince.current = performance.now()
    },
    [scroll],
  )

  function changeVariant(step: number) {
    const i = VARIANTS.findIndex((v) => v.key === variant)
    const next = VARIANTS[(i + step + VARIANTS.length) % VARIANTS.length].key
    window.history.replaceState(null, '', `#${next}`)
    setVariant(next)
    setSelected(null)
    setMessage('')
    scroll.set(0)
    goalSince.current = performance.now()
  }

  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      if (e.target instanceof HTMLInputElement) return
      if (e.key === 'ArrowLeft') changeVariant(-1)
      if (e.key === 'ArrowRight') changeVariant(1)
    }
    window.addEventListener('keydown', onKey)
    return () => window.removeEventListener('keydown', onKey)
  })

  function addToTally(change: (t: Tally) => Tally) {
    setTallies((all) => ({
      ...all,
      [tallyKey]: change(all[tallyKey] ?? { right: 0, slips: 0, cancels: 0, times: [] }),
    }))
  }

  function play(rank: number, count: number, detail: string) {
    const cards = table.hand.filter((c) => rankIndex(c) === rank).slice(0, count)
    const { goal } = table
    if (goal) {
      const right = goal.rank === rank && goal.count === count
      const took = performance.now() - goalSince.current
      addToTally((t) =>
        right
          ? { ...t, right: t.right + 1, times: [...t.times, took] }
          : { ...t, slips: t.slips + 1 },
      )
      setMessage(`${right ? 'Right' : 'Slip'}: ${describe(rank, count)}${detail}`)
    }
    setSelected(null)
    const reject = rejectNext
    if (reject) setRejectNext(false)
    const landed: StackCard[] = cards.map((card, i) => ({
      card,
      rotate: Math.random() * 24 - 12,
      dx: Math.random() * 14 - 7 + (i - (cards.length - 1) / 2) * 16,
      dy: Math.random() * 10 - 5,
      order: orders.current++,
    }))
    // The card flies now; the server answers later.
    setTable((t) => ({
      ...t,
      hand: t.hand.filter((c) => !cards.includes(c)),
      stack: [...t.stack, ...landed],
      goal: null,
    }))

    const answer = () => {
      goalSince.current = performance.now()
      if (reject) {
        setMessage('The server said no, so the cards came back')
        setTable((t) => ({
          ...t,
          hand: [...t.hand, ...cards],
          stack: t.stack.filter((s) => !cards.includes(s.card)),
          goal,
        }))
        return
      }
      setTable((t) => {
        const stack = t.stack.slice(-STACK_KEPT)
        const nextHand = refill(
          t.hand,
          size,
          stack.map((s) => s.card),
        )
        const ranks = playableRanks(nextHand, playable)
        return { hand: nextHand, stack, playable: ranks, goal: nextGoal(nextHand, ranks) }
      })
    }
    const timer = window.setTimeout(() => {
      timers.current.delete(timer)
      if (live.current) waiting.current.push(answer)
      else answer()
    }, REPLY_MS)
    timers.current.add(timer)
  }

  // --- Touch -----------------------------------------------------------------------------------------------------
  function show(g: gesture.Gesture) {
    const next =
      g.mode === 'scroll'
        ? null
        : { rank: g.hit.rank, count: g.count, mode: g.mode, armed: g.armed }
    // Follows the finger outside React; React only hears about the steps.
    if (g.mode === 'slide') {
      dragX.set(g.x - g.anchorX)
      dragY.set(-g.distance)
    }
    setTouch((was) =>
      was &&
      next &&
      was.rank === next.rank &&
      was.count === next.count &&
      was.mode === next.mode &&
      was.armed === next.armed
        ? was
        : next,
    )
  }

  function land(on: typeof hand, x: number, y: number): gesture.Landing {
    return firstTouch === 'card' ? landOnCard(on, x, y) : { hit: hitTest(on, x, y), shift: 0 }
  }

  function onDown(e: PointerEvent<HTMLDivElement>) {
    if (!e.isPrimary || e.button !== 0 || live.current) return
    const rect = stage.current?.getBoundingClientRect()
    if (!rect) return
    e.currentTarget.setPointerCapture(e.pointerId)
    scroll.stop()
    const frozen = hand
    const config: gesture.Config = {
      sideways: variant === 'browse' ? 'browse' : variant === 'scroll' ? 'scroll' : 'nothing',
      count: variant === 'browse' ? countBy : 'touch',
      playDistance,
      flickSpeed,
      hit: (x, y) => hitTest(frozen, x + scroll.get(), y),
      land: (x, y) => land(frozen, x + scroll.get(), y),
      pullStep,
    }
    const g = gesture.down(e.clientX - rect.left, e.clientY - rect.top, e.timeStamp, config)
    live.current = {
      g,
      config,
      id: e.pointerId,
      left: rect.left,
      top: rect.top,
      scroll0: scroll.get(),
    }
    show(g)
  }

  function onMove(e: PointerEvent<HTMLDivElement>) {
    const t = live.current
    if (!t) {
      if (e.pointerType === 'mouse' && variant === 'browse') hover(e)
      return
    }
    if (e.pointerId !== t.id) return
    const was = t.g
    t.g = gesture.move(was, e.clientX - t.left, e.clientY - t.top, e.timeStamp, t.config)
    if (t.g.mode === 'scroll') {
      if (was.mode !== 'scroll') t.scroll0 = scroll.get() + (t.g.x - t.g.startX)
      const wanted = t.scroll0 - (t.g.x - t.g.startX)
      const inside = Math.min(hand.maxScroll, Math.max(0, wanted))
      scroll.set(inside + (wanted - inside) * 0.3)
    }
    if (t.g.armed && !was.armed) navigator.vibrate?.(12)
    else if (t.g.mode === 'slide' && t.g.count !== was.count) navigator.vibrate?.(8)
    show(t.g)
  }

  function hover(e: PointerEvent<HTMLDivElement>) {
    const rect = stage.current?.getBoundingClientRect()
    if (!rect) return
    const { hit } = land(hand, e.clientX - rect.left, e.clientY - rect.top)
    setTouch((was) =>
      was?.rank === hit.rank && was.count === hit.row + 1
        ? was
        : { rank: hit.rank, count: hit.row + 1, mode: 'browse', armed: false },
    )
  }

  function finish(e: PointerEvent<HTMLDivElement>, cancelled: boolean) {
    const t = live.current
    if (!t || e.pointerId !== t.id) return
    live.current = null
    const v = gesture.velocity(t.g, e.timeStamp)
    release.current = { x: v.x * 1000, y: v.y * 1000 }
    setTouch(null)
    // A touch taken away by the phone never plays a card.
    const outcome: gesture.Outcome = cancelled
      ? { type: 'cancel', slid: t.g.mode === 'slide' }
      : gesture.up(t.g, e.timeStamp, t.config)
    if (outcome.type === 'play') {
      const how = outcome.how === 'flick' ? 'flick' : 'slide'
      play(
        outcome.rank,
        outcome.count,
        ` (${how}, ${Math.round(outcome.distance)} px, ${outcome.speed.toFixed(1)} px/ms)`,
      )
    } else if (outcome.type === 'tap') {
      setSelected((s) =>
        s?.rank === outcome.rank && s.count === outcome.count
          ? null
          : { rank: outcome.rank, count: outcome.count },
      )
    } else if (outcome.slid) {
      addToTally((tally) => ({ ...tally, cancels: tally.cancels + 1 }))
      setMessage(cancelled ? 'The phone took over that touch' : 'Cancelled')
    } else if (t.g.mode === 'scroll') {
      animate(scroll, 0, {
        type: 'inertia',
        velocity: -v.x * 1000,
        min: 0,
        max: hand.maxScroll,
        power: 0.5,
        timeConstant: 260,
        bounceStiffness: 400,
        bounceDamping: 40,
      })
    }
    for (const answer of waiting.current.splice(0)) answer()
  }

  // --- Where everything is ---------------------------------------------------------------------------------------
  const lifted: Lifted | null =
    touch && table.playable.has(touch.rank)
      ? { rank: touch.rank, count: touch.count, why: touch.mode === 'slide' ? 'slide' : 'browse' }
      : selected
        ? { ...selected, why: 'selected' }
        : null
  const handPlaces = placeHand(variant, hand, columns, lifted, box.w)
  const stackX = box.w / 2 - hand.cardW / 2 + 34
  const stackY = Math.max(150, 128 + (hand.top - 128) * 0.42 - hand.cardH / 2)
  const pileX = stackX - hand.cardW - 34

  const views: { card: Card; target: Target; feel: Feel; inHand: boolean; index: number }[] = []
  table.stack.forEach((s, i) => {
    views.push({
      card: s.card,
      target: {
        x: stackX + s.dx,
        y: stackY + s.dy,
        rotate: s.rotate,
        scale: 0.9,
        z: 700 + s.order,
      },
      feel: 'throw',
      inHand: false,
      index: i,
    })
  })
  columns
    .flatMap((c) => c.cards)
    .forEach((card, index) => {
      const target = handPlaces.get(idOf(card))
      if (!target) return
      const up = lifted?.rank === rankIndex(card)
      views.push({ card, target, feel: up ? 'lift' : 'settle', inHand: true, index })
    })
  // A stable order keeps React from moving nodes about as cards change place.
  views.sort((a, b) => (idOf(a.card) < idOf(b.card) ? -1 : 1))

  const activeZone = hand.rows.flat().find((z) => z.rank === touch?.rank)
  const liftedTop = lifted
    ? Math.min(
        ...columns
          .filter((c) => c.rank === lifted.rank)
          .flatMap((c) => c.cards.map((card) => handPlaces.get(idOf(card))?.y ?? 0)),
      )
    : 0
  const badgeX = activeZone ? (activeZone.x0 + activeZone.x1) / 2 - scroll.get() : 0
  const sliding = touch?.mode === 'slide'
  const tally = tallies[tallyKey] ?? { right: 0, slips: 0, cancels: 0, times: [] }
  const current = VARIANTS.find((v) => v.key === variant) ?? VARIANTS[0]

  const report = Object.entries(tallies)
    .map(
      ([key, t]) =>
        `${key}: ${t.right} right, ${t.slips} slips, ${t.cancels} cancelled, ${(median(t.times) / 1000).toFixed(1)} s each`,
    )
    .join('\n')

  return (
    <div className="app" data-backdrop={backdrop}>
      <header>
        <button type="button" aria-label="Previous variant" onClick={() => changeVariant(-1)}>
          ‹
        </button>
        <div className="which">
          <strong>{current.name}</strong>
          <span>{current.help}</span>
        </div>
        <button type="button" aria-label="Next variant" onClick={() => changeVariant(1)}>
          ›
        </button>
        <button type="button" className="gear" aria-expanded={open} onClick={() => setOpen(!open)}>
          {open ? 'Close' : 'Options'}
        </button>
      </header>

      <div className="stage" ref={stage}>
        <div className="goal" aria-live="polite">
          <p>{table.goal ? `Play ${describe(table.goal.rank, table.goal.count)}` : '…'}</p>
          <span>
            {tally.right} right, {tally.slips} {tally.slips === 1 ? 'slip' : 'slips'}
          </span>
        </div>
        <p className="log">{message || 'The top line says what to play'}</p>

        <div
          className="pile"
          style={{ left: pileX, top: stackY, width: hand.cardW, height: hand.cardH }}
        />
        <div
          className="slot"
          data-armed={(sliding && touch.armed) || undefined}
          style={{
            left: stackX - 10,
            top: stackY - 10,
            width: hand.cardW + 20,
            height: hand.cardH + 20,
          }}
        />
        <p className="cue" style={{ top: stackY - 44 }}>
          {sliding
            ? touch.armed
              ? `Let go to play ${describe(touch.rank, touch.count)}`
              : 'Keep sliding up'
            : ''}
        </p>

        <div
          className="cards"
          style={{ '--cw': `${hand.cardW}px`, '--ch': `${hand.cardH}px` } as React.CSSProperties}
        >
          {views.map(({ card, target, feel, inHand, index }) => {
            const rank = rankIndex(card)
            const taken = inHand && lifted?.rank === rank && target.z >= 600
            return (
              <CardView
                key={idOf(card)}
                card={card}
                target={target}
                feel={feel}
                held={taken && sliding === true}
                scrolls={inHand && variant === 'scroll'}
                dim={inHand && !table.playable.has(rank)}
                mark={taken ? (sliding && touch.armed ? 'armed' : 'taken') : 'none'}
                from={{ x: pileX, y: stackY }}
                delay={Math.min(index, 20) * 0.018}
                still={still}
                shared={shared}
              />
            )
          })}
        </div>

        {touch && activeZone && !sliding && variant === 'browse' && (
          <div
            className="badge"
            data-no={!activeZone.playable || undefined}
            style={{
              left: Math.min(box.w - 34, Math.max(34, badgeX)),
              top: (activeZone.playable ? liftedTop - hand.cardH * 0.1 : activeZone.tops[0]) - 38,
            }}
          >
            {label(touch.rank)}
            {activeZone.playable ? touch.count > 1 && ` ×${touch.count}` : ' can’t play'}
          </div>
        )}

        {/* biome-ignore lint/a11y/noStaticElementInteractions: a touch surface; keyboard play is a later question. */}
        <div
          className="touch"
          data-testid="hand"
          style={{ top: hand.top - 28 }}
          onPointerDown={onDown}
          onPointerMove={onMove}
          onPointerUp={(e) => finish(e, false)}
          onPointerCancel={(e) => finish(e, true)}
          onLostPointerCapture={(e) => finish(e, true)}
          onPointerLeave={() => !live.current && setTouch(null)}
          onContextMenu={(e) => e.preventDefault()}
        />

        {selected && !touch && (
          <button
            type="button"
            className="play"
            style={{ top: hand.top - 92 }}
            onClick={() => play(selected.rank, selected.count, ' (button)')}
          >
            Play {describe(selected.rank, selected.count)}
          </button>
        )}
      </div>

      {open && (
        <section className="options" aria-label="Options">
          <Choice
            name="Cards in hand"
            value={size}
            options={SIZES.map((s) => [s, String(s)])}
            onChange={(s) => {
              setSize(s)
              redeal(s, playable)
            }}
          />
          <Choice
            name="Playable (made up)"
            value={playable}
            options={[
              ['all', 'All'],
              ['half', 'About half'],
              ['few', 'A few'],
            ]}
            onChange={(p) => {
              setPlayable(p)
              redeal(size, p)
            }}
          />
          <Choice
            name="How many cards (A only)"
            value={countBy}
            options={[
              ['pull', 'How far I pull'],
              ['touch', 'The card I touch'],
            ]}
            onChange={setCountBy}
          />
          <p className="hint">
            {countBy === 'touch'
              ? 'You take the touched card and those above it in its column. Move down to add more.'
              : 'You take the back card first. Pull further to add the next ones.'}
          </p>
          <Choice
            name="First touch picks"
            value={firstTouch}
            options={[
              ['card', 'The card I see'],
              ['strip', 'The column strip'],
            ]}
            onChange={setFirstTouch}
          />
          <p className="hint">
            {firstTouch === 'card'
              ? 'Any visible part of a card counts, right to its corner.'
              : 'The old way: only the left strip of each column counts, all the way up.'}
          </p>
          <Slide
            name="Slide distance to play"
            unit="px"
            min={40}
            max={200}
            step={10}
            value={playDistance}
            onChange={setPlayDistance}
          />
          <Slide
            name="Extra pull per card"
            unit="px"
            min={30}
            max={100}
            step={5}
            value={pullStep}
            onChange={setPullStep}
          />
          <Slide
            name="Flick speed to play"
            unit="px/ms"
            min={0.2}
            max={2}
            step={0.1}
            value={flickSpeed}
            onChange={setFlickSpeed}
          />
          <Slide
            name="Space under the hand"
            unit="px"
            min={0}
            max={90}
            step={6}
            value={bottomGap}
            onChange={setBottomGap}
          />
          <Choice
            name="Backdrop"
            value={backdrop}
            options={[
              ['warm', 'Warm'],
              ['cool', 'Cool'],
            ]}
            onChange={setBackdrop}
          />
          <div className="actions">
            <button
              type="button"
              aria-pressed={rejectNext}
              onClick={() => setRejectNext(!rejectNext)}
            >
              {rejectNext ? 'Next play will be rejected' : 'Reject my next play'}
            </button>
            <button type="button" onClick={() => redeal(size, playable)}>
              Deal again
            </button>
          </div>
          <h2>Your results</h2>
          <pre>{report || 'Nothing played yet.'}</pre>
          <div className="actions">
            <button
              type="button"
              disabled={!report}
              onClick={() => {
                const settings = `slide ${playDistance} px, extra pull ${pullStep} px, flick ${flickSpeed} px/ms, gap ${bottomGap} px, screen ${box.w}x${box.h}`
                navigator.clipboard
                  ?.writeText(`${report}\n${settings}`)
                  .then(() => setCopied(true))
                  .catch(() => setCopied(false))
              }}
            >
              {copied ? 'Copied' : 'Copy results'}
            </button>
            <button type="button" className="main" onClick={() => setOpen(false)}>
              Back to the cards
            </button>
          </div>
        </section>
      )}
    </div>
  )
}

function Choice<T extends string | number>(props: {
  name: string
  value: T
  options: [T, string][]
  onChange: (value: T) => void
}) {
  return (
    <fieldset>
      <legend>{props.name}</legend>
      <div className="choice">
        {props.options.map(([value, text]) => (
          <button
            type="button"
            key={value}
            aria-pressed={value === props.value}
            onClick={() => props.onChange(value)}
          >
            {text}
          </button>
        ))}
      </div>
    </fieldset>
  )
}

function Slide(props: {
  name: string
  unit: string
  min: number
  max: number
  step: number
  value: number
  onChange: (value: number) => void
}) {
  const { name, unit, onChange, ...range } = props
  return (
    <label className="range">
      <span>
        {name}
        <b>
          {range.value} {unit}
        </b>
      </span>
      <input type="range" {...range} onChange={(e) => onChange(Number(e.target.value))} />
    </label>
  )
}
