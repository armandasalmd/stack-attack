using StackAttack.Game.Rules.HouseRules;
using StackAttack.Game.Rules.PowerCards;

namespace StackAttack.Game.Rules;

/// <summary>
/// Factory pattern (ADR 0008): the one place that turns <see cref="RuleOptions"/> into an engine, and
/// the only place that decides the order of the house-rule decorators.
/// </summary>
public static class RulesFactory
{
    /// <summary>
    /// Builds the engine. With every house rule on, a call to <c>Apply</c> runs like this:
    /// <code>
    /// PairsOnlyOnEmptyStack.Apply      (outermost: only when Allow pairs is off)
    ///   ThreeOfAKindExtraPlay.Apply
    ///     FourOfAKindBurn.Apply
    ///       HybridRules.Apply          (base rules, with the power-card table)
    ///     ← four of a kind looks at the result first and may burn the stack
    ///   ← then three of a kind may add an optional extra play (never over a burn's required one)
    /// ← then a pair on a non-empty stack is refused
    /// </code>
    /// Decorators that change a result after the base rules run innermost-first, so FourOfAKindBurn is
    /// wrapped before ThreeOfAKindExtraPlay: four of a kind is checked before three of a kind.
    /// </summary>
    public static IRules Create(RuleOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        // Strategy: the power-card table picks what the 5 and the 10 do.
        IRules rules = new HybridRules(options, PowerCardTable.For(options));

        // Decorators, innermost first. Keep this order; it is behaviour (see the summary above).
        if (options.FourOfAKindBurns)
        {
            rules = new FourOfAKindBurn(rules);
        }
        if (options.ThreeOfAKindPlayAgain)
        {
            rules = new ThreeOfAKindExtraPlay(rules);
        }
        if (!options.AllowPairs)
        {
            rules = new PairsOnlyOnEmptyStack(rules);
        }

        return rules;
    }
}
