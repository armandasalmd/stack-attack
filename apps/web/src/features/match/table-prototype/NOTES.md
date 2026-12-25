# PROTOTYPE: the phone table (throwaway)

Question (issue #60): where does everything sit on an upright phone, for 2 to 5 players, with the tuned hand underneath?

Three structurally different layouts, switched by the bar at the top: A `#arc`, B `#strip`, C `#focus`.
Run `pnpm prototype:table`; `pnpm prototype:table:build` writes one HTML file (`dist/table-prototype/table-prototype.html`).

- The hand is variant A of the hand prototype with its final settings (slide 140 px, +50 px per extra card, flick 1 px/ms, 42 px free under the hand). `gesture.ts`, `layout.ts`, `CardView.tsx` are imported from `../hand-prototype`, not copied.
- `layouts.ts` is where every layout puts things. It also says when something runs out of room (the red "no room" tag).
- `state.ts` is a fake match: opponents play, pick up and burn on a timer, so the turn marker moves. No rules here.
- Header: `‹ ›` switch layout, `2P` to `5P` cycles the player count (you included), Options has the screen size (320×568, 360×640, 390×844), a pause for the other players, "Finish an opponent", and more.
- Pick up: slide the Stack down 90 px and let go, or the "Collect pile" button.
- Never merge this folder. Rewrite the winner properly.
