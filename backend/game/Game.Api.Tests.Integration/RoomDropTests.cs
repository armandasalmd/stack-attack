using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;
using StackAttack.Game.Api.Matches;
using StackAttack.Game.Api.Sockets;
using StackAttack.Game.Messages;
using StackAttack.Game.Rules;
using Forfeit = StackAttack.Game.Rules.Forfeit;
using static StackAttack.Game.Api.Tests.Integration.RoomTestHost;

namespace StackAttack.Game.Api.Tests.Integration;

// Dropped connections: the seat is held before a match and always kept during one.
public class RoomDropTests
{
    private static readonly TimeSpan OneSecond = TimeSpan.FromSeconds(1);

    [Fact]
    public async Task Not_back_in_time_frees_the_seat()
    {
        await using var host = new RoomTestHost();
        var room = await host.OpenRoomAsync(playerCount: 3, joined: 2);
        var connection = await host.ConnectAsync(Player(1));

        await host.DropAsync(connection);
        await host.AdvanceAsync(HoldTime - OneSecond, room);
        Assert.Equal(1, room.Snapshot.SeatOf(Player(1)));

        await host.AdvanceAsync(OneSecond, room);

        Assert.Null(room.Snapshot.SeatOf(Player(1)));
        Assert.Null(host.Manager.FindRoom(Player(1)));
        Assert.Equal(2, room.Snapshot.OwnerSeat); // as if they had left
    }

    [Fact]
    public async Task Last_player_not_back_in_time_closes_the_room()
    {
        await using var host = new RoomTestHost();
        var room = await host.OpenRoomAsync(playerCount: 2);
        await host.DropAsync(await host.ConnectAsync(Player(1)));

        await host.AdvanceAsync(HoldTime, room);

        AssertRefused(JoinRefusal.UnknownCode, await host.Manager.JoinRoomAsync(Player(2), room.Code));
        await room.Completion.WaitAsync(TimeSpan.FromSeconds(10));
    }

    // The web app sends a join after every reconnect, so coming back late is only noticed when there is no seat left.
    [Fact]
    public async Task Back_too_late_can_join_again_while_there_is_a_seat()
    {
        await using var host = new RoomTestHost();
        var room = await host.OpenRoomAsync(playerCount: 2, joined: 2);
        await host.DropAsync(await host.ConnectAsync(Player(1)));
        await host.AdvanceAsync(HoldTime + TimeSpan.FromSeconds(10), room);

        var back = await host.ConnectAsync(Player(1));
        Assert.Empty(back.Sent);
        AssertJoined(await host.Manager.JoinRoomAsync(Player(1), room.Code), seat: 1);
        Assert.Equal(1, Assert.IsType<RoomState>(Assert.Single(back.Sent)).YourSeat);

        // Late again, and this time someone else took the seat.
        await host.DropAsync(back);
        await host.AdvanceAsync(HoldTime, room);
        await host.Manager.JoinRoomAsync(Player(3), room.Code);
        await host.ConnectAsync(Player(1));
        AssertRefused(JoinRefusal.RoomFull, await host.Manager.JoinRoomAsync(Player(1), room.Code));
    }

    [Fact]
    public async Task Back_in_time_keeps_the_seat()
    {
        await using var host = new RoomTestHost();
        var room = await host.OpenRoomAsync(playerCount: 3, joined: 2);
        await host.DropAsync(await host.ConnectAsync(Player(1)));
        await host.AdvanceAsync(HoldTime - OneSecond, room);

        await host.ConnectAsync(Player(1));
        await host.AdvanceAsync(HoldTime * 2, room);

        Assert.Equal(1, room.Snapshot.SeatOf(Player(1)));
        Assert.Equal(1, room.Snapshot.OwnerSeat);
    }

    [Fact]
    public async Task Dropping_again_gets_the_full_time_again()
    {
        await using var host = new RoomTestHost();
        var room = await host.OpenRoomAsync(playerCount: 3, joined: 2);
        await host.DropAsync(await host.ConnectAsync(Player(1)));
        await host.AdvanceAsync(HoldTime - OneSecond, room);

        await host.DropAsync(await host.ConnectAsync(Player(1)));
        await host.AdvanceAsync(HoldTime - OneSecond, room); // the first 30 seconds are long over
        Assert.Equal(1, room.Snapshot.SeatOf(Player(1)));

        await host.AdvanceAsync(OneSecond, room);
        Assert.Null(room.Snapshot.SeatOf(Player(1)));
    }

