using static StackAttack.Game.Rules.Tests.Unit.Support.Given;

namespace StackAttack.Game.Rules.Tests.Unit;

/// <summary>Ordering, sets, power cards, picking up and ending a turn, under the default (Hybrid) rules.</summary>
public class PlayingTests
{
    private static readonly IRules Rules = RulesFactory.Create(RuleOptions.Default);

    /// <summary>Seat 1 to move holding <paramref name="hand"/> on <paramref name="stack"/>; seat 2 waits.</summary>
    private static MatchState Table(string hand, string stack = "", string draw = "") =>
        Playing(Seat(1, hand: hand, faceUp: "AH", blind: "AD"), Seat(2, hand: "KH KS", faceUp: "AC", blind: "AS")) with
        {
            Stack = Pile(stack),
            DrawPile = Pile(draw),
        };

    private static PlayCards Hand(string cards) => new(1, CardSource.Hand, Many(cards));

    [Theory]
    [InlineData("7H", "", true)] // anything goes on an empty stack
    [InlineData("7H", "6C", true)]
    [InlineData("7H", "7C", true)] // equal is enough
    [InlineData("7H", "8C", false)]
    [InlineData("AH", "KC", true)]
    [InlineData("3H", "AC", false)]
    [InlineData("JH", "9C 4D", true)] // only the top card matters
    public void A_card_must_be_equal_to_or_higher_than_the_top_card(string card, string stack, bool legal)
    {
        var state = Table(hand: card + " 4H", stack: stack);

        Assert.Equal(legal, Rules.TurnMoves(state, 1).Contains(Hand(card)));
        if (!legal)
        {
            Assert.Equal(RejectionReason.TooLow, Rules.Rejects(state, Hand(card)));
        }
    }

    [Fact]
    public void Suits_are_ignored() =>
        Rules.Accepts(Table(hand: "7S 4H", stack: "7H"), Hand("7S"));

    [Fact]
    public void A_played_card_goes_on_top_of_the_stack_and_the_turn_passes()
    {
        var after = Rules.Accepts(Table(hand: "8S 4H", stack: "7H"), Hand("8S"));

        Assert.Equal(Many("7H 8S"), after.State.Stack);
        Assert.Equal(Many("4H"), after.State.Player(1).Hand);
        Assert.Equal(2, after.State.CurrentSeat);
        Assert.Contains(new CardsPlayed(1, Many("8S")), after.Events);
    }

    [Theory]
    [InlineData("8S 8D", "7H")]
    [InlineData("8S 8D 8C", "7H")]
    [InlineData("8S 8D 8C 8H", "7H")]
    public void Several_cards_of_the_same_rank_can_be_played_at_once(string cards, string stack) =>
        Rules.Accepts(Table(hand: cards + " 4H", stack: stack), Hand(cards));

    [Theory]
    [InlineData("6S 6D")]
    [InlineData("6S 6D 6C")] // legacy 2.9 (d): sets are not wild, they must beat the top card
    [InlineData("6S 6D 6C 6H")]
    public void Sets_must_beat_the_top_card_like_any_play(string cards) =>
        Assert.Equal(RejectionReason.TooLow, Rules.Rejects(Table(hand: cards + " 4H", stack: "7H"), Hand(cards)));

    [Fact]
    public void Mixed_ranks_are_rejected() =>
        Assert.Equal(RejectionReason.MixedRanks, Rules.Rejects(Table(hand: "8S 9D"), Hand("8S 9D")));

    [Fact]
    public void A_card_that_is_not_in_hand_is_rejected() =>
        Assert.Equal(RejectionReason.CardNotInHand, Rules.Rejects(Table(hand: "8S 9D"), Hand("QS")));

    [Fact]
    public void Playing_no_cards_or_the_same_card_twice_is_rejected()
    {
        Assert.Equal(RejectionReason.NoCards, Rules.Rejects(Table(hand: "8S 9D"), Hand("")));
        Assert.Equal(RejectionReason.DuplicateCards, Rules.Rejects(Table(hand: "8S 9D"), Hand("8S 8S")));
    }

    [Fact]
    public void Playing_out_of_turn_is_rejected() =>
        Assert.Equal(RejectionReason.NotYourTurn, Rules.Rejects(Table(hand: "8S"), new PlayCards(2, CardSource.Hand, Many("KH"))));

