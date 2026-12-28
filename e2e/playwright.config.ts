import { defineConfig } from '@playwright/test';

export default defineConfig({
  testDir: './tests',
  // Comparten una sola base de datos y el inicio de sesión está limitado por minuto.
  workers: 1,
  retries: 0,
  timeout: 60_000,
  reporter: [['list']],
  use: {
    baseURL: process.env.BASE_URL ?? 'http://localhost:8080',
    locale: 'es-CO',
    timezoneId: 'America/Bogota',
    viewport: { width: 1440, height: 900 },
    trace: 'retain-on-failure',
  },
});
