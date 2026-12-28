import Button from '@mui/material/Button'
import Snackbar from '@mui/material/Snackbar'
import { useRegisterSW } from 'virtual:pwa-register/react'

export default function UpdatePrompt() {
  const {
    needRefresh: [needRefresh],
    updateServiceWorker,
  } = useRegisterSW()

  return (
    <Snackbar
      open={needRefresh}
      message="A new version is available."
      action={
        <Button color="inherit" onClick={() => updateServiceWorker()}>
          Reload
        </Button>
      }
    />
  )
}
