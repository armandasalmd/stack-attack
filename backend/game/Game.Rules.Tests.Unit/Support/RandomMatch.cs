namespace StackAttack.Game.Rules.Tests.Unit.Support;

/// <summary>Plays whole matches with seeded random players, for the contract and simulation tests.</summary>
public static class RandomMatch
{
    private const int MaxMovesPerMatch = 5_000;

    /// <summary>Every combination of house rules; tests pass an index because xUnit can't show a record per row.</summary>
    public static readonly RuleOptions[] Combinations = [.. AllCombinations()];

    /// <summary>
    /// Every combination of the house rules in RuleOptions (3 × 2 × 2 × 2 × 2 = 48). ADR 0008 asks for
    /// the contract and simulation checks to run over all of them.
    /// </summary>
    public static IEnumerable<RuleOptions> AllCombinations() =>
        from five in Enum.GetValues<FiveRule>()
        from ten in Enum.GetValues<TenRule>()
        from four in new[] { true, false }
        from pairs in new[] { true, false }
        from three in new[] { true, false }
        select new RuleOptions { Five = five, Ten = ten, FourOfAKindBurns = four, AllowPairs = pairs, ThreeOfAKindPlayAgain = three };

    public static TheoryData<int> CombinationIndexes => [.. Enumerable.Range(0, Combinations.Length)];

    /// <summary>
    /// Seeded random players that play a bit like people, so matches finish in a sensible number of
    /// moves: they swap a little, then usually play their lowest legal cards (throwing high cards away
    /// at random makes two players trade the stack back and forth for thousands of moves). Now and then
    /// they make any legal move instead, which includes picking up on purpose. They never forfeit.
    /// Every move they pick must be accepted.
    /// </summary>
    public static MatchState Play(IRules rules, int seed, int playerCount, Action<MatchState> onEveryPosition)
    {
        var random = new Random(seed);
        var state = rules.NewMatch(playerCount, random);

        for (var moves = 0; moves < MaxMovesPerMatch; moves++)
        {
            onEveryPosition(state);
            if (state.Phase == MatchPhase.Finished)
            {
                return state;
            }

            var seat = state.Phase == MatchPhase.Swapping
                ? Pick(random, state.Players.Where(p => !p.SwapConfirmed).ToList()).Seat
                : state.CurrentSeat!.Value;

            var legal = rules.LegalMoves(state, seat).Where(m => m is not Forfeit).ToList();
            var move = random.NextDouble() < 0.1 ? Pick(random, legal) : Sensible(random, legal);

            state = rules.Accepts(state, move).State;
        }

        Assert.Fail($"Match {seed} did not finish within {MaxMovesPerMatch} moves.");
        return state;
    }

    private static Intent Sensible(Random random, List<Intent> legal)
    {
        var plays = legal.OfType<PlayCards>().ToList();
        if (plays.Count == 0)
        {
            // Swapping, flipping a blind card, or picking up when nothing else is legal.
            return Pick(random, legal.Where(m => m is not PickUp).DefaultIfEmpty(legal[0]).ToList());
        }

        // The lowest rank, as many of it as possible.
        var lowest = plays.Min(p => p.Cards[0].Rank);
        return plays.Where(p => p.Cards[0].Rank == lowest).MaxBy(p => p.Cards.Count)!;
    }

    private static T Pick<T>(Random random, IReadOnlyList<T> items) => items[random.Next(items.Count)];
}
