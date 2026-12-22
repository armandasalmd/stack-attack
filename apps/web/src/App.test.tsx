import { fireEvent, render, screen } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import App from './App'
import { FakeGameServer } from './game/fake-game-server'

let server: FakeGameServer

function renderAt(path: string) {
  window.history.pushState(null, '', path)
  render(<App />)
}

beforeEach(() => {
  vi.stubGlobal('fetch', vi.fn().mockResolvedValue({ ok: true }))
  server = new FakeGameServer('ws://localhost:8080/ws', { mockGlobal: true })
})
afterEach(() => {
  server.stop()
  vi.unstubAllGlobals()
})

describe('routes', () => {
  it('/play shows the home page with the game service status', async () => {
    renderAt('/play')
    expect(screen.getByRole('heading', { name: 'Stack Attack' })).toBeTruthy()
    expect(await screen.findByText('Game service is up')).toBeTruthy()
  })

  it('/ redirects to /play', async () => {
    renderAt('/')
    expect(window.location.pathname).toBe('/play')
    expect(await screen.findByText('Game service is up')).toBeTruthy()
  })

  it('/r/:code shows the room with its code', () => {
    renderAt('/r/abc123')
    expect(screen.getByRole('heading', { name: 'Room abc123' })).toBeTruthy()
  })

  it('any other path shows "not found" with a link home', async () => {
    renderAt('/nope/nothing')
    expect(screen.getByRole('heading', { name: 'Page not found' })).toBeTruthy()
    fireEvent.click(screen.getByRole('link', { name: 'Go home' }))
    expect(window.location.pathname).toBe('/play')
    expect(await screen.findByText('Game service is up')).toBeTruthy()
  })
})
