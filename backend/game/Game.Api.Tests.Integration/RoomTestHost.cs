using System.Collections.Concurrent;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using StackAttack.Game.Api.Matches;
using StackAttack.Game.Api.Sockets;
using StackAttack.Game.Messages;

namespace StackAttack.Game.Api.Tests.Integration;

/// <summary>A real <see cref="MatchManager"/> without a web host: fake time, and connections that are only objects.</summary>
public sealed class RoomTestHost : IAsyncDisposable
{
    public static readonly TimeSpan HoldTime = TimeSpan.FromSeconds(30);

    /// <summary>Every match is dealt from this seed.</summary>
    public const int Seed = 1;

    private readonly RoomConnectionHandler _handler;

    public RoomTestHost(params string[] codes)
    {
        Manager = new MatchManager(
            Store,
            codes.Length > 0 ? new FixedCodes(codes) : new RoomCodeGenerator(),
            new FixedSeed(Seed),
            Connections,
            Time,
            Options.Create(new GameOptions()),
            NullLogger<MatchManager>.Instance);
        _handler = new RoomConnectionHandler(Manager);
    }

    public MatchManager Manager { get; }

    public FakeTimeProvider Time { get; } = new();

    public ConnectionRegistry Connections { get; } = new();

    public GatedStore Store { get; } = new();

    public static PlayerIdentity Player(int number) => new($"player-{number}");

    /// <summary>Opens a room for player 1, then seats players 2, 3, ... until <paramref name="joined"/> are in.</summary>
    public async Task<Room> OpenRoomAsync(int playerCount, int joined = 1)
    {
        var room = AssertJoined(await Manager.CreateRoomAsync(Player(1), playerCount), seat: 1);
        for (var number = 2; number <= joined; number++)
        {
            AssertJoined(await Manager.JoinRoomAsync(Player(number), room.Code), seat: number);
        }

        return room;
    }

    /// <summary>Everyone in the full <paramref name="room"/> says they are ready, which starts the match.</summary>
    public static async Task StartMatchAsync(Room room)
    {
        foreach (var player in room.Snapshot.Seats)
        {
            Assert.Equal(SetReadyResult.Done, await room.SetReadyAsync(player!, isReady: true));
        }

        Assert.True(room.Snapshot.IsMatchRunning);
    }

    public async Task<FakeConnection> ConnectAsync(PlayerIdentity player)
    {
        var connection = new FakeConnection(player);
        Connections.Register(connection);
        await NotifyConnectedAsync(connection);
        return connection;
    }

    public async Task NotifyConnectedAsync(FakeConnection connection) =>
        await _handler.OnConnectedAsync(connection, CancellationToken.None);

    /// <summary>Drops the connection as the socket endpoint does; done once the room has heard about it.</summary>
    public async Task DropAsync(FakeConnection connection)
    {
        Assert.True(Connections.Remove(connection));
        await NotifyDroppedAsync(connection);
    }

    public async Task NotifyDroppedAsync(FakeConnection connection) =>
        await _handler.OnDisconnectedAsync(connection, connection.Player, closeCode: null, CancellationToken.None);

    /// <summary>
    /// Moves the clock, then waits until <paramref name="room"/> has handled every timer that ran out: they are in
    /// its inbox by then, so a later question is answered after them.
    /// </summary>
    public async Task AdvanceAsync(TimeSpan time, Room room)
    {
        Time.Advance(time);
        await room.SetReadyAsync(new PlayerIdentity("not in the room"), isReady: false); // changes nothing
    }

    public static Room AssertJoined(JoinResult result, int seat)
    {
        var joined = Assert.IsType<JoinResult.Joined>(result);
        Assert.Equal(seat, joined.Seat);
        return joined.Room;
    }

    public static void AssertRefused(JoinRefusal reason, JoinResult result) =>
        Assert.Equal(reason, Assert.IsType<JoinResult.Refused>(result).Reason);

    public async ValueTask DisposeAsync() => await Manager.StopAsync(CancellationToken.None);

    private sealed class FixedCodes(string[] codes) : IRoomCodeGenerator
    {
        private readonly ConcurrentQueue<string> _codes = new(codes);

        public string Next() => _codes.TryDequeue(out var code) ? code : throw new InvalidOperationException("No codes left.");
    }
}

/// <summary>Deals every match from the same seed, so a test knows the cards.</summary>
public sealed class FixedSeed(int seed) : IMatchSeedGenerator
{
    public int Next() => seed;
}

public sealed class FakeConnection(PlayerIdentity player) : IConnection
{
    public string Id { get; } = Guid.NewGuid().ToString();

    public PlayerIdentity Player { get; } = player;

    /// <summary>Everything sent to this player, oldest first.</summary>
    public ConcurrentQueue<GameMessage> Sent { get; } = new();

    public bool Send(GameMessage message)
    {
        Sent.Enqueue(message);
        return true;
    }

    public void Close(GameCloseCode code) { }
}

/// <summary>The in-memory store, whose saves a test can hold up to keep a room's actor busy.</summary>
public sealed class GatedStore : IMatchStore
{
    private readonly InMemoryMatchStore _inner = new();

    public Task Gate { get; set; } = Task.CompletedTask;

    public ValueTask<bool> TryCreateAsync(RoomSnapshot snapshot) => _inner.TryCreateAsync(snapshot);

    public ValueTask<RoomSnapshot?> GetAsync(string code) => _inner.GetAsync(code);

    public async ValueTask SaveAsync(RoomSnapshot snapshot)
    {
        await Gate;
        await _inner.SaveAsync(snapshot);
    }

    public ValueTask DeleteAsync(string code) => _inner.DeleteAsync(code);
}
