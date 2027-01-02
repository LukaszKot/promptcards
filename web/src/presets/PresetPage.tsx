import Alert from '@mui/material/Alert'
import LinearProgress from '@mui/material/LinearProgress'
import { useNavigate, useParams } from 'react-router'
import Page from '../components/Page'
import { useDecks } from '../decks/api'
import { usePresets } from './api'
import PresetEditor from './PresetEditor'

export default function PresetPage() {
  const { presetId } = useParams()
  const navigate = useNavigate()
  const presets = usePresets()
  const decks = useDecks()
  const error = presets.error ?? decks.error
  const preset = presets.data?.find(({ id }) => id === presetId)

  if (!presets.data || !decks.data) {
    return error ? (
      <Alert severity="error">{error.message}</Alert>
    ) : (
      <LinearProgress aria-label="Loading preset" />
    )
  }
  return preset ? (
    <Page title={preset.name}>
      <PresetEditor
        key={preset.id}
        preset={preset}
        decks={decks.data}
        onDeleted={() => navigate('/settings')}
      />
    </Page>
  ) : (
    <Page title="Preset not found" />
  )
}
