using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using StackAttack.Game.Api.Matches;
using StackAttack.Game.Api.Sockets;
using StackAttack.Game.Messages;

namespace StackAttack.Game.Api.Tests.Integration;

// Rooms and matches over real sockets: two clients that know only what the server sends them.
public sealed class MatchSocketTests : IAsyncDisposable
{
    private const int Seed = 1;
    private const int MaxIntentsPerMatch = 1_000;
    private const string GuestC = "3c9a7a52-1f0e-4d0b-b1a7-5a8e6c2d4f10";

    private readonly WebApplicationFactory<Program> _base = new();
    private readonly WebApplicationFactory<Program> _factory;
    private int _requests;

    public MatchSocketTests() => _factory = _base.WithWebHostBuilder(builder =>
        builder.ConfigureTestServices(services => services.AddSingleton<IMatchSeedGenerator>(new FixedSeed(Seed))));

    public async ValueTask DisposeAsync()
    {
        await _factory.DisposeAsync();
        await _base.DisposeAsync();
    }

    [Fact]
    public async Task Create_join_and_ready_up_starts_the_swap_phase()
    {
        await using var a = await ConnectAsync(GameSocket.GuestA);
        await using var b = await ConnectAsync(GameSocket.GuestB);

        await a.SendAsync(new CreateRoom("a1", PlayerCount: 2));
        var created = await a.ReceiveAsync<RoomState>();
        Assert.Equal((1, 1), (created.OwnerSeat, created.YourSeat));
        var nameOfA = GuestNames.For(new PlayerIdentity(GameSocket.GuestA));
        Assert.Equal([new RoomSeat(1, true, false, nameOfA), new RoomSeat(2, false, false)], created.Seats);

        await b.SendAsync(new JoinRoom("b1", created.RoomCode.ToLowerInvariant()));
        Assert.All((await a.ReceiveAsync<RoomState>()).Seats, seat => Assert.True(seat.IsTaken));
        Assert.Equal(2, (await b.ReceiveAsync<RoomState>()).YourSeat);

        await a.SendAsync(new SetReady("a2", IsReady: true));
        foreach (var socket in new[] { a, b })
        {
            Assert.Equal([true, false], (await socket.ReceiveAsync<RoomState>()).Seats.Select(seat => seat.IsReady));
        }

        await b.SendAsync(new SetReady("b2", IsReady: true));
        foreach (var (socket, seat) in new[] { (a, 1), (b, 2) })
        {
            Assert.All((await socket.ReceiveAsync<RoomState>()).Seats, s => Assert.True(s.IsReady));
            var view = await socket.ReceiveAsync<MatchView>();
            Assert.Equal((seat, MatchPhase.Swapping), (view.YourSeat, view.Phase));
            Assert.Equal(3, view.Hand.Count);
            Assert.Equal(9, view.LegalMoves.Swaps.Count);
            Assert.True(view.LegalMoves.CanConfirmSwap);
            Assert.Empty(view.Events);
            Assert.Equal(nameOfA, view.Seats[0].Name);
        }
    }

    [Fact]
    public async Task Two_clients_play_a_whole_match_and_never_see_a_hidden_card()
    {
        await using var a = await ConnectAsync(GameSocket.GuestA);
        await using var b = await ConnectAsync(GameSocket.GuestB);
        var room = await StartMatchAsync(a, b);
        var sockets = new[] { a, b };
        var views = await ReceiveViewsAsync(sockets, room);
        var kinds = new HashSet<Type>();

        // Each player swaps one pair of cards first.
        foreach (var seat in new[] { 1, 2 })
        {
            var swap = views[seat - 1].LegalMoves.Swaps[0];
            await sockets[seat - 1].SendAsync(new SwapCards(NextId(), swap.HandCard, swap.FaceUpCard));
            views = await ReceiveViewsAsync(sockets, room);
            Assert.Equal(swap.HandCard, Assert.IsType<CardsSwapped>(Assert.Single(views[0].Events)).NewFaceUpCard);
            Assert.Contains(swap.FaceUpCard, views[seat - 1].Hand);
        }

        for (var sent = 0; views[0].Phase != MatchPhase.Finished; sent++)
        {
            Assert.True(sent < MaxIntentsPerMatch, "The match did not finish.");
            var view = views.First(v => v.CurrentSeat == v.YourSeat || v.LegalMoves.CanConfirmSwap);
            var intent = ChooseIntent(view);
            kinds.Add(intent.GetType());

            await sockets[view.YourSeat - 1].SendAsync(intent);
            views = await ReceiveViewsAsync(sockets, room);
            Assert.NotEmpty(views[0].Events);
        }

        foreach (var socket in sockets)
        {
            var finished = await socket.ReceiveAsync<MatchFinished>();
            var winner = 3 - finished.LoserSeat;
            Assert.Equal(1, finished.Places[winner - 1].Place);
            Assert.Equal(2, finished.Places[finished.LoserSeat - 1].Place);
            await socket.AssertNothingSentAsync();
        }

        // Guards the script: with this seed the match reaches the blind cards.
        Assert.Contains(typeof(FlipBlindCard), kinds);
        Assert.Contains(typeof(PickUp), kinds);
    }

