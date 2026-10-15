import { useEffect, useState } from 'react'
import './App.css'

type Locale = 'fr' | 'en'
type ContentLanguage = '' | 'fr' | 'en'
type CertificationStatus = 'active' | 'outdated'

interface Certification {
  id: string
  provider: string
  code: string
  title: string
  versionLabel: string
  language: 'fr' | 'en'
  status: CertificationStatus
}

const translations = {
  fr: {
    brand: 'CERTIF BUDDY',
    navCatalog: 'Catalogue',
    navLibrary: 'Mes cartes',
    navProgress: 'Progression',
    heroEyebrow: 'Votre prochaine étape commence ici',
    heroTitle: 'Préparez vos certifications',
    heroDescription:
      'Retrouvez les certifications qui vous intéressent et, bientôt, les ressources partagées par votre communauté.',
    demoNotice:
      'Aperçu local — données de démonstration. Le partage, la connexion et les ressources réelles ne sont pas encore activés.',
    searchLabel: 'Rechercher',
    searchPlaceholder: 'Nom, organisme ou code…',
    providerLabel: 'Organisme',
    allProviders: 'Tous les organismes',
    contentLanguageLabel: 'Langue du contenu',
    allLanguages: 'Toutes les langues',
    french: 'Français',
    english: 'Anglais',
    statusLabel: 'Statut',
    allStatuses: 'Tous les statuts',
    active: 'Actuelle',
    outdated: 'À vérifier',
    resultsSingular: 'certification',
    resultsPlural: 'certifications',
    loading: 'Chargement du catalogue…',
    loadError: 'Le catalogue est indisponible. Vérifiez que l’API est démarrée, puis réessayez.',
    retry: 'Réessayer',
    emptyTitle: 'Aucun résultat',
    emptyDescription: 'Modifiez votre recherche ou vos filtres pour voir d’autres certifications.',
    itemLanguage: 'Contenu',
    version: 'Version',
    cardAction: 'Bientôt disponible',
    nextTitle: 'Un espace de préparation, pas à pas',
    nextDescription:
      'La première étape pose les bases du catalogue. Le partage de ressources, la création de cartes et les révisions arriveront dans les prochaines versions.',
    footer: 'Conçu pour apprendre à votre rythme.',
    languageButton: 'Passer en anglais',
  },
  en: {
    brand: 'CERTIF BUDDY',
    navCatalog: 'Catalog',
    navLibrary: 'My flashcards',
    navProgress: 'Progress',
    heroEyebrow: 'Your next step starts here',
    heroTitle: 'Prepare for your certifications',
    heroDescription:
      'Find certifications that matter to you and, soon, learning resources shared by your community.',
    demoNotice:
      'Local preview — demonstration data. Sign-in, sharing and real resources are not enabled yet.',
    searchLabel: 'Search',
    searchPlaceholder: 'Name, provider or code…',
    providerLabel: 'Provider',
    allProviders: 'All providers',
    contentLanguageLabel: 'Content language',
    allLanguages: 'All languages',
    french: 'French',
    english: 'English',
    statusLabel: 'Status',
    allStatuses: 'All statuses',
    active: 'Current',
    outdated: 'Review needed',
    resultsSingular: 'certification',
    resultsPlural: 'certifications',
    loading: 'Loading catalog…',
    loadError: 'The catalog is unavailable. Check that the API is running, then try again.',
    retry: 'Try again',
    emptyTitle: 'No results',
    emptyDescription: 'Change your search or filters to see other certifications.',
    itemLanguage: 'Content',
    version: 'Version',
    cardAction: 'Coming soon',
    nextTitle: 'A learning space, one step at a time',
    nextDescription:
      'This first step lays the foundation for the catalog. Resource sharing, flashcard creation and reviews will follow in future versions.',
    footer: 'Built for learning at your own pace.',
    languageButton: 'Passer en français',
  },
} satisfies Record<Locale, Record<string, string>>

const providers = ['AWS', 'Microsoft', 'PeopleCert']

function isCertification(value: unknown): value is Certification {
  if (typeof value !== 'object' || value === null) {
    return false
  }

  const item = value as Record<string, unknown>
  return (
    typeof item.id === 'string' &&
    typeof item.provider === 'string' &&
    typeof item.code === 'string' &&
    typeof item.title === 'string' &&
    typeof item.versionLabel === 'string' &&
    (item.language === 'fr' || item.language === 'en') &&
    (item.status === 'active' || item.status === 'outdated')
  )
}

