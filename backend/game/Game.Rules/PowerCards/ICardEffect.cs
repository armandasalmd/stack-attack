namespace StackAttack.Game.Rules.PowerCards;

/// <summary>What happens straight after a card is played.</summary>
internal enum AfterPlay
{
    /// <summary>Nothing: the turn ends.</summary>
    Nothing,

    /// <summary>The same player may play again or end their turn.</summary>
    MayPlayAgain,

    /// <summary>The stack is burned and the same player must play again on the empty stack.</summary>
    Burn,
}

/// <summary>
/// Strategy pattern (ADR 0008): what a rank does when played. The base rules look the effect up by
/// rank in a table and ask it three questions, so a variant with other power cards is just another
/// table, never a change to the base rules.
/// </summary>
internal interface ICardEffect
{
    /// <summary>Can this card go on any top card?</summary>
    bool PlaysOnAnything { get; }

    /// <summary>Can any card go on top of this one?</summary>
    bool AnythingMayFollow { get; }

    AfterPlay After { get; }

    /// <summary>A power card is any card that does something an ordinary card doesn't.</summary>
    bool IsPowerCard => PlaysOnAnything || AnythingMayFollow || After != AfterPlay.Nothing;
}
