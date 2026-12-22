using Tapper;

namespace StackAttack.Game.Messages;

/// <summary>
/// Client to server: base of everything a player asks for. The server either does it, which the sender sees in the
/// next <see cref="RoomState"/>, <see cref="RoomLeft"/> or <see cref="MatchView"/>, or answers with an
/// <see cref="IntentRejected"/>.
/// </summary>
/// <remarks>Intents never name a seat: the server knows who is sending.</remarks>
/// <param name="RequestId">Made up by the client, and repeated in the <see cref="IntentRejected"/>.</param>
[TranspilationSource]
public abstract record Intent(string RequestId) : GameMessage;

// ---------------------------------------------------------------- rooms

/// <summary>Opens a room with the sender in seat 1, as its owner.</summary>
/// <param name="PlayerCount">How many seats the room has, 2 to 5. The match needs all of them taken.</param>
[TranspilationSource]
public sealed record CreateRoom(string RequestId, int PlayerCount) : Intent(RequestId)
{
    public const string Type = "createRoom";
}

/// <summary>Takes the lowest free seat. Joining the room the player is already in succeeds.</summary>
/// <param name="RoomCode">Not case-sensitive.</param>
[TranspilationSource]
public sealed record JoinRoom(string RequestId, string RoomCode) : Intent(RequestId)
{
    public const string Type = "joinRoom";
}

/// <summary>Leaves the room; answered with <see cref="RoomLeft"/>. Refused during a match: forfeit first.</summary>
[TranspilationSource]
public sealed record LeaveRoom(string RequestId) : Intent(RequestId)
{
    public const string Type = "leaveRoom";
}

/// <summary>Says whether the sender is ready. The match starts once the room is full and everyone is ready.</summary>
[TranspilationSource]
public sealed record SetReady(string RequestId, bool IsReady) : Intent(RequestId)
{
    public const string Type = "setReady";
}

// ---------------------------------------------------------------- the match

/// <summary>Swap phase: exchanges a hand card with one of the sender's own face-up cards.</summary>
[TranspilationSource]
public sealed record SwapCards(string RequestId, Card HandCard, Card FaceUpCard) : Intent(RequestId)
{
    public const string Type = "swapCards";
}

/// <summary>Swap phase: the sender is done swapping. The first turn starts once everyone is.</summary>
[TranspilationSource]
public sealed record ConfirmSwap(string RequestId) : Intent(RequestId)
{
    public const string Type = "confirmSwap";
}

/// <summary>Plays one or more cards of the same rank.</summary>
[TranspilationSource]
public sealed record PlayCards(string RequestId, CardSource Source, IReadOnlyList<Card> Cards) : Intent(RequestId)
{
    public const string Type = "playCards";
}

/// <summary>Turns over one of the sender's blind cards, and plays it if possible.</summary>
/// <param name="Index">Which one, from 0; see <see cref="LegalMoves.BlindCardIndexes"/>.</param>
[TranspilationSource]
public sealed record FlipBlindCard(string RequestId, int Index) : Intent(RequestId)
{
    public const string Type = "flipBlindCard";
}

/// <summary>Ends the turn instead of taking an optional extra play.</summary>
[TranspilationSource]
public sealed record EndTurn(string RequestId) : Intent(RequestId)
{
    public const string Type = "endTurn";
}

/// <summary>Takes the whole stack into the hand instead of playing.</summary>
[TranspilationSource]
public sealed record PickUp(string RequestId) : Intent(RequestId)
{
    public const string Type = "pickUp";
}

/// <summary>Quits: the match ends for everyone and the sender is the loser.</summary>
[TranspilationSource]
public sealed record Forfeit(string RequestId) : Intent(RequestId)
{
    public const string Type = "forfeit";
}

// ---------------------------------------------------------------- the answer to a refused intent

/// <summary>Server to client, to the sender only: the intent was refused and nothing changed.</summary>
/// <param name="RequestId">The <see cref="Intent.RequestId"/> of the refused intent.</param>
[TranspilationSource]
public sealed record IntentRejected(string RequestId, RejectionReason Reason) : GameMessage
{
    public const string Type = "intentRejected";
}

/// <summary>Why an intent was refused. A closed set, so the UI can have a text for each.</summary>
[TranspilationSource]
public enum RejectionReason
{
    // Rooms
    InvalidPlayerCount,
    UnknownCode,
    RoomFull,
    MatchStarted,
    AlreadyInAnotherRoom,
    NotInRoom,
    MatchRunning,
    MatchNotStarted,

    // The match: the same names as in Game.Rules
    MatchOver,
    WrongPhase,
    UnknownSeat,
    NotYourTurn,
    AlreadyFinished,
    AlreadyConfirmed,
    NoCards,
    DuplicateCards,
    MixedRanks,
    CardNotInHand,
    CardNotFaceUp,
    MustPlayFromHand,
    MustPlayFaceUpFirst,
    MustFlipBlindCard,
    NoSuchBlindCard,
    TooLow,
    PairsOnlyOnEmptyStack,
    CannotPassOnEmptyStack,
    CannotPickUpDuringExtraPlay,
    NoExtraPlayToEnd,
}
