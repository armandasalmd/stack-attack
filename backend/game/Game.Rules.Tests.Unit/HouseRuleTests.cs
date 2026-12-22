using static StackAttack.Game.Rules.Tests.Unit.Support.Given;

namespace StackAttack.Game.Rules.Tests.Unit;

/// <summary>
/// The "House rules" group of docs/house-rules.md, switched away from the Hybrid defaults.
/// The defaults themselves are covered in <see cref="PlayingTests"/>.
/// </summary>
public class HouseRuleTests
{
    private static MatchState Table(RuleOptions options, string hand, string stack = "") =>
        Playing(Seat(1, hand: hand, faceUp: "AH", blind: "AD"), Seat(2, hand: "KH KS", faceUp: "AC", blind: "AS")) with
        {
            Stack = Pile(stack),
            Options = options,
        };

    private static PlayCards Hand(string cards) => new(1, CardSource.Hand, Many(cards));

    [Fact]
    public void Default_options_are_Hybrid()
    {
        var hybrid = new RuleOptions
        {
            Five = FiveRule.WildPlayAgain,
            Ten = TenRule.WildBurns,
            FourOfAKindBurns = true,
            AllowPairs = true,
            ThreeOfAKindPlayAgain = true,
        };

        Assert.Equal(hybrid, RuleOptions.Default);
    }

    [Fact]
    public void The_simulations_cover_every_distinct_combination_of_house_rules()
    {
        // Choices of each option multiplied together: FiveRule × TenRule × three on/off rules (48 today).
        var expected = Enum.GetValues<FiveRule>().Length * Enum.GetValues<TenRule>().Length * 2 * 2 * 2;

        Assert.Equal(expected, RandomMatch.Combinations.Distinct().Count());
    }

    [Fact]
    public void An_engine_refuses_a_match_dealt_with_other_options()
    {
        var match = RulesFactory.Create(RuleOptions.Default).NewMatch(2, new Random(1));
        var other = RulesFactory.Create(RuleOptions.Default with { AllowPairs = false });

        Assert.Throws<ArgumentException>(() => other.LegalMoves(match, 1));
        Assert.Throws<ArgumentException>(() => other.Apply(match, new ConfirmSwap(1)));
    }

    // ---- the 5

    [Theory]
    [InlineData("5C", "4H", true)]
    [InlineData("5C", "6H", false)]
    public void An_ordinary_5_is_a_normal_card_between_4_and_6(string card, string stack, bool legal)
    {
        var options = RuleOptions.Default with { Five = FiveRule.Ordinary };
        var rules = RulesFactory.Create(options);
        var state = Table(options, hand: card + " 3D", stack: stack);

        Assert.Equal(legal, rules.Apply(state, Hand(card)) is ApplyResult.Accepted);
    }

    [Fact]
    public void Only_a_5_or_higher_goes_on_an_ordinary_5()
    {
        var options = RuleOptions.Default with { Five = FiveRule.Ordinary };
        var rules = RulesFactory.Create(options);

        Assert.Equal(RejectionReason.TooLow, rules.Rejects(Table(options, hand: "4D", stack: "5C"), Hand("4D")));
    }

    [Fact]
    public void A_wild_5_plays_on_anything_but_ends_the_turn()
    {
        var options = RuleOptions.Default with { Five = FiveRule.Wild };
        var rules = RulesFactory.Create(options);

        var after = rules.Play(Table(options, hand: "5C 3D", stack: "KH"), Hand("5C"));

        Assert.Equal(2, after.CurrentSeat);
        Assert.Equal(ExtraPlay.None, after.ExtraPlay);
        rules.Accepts(after, new PlayCards(2, CardSource.Hand, Many("KH"))); // and anything may follow it
    }

    // ---- the 10

    [Fact]
    public void A_wild_10_plays_on_anything_without_burning_and_ends_the_turn()
    {
        var options = RuleOptions.Default with { Ten = TenRule.Wild };
        var rules = RulesFactory.Create(options);

        var after = rules.Play(Table(options, hand: "10C 3D", stack: "KH"), Hand("10C"));

        Assert.Equal(Many("KH 10C"), after.Stack);
        Assert.Equal(2, after.CurrentSeat);
    }

    [Fact]
    public void With_a_wild_10_four_of_a_kind_is_the_only_burn()
    {
        var options = RuleOptions.Default with { Ten = TenRule.Wild };
        var rules = RulesFactory.Create(options);

        var after = rules.Play(Table(options, hand: "10C 10D 3D", stack: "10H 10S"), Hand("10C 10D"));

        Assert.Empty(after.Stack);
        Assert.Equal(ExtraPlay.Required, after.ExtraPlay);
    }

    // ---- four of a kind

