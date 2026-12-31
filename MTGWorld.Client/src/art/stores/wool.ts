import { rng } from '../../world/rng.ts'
import { Model } from '../models.ts'
import type { PieceArt } from '../pieces/index.ts'
import { hex, lit, mix, type RGB } from '../pixels.ts'
import type { Manner } from './house.ts'
import { boards, card, CREAM, disc, FRAMES, game, GOLD, INK, IRON, row, sides, sign, some, tiles, type V3 } from './kit.ts'

// The store of the heath: a round-shouldered stone house where it is always just about to storm, full of wool. Everything in it has been knitted a cover, the cards among them.

const WOOD = hex('#8a6448'), DARK = hex('#4a3640'), STONE = hex('#a79ca8'), STRAW = hex('#c9a765'), FLEECE = hex('#f7f0e4'), FACE = hex('#6a5560')
/** The two wools a house has most of. */
const WOOLS: [RGB, RGB][] = [['#b0609c', '#f0c070'], ['#4f8f9c', '#f0e0c0'], ['#c8563f', '#f3d9c0'], ['#6f8a4a', '#e8c0d8'], ['#6a5aa8', '#a8d8c8']].map(([a, b]) => [hex(a), hex(b)])
export const wools = (seed: number) => WOOLS[seed % WOOLS.length]

/** A ball of it, with the thread wound every way, about the origin. */
export function yarn(m: Model, x: number, y: number, z: number, k: number, c: RGB, turns = 9) {
  const small = k < 0.5
  m.soft(x, y, z, k * 0.96, k * 0.96, k * 0.96, lit(c, 0.86), () => 0.5, 0, undefined, 14, small ? 1 : 2)
  const r = rng(Math.round(k * 100) + turns)
  for (let j = 0; j < turns; j++) {
    const a = r() * 3.14, b = r() * 3.14, u: V3 = [Math.cos(a), Math.sin(a) * Math.cos(b), Math.sin(a) * Math.sin(b)], w: V3 = [-Math.sin(a), Math.cos(a) * Math.cos(b), Math.cos(a) * Math.sin(b)], n = small ? 9 : 16, at = (i: number): V3 => { const t = (i / n) * 6.283, c = Math.cos(t) * k, s = Math.sin(t) * k; return [x + u[0] * c + w[0] * s, y + u[1] * c + w[1] * s, z + u[2] * c + w[2] * s] }
    for (let i = 0; i < n; i++) m.tube(at(i), at(i + 1), k * 0.075, k * 0.075, 4, lit(c, 0.98 + (j % 3) * 0.09))
  }
}

/** What is knitted into the band along the top of a wall, a stitch to a letter: # in the one wool and o in the other. */
const KNITTED = {
  sheep: ['.#####....', '#######oo.', '#######ooo', '#######o..', '.#####....', '.o...o....', '.o...o....'],
  card: ['#####', '#ooo#', '#ooo#', '#####', '#...#', '#...#', '#####'],
  heart: ['.##.##.', '#######', '#######', '.#####.', '..###..', '...#...', '.......'],
  pine: ['...#...', '..###..', '.#####.', '..###..', '.#####.', '#######', '...o...'],
  bolt: ['..###', '.###.', '.##..', '#####', '..##.', '.##..', '.#...'],
}
type Knit = keyof typeof KNITTED
/** One of them on a wall that faces south, by its lower left corner. */
function stitched(m: Model, of: Knit, x: number, y: number, z: number, k: number, a: RGB, b: RGB) {
  const rows = KNITTED[of]
  rows.forEach((row, j) => { for (let i = 0; i < row.length; i++) if (row[i] !== '.') { let n = 1; while (row[i + n] === row[i]) n++; const Y = y + (rows.length - 1 - j) * k; m.quad([x + i * k, Y, z], [x + (i + n) * k, Y, z], [x + (i + n) * k, Y + k, z], [x + i * k, Y + k, z], row[i] === '#' ? a : b); i += n - 1 } })
}

