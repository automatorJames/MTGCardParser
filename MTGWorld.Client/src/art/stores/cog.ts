import { rng } from '../../world/rng.ts'
import { Model } from '../models.ts'
import type { PieceArt } from '../pieces/index.ts'
import { hex, lit, mix, type RGB } from '../pixels.ts'
import type { Manner } from './house.ts'
import { card, CREAM, disc, FRAMES, game, INK, PACKS, row, sign, some, tiles, type V3 } from './kit.ts'

// The store of the works: a sorting office, where a machine puts every card that comes in where it belongs, and a small train brings the packs and never stops.

const BRICK = hex('#a8694a'), BRASS = hex('#d8a34a'), COPPER = hex('#b8703a'), STEEL = hex('#9aa4a4'), OIL = hex('#3f3a34'), WOOD = hex('#7a5638')
const PAINTS: RGB[] = ['#4f7a6a', '#8a3f34', '#4a5f8a', '#a8803a'].map(hex)
const paintOf = (seed: number) => PAINTS[seed % PAINTS.length]
/** How high the train runs, how far from the back, and where the wheels on the wall are: x as a share of the room, y, how large, how many teeth. */
export const RAIL = { y: 2.16, z: 1.34 }
export const WHEELS: [number, number, number, number][] = [[0.3, 1.2, 0.62, 14], [0.44, 0.98, 0.36, 8], [0.7, 1.16, 0.62, 14], [0.56, 1.35, 0.36, 8]]

/** A wheel with teeth, that faces south, about the origin. */
export function cogModel(k: number, teeth: number, c: RGB): Model {
  const m = new Model(), n = teeth * 2, at = (i: number, q: number, z: number): V3 => { const a = (i / n) * 6.283; return [Math.cos(a) * q, Math.sin(a) * q, z] }
  for (let i = 0; i < n; i++) { const o = i % 2 ? k * 1.16 : k, hole = k * 0.62; m.quad(at(i, hole, 0.05), at(i, o, 0.05), at(i + 1, o, 0.05), at(i + 1, hole, 0.05), lit(c, i % 2 ? 1.06 : 1)); m.quad(at(i, o, -0.05), at(i + 1, o, -0.05), at(i + 1, o, 0.05), at(i, o, 0.05), lit(c, 0.85)); m.quad(at(i + 1, hole, -0.05), at(i, hole, -0.05), at(i, hole, 0.05), at(i + 1, hole, 0.05), lit(c, 0.75)) }
  for (let i = 0; i < 5; i++) { const a = (i / 5) * 6.283; m.tube([0, 0, 0], [Math.cos(a) * k * 0.66, Math.sin(a) * k * 0.66, 0], k * 0.11, k * 0.08, 5, lit(c, 0.94)) } m.tube([0, 0, -0.04], [0, 0, 0.1], k * 0.2, k * 0.17, 10, OIL)
  return m
}

