import Alert from '@mui/material/Alert'
import Button from '@mui/material/Button'
import Dialog from '@mui/material/Dialog'
import DialogActions from '@mui/material/DialogActions'
import DialogContent from '@mui/material/DialogContent'
import DialogTitle from '@mui/material/DialogTitle'
import { useMutation } from '@tanstack/react-query'
import { useId, type FormEvent, type ReactNode } from 'react'

type Props = {
  title: string
  submitLabel: string
  submitColor?: 'primary' | 'error'
  disabled?: boolean
  onSubmit: () => Promise<unknown>
  onClose: () => void
  children: ReactNode
}

export default function FormDialog({
  title,
  submitLabel,
  submitColor = 'primary',
  disabled = false,
  onSubmit,
  onClose,
  children,
}: Props) {
  const titleId = useId()
  const submit = useMutation({ mutationFn: onSubmit, onSuccess: onClose })

  return (
    <Dialog
      open
      fullWidth
      maxWidth="xs"
      onClose={onClose}
      aria-labelledby={titleId}
      slotProps={{
        paper: {
          component: 'form',
          onSubmit: (event: FormEvent) => {
            event.preventDefault()
            submit.mutate()
          },
        },
      }}
    >
      <DialogTitle id={titleId}>{title}</DialogTitle>
      <DialogContent>
        {children}
        {submit.error && (
          <Alert severity="error" sx={{ mt: 2 }}>
            {submit.error.message}
          </Alert>
        )}
      </DialogContent>
      <DialogActions>
        <Button onClick={onClose}>Cancel</Button>
        <Button
          type="submit"
          variant="contained"
          color={submitColor}
          disabled={disabled || submit.isPending}
        >
          {submitLabel}
        </Button>
      </DialogActions>
    </Dialog>
  )
}