/** How a room is done up: its floor and its wall, what is knitted into its band, its rug, and where in the wall behind its windows are. */
interface Look { floor: 'stone' | 'wood' | 'check' | 'straw'; wall: 'brick' | 'paper' | 'planks' | 'white'; band: Knit[]; rug?: ['rounds' | 'card' | 'stripes' | 'patches', number, number, number, number]; panes: number[]; tint?: RGB }
const LOOKS: Record<string, Look> = {
  fold: { floor: 'stone', wall: 'brick', band: ['sheep', 'heart'], rug: ['rounds', 6.4, 6.8, 4.5, 2.7], panes: [11.5] },
  winders: { floor: 'wood', wall: 'brick', band: ['card', 'pine'], rug: ['card', 6.95, 7.3, 2.6, 3.7], panes: [4.85, 12.4] },
  hearth: { floor: 'wood', wall: 'paper', band: ['heart', 'card'], rug: ['patches', 4, 7.6, 5.6, 3.8], panes: [] },
  drying: { floor: 'stone', wall: 'planks', band: ['pine', 'sheep'], rug: ['stripes', 4, 7.6, 5.6, 3.6], panes: [] },
  tearoom: { floor: 'check', wall: 'paper', band: ['heart', 'sheep'], panes: [2.1], tint: hex('#cfe0d0') },
  fort: { floor: 'wood', wall: 'paper', band: ['bolt', 'sheep'], rug: ['rounds', 4, 5.2, 2.7, 1.5], panes: [2.6, 6.2], tint: hex('#d8cce8') },
  barn: { floor: 'straw', wall: 'planks', band: ['sheep'], panes: [2.4, 6.1] },
  dyeworks: { floor: 'stone', wall: 'white', band: ['card'], panes: [6.6] },
  spinnery: { floor: 'wood', wall: 'white', band: ['pine', 'heart'], rug: ['stripes', 4, 5.3, 5.2, 1.7], panes: [2.4] },
  quilts: { floor: 'wood', wall: 'paper', band: ['card', 'heart'], rug: ['rounds', 7.2, 4.6, 3.9, 1.9], panes: [], tint: hex('#ecd8c8') },
  bedroom: { floor: 'wood', wall: 'paper', band: ['sheep'], rug: ['patches', 8.2, 4.4, 4.4, 2.6], panes: [], tint: hex('#c8d0e8') },
  mill: { floor: 'wood', wall: 'white', band: ['bolt', 'card'], rug: ['rounds', 7, 4.9, 3.2, 1.75], panes: [] },
  kites: { floor: 'wood', wall: 'white', band: ['bolt', 'pine'], rug: ['rounds', 7.4, 4.5, 2.9, 1.7], panes: [9.2] },
}
const lookOf = (name: string): Look => LOOKS[name] ?? LOOKS.fold
/** Where the round windows of a room are, in tiles of its own: with nothing over it there is one more beside the tournament's sign; and in a long one at its far end. */
export const panes = (name: string, w: number, open: boolean): number[] => [...lookOf(name).panes, ...(open && (name === 'hearth' || name === 'drying') ? [3.75] : []), ...(w === 23 ? [18.5] : [])]
export const PANE = 1.6

