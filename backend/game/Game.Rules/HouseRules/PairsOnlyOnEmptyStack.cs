namespace StackAttack.Game.Rules.HouseRules;

/// <summary>
/// Used when "Allow pairs" is off (legacy Luggage): a pair may only be played on an empty stack.
/// Singles, triples and quads are unaffected. It changes LegalMoves and Apply together, so the two
/// always agree (the contract test checks this for every combination of options).
/// </summary>
internal sealed class PairsOnlyOnEmptyStack(IRules inner) : RulesDecorator(inner)
{
    public override IReadOnlyList<Move> LegalMoves(MatchState state, int seat) =>
        [.. base.LegalMoves(state, seat).Where(move => !IsPairOnStack(state, move))];

    public override ApplyResult Apply(MatchState state, Move move)
    {
        var result = base.Apply(state, move);

        // Ask the wrapped rules first, so a pair that breaks a base rule too (say it's too low) is
        // rejected with that more useful reason. Apply is pure, so throwing the result away is safe.
        return result is ApplyResult.Accepted && IsPairOnStack(state, move)
            ? new ApplyResult.Rejected(RejectionReason.PairsOnlyOnEmptyStack)
            : result;
    }

    private static bool IsPairOnStack(MatchState state, Move move) =>
        move is PlayCards { Cards.Count: 2 } && !state.Stack.IsEmpty;
}
