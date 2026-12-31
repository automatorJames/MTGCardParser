import { rng } from '../../world/rng.ts'
import { Model } from '../models.ts'
import type { PieceArt } from '../pieces/index.ts'
import { hex, lit, mix, type RGB } from '../pixels.ts'
import type { Manner } from './house.ts'
import { card, CREAM, disc, FRAMES, GOLD, INK, IRON, lantern, letters, long, PACKS, row, some, upright, type V3 } from './kit.ts'

// The store of the blue lands: a boathouse on piles with the sea in the middle of it, its goods in boats, and an auction block that is nearly dry.

const PLANK = hex('#8fa39c'), PALE = hex('#c4cdbd'), PILE = hex('#4a5a5c'), ROPE = hex('#d8c08a'), COPPER = hex('#5fb0a0')
/** What the walls and the boats are painted. */
const PAINT: [RGB, RGB][] = [['#3f8fa8', '#e0604a'], ['#e8e4d4', '#2f6fb8'], ['#4a6fae', '#f0c050'], ['#5aa890', '#f0ead8'], ['#7a86b8', '#e88a6a']].map(([a, b]) => [hex(a), hex(b)])
const paint = (seed: number) => PAINT[seed % PAINT.length]
/** Which tiles are water, by how the store is laid out, which its width and depth tell. */
export const pools = (h: number): [number, number, number, number][] => (h === 12 ? [[1, 4, 4, 7], [6, 4, 9, 7]] : [[4, 4, 10, 8]])

