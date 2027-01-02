import DialogContentText from '@mui/material/DialogContentText'
import Menu from '@mui/material/Menu'
import MenuItem from '@mui/material/MenuItem'
import { useState } from 'react'
import { useNavigate } from 'react-router'
import FormDialog from '../components/FormDialog'
import NameDialog from '../components/NameDialog'
import { useDeleteDeck, useUpdateDeck, type Deck } from './api'
import { subtreeIds } from './deckTree'
import MoveDeckDialog from './MoveDeckDialog'

type Props = {
  deck: Deck
  decks: Deck[]
  anchor: HTMLElement
  onClose: () => void
}

export default function DeckMenu({ deck, decks, anchor, onClose }: Props) {
  const [dialog, setDialog] = useState<'rename' | 'move' | 'delete' | null>(
    null,
  )
  const update = useUpdateDeck()
  const remove = useDeleteDeck()
  const navigate = useNavigate()
  const subtree = subtreeIds(decks, deck.id)
  const containsDefault = decks.some(
    ({ id, isDefault }) => isDefault && subtree.has(id),
  )

  if (dialog === 'rename') {
    return (
      <NameDialog
        title={`Rename “${deck.name}”`}
        submitLabel="Rename"
        initialName={deck.name}
        onSubmit={(name) => update.mutateAsync({ id: deck.id, name })}
        onClose={onClose}
      />
    )
  }
  if (dialog === 'move') {
    return <MoveDeckDialog deck={deck} decks={decks} onClose={onClose} />
  }
  if (dialog === 'delete') {
    return (
      <FormDialog
        title={`Delete “${deck.name}”?`}
        submitLabel="Delete"
        submitColor="error"
        onSubmit={() => remove.mutateAsync(deck.id)}
        onClose={onClose}
      >
        <DialogContentText>
          The deck, its subdecks and their cards move to Trash.
        </DialogContentText>
      </FormDialog>
    )
  }
  return (
    <Menu open anchorEl={anchor} onClose={onClose}>
      <MenuItem onClick={() => setDialog('rename')}>Rename</MenuItem>
      <MenuItem onClick={() => setDialog('move')}>Move</MenuItem>
      <MenuItem onClick={() => navigate(`/decks/${deck.id}/options`)}>
        Options
      </MenuItem>
      <MenuItem disabled={containsDefault} onClick={() => setDialog('delete')}>
        Delete
      </MenuItem>
    </Menu>
  )
}
