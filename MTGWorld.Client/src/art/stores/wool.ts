import { rng } from '../../world/rng.ts'
import { Model } from '../models.ts'
import type { PieceArt } from '../pieces/index.ts'
import { hex, lit, mix, type RGB } from '../pixels.ts'
import type { Manner } from './house.ts'
import { card, CREAM, disc, FRAMES, game, GOLD, INK, IRON, row, sign, some, tiles, type V3 } from './kit.ts'

// The store of the heath: a round-shouldered stone house where it is always just about to storm, full of wool. Everything in it has been knitted a cover, the cards among them.

const WOOD = hex('#8a6448'), DARK = hex('#4a3640'), STONE = hex('#a79ca8'), STRAW = hex('#c9a765'), FLEECE = hex('#f7f0e4'), FACE = hex('#6a5560')
/** The two wools a house has most of. */
const WOOLS: [RGB, RGB][] = [['#b0609c', '#f0c070'], ['#4f8f9c', '#f0e0c0'], ['#c8563f', '#f3d9c0'], ['#6f8a4a', '#e8c0d8'], ['#6a5aa8', '#a8d8c8']].map(([a, b]) => [hex(a), hex(b)])
export const wools = (seed: number) => WOOLS[seed % WOOLS.length]

/** A ball of it, with the thread wound every way, about the origin. */
export function yarn(m: Model, x: number, y: number, z: number, k: number, c: RGB, turns = 9) {
  m.soft(x, y, z, k * 0.96, k * 0.96, k * 0.96, lit(c, 0.86), () => 0.5)
  const r = rng(Math.round(k * 100) + turns)
  for (let j = 0; j < turns; j++) {
    const a = r() * 3.14, b = r() * 3.14, u: V3 = [Math.cos(a), Math.sin(a) * Math.cos(b), Math.sin(a) * Math.sin(b)], w: V3 = [-Math.sin(a), Math.cos(a) * Math.cos(b), Math.cos(a) * Math.sin(b)], n = 16, at = (i: number): V3 => { const t = (i / n) * 6.283, c = Math.cos(t) * k, s = Math.sin(t) * k; return [x + u[0] * c + w[0] * s, y + u[1] * c + w[1] * s, z + u[2] * c + w[2] * s] }
    for (let i = 0; i < n; i++) m.tube(at(i), at(i + 1), k * 0.075, k * 0.075, 4, lit(c, 0.98 + (j % 3) * 0.09))
  }
}

export const woolManner = (seed: number): Manner => {
  const [a, b] = wools(seed)
  return {
    wall: mix(STONE, CREAM, 0.22), cap: DARK, stone: STONE, lamp: hex('#ffd9a0'), mat: [a, b], step: lit(DARK, 1.5), runner: a, skin: 'brick', top: 2.6, low: 0.5, ground: { seed: 5, skin: 'brick' },
    floor(m, { w, h, counter }) {
      const mid = w / 2, deep = counter ? 6.6 : h / 2 + 0.6, k = counter ? 1 : 0.62
      tiles(m, w, h, 0.9, (_, __, r) => lit(mix(STONE, hex('#8a7a80'), r() * 0.6), 0.82 + r() * 0.16), 0.035)
      // One rug, made by somebody who didn’t know when to stop.
      for (let i = 0; i < 7; i++) disc(m, mid, 0.006 + i * 0.004, deep, (4.4 - i * 0.6) * k, [a, b, lit(a, 0.8), CREAM, a, b, lit(a, 0.8)][i], undefined, 40, (2.95 - i * 0.4) * k)
      for (let i = 0; i < 40; i++) { const t = (i / 40) * 6.283; m.box(mid + Math.cos(t) * 4.45 * k - 0.025, 0, deep + Math.sin(t) * 2.99 * k - 0.025, 0.05, 0.02, 0.05, b) }
    },
    back(m, { w, top }) {
      const r = rng(seed + 31 + w)
      m.box(0, 0, 0.66, w, top, 0.34, mix(STONE, CREAM, 0.3), 'brick'); m.box(1, 0, 1, w - 2, 0.42, 0.06, DARK)
      // Round windows, and what the weather is doing in them.
      for (const [i, x] of [1.9, w - 1.9].entries()) { disc(m, x, 1.62, 1.02, 0.56, DARK, undefined, 20); disc(m, x, 1.62, 1.03, 0.47, hex('#8a78b8'), 'glow', 20); for (let j = 0; j < 3; j++) m.box(x - 0.36 + j * 0.2, 1.72 + (j % 2) * 0.1, 1.04, 0.36, 0.1, 0.005, hex('#5f5488')); m.quad([x - 0.4, 1.36, 1.042], [x + 0.4, 1.36, 1.042], [x + 0.3, 1.5, 1.042], [x - 0.3, 1.46, 1.042], hex('#b0609c')); m.box(x - 0.02, 1.15, 1.045, 0.04, 0.94, 0.02, DARK); m.box(x - 0.47, 1.6, 1.045, 0.94, 0.04, 0.02, DARK); void i }
      // Beams, straw that comes in under them, and a line with the day's knitting.
      m.box(0.7, top, 0.6, w - 1.4, 0.16, 0.5, DARK); for (let x = 0.8; x < w - 0.8; x += 0.16) { const l = 0.12 + r() * 0.2; m.tri([x, top + 0.02, 1.12], [x + 0.17, top + 0.02, 1.12], [x + 0.08, top - l, 1.1], lit(STRAW, 0.8 + r() * 0.35)) } for (let x = 1.4; x < w; x += 2.05) m.box(x, 0.4, 1, 0.14, top - 0.4, 0.09, DARK)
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