export const cogManner = (seed: number): Manner => {
  const c = paintOf(seed)
  return {
    wall: BRICK, cap: OIL, stone: hex('#8f8a78'), lamp: hex('#ffc870'), mat: [OIL, c], step: lit(WOOD, 1.1), runner: c, skin: 'brick', top: 2.85, low: 0.5, ground: { seed: 8 },
    floor(m, { w, h, counter }) {
      const r = rng(seed + 61 + w)
      tiles(m, w, h, 1, (i, j, r) => lit((i + j) % 2 ? hex('#8a8474') : hex('#9c9482'), 0.88 + r() * 0.16), 0.03); for (let i = 0; i < 26; i++) { const x = 1.2 + r() * (w - 2.6), z = 1.4 + r() * (h - 3.4); disc(m, x, 0.004, z, 0.05 + r() * 0.16, lit(OIL, 1.4), undefined, 8, 0.05 + r() * 0.1) }
      if (!counter) return
      // Danger, or at least somebody with a lot of yellow paint, about the machine.
      for (let i = 0; i < 44; i++) { const t = (i / 44) * 6.283, q = ((i + 0.55) / 44) * 6.283, p = (a: number, k: number): V3 => [w / 2 + Math.cos(a) * k, 0.006, 6.35 + Math.sin(a) * k * 0.86]; m.quad(p(t, 2.1), p(t, 2.28), p(q, 2.28), p(q, 2.1), hex('#e8b83a')); m.quad(p(q, 2.1), p(q, 2.28), p(t, 2.28), p(t, 2.1), hex('#e8b83a')) }
    },
    back(m, { w, top, counter }) {
      m.box(0, 0, 0.66, w, top, 0.34, BRICK, 'brick'); m.box(1, 0, 1, w - 2, 0.6, 0.06, c); m.box(1, 0.6, 1, w - 2, 0.06, 0.09, BRASS); m.box(0.7, top, 0.6, w - 1.4, 0.16, 0.5, OIL); for (let x = 1.25; x < w - 1; x += 1.25) { m.box(x, 0.66, 1, 0.1, top - 0.66, 0.07, OIL); for (const y of [0.9, 1.6]) m.box(x + 0.02, y, 1.07, 0.06, 0.06, 0.02, BRASS) }
      if (!counter) return
      // The line, on brackets, from a tunnel to a tunnel.
      m.box(1, RAIL.y - 0.1, RAIL.z - 0.24, w - 2, 0.06, 0.48, WOOD); for (const z of [-0.13, 0.13]) m.box(1, RAIL.y, RAIL.z + z - 0.015, w - 2, 0.035, 0.03, STEEL); for (let x = 1.1; x < w - 1.1; x += 0.24) m.box(x, RAIL.y - 0.045, RAIL.z - 0.2, 0.09, 0.045, 0.4, lit(WOOD, 0.75)); for (let x = 2; x < w - 1; x += 2.2) m.tube([x, RAIL.y - 0.1, RAIL.z + 0.1], [x, RAIL.y - 0.5, 1.02], 0.035, 0.035, 5, OIL)
      for (const x of [1, w - 1]) { const s = x < 2 ? -1 : 1; m.tube([x, RAIL.y + 0.2, RAIL.z], [x - s * 0.1, RAIL.y + 0.2, RAIL.z], 0.44, 0.44, 14, hex('#8f8a78')); m.tube([x - s * 0.09, RAIL.y + 0.2, RAIL.z], [x - s * 0.115, RAIL.y + 0.2, RAIL.z], 0.33, 0.33, 14, INK) }
    },
    about(m, w, _h, _seed, upper) {
      if (upper) return
      for (const x of [1.12, w - 1.12]) { m.tube([x, 0, 2.4], [x, 2.1, 2.4], 0.1, 0.1, 8, COPPER); m.tube([x, 2.1, 2.4], [x, 1.5, 4.4], 0.1, 0.1, 8, COPPER); m.tube([x, 1.5, 4.4], [x, 0, 4.4], 0.1, 0.1, 8, COPPER); for (const z of [2.4, 4.4]) m.tube([x, 0.7, z], [x, 0.78, z], 0.14, 0.14, 8, BRASS) }
    },
  }
}

