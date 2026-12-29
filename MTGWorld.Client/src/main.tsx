import { createRoot } from 'react-dom/client'
import './index.css'
import { listen } from './ui/aids/errors.ts'
import { watchBuild } from './renew.ts'
import { App } from './ui/App.tsx'

listen()

// A part of the page that can't be fetched is most likely gone, as the game has been built anew since: the new one is loaded, where one goes on from the menu.
addEventListener('vite:preloadError', () => location.reload())
watchBuild()

createRoot(document.getElementById('root')!).render(<App />)
