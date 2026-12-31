import { eye, hoop, type Part, part, puffs, turned } from '../../towns/kit.ts'
import { Model } from '../../models.ts'
import { hex, lit, mix, type RGB } from '../../pixels.ts'
import { cat, catHead } from '../homely.ts'
import { candle, CREAM, disc, FRAMES, GOLD, INK, join, letters, long, PACKS, sign, some, upright, type V3 } from '../kit.ts'
import { type Odd, RED, shelves, stool, TAU, WHITE } from './kit.ts'

// What stands in the shops of the heath alone (world/shops/lands/heath.ts): wool, and what has been made of it; tea; and sheep who have got in.
// All of them are called `heath …`, so as not to be mistaken for another land's.

const mid = () => 0.5, FLEECE = hex('#fffaf0'), FACE = hex('#6a5560'), STRAW = hex('#d8b468'), STONE = hex('#a79ca8'), IRON = hex('#47414e'), FIRE = hex('#ff9a3a'), PINE = hex('#a9805a'), OAK = hex('#7a5640'), SKY = hex('#7d6cae')
/** Wools, as they lie about. */
const WOOLS = ['#b0609c', '#f0c070', '#4f8f9c', '#c8563f', '#6f8a4a', '#6a5aa8', '#e8c0d8', '#a8d8c8', '#f0e0c0'].map(hex)
/** A soft thing of few faces, for what is small or comes in heaps. */
const puff = (m: Model, x: number, y: number, z: number, rx: number, ry: number, rz: number, c: RGB) => m.soft(x, y, z, rx, ry, rz, c, mid, 0, undefined, 14, 1)
/** A small ball of wool, with a few turns of thread about it. */
const skein = (m: Model, x: number, y: number, z: number, k: number, c: RGB) => { puff(m, x, y, z, k, k, k, c); hoop(m, x, y, z, k * 0.98, k * 0.09, lit(c, 1.18), true, 9); hoop(m, x, y, z, k * 0.98, k * 0.09, lit(c, 0.84), false, 9) }
/** Stripes along a way: each step a piece of it, so wide to either side, seen from both. */
function ribbon(m: Model, way: V3[], side: V3, wide: number, colors: RGB[], step = 0.16) {
  let n = 0
  for (let i = 1; i < way.length; i++) {
    const a = way[i - 1], b = way[i], k = Math.max(1, Math.round(Math.hypot(b[0] - a[0], b[1] - a[1], b[2] - a[2]) / step)), at = (u: number, s: number): V3 => [a[0] + (b[0] - a[0]) * u + side[0] * s, a[1] + (b[1] - a[1]) * u + side[1] * s, a[2] + (b[2] - a[2]) * u + side[2] * s]
    for (let j = 0; j < k; j++, n++) { const c = colors[n % colors.length], p = at(j / k, -wide), q = at(j / k, wide), r = at((j + 1) / k, wide), s = at((j + 1) / k, -wide); m.quad(p, q, r, s, c); m.quad(q, p, s, r, c) }
  }
}
/** Pieces of cloth sewn together over a surface that is told by how far along and how far down it one is; some of them have a card's picture on them. Seen from the side they are told from. */
function patches(m: Model, nx: number, ny: number, at: (u: number, v: number, o: number) => V3, r: () => number, cards = 0.3) {
  for (let j = 0; j < ny; j++) for (let i = 0; i < nx; i++) {
    const c = some(r, WOOLS), f = (a: number, b: number, k: number, o: number, c: RGB) => m.quad(at((i + a) / nx, (j + 1 - b) / ny, o), at((i + 1 - a) / nx, (j + 1 - b) / ny, o), at((i + 1 - a) / nx, (j + k) / ny, o), at((i + a) / nx, (j + k) / ny, o), c)
    f(0, 0, 0, 0, lit(c, 0.92 + r() * 0.16))
    if (r() < cards) { const d = some(r, FRAMES.slice(0, 5)); f(0.2, 0.12, 0.12, 0.006, INK); f(0.25, 0.16, 0.16, 0.01, d); f(0.31, 0.5, 0.24, 0.014, mix(d, WHITE, 0.55)) } else if (r() < 0.4) f(0.3, 0.3, 0.3, 0.006, lit(some(r, WOOLS), 1.05))
  }
}

/** A sheep's body, looking south, with its feet on the floor at 0. */
function fleece(m: Model, k: number, coat: (i: number) => RGB = () => FLEECE) {
  for (const x of [-1, 1]) for (const z of [-0.2, 0.2]) { m.tube([x * 0.13 * k, 0.25 * k, z * k], [x * 0.13 * k, 0.03 * k, z * k], 0.045 * k, 0.04 * k, 6, FACE); puff(m, x * 0.13 * k, 0.03 * k, (z + 0.02) * k, 0.055 * k, 0.035 * k, 0.065 * k, lit(FACE, 0.7)) }
  puff(m, 0, 0.44 * k, 0, 0.25 * k, 0.22 * k, 0.34 * k, coat(0))
  for (let i = 0; i < 18; i++) { const a = i * 2.4, u = 1 - (i / 17) * 1.75, w = Math.sqrt(Math.max(0, 1 - u * u)); puff(m, Math.cos(a) * 0.22 * w * k, (0.45 + u * 0.19) * k, Math.sin(a) * 0.32 * w * k, 0.12 * k, 0.11 * k, 0.12 * k, lit(coat(i), 0.95 + (i % 3) * 0.04)) }
}
/** Its head, about its middle, looking south. */
function muzzle(m: Model, k: number, o: { cap?: RGB; shut?: boolean; face?: RGB } = {}) {
  const c = o.face ?? FACE
  m.soft(0, 0, 0, 0.13 * k, 0.16 * k, 0.15 * k, c, mid); m.soft(0, -0.06 * k, 0.11 * k, 0.095 * k, 0.085 * k, 0.09 * k, lit(c, 1.28), mid)
  for (const s of [-1, 1]) { m.tube([s * 0.1 * k, 0.05 * k, -0.02 * k], [s * 0.28 * k, -0.02 * k, 0], 0.05 * k, 0.03 * k, 6, c); m.box(s * 0.03 * k - 0.01 * k, -0.05 * k, 0.195 * k, 0.022 * k, 0.022 * k, 0.01 * k, INK); if (o.shut) m.box(s * 0.075 * k - 0.045 * k, 0.03 * k, 0.13 * k, 0.09 * k, 0.018 * k, 0.03 * k, INK); else eye(m, s * 0.075 * k, 0.04 * k, 0.135 * k, 0.048 * k) }
  if (o.cap) { m.tube([0, 0.12 * k, -0.02 * k], [0.03 * k, 0.3 * k, -0.05 * k], 0.15 * k, 0.06 * k, 10, o.cap); m.tube([0, 0.09 * k, -0.02 * k], [0, 0.15 * k, -0.02 * k], 0.165 * k, 0.165 * k, 10, CREAM); puff(m, 0.035 * k, 0.34 * k, -0.055 * k, 0.06 * k, 0.06 * k, 0.06 * k, CREAM) }
  else for (const [x, y, z] of [[0, 0.15, 0], [-0.08, 0.12, -0.03], [0.08, 0.12, -0.03]]) puff(m, x * k, y * k, z * k, 0.08 * k, 0.065 * k, 0.08 * k, FLEECE)
}
/** How a jaw goes round, and rests now and then. */
const chews = (t: number, off = 0) => ((t + off) % 7 < 5 ? Math.sin((t + off) * 6) : 0)
/** A flame that stands at a spot. */
const flame = (at: V3, k: number, off: number): Part => part(at, m => { for (const [w, h, c, z] of [[0.13, 0.34, FIRE, 0], [0.08, 0.22, hex('#ffe07a'), 0.03]] as [number, number, RGB, number][]) { m.tri([-w * k, 0, z], [w * k, 0, z], [0, h * k, z], c, 'glow'); m.tri([-w * k, 0, z], [0, -h * k * 0.2, z], [w * k, 0, z], c, 'glow') } }, (o, t) => { o.scale.set(1 + Math.sin(t * 9 + off) * 0.18, 1 + Math.sin(t * 13 + off * 2) * 0.25, 1); o.position.x += Math.sin(t * 7 + off) * 0.02 })
const sock = (m: Model, x: number, y: number, z: number, k: number, c: RGB, d: RGB) => { m.box(x - 0.055 * k, y - 0.3 * k, z, 0.11 * k, 0.3 * k, 0.035 * k, c); m.box(x - 0.055 * k, y - 0.36 * k, z, 0.2 * k, 0.11 * k, 0.035 * k, c); m.box(x - 0.062 * k, y - 0.06 * k, z - 0.003, 0.124 * k, 0.06 * k, 0.042 * k, d); m.box(x + 0.09 * k, y - 0.36 * k, z - 0.003, 0.06 * k, 0.11 * k, 0.041 * k, d); m.box(x - 0.056 * k, y - 0.2 * k, z - 0.002, 0.112 * k, 0.04 * k, 0.039 * k, d) }
const cup = (m: Model, x: number, y: number, z: number, c: RGB, k = 1) => { m.tube([x, y, z], [x, y + 0.012, z], 0.075 * k, 0.085 * k, 9, lit(c, 1.1)); m.tube([x, y + 0.012, z], [x, y + 0.085 * k, z], 0.035 * k, 0.055 * k, 8, c); m.tube([x, y + 0.08 * k, z], [x, y + 0.087 * k, z], 0.045 * k, 0.045 * k, 8, hex('#a8683a')) }
const glass = (at: V3, paint: (m: Model) => void) => part(at, paint, () => {}, 0.22)

/** What a sheep knows of a table for cards, each on its own side of it. */
const PLAYERS: [number, RGB | undefined][] = [[-1, RED], [1, undefined]]

