using Microsoft.AspNetCore.Mvc.Testing;
using StackAttack.Game.Messages;

namespace StackAttack.Game.Api.Tests.Integration;

public class GameSocketTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task Identify_is_answered_with_ServerHello()
    {
        await using var socket = await GameSocket.ConnectAsync(factory);

        await socket.SendAsync(new Identify(ProtocolVersion: 1, GameSocket.GuestA));

        var hello = Assert.IsType<ServerHello>(await socket.ReceiveAsync());
        Assert.Equal(1, hello.ProtocolVersion);
        Assert.False(string.IsNullOrWhiteSpace(hello.ConnectionId));
    }

    [Fact]
    public async Task Ping_is_echoed_with_the_same_SentAt()
    {
        var (socket, _) = await GameSocket.ConnectAndIdentifyAsync(factory);
        await using var _ = socket;

        await socket.SendAsync(new Ping(SentAt: 1_700_000_000_123));

        Assert.Equal(new Ping(1_700_000_000_123), await socket.ReceiveAsync());
    }

    [Theory]
    [InlineData("""{"type":"ping","sentAt":1}""")]                                   // first frame is not identify
    [InlineData("""{"type":"identify",""")]                                          // malformed JSON
    [InlineData("""{"type":"teleport"}""")]                                          // unknown type
    [InlineData("""{"protocolVersion":1,"guestId":"0b6f2a59-6d3e-4f53-9a4c-2f1a4f7f9c11"}""")] // no type
    [InlineData("""{"type":"identify","protocolVersion":1}""")]                      // no Guest ID
    [InlineData("""{"type":"identify","protocolVersion":1,"guestId":"player-1"}""")] // Guest ID is not a UUID
    [InlineData("null")]
    public async Task Invalid_first_frame_is_closed_with_policy_violation(string frame)
    {
        await using var socket = await GameSocket.ConnectAsync(factory);

        await socket.SendTextAsync(frame);

        Assert.Equal((int)GameCloseCode.PolicyViolation, await socket.ReceiveCloseAsync());
    }

    [Fact]
    public async Task Message_after_identify_without_a_handler_is_closed_with_policy_violation()
    {
        var (socket, _) = await GameSocket.ConnectAndIdentifyAsync(factory);
        await using var _ = socket;

        await socket.SendAsync(new Identify(ProtocolVersion: 1, GameSocket.GuestA));

        Assert.Equal((int)GameCloseCode.PolicyViolation, await socket.ReceiveCloseAsync());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public async Task Wrong_protocol_version_is_closed_with_unsupported_protocol(int version)
    {
        await using var socket = await GameSocket.ConnectAsync(factory);

        await socket.SendAsync(new Identify(version, GameSocket.GuestA));

        Assert.Equal((int)GameCloseCode.UnsupportedProtocol, await socket.ReceiveCloseAsync());
    }

    [Fact]
    public async Task Message_over_the_size_limit_is_closed_with_message_too_big()
    {
        var (socket, _) = await GameSocket.ConnectAndIdentifyAsync(factory);
        await using var _ = socket;

        await socket.SendTextAsync($$"""{"type":"ping","sentAt":1,"padding":"{{new string('x', 17 * 1024)}}"}""");

        Assert.Equal((int)GameCloseCode.MessageTooBig, await socket.ReceiveCloseAsync());
    }
}
