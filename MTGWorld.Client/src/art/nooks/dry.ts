import { rng } from '../../world/rng.ts'
import { Model } from '../models.ts'
import { MOODS } from '../palette.ts'
import { hex, lit, mix, type RGB } from '../pixels.ts'
import { solidModel } from '../scenery.ts'

// The nooks on dry land (world/nooks), each from the middle of its ground: x is east, z south and y up, a tile to a unit.
// What moves of them is a model of its own, and is moved in render/nooks.

type V3 = [number, number, number]
const STONE = hex('#b9b4a6'), WOOD = hex('#8a6440'), DARK = hex('#2a2230'), IRON = hex('#4b4a55'), GOLD = hex('#e2b33c'), CREAM = hex('#f2e9d4')
/** A curved thing, from one end to the other, thinning as it goes. */
export function bent(m: Model, at: (t: number) => V3, r0: number, r1: number, n: number, sides: number, c: (t: number) => RGB) {
  for (let i = 0; i < n; i++) m.tube(at(i / n), at((i + 1) / n), r0 + (r1 - r0) * (i / n), r0 + (r1 - r0) * ((i + 1) / n), sides, c(i / n))
}
/** A flat round thing lying on the ground or on a table. */
export const disc = (m: Model, x: number, y: number, z: number, r: number, h: number, c: RGB, sides = 12) => m.tube([x, y, z], [x, y + h, z], r, r, sides, c)

// ——— The Garden of Good Manners ———

