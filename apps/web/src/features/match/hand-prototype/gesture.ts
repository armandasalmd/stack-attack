/**
 * The hand's touch logic: one pointer in, "what is the player doing" out. Pure: no DOM, React or animation library.
 *
 * The finger has an anchor, the place its upward slide is measured from.
 * - Moving down drags the anchor along, so "down" adds cards of the column and "up" always means "play".
 * - Moving to another column (browse variant) puts the anchor under the finger again.
 */

export interface Hit {
  rank: number
  /** Card of the column under the finger; 0 is the back card, the highest on screen. */
  row: number
  rows: number
  playable: boolean
}

export interface Config {
  /** What sideways movement does. */
  sideways: 'browse' | 'scroll' | 'nothing'
  /** How the number of cards is chosen: by the card touched, or by how far the finger pulls. */
  count: 'touch' | 'pull'
  /** Slide distance in px at which letting go plays the card. */
  playDistance: number
  /** Upward speed in px/ms that plays before that distance. */
  flickSpeed: number
  /** Finds the column at a point. Must not change while a finger is down. */
  hit: (x: number, y: number) => Hit
  /** Finds the card a new touch lands on. It can differ from `hit`, which only knows whole columns. */
  land: (x: number, y: number) => Landing
  /** Extra pull in px for each further card, when `count` is "pull". */
  pullStep: number
}

export interface Landing {
  hit: Hit
  /** From the finger to the strip of the column it touched; 0 when it is already over that strip. */
  shift: number
}

export interface Gesture {
  mode: 'browse' | 'slide' | 'scroll'
  hit: Hit
  shift: number
  count: number
  armed: boolean
  distance: number
  startX: number
  startY: number
  anchorX: number
  anchorY: number
  x: number
  y: number
  /** Furthest the finger has been from where it landed. */
  travel: number
  samples: { x: number; y: number; t: number }[]
}

export type Outcome =
  | {
      type: 'play'
      rank: number
      count: number
      how: 'slide' | 'flick'
      distance: number
      speed: number
    }
  | { type: 'tap'; rank: number; count: number }
  | { type: 'cancel'; slid: boolean }

const SLIDE_START = 16
const SLIDE_END = 8
const SIDEWAYS_START = 8
/** Letting go this far under the play distance still plays, so a shaky finger doesn't flicker. */
const ARMED_SLACK = 14
/** Pulling back this far past a step drops its card, so the count doesn't flicker on the edge. */
const PULL_SLACK = 10
/** A thumb rolls a little as it lands; this much sideways movement never changes the column. */
const WOBBLE = 8
/** Sideways px over which browsing catches up with a finger that landed off its column's strip. */
const CATCH_UP = 120
const FLICK_MIN_DISTANCE = 24
const TAP_TRAVEL = 10
/** Short, so a quick flick isn't averaged with the rest before it. */
const VELOCITY_WINDOW_MS = 50
const STOPPED_MS = 32

export function down(x: number, y: number, t: number, config: Config): Gesture {
  const { hit, shift } = config.land(x, y)
  return {
    mode: 'browse',
    hit,
    shift,
    count: config.count === 'touch' ? hit.row + 1 : 1,
    armed: false,
    distance: 0,
    startX: x,
    startY: y,
    anchorX: x,
    anchorY: y,
    x,
    y,
    travel: 0,
    samples: [{ x, y, t }],
  }
}

export function move(g: Gesture, x: number, y: number, t: number, config: Config): Gesture {
  const next: Gesture = {
    ...g,
    x,
    y,
    travel: Math.max(g.travel, Math.hypot(x - g.startX, y - g.startY)),
    samples: [...g.samples.filter((s) => t - s.t <= VELOCITY_WINDOW_MS), { x, y, t }],
  }
  if (g.mode === 'scroll') return next
  return g.mode === 'slide' ? slide(next, config) : browse(next, config)
}

/**
 * Where the finger counts as being when browsing. A touch on the visible corner of a card can lie over the next
 * column's strip; without this the first twitch would jump there.
 */
