namespace StackAttack.Game.Api.Sockets;

/// <summary>Runs when a player has identified, for the first time or after a dropped connection.</summary>
/// <remarks>
/// Called when the connection is in <see cref="ConnectionRegistry"/> and before its first message is handled.
/// Register implementations in DI; every one is called, in registration order, even if another throws.
/// </remarks>
public interface IConnectedHandler
{
    /// <param name="connection">The new connection, already welcomed with a <c>ServerHello</c>.</param>
    /// <param name="cancellationToken">Cancelled when the request is aborted.</param>
    ValueTask OnConnectedAsync(IConnection connection, CancellationToken cancellationToken);
}
