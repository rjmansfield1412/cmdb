/// <reference types="vitest/config" />
import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

export default defineConfig({
  plugins: [react()],
  build: {
    // Fluent UI is most of the first chunk (about 190 kB gzipped). That is fine for an internal tool on the
    // company network; pages after the first screen are loaded on demand (see src/app/AppRoutes.tsx).
    chunkSizeWarningLimit: 800,
  },
  server: {
    port: 5173,
    proxy: {
      // Keep this host name, so single sign-on comes back here and not to the API's own port.
      '/api': { target: 'http://localhost:5080', changeOrigin: false },
    },
  },
  test: {
    environment: 'jsdom',
    setupFiles: ['./src/test/setup.ts'],
    // Each test renders the whole app; leave room for a slow CI runner.
    testTimeout: 20_000,
  },
})
