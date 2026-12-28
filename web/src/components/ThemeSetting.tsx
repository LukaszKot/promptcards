import Box from '@mui/material/Box'
import Typography from '@mui/material/Typography'
import { useColorScheme } from '@mui/material/styles'
import SegmentedControl from './SegmentedControl'

type Mode = 'system' | 'light' | 'dark'

const options: { value: Mode; label: string }[] = [
  { value: 'system', label: 'System' },
  { value: 'light', label: 'Light' },
  { value: 'dark', label: 'Dark' },
]

export default function ThemeSetting() {
  const { mode, setMode } = useColorScheme()

  return (
    <Box
      sx={{ display: 'flex', flexWrap: 'wrap', alignItems: 'center', gap: 2 }}
    >
      <Typography id="theme-label">Theme</Typography>
      <SegmentedControl
        name="theme"
        labelledBy="theme-label"
        options={options}
        value={mode ?? 'system'}
        onChange={setMode}
      />
    </Box>
  )
}
