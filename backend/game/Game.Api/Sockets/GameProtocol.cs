using System.Text.Json;
using System.Text.Json.Serialization;

namespace StackAttack.Game.Api.Sockets;

/// <summary>Fixed settings of the game WebSocket protocol.</summary>
public static class GameProtocol
{
    /// <summary>The wire protocol version. Bump it when a message changes incompatibly.</summary>
    public const int Version = 1;

    /// <summary>The largest message the server accepts, after assembling its frames. Larger ones close with 1009.</summary>
    public const int MaxMessageBytes = 16 * 1024;

    /// <summary>
    /// How many outbound messages may wait for one slow client. Beyond that the connection is dropped
    /// rather than buffering forever.
    /// </summary>
    public const int OutboundCapacity = 64;

    /// <summary>How long the server waits for the client's close frame after sending its own.</summary>
    public static readonly TimeSpan CloseHandshakeTimeout = TimeSpan.FromSeconds(5);

    /// <summary>
    /// How messages are read and written: camelCase (the web defaults), plus strict reading so a frame with a
    /// missing or null required field is rejected instead of reaching a handler half-filled.
    /// Enums are camelCase strings, and a null value is left out, which is what the generated TS types expect.
    /// </summary>
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        // Accept "type" anywhere in the object, not only as its first property.
        AllowOutOfOrderMetadataProperties = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };
}
