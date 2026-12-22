using System.Net.WebSockets;
using Microsoft.Extensions.Logging;
using StackAttack.Game.Api.Sockets;
using StackAttack.Game.Messages;

namespace StackAttack.Game.Api.Tests.Integration;

public class WebSocketConnectionTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Close is called from other threads, e.g. by the registry when the same player connects again, so the
    /// connection can finish by itself while Close is still running. An exception then would hit the caller,
    /// which is the player's new connection.
    /// </summary>
    [Fact]
    public async Task Close_does_not_throw_when_the_connection_finishes_while_it_runs()
    {
        // Close logs right after it has claimed the close code. Pausing there holds it halfway.
        using var logger = new PausingLogger();
        var connection = new WebSocketConnection(new ClosedByClientSocket(), logger);
        var close = Task.Run(() => connection.Close(GameCloseCode.Replaced));
        await logger.Reached.WaitAsync(Timeout);

        // Meanwhile the client's own close frame arrives, and the connection is finished and disposed.
        Assert.Null(await connection.ReceiveAsync(CancellationToken.None).WaitAsync(Timeout));
        await connection.DisposeAsync().AsTask().WaitAsync(Timeout);

        logger.Resume();
        await close.WaitAsync(Timeout); // rethrows whatever Close threw
        Assert.Equal(GameCloseCode.Replaced, connection.CloseCode);
    }

    /// <summary>Blocks the first caller that logs until <see cref="Resume"/>.</summary>
    private sealed class PausingLogger : ILogger, IDisposable
    {
        private readonly TaskCompletionSource _reached = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly ManualResetEventSlim _resume = new();

        public Task Reached => _reached.Task;

        public void Resume() => _resume.Set();

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            _reached.TrySetResult();
            _resume.Wait(Timeout);
        }

        public bool IsEnabled(LogLevel logLevel) => true;

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public void Dispose() => _resume.Dispose();
    }

    /// <summary>A socket whose client has already sent its close frame.</summary>
    private sealed class ClosedByClientSocket : WebSocket
    {
        private WebSocketState _state = WebSocketState.CloseReceived;

        public override WebSocketCloseStatus? CloseStatus => WebSocketCloseStatus.NormalClosure;

        public override string? CloseStatusDescription => null;

        public override WebSocketState State => _state;

        public override string? SubProtocol => null;

        public override Task<WebSocketReceiveResult> ReceiveAsync(ArraySegment<byte> buffer, CancellationToken cancellationToken) =>
            Task.FromResult(new WebSocketReceiveResult(0, WebSocketMessageType.Close, endOfMessage: true, CloseStatus, null));

        public override Task SendAsync(
            ArraySegment<byte> buffer, WebSocketMessageType messageType, bool endOfMessage, CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public override Task CloseOutputAsync(
            WebSocketCloseStatus closeStatus, string? statusDescription, CancellationToken cancellationToken)
        {
            _state = WebSocketState.Closed;
            return Task.CompletedTask;
        }

        public override Task CloseAsync(
            WebSocketCloseStatus closeStatus, string? statusDescription, CancellationToken cancellationToken) =>
            CloseOutputAsync(closeStatus, statusDescription, cancellationToken);

        public override void Abort() => _state = WebSocketState.Aborted;

        public override void Dispose()
        {
        }
    }
}
