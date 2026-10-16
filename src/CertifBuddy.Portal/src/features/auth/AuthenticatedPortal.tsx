import { useEffect, useState } from 'react'
import { InteractionRequiredAuthError } from '@azure/msal-browser'
import CatalogPage from '../catalog/CatalogPage'
import { ApiAccessError, createAuthenticatedFetch } from './apiClient'
import type { AuthenticatedFetch } from './apiClient'
import { AuthenticationConfigurationError, getAuthentication } from './authentication'
import './AuthenticatedPortal.css'

type State =
  | { kind: 'loading' | 'signedOut' | 'unconfigured' | 'error' | 'denied' }
  | { kind: 'ready'; request: AuthenticatedFetch }

const translations = {
  fr: {
    loading: 'Connexion en cours…',
    signedOut: 'Connectez-vous avec votre compte professionnel.',
    unconfigured: 'Entra ID doit être configuré avant de pouvoir utiliser le portail.',
    error: 'La connexion a échoué. Réessayez sans transmettre de jeton ni de données personnelles.',
    denied: 'Ce compte n’est pas admis ou a été désactivé.',
    signIn: 'Se connecter', signOut: 'Se déconnecter', retry: 'Réessayer',
  },
  en: {
    loading: 'Signing in…',
    signedOut: 'Sign in with your work account.',
    unconfigured: 'Configure Entra ID before using the portal.',
    error: 'Sign-in failed. Try again without sharing tokens or personal data.',
    denied: 'This account is not admitted or has been disabled.',
    signIn: 'Sign in', signOut: 'Sign out', retry: 'Try again',
  },
}

export default function AuthenticatedPortal() {
  const [locale, setLocale] = useState<'fr' | 'en'>(
    navigator.language.toLowerCase().startsWith('fr') ? 'fr' : 'en',
  )
  const [state, setState] = useState<State>({ kind: 'loading' })
  const [retry, setRetry] = useState(0)
  const [busy, setBusy] = useState(false)
  const copy = translations[locale]

  useEffect(() => {
    document.documentElement.lang = locale
  }, [locale])

  useEffect(() => {
    let cancelled = false
    async function connect() {
      setState({ kind: 'loading' })
      try {
        const { client, scopes } = await getAuthentication()
        if (cancelled) return
        const account = client.getActiveAccount()
        if (!account) {
          if (!cancelled) setState({ kind: 'signedOut' })
          return
        }
        const request = createAuthenticatedFetch(
          async function acquireAccessToken() {
            try {
              const result = await client.acquireTokenSilent({ account, scopes })
              return result.accessToken
            } catch (error) {
              if (!cancelled) setState({
                kind: error instanceof InteractionRequiredAuthError ? 'signedOut' : 'error',
              })
              throw error
            }
          },
          function accessDenied(status) {
            if (!cancelled) setState({ kind: status === 403 ? 'denied' : 'signedOut' })
          },
        )
        const response = await request('/api/me/profile')
        if (!response.ok) throw new Error('Unable to verify account admission.')
        if (!cancelled) setState({ kind: 'ready', request })
      } catch (error) {
        if (!cancelled && !(error instanceof ApiAccessError) && !(error instanceof InteractionRequiredAuthError)) {
          setState({ kind: error instanceof AuthenticationConfigurationError ? 'unconfigured' : 'error' })
        }
      }
    }
    void connect()
    return () => { cancelled = true }
  }, [retry])

  async function signIn() {
    setBusy(true)
    try {
      const { client, scopes } = await getAuthentication()
      await client.loginRedirect({ scopes, prompt: 'select_account' })
    } catch {
      setBusy(false)
      setState({ kind: 'error' })
    }
  }

  async function signOut() {
    setBusy(true)
    try {
      const { client } = await getAuthentication()
      await client.logoutRedirect({ account: client.getActiveAccount() })
    } catch {
      setBusy(false)
      setState({ kind: 'error' })
    }
  }

  return (
    <>
      <section className="account-bar" aria-label={locale === 'fr' ? 'Compte' : 'Account'}>
        <strong>Certif Buddy</strong>
        <button type="button" onClick={() => setLocale(locale === 'fr' ? 'en' : 'fr')}>
          {locale.toUpperCase()}
        </button>
        {state.kind !== 'ready' && <p role="status">{copy[state.kind]}</p>}
        {(state.kind === 'signedOut' || state.kind === 'denied') && (
          <button type="button" disabled={busy} onClick={signIn}>{copy.signIn}</button>
        )}
        {(state.kind === 'ready' || state.kind === 'denied' || state.kind === 'error') && (
          <button type="button" disabled={busy} onClick={signOut}>{copy.signOut}</button>
        )}
        {(state.kind === 'error' || state.kind === 'unconfigured') && (
          <button type="button" onClick={() => { setBusy(false); setRetry(retry + 1) }}>
            {copy.retry}
          </button>
        )}
      </section>
      {state.kind === 'ready' && <CatalogPage request={state.request} locale={locale} onLocaleChange={setLocale} />}
    </>
  )
}
