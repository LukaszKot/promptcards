import type { Deck } from './api'

export type DeckRow = { deck: Deck; depth: number; hasSubdecks: boolean }

export function visibleDecks(
  decks: Deck[],
  collapsed: ReadonlySet<string>,
): DeckRow[] {
  const parents = new Set(decks.map(({ parentId }) => parentId))
  const depths = new Map<string | null, number>([[null, 0]])

  return decks.flatMap((deck) => {
    const depth = depths.get(deck.parentId)
    if (depth === undefined) {
      return []
    }
    if (!collapsed.has(deck.id)) {
      depths.set(deck.id, depth + 1)
    }
    return [{ deck, depth, hasSubdecks: parents.has(deck.id) }]
  })
}

export function subtreeIds(decks: Deck[], rootId: string): Set<string> {
  const ids = new Set([rootId])
  for (const { id, parentId } of decks) {
    if (parentId && ids.has(parentId)) {
      ids.add(id)
    }
  }
  return ids
}

export function ancestors(decks: Deck[], deck: Deck): Deck[] {
  const parent = decks.find(({ id }) => id === deck.parentId)
  return parent ? [...ancestors(decks, parent), parent] : []
}

export function deckPath(decks: Deck[], deck: Deck): string {
  return [...ancestors(decks, deck), deck].map(({ name }) => name).join('::')
}
