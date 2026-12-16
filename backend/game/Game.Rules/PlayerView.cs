namespace StackAttack.Game.Rules;

/// <summary>What one seat may know about another seat: face-up cards, and only counts of hidden cards.</summary>
public sealed record SeatView(int Seat, int HandCount, IReadOnlyList<Card> FaceUp, int BlindCount, bool SwapConfirmed, int? Place);

/// <summary>
/// The match as one seat sees it: the shape the game service sends to that player. It hides every
/// other player's hand, all blind cards (even the player's own) and the draw pile, so the server
/// never leaks a hidden card.
/// </summary>
public sealed record PlayerView(
    int Seat,
    MatchPhase Phase,
    IReadOnlyList<Card> Hand,
    IReadOnlyList<SeatView> Seats,
    IReadOnlyList<Card> Stack,
    int DrawPileCount,
    int BurnedCount,
    int? CurrentSeat,
    ExtraPlay ExtraPlay,
    int? Loser,
    RuleOptions Options)
{
    /// <exception cref="ArgumentOutOfRangeException">The seat is not in the match.</exception>
    public static PlayerView For(MatchState state, int seat)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!state.HasSeat(seat))
        {
            throw new ArgumentOutOfRangeException(nameof(seat), seat, "The seat is not in this match.");
        }

        var seats = state.Players
            .Select(p => new SeatView(p.Seat, p.Hand.Count, p.FaceUp, p.Blind.Count, p.SwapConfirmed, p.Place))
            .ToList();

        return new PlayerView(
            Seat: seat,
            Phase: state.Phase,
            Hand: state.Player(seat).Hand,
            Seats: seats,
            Stack: state.Stack,
            DrawPileCount: state.DrawPile.Count,
            BurnedCount: state.BurnedCount,
            CurrentSeat: state.CurrentSeat,
            ExtraPlay: state.ExtraPlay,
            Loser: state.Loser,
            Options: state.Options);
    }
}
