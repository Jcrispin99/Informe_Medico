import react from '@vitejs/plugin-react';
import { defineConfig } from 'vitest/config';

export default defineConfig({
  plugins: [react()],
  server: { port: 5190, strictPort: true, proxy: { '/api': 'http://localhost:5080' } },
  build: { assetsInlineLimit: 0 },
  test: {
    environment: 'jsdom',
    include: ['pruebas/**/*.prueba.{ts,tsx}'],
    setupFiles: 'pruebas/preparar.ts',
    restoreMocks: true,
    coverage: { include: ['src/**'], exclude: ['src/main.tsx', 'src/dibujos.ts'] },
  },
});
