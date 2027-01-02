import MenuItem from '@mui/material/MenuItem'
import TextField from '@mui/material/TextField'
import { useState } from 'react'
import FormDialog from '../components/FormDialog'
import { useUpdateDeck, type Deck } from './api'
import { deckPath, subtreeIds } from './deckTree'

type Props = { deck: Deck; decks: Deck[]; onClose: () => void }

const topLevel = ''

export default function MoveDeckDialog({ deck, decks, onClose }: Props) {
  const update = useUpdateDeck()
  const current = deck.parentId ?? topLevel
  const [parentId, setParentId] = useState(current)
  const moved = subtreeIds(decks, deck.id)

  return (
    <FormDialog
      title={`Move “${deck.name}”`}
      submitLabel="Move"
      disabled={parentId === current}
      onSubmit={() =>
        update.mutateAsync({ id: deck.id, parentId: parentId || null })
      }
      onClose={onClose}
    >
      <TextField
        select
        label="Move to"
        fullWidth
        margin="dense"
        value={parentId}
        onChange={(event) => setParentId(event.target.value)}
        slotProps={{
          select: { displayEmpty: true },
          inputLabel: { shrink: true },
        }}
      >
        <MenuItem value={topLevel}>Top level</MenuItem>
        {decks
          .filter(({ id }) => !moved.has(id))
          .map((target) => (
            <MenuItem key={target.id} value={target.id}>
              {deckPath(decks, target)}
            </MenuItem>
          ))}
      </TextField>
    </FormDialog>
  )
}
