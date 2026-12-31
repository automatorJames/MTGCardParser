import { rng } from '../../world/rng.ts'
import { Model, type Skin } from '../models.ts'
import { MOODS } from '../palette.ts'
import { hex, lit, mix, type RGB } from '../pixels.ts'
import { LETTERS } from '../swag/kit.ts'

// What the builders of rooms share: grounds, floors, walls that come down towards the viewer, small letters, and cards that lie or stand. x is east, z south, the floor at 0; walls stand on the tiles that enclose (world/rooms/plan.ts) shuts.

export type V3 = [number, number, number]
export const CREAM = hex('#f3e8cd'), GOLD = hex('#f0c040'), INK = hex('#2a2030'), BACK = hex('#5a3424'), FLAME = hex('#ffd060'), IRON = hex('#3b3640')
/** The five colors and the artifacts, as card frames have them. */
export const FRAMES = ['#efe6c8', '#3f86c8', '#3a3342', '#d0503a', '#4a9a52', '#a8aeb8'].map(hex)
/** Booster boxes and deck boxes. */
export const PACKS = ['#c0392b', '#2f73c0', '#e0a030', '#4a9a52', '#7a4fa0', '#d8743a', '#2f8f8a'].map(hex)
export const some = <T>(r: () => number, of: readonly T[]): T => of[Math.floor(r() * of.length)]

/** Puts one model into another, moved. */
export function join(m: Model, o: Model, x: number, y: number, z: number) {
  for (const [skin, p] of o.parts) {
    let q = m.parts.get(skin)
    if (!q) m.parts.set(skin, (q = { pos: [], nor: [], col: [], uv: [] }))
    for (let i = 0; i < p.pos.length; i += 3) q.pos.push(p.pos[i] + x, p.pos[i + 1] + y, p.pos[i + 2] + z)
    for (const k of ['nor', 'col', 'uv'] as const) for (const v of p[k]) q[k].push(v)
  }
}

/** A card lying flat: its frame and its picture, or its back. */
export function card(m: Model, x: number, y: number, z: number, c: RGB | null, across = false, k = 1) {
  const w = (across ? 0.19 : 0.135) * k, d = (across ? 0.135 : 0.19) * k
  m.box(x - w / 2, y, z - d / 2, w, 0.006, d, c ?? BACK)
  m.box(x - w * 0.36, y + 0.006, z - d * (c ? 0.36 : 0.3), w * 0.72, 0.003, d * (c ? 0.4 : 0.6), c ? mix(c, CREAM, 0.55) : hex('#b8803f'))
}
/** A card standing up and facing south, leaning back a little. */
export function upright(m: Model, x: number, y: number, z: number, c: RGB, k = 1, glow = false) {
  const w = 0.2 * k, h = 0.28 * k, lean = h * 0.18, at = (u: number, v: number, o: number): V3 => [x + u * w, y + v * h, z - v * lean + o]
  const face = (u0: number, v0: number, u1: number, v1: number, o: number, c: RGB, skin?: Skin) => m.quad(at(u0, v0, o), at(u1, v0, o), at(u1, v1, o), at(u0, v1, o), c, skin)
  face(-0.5, 0, 0.5, 1, 0, INK); face(-0.44, 0.04, 0.44, 0.96, 0.004, c, glow ? 'glow' : undefined); face(-0.34, 0.46, 0.34, 0.86, 0.008, mix(c, hex('#ffffff'), 0.5), glow ? 'glow' : undefined); face(-0.34, 0.1, 0.34, 0.38, 0.008, CREAM)
}

/** Small letters on a wall that faces south, from their left end and their foot; k is one of their pixels. */
export function letters(m: Model, text: string, x: number, y: number, z: number, k: number, c: RGB, skin?: Skin) {
  for (const l of text) {
    const rows = LETTERS[l].split('/')
    rows.forEach((row, j) => { for (let i = 0; i < row.length; i++) if (row[i] === '#') { let n = 1; while (row[i + n] === '#') n++; const Y = y + (rows.length - 1 - j) * k; m.quad([x + i * k, Y, z], [x + (i + n) * k, Y, z], [x + (i + n) * k, Y + k, z], [x + i * k, Y + k, z], c, skin); i += n } })
    x += (rows[0].length + 1) * k
  }
}
export const long = (text: string, k: number) => [...text].reduce((n, l) => n + (LETTERS[l].indexOf('/') + 1) * k, -k)
/** A board with words on it, by its middle. */
export function sign(m: Model, text: string, x: number, y: number, z: number, k: number, board: RGB, rim: RGB, ink: RGB, skin?: Skin) {
  const w = long(text, k) + k * 4, h = k * 9
  m.box(x - w / 2 - k, y - k, z, w + k * 2, h + k * 2, 0.05, rim); m.box(x - w / 2, y, z + 0.03, w, h, 0.04, board)
  letters(m, text, x - w / 2 + k * 2, y + k * 2, z + 0.076, k, ink, skin)
}

