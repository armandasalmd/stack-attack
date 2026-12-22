namespace StackAttack.Game.Rules;

/// <summary>
/// Ending a <b>Turn</b>, shared by the base rules (picking up, ending an extra play) and
/// <see cref="AutoEndTurn"/> (after a play), so the end of a turn means the same thing everywhere.
/// </summary>
internal static class EndOfTurn
{
    /// <summary>The hand is refilled to this many cards at the end of a turn.</summary>
    private const int RefillHandTo = 3;

    /// <summary>
    /// The player draws back up to 3 cards while the draw pile lasts, then the turn passes. Drawing only
    /// happens here, at the end of the turn, so a newly drawn card can never be played in the same turn.
    /// </summary>
    public static MatchState Run(MatchState state, int seat, List<MatchEvent> events) =>
        PassToNext(Draw(state, seat, events), seat);

    /// <summary>The turn goes to the next seat, in seat order and wrapping round, that has not finished.</summary>
    public static MatchState PassToNext(MatchState state, int seat)
    {
        var next = seat;
        do
        {
            next = next % state.Players.Count + 1;
        }
        while (state.Player(next).IsFinished);

        return state with { CurrentSeat = next, ExtraPlay = ExtraPlay.None };
    }

    private static MatchState Draw(MatchState state, int seat, List<MatchEvent> events)
    {
        var player = state.Player(seat);
        var count = Math.Min(RefillHandTo - player.Hand.Count, state.DrawPile.Count);
        if (count <= 0)
        {
            return state;
        }

        events.Add(new CardsDrawn(seat, count));
        var drawn = state.DrawPile.GetRange(0, count); // index 0 is the top of the draw pile
        return state.WithPlayer(player with { Hand = player.Hand.AddRange(drawn) }) with
        {
            DrawPile = state.DrawPile.RemoveRange(0, count),
        };
    }
}
