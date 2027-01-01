import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useApi } from '../api/apiContext'
import type { components } from '../api/schema'
import { send } from '../api/send'
import { decksKey } from '../decks/api'

export type Preset = components['schemas']['PresetDetails']

export type PresetChanges = components['schemas']['UpdatePresetRequest']

const presetsKey = ['presets']

export function usePresets() {
  const api = useApi()
  return useQuery({
    queryKey: presetsKey,
    queryFn: async ({ signal }) =>
      (await send(api.GET('/api/presets', { signal }))).presets,
  })
}

export function useCreatePreset() {
  const api = useApi()
  const refresh = useRefresh()
  return useMutation({
    mutationFn: (name: string) =>
      send(api.POST('/api/presets', { body: { name } })),
    onSuccess: refresh,
  })
}

export function useUpdatePreset() {
  const api = useApi()
  const refresh = useRefresh()
  return useMutation({
    mutationFn: ({ id, changes }: { id: string; changes: PresetChanges }) =>
      send(
        api.PATCH('/api/presets/{id}', {
          params: { path: { id } },
          body: changes,
        }),
      ),
    onSuccess: refresh,
  })
}

export function useDeletePreset() {
  const api = useApi()
  const refresh = useRefresh()
  return useMutation({
    mutationFn: (id: string) =>
      send(api.DELETE('/api/presets/{id}', { params: { path: { id } } })),
    onSuccess: () => void refresh(),
  })
}

function useRefresh() {
  const queryClient = useQueryClient()
  return () =>
    Promise.all([
      queryClient.invalidateQueries({ queryKey: presetsKey }),
      queryClient.invalidateQueries({ queryKey: decksKey }),
    ])
}
