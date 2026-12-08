import { render, screen } from '@testing-library/react'
import { afterEach, describe, expect, it, vi } from 'vitest'
import App from './App'
import { checkGameHealth } from './health'

afterEach(() => vi.unstubAllGlobals())

describe('checkGameHealth', () => {
  it('is ok when /healthz answers 200', async () => {
    const f = vi
      .fn()
      .mockResolvedValue({ ok: true, json: async () => ({ status: 'ok', service: 'game' }) })
    expect(await checkGameHealth('http://x', f as unknown as typeof fetch)).toBe('ok')
    expect(f).toHaveBeenCalledWith('http://x/healthz')
  })

  it('is down on a non-200 or a network error', async () => {
    const bad = vi.fn().mockResolvedValue({ ok: false })
    expect(await checkGameHealth('http://x', bad as unknown as typeof fetch)).toBe('down')
    const boom = vi.fn().mockRejectedValue(new Error('offline'))
    expect(await checkGameHealth('http://x', boom as unknown as typeof fetch)).toBe('down')
  })
})

describe('App', () => {
  it('shows the game service status', async () => {
    vi.stubGlobal(
      'fetch',
      vi
        .fn()
        .mockResolvedValue({ ok: true, json: async () => ({ status: 'ok', service: 'game' }) }),
    )
    render(<App />)
    expect(await screen.findByText('Game service is up')).toBeTruthy()
  })
})
