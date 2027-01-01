import { vi } from 'vitest'
import type { components } from '../api/schema'

type Deck = components['schemas']['DeckDetails']
type Preset = components['schemas']['PresetDetails']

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

export class FakeApi {
  decks: Deck[] = [deck('Default', { isDefault: true })]
  presets: Preset[] = [defaultPreset, tightPreset]
  writes: SentRequest[] = []
  refusal: string | null = null

  constructor() {
    vi.stubGlobal(
      'fetch',
      vi.fn((request: Request) => this.answer(request)),
    )
  }

  private async answer(request: Request) {
    const path = new URL(request.url).pathname
    if (request.method === 'GET') {
      return Response.json(
        path === '/api/decks'
          ? { decks: this.decks }
          : path === '/api/presets'
            ? { presets: this.presets }
            : { displayName: 'Ada Lovelace' },
      )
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
    return request.method === 'PATCH' || path.endsWith('/unbury')
      ? new Response(null, { status: 204 })
      : Response.json({ id: 'created', decks: 1, cards: 0 })
  }
}