export function gardenModel(): Model {
  const m = new Model(), r = rng(41), leaf = hex('#6f9a3c'), pave = hex('#d8cfb8')
  const hedge = (x: number, z: number, w: number, d: number, h = 0.86) => {
    m.box(x, 0, z, w, h, d, lit(leaf, 0.86))
    m.box(x + 0.05, h, z + 0.05, w - 0.1, 0.06, d - 0.1, lit(leaf, 1.12))
    // Clipped, but by somebody in a hurry: a leaf stands out here and there.
    for (let i = 0; i < (w + d) * 13; i++) { const s = r() < 0.5; m.box(s ? x + r() * (w - 0.1) : x + (r() < 0.5 ? -0.02 : w - 0.06), 0.1 + r() * (h - 0.2), s ? z + d - 0.05 : z + r() * (d - 0.1), 0.1 + r() * 0.07, 0.08 + r() * 0.04, 0.09, lit(leaf, 0.72 + r() * 0.5)) }
    for (let i = 0; i < w * d * 9; i++) m.box(x + 0.03 + r() * (w - 0.2), h + 0.02, z + 0.03 + r() * (d - 0.18), 0.14, 0.03 + r() * 0.05, 0.12, lit(leaf, 0.95 + r() * 0.35))
  }
  hedge(-4.35, -4.35, 8.7, 0.62); hedge(-4.35, -3.7, 0.62, 4.1); hedge(3.73, -3.7, 0.62, 4.1)
  // At the ends of the hedge, what the gardeners are proudest of: a bird, a teacup, a bird that has seen the teacup.
  const bird = (x: number, z: number, s: number) => {
    m.tube([x, 0.86, z], [x, 1.12, z], 0.07, 0.07, 6, lit(leaf, 0.7))
    m.soft(x, 1.3, z, 0.3, 0.22, 0.2, leaf, r); m.soft(x + 0.24 * s, 1.56, z, 0.13, 0.14, 0.13, lit(leaf, 1.08), r); m.tube([x + 0.34 * s, 1.56, z], [x + 0.5 * s, 1.53, z], 0.05, 0, 5, lit(leaf, 1.25))
    m.tube([x - 0.2 * s, 1.34, z], [x - 0.56 * s, 1.62, z], 0.12, 0.05, 6, lit(leaf, 0.92))
  }
  bird(-4.02, 0.05, 1); bird(4.02, 0.05, -1)
  m.tube([0, 0.86, -4.04], [0, 1.0, -4.04], 0.2, 0.12, 8, lit(leaf, 0.8)); m.tube([0, 1.0, -4.04], [0, 1.42, -4.04], 0.2, 0.36, 10, leaf); m.tube([0, 1.42, -4.04], [0, 1.45, -4.04], 0.36, 0.36, 10, lit(leaf, 1.2))
  bent(m, t => [0.34 + Math.sin(t * Math.PI) * 0.2, 1.34 - t * 0.24, -4.04], 0.05, 0.05, 6, 5, () => lit(leaf, 0.95))
  for (const x of [-2.1, 2.1]) for (const [y, s] of [[1.08, 0.27], [1.44, 0.2], [1.72, 0.12]]) m.soft(x, y, -4.04, s, s, s, lit(leaf, 0.9 + y * 0.12), r)
  // Paving, with thyme in the joints, and a bed on either hand.
  for (let z = -3; z <= 3; z++) for (const x of [-0.5, 0.5]) { if (z === -2) continue; const g = r() * 0.05; m.box(x - 0.44 + g, -0.02, z - 0.44, 0.86 - g, 0.05, 0.86 - r() * 0.06, lit(pave, 0.9 + r() * 0.14)) }
  for (const s of [-1, 1]) {
    m.box(s * 2.05 - 0.62, -0.02, -3.1, 1.24, 0.09, 0.62, hex('#6a4c33')); m.box(s * 2.05 - 0.66, -0.02, -2.5, 1.32, 0.12, 0.06, lit(STONE, 0.95))
    for (let i = 0; i < 15; i++) { const x = s * 2.05 - 0.54 + (i % 5) * 0.27, z = -3.0 + Math.floor(i / 5) * 0.2, h = 0.22 + r() * 0.1, c = hex(['#fff3d0', '#f3c74a', '#ec8f6a'][(i + (s > 0 ? 1 : 0)) % 3]); m.tube([x, 0, z], [x, h, z], 0.02, 0.02, 4, leaf); m.soft(x, h + 0.04, z, 0.075, 0.06, 0.075, c, r) }
  }
  // Where each of the four belongs.
  for (const [x, z] of [[-2.7, -1.9], [2.7, -1.9], [-2.7, 1.3], [2.7, 1.3]]) { disc(m, x, -0.02, z, 0.42, 0.07, lit(STONE, 0.92), 10); disc(m, x, 0.05, z, 0.33, 0.03, lit(STONE, 1.08), 10) }
  return m
}
/** The plinth, with a bronze plate, and a stone watering can that a real robin has taken. */
export function plinthModel(): Model {
  const m = new Model(), r = rng(12)
  m.box(-0.52, 0, -2.42, 1.04, 0.14, 0.84, lit(STONE, 0.92)); m.box(-0.42, 0.14, -2.32, 0.84, 0.62, 0.64, STONE); m.box(-0.5, 0.76, -2.4, 1, 0.1, 0.8, lit(STONE, 1.1))
  m.box(-0.3, 0.28, -1.69, 0.6, 0.36, 0.03, hex('#a97f3d')); for (let i = 0; i < 4; i++) m.box(-0.23, 0.55 - i * 0.075, -1.665, 0.46 - (i % 2) * 0.12, 0.028, 0.01, hex('#5a4020'))
  m.tube([0, 0.86, -2], [0, 1.24, -2], 0.22, 0.19, 9, lit(STONE, 1.02)); m.tube([0.16, 0.96, -2], [0.46, 1.3, -2], 0.05, 0.035, 6, STONE); m.tube([0.44, 1.28, -2], [0.51, 1.34, -2], 0.07, 0.09, 7, STONE)
  bent(m, t => [-0.18 - Math.sin(t * Math.PI) * 0.22, 0.94 + t * 0.32, -2], 0.035, 0.035, 6, 5, () => STONE)
  for (let i = 0; i < 7; i++) m.tube([Math.cos(i) * 0.15, 1.22, -2 + Math.sin(i) * 0.15], [Math.cos(i * 1.7) * 0.24, 1.3, -2 + Math.sin(i * 1.7) * 0.22], 0.012, 0.01, 3, hex('#8a6a3c'))
  m.soft(0.02, 1.33, -1.98, 0.09, 0.09, 0.11, hex('#6e5138'), r); m.soft(0.02, 1.32, -1.9, 0.065, 0.07, 0.05, hex('#e0673a'), r); m.soft(0.02, 1.44, -1.95, 0.065, 0.06, 0.065, hex('#6e5138'), r); m.tube([0.02, 1.44, -1.9], [0.02, 1.44, -1.83], 0.018, 0, 4, hex('#e8b04a'))
  return m
}
/** One of the four gardeners, turned to the south: as it was made, on tiptoe, and with a hand held out. */
export function gardenerModel(which: number, pose: number): Model {
  const m = new Model(), r = rng(which * 7 + 3), c = lit(hex('#c4c0b4'), 0.94 + which * 0.035), moss = hex('#8b9a62'), lean = pose === 0 ? 0 : 0.13, up = pose === 1 ? 0.06 : 0
  const wide = [0.21, 0.27, 0.18, 0.23][which], tall = [1, 0.88, 1.12, 0.95][which]
  // Boots, and up on the toes of them when creeping.
  for (const s of [-1, 1]) { const f = pose === 1 ? s * 0.13 : 0; m.box(s * 0.1 - 0.065, up * (s > 0 ? 1 : 0.3), -0.06 + f, 0.13, 0.12, 0.2, lit(c, 0.82)); m.tube([s * 0.1, 0.1 + up, 0.0 + f], [s * 0.07, 0.42 * tall + up, lean * 0.4], 0.055, 0.075, 6, lit(c, 0.9)) }
  const hip: V3 = [0, 0.36 * tall + up, lean * 0.3], neck: V3 = [0, 0.94 * tall + up, lean * 1.5]
  m.tube(hip, [0, 0.62 * tall + up, lean * 0.8], wide * 0.98, wide * 0.86, 9, c); m.tube([0, 0.62 * tall + up, lean * 0.8], neck, wide * 0.86, 0.1, 9, lit(c, 1.04))
  // An apron, with a pocket and what is in it.
  m.box(-wide * 0.62, 0.36 * tall + up, wide * 0.78 + lean * 0.5, wide * 1.24, 0.3, 0.05, lit(c, 1.1)); m.box(-wide * 0.35, 0.44 * tall + up, wide * 0.78 + lean * 0.5 + 0.05, wide * 0.7, 0.12, 0.03, lit(c, 0.9))
  const hy = neck[1] + 0.13, hz = neck[2] + 0.03
  m.soft(0, hy, hz, 0.13, 0.15, 0.13, lit(c, 1.05), r); m.soft(0, hy - 0.01, hz + 0.13, 0.028, 0.035, 0.03, c, r)
  for (const s of [-1, 1]) m.box(s * 0.05 - 0.016, hy + 0.02, hz + 0.112, 0.032, pose ? 0.045 : 0.018, 0.02, lit(c, 0.5))
  if (pose) m.box(-0.035, hy - 0.075, hz + 0.11, 0.07, 0.016, 0.02, lit(c, 0.55))
  // Each in a hat of their own.
  if (which === 0) { disc(m, 0, hy + 0.07, hz, 0.25, 0.03, lit(c, 0.94)); m.tube([0, hy + 0.1, hz], [0, hy + 0.22, hz], 0.14, 0.12, 9, c) }
  else if (which === 1) m.tube([0, hy + 0.06, hz], [0.05, hy + 0.4, hz - 0.08], 0.15, 0.02, 8, lit(c, 0.92))
  else if (which === 2) { m.soft(0, hy + 0.12, hz - 0.04, 0.15, 0.08, 0.15, lit(c, 0.92), r); m.soft(0.1, hy + 0.17, hz - 0.1, 0.07, 0.07, 0.07, lit(c, 0.92), r) }
  else { for (let i = 0; i < 6; i++) m.soft(Math.cos(i) * 0.1, hy + 0.1 + (i % 2) * 0.05, hz - 0.03 + Math.sin(i) * 0.09, 0.075, 0.065, 0.075, lit(c, 0.92), r) }
  const sh = 0.8 * tall + up, arm = (s: number, elbow: V3, hand: V3) => { m.tube([s * wide * 0.8, sh, lean * 1.2], elbow, 0.055, 0.05, 6, lit(c, 0.96)); m.tube(elbow, hand, 0.048, 0.04, 6, lit(c, 1.02)); m.soft(...hand, 0.05, 0.05, 0.05, lit(c, 1.08), r) }
  if (pose === 0) { arm(-1, [-wide - 0.14, sh - 0.2, 0.08], [-wide - 0.05, sh - 0.3, 0.26]); arm(1, [wide + 0.13, sh - 0.18, 0.06], [wide + 0.08, sh - 0.22, 0.26]) }
  else if (pose === 1) { arm(-1, [-wide - 0.1, sh - 0.02, 0.26], [-wide - 0.02, sh - 0.12, 0.44]); arm(1, [wide + 0.1, sh + 0.02, 0.24], [wide, sh + 0.0, 0.46]) }
  else { arm(-1, [-wide - 0.12, sh - 0.18, 0.1], [-wide + 0.1, sh - 0.12, 0.28]); arm(1, [wide + 0.02, sh - 0.02, 0.3], [0.08, sh + 0.02, 0.58]) }
  // What they work with, which they don't put down for anybody.
  const hx = pose === 2 ? -wide + 0.1 : -wide - 0.04, h2 = pose === 1 ? sh - 0.12 : sh - 0.28, z2 = pose === 1 ? 0.44 : 0.28
  if (which === 0) { m.tube([hx, h2, z2], [hx - 0.1, h2 + 0.34, z2 + 0.08], 0.02, 0.012, 4, lit(c, 0.8)); m.tube([hx, h2, z2], [hx + 0.08, h2 + 0.34, z2 + 0.08], 0.02, 0.012, 4, lit(c, 0.8)) }
  else if (which === 1) { m.tube([hx, h2 - 0.18, z2], [hx, h2 - 0.02, z2], 0.1, 0.09, 8, lit(c, 0.86)); m.tube([hx, h2 - 0.14, z2 + 0.08], [hx, h2 + 0.02, z2 + 0.24], 0.025, 0.02, 5, lit(c, 0.86)) }
  else if (which === 2) { m.tube([hx, 0.02 + up, z2], [hx, h2 + 0.5, z2], 0.02, 0.02, 5, lit(c, 0.8)); m.box(hx - 0.15, h2 + 0.48, z2 - 0.02, 0.3, 0.04, 0.04, lit(c, 0.8)); for (let i = 0; i < 5; i++) m.box(hx - 0.14 + i * 0.063, h2 + 0.52, z2 - 0.01, 0.02, 0.09, 0.02, lit(c, 0.8)) }
  else { disc(m, hx, h2 - 0.1, z2, 0.14, 0.1, lit(c, 0.84), 9); for (let i = 0; i < 4; i++) m.soft(hx + Math.cos(i * 1.6) * 0.06, h2 + 0.02, z2 + Math.sin(i * 1.6) * 0.06, 0.055, 0.05, 0.055, lit(c, 1.1), r) }
  // Moss on whatever of them doesn't move much.
  m.soft(-wide * 0.6, sh + 0.02, lean - 0.04, 0.09, 0.03, 0.08, moss, r); m.soft(0.06, 0.02, -0.08, 0.1, 0.03, 0.07, moss, r)
  return m
}