export const tideManner = (seed: number): Manner => {
  const [c, trim] = paint(seed)
  return {
    wall: c, cap: PILE, stone: PILE, lamp: hex('#ffd890'), mat: [trim, c], step: PLANK, runner: trim, top: 2.7, low: 0.42,
    floor(m, { w, h, counter }) {
      const r = rng(31), wet = counter ? pools(h) : []
      const isWet = (x: number, z: number) => wet.some(([a, b, d, e]) => x > a + 0.01 && x < d + 0.99 && z > b + 0.01 && z < e + 0.99)
      for (let x = 1; x < w - 1; x += 0.25) {
      let from = 1
      for (let z = 1; z <= h - 0.7; z += 0.05) {
        const end = z + 0.05 > h - 0.7
        if (isWet(x + 0.12, z) || end || z - from > 2.6 + r() * 1.2) { if (z - from > 0.1) m.box(x, -0.07 - r() * 0.012, from, 0.235, 0.075, z - from - 0.02, lit(mix(PLANK, PALE, r() * 0.7), 0.88 + r() * 0.2)); while (isWet(x + 0.12, z) && z < h) z += 0.05; from = z }
      }
      }
      for (const [x0, z0, x1, z1] of wet) {
      m.box(x0, -0.32, z0 - 0.06, x1 + 1 - x0, 0.3, 0.06, PILE); m.box(x0 - 0.06, -0.32, z0, 0.06, 0.3, z1 + 1 - z0, PILE); m.box(x1 + 1, -0.32, z0, 0.06, 0.3, z1 + 1 - z0, PILE)
      for (const x of [x0, x1 + 1]) for (const z of [z0, z1 + 1]) { m.tube([x, -0.7, z], [x, 0.5, z], 0.1, 0.09, 8, PILE); m.tube([x, 0.4, z], [x, 0.44, z], 0.115, 0.115, 8, ROPE); m.tube([x, 0.5, z], [x, 0.52, z], 0.1, 0.06, 8, lit(PILE, 1.3)) }
      // Weeds along the edge.
      for (let i = 0; i < 14; i++) { const x = x0 + 0.2 + r() * (x1 - x0 + 0.6), z = r() < 0.5 ? z0 + 0.05 : z1 + 0.9; m.box(x, -0.3, z, 0.07, 0.12 + r() * 0.12, 0.05, lit(hex('#3f8a68'), 0.8 + r() * 0.4)) }
      }
    },
    back(m, { w, h, top, counter }) {
      const r = rng(seed + 33 + w)
      const rows = 11
      m.box(0, 0, 0.7, w, top, 0.2, lit(c, 0.7))
      for (let j = 0; j < rows; j++) { const y = (j * top) / rows, base = j < 2 ? mix(c, hex('#2f5a50'), 0.55) : j === 2 ? mix(c, hex('#e8f0e0'), 0.35) : c; for (let x = 0.9; x < w - 0.9;) { const wide = Math.min(1.4 + r() * 1.6, w - 0.9 - x); m.box(x, y, 0.88 - (j % 2) * 0.005, wide - 0.015, top / rows - 0.012, 0.12, lit(base, 0.86 + r() * 0.2)); x += wide } }
      m.box(0.7, top, 0.66, w - 1.4, 0.12, 0.42, PILE)
      // The roof's beams, which stop short, with nets and floats slung between them.
      const beams = w > 11 ? [0.95, w * 0.3, w * 0.52, w * 0.76, w - 0.95] : [0.95, w * 0.5, w - 0.95]
      for (const x of beams) { m.tube([x, 0, 0.98], [x, top + 0.02, 0.98], 0.09, 0.08, 7, PILE); m.box(x - 0.07, top - 0.12, 0.98, 0.14, 0.14, 1.5, PILE) }
      for (let b = 0; b < beams.length - 1; b++) {
      const [x0, x1] = [beams[b], beams[b + 1]], at = (i: number, j: number): V3 => [x0 + ((x1 - x0) * i) / 9, top - 0.06 - Math.sin((i / 9) * Math.PI) * 0.34 - j * 0.14, 1.32 + Math.sin((i / 9) * Math.PI) * 0.2]
      for (let i = 0; i < 9; i++) { m.tube(at(i, 0), at(i + 1, 0), 0.013, 0.013, 3, ROPE); for (let j = 0; j < 2; j++) { m.tube(at(i, j), at(i + 0.5, j + 1), 0.006, 0.006, 3, ROPE); m.tube(at(i + 0.5, j + 1), at(i + 1, j), 0.006, 0.006, 3, ROPE) } }
      for (const i of [2, 5, 7]) { const p = at(i, 1); m.soft(p[0], p[1], p[2] + 0.05, 0.11, 0.11, 0.11, [hex('#7fd8c8'), hex('#f0a860'), hex('#9fd0f0')][(i + b) % 3], r) }
      }
      // Round windows, like a ship's, with the sea halfway up them.
      for (const x of w > 11 ? [w * 0.15, w * 0.415, w * 0.64, w * 0.88] : [w * 0.27, w * 0.73]) {
      if (counter && h === 13 && x > w * 0.6) continue
      disc(m, x, 1.75, 1.03, 0.42, COPPER); disc(m, x, 1.75, 1.035, 0.33, hex('#8fc8d8'), 'glow'); disc(m, x, 1.75, 1.03, 0.08, COPPER)
      for (let i = 0; i < 9; i++) { const u = -0.32 + i * 0.071, half = Math.sqrt(Math.max(0, 0.33 ** 2 - (u + 0.035) ** 2)), sea = 1.72 + Math.sin(i * 1.4) * 0.03; m.box(x + u, 1.75 - half, 1.036, 0.072, Math.max(0, sea - 1.75 + half), 0.004, hex('#2f86b0'), 'glow') }
      for (let i = 0; i < 8; i++) { const a = (i / 8) * Math.PI * 2; m.box(x + Math.cos(a) * 0.375 - 0.02, 1.75 + Math.sin(a) * 0.375 - 0.02, 1.04, 0.04, 0.04, 0.02, GOLD) }
      }
    },
    about(m, w, h, _, upper) {
      if (upper) return
      for (const s of [-1, 1]) {
      const x = s < 0 ? 1.0 : w - 1.0
      for (let j = 1; j < 6; j++) { const y = j * 0.4, end = Math.min(h - 0.8, h * (0.98 - y * 0.17)); m.box(x + (s < 0 ? 0 : -0.02), y, 1, 0.02, 0.02, end - 1, lit(c, 0.7)) }
      // A pair of oars, and a ring to throw to whoever needs one.
      for (const z of [2.2, 2.5]) { m.tube([x - s * 0.08, 0.2, z + 0.4], [x - s * 0.05, 2.3, z], 0.03, 0.03, 5, ROPE); m.box(x - s * 0.08 - 0.025, 2, z - 0.09, 0.05, 0.5, 0.18, trim) }
      const zr = h * 0.45; for (let i = 0; i < 12; i++) { const a = (i / 12) * Math.PI * 2, b = ((i + 1) / 12) * Math.PI * 2; m.tube([x - s * 0.08, 1.35 + Math.sin(a) * 0.27, zr + Math.cos(a) * 0.27], [x - s * 0.08, 1.35 + Math.sin(b) * 0.27, zr + Math.cos(b) * 0.27], 0.075, 0.075, 6, i % 3 ? CREAM : hex('#e0604a')) }
      }
    },
    /** On piles in the sea, with a gangway to the shore. */
    outside(m, w, h, mid) {
      const r = rng(37)
      for (const x of [0.8, w * 0.33, w * 0.67, w - 0.8]) { m.tube([x, -1.2, h - 0.7], [x, 0, h - 0.7], 0.13, 0.13, 8, PILE); m.box(x - 0.2, -0.26, 0.8, 0.12, 0.18, h - 1.6, PILE) }
      // A gangway to the shore.
      for (let i = 0; i < 6; i++) m.box(mid - 0.5, -0.1 - i * 0.012, h - 0.68 + i * 0.32, 1, 0.05, 0.28, lit(PLANK, 0.9 + r() * 0.2))
      for (const s of [-1, 1]) { for (const z of [h - 0.6, h + 0.5, h + 1.2]) m.tube([mid + s * 0.55, -0.6, z], [mid + s * 0.55, 0.45, z], 0.05, 0.045, 6, PILE); m.tube([mid + s * 0.55, 0.38, h - 0.6], [mid + s * 0.55, 0.28, h - 0.05], 0.02, 0.02, 4, ROPE); m.tube([mid + s * 0.55, 0.28, h - 0.05], [mid + s * 0.55, 0.38, h + 0.5], 0.02, 0.02, 4, ROPE) }
      for (const [x, wide] of [[1, mid - 1.65], [mid + 0.65, w - mid - 1.65]]) { for (let u = 0; u <= wide; u += wide / 4) m.tube([x + u, 0, h - 0.86], [x + u, 0.48, h - 0.86], 0.05, 0.045, 6, PILE); for (let i = 0; i < 4; i++) { const a = x + (i * wide) / 4, b = x + ((i + 1) * wide) / 4; m.tube([a, 0.42, h - 0.86], [(a + b) / 2, 0.3, h - 0.86], 0.022, 0.022, 4, ROPE); m.tube([(a + b) / 2, 0.3, h - 0.86], [b, 0.42, h - 0.86], 0.022, 0.022, 4, ROPE) } }
      for (const s of [-1, 1]) lantern(m, mid + s * 0.62, 0.72, h - 0.86, 0.95, IRON, hex('#ffe0a0'))
      m.box(mid - 0.48, 0.005, h - 1.58, 0.96, 0.02, 0.5, trim); for (let i = 0; i < 4; i++) m.box(mid - 0.44 + i * 0.235, 0.012, h - 1.56, 0.12, 0.02, 0.46, CREAM)
    },
  }
}

