using StackAttack.Game.Api.Sockets;
using StackAttack.Game.Messages;

namespace StackAttack.Game.Api.Matches;

/// <summary>Tells a player's room when their connection drops and when they are back.</summary>
public sealed class RoomConnectionHandler(IMatchManager matches) : IConnectedHandler, IDisconnectedHandler
{
    public async ValueTask OnConnectedAsync(IConnection connection, CancellationToken cancellationToken)
    {
        if (matches.FindRoom(connection.Player) is { } room)
        {
            await room.PlayerConnectedAsync(connection.Player);
        }
    }

    public async ValueTask OnDisconnectedAsync(
        IConnection connection, PlayerIdentity player, GameCloseCode? closeCode, CancellationToken cancellationToken)
    {
        if (matches.FindRoom(player) is { } room)
        {
            await room.PlayerDisconnectedAsync(player);
        }
    }
}
