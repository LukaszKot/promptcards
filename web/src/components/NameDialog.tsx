import TextField from '@mui/material/TextField'
import { useState } from 'react'
import FormDialog from './FormDialog'

type Props = {
  title: string
  submitLabel: string
  initialName?: string
  helperText?: string
  onSubmit: (name: string) => Promise<unknown>
  onClose: () => void
}

export default function NameDialog({
  title,
  submitLabel,
  initialName = '',
  helperText,
  onSubmit,
  onClose,
}: Props) {
  const [name, setName] = useState(initialName)

  return (
    <FormDialog
      title={title}
      submitLabel={submitLabel}
      disabled={!name.trim()}
      onSubmit={() => onSubmit(name.trim())}
      onClose={onClose}
    >
      <TextField
        label="Name"
        fullWidth
        autoFocus
        margin="dense"
        helperText={helperText}
        value={name}
        onChange={(event) => setName(event.target.value)}
      />
    </FormDialog>
  )
}
