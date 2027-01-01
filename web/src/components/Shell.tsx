import Box from '@mui/material/Box'
import { useTheme } from '@mui/material/styles'
import useMediaQuery from '@mui/material/useMediaQuery'
import { useEffect, useState } from 'react'
import { Navigate, Route, Routes } from 'react-router'
import { useApi } from '../api/apiContext'
import DeckOptionsPage from '../decks/DeckOptionsPage'
import DeckOverviewPage from '../decks/DeckOverviewPage'
import DecksPage from '../decks/DecksPage'
import PresetPage from '../presets/PresetPage'
import PresetsSetting from '../presets/PresetsSetting'
import { Sidebar, TopBar } from './Navigation'
import Page from './Page'
import ThemeSetting from './ThemeSetting'

export default function Shell() {
  const wide = useMediaQuery(useTheme().breakpoints.up('md'), { noSsr: true })
  const userName = useUserName()

  return (
    <Box sx={{ display: wide ? 'flex' : 'block' }}>
      {wide ? <Sidebar userName={userName} /> : <TopBar userName={userName} />}
      <Box component="main" sx={{ flexGrow: 1, minWidth: 0, p: wide ? 4 : 2 }}>
        <Routes>
          <Route path="/" element={<Navigate to="/decks" replace />} />
          <Route path="/decks" element={<DecksPage />} />
          <Route path="/decks/:deckId" element={<DeckOverviewPage />} />
          <Route path="/decks/:deckId/options" element={<DeckOptionsPage />} />
          <Route path="/presets/:presetId" element={<PresetPage />} />
          <Route path="/decks/:deckId/study" element={<Page title="Study" />} />
          <Route path="/cards/new" element={<Page title="Add card" />} />
          <Route
            path="/cards/:cardId/edit"
            element={<Page title="Edit card" />}
          />
          <Route path="/browse" element={<Page title="Browse" />} />
          <Route path="/stats" element={<Page title="Stats" />} />
          <Route path="/activity" element={<Page title="Activity" />} />
          <Route path="/trash" element={<Page title="Trash" />} />
          <Route
            path="/settings"
            element={
              <Page title="Settings">
                <ThemeSetting />
                <PresetsSetting />
              </Page>
            }
          />
          <Route path="*" element={<Page title="Page not found" />} />
        </Routes>
      </Box>
    </Box>
  )
}

function useUserName() {
  const api = useApi()
  const [userName, setUserName] = useState<string | null>(null)

  useEffect(() => {
    const controller = new AbortController()
    api.GET('/api/me', { signal: controller.signal }).then(
      ({ data }) => setUserName(data?.displayName ?? null),
      () => {},
    )
    return () => controller.abort()
  }, [api])

  return userName
}
