namespace StackAttack.Game.Rules;

/// <summary>
/// The rules engine's only surface (ADR 0008). Build one with <see cref="RulesFactory.Create"/>.
/// Implementations are pure: no I/O, no clock, and randomness only from the <see cref="Random"/> passed in.
/// </summary>
public interface IRules
{
    /// <summary>Shuffles a deck and deals a new match in the swap phase. Needs 2 to 5 players.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Fewer than 2 or more than 5 players.</exception>
    MatchState NewMatch(int playerCount, Random random);

    /// <summary>
    /// The moves <paramref name="seat"/> may send right now. Takes a seat rather than assuming the current
    /// player because the swap phase is simultaneous and anyone may forfeit at any time.
    /// Every move listed here is accepted by <see cref="Apply"/>.
    /// </summary>
    IReadOnlyList<Move> LegalMoves(MatchState state, int seat);

    /// <summary>Applies a move: the new state and what happened, or a typed rejection.</summary>
    ApplyResult Apply(MatchState state, Move move);
}
