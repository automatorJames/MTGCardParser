import { rng } from '../../world/rng.ts'
import { Model } from '../models.ts'
import type { PieceArt } from '../pieces/index.ts'
import { hex, lit, mix, type RGB } from '../pixels.ts'
import type { Manner } from './house.ts'
import { arch, boards, candle, card, CREAM, disc, FRAMES, GOLD, INK, IRON, lantern, letters, long, row, some, tiles, type V3 } from './kit.ts'

// The store of the black lands: a pawnbroker's cellar under a low vault, where whatever was never fetched again has been piling up.

const STONE = hex('#7a7088'), DARK = hex('#3a3042'), OLD = hex('#5e4438'), BONE = hex('#e4dcc4'), RUST = hex('#8a5a3a'), WAX = hex('#d8d0b8')
/** The color of the flames, and of the cloth. */
const SHADE: [RGB, RGB][] = [['#a8f07a', '#5a2f6a'], ['#c89aff', '#6a2438'], ['#8af0e0', '#3a3a6a'], ['#ffb45a', '#2f4a3a'], ['#ff8aa8', '#4a2a52']].map(([a, b]) => [hex(a), hex(b)])
const shade = (seed: number) => SHADE[seed % SHADE.length]

function skull(m: Model, x: number, y: number, z: number, k: number, r: () => number, eyes?: RGB) {
  m.soft(x, y + 0.12 * k, z, 0.12 * k, 0.12 * k, 0.12 * k, BONE, r); m.box(x - 0.06 * k, y, z + 0.02 * k, 0.12 * k, 0.07 * k, 0.09 * k, lit(BONE, 0.92))
  for (const s of [-1, 1]) m.box(x + s * 0.045 * k - 0.022 * k, y + 0.1 * k, z + 0.1 * k, 0.045 * k, 0.045 * k, 0.03 * k, eyes ?? INK, eyes ? 'glow' : undefined)
}
function web(m: Model, x: number, y: number, z: number, s: number, k: number) {
  const c = hex('#b8b0c4'), at = (i: number, d: number): V3 => { const a = (i / 4) * (Math.PI / 2); return [x + s * Math.cos(a) * d * k, y - Math.sin(a) * d * k, z] }
  for (let i = 0; i <= 4; i++) m.tube([x, y, z], at(i, 1), 0.006, 0.004, 3, c); for (const d of [0.35, 0.6, 0.85]) for (let i = 0; i < 4; i++) m.tube(at(i, d), at(i + 1, d), 0.005, 0.005, 3, c)
}

