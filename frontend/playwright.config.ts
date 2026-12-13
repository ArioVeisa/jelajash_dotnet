import { defineConfig } from '@playwright/test';

export default defineConfig({
  testDir: './tests', workers: 1, timeout: 60_000,
  use: { baseURL: process.env.JELAJAH_TEST_WEB ?? 'http://127.0.0.1:3000', channel: process.env.PLAYWRIGHT_CHANNEL ?? 'chrome' },
});
