import { rng } from '../../world/rng.ts'
import { Model } from '../models.ts'
import type { PieceArt } from '../pieces/index.ts'
import { hex, lit, mix, type RGB } from '../pixels.ts'
import type { Manner } from './house.ts'
import { boards, card, CREAM, disc, FRAMES, game, INK, PACKS, row, sign, some, tiles, type V3 } from './kit.ts'

// The store of the works: a sorting office, where a machine puts every card that comes in where it belongs, and a small train brings the packs and never stops.

const BRICK = hex('#a8694a'), BRASS = hex('#d8a34a'), COPPER = hex('#b8703a'), STEEL = hex('#9aa4a4'), OIL = hex('#3f3a34'), WOOD = hex('#7a5638')
const PAINTS: RGB[] = ['#4f7a6a', '#8a3f34', '#4a5f8a', '#a8803a'].map(hex)
const paintOf = (seed: number) => PAINTS[seed % PAINTS.length]
/** How high the train runs, how far from the back, and where the wheels on the wall are: x as a share of the room, y, how large, how many teeth. */
export const RAIL = { y: 2.16, z: 1.34 }
export const WHEELS: [number, number, number, number][] = [[0.37, 1.2, 0.62, 14], [0.475, 0.98, 0.36, 8], [0.655, 1.2, 0.6, 14], [0.56, 1.4, 0.36, 8]]

/** A wheel with teeth, that faces south, about the origin. */
export function cogModel(k: number, teeth: number, c: RGB): Model {
  const m = new Model(), n = teeth * 2, at = (i: number, q: number, z: number): V3 => { const a = (i / n) * 6.283; return [Math.cos(a) * q, Math.sin(a) * q, z] }
  for (let i = 0; i < n; i++) { const o = i % 2 ? k * 1.16 : k, hole = k * 0.62; m.quad(at(i, hole, 0.05), at(i, o, 0.05), at(i + 1, o, 0.05), at(i + 1, hole, 0.05), lit(c, i % 2 ? 1.06 : 1)); m.quad(at(i, o, -0.05), at(i + 1, o, -0.05), at(i + 1, o, 0.05), at(i, o, 0.05), lit(c, 0.85)); m.quad(at(i + 1, hole, -0.05), at(i, hole, -0.05), at(i, hole, 0.05), at(i + 1, hole, 0.05), lit(c, 0.75)) }
  for (let i = 0; i < 5; i++) { const a = (i / 5) * 6.283; m.tube([0, 0, 0], [Math.cos(a) * k * 0.66, Math.sin(a) * k * 0.66, 0], k * 0.11, k * 0.08, 5, lit(c, 0.94)) } m.tube([0, 0, -0.04], [0, 0, 0.1], k * 0.2, k * 0.17, 10, OIL)
  return m
}