    [Fact]
    public async Task Old_timer_running_out_behind_a_return_and_a_new_drop_does_not_free_the_seat()
    {
        await using var host = new RoomTestHost();
        var room = await host.OpenRoomAsync(playerCount: 4, joined: 2);
        await host.DropAsync(await host.ConnectAsync(Player(1)));

        // Keep the actor busy saving, so the next three things queue up behind it in exactly this order.
        var gate = new TaskCompletionSource();
        host.Store.Gate = gate.Task;
        var joining = host.Manager.JoinRoomAsync(Player(3), room.Code);
        var connecting = host.ConnectAsync(Player(1));
        var dropping = host.DropAsync((FakeConnection)host.Connections.Find(Player(1))!);
        host.Time.Advance(HoldTime); // the first drop's timer fires: too late to be stopped
        gate.SetResult();
        await Task.WhenAll(joining, connecting, dropping);

        await host.AdvanceAsync(HoldTime - OneSecond, room);
        Assert.Equal(1, room.Snapshot.SeatOf(Player(1)));

        await host.AdvanceAsync(OneSecond, room);
        Assert.Null(room.Snapshot.SeatOf(Player(1)));
    }

    [Fact]
    public async Task Hearing_about_the_drop_after_the_player_is_back_does_not_start_a_timer()
    {
        await using var host = new RoomTestHost();
        var room = await host.OpenRoomAsync(playerCount: 3, joined: 2);
        var old = await host.ConnectAsync(Player(1));
        host.Connections.Remove(old);

        var current = await host.ConnectAsync(Player(1));
        await host.NotifyDroppedAsync(old);

        // The new connection drops too, and the room hears about it a little late. A timer wrongly started for the
        // old connection would free the seat in between.
        await host.AdvanceAsync(HoldTime - OneSecond, room);
        host.Connections.Remove(current);
        await host.AdvanceAsync(OneSecond, room);

        Assert.Equal(1, room.Snapshot.SeatOf(Player(1)));
    }

    [Fact]
    public async Task Player_connected_when_the_timer_runs_out_keeps_the_seat()
    {
        await using var host = new RoomTestHost();
        var room = await host.OpenRoomAsync(playerCount: 3, joined: 2);
        await host.DropAsync(await host.ConnectAsync(Player(1)));

        // Back, but the room has not been told yet.
        host.Connections.Register(new FakeConnection(Player(1)));
        await host.AdvanceAsync(HoldTime, room);

        Assert.Equal(1, room.Snapshot.SeatOf(Player(1)));
    }

    [Fact]
    public async Task Late_notice_of_a_replaced_connection_does_not_end_the_hold()
    {
        await using var host = new RoomTestHost();
        var room = await host.OpenRoomAsync(playerCount: 3, joined: 2);
        var replaced = new FakeConnection(Player(1));
        host.Connections.Register(replaced); // stalls before telling the room
        await host.DropAsync(await host.ConnectAsync(Player(1)));

        await host.NotifyConnectedAsync(replaced);
        await host.AdvanceAsync(HoldTime, room);

        Assert.Null(room.Snapshot.SeatOf(Player(1)));
    }

    [Fact]
    public async Task Player_offline_when_the_match_ends_gets_the_hold_time_from_then()
    {
        await using var host = new RoomTestHost();
        var room = await host.OpenRoomAsync(playerCount: 2, joined: 2);
        await host.ConnectAsync(Player(2));
        await StartMatchAsync(room);
        await host.DropAsync(await host.ConnectAsync(Player(1)));
        await host.AdvanceAsync(HoldTime * 2, room);

        Assert.IsType<ApplyResult.Accepted>(await room.ApplyAsync(new Forfeit(2)));
        await host.AdvanceAsync(HoldTime - OneSecond, room);
        Assert.Equal(1, room.Snapshot.SeatOf(Player(1)));

        await host.AdvanceAsync(OneSecond, room);
        Assert.Null(room.Snapshot.SeatOf(Player(1)));
        Assert.Equal(2, room.Snapshot.SeatOf(Player(2))); // connected, so not affected
    }

