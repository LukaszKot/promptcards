import {
  AuthError,
  CacheLookupPolicy,
  InteractionRequiredAuthError,
  type AccountInfo,
} from '@azure/msal-browser'
import { useMsal } from '@azure/msal-react'
import { useMemo, type ReactNode } from 'react'
import { authConfig } from '../config'
import { ApiContext } from './apiContext'
import { createApiClient, SignInRequiredError } from './client'

type Props = {
  account: AccountInfo
  onSignInRequired: () => void
  children: ReactNode
}

export default function ApiProvider({
  account,
  onSignInRequired,
  children,
}: Props) {
  const { instance } = useMsal()
  const client = useMemo(
    () =>
      createApiClient(async () => {
        try {
          const { accessToken } = await instance.acquireTokenSilent({
            scopes: [authConfig().apiScope],
            account,
            cacheLookupPolicy: CacheLookupPolicy.AccessTokenAndRefreshToken,
          })
          return accessToken
        } catch (error) {
          throw isSessionExpired(error) ? new SignInRequiredError() : error
        }
      }, onSignInRequired),
    [instance, account, onSignInRequired],
  )

  return <ApiContext value={client}>{children}</ApiContext>
}

function isSessionExpired(error: unknown) {
  return (
    error instanceof InteractionRequiredAuthError ||
    (error instanceof AuthError && error.errorCode === 'invalid_grant')
  )
}