function getInitialLocale(): Locale {
  return navigator.language.toLowerCase().startsWith('fr') ? 'fr' : 'en'
}

function App() {
  const [locale, setLocale] = useState<Locale>(getInitialLocale)
  const [search, setSearch] = useState('')
  const [provider, setProvider] = useState('')
  const [contentLanguage, setContentLanguage] = useState<ContentLanguage>('')
  const [status, setStatus] = useState('')
  const [certifications, setCertifications] = useState<Certification[]>([])
  const [isLoading, setIsLoading] = useState(true)
  const [hasError, setHasError] = useState(false)
  const [retryKey, setRetryKey] = useState(0)
  const copy = translations[locale]

  useEffect(() => {
    document.documentElement.lang = locale
  }, [locale])

  useEffect(() => {
    const controller = new AbortController()
    const parameters = new URLSearchParams()

    if (search.trim()) parameters.set('search', search.trim())
    if (provider) parameters.set('provider', provider)
    if (contentLanguage) parameters.set('language', contentLanguage)
    if (status) parameters.set('status', status)

    async function loadCatalog() {
      setIsLoading(true)
      setHasError(false)

      try {
        const response = await fetch(`/api/certifications?${parameters.toString()}`, {
          signal: controller.signal,
        })

        if (!response.ok) {
          throw new Error(`Catalog request failed with status ${response.status}`)
        }

        const payload: unknown = await response.json()
        if (!Array.isArray(payload) || !payload.every(isCertification)) {
          throw new Error('Catalog response does not match the expected format')
        }

        setCertifications(payload)
      } catch (error) {
        if (controller.signal.aborted) return

        console.error('Unable to load the certification catalog.', error)
        setHasError(true)
        setCertifications([])
      } finally {
        if (!controller.signal.aborted) setIsLoading(false)
      }
    }

    void loadCatalog()
    return () => controller.abort()
  }, [contentLanguage, provider, retryKey, search, status])

  return (
    <div className="app-shell">
      <header className="topbar">
        <a
          className="brand"
          href="/"
          aria-label={locale === 'fr' ? 'Certif Buddy — accueil' : 'Certif Buddy — home'}
        >
          <span className="brand-mark" aria-hidden="true">
            cb
          </span>
          <span>{copy.brand}</span>
        </a>

        <nav className="main-nav" aria-label={locale === 'fr' ? 'Navigation principale' : 'Main navigation'}>
          <a className="nav-link nav-link-active" href="#catalog">
            {copy.navCatalog}
          </a>
          <span className="nav-link nav-link-disabled" aria-disabled="true">
            {copy.navLibrary}
          </span>
          <span className="nav-link nav-link-disabled" aria-disabled="true">
            {copy.navProgress}
          </span>
        </nav>

        <button
          className="language-toggle"
          type="button"
          onClick={() => setLocale(locale === 'fr' ? 'en' : 'fr')}
          aria-label={copy.languageButton}
        >
          <span aria-hidden="true">◎</span>
          {locale.toUpperCase()}
        </button>
      </header>

      <main>
        <section className="hero" aria-labelledby="page-title">
          <div className="hero-copy">
            <p className="eyebrow">
              <span className="eyebrow-dot" aria-hidden="true" />
              {copy.heroEyebrow}
            </p>
            <h1 id="page-title">{copy.heroTitle}</h1>
            <p className="hero-description">{copy.heroDescription}</p>
          </div>
          <div className="hero-decoration" aria-hidden="true">
            <span className="decoration-orbit orbit-one" />
            <span className="decoration-orbit orbit-two" />
            <span className="decoration-star">✳</span>
            <span className="decoration-card">
              <span>AZ</span>
              <span className="decoration-card-line" />
              <span className="decoration-card-line short" />
            </span>
          </div>
        </section>

        <div className="demo-notice" role="status">
          <span className="notice-icon" aria-hidden="true">
            i
          </span>
          <p>{copy.demoNotice}</p>
        </div>

        <section className="catalog-section" id="catalog" aria-labelledby="catalog-title">
          <div className="section-heading">
            <div>
              <p className="section-kicker">{locale === 'fr' ? 'EXPLORER' : 'EXPLORE'}</p>
              <h2 id="catalog-title">{copy.navCatalog}</h2>
            </div>
            <p className="result-count" aria-live="polite">
              {!isLoading &&
                !hasError &&
                `${certifications.length} ${certifications.length === 1 ? copy.resultsSingular : copy.resultsPlural}`}
            </p>
          </div>

          <div className="filters" role="search">
            <label className="filter-field search-field">
              <span>{copy.searchLabel}</span>
              <span className="input-wrap">
                <svg viewBox="0 0 20 20" aria-hidden="true">
                  <circle cx="8.8" cy="8.8" r="5.8" />
                  <path d="m13.2 13.2 4 4" />
                </svg>
                <input
                  type="search"
                  value={search}
                  onChange={(event) => setSearch(event.target.value)}
                  placeholder={copy.searchPlaceholder}
                />
              </span>
            </label>

            <label className="filter-field">
              <span>{copy.providerLabel}</span>
              <select value={provider} onChange={(event) => setProvider(event.target.value)}>
                <option value="">{copy.allProviders}</option>
                {providers.map((item) => (
                  <option key={item} value={item}>
                    {item}
                  </option>
                ))}
              </select>
            </label>

            <label className="filter-field">
              <span>{copy.contentLanguageLabel}</span>
              <select
                value={contentLanguage}
                onChange={(event) => setContentLanguage(event.target.value as ContentLanguage)}
              >
                <option value="">{copy.allLanguages}</option>
                <option value="fr">{copy.french}</option>
                <option value="en">{copy.english}</option>
              </select>
            </label>

            <label className="filter-field">
              <span>{copy.statusLabel}</span>
              <select value={status} onChange={(event) => setStatus(event.target.value)}>
                <option value="">{copy.allStatuses}</option>
                <option value="active">{copy.active}</option>
                <option value="outdated">{copy.outdated}</option>
              </select>
            </label>
          </div>

          {isLoading ? (
            <p className="state-message" role="status">
              <span className="loading-spinner" aria-hidden="true" />
              {copy.loading}
            </p>
          ) : hasError ? (
            <div className="state-message error-state" role="alert">
              <p>{copy.loadError}</p>
              <button type="button" className="retry-button" onClick={() => setRetryKey((key) => key + 1)}>
                {copy.retry}
              </button>
            </div>
          ) : certifications.length === 0 ? (
            <div className="state-message empty-state">
              <span className="empty-icon" aria-hidden="true">
                ?
              </span>
              <h3>{copy.emptyTitle}</h3>
              <p>{copy.emptyDescription}</p>
            </div>
          ) : (
            <ul className="certification-grid">
              {certifications.map((certification) => (
                <li className="certification-card" key={certification.id}>
                  <div className="card-topline">
                    <span className="provider-mark" aria-hidden="true">
                      {certification.provider.slice(0, 1)}
                    </span>
                    <span className={`status-pill status-${certification.status}`}>
                      <span className="status-dot" />
                      {copy[certification.status]}
                    </span>
                  </div>
                  <p className="certification-provider">{certification.provider}</p>
                  <h3>{certification.title}</h3>
                  <p className="certification-code">{certification.code}</p>
                  <div className="card-meta">
                    <span>
                      <span className="meta-label">{copy.version}</span>
                      {certification.versionLabel}
                    </span>
                    <span>
                      <span className="meta-label">{copy.itemLanguage}</span>
                      {certification.language.toUpperCase()}
                    </span>
                  </div>
                  <div className="card-footer">
                    <span>{copy.cardAction}</span>
                    <span aria-hidden="true">↗</span>
                  </div>
                </li>
              ))}
            </ul>
          )}
        </section>

        <section className="next-step">
          <span className="next-step-icon" aria-hidden="true">
            ✦
          </span>
          <div>
            <h2>{copy.nextTitle}</h2>
            <p>{copy.nextDescription}</p>
          </div>
        </section>
      </main>

      <footer className="footer">
        <span className="footer-brand">certif buddy</span>
        <span>{copy.footer}</span>
        <span className="footer-version">POC · 0.1.0</span>
      </footer>
    </div>
  )
}

export default App
