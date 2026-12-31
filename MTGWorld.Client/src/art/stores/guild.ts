import { rng } from '../../world/rng.ts'
import { Model } from '../models.ts'
import type { PieceArt } from '../pieces/index.ts'
import { hex, lit, mix, type RGB } from '../pixels.ts'
import type { Manner } from './house.ts'
import { arch, boards, candle, card, CREAM, disc, game, GOLD, IRON, letters, long, PACKS, row, some, tiles, type V3 } from './kit.ts'

// The store of the white lands: a guild hall, tall and full of light, with banners, long tables and rather too many trophies.

const OAK = hex('#a97c4a'), DEEP = hex('#6b4a2e'), STONE = hex('#ded6c4'), MARBLE = hex('#f4eee0'), BRASS = hex('#d9a83a')
/** The colors of a hall: its cloth, and what is embroidered on that. */
const CLOTH: [RGB, RGB][] = [['#2f5fa8', '#f0c860'], ['#a83a48', '#f6e6b8'], ['#d9a23a', '#fff6dc'], ['#3f8a78', '#f4e2a0'], ['#7a4f9a', '#f0d070']].map(([a, b]) => [hex(a), hex(b)])
const cloth = (seed: number) => CLOTH[seed % CLOTH.length]

/** A pennant that hangs from its top edge and ends in two points, with a sign on it. */
function banner(m: Model, x: number, y: number, z: number, w: number, h: number, c: RGB, ink: RGB, n: number) {
  const k = w / 2, d = 0.04
  m.box(x - k - 0.05, y, z, w + 0.1, 0.05, 0.06, BRASS); for (const s of [-1, 1]) m.soft(x + s * (k + 0.06), y + 0.025, z + 0.03, 0.05, 0.05, 0.05, BRASS, () => 0.5)
  m.quad([x - k, y - h, z + d], [x, y - h + k * 0.7, z + d], [x, y, z + d], [x - k, y, z + d], c); m.quad([x, y - h + k * 0.7, z + d], [x + k, y - h, z + d], [x + k, y, z + d], [x, y, z + d], lit(c, 0.9))
  m.box(x - k, y - 0.1, z + d, w, 0.03, 0.005, ink); m.box(x - k, y - 0.16, z + d, w, 0.015, 0.005, ink)
  const cy = y - h * 0.44, u = w * 0.3, Z = z + d + 0.006
  if (n % 4 === 0) { disc(m, x, cy, Z, u * 0.55, ink, undefined, 12); for (let i = 0; i < 8; i++) { const a = (i / 8) * Math.PI * 2, b = 0.18; m.tri([x + Math.cos(a - b) * u * 0.65, cy + Math.sin(a - b) * u * 0.65, Z], [x + Math.cos(a + b) * u * 0.65, cy + Math.sin(a + b) * u * 0.65, Z], [x + Math.cos(a) * u * 1.1, cy + Math.sin(a) * u * 1.1, Z], ink) } }
  else if (n % 4 === 1) { m.box(x - u * 0.12, cy - u, Z, u * 0.24, u * 2, 0.004, ink); m.box(x - u * 0.6, cy + u * 0.3, Z, u * 1.2, u * 0.22, 0.004, ink) }
  else if (n % 4 === 2) { m.quad([x - u * 0.7, cy + u * 0.8, Z], [x - u * 0.6, cy - u * 0.2, Z], [x, cy - u, Z], [x, cy + u * 0.8, Z], ink); m.quad([x, cy + u * 0.8, Z], [x, cy - u, Z], [x + u * 0.6, cy - u * 0.2, Z], [x + u * 0.7, cy + u * 0.8, Z], lit(ink, 0.85)) }
  else for (const [a, b] of [[-0.5, 0.5], [0.5, 0.5], [0, -0.3]]) card(m, x + a * u, cy, z, null), m.box(x + a * u - u * 0.3, cy + b * u - u * 0.42, Z, u * 0.6, u * 0.84, 0.004, ink)
}