// ——— The Stair in the Reeds ———

export function stairModel(): Model {
  const m = new Model(), r = rng(8), turf = lit(MOODS[2].ground[1], 0.95), stone = hex('#77727f')
  m.soft(0, 0.1, -0.75, 1.45, 1.28, 1.05, turf, r, 0.12, lit(MOODS[2].ground[2], 1.02)); m.soft(-1.05, 0, -0.2, 0.62, 0.62, 0.7, lit(turf, 0.92), r); m.soft(1.05, 0, -0.25, 0.6, 0.7, 0.68, lit(turf, 0.95), r)
  // The way in: two posts and a lintel, and in it the dark, with steps going down.
  m.box(-0.66, 0, 0.1, 0.26, 1.16, 0.34, stone, 'brick'); m.box(0.4, 0, 0.1, 0.26, 1.16, 0.34, lit(stone, 0.94), 'brick'); m.box(-0.8, 1.16, 0.04, 1.6, 0.26, 0.44, lit(stone, 1.1))
  m.box(-0.4, 0, 0.04, 0.8, 1.16, 0.02, hex('#141a30'))
  for (let i = 0; i < 4; i++) m.box(-0.4, 0.01, 0.42 - i * 0.12, 0.8, 0.075 - i * 0.018, 0.12, mix(lit(stone, 1.12), hex('#1c2440'), i / 4))
  m.box(-0.46, 0, 0.44, 0.92, 0.05, 0.4, lit(stone, 1.02))
  // A moon cut in the lintel, and moss that has been picked out of it.
  bent(m, t => { const a = 0.6 + t * 4.1; return [Math.cos(a) * 0.1 + 0.02, 1.29 + Math.sin(a) * 0.1, 0.49] }, 0.012, 0.012, 8, 4, () => hex('#e9eeff'))
  for (const [x, z, s] of [[-0.95, 0.62, 0.17], [0.92, 0.7, 0.13], [1.25, 0.4, 0.2]]) m.soft(x, 0.05, z, s, s * 0.7, s, stone, r, 0.3)
  return m
}
/** A tuft of reeds, to sway in one. */
export function reedsModel(n: number): Model {
  const m = new Model(), r = rng(n * 13 + 1), reed = hex('#7d8258')
  for (let i = 0; i < 11; i++) {
    const a = r() * 6.3, d = r() * 0.3, h = 0.8 + r() * 0.75, x = Math.cos(a) * d, z = Math.sin(a) * d * 0.7, l = (r() - 0.5) * 0.3, c = lit(reed, 0.8 + r() * 0.45)
    m.tube([x, 0, z], [x + l * 0.4, h * 0.6, z], 0.022, 0.017, 4, c); m.tube([x + l * 0.4, h * 0.6, z], [x + l, h, z], 0.017, 0.007, 4, lit(c, 1.12))
    if (i % 3 === 0) { m.tube([x + l * 0.72, h * 0.8, z], [x + l * 0.95, h * 0.97, z], 0.045, 0.04, 6, hex('#5d3c2a')) }
  }
  return m
}

// ——— The Curtain ———

export function cliffModel(): Model {
  const m = new Model(), r = rng(77), rock = hex('#9b5b47'), wet = hex('#6b4240')
  const crag = (x: number, y: number, z: number, a: number, b: number, c: number, f: number, col = rock) => m.soft(x, y, z, a, b, c, lit(col, f), r, 0.34, undefined, 24)
  crag(-2.5, 0.7, -0.75, 1.15, 1.5, 0.95, 0.96); crag(2.45, 0.6, -0.7, 1.2, 1.35, 0.95, 1.02); crag(-1.35, 1.4, -0.95, 1.0, 1.9, 0.75, 1.02); crag(1.4, 1.3, -1, 1.02, 2.0, 0.75, 0.94)
  crag(-0.95, 0.4, 0.05, 0.42, 0.9, 0.5, 0.9); crag(1.0, 0.45, 0, 0.45, 1.0, 0.5, 0.98); crag(-3.2, 0.2, 0.1, 0.55, 0.55, 0.5, 1.06); crag(3.2, 0.2, 0.05, 0.5, 0.6, 0.5, 0.9)
  crag(0, 2.75, -1.05, 1.25, 0.55, 0.62, 1.06)
  // The lip it comes over, and the hollow it comes down before.
  m.box(-0.62, 2.6, -0.62, 1.24, 0.18, 0.3, lit(wet, 1.1)); m.box(-0.66, 0, -0.5, 1.32, 2.62, 0.06, hex('#1d1420')); m.soft(-0.62, 1.35, -0.2, 0.16, 1.3, 0.3, wet, r, 0.3); m.soft(0.62, 1.35, -0.2, 0.17, 1.3, 0.3, wet, r, 0.3)
  // Ferns, where the spray gets to.
  for (const [x, y, z] of [[-0.98, 1.22, 0.32], [1.06, 1.36, 0.3], [-1.5, 0.1, 0.55], [1.62, 0.1, 0.5], [0.72, 2.92, -0.55], [-0.86, 2.95, -0.5]]) for (let i = 0; i < 7; i++) { const a = (i / 7) * 6.3 + x, l = 0.22 + r() * 0.12; bent(m, t => [x + Math.cos(a) * l * t, y + Math.sin(t * 2.2) * 0.17, z + Math.sin(a) * l * t], 0.035, 0.006, 3, 3, t => lit(hex('#7fae4a'), 0.8 + t * 0.4)) }
  // Around the pool: stones worn round.
  for (let i = 0; i < 11; i++) { const a = -0.25 + (i / 10) * (Math.PI + 0.5), s = 0.13 + r() * 0.07; m.soft(Math.cos(a) * 1.02, 0.02, 0.32 + Math.sin(a) * 0.5, s * 1.2, s * 0.8, s, lit(hex('#8f7a76'), 0.86 + r() * 0.28), r, 0.2) }
  return m
}

