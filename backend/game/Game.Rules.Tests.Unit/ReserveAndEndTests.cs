using static StackAttack.Game.Rules.Tests.Unit.Support.Given;

namespace StackAttack.Game.Rules.Tests.Unit;

/// <summary>Face-up and blind cards, finishing, places, the loser and forfeiting.</summary>
public class ReserveAndEndTests
{
    private static readonly IRules Rules = RulesFactory.Create(RuleOptions.Default);

    private static PlayCards FaceUp(int seat, string cards) => new(seat, CardSource.FaceUp, Many(cards));

    [Fact]
    public void With_an_empty_hand_and_draw_pile_face_up_cards_are_played_straight_from_the_table()
    {
        var state = Playing(Seat(1, faceUp: "8C 8H JD", blind: "AD"), Seat(2, hand: "KH"));

        var moves = Rules.TurnMoves(state, 1);
        var after = Rules.Accepts(state, FaceUp(1, "8C 8H"));

        Assert.Equal(new HashSet<Intent> { FaceUp(1, "8C"), FaceUp(1, "8H"), FaceUp(1, "8C 8H"), FaceUp(1, "JD") }, moves.ToHashSet());
        Assert.Equal(Many("JD"), after.State.Player(1).FaceUp);
        Assert.Empty(after.State.Player(1).Hand);
    }

    [Fact]
    public void Playing_from_the_hand_with_an_empty_hand_is_rejected()
    {
        var state = Playing(Seat(1, faceUp: "8C", blind: "AD"), Seat(2, hand: "KH"));

        Assert.Equal(RejectionReason.CardNotInHand, Rules.Rejects(state, new PlayCards(1, CardSource.Hand, Many("8C"))));
    }

    [Fact]
    public void A_face_up_card_that_is_too_low_is_not_listed_so_pick_up_is_forced()
    {
        var state = Playing(Seat(1, faceUp: "4C", blind: "AD"), Seat(2, hand: "KH")) with { Stack = Pile("9S") };

        Assert.Equal(RejectionReason.TooLow, Rules.Rejects(state, FaceUp(1, "4C")));
        Assert.Equal([new PickUp(1)], Rules.TurnMoves(state, 1));
    }

    [Fact]
    public void After_picking_up_the_hand_must_be_emptied_before_the_reserve_is_played_again()
    {
        var state = Playing(Seat(1, faceUp: "4C", blind: "AD"), Seat(2, hand: "KH 3H")) with { Stack = Pile("9S") };

        var after = Rules.Play(state, new PickUp(1), new PlayCards(2, CardSource.Hand, Many("3H")));

        Assert.Equal(RejectionReason.MustPlayFromHand, Rules.Rejects(after, FaceUp(1, "4C")));
        Assert.All(Rules.TurnMoves(after, 1).OfType<PlayCards>(), play => Assert.Equal(CardSource.Hand, play.Source));
    }

    [Fact]
    public void Blind_cards_are_flipped_one_at_a_time_once_the_face_up_cards_are_gone()
    {
        var withFaceUp = Playing(Seat(1, faceUp: "8C", blind: "AD KD"), Seat(2, hand: "KH"));
        Assert.Equal(RejectionReason.MustPlayFaceUpFirst, Rules.Rejects(withFaceUp, new FlipBlindCard(1, 0)));

        var blindOnly = Playing(Seat(1, blind: "AD KD"), Seat(2, hand: "KH"));
        Assert.Equal([new FlipBlindCard(1, 0), new FlipBlindCard(1, 1)], Rules.TurnMoves(blindOnly, 1));
        Assert.Equal(RejectionReason.MustFlipBlindCard, Rules.Rejects(blindOnly, FaceUp(1, "AD")));
        Assert.Equal(RejectionReason.NoSuchBlindCard, Rules.Rejects(blindOnly, new FlipBlindCard(1, 2)));
    }

    [Fact]
    public void A_flipped_blind_card_that_is_legal_is_played()
    {
        var state = Playing(Seat(1, blind: "AD KD"), Seat(2, hand: "KH")) with { Stack = Pile("9S") };

        var after = Rules.Accepts(state, new FlipBlindCard(1, 1));

        Assert.Equal(Many("9S KD"), after.State.Stack);
        Assert.Equal(Many("AD"), after.State.Player(1).Blind);
        Assert.Equal(2, after.State.CurrentSeat);
        Assert.Equal([new BlindCardFlipped(1, C("KD")), new CardsPlayed(1, Many("KD"))], after.Events);
    }

    [Fact]
    public void A_flipped_blind_card_that_is_too_low_is_picked_up_with_the_stack()
    {
        var state = Playing(Seat(1, blind: "3D KD"), Seat(2, hand: "KH")) with { Stack = Pile("9S JS") };

        var after = Rules.Accepts(state, new FlipBlindCard(1, 0));

        Assert.Empty(after.State.Stack);
        Assert.Equal(Many("9S JS 3D").ToHashSet(), after.State.Player(1).Hand.ToHashSet());
        Assert.Equal(Many("KD"), after.State.Player(1).Blind);
        Assert.Equal(2, after.State.CurrentSeat);
        Assert.Equal([new BlindCardFlipped(1, C("3D")), new StackPickedUp(1, 3)], after.Events);
    }

