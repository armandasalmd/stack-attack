# apps/web: frontend conventions

Root rules live in `../../AGENTS.md`; the decisions are ADR 0002 (framework) and ADR 0009 (libraries and structure).

- **No game rules here.** Render the state and legal moves the server sends, and send intents.
- **Folders**: `src/features/lobby`, `src/features/match` and `src/features/connection` (screens and their components), `src/game/` (protocol, socket client, Guest ID), `src/stores/`, `src/components/ui/` (Base UI wrappers), `src/i18n/`, `src/api/` (short names for REST types), `src/gen/` (generated, never edit). Import across folders with `@/`.
- **Stores** (Zustand, `src/stores/`): `connection`, `game` and `ui`; don't add a fourth without a reason. Code outside React writes with `useXStore.setState(...)`. Components read with a selector, `useXStore((s) => s.field)`, so they re-render only when that field changes. State used by one component stays in `useState`.
- **Routes** (React Router, declarative mode, `src/App.tsx`): import from `react-router`. Routes that need the game service go inside `AppLayout`, which owns the one app-wide socket. Routes outside it must never open a socket.
- **Connection**: `gameSocket` (`src/game/socket.ts`) owns the socket, its retries and its toasts, and writes to the `connection` store; `src/features/connection` shows the modals and the offline banner. Disable whatever sends to the server unless `status` is `connected`.
- **UI**: use the wrappers in `src/components/ui/`, not `@base-ui/react` directly; add a wrapper when a new primitive is needed. Raise toasts with `toastManager.add(...)`, which also works outside React.
- **Styling**: Tailwind with the semantic colour tokens from `src/index.css` (`bg-primary`, `text-danger`), never raw colours. Write the tokens' values in `oklch()`. Keep both light and dark mode working. Weight 600–700 for titles, buttons and banners, 400 for body text. Mobile first.
- **Text**: every visible string, `aria-label`s included, goes in `src/i18n/locales/en.json`. Use `useTranslation()` in components and `i18n.t()` from `@/i18n` elsewhere. Keys are typed; missing `{{variables}}` are not caught, so check those.
- **Icons**: named imports from `lucide-react`. Add `aria-hidden` when the icon is decorative.
- **Tests**: Vitest and Testing Library, next to the file they test (`x.test.tsx`). `src/test-setup.ts` loads i18n and cleans up the DOM. Use `FakeGameServer` (`src/game/fake-game-server.ts`, on `mock-socket`) for the game socket; any test that renders `AppLayout` needs one. Reset a store you changed with `useXStore.setState(useXStore.getInitialState(), true)`.
- **Dependencies**: `^` ranges. Change them with the pnpm version pinned in `.github/workflows/web.yml` (`npx pnpm@<version> add ...`); older versions drop fields from the lockfile.
- Commands, from this folder: `pnpm dev`, `pnpm test`, `pnpm lint`, `pnpm format`, `pnpm build`.
