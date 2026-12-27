// Build, development server and test configuration in one place.
import tailwindcss from '@tailwindcss/vite';
import react from '@vitejs/plugin-react';
import { defineConfig } from 'vitest/config';

export default defineConfig({
  plugins: [react(), tailwindcss()],
  server: {
    host: '127.0.0.1',
    // Always the same address. If it is taken, the start fails instead of moving to another one.
    port: 5180,
    strictPort: true,
    // The browser sees one address for the pages and the api, exactly as behind web/nginx.conf.
    proxy: { '/api': process.env['CALIBER_API'] ?? 'http://127.0.0.1:5080' },
  },
  // The part with the editor is large on purpose. It has to be there before a test starts.
  build: { chunkSizeWarningLimit: 850 },
  test: {
    // jsdom gives the tests a browser-like document.
    environment: 'jsdom',
    setupFiles: ['src/test/setup.ts'],
    // Enough for a computer that is busy with the images at the same time. A test that hangs still fails.
    testTimeout: 120_000,
    // Every worker loads the pages for itself. One per processor made each of them slower than half as many.
    maxWorkers: '50%',
  },
});
