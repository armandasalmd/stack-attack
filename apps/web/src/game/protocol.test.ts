import { describe, expect, it } from 'vitest'
// The Tapper output as text (Vite's ?raw import): its types don't exist at runtime.
import generated from '../gen/game-messages/StackAttack.Game.Messages.ts?raw'
import { MESSAGE_TYPES, parseGameMessage } from './protocol'

/** Names of the generated types that extend GameMessage, e.g. "ServerHello". */
function generatedMessageNames(): string[] {
  return [...generated.matchAll(/export type (\w+) = \{[^}]*\} & GameMessage;/g)].map((m) => m[1])
}

const camelCase = (name: string) => name[0].toLowerCase() + name.slice(1)

describe('game protocol', () => {
  it('maps every generated message record to its discriminator', () => {
    const expected = generatedMessageNames().map(camelCase)
    expect(expected.length).toBeGreaterThan(0)
    expect([...MESSAGE_TYPES].sort()).toEqual(expected.sort())
  })

  it('parses known messages and narrows them by type', () => {
    const msg = parseGameMessage('{"type":"ping","sentAt":42}')
    expect(msg?.type).toBe('ping')
    if (msg?.type === 'ping') expect(msg.sentAt).toBe(42)
  })

  it('rejects unknown types and malformed frames', () => {
    expect(parseGameMessage('{"type":"nope"}')).toBeUndefined()
    expect(parseGameMessage('not json')).toBeUndefined()
    expect(parseGameMessage('null')).toBeUndefined()
  })
})
