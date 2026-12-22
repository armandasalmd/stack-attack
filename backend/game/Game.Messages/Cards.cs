using Tapper;

namespace StackAttack.Game.Messages;

// Enums travel as camelCase strings, e.g. "queen" (GameProtocol.Json), and Tapper turns them into unions of those
// strings. The card enums have the same member names as their Game.Rules counterparts; Game.Api maps by name.

/// <summary>Card ranks, low to high.</summary>
[TranspilationSource]
public enum Rank
{
    Two,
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

[TranspilationSource]
public enum Suit
{
    Clubs,
    Diamonds,
    Hearts,
    Spades,
}

[TranspilationSource]
public sealed record Card(Rank Rank, Suit Suit);

/// <summary>Where the cards of a play come from.</summary>
[TranspilationSource]
public enum CardSource
{
    Hand,
    FaceUp,
}