/** The engine and what it draws, going east, the rail at 0. */
export function carModel(n: number, seed: number): Model {
  const m = new Model(), c = paintOf(seed + 1), wheels = (xs: number[]) => { for (const x of xs) for (const z of [-0.13, 0.13]) m.tube([x, 0.07, z - 0.02], [x, 0.07, z + 0.02], 0.07, 0.07, 9, OIL) }
  if (!n) { wheels([-0.18, 0, 0.2]); m.box(-0.28, 0.08, -0.13, 0.6, 0.08, 0.26, OIL); m.tube([-0.06, 0.26, 0], [0.32, 0.26, 0], 0.12, 0.12, 10, c); m.tube([0.32, 0.26, 0], [0.35, 0.26, 0], 0.13, 0.11, 10, BRASS); m.box(-0.28, 0.16, -0.14, 0.24, 0.32, 0.28, c); m.box(-0.31, 0.48, -0.17, 0.3, 0.04, 0.34, OIL); m.box(-0.22, 0.32, 0.142, 0.12, 0.1, 0.005, hex('#ffe9a0'), 'glow'); m.tube([0.22, 0.36, 0], [0.22, 0.54, 0], 0.035, 0.065, 8, OIL); m.soft(0.08, 0.38, 0, 0.05, 0.05, 0.05, BRASS, () => 0.5); m.box(0.35, 0.22, -0.03, 0.02, 0.07, 0.06, hex('#fff0b0'), 'glow'); return m }
  wheels([-0.14, 0.14]); m.box(-0.23, 0.08, -0.14, 0.46, 0.05, 0.28, OIL); m.box(-0.23, 0.13, 0.11, 0.46, 0.1, 0.03, PAINTS[(seed + n + 1) % 4]); m.box(-0.23, 0.13, -0.14, 0.46, 0.1, 0.03, PAINTS[(seed + n + 1) % 4]); m.box(-0.33, 0.1, -0.02, 0.12, 0.03, 0.04, OIL)
  if (n === 3) { m.soft(0, 0.24, 0, 0.13, 0.12, 0.1, hex('#e0903a'), () => 0.5); m.soft(0.1, 0.38, 0, 0.08, 0.08, 0.075, hex('#e0903a'), () => 0.5); for (const s of [-1, 1]) m.tri([0.07, 0.44, s * 0.05 + 0.02], [0.13, 0.44, s * 0.05 + 0.02], [0.1, 0.52, s * 0.055 + 0.02], hex('#e0903a')); m.box(0.165, 0.38, 0.02, 0.01, 0.02, 0.02, INK) } else for (let i = 0; i < 3; i++) { const p = PACKS[(n * 3 + i) % PACKS.length]; m.box(-0.2 + i * 0.135, 0.13, -0.09, 0.11, 0.24, 0.16, p); m.box(-0.18 + i * 0.135, 0.2, 0.071, 0.07, 0.1, 0.005, mix(p, CREAM, 0.7)) }
  return m
}
/** What of the machine turns: a round table with a box to each color. */
export function binsModel(): Model {
  const m = new Model(), n = 6; m.tube([0, 0, 0], [0, 0.07, 0], 1.12, 1.12, 24, BRASS); for (let i = 0; i < 24; i++) { const a = (i / 24) * 6.283; m.tube([Math.cos(a) * 1.1, 0.035, Math.sin(a) * 1.1], [Math.cos(a) * 1.22, 0.035, Math.sin(a) * 1.22], 0.055, 0.04, 4, lit(BRASS, 0.9)) }
  for (let i = 0; i < n; i++) { const a = (i / n) * 6.283, x = Math.cos(a) * 0.74, z = Math.sin(a) * 0.74, c = FRAMES[i], k = 0.27; for (const [u, v, w, d] of [[-k, -k, k * 2, 0.04], [-k, k - 0.04, k * 2, 0.04], [-k, -k, 0.04, k * 2], [k - 0.04, -k, 0.04, k * 2]]) m.box(x + u, 0.07, z + v, w, 0.34, d, c); for (let j = 0; j < 5; j++) card(m, x + ((j * 7) % 3 - 1) * 0.04, 0.12 + j * 0.05, z + ((j * 5) % 3 - 1) * 0.03, c, j % 2 === 1, 1.5) }
  return m
}
/** The arm that does it, with its foot at the origin, reaching east; and what is in its hand. */
export function armModel(): Model { const m = new Model(); m.tube([0, 0, 0], [0, 0.2, 0], 0.2, 0.16, 10, OIL); m.tube([0, 0.2, 0], [0, 0.75, 0], 0.09, 0.08, 8, STEEL); m.soft(0, 0.78, 0, 0.14, 0.14, 0.14, BRASS, () => 0.5); m.tube([0, 0.8, 0], [0.45, 1.12, 0], 0.06, 0.05, 7, STEEL); m.soft(0.45, 1.12, 0, 0.09, 0.09, 0.09, BRASS, () => 0.5); m.tube([0.45, 1.12, 0], [0.74, 0.86, 0], 0.045, 0.04, 7, STEEL); for (const s of [-1, 1]) m.tube([0.74, 0.86, 0], [0.76, 0.72, s * 0.09], 0.025, 0.02, 5, BRASS); m.box(-0.12, 0.84, 0.1, 0.24, 0.15, 0.04, OIL); for (const s of [-1, 1]) m.box(s * 0.06 - 0.025, 0.88, 0.14, 0.05, 0.06, 0.01, hex('#fff0a0'), 'glow'); return m }
export const heldModel = (i: number): Model => { const m = new Model(); card(m, 0, 0, 0, FRAMES[i], true, 1.7); return m }

