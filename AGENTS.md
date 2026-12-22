# Stack Attack: agent guide

This is the canonical rules file for every coding agent working in this repo (Claude Code, OpenCode, Codex and others). `CLAUDE.md` imports this file, so edit rules **here**, not there.

## What Stack Attack is

A multiplayer card game: a mobile-responsive web app first, then an installable PWA, later an Android Play Store app that wraps the web app.

The repo has two equal goals:

1. **Ship a playable product.**
2. **Practise in-demand backend skills** (contract-first APIs, realtime and concurrency in .NET, modern .NET, messaging, observability, CI/CD). The repo is interview material, so keep code idiomatic, decisions recorded and the AI workflow visible.

The owner is rusty on .NET. Prefer simple, well-explained choices over clever ones, and explain non-obvious code in comments or the PR body.

## Target architecture

| Part | Tech | Role |
| --- | --- | --- |
| `apps/web` | React + Vite + TypeScript SPA (no Next.js) | Renders state, sends intents, shows the legal moves the server sends. |
| `backend/game` | .NET (ASP.NET Core minimal API, long-running host; see ADR 0005) | Realtime WebSockets. Authoritative match state and **all** game rules. Each match is an actor (`Channel<T>` inbox, one `Task`); a `MatchManager` registry, per-seat timers for dropped connections, and a `BackgroundService` for turn timeouts and abandoned matches (Stage 2). Rules are a pure class library with xUnit tests. |
| Rooms and lobbies | .NET (inside `backend/game`) | Rooms and lobbies live in the game service, not a separate one (a lobby turns into a match on the same socket). Emoji and waves are plain realtime messages. |
| Identity | Firebase Authentication (external) | Issues and manages tokens: email/password, Google, anonymous guests. We run no identity service. Stage 3. |
| `backend/accounts` | .NET (ASP.NET Core minimal APIs, EF Core) | Profiles (username, display name, avatar, settings) keyed by the Firebase uid, plus friends and invites. Stage 3. |
| `backend/progression` | .NET | Stats, XP, ranks, match history, leaderboards, and the coin economy (balances, payouts, daily rewards; ADR 0007). Consumes `MatchFinished`. Stage 4. |
| Data | Postgres (EF Core), Redis (game/session state) | Free-tier managed Postgres or one small VM first. |
| Messaging | RabbitMQ or NATS (undecided) | Stage 4. Decide before choosing how progression consumes events. |

Three backend services: **game**, **accounts** (including friends) and **progression**. Social can be split out of accounts later if it grows. Each fact has one owning service; the others store only the Firebase **uid** (no cross-service foreign keys) and fetch names/avatars with a batch lookup (`GET /profiles?ids=`), or from `ProfileUpdated` events later. History rows keep a name snapshot from match time.

Boundaries and contracts:

