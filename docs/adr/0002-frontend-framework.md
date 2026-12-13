# 2. Use a React + Vite + TypeScript SPA for the frontend

- **Status**: Accepted
- **Date**: 2026-12-07

## Context

The backend is .NET: a realtime game service with authoritative rules, plus accounts and progression. The game screen is a fully client-side, WebSocket-driven UI. We also want a PWA (Stage 2) and an Android TWA (Stage 5), and cheap hosting.

## Decision

We will build `apps/web` as a single-page app with React, Vite and TypeScript, managed with pnpm, tested with Vitest, styled with Tailwind CSS v4, and linted and formatted with Biome (one tool, one `biome.json`). Accessible behaviour (dialogs, menus, forms) comes from the headless Base UI library, wrapped in our own small components in `src/components/ui/` styled with Tailwind (`cn()` helper in `src/lib/utils.ts`). Game visuals (board, cards) will be custom Tailwind. We will not use Next.js. The production build is static files served by nginx (or any static host/CDN).

## Alternatives considered

- **Next.js**: its server features (SSR, server actions, API routes) overlap with services we are building on purpose, add a Node server to deploy, and SSR adds little to a realtime game UI.
- **ESLint + Prettier**: the most common pairing and the widest rule ecosystem, but two tools, several config files and slower. We do not need plugin-only rules yet.
- **Oxlint** (the Vite template default): fast, but linter only, so we would still need a formatter.
- **shadcn/ui** (copy-in components on Radix or Base UI): deliberately out of scope for now. Our UI is mostly custom game visuals, so we start with Base UI directly and can adopt shadcn later without changing the primitives.
- **Radix UI**: an equivalent headless library; Base UI was chosen.
- **Other SPA frameworks (Vue, Svelte, Solid)**: fine technically, but React is the most in-demand for interviews.

## Consequences

- A static build is the simplest base for the PWA and the Android TWA, and deploys almost for free.
- No SSR/SEO. If marketing pages are ever needed, they can be a separate small static site.
- The browser calls the .NET services directly, so they need CORS configured (the game service reads `GAME_ALLOWED_ORIGIN`).
- Biome has fewer rules than ESLint and no third-party plugins. If we later need ESLint-only rules (for example type-aware ones), supersede this ADR; Biome can be kept as the formatter.
- Biome is independent of the TypeScript compiler version, so `apps/web` stays on the TypeScript 7 the Vite template ships.
