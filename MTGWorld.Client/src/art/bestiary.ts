import { ALLIANCES } from './beasts/alliances.ts'
import { ALPHA } from './beasts/alpha.ts'
import { ANTIQUITIES } from './beasts/antiquities.ts'
import { APOCALYPSE } from './beasts/apocalypse.ts'
import { ARABIAN } from './beasts/arabian.ts'
import { DARK } from './beasts/dark.ts'
import { DESTINY } from './beasts/destiny.ts'
import { EXODUS } from './beasts/exodus.ts'
import { FALLEN } from './beasts/fallen.ts'
import { HOMELANDS } from './beasts/homelands.ts'
import { ICE_AGE } from './beasts/iceage.ts'
import { INVASION } from './beasts/invasion.ts'
import { JUDGMENT } from './beasts/judgment.ts'
import { LEGACY } from './beasts/legacy.ts'
import { LEGENDS } from './beasts/legends.ts'
import { LEGIONS } from './beasts/legions.ts'
import { MASQUES } from './beasts/masques.ts'
import { MIRAGE } from './beasts/mirage.ts'
import { NEMESIS } from './beasts/nemesis.ts'
import { ODYSSEY } from './beasts/odyssey.ts'
import { ONSLAUGHT } from './beasts/onslaught.ts'
import { PLANESHIFT } from './beasts/planeshift.ts'
import { PROPHECY } from './beasts/prophecy.ts'
import { SAGA } from './beasts/saga.ts'
import { SCOURGE } from './beasts/scourge.ts'
import { STRONGHOLD } from './beasts/stronghold.ts'
import { TEMPEST } from './beasts/tempest.ts'
import { TORMENT } from './beasts/torment.ts'
import { VISIONS } from './beasts/visions.ts'
import { WEATHERLIGHT } from './beasts/weatherlight.ts'
import type { Beast, BeastView } from './beasts/tools.ts'
import { lookArt } from './looks/index.ts'
import { Pixels } from './pixels.ts'

// The mobs that are cards: each drawn after its painting in the set it first came in, from the front, the side (facing
// right) and the back, in the four steps of a walk. They come in all shapes, so each has a canvas of its own. There is a
// file for each set in beasts/, and beasts/tools.ts has what they share.

export type { Beast, BeastView }
/** How many pixels tall a person's picture is (characters.ts). */
const PERSON = 27

export const BEASTS = {
  ...ALPHA, ...ARABIAN, ...ANTIQUITIES, ...LEGENDS, ...DARK, ...FALLEN, ...ICE_AGE, ...HOMELANDS,
  ...ALLIANCES, ...MIRAGE, ...VISIONS, ...WEATHERLIGHT, ...TEMPEST, ...STRONGHOLD, ...EXODUS, ...SAGA,
  ...LEGACY, ...DESTINY, ...MASQUES, ...NEMESIS, ...PROPHECY, ...INVASION, ...PLANESHIFT, ...APOCALYPSE,
  ...ODYSSEY, ...TORMENT, ...JUDGMENT, ...ONSLAUGHT, ...LEGIONS, ...SCOURGE,
} satisfies Record<string, Beast>

export type BeastLook = keyof typeof BEASTS
/** The size of a mob's picture, and how much of the world one of its pixels takes up, for one of size 1: a person's is 1. */
export const frameOf = (look: string): { w: number; h: number; k: number } => { const b = beastOf(look); return b ? { w: b.w, h: b.h, k: PERSON / b.body } : { w: 20, h: PERSON, k: 1 } }
/** How high over its feet the top of its picture comes, for one of size 1. */
export const heightOf = (look: string): number => { const f = frameOf(look); return (f.h / 16) * 1.15 * f.k }
export const beastOf = (look: string): Beast | null => (BEASTS as Record<string, Beast>)[look] ?? lookArt(look)?.beast ?? null

/** One picture of one of them, with its outline. */
export function paintBeast(look: string, view: BeastView, step: number): Pixels {
  const b = beastOf(look)!, p = new Pixels(b.w, b.h)
  b.paint(p, view, step)
  p.outline()
  b.spark?.(p, view, step)
  return p
}
