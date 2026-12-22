using Microsoft.OpenApi;
using Scalar.AspNetCore;
using StackAttack.Core.Configuration;
using StackAttack.Core.Health;
using StackAttack.Core.Http;
using StackAttack.Game.Api;
using StackAttack.Game.Api.Matches;
using StackAttack.Game.Api.Sockets;

var builder = WebApplication.CreateBuilder(args);

// Options pattern: load and validate GAME_* settings once (registered as IOptions<GameOptions>
// for injection), and use them right away for the listen address.
var options = builder.Services.AddServiceOptions<GameOptions>(builder.Configuration);
builder.WebHost.UseUrls(options.ListenUrl());

// Documents the game service's HTTP endpoints (none yet besides /healthz, which is excluded).
// Realtime messages are WebSocket records in Game.Messages, not part of this document.
// OpenAPI 3.1, not the 3.2 default: Spectral, oasdiff and openapi-typescript don't read 3.2 yet.
builder.Services.AddOpenApi(o => o.OpenApiVersion = OpenApiSpecVersion.OpenApi3_1);
builder.Services.AddServiceHealthChecks();
builder.Services.AddGameSockets();
builder.Services.AddMatches();

var app = builder.Build();

// Lets the web app (a different origin) call this service from the browser.
app.UseAllowedOrigin(options.AllowedOrigin);

// The OpenAPI document is committed to the repo, so serving it and its docs in every environment
// reveals nothing new.
app.MapOpenApi();                 // /openapi/v1.json
app.MapScalarApiReference();      // API docs at /scalar

app.MapServiceHealthChecks();

// The game WebSocket at /ws (see backend/game/CLAUDE.md, "Socket protocol").
app.MapGameSocket(options);

app.Run();

// Lets the test project reference Program via WebApplicationFactory.
public partial class Program;
