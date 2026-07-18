import { defineConfig } from 'vite';

// Конфиг Vite для прототипа NEOGRAD.
// host: true — чтобы dev-сервер был доступен по локальной сети (тест на телефоне).
export default defineConfig({
  root: '.',
  server: {
    host: true,
    port: 5173,
  },
  build: {
    target: 'es2020',
    outDir: 'dist',
  },
});
