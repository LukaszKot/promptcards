import { expect } from '@playwright/test'
import { test } from './fixtures.ts'

test('a user signs in and sees their name from the API', async ({
  page,
  signIn,
}, testInfo) => {
  const user = await signIn()

  await expect(page).toHaveURL('/decks')
  await expect(
    page.getByRole('heading', { level: 1, name: 'Decks' }),
  ).toBeVisible()
  if (testInfo.project.name === 'phone') {
    await page.getByRole('button', { name: 'Open menu' }).click()
  }
  await expect(page.getByText(user.name)).toBeVisible()
})