    [Fact]
    public async Task Drop_after_the_match_frees_the_seat_like_before_it()
    {
        await using var host = new RoomTestHost();
        var room = await host.OpenRoomAsync(playerCount: 2, joined: 2);
        var connection = await host.ConnectAsync(Player(1));
        await host.ConnectAsync(Player(2));
        await StartMatchAsync(room);
        await room.ApplyAsync(new Forfeit(2));

        await host.DropAsync(connection);
        await host.AdvanceAsync(HoldTime, room);

        Assert.Null(room.Snapshot.SeatOf(Player(1)));
        Assert.Null(host.Manager.FindRoom(Player(1)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Drop_never_frees_a_seat_during_a_match(bool dropBeforeTheStart)
    {
        await using var host = new RoomTestHost();
        var room = await host.OpenRoomAsync(playerCount: 2, joined: 2);
        var connection = await host.ConnectAsync(Player(1));
        if (dropBeforeTheStart)
        {
            await host.DropAsync(connection);
        }

        await StartMatchAsync(room);
        if (!dropBeforeTheStart)
        {
            await host.DropAsync(connection);
        }

        await host.AdvanceAsync(TimeSpan.FromHours(1), room);

        Assert.Equal(1, room.Snapshot.SeatOf(Player(1)));
        Assert.Same(room, host.Manager.FindRoom(Player(1)));
    }

    [Fact]
    public async Task Dropping_before_the_match_makes_the_player_not_ready()
    {
        await using var host = new RoomTestHost();
        var room = await host.OpenRoomAsync(playerCount: 2, joined: 2);
        var other = await host.ConnectAsync(Player(2));
        var connection = await host.ConnectAsync(Player(1));
        await room.SetReadyAsync(Player(1), isReady: true);

        await host.DropAsync(connection);

        Assert.False(Assert.IsType<RoomState>(other.Sent.Last()).Seats[0].IsReady);
        await room.SetReadyAsync(Player(2), isReady: true);
        Assert.Null(room.Snapshot.Match); // doesn't start without player 1
    }

    // The same rule through the real host: sockets, dependency injection and shutdown.
    [Fact]
    public async Task Real_sockets_hold_the_seat_and_host_shutdown_ends_the_room()
    {
        var time = new FakeTimeProvider();
        var dropHandled = new DropSignal();
        await using var root = new WebApplicationFactory<Program>();
        var factory = root.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services
                .AddSingleton<TimeProvider>(time)
                .AddSingleton<IDisconnectedHandler>(dropHandled)));
        var manager = factory.Services.GetRequiredService<IMatchManager>();
        var (a, b) = (new PlayerIdentity(GameSocket.GuestA), new PlayerIdentity(GameSocket.GuestB));
        var room = AssertJoined(await manager.CreateRoomAsync(a, 3), seat: 1);
        await manager.JoinRoomAsync(b, room.Code);

        // A drops and returns; the pong proves the connected handler has run.
        await DropAsync(factory, a, dropHandled);
        time.Advance(HoldTime - OneSecond);
        var (back, _) = await GameSocket.ConnectAndIdentifyAsync(factory, a.PlayerId);
        await using var _ = back;
        await back.SendAsync(new Ping(1));
        await back.ReceiveAsync();

        // B drops and stays away.
        await DropAsync(factory, b, dropHandled);
        time.Advance(HoldTime);
        await WaitUntilAsync(() => room.Snapshot.SeatOf(b) is null);

        Assert.Equal(1, room.Snapshot.SeatOf(a));

        await factory.Services.GetRequiredService<IHost>().StopAsync().WaitAsync(TimeSpan.FromSeconds(20));
        Assert.True(room.Completion.IsCompletedSuccessfully);
    }

    // Connects, closes, and waits until the server's disconnected handlers have run.
    private static async Task DropAsync(WebApplicationFactory<Program> factory, PlayerIdentity player, DropSignal handled)
    {
        var (socket, _) = await GameSocket.ConnectAndIdentifyAsync(factory, player.PlayerId);
        await using (socket)
        {
            await socket.CloseAsync();
        }

        await handled.WaitAsync();
    }

    // Registered last, so it runs after the service's own disconnected handlers have finished.
    private sealed class DropSignal : IDisconnectedHandler
    {
        private readonly SemaphoreSlim _handled = new(0);

        public ValueTask OnDisconnectedAsync(
            IConnection connection, PlayerIdentity player, GameCloseCode? closeCode, CancellationToken cancellationToken)
        {
            _handled.Release();
            return ValueTask.CompletedTask;
        }

        public async Task WaitAsync() => Assert.True(await _handled.WaitAsync(TimeSpan.FromSeconds(10)));
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while (!condition())
        {
            await Task.Delay(10, timeout.Token);
        }
    }
}
