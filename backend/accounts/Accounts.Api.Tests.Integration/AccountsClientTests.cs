using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using StackAttack.Accounts.Client;

namespace StackAttack.Accounts.Api.Tests.Integration;

// Calls the in-memory accounts server through Accounts.Client, the same way another service would.
public class AccountsClientTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private IAccountsClient CreateClient()
    {
        var services = new ServiceCollection();
        services.AddAccountsClient(factory.Server.BaseAddress)
            // Route requests to the test server instead of the network.
            .ConfigurePrimaryHttpMessageHandler(() => factory.Server.CreateHandler());
        return services.BuildServiceProvider().GetRequiredService<IAccountsClient>();
    }

    [Fact]
    public async Task Client_resolves_from_DI_and_reaches_accounts()
    {
        var client = CreateClient();

        Assert.True(await client.IsHealthyAsync());
    }

    [Fact]
    public async Task GetProfiles_finds_nobody_until_profiles_are_stored()
    {
        var client = CreateClient();

        var profiles = await client.GetProfilesAsync(["uid-1", "uid with spaces&more"]);

        Assert.Empty(profiles);
    }

    [Fact]
    public async Task GetProfiles_rejects_more_than_the_maximum_ids()
    {
        var client = CreateClient();
        var tooMany = Enumerable.Range(0, ProfileLookup.MaxIds + 1).Select(i => $"uid-{i}");

        var error = await Assert.ThrowsAsync<HttpRequestException>(() => client.GetProfilesAsync(tooMany));

        Assert.Equal(System.Net.HttpStatusCode.BadRequest, error.StatusCode);
    }
}
