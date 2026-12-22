import { defineConfig, devices } from '@playwright/test'

const serverUrl = 'https://localhost:7226'
const clientUrl = 'https://localhost:53560'

// A database of its own, on the PostgreSQL from docker-compose.yml unless the connection string says otherwise.
process.env.ConnectionStrings__Default ??=
  'Host=localhost;Port=12334;Database=bodystack_e2e;Username=bodystack_user;Password=bodystack_pass'
process.env.ASPNETCORE_ENVIRONMENT = 'Development'

/** The real app in a real browser: `npm run test:e2e`. */
export default defineConfig({
  testDir: 'e2e',
  globalSetup: './e2e/createAccount.ts',
  forbidOnly: !!process.env.CI,
  retries: process.env.CI ? 1 : 0,
  reporter: process.env.CI ? 'github' : 'list',
  use: {
    baseURL: clientUrl,
    // The development certificate is not trusted everywhere.
    ignoreHTTPSErrors: true,
    locale: 'en-GB',
    trace: 'retain-on-failure',
  },
  projects: [{ name: 'chromium', use: devices['Desktop Chrome'] }],
  webServer: [
    {
      command: 'dotnet run --project ../BodyStack.Server --no-launch-profile',
      url: `${serverUrl}/api/health`,
      env: { ASPNETCORE_URLS: serverUrl },
      ignoreHTTPSErrors: true,
      timeout: 180_000,
    },
    {
      command: 'npm run dev -- --strictPort',
      url: clientUrl,
      env: { ASPNETCORE_URLS: serverUrl, DEV_SERVER_PORT: new URL(clientUrl).port },
      ignoreHTTPSErrors: true,
    },
  ],
})
