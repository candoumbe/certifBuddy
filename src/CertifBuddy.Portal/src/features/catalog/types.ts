export type Locale = 'fr' | 'en'
export type ContentLanguage = '' | 'fr' | 'en'
export type CertificationStatus = 'active' | 'outdated'

export interface Certification {
  id: string
  provider: string
  code: string
  title: string
  versionLabel: string
  language: 'fr' | 'en'
  status: CertificationStatus
}

export interface CertificationFilters {
  search: string
  provider: string
  language: ContentLanguage
  status: '' | CertificationStatus
}
