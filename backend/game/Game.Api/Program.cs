using StackAttack.Core.Configuration;
using StackAttack.Core.Http;
using StackAttack.Game.Api;

var builder = WebApplication.CreateBuilder(args);

// Options pattern: load and validate GAME_* settings once (registered as IOptions<GameOptions>
// for injection), and use them right away for the listen address.
var options = builder.Services.AddServiceOptions<GameOptions>(builder.Configuration);
builder.WebHost.UseUrls(options.ListenUrl());

var app = builder.Build();

// Lets the web app (a different origin) call this service from the browser.
app.UseAllowedOrigin(options.AllowedOrigin);

app.MapHealthz("game");

app.Run();

// Lets the test project reference Program via WebApplicationFactory.
public partial class Program;
