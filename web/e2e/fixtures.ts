import { test as base, type Page } from '@playwright/test'

const authority = 'https://login.example.test/smoke-test'
const userId = '00000000-0000-0000-0000-0000000000a1'
const tenantId = '00000000-0000-0000-0000-0000000000ff'

function encode(value: object) {
  return Buffer.from(JSON.stringify(value)).toString('base64url')
}

async function mockSignIn(page: Page) {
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
      oid: userId,
      sub: userId,
      tid: tenantId,
      name: 'Ada Lovelace',
      preferred_username: 'ada@example.test',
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
        access_token: 'token',
        refresh_token: 'refresh',
        id_token: `${encode({ alg: 'none', typ: 'JWT' })}.${encode(claims)}.signature`,
        client_info: encode({ uid: userId, utid: tenantId }),
      },
    })
  })
}

async function mockApi(page: Page) {
  const headers = {
    'Access-Control-Allow-Origin': '*',
    'Access-Control-Allow-Headers': 'authorization, content-type',
  }
  await page.route('https://api.example.test/api/me', (route) => {
    const request = route.request()
    if (request.method() === 'OPTIONS') {
      return route.fulfill({ status: 204, headers })
    }
    if (request.headers()['authorization'] !== 'Bearer token') {
      return route.fulfill({ status: 401, headers })
    }
    return route.fulfill({
      headers,
      json: {
        id: userId,
        displayName: 'Ada Lovelace',
        timeZone: 'UTC',
        dayStartHour: 4,
      },
    })
  })
}

export const test = base.extend<{ signIn: (path?: string) => Promise<void> }>({
  signIn: async ({ page }, provide) => {
    await mockSignIn(page)
    await mockApi(page)
    await provide(async (path = '/') => {
      await page.goto(path)
      await page.getByRole('button', { name: 'Sign in' }).click()
    })
  },
})
