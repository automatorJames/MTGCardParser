import { boardOf, hoop, part, puffs, wheel } from '../../towns/kit.ts'
import type { Model } from '../../models.ts'
import { hex, lit, mix, type RGB } from '../../pixels.ts'
import { carModel, cogModel } from '../cog.ts'
import { cat, catHead } from '../homely.ts'
import { card, CREAM, disc, FRAMES, INK, join, letters, PACKS, row, sign, some, type V3 } from '../kit.ts'
import { BLUE, dragon, GREEN, mid, type Odd, PEWTER, PINK, RED, shelves, stool, table, TAU, WHITE, YELLOW } from './kit.ts'

// What stands in the shops of the works alone (world/shops/lands/works.ts): machines for post, for cards and for being on time, and most of them move.

const BRASS = hex('#d8a34a'), COPPER = hex('#b8703a'), STEEL = hex('#9aa4a4'), OIL = hex('#3f3a34'), WOOD = hex('#7a5638'), PAPER = hex('#efe3c6'), MANILA = hex('#d8b47a'), STRING = hex('#8a6a48'), AMBER = hex('#ffcf6a')
/** So far from 0 to 1 as something is on its way between two times, starting and stopping gently. */
const ease = (t: number, from: number, to: number) => { const u = Math.max(0, Math.min(1, (t - from) / (to - from))); return u * u * (3 - 2 * u) }
/** A sheet or an envelope that lies flat, turned by a. */
function sheet(m: Model, x: number, y: number, z: number, a: number, w: number, d: number, c: RGB, tilt = 0) {
  const p = (u: number, v: number): V3 => [x + Math.cos(a) * u - Math.sin(a) * v, y + (u + v) * tilt, z + Math.sin(a) * u + Math.cos(a) * v]
  m.quad(p(-w / 2, d / 2), p(w / 2, d / 2), p(w / 2, -d / 2), p(-w / 2, -d / 2), c)
}
/** A letter that lies about: with its flap, and sometimes a seal. */
function letter(m: Model, x: number, y: number, z: number, a: number, r: () => number, tilt = 0, k = 1) {
  const c = some(r, [PAPER, PAPER, WHITE, MANILA, hex('#e8c8c0'), hex('#c8d8e0')]); sheet(m, x, y, z, a, 0.24 * k, 0.16 * k, c, tilt)
  if (r() < 0.45) sheet(m, x, y + 0.006, z, a, 0.05 * k, 0.05 * k, RED, tilt); else sheet(m, x + Math.cos(a) * 0.07 * k, y + 0.006, z + Math.sin(a) * 0.07 * k, a, 0.045 * k, 0.05 * k, some(r, PACKS), tilt)
}
/** A parcel with string about it. */
function parcel(m: Model, x: number, y: number, z: number, w: number, h: number, d: number, c: RGB = MANILA) {
  m.box(x - w / 2, y, z - d / 2, w, h, d, c); m.box(x - 0.012, y - 0.001, z - d / 2 - 0.006, 0.024, h + 0.008, d + 0.012, STRING); m.box(x - w / 2 - 0.006, y + h * 0.55, z - d / 2 - 0.006, w + 0.012, 0.022, d + 0.012, STRING); m.box(x + w * 0.16, y + h * 0.16, z + d / 2 + 0.002, w * 0.26, h * 0.24, 0.006, WHITE)
}
function suitcase(m: Model, x: number, y: number, z: number, w: number, h: number, d: number, c: RGB) { m.box(x - w / 2, y, z - d / 2, w, h, d, c); for (const s of [-1, 1]) m.box(x + s * w * 0.3 - 0.025, y - 0.002, z - d / 2 - 0.006, 0.05, h + 0.008, d + 0.014, lit(c, 0.65)); m.box(x - 0.08, y + h, z - 0.02, 0.16, 0.05, 0.04, OIL); m.box(x + w * 0.02, y + h * 0.3, z + d / 2 + 0.003, w * 0.18, h * 0.32, 0.005, YELLOW) }
/** A round dial that faces south, with marks on it. */
function dial(m: Model, x: number, y: number, z: number, k: number, rim: RGB = BRASS, face: RGB = CREAM) { m.tube([x, y, z - 0.04], [x, y, z], k * 1.14, k * 1.14, 18, rim); disc(m, x, y, z + 0.004, k, face, undefined, 18); for (let i = 0; i < 12; i++) { const a = (i / 12) * TAU, q = k * 0.84, s = i % 3 ? k * 0.05 : k * 0.09; m.box(x + Math.cos(a) * q - s / 2, y + Math.sin(a) * q - s / 2, z + 0.005, s, s, 0.004, INK) } }
/** A hand on it, that points up and turns about its foot. */
const hand = (m: Model, k: number, wide: number, c: RGB = INK) => { m.box(-wide / 2, -k * 0.16, 0, wide, k, 0.012, c); m.box(-wide, k * 0.62, 0, wide * 2, k * 0.12, 0.012, c) }

/** Where the windows of the dining car are, from its middle one, and how far to either side the country goes by before it is behind the wall. */
export const VIEW = { every: 3, half: 1.15, far: 4.62 }
/** Two benches with high backs and a table between them, at a window. */
function booth(m: Model, c: RGB, r: () => number) {
  for (const s of [-1, 1]) {
    m.box(s * 0.98 - 0.3, 0, -0.86, 0.6, 0.3, 1.42, WOOD); m.box(s * 0.98 - 0.3, 0.3, -0.84, 0.6, 0.09, 1.38, c); m.box(s * 1.32 - 0.06, 0.1, -0.88, 0.12, 0.98, 1.46, WOOD); m.box(s * 1.24 - 0.03, 0.42, -0.84, 0.06, 0.5, 1.38, lit(c, 1.12)); m.tube([s * 1.32, 1.1, -0.88], [s * 1.32, 1.1, 0.58], 0.05, 0.05, 7, BRASS)
  }
  m.box(-0.06, 0, 0.2, 0.12, 0.58, 0.12, OIL); m.box(-0.56, 0.58, -0.88, 1.12, 0.06, 1.36, lit(WOOD, 1.3)); m.box(-0.57, 0.575, 0.46, 1.14, 0.07, 0.03, BRASS)
  // A lamp with a shade by the window; two decks and two cups, one of them always full.
  m.tube([0, 0.64, -0.62], [0, 0.94, -0.62], 0.025, 0.02, 6, BRASS); m.tube([0, 0.9, -0.62], [0, 1.1, -0.62], 0.15, 0.08, 10, AMBER, 'glow'); m.tube([0, 0.64, -0.62], [0, 0.67, -0.62], 0.09, 0.07, 9, BRASS)
  for (const s of [-1, 1]) { for (let i = 0; i < 4; i++) card(m, s * 0.36, 0.642, -0.36 + i * 0.17, r() < 0.7 ? some(r, FRAMES) : null, true, 1.05); for (let i = 0; i < 2; i++) card(m, s * 0.15, 0.642, -0.2 + i * 0.24, some(r, FRAMES), false, 1.05); m.box(s * 0.42 - 0.06, 0.64, 0.3, 0.12, 0.07, 0.13, PACKS[Math.floor(r() * 7)]); m.tube([s * 0.22, 0.64, 0.36], [s * 0.22, 0.71, 0.36], 0.04, 0.055, 8, WHITE) }
}
/** The country outside, painted flat, as it goes by: things by how fast they do, how far apart and how far back. */
const passing = (n: number, pace: number, z: number, paint: (m: Model, i: number) => void, y = 0) => Array.from({ length: n }, (_, i) => part([0, y, z], m => paint(m, i), (o, t) => { o.position.x = VIEW.far - ((t * pace + (i / n) * VIEW.far * 2) % (VIEW.far * 2)) }))

