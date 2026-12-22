using StackAttack.Game.Api.Matches;
using StackAttack.Game.Api.Sockets;
using static StackAttack.Game.Api.Tests.Integration.RoomTestHost;

namespace StackAttack.Game.Api.Tests.Integration;

public class GuestNamesTests
{
    // Pinned, so a change that makes names differ between runs or machines is noticed.
    [Fact]
    public void Name_depends_only_on_the_player_id() =>
        Assert.Equal("Polite Owl", GuestNames.For(new PlayerIdentity(GameSocket.GuestA)));

    [Fact]
    public async Task Later_player_with_the_same_name_gets_a_number_and_keeps_it()
    {
        // Among this many players, some share a name.
        var sameName = Enumerable.Range(1, 10_000).Select(Player).GroupBy(GuestNames.For).First(g => g.Count() >= 3).ToList();
        await using var host = new RoomTestHost();
        var room = AssertJoined(await host.Manager.CreateRoomAsync(sameName[0], 3), seat: 1);
        await host.Manager.JoinRoomAsync(sameName[1], room.Code);
        var name = GuestNames.For(sameName[0]);
        Assert.Equal((name, $"{name} 2"), (room.Snapshot.Names[1], room.Snapshot.Names[2]));

        // The first one leaves: the second keeps their number, and the plain name is free again.
        await host.Manager.LeaveRoomAsync(sameName[0]);
        await host.Manager.JoinRoomAsync(sameName[2], room.Code);

        Assert.Equal((name, $"{name} 2"), (room.Snapshot.Names[1], room.Snapshot.Names[2]));
    }
}
