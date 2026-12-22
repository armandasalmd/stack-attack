# Game socket protocol

How the game service's WebSocket works. The code is in `backend/game/Game.Api/Sockets/`; the decisions behind it are in ADR 0005 (sections 6 and 7).

The endpoint is `/ws`. It is left out of the OpenAPI document, and a plain HTTP request to it gets 400.

## Identify first

The client's first message must be a valid `Identify` (protocol version and Guest ID) within `GAME_IDENTIFY_TIMEOUT`. The server answers with `ServerHello`.

`IPlayerIdentifier` turns the `Identify` into a `PlayerIdentity`: any UUID Guest ID in Stage 1, a Firebase token from Stage 3. After that the connection's player is fixed.

## Intents and answers

Everything a player asks for, in a room or in a match, is an `Intent` with a `requestId` the client makes up (`Game.Messages/Intents.cs`). The server answers in one of two ways:

- **Accepted**: the new state goes to everyone it concerns. There is no separate acknowledgement.
- **Refused**: `IntentRejected` with the same `requestId` and a reason, to the sender only.

| The client sends | If accepted, the server sends |
| --- | --- |
| `createRoom`, `joinRoom` | `roomState` to everyone in the room |
| `setReady` | `roomState` to everyone; if the room is full and everyone is ready, then also the first `matchView` |
| `leaveRoom` | `roomLeft` to the sender, `roomState` to the others |
| `swapCards`, `confirmSwap`, `playCards`, `flipBlindCard`, `endTurn`, `pickUp`, `forfeit` | `matchView` to every player; if that ended the match, then also `matchFinished` |

- `roomState` and `matchView` are always complete and made for one player (`yourSeat`), so the client replaces what it had.
- **After every (re)connect** of a player who has a seat: `roomState`, then `matchView` if there is a match, then `matchFinished` if it is over.
- **Hidden cards never leave the server**: other hands, blind cards and the draw pile are only counts. A flipped blind card is shown to everyone.
- **Guest IDs never leave the server either.** Until Stage 3, knowing a player's Guest ID is enough to connect as them, so players are shown by seat and a generated name.
- **Names** ("Brave Otter") are worked out from the Guest ID (`GuestNames`), so a guest keeps theirs. If the room already has that name, the later player gets a number ("Brave Otter 2").
- **Coming back after the seat was freed**: a player without a seat gets nothing but `serverHello`. A client that was in a room should send `joinRoom` after every reconnect: it changes nothing for a player who still has their seat, gives a late one a free seat, and otherwise says why not.
- Enums are camelCase strings, and a missing optional value is left out rather than `null` (`GameProtocol.Json`).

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
