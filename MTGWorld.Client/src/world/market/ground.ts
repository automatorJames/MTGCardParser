import { type Area, Ground, Hurdle, type Site, tileAt } from '../area.ts'
import { hash2 } from '../rng.ts'
import type { StallKey } from './cast.ts'

// Where a night market stands, and what stands where in it.

/** From the middle: the counter of each stall, which is two tiles and a bit wide, with whoever keeps it behind it, to the north. */
export const STALLS: readonly { key: StallKey; x: number; y: number }[] = [{ key: 'pawn', x: -3.4, y: -1.5 }, { key: 'odd', x: 0, y: -2 }, { key: 'doubt', x: 3.4, y: -1.5 }, { key: 'fence', x: -4.1, y: 1.5 }, { key: 'soup', x: 4.1, y: 1.5 }]
/** Where those stand who are only looking, and which way they face. */
export const STANDS: readonly { x: number; y: number; facing: number }[] = [{ x: -1.75, y: -0.2, facing: -1.9 }, { x: 2.1, y: 2.5, facing: -0.5 }, { x: -2, y: 2.7, facing: -2.6 }, { x: 1.7, y: -0.5, facing: -1.2 }]
/** The pole in the middle, from which the lamps hang, and how far their light keeps robbers off. */
export const POLE = { x: 0, y: 0.9 }, LIGHT = 9
/** How far it reaches from its middle, to either side, to the north and to the south. */
const WIDE = 5, NORTH = 3, SOUTH = 3

/** How far off a town it is, at the least and at the most. */
export const NEAR = 13, FAR = 27

const UNDERFOOT = new Set<string>(['flowers', 'tuft', 'heather', 'mushroom', 'wheat', 'reeds'])

/** Whether there is room for it round a tile: open ground, all of it at one height, a good way from anything there is. */
export function fits(a: Area, reached: Uint8Array, x: number, y: number): boolean {
  if (x < WIDE + 3 || y < NORTH + 3 || x > a.w - WIDE - 4 || y > a.h - SOUTH - 4) return false
  const level = a.level[y * a.w + x]
  if (!level) return false
  for (let v = -NORTH; v <= SOUTH; v++) for (let u = -WIDE; u <= WIDE; u++) {
    // The corners may be anything.
    if (Math.abs(u) === WIDE && (v === -NORTH || v === SOUTH)) continue
    const k = (y + v) * a.w + x + u
    if (a.blocked[k] || a.hurdle[k] !== Hurdle.None || a.level[k] !== level || a.ground[k] !== Ground.Natural || !reached[k]) return false
  }
  return !a.sites.some(s => Math.hypot(s.x - x, s.y - y) < (s.kind === 'town' ? NEAR : 8))
}

/** A place for it not far from a town, or null: which of those there are goes by the night. */
export function glade(a: Area, reached: Uint8Array, town: Site, night: number, most = FAR): { x: number; y: number } | null {
  let best: { x: number; y: number } | null = null, luck = -1
  // Flowers are trodden on, but nobody puts up a stall round a gravestone if there is a better place.
  const about = a.props.filter(p => !UNDERFOOT.has(p.type) && Math.hypot(p.x - town.x, p.y - town.y) < most + 8), bare = (x: number, y: number) => !about.some(p => Math.abs(p.x - x - 0.5) < WIDE && Math.abs(p.y - y - 0.5) < SOUTH + 0.5)
  for (let y = Math.floor(town.y - most); y <= town.y + most; y++) for (let x = Math.floor(town.x - most); x <= town.x + most; x++) {
    const far = Math.hypot(x - town.x, y - town.y), chance = hash2(x, y, night + 400)
    if (chance + 1 < luck || far < NEAR || far > most || !fits(a, reached, x, y)) continue
    const l = chance + (bare(x, y) ? 1 : 0)
    if (l < luck) continue
    best = { x: x + 0.5, y: y + 0.5 }
    luck = l
  }
  return best
}

/** The tiles that are stood on, once it stands: under the counters, whoever is behind them, and the pole. */
export const footing = (a: Area, at: { x: number; y: number }): number[] => [...new Set([
  ...STALLS.flatMap(s => [-0.9, 0, 0.9].flatMap(u => [tileAt(a, at.x + s.x + u, at.y + s.y), tileAt(a, at.x + s.x + u, at.y + s.y - 0.8)])),
  tileAt(a, at.x + POLE.x, at.y + POLE.y),
])]

const WINDS = ['east', 'southeast', 'south', 'southwest', 'west', 'northwest', 'north', 'northeast']
export const windOf = (from: { x: number; y: number }, to: { x: number; y: number }): string => WINDS[(Math.round(Math.atan2(to.y - from.y, to.x - from.x) / (Math.PI / 4)) + 8) % 8]
