import { useEffect, useRef } from 'react'

/** Whichever card is under the pointer, by a key of its own; and where the pointer is. */
export type Under<T> = { key: string; card: T } | null

/**
 * MTGO's left+right click: holding both buttons on a card shows it large where it is; letting go does nothing else (no
 * cast, no selection). Still holding them, moving off the card hides it, and onto another card shows that one instead
 * (beside the pointer where it entered, then still).
 */
export function useBothButtons<T>(cardAt: (target: Element | null) => Under<T>, show: (at: { card: T; x: number; y: number } | null) => void) {
  const now = useRef({ cardAt, show })
  useEffect(() => { now.current = { cardAt, show } })
  useEffect(() => {
    // Mouse events, not pointer events: a pointer event fires "down" only for the first button of a chord (the second
    // press is a pointermove), while mousedown and mouseup fire for each button. Left and right held together, pressed in
    // either order, show the card large; it stays until both are released, in either order. Nothing that follows (the
    // click of the left button, the context menu of the right) reaches the card.
    let showing = false
    let swallow = false
    let ended = -Infinity
    // The card shown while both buttons are held (none, between cards).
    let shownKey: string | null = null
    const under = (e: MouseEvent) => now.current.cardAt(e.target instanceof Element ? e.target : null)
    const down = (e: MouseEvent) => {
      if ((e.buttons & 3) !== 3 || showing) return
      const at = under(e)
      if (!at) return
      showing = swallow = true
      shownKey = at.key
      e.preventDefault()
      now.current.show({ card: at.card, x: e.clientX, y: e.clientY })
    }
    const move = (e: MouseEvent) => {
      if (!showing || (e.buttons & 3) !== 3) return
      const at = under(e)
      if ((at?.key ?? null) === shownKey) return
      shownKey = at?.key ?? null
      now.current.show(at ? { card: at.card, x: e.clientX, y: e.clientY } : null)
    }
    const up = (e: MouseEvent) => {
      if (!swallow) return
      e.stopPropagation()
      if ((e.buttons & 3) !== 0) return
      if (showing) now.current.show(null)
      showing = false
      shownKey = null
      // The click (or context menu) that follows the last release isn't one on the card.
      window.setTimeout(() => { swallow = false }, 0)
      ended = e.timeStamp
    }
    const stop = (e: MouseEvent) => { e.stopPropagation(); e.preventDefault() }
    const eat = (e: MouseEvent) => { if (swallow) stop(e) }
    // Nor does it make a double click with the click after it, or with another look at the card.
    const twice = (e: MouseEvent) => { if (swallow || e.timeStamp - ended < 700) stop(e) }
    const all = { mousedown: down, mouseup: up, mousemove: move, click: eat, auxclick: eat, contextmenu: eat, dblclick: twice }
    for (const [name, f] of Object.entries(all)) window.addEventListener(name, f as EventListener, true)
    return () => { for (const [name, f] of Object.entries(all)) window.removeEventListener(name, f as EventListener, true) }
  }, [])
}

/** Where a card that large goes: beside the pointer, on whichever side has room, and within the window. */
export function beside(x: number, y: number, width: number, height: number): { left: number; top: number } {
  return { left: x + 20 + width < window.innerWidth ? x + 20 : Math.max(0, x - 20 - width), top: Math.max(0, Math.min(window.innerHeight - height, y - height / 2)) }
}
