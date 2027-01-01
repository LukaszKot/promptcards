import { QueryClient } from '@tanstack/react-query'
import { SignInRequiredError } from './client'
import { ApiError } from './send'

const maxRetries = 3

export function createQueryClient() {
  return new QueryClient({
    defaultOptions: {
      queries: {
        retry: (failures, error) =>
          failures < maxRetries &&
          !(error instanceof SignInRequiredError) &&
          !(error instanceof ApiError && error.status < 500),
      },
    },
  })
}
