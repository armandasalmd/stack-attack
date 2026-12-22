namespace StackAttack.Game.Rules.Tests.Unit.Support;

/// <summary>
/// Short card notation for tests only ("7H", "10D", "QS", "AC"). The engine itself has no string
/// encoding of cards; this just keeps test tables readable.
/// </summary>
public static class Cards
{
    public static Card C(string text)
    {
        var rankText = text[..^1];
        var rank = rankText switch
        {
            "J" => Rank.Jack,
            "Q" => Rank.Queen,
            "K" => Rank.King,
            "A" => Rank.Ace,
            _ => (Rank)int.Parse(rankText),
        };
        var suit = text[^1] switch
        {
            'C' => Suit.Clubs,
            'D' => Suit.Diamonds,
            'H' => Suit.Hearts,
            'S' => Suit.Spades,
            var s => throw new ArgumentException($"Unknown suit '{s}'."),
        };
        return new Card(rank, suit);
    }

    /// <summary>Space-separated cards, e.g. "7H 7S 10D". Empty string gives no cards.</summary>
    public static Card[] Many(string text) =>
        text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(C).ToArray();
}
