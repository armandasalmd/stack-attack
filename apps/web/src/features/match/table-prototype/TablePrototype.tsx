import { useMotionValue, useReducedMotion } from 'motion/react'
import {
  type CSSProperties,
  type PointerEvent,
  useEffect,
  useLayoutEffect,
  useMemo,
  useRef,
  useState,
} from 'react'
import type { Card } from '@/gen/game-messages'
import { CardView, type Feel, type Shared } from '../hand-prototype/CardView'
import { describe, idOf, label, rankIndex, toColumns } from '../hand-prototype/cards'
import type { HandSize, Playable } from '../hand-prototype/fake-server'
import * as gesture from '../hand-prototype/gesture'
import {
  hitTest,
  type Lifted,
  landOnCard,
  placeHand,
  restingHand,
  type Target,
} from '../hand-prototype/layout'
import { BAR, type Geometry, geometry, type LayoutKey, type Rect } from './layouts'
import { Done, HandCount, Mini, Reserve, SeatView } from './Seat'
import {
  afterMyPickUp,
  afterMyPlay,
  finishOpponent,
  newMatch,
  nextTurn,
  opponentMove,
  STACK_KEPT,
} from './state'

// PROTOTYPE (issue #60): the phone table for 2 to 5 players, with the hand tuned in issue #59.
// Three layouts, switched at the top. The hand is variant A of the hand prototype with its final settings.

const LAYOUTS: { key: LayoutKey; name: string; help: string }[] = [
  { key: 'arc', name: 'A. Round table', help: 'Seats around the Stack' },
  { key: 'strip', name: 'B. Opponent strip', help: 'One row on top, big Stack' },
  { key: 'focus', name: 'C. Focus', help: 'Chips, open one by touch' },
]
const SCREENS = [
  ['device', 'This device'],
  ['320x568', '320×568'],
  ['360x640', '360×640'],
  ['390x844', '390×844'],
] as const
type Screen = (typeof SCREENS)[number][0]

// The hand's final settings from issue #59 (ADR 0010).
const SETTINGS = { playDistance: 140, pullStep: 50, flickSpeed: 1, bottomGap: 42 }
const PICK_UP_DISTANCE = 90
const REPLY_MS = 350
/** Column sizes of a dealt hand, to reserve room for it before it is dealt. */
const SHAPE: Record<number, number[]> = {
  3: [2, 1],
  7: [1, 3, 1, 2],
  15: [2, 1, 3, 1, 2, 1, 2, 1, 2],
}

const NO_GESTURE = {
  sideways: 'nothing',
  count: 'pull',
  playDistance: 0,
  flickSpeed: 0,
  pullStep: 0,
} as const

const fromHash = () => LAYOUTS.find((v) => `#${v.key}` === window.location.hash)?.key ?? 'arc'

/** The hand's top edge for a hand of this size, so the table above it does not jump as cards are played. */
function reservedHandTop(size: number, w: number, h: number) {
  const columns = SHAPE[size].map((n, rank) => ({ rank, cards: Array<Card>(n).fill({} as Card) }))
  return restingHand('browse', columns, new Set(), w, h, SETTINGS.bottomGap).top
}

