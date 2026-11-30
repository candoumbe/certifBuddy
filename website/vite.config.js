import { defineConfig } from 'vite';

export default defineConfig({
  base: './',
  build: {
    // Avatar sprite frames (~290 tiny PNGs) are inlined on purpose to avoid hundreds of requests.
    chunkSizeWarningLimit: 800,
  },
  server: {
    host: '127.0.0.1',
    port: 5173,
    strictPort: true,
  },
  preview: {
    host: '127.0.0.1',
    port: 4173,
    strictPort: true,
  },
});