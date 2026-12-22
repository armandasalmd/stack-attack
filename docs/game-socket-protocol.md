# Game socket protocol

How the game service's WebSocket works. The code is in `backend/game/Game.Api/Sockets/`; the decisions behind it are in ADR 0005 (sections 6 and 7).

The endpoint is `/ws`. It is left out of the OpenAPI document, and a plain HTTP request to it gets 400.

## Identify first

The client's first message must be a valid `Identify` (protocol version and Guest ID) within `GAME_IDENTIFY_TIMEOUT`. The server answers with `ServerHello`.

`IPlayerIdentifier` turns the `Identify` into a `PlayerIdentity`: any UUID Guest ID in Stage 1, a Firebase token from Stage 3. After that the connection's player is fixed.

## Close codes

`GameCloseCode` in `Game.Messages`:

| Code | Meaning |
| --- | --- |
| 1000 | Normal close |
| 1001 | The server is shutting down |
| 1008 | Bad, late or missing `Identify`; unparseable frame; unknown or unhandled `type` |
| 1009 | Message over 16 KB |
| 1011 | A handler failed |
| 4000 | Wrong protocol version |
| 4001 | Replaced by a newer connection of the same player |

Tapper can't emit the enum (ADR 0005, section 7), so `apps/web/src/socket/protocol.ts` copies it as `CLOSE_CODES`, and `protocol.test.ts` checks that both match.

## Connections

- **One per player.** `ConnectionRegistry` holds each player's live `IConnection`. A new `Identify` for the same player closes the older one with 4001.
- **`IConnection` hides the WebSocket.** `Send` only queues into a bounded `Channel<GameMessage>` that one writer task drains, so it is safe from any thread. A client that stops reading is dropped. `Close(code)` sends what is queued, then the close frame.
- **Dispatch.** After `Identify`, every message goes to `GameMessageDispatcher`.
- **Online and offline.** Implement `IConnectedHandler` or `IDisconnectedHandler` (registered in DI) to react.
  - The disconnected one can run after the player is already back, so check `ConnectionRegistry.Find` first.
  - It does not run for a connection replaced with 4001, since that player is still online.
- **Origin check and keep-alive** are in `MapGameSocket`. Any origin other than `GAME_ALLOWED_ORIGIN` gets 403.

## Tests

Socket tests use `factory.Server.CreateWebSocketClient()` through `Game.Api.Tests.Integration/GameSocket.cs`.
