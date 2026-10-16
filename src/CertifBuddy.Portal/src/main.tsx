import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import './index.css'
import AuthenticatedPortal from './features/auth/AuthenticatedPortal.tsx'

const root = document.getElementById('root')
if (!root) {
  throw new Error('The application root element is missing.')
}

createRoot(root).render(
  <StrictMode>
    <AuthenticatedPortal />
  </StrictMode>,
)
