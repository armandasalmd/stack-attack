using System.Security.Cryptography;

namespace StackAttack.Game.Api.Matches;

/// <summary>Makes room codes. An interface so a test can force two rooms to get the same code.</summary>
public interface IRoomCodeGenerator
{
    string Next();
}

/// <summary>Random codes that are easy to read out and type.</summary>
public sealed class RoomCodeGenerator : IRoomCodeGenerator
{
    public const int Length = 6;

    /// <summary>No lookalikes: no 0 or O, and no 1, I or L.</summary>
    public const string Alphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";

    // Cryptographic randomness, because knowing a code is all it takes to get into a room.
    public string Next() => RandomNumberGenerator.GetString(Alphabet, Length);
}
