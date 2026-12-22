using System.Net;
using System.Threading.Channels;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using StackAttack.Game.Api.Sockets;
using StackAttack.Game.Messages;

namespace StackAttack.Game.Api.Tests.Integration;

// Socket tests that need their own host settings or services, so each builds its own factory.
public class GameSocketLifecycleTests : IAsyncLifetime
{
    private readonly WebApplicationFactory<Program> _base = new();
    private readonly DisconnectRecorder _disconnects = new();

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync() => await _base.DisposeAsync();

    private WebApplicationFactory<Program> Factory(params (string Key, string Value)[] settings) =>
        _base.WithWebHostBuilder(builder =>
        {
            foreach (var (key, value) in settings)
            {
                builder.UseSetting(key, value);
            }

            builder.ConfigureTestServices(services => services.AddSingleton<IDisconnectedHandler>(_disconnects));
        });

    [Fact]
    public async Task No_identify_before_the_timeout_is_closed_with_policy_violation()
    {
        var factory = Factory(("GAME_IDENTIFY_TIMEOUT", "00:00:00.200"));
        await using var socket = await GameSocket.ConnectAsync(factory);

        Assert.Equal((int)GameCloseCode.PolicyViolation, await socket.ReceiveCloseAsync());
    }

    [Fact]
    public async Task Allowed_origin_connects()
    {
        var factory = Factory(("GAME_ALLOWED_ORIGIN", "https://play.example"));
        await using var socket = await GameSocket.ConnectAsync(factory, origin: "https://play.example");

        await socket.SendAsync(new Identify(ProtocolVersion: 1, GameSocket.GuestA));

        Assert.IsType<ServerHello>(await socket.ReceiveAsync());
    }

    [Fact]
    public async Task Other_origin_is_refused_with_403()
    {
        var factory = Factory(("GAME_ALLOWED_ORIGIN", "https://play.example"));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => GameSocket.ConnectAsync(factory, origin: "https://evil.example"));

        Assert.Contains("403", error.Message);
    }

    [Fact]
    public async Task Plain_http_request_gets_400()
    {
        var client = Factory().CreateClient();

        var response = await client.GetAsync("/ws");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Socket_is_not_in_the_OpenAPI_document()
    {
        var client = Factory().CreateClient();

        var document = await client.GetStringAsync("/openapi/v1.json");

        Assert.DoesNotContain("/ws", document);
    }

    [Fact]
    public async Task Same_guest_connecting_again_replaces_the_first_connection()
    {
        var factory = Factory();
        var registry = factory.Services.GetRequiredService<ConnectionRegistry>();
        var (first, _) = await GameSocket.ConnectAndIdentifyAsync(factory, GameSocket.GuestA);
        await using var _ = first;

        var (second, secondHello) = await GameSocket.ConnectAndIdentifyAsync(factory, GameSocket.GuestA);
        await using var __ = second;

        Assert.Equal((int)GameCloseCode.Replaced, await first.ReceiveCloseAsync());

        // The second connection still works and is still the player's registered one.
        await second.SendAsync(new Ping(SentAt: 7));
        Assert.Equal(new Ping(7), await second.ReceiveAsync());
        Assert.Equal(secondHello.ConnectionId, registry.Find(new PlayerIdentity(GameSocket.GuestA))?.Id);

        // The player never went offline, so the disconnected hook first runs when the second connection ends.
        await second.CloseAsync();
        var disconnect = await _disconnects.NextAsync();
        Assert.Equal(secondHello.ConnectionId, disconnect.Connection.Id);
    }

    [Fact]
    public async Task Disconnecting_removes_the_player_and_runs_the_disconnected_hook()
    {
        var factory = Factory();
        var registry = factory.Services.GetRequiredService<ConnectionRegistry>();
        var (socket, hello) = await GameSocket.ConnectAndIdentifyAsync(factory, GameSocket.GuestB);
        await using var _ = socket;
        Assert.Equal(1, registry.Count);

        await socket.CloseAsync();

        // The hook runs only after the connection's reader and writer have both finished.
        var disconnect = await _disconnects.NextAsync();
        Assert.Equal(hello.ConnectionId, disconnect.Connection.Id);
        Assert.Equal(new PlayerIdentity(GameSocket.GuestB), disconnect.Player);
        Assert.Equal(GameCloseCode.Normal, disconnect.CloseCode);
        Assert.Equal(0, registry.Count);
        Assert.False(disconnect.Connection.Send(new Ping(1)));
    }

    [Fact]
    public async Task Host_shutdown_closes_sockets_with_going_away()
    {
        var factory = Factory();
        var (socket, _) = await GameSocket.ConnectAndIdentifyAsync(factory);
        await using var __ = socket;

        factory.Services.GetRequiredService<IHostApplicationLifetime>().StopApplication();

        Assert.Equal((int)GameCloseCode.GoingAway, await socket.ReceiveCloseAsync());
    }

    private sealed class DisconnectRecorder : IDisconnectedHandler
    {
        private readonly Channel<(IConnection Connection, PlayerIdentity Player, GameCloseCode? CloseCode)> _seen =
            Channel.CreateUnbounded<(IConnection, PlayerIdentity, GameCloseCode?)>();

        public ValueTask OnDisconnectedAsync(
            IConnection connection, PlayerIdentity player, GameCloseCode? closeCode, CancellationToken cancellationToken) =>
            _seen.Writer.WriteAsync((connection, player, closeCode), cancellationToken);

        public async Task<(IConnection Connection, PlayerIdentity Player, GameCloseCode? CloseCode)> NextAsync()
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            return await _seen.Reader.ReadAsync(timeout.Token);
        }
    }
}
