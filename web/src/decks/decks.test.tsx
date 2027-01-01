import {
  fireEvent,
  screen,
  waitFor,
  waitForElementToBeRemoved,
  within,
} from '@testing-library/react'
import { beforeEach, describe, expect, it } from 'vitest'
import { deck, FakeApi, tightPreset } from '../test/fakeApi'
import { renderShell } from '../test/renderShell'

let api: FakeApi

beforeEach(() => {
  api = new FakeApi()
  api.decks = [
    deck('Languages', {
      counts: { new: 3, learning: 2, due: 1, total: 9, buried: 4 },
    }),
    deck('Default', { isDefault: true, parentId: 'languages' }),
    deck('Spanish', { parentId: 'languages' }),
    deck('Work'),
  ]
})

async function choose(deckName: string, action: string) {
  fireEvent.click(
    await screen.findByRole('button', { name: `Actions for ${deckName}` }),
  )
  fireEvent.click(await screen.findByRole('menuitem', { name: action }))
}

function type(label: string, value: string) {
  fireEvent.change(screen.getByRole('textbox', { name: label }), {
    target: { value },
  })
}

function press(name: string) {
  fireEvent.click(screen.getByRole('button', { name }))
}

describe('the decks list', () => {
  it('shows the counts of each deck', async () => {
    renderShell('/decks')

    const row = await screen.findByRole('row', { name: /Languages/ })

    const cells = within(row).getAllByRole('cell')
    expect(cells.slice(1, 4).map((cell) => cell.textContent)).toEqual([
      '3',
      '2',
      '1',
    ])
  })

  it('remembers a collapsed deck', async () => {
    const { unmount } = renderShell('/decks')
    fireEvent.click(
      await screen.findByRole('button', { name: 'Collapse Languages' }),
    )
    expect(screen.queryByRole('link', { name: 'Spanish' })).toBeNull()
    unmount()

    renderShell('/decks')
    fireEvent.click(
      await screen.findByRole('button', { name: 'Expand Languages' }),
    )

    expect(screen.getByRole('link', { name: 'Spanish' })).toBeTruthy()
  })

  it('tells a new user that the first deck is on its way', async () => {
    api.decks = []
    renderShell('/decks')

    expect(await screen.findByText(/setting up your first deck/i)).toBeTruthy()
  })

  it('adds a deck by its path', async () => {
    renderShell('/decks')
    fireEvent.click(await screen.findByRole('button', { name: 'Add deck' }))
    type('Name', 'Languages::French')
    press('Add')

    await waitForElementToBeRemoved(() => screen.queryByRole('dialog'))
    expect(api.writes).toEqual([
      {
        method: 'POST',
        path: '/api/decks',
        body: { name: 'Languages::French' },
      },
    ])
  })

  it('renames a deck', async () => {
    renderShell('/decks')
    await choose('Work', 'Rename')
    type('Name', 'Office')
    press('Rename')

    await waitFor(() =>
      expect(api.writes).toEqual([
        { method: 'PATCH', path: '/api/decks/work', body: { name: 'Office' } },
      ]),
    )
  })

  it('keeps the dialog open with the reason when the API refuses', async () => {
    api.refusal = 'Another deck in the same place already has this name.'
    renderShell('/decks')
    await choose('Work', 'Rename')
    type('Name', 'Languages')
    press('Rename')

    const dialog = await screen.findByRole('dialog')
    expect(await within(dialog).findByText(api.refusal)).toBeTruthy()
  })

  it('offers only places a deck can move to', async () => {
    renderShell('/decks')
    await choose('Languages', 'Move')
    fireEvent.mouseDown(screen.getByRole('combobox', { name: 'Move to' }))

    const options = await screen.findAllByRole('option')
    expect(options.map((option) => option.textContent)).toEqual([
      'Top level',
      'Work',
    ])
  })

  it('moves a deck to the top level', async () => {
    renderShell('/decks')
    await choose('Spanish', 'Move')
    fireEvent.mouseDown(screen.getByRole('combobox', { name: 'Move to' }))
    fireEvent.click(await screen.findByRole('option', { name: 'Top level' }))
    press('Move')

    await waitFor(() =>
      expect(api.writes).toEqual([
        {
          method: 'PATCH',
          path: '/api/decks/spanish',
          body: { parentId: null },
        },
      ]),
    )
  })

  it('deletes a deck after a confirmation', async () => {
    renderShell('/decks')
    await choose('Work', 'Delete')
    expect(api.writes).toEqual([])
    press('Delete')

    await waitFor(() =>
      expect(api.writes).toEqual([
        { method: 'DELETE', path: '/api/decks/work', body: null },
      ]),
    )
  })

  it.each(['Default', 'Languages'])('cannot delete %s', async (name) => {
    renderShell('/decks')
    fireEvent.click(
      await screen.findByRole('button', { name: `Actions for ${name}` }),
    )

    const item = await screen.findByRole('menuitem', { name: 'Delete' })
    expect(item.getAttribute('aria-disabled')).toBe('true')
  })
})

