import Alert from '@mui/material/Alert'
import Box from '@mui/material/Box'
import Button from '@mui/material/Button'
import Stack from '@mui/material/Stack'
import TextField from '@mui/material/TextField'
import Typography from '@mui/material/Typography'
import { useState } from 'react'
import FormDialog from '../components/FormDialog'
import { useUnburyDeck, useUpdateDeck, type Deck } from './api'
import DeckPage from './DeckPage'

export default function DeckOverviewPage() {
  return (
    <DeckPage title={({ name }) => name}>
      {(deck) => <Overview key={deck.id} deck={deck} />}
    </DeckPage>
  )
}

function Overview({ deck }: { deck: Deck }) {
  const { counts } = deck
  const unbury = useUnburyDeck()
  const [describing, setDescribing] = useState(false)

  return (
    <Stack spacing={3} sx={{ alignItems: 'flex-start' }}>
      <Box component="dl" sx={{ display: 'flex', gap: 4, m: 0 }}>
        <Count label="New" count={counts.new} color="primary.main" />
        <Count label="Learning" count={counts.learning} color="error.main" />
        <Count label="Due" count={counts.due} color="success.main" />
        <Count label="Total" count={counts.total} color="text.primary" />
      </Box>
      <Stack direction="row" useFlexGap spacing={1} sx={{ flexWrap: 'wrap' }}>
        <Button
          variant="contained"
          href={`/decks/${deck.id}/study`}
          disabled={counts.new + counts.learning + counts.due === 0}
        >
          Study now
        </Button>
        <Button href={`/decks/${deck.id}/options`}>Options</Button>
        {counts.buried > 0 && (
          <Button
            disabled={unbury.isPending}
            onClick={() => unbury.mutate(deck.id)}
          >
            Unbury {counts.buried}
          </Button>
        )}
      </Stack>
      {unbury.error && <Alert severity="error">{unbury.error.message}</Alert>}
      {deck.description && (
        <Typography sx={{ whiteSpace: 'pre-wrap', overflowWrap: 'anywhere' }}>
          {deck.description}
        </Typography>
      )}
      <Button size="small" onClick={() => setDescribing(true)}>
        {deck.description ? 'Edit description' : 'Add description'}
      </Button>
      {describing && (
        <DescriptionDialog deck={deck} onClose={() => setDescribing(false)} />
      )}
    </Stack>
  )
}

type CountProps = { label: string; count: number; color: string }

function Count({ label, count, color }: CountProps) {
  return (
    <div>
      <Typography
        component="dt"
        variant="body2"
        sx={{ color: 'text.secondary' }}
      >
        {label}
      </Typography>
      <Typography
        component="dd"
        sx={{
          m: 0,
          fontSize: '1.5rem',
          fontWeight: 600,
          color: count ? color : 'text.disabled',
        }}
      >
        {count}
      </Typography>
    </div>
  )
}

function DescriptionDialog({
  deck,
  onClose,
}: {
  deck: Deck
  onClose: () => void
}) {
  const update = useUpdateDeck()
  const [description, setDescription] = useState(deck.description ?? '')

  return (
    <FormDialog
      title={`Describe “${deck.name}”`}
      submitLabel="Save"
      onSubmit={() => update.mutateAsync({ id: deck.id, description })}
      onClose={onClose}
    >
      <TextField
        label="Description"
        fullWidth
        autoFocus
        multiline
        minRows={3}
        margin="dense"
        value={description}
        onChange={(event) => setDescription(event.target.value)}
      />
    </FormDialog>
  )
}
