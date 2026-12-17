using StackAttack.Game.Messages;

namespace StackAttack.Game.Api.Sockets;

/// <summary>Routes each message from an identified connection to its handler.</summary>
/// <remarks>
/// The single place inbound messages arrive after <see cref="Identify"/>. Rooms (#7) and match intents add their
/// cases here. Anything without a case, including a second <see cref="Identify"/>, closes the connection with 1008.
/// </remarks>
public sealed class GameMessageDispatcher
{
    public ValueTask DispatchAsync(IConnection connection, GameMessage message, CancellationToken cancellationToken)
    {
        switch (message)
        {
            case Ping ping:
                // Echo it, so the client can measure the round-trip time from SentAt.
                connection.Send(ping);
                break;
            default:
                connection.Close(GameCloseCode.PolicyViolation);
                break;
        }

        return ValueTask.CompletedTask;
    }
}
