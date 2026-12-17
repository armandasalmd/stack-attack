using System.Collections.Immutable;

namespace StackAttack.Game.Rules;

public enum MatchPhase
{
    /// <summary>Before the first turn: players may swap hand cards with their face-up cards.</summary>
    Swapping,

    /// <summary>Turns are being played.</summary>
    Playing,

    /// <summary>The match has a loser and accepts no more moves.</summary>
    Finished,
}

/// <summary>Whether the current player is in the middle of an extra play.</summary>
public enum ExtraPlay
{
    /// <summary>An ordinary turn: play, or pick up the stack.</summary>
    None,

    /// <summary>The player may play again or end their turn (after a 5, or three of a kind).</summary>
    Optional,

    /// <summary>The stack was just burned: the player must play again on the empty stack.</summary>
    Required,
}

/// <summary>
/// One seat's cards. <see cref="Place"/> is set when the player finishes (1 = first out); the loser
/// gets the last place.
/// </summary>
public sealed record PlayerState(
    int Seat,
    ImmutableList<Card> Hand,
    ImmutableList<Card> FaceUp,
    ImmutableList<Card> Blind,
    bool SwapConfirmed = false,
    int? Place = null)
{
    /// <summary>True once a player has no cards left anywhere (or got a place when the match ended).</summary>
    public bool IsFinished => Place is not null;

    public bool HasCards => !Hand.IsEmpty || !FaceUp.IsEmpty || !Blind.IsEmpty;

    /// <summary>The hand or the face-up cards: the two places a play can come from.</summary>
    internal ImmutableList<Card> Cards(CardSource source) => source == CardSource.Hand ? Hand : FaceUp;

    /// <summary>A copy with <paramref name="cards"/> taken out of the hand or the face-up cards.</summary>
    internal PlayerState Without(CardSource source, IEnumerable<Card> cards) =>
        source == CardSource.Hand ? this with { Hand = Hand.RemoveRange(cards) } : this with { FaceUp = FaceUp.RemoveRange(cards) };
}

/// <summary>
/// The authoritative state of one match. Immutable: every intent produces a new state (with
/// <c>with</c> expressions), so the match actor can keep or throw away a state safely.
/// </summary>
/// <param name="Players">Seats in order; <c>Players[i].Seat == i + 1</c>.</param>
/// <param name="Stack">The cards played in the middle, bottom first; the top card is the last one.</param>
/// <param name="CurrentSeat">Whose turn it is; null in the swap phase and once the match is finished.</param>
/// <param name="Loser">The seat of the loser once the match is finished.</param>
/// <param name="Options">The house rules, frozen when the match was dealt.</param>
public sealed record MatchState(
    MatchPhase Phase,
    ImmutableList<PlayerState> Players,
    ImmutableList<Card> Stack,
    ImmutableList<Card> DrawPile,
    int BurnedCount,
    int? CurrentSeat,
    ExtraPlay ExtraPlay,
    RuleOptions Options,
    int? Loser = null)
{
    public PlayerState Player(int seat) => Players[seat - 1];

    /// <summary>A copy with one seat's state replaced.</summary>
    internal MatchState WithPlayer(PlayerState player) => this with { Players = Players.SetItem(player.Seat - 1, player) };

    internal bool HasSeat(int seat) => seat >= 1 && seat <= Players.Count;

    /// <summary>The stack leaves the match. Decorators and the base rules share this one definition.</summary>
    internal MatchState WithStackBurned() => this with { BurnedCount = BurnedCount + Stack.Count, Stack = [] };

    /// <summary>The given seat (the one that just played) is to play again.</summary>
    internal MatchState WithExtraPlay(int seat, ExtraPlay extraPlay) => this with { CurrentSeat = seat, ExtraPlay = extraPlay };
}
