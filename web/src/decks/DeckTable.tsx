import ChevronRightRoundedIcon from '@mui/icons-material/ChevronRightRounded'
import ExpandMoreRoundedIcon from '@mui/icons-material/ExpandMoreRounded'
import SettingsRoundedIcon from '@mui/icons-material/SettingsRounded'
import Box from '@mui/material/Box'
import IconButton from '@mui/material/IconButton'
import Link from '@mui/material/Link'
import Paper from '@mui/material/Paper'
import Table from '@mui/material/Table'
import TableBody from '@mui/material/TableBody'
import TableCell from '@mui/material/TableCell'
import TableContainer from '@mui/material/TableContainer'
import TableHead from '@mui/material/TableHead'
import TableRow from '@mui/material/TableRow'
import { useState } from 'react'
import RouterLink from '../components/RouterLink'
import type { Deck } from './api'
import DeckMenu from './DeckMenu'
import { visibleDecks } from './deckTree'
import { useCollapsedDecks } from './useCollapsedDecks'

type Opened = { deck: Deck; anchor: HTMLElement }

export default function DeckTable({ decks }: { decks: Deck[] }) {
  const { collapsed, toggle } = useCollapsedDecks()
  const [opened, setOpened] = useState<Opened | null>(null)

  return (
    <>
      <TableContainer component={Paper} variant="outlined">
        <Table size="small" sx={{ '& td, & th': { px: 1 } }}>
          <TableHead>
            <TableRow>
              <TableCell>Deck</TableCell>
              <TableCell align="right">New</TableCell>
              <TableCell align="right">Learning</TableCell>
              <TableCell align="right">Due</TableCell>
              <TableCell />
            </TableRow>
          </TableHead>
          <TableBody>
            {visibleDecks(decks, collapsed).map(
              ({ deck, depth, hasSubdecks }) => (
                <TableRow key={deck.id} hover>
                  <TableCell sx={{ width: '100%', wordBreak: 'break-word' }}>
                    <Box
                      sx={{
                        display: 'flex',
                        alignItems: 'center',
                        pl: Math.min(depth, 6) * 2,
                      }}
                    >
                      {hasSubdecks ? (
                        <IconButton
                          size="small"
                          aria-label={`${collapsed.has(deck.id) ? 'Expand' : 'Collapse'} ${deck.name}`}
                          aria-expanded={!collapsed.has(deck.id)}
                          onClick={() => toggle(deck.id)}
                        >
                          {collapsed.has(deck.id) ? (
                            <ChevronRightRoundedIcon fontSize="small" />
                          ) : (
                            <ExpandMoreRoundedIcon fontSize="small" />
                          )}
                        </IconButton>
                      ) : (
                        <Box sx={{ width: 30, flexShrink: 0 }} />
                      )}
                      <Link
                        component={RouterLink}
                        href={`/decks/${deck.id}`}
                        color="inherit"
                        underline="hover"
                      >
                        {deck.name}
                      </Link>
                    </Box>
                  </TableCell>
                  <CountCell count={deck.counts.new} color="primary.main" />
                  <CountCell count={deck.counts.learning} color="error.main" />
                  <CountCell count={deck.counts.due} color="success.main" />
                  <TableCell>
                    <IconButton
                      size="small"
                      aria-label={`Actions for ${deck.name}`}
                      aria-haspopup="menu"
                      onClick={(event) =>
                        setOpened({ deck, anchor: event.currentTarget })
                      }
                    >
                      <SettingsRoundedIcon fontSize="small" />
                    </IconButton>
                  </TableCell>
                </TableRow>
              ),
            )}
          </TableBody>
        </Table>
      </TableContainer>
      {opened && (
        <DeckMenu
          key={opened.deck.id}
          deck={opened.deck}
          decks={decks}
          anchor={opened.anchor}
          onClose={() => setOpened(null)}
        />
      )}
    </>
  )
}

function CountCell({ count, color }: { count: number; color: string }) {
  return (
    <TableCell align="right" sx={{ color: count ? color : 'text.disabled' }}>
      {count}
    </TableCell>
  )
}