function rug(m: Model, [kind, x, z, w, d]: NonNullable<Look['rug']>, a: RGB, b: RGB, seed: number) {
  const r = rng(seed + 77), quad = (x0: number, z0: number, x1: number, z1: number, y: number, c: RGB) => m.quad([x0, y, z1], [x1, y, z1], [x1, y, z0], [x0, y, z0], c)
  const fringe = () => { for (let i = 0; i <= w * 6; i++) for (const s of [-1, 1]) m.box(x - w / 2 + i / 6 - 0.02, 0, s > 0 ? z + d / 2 : z - d / 2 - 0.12, 0.035, 0.014, 0.12, CREAM) }
  if (kind === 'rounds') { // Made by somebody who didn’t know when to stop.
    for (let i = 0; i < 7; i++) disc(m, x, 0.006 + i * 0.004, z, w * (1 - i * 0.137), [a, b, lit(a, 0.8), CREAM, a, b, lit(a, 0.8)][i], undefined, 40, d * (1 - i * 0.137))
    for (let i = 0; i < 44; i++) { const t = (i / 44) * 6.283; m.box(x + Math.cos(t) * w * 1.012 - 0.025, 0, z + Math.sin(t) * d * 1.012 - 0.025, 0.05, 0.02, 0.05, b) }
  } else if (kind === 'card') { // A card, as large as a bed, face up.
    const X = x - w / 2, Z = z - d / 2, part = (u0: number, v0: number, u1: number, v1: number, y: number, c: RGB) => quad(X + u0 * w, Z + v0 * d, X + u1 * w, Z + v1 * d, y, c)
    part(0, 0, 1, 1, 0.008, INK); part(0.05, 0.035, 0.95, 0.965, 0.012, a); part(0.1, 0.06, 0.9, 0.13, 0.016, CREAM); part(0.1, 0.15, 0.9, 0.55, 0.016, hex('#8fb8d8')); part(0.1, 0.42, 0.9, 0.55, 0.02, hex('#7d9a58')); part(0.1, 0.57, 0.9, 0.63, 0.016, CREAM); part(0.1, 0.65, 0.9, 0.92, 0.016, mix(CREAM, b, 0.25))
    disc(m, x + w * 0.24, 0.022, Z + d * 0.23, w * 0.075, GOLD, undefined, 14, w * 0.075); for (const [u, v, k] of [[0, 0.38, 0.13], [-0.09, 0.4, 0.1], [0.09, 0.4, 0.1], [0.02, 0.34, 0.09]]) disc(m, x + u * w, 0.026 + k * 0.01, Z + v * d, k * w, FLEECE, undefined, 14, k * w * 0.8); disc(m, x + 0.17 * w, 0.03, Z + 0.36 * d, 0.06 * w, FACE, undefined, 11, 0.06 * w)
    for (let i = 0; i < 3; i++) part(0.15, 0.69 + i * 0.07, 0.8 - i * 0.16, 0.715 + i * 0.07, 0.022, lit(INK, 1.6)); for (let i = 0; i < 3; i++) disc(m, x + w * (0.34 - i * 0.075), 0.022, Z + d * 0.095, w * 0.032, FRAMES[[4, 1, 3][i]], undefined, 9, w * 0.032); fringe()
  } else if (kind === 'stripes') { const n = Math.round(w / 0.28); for (let i = 0; i < n; i++) quad(x - w / 2 + (i * w) / n, z - d / 2, x - w / 2 + ((i + 1) * w) / n, z + d / 2, 0.01, [a, b, a, CREAM, lit(a, 0.8), CREAM][i % 6]); fringe() }
  else { const nx = Math.round(w / 0.7), nz = Math.round(d / 0.7), all = WOOLS.flat(); quad(x - w / 2 - 0.08, z - d / 2 - 0.08, x + w / 2 + 0.08, z + d / 2 + 0.08, 0.006, a); for (let j = 0; j < nz; j++) for (let i = 0; i < nx; i++) { const u = x - w / 2 + (i * w) / nx, v = z - d / 2 + (j * d) / nz, c = mix(some(r, all), CREAM, 0.2); quad(u, v, u + w / nx - 0.03, v + d / nz - 0.03, 0.012, c); quad(u + 0.17, v + 0.17, u + w / nx - 0.2, v + d / nz - 0.2, 0.016, lit(some(r, all), 1.05)) } }
}

