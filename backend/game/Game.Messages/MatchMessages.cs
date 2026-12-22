using System.Text.Json.Serialization;
using Tapper;

namespace StackAttack.Game.Messages;

// Optional values come last with a default of null, and are left out of the JSON when they are null.

/// <summary>
/// Server to client: the whole match as one player may see it. Sent to every player after each accepted intent, and to
/// a player who reconnects. It replaces the previous view completely.
/// </summary>
/// <remarks>Hidden cards (other hands, all blind cards, the draw pile) appear only as counts.</remarks>
/// <param name="YourSeat">The receiver's own seat.</param>
/// <param name="Hand">The receiver's hand.</param>
/// <param name="Seats">Every seat in order, starting with seat 1.</param>
/// <param name="Stack">Bottom card first; the last one is the top card.</param>
/// <param name="LegalMoves">What the receiver may do now.</param>
/// <param name="Events">What the last intent caused, in order, for animations. Empty on the first view and after reconnecting.</param>
/// <param name="CurrentSeat">Whose turn it is. Missing in the swap phase and when the match has finished.</param>
[TranspilationSource]
public sealed record MatchView(
    int YourSeat,
    MatchPhase Phase,
    IReadOnlyList<Card> Hand,
    IReadOnlyList<SeatView> Seats,
    IReadOnlyList<Card> Stack,
    int DrawPileCount,
    int BurnedCount,
    ExtraPlay ExtraPlay,
    LegalMoves LegalMoves,
    IReadOnlyList<MatchEvent> Events,
    int? CurrentSeat = null) : GameMessage
{
    public const string Type = "matchView";
}

[TranspilationSource]
public enum MatchPhase
{
    Swapping,
    Playing,
    Finished,
}

/// <summary>Whether the current player is in the middle of an extra play.</summary>
[TranspilationSource]
public enum ExtraPlay
{
    None,

    /// <summary>They may play again or end their turn.</summary>
    Optional,

    /// <summary>They must play again.</summary>
    Required,
}

/// <summary>What everyone may know about one seat.</summary>
/// <param name="Name">As in the room. It stays here when the player leaves after the match.</param>
/// <param name="SwapConfirmed">Whether they are done with the swap phase.</param>
/// <param name="Place">Set once they have finished; 1 is the first player out.</param>
[TranspilationSource]
public sealed record SeatView(
    int Seat, string Name, int HandCount, IReadOnlyList<Card> FaceUp, int BlindCount, bool SwapConfirmed, int? Place = null);

/// <summary>Everything the receiver may do now. The client offers these and nothing else.</summary>
/// <param name="Swaps">Every allowed <see cref="SwapCards"/>.</param>
/// <param name="Plays">Every allowed <see cref="PlayCards"/>, with each set of cards that can go together.</param>
/// <param name="BlindCardIndexes">Every allowed <see cref="FlipBlindCard.Index"/>.</param>
[TranspilationSource]
public sealed record LegalMoves(
    IReadOnlyList<LegalSwap> Swaps,
    bool CanConfirmSwap,
    IReadOnlyList<LegalPlay> Plays,
    IReadOnlyList<int> BlindCardIndexes,
    bool CanEndTurn,
    bool CanPickUp,
    bool CanForfeit);

[TranspilationSource]
public sealed record LegalSwap(Card HandCard, Card FaceUpCard);

[TranspilationSource]
public sealed record LegalPlay(CardSource Source, IReadOnlyList<Card> Cards);

/// <summary>Server to client: the match is over. Follows the last <see cref="MatchView"/>.</summary>
/// <param name="Places">Every player, in seat order.</param>
[TranspilationSource]
public sealed record MatchFinished(IReadOnlyList<PlayerPlace> Places, int LoserSeat) : GameMessage
{
    public const string Type = "matchFinished";
}

/// <param name="Place">
/// 1 is the first player out; the loser has the last place. Missing for a player who still held cards when someone
/// else forfeited.
/// </param>
[TranspilationSource]
public sealed record PlayerPlace(int Seat, int? Place = null);

// ---------------------------------------------------------------- events in a match view

/// <summary>
/// One thing that happened in the match. Like a message it has a "type", the record name in camelCase, which
/// <c>protocol.ts</c> maps by hand.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(PlayStarted), "playStarted")]
[JsonDerivedType(typeof(CardsSwapped), "cardsSwapped")]
[JsonDerivedType(typeof(SwapConfirmed), "swapConfirmed")]
[JsonDerivedType(typeof(BlindCardFlipped), "blindCardFlipped")]
[JsonDerivedType(typeof(CardsPlayed), "cardsPlayed")]
[JsonDerivedType(typeof(StackBurned), "stackBurned")]
[JsonDerivedType(typeof(StackPickedUp), "stackPickedUp")]
[JsonDerivedType(typeof(CardsDrawn), "cardsDrawn")]
[JsonDerivedType(typeof(PlayerFinished), "playerFinished")]
[JsonDerivedType(typeof(PlayerForfeited), "playerForfeited")]
[JsonDerivedType(typeof(MatchEnded), "matchEnded")]
[TranspilationSource]
public abstract record MatchEvent;

/// <summary>Everyone confirmed the swap phase.</summary>
[TranspilationSource]
public sealed record PlayStarted(int FirstSeat) : MatchEvent;

/// <param name="NewFaceUpCard">The card now on the table. The one taken into the hand is not named: it is hidden now.</param>
[TranspilationSource]
public sealed record CardsSwapped(int Seat, Card NewFaceUpCard) : MatchEvent;

[TranspilationSource]
public sealed record SwapConfirmed(int Seat) : MatchEvent;

/// <summary>
/// A blind card was turned over for everyone to see. <see cref="CardsPlayed"/> or, if it couldn't be played,
/// <see cref="StackPickedUp"/> follows.
/// </summary>
[TranspilationSource]
public sealed record BlindCardFlipped(int Seat, Card Card) : MatchEvent;

[TranspilationSource]
public sealed record CardsPlayed(int Seat, IReadOnlyList<Card> Cards) : MatchEvent;

[TranspilationSource]
public sealed record StackBurned(int Seat, int Count) : MatchEvent;

[TranspilationSource]
public sealed record StackPickedUp(int Seat, int Count) : MatchEvent;

[TranspilationSource]
public sealed record CardsDrawn(int Seat, int Count) : MatchEvent;

[TranspilationSource]
public sealed record PlayerFinished(int Seat, int Place) : MatchEvent;

[TranspilationSource]
public sealed record PlayerForfeited(int Seat) : MatchEvent;

[TranspilationSource]
public sealed record MatchEnded(int LoserSeat) : MatchEvent;