// ——— The Tree With a Doorbell ———

export function oakHouseModel(): Model {
  const m = new Model(), r = rng(5), bark = hex('#7a5a3c'), leaf = mix(MOODS[4].leaf, hex('#9cc24a'), 0.42), foot = hex('#5b7f38')
  // A trunk three people couldn't get their arms round, and its toes.
  m.tube([0, -0.05, -0.45], [0, 0.55, -0.45], 1.12, 0.92, 13, lit(bark, 0.9)); m.tube([0, 0.55, -0.45], [0.02, 1.75, -0.45], 0.92, 0.78, 13, bark); m.tube([0.02, 1.75, -0.45], [0, 2.2, -0.5], 0.78, 0.94, 13, lit(bark, 0.94))
  for (let i = 0; i < 9; i++) { const a = 0.35 + i * 0.7; if (Math.abs(a - Math.PI / 2) < 0.42) continue; m.tube([Math.cos(a) * 0.8, 0.42, -0.45 + Math.sin(a) * 0.8], [Math.cos(a) * 1.42, -0.04, -0.45 + Math.sin(a) * 1.2], 0.24, 0.07, 6, lit(bark, 0.8 + r() * 0.2)) }
  for (let i = 0; i < 15; i++) { const a = r() * Math.PI, y = 0.6 + r() * 0.9; if (Math.abs(a - Math.PI / 2) < 0.6) continue; m.tube([Math.cos(a) * 0.9, y, -0.45 + Math.sin(a) * 0.88], [Math.cos(a) * 0.86, y + 0.34, -0.45 + Math.sin(a) * 0.83], 0.035, 0.03, 4, lit(bark, 0.74)) }
  m.tube([0.5, 1.7, -0.4], [1.62, 2.18, -0.3], 0.26, 0.13, 7, bark); m.tube([-0.5, 1.75, -0.4], [-1.65, 2.3, -0.35], 0.28, 0.13, 7, lit(bark, 0.92))
  // The door, which is round at the top and has been painted every spring in another green.
  const door = hex('#3f8a62')
  m.box(-0.36, 0.05, 0.4, 0.72, 0.72, 0.12, lit(bark, 0.62)); m.tube([0, 0.77, 0.4], [0, 0.77, 0.52], 0.36, 0.36, 14, lit(bark, 0.62)); m.box(-0.29, 0.05, 0.5, 0.58, 0.72, 0.05, door); m.tube([0, 0.77, 0.5], [0, 0.77, 0.55], 0.29, 0.29, 14, lit(door, 1.08))
  for (const x of [-0.1, 0.09]) m.box(x, 0.07, 0.548, 0.02, 0.9, 0.012, lit(door, 0.7)); m.soft(0.2, 0.5, 0.58, 0.035, 0.035, 0.035, GOLD, r); m.box(-0.13, 0.62, 0.55, 0.26, 0.05, 0.015, GOLD)
  m.tube([0, 0.86, 0.545], [0, 0.86, 0.56], 0.09, 0.09, 9, hex('#ffdf96'), 'glow')
  // Doormat, scraper, and one umbrella that is the wrong umbrella.
  m.box(-0.34, 0, 0.66, 0.68, 0.035, 0.34, hex('#b98d4f')); m.box(-0.28, 0.03, 0.71, 0.56, 0.012, 0.24, hex('#d8b271'))
  m.tube([0.62, 0.02, 0.66], [0.56, 0.62, 0.5], 0.02, 0.05, 6, hex('#c23b4e')); m.tube([0.56, 0.62, 0.5], [0.55, 0.74, 0.47], 0.012, 0.012, 4, WOOD); bent(m, t => [0.55 + Math.sin(t * 3) * 0.05, 0.74 + Math.sin(t * 2) * 0.05, 0.47], 0.014, 0.014, 4, 4, () => WOOD)
  // Windows: one by the door, and a round one upstairs.
  const window_ = (x: number, y: number, z: number, s: number, turn: number) => { const c = Math.cos(turn), w = Math.sin(turn), at = (d: number): V3 => [x + w * d, y, z + c * d]; m.tube(at(0), at(0.07), s + 0.06, s + 0.05, 10, lit(bark, 0.6)); m.tube(at(0.04), at(0.085), s, s, 10, hex('#ffd98a'), 'glow'); const p = at(0.095); m.box(p[0] - s * c, p[1] - 0.013, p[2] - 0.01, s * 2 * c, 0.026, 0.02, lit(bark, 0.55)); m.box(p[0] - 0.013, p[1] - s, p[2] - 0.01, 0.026, s * 2, 0.02, lit(bark, 0.55)) }
  window_(-0.56, 0.86, 0.22, 0.15, -0.62); window_(0.24, 1.52, 0.3, 0.17, 0.28)
  // A chimney out of the crook of a bough, not quite upright.
  m.tube([1.05, 1.95, -0.32], [1.12, 3.02, -0.3], 0.11, 0.1, 8, IRON); m.tube([1.12, 3.0, -0.3], [1.12, 3.06, -0.3], 0.16, 0.16, 8, lit(IRON, 0.8)); m.tube([1.12, 3.12, -0.3], [1.12, 3.24, -0.3], 0.19, 0.01, 8, lit(IRON, 1.2)); for (const s of [-1, 1]) m.box(1.12 + s * 0.1 - 0.01, 3.05, -0.31, 0.02, 0.08, 0.02, IRON)
  // Its crown, open to the front so that the house shows.
  for (const [x, y, z, s] of [[-1.55, 2.55, -0.6, 0.86], [1.75, 2.45, -0.75, 0.78], [-0.75, 2.75, -0.35, 0.82], [0.3, 2.95, -0.6, 0.95], [-0.2, 3.35, -0.9, 0.95], [-1.15, 3.1, -1.0, 0.8], [1.05, 3.05, -1.25, 0.8], [2.2, 2.2, -0.4, 0.44], [-2.2, 2.3, -0.3, 0.5]]) m.blob(x, y, z, s, s * 0.74, s * 0.9, lit(leaf, 0.72 + y * 0.12), r, 0.13)
  for (let i = 0; i < 6; i++) { const x = -1.3 + i * 0.5, s = 0.045 + (i % 3) * 0.01; m.tube([x, 0, 0.75 + (i % 2) * 0.24 + (Math.abs(x) < 0.45 ? 0.6 : 0)], [x, 0.09, 0.75 + (i % 2) * 0.24 + (Math.abs(x) < 0.45 ? 0.6 : 0)], 0.025, 0.02, 5, CREAM); if (Math.abs(x) >= 0.45) m.soft(x, 0.1, 0.75 + (i % 2) * 0.24, s * 1.7, s, s * 1.7, hex('#d9533c'), r) }
  m.soft(-1.35, 0, 0.35, 0.3, 0.16, 0.2, foot, r)
  return m
}
/** The bell beside the door, on a spring; and one of the gloves and socks on the line, which are waiting to be missed. */
export function doorbellModel(): Model { const m = new Model(), r = rng(1); m.tube([0, 0, 0], [0, -0.05, 0], 0.012, 0.012, 4, IRON); m.tube([0, -0.05, 0], [0, -0.17, 0], 0.03, 0.085, 9, GOLD); m.soft(0, -0.19, 0, 0.026, 0.026, 0.026, IRON, r); m.tube([0, -0.2, 0], [0, -0.42, 0], 0.008, 0.008, 3, hex('#d8c8a0')); m.soft(0, -0.44, 0, 0.03, 0.03, 0.03, hex('#c23b4e'), r); return m }
export function lostModel(which: number): Model {
  const m = new Model(), c = hex(['#c23b4e', '#3f7fc0', '#e0b13c', '#6fae5a', '#b06fc0', '#e8e0d0'][which % 6]), r = rng(which)
  m.box(-0.02, -0.03, -0.015, 0.03, 0.07, 0.03, hex('#d9b77e'))
  if (which % 3 === 0) { m.box(-0.07, -0.2, -0.02, 0.13, 0.17, 0.04, c); for (let i = 0; i < 4; i++) m.box(-0.07 + i * 0.034, -0.29 - (i % 3 ? 0.02 : 0), -0.018, 0.028, 0.1, 0.036, lit(c, 0.94)); m.box(0.055, -0.2, -0.018, 0.05, 0.07, 0.036, c); m.box(-0.075, -0.06, -0.025, 0.14, 0.04, 0.05, lit(c, 1.3)) }
  else if (which % 3 === 1) { m.box(-0.05, -0.24, -0.02, 0.1, 0.21, 0.04, c); m.box(-0.05, -0.31, -0.02, 0.19, 0.08, 0.04, c); for (const y of [-0.09, -0.16]) m.box(-0.053, y, -0.023, 0.106, 0.03, 0.046, CREAM); m.box(0.1, -0.31, -0.022, 0.045, 0.08, 0.044, CREAM) }
  else { m.soft(0, -0.12, 0, 0.13, 0.1, 0.1, c, r); m.box(-0.14, -0.2, -0.1, 0.28, 0.05, 0.2, lit(c, 0.85)); m.soft(0, -0.01, 0, 0.04, 0.04, 0.04, CREAM, r) }
  return m
}

