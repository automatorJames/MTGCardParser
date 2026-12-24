import { hash2 } from '../world/rng.ts'
import { type Area, Black, Colorless, Ground, inside, Red } from '../world/area.ts'
import { hex, lit, mix, type RGB } from './pixels.ts'
import { MOODS, SAND } from './palette.ts'

// The colour of the ground at a point within a tile.

export interface Tile {
  region: number
  /** A Ground value, or 9 for water. */
  kind: number
  /** Which neighbours match, for joining roads and foaming shores: 1 east, 2 south, 4 west, 8 north. */
  mask: number
  variant: number
}
export const WATER = 9

export const GROUND_VARIANTS = 12

export function tileOf(a: Area, i: number, j: number): Tile {
  const k = j * a.w + i, g = a.ground[k]
  const water = a.level[k] === 0 && g !== Ground.Bridge
  const like = (x: number, y: number): boolean => {
    if (!inside(a, x, y)) return false
    const n = y * a.w + x
    if (water) return a.level[n] > 0
    return a.ground[n] === Ground.Road || a.ground[n] === Ground.Bridge
  }
  const joined = water || g === Ground.Road || g === Ground.Bridge
  const mask = joined ? (like(i + 1, j) ? 1 : 0) | (like(i, j + 1) ? 2 : 0) | (like(i - 1, j) ? 4 : 0) | (like(i, j - 1) ? 8 : 0) : 0
  return { region: a.region[k], kind: water ? WATER : g, mask, variant: Math.floor(hash2(i, j, 5) * GROUND_VARIANTS) }
}

/** Whether a point of a road tile is on the road, which reaches out only to the neighbours it joins. */
export function onRoad(t: Tile, u: number, v: number, half: number): boolean {
  const du = Math.abs(u - 0.5), dv = Math.abs(v - 0.5)
  return t.mask === 15 || Math.hypot(du, dv) < half + 0.05
    || (dv < half && ((u >= 0.5 && (t.mask & 1) > 0) || (u <= 0.5 && (t.mask & 4) > 0)))
    || (du < half && ((v >= 0.5 && (t.mask & 2) > 0) || (v <= 0.5 && (t.mask & 8) > 0)))
}

/** The colour at (u, v) in the tile, each 0..1; `px, py` are whole pixel numbers, which the speckle hangs on. */
export function groundColor(t: Tile, u: number, v: number, px: number, py: number, frame = 0): RGB {
  const mood = MOODS[t.region], seed = t.variant * 31 + t.region * 7
  const n = hash2(px, py, seed)
  if (t.kind === WATER) return water(t, u, v, px, py, frame)

  const shades = t.kind === Ground.Sand ? SAND : mood.ground
  let c = n < 0.1 ? shades[0] : n > 0.93 ? shades[2] : mix(shades[1], shades[0], 0.12 * (t.variant % 3))
  // Each land has a grain of its own.
  if (t.kind === Ground.Natural || t.kind === Ground.Road) {
    if (t.region === Colorless) c = plating(t, u, v, px, py, n)
    else if (t.region === Red && hash2(px >> 2, py >> 1, seed) > 0.82) c = lit(shades[0], 0.86)
    else if (t.region === Black && hash2(px >> 2, py >> 1, seed) > 0.86) c = lit(shades[0], 0.8)
    else if (hash2(px >> 1, py, seed + 3) > 0.94) c = lit(shades[1], 1.12)
  }
  if (t.kind === Ground.Bridge) {
    const alongX = (t.mask & 5) !== 0 && (t.mask & 10) === 0
    const s = alongX ? u : v, across = alongX ? v : u
    const wood = hex('#a87f50')
    if (across < 0.1 || across > 0.9) return lit(wood, 0.62)
    return Math.floor(s * 16) % 4 === 0 ? lit(wood, 0.6) : lit(wood, 0.92 + n * 0.2)
  }
  if (t.kind === Ground.Road) {
    const ragged = (hash2(px >> 1, py >> 1, seed + 1) - 0.5) * 0.14
    const on = onRoad(t, u, v, 0.36 + ragged)
    if (on) return n < 0.12 ? lit(mood.road, 0.82) : n > 0.9 ? lit(mood.road, 1.12) : mood.road
  }
  return c
}

/** Ground that was laid and not grown: silver plates, riveted, inlaid or split, and in places worn through to whatever is under them. */
function plating(t: Tile, u: number, v: number, px: number, py: number, n: number): RGB {
  const [dark, plain, pale] = MOODS[t.region].ground, x = Math.floor(u * 16), y = Math.floor(v * 16), seed = t.variant * 31 + 9
  const worn = hash2(px >> 1, py >> 1, seed)
  let c = n > 0.985 ? pale : n < 0.02 ? dark : mix(plain, dark, 0.1 * (t.variant % 3))
  // Seams, dusted over here and there, with the light along their far side.
  const split = (t.variant === 1 && x === 8) || (t.variant === 7 && y === 8), seam = x === 0 || y === 0 || split
  if (seam) return worn > 0.14 ? lit(dark, 0.8) : c
  if (x === 1 || y === 1 || (t.variant === 1 && x === 9) || (t.variant === 7 && y === 9)) c = mix(c, pale, 0.45)
  const corner = (x === 3 || x === 13) && (y === 3 || y === 13)
  if ((t.variant === 2 || t.variant === 8) && corner) return lit(dark, 0.72)
  // A line of brass that goes somewhere and turns.
  if (t.variant === 9 && y === 8) return lit(MOODS[t.region].road, 0.9 + n * 0.25)
  if (t.variant === 3 && ((y === 5 && x > 1 && x < 11) || (x === 10 && y >= 5 && y < 13) || (x >= 9 && x <= 11 && y >= 12 && y <= 14))) return lit(MOODS[t.region].road, 0.9 + n * 0.25)
  if (t.variant === 5 && Math.hypot(u - 0.52, v - 0.55) < 0.2 + worn * 0.16) return n > 0.8 ? lit(MOODS[t.region].leaf, 0.85) : lit(MOODS[t.region].earth, 0.95 + n * 0.25)
  return c
}

function water(t: Tile, u: number, v: number, px: number, py: number, frame: number): RGB {
  const base = MOODS[t.region].water
  const shore = Math.min(t.mask & 1 ? 1 - u : 1, t.mask & 2 ? 1 - v : 1, t.mask & 4 ? u : 1, t.mask & 8 ? v : 1)
  const lap = 0.1 + 0.05 * Math.sin((frame / 4) * Math.PI * 2 + (u + v) * 6)
  if (shore < lap) return t.region === Black ? lit(base, 1.25) : hex('#eafaff')
  if (shore < lap + 0.16) return lit(base, 1.22)
  const wave = hash2((px + frame * 2) >> 2, py, 7 + t.variant)
  return wave > 0.93 ? lit(base, 1.3) : wave < 0.1 ? lit(base, 0.9) : base
}
