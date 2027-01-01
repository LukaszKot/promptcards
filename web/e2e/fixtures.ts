import { expect, test as base, type Page } from '@playwright/test'

const authority = 'https://login.example.test/smoke-test'
const tenantId = '00000000-0000-0000-0000-0000000000ff'

function encode(value: object) {
  return Buffer.from(JSON.stringify(value)).toString('base64url')
}

export type User = { id: string; name: string }

export const ada: User = {
  id: '00000000-0000-0000-0000-0000000000a1',
  name: 'Ada Lovelace',
}
export const grace: User = {
  id: '00000000-0000-0000-0000-0000000000a2',
  name: 'Grace Hopper',
}

class FakeServer {
  user = ada
  tokens = 0
  validToken = ''

  issueToken() {
    this.tokens += 1
    this.validToken = `token-${this.tokens}`
    return this.validToken
  }

  expireSession() {
    this.validToken = ''
  }
}

type TokenIssuer = {
  user: User
  issueToken: () => string | Promise<string>
}

export async function mockSignIn(page: Page, server: TokenIssuer) {
  let nonce = ''
  const cors = { 'Access-Control-Allow-Origin': '*' }

  await page.route('**/common/discovery/instance?**', (route) =>
    route.fulfill({
      headers: cors,
      json: {
        tenant_discovery_endpoint: `${authority}/v2.0/.well-known/openid-configuration`,
        'api-version': '1.1',
        metadata: [
          {
            preferred_network: 'login.example.test',
            preferred_cache: 'login.example.test',
            aliases: ['login.example.test'],
          },
        ],
      },
    }),
  )
  await page.route(`${authority}/**`, async (route) => {
    const url = new URL(route.request().url())
    if (url.pathname.endsWith('/openid-configuration')) {
      return route.fulfill({
        headers: cors,
        json: {
          issuer: `${authority}/v2.0`,
          authorization_endpoint: `${authority}/oauth2/v2.0/authorize`,
          token_endpoint: `${authority}/oauth2/v2.0/token`,
          end_session_endpoint: `${authority}/oauth2/v2.0/logout`,
          jwks_uri: `${authority}/discovery/v2.0/keys`,
        },
      })
    }
    if (url.pathname.endsWith('/authorize')) {
      nonce = url.searchParams.get('nonce')!
      const target = `${url.searchParams.get('redirect_uri')}#code=code&state=${encodeURIComponent(url.searchParams.get('state')!)}`
      return route.fulfill({
        contentType: 'text/html',
        body: `<script>location.replace(${JSON.stringify(target)})</script>`,
      })
    }
    if (url.pathname.endsWith('/logout')) {
      const target = url.searchParams.get('post_logout_redirect_uri') ?? '/'
      return route.fulfill({
        contentType: 'text/html',
        body: `<script>location.replace(${JSON.stringify(target)})</script>`,
      })
    }
    const seconds = Math.floor(Date.now() / 1000)
    const claims = {
      aud: '00000000-0000-0000-0000-000000000000',
      iss: `${authority}/v2.0`,
      iat: seconds,
      nbf: seconds,
      exp: seconds + 3600,
      oid: server.user.id,
      sub: server.user.id,
      tid: tenantId,
      name: server.user.name,
      preferred_username: 'user@example.test',
      nonce,
      ver: '2.0',
    }
    return route.fulfill({
      headers: cors,
      json: {
        token_type: 'Bearer',
        scope: 'openid profile offline_access api://smoke-test/access_as_user',
        expires_in: 3600,
        ext_expires_in: 3600,
        access_token: await server.issueToken(),
        refresh_token: 'refresh',
        id_token: `${encode({ alg: 'none', typ: 'JWT' })}.${encode(claims)}.signature`,
        client_info: encode({ uid: server.user.id, utid: tenantId }),
      },
    })
  })
}

function answers(server: FakeServer): Record<string, object> {
  return {
    '/api/me': {
      id: server.user.id,
      displayName: server.user.name,
      timeZone: 'UTC',
      dayStartHour: 4,
    },
    '/api/decks': {
      decks: [
        {
          id: '00000000-0000-0000-0000-0000000000d1',
          parentId: null,
          name: 'Default',
          description: null,
          presetId: '00000000-0000-0000-0000-0000000000b1',
          presetName: 'Default',
          isDefault: true,
          counts: { new: 3, learning: 2, due: 1, total: 6, buried: 0 },
        },
      ],
    },
    '/api/presets': { presets: [] },
  }
}

async function mockApi(page: Page, server: FakeServer) {
  const headers = {
    'Access-Control-Allow-Origin': '*',
    'Access-Control-Allow-Headers': 'authorization, content-type',
  }
  await page.route('https://api.example.test/api/*', (route) => {
    const request = route.request()
    if (request.method() === 'OPTIONS') {
      return route.fulfill({ status: 204, headers })
    }
    if (request.headers()['authorization'] !== `Bearer ${server.validToken}`) {
      return route.fulfill({ status: 401, headers })
    }
    return route.fulfill({
      headers,
      json: answers(server)[new URL(request.url()).pathname],
    })
  })
}

export const test = base.extend<{
  server: FakeServer
  signIn: (path?: string) => Promise<void>
}>({
  server: async ({ page }, provide) => {
    const server = new FakeServer()
    await mockSignIn(page, server)
    await mockApi(page, server)
    await provide(server)
  },
  signIn: async ({ page, server }, provide) => {
    expect(server.tokens).toBe(0)
    await provide(async (path = '/') => {
      await page.goto(path)
      await page.getByRole('button', { name: 'Sign in' }).click()
    })
  },
})
