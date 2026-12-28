import { afterEach, describe, expect, it, vi } from 'vitest'
import { apiBaseUrl, authConfig } from './config'

afterEach(() => {
  vi.unstubAllEnvs()
})

describe('apiBaseUrl', () => {
  it('returns VITE_API_BASE_URL', () => {
    vi.stubEnv('VITE_API_BASE_URL', 'https://api.example.test')

    expect(apiBaseUrl()).toBe('https://api.example.test')
  })

  it('throws when VITE_API_BASE_URL is not set', () => {
    vi.stubEnv('VITE_API_BASE_URL', '')

    expect(() => apiBaseUrl()).toThrow(/VITE_API_BASE_URL/)
  })
})

describe('authConfig', () => {
  function stubAuthEnv() {
    vi.stubEnv('VITE_AUTH_CLIENT_ID', 'web-client-id')
    vi.stubEnv('VITE_AUTH_AUTHORITY', 'https://tenant.ciamlogin.com/tenant-id')
    vi.stubEnv('VITE_API_SCOPE', 'api://api-client-id/access_as_user')
  }

  it('returns the client ID, authority and API scope', () => {
    stubAuthEnv()

    expect(authConfig()).toEqual({
      clientId: 'web-client-id',
      authority: 'https://tenant.ciamlogin.com/tenant-id',
      apiScope: 'api://api-client-id/access_as_user',
    })
  })

  it.each(['VITE_AUTH_CLIENT_ID', 'VITE_AUTH_AUTHORITY', 'VITE_API_SCOPE'])(
    'throws when %s is not set',
    (name) => {
      stubAuthEnv()
      vi.stubEnv(name, '')

      expect(() => authConfig()).toThrow(new RegExp(name))
    },
  )
})