export function TablePrototype() {
  const [layout, setLayout] = useState<LayoutKey>(fromHash)
  const [players, setPlayers] = useState(4)
  const [size, setSize] = useState<HandSize>(7)
  const [playable, setPlayable] = useState<Playable>('half')
  const [screen, setScreen] = useState<Screen>('device')
  const [backdrop, setBackdrop] = useState<'warm' | 'cool'>('warm')
  const [paused, setPaused] = useState(false)
  const [hint, setHint] = useState(true)
  const [open, setOpen] = useState(false)
  const [forfeit, setForfeit] = useState(false)

  const [match, setMatch] = useState(() => newMatch(4, 7, 'half'))
  const [selected, setSelected] = useState<{ rank: number; count: number } | null>(null)
  const [touch, setTouch] = useState<
    (Omit<Lifted, 'why'> & { mode: string; armed: boolean }) | null
  >(null)
  const [pull, setPull] = useState<{ armed: boolean } | null>(null)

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

  const myTurn = match.turn === 0
  const columns = useMemo(() => toColumns(match.hand), [match.hand])
  const hand = useMemo(
    () => restingHand('browse', columns, match.playable, box.w, box.h, SETTINGS.bottomGap),
    [columns, match.playable, box],
  )
  const geo: Geometry = useMemo(
    () =>
      geometry(
        layout,
        match.seats.length - 1,
        box.w,
        reservedHandTop(size, box.w, box.h),
        hand.cardW,
        hand.cardH,
      ),
    [layout, match.seats.length, box, size, hand.cardW, hand.cardH],
  )

  // --- The fake server --------------------------------------------------------------------------------------------
  const live = useRef<{
    g: gesture.Gesture
    config: gesture.Config
    id: number
    left: number
    top: number
    pick?: { y0: number; samples: { y: number; t: number }[] }
  } | null>(null)
  const waiting = useRef<(() => void)[]>([])
  const orders = useRef(0)
  const timers = useRef(new Set<number>())

  function later(ms: number, run: () => void) {
    const timer = window.setTimeout(() => {
      timers.current.delete(timer)
      run()
    }, ms)
    timers.current.add(timer)
  }
  // A reply that lands while a finger is down waits for it to lift: the touch zones must not move under a thumb.
  function reply(run: () => void) {
    if (live.current) waiting.current.push(run)
    else run()
  }

  function restart(nextPlayers: number, nextSize: HandSize, nextPlayable: Playable) {
    for (const t of timers.current) window.clearTimeout(t)
    timers.current.clear()
    waiting.current = []
    setSelected(null)
    setForfeit(false)
    setMatch(newMatch(nextPlayers, nextSize, nextPlayable))
  }

  // Opponents take their turn after a short think. `moves` restarts the think when the same seat plays again.
  // biome-ignore lint/correctness/useExhaustiveDependencies: `reply` only reads refs
  useEffect(() => {
    if (match.turn <= 0 || paused) return
    const t = window.setTimeout(
      () => reply(() => setMatch((m) => (m.turn > 0 ? opponentMove(m) : m))),
      1300,
    )
    return () => window.clearTimeout(t)
  }, [match.turn, match.moves, paused])

  function play(rank: number, count: number) {
    if (!myTurn) return
    const cards = match.hand.filter((c) => rankIndex(c) === rank).slice(0, count)
    setSelected(null)
    const added = cards.map((card, i) => ({
      card,
      rotate: Math.random() * 24 - 12,
      dx: Math.random() * 14 - 7 + (i - (cards.length - 1) / 2) * 16,
      dy: Math.random() * 10 - 5,
      order: orders.current++,
    }))
    // The cards fly now; the server answers a moment later.
    setMatch((m) => ({
      ...m,
      hand: m.hand.filter((c) => !cards.includes(c)),
      stack: [...m.stack, ...added].slice(-STACK_KEPT),
      stackCount: m.stackCount + cards.length,
      message: `You played ${describe(rank, count)}`,
      turn: -1,
    }))
    later(REPLY_MS, () => reply(() => setMatch((m) => afterMyPlay(m, size, playable))))
  }

  function pickUp() {
    if (!myTurn || match.stackCount === 0) return
    setSelected(null)
    setMatch((m) => ({ ...m, turn: -1 }))
    later(60, () => setMatch((m) => afterMyPickUp(m, playable)))
  }

  // --- Touch: the hand -------------------------------------------------------------------------------------------
  function show(g: gesture.Gesture) {
    const next =
      g.mode === 'scroll'
        ? null
        : { rank: g.hit.rank, count: g.count, mode: g.mode, armed: g.armed }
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

  function onDown(e: PointerEvent<HTMLDivElement>) {
    if (!e.isPrimary || e.button !== 0 || live.current) return
    const rect = stage.current?.getBoundingClientRect()
    if (!rect) return
    e.currentTarget.setPointerCapture(e.pointerId)
    const frozen = hand
    const mine = myTurn
    // Not your turn: nothing in the hand can be played, so the touch only browses.
    const gate = (h: gesture.Hit): gesture.Hit => ({ ...h, playable: h.playable && mine })
    const config: gesture.Config = {
      sideways: 'browse',
      count: 'pull',
      playDistance: SETTINGS.playDistance,
      flickSpeed: SETTINGS.flickSpeed,
      hit: (x, y) => gate(hitTest(frozen, x, y)),
      land: (x, y) => {
        const l = landOnCard(frozen, x, y)
        return { ...l, hit: gate(l.hit) }
      },
      pullStep: SETTINGS.pullStep,
    }
    const g = gesture.down(e.clientX - rect.left, e.clientY - rect.top, e.timeStamp, config)
    live.current = { g, config, id: e.pointerId, left: rect.left, top: rect.top }
    show(g)
  }

  function onMove(e: PointerEvent<HTMLDivElement>) {
    const t = live.current
    if (!t || t.pick || e.pointerId !== t.id) return
    const was = t.g
    t.g = gesture.move(was, e.clientX - t.left, e.clientY - t.top, e.timeStamp, t.config)
    if (t.g.armed && !was.armed) navigator.vibrate?.(12)
    else if (t.g.mode === 'slide' && t.g.count !== was.count) navigator.vibrate?.(8)
    show(t.g)
  }

  function finish(e: PointerEvent<HTMLDivElement>, cancelled: boolean) {
    const t = live.current
    if (!t || t.pick || e.pointerId !== t.id) return
    live.current = null
    const v = gesture.velocity(t.g, e.timeStamp)
    release.current = { x: v.x * 1000, y: v.y * 1000 }
    setTouch(null)
    const outcome: gesture.Outcome = cancelled
      ? { type: 'cancel', slid: t.g.mode === 'slide' }
      : gesture.up(t.g, e.timeStamp, t.config)
    if (outcome.type === 'play') play(outcome.rank, outcome.count)
    else if (outcome.type === 'tap')
      setSelected((s) =>
        s?.rank === outcome.rank && s.count === outcome.count
          ? null
          : { rank: outcome.rank, count: outcome.count },
      )
    for (const answer of waiting.current.splice(0)) answer()
  }

  // --- Touch: pick up by sliding the Stack down to the hand -------------------------------------------------------
  function onPickDown(e: PointerEvent<HTMLDivElement>) {
    if (!e.isPrimary || e.button !== 0 || live.current || !myTurn || match.stackCount === 0) return
    e.currentTarget.setPointerCapture(e.pointerId)
    dragX.set(0)
    dragY.set(0)
    // The hand's gesture is not used here; the record only has to hold the pointer so nothing else starts.
    const none: gesture.Config = {
      ...NO_GESTURE,
      hit: () => ({ rank: 0, row: 0, rows: 1, playable: false }),
      land: () => ({ hit: { rank: 0, row: 0, rows: 1, playable: false }, shift: 0 }),
    }
    live.current = {
      g: gesture.down(0, 0, e.timeStamp, none),
      config: none,
      id: e.pointerId,
      left: 0,
      top: 0,
      pick: { y0: e.clientY, samples: [{ y: e.clientY, t: e.timeStamp }] },
    }
    setPull({ armed: false })
  }
  function onPickMove(e: PointerEvent<HTMLDivElement>) {
    const p = live.current?.pick
    if (!p || live.current?.id !== e.pointerId) return
    p.samples = [...p.samples, { y: e.clientY, t: e.timeStamp }].filter(
      (s) => e.timeStamp - s.t < 60,
    )
    const d = Math.max(0, e.clientY - p.y0)
    dragY.set(d)
    const armed = d >= PICK_UP_DISTANCE
    setPull((was) => (was && was.armed === armed ? was : { armed }))
    if (armed && !pull?.armed) navigator.vibrate?.(12)
  }
  function onPickEnd(e: PointerEvent<HTMLDivElement>, cancelled: boolean) {
    const t = live.current
    const p = t?.pick
    if (!t || !p || t.id !== e.pointerId) return
    live.current = null
    const d = Math.max(0, e.clientY - p.y0)
    const first = p.samples[0]
    const speed =
      first && e.timeStamp > first.t ? (e.clientY - first.y) / (e.timeStamp - first.t) : 0
    release.current = { x: 0, y: speed * 1000 }
    setPull(null)
    if (!cancelled && (d >= PICK_UP_DISTANCE - 14 || (d > 24 && speed > SETTINGS.flickSpeed)))
      pickUp()
    for (const answer of waiting.current.splice(0)) answer()
  }

  // --- Where the cards are ----------------------------------------------------------------------------------------
  const live2 = myTurn
  const lifted: Lifted | null =
    touch && live2 && match.playable.has(touch.rank)
      ? { rank: touch.rank, count: touch.count, why: touch.mode === 'slide' ? 'slide' : 'browse' }
      : selected && live2
        ? { ...selected, why: 'selected' }
        : null
  const handPlaces = placeHand('browse', hand, columns, lifted, box.w)
  const sliding = touch?.mode === 'slide'
  const stackX = geo.stack.x - hand.cardW / 2
  const stackY = geo.stack.y - hand.cardH / 2

  const views: { card: Card; target: Target; feel: Feel; inHand: boolean; index: number }[] = []
  match.stack.forEach((s, i) => {
    views.push({
      card: s.card,
      target: {
        x: stackX + s.dx,
        y: stackY + s.dy,
        rotate: s.rotate,
        scale: geo.stack.scale,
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
  views.sort((a, b) => (idOf(a.card) < idOf(b.card) ? -1 : 1))

  const activeZone = hand.rows.flat().find((z) => z.rank === touch?.rank)
  const liftedTop = lifted
    ? Math.min(
        ...columns
          .filter((c) => c.rank === lifted.rank)
          .flatMap((c) => c.cards.map((card) => handPlaces.get(idOf(card))?.y ?? 0)),
      )
    : 0
  const badgeX = activeZone ? (activeZone.x0 + activeZone.x1) / 2 : 0

  // --- Words ------------------------------------------------------------------------------------------------------
  const lowest = Math.min(...match.playable)
  const who = match.seats[match.turn]
  const prompt = sliding
    ? touch?.armed
      ? `Let go to play ${describe(touch.rank, touch.count)}`
      : 'Keep sliding up'
    : pull
      ? pull.armed
        ? 'Let go to pick up'
        : 'Keep sliding down'
      : myTurn
        ? match.stackCount === 0
          ? 'Your turn: play anything'
          : `Your turn: play ${label(lowest)} or higher`
        : match.turn === -1
          ? '…'
          : `${who.name} is playing`
  const seatsOpen = match.seats.filter((s, i) => i > 0 && s.place === null).length

  const current = LAYOUTS.find((v) => v.key === layout) ?? LAYOUTS[0]
  function changeLayout(step: number) {
    const i = LAYOUTS.findIndex((v) => v.key === layout)
    const next = LAYOUTS[(i + step + LAYOUTS.length) % LAYOUTS.length].key
    window.history.replaceState(null, '', `#${next}`)
    setLayout(next)
    setMatch((m) => ({ ...m, peek: null }))
  }
  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      if (e.target instanceof HTMLInputElement) return
      if (e.key === 'ArrowLeft') changeLayout(-1)
      if (e.key === 'ArrowRight') changeLayout(1)
    }
    window.addEventListener('keydown', onKey)
    return () => window.removeEventListener('keydown', onKey)
  })

  const frame =
    screen === 'device'
      ? undefined
      : ({
          '--sw': `${screen.split('x')[0]}px`,
          '--sh': `${screen.split('x')[1]}px`,
        } as CSSProperties)
  const px = (r: Rect): CSSProperties => ({ left: r.x, top: r.y, width: r.w, height: r.h })
  const miniW = (r: Rect) => Math.min(26, Math.floor((r.w - 14) / 3) - 3)
  // Focus layout: the open opponent is the one whose turn it is, or the one you touched.
  const focused = match.peek ?? (match.turn > 0 ? match.turn : match.last)
  const focusSeat = focused !== null ? match.seats[focused] : null

  return (
    <div className="screen" data-framed={screen !== 'device' || undefined}>
      <div
        className="app table"
        data-backdrop={backdrop}
        data-mine={myTurn || undefined}
        data-nofit={!geo.fits || undefined}
        style={frame}
      >
        <header>
          <button type="button" aria-label="Previous layout" onClick={() => changeLayout(-1)}>
            ‹
          </button>
          <div className="which">
            <strong>{current.name}</strong>
            <span>{current.help}</span>
          </div>
          <button type="button" aria-label="Next layout" onClick={() => changeLayout(1)}>
            ›
          </button>
          <button
            type="button"
            className="players"
            aria-label="Number of players"
            onClick={() => {
              const next = players === 5 ? 2 : players + 1
              setPlayers(next)
              restart(next, size, playable)
            }}
          >
            {players}P
          </button>
          <button
            type="button"
            className="gear"
            aria-expanded={open}
            onClick={() => setOpen(!open)}
          >
            {open ? 'Close' : 'Options'}
          </button>
        </header>

        <div className="stage" ref={stage}>
          <div className="bar" style={{ height: BAR }}>
            <button type="button" className="quiet" onClick={() => setForfeit(true)}>
              Forfeit
            </button>
            <span className="log">{match.message}</span>
            {!geo.fits && <span className="nofit">no room</span>}
          </div>

          {geo.seats.map((r, i) => {
            const seat = match.seats[i + 1]
            if (!seat) return null
            const common = {
              seat,
              moves: match.moves,
              turn: match.turn === i + 1,
              style: px(r),
            }
            return layout === 'focus' ? (
              <SeatView
                key={seat.name}
                {...common}
                mini={0}
                chip
                open={focused === i + 1}
                onTap={() => setMatch((m) => ({ ...m, peek: m.peek === i + 1 ? null : i + 1 }))}
              />
            ) : (
              <SeatView key={seat.name} {...common} mini={miniW(r)} />
            )
          })}

          {geo.detail && focusSeat && focused !== null && (
            <div
              className="detail glass"
              data-turn={match.turn === focused || undefined}
              style={px(geo.detail)}
            >
              <div className="who">
                <b className="name">{focusSeat.name}</b>
                {focusSeat.place !== null ? (
                  <Done place={focusSeat.place} />
                ) : (
                  <HandCount n={focusSeat.hand} />
                )}
                <span className="why">
                  {match.peek === focused
                    ? 'You are looking'
                    : match.turn === focused
                      ? 'Playing now'
                      : 'Played last'}
                </span>
              </div>
              {focusSeat.place === null && (
                <Reserve up={focusSeat.up} down={focusSeat.down} w={30} />
              )}
            </div>
          )}
          {geo.detail && !focusSeat && (
            <div className="detail glass quietbox" style={px(geo.detail)}>
              Touch a player to see their Reserve
            </div>
          )}

          <div className="pile" style={px(geo.draw)}>
            <span>{match.draw}</span>
          </div>
          <p
            className="pilelabel"
            style={{
              left: geo.draw.x - 10,
              top: geo.draw.y + geo.draw.h + 1,
              width: geo.draw.w + 20,
            }}
          >
            Draw pile
          </p>
          <div className="pile burned" style={px(geo.burned)}>
            <span>{match.burned}</span>
          </div>
          <p
            className="pilelabel"
            style={{
              left: geo.burned.x - 10,
              top: geo.burned.y + geo.burned.h + 1,
              width: geo.burned.w + 20,
            }}
          >
            Burned
          </p>

          <div
            className="slot"
            data-armed={(sliding && touch?.armed) || (pull?.armed ?? false) || undefined}
            style={{
              left: geo.stack.x - (hand.cardW * geo.stack.scale) / 2 - 8,
              top: geo.stack.y - (hand.cardH * geo.stack.scale) / 2 - 8,
              width: hand.cardW * geo.stack.scale + 16,
              height: hand.cardH * geo.stack.scale + 16,
            }}
          />
          {hint && myTurn && match.stackCount > 1 && !pull && !sliding && (
            <div
              className="arrows"
              style={{
                left: geo.stack.x - 24,
                top: geo.stack.y + (hand.cardH * geo.stack.scale) / 2 + 2,
              }}
            >
              ↓
            </div>
          )}
          <p
            className="count-on-stack"
            style={{
              left: geo.stack.x + (hand.cardW * geo.stack.scale) / 2 - 8,
              top: geo.stack.y - (hand.cardH * geo.stack.scale) / 2 - 8,
            }}
          >
            {match.stackCount > 0 && match.stackCount}
          </p>

          {/* Your Reserve and the row with the prompt: the thumb's side of the table. */}
          <div className="row glass" data-turn={myTurn || undefined} style={px(geo.row)}>
            <div
              className="mine"
              style={px({
                ...geo.reserve,
                x: geo.reserve.x - geo.row.x,
                y: geo.reserve.y - geo.row.y,
              })}
            >
              <Reserve up={match.seats[0].up} down={match.seats[0].down} w={26} />
            </div>
            <div className="say">
              <p className="prompt">{prompt}</p>
              {selected && myTurn && !touch ? (
                <button
                  type="button"
                  className="go"
                  onClick={() => play(selected.rank, selected.count)}
                >
                  Play {describe(selected.rank, selected.count)}
                </button>
              ) : (
                <button
                  type="button"
                  className="go"
                  disabled={!myTurn || match.stackCount === 0}
                  onClick={pickUp}
                >
                  Collect pile
                </button>
              )}
            </div>
            {myTurn && (
              <span className="timer mine-timer" style={{ '--ms': '30s' } as CSSProperties} />
            )}
          </div>

          <div
            className="cards"
            data-wait={!myTurn || undefined}
            style={{ '--cw': `${hand.cardW}px`, '--ch': `${hand.cardH}px` } as CSSProperties}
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
                  held={(taken && sliding === true) || (!inHand && pull !== null)}
                  scrolls={false}
                  dim={inHand && !(myTurn && match.playable.has(rank))}
                  mark={taken ? (sliding && touch?.armed ? 'armed' : 'taken') : 'none'}
                  from={{ x: stackX, y: stackY }}
                  delay={Math.min(index, 20) * 0.018}
                  still={still}
                  shared={shared}
                />
              )
            })}
          </div>

          {touch && activeZone && !sliding && (
            <div
              className="badge"
              data-no={!(myTurn && activeZone.playable) || undefined}
              style={{
                left: Math.min(box.w - 34, Math.max(34, badgeX)),
                top:
                  (myTurn && activeZone.playable
                    ? liftedTop - hand.cardH * 0.1
                    : activeZone.tops[0]) - 38,
              }}
            >
              {label(touch.rank)}
              {myTurn
                ? activeZone.playable
                  ? touch.count > 1 && ` ×${touch.count}`
                  : ' can’t play'
                : ' wait'}
            </div>
          )}

          {/* The Stack takes the Pick up slide. Under the hand's touch zone, above the table. */}
          <div
            className="pickzone"
            style={{
              ...px(geo.stackZone),
              pointerEvents: myTurn && match.stackCount > 0 ? 'auto' : 'none',
            }}
            onPointerDown={onPickDown}
            onPointerMove={onPickMove}
            onPointerUp={(e) => onPickEnd(e, false)}
            onPointerCancel={(e) => onPickEnd(e, true)}
            onLostPointerCapture={(e) => onPickEnd(e, true)}
          />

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

          {forfeit && (
            <div className="sheet glass">
              <p>Forfeit this match? You become the Loser and it ends for everyone.</p>
              <div className="actions">
                <button type="button" className="main" onClick={() => setForfeit(false)}>
                  Keep playing
                </button>
                <button
                  type="button"
                  onClick={() => {
                    setForfeit(false)
                    setMatch((m) => ({ ...m, message: '(prototype) the match would end here' }))
                  }}
                >
                  Forfeit
                </button>
              </div>
            </div>
          )}
        </div>

        {open && (
          <section className="options" aria-label="Options">
            <Choice
              name="Players"
              value={players}
              options={[2, 3, 4, 5].map((n) => [n, String(n)])}
              onChange={(n) => {
                setPlayers(n)
                restart(n, size, playable)
              }}
            />
            <Choice
              name="Cards in hand"
              value={size}
              options={[3, 7, 15].map((s) => [s as HandSize, String(s)])}
              onChange={(s) => {
                setSize(s)
                restart(players, s, playable)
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
                restart(players, size, p)
              }}
            />
            <Choice
              name="Screen size"
              value={screen}
              options={SCREENS.map(([k, t]) => [k, t])}
              onChange={setScreen}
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
            <Choice
              name="Arrow hint for Pick up"
              value={hint ? 'on' : 'off'}
              options={[
                ['on', 'Show'],
                ['off', 'Hide'],
              ]}
              onChange={(v) => setHint(v === 'on')}
            />
            <div className="actions">
              <button type="button" aria-pressed={paused} onClick={() => setPaused(!paused)}>
                {paused ? 'Others are paused' : 'Pause the others'}
              </button>
              <button
                type="button"
                disabled={seatsOpen < 2}
                onClick={() => setMatch(finishOpponent)}
              >
                Finish an opponent
              </button>
            </div>
            <div className="actions">
              <button
                type="button"
                disabled={match.turn === 0}
                onClick={() =>
                  setMatch((m) => ({ ...m, turn: 0, moves: m.moves + 1, message: 'Your turn' }))
                }
              >
                Make it my turn
              </button>
              <button
                type="button"
                onClick={() =>
                  setMatch((m) => ({ ...m, turn: nextTurn(m.seats, Math.max(0, m.turn)) }))
                }
              >
                Pass the turn
              </button>
            </div>
            <div className="actions">
              <button type="button" onClick={() => restart(players, size, playable)}>
                Deal again
              </button>
              <button type="button" className="main" onClick={() => setOpen(false)}>
                Back to the table
              </button>
            </div>
            <p className="hint">
              Hand settings are final from the hand test: slide {SETTINGS.playDistance} px, +
              {SETTINGS.pullStep} px per extra card, flick {SETTINGS.flickSpeed} px/ms,{' '}
              {SETTINGS.bottomGap} px free under the hand. Stage {box.w}×{box.h}.
            </p>
          </section>
        )}
      </div>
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

export { Mini }
