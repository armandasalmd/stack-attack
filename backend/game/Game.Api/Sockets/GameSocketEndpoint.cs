using Microsoft.Extensions.Options;
using StackAttack.Game.Messages;

namespace StackAttack.Game.Api.Sockets;

/// <summary>The <c>/ws</c> endpoint: accepts a WebSocket, runs the identify step, then dispatches messages.</summary>
public sealed class GameSocketEndpoint(
    IPlayerIdentifier identifier,
    ConnectionRegistry registry,
    GameMessageDispatcher dispatcher,
    IEnumerable<IConnectedHandler> connectedHandlers,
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
        // server (also ignoring case); this repeats it because the in-memory test server bypasses that middleware.
        var origin = context.Request.Headers.Origin.ToString();
        if (_options.AllowedOrigin != "*" && origin.Length > 0
            && !string.Equals(origin, _options.AllowedOrigin, StringComparison.OrdinalIgnoreCase))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }

        var socket = await context.WebSockets.AcceptWebSocketAsync();
        var connection = new WebSocketConnection(socket, logger);
        var wentOffline = false;
        try
        {
            // On host shutdown, close with 1001 so clients know to reconnect later. Disposing the registration
            // when the connection ends stops it firing for a connection that is already gone.
            await using var stopping = lifetime.ApplicationStopping.Register(() => connection.Close(GameCloseCode.GoingAway));
            if (await IdentifyAsync(connection, context.RequestAborted))
            {
                wentOffline = await RunAsync(connection, context.RequestAborted);
            }
        }
        finally
        {
            // Waits until the connection has fully closed and its writer task has stopped.
            await connection.DisposeAsync();
        }

        if (wentOffline)
        {
            await NotifyDisconnectedAsync(connection);
        }
    }

    // The first message must be a valid Identify, within the identify timeout. Returns false after starting to
    // close the connection with the matching code.
    private async Task<bool> IdentifyAsync(WebSocketConnection connection, CancellationToken cancellationToken)
    {
        // A timer that closes with 1008, instead of cancelling the receive: cancelling a WebSocket receive aborts
        // the socket, and then the client would never see the close code.
        using var timeout = new CancellationTokenSource(_options.IdentifyTimeout);
        PlayerIdentity? player;
        await using (timeout.Token.Register(() => connection.Close(GameCloseCode.PolicyViolation)))
        {
            player = await ReadPlayerAsync(connection, timeout.Token, cancellationToken);
        }

        // The timer can't fire any more (disposing the registration waits for a callback already running).
        // If it fired before, the connection is closing and must not be registered or welcomed.
        if (player is null || connection.IsClosing)
        {
            return false;
        }

        connection.SetPlayer(player);
        connection.Send(new ServerHello(GameProtocol.Version, connection.Id));
        return true;
    }

    // Reads the first message and asks the IPlayerIdentifier who it is. Returns null after starting to close.
    private async Task<PlayerIdentity?> ReadPlayerAsync(
        WebSocketConnection connection, CancellationToken identifyTimeout, CancellationToken cancellationToken)
    {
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

        // The identifier may be slow (Stage 3 verifies a token), so it stops when the identify time is up.
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, identifyTimeout);
        try
        {
            var player = await identifier.IdentifyAsync(identify, deadline.Token);
            if (player is null)
            {
                connection.Close(GameCloseCode.PolicyViolation);
            }

            return player;
        }
        catch (OperationCanceledException) when (identifyTimeout.IsCancellationRequested)
        {
            return null; // the timer has already closed the connection with 1008
        }
    }

    // After identify: registers the connection and hands each message to the dispatcher until it closes.
    // Returns whether the player went offline, i.e. no newer connection replaced this one.
    private async Task<bool> RunAsync(WebSocketConnection connection, CancellationToken cancellationToken)
    {
        registry.Register(connection);
        logger.LogInformation("Player {PlayerId} connected as {ConnectionId}.", connection.Player.PlayerId, connection.Id);
        try
        {
            await NotifyConnectedAsync(connection, cancellationToken);
            while (await connection.ReceiveAsync(cancellationToken) is { } message)
            {
                await dispatcher.DispatchAsync(connection, message, cancellationToken);
            }
        }
        catch (Exception e)
        {
            // The boundary for one connection: whatever a handler throws, the server answers with a close code
            // instead of leaving the client waiting. A cancelled request is not a bug, so it isn't logged.
            if (!(e is OperationCanceledException && cancellationToken.IsCancellationRequested))
            {
                logger.LogError(e, "Handling a message on connection {ConnectionId} failed.", connection.Id);
            }

            connection.Close(GameCloseCode.InternalError); // does nothing if it is already closing
        }

        return registry.Remove(connection);
    }

    private async Task NotifyConnectedAsync(WebSocketConnection connection, CancellationToken cancellationToken)
    {
        foreach (var handler in connectedHandlers)
        {
            try
            {
                await handler.OnConnectedAsync(connection, cancellationToken);
            }
            catch (Exception e)
            {
                // One failing handler must not stop the others.
                logger.LogError(e, "Connected handler {Handler} failed for {ConnectionId}.", handler.GetType().Name, connection.Id);
            }
        }
    }

    private async Task NotifyDisconnectedAsync(WebSocketConnection connection)
    {
        logger.LogInformation(
            "Player {PlayerId} disconnected from {ConnectionId} ({CloseCode}).",
            connection.Player.PlayerId, connection.Id, connection.CloseCode);
        foreach (var handler in disconnectedHandlers)
        {
            try
            {
                await handler.OnDisconnectedAsync(connection, connection.Player, connection.CloseCode, lifetime.ApplicationStopping);
            }
            catch (Exception e)
            {
                // One failing handler must not stop the others from cleaning up.
                logger.LogError(e, "Disconnected handler {Handler} failed for {ConnectionId}.", handler.GetType().Name, connection.Id);
            }
        }
    }
}
