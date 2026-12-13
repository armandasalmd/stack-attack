# 6. Share a plumbing-only Core; give each service Api, Client (when called) and Tests.Integration projects

- **Status**: Accepted
- **Date**: 2026-12-13

## Context

The backend is now two .NET services, game and accounts (ADR 0005), with progression to follow. Each had its own `Directory.Build.props`, repeated the same csproj settings, and wrote its own `/healthz` endpoint; game also had its own CORS middleware and settings loading. More shared plumbing is coming: Firebase JWT verification in both game and accounts (Stage 3) and telemetry defaults (Stage 5).

The owner's earlier project, `helix-api`, used a shared `Core` library plus one folder per service with `<Name>.API`, `<Name>.Client` and `<Name>.Tests.Integration`. That layout works, but in helix the shared library also carried wire models (`SuccessResponse`, `CookieUser`) that leaked into Client DTOs. Here, hard rules 1 and 2 (rules live only in game; contracts are records-only projects) must hold.

## Decision

- **One shared library, `core/StackAttack.Core`, for plumbing only.** It contains options loading and validation (`ServiceOptions`, `AddServiceOptions<T>()`), `MapHealthz` and `UseAllowedOrigin`. Later it gets Firebase JWT verification and an authenticated-user abstraction (Stage 3) and telemetry defaults (Stage 5). It never contains domain models, game rules, request/response DTOs, WebSocket messages or entities.
- **Each service folder has the same shape**: `<Name>.Api` (the host, references Core), `<Name>.Tests.Integration` (`WebApplicationFactory` tests), and service-specific projects (game: `Game.Messages`, `Game.Rules`, `Game.Rules.Tests`).
- **`<Name>.Client` only where another service calls the service.** Today that is `Accounts.Client` (DTO records, `IAccountsClient`, `AddAccountsClient(baseAddress)`), which `Accounts.Api` also references so server and callers share the DTOs. There is no `Game.Client`: the browser talks to game over WebSocket, and nothing calls it over HTTP. A Client references only `Microsoft.Extensions.Http`, never Core, so callers do not pull in server plumbing.
- **References stay one-way.** `Game.Rules` and `Game.Messages` reference nothing; only `Game.*` references `Game.Rules`.
- **One root `Directory.Build.props`** sets `net11.0`, nullable, implicit usings, warnings as errors and the `StackAttack.<Project>` root namespace. Folder, csproj and assembly names keep the plain project name (`Accounts.Api.dll`).
- **Solutions**: `AllServices.slnx` at the root lists every project (used by `task build/test/lint` and CI); each service keeps its own `<Name>.slnx`, which includes Core.
- **Docker builds use the repo root as context** (projects reference `../../core` and the root props), with an allow-list `.dockerignore` at the root.
- **One backend CI workflow** builds, tests and format-checks `AllServices.slnx` whenever `core/**`, `services/**` or the root .NET files change, so a Core change is checked against every service.
- **Service settings come from `<PREFIX>_*` environment variables.** A settings class derives from `ServiceOptions`, names its prefix, maps properties with `[ConfigurationKeyName]` and declares rules with DataAnnotations. An empty variable counts as unset, and a broken rule stops the service at startup, naming the variable.

## Alternatives considered

- **No shared library, copy the plumbing per service**: fine for a `/healthz` one-liner, but JWT verification must not be copied into two services.
- **A shared "Models" or "Common" project** (as in helix): rejected; it is exactly the cross-service coupling that the contracts rules prevent.
- **A `<Name>.Client` for every service from day one**: helix's four empty Clients showed that this produces stubs. Add one when there is a caller.
- **.NET Aspire for local orchestration**: docker compose already runs what we deploy. Aspire can be its own issue if wanted.
- **Central package management (`Directory.Packages.props`)**: possible later; exact pins in each csproj are enough for now.
- **Per-service CI workflows**: they would each need to trigger on `core/**` anyway, and the whole backend builds in well under a minute.

## Consequences

- Shared settings live in one place, and csproj files only list references and packages.
- A Core change rebuilds and retests every service. That is intended, but it makes Core changes deliberately heavier: add to Core only what two services need or what is truly cross-cutting.
- Docker builds send the repo root as context (trimmed by `.dockerignore`), and building an image by hand becomes `docker build -f services/<name>/Dockerfile .`.
- Namespaces changed from `Game.Api`/`Accounts.Api` to `StackAttack.*`.
