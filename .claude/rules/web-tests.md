---
paths:
  - "apps/web/**/*.test.ts"
  - "apps/web/**/*.test.tsx"
---

# Web test standards

- **Location**: a `__tests__` folder next to the unit, named after it: `socket/socket.ts` → `socket/__tests__/socket.test.ts`. Test helpers and fakes live there too.
- **Names**: every case starts with a lowercase "should" and states one behaviour: `it('should retry after 1006')`. Group with `describe` when a file covers several areas.
- **Behaviour over internals**: assert what a caller or player sees. Find elements by role and name, then by text.
- **Time**: use fake timers for delays and retries; real waits make tests slow and flaky.
- **Isolation**: undo what a test changes (timers, globals, spies). Reset a store with `useXStore.setState(useXStore.getInitialState(), true)`.
- **Game socket**: use `FakeGameServer` (`src/socket/__tests__/fake-game-server.ts`). Any test that renders `AppLayout` needs one.
