import { PublicClientApplication } from '@azure/msal-browser'
import { MsalProvider } from '@azure/msal-react'
import CssBaseline from '@mui/material/CssBaseline'
import { ThemeProvider } from '@mui/material/styles'
import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { BrowserRouter } from 'react-router'
import App from './App.tsx'
import { apiBaseUrl, authConfig } from './config'
import { themeStorageKey, theme } from './theme'

apiBaseUrl()
const { clientId, authority } = authConfig()
const msal = new PublicClientApplication({
  auth: { clientId, authority, redirectUri: `${window.location.origin}/` },
})
await msal.initialize()

try {
  const signIn = await msal.handleRedirectPromise()
  if (signIn) {
    msal.setActiveAccount(signIn.account)
  }
} catch (error) {
  console.error('Sign-in failed.', error)
}

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <MsalProvider instance={msal}>
      <ThemeProvider
        theme={theme}
        modeStorageKey={themeStorageKey}
        disableTransitionOnChange
      >
        <CssBaseline enableColorScheme />
        <BrowserRouter>
          <App />
        </BrowserRouter>
      </ThemeProvider>
    </MsalProvider>
  </StrictMode>,
)
