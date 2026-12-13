namespace StackAttack.Accounts.Client;

/// <summary>
/// <see cref="IAccountsClient"/> over a typed <see cref="HttpClient"/>. Create it through
/// <see cref="AccountsClientServiceCollectionExtensions.AddAccountsClient"/>, which sets the base address
/// and lets <see cref="IHttpClientFactory"/> manage the handlers.
/// </summary>
internal sealed class AccountsClient(HttpClient http) : IAccountsClient
{
    public async Task<bool> IsHealthyAsync(CancellationToken cancellationToken = default)
    {
        using var response = await http.GetAsync("healthz", cancellationToken);
        return response.IsSuccessStatusCode;
    }
}
