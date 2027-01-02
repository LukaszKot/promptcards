import { EditorView } from '@codemirror/view'
import {
  act,
  createEvent,
  fireEvent,
  screen,
  waitFor,
  within,
} from '@testing-library/react'
import { beforeEach, describe, expect, it } from 'vitest'
import { card, deck, FakeApi } from '../test/fakeApi'
import { renderShell } from '../test/renderShell'

const mediaId = '0197d1c2-0000-7000-8000-000000000001'
const slow = { timeout: 3000 }

let api: FakeApi

beforeEach(() => {
  api = new FakeApi()
  api.decks = [
    deck('Default', { isDefault: true }),
    deck('Languages'),
    deck('Spanish', { parentId: 'languages' }),
  ]
  api.tags = ['grammar', 'verbs::irregular']
})

function field(name: string) {
  return screen.findByRole('textbox', { name }, slow)
}

async function editorOf(name: string) {
  return EditorView.findFromDOM(await field(name))!
}

async function type(name: string, text: string) {
  const view = await editorOf(name)
  act(() =>
    view.dispatch({
      changes: { from: 0, to: view.state.doc.length, insert: text },
      selection: { anchor: text.length },
    }),
  )
}

async function textOf(name: string) {
  return (await editorOf(name)).state.doc.toString()
}

async function choose(label: string, option: string) {
  fireEvent.mouseDown(
    await screen.findByRole('combobox', { name: label }, slow),
  )
  fireEvent.click(await screen.findByRole('option', { name: option }))
}

function press(name: string) {
  fireEvent.click(screen.getByRole('button', { name }))
}

function unload() {
  const event = new Event('beforeunload', { cancelable: true })
  window.dispatchEvent(event)
  return event
}

describe('adding a card', () => {
  it('sends the chosen deck, type, fields and tags', async () => {
    renderShell('/cards/new')
    await choose('Deck', 'Languages::Spanish')
    await choose('Type', 'Basic (optional reverse)')
    await type('Front', 'dog')
    await type('Back', 'perro')
    fireEvent.click(screen.getByRole('checkbox', { name: 'Add reverse' }))
    const tags = screen.getByRole('combobox', { name: 'Tags' })
    fireEvent.change(tags, { target: { value: 'irreg' } })
    fireEvent.click(
      await screen.findByRole('option', { name: 'verbs::irregular' }),
    )
    fireEvent.change(tags, { target: { value: 'animals' } })
    press('Add')

    await waitFor(() => expect(api.writes).toHaveLength(1))

    expect(api.writes[0]).toEqual({
      method: 'POST',
      path: '/api/cards',
      body: {
        cards: [
          {
            deckId: 'spanish',
            type: 'basicOptionalReverse',
            fields: { front: 'dog', back: 'perro', addReverse: true },
            tags: ['verbs::irregular', 'animals'],
          },
        ],
      },
    })
  })

  it('clears the fields and keeps the deck, type and tags for the next card', async () => {
    renderShell('/cards/new')
    await choose('Type', 'Cloze')
    await type('Text', '{{c1::dog}}')
    const tags = screen.getByRole('combobox', { name: 'Tags' })
    fireEvent.change(tags, { target: { value: 'animals' } })
    fireEvent.keyDown(await field('Text'), { key: 'Enter', ctrlKey: true })

    expect(await screen.findByText('Card added.')).toBeTruthy()

    expect(await textOf('Text')).toBe('')
    expect(screen.getByRole('combobox', { name: 'Type' }).textContent).toBe(
      'Cloze',
    )
    expect(screen.getByRole('button', { name: 'animals' })).toBeTruthy()
    expect(unload().defaultPrevented).toBe(false)
  })

  it('keeps the text when the card is refused', async () => {
    api.created = {
      status: 'invalid',
      error: { code: 'cloze.empty', message: 'A cloze deletion has no text.' },
    }
    renderShell('/cards/new')
    await type('Front', 'dog')
    await type('Back', 'perro')
    press('Add')

    expect(
      await screen.findByText('A cloze deletion has no text.'),
    ).toBeTruthy()
    expect(await textOf('Front')).toBe('dog')
  })

  it('cannot be saved without the required fields', async () => {
    renderShell('/cards/new')
    await type('Front', 'dog')

    expect(
      screen.getByRole<HTMLButtonElement>('button', { name: 'Add' }).disabled,
    ).toBe(true)
    expect(screen.getByText('Fill in Back to see the preview.')).toBeTruthy()
  })

  it('warns about a duplicate before the other fields are filled', async () => {
    api.duplicateOf = 'other'
    renderShell('/cards/new')
    await type('Front', 'dog')

    const link = await screen.findByRole('link', { name: 'Open it' }, slow)

    expect(link.getAttribute('href')).toBe('/cards/other/edit')
    expect(api.duplicateChecks.at(-1)).toEqual({
      type: 'basic',
      firstField: 'dog',
    })
  })
})

