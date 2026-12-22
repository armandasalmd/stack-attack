import { describe, expect, it, vi } from 'vitest'
import { checkGameHealth } from '../health'

describe('checkGameHealth', () => {
  it('should be ok when /healthz answers 200', async () => {
    const f = vi.fn().mockResolvedValue({ ok: true })
    expect(await checkGameHealth('http://x', f as unknown as typeof fetch)).toBe('ok')
    expect(f).toHaveBeenCalledWith('http://x/healthz')
  })

  it('should be down on a non-200 or a network error', async () => {
    const bad = vi.fn().mockResolvedValue({ ok: false })
    expect(await checkGameHealth('http://x', bad as unknown as typeof fetch)).toBe('down')
    const boom = vi.fn().mockRejectedValue(new Error('offline'))
    expect(await checkGameHealth('http://x', boom as unknown as typeof fetch)).toBe('down')
  })
})