    [Fact]
    public void Face_up_cards_cannot_be_played_while_the_hand_has_cards() =>
        Assert.Equal(RejectionReason.MustPlayFromHand, Rules.Rejects(Table(hand: "8S"), new PlayCards(1, CardSource.FaceUp, Many("AH"))));

    [Fact]
    public void Legal_moves_list_every_playable_card_and_set_and_pick_up()
    {
        var moves = Rules.TurnMoves(Table(hand: "4C 8S 8D", stack: "7H"), 1);

        Assert.Equal(
            new HashSet<Intent> { Hand("8S"), Hand("8D"), Hand("8S 8D"), new PickUp(1) },
            moves.ToHashSet());
    }

    [Fact]
    public void Nobody_else_has_turn_moves_and_everyone_may_forfeit()
    {
        var state = Table(hand: "8S");

        Assert.Equal([new Forfeit(2)], Rules.LegalMoves(state, 2));
        Assert.Contains(new Forfeit(1), Rules.LegalMoves(state, 1));
    }

    // ---- power cards

    [Theory]
    [InlineData("2C", "AH")] // a 2 plays on anything
    [InlineData("5C", "AH")] // a 5 plays on anything
    [InlineData("10C", "AH")] // a 10 plays on anything
    [InlineData("3C", "2H")] // anything plays on a 2
    [InlineData("3C", "5H")] // anything plays on a 5
    public void Power_cards_play_on_anything_and_anything_plays_on_them(string card, string stack) =>
        Rules.Accepts(Table(hand: card + " 4H", stack: stack), Hand(card));

    [Fact]
    public void A_2_ends_the_turn()
    {
        var after = Rules.Accepts(Table(hand: "2C 4H", stack: "9H"), Hand("2C"));

        Assert.Equal(2, after.State.CurrentSeat);
    }

    [Fact]
    public void After_a_5_the_same_player_may_play_again_or_end_the_turn()
    {
        var after = Rules.Accepts(Table(hand: "5C 3H 9D", stack: "KH"), Hand("5C")).State;

        Assert.Equal(1, after.CurrentSeat);
        Assert.Equal(ExtraPlay.Optional, after.ExtraPlay);
        Assert.Contains(new EndTurn(1), Rules.TurnMoves(after, 1));

        var ended = Rules.Accepts(after, new EndTurn(1)).State;
        Assert.Equal(2, ended.CurrentSeat);
        Assert.Equal(ExtraPlay.None, ended.ExtraPlay);
    }

    [Theory]
    [InlineData("")] // legacy 2.9 (b): a 5 on an empty stack, then any card
    [InlineData("KH")]
    public void Any_card_is_allowed_after_a_5(string stack)
    {
        var after = Rules.Play(Table(hand: "5C 3H 9D", stack: stack), Hand("5C"));

        Rules.Accepts(after, Hand("3H"));
    }

    [Fact]
    public void A_pair_is_allowed_after_a_5()
    {
        // Legacy 2.9 (c).
        var after = Rules.Play(Table(hand: "5C 8H 8D"), Hand("5C"));

        Rules.Accepts(after, Hand("8H 8D"));
    }

    [Fact]
    public void A_10_burns_the_stack_and_the_same_player_plays_again_on_the_empty_stack()
    {
        var after = Rules.Accepts(Table(hand: "10C 3H 9D", stack: "7H KS"), Hand("10C"));

        Assert.Empty(after.State.Stack);
        Assert.Equal(3, after.State.BurnedCount);
        Assert.Equal(1, after.State.CurrentSeat);
        Assert.Equal(ExtraPlay.Required, after.State.ExtraPlay);
        Assert.Contains(new StackBurned(1, 3), after.Events);
    }

    [Fact]
    public void After_a_10_a_single_card_is_allowed_and_ending_the_turn_is_not()
    {
        // Legacy 2.9 (a).
        var after = Rules.Play(Table(hand: "10C 3H 9D", stack: "KS"), Hand("10C"));

        Rules.Accepts(after, Hand("3H"));
        Assert.Equal(RejectionReason.NoExtraPlayToEnd, Rules.Rejects(after, new EndTurn(1)));
        Assert.DoesNotContain(Rules.TurnMoves(after, 1), m => m is PickUp or EndTurn);
    }