// ——— The Last Flower Bed ———

export function bedModel(): Model {
  const m = new Model(), r = rng(3), board = hex('#9a7550')
  m.box(-3.4, 0, -1.4, 6.8, 0.2, 0.8, hex('#4d3a30')); m.box(-3.5, 0, -0.62, 7, 0.27, 0.1, board); m.box(-3.5, 0, -1.48, 7, 0.27, 0.1, lit(board, 0.85)); m.box(-3.5, 0, -1.48, 0.1, 0.27, 0.96, lit(board, 0.92)); m.box(3.4, 0, -1.48, 0.1, 0.27, 0.96, board)
  for (let i = 0; i < 9; i++) { m.soft(-2.9 + i * 0.725, 0.2, -1, 0.2, 0.06, 0.18, hex('#6a4c3a'), r); m.box(-2.9 + i * 0.725 - 0.09, 0.2, -0.72, 0.18, 0.13, 0.02, hex('#d8c79c')); m.box(-2.9 + i * 0.725 - 0.05, 0.25 + (i % 2) * 0.02, -0.698, 0.1, 0.014, 0.006, hex('#6a5236')) }
  // A water butt, his shed, which is a crate, and a sign that he can't read, as nobody has told him it isn't true.
  m.tube([-3.9, 0, -0.95], [-3.9, 0.62, -0.95], 0.27, 0.3, 11, hex('#7d8793')); m.tube([-3.9, 0.2, -0.95], [-3.9, 0.25, -0.95], 0.31, 0.31, 11, lit(IRON, 1.1)); m.tube([-3.9, 0.55, -0.95], [-3.9, 0.6, -0.95], 0.26, 0.26, 11, hex('#7fc4e0'))
  m.tube([3.95, 0, -0.7], [3.95, 0.62, -0.7], 0.035, 0.03, 5, WOOD); m.box(3.55, 0.5, -0.69, 0.8, 0.36, 0.05, hex('#e6dcc0')); for (let i = 0; i < 3; i++) m.box(3.63, 0.77 - i * 0.09, -0.638, 0.62 - i * 0.14, 0.035, 0.008, hex('#8a4a3a'))
  return m
}
export function emptyPotModel(): Model { const m = new Model(); m.tube([0, 0, 0], [0, 0.24, 0], 0.13, 0.19, 9, hex('#c0714a')); m.tube([0, 0.22, 0], [0, 0.29, 0], 0.21, 0.22, 9, hex('#cf8358')); m.tube([0, 0.26, 0], [0, 0.295, 0], 0.17, 0.17, 9, hex('#3a2a26')); return m }
/** One of his flowers, each of another kind; the first is the tulip. */
export function flowerModel(i: number): Model {
  const m = new Model(), r = rng(i + 30), c = hex(['#e8413c', '#f6c23a', '#5f8fe8', '#f08ab8', '#ff8a3a', '#b678e0', '#fff4e0', '#e0457a', '#7fd0c0'][i]), green = hex('#5aa04a'), h = 0.46 + ((i * 7) % 5) * 0.05
  m.tube([0, 0, 0], [0.01, h, 0], 0.022, 0.016, 5, green)
  for (const s of [-1, 1]) bent(m, t => [s * t * 0.17, 0.05 + Math.sin(t * 2.4) * 0.2, 0.02], 0.045, 0.008, 4, 4, t => lit(green, 0.9 + t * 0.25))
  if (i === 0 || i === 7) { for (let k = 0; k < 6; k++) { const a = k * 1.047; m.soft(Math.cos(a) * 0.055, h + 0.08, Math.sin(a) * 0.055, 0.055, 0.12, 0.055, lit(c, k % 2 ? 0.9 : 1.08), r) } }
  else if (i === 1) { for (let k = 0; k < 11; k++) { const a = (k / 11) * 6.28; m.soft(Math.cos(a) * 0.14, h + 0.08 + Math.sin(a) * 0.14, 0.04, 0.05, 0.05, 0.02, c, r) } m.soft(0, h + 0.08, 0.05, 0.1, 0.1, 0.04, hex('#6a4326'), r) }
  else if (i === 5 || i === 2) { for (let k = 0; k < 9; k++) m.soft(Math.sin(k * 2.4) * 0.05, h - 0.12 + k * 0.045, Math.cos(k * 2.4) * 0.05, 0.05 - k * 0.003, 0.04, 0.05 - k * 0.003, lit(c, 0.85 + k * 0.04), r) }
  else { for (let k = 0; k < 7; k++) { const a = (k / 7) * 6.28; m.soft(Math.cos(a) * 0.1, h + 0.06, Math.sin(a) * 0.1, 0.075, 0.035, 0.075, lit(c, 0.92 + (k % 2) * 0.12), r) } m.soft(0, h + 0.09, 0, 0.055, 0.045, 0.055, GOLD, r) }
  return m
}
/** The tin gardener, facing south: his body, on one wheel; his lid; and the arm with the can. */
export function tinModel(): { body: Model; lid: Model; can: Model; lids: Model } {
  const body = new Model(), lid = new Model(), can = new Model(), lids = new Model(), tin = hex('#aeb9c2'), rust = hex('#a9683e'), r = rng(4)
  body.tube([-0.06, 0.16, 0], [0.06, 0.16, 0], 0.16, 0.16, 12, hex('#3a3640')); body.tube([-0.07, 0.16, 0], [0.07, 0.16, 0], 0.07, 0.07, 8, rust)
  for (const s of [-1, 1]) body.tube([s * 0.1, 0.16, 0], [s * 0.1, 0.42, 0], 0.025, 0.025, 5, IRON)
  body.tube([0, 0.4, 0], [0, 0.86, 0], 0.25, 0.22, 12, tin); body.tube([0, 0.44, 0], [0, 0.48, 0], 0.262, 0.26, 12, lit(tin, 0.82)); body.tube([0, 0.78, 0], [0, 0.82, 0], 0.235, 0.233, 12, lit(tin, 0.82))
  // A label left from when he was soup.
  body.box(-0.13, 0.54, 0.2, 0.26, 0.19, 0.045, hex('#d8503c')); body.box(-0.09, 0.6, 0.243, 0.18, 0.05, 0.006, CREAM); body.soft(0.12, 0.5, 0.2, 0.05, 0.035, 0.02, rust, r); body.soft(-0.17, 0.75, 0.14, 0.045, 0.05, 0.02, rust, r)
  body.tube([0, 0.86, 0], [0, 0.93, 0], 0.08, 0.08, 7, IRON); body.tube([0, 0.93, 0], [0, 1.22, 0], 0.17, 0.18, 11, lit(tin, 1.06)); body.box(-0.05, 0.98, 0.165, 0.1, 0.02, 0.02, IRON)
  for (const s of [-1, 1]) { body.tube([s * 0.07, 1.1, 0.13], [s * 0.07, 1.1, 0.185], 0.045, 0.045, 8, IRON); body.tube([s * 0.07, 1.1, 0.18], [s * 0.07, 1.1, 0.195], 0.032, 0.032, 8, hex('#ffe9a0'), 'glow') }
  body.tube([-0.23, 0.74, 0], [-0.36, 0.56, 0.06], 0.035, 0.03, 5, IRON); body.soft(-0.36, 0.54, 0.07, 0.045, 0.045, 0.045, tin, r)
  // His eyes are shut by these.
  for (const s of [-1, 1]) lids.tube([s * 0.07, 1.1, 0.186], [s * 0.07, 1.1, 0.202], 0.042, 0.042, 8, tin)
  lid.tube([0, 0, 0], [0, 0.03, 0], 0.2, 0.2, 11, lit(tin, 0.9)); lid.tube([0, 0.03, 0], [0, 0.08, 0], 0.12, 0.05, 9, tin); lid.soft(0, 0.1, 0, 0.03, 0.03, 0.03, rust, r)
  bent(lid, t => [0.13 + t * 0.05, 0.04 + t * 0.2, -0.02], 0.012, 0.01, 3, 3, () => hex('#5aa04a')); for (let k = 0; k < 5; k++) lid.soft(0.18 + Math.cos(k * 1.26) * 0.04, 0.25 + Math.sin(k * 1.26) * 0.04, -0.02, 0.028, 0.028, 0.016, CREAM, r); lid.soft(0.18, 0.25, 0, 0.022, 0.022, 0.016, GOLD, r)
  can.tube([0, 0, 0], [0.16, -0.1, 0.12], 0.035, 0.03, 5, IRON); can.tube([0.2, -0.26, 0.2], [0.2, -0.06, 0.2], 0.12, 0.1, 9, hex('#4f9a7e')); can.tube([0.2, -0.2, 0.28], [0.2, 0.0, 0.52], 0.03, 0.022, 5, hex('#4f9a7e')); can.tube([0.2, -0.01, 0.5], [0.2, 0.03, 0.56], 0.03, 0.06, 7, hex('#4f9a7e')); bent(can, t => [0.2, -0.08 + Math.sin(t * 3.14) * 0.12, 0.1 + t * 0.2], 0.014, 0.014, 5, 4, () => IRON)
  return { body, lid, can, lids }
}

