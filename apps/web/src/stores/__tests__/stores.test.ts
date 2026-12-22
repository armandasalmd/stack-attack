import { afterEach, expect, it } from 'vitest'
import { useConnectionStore } from '../connection'
import { useGameStore } from '../game'
import { useUiStore } from '../ui'

afterEach(() => useConnectionStore.setState(useConnectionStore.getInitialState(), true))

it('Should start disconnected, with nothing pending and no drawer open', () => {
  expect(useConnectionStore.getState()).toEqual({
    status: 'idle',
    dialog: null,
    retrying: false,
    lastCloseCode: null,
    roundTripMs: null,
  })
  expect(useGameStore.getState()).toEqual({ pendingRequestIds: [] })
  expect(useUiStore.getState()).toEqual({ openDrawer: null })
})

it('Should be writable from outside React', () => {
  useConnectionStore.setState({ status: 'connected', roundTripMs: 12 })
  expect(useConnectionStore.getState()).toEqual({
    status: 'connected',
    dialog: null,
    retrying: false,
    lastCloseCode: null,
    roundTripMs: 12,
  })
})