/** A boat with its bow to the east, l long and k wide, drawn about the water line. */
export function hull(m: Model, l: number, k: number, c: RGB, rim: RGB) {
  const n = 9, at = (i: number, s: number, low: boolean): V3 => { const t = (i / n) * 2 - 1, wide = k * (1 - Math.abs(t) ** 2.6 * (t > 0 ? 1 : 0.55)) * (low ? 0.62 : 1); return [t * l * (low ? 0.86 : 1), low ? -0.22 : 0.26 + Math.abs(t) ** 3 * 0.26, s * wide] }
  for (let i = 0; i < n; i++) {
    for (const s of [-1, 1]) {
      const a = at(i, s, true), b = at(i + 1, s, true), d = at(i + 1, s, false), e = at(i, s, false), half = (p: V3, q: V3): V3 => [(p[0] + q[0]) / 2, (p[1] + q[1]) / 2, (p[2] + q[2]) / 2], f = half(a, e), g = half(b, d)
      if (s > 0) { m.quad(a, b, g, f, c); m.quad(f, g, d, e, lit(c, 1.15)); m.quad(b, a, e, d, hex('#7a5a3c')) } else { m.quad(b, a, f, g, c); m.quad(g, f, e, d, lit(c, 1.15)); m.quad(a, b, d, e, hex('#8a6a48')) }
      m.tube(e, d, 0.045, 0.045, 5, rim)
    }
    m.quad([at(i, 1, true)[0], -0.1, at(i, 1, true)[2]], [at(i + 1, 1, true)[0], -0.1, at(i + 1, 1, true)[2]], [at(i + 1, -1, true)[0], -0.1, at(i + 1, -1, true)[2]], [at(i, -1, true)[0], -0.1, at(i, -1, true)[2]], hex('#6a4c34'))
  }
}
/** The boats that lie in the water with goods in them, each to be rocked by itself. */
export function boatModel(seed: number, n: number): Model {
  const m = new Model(), r = rng(seed * 5 + n), [, trim] = paint(seed + n)
  hull(m, 1.45, 0.62, mix(trim, hex('#ffffff'), 0.1), CREAM)
  m.box(-0.95, 0.06, -0.38, 0.62, 0.34, 0.76, hex('#a9794a')); m.box(-0.25, 0.02, -0.42, 0.85, 0.24, 0.84, hex('#b98a54'))
  if (n % 2) { row(m, -0.9, 0.4, -0.3, 0.5, r, PACKS, 0.26, 0.28); for (let i = 0; i < 4; i++) for (let j = 0; j < 3; j++) card(m, -0.13 + i * 0.2, 0.265, -0.25 + j * 0.25, some(r, FRAMES)) }
  else { for (let i = 0; i < 12; i++) m.box(-0.18 + i * 0.062, 0.24, -0.3, 0.04, 0.24 + r() * 0.03, 0.24, r() < 0.25 ? CREAM : some(r, FRAMES)); for (let i = 0; i < 12; i++) m.box(-0.18 + i * 0.062, 0.24, 0.06, 0.04, 0.24 + r() * 0.03, 0.24, r() < 0.25 ? CREAM : some(r, FRAMES)); row(m, -0.92, 0.4, -0.1, 0.56, r, PACKS, 0.3, 0.3) }
  m.tube([0.98, 0.3, 0], [0.98, 1.25, 0], 0.025, 0.02, 5, hex('#8a6a48')); m.quad([0.99, 0.82, 0], [0.99 - 0.55, 0.92, 0], [0.99 - 0.5, 1.2, 0], [0.99, 1.24, 0], CREAM); m.quad([0.99, 1.24, 0], [0.99 - 0.5, 1.2, 0], [0.99 - 0.55, 0.92, 0], [0.99, 0.82, 0], CREAM); const word = 'SALE'; letters(m, word, 0.5, 0.97, 0.01, 0.026, hex('#c8452a'))
  return m
}
/** A duck. */
export function duckModel(): Model { const m = new Model(), r = rng(2), y = hex('#ffd23a'); m.soft(0, 0.06, 0, 0.13, 0.09, 0.1, y, r); m.soft(0.09, 0.18, 0, 0.07, 0.07, 0.065, y, r); m.box(0.14, 0.15, -0.03, 0.06, 0.025, 0.06, hex('#f08030')); for (const s of [-1, 1]) m.box(0.125, 0.19, s * 0.05 - 0.01, 0.02, 0.02, 0.02, INK); m.tube([-0.1, 0.08, 0], [-0.17, 0.15, 0], 0.04, 0.01, 5, y); return m }
export function fishModel(k: number, c: RGB): Model { const m = new Model(), r = rng(3); m.soft(0, 0, 0, 0.2 * k, 0.13 * k, 0.06 * k, c, r); m.tri([-0.16 * k, 0, 0], [-0.33 * k, 0.12 * k, 0], [-0.33 * k, -0.12 * k, 0], lit(c, 0.8)); m.tri([-0.33 * k, -0.12 * k, 0], [-0.33 * k, 0.12 * k, 0], [-0.16 * k, 0, 0], lit(c, 0.8)); m.box(0.08 * k, 0.03 * k, 0.05 * k, 0.035 * k, 0.035 * k, 0.02 * k, INK); m.box(0.08 * k, 0.03 * k, -0.07 * k, 0.035 * k, 0.035 * k, 0.02 * k, INK); return m }

