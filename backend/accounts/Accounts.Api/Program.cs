using Microsoft.OpenApi;
using Scalar.AspNetCore;
using StackAttack.Accounts.Api;
using StackAttack.Core.Health;

var builder = WebApplication.CreateBuilder(args);

// Built-in OpenAPI document generation (no Swashbuckle). `task gen` also writes it to
// contracts/openapi/accounts.json at build time (see backend/Directory.Build.props).
// OpenAPI 3.1, not the 3.2 default: Spectral, oasdiff and openapi-typescript don't read 3.2 yet.
builder.Services.AddOpenApi(o => o.OpenApiVersion = OpenApiSpecVersion.OpenApi3_1);
// Checks DataAnnotations on endpoint parameters and request records, answering 400 when one fails.
builder.Services.AddValidation();
builder.Services.AddServiceHealthChecks();

var app = builder.Build();

// The OpenAPI document is committed to the repo, so serving it and its docs in every environment
// reveals nothing new.
app.MapOpenApi();                 // /openapi/v1.json
app.MapScalarApiReference();      // API docs at /scalar

app.MapServiceHealthChecks();
app.MapProfileEndpoints();

app.Run();

// Lets the test project reference Program via WebApplicationFactory.
public partial class Program;
