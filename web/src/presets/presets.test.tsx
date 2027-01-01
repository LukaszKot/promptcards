import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, expect, it } from 'vitest'
import { deck, defaultPreset, FakeApi, tightPreset } from '../test/fakeApi'
import { renderShell } from '../test/renderShell'

let api: FakeApi

beforeEach(() => {
  api = new FakeApi()
  api.decks.push(
    deck('Languages', { presetId: tightPreset.id }),
    deck('Spanish', { presetId: tightPreset.id, parentId: 'languages' }),
  )
})

function field(name: string) {
  return screen.findByRole('textbox', { name })
}

function button(name: string) {
  return screen.getByRole<HTMLButtonElement>('button', { name })
}

it('opens from the list in Settings', async () => {
  renderShell('/settings')

  fireEvent.click(await screen.findByRole('link', { name: tightPreset.name }))

  expect(
    await screen.findByRole('heading', { level: 1, name: tightPreset.name }),
  ).toBeTruthy()
})

it('lists the decks that use the preset', async () => {
  renderShell(`/presets/${tightPreset.id}`)

  const list = await screen.findByRole('list', { name: 'Used by' })

  expect(
    within(list)
      .getAllByRole('link')
      .map((link) => link.textContent),
  ).toEqual(['Languages', 'Languages::Spanish'])
})

it('saves only what changed', async () => {
  renderShell(`/presets/${tightPreset.id}`)
  fireEvent.change(await field('New prompts per day'), {
    target: { value: '5' },
  })
  fireEvent.click(
    screen.getByRole('switch', { name: 'New prompts ignore the review limit' }),
  )
  fireEvent.click(button('Save'))

  await waitFor(() =>
    expect(api.writes).toEqual([
      {
        method: 'PATCH',
        path: `/api/presets/${tightPreset.id}`,
        body: { options: { newPerDay: 5, newIgnoresReviewLimit: true } },
      },
    ]),
  )
})

it('explains a wrong value and does not save it', async () => {
  renderShell(`/presets/${tightPreset.id}`)
  const steps = await field('Learning steps')
  expect(button('Save').disabled).toBe(true)

  fireEvent.change(steps, { target: { value: '10' } })

  expect(steps.getAttribute('aria-invalid')).toBe('true')
  expect(screen.getByText(/whole numbers with a unit/)).toBeTruthy()
  expect(button('Save').disabled).toBe(true)
})

it('shows why the API refused the changes', async () => {
  api.refusal = 'Something else changed the data first.'
  renderShell(`/presets/${tightPreset.id}`)
  fireEvent.change(await field('Name'), { target: { value: 'Exam' } })
  fireEvent.click(button('Save'))

  expect(await screen.findByText(api.refusal)).toBeTruthy()
  expect(((await field('Name')) as HTMLInputElement).value).toBe('Exam')
})

it('deletes a preset after a confirmation and returns to Settings', async () => {
  renderShell(`/presets/${tightPreset.id}`)
  await field('Name')
  fireEvent.click(button('Delete preset'))
  expect(api.writes).toEqual([])
  fireEvent.click(button('Delete'))

  expect(
    await screen.findByRole('heading', { level: 1, name: 'Settings' }),
  ).toBeTruthy()
  expect(api.writes).toEqual([
    {
      method: 'DELETE',
      path: `/api/presets/${tightPreset.id}`,
      body: null,
    },
  ])
})

it('does not offer to delete the Default preset', async () => {
  renderShell(`/presets/${defaultPreset.id}`)
  await field('Name')

  expect(screen.queryByRole('button', { name: 'Delete preset' })).toBeNull()
})
