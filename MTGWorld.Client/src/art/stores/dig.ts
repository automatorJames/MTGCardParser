import { rng } from '../../world/rng.ts'
import { Model } from '../models.ts'
import type { PieceArt } from '../pieces/index.ts'
import { hex, lit, mix, type RGB } from '../pixels.ts'
import { arch, card, CREAM, disc, FRAMES, front, game, GOLD, INK, letters, long, PACKS, plot, row, sides, some, type V3 } from './kit.ts'

// The store of the flats: a dig that found cards and stopped looking for anything else. It is kept inside what they were digging up.

const SAND = hex('#e8d8b0'), BONE = hex('#f4ecd8'), CRATE = hex('#c09a68'), CLAY = hex('#b8744a'), SHADE = hex('#6a5040')
/** The cloth against the sun, and the clay. */
const CLOTHS: [RGB, RGB][] = [['#3f8f8c', '#f0e0b8'], ['#c8563a', '#f0d890'], ['#7a5aa0', '#f0d8c0'], ['#d09a3a', '#e8ecd8']].map(([a, b]) => [hex(a), hex(b)])
export const cloths = (seed: number) => CLOTHS[seed % CLOTHS.length]
const bone = (m: Model, p: V3[], k: number, thin = 0.8) => { for (let i = 1; i < p.length; i++) { m.tube(p[i - 1], p[i], k * thin ** (i - 1), k * thin ** i, 8, BONE); m.soft(...p[i], k * thin ** i * 1.08, k * thin ** i * 1.08, k * thin ** i * 1.08, BONE, () => 0.5) } }

export function digShell(_: number, w: number, h: number, seed: number): Model {
  const m = new Model(), r = rng(seed + 41), [a, b] = cloths(seed), top = 2.7
  plot(m, 6, w, h, SAND, 6, { skin: 'plain' })
  // Sand, with a way worn through it, and the marks of whoever goes about here at night.
  m.box(1, -0.05, 1, w - 2, 0.05, h - 1.72, SAND); for (let i = 0; i < 90; i++) { const x = 1.1 + r() * (w - 2.5), z = 1.1 + r() * (h - 2.9); m.box(x, 0, z, 0.1 + r() * 0.35, 0.004, 0.03 + r() * 0.03, lit(SAND, r() < 0.5 ? 0.9 : 1.06)) } for (let i = 0; i < 14; i++) { const z = h - 1.6 - i * 0.24; if (z < 8.2) break; for (const s of [-1, 1]) m.box(w / 2 + 1.1 + s * 0.07 + Math.sin(i) * 0.06, 0.002, z + (s < 0 ? 0.12 : 0), 0.07, 0.006, 0.1, lit(SAND, 0.78)) }
  m.box(0.75, 0, 0.66, w - 1.5, top, 0.34, mix(SAND, CLAY, 0.28)); for (let j = 0; j < 5; j++) for (let x = 1; x < w - 1.1; ) { const l = 0.5 + r() * 0.9, e = Math.min(w - 1, x + l); m.box(x, 0.1 + j * 0.5, 1, e - x - 0.03, 0.42 - r() * 0.12, 0.03, lit(mix(SAND, CLAY, 0.15 + j * 0.05 + r() * 0.12), 0.95)); x = e }
  sides(m, w, h, top, mix(SAND, CLAY, 0.22), lit(SAND, 0.8), { low: 0.4 }); front(m, w, h, SAND, CLAY, hex('#c8fff0'), [a, b])
  // Whose house it is: ribs up both walls to a backbone along the top, and between them cloth.
  for (let i = 0; i < 4; i++) { const z = 1.35 + i * 1.35, y = top + 0.35 - i * 0.28; for (const s of [-1, 1]) { const x = s < 0 ? 1.05 : w - 1.05; bone(m, [[x, 0, z], [x + s * 0.12, y * 0.55, z], [x - s * 0.3, y * 0.95, z - 0.05], [x - s * 1.05, y * 1.12, z - 0.15]], 0.17, 0.82) } }
  for (let i = 0; i < Math.round(w * 1.2); i++) { const x = 0.95 + i * 0.83; if (x > w - 0.8) break; m.tube([x, top + 0.12, 0.8], [x + 0.6, top + 0.12, 0.8], 0.2, 0.2, 8, BONE); m.tube([x + 0.3, top + 0.2, 0.8], [x + 0.18, top + 0.62, 0.7], 0.12, 0.03, 5, BONE); m.soft(x + 0.7, top + 0.12, 0.8, 0.14, 0.24, 0.24, lit(BONE, 0.93), () => 0.5) }
  const n = 12, x0 = 1.3, k = (w - 2.6) / n; for (let i = 0; i < n; i++) { const c = i % 2 ? a : b, sag = (u: number) => 2.42 - Math.sin(u * Math.PI) * 0.2, p = i / n, q = (i + 1) / n; m.quad([x0 + i * k, sag(p) - 0.16, 1.72], [x0 + (i + 1) * k, sag(q) - 0.16, 1.72], [x0 + (i + 1) * k, 2.62, 1.03], [x0 + i * k, 2.62, 1.03], c); m.tri([x0 + i * k, sag(p) - 0.16, 1.725], [x0 + (i + 0.5) * k, sag((p + q) / 2) - 0.38, 1.73], [x0 + (i + 1) * k, sag(q) - 0.16, 1.725], lit(c, 0.92)) }
  return m
}

