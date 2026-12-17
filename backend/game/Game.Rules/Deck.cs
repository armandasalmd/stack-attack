namespace StackAttack.Game.Rules;

/// <summary>Builds and shuffles the deck. The <see cref="Random"/> is injected so a seed replays a match.</summary>
public static class Deck
{
    /// <summary>The 52 cards of a standard deck, in a fixed order (unshuffled).</summary>
    public static IReadOnlyList<Card> Standard() =>
        [.. Enum.GetValues<Rank>().SelectMany(rank => Enum.GetValues<Suit>().Select(suit => new Card(rank, suit)))];

    /// <summary>
    /// A shuffled copy of <paramref name="cards"/> using Fisher-Yates: walk from the end and swap each
    /// position with a random position at or before it. Every order is equally likely, unlike the
    /// legacy "sort by random key" shuffle, which was biased.
    /// </summary>
    public static IReadOnlyList<Card> Shuffle(IReadOnlyList<Card> cards, Random random)
    {
        var copy = cards.ToArray();
        for (var i = copy.Length - 1; i > 0; i--)
        {
            var j = random.Next(i + 1); // 0..i inclusive
            (copy[i], copy[j]) = (copy[j], copy[i]);
        }
        return copy;
    }
}