    [Fact]
    public async Task Illegal_intents_are_rejected_to_the_sender_only()
    {
        await using var a = await ConnectAsync(GameSocket.GuestA);
        await using var b = await ConnectAsync(GameSocket.GuestB);
        var room = await StartMatchAsync(a, b);
        var sockets = new[] { a, b };
        var views = await ReceiveViewsAsync(sockets, room);
        foreach (var socket in sockets)
        {
            await socket.SendAsync(new ConfirmSwap(NextId()));
            views = await ReceiveViewsAsync(sockets, room);
        }

        var current = views[0].CurrentSeat!.Value;
        var (mover, waiting) = (sockets[current - 1], sockets[2 - current]);
        var (moverHand, waitingHand) = (views[current - 1].Hand, views[2 - current].Hand);

        await waiting.SendAsync(new PlayCards("wrong-turn", CardSource.Hand, [waitingHand[0]]));
        Assert.Equal(new IntentRejected("wrong-turn", RejectionReason.NotYourTurn), await waiting.ReceiveAsync());

        await mover.SendAsync(new PlayCards("not-mine", CardSource.Hand, [waitingHand[0]]));
        Assert.Equal(new IntentRejected("not-mine", RejectionReason.CardNotInHand), await mover.ReceiveAsync());

        await mover.SendAsync(new LeaveRoom("leave"));
        Assert.Equal(new IntentRejected("leave", RejectionReason.MatchRunning), await mover.ReceiveAsync());

        await mover.AssertNothingSentAsync();
        await waiting.AssertNothingSentAsync();

        // The match goes on.
        await mover.SendAsync(new PlayCards("fine", CardSource.Hand, [moverHand[0]]));
        await ReceiveViewsAsync(sockets, room);
    }

    [Fact]
    public async Task Room_requests_are_refused_with_a_reason()
    {
        await using var a = await ConnectAsync(GameSocket.GuestA);
        await using var b = await ConnectAsync(GameSocket.GuestB);
        await using var c = await ConnectAsync(GuestC);
        await a.SendAsync(new CreateRoom(NextId(), PlayerCount: 2));
        var code = (await a.ReceiveAsync<RoomState>()).RoomCode;
        await b.SendAsync(new JoinRoom(NextId(), code));
        await b.ReceiveAsync<RoomState>();
        await a.ReceiveAsync<RoomState>();

        await AssertRejectedAsync(c, new JoinRoom("1", "ZZZZZZ"), RejectionReason.UnknownCode);
        await AssertRejectedAsync(c, new JoinRoom("2", code), RejectionReason.RoomFull);
        await AssertRejectedAsync(c, new CreateRoom("3", PlayerCount: 6), RejectionReason.InvalidPlayerCount);
        await AssertRejectedAsync(c, new SetReady("4", IsReady: true), RejectionReason.NotInRoom);
        await AssertRejectedAsync(c, new LeaveRoom("5"), RejectionReason.NotInRoom);
        await AssertRejectedAsync(c, new PickUp("6"), RejectionReason.NotInRoom);
        await AssertRejectedAsync(a, new CreateRoom("7", PlayerCount: 2), RejectionReason.AlreadyInAnotherRoom);
        await AssertRejectedAsync(a, new PickUp("8"), RejectionReason.MatchNotStarted);
        await b.AssertNothingSentAsync();
    }

