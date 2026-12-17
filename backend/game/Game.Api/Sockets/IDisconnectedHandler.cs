using StackAttack.Game.Messages;

namespace StackAttack.Game.Api.Sockets;

/// <summary>Runs when a player goes offline, e.g. to take them out of their room (#7).</summary>
/// <remarks>
/// <para>
/// Called after an identified connection has fully closed, unless a newer connection of the same player replaced
/// it (4001): the player is still online then, on the new connection, and must stay in their room.
/// </para>
/// <para>Register implementations in DI; every one is called, in registration order, even if another throws.</para>
/// </remarks>
public interface IDisconnectedHandler
{
    /// <param name="connection">The connection that ended. Sending to it does nothing.</param>
    /// <param name="player">Its player.</param>
    /// <param name="closeCode">
    /// How it ended: our code, or the code the client sent (any number, e.g. 1001 when a tab closes or 1005 when it
    /// sent none), or <c>null</c> if it dropped without a close frame.
    /// </param>
    /// <param name="cancellationToken">Cancelled when the host is shutting down.</param>
    ValueTask OnDisconnectedAsync(
        IConnection connection, PlayerIdentity player, GameCloseCode? closeCode, CancellationToken cancellationToken);
}
