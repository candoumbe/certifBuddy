import { BrowserCacheLocation, PublicClientApplication } from '@azure/msal-browser'

interface AuthenticationConfig {
  tenantId: string
  clientId: string
  authority: string
  apiScope: string
}

export class AuthenticationConfigurationError extends Error {}

export function isAuthenticationConfig(value: unknown): value is AuthenticationConfig {
  if (typeof value !== 'object' || value === null) return false
  const config = value as Record<string, unknown>
  const guid = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i
  return typeof config.tenantId === 'string' && guid.test(config.tenantId)
    && typeof config.clientId === 'string' && guid.test(config.clientId)
    && config.authority === `https://login.microsoftonline.com/${config.tenantId}/v2.0`
    && typeof config.apiScope === 'string'
    && /^api:\/\/[0-9a-f-]{36}\/[^\s/]+$/i.test(config.apiScope)
}

async function initializeAuthentication() {
  const response = await fetch('/api/auth/config', { cache: 'no-store' })
  if (response.status === 503) {
    throw new AuthenticationConfigurationError('Entra is not configured.')
  }
  if (!response.ok) throw new Error('Unable to load authentication configuration.')
  const config: unknown = await response.json()
  if (!isAuthenticationConfig(config)) throw new Error('Invalid authentication configuration.')
  const client = new PublicClientApplication({
    auth: {
      clientId: config.clientId,
      authority: config.authority,
      redirectUri: window.location.origin,
      postLogoutRedirectUri: window.location.origin,
    },
    cache: { cacheLocation: BrowserCacheLocation.SessionStorage },
  })
  await client.initialize()
  const result = await client.handleRedirectPromise()
  const account = result?.account ?? client.getActiveAccount() ?? client.getAllAccounts()[0]
  if (account) client.setActiveAccount(account)
  return { client, scopes: [config.apiScope] }
}

let initialization: ReturnType<typeof initializeAuthentication> | undefined

export function getAuthentication() {
  initialization ??= initializeAuthentication().catch(function resetOnFailure(error: unknown) {
    initialization = undefined
    throw error
  })
  return initialization
}