export const WORKS: Record<string, Odd> = {
  // Tubes with a wind in them, for whatever is in a hurry. Three tiles along the wall.
  'works tubes': {
    still(m, of) {
      m.box(-1.36, 0, -0.38, 2.72, 0.66, 0.56, of.wood); for (let i = 0; i < 4; i++) { m.box(-1.28 + i * 0.66, 0.1, 0.18, 0.58, 0.46, 0.012, lit(of.cloth, 1.1)); m.box(-1.06 + i * 0.66, 0.36, 0.19, 0.14, 0.05, 0.03, BRASS) } m.box(-1.42, 0.66, -0.4, 2.84, 0.06, 0.64, of.dark)
      m.box(-1.3, 0.72, -0.4, 2.6, 1.12, 0.09, OIL); m.tube([-1.3, 1.9, -0.2], [1.3, 1.9, -0.2], 0.1, 0.1, 10, COPPER); for (const s of [-1, 1]) m.tube([s * 1.3, 1.9, -0.2], [s * 1.3, 0.72, -0.24], 0.06, 0.06, 8, COPPER)
      ;['UP', 'DOWN', 'LOST', 'SOUP'].forEach((word, i) => { const x = -0.99 + i * 0.66; m.tube([x, 0.72, -0.18], [x, 0.98, -0.18], 0.17, 0.17, 12, BRASS); m.tube([x, 1.72, -0.2], [x, 1.98, -0.2], 0.17, 0.17, 12, BRASS); m.box(x - 0.1, 0.78, -0.02, 0.2, 0.14, 0.02, INK); boardOf(m, word, x, 0.45 + 0.6, 0.0, 0.021, CREAM, INK) })
      // Some that are waiting, and one that has been opened and was a sandwich.
      for (const [x, z] of [[-0.62, 0.1], [0.08, 0.12]]) { m.tube([x - 0.13, 0.78, z], [x + 0.13, 0.78, z], 0.06, 0.06, 9, COPPER); for (const s of [-1, 1]) m.tube([x + s * 0.13, 0.78, z], [x + s * 0.17, 0.78, z], 0.066, 0.066, 9, BRASS) } m.box(0.66, 0.72, 0.02, 0.2, 0.04, 0.16, hex('#e8c88a')); m.box(0.67, 0.76, 0.03, 0.18, 0.02, 0.14, GREEN); m.box(0.66, 0.78, 0.02, 0.2, 0.04, 0.16, hex('#e8c88a'))
    },
    parts: () => [
      // Up in a hurry and down when it suits them; the one for soup always sinks.
      ...[0, 1, 2, 3].map(i => part([-0.99 + i * 0.66, 1.0, -0.2], m => { m.tube([0, 0, 0], [0, 0.24, 0], 0.095, 0.095, 9, i === 3 ? RED : COPPER); for (const y of [-0.03, 0.22]) m.tube([0, y, 0], [0, y + 0.05, 0], 0.11, 0.11, 9, BRASS); m.box(-0.05, 0.05, 0.092, 0.1, 0.13, 0.006, PAPER) }, (o, t) => { const u = (t * (0.19 + i * 0.03) + i * 0.31) % 1, y = i === 3 ? Math.abs(Math.sin(u * TAU)) * 0.55 : u < 0.3 ? 0 : u < 0.4 ? ease(u, 0.3, 0.4) : u < 0.7 ? 1 : 1 - ease(u, 0.7, 0.78); o.position.y += y * 0.72; o.visible = i === 3 || y < 0.97 })),
      part([0, 0.98, -0.2], m => { for (let i = 0; i < 4; i++) m.tube([-0.99 + i * 0.66, 0, 0], [-0.99 + i * 0.66, 0.76, 0], 0.14, 0.14, 12, hex('#d8f0f0')) }, () => {}, 0.22),
    ],
  },
  // The long one: a belt with a box to each color before it, and a paddle behind it that knows which. Seven tiles by two.
  'works belt': {
    still(m, of, r) {
      for (const x of [-2.5, -1, 0.5, 2.1]) for (const z of [-0.72, -0.16]) m.box(x, 0, z, 0.1, 0.5, 0.1, OIL); m.box(-2.9, 0.42, -0.78, 5.7, 0.22, 0.78, of.cloth); m.box(-2.9, 0.62, -0.79, 5.7, 0.06, 0.06, BRASS); m.box(-2.9, 0.62, -0.04, 5.7, 0.03, 0.05, BRASS); m.box(-2.9, 0.64, -0.73, 5.7, 0.02, 0.69, hex('#2e2a2a')); for (const x of [-2.9, 2.8]) m.tube([x, 0.55, -0.74], [x, 0.55, -0.02], 0.12, 0.12, 12, STEEL)
      for (let i = 0; i < 26; i++) m.box(-2.8 + i * 0.215, 0.46, 0.002, 0.05, 0.05, 0.012, i % 3 ? BRASS : AMBER, i % 3 ? undefined : 'glow')
      for (let i = 0; i < 6; i++) {
        const x = -1.95 + i * 0.82, c = FRAMES[i], k = 0.31
        m.quad([x - 0.2, 0.52, 0.24], [x + 0.2, 0.52, 0.24], [x + 0.2, 0.65, -0.02], [x - 0.2, 0.65, -0.02], STEEL)
        for (const [u, v, w, d] of [[-k, 0.16, k * 2, 0.05], [-k, 0.71, k * 2, 0.05], [-k, 0.16, 0.05, 0.6], [k - 0.05, 0.16, 0.05, 0.6]]) m.box(x + u, 0, v, w, 0.42, d, c); m.box(x - 0.16, 0.12, 0.762, 0.32, 0.16, 0.008, CREAM); disc(m, x, 0.2, 0.775, 0.055, c, undefined, 10)
        for (let j = 0; j < 7; j++) card(m, x + (r() - 0.5) * 0.2, 0.2 + j * 0.026, 0.46 + (r() - 0.5) * 0.24, c, r() < 0.5, 1.5)
        m.box(x - 0.13, 0.64, -0.98, 0.26, 0.3, 0.14, OIL); m.box(x - 0.03, 0.84, -0.835, 0.06, 0.05, 0.01, i % 2 ? AMBER : hex('#8af0a0'), 'glow')
      }
      // Where it is fed, with a face that somebody painted on, and the box at the end for whatever is no color or too many.
      for (const x of [-3.42, -2.86]) for (const z of [-0.74, -0.12]) m.tube([x, 0, z], [x, 1.1, z], 0.045, 0.045, 6, OIL); m.tube([-3.14, 0.72, -0.43], [-3.14, 1.12, -0.43], 0.16, 0.5, 4, COPPER, 'plain', Math.PI / 4); m.tube([-3.14, 1.12, -0.43], [-3.14, 1.46, -0.43], 0.5, 0.56, 4, lit(COPPER, 1.1), 'plain', Math.PI / 4)
      for (const s of [-1, 1]) { disc(m, -3.14 + s * 0.15, 1.34, -0.03, 0.085, WHITE, undefined, 12); disc(m, -3.12 + s * 0.15, 1.33, -0.022, 0.04, INK, undefined, 10) } m.box(-3.34, 1.17, -0.055, 0.4, 0.05, 0.02, INK); for (let i = 0; i < 16; i++) card(m, -3.14 + (r() - 0.5) * 0.5, 1.45 + r() * 0.12, -0.43 + (r() - 0.5) * 0.5, some(r, FRAMES), r() < 0.5, 1.6); sign(m, 'FEED ME', -3.14, 0.42, -0.06, 0.026, CREAM, OIL, RED)
      m.box(2.98, 0, -0.72, 0.5, 0.44, 0.66, WOOD); m.box(3.03, 0.4, -0.67, 0.4, 0.05, 0.56, INK); boardOf(m, 'HMM', 3.23, 0.12, -0.055, 0.03, CREAM, INK); for (let i = 0; i < 3; i++) card(m, 3.2 + i * 0.03, 0.455, -0.5 + i * 0.14, YELLOW, i % 2 > 0, 1.6)
      m.box(-3.02, 0.15, 0.2, 0.5, 0.3, 0.34, WOOD); m.tube([-2.86, 0.45, 0.36], [-2.86, 0.62, 0.36], 0.07, 0.08, 9, WHITE); m.box(-2.72, 0.45, 0.28, 0.16, 0.1, 0.16, hex('#e8c88a')); for (const x of [-3.0, -2.6]) m.box(x, 0, 0.24, 0.06, 0.15, 0.26, WOOD)
    },
    parts: () => {
      // Every card has a box of its own to go to; the gold one rides to the end, every time, and is thought about.
      const n = 14, every = 1.15, pace = 0.62, long = n * every, stop = (i: number) => (i % 7 === 6 ? 3.22 : -1.95 + ((i * 5) % 7 % 6) * 0.82), at = (i: number, t: number) => (((t * 1 + i * every) % long) * pace) - 2.85
      const goes = (i: number) => (i % 7 === 6 ? 6 : ((i * 5) % 7) % 6)
      return [
        ...Array.from({ length: n }, (_, i) => part([0, 0.665, -0.4], m => { const c = goes(i) === 6 ? YELLOW : FRAMES[goes(i)]; card(m, 0, 0, 0, c, i % 3 === 1, 1.7) }, (o, t) => {
          const x = at(i, t), end = stop(i), past = (x - end) / pace
          o.position.x = Math.min(x, end); o.rotation.y = Math.sin(i * 3.7) * 0.2; o.visible = past < 0.75
          if (past > 0) { if (goes(i) === 6) { o.position.y -= ease(past, 0, 0.5) * 0.2; o.position.z = -0.4 } else { const u = Math.min(1, past / 0.7); o.position.z += u * 0.86; o.position.y -= u * u * 0.3; o.rotation.x = u * 0.5 } }
        })),
        ...FRAMES.map((c, b) => part([-1.95 + b * 0.82, 0.76, -0.8], m => { m.box(-0.17, -0.08, 0, 0.34, 0.17, 0.04, c); m.box(-0.025, -0.02, -0.16, 0.05, 0.05, 0.18, STEEL) }, (o, t) => { let hit = 0; for (let i = 0; i < n; i++) if (goes(i) === b) { const p = (at(i, t) - stop(i)) / pace; if (p > -0.12 && p < 0.5) hit = Math.max(hit, p < 0.12 ? ease(p, -0.12, 0.12) : 1 - ease(p, 0.12, 0.5)) } o.position.z += hit * 0.42 })),
        ...[-2.62, 2.5].map((x, i) => ({ model: cogModel(0.2, 8, i ? COPPER : BRASS), at: [x, 0.34, 0.08] as V3, move: (o: { rotation: { z: number } }, t: number) => { o.rotation.z = -t * 1.6 } })),
      ]
    },
  },
  // What drives everything: a wheel as high as a door, a rod, and a gauge that would rather not say. Three tiles along the wall.
  'works flywheel': {
    still(m, of) {
      m.box(-1.4, 0, -0.4, 2.8, 0.18, 0.84, OIL); for (const s of [-1, 1]) m.box(-0.45 + s * 0.0 - 0.09, 0.18, s * 0.2 - 0.16 - 0.04, 0.18, 0.98, 0.08, of.cloth); m.box(0.62, 0.18, -0.24, 0.74, 0.5, 0.44, of.cloth); m.tube([0.62, 0.78, -0.02], [1.34, 0.78, -0.02], 0.2, 0.2, 14, COPPER); for (const x of [0.62, 0.95, 1.28]) m.tube([x, 0.78, -0.02], [x + 0.06, 0.78, -0.02], 0.225, 0.225, 14, BRASS)
      m.tube([1.18, 0.95, -0.1], [1.18, 2.55, -0.2], 0.07, 0.07, 8, COPPER); m.tube([1.18, 1.5, -0.13], [1.18, 1.58, -0.13], 0.1, 0.1, 8, BRASS); dial(m, 0.95, 1.6, 0.06, 0.2); m.tube([0.95, 1.6, -0.1], [1.18, 1.6, -0.12], 0.04, 0.04, 6, BRASS); m.box(1.03, 1.62, 0.062, 0.1, 0.06, 0.004, RED)
      m.tube([-1.22, 0.18, 0.2], [-1.22, 0.4, 0.2], 0.09, 0.05, 8, STEEL); m.tube([-1.22, 0.38, 0.2], [-1.0, 0.52, 0.24], 0.018, 0.01, 5, STEEL); m.box(0.72, 0.68, 0.06, 0.2, 0.02, 0.12, WHITE); boardOf(m, 'DO NOT STOP IT', -0.15, 0.03, 0.445, 0.024, AMBER, INK)
    },
    parts: () => [
      part([-0.45, 1.2, -0.06], m => { wheel(m, 0.92, 0.055, 20, BRASS, OIL); hoop(m, 0, 0, 0, 0.8, 0.03, lit(COPPER, 0.9), false, 20); m.tube([0.45, 0, 0.04], [0.45, 0, 0.2], 0.05, 0.05, 8, STEEL) }, (o, t) => { o.rotation.z = -t * 1.3 }),
      part([0, 0, 0.12], m => m.box(0, -0.03, -0.02, 1, 0.06, 0.04, STEEL), (o, t) => { const a = -t * 1.3, x = -0.45 + Math.cos(a) * 0.45, y = 1.2 + Math.sin(a) * 0.45, u = 0.42 + Math.cos(a) * 0.12, v = 0.78, far = Math.hypot(u - x, v - y); o.position.x = x; o.position.y = y; o.rotation.z = Math.atan2(v - y, u - x); o.scale.set(far, 1, 1) }),
      part([0.42, 0.78, -0.02], m => { m.tube([0, 0, 0], [0.4, 0, 0], 0.045, 0.045, 8, STEEL); m.box(-0.06, -0.07, -0.07, 0.12, 0.14, 0.22, BRASS) }, (o, t) => { o.position.x += Math.cos(-t * 1.3) * 0.12 }),
      part([0.95, 1.6, 0.072], m => hand(m, 0.17, 0.014, RED), (o, t) => { o.rotation.z = -1.1 + Math.sin(t * 7) * 0.09 + Math.sin(t * 0.6) * 0.3 }),
      ...puffs(3, [1.18, 2.45, -0.15], 0.5, 0.08, hex('#e8e4dc'), 2.6, 0.2),
    ],
  },
  // The long table, down the middle of which a train goes round with what there is to eat. Two tiles by four.
  'works express': {
    still(m, of, r) {
      for (const z of [-1.5, 0, 1.5]) for (const s of [-1, 1]) { m.tube([s * 0.55, 0, z], [s * 0.2, 0.56, z], 0.045, 0.045, 6, OIL); m.box(s * 0.55 - 0.08, 0, z - 0.08, 0.16, 0.03, 0.16, BRASS) } m.box(-0.8, 0.56, -1.95, 1.6, 0.08, 3.9, WOOD); for (const s of [-1, 1]) m.box(s * 0.5 - 0.28, 0.64, -1.88, 0.56, 0.012, 3.76, lit(of.cloth, 0.95)); m.box(-0.82, 0.555, 1.94, 1.64, 0.09, 0.03, BRASS)
      const loop: V3[] = []; for (let i = 0; i <= 10; i++) { const a = Math.PI + (i / 10) * Math.PI; loop.push([Math.cos(a) * 0.14, 0, -1.55 + Math.sin(a) * 0.14]) } for (let i = 0; i <= 10; i++) { const a = (i / 10) * Math.PI; loop.push([Math.cos(a) * 0.14, 0, 1.55 + Math.sin(a) * 0.14]) }
      for (let i = 0; i < loop.length; i++) { const a = loop[i], b = loop[(i + 1) % loop.length]; m.tube([a[0], 0.652, a[2]], [b[0], 0.652, b[2]], 0.012, 0.012, 4, STEEL) } for (let i = 0; i < 25; i++) for (const s of [-1, 1]) m.box(s * 0.14 - 0.05, 0.641, -1.55 + i * 0.127, 0.1, 0.006, 0.03, OIL)
      // A hill in the middle for it to go through, with a sheep on it, and four games.
      m.soft(0, 0.66, 0, 0.26, 0.3, 0.3, hex('#6f9a4a'), r, 0.1); for (const s of [-1, 1]) for (const e of [-1, 1]) { m.box(s * 0.14 - 0.07, 0.64, e * 0.27 - 0.03, 0.14, 0.19, 0.06, PEWTER); m.box(s * 0.14 - 0.045, 0.64, e * 0.3 - 0.004, 0.09, 0.15, 0.008, INK) } m.soft(0.03, 0.99, 0.02, 0.055, 0.045, 0.04, WHITE, mid); m.soft(0.09, 1.01, 0.02, 0.022, 0.024, 0.02, INK, mid)
      for (const z of [-1.0, 0.9]) for (const s of [-1, 1]) { const c = some(r, FRAMES.slice(0, 5)); for (let i = 0; i < 4; i++) { card(m, s * 0.63, 0.654, z - 0.36 + i * 0.2, mix(c, hex('#8a7a58'), 0.45), r() < 0.5, 1.1); if (i) card(m, s * 0.38, 0.654, z - 0.36 + i * 0.2, r() < 0.8 ? c : FRAMES[5], r() < 0.3, 1.1) } m.box(s * 0.63 - 0.07, 0.652, z + 0.5, 0.14, 0.08, 0.19, hex('#5a3424')) }
      for (const z of [-1, 0.8]) for (const s of [-1, 1]) { m.tube([s * 1.35, 0, z], [s * 1.35, 0.34, z], 0.05, 0.05, 6, STEEL); m.tube([s * 1.35, 0.34, z], [s * 1.35, 0.4, z], 0.24, 0.24, 12, BRASS) } sign(m, 'EXPRESS', 0, 0.28, 1.93, 0.03, of.cloth, BRASS, CREAM)
    },
    parts: () => {
      const k = 0.14, side = 3.1, round = Math.PI * k, all = 2 * (side + round), way = (s: number): [number, number, number] => { let u = ((s % all) + all) % all; if (u < side) return [k, -side / 2 + u, -Math.PI / 2]; u -= side; if (u < round) { const a = u / k; return [Math.cos(a) * k, side / 2 + Math.sin(a) * k, -Math.PI / 2 - a] } u -= round; if (u < side) return [-k, side / 2 - u, Math.PI / 2]; const a = (u - side) / k; return [-Math.cos(a) * k, -side / 2 - Math.sin(a) * k, Math.PI / 2 - a] }
      const engine = carModel(0, 0), flat = (m: Model) => { m.box(-0.2, 0.06, -0.13, 0.4, 0.05, 0.26, OIL); for (const x of [-0.12, 0.12]) for (const z of [-0.13, 0.13]) m.tube([x, 0.06, z - 0.02], [x, 0.06, z + 0.02], 0.06, 0.06, 8, BRASS) }
      const loads: ((m: Model) => void)[] = [
        m => { for (const [x, z] of [[-0.09, 0], [0.09, 0.02]]) m.soft(x, 0.17, z, 0.1, 0.08, 0.1, hex('#d89a4a'), mid); m.soft(0, 0.27, 0, 0.09, 0.07, 0.09, hex('#d89a4a'), mid) },
        m => { m.tube([0, 0.11, 0], [0, 0.3, 0], 0.09, 0.12, 10, WHITE); m.tube([0, 0.285, 0], [0, 0.29, 0], 0.105, 0.105, 10, hex('#8a5a30')) },
        m => { m.box(-0.14, 0.11, -0.1, 0.28, 0.05, 0.2, hex('#e8c88a')); m.box(-0.15, 0.16, -0.11, 0.3, 0.03, 0.22, GREEN); m.box(-0.14, 0.19, -0.1, 0.28, 0.05, 0.2, hex('#e8c88a')) },
        m => { m.soft(0, 0.2, 0, 0.13, 0.11, 0.12, PINK, mid); m.soft(0, 0.31, 0, 0.035, 0.035, 0.035, RED, mid) },
      ]
      return [engine, ...loads].map((l, i) => { const run = (o: Parameters<ReturnType<typeof part>['move']>[0], t: number) => { const [x, z, a] = way(t * 0.55 - i * 0.27 + (i ? -0.02 : 0)); o.position.x = x; o.position.z = z; o.rotation.y = a; o.scale.setScalar(0.62) }; return typeof l === 'function' ? part([0, 0.662, 0], m => { flat(m); l(m) }, run) : { model: l, at: [0, 0.662, 0] as V3, move: run } })
    },
  },
  // A bench for waiting, under a board that says for how long. Three tiles along the wall.
  'works board': {
    still(m, of) {
      for (const s of [-1, 1]) { m.box(s * 1.1 - 0.05, 0, -0.34, 0.1, 0.4, 0.5, OIL); m.tube([s * 1.1, 0.38, -0.32], [s * 1.1, 0.86, -0.36], 0.035, 0.035, 6, OIL) } for (let i = 0; i < 4; i++) m.box(-1.3, 0.4, -0.3 + i * 0.125, 2.6, 0.045, 0.1, lit(WOOD, 1.1 + (i % 2) * 0.12)); for (let i = 0; i < 2; i++) m.box(-1.3, 0.56 + i * 0.16, -0.35, 2.6, 0.11, 0.04, lit(WOOD, 1.2))
      m.box(-1.32, 1.12, -0.4, 2.64, 1.24, 0.1, BRASS); m.box(-1.25, 1.18, -0.31, 2.5, 1.12, 0.03, INK); m.box(-1.25, 2.02, -0.29, 2.5, 0.28, 0.012, of.cloth); letters(m, 'ROUNDS', -1.16, 2.08, -0.272, 0.032, CREAM); dial(m, 1.02, 2.16, -0.25, 0.13)
      ;['ROUND 1', 'ROUND 2', 'LUNCH'].forEach((s, i) => { const y = 1.77 - i * 0.255; for (let j = 0; j < 2; j++) m.box(-1.2 + j * 1.24, y - 0.045, -0.282, 1.18, 0.21, 0.01, hex('#3a3540')); letters(m, s, -1.14, y, -0.268, 0.026, AMBER, 'glow') })
      suitcase(m, -0.95, 0.445, -0.08, 0.5, 0.32, 0.2, hex('#8a4a34')); suitcase(m, -0.86, 0.79, -0.1, 0.36, 0.2, 0.18, hex('#4a6a7a')); m.tube([1.18, 0.44, 0.1], [1.26, 1.05, -0.24], 0.05, 0.012, 7, hex('#3a4a6a')); m.tube([1.26, 1.05, -0.24], [1.27, 1.12, -0.28], 0.015, 0.015, 5, WOOD)
      parcel(m, 0.72, 0.445, -0.1, 0.3, 0.2, 0.26)
    },
    parts: () => {
      const say = [['LATE', 'LATER', 'LATE', 'NEVER'], ['LATER', 'MAYBE', 'ASK BOB', 'LATER'], ['ON TIME', 'ON TIME', 'ON TIME', 'SOUP']]
      return [...say.flatMap((words, row) => words.map((s, n) => part([0.1, 1.82 - row * 0.255, -0.27], m => letters(m, s, 0, -0.05, 0, 0.026, row === 2 ? hex('#8af0a0') : hex('#ff9a5a'), 'glow'), (o, t) => { const u = (t + row * 0.35) % 6, now = Math.floor((t + row * 0.35) / 6) % 4 === n; o.visible = now; o.scale.y = u < 0.5 ? Math.max(0.05, Math.abs(Math.cos(u * 25))) : 1 }))), part([1.02, 2.16, -0.24], m => hand(m, 0.11, 0.012), (o, t) => { o.rotation.z = -Math.floor(t) * 0.105 })]
    },
  },
  // What was left on the train: shelves of it, three tiles wide, and a bag that hasn't settled down.
  'works lost': {
    still(m, of, r) {
      shelves(m, 3, of, [0.4, 1.02, 1.6], 2.16, 0.5)
      // Umbrellas, a horn and a globe; boots, a goose and a clock; and books on top of each other.
      for (let i = 0; i < 6; i++) { const x = -1.22 + i * 0.1, c = [RED, BLUE, OIL, GREEN, YELLOW, OIL][i]; m.tube([x, 0.42, -0.1], [x + 0.03, 0.88, -0.2], 0.012, 0.045, 6, c); m.tube([x + 0.03, 0.88, -0.2], [x + 0.035, 0.98, -0.2], 0.012, 0.012, 4, WOOD) } m.box(-1.3, 0.4, -0.16, 0.72, 0.18, 0.2, of.metal)
      m.tube([-0.2, 0.5, -0.1], [0.12, 0.62, -0.08], 0.05, 0.08, 9, BRASS); m.tube([0.12, 0.62, -0.08], [0.32, 0.8, 0.02], 0.08, 0.2, 12, BRASS); hoop(m, -0.1, 0.66, -0.12, 0.17, 0.035, BRASS, false, 14); m.tube([0.86, 0.4, -0.1], [0.86, 0.46, -0.1], 0.13, 0.04, 10, WOOD); m.soft(0.86, 0.68, -0.1, 0.2, 0.2, 0.2, BLUE, r); for (const [x, y] of [[-0.05, 0.05], [0.07, -0.06], [0.02, 0.12]]) m.soft(0.86 + x, 0.68 + y, 0.05, 0.07, 0.06, 0.05, GREEN, mid)
      for (const [x, c] of [[-1.15, OIL], [-0.92, OIL], [-0.62, RED]] as [number, RGB][]) { m.tube([x, 1.06, -0.18], [x, 1.32, -0.18], 0.075, 0.085, 8, c); m.box(x - 0.07, 1.02, -0.24, 0.14, 0.1, 0.3, lit(c, 0.9)) } m.soft(-0.1, 1.17, -0.1, 0.19, 0.14, 0.12, WHITE, mid); m.tube([0.05, 1.22, -0.1], [0.11, 1.47, -0.08], 0.05, 0.035, 7, WHITE); m.soft(0.13, 1.49, -0.07, 0.055, 0.045, 0.045, WHITE, mid); m.tube([0.17, 1.49, -0.07], [0.27, 1.47, -0.07], 0.03, 0.01, 6, hex('#f0a030')); dial(m, 0.86, 1.3, 0.0, 0.2); m.box(0.62, 1.02, -0.2, 0.48, 0.1, 0.2, WOOD)
      row(m, -1.25, 1.6, -0.26, 0.95, r, undefined, 0.26, 0.36); m.tube([0.0, 1.6, -0.1], [0.0, 1.78, -0.1], 0.11, 0.1, 9, hex('#e8f0f0')); m.box(-0.06, 1.63, -0.02, 0.12, 0.05, 0.03, WHITE); m.box(-0.05, 1.66, 0.012, 0.1, 0.012, 0.004, PINK); suitcase(m, 0.55, 1.6, -0.12, 0.5, 0.3, 0.24, hex('#8a4a34')); m.tube([1.12, 1.6, -0.12], [1.12, 1.92, -0.12], 0.13, 0.13, 10, OIL); m.tube([1.12, 1.6, -0.12], [1.12, 1.63, -0.12], 0.21, 0.21, 12, OIL)
      for (let i = 0; i < 11; i++) { const x = -1.2 + i * 0.235, y = [1.06, 0.44, 1.64][i % 3]; m.box(x, y - 0.1, 0.09, 0.09, 0.07, 0.006, MANILA) } sign(m, 'LOST PROPERTY', 0, 2.22, -0.2, 0.026, of.cloth, BRASS, CREAM)
    },
    parts: () => [part([0.0, 1.62, 0.02], m => { m.box(-0.05, 0.05, 0.01, 0.1, 0.04, 0.02, WHITE) }, (o, t) => { o.position.y += t % 5 < 1 ? Math.abs(Math.sin(t * 16)) * 0.03 : 0.0 }), part([0.55, 0.44, 0.06], m => { m.soft(0, 0.1, 0, 0.17, 0.12, 0.1, hex('#6a4a6a'), mid); hoop(m, 0, 0.24, 0, 0.07, 0.014, OIL, false, 10); m.box(-0.05, 0.19, 0.06, 0.1, 0.03, 0.03, BRASS) }, (o, t) => { const u = t % 4; if (u < 0.9) { o.position.y += Math.abs(Math.sin(u * 10.5)) * 0.07; o.rotation.z = Math.sin(u * 21) * 0.18 } })],
  },
  // Tea, on wheels. Two tiles.
  'works trolley': {
    still(m, of) {
      for (const x of [-0.72, 0.72]) for (const z of [-0.3, 0.3]) { m.tube([x, 0.08, z], [x, 0.98, z], 0.022, 0.022, 6, BRASS); m.tube([x, 0.08, z - 0.025], [x, 0.08, z + 0.025], 0.08, 0.08, 10, OIL) } for (const y of [0.22, 0.66]) { m.box(-0.78, y, -0.35, 1.56, 0.045, 0.7, WOOD); m.box(-0.78, y + 0.04, 0.34, 1.56, 0.05, 0.015, BRASS) } m.tube([0.72, 0.98, -0.3], [0.72, 0.98, 0.3], 0.022, 0.022, 6, BRASS); m.tube([-0.72, 0.98, -0.3], [-0.72, 0.98, 0.3], 0.022, 0.022, 6, BRASS)
      m.tube([-0.4, 0.7, -0.05], [-0.4, 0.76, -0.05], 0.17, 0.2, 12, OIL); m.tube([-0.4, 0.76, -0.05], [-0.4, 1.18, -0.05], 0.2, 0.22, 12, COPPER); m.tube([-0.4, 0.86, 0.14], [-0.4, 0.86, 0.26], 0.025, 0.02, 6, BRASS); m.tube([-0.4, 0.94, -0.05], [-0.4, 0.98, -0.05], 0.225, 0.225, 12, BRASS)
      for (let i = 0; i < 6; i++) { const x = -0.02 + (i % 3) * 0.13, z = 0.02 + Math.floor(i / 3) * 0.18; m.tube([x, 0.7, z], [x, 0.78, z], 0.035, 0.05, 8, WHITE) } m.tube([0.5, 0.7, -0.05], [0.5, 0.74, -0.05], 0.2, 0.2, 14, WHITE); m.tube([0.5, 0.74, -0.05], [0.5, 0.86, -0.05], 0.15, 0.15, 14, hex('#8a5230')); m.tube([0.5, 0.86, -0.05], [0.5, 0.89, -0.05], 0.155, 0.15, 14, PINK); m.soft(0.5, 0.92, -0.05, 0.035, 0.035, 0.035, RED, mid)
      for (let i = 0; i < 3; i++) m.tube([-0.52 + i * 0.34, 0.265, 0], [-0.52 + i * 0.34, 0.45, 0], 0.13, 0.13, 10, [of.cloth, RED, BRASS][i]); m.box(0.4, 0.265, -0.2, 0.26, 0.2, 0.36, MANILA)
    },
    parts: () => [part([-0.4, 1.18, -0.05], m => { m.tube([0, 0, 0], [0, 0.07, 0], 0.22, 0.1, 12, lit(COPPER, 1.15)); m.soft(0, 0.1, 0, 0.035, 0.035, 0.035, OIL, mid) }, (o, t) => { const u = t % 3.2; if (u < 0.8) { o.position.y += Math.abs(Math.sin(u * 24)) * 0.04; o.rotation.z = Math.sin(u * 24) * 0.08 } }), ...puffs(3, [-0.4, 1.24, -0.05], 0.55, 0.07, WHITE, 2.8, 0.14)],
  },
  // A castle of parcels, with a way in for anybody under four feet. Four tiles by one.
  'works fort': {
    still(m, of, r) {
      const tone = () => lit(some(r, [MANILA, MANILA, hex('#c89a62'), hex('#b8885a'), hex('#d8c8a0')]), 0.94 + r() * 0.12)
      for (const s of [-1, 1]) { parcel(m, s * 1.5, 0, 0, 0.72, 0.52, 0.66, tone()); parcel(m, s * 1.46, 0.52, -0.02, 0.6, 0.44, 0.56, tone()); parcel(m, s * 1.52, 0.96, 0.02, 0.46, 0.36, 0.44, tone()); parcel(m, s * 0.86, 0, 0.02, 0.5, 0.42, 0.56, tone()); parcel(m, s * 0.82, 0.42, 0, 0.54, 0.38, 0.5, tone()) }
      m.box(-0.62, 0.8, -0.26, 1.24, 0.3, 0.5, tone()); m.box(-0.63, 0.92, -0.27, 1.26, 0.03, 0.52, STRING); m.box(-0.5, 0, -0.2, 1.0, 0.8, 0.02, hex('#2c2420')); parcel(m, 0.1, 1.1, -0.02, 0.44, 0.3, 0.4, tone()); parcel(m, -0.86, 0.8, 0, 0.34, 0.24, 0.34, tone()); parcel(m, 0.88, 0.8, 0.02, 0.3, 0.3, 0.32, tone())
      sign(m, 'NO GROWNUPS', 0, 0.84, 0.235, 0.023, WHITE, RED, INK); m.tube([-0.3, 1.1, 0], [-0.3, 1.86, 0], 0.018, 0.014, 5, WOOD); m.soft(-0.22, 0.16, 0.02, 0.2, 0.14, 0.16, of.cloth, mid); m.box(0.12, 0, 0.1, 0.2, 0.01, 0.26, YELLOW)
    },
    parts: () => [
      part([-0.3, 1.76, 0], m => { for (const f of [0, 1]) m.quad(...(f ? [[0.4, -0.13, 0], [0, -0.13, 0], [0, 0.13, 0], [0.4, 0.13, 0]] : [[0, -0.13, 0], [0.4, -0.13, 0], [0.4, 0.13, 0], [0, 0.13, 0]]) as [V3, V3, V3, V3], RED); disc(m, 0.2, 0, 0.008, 0.07, WHITE, undefined, 10) }, (o, t) => { o.rotation.y = Math.sin(t * 1.6) * 0.45 }),
      // Somebody keeps watch.
      part([0.42, 1.1, -0.05], m => { m.tube([0, -0.3, 0], [0, 0.42, 0], 0.045, 0.045, 8, STEEL); m.tube([0, 0.4, -0.06], [0, 0.4, 0.14], 0.07, 0.08, 9, STEEL); disc(m, 0, 0.4, 0.144, 0.06, hex('#8ad8e8'), 'glow', 10) }, (o, t) => { o.rotation.y = Math.sin(t * 0.7) * 1.1; o.position.y += -0.36 * (1 - ease((t % 11) / 11, 0.05, 0.12)) + (t % 11 > 9.6 ? -0.36 * ease(t % 11, 9.6, 10.4) : 0) }),
      ...[-0.12, 0.1].map((x, i) => part([x + 0.02, 0.44, -0.17], m => m.box(-0.025, -0.03, 0, 0.05, 0.06, 0.01, WHITE, 'glow'), (o, t) => { o.scale.y = (t + 1) % 4.3 < 0.16 ? 0.1 : 1; o.position.x += (Math.floor(t / 3) % 2 ? 0.05 : -0.05) * (i ? 1 : 1) })),
    ],
  },
  // A brass gentleman who plays cards, for as long as he is wound. Three tiles by two.
  'works automaton': {
    still(m, of) {
      m.box(-1.36, 0, -0.62, 2.72, 0.07, 1.36, OIL); m.box(-0.95, 0.07, -0.2, 1.9, 0.62, 0.62, WOOD); m.box(-1.0, 0.69, -0.26, 2.0, 0.07, 0.76, lit(WOOD, 1.3)); m.box(-1.01, 0.685, 0.5, 2.02, 0.08, 0.02, BRASS); m.box(-0.94, 0.76, -0.12, 1.88, 0.012, 0.58, lit(of.cloth, 1.1)); m.box(-0.5, 0.16, 0.4, 1.0, 0.44, 0.03, INK); for (const s of [-1, 1]) { m.box(s * 0.75 - 0.17, 0.14, 0.42, 0.34, 0.46, 0.015, lit(WOOD, 0.75)); m.box(s * 0.75 - 0.03, 0.34, 0.435, 0.06, 0.06, 0.03, BRASS) }
      // Coat, collar, tie, and a chain with a watch.
      m.tube([0, 0.5, -0.38], [0, 1.24, -0.38], 0.32, 0.26, 12, of.cloth); m.soft(0, 1.22, -0.38, 0.36, 0.14, 0.2, of.cloth, mid); m.quad([-0.11, 0.8, -0.075], [0.11, 0.8, -0.075], [0.09, 1.24, -0.14], [-0.09, 1.24, -0.14], WHITE); m.tri([-0.04, 0.96, -0.08], [0.04, 0.96, -0.08], [0, 1.2, -0.13], RED); for (const y of [0.86, 0.98]) m.soft(0.14, y, -0.1, 0.02, 0.02, 0.02, BRASS, mid); m.tube([0, 1.28, -0.38], [0, 1.36, -0.38], 0.09, 0.09, 9, BRASS); m.tube([-0.32, 1.2, -0.34], [-0.5, 0.92, -0.16], 0.09, 0.07, 8, of.cloth); m.tube([-0.5, 0.92, -0.16], [-0.34, 0.84, 0.1], 0.07, 0.055, 8, of.cloth); m.soft(-0.32, 0.84, 0.14, 0.07, 0.06, 0.07, BRASS, mid)
      for (let i = 0; i < 5; i++) { const a = (i - 2) * 0.2; m.quad([-0.36 + Math.sin(a) * 0.05 - 0.05, 0.84, 0.18 + i * 0.004], [-0.36 + Math.sin(a) * 0.05 + 0.05, 0.84, 0.18 + i * 0.004], [-0.36 + Math.sin(a) * 0.26 + 0.05, 1.08, 0.14 + i * 0.004], [-0.36 + Math.sin(a) * 0.26 - 0.05, 1.08, 0.14 + i * 0.004], lit(hex('#8a4a34'), 1 + (i % 2) * 0.25)) }
      for (let i = 0; i < 4; i++) card(m, -0.08 + i * 0.2, 0.775, 0.1, FRAMES[(i + 1) % 5], i === 2, 1.1); for (let i = 0; i < 5; i++) card(m, -0.6 + i * 0.24, 0.775, 0.34, FRAMES[5], i % 2 > 0, 1.1); sign(m, 'BEAT ME', 0.98, 1.2, -0.4, 0.034, OIL, BRASS, AMBER, 'glow'); m.tube([0.98, 0.07, -0.42], [0.98, 1.2, -0.42], 0.03, 0.03, 6, BRASS); stool(m, 0.62, 0.62, of.cloth); m.box(-1.24, 0.07, 0.2, 0.2, 0.3, 0.2, BRASS); m.box(-1.2, 0.37, 0.28, 0.12, 0.01, 0.03, INK)
    },
    parts: () => [
      part([0, 1.55, -0.38], m => {
        m.soft(0, 0, 0, 0.19, 0.22, 0.19, BRASS, mid); m.tube([0, 0.13, 0], [0, 0.17, 0], 0.27, 0.27, 14, OIL); m.tube([0, 0.17, 0], [0, 0.34, 0], 0.18, 0.15, 12, OIL); m.tube([0, 0.18, 0], [0, 0.23, 0], 0.184, 0.18, 12, RED); for (const s of [-1, 1]) { disc(m, s * 0.075, 0.04, 0.186, 0.04, hex('#fff0a0'), 'glow', 10); m.tube([0, -0.06, 0.2], [s * 0.13, -0.04, 0.17], 0.03, 0.012, 6, OIL); m.tube([s * 0.13, -0.04, 0.17], [s * 0.17, 0.02, 0.16], 0.012, 0.005, 5, OIL) } hoop(m, 0.075, 0.04, 0.192, 0.055, 0.01, COPPER, false, 12); m.box(-0.06, -0.14, 0.165, 0.12, 0.025, 0.012, INK); m.tube([0.19, 0, 0], [0.24, 0, 0], 0.05, 0.05, 8, COPPER)
      }, (o, t) => { const u = t % 8; o.rotation.y = u < 3 ? Math.sin(u * 1.05) * 0.5 : 0; o.rotation.x = u > 4 && u < 6 ? 0.16 : 0; o.rotation.z = u > 6.6 && u < 7 ? Math.sin((u - 6.6) * 7.8) * 0.2 : 0 }),
      // He takes a card up, thinks better of it, and puts it back.
      part([0.34, 1.18, -0.34], m => { m.tube([0, 0, 0], [0.16, -0.24, 0.24], 0.09, 0.07, 8, hex('#4f7a6a')); m.tube([0.16, -0.24, 0.24], [0.06, -0.33, 0.44], 0.07, 0.055, 8, hex('#4f7a6a')); m.soft(0.05, -0.34, 0.48, 0.07, 0.055, 0.07, BRASS, mid); card(m, 0.02, -0.37, 0.56, RED, false, 1.2) }, (o, t) => { const u = t % 8; o.rotation.x = -(ease(u, 3.4, 4.2) - ease(u, 6.2, 7)) * 0.5; o.rotation.y = u > 4.4 && u < 6 ? Math.sin(u * 5) * 0.06 : 0 }),
      ...([[-0.2, 0.4, 0.17, 10, 1], [0.13, 0.36, 0.13, 8, -1.3], [0.34, 0.46, 0.09, 6, 1.9]] as const).map(([x, y, k, n, pace], i) => ({ model: cogModel(k, n, i % 2 ? COPPER : BRASS), at: [x, y, 0.47] as V3, move: (o: { rotation: { z: number } }, t: number) => { o.rotation.z = t * pace } })),
      part([0.42, 0.98, -0.72], m => { m.tube([0, 0, 0], [0, 0, -0.14], 0.03, 0.03, 6, STEEL); for (const s of [-1, 1]) hoop(m, s * 0.09, 0, -0.14, 0.07, 0.022, STEEL, false, 10) }, (o, t) => { o.rotation.z = -t * 0.8 }),
    ],
  },
  // Two seats and a table at a window of the dining car, three tiles by two; and the middle one of three has the country with it that goes by.
  'works booth': { still(m, of, r) { booth(m, of.cloth, r) } },
  'works view': {
    still(m, of, r) { booth(m, of.cloth, r) },
    parts: () => {
      const HILL = hex('#6c9450'), FAR = hex('#7c9c90')
      return [
        ...passing(4, 0.16, -1.58, (m, i) => { const k = 0.62 + (i % 2) * 0.12; for (let j = 0; j < 12; j++) { const a = (j / 12) * Math.PI, b = ((j + 1) / 12) * Math.PI; m.tri([0, 0, 0], [Math.cos(a) * k, Math.sin(a) * (0.4 + (i % 3) * 0.12), 0], [Math.cos(b) * k, Math.sin(b) * (0.4 + (i % 3) * 0.12), 0], FAR, 'glow') } }, 1.16),
        ...passing(3, 0.09, -1.6, (m, i) => { for (const [x, y, k] of [[-0.2, 0, 0.12], [0, 0.06, 0.17], [0.22, 0, 0.11]]) disc(m, x, y + (i % 2) * 0.07, 0, k, hex('#d8dcd4'), 'glow', 12) }, 1.78),
        ...passing(6, 0.42, -1.5, (m, i) => { if (i % 3 === 1) { m.box(-0.26, 0, 0, 0.52, 0.26, 0.01, hex('#d8a878'), 'glow'); m.tri([-0.32, 0.26, 0.01], [0.32, 0.26, 0.01], [0, 0.48, 0.01], hex('#a8503a'), 'glow'); m.box(-0.05, 0, 0.012, 0.1, 0.16, 0.004, hex('#5a4030'), 'glow') } else { m.box(-0.025, 0, 0, 0.05, 0.2, 0.01, hex('#6a4a30'), 'glow'); disc(m, 0, 0.34, 0.01, 0.2, lit(HILL, i % 2 ? 0.72 : 0.85), 'glow', 12); disc(m, -0.07, 0.4, 0.014, 0.1, lit(HILL, 1), 'glow', 10) } }, 1.08),
        // The sheep, which is always the same one.
        ...passing(1, 0.8, -1.42, m => { for (const [x, y, k] of [[-0.1, 0.16, 0.1], [0.03, 0.18, 0.12], [0.13, 0.15, 0.09]]) disc(m, x, y, 0, k, hex('#e4e0d4'), 'glow', 10); disc(m, 0.25, 0.22, 0.004, 0.06, hex('#4a4048'), 'glow', 9); for (const x of [-0.1, 0.0, 0.1]) m.box(x, -0.02, 0.002, 0.025, 0.1, 0.004, hex('#4a4048'), 'glow') }, 1.03),
        ...passing(4, 1.5, -1.36, m => { m.box(-0.03, -0.2, 0, 0.06, 1.2, 0.01, hex('#5a4434'), 'glow'); m.box(-0.2, 0.78, 0.002, 0.4, 0.05, 0.01, hex('#5a4434'), 'glow') }, 1.0),
      ]
    },
  },
  // The whole land on a table, with trains that are on time because there is nobody on them. Five tiles by three.
  'works layout': {
    still(m, _, r) {
      const G = hex('#7a9a4e'), y = 0.6; for (const x of [-2.2, 0, 2.2]) for (const z of [-1.1, 1.1]) m.box(x - 0.06, 0, z - 0.06, 0.12, 0.5, 0.12, OIL); m.box(-2.46, 0.46, -1.36, 4.92, 0.12, 2.72, WOOD); m.box(-2.48, 0.5, 1.35, 4.96, 0.1, 0.03, BRASS); m.box(-2.4, 0.57, -1.3, 4.8, 0.03, 2.6, G); for (let i = 0; i < 22; i++) disc(m, -2.1 + r() * 4.2, y + 0.001 + i * 0.0002, -1.1 + r() * 2.2, 0.1 + r() * 0.2, lit(G, 0.9 + r() * 0.25), undefined, 9, 0.08 + r() * 0.14)
      const line = (rx: number, rz: number, cx: number, cz: number, n: number) => { for (let i = 0; i < n; i++) { const p = (j: number, k: number): V3 => { const a = (j / n) * TAU; return [cx + Math.cos(a) * (rx + k), y + 0.03, cz + Math.sin(a) * (rz + k)] }; for (const k of [-0.055, 0.055]) m.tube(p(i, k), p(i + 1, k), 0.009, 0.009, 3, STEEL); const a = p(i, -0.09), b = p(i, 0.09); m.tube([a[0], y + 0.012, a[2]], [b[0], y + 0.012, b[2]], 0.018, 0.018, 4, OIL) } }
      line(2.05, 1.02, 0, 0, 56); line(0.95, 0.5, 0.75, 0.12, 34)
      // A mountain with snow and two holes in it, a pond, and trees.
      m.tube([-1.5, y, -0.72], [-1.45, y + 0.62, -0.74], 0.66, 0.34, 9, hex('#8a8478')); m.tube([-1.45, y + 0.62, -0.74], [-1.42, y + 1.0, -0.76], 0.34, 0.04, 9, WHITE); m.tube([-0.98, y, -0.95], [-0.96, y + 0.5, -0.95], 0.42, 0.04, 8, hex('#7a7468')); for (const [x, z] of [[-0.62, -0.92], [-1.92, -0.32]]) { m.tube([x, y, z], [x, y + 0.3, z], 0.17, 0.14, 8, PEWTER) }
      disc(m, -0.95, y + 0.008, 0.36, 0.42, hex('#5aa8c8'), undefined, 16, 0.26); for (let i = 0; i < 24; i++) { const a = r() * TAU, k = 0.3 + r() * 0.8, x = 0.75 + Math.cos(a) * (i < 12 ? 0.6 : 1.12) * (0.9 + k * 0.1), z = 0.12 + Math.sin(a) * (i < 12 ? 0.26 : 0.74), t = 0.09 + r() * 0.08; if (Math.abs(Math.hypot((x - 0.75) / 0.95, (z - 0.12) / 0.5) - 1) < 0.2 || Math.hypot(x / 2.05, z / 1.02) > 0.9) continue; m.tube([x, y, z], [x, y + 0.05, z], 0.012, 0.012, 4, WOOD); m.tube([x, y + 0.04, z], [x, y + 0.04 + t * 1.7, z], t * 0.55, 0.004, 7, lit(hex('#4a7a3e'), 0.85 + r() * 0.4)) }
      // The town: a street of houses, a tower, and a card shop with a very small sign.
      for (const [x, z, w, h, c] of [[0.4, 0.05, 0.2, 0.16, '#e0c8a0'], [0.68, 0.0, 0.22, 0.2, '#c8a0a0'], [0.98, 0.04, 0.2, 0.15, '#a8c0c8'], [0.55, 0.3, 0.24, 0.18, '#e8d8b0'], [0.92, 0.3, 0.2, 0.16, '#c8b8d8'], [-0.35, 0.92 - 0.3, 0.22, 0.16, '#e0c8a0'], [-0.05, 0.62, 0.2, 0.2, '#c8a0a0']] as [number, number, number, number, string][]) { m.box(x - w / 2, y, z - 0.08, w, h, 0.17, hex(c)); m.spire(x - w / 2 - 0.02, y + h, z - 0.1, w + 0.04, 0.21, 0.12, [hex('#a8503a'), hex('#5a7a8a'), hex('#8a6a3a'), hex('#6a4a6a')][Math.round(x * 31 + 60) % 4]); m.box(x - 0.02, y + 0.03, z + 0.092, 0.05, 0.07, 0.004, AMBER, 'glow') } m.box(1.24, y, 0.02, 0.12, 0.44, 0.12, hex('#c89a6a')); m.spire(1.22, y + 0.44, 0.0, 0.16, 0.16, 0.16, hex('#4f7a6a')); disc(m, 1.3, y + 0.36, 0.146, 0.045, WHITE, undefined, 10)
      m.box(-2.3, 0.6, 1.06, 0.5, 0.08, 0.22, OIL); for (let i = 0; i < 3; i++) m.tube([-2.2 + i * 0.15, 0.68, 1.17], [-2.22 + i * 0.15, 0.82, 1.2], 0.015, 0.015, 5, [RED, BRASS, STEEL][i]); m.tube([2.1, 0.6, 1.16], [2.1, 0.7, 1.16], 0.06, 0.07, 9, WHITE); m.box(1.4, 0.6, 0.98, 0.3, 0.09, 0.14, lit(WOOD, 1.3)); m.box(1.36, 0.69, 0.94, 0.38, 0.03, 0.2, RED)
    },
    parts: (_, r) => {
      const seed = Math.floor(r() * 4), run = (rx: number, rz: number, cx: number, cz: number, pace: number, n: number, k: number, gap: number) => Array.from({ length: n }, (_, i) => ({ model: carModel(i, seed + (rx > 1.5 ? 0 : 2)), at: [0, 0.635, 0] as V3, move: (o: Parameters<ReturnType<typeof part>['move']>[0], t: number) => { const a = -(t * pace - i * gap), dx = Math.sin(a) * rx, dz = -Math.cos(a) * rz; o.position.x = cx + Math.cos(a) * rx; o.position.z = cz + Math.sin(a) * rz; o.rotation.y = Math.atan2(-dz, dx); o.scale.setScalar(k) } }))
      return [
        ...run(2.05, 1.02, 0, 0, 0.36, 5, 0.52, 0.2), ...run(0.95, 0.5, 0.75, 0.12, -0.5, 3, 0.36, -0.3),
        part([-0.95, 0.63, 0.36], m => { m.box(-0.07, 0, -0.03, 0.14, 0.03, 0.06, RED); m.tube([0, 0.03, 0], [0, 0.16, 0], 0.005, 0.005, 3, WOOD); m.tri([0.005, 0.05, 0], [0.09, 0.05, 0], [0.005, 0.16, 0], WHITE); m.tri([0.09, 0.05, 0], [0.005, 0.05, 0], [0.005, 0.16, 0], WHITE) }, (o, t) => { o.position.x += Math.sin(t * 0.3) * 0.22; o.position.z += Math.cos(t * 0.4) * 0.08; o.rotation.y = Math.sin(t * 0.5) }),
      ]
    },
  },
  // Engines that have earned their rest. Three tiles along the wall.
  'works engines': { still(m, of) { shelves(m, 3, of, [0.36, 1.02, 1.66], 2.28, 0.42); for (let j = 0; j < 3; j++) for (let i = 0; i < 4; i++) { const x = -0.98 + i * 0.66, y = [0.36, 1.02, 1.66][j]; m.box(x - 0.3, y, 0.0, 0.62, 0.012, 0.02, STEEL); if ((i + j * 3) % 7 === 5) { m.box(x - 0.24, y, -0.22, 0.46, 0.02, 0.24, OIL); for (let q = 0; q < 6; q++) m.box(x - 0.2 + q * 0.07, y + 0.02, -0.18 + (q % 2) * 0.09, 0.05, 0.04, 0.05, [BRASS, STEEL, COPPER][q % 3]) } else join(m, carModel(j === 2 && i === 0 ? 3 : 0, i + j * 2), x, y, -0.12); m.box(x - 0.1, y - 0.05, 0.075, 0.2, 0.05, 0.006, CREAM) } sign(m, 'RETIRED', 0, 2.34, -0.24, 0.026, of.cloth, BRASS, CREAM) } },
  // The levers, one of which is always being thought about; and a signal that agrees with it. Three tiles along the wall.
  'works levers': {
    still(m, of) {
      m.box(-1.38, 0, -0.38, 2.76, 0.26, 0.72, OIL); m.box(-1.34, 0.26, -0.34, 2.68, 0.03, 0.64, STEEL); for (let i = 0; i < 9; i++) m.box(-1.13 + i * 0.28, 0.29, -0.22, 0.06, 0.012, 0.42, INK); m.box(-1.38, 1.5, -0.4, 2.76, 0.06, 0.34, WOOD); m.box(-1.3, 1.1, -0.4, 2.6, 0.3, 0.05, of.cloth); for (let i = 0; i < 9; i++) m.box(-1.2 + i * 0.28, 1.16, -0.35, 0.2, 0.16, 0.01, i === 4 ? RED : CREAM)
      for (let i = 0; i < 4; i++) { const x = -1.12 + i * 0.44; m.box(x - 0.14, 1.56, -0.36, 0.28, 0.24, 0.22, lit(WOOD, 1.2)); m.soft(x, 1.84, -0.25, 0.09, 0.07, 0.09, BRASS, mid); m.box(x - 0.05, 1.62, -0.136, 0.1, 0.1, 0.005, CREAM) } m.tube([0.96, 1.56, -0.2], [0.96, 2.72, -0.2], 0.03, 0.025, 6, OIL); m.soft(0.96, 2.75, -0.2, 0.05, 0.06, 0.05, BRASS, mid); disc(m, 0.86, 2.36, -0.17, 0.045, hex('#8af0a0'), 'glow', 9); boardOf(m, 'ASK FIRST', 0, 0.06, 0.345, 0.028, AMBER, INK)
    },
    parts: () => {
      const pulled = (t: number, i: number) => { const u = (t * 0.16 + i * 0.37) % 1; return i === 4 ? (t % 7 > 6 ? Math.sin((t % 1) * 38) * 0.05 : 0) : u < 0.1 ? ease(u, 0, 0.1) : u < 0.55 ? 1 : 1 - ease(u, 0.55, 0.65) }
      return [...Array.from({ length: 9 }, (_, i) => part([-1.1 + i * 0.28, 0.28, -0.08], m => { m.box(-0.025, 0, -0.025, 0.05, 0.72, 0.05, STEEL); m.box(-0.03, 0.42, -0.03, 0.06, 0.24, 0.06, [BLUE, YELLOW, INK, hex('#4a9a52'), RED][i % 5]); m.tube([0, 0.7, 0], [0, 0.86, 0], 0.035, 0.03, 7, BRASS) }, (o, t) => { o.rotation.x = -0.28 + pulled(t, i % 3 === 0 ? i : i === 4 ? 4 : 2) * 0.62 })), part([0.96, 2.5, -0.16], m => { m.box(0, -0.06, 0, 0.46, 0.12, 0.02, RED); m.box(0.34, -0.06, 0.003, 0.05, 0.12, 0.02, WHITE) }, (o, t) => { o.rotation.z = pulled(t, 0) * -0.7 })]
    },
  },
  // The works of the clock in the tower, before its face (cog.ts): the hands from behind, the wheels, and a pendulum. Three tiles along the wall.
  'works clock': {
    still(m, of) {
      m.box(-1.4, 0, -0.38, 2.8, 0.3, 0.7, OIL); m.box(-1.34, 0.3, -0.34, 2.68, 0.05, 0.6, WOOD); for (const s of [-1, 1]) { m.box(s * 1.28 - 0.06, 0.3, -0.2, 0.12, 1.2, 0.12, of.cloth); m.box(s * 1.28 - 0.09, 1.5, -0.23, 0.18, 0.08, 0.18, BRASS) } m.box(-1.28, 1.42, -0.17, 2.56, 0.08, 0.06, OIL); m.tube([0, 2.15, -0.3], [0, 2.15, 0.06], 0.07, 0.07, 10, BRASS); boardOf(m, 'MIND YOUR HEAD', 0, 0.08, 0.325, 0.026, AMBER, INK)
      for (const s of [-1, 1]) { m.tube([s * 1.05, 0.35, 0.0], [s * 1.05, 0.62, 0.0], 0.11, 0.11, 10, BRASS); m.tube([s * 1.05, 0.62, 0.0], [s * 1.05, 1.42, -0.1], 0.012, 0.012, 4, STRING) }
    },
    parts: () => [
      part([0, 2.15, -0.33], m => hand(m, 1.25, 0.1), (o, t) => { const s = t * 0.5; o.rotation.z = (Math.floor(s) + ease(s % 1, 0.8, 1)) * (TAU / 60) }), part([0, 2.15, -0.31], m => hand(m, 0.85, 0.15), (o, t) => { o.rotation.z = 2.1 + t * 0.5 * (TAU / 720) }),
      ...([[-0.72, 1.32, 0.4, 14, 0.5, BRASS], [-0.12, 1.12, 0.22, 8, -0.9, COPPER], [0.42, 1.38, 0.32, 12, 0.62, BRASS], [0.92, 1.02, 0.2, 8, -1.0, STEEL]] as [number, number, number, number, number, RGB][]).map(([x, y, k, n, pace, c]) => ({ model: cogModel(k, n, c), at: [x, y, -0.12] as V3, move: (o: { rotation: { z: number } }, t: number) => { const s = t * 2; o.rotation.z = (Math.floor(s) + ease(s % 1, 0.6, 1)) * 0.5 * pace } })),
      part([0, 2.15, 0.08], m => { m.box(-0.022, -1.42, -0.01, 0.044, 1.42, 0.02, WOOD); m.tube([0, -1.5, -0.03], [0, -1.5, 0.05], 0.2, 0.2, 18, BRASS); disc(m, 0, -1.5, 0.056, 0.13, lit(BRASS, 1.25), undefined, 16) }, (o, t) => { o.rotation.z = Math.sin(t * Math.PI) * 0.3 }),
    ],
  },
  // Clocks for birds. Three tiles along the wall.
  'works cuckoos': {
    still(m, of, r) {
      m.box(-1.36, 0, -0.36, 2.72, 0.6, 0.5, of.wood); for (let i = 0; i < 4; i++) { m.box(-1.28 + i * 0.66, 0.08, 0.14, 0.58, 0.42, 0.012, lit(of.wood, 1.2)); m.soft(-0.99 + i * 0.66, 0.3, 0.17, 0.03, 0.03, 0.03, BRASS, mid) } m.box(-1.4, 0.6, -0.39, 2.8, 0.05, 0.58, of.dark); for (let i = 0; i < 9; i++) m.tube([-1.1 + r() * 1.2, 0.66, -0.2 + r() * 0.3], [-1.05 + r() * 1.2, 0.665, -0.2 + r() * 0.3], 0.02, 0.012, 5, [BRASS, STEEL, COPPER][i % 3]); m.box(0.7, 0.65, -0.16, 0.34, 0.16, 0.22, of.cloth); m.tube([0.4, 0.65, 0], [0.4, 0.77, 0], 0.05, 0.06, 8, WHITE); m.box(1.08, 0.65, -0.1, 0.2, 0.03, 0.16, hex('#e8c88a'))
      for (const [x, y, k, c] of CUCKOOS) { m.box(x - 0.2 * k, y - 0.2 * k, -0.39, 0.4 * k, 0.42 * k, 0.16, lit(WOOD, c)); m.quad([x - 0.3 * k, y + 0.16 * k, -0.2], [x - 0.27 * k, y + 0.12 * k, -0.2], [x, y + 0.42 * k, -0.2], [x, y + 0.48 * k, -0.2], hex('#a8503a')); m.quad([x + 0.27 * k, y + 0.12 * k, -0.2], [x + 0.3 * k, y + 0.16 * k, -0.2], [x, y + 0.48 * k, -0.2], [x, y + 0.42 * k, -0.2], hex('#a8503a')); m.tri([x - 0.2 * k, y + 0.21 * k, -0.225], [x + 0.2 * k, y + 0.21 * k, -0.225], [x, y + 0.43 * k, -0.225], lit(WOOD, c * 1.1)); disc(m, x, y - 0.02 * k, -0.222, 0.14 * k, CREAM, undefined, 12); m.box(x - 0.01, y - 0.02 * k, -0.216, 0.02, 0.1 * k, 0.004, INK); m.box(x - 0.01, y - 0.03 * k, -0.216, 0.07 * k, 0.02, 0.004, INK); m.box(x - 0.06 * k, y + 0.2 * k, -0.218, 0.12 * k, 0.12 * k, 0.004, INK); m.tube([x + 0.1 * k, y - 0.2 * k, -0.3], [x + 0.1 * k, y - 0.36 * k, -0.3], 0.008, 0.008, 3, STRING); m.soft(x + 0.1 * k, y - 0.4 * k, -0.3, 0.025, 0.05, 0.025, BRASS, mid) }
    },
    parts: () => [
      ...CUCKOOS.map(([x, y, k], i) => part([x - 0.04 * k, y - 0.19 * k, -0.28], m => { m.box(-0.008, -0.22 * k, 0, 0.016, 0.22 * k, 0.01, BRASS); disc(m, 0, -0.23 * k, 0.012, 0.045 * k, BRASS, undefined, 9) }, (o, t) => { o.rotation.z = Math.sin(t * (3 + i * 0.37) + i) * 0.4 })),
      // They come out one after another, as none agrees with the next. The fourth isn't a cuckoo.
      ...CUCKOOS.map(([x, y, k], i) => part([x, y + 0.25 * k, -0.28], m => { if (i === 3) dragon(m, 0, -0.07, 0.03, 0.26, GREEN, 1); else { const c = [YELLOW, BLUE, WHITE, RED, PINK][i]; m.soft(0, 0, 0.02, 0.05, 0.045, 0.07, c, mid); m.soft(0, 0.05, 0.07, 0.036, 0.036, 0.036, c, mid); m.tube([0, 0.05, 0.1], [0, 0.045, 0.15], 0.016, 0.003, 5, hex('#f08a30')); for (const s of [-1, 1]) m.box(s * 0.025 - 0.005, 0.06, 0.095, 0.01, 0.012, 0.01, INK) } m.box(-0.01, -0.03, -0.08, 0.02, 0.02, 0.1, STEEL) }, (o, t) => { const u = (t + i * 1.7) % 8.5, out = u < 1.5 ? Math.min(1, Math.abs(Math.sin(u * TAU)) * 1.6) : 0; o.position.z += out * 0.24; o.visible = out > 0.05 })),
    ],
  },
  // Whatever couldn't be delivered, and whoever was going to see to it. Three tiles by two.
  'works letters': {
    still(m, _, r) {
      m.soft(-0.05, 0, 0, 1.34, 0.72, 0.84, hex('#cbb98e'), r, 0.05); m.soft(0.72, 0, 0.18, 0.66, 0.46, 0.6, hex('#d8c8a0'), r, 0.05)
      for (let i = 0; i < 190; i++) { const a = r() * TAU, q = Math.sqrt(r()) * 0.97, x = Math.cos(a) * q, z = Math.sin(a) * q, h = Math.sqrt(Math.max(0, 1 - q * q)); letter(m, -0.05 + x * 1.36, 0.02 + h * 0.735, z * 0.86, r() * TAU, r, (r() - 0.5) * 0.7, 1.05) } for (let i = 0; i < 22; i++) letter(m, (r() - 0.5) * 2.7, 0.012 + i * 0.001, 0.62 + r() * 0.3, r() * TAU, r)
      // A boot at one end; and a sack that has given up.
      m.tube([1.02, 0.3, 0.42], [1.24, 0.42, 0.62], 0.09, 0.085, 8, hex('#3a4a6a')); m.soft(1.3, 0.5, 0.7, 0.085, 0.16, 0.08, OIL, mid); m.soft(-1.12, 0.26, 0.42, 0.28, 0.3, 0.25, hex('#b89a68'), r, 0.05); m.tube([-1.12, 0.5, 0.42], [-1.06, 0.66, 0.46], 0.12, 0.2, 9, hex('#c8aa78')); boardOf(m, 'POST', -1.12, 0.18, 0.67, 0.03, hex('#b89a68'), INK)
    },
    parts: () => [
      part([-0.35, 0.68, 0.28], m => { m.soft(0, 0, 0, 0.19, 0.2, 0.19, hex('#f0c8a0'), mid); m.soft(0, -0.02, 0.19, 0.035, 0.04, 0.04, hex('#e8b088'), mid); for (const s of [-1, 1]) m.box(s * 0.08 - 0.035, 0.03, 0.17, 0.07, 0.016, 0.02, INK); m.tube([-0.1, -0.08, 0.17], [0.1, -0.08, 0.17], 0.04, 0.04, 7, hex('#a8a098')); m.tube([0, 0.1, 0], [0, 0.24, 0], 0.2, 0.22, 12, hex('#3a4a6a')); m.box(-0.14, 0.09, 0.12, 0.28, 0.03, 0.16, INK); disc(m, 0, 0.18, 0.216, 0.035, BRASS, undefined, 8) }, (o, t) => { o.position.y += Math.sin(t * 1.5) * 0.03; o.rotation.z = 0.16; o.rotation.x = -0.2 + Math.sin(t * 1.5) * 0.04 }),
      // One of them goes up with every breath.
      part([-0.32, 1.02, 0.5], m => letter(m, 0, 0, 0, 0, () => 0.3), (o, t) => { const u = Math.sin(t * 1.5) * 0.5 + 0.5; o.position.y += u * 0.32; o.rotation.x = 0.5 + Math.sin(t * 3) * 0.3; o.rotation.z = Math.sin(t * 2.2) * 0.3 }),
    ],
  },
  // The driver, who is off duty. One tile.
  'works driver': {
    still(m) { suitcase(m, 0, 0, 0, 0.78, 0.3, 0.56, hex('#8a4a34')); suitcase(m, 0.02, 0.3, 0, 0.62, 0.18, 0.46, hex('#4a6a7a')); m.box(-0.34, 0.3, 0.14, 0.1, 0.02, 0.14, WHITE) },
    parts: () => [part([0.02, 0.5, 0], m => { cat(m, 0, 0, 0, 0.72, 3, 'lies', true, true); m.box(-0.2, 0.1, 0.13, 0.06, 0.06, 0.03, RED) }, (o, t) => { o.scale.set(1, 1 + (Math.sin(t * 1.6) * 0.5 + 0.5) * 0.09, 1) }), part([-0.17, 0.76, 0.07], m => { catHead(m, 0, 0, 0, 0.78, 3, true); m.tube([0, 0.13, 0], [0, 0.24, -0.01], 0.15, 0.17, 12, hex('#2f3f5a')); m.box(-0.12, 0.12, 0.09, 0.24, 0.025, 0.12, INK); disc(m, 0, 0.19, 0.165, 0.03, BRASS, undefined, 8) }, (o, t) => { o.position.y += Math.sin(t * 1.6 - 0.6) * 0.008; o.rotation.z = Math.sin(t * 0.23) > 0.95 ? Math.sin(t * 13) * 0.08 : 0.06 })],
  },
  // Trunks and cases, in one of which somebody has moved in. Three tiles along the wall, and low.
  'works trunks': {
    still(m) {
      m.box(-1.36, 0, -0.38, 2.72, 0.08, 0.72, OIL); suitcase(m, -0.95, 0.08, 0, 0.72, 0.42, 0.52, hex('#8a4a34')); suitcase(m, -0.98, 0.5, -0.02, 0.58, 0.26, 0.42, hex('#4a6a7a')); suitcase(m, -0.9, 0.76, 0, 0.36, 0.2, 0.32, hex('#a8803a')); suitcase(m, 1.02, 0.08, 0, 0.62, 0.34, 0.5, hex('#5a6a4a')); parcel(m, 1.0, 0.42, 0, 0.42, 0.3, 0.38); m.tube([0.62, 0.08, 0.26], [0.7, 0.9, -0.28], 0.05, 0.014, 7, hex('#3a4a6a'))
      m.box(-0.46, 0.08, -0.28, 0.98, 0.42, 0.56, WOOD); for (const x of [-0.36, 0.34]) m.box(x, 0.078, -0.29, 0.08, 0.43, 0.58, BRASS); m.box(-0.42, 0.46, -0.24, 0.9, 0.045, 0.48, INK); m.box(-0.04, 0.32, 0.28, 0.13, 0.13, 0.02, BRASS)
      for (const [x, y, c] of [[-1.16, 0.2, YELLOW], [-0.84, 0.3, BLUE], [-1.1, 0.58, RED], [0.86, 0.18, WHITE], [-0.2, 0.16, GREEN]] as [number, number, RGB][]) m.box(x, y, y > 0.5 ? 0.194 : x > -0.5 && x < 0.5 ? 0.282 : 0.264, 0.13, 0.09, 0.004, c)
    },
    // The lid goes up a little, and somebody looks to see whether it is their stop.
    parts: () => { const up = (t: number) => { const u = t % 8; return ease(u, 1, 1.6) - ease(u, 4, 4.3) }; return [
      part([0.03, 0.5, -0.28], m => { m.box(-0.49, 0, 0, 0.98, 0.1, 0.56, lit(WOOD, 1.12)); m.box(-0.45, 0.1, 0.04, 0.9, 0.05, 0.48, lit(WOOD, 1.25)); for (const x of [-0.39, 0.31]) m.box(x, -0.002, -0.004, 0.08, 0.155, 0.57, BRASS) }, (o, t) => { o.rotation.x = -up(t) * 0.5 }),
      ...[-0.09, 0.13].map(x => part([x, 0.52, 0.2], m => { disc(m, 0, 0, 0, 0.055, WHITE, 'glow', 10); disc(m, 0, 0, 0.004, 0.025, INK, undefined, 8) }, (o, t) => { o.visible = up(t) > 0.4; o.position.y += up(t) * 0.06; o.position.x += Math.sin(t * 1.9) * 0.015; o.scale.y = t % 8 > 2.6 && t % 8 < 2.75 ? 0.1 : 1 })),
    ] },
  },
  // Where things are mended, and a mouse that has been. Two tiles along the wall, under the line.
  'works bench': {
    still(m, of) {
      table(m, 1.84, 0.62, 0.72, lit(WOOD, 1.2), WOOD); m.box(-0.8, 0.24, -0.26, 1.6, 0.05, 0.48, WOOD); m.box(-0.9, 1.0, -0.4, 1.8, 0.88, 0.05, lit(of.cloth, 0.8)); m.box(-0.93, 1.86, -0.4, 1.86, 0.05, 0.08, BRASS)
      // Each tool in its outline, but for one.
      for (const [x, y] of [[-0.66, 1.4], [0.62, 1.42]]) { m.box(x - 0.02, y - 0.26, -0.345, 0.04, 0.42, 0.03, lit(WOOD, 1.5)); m.box(x - 0.1, y + 0.14, -0.345, 0.2, 0.1, 0.05, STEEL) } m.tube([-0.36, 1.16, -0.33], [-0.36, 1.56, -0.33], 0.025, 0.02, 5, STEEL); hoop(m, -0.36, 1.64, -0.33, 0.07, 0.022, STEEL, false, 10); hoop(m, 0.26, 1.5, -0.33, 0.13, 0.016, BRASS, false, 14); m.tube([0.26, 1.37, -0.33], [0.26, 1.16, -0.33], 0.014, 0.014, 4, BRASS); m.box(-0.12, 1.2, -0.348, 0.05, 0.36, 0.004, CREAM); m.box(-0.17, 1.52, -0.348, 0.15, 0.09, 0.004, CREAM)
      m.box(0.56, 0.72, -0.02, 0.2, 0.1, 0.2, OIL); for (const z of [-0.04, 0.14]) m.box(0.54, 0.82, z, 0.24, 0.12, 0.06, STEEL); m.tube([0.66, 0.78, 0.16], [0.66, 0.78, 0.34], 0.015, 0.015, 5, STEEL); m.box(-0.84, 0.72, -0.26, 0.34, 0.16, 0.2, RED); for (let i = 0; i < 4; i++) m.tube([-0.8 + i * 0.09, 0.88, -0.16], [-0.8 + i * 0.09, 0.96 + (i % 2) * 0.05, -0.16], 0.014, 0.014, 4, [BRASS, STEEL][i % 2]); parcel(m, -0.45, 0.29, 0, 0.5, 0.26, 0.36); m.tube([0.3, 0.29, 0], [0.3, 0.52, 0], 0.13, 0.13, 10, COPPER); m.tube([0.2, 0.72, -0.2], [0.2, 0.82, -0.2], 0.045, 0.06, 8, WHITE)
    },
    parts: () => [part([0, 0.72, 0.13], m => { m.soft(0, 0.055, 0, 0.09, 0.055, 0.05, PEWTER, mid); m.tube([0.06, 0.055, 0], [0.13, 0.045, 0], 0.04, 0.008, 7, PEWTER); for (const s of [-1, 1]) m.soft(0.045, 0.11, s * 0.035, 0.012, 0.028, 0.025, PINK, mid); m.tube([-0.08, 0.05, 0], [-0.2, 0.03, 0.02], 0.01, 0.004, 4, PINK); for (const s of [-1, 1]) hoop(m, -0.02 + s * 0.022, 0.15, 0, 0.02, 0.007, BRASS, false, 8); m.box(-0.026, 0.1, -0.006, 0.012, 0.045, 0.012, BRASS) }, (o, t) => { const u = t % 7, run = u < 2.4 ? ease(u, 0, 2.4) : u < 3.2 ? 1 : u < 5.6 ? 1 - ease(u, 3.2, 5.6) : 0; o.position.x += -0.36 + run * 0.72; o.rotation.y = u > 2.8 && u < 6.2 ? Math.PI : 0; o.position.y += (u < 2.4 || (u > 3.2 && u < 5.6)) ? Math.abs(Math.sin(t * 22)) * 0.012 : 0 })],
  },
  // A sack barrow with more on it than was meant. One tile.
  'works cart': {
    still(m, of) { for (const s of [-1, 1]) { m.tube([s * 0.2, 0.1, 0.3], [s * 0.2, 1.25, -0.3], 0.025, 0.025, 6, of.cloth); m.tube([s * 0.28, 0.13, 0.16], [s * 0.33, 0.13, 0.16], 0.13, 0.13, 12, OIL); m.tube([s * 0.33, 0.13, 0.16], [s * 0.34, 0.13, 0.16], 0.05, 0.05, 8, BRASS) } m.box(-0.24, 0.06, 0.1, 0.48, 0.03, 0.34, STEEL); parcel(m, 0, 0.09, 0.14, 0.56, 0.36, 0.44); parcel(m, -0.03, 0.45, 0.08, 0.46, 0.28, 0.4, hex('#c89a62')) },
    parts: () => [part([0.02, 0.73, 0.04], m => { parcel(m, 0, 0, 0, 0.38, 0.24, 0.34, hex('#d8c8a0')); parcel(m, 0.02, 0.24, 0, 0.26, 0.17, 0.24, hex('#b8885a')) }, (o, t) => { o.rotation.z = Math.sin(t * 1.4) * 0.05 + (t % 6 < 0.7 ? Math.sin(t * 18) * 0.05 : 0) })],
  },
  // A post with a clock to it and the number of the platform, for those who like to be sure. One tile.
  'works post': {
    still(m, of) { m.tube([0, 0, 0], [0, 0.12, 0], 0.26, 0.2, 10, OIL); m.tube([0, 0.12, 0], [0, 1.62, 0], 0.055, 0.045, 8, of.cloth); for (const y of [0.3, 0.92]) m.tube([0, y, 0], [0, y + 0.06, 0], 0.08, 0.08, 8, BRASS); dial(m, 0, 1.92, 0.09, 0.27); m.tube([0, 1.92, -0.09], [0, 1.92, 0.05], 0.31, 0.31, 18, OIL); m.soft(0, 2.28, 0, 0.05, 0.07, 0.05, BRASS, mid); sign(m, 'PLATFORM 2', 0, 1.16, 0.03, 0.022, of.cloth, BRASS, CREAM) },
    parts: () => [part([0, 1.92, 0.1], m => hand(m, 0.22, 0.02), (o, t) => { const s = t * 0.5; o.rotation.z = -(Math.floor(s) + ease(s % 1, 0.8, 1)) * (TAU / 60) }), part([0, 1.92, 0.106], m => hand(m, 0.14, 0.028), (o, t) => { o.rotation.z = -1.9 - t * 0.5 * (TAU / 720) })],
  },
  // It weighs a deck, for whoever has always wondered. One tile.
  'works scale': {
    still(m, of) { m.box(-0.34, 0, -0.28, 0.68, 0.14, 0.6, OIL); m.box(-0.26, 0.14, -0.02, 0.52, 0.03, 0.3, STEEL); m.box(-0.12, 0.14, -0.26, 0.24, 1.0, 0.18, of.cloth); m.box(-0.14, 0.7, -0.27, 0.28, 0.06, 0.2, BRASS); m.tube([0, 1.42, -0.26], [0, 1.42, -0.06], 0.36, 0.36, 20, BRASS); dial(m, 0, 1.42, -0.04, 0.31); m.box(-0.09, 0.17, 0.06, 0.18, 0.12, 0.13, PACKS[1]); boardOf(m, 'WEIGH', 0, 0.86, -0.075, 0.02, CREAM, INK); m.soft(0, 1.82, -0.16, 0.05, 0.05, 0.05, BRASS, mid) },
    parts: () => [part([0, 1.42, -0.028], m => { hand(m, 0.26, 0.02, RED); m.tube([0, 0, 0], [0, 0, 0.02], 0.03, 0.03, 8, OIL) }, (o, t) => { const u = t % 6; o.rotation.z = -1.4 + Math.exp(-u * 0.9) * Math.sin(u * 9) * 1.1 })],
  },
  // It stamps whatever is under it, and so far that has been a biscuit. Two tiles.
  'works stamper': {
    still(m, of, r) {
      table(m, 1.7, 0.72, 0.56, WOOD, OIL); for (const s of [-1, 1]) m.box(s * 0.3 - 0.05, 0.56, -0.2, 0.1, 0.94, 0.14, of.cloth); m.box(-0.36, 1.46, -0.24, 0.72, 0.16, 0.24, of.cloth); m.box(-0.36, 1.44, -0.0, 0.72, 0.03, 0.02, BRASS); m.box(-0.26, 0.56, -0.2, 0.52, 0.06, 0.42, STEEL); m.box(-0.1, 0.62, -0.06, 0.2, 0.012, 0.16, PAPER)
      for (let i = 0; i < 9; i++) letter(m, -0.6 + (r() - 0.5) * 0.12, 0.565 + i * 0.016, (r() - 0.5) * 0.2, r() * 0.8, r, 0, 1.1); for (let i = 0; i < 12; i++) letter(m, 0.62 + (r() - 0.5) * 0.12, 0.565 + i * 0.016, (r() - 0.5) * 0.2, r() * 0.8, r, 0, 1.1); m.box(0.4, 0.56, 0.22, 0.14, 0.03, 0.1, INK); m.tube([-0.38, 0.56, 0.26], [-0.38, 0.6, 0.26], 0.07, 0.07, 9, hex('#d89a4a')); m.box(-0.41, 0.6, 0.23, 0.06, 0.005, 0.06, RED); parcel(m, 0.4, 0, 0.05, 0.4, 0.3, 0.36); parcel(m, -0.36, 0, 0.05, 0.46, 0.22, 0.36)
      sign(m, 'BONK', 0, 1.68, -0.2, 0.032, OIL, BRASS, AMBER, 'glow')
    },
    parts: () => [part([0, 1.12, -0.02], m => { m.tube([0, 0, 0], [0, 0.42, 0], 0.045, 0.045, 8, STEEL); m.box(-0.13, -0.12, -0.1, 0.26, 0.12, 0.2, BRASS); m.box(-0.1, -0.15, -0.08, 0.2, 0.03, 0.16, RED) }, (o, t) => { const u = t % 2.1; o.position.y += u < 0.12 ? -0.33 * (u / 0.12) : u < 0.3 ? -0.33 : -0.33 * (1 - ease(u, 0.3, 1.3)) })],
  },
}
/** The clocks for birds: where they hang from the middle of their wall, how large, and how light their wood is. */
const CUCKOOS: [number, number, number, number][] = [[-1.08, 1.42, 0.85, 1.2], [-0.52, 1.86, 1.05, 0.95], [0.06, 1.38, 0.95, 1.35], [0.6, 1.9, 1.1, 1.1], [1.1, 1.4, 0.85, 0.85]]