export const woolManner = (seed: number): Manner => {
  const [a, b] = wools(seed)
  return {
    wall: mix(STONE, CREAM, 0.22), cap: DARK, stone: STONE, lamp: hex('#ffd9a0'), mat: [a, b], step: lit(DARK, 1.5), runner: a, skin: 'brick', top: 2.6, low: 0.5, ground: { seed: 5, skin: 'brick' },
    floor(m, { w, h, name, door = 11 }) {
      const { floor, rug: lies } = lookOf(name), r = rng(seed + w * 3 + h)
      if (floor === 'wood') boards(m, w, h, hex('#9a7258'), seed + h)
      else if (floor === 'check') tiles(m, w, h, 0.62, (i, j, r) => lit((i + j) % 2 ? mix(b, CREAM, 0.72) : mix(a, hex('#8a7a80'), 0.25), 0.92 + r() * 0.1))
      else tiles(m, w, h, 0.9, (_, __, r) => lit(mix(STONE, hex(floor === 'straw' ? '#a08a68' : '#8a7a80'), r() * 0.6 + (floor === 'straw' ? 0.35 : 0)), 0.82 + r() * 0.16), 0.035)
      if (floor === 'straw') for (let i = 0; i < w * h * 1.6; i++) { const x = 1.1 + r() * (w - 2.4), z = 1.2 + r() * (h - 2.3), t = r() * 6.28; m.tri([x, 0.006, z], [x + Math.cos(t) * 0.26, 0.012, z + Math.sin(t) * 0.26], [x + Math.cos(t + 0.25) * 0.2, 0.012, z + Math.sin(t + 0.25) * 0.2], lit(STRAW, 0.85 + r() * 0.4)); m.tri([x + Math.cos(t) * 0.26, 0.012, z + Math.sin(t) * 0.26], [x, 0.006, z], [x + Math.cos(t + 0.25) * 0.2, 0.012, z + Math.sin(t + 0.25) * 0.2], lit(STRAW, 0.85 + r() * 0.4)) }
      if (lies) rug(m, lies, a, b, seed)
      if (name === 'dyeworks') for (let i = 0; i < 34; i++) { const x = 1.4 + r() * (w - 2.8), z = 2.6 + r() * (h - 4), k = 0.05 + r() * r() * 0.3, c = [CREAM, ...FRAMES.slice(1, 5)][i % 5]; disc(m, x, 0.004 + i * 0.0004, z, k, c, undefined, 10, k * (0.7 + r() * 0.3)); for (let j = 0; j < 2; j++) disc(m, x + (r() - 0.5) * k * 4, 0.004 + i * 0.0004, z + (r() - 0.5) * k * 4, k * 0.22, c, undefined, 6, k * 0.2) }
      // Where the thread has got to, from the ball to the door and out of it.
      if (name === 'winders') { let p: V3 = [3.7, 0.03, 3.6]; for (let i = 1; i <= 46; i++) { const u = i / 46, t = u * 20, q: V3 = [3.7 + u * (door - 3.2) + Math.sin(t) * 0.42 * (1 - u * u), 0.03, 3.6 + (1 - Math.cos(u * 1.57)) * 1.4 + u * 4.9 + Math.cos(t) * 0.36]; m.tube(p, q, 0.035, 0.035, 4, lit(a, 1.12)); p = q } }
      if (w === 23) rug(m, ['patches', 18.5, 4.6, 4.9, 2.8], a, b, seed + 1)
    },
    sides(m, w, h, top) {
      sides(m, w, h, top, mix(STONE, CREAM, 0.22), DARK, { skin: 'brick', low: 0.5 })
      // Quilts on the walls to either side, against the draft: each of so many squares, with its loops over a rod.
      const r = rng(seed + 5 + w), all = WOOLS.flat()
      for (const s of [-1, 1]) for (const z0 of h > 10 ? [1.7, 4.1] : [1.9]) {
        const x = s < 0 ? 1 : w - 1, o = -s, n = 6, k = 0.27, face = (za: number, zb: number, ya: number, yb: number, off: number, c: RGB) => { const X = x + o * off; if (s < 0) m.quad([X, ya, zb], [X, ya, za], [X, yb, za], [X, yb, zb], c); else m.quad([X, ya, za], [X, ya, zb], [X, yb, zb], [X, yb, za], c) }
        const high = top - 0.42; m.tube([x + o * 0.06, high + 0.06, z0 - 0.1], [x + o * 0.06, high + 0.06, z0 + n * k + 0.1], 0.03, 0.03, 6, WOOD); face(z0 - 0.05, z0 + n * k + 0.05, high - 5 * k - 0.05, high + 0.02, 0.02, a)
        for (let j = 0; j < 5; j++) for (let i = 0; i < n; i++) { const z = z0 + i * k, y = high - (j + 1) * k, c = (i + j) % 2 ? mix(b, CREAM, 0.3) : some(r, all); face(z, z + k - 0.02, y, y + k - 0.02, 0.026, c); face(z + 0.08, z + k - 0.1, y + 0.08, y + k - 0.1, 0.03, lit((i + j) % 2 ? some(r, all) : CREAM, 1)) }
      }
    },
    back(m, { w, top, name, open }) {
      const r = rng(seed + 31 + w), { wall, band, tint = mix(b, CREAM, 0.6) } = lookOf(name)
      m.box(0, 0, 0.66, w, top, 0.33, mix(STONE, CREAM, 0.3), 'brick'); m.quad([0, 0, 1], [w, 0, 1], [w, top, 1], [0, top, 1], wall === 'white' ? hex('#e4dce0') : mix(STONE, CREAM, 0.3), 'brick')
      if (wall === 'paper') {
        // Boards below, and over them paper with one small thing on it again and again.
        for (let x = 1; x < w - 1.01; x += 0.25) m.box(x, 0, 1, 0.24, 0.86, 0.025, lit(WOOD, 0.9 + r() * 0.2)); m.box(1, 0.86, 1, w - 2, 0.06, 0.06, DARK); m.quad([1, 0.92, 1.004], [w - 1, 0.92, 1.004], [w - 1, top, 1.004], [1, top, 1.004], tint)
        for (let j = 0; j < 3; j++) for (let x = 1.2 + (j % 2) * 0.3; x < w - 1.3; x += 0.6) stitched(m, band[band.length - 1], x, 1.05 + j * 0.36, 1.007, 0.02, lit(tint, 0.86), lit(tint, 0.78))
      } else if (wall === 'planks') for (let x = 1; x < w - 1.01; x += 0.33) m.box(x, 0, 1, 0.315, top, 0.02, lit(WOOD, 0.78 + r() * 0.3))
      else if (name === 'dyeworks') for (let i = 0; i < 26; i++) { const x = 1.2 + r() * (w - 3), y = 0.3 + r() * 1.7, c = FRAMES[1 + (i % 4)], k = 0.03 + r() * 0.08; disc(m, x, y, 1.004 + i * 0.0002, k, c, undefined, 8); if (i % 3 === 0) m.quad([x - 0.012, y - 0.15 - r() * 0.3, 1.0045], [x + 0.012, y - 0.15, 1.0045], [x + 0.012, y, 1.0045], [x - 0.012, y, 1.0045], c) }
      if (wall !== 'paper') m.box(1, 0, 1, w - 2, 0.3, 0.045, DARK)
      // Round windows, and what the weather is doing in them.
      for (const x of panes(name, w, open)) { disc(m, x, PANE, 1.022, 0.56, DARK, undefined, 20); disc(m, x, PANE, 1.03, 0.47, hex('#8a78b8'), 'glow', 20); for (let j = 0; j < 3; j++) m.box(x - 0.36 + j * 0.2, PANE + 0.1 + (j % 2) * 0.1, 1.034, 0.36, 0.1, 0.005, hex('#5f5488')); m.quad([x - 0.4, PANE - 0.26, 1.042], [x + 0.4, PANE - 0.26, 1.042], [x + 0.3, PANE - 0.12, 1.042], [x - 0.3, PANE - 0.16, 1.042], hex('#b0609c')); m.box(x - 0.02, PANE - 0.47, 1.045, 0.04, 0.94, 0.02, DARK); m.box(x - 0.47, PANE - 0.02, 1.045, 0.94, 0.04, 0.02, DARK) }
      // The band, that somebody has knitted right round the house: the same two or three things, in the two wools that there was most of.
      const k = 0.042, y = top - 0.49, z = wall === 'planks' ? 1.024 : 1.008; m.quad([1, y, z], [w - 1, y, z], [w - 1, y + k * 11, z], [1, y + k * 11, z], lit(a, 0.86)); for (const v of [0, 10]) for (let x = 1; x < w - 1.02; x += k * 2) m.quad([x, y + v * k, z + 0.002], [x + k, y + v * k, z + 0.002], [x + k, y + v * k + k, z + 0.002], [x, y + v * k + k, z + 0.002], b)
      for (let x = 1.12, n = 0; ; n++) { const one = band[n % band.length], wide = KNITTED[one][0].length * k; if (x + wide > w - 1.05) break; stitched(m, one, x, y + k * 2, z + 0.0025, k, one === 'sheep' || one === 'card' ? FLEECE : b, one === 'card' ? WOOLS[(seed + n) % WOOLS.length][0] : one === 'sheep' ? INK : WOOD); x += wide + 0.13 }
      // Beams, and straw that comes in under them.
      m.box(0.7, top, 0.6, w - 1.4, 0.16, 0.5, DARK); for (let x = 0.8; x < w - 0.8; x += 0.16) { const l = 0.06 + r() * 0.1; m.tri([x, top + 0.02, 1.12], [x + 0.17, top + 0.02, 1.12], [x + 0.08, top - l, 1.1], lit(STRAW, 0.8 + r() * 0.35)) }
    },
  }
}

/** What hangs on the wind under the roof: a kite, by its middle, with a tail. */
export function kiteModel(i: number, seed: number): Model {
  const m = new Model(), c = [FRAMES[3], FRAMES[1], FRAMES[4], wools(seed)[0]][i % 4], b = [CREAM, GOLD][i % 2], k = 0.42, p: V3[] = [[0, k, 0], [k * 0.8, 0, 0], [0, -k * 1.2, 0], [-k * 0.8, 0, 0]]
  for (let j = 0; j < 4; j++) { m.tri([0, 0, 0.06], p[(j + 1) % 4], p[j], j % 2 ? c : b); m.tri(p[j], p[(j + 1) % 4], [0, 0, 0.06], lit(j % 2 ? c : b, 0.8)) }
  for (let j = 0; j < 5; j++) { const y = -k * 1.2 - 0.05 - j * 0.13, x = Math.sin(j * 1.1) * 0.05; m.tri([x - 0.06, y, 0], [x + 0.06, y - 0.06, 0], [x + 0.06, y + 0.03, 0], j % 2 ? c : b); m.tri([x + 0.06, y - 0.06, 0], [x - 0.06, y, 0], [x + 0.06, y + 0.03, 0], j % 2 ? c : b) }
  return m
}
/** The sheep's middle, which goes up and down; her head keeps still, but for an ear. */
export function fleeceModel(): Model {
  const m = new Model(), r = rng(8); for (let i = 0; i < 40; i++) { const a = r() * 6.283, up = r(), q = Math.sqrt(1 - up * up * 0.75); m.soft(Math.cos(a) * 1.22 * q, 0.42 + up * 0.62, Math.sin(a) * 0.68 * q, 0.36, 0.3, 0.32, lit(FLEECE, 0.93 + r() * 0.09), r) } m.soft(0, 0.6, 0, 1.25, 0.66, 0.72, FLEECE, r)
  return m
}
const gameTable = (seed: number): Model => {
  const m = new Model(), r = rng(seed + 3), [a, b] = wools(seed)
  for (const x of [-0.66, 0.66]) m.box(x - 0.08, 0, -0.36, 0.16, 0.6, 0.72, lit(WOOD, 0.8)); m.box(-0.88, 0.6, -0.56, 1.76, 0.08, 1.12, WOOD)
  // A cloth that somebody knitted to size, once it had been the wrong size twice.
  for (let i = 0; i < 8; i++) m.box(-0.8 + i * 0.2, 0.68, -0.54, 0.2, 0.012, 1.08, i % 2 ? a : b); for (let i = 0; i < 8; i++) for (const s of [-1, 1]) m.box(-0.72 + i * 0.2, 0.52, s * 0.57 - 0.01, 0.05, 0.16, 0.02, i % 2 ? b : a)
  game(m, 0, 0.694, 0, r, true); for (const s of [-1, 1]) { m.tube([s * 1.45, 0, 0], [s * 1.45, 0.3, 0], 0.17, 0.2, 9, lit(WOOD, 0.85)); m.soft(s * 1.45, 0.34, 0, 0.27, 0.11, 0.25, s < 0 ? a : b, r) }
  return m
}

