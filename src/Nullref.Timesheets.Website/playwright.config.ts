import { defineConfig, devices } from '@playwright/test'

/**
 * Two projects:
 *  - `mocked` runs the real UI in Chromium against an in-test fake of the API (no backend needed).
 *  - `live` runs against the real API and a seeded database (see e2e/live.spec.ts for the variables it needs).
 */
export default defineConfig({
  testDir: './e2e',
  fullyParallel: false,
  forbidOnly: !!process.env.CI,
  retries: process.env.CI ? 1 : 0,
  reporter: [['list']],
  use: {
    baseURL: process.env.E2E_BASE_URL ?? 'http://localhost:5724',
    trace: 'retain-on-failure',
    ...devices['Pixel 7'],
    // Point at an existing Chromium (e.g. a container's) instead of the one `playwright install` downloads.
    launchOptions: { executablePath: process.env.E2E_CHROMIUM_PATH || undefined },
  },
  projects: [
    { name: 'mocked', testMatch: /.*\.mocked\.spec\.ts/ },
    { name: 'live', testMatch: /.*\.live\.spec\.ts/ },
  ],
  webServer: process.env.E2E_BASE_URL
    ? undefined
    : {
        command: 'npm run dev',
        url: 'http://localhost:5724',
        reuseExistingServer: true,
        timeout: 60_000,
      },
})
