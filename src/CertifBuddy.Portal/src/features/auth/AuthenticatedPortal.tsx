import { useEffect, useState } from 'react'
import { useAuth, useClerk } from '@clerk/react'
import CatalogPage from '../catalog/CatalogPage'
import { ApiAccessError, createAuthenticatedFetch } from './apiClient'
import type { AuthenticatedFetch } from './apiClient'
import './AuthenticatedPortal.css'

type State =
  | { kind: 'loading' | 'signedOut' | 'error' | 'denied' }
  | { kind: 'ready'; request: AuthenticatedFetch }

const translations = {
  fr: {
    loading: 'Connexion en cours…',
    signedOut: 'Connectez-vous avec votre compte invité.',
    error: 'La connexion a échoué. Réessayez sans transmettre de jeton ni de données personnelles.',
    denied: 'Ce compte n’est pas admis ou a été désactivé.',
    signIn: 'Se connecter', signOut: 'Se déconnecter', retry: 'Réessayer',
  },
  en: {
    loading: 'Signing in…',
    signedOut: 'Sign in with your invited account.',
    error: 'Sign-in failed. Try again without sharing tokens or personal data.',
    denied: 'This account is not admitted or has been disabled.',
    signIn: 'Sign in', signOut: 'Sign out', retry: 'Try again',
  },
}

export default function AuthenticatedPortal({ jwtTemplate }: { jwtTemplate: string }) {
  const { isLoaded, isSignedIn, getToken } = useAuth()
  const clerk = useClerk()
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
      if (!isLoaded) {
        setState({ kind: 'loading' })
        return
      }
      if (!isSignedIn) {
        setState({ kind: 'signedOut' })
        return
      }
      setState({ kind: 'loading' })
      try {
        const request = createAuthenticatedFetch(
          async function acquireAccessToken() {
            const token = await getToken({ template: jwtTemplate })
            if (!token) throw new Error('Clerk did not return an API token.')
            return token
          },
          function accessDenied(status) {
            if (!cancelled) setState({ kind: status === 403 ? 'denied' : 'signedOut' })
          },
        )
        const response = await request('/api/me/profile')
        if (!response.ok) throw new Error('Unable to verify account admission.')
        if (!cancelled) setState({ kind: 'ready', request })
      } catch (error) {
        if (!cancelled && !(error instanceof ApiAccessError)) setState({ kind: 'error' })
      }
    }
    void connect()
    return () => { cancelled = true }
  }, [getToken, isLoaded, isSignedIn, jwtTemplate, retry])

  async function signIn() {
    setBusy(true)
    try {
      await clerk.openSignIn({})
      setBusy(false)
    } catch {
      setBusy(false)
      setState({ kind: 'error' })
    }
  }

  async function signOut() {
    setBusy(true)
    try {
      await clerk.signOut()
    } catch {
      setBusy(false)
      setState({ kind: 'error' })
      return
    }
    setBusy(false)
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
        {state.kind === 'error' && (
          <button type="button" onClick={() => { setBusy(false); setRetry(retry + 1) }}>
            {copy.retry}
          </button>
        )}
      </section>
      {state.kind === 'ready' && <CatalogPage request={state.request} locale={locale} onLocaleChange={setLocale} />}
    </>
  )
}
