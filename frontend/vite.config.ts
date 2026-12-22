import { defineConfig } from 'vite';
import react from '@vitejs/plugin-react';

// In development the Vite server plays the role of the nginx gateway used in Docker.
const routes: Record<string, string> = {
  '/api/supermarkets': 'http://localhost:5101',
  '/api/units': 'http://localhost:5101',
  '/api/products': 'http://localhost:5102',
  '/api/categories': 'http://localhost:5102',
  '/api/prices': 'http://localhost:5103',
  '/api/offers': 'http://localhost:5103',
  '/api/references': 'http://localhost:5103',
  '/api/shopping-lists': 'http://localhost:5104',
  '/api/notifications': 'http://localhost:5105',
};

export default defineConfig({
  plugins: [react()],
  server: { port: 5173, proxy: Object.fromEntries(Object.entries(routes).map(([k, v]) => [k, { target: v, changeOrigin: true }])) },
});
