namespace StackAttack.Game.Api.Matches;

/// <summary>Why a player could not take a seat.</summary>
public enum JoinRefusal
{
    UnknownCode,
    RoomFull,
    MatchStarted,
    AlreadyInAnotherRoom,
}

/// <summary>The outcome of creating or joining a room: <see cref="Joined"/> or <see cref="Refused"/>.</summary>
public abstract record JoinResult
{
    // Closes the hierarchy, as in ApplyResult: only the two nested records can derive from it.
    private JoinResult() { }

    public sealed record Joined(Room Room, int Seat) : JoinResult;

    public sealed record Refused(JoinRefusal Reason) : JoinResult;
}

public enum LeaveResult
{
    Left,
    NotInRoom,

    /// <summary>Leaving a running match is a forfeit, which is an intent for the rules engine.</summary>
    MatchRunning,
}

public enum SetReadyResult
{
    Done,
    NotInRoom,

    /// <summary>The room's match has started, or is already over: there is nothing left to be ready for.</summary>
    MatchStarted,
}
