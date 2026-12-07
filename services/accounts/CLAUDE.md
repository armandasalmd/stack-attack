# services/accounts: .NET conventions

Root rules live in `../../AGENTS.md`. This file adds .NET-specific conventions.

- Owns profiles and (later) friends/invites, keyed by the **Firebase uid**. Stores no passwords and runs no identity service. Other services hold only the uid.
- Stack: current LTS .NET (net10.0), ASP.NET Core **minimal APIs**, built-in `Microsoft.AspNetCore.OpenApi` (no Swashbuckle), Scalar docs at `/scalar` in Development. No EF Core, Postgres or auth yet (Stage 3).
- Layout: `src/Accounts.Api` (the app), `tests/Accounts.Api.Tests` (xUnit + `WebApplicationFactory<Program>`).
- Commands, from this folder: `dotnet build`, `dotnet test`, `dotnet format --verify-no-changes` (lint).
- `Directory.Build.props` turns off SourceLink: the repo uses the SHA-256 git object format, which the SDK's git reader cannot parse. Do not remove it.
- Warnings are errors. Nullable is on.
- Group endpoints per feature with `MapGroup`/extension methods once `Program.cs` grows; keep handlers thin.
- HTTP contracts will come from `contracts/` (TypeSpec to OpenAPI, story #3); change the contract first, then the code.
- Pin NuGet package versions exactly (no floating `*`).