export const COG: PieceArt[] = [
  { piece: 'cog counter', model: (_, seed) => {
    const m = new Model(), r = rng(seed + 5), c = paintOf(seed), k = 2.3; m.box(-k, 0, -0.38, k * 2, 0.74, 0.76, c); for (let i = 0; i < 6; i++) { const x = -k + 0.08 + i * 0.76; m.box(x, 0.1, 0.38, 0.68, 0.54, 0.02, lit(c, 1.14)); m.box(x + 0.27, 0.42, 0.4, 0.14, 0.06, 0.03, BRASS); m.box(x + 0.21, 0.24, 0.4, 0.26, 0.11, 0.01, CREAM) } m.box(-k - 0.08, 0.74, -0.44, k * 2 + 0.16, 0.08, 0.9, WOOD); m.box(-k - 0.08, 0.73, 0.44, k * 2 + 0.16, 0.05, 0.03, BRASS)
    for (let i = 0; i < 4; i++) card(m, -0.4 + i * 0.28, 0.825, 0.16 - (i % 2) * 0.12, FRAMES[(i + seed) % 5], i === 1)
    // A till with too many keys, and a bell under glass.
    m.box(1.05, 0.82, -0.3, 0.8, 0.42, 0.5, BRASS); m.quad([1.05, 0.98, 0.3], [1.85, 0.98, 0.3], [1.85, 1.24, 0.0], [1.05, 1.24, 0.0], lit(BRASS, 0.85)); m.box(1.05, 0.82, 0.18, 0.8, 0.17, 0.12, lit(BRASS, 0.9)); for (let j = 0; j < 3; j++) for (let i = 0; i < 7; i++) m.box(1.1 + i * 0.105, 1.02 + j * 0.075, 0.25 - j * 0.085, 0.07, 0.04, 0.05, (i + j) % 4 ? CREAM : hex('#c8442e')); m.box(1.15, 1.24, -0.2, 0.6, 0.3, 0.1, OIL); m.box(1.2, 1.28, -0.095, 0.5, 0.2, 0.01, CREAM); m.box(1.3, 1.34, -0.083, 0.08, 0.09, 0.005, INK); m.box(1.5, 1.34, -0.083, 0.08, 0.09, 0.005, INK); m.tube([-1.7, 0.82, 0], [-1.7, 0.88, 0], 0.17, 0.17, 12, WOOD); m.soft(-1.7, 0.92, 0, 0.13, 0.12, 0.13, BRASS, r); m.soft(-1.7, 1.05, 0, 0.03, 0.03, 0.03, OIL, r)
    return m } },
  { piece: 'cog sorter', model: (_, seed) => {
    // The foot of it, the hopper that feeds it, and the lamps that say it is quite sure.
    const m = new Model(), r = rng(seed + 9), c = paintOf(seed); m.tube([0, 0, 0], [0, 0.12, 0], 1.25, 1.2, 20, OIL); m.tube([0, 0.12, 0], [0, 0.38, 0], 0.8, 0.7, 16, c); for (let i = 0; i < 12; i++) { const a = (i / 12) * 6.283; m.box(Math.cos(a) * 1.1 - 0.035, 0.12, Math.sin(a) * 1.1 - 0.035, 0.07, 0.07, 0.07, i % 2 ? hex('#ffcf6a') : hex('#8af0a0'), 'glow') }
    for (const x of [-0.35, 0.35]) m.tube([x, 0.1, -1.05], [x, 1.9, -1.05], 0.05, 0.05, 6, OIL); for (const [y, Y, k, K] of [[1.35, 1.75, 0.14, 0.52], [1.75, 2.0, 0.52, 0.55]]) m.tube([0, y, -0.95], [0, Y, -0.95], k, K, 4, COPPER, 'plain', Math.PI / 4); for (let i = 0; i < 12; i++) { const a = r() * 6.28, q = r() * 0.3; card(m, Math.cos(a) * q, 1.98 + r() * 0.14, -0.95 + Math.sin(a) * q, some(r, FRAMES), r() < 0.5, 1.6) }
    m.box(-0.13, 1.16, -1.0, 0.26, 0.05, 0.62, STEEL); sign(m, 'SORTED', 0, 2.12, -1.2, 0.042, OIL, BRASS, hex('#ffcf6a'), 'glow')
    return m } },
  { piece: 'cog drawers', model: (_, seed) => {
    const m = new Model(), r = rng(seed + 14), c = paintOf(seed); m.box(-0.85, 0, -0.35, 1.7, 1.75, 0.62, WOOD); for (let j = 0; j < 7; j++) for (let i = 0; i < 6; i++) { const out = r() < 0.12 ? 0.18 : 0.02, x = -0.8 + i * 0.27, y = 0.08 + j * 0.235; m.box(x, y, 0.27 - 0.2, 0.25, 0.21, 0.2 + out, lit(c, 0.9 + r() * 0.25)); m.box(x + 0.08, y + 0.11, 0.27 + out, 0.09, 0.06, 0.008, CREAM); m.box(x + 0.1, y + 0.04, 0.27 + out, 0.05, 0.035, 0.025, BRASS); if (out > 0.1) for (let q = 0; q < 3; q++) card(m, x + 0.125, y + 0.21 + q * 0.01, 0.3, FRAMES[q + 1], false, 0.9) } m.box(-0.9, 1.75, -0.38, 1.8, 0.07, 0.7, lit(WOOD, 1.15)); row(m, -0.75, 1.82, -0.2, 1.1, r, undefined, 0.26, 0.26); m.tube([0.6, 1.82, 0], [0.6, 2.02, 0], 0.09, 0.09, 8, COPPER)
    return m } },
  { piece: 'cog boiler', model: (_, seed) => {
    const m = new Model(), c = paintOf(seed); m.tube([0, 0, 0], [0, 0.14, 0], 0.62, 0.62, 14, OIL); m.tube([0, 0.14, 0], [0, 1.35, 0], 0.55, 0.55, 14, COPPER); m.tube([0, 1.35, 0], [0, 1.7, 0], 0.55, 0.16, 14, lit(COPPER, 1.12)); m.tube([0, 1.7, 0], [0, 2.75, -0.1], 0.12, 0.12, 9, OIL); for (const y of [0.3, 0.8, 1.25]) m.tube([0, y, 0], [0, y + 0.07, 0], 0.585, 0.585, 14, BRASS); m.box(-0.2, 0.36, 0.48, 0.4, 0.32, 0.1, OIL); m.box(-0.14, 0.41, 0.575, 0.28, 0.2, 0.01, hex('#ff9a3a'), 'glow'); for (let i = 0; i < 3; i++) m.box(-0.08 + i * 0.07, 0.41, 0.585, 0.02, 0.2, 0.01, OIL)
    m.tube([0, 1.02, 0.5], [0, 1.02, 0.6], 0.19, 0.19, 14, BRASS); disc(m, 0, 1.02, 0.605, 0.15, CREAM, undefined, 14); m.tube([0, 1.02, 0.615], [0.08, 1.1, 0.615], 0.012, 0.006, 3, hex('#c8442e')); m.box(-0.62, 1.48, 0.2, 0.34, 0.03, 0.26, c); m.tube([-0.46, 1.51, 0.32], [-0.46, 1.66, 0.32], 0.07, 0.08, 8, CREAM)
    return m } },
  { piece: 'cog table', model: (_, seed) => { const m = new Model(), r = rng(seed + 3), c = paintOf(seed); for (const s of [-1, 1]) { m.tube([s * 0.6, 0, -0.3], [s * 0.6, 0.6, 0.3], 0.045, 0.045, 6, OIL); m.tube([s * 0.6, 0, 0.3], [s * 0.6, 0.6, -0.3], 0.045, 0.045, 6, OIL) } m.box(-0.88, 0.6, -0.56, 1.76, 0.08, 1.12, WOOD); m.box(-0.82, 0.68, -0.5, 1.64, 0.012, 1, lit(c, 0.85)); for (const s of [-1, 1]) for (const e of [-1, 1]) m.box(s * 0.84 - 0.05, 0.68, e * 0.52 - 0.05, 0.1, 0.03, 0.1, BRASS); game(m, 0, 0.694, 0, r, true); for (const s of [-1, 1]) { m.tube([s * 1.45, 0, 0], [s * 1.45, 0.34, 0], 0.05, 0.05, 6, STEEL); m.tube([s * 1.45, 0.34, 0], [s * 1.45, 0.4, 0], 0.24, 0.24, 12, BRASS); for (let i = 0; i < 8; i++) { const a = (i / 8) * 6.283; m.box(s * 1.45 + Math.cos(a) * 0.25 - 0.03, 0.34, Math.sin(a) * 0.25 - 0.03, 0.06, 0.06, 0.06, BRASS) } } return m } },
]
