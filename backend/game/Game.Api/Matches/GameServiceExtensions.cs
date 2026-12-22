using Microsoft.Extensions.DependencyInjection.Extensions;
using StackAttack.Game.Api.Sockets;

namespace StackAttack.Game.Api.Matches;

public static class GameServiceExtensions
{
    /// <summary>Registers rooms and matches. The socket services are separate: <see cref="GameSocketExtensions.AddGameSockets"/>.</summary>
    public static IServiceCollection AddGameServices(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<IMatchStore, InMemoryMatchStore>();
        services.AddSingleton<IRoomCodeGenerator, RoomCodeGenerator>();
        services.AddSingleton<IMatchSeedGenerator, MatchSeedGenerator>();
        services.AddSingleton<IntentHandler>();

        // One MatchManager, reachable in two ways. `provider => ...` hands out the instance registered on the first
        // line; without it each registration would create its own.
        services.AddSingleton<MatchManager>();
        services.AddSingleton<IMatchManager>(provider => provider.GetRequiredService<MatchManager>());
        // Makes the host call MatchManager.StopAsync on shutdown, which ends every room's task.
        services.AddHostedService(provider => provider.GetRequiredService<MatchManager>());

        services.AddSingleton<IConnectedHandler, RoomConnectionHandler>();
        services.AddSingleton<IDisconnectedHandler, RoomConnectionHandler>();
        return services;
    }
}
