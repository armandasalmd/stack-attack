namespace StackAttack.Game.Rules;

/// <summary>Where the cards of a play come from.</summary>
public enum CardSource
{
    Hand,
    FaceUp,
}

/// <summary>
/// A move a player asks the engine to make (the engine's form of an intent). Every move names the
/// seat that sent it. Mapping <c>Game.Messages</c> intents to moves happens in <c>Game.Api</c>.
/// </summary>
public abstract record Move(int Seat);

/// <summary>Swap phase: exchange one hand card with one of the same player's face-up cards.</summary>
public sealed record SwapCards(int Seat, Card HandCard, Card FaceUpCard) : Move(Seat);

/// <summary>Swap phase: the player is done swapping. Play starts once every seat has confirmed.</summary>
public sealed record ConfirmSwap(int Seat) : Move(Seat);

/// <summary>Play one or more cards of the same rank from the hand or from the face-up cards.</summary>
public sealed record PlayCards(int Seat, CardSource Source, IReadOnlyList<Card> Cards) : Move(Seat)
{
    // Records compare list properties by reference, so two PlayCards with the same cards would not be
    // equal. A play is a set of cards, so compare the cards as a set instead (order doesn't matter).
    public bool Equals(PlayCards? other) =>
        other is not null && Seat == other.Seat && Source == other.Source
        && Cards.Count == other.Cards.Count && Cards.ToHashSet().SetEquals(other.Cards);

    public override int GetHashCode() => HashCode.Combine(Seat, Source, Cards.Count);

    public override string ToString() => $"PlayCards {{ Seat = {Seat}, Source = {Source}, Cards = [{string.Join(", ", Cards)}] }}";
}

/// <summary>
/// Flip one blind card (by position, since the player can't see them). If it can be played it is;
/// otherwise the player picks up the stack together with it.
/// </summary>
public sealed record FlipBlindCard(int Seat, int Index) : Move(Seat);

/// <summary>End the turn instead of taking an optional extra play.</summary>
public sealed record EndTurn(int Seat) : Move(Seat);

/// <summary>Take the whole stack into the hand instead of playing. Ends the turn.</summary>
public sealed record PickUp(int Seat) : Move(Seat);

/// <summary>Quit: the match ends for everyone and this seat is the loser.</summary>
public sealed record Forfeit(int Seat) : Move(Seat);
