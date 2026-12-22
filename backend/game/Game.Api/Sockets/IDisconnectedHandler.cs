using StackAttack.Game.Messages;

namespace StackAttack.Game.Api.Sockets;

/// <summary>Runs when a player goes offline, e.g. to start the time they have to come back to their room.</summary>
/// <remarks>
/// <para>
/// Called after an identified connection has fully closed, unless a newer connection of the same player replaced
/// it (4001): the player is still online then, on the new connection.
/// </para>
/// <para>
/// Going offline is often short (a phone locks, a page reloads), so don't treat it as leaving. Closing takes a
/// moment, so the player may even be back already: <see cref="IConnectedHandler"/> can run for the new connection
/// before this runs for the old one. Check <see cref="ConnectionRegistry.Find"/> before acting.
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
