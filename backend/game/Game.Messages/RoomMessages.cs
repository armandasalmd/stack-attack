using Tapper;

namespace StackAttack.Game.Messages;

/// <summary>
/// Server to client: the whole room, sent to everyone in it on every change, and to a player who joins or reconnects.
/// </summary>
/// <remarks>
/// Players are shown by seat and name. A Guest ID never appears here: until Stage 3, knowing one is enough to take over
/// that player's connection.
/// </remarks>
/// <param name="YourSeat">The receiver's own seat.</param>
/// <param name="Seats">Every seat in order, starting with seat 1.</param>
[TranspilationSource]
public sealed record RoomState(string RoomCode, int OwnerSeat, int YourSeat, IReadOnlyList<RoomSeat> Seats) : GameMessage
{
    public const string Type = "roomState";
}

/// <param name="IsTaken">Whether a player has the seat.</param>
/// <param name="Name">The player's name, different from the others in the room. Missing for a free seat.</param>
[TranspilationSource]
public sealed record RoomSeat(int Seat, bool IsTaken, bool IsReady, string? Name = null);

/// <summary>Server to client: the answer to an accepted <see cref="LeaveRoom"/>.</summary>
[TranspilationSource]
public sealed record RoomLeft() : GameMessage
{
    public const string Type = "roomLeft";
}
