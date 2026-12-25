// PROTOTYPE (issue #60): builds the table prototype into one HTML file that can be opened or published on its own.
import path from 'node:path'
import react from '@vitejs/plugin-react'
import { defineConfig, type Plugin } from 'vite'

const oneFile: Plugin = {
  name: 'one-file',
  enforce: 'post',
  generateBundle(_, bundle) {
    const html = bundle['table-prototype.html']
    if (html?.type !== 'asset') return
    let page = String(html.source)
    for (const [name, file] of Object.entries(bundle)) {
      if (file === html) continue
      if (file.type === 'chunk') {
        const code = file.code.replaceAll('</script', '<\\/script')
        page = page.replace(/<script type="module"[^>]*><\/script>/, '')
        page = page.replace('</body>', () => `<script type="module">${code}</script></body>`)
      } else if (name.endsWith('.css')) {
        page = page.replace(/<link rel="stylesheet"[^>]*>/, () => `<style>${file.source}</style>`)
      }
      delete bundle[name]
    }
    html.source = page
  },
}

export default defineConfig({
  plugins: [react(), oneFile],
  resolve: { alias: { '@': path.resolve(import.meta.dirname, './src') } },
  publicDir: false,
  build: {
    outDir: 'dist/table-prototype',
    assetsInlineLimit: 1_000_000,
    modulePreload: false,
    rolldownOptions: { input: 'table-prototype.html', output: { codeSplitting: false } },
  },
})