/** The ground a building stands on, with what grows there, its footing, and steps up to the door. */
export function plot(m: Model, region: number, w: number, h: number, stone: RGB, seed = 1, o: { skin?: Skin; plants?: boolean; mid?: number } = {}) {
  const { ground } = MOODS[region], r = rng(seed * 7 + w), { mid = Math.floor(w / 2) + 0.5 } = o
  m.box(-0.5, -0.75, 0, w + 1, 0.25, h + 1.2, lit(ground[1], 0.95))
  if (o.plants !== false) for (let i = 0; i < w * 4; i++) {
    const x = -0.4 + r() * (w + 0.8), z = r() < 0.6 ? h - 0.3 + r() * 1.3 : r() * h
    if ((x > 0.4 && x < w - 0.4 && z < h - 0.3) || Math.abs(x - mid) < 0.85) continue
    if (i % 3) m.box(x, -0.5, z, 0.05, 0.1 + r() * 0.12, 0.05, lit(ground[2], 0.85 + r() * 0.2))
    else m.box(x - 0.05, -0.5, z - 0.05, 0.13, 0.1 + r() * 0.1, 0.13, mix(ground[2], hex('#ffffff'), r() * 0.6))
  }
  for (let i = 0; i < 3; i++) m.box(mid - 0.48 + (i % 2) * 0.12, -0.5, h - 0.55 + i * 0.56, 0.86, 0.06, 0.44, lit(stone, 0.95 + i * 0.05))
  m.box(0.6, -0.55, 0.6, w - 1.2, 0.5, h - 1.25, stone, o.skin ?? 'brick'); m.box(mid - 0.65, -0.3, h - 0.7, 1.3, 0.3, 0.3, lit(stone, 1.1), o.skin ?? 'brick')
}

export function boards(m: Model, w: number, h: number, c: RGB, seed = 1, wide = 0.365) {
  const r = rng(seed * 11 + w)
  for (let z = 1, row = 0; z < h - 0.72; z += wide, row++) for (let x = 1 - (row % 3) * 0.8; x < w - 1;) {
    const run = 1.7 + r() * 1.1, a = Math.max(1, x), b = Math.min(w - 1, x + run)
    if (b > a) m.box(a, -0.05, z, b - a - 0.012, 0.05, Math.min(wide, h - 0.72 - z) - 0.012, lit(c, 0.86 + r() * 0.26))
    x += run
  }
}
/** A floor of tiles, each of a color of its own. */
export function tiles(m: Model, w: number, h: number, size: number, of: (i: number, j: number, r: () => number) => RGB, seam = 0.02) {
  const r = rng(w + h), nx = Math.round((w - 2) / size), nz = Math.round((h - 1.72) / size), a = (w - 2) / nx, b = (h - 1.72) / nz
  for (let j = 0; j < nz; j++) for (let i = 0; i < nx; i++) m.box(1 + i * a, -0.05, 1 + j * b, a - seam, 0.05, b - seam, of(i, j, r))
}

/** The walls to either side, which come down towards the front so as to hide nothing. low is how much is left of them there. */
export function sides(m: Model, w: number, h: number, top: number, wall: RGB, cap: RGB, o: { skin?: Skin; low?: number; thick?: number } = {}) {
  const { skin, low = 0.5, thick = 0.25 } = o, line: [number, number][] = [[0.75, top], [h * 0.52, top], [h * 0.68, low + (top - low) * 0.68], [h * 0.82, low + (top - low) * 0.26], [h - 0.75, low]]
  for (const s of [-1, 1]) {
    const inner = s < 0 ? 1 : w - 1, outer = inner + s * thick, lo = Math.min(inner, outer) - 0.03, hi = Math.max(inner, outer) + 0.03
    for (let i = 0; i < line.length - 1; i++) {
      const [za, ha] = line[i], [zb, hb] = line[i + 1]
      const face = (x: number, flip: boolean, c: RGB) => (flip ? m.quad([x, 0, za], [x, 0, zb], [x, hb, zb], [x, ha, za], c, skin) : m.quad([x, 0, zb], [x, 0, za], [x, ha, za], [x, hb, zb], c, skin))
      face(inner, s < 0, wall); face(outer, s > 0, lit(wall, 0.9))
      m.quad([lo, hb, zb], [hi, hb, zb], [hi, ha, za], [lo, ha, za], cap)
    }
    m.box(Math.min(inner, outer), 0, h - 0.76, thick, low, 0.02, cap)
  }
}
/** What is left of the front wall, with two lamps at the way out and a mat before it. */
export function front(m: Model, w: number, h: number, wall: RGB, cap: RGB, lamp: RGB, mat: [RGB, RGB], skin?: Skin, mid = Math.floor(w / 2) + 0.5) {
  for (const [x, wide] of [[1, mid - 1.65], [mid + 0.65, w - mid - 1.65]]) { m.box(x, 0, h - 0.98, wide, 0.26, 0.2, wall, skin); m.box(x, 0.26, h - 1, wide, 0.05, 0.25, cap) }
  for (const x of [mid - 0.72, mid + 0.58]) { m.box(x, 0, h - 1.02, 0.16, 0.62, 0.28, cap); m.box(x + 0.02, 0.62, h - 0.94, 0.12, 0.14, 0.12, lamp, 'glow') }
  m.box(mid - 0.48, 0, h - 1.58, 0.96, 0.025, 0.5, mat[0]); m.box(mid - 0.42, 0.02, h - 1.53, 0.84, 0.012, 0.4, mat[1])
}

