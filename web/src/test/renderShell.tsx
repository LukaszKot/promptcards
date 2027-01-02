import { ThemeProvider } from '@mui/material/styles'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render } from '@testing-library/react'
import { createMemoryRouter, RouterProvider } from 'react-router'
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
  const router = createMemoryRouter([{ path: '*', element: <Shell /> }], {
    initialEntries: [path],
  })
  return render(
    <ThemeProvider theme={theme}>
      <QueryClientProvider client={queryClient}>
        <ApiContext value={client}>
          <RouterProvider router={router} />
        </ApiContext>
      </QueryClientProvider>
    </ThemeProvider>,
  )
}
