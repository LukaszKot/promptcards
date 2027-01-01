import { randomUUID } from 'node:crypto'
import { test as base } from '@playwright/test'
import { mockSignIn, type User } from '../e2e/fixtures.ts'

export async function issueToken(user: User) {
  const response = await fetch(`${process.env.ISSUER_URL}/token`, {
    method: 'POST',
    body: new URLSearchParams({
      grant_type: 'client_credentials',
      client_id: 'promptcards-web-e2e',
      client_secret: 'test-secret',
      oid: user.id,
      name: user.name,
    }),
  })
  if (!response.ok) {
    throw new Error(`The mock issuer answered ${response.status}.`)
  }
  const { access_token } = (await response.json()) as { access_token: string }
  return access_token
}

export const test = base.extend<{ signIn: () => Promise<User> }>({
  signIn: async ({ page }, provide) => {
    await provide(async () => {
      const id = randomUUID()
      const user = { id, name: `User ${id.slice(0, 8)}` }
      await mockSignIn(page, { user, issueToken: () => issueToken(user) })
      await page.goto('/')
      await page.getByRole('button', { name: 'Sign in' }).click()
      return user
    })
  },
})