/** A round pillar on a square foot. */
function pillar(m: Model, x: number, z: number, tall: number, k = 0.2) {
  m.box(x - k * 1.5, 0, z - k * 1.5, k * 3, 0.16, k * 3, lit(STONE, 0.95)); m.tube([x, 0.16, z], [x, tall - 0.2, z], k, k * 0.86, 12, MARBLE)
  m.tube([x, tall - 0.2, z], [x, tall - 0.08, z], k * 0.9, k * 1.35, 12, BRASS); m.box(x - k * 1.5, tall - 0.08, z - k * 1.5, k * 3, 0.12, k * 3, STONE)
}

const TOP = 3.1
/** How many windows a wall has that is so wide. */
export const windows = (w: number, look: string): number => Math.max(2, Math.round((w - 2) / (look === 'quiet' ? 3.2 : 2.7)))
export const guildManner = (seed: number): Manner => {
  const [c, ink] = cloth(seed), wall = hex('#eee2c4')
  return {
    wall, cap: STONE, stone: lit(STONE, 0.86), lamp: hex('#ffe9a8'), mat: [c, ink], step: OAK, runner: c, top: TOP, low: 0.55, ground: { seed: 3 },
    floor(m, { w, h, look, counter, door, upper }) {
      if (look === 'play') {
        // Oak, waxed on Saturdays, and a cloth under the table.
        boards(m, w, h, lit(OAK, 1.12), seed + w)
        m.box(1.5, 0, 4.2, w - 3.4, 0.012, h - 5.6, lit(ink, 0.95)); m.box(1.62, 0.004, 4.32, w - 3.64, 0.014, h - 5.84, c)
      } else if (look === 'quiet') {
        tiles(m, w, h, 0.62, (i, j, r) => lit((i + j) % 2 ? hex('#6f8296') : hex('#d9cfb8'), 0.92 + r() * 0.12))
        m.box(2, 0, 2.7, w - 4.2, 0.012, 2.6, lit(c, 0.7)); m.box(2.14, 0.004, 2.84, w - 4.48, 0.014, 2.32, lit(c, 1.05))
      } else if (look === 'high') {
        // Marble, with a round let in where the champions sit.
        tiles(m, w, h, 0.9, (i, j, r) => lit((i + j) % 2 ? MARBLE : hex('#dcd2bd'), 0.95 + r() * 0.07))
        for (const [k, col, y] of [[2.9, BRASS, 0.004], [2.8, c, 0.006], [2.4, lit(c, 0.85), 0.008], [2.3, c, 0.01]] as [number, RGB, number][]) disc(m, 7.5, y, 4.4, k, col, undefined, 40, k * 0.78)
      } else tiles(m, w, h, 0.75, (i, j, r) => lit((i + j) % 2 ? hex('#e8dcc0') : hex('#c9b48c'), 0.94 + r() * 0.1))
      if (!counter || door === undefined || upper) return
      // A runner from the door to the back, bordered in gold.
      const mid = door + 0.5
      m.box(mid - 0.85, 0, 3.95, 1.7, 0.012, h - 4.9, lit(ink, 0.95)); m.box(mid - 0.75, 0.004, 3.95, 1.5, 0.014, h - 4.9, c)
      for (let z = 4.5; z < h - 1.6; z += 0.8) m.quad([mid, 0.02, z + 0.2], [mid + 0.2, 0.02, z], [mid, 0.02, z - 0.2], [mid - 0.2, 0.02, z], ink)
    },
    back(m, { w, top, open, look }) {
      const many = windows(w, look), mid = w / 2, k = top / TOP
      m.box(0, 0, 0.72, w, top, 0.28, wall); m.box(1, 0, 1, w - 2, 0.7, 0.05, STONE, 'brick'); m.box(1, 0.7, 1, w - 2, 0.07, 0.08, BRASS)
      if (open && w > 11) {
        // The pediment over it, with a sun.
        const peak = top + 1.4, half = Math.min(w / 2 - 0.4, 7.1)
        m.tri([mid - half + 0.2, top, 1], [mid + half - 0.2, top, 1], [mid, peak, 1], lit(wall, 1.02))
        for (const s of [-1, 1]) {
          const e: V3 = [mid + s * half, top, 0.7], f: V3 = [e[0], top, 1.16], t: V3 = [mid, peak + 0.12, 0.7], u: V3 = [mid, peak + 0.12, 1.16]
          if (s < 0) { m.quad(f, u, t, e, BRASS); m.quad([f[0], f[1] - 0.18, 1.16], [mid, peak - 0.08, 1.16], u, f, STONE) } else { m.quad(e, t, u, f, BRASS); m.quad([mid, peak - 0.08, 1.16], [f[0], f[1] - 0.18, 1.16], f, u, STONE) }
        }
        disc(m, mid, top + 0.58, 1.03, 0.3, BRASS); disc(m, mid, top + 0.58, 1.035, 0.22, hex('#ffe9a0'), 'glow')
        for (let i = 0; i < 12; i++) { const a = (i / 12) * Math.PI * 2, b = 0.1; m.tri([mid + Math.cos(a - b) * 0.36, top + 0.58 + Math.sin(a - b) * 0.36, 1.03], [mid + Math.cos(a + b) * 0.36, top + 0.58 + Math.sin(a + b) * 0.36, 1.03], [mid + Math.cos(a) * 0.52, top + 0.58 + Math.sin(a) * 0.52, 1.03], BRASS) }
      }
      m.box(0.4, top - 0.1, 0.96, w - 0.8, 0.16, 0.14, STONE)
      // Tall windows of colored glass, and banners between them.
      for (let i = 0; i < many; i++) {
        const x = 1 + ((i + 0.5) * (w - 2)) / many, glass = [hex('#e0b85a'), hex('#4f86c0'), hex('#c8604a'), hex('#5a9a78')]
        arch(m, x, 1.0, 1.03, 1.0, 1.85 * k, STONE); arch(m, x, 1.08, 1.045, 0.84, 1.7 * k, hex('#d8b45a'), 'glow')
        for (let j = 0; j < 5; j++) for (const s of [-1, 1]) m.box(x + (s < 0 ? -0.4 : 0.03), 1.1 + j * 0.25 * k, 1.05, 0.37, 0.2 * k, 0.004, glass[(i + j + (s > 0 ? 1 : 0)) % 4], 'glow')
        m.box(x - 0.02, 1.08, 1.05, 0.04, 1.66 * k, 0.02, IRON)
      }
      for (let i = 1; i < many; i++) banner(m, 1 + (i * (w - 2)) / many, 2.8 * k, 1.06, 0.66, 1.6 * k, i % 2 ? c : lit(mix(c, CREAM, 0.72), 1), i % 2 ? ink : c, i)
      for (const x of [1.14, w - 1.14]) pillar(m, x, 1.3, top, 0.15)
    },
  }
}

