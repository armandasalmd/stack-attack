using StackAttack.Game.Messages;

namespace StackAttack.Game.Api.Sockets;

/// <summary>Runs when an identified connection has ended, e.g. to take the player out of their room (#7).</summary>
/// <remarks>Register implementations in DI; every one is called, in registration order.</remarks>
public interface IDisconnectedHandler
{
    /// <param name="connection">The connection that ended. Sending to it does nothing.</param>
    /// <param name="player">Its player.</param>
    /// <param name="closeCode">How it ended (ours or the client's), or <c>null</c> if it dropped without a close frame.</param>
    ValueTask OnDisconnectedAsync(IConnection connection, PlayerIdentity player, GameCloseCode? closeCode);
}
