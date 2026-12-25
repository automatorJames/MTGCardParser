import type { Pulse } from './feet.ts'

// The music's time for whatever moves on a screen: a figure in a dialog shifts its weight with the tune that is playing, as
// those in the world do.

/** Half beats a second when nothing plays: a hundred beats a minute. */
const ALONE = 100 / 30
let source: (() => Pulse | null) | null = null

/** Says where the music has got to; the sound of the game does, for as long as it is there. */
export function keepTime(from: () => Pulse | null) { source = from; return () => { if (source === from) source = null } }

/** How many half beats have gone by, evenly swung: a whole number falls on a beat or on the "and" of it. */
export const halvesNow = (): number => source?.()?.at ?? (performance.now() / 1000) * ALONE

/**
 * Calls draw as each half beat falls (or every second one, for `every` 2), with how many there have been, and once at the start.
 * Gives back what stops it. Whoever wants less motion sees the first picture only.
 */
export function onBeat(draw: (n: number) => void, every = 1): () => void {
  const at = () => Math.floor(halvesNow() / every)
  let last = at(), frame = 0
  draw(last)
  if (matchMedia('(prefers-reduced-motion: reduce)').matches) return () => {}
  const look = () => { const n = at(); if (n !== last) { last = n; draw(n) } frame = requestAnimationFrame(look) }
  frame = requestAnimationFrame(look)
  return () => cancelAnimationFrame(frame)
}
