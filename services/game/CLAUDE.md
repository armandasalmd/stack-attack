# services/game: .NET conventions

Root rules live in `../../AGENTS.md`; the architecture is in ADR 0005. This file adds game-service conventions.

- **Game rules live only here**, in the pure `Game.Rules` class library. Never duplicate them in the web app or other services, and never share rule code.
- Stack: current .NET (STS) (net11.0), ASP.NET Core **minimal APIs**, a long-running host (not Azure Functions). Mirror `services/accounts` for project settings: warnings as errors, nullable on, exact NuGet pins, `Directory.Build.props`.
- Layout: `Game.Api` (host, sockets, `MatchManager`), `Game.Messages` (WebSocket message records), `Game.Rules` (pure rules, no I/O, no clock, injected seeded random), `Game.Api.Tests` and `Game.Rules.Tests` (xUnit).
- Config comes from environment variables (`GAME_*`) through the options pattern; see `/.env.example`.
- Concurrency: each match is an actor. A `Channel<T>` inbox of intents is read by a single `Task`, so match state needs no locks. Connections are thin: parse a message, post an intent, write outbound messages from a per-connection `Channel<T>`. A `MatchManager` singleton is the registry and a `BackgroundService` handles timeouts and cleanup. Explain non-obvious channel/task code in comments, the owner is rusty on .NET.
- Pass `CancellationToken`s through; no `async void`, no `.Result`/`.Wait()`.
- Match state sits behind a small store interface (in-memory first, Redis in Stage 2).
- Realtime messages are C# records in `Game.Messages` (records only, `System.Text.Json` attributes, no logic). TS types are generated from them into `apps/web/src/gen/game-messages/`; never hand-write TS duplicates.
- Tests: xUnit; `[Theory]` for table-style cases; `WebApplicationFactory` for host tests. Rules code gets thorough unit tests (Stage 1).
- Commands, from this folder: `dotnet build`, `dotnet test`, `dotnet format --verify-no-changes` (lint).
- Dockerfile builds a multi-stage image onto the ASP.NET runtime, non-root.
