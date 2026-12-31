import { rng } from '../../world/rng.ts'
import { Model } from '../models.ts'
import type { PieceArt } from '../pieces/index.ts'
import { hex, lit, mix, type RGB } from '../pixels.ts'
import type { Manner } from './house.ts'
import { arch, card, CREAM, disc, FRAMES, game, GOLD, INK, letters, long, PACKS, row, some, type V3 } from './kit.ts'

// The store of the flats: a dig that found cards and stopped looking for anything else. It is kept inside what they were digging up.

export const SAND = hex('#e8d8b0'), BONE = hex('#f4ecd8'), CRATE = hex('#c09a68'), CLAY = hex('#b8744a'), SHADE = hex('#6a5040')
/** The cloth against the sun, and the clay. */
const CLOTHS: [RGB, RGB][] = [['#3f8f8c', '#f0e0b8'], ['#c8563a', '#f0d890'], ['#7a5aa0', '#f0d8c0'], ['#d09a3a', '#e8ecd8']].map(([a, b]) => [hex(a), hex(b)])
export const cloths = (seed: number) => CLOTHS[seed % CLOTHS.length]
const bone = (m: Model, p: V3[], k: number, thin = 0.8) => { for (let i = 1; i < p.length; i++) { m.tube(p[i - 1], p[i], k * thin ** (i - 1), k * thin ** i, 8, BONE); m.soft(...p[i], k * thin ** i * 1.08, k * thin ** i * 1.08, k * thin ** i * 1.08, BONE, () => 0.5) } }

/** What the ground here is made of, from the top down. */
export const LAYERS = ['#e2cd9c', '#cfa870', '#d9b98a', '#b9784c', '#c99a68', '#93593f', '#7c4f40'].map(hex)
const LAPIS = hex('#2f5680'), LIME = hex('#f0e8d6')
/** A carpet by its northwest corner: a border, a field and lozenges down the middle, with fringes at its ends. */
function carpet(m: Model, x: number, z: number, w: number, d: number, c: RGB, trim: RGB, y = 0.006) {
  m.box(x, 0, z, w, y, d, lit(c, 0.85)); m.box(x + 0.09, y, z + 0.09, w - 0.18, 0.004, d - 0.18, trim); m.box(x + 0.16, y + 0.004, z + 0.16, w - 0.32, 0.004, d - 0.32, c)
  const n = Math.max(1, Math.round((w - 0.4) / 0.7)), k = Math.min(0.26, d * 0.3), Y = y + 0.012; for (let i = 0; i < n; i++) { const u = x + ((i + 0.5) * w) / n, v = z + d / 2; for (const [q, o, l] of [[k, 0, trim], [k * 0.55, 0.003, lit(c, 0.7)]] as [number, number, RGB][]) { m.tri([u - q, Y + o, v], [u, Y + o, v + q], [u + q, Y + o, v], l); m.tri([u - q, Y + o, v], [u + q, Y + o, v], [u, Y + o, v - q], l) } }
  for (let v = z + 0.04; v < z + d - 0.04; v += 0.13) for (const u of [x - 0.08, x + w]) m.box(u, 0, v, 0.08, y, 0.05, trim)
}
/** Bare ground, with what the wind has drawn on it. */
function sand(m: Model, w: number, h: number, r: () => number, c = SAND) { m.box(1, -0.05, 1, w - 2, 0.05, h - 1.72, c); for (let i = 0; i < w * 6; i++) { const x = 1.1 + r() * (w - 2.5), z = 1.1 + r() * (h - 2.9); m.box(x, 0, z, 0.1 + r() * 0.35, 0.004, 0.03 + r() * 0.03, lit(c, r() < 0.5 ? 0.9 : 1.06)) } }
/** The cloth against the sun along the wall behind, in scallops. */
function awning(m: Model, w: number, a: RGB, b: RGB, end = w - 1.3) { const x0 = 1.3, n = Math.round((end - x0) / 0.87), k = (end - x0) / n, sag = (u: number) => 2.42 - Math.sin(u * Math.PI) * 0.2; for (let i = 0; i < n; i++) { const c = i % 2 ? a : b, p = i / n, q = (i + 1) / n; m.quad([x0 + i * k, sag(p) - 0.16, 1.72], [x0 + (i + 1) * k, sag(q) - 0.16, 1.72], [x0 + (i + 1) * k, 2.62, 1.03], [x0 + i * k, 2.62, 1.03], c); m.tri([x0 + i * k, sag(p) - 0.16, 1.725], [x0 + (i + 0.5) * k, sag((p + q) / 2) - 0.38, 1.73], [x0 + (i + 1) * k, sag(q) - 0.16, 1.725], lit(c, 0.92)) } }
/** A shell of long ago, rolled up, on a face that looks south. */
export function ammonite(m: Model, x: number, y: number, z: number, k: number, c: RGB) { disc(m, x, y, z, k, lit(c, 0.7), undefined, 14); const p = (i: number): V3 => { const a = i * 0.62, q = k * 0.92 * (1 - i / 21); return [x + Math.cos(a) * q * 0.86, y + Math.sin(a) * q * 0.86, z + 0.02] }; for (let i = 0; i < 18; i++) { const f = 1 - i / 21; m.tube(p(i), p(i + 1), k * 0.24 * f, k * 0.22 * f, 5, lit(c, i % 2 ? 1.05 : 0.88)) } }
/** A jug that stands, so tall. */
export const jug = (m: Model, x: number, y: number, z: number, k: number, c: RGB) => { m.tube([x, y, z], [x, y + 0.5 * k, z], 0.2 * k, 0.32 * k, 9, c); m.tube([x, y + 0.5 * k, z], [x, y + 0.8 * k, z], 0.32 * k, 0.13 * k, 9, lit(c, 1.06)); m.tube([x, y + 0.8 * k, z], [x, y + k, z], 0.13 * k, 0.19 * k, 9, lit(c, 0.9)); m.tube([x, y + 0.4 * k, z], [x, y + 0.5 * k, z], 0.312 * k, 0.325 * k, 9, lit(c, 1.3)) }

