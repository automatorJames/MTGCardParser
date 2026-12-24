// The data every renderer draws: an overworld or a town is the same kind of Area, a grid of tiles with things on it.
// x runs east and y runs south, one unit to a tile; tile (i, j) covers i..i+1, j..j+1.

export const REGIONS = ['white', 'blue', 'black', 'red', 'green'] as const
export type RegionName = (typeof REGIONS)[number]
export const White = 0, Blue = 1, Black = 2, Red = 3, Green = 4

export const Ground = { Natural: 0, Road: 1, Bridge: 2, Sand: 3 } as const

export type PropType =
  | 'oak' | 'pine' | 'dead' | 'palm' | 'rock' | 'peak' | 'bush'
  | 'wheat' | 'flowers' | 'reeds' | 'mushroom' | 'grave' | 'tuft'
  | 'well' | 'stall' | 'lamp'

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

export type SiteKind = 'town' | 'keep' | 'dungeon' | 'door' | 'exit'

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
}

export interface Area {
  kind: 'world' | 'town'
  name: string
  seed: number
  w: number
  h: number
  region: Uint8Array
  /** 0 is water, 1 is low land, and up from there. Neighbouring land differs by at most one. */
  level: Uint8Array
  ground: Uint8Array
  blocked: Uint8Array
  props: Prop[]
  houses: House[]
  sites: Site[]
  start: { x: number; y: number }
}

export const tileAt = (a: Area, x: number, y: number): number => {
  const i = Math.max(0, Math.min(a.w - 1, Math.floor(x)))
  const j = Math.max(0, Math.min(a.h - 1, Math.floor(y)))
  return j * a.w + i
}

export const inside = (a: Area, i: number, j: number): boolean => i >= 0 && j >= 0 && i < a.w && j < a.h

export const levelAt = (a: Area, i: number, j: number): number => (inside(a, i, j) ? a.level[j * a.w + i] : 0)

/** What a walker stands on: a bridge is as high as low land though water runs under it. */
export const floorAt = (a: Area, i: number, j: number): number => {
  if (!inside(a, i, j)) return 0
  const k = j * a.w + i
  return a.ground[k] === Ground.Bridge ? 1 : a.level[k]
}

const step = (t: number, lo: number, hi: number) => {
  const u = Math.max(0, Math.min(1, (t - lo) / (hi - lo)))
  return u * u * (3 - 2 * u)
}

/** Height underfoot on blocky terrain, in levels: flat on each tile, with a short climb where two meet. */
export function blockHeight(a: Area, x: number, y: number): number {
  const fx = x - 0.5, fy = y - 0.5
  const i = Math.floor(fx), j = Math.floor(fy)
  const u = step(fx - i, 0.35, 0.65), v = step(fy - j, 0.35, 0.65)
  const p = floorAt(a, i, j), q = floorAt(a, i + 1, j), r = floorAt(a, i, j + 1), s = floorAt(a, i + 1, j + 1)
  return p + (q - p) * u + (r - p) * v + (p - q - r + s) * u * v
}

/** The height of the corner where four tiles meet, for sloped terrain. */
export const cornerHeight = (a: Area, i: number, j: number): number =>
  (levelAt(a, i - 1, j - 1) + levelAt(a, i, j - 1) + levelAt(a, i - 1, j) + levelAt(a, i, j)) / 4

/** Height underfoot on sloped terrain, in levels. */
export function slopeHeight(a: Area, x: number, y: number): number {
  const i = Math.floor(x), j = Math.floor(y), u = x - i, v = y - j
  const p = cornerHeight(a, i, j), q = cornerHeight(a, i + 1, j)
  const r = cornerHeight(a, i, j + 1), s = cornerHeight(a, i + 1, j + 1)
  const h = p + (q - p) * u + (r - p) * v + (p - q - r + s) * u * v
  return inside(a, i, j) && a.ground[j * a.w + i] === Ground.Bridge ? Math.max(1, h) : h
}
