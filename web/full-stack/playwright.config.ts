import { defineConfig } from '@playwright/test'
import { apiPort, blobPort, webOrigin, webPort } from './settings.ts'

const outDir = 'dist-full-stack'

export default defineConfig({
  testDir: '.',
  globalSetup: './stack.ts',
  outputDir: '../test-results',
  forbidOnly: !!process.env.CI,
  reporter: process.env.CI
    ? [
        ['list'],
        ['html', { open: 'never', outputFolder: '../playwright-report' }],
      ]
    : 'list',
  use: {
    baseURL: webOrigin,
    browserName: 'chromium',
    launchOptions: {
      args: [`--host-resolver-rules=MAP azurite:10000 localhost:${blobPort}`],
    },
    trace: 'retain-on-failure',
  },
  projects: [
    {
      name: 'desktop',
      use: { viewport: { width: 1280, height: 800 } },
    },
    {
      name: 'phone',
      use: {
        viewport: { width: 390, height: 844 },
        isMobile: true,
        hasTouch: true,
      },
    },
  ],
  webServer: {
    command: `npx vite build --outDir ${outDir} && npx vite preview --outDir ${outDir} --port ${webPort} --strictPort`,
    cwd: '..',
    url: webOrigin,
    env: {
      VITE_AUTH_CLIENT_ID: '00000000-0000-0000-0000-000000000000',
      VITE_AUTH_AUTHORITY: 'https://login.example.test/smoke-test',
      VITE_API_SCOPE: 'api://smoke-test/access_as_user',
      VITE_API_BASE_URL: `http://localhost:${apiPort}`,
    },
  },
})
