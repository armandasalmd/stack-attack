using StackAttack.Game.Rules;

// Game.Messages and Game.Rules use the same names (Card, PlayCards, ...) for the wire type and the engine type. Here
// the plain name is always the engine's and Messages.X is the wire's.
namespace StackAttack.Game.Api.Matches;

/// <summary>Translates between the wire messages and the rules engine, which don't know each other (ADR 0006).</summary>
public static class MessageMapper
{
    /// <summary>The engine's version of a match intent.</summary>
    /// <param name="seat">The sender's seat, looked up by the server.</param>
    /// <exception cref="ArgumentException">Not an intent for a match.</exception>
    public static Intent ToRules(Messages.Intent intent, int seat) => intent switch
    {
        Messages.SwapCards swap => new SwapCards(seat, ToRules(swap.HandCard), ToRules(swap.FaceUpCard)),
        Messages.ConfirmSwap => new ConfirmSwap(seat),
        Messages.PlayCards play => new PlayCards(seat, SameName<CardSource>(play.Source), [.. play.Cards.Select(ToRules)]),
        Messages.FlipBlindCard flip => new FlipBlindCard(seat, flip.Index),
        Messages.EndTurn => new EndTurn(seat),
        Messages.PickUp => new PickUp(seat),
        Messages.Forfeit => new Forfeit(seat),
        _ => throw new ArgumentException($"{intent.GetType().Name} is not a match intent.", nameof(intent)),
    };

    /// <summary>The room as the player in <paramref name="seat"/> sees it.</summary>
    public static Messages.RoomState ToRoomState(RoomSnapshot room, int seat) => new(
        room.Code,
        room.OwnerSeat,
        YourSeat: seat,
        [.. room.Seats.Select((player, i) => new Messages.RoomSeat(
            i + 1, player is not null, room.ReadySeats.Contains(i + 1), player is null ? null : room.Names[i + 1]))]);

    /// <summary>The match as the player in <paramref name="seat"/> sees it.</summary>
    /// <remarks>Built from <see cref="PlayerView"/>, which leaves out every hidden card.</remarks>
    public static Messages.MatchView ToMatchView(
        MatchState match,
        int seat,
        IReadOnlyDictionary<int, string> names,
        IReadOnlyList<Intent> legalMoves,
        IReadOnlyList<MatchEvent> events)
    {
        var view = PlayerView.For(match, seat);
        return new Messages.MatchView(
            YourSeat: seat,
            SameName<Messages.MatchPhase>(view.Phase),
            ToMessages(view.Hand),
            [.. view.Seats.Select(s => new Messages.SeatView(
                s.Seat, names[s.Seat], s.HandCount, ToMessages(s.FaceUp), s.BlindCount, s.SwapConfirmed, s.Place))],
            ToMessages(view.Stack),
            view.DrawPileCount,
            view.BurnedCount,
            SameName<Messages.ExtraPlay>(view.ExtraPlay),
            ToLegalMoves(legalMoves),
            [.. events.Select(ToMessage)],
            view.CurrentSeat);
    }

    /// <summary>The result of a finished match.</summary>
    public static Messages.MatchFinished ToMatchFinished(MatchState match) => new(
        [.. match.Players.Select(p => new Messages.PlayerPlace(p.Seat, p.Place))],
        match.Loser ?? throw new ArgumentException("The match has not finished.", nameof(match)));

    /// <summary>The wire's version of any refusal: <see cref="RejectionReason"/>, <see cref="JoinRefusal"/> and so on.</summary>
    public static Messages.RejectionReason ToReason(Enum refusal) => SameName<Messages.RejectionReason>(refusal);

    private static Messages.LegalMoves ToLegalMoves(IReadOnlyList<Intent> moves) => new(
        [.. moves.OfType<SwapCards>().Select(m => new Messages.LegalSwap(ToMessage(m.HandCard), ToMessage(m.FaceUpCard)))],
        CanConfirmSwap: moves.Any(m => m is ConfirmSwap),
        [.. moves.OfType<PlayCards>().Select(m => new Messages.LegalPlay(SameName<Messages.CardSource>(m.Source), ToMessages(m.Cards)))],
        [.. moves.OfType<FlipBlindCard>().Select(m => m.Index)],
        CanEndTurn: moves.Any(m => m is EndTurn),
        CanPickUp: moves.Any(m => m is PickUp),
        CanForfeit: moves.Any(m => m is Forfeit));

    private static Messages.MatchEvent ToMessage(MatchEvent matchEvent) => matchEvent switch
    {
        PlayStarted e => new Messages.PlayStarted(e.FirstSeat),
        // The other card is in the player's hand now, so it stays out of the message.
        CardsSwapped e => new Messages.CardsSwapped(e.Seat, NewFaceUpCard: ToMessage(e.HandCard)),
        SwapConfirmed e => new Messages.SwapConfirmed(e.Seat),
        BlindCardFlipped e => new Messages.BlindCardFlipped(e.Seat, ToMessage(e.Card)),
        CardsPlayed e => new Messages.CardsPlayed(e.Seat, ToMessages(e.Cards)),
        StackBurned e => new Messages.StackBurned(e.Seat, e.Count),
        StackPickedUp e => new Messages.StackPickedUp(e.Seat, e.Count),
        CardsDrawn e => new Messages.CardsDrawn(e.Seat, e.Count),
        PlayerFinished e => new Messages.PlayerFinished(e.Seat, e.Place),
        PlayerForfeited e => new Messages.PlayerForfeited(e.Seat),
        MatchEnded e => new Messages.MatchEnded(e.Loser),
        _ => throw new ArgumentException($"Unknown event type {matchEvent.GetType().Name}.", nameof(matchEvent)),
    };

    private static Card ToRules(Messages.Card card) => new(SameName<Rank>(card.Rank), SameName<Suit>(card.Suit));

    private static Messages.Card ToMessage(Card card) =>
        new(SameName<Messages.Rank>(card.Rank), SameName<Messages.Suit>(card.Suit));

    private static IReadOnlyList<Messages.Card> ToMessages(IEnumerable<Card> cards) => [.. cards.Select(ToMessage)];

    // The enums on both sides have the same member names (checked by MessageMapperTests), but not the same numbers.
    private static T SameName<T>(Enum value) where T : struct, Enum => Enum.Parse<T>(value.ToString());
}
