namespace StackAttack.Game.Rules;

/// <summary>Why the engine refused an intent. A closed set, so the UI can map each reason to its own copy.</summary>
public enum RejectionReason
{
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

/// <summary>
/// The outcome of <see cref="IRules.Apply"/>: either <see cref="Accepted"/> (new state plus events) or
/// <see cref="Rejected"/> (a reason). Callers use pattern matching:
/// <code>if (result is ApplyResult.Accepted accepted) { ... accepted.State ... }</code>
/// </summary>
public abstract record ApplyResult
{
    // A private constructor closes the hierarchy: only the two nested records can derive from it.
    private ApplyResult() { }

    public sealed record Accepted(MatchState State, IReadOnlyList<MatchEvent> Events) : ApplyResult;

    public sealed record Rejected(RejectionReason Reason) : ApplyResult;
}
