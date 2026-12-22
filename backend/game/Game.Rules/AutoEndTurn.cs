using StackAttack.Game.Rules.HouseRules;

namespace StackAttack.Game.Rules;

/// <summary>
/// Auto end turn, a fixed rule (not a house rule): after a play the turn ends by itself, and the player
/// draws, unless the play earned an extra play <b>and</b> the player still has a card they can play.
/// So a turn ends when the player picks up, ends an optional extra play, or has played and has nothing
/// more to play. Nobody ever has to press "end turn" just because they are stuck.
/// </summary>
/// <remarks>
/// It is a decorator rather than part of <see cref="HybridRules"/> because it must run after every house
/// rule has decided on an extra play (four or three of a kind), and "can still play" must be asked of
/// the fully decorated rules (with "Allow pairs" off, a pair is not playable). That is why
/// <see cref="RulesFactory"/> always wraps it outermost.
/// </remarks>
internal sealed class AutoEndTurn(IRules inner) : RulesDecorator(inner)
{
    public override ApplyResult Apply(MatchState state, Intent intent)
    {
        var result = base.Apply(state, intent);

        // Only a play (or a played blind card) leaves the turn open; anything else already ended it.
        if (!IsAcceptedPlay(result, out var accepted) || accepted.State.CurrentSeat != intent.Seat)
        {
            return result;
        }

        var after = accepted.State;
        if (after.ExtraPlay != ExtraPlay.None && CanStillPlay(after, intent.Seat))
        {
            return result;
        }

        var events = accepted.Events.ToList();
        return accepted with { State = EndOfTurn.Run(after, intent.Seat, events), Events = events };
    }

    private bool CanStillPlay(MatchState state, int seat) =>
        base.LegalMoves(state, seat).Any(intent => intent is PlayCards or FlipBlindCard);
}
