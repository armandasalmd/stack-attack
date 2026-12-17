using StackAttack.Game.Messages;

namespace StackAttack.Game.Api.Sockets;

/// <summary>Who is on the other end of a connection, as decided by an <see cref="IPlayerIdentifier"/>.</summary>
/// <param name="PlayerId">Stable id of the player: the Guest ID in Stages 1–2, the Firebase uid from Stage 3.</param>
public sealed record PlayerIdentity(string PlayerId);

/// <summary>Turns a client's <see cref="Identify"/> message into a player, or rejects it.</summary>
/// <remarks>
/// The seam where Stage 3 swaps Guest IDs for Firebase token verification without touching the socket code.
/// </remarks>
public interface IPlayerIdentifier
{
    /// <returns>The player, or <c>null</c> to reject the connection (closed with 1008).</returns>
    ValueTask<PlayerIdentity?> IdentifyAsync(Identify identify, CancellationToken cancellationToken);
}

/// <summary>Stages 1–2: accepts any Guest ID that is a UUID, as the web app's <c>crypto.randomUUID()</c> makes.</summary>
public sealed class GuestPlayerIdentifier : IPlayerIdentifier
{
    public ValueTask<PlayerIdentity?> IdentifyAsync(Identify identify, CancellationToken cancellationToken)
    {
        // "D" is the 8-4-4-4-12 form. Re-formatting the parsed Guid lower-cases it, so the same id in another
        // case is still the same player.
        var player = Guid.TryParseExact(identify.GuestId, "D", out var guestId)
            ? new PlayerIdentity(guestId.ToString("D"))
            : null;
        return ValueTask.FromResult(player);
    }
}