function chandelier(m: Model, x: number, y: number, z: number, k: number) {
  for (let i = 0; i < 12; i++) { const a = (i / 12) * Math.PI * 2, b = ((i + 1) / 12) * Math.PI * 2; m.tube([x + Math.cos(a) * k, y, z + Math.sin(a) * k], [x + Math.cos(b) * k, y, z + Math.sin(b) * k], 0.03, 0.03, 5, BRASS); if (i % 2) candle(m, x + Math.cos(a) * k, y + 0.02, z + Math.sin(a) * k, 0.1) }
  for (let i = 0; i < 4; i++) { const a = (i / 4) * Math.PI * 2; m.tube([x + Math.cos(a) * k, y, z + Math.sin(a) * k], [x, y + 0.8, z], 0.01, 0.01, 3, BRASS) }
  m.tube([x, y + 0.8, z], [x, y + 2, z], 0.012, 0.012, 4, BRASS)
}

/** A long table with benches and games all down it, from north to south, or lying the other way. */
function table(length: number, seed: number, lengthwise: boolean): Model {
  const m = new Model(), r = rng(seed * 13 + 5), [c, ink] = cloth(seed), k = length / 2
  const put = (u: number, y: number, v: number, a: number, b: number, d: number, col: RGB) => (lengthwise ? m.box(v, y, u, d, b, a, col) : m.box(u, y, v, a, b, d, col))
  for (const u of [-k + 0.25, k - 0.37]) { put(u, 0, -0.36, 0.12, 0.6, 0.72, DEEP); put(u - 0.04, 0, -0.42, 0.2, 0.07, 0.84, DEEP) }
  put(-k + 0.25, 0.26, -0.04, length - 0.5, 0.07, 0.08, DEEP); put(-k, 0.6, -0.5, length, 0.08, 1, OAK)
  put(-k + 0.12, 0.68, -0.17, length - 0.24, 0.01, 0.34, c); put(-k + 0.12, 0.682, -0.14, length - 0.24, 0.01, 0.02, ink); put(-k + 0.12, 0.682, 0.12, length - 0.24, 0.01, 0.02, ink)
  for (const s of [-1, 1]) { put(-k + 0.1, 0.32, s * 0.72 - 0.12, length - 0.2, 0.06, 0.24, lit(OAK, 0.88)); for (const u of [-k + 0.35, k - 0.45]) put(u, 0, s * 0.72 - 0.08, 0.1, 0.32, 0.16, DEEP) }
  const many = Math.floor(length / 1.25)
  for (let i = 0; i < many; i++) { const u = -k + ((i + 0.5) * length) / many; if (lengthwise) game(m, 0, 0.695, u, r, true); else game(m, u, 0.695, 0, r) }
  for (let i = 1; i < many; i++) { const u = -k + (i * length) / many; candle(m, lengthwise ? 0 : u, 0.69, lengthwise ? u : 0, 0.14) }
  return m
}

