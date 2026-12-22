// Runs before every test file (vite.config.ts, test.setupFiles).
import { cleanup } from '@testing-library/react'
import { afterEach } from 'vitest'
import '@/i18n'

// Testing Library only cleans up by itself when Vitest's globals are on; ours are off.
afterEach(cleanup)
