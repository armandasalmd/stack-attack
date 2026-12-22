using static StackAttack.Game.Rules.Tests.Unit.Support.Given;

namespace StackAttack.Game.Rules.Tests.Unit;

public class SwapPhaseTests
{
    private static readonly IRules Rules = RulesFactory.Create(RuleOptions.Default);

    private static MatchState TwoPlayers() => Swapping(
        Seat(1, hand: "3H 9C KD", faceUp: "4S 8D AH", blind: "2C 2D 2H"),
        Seat(2, hand: "6H 7C JD", faceUp: "4D 8S AC", blind: "3C 3D 3S"));

    [Fact]
    public void A_player_can_swap_a_hand_card_with_one_of_their_face_up_cards()
    {
        var after = Rules.Accepts(TwoPlayers(), new SwapCards(1, C("3H"), C("AH")));

        Assert.Contains(C("AH"), after.State.Player(1).Hand);
        Assert.DoesNotContain(C("3H"), after.State.Player(1).Hand);
        Assert.Contains(C("3H"), after.State.Player(1).FaceUp);
        Assert.DoesNotContain(C("AH"), after.State.Player(1).FaceUp);
        Assert.Contains(new CardsSwapped(1, C("3H"), C("AH")), after.Events);
    }

    [Fact]
    public void Swapping_another_players_face_up_card_is_rejected() =>
        Assert.Equal(RejectionReason.CardNotFaceUp, Rules.Rejects(TwoPlayers(), new SwapCards(1, C("3H"), C("AC"))));

    [Fact]
    public void Swapping_a_card_not_in_hand_is_rejected() =>
        Assert.Equal(RejectionReason.CardNotInHand, Rules.Rejects(TwoPlayers(), new SwapCards(1, C("6H"), C("AH"))));

    [Fact]
    public void Swap_moves_are_listed_for_every_hand_and_face_up_pair_plus_confirm()
    {
        var moves = Rules.TurnMoves(TwoPlayers(), 1);

        Assert.Equal(10, moves.Count);
        Assert.Contains(new SwapCards(1, C("9C"), C("8D")), moves);
        Assert.Contains(new ConfirmSwap(1), moves);
    }

    [Fact]
    public void Play_starts_only_when_every_seat_has_confirmed()
    {
        var oneConfirmed = Rules.Play(TwoPlayers(), new ConfirmSwap(1));
        Assert.Equal(MatchPhase.Swapping, oneConfirmed.Phase);
        Assert.Null(oneConfirmed.CurrentSeat);

        var both = Rules.Accepts(oneConfirmed, new ConfirmSwap(2));
        Assert.Equal(MatchPhase.Playing, both.State.Phase);
        Assert.Contains(both.Events, e => e is PlayStarted);
    }

    [Fact]
    public void A_confirmed_player_can_no_longer_swap()
    {
        var state = Rules.Play(TwoPlayers(), new ConfirmSwap(1));

        Assert.Equal(RejectionReason.AlreadyConfirmed, Rules.Rejects(state, new SwapCards(1, C("3H"), C("AH"))));
        Assert.Empty(Rules.TurnMoves(state, 1));
    }

    [Fact]
    public void Playing_cards_during_the_swap_phase_is_rejected() =>
        Assert.Equal(RejectionReason.WrongPhase, Rules.Rejects(TwoPlayers(), new PlayCards(1, CardSource.Hand, Many("3H"))));

    [Theory]
    // The lowest non-power card in hand starts. 2, 5 and 10 are power cards in Hybrid.
    [InlineData("3H 9C KD", "6H 7C JD", 1)]
    [InlineData("8H 9C KD", "6H 7C JD", 2)]
    [InlineData("2H 5C 9D", "10H 7C JD", 2)] // seat 1's 2 and 5 don't count
    [InlineData("4H 9C KD", "4S 7C JD", 1)] // tie: lower seat
    [InlineData("2H 5C 10D", "2S 5H 10S", 1)] // nobody holds a non-power card: lower seat
    public void The_player_with_the_lowest_non_power_card_in_hand_starts(string hand1, string hand2, int first)
    {
        var state = Swapping(Seat(1, hand: hand1, faceUp: "AS AD AH"), Seat(2, hand: hand2, faceUp: "KS KC KH"));

        var after = Rules.Play(state, new ConfirmSwap(1), new ConfirmSwap(2));

        Assert.Equal(first, after.CurrentSeat);
        Assert.Empty(after.Stack);
    }

    [Fact]
    public void With_an_ordinary_5_the_5_counts_as_the_lowest_card()
    {
        var options = RuleOptions.Default with { Five = FiveRule.Ordinary };
        var rules = RulesFactory.Create(options);
        var state = Swapping(Seat(1, hand: "6H 9C KD", faceUp: "AS AD AH"), Seat(2, hand: "5H 7C JD", faceUp: "KS KC KH")) with { Options = options };

        Assert.Equal(2, rules.Play(state, new ConfirmSwap(1), new ConfirmSwap(2)).CurrentSeat);
    }

    [Fact]
    public void The_first_player_is_chosen_from_hands_after_swapping()
    {
        // Seat 2 holds the 3 at the deal, but swaps it onto the table.
        var state = Swapping(Seat(1, hand: "4H 9C KD", faceUp: "AS AD AH"), Seat(2, hand: "3H 7C JD", faceUp: "KS KC QH"));

        var after = Rules.Play(state, new SwapCards(2, C("3H"), C("QH")), new ConfirmSwap(1), new ConfirmSwap(2));

        Assert.Equal(1, after.CurrentSeat);
    }
}
