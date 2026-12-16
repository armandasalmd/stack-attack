using System.Collections.Immutable;

namespace StackAttack.Game.Rules.Tests.Support;

/// <summary>Builds exact positions so each rule can be tested from a known table.</summary>
public static class Given
{
    public static ImmutableList<Card> Pile(string cards) => [.. Many(cards)];

    public static PlayerState Seat(int seat, string hand = "", string faceUp = "", string blind = "", int? place = null) =>
        new(seat, Pile(hand), Pile(faceUp), Pile(blind), SwapConfirmed: true, Place: place);

    /// <summary>A match in the playing phase, seat 1 to move, empty stack and draw pile, Hybrid rules.</summary>
    public static MatchState Playing(params PlayerState[] players) =>
        new(MatchPhase.Playing, [.. players], Stack: [], DrawPile: [], BurnedCount: 0, CurrentSeat: 1, ExtraPlay.None, RuleOptions.Default);

    /// <summary>A match in the swap phase with nobody confirmed yet.</summary>
    public static MatchState Swapping(params PlayerState[] players) =>
        Playing(players) with
        {
            Phase = MatchPhase.Swapping,
            CurrentSeat = null,
            Players = [.. players.Select(p => p with { SwapConfirmed = false })],
        };
}

public static class RulesAssert
{
    public static ApplyResult.Accepted Accepts(this IRules rules, MatchState state, Move move)
    {
        var result = rules.Apply(state, move);
        return result as ApplyResult.Accepted
            ?? throw new Xunit.Sdk.XunitException($"Expected {move} to be accepted, but it was {result}.");
    }

    public static RejectionReason Rejects(this IRules rules, MatchState state, Move move)
    {
        var result = rules.Apply(state, move);
        return result is ApplyResult.Rejected rejected
            ? rejected.Reason
            : throw new Xunit.Sdk.XunitException($"Expected {move} to be rejected, but it was accepted.");
    }

    /// <summary>Applies moves in order, failing on the first rejection; returns the final state.</summary>
    public static MatchState Play(this IRules rules, MatchState state, params Move[] moves) =>
        moves.Aggregate(state, (s, m) => rules.Accepts(s, m).State);

    /// <summary>The legal moves without Forfeit, which is always legal and only adds noise.</summary>
    public static IReadOnlyList<Move> TurnMoves(this IRules rules, MatchState state, int seat) =>
        [.. rules.LegalMoves(state, seat).Where(m => m is not Forfeit)];
}
