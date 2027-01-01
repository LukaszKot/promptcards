import { InteractionStatus } from '@azure/msal-browser'
import { useMsal } from '@azure/msal-react'
import { useCallback, useState } from 'react'
import ApiProvider from './api/ApiProvider'
import Shell from './components/Shell'
import SignInPage from './components/SignInPage'
import UpdatePrompt from './components/UpdatePrompt'

export default function App() {
  return (
    <>
      <Session />
      <UpdatePrompt />
    </>
  )
}

function Session() {
  const { instance, accounts, inProgress } = useMsal()
  const [signInRequired, setSignInRequired] = useState(false)
  const requireSignIn = useCallback(() => setSignInRequired(true), [])
  const activeId = instance.getActiveAccount()?.homeAccountId
  const account =
    accounts.find(({ homeAccountId }) => homeAccountId === activeId) ??
    accounts[0]

  if (account && !signInRequired) {
    return (
      <ApiProvider
        key={account.homeAccountId}
        account={account}
        onSignInRequired={requireSignIn}
      >
        <Shell />
      </ApiProvider>
    )
  }
  return inProgress === InteractionStatus.None ? <SignInPage /> : null
}
