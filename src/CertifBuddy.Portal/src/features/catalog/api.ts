import type { Certification, CertificationFilters } from './types'
import type { AuthenticatedFetch } from '../auth/apiClient'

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

export async function fetchCertifications(
  filters: CertificationFilters,
  signal: AbortSignal,
  request: AuthenticatedFetch,
): Promise<Certification[]> {
  const parameters = new URLSearchParams()

  if (filters.search.trim()) parameters.set('search', filters.search.trim())
  if (filters.provider) parameters.set('provider', filters.provider)
  if (filters.language) parameters.set('language', filters.language)
  if (filters.status) parameters.set('status', filters.status)

  const response = await request(`/api/certifications?${parameters.toString()}`, { signal })
  if (!response.ok) {
    throw new Error(`Catalog request failed with status ${response.status}`)
  }

  const payload: unknown = await response.json()
  if (!Array.isArray(payload) || !payload.every(isCertification)) {
    throw new Error('Catalog response does not match the expected format')
  }

  return payload
}
