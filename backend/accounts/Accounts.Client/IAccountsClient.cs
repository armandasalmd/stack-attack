namespace StackAttack.Accounts.Client;

/// <summary>Typed client for the accounts service, for other services to call it over HTTP.</summary>
/// <remarks>
/// Stage 3 adds the batch profile lookup (<c>GET /profiles?ids=</c>) here, together with its
/// DTO records in this project.
/// </remarks>
public interface IAccountsClient
{
    /// <summary>Calls <c>GET /healthz</c>; <see langword="true"/> when accounts answers with a success status.</summary>
    Task<bool> IsHealthyAsync(CancellationToken cancellationToken = default);
}
