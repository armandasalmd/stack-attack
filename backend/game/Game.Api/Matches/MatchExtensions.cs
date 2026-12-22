using Microsoft.Extensions.DependencyInjection.Extensions;
using StackAttack.Game.Api.Sockets;

namespace StackAttack.Game.Api.Matches;

public static class MatchExtensions
{
    /// <summary>Registers rooms and matches.</summary>
    public static IServiceCollection AddMatches(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<IMatchStore, InMemoryMatchStore>();
        services.AddSingleton<IRoomCodeGenerator, RoomCodeGenerator>();

        // One MatchManager under two services: AddSingleton<IMatchManager, MatchManager>() plus
        // AddHostedService<MatchManager>() would create two of them.
        services.AddSingleton<MatchManager>();
        services.AddSingleton<IMatchManager>(provider => provider.GetRequiredService<MatchManager>());
        services.AddHostedService(provider => provider.GetRequiredService<MatchManager>());

        services.AddSingleton<IConnectedHandler, RoomConnectionHandler>();
        services.AddSingleton<IDisconnectedHandler, RoomConnectionHandler>();
        return services;
    }
}