// ——— The Whale's Harp ———

const BONE = hex('#efe6d0')
export function skullModel(): Model {
  const m = new Model(), r = rng(19)
  // The brow to the south, the long jaw away to the north, half in the salt.
  m.soft(0, 0.42, -4.05, 1.2, 1.0, 0.95, BONE, r, 0.14); m.soft(0, 0.3, -5.1, 0.78, 0.62, 1.15, lit(BONE, 0.96), r, 0.14); m.soft(0, 0.18, -6.05, 0.44, 0.36, 0.75, lit(BONE, 0.9), r, 0.14)
  for (const s of [-1, 1]) {
    // Eyes one could sleep in, and the great arch over each.
    m.soft(s * 0.62, 0.56, -3.34, 0.27, 0.23, 0.16, hex('#4a3d44'), r); bent(m, t => { const a = Math.PI * (0.05 + t * 0.95); return [s * 0.62 + Math.cos(a) * 0.35, 0.55 + Math.sin(a) * 0.32, -3.24] }, 0.075, 0.06, 8, 6, t => lit(BONE, 1 + t * 0.06))
    bent(m, t => [s * (1.05 + Math.sin(t * 2.6) * 0.42), 0.12 + t * 0.12, -3.9 - t * 2.9], 0.16, 0.05, 9, 6, t => lit(BONE, 1.02 - t * 0.12))
  }
  m.soft(0, 0.02, -3.26, 0.34, 0.16, 0.18, lit(BONE, 0.92), r)
  for (let i = 0; i < 9; i++) for (const s of [-1, 1]) m.tube([s * (0.28 + i * 0.025), 0.3, -6.3 + i * 0.24], [s * (0.3 + i * 0.025), 0.02, -6.28 + i * 0.24], 0.035, 0.008, 4, lit(BONE, 1.12))
  // Down its back, half sunk, so that one can walk from end to end; and the tail, a way off.
  for (let i = 0; i < 9; i++) { const z = -2.95 + i * 0.84, s = i < 7 ? 0.24 : 0.17; m.soft(0, -0.02, z, s, 0.075, 0.2, lit(BONE, 0.9 + (i % 2) * 0.08), r); m.box(-s - 0.14, -0.02, z - 0.05, s * 2 + 0.28, 0.05, 0.1, lit(BONE, 0.88)) }
  for (const s of [-1, 1]) bent(m, t => [s * (0.1 + t * 0.85), 0.02 + Math.sin(t * 3) * 0.12, 4.35 + Math.sin(t * 2.2) * 0.22 - t * 0.12], 0.12, 0.03, 5, 5, t => lit(BONE, 0.95 + t * 0.1))
  for (let i = 0; i < 14; i++) { const a = r() * 6.3, d = 2.6 + r() * 0.9; m.soft(Math.cos(a) * d, 0, -0.5 + Math.sin(a) * d * 1.3, 0.1 + r() * 0.13, 0.05, 0.1 + r() * 0.1, hex('#fbf6ea'), r) }
  return m
}
/** One pair of ribs, from the ground up and over; the longest are in the middle. */
export function ribModel(i: number): Model {
  const m = new Model(), big = 0.78 + Math.sin(((i + 0.8) / 7.6) * Math.PI) * 0.36
  for (const s of [-1, 1]) bent(m, t => [s * (1.55 + Math.sin(t * 2.55 + 0.25) * 0.72 * big - t * 0.62), -0.06 + t * 2.35 * big, Math.sin(t * 2) * 0.12], 0.135, 0.035, 9, 6, t => lit(BONE, 0.84 + t * 0.26))
  return m
}

