using System.Collections.Immutable;
using StackAttack.Game.Api.Sockets;
using StackAttack.Game.Rules;

namespace StackAttack.Game.Api.Matches;

/// <summary>Everything worth keeping about one room at one moment. Immutable, so any thread may read it.</summary>
/// <param name="Code">The room code, in upper case.</param>
/// <param name="OwnerSeat">The seat of the room owner.</param>
/// <param name="Seats">One entry per seat, fixed when the room is created; seat 1 is index 0 and <c>null</c> is a free seat.</param>
/// <param name="Match">The match, once it has started. It stays here after it finishes.</param>
public sealed record RoomSnapshot(string Code, int OwnerSeat, ImmutableList<PlayerIdentity?> Seats, MatchState? Match = null)
{
    public bool IsEmpty => Seats.All(player => player is null);

    public bool IsFull => Seats.All(player => player is not null);

    /// <summary>A match is being played: seats are kept and nobody can leave without a forfeit.</summary>
    public bool IsMatchRunning => Match is { Phase: not MatchPhase.Finished };

    /// <summary>The player's seat (1-based), or <c>null</c> if they are not in this room.</summary>
    public int? SeatOf(PlayerIdentity player) => Seats.IndexOf(player) is >= 0 and var index ? index + 1 : null;
}
