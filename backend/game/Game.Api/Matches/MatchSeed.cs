using System.Security.Cryptography;

namespace StackAttack.Game.Api.Matches;

/// <summary>Makes the seed a match is dealt from. An interface so a test can choose the cards.</summary>
public interface IMatchSeedGenerator
{
    int Next();
}

public sealed class MatchSeedGenerator : IMatchSeedGenerator
{
    // Cryptographic randomness, so nobody can guess the seed of a match, and with it every hidden card.
    public int Next() => RandomNumberGenerator.GetInt32(int.MaxValue);
}