describe('the cloze button', () => {
  async function typeAndSelect() {
    renderShell('/cards/new')
    await choose('Type', 'Cloze')
    await type('Text', '{{c1::a}} dog')
    const view = await editorOf('Text')
    act(() => view.dispatch({ selection: { anchor: 10, head: 13 } }))
  }

  it('wraps the selection with the next number', async () => {
    await typeAndSelect()
    press('Cloze')
    expect(await textOf('Text')).toBe('{{c1::a}} {{c2::dog}}')
  })

  it('has a shortcut that works when Alt changes the character', async () => {
    await typeAndSelect()
    fireEvent.keyDown(await field('Text'), {
      key: 'Ç',
      code: 'KeyC',
      metaKey: true,
      shiftKey: true,
      altKey: true,
    })
    expect(await textOf('Text')).toBe('{{c1::a}} {{c1::dog}}')
  })

  it('is only for Cloze cards', async () => {
    renderShell('/cards/new')
    await field('Front')

    expect(screen.queryByRole('button', { name: 'Cloze' })).toBeNull()
  })
})

describe('images', () => {
  const image = new File(['x'], 'cat.png', { type: 'image/png' })

  async function paste(clipboardData: object) {
    const target = await field('Front')
    const event = createEvent.paste(target, { clipboardData })
    fireEvent(target, event)
  }

  it('are uploaded and linked where they were pasted', async () => {
    renderShell('/cards/new')
    await type('Front', 'A cat: ')
    await paste({ files: [image], getData: () => '' })

    await waitFor(async () =>
      expect(await textOf('Front')).toBe(`A cat: ![](media:${mediaId})`),
    )
  })

  it('are ignored when text was copied with them', async () => {
    renderShell('/cards/new')
    await paste({ files: [image], getData: () => 'cells' })

    expect(api.uploads).toBe(0)
  })

  it('show why an upload was refused', async () => {
    api.refusal = 'You have used all of your 1 GB for images.'
    renderShell('/cards/new')
    await paste({ files: [image], getData: () => '' })

    expect(
      await screen.findByText('You have used all of your 1 GB for images.'),
    ).toBeTruthy()
  })

  it('are loaded with the access token for the preview', async () => {
    api.preview.prompts = [
      {
        ordinal: 1,
        question: `<p><img src="media:${mediaId}" alt="cat"></p>`,
        answer: '<p>A</p>',
        change: 'created',
      },
    ]
    renderShell('/cards/new')
    await type('Front', `![cat](media:${mediaId})`)
    await type('Back', 'A')

    await waitFor(
      () =>
        expect(screen.getByAltText<HTMLImageElement>('cat').src).toMatch(
          /^data:image\/png/,
        ),
      slow,
    )
  })
})

describe('the preview', () => {
  it('shows each prompt', async () => {
    renderShell('/cards/new')
    await type('Front', 'dog')
    await type('Back', 'perro')

    const preview = screen.getByRole('region', { name: 'Preview' })

    expect(
      await within(preview).findByText('Rendered question', {}, slow),
    ).toBeTruthy()
    expect(within(preview).getByText('Rendered answer')).toBeTruthy()
    expect(api.previews.at(-1)).toEqual({
      type: 'basic',
      fields: { front: 'dog', back: 'perro', addReverse: false },
    })
  })

  it('shows why a card cannot be rendered', async () => {
    api.previewRefusal = "A cloze deletion isn't closed."
    renderShell('/cards/new')
    await choose('Type', 'Cloze')
    await type('Text', '{{c1::dog')

    expect(
      await screen.findByText("A cloze deletion isn't closed.", {}, slow),
    ).toBeTruthy()
  })
})

