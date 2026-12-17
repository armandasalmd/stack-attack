namespace StackAttack.Game.Rules;

/// <summary>
/// What happened as a result of an intent, in order. The game service turns these into messages for
/// clients (and must hide private details, e.g. which cards were drawn, using the player view).
/// </summary>
public abstract record MatchEvent;

/// <summary>Every seat confirmed the swap phase; <paramref name="FirstSeat"/> takes the first turn.</summary>
public sealed record PlayStarted(int FirstSeat) : MatchEvent;

public sealed record CardsSwapped(int Seat, Card HandCard, Card FaceUpCard) : MatchEvent;

public sealed record SwapConfirmed(int Seat) : MatchEvent;

/// <summary>A blind card was turned over. A <see cref="CardsPlayed"/> or <see cref="StackPickedUp"/> follows.</summary>
public sealed record BlindCardFlipped(int Seat, Card Card) : MatchEvent;

public sealed record CardsPlayed(int Seat, IReadOnlyList<Card> Cards) : MatchEvent
{
    // Records compare list properties by reference; compare the cards themselves instead.
    public bool Equals(CardsPlayed? other) => other is not null && Seat == other.Seat && Cards.SequenceEqual(other.Cards);

    public override int GetHashCode() => HashCode.Combine(Seat, Cards.Count);

    public override string ToString() => $"CardsPlayed {{ Seat = {Seat}, Cards = [{string.Join(", ", Cards)}] }}";
}

/// <summary>The stack left the match; <paramref name="Count"/> cards were burned.</summary>
public sealed record StackBurned(int Seat, int Count) : MatchEvent;

public sealed record StackPickedUp(int Seat, int Count) : MatchEvent;

/// <summary>The player drew <paramref name="Count"/> cards from the draw pile.</summary>
public sealed record CardsDrawn(int Seat, int Count) : MatchEvent;

public sealed record PlayerFinished(int Seat, int Place) : MatchEvent;

public sealed record PlayerForfeited(int Seat) : MatchEvent;

public sealed record MatchEnded(int Loser) : MatchEvent;
