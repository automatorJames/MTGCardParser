import { createRoot } from 'react-dom/client'
import './index.css'
import { App } from './ui/App.tsx'

// A part of the page that can't be fetched is most likely gone, as the game has been built anew since: the new one is loaded, where one goes on from the menu.
addEventListener('vite:preloadError', () => location.reload())

createRoot(document.getElementById('root')!).render(<App />)
