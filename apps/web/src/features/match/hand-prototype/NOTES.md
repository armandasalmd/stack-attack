# PROTOTYPE: the hand (throwaway)

Question (issue #59): how does a player hold, browse and play cards with one thumb, from 3 cards to 15 or more?

Three variants of the hand on one fake match table, switched by the bar at the top (not the bottom: the hand is there):
A `#browse`, B `#two-rows`, C `#scroll`. Run `pnpm prototype:hand`; `pnpm prototype:hand:build` writes one HTML file.

- `gesture.ts` is the touch logic as a pure function, with no React or Motion. It is the part worth porting.
- `fake-server.ts` stands in for the game service. Which cards are playable is made up; no rules here.
- Never merge this folder. Rewrite the winner properly.
