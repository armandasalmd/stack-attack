namespace StackAttack.Game.Messages;

/// <summary>
/// WebSocket close codes the game server uses. 1000–1015 are standard (RFC 6455); 4000–4999 are ours.
/// </summary>
/// <remarks>
/// Not marked for Tapper on purpose: it would emit a TS <c>enum</c>, which the web app's
/// <c>erasableSyntaxOnly</c> setting forbids, and its union style keeps the names but drops the numbers.
/// <c>apps/web/src/socket/protocol.ts</c> lists the codes instead, and <c>protocol.test.ts</c> checks them
/// against this file. Keep one member per line as <c>Name = 1234,</c> so that test can read it.
/// </remarks>
public enum GameCloseCode
{
    /// <summary>The connection ended normally. The client does nothing.</summary>
    Normal = 1000,

    /// <summary>The server is shutting down. The client reconnects later.</summary>
    GoingAway = 1001,

    /// <summary>
    /// A missing, late, malformed or invalid <see cref="Identify"/>, an unparseable frame or an unknown
    /// <c>type</c>. The client has a bug.
    /// </summary>
    PolicyViolation = 1008,

    /// <summary>A message over the server's size limit. The client has a bug.</summary>
    MessageTooBig = 1009,

    /// <summary>The server failed while handling a message. The client may reconnect.</summary>
    InternalError = 1011,

    /// <summary><see cref="Identify.ProtocolVersion"/> is not the server's. The client reloads the app.</summary>
    UnsupportedProtocol = 4000,

    /// <summary>The same player connected again elsewhere (newest wins). The client does not reconnect.</summary>
    Replaced = 4001,
}
