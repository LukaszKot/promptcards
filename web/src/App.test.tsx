import {
  AuthError,
  CacheLookupPolicy,
  InteractionRequiredAuthError,
} from '@azure/msal-browser'
import { ThemeProvider } from '@mui/material/styles'
import {
  fireEvent,
  render,
  screen,
  waitFor,
  within,
} from '@testing-library/react'
import { createMemoryRouter, RouterProvider } from 'react-router'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import App from './App'
import { FakeApi } from './test/fakeApi'
import { viewport } from './test/setup'
import { theme, themeStorageKey } from './theme'

const account = { homeAccountId: 'ada' }
const msal = vi.hoisted(() => ({
  accounts: [] as object[],
  inProgress: 'none',
  instance: {
    loginRedirect: vi.fn(),
    acquireTokenSilent: vi.fn(),
    getActiveAccount: vi.fn(),
  },
}))
const pwa = vi.hoisted(() => ({ needRefresh: false, update: vi.fn() }))

vi.mock('@azure/msal-react', () => ({ useMsal: () => msal }))
vi.mock('virtual:pwa-register/react', () => ({
  useRegisterSW: () => ({
    needRefresh: [pwa.needRefresh, vi.fn()],
    updateServiceWorker: pwa.update,
  }),
}))

function renderApp(path = '/') {
  const router = createMemoryRouter([{ path: '*', element: <App /> }], {
    initialEntries: [path],
  })
  render(
    <ThemeProvider theme={theme} modeStorageKey={themeStorageKey}>
      <RouterProvider router={router} />
    </ThemeProvider>,
  )
}

function heading(name: string) {
  return screen.findByRole('heading', { level: 1, name })
}

beforeEach(() => {
  msal.accounts = [account]
  msal.inProgress = 'none'
  msal.instance.loginRedirect.mockReset()
  msal.instance.getActiveAccount.mockReset()
  msal.instance.acquireTokenSilent.mockReset()
  msal.instance.acquireTokenSilent.mockResolvedValue({ accessToken: 'token' })
  pwa.needRefresh = false
  pwa.update.mockReset()
  new FakeApi()
})

describe('sign-in', () => {
  it('asks a signed-out user to sign in', () => {
    msal.accounts = []
    renderApp('/browse')

    expect(screen.queryByRole('navigation')).toBeNull()
    fireEvent.click(screen.getByRole('button', { name: 'Sign in' }))

    expect(msal.instance.loginRedirect).toHaveBeenCalledWith({
      scopes: ['api://promptcards/access_as_user'],
    })
  })

  it('shows nothing while a sign-in is in progress', () => {
    msal.accounts = []
    msal.inProgress = 'handleRedirect'
    renderApp()

    expect(screen.queryByRole('button')).toBeNull()
  })

  it('renews tokens without a hidden iframe', async () => {
    renderApp()
    await screen.findByText('Ada Lovelace')

    expect(msal.instance.acquireTokenSilent).toHaveBeenCalledWith({
      scopes: ['api://promptcards/access_as_user'],
      account,
      cacheLookupPolicy: CacheLookupPolicy.AccessTokenAndRefreshToken,
    })
  })

  it('uses the account that signed in last', async () => {
    const latest = { homeAccountId: 'grace' }
    msal.accounts = [account, latest]
    msal.instance.getActiveAccount.mockReturnValue({ ...latest })
    renderApp()
    await screen.findByText('Ada Lovelace')

    expect(msal.instance.acquireTokenSilent).toHaveBeenCalledWith(
      expect.objectContaining({ account: latest }),
    )
  })

  it.each([
    new InteractionRequiredAuthError('refresh_token_expired', ''),
    new AuthError('invalid_grant', ''),
  ])('returns to sign-in when the session has expired (%s)', async (error) => {
    msal.instance.acquireTokenSilent.mockRejectedValue(error)
    renderApp()

    expect(await screen.findByRole('button', { name: 'Sign in' })).toBeTruthy()
  })

  it('stays open when the API cannot be reached', async () => {
    const fetchMock = vi.fn().mockRejectedValue(new TypeError('offline'))
    vi.stubGlobal('fetch', fetchMock)
    renderApp()

    await waitFor(() => expect(fetchMock).toHaveBeenCalled())

    expect(await heading('Decks')).toBeTruthy()
  })
})

describe('routes', () => {
  it.each([
    ['/', 'Decks'],
    ['/decks', 'Decks'],
    ['/decks/1/study', 'Study'],
    ['/cards/new', 'Add card'],
    ['/cards/1/edit', 'Edit card'],
    ['/browse', 'Browse'],
    ['/stats', 'Stats'],
    ['/activity', 'Activity'],
    ['/trash', 'Trash'],
    ['/settings', 'Settings'],
    ['/nowhere', 'Page not found'],
  ])('%s shows %s', async (path, title) => {
    renderApp(path)

    expect(await heading(title)).toBeTruthy()
  })
})

describe('navigation', () => {
  it('is always visible on a wide screen', async () => {
    renderApp()
    const nav = screen.getByRole('navigation', { name: 'Sections' })

    fireEvent.click(within(nav).getByRole('link', { name: 'Browse' }))

    expect(await heading('Browse')).toBeTruthy()
    expect(
      within(nav)
        .getByRole('link', { name: 'Browse' })
        .getAttribute('aria-current'),
    ).toBe('page')
  })

  it('opens from a menu on a narrow screen and closes after a choice', async () => {
    viewport.wide = false
    renderApp()
    expect(screen.queryByRole('navigation')).toBeNull()

    fireEvent.click(screen.getByRole('button', { name: 'Open menu' }))
    fireEvent.click(await screen.findByRole('link', { name: 'Stats' }))

    expect(await heading('Stats')).toBeTruthy()
    await waitFor(() => expect(screen.queryByRole('navigation')).toBeNull())
  })
})

it('keeps the chosen theme', async () => {
  renderApp('/settings')

  fireEvent.click(await screen.findByRole('radio', { name: 'Dark' }))

  await waitFor(() =>
    expect(localStorage.getItem('promptcards.theme')).toBe('dark'),
  )
})

it('updates to a new version only when asked', () => {
  pwa.needRefresh = true
  renderApp()
  expect(pwa.update).not.toHaveBeenCalled()

  fireEvent.click(screen.getByRole('button', { name: 'Reload' }))

  expect(pwa.update).toHaveBeenCalledOnce()
})