function tank(m: Model, k: number, tall: number, seed: number) {
  const r = rng(seed), y0 = 0.5
  m.box(-k, 0, -0.38, k * 2, y0, 0.8, PILE); for (let x = -k + 0.1; x < k - 0.3; x += 0.5) m.box(x, 0.08, 0.42, 0.4, 0.32, 0.015, lit(PILE, 1.25))
  m.box(-k, y0, -0.38, k * 2, 0.08, 0.8, hex('#e0cc94')); m.box(-k, y0, -0.38, k * 2, tall, 0.03, hex('#1f6f98'), 'glow'); m.box(-k + 0.04, y0 + 0.4, -0.34, k * 2 - 0.08, tall * 0.35, 0.01, hex('#2a88ae'), 'glow')
  for (let i = 0; i < k * 9; i++) { const x = -k + 0.15 + r() * (k * 2 - 0.3), z = -0.25 + r() * 0.5, h = 0.2 + r() * tall * 0.6; m.tube([x, y0 + 0.06, z], [x + (r() - 0.5) * 0.1, y0 + h, z], 0.03, 0.006, 4, lit(some(r, [hex('#3fa868'), hex('#5ac08a'), hex('#c85a8a')]), 0.85 + r() * 0.3)) }
  m.box(-0.2, y0 + 0.06, -0.15, 0.36, 0.26, 0.26, hex('#c8b49a'), 'brick'); m.box(-0.24, y0 + 0.06, -0.12, 0.1, 0.42, 0.1, hex('#c8b49a')); m.box(0.12, y0 + 0.06, -0.12, 0.1, 0.36, 0.1, hex('#c8b49a')); m.box(-0.06, y0 + 0.06, 0.112, 0.09, 0.14, 0.01, INK)
  for (const x of [-k, k - 0.07]) for (const z of [-0.38, 0.35]) m.box(x, y0, z, 0.07, tall, 0.07, COPPER)
  m.box(-k - 0.03, y0 + tall, -0.41, k * 2 + 0.06, 0.07, 0.07, COPPER); m.box(-k - 0.03, y0 + tall, 0.35, k * 2 + 0.06, 0.07, 0.07, COPPER); for (const x of [-k - 0.03, k - 0.04]) m.box(x, y0 + tall, -0.4, 0.07, 0.07, 0.8, COPPER)
}

