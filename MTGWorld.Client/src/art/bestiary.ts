import { ALPHA } from './beasts/alpha.ts'
import { ANTIQUITIES } from './beasts/antiquities.ts'
import { ARABIAN } from './beasts/arabian.ts'
import { DARK } from './beasts/dark.ts'
import { FALLEN } from './beasts/fallen.ts'
import { ICE_AGE } from './beasts/iceage.ts'
import { LEGENDS } from './beasts/legends.ts'
import type { Beast, BeastView } from './beasts/tools.ts'
import { Pixels } from './pixels.ts'

// The mobs that are cards: each drawn after its painting in the set it first came in, from the front, the side (facing
// right) and the back, in the four steps of a walk. They come in all shapes, so each has a canvas of its own. There is a
// file for each set in beasts/, and beasts/tools.ts has what they share.

export type { Beast, BeastView }
/** How many pixels tall a person's picture is (characters.ts). */
const PERSON = 27

export const BEASTS = { ...ALPHA, ...ARABIAN, ...ANTIQUITIES, ...LEGENDS, ...DARK, ...FALLEN, ...ICE_AGE } satisfies Record<string, Beast>

export type BeastLook = keyof typeof BEASTS
/** The size of a mob's picture, and how much of the world one of its pixels takes up, for one of size 1: a person's is 1. */
export const frameOf = (look: string): { w: number; h: number; k: number } => { const b = beastOf(look); return b ? { w: b.w, h: b.h, k: PERSON / b.body } : { w: 20, h: PERSON, k: 1 } }
/** How high over its feet the top of its picture comes, for one of size 1. */
export const heightOf = (look: string): number => { const f = frameOf(look); return (f.h / 16) * 1.15 * f.k }
export const beastOf = (look: string): Beast | null => (BEASTS as Record<string, Beast>)[look] ?? null

/** One picture of one of them, with its outline. */
export function paintBeast(look: BeastLook, view: BeastView, step: number): Pixels {
  const b: Beast = BEASTS[look], p = new Pixels(b.w, b.h)
  b.paint(p, view, step)
  p.outline()
  b.spark?.(p, view, step)
  return p
}
