import AddRoundedIcon from '@mui/icons-material/AddRounded'
import BarChartRoundedIcon from '@mui/icons-material/BarChartRounded'
import DeleteOutlineRoundedIcon from '@mui/icons-material/DeleteOutlineRounded'
import HistoryRoundedIcon from '@mui/icons-material/HistoryRounded'
import MenuRoundedIcon from '@mui/icons-material/MenuRounded'
import SearchRoundedIcon from '@mui/icons-material/SearchRounded'
import SettingsRoundedIcon from '@mui/icons-material/SettingsRounded'
import StyleRoundedIcon from '@mui/icons-material/StyleRounded'
import AppBar from '@mui/material/AppBar'
import Box from '@mui/material/Box'
import Drawer from '@mui/material/Drawer'
import IconButton from '@mui/material/IconButton'
import List from '@mui/material/List'
import ListItem from '@mui/material/ListItem'
import ListItemButton from '@mui/material/ListItemButton'
import ListItemIcon from '@mui/material/ListItemIcon'
import ListItemText from '@mui/material/ListItemText'
import Toolbar from '@mui/material/Toolbar'
import Typography from '@mui/material/Typography'
import { useState } from 'react'

const drawerWidth = 240

const sections = [
  { name: 'Decks', path: '/decks', icon: <StyleRoundedIcon /> },
  { name: 'Add', path: '/cards/new', icon: <AddRoundedIcon /> },
  { name: 'Browse', path: '/browse', icon: <SearchRoundedIcon /> },
  { name: 'Stats', path: '/stats', icon: <BarChartRoundedIcon /> },
  { name: 'Activity', path: '/activity', icon: <HistoryRoundedIcon /> },
  { name: 'Trash', path: '/trash', icon: <DeleteOutlineRoundedIcon /> },
  { name: 'Settings', path: '/settings', icon: <SettingsRoundedIcon /> },
]

type Props = { userName: string | null }

export function Sidebar({ userName }: Props) {
  return (
    <Drawer
      variant="permanent"
      sx={{
        width: drawerWidth,
        flexShrink: 0,
        '& .MuiDrawer-paper': { width: drawerWidth },
      }}
    >
      <Sections userName={userName} />
    </Drawer>
  )
}

export function TopBar({ userName }: Props) {
  const [open, setOpen] = useState(false)
  const close = () => setOpen(false)

  return (
    <AppBar
      position="sticky"
      color="default"
      elevation={0}
      sx={{ pt: 'env(safe-area-inset-top)' }}
    >
      <Toolbar>
        <IconButton
          edge="start"
          color="inherit"
          aria-label="Open menu"
          onClick={() => setOpen(true)}
        >
          <MenuRoundedIcon />
        </IconButton>
        <Typography sx={{ ml: 1, fontWeight: 600 }}>PromptCards</Typography>
      </Toolbar>
      <Drawer
        open={open}
        onClose={close}
        sx={{ '& .MuiDrawer-paper': { width: drawerWidth } }}
      >
        <Sections userName={userName} onChoose={close} />
      </Drawer>
    </AppBar>
  )
}

function Sections({ userName, onChoose }: Props & { onChoose?: () => void }) {
  return (
    <Box
      sx={{
        display: 'flex',
        flexDirection: 'column',
        minHeight: '100%',
        pt: 'env(safe-area-inset-top)',
        pb: 'env(safe-area-inset-bottom)',
      }}
    >
      <Typography sx={{ px: 2, py: 2.5, fontWeight: 600 }}>
        PromptCards
      </Typography>
      <Box component="nav" aria-label="Sections">
        <List disablePadding>
          {sections.map(({ name, path, icon }) => (
            <ListItem key={path} disablePadding>
              <ListItemButton
                href={path}
                onClick={onChoose}
                sx={{
                  '&[aria-current="page"]': {
                    color: 'primary.main',
                    bgcolor: 'action.selected',
                    '& .MuiListItemIcon-root': { color: 'inherit' },
                  },
                }}
              >
                <ListItemIcon sx={{ minWidth: 40 }}>{icon}</ListItemIcon>
                <ListItemText primary={name} />
              </ListItemButton>
            </ListItem>
          ))}
        </List>
      </Box>
      {userName && (
        <Typography
          variant="body2"
          sx={{ mt: 'auto', p: 2, color: 'text.secondary' }}
        >
          {userName}
        </Typography>
      )}
    </Box>
  )
}
