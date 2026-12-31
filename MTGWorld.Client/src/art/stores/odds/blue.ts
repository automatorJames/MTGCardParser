import { eye, hoop, type Part, part, plinth, puffs, turned } from '../../towns/kit.ts'
import { Model } from '../../models.ts'
import { hex, lit, mix, type RGB } from '../../pixels.ts'
import { candle, card, CREAM, disc, FRAMES, game, GOLD, INK, IRON, join, lantern, letters, long, PACKS, some, type V3 } from '../kit.ts'
import { fishModel, hull } from '../tide.ts'
import { BLUE, mid, type Odd, PINK, price, RED, shelves, TAU, WHITE, YELLOW } from './kit.ts'

// What only the shops of the blue lands have: tanks and those who live in them, a lighthouse's lamp, what was fished up again, and things to do while it rains.
// Those against the wall behind have it 0.4 behind their middle if they are one tile deep, and 1 if they are two.

const COPPER = hex('#5fb0a0'), BRASS = hex('#d8a94a'), PILE = hex('#4a5a5c'), ROPE = hex('#d8c08a'), DEEP = hex('#1b5f8c'), SHALLOW = hex('#2f8fb4'), SAND = hex('#e0cc94'), MAHOGANY = hex('#7a3f2a'), OAK = hex('#a9794a'), WEED = hex('#3fa868'), CORAL = hex('#e8705a')

/** Something bent, through all these points, ever thinner. */
const bent = (m: Model, pts: V3[], r0: number, r1: number, c: RGB, sides = 7) => { const n = pts.length - 1; for (let i = 0; i < n; i++) m.tube(pts[i], pts[i + 1], r0 + ((r1 - r0) * i) / n, r0 + ((r1 - r0) * (i + 1)) / n, sides, i % 2 ? c : lit(c, 1.05)) }
/** A hand of cards held up, facing south, about its foot. */
function fan(m: Model, x: number, y: number, z: number, k: number, colors: RGB[]) {
  colors.forEach((c, i) => {
    const a = (i - (colors.length - 1) / 2) * 0.3, o = z + i * 0.006, p = (u: number, v: number, d: number): V3 => [x + (Math.cos(a) * u + Math.sin(a) * v) * k, y + (Math.cos(a) * v - Math.sin(a) * u) * k, o + d]
    const face = (u: number, v0: number, v1: number, d: number, c: RGB) => m.quad(p(-u, v0, d), p(u, v0, d), p(u, v1, d), p(-u, v1, d), c)
    face(0.105, 0, 0.3, 0, INK); face(0.09, 0.015, 0.285, 0.002, c); face(0.07, 0.14, 0.255, 0.003, mix(c, WHITE, 0.55)); m.quad(p(0.105, 0, -0.002), p(-0.105, 0, -0.002), p(-0.105, 0.3, -0.002), p(0.105, 0.3, -0.002), hex('#7a4a34'))
  })
}
/** Glass, to be seen through. */
const pane = (at: V3, w: number, h: number, d: number, clear = 0.13): Part => part(at, m => m.box(-w / 2, 0, -d / 2, w, h, d, WHITE), () => {}, clear)
const jar = (at: V3, k: number, h: number, clear = 0.16): Part => part(at, m => m.tube([0, 0, 0], [0, h, 0], k, k, 18, WHITE), () => {}, clear)
const weeds = (m: Model, r: () => number, n: number, x: number, z: number, w: number, d: number, y: number, tall: number) => { for (let i = 0; i < n; i++) { const u = x + r() * w, v = z + r() * d, h = tall * (0.4 + r() * 0.6), c = lit(some(r, [WEED, hex('#5ac08a'), hex('#c85a8a')]), 0.85 + r() * 0.3); m.tube([u, y, v], [u + (r() - 0.5) * 0.1, y + h * 0.6, v], 0.035, 0.028, 4, c); m.tube([u + (r() - 0.5) * 0.06, y + h * 0.55, v], [u + (r() - 0.5) * 0.2, y + h, v], 0.028, 0.005, 4, lit(c, 1.12)) } }
/** A fish that goes round and round within so much, looking where it goes. */
const swims = (at: V3, k: number, c: RGB, rx: number, rz: number, speed: number, from: number): Part => ({ model: fishModel(k, c), at, move: (o, t) => { const a = t * speed + from; o.position.x += Math.cos(a) * rx; o.position.z += Math.sin(a) * rz; o.position.y += Math.sin(t * 1.3 + from) * 0.03; o.rotation.y = -a - (speed > 0 ? Math.PI / 2 : -Math.PI / 2) } })
/** A crab, looking south. */
function crab(m: Model, k: number, c: RGB = CORAL) {
  m.soft(0, 0.11 * k, 0, 0.17 * k, 0.09 * k, 0.13 * k, c, mid)
  for (const s of [-1, 1]) {
    for (let i = 0; i < 3; i++) { const z = (i - 1) * 0.08 * k; m.tube([s * 0.13 * k, 0.1 * k, z], [s * 0.25 * k, 0.15 * k, z], 0.02 * k, 0.018 * k, 4, lit(c, 0.85)); m.tube([s * 0.25 * k, 0.15 * k, z], [s * 0.3 * k, 0, z], 0.018 * k, 0.008 * k, 4, lit(c, 0.85)) }
    m.tube([s * 0.12 * k, 0.12 * k, 0.09 * k], [s * 0.22 * k, 0.22 * k, 0.18 * k], 0.025 * k, 0.03 * k, 5, c); m.soft(s * 0.23 * k, 0.27 * k, 0.19 * k, 0.065 * k, 0.075 * k, 0.045 * k, lit(c, 1.15), mid); m.box(s * 0.23 * k - 0.008 * k, 0.28 * k, 0.2 * k, 0.016 * k, 0.08 * k, 0.05 * k, INK)
    m.tube([s * 0.06 * k, 0.17 * k, 0.08 * k], [s * 0.06 * k, 0.26 * k, 0.1 * k], 0.012 * k, 0.012 * k, 4, c); m.soft(s * 0.06 * k, 0.27 * k, 0.1 * k, 0.03 * k, 0.03 * k, 0.03 * k, WHITE, mid); m.box(s * 0.06 * k - 0.012 * k, 0.26 * k, 0.125 * k, 0.024 * k, 0.026 * k, 0.012 * k, INK)
  }
}
/** A round of glass that looks out of something round, at an angle about its middle. */
function roundel(m: Model, a: number, y: number, far: number, k: number, c: RGB, glows = false) {
  const p = (b: number): V3 => [Math.cos(a) * far + Math.sin(a) * Math.cos(b) * k, y + Math.sin(b) * k, Math.sin(a) * far - Math.cos(a) * Math.cos(b) * k]
  for (let i = 0; i < 14; i++) m.tri([Math.cos(a) * far, y, Math.sin(a) * far], p((i / 14) * TAU), p(((i + 1) / 14) * TAU), c, glows ? 'glow' : undefined)
}
/** A model drawn out in its three directions. */
function drawn(paint: (m: Model) => void, [x, y, z]: V3): Model { const m = new Model(); paint(m); for (const p of m.parts.values()) for (let i = 0; i < p.pos.length; i += 3) { p.pos[i] *= x; p.pos[i + 1] *= y; p.pos[i + 2] *= z } return m }
const board = (m: Model, text: string, x: number, y: number, z: number, k: number, c: RGB, ink: RGB) => { const w = long(text, k); m.box(x - w / 2 - k * 3, y - k, z - 0.02, w + k * 6, k * 11, 0.02, lit(c, 0.7)); m.box(x - w / 2 - k * 2, y, z, w + k * 4, k * 9, 0.012, c); letters(m, text, x - w / 2, y + k * 2, z + 0.015, k, ink) }
const bucket = (m: Model, x: number, z: number, c: RGB) => { m.tube([x, 0, z], [x, 0.33, z], 0.19, 0.15, 10, c); m.tube([x, 0.03, z], [x, 0.06, z], 0.195, 0.193, 10, IRON); m.tube([x, 0.33, z], [x, 0.36, z], 0.17, 0.17, 10, lit(c, 1.15)) }

/** How the octopus has his arms, on one side: where each comes out, and where it goes from there; and what he holds in it. */
const ARMS: { at: V3; to: V3[]; hand?: number[] }[] = [
  { at: [0.24, 1.18, -0.28], to: [[0, 0, 0], [0.32, 0.02, 0.05], [0.66, 0.16, 0.08], [0.92, 0.42, 0.12], [1.02, 0.62, 0.16]], hand: [1, 4, 0, 3] },
  { at: [0.2, 1.08, -0.14], to: [[0, 0, 0], [0.18, -0.12, 0.18], [0.4, -0.08, 0.38], [0.52, 0.08, 0.5]], hand: [2, 3, 1] },
  { at: [0.28, 1.0, -0.26], to: [[0, 0, 0], [0.4, -0.18, 0.12], [0.8, -0.1, 0.3], [1.02, -0.06, 0.52], [0.9, -0.08, 0.68]] },
  { at: [0.26, 0.95, -0.4], to: [[0, 0, 0], [0.5, -0.22, 0.1], [0.95, -0.36, 0.2], [1.3, -0.28, 0.3], [1.38, -0.1, 0.32], [1.24, -0.04, 0.34], [1.18, -0.16, 0.34]] },
]

