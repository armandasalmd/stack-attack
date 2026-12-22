using System.Buffers;
using System.Net.WebSockets;
using System.Text.Json;
using System.Threading.Channels;
using StackAttack.Game.Messages;

namespace StackAttack.Game.Api.Sockets;

/// <summary>An <see cref="IConnection"/> over one <see cref="WebSocket"/>: a receive loop and a writer task.</summary>
/// <remarks>
/// <para>
/// A WebSocket allows one receive and one send at a time, but messages for a player can come from any thread
/// (a match actor, the registry, the receive loop). So sending is split in two:
/// </para>
/// <list type="bullet">
/// <item><see cref="Send"/> only drops the message into a <see cref="Channel{T}"/>, a thread-safe queue.</item>
/// <item>A single writer task (<see cref="WriteLoopAsync"/>) takes messages out one by one and sends them.
/// It is the only code that ever writes to the socket, so sends never overlap.</item>
/// </list>
/// <para>
/// Closing works through the same queue: <see cref="Close"/> records the code and completes the channel
/// ("no more messages"). The writer sends what is still queued, then the close frame. The receive loop keeps
/// reading, discarding data, until the client's close frame arrives, which ends the close handshake.
/// </para>
/// </remarks>
public sealed class WebSocketConnection : IConnection, IAsyncDisposable
{
    private readonly WebSocket _socket;
    private readonly ILogger _logger;

    // Bounded: if the client stops reading, the queue fills up and Send drops the connection instead of using
    // more and more memory. SingleReader lets the channel skip some locking, since only the writer reads.
    private readonly Channel<GameMessage> _outbound = Channel.CreateBounded<GameMessage>(
        new BoundedChannelOptions(GameProtocol.OutboundCapacity) { SingleReader = true });

    // Cancelled to give up on the socket: when the client doesn't answer our close frame in time, or is dropped.
    // A cancelled receive or send aborts the WebSocket.
    // Never disposed: Close and Send run on other threads and may still use it after DisposeAsync has finished,
    // and a disposed source throws. All that disposing would free is the timer, which DisposeAsync stops instead.
    private readonly CancellationTokenSource _abort = new();

    private readonly Task _writer;
    private PlayerIdentity? _player;

    // The close code, 0 until it is known. Written with Interlocked so the first writer wins even when several
    // threads close at once (e.g. the identify timeout and a protocol error).
    private int _closeCode;

    // Set once ReceiveAsync has returned null; only the receive loop's thread reads and writes it.
    private bool _receiveEnded;

    public WebSocketConnection(WebSocket socket, ILogger logger)
    {
        _socket = socket;
        _logger = logger;
        // Starts the writer in the background. It runs until the channel completes, and DisposeAsync awaits it,
        // so it is never left running (and its exceptions are never lost).
        _writer = WriteLoopAsync();
    }

    public string Id { get; } = Guid.NewGuid().ToString("N");

    public PlayerIdentity Player => _player ?? throw new InvalidOperationException("The connection has not identified yet.");

    /// <summary>
    /// How the connection ended: our code, or the code the client sent (any number, not only
    /// <see cref="GameCloseCode"/> members), or <c>null</c> if it dropped without a close frame.
    /// </summary>
    public GameCloseCode? CloseCode => _closeCode == 0 ? null : (GameCloseCode)_closeCode;

    /// <summary>Whether the connection is closing or gone: <see cref="Close"/> was called, the client closed, or it dropped.</summary>
    public bool IsClosing => Volatile.Read(ref _closeCode) != 0 || _abort.IsCancellationRequested;

    /// <summary>Fixes the player once the identify step accepted the client.</summary>
    public void SetPlayer(PlayerIdentity player)
    {
        if (_player is not null)
        {
            throw new InvalidOperationException("The connection is already identified.");
        }

        _player = player;
    }

    public bool Send(GameMessage message)
    {
        if (_outbound.Writer.TryWrite(message))
        {
            return true;
        }

        // TryWrite fails when the channel is completed (we are closing) or full. Full means the client has not
        // read the last OutboundCapacity messages: drop it rather than wait. There is no close frame, because the
        // writer would have to get through the full queue first.
        if (!IsClosing)
        {
            _logger.LogWarning("Dropping connection {ConnectionId}: the client is not reading its messages.", Id);
            Abort();
        }

        return false;
    }

    public void Close(GameCloseCode code)
    {
        if (_abort.IsCancellationRequested)
        {
            return; // dropped already: nothing left to close
        }

        if (Interlocked.CompareExchange(ref _closeCode, (int)code, 0) != 0)
        {
            return; // already closing; the first code wins
        }

        _logger.LogDebug("Closing connection {ConnectionId} with {CloseCode}.", Id, code);
        // Completing the channel tells the writer to send what is queued, then the close frame.
        _outbound.Writer.TryComplete();
        // Don't wait forever for the client to answer the close frame.
        _abort.CancelAfter(GameProtocol.CloseHandshakeTimeout);
    }

    /// <summary>Reads the next message from the client.</summary>
    /// <returns>
    /// The message, or <c>null</c> once the connection has finished closing. After <see cref="Close"/>, no more
    /// messages are returned: the client's frames are discarded until its close frame arrives.
    /// </returns>
    public async Task<GameMessage?> ReceiveAsync(CancellationToken cancellationToken)
    {
        if (_receiveEnded)
        {
            return null;
        }

        var message = await ReceiveNextAsync(cancellationToken);
        _receiveEnded = message is null;
        return message;
    }