/** The walls, by the look of a room. All stand at z 1 and face south. */
const WALLS: Record<string, (m: Model, w: number, top: number, r: () => number, a: RGB, b: RGB, counter: boolean) => void> = {
  // Blocks of clay, and the cloth; over the counter, a shelf of what came up last week.
  '': (m, w, _top, r, a, b, counter) => {
    for (let j = 0; j < 5; j++) for (let x = 1; x < w - 1.1; ) { const l = 0.5 + r() * 0.9, e = Math.min(w - 1, x + l); m.box(x, 0.1 + j * 0.5, 1, e - x - 0.03, 0.42 - r() * 0.12, 0.03, lit(mix(SAND, CLAY, 0.15 + j * 0.05 + r() * 0.12), 0.95)); x = e }
    awning(m, w, a, b)
    if (!counter) return
    m.box(4.2, 1.02, 1.03, 4.7, 0.06, 0.4, CRATE); for (const x of [4.35, 6.5, 8.65]) m.box(x, 0.8, 1.03, 0.08, 0.24, 0.3, lit(CRATE, 0.7))
    for (let i = 0; i < 10; i++) { const x = 4.45 + i * 0.46; if (i % 3 === 0) jug(m, x, 1.08, 1.22, 0.42 + r() * 0.12, some(r, [CLAY, hex('#8a5a3a'), hex('#d0a070')])); else if (i % 3 === 1) { const c = some(r, FRAMES); m.box(x - 0.13, 1.08, 1.12, 0.26, 0.36, 0.04, SHADE); m.box(x - 0.1, 1.11, 1.162, 0.2, 0.3, 0.004, c); m.box(x - 0.075, 1.25, 1.167, 0.15, 0.12, 0.004, mix(c, CREAM, 0.6)) } else { m.box(x - 0.12, 1.08, 1.1, 0.24, 0.13, 0.22, BONE); m.box(x - 0.14, 1.18, 1.08, 0.28, 0.15, 0.25, BONE); for (const s of [-1, 1]) m.box(x + s * 0.065 - 0.03, 1.22, 1.331, 0.06, 0.07, 0.004, INK) } }
  },
  // The cut through the ground, just as the spades left it, with everything that is still in it.
  strata: (m, w, top, r) => {
    const n = LAYERS.length, edge = (j: number, x: number) => (j <= 0 ? 0 : j >= n ? top : (j / n) * top + Math.sin(x * 0.7 + j * 1.9) * 0.09 + Math.sin(x * 1.9 + j) * 0.035), step = (w - 2) / Math.round((w - 2) / 0.55)
    for (let j = 0; j < n; j++) { const c = LAYERS[n - 1 - j]; for (let x = 1; x < w - 1.01; x += step) { const e = x + step; m.quad([x, edge(j, x), 1.004], [e, edge(j, e), 1.004], [e, edge(j + 1, e), 1.004], [x, edge(j + 1, x), 1.004], lit(c, 0.96 + r() * 0.07)) } for (let i = 0; i < w; i++) { const x = 1.1 + r() * (w - 2.4); m.box(x, edge(j, x) + 0.06 + r() * 0.2, 1.004, 0.06 + r() * 0.16, 0.035, 0.006, lit(c, r() < 0.5 ? 0.84 : 1.12)) } }
    // What is in it: cards by their corners, shells, and the odd bone.
    for (let i = 0, x = 1.4; x < w - 1.4; i++, x += 0.62 + r() * 0.4) { const y = 0.75 + ((i * 0.618) % 1) * 1.6, t = (r() - 0.5) * 1.3, k = i % 7
      if (k === 2) ammonite(m, x, y, 1.02, 0.17 + r() * 0.1, hex('#e6d2a8'))
      else if (k === 5) { const u = Math.cos(t) * 0.24, v = Math.sin(t) * 0.24; m.tube([x - u, y - v, 1.03], [x + u, y + v, 1.03], 0.035, 0.035, 6, BONE); for (const s of [-1, 1]) for (const o of [-1, 1]) m.tube([x + s * u, y + s * v, 1.0], [x + s * u * 1.12 - o * v * 0.2, y + s * v * 1.12 + o * u * 0.2, 1.07], 0.05, 0.05, 6, BONE) }
      else { const c = some(r, FRAMES), g = 0.8 + r() * 0.5, q = (u: number, v: number, o: number): V3 => [x + (u * Math.cos(t) - v * Math.sin(t)) * g, y + (u * Math.sin(t) + v * Math.cos(t)) * g, 1.018 + o], f = (u: number, v: number, p: number, o: number, l: RGB) => m.quad(q(-u, v, o), q(u, v, o), q(u, p, o), q(-u, p, o), l); f(0.12, -0.165, 0.165, 0, INK); f(0.105, -0.15, 0.15, 0.004, mix(c, SAND, 0.15)); f(0.08, 0, 0.125, 0.008, mix(c, CREAM, 0.62)); f(0.08, -0.12, -0.03, 0.008, CREAM) } }
    // Pegs with a string from one to the next, to say how old it all is.
    for (const y of [0.92, 1.86]) for (let x = 1.3; x < w - 1.6; x += 1.5) { m.tube([x, y, 1.05], [x + 1.5, y, 1.05], 0.008, 0.008, 3, CREAM); m.box(x - 0.02, y - 0.05, 1, 0.045, 0.09, 0.09, hex('#c8463a')) }
  },
  // White plaster, with a band of little tiles that are waves, and jugs in niches.
  spring: (m, w, _top, r, a, b, counter) => {
    m.box(1, 0, 1, w - 2, 2.7, 0.006, LIME); m.box(1, 0, 1, w - 2, 0.36, 0.035, lit(a, 0.8)); m.box(1, 0.36, 1, w - 2, 0.05, 0.06, CREAM)
    const blue = [lit(a, 0.9), lit(a, 1.18), LAPIS, hex('#e8c060'), CREAM]; for (let i = 0, x = 1.03; x < w - 1.12; i++, x += 0.133) for (let j = 0; j < 3; j++) { const wave = Math.sin(i * 0.8) * 1.2 + 1; m.box(x, 0.5 + j * 0.133, 1, 0.115, 0.115, 0.018, j < wave - 0.4 ? blue[i % 2] : j < wave + 0.6 ? blue[4] : blue[r() < 0.12 ? 3 : 2]) }
    for (let x = counter ? 4.5 : 2; x < (counter ? 9 : w - 1.5); x += 1.0) { arch(m, x, 1.08, 1.012, 0.62, 0.74, lit(LIME, 0.68)); m.box(x - 0.36, 1.03, 1, 0.72, 0.05, 0.14, CREAM); jug(m, x, 1.08, 1.1, 0.42 + r() * 0.1, some(r, [CLAY, a, hex('#d0a070')])) }
    // It leaves the last two tiles over the counter's room to what hangs there.
    awning(m, w, a, b, counter ? 9.6 : undefined)
  },
  // Canvas on poles, with a hem of points, and small lamps on a string.
  tent: (m, w, _top, r, a, b) => {
    const n = Math.round((w - 2) / 0.62), k = (w - 2) / n; for (let i = 0; i < n; i++) { const x = 1 + i * k, c = i % 4 === 1 ? a : lit(b, i % 2 ? 1 : 0.95); m.quad([x, 0, 1.004], [x + k, 0, 1.004], [x + k, 2.7, 1.004], [x, 2.7, 1.004], c); m.box(x - 0.012, 0, 1.004, 0.024, 2.7, 0.012, lit(c, 0.8)); const dip = 2.12 - (i % 2) * 0.1; m.quad([x, 2.36, 1.12], [x + k, 2.36, 1.12], [x + k, 2.7, 1.03], [x, 2.7, 1.03], i % 2 ? a : lit(b, 1.04)); m.tri([x, 2.36, 1.12], [x + k / 2, dip, 1.13], [x + k, 2.36, 1.12], i % 2 ? a : lit(b, 1.04)); m.box(x + k / 2 - 0.025, dip - 0.05, 1.105, 0.05, 0.06, 0.05, GOLD) }
    m.box(1, 0, 1, w - 2, 0.14, 0.05, lit(a, 0.7)); for (let x = 1.12; x < w - 1; x += (w - 2.24) / Math.max(1, Math.round((w - 2) / 4.2))) { m.tube([x, 0, 1.1], [x, 2.7, 1.1], 0.055, 0.045, 7, hex('#8a6240')); m.soft(x, 2.74, 1.1, 0.09, 0.09, 0.09, GOLD, () => 0.5) }
    for (let x = 1.7; x < w - 1.4; x += 1.1) { const y = 1.98 + Math.sin(x * 2.9) * 0.05, c = some(r, ['#ffd27a', '#ff9a6a', '#9ff0dc'].map(hex)); m.tube([x, y + 0.12, 1.16], [x, 2.36, 1.14], 0.007, 0.007, 3, SHADE); m.tube([x, y - 0.06, 1.16], [x, y + 0.04, 1.16], 0.035, 0.075, 6, c, 'glow'); m.tube([x, y + 0.04, 1.16], [x, y + 0.14, 1.16], 0.075, 0.02, 6, SHADE) }
  },
  // No wall at all, but the edge of the roof, and the whole of the flats behind it.
  sky: (m, w, _top, r, a, b) => {
    const strip = (y0: number, y1: number, c: RGB, z = 1.002) => m.quad([1, y0, z], [w - 1, y0, z], [w - 1, y1, z], [1, y1, z], c), hills = (foot: number, high: (x: number) => number, c: RGB, z: number) => { for (let x = 1; x < w - 1.01; x += 0.25) m.quad([x, foot, z], [x + 0.25, foot, z], [x + 0.25, high(x + 0.25), z], [x, high(x), z], c) }
    ;['#f6dca4', '#f3e2bc', '#cfe4dc', '#a6d6e0', '#84c4dc'].forEach((c, i) => strip(0.9 + i * 0.5, 0.9 + (i + 1) * 0.5 + 0.02, hex(c))); disc(m, w * 0.68, 2.3, 1.006, 0.24, hex('#fff2b8'), 'glow', 20); disc(m, w * 0.68, 2.3, 1.004, 0.38, hex('#fbeeb8'), undefined, 20)
    for (let i = 0; i < w / 3; i++) { const x = 1.6 + r() * (w - 4), y = 2.35 + r() * 0.6; for (const [o, l] of [[0, 0.9], [0.14, 0.55]]) m.box(x + o, y + o * 0.6, 1.006, l, 0.075, 0.004, hex('#fdf8ea')) }
    // Far mesas in stripes, the white of the salt, dunes, and somebody on their way here, slowly.
    for (const far of [1, 0]) for (let i = 0, x = far ? 1.2 : 1.9; x < w - 2.2; i++, x += far ? 1.5 + r() * 0.8 : 3.1 + r() * 1.8) {
      // The foot of each is a slope of what fell off it, and above that it goes straight up. Those behind are paler.
      const l = Math.min(w - 1.05 - x, far ? 1.3 + r() * 0.7 : 1.9 + r() * 0.8), t = far ? 0.55 + r() * 0.35 : 0.8 + r() * 0.5, z = far ? 1.008 : 1.0105, edge = [[0, 0], [0.3, 0.38], [0.33, 0.6], [0.4, 0.64], [0.43, 0.84], [0.46, 1]]
      for (let j = 0; j < 5; j++) { const [s, y] = edge[j], [S, Y] = edge[j + 1], c = ['#d69a72', '#bf7658', '#dba47c', '#b0664e', '#c98662'].map(hex)[j]; m.quad([x + s, 1.06 + y * t, z], [x + l - s, 1.06 + y * t, z], [x + l - S, 1.06 + Y * t, z], [x + S, 1.06 + Y * t, z], far ? mix(c, hex('#efd8c0'), 0.55) : c) }
    }
    strip(0.98, 1.12, hex('#f7f1e4'), 1.013); hills(0.5, x => 1.0 + Math.sin(x * 0.9) * 0.07 + Math.sin(x * 2.3) * 0.02, hex('#ecd29a'), 1.016); hills(0.5, x => 0.9 + Math.sin(x * 0.7 + 2) * 0.09, hex('#dcb878'), 1.019)
    for (let i = 0; i < 4; i++) { const x = w * 0.32 + i * 0.24, y = 1.04 + Math.sin(x * 0.9) * 0.05, c = hex('#7a4a38'); m.box(x - 0.05, y + 0.04, 1.021, 0.1, 0.04, 0.003, c); m.box(x - 0.02, y + 0.08, 1.021, 0.04, 0.03, 0.003, i % 2 ? a : c); for (const s of [-0.045, 0.03]) m.box(x + s, y, 1.021, 0.012, 0.05, 0.003, c); m.box(x + 0.05, y + 0.06, 1.021, 0.012, 0.05, 0.003, c); m.box(x + 0.05, y + 0.1, 1.021, 0.04, 0.02, 0.003, c) }
    // The parapet, and flags on a line from one post to the next.
    m.box(1, 0, 1, w - 2, 0.62, 0.1, mix(SAND, CLAY, 0.3)); for (let x = 1; x < w - 1.2; x += 0.66) m.box(x + 0.06, 0.62, 1, 0.42, 0.18, 0.1, mix(SAND, CLAY, 0.24)); m.box(1, 0.56, 1, w - 2, 0.06, 0.13, lit(SAND, 0.92))
    const bays = Math.max(1, Math.round((w - 2) / 4.3)), k = (w - 2.3) / bays; for (let i = 0; i <= bays; i++) { m.tube([1.15 + i * k, 0, 1.16], [1.15 + i * k, 3.36, 1.16], 0.09, 0.07, 8, BONE); m.tube([1.15 + i * k, 3.36, 1.16], [1.15 + i * k, 3.5, 1.16], 0.13, 0.1, 8, lit(BONE, 0.93)) }
    for (let i = 0; i < bays; i++) for (let j = 0; j < 10; j++) { const at = (u: number): V3 => [1.15 + (i + u / 10) * k, 3.24 - Math.sin((u / 10) * Math.PI) * 0.34, 1.2], p = at(j), q = at(j + 1); m.tube(p, q, 0.012, 0.012, 3, SHADE); m.tri([p[0] + 0.03, p[1], 1.21], [(p[0] + q[0]) / 2, (p[1] + q[1]) / 2 - 0.3, 1.22], [q[0] - 0.03, q[1], 1.21], [a, b, hex('#e0a040')][j % 3]) }
  },
  // The painted wall of somebody who was buried with a deck: they walk along it with cards in their hands, and not all of them are people.
  tomb: (m, w, _top, r, a) => {
    const RED = hex('#b8503a'), HOLD = hex('#e8b84a'), z = 1.006; m.box(1, 0, 1, w - 2, 2.7, 0.004, hex('#e6cf9e')); m.quad([1, 0.86, z], [w - 1, 0.86, z], [w - 1, 2.12, z], [1, 2.12, z], LAPIS)
    for (const y of [0.78, 2.12]) { m.box(1, y, 1, w - 2, 0.09, 0.02, HOLD); for (let x = 1.05; x < w - 1.2; x += 0.2) m.box(x, y + 0.02, 1.02, 0.1, 0.05, 0.004, (x * 5) % 2 < 1 ? RED : a) } for (let x = 1; x < w - 1.1; x += 0.3) { m.tri([x, 2.24, z], [x + 0.3, 2.24, z], [x + 0.15, 2.5, z], Math.round((x - 1) / 0.3) % 2 ? RED : a); m.tri([x, 0.72, z], [x + 0.15, 0.46, z], [x + 0.3, 0.72, z], Math.round((x - 1) / 0.3) % 2 ? a : RED) }
    m.box(1, 0, 1, w - 2, 0.3, 0.05, lit(CLAY, 0.8)); for (let i = 0; i < w * 4; i++) { const x = 1.1 + r() * (w - 2.3); m.box(x, 1.94 + r() * 0.14, z + 0.002, 0.025, 0.025, 0.003, HOLD) }
    for (let i = 0, x = 1.45; x < w - 1.3; i++, x += 0.62) { const y = 0.9, skin = [hex('#c87850'), hex('#e0a878'), hex('#8a5038')][i % 3], q = (u: number, v: number, l: number, h: number, c: RGB, o = 0.004) => m.box(x + u, y + v, z, l, h, o, c)
      q(-0.07, 0, 0.055, 0.3, skin); q(0.05, 0, 0.055, 0.3, skin); q(-0.09, 0, 0.11, 0.035, skin); q(0.04, 0, 0.11, 0.035, skin); m.quad([x - 0.12, y + 0.24, z + 0.006], [x + 0.14, y + 0.24, z + 0.006], [x + 0.06, y + 0.48, z + 0.006], [x - 0.07, y + 0.48, z + 0.006], CREAM); m.quad([x - 0.06, y + 0.46, z + 0.005], [x + 0.06, y + 0.46, z + 0.005], [x + 0.11, y + 0.72, z + 0.005], [x - 0.11, y + 0.72, z + 0.005], skin); q(-0.09, 0.66, 0.19, 0.06, HOLD, 0.009)
      q(0.08, 0.62, 0.17, 0.045, skin, 0.007); q(0.21, 0.6, 0.12, 0.17, FRAMES[i % 5], 0.01); q(0.23, 0.68, 0.08, 0.06, CREAM, 0.012)
      const beast = i % 4; if (beast === 1) { disc(m, x + 0.01, y + 0.81, z + 0.008, 0.095, hex('#6aa850'), undefined, 10); disc(m, x + 0.05, y + 0.9, z + 0.009, 0.04, hex('#8ac868'), undefined, 8); q(0.045, 0.89, 0.02, 0.02, INK, 0.012) } else if (beast === 3) { disc(m, x, y + 0.84, z + 0.008, 0.075, hex('#c8955a'), undefined, 9); q(0.02, 0.77, 0.15, 0.08, hex('#d8a86a'), 0.009); q(0.03, 0.85, 0.02, 0.02, INK, 0.012) } else { disc(m, x + 0.01, y + 0.82, z + 0.008, 0.075, skin, undefined, 10); q(-0.1, 0.72, 0.09, 0.2, INK, 0.007); q(-0.09, 0.87, 0.17, 0.05, i % 8 === 4 ? RED : HOLD, 0.01); q(0.04, 0.82, 0.02, 0.02, INK, 0.012) } }
    for (const x of [1.14, w - 1.14]) { m.tube([x, 0, 1.12], [x, 2.3, 1.12], 0.16, 0.13, 10, hex('#e0c48c')); m.tube([x, 2.3, 1.12], [x, 2.6, 1.12], 0.13, 0.26, 10, a); for (const y of [0.3, 1.2, 2.1]) m.tube([x, y, 1.12], [x, y + 0.09, 1.12], 0.17, 0.17, 10, RED) }
  },
}
const FLOORS: Record<string, (m: Model, a: { w: number; h: number; name: string; counter: boolean; door?: number }, r: () => number, c: RGB, d: RGB) => void> = {
  '': (m, { w, h, door, counter }, r, c, d) => { sand(m, w, h, r); if (!counter) carpet(m, 1.5, 2.6, w - 3.1, 3, c, d); else for (let i = 0; i < 26; i++) { const x = 1.3 + r() * (w - 2.7), z = 4.4 + r() * (h - 6.3), c = r(); if (c < 0.5) m.box(x, 0, z, 0.07 + r() * 0.08, 0.04 + r() * 0.03, 0.06 + r() * 0.06, lit(CLAY, 0.8 + r() * 0.5)); else m.box(x, 0, z, 0.16, 0.012, 0.035, BONE) } if (door !== undefined) for (let i = 0; i < 14; i++) { const z = h - 1.6 - i * 0.24; if (z < 7.6) break; for (const s of [-1, 1]) m.box(door + 0.5 + s * 0.07 + Math.sin(i) * 0.06, 0.002, z + (s < 0 ? 0.12 : 0), 0.07, 0.006, 0.1, lit(SAND, 0.78)) } },
  // Planks over the worst of it, and a carpet where one sits.
  strata: (m, { w, h, name }, r, c, d) => { sand(m, w, h, r, mix(SAND, CLAY, 0.16)); const P = hex('#a87e50'); if (name === 'trench') { for (let z = 1.9, i = 0; z < h - 1.2; z += 0.34, i++) m.box(1.7 + r() * 0.1, 0, z, 4.75 - r() * 0.12, 0.025, 0.29, lit(P, 0.88 + r() * 0.24)); carpet(m, 2.0, h - 5.3, 4.05, 3.6, c, d, 0.035) } else if (name === 'sandbox' || name === 'nursery') carpet(m, 1.35, 3.2, 4.7, h > 9 ? 3.3 : 2.9, c, d); else for (let x = 1.3; x < w - 1.5; x += 0.36) m.box(x, 0, 3.05 + r() * 0.04, 0.31, 0.022, 0.86, lit(P, 0.88 + r() * 0.24)); if (name === 'sieve') carpet(m, 1.5, 6, 5.1, 2.9, c, d); if (name === 'gallery') for (let x = 1.4; x + 3.8 < w - 0.8; x += 5.6) carpet(m, x + 0.2, 4.1, 3.7, 1.25, x > 8 ? d : c, x > 8 ? c : d) },
  spring: (m, { w, h }, r, c, d) => { const k = 0.5, nx = Math.round((w - 2) / k), nz = Math.round((h - 1.72) / k), a = (w - 2) / nx, b = (h - 1.72) / nz; for (let j = 0; j < nz; j++) for (let i = 0; i < nx; i++) { const e = Math.min(i, j, nx - 1 - i, nz - 1 - j); m.box(1 + i * a, -0.05, 1 + j * b, a - 0.02, 0.05, b - 0.02, e === 1 ? lit((i + j) % 2 ? c : d, 0.95) : lit(mix(LIME, SAND, 0.25 + r() * 0.5), 0.93 + r() * 0.07)) } },
  tent: (m, { w, h, name }, r, c, d) => { sand(m, w, h, r); const all: [RGB, RGB][] = [[c, d], [hex('#9a4a3a'), hex('#e8c88a')], [hex('#4a5a86'), hex('#e0c8a0')], [hex('#7a6a3a'), hex('#f0dca8')]]; if (h < 9.5) { let i = 0; for (let x = 1.2; x < w - 2.4; x += 3.05 + r() * 0.2, i++) { const l = Math.min(3.25, w - 1.15 - x); carpet(m, x, 1.6 + (i % 2) * 0.16, l, 2.2, ...all[(i * 2 + 1) % 4], 0.006 + (i % 2) * 0.012); carpet(m, x + 0.1, 3.9 - (i % 2) * 0.12, l, 2.4, ...all[(i * 2) % 4], 0.018 + (i % 2) * 0.012) } } else { carpet(m, 1.4, 1.75, w - 3.1, 2.5, ...all[1]); carpet(m, name === 'spine' ? 1.75 : 1.5, 4.3, name === 'spine' ? 4.6 : w - 3.2, h - 6.1, ...all[0], 0.018) } },
  sky: (m, { w, h }, r, c, d) => { const k = 0.62, nx = Math.round((w - 2) / k), nz = Math.round((h - 1.72) / k), a = (w - 2) / nx, b = (h - 1.72) / nz; for (let j = 0; j < nz; j++) for (let i = 0; i < nx; i++) m.box(1 + i * a, -0.05, 1 + j * b, a - 0.025, 0.05, b - 0.025, lit(mix(hex('#cf8f66'), SAND, 0.25 + r() * 0.35), 0.95 + ((i + j) % 2) * 0.06)); for (const [x, l] of [[2.05, 3.9], [7.6, 3.8], [14.8, 7]]) if (x + l < w) carpet(m, x, 3.05, l, 2.4, x > 6 && x < 14 ? hex('#4a5a86') : c, d) },
  tomb: (m, { w, h }, r, c) => { const nx = Math.round((w - 2) / 0.9), nz = Math.round((h - 1.72) / 0.72), a = (w - 2) / nx, b = (h - 1.72) / nz; for (let j = 0; j < nz; j++) for (let i = 0; i < nx; i++) m.box(1 + i * a, -0.05, 1 + j * b, a - 0.025, 0.05, b - 0.025, lit(mix(hex('#b89a6c'), hex('#8a7a68'), r() * 0.6), 0.95 + r() * 0.1)); m.box(3, 0, 2.2, w - 6, 0.01, h - 3.4, hex('#e8b84a')); m.box(3.07, 0.01, 2.27, w - 6.14, 0.004, h - 3.54, c); for (let z = 2.5; z < h - 1.6; z += 0.5) m.tri([w / 2 - 0.2, 0.017, z], [w / 2, 0.017, z + 0.3], [w / 2 + 0.2, 0.017, z], hex('#e8b84a')) },
}

