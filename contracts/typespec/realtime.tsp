import "@typespec/json-schema";

using TypeSpec.JsonSchema;

/**
 * WebSocket messages between the web app and the game service.
 * Every message is a JSON object with a `type` discriminator. Real game messages
 * arrive in Stage 1; these two only prove the pipeline.
 */
@jsonSchema
namespace Realtime;

/** Union of every message the server sends. */
@discriminated(#{ envelope: "none", discriminatorPropertyName: "type" })
union ServerMessage {
  hello: ServerHello,
  ping: Ping,
}

/** First message the server sends after the socket opens. */
model ServerHello {
  type: "hello";

  /** Contract version the server speaks. */
  protocolVersion: int32;
}

/** Keep-alive; either side may send it. */
model Ping {
  type: "ping";

  /** Sender clock in milliseconds since the Unix epoch. */
  sentAt: safeint;
}
