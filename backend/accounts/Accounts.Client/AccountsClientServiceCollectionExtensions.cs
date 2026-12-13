using Microsoft.Extensions.DependencyInjection;

namespace StackAttack.Accounts.Client;

public static class AccountsClientServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="IAccountsClient"/> as a typed HTTP client that calls accounts at
    /// <paramref name="baseAddress"/> (e.g. <c>http://accounts:8080/</c> inside compose).
    /// </summary>
    /// <returns>The builder, to add handlers or resilience (retries, timeouts) per caller.</returns>
    public static IHttpClientBuilder AddAccountsClient(this IServiceCollection services, Uri baseAddress) =>
        services.AddHttpClient<IAccountsClient, AccountsClient>(http => http.BaseAddress = baseAddress);
}