export const cellarManner = (seed: number): Manner => {
  const [fire, cloth] = shade(seed), wall = mix(STONE, cloth, 0.22), DIRT = hex('#4f4858'), WOOD = hex('#5c4436')
  const rug = (m: Model, x: number, z: number, w: number, d: number, c: RGB) => {
    m.box(x, 0.008, z, w, 0.012, d, lit(c, 0.9)); m.box(x + 0.13, 0.012, z + 0.13, w - 0.26, 0.012, d - 0.26, lit(c, 1.35)); m.box(x + 0.27, 0.016, z + 0.26, w - 0.54, 0.012, d - 0.52, c)
    const r = rng(seed + 9), n = Math.floor(w / 0.12); for (let i = 0; i < n; i++) for (const s of [0, 1]) if (r() < 0.8) m.box(x + 0.02 + i * 0.12, 0.006, z - 0.09 + s * (d + 0.08), 0.03, 0.01, 0.1, lit(c, 1.6))
    for (let u = x + 0.65; u < x + w - 0.4; u += 0.7) m.quad([u, 0.034, z + d * 0.75], [u + 0.25, 0.034, z + d * 0.5], [u, 0.034, z + d * 0.25], [u - 0.25, 0.034, z + d * 0.5], lit(fire, 0.55))
  }
  return {
    wall, cap: lit(STONE, 0.75), stone: lit(STONE, 0.7), lamp: fire, mat: [cloth, lit(cloth, 1.5)], step: WOOD, runner: lit(cloth, 1.3), skin: 'brick', top: 2.6, low: 0.6, thick: 0.35, ground: { seed: 5 },
    floor(m, { w, h, look, counter, name }) {
      const r = rng(seed + w * 3 + (counter ? 0 : 7))
      if (look === 'attic') {
        // Boards that have gone gray, with a gap here and there.
        boards(m, w, h, hex('#6e5c58'), seed + 3, 0.42); m.box(1, -0.12, 1, w - 2, 0.05, h - 1.72, hex('#1c1620'))
        rug(m, 5.6, 2.5, 3.8, 3.6, cloth); return
      }
      if (look === 'parlor') { boards(m, w, h, mix(WOOD, cloth, 0.12), seed + 5, 0.33); rug(m, 1.7, name === 'sitting' ? 2.6 : 4.5, w - 3.8, name === 'sitting' ? 3.2 : 4.0, lit(cloth, 1.12)); return }
      tiles(m, w, h, look === 'crypt' ? 1.05 : 0.62, (_, __, r) => lit(mix(hex('#6a6072'), DIRT, r()), 0.85 + r() * 0.3), 0.035)
      // Damp, a rug that has seen better cellars, and candles that have been burning since before the shop.
      for (let i = 0; i < w * 0.7; i++) disc(m, 1.4 + r() * (w - 2.8), 0.006 + i * 0.0006, 2.5 + r() * (h - 4.4), 0.16 + r() * 0.26, hex('#40384c'), undefined, 9, 0.12 + r() * 0.14)
      if (counter) rug(m, 5.4, 4.9, 2.9, 1.9, cloth)
      else { // Slabs with a name on them, worn off.
        for (const [x, z] of [[2.3, 2.6], [5.4, 5.6]]) { m.box(x, 0, z, 0.95, 0.03, 1.7, lit(STONE, 0.95)); for (let j = 0; j < 4; j++) m.box(x + 0.16, 0.03, z + 0.3 + j * 0.22, 0.3 + r() * 0.3, 0.005, 0.05, DIRT) }
      }
      for (const [x, z] of [[1.25, h - 1.35], [1.45, h - 1.2], [w - 1.3, h - 1.3], [w - 1.5, h - 1.22]]) candle(m, x, 0, z, 0.1 + r() * 0.22, WAX, fire)
    },
    back(m, { w, h, top, look }) {
      const r = rng(seed + w)
      if (look === 'attic') {
        // Under the tiles: rafters that lean in from both sides to a ridge, boards between them, and one round window with a moon.
        const mid = 7.5, peak = 3.5, eave = 1.1, wide = w - 1.5, up = (x: number) => eave + (peak - eave) * Math.max(0, 1 - Math.abs(x - mid) / (wide / 2))
        for (let x = 0.75; x < w - 0.76; x += 0.3) { const y = Math.min(up(x), up(x + 0.3)); m.box(x, 0, 0.74, 0.285, y, 0.26, lit(WOOD, 0.72 + r() * 0.24)) }
        for (const s of [-1, 1]) { const e: V3 = [mid + (s * wide) / 2, eave - 0.05, 1.2], t: V3 = [mid, peak + 0.05, 1.2]; m.tube(e, t, 0.11, 0.11, 6, lit(WOOD, 0.7)); m.tube([e[0], e[1] + 0.1, 0.8], [t[0], t[1] + 0.1, 0.8], 0.16, 0.16, 6, lit(STONE, 0.6)) }
        for (const x of [mid - 3.4, mid + 3.4]) m.box(x - 0.1, 0, 1, 0.2, up(x), 0.18, lit(WOOD, 0.7))
        m.box(mid - 3.4, 1.86, 1.02, 6.8, 0.14, 0.14, lit(WOOD, 0.8))
        disc(m, mid, 2.55, 1.05, 0.52, lit(STONE, 1.1), undefined, 20); disc(m, mid, 2.55, 1.06, 0.42, hex('#2c3560'), 'glow', 20); disc(m, mid + 0.1, 2.6, 1.065, 0.2, hex('#f2ecc8'), 'glow', 16); m.box(mid - 0.02, 2.13, 1.07, 0.04, 0.84, 0.02, IRON); m.box(mid - 0.42, 2.53, 1.07, 0.84, 0.04, 0.02, IRON)
        web(m, mid - 3.2, 1.8, 1.25, 1, 0.5); web(m, mid + 3.2, 1.8, 1.25, -1, 0.6)
        return
      }
      if (look === 'parlor') {
        // Paper that was somebody's best once, wainscot, and pale places where pictures were.
        const paper = mix(cloth, hex('#6a5a78'), 0.35); m.box(0, 0, 0.7, w, top, 0.3, paper); for (let x = 1.1; x < w - 1; x += 0.34) m.box(x, 0.86, 1, 0.1, top - 0.86, 0.012, lit(paper, 1.18))
        m.box(1, 0, 1, w - 2, 0.8, 0.07, WOOD); for (let x = 1.2; x < w - 1.5; x += 0.8) m.box(x, 0.14, 1.07, 0.6, 0.5, 0.012, lit(WOOD, 0.8)); m.box(1, 0.8, 1, w - 2, 0.07, 0.11, lit(WOOD, 1.25)); m.box(0.7, top, 0.66, w - 1.4, 0.12, 0.42, lit(WOOD, 0.8))
        for (const [x, y, a, b] of [[2.1, 1.35, 0.6, 0.75], [w - 2.4, 1.5, 0.8, 0.55]]) { m.box(x, y, 1.012, a, b, 0.006, lit(paper, 1.45)); m.box(x + a / 2 - 0.02, y + b + 0.08, 1.02, 0.04, 0.04, 0.03, IRON) }
        web(m, 1.02, top - 0.1, 1.3, 1, 0.55); return
      }
      // A wall of blocks, with blind arches in it, and ribs that spring from piers as if the vault went on.
      m.box(0, 0, 0.7, w, top, 0.3, wall, 'brick')
      const bays = Math.max(2, Math.round((w - 2) / 3.25)), bay = (w - 2) / bays
      for (let i = 0; i < bays; i++) { const x = 1 + (i + 0.5) * bay; arch(m, x, 0, 1.01, bay - 0.5, Math.min(top - 0.25, (bay - 0.5) / 2 + 1.5), lit(wall, 0.62), 'brick', 10) }
      if (look === 'crypt') for (let i = 0; i < bays; i++) for (let j = 0; j < 3; j++) { // Niches, and those who are in no hurry.
        const x = 1 + (i + 0.5) * bay, y = 1.05 + j * 0.42; m.box(x - 0.5, y, 1.012, 1, 0.3, 0.01, hex('#231c2c')); for (let n = 0; n < 3; n++) if (r() < 0.7) { m.soft(x - 0.3 + n * 0.3, y + 0.11, 1.05, 0.1, 0.1, 0.07, hex('#e6dcc4'), r); for (const s of [-1, 1]) m.box(x - 0.3 + n * 0.3 + s * 0.04 - 0.015, y + 0.1, 1.115, 0.03, 0.035, 0.01, INK) }
      }
      for (let i = 0; i <= bays; i++) {
        const x = 1 + i * bay; m.box(x - 0.2, 0, 0.95, 0.4, 1.5, 0.3, lit(STONE, 1.05), 'brick'); m.box(x - 0.26, 1.5, 0.92, 0.52, 0.1, 0.38, lit(STONE, 1.2))
        if (i < bays) for (let j = 0; j < 10; j++) { const a = Math.PI - (j / 10) * Math.PI, b = Math.PI - ((j + 1) / 10) * Math.PI, at = (a: number, k: number, z: number): V3 => [x + bay / 2 + Math.cos(a) * k, 1.6 + Math.sin(a) * k * 0.95, z], k = bay / 2 - 0.12, K = k + 0.24, c = lit(STONE, 0.95 + (j % 2) * 0.16); m.quad(at(b, k, 1.26), at(b, K, 1.26), at(a, K, 1.26), at(a, k, 1.26), c); m.quad(at(b, k, 0.98), at(b, k, 1.26), at(a, k, 1.26), at(a, k, 0.98), lit(c, 0.7)); m.quad(at(a, K, 1.26), at(b, K, 1.26), at(b, K, 0.98), at(a, K, 0.98), lit(c, 1.1)) }
      }
      web(m, 1.02, top - 0.1, 1.3, 1, 0.7); web(m, w - 1.02, top - 0.1, 1.3, -1, 0.55); if (h > 9) m.box(0.7, top, 0.66, w - 1.4, 0.1, 0.4, lit(STONE, 0.75))
    },
  }
}

