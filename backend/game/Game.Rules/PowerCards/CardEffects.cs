namespace StackAttack.Game.Rules.PowerCards;

/// <summary>Beats lower ranks only. Every rank without an entry in the table behaves like this.</summary>
internal sealed class OrdinaryCard : ICardEffect
{
    public static readonly OrdinaryCard Instance = new();

    public bool PlaysOnAnything => false;
    public bool AnythingMayFollow => false;
    public AfterPlay After => AfterPlay.Nothing;
}

/// <summary>Plays on anything and anything may follow it: the 2, a "Wild" 5 or a "Wild" 10.</summary>
internal sealed class WildCard : ICardEffect
{
    public static readonly WildCard Instance = new();

    public bool PlaysOnAnything => true;
    public bool AnythingMayFollow => true;
    public AfterPlay After => AfterPlay.Nothing;
}

/// <summary>Wild, and the same player may play again: the Hybrid 5.</summary>
internal sealed class WildPlayAgainCard : ICardEffect
{
    public static readonly WildPlayAgainCard Instance = new();

    public bool PlaysOnAnything => true;
    public bool AnythingMayFollow => true;
    public AfterPlay After => AfterPlay.MayPlayAgain;
}

/// <summary>Wild, and it burns the stack: the Hybrid 10.</summary>
internal sealed class WildBurnCard : ICardEffect
{
    public static readonly WildBurnCard Instance = new();

    public bool PlaysOnAnything => true;
    public bool AnythingMayFollow => true;
    public AfterPlay After => AfterPlay.Burn;
}

/// <summary>Builds the rank → effect table for a set of house rules.</summary>
internal static class PowerCardTable
{
    public static IReadOnlyDictionary<Rank, ICardEffect> For(RuleOptions options) => new Dictionary<Rank, ICardEffect>
    {
        // The 2 is a fixed rule (docs/house-rules.md): it always resets the stack.
        [Rank.Two] = WildCard.Instance,
        [Rank.Five] = options.Five switch
        {
            FiveRule.Ordinary => OrdinaryCard.Instance,
            FiveRule.Wild => WildCard.Instance,
            FiveRule.WildPlayAgain => WildPlayAgainCard.Instance,
            _ => throw new ArgumentOutOfRangeException(nameof(options), options.Five, "Unknown 5 rule."),
        },
        [Rank.Ten] = options.Ten switch
        {
            TenRule.Wild => WildCard.Instance,
            TenRule.WildBurns => WildBurnCard.Instance,
            _ => throw new ArgumentOutOfRangeException(nameof(options), options.Ten, "Unknown 10 rule."),
        },
    };
}
