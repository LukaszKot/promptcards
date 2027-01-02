import Alert from '@mui/material/Alert'
import Breadcrumbs from '@mui/material/Breadcrumbs'
import LinearProgress from '@mui/material/LinearProgress'
import Link from '@mui/material/Link'
import Typography from '@mui/material/Typography'
import type { ReactNode } from 'react'
import { useParams } from 'react-router'
import Page from '../components/Page'
import RouterLink from '../components/RouterLink'
import { useDecks, type Deck } from './api'
import { ancestors } from './deckTree'

type Props = {
  title: (deck: Deck) => string
  linkToDeck?: boolean
  children: (deck: Deck, decks: Deck[]) => ReactNode
}

export default function DeckPage({
  title,
  linkToDeck = false,
  children,
}: Props) {
  const { deckId } = useParams()
  const { data: decks, error } = useDecks()
  const deck = decks?.find(({ id }) => id === deckId)

  if (!decks) {
    return error ? (
      <Alert severity="error">{error.message}</Alert>
    ) : (
      <LinearProgress aria-label="Loading deck" />
    )
  }
  if (!deck) {
    return (
      <Page title="Deck not found">
        <Typography>This deck doesn’t exist or is in Trash.</Typography>
      </Page>
    )
  }
  const parents = [...ancestors(decks, deck), ...(linkToDeck ? [deck] : [])]
  return (
    <>
      <Breadcrumbs sx={{ mb: 1 }}>
        <Link component={RouterLink} href="/decks" end>
          Decks
        </Link>
        {parents.map(({ id, name }) => (
          <Link key={id} component={RouterLink} href={`/decks/${id}`} end>
            {name}
          </Link>
        ))}
      </Breadcrumbs>
      <Page title={title(deck)}>{children(deck, decks)}</Page>
    </>
  )
}