    [Fact]
    public void With_four_of_a_kind_burns_off_four_on_top_do_not_burn()
    {
        var options = RuleOptions.Default with { FourOfAKindBurns = false, ThreeOfAKindPlayAgain = false };
        var rules = RulesFactory.Create(options);

        var after = rules.Play(Table(options, hand: "7C 7D 4S", stack: "7H 7S"), Hand("7C 7D"));

        Assert.Equal(4, after.Stack.Count);
        Assert.Equal(2, after.CurrentSeat);
    }

    [Fact]
    public void Four_of_a_kind_is_checked_before_three_of_a_kind()
    {
        // Four 8s in one play are also "three of a kind"; the burn must win, so the extra play is required.
        var rules = RulesFactory.Create(RuleOptions.Default);

        var after = rules.Play(Table(RuleOptions.Default, hand: "8C 8H 8D 8S 4S"), Hand("8C 8H 8D 8S"));

        Assert.Equal(ExtraPlay.Required, after.ExtraPlay);
        Assert.Empty(after.Stack);
    }

    // ---- allow pairs

    [Fact]
    public void With_pairs_off_a_pair_is_allowed_on_an_empty_stack()
    {
        var options = RuleOptions.Default with { AllowPairs = false };

        RulesFactory.Create(options).Accepts(Table(options, hand: "8C 8H 4S"), Hand("8C 8H"));
    }

    [Fact]
    public void With_pairs_off_a_pair_on_a_stack_is_rejected_and_not_listed()
    {
        var options = RuleOptions.Default with { AllowPairs = false };
        var rules = RulesFactory.Create(options);
        var state = Table(options, hand: "8C 8H 4S", stack: "7D");

        Assert.Equal(RejectionReason.PairsOnlyOnEmptyStack, rules.Rejects(state, Hand("8C 8H")));
        Assert.DoesNotContain(Hand("8C 8H"), rules.TurnMoves(state, 1));
        Assert.Contains(Hand("8C"), rules.TurnMoves(state, 1));
    }

    [Fact]
    public void With_pairs_off_a_pair_is_blocked_even_after_a_wild_5()
    {
        // Not a contradiction of legacy bug 2.9 (c) ("a pair is allowed after a 5"): that holds under the
        // default rules (PlayingTests). Allow pairs: Off deliberately blocks it (docs/house-rules.md).
        var options = RuleOptions.Default with { AllowPairs = false };
        var rules = RulesFactory.Create(options);

        var after = rules.Play(Table(options, hand: "5C 8C 8H 4S"), Hand("5C"));

        Assert.Equal(RejectionReason.PairsOnlyOnEmptyStack, rules.Rejects(after, Hand("8C 8H")));
    }

    [Theory]
    [InlineData("8C 8H 8D")]
    [InlineData("8C 8H 8D 8S")]
    public void With_pairs_off_triples_and_quads_are_still_allowed(string cards)
    {
        var options = RuleOptions.Default with { AllowPairs = false };

        RulesFactory.Create(options).Accepts(Table(options, hand: cards + " 4S", stack: "7D"), Hand(cards));
    }

    [Fact]
    public void With_pairs_off_the_reason_for_a_bad_pair_is_still_the_real_problem()
    {
        var options = RuleOptions.Default with { AllowPairs = false };
        var rules = RulesFactory.Create(options);

        Assert.Equal(RejectionReason.TooLow, rules.Rejects(Table(options, hand: "6C 6H", stack: "7D"), Hand("6C 6H")));
    }

    // ---- three of a kind

    [Fact]
    public void With_three_of_a_kind_off_a_triple_ends_the_turn()
    {
        var options = RuleOptions.Default with { ThreeOfAKindPlayAgain = false };
        var rules = RulesFactory.Create(options);

        var after = rules.Play(Table(options, hand: "8C 8H 8D 4S"), Hand("8C 8H 8D"));

        Assert.Equal(2, after.CurrentSeat);
    }

    [Fact]
    public void With_four_of_a_kind_burns_off_a_quad_counts_as_three_of_a_kind()
    {
        var options = RuleOptions.Default with { FourOfAKindBurns = false };
        var rules = RulesFactory.Create(options);

        var after = rules.Play(Table(options, hand: "8C 8H 8D 8S 9S"), Hand("8C 8H 8D 8S"));

        Assert.Equal(4, after.Stack.Count);
        Assert.Equal(ExtraPlay.Optional, after.ExtraPlay);
        Assert.Equal(1, after.CurrentSeat);
    }

    [Fact]
    public void A_triple_of_5s_still_gives_one_optional_extra_play()
    {
        var rules = RulesFactory.Create(RuleOptions.Default);

        var after = rules.Play(Table(RuleOptions.Default, hand: "5C 5H 5D 4S"), Hand("5C 5H 5D"));

        Assert.Equal(ExtraPlay.Optional, after.ExtraPlay);
        Assert.Equal(1, after.CurrentSeat);
    }
}
