# 5. Build the game service in .NET (C# everywhere on the backend)

- **Status**: Accepted for the language and hosting model. **Proposed** for the realtime transport and the shared contracts package (open for the owner, sections 6 and 7).
- **Date**: 2026-12-13
- **Supersedes** the Go parts of ADR 0002 and ADR 0003.

## Context

ADR 0003 made `services/game` a Go service so the repo could practise Go realtime work. The owner has decided to build it in .NET instead: one backend language, one toolchain, and deeper .NET practice for interviews. Today the Go service is only a skeleton (`/healthz`, config, a Dockerfile), so the switch is cheap now and gets more expensive with every Stage 1 issue.

## Decision

### 1. The game service is ASP.NET Core: one long-running minimal API host

- **Not Azure Functions.** A match needs authoritative in-memory state and long-lived connections. Functions are short-lived, stateless and scale to zero between calls, which is the opposite. (Durable Entities could hold state but add cost and ceremony for no gain.) This also matches ADR 0003: plain containers that `docker compose` runs.
- **Not Orleans for now.** Virtual actors would fit matches well, but it is one more framework to learn and it solves scale-out problems we do not have. Noted as a stretch alternative after Stage 2.
- Minimal APIs for HTTP (`/healthz`, docs), the host's WebSocket support for realtime.

### 2. Each match is an actor

- A `Match` owns its state and a `Channel<T>` inbox of intents. A single `Task` reads the inbox in a loop and applies one intent at a time, so there are **no locks** around match state.
- A `MatchManager` singleton is the registry (room code to match). It creates, finds and removes matches, behind an interface so tests can fake it.
- A `BackgroundService` handles timeouts, abandoned matches and cleanup (Stage 2 reconnect/resume builds on it).
- Connections are thin: a socket loop parses messages and posts intents to the match inbox; outbound messages are written from a per-connection `Channel<T>`. No rules in the socket layer.

### 3. The rules engine is a pure class library

- `Game.Rules` has no I/O, no clock, and no randomness it does not receive (inject a seeded random). It takes state plus an intent and returns new state plus events, or an error. Thorough xUnit tests target it.
- Game rules live only in the game service (hard rule 1 stays). Rule code is **not** shared with accounts or progression, and never with the frontend.

### 4. State storage

- In-memory first (Stage 1), behind a small store interface so Redis (Stage 2) is just another implementation. Postgres stays owned by accounts and progression (Stage 3+).

### 5. Contracts stay contract-first

- TypeSpec stays the source: OpenAPI for HTTP, JSON Schema for WebSocket messages and events. The Go codegen (`oapi-codegen`, `go-jsonschema`) goes away and generated C# replaces it (see section 7). TS codegen is unchanged.
- No Protobuf, gRPC or Buf (unchanged).

### 6. Realtime transport (Proposed, open for the owner)

| | Raw WebSockets + `System.Text.Json` | SignalR |
| --- | --- | --- |
| Contract | Exact: one JSON envelope with a `type` discriminator, defined by JSON Schema, identical on both ends. Matches issues #6 and #8 as written. | Hub methods plus payload classes. JSON Schema can describe payloads, but method names fall outside it, so the contract is weaker. |
| TS client | Small typed wrapper over `WebSocket`; we write reconnect and backoff (needed for Stage 2 anyway). | `@microsoft/signalr` gives reconnect, groups and fallbacks for free. |
| Server effort | More plumbing: receive loop, framing, close handling, backpressure. Good learning. | Much less: groups for rooms, connection lifetime handled. |
| Auth (Stage 3) | First-message token, as in AGENTS.md. | Access token on connect, a different flow. |
| Interview value | Shows protocol understanding. | A well-known .NET realtime skill. |

**Recommendation: raw WebSockets with `System.Text.Json`.** The project already chose a JSON Schema message contract with a discriminated envelope, a first-message identify step and a generated typed client; SignalR would replace most of that. The transport sits behind a small `IConnection` abstraction, so match actors do not care and a later move to SignalR only touches the socket layer. **If the owner prefers less plumbing over contract exactness, pick SignalR. This is the open question.**

### 7. Shared contracts package (Proposed, open for the owner)

All services are now C#, so the generated models can be shared or duplicated:

- **A. One generated `StackAttack.Contracts` class library** (models only, produced by `task gen` from `contracts/`, committed, consumed by project reference inside the monorepo, no NuGet feed). Pros: no duplicated generated types, a published event and its consumer use literally the same type, contract breaks show up as compile errors. Cons: every service rebuilds on a contract change (they do anyway in one atomic PR), and it is a tempting place to drop helpers.
- **B. Per-service generated clients and models** (each service generates only what it uses). Pros: strict independence, the most literal reading of "contracts, not code". Cons: duplicated models, more generated code, several copies of each event type.

**Recommendation: A, with strict rules.** The package holds generated types only: no hand-written logic, nothing about rules, regenerated and never edited. Anything hand-written lives in the owning service. HTTP clients between services (Stage 3, Kiota or NSwag) stay per consumer and reuse the shared models. The frontend still gets its own generated TS. If sharing hurts independent deployment later, falling back to B is mechanical because the code is regenerable.

## Alternatives considered

- **Stay with Go**: the original plan, rejected by the owner (one language and toolchain, more .NET depth).
- **Azure Functions**: wrong fit for stateful realtime.
- **Orleans**: stretch alternative later.
- **Locks or `ConcurrentDictionary` only**: simpler to start, but turn logic races are exactly what the actor model avoids.

## Consequences

- The backend is all C#: one SDK, `dotnet format`, xUnit, one CI shape. The Go toolchain, `go.mod`, oapi-codegen and go-jsonschema are removed.
- The "Go practice" half of the repo goal becomes realtime and concurrency in .NET (`Channel<T>`, `BackgroundService`, async streams).
- Free-tier hosting is unchanged: still plain containers.
- The Go-to-WASM stretch idea is dropped; any rule previews would come from the server.
- Follow-up work: the rewrite issue (port the Go skeleton, remove Go code and CI) and the edited Stage 0 and Stage 1 issues.
