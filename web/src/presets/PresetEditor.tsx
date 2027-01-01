import Alert from '@mui/material/Alert'
import Box from '@mui/material/Box'
import Button from '@mui/material/Button'
import DialogContentText from '@mui/material/DialogContentText'
import Stack from '@mui/material/Stack'
import { useState, type FormEvent, type ReactNode } from 'react'
import FormDialog from '../components/FormDialog'
import type { Deck } from '../decks/api'
import { useDeletePreset, useUpdatePreset, type Preset } from './api'
import PresetFields from './PresetFields'
import PresetUsage from './PresetUsage'
import { changesOf, toForm, validate, type PresetForm } from './validation'

type Props = {
  preset: Preset
  decks: Deck[]
  onDeleted?: () => void
  children?: (hasChanges: boolean) => ReactNode
}

export default function PresetEditor({
  preset,
  decks,
  onDeleted,
  children,
}: Props) {
  const [draft, setDraft] = useState<Partial<PresetForm>>({})
  const [deleting, setDeleting] = useState(false)
  const update = useUpdatePreset()
  const remove = useDeletePreset()
  const form = { ...toForm(preset), ...draft }
  const errors = validate(form)
  const changes = changesOf(preset, form)
  const hasChanges = Object.keys(changes).length > 0
  const isValid = Object.keys(errors).length === 0

  function save(event: FormEvent) {
    event.preventDefault()
    update.mutate({ id: preset.id, changes }, { onSuccess: () => setDraft({}) })
  }

  function discard() {
    setDraft({})
    update.reset()
  }

  return (
    <Stack spacing={3} sx={{ maxWidth: 640 }}>
      {children?.(hasChanges)}
      <PresetUsage preset={preset} decks={decks} />
      <Box component="form" noValidate onSubmit={save}>
        <PresetFields
          form={form}
          errors={errors}
          disabled={update.isPending}
          onChange={(change) => setDraft({ ...draft, ...change })}
        />
        {update.error && (
          <Alert severity="error" sx={{ mt: 2 }}>
            {update.error.message}
          </Alert>
        )}
        <Stack direction="row" spacing={1} sx={{ mt: 3 }}>
          <Button
            type="submit"
            variant="contained"
            disabled={!hasChanges || !isValid || update.isPending}
          >
            Save
          </Button>
          {hasChanges && (
            <Button disabled={update.isPending} onClick={discard}>
              Discard changes
            </Button>
          )}
          {!preset.isDefault && (
            <Button
              color="error"
              sx={{ ml: 'auto !important' }}
              onClick={() => setDeleting(true)}
            >
              Delete preset
            </Button>
          )}
        </Stack>
      </Box>
      {deleting && (
        <FormDialog
          title={`Delete “${preset.name}”?`}
          submitLabel="Delete"
          submitColor="error"
          onSubmit={async () => {
            await remove.mutateAsync(preset.id)
            onDeleted?.()
          }}
          onClose={() => setDeleting(false)}
        >
          <DialogContentText>
            Its decks will use the Default preset.
          </DialogContentText>
        </FormDialog>
      )}
    </Stack>
  )
}
