using System.Net.Http.Json;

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

    public async Task<IReadOnlyList<ProfileSummary>> GetProfilesAsync(
        IEnumerable<string> uids, CancellationToken cancellationToken = default)
    {
        // A repeated query parameter (?ids=a&ids=b) binds to the endpoint's string[] parameter.
        var query = string.Join('&', uids.Select(uid => "ids=" + Uri.EscapeDataString(uid)));
        var profiles = await http.GetFromJsonAsync<ProfileSummary[]>("profiles?" + query, cancellationToken);
        return profiles ?? [];
    }
}
