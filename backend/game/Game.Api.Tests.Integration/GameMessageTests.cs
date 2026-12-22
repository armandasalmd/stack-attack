using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using StackAttack.Game.Api.Sockets;
using StackAttack.Game.Messages;

namespace StackAttack.Game.Api.Tests.Integration;

// Pins the WebSocket wire format. Tapper generates a TS type per record but not the "type"
// discriminator, so the web app maps discriminators to types by hand (apps/web/src/socket/protocol.ts).
// That map relies on the convention checked here: discriminator = record name in camelCase.
public class GameMessageTests
{
    private static readonly JsonSerializerOptions Json = GameProtocol.Json;

    // Both hierarchies on the wire: the messages, and the events inside a match view.
    [Theory]
    [InlineData(typeof(GameMessage))]
    [InlineData(typeof(MatchEvent))]
    public void Every_discriminator_is_its_record_name_in_camelCase(Type baseType)
    {
        var derived = baseType.GetCustomAttributes<JsonDerivedTypeAttribute>().ToList();

        Assert.NotEmpty(derived);
        Assert.All(derived, d => Assert.Equal(JsonNamingPolicy.CamelCase.ConvertName(d.DerivedType.Name), d.TypeDiscriminator));
    }

    [Theory]
    [InlineData(typeof(GameMessage))]
    [InlineData(typeof(MatchEvent))]
    public void Every_record_is_registered_as_a_derived_type(Type baseType)
    {
        var registered = baseType.GetCustomAttributes<JsonDerivedTypeAttribute>().Select(d => d.DerivedType);
        var records = baseType.Assembly.GetTypes().Where(t => t.IsSubclassOf(baseType) && !t.IsAbstract);

        Assert.Equal(records.OrderBy(t => t.Name), registered.OrderBy(t => t.Name));
    }

    [Fact]
    public void Ping_round_trips_with_a_type_discriminator()
    {
        var json = JsonSerializer.Serialize<GameMessage>(new Ping(SentAt: 1_700_000_000_000), Json);

        Assert.Equal("""{"type":"ping","sentAt":1700000000000}""", json);
        Assert.Equal(new Ping(1_700_000_000_000), JsonSerializer.Deserialize<GameMessage>(json, Json));
    }

    [Fact]
    public void Identify_round_trips_with_a_type_discriminator()
    {
        var guestId = "0b6f2a59-6d3e-4f53-9a4c-2f1a4f7f9c11";
        var json = JsonSerializer.Serialize<GameMessage>(new Identify(ProtocolVersion: 1, GuestId: guestId), Json);

        Assert.Equal($$"""{"type":"identify","protocolVersion":1,"guestId":"{{guestId}}"}""", json);
        Assert.Equal(new Identify(1, guestId), JsonSerializer.Deserialize<GameMessage>(json, Json));
    }

    [Fact]
    public void ServerHello_serializes_with_a_type_discriminator()
    {
        var json = JsonSerializer.Serialize<GameMessage>(new ServerHello(ProtocolVersion: 1, ConnectionId: "c1"), Json);

        Assert.Equal("""{"type":"serverHello","protocolVersion":1,"connectionId":"c1"}""", json);
    }

    private static readonly Card QueenOfHearts = new(Rank.Queen, Suit.Hearts);
    private static readonly Card TwoOfClubs = new(Rank.Two, Suit.Clubs);
    private const string QueenJson = """{"rank":"queen","suit":"hearts"}""";
    private const string TwoJson = """{"rank":"two","suit":"clubs"}""";