export const WOOL: PieceArt[] = [
  { piece: 'wool counter', model: (_, seed) => {
    const m = new Model(), r = rng(seed + 5), [a, b] = wools(seed), k = 2.3
    m.box(-k, 0, -0.4, k * 2, 0.72, 0.8, STONE, 'brick'); m.box(-k - 0.08, 0.72, -0.48, k * 2 + 0.16, 0.09, 0.96, WOOD)
    // The runner over its edge, a scale with wool in one pan and cards in the other, and sleeves in stripes.
    m.box(-0.8, 0.81, -0.46, 1.6, 0.012, 0.94, a); for (let i = 0; i < 8; i++) { m.box(-0.8 + i * 0.2, 0.42 - (i % 2) * 0.07, 0.49, 0.2, 0.4 + (i % 2) * 0.07, 0.012, i % 2 ? a : b) } for (let i = 0; i < 4; i++) card(m, -0.5 + i * 0.32, 0.825, 0.2 - (i % 2) * 0.12, FRAMES[(i + seed) % 5], i === 2)
    m.tube([1.5, 0.81, 0], [1.5, 1.5, 0], 0.04, 0.03, 7, GOLD); m.tube([1.0, 1.52, 0], [2.0, 1.4, 0], 0.02, 0.02, 5, GOLD); for (const [x, y] of [[1.0, 1.05], [2.0, 0.93]]) { for (const s of [-1, 1]) m.tube([x + s * 0.17, y, 0], [x, y + 0.47, 0], 0.008, 0.008, 3, GOLD); m.tube([x, y - 0.03, 0], [x, y, 0], 0.12, 0.2, 10, GOLD) } yarn(m, 1.0, 1.17, 0, 0.14, b, 5); for (let i = 0; i < 4; i++) card(m, 2.0, 0.94 + i * 0.02, 0, FRAMES[i], i % 2 === 1)
    for (let i = 0; i < 6; i++) { const x = -2.1 + i * 0.19; m.box(x, 0.81, -0.2 + (i % 2) * 0.05, 0.15, 0.24, 0.1, i % 2 ? a : b); for (let j = 0; j < 3; j++) m.box(x, 0.85 + j * 0.07, -0.095 + (i % 2) * 0.05, 0.15, 0.025, 0.006, i % 2 ? b : a) } void r
    return m } },
  { piece: 'wool shelf', model: (_, seed) => {
    // Pigeonholes: one of wool, one of cards, turn about.
    const m = new Model(), r = rng(seed + 15), k = 2.4; m.box(-k, 0.55, -0.2, k * 2, 1.7, 0.08, DARK); for (let i = 0; i <= 8; i++) m.box(-k + (i * (k * 2 - 0.07)) / 8, 0.55, -0.14, 0.07, 1.7, 0.36, WOOD); for (let j = 0; j <= 3; j++) m.box(-k, 0.55 + j * 0.55, -0.14, k * 2, 0.06, 0.38, WOOD)
    for (let j = 0; j < 3; j++) for (let i = 0; i < 8; i++) { const x = -k + 0.09 + i * 0.592, y = 0.61 + j * 0.55; if ((i + j) % 2) row(m, x + 0.02, y, -0.12, 0.48, r, undefined, 0.24, 0.34); else { const c = some(r, WOOLS.flat()); yarn(m, x + 0.15, y + 0.15, 0.04, 0.145, c, 4); yarn(m, x + 0.39, y + 0.13, 0.05, 0.125, some(r, WOOLS.flat()), 4); yarn(m, x + 0.27, y + 0.34, 0.02, 0.12, lit(c, 1.1), 4) } }
    return m } },
  { piece: 'wool sheep', model: () => {
    const m = new Model(), r = () => 0.5; for (const [x, z] of [[0.8, 0.62], [-0.6, 0.66]]) { m.soft(x, 0.1, z, 0.3, 0.1, 0.13, FACE, r) }
    // Her head lies on her knees, where one can see it.
    const X = 0.95, Z = 0.72; m.soft(X, 0.42, Z, 0.42, 0.36, 0.3, FACE, r); m.soft(X, 0.3, Z + 0.2, 0.29, 0.2, 0.2, lit(FACE, 1.3), r); m.soft(X, 0.74, Z - 0.06, 0.38, 0.2, 0.28, FLEECE, r); for (const s of [-1, 1]) { m.box(X + s * 0.19 - 0.09, 0.46, Z + 0.28, 0.18, 0.04, 0.03, CREAM); m.box(X + s * 0.09 - 0.02, 0.33, Z + 0.39, 0.045, 0.045, 0.01, INK); m.tube([X + s * 0.34, 0.6, Z], [X + s * 0.66, 0.46, Z + 0.06], 0.1, 0.06, 6, FACE) }
    // A bobble hat, to match the rug; and somebody has put a deck on her for safety.
    m.tube([X, 0.86, Z - 0.08], [X + 0.1, 1.22, Z - 0.14], 0.28, 0.1, 10, FRAMES[3]); m.tube([X, 0.8, Z - 0.07], [X, 0.9, Z - 0.09], 0.32, 0.31, 10, CREAM); m.soft(X + 0.12, 1.28, Z - 0.15, 0.1, 0.1, 0.1, CREAM, r)
    return m } },
  { piece: 'wool ball', model: (_, seed) => {
    // As it is wound up nobody can say how large it is within; there is a stair to it, and a pair of needles that took two to push in.
    const m = new Model(), [b] = wools(seed), r = rng(6); m.tube([-1.3, 1.95, 0.5], [0.6, 0.75, -0.3], 0.05, 0.05, 7, WOOD); m.soft(-1.34, 1.98, 0.52, 0.11, 0.11, 0.11, GOLD, () => 0.5); m.tube([1.05, 2.15, 0.45], [-0.5, 0.75, -0.2], 0.05, 0.05, 7, WOOD); m.soft(1.09, 2.19, 0.47, 0.11, 0.11, 0.11, GOLD, () => 0.5)
    let p: V3 = [0.7, 0.04, 0.75]; for (let i = 0; i < 16; i++) { const q: V3 = [Math.min(1.5, Math.max(-1.4, p[0] + (r() - 0.5) * 0.9)), 0.04, 0.72 + r() * 0.35]; m.tube(p, q, 0.045, 0.045, 5, b); p = q }
    for (let i = 0; i < 3; i++) m.box(1.02 + i * 0.16, 0, -0.35, 0.16, 0.62 - i * 0.2, 0.6, WOOD)
    return m } },
  { piece: 'wool loom', model: (_, seed) => {
    const m = new Model(), [a, b] = wools(seed); for (const s of [-1, 1]) { m.box(s * 0.92 - 0.07, 0, -0.35, 0.14, 2.25, 0.14, WOOD); m.box(s * 0.92 - 0.07, 0, 0.3, 0.14, 1.0, 0.14, WOOD); m.box(s * 0.92 - 0.07, 0.86, -0.3, 0.14, 0.12, 0.7, WOOD) } m.tube([-1.05, 2.18, -0.28], [1.05, 2.18, -0.28], 0.09, 0.09, 8, lit(WOOD, 1.15)); m.tube([-1.05, 0.9, 0.36], [1.05, 0.9, 0.36], 0.09, 0.09, 8, lit(WOOD, 1.15))
    // What is on it is a card, larger than life, about two thirds done.
    const at = (u: number, v: number, o = 0): V3 => [u, 0.95 + v * 1.2, 0.36 - v * 0.62 + o]; const q = (u0: number, v0: number, u1: number, v1: number, c: RGB, o: number) => m.quad(at(u0, v0, o), at(u1, v0, o), at(u1, v1, o), at(u0, v1, o), c)
    for (let i = 0; i < 26; i++) { const u = -0.76 + i * 0.061; m.tube(at(u, 0), at(u, 1), 0.008, 0.008, 3, CREAM) } q(-0.76, 0, 0.78, 0.62, INK, 0.012); q(-0.68, 0.04, 0.7, 0.62, a, 0.018); q(-0.54, 0.08, 0.56, 0.27, CREAM, 0.024); q(-0.54, 0.33, 0.56, 0.62, hex('#8fb8d8'), 0.024); q(-0.54, 0.33, 0.56, 0.42, hex('#7d9a58'), 0.03); m.tri(at(-0.2, 0.42, 0.034), at(0.45, 0.42, 0.034), at(0.1, 0.62, 0.034), b)
    for (let i = 0; i < 3; i++) yarn(m, -0.55 + i * 0.5, 0.17, 0.32, 0.17, [a, b, CREAM][i], 5)
    return m } },
  { piece: 'wool basket', model: (_, seed) => {
    const m = new Model(), r = rng(seed + 7), all = WOOLS.flat(); m.tube([0, 0, 0], [0, 0.5, 0], 0.5, 0.64, 12, STRAW); for (let i = 0; i < 4; i++) m.tube([0, 0.05 + i * 0.13, 0], [0, 0.09 + i * 0.13, 0], 0.53 + i * 0.035, 0.54 + i * 0.035, 12, lit(STRAW, 0.8)); for (let i = 0; i < 9; i++) { const t = i * 2.4, k = i ? 0.36 : 0; yarn(m, Math.cos(t) * k, 0.55 + (i % 3) * 0.06 + (i ? 0 : 0.16), Math.sin(t) * k, 0.2, some(r, all), 5) }
    return m } },
  { piece: 'wool table', model: (_, seed) => gameTable(seed) },
  { piece: 'wool sign', model: (_, seed) => { const m = new Model(), [a, b] = wools(seed); sign(m, 'KNIT ONE DRAW TWO', 0, 0, 0, 0.032, a, DARK, b); for (const s of [-0.9, 0.9]) m.tube([s, 0.33, 0.02], [s * 0.9, 0.62, 0], 0.012, 0.012, 4, IRON); return m } },
]
