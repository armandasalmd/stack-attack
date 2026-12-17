namespace StackAttack.Game.Rules;

/// <summary>Card ranks, low to high. The numeric values make "equal or higher" a plain comparison.</summary>
public enum Rank
{
    Two = 2,
    Three,
    Four,
    Five,
    Six,
    Seven,
    Eight,
    Nine,
    Ten,
    Jack,
    Queen,
    King,
    Ace,
}

/// <summary>Suits never affect play; they only make the 52 cards distinct.</summary>
public enum Suit
{
    Clubs,
    Diamonds,
    Hearts,
    Spades,
}

/// <summary>One playing card. A record, so two cards with the same rank and suit are equal.</summary>
public sealed record Card(Rank Rank, Suit Suit)
{
    public override string ToString() => $"{Rank} of {Suit}";
}
