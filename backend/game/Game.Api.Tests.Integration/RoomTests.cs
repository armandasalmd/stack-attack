using StackAttack.Game.Api.Matches;
using StackAttack.Game.Api.Sockets;
using static StackAttack.Game.Api.Tests.Integration.RoomTestHost;

namespace StackAttack.Game.Api.Tests.Integration;

public class RoomTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task Creator_owns_the_room_from_seat_1_and_others_take_the_lowest_free_seat()
    {
        await using var host = new RoomTestHost();
        var room = await host.OpenRoomAsync(playerCount: 4, joined: 3);

        Assert.Equal(1, room.Snapshot.OwnerSeat);
        Assert.Equal([Player(1), Player(2), Player(3), null], room.Snapshot.Seats);
        Assert.Same(room, host.Manager.FindRoom(Player(3)));

        await host.Manager.LeaveRoomAsync(Player(2));
        AssertJoined(await host.Manager.JoinRoomAsync(Player(4), room.Code), seat: 2);
        Assert.Same(room.Snapshot, await host.Store.GetAsync(room.Code));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(6)]
    public async Task Player_count_must_be_2_to_5(int playerCount)
    {
        await using var host = new RoomTestHost();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => host.Manager.CreateRoomAsync(Player(1), playerCount));
    }

    [Fact]
    public async Task Code_works_in_lower_case()
    {
        await using var host = new RoomTestHost("ABC234");
        await host.OpenRoomAsync(playerCount: 2);

        AssertJoined(await host.Manager.JoinRoomAsync(Player(2), "abc234"), seat: 2);
    }

    [Fact]
    public async Task Join_with_an_unknown_code_is_refused()
    {
        await using var host = new RoomTestHost();

        AssertRefused(JoinRefusal.UnknownCode, await host.Manager.JoinRoomAsync(Player(1), "ZZZZZZ"));
        Assert.Null(host.Manager.FindRoom(Player(1)));
    }

    [Fact]
    public async Task Join_into_a_full_room_is_refused()
    {
        await using var host = new RoomTestHost();
        var room = await host.OpenRoomAsync(playerCount: 2, joined: 2);

        AssertRefused(JoinRefusal.RoomFull, await host.Manager.JoinRoomAsync(Player(3), room.Code));
        Assert.Null(host.Manager.FindRoom(Player(3)));
    }

    [Fact]
    public async Task Join_after_the_match_started_is_refused_but_a_seated_player_may_repeat_it()
    {
        await using var host = new RoomTestHost();
        var room = await host.OpenRoomAsync(playerCount: 2, joined: 2);
        Assert.Equal(StartMatchResult.Started, await room.StartMatchAsync(new Random(1)));

        AssertRefused(JoinRefusal.MatchStarted, await host.Manager.JoinRoomAsync(Player(3), room.Code));
        AssertJoined(await host.Manager.JoinRoomAsync(Player(2), room.Code), seat: 2);
    }

    [Fact]
    public async Task Second_room_is_refused()
    {
        await using var host = new RoomTestHost();
        var first = await host.OpenRoomAsync(playerCount: 2);
        var second = AssertJoined(await host.Manager.CreateRoomAsync(Player(2), 2), seat: 1);

        AssertRefused(JoinRefusal.AlreadyInAnotherRoom, await host.Manager.JoinRoomAsync(Player(1), second.Code));
        AssertRefused(JoinRefusal.AlreadyInAnotherRoom, await host.Manager.CreateRoomAsync(Player(1), 2));
        Assert.Same(first, host.Manager.FindRoom(Player(1)));

        // Leaving the first room makes the second one possible.
        Assert.Equal(LeaveResult.Left, await host.Manager.LeaveRoomAsync(Player(1)));
        AssertJoined(await host.Manager.JoinRoomAsync(Player(1), second.Code), seat: 2);
    }

    [Fact]
    public async Task Joining_the_same_room_again_changes_nothing()
    {
        await using var host = new RoomTestHost();
        var room = await host.OpenRoomAsync(playerCount: 3, joined: 2);
        var before = room.Snapshot;

        AssertJoined(await host.Manager.JoinRoomAsync(Player(2), room.Code), seat: 2);

        Assert.Same(before, room.Snapshot);
    }

    [Fact]
    public async Task Owner_leaving_hands_the_room_to_the_lowest_taken_seat()
    {
        await using var host = new RoomTestHost();
        var room = await host.OpenRoomAsync(playerCount: 4, joined: 4);
        await host.Manager.LeaveRoomAsync(Player(2));
        Assert.Equal(1, room.Snapshot.OwnerSeat);

        await host.Manager.LeaveRoomAsync(Player(1));

        Assert.Equal(3, room.Snapshot.OwnerSeat);

        // Someone taking a lower seat later doesn't take the room over.
        AssertJoined(await host.Manager.JoinRoomAsync(Player(5), room.Code), seat: 1);
        Assert.Equal(3, room.Snapshot.OwnerSeat);
    }

    [Fact]
    public async Task Last_player_leaving_closes_the_room_and_ends_its_task()
    {
        await using var host = new RoomTestHost("AAAAAA", "AAAAAA");
        var room = await host.OpenRoomAsync(playerCount: 2);

        Assert.Equal(LeaveResult.Left, await host.Manager.LeaveRoomAsync(Player(1)));

        AssertRefused(JoinRefusal.UnknownCode, await host.Manager.JoinRoomAsync(Player(2), room.Code));
        Assert.Null(await host.Store.GetAsync(room.Code));
        await room.Completion.WaitAsync(Timeout);
        Assert.Equal(StartMatchResult.RoomClosed, await room.StartMatchAsync(new Random(1)));

        // The code is free again, and the closed room doesn't get in the way of the new one.
        var reopened = await host.OpenRoomAsync(playerCount: 2, joined: 2);
        Assert.Equal(room.Code, reopened.Code);
    }

    [Fact]
    public async Task Leaving_without_a_room_is_refused()
    {
        await using var host = new RoomTestHost();

        Assert.Equal(LeaveResult.NotInRoom, await host.Manager.LeaveRoomAsync(Player(1)));
    }

    [Fact]
    public void Codes_have_6_characters_without_lookalikes()
    {
        var generator = new RoomCodeGenerator();

        Assert.All(Enumerable.Range(0, 1_000), _ => Assert.Matches("^[A-HJKMNP-Z2-9]{6}$", generator.Next()));
    }

    [Fact]
    public async Task Code_of_an_open_room_is_not_used_again()
    {
        await using var host = new RoomTestHost("AAAAAA", "AAAAAA", "AAAAAA", "BBBBBB");
        var first = await host.OpenRoomAsync(playerCount: 2);

        var second = AssertJoined(await host.Manager.CreateRoomAsync(Player(2), 2), seat: 1);

        Assert.Equal("AAAAAA", first.Code);
        Assert.Equal("BBBBBB", second.Code);
    }

    [Fact]
    public async Task Parallel_creates_get_different_codes()
    {
        await using var host = new RoomTestHost();

        var results = await InParallel(200, i => host.Manager.CreateRoomAsync(Player(i), 2));

        Assert.Equal(200, results.Select(r => AssertJoined(r, seat: 1).Code).Distinct().Count());
    }

    [Fact]
    public async Task Parallel_joins_never_share_a_seat_or_overfill_the_room()
    {
        await using var host = new RoomTestHost();
        var room = await host.OpenRoomAsync(playerCount: 5);

        var results = await InParallel(100, i => host.Manager.JoinRoomAsync(Player(i + 2), room.Code));

        Assert.Equal([2, 3, 4, 5], results.OfType<JoinResult.Joined>().Select(j => j.Seat).Order());
        Assert.All(results.OfType<JoinResult.Refused>(), r => Assert.Equal(JoinRefusal.RoomFull, r.Reason));
        Assert.Equal(5, room.Snapshot.Seats.Distinct().Count());
    }

    [Fact]
    public async Task One_player_creating_and_joining_in_parallel_ends_up_in_one_room()
    {
        await using var host = new RoomTestHost();
        var rooms = new List<Room>();
        for (var i = 1; i <= 20; i++)
        {
            rooms.Add(AssertJoined(await host.Manager.CreateRoomAsync(Player(i), 2), seat: 1));
        }

        var busy = Player(99);
        var results = await InParallel(40, i => i < 20
            ? host.Manager.JoinRoomAsync(busy, rooms[i].Code)
            : host.Manager.CreateRoomAsync(busy, 2));

        var joined = Assert.Single(results.OfType<JoinResult.Joined>());
        Assert.Same(joined.Room, host.Manager.FindRoom(busy));
        Assert.All(rooms.Where(r => r != joined.Room), r => Assert.Null(r.Snapshot.SeatOf(busy)));
    }

    [Fact]
    public async Task Stopping_ends_every_room_and_refuses_new_ones()
    {
        var host = new RoomTestHost();
        var waiting = await host.OpenRoomAsync(playerCount: 3);
        var match = AssertJoined(await host.Manager.CreateRoomAsync(Player(2), 2), seat: 1);
        await host.Manager.JoinRoomAsync(Player(3), match.Code);
        await match.StartMatchAsync(new Random(1));
        Assert.False(waiting.Completion.IsCompleted);

        await host.Manager.StopAsync(CancellationToken.None).WaitAsync(Timeout);

        Assert.True(waiting.Completion.IsCompletedSuccessfully);
        Assert.True(match.Completion.IsCompletedSuccessfully);
        await Assert.ThrowsAsync<OperationCanceledException>(() => host.Manager.CreateRoomAsync(Player(9), 2));
        AssertRefused(JoinRefusal.UnknownCode, await host.Manager.JoinRoomAsync(Player(9), waiting.Code));
    }

    // Task.Run puts each call on the thread pool, so they really do overlap.
    private static Task<JoinResult[]> InParallel(int count, Func<int, Task<JoinResult>> call) =>
        Task.WhenAll(Enumerable.Range(0, count).Select(i => Task.Run(() => call(i))));
}
