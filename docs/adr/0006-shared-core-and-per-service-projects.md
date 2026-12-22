# 6. Put .NET under backend/; share a plumbing-only Core; give each service Api, Client (when called) and Api.Tests.Integration projects

- **Status**: Accepted
- **Date**: 2026-12-13

## Context

The backend is now two .NET services, game and accounts (ADR 0005), with progression to follow. Each had its own `Directory.Build.props`, repeated the same csproj settings, and wrote its own `/healthz` endpoint; game also had its own CORS middleware and settings loading. More shared plumbing is coming: Firebase JWT verification in both game and accounts (Stage 3) and telemetry defaults (Stage 5).

The owner's earlier project, `helix-api`, used a shared `Core` library plus one folder per service with `<Name>.API`, `<Name>.Client` and `<Name>.Tests.Integration`. That layout works, but in helix the shared library also carried wire models (`SuccessResponse`, `CookieUser`) that leaked into Client DTOs. Here, hard rules 1 and 2 (rules live only in game; contracts are records-only projects) must hold.

## Decision

- **All .NET code lives under `backend/`**, as clients live under `apps/`, so the repo root holds only what spans both (contracts, infra, docs, scripts, the Taskfile, `.github/`). Inside it: `core/`, one folder per service (`game/`, `accounts/`, later `progression/`), `StackAttack.slnx` and `Directory.Build.props`. There is no `services/` level: under `backend/` it would only lengthen paths.
- **One shared library, `backend/core/StackAttack.Core`, for plumbing only.** It contains options loading and validation (`ServiceOptions`, `AddServiceOptions<T>()`), health checks (`AddServiceHealthChecks()` / `MapServiceHealthChecks()`, see the update below) and `UseAllowedOrigin`. Later it gets Firebase JWT verification and an authenticated-user abstraction (Stage 3) and telemetry defaults (Stage 5). It never contains domain models, game rules, request/response DTOs, WebSocket messages or entities.
- **Each service folder has the same shape**: `<Name>.Api` (the host, references Core), `<Name>.Api.Tests.Integration` (`WebApplicationFactory` tests), and service-specific projects (game: `Game.Messages`, `Game.Rules`, `Game.Rules.Tests.Unit`).
- **Test projects say what they test and how**: `<project under test>.Tests.<Unit|Integration>`. `Unit` projects call one library directly, with no host and no I/O. `Integration` projects boot `<Name>.Api` in memory with `WebApplicationFactory`. (Amended 2026-12-22: these were `Game.Rules.Tests`, `Game.Tests.Integration` and `Accounts.Tests.Integration`, whose first segment meant the project in one name and the service in the other.)
- **`<Name>.Client` only where another service calls the service.** Today that is `Accounts.Client` (DTO records, `IAccountsClient`, `AddAccountsClient(baseAddress)`), which `Accounts.Api` also references so server and callers share the DTOs. There is no `Game.Client`: the browser talks to game over WebSocket, and nothing calls it over HTTP. A Client references only `Microsoft.Extensions.Http`, never Core, so callers do not pull in server plumbing.
- **References stay one-way.** `Game.Rules` and `Game.Messages` reference nothing; only `Game.*` references `Game.Rules`.
- **One `backend/Directory.Build.props`** sets `net11.0`, nullable, implicit usings, warnings as errors and the `StackAttack.<Project>` root namespace. Folder, csproj and assembly names keep the plain project name (`Accounts.Api.dll`).
- **Solutions**: `backend/StackAttack.slnx` lists every project (used by `task build/test/lint` and CI); each service keeps its own `<Name>.slnx`, which includes Core.
- **Docker builds use `backend/` as context** (projects reference `../../core` and the shared props), with `backend/.dockerignore` keeping `bin/` and `obj/` out.
- **One backend CI workflow** builds, tests and format-checks `backend/StackAttack.slnx` whenever `backend/**` changes, so a Core change is checked against every service.
- **Service settings come from `<PREFIX>_*` environment variables.** A settings class derives from `ServiceOptions`, names its prefix, maps properties with `[ConfigurationKeyName]` and declares rules with DataAnnotations. An empty variable counts as unset, and a broken rule stops the service at startup, naming the variable.

## Alternatives considered

- **No shared library, copy the plumbing per service**: fine for a `/healthz` one-liner, but JWT verification must not be copied into two services.
- **A shared "Models" or "Common" project** (as in helix): rejected; it is exactly the cross-service coupling that the contracts rules prevent.
- **A `<Name>.Client` for every service from day one**: helix's four empty Clients showed that this produces stubs. Add one when there is a caller.
- **.NET Aspire for local orchestration**: docker compose already runs what we deploy. Aspire can be its own issue if wanted.
- **Central package management (`Directory.Packages.props`)**: possible later; exact pins in each csproj are enough for now.
- **.NET solution and props at the repo root, services under `services/`**: mixes backend files into the root while the frontend is scoped under `apps/`.
- **`frontend/` + `backend/`**: symmetric, but renaming `apps/` changes web paths for no gain, and `apps/` will also hold the Android wrapper.
- **`api/` instead of `backend/`**: `Api` already names each service's host project (`Game.Api`), and game is mostly a WebSocket server.
- **Per-service CI workflows**: they would each need to trigger on `backend/core/**` anyway, and the whole backend builds in well under a minute.

## Consequences

- Shared settings live in one place, and csproj files only list references and packages.
- A Core change rebuilds and retests every service. That is intended, but it makes Core changes deliberately heavier: add to Core only what two services need or what is truly cross-cutting.
- Docker builds send only `backend/` as context, and building an image by hand becomes `docker build -f backend/<name>/Dockerfile backend` (from the repo root).
- Namespaces changed from `Game.Api`/`Accounts.Api` to `StackAttack.*`.

## Update (story #3): health checks replace `MapHealthz`

`MapHealthz` returned a JSON body (`{"status":"ok","service":"..."}`), which looked like a contract but is not one. Core now wraps ASP.NET Core's built-in health checks instead: `AddServiceHealthChecks()` calls `AddHealthChecks()` and `MapServiceHealthChecks()` maps `/healthz`, which answers plain text `Healthy` (200) or `Unhealthy` (503) and is excluded from the OpenAPI documents. Compose health checks still look for `200 OK`, and the web app only checks for a success status. Later stages add readiness checks (`.AddRedis()`, `.AddNpgSql()`) to the same endpoint.
