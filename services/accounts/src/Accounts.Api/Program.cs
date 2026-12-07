using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// Built-in OpenAPI document generation (no Swashbuckle). The TypeSpec-generated
// contract replaces this in story #3.
builder.Services.AddOpenApi();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference(); // API docs at /scalar
}

app.MapGet("/healthz", () => Results.Ok(new { status = "ok", service = "accounts" }));

app.Run();

// Lets the test project reference Program via WebApplicationFactory.
public partial class Program;
