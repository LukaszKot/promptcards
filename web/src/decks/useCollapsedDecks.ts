import { useState } from 'react'

const storageKey = 'promptcards.collapsedDecks'

export function useCollapsedDecks() {
  const [collapsed, setCollapsed] = useState<ReadonlySet<string>>(
    () => new Set(JSON.parse(localStorage.getItem(storageKey) ?? '[]')),
  )

  function toggle(id: string) {
    const changed = new Set(collapsed)
    if (!changed.delete(id)) {
      changed.add(id)
    }
    localStorage.setItem(storageKey, JSON.stringify([...changed]))
    setCollapsed(changed)
  }

  return { collapsed, toggle }
}