    [Fact]
    public async Task Leaving_is_confirmed_and_shown_to_the_others()
    {
        await using var a = await ConnectAsync(GameSocket.GuestA);
        await using var b = await ConnectAsync(GameSocket.GuestB);
        await a.SendAsync(new CreateRoom(NextId(), PlayerCount: 2));
        await b.SendAsync(new JoinRoom(NextId(), (await a.ReceiveAsync<RoomState>()).RoomCode));
        await a.ReceiveAsync<RoomState>();
        await b.ReceiveAsync<RoomState>();

        await a.SendAsync(new LeaveRoom(NextId()));

        await a.ReceiveAsync<RoomLeft>();
        var state = await b.ReceiveAsync<RoomState>();
        Assert.Equal((2, false), (state.OwnerSeat, state.Seats[0].IsTaken));
        await a.AssertNothingSentAsync();
    }

    [Fact]
    public async Task Reconnecting_gets_the_current_room_match_and_result()
    {
        await using var a = await ConnectAsync(GameSocket.GuestA);
        await using var b = await ConnectAsync(GameSocket.GuestB);
        await a.SendAsync(new CreateRoom(NextId(), PlayerCount: 2));
        var code = (await a.ReceiveAsync<RoomState>()).RoomCode;

        // Before the match: the room.
        await using var a2 = await ConnectAsync(GameSocket.GuestA);
        Assert.Equal(code, (await a2.ReceiveAsync<RoomState>()).RoomCode);
        await a2.AssertNothingSentAsync();

        // During it: also the match, as it is now.
        await b.SendAsync(new JoinRoom(NextId(), code));
        await b.ReceiveAsync<RoomState>();
        await a2.ReceiveAsync<RoomState>();
        var room = await ReadyUpAsync(a2, b);
        await ReceiveViewsAsync([a2, b], room);
        await b.SendAsync(new ConfirmSwap(NextId()));
        var before = (await ReceiveViewsAsync([a2, b], room))[0];

        await using var a3 = await ConnectAsync(GameSocket.GuestA);
        Assert.Equal(1, (await a3.ReceiveAsync<RoomState>()).YourSeat);
        var view = await a3.ReceiveAsync<MatchView>();
        Assert.Equal(before.Hand, view.Hand);
        Assert.True(view.Seats[1].SwapConfirmed);
        Assert.Empty(view.Events);
        await a3.AssertNothingSentAsync();
        await b.AssertNothingSentAsync();

        // After it: also the result.
        await b.SendAsync(new Forfeit(NextId()));
        await ReceiveViewsAsync([a3, b], room);
        var result = await a3.ReceiveAsync<MatchFinished>();
        Assert.Equal(2, result.LoserSeat);
        Assert.Equal([new PlayerPlace(1), new PlayerPlace(2, Place: 2)], result.Places);

        // Even when the other player has left, their name stays in the match.
        await b.SendAsync(new LeaveRoom(NextId()));
        await b.ReceiveAsync<MatchFinished>();
        await b.ReceiveAsync<RoomLeft>();
        await using var a4 = await ConnectAsync(GameSocket.GuestA);
        Assert.Null((await a4.ReceiveAsync<RoomState>()).Seats[1].Name);
        var last = await a4.ReceiveAsync<MatchView>();
        Assert.Equal((MatchPhase.Finished, view.Seats[1].Name), (last.Phase, last.Seats[1].Name));
        Assert.Equal(2, (await a4.ReceiveAsync<MatchFinished>()).LoserSeat);
    }

    [Fact]
    public async Task Guest_ids_of_other_players_are_never_sent()
    {
        await using var a = await ConnectAsync(GameSocket.GuestA);
        await using var b = await ConnectAsync(GameSocket.GuestB);
        await a.SendAsync(new CreateRoom(NextId(), PlayerCount: 2));
        await b.SendAsync(new JoinRoom(NextId(), (await a.ReceiveAsync<RoomState>()).RoomCode));

        Assert.DoesNotContain(GameSocket.GuestA, await b.ReceiveTextAsync());
        Assert.DoesNotContain(GameSocket.GuestB, await a.ReceiveTextAsync());
    }

    [Theory]
    [InlineData("""{"type":"leaveRoom"}""")]                                                                      // no request id
    [InlineData("""{"type":"playCards","requestId":"1","source":"hand","cards":[{"rank":1,"suit":"clubs"}]}""")]      // rank as a number
    [InlineData("""{"type":"playCards","requestId":"1","source":"hand","cards":[{"rank":"joker","suit":"clubs"}]}""")] // unknown rank
    public async Task Malformed_intent_is_closed_with_policy_violation(string frame)
    {
        await using var socket = await ConnectAsync(GameSocket.GuestA);

        await socket.SendTextAsync(frame);

        Assert.Equal((int)GameCloseCode.PolicyViolation, await socket.ReceiveCloseAsync());
    }

