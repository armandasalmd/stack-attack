namespace StackAttack.Game.Rules.HouseRules;

/// <summary>
/// Decorator pattern (ADR 0008): a house rule wraps another <see cref="IRules"/> and forwards every
/// call to it. Each house rule derives from this and overrides only what it changes, running its own
/// logic before or after calling <c>base</c> (which is the wrapped rules).
/// </summary>
internal abstract class RulesDecorator(IRules inner) : IRules
{
    public virtual MatchState NewMatch(int playerCount, Random random) => inner.NewMatch(playerCount, random);

    public virtual IReadOnlyList<Move> LegalMoves(MatchState state, int seat) => inner.LegalMoves(state, seat);

    public virtual ApplyResult Apply(MatchState state, Move move) => inner.Apply(state, move);
}
