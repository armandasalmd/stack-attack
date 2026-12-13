# services/accounts: .NET conventions

Root rules live in `../../AGENTS.md`. This file adds .NET-specific conventions.

- Owns profiles and (later) friends/invites, keyed by the **Firebase uid**. Stores no passwords and runs no identity service. Other services hold only the uid.
- Stack: current .NET (STS) (net11.0), ASP.NET Core **minimal APIs**, built-in `Microsoft.AspNetCore.OpenApi` (no Swashbuckle), Scalar docs at `/scalar` in Development. No EF Core, Postgres or auth yet (Stage 3).
- Layout: `Accounts.Api` (the app), `Accounts.Api.Tests` (xUnit + `WebApplicationFactory<Program>`).
- Commands, from this folder: `dotnet build`, `dotnet test`, `dotnet format --verify-no-changes` (lint).
- `Directory.Build.props` turns off SourceLink: the repo uses the SHA-256 git object format, which the SDK's git reader cannot parse. Do not remove it.
- Warnings are errors. Nullable is on.
- Group endpoints per feature with `MapGroup`/extension methods once `Program.cs` grows; keep handlers thin.
- DTOs are plain C# records with DataAnnotations, validated by minimal APIs (`AddValidation()`), living in `Accounts.Client` once it exists (issue #14). `Microsoft.AspNetCore.OpenApi` writes `contracts/openapi/accounts.json` at build; commit it (story #3).
- Pin NuGet package versions exactly (no floating `*`).
