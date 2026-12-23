# Animation and gesture libraries for the Hand prototype

- **Read on**: 2026-12-23
- **Status**: research input for the phone prototype. The final choice becomes ADR 0010.

How to read this: **[S]** = read in published source, docs or a spec (linked at the end). **[T]** = I ran it (see "How it was tested"). **[I]** = my inference. "Phone" = only a real phone can answer it.

## Recommendation

**Build the prototype with Motion 15 (`motion/react`) for all animation, and a small hand-written Pointer Events handler on the Hand container for the gesture.** Don't use Motion's `drag`, and don't start with `layoutId`.

**Don't build a second full version.** Write the gesture as plain TypeScript that knows nothing about the animation library. Then a swap only touches the animation half. The fallback is `@react-spring/web` 10 with the same handler. Try it only if the phone shows that:

- Motion drops frames that react-spring might not, or
- the extra 31 kB gzip of JavaScript (48.5 against 17.8) turns out to matter.

`@use-gesture/react` is the thing to add if the hand-written handler grows past what we want to own.

Why:

1. **The gesture belongs to no library's drag model.** Drag APIs are built to move one element per gesture. "Browse, then slide" is one pointer stream on a container that drives different cards. The choice is a pan handler or raw events, and raw events are the simpler of the two here (see "Touch gesture").
2. **Motion covers the rest of the list**: springs that keep their velocity when interrupted, exit animations, reduced motion, and some animations off the main thread. react-spring has no off-main-thread path.
3. **Motion is the more actively released** of the two. That cuts both ways: three major versions between August and December 2026. Pin the exact version.

Set-up rules for the prototype, each backed below:

- Put `touch-action: none` on the Hand and on the Stack, not on the page.
- Capture the pointer on the **container**, not on the card.
- Treat `pointercancel` as "cancel the play", never as a release.
- Use springs with `stiffness`/`damping` or `visualDuration`. Never `duration`: those springs drop the velocity.
- Wrap the app in `<MotionConfig reducedMotion="user">`. The default ignores the setting.
- `animate(motionValue, …)` ignores that setting, so check `useReducedMotion()` before calling it.
- Keep every card in one flat layer and animate `x`, `y`, `rotate` and `scale` to measured positions.

## Comparison

| | Motion 15.0.3 | react-spring 10.1.2 + use-gesture 10.3.1 | Motion + own Pointer Events (**pick**) |
| --- | --- | --- | --- |
| React 19 in peerDependencies | Yes, `^18 \|\| ^19` | Yes, `^19.0.0`; use-gesture says `>= 16.8.0` | As Motion |
| Last release | 2026-12-15 | 2026-06-24; use-gesture **2024-03-21** | As Motion |
| Stable releases in 12 months | 97 | 4; use-gesture **0** | As Motion |
| Size, min+gzip | 48.5 kB, +6.5 pan/drag, +11.5 layout | 24.2 kB | 48.5 kB plus our handler |
| "Browse, then slide" | `onPan` on the container works, with quirks | `useDrag` on the container works, with quirks | Direct fit |
| Velocity kept on interrupt | Yes, except `duration` springs | Yes | Yes |
| Moving between zones | `layoutId`, or by hand | By hand only | By hand |
| Off the main thread | Some transform and opacity animations | Never | Some |
| Reduced motion | Built in, off by default | Hook, skips every spring | Built in |
| Licence | MIT | MIT | MIT |

## React 19 and release activity

