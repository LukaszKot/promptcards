export function apiBaseUrl(): string {
  return required('VITE_API_BASE_URL')
}

export function authConfig() {
  return {
    clientId: required('VITE_AUTH_CLIENT_ID'),
    authority: required('VITE_AUTH_AUTHORITY'),
    apiScope: required('VITE_API_SCOPE'),
  }
}

function required(name: keyof ImportMetaEnv): string {
  const value = import.meta.env[name]
  if (!value) {
    throw new Error(`${name} is not set.`)
  }
  return value
}
