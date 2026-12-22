using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using StackAttack.Game.Messages;

namespace StackAttack.Game.Api.Tests.Integration;

// Pins the WebSocket wire format. Tapper generates a TS type per record but not the "type"
// discriminator, so the web app maps discriminators to types by hand (apps/web/src/socket/protocol.ts).
// That map relies on the convention checked here: discriminator = record name in camelCase.
public class GameMessageTests
{
    // The web defaults (camelCase properties) are what the socket layer will use.
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    [Fact]
    public void Every_message_discriminator_is_its_record_name_in_camelCase()
    {
        var derived = typeof(GameMessage).GetCustomAttributes<JsonDerivedTypeAttribute>().ToList();

        Assert.NotEmpty(derived);
        Assert.All(derived, d => Assert.Equal(JsonNamingPolicy.CamelCase.ConvertName(d.DerivedType.Name), d.TypeDiscriminator));
    }

    [Fact]
    public void Every_message_record_is_registered_as_a_derived_type()
    {
        var registered = typeof(GameMessage).GetCustomAttributes<JsonDerivedTypeAttribute>().Select(d => d.DerivedType);
        var records = typeof(GameMessage).Assembly.GetTypes().Where(t => t.IsSubclassOf(typeof(GameMessage)));

        Assert.Equal(records.OrderBy(t => t.Name), registered.OrderBy(t => t.Name));
    }

    [Fact]
    public void Ping_round_trips_with_a_type_discriminator()
    {
        var json = JsonSerializer.Serialize<GameMessage>(new Ping(SentAt: 1_700_000_000_000), Web);

        Assert.Equal("""{"type":"ping","sentAt":1700000000000}""", json);
        Assert.Equal(new Ping(1_700_000_000_000), JsonSerializer.Deserialize<GameMessage>(json, Web));
    }

    [Fact]
    public void Identify_round_trips_with_a_type_discriminator()
    {
        var guestId = "0b6f2a59-6d3e-4f53-9a4c-2f1a4f7f9c11";
        var json = JsonSerializer.Serialize<GameMessage>(new Identify(ProtocolVersion: 1, GuestId: guestId), Web);

        Assert.Equal($$"""{"type":"identify","protocolVersion":1,"guestId":"{{guestId}}"}""", json);
        Assert.Equal(new Identify(1, guestId), JsonSerializer.Deserialize<GameMessage>(json, Web));
    }

    [Fact]
    public void ServerHello_serializes_with_a_type_discriminator()
    {
        var json = JsonSerializer.Serialize<GameMessage>(new ServerHello(ProtocolVersion: 1, ConnectionId: "c1"), Web);

        Assert.Equal("""{"type":"serverHello","protocolVersion":1,"connectionId":"c1"}""", json);
    }
}