describe('editing a card', () => {
  beforeEach(() => {
    api.card = card({ tags: ['grammar'] })
  })

  it('warns before learning restarts, and saves only after confirming', async () => {
    api.preview.prompts = [1, 2].map((ordinal) => ({
      ordinal,
      question: 'Q',
      answer: 'A',
      change: 'reset',
    }))
    renderShell('/cards/1/edit')
    await type('Back', 'gato')
    press('Save')

    let dialog = await screen.findByRole('dialog')
    expect(
      within(dialog).getByText('Saving will restart learning for 2 prompts.'),
    ).toBeTruthy()
    fireEvent.click(within(dialog).getByRole('button', { name: 'Cancel' }))
    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
    expect(api.writes).toEqual([])
    expect(await textOf('Back')).toBe('gato')

    press('Save')
    dialog = await screen.findByRole('dialog')
    fireEvent.click(within(dialog).getByRole('button', { name: 'Save' }))

    expect(await screen.findByText('Saved.')).toBeTruthy()
    expect(api.writes).toEqual([
      {
        method: 'PATCH',
        path: '/api/cards/1',
        body: {
          fields: { front: 'dog', back: 'gato', addReverse: false },
          expectedUpdatedAt: api.card.updatedAt,
        },
      },
    ])
    expect(unload().defaultPrevented).toBe(false)
  })

  it('warns when a prompt and its history would be deleted', async () => {
    api.preview = {
      prompts: [
        { ordinal: 1, question: 'Q', answer: 'A', change: 'unchanged' },
      ],
      removedOrdinals: [2],
      duplicateOf: null,
    }
    renderShell('/cards/1/edit')
    await type('Back', 'gato')
    press('Save')

    const dialog = await screen.findByRole('dialog')

    expect(dialog.textContent).toContain(
      'Saving will delete 1 prompt and its history.',
    )
    expect(dialog.textContent).not.toContain('restart')
  })

  it('saves tags without a warning or a preview of the change', async () => {
    renderShell('/cards/1/edit')
    fireEvent.change(
      await screen.findByRole('combobox', { name: 'Tags' }, slow),
      { target: { value: 'animals' } },
    )
    press('Save')

    await screen.findByText('Saved.')

    expect(api.writes.map(({ body }) => body)).toEqual([
      {
        tags: ['grammar', 'animals'],
        expectedUpdatedAt: api.card.updatedAt,
      },
    ])
  })

  it('sends the new version with the next save', async () => {
    renderShell('/cards/1/edit')
    await choose('Deck', 'Languages')
    press('Save')
    await screen.findByText('Saved.')
    await choose('Deck', 'Default')
    press('Save')

    await waitFor(() => expect(api.writes).toHaveLength(2))

    expect(api.writes[1].body).toEqual({
      deckId: 'default',
      expectedUpdatedAt: api.updatedAt,
    })
  })

  it('keeps the text when the card changed in the meantime', async () => {
    api.refusal = 'The card was changed.'
    renderShell('/cards/1/edit')
    await type('Back', 'gato')
    press('Save')

    expect(await screen.findByText('The card was changed.')).toBeTruthy()
    expect(await textOf('Back')).toBe('gato')
  })

  it('has nothing to save until something changes', async () => {
    renderShell('/cards/1/edit')
    await field('Front')

    expect(
      screen.getByRole<HTMLButtonElement>('button', { name: 'Save' }).disabled,
    ).toBe(true)
  })
})

describe('unsaved text', () => {
  it('is kept when the user decides not to leave', async () => {
    renderShell('/cards/new')
    await type('Front', 'dog')
    fireEvent.click(screen.getByRole('link', { name: 'Browse' }))

    const dialog = await screen.findByRole('dialog', {
      name: 'Discard changes?',
    })
    fireEvent.click(
      within(dialog).getByRole('button', { name: 'Keep editing' }),
    )

    await waitFor(() => expect(screen.queryByRole('dialog')).toBeNull())
    expect(await textOf('Front')).toBe('dog')
  })

  it('is discarded when the user confirms', async () => {
    renderShell('/cards/new')
    await type('Front', 'dog')
    fireEvent.click(screen.getByRole('link', { name: 'Browse' }))
    fireEvent.click(await screen.findByRole('button', { name: 'Discard' }))

    expect(
      await screen.findByRole('heading', { level: 1, name: 'Browse' }),
    ).toBeTruthy()
  })

  it('makes the browser ask before a reload', async () => {
    renderShell('/cards/new')
    await field('Front')
    expect(unload().defaultPrevented).toBe(false)

    await type('Front', 'dog')

    expect(unload().defaultPrevented).toBe(true)
  })
})
