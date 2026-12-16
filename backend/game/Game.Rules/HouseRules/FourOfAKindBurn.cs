namespace StackAttack.Game.Rules.HouseRules;

/// <summary>
/// "Four of a kind burns": after a play, if the top four cards of the stack share a rank, burn the
/// stack and the player who completed the four plays again. The four may come from different players.
/// Changes only Apply: the follow-up (a required play on an empty stack) is an ordinary base-rules state.
/// </summary>
internal sealed class FourOfAKindBurn(IRules inner) : RulesDecorator(inner)
{
    private const int Four = 4;

    public override ApplyResult Apply(MatchState state, Move move)
    {
        var result = base.Apply(state, move);

        // Only an accepted move that put cards on the stack (a play, or a blind card that was played).
        if (result is not ApplyResult.Accepted accepted
            || accepted.State.Phase == MatchPhase.Finished
            || !accepted.Events.OfType<CardsPlayed>().Any())
        {
            return result;
        }

        var stack = accepted.State.Stack;
        if (stack.Count < Four || stack.TakeLast(Four).DistinctBy(card => card.Rank).Count() != 1)
        {
            return result;
        }

        var after = accepted.State.WithStackBurned();

        // The player who completed the four must play again. A player who just went out has nothing
        // left to play, and the base rules have already passed the turn to the next player.
        if (!after.Player(move.Seat).IsFinished)
        {
            after = after.WithExtraPlay(move.Seat, ExtraPlay.Required);
        }

        return accepted with
        {
            State = after,
            Events = [.. accepted.Events, new StackBurned(move.Seat, stack.Count)],
        };
    }
}