    [Fact]
    public void A_flipped_power_card_keeps_its_power()
    {
        var state = Playing(Seat(1, blind: "10D KD"), Seat(2, hand: "KH")) with { Stack = Pile("AS") };

        var after = Rules.Accepts(state, new FlipBlindCard(1, 0)).State;

        Assert.Empty(after.Stack);
        Assert.Equal(ExtraPlay.Required, after.ExtraPlay);
        Assert.Equal([new FlipBlindCard(1, 0)], Rules.TurnMoves(after, 1));
    }

    [Fact]
    public void A_player_with_no_cards_left_finishes_with_the_next_place_and_is_skipped()
    {
        var state = Playing(Seat(1, blind: "KD"), Seat(2, hand: "3H 4H"), Seat(3, hand: "6H 7H"));

        var after = Rules.Accepts(state, new FlipBlindCard(1, 0));

        Assert.Equal(1, after.State.Player(1).Place);
        Assert.Contains(new PlayerFinished(1, 1), after.Events);
        Assert.Equal(2, after.State.CurrentSeat);
        Assert.Equal(MatchPhase.Playing, after.State.Phase);

        // Seat 3 plays, then play skips seat 1 and goes back to seat 2.
        var later = Rules.Play(after.State, new PickUp(2), new PlayCards(3, CardSource.Hand, Many("6H")));
        Assert.Equal(2, later.CurrentSeat);
        Assert.Empty(Rules.LegalMoves(later, 1));
        Assert.Equal(RejectionReason.AlreadyFinished, Rules.Rejects(later, new Forfeit(1)));
    }

    [Fact]
    public void Play_follows_seat_order_and_wraps_round()
    {
        var state = Playing(Seat(1, hand: "3H 9H"), Seat(2, hand: "4H 9C"), Seat(3, hand: "6H 9D"));

        var after = Rules.Play(state,
            new PlayCards(1, CardSource.Hand, Many("3H")),
            new PlayCards(2, CardSource.Hand, Many("4H")),
            new PlayCards(3, CardSource.Hand, Many("6H")));

        Assert.Equal(1, after.CurrentSeat);
    }

    [Fact]
    public void Going_out_with_a_burn_passes_the_turn_on_an_empty_stack()
    {
        var state = Playing(Seat(1, blind: "10D"), Seat(2, hand: "3H"), Seat(3, hand: "4H")) with { Stack = Pile("KS") };

        var after = Rules.Accepts(state, new FlipBlindCard(1, 0)).State;

        Assert.Equal(1, after.Player(1).Place);
        Assert.Equal(2, after.CurrentSeat);
        Assert.Equal(ExtraPlay.None, after.ExtraPlay);
        Assert.Empty(after.Stack);
    }

    [Fact]
    public void The_match_ends_when_one_player_still_holds_cards_and_that_player_is_the_loser()
    {
        var state = Playing(Seat(1, hand: "KD"), Seat(2, hand: "3H 4H"), Seat(3, place: 1));

        var after = Rules.Accepts(state, new PlayCards(1, CardSource.Hand, Many("KD")));

        Assert.Equal(MatchPhase.Finished, after.State.Phase);
        Assert.Equal(2, after.State.Player(1).Place);
        Assert.Equal(3, after.State.Player(2).Place);
        Assert.Equal(2, after.State.Loser);
        Assert.Null(after.State.CurrentSeat);
        Assert.Equal([new CardsPlayed(1, Many("KD")), new PlayerFinished(1, 2), new MatchEnded(2)], after.Events);
    }

    [Fact]
    public void A_finished_match_accepts_no_moves_and_has_no_legal_moves()
    {
        var state = Playing(Seat(1, hand: "KD"), Seat(2, hand: "3H 4H"));
        var over = Rules.Play(state, new PlayCards(1, CardSource.Hand, Many("KD")));

        Assert.Equal(RejectionReason.MatchOver, Rules.Rejects(over, new PickUp(2)));
        Assert.Empty(Rules.LegalMoves(over, 2));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)] // not their turn: forfeit is allowed at any time
    public void A_forfeit_ends_the_match_for_everyone_and_the_forfeiting_player_is_the_loser(int seat)
    {
        var state = Playing(Seat(1, hand: "KD"), Seat(2, hand: "3H"), Seat(3, hand: "4H"));

        var after = Rules.Accepts(state, new Forfeit(seat));

        Assert.Equal(MatchPhase.Finished, after.State.Phase);
        Assert.Equal(seat, after.State.Loser);
        Assert.Equal(3, after.State.Player(seat).Place);
        Assert.Equal([new PlayerForfeited(seat), new MatchEnded(seat)], after.Events);
    }

    [Fact]
    public void A_player_can_forfeit_during_the_swap_phase()
    {
        var state = Swapping(Seat(1, hand: "KD", faceUp: "4D"), Seat(2, hand: "3H", faceUp: "4C"));

        Assert.Equal(1, Rules.Play(state, new Forfeit(1)).Loser);
    }

    [Fact]
    public void An_unknown_seat_is_rejected()
    {
        var state = Playing(Seat(1, hand: "KD"), Seat(2, hand: "3H"));

        Assert.Equal(RejectionReason.UnknownSeat, Rules.Rejects(state, new Forfeit(3)));
        Assert.Empty(Rules.LegalMoves(state, 0));
    }
}
