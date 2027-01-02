import { expect } from '@playwright/test'
import { apiPort } from './settings.ts'

export async function callApi<T>(
  token: string,
  path: string,
  body?: object,
): Promise<T> {
  const response = await fetch(`http://localhost:${apiPort}${path}`, {
    method: body ? 'POST' : 'GET',
    headers: {
      Authorization: `Bearer ${token}`,
      'Content-Type': 'application/json',
    },
    body: body && JSON.stringify(body),
  })
  expect(response.ok).toBe(true)
  return (await response.json()) as T
}
