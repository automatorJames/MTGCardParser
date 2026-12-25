import type { Den } from './dungeon.ts'
import type { Sim } from './sim.ts'

// The data every renderer draws: an overworld or a town is the same kind of Area, a grid of tiles with things on it.
// x runs east and y runs south, one unit to a tile; tile (i, j) covers i..i+1, j..j+1.

export const White = 0, Blue = 1, Black = 2, Red = 3, Green = 4
/** No-man's land, which lies between the colors wherever two of them would meet: a moor, salt flats, and what is left of some great machine. */
export const Heath = 5, Flats = 6, Works = 7
/** The land in the middle of the map, which has no color. It is a home region like those that do, but no one starts there. */
export const Colorless = 8
export const COLORS = 5
export const REGIONS = ['White lands', 'Blue lands', 'Black lands', 'Red lands', 'Green lands', 'The Long Heath', 'The Pale Flats', 'The Old Works', 'Colorless lands'] as const
export const isNeutral = (region: number): boolean => region >= Heath && region <= Works

export const Ground = { Natural: 0, Road: 1, Bridge: 2, Sand: 3 } as const

/**
 * What has to be jumped: a log, wall or fence lying east to west or north to south, low enough to stand on, or a hole in
 * the ground or a bridge, which can only be cleared. Low is a stone, a stump, a bush or a grave, standing alone, which is
 * knee-high: one goes round it, or hops over it.
 */
export const Hurdle = { None: 0, AlongX: 1, AlongY: 2, Pit: 3, Low: 4 } as const

export const SOLID = 1, WATER = 2, GROWTH = 3

export type PropType =
  | 'oak' | 'pine' | 'dead' | 'palm' | 'rock' | 'peak' | 'bush'
  | 'wheat' | 'flowers' | 'reeds' | 'mushroom' | 'grave' | 'tuft'
  | 'heather' | 'birch' | 'bones' | 'cog' | 'pillar' | 'stone' | 'stump'
  | 'mast' | 'crystal' | 'husk' | 'nut' | 'wires'
  | 'well' | 'stall' | 'lamp' | 'board'
  /** Any other, which is seen to in art/props. */
  | (string & {})

export interface Prop {
  type: PropType
  x: number
  y: number
  /** 0..1, for picking among variants. */
  v: number
  region: number
}

/** A building standing in a town: its footprint in tiles, with the door in the middle of its south side. */
export interface House {
  x: number
  y: number
  w: number
  d: number
  v: number
  region: number
  floors: number
}

/** What each is to the player is in places/. Others may be added there without being named here. */
export type SiteKind = 'town' | 'keep' | 'dungeon' | 'shrine' | 'door' | 'exit' | 'thing' | (string & {})

export interface Site {
  id: number
  kind: SiteKind
  name: string
  region: number
  /** Where it stands. */
  x: number
  y: number
  /** Where one walks to in order to enter it. */
  ex: number
  ey: number
  v: number
  /** What there is to read or see at a thing one can look at. */
  lines?: readonly string[]
  /** For a piece of furniture: which it is, how near its middle one must be, how high its name hangs, and what one does to it if not just look. */
  piece?: string
  reach?: number
  tall?: number
  verb?: string
  /** What one does with a thing, if not read the next of its lines, and what that is called: see lookAt and openChest in sim/places.ts. */
  act?: (sim: Sim, site: Site) => void
  prompt?: string | ((sim: Sim, site: Site) => string | undefined)
}

export interface Area {
  /** The overworld, a town, the inside of a house in one, or a dungeon. */
  kind: 'world' | 'town' | 'room' | 'dungeon'
  name: string
  seed: number
  w: number
  h: number
  region: Uint8Array
  /** 0 is water, 1 is low land, and up from there. Neighbouring land differs by at most one. */
  level: Uint8Array
  ground: Uint8Array
  /** What can't be walked onto: 0 is open, SOLID stops everyone, WATER everyone but the player, and GROWTH, which is trees and rocks, everyone but a cornered courier. */
  blocked: Uint8Array
  /** A Hurdle value for each tile. */
  hurdle: Uint8Array
  props: Prop[]
  houses: House[]
  sites: Site[]
  start: { x: number; y: number }
  /** How rare a card there is in the chest here, from 0 to 3, if there is one. */
  prize?: number
  /** What that chest is called to the game's server, which gives each only once. */
  prizeId?: string
  /** For the inside of something, the name of its plan (rooms/), by which it is drawn (render/insides). One without a plan is drawn as open land. */
  plan?: string
  /** What there is in a dungeon, and how things stand there. */
  den?: Den
}

export const tileAt = (a: Area, x: number, y: number): number => {
  const i = Math.max(0, Math.min(a.w - 1, Math.floor(x)))
  const j = Math.max(0, Math.min(a.h - 1, Math.floor(y)))
  return j * a.w + i
}

export const inside = (a: Area, i: number, j: number): boolean => i >= 0 && j >= 0 && i < a.w && j < a.h

/** How much of the ground about a point belongs to each land, as shares of one. */
export function landsAround(a: Area, x: number, y: number, reach = 6): number[] {
  const shares: number[] = new Array(REGIONS.length).fill(0)
  let n = 0
  for (let v = -reach; v <= reach; v += 2)
    for (let u = -reach; u <= reach; u += 2) {
      const i = Math.floor(x + u), j = Math.floor(y + v)
      if (!inside(a, i, j)) continue
      shares[a.region[j * a.w + i]]++
      n++
    }
  return shares.map(s => s / Math.max(1, n))
}

export const levelAt = (a: Area, i: number, j: number): number => (inside(a, i, j) ? a.level[j * a.w + i] : 0)

/** What a walker stands on: a bridge is as high as low land though water runs under it. */
export const floorAt = (a: Area, i: number, j: number): number => {
  if (!inside(a, i, j)) return 0
  const k = j * a.w + i
  return a.ground[k] === Ground.Bridge ? 1 : a.level[k]
}

/** How high the ground is at a point, in levels. Between tiles it goes up and down by whole blocks: a rise has to be jumped. */
export const groundAt = (a: Area, x: number, y: number): number => (gapAt(a, x, y) ? 0 : floorAt(a, Math.floor(x), Math.floor(y)))

/** Whether planks are missing from a bridge here, so that there is only the water under it. */
export const gapAt = (a: Area, x: number, y: number): boolean => { const k = tileAt(a, x, y); return a.hurdle[k] === Hurdle.Pit && a.ground[k] === Ground.Bridge }

/** Whether a point is over open water. */
export const wetAt = (a: Area, x: number, y: number): boolean => { const k = tileAt(a, x, y); return (a.level[k] === 0 && a.ground[k] !== Ground.Bridge) || gapAt(a, x, y) }