    [Fact]
    public void Three_of_a_kind_gives_an_optional_extra_play_that_must_still_beat_the_set()
    {
        var after = Rules.Play(Table(hand: "8C 8H 8D 4S 9S"), Hand("8C 8H 8D"));

        Assert.Equal(1, after.CurrentSeat);
        Assert.Equal(ExtraPlay.Optional, after.ExtraPlay);
        Assert.Equal(RejectionReason.TooLow, Rules.Rejects(after, Hand("4S")));
        Rules.Accepts(after, Hand("9S"));
        Rules.Accepts(after, new EndTurn(1));
    }

    [Fact]
    public void Four_of_a_kind_in_one_play_burns_the_stack()
    {
        var after = Rules.Accepts(Table(hand: "8C 8H 8D 8S 4S", stack: "7H"), Hand("8C 8H 8D 8S"));

        Assert.Empty(after.State.Stack);
        Assert.Equal(5, after.State.BurnedCount);
        Assert.Equal(ExtraPlay.Required, after.State.ExtraPlay);
        Assert.Equal(1, after.State.CurrentSeat);
    }

    [Fact]
    public void Four_of_a_kind_burns_across_turns_and_the_player_who_completed_it_plays_again()
    {
        // Legacy 2.9 (e): seat 2 put two 7s down, seat 1 completes the four.
        var state = Table(hand: "7C 7D 4S", stack: "6H 7H 7S");

        var after = Rules.Accepts(state, Hand("7C 7D"));

        Assert.Empty(after.State.Stack);
        Assert.Equal(1, after.State.CurrentSeat);
        Assert.Equal(ExtraPlay.Required, after.State.ExtraPlay);
        Assert.Contains(new StackBurned(1, 5), after.Events);
    }

    // ---- pick up

    [Fact]
    public void A_player_may_pick_up_the_stack_even_when_they_could_play()
    {
        // Legacy 2.9 (f): picking up on purpose is allowed.
        var after = Rules.Accepts(Table(hand: "KC 4D", stack: "7H 9S"), new PickUp(1));

        Assert.Empty(after.State.Stack);
        Assert.Equal(Many("KC 4D 7H 9S").ToHashSet(), after.State.Player(1).Hand.ToHashSet());
        Assert.Equal(2, after.State.CurrentSeat);
        Assert.Contains(new StackPickedUp(1, 2), after.Events);
    }

    [Fact]
    public void Picking_up_is_not_allowed_during_an_extra_play()
    {
        // After a 5 the player may play again or end the turn, but not pick up the cards they just played.
        var afterFive = Rules.Play(Table(hand: "5C 3H 9D", stack: "KH"), Hand("5C"));

        Assert.Equal(RejectionReason.CannotPickUpDuringExtraPlay, Rules.Rejects(afterFive, new PickUp(1)));
        Assert.DoesNotContain(new PickUp(1), Rules.TurnMoves(afterFive, 1));
        Assert.Contains(new EndTurn(1), Rules.TurnMoves(afterFive, 1));
    }

    [Fact]
    public void With_no_legal_play_pick_up_is_the_only_move() =>
        Assert.Equal([new PickUp(1)], Rules.TurnMoves(Table(hand: "3C 4D", stack: "QH"), 1));

    [Fact]
    public void Nobody_may_pass_on_an_empty_stack()
    {
        var state = Table(hand: "3C 4D");

        Assert.Equal(RejectionReason.CannotPassOnEmptyStack, Rules.Rejects(state, new PickUp(1)));
        Assert.Equal(RejectionReason.NoExtraPlayToEnd, Rules.Rejects(state, new EndTurn(1)));
        Assert.DoesNotContain(Rules.TurnMoves(state, 1), m => m is PickUp or EndTurn);
    }

    // ---- drawing

    [Fact]
    public void A_player_draws_back_up_to_3_cards_from_the_top_of_the_draw_pile()
    {
        var after = Rules.Accepts(Table(hand: "8C 8H 4D", draw: "JC QC KC"), Hand("8C 8H"));

        Assert.Equal(Many("4D JC QC").ToHashSet(), after.State.Player(1).Hand.ToHashSet());
        Assert.Equal(Many("KC"), after.State.DrawPile);
        Assert.Contains(new CardsDrawn(1, 2), after.Events);
    }

