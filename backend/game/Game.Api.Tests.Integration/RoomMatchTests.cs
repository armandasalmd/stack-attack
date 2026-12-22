using StackAttack.Game.Api.Matches;
using StackAttack.Game.Rules;
using static StackAttack.Game.Api.Tests.Integration.RoomTestHost;

namespace StackAttack.Game.Api.Tests.Integration;

// A match on the real rules engine, inside the room's actor.
public class RoomMatchTests
{
    [Fact]
    public async Task Match_starts_when_the_room_is_full_and_everyone_is_ready()
    {
        await using var host = new RoomTestHost();
        var room = await host.OpenRoomAsync(playerCount: 3, joined: 2);
        await room.SetReadyAsync(Player(1), isReady: true);
        await room.SetReadyAsync(Player(2), isReady: true);
        Assert.Null(room.Snapshot.Match); // a free seat
        Assert.Null(await room.ApplyAsync(new ConfirmSwap(1)));

        await host.Manager.JoinRoomAsync(Player(3), room.Code);
        await room.SetReadyAsync(Player(1), isReady: false);
        await room.SetReadyAsync(Player(3), isReady: true);
        Assert.Null(room.Snapshot.Match); // player 1 changed their mind

        Assert.Equal(SetReadyResult.Done, await room.SetReadyAsync(Player(1), isReady: true));

        Assert.Equal(3, room.Snapshot.Match!.Players.Count);
        Assert.Equal(MatchPhase.Swapping, room.Snapshot.Match.Phase);
        Assert.Equal(SetReadyResult.MatchStarted, await room.SetReadyAsync(Player(1), isReady: false));
    }

    [Fact]
    public async Task Next_player_in_a_seat_starts_as_not_ready()
    {
        await using var host = new RoomTestHost();
        var room = await host.OpenRoomAsync(playerCount: 2, joined: 2);
        await room.SetReadyAsync(Player(2), isReady: true);
        await host.Manager.LeaveRoomAsync(Player(2));
        await host.Manager.JoinRoomAsync(Player(3), room.Code);

        await room.SetReadyAsync(Player(1), isReady: true);

        Assert.Equal([1], room.Snapshot.ReadySeats);
        Assert.Null(room.Snapshot.Match);
    }

    [Fact]
    public async Task Match_is_dealt_from_the_generated_seed()
    {
        await using var host = new RoomTestHost();
        var room = await host.OpenRoomAsync(playerCount: 2, joined: 2);

        await StartMatchAsync(room);

        var expected = RulesFactory.Create(RuleOptions.Default).NewMatch(2, new Random(Seed));
        Assert.Equal(expected.DrawPile, room.Snapshot.Match!.DrawPile);
    }

    [Fact]
    public async Task Parallel_copies_of_one_intent_are_applied_once()
    {
        await using var host = new RoomTestHost();
        var room = await host.OpenRoomAsync(playerCount: 5, joined: 5);
        await StartMatchAsync(room);

        // 20 copies of each seat's confirm. If two overlapped, both would see an unconfirmed seat, or one seat's
        // confirm would overwrite another's.
        var results = await Task.WhenAll(Enumerable.Range(0, 100)
            .Select(i => Task.Run(() => room.ApplyAsync(new ConfirmSwap(i % 5 + 1)))));

        Assert.Equal(5, results.OfType<ApplyResult.Accepted>().Count());
        Assert.Equal(95, results.OfType<ApplyResult.Rejected>().Count());
        Assert.Equal(MatchPhase.Playing, room.Snapshot.Match!.Phase);
        Assert.Same(room.Snapshot, await host.Store.GetAsync(room.Code));
    }

    [Fact]
    public async Task Rejected_intent_changes_nothing()
    {
        await using var host = new RoomTestHost();
        var room = await host.OpenRoomAsync(playerCount: 2, joined: 2);
        await StartMatchAsync(room);
        var before = room.Snapshot;

        Assert.Equal(new ApplyResult.Rejected(RejectionReason.WrongPhase), await room.ApplyAsync(new PickUp(1)));

        Assert.Same(before, room.Snapshot);
    }

    [Fact]
    public async Task Player_can_leave_after_the_match_but_not_during_it()
    {
        await using var host = new RoomTestHost();
        var room = await host.OpenRoomAsync(playerCount: 2, joined: 2);
        await StartMatchAsync(room);
        Assert.Equal(LeaveResult.MatchRunning, await host.Manager.LeaveRoomAsync(Player(1)));

        Assert.IsType<ApplyResult.Accepted>(await room.ApplyAsync(new Forfeit(1)));
        Assert.Equal(1, room.Snapshot.Match!.Loser);

        Assert.Equal(LeaveResult.Left, await host.Manager.LeaveRoomAsync(Player(1)));
        Assert.Equal(LeaveResult.Left, await host.Manager.LeaveRoomAsync(Player(2)));
        await room.Completion.WaitAsync(TimeSpan.FromSeconds(10));
        AssertJoined(await host.Manager.CreateRoomAsync(Player(1), 2), seat: 1);
    }
}
