import { rng } from '../../world/rng.ts'
import { Model } from '../models.ts'
import type { PieceArt } from '../pieces/index.ts'
import { hex, lit, mix, type RGB } from '../pixels.ts'
import type { Manner, RoomArt } from './house.ts'
import { card, CREAM, disc, FRAMES, GOLD, INK, IRON, lantern, letters, long, PACKS, row, some, tiles, upright, type V3 } from './kit.ts'

// The store of the blue lands: a boathouse on piles with the sea in the middle of it, its goods in boats, and an auction block that is nearly dry.

const OAKEN = hex('#8a6a48'), PLANK = hex('#8fa39c'), PALE = hex('#c4cdbd'), PILE = hex('#4a5a5c'), ROPE = hex('#d8c08a'), COPPER = hex('#5fb0a0')
/** What the walls and the boats are painted. */
const PAINT: [RGB, RGB][] = [['#3f8fa8', '#e0604a'], ['#e8e4d4', '#2f6fb8'], ['#4a6fae', '#f0c050'], ['#5aa890', '#f0ead8'], ['#7a86b8', '#e88a6a']].map(([a, b]) => [hex(a), hex(b)])
const paint = (seed: number) => PAINT[seed % PAINT.length]
/** Which tiles of the room with the counter are water, by how it is laid out, which its depth tells. */
export const pools = (h: number): [number, number, number, number][] => (h === 12 ? [[1, 4, 4, 7], [6, 4, 9, 7]] : [[4, 4, 10, 8]])
/** And of the room with the diving bell. */
export const DIVE: [number, number, number, number] = [2, 4, 5, 6]

