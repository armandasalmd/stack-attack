import { describe, expect, it } from 'vitest'
import protocolSource from '../../../../../backend/game/Game.Api/Sockets/GameProtocol.cs?raw'
// The C# close codes as text: Tapper can't emit them (see GameCloseCode.cs), so protocol.ts copies them.
import closeCodesSource from '../../../../../backend/game/Game.Messages/GameCloseCode.cs?raw'
// The Tapper output as text (Vite's ?raw import): its types don't exist at runtime.
import generated from '../../gen/game-messages/index.ts?raw'
import { CLOSE_CODES, MESSAGE_TYPES, PROTOCOL_VERSION, parseGameMessage } from '../protocol'

/** Names of the generated types that extend GameMessage, e.g. "ServerHello". */
function generatedMessageNames(): string[] {
  return [...generated.matchAll(/export type (\w+) = \{[^}]*\} & GameMessage;/g)].map((m) => m[1])
}

const camelCase = (name: string) => name[0].toLowerCase() + name.slice(1)

/** `Name = 1234,` lines of the C# GameCloseCode enum, as { name: code } with camelCase names. */
function csharpCloseCodes(): Record<string, number> {
  return Object.fromEntries(
    [...closeCodesSource.matchAll(/^\s*(\w+) = (\d+),/gm)].map((m) => [
      camelCase(m[1]),
      Number(m[2]),
    ]),
  )
}

describe('game protocol', () => {
  it('Should map every generated message record to its discriminator', () => {
    const expected = generatedMessageNames().map(camelCase)
    expect(expected.length).toBeGreaterThan(0)
    expect([...MESSAGE_TYPES].sort()).toEqual(expected.sort())
  })

  it('Should parse known messages and narrow them by type', () => {
    const msg = parseGameMessage('{"type":"ping","sentAt":42}')
    expect(msg?.type).toBe('ping')
    if (msg?.type === 'ping') expect(msg.sentAt).toBe(42)
  })

  it('Should parse identify', () => {
    const msg = parseGameMessage('{"type":"identify","protocolVersion":1,"guestId":"g"}')
    expect(msg?.type).toBe('identify')
  })

  it('Should list the same close codes as the server', () => {
    const expected = csharpCloseCodes()
    expect(Object.keys(expected).length).toBeGreaterThan(0)
    expect(CLOSE_CODES).toEqual(expected)
  })

  it('Should speak the same protocol version as the server', () => {
    expect(protocolSource).toContain(`public const int Version = ${PROTOCOL_VERSION};`)
  })

  it('Should reject unknown types and malformed frames', () => {
    expect(parseGameMessage('{"type":"nope"}')).toBeUndefined()
    expect(parseGameMessage('not json')).toBeUndefined()
    expect(parseGameMessage('null')).toBeUndefined()
  })
})
