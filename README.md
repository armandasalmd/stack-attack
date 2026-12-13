# Stack Attack

A multiplayer card game for the browser and phone. Create a room, share the code with a friend and play in real time. The game server (.NET, WebSockets) owns the rules and the match state; the React web app renders it; further backend services will add accounts, progression and leaderboards. It is also a deliberate backend-engineering showcase: contract-first APIs, realtime concurrency, messaging and observability, built with a visible AI-assisted workflow.

Status: Stage 0 (foundations). Nothing playable yet.

## Tech stack

| Part | Tech | Role |
| --- | --- | --- |
| Frontend | React + Vite + TypeScript (SPA, no Next.js) | Renders match state, sends intents, shows the legal moves the server sends. Mobile-first, later a PWA. |
| Game room engine | .NET (ASP.NET Core minimal API, WebSockets; ADR 0005) | Authoritative match state and **all** game rules. |
| Identity | Firebase Authentication | Issues and manages tokens (guests, Google, email). No identity service of our own. |
| Accounts service | .NET minimal API, Postgres | Profiles and friends, keyed by the Firebase uid (Stage 3). |
| Progression service | .NET, Postgres | Stats, XP, ranks, match history, leaderboards (Stage 4). |

Contracts between parts are written first (TypeSpec to OpenAPI for REST, JSON Schema for WebSocket messages), and the clients and types are generated from them.

## Repository layout

```
apps/web/              React + Vite SPA
services/game/         .NET game room engine and API
services/accounts/     .NET profiles + friends            (health check only until Stage 3)
services/progression/  .NET progression                  (Stage 4)
contracts/             TypeSpec sources, generated OpenAPI, JSON Schemas, events
gen/                   generated clients and types
infra/                 docker-compose.yml, deploy/
docs/adr/              architecture decision records
docs/agents/           config for the agent skills
scripts/               repo scripts
assets/                logos and shared artwork
```

Folders appear as their stage needs them.

## Run it

Needs Docker, [task](https://taskfile.dev), and for native work .NET 10 and Node 22 + pnpm (`bash scripts/setup-cloud.sh` helps on a fresh box).

```bash
cp .env.example .env
task up
```

Then open http://localhost:3000; the page shows the game service health. `task test`, `task lint` and `task build` cover all three projects.

## Where to read more

- Architecture, rules and workflow for humans and agents: [`AGENTS.md`](AGENTS.md) (also read by Claude Code via [`CLAUDE.md`](CLAUDE.md))
- Decisions: [`docs/adr/`](docs/adr/)
- Domain language: [`GLOSSARY.md`](GLOSSARY.md)
