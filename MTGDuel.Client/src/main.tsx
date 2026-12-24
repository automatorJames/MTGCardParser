import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import './index.css'
import App from './App.tsx'
import { watchBuild } from './buildWatch.ts'

// A new server (a publish, a restart) reloads the page.
watchBuild()

// The page's right clicks are its own: the browser's menu shows only where text is typed (to paste).
window.addEventListener('contextmenu', (e) => {
  if (!(e.target instanceof Element && e.target.closest('input, textarea'))) e.preventDefault()
}, true)

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <App />
  </StrictMode>,
)
