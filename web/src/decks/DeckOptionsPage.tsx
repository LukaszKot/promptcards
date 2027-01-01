import Alert from '@mui/material/Alert'
import Button from '@mui/material/Button'
import MenuItem from '@mui/material/MenuItem'
import Stack from '@mui/material/Stack'
import TextField from '@mui/material/TextField'
import { useState } from 'react'
import NameDialog from '../components/NameDialog'
import { useCreatePreset, usePresets } from '../presets/api'
import PresetEditor from '../presets/PresetEditor'
import { useUpdateDeck, type Deck } from './api'
import DeckPage from './DeckPage'

export default function DeckOptionsPage() {
  return (
    <DeckPage title={({ name }) => `Options for ${name}`} linkToDeck>
      {(deck, decks) => <Options key={deck.id} deck={deck} decks={decks} />}
    </DeckPage>
  )
}

function Options({ deck, decks }: { deck: Deck; decks: Deck[] }) {
  const { data: presets, error } = usePresets()
  const create = useCreatePreset()
  const assign = useUpdateDeck()
  const [creating, setCreating] = useState(false)
  const preset = presets?.find(({ id }) => id === deck.presetId)
  const use = (presetId: string) => assign.mutate({ id: deck.id, presetId })

  return (
    <>
      {error && <Alert severity="error">{error.message}</Alert>}
      {preset && (
        <PresetEditor key={preset.id} preset={preset} decks={decks}>
          {(hasChanges) => (
            <Stack
              direction="row"
              spacing={1}
              sx={{ alignItems: 'flex-start' }}
            >
              <TextField
                select
                label="Preset"
                sx={{ minWidth: 0, flexGrow: 1 }}
                disabled={hasChanges || assign.isPending}
                helperText={
                  hasChanges && 'Save or discard the changes below first.'
                }
                value={preset.id}
                onChange={(event) => use(event.target.value)}
              >
                {presets?.map(({ id, name }) => (
                  <MenuItem key={id} value={id}>
                    {name}
                  </MenuItem>
                ))}
              </TextField>
              <Button
                sx={{ flexShrink: 0, minHeight: 56 }}
                disabled={hasChanges || assign.isPending}
                onClick={() => setCreating(true)}
              >
                New preset
              </Button>
            </Stack>
          )}
        </PresetEditor>
      )}
      {assign.error && <Alert severity="error">{assign.error.message}</Alert>}
      {creating && (
        <NameDialog
          title="New preset"
          submitLabel="Create"
          helperText="It starts with the default options."
          onSubmit={async (name) => use((await create.mutateAsync(name)).id)}
          onClose={() => setCreating(false)}
        />
      )}
    </>
  )
}