export const HEATH: Record<string, Odd> = {
  // The longest scarf there is: from a chair that rocks by itself, over the floor, up the wall and out of the window. Three tiles by two, with a round window in the wall behind its middle.
  'heath scarf': {
    still(m, _, r) {
      const c = [WOOLS[0], CREAM, WOOLS[1], WOOLS[2], CREAM, WOOLS[3]], side: V3 = [1, 0, 0]
      ribbon(m, [[0.12, 1.5, -1.15], [0.12, 1.5, -0.72], [0.12, 1.4, -0.68], [0.12, 0.12, -0.6], [0.14, 0.03, -0.42]], side, 0.2, c); ribbon(m, [[0.14, 0.03, -0.42], [0.14, 0.03, 0.1]], side, 0.2, c)
      // Where it has been folded for the time being: that was in spring.
      for (let i = 0; i < 9; i++) m.box(0.42 + (i % 2) * 0.05, 0.02 + i * 0.062, -0.12 + (i % 3) * 0.02, 0.88 - (i % 2) * 0.04, 0.058, 0.62, c[i % 6]); for (let i = 0; i < 9; i += 2) for (let j = 0; j < 8; j++) m.box(1.3, 0.03 + i * 0.062, -0.08 + j * 0.075, 0.07, 0.03, 0.03, c[(i + 2) % 6])
      ribbon(m, [[0.45, 0.05, 0.62], [-0.1, 0.03, 0.78], [-0.62, 0.03, 0.74]], [0, 0, 1], 0.17, c); ribbon(m, [[-0.62, 0.03, 0.62], [-0.64, 0.52, 0.42]], side, 0.17, c)
      m.tube([-1.32, 0, 0.62], [-1.32, 0.3, 0.62], 0.17, 0.21, 9, STRAW); for (let i = 0; i < 4; i++) skein(m, -1.32 + Math.cos(i * 2.1) * 0.09, 0.34 + (i % 2) * 0.07, 0.62 + Math.sin(i * 2.1) * 0.09, 0.1, some(r, WOOLS))
    },
    parts: (_, r) => {
      const coat = Math.floor(r() * 5)
      return [
        part([-0.68, 0, 0], m => {
          for (const s of [-1, 1]) { const p: V3[] = [[s * 0.3, 0.13, 0.52], [s * 0.3, 0.05, 0.28], [s * 0.3, 0.03, 0], [s * 0.3, 0.05, -0.28], [s * 0.3, 0.16, -0.54]]; for (let i = 1; i < 5; i++) m.tube(p[i - 1], p[i], 0.035, 0.035, 6, OAK); for (const z of [-0.26, 0.26]) m.tube([s * 0.3, 0.05, z], [s * 0.27, 0.42, z], 0.03, 0.03, 6, PINE); m.tube([s * 0.28, 0.42, -0.26], [s * 0.3, 1.22, -0.44], 0.035, 0.03, 6, PINE); m.box(s * 0.31 - 0.04, 0.66, -0.32, 0.08, 0.045, 0.62, PINE); m.tube([s * 0.31, 0.42, 0.26], [s * 0.31, 0.67, 0.26], 0.025, 0.025, 5, PINE) }
          m.box(-0.32, 0.4, -0.3, 0.64, 0.06, 0.6, PINE); m.soft(0, 0.5, 0, 0.29, 0.08, 0.28, WOOLS[5], mid); for (let i = 0; i < 4; i++) m.tube([-0.2 + i * 0.13, 0.46, -0.28], [-0.2 + i * 0.13, 1.14, -0.42], 0.018, 0.018, 4, PINE); m.box(-0.31, 1.1, -0.47, 0.62, 0.16, 0.06, PINE); m.box(-0.29, 0.62, -0.36, 0.58, 0.34, 0.02, WOOLS[2])
          m.box(-0.17, 0.57, 0.02, 0.34, 0.07, 0.3, WOOLS[3])
        }, (o, t) => { o.rotation.x = Math.sin(t * 1.9) * 0.09 }),
        ...[-1, 1].map(s => part([-0.68 + s * 0.1, 0.72, 0.18], m => { m.tube([s * 0.13, 0.13, 0.05], [-s * 0.17, -0.05, 0.05], 0.014, 0.01, 5, GOLD); puff(m, s * 0.14, 0.14, 0.05, 0.032, 0.032, 0.032, RED) }, (o, t) => { o.rotation.z = s * Math.sin(t * 9) * 0.22; o.position.y += Math.sin(t * 1.9) * 0.03 })),
        part([0.86, 0.59, 0.2], m => cat(m, 0, 0, 0, 0.66, coat, 'lies', true, true), (o, t) => o.scale.set(1, 1 + (Math.sin(t * 1.6) + 1) * 0.05, 1)), part([0.69, 0.83, 0.27], m => catHead(m, 0, 0, 0, 0.72, coat, true), (o, t) => { o.position.y += Math.sin(t * 1.6 - 0.6) * 0.008; o.rotation.z = 0.05 }),
      ]
    },
  },
  // Somebody woolly who waits for their turn. One tile.
  'heath queue': {
    still(m) { m.box(-0.42, 0, -0.42, 0.84, 0.02, 0.84, WOOLS[2]); m.box(-0.36, 0.02, -0.36, 0.72, 0.006, 0.72, CREAM) },
    parts: () => [
      part([0, 0.02, -0.02], m => { fleece(m, 1.15); m.tube([0, 0.42, 0.24], [0, 0.5, 0.3], 0.2, 0.17, 10, WOOLS[3]); m.box(-0.11, 0.2, 0.36, 0.22, 0.2, 0.09, STRAW); for (let i = 0; i < 3; i++) m.box(-0.09 + i * 0.06, 0.32, 0.37 + i * 0.02, 0.1, 0.16, 0.01, FRAMES[i + 1]) }, (o, t) => { o.rotation.y = 0.42; o.scale.set(1, 1 + Math.sin(t * 1.5) * 0.012, 1) }),
      part([0.14, 0.84, 0.32], m => { muzzle(m, 1.2); m.box(-0.16, -0.12, 0.27, 0.13, 0.18, 0.012, WHITE); letters(m, '9', -0.13, -0.09, 0.286, 0.022, RED) }, (o, t) => { const u = Math.floor(t / 3.1) % 4; o.rotation.y = 0.42 + (u === 1 ? 0.6 : u === 3 ? -0.7 : 0); o.position.x += chews(t) * 0.012; o.position.y += Math.abs(chews(t)) * 0.01 }),
    ],
  },
  // A hearth with a kettle. Two tiles along the wall.
  'heath hearth': {
    still(m, _, r) {
      m.box(-0.94, 0, -0.42, 1.88, 1.18, 0.5, STONE, 'brick'); m.box(-0.62, 1.3, -0.42, 1.24, 1.24, 0.36, lit(STONE, 0.94), 'brick'); m.box(-0.5, 0.06, 0.085, 1.0, 0.84, 0.006, hex('#2a1c24')); for (let i = 0; i < 7; i++) { const a = (i / 6) * Math.PI; m.box(-Math.cos(a) * 0.5 - 0.08, 0.74 + Math.sin(a) * 0.24, 0.08, 0.17, 0.15, 0.05, lit(STONE, 1.05 + (i % 2) * 0.1)) } m.box(-0.8, 0, 0.06, 1.6, 0.06, 0.42, lit(STONE, 0.8), 'brick')
      m.box(-0.42, 0.06, 0.1, 0.84, 0.07, 0.24, hex('#ff7a2a'), 'glow'); for (const [x, a] of [[-0.24, 0.2], [0.04, -0.25], [0.26, 0.15]]) m.tube([x - 0.18, 0.15, 0.2 + a * 0.4], [x + 0.18, 0.17, 0.2 - a * 0.4], 0.055, 0.05, 7, hex('#6a4030')); for (const s of [-1, 1]) { m.tube([s * 0.48, 0.06, 0.34], [s * 0.48, 0.3, 0.34], 0.022, 0.022, 5, IRON); puff(m, s * 0.48, 0.33, 0.34, 0.04, 0.04, 0.04, GOLD) }
      // The mantel: candles, a clock, somebody's trophy for knitting, and the stockings.
      m.box(-1.0, 1.18, -0.42, 2.0, 0.08, 0.64, OAK); m.box(-1.0, 1.06, 0.12, 2.0, 0.12, 0.02, WOOLS[3]); for (let i = 0; i < 13; i++) m.tri([-1.0 + i * 0.154, 1.06, 0.145], [-0.846 + i * 0.154, 1.06, 0.145], [-0.923 + i * 0.154, 0.97, 0.145], i % 2 ? CREAM : WOOLS[3])
      candle(m, -0.86, 1.26, 0.04, 0.2); candle(m, 0.88, 1.26, 0.04, 0.14); m.tube([-0.58, 1.26, 0], [-0.58, 1.33, 0], 0.1, 0.03, 8, GOLD); m.tube([-0.58, 1.33, 0], [-0.58, 1.52, 0], 0.03, 0.11, 8, GOLD); for (const s of [-1, 1]) m.tube([-0.58, 1.44, 0], [-0.58 + s * 0.12, 1.78, 0.04], 0.01, 0.008, 4, PINE); skein(m, 0.56, 1.36, 0, 0.1, WOOLS[2])
      // Over it the first card that was ever sold here, in wool.
      m.box(-0.27, 1.5, -0.07, 0.54, 0.74, 0.04, GOLD); m.box(-0.23, 1.54, -0.03, 0.46, 0.66, 0.006, INK); m.box(-0.2, 1.57, -0.024, 0.4, 0.6, 0.006, WOOLS[4]); m.box(-0.16, 1.82, -0.018, 0.32, 0.29, 0.006, hex('#a8d0e8')); m.box(-0.16, 1.61, -0.018, 0.32, 0.17, 0.006, CREAM); puff(m, 0, 1.92, 0, 0.09, 0.065, 0.02, WHITE); m.box(0.07, 1.92, -0.01, 0.05, 0.05, 0.02, INK)
      for (let i = 0; i < 4; i++) sock(m, [-0.86, -0.68, 0.66, 0.84][i], 1.06, 0.16, 0.85, [RED, WOOLS[2], WOOLS[5], WOOLS[1]][i], CREAM); m.tube([0.78, 0, 0.42], [0.78, 0.2, 0.42], 0.14, 0.17, 8, STRAW); for (let i = 0; i < 4; i++) m.tube([0.66 + i * 0.07, 0.24 + (i % 2) * 0.05, 0.3], [0.68 + i * 0.07, 0.24 + (i % 2) * 0.05, 0.55], 0.045, 0.045, 6, lit(PINE, 0.8 + r() * 0.3))
    },
    parts: () => [flame([-0.18, 0.2, 0.24], 1.1, 0), flame([0.05, 0.2, 0.2], 1.4, 2), flame([0.24, 0.2, 0.26], 1, 4), part([0, 0.78, 0.26], m => { m.tube([0, 0, 0], [0, -0.1, 0], 0.012, 0.012, 4, INK); hoop(m, 0, -0.17, 0, 0.09, 0.014, INK, false, 10); m.soft(0, -0.27, 0, 0.14, 0.1, 0.13, IRON, mid); m.tube([0.1, -0.26, 0], [0.24, -0.17, 0], 0.035, 0.02, 6, IRON); puff(m, 0, -0.16, 0, 0.025, 0.025, 0.025, GOLD) }, (o, t) => { o.rotation.z = Math.sin(t * 1.4) * 0.08 }), ...puffs(3, [0.25, 0.64, 0.28], 0.5, 0.05, WHITE, 2.4, 0.08)],
  },
  // The teapot, in its cozy, with a tap for those who can't lift it, which is everybody. Two tiles by two.
  'heath teapot': {
    still(m, _, r) {
      const a = some(r, WOOLS.slice(0, 6)), n = 9, line = Array.from({ length: n + 1 }, (_, i): [number, number] => { const u = i / n; return [0.76 * Math.sqrt(Math.max(0.05, 1 - (u * 1.55 - 0.72) ** 2)), 0.36 + u * 1.08] })
      m.tube([0, 0, 0], [0, 0.1, 0], 0.86, 0.84, 18, OAK); for (let i = 0; i < 6; i++) { const t = (i / 6) * TAU + 0.5; m.tube([Math.cos(t) * 0.6, 0.08, Math.sin(t) * 0.6], [Math.cos(t) * 0.5, 0.42, Math.sin(t) * 0.5], 0.06, 0.05, 6, IRON) } m.tube([0, 0.1, 0], [0, 0.18, 0], 0.3, 0.26, 10, hex('#ff7a2a'), 'glow')
      for (let i = 0; i < n; i++) m.tube([0, line[i][1], 0], [0, line[i + 1][1], 0], line[i][0], line[i + 1][0], 22, [a, a, CREAM, a, lit(a, 1.3), a, CREAM, a, a][i]); for (let i = 0; i < 22; i++) { const t = (i / 22) * TAU; m.box(Math.cos(t) * 0.745 - 0.03, 0.89, Math.sin(t) * 0.745 - 0.03, 0.06, 0.06, 0.06, i % 2 ? a : GOLD) }
      m.tube([0, 1.42, 0], [0, 1.5, 0], 0.34, 0.26, 14, WHITE); m.tube([0, 1.5, 0], [0, 1.56, 0], 0.26, 0.08, 14, WHITE); puff(m, 0, 1.66, 0, 0.13, 0.12, 0.13, a)
      const spout: V3[] = [[0.62, 0.72, 0.08], [0.88, 0.86, 0.1], [0.98, 1.12, 0.1], [1.08, 1.24, 0.1]]; for (let i = 1; i < 4; i++) m.tube(spout[i - 1], spout[i], 0.17 - i * 0.035, 0.135 - i * 0.03, 10, WHITE)
      const grip: V3[] = [[-0.62, 1.2, 0], [-0.88, 1.26, 0], [-1.02, 1.06, 0], [-0.96, 0.8, 0], [-0.68, 0.66, 0]]; for (let i = 1; i < 5; i++) m.tube(grip[i - 1], grip[i], 0.065, 0.065, 8, WHITE)
      m.tube([0, 0.62, 0.68], [0, 0.6, 0.86], 0.045, 0.045, 7, GOLD); m.tube([0, 0.6, 0.84], [0, 0.5, 0.84], 0.03, 0.03, 6, GOLD); m.box(-0.07, 0.68, 0.8, 0.14, 0.025, 0.03, RED); stool(m, 0, 0.88, PINE, 0.13); cup(m, 0, 0.33, 0.88, WOOLS[2])
    },
    parts: () => [...puffs(4, [1.1, 1.3, 0.1], 0.8, 0.09, WHITE, 3, 0.16), part([0, 0.49, 0.84], m => puff(m, 0, 0, 0, 0.018, 0.028, 0.018, hex('#a8683a')), (o, t) => { const u = (t * 0.8) % 1; o.position.y -= u * u * 0.1; o.visible = u < 0.9 })],
  },
  // Cups, each with a story. Three tiles along the wall.
  'heath dresser': {
    still(m, of, r) {
      m.box(-1.42, 0, -0.38, 2.84, 0.74, 0.56, of.wood); m.box(-1.47, 0.74, -0.4, 2.94, 0.06, 0.62, lit(of.wood, 1.18)); for (let i = 0; i < 3; i++) { m.box(-1.32 + i * 0.92, 0.08, 0.185, 0.8, 0.36, 0.015, lit(of.wood, 1.14)); m.box(-1.32 + i * 0.92, 0.5, 0.185, 0.8, 0.17, 0.015, lit(of.wood, 1.2)); puff(m, -0.92 + i * 0.92, 0.585, 0.215, 0.03, 0.03, 0.03, GOLD); puff(m, -0.92 + i * 0.92, 0.3, 0.215, 0.03, 0.03, 0.03, GOLD) }
      m.box(-1.36, 0.8, -0.4, 2.72, 1.52, 0.05, lit(of.dark, 1.2)); for (const x of [-1.4, 1.34]) m.box(x, 0.8, -0.38, 0.06, 1.52, 0.3, of.wood); for (const y of [1.28, 1.74, 2.2]) { m.box(-1.36, y, -0.38, 2.72, 0.045, 0.3, of.wood); m.box(-1.36, y - 0.06, -0.09, 2.72, 0.06, 0.012, CREAM); for (let i = 0; i < 17; i++) m.tri([-1.36 + i * 0.16, y - 0.06, -0.078], [-1.2 + i * 0.16, y - 0.06, -0.078], [-1.28 + i * 0.16, y - 0.12, -0.078], CREAM) }
      for (let j = 0; j < 2; j++) for (let i = 0; i < 6; i++) { const x = -1.12 + i * 0.45, y = [1.325, 1.785][j], c = some(r, WOOLS); if ((i + j) % 3 === 2) { cup(m, x - 0.09, y, -0.18, c, 1.15); cup(m, x + 0.11, y, -0.16, some(r, WOOLS), 1.15) } else { disc(m, x, y + 0.18, -0.29, 0.18, WHITE, undefined, 14); disc(m, x, y + 0.18, -0.284, 0.135, c, undefined, 14); disc(m, x, y + 0.18, -0.278, 0.08, CREAM, undefined, 12) } }
      for (let i = 0; i < 5; i++) cup(m, -1.1 + i * 0.26, 2.245, -0.2, WOOLS[(i * 2) % 9], 1.1); m.tube([0.62, 2.245, -0.2], [0.62, 2.46, -0.2], 0.1, 0.1, 9, WOOLS[3]); m.tube([0.98, 2.245, -0.2], [0.98, 2.42, -0.2], 0.11, 0.11, 9, WOOLS[2])
      // Below: a cake that has been begun, a fan of cards between two cups, and the tin.
      m.tube([-0.95, 0.8, -0.06], [-0.95, 0.86, -0.06], 0.1, 0.24, 12, WHITE); m.tube([-0.95, 0.86, -0.06], [-0.95, 1.04, -0.06], 0.19, 0.19, 12, hex('#e8b0a0')); m.tube([-0.95, 1.04, -0.06], [-0.95, 1.08, -0.06], 0.195, 0.18, 12, WHITE); for (let i = 0; i < 5; i++) puff(m, -0.95 + Math.cos(i * 1.26) * 0.12, 1.1, -0.06 + Math.sin(i * 1.26) * 0.12, 0.03, 0.03, 0.03, RED)
      cup(m, -0.38, 0.8, 0.02, WOOLS[5], 1.2); cup(m, 0.36, 0.8, 0.02, WOOLS[1], 1.2); for (let i = 0; i < 4; i++) upright(m, -0.18 + i * 0.12, 0.8, 0.0 + (i % 2) * 0.02, FRAMES[(i + 1) % 5], 0.8); m.box(0.72, 0.8, -0.2, 0.46, 0.26, 0.32, WOOLS[2]); m.box(0.7, 1.06, -0.22, 0.5, 0.05, 0.36, lit(WOOLS[2], 0.8)); disc(m, 0.95, 0.93, 0.125, 0.09, CREAM, undefined, 10)
    },
  },
  // A round table with a cloth, a stand of cakes and half a game. Two tiles, and somebody to either side.
  'heath tea': {
    still(m, _, r) {
      const c = some(r, WOOLS.slice(0, 6)); m.tube([0, 0, 0], [0, 0.03, 0], 0.98, 0.98, 20, lit(c, 0.75)); m.tube([0, 0.03, 0], [0, 0.035, 0], 0.9, 0.9, 20, CREAM); for (let i = 0; i < 20; i++) { const p = (j: number, k: number, y: number): V3 => { const a = (j / 20) * TAU, w = k + Math.cos(j * Math.PI) * 0.025; return [Math.cos(a) * w, y, Math.sin(a) * w] }, q = i % 2 ? c : lit(c, 0.82); m.quad(p(i + 1, 0.72, 0.1), p(i, 0.72, 0.1), p(i, 0.66, 0.6), p(i + 1, 0.66, 0.6), q); m.quad(p(i + 1, 0.735, 0.1), p(i, 0.735, 0.1), p(i, 0.72, 0.17), p(i + 1, 0.72, 0.17), CREAM) } m.tube([0, 0.1, 0], [0, 0.6, 0], 0.64, 0.655, 20, c); disc(m, 0, 0.602, 0, 0.52, CREAM, undefined, 20, 0.52); disc(m, 0, 0.604, 0, 0.47, lit(c, 1.1), undefined, 20, 0.47)
      m.tube([0, 0.6, -0.26], [0, 1.16, -0.26], 0.014, 0.014, 5, GOLD); for (const [y, k] of [[0.68, 0.22], [0.88, 0.16], [1.07, 0.1]]) { m.tube([0, y, -0.26], [0, y + 0.015, -0.26], k, k, 14, WHITE); const n = Math.round(k * 26); for (let i = 0; i < n; i++) { const a = (i / n) * TAU; m.tube([Math.cos(a) * k * 0.72, y + 0.015, -0.26 + Math.sin(a) * k * 0.72], [Math.cos(a) * k * 0.72, y + 0.07, -0.26 + Math.sin(a) * k * 0.72], 0.035, 0.045, 6, some(r, [hex('#c88a4a'), hex('#e8b0a0'), hex('#6a4030'), hex('#f0d890')])); if (i % 2) puff(m, Math.cos(a) * k * 0.72, y + 0.085, -0.26 + Math.sin(a) * k * 0.72, 0.022, 0.022, 0.022, i % 4 === 1 ? RED : WHITE) } }
      for (const s of [-1, 1]) { cup(m, s * 0.42, 0.6, -0.12, s < 0 ? c : GOLD); for (let i = 0; i < 4; i++) { m.box(s * (0.1 + (i % 2) * 0.17) - 0.06, 0.606, 0.02 + Math.floor(i / 2) * 0.21, 0.12, 0.008, 0.17, FRAMES[(i + (s > 0 ? 3 : 1)) % 5]); m.box(s * (0.1 + (i % 2) * 0.17) - 0.04, 0.614, 0.035 + Math.floor(i / 2) * 0.21, 0.08, 0.004, 0.07, CREAM) } stool(m, s * 1.35, 0, s < 0 ? c : GOLD, 0.2); m.soft(s * 1.35, 0.36, 0, 0.22, 0.07, 0.21, s < 0 ? c : WOOLS[1], mid) }
    },
    parts: () => [-1, 1].flatMap(s => puffs(2, [s * 0.42, 0.7, -0.12], 0.32, 0.03, WHITE, 2.6, 0.05)),
  },
  // A fort of blankets over chairs and a broomstick, with a lamp in it, and somebody who looks out. Four tiles by two.
  'heath fort': {
    still(m, of, r) {
      const X = 1.86, top = 1.62, eave = 0.98, back = -0.62, front_ = 0.72, z0 = -0.12
      m.box(-X, 0, back, X * 2, 0.02, front_ - back, WOOLS[5]); m.box(-0.6, 0.021, front_ - 0.5, 1.2, 0.006, 0.9, WOOLS[1])
      // What is dark in it, and what it leans on.
      m.quad([-X + 0.1, 0.02, back + 0.08], [X - 0.1, 0.02, back + 0.08], [X - 0.1, 1.05, back + 0.08], [-X + 0.1, 1.05, back + 0.08], hex('#3a2840'))
      for (const s of [-1, 1]) { m.box(s * (X + 0.02) - 0.05, 0, front_ - 0.12, 0.1, eave + 0.16, 0.1, of.wood); m.box(s * (X + 0.02) - 0.05, 0, back, 0.1, 0.9, 0.1, of.wood); m.box(s * (X + 0.02) - 0.03, 0.5, back, 0.06, 0.08, front_ - back, of.wood); m.box(s * (X + 0.02) - 0.03, 0.82, back, 0.06, 0.08, front_ - back, of.wood) } m.tube([-X - 0.12, top, z0], [X + 0.12, top, z0], 0.035, 0.035, 6, PINE); for (let i = 0; i < 6; i++) m.tube([X + 0.1, top, z0], [X + 0.34, top + (i % 3 - 1) * 0.09, z0 + (i < 3 ? -0.05 : 0.05)], 0.02, 0.015, 4, STRAW)
      const sag = (u: number) => Math.sin(u * Math.PI) * 0.1
      patches(m, 10, 3, (u, v, o) => [-X + u * X * 2, top - v * (top - eave) - Math.sin(v * Math.PI) * 0.08 - sag(u) * (1 - v) + o, z0 + v * (front_ - z0) + o], r, 0.45); m.quad([X, top, z0], [-X, top, z0], [-X, 0.9, back], [X, 0.9, back], WOOLS[2])
      for (const s of [-1, 1]) { const a = s < 0 ? -X : 0.62, w = X - 0.62; patches(m, 3, 3, (u, v, o) => [a + u * w, eave - v * (eave - 0.02), front_ + Math.sin(u * 9) * 0.03 + o], r, 0.2); m.tri(...(s < 0 ? [[-X, 0.02, front_], [-X, top, z0], [-X, 0.02, back]] : [[X, 0.02, back], [X, top, z0], [X, 0.02, front_]]) as [V3, V3, V3], WOOLS[s < 0 ? 0 : 3]); m.quad(...(s < 0 ? [[-0.62, eave, front_ + 0.03], [-0.42, eave, front_ + 0.03], [-0.6, 0.45, front_ + 0.03], [-0.62, 0.45, front_ + 0.03]].reverse() : [[0.42, eave, front_ + 0.03], [0.62, eave, front_ + 0.03], [0.62, 0.45, front_ + 0.03], [0.6, 0.45, front_ + 0.03]].reverse()) as [V3, V3, V3, V3], CREAM) }
      m.box(-0.12, 0.02, 0.05, 0.24, 0.04, 0.24, IRON); m.box(-0.08, 0.06, 0.09, 0.16, 0.22, 0.16, hex('#ffd890'), 'glow'); for (const [x, c] of [[-0.42, 3], [0.4, 0]]) m.soft(x, 0.12, 0.34, 0.24, 0.11, 0.2, WOOLS[c], mid)
      // The sign, which isn't to be argued with, and the flag's pole.
      m.box(-1.28, 0.44, front_ + 0.07, 0.05, 0.05, 0.02, INK); sign(m, 'NO GROWNUPS', 0, eave + 0.03, front_ + 0.02, 0.026, CREAM, OAK, RED); m.tube([-1.5, 1.5, z0], [-1.5, 2.3, z0], 0.02, 0.015, 5, PINE)
      for (let i = 0; i < 3; i++) { m.box(0.95 + i * 0.2, 0, front_ + 0.12 + (i % 2) * 0.1, 0.16, 0.05, 0.2, some(r, PACKS)) }
    },
    parts: () => [
      part([-1.5, 2.18, -0.12], m => { for (const f of [0, 1]) { const q: [V3, V3, V3] = [[0, 0.12, 0], [0, -0.12, 0], [0.42, 0, 0]]; if (f) q.reverse(); m.tri(...q, WOOLS[3]) } disc(m, 0.12, 0, 0.006, 0.05, CREAM, undefined, 8) }, (o, t) => { o.rotation.y = Math.sin(t * 2.1) * 0.35 }),
      ...[[-0.3, 0.52, 0], [0.32, 0.4, 2.3]].map(([x, y, off]) => part([x, y, 0.2], m => { for (const s of [-1, 1]) { m.soft(s * 0.07, 0, 0, 0.05, 0.06, 0.02, WHITE, mid); m.box(s * 0.07 - 0.018, -0.025, 0.018, 0.036, 0.05, 0.01, INK) } }, (o, t) => { const u = (t + off) % 5.3; o.scale.set(1, u < 0.14 || (u > 0.4 && u < 0.52) ? 0.1 : 1, 1); o.position.x += Math.sin(t * 0.6 + off) * 0.06; o.visible = (t + off) % 13 < 11 })),
      ...Array.from({ length: 11 }, (_, i) => part([-1.7 + i * 0.34, 0.96 - (i % 2) * 0.05, 0.8], m => m.box(-0.035, -0.045, -0.02, 0.07, 0.09, 0.05, [FIRE, hex('#ffe07a'), hex('#a8f0ff'), hex('#ff9ad0')][i % 4], 'glow'), (o, t) => { const u = 0.75 + Math.max(0, Math.sin(t * 2.4 + i * 1.9)) * 0.5; o.scale.set(u, u, 1) })),
    ],
  },
  // A pen with straw in it, a ewe who has given up, and three lambs who haven't. Four tiles by two.
  'heath pen': {
    still(m, _, r) {
      m.box(-1.9, 0, -0.85, 3.8, 0.04, 1.66, lit(STRAW, 0.92)); for (let i = 0; i < 70; i++) { const x = -1.8 + r() * 3.5, z = -0.8 + r() * 1.5, a = r() * 3; m.tri([x, 0.045, z], [x + Math.cos(a) * 0.22, 0.05, z + Math.sin(a) * 0.22], [x + 0.05, 0.06, z + 0.06], lit(STRAW, 0.8 + r() * 0.45)); m.tri([x + Math.cos(a) * 0.22, 0.05, z + Math.sin(a) * 0.22], [x, 0.045, z], [x + 0.05, 0.06, z + 0.06], lit(STRAW, 0.8 + r() * 0.45)) }
      const fence = (x0: number, z0: number, x1: number, z1: number, high: number, n: number) => { for (let i = 0; i <= n; i++) m.box(x0 + ((x1 - x0) * i) / n - 0.045, 0, z0 + ((z1 - z0) * i) / n - 0.045, 0.09, high + 0.1, 0.09, OAK); for (const y of [high * 0.45, high * 0.9]) m.box(Math.min(x0, x1) - 0.03, y, Math.min(z0, z1) - 0.03, Math.abs(x1 - x0) + 0.06, 0.075, Math.abs(z1 - z0) + 0.06, lit(PINE, 0.95)) }
      fence(-1.88, 0.82, 1.88, 0.82, 0.42, 5); fence(-1.88, -0.82, -1.88, 0.82, 0.5, 2); fence(1.88, -0.82, 1.88, 0.82, 0.5, 2)
      // Hay behind, and a line with four hats for each, as somebody has counted the ears.
      m.box(0.55, 0.62, -0.86, 1.2, 0.05, 0.4, OAK); for (let i = 0; i < 9; i++) m.tube([0.6 + i * 0.135, 0.65, -0.5], [0.6 + i * 0.135, 1.12, -0.42], 0.02, 0.02, 4, OAK); for (let i = 0; i < 9; i++) puff(m, 0.7 + (i % 5) * 0.22, 0.86 + Math.floor(i / 5) * 0.2, -0.64, 0.2, 0.15, 0.16, lit(STRAW, 0.85 + r() * 0.3)); m.box(0.55, 0.62, -0.88, 1.2, 0.72, 0.05, OAK)
      for (const x of [-1.8, 0.4]) m.tube([x, 0, -0.84], [x, 1.76, -0.84], 0.035, 0.03, 6, OAK); for (let i = 0; i < 6; i++) { const u = i / 6, v = (i + 1) / 6, y = (q: number) => 1.68 - Math.sin(q * Math.PI) * 0.12; m.tube([-1.8 + u * 2.2, y(u), -0.84], [-1.8 + v * 2.2, y(v), -0.84], 0.01, 0.01, 4, CREAM) } for (let i = 0; i < 5; i++) { const x = -1.5 + i * 0.4, c = WOOLS[(i * 2 + 3) % 9]; m.tube([x, 1.5, -0.82], [x, 1.26, -0.82], 0.03, 0.13, 8, c); m.tube([x, 1.28, -0.82], [x, 1.22, -0.82], 0.145, 0.145, 8, CREAM); puff(m, x, 1.53, -0.82, 0.05, 0.05, 0.05, CREAM) }
      sign(m, 'PLEASE WIPE HOOVES', 0, 0.16, 0.86, 0.026, CREAM, OAK, INK); m.tube([1.52, 0.04, 0.42], [1.52, 0.24, 0.42], 0.15, 0.19, 9, IRON); m.tube([1.52, 0.2, 0.42], [1.52, 0.21, 0.42], 0.165, 0.165, 9, WHITE)
    },
    parts: () => [
      part([-1.15, 0.04, -0.28], m => { fleece(m, 1.5); m.tube([0, 0.6, 0.38], [0, 0.72, 0.46], 0.26, 0.22, 10, WOOLS[2]) }, (o, t) => { o.rotation.y = 0.5; o.scale.set(1, 1 + Math.sin(t * 1.3) * 0.015, 1) }), part([-0.86, 1.1, 0.22], m => muzzle(m, 1.5), (o, t) => { o.rotation.y = 0.3 + Math.sin(t * 0.4) * 0.35; o.rotation.x = 0.08; o.position.x += chews(t) * 0.015 }),
      ...[0, 1, 2].map(i => part([0, 0.04, 0], m => { const k = 0.82; fleece(m, k); const o = new Model(); muzzle(o, k * 1.12, { cap: i === 1 ? undefined : WOOLS[[3, 0, 5][i]] }); join(m, o, 0, 0.66 * k, 0.36 * k) }, (o, t) => {
        // Each has a corner of its own and hops about in it, with a rest between.
        const u = t * 0.9 + i * 2.1, on = (u % 6) < 3.6, a = Math.floor(u / 6) * 1.7 + Math.min(3.6, u % 6) * 1.1 + i, cx = [-0.2, 0.62, 1.12][i], cz = [0.3, 0.12, -0.05][i]
        o.position.x = cx + Math.cos(a) * 0.17; o.position.z = cz + Math.sin(a) * 0.12; o.position.y = 0.04 + (on ? Math.abs(Math.sin(u * 5.2)) * 0.24 : 0); o.rotation.y = -a * 0.6 + i; o.rotation.x = on ? Math.cos(u * 5.2) * 0.16 : 0
      })),
    ],
  },
  // Two sheep at a table for cards. One of them has eaten its sideboard. Three tiles by two.
  'heath players': {
    still(m, _, r) {
      m.box(-1.4, 0, -0.75, 2.8, 0.02, 1.5, WOOLS[4]); m.box(-1.32, 0.02, -0.67, 2.64, 0.006, 1.34, CREAM); m.box(-1.24, 0.026, -0.59, 2.48, 0.006, 1.18, WOOLS[4])
      for (const x of [-0.42, 0.42]) m.box(x - 0.05, 0, -0.35, 0.1, 0.52, 0.7, OAK); m.box(-0.6, 0.52, -0.5, 1.2, 0.07, 1.0, PINE); m.box(-0.54, 0.59, -0.44, 1.08, 0.01, 0.88, WOOLS[2])
      for (const s of [-1, 1]) for (let i = 0; i < 4; i++) { const z = -0.32 + i * 0.19, bit = s < 0 && i > 1; m.box(s * 0.3 - 0.09, 0.6, z, 0.18, 0.008, bit ? 0.08 : 0.13, FRAMES[s < 0 ? 4 : 0]); if (!bit) m.box(s * 0.13 - 0.045, 0.6, z, 0.09, 0.008, 0.13, FRAMES[s < 0 ? 3 : 1]) } for (let i = 0; i < 7; i++) m.box(-0.46 + r() * 0.25, 0.602, 0.12 + r() * 0.26, 0.03, 0.006, 0.02, i % 2 ? FRAMES[4] : CREAM)
      // Bales to sit on, and a bucket of what the stake is.
      for (const s of [-1, 1]) { m.box(s * 1.02 - 0.27, 0, -0.3, 0.54, 0.32, 0.6, STRAW); for (const z of [-0.16, 0.12]) m.box(s * 1.02 - 0.275, 0, z, 0.55, 0.325, 0.03, lit(STRAW, 0.65)) } m.tube([0, 0, 0.58], [0, 0.22, 0.58], 0.14, 0.18, 10, IRON); for (let i = 0; i < 6; i++) puff(m, Math.cos(i * 1.1) * 0.09, 0.25, 0.58 + Math.sin(i * 1.1) * 0.08, 0.07, 0.05, 0.07, hex('#8ab850'))
    },
    parts: () => PLAYERS.flatMap(([s, cap], i) => [
      part([s * 1.0, 0.24, 0], m => { puff(m, 0, 0.42, 0, 0.25, 0.32, 0.26, FLEECE); for (let j = 0; j < 14; j++) { const a = j * 2.4, u = 1 - (j / 13) * 1.8, w = Math.sqrt(Math.max(0, 1 - u * u)); puff(m, Math.cos(a) * 0.23 * w, 0.42 + u * 0.28, Math.sin(a) * 0.23 * w, 0.12, 0.12, 0.12, lit(FLEECE, 0.95 + (j % 3) * 0.04)) } for (const z of [-0.12, 0.12]) { m.tube([-s * 0.14, 0.44, z], [-s * 0.38, 0.4, z * 0.8], 0.04, 0.035, 6, FACE); m.tube([-s * 0.1, 0.12, z], [-s * 0.32, 0.1, z], 0.05, 0.045, 6, FACE) } for (let j = 0; j < 4; j++) { const z = -0.1 + j * 0.065; m.box(-s * 0.42 - 0.006, 0.4, z - 0.05, 0.012, 0.19, 0.1, INK); m.box(-s * 0.42 + s * 0.008 - 0.004, 0.41, z - 0.042, 0.01, 0.17, 0.084, hex('#8a5a3a')) } }, (o, t) => { o.scale.set(1, 1 + Math.sin(t * 1.4 + i) * 0.014, 1) }),
      part([s * 0.92, 1.06, 0.06], m => muzzle(m, 1.25, { cap }), (o, t) => { const u = Math.floor(t / 4.3 + i * 0.5) % 3; o.rotation.y = -s * (u === 0 ? 0.35 : 0.85); o.rotation.x = u === 2 ? 0.25 : 0; o.position.y += Math.abs(chews(t, i * 3.3)) * 0.012; o.position.z += chews(t, i * 3.3) * 0.012 }),
    ]),
  },
  // Five vats, for the five colors, and a line to dry on. Five tiles by two.
  'heath vats': {
    still(m, _, r) {
      const c = [hex('#f4ecd0'), hex('#3f8fd8'), hex('#4a3f58'), hex('#e0503a'), hex('#4fa858')]
      for (let i = 0; i < 9; i++) { const x = -2.2 + r() * 4.4, z = 0.2 + r() * 0.8; disc(m, x, 0.004 + i * 0.0006, z, 0.1 + r() * 0.16, c[i % 5], undefined, 9, 0.08 + r() * 0.1) }
      for (let i = 0; i < 5; i++) { const x = -1.96 + i * 0.98, z = i % 2 ? 0.02 : 0.2, k = 0.43; m.tube([x, 0, z], [x, 0.56, z], k * 0.86, k, 14, OAK); for (const y of [0.1, 0.42]) hoop(m, x, y, z, k * (0.88 + y * 0.2), 0.022, IRON, true, 14); m.tube([x, 0.52, z], [x, 0.565, z], k * 0.84, k * 0.84, 14, c[i], i === 2 ? undefined : 'glow'); m.tube([x, 0.565, z], [x, 0.57, z], k * 0.5, k * 0.46, 10, lit(c[i], 1.12)); m.tube([x - 0.3, 0.5, z + 0.32], [x - 0.27, 0.22, z + 0.36], 0.05, 0.02, 5, c[i]) }
      for (const x of [-2.42, 2.42]) m.tube([x, 0, -0.72], [x, 2.2, -0.72], 0.045, 0.04, 6, OAK); m.tube([-2.42, 2.12, -0.72], [2.42, 2.12, -0.72], 0.03, 0.03, 6, PINE)
      sign(m, 'DYE HERE', 0, 1.98, -0.72, 0.038, CREAM, OAK, WOOLS[0]); m.box(2.12, 0, 0.5, 0.3, 0.32, 0.3, PINE); for (let i = 0; i < 3; i++) m.tube([2.2 + (i % 2) * 0.14, 0.32, 0.58 + i * 0.07], [2.2 + (i % 2) * 0.14, 0.46, 0.58 + i * 0.07], 0.04, 0.035, 6, c[i + 1])
    },
    parts: () => {
      const c = [hex('#f4ecd0'), hex('#3f8fd8'), hex('#4a3f58'), hex('#e0503a'), hex('#4fa858')]
      return [
        // Hanks that drip, each into the vat that it is of.
        ...[0, 1, 3, 4].flatMap(i => { const x = -1.96 + i * 0.98; return [part([x, 2.1, -0.7], m => { for (let j = 0; j < 4; j++) { const u = -0.17 + j * 0.11; m.tube([u, 0, 0], [u + 0.01, -0.72, 0.02], 0.055, 0.065, 6, lit(c[i], 0.92 + (j % 2) * 0.16)); puff(m, u + 0.01, -0.73, 0.02, 0.065, 0.07, 0.06, lit(c[i], 0.95)) } m.tube([-0.2, -0.14, 0.02], [0.2, -0.14, 0.02], 0.075, 0.075, 7, lit(c[i], 1.25)) }, (o, t) => { o.rotation.x = Math.sin(t * 1.1 + i) * 0.05; o.rotation.z = Math.sin(t * 0.8 + i * 1.4) * 0.03 }), part([x, 1.3, -0.6], m => puff(m, 0, 0, 0, 0.025, 0.04, 0.025, c[i]), (o, t) => { const u = (t * 0.7 + i * 0.37) % 1; o.position.y -= u * u * 1.24; o.visible = u < 0.95 })] }),
        ...[0, 1, 2, 3, 4].flatMap(i => [0, 1].map(j => part([-1.96 + i * 0.98 + (j ? 0.14 : -0.12), 0.565, (i % 2 ? 0.02 : 0.2) + (j ? 0.1 : -0.08)], m => puff(m, 0, 0, 0, 0.075, 0.06, 0.075, lit(c[i], 1.25)), (o, t) => { const u = (t * 0.6 + i * 0.31 + j * 0.5) % 1; o.scale.setScalar(u < 0.8 ? u * 1.25 : 0.01) }))),
        part([0, 0.6, 0.2], m => { m.tube([0, -0.06, 0], [0.16, 0.86, 0.04], 0.03, 0.025, 6, PINE); m.box(-0.07, -0.1, -0.02, 0.14, 0.12, 0.04, PINE) }, (o, t) => { o.position.x += Math.cos(t * 1.3) * 0.13; o.position.z += Math.sin(t * 1.3) * 0.13; o.rotation.z = Math.sin(t * 1.3) * 0.12 }),
      ]
    },
  },
  // A sheep who fell into all five. One tile, or two with his towel.
  'heath dipped': {
    still(m) { m.box(-0.8, 0, -0.42, 1.6, 0.03, 0.84, WOOLS[7]); for (let i = 0; i < 6; i++) m.box(-0.74 + i * 0.27, 0.03, -0.42, 0.09, 0.006, 0.84, WHITE); for (const [x, z, c] of [[-0.5, 0.28, 1], [0.52, 0.24, 3], [0.4, -0.3, 4]]) disc(m, x, 0.04, z, 0.11, FRAMES[c], undefined, 9, 0.08) },
    parts: () => [
      part([0, 0.03, -0.04], m => fleece(m, 1.25, i => [hex('#f4ecd0'), hex('#5aa8e8'), hex('#5a4f6a'), hex('#e8604a'), hex('#5fb868')][(i * 2) % 5]), (o, t) => { const u = t % 6; o.rotation.y = 0.5 + (u < 0.9 ? Math.sin(t * 38) * 0.13 : 0); o.rotation.z = u < 0.9 ? Math.sin(t * 38 + 1) * 0.06 : 0 }),
      part([0.2, 0.9, 0.27], m => muzzle(m, 1.3), (o, t) => { const u = t % 6; o.rotation.y = 0.3 + (u < 0.9 ? Math.sin(t * 38 + 0.6) * 0.3 : Math.sin(t * 0.5) * 0.2); o.position.y += u < 0.9 ? 0 : chews(t) * 0.006 }),
      ...[0, 1, 2, 3, 4, 5].map(i => part([0, 0.7, 0], m => puff(m, 0, 0, 0, 0.03, 0.03, 0.03, FRAMES[(i % 4) + 1]), (o, t) => { const u = ((t % 6) - 0.05 * i) / 0.8, a = i * 1.05; o.visible = u > 0 && u < 1; o.position.x += Math.cos(a) * u * 0.9; o.position.z += Math.sin(a) * u * 0.7; o.position.y += Math.sin(u * 3.1) * 0.35 - u * 0.5 })),
    ],
  },
  // A wheel that spins by itself, and what it has spun. Three tiles by two.
  'heath wheel': {
    still(m, _, r) {
      m.tube([0, 0, 0], [0, 0.02, 0], 1.4, 1.4, 24, WOOLS[5]); m.tube([0, 0.02, 0], [0, 0.026, 0], 1.28, 1.28, 24, CREAM); m.tube([0, 0.026, 0], [0, 0.032, 0], 1.12, 1.12, 24, WOOLS[5])
      m.box(-1.15, 0.42, -0.13, 1.9, 0.09, 0.26, PINE); for (const [x, z] of [[-1.05, 0.22], [-1.05, -0.22], [0.66, 0]]) m.tube([x * 0.93, 0.44, z * 0.4], [x, 0, z], 0.045, 0.035, 6, OAK); for (const z of [-0.15, 0.15]) { m.tube([0.36, 0.45, z], [0.36, 1.16, z], 0.045, 0.035, 7, OAK); puff(m, 0.36, 1.2, z, 0.05, 0.05, 0.05, GOLD) }
      // The mother-of-all, as it is called, with the bobbin; and the distaff with a cloud on it.
      for (const x of [-1.05, -0.7]) m.tube([x, 0.5, 0], [x, 0.86, 0], 0.03, 0.025, 6, OAK); m.tube([-1.12, 0.84, 0], [-0.62, 0.84, 0], 0.018, 0.018, 5, IRON); m.tube([-1.0, 0.84, 0], [-0.76, 0.84, 0], 0.085, 0.085, 10, WOOLS[0]); m.tube([-0.5, 0.5, -0.1], [-0.52, 1.3, -0.16], 0.022, 0.02, 5, OAK); puff(m, -0.52, 1.38, -0.16, 0.19, 0.24, 0.17, FLEECE); puff(m, -0.44, 1.24, -0.12, 0.14, 0.13, 0.13, lit(FLEECE, 0.95))
      m.tube([-0.88, 0.92, 0], [0.36, 1.86, 0.02], 0.008, 0.008, 4, CREAM); m.tube([-0.88, 0.76, 0], [0.36, 0.3, 0.02], 0.008, 0.008, 4, CREAM); m.tube([-0.62, 0.86, 0.02], [-0.5, 1.2, -0.06], 0.012, 0.012, 4, WHITE)
      stool(m, -0.2, 0.72, OAK, 0.2); m.soft(-0.2, 0.37, 0.72, 0.21, 0.07, 0.2, WOOLS[3], mid); m.tube([1.12, 0, 0.42], [1.12, 0.36, 0.42], 0.24, 0.32, 12, STRAW); for (let i = 0; i < 8; i++) skein(m, 1.12 + Math.cos(i * 2.4) * (i ? 0.17 : 0), 0.4 + (i % 3) * 0.05 + (i ? 0 : 0.12), 0.42 + Math.sin(i * 2.4) * (i ? 0.17 : 0), 0.12, some(r, WOOLS))
    },
    parts: () => [
      part([0.36, 1.1, 0], m => { hoop(m, 0, 0, 0, 0.78, 0.05, PINE, false, 28); hoop(m, 0, 0, 0, 0.66, 0.022, OAK, false, 22); for (let i = 0; i < 12; i++) { const a = (i / 12) * TAU; m.tube([Math.cos(a) * 0.08, Math.sin(a) * 0.08, 0], [Math.cos(a) * 0.76, Math.sin(a) * 0.76, 0], 0.026, 0.02, 5, i % 3 ? PINE : OAK); puff(m, Math.cos(a) * 0.4, Math.sin(a) * 0.4, 0, 0.038, 0.038, 0.038, i % 2 ? GOLD : RED) } m.tube([0, 0, -0.18], [0, 0, 0.2], 0.09, 0.09, 10, OAK); puff(m, 0, 0, 0.21, 0.05, 0.05, 0.04, GOLD) }, (o, t) => { o.rotation.z = -t * 2.2 }),
      part([-0.88, 0.84, 0], m => { for (const s of [-1, 1]) m.tube([-0.16, s * 0.13, 0], [0.18, s * 0.13, 0], 0.014, 0.014, 4, GOLD) }, (o, t) => { o.rotation.x = t * 14 }), part([0.1, 0.1, 0.16], m => m.box(-0.2, -0.015, -0.1, 0.4, 0.03, 0.26, OAK), (o, t) => { o.rotation.x = Math.sin(t * 2.2) * 0.25 }),
    ],
  },
  // Carding, of the other kind. Two tiles.
  'heath carding': {
    still(m, _, r) {
      for (const x of [-0.82, 0.74]) for (const z of [-0.32, 0.26]) m.box(x, 0, z, 0.08, 0.56, 0.08, OAK); m.box(-0.92, 0.56, -0.4, 1.84, 0.08, 0.8, PINE); m.box(-0.8, 0.2, -0.3, 1.6, 0.04, 0.58, OAK); for (let i = 0; i < 5; i++) puff(m, -0.6 + i * 0.3, 0.36, -0.02, 0.2, 0.14, 0.2, lit(FLEECE, 0.92 + r() * 0.1))
      for (const s of [-1, 1]) m.box(-0.16 + s * 0.44 - 0.03, 0.64, -0.24, 0.06, 0.34, 0.44, OAK); for (let i = 0; i < 3; i++) puff(m, 0.62 + (i % 2) * 0.12, 0.72 + i * 0.07, -0.08 + i * 0.06, 0.15, 0.09, 0.14, FLEECE); m.box(0.42, 0.64, 0.2, 0.3, 0.03, 0.14, PINE); for (let i = 0; i < 4; i++) m.box(0.44 + i * 0.07, 0.67, 0.21, 0.015, 0.05, 0.11, IRON); for (const x of [-0.8, -0.66]) m.box(x, 0.64, 0.14, 0.12, 0.05, 0.17, FRAMES[x < -0.7 ? 1 : 3])
      for (const s of [-1, 1]) m.tube([s * 0.8, 0.6, -0.36], [s * 0.8, 1.5, -0.36], 0.025, 0.025, 5, OAK); sign(m, 'CARDING', 0, 1.44, -0.36, 0.044, CREAM, OAK, WOOLS[3])
    },
    parts: () => [part([-0.16, 0.9, -0.02], m => { m.tube([-0.38, 0, 0], [0.38, 0, 0], 0.23, 0.23, 14, lit(FLEECE, 0.88)); for (let i = 0; i < 26; i++) { const a = i * 2.4, x = -0.35 + (i / 26) * 0.7; m.tube([x, Math.cos(a) * 0.22, Math.sin(a) * 0.22], [x, Math.cos(a) * 0.28, Math.sin(a) * 0.28], 0.012, 0.004, 3, IRON) } m.box(-0.08, 0.2, -0.09, 0.15, 0.06, 0.2, FRAMES[4]); m.tube([0.4, 0, 0], [0.56, 0, 0], 0.025, 0.025, 5, IRON); m.tube([0.54, 0, 0], [0.54, 0.2, 0], 0.02, 0.02, 5, IRON); m.tube([0.52, 0.2, 0], [0.66, 0.2, 0], 0.035, 0.035, 6, RED) }, (o, t) => { o.rotation.x = t * 1.1 })],
  },
  // A quilt on its frame, which wants a card for every piece. Five tiles by two; one sits at either end.
  'heath quilt': {
    still(m, _, r) {
      const X = 2.05, at = (u: number, v: number, o = 0): V3 => [-X + u * X * 2, 1.0 - v * 0.34 + o, -0.72 + v * 1.36 + o * 0.25]
      for (const s of [-1, 1]) { m.box(s * (X + 0.09) - 0.06, 0, -0.78, 0.12, 1.02, 0.12, OAK); m.box(s * (X + 0.09) - 0.06, 0, 0.6, 0.12, 0.72, 0.12, OAK); m.box(s * (X + 0.09) - 0.045, 0.3, -0.72, 0.09, 0.09, 1.36, PINE) } m.box(-X, 0.31, -0.08, X * 2, 0.07, 0.07, PINE)
      m.tube([-X - 0.2, 1.02, -0.74], [X + 0.2, 1.02, -0.74], 0.075, 0.075, 8, PINE); m.tube([-X - 0.2, 0.68, 0.68], [X + 0.2, 0.68, 0.68], 0.085, 0.085, 8, PINE); for (const s of [-1, 1]) for (const [y, z] of [[1.02, -0.74], [0.68, 0.68]]) puff(m, s * (X + 0.24), y, z, 0.1, 0.1, 0.1, GOLD)
      patches(m, 12, 4, (u, v, o) => at(u, v, o), r, 0.75); m.quad(at(0, 0, -0.01), at(1, 0, -0.01), at(1, 1, -0.01), at(0, 1, -0.01), OAK)
      // What is done of it hangs down before, and lies in a heap.
      patches(m, 12, 2, (u, v, o) => [-X + u * X * 2, 0.66 - v * 0.6, 0.77 + Math.sin(u * 40) * 0.012 + v * 0.05 + o], r, 0.5); for (let i = 0; i < 9; i++) puff(m, -1.8 + i * 0.45, 0.05, 0.9, 0.27, 0.07, 0.12, WOOLS[i % 9])
      for (const s of [-1, 1]) { stool(m, s * 2.6, 0.02, OAK, 0.2); m.soft(s * 2.6, 0.36, 0.02, 0.21, 0.07, 0.2, WOOLS[s < 0 ? 3 : 2], mid) } skein(m, -1.5, 0.98, -0.55, 0.1, RED); m.box(1.3, 0.98, -0.62, 0.28, 0.13, 0.18, WOOLS[3]); for (let i = 0; i < 4; i++) m.tube([1.36 + i * 0.05, 1.1, -0.53], [1.34 + i * 0.06, 1.24, -0.53], 0.006, 0.006, 3, IRON)
    },
    parts: () => [[-0.95, 0.35, 0, RED], [0.8, 0.6, 2.4, GOLD]].map(([x, v, off, c]) => part([x as number, 1.0 - (v as number) * 0.34, -0.72 + (v as number) * 1.36], m => { m.tube([0, 0, 0], [0.05, 0.3, 0.06], 0.004, 0.017, 5, hex('#e8ecf4')); m.tube([0.05, 0.3, 0.06], [-0.22, 0.02, 0.0], 0.008, 0.008, 4, c as RGB); hoop(m, 0.05, 0.31, 0.06, 0.025, 0.007, hex('#e8ecf4'), false, 7) }, (o, t) => { const u = t * 2.1 + (off as number), n = Math.floor(u / Math.PI) % 9; o.position.y += Math.abs(Math.sin(u)) * 0.26 - 0.07; o.position.x += n * 0.075 })),
  },
  // Nine quilts and somebody under them, and four slippers. Three tiles by two, with its head to the wall.
  'heath bed': {
    still(m) {
      const k = 0.86, X = -0.36
      m.box(X - k - 0.06, 0.18, -0.9, k * 2 + 0.12, 0.2, 1.86, OAK); m.box(X - k - 0.08, 0, -0.96, k * 2 + 0.16, 1.16, 0.1, PINE); m.tube([X - k * 0.8, 1.14, -0.91], [X + k * 0.8, 1.14, -0.91], 0.16, 0.16, 10, PINE); for (const s of [-1, 1]) { m.tube([X + s * (k + 0.05), 0, -0.9], [X + s * (k + 0.05), 1.4, -0.9], 0.06, 0.05, 8, OAK); puff(m, X + s * (k + 0.05), 1.46, -0.9, 0.09, 0.09, 0.09, GOLD); m.tube([X + s * (k + 0.05), 0, 0.96], [X + s * (k + 0.05), 0.66, 0.96], 0.06, 0.05, 8, OAK); puff(m, X + s * (k + 0.05), 0.7, 0.96, 0.08, 0.08, 0.08, GOLD) } m.box(X - k, 0.12, 0.92, k * 2, 0.42, 0.08, PINE)
      m.box(X - k + 0.04, 0.36, -0.84, k * 2 - 0.08, 0.2, 1.74, WHITE); m.soft(X, 0.68, -0.58, 0.56, 0.16, 0.25, WHITE, mid)
      // The bedside: a lamp, a cup, and the rules, which put anybody to sleep.
      m.box(0.78, 0, -0.84, 0.52, 0.5, 0.46, OAK); m.box(0.74, 0.5, -0.88, 0.6, 0.05, 0.54, PINE); m.tube([0.92, 0.55, -0.72], [0.92, 0.76, -0.72], 0.05, 0.02, 6, GOLD); m.tube([0.92, 0.76, -0.72], [0.92, 0.98, -0.72], 0.16, 0.08, 10, hex('#ffd890'), 'glow'); cup(m, 1.14, 0.55, -0.56, WOOLS[2]); m.box(1.0, 0.55, -0.52, 0.2, 0.05, 0.14, PACKS[1])
      m.tube([0.3, 0, 0.98], [0.3, 0.02, 0.98], 0.4, 0.4, 14, WOOLS[1]); for (let i = 0; i < 4; i++) { const x = 0.72 + (i % 2) * 0.2 + (i > 1 ? 0.12 : 0), z = 0.28 + Math.floor(i / 2) * 0.36; m.soft(x, 0.06, z, 0.075, 0.05, 0.14, RED, mid); m.box(x - 0.05, 0.09, z - 0.12, 0.1, 0.012, 0.12, CREAM); puff(m, x, 0.12, z + 0.08, 0.035, 0.035, 0.035, WHITE) }
    },
    parts: (_, r) => {
      const X = -0.36, k = 0.9
      return [
        part([0, 0.5, 0], m => { for (let i = 0; i < 4; i++) m.box(X - k + i * 0.015, 0.03 + i * 0.045, -0.34 + i * 0.05, (k - i * 0.015) * 2, 0.04, 1.27 - i * 0.05, WOOLS[(i * 2 + 1) % 9]); const hump = (u: number, v: number) => 0.2 + Math.sin(u * Math.PI) * 0.26 * (0.55 + Math.sin(Math.min(1, v * 1.3) * Math.PI) * 0.45); patches(m, 9, 7, (u, v, o) => [X - k + u * k * 2, hump(u, v) + o, -0.26 + v * 1.22 + o * 0.2], r, 0.35); patches(m, 9, 2, (u, v, o) => [X - k + u * k * 2, hump(u, 1) * (1 - v) - 0.16 * v, 0.97 + v * 0.03 + o], r, 0.3); m.box(X - k, 0.19, -0.4, k * 2, 0.09, 0.16, CREAM) }, (o, t) => { o.scale.set(1, 1 + Math.sin(t * 1.2) * 0.07, 1) }),
        part([X, 0.96, -0.44], m => { muzzle(m, 1.6, { cap: WOOLS[2], shut: true }) }, (o, t) => { o.rotation.x = -0.5 + Math.sin(t * 1.2) * 0.05; o.position.y += Math.sin(t * 1.2) * 0.02 }),
        ...[0, 1, 2].map(i => part([X + 0.3, 1.3, -0.35], m => letters(m, 'Z', -0.1, -0.1, 0, 0.07, WHITE, 'glow'), (o, t) => { const u = (t / 4.2 + i / 3) % 1; o.position.y += u * 0.85; o.position.x += u * 0.5 + Math.sin(t * 1.3 + i) * 0.06; o.scale.setScalar(0.35 + u * 0.9); o.visible = u < 0.93 })),
      ]
    },
  },
  // Toy sheep who jump over a fence, one by one, for as long as anybody counts. Three tiles by two.
  'heath counting': {
    still(m, _, r) {
      for (const x of [-1.2, 1.1]) for (const z of [-0.6, 0.5]) m.box(x, 0, z, 0.1, 0.46, 0.1, OAK); m.box(-1.36, 0.44, -0.74, 2.72, 0.14, 1.48, PINE); m.box(-1.28, 0.58, -0.66, 2.56, 0.05, 1.32, hex('#7aa850')); m.soft(0, 0.58, -0.02, 0.62, 0.17, 0.3, hex('#8aba5a'), mid)
      for (let i = 0; i < 30; i++) { const x = -1.2 + r() * 2.4, z = -0.6 + r() * 1.2; m.box(x, 0.63, z, 0.02, 0.05, 0.02, r() < 0.3 ? some(r, [RED, GOLD, WHITE]) : hex('#5f8a3a')) } for (const z of [0.3, 0.6]) m.box(-0.03, 0.63, z - 0.02, 0.05, 0.2, 0.05, WHITE); for (const y of [0.7, 0.78]) m.box(-0.015, y, 0.26, 0.03, 0.03, 0.42, WHITE)
      // A house for them behind, and a moon on a wire.
      m.box(-0.42, 0.63, -0.6, 0.5, 0.26, 0.26, RED); m.gable(-0.42, 0.89, -0.6, 0.5, 0.26, 0.2, OAK, RED); m.box(-0.24, 0.63, -0.335, 0.14, 0.18, 0.006, INK); m.tube([0.8, 0.63, -0.55], [0.8, 1.5, -0.5], 0.012, 0.012, 4, IRON); m.soft(0.8, 1.58, -0.5, 0.15, 0.15, 0.06, hex('#fff0b0'), mid); m.box(0.82, 1.58, -0.445, 0.03, 0.035, 0.02, INK)
      m.box(-1.2, 0.63, -0.62, 0.46, 0.4, 0.05, OAK); m.box(-1.17, 0.66, -0.568, 0.4, 0.34, 0.006, INK); for (let i = 0; i < 2; i++) for (let j = 0; j < 5; j++) { if (j < 4) m.box(-1.13 + i * 0.18 + j * 0.034, 0.72, -0.558, 0.012, 0.2, 0.004, CREAM); else m.tri([-1.14 + i * 0.18, 0.74, -0.55], [-1.0 + i * 0.18, 0.88, -0.55], [-1.01 + i * 0.18, 0.9, -0.55], CREAM) }
    },
    parts: () => [0, 1, 2, 3, 4, 5].map(i => part([0, 0.63, 0], m => { const c = i === 3 ? hex('#5a4f5a') : FLEECE; for (const x of [-0.07, 0.07]) for (const z of [-0.04, 0.04]) m.box(x - 0.012, 0, z - 0.012, 0.024, 0.08, 0.024, FACE); puff(m, 0, 0.14, 0, 0.13, 0.095, 0.095, c); puff(m, -0.07, 0.17, 0, 0.07, 0.07, 0.08, c); puff(m, 0.06, 0.18, 0, 0.07, 0.065, 0.08, c); puff(m, 0.15, 0.2, 0, 0.055, 0.05, 0.045, FACE); for (const s of [-1, 1]) m.box(0.17, 0.21, s * 0.036 - 0.008, 0.018, 0.018, 0.016, WHITE) }, (o, t) => {
      // Round the hill, and over the fence, which is before it.
      const a = t * 0.62 + (i / 6) * TAU, x = Math.sin(a) * 0.98, z = Math.cos(a) * 0.46, off = z > 0 ? Math.abs(x) : 1
      o.position.x = x; o.position.z = z; o.position.y += off < 0.36 ? Math.cos((off / 0.36) * (Math.PI / 2)) * 0.36 : Math.abs(Math.sin(t * 9 + i)) * 0.03; o.rotation.y = Math.atan2(Math.sin(a) * 0.46, Math.cos(a) * 0.98); o.rotation.z = off < 0.36 ? -x * 1.3 : 0
    })),
  },
  // A machine that knits one sock and can't be stopped. Four tiles by two.
  'heath knitter': {
    still(m) {
      m.box(-1.9, 0, -0.8, 3.8, 0.06, 1.6, lit(OAK, 0.8)); for (const [x, z] of [[-0.62, -0.5], [0.62, -0.5], [-0.62, 0.42], [0.62, 0.42]]) { m.tube([x * 1.15, 0.06, z * 1.15], [x, 1.24, z], 0.06, 0.05, 7, IRON); m.box(x * 1.15 - 0.1, 0.06, z * 1.15 - 0.1, 0.2, 0.05, 0.2, GOLD) } hoop(m, 0, 1.26, -0.04, 0.72, 0.06, GOLD, true, 22)
      // The sock lies about below it, as far as it has come.
      const c = [WOOLS[3], CREAM, WOOLS[2]]; for (let i = 0; i < 26; i++) { const p = (j: number): V3 => { const b = (i + j) * 0.52, q = 0.44 + ((i + j) % 13) * 0.03; return [Math.cos(b) * q * 1.25, 0.18 + Math.floor((i + j) / 13) * 0.2 + ((i + j) % 13) * 0.01, 0.18 + Math.sin(b) * q * 0.85] }; m.tube(p(0), p(1), 0.16, 0.16, 8, c[i % 3]); }
      m.tube([0.7, 0.18, 0.5], [1.3, 0.16, 0.62], 0.16, 0.15, 8, c[0]); m.tube([1.3, 0.16, 0.62], [1.78, 0.16, 0.55], 0.15, 0.16, 8, c[1])
      // Cones of wool, a boiler with a dial, and a lever that says nothing helpful.
      m.box(-1.8, 0.06, -0.7, 0.86, 0.5, 0.62, OAK); m.box(-1.84, 0.56, -0.74, 0.94, 0.06, 0.7, PINE); m.box(1.08, 0.06, -0.72, 0.72, 0.86, 0.56, hex('#8a4a3a'), 'brick'); m.tube([1.44, 0.92, -0.44], [1.44, 1.5, -0.44], 0.24, 0.2, 12, IRON); m.tube([1.44, 1.5, -0.44], [1.44, 2.2, -0.5], 0.08, 0.1, 8, IRON); disc(m, 1.44, 1.2, -0.21, 0.13, CREAM, undefined, 14); hoop(m, 1.44, 1.2, -0.21, 0.13, 0.018, GOLD, false, 14); m.box(1.24, 0.24, -0.155, 0.4, 0.34, 0.01, FIRE, 'glow'); for (let i = 0; i < 4; i++) m.box(1.28 + i * 0.1, 0.24, -0.15, 0.03, 0.34, 0.015, IRON); m.tube([1.22, 1.3, -0.44], [0.6, 1.4, -0.3], 0.045, 0.045, 7, GOLD)
      sign(m, 'ONE SOCK', 0, 1.9, -0.72, 0.04, CREAM, OAK, RED); for (const s of [-1, 1]) m.tube([s * 0.56, 1.2, -0.72], [s * 0.56, 2.24, -0.72], 0.03, 0.03, 5, OAK)
    },
    parts: () => {
      const c = [WOOLS[3], CREAM, WOOLS[2]], step = 0.15
      return [
        part([0, 0.5, -0.04], m => { for (let i = 0; i < 6; i++) m.tube([0, i * step, 0], [0, (i + 1) * step, 0], 0.36 - i * 0.006, 0.355 - i * 0.006, 16, c[(5 - i) % 3]) }, (o, t) => { o.position.y -= (t * 0.09) % (step * 3); o.scale.set(1 + Math.sin(t * 5) * 0.01, 1, 1) }),
        part([0, 1.3, -0.04], m => { m.tube([0, 0, 0], [0, 0.16, 0], 0.56, 0.5, 20, GOLD); m.tube([0, 0.16, 0], [0, 0.2, 0], 0.4, 0.4, 16, INK); for (let i = 0; i < 10; i++) { const a = (i / 10) * TAU; m.box(Math.cos(a) * 0.55 - 0.035, 0.04, Math.sin(a) * 0.55 - 0.035, 0.07, 0.07, 0.07, i % 2 ? RED : WHITE) } }, (o, t) => { o.rotation.y = t * 0.9 }),
        ...Array.from({ length: 12 }, (_, i) => { const a = (i / 12) * TAU; return part([Math.cos(a) * 0.45, 1.46, -0.04 + Math.sin(a) * 0.45], m => { m.tube([0, -0.04, 0], [0, 0.26, 0], 0.016, 0.012, 5, hex('#e8ecf4')); puff(m, 0, 0.28, 0, 0.035, 0.035, 0.035, GOLD) }, (o, t) => { o.position.y += Math.max(0, Math.sin(t * 4.6 + a * 2)) * 0.13 }) }),
        ...[0, 1, 2].map(i => part([-1.62 + i * 0.29, 0.62, -0.42 + (i % 2) * 0.12], m => { m.tube([0, 0, 0], [0, 0.42, 0], 0.13, 0.05, 9, c[i]); for (let j = 0; j < 4; j++) hoop(m, 0, 0.06 + j * 0.09, 0, 0.125 - j * 0.017, 0.012, lit(c[i], 0.8), true, 9); m.box(0.09, 0.06, -0.01, 0.05, 0.05, 0.02, lit(c[i], 1.4)) }, (o, t) => { o.rotation.y = t * (3 + i) })),
        part([1.44, 1.2, -0.19], m => m.box(-0.01, 0, 0, 0.02, 0.1, 0.01, RED), (o, t) => { o.rotation.z = Math.sin(t * 3.1) * 0.5 - 1 + Math.sin(t * 0.7) * 0.5 }), ...puffs(4, [1.44, 2.24, -0.5], 0.5, 0.1, WHITE, 2.4, 0.2),
      ]
    },
  },
  // A seat in a wide window, for watching the weather that is always just about to come. Three tiles along the wall.
  'heath storm': {
    still(m, _, r) {
      const X = 1.3; m.box(-1.46, 0, -0.42, 2.92, 0.4, 0.72, PINE); for (let i = 0; i < 3; i++) m.box(-1.38 + i * 0.94, 0.06, 0.305, 0.86, 0.28, 0.012, lit(PINE, 1.12)); for (let i = 0; i < 3; i++) m.soft(-0.94 + i * 0.94, 0.45, -0.02, 0.46, 0.09, 0.32, WOOLS[[0, 1, 0][i]], mid); m.soft(-1.2, 0.66, -0.16, 0.2, 0.2, 0.1, WOOLS[2], mid); m.soft(1.2, 0.66, -0.16, 0.2, 0.2, 0.1, WOOLS[3], mid)
      m.box(-X, 0.62, -0.42, X * 2, 1.6, 0.04, lit(SKY, 0.8), 'glow'); m.box(-X, 0.62, -0.376, X * 2, 0.7, 0.004, lit(SKY, 1.15), 'glow'); for (let i = 0; i < 7; i++) { const x = -1.1 + r() * 2.2, y = 1.55 + r() * 0.5; for (const s of [-1, 0, 1]) disc(m, Math.max(-1.05, Math.min(1.05, x + s * 0.17)), Math.min(1.98, y - Math.abs(s) * 0.05), -0.37 + i * 0.001, 0.19 - Math.abs(s) * 0.04, lit(hex('#5a4c80'), 0.85 + r() * 0.35), undefined, 9) }
      // The heath: a hill, another one, and the one with the tree that points where the wind goes.
      for (const [x, w, h, c, z] of [[-0.6, 1.4, 0.34, '#8a5a8c', 1], [0.7, 1.2, 0.42, '#7a4a80', 2], [0, 2.6, 0.2, '#a0608c', 3]] as [number, number, number, string, number][]) m.tri([Math.max(-X, x - w), 0.64, -0.362 + z * 0.003], [Math.min(X, x + w), 0.64, -0.362 + z * 0.003], [x, 0.7 + h, -0.362 + z * 0.003], hex(c)); m.box(0.66, 1.02, -0.35, 0.03, 0.24, 0.006, INK); for (let i = 0; i < 3; i++) m.tri([0.68, 1.2 + i * 0.05, -0.345], [1.0 - i * 0.06, 1.24 + i * 0.05, -0.345], [0.68, 1.27 + i * 0.05, -0.345], INK)
      for (const s of [-1, 1]) { m.box(s * (X + 0.05) - 0.06, 0.52, -0.42, 0.12, 1.78, 0.16, OAK); for (let j = 0; j < 4; j++) m.box(s * (X - 0.1) - 0.14 + j * 0.07, 0.72, -0.3 + (j % 2) * 0.04, 0.07, 1.5, 0.05, lit(WOOLS[0], j % 2 ? 0.85 : 1.05)) } for (const y of [0.52, 2.2]) m.box(-X - 0.14, y, -0.42, X * 2 + 0.28, 0.12, 0.2, OAK); for (const x of [-0.43, 0.43]) m.box(x - 0.03, 0.62, -0.36, 0.06, 1.6, 0.04, OAK); m.box(-X, 1.46, -0.36, X * 2, 0.05, 0.04, OAK)
      m.box(0.2, 0.55, 0.06, 0.18, 0.03, 0.24, PACKS[3]); for (let i = 0; i < 3; i++) m.box(-0.5 + i * 0.12, 0.55, 0.04 + i * 0.03, 0.1, 0.01, 0.14, FRAMES[i + 1])
    },
    parts: () => [
      ...Array.from({ length: 12 }, (_, i) => part([-1.12 + ((i * 0.37) % 2.24), 2.1, -0.345], m => { m.quad([-0.007, -0.16, 0], [0.007, -0.16, 0], [0.027, 0, 0], [0.013, 0, 0], hex('#c8d0f0'), 'glow') }, (o, t) => { const u = (t * 1.4 + i * 0.29) % 1; o.position.y -= u * 1.28; o.position.x -= u * 0.12 })),
      ...[0, 1].map(i => part([i ? 0.62 : -0.66, 1.92, -0.35], m => { const p: V3[] = [[0, 0.06, 0], [-0.1, -0.24, 0], [0.04, -0.28, 0], [-0.08, -0.62, 0], [0.1, -0.2, 0], [-0.02, -0.17, 0], [0.09, 0.06, 0]]; m.tri(p[1], p[5], p[0], hex('#fff8c0'), 'glow'); m.tri(p[0], p[5], p[6], hex('#fff8c0'), 'glow'); m.quad(p[1], p[2], p[4], p[5], hex('#fff8c0'), 'glow'); m.tri(p[3], p[4], p[2], hex('#fff8c0'), 'glow') }, (o, t) => { const u = (t + i * 4.6) % 9.7; o.visible = u < 0.16 || (u > 0.3 && u < 0.5) })),
    ],
  },
  // Where kites are mended: one on the bench, and one that would rather be off. Three tiles by two.
  'heath kites': {
    still(m, _, r) {
      for (const x of [-1.22, 1.12]) for (const z of [-0.5, 0.42]) m.box(x, 0, z, 0.1, 0.56, 0.1, OAK); m.box(-1.36, 0.54, -0.62, 2.72, 0.09, 1.24, PINE); m.box(-1.2, 0.2, -0.5, 2.4, 0.05, 1.0, OAK); for (let i = 0; i < 7; i++) m.tube([-1.05 + i * 0.33, 0.3, -0.42], [-1.05 + i * 0.33, 0.3, 0.44], 0.06, 0.06, 7, some(r, WOOLS))
      // A dragon that is a card's as well: his bones, and as much of his skin as there was paper for.
      const p = (x: number, z: number, y = 0.66): V3 => [x, y, z]; for (const [a, b, c] of [[p(-0.55, 0), p(0.1, 0.42), p(0.05, 0)], [p(-0.55, 0), p(0.05, 0), p(0.1, -0.42)]] as [V3, V3, V3][]) m.tri(a, b, c, b[2] > 0 ? RED : hex('#e8743a')); m.tri(p(0.05, 0), p(0.1, 0.42), p(0.62, 0), GOLD); for (const [a, b] of [[p(-0.6, 0, 0.68), p(0.72, 0, 0.68)], [p(0.1, 0.45, 0.68), p(0.1, -0.45, 0.68)], [p(0.1, -0.42, 0.68), p(0.62, 0, 0.68)]] as [V3, V3][]) m.tube(a, b, 0.016, 0.016, 4, STRAW);
      disc(m, -0.32, 0.672, 0.05, 0.045, WHITE, undefined, 9, 0.045); disc(m, -0.32, 0.676, 0.05, 0.02, INK, undefined, 7, 0.02); m.tube([-1.08, 0.63, -0.36], [-1.08, 0.84, -0.36], 0.1, 0.11, 10, WHITE); m.tube([-1.08, 0.78, -0.36], [-0.98, 1.1, -0.3], 0.015, 0.02, 4, PINE); for (let i = 0; i < 4; i++) m.tube([0.94 + (i % 2) * 0.13, 0.63, -0.42 + i * 0.09], [0.94 + (i % 2) * 0.13, 0.95 + i * 0.03, -0.42 + i * 0.09], 0.045, 0.045, 7, WOOLS[i * 2]); m.box(-1.2, 0.63, 0.1, 0.3, 0.02, 0.36, CREAM); m.box(-1.16, 0.65, 0.2, 0.2, 0.006, 0.02, INK); m.box(-1.16, 0.65, 0.28, 0.15, 0.006, 0.02, INK)
      m.tube([1.1, 0.63, 0.36], [1.1, 0.78, 0.36], 0.09, 0.09, 9, OAK); m.tube([1.1, 0.66, 0.36], [1.1, 0.75, 0.36], 0.11, 0.11, 9, WHITE)
    },
    parts: () => [
      part([1.1, 0.75, 0.36], m => { m.tube([0, 0, 0], [-0.26, 1.02, -0.4], 0.007, 0.007, 4, WHITE) }, (o, t) => { o.rotation.z = Math.sin(t * 1.3) * 0.14; o.rotation.x = Math.sin(t * 0.9) * 0.08 }),
      part([1.1, 0.75, 0.36], m => { const o: V3 = [-0.26, 1.2, -0.4], k = 0.2; for (const [y, c] of [[-0.24, WOOLS[3]], [0.1, WOOLS[1]]] as [number, RGB][]) for (let i = 0; i < 4; i++) { const a = (i / 4) * TAU + 0.5, b = ((i + 1) / 4) * TAU + 0.5, P = (q: number, h: number): V3 => [o[0] + Math.cos(q) * k, o[1] + y + h, o[2] + Math.sin(q) * k]; m.quad(P(a, 0), P(b, 0), P(b, 0.16), P(a, 0.16), i % 2 ? c : CREAM); m.quad(P(b, 0), P(a, 0), P(a, 0.16), P(b, 0.16), lit(i % 2 ? c : CREAM, 0.85)) } for (let i = 0; i < 4; i++) { const a = (i / 4) * TAU + 0.5; m.tube([o[0] + Math.cos(a) * k, o[1] - 0.28, o[2] + Math.sin(a) * k], [o[0] + Math.cos(a) * k, o[1] + 0.3, o[2] + Math.sin(a) * k], 0.012, 0.012, 4, PINE) } for (let i = 0; i < 4; i++) { const y = o[1] - 0.34 - i * 0.12; for (const f of [0, 1]) { const q: [V3, V3, V3] = [[o[0] - 0.07, y, o[2]], [o[0] + 0.07, y - 0.05, o[2]], [o[0] + 0.07, y + 0.05, o[2]]]; if (f) q.reverse(); m.tri(...q, i % 2 ? RED : GOLD) } } }, (o, t) => { o.rotation.z = Math.sin(t * 1.3) * 0.14; o.rotation.x = Math.sin(t * 0.9) * 0.08; o.position.y += Math.sin(t * 5) * 0.012 }),
    ],
  },
  // A table heaped with odd socks, which are turned over two by two. Three tiles by two, and somebody at either end.
  'heath pairs': {
    still(m, _, r) {
      m.tube([0, 0, 0], [0, 0.46, 0], 0.32, 0.22, 10, OAK); m.tube([0, 0.46, 0], [0, 0.55, 0], 1.02, 1.05, 22, PINE); m.tube([0, 0.55, 0], [0, 0.565, 0], 0.96, 0.96, 22, WOOLS[5])
      for (let i = 0; i < 34; i++) { const a = i * 2.4, k = Math.sqrt((i + 0.5) / 34) * 0.62, c = some(r, WOOLS), x = Math.cos(a) * k, z = -0.12 + Math.sin(a) * k * 0.8, y = 0.6 + (1 - k / 0.62) * 0.4 + r() * 0.04, t = r() * TAU; m.tube([x, y, z], [x + Math.cos(t) * 0.2, y - 0.02, z + Math.sin(t) * 0.2], 0.055, 0.055, 6, c); puff(m, x + Math.cos(t) * 0.24, y - 0.01, z + Math.sin(t) * 0.24, 0.075, 0.055, 0.075, some(r, [c, c, CREAM])) }
      // Those that have been found: one pair for the one, and none for the other.
      for (const [x, c] of [[-0.74, 3], [-0.62, 3], [0.7, 2]]) { m.box(x - 0.04, 0.565, 0.32, 0.08, 0.03, 0.24, WOOLS[c]); m.box(x - 0.04, 0.565, 0.5, 0.15, 0.03, 0.08, WOOLS[c]) } for (const s of [-1, 1]) { stool(m, s * 1.55, 0, OAK, 0.2); m.soft(s * 1.55, 0.36, 0, 0.21, 0.07, 0.2, WOOLS[s < 0 ? 1 : 8], mid) }
      m.tube([0.15, 0, 0.86], [0.15, 0.3, 0.86], 0.2, 0.26, 10, STRAW); for (let i = 0; i < 6; i++) puff(m, 0.15 + Math.cos(i) * 0.12, 0.33, 0.86 + Math.sin(i) * 0.12, 0.1, 0.06, 0.08, some(r, WOOLS))
    },
    // Something is alive in the heap.
    parts: () => [part([0.05, 0.96, -0.1], m => { m.soft(0, 0, 0, 0.13, 0.1, 0.12, WOOLS[1], mid); for (const s of [-1, 1]) { m.soft(s * 0.05, 0.05, 0.09, 0.035, 0.04, 0.025, WHITE, mid); m.box(s * 0.05 - 0.01, 0.04, 0.11, 0.02, 0.03, 0.01, INK) } }, (o, t) => { const u = t % 7; o.position.y += (u < 3 ? Math.min(1, Math.min(u, 3 - u) * 4) : 0) * 0.13 - 0.1; o.rotation.y = Math.sin(t * 2) * 0.5 })],
  },
  // Socks that have lost the other one, on a line. Two tiles along the wall.
  'heath socks': {
    still(m, of, r) {
      m.box(-0.94, 0.86, -0.4, 1.88, 1.5, 0.04, lit(of.wood, 1.1)); m.box(-0.98, 0.82, -0.4, 1.96, 0.06, 0.08, of.dark); m.box(-0.98, 2.34, -0.4, 1.96, 0.06, 0.08, of.dark); for (const s of [-1, 1]) m.box(s * 0.95 - 0.03, 0.82, -0.4, 0.06, 1.58, 0.08, of.dark); m.box(-0.92, 0, -0.36, 1.84, 0.5, 0.52, of.wood); m.box(-0.96, 0.5, -0.38, 1.92, 0.05, 0.58, of.dark)
      sign(m, 'ODD SOCKS', 0, 2.04, -0.34, 0.032, CREAM, of.dark, WOOLS[3]); for (const y of [1.94, 1.4]) m.tube([-0.9, y, -0.24], [0.9, y, -0.24], 0.012, 0.012, 4, CREAM)
      // And a crate of those nobody has hung up yet.
      for (let i = 0; i < 14; i++) puff(m, -0.72 + (i % 7) * 0.24, 0.58 + Math.floor(i / 7) * 0.08, -0.16 + (i % 3) * 0.1, 0.15, 0.07, 0.09, some(r, WOOLS)); letters(m, '1/2', -long('1/2', 0.05) / 2, 0.12, 0.17, 0.05, CREAM)
    },
    parts: (_, r) => Array.from({ length: 10 }, (_, i) => { const c = WOOLS[Math.floor(r() * 9)], d = WOOLS[Math.floor(r() * 9)], k = 0.85 + r() * 0.4; return part([-0.72 + (i % 5) * 0.35, i < 5 ? 1.95 : 1.41, -0.22], m => { sock(m, 0, 0, 0, k, c, d); m.box(-0.015, -0.03, 0.03, 0.03, 0.08, 0.02, PINE) }, (o, t) => { o.rotation.z = Math.sin(t * 1.4 + i * 1.1) * 0.09 }) }),
  },
  // Quilts, folded, with somebody warm on top of them. Two tiles along the wall.
  'heath quilts': {
    still(m, of, r) {
      shelves(m, 2, of, [0.12, 0.66, 1.2], 1.72, 0.5)
      for (let j = 0; j < 3; j++) for (const s of [-1, 1]) for (let i = 0; i < 4; i++) { const c = some(r, WOOLS), y = [0.12, 0.66, 1.2][j] + i * 0.105, x = s * 0.45; m.box(x - 0.38, y, -0.32, 0.76, 0.095, 0.42, c); m.tube([x - 0.38, y + 0.047, 0.1], [x + 0.38, y + 0.047, 0.1], 0.047, 0.047, 6, lit(c, 1.1)); for (let q = 0; q < 5; q++) m.box(x - 0.33 + q * 0.15, y + 0.02, 0.142, 0.07, 0.055, 0.008, some(r, WOOLS)) }
      m.box(-0.66, 1.79, -0.32, 0.9, 0.08, 0.42, WOOLS[5])
    },
    parts: (_, r) => { const coat = 1 + Math.floor(r() * 4); return [part([-0.18, 1.87, -0.1], m => cat(m, 0, 0, 0, 0.62, coat, 'lies', true, true), (o, t) => o.scale.set(1, 1 + (Math.sin(t * 1.5) + 1) * 0.05, 1)), part([-0.34, 2.1, -0.02], m => catHead(m, 0, 0, 0, 0.68, coat, true), (o, t) => { o.position.y += Math.sin(t * 1.5 - 0.6) * 0.007; o.rotation.z = 0.05 }), part([0.3, 1.84, 0.05], m => { m.tube([0, 0, 0], [0, -0.2, 0.09], 0.032, 0.03, 6, lit(FACE, 1.1)); m.tube([0, -0.2, 0.09], [0.02, -0.4, 0.09], 0.03, 0.024, 6, CREAM) }, (o, t) => { o.rotation.z = Math.sin(t * 1.9) * 0.4 })] },
  },
  // A tall clock, and what comes out of it. One tile against the wall.
  'heath clock': {
    still(m, of) {
      m.box(-0.36, 0, -0.38, 0.72, 0.5, 0.5, of.wood); m.box(-0.28, 0.5, -0.36, 0.56, 0.86, 0.42, of.dark); m.box(-0.2, 0.58, 0.062, 0.4, 0.7, 0.006, INK); m.box(-0.4, 1.36, -0.4, 0.8, 0.9, 0.52, of.wood); m.gable(-0.42, 2.26, -0.4, 0.84, 0.54, 0.3, WOOLS[3], of.wood)
      disc(m, 0, 1.64, 0.125, 0.23, CREAM, undefined, 18); hoop(m, 0, 1.64, 0.125, 0.23, 0.02, GOLD, false, 18); for (let i = 0; i < 12; i++) { const a = (i / 12) * TAU; m.box(Math.cos(a) * 0.19 - 0.012, 1.64 + Math.sin(a) * 0.19 - 0.012, 0.13, 0.024, 0.024, 0.006, INK) } m.box(-0.16, 1.96, 0.122, 0.32, 0.27, 0.006, INK)
    },
    parts: () => {
      const out = (t: number) => { const u = t % 11; return u < 4 ? Math.min(1, Math.min(u, 4 - u) * 2.5) : 0 }
      return [
        part([0, 1.3, 0.03], m => { m.box(-0.012, -0.5, 0.02, 0.024, 0.5, 0.012, GOLD); disc(m, 0, -0.52, 0.045, 0.09, GOLD, undefined, 12) }, (o, t) => { o.rotation.z = Math.sin(t * 3.1) * 0.2 }), part([0, 1.64, 0.14], m => m.box(-0.012, 0, 0, 0.024, 0.17, 0.008, INK), (o, t) => { o.rotation.z = -t * 0.5 }), part([0, 1.64, 0.15], m => m.box(-0.015, 0, 0, 0.03, 0.11, 0.008, RED), (o, t) => { o.rotation.z = -t * 0.042 }),
        ...[-1, 1].map(s => part([s * 0.16, 1.96, 0.135], m => { m.box(s > 0 ? -0.16 : 0, 0, 0, 0.16, 0.27, 0.02, WOOLS[1]) }, (o, t) => { o.rotation.y = -s * out(t) * -1.9 })), part([0, 2.07, -0.1], m => { muzzle(m, 0.62); puff(m, 0, 0, -0.14, 0.11, 0.1, 0.12, FLEECE) }, (o, t) => { o.position.z += out(t) * 0.36; o.rotation.x = out(t) === 1 ? Math.sin(t * 9) * 0.25 : 0; o.visible = out(t) > 0 }), part([0.36, 2.24, 0.24], m => { const k = 0.028; m.box(-0.03, -0.03, -0.01, long('BAA', k) + 0.06, k * 5 + 0.06, 0.01, WHITE); letters(m, 'BAA', 0, 0, 0.004, k, INK) }, (o, t) => { o.visible = out(t) === 1 }),
      ]
    },
  },
  // The Moth. One tile.
  'heath moth': {
    still(m, of) { m.box(-0.34, 0, -0.34, 0.68, 0.08, 0.68, of.dark); m.box(-0.28, 0.08, -0.28, 0.56, 0.6, 0.56, of.wood); m.box(-0.33, 0.68, -0.33, 0.66, 0.06, 0.66, of.dark); sign(m, 'THE MOTH', 0, 0.36, 0.26, 0.0125, CREAM, of.dark, RED); m.tube([0, 0.74, 0], [0, 0.78, 0], 0.28, 0.28, 14, WOOLS[0]); m.box(-0.16, 0.78, -0.06, 0.26, 0.05, 0.2, WOOLS[2]); for (const [x, z] of [[-0.06, 0.02], [0.04, 0.08]]) disc(m, x, 0.832, z, 0.03, INK, undefined, 7, 0.03); m.soft(0, 1.38, 0, 0.05, 0.05, 0.05, GOLD, mid) },
    parts: () => [
      ...[-1, 1].map(s => part([0, 1.08, 0], m => { for (const f of [0, 1]) { const q: [V3, V3, V3] = [[0, 0.02, 0.02], [s * 0.22, 0.1, -0.08], [s * 0.18, -0.05, 0.12]]; if ((s > 0) !== !!f) q.reverse(); m.tri(...q, hex('#d8b890')) } disc(m, s * 0.13, 0.05, 0.05, 0.03, hex('#6a4a5a'), undefined, 7) }, (o, t) => { o.position.x = Math.sin(t * 1.7) * 0.05; o.position.y += Math.sin(t * 2.3) * 0.07; o.rotation.z = s * Math.sin(t * 17) * 0.65 })),
      part([0, 1.08, 0], m => { m.soft(0, 0, 0, 0.032, 0.035, 0.1, hex('#a88a6a'), mid); for (const s of [-1, 1]) { m.tube([s * 0.015, 0.02, 0.09], [s * 0.06, 0.09, 0.14], 0.006, 0.006, 3, INK); puff(m, s * 0.022, 0.012, 0.09, 0.02, 0.02, 0.02, RED) } }, (o, t) => { o.position.x = Math.sin(t * 1.7) * 0.05; o.position.y += Math.sin(t * 2.3) * 0.07 }),
      glass([0, 0.78, 0], m => turned(m, [[0.27, 0], [0.27, 0.34], [0.2, 0.5], [0.05, 0.58]], WHITE, 14)),
    ],
  },
  // The sock that the great ball was begun with. One tile.
  'heath first': {
    still(m, of) { m.tube([0, 0, 0], [0, 0.1, 0], 0.38, 0.34, 14, of.dark); m.tube([0, 0.1, 0], [0, 0.62, 0], 0.2, 0.17, 12, STONE); m.tube([0, 0.62, 0], [0, 0.7, 0], 0.3, 0.34, 14, STONE); m.soft(0, 0.74, 0, 0.27, 0.06, 0.24, WOOLS[5], mid); m.tube([0, 0.74, 0], [0, 1.0, 0], 0.012, 0.012, 4, GOLD); sock(m, 0, 1.24, -0.02, 1.1, hex('#8a8a7a'), hex('#a86a5a')); disc(m, 0.13, 0.9, 0.025, 0.03, hex('#e8c0a0'), undefined, 7); m.soft(0, 1.46, 0, 0.05, 0.05, 0.05, GOLD, mid); m.box(-0.15, 0.3, 0.185, 0.3, 0.14, 0.012, GOLD); letters(m, '1', -0.02, 0.33, 0.2, 0.017, INK) },
    parts: () => [glass([0, 0.76, 0], m => turned(m, [[0.3, 0], [0.3, 0.42], [0.22, 0.6], [0.05, 0.68]], WHITE, 14))],
  },
  // Sweaters for those the other shops don't think of. Two tiles along the wall.
  'heath sweaters': {
    still(m, of) {
      m.box(-0.92, 0, -0.36, 1.84, 0.1, 0.7, of.dark); m.tube([0.0, 0.1, 0], [0.0, 0.62, 0], 0.03, 0.03, 6, of.wood); const c = WOOLS[4], d = WOOLS[1]
      for (let i = 0; i < 6; i++) m.tube([-0.3, 0.52 + i * 0.12, 0], [-0.3, 0.64 + i * 0.12, 0], 0.33 - i * 0.012, 0.32 - i * 0.012, 14, i % 3 === 1 ? d : c); m.tube([-0.3, 0.1, 0], [-0.3, 0.55, 0], 0.04, 0.04, 6, of.wood); m.tube([-0.3, 0.1, 0], [-0.3, 0.14, 0], 0.24, 0.2, 10, of.wood)
      for (const s of [-1, 0, 1]) { const x = -0.3 + s * 0.2; m.tube([-0.3 + s * 0.1, 1.2, 0], [x, 1.5 + (s ? 0 : 0.12), 0], 0.13, 0.095, 9, s ? c : d); m.tube([x, 1.5 + (s ? 0 : 0.12), 0], [x + s * 0.02, 1.58 + (s ? 0 : 0.12), 0], 0.11, 0.11, 9, CREAM); puff(m, x + s * 0.03, 1.66 + (s ? 0 : 0.12), 0, 0.08, 0.1, 0.08, PINE); m.tube([-0.3 + s * 0.26, 1.1, 0], [-0.3 + s * 0.52, 0.72, 0.06], s ? 0.11 : 0.001, s ? 0.08 : 0.001, 8, c) }
      // A long one with no sleeves at all, over a rail; and one that is mostly sleeves.
      for (const x of [0.36, 0.86]) m.tube([x, 0.1, -0.24], [x, 1.86, -0.24], 0.025, 0.025, 5, of.wood); m.tube([0.32, 1.84, -0.24], [0.9, 1.84, -0.24], 0.03, 0.03, 6, of.wood); ribbon(m, [[0.61, 0.2, 0.0], [0.61, 1.82, -0.18], [0.61, 1.9, -0.24], [0.61, 1.6, -0.32]], [1, 0, 0], 0.17, [WOOLS[3], WOOLS[3], CREAM], 0.12); m.box(0.42, 0.1, 0.02, 0.4, 0.13, 0.28, WOOLS[2])
      m.box(-0.84, 0.1, 0.24, 0.34, 0.16, 0.03, CREAM); m.box(-0.8, 0.19, 0.272, 0.22, 0.02, 0.004, INK); m.box(-0.8, 0.14, 0.272, 0.15, 0.02, 0.004, INK)
    },
  },
  // Buttons by the jar, and dice that somebody has knitted. Two tiles along the wall.
  'heath buttons': {
    still(m, of, r) {
      shelves(m, 2, of, [0.52, 0.98, 1.44], 1.86)
      m.box(-0.84, 0.03, -0.34, 1.68, 0.42, 0.4, of.dark); for (let i = 0; i < 4; i++) { m.box(-0.8 + i * 0.41, 0.07, 0.065, 0.37, 0.34, 0.012, lit(of.wood, 1.15)); disc(m, -0.615 + i * 0.41, 0.24, 0.08, 0.06, PACKS[i], undefined, 10); for (const s of [-1, 1]) m.box(-0.615 + i * 0.41 + s * 0.02 - 0.006, 0.234, 0.084, 0.012, 0.012, 0.003, INK) }
      for (let j = 0; j < 2; j++) for (let i = 0; i < 5; i++) { const x = -0.66 + i * 0.33, y = [0.52, 1.44][j], c = PACKS[(i + j * 3) % 7]; m.tube([x, y, -0.12], [x, y + 0.26, -0.12], 0.13, 0.13, 10, mix(c, WHITE, 0.45)); for (let q = 0; q < 7; q++) disc(m, x - 0.08 + r() * 0.16, y + 0.03 + q * 0.03, 0.012 + q * 0.001, 0.032, lit(c, 0.8 + r() * 0.5), undefined, 7); m.tube([x, y + 0.26, -0.12], [x, y + 0.31, -0.12], 0.11, 0.12, 10, of.metal) }
      for (let i = 0; i < 4; i++) { const x = -0.62 + i * 0.42, k = 0.22 + (i % 2) * 0.05, c = WOOLS[i * 2]; m.box(x - k / 2, 0.98, -0.22, k, k, k, c); for (const [u, v] of [[-0.25, 0.25], [0.25, -0.25], ...(i % 2 ? [[0, 0]] : [[-0.25, -0.25], [0.25, 0.25]])]) disc(m, x + u * k, 0.98 + k / 2 + v * k, -0.22 + k + 0.004, k * 0.1, CREAM, undefined, 7) } for (let i = 0; i < 3; i++) skein(m, -0.5 + i * 0.45, 2.02, -0.14, 0.12, WOOLS[(i * 3 + 1) % 9])
    },
  },
  // Somebody small in a basket, who looks whether you're still there. One tile.
  'heath lamb': {
    still(m) { m.tube([0, 0, 0], [0, 0.3, 0], 0.32, 0.42, 14, STRAW); for (let i = 0; i < 3; i++) hoop(m, 0, 0.07 + i * 0.1, 0, 0.35 + i * 0.033, 0.018, lit(STRAW, 0.78), true, 14); hoop(m, 0, 0.31, 0, 0.42, 0.035, lit(STRAW, 1.08), true, 16); m.soft(0, 0.28, 0, 0.36, 0.08, 0.36, WOOLS[2], mid); for (let i = 0; i < 10; i++) m.box(-0.4 + i * 0.085, 0.13, 0.36 - Math.abs(i - 4.5) * 0.045, 0.05, 0.18, 0.02, i % 2 ? WOOLS[2] : CREAM) },
    parts: () => { const up = (t: number) => { const u = t % 8; return u < 5 ? Math.min(1, Math.min(u, 5 - u) * 2.2) : 0 }; return [part([0, 0.34, -0.06], m => { puff(m, 0, 0, 0, 0.25, 0.17, 0.22, FLEECE); for (let i = 0; i < 8; i++) puff(m, Math.cos(i * 0.785) * 0.2, 0.06, Math.sin(i * 0.785) * 0.17, 0.1, 0.09, 0.1, lit(FLEECE, 0.95 + (i % 3) * 0.04)) }, (o, t) => o.scale.set(1, 1 + Math.sin(t * 2) * 0.04, 1)), part([0, 0.42, 0.1], m => muzzle(m, 1.05, { cap: WOOLS[0] }), (o, t) => { o.position.y += up(t) * 0.22; o.rotation.y = up(t) === 1 ? Math.sin(t * 1.9) * 0.6 : 0; o.rotation.z = up(t) === 1 ? Math.sin(t * 1.2) * 0.15 : 0 })] },
  },
  // Umbrellas, as they come back from outdoors on the heath. One tile.
  'heath umbrellas': {
    still(m, of) {
      m.tube([0, 0, 0], [0, 0.5, 0], 0.26, 0.3, 12, of.dark); for (const y of [0.1, 0.42]) hoop(m, 0, y, 0, 0.27 + y * 0.08, 0.02, GOLD, true, 14); m.tube([0, 0.44, 0], [0, 0.45, 0], 0.27, 0.27, 12, INK)
      for (const [x, z, h, c, k] of [[-0.14, -0.08, 1.35, 3, 0.36], [0.15, 0.02, 1.12, 2, 0.32]] as [number, number, number, number, number][]) { const u = x * 1.7, P = (a: number, q: number, y: number): V3 => [u + Math.cos(a) * q, y, z + Math.sin(a) * q]; m.tube([x, 0.2, z], [u, h, z], 0.018, 0.018, 5, OAK); for (let i = 0; i < 8; i++) { const a = (i / 8) * TAU, b = ((i + 1) / 8) * TAU, q = i % 2 ? WOOLS[c] : CREAM; m.quad(P(a, 0.03, h - 0.02), P(b, 0.03, h - 0.02), P(b, k, h + 0.24), P(a, k, h + 0.24), lit(q, 0.85)); m.quad(P(b, 0.03, h - 0.02), P(a, 0.03, h - 0.02), P(a, k, h + 0.24), P(b, k, h + 0.24), q); m.tube(P(a, k, h + 0.24), P(a, k * 1.12, h + 0.31), 0.01, 0.008, 3, IRON) } }
      m.tube([0.02, 0.3, 0.16], [0.05, 0.86, 0.2], 0.06, 0.02, 7, WOOLS[5]); m.tube([0.05, 0.86, 0.2], [0.06, 1.0, 0.21], 0.014, 0.014, 4, OAK)
    },
    parts: () => [part([0.05, 0.5, 0.33], m => puff(m, 0, 0, 0, 0.018, 0.028, 0.018, hex('#a8c8f0')), (o, t) => { const u = (t * 0.6) % 1; o.position.y -= u * u * 0.48 })],
  },
  // A cactus that needs no water. One tile.
  'heath cactus': {
    still(m, of) {
      m.box(-0.3, 0, -0.3, 0.6, 0.42, 0.6, of.wood); m.box(-0.34, 0.42, -0.34, 0.68, 0.05, 0.68, of.dark); m.tube([0, 0.47, 0], [0, 0.72, 0], 0.18, 0.25, 12, WOOLS[3]); m.tube([0, 0.66, 0], [0, 0.74, 0], 0.27, 0.27, 12, CREAM); m.tube([0, 0.73, 0], [0, 0.745, 0], 0.22, 0.22, 12, hex('#6a4a3a'))
    },
    parts: () => [part([0, 0.72, 0], m => { const c = WOOLS[4], col = (x: number, y: number, z: number, h: number, k: number) => { for (let i = 0; i < 9; i++) { const a = (i / 9) * TAU; m.tube([x + Math.cos(a) * k, y, z + Math.sin(a) * k], [x + Math.cos(a) * k, y + h, z + Math.sin(a) * k], k * 0.34, k * 0.34, 5, lit(c, i % 2 ? 0.9 : 1.15)) } m.soft(x, y + h, z, k * 1.25, k * 1.1, k * 1.25, lit(c, 1.05), mid) }; col(0, 0, 0, 0.62, 0.13); for (const s of [-1, 1]) { m.tube([s * 0.1, 0.24 + (s > 0 ? 0.12 : 0), 0], [s * 0.3, 0.27 + (s > 0 ? 0.12 : 0), 0], 0.075, 0.075, 7, c); col(s * 0.31, 0.27 + (s > 0 ? 0.12 : 0), 0, 0.2, 0.065) } for (const [x, y, z] of [[0.04, 0.75, 0.03], [0.31, 0.68, 0]]) for (let i = 0; i < 6; i++) puff(m, x + Math.cos(i * 1.05) * 0.055, y, z + Math.sin(i * 1.05) * 0.055, 0.035, 0.025, 0.035, i % 2 ? WOOLS[0] : WOOLS[6]); for (const s of [-1, 1]) m.box(s * 0.05 - 0.014, 0.42, 0.165, 0.028, 0.045, 0.01, INK); m.box(-0.03, 0.35, 0.165, 0.06, 0.014, 0.01, INK) }, (o, t) => { o.rotation.z = Math.sin(t * 1.3) * 0.05 })],
  },
  // What winds a hank into a ball: arms like an umbrella's, that go round. One tile.
  'heath swift': {
    still(m, _, r) { for (let i = 0; i < 3; i++) { const a = (i / 3) * TAU + 0.5; m.tube([0, 0.18, 0], [Math.cos(a) * 0.36, 0, Math.sin(a) * 0.36], 0.04, 0.03, 6, OAK) } m.tube([0, 0.14, 0], [0, 1.28, 0], 0.035, 0.03, 7, OAK); puff(m, 0, 1.32, 0, 0.06, 0.06, 0.06, GOLD); skein(m, 0.32, 0.12, 0.3, 0.12, some(r, WOOLS)) },
    parts: (_, r) => { const c = some(r, WOOLS); return [part([0, 0.86, 0], m => { for (let i = 0; i < 8; i++) { const a = (i / 8) * TAU, x = Math.cos(a) * 0.42, z = Math.sin(a) * 0.42; m.tube([0, -0.26, 0], [x, 0, z], 0.014, 0.012, 4, PINE); m.tube([0, 0.3, 0], [x, 0, z], 0.014, 0.012, 4, PINE) } for (let j = 0; j < 4; j++) hoop(m, 0, -0.06 + j * 0.04, 0, 0.42, 0.024, lit(c, 0.88 + j * 0.1), true, 16); hoop(m, 0, 0, 0, 0.44, 0.02, lit(c, 1.3), true, 8) }, (o, t) => { o.rotation.y = t * 1.3 })] },
  },
}
