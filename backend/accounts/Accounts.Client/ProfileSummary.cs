namespace StackAttack.Accounts.Client;

/// <summary>
/// The public face of a player: what other services and the web app show next to a uid.
/// Returned by the batch lookup <c>GET /profiles?ids=</c>.
/// </summary>
/// <param name="Uid">Firebase uid, the key every service stores instead of a profile.</param>
/// <param name="DisplayName">Name shown in lobbies, matches and leaderboards.</param>
/// <param name="AvatarUrl">Absolute URL of the avatar image, or <see langword="null"/> for the default avatar.</param>
public sealed record ProfileSummary(string Uid, string DisplayName, string? AvatarUrl);