export const TIDE_ODDS: Record<string, Odd> = {
  // A table for two whose top is glass, with somebody's fish under the cards. Two tiles, and a stool on either side.
  'tide table': {
    still(m, of, r) {
      m.box(-1.06, 0, -0.5, 2.12, 0.1, 1, of.dark); m.box(-1, 0.1, -0.45, 2, 0.02, 0.9, SAND); m.box(-1, 0.1, -0.45, 2, 0.46, 0.02, DEEP, 'glow'); m.box(-1.01, 0.1, 0.44, 2.02, 0.44, 0.02, hex('#2a7ea6'), 'glow'); for (const s of [-1, 1]) m.box(s * 1.01 - 0.01, 0.1, -0.45, 0.02, 0.44, 0.9, hex('#2a7ea6'), 'glow')
      m.box(-1, 0.125, -0.43, 2, 0.01, 0.86, SHALLOW, 'glow'); for (let i = 0; i < 9; i++) m.soft(-0.9 + r() * 1.8, 0.15, -0.36 + r() * 0.7, 0.05, 0.03, 0.045, some(r, [WHITE, PINK, SAND, YELLOW]), mid)
      weeds(m, r, 9, -0.95, 0.45, 1.9, 0.02, 0.1, 0.4); weeds(m, r, 6, -0.9, -0.38, 1.8, 0.1, 0.12, 0.4)
      for (const x of [-1.07, 0.99]) for (const z of [-0.52, 0.44]) m.box(x, 0, z, 0.09, 0.62, 0.09, COPPER); for (const z of [-0.52, 0.45]) m.box(-1.07, 0.58, z, 2.15, 0.06, 0.08, COPPER); for (const x of [-1.07, 0.98, -0.03]) m.box(x, 0.58, -0.5, 0.08 - (x === -0.03 ? 0.03 : 0), 0.055, 1, COPPER)
      game(m, 0, 0.645, 0, r, true)
      for (const s of [-1, 1]) { m.tube([s * 1.5, 0, 0], [s * 1.5, 0.3, 0], 0.15, 0.15, 9, PILE); for (let i = 0; i < 2; i++) m.tube([s * 1.5, 0.1 + i * 0.1, 0], [s * 1.5, 0.15 + i * 0.1, 0], 0.165, 0.165, 9, ROPE); m.tube([s * 1.5, 0.3, 0], [s * 1.5, 0.36, 0], 0.2, 0.18, 10, of.cloth) }
    },
    parts: (_, r) => [swims([-0.1, 0.36, 0], 0.62, hex('#f08a3a'), 0.68, 0.2, 0.5, r() * 6), swims([0.1, 0.42, 0], 0.45, hex('#f4d23a'), 0.55, 0.22, -0.66, r() * 6), pane([0, 0.6, 0], 2.02, 0.03, 0.96, 0.17)],
  },
  // And one made of a boat turned over, with a crab underneath that has opinions.
  'tide hull': {
    still(m, of, r) {
      const c = some(r, [of.cloth, hex('#3f7fb0'), hex('#4a9a88'), hex('#e0a83a')])
      for (const x of [-0.8, 0.8]) for (const s of [-1, 1]) m.tube([x, 0, s * 0.42], [x, 0.32, s * 0.14], 0.045, 0.045, 5, of.dark)
      const n = 8, at = (i: number, k: number): V3 => { const t = (i / n) * 2 - 1, w = 0.52 * (1 - Math.abs(t) ** 3 * 0.9); return [t * (1.14 - k * 0.1), 0.24 + k * 0.34, w * (1 - k * 0.42)] }
      for (let i = 0; i < n; i++) for (const s of [-1, 1]) for (const k of [0, 0.5]) { const q = (p: V3): V3 => [p[0], p[1], p[2] * s], a = q(at(i, k)), b = q(at(i + 1, k)), d = q(at(i + 1, k + 0.5)), e = q(at(i, k + 0.5)), f = k ? CREAM : c; if (s > 0) m.quad(a, b, d, e, f); else m.quad(b, a, e, d, f); if (!k) m.tube(a, b, 0.035, 0.035, 5, OAK) }
      m.box(-1.0, 0.57, -0.44, 2.0, 0.05, 0.88, OAK); for (const z of [-0.15, 0.14]) m.box(-1.0, 0.622, z, 2.0, 0.003, 0.015, lit(OAK, 0.7)); m.box(-0.92, 0.622, -0.38, 0.88, 0.012, 0.76, hex('#2f5f86')); m.box(0.04, 0.622, -0.38, 0.88, 0.012, 0.76, lit(c, 0.85)); game(m, 0, 0.638, 0, r, true)
      for (const s of [-1, 1]) bucket(m, s * 1.5, 0, s < 0 ? hex('#8fb0b4') : hex('#b8683a'))
    },
    parts: () => [part([0, 0, 0.5], m => crab(m, 0.62), (o, t) => { const u = Math.sin(t * 0.5) + Math.sin(t * 1.7) * 0.35; o.position.x += u * 0.55; o.position.y += Math.abs(Math.sin(t * 13)) * 0.012 * (Math.abs(Math.cos(t * 0.5)) > 0.3 ? 1 : 0) })],
  },
  // A clock that tells when the shop will be wet. Two tiles, on the wall.
  'tide clock': {
    still(m, of) {
      m.box(-0.72, 0, -0.38, 1.44, 0.78, 0.5, of.dark); m.box(-0.76, 0.78, -0.4, 1.52, 0.06, 0.56, OAK); m.box(-0.64, 0.12, 0.12, 1.28, 0.56, 0.015, DEEP, 'glow'); for (const [x, y, w, h] of [[-0.68, 0.08, 1.36, 0.05], [-0.68, 0.66, 1.36, 0.05], [-0.68, 0.08, 0.05, 0.62], [0.63, 0.08, 0.05, 0.62]]) m.box(x, y, 0.12, w, h, 0.05, BRASS)
      for (let i = 0; i < 5; i++) m.box(0.5, 0.18 + i * 0.1, 0.136, i % 2 ? 0.05 : 0.09, 0.012, 0.004, CREAM)
      m.box(-0.34, 0.84, -0.38, 0.68, 0.24, 0.2, of.dark); const y = 1.72; disc(m, 0, y, -0.2, 0.74, of.dark, undefined, 28); m.tube([0, y, -0.38], [0, y, -0.2], 0.74, 0.74, 28, of.dark); hoop(m, 0, y, -0.19, 0.68, 0.05, BRASS, false, 28); disc(m, 0, y, -0.19, 0.65, hex('#d8ccaa'), undefined, 28)
      // Its face: the sea, up to the middle, and two words.
      for (let i = 0; i < 13; i++) { const u = -0.6 + i * 0.092, half = Math.sqrt(Math.max(0, 0.6 ** 2 - (u + 0.046) ** 2)), top = Math.sin(i * 1.5) * 0.025; m.box(u, y - half, -0.187, 0.093, Math.max(0, half + top), 0.004, i % 2 ? hex('#2f7f9f') : hex('#378aa8')) }
      letters(m, 'HIGH', -long('HIGH', 0.036) / 2, y + 0.38, -0.175, 0.036, INK); letters(m, 'LOW', -long('LOW', 0.036) / 2, y - 0.5, -0.175, 0.036, CREAM); for (let i = 0; i < 12; i++) { const a = (i / 12) * TAU; m.box(Math.cos(a) * 0.59 - 0.018, y + Math.sin(a) * 0.59 - 0.018, -0.18, 0.036, 0.036, 0.008, BRASS) }
      m.soft(0, y + 0.8, -0.2, 0.13, 0.1, 0.08, BRASS, mid); for (const s of [-1, 1]) m.tube([s * 0.14, y + 0.72, -0.2], [s * 0.42, y + 0.68, -0.2], 0.06, 0.02, 6, BRASS)
    },
    parts: () => {
      const tide = (t: number) => Math.sin(t * 0.33)
      return [
        part([0, 1.72, -0.16], m => { m.box(-0.022, -0.1, 0, 0.044, 0.58, 0.015, RED); m.tri([-0.07, 0.42, 0.012], [0.07, 0.42, 0.012], [0, 0.58, 0.012], RED); m.soft(0, 0, 0.01, 0.055, 0.055, 0.03, BRASS, mid) }, (o, t) => { o.rotation.z = -t * 0.33 + Math.PI / 2 + Math.sin(t * 6.28) * 0.006 }),
        part([0, 0.14, 0.137], m => { m.box(-0.62, 0, 0, 1.1, 0.26, 0.006, hex('#58b8d4'), 'glow'); m.box(-0.62, 0.25, 0.002, 1.1, 0.02, 0.006, WHITE, 'glow') }, (o, t) => { o.scale.y = 1 + tide(t) * 0.55 }),
        part([-0.1, 0.4, 0.17], m => { m.quad([-0.16, 0, 0], [0.13, 0, 0], [0.2, 0.08, 0], [-0.2, 0.08, 0], RED); m.box(-0.01, 0.08, 0, 0.02, 0.18, 0.01, OAK); m.tri([0.02, 0.09, 0.004], [0.13, 0.1, 0.004], [0.02, 0.26, 0.004], WHITE) }, (o, t) => { o.position.y += tide(t) * 0.143; o.position.x += Math.sin(t * 0.21) * 0.28; o.rotation.z = Math.sin(t * 1.6) * 0.12 }),
      ]
    },
  },
  // An octopus who plays both sides, and two more. Four tiles by two, with the wall behind.
  'tide octopus': {
    still(m, of, r) {
      m.box(-1.92, 0, -0.95, 3.84, 0.42, 1.8, of.dark); m.box(-1.96, 0.4, -0.97, 3.92, 0.06, 1.86, BRASS); for (let i = 0; i < 7; i++) m.box(-1.84 + i * 0.53, 0.06, 0.85, 0.48, 0.28, 0.012, lit(of.dark, i % 2 ? 1.12 : 1.22))
      m.box(-0.98, 0.07, 0.862, 1.96, 0.28, 0.02, BRASS); letters(m, 'OCTOPUS 212', -0.9, 0.13, 0.886, 0.026, INK); letters(m, 'YOU 0', 0.52, 0.13, 0.886, 0.026, hex('#a02818'))
      m.box(-1.88, 0.46, -0.94, 3.76, 1.95, 0.03, DEEP, 'glow'); m.box(-1.88, 1.35, -0.908, 3.76, 1.06, 0.01, hex('#2474a0'), 'glow'); m.box(-1.88, 1.95, -0.896, 3.76, 0.46, 0.01, hex('#2a80a4'), 'glow'); m.box(-1.88, 0.46, -0.91, 3.76, 0.1, 1.72, SAND)
      for (let i = 0; i < 7; i++) m.soft(-1.6 + i * 0.52, 0.56, -0.72 + r() * 0.2, 0.2 + r() * 0.12, 0.14 + r() * 0.14, 0.14, lit(hex('#5a7a8a'), 0.85 + r() * 0.3), r, 0.2); weeds(m, r, 16, -1.75, -0.85, 3.5, 0.3, 0.5, 1.0); weeds(m, r, 5, -1.8, 0.4, 0.4, 0.3, 0.5, 0.4); weeds(m, r, 5, 1.4, 0.4, 0.4, 0.3, 0.5, 0.4)
      // The stone he plays on, and the game.
      m.soft(0, 0.66, 0.36, 1.12, 0.2, 0.38, hex('#8aa0a4'), r, 0.12); m.box(-1.0, 0.8, 0.08, 2.0, 0.05, 0.56, hex('#a8bcbc')); for (let i = 0; i < 7; i++) for (const j of [0, 1]) if (r() < 0.86) card(m, -0.82 + i * 0.27, 0.852, 0.22 + j * 0.27, some(r, FRAMES), r() < 0.35, 1.25)
      for (const x of [-1.93, 1.85]) for (const z of [-0.95, 0.76]) m.box(x, 0.44, z, 0.08, 2.0, 0.08, COPPER); for (const z of [-0.97, 0.75]) m.box(-1.96, 2.4, z, 3.92, 0.1, 0.12, COPPER); for (const x of [-1.96, 1.86]) m.box(x, 2.4, -0.95, 0.1, 0.1, 1.8, COPPER)
      for (const x of [-1.2, 1.2]) { m.box(x - 0.16, 2.5, -0.5, 0.32, 0.08, 0.3, BRASS); m.box(x - 0.12, 2.38, -0.46, 0.24, 0.02, 0.22, hex('#fff0c0'), 'glow') }
    },
    parts: () => {
      const skin = hex('#e87a3a'), body = (c: RGB) => (m: Model) => { m.soft(0, 0.44, -0.12, 0.44, 0.52, 0.4, c, mid); m.soft(0, 0, 0.02, 0.38, 0.27, 0.32, c, mid); for (const [x, y, z, k] of [[-0.2, 0.72, 0.16, 0.07], [0.16, 0.6, 0.24, 0.09], [0.28, 0.82, 0.02, 0.06], [-0.05, 0.86, 0.12, 0.05]]) m.soft(x, y, z, k, k, k * 0.5, lit(c, 1.28), mid); for (const s of [-1, 1]) { m.soft(s * 0.2, 0.1, 0.27, 0.13, 0.13, 0.09, lit(c, 1.12), mid); m.soft(s * 0.2, 0.11, 0.33, 0.095, 0.09, 0.05, hex('#fff6d0'), mid); m.box(s * 0.2 - 0.06, 0.095, 0.375, 0.12, 0.035, 0.012, INK) } m.box(-0.05, -0.1, 0.34, 0.1, 0.02, 0.012, lit(c, 0.55)) }
      // When he has drawn something good, all of him from the neck up goes red.
      const good = (t: number) => t % 11 > 8.6, bob = (t: number) => Math.sin(t * 0.9) * 0.035
      const arms = ARMS.flatMap(({ at, to, hand }, i) => [-1, 1].map(s => part([at[0] * s, at[1], at[2]], m => {
        bent(m, to.map(([x, y, z]): V3 => [x * s, y, z]), 0.115, 0.035, i % 2 ? lit(skin, 0.92) : skin)
        for (let j = 1; j < to.length; j++) m.soft(to[j][0] * s, to[j][1] - 0.045, to[j][2] + 0.03, 0.035, 0.035, 0.035, hex('#ffd8b0'), mid)
        const end = to[to.length - 1]; if (hand) fan(m, end[0] * s, end[1] - 0.03, end[2] + 0.05, i ? 1 : 1.2, hand.map(n => FRAMES[(n + (s > 0 ? 2 : 0)) % 6]))
      }, (o, t) => { o.rotation.z = Math.sin(t * (0.5 + i * 0.13) + i * 1.9 + s) * (hand ? 0.055 : 0.09); o.position.y += bob(t) * 0.6; if (i === 2) o.position.y += Math.max(0, Math.sin(t * 1.1 + s * 1.5)) * 0.12 })))
      return [part([0, 1.28, -0.34], body(skin), (o, t) => { o.position.y += bob(t); o.visible = !good(t) }), part([0, 1.28, -0.34], body(hex('#d83a4a')), (o, t) => { o.position.y += bob(t); o.position.x += Math.sin(t * 30) * 0.008; o.visible = good(t) }), ...arms, ...puffs(3, [1.35, 0.6, -0.5], 1.6, 0.05, hex('#bfe8f4'), 4.5, 0.12), pane([0, 0.46, 0.8], 3.7, 1.94, 0.02, 0.09)]
    },
  },
  // The lamp out of a lighthouse. Three tiles by two; its beams are the land's own affair (render/insides/stores.ts).
  'tide lens': {
    still(m) {
      plinth(m, 1.02, 0.28, hex('#dfe6e4'), 20); m.tube([0, 0.34, 0], [0, 0.5, 0], 0.7, 0.62, 18, BRASS); m.tube([0, 0.5, 0], [0, 0.54, 0], 0.66, 0.66, 18, lit(BRASS, 1.2))
      for (let i = 0; i < 8; i++) { const a = (i / 8) * TAU + 0.2; m.tube([Math.cos(a) * 0.93, 0.34, Math.sin(a) * 0.93], [Math.cos(a) * 0.93, 0.66, Math.sin(a) * 0.93], 0.02, 0.02, 4, BRASS); m.soft(Math.cos(a) * 0.93, 0.68, Math.sin(a) * 0.93, 0.04, 0.04, 0.04, BRASS, mid, 0, undefined, 14, 1) } hoop(m, 0, 0.62, 0, 0.93, 0.02, BRASS, true, 20)
      m.box(-0.5, 0.06, 1.0, 1.0, 0.2, 0.02, BRASS); letters(m, 'DO NOT STARE', -long('DO NOT STARE', 0.019) / 2, 0.115, 1.024, 0.019, INK)
      for (let i = 0; i < 4; i++) { const a = (i / 4) * TAU + 0.6; m.tube([Math.cos(a) * 0.74, 0.5, Math.sin(a) * 0.74], [Math.cos(a) * 0.74, 2.0, Math.sin(a) * 0.74], 0.03, 0.03, 5, BRASS) }
      m.tube([0, 1.98, 0], [0, 2.06, 0], 0.82, 0.82, 20, BRASS); turned(m, [[0.74, 2.06], [0.6, 2.24], [0.36, 2.38], [0.14, 2.44], [0.12, 2.56]], COPPER, 18); m.soft(0, 2.6, 0, 0.11, 0.09, 0.11, BRASS, mid)
    },
    parts: () => [part([0, 0.56, 0], m => {
      const pale = hex('#d8f4f0'), tone = hex('#9fd8dc'), rings: [number, number][] = [[0.34, 0], [0.45, 0.13], [0.53, 0.26], [0.58, 0.39], [0.6, 0.52], [0.6, 0.76], [0.58, 0.89], [0.53, 1.02], [0.45, 1.15], [0.34, 1.28]]
      for (let i = 0; i < rings.length; i++) { const [k, y] = rings[i]; if (i !== 5) m.tube([0, y, 0], [0, y + (i === 4 ? 0.24 : 0.105), 0], k, k * (i === 4 ? 1 : 0.95), 16, i % 2 ? pale : tone); m.tube([0, y - 0.025, 0], [0, y, 0], k * 0.98, k * 0.98, 16, BRASS) }
      for (let i = 0; i < 4; i++) { const a = (i / 4) * TAU; for (const [k, c, far] of [[0.36, BRASS, 0.615], [0.33, tone, 0.62], [0.25, pale, 0.625], [0.17, hex('#fff6d0'), 0.63]] as [number, RGB, number][]) roundel(m, a, 0.65, far, k, c, k < 0.3) }
    }, (o, t) => { o.rotation.y = -t * BEAM })],
  },
  // The window at the stern, with the sea going by, and at times somebody in it. Five tiles, on the wall.
  'tide stern': {
    still(m, of, r) {
      const wood = MAHOGANY
      m.box(-2.5, 0.5, -0.4, 5, 2.1, 0.02, hex('#c8784a'), 'glow'); m.box(-2.5, 1.75, -0.385, 5, 0.9, 0.006, hex('#c89a62'), 'glow'); m.box(-2.5, 2.1, -0.38, 5, 0.6, 0.006, hex('#6f98ac'), 'glow'); disc(m, 0.75, 1.62, -0.372, 0.26, hex('#ffd88a'), 'glow', 20)
      for (const [x, y, w] of [[-1.7, 2.2, 0.6], [-1.5, 2.28, 0.4], [0.9, 2.32, 0.7], [1.2, 2.24, 0.4]]) m.box(x, y, -0.37, w, 0.07, 0.004, hex('#d8c0b0'), 'glow')
      m.box(-2.5, 0.5, -0.24, 5, 0.86, 0.01, hex('#23688e'), 'glow'); for (let i = 0; i < 27; i++) m.box(-2.5 + i * 0.186, 1.34, -0.24, 0.187, 0.045 + Math.sin(i * 1.7) * 0.025, 0.01, hex('#5fa4bc'), 'glow'); for (let i = 0; i < 16; i++) m.box(-2.3 + r() * 4.4, 0.6 + r() * 0.65, -0.228, 0.12 + r() * 0.2, 0.018, 0.004, hex('#5a9cb8'), 'glow'); for (let i = 0; i < 5; i++) m.box(0.5 + r() * 0.45, 1.28 - i * 0.12, -0.226, 0.16 + r() * 0.12, 0.025, 0.004, hex('#e8b070'), 'glow')
      // Panes, set in lead, between posts with a gilt head to each.
      for (let i = 0; i <= 5; i++) { const x = -2.5 + i; m.box(x - 0.055, 0.5, -0.2, 0.11, 2.1, 0.1, wood); m.soft(x, 2.62, -0.13, 0.1, 0.12, 0.08, GOLD, mid, 0, undefined, 14, 1) } for (let i = 0; i < 10; i++) if (i % 2) m.box(-2.5 + i * 0.5 - 0.012, 0.5, -0.2, 0.024, 2.05, 0.03, wood); for (const y of [0.98, 1.46, 1.94]) m.box(-2.5, y, -0.2, 5, 0.026, 0.03, wood)
      m.box(-2.6, 2.52, -0.38, 5.2, 0.14, 0.32, wood); m.box(-2.64, 2.64, -0.38, 5.28, 0.05, 0.36, GOLD)
      // A seat along it, with cushions, and a book that somebody has left open.
      m.box(-2.55, 0, -0.38, 5.1, 0.42, 0.72, lit(wood, 0.9)); m.box(-2.6, 0.42, -0.38, 5.2, 0.05, 0.78, lit(wood, 1.25)); for (let i = 0; i < 5; i++) { m.box(-2.4 + i, 0.08, 0.34, 0.8, 0.27, 0.015, lit(wood, 1.15)); m.soft(-2 + i, 0.4, 0.352, 0.03, 0.03, 0.02, GOLD, mid, 0, undefined, 14, 1) }
      for (let i = 0; i < 4; i++) m.box(-2.45 + i * 1.235, 0.47, -0.16, 1.2, 0.09, 0.5, i % 2 ? of.cloth : hex('#2f5f86')); for (const [x, c] of [[-2.1, YELLOW], [-1.75, BLUE], [2.05, of.cloth]] as [number, RGB][]) m.soft(x, 0.72, -0.05, 0.19, 0.17, 0.09, c, mid); m.box(0.2, 0.56, 0.0, 0.16, 0.025, 0.24, CREAM); m.box(0.37, 0.56, 0.0, 0.16, 0.025, 0.24, WHITE)
      for (const s of [-1, 1]) { for (let i = 0; i < 4; i++) m.box(s * (2.42 - i * 0.12) - 0.065, 0.62 + i * 0.05, -0.09 + (i % 2) * 0.03, 0.13, 1.95 - i * 0.05, 0.06, lit(hex('#a8343c'), i % 2 ? 1.12 : 0.9)); m.box(s * 2.24 - 0.25, 1.3, -0.03, 0.5, 0.07, 0.07, GOLD) }
    },
    parts: () => {
      const dive = (t: number) => { const u = (t % 17) / 17; return u < 0.35 ? Math.sin((u / 0.35) * Math.PI) : 0 }
      return [
        part([0, 1.36, -0.34], m => { m.quad([-0.3, 0, 0], [0.26, 0, 0], [0.36, 0.13, 0], [-0.34, 0.13, 0], hex('#5a3a34')); m.box(-0.34, 0.1, 0.002, 0.7, 0.02, 0.004, GOLD); for (const [x, h] of [[-0.18, 0.46], [0.08, 0.56]]) { m.box(x, 0.13, 0, 0.018, h, 0.006, hex('#5a3a34')); for (const j of [0, 1]) m.quad([x - 0.14 + j * 0.03, 0.18 + j * h * 0.44, 0.008], [x + 0.15 - j * 0.03, 0.18 + j * h * 0.44, 0.008], [x + 0.13 - j * 0.04, 0.16 + (j + 1) * h * 0.43, 0.008], [x - 0.11 + j * 0.04, 0.16 + (j + 1) * h * 0.43, 0.008], WHITE) } m.tri([0.3, 0.15, 0.006], [0.46, 0.2, 0.006], [0.16, 0.5, 0.006], CREAM) }, (o, t) => { const u = (t * 0.035) % 1.35; o.visible = u < 1; o.position.x += -2.25 + u * 4.5; o.position.y += Math.sin(t * 1.1) * 0.018; o.rotation.z = Math.sin(t * 0.9) * 0.05 }),
        part([-0.9, 0.98, -0.3], m => { const c = hex('#3a5a78'); m.soft(0, 0, 0, 0.72, 0.34, 0.04, c, mid); m.soft(0.42, 0.02, 0.02, 0.035, 0.035, 0.03, WHITE, mid); m.box(0.41, 0.0, 0.042, 0.025, 0.03, 0.006, INK) }, (o, t) => { const u = dive(t); o.position.y += u * 0.46; o.visible = u > 0.02; o.rotation.z = Math.cos(((t % 17) / 17 / 0.35) * Math.PI) * 0.16 }),
        part([-0.78, 1.72, -0.3], m => { for (const s of [-1, 0, 1]) bent(m, [[0, 0, 0], [s * 0.05, 0.18, 0], [s * 0.16, 0.26, 0], [s * 0.22, 0.18, 0]], 0.025, 0.008, WHITE, 4) }, (o, t) => { const u = dive(t); o.visible = u > 0.8; o.scale.y = 0.6 + (u - 0.8) * 3 }),
      ]
    },
  },
  // The captain's desk, with a chart on it, and the world. Three tiles by two.
  'tide desk': {
    still(m, _, r) {
      const w = MAHOGANY; for (const s of [-1, 1]) { m.box(s * 0.92 - 0.38, 0, -0.42, 0.76, 0.58, 0.88, w); for (let j = 0; j < 2; j++) { m.box(s * 0.92 - 0.31, 0.06 + j * 0.26, 0.46, 0.62, 0.21, 0.015, lit(w, 1.25)); m.soft(s * 0.92, 0.165 + j * 0.26, 0.48, 0.03, 0.03, 0.02, GOLD, mid, 0, undefined, 14, 1) } } m.box(-0.56, 0.1, -0.4, 1.12, 0.48, 0.04, lit(w, 0.8))
      m.box(-1.42, 0.58, -0.5, 2.84, 0.07, 1.06, lit(w, 1.15)); m.box(-1.45, 0.6, 0.54, 2.9, 0.03, 0.03, GOLD); m.box(-1.45, 0.6, -0.52, 2.9, 0.03, 0.03, GOLD)
      // The chart: five islands, each of its color, and a dotted line that goes to all but one.
      m.box(-0.98, 0.652, -0.36, 1.5, 0.01, 0.76, hex('#efdcae')); m.box(-0.94, 0.66, -0.32, 1.42, 0.004, 0.68, hex('#bfdcd4')); for (const [x, z, k, c] of [[-0.72, -0.12, 0.11, 0], [-0.3, 0.14, 0.13, 1], [0.05, -0.16, 0.1, 2], [0.3, 0.16, 0.09, 3], [-0.62, 0.24, 0.08, 4]] as [number, number, number, number][]) { disc(m, x, 0.666, z, k * 1.25, hex('#f6ecc8'), undefined, 12, k * 0.9); disc(m, x, 0.669, z, k, [hex('#e6d9a0'), BLUE, hex('#6a5a78'), RED, hex('#4a9a52')][c], undefined, 12, k * 0.7) } for (let i = 0; i < 22; i++) { const u = i / 21; m.box(-0.72 + u * 1.02, 0.672, -0.02 + Math.sin(u * 7) * 0.15, 0.022, 0.003, 0.014, RED) } for (const x of [-1.0, 0.5]) m.tube([x, 0.685, -0.37], [x, 0.685, 0.41], 0.035, 0.035, 7, hex('#e4cc98'))
      // What holds its corners down.
      m.tube([-0.9, 0.67, 0.36], [-0.9, 0.78, 0.36], 0.055, 0.06, 9, WHITE); m.box(0.36, 0.67, 0.3, 0.09, 0.09, 0.09, RED); m.box(-0.96, 0.67, -0.4, 0.15, 0.1, 0.2, hex('#5a3424')); candle(m, 0.42, 0.67, -0.32, 0.22); m.tube([0.42, 0.655, -0.32], [0.42, 0.68, -0.32], 0.1, 0.1, 10, BRASS); candle(m, -1.24, 0.65, -0.28, 0.16); m.tube([-1.24, 0.65, 0.12], [-1.24, 0.72, 0.12], 0.06, 0.05, 8, INK); m.tube([-1.24, 0.7, 0.12], [-1.14, 1.0, 0.04], 0.008, 0.02, 4, WHITE)
      for (let i = 0; i < 3; i++) card(m, -0.4 + i * 0.2, 0.675 + i * 0.001, 0.32, some(r, FRAMES), false, 1.05)
      m.tube([1.02, 0.65, 0], [1.02, 0.69, 0], 0.2, 0.17, 12, MAHOGANY); m.tube([1.02, 0.69, 0], [1.02, 0.76, 0], 0.03, 0.03, 6, GOLD); for (let i = 0; i < 9; i++) { const a = -1.4 + (i / 9) * 2.9, b = -1.4 + ((i + 1) / 9) * 2.9; m.tube([1.02 + Math.cos(a) * 0.3, 1.05 + Math.sin(a) * 0.3, 0], [1.02 + Math.cos(b) * 0.3, 1.05 + Math.sin(b) * 0.3, 0], 0.016, 0.016, 5, GOLD) }
    },
    parts: () => [part([1.02, 1.05, 0], m => { m.soft(0, 0, 0, 0.25, 0.25, 0.25, SHALLOW, mid); for (let i = 0; i < 9; i++) { const a = i * 2.4, y = -0.6 + (i / 8) * 1.2, k = Math.sqrt(1 - y * y * 0.9); m.soft(Math.cos(a) * 0.2 * k, y * 0.21, Math.sin(a) * 0.2 * k, 0.075, 0.06, 0.075, [hex('#e6d9a0'), hex('#4a9a52'), hex('#c8704a')][i % 3], mid, 0, undefined, 14, 1) } }, (o, t) => { o.rotation.z = 0.35; o.rotation.y = t * 0.4 })],
  },
  // A lady off the front of a ship, who leans out of the wall with her cards, and a gull who lives on her. Two tiles, on the wall.
  'tide maiden': {
    still(m, of) {
      const skin = hex('#f0c8a4'), hair = hex('#f0b840'), dress = hex('#3f8fb0')
      m.box(-0.62, 0, -0.38, 1.24, 0.5, 0.66, of.dark); m.box(-0.66, 0.5, -0.4, 1.32, 0.06, 0.72, OAK); for (const x of [-0.6, 0.0]) m.box(x + 0.02, 0.05, 0.28, 0.56, 0.4, 0.012, lit(of.dark, 1.2)); m.box(-0.46, 0.15, 0.3, 0.92, 0.2, 0.015, BRASS); letters(m, 'MARGARET', -long('MARGARET', 0.022) / 2, 0.2, 0.318, 0.022, INK)
      m.box(-0.12, 0.56, -0.4, 0.24, 2.0, 0.12, MAHOGANY); bent(m, [[0, 0.62, 0.12], [0, 0.6, -0.06], [0, 0.74, -0.2], [0, 1.0, -0.2]], 0.05, 0.16, GOLD, 8); m.soft(0, 0.68, 0.16, 0.09, 0.09, 0.09, GOLD, mid)
      m.tube([0, 0.86, -0.18], [0, 1.4, 0.0], 0.33, 0.2, 12, dress); for (let i = 0; i < 7; i++) { const a = (i / 6) * Math.PI; m.tube([Math.cos(a) * 0.32, 0.9, -0.16 + Math.sin(a) * 0.32], [Math.cos(a) * 0.19, 1.38, Math.sin(a) * 0.19], 0.022, 0.014, 4, lit(dress, 1.3)) } m.tube([0, 1.38, -0.01], [0, 1.44, 0.01], 0.215, 0.215, 12, GOLD); m.tube([0, 1.43, 0], [0, 1.72, 0.09], 0.19, 0.25, 12, lit(dress, 1.12)); m.tube([0, 1.72, 0.09], [0, 1.84, 0.13], 0.23, 0.08, 12, skin); m.tube([0, 1.8, 0.12], [0, 1.94, 0.16], 0.07, 0.065, 8, skin)
      m.soft(0, 2.06, 0.2, 0.16, 0.18, 0.16, skin, mid); m.soft(0, 2.14, 0.11, 0.2, 0.19, 0.17, hair, mid); for (const s of [-1, 1]) { bent(m, [[s * 0.14, 2.12, 0.14], [s * 0.26, 1.92, 0.04], [s * 0.2, 1.72, -0.04], [s * 0.34, 1.56, -0.1], [s * 0.3, 1.4, -0.16]], 0.085, 0.03, hair, 6); m.box(s * 0.065 - 0.02, 2.05, 0.345, 0.04, 0.045, 0.012, INK); m.box(s * 0.065 - 0.035, 2.115, 0.34, 0.07, 0.014, 0.012, lit(hair, 0.6)); m.soft(s * 0.1, 2.0, 0.325, 0.032, 0.022, 0.015, hex('#f09a88'), mid) } m.box(-0.03, 1.965, 0.345, 0.06, 0.018, 0.012, hex('#c84a48'))
      bent(m, [[-0.24, 1.7, 0.1], [-0.42, 1.52, 0.2], [-0.3, 1.48, 0.42]], 0.07, 0.05, skin); fan(m, -0.27, 1.46, 0.46, 1.1, [FRAMES[1], FRAMES[0], FRAMES[1], FRAMES[5]]); bent(m, [[0.24, 1.7, 0.1], [0.46, 1.6, 0.18], [0.5, 1.86, 0.36]], 0.07, 0.045, skin); m.tube([0.5, 1.86, 0.36], [0.5, 2.0, 0.38], 0.025, 0.018, 5, skin)
    },
    parts: () => [part([0.02, 2.32, 0.08], m => { m.soft(0, 0.09, 0, 0.17, 0.09, 0.09, WHITE, mid); m.soft(-0.1, 0.11, 0, 0.15, 0.05, 0.085, hex('#9ab0c0'), mid) }, () => {}), part([0.14, 2.52, 0.08], m => { m.soft(0, 0, 0, 0.075, 0.075, 0.07, WHITE, mid); m.tube([0.05, -0.01, 0], [0.18, -0.03, 0], 0.028, 0.008, 5, hex('#f0a030')); for (const s of [-1, 1]) m.box(0.03, 0.012, s * 0.06 - 0.008, 0.025, 0.025, 0.016, INK) }, (o, t) => { const n = Math.floor(t / 1.9) % 5; o.rotation.y = [0, -1.3, 0.4, -2.5, -0.9][n]; o.position.y += n === 2 ? Math.abs(Math.sin(t * 9)) * 0.03 : 0 })],
  },
  // What the divers brought up, and who came up with it. Two tiles.
  'tide hoard': {
    still(m, _, r) {
      m.box(-0.78, 0, -0.3, 1.56, 0.05, 0.72, lit(SAND, 0.95)); m.box(-0.62, 0.04, -0.24, 1.24, 0.42, 0.52, hex('#7a5236')); for (const x of [-0.64, -0.06, 0.52]) m.box(x, 0.03, -0.26, 0.12, 0.45, 0.56, BRASS); m.box(-0.1, 0.3, 0.29, 0.2, 0.16, 0.03, BRASS); m.box(-0.02, 0.35, 0.315, 0.04, 0.06, 0.01, INK)
      for (let i = 0; i < 5; i++) { const a = (i / 5) * Math.PI * 0.5, b = ((i + 1) / 5) * Math.PI * 0.5, q = (a: number, x: number): V3 => [x, 0.5 + Math.sin(a) * 0.46, -0.28 - Math.cos(a) * 0.08 + Math.cos(a) * 0.2 - 0.12]; m.quad(q(a, -0.62), q(a, 0.62), q(b, 0.62), q(b, -0.62), lit(hex('#8a5f40'), 0.8 + i * 0.08)) } for (const x of [-0.62, 0.54]) m.box(x, 0.48, -0.36, 0.09, 0.5, 0.05, BRASS)
      // Dice for coins, packs for silver, and a cup.
      m.soft(0, 0.44, 0.02, 0.56, 0.18, 0.24, GOLD, r, 0.05); for (let i = 0; i < 26; i++) { const x = -0.5 + r(), z = -0.16 + r() * 0.36, y = 0.44 + 0.17 * Math.sqrt(Math.max(0, 1 - (x / 0.56) ** 2 - ((z - 0.02) / 0.24) ** 2)), k = 0.07 + r() * 0.025; m.box(x - k / 2, y - 0.015, z - k / 2, k, k, k, some(r, [...PACKS, WHITE])); m.box(x - 0.01, y - 0.015 + k, z - 0.01, 0.02, 0.003, 0.02, i % 3 ? WHITE : INK) }
      for (let i = 0; i < 3; i++) { const c = PACKS[(i * 2 + 1) % 7]; m.box(-0.48 + i * 0.17, 0.5, -0.12 + (i % 2) * 0.05, 0.14, 0.24, 0.04, c); m.box(-0.45 + i * 0.17, 0.56, -0.077 + (i % 2) * 0.05, 0.08, 0.1, 0.004, mix(c, WHITE, 0.6)) } turned(m, [[0.08, 0.55], [0.03, 0.59], [0.03, 0.68], [0.12, 0.76], [0.13, 0.88]], GOLD, 10, 0.42, -0.02)
      for (let i = 0; i < 10; i++) { const x = -0.7 + r() * 1.4, z = 0.32 + r() * 0.12; m.tube([x, 0.05, z], [x, 0.065, z], 0.04, 0.04, 8, i % 3 ? GOLD : hex('#c8d4d8')) } for (const [x, z] of [[-0.6, 0.38], [0.64, 0.3]]) for (let i = 0; i < 5; i++) { const a = (i / 5) * TAU; m.tube([x, 0.07, z], [x + Math.cos(a) * 0.1, 0.06, z + Math.sin(a) * 0.1], 0.03, 0.01, 4, CORAL) }
    },
    parts: () => [part([0.16, 0.5, 0.08], m => { crab(m, 0.95, hex('#e0553a')); fan(m, -0.24, 0.3, 0.24, 0.62, [FRAMES[3]]) }, (o, t) => { const u = (t % 7) / 7; o.position.y += u < 0.12 ? -0.24 + u * 2 : u < 0.6 ? Math.sin(t * 3) * 0.008 : u < 0.68 ? -(u - 0.6) * 3 : -0.24; o.rotation.y = u > 0.2 && u < 0.5 ? Math.sin(t * 2) * 0.4 : 0 })],
  },
  // Somebody's diving suit, and the tenant. One tile.
  'tide diver': {
    still(m, of) {
      const c = hex('#c8a468'), dark = lit(c, 0.72)
      m.box(-0.42, 0, -0.32, 0.84, 0.12, 0.66, of.dark); for (const s of [-1, 1]) { m.soft(s * 0.16, 0.2, 0.08, 0.13, 0.09, 0.2, IRON, mid); m.tube([s * 0.15, 0.22, 0], [s * 0.13, 0.72, 0], 0.13, 0.14, 9, c); m.tube([s * 0.14, 0.44, 0], [s * 0.14, 0.48, 0], 0.145, 0.145, 9, dark) } m.soft(0, 0.98, 0, 0.29, 0.36, 0.22, c, mid); m.tube([0, 0.72, 0], [0, 0.8, 0], 0.27, 0.27, 12, hex('#6a4a34')); m.box(-0.06, 0.71, 0.24, 0.12, 0.1, 0.03, BRASS)
      bent(m, [[-0.27, 1.16, 0], [-0.4, 0.96, 0.08], [-0.24, 0.94, 0.3]], 0.1, 0.075, c); bent(m, [[0.27, 1.16, 0], [0.42, 0.96, 0.06], [0.26, 0.96, 0.3]], 0.1, 0.075, c); for (const s of [-1, 1]) m.soft(s * 0.22, 0.95, 0.33, 0.075, 0.07, 0.07, dark, mid); fan(m, -0.19, 0.96, 0.38, 0.95, [FRAMES[1], FRAMES[2], FRAMES[1]])
      m.tube([0, 1.2, 0], [0, 1.28, 0], 0.32, 0.26, 14, BRASS); for (let i = 0; i < 8; i++) { const a = (i / 8) * TAU; m.soft(Math.cos(a) * 0.28, 1.25, Math.sin(a) * 0.28, 0.03, 0.025, 0.03, lit(BRASS, 1.3), mid, 0, undefined, 14, 1) } m.soft(0, 1.52, 0, 0.29, 0.29, 0.28, hex('#d08a4a'), mid); m.tube([0, 1.78, 0], [0, 1.86, 0], 0.07, 0.05, 8, BRASS)
      disc(m, 0, 1.52, 0.29, 0.21, BRASS, undefined, 18); m.tube([0, 1.52, 0.18], [0, 1.52, 0.288], 0.21, 0.21, 16, BRASS); disc(m, 0, 1.52, 0.296, 0.165, hex('#58b8d4'), 'glow', 18); for (const s of [-1, 1]) { m.tube([s * 0.24, 1.54, 0.1], [s * 0.34, 1.54, 0.13], 0.09, 0.09, 10, BRASS) }
    },
    parts: () => [{ model: fishModel(0.38, hex('#f0903a')), at: [0, 1.51, 0.325], move: (o, t) => { const s = Math.sin(t * 0.8); o.position.x += s * 0.06; o.position.y += Math.sin(t * 1.7) * 0.02; o.rotation.y = Math.cos(t * 0.8) > 0 ? 0 : Math.PI; o.scale.z = 0.4 } }],
  },
  // A column of water with jellyfish going up and down in it. One tile.
  'tide jelly': {
    still(m, of) {
      m.tube([0, 0, 0], [0, 0.3, 0], 0.46, 0.42, 16, of.dark); m.tube([0, 0.3, 0], [0, 0.38, 0], 0.45, 0.45, 16, COPPER); m.tube([0, 0.38, 0], [0, 0.42, 0], 0.37, 0.37, 16, SAND)
      for (let i = 0; i < 9; i++) { const p = (j: number): [number, number] => { const a = Math.PI + (j / 9) * Math.PI; return [Math.cos(a) * 0.385, Math.sin(a) * 0.385] }, [x0, z0] = p(i), [x1, z1] = p(i + 1); m.quad([x0, 0.4, z0], [x1, 0.4, z1], [x1, 2.0, z1], [x0, 2.0, z0], i % 2 ? hex('#1f6a9a') : hex('#2475a4'), 'glow') }
      m.tube([0, 2.0, 0], [0, 2.08, 0], 0.45, 0.45, 16, COPPER); m.tube([0, 2.08, 0], [0, 2.2, 0], 0.4, 0.24, 16, of.dark); for (const [x, z] of [[-0.12, 0.05], [0.14, -0.05], [0.02, 0.18]]) m.soft(x, 0.45, z, 0.07, 0.05, 0.06, PINK, mid, 0, undefined, 14, 1)
    },
    parts: (_, r) => { const from = r() * 9; return [...[hex('#ff9ad0'), hex('#8af0e4')].map((c, i) => part([0, 0, 0], m => { for (let j = 0; j < 4; j++) { const a = (j / 4) * Math.PI * 0.5, b = ((j + 1) / 4) * Math.PI * 0.5; m.tube([0, Math.sin(a) * 0.13, 0], [0, Math.sin(b) * 0.13, 0], Math.cos(a) * 0.15, Math.cos(b) * 0.15 + 0.002, 10, lit(c, 0.85 + j * 0.08), 'glow') } for (let j = 0; j < 6; j++) { const a = (j / 6) * TAU, k = 0.1; bent(m, [[Math.cos(a) * k, 0, Math.sin(a) * k], [Math.cos(a) * k * 0.7, -0.13, Math.sin(a) * k * 0.7], [Math.cos(a) * k * 1.1, -0.28, Math.sin(a) * k * 1.1]], 0.014, 0.005, lit(c, 0.8), 3) } }, (o, t) => { const u = t * 0.24 + from + i * Math.PI, p = Math.sin(t * 2.4 + i * 2); o.position.x += Math.sin(t * 0.4 + i * 3) * 0.12; o.position.z += Math.cos(t * 0.33 + i * 3) * 0.1; o.position.y += 1.24 + Math.sin(u) * 0.52; o.scale.set(1 + p * 0.1, 1 - p * 0.14, 1 + p * 0.1) })), jar([0, 0.4, 0], 0.4, 1.6, 0.12)] },
  },
  // The galley: a pot of chowder that stirs itself. Three tiles, on the wall.
  'tide chowder': {
    still(m, of, r) {
      const I = hex('#3f4450'); m.box(-1.4, 0, -0.38, 2.8, 0.66, 0.72, I); m.box(-1.44, 0.66, -0.4, 2.88, 0.06, 0.78, lit(I, 1.35)); for (const x of [-1.28, 0.42]) { m.box(x, 0.12, 0.34, 0.86, 0.42, 0.03, lit(I, 1.2)); m.box(x + 0.16, 0.44, 0.37, 0.54, 0.03, 0.03, BRASS) } m.box(-0.34, 0.14, 0.34, 0.68, 0.38, 0.03, lit(I, 0.8)); m.box(-0.28, 0.18, 0.365, 0.56, 0.28, 0.01, hex('#ff9a3a'), 'glow'); for (let i = 0; i < 6; i++) m.box(-0.26 + i * 0.1, 0.18, 0.372, 0.022, 0.28, 0.01, I)
      turned(m, [[0.34, 0.72], [0.46, 0.84], [0.47, 1.02], [0.4, 1.14], [0.44, 1.18]], hex('#5a6270'), 16, 0, 0); m.tube([0, 1.08, 0], [0, 1.12, 0], 0.39, 0.39, 16, hex('#f4e2b8')); for (const s of [-1, 1]) hoop(m, s * 0.5, 1.02, 0, 0.07, 0.02, IRON, false, 8)
      // Bowls, loaves in the shape of shells, and lemons that nobody takes.
      for (let j = 0; j < 4; j++) m.tube([-1.12, 0.72 + j * 0.07, 0.04], [-1.12, 0.8 + j * 0.07, 0.04], 0.12, 0.18, 12, j % 2 ? hex('#4f86c0') : WHITE); for (let i = 0; i < 4; i++) m.soft(-0.74 + (i % 2) * 0.14, 0.78 + Math.floor(i / 2) * 0.09, 0.02 + (i % 2) * 0.1, 0.1, 0.06, 0.09, lit(hex('#d89a4a'), 0.9 + r() * 0.2), mid)
      m.box(0.66, 0.72, -0.2, 0.62, 0.05, 0.42, OAK); for (let i = 0; i < 6; i++) { const x = 0.76 + (i % 3) * 0.2, z = -0.1 + Math.floor(i / 3) * 0.2; m.tube([x, 0.77, z], [x, 0.84, z], 0.055, 0.075, 9, WHITE); m.tube([x, 0.838, z], [x, 0.842, z], 0.062, 0.062, 9, hex('#f4e2b8')) } price(m, 0.97, 0.72, 0.24)
      m.box(-1.3, 1.42, -0.4, 2.6, 0.05, 0.05, IRON); for (const [x, k, c] of [[-1.12, 0.15, hex('#c87a4a')], [-0.78, 0.12, hex('#c87a4a')], [-0.5, 0.1, hex('#9ab0b8')]] as [number, number, RGB][]) { m.tube([x, 1.42, -0.34], [x, 1.22, -0.34], 0.012, 0.012, 4, IRON); m.tube([x, 1.22 - k, -0.36], [x, 1.22 - k, -0.3], k, k * 0.9, 12, c) }
      m.box(0.34, 1.44, -0.4, 1.06, 0.72, 0.03, of.wood); m.box(0.39, 1.49, -0.37, 0.96, 0.62, 0.01, hex('#2f4a50')); letters(m, 'TODAY', 0.46, 1.94, -0.352, 0.024, CREAM); letters(m, 'CHOWDER', 0.46, 1.74, -0.352, 0.03, YELLOW); letters(m, 'AGAIN', 0.46, 1.55, -0.352, 0.024, CREAM)
    },
    parts: () => [part([0, 1.1, 0], m => { bent(m, [[0.1, -0.05, 0], [0.13, 0.2, 0], [0.05, 0.42, 0], [0.12, 0.6, 0], [0.26, 0.58, 0], [0.28, 0.48, 0]], 0.075, 0.03, hex('#c86a9a'), 8); m.tube([0.24, 0.52, 0.02], [-0.16, 0.0, 0.04], 0.018, 0.018, 5, OAK); for (let i = 0; i < 4; i++) m.soft(0.06 - (i % 2) * 0.03, 0.12 + i * 0.12, 0.05, 0.026, 0.026, 0.02, hex('#ffd0e0'), mid, 0, undefined, 14, 1) }, (o, t) => { o.rotation.y = t * 1.1; o.rotation.z = Math.sin(t * 2.2) * 0.05 }), ...puffs(3, [0, 1.25, 0], 0.9, 0.08, hex('#e8eef0'), 3.4, 0.16)],
  },
  // A hammock, and all that is to be seen of whoever is in it. Three tiles by one.
  'tide hammock': {
    still(m, of) { for (const s of [-1, 1]) { m.tube([s * 1.32, 0, 0], [s * 1.3, 1.18, 0], 0.075, 0.065, 8, PILE); m.box(s * 1.32 - 0.24, 0, -0.06, 0.48, 0.09, 0.12, of.dark); m.box(s * 1.32 - 0.06, 0, -0.34, 0.12, 0.09, 0.68, of.dark); m.tube([s * 1.3, 0.98, 0], [s * 1.3, 1.05, 0], 0.09, 0.09, 8, ROPE) } m.box(-0.3, 0, 0.24, 0.24, 0.02, 0.18, CREAM); m.box(-0.02, 0, 0.26, 0.13, 0.05, 0.2, hex('#5a3424')) },
    parts: of => [part([0, 1.02, 0], m => {
      const n = 10, sag = (t: number) => -0.62 * (1 - t * t), at = (i: number, s: number): V3 => { const t = (i / n) * 2 - 1; return [t * 1.05, sag(t) + 0.1 + Math.abs(s) * 0.14 * (1 - t * t), s * 0.34 * (1 - Math.abs(t) ** 4 * 0.8)] }
      for (let i = 0; i < n; i++) for (const [a, b] of [[-1, 0], [0, 1]]) { const c = i % 2 ? CREAM : of.cloth; m.quad(at(i, b), at(i + 1, b), at(i + 1, a), at(i, a), c); m.quad(at(i, a), at(i + 1, a), at(i + 1, b), at(i, b), lit(c, 0.75)) } for (const s of [-1, 1]) for (const z of [-0.12, 0, 0.12]) m.tube([s * 1.28, 0, 0], [s * 1.02, 0.06, z], 0.012, 0.012, 3, ROPE)
      // Under the blanket; the hat is over their face, and the boots stick out.
      m.soft(0.05, -0.28, 0, 0.66, 0.2, 0.24, hex('#4a6f9a'), mid); for (let i = 0; i < 3; i++) m.box(-0.3 + i * 0.3, -0.105 - Math.abs(i - 1) * 0.03, -0.12, 0.08, 0.03, 0.24, i % 2 ? RED : YELLOW); m.soft(-0.62, -0.08, 0, 0.14, 0.13, 0.13, hex('#e0b088'), mid); m.tube([-0.62, 0.0, 0.03], [-0.6, 0.05, 0.03], 0.25, 0.22, 14, hex('#caa050')); m.tube([-0.6, 0.05, 0.03], [-0.58, 0.18, 0.03], 0.14, 0.12, 12, hex('#caa050')); m.tube([-0.6, 0.05, 0.03], [-0.595, 0.09, 0.03], 0.147, 0.145, 12, RED)
      for (const s of [-1, 1]) { m.tube([0.62, -0.18, s * 0.1], [0.86, -0.04, s * 0.11], 0.075, 0.07, 7, hex('#5a3a2a')); m.soft(0.88, 0.05, s * 0.12, 0.07, 0.13, 0.065, hex('#5a3a2a'), mid) } card(m, 0.1, -0.075, 0.02, FRAMES[1]); card(m, 0.18, -0.073, 0.06, FRAMES[0], true)
    }, (o, t) => { o.rotation.x = Math.sin(t * 0.9) * 0.13 })],
  },
  // A ship in a bottle, of the largest size. Three tiles by one.
  'tide bottle': {
    still(m, of) {
      m.box(-1.2, 0, -0.34, 2.4, 0.42, 0.68, of.dark); m.box(-1.26, 0.42, -0.38, 2.52, 0.06, 0.76, MAHOGANY); m.box(-0.62, 0.12, 0.34, 1.24, 0.19, 0.015, BRASS); letters(m, 'ALL ABOARD', -long('ALL ABOARD', 0.021) / 2, 0.165, 0.358, 0.021, INK); for (const x of [-0.72, 0.42]) { m.box(x - 0.05, 0.48, -0.28, 0.1, 0.1, 0.56, MAHOGANY); for (const s of [-1, 1]) m.box(x - 0.05, 0.56, s * 0.25 - 0.05, 0.1, 0.12, 0.1, MAHOGANY) }
      m.tube([1.12, 0.96, 0], [1.24, 0.96, 0], 0.1, 0.115, 10, hex('#b8814a')); for (let i = 0; i < 10; i++) for (const s of [-1, 1]) { const x = -0.8 + i * 0.145; m.quad([x, 0.8 + Math.sin(i * 1.2) * 0.02, s > 0 ? 0.36 : 0], [x + 0.146, 0.8 + Math.sin((i + 1) * 1.2) * 0.02, s > 0 ? 0.36 : 0], [x + 0.146, 0.8 + Math.sin((i + 1) * 1.2) * 0.02, s > 0 ? 0 : -0.36], [x, 0.8 + Math.sin(i * 1.2) * 0.02, s > 0 ? 0 : -0.36], i % 2 ? SHALLOW : lit(SHALLOW, 1.15)) } for (let i = 0; i < 10; i++) { const x = -0.8 + i * 0.145; m.quad([x, 0.6, 0.26], [x + 0.146, 0.6, 0.26], [x + 0.146, 0.8 + Math.sin((i + 1) * 1.2) * 0.02, 0.36], [x, 0.8 + Math.sin(i * 1.2) * 0.02, 0.36], DEEP) }
    },
    parts: () => [
      part([-0.08, 0.86, 0], m => { join(m, drawn(o => hull(o, 0.9, 0.34, hex('#8a4a34'), GOLD), [0.62, 0.46, 0.46]), 0, 0, 0); for (const [x, h] of [[-0.22, 0.4], [0.02, 0.5], [0.24, 0.38]]) { m.tube([x, 0.02, 0], [x, h, 0], 0.012, 0.01, 4, OAK); for (const j of [0, 1]) { const y = 0.12 + j * h * 0.42, w = 0.115 - j * 0.03; m.quad([x - w, y, 0.05], [x + w, y, 0.05], [x + w * 0.85, y + h * 0.36, 0.02], [x - w * 0.85, y + h * 0.36, 0.02], j ? WHITE : CREAM) } m.tri([x, h + 0.03, 0], [x - 0.1, h, 0.01], [x, h - 0.02, 0], RED); m.tri([x - 0.1, h, 0.01], [x, h + 0.03, 0], [x, h - 0.02, 0], RED) } }, (o, t) => { o.position.y += Math.sin(t * 1.3) * 0.018; o.rotation.z = Math.sin(t * 1.0) * 0.07 }),
      part([0, 0.96, 0], m => { for (const [a, b, k, q] of [[-0.98, -0.84, 0.18, 0.4], [-0.84, 0.62, 0.4, 0.4], [0.62, 0.86, 0.4, 0.13], [0.86, 1.18, 0.13, 0.12]]) m.tube([a, 0, 0], [b, 0, 0], k, q, 18, WHITE) }, () => {}, 0.17),
    ],
  },
  // A boat that was wrecked, and has been taken over by people under four feet. Four tiles by two, with the wall behind.
  'tide wreck': {
    still(m, of, r) {
      const c = hex('#8a6a50'), trim = some(r, [of.cloth, hex('#3f86b0'), hex('#e0a83a')])
      m.box(-1.9, 0, -0.9, 3.8, 0.03, 1.75, SAND); join(m, drawn(o => hull(o, 1.85, 0.8, trim, CREAM), [1, 2.3, 0.92]), 0, 0.52, -0.06)
      // Boards nailed over what the rock did, and a hole that has been left.
      for (const [x, y, w] of [[-1.15, 0.34, 0.6], [-1.05, 0.62, 0.42], [0.78, 0.44, 0.6], [0.9, 0.7, 0.5]]) { m.box(x, y, 0.66 - Math.abs(x + w / 2) * 0.07, w, 0.13, 0.05, lit(c, 0.9 + r() * 0.3)); for (const u of [0.05, w - 0.08]) m.box(x + u, y + 0.05, 0.712 - Math.abs(x + w / 2) * 0.07, 0.03, 0.03, 0.01, IRON) } disc(m, -0.12, 0.52, 0.69, 0.42, lit(c, 0.8), undefined, 9); disc(m, -0.12, 0.52, 0.697, 0.35, hex('#1c1a2c'), undefined, 9); m.box(-0.5, 0.02, 0.62, 0.76, 0.14, 0.12, lit(c, 1.1))
      // The deck, a cabin with a crooked chimney, and the mast, which was a broom.
      m.box(-1.35, 1.0, -0.52, 2.6, 0.06, 0.92, lit(c, 1.2)); m.box(-1.4, 1.06, -0.55, 0.9, 0.62, 0.7, hex('#e8dcc0')); m.gable(-1.4, 1.68, -0.55, 0.9, 0.7, 0.34, trim, hex('#e8dcc0')); disc(m, -0.95, 1.36, 0.155, 0.17, BRASS, undefined, 14); disc(m, -0.95, 1.36, 0.16, 0.13, hex('#ffd890'), 'glow', 14); m.tube([-1.2, 1.8, -0.2], [-1.24, 2.16, -0.2], 0.05, 0.05, 6, IRON)
      m.tube([0.35, 1.0, -0.3], [0.35, 2.75, -0.3], 0.045, 0.035, 6, OAK); m.tube([-0.25, 2.5, -0.27], [0.95, 2.5, -0.27], 0.025, 0.025, 5, OAK); for (let i = 0; i < 6; i++) m.quad([-0.2 + i * 0.185, 1.5 + Math.sin(i * 2.1) * 0.05, -0.18], [-0.015 + i * 0.185, 1.5 + Math.sin((i + 1) * 2.1) * 0.05, -0.18], [-0.015 + i * 0.185, 2.48, -0.25], [-0.2 + i * 0.185, 2.48, -0.25], i % 2 ? CREAM : lit(CREAM, 0.93))
      // On the sail, whoever they are.
      disc(m, 0.35, 2.06, -0.15, 0.21, INK, undefined, 14); for (const s of [-1, 1]) disc(m, 0.35 + s * 0.075, 2.1, -0.142, 0.045, WHITE, undefined, 8); m.box(0.25, 1.94, -0.144, 0.2, 0.035, 0.006, WHITE); bent(m, [[0.17, 1.8, -0.145], [0.35, 1.76, -0.145], [0.53, 1.8, -0.145]], 0.022, 0.022, INK, 4)
      board(m, 'NO GROWNUPS', 0.85, 1.3, 0.56, 0.03, CREAM, hex('#c8452a')); for (const x of [0.4, 1.26]) m.box(x, 0.98, 0.5, 0.04, 0.34, 0.03, OAK); lantern(m, 1.5, 1.7, -0.1, 1.92, IRON, hex('#ffd890')); m.tube([1.5, 0.9, -0.12], [1.5, 1.95, -0.12], 0.025, 0.025, 5, OAK)
      for (const [x, z, c] of [[1.2, 0.72, BLUE], [-1.5, 0.7, RED]] as [number, number, RGB][]) { m.quad([x - 0.14, 0.05, z], [x + 0.14, 0.05, z], [x + 0.2, 0.16, z + 0.04], [x - 0.2, 0.16, z + 0.04], WHITE); m.tri([x - 0.1, 0.12, z + 0.02], [x + 0.1, 0.12, z + 0.02], [x, 0.3, z], lit(WHITE, 0.9)); m.box(x - 0.01, 0.28, z, 0.08, 0.05, 0.01, c) }
    },
    parts: () => [part([-0.12, 0.52, 0.705], m => { for (const s of [-1, 1]) eye(m, s * 0.09, 0, 0, 0.055) }, (o, t) => { const u = t % 7; o.visible = u > 1.2 && !(u > 3 && u < 3.12); o.position.x += u > 4 ? 0.09 : -0.07; o.scale.y = 1 }), part([0.35, 2.76, -0.3], m => { m.tri([0, 0.16, 0], [0, 0, 0], [0.34, 0.07, 0], RED); m.tri([0, 0, 0], [0, 0.16, 0], [0.34, 0.07, 0], RED) }, (o, t) => { o.rotation.y = Math.sin(t * 1.6) * 0.5 }), ...puffs(2, [-1.25, 2.2, -0.2], 0.5, 0.045, hex('#e8eef0'), 3, 0.12)],
  },
  // The shop's seal, with the shop's largest die. One tile.
  'tide seal': {
    still(m, of) { m.tube([0, 0, 0], [0, 0.34, 0], 0.42, 0.36, 14, of.cloth); m.tube([0, 0.34, 0], [0, 0.38, 0], 0.39, 0.39, 14, CREAM); for (let i = 0; i < 7; i++) { const a = (i / 7) * TAU + 0.2; m.tube([Math.cos(a) * 0.42, 0.02, Math.sin(a) * 0.42], [Math.cos(a) * 0.37, 0.34, Math.sin(a) * 0.37], 0.022, 0.022, 4, CREAM) } },
    parts: () => { const c = hex('#6f7f94'), pale = hex('#b8c4d0'), nod = (t: number) => Math.sin(t * 1.4) * 0.05; return [
      part([0, 0.38, 0], m => { m.soft(0, 0.16, -0.06, 0.26, 0.19, 0.32, c, mid); m.tube([0, 0.2, 0.04], [0, 0.62, 0.08], 0.21, 0.13, 10, c); m.soft(0, 0.32, 0.14, 0.13, 0.22, 0.1, pale, mid); for (const s of [-1, 1]) m.soft(s * 0.08, 0.1, -0.38, 0.09, 0.03, 0.12, lit(c, 0.8), mid) }, (o, t) => { o.rotation.z = nod(t) * 0.5 }),
      ...[-1, 1].map(s => part([s * 0.19, 0.62, 0.1], m => { m.soft(s * 0.09, -0.08, 0.04, 0.13, 0.05, 0.08, lit(c, 0.85), mid) }, (o, t) => { const u = t % 8; o.rotation.z = u > 6 ? s * (0.5 + Math.sin(t * 16) * 0.45) : 0 })),
      part([0, 1.04, 0.1], m => { m.soft(0, 0.03, 0, 0.17, 0.16, 0.17, c, mid); m.soft(0, 0.05, 0.14, 0.1, 0.075, 0.08, pale, mid); m.soft(0, 0.1, 0.21, 0.035, 0.03, 0.025, INK, mid); for (const s of [-1, 1]) { m.soft(s * 0.085, 0.1, 0.12, 0.035, 0.04, 0.03, INK, mid); m.box(s * 0.085 + 0.005, 0.115, 0.146, 0.014, 0.014, 0.006, WHITE, 'glow'); for (const j of [0, 1]) m.box(s > 0 ? 0.07 : -0.19, 0.045 - j * 0.03, 0.19, 0.12, 0.008, 0.008, WHITE) } }, (o, t) => { o.position.x -= nod(t) * 0.35; o.rotation.z = nod(t); o.rotation.x = -0.4 }),
      part([0, 1.42, 0.2], m => { const pts = Array.from({ length: 5 }, (_, i): V3 => [Math.cos((i / 5) * TAU) * 0.17, 0.05, Math.sin((i / 5) * TAU) * 0.17]), low = Array.from({ length: 5 }, (_, i): V3 => [Math.cos(((i + 0.5) / 5) * TAU) * 0.17, -0.07, Math.sin(((i + 0.5) / 5) * TAU) * 0.17]), red = hex('#e04a3a'); for (let i = 0; i < 5; i++) { const j = (i + 1) % 5; m.tri(pts[j], pts[i], [0, 0.18, 0], lit(red, 1.15)); m.tri(pts[i], pts[j], low[i], red); m.tri(low[j], low[i], pts[j], lit(red, 0.85)); m.tri(low[i], low[j], [0, -0.2, 0], lit(red, 0.7)) } }, (o, t) => { const hop = t % 8 > 6 ? Math.abs(Math.sin((t % 8 - 6) * Math.PI)) * 0.22 : 0; o.position.x -= nod(t) * 0.5; o.position.y += hop; o.rotation.y = t * 1.3 }),
    ] },
  },
  // A claw over a heap of prizes. It has never held on to anything. One tile.
  'tide claw': {
    still(m, of, r) {
      m.box(-0.45, 0, -0.38, 0.9, 0.66, 0.8, of.cloth); m.box(-0.48, 0.66, -0.4, 0.96, 0.05, 0.84, BRASS); m.box(-0.32, 0.1, 0.42, 0.3, 0.24, 0.02, INK); m.box(0.06, 0.34, 0.42, 0.28, 0.16, 0.06, BRASS); m.tube([0.2, 0.5, 0.45], [0.2, 0.62, 0.48], 0.014, 0.014, 4, IRON); m.soft(0.2, 0.64, 0.48, 0.04, 0.04, 0.04, RED, mid, 0, undefined, 14, 1)
      m.box(-0.43, 0.71, -0.36, 0.86, 1.0, 0.02, hex('#2f8fb4'), 'glow'); for (let i = 0; i < 15; i++) { const x = -0.32 + r() * 0.64, z = -0.24 + r() * 0.5, c = some(r, [PINK, YELLOW, hex('#8fd0a0'), CORAL, hex('#b89ae0'), WHITE]); m.soft(x, 0.76 + r() * 0.12, z, 0.085, 0.08, 0.08, c, mid); for (const s of [-1, 1]) m.box(x + s * 0.03 - 0.008, 0.79 + r() * 0.05, z + 0.075, 0.016, 0.02, 0.01, INK) }
      for (const x of [-0.45, 0.39]) for (const z of [-0.38, 0.36]) m.box(x, 0.71, z, 0.06, 1.02, 0.06, BRASS); m.box(-0.5, 1.73, -0.42, 1, 0.3, 0.88, of.cloth); m.box(-0.52, 1.71, -0.44, 1.04, 0.04, 0.92, BRASS); letters(m, 'GRAB', -long('GRAB', 0.036) / 2, 1.79, 0.466, 0.036, CREAM); for (let i = 0; i < 6; i++) m.box(-0.44 + i * 0.165, 2.03, 0.38, 0.05, 0.05, 0.05, i % 2 ? hex('#ffe27a') : hex('#ff8a6a'), 'glow')
    },
    parts: () => {
      const go = (t: number): [number, number, number] => { const n = Math.floor(t / 6), u = (t % 6) / 6, a = Math.sin(n * 2.4) * 0.24, b = Math.sin((n + 1) * 2.4) * 0.24, w = Math.min(1, u * 3), down = u < 0.38 ? 0 : u < 0.55 ? (u - 0.38) / 0.17 : u < 0.62 ? 1 : u < 0.82 ? 1 - (u - 0.62) / 0.2 : 0; return [a + (b - a) * w, down, u > 0.6 && u < 0.72 ? 1 : 0] }
      return [
        part([0, 1.68, 0], m => { m.box(-0.012, -1, -0.012, 0.024, 1, 0.024, IRON) }, (o, t) => { const [x, d] = go(t); o.position.x += x; o.scale.y = 0.24 + d * 0.38 }),
        part([0, 1.42, 0], m => { m.soft(0, 0.02, 0, 0.07, 0.05, 0.07, BRASS, mid); for (let i = 0; i < 3; i++) { const a = (i / 3) * TAU + 0.5, c = Math.cos(a), s = Math.sin(a); bent(m, [[0, 0, 0], [c * 0.13, -0.05, s * 0.13], [c * 0.12, -0.16, s * 0.12], [c * 0.04, -0.21, s * 0.04]], 0.02, 0.014, IRON, 4) } }, (o, t) => { const [x, d] = go(t); o.position.x += x; o.position.y -= d * 0.38 }),
        part([0, 1.24, 0], m => { m.soft(0, 0, 0, 0.085, 0.08, 0.08, hex('#8fd0f0'), mid); for (const s of [-1, 1]) m.box(s * 0.03 - 0.008, 0.01, 0.078, 0.016, 0.02, 0.01, INK) }, (o, t) => { const [x, d, held] = go(t); o.visible = !!held; o.position.x += x; o.position.y -= d * 0.38 }),
        pane([0, 0.71, 0.4], 0.84, 1.0, 0.02, 0.12),
      ]
    },
  },
  // The bell in which one goes down to look for what has fallen between the planks. It stands over a pool of four tiles by three, which its land cuts out of the floor.
  'tide bell': {
    still(m, of) {
      for (const s of [-1, 1]) { m.tube([s * 1.95, 0, -1.6], [s * 1.75, 2.75, -1.6], 0.09, 0.075, 7, PILE); m.tube([s * 1.86, 1.2, -1.6], [s * 1.1, 2.7, -1.6], 0.05, 0.05, 6, PILE) } m.box(-1.95, 2.7, -1.7, 3.9, 0.14, 0.2, of.dark); m.box(-0.09, 2.72, -1.7, 0.18, 0.16, 2.0, of.dark); m.box(-0.05, 2.2, -1.62, 0.1, 0.55, 0.1, of.dark); hoop(m, 0, 2.66, 0.02, 0.12, 0.035, IRON, false, 10)
      // The winch, and a list of what has come up so far.
      m.box(-1.99, 0.62, -1.56, 0.3, 0.32, 0.3, of.dark); hoop(m, -1.84, 0.78, -1.2, 0.27, 0.025, BRASS, false, 14); for (let i = 0; i < 3; i++) { const a = (i / 3) * Math.PI; m.tube([-1.84 - Math.cos(a) * 0.27, 0.78 - Math.sin(a) * 0.27, -1.2], [-1.84 + Math.cos(a) * 0.27, 0.78 + Math.sin(a) * 0.27, -1.2], 0.016, 0.016, 4, BRASS) }
    },
    parts: () => {
      // It hangs, goes down, stays there for a while, and comes up again with what there was.
      const low = (t: number) => { const u = (t % 18) / 18, s = (a: number) => a * a * (3 - 2 * a); return u < 0.34 ? 0 : u < 0.46 ? s((u - 0.34) / 0.12) : u < 0.7 ? 1 : u < 0.84 ? 1 - s((u - 0.7) / 0.14) : 0 }, deep = 2.35
      return [
        part([0, 2.66, 0], m => { for (let i = 0; i < 6; i++) m.tube([0, -i / 6, 0], [0, -(i + 0.55) / 6, 0], 0.035, 0.035, 4, IRON); m.tube([0, 0, 0], [0, -1, 0], 0.012, 0.012, 4, BRASS) }, (o, t) => { o.scale.y = 0.62 + low(t) * deep }),
        part([0, 0.72, 0], m => { const c = hex('#c8804a'); turned(m, [[0.72, 0], [0.7, 0.1], [0.62, 0.5], [0.5, 0.86], [0.28, 1.08], [0.1, 1.16]], c, 18); m.tube([0, -0.03, 0], [0, 0.06, 0], 0.75, 0.75, 18, BRASS); m.tube([0, 0.62, 0], [0, 0.68, 0], 0.6, 0.585, 18, BRASS); m.tube([0, 1.14, 0], [0, 1.3, 0], 0.06, 0.05, 8, BRASS); for (let i = 0; i < 5; i++) { const a = Math.PI / 2 + ((i - 2) / 5) * TAU; roundel(m, a, 0.36, 0.672, 0.16, BRASS); roundel(m, a, 0.36, 0.682, 0.12, hex('#ffe08a'), true) } for (let i = 0; i < 12; i++) { const a = (i / 12) * TAU; m.soft(Math.cos(a) * 0.76, 0.015, Math.sin(a) * 0.76, 0.028, 0.028, 0.028, lit(BRASS, 1.3), mid, 0, undefined, 14, 1) } }, (o, t) => { o.position.y -= low(t) * deep; o.rotation.y = Math.sin(t * 0.5) * 0.2; o.rotation.z = Math.sin(t * 1.1) * 0.025 }),
        part([0.42, 0.72, 0.42], m => { m.tube([0, 0, 0], [0, -0.16, 0], 0.01, 0.01, 4, ROPE); m.tube([0, -0.16, 0], [0, -0.34, 0], 0.075, 0.07, 7, hex('#5a3a2a')); m.soft(0.05, -0.37, 0, 0.13, 0.06, 0.07, hex('#5a3a2a'), mid) }, (o, t) => { const d = low(t); o.visible = (t % 36 < 18 ? t % 18 > 12 : t % 18 < 6); o.position.y -= d * deep; o.rotation.z = Math.sin(t * 2.2) * 0.2 }),
        ...[0, 1, 2, 3].map(i => part([Math.sin(i * 2.4) * 0.4, -0.2, Math.cos(i * 2.4) * 0.3], m => m.soft(0, 0, 0, 0.1, 0.05, 0.1, hex('#d8f2f8'), mid), (o, t) => { const u = (t * 1.3 + i * 0.27) % 1; o.visible = low(t) > 0.75; o.scale.setScalar(0.3 + u); o.position.x += Math.sin(t + i) * 0.05 })),
      ]
    },
  },
  // A pool with a rim to lean on, and things in it that don't mind. Three tiles by two.
  'tide pool': {
    still(m, _, r) {
      const ring = (k: number, y: number, c: RGB, skin?: 'glow') => disc(m, 0, y, 0, 1.32 * k, c, skin, 26, 0.84 * k), n = 22, at = (i: number, k: number, y: number): V3 => { const a = (i / n) * TAU; return [Math.cos(a) * 1.32 * k, y, Math.sin(a) * 0.84 * k] }
      for (let i = 0; i < n; i++) { const c = lit(hex('#8f9ea2'), 0.86 + r() * 0.26), a = at(i, 1.06, 0), b = at(i + 1, 1.06, 0), d = at(i + 1, 1, 0.42), e = at(i, 1, 0.42); m.quad(b, a, e, d, c); m.quad(d, e, at(i, 0.84, 0.42), at(i + 1, 0.84, 0.42), lit(c, 1.2)); m.quad(at(i, 0.84, 0.42), at(i, 0.84, 0.2), at(i + 1, 0.84, 0.2), at(i + 1, 0.84, 0.42), lit(c, 0.7)) }
      ring(0.85, 0.3, hex('#2a7ea0'), 'glow'); ring(0.66, 0.304, hex('#2f8cae'), 'glow'); ring(0.4, 0.308, hex('#3a9cba'), 'glow')
      for (const [x, z, c] of [[-0.62, 0.2, CORAL], [0.3, 0.34, YELLOW], [0.7, -0.16, hex('#b87ad0')]] as [number, number, RGB][]) for (let i = 0; i < 5; i++) { const a = (i / 5) * TAU + x; m.tube([x, 0.33, z], [x + Math.cos(a) * 0.17, 0.32, z + Math.sin(a) * 0.17], 0.05, 0.018, 5, c) }
      for (const [x, z] of [[-0.3, -0.36], [0.16, -0.4], [-0.82, -0.12]]) { m.soft(x, 0.32, z, 0.13, 0.09, 0.1, hex('#6a7a84'), r, 0.15); for (let i = 0; i < 7; i++) { const a = (i / 7) * TAU; m.tube([x, 0.38, z], [x + Math.cos(a) * 0.08, 0.5, z + Math.sin(a) * 0.08], 0.016, 0.008, 3, i % 2 ? PINK : hex('#9af0c8')) } }
      board(m, 'BE GENTLE', 0, 0.1, 0.9, 0.024, CREAM, hex('#24507a'))
    },
    parts: () => [part([0, 0.325, 0], m => { const c = hex('#7a6a8a'); m.quad([-0.02, 0, 0.24], [0.26, 0.02, 0], [-0.02, 0, -0.24], [-0.24, 0.02, 0], c); m.tube([-0.2, 0.01, 0], [-0.52, 0, 0], 0.018, 0.004, 4, c); for (const s of [-1, 1]) { m.box(0.12, 0.012, s * 0.05 - 0.012, 0.03, 0.03, 0.024, INK); m.box(-0.06, 0.012, s * 0.09 - 0.02, 0.05, 0.006, 0.04, lit(c, 1.35)) } }, (o, t) => { const a = t * 0.4; o.position.x += Math.cos(a) * 0.56; o.position.z += Math.sin(a) * 0.3; o.rotation.y = -a - Math.PI / 2; o.rotation.x = Math.sin(t * 3) * 0.12 }), part([0.95, 0.45, 0.5], m => crab(m, 0.55), (o, t) => { o.rotation.y = 0.5 + Math.sin(t * 0.7) * 0.3; o.position.y += Math.max(0, Math.sin(t * 2.1)) * 0.015 })],
  },
  // What came in on the beach. Two tiles, on the wall.
  'tide bottles': {
    still(m, of, r) {
      shelves(m, 2, of, [0.5, 1.02, 1.54], 1.98); for (const [y, n] of [[0.5, 6], [1.02, 6], [1.54, 5]]) for (let i = 0; i < n; i++) { const x = -0.72 + (i * 1.44) / (n - 1), k = 0.075 + r() * 0.02, h = 0.2 + r() * 0.08, c = some(r, [hex('#7fc8a8'), hex('#8ab8e0'), hex('#c8b878'), hex('#a8d8d0')]); m.tube([x, y, -0.1], [x, y + h, -0.1], k, k, 8, c); m.tube([x, y + h, -0.1], [x, y + h + 0.06, -0.1], k, 0.03, 8, lit(c, 1.15)); m.tube([x, y + h + 0.06, -0.1], [x, y + h + 0.13, -0.1], 0.028, 0.028, 6, lit(c, 1.2)); m.tube([x, y + h + 0.12, -0.1], [x, y + h + 0.17, -0.1], 0.026, 0.03, 6, hex('#b8814a')); m.box(x - 0.035, y + 0.04, -0.1 + k * 0.92, 0.07, h * 0.62, 0.012, CREAM) }
      // Below, letters that had no bottle.
      m.box(-0.8, 0.02, -0.3, 0.72, 0.34, 0.38, OAK); for (let i = 0; i < 9; i++) m.box(-0.76 + i * 0.07, 0.1, -0.2 + (i % 3) * 0.05, 0.05, 0.36 + r() * 0.06, 0.16, i % 2 ? CREAM : WHITE); m.soft(0.42, 0.14, -0.08, 0.3, 0.14, 0.2, SAND, r, 0.1); m.tube([0.3, 0.24, -0.04], [0.6, 0.34, 0.02], 0.07, 0.06, 8, hex('#7fc8a8')); board(m, 'READ ME', 0, 2.08, -0.3, 0.026, CREAM, hex('#24507a'))
    },
  },
  // Pots that were let down for lobsters. Two tiles, on the wall.
  'tide pots': {
    still(m, _, r) {
      const pot = (x: number, y: number, z: number, k: number) => { m.box(x - 0.34 * k, y, z - 0.22 * k, 0.68 * k, 0.04, 0.44 * k, OAK); for (let i = 0; i < 4; i++) { const u = x + (-0.32 + i * 0.213) * k; for (let j = 0; j < 6; j++) { const a = (j / 6) * Math.PI, b = ((j + 1) / 6) * Math.PI; m.tube([u, y + 0.04 + Math.sin(a) * 0.36 * k, z + Math.cos(a) * 0.21 * k], [u, y + 0.04 + Math.sin(b) * 0.36 * k, z + Math.cos(b) * 0.21 * k], 0.018, 0.018, 4, OAK) } } for (const a of [0.5, 1.2, 1.9, 2.6]) m.tube([x - 0.32 * k, y + 0.04 + Math.sin(a) * 0.36 * k, z + Math.cos(a) * 0.21 * k], [x + 0.32 * k, y + 0.04 + Math.sin(a) * 0.36 * k, z + Math.cos(a) * 0.21 * k], 0.01, 0.01, 3, ROPE); for (let i = 0; i < 6; i++) m.box(x + (-0.24 + r() * 0.44) * k, y + 0.05 + r() * 0.05, z + (-0.1 + r() * 0.2) * k, 0.075, 0.075, 0.075, some(r, PACKS)) }
      pot(-0.42, 0, -0.08, 1.05); pot(0.42, 0, -0.1, 1.05); pot(0.02, 0.42, -0.12, 1.05)
      // Floats on a rail, each in its owner's colors.
      m.box(-0.86, 1.96, -0.4, 1.72, 0.09, 0.05, OAK); for (let i = 0; i < 5; i++) { const x = -0.7 + i * 0.35, c = PACKS[(i * 3 + 1) % 7], y = 1.42 + (i % 2) * 0.12; m.tube([x, 2.0, -0.32], [x, y + 0.36, -0.28], 0.012, 0.012, 4, ROPE); m.tube([x, y, -0.28], [x, y + 0.12, -0.28], 0.05, 0.1, 9, c); m.tube([x, y + 0.12, -0.28], [x, y + 0.24, -0.28], 0.1, 0.1, 9, WHITE); m.tube([x, y + 0.24, -0.28], [x, y + 0.38, -0.28], 0.1, 0.04, 9, c) }
    },
    parts: () => [part([-0.42, 0.06, 0.02], m => { m.soft(0, 0.06, 0, 0.15, 0.06, 0.07, hex('#3a6ac0'), mid); for (const s of [-1, 1]) { m.tube([0.1, 0.06, s * 0.04], [0.22, 0.08, s * 0.08], 0.02, 0.02, 4, hex('#3a6ac0')); m.soft(0.26, 0.09, s * 0.08, 0.06, 0.035, 0.03, hex('#5a8ae0'), mid) } m.tube([-0.13, 0.05, 0], [-0.24, 0.03, 0], 0.045, 0.02, 5, hex('#2f58a8')) }, (o, t) => { o.position.x += Math.sin(t * 0.6) * 0.05; o.rotation.y = Math.sin(t * 0.43) * 0.5 })],
  },
}

/** How fast the lens goes round, for the beams that go with it. */
export const BEAM = 0.32