- **Motion**: peers are `react ^18.0.0 || ^19.0.0`, all optional [S1]. The changelog keeps listing StrictMode and React 19 fixes, e.g. 13.1.1 and 15.0.3 [S2]. Majors 13.0, 14.0 and 15.0 reached npm or the changelog on 2026-08-05, 2026-10-02 and 2026-12-04.
- **react-spring**: peers include `^19.0.0` [S1]. React 19 support came with 10.0.0 (2025-05-14). The repo still develops against React 18.3.1 [S3]. Two "animation broken on v10" bug reports turned up in search (#2376, #2404); I could not open them.
- **use-gesture**: no release for 33 months, not marked deprecated on npm [S1]. The repo develops against React 18.2 [S4]. A search result shows a September 2026 issue (#711) offering the maintainer help with reviews and releases; I could not open it. Read it as dormant but not abandoned.
- All three ran under React 19.3.1 with StrictMode in my tests without errors [T].

GitHub pages and issue trackers are blocked here, so "does the maintainer respond" rests on release dates.

## Bundle size

Built with Vite 8.4.5, minified, `react` and `react-dom` external, gzip level 9, 1 kB = 1000 bytes [T]. "Async" chunks are fetched the first time a component needs them.

| Entry | Imports | min | gzip |
| --- | --- | --- | --- |
| Motion, `motion` only | `motion` | 97.0 | 38.0 |
| **Motion, what we would use** | `motion, AnimatePresence, MotionConfig, useMotionValue, useTransform, useSpring, animate, useReducedMotion` | 126.8 | **48.5** |
| … async, if `onPan` or `drag` is used | | 17.7 | 6.5 |
| … async, if `layout` or `layoutId` is used | | 36.8 | 11.5 |
| `LazyMotion` + `domAnimation` | the same hooks, `m.div` instead of `motion` | 120.0 | 43.4 |
| `LazyMotion` + `domMax` | as above | 172.9 | 59.6 |
| Motion values only | `animate, useMotionValue, useTransform, useMotionValueEvent` | 81.3 | 29.9 |
| `motion/mini` | `animate` (vanilla) | 8.3 | 3.2 |
| react-spring | `useSpring, useSprings, useTransition, animated, config, useReducedMotion, Globals` | 45.2 | 17.8 |
| use-gesture | `useDrag` | 20.0 | 6.8 |
| **react-spring + use-gesture** | both rows above | 65.3 | **24.2** |
| Motion + use-gesture | "what we would use" + `useDrag` | 147.0 | 54.8 |

- **`LazyMotion` saves little here**: 5 kB with static imports, because `animate()` and `useSpring` pull in the engine anyway. Its benefit is loading features later. Skip it in the prototype.
- Motion's docs say "around 33kb" for the first load of `motion` [S5]. I measured 38.0.
- **Vite's code splitting matters.** A second build with Vite gave the same up-front sizes (48.6 and 24.1 kB). esbuild instead put the pan, drag and layout code in the up-front chunk, about 65 kB [T].
- `motion/mini` is too small a feature set: no motion values, and springs must be passed in as functions [S6].

## Touch gesture

### Why not `drag`

Motion's `drag` starts from a press on the element and moves that element's own `x`/`y` [S6]. Swapping the dragged card mid-gesture is not part of it. `dragDirectionLock` picks one axis for good, while we go sideways first and then up.

### Motion `onPan` on the container

It works: one stream, listeners on `window`, `offset`, `delta` and `velocity` (px/s, over the last 100 ms) [S6][T]. The quirks:

- `onPanStart` waits for 3 px of movement. That number is fixed for `onPan`. `onPanSessionStart` does fire on touch, so a column can rise at once [S6][T].
- **A touch that never moves gets no `onPanEnd`** [T]. You need `onTap` as well to lower the column.
- **`onTap` also fires after a pan** that ends inside the container [T], so tap-to-select needs a guard.
- After the first move, `onPan` fires every frame, even when the finger is still (21 calls in 300 ms) [T]. This is why flick, hold, release correctly reports zero velocity.
- A system cancel arrives as `onPanEnd` with `event.type === "pointercancel"` [T]. Miss that check and a cancelled touch plays a card.
- **The pan code is loaded on demand in v15.** A touch before it arrives is lost: Motion replays an early press for `drag` only [S6]. Call `preloadFeatures()` at start.

### use-gesture `useDrag` on the container

It also works, and calls the handler on touch and on release, moved or not [T]. The quirks:

- **It can get stuck.** By default it captures the pointer on `event.target`, the card under the finger [S7]. I removed that card mid-drag (a server view could do this) and moved the finger out of the Hand: the events stopped and the end never came [T]. `pointer: { capture: false }` fixes it [T].
- `pointercancel` arrives as an ordinary `last` event with `canceled: false` [S7][T]. Check `event.type`.
- `velocity` has no sign, is in px/**ms**, and comes from the last event only, so it is noisy [S7][T]. Use `direction` for the sign.
- `axis: "lock"` picks one axis, the same mismatch as above. Thresholds, `filterTaps` and `swipe` are there if wanted.

### Raw Pointer Events (the pick)

Four handlers on the container: down, move, up, cancel. In my test, with `setPointerCapture` on the container, removing the touched card and leaving the Hand lost nothing [T]. We write ourselves: nearest column, the two modes (browse, slide), the play threshold with a different value for cancelling, tap detection, and ignoring a second finger (`isPrimary`). The mouse uses the same events.

- Velocity comes free if the finger drives a motion value: `animate(y, target, spring)` on release continued at the finger's speed without passing one [T]. Motion reads it from the last two updates, so for the flick decision keep our own average over about 100 ms [I].
- Keep the logic a pure function (`state, event → state`). It is then testable without a DOM [I].

### Scroll conflicts

- With `touch-action: auto`, an upward slide scrolled the page 126 px and the browser cancelled the gesture after two moves, in both libraries [T]. `touch-action: none` prevents it. It must be set **before** the touch: changes during a gesture are ignored [S8].
- `none` also blocks pinch zoom, which hurts low-vision players [S9]. So limit it to the Hand and the Stack.
- Motion sets `touch-action` for `drag` but not for `onPan` [S5][S6].

## Interrupting an animation

A spring towards 300 px was sent back to 0 after 10 frames. Positions per frame [T]:

| | Before → after the interrupt | Velocity kept |
| --- | --- | --- |
| Motion, `stiffness`/`damping` | 189.7, 216 → 231.6, 232.7, 222.1 | Yes |
| Motion, `visualDuration`/`bounce` | 168.1, 191.6 → 206.9, 209.9, 203.3 | Yes |
| Motion, `duration`/`bounce` | 197.9, 219.6 → **213.7**, 199.3 | **No**, it turns at once |
| react-spring | 217.2, 239.7 → 250.5, 245.8, 230.4 | Yes |

- Motion's source says why: a `duration` spring must end on time, so it starts from rest [S6]. `visualDuration` has respected velocity only since 14.12 (2026-11-10) [S2].
- Layout animations keep spring velocity since 14.13 (2026-11-12) [S2].
- Neither library blocks input while animating. "Animation never delays the player" is up to our code: never await an animation before sending an intent [I].

## Moving a card between zones

**By hand is the better start.** Every card lives in one absolutely positioned layer and animates to coordinates we compute from the zones' measured boxes.

- One mechanism covers play, spring back, burn, pick up, draw and opponents' cards [I].
- A card stays mounted, so an interruption is only a new target.
- Each card's order is a plain `z-index` in one layer. No parent clips it.
- Cost: we recompute the zones on resize and rotation.

**`layoutId`** worked too, including an interruption mid-flight with no jump [T]. Its limits:

- Motion's own source calls rotation and skew transforms "which projection can't correct for" [S6]. Don't rotate a column or Hand wrapper; rotate only the card.
- It scales the box, which distorts children unless they also get `layout`. Radius and shadow are corrected only when set through `style` or `animate` [S5].
- A card that stays mounted and gets a new `rotate` in `style` **snapped** to it. A card remounted in the other zone rotated smoothly [T].
- It measures the DOM on each layout change; `layoutDependency` limits that [S5]. No Web Animations were running during it, so it is main-thread work [T].
- Fixed and scrolling parents need `layoutRoot` / `layoutScroll` [S5].

**Cost with 50 cards** was not a deciding factor: committing one moved card took 3–5 ms with either approach at 4x CPU slowdown, a re-render with no change under 2 ms, and 30 cards moving at once held about 60 fps [T]. That is headless Chromium on a server, so treat it as "no obvious problem", not as a phone result.

A card flip is two faces, `rotateY` and `backface-visibility` in any option [I].

## Main thread or compositor

- **react-spring** computes every frame in JavaScript, and has no Web Animations call [S10][T].
- **Motion** can hand `x`, `y`, `scale`, `rotate` and opacity to the browser's Web Animations API (independent transforms since 14.2, 2026-10-13) [S2][S5]. These then survive a busy main thread.
- **Not always.** In my tests the `animate` prop and `useAnimate` on a plain element used it. **A value made with `useMotionValue` never did** [T]. In the source, the value must belong to the element, and `onUpdate`, inertia and running layout animations also rule it out [S6].
- So drive the card under the finger with motion values, and fly cards with the `animate` prop. If one card needs both, use two nested elements: outer for the finger, inner for the flight [I].
- Following a finger is main-thread work in every option.

## Reduced motion

- **Motion**: `reducedMotion` defaults to `"never"`. With `"user"`, transform and layout animations become instant, and opacity and colour still animate [S5]. I confirmed that `animate(motionValue, …)` still animates under `"user"`, while `useAnimate` jumps to the end [T].
- **react-spring**: `useReducedMotion()` turns on a global skip for **every** spring, fades included [S10].

## Testing

Checked with Vitest 5.1.2, jsdom 31.3.0 and Testing Library [T].

- jsdom 31 has `PointerEvent`, `setPointerCapture` and `matchMedia`. It has no `Element.animate` (Motion falls back to JavaScript) and no layout, so every measured box is zero. Test the gesture logic as a function and pass boxes in.
- `MotionGlobalConfig.skipAnimations = true` ends Motion animations at once. For react-spring it is `Globals.assign({ skipAnimation: true })`. Both still need a tick.
- Under Vitest, `onPan` and `drag` do nothing until `await preloadFeatures()`; Motion's docs say the same [S5][T]. The pick avoids this.
- `fireEvent.pointerDown/Move/Up` drove both `onPan` and `useDrag`. I didn't run the raw handler in jsdom, only in Chromium.
- **Playwright**: Chromium accepted real touch sequences, cancels included, through the DevTools command `Input.dispatchTouchEvent`. It is Chromium only.

## Licence and AI tooling

- Motion, react-spring and use-gesture are MIT [S1].
- **Free**: the `/motion` skill (MIT per Motion's docs) and the MCP server at `https://mcp.motion.dev` for docs search. No account needed [S1][S5].
- **Paid (Motion+)**: premium example source, performance audits, CSS spring generation. Sold as a one-time Personal licence or a yearly Business plan per seat [S1]. Motion's own pages disagree on whether CSS springs are paid [S5][S11].
- **Price**: US$399 one-time for Personal, from a search result for `motion.dev/plus` on 2026-12-23. **I could not open that page**, and found no Business price.
- We need none of the paid parts. The repo's `context7` server already serves the Motion docs.

## Ruled out

- **GSAP 3.15** (Draggable + Flip: 46.1 kB): free, plugins included, but under its own "no charge" licence, not an open-source one [S1]. I could not read its terms. `Draggable` is built around moving one element [I].
- **anime.js 5.1** (animate + draggable: 21.3 kB, MIT): v5 is three weeks old, and its draggable is also built around one element [I].
- **dnd-kit** (`@dnd-kit/react` 0.5.4, 32.7 kB): for picking up an item and dropping it on a target. Still 0.x; the older `@dnd-kit/core` last shipped in December 2024.
- **Atlassian pragmatic-drag-and-drop** (6.2 kB): built on the browser's native `dragstart`, so the browser draws the dragged image, not us [S12].
- **View Transitions / React `<ViewTransition>`** (stable in React 19.3): React waits for the running transition before it starts the next, and the elements being animated don't respond to touch [S13][S14]. Both break "a new view can arrive any time".
- **Plain Web Animations API**: 0 kB, but no springs and no velocity on interrupt. We would rebuild Motion.

## Open questions for the phone prototype

1. Does browsing feel direct at 60 fps on a mid-range Android phone with 15+ cards?
2. Which distance and flick speed play a card, and how far back cancels? Does a sideways browse with some upward drift play by accident?
3. Do upward slides near the bottom edge, or browsing near the side edges, trigger the system's home or back gestures? `touch-action` doesn't cover those [I].
4. Does pulling the Stack down trigger pull-to-refresh, in the browser, the installed PWA and the Android wrapper?
5. Do Motion's off-main-thread flights look smoother than motion-value flights while a server view renders? This decides whether two nested elements are worth it.
6. Does a catch mid-flight look continuous when the flight runs in the Web Animations API?
7. Is iOS Safari any different? Everything here ran in Chromium.
8. Does a Hand of 15+ still give a column wide enough to hit on 390 px?

## How it was tested

React 19.3.1 in StrictMode, built with Vite, in headless Chromium at 390×844 with touch input sent through the DevTools protocol. The scripts were throwaway and are not in the repo.

**Blocked by the network policy, so not read directly**: motion.dev, react-spring.dev, use-gesture.netlify.app, gsap.com, animejs.com, react.dev, developer.mozilla.org, w3.org, and GitHub pages and API. For these I used the same text from the projects' public repos, the npm packages, or Context7's copy of the docs. GitHub issues and the Motion+ price come from search results only.

## Sources

- **[S1]** npm registry (`npm view`) and the README, `package.json` and licence fields of each published package, versions as above
- **[S2]** Motion [CHANGELOG](https://raw.githubusercontent.com/motiondivision/motion/main/CHANGELOG.md)
- **[S3]** react-spring root [package.json](https://raw.githubusercontent.com/pmndrs/react-spring/main/package.json)
- **[S4]** use-gesture root [package.json](https://raw.githubusercontent.com/pmndrs/use-gesture/main/package.json)
- **[S5]** Motion docs through Context7: [bundle size](https://motion.dev/docs/react-reduce-bundle-size), [motion component](https://motion.dev/docs/react-motion-component), [layout animations](https://motion.dev/docs/react-layout-animations), [MotionConfig](https://motion.dev/docs/react-motion-config), [performance](https://motion.dev/docs/performance), [upgrade guide](https://motion.dev/docs/react-upgrade-guide), [drag](https://motion.dev/docs/react-drag), [AI Kit](https://motion.dev/docs/ai-kit)
- **[S6]** `motion-dom` 15.0.3 `dist/es`: `gestures/pan/PanSession.mjs`, `gestures/drag/VisualElementDragControls.mjs`, `animation/generators/spring.mjs`, `animation/NativeAnimation.mjs`, `animation/waapi/supports/waapi.mjs`, `animation/waapi/transforms/TransformAnimation.mjs`, `projection/utils/has-transform.mjs`; `framer-motion` 15.0.3 `dist/es`: `gestures/pan/index.mjs`, `gestures/drag/early-press.mjs`, `render/components/motion-async/loaders.mjs`, `render/html/use-props.mjs`
- **[S7]** `@use-gesture/core` 10.3.1 `dist/actions-fe213e88.esm.js`: `Engine.compute`, `DragEngine`; [options docs](https://raw.githubusercontent.com/pmndrs/use-gesture/main/documentation/pages/docs/options.mdx)
- **[S8]** W3C [Pointer Events source](https://raw.githubusercontent.com/w3c/pointerevents/gh-pages/index.html), "touch-action"
- **[S9]** MDN source: [touch-action](https://raw.githubusercontent.com/mdn/content/main/files/en-us/web/css/reference/properties/touch-action/index.md), [pointercancel](https://raw.githubusercontent.com/mdn/content/main/files/en-us/web/api/element/pointercancel_event/index.md)
- **[S10]** `@react-spring/core` and `@react-spring/shared` 10.1.2 `dist/*.modern.development.mjs`: `SpringValue.advance`, `useReducedMotion`
- **[S11]** Motion [AI Kit README](https://raw.githubusercontent.com/motiondivision/ai-kit/main/README.md)
- **[S12]** `@atlaskit/pragmatic-drag-and-drop` 4.0.2 `dist/esm/adapter/element-adapter.js`
- **[S13]** React docs source: [ViewTransition](https://raw.githubusercontent.com/reactjs/react.dev/main/src/content/reference/react/ViewTransition.md)
- **[S14]** W3C [CSS View Transitions source](https://raw.githubusercontent.com/w3c/csswg-drafts/main/css-view-transitions-1/Overview.bs)
