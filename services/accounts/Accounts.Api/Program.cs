using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

var app = builder.Build();

// The API contract is written in TypeSpec (contracts/typespec); `task gen` copies the
// emitted OpenAPI into openapi/accounts.yaml. We serve that file as-is instead of
// generating a second spec from code (see ADR 0004), so the docs always match the contract.
var specPath = Path.Combine(AppContext.BaseDirectory, "openapi", "accounts.yaml");
app.MapGet("/openapi/accounts.yaml", () => Results.File(specPath, "application/yaml"))
    .ExcludeFromDescription();
app.MapScalarApiReference(options =>
    options.AddDocument("accounts", "Stack Attack Accounts API", "/openapi/accounts.yaml")); // docs at /scalar

app.MapGet("/healthz", () => Results.Ok(new { status = "ok", service = "accounts" }));

app.Run();

// Lets the test project reference Program via WebApplicationFactory.
public partial class Program;