// ——— Four Plates ———

export function picnicModel(): Model {
  const m = new Model(), r = rng(23), red = hex('#d9574e')
  for (const [i, [x, z]] of ([[-2, -4], [-1, -4.1], [0, -3.9], [1, -4.1], [2, -4], [-3, -3], [3, -3], [-4, -1], [4, -1]] as const).entries()) shifted(m, solidModel('birch', 5, i % 3), x, z, i * 1.3)
  for (let i = 0; i < 10; i++) for (let j = 0; j < 8; j++) m.box(-1.15 + i * 0.23, 0.005 + (i === 0 || i === 9 || j === 0 || j === 7 ? 0 : 0.008), -0.92 + j * 0.23, 0.23, 0.015, 0.23, (i + j) % 2 ? red : CREAM)
  for (const [x, z] of [[-0.72, -0.5], [0.72, -0.5], [-0.72, 0.5], [0.72, 0.5]]) { disc(m, x, 0.03, z, 0.19, 0.02, hex('#f6f3ea')); disc(m, x, 0.05, z, 0.12, 0.006, hex('#8fb4d8')); m.tube([x + 0.27, 0.03, z - 0.08], [x + 0.27, 0.13, z - 0.08], 0.045, 0.06, 8, hex('#f6f3ea')); m.tube([x + 0.27, 0.115, z - 0.08], [x + 0.27, 0.125, z - 0.08], 0.05, 0.05, 8, hex('#8a5630')) }
  // The cake, with a piece out of it for each of three.
  disc(m, 0, 0.03, -0.42, 0.27, 0.03, hex('#c7d6de')); for (let k = 0; k < 12; k++) { if (k > 7 && k < 11) continue; const a = (k / 12) * 6.283, b = ((k + 1) / 12) * 6.283, p = (q: number, y: number): V3 => [Math.cos(q) * 0.22, y, -0.42 + Math.sin(q) * 0.22], o = (y: number): V3 => [0, y, -0.42]; m.tri(o(0.26), p(b, 0.26), p(a, 0.26), hex('#fff3e6')); m.quad(p(b, 0.16), p(a, 0.16), p(a, 0.26), p(b, 0.26), hex('#f7b8c8')); m.quad(p(b, 0.06), p(a, 0.06), p(a, 0.16), p(b, 0.16), hex('#d9a45f')); m.quad(o(0.06), p(a, 0.06), p(a, 0.26), o(0.26), hex('#e8b979')); m.quad(p(b, 0.06), o(0.06), o(0.26), p(b, 0.26), hex('#e8b979')); m.soft(Math.cos(a + 0.26) * 0.16, 0.28, -0.42 + Math.sin(a + 0.26) * 0.16, 0.03, 0.03, 0.03, hex('#d8304a'), r) }
  // The game: four hands face down, and what has been played.
  for (const [x, z, t] of [[-0.42, -0.5, 0], [0.42, -0.5, 0], [-0.42, 0.55, 0], [0.42, 0.55, 0]]) for (let k = 0; k < 4; k++) m.box(x - 0.05 + k * 0.035 + t, 0.03 + k * 0.004, z - 0.06 + Math.abs(k - 1.5) * 0.012, 0.085, 0.006, 0.12, k % 2 ? hex('#7a4a2e') : hex('#93603c'))
  for (let k = 0; k < 7; k++) { const x = -0.33 + (k % 4) * 0.17 + (k > 3 ? 0.08 : 0), z = k > 3 ? 0.2 : 0.02; m.box(x, 0.03, z, 0.1, 0.007, 0.14, hex(['#e9e0c4', '#5f86c4', '#554c5c', '#c9553c', '#5f9a4e', '#e9e0c4', '#c9553c'][k])); m.box(x + 0.015, 0.037, z + 0.02, 0.07, 0.003, 0.055, hex(['#c9a93f', '#a9d4ec', '#a07fc0', '#f0a04a', '#b9d878', '#c9a93f', '#f0a04a'][k])) }
  // Cushions, where they sat.
  for (const [x, z, c] of [[-1.62, -0.35, '#7fa06a'], [1.62, -0.5, '#6f86b8'], [-1.55, 0.75, '#c79a4a'], [0.05, 1.35, '#a86a94']] as const) m.soft(x, 0.06, z, 0.3, 0.1, 0.26, hex(c), r)
  return m
}
export function basketModel(open: boolean): Model {
  const m = new Model(), c = hex('#b98a4c')
  m.box(-0.26, 0, -0.17, 0.52, 0.27, 0.34, c, 'brick'); m.box(-0.28, 0.25, -0.19, 0.56, 0.04, 0.38, lit(c, 0.8)); bent(m, t => [Math.cos(t * 3.14) * 0.25, 0.27 + Math.sin(t * 3.14) * 0.24, 0], 0.02, 0.02, 8, 5, () => lit(c, 0.75))
  if (open) { m.box(-0.23, 0.285, -0.15, 0.46, 0.008, 0.3, DARK); m.box(-0.34, 0.02, 0.16, 0.42, 0.02, 0.24, CREAM) } else { m.soft(0, 0.28, 0, 0.27, 0.08, 0.19, CREAM, rng(2)); for (let i = 0; i < 4; i++) m.box(-0.2 + i * 0.11, 0.345 - Math.abs(i - 1.5) * 0.012, -0.1, 0.04, 0.012, 0.2, hex('#6f9ac0')) }
  return m
}
/** A small lantern with a handle, for a bough or a post. */
export function lanternModel(): Model { const m = new Model(); m.tube([0, 0, 0], [0, -0.12, 0], 0.008, 0.008, 3, IRON); m.tube([0, -0.12, 0], [0, -0.18, 0], 0.03, 0.09, 6, IRON); m.tube([0, -0.36, 0], [0, -0.18, 0], 0.07, 0.07, 6, hex('#ffd27a'), 'glow'); m.tube([0, -0.4, 0], [0, -0.36, 0], 0.09, 0.09, 6, IRON); return m }

// ——— The Warm Camp ———