- **Tokens**: Firebase ID tokens are standard JWTs. Game and accounts each verify them locally (signature via Google's public keys, issuer, audience, expiry); nobody calls Firebase or accounts per request. Browsers can't set headers on a WebSocket, so the client sends the token as its first message and the game service closes the socket if it is missing or invalid. In Stages 1–2 there is no auth, only a local guest ID, behind a small "identify the player" interface in the game service so the swap is small.
- **FE ↔ .NET REST**: code-first. Request/response DTOs are plain C# records with DataAnnotations (validated by minimal APIs, `AddValidation()`). `Microsoft.AspNetCore.OpenApi` writes `contracts/openapi/<service>.json` (OpenAPI 3.1) at build time under `task gen`; the file is committed. openapi-typescript generates TS types from it into `apps/web/src/gen/<service>.ts`; `apps/web/src/api/` gives them short names.
- **FE ↔ game**: raw WebSockets with `System.Text.Json`. Messages are C# records in `backend/game/Game.Messages` (records only, no logic). Tapper (ADR 0005) generates TS types into `apps/web/src/gen/game-messages/`; generated files are committed. Tapper emits no `type` union, so `apps/web/src/socket/protocol.ts` maps each discriminator to its generated type by hand (tests on both sides keep it complete).
- **Service ↔ service**: plain HTTP REST. The called service owns a `<Name>.Client` project holding its DTO records and a small typed `HttpClient` wrapper; callers reference it. No client code generation. Only accounts has one today (`Accounts.Client`); there is no `Game.Client` because nothing calls game over HTTP.
- **Async events** (Stage 4): C# records in a records-only project shared by publisher and consumers, decided in an ADR then.
- API docs are served with **Scalar** at `/scalar` on each service. Spectral lints the documents (`contracts/.spectral.yaml`) and `oasdiff breaking` fails a PR that breaks one, in the `contracts` workflow.
- `/healthz` is operations, not a contract: plain text from ASP.NET Core health checks (`StackAttack.Core`), excluded from OpenAPI.
- **No Protobuf, Buf or gRPC.**

### Monorepo layout

```
apps/web/              React + Vite SPA
apps/android/          TWA or Capacitor wrapper (later)
backend/               everything .NET; nothing .NET lives outside it
  StackAttack.slnx     every .NET project; each service also has its own <Name>.slnx
  Directory.Build.props  shared .NET settings (net11.0, nullable, implicit usings, warnings as errors)
  core/                StackAttack.Core: shared .NET plumbing only (options, /healthz, CORS; see backend/core/CLAUDE.md)
  game/                .NET game service: Game.Api, Game.Messages, Game.Rules, Game.Rules.Tests.Unit, Game.Api.Tests.Integration
  accounts/            .NET accounts service: Accounts.Api, Accounts.Client, Accounts.Api.Tests.Integration
  progression/         .NET progression service (later)
contracts/             generated OpenAPI documents (committed), events later
infra/                 docker-compose.yml, deploy/
docs/adr/              architecture decision records
docs/agents/           config for the agent skills (issue tracker, labels, domain docs)
scripts/               repo scripts (e.g. setup-cloud.sh)
.claude/skills/        Matt Pocock's skills, committed
.claude/rules/         rules scoped to matching files (Claude Code loads them; others follow the pointers in CLAUDE.md)
GLOSSARY.md            domain language
Taskfile.yml           root task runner (task gen / up / test)
```

Folders appear as their stage needs them. Clients live under `apps/`, the .NET backend under `backend/`; the repo root keeps only what spans both (contracts, infra, docs, scripts, the Taskfile and `.github/`). Per-service `AGENTS.md`/`CLAUDE.md` files are added when each service folder is created.

.NET layout (ADR 0006): each service folder under `backend/` holds `<Name>.Api` (the host), `<Name>.Client` only if another service calls it (DTO records and a typed `HttpClient`; references nothing in the repo) and `<Name>.Api.Tests.Integration` (`WebApplicationFactory`), plus any service-specific projects. Test projects are named `<project under test>.Tests.<Unit|Integration>`, e.g. `Game.Rules.Tests.Unit` (plain unit tests of the rules library) and `Game.Api.Tests.Integration` (the host booted in memory). Root namespaces are `StackAttack.<Project>` (e.g. `StackAttack.Accounts.Api`); folder, csproj and assembly names keep the plain project name. `.Api` projects reference `backend/core/StackAttack.Core.csproj`; `Game.Rules` and `Game.Messages` reference nothing. The Dockerfiles build with `backend/` as context (`docker build -f backend/<name>/Dockerfile backend`).

## Legacy reference

`luggage-game` (old React UI) and `luggage-game-api` (old API) are earlier iterations of this game. They are **read-only reference only**.

- Local sessions: the sibling folders `../luggage-game` and `../luggage-game-api`. `.claude/settings.json` allows reading them and denies edits. No other sibling folder is allowed.
- Cloud sessions: both repos are attached to the project as extra repos.
- Never write to them and never copy code wholesale. Stack Attack is built from scratch; port ideas in a PR, written fresh. Game rules live only in the game service.
- Use the `explore-legacy` skill to read them.

## Cost and hosting

This is a pet project, so run it on free tiers. Services are plain containers (minimal APIs, no Azure Functions) so `docker compose` runs what gets deployed; deploy to a scale-to-zero container host or one small VM. The database is the real cost driver: use a free-tier Postgres. Deployment itself is a Stage 2 concern.

## Hard rules

1. **Game rules live only in the game service** (`backend/game`, a pure rules library). Never duplicate rule logic in the frontend or in other services, and never share rule code. The frontend renders state, sends intents and receives legal moves from the server.
2. **Contracts are code, not logic.** Boundary types are C# records in dedicated contract projects (`<Name>.Client`, `Game.Messages`) with no behaviour. Nothing else is shared between services; rule code is never shared.
3. **Boundary changes start at the C# DTO or message record.** Change the record, run `task gen` (regenerates `contracts/openapi/*.json` and the TS types), commit the generated files, and update every consumer **in the same PR**.
4. **Respect stage order** (below). Don't build a later stage's features early unless the issue asks for it.
5. **Never commit secrets.** Only `.env.example` files with placeholder values. Keep production configs and anti-cheat heuristics out of the repo.
6. **PRs into `main`, even solo.** Keep `main` clean; no direct pushes.
7. **Record significant decisions as ADRs** in `docs/adr/` (see ADR 0001).
8. Idiomatic code per language; native tooling per language (`dotnet`, `pnpm`). No Turborepo/Nx.

## Stages

Playable first. Work on the current stage unless an issue says otherwise.

0. **Foundations**: skeleton, Taskfile, docker-compose, OpenAPI and TS type generation (`task gen`), per-project GitHub Actions, agent docs. *(current)*
1. **Playable game**: game service WS server (.NET), match rooms, authoritative in-memory state; lobby (create/join by code or link), board, card interactions, responsive UI; guest ID stored locally, no auth; thorough xUnit rules tests. Done when two people can play a full match in browsers.
2. **Robust and installable**: reconnect/resume, timeouts, abandoned games, Redis match state, PWA, first cheap deploy.
3. **.NET services**: Firebase Authentication for identity (anonymous guests link to Google/email accounts and keep the same uid), accounts service with Postgres + EF Core profiles and friends, Firebase JWTs validated by the game service.
4. **Events**: The game service publishes `MatchFinished`; .NET progression consumes (stats, history, XP, ranks, leaderboards, coins, entry fees, payouts, daily rewards); outbox pattern, idempotent consumers; matchmaking.
5. **Polish**: OpenTelemetry end to end, per-service CI/CD, Android TWA to Play Store, rate limiting, anti-cheat, k6 load tests, a richer coin economy (ADR 0007).

## Commands

Run from the repo root (task is installed by `scripts/setup-cloud.sh`).

| Command | What it does |
| --- | --- |
| `task up` / `task down` | Build and run web (`:3000`), game (`:8080`) and accounts (`:8081`) with docker compose; stop them |
| `task dev:web` / `dev:game` / `dev:accounts` | Run one project natively with hot reload (web `:5173`, game `:8080`, accounts `:8081`, docs at `/scalar`) |
| `task test` | `dotnet test backend/StackAttack.slnx`, `pnpm test` (also `test:game`, `test:accounts`, `test:web`) |
| `task lint` | `dotnet format backend/StackAttack.slnx --verify-no-changes`, Biome (`biome check`) |
| `task build` | `dotnet build backend/StackAttack.slnx`, `pnpm build` |
| `task gen` / `task gen:check` | Regenerate OpenAPI and TS types from the C# DTOs and messages; check nothing generated is stale (also `gen:openapi`, `gen:messages`, `gen:ts`) |
| `bash scripts/setup-cloud.sh` | Install/verify the toolchain (cloud sessions, or a fresh Linux box) |

Config is environment variables; copy `.env.example` to `.env`. Per-project rules: `apps/web/CLAUDE.md`, `backend/game/CLAUDE.md`, `backend/accounts/CLAUDE.md`, `backend/core/CLAUDE.md`.

## Workflow

- Work is tracked in **GitHub Issues** on `armandasalmd/stack-attack`; new issues are auto-added to the Kanban GitHub Project board.
- One issue → one branch → one PR that says `Closes #<n>`.
- Use the skills below to go from idea → spec → tickets → TDD implementation → review. Ask `/ask-matt` if unsure which skill fits.
- Cloud sessions: see "Cloud sessions" below.

### Contract workflow

A change to anything that crosses a boundary is one PR:

1. Edit the C# record: a REST DTO in `<Name>.Client` (or the endpoint in `<Name>.Api`), or a WebSocket message in `Game.Messages` (a new message also gets a `[JsonDerivedType]` line and a line in `apps/web/src/socket/protocol.ts`).
2. Run `task gen`: builds the backend with OpenAPI emission on (`contracts/openapi/*.json`), runs Tapper (`apps/web/src/gen/game-messages/`) and openapi-typescript (`apps/web/src/gen/*.ts`). Never edit generated files.
3. Update every consumer (web app, other services' calls through `<Name>.Client`) until `task build` and `task test` pass.
4. Commit the records, generated files and consumers together. CI runs `task gen:check`, Spectral and `oasdiff breaking`; a breaking REST change needs a new endpoint or version, not an edit.

### CI and branch protection

GitHub Actions in `.github/workflows/`, each path-filtered so a PR runs only what it touches: `web.yml` (`apps/web/**`), `backend.yml` (`backend/**`) and `contracts.yml` (contracts, generated TS, `*.Client`, `*.Api`, `Game.Messages`).

`main` is protected in the repo settings (Settings → Rules → Rulesets, target `main`), not from code:

- Require a pull request before merging (0 approvals: solo project), block force pushes and deletion.
- **No required status checks yet.** GitHub leaves a required check *pending* forever when its workflow is skipped by a path filter, which would block every PR that doesn't touch all three areas. Merge only with all triggered workflows green. To require checks later, make the workflows always run and skip jobs with a paths filter inside the job, then require the job names.

### Skill cheat sheet

| When | Skill |
| --- | --- |
| Not sure which skill to use | `/ask-matt` |
| Align on a change before coding; sharpen terms, update `GLOSSARY.md`/ADRs | `/grill-with-docs` (or `/grill-me` for non-code) |
| Turn a conversation into a spec issue | `/to-spec` |
| Break a spec/plan into tracer-bullet tickets | `/to-tickets` |
| Plan something too big for one session | `/wayfinder` |
| Move issues through triage labels | `/triage` |
| Build a spec or tickets | `/implement` (one agent) or `/implement-spec` (parallel subagents) |
| Red-green-refactor | `tdd` |
| Hard bug or perf regression | `diagnosing-bugs` |
| Find deepening/refactor opportunities | `/improve-codebase-architecture` |
| Review a diff against standards and the issue | `code-review` |
| PR body shape | `pr` |
| Hand a session off | `/handoff` |
| Improve the agent setup after a session | `/retro` |

## Agent skills

### Issue tracker

Issues live in GitHub Issues on `armandasalmd/stack-attack` (use `gh`; in cloud sessions use `gh api` REST, not `gh issue`). See `docs/agents/issue-tracker.md`.

### Triage labels

Default vocabulary: `needs-triage`, `needs-info`, `ready-for-agent`, `ready-for-human`, `wontfix`. See `docs/agents/triage-labels.md`.

### Domain docs

Single-context: `GLOSSARY.md` and `docs/adr/` at the repo root. See `docs/agents/domain.md`.

## Matt Pocock's skills: install and update

- Installed **project-level, as copies** in `.claude/skills/` (27 skills: the `engineering` and `productivity` sets of [`mattpocock/skills`](https://github.com/mattpocock/skills)). `skills-lock.json` pins the upstream commit.
- Claude Code reads `.claude/skills/`. OpenCode also discovers skills in `.claude/skills/`, so both agents share one copy.
- **Don't also install the `mattpocock-skills` Claude Code plugin** on your machine, or every skill shows up twice.
- Update: `npx skills@latest update -p`, review the diff, commit in a PR. Add newly published skills with `npx skills@latest add mattpocock/skills -a claude-code --copy -s <name>`.
- Local edits to a skill are allowed (they're meant to be adapted), but note them in the PR because an update will overwrite them.

## MCP servers

Project-level servers live in `.mcp.json` at the repo root, so local, OpenCode and cloud sessions share them. Keep the list short: every server adds tool schemas to the context. No secrets in the file; if one is ever needed, use `${VAR}` expansion. Both packages are version-pinned; bump the pin deliberately in a PR.

| Server | Package | Use it for |
| --- | --- | --- |
| `playwright` | `@playwright/mcp` | Drive the web app (`task dev:web`, `:5173`), take screenshots, and later run a two-browser-context check of a full match. |
| `context7` | `@upstash/context7-mcp` | Up-to-date library docs (React, Vite, ASP.NET Core, EF Core, xUnit). Use it instead of guessing API shapes. Add `use context7` to a prompt or ask for a library by name. |

- **Cloud sessions**: the environment's network policy must allow `npx` to fetch these packages (package managers allowed) and Context7 to reach its API host. Cloud sessions already ship Chromium; if Playwright MCP can't find a browser, point it at the installed one by adding `"--executable-path", "<path to chromium>"` to its `args` in a local, uncommitted override (find the path with `which chromium chromium-browser`), and consider `"--headless"` and `"--no-sandbox"`.
- **Not now**: Figma (no design files), GitHub MCP (`gh` covers it; REST only in cloud), Postgres and Redis MCPs (add when those databases exist: Redis in Stage 2, Postgres in Stage 3).

## Cloud sessions (Claude Code on the web)

- Point the cloud environment at the setup script: at [claude.ai/code](https://claude.ai/code), edit the environment → **Setup script** → paste:

  ```bash
  #!/bin/bash
  curl -fsSL https://raw.githubusercontent.com/armandasalmd/stack-attack/main/scripts/setup-cloud.sh | bash || true
  ```

  (or **Choose file** and pick `scripts/setup-cloud.sh`). Keep the environment's network level at **Limited** with **Allow package managers** on.
- The script is idempotent and always exits 0, so a flaky install never blocks the session; it prints a summary of what's missing.
- The .NET 11 SDK isn't in the Ubuntu or Microsoft apt feeds yet and `builds.dotnet.microsoft.com` is blocked, so the script falls back to copying the SDK out of the `mcr.microsoft.com/dotnet/sdk:11.0` image (it starts the Docker daemon if needed and leaves it running for `task up`). Stories that add toolchains (.NET SDK, Node + pnpm, Tapper) extend it.
- In cloud sessions the GitHub proxy rejects GraphQL, so `gh issue` / `gh pr` fail. Use the `gh api` REST calls listed in `docs/agents/issue-tracker.md`.
