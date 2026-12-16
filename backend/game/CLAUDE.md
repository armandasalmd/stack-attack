# backend/game: .NET conventions

Root rules live in `../../AGENTS.md`; the architecture is in ADR 0005. This file adds game-service conventions.

- **Game rules live only here**, in the pure `Game.Rules` class library. Never duplicate them in the web app or other services, and never share rule code.
- Stack: current .NET (STS) (net11.0), ASP.NET Core **minimal APIs**, a long-running host (not Azure Functions). Shared settings (target framework, nullable, warnings as errors) come from `backend/Directory.Build.props`; don't repeat them in a csproj. Exact NuGet pins.
- Layout (ADR 0006): `Game.Api` (host, sockets, `MatchManager`; references `StackAttack.Core`, `Game.Messages`, `Game.Rules`), `Game.Messages` (WebSocket message records), `Game.Rules` (pure rules, no I/O, no clock, injected seeded random), `Game.Rules.Tests` (xUnit unit tests for the rules) and `Game.Tests.Integration` (host tests with `WebApplicationFactory`, later two-socket match tests). Namespaces are `StackAttack.Game.*`.
- `Game.Rules` and `Game.Messages` have **no project references**, not even `StackAttack.Core`, and only `Game.*` projects reference `Game.Rules`.
- There is no `Game.Client`: nothing calls game over HTTP. Add one only when another service does.
- Config comes from `GAME_*` environment variables: `GameOptions` derives from Core's `ServiceOptions` and is loaded with `AddServiceOptions<GameOptions>()`, which validates its DataAnnotations at startup. See `/.env.example`.
- Concurrency: each match is an actor. A `Channel<T>` inbox of intents is read by a single `Task`, so match state needs no locks. Connections are thin: parse a message, post an intent, write outbound messages from a per-connection `Channel<T>`. A `MatchManager` singleton is the registry and a `BackgroundService` handles timeouts and cleanup. Explain non-obvious channel/task code in comments, the owner is rusty on .NET.
- Pass `CancellationToken`s through; no `async void`, no `.Result`/`.Wait()`.
- Match state sits behind a small store interface (in-memory first, Redis in Stage 2).
- Realtime messages are C# records in `Game.Messages` (records only, `System.Text.Json` attributes, no logic). Each derives from `GameMessage` and is registered with `[JsonDerivedType(typeof(X), "x")]`, the discriminator being the record name in camelCase (enforced by `GameMessageTests`), and carries Tapper's `[TranspilationSource]`. `task gen` writes TS types into `apps/web/src/gen/game-messages/`; never hand-write TS duplicates. Tapper emits no `type` union, so a new message also needs one line in `apps/web/src/game/protocol.ts` (ADR 0005, section 7).
- HTTP: OpenAPI at `/openapi/v1.json`, Scalar at `/scalar`, written to `contracts/openapi/game.json` by `task gen` (no endpoints yet; `/healthz` is excluded).
- Tests: xUnit; `[Theory]` for table-style cases; `WebApplicationFactory` for host tests. Rules code gets thorough unit tests (Stage 1).
- Commands, from this folder (they use `Game.slnx`): `dotnet build`, `dotnet test`, `dotnet format --verify-no-changes` (lint).
- Dockerfile builds a multi-stage image onto the ASP.NET runtime, non-root. Its build context is `backend/` (it needs `backend/core` and `backend/Directory.Build.props`): from the repo root, `docker build -f backend/game/Dockerfile backend`.
