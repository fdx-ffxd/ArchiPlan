import http from 'node:http';
import { defineConfig } from 'vitest/config';
import react from '@vitejs/plugin-react';

export default defineConfig({
  plugins: [react()],
  build: {
    sourcemap: false,
  },
  server: {
    port: 3000,
    watch: {
      ignored: ['**/qa-browser-artifacts/**', '**/test-results/**'],
    },
    proxy: {
      '/api': {
        target: 'http://127.0.0.1:8080',
        changeOrigin: true,
        agent: new http.Agent({ keepAlive: false }),
      },
    },
  },
  test: {
    environment: 'jsdom',
    globals: true,
    setupFiles: ['./src/testSetup.ts'],
    css: true,
    exclude: ['**/node_modules/**', '**/dist/**', '**/e2e-browser/**'],
  },
});
