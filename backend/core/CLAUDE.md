# backend/core: shared .NET plumbing

Root rules live in `../../AGENTS.md`; the decision is ADR 0006. `StackAttack.Core` is referenced by every service's `.Api` project.

- **Plumbing only.** Core holds what every service needs to run, not what any service means:
  - `Configuration/`: `ServiceOptions` (base for a service's `<PREFIX>_*` environment settings) and `AddServiceOptions<T>()` / `LoadServiceOptions<T>()` (bind, treat empty as unset, validate DataAnnotations, fail at startup).
  - `Health/`: `AddServiceHealthChecks()` / `MapServiceHealthChecks()`, a thin wrapper over ASP.NET Core's health checks. `/healthz` answers plain text `Healthy` (200) or `Unhealthy` (503) and is excluded from OpenAPI: health is operations, not a contract. Chain readiness checks (`.AddRedis()`, `.AddNpgSql()`) onto the returned builder in the service that needs them.
  - `Http/`: `UseAllowedOrigin(origin)`.
  - Later: Firebase JWT verification and an authenticated-user abstraction (Stage 3, `Auth/`), logging and OpenTelemetry defaults (Stage 5, `Telemetry/`).
- **Never in Core:** domain models, game rules, request/response DTOs, WebSocket messages, EF Core entities. DTOs live in the owning service's `<Name>.Client`, messages in `Game.Messages`, rules in `Game.Rules`. If a type describes the game or crosses a service boundary, it does not belong here; Core must not become a shared "Models" project.
- `Game.Rules`, `Game.Messages` and every `<Name>.Client` must not reference Core.
- Add something here only when at least two services need it, or it is cross-cutting plumbing a service would otherwise copy.
- A change here affects every service: run `dotnet test StackAttack.slnx` from `backend/` (or `task test`).
- References: the ASP.NET Core shared framework only (`FrameworkReference`). Pin any NuGet package exactly.
- Namespaces: `StackAttack.Core.<Folder>`.