/** The pawnbroker's sign: three balls. */
function balls(m: Model, x: number, y: number, z: number) { m.tube([x - 0.4, y, z], [x + 0.4, y, z], 0.03, 0.03, 6, IRON); m.tube([x, y, z], [x, y + 0.6, z], 0.02, 0.02, 5, IRON); for (const [u, v] of [[-0.3, 0.24], [0.3, 0.24], [0, 0.5]]) { m.tube([x + u, y, z], [x + u, y - v, z], 0.012, 0.012, 4, IRON); m.soft(x + u, y - v - 0.1, z, 0.13, 0.13, 0.13, GOLD, () => 0.5) } }
function raven(m: Model, x: number, y: number, z: number, k = 1) { const r = rng(5), c = hex('#2c2638'); m.soft(x, y + 0.16 * k, z, 0.12 * k, 0.17 * k, 0.13 * k, c, r); m.soft(x, y + 0.36 * k, z + 0.04 * k, 0.085 * k, 0.085 * k, 0.09 * k, c, r); m.tube([x, y + 0.35 * k, z + 0.11 * k], [x, y + 0.33 * k, z + 0.24 * k], 0.035 * k, 0.005, 5, hex('#c8a24a')); m.tube([x, y + 0.12 * k, z - 0.08 * k], [x, y + 0.0 * k, z - 0.3 * k], 0.06 * k, 0.03 * k, 5, c); for (const s of [-1, 1]) m.box(x + s * 0.055 * k - 0.012, y + 0.38 * k, z + 0.095 * k, 0.026, 0.026, 0.02, hex('#ffe26a'), 'glow') }
function clock(m: Model, x: number, y: number, z: number, k: number, at: number, wood: RGB) { m.tube([x, y, z], [x, y, z + 0.07], k, k, 14, wood); disc(m, x, y, z + 0.075, k * 0.8, CREAM, undefined, 14); for (const [a, l] of [[at, 0.6], [at * 12, 0.42]]) m.tube([x, y, z + 0.085], [x + Math.sin(a) * k * l, y + Math.cos(a) * k * l, z + 0.085], 0.012, 0.008, 3, INK) }

