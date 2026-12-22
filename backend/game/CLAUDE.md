# backend/game: .NET conventions

Root rules live in `../../AGENTS.md`; the architecture is in ADR 0005. This file adds game-service conventions.

- **Game rules live only here**, in the pure `Game.Rules` class library. Never duplicate them in the web app or other services, and never share rule code.
- Stack: current .NET (STS) (net11.0), ASP.NET Core **minimal APIs**, a long-running host (not Azure Functions). Shared settings (target framework, nullable, warnings as errors) come from `backend/Directory.Build.props`; don't repeat them in a csproj. Exact NuGet pins.
- Layout (ADR 0006): `Game.Api` (host, sockets, `MatchManager`; references `StackAttack.Core`, `Game.Messages`, `Game.Rules`), `Game.Messages` (WebSocket message records), `Game.Rules` (pure rules, no I/O, no clock, injected seeded random), `Game.Rules.Tests.Unit` (xUnit unit tests for the rules) and `Game.Api.Tests.Integration` (host tests with `WebApplicationFactory` and two-socket match tests). Namespaces are `StackAttack.Game.*`.
- `Game.Rules` and `Game.Messages` have **no project references**, not even `StackAttack.Core`, and only `Game.*` projects reference `Game.Rules`.
- There is no `Game.Client`: nothing calls game over HTTP. Add one only when another service does.
- Config comes from `GAME_*` environment variables: `GameOptions` derives from Core's `ServiceOptions` and is loaded with `AddServiceOptions<GameOptions>()`, which validates its DataAnnotations at startup. See `/.env.example`.
- Concurrency: each room, with its match, is an actor, so its state needs no locks (ADR 0005 §2 and §9). Connections are thin: parse a message, post an intent. Explain non-obvious channel/task code in comments, the owner is rusty on .NET.
- Pass `CancellationToken`s through; no `async void`, no `.Result`/`.Wait()`.
- Realtime messages are C# records in `Game.Messages` (records and enums only, `System.Text.Json` attributes, no logic). Each derives from `GameMessage` and is registered with `[JsonDerivedType(typeof(X), "x")]`, the discriminator being the record name in camelCase (enforced by `GameMessageTests`), and carries Tapper's `[TranspilationSource]`. `task gen` writes TS types into `apps/web/src/gen/game-messages/`; never hand-write TS duplicates. Tapper emits no `type` union, so a new message also needs one line in `apps/web/src/socket/protocol.ts` (ADR 0005, section 7).
- Sockets (`Game.Api/Sockets/`). Read `docs/game-socket-protocol.md` before changing the handshake, close codes or connection lifecycle.
  - Take the player from `connection.Player`; never trust an id in a payload.
  - A new thing a player can ask for derives from `Intent` and is handled in `IntentHandler`. Any other client message gets a `case` in `GameMessageDispatcher`; without one it closes the connection with 1008.
  - A new `GameCloseCode` must be copied to `CLOSE_CODES` in `apps/web/src/socket/protocol.ts`.
- Rooms and matches (`Game.Api/Matches/`; decisions in ADR 0005 §9):
  - Go through `IMatchManager`. Expected refusals are typed results, not exceptions.
  - Change room state only on the actor: a public method in `Room` that calls `AskAsync`, plus a private one that changes `_state`. Never await a room's own public method from inside it: that deadlocks.
  - Take an intent's seat from `Snapshot.SeatOf(connection.Player)`, never from the client.
  - `Game.Messages` and `Game.Rules` share type names; `MessageMapper` is the only translator. Its enums map by member name, so a new `RejectionReason` or refusal needs the same name in `Game.Messages`.
  - Only the room's actor sends `RoomState`, `MatchView` and `MatchFinished`, so they leave in order.
  - Never send a hidden card or another player's Guest ID to a client.
  - Time comes from `TimeProvider`; tests use `FakeTimeProvider`.
- HTTP: OpenAPI at `/openapi/v1.json`, Scalar at `/scalar`, written to `contracts/openapi/game.json` by `task gen` (no endpoints yet; `/healthz` and `/ws` are excluded).
- Tests: xUnit; `[Theory]` for table-style cases; `WebApplicationFactory` for host tests. Rules code gets thorough unit tests (Stage 1).
- Commands, from this folder (they use `Game.slnx`): `dotnet build`, `dotnet test`, `dotnet format --verify-no-changes` (lint).
- Dockerfile builds a multi-stage image onto the ASP.NET runtime, non-root. Its build context is `backend/` (it needs `backend/core` and `backend/Directory.Build.props`): from the repo root, `docker build -f backend/game/Dockerfile backend`.
