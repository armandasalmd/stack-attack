using Game.Api;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

// Options pattern: bind GAME_* settings once, inject IOptions<GameOptions> wherever needed.
var options = GameOptions.From(builder.Configuration);
builder.Services.AddSingleton<IOptions<GameOptions>>(
    Options.Create(options));
builder.WebHost.UseUrls(options.ListenUrl());

var app = builder.Build();

// Lets the web app (a different origin) call this service from the browser.
app.Use(async (context, next) =>
{
    context.Response.Headers.AccessControlAllowOrigin = options.AllowedOrigin;
    await next();
});

app.MapGet("/healthz", () => Results.Ok(new { status = "ok", service = "game" }));

app.Run();

// Lets the test project reference Program via WebApplicationFactory.
public partial class Program;
