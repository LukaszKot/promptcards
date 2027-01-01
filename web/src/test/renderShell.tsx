import { ThemeProvider } from '@mui/material/styles'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render } from '@testing-library/react'
import { MemoryRouter } from 'react-router'
import { ApiContext } from '../api/apiContext'
import { createApiClient } from '../api/client'
import Shell from '../components/Shell'
import { theme } from '../theme'

export function renderShell(path: string) {
  const client = createApiClient(
    async () => 'token',
    () => {},
  )
  const queryClient = new QueryClient({
    defaultOptions: { queries: { retry: false } },
  })
  return render(
    <ThemeProvider theme={theme}>
      <QueryClientProvider client={queryClient}>
        <ApiContext value={client}>
          <MemoryRouter initialEntries={[path]}>
            <Shell />
          </MemoryRouter>
        </ApiContext>
      </QueryClientProvider>
    </ThemeProvider>,
  )
}