/** Pigeonholes over so much of a wall, with whatever is in them. */
function holes(m: Model, x0: number, x1: number, y0: number, y1: number, r: () => number, c: RGB) {
  const nx = Math.round((x1 - x0) / 0.33), ny = Math.round((y1 - y0) / 0.25), a = (x1 - x0) / nx, b = (y1 - y0) / ny
  m.quad([x0, y0, 1.015], [x1, y0, 1.015], [x1, y1, 1.015], [x0, y1, 1.015], lit(WOOD, 0.42)); for (let i = 0; i <= nx; i++) m.box(x0 + i * a - 0.016, y0, 1, 0.032, y1 - y0, 0.2, WOOD); for (let j = 0; j <= ny; j++) m.box(x0 - 0.016, y0 + j * b - 0.014, 1, x1 - x0 + 0.032, 0.028, 0.21, lit(WOOD, 1.18))
  for (let j = 0; j < ny; j++) for (let i = 0; i < nx; i++) {
    const x = x0 + i * a + 0.025, y = y0 + j * b + 0.014, q = r()
    if (q < 0.16) continue
    if (q < 0.7) { const h = b * (0.3 + r() * 0.5), n = 2 + Math.floor(r() * 2); for (let k = 0; k < n; k++) m.box(x + 0.03 + k * 0.08, y, 1.02, 0.055, h * (0.8 + r() * 0.3), 0.14, lit(some(r, [CREAM, CREAM, hex('#d8b47a'), hex('#e8c8c0'), hex('#c8d8e0')]), 0.92 + r() * 0.12)) } else if (q < 0.9) m.box(x + 0.03, y, 1.02, a - 0.12, b * 0.45, 0.15, lit(some(r, FRAMES), 0.95)); else m.box(x + 0.02, y, 1.02, a - 0.1, b * 0.62, 0.16, c)
  }
}
/** What the floor has painted on it about a machine, so that somebody may be told that they stood inside of it. */
const YELLOW = hex('#e8b83a')
function ring(m: Model, x: number, z: number) { for (let i = 0; i < 44; i++) { const t = (i / 44) * 6.283, q = ((i + 0.55) / 44) * 6.283, p = (a: number, k: number): V3 => [x + Math.cos(a) * k, 0.012, z + Math.sin(a) * k * 0.86]; m.quad(p(t, 2.1), p(t, 2.28), p(q, 2.28), p(q, 2.1), YELLOW); m.quad(p(q, 2.1), p(q, 2.28), p(t, 2.28), p(t, 2.1), YELLOW) } }
function dashes(m: Model, x0: number, z0: number, x1: number, z1: number) { for (const z of [z0, z1]) for (let x = x0; x < x1 - 0.2; x += 0.42) m.quad([x, 0.012, z + 0.09], [x + 0.24, 0.012, z + 0.09], [x + 0.34, 0.012, z - 0.09], [x + 0.1, 0.012, z - 0.09], YELLOW); for (const x of [x0 - 0.05, x1]) for (let z = z0; z < z1 - 0.1; z += 0.42) m.box(x, 0.002, z, 0.15, 0.01, 0.24, YELLOW) }

/** The middle of the windows of the dining car, which its booths stand at (odds/works.ts, VIEW). */
const PANES = [3, 6, 9]
/** Where the face of the clock is, upstairs, and how large. */
const FACE = { x: 7.5, y: 2.15, k: 1.62 }

