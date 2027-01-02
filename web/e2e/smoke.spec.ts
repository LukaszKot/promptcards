import { expect, type Page } from '@playwright/test'
import { ada, grace, test } from './fixtures.ts'

function heading(page: Page, name: string) {
  return page.getByRole('heading', { level: 1, name })
}

test('a user signs in and sees the Decks page', async ({
  page,
  signIn,
}, testInfo) => {
  await signIn()

  await expect(page).toHaveURL('/decks')
  await expect(heading(page, 'Decks')).toBeVisible()
  await expect(page.getByRole('link', { name: 'Default' })).toBeVisible()
  if (testInfo.project.name === 'phone') {
    await page.getByRole('button', { name: 'Open menu' }).click()
  }
  await expect(page.getByText('Ada Lovelace')).toBeVisible()
})

test('signing in on a deep link returns to it', async ({ page, signIn }) => {
  await signIn('/browse')

  await expect(heading(page, 'Browse')).toBeVisible()
  await expect(page).toHaveURL('/browse')
})

for (const user of [ada, grace]) {
  test(`${user.name} can sign in after Ada's session expired`, async ({
    page,
    server,
    signIn,
  }, testInfo) => {
    await signIn()
    await expect(heading(page, 'Decks')).toBeVisible()
    server.expireSession()
    await page.reload()

    server.user = user
    await page.getByRole('button', { name: 'Sign in' }).click()

    await expect(heading(page, 'Decks')).toBeVisible()
    if (testInfo.project.name === 'phone') {
      await page.getByRole('button', { name: 'Open menu' }).click()
    }
    await expect(page.getByText(user.name)).toBeVisible()
  })
}

test('a chosen theme survives a reload', async ({ page, signIn }) => {
  await page.emulateMedia({ colorScheme: 'light' })
  await signIn('/settings')

  await page.getByRole('radio', { name: 'Dark' }).check()
  await expect.poll(() => colorScheme(page)).toBe('dark')
  await page.reload()

  await expect(page.getByRole('radio', { name: 'Dark' })).toBeChecked()
  await expect.poll(() => colorScheme(page)).toBe('dark')
})

test('the system theme follows the device', async ({ page, signIn }) => {
  await page.emulateMedia({ colorScheme: 'dark' })
  await signIn()
  await expect(heading(page, 'Decks')).toBeVisible()
  await expect.poll(() => colorScheme(page)).toBe('dark')

  await page.emulateMedia({ colorScheme: 'light' })

  await expect.poll(() => colorScheme(page)).toBe('light')
})

test('the app shell opens offline', async ({ page, context, signIn }) => {
  await signIn()
  await expect(heading(page, 'Decks')).toBeVisible()
  await page.evaluate(() => navigator.serviceWorker.ready)

  await context.setOffline(true)
  await page.goto('/browse')

  await expect(heading(page, 'Browse')).toBeVisible()
})

async function colorScheme(page: Page) {
  return page.evaluate(
    () => getComputedStyle(document.documentElement).colorScheme,
  )
}
