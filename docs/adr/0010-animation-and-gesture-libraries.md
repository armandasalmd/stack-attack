# 10. Use Motion for card animation and our own touch handler for the hand

- **Status**: Accepted
- **Date**: 2026-12-25

## Context

Card movement is a large part of how the game feels, and most of it is played with one thumb on a phone. When the two conflict, control beats animation (#57). ADR 0009 left the animation and gesture libraries open.

The phone test in #59 settled how the **Hand** works: "browse, then slide". The player touches the hand, moves sideways to browse the columns, and slides up to play, all in one touch. That shapes the choice:

- One touch moves between cards. Library drag APIs move one element per gesture.
- A new match view can arrive mid-flight or mid-touch, so animations must be interruptible without a jump.
- Cards move between zones: hand, **Stack**, **Draw pile** and other players' seats.
- An animation must never delay the player's next action.

The old game used react-spring with use-gesture, with one drag handler per card.

## Decision

### Animation: Motion

We will use [Motion](https://motion.dev) 15 (`motion/react`), **pinned to an exact version**. This is an exception to the `^` ranges of ADR 0009, because Motion shipped three major versions between August and December 2026.

- **One flat layer.** Every card is a sibling in one absolutely positioned layer and animates `x`, `y`, `rotate` and `scale` to positions we calculate. A card stays mounted when it changes zone, so an interruption is only a new target.
- **Springs** use `stiffness` and `damping`, or `visualDuration`. Never `duration`: those springs drop the card's speed when interrupted.
- **Reduced motion** is off by default in Motion. Set `<MotionConfig reducedMotion="user">`, and check `useReducedMotion()` before calling `animate()` on a motion value, which ignores that setting.
- **Never wait for an animation** before sending an intent.

### Gestures: our own Pointer Events handler

We will handle touch and mouse on the hand's container ourselves, with no gesture library and without Motion's `drag`.

- The logic is a **pure function** (state and event in, new state out) that knows nothing about the DOM, React or Motion. It can be unit tested, and the animation library can be swapped without touching it.
- The pointer is captured on the **container**, so removing the touched card mid-gesture doesn't lose the touch.
- `pointercancel` cancels the play. It is never a release.
- `touch-action: none` goes only on the areas that take gestures, not on the page, because it also blocks pinch zoom.
- Touch zones don't move while a finger is down. A match view that arrives mid-touch is applied when the finger lifts.

This holds no game rules: the handler only knows which cards the server's **Legal moves** offer.

### Starting values

Tuned by the owner on a 360 px wide phone. They are design values, so changing them needs no new ADR.

| | |
| --- | --- |
| Slide up to play | 140 px |
| Extra pull for each further card of a rank | 50 px |
| Flick to play | 1 px/ms |
| Free space under the hand | 42 px |

## Alternatives considered

- **react-spring with use-gesture**: half the size (24 kB gzip against 48.5 kB) and proven in the old game. But react-spring runs every frame on the main thread, and use-gesture has had no release since March 2024. By default use-gesture also captures the pointer on the touched card, and in our test it got stuck when that card was removed mid-drag. react-spring stays the fallback if Motion drops frames on real phones.
- **Motion's `drag`**: built to move the one element that was pressed.
- **Motion's `onPan` on the container**: works, but its code loads on demand, so an early touch is lost, and a touch that never moves gets no end event.
- **Motion's `layoutId`** for moving cards between zones: less code, but it can't correct for rotated parents and measures the DOM on every layout change. Our cards are rotated and change zone often.
- **GSAP, anime.js, dnd-kit, pragmatic-drag-and-drop**: their drag tools are built around moving one element or dropping it on a target.
- **View Transitions or the plain Web Animations API**: the first doesn't take touches on moving elements, and the second has no springs and loses speed when interrupted.

Sizes, sources and test results are in the [research notes](https://github.com/armandasalmd/stack-attack/blob/d7794912cbd237dee7e5913170e68d4614dc8edf/docs/research/animation-and-gesture-libraries.md).

## Consequences

- The app gets about 48.5 kB (gzip) of JavaScript for animation. Loading it with the match page instead of the whole app is an option.
- We own the gesture code, so it needs thorough unit tests. The prototype's `gesture.ts` (linked from #59) is the starting point; the rest of the prototype is thrown away.
- Dependabot still proposes Motion updates. Review them by playing on a phone, not only by the checks.
- Not tested yet: iOS Safari, the installed PWA, and clashes with the phone's own home and back gestures. The build issues must cover these.