export const TIDE: PieceArt[] = [
  { piece: 'tide counter', model: (_, seed) => {
    // A boat hauled out onto trestles, with a glass over it.
    const m = new Model(), r = rng(seed + 9), [, trim] = paint(seed)
    for (const x of [-1.5, 1.5]) { m.box(x - 0.08, 0, -0.42, 0.16, 0.22, 0.9, PILE); m.tube([x, 0.1, -0.4], [x, 0.4, -0.46], 0.05, 0.05, 5, PILE); m.tube([x, 0.1, 0.44], [x, 0.4, 0.5], 0.05, 0.05, 5, PILE) }
    const l = 2.5, n = 10, at = (i: number, s: number, low: boolean): V3 => { const t = (i / n) * 2 - 1, wide = 0.52 * (1 - Math.abs(t) ** 4) * (low ? 0.55 : 1); return [t * l * (low ? 0.88 : 1), low ? 0.16 : 0.68 + Math.abs(t) ** 5 * 0.26, s * wide] }
    for (let i = 0; i < n; i++) for (const s of [-1, 1]) { const a = at(i, s, true), b = at(i + 1, s, true), d = at(i + 1, s, false), e = at(i, s, false), f: V3 = [(a[0] * 0.4 + e[0] * 0.6), a[1] * 0.4 + e[1] * 0.6, a[2] * 0.4 + e[2] * 0.6], g: V3 = [b[0] * 0.4 + d[0] * 0.6, b[1] * 0.4 + d[1] * 0.6, b[2] * 0.4 + d[2] * 0.6]; if (s > 0) { m.quad(a, b, g, f, trim); m.quad(f, g, d, e, CREAM) } else { m.quad(b, a, f, g, trim); m.quad(g, f, e, d, CREAM) } m.tube(e, d, 0.04, 0.04, 5, hex('#8a5a34')) }
    m.box(-2.05, 0.66, -0.4, 4.1, 0.02, 0.8, hex('#24507a')); for (let i = 0; i < 13; i++) for (let j = 0; j < 2; j++) if (r() < 0.85 && !(i > 10 && !j)) card(m, -1.86 + i * 0.3, 0.685, -0.17 + j * 0.31, some(r, FRAMES))
    for (const z of [-0.42, 0.38]) m.box(-2.1, 0.68, z, 4.2, 0.07, 0.04, COPPER)
    // A till made of a shell, a bell, and a bucket under the drip.
    m.soft(1.55, 0.78, -0.12, 0.26, 0.12, 0.2, hex('#f4c8b8'), r); for (let i = 0; i < 5; i++) m.tube([1.55, 0.72, 0.08], [1.35 + i * 0.1, 0.98, -0.2], 0.02, 0.03, 4, hex('#e8a898')); m.soft(1.55, 0.84, 0, 0.06, 0.06, 0.06, CREAM, r)
    m.tube([-1.75, 0.68, 0.1], [-1.75, 0.95, 0.1], 0.1, 0.13, 9, hex('#9ab0b8')); m.tube([-1.75, 0.93, 0.1], [-1.75, 0.935, 0.1], 0.12, 0.12, 9, hex('#5ac0e0'))
    lantern(m, -1, 1.95, 0.1, 2.75, IRON, hex('#ffd890')); lantern(m, 1, 1.95, 0.1, 2.75, IRON, hex('#ffd890'))
    // A flag for a sign, on the wall behind.
    m.box(-1.0, 1.62, -1.9, 2, 0.62, 0.05, hex('#8a5a34')); m.box(-0.94, 1.68, -1.86, 1.88, 0.5, 0.04, CREAM); const word = 'WET GOODS'; letters(m, word, -long(word, 0.045) / 2, 1.82, -1.815, 0.045, hex('#24507a'))
    return m } },
  { piece: 'tide block', model: (_, seed) => {
    const m = new Model(), [, trim] = paint(seed)
    m.box(-1.85, 0, -0.85, 3.7, 0.06, 1.9, hex('#a9794a')); m.box(-1.85, 0.06, -0.85, 3.7, 0.012, 1.9, trim); for (let i = 0; i < 12; i++) m.box(-1.8 + i * 0.3, 0.01, 1.05, 0.27, 0.05, 0.02, i % 2 ? CREAM : GOLD)
    // A curtain, and three lots on easels before it.
    for (let i = 0; i < 16; i++) m.box(-1.0 + i * 0.18, 0.06, -0.74 + (i % 2) * 0.05, 0.18, 2.2, 0.05, lit(hex('#7a2f4a'), i % 2 ? 1.1 : 0.88)); m.box(-1.1, 2.24, -0.76, 3.05, 0.1, 0.16, GOLD)
    for (let i = 0; i < 9; i++) m.tri([-1.02 + i * 0.33, 2.26, -0.58], [-0.86 + i * 0.33, 2.02, -0.58], [-0.69 + i * 0.33, 2.26, -0.58], GOLD)
    for (let i = 0; i < 3; i++) { const x = -0.42 + i * 0.82; for (const s of [-1, 1]) m.tube([x + s * 0.24, 0.07, 0.16], [x + s * 0.08, 1.42, -0.18], 0.022, 0.018, 5, hex('#8a5a34')); m.tube([x, 0.07, -0.42], [x, 1.35, -0.18], 0.022, 0.018, 5, hex('#8a5a34')); m.box(x - 0.24, 0.6, 0.0, 0.48, 0.04, 0.12, hex('#8a5a34')); upright(m, x, 0.65, 0.07, FRAMES[(i * 2 + seed) % 6], 2.0); m.box(x - 0.13, 0.4, 0.05, 0.26, 0.17, 0.02, CREAM); letters(m, String(i + 1), x - 0.03, 0.43, 0.075, 0.022, INK) }
    // The desk, with a hammer.
    const d = -1.28; m.box(d - 0.34, 0.06, 0.06, 0.68, 0.74, 0.4, hex('#8a5a34')); m.box(d - 0.4, 0.8, 0.0, 0.8, 0.06, 0.52, hex('#6a4428')); m.box(d - 0.26, 0.2, 0.46, 0.52, 0.42, 0.015, trim); disc(m, d, 0.41, 0.48, 0.14, GOLD); m.tube([d + 0.1, 0.92, 0.2], [d + 0.3, 0.92, 0.2], 0.055, 0.055, 7, hex('#c98a4a')); m.tube([d + 0.2, 0.9, 0.2], [d + 0.1, 0.88, 0.42], 0.018, 0.018, 4, hex('#e0b070'))
    return m } },
  { piece: 'tide bench', model: (_, seed) => { const m = new Model(), [, trim] = paint(seed); for (const x of [-0.7, 0.6]) m.tube([x + 0.05, 0, 0], [x + 0.05, 0.34, 0], 0.13, 0.13, 8, PILE); m.box(-0.95, 0.34, -0.2, 1.9, 0.07, 0.4, PALE); m.box(-0.8, 0.41, -0.16, 0.45, 0.04, 0.32, trim); m.box(0.3, 0.41, -0.16, 0.45, 0.04, 0.32, trim); return m } },
  { piece: 'tide tank', model: () => { const m = new Model(); tank(m, 0.72, 0.85, 4); return m } },
  { piece: 'tide great tank', model: () => { const m = new Model(); tank(m, 2.35, 1.6, 7); m.box(-0.75, 0.12, 0.435, 1.5, 0.26, 0.02, COPPER); letters(m, 'COUNTERSPELL', -long('COUNTERSPELL', 0.026) / 2, 0.18, 0.46, 0.026, CREAM); return m } },
]
/** What is in the gondola, which is the counter of the second sort, over its own water line. */
export function gondolaModel(seed: number): Model {
  const m = new Model(), r = rng(seed + 17), [, trim] = paint(seed)
  hull(m, 2.9, 0.95, INK, GOLD); hull(m, 2.86, 0.9, trim, GOLD)
  m.tube([2.75, 0.4, 0], [3.0, 1.15, 0], 0.07, 0.05, 6, GOLD); m.tube([3.0, 1.15, 0], [2.78, 1.4, 0], 0.05, 0.02, 6, GOLD); m.tube([-2.7, 0.4, 0], [-2.95, 0.95, 0], 0.07, 0.02, 6, GOLD)
  // The case along its south side, and a striped awning over the stern.
  m.box(-0.75, 0.05, 0.12, 2.55, 0.52, 0.58, hex('#8a5a34')); m.box(-0.8, 0.57, 0.08, 2.65, 0.05, 0.66, GOLD); m.box(-0.74, 0.62, 0.13, 2.53, 0.012, 0.56, hex('#24507a')); for (let i = 0; i < 8; i++) for (let j = 0; j < 2; j++) if (r() < 0.9) card(m, -0.56 + i * 0.3, 0.635, 0.27 + j * 0.26, some(r, FRAMES))
  for (let i = 0; i < 6; i++) m.box(-0.62 + i * 0.4, 0.14, 0.705, 0.3, 0.32, 0.012, i % 2 ? CREAM : trim)
  row(m, 0.1, 0.0, -0.62, 1.7, r, PACKS, 0.4, 0.62); m.box(0.02, 0, -0.7, 1.84, 0.08, 0.56, hex('#8a5a34'))
  for (const x of [-2.3, -1.45]) for (const z of [-0.42, 0.42]) m.tube([x, 0.2, z], [x, 1.55, z], 0.025, 0.025, 5, GOLD)
  for (let i = 0; i < 6; i++) { const z0 = -0.55 + i * 0.185, y = (z: number) => 1.72 - (Math.abs(z) / 0.55) ** 2 * 0.24, c = i % 2 ? CREAM : trim; m.quad([-2.45, y(z0 + 0.185), z0 + 0.185], [-1.3, y(z0 + 0.185), z0 + 0.185], [-1.3, y(z0), z0], [-2.45, y(z0), z0], c); m.quad([-1.3, y(z0 + 0.185), z0 + 0.185], [-2.45, y(z0 + 0.185), z0 + 0.185], [-2.45, y(z0), z0], [-1.3, y(z0), z0], lit(c, 0.7)) }
  m.soft(-1.9, 0.38, 0.2, 0.36, 0.16, 0.26, hex('#e8a8b8'), r); m.soft(-1.85, 0.36, -0.2, 0.34, 0.14, 0.24, hex('#f0c860'), r)
  lantern(m, 2.35, 0.95, 0, 1.12, IRON, hex('#ffd890'))
  return m
}
