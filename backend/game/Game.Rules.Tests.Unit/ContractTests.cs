namespace StackAttack.Game.Rules.Tests.Unit;

/// <summary>
/// The contract between LegalMoves and Apply (ADR 0008), for every combination of
/// <see cref="RuleOptions"/>: at every position of seeded random matches, every move listed as legal
/// for any seat is accepted. This is what lets the UI offer only listed moves.
/// </summary>
public class ContractTests
{
    private const int MatchesPerCombination = 6;

    [Theory]
    [MemberData(nameof(RandomMatch.CombinationIndexes), MemberType = typeof(RandomMatch))]
    public void Every_legal_move_is_accepted_by_apply(int combination)
    {
        var options = RandomMatch.Combinations[combination];
        var rules = RulesFactory.Create(options);

        for (var match = 0; match < MatchesPerCombination; match++)
        {
            RandomMatch.Play(rules, seed: match, playerCount: 2 + match % 4, onEveryPosition: state =>
            {
                foreach (var player in state.Players)
                {
                    foreach (var move in rules.LegalMoves(state, player.Seat))
                    {
                        if (rules.Apply(state, move) is ApplyResult.Rejected rejected)
                        {
                            Assert.Fail($"{options}: {move} was listed as legal but rejected with {rejected.Reason}.");
                        }
                    }
                }
            });
        }
    }
}
