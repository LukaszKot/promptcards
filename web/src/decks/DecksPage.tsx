import Alert from '@mui/material/Alert'
import Button from '@mui/material/Button'
import LinearProgress from '@mui/material/LinearProgress'
import Typography from '@mui/material/Typography'
import { useState } from 'react'
import NameDialog from '../components/NameDialog'
import Page from '../components/Page'
import { useCreateDeck, useDecks } from './api'
import DeckTable from './DeckTable'

export default function DecksPage() {
  const decks = useDecks()
  const create = useCreateDeck()
  const [adding, setAdding] = useState(false)

  return (
    <Page title="Decks">
      {decks.isPending && <LinearProgress aria-label="Loading decks" />}
      {decks.error && <Alert severity="error">{decks.error.message}</Alert>}
      {decks.data?.length === 0 && (
        <Typography>Setting up your first deck…</Typography>
      )}
      {decks.data && decks.data.length > 0 && (
        <>
          <Button
            variant="contained"
            sx={{ mb: 2 }}
            onClick={() => setAdding(true)}
          >
            Add deck
          </Button>
          <DeckTable decks={decks.data} />
        </>
      )}
      {adding && (
        <NameDialog
          title="Add deck"
          submitLabel="Add"
          helperText="Use :: for a subdeck, such as Languages::Spanish."
          onSubmit={create.mutateAsync}
          onClose={() => setAdding(false)}
        />
      )}
    </Page>
  )
}