function counter(seed: number): Model {
  const m = new Model(), r = rng(seed + 3), [c, ink] = cloth(seed), k = 2.45
  // Three panels, each with an arch, under a marble top; cards in fours under the glass.
  m.box(-k, 0, -0.36, k * 2, 0.7, 0.78, MARBLE); m.box(-k - 0.06, 0, -0.4, k * 2 + 0.12, 0.1, 0.88, STONE)
  for (let i = 0; i < 6; i++) { const x = -k + 0.42 + i * 0.812; arch(m, x, 0.14, 0.425, 0.6, 0.5, lit(STONE, 0.86)); arch(m, x, 0.16, 0.43, 0.5, 0.44, i % 2 ? c : lit(c, 0.85)); m.box(x - 0.06, 0.28, 0.432, 0.12, 0.16, 0.005, ink) }
  m.box(-k - 0.08, 0.7, -0.44, k * 2 + 0.16, 0.08, 0.96, BRASS); m.box(-k + 0.05, 0.78, -0.34, k * 2 - 0.1, 0.012, 0.76, c)
  for (let i = 0; i < 6; i++) { const f = some(r, ['#efe6c8', '#3f86c8', '#3a3342', '#d0503a', '#4a9a52', '#a8aeb8'].map(hex)); for (let j = 0; j < 4; j++) card(m, -k + 0.36 + i * 0.66 + (j % 2) * 0.17, 0.793, -0.14 + Math.floor(j / 2) * 0.24, f) }
  // The scales, the ledger and the bell.
  const x = k - 0.42; m.tube([x, 0.78, 0], [x, 1.36, 0], 0.03, 0.02, 6, BRASS); m.tube([x, 0.78, 0], [x, 0.82, 0], 0.14, 0.1, 10, BRASS); m.tube([x - 0.28, 1.3, 0], [x + 0.28, 1.36, 0], 0.016, 0.016, 5, BRASS)
  for (const [s, y] of [[-1, 1.3], [1, 1.36]]) { for (const t of [-0.08, 0.08]) m.tube([x + s * 0.28, y, 0], [x + s * 0.28 + t, y - 0.26, 0], 0.006, 0.006, 3, BRASS); m.tube([x + s * 0.28, y - 0.29, 0], [x + s * 0.28, y - 0.26, 0], 0.08, 0.12, 10, GOLD) }
  m.box(k - 1.12, 0.79, -0.2, 0.42, 0.05, 0.3, hex('#7a3a32')); m.box(k - 1.1, 0.84, -0.18, 0.18, 0.012, 0.26, CREAM); m.box(k - 0.91, 0.84, -0.18, 0.18, 0.012, 0.26, CREAM)
  return m
}

