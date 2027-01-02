import { vi } from 'vitest'
import type { components } from '../api/schema'

type Deck = components['schemas']['DeckDetails']
type Preset = components['schemas']['PresetDetails']

type Card = components['schemas']['CardDetails']
type CreateCardResult = components['schemas']['CreateCardResult']
type CardPreview = components['schemas']['CardPreview']

type SentRequest = { method: string; path: string; body: unknown }

export const defaultPreset: Preset = {
  id: 'preset-default',
  name: 'Default',
  isDefault: true,
  options: {
    newPerDay: 20,
    reviewsPerDay: 200,
    newIgnoresReviewLimit: false,
    learningSteps: '1m 10m',
    relearningSteps: '10m',
    desiredRetention: 0.9,
    maximumInterval: 36500,
    leechThreshold: 8,
    leechAction: 'tagAndSuspend',
    buryNew: true,
    buryReviews: true,
    buryInterdayLearning: true,
    newMix: 'mixed',
    interdayLearningMix: 'mixed',
    fsrsParameters: Array.from({ length: 21 }, (_, index) => index / 10),
  },
}

export const tightPreset: Preset = {
  ...defaultPreset,
  id: 'preset-tight',
  name: 'Tight',
  isDefault: false,
}

export function deck(name: string, changes: Partial<Deck> = {}): Deck {
  return {
    id: name.toLowerCase(),
    parentId: null,
    name,
    description: null,
    presetId: defaultPreset.id,
    presetName: defaultPreset.name,
    isDefault: false,
    counts: { new: 0, learning: 0, due: 0, total: 0, buried: 0 },
    ...changes,
  }
}

export function card(changes: Partial<Card> = {}): Card {
  return {
    id: '1',
    deckId: 'default',
    type: 'basic',
    fields: {
      front: 'dog',
      back: 'perro',
      text: null,
      extra: null,
      addReverse: false,
    },
    tags: [],
    source: 'ui',
    createdAt: '2027-01-01T10:00:00+00:00',
    updatedAt: '2027-01-01T10:00:00+00:00',
    prompts: [],
    ...changes,
  }
}

export class FakeApi {
  decks: Deck[] = [deck('Default', { isDefault: true })]
  presets: Preset[] = [defaultPreset, tightPreset]
  writes: SentRequest[] = []
  refusal: string | null = null
  tags: string[] = []
  card = card()
  created: CreateCardResult = { status: 'created', cardId: 'created' }
  updatedAt = '2027-01-02T10:00:00+00:00'
  preview: CardPreview = {
    prompts: [
      {
        ordinal: 1,
        question: '<p>Rendered question</p>',
        answer: '<p>Rendered answer</p>',
        change: 'unchanged',
      },
    ],
    removedOrdinals: [],
    duplicateOf: null,
  }
  previewRefusal: string | null = null
  previews: unknown[] = []
  duplicateOf: string | null = null
  duplicateChecks: unknown[] = []
  uploads = 0

  constructor() {
    vi.stubGlobal(
      'fetch',
      vi.fn((request: Request) => this.answer(request)),
    )
  }

  private async answer(request: Request) {
    const path = new URL(request.url).pathname
    if (request.method === 'GET') {
      return this.read(path)
    }
    if (path === '/api/cards/preview') {
      this.previews.push(await request.json())
      return this.previewRefusal
        ? Response.json({ detail: this.previewRefusal }, { status: 400 })
        : Response.json(this.preview)
    }
    if (path === '/api/cards/duplicate-check') {
      this.duplicateChecks.push(await request.json())
      return Response.json({ duplicateOf: this.duplicateOf })
    }
    if (path === '/api/media') {
      this.uploads += 1
      const id = '0197d1c2-0000-7000-8000-000000000001'
      return this.refusal
        ? Response.json({ detail: this.refusal }, { status: 409 })
        : Response.json({ id, markdown: `![](media:${id})` })
    }
    const text = await request.text()
    this.writes.push({
      method: request.method,
      path,
      body: text ? JSON.parse(text) : null,
    })
    if (this.refusal) {
      return Response.json({ detail: this.refusal }, { status: 409 })
    }
    if (path === '/api/cards') {
      return Response.json({ results: [this.created] })
    }
    if (path.startsWith('/api/cards/')) {
      return Response.json({
        updatedAt: this.updatedAt,
        resetPrompts: [],
        createdPrompts: [],
        removedPrompts: [],
      })
    }
    return request.method === 'PATCH' || path.endsWith('/unbury')
      ? new Response(null, { status: 204 })
      : Response.json({ id: 'created', decks: 1, cards: 0 })
  }
  private read(path: string) {
    if (path.startsWith('/api/media/')) {
      return new Response('image', { headers: { 'Content-Type': 'image/png' } })
    }
    if (path.startsWith('/api/cards/')) {
      return Response.json(this.card)
    }
    const answers: Record<string, object> = {
      '/api/decks': { decks: this.decks },
      '/api/presets': { presets: this.presets },
      '/api/tags': { tags: this.tags },
    }
    return Response.json(answers[path] ?? { displayName: 'Ada Lovelace' })
  }
}