export const digManner = (seed: number): Manner => {
  const [a, b] = cloths(seed)
  return {
    wall: mix(SAND, CLAY, 0.22), cap: lit(SAND, 0.8), stone: SAND, lamp: hex('#c8fff0'), mat: [a, b], step: lit(BONE, 0.82), runner: a, top: 2.7, low: 0.4, ground: { seed: 6, skin: 'plain' },
    floor(m, o) { FLOORS[o.look](m, o, rng(seed + 41 + o.w), a, b) },
    back(m, { w, top, open, look, counter }) {
      const r = rng(seed + 41 + w), view = look === 'sky'; m.box(0, 0, 0.66, w, view ? 3.4 : top, 0.34, mix(SAND, CLAY, 0.28))
      if (open && !view) for (let i = 0; i < Math.round(w * 1.2); i++) { const x = 0.95 + i * 0.83; if (x > w - 0.8) break; m.tube([x, top + 0.12, 0.8], [x + 0.6, top + 0.12, 0.8], 0.2, 0.2, 8, BONE); m.tube([x + 0.3, top + 0.2, 0.8], [x + 0.18, top + 0.62, 0.7], 0.12, 0.03, 5, BONE); m.tube([x + 0.6, top + 0.12, 0.8], [x + 0.84, top + 0.12, 0.8], 0.25, 0.25, 8, lit(BONE, 0.93)) }
      WALLS[look](m, w, top, r, a, b, counter)
    },
    about(m, w, _h, _seed, upper) {
      for (let i = 0; i < (upper ? 2 : 4); i++) { const z = 1.35 + i * 1.35, y = 2.7 + 0.35 - i * 0.28; for (const s of [-1, 1]) { const x = s < 0 ? 1.05 : w - 1.05; bone(m, [[x, 0, z], [x + s * 0.12, y * 0.55, z], [x - s * 0.3, y * 0.95, z - 0.05], [x - s * 1.05, y * 1.12, z - 0.15]], 0.17, 0.82) } }
    },
  }
}

