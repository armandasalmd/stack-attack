namespace StackAttack.Game.Rules.HouseRules;

/// <summary>
/// "Three of a kind, play again": after a play of three (or more) cards of one rank, the same player
/// may play again or end their turn. The next play must still beat the set; the base rules already
/// handle an optional extra play, so this changes only Apply.
/// </summary>
internal sealed class ThreeOfAKindExtraPlay(IRules inner) : RulesDecorator(inner)
{
    private const int Three = 3;

    public override ApplyResult Apply(MatchState state, Intent intent)
    {
        var result = base.Apply(state, intent);

        if (!IsAcceptedPlay(result, out var accepted)
            || accepted.Events.OfType<CardsPlayed>().Last() is not { Cards.Count: >= Three })
        {
            return result;
        }

        var after = accepted.State;

        // Leave it alone if the player has just gone out (the turn has passed), or already plays again
        // (a 5, or a burn, which makes the extra play required: that's why four of a kind is checked first).
        if (after.CurrentSeat != intent.Seat || after.ExtraPlay != ExtraPlay.None)
        {
            return result;
        }

        return accepted with { State = after.WithExtraPlay(intent.Seat, ExtraPlay.Optional) };
    }
}
