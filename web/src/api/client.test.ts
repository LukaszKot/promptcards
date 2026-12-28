import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import { createApiClient, SignInRequiredError } from './client'

const fetchMock = vi.fn<typeof fetch>()

beforeEach(() => {
  vi.stubGlobal('fetch', fetchMock)
})

afterEach(() => {
  fetchMock.mockReset()
})

it('sends the access token to the configured API', async () => {
  fetchMock.mockResolvedValue(
    Response.json({ displayName: 'Ada Lovelace', timeZone: 'UTC' }),
  )
  const client = createApiClient(async () => 'token', vi.fn())

  const { data } = await client.GET('/api/me')

  const request = fetchMock.mock.calls[0][0] as Request
  expect(request.url).toBe('https://api.example.test/api/me')
  expect(request.headers.get('Authorization')).toBe('Bearer token')
  expect(data?.displayName).toBe('Ada Lovelace')
})

it('requires sign-in when the API rejects the token', async () => {
  fetchMock.mockResolvedValue(new Response(null, { status: 401 }))
  const onSignInRequired = vi.fn()
  const client = createApiClient(async () => 'token', onSignInRequired)

  await client.GET('/api/me')

  expect(onSignInRequired).toHaveBeenCalledOnce()
})

it('requires sign-in when there is no token to renew', async () => {
  const onSignInRequired = vi.fn()
  const client = createApiClient(async () => {
    throw new SignInRequiredError()
  }, onSignInRequired)

  await expect(client.GET('/api/me')).rejects.toThrow(SignInRequiredError)

  expect(onSignInRequired).toHaveBeenCalledOnce()
  expect(fetchMock).not.toHaveBeenCalled()
})

it('keeps the session when the request fails for another reason', async () => {
  fetchMock.mockRejectedValue(new TypeError('Failed to fetch'))
  const onSignInRequired = vi.fn()
  const client = createApiClient(async () => 'token', onSignInRequired)

  await expect(client.GET('/api/me')).rejects.toThrow('Failed to fetch')

  expect(onSignInRequired).not.toHaveBeenCalled()
})