function trophy(m: Model, x: number, y: number, z: number, k: number, c: RGB = GOLD) {
  m.tube([x, y, z], [x, y + 0.07 * k, z], 0.13 * k, 0.13 * k, 8, DEEP); m.tube([x, y + 0.07 * k, z], [x, y + 0.2 * k, z], 0.035 * k, 0.03 * k, 6, c); m.tube([x, y + 0.2 * k, z], [x, y + 0.44 * k, z], 0.06 * k, 0.15 * k, 10, c)
  for (const s of [-1, 1]) { m.tube([x + s * 0.13 * k, y + 0.4 * k, z], [x + s * 0.22 * k, y + 0.34 * k, z], 0.014 * k, 0.014 * k, 4, c); m.tube([x + s * 0.22 * k, y + 0.34 * k, z], [x + s * 0.09 * k, y + 0.24 * k, z], 0.014 * k, 0.014 * k, 4, c) }
}

export const GUILD: PieceArt[] = [
  { piece: 'guild counter', model: (_, seed) => counter(seed) },
  { piece: 'guild long', model: (_, seed) => { const m = table(4, seed, true); chandelier(m, 0, 2.35, 0, 0.62); return m } },
  { piece: 'guild broad', model: (_, seed) => table(3.8, seed + 7, false) },
  { piece: 'guild trophies', model: () => {
    const m = new Model(), r = rng(8)
    m.box(-1.4, 0, -0.3, 2.8, 2.05, 0.06, DEEP); for (const x of [-1.4, -0.04, 1.32]) m.box(x, 0, -0.3, 0.08, 2.05, 0.5, OAK); m.box(-1.46, 2.05, -0.34, 2.92, 0.09, 0.6, OAK)
    for (let j = 0; j < 3; j++) { const y = 0.12 + j * 0.64; m.box(-1.36, y, -0.26, 2.72, 0.05, 0.46, OAK); if (!j) row(m, -1.28, y + 0.05, -0.2, 2.5, r, PACKS, 0.34, 0.42); else for (let i = 0; i < 6; i++) if (r() < 0.9) trophy(m, -1.12 + i * 0.44, y + 0.05, -0.02, 0.8 + r() * 0.35, some(r, [GOLD, GOLD, hex('#cfd5de'), hex('#c98a4a')])) }
    return m } },
  { piece: 'guild bracket', model: (_, seed) => {
    const m = new Model(), [c, ink] = cloth(seed), z = -0.14, line = (x: number, y: number, w: number, h: number) => m.box(x, y, z + 0.05, w, h, 0.01, CREAM)
    m.box(-1.45, 0.86, z - 0.04, 2.9, 1.85, 0.07, OAK); m.box(-1.36, 0.95, z, 2.72, 1.67, 0.045, hex('#2f4a40'))
    const word = 'SUNDAY OPEN'; letters(m, word, -long(word, 0.036) / 2, 2.4, z + 0.05, 0.036, ink)
    // Eight names go in from both sides and one comes out.
    for (const s of [-1, 1]) { const at = (x: number, w: number) => (s < 0 ? x : -x - w); for (let i = 0; i < 4; i++) { const y = 1.12 + i * 0.32; m.box(at(-1.28, 0.42), y - 0.04, z + 0.046, 0.42, 0.13, 0.006, i % 3 ? CREAM : hex('#e8c9a0')); line(at(-0.86, 0.14), y + 0.02, 0.14, 0.02); if (i % 2 === 0) { line(at(-0.73, 0.02), y + 0.02, 0.02, 0.34); line(at(-0.72, 0.2), y + 0.18, 0.2, 0.02) } } line(at(-0.53, 0.02), 1.3, 0.02, 0.66); line(at(-0.52, 0.2), 1.62, 0.2, 0.02) }
    m.box(-0.3, 1.5, z + 0.046, 0.6, 0.26, 0.01, GOLD); m.box(-0.26, 1.54, z + 0.052, 0.52, 0.18, 0.01, CREAM); m.box(-1.3, 0, z - 0.02, 2.6, 0.4, 0.32, OAK); m.box(-1.34, 0.4, z - 0.04, 2.68, 0.06, 0.38, c)
    trophy(m, 0.95, 0.46, z + 0.16, 0.7)
    return m } },
  { piece: 'guild cup', model: (_, seed) => {
    const m = new Model(), r = rng(4), [c] = cloth(seed)
    for (let i = 0; i < 3; i++) m.box(-1.0 + i * 0.16, i * 0.16, -0.85 + i * 0.14, 2.0 - i * 0.32, 0.16, 1.7 - i * 0.28, i % 2 ? MARBLE : STONE)
    m.box(-0.5, 0.48, -0.42, 1, 0.62, 0.84, MARBLE); m.box(-0.36, 0.6, 0.42, 0.72, 0.34, 0.02, BRASS); letters(m, 'CHAMPION', -long('CHAMPION', 0.02) / 2, 0.72, 0.445, 0.02, DEEP); m.box(-0.56, 1.1, -0.48, 1.12, 0.07, 0.96, BRASS)
    trophy(m, 0, 1.17, 0, 2.7); for (let i = 0; i < 16; i++) m.box(-0.28 + r() * 0.5, 2.32 + r() * 0.08, -0.26 + r() * 0.5, 0.1, 0.1, 0.1, some(r, PACKS))
    for (const s of [-1, 1]) { m.box(s * 1.05 - 0.04, 0, 0.72, 0.08, 1, 0.08, BRASS); m.soft(s * 1.05, 1.05, 0.76, 0.07, 0.07, 0.07, GOLD, r); m.tube([s * 1.05, 0.86, 0.76], [s * 0.45, 0.68, 0.84], 0.03, 0.03, 5, c); m.tube([s * 0.45, 0.68, 0.84], [0, 0.66, 0.86], 0.03, 0.03, 5, c) }
    return m } },
  { piece: 'guild ring', model: (_, seed) => {
    const m = new Model(), r = rng(seed + 21), [c, ink] = cloth(seed)
    // A dais with ropes about it, two tall chairs, and a small table with a very large audience.
    m.box(-1.75, 0, -1.4, 3.5, 0.06, 2.8, BRASS); m.box(-1.68, 0.02, -1.33, 3.36, 0.06, 2.66, c); disc(m, 0, 0.085, 0, 1.15, ink, undefined, 28, 1.05); disc(m, 0, 0.09, 0, 1.05, lit(c, 1.12), undefined, 28, 0.95)
    m.box(-0.5, 0.08, -0.4, 0.1, 0.56, 0.8, DEEP); m.box(0.4, 0.08, -0.4, 0.1, 0.56, 0.8, DEEP); m.box(-0.85, 0.62, -0.55, 1.7, 0.08, 1.1, MARBLE); m.box(-0.78, 0.7, -0.48, 1.56, 0.012, 0.96, hex('#2f4a40')); m.box(-0.012, 0.712, -0.48, 0.024, 0.004, 0.96, ink)
    game(m, 0, 0.714, 0.02, r, true)
    for (const s of [-1, 1]) { m.box(s * 1.36 - 0.22, 0.08, -0.26, 0.44, 0.34, 0.52, DEEP); m.box(s * 1.36 - 0.2, 0.42, -0.24, 0.4, 0.06, 0.48, c); m.box(s * 1.56 - 0.05, 0.08, -0.28, 0.1, 1.25, 0.56, DEEP); m.box(s * 1.5 - 0.02, 0.5, -0.2, 0.04, 0.7, 0.4, lit(c, 1.1)); m.soft(s * 1.56, 1.38, 0, 0.08, 0.08, 0.08, GOLD, r) }
    const posts: V3[] = [[-1.65, 0, 1.3], [-0.6, 0, 1.3], [0.6, 0, 1.3], [1.65, 0, 1.3], [1.65, 0, -1.3], [-1.65, 0, -1.3]]
    for (const [x, , z] of posts) { m.tube([x, 0, z], [x, 0.05, z], 0.1, 0.08, 8, BRASS); m.tube([x, 0.05, z], [x, 0.72, z], 0.03, 0.03, 6, BRASS); m.soft(x, 0.76, z, 0.055, 0.055, 0.055, GOLD, r) }
    for (const [a, b] of [[0, 1], [2, 3], [3, 4], [5, 0]]) { const [p, q] = [posts[a], posts[b]], mid: V3 = [(p[0] + q[0]) / 2, 0.44, (p[2] + q[2]) / 2]; m.tube([p[0], 0.66, p[2]], mid, 0.03, 0.035, 6, hex('#a83a48')); m.tube(mid, [q[0], 0.66, q[2]], 0.035, 0.03, 6, hex('#a83a48')) }
    chandelier(m, 0, 2.7, 0, 0.75)
    return m } },
]
