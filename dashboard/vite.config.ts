import react from '@vitejs/plugin-react'
import { defineConfig } from 'vitest/config'
import { sampleApi } from './sample/sampleApi.ts'

export default defineConfig(({ mode }) => ({
  // `npm run dev:sample` uses mode "sample": made-up reviews instead of the API.
  plugins: [react(), mode === 'sample' && sampleApi()],
  server: {
    // GitHub sign-in will send people back to exactly this address, so fail rather
    // than quietly move to another port.
    port: 5173,
    strictPort: true,
    // Pass /api on to the local API, as the Cloudflare Worker does when deployed.
    // In sample mode the plugin above answers instead.
    proxy: mode === 'sample' ? undefined : { '/api': 'http://localhost:5224' },
  },
  test: {
    environment: 'jsdom',
    setupFiles: './src/setupTests.ts',
  },
}))
