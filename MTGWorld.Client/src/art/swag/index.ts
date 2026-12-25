import { Pixels } from '../pixels.ts'
import { BACKS } from './backs.ts'
import { BOXES } from './boxes.ts'
import { DICE } from './dice.ts'
import { type Swag, SIZES, type SwagKind } from './kit.ts'
import { MATS_LANDS } from './mats-lands.ts'
import { MATS_WORLD } from './mats-world.ts'
import { SLEEVES } from './sleeves.ts'

// Swag: what one plays on, behind, in, out of and with. Only the art and what is said of it; who sells it and where it shows is told elsewhere.

export type { From, Swag, SwagKind } from './kit.ts'
export { SIZES } from './kit.ts'
export { openSleeve } from './sleeves.ts'

export const SWAG: Record<SwagKind, Swag[]> = { mats: [...MATS_LANDS, ...MATS_WORLD], backs: BACKS, sleeves: SLEEVES, boxes: BOXES, dice: DICE }

const painted = new Map<string, Pixels>()
/** A piece's picture, painted the first time that it's asked for and kept. A mat may take a few tenths of a second. */
export function paintSwag(kind: SwagKind, key: string): Pixels | null {
  const had = painted.get(key), s = had ? null : SWAG[kind].find(x => x.key === key)
  if (had || !s) return had ?? null
  const p = new Pixels(SIZES[kind][0], SIZES[kind][1])
  s.paint(p); painted.set(key, p)
  return p
}
