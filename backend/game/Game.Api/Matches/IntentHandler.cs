using StackAttack.Game.Api.Sockets;
using StackAttack.Game.Messages;
using StackAttack.Game.Rules;
using Intent = StackAttack.Game.Messages.Intent;

namespace StackAttack.Game.Api.Matches;

/// <summary>Carries out what a player asks for, and tells them if it is refused.</summary>
/// <remarks>
/// It only answers refusals. When something changes, the <see cref="Room"/> itself tells everyone in it, from its
/// actor, so the messages leave in the order the changes happened.
/// </remarks>
public sealed class IntentHandler(IMatchManager matches)
{
    public async Task HandleAsync(IConnection connection, Intent intent)
    {
        var player = connection.Player;
        var refusal = intent switch
        {
            CreateRoom create => await CreateRoomAsync(player, create.PlayerCount),
            JoinRoom join => RefusalOf(await matches.JoinRoomAsync(player, join.RoomCode)),
            LeaveRoom => await LeaveRoomAsync(connection),
            SetReady ready => await SetReadyAsync(player, ready.IsReady),
            _ => await ApplyToMatchAsync(player, intent),
        };

        if (refusal is { } reason)
        {
            connection.Send(new IntentRejected(intent.RequestId, reason));
        }
    }

    // Each method below returns why the intent was refused, or null if it was carried out.

    private async Task<Messages.RejectionReason?> CreateRoomAsync(PlayerIdentity player, int playerCount) =>
        playerCount is < RulesFactory.MinPlayers or > RulesFactory.MaxPlayers
            ? Messages.RejectionReason.InvalidPlayerCount
            : RefusalOf(await matches.CreateRoomAsync(player, playerCount));

    private static Messages.RejectionReason? RefusalOf(JoinResult result) =>
        result is JoinResult.Refused refused ? MessageMapper.ToReason(refused.Reason) : null;

    private async Task<Messages.RejectionReason?> LeaveRoomAsync(IConnection connection)
    {
        var result = await matches.LeaveRoomAsync(connection.Player);
        if (result != LeaveResult.Left)
        {
            return MessageMapper.ToReason(result);
        }

        // Not from the room: it no longer knows this player.
        connection.Send(new RoomLeft());
        return null;
    }

    private async Task<Messages.RejectionReason?> SetReadyAsync(PlayerIdentity player, bool isReady)
    {
        var result = matches.FindRoom(player) is { } room ? await room.SetReadyAsync(player, isReady) : SetReadyResult.NotInRoom;
        return result == SetReadyResult.Done ? null : MessageMapper.ToReason(result);
    }

    private async Task<Messages.RejectionReason?> ApplyToMatchAsync(PlayerIdentity player, Intent intent)
    {
        if (matches.FindRoom(player) is not { } room || room.Snapshot.SeatOf(player) is not { } seat)
        {
            return Messages.RejectionReason.NotInRoom;
        }

        // The seat can't change in between: seats are fixed while a match runs.
        return await room.ApplyAsync(MessageMapper.ToRules(intent, seat)) switch
        {
            null => Messages.RejectionReason.MatchNotStarted,
            ApplyResult.Rejected rejected => MessageMapper.ToReason(rejected.Reason),
            _ => null,
        };
    }
}
