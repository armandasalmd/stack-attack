/// <reference types="vitest/config" />
import path from 'node:path'
import tailwindcss from '@tailwindcss/vite'
import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// https://vite.dev/config/
export default defineConfig({
  plugins: [react(), tailwindcss()],
  resolve: { alias: { '@': path.resolve(import.meta.dirname, './src') } },
  server: {
    host: true,
    port: 5173,
    // protocol.test.ts reads C# files as text. Without this, Vitest refuses to load one that changed
    // since the test was last cached ("Denied ID").
    fs: { allow: ['.', '../../backend/game/Game.Api/Sockets', '../../backend/game/Game.Messages'] },
  },
  test: { environment: 'jsdom', setupFiles: './src/__tests__/test-setup.ts' },
})
