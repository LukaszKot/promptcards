import { cleanup } from '@testing-library/react'
import { afterEach, beforeEach, vi } from 'vitest'

export const viewport = { wide: true }

beforeEach(() => {
  viewport.wide = true
  vi.stubGlobal('matchMedia', (query: string) => ({
    matches: query.includes('min-width') && viewport.wide,
    media: query,
    addEventListener: () => {},
    removeEventListener: () => {},
    addListener: () => {},
    removeListener: () => {},
  }))
  vi.stubEnv('VITE_AUTH_CLIENT_ID', 'web-client-id')
  vi.stubEnv('VITE_AUTH_AUTHORITY', 'https://login.example.test/tenant')
  vi.stubEnv('VITE_API_SCOPE', 'api://promptcards/access_as_user')
  vi.stubEnv('VITE_API_BASE_URL', 'https://api.example.test')
})

afterEach(() => {
  cleanup()
  localStorage.clear()
  vi.unstubAllEnvs()
  vi.unstubAllGlobals()
})