    // Reads messages until one is valid to hand out, or the connection has finished closing (null).
    private async Task<GameMessage?> ReceiveNextAsync(CancellationToken cancellationToken)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _abort.Token);
        var buffer = new ArrayBufferWriter<byte>(4096);
        try
        {
            while (true)
            {
                buffer.ResetWrittenCount();
                var kind = await ReceiveWholeMessageAsync(buffer, linked.Token);

                if (kind == MessageKind.Close)
                {
                    // The client closed (or answered our close). Remember its code if we had none, then let the
                    // writer echo the close frame, which finishes the handshake.
                    Interlocked.CompareExchange(ref _closeCode, (int)(_socket.CloseStatus ?? WebSocketCloseStatus.Empty), 0);
                    _outbound.Writer.TryComplete();
                    // Give the writer a deadline too, in case the client stops reading before the echo goes out.
                    _abort.CancelAfter(GameProtocol.CloseHandshakeTimeout);
                    return null;
                }

                if (IsClosing)
                {
                    continue; // closing: discard everything until the client's close frame
                }

                if (kind == MessageKind.TooBig)
                {
                    Close(GameCloseCode.MessageTooBig);
                }
                else if (kind == MessageKind.Binary || Parse(buffer.WrittenSpan) is not { } message)
                {
                    Close(GameCloseCode.PolicyViolation);
                }
                else
                {
                    return message;
                }
            }
        }
        catch (Exception e) when (e is WebSocketException or OperationCanceledException)
        {
            // The client vanished, the close handshake timed out, or the request was aborted.
            Abort();
            return null;
        }
    }

    private enum MessageKind { Text, Binary, TooBig, Close }

    // Reads one whole message, which may arrive in several frames, into buffer. Returns TooBig as soon as the
    // message passes MaxMessageBytes, without waiting for its end: a client streaming one endless message is
    // closed too. The rest of that message is then read and discarded while the connection closes.
    private async Task<MessageKind> ReceiveWholeMessageAsync(ArrayBufferWriter<byte> buffer, CancellationToken cancellationToken)
    {
        ValueWebSocketReceiveResult result;
        do
        {
            result = await _socket.ReceiveAsync(buffer.GetMemory(4096), cancellationToken);
            buffer.Advance(result.Count);
            if (buffer.WrittenCount > GameProtocol.MaxMessageBytes)
            {
                return MessageKind.TooBig;
            }
        }
        while (!result.EndOfMessage);

        return result.MessageType switch
        {
            WebSocketMessageType.Close => MessageKind.Close,
            WebSocketMessageType.Binary => MessageKind.Binary,
            _ => MessageKind.Text,
        };
    }

    private static GameMessage? Parse(ReadOnlySpan<byte> json)
    {
        try
        {
            return JsonSerializer.Deserialize<GameMessage>(json, GameProtocol.Json);
        }
        catch (Exception e) when (e is JsonException or NotSupportedException)
        {
            // Not JSON, an unknown or missing "type", or a missing field.
            return null;
        }
    }

    // The only code that writes to the socket (see the class remarks).
    private async Task WriteLoopAsync()
    {
        // Run the loop on the thread pool, so the constructor returns at once.
        await Task.Yield();
        try
        {
            // ReadAllAsync waits for messages and ends when the channel is completed and empty.
            await foreach (var message in _outbound.Reader.ReadAllAsync(_abort.Token))
            {
                var bytes = JsonSerializer.SerializeToUtf8Bytes(message, GameProtocol.Json);
                await _socket.SendAsync(bytes, WebSocketMessageType.Text, endOfMessage: true, _abort.Token);
            }

            // The channel completed: we are closing, or the client closed first and we echo its close frame.
            if (_socket.State is WebSocketState.Open or WebSocketState.CloseReceived)
            {
                var status = (WebSocketCloseStatus)(CloseCode ?? GameCloseCode.Normal);
                await _socket.CloseOutputAsync(status, statusDescription: null, _abort.Token);
            }
        }
        catch (Exception e) when (e is WebSocketException or OperationCanceledException)
        {
            // The socket is gone; there is nobody left to send to.
            Abort();
        }
    }

    private void Abort()
    {
        _outbound.Writer.TryComplete();
        _abort.Cancel();
        _socket.Abort();
    }

    /// <summary>Finishes the connection: reads until it has closed, and waits for the writer task to end.</summary>
    /// <remarks>
    /// Call it once, after <see cref="ReceiveAsync"/> returned <c>null</c> or <see cref="Close"/> was called.
    /// Otherwise it closes with 1011 (an exception left the receive loop).
    /// </remarks>
    public async ValueTask DisposeAsync()
    {
        if (!IsClosing)
        {
            Close(GameCloseCode.InternalError);
        }

        while (await ReceiveAsync(CancellationToken.None) is not null)
        {
            // Unreachable: once closing, ReceiveAsync returns no more messages.
        }

        _outbound.Writer.TryComplete();
        await _writer;
        // Everything has ended, so stop the close timer. A Close still running on another thread may start it once
        // more; that is harmless, because nothing listens to _abort any longer.
        _abort.CancelAfter(Timeout.InfiniteTimeSpan);
    }
}