    /// <summary>The exact JSON of every room and match message.</summary>
    public static TheoryData<GameMessage, string> WireFormat => new()
    {
        { new CreateRoom("r1", PlayerCount: 3), """{"type":"createRoom","playerCount":3,"requestId":"r1"}""" },
        { new JoinRoom("r1", RoomCode: "ABC234"), """{"type":"joinRoom","roomCode":"ABC234","requestId":"r1"}""" },
        { new LeaveRoom("r1"), """{"type":"leaveRoom","requestId":"r1"}""" },
        { new SetReady("r1", IsReady: true), """{"type":"setReady","isReady":true,"requestId":"r1"}""" },
        {
            new SwapCards("r1", HandCard: QueenOfHearts, FaceUpCard: TwoOfClubs),
            $$"""{"type":"swapCards","handCard":{{QueenJson}},"faceUpCard":{{TwoJson}},"requestId":"r1"}"""
        },
        { new ConfirmSwap("r1"), """{"type":"confirmSwap","requestId":"r1"}""" },
        {
            new PlayCards("r1", CardSource.FaceUp, [QueenOfHearts]),
            $$"""{"type":"playCards","source":"faceUp","cards":[{{QueenJson}}],"requestId":"r1"}"""
        },
        { new FlipBlindCard("r1", Index: 2), """{"type":"flipBlindCard","index":2,"requestId":"r1"}""" },
        { new EndTurn("r1"), """{"type":"endTurn","requestId":"r1"}""" },
        { new PickUp("r1"), """{"type":"pickUp","requestId":"r1"}""" },
        { new Forfeit("r1"), """{"type":"forfeit","requestId":"r1"}""" },
        {
            new IntentRejected("r1", RejectionReason.NotYourTurn),
            """{"type":"intentRejected","requestId":"r1","reason":"notYourTurn"}"""
        },
        {
            new RoomState("ABC234", OwnerSeat: 1, YourSeat: 2, [new RoomSeat(1, IsTaken: true, IsReady: false, "Brave Otter"), new RoomSeat(2, IsTaken: false, IsReady: false)]),
            """{"type":"roomState","roomCode":"ABC234","ownerSeat":1,"yourSeat":2,"seats":[{"seat":1,"isTaken":true,"isReady":false,"name":"Brave Otter"},{"seat":2,"isTaken":false,"isReady":false}]}"""
        },
        { new RoomLeft(), """{"type":"roomLeft"}""" },
        {
            // No current seat and no place yet: left out, not null.
            new MatchView(
                YourSeat: 1,
                MatchPhase.Swapping,
                Hand: [QueenOfHearts],
                Seats: [new SeatView(1, "Brave Otter", HandCount: 1, FaceUp: [TwoOfClubs], BlindCount: 3, SwapConfirmed: false)],
                Stack: [],
                DrawPileCount: 34,
                BurnedCount: 0,
                ExtraPlay.None,
                new LegalMoves(
                    [new LegalSwap(QueenOfHearts, TwoOfClubs)],
                    CanConfirmSwap: true,
                    [new LegalPlay(CardSource.Hand, [QueenOfHearts])],
                    BlindCardIndexes: [0],
                    CanEndTurn: false,
                    CanPickUp: false,
                    CanForfeit: true),
                Events: [new CardsSwapped(1, NewFaceUpCard: TwoOfClubs), new PlayStarted(FirstSeat: 1)]),
            OneLine($$"""
                {
                  "type": "matchView",
                  "yourSeat": 1,
                  "phase": "swapping",
                  "hand": [{{QueenJson}}],
                  "seats": [{"seat": 1, "name": "Brave Otter", "handCount": 1, "faceUp": [{{TwoJson}}], "blindCount": 3, "swapConfirmed": false}],
                  "stack": [],
                  "drawPileCount": 34,
                  "burnedCount": 0,
                  "extraPlay": "none",
                  "legalMoves": {
                    "swaps": [{"handCard": {{QueenJson}}, "faceUpCard": {{TwoJson}}}],
                    "canConfirmSwap": true,
                    "plays": [{"source": "hand", "cards": [{{QueenJson}}]}],
                    "blindCardIndexes": [0],
                    "canEndTurn": false,
                    "canPickUp": false,
                    "canForfeit": true
                  },
                  "events": [
                    {"type": "cardsSwapped", "seat": 1, "newFaceUpCard": {{TwoJson}}},
                    {"type": "playStarted", "firstSeat": 1}
                  ]
                }
                """)
        },
        {
            new MatchFinished([new PlayerPlace(1, Place: 2), new PlayerPlace(2)], LoserSeat: 1),
            """{"type":"matchFinished","places":[{"seat":1,"place":2},{"seat":2}],"loserSeat":1}"""
        },
    };

    private static string OneLine(string json) => JsonNode.Parse(json)!.ToJsonString();

    [Theory]
    [MemberData(nameof(WireFormat))]
    public void Room_and_match_messages_round_trip(GameMessage message, string json)
    {
        Assert.Equal(json, JsonSerializer.Serialize(message, Json));
        // Compares JSON again, because records compare their lists by reference.
        Assert.Equal(json, JsonSerializer.Serialize(JsonSerializer.Deserialize<GameMessage>(json, Json), Json));
    }

    [Fact]
    public void Every_room_and_match_message_has_its_wire_format_tested()
    {
        var tested = WireFormat.Select(row => row[0].GetType()).Concat([typeof(Identify), typeof(ServerHello), typeof(Ping)]);
        var registered = typeof(GameMessage).GetCustomAttributes<JsonDerivedTypeAttribute>().Select(d => d.DerivedType);

        Assert.Equal(registered.OrderBy(t => t.Name), tested.OrderBy(t => t.Name));
    }
}
