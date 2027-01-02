export class ApiError extends Error {
  readonly status: number

  constructor(status: number, message: string) {
    super(message)
    this.status = status
  }
}

type Answer<T> = { data?: T; error?: unknown; response: Response }

export async function send<T>(call: Promise<Answer<T>>): Promise<T> {
  const { data, error, response } = await call
  if (!response.ok) {
    throw new ApiError(response.status, detailOf(error))
  }
  return data as T
}

function detailOf(error: unknown) {
  const detail =
    typeof error === 'object' && error && 'detail' in error && error.detail
  return typeof detail === 'string' && detail
    ? detail
    : 'Something went wrong. Try again.'
}
