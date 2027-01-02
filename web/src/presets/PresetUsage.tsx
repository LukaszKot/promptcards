import Box from '@mui/material/Box'
import Link from '@mui/material/Link'
import Typography from '@mui/material/Typography'
import { useId } from 'react'
import RouterLink from '../components/RouterLink'
import type { Deck } from '../decks/api'
import { deckPath } from '../decks/deckTree'
import type { Preset } from './api'

export default function PresetUsage({
  preset,
  decks,
}: {
  preset: Preset
  decks: Deck[]
}) {
  const labelId = useId()
  const users = decks.filter(({ presetId }) => presetId === preset.id)

  if (users.length === 0) {
    return (
      <Typography sx={{ color: 'text.secondary' }}>
        No deck uses this preset.
      </Typography>
    )
  }
  return (
    <div>
      <Typography id={labelId} sx={{ fontWeight: 600 }}>
        Used by
      </Typography>
      <Box
        component="ul"
        aria-labelledby={labelId}
        sx={{ my: 0.5, pl: 2.5, overflowWrap: 'anywhere' }}
      >
        {users.map((deck) => (
          <li key={deck.id}>
            <Link component={RouterLink} href={`/decks/${deck.id}`}>
              {deckPath(decks, deck)}
            </Link>
          </li>
        ))}
      </Box>
      {users.length > 1 && (
        <Typography variant="body2" sx={{ color: 'text.secondary' }}>
          Changes apply to all of them.
        </Typography>
      )}
    </div>
  )
}
