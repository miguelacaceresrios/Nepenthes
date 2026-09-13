// @ts-check
import node from '@astrojs/node';
import react from '@astrojs/react';
import tailwindcss from '@tailwindcss/vite';
import { defineConfig } from 'astro/config';

// En desarrollo, /api se redirige a la API local para que navegador, cookies y frontend compartan origen.
// En producción lo hace el proxy inverso (Caddy).
const apiUrl = process.env.API_INTERNAL_URL ?? 'http://localhost:5080';

export default defineConfig({
  output: 'server',
  adapter: node({ mode: 'standalone' }),
  integrations: [react()],
  server: { host: true, port: 4321 },
  vite: {
    plugins: [tailwindcss()],
    server: {
      proxy: {
        '/api': { target: apiUrl, changeOrigin: false },
      },
    },
  },
});
