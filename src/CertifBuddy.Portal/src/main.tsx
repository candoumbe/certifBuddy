import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import './index.css'
import AuthenticationBootstrap from './features/auth/AuthenticationBootstrap'

const root = document.getElementById('root')
if (!root) {
  throw new Error('The application root element is missing.')
}

createRoot(root).render(<StrictMode><AuthenticationBootstrap /></StrictMode>)
