import Alert from '@mui/material/Alert'
import Box from '@mui/material/Box'
import Button from '@mui/material/Button'
import Link from '@mui/material/Link'
import Typography from '@mui/material/Typography'
import { useState } from 'react'
import { useNavigate } from 'react-router'
import NameDialog from '../components/NameDialog'
import RouterLink from '../components/RouterLink'
import { useCreatePreset, usePresets } from './api'

export default function PresetsSetting() {
  const { data: presets, error } = usePresets()
  const create = useCreatePreset()
  const navigate = useNavigate()
  const [creating, setCreating] = useState(false)

  return (
    <Box component="section" sx={{ mt: 4 }}>
      <Typography component="h2" sx={{ fontWeight: 600 }}>
        Presets
      </Typography>
      <Typography variant="body2" sx={{ color: 'text.secondary' }}>
        Scheduling options shared by decks.
      </Typography>
      {error && <Alert severity="error">{error.message}</Alert>}
      <Box component="ul" sx={{ pl: 2.5, overflowWrap: 'anywhere' }}>
        {presets?.map(({ id, name }) => (
          <li key={id}>
            <Link component={RouterLink} href={`/presets/${id}`}>
              {name}
            </Link>
          </li>
        ))}
      </Box>
      <Button onClick={() => setCreating(true)}>New preset</Button>
      {creating && (
        <NameDialog
          title="New preset"
          submitLabel="Create"
          helperText="It starts with the default options."
          onSubmit={async (name) => {
            const { id } = await create.mutateAsync(name)
            navigate(`/presets/${id}`)
          }}
          onClose={() => setCreating(false)}
        />
      )}
    </Box>
  )
}
