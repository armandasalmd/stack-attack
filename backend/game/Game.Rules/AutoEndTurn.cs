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
    public override ApplyResult Apply(MatchState state, Move move)
    {
        var result = base.Apply(state, move);

        // Only a play (or a played blind card) leaves the turn open; anything else already ended it.
        if (result is not ApplyResult.Accepted accepted
            || accepted.State.Phase != MatchPhase.Playing
            || accepted.State.CurrentSeat != move.Seat
            || !accepted.Events.OfType<CardsPlayed>().Any())
        {
            return result;
        }

        var after = accepted.State;
        if (after.ExtraPlay != ExtraPlay.None && CanStillPlay(after, move.Seat))
        {
            return result;
        }

        var events = accepted.Events.ToList();
        return accepted with { State = Turn.End(after, move.Seat, events), Events = events };
    }

    private bool CanStillPlay(MatchState state, int seat) =>
        base.LegalMoves(state, seat).Any(move => move is PlayCards or FlipBlindCard);
}
