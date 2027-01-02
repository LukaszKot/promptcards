import { expect, it } from 'vitest'
import { deck } from '../test/fakeApi'
import { deckPath, subtreeIds, visibleDecks } from './deckTree'

const decks = [
  deck('A'),
  deck('B', { parentId: 'a' }),
  deck('C', { parentId: 'b' }),
  deck('D'),
]

function shown(collapsed: string[]) {
  return visibleDecks(decks, new Set(collapsed)).map(
    ({ deck, depth }) => `${depth}${deck.name}`,
  )
}

it('indents each deck below its parent', () => {
  expect(shown([])).toEqual(['0A', '1B', '2C', '0D'])
})

it('hides everything below a collapsed deck', () => {
  expect(shown(['a'])).toEqual(['0A', '0D'])
  expect(shown(['b'])).toEqual(['0A', '1B', '0D'])
})

it('knows which decks have subdecks', () => {
  const withSubdecks = visibleDecks(decks, new Set(['a']))
    .filter(({ hasSubdecks }) => hasSubdecks)
    .map(({ deck }) => deck.name)

  expect(withSubdecks).toEqual(['A'])
})

it('finds a deck with all its subdecks', () => {
  expect([...subtreeIds(decks, 'a')]).toEqual(['a', 'b', 'c'])
})

it('writes the full path of a deck', () => {
  expect(deckPath(decks, decks[2])).toBe('A::B::C')
})
