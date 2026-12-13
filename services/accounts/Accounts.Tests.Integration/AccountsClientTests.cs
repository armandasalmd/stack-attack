using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using StackAttack.Accounts.Client;

namespace StackAttack.Accounts.Tests.Integration;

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
}
