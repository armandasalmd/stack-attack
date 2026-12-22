namespace StackAttack.Game.Rules.Tests.Unit;

public class DealTests
{
    private static readonly IRules Rules = RulesFactory.Create(RuleOptions.Default);

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void Each_player_gets_3_blind_3_face_up_and_a_hand_of_3_and_the_rest_is_the_draw_pile(int playerCount)
    {
        var state = Rules.NewMatch(playerCount, new Random(1));

        Assert.Equal(playerCount, state.Players.Count);
        Assert.All(state.Players, p =>
        {
            Assert.Equal(3, p.Blind.Count);
            Assert.Equal(3, p.FaceUp.Count);
            Assert.Equal(3, p.Hand.Count);
        });
        Assert.Equal(52 - 9 * playerCount, state.DrawPile.Count);
        Assert.Empty(state.Stack);
        Assert.Equal(0, state.BurnedCount);
    }

    [Fact]
    public void Seats_are_numbered_from_1_in_order()
    {
        var state = Rules.NewMatch(4, new Random(1));

        Assert.Equal([1, 2, 3, 4], state.Players.Select(p => p.Seat));
    }

    [Fact]
    public void The_deal_uses_every_card_of_a_standard_deck_exactly_once()
    {
        var state = Rules.NewMatch(5, new Random(7));

        var all = state.Players.SelectMany(p => p.Hand.Concat(p.FaceUp).Concat(p.Blind)).Concat(state.DrawPile).ToList();
        var standard = Enum.GetValues<Rank>().SelectMany(r => Enum.GetValues<Suit>().Select(s => new Card(r, s)));

        Assert.Equal(52, all.Count);
        Assert.Equal(standard.ToHashSet(), all.ToHashSet());
    }

    [Fact]
    public void The_same_seed_deals_the_same_cards_and_different_seeds_deal_differently()
    {
        static IEnumerable<Card> Order(int seed) =>
            Rules.NewMatch(2, new Random(seed)).Players.SelectMany(p => p.Hand.Concat(p.FaceUp).Concat(p.Blind));

        Assert.Equal(Order(42), Order(42));
        Assert.NotEqual(Order(42), Order(43));
    }

    [Fact]
    public void A_new_match_starts_in_the_swap_phase_with_nobody_to_move_and_the_options_frozen()
    {
        var options = RuleOptions.Default with { AllowPairs = false };

        var state = RulesFactory.Create(options).NewMatch(3, new Random(1));

        Assert.Equal(MatchPhase.Swapping, state.Phase);
        Assert.Null(state.CurrentSeat);
        Assert.Equal(options, state.Options);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(6)]
    public void A_match_needs_2_to_5_players(int playerCount) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Rules.NewMatch(playerCount, new Random(1)));

    [Fact]
    public void The_shuffle_is_unbiased_enough_that_every_card_can_be_first()
    {
        // Fisher-Yates gives every permutation equal odds; a cheap smoke check is that over many seeds
        // every one of the 52 cards shows up as seat 1's first blind card.
        var firsts = Enumerable.Range(0, 2000).Select(seed => Rules.NewMatch(2, new Random(seed)).Players[0].Blind[0]).ToHashSet();

        Assert.Equal(52, firsts.Count);
    }
}
