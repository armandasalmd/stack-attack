# backend/accounts: .NET conventions

Root rules live in `../../AGENTS.md`. This file adds .NET-specific conventions.

- Owns profiles and (later) friends/invites, keyed by the **Firebase uid**. Stores no passwords and runs no identity service. Other services hold only the uid.
- Stack: current .NET (STS) (net11.0), ASP.NET Core **minimal APIs**, built-in `Microsoft.AspNetCore.OpenApi` (no Swashbuckle), Scalar docs at `/scalar` in Development. No EF Core, Postgres or auth yet (Stage 3).
- Layout (ADR 0006): `Accounts.Api` (the app; references `StackAttack.Core` and `Accounts.Client`), `Accounts.Client` (REST DTO records, `IAccountsClient` and `AddAccountsClient(baseAddress)` for other services), `Accounts.Tests.Integration` (xUnit + `WebApplicationFactory<Program>`, also exercises `Accounts.Client` against the in-memory server). Namespaces are `StackAttack.Accounts.*`.
- `Accounts.Client` references only `Microsoft.Extensions.Http`, never `StackAttack.Core` or `Accounts.Api`, so callers don't pull in server code.
- Commands, from this folder (they use `Accounts.slnx`): `dotnet build`, `dotnet test`, `dotnet format --verify-no-changes` (lint).
- Shared settings (target framework, nullable, warnings as errors) come from `backend/Directory.Build.props`; don't repeat them in a csproj.
- The Dockerfile builds with `backend/` as context: from the repo root, `docker build -f backend/accounts/Dockerfile backend`.
- Group endpoints per feature with `MapGroup`/extension methods once `Program.cs` grows; keep handlers thin.
- DTOs are plain C# records with DataAnnotations, validated by minimal APIs (`AddValidation()`), living in `Accounts.Client`. `Microsoft.AspNetCore.OpenApi` writes `contracts/openapi/accounts.json` at build; commit it (story #3).
- Pin NuGet package versions exactly (no floating `*`).
