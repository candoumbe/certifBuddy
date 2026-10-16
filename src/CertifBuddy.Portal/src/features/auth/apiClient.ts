export type AuthenticatedFetch = (path: string, init?: RequestInit) => Promise<Response>

export class ApiAccessError extends Error {
  readonly status: number

  constructor(status: number) {
    super(`API access failed (${status}).`)
    this.status = status
  }
}

export function createAuthenticatedFetch(
  getAccessToken: () => Promise<string>,
  accessDenied: (status: number) => void,
  send: typeof fetch = fetch,
): AuthenticatedFetch {
  return async function authenticatedFetch(path, init) {
    if (!path.startsWith('/api/') || path.includes('\\')) {
      throw new Error('Authenticated requests must target the same-origin API.')
    }
    const token = await getAccessToken()
    const headers = new Headers(init?.headers)
    headers.set('Authorization', `Bearer ${token}`)
    const response = await send(path, {
      ...init,
      headers,
      cache: 'no-store',
      redirect: 'error',
      credentials: 'omit',
    })
    if (response.status === 401 || response.status === 403) {
      accessDenied(response.status)
      throw new ApiAccessError(response.status)
    }
    return response
  }
}
