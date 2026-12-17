using Microsoft.Extensions.Options;
using StackAttack.Game.Messages;

namespace StackAttack.Game.Api.Sockets;

/// <summary>The <c>/ws</c> endpoint: accepts a WebSocket, runs the identify step, then dispatches messages.</summary>
public sealed class GameSocketEndpoint(
    IPlayerIdentifier identifier,
    ConnectionRegistry registry,
    GameMessageDispatcher dispatcher,
    IEnumerable<IDisconnectedHandler> disconnectedHandlers,
    IHostApplicationLifetime lifetime,
    IOptions<GameOptions> options,
    ILogger<GameSocketEndpoint> logger)
{
    private readonly GameOptions _options = options.Value;

    public async Task HandleAsync(HttpContext context)
    {
        if (!context.WebSockets.IsWebSocketRequest)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }

        // Stops cross-site WebSocket hijacking: a page on another site could otherwise open a socket here from
        // a player's browser. The WebSocket middleware's AllowedOrigins (Program.cs) checks this on a real
        // server; this repeats it because the in-memory test server bypasses that middleware.
        var origin = context.Request.Headers.Origin.ToString();
        if (_options.AllowedOrigin != "*" && origin.Length > 0 && origin != _options.AllowedOrigin)
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }

        var socket = await context.WebSockets.AcceptWebSocketAsync();
        var connection = new WebSocketConnection(socket, logger);
        PlayerIdentity? player = null;
        try
        {
            // On host shutdown, close with 1001 so clients know to reconnect later. Disposing the registration
            // when the connection ends stops it firing for a connection that is already gone.
            await using var stopping = lifetime.ApplicationStopping.Register(() => connection.Close(GameCloseCode.GoingAway));
            player = await IdentifyAsync(connection, context.RequestAborted);
            if (player is not null)
            {
                await RunAsync(connection, player, context.RequestAborted);
            }
        }
        finally
        {
            // Waits until the connection has fully closed and its writer task has stopped.
            await connection.DisposeAsync();
        }

        if (player is not null)
        {
            logger.LogInformation("Player {PlayerId} disconnected from {ConnectionId} ({CloseCode}).", player.PlayerId, connection.Id, connection.CloseCode);
            foreach (var handler in disconnectedHandlers)
            {
                await handler.OnDisconnectedAsync(connection, player, connection.CloseCode);
            }
        }
    }

    // After identify: registers the connection and hands each message to the dispatcher until it closes.
    private async Task RunAsync(WebSocketConnection connection, PlayerIdentity player, CancellationToken cancellationToken)
    {
        registry.Register(connection);
        logger.LogInformation("Player {PlayerId} connected as {ConnectionId}.", player.PlayerId, connection.Id);
        try
        {
            while (await connection.ReceiveAsync(cancellationToken) is { } message)
            {
                await dispatcher.DispatchAsync(connection, message, cancellationToken);
            }
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            // A handler bug: log it and tell the client, instead of leaving it waiting for a reply.
            logger.LogError(e, "Handling a message on connection {ConnectionId} failed.", connection.Id);
            connection.Close(GameCloseCode.InternalError);
        }
        finally
        {
            registry.Remove(connection);
        }
    }

    // The first message must be a valid Identify, within the identify timeout. Returns the player, or null after
    // starting to close the connection with the matching code.
    private async Task<PlayerIdentity?> IdentifyAsync(WebSocketConnection connection, CancellationToken cancellationToken)
    {
        // A timer instead of cancelling the receive: cancelling a WebSocket receive aborts the socket, and then
        // the client would never see the 1008 close code.
        using var timeout = new CancellationTokenSource(_options.IdentifyTimeout);
        await using var onTimeout = timeout.Token.Register(() => connection.Close(GameCloseCode.PolicyViolation));

        var first = await connection.ReceiveAsync(cancellationToken);
        if (first is not Identify identify)
        {
            connection.Close(GameCloseCode.PolicyViolation);
            return null;
        }

        if (identify.ProtocolVersion != GameProtocol.Version)
        {
            connection.Close(GameCloseCode.UnsupportedProtocol);
            return null;
        }

        var player = await identifier.IdentifyAsync(identify, cancellationToken);
        if (player is null)
        {
            connection.Close(GameCloseCode.PolicyViolation);
            return null;
        }

        connection.SetPlayer(player);
        // False if the timeout fired meanwhile; the connection is closing then.
        return connection.Send(new ServerHello(GameProtocol.Version, connection.Id)) ? player : null;
    }
}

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