    // ---------------------------------------------------------------- helpers

    private string NextId() => $"r{++_requests}";

    private async Task<GameSocket> ConnectAsync(string guestId) =>
        (await GameSocket.ConnectAndIdentifyAsync(_factory, guestId)).Socket;

    // Opens a room for a (seat 1) and b (seat 2) and readies both. Their first match views are still to be received.
    private async Task<Room> StartMatchAsync(GameSocket a, GameSocket b)
    {
        await a.SendAsync(new CreateRoom(NextId(), PlayerCount: 2));
        await b.SendAsync(new JoinRoom(NextId(), (await a.ReceiveAsync<RoomState>()).RoomCode));
        await a.ReceiveAsync<RoomState>();
        await b.ReceiveAsync<RoomState>();
        return await ReadyUpAsync(a, b);
    }

    private async Task<Room> ReadyUpAsync(GameSocket a, GameSocket b)
    {
        foreach (var socket in new[] { a, b })
        {
            await socket.SendAsync(new SetReady(NextId(), IsReady: true));
            await a.ReceiveAsync<RoomState>();
            await b.ReceiveAsync<RoomState>();
        }

        return _factory.Services.GetRequiredService<IMatchManager>().FindRoom(new PlayerIdentity(GameSocket.GuestA))!;
    }

    // Every player's next match view, in seat order, each checked for hidden cards.
    private static async Task<MatchView[]> ReceiveViewsAsync(GameSocket[] sockets, Room room)
    {
        var views = new MatchView[sockets.Length];
        for (var i = 0; i < sockets.Length; i++)
        {
            var json = await sockets[i].ReceiveTextAsync();
            views[i] = Assert.IsType<MatchView>(JsonSerializer.Deserialize<GameMessage>(json, GameProtocol.Json));
            Assert.Equal(i + 1, views[i].YourSeat);
            AssertNoHiddenCards(json, room.Snapshot.Match!, seat: i + 1);
        }

        return views;
    }

    // Looks at the JSON itself, so a card would be found wherever it hides. The server's state is the one the view was
    // made from, because the test sends the next intent only after everyone has received their view.
    private static void AssertNoHiddenCards(string json, Rules.MatchState match, int seat)
    {
        var view = JsonNode.Parse(json)!;

        // The one exception: a flipped blind card is shown to everyone, even if it then goes into the player's hand.
        var events = view["events"]!.AsArray();
        foreach (var flipped in events.Where(e => (string?)e!["type"] == "blindCardFlipped").ToList())
        {
            events.Remove(flipped);
        }

        var hidden = match.Players.SelectMany(p => p.Seat == seat ? p.Blind : p.Blind.AddRange(p.Hand))
            .Concat(match.DrawPile)
            .Select(card => $$"""{"rank":"{{card.Rank}}","suit":"{{card.Suit}}"}""");
        var sent = view.ToJsonString();
        Assert.Contains("\"rank\":", sent);
        Assert.All(hidden, card => Assert.DoesNotContain(card, sent, StringComparison.OrdinalIgnoreCase));
    }

    // A simple player: plays its lowest legal cards, as many as possible, and picks up only when it must.
    private Intent ChooseIntent(MatchView view)
    {
        var moves = view.LegalMoves;
        if (moves.CanConfirmSwap)
        {
            return new ConfirmSwap(NextId());
        }

        if (moves.Plays.OrderBy(p => p.Cards[0].Rank).ThenByDescending(p => p.Cards.Count).FirstOrDefault() is { } play)
        {
            return new PlayCards(NextId(), play.Source, play.Cards);
        }

        if (moves.BlindCardIndexes.Count > 0)
        {
            return new FlipBlindCard(NextId(), moves.BlindCardIndexes[0]);
        }

        Assert.True(moves.CanPickUp);
        return new PickUp(NextId());
    }

    private static async Task AssertRejectedAsync(GameSocket socket, Intent intent, RejectionReason reason)
    {
        await socket.SendAsync(intent);
        Assert.Equal(new IntentRejected(intent.RequestId, reason), await socket.ReceiveAsync());
    }
}
