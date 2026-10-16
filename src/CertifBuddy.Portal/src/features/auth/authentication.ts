export interface AuthenticationConfig {
  publishableKey: string
  jwtTemplate: string
}

export class AuthenticationConfigurationError extends Error {}

export function isAuthenticationConfig(value: unknown): value is AuthenticationConfig {
  if (typeof value !== 'object' || value === null || Array.isArray(value)) return false
  const config = value as Record<string, unknown>
  return typeof config.publishableKey === 'string'
    && /^pk_(test|live)_[A-Za-z0-9_-]{8,}$/.test(config.publishableKey)
    && typeof config.jwtTemplate === 'string'
    && /^[A-Za-z0-9_-]{1,64}$/.test(config.jwtTemplate)
}

export async function getAuthenticationConfig(send: typeof fetch = fetch): Promise<AuthenticationConfig> {
  const response = await send('/api/auth/config', { cache: 'no-store' })
  if (response.status === 503) {
    throw new AuthenticationConfigurationError('Clerk is not configured.')
  }
  if (!response.ok) throw new Error('Unable to load authentication configuration.')
  const config: unknown = await response.json()
  if (!isAuthenticationConfig(config)) throw new Error('Invalid authentication configuration.')
  return config
}