export const cogManner = (seed: number): Manner => {
  const c = paintOf(seed), GREEN = lit(c, 0.8), RUG = [hex('#7a3a34'), hex('#3f5a6a'), hex('#6a4a2e'), hex('#4a5a3a')][seed % 4]
  const rug = (m: Model, x: number, z: number, w: number, d: number, q: RGB) => { m.box(x, 0.004, z, w, 0.014, d, lit(q, 0.8)); m.box(x + 0.12, 0.01, z + 0.12, w - 0.24, 0.014, d - 0.24, lit(q, 1.45)); m.box(x + 0.2, 0.014, z + 0.2, w - 0.4, 0.014, d - 0.4, q) }
  /** The usual wall: brick, with a painted foot and iron in it. */
  const plain = (m: Model, w: number, top: number, bare = false) => {
    m.box(0, 0, 0.66, w, top, 0.34, BRICK, 'brick'); m.box(1, 0, 1, w - 2, 0.6, 0.06, c); m.box(1, 0.6, 1, w - 2, 0.06, 0.09, BRASS); m.box(0.7, top, 0.6, w - 1.4, 0.16, 0.5, OIL)
    if (!bare) for (let x = 1.25; x < w - 1; x += 1.25) { m.box(x, 0.66, 1, 0.1, top - 0.66, 0.07, OIL); for (const y of [0.9, 1.6]) m.box(x + 0.02, y, 1.07, 0.06, 0.06, 0.02, BRASS) }
  }
  /** Wood to the hip and paper above, for rooms where one sits down. */
  const papered = (m: Model, w: number, top: number, paper: RGB) => {
    m.box(0, 0, 0.66, w, top, 0.34, paper); for (let x = 1.12; x < w - 1; x += 0.36) m.box(x, 0.9, 1, 0.09, top - 0.9, 0.012, lit(paper, 1.12)); m.box(1, 0, 1, w - 2, 0.86, 0.07, WOOD); for (let x = 1.12; x < w - 1.5; x += 0.7) m.box(x, 0.14, 1.07, 0.54, 0.58, 0.012, lit(WOOD, 0.82)); m.box(1, 0.86, 1, w - 2, 0.07, 0.11, BRASS); m.box(1, top - 0.14, 1, w - 2, 0.14, 0.09, lit(WOOD, 1.1)); m.box(0.7, top, 0.6, w - 1.4, 0.14, 0.5, OIL)
  }
  const pipe = (m: Model, line: V3[], k = 0.055, q: RGB = COPPER) => { for (let i = 1; i < line.length; i++) { m.tube(line[i - 1], line[i], k, k, 8, q); if (i < line.length - 1) m.soft(...line[i], k * 1.35, k * 1.35, k * 1.35, BRASS, () => 0.5) } }
  return {
    wall: BRICK, cap: OIL, stone: hex('#8f8a78'), lamp: hex('#ffc870'), mat: [OIL, c], step: lit(WOOD, 1.1), runner: c, skin: 'brick', top: 2.85, low: 0.5, ground: { seed: 8 },
    floor(m, { w, h, look, counter }) {
      const r = rng(seed + 61 + w)
      if (look === 'platform') {
        // Paving, and the line behind which one waits for a train that is a table.
        tiles(m, w, h, 0.8, (i, j, r) => lit((i * 2 + j) % 5 ? hex('#a8a294') : hex('#98a09a'), 0.9 + r() * 0.12), 0.025); for (let x = 1.05; x < w - 1.1; x += 0.3) m.box(x, 0, 3.55, 0.24, 0.012, 0.16, YELLOW); m.box(1, 0, 3.8, w - 2, 0.012, 0.09, CREAM); return
      }
      if (look === 'lounge') { boards(m, w, h, hex('#8a6444'), seed + 3, 0.33); rug(m, 1.7, 3.1, w - 3.6, 2.9, RUG); return }
      if (look === 'car') {
        boards(m, w, h, hex('#7a5036'), seed + 7, 0.3); rug(m, 1.15, 3.15, w - 2.3, 1.9, RUG); for (let x = 1.9; x < w - 1.6; x += 1.1) m.quad([x, 0.034, 4.1 + 0.42], [x + 0.3, 0.034, 4.1], [x, 0.034, 4.1 - 0.42], [x - 0.3, 0.034, 4.1], hex('#d8a85a')); return
      }
      if (look === 'signal') { boards(m, w, h, hex('#76644e'), seed + 5, 0.36); rug(m, 4.35, 2.5, 6.3, 3.95, lit(GREEN, 0.95)); return }
      if (look === 'letters') { boards(m, w, h, hex('#7c6248'), seed + 11, 0.36); for (let i = 0; i < 30; i++) { const x = 1.2 + r() * (w - 2.6), z = 2 + r() * (h - 3.4); m.box(x, 0.004 + i * 0.0006, z, 0.22, 0.006, 0.15, lit(some(r, [CREAM, hex('#d8b47a'), hex('#c8d8e0')]), 0.95)) } return }
      if (look === 'clock') {
        // A sunburst let into the boards, by which the light through the face can be told from the light of the lamps.
        boards(m, w, h, hex('#80623e'), seed + 13, 0.36); const x = FACE.x, z = 4.1; disc(m, x, 0.006, z, 1.9, BRASS, undefined, 30, 1.62); disc(m, x, 0.009, z, 1.8, hex('#5a4430'), undefined, 30, 1.53)
        for (let i = 0; i < 12; i++) { const a = (i / 12) * 6.283, p = (b: number, k: number): V3 => [x + Math.cos(a + b) * k, 0.013, z + Math.sin(a + b) * k * 0.85]; m.tri(p(0, 1.7), p(0.13, 0.5), p(-0.13, 0.5), i % 2 ? hex('#e8d8a8') : BRASS); m.tri(p(0, 1.7), p(-0.13, 0.5), p(0.13, 0.5), i % 2 ? hex('#e8d8a8') : BRASS) } return
      }
      tiles(m, w, h, 1, (i, j, r) => lit((i + j) % 2 ? hex('#8a8474') : hex('#9c9482'), 0.88 + r() * 0.16), 0.03); for (let i = 0; i < 26; i++) { const x = 1.2 + r() * (w - 2.6), z = 1.4 + r() * (h - 3.4); disc(m, x, 0.004, z, 0.05 + r() * 0.16, lit(OIL, 1.4), undefined, 8, 0.05 + r() * 0.1) }
      // Danger, or at least somebody with a lot of yellow paint, about the machine.
      if (look === 'post') ring(m, 4.4, 5.95); else if (counter) dashes(m, 2.75, 5.05, 10.35, 7.15)
    },
    back(m, { w, top, look, counter }) {
      const r = rng(seed * 3 + w)
      if (look === 'platform') {
        // Glazed tiles, as in a station, with a band of the shop's color; ribs that meet a beam; a poster or two of places by the sea.
        const T = hex('#e4dcc4'); m.box(0, 0, 0.66, w, top, 0.34, T, 'brick'); m.box(1, 0, 1, w - 2, 0.5, 0.05, GREEN, 'brick'); m.box(1, 0.5, 1, w - 2, 0.05, 0.07, OIL); m.box(1, 1.95, 1, w - 2, 0.16, 0.02, c); m.box(0.7, top, 0.6, w - 1.4, 0.16, 0.5, OIL); m.box(1, top - 0.18, 1, w - 2, 0.18, 0.2, OIL)
        for (const x of [1.0, 4.4, w - 1.1]) { m.box(x - 0.06, 0, 1, 0.12, top, 0.16, lit(OIL, 1.25)); m.quad([x - 0.05, top - 0.6, 1.16], [x + 0.05, top - 0.6, 1.16], [x + 0.05, top - 0.16, 1.55], [x - 0.05, top - 0.16, 1.55], OIL) }
        const p = w - 1.72; m.box(p - 0.36, 0.85, 1, 0.72, 0.98, 0.03, BRASS); m.box(p - 0.32, 0.89, 1.03, 0.64, 0.9, 0.006, hex('#8ac4d8')); m.box(p - 0.32, 0.89, 1.036, 0.64, 0.3, 0.004, hex('#3f7a9a')); m.quad([p - 0.32, 0.89, 1.045], [p + 0.32, 0.89, 1.045], [p + 0.32, 0.98, 1.045], [p - 0.32, 1.16, 1.045], hex('#e8cf8a')); disc(m, p + 0.14, 1.55, 1.04, 0.11, hex('#ffe08a'), undefined, 12); m.tri([p - 0.12, 1.19, 1.046], [p + 0.12, 1.19, 1.046], [p - 0.02, 1.5, 1.046], CREAM); return
      }
      if (look === 'lounge') {
        // The map of the line, on which one is always here.
        papered(m, w, top, mix(c, hex('#d8ceb0'), 0.55)); const x0 = 4.2, y0 = 1.25; m.box(x0, y0, 1.01, 2.5, 1.12, 0.04, WOOD); m.box(x0 + 0.05, y0 + 0.05, 1.05, 2.4, 1.02, 0.006, CREAM)
        for (const [q, line] of [['#c8442e', [[0.2, 0.3], [0.8, 0.3], [1.2, 0.7], [2.3, 0.7]]], ['#3f76c0', [[0.3, 0.9], [0.9, 0.9], [1.5, 0.3], [2.2, 0.3]]], ['#4a9a52', [[1.35, 0.95], [1.35, 0.2], [1.9, 0.16]]]] as [string, [number, number][]][]) for (let i = 1; i < line.length; i++) { const [[a, b], [d, e]] = [line[i - 1], line[i]]; m.tube([x0 + a, y0 + b, 1.062], [x0 + d, y0 + e, 1.062], 0.028, 0.028, 5, hex(q)); disc(m, x0 + a, y0 + b, 1.096, 0.05, INK, undefined, 9); disc(m, x0 + a, y0 + b, 1.1, 0.032, CREAM, undefined, 9) } disc(m, x0 + 1.35, y0 + 0.52, 1.102, 0.09, hex('#ff7a3a'), 'glow', 12)
        for (let i = 0; i < 4; i++) { const x = 1.3 + i * 0.62; m.box(x, 1.72, 1, 0.05, 0.05, 0.12, BRASS) } m.box(1.15, 1.7, 1, 2.15, 0.09, 0.03, WOOD); return
      }
      if (look === 'car') {
        // The side of a carriage, with real holes in it: behind them the sky, and between it and the wall whatever goes by.
        const lo = 0.94, hi = 2.04, k = 1.15, wall = hex('#8a5030'), panel = lit(wall, 0.82), edges = [0, ...PANES.flatMap(x => [x - k, x + k]), w]
        m.box(0, 0, 0.66, w, lo, 0.34, wall); m.box(0, hi, 0.66, w, top - hi, 0.34, c); for (let i = 0; i < edges.length; i += 2) m.box(edges[i], lo, 0.66, edges[i + 1] - edges[i], hi - lo, 0.34, wall)
        m.box(0.9, lo - 0.1, 0.2, 9.9, hi - lo + 0.2, 0.02, hex('#86aebe'), 'glow'); m.box(0.9, lo - 0.1, 0.36, 9.9, 0.3, 0.01, hex('#6c9450'), 'glow')
        for (const x of PANES) { for (const [a, b, d, e] of [[x - k - 0.06, lo - 0.06, k * 2 + 0.12, 0.07], [x - k - 0.06, hi, k * 2 + 0.12, 0.07], [x - k - 0.06, lo, 0.06, hi - lo], [x + k, lo, 0.06, hi - lo]]) m.box(a, b, 0.98, d, e, 0.07, BRASS); for (const s of [-1, 1]) { for (let i = 0; i < 4; i++) m.box(x + s * (k - 0.05 - i * 0.075) - 0.04, lo + 0.02 + i * 0.035, 1.02, 0.075, hi - lo - i * 0.035, 0.05, lit(RUG, 1.25 + (i % 2) * 0.25)) } m.box(x - k - 0.12, hi + 0.04, 1.02, k * 2 + 0.24, 0.05, 0.05, BRASS) }
        m.box(1, 0, 1, w - 2, 0.12, 0.05, OIL); for (let x = 1.1; x < w - 1.6; x += 0.78) m.box(x, 0.2, 1, 0.64, 0.56, 0.02, panel); m.box(1, 0.86, 1, w - 2, 0.05, 0.05, BRASS); m.box(1, top - 0.06, 0.62, w - 2, 0.12, 0.5, OIL)
        // The rack, with luggage that has been going round for years.
        for (const z of [1.1, 1.24, 1.38]) m.tube([1.1, 2.24, z], [10.5, 2.24, z], 0.016, 0.016, 5, BRASS); for (let x = 1.3; x < 10.6; x += 1.5) m.tube([x, 2.08, 1.0], [x, 2.24, 1.4], 0.02, 0.016, 5, BRASS)
        for (let x = 1.4; x < 10; x += 0.75 + r() * 0.7) { const a = 0.36 + r() * 0.26, b = 0.2 + r() * 0.16, q = some(r, [hex('#8a4a34'), hex('#4a6a7a'), hex('#a8803a'), hex('#5a6a4a'), hex('#d8b47a')]); m.box(x, 2.26, 1.08, a, b, 0.3, q); m.box(x + a * 0.2, 2.258, 1.075, 0.04, b + 0.006, 0.312, lit(q, 0.6)); m.box(x + a * 0.7, 2.258, 1.075, 0.04, b + 0.006, 0.312, lit(q, 0.6)) }
        return
      }
      if (look === 'signal') {
        // Glass from the shelf to the roof, and the yard outside in the dusk: roofs, chimneys and signals.
        const lo = 1.1, hi = 2.5, x1 = w - 1.2; m.box(0, 0, 0.66, w, top, 0.34, lit(WOOD, 0.95)); m.box(1, 0, 1, w - 2, 0.9, 0.05, c); for (let x = 1.1; x < w - 1.4; x += 0.3) m.box(x, 0.06, 1.05, 0.26, 0.78, 0.012, lit(c, 1.08)); m.box(1, 0.92, 1, w - 2, 0.06, 0.14, WOOD); m.box(0.7, top, 0.6, w - 1.4, 0.16, 0.5, OIL)
        const n = 7; for (let i = 0; i < n; i++) m.box(1.2, lo + (i * (hi - lo)) / n, 1.0, x1 - 1.2, (hi - lo) / n, 0.004, mix(hex('#f0a468'), hex('#39456e'), Math.min(1, i / (n - 2))), 'glow')
        for (let x = 1.25; x < x1 - 0.7;) { const a = 0.4 + r() * 0.5, b = 0.16 + r() * 0.36; m.box(x, lo, 1.005, a, b, 0.004, hex('#2c2c44'), 'glow'); if (r() < 0.55) { m.box(x + a * 0.3, lo + b, 1.005, 0.09, 0.3 + r() * 0.25, 0.004, hex('#2c2c44'), 'glow') } for (let i = 0; i < 2; i++) if (r() < 0.7) m.box(x + 0.08 + i * 0.18, lo + b * 0.4, 1.01, 0.05, 0.07, 0.003, hex('#ffd070'), 'glow'); x += a + 0.02 }
        for (const [u, q] of [[0.2, '#ff5a4a'], [0.46, '#8af0a0'], [0.78, '#ff5a4a']] as [number, string][]) { const x = 1.2 + u * (x1 - 1.2) + 0.1; m.box(x, lo, 1.012, 0.035, 0.92, 0.003, hex('#1c1c2c'), 'glow'); disc(m, x + 0.018, lo + 0.86, 1.017, 0.055, hex(q), 'glow', 10) } for (let i = 0; i < 16; i++) m.box(1.3 + r() * (x1 - 1.5), hi - 0.05 - r() * 0.5, 1.006, 0.02, 0.02, 0.002, hex('#fff6d0'), 'glow')
        for (let i = 0; i <= Math.round((x1 - 1.2) / 1.1); i++) m.box(1.2 + (i * (x1 - 1.2)) / Math.round((x1 - 1.2) / 1.1) - 0.03, lo, 1, 0.06, hi - lo, 0.07, CREAM); for (const y of [lo - 0.05, (lo + hi) / 2 + 0.12, hi]) m.box(1.15, y, 1, x1 - 1.1, 0.05, 0.075, CREAM); return
      }
      if (look === 'clock') {
        // The tower's gable, and in it the back of the face, with the evening coming through.
        const { x, y, k } = FACE; m.box(0, 0, 0.66, w, top, 0.34, BRICK, 'brick'); for (let i = 0; i < 5; i++) m.box(x - 2.35 + i * 0.3, top + i * 0.24, 0.66, 4.7 - i * 0.6, 0.24, 0.34, BRICK, 'brick'); for (let i = 0; i < 5; i++) for (const s of [-1, 1]) m.box(x + s * (2.35 - i * 0.3) - (s > 0 ? 0.3 : 0), top + (i + 1) * 0.24, 0.6, 0.3, 0.06, 0.5, OIL); m.box(x - 1.15, top + 1.2, 0.6, 2.3, 0.07, 0.5, OIL)
        for (const [a, b] of [[0.7, x - 2.35], [x + 2.35, w - 0.7]]) m.box(a, top, 0.6, b - a, 0.16, 0.5, OIL); m.box(1, 0, 1, w - 2, 0.6, 0.06, c); m.box(1, 0.6, 1, w - 2, 0.06, 0.09, BRASS); for (let u = 1.4; u < w - 1; u += 1.35) if (Math.abs(u - x) > k + 0.25) m.box(u, 0.66, 1, 0.12, top - 0.66, 0.12, WOOD)
        disc(m, x, y, 1.012, k + 0.16, OIL, undefined, 40); disc(m, x, y, 1.02, k + 0.1, BRASS, undefined, 40); disc(m, x, y, 1.028, k, hex('#a4733c'), 'glow', 40); disc(m, x, y, 1.032, k * 0.62, hex('#b28448'), 'glow', 32)
        for (let i = 0; i < 60; i++) { const a = (i / 60) * 6.283, far = i % 5 === 0, p = (q: number, b: number): V3 => [x + Math.cos(a) * q - Math.sin(a) * b, y + Math.sin(a) * q + Math.cos(a) * b, 1.04], u = far ? 0.055 : 0.014, v = far ? k * 0.72 : k * 0.88; m.quad(p(v, -u), p(k * 0.96, -u), p(k * 0.96, u), p(v, u), INK) } for (let i = 0; i < 4; i++) { const a = (i / 4) * 6.283 + 0.785; m.tube([x, y, 1.045], [x + Math.cos(a) * k, y + Math.sin(a) * k, 1.045], 0.022, 0.022, 4, OIL) } return
      }
      if (look === 'letters') { plain(m, w, top, true); holes(m, 1.1, w - 1.1, 0.72, 2.46, r, c); m.box(1.02, 2.46, 1, w - 2.04, 0.07, 0.26, WOOD); for (let i = 0; i < 5; i++) { const x = 1.2 + r() * (w - 2.9), a = 0.25 + r() * 0.3; m.box(x, 2.53, 1.02, a, 0.14 + r() * 0.16, 0.2, lit(hex('#d8b47a'), 0.9 + r() * 0.2)) } return }
      plain(m, w, top, look === 'post')
      if (!counter) { // Pipes that go somewhere, a wheel to turn, and a gauge.
        pipe(m, [[1.05, 2.45, 1.14], [w - 2.2, 2.45, 1.14], [w - 2.2, 1.9, 1.14], [w - 1.05, 1.9, 1.14]]); pipe(m, [[1.05, 2.62, 1.12], [w - 1.05, 2.62, 1.12]], 0.035, BRASS); m.tube([w - 2.2, 2.18, 1.18], [w - 2.2, 2.18, 1.26], 0.13, 0.13, 10, hex('#c8442e')); return
      }
      if (look === 'post') { holes(m, 4.72, 11.1, 0.72, 1.98, r, c); m.box(4.64, 1.98, 1, 6.54, 0.05, 0.27, WOOD) }
      // The line, on brackets, from a tunnel to a tunnel.
      m.box(1, RAIL.y - 0.1, RAIL.z - 0.24, w - 2, 0.06, 0.48, WOOD); for (const z of [-0.13, 0.13]) m.box(1, RAIL.y, RAIL.z + z - 0.015, w - 2, 0.035, 0.03, STEEL); for (let x = 1.1; x < w - 1.1; x += 0.24) m.box(x, RAIL.y - 0.045, RAIL.z - 0.2, 0.09, 0.045, 0.4, lit(WOOD, 0.75)); for (let x = 2; x < w - 1; x += 2.2) if (look !== 'post' || x < 4.6 || x > 11.2) m.tube([x, RAIL.y - 0.1, RAIL.z + 0.1], [x, RAIL.y - 0.5, 1.02], 0.035, 0.035, 5, OIL)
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
