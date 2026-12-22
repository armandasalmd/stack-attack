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
    /// <summary>The seats whose player is ready for the match.</summary>
    public ImmutableHashSet<int> ReadySeats { get; init; } = [];

    /// <summary>
    /// The name of the player in each seat. A freed seat keeps its last name, so a finished match can still show who
    /// played; check <see cref="Seats"/> for who is here now.
    /// </summary>
    public ImmutableDictionary<int, string> Names { get; init; } = ImmutableDictionary<int, string>.Empty;

    public bool IsEmpty => Seats.All(player => player is null);

    public bool IsFull => Seats.All(player => player is not null);

    /// <summary>The match can start: every seat is taken by a player who is ready.</summary>
    public bool IsEveryoneReady => IsFull && ReadySeats.Count == Seats.Count;

    /// <summary>A match is being played: seats are kept and nobody can leave without a forfeit.</summary>
    public bool IsMatchRunning => Match is { Phase: not MatchPhase.Finished };

    /// <summary>The player's seat (1-based), or <c>null</c> if they are not in this room.</summary>
    public int? SeatOf(PlayerIdentity player) => ToSeat(Seats.IndexOf(player));

    public int? LowestFreeSeat => ToSeat(Seats.IndexOf(null));

    public int? LowestTakenSeat => ToSeat(Seats.FindIndex(player => player is not null));

    /// <summary>A copy with <paramref name="player"/> in a free seat, not ready, under a name nobody else here has.</summary>
    public RoomSnapshot WithPlayer(int seat, PlayerIdentity player)
    {
        var taken = Names.Where(name => Seats[name.Key - 1] is not null).Select(name => name.Value).ToList();
        return this with
        {
            Seats = Seats.SetItem(seat - 1, player),
            Names = Names.SetItem(seat, GuestNames.For(player, taken)),
        };
    }

    /// <summary>A copy with the seat free.</summary>
    public RoomSnapshot WithoutPlayer(int seat) =>
        this with { Seats = Seats.SetItem(seat - 1, null), ReadySeats = ReadySeats.Remove(seat) };

    /// <summary>A copy with the seat's player ready or not ready.</summary>
    public RoomSnapshot WithReady(int seat, bool isReady) =>
        this with { ReadySeats = isReady ? ReadySeats.Add(seat) : ReadySeats.Remove(seat) };

    // Seats count from 1 and list indexes from 0; the list methods return -1 when nothing matches.
    private static int? ToSeat(int index) => index >= 0 ? index + 1 : null;
}
