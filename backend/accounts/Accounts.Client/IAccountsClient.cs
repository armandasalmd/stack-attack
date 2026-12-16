namespace StackAttack.Accounts.Client;

/// <summary>Typed client for the accounts service, for other services to call it over HTTP.</summary>
public interface IAccountsClient
{
    /// <summary>Calls <c>GET /healthz</c>; <see langword="true"/> when accounts answers with a success status.</summary>
    Task<bool> IsHealthyAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Calls <c>GET /profiles?ids=</c>: the profiles of the given uids, in no particular order. Unknown uids
    /// are left out. At most <see cref="ProfileLookup.MaxIds"/> uids per call.
    /// </summary>
    /// <exception cref="HttpRequestException">Accounts answered with an error status.</exception>
    Task<IReadOnlyList<ProfileSummary>> GetProfilesAsync(
        IEnumerable<string> uids, CancellationToken cancellationToken = default);
}
