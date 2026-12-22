namespace StackAttack.Game.Rules.Tests.Unit;

/// <summary>
/// Seeded random matches, for every combination of <see cref="RuleOptions"/> (ADR 0008): each must
/// finish with exactly one loser and never lose or duplicate a card.
/// </summary>
public class SimulationTests
{
    private const int MatchesPerCombination = 24;

    [Theory]
    [MemberData(nameof(RandomMatch.CombinationIndexes), MemberType = typeof(RandomMatch))]
    public void Random_matches_always_end_with_one_loser_and_never_lose_or_duplicate_a_card(int combination)
    {
        var rules = RulesFactory.Create(RandomMatch.Combinations[combination]);

        for (var match = 0; match < MatchesPerCombination; match++)
        {
            var end = RandomMatch.Play(rules, seed: 1_000 + match, playerCount: 2 + match % 4, onEveryPosition: AssertAllCardsAccountedFor);

            Assert.Equal(MatchPhase.Finished, end.Phase);
            var loser = Assert.Single(end.Players, p => p.HasCards);
            Assert.Equal(loser.Seat, end.Loser);
            Assert.Equal(end.Players.Count, loser.Place);
            // Everyone got a different place, 1 to n.
            Assert.Equal(Enumerable.Range(1, end.Players.Count), end.Players.Select(p => p.Place!.Value).Order());
        }
    }

    private static void AssertAllCardsAccountedFor(MatchState state)
    {
        var inPlay = state.Players.SelectMany(p => p.Hand.Concat(p.FaceUp).Concat(p.Blind))
            .Concat(state.Stack)
            .Concat(state.DrawPile)
            .ToList();

        Assert.Equal(52, inPlay.Count + state.BurnedCount);
        Assert.Equal(inPlay.Count, inPlay.Distinct().Count());
    }
}
