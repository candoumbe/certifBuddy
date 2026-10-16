import { useEffect, useState } from 'react'
import { ClerkProvider } from '@clerk/react'
import AuthenticatedPortal from './AuthenticatedPortal'
import {
  getAuthenticationConfig,
  type AuthenticationConfig,
} from './authentication'

export default function AuthenticationBootstrap() {
  const [config, setConfig] = useState<AuthenticationConfig>()
  const [failed, setFailed] = useState(false)
  const [retry, setRetry] = useState(0)
  const french = navigator.language.toLowerCase().startsWith('fr')

  useEffect(() => {
    let cancelled = false
    void getAuthenticationConfig().then(
      value => { if (!cancelled) setConfig(value) },
      () => { if (!cancelled) setFailed(true) },
    )
    return () => { cancelled = true }
  }, [retry])

  if (!config) {
    return failed
      ? (
        <section className="account-bar" role="alert">
          <p>{french
            ? 'La configuration Clerk est indisponible. Vérifiez les paramètres puis réessayez.'
            : 'Clerk configuration is unavailable. Check the settings and try again.'}</p>
          <button type="button" onClick={() => { setFailed(false); setRetry(retry + 1) }}>
            {french ? 'Réessayer' : 'Try again'}
          </button>
        </section>
      )
      : <p role="status">{french ? 'Chargement…' : 'Loading…'}</p>
  }

  return (
    <ClerkProvider publishableKey={config.publishableKey}>
      <AuthenticatedPortal jwtTemplate={config.jwtTemplate} />
    </ClerkProvider>
  )
}