export const CELLAR: PieceArt[] = [
  { piece: 'cellar cage', model: (_, seed) => {
    const m = new Model(), r = rng(seed + 2), [fire, cloth] = shade(seed), k = 2.4
    // A heavy counter with a cage on it, and a hatch in the cage; a shelf of oddities behind.
    m.box(-k, 0, -0.34, k * 2, 0.7, 0.74, OLD); m.box(-k - 0.05, 0, -0.38, k * 2 + 0.1, 0.09, 0.84, DARK); for (let i = 0; i < 5; i++) { m.box(-k + 0.12 + i * 0.95, 0.16, 0.4, 0.84, 0.44, 0.02, lit(OLD, 0.8)); m.box(-k + 0.5 + i * 0.95, 0.34, 0.42, 0.08, 0.08, 0.02, GOLD) }
    m.box(-k - 0.07, 0.7, -0.42, k * 2 + 0.14, 0.07, 0.9, DARK); m.box(-k + 0.1, 0.77, -0.3, k * 2 - 0.2, 0.012, 0.4, cloth); for (let i = 0; i < 14; i++) if (Math.abs(i - 6.5) > 2) card(m, -k + 0.32 + i * 0.33, 0.785, -0.1 + (r() - 0.5) * 0.12, mix(some(r, FRAMES), hex('#6a5a48'), 0.35), r() < 0.2)
    for (let x = -k; x <= k + 0.01; x += k / 12) if (Math.abs(x) > 0.62) m.tube([x, 0.77, 0.3], [x, 1.78, 0.3], 0.017, 0.017, 5, GOLD)
    for (const y of [1.25, 1.78]) for (const s of [-1, 1]) m.box(s < 0 ? -k : 0.6, y - 0.02, 0.27, k - 0.6, 0.045, 0.06, lit(GOLD, 0.85))
    for (const s of [-1, 1]) m.box(s * 0.62 - 0.04, 0.77, 0.24, 0.08, 1.75, 0.12, DARK); m.box(-0.78, 2.46, 0.22, 1.56, 0.34, 0.14, DARK); const word = 'NO REFUNDS'; letters(m, word, -long(word, 0.034) / 2, 2.55, 0.365, 0.034, fire, 'glow')
    raven(m, 1.7, 1.79, 0.3); skull(m, -1.75, 0.77, 0.02, 1.2, r, fire); candle(m, -1.45, 0.77, 0.1, 0.22, WAX, fire); m.box(0.95, 0.77, -0.2, 0.5, 0.34, 0.34, RUST); m.box(1, 1.11, -0.18, 0.4, 0.12, 0.22, GOLD)
    balls(m, -1.75, 2.62, 0.5)
    // The shelves.
    const z = -2.0; for (let j = 0; j < 3; j++) { const y = 0.72 + j * 0.56; m.box(-2.6, y, z, 5.2, 0.06, 0.38, OLD); for (let u = -2.5; u < 2.35;) { const n = r(); if (n < 0.26) { const c = some(r, [hex('#8ac0a0'), hex('#a888c8'), hex('#c8a060'), hex('#88a8c0')]); m.tube([u + 0.09, y + 0.06, z + 0.2], [u + 0.09, y + 0.26 + r() * 0.1, z + 0.2], 0.08, 0.07, 8, c); m.tube([u + 0.09, y + 0.3, z + 0.2], [u + 0.09, y + 0.38, z + 0.2], 0.05, 0.05, 6, RUST); u += 0.23 } else if (n < 0.36) { skull(m, u + 0.13, y + 0.06, z + 0.18, 1, r); u += 0.3 } else if (n < 0.5) { clock(m, u + 0.15, y + 0.21, z + 0.14, 0.14, r() * 6, some(r, [GOLD, RUST])); u += 0.34 } else { const k = 0.4 + r() * 0.5; row(m, u, y + 0.06, z + 0.05, Math.min(k, 2.5 - u), r, [hex('#5a4a5e'), hex('#6a3a3a'), hex('#4a5a4a'), hex('#7a6448'), hex('#3f4a68')], 0.26, 0.34); u += k + 0.04 } } }
    return m } },
  { piece: 'cellar coffin', model: (_, seed) => {
    const m = new Model(), r = rng(seed + 5), [fire, cloth] = shade(seed), at = (o: number, k: number, y: number): V3[] => [[-0.24 * k, y, -0.95 * k], [0.24 * k, y, -0.95 * k], [0.4 * k, y, -0.4 * k], [0.24 * k, y, 0.95 * k], [-0.24 * k, y, 0.95 * k], [-0.4 * k, y, -0.4 * k]].map(([x, y, z]) => [x + o, y, z] as V3)
    for (const z of [-0.6, 0.6]) { m.box(-0.34, 0, z - 0.06, 0.68, 0.26, 0.12, DARK) }
    const low = at(0, 0.94, 0.26), rim = at(0, 1.06, 0.66), inner = at(0, 0.92, 0.66), bed = at(0, 0.88, 0.48)
    for (let i = 0; i < 6; i++) { const j = (i + 1) % 6; m.quad(low[j], low[i], rim[i], rim[j], lit(OLD, 0.85 + (i % 3) * 0.12)); m.quad(rim[j], rim[i], inner[i], inner[j], lit(OLD, 1.3)); m.quad(inner[j], inner[i], bed[i], bed[j], cloth); m.tri([0, 0.48, 0], bed[j], bed[i], lit(cloth, 1.25)) }
    for (let j = 0; j < 5; j++) for (let i = 0; i < (j < 1 ? 2 : 3); i++) { const n = j < 1 ? 2 : 3; if (r() < 0.9) card(m, (i - (n - 1) / 2) * 0.19, 0.49, -0.42 + j * 0.27, some(r, FRAMES), false, 1.15) }
    m.soft(0, 0.52, -0.72, 0.19, 0.06, 0.12, CREAM, r)
    // The lid leans against it.
    const lid = at(0, 1, 0).map(([x, , z]): V3 => [-0.5 - 0.14 * (z + 1) * 0 + x * 0.12 - 0.02, 0.62 + x * 0.98 + 0.02, z]); for (let i = 1; i < 5; i++) { m.tri(lid[0], lid[i], lid[i + 1], lit(OLD, 1.15)); m.tri(lid[0], lid[i + 1], lid[i], lit(OLD, 0.8)) }
    candle(m, 0.42, 0, -0.98, 0.42, WAX, fire); candle(m, 0.42, 0, 0.98, 0.3, WAX, fire); candle(m, -0.3, 0, 1.08, 0.2, WAX, fire)
    return m } },
  { piece: 'cellar clocks', model: () => {
    const m = new Model(), r = rng(12)
    // A tall clock, and things on top of things.
    m.box(0.12, 0, -0.95, 0.52, 1.9, 0.4, OLD); m.box(0.06, 1.9, -1, 0.64, 0.1, 0.5, DARK); m.tri([0.06, 2, -0.5], [0.7, 2, -0.5], [0.38, 2.25, -0.5], OLD); disc(m, 0.38, 1.55, -0.54, 0.19, CREAM); m.tube([0.38, 1.55, -0.53], [0.38, 1.68, -0.53], 0.01, 0.01, 3, INK); m.tube([0.38, 1.55, -0.53], [0.47, 1.5, -0.53], 0.01, 0.01, 3, INK); m.box(0.22, 0.25, -0.55, 0.32, 0.9, 0.01, INK); m.tube([0.38, 1.1, -0.53], [0.34, 0.5, -0.53], 0.01, 0.01, 3, GOLD); disc(m, 0.34, 0.46, -0.525, 0.08, GOLD)
    m.box(-1.15, 0, -0.95, 1.1, 0.55, 0.6, RUST); m.box(-1.18, 0.55, -0.98, 1.16, 0.07, 0.66, DARK); m.box(-1.0, 0.62, -0.9, 0.62, 0.4, 0.44, hex('#4f5a48')); m.box(-0.92, 1.02, -0.86, 0.46, 0.26, 0.36, hex('#6a3a42')); clock(m, -0.68, 1.5, -0.8, 0.2, 2, GOLD); clock(m, -0.2, 0.86, -0.62, 0.17, 4.4, RUST); clock(m, -0.92, 0.32, -0.34, 0.15, 1, GOLD); clock(m, -0.45, 0.28, -0.34, 0.12, 5, RUST); clock(m, -1.0, 2.0, -1.04, 0.16, 3.2, RUST); clock(m, -0.3, 1.95, -1.04, 0.2, 0.7, GOLD)
    // A violin, a boot with a leg in it, a birdcage, a globe.
    m.soft(0.3, 0.36, 0.1, 0.17, 0.2, 0.08, hex('#b0602f'), r); m.soft(0.3, 0.64, 0.06, 0.13, 0.15, 0.07, hex('#b0602f'), r); m.tube([0.3, 0.7, 0.05], [0.3, 1.15, -0.05], 0.022, 0.018, 4, INK)
    m.box(-0.2, 0, 0.1, 0.18, 0.4, 0.18, hex('#4a3428')); m.box(-0.2, 0, 0.24, 0.18, 0.12, 0.2, hex('#4a3428')); m.tube([-0.11, 0.4, 0.19], [-0.11, 0.8, 0.17], 0.05, 0.075, 7, hex('#c98f63')); m.box(-0.1, 0.62, 0.25, 0.16, 0.1, 0.01, CREAM)
    for (let i = 0; i < 10; i++) { const a = (i / 10) * Math.PI * 2; m.tube([-0.85 + Math.cos(a) * 0.18, 0, 0.12 + Math.sin(a) * 0.18], [-0.85 + Math.cos(a) * 0.18, 0.36, 0.12 + Math.sin(a) * 0.18], 0.008, 0.008, 3, GOLD); m.tube([-0.85 + Math.cos(a) * 0.18, 0.36, 0.12 + Math.sin(a) * 0.18], [-0.85, 0.52, 0.12], 0.008, 0.008, 3, GOLD) }
    return m } },
  { piece: 'cellar shelves', model: (_, seed) => {
    const m = new Model(), r = rng(seed + 33), [fire] = shade(seed), k = 2.45
    m.box(-k, 0, -0.34, k * 2, 2.15, 0.05, DARK); for (const x of [-k, -k / 3, k / 3, k - 0.08]) m.box(x, 0, -0.32, 0.08, 2.15, 0.52, OLD); m.box(-k - 0.05, 2.15, -0.36, k * 2 + 0.1, 0.08, 0.6, OLD)
    for (let j = 0; j < 4; j++) { const y = 0.05 + j * 0.53; m.box(-k + 0.05, y, -0.3, k * 2 - 0.1, 0.05, 0.48, OLD); for (let u = -k + 0.14; u < k - 0.35;) { const n = r(); if (n < 0.2) { const c = some(r, [hex('#8ac0a0'), hex('#a888c8'), hex('#c8a060')]); m.tube([u + 0.09, y + 0.05, 0], [u + 0.09, y + 0.32, 0], 0.09, 0.08, 8, c); m.tube([u + 0.09, y + 0.32, 0], [u + 0.09, y + 0.38, 0], 0.06, 0.06, 6, RUST); u += 0.24 } else if (n < 0.32) { skull(m, u + 0.13, y + 0.05, 0, 1.1, r, r() < 0.4 ? fire : undefined); u += 0.3 } else if (n < 0.42) { clock(m, u + 0.16, y + 0.22, 0, 0.15, r() * 6, some(r, [GOLD, RUST])); u += 0.36 } else if (n < 0.5) { m.tube([u + 0.12, y + 0.05, 0], [u + 0.12, y + 0.18, 0], 0.11, 0.13, 8, GOLD); for (let i = 0; i < 5; i++) { const a = i * 1.257; m.tube([u + 0.12 + Math.cos(a) * 0.12, y + 0.17, Math.sin(a) * 0.12], [u + 0.12 + Math.cos(a) * 0.13, y + 0.27, Math.sin(a) * 0.13], 0.03, 0, 4, GOLD) } u += 0.32 } else { const wide = Math.min(0.4 + r() * 0.5, k - 0.12 - u); row(m, u, y + 0.05, -0.18, wide, r, [hex('#5a4a5e'), hex('#6a3a3a'), hex('#4a5a4a'), hex('#7a6448'), hex('#3f4a68')], 0.28, 0.4); u += wide + 0.05 } } }
    // The one who is probably a cat.
    m.soft(1.6, 2.33, -0.08, 0.24, 0.13, 0.15, INK, r); m.soft(1.42, 2.46, 0.02, 0.1, 0.09, 0.09, INK, r); for (const s of [-1, 1]) { m.tube([1.42 + s * 0.06, 2.52, 0.02], [1.42 + s * 0.08, 2.62, 0.02], 0.03, 0, 4, INK); m.box(1.42 + s * 0.04 - 0.015, 2.46, 0.1, 0.03, 0.03, 0.01, hex('#ffe26a'), 'glow') }
    return m } },
  { piece: 'cellar tray', model: (_, seed) => {
    const m = new Model(), r = rng(seed + 8), [, cloth] = shade(seed)
    // A small round table, a cloth, and a tray of cards nobody will vouch for, under a lamp that has been turned down.
    m.tube([0, 0, 0], [0, 0.08, 0], 0.34, 0.26, 9, DARK); m.tube([0, 0.08, 0], [0, 0.6, 0], 0.08, 0.08, 7, OLD); m.tube([0, 0.6, 0], [0, 0.67, 0], 0.78, 0.78, 18, OLD); m.tube([0, 0.67, 0], [0, 0.685, 0], 0.7, 0.72, 18, cloth)
    for (let i = 0; i < 12; i++) { const a = (i / 12) * Math.PI * 2 + 0.2; m.tri([Math.cos(a) * 0.79, 0.67, Math.sin(a) * 0.79], [Math.cos(a - 0.24) * 0.79, 0.67, Math.sin(a - 0.24) * 0.79], [Math.cos(a - 0.12) * 0.83, 0.44, Math.sin(a - 0.12) * 0.83], cloth); m.tri([Math.cos(a - 0.24) * 0.79, 0.67, Math.sin(a - 0.24) * 0.79], [Math.cos(a) * 0.79, 0.67, Math.sin(a) * 0.79], [Math.cos(a - 0.12) * 0.83, 0.44, Math.sin(a - 0.12) * 0.83], cloth) }
    m.box(-0.48, 0.69, -0.25, 0.96, 0.03, 0.56, RUST); for (let i = 0; i < 15; i++) card(m, -0.36 + (i % 5) * 0.18, 0.722 + i * 0.002, -0.14 + Math.floor(i / 5) * 0.17 + (r() - 0.5) * 0.06, some(r, FRAMES), r() < 0.25)
    m.box(-0.2, 0.69, -0.58, 0.4, 0.26, 0.02, CREAM); const word = 'AS IS'; letters(m, word, -long(word, 0.022) / 2, 0.77, -0.555, 0.022, hex('#a8342a'))
    lantern(m, 0, 1.85, -0.1, 2.9, IRON, hex('#ffb060'))
    return m } },
  { piece: 'cellar organ', model: (_, seed) => {
    const m = new Model(), [fire] = shade(seed)
    m.box(-0.95, 0, -0.75, 1.9, 1.15, 0.6, OLD); m.box(-0.85, 0.62, -0.18, 1.7, 0.1, 0.42, DARK); for (let i = 0; i < 16; i++) m.box(-0.78 + i * 0.098, 0.72, -0.1, 0.09, 0.03, 0.3, BONE); for (let i = 0; i < 15; i++) if (i % 7 !== 2 && i % 7 !== 6) m.box(-0.71 + i * 0.098, 0.75, -0.1, 0.05, 0.03, 0.17, INK)
    for (let i = 0; i < 11; i++) { const x = -0.85 + i * 0.17, tall = 1.0 + Math.abs(i - 5) * 0.14; m.tube([x, 1.15, -0.45], [x, 1.15 + tall, -0.45], 0.07, 0.07, 8, lit(hex('#a89a6a'), 0.9 + (i % 2) * 0.2)); m.tube([x, 1.15 + tall, -0.45], [x, 1.16 + tall, -0.45], 0.05, 0.05, 8, INK); m.box(x - 0.03, 1.3, -0.385, 0.06, 0.05, 0.02, INK) }
    m.box(-0.3, 1.17, -0.2, 0.6, 0.4, 0.02, CREAM); for (let i = 0; i < 4; i++) m.box(-0.25, 1.24 + i * 0.08, -0.178, 0.5, 0.012, 0.004, INK); for (const s of [-1, 1]) candle(m, s * 0.8, 1.15, -0.2, 0.2, WAX, fire)
    m.box(-0.4, 0, 0.55, 0.8, 0.36, 0.3, DARK); m.box(-0.42, 0.36, 0.53, 0.84, 0.06, 0.34, hex('#6a2438'))
    return m } },
]
