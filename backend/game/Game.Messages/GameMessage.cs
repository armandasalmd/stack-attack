using System.Text.Json.Serialization;
using Tapper;

namespace StackAttack.Game.Messages;

// Every WebSocket message is JSON with a "type" discriminator, e.g. {"type":"ping","sentAt":...}.
// System.Text.Json writes and reads "type" from the attributes below when a message is (de)serialized
// as GameMessage. Add a [JsonDerivedType] line for each new message.

/// <summary>Base of every message sent over the game WebSocket, in either direction.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(Identify), Identify.Type)]
[JsonDerivedType(typeof(ServerHello), ServerHello.Type)]
[JsonDerivedType(typeof(Ping), Ping.Type)]
[TranspilationSource]
public abstract record GameMessage;

/// <summary>
/// Client to server: must be the first message on a new connection. The server answers with
/// <see cref="ServerHello"/>, or closes the socket with a <see cref="GameCloseCode"/>.
/// </summary>
/// <param name="ProtocolVersion">The wire protocol version the client speaks; must equal the server's.</param>
/// <param name="GuestId">The client's Guest ID: a UUID the browser generates once and keeps.</param>
[TranspilationSource]
public sealed record Identify(int ProtocolVersion, string GuestId) : GameMessage
{
    public const string Type = "identify";
}

/// <summary>Server to client: the reply to a valid <see cref="Identify"/>. The client speaks first.</summary>
/// <param name="ProtocolVersion">Wire protocol version; bumped when a message changes incompatibly.</param>
/// <param name="ConnectionId">Server-assigned id for this connection, for logs and support.</param>
[TranspilationSource]
public sealed record ServerHello(int ProtocolVersion, string ConnectionId) : GameMessage
{
    public const string Type = "serverHello";
}

/// <summary>
/// Client to server, after <see cref="Identify"/>: the server answers with a <see cref="Ping"/> carrying the
/// same <paramref name="SentAt"/>, so the client can measure the round-trip time.
/// </summary>
/// <param name="SentAt">When the client sent it, in milliseconds since the Unix epoch.</param>
[TranspilationSource]
public sealed record Ping(long SentAt) : GameMessage
{
    public const string Type = "ping";
}
