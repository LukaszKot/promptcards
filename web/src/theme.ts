import { createTheme } from '@mui/material/styles'
import RouterLink from './components/RouterLink'

export const themeStorageKey = 'promptcards.theme'

export const theme = createTheme({
  cssVariables: { colorSchemeSelector: 'data' },
  colorSchemes: {
    light: {
      palette: {
        primary: { main: '#1F5FBF' },
        background: { default: '#F6F7F9', paper: '#FFFFFF' },
      },
    },
    dark: {
      palette: {
        primary: { main: '#8AB4F8' },
        background: { default: '#17191D', paper: '#202329' },
      },
    },
  },
  typography: {
    fontFamily:
      '-apple-system, BlinkMacSystemFont, "Segoe UI", system-ui, sans-serif',
    h1: { fontSize: '1.75rem', fontWeight: 600 },
    button: { textTransform: 'none' },
  },
  components: {
    MuiButtonBase: { defaultProps: { LinkComponent: RouterLink } },
  },
})
