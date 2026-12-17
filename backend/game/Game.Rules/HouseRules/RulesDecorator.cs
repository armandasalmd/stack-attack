using System.Diagnostics.CodeAnalysis;

namespace StackAttack.Game.Rules.HouseRules;

/// <summary>
/// Decorator pattern (ADR 0008): a house rule wraps another <see cref="IRules"/> and forwards every
/// call to it. Each house rule derives from this and overrides only what it changes, running its own
/// logic before or after calling <c>base</c> (which is the wrapped rules).
/// </summary>
internal abstract class RulesDecorator(IRules inner) : IRules
{
    public virtual MatchState NewMatch(int playerCount, Random random) => inner.NewMatch(playerCount, random);

    public virtual IReadOnlyList<Intent> LegalMoves(MatchState state, int seat) => inner.LegalMoves(state, seat);

    public virtual ApplyResult Apply(MatchState state, Intent intent) => inner.Apply(state, intent);

    /// <summary>
    /// The shared opening of decorators that react to a play: true when <paramref name="result"/> accepted
    /// an intent that put cards on the stack (a play, or a blind card that was played) and the match is
    /// still being played. <c>[NotNullWhen(true)]</c> tells the compiler <paramref name="accepted"/> is set then.
    /// </summary>
    protected static bool IsAcceptedPlay(ApplyResult result, [NotNullWhen(true)] out ApplyResult.Accepted? accepted)
    {
        accepted = result as ApplyResult.Accepted;
        return accepted is { State.Phase: MatchPhase.Playing } && accepted.Events.OfType<CardsPlayed>().Any();
    }
}
