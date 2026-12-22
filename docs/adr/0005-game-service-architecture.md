# 5. Game service architecture: ASP.NET Core host, actor per match

- **Status**: Accepted
- **Date**: 2026-12-13

## Context

`backend/game` holds authoritative match state and all game rules, with long-lived connections. All backend services are C#: one language, one SDK and toolchain, and deep .NET practice for interviews. We need to choose how the service is hosted, how matches are modelled, and how realtime messages and shared types work.

## Decision

### 1. The game service is ASP.NET Core: one long-running minimal API host

- **Not Azure Functions.** A match needs authoritative in-memory state and long-lived connections. Functions are short-lived, stateless and scale to zero between calls, which is the opposite. (Durable Entities could hold state but add cost and ceremony for no gain.) This also matches ADR 0003: plain containers that `docker compose` runs.
- **Not Orleans for now.** Virtual actors would fit matches well, but it is one more framework to learn and it solves scale-out problems we do not have. Noted as a stretch alternative after Stage 2.
- Minimal APIs for HTTP (`/healthz`, docs), the host's WebSocket support for realtime.

### 2. Each match is an actor

- A `Match` owns its state and a `Channel<T>` inbox of intents. A single `Task` reads the inbox in a loop and applies one intent at a time, so there are **no locks** around match state.
- A `MatchManager` singleton is the registry (room code to match). It creates, finds and removes matches, behind an interface so tests can fake it.
- A `BackgroundService` handles turn timeouts, abandoned matches and cleanup (Stage 2 reconnect/resume builds on it). Held seats use their own timers instead (section 9).
- Connections are thin: a socket loop parses messages and posts intents to the match inbox; outbound messages are written from a per-connection `Channel<T>`. No rules in the socket layer.

### 3. The rules engine is a pure class library

- `Game.Rules` has no I/O, no clock, and no randomness it does not receive (inject a seeded random). It takes state plus an intent and returns new state plus events, or an error. Thorough xUnit tests target it.
- Game rules live only in the game service (hard rule 1 stays). Rule code is **not** shared with accounts or progression, and never with the frontend.

### 4. State storage

- In-memory first (Stage 1), behind a small store interface so Redis (Stage 2) is just another implementation. Postgres stays owned by accounts and progression (Stage 3+).

### 5. Contracts are code-first C# records

There is no separate contract language and no C# code generation. The C# types are the source of truth and the generators run from them.

