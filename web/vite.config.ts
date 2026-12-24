// Build, development server and test configuration in one place.
import tailwindcss from '@tailwindcss/vite';
import react from '@vitejs/plugin-react';
import { defineConfig } from 'vitest/config';

export default defineConfig({
  plugins: [react(), tailwindcss()],
  // A fixed port: the api will allow exactly this origin. strictPort fails loudly
  // instead of moving to another port that the api would refuse.
  server: { host: '127.0.0.1', port: 5180, strictPort: true },
  test: {
    // jsdom gives the tests a browser-like document.
    environment: 'jsdom',
    setupFiles: ['src/test/setup.ts'],
  },
});