/** A camel's head and as much of its neck as comes in by the window. */
export function camelModel(): Model {
  const m = new Model(), c = hex('#c8955a'), r = () => 0.5; m.tube([0, -0.5, -0.5], [0, 0.05, 0.05], 0.3, 0.22, 10, c); m.soft(0, 0.22, 0.2, 0.25, 0.25, 0.32, c, r); m.soft(0, 0.12, 0.5, 0.2, 0.17, 0.24, lit(c, 1.12), r); m.soft(0, 0.46, 0.08, 0.2, 0.12, 0.2, hex('#8a5a30'), r)
  for (const s of [-1, 1]) { m.soft(s * 0.2, 0.36, 0.3, 0.09, 0.09, 0.08, BONE, r); m.box(s * 0.215 - 0.035, 0.32, 0.36, 0.07, 0.07, 0.03, INK); m.box(s * 0.2 - 0.1, 0.4, 0.33, 0.2, 0.05, 0.08, lit(c, 0.8)); m.soft(s * 0.28, 0.44, 0.02, 0.07, 0.1, 0.05, c, r); m.box(s * 0.08 - 0.02, 0.18, 0.72, 0.045, 0.03, 0.02, INK) }
  return m
}
export function jawModel(): Model { const m = new Model(), c = hex('#c8955a'); m.soft(0, 0, 0.45, 0.17, 0.09, 0.22, lit(c, 1.02), () => 0.5); card(m, 0.12, 0.05, 0.62, FRAMES[4], true, 1.4); return m }
/** A ring on the water; and a dragonfly that looks east, and its wings, which beat. */
export function ringModel(): Model { const m = new Model(), c = hex('#c8f4ec'); for (let i = 0; i < 28; i++) { const p = (j: number, k: number): V3 => { const a = (j / 28) * Math.PI * 2; return [Math.cos(a) * k, 0, Math.sin(a) * k] }; m.quad(p(i, 0.95), p(i + 1, 0.95), p(i + 1, 1), p(i, 1), c); m.quad(p(i + 1, 0.95), p(i, 0.95), p(i, 1), p(i + 1, 1), c) } return m }
export function flyModel(): Model { const m = new Model(); m.tube([-0.24, 0, 0], [0.04, 0, 0], 0.012, 0.018, 5, hex('#3f9ad0')); m.tube([0.0, 0, 0], [0.1, 0, 0], 0.032, 0.028, 6, hex('#2f6a9a')); m.box(0.09, -0.025, -0.035, 0.05, 0.05, 0.07, hex('#e0503a')); return m }
export function wingsModel(): Model { const m = new Model(), c = hex('#e8fbff'); for (const s of [-1, 1]) for (const x of [0.0, 0.07]) { const a: V3 = [x, 0.01, 0], b: V3 = [x - 0.05, 0.07, s * 0.2], d: V3 = [x + 0.05, 0.07, s * 0.22]; m.tri(a, b, d, c); m.tri(b, a, d, c) } return m }
/** A little of the roof, on its way to the floor. */
export const grain = (k: number): Model => { const m = new Model(); m.box(-k, 0, -k, k * 2, k * 4, k * 2, hex('#f6e4ae')); return m }

