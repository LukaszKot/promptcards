import { randomUUID } from 'node:crypto'
import { expect, type Page } from '@playwright/test'
import { callApi } from './api.ts'
import { issueToken, test } from './fixtures.ts'

type Decks = { decks: { id: string; counts: { total: number } }[] }
type Created = {
  results: { cardId: string; prompts: { id: string; ordinal: number }[] }[]
}
type Card = { prompts: { id: string; ordinal: number; state: string }[] }
type Pack = { packs: { queue: { promptId: string; kind: string }[] }[] }

const png =
  'iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg=='

test('a card of each type is added', async ({ page, signIn }) => {
  const token = await openAs(page, signIn, '/cards/new')

  for (const type of ['Basic', 'Basic + Reverse', 'Basic (optional reverse)']) {
    await chooseType(page, type)
    await page.getByRole('textbox', { name: 'Front' }).fill(`Q ${type}`)
    await page.getByRole('textbox', { name: 'Back' }).fill('A')
    if (type === 'Basic (optional reverse)') {
      await page.getByRole('checkbox', { name: 'Add reverse' }).check()
    }
    await page.getByRole('button', { name: 'Add', exact: true }).click()
    await expect(page.getByRole('textbox', { name: 'Front' })).toHaveText('')
  }

  await chooseType(page, 'Cloze')
  const text = page.getByRole('textbox', { name: 'Text' })
  await text.fill('Paris')
  await text.press('ControlOrMeta+a')
  await text.press('ControlOrMeta+Shift+c')
  await expect(text).toHaveText('{{c1::Paris}}')
  await expect(page.getByRole('region', { name: 'Preview' })).toContainText(
    '[...]',
  )
  await text.press('ControlOrMeta+Enter')
  await expect(text).toHaveText('')

  const { decks } = await callApi<Decks>(token, '/api/decks')
  expect(decks[0].counts.total).toBe(6)

  await text.fill('{{C1::paris}}')
  await expect(page.getByRole('link', { name: 'Open it' })).toBeVisible()
})

test('a pasted image is shown in the preview', async ({ page, signIn }) => {
  await openAs(page, signIn, '/cards/new')
  await page.getByRole('textbox', { name: 'Back' }).fill('A')
  const front = page.getByRole('textbox', { name: 'Front' })

  await front.evaluate((element, base64) => {
    const bytes = Uint8Array.from(atob(base64), (char) => char.charCodeAt(0))
    const clipboardData = new DataTransfer()
    clipboardData.items.add(new File([bytes], 'a.png', { type: 'image/png' }))
    element.dispatchEvent(
      new ClipboardEvent('paste', {
        clipboardData,
        bubbles: true,
        cancelable: true,
      }),
    )
  }, png)

  await expect(front).toContainText('![](media:')
  const image = page.getByRole('region', { name: 'Preview' }).locator('img')
  await expect
    .poll(() =>
      image
        .first()
        .evaluate((element) => (element as HTMLImageElement).naturalWidth),
    )
    .toBe(1)
})

test('an edit warns, then puts the prompt at the front of the new queue', async ({
  page,
  signIn,
}) => {
  const token = await openAs(page, signIn, '/decks')
  const { decks } = await callApi<Decks>(token, '/api/decks')
  const deckId = decks[0].id
  const [older, edited] = await createCards(token, deckId, [
    { type: 'basic', fields: { front: 'Older', back: 'A' } },
    { type: 'basic', fields: { front: 'Edited', back: 'A' } },
  ])
  const promptId = edited.prompts[0].id
  await callApi(token, '/api/study/answers', [
    {
      clientEventId: randomUUID(),
      promptId,
      contentVersion: 1,
      rating: 'good',
      answeredAt: new Date().toISOString(),
      durationMs: 1000,
      deviceId: 'e2e',
    },
  ])
  expect(await statesOf(token, edited.cardId)).toEqual(['learning'])

  await page.goto(`/cards/${edited.cardId}/edit`)
  await page.getByRole('textbox', { name: 'Back' }).fill('B')
  await page.getByRole('button', { name: 'Save' }).click()
  const dialog = page.getByRole('dialog')
  await expect(dialog).toContainText(
    'Saving will restart learning for 1 prompt.',
  )
  await dialog.getByRole('button', { name: 'Cancel' }).click()
  await expect(dialog).toBeHidden()
  expect(await statesOf(token, edited.cardId)).toEqual(['learning'])

  await page.getByRole('button', { name: 'Save' }).click()
  await dialog.getByRole('button', { name: 'Save' }).click()
  await expect(page.getByText('Saved.')).toBeVisible()

  expect(await statesOf(token, edited.cardId)).toEqual(['new'])
  const { packs } = await callApi<Pack>(
    token,
    `/api/study/pack?deckId=${deckId}`,
  )
  expect(packs[0].queue.map((item) => item.promptId)).toEqual([
    promptId,
    older.prompts[0].id,
  ])
})

test('removing a cloze number warns that its prompt is deleted', async ({
  page,
  signIn,
}) => {
  const token = await openAs(page, signIn, '/decks')
  const { decks } = await callApi<Decks>(token, '/api/decks')
  const [card] = await createCards(token, decks[0].id, [
    { type: 'cloze', fields: { text: '{{c1::a}} {{c2::b}}' } },
  ])

  await page.goto(`/cards/${card.cardId}/edit`)
  await page.getByRole('textbox', { name: 'Text' }).fill('{{c1::a}} b')
  await page.getByRole('button', { name: 'Save' }).click()
  const dialog = page.getByRole('dialog')
  await expect(dialog).toContainText(
    'Saving will delete 1 prompt and its history.',
  )
  await expect(dialog).not.toContainText('restart')
  await dialog.getByRole('button', { name: 'Save' }).click()
  await expect(page.getByText('Saved.')).toBeVisible()

  expect(await statesOf(token, card.cardId)).toEqual(['new'])
})

async function openAs(
  page: Page,
  signIn: () => Promise<{ id: string; name: string }>,
  path: string,
) {
  const user = await signIn()
  await expect(page.getByRole('link', { name: 'Default' })).toBeVisible({
    timeout: 30_000,
  })
  await page.goto(path)
  return issueToken(user)
}

async function chooseType(page: Page, type: string) {
  await page.getByRole('combobox', { name: 'Type' }).click()
  await page.getByRole('option', { name: type, exact: true }).click()
}

async function createCards(
  token: string,
  deckId: string,
  cards: { type: string; fields: object }[],
) {
  const { results } = await callApi<Created>(token, '/api/cards', {
    cards: cards.map((card) => ({ deckId, ...card })),
  })
  return results
}

async function statesOf(token: string, cardId: string) {
  const { prompts } = await callApi<Card>(token, `/api/cards/${cardId}`)
  return prompts.map(({ state }) => state)
}
