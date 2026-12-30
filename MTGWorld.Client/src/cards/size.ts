import { useState } from 'react'

// How large the cards at a shop's counter are: as many to a row as look right, until the player has said otherwise.

export const LEAST = 90, MOST = 400
const KEY = 'overworld.cards'

/** The width that was kept, or 0 if there is none one can use. */
export function kept(said: string | null): number { const n = Number(said); return n >= LEAST && n <= MOST ? Math.round(n) : 0 }
/** How wide to draw a card: as the player chose, if there is room for one so wide, or else the usual. */
export const widthOf = (chosen: number, usual: number, room: number): number => (chosen ? Math.max(LEAST, Math.min(chosen, room)) : usual)

/** What the player has chosen, the same at every counter and from one day to the next. */
export function useCardSize(): [number, (n: number) => void] {
  const [size, set] = useState(() => kept(localStorage.getItem(KEY)))
  return [size, n => { localStorage.setItem(KEY, String(n)); set(n) }]
}