/** An opening in a wall that faces south with a round head: a window, or a door. n is how finely the head is cut. */
export function arch(m: Model, x: number, y: number, z: number, w: number, h: number, c: RGB, skin?: Skin, n = 8) {
  const k = w / 2, s = h - k
  m.quad([x - k, y, z], [x + k, y, z], [x + k, y + s, z], [x - k, y + s, z], c, skin)
  for (let i = 0; i < n; i++) { const a = (i / n) * Math.PI, b = ((i + 1) / n) * Math.PI; m.tri([x, y + s, z], [x + Math.cos(a) * k, y + s + Math.sin(a) * k, z], [x + Math.cos(b) * k, y + s + Math.sin(b) * k, z], c, skin) }
}
/** A flat round on a wall that faces south, or on the floor. */
export function disc(m: Model, x: number, y: number, z: number, k: number, c: RGB, skin?: Skin, n = 18, kz = 0) {
  for (let i = 0; i < n; i++) {
    const a = (i / n) * Math.PI * 2, b = ((i + 1) / n) * Math.PI * 2
    if (kz) m.tri([x, y, z], [x + Math.cos(b) * k, y, z + Math.sin(b) * kz], [x + Math.cos(a) * k, y, z + Math.sin(a) * kz], c, skin)
    else m.tri([x, y, z], [x + Math.cos(a) * k, y + Math.sin(a) * k, z], [x + Math.cos(b) * k, y + Math.sin(b) * k, z], c, skin)
  }
}
export function candle(m: Model, x: number, y: number, z: number, tall = 0.16, wax: RGB = CREAM, fire: RGB = FLAME) { m.tube([x, y, z], [x, y + tall, z], 0.035, 0.03, 6, wax); m.box(x - 0.018, y + tall + 0.015, z - 0.018, 0.036, 0.075, 0.036, fire, 'glow') }
/** A lantern on a chain, by its middle. */
export function lantern(m: Model, x: number, y: number, z: number, up: number, metal: RGB, light: RGB) { m.tube([x, y + 0.2, z], [x, up, z], 0.012, 0.012, 4, metal); m.box(x - 0.1, y - 0.13, z - 0.1, 0.2, 0.04, 0.2, metal); m.box(x - 0.07, y - 0.09, z - 0.07, 0.14, 0.2, 0.14, light, 'glow'); m.spire(x - 0.1, y + 0.11, z - 0.1, 0.2, 0.2, 0.12, metal) }

/** Half a game of cards on a table top, from z on towards whoever sits at that side (s is 1 for south and -1 for north), or the same from west to east. */
export function game(m: Model, x: number, y: number, z: number, r: () => number, lengthwise = false) {
  for (const s of [-1, 1]) {
    const color = some(r, FRAMES.slice(0, 5)), at = (u: number, v: number, c: RGB | null, across = false) => (lengthwise ? card(m, x + s * u, y, z + v, c, across) : card(m, x + v, y, z + s * u, c, across))
    for (let i = 0; i < 4; i++) at(0.42, -0.26 + i * 0.16, mix(color, hex('#8a7a58'), 0.45), r() < 0.4)
    for (let i = 0; i < 2 + Math.floor(r() * 2); i++) at(0.17, -0.22 + i * 0.2, r() < 0.8 ? color : FRAMES[5], r() < 0.3)
    const [px, pz] = lengthwise ? [x + s * 0.42, z + 0.44] : [x + 0.44, z + s * 0.42]
    m.box(px - 0.07, y, pz - 0.09, 0.135, 0.07, 0.19, BACK); m.box(px - 0.02 + (lengthwise ? s * 0.12 : 0), y, pz - 0.24, 0.045, 0.045, 0.045, r() < 0.5 ? CREAM : hex('#d8443a'))
  }
}
/** Boxes of packs or cards standing side by side on a shelf, until it is full. */
export function row(m: Model, x: number, y: number, z: number, w: number, r: () => number, of: RGB[] = PACKS, deep = 0.28, tall = 0.3) {
  for (let u = x; u < x + w - 0.16;) { const wide = Math.min(0.17 + r() * 0.13, x + w - u), h = tall * (0.62 + r() * 0.38), c = some(r, of); m.box(u, y, z, wide - 0.015, h, deep, lit(c, 0.85 + r() * 0.25)); m.box(u + wide * 0.2, y + h * 0.3, z + deep + 0.001, wide * 0.58, h * 0.36, 0.006, mix(c, CREAM, 0.7)); u += wide + (r() < 0.12 ? 0.1 : 0.01) }
}
