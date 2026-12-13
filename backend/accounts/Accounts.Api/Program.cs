using Scalar.AspNetCore;
using StackAttack.Core.Http;

var builder = WebApplication.CreateBuilder(args);

// Built-in OpenAPI document generation (no Swashbuckle). Written to contracts/openapi/ at
// build time in story #3.
builder.Services.AddOpenApi();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference(); // API docs at /scalar
}

app.MapHealthz("accounts");

app.Run();

// Lets the test project reference Program via WebApplicationFactory.
public partial class Program;
