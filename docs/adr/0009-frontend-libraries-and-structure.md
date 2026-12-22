# 9. Use Zustand, React Router, a hand-written socket client and feature folders in the web app

- **Status**: Accepted
- **Date**: 2026-12-17

## Context

ADR 0002 picked React, Vite, TypeScript, Tailwind CSS v4, Base UI, Biome and Vitest. It did not say how the web app holds state, routes, talks to the game socket, shows toasts and dialogs, handles text, or lays out its folders. The lobby (#8), the socket client (#32) and the board (#22) all need those answers.

Constraints:

- The frontend holds no game rules (hard rule 1). It keeps what the server sent and sends intents.
- One WebSocket serves the whole app (ADR 0005). It lives outside React, so state and toasts must be writable from outside React.
- The app becomes a PWA in Stage 2, so it should not depend on third-party CDNs.
- Stage 3 adds Firebase sign-in and the accounts REST API. Nothing here should need a rewrite then.

Animation and gesture libraries are a separate decision (#28, ADR 0010).

## Decision

### State: Zustand

We will use Zustand with three stores in `src/stores/`:

| Store | Holds |
| --- | --- |
| `connection` | Socket status, last close code, round-trip time |
| `game` | Room state, match view, pending `RequestId`s |
| `ui` | Selected cards, open drawer |

The socket client writes to them from outside React. The devtools middleware is on in development only.

**Requests and replies**: the `RequestId`s of pending intents live in the `game` store and are matched to `IntentRejected` (#21). This is built together with the intents (#8, #22).

### Routing: React Router, declarative mode

We will use `<BrowserRouter>` and `<Routes>`, without loaders or actions, because data arrives over the socket.

| Path | Page |
| --- | --- |
| `/` | Redirects to `/play` until the landing page takes it |
| `/play` | Home: create or join a room |
| `/r/:code` | The lobby, then the match on the same URL |
| anything else | "Not found" |

**Connection ownership**: an app layout route wraps `/play` and `/r/:code` and owns the one app-wide socket. Routes outside it (the landing page, `/login` later) never open a socket. In Stage 1 every **Guest** counts as signed in. In Stage 3 the layout checks for a Firebase user instead, which keeps anonymous page visits from opening connections to the server.

**SPA hosting**: nginx falls back to `index.html` (`apps/web/nginx.conf`), so a deep link such as `/r/abc123` loads the app. Any other static host needs the same fallback.

### WebSocket client: hand-written

We will write the client ourselves in `src/socket/`, with no library (#32):

- It sends `Identify` as the first message and waits for `ServerHello`.
- After an unexpected close it retries after 1, 3, 3 and 3 seconds, showing a "Reconnecting…" toast.
- When all retries fail, a "Connection lost" modal offers **Retry** (one attempt) or **Go home** (to `/play` in an offline state).
- It never reconnects by itself after 1008 or 1009 (a client bug), 4000 (unsupported protocol version) or 4001 (replaced by a newer connection).

### UI

- **Toasts, dialogs and the drawer**: Base UI's Toast, Dialog and Drawer, wrapped in `src/components/ui/`. No extra toast library. Base UI's global toast manager lets the socket client raise toasts from outside React.
- **Icons**: `lucide-react`, named imports only, so only the icons we use are bundled.
- **Font**: Fredoka (variable, 300–700), self-hosted with `@fontsource-variable/fredoka`. Vite bundles the `.woff2` files into `dist/` and nginx serves them from our origin. Weight 600–700 is for display text (titles, buttons, banners), 400 for body text.
- **Palette**: the logo's colours (`assets/logo/stack-attack-logo-full.svg`): brown `#421814`, yellow `#FBC531`, cream `#FEE7BC`, and red for suits and danger. They sit behind the existing semantic tokens in `src/index.css`, with a dark mode. The palette may change later; the token names should not.
- **i18n**: `react-i18next`, English only, no language picker. Strings live in `src/i18n/locales/en.json` with typed keys, so a missing key is a compile error. The page is `<html lang="en">`.

### Structure

| Folder | Holds |
| --- | --- |
| `src/features/lobby`, `src/features/match` | Screens and their components |
| `src/socket/` | Protocol, socket client, Guest ID |
| `src/stores/` | Zustand stores |
| `src/components/ui/` | Base UI wrappers and shared components |
| `src/i18n/` | i18n setup and strings |

### Testing

Vitest and Testing Library stay. `mock-socket` (dev dependency) stands in for the server in tests of the socket client and stores. Playwright covers end-to-end tests (#23).

### Dependencies

- **Versions**: `^` ranges, like the rest of `package.json`. The lockfile makes installs reproducible.
- **Updates**: Dependabot (`.github/dependabot.yml`) runs weekly for npm (`apps/web`), NuGet (`backend/`) and GitHub Actions. All bumps, majors included, are grouped into one PR per ecosystem. Majors first got their own PRs; that was changed on 2026-12-22 because it opened too many to manage.

### Not now

- **REST data**: nothing calls accounts until Stage 3. TanStack Query is the likely pick then.
- **Forms**: Stage 1 has one input, the room code. No form library.

## Alternatives considered

- **React context or Redux Toolkit for state**: context re-renders every consumer on each change and can't be written from outside React. Redux Toolkit can, but brings more ceremony than three small stores need.
- **React Router's data or framework mode, or TanStack Router**: their loaders solve fetching per route, which a socket-driven app doesn't do.
- **A reconnecting-WebSocket library**: it would cover the backoff, but the handshake, the close-code rules and the modals are ours anyway.
- **Sonner or another toast library**: Base UI already has toasts, including a manager usable outside React.
- **Google Fonts CDN**: breaks offline use in the PWA and sends every player's IP address to a third party.
- **Plain strings instead of i18n**: less code today, but pulling strings out of every component later is tedious work.

## Consequences

- The socket code can be tested without React, and components without a socket: both only touch the stores.
- Moving between `/play` and `/r/:code` keeps the connection, because the layout stays mounted.
- We own the reconnect logic, so its timings and close codes need thorough tests (#32).
- Every visible string goes through `en.json`, which is a small cost per component.
- Dependabot adds at most three PRs a week to review. A breaking major blocks its whole group until it is fixed or ignored.