export function campModel(): Model {
  const m = new Model(), r = rng(31), sail = hex('#d8b98a'), rope = hex('#c9b48a')
  // The tent stands with its long side to the south, so that whoever reads in it can be seen reading.
  for (const s of [-1, 1]) for (let i = 0; i < 9; i++) {
    // Cloth in breadths, which hangs through a little between the ridge and the pegs.
    const x = -2.35 + i * 0.3, c = lit(sail, (i % 2 ? 1.05 : 0.95) * (s < 0 ? 0.85 : 1)), mid = -0.545 + s * 0.4, low = -0.545 + s * 0.92, p: V3[] = [[x, 0.04, low], [x + 0.3, 0.04, low], [x + 0.3, 0.74, mid], [x, 0.74, mid], [x + 0.3, 1.47, -0.545], [x, 1.47, -0.545]]
    for (const q of [[0, 1, 2, 3], [3, 2, 4, 5]]) { m.quad(p[q[0]], p[q[1]], p[q[2]], p[q[3]], c); m.quad(p[q[3]], p[q[2]], p[q[1]], p[q[0]], lit(c, 0.7)) }
  }
  for (const x of [-2.35, 0.35]) for (const f of [0, 1]) { const q: V3[] = [[x, 0.04, 0.375], [x, 0.04, -1.465], [x, 1.47, -0.545]]; m.tri(q[0], q[f ? 2 : 1], q[f ? 1 : 2], lit(sail, 0.8)) }
   m.box(-2.36, 0, -1.45, 2.72, 0.06, 1.8, lit(sail, 0.7))
  m.box(-2.5, 1.42, -0.575, 3.0, 0.05, 0.05, WOOD); for (const x of [-2.52, 0.44]) m.tube([x, 0, -0.55], [x, 1.56, -0.55], 0.035, 0.03, 5, WOOD)
  for (const [x, z] of [[-2.4, 0.95], [-0.2, 0.95]]) { m.tube([x, 0.12, 0.42], [x, 0, z - 0.05], 0.01, 0.01, 3, rope); m.tube([x, 0, z - 0.06], [x, 0.12, z], 0.025, 0.02, 4, WOOD) }
  m.box(-1.3, 0.62, 0.0, 0.42, 0.34, 0.03, hex('#8f6a9c')); m.box(-2.05, 0.42, 0.17, 0.3, 0.3, 0.03, hex('#c0714a'))
  // The way in, on the side of the fire, tied back.
  m.tri([0.375, 0.07, -0.1], [0.375, 0.07, -0.95], [0.375, 0.98, -0.55], hex('#4a3224')); m.tube([0.4, 0.55, -0.36], [0.43, 0.1, 0.12], 0.05, 0.12, 5, lit(sail, 1.08))
  // The fire: a ring of stones, and a pot on three legs.
  for (let i = 0; i < 9; i++) { const a = i * 0.698; m.soft(2 + Math.cos(a) * 0.4, 0.05, Math.sin(a) * 0.34, 0.12, 0.09, 0.1, lit(hex('#8a8078'), 0.8 + r() * 0.35), r, 0.2) }
  for (let i = 0; i < 3; i++) { const a = i * 2.09 + 0.5; m.tube([2 + Math.cos(a) * 0.5, 0, Math.sin(a) * 0.42], [2, 1.12, 0], 0.028, 0.02, 5, WOOD); m.tube([2 + Math.cos(a) * 0.24, 0.05, Math.sin(a) * 0.2], [2 - Math.cos(a) * 0.1, 0.12, -Math.sin(a) * 0.1], 0.045, 0.04, 6, hex('#4a3226')) }
  // A log to sit on, for more than one, and what there is of dinner.
  m.tube([1.35, 0.13, -0.95], [2.75, 0.13, -1.05], 0.15, 0.14, 8, hex('#7c5a3a')); m.tube([1.35, 0.13, -0.95], [1.33, 0.13, -0.95], 0.13, 0.13, 8, hex('#d8b27c'))
  for (const [x, z] of [[2.55, 0.45], [2.78, 0.3]]) { m.tube([x, 0, z], [x, 0.08, z], 0.06, 0.1, 8, hex('#c9a26a')); m.tube([x, 0.06, z], [x, 0.07, z], 0.08, 0.08, 8, hex('#d88a3a')) }
  // A line with the washing.
  m.tube([-2.9, 0, 0.6], [-2.9, 1.15, 0.6], 0.03, 0.025, 5, WOOD); m.tube([-3.9, 0, 0.5], [-3.9, 1.1, 0.5], 0.03, 0.025, 5, WOOD); m.tube([-2.9, 1.1, 0.6], [-3.9, 1.05, 0.5], 0.008, 0.008, 3, rope)
  return m
}
/** The pot, hung from where the three sticks meet. */
export function potModel(): Model { const m = new Model(), r = rng(1); m.tube([0, 0, 0], [0, -0.3, 0], 0.008, 0.008, 3, IRON); m.tube([0, -0.66, 0], [0, -0.56, 0], 0.13, 0.22, 10, IRON); m.tube([0, -0.56, 0], [0, -0.38, 0], 0.22, 0.2, 10, lit(IRON, 1.15)); m.tube([0, -0.4, 0], [0, -0.375, 0], 0.17, 0.17, 10, hex('#d88a3a')); for (let i = 0; i < 5; i++) m.soft(Math.cos(i * 1.3) * 0.1, -0.37, Math.sin(i * 1.3) * 0.1, 0.03, 0.015, 0.03, hex(i % 2 ? '#7fae4a' : '#f0d08a'), r); bent(m, t => [Math.cos(t * 3.14) * 0.2, -0.4 + Math.sin(t * 3.14) * 0.12, 0], 0.012, 0.012, 7, 4, () => IRON); return m }
export function bootModel(): Model { const m = new Model(), r = rng(1), c = hex('#7a4a2c'); m.tube([0, 0.05, -0.03], [0, 0.3, -0.05], 0.065, 0.085, 8, c); m.tube([0, 0.27, -0.05], [0, 0.31, -0.05], 0.095, 0.095, 8, lit(c, 1.4)); m.soft(0, 0.06, 0.06, 0.07, 0.07, 0.12, lit(c, 0.95), r); m.box(-0.07, 0, -0.09, 0.14, 0.03, 0.26, DARK); return m }

/** Another model put into this one, somewhere else and turned. */
export function shifted(m: Model, other: Model, x: number, z: number, turn = 0, size = 1) {
  const c = Math.cos(turn), s = Math.sin(turn)
  for (const [skin, p] of other.parts) {
    let to = m.parts.get(skin)
    if (!to) m.parts.set(skin, (to = { pos: [], nor: [], col: [], uv: [] }))
    for (let i = 0; i < p.pos.length; i += 3) {
      const [a, b, d, u, v, w] = [p.pos[i], p.pos[i + 1], p.pos[i + 2], p.nor[i], p.nor[i + 1], p.nor[i + 2]]
      to.pos.push((a * c + d * s) * size + x, b * size, (d * c - a * s) * size + z); to.nor.push(u * c + w * s, v, w * c - u * s)
    }
    for (const n of p.col) to.col.push(n)
    for (const n of p.uv) to.uv.push(n)
  }
}