export const tideManner = (seed: number): Manner => {
  const [c, trim] = paint(seed)
  return {
    wall: c, cap: PILE, stone: PILE, lamp: hex('#ffd890'), mat: [trim, c], step: PLANK, runner: trim, top: 2.7, low: 0.42,
    floor(m, a) {
      const { w, h, counter, look } = a
      if (FLOORS[look]) { FLOORS[look](m, a, c, trim); return }
      const r = rng(31), wet = counter ? pools(h) : look === 'hold' && a.name === 'dive' ? [DIVE] : []
      const isWet = (x: number, z: number) => wet.some(([a, b, d, e]) => x > a + 0.01 && x < d + 0.99 && z > b + 0.01 && z < e + 0.99)
      for (let x = 1; x < w - 1; x += 0.25) {
      let from = 1
      for (let z = 1; z <= h - 0.7; z += 0.05) {
        const end = z + 0.05 > h - 0.7
        if (isWet(x + 0.12, z) || end || z - from > 2.6 + r() * 1.2) { if (z - from > 0.1) m.box(x, -0.07 - r() * 0.012, from, 0.235, 0.075, z - from - 0.02, lit(look === 'hold' ? mix(OAKEN, TAR, 0.2 + r() * 0.5) : mix(PLANK, PALE, r() * 0.7), 0.88 + r() * 0.2)); while (isWet(x + 0.12, z) && z < h) z += 0.05; from = z }
      }
      }
      for (const [x0, z0, x1, z1] of wet) {
      m.box(x0, -0.32, z0 - 0.06, x1 + 1 - x0, 0.3, 0.06, PILE); m.box(x0 - 0.06, -0.32, z0, 0.06, 0.3, z1 + 1 - z0, PILE); m.box(x1 + 1, -0.32, z0, 0.06, 0.3, z1 + 1 - z0, PILE)
      for (const x of [x0, x1 + 1]) for (const z of [z0, z1 + 1]) { m.tube([x, -0.7, z], [x, 0.5, z], 0.1, 0.09, 8, PILE); m.tube([x, 0.4, z], [x, 0.44, z], 0.115, 0.115, 8, ROPE); m.tube([x, 0.5, z], [x, 0.52, z], 0.1, 0.06, 8, lit(PILE, 1.3)) }
      // Weeds along the edge.
      for (let i = 0; i < 14; i++) { const x = x0 + 0.2 + r() * (x1 - x0 + 0.6), z = r() < 0.5 ? z0 + 0.05 : z1 + 0.9; m.box(x, -0.3, z, 0.07, 0.12 + r() * 0.12, 0.05, lit(hex('#3f8a68'), 0.8 + r() * 0.4)) }
      }
    },
    back(m, a) {
      const { w, h, top, counter, look } = a
      if (BACKS[look]) { BACKS[look](m, a, c, trim); return }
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

/** The timbers and the top of a wall that isn't of clapboard, and what it is painted. */
function bare(m: Model, w: number, top: number, c: RGB, rail: RGB = PILE) { m.box(0, 0, 0.7, w, top, 0.3, c); m.box(0.7, top, 0.66, w - 1.4, 0.12, 0.42, rail) }
/** Boards laid as in a deck, or along the room. */
function deck(m: Model, w: number, h: number, a: RGB, b: RGB, seed: number, wide = 0.25) { const r = rng(seed); for (let x = 1; x < w - 1; x += wide) for (let z = 1; z < h - 0.72;) { const l = Math.min(1.4 + r() * 1.8, h - 0.7 - z); m.box(x, -0.05, z, wide - 0.012, 0.05, l - 0.015, lit(mix(a, b, r()), 0.92 + r() * 0.14)); z += l } }
/** A compass on the floor, with a point to each side. */
function compass(m: Model, x: number, z: number, k: number, ground: RGB, ink: RGB, bright: RGB) {
  for (const [q, c, y] of [[1, ink, 0.012], [0.95, ground, 0.014], [0.86, ink, 0.016], [0.84, ground, 0.018]] as [number, RGB, number][]) disc(m, x, y, z, k * q, c, undefined, 36, k * q)
  for (let i = 0; i < 16; i++) { const a = (i / 16) * Math.PI * 2; m.box(x + Math.cos(a) * k * 0.9 - 0.02, 0.018, z + Math.sin(a) * k * 0.9 - 0.02, 0.04, 0.004, 0.04, ink) }
  for (let i = 0; i < 8; i++) { const n = i < 4 ? i * 2 + 1 : (i - 4) * 2, a = (n / 8) * Math.PI * 2, far = k * (n % 2 ? 0.5 : 0.8), y = n % 2 ? 0.022 : 0.025, p = (b: number, l: number): V3 => [x + Math.cos(b) * l, y, z + Math.sin(b) * l], e = Math.PI / 8; m.tri([x, y, z], p(a, far), p(a - e, k * 0.2), n % 2 ? lit(ink, 1.3) : ink); m.tri([x, y, z], p(a + e, k * 0.2), p(a, far), n % 2 ? lit(bright, 0.85) : bright) }
  disc(m, x, 0.028, z, k * 0.09, GOLD, undefined, 12, k * 0.09)
}
/** A rug with a border, from its corner. */
const rug = (m: Model, x: number, z: number, w: number, d: number, c: RGB, rim: RGB) => { m.box(x, 0, z, w, 0.012, d, rim); m.box(x + 0.1, 0.004, z + 0.1, w - 0.2, 0.014, d - 0.2, c); m.box(x + 0.22, 0.008, z + 0.22, w - 0.44, 0.012, d - 0.44, rim); m.box(x + 0.26, 0.012, z + 0.26, w - 0.52, 0.01, d - 0.52, lit(c, 0.92)) }
const NAVY = hex('#24466e'), WHITEWASH = hex('#eef0e6'), TAR = hex('#4a3a34'), RED = hex('#7a3f2a')

type Draw = (m: Model, a: RoomArt, c: RGB, trim: RGB) => void
/** The floors that the rooms about the counter have, by their look: where they play, and the kitchen, the hold, the aquarium, the captain's cabin, the lamp room and the children's. */
const FLOORS: Record<string, Draw> = {
  mess(m, { w, h }, _, trim) { deck(m, w, h, hex('#c8b48a'), hex('#b39a70'), 5); compass(m, 4, h - 3.4, 2.5, hex('#f0e6cc'), NAVY, trim) },
  quay(m, { w, h }, c, trim) {
    deck(m, w, h, hex('#8fa39c'), hex('#aebcb0'), 6, 0.3)
    // A mat made of one long rope.
    for (let i = 0; i < 11; i++) disc(m, 4, 0.01 + i * 0.002, h - 3.5, 2.55 - i * 0.22, i % 4 === 1 ? trim : i % 4 === 3 ? c : lit(ROPE, i % 2 ? 0.95 : 1.05), undefined, 34, 2.25 - i * 0.195)
  },
  galley(m, { w, h }, _, trim) { tiles(m, w, h, 0.5, (i, j, r) => lit((i + j) % 2 ? hex('#f2efe4') : hex('#4f7fa8'), 0.94 + r() * 0.1)); rug(m, 1.6, h - 4.9, 4.4, 2.6, trim, CREAM) },
  nursery(m, { w, h }) {
    deck(m, w, h, hex('#d8c498'), hex('#c8b080'), 9, 0.32)
    // A sea of cloth with fish cut out of it.
    disc(m, 4, 0.008, 5.6, 2.9, hex('#6fc0d0'), undefined, 30, 2.1); disc(m, 4, 0.011, 5.6, 2.7, hex('#8fd4dc'), undefined, 30, 1.9)
    for (let i = 0; i < 7; i++) { const a = i * 0.9, x = 4 + Math.cos(a) * 2.2, z = 5.6 + Math.sin(a) * 1.5, k = 0.2, f = PACKS[(i * 3) % 7]; disc(m, x, 0.016, z, k, f, undefined, 10, k * 0.6); m.tri([x + k * 0.8, 0.017, z], [x + k * 1.7, 0.017, z + k * 0.6], [x + k * 1.7, 0.017, z - k * 0.6], lit(f, 0.85)) }
  },
  cabin(m, { w, h }) {
    const r = rng(8), k = 0.42
    for (let z = 1, j = 0; z < h - 0.72; z += k, j++) for (let x = 1, i = 0; x < w - 1.01; x += k, i++) { const c = lit(hex('#8a5638'), 0.86 + r() * 0.24), a = Math.min(k, w - 1 - x), b = Math.min(k, h - 0.7 - z); for (let n = 0; n < 2; n++) if ((i + j) % 2) m.box(x, -0.05, z + (n * b) / 2, a - 0.01, 0.05, b / 2 - 0.01, lit(c, n ? 1.06 : 1)); else m.box(x + (n * a) / 2, -0.05, z, a / 2 - 0.01, 0.05, b - 0.01, lit(c, n ? 0.94 : 1)) }
    rug(m, 5, 2.4, 5, 3.6, hex('#2f5a88'), hex('#d8b45a')); if (w > 15) rug(m, 16, 2.6, 5, 3.4, hex('#a8443c'), hex('#e8d8a8'))
  },
  lantern(m, { w, h }, _, trim) { tiles(m, w, h, 0.7, (i, j, r) => lit((i + j) % 2 ? hex('#e6e8de') : hex('#a8bcc4'), 0.95 + r() * 0.08)); compass(m, 7.5, 4.7, 1.72, hex('#f2efe0'), NAVY, trim); if (w > 15) compass(m, 18.5, 4.4, 1.9, trim, CREAM, NAVY) },
  deep(m, { w, h }) { tiles(m, w, h, 0.4, (i, j, r) => { const u = Math.sin(i * 0.5 + Math.sin(j * 0.7) * 1.2) + Math.sin(j * 0.9 - i * 0.2); return lit(u > 0.9 ? hex('#7fd0cc') : u > -0.3 ? hex('#3f94a8') : hex('#2a6a8a'), 0.9 + r() * 0.2) }) },
}
/** Panes let into a wall, with the sea behind them: lighter above, darker below, with weeds. */
function sea(m: Model, x0: number, x1: number, y0: number, y1: number, r: () => number) {
  const n = 5, k = (y1 - y0) / n; for (let i = 0; i < n; i++) m.box(x0, y0 + i * k, 1.0, x1 - x0, k, 0.012, mix(hex('#134a74'), hex('#2f86a6'), (i / (n - 1)) ** 1.3), 'glow')
  for (let i = 0; i < (x1 - x0) * 1.6; i++) { const x = x0 + 0.1 + r() * (x1 - x0 - 0.2), t = 0.25 + r() * (y1 - y0) * 0.45, c = lit(some(r, [hex('#2f8f78'), hex('#3a7a9a'), hex('#8a4f8a')]), 0.8 + r() * 0.3); m.quad([x - 0.05, y0, 1.016], [x + 0.05, y0, 1.016], [x + 0.03, y0 + t * 0.6, 1.016], [x - 0.07, y0 + t * 0.6, 1.016], c, 'glow'); m.tri([x - 0.07, y0 + t * 0.6, 1.016], [x + 0.03, y0 + t * 0.6, 1.016], [x + 0.04, y0 + t, 1.016], c, 'glow') }
}
/** The walls behind, by the same names. */
const BACKS: Record<string, Draw> = {
  mess(m, { w, top }, c, trim) {
    const r = rng(12 + w); bare(m, w, top, lit(CREAM, 0.94)); for (let x = 1; x < w - 1; x += 0.3) m.box(x, 0, 0.99, 0.288, 0.92, 0.05, lit(c, 0.88 + r() * 0.16)); m.box(1, 0.92, 0.98, w - 2, 0.07, 0.12, lit(PALE, 1.05)); for (let x = 1.6; x < w - 1; x += 1.2) m.box(x, 0.99, 0.99, 0.05, top - 1, 0.03, lit(CREAM, 0.82))
    m.box(1, top - 0.42, 0.99, w - 2, 0.2, 0.05, trim); for (let i = 0; i < (w - 2) * 2; i++) m.box(1.1 + i * 0.5, top - 0.38, 1.04, 0.2, 0.12, 0.006, CREAM)
    for (const x of [1.0, w - 1.12]) m.box(x, 0, 0.98, 0.14, top, 0.14, PILE)
  },
  quay(m, { w, top }, c, trim) {
    const r = rng(14 + w), n = 9; bare(m, w, top, lit(c, 0.7)); for (let j = 0; j < n; j++) m.box(1, (j * top) / n, 0.98, w - 2, top / n - 0.02, 0.05 + (j % 2) * 0.012, lit(j < 3 ? mix(c, NAVY, 0.55) : j === 3 ? CREAM : mix(c, WHITEWASH, 0.25), 0.9 + r() * 0.16))
    // Ribs, as if the wall were the side of somebody's boat; and an awning over it.
    for (const x of [1.06, w - 1.06]) { m.tube([x, 0, 1.0], [x, top * 0.6, 1.02], 0.1, 0.085, 7, hex('#8a6a48')); m.tube([x, top * 0.6, 1.02], [x, top, 1.12], 0.085, 0.07, 7, hex('#8a6a48')) }
    for (let i = 0; i < (w - 2) * 3; i++) { const x = 1 + i / 3, q = i % 2 ? CREAM : trim; m.quad([x, top - 0.3, 1.42], [x + 1 / 3, top - 0.3, 1.42], [x + 1 / 3, top, 1.0], [x, top, 1.0], q); m.tri([x, top - 0.3, 1.42], [x + 1 / 6, top - 0.42, 1.43], [x + 1 / 3, top - 0.3, 1.42], lit(q, 0.92)) }
  },
  galley(m, { w, top }, _, trim) {
    const r = rng(16), k = 0.32; bare(m, w, top, hex('#f0e8d2'))
    for (let j = 0; j < 5; j++) for (let x = 1, i = 0; x < w - 1.01; x += k, i++) { const a = Math.min(k, w - 1 - x) - 0.014, y = j * k, n = Math.floor(r() * 5), u = x + a / 2; m.box(x, y, 0.99, a, k - 0.014, 0.025, lit(hex('#f4f2ea'), 0.95 + r() * 0.05)); if (a < 0.2) continue; const ink = hex('#3f74ac'); if (n < 2) disc(m, u, y + k / 2, 1.018, 0.07, ink, undefined, 6); else if (n === 2) { m.tri([u - 0.09, y + 0.09, 1.018], [u + 0.09, y + 0.09, 1.018], [u, y + 0.23, 1.018], ink); m.box(u - 0.1, y + 0.06, 1.016, 0.2, 0.025, 0.004, ink) } else if (n === 3) for (const s of [-1, 1]) for (const q of [-1, 1]) m.box(u + s * 0.1 - 0.02, y + k / 2 + q * 0.1 - 0.025, 1.016, 0.04, 0.04, 0.004, ink) }
    m.box(1, 1.6, 0.98, w - 2, 0.07, 0.1, trim); m.box(1, top - 0.2, 0.98, w - 2, 0.2, 0.12, OAKEN); for (let x = 1.3; x < w - 1.2; x += 1.6) m.box(x, top - 0.34, 0.98, 0.16, 0.2, 0.5, OAKEN)
  },
  hold(m, { w, top }) {
    const r = rng(18 + w); bare(m, w, top, lit(TAR, 0.8)); for (let j = 0; j < 9; j++) for (let x = 1; x < w - 1;) { const l = Math.min(1.2 + r() * 1.6, w - 1 - x); m.box(x, (j * top) / 9, 0.98, l - 0.015, top / 9 - 0.018, 0.04, lit(mix(TAR, hex('#7a5a44'), r() * 0.8), 0.9 + r() * 0.2)); x += l }
    // The ship's ribs, which come over.
    for (let x = 1.05; x < w - 0.9; x += (w - 2.1) / Math.max(2, Math.round((w - 2) / 2.33))) { const p: V3[] = [[x, 0, 1.03], [x, top * 0.55, 1.06], [x, top * 0.86, 1.2], [x, top + 0.02, 1.5]]; for (let i = 0; i < 3; i++) m.tube(p[i], p[i + 1], 0.12 - i * 0.012, 0.11 - i * 0.012, 6, lit(hex('#6a4c3a'), 1.05)) }
    for (let i = 0; i < 5; i++) { const x = 1.3 + r() * (w - 2.6), y = 0.2 + r() * 0.6; for (let j = 0; j < 4; j++) m.soft(x + r() * 0.24, y + r() * 0.2, 1.03, 0.045, 0.045, 0.03, hex('#c8c4b0'), r, 0, undefined, 14, 1) }
  },
  nursery(m, { w, top }) {
    bare(m, w, top, hex('#a8dce4')); disc(m, w * 0.78, top - 0.62, 1.012, 0.3, hex('#ffe08a'), 'glow', 18); for (let i = 0; i < 10; i++) { const a = (i / 10) * Math.PI * 2; m.tri([w * 0.78 + Math.cos(a - 0.14) * 0.35, top - 0.62 + Math.sin(a - 0.14) * 0.35, 1.012], [w * 0.78 + Math.cos(a + 0.14) * 0.35, top - 0.62 + Math.sin(a + 0.14) * 0.35, 1.012], [w * 0.78 + Math.cos(a) * 0.5, top - 0.62 + Math.sin(a) * 0.5, 1.012], hex('#ffd05a')) }
    for (const [x, y, k] of [[w * 0.24, top - 0.5, 0.2], [w * 0.5, top - 0.75, 0.16]]) for (const [u, q] of [[-1, 0.75], [0, 1.1], [1, 0.8]]) disc(m, x + u * k, y, 1.012 + q * 0.002, k * q, WHITEWASH, undefined, 12)
    // Waves cut out of board, one row before the other.
    for (let j = 0; j < 3; j++) { const c = [hex('#5fb8cc'), hex('#3f94b8'), hex('#2f6f9c')][j], y = 1.15 - j * 0.34, z = 1.02 + j * 0.05, k = 0.5; m.box(1, 0, z - 0.03, w - 2, y, 0.03, c); for (let x = 1 + (j % 2) * 0.12; x < w - 1.4; x += k) { m.tri([x, y - 0.01, z], [x + k, y - 0.01, z], [x + k * 0.72, y + 0.19, z], c); m.tri([x + k * 0.5, y + 0.12, z + 0.003], [x + k * 0.8, y + 0.1, z + 0.003], [x + k * 0.72, y + 0.19, z + 0.003], WHITEWASH) } }
    for (const x of [1.0, w - 1.12]) m.box(x, 0, 0.98, 0.14, top, 0.2, hex('#e8e0c8'))
  },
  cabin(m, a) {
    const { w, top, open } = a
    const wood = RED, gilt = hex('#d8b45a'), n = Math.round((w - 2) / 1.3), k = (w - 2) / n; bare(m, w, top, lit(wood, 0.82), wood)
    m.box(1, 0, 0.99, w - 2, 0.1, 0.09, lit(wood, 1.2)); m.box(1, 0.9, 0.99, w - 2, 0.06, 0.07, gilt); m.box(1, top - 0.16, 0.98, w - 2, 0.1, 0.12, gilt)
    for (let i = 0; i < n; i++) for (const [y0, y1] of [[0.18, 0.8], [1.08, top - 0.28]]) { const x = 1 + i * k + 0.09; if (w > 11 && x + k > 5.4 && x < 9.8) continue; m.box(x, y0, 0.99, k - 0.18, y1 - y0, 0.035, lit(wood, 1.12)); m.box(x + 0.07, y0 + 0.07, 1.02, k - 0.32, y1 - y0 - 0.14, 0.012, y0 < 1 ? lit(wood, 0.95) : hex('#35547a')); if (y0 > 1) for (let j = 0; j < 3; j++) disc(m, x + (k - 0.18) / 2, y0 + 0.32 + j * 0.42, 1.034, 0.05, gilt, undefined, 6) }
    if (!open || w < 11) return
    // What is over a ship's stern: a carved board, with a lantern at either end.
    const mid = 7.5, half = 4.2, up = (u: number) => top + 0.12 + Math.cos((u / half) * Math.PI * 0.5) * 1.0
    for (let i = 0; i < 14; i++) { const a = -half + (i / 14) * half * 2, b = -half + ((i + 1) / 14) * half * 2; m.quad([mid + a, top + 0.1, 0.98], [mid + b, top + 0.1, 0.98], [mid + b, up(b), 0.98], [mid + a, up(a), 0.98], lit(hex('#2f5a88'), 0.95 + (i % 2) * 0.06)); m.tube([mid + a, up(a), 0.98], [mid + b, up(b), 0.98], 0.075, 0.075, 6, gilt) }
    for (const s of [-1, 1]) { m.box(mid + s * half - 0.05, top, 0.9, 0.1, 0.7, 0.1, wood); m.box(mid + s * half - 0.14, top + 0.7, 0.84, 0.28, 0.05, 0.24, gilt); m.box(mid + s * half - 0.1, top + 0.75, 0.88, 0.2, 0.32, 0.18, hex('#ffe0a0'), 'glow'); m.spire(mid + s * half - 0.15, top + 1.07, 0.83, 0.3, 0.28, 0.22, gilt); for (let i = 0; i < 7; i++) { const a = i * 0.75, q = 0.42 - i * 0.05; m.tube([mid + s * (2.0 + Math.cos(a) * q), top + 0.52 + Math.sin(a) * q * 0.7, 1.02], [mid + s * (2.0 + Math.cos(a + 0.75) * (q - 0.05)), top + 0.52 + Math.sin(a + 0.75) * (q - 0.05) * 0.7, 1.02], 0.05, 0.045, 5, gilt) } }
    const word = ['THE DRY SOCK', 'SEA LEGS', 'THE LATE TIDE', 'SALTY MARGARET', 'NOT MY BOAT'][a.seed % 5]; letters(m, word, mid - long(word, 0.05) / 2, top + 0.34, 1.0, 0.05, gilt)
  },
  lantern(m, { w, top, open }, _, trim) {
    bare(m, w, top, hex('#e2e8e2'), trim); m.box(1, 0, 0.99, w - 2, 0.62, 0.05, lit(trim, 0.92)); m.box(1, 0.62, 0.98, w - 2, 0.07, 0.12, WHITEWASH)
    // Windows all the way round, with the sea far down at night, and other lights on it.
    const r = rng(21), n = Math.round((w - 2) / 1.45), k = (w - 2) / n; for (let i = 0; i < n; i++) { const x = 1 + i * k + 0.09, a = k - 0.18; m.box(x, 0.82, 1.0, a, top - 1.04, 0.012, hex('#2a3f78'), 'glow'); m.box(x, 0.82, 1.01, a, 0.55, 0.006, hex('#1f5f8c'), 'glow'); m.box(x, 1.37, 1.012, a, 0.09, 0.005, hex('#5a6ab0'), 'glow'); for (let j = 0; j < 5; j++) m.box(x + r() * (a - 0.04), 1.6 + r() * (top - 1.95), 1.014, 0.03, 0.03, 0.004, hex('#fff2c0'), 'glow'); for (let j = 0; j < 3; j++) m.box(x + r() * (a - 0.24), 0.9 + r() * 0.4, 1.017, 0.2, 0.02, 0.004, hex('#4a9ac0'), 'glow'); if (i % 3 === 1) m.box(x + a * 0.6, 1.33, 1.02, 0.05, 0.05, 0.004, hex('#ff9a5a'), 'glow'); m.box(x + a / 2 - 0.015, 0.82, 1.0, 0.03, top - 1.04, 0.03, COPPER); m.box(x, 1.62, 1.0, a, 0.03, 0.03, COPPER); for (const q of [x - 0.06, x + a]) m.box(q, 0.78, 1.0, 0.06, top - 0.96, 0.05, COPPER) }
    if (!open || w < 11) return
    // The ribs of a dome of glass, and a vane.
    const mid = 7.5, half = 3.2; for (let j = 0; j < 7; j++) { const q = (j - 3) / 3, p = (t: number): V3 => [mid + q * half * Math.cos(t), top + 0.1 + Math.sin(t) * 1.35, 0.92]; for (let i = 0; i < 7; i++) m.tube(p((i / 7) * Math.PI * 0.5), p(((i + 1) / 7) * Math.PI * 0.5), 0.045, 0.045, 5, COPPER) } for (const t of [0.45, 0.95]) m.tube([mid - half * Math.cos(t), top + 0.1 + Math.sin(t) * 1.35, 0.92], [mid + half * Math.cos(t), top + 0.1 + Math.sin(t) * 1.35, 0.92], 0.03, 0.03, 5, COPPER); m.tube([mid, top + 1.4, 0.92], [mid, top + 1.9, 0.92], 0.03, 0.02, 5, GOLD)
  },
  deep(m, { w, top }) {
    const r = rng(23 + w), n = Math.max(2, Math.round((w - 2) / 2.6)), k = (w - 2) / n; bare(m, w, top, hex('#2a5a74'), COPPER); sea(m, 1, w - 1, 0.42, top - 0.12, r); m.box(1, 0, 0.98, w - 2, 0.42, 0.14, hex('#2a4a5c')); m.box(1, 0.42, 0.98, w - 2, 0.06, 0.2, COPPER)
    for (let i = 0; i <= n; i++) { const x = Math.max(1.09, Math.min(w - 1.09, 1 + i * k)); m.tube([x, 0, 1.1], [x, top, 1.1], 0.1, 0.1, 8, COPPER); for (let y = 0.6; y < top; y += 0.42) m.soft(x, y, 1.2, 0.028, 0.028, 0.02, lit(COPPER, 1.35), r, 0, undefined, 14, 1) } m.box(1, top - 0.16, 0.98, w - 2, 0.1, 0.2, COPPER)
  },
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
  // What is behind the counter: lockers with a net before them, for the stock that has to stay dry.
  { piece: 'tide lockers', model: (_, seed) => {
    const m = new Model(), r = rng(seed + 21), [c, trim] = paint(seed); m.box(-0.93, 0, -0.38, 1.86, 1.42, 0.05, lit(PILE, 0.8)); for (const x of [-0.95, -0.03, 0.89]) m.box(x, 0, -0.38, 0.06, 1.42, 0.42, OAKEN)
    for (const y of [0.04, 0.48, 0.92, 1.38]) { m.box(-0.95, y, -0.38, 1.9, 0.05, 0.42, OAKEN); if (y < 1.3) for (const x of [-0.87, 0.05]) { if (r() < 0.75) row(m, x, y + 0.05, -0.32, 0.8, r, PACKS, 0.24, 0.32); else for (let i = 0; i < 3; i++) m.box(x + 0.04 + i * 0.25, y + 0.05, -0.3, 0.22, 0.24, 0.26, lit(CREAM, 0.8 + r() * 0.2)) } }
    m.box(-0.8, 1.43, -0.3, 0.5, 0.26, 0.3, mix(c, CREAM, 0.4)); m.tube([-0.82, 1.7, -0.15], [-0.28, 1.7, -0.15], 0.1, 0.1, 8, trim); m.tube([0.1, 1.43, -0.15], [0.1, 1.62, -0.15], 0.13, 0.13, 10, lit(ROPE, 0.95)); m.tube([0.1, 1.62, -0.15], [0.1, 1.68, -0.15], 0.14, 0.05, 10, lit(ROPE, 1.1)); for (let i = 0; i < 2; i++) m.box(0.42 + i * 0.05, 1.43 + i * 0.12, -0.3, 0.36, 0.11, 0.3, PACKS[(seed + i * 2) % 7])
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
