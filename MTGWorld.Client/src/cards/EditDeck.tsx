import { lazy, Suspense } from 'react'
import { createPortal } from 'react-dom'
import type { Player } from './world.ts'

const Decks = lazy(() => import('./Decks.tsx'))

/** The deck builder over whatever else is on the screen, at a duel. staked is the card that has to stay in the deck, and as what the player has, where the rest of the page is only to hear of it later. */
export function EditDeck(props: { back: string; staked?: string; as?: Player; onClose: () => void }) {
  const over = document.querySelector('.play')
  return over && createPortal(<Suspense fallback={<div className="sheet over-duel"><p className="trouble">Clearing the table…</p></div>}><Decks {...props} /></Suspense>, over)
}