    [Fact]
    public void Drawing_stops_when_the_draw_pile_runs_out()
    {
        var after = Rules.Accepts(Table(hand: "8C 8H 4D", draw: "JC"), Hand("8C 8H"));

        Assert.Equal(2, after.State.Player(1).Hand.Count);
        Assert.Empty(after.State.DrawPile);
    }

    [Fact]
    public void A_hand_bigger_than_3_draws_nothing()
    {
        var after = Rules.Accepts(Table(hand: "8C 4D 4H 4S 6C", draw: "JC"), Hand("8C"));

        Assert.Equal(Many("JC"), after.State.DrawPile);
    }

    [Fact]
    public void Drawing_waits_for_the_end_of_the_turn_so_drawn_cards_cannot_be_played_in_it()
    {
        var afterFive = Rules.Accepts(Table(hand: "5C 3H 9D", draw: "JC QC KC"), Hand("5C"));

        Assert.Equal(Many("3H 9D"), afterFive.State.Player(1).Hand);
        Assert.Equal(3, afterFive.State.DrawPile.Count);
        Assert.DoesNotContain(afterFive.Events, e => e is CardsDrawn);

        var ended = Rules.Accepts(afterFive.State, new EndTurn(1));

        Assert.Equal(Many("3H 9D JC"), ended.State.Player(1).Hand);
        Assert.Equal([new CardsDrawn(1, 1)], ended.Events);
    }

    [Fact]
    public void Picking_up_ends_the_turn_and_draws_if_the_hand_is_still_short()
    {
        var after = Rules.Accepts(Table(hand: "4D", stack: "QH", draw: "JC QC"), new PickUp(1));

        Assert.Equal(3, after.State.Player(1).Hand.Count);
        Assert.Equal([new StackPickedUp(1, 1), new CardsDrawn(1, 1)], after.Events);
    }

    // ---- auto end turn

    [Fact]
    public void An_extra_play_with_nothing_left_to_play_ends_the_turn_automatically()
    {
        // The triple earns an optional extra play, but the 4 can't beat it.
        var after = Rules.Accepts(Table(hand: "8C 8H 8D 4S", draw: "JC QC KC"), Hand("8C 8H 8D"));

        Assert.Equal(2, after.State.CurrentSeat);
        Assert.Equal(ExtraPlay.None, after.State.ExtraPlay);
        Assert.Equal(Many("4S JC QC").ToHashSet(), after.State.Player(1).Hand.ToHashSet());
    }

    [Fact]
    public void A_5_played_as_the_last_card_in_hand_ends_the_turn_and_the_player_draws()
    {
        var after = Rules.Accepts(Table(hand: "5C", draw: "JC QC KC"), Hand("5C"));

        Assert.Equal(2, after.State.CurrentSeat);
        Assert.Equal(Many("JC QC KC"), after.State.Player(1).Hand);
    }

    [Fact]
    public void A_10_that_empties_the_hand_while_cards_are_left_to_draw_ends_the_turn()
    {
        // The burn earns a required extra play, but the hand is empty and the reserve may only be
        // played once the draw pile is empty too: nothing is playable, so the turn ends and the player draws.
        var after = Rules.Accepts(Table(hand: "10C", stack: "KS", draw: "JC QC KC 4H"), Hand("10C"));

        Assert.Empty(after.State.Stack);
        Assert.Equal(2, after.State.CurrentSeat);
        Assert.Equal(Many("JC QC KC"), after.State.Player(1).Hand);
        Assert.Equal(Many("4H"), after.State.DrawPile);
    }

    [Fact]
    public void A_10_that_empties_the_hand_with_no_draw_pile_continues_from_the_face_up_cards()
    {
        var after = Rules.Accepts(Table(hand: "10C", stack: "KS"), Hand("10C")).State;

        Assert.Equal(1, after.CurrentSeat);
        Assert.Equal(ExtraPlay.Required, after.ExtraPlay);
        Assert.Equal([new PlayCards(1, CardSource.FaceUp, Many("AH"))], Rules.TurnMoves(after, 1));
    }
}
