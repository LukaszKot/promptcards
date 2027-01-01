import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useApi } from '../api/apiContext'
import type { components } from '../api/schema'
import { send } from '../api/send'

export type Deck = components['schemas']['DeckDetails']

type DeckChanges = components['schemas']['UpdateDeckRequest']

const firstDeckInterval = 3000

export const decksKey = ['decks']

export function useDecks() {
  const api = useApi()
  return useQuery({
    queryKey: decksKey,
    queryFn: async ({ signal }) =>
      (await send(api.GET('/api/decks', { signal }))).decks,
    refetchInterval: ({ state }) =>
      state.data?.length === 0 ? firstDeckInterval : false,
  })
}

export function useCreateDeck() {
  const api = useApi()
  return useDeckMutation((name: string) =>
    send(api.POST('/api/decks', { body: { name } })),
  )
}

export function useUpdateDeck() {
  const api = useApi()
  return useDeckMutation(({ id, ...body }: DeckChanges & { id: string }) =>
    send(api.PATCH('/api/decks/{id}', { params: { path: { id } }, body })),
  )
}

export function useDeleteDeck() {
  const api = useApi()
  return useDeckMutation((id: string) =>
    send(api.DELETE('/api/decks/{id}', { params: { path: { id } } })),
  )
}

export function useUnburyDeck() {
  const api = useApi()
  return useDeckMutation((id: string) =>
    send(api.POST('/api/decks/{id}/unbury', { params: { path: { id } } })),
  )
}

function useDeckMutation<TInput, TResult>(
  mutationFn: (input: TInput) => Promise<TResult>,
) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn,
    onSuccess: () => queryClient.invalidateQueries({ queryKey: decksKey }),
  })
}
