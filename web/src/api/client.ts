import createClient from 'openapi-fetch'
import { apiBaseUrl } from '../config'
import type { paths } from './schema'

export class SignInRequiredError extends Error {}

export type ApiClient = ReturnType<typeof createApiClient>

export function createApiClient(
  getAccessToken: () => Promise<string>,
  onSignInRequired: () => void,
) {
  const client = createClient<paths>({ baseUrl: apiBaseUrl() })
  client.use({
    async onRequest({ request }) {
      try {
        request.headers.set('Authorization', `Bearer ${await getAccessToken()}`)
      } catch (error) {
        if (error instanceof SignInRequiredError) {
          onSignInRequired()
        }
        throw error
      }
      return request
    },
    onResponse({ response }) {
      if (response.status === 401) {
        onSignInRequired()
      }
    },
  })
  return client
}
