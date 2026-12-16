namespace StackAttack.Game.Rules;

/// <summary>What the 5 does (house rule "5" in docs/house-rules.md).</summary>
public enum FiveRule
{
    /// <summary>A normal card between 4 and 6.</summary>
    Ordinary,

    /// <summary>Plays on anything, and anything may follow it.</summary>
    Wild,

    /// <summary>As <see cref="Wild"/>, and the same player may play again (or end their turn).</summary>
    WildPlayAgain,
}

/// <summary>What the 10 does (house rule "10" in docs/house-rules.md).</summary>
public enum TenRule
{
    /// <summary>Plays on anything, and anything may follow it.</summary>
    Wild,

    /// <summary>As <see cref="Wild"/>, and it burns the stack; the same player plays again.</summary>
    WildBurns,
}

/// <summary>
/// The house rules a match is played with (ADR 0008). Immutable: a match freezes its options when it
/// starts. The defaults are the Hybrid rule set (ADR 0007), so <see cref="Default"/> is Hybrid.
/// Change one rule with a <c>with</c> expression: <c>RuleOptions.Default with { AllowPairs = false }</c>.
/// </summary>
public sealed record RuleOptions
{
    /// <summary>Hybrid: every house rule at its default.</summary>
    public static RuleOptions Default { get; } = new();

    public FiveRule Five { get; init; } = FiveRule.WildPlayAgain;

    public TenRule Ten { get; init; } = TenRule.WildBurns;

    /// <summary>Four cards of one rank on top of the stack burn it, even across turns.</summary>
    public bool FourOfAKindBurns { get; init; } = true;

    /// <summary>Off: a pair may only be played on an empty stack (legacy Luggage).</summary>
    public bool AllowPairs { get; init; } = true;

    /// <summary>After playing three of a kind the same player may play again (or end their turn).</summary>
    public bool ThreeOfAKindPlayAgain { get; init; } = true;

    /// <summary>
    /// Every combination of the options above (3 × 2 × 2 × 2 × 2 = 48). Tests run the contract and
    /// simulation checks over all of them, as ADR 0008 asks.
    /// </summary>
    public static IEnumerable<RuleOptions> AllCombinations() =>
        from five in Enum.GetValues<FiveRule>()
        from ten in Enum.GetValues<TenRule>()
        from four in new[] { true, false }
        from pairs in new[] { true, false }
        from three in new[] { true, false }
        select new RuleOptions { Five = five, Ten = ten, FourOfAKindBurns = four, AllowPairs = pairs, ThreeOfAKindPlayAgain = three };
}
