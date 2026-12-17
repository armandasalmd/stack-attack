using StackAttack.Game.Messages;

namespace StackAttack.Game.Api.Sockets;

/// <summary>One identified client connection, without the transport details (ADR 0005, section 6).</summary>
/// <remarks>
/// What match actors and handlers use to talk to a player. Every member is safe to call from any thread.
/// </remarks>
public interface IConnection
{
    /// <summary>Server-assigned id, also sent to the client in <see cref="ServerHello"/>.</summary>
    string Id { get; }

    /// <summary>The player, fixed when the connection identified. Never trust a player id from a payload.</summary>
    PlayerIdentity Player { get; }

    /// <summary>Queues a message for the client and returns at once.</summary>
    /// <returns><c>false</c> if the connection is closing, or was just dropped because the client is too slow.</returns>
    bool Send(GameMessage message);

    /// <summary>Starts closing with <paramref name="code"/>: messages already queued go first. The first code wins.</summary>
    void Close(GameCloseCode code);
}
