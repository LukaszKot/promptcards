import { createHash } from 'node:crypto'
import { readFileSync } from 'node:fs'
import { defineConfig, type Plugin } from 'vite'
import { cssTarget } from './css-targets.ts'

function pageAndVersion(): Plugin {
  return {
    name: 'card-renderer-page-and-version',
    generateBundle: {
      order: 'post',
      handler(_, bundle) {
        this.emitFile({
          type: 'asset',
          fileName: 'card.html',
          source: readFileSync('src/card-renderer/card.html'),
        })
        const hash = createHash('sha256')
        for (const name of Object.keys(bundle).sort()) {
          const file = bundle[name]
          hash.update(name)
          hash.update(file.type === 'chunk' ? file.code : file.source)
        }
        this.emitFile({
          type: 'asset',
          fileName: 'version.json',
          source: JSON.stringify({ version: hash.digest('hex').slice(0, 12) }),
        })
      },
    },
  }
}

export default defineConfig({
  base: './',
  publicDir: false,
  plugins: [pageAndVersion()],
  build: {
    outDir: 'dist-card-renderer',
    assetsInlineLimit: 0,
    cssTarget,
    rolldownOptions: {
      input: 'src/card-renderer/standalone.ts',
      output: {
        format: 'iife',
        entryFileNames: 'card-renderer.js',
        assetFileNames: 'fonts/[name][extname]',
      },
    },
  },
})