describe('the deck overview', () => {
  it('studies and unburies a deck', async () => {
    renderShell('/decks/languages')

    const study = await screen.findByRole('link', { name: 'Study now' })
    expect(study.getAttribute('href')).toBe('/decks/languages/study')
    press('Unbury 4')

    await waitFor(() =>
      expect(api.writes).toEqual([
        {
          method: 'POST',
          path: '/api/decks/languages/unbury',
          body: null,
        },
      ]),
    )
  })

  it('has nothing to study or unbury in an empty deck', async () => {
    renderShell('/decks/work')

    const study = await screen.findByRole('link', { name: 'Study now' })
    expect(study.getAttribute('aria-disabled')).toBe('true')
    expect(screen.queryByRole('button', { name: /Unbury/ })).toBeNull()
  })

  it('clears the description', async () => {
    api.decks[3].description = 'Things to know'
    renderShell('/decks/work')
    await screen.findByText('Things to know')
    press('Edit description')
    type('Description', '')
    press('Save')

    await waitFor(() =>
      expect(api.writes).toEqual([
        {
          method: 'PATCH',
          path: '/api/decks/work',
          body: { description: '' },
        },
      ]),
    )
  })

  it('says when the deck does not exist', async () => {
    renderShell('/decks/unknown')

    expect(
      await screen.findByText('This deck doesn’t exist or is in Trash.'),
    ).toBeTruthy()
  })
})

describe('the deck options', () => {
  it('switches the deck to another preset at once', async () => {
    renderShell('/decks/work/options')
    fireEvent.mouseDown(await screen.findByRole('combobox', { name: 'Preset' }))
    fireEvent.click(
      await screen.findByRole('option', { name: tightPreset.name }),
    )

    await waitFor(() =>
      expect(api.writes).toEqual([
        {
          method: 'PATCH',
          path: '/api/decks/work',
          body: { presetId: tightPreset.id },
        },
      ]),
    )
  })

  it('does not switch while there are unsaved changes', async () => {
    renderShell('/decks/work/options')
    const picker = await screen.findByRole('combobox', { name: 'Preset' })
    type('New prompts per day', '5')

    expect(picker.getAttribute('aria-disabled')).toBe('true')
  })

  it('uses a new preset for the deck', async () => {
    renderShell('/decks/work/options')
    await screen.findByRole('combobox', { name: 'Preset' })
    press('New preset')
    const dialog = screen.getByRole('dialog')
    fireEvent.change(within(dialog).getByRole('textbox'), {
      target: { value: 'Exam' },
    })
    fireEvent.click(within(dialog).getByRole('button', { name: 'Create' }))

    await waitFor(() =>
      expect(api.writes).toEqual([
        { method: 'POST', path: '/api/presets', body: { name: 'Exam' } },
        {
          method: 'PATCH',
          path: '/api/decks/work',
          body: { presetId: 'created' },
        },
      ]),
    )
  })
})
