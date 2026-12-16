namespace StackAttack.Game.Rules.HouseRules;

/// <summary>
/// "Three of a kind, play again": after a play of three (or more) cards of one rank, the same player
/// may play again or end their turn. The next play must still beat the set; the base rules already
/// handle an optional extra play, so this changes only Apply.
/// </summary>
internal sealed class ThreeOfAKindExtraPlay(IRules inner) : RulesDecorator(inner)
{
    private const int Three = 3;

    public override ApplyResult Apply(MatchState state, Move move)
    {
        var result = base.Apply(state, move);

        if (result is not ApplyResult.Accepted accepted
            || accepted.State.Phase == MatchPhase.Finished
            || accepted.Events.OfType<CardsPlayed>().LastOrDefault() is not { Cards.Count: >= Three })
        {
            return result;
        }

        var after = accepted.State;

        // Leave it alone if the player has just gone out (the turn has passed), or already plays again
        // (a 5, or a burn, which makes the extra play required: that's why four of a kind is checked first).
        if (after.CurrentSeat != move.Seat || after.ExtraPlay != ExtraPlay.None)
        {
            return result;
        }

        return accepted with { State = after.WithExtraPlay(move.Seat, ExtraPlay.Optional) };
    }
}