/** A camel's head and as much of its neck as comes in by the window. */
export function camelModel(): Model {
  const m = new Model(), c = hex('#c8955a'), r = () => 0.5; m.tube([0, -0.5, -0.5], [0, 0.05, 0.05], 0.3, 0.22, 10, c); m.soft(0, 0.22, 0.2, 0.25, 0.25, 0.32, c, r); m.soft(0, 0.12, 0.5, 0.2, 0.17, 0.24, lit(c, 1.12), r); m.soft(0, 0.46, 0.08, 0.2, 0.12, 0.2, hex('#8a5a30'), r)
  for (const s of [-1, 1]) { m.soft(s * 0.2, 0.36, 0.3, 0.09, 0.09, 0.08, BONE, r); m.box(s * 0.215 - 0.035, 0.32, 0.36, 0.07, 0.07, 0.03, INK); m.box(s * 0.2 - 0.1, 0.4, 0.33, 0.2, 0.05, 0.08, lit(c, 0.8)); m.soft(s * 0.28, 0.44, 0.02, 0.07, 0.1, 0.05, c, r); m.box(s * 0.08 - 0.02, 0.18, 0.72, 0.045, 0.03, 0.02, INK) }
  return m
}
export function jawModel(): Model { const m = new Model(), c = hex('#c8955a'); m.soft(0, 0, 0.45, 0.17, 0.09, 0.22, lit(c, 1.02), () => 0.5); card(m, 0.12, 0.05, 0.62, FRAMES[4], true, 1.4); return m }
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
  { piece: 'dig table', model: (_, seed) => { const m = new Model(), r = rng(seed + 3), [a, b] = cloths(seed); m.tube([0, 0, 0], [0, 0.55, 0], 0.3, 0.24, 9, BONE); for (const s of [-1, 1]) m.soft(s * 0.2, 0.55, 0, 0.24, 0.12, 0.3, BONE, r); m.box(-0.88, 0.6, -0.56, 1.76, 0.09, 1.12, lit(CRATE, 1.1)); m.box(-0.8, 0.69, -0.5, 1.6, 0.01, 1, b); for (const s of [-1, 1]) m.box(s * 0.74 - 0.05, 0.692, -0.5, 0.1, 0.01, 1, a); game(m, 0, 0.702, 0, r, true); for (const s of [-1, 1]) { m.soft(s * 1.45, 0.16, 0, 0.32, 0.18, 0.3, s < 0 ? a : lit(b, 0.94), r); m.box(s * 1.45 - 0.02, 0.33, -0.02, 0.04, 0.02, 0.04, GOLD) } return m } },
]
