import { hex, Pixels } from '../../art/pixels.ts'
import { hash2 } from '../../world/rng.ts'

// What is wrong with the picture of a card that isn't what it says it is. The server sends the flaw as "kind:craft", and nobody
// says a word of it: it is there to be seen, or not. With a craft of 0 one can't miss it, with 2 one has to know where to look.

export const FLAWS = ['mirror', 'hue', 'mustache', 'typo', 'font', 'tilt'] as const
export type FlawKind = typeof FLAWS[number]
export interface Flaw { kind: FlawKind; craft: 0 | 1 | 2 }

export function flawOf(said: string | null | undefined): Flaw | null {
  const [kind, craft] = (said ?? '').split(':'), n = Math.min(2, Math.max(0, Number(craft) || 0)) as Flaw['craft']
  return FLAWS.includes(kind as FlawKind) ? { kind: kind as FlawKind, craft: n } : null
}

const isLetter = (c: string | undefined) => !!c && /\p{L}/u.test(c), VOWELS = 'aeiou'
/** A name as somebody in a hurry would set it: the same mistake every time for the same copy, and always one. */
export function misspelled(name: string, seed: number, craft: Flaw['craft']): string {
  const at = [...name].map((_, i) => i).filter(i => isLetter(name[i]) && isLetter(name[i + 1]) && name[i].toLowerCase() !== name[i + 1].toLowerCase()), from = Math.floor(hash2(seed, 3) * at.length), one = (i: number, by: string, n = 1) => name.slice(0, i) + by + name.slice(i + n)
  // The best of them only have a vowel wrong; the others have two letters the wrong way round, in the middle of a word or, clumsily, at its head.
  if (craft === 2) for (let k = 0; k < name.length; k++) { const i = (from + k) % name.length, v = VOWELS.indexOf(name[i]); if (v >= 0 && i > 0 && isLetter(name[i + 1])) return one(i, VOWELS[(v + 1 + Math.floor(hash2(seed, 4) * 3)) % 5]) }
  const heads = at.filter(i => !isLetter(name[i - 1])), tails = at.filter(i => isLetter(name[i - 1])), those = craft === 0 && heads.length ? heads : tails.length ? tails : at
  if (!those.length) return `${name}s`
  const i = those[from % those.length], [a, b] = [name[i], name[i + 1]], capital = a !== a.toLowerCase()
  return one(i, capital ? b.toUpperCase() + a.toLowerCase() : b + a, 2)
}

let drawn: Pixels | null = null
/** One mustache does for everybody. */
export function mustache(): Pixels {
  if (drawn) return drawn
  const p = new Pixels(44, 16), ink = hex('#1a1014')
  for (let x = 0; x < 22; x++) {
    const t = x / 21, y = 6 + Math.sin(t * 3.6 - 0.2) * 4.2 - t * t * 5, fat = 4.4 * Math.sin((1 - t * 0.93) * 1.6) * (t < 0.08 ? 0.75 : 1)
    for (let k = -fat; k <= fat; k += 0.5) for (const X of [21 - x, 22 + x]) p.set(X, y + k, k < -fat * 0.45 && x % 4 !== 0 ? hex('#4a3038') : ink)
  }
  // The ends curl.
  for (const s of [1, -1]) for (let a = 0; a < 5.2; a += 0.12) { const r = 3.1 - a * 0.42, X = 21.5 + s * (19 - Math.sin(a) * r), Y = 4 - Math.cos(a) * r; p.set(X, Y, ink); p.set(X, Y + 0.7, ink) }
  return (drawn = p)
}
