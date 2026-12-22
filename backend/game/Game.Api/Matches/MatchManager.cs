using System.Collections.Concurrent;
using System.Collections.Immutable;
using Microsoft.Extensions.Options;
using StackAttack.Game.Api.Sockets;
using StackAttack.Game.Rules;

namespace StackAttack.Game.Api.Matches;

/// <summary>The registry of open rooms: create, join by code, leave, and find a player's room.</summary>
public interface IMatchManager
{
    /// <summary>Opens a room with its creator in seat 1, as the owner.</summary>
    /// <returns>Joined, or refused with <see cref="JoinRefusal.AlreadyInAnotherRoom"/>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Fewer than 2 or more than 5 players.</exception>
    /// <exception cref="OperationCanceledException">The host is shutting down.</exception>
    Task<JoinResult> CreateRoomAsync(PlayerIdentity player, int playerCount);

    /// <summary>
    /// Takes the lowest free seat. The code is not case-sensitive. Joining the room the player is already in
    /// succeeds and changes nothing.
    /// </summary>
    Task<JoinResult> JoinRoomAsync(PlayerIdentity player, string code);

    /// <summary>Leaves the player's room. Refused while a match is running.</summary>
    Task<LeaveResult> LeaveRoomAsync(PlayerIdentity player);

    /// <summary>The room the player has a seat in, if any.</summary>
    Room? FindRoom(PlayerIdentity player);
}

/// <inheritdoc cref="IMatchManager"/>
/// <remarks>
/// A singleton. It only finds the right <see cref="Room"/>; the room's actor decides everything about its seats.
/// It is also a hosted service, so the host calls <see cref="StopAsync"/> on shutdown and waits for every actor.
/// </remarks>
public sealed class MatchManager(
    IMatchStore store,
    IRoomCodeGenerator codes,
    IMatchSeedGenerator seeds,
    ConnectionRegistry connections,
    TimeProvider time,
    IOptions<GameOptions> options,
    ILogger<MatchManager> logger) : IMatchManager, IHostedService
{
    private readonly ConcurrentDictionary<string, Room> _roomByCode = new();
    private readonly ConcurrentDictionary<PlayerIdentity, Room> _roomByPlayer = new();

    // Guards _stopped together with starting an actor, so no room can start after StopAsync has listed them.
    private readonly Lock _startLock = new();
    private bool _stopped;

    public async Task<JoinResult> CreateRoomAsync(PlayerIdentity player, int playerCount)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(playerCount, RulesFactory.MinPlayers);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(playerCount, RulesFactory.MaxPlayers);

        // Saves opening a room for nothing. The room's own check (Room.Join) is the one that is safe from races.
        if (_roomByPlayer.ContainsKey(player))
        {
            return new JoinResult.Refused(JoinRefusal.AlreadyInAnotherRoom);
        }

        RoomSnapshot empty;
        do
        {
            empty = new RoomSnapshot(codes.Next(), OwnerSeat: 1, [.. Enumerable.Repeat<PlayerIdentity?>(null, playerCount)]);
        }
        while (!await store.TryCreateAsync(empty)); // the code is taken: try another

        var room = new Room(empty, _roomByPlayer, connections, store, seeds, time, options.Value.SeatHoldTime, Forget, logger);

        // The creator's join goes into the inbox before anyone else can find the room, so they always get seat 1.
        // If it is refused, the room is still empty after its first piece of work, so it closes itself.
        var joining = room.JoinAsync(player);
        bool started;
        lock (_startLock)
        {
            started = !_stopped;
            if (started)
            {
                _roomByCode[room.Code] = room;
                room.Start();
            }
        }

        if (!started)
        {
            await store.DeleteAsync(room.Code);
            throw new OperationCanceledException("The host is shutting down.");
        }

        var result = await joining;
        if (result is JoinResult.Joined)
        {
            logger.LogInformation("Player {PlayerId} opened room {RoomCode} for {PlayerCount}.", player.PlayerId, room.Code, playerCount);
        }

        return result;
    }

    public Task<JoinResult> JoinRoomAsync(PlayerIdentity player, string code) =>
        _roomByCode.TryGetValue(code.Trim().ToUpperInvariant(), out var room)
            ? room.JoinAsync(player)
            : Task.FromResult<JoinResult>(new JoinResult.Refused(JoinRefusal.UnknownCode));

    public Task<LeaveResult> LeaveRoomAsync(PlayerIdentity player) =>
        FindRoom(player)?.LeaveAsync(player) ?? Task.FromResult(LeaveResult.NotInRoom);

    public Room? FindRoom(PlayerIdentity player) => _roomByPlayer.GetValueOrDefault(player);

    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <summary>Stops every room and waits until their tasks have ended.</summary>
    public async Task StopAsync(CancellationToken cancellationToken)
    {
        lock (_startLock)
        {
            _stopped = true;
        }

        var rooms = _roomByCode.Values.ToList();
        foreach (var room in rooms)
        {
            room.Stop();
        }

        await Task.WhenAll(rooms.Select(room => room.Completion)).WaitAsync(cancellationToken);
    }

    // A closed room calls this after freeing its code in the store, so a new room may already use the same code.
    // Removing the pair, not just the key, leaves that new room alone.
    private void Forget(Room room)
    {
        _roomByCode.TryRemove(KeyValuePair.Create(room.Code, room));
        logger.LogInformation("Room {RoomCode} closed.", room.Code);
    }
}