- **REST** (accounts, and any game HTTP endpoints): DTOs are plain records with DataAnnotations, validated by minimal APIs (`AddValidation()` in .NET 10). `Microsoft.AspNetCore.OpenApi` emits `openapi.json` at build time into `contracts/openapi/`; the file is committed, served by Scalar, linted with Spectral and diffed with oasdiff in CI. The web app generates TS from it with **openapi-typescript** (chosen in story #3: types only, no runtime client, which fits a frontend that only renders state and sends intents; Orval generates whole fetch/query clients we don't need yet). The documents are pinned to OpenAPI 3.1 because .NET 11 defaults to 3.2, which Spectral, oasdiff and openapi-typescript don't read yet. openapi-typescript needs TypeScript's JS compiler API, which TypeScript 7 no longer ships, so `apps/web/.pnpmfile.cjs` gives it its own TypeScript 5. The OpenAPI document is language-neutral, so a non-.NET consumer could still be generated from it later.
- **Service to service**: the called service owns a `<Name>.Client` project with its DTO records and a thin typed `HttpClient` wrapper (hand-written, or Refit). Callers reference the project.
- **WebSocket**: see sections 6 and 7.
- No Protobuf, gRPC or Buf.

### 6. Realtime transport: raw WebSockets with `System.Text.Json`

Decided. SignalR would give groups, reconnect and fallbacks for free, but it replaces the plain message envelope (one `type` discriminator, a first-message identify step) with hub methods, and the TS client would be tied to `@microsoft/signalr`. Raw WebSockets keep the wire format exactly what the records say and teach the protocol. Sockets sit behind a small `IConnection` abstraction so match actors do not care which transport is used.

### 7. WebSocket message models and TS generation

- Messages are C# records in a **`Game.Messages`** class library: records and enums only, `System.Text.Json` attributes only, no logic, no reference to `Game.Rules` or `Game.Api`. It is referenced by `Game.Api` and by the generator step. Accounts and other services do not reference it.
- Each message carries a `type` discriminator string. The envelope and polymorphic handling are done with `System.Text.Json` (`JsonPolymorphic` / `JsonDerivedType`) on the server.
- **Tool: Tapper** (`Tapper.Generator`, a local dotnet tool, records supported, honours `JsonPropertyName`, requires .NET 10 or 11, so it fits our SDK). It reads `Game.Messages` and writes TS into **`apps/web/src/gen/game-messages/`**; generated files are committed and `task gen:check` fails if they are stale. Because it is a monorepo, the generator reads the project directly: no NuGet feed, no intermediate schema.
- **Known gap to verify first** (acceptance step of the WebSocket skeleton issue): Tapper's docs do not mention discriminated unions or literal types. If a clean `type`-discriminated TS union cannot be produced, the fallback is a ~30 line hand-written `protocol.ts` in the web app that maps each `type` value to its generated interface, guarded by a test, or switching to Reinforced.Typings (fluent configuration). TypeGen (jburzynski) was rejected for now because its latest release targets .NET 11 and its docs show class-per-file output.
- **Verified in story #3: Tapper emits no union, so the fallback is in use.** Tapper 1.15.2 turns each record into a TS type (`export type Ping = { sentAt: number } & GameMessage`) but ignores `[JsonPolymorphic]`/`[JsonDerivedType]`: no `type` property, no literal types, no union. `apps/web/src/socket/protocol.ts` therefore maps each discriminator to its generated type by hand (about 40 lines, with a `Record` the compiler checks for completeness). Two tests keep the map honest: `GameMessageTests` (backend) requires every discriminator to be the record name in camelCase and every record to be registered, and `protocol.test.ts` (web) requires every generated message type to have an entry. Tapper needs its `[TranspilationSource]` marker attribute, so `Game.Messages` references the `Tapper` attributes package (no project references). Reinforced.Typings stays the alternative if the hand-written map grows painful.
- **Enums are not generated either (issue #6).** Tapper emits a C# enum as a TS `enum`, which the web app's `erasableSyntaxOnly` setting rejects, and its union styles keep the member names but drop the numbers. So `GameCloseCode` (the WebSocket close codes) stays in `Game.Messages` without `[TranspilationSource]`, `protocol.ts` copies it as a `CLOSE_CODES` object, and `protocol.test.ts` reads `GameCloseCode.cs` as text and fails if the two differ. The web workflow also runs when that file changes. Do the same for any later enum whose numbers matter.
- **String enums are generated (issue #21).** Ranks, phases, rejection reasons and the like travel as camelCase strings, so their numbers don't matter. Tapper runs with `--enum unionCamel`, which turns them into string unions that match the JSON.
- **Match events are a second union (issue #21).** The events in a `MatchView` have their own `type`, mapped by hand in `protocol.ts` and tested like the messages.

### 8. Where models live, in short

| Kind | Home | Consumed by | TS output |
| --- | --- | --- | --- |
| REST DTOs | `<Name>.Client` (e.g. `Accounts.Client`) | the owning API and calling services | from `contracts/openapi/<name>.json` to `apps/web/src/gen/` |
| WebSocket messages | `backend/game/Game.Messages` | `Game.Api` only | `apps/web/src/gen/game-messages/` via Tapper |
| Events (Stage 4) | a records-only project, decided then | publisher and consumers | none |

All three are records-only projects: if a type needs behaviour it belongs in the owning service.

### 9. Rooms, seats and dropped connections (added 2026-12-22, issue #7)

The owner settled these for Stage 1:

| Situation | What happens |
| --- | --- |
| A connection drops before the match | The player keeps their seat for 30 seconds (`GAME_SEAT_HOLD_TIME`), then it is freed as if they had left. Each new drop starts the full time again. |
| A connection drops during a match | The seat is always kept. Abandoned matches and turn timeouts are Stage 2. |
| The room owner leaves before the match | The player in the lowest taken seat becomes the owner. |
| The last player leaves | The room closes and its room code stops working. |
| Everyone is ready (issue #21) | The match starts once every seat is taken and every player is ready. A player whose connection drops before that is no longer ready, so a match can't start without them. |
| Room code | 6 random characters, not case-sensitive, without lookalikes (no `0`/`O`, no `1`/`I`/`L`). If an open room has the code, another is generated. |
| A second room | A player is in at most one room; creating or joining another is refused. Joining the room they are already in succeeds and changes nothing. |

How that maps onto the design above:

- **The room is the actor**, from the moment it is created; its match is part of the same state. Joins, leaves, intents and expired timers all go through one inbox, so a seat can't be given out twice.
- **Each room updates the shared player-to-room index itself**, when it seats a player or frees a seat. Adding to the index is atomic, which is what limits a player to one room.
- **The store holds snapshots, not actors.** A room saves its whole immutable state after every change. The store also reserves room codes, because creating an entry fails if the code exists.
- **After a match has finished**, players can leave and a dropped connection counts as "before the match" again. Otherwise the one-room limit would lock them in. A player who is already offline when the match finishes gets the hold time from that moment.
- **Each held seat has its own timer** (`TimeProvider.CreateTimer`), not the `BackgroundService` of section 2. The timer only puts work in the room's inbox. A service that scans all rooms would have to run often to be on time, and it would need to look inside every room. It still fits the Stage 2 jobs, which are coarse sweeps across all matches.

## Alternatives considered

- **Azure Functions**: wrong fit for stateful realtime.
- **Orleans**: stretch alternative later.
- **Locks or `ConcurrentDictionary` only**: simpler to start, but turn logic races are exactly what the actor model avoids.

## Consequences

- The backend is all C#: one SDK, `dotnet format`, xUnit, one CI shape.
- Realtime and concurrency practice is in .NET (`Channel<T>`, `BackgroundService`, async streams).
- Free-tier hosting is unchanged: still plain containers.
- Follow-up work: the Stage 0 and Stage 1 issues build on this.