export const DIG: PieceArt[] = [
  { piece: 'dig counter', model: (_, seed) => {
    const m = new Model(), r = rng(seed + 5), [a, b] = cloths(seed), k = 2.3
    // Three crates, still with their labels, and a thigh across them.
    for (let i = 0; i < 3; i++) { const x = -k + 0.02 + i * 1.54; m.box(x, 0, -0.38, 1.5, 0.7, 0.76, CRATE); for (const y of [0.04, 0.28, 0.52]) m.box(x + 0.02, y, 0.38, 1.46, 0.18, 0.02, lit(CRATE, 0.9 + r() * 0.2)); for (const u of [0, 1.38]) m.box(x + u, 0, 0.39, 0.12, 0.7, 0.03, lit(CRATE, 0.75)); const t = ['THIS WAY UP', 'BONES?', 'NOT BONES'][i], g = 0.017; m.box(x + 0.75 - long(t, g) / 2 - 0.04, 0.28, 0.405, long(t, g) + 0.08, 0.19, 0.01, CREAM); letters(m, t, x + 0.75 - long(t, g) / 2, 0.315, 0.42, g, INK) }
    m.box(-k - 0.08, 0.7, -0.44, k * 2 + 0.16, 0.08, 0.9, lit(CRATE, 1.12)); m.box(-0.7, 0.78, -0.42, 1.4, 0.012, 0.88, a); m.box(-0.7, 0.785, 0.2, 1.4, 0.012, 0.08, b); for (let i = 0; i < 4; i++) card(m, -0.45 + i * 0.3, 0.8, 0.12 - (i % 2) * 0.16, FRAMES[(i + seed) % 5], i === 1)
    m.tube([-2.0, 0.9, 0.05], [-1.05, 0.9, 0.05], 0.09, 0.09, 8, BONE); for (const x of [-2.02, -1.03]) for (const z of [-0.07, 0.17]) m.soft(x, 0.92, z, 0.13, 0.12, 0.12, BONE, r); disc(m, 1.25, 0.79, 0.1, 0.22, GOLD, undefined, 14, 0.22); m.tube([1.25, 0.79, 0.1], [1.25, 0.82, 0.1], 0.16, 0.16, 14, hex('#cdeef0')); m.tube([1.44, 0.82, 0.2], [1.72, 0.82, 0.36], 0.035, 0.035, 6, SHADE); m.tube([1.9, 0.78, -0.1], [1.9, 1.06, -0.1], 0.13, 0.17, 9, CLAY); for (let i = 0; i < 5; i++) m.tube([1.9, 1, -0.1], [1.9 + (i - 2) * 0.09, 1.42 - Math.abs(i - 2) * 0.04, -0.1 + (i % 2) * 0.06], 0.018, i % 2 ? 0.05 : 0.02, 5, i % 2 ? CREAM : SHADE)
    return m } },
  { piece: 'dig pit', model: (_, seed) => {
    const m = new Model(), r = rng(seed + 9), W = 1.45, D = 0.98, F = hex('#c9b48a'); void F
    // A hole one looks down into, squared off with string; and in it a card that was large when cards were.
    m.box(-W, 0.004, -D, W * 2, 0.01, D * 2, hex('#a88a5a')); for (const [x, z, w, d] of [[-W - 0.2, -D - 0.2, W * 2 + 0.4, 0.24], [-W - 0.2, D - 0.04, W * 2 + 0.4, 0.24], [-W - 0.2, -D, 0.24, D * 2], [W - 0.04, -D, 0.24, D * 2]]) m.box(x, 0, z, w, 0.17, d, lit(SAND, 0.95)); for (let i = 0; i < 24; i++) { const s = i % 4, u = r() * 2 - 1; m.soft(s < 2 ? u * W : (s === 2 ? -1 : 1) * (W + 0.1), 0.16, s < 2 ? (s ? 1 : -1) * (D + 0.1) : u * D, 0.16, 0.09, 0.14, lit(SAND, 0.9 + r() * 0.15), r) }
    const at = (u: number, v: number, o = 0): V3 => [u * 0.92 - v * 0.3 + 0.05, 0.12 + v * 0.62 + o, 0.62 - v * 1.35 + u * 0.18 + o * 0.45], q = (u0: number, v0: number, u1: number, v1: number, c: RGB, o: number) => m.quad(at(u0, v0, o), at(u1, v0, o), at(u1, v1, o), at(u0, v1, o), c)
    q(-1, 0, 1, 1, hex('#8a7a5a'), 0); q(-0.92, 0.04, 0.92, 0.96, hex('#e0cfa0'), 0.02); q(-0.78, 0.42, 0.78, 0.86, hex('#b89a68'), 0.035); q(-0.78, 0.09, 0.78, 0.36, BONE, 0.035); q(-0.78, 0.89, 0.4, 0.94, SHADE, 0.035); for (let i = 0; i < 3; i++) q(-0.7, 0.29 - i * 0.07, 0.55 - i * 0.2, 0.31 - i * 0.07, SHADE, 0.05)
    // Its picture, which used to be somebody.
    { const o = 0.09, s = at(-0.1, 0.64, o); m.soft(s[0], s[1], s[2], 0.24, 0.17, 0.2, BONE, r); for (const e of [-0.09, 0.09]) m.soft(s[0] + e, s[1] + 0.05, s[2] + 0.16, 0.05, 0.05, 0.04, INK, r); for (let i = 0; i < 6; i++) { const a = at(0.16 + i * 0.09, 0.68 - i * 0.02, 0.07), b = at(0.2 + i * 0.09, 0.5, 0.05); m.tube(a, b, 0.03, 0.015, 5, BONE); m.soft(...a, 0.045, 0.04, 0.045, BONE, r) } bone(m, [at(-0.32, 0.72, 0.07), at(-0.62, 0.8, 0.09), at(-0.5, 0.52, 0.06)], 0.035) }
    for (const s of [-1, 1]) for (const e of [-1, 1]) { m.box(s * (W + 0.06) - 0.03, 0, e * (D + 0.06) - 0.03, 0.06, 0.46, 0.06, SHADE) } for (const e of [-1, 1]) { m.tube([-W - 0.06, 0.4, e * (D + 0.06)], [W + 0.06, 0.4, e * (D + 0.06)], 0.012, 0.012, 4, CREAM) } for (const s of [-1, 1]) m.tube([s * (W + 0.06), 0.4, -D - 0.06], [s * (W + 0.06), 0.4, D + 0.06], 0.012, 0.012, 4, CREAM)
    m.tube([1.15, 0.2, 0.8], [1.3, 0.24, 0.5], 0.03, 0.03, 5, SHADE); m.box(1.25, 0.18, 0.36, 0.13, 0.05, 0.16, CREAM); m.tube([-1.2, 0.17, 0.75], [-1.2, 0.42, 0.75], 0.15, 0.19, 9, hex('#8a9aa0'))
    return m } },
  { piece: 'dig pool', model: (_, seed) => {
    const m = new Model(), r = rng(seed + 3), [a] = cloths(seed); disc(m, 0, 0.02, 0, 1.45, hex('#3f9fa8'), undefined, 26, 0.98); disc(m, 0.1, 0.03, 0.1, 1.05, hex('#58c0c0'), undefined, 22, 0.62); for (let i = 0; i < 26; i++) { const t = (i / 26) * 6.283; m.soft(Math.cos(t) * 1.52, 0.06, Math.sin(t) * 1.03, 0.2, 0.13 + r() * 0.05, 0.17, lit(mix(SAND, CLAY, r() * 0.35), 0.95 + r() * 0.1), r, 0.2) }
    // The palm, on which packs grow, or have at any rate been hung.
    const p: V3[] = [[-0.5, 0, -0.35], [-0.42, 0.6, -0.36], [-0.2, 1.2, -0.38], [0.1, 1.75, -0.4], [0.42, 2.2, -0.4]]; for (let i = 1; i < 5; i++) { m.tube(p[i - 1], p[i], 0.19 - i * 0.02, 0.16 - i * 0.02, 8, i % 2 ? hex('#a8784a') : hex('#946840')); m.tube(p[i], [p[i][0] + 0.03, p[i][1] + 0.05, p[i][2]], 0.19 - i * 0.02, 0.15 - i * 0.02, 8, hex('#7a5434')) }
    for (let i = 0; i < 9; i++) { const t = (i / 9) * 6.283 + 0.2, c = Math.cos(t), s = Math.sin(t), P = (u: number, v: number): V3 => [0.42 + c * u - s * v, 2.24 + 0.3 * Math.sin(u * 2.2) - u * u * 0.38, -0.4 + s * u + c * v]; for (let j = 0; j < 4; j++) { const u = j * 0.32, q = u + 0.33, k = [0.06, 0.19, 0.17, 0.1, 0][j], K = [0.06, 0.19, 0.17, 0.1, 0][j + 1], g = lit(hex('#4f9a4a'), 0.85 + j * 0.08 + (i % 2) * 0.08); m.quad(P(u, k), P(u, -k), P(q, -K), P(q, K), g); m.quad(P(q, K), P(q, -K), P(u, -k), P(u, k), lit(g, 0.8)) } if (i % 2 === 0) { const h = P(0.55, 0); m.tube(h, [h[0], h[1] - 0.18, h[2]], 0.008, 0.008, 3, CREAM); const c = PACKS[i % PACKS.length]; m.box(h[0] - 0.09, h[1] - 0.45, h[2] - 0.025, 0.18, 0.28, 0.05, c); m.box(h[0] - 0.06, h[1] - 0.37, h[2] + 0.026, 0.12, 0.12, 0.005, mix(c, CREAM, 0.7)) } }
    // Whoever lives in it has a snorkel, and a parasol.
    m.soft(0.55, 0.1, 0.25, 0.3, 0.16, 0.24, hex('#7aa85a'), r); for (const s of [-1, 1]) { m.soft(0.55 + s * 0.13, 0.26, 0.32, 0.09, 0.09, 0.08, hex('#8aba68'), r); disc(m, 0.55 + s * 0.13, 0.27, 0.405, 0.045, INK, undefined, 8) } m.tube([0.86, 0.05, 0.2], [0.86, 0.5, 0.2], 0.03, 0.03, 6, hex('#e8a03a')); m.tube([0.86, 0.5, 0.2], [0.75, 0.58, 0.2], 0.03, 0.03, 6, hex('#e8a03a')); m.tube([-0.85, 0.05, 0.4], [-0.75, 0.85, 0.35], 0.018, 0.018, 4, CREAM); m.tube([-0.76, 0.75, 0.35], [-0.74, 0.95, 0.34], 0.42, 0.02, 10, a)
    return m } },
  { piece: 'dig window', model: () => { const m = new Model(); arch(m, 0, 0.5, 0.02, 1.2, 1.55, lit(CLAY, 0.8)); arch(m, 0, 0.58, 0.03, 1.0, 1.4, hex('#9fd4ec')); m.quad([-0.5, 0.58, 0.035], [0.5, 0.58, 0.035], [0.5, 0.95, 0.035], [-0.5, 0.85, 0.035], hex('#f0d890')); m.box(-0.7, 0.44, 0, 1.4, 0.1, 0.36, CRATE); m.box(-0.62, 0.02, 0.02, 1.24, 0.42, 0.24, CRATE); letters(m, 'PLEASE DO FEED', -long('PLEASE DO FEED', 0.016) / 2, 0.2, 0.275, 0.016, INK); return m } },
  { piece: 'dig shelf', model: (_, seed) => {
    const m = new Model(), r = rng(seed + 12), k = 1.2; for (const s of [-1, 1]) bone(m, [[s * k, 0, -0.05], [s * k * 1.04, 1, -0.05], [s * k, 1.95, -0.05]], 0.09, 0.95); for (const y of [0.45, 1.05, 1.62]) { m.box(-k, y, -0.22, k * 2, 0.06, 0.44, CRATE); if (y < 1) row(m, -k + 0.12, y + 0.06, -0.16, k * 2 - 0.24, r, undefined, 0.28, 0.4); else for (let i = 0; i < 6; i++) { const x = -k + 0.24 + i * 0.38; if ((i + (y > 1.5 ? 1 : 0)) % 2) { m.tube([x, y + 0.06, 0], [x, y + 0.34, 0], 0.11, 0.13, 8, some(r, [CLAY, hex('#8a5a3a'), hex('#d0a070')])); m.tube([x, y + 0.34, 0], [x, y + 0.42, 0], 0.07, 0.1, 8, CLAY) } else { m.soft(x, y + 0.17, 0, 0.12, 0.11, 0.13, BONE, r); for (const s of [-1, 1]) m.box(x + s * 0.05 - 0.02, y + 0.16, 0.11, 0.04, 0.05, 0.02, INK) } } }
    return m } },
  // A plank on two crates, with crates to sit on.
  { piece: 'dig plank', model: (_, seed) => { const m = new Model(), r = rng(seed + 21), [a, b] = cloths(seed); for (const s of [-1, 1]) { m.box(s * 0.52 - 0.24, 0, -0.34, 0.48, 0.56, 0.68, lit(CRATE, 0.86)); for (const y of [0.05, 0.3]) m.box(s * 0.52 - 0.21, y, 0.34, 0.42, 0.2, 0.015, lit(CRATE, 1.05)); m.box(s * 1.5 - 0.2, 0, -0.2, 0.4, 0.27, 0.4, lit(CRATE, 0.95)); m.box(s * 1.5 - 0.21, 0.27, -0.21, 0.42, 0.05, 0.42, s < 0 ? a : b) } m.box(-0.95, 0.56, -0.54, 1.9, 0.07, 1.08, hex('#a87848')); for (const z of [-0.18, 0.18]) m.box(-0.95, 0.631, z - 0.008, 1.9, 0.003, 0.016, hex('#7a5434')); m.box(-0.78, 0.634, -0.44, 1.56, 0.012, 0.88, a); m.box(-0.72, 0.64, -0.38, 1.44, 0.012, 0.76, lit(b, 0.92)); game(m, 0, 0.654, 0, r, true); return m } },
  // The long one: a table laid over the back of something with very many of them, two games at once. Two tiles by four.
  { piece: 'dig spine', model: (_, seed) => {
    const m = new Model(), r = rng(seed + 27), [a, b] = cloths(seed)
    for (let i = 0; i < 9; i++) { const z = -1.95 + i * 0.49; m.tube([0, 0.3, z - 0.17], [0, 0.3, z + 0.17], 0.26, 0.26, 9, lit(BONE, 0.93 + (i % 2) * 0.05)); if (i && i < 8) for (const s of [-1, 1]) { m.tube([s * 0.15, 0.4, z], [s * 0.74, 0.44, z], 0.085, 0.07, 6, BONE); m.tube([s * 0.74, 0.44, z], [s * 0.86, 0, z], 0.07, 0.035, 6, BONE) } }
    m.box(-0.78, 0.54, -1.9, 1.56, 0.08, 3.8, hex('#a87848')); for (const x of [-0.26, 0.26]) m.box(x - 0.008, 0.621, -1.9, 0.016, 0.003, 3.8, hex('#7a5434')); m.box(-0.2, 0.622, -1.95, 0.4, 0.012, 3.9, a); for (const s of [-1, 1]) m.quad(s > 0 ? [-0.2, 0.35, 1.955] : [0.2, 0.35, -1.955], s > 0 ? [0.2, 0.35, 1.955] : [-0.2, 0.35, -1.955], s > 0 ? [0.2, 0.632, 1.955] : [-0.2, 0.632, -1.955], s > 0 ? [-0.2, 0.632, 1.955] : [0.2, 0.632, -1.955], a)
    for (const z of [-0.95, 0.95]) { m.box(-0.7, 0.634, z - 0.47, 1.4, 0.012, 0.94, b); game(m, 0, 0.648, z, r, true); for (const s of [-1, 1]) m.soft(s * 1.4, 0.16, z, 0.3, 0.18, 0.28, s < 0 ? a : lit(b, 0.94), () => 0.5) }
    // Its skull keeps the far end, with a candle on it.
    m.soft(0, 0.62, -2.05, 0.24, 0.19, 0.24, BONE, () => 0.5); m.tube([0, 0.56, -1.9], [0, 0.6, -1.68], 0.17, 0.1, 8, BONE); for (const s of [-1, 1]) m.soft(s * 0.12, 0.66, -1.86, 0.06, 0.06, 0.04, INK, () => 0.5); m.tube([0, 0.8, -2.05], [0, 0.95, -2.05], 0.045, 0.04, 6, CREAM); m.box(-0.02, 0.96, -2.07, 0.04, 0.09, 0.04, hex('#ffd060'), 'glow'); m.tube([0, 0.634, 0], [0, 0.8, 0], 0.07, 0.09, 8, CLAY); for (let i = 0; i < 4; i++) m.tube([0, 0.78, 0], [(i - 1.5) * 0.06, 1.0, 0.03], 0.012, 0.02, 4, CREAM)
    return m } },
  { piece: 'dig table', model: (_, seed) => { const m = new Model(), r = rng(seed + 3), [a, b] = cloths(seed); m.tube([0, 0, 0], [0, 0.55, 0], 0.3, 0.24, 9, BONE); for (const s of [-1, 1]) m.soft(s * 0.2, 0.55, 0, 0.24, 0.12, 0.3, BONE, r); m.box(-0.88, 0.6, -0.56, 1.76, 0.09, 1.12, lit(CRATE, 1.1)); m.box(-0.8, 0.69, -0.5, 1.6, 0.01, 1, b); for (const s of [-1, 1]) m.box(s * 0.74 - 0.05, 0.692, -0.5, 0.1, 0.01, 1, a); game(m, 0, 0.702, 0, r, true); for (const s of [-1, 1]) { m.soft(s * 1.45, 0.16, 0, 0.32, 0.18, 0.3, s < 0 ? a : lit(b, 0.94), r); m.box(s * 1.45 - 0.02, 0.33, -0.02, 0.04, 0.02, 0.04, GOLD) } return m } },
]