function browseX(g: Gesture) {
  const moved = g.x - g.startX
  const past = Math.max(0, Math.abs(moved) - WOBBLE)
  const landed = g.startX + g.shift
  // Reaches the finger's own position once it has moved CATCH_UP px.
  const share = Math.min(1, past / (CATCH_UP - WOBBLE))
  return landed + (g.x - landed) * share + (1 - share) * Math.sign(moved) * past
}

function browse(g: Gesture, config: Config): Gesture {
  const { x, y } = g
  const columnX = config.sideways === 'browse' ? browseX(g) : g.startX + g.shift
  if (config.sideways === 'browse') {
    const hit = config.hit(columnX, y)
    if (hit.rank !== g.hit.rank) {
      const count = config.count === 'touch' ? hit.row + 1 : 1
      return { ...g, hit, count, anchorX: x, anchorY: y }
    }
  }
  if (y > g.anchorY) {
    g.anchorY = y
    const hit = config.hit(columnX, y)
    // In the two-row hand, moving down can leave the column; keep the one that was touched.
    if (config.count === 'touch' && hit.rank === g.hit.rank) {
      // Down only ever adds.
      g.count = Math.max(g.count, hit.row + 1)
      g.hit = { ...hit, row: g.count - 1 }
    }
  }
  const up = g.anchorY - y
  const across = Math.abs(x - g.anchorX)
  if (across > SIDEWAYS_START && across > up * 1.2) {
    if (config.sideways === 'scroll') return { ...g, mode: 'scroll' }
    g.anchorX = x
  }
  if (up > SLIDE_START && g.hit.playable) return slide({ ...g, mode: 'slide' }, config)
  return g
}

function slide(g: Gesture, config: Config): Gesture {
  const distance = g.anchorY - g.y
  if (distance < SLIDE_END) return { ...g, mode: 'browse', distance: 0, armed: false, anchorX: g.x }
  const armed = distance >= config.playDistance - (g.armed ? ARMED_SLACK : 0)
  const count = config.count === 'touch' ? g.count : pulled(g, distance, config)
  return { ...g, distance, armed, count }
}

function pulled(g: Gesture, distance: number, config: Config) {
  const at = (d: number) =>
    Math.min(g.hit.rows, 1 + Math.max(0, Math.floor((d - config.playDistance) / config.pullStep)))
  const adding = at(distance)
  return adding >= g.count ? adding : Math.min(g.count, at(distance + PULL_SLACK))
}

/** Speed over the last moments in px/ms; negative y is up. */
export function velocity(g: Gesture, t: number) {
  const recent = g.samples.filter((s) => t - s.t <= VELOCITY_WINDOW_MS)
  const first = recent[0]
  const last = recent.at(-1)
  if (!first || !last || last.t - first.t < 8) return { x: 0, y: 0 }
  // Letting go comes up to a frame or two after the last move. Only a longer gap means the finger stopped first.
  const span = (t - last.t > STOPPED_MS ? t : last.t) - first.t
  return { x: (last.x - first.x) / span, y: (last.y - first.y) / span }
}

export function up(g: Gesture, t: number, config: Config): Outcome {
  const { rank } = g.hit
  if (g.mode === 'slide') {
    const speed = -velocity(g, t).y
    const pushedBack = speed < -0.3
    const flicked = speed > config.flickSpeed && g.distance > FLICK_MIN_DISTANCE
    if (!pushedBack && (g.armed || flicked)) {
      return {
        type: 'play',
        rank,
        count: g.count,
        how: g.armed ? 'slide' : 'flick',
        distance: g.distance,
        speed,
      }
    }
    return { type: 'cancel', slid: true }
  }
  if (g.mode === 'browse' && g.travel < TAP_TRAVEL && g.hit.playable) {
    // A tap has no pull, so it always goes by the card touched.
    return { type: 'tap', rank, count: g.hit.row + 1 }
  }
  return { type: 'cancel', slid: false }
}
