using StackAttack.Game.Messages;

namespace StackAttack.Game.Api.Sockets;

/// <summary>The live connection of each identified player: at most one per player, the newest.</summary>
/// <remarks>
/// A singleton. Rooms and matches (#7) use it to send to one player or fan out to a room. A plain lock keeps
/// it simple: every operation is a dictionary lookup, so the lock is held for microseconds.
/// </remarks>
public sealed class ConnectionRegistry
{
    private readonly Dictionary<PlayerIdentity, IConnection> _connections = [];
    private readonly Lock _lock = new();

    /// <summary>Makes <paramref name="connection"/> its player's connection, closing an older one with 4001.</summary>
    public void Register(IConnection connection)
    {
        IConnection? replaced;
        lock (_lock)
        {
            _connections.TryGetValue(connection.Player, out replaced);
            _connections[connection.Player] = connection;
        }

        // Outside the lock: Close only queues work, but there is no reason to hold the lock for it.
        replaced?.Close(GameCloseCode.Replaced);
    }

    /// <summary>Forgets <paramref name="connection"/>, unless a newer one has replaced it already.</summary>
    /// <returns>Whether it was removed.</returns>
    public bool Remove(IConnection connection)
    {
        lock (_lock)
        {
            // The replaced connection closes after its replacement registered; it must not remove the new one.
            return _connections.TryGetValue(connection.Player, out var current)
                && current == connection
                && _connections.Remove(connection.Player);
        }
    }

    /// <summary>The player's live connection, if they have one.</summary>
    public IConnection? Find(PlayerIdentity player)
    {
        lock (_lock)
        {
            return _connections.GetValueOrDefault(player);
        }
    }

    /// <summary>How many players are connected.</summary>
    public int Count
    {
        get
        {
            lock (_lock)
            {
                return _connections.Count;
            }
        }
    }
}
