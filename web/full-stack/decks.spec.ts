import { expect, type Page } from '@playwright/test'
import { issueToken, test } from './fixtures.ts'
import { apiPort } from './settings.ts'

test('a nested deck follows the limits of its new preset', async ({
  page,
  signIn,
}) => {
  const user = await signIn()
  await expect(page.getByRole('link', { name: 'Default' })).toBeVisible({
    timeout: 30_000,
  })

  await page.getByRole('button', { name: 'Add deck' }).click()
  await page.getByRole('textbox', { name: 'Name' }).fill('Languages::Spanish')
  await page.getByRole('button', { name: 'Add', exact: true }).click()
  await expect(page.getByRole('link', { name: 'Spanish' })).toBeVisible()

  const token = await issueToken(user)
  await addCards(token, 'Spanish', 3)
  await page.reload()
  await expectNew(page, 'Languages', 3)
  await expectNew(page, 'Spanish', 3)

  await page.getByRole('button', { name: 'Actions for Spanish' }).click()
  await page.getByRole('menuitem', { name: 'Options' }).click()
  await page.getByRole('button', { name: 'New preset' }).click()
  const dialog = page.getByRole('dialog')
  await dialog.getByRole('textbox').fill('One a day')
  await dialog.getByRole('button', { name: 'Create' }).click()
  await expect(page.getByRole('combobox', { name: 'Preset' })).toHaveText(
    'One a day',
  )
  await page.getByRole('textbox', { name: 'New prompts per day' }).fill('1')
  await page.getByRole('button', { name: 'Save' }).click()
  await expect(
    page.getByRole('button', { name: 'Discard changes' }),
  ).toBeHidden()

  await page.goto('/decks')
  await expectNew(page, 'Languages', 1)
  await expectNew(page, 'Spanish', 1)
})

async function expectNew(page: Page, deck: string, count: number) {
  const row = page.getByRole('row').filter({
    has: page.getByRole('link', { name: deck, exact: true }),
  })
  await expect(row.getByRole('cell').nth(1)).toHaveText(String(count))
}

async function addCards(token: string, deckName: string, count: number) {
  const { decks } = (await callApi(token, '/api/decks')) as {
    decks: { id: string; name: string }[]
  }
  const deckId = decks.find(({ name }) => name === deckName)!.id
  await callApi(token, '/api/cards', {
    cards: Array.from({ length: count }, (_, index) => ({
      deckId,
      type: 'basic',
      fields: { front: `Question ${index}`, back: 'Answer' },
    })),
  })
}

async function callApi(token: string, path: string, body?: object) {
  const response = await fetch(`http://localhost:${apiPort}${path}`, {
    method: body ? 'POST' : 'GET',
    headers: {
      Authorization: `Bearer ${token}`,
      'Content-Type': 'application/json',
    },
    body: body && JSON.stringify(body),
  })
  expect(response.ok).toBe(true)
  return response.json()
}
