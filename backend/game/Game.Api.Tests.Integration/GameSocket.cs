using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using StackAttack.Game.Api.Sockets;
using StackAttack.Game.Messages;

namespace StackAttack.Game.Api.Tests.Integration;

/// <summary>A test client for <c>/ws</c>: sends and receives game messages, with a timeout on every wait.</summary>
/// <remarks>
/// <see cref="WebApplicationFactory{TEntryPoint}"/> runs the host on an in-memory TestServer with no real port,
/// so a plain <see cref="ClientWebSocket"/> can't reach it; <c>factory.Server.CreateWebSocketClient()</c> can.
/// </remarks>
public sealed class GameSocket : IAsyncDisposable
{
    public const string GuestA = "0b6f2a59-6d3e-4f53-9a4c-2f1a4f7f9c11";
    public const string GuestB = "7d0c1f3e-2b8a-4c55-8e0f-93a1b6d4e2aa";

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private readonly WebSocket _socket;

    private GameSocket(WebSocket socket) => _socket = socket;

    public static async Task<GameSocket> ConnectAsync(WebApplicationFactory<Program> factory, string? origin = null)
    {
        var client = factory.Server.CreateWebSocketClient();
        if (origin is not null)
        {
            client.ConfigureRequest = request => request.Headers.Origin = origin;
        }

        using var timeout = new CancellationTokenSource(Timeout);
        return new GameSocket(await client.ConnectAsync(new Uri("ws://localhost/ws"), timeout.Token));
    }

    /// <summary>Connects and identifies as <paramref name="guestId"/>, returning the server's hello.</summary>
    public static async Task<(GameSocket Socket, ServerHello Hello)> ConnectAndIdentifyAsync(
        WebApplicationFactory<Program> factory, string guestId = GuestA)
    {
        var socket = await ConnectAsync(factory);
        await socket.SendAsync(new Identify(ProtocolVersion: 1, guestId));
        return (socket, Assert.IsType<ServerHello>(await socket.ReceiveAsync()));
    }

    public Task SendAsync(GameMessage message) => SendTextAsync(JsonSerializer.Serialize(message, GameProtocol.Json));

    public async Task SendTextAsync(string text)
    {
        using var timeout = new CancellationTokenSource(Timeout);
        await _socket.SendAsync(Encoding.UTF8.GetBytes(text), WebSocketMessageType.Text, endOfMessage: true, timeout.Token);
    }

    /// <summary>The next game message; fails the test if the server closes the socket instead.</summary>
    public async Task<GameMessage> ReceiveAsync() =>
        JsonSerializer.Deserialize<GameMessage>(await ReceiveTextAsync(), GameProtocol.Json)!;

    /// <summary>The next game message, which must be a <typeparamref name="T"/>.</summary>
    public async Task<T> ReceiveAsync<T>() where T : GameMessage => Assert.IsType<T>(await ReceiveAsync());

    /// <summary>Like <see cref="ReceiveAsync()"/>, but the JSON as it was sent.</summary>
    public async Task<string> ReceiveTextAsync()
    {
        var (type, text) = await ReceiveFrameAsync();
        Assert.True(type == WebSocketMessageType.Text, $"Expected a message, but the server closed with {_socket.CloseStatus}.");
        return text;
    }

    /// <summary>
    /// Fails if the server has sent anything that was not received yet: the answer to a ping must be next in line.
    /// </summary>
    public async Task AssertNothingSentAsync()
    {
        await SendAsync(new Ping(SentAt: 1));
        Assert.Equal(new Ping(1), await ReceiveAsync());
    }

    /// <summary>Waits for the server's close frame, skipping any messages before it, and returns its code.</summary>
    public async Task<int> ReceiveCloseAsync()
    {
        while ((await ReceiveFrameAsync()).Type != WebSocketMessageType.Close)
        {
        }

        // Complete the close handshake, as a browser does.
        using var timeout = new CancellationTokenSource(Timeout);
        await _socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, timeout.Token);
        return (int)_socket.CloseStatus!.Value;
    }

    /// <summary>Closes from the client side, as a browser tab does when it navigates away.</summary>
    public async Task CloseAsync()
    {
        using var timeout = new CancellationTokenSource(Timeout);
        await _socket.CloseAsync(WebSocketCloseStatus.NormalClosure, null, timeout.Token);
    }

    private async Task<(WebSocketMessageType Type, string Text)> ReceiveFrameAsync()
    {
        using var timeout = new CancellationTokenSource(Timeout);
        var buffer = new byte[4096];
        using var text = new MemoryStream();
        WebSocketReceiveResult result;
        do
        {
            result = await _socket.ReceiveAsync(buffer, timeout.Token);
            text.Write(buffer, 0, result.Count);
        }
        while (!result.EndOfMessage);

        return (result.MessageType, Encoding.UTF8.GetString(text.ToArray()));
    }

    public ValueTask DisposeAsync()
    {
        _socket.Dispose();
        return ValueTask.CompletedTask;
    }
}
