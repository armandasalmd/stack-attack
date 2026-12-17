namespace StackAttack.Game.Api.Sockets;

public static class GameSocketExtensions
{
    /// <summary>Registers the game socket services.</summary>
    public static IServiceCollection AddGameSockets(this IServiceCollection services)
    {
        services.AddSingleton<IPlayerIdentifier, GuestPlayerIdentifier>();
        services.AddSingleton<ConnectionRegistry>();
        services.AddSingleton<GameMessageDispatcher>();
        services.AddSingleton<GameSocketEndpoint>();
        return services;
    }

    /// <summary>Accepts WebSockets and maps the game socket at <c>/ws</c>, outside the OpenAPI document.</summary>
    public static WebApplication MapGameSocket(this WebApplication app, GameOptions options)
    {
        var webSockets = new WebSocketOptions
        {
            // The server pings each client at the protocol level (browsers answer automatically) and drops a
            // connection that doesn't answer within the timeout. The app-level Ping is only for round-trip time.
            KeepAliveInterval = TimeSpan.FromSeconds(20),
            KeepAliveTimeout = TimeSpan.FromSeconds(20),
        };
        if (options.AllowedOrigin != "*")
        {
            // CORS doesn't cover WebSockets. A browser upgrade from any other Origin gets 403.
            webSockets.AllowedOrigins.Add(options.AllowedOrigin);
        }

        app.UseWebSockets(webSockets);
        app.Map("/ws", (HttpContext context, GameSocketEndpoint endpoint) => endpoint.HandleAsync(context))
            .ExcludeFromDescription();
        return app;
    }
}
