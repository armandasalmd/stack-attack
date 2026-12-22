using System.Collections.Concurrent;

namespace StackAttack.Game.Api.Matches;

/// <summary>Keeps the latest snapshot of every open room (ADR 0005, section 4).</summary>
/// <remarks>
/// Only data lives here; the running actors are in <see cref="MatchManager"/>. The methods are asynchronous
/// because the Stage 2 version talks to Redis. They take no <see cref="CancellationToken"/>: the room has already
/// changed when it saves, so giving up halfway would only leave the store out of date. Codes are in upper case.
/// </remarks>
public interface IMatchStore
{
    /// <summary>Stores a new room, unless its code is taken.</summary>
    /// <returns><c>false</c> if another open room has this code. Checking and storing are one atomic step.</returns>
    ValueTask<bool> TryCreateAsync(RoomSnapshot snapshot);

    ValueTask<RoomSnapshot?> GetAsync(string code);

    /// <summary>Replaces the room's snapshot.</summary>
    ValueTask SaveAsync(RoomSnapshot snapshot);

    /// <summary>Forgets the room, which frees its code.</summary>
    ValueTask DeleteAsync(string code);
}

/// <summary>Stage 1: snapshots are lost when the service restarts.</summary>
public sealed class InMemoryMatchStore : IMatchStore
{
    private readonly ConcurrentDictionary<string, RoomSnapshot> _rooms = new();

    public ValueTask<bool> TryCreateAsync(RoomSnapshot snapshot) =>
        ValueTask.FromResult(_rooms.TryAdd(snapshot.Code, snapshot));

    public ValueTask<RoomSnapshot?> GetAsync(string code) => ValueTask.FromResult(_rooms.GetValueOrDefault(code));

    public ValueTask SaveAsync(RoomSnapshot snapshot)
    {
        _rooms[snapshot.Code] = snapshot;
        return ValueTask.CompletedTask;
    }

    public ValueTask DeleteAsync(string code)
    {
        _rooms.TryRemove(code, out _);
        return ValueTask.CompletedTask;
    }
}
