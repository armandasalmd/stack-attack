using System.Text.Json.Serialization;
using Tapper;

namespace StackAttack.Game.Messages;

// Every WebSocket message is JSON with a "type" discriminator, e.g. {"type":"ping","sentAt":...}.
// System.Text.Json writes and reads "type" from the attributes below when a message is (de)serialized
// as GameMessage. Add a [JsonDerivedType] line for each new message.

/// <summary>Base of every message sent over the game WebSocket, in either direction.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(ServerHello), ServerHello.Type)]
[JsonDerivedType(typeof(Ping), Ping.Type)]
[TranspilationSource]
public abstract record GameMessage;

/// <summary>Server to client: the first message on a new connection.</summary>
/// <param name="ProtocolVersion">Wire protocol version; bumped when a message changes incompatibly.</param>
/// <param name="ConnectionId">Server-assigned id for this connection, for logs and support.</param>
[TranspilationSource]
public sealed record ServerHello(int ProtocolVersion, string ConnectionId) : GameMessage
{
    public const string Type = "serverHello";
}

/// <summary>Either direction: a keep-alive. The receiver may answer with its own ping.</summary>
/// <param name="SentAt">When the sender sent it, in milliseconds since the Unix epoch.</param>
[TranspilationSource]
public sealed record Ping(long SentAt) : GameMessage
{
    public const string Type = "ping";
}
