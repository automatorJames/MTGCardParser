import { rng } from '../../world/rng.ts'
import { Model, type Skin } from '../models.ts'
import { BUILD } from '../palette.ts'
import { hex, lit, mix, type RGB } from '../pixels.ts'
import { arch, disc, FRAMES, GOLD, IRON, some, type V3 } from '../stores/kit.ts'

// The houses of a town from outside: each land builds in a manner of its own, so that a street is told from any other by its roofs alone, and what is behind a door can be
// told from across the square by what stands over it. The north-west corner of a house is at the origin, and its door is in the middle of the south side.

const WOOD = hex('#7a4a2e'), CREAM = hex('#f3ead0'), STEEL = hex('#a4acb8'), STRAW = hex('#c9a765'), BONE = hex('#f1e8d2'), LEAF = hex('#4f9a48')

/** What the front of a house is told by whoever built it: where its wall is, how high one can hang something over the door, and where a thing may stand on the roof. */
interface Front { z: number; over: number; roof: V3; right: number }
interface Build { m: Model; w: number; d: number; floors: number; v: number; r: () => number; wall: RGB; roof: RGB; trim: RGB; stone: RGB; spire: RGB; glow: RGB; door: number }

/** A block whose top is of another size than its foot, and may lie to one side of it. */
function wedge(m: Model, [x0, z0, x1, z1]: number[], [a0, b0, a1, b1]: number[], y: number, Y: number, c: RGB, skin?: Skin) {
  m.quad([x0, y, z1], [x1, y, z1], [a1, Y, b1], [a0, Y, b1], c, skin); m.quad([x1, y, z0], [x0, y, z0], [a0, Y, b0], [a1, Y, b0], c, skin)
  m.quad([x1, y, z1], [x1, y, z0], [a1, Y, b0], [a1, Y, b1], c, skin); m.quad([x0, y, z0], [x0, y, z1], [a0, Y, b1], [a0, Y, b0], c, skin)
  m.quad([a0, Y, b1], [a1, Y, b1], [a1, Y, b0], [a0, Y, b0], lit(c, 1.06), skin === 'roof' ? 'plain' : skin)
}
/** Half a barrel lying from west to east. */
function vault(m: Model, x0: number, x1: number, z: number, y: number, deep: number, rise: number, c: RGB, end: RGB, n = 9) {
  const p = (i: number): [number, number] => { const a = (i / n) * Math.PI; return [z + Math.cos(a) * deep, y + Math.sin(a) * rise] }
  for (let i = 0; i < n; i++) { const [a, b] = p(i), [u, v] = p(i + 1); m.quad([x0, b, a], [x1, b, a], [x1, v, u], [x0, v, u], lit(c, i % 2 ? 0.96 : 1.04), 'roof'); m.tri([x1, y, z], [x1, v, u], [x1, b, a], end); m.tri([x0, y, z], [x0, b, a], [x0, v, u], end) }
}
/** Half a ball, or more or less of one. */
function dome(m: Model, x: number, y: number, z: number, r: number, rise: number, c: RGB, sides = 12, rings = 4) {
  const p = (i: number, j: number): V3 => { const a = (i / sides) * Math.PI * 2, b = (j / rings) * (Math.PI / 2); return [x + Math.cos(a) * Math.cos(b) * r, y + Math.sin(b) * rise, z - Math.sin(a) * Math.cos(b) * r] }
  for (let j = 0; j < rings; j++) for (let i = 0; i < sides; i++) { const q = lit(c, 0.94 + j * 0.035); if (j < rings - 1) m.quad(p(i, j), p(i + 1, j), p(i + 1, j + 1), p(i, j + 1), q); else m.tri(p(i, j), p(i + 1, j), p(i, j + 1), q) }
}
const pane = (b: Build, x: number, y: number, z: number, w = 0.36, h = 0.5) => { b.m.box(x - w / 2 - 0.07, y - 0.07, z - 0.03, w + 0.14, h + 0.12, 0.05, b.trim); b.m.box(x - w / 2, y, z + 0.005, w, h, 0.03, b.glow, 'glow'); b.m.box(x - 0.02, y, z + 0.03, 0.04, h, 0.02, b.trim); b.m.box(x - w / 2 - 0.1, y - 0.12, z - 0.02, w + 0.2, 0.05, 0.12, lit(b.trim, 1.2)) }
const porthole = (b: Build, x: number, y: number, z: number, k = 0.24) => { disc(b.m, x, y, z + 0.02, k + 0.08, b.trim, undefined, 14); disc(b.m, x, y, z + 0.03, k, b.glow, 'glow', 14); b.m.box(x - 0.018, y - k, z + 0.035, 0.036, k * 2, 0.01, b.trim); b.m.box(x - k, y - 0.018, z + 0.035, k * 2, 0.036, 0.01, b.trim) }
const eastPane = (b: Build, x: number, y: number, z: number, w = 0.36, h = 0.5) => { b.m.box(x - 0.03, y - 0.07, z - w / 2 - 0.07, 0.05, h + 0.12, w + 0.14, b.trim); b.m.box(x + 0.005, y, z - w / 2, 0.03, h, w, b.glow, 'glow') }
function door(b: Build, x: number, z: number, round = false, wide = 0.6, tall = 1.1, c = WOOD) {
  if (round) { arch(b.m, x, 0, z + 0.03, wide + 0.18, tall + 0.1, b.trim); arch(b.m, x, 0, z + 0.05, wide, tall, c); b.m.box(x - 0.01, 0, z + 0.055, 0.025, tall - 0.05, 0.01, lit(c, 0.7)) }
  else { b.m.box(x - wide / 2 - 0.09, 0, z - 0.03, wide + 0.18, tall + 0.1, 0.07, b.trim); b.m.box(x - wide / 2, 0, z, wide, tall, 0.08, c); for (const u of [-0.17, 0.02, 0.21]) b.m.box(x + u - 0.02, 0.05, z + 0.08, 0.02, tall - 0.1, 0.008, lit(c, 0.75)) }
  b.m.box(x + wide * 0.28, tall * 0.44, z + 0.08, 0.05, 0.05, 0.05, GOLD)
}

/** White: stone below, timber above that leans out over it, and a tall gable to the street. */
function manor(b: Build): Front {
  const { m, w, d, floors, wall, roof, trim, stone } = b, h1 = 1.35, h = floors > 1 ? 2.55 : 1.35, z = d - 0.2, rise = 1.05 + w * 0.28, mid = w / 2
  m.box(0.2, 0, 0.2, w - 0.4, h1, d - 0.4, stone, 'brick')
  if (floors > 1) { m.box(0.1, h1, 0.1, w - 0.2, h - h1, d - 0.2, wall); m.box(0.08, h1 - 0.05, 0.08, w - 0.16, 0.12, d - 0.14, trim); for (let x = 0.12; x < w - 0.1; x += (w - 0.32) / 4) m.box(x, h1, d - 0.12, 0.08, h - h1, 0.05, trim); for (let i = 0; i < Math.round(w); i++) { const x = (i + 0.5) * (w / Math.round(w)); pane(b, x, h1 + 0.42, d - 0.1, 0.3, 0.46) } }
  const F = floors > 1 ? d - 0.1 : z, o = 0.16, x0 = floors > 1 ? 0.1 : 0.2, x1 = w - x0, top = h + rise
  m.tri([x0, h, F], [x1, h, F], [mid, top, F], wall)
  for (const s of [-1, 1]) { const e = s < 0 ? x0 - o : x1 + o, low = h - o * (rise / (mid - x0)); const A: V3 = [e, low, F + o], B: V3 = [mid, top + 0.03, F + o], C: V3 = [mid, top + 0.03, 0.05], D: V3 = [e, low, 0.05]; if (s > 0) m.quad(A, D, C, B, roof, 'roof'); else m.quad(D, A, B, C, roof, 'roof'); if (s > 0) m.quad(A, B, [mid, top - 0.11, F + o], [e, low - 0.12, F + o], lit(trim, 1.15)); else m.quad(B, A, [e, low - 0.12, F + o], [mid, top - 0.11, F + o], lit(trim, 1.15)) }
  // Timbers in the gable, a window under its point, and flowers under the lower ones.
  m.box(x0 + 0.2, h + 0.02, F, w - x0 * 2 - 0.4, 0.09, 0.03, trim); m.box(mid - 0.045, h, F, 0.09, rise - 0.3, 0.03, trim); if (b.door !== 5) disc(m, mid, h + rise * 0.42, F + 0.045, 0.2, b.glow, 'glow', 12)
  door(b, mid, z, true); const side = w > 3.5 ? 1.25 : 0.95; for (const s of [-1, 1]) { pane(b, mid + s * side, 0.55, z, 0.34, 0.5); m.box(mid + s * side - 0.28, 0.36, z, 0.56, 0.1, 0.16, WOOD); for (let i = 0; i < 4; i++) m.box(mid + s * side - 0.24 + i * 0.13, 0.46, z + 0.04, 0.08, 0.09 + (i % 2) * 0.04, 0.08, some(b.r, ['#e8574f', '#f4c542', '#fff6e0', '#e88ab0'].map(hex))) }
  for (const y of floors > 1 ? [0.55, h1 + 0.42] : [0.55]) eastPane(b, w - (y > 1 ? 0.1 : 0.2), y, d * 0.45)
  return { z: F, over: floors > 1 ? h1 + 0.02 : 1.35, roof: [mid, top, d * 0.5], right: w - 0.25 }
}

/** Blue: whitewash on posts, a roof like a boat turned over, and round windows to look out of at nothing. */
function boathouse(b: Build): Front {
  const { m, w, d, floors, wall, roof, trim, stone } = b, base = 0.24, h = floors * 1.15 + 0.3, z = d - 0.35, mid = w / 2
  m.box(0.1, 0, 0.2, w - 0.2, 0.1, d - 0.25, lit(stone, 0.9)); for (let x = 0.12; x < w - 0.2; x += 0.62) m.box(x, 0.1, d - 0.2, 0.12, base - 0.1, 0.12, trim); m.box(0.05, base - 0.06, 0.15, w - 0.1, 0.09, d - 0.12, hex('#b8a88a'))
  m.box(0.25, base, 0.3, w - 0.5, h, z - 0.3, wall); for (let y = base + 0.18; y < base + h; y += 0.2) m.box(0.24, y, 0.29, w - 0.48, 0.02, z - 0.28, lit(wall, 0.86))
  vault(m, 0.05, w - 0.05, (0.3 + z) / 2 + 0.02, base + h - 0.05, (z - 0.3) / 2 + 0.24, 0.95, roof, lit(wall, 0.97)); m.box(0, base + h + 0.86, (0.3 + z) / 2 - 0.06, w, 0.1, 0.16, lit(roof, 0.75)); m.tube([w - 0.1, base + h + 0.9, (0.3 + z) / 2 + 0.02], [w + 0.22, base + h + 1.2, (0.3 + z) / 2 + 0.02], 0.09, 0.03, 6, lit(roof, 0.75))
  door(b, mid, z, true, 0.6, 1.25, hex('#3f7fae')); const side = w > 3.5 ? 1.2 : 0.9; for (const s of [-1, 1]) porthole(b, mid + s * side, base + 0.62, z)
  if (floors > 1) for (let i = 0; i < Math.round(w) - 1; i++) porthole(b, 0.75 + (i * (w - 1.5)) / (Math.round(w) - 2), base + 1.75, z, 0.2)
  porthole(b, w - 0.62, base + h + 0.28, z + 0.12, 0.13); eastPane(b, w - 0.25, base + 0.45, d * 0.45, 0.4, 0.4)
  // A ring to throw, and a net drying.
  for (let i = 0; i < 10; i++) { const a = (i / 10) * 6.283, c = ((i + 1) / 10) * 6.283, X = 0.42, Y = base + 0.32; m.tube([X + Math.cos(a) * 0.15, Y + Math.sin(a) * 0.15, z + 0.06], [X + Math.cos(c) * 0.15, Y + Math.sin(c) * 0.15, z + 0.06], 0.045, 0.045, 5, i % 3 ? CREAM : hex('#e0503a')) }
  return { z, over: base + 1.36, roof: [mid, base + h + 0.94, (0.3 + z) / 2], right: w - 0.3 }
}

/** Black: nothing upright, a hat for a roof, and no two windows that agree. */
function crooked(b: Build): Front {
  const { m, w, d, floors, wall, roof, stone, r } = b, lean = (b.v > 0.5 ? 1 : -1) * (0.14 + b.v * 0.12), h = floors * 1.25 + 0.35, z = d - 0.3, mid = w / 2
  m.box(0.22, 0, 0.22, w - 0.44, 0.24, d - 0.44, stone, 'brick')
  wedge(m, [0.32, 0.3, w - 0.32, z], [0.14 + lean, 0.16, w - 0.14 + lean, z + 0.12], 0.1, h, wall, 'brick')
  // The hat: a brim, a crown, and a tip that has thought better of it.
  const a = [-0.18 + lean, -0.05, w + 0.18 + lean, z + 0.42], e = [w * 0.24 + lean, d * 0.24, w * 0.76 + lean, d * 0.66], g = [w * 0.4 + lean * 2.2, d * 0.36, w * 0.56 + lean * 2.2, d * 0.5], tip: V3 = [mid + lean * 6, h + 2.75, d * 0.44]
  wedge(m, a, a.map((q, i) => q + (i < 2 ? 0.03 : -0.03)), h - 0.06, h + 0.02, lit(roof, 0.7)); wedge(m, a, e, h + 0.02, h + 0.85, roof, 'roof'); wedge(m, e, g, h + 0.85, h + 1.85, lit(roof, 1.12), 'roof'); { const [x0, z0, x1, z1] = g, y = h + 1.85; m.tri([x0, y, z1], [x1, y, z1], tip, lit(roof, 1.2), 'roof'); m.tri([x1, y, z1], [x1, y, z0], tip, lit(roof, 1.05), 'roof'); m.tri([x0, y, z0], [x0, y, z1], tip, lit(roof, 1.05), 'roof') }
  wedge(m, e.map((q, i) => q + (i < 2 ? -0.03 : 0.03)), e.map((q, i) => q + (i < 2 ? -0.02 : 0.02)), h + 0.8, h + 0.94, b.spire)
  door(b, mid, z + 0.02, false, 0.54, 1.02, hex('#4a3444')); const side = w > 3.5 ? 1.2 : 0.92
  for (const [x, y, u, v] of [[mid - side, 0.6, 0.3, 0.42], [mid + side, 0.72, 0.36, 0.3]]) pane(b, x + lean * 0.3, y, z + 0.05, u, v); if (floors > 1) for (let i = 0; i < 3; i++) pane(b, mid + (i - 1) * (w * 0.3) + lean * 0.8, 1.75 + r() * 0.24, z + 0.1, 0.2 + r() * 0.16, 0.36 + r() * 0.16)
  eastPane(b, w - 0.2 + lean * 0.6, 0.85, d * 0.45, 0.28, 0.44); m.box(w * 0.74 + lean, h + 0.5, d * 0.2, 0.26, 1.1, 0.26, stone, 'brick'); m.box(w * 0.74 + lean + 0.05, h + 1.58, d * 0.2 - 0.02, 0.26, 0.3, 0.26, stone, 'brick')
  // Somebody on the brim.
  const cx = a[2] - 0.35, cy = h + 0.12; m.soft(cx, cy + 0.08, z + 0.18, 0.12, 0.08, 0.07, hex('#1d1822'), r); m.soft(cx + 0.1, cy + 0.17, z + 0.18, 0.06, 0.055, 0.05, hex('#1d1822'), r); m.tri([cx + 0.14, cy + 0.18, z + 0.18], [cx + 0.14, cy + 0.14, z + 0.18], [cx + 0.24, cy + 0.15, z + 0.18], GOLD)
  return { z: z + 0.06, over: 1.24, roof: [mid + lean * 1.4, h + 1.4, d * 0.6], right: w - 0.3 }
}

/** Red: thick walls that lean in, a flat roof to sit on and throw things from, and chimneys that mean it. */
function fort(b: Build): Front {
  const { m, w, d, floors, wall, roof, trim, stone, r } = b, h = 1.75, z = d - 0.12, mid = w / 2, f = 0.2
  wedge(m, [0.05, 0.05, w - 0.05, d - 0.05], [f, f, w - f, d - f], 0, h, wall); m.box(f - 0.05, h, f - 0.05, w - 2 * f + 0.1, 0.1, d - 2 * f + 0.1, roof)
  const teeth = (x0: number, x1: number, zz: number, y: number) => { const n = Math.round((x1 - x0) / 0.42); for (let i = 0; i < n; i++) m.box(x0 + (i * (x1 - x0 - 0.24)) / (n - 1), y, zz, 0.24, 0.24, 0.18, lit(wall, 1.05)) }
  teeth(f, w - f, d - f - 0.16, h + 0.1); for (let i = 0; i < 4; i++) for (const x of [f, w - f - 0.18]) m.box(x, h + 0.1, f + i * ((d - 2 * f - 0.24) / 3), 0.18, 0.24, 0.24, lit(wall, 1.05))
  if (floors > 1) { const x0 = b.v > 0.5 ? w * 0.42 : f + 0.12, x1 = x0 + w * 0.5; wedge(m, [x0, 0.4, x1, d * 0.62], [x0 + 0.08, 0.48, x1 - 0.08, d * 0.6], h + 0.1, h + 1.35, lit(wall, 0.96)); m.box(x0 + 0.02, h + 1.35, 0.42, x1 - x0 - 0.04, 0.1, d * 0.62 - 0.44, roof); teeth(x0 + 0.05, x1 - 0.05, d * 0.6 - 0.12, h + 1.45); pane(b, (x0 + x1) / 2, h + 0.5, d * 0.615, 0.5, 0.34) }
  // Beams that stick out, slits, and a stair up the side.
  for (let i = 0; i < w * 2; i++) m.box(0.3 + i * 0.5, h - 0.24, z - 0.12, 0.13, 0.13, 0.26, trim)
  door(b, mid, z - 0.06, true, 0.66, 1.12, hex('#5a2a1e')); const side = w > 3.5 ? 1.25 : 0.95; for (const s of [-1, 1]) { m.box(mid + s * side - 0.24, 0.62, z - 0.09, 0.48, 0.52, 0.1, stone, 'brick'); m.box(mid + s * side - 0.15, 0.7, z, 0.3, 0.36, 0.03, b.glow, 'glow'); m.box(mid + s * side - 0.02, 0.7, z + 0.03, 0.04, 0.36, 0.02, IRON) }
  eastPane(b, w - 0.13, 0.75, d * 0.42, 0.42, 0.36); const tall = floors > 1 ? 1.1 : 0.7, cx = b.v > 0.5 ? 0.55 : w - 0.6
  m.tube([cx, h, 0.65], [cx, h + tall + 0.6, 0.65], 0.26, 0.17, 8, stone, 'brick'); m.tube([cx, h + tall + 0.6, 0.65], [cx, h + tall + 0.7, 0.65], 0.22, 0.22, 8, trim); m.tube([cx, h + tall + 0.7, 0.65], [cx, h + tall + 0.73, 0.65], 0.14, 0.14, 8, hex('#ff8a3a'), 'glow'); for (let i = 0; i < 3; i++) m.soft(mid + (r() - 0.5) * w * 0.7, 0.08, d + 0.02, 0.13, 0.1, 0.1, hex('#5a3a34'), r, 0.2)
  return { z: z - 0.02, over: 1.32, roof: [mid, h + 0.2, d - 0.5], right: w - 0.3 }
}

/** Green: hollow trunks, which don't seem to mind, under a cap or a crown. */
function trunk(b: Build): Front {
  const { m, w, d, floors, r, v } = b, bark = mix(hex('#8a6440'), b.wall, 0.12 + v * 0.2), h = floors * 1.15 + 0.35, mid = w / 2, Z = d * 0.47, R = Math.min(1.22, w * 0.38), z = Z + R * 0.97, mushroom = v < 0.55
  const one = (x: number, zz: number, k: number, tall: number) => {
    m.tube([x, 0, zz], [x, 0.4, zz], k * 1.2, k * 0.98, 11, lit(bark, 0.86)); m.tube([x, 0.4, zz], [x, tall, zz], k * 0.98, k * 0.88, 11, bark); for (let i = 0; i < 7; i++) { const a = i * 0.9 + 0.3 + v; if (Math.abs(Math.cos(a)) < 0.35 && Math.sin(a) > 0) continue; m.tube([x + Math.cos(a) * k * 1.45, 0, zz + Math.sin(a) * k * 1.35], [x + Math.cos(a) * k * 0.9, 0.55, zz + Math.sin(a) * k * 0.9], 0.05, 0.17, 5, lit(bark, 0.92)) }
    if (mushroom) { const c = v < 0.3 ? hex('#c8483a') : hex('#c88a3a'); m.tube([x, tall - 0.12, zz], [x, tall + 0.04, zz], k * 1.12, k * 1.62, 13, CREAM); dome(m, x, tall + 0.03, zz, k * 1.64, k * 1.05, c, 13, 4); for (let i = 0; i < 9; i++) { const a = 0.5 + i * 0.78, q = 0.25 + ((i * 7) % 5) * 0.2, up = Math.cos(q), f = Math.sin(1.57 - q) ; void f; m.soft(x + Math.cos(a) * k * 1.6 * up, tall + 0.05 + Math.sin(q) * k * 1.04, zz + Math.sin(a) * k * 1.6 * up, 0.16, 0.09, 0.16, CREAM, r) } }
    else { for (let i = 0; i < 7; i++) { const a = i * 0.9; m.blob(x + Math.cos(a) * k * 0.95, tall + 0.25 + (i % 2) * 0.12, zz + Math.sin(a) * k * 0.75, k * 0.72, 0.5, k * 0.7, lit(LEAF, 0.82 + r() * 0.2), r, 0.14) } m.blob(x, tall + 0.75, zz, k * 1.05, 0.7, k * 0.95, lit(LEAF, 1.1), r, 0.14) }
  }
  if (w > 3.5) one(w - 0.8, Z - 0.35, 0.62, h * 0.72)
  one(mid - (w > 3.5 ? 0.18 : 0), Z, R, h)
  const X = mid; m.box(X - 0.48, 0, z - 0.25, 0.96, 0.1, 0.4, lit(bark, 1.2)); door(b, X, z, true, 0.6, 1.1, hex('#5f8a3f')); for (const s of [-1, 1]) porthole(b, X + s * 0.72, 0.78, z - 0.27, 0.17)
  if (floors > 1) { porthole(b, X - 0.1, 1.9, z - 0.12, 0.24); m.box(X - 0.62, 1.48, z - 0.2, 1.1, 0.08, 0.36, WOOD); for (let i = 0; i < 5; i++) m.box(X - 0.6 + i * 0.25, 1.56, z + 0.1, 0.05, 0.24, 0.05, WOOD); m.box(X - 0.62, 1.78, z + 0.09, 1.1, 0.05, 0.07, WOOD) }
  m.tube([0.3, 0, d - 0.35], [0.3, 0.2, d - 0.35], 0.05, 0.05, 6, CREAM); m.tube([0.3, 0.18, d - 0.35], [0.3, 0.3, d - 0.35], 0.16, 0.02, 9, hex('#d0573a'))
  return { z: z + 0.02, over: 1.24, roof: [X, h + (mushroom ? R : 1.35), Z], right: w - 0.4 }
}

/** The heath: low, round, and pulled down over the ears. */
function croft(b: Build): Front {
  const { m, w, d, floors, wall, trim, stone, roof, r, v } = b, straw = mix(STRAW, roof, 0.3 + v * 0.3), mid = w / 2, Z = d * 0.48, one = (x: number, z: number, k: number, h: number, up: number) => {
    m.tube([x, 0, z], [x, h, z], k, k * 0.96, 14, lit(mix(wall, stone, 0.5), 1), 'brick')
    m.tube([x, h - 0.32, z], [x, h + up * 0.45, z], k * 1.36, k * 0.86, 14, straw, 'roof'); m.tube([x, h + up * 0.45, z], [x, h + up, z], k * 0.86, 0.12, 14, lit(straw, 1.14), 'roof'); m.tube([x, h - 0.4, z], [x, h - 0.32, z], k * 1.2, k * 1.36, 14, lit(straw, 0.6))
    // The straw hangs, and is tied on against the wind, with stones on the ends of the ropes.
    for (let i = 0; i < 14; i++) { const a = (i / 14) * 6.283, q = a + 0.42, e = k * 1.35; m.tri([x + Math.cos(q) * e, h - 0.31, z + Math.sin(q) * e], [x + Math.cos(a) * e, h - 0.31, z + Math.sin(a) * e], [x + Math.cos(a + 0.21) * e, h - 0.5 - r() * 0.1, z + Math.sin(a + 0.21) * e], lit(straw, 0.85)) }
    for (let i = 0; i < 6; i++) { const a = 0.55 + i * 1.047, P: V3 = [x + Math.cos(a) * k * 1.38, h - 0.3, z + Math.sin(a) * k * 1.38]; m.tube([x + Math.cos(a) * k * 0.88, h + up * 0.46, z + Math.sin(a) * k * 0.88], P, 0.022, 0.022, 4, trim); m.tube(P, [P[0], P[1] - 0.24, P[2]], 0.016, 0.016, 4, trim); m.soft(P[0], P[1] - 0.3, P[2], 0.09, 0.08, 0.09, stone, r, 0.1) }
    m.tube([x, h + up - 0.04, z], [x, h + up + 0.1, z], 0.17, 0.14, 8, trim); for (let i = 0; i < 6; i++) { const a = r() * 3.1, q = 0.95 + r() * 0.3; m.soft(x + Math.cos(a) * k * q, h + 0.02 + (1.36 - q) * 0.6, z + Math.sin(a) * k * q, 0.13, 0.08, 0.13, some(r, ['#b0609c', '#c58ac0', '#7d8f58'].map(hex)), r, 0.1) }
  }
  const R = 1.28, h = floors > 1 ? 1.95 : 1.3, X = w > 3.5 ? mid - 0.1 : mid
  if (w > 3.5) one(w - 0.85, Z - 0.25, 0.74, 1.05, 0.8)
  one(X, Z, R, h, floors > 1 ? 1.9 : 1.55); const z = Z + R
  // A porch cut into the straw.
  for (const s of [-1, 1]) m.box(mid + s * 0.46 - 0.07, 0, z - 0.1, 0.14, 1.2, 0.36, trim); m.gable(mid - 0.62, 1.18, z - 0.55, 1.24, 0.9, 0.34, lit(straw, 1.08), wall); door(b, mid, z + 0.03, false, 0.58, 1.05, hex('#7a4f78'))
  for (const s of [-1, 1]) { m.box(X + s * 0.86 - 0.2, 0.46, z - 0.44, 0.4, 0.4, 0.14, trim); m.box(X + s * 0.86 - 0.13, 0.52, z - 0.3, 0.26, 0.28, 0.03, b.glow, 'glow') }
  for (let i = 0; i < 3; i++) m.soft(0.25 + i * 0.16, 0.06 + (i % 2) * 0.08, d - 0.25, 0.12, 0.08, 0.1, lit(stone, 0.9 + i * 0.07), r, 0.1)
  return { z: z + 0.16, over: 1.3, roof: [X, h + (floors > 1 ? 1.95 : 1.6), Z], right: w - 0.35 }
}

/** The flats: lime over whatever was lying about, domes against the sun, and a chimney that catches wind and lets nothing out. */
function domed(b: Build): Front {
  const { m, w, d, floors, wall, roof, trim, spire, r, v } = b, h = 1.45, z = d - 0.3, mid = w / 2, white = lit(wall, 1.03)
  wedge(m, [0.18, 0.2, w - 0.18, z + 0.04], [0.28, 0.28, w - 0.28, z], 0, h, white); m.box(0.24, h - 0.02, 0.24, w - 0.48, 0.14, z - 0.2, white); m.box(0.3, h + 0.02, z - 0.02, w - 0.6, 0.06, 0.05, spire)
  const k = Math.min(1.18, w * 0.36), dx = w > 3.5 ? mid - 0.45 : mid, dz = (0.2 + z) / 2, y = h + 0.12
  if (floors > 1) { m.tube([dx, y, dz], [dx, y + 0.85, dz], k, k * 0.97, 12, white); for (let i = 0; i < 3; i++) { const a = 0.9 + i * 0.67; m.box(dx + Math.cos(a) * k - 0.1, y + 0.28, dz + Math.sin(a) * k - 0.06, 0.2, 0.34, 0.12, b.glow, 'glow') } }
  const top = floors > 1 ? y + 0.85 : y; dome(m, dx, top, dz, k, k * 0.82, v > 0.5 ? roof : white, 14, 5); m.tube([dx, top + k * 0.8, dz], [dx, top + k * 0.8 + 0.34, dz], 0.05, 0.015, 6, GOLD)
  // The wind tower, or a small dome beside the large one.
  if (w > 3.5) { const x = w - 0.95; m.box(x - 0.3, y, dz - 0.5, 0.6, 1.5, 0.6, white); for (let i = 0; i < 3; i++) m.box(x - 0.22 + i * 0.17, y + 0.85, dz + 0.09, 0.1, 0.5, 0.03, lit(trim, 0.7)); m.box(x - 0.36, y + 1.5, dz - 0.56, 0.72, 0.09, 0.72, spire) } else dome(m, w - 0.62, y, z - 0.5, 0.34, 0.3, roof, 9, 3)
  door(b, mid, z + 0.01, true, 0.6, 1.08, spire); const side = w > 3.5 ? 1.2 : 0.92; for (const s of [-1, 1]) { arch(m, mid + s * side, 0.55, z + 0.03, 0.4, 0.56, trim); arch(m, mid + s * side, 0.6, z + 0.045, 0.28, 0.46, b.glow, 'glow') }
  eastPane(b, w - 0.24, 0.62, d * 0.45, 0.28, 0.42)
  // Rib ends for beams, and a jar.
  for (let x = 0.5; x < w - 0.3; x += 0.6) m.tube([x, h - 0.2, z - 0.1], [x, h - 0.14, z + 0.2], 0.055, 0.035, 6, BONE); m.soft(0.36, 0.2, d - 0.16, 0.16, 0.2, 0.16, hex('#b8744a'), r); m.tube([0.36, 0.36, d - 0.16], [0.36, 0.45, d - 0.16], 0.07, 0.1, 8, hex('#b8744a'))
  return { z: z + 0.03, over: 1.28, roof: [dx, top + k * 0.82, dz], right: w - 0.35 }
}

/** The works: whatever the machine left, with a door cut in it. */
function boiler(b: Build): Front {
  const { m, w, d, floors, wall, roof, trim, stone, spire, r, v } = b, base = floors > 1 ? 1.35 : 0.45, k = 1.0, mid = w / 2, Z = d * 0.45, y = base + k * 0.86, metal = v > 0.6 ? hex('#7f8f86') : v > 0.3 ? roof : hex('#b87a42'), z = Z + k + 0.04
  m.box(0.15, 0, 0.2, w - 0.3, base, z - 0.2, stone, 'brick'); m.box(0.1, base, 0.15, w - 0.2, 0.09, z - 0.1, trim)
  // The tank on its side: hoops, rivets, a gauge at the end.
  m.tube([0.1, y, Z], [w - 0.1, y, Z], k, k, 14, metal, 'plain', 0.22); m.tube([w - 0.1, y, Z], [w + 0.08, y, Z], k, k * 0.6, 14, lit(metal, 0.9), 'plain', 0.22); m.tube([0.1, y, Z], [-0.08, y, Z], k, k * 0.6, 14, lit(metal, 0.9), 'plain', 0.22)
  for (let i = 0; i < 4; i++) { const x = 0.25 + (i * (w - 0.62)) / 3; m.tube([x, y, Z], [x + 0.12, y, Z], k + 0.05, k + 0.05, 14, lit(trim, 1.2), 'plain', 0.22); for (let j = 0; j < 7; j++) { const a = 0.2 + j * 0.32; m.box(x + 0.03, y + Math.sin(a) * (k + 0.05) - 0.03, Z + Math.cos(a) * (k + 0.05) - 0.03, 0.06, 0.06, 0.06, GOLD) } }
  // The front: a gatehouse of plates, bolted on.
  const tall = floors > 1 ? 2.35 : 1.5; m.box(mid - 0.72, 0, z - 0.6, 1.44, tall, 0.68, wall); m.box(mid - 0.8, tall, z - 0.68, 1.6, 0.1, 0.86, roof); for (const s of [-0.66, 0.58]) for (let q = 0.15; q < tall - 0.05; q += 0.3) m.box(mid + s, q, z + 0.07, 0.07, 0.07, 0.03, GOLD); door(b, mid, z + 0.1, false, 0.58, 1.08, hex('#5f6a60'))
  if (floors > 1) { m.tube([mid, 1.85, z + 0.06], [mid, 1.85, z + 0.12], 0.32, 0.32, 14, trim); disc(m, mid, 1.85, z + 0.125, 0.25, b.glow, 'glow', 14); m.box(mid - 0.012, 1.85, z + 0.13, 0.025, 0.2, 0.01, trim); m.box(mid, 1.84, z + 0.13, 0.14, 0.025, 0.01, trim); for (const s of [-1, 1]) pane(b, mid + s * (w * 0.36), 0.55, z + 0.01, 0.36, 0.42) } else for (const s of [-1, 1]) if (w > 3.5) porthole(b, mid + s * 1.28, y - 0.05, z - 0.02, 0.2)
  const cx = v > 0.5 ? 0.6 : w - 0.6; m.tube([cx, y + 0.8, Z - 0.3], [cx, y + 2, Z - 0.3], 0.17, 0.15, 9, lit(metal, 0.8)); m.tube([cx, y + 2, Z - 0.3], [cx, y + 2.16, Z - 0.3], 0.24, 0.2, 9, trim); m.tube([cx, y + 1.35, Z - 0.3], [cx, y + 1.43, Z - 0.3], 0.19, 0.19, 9, GOLD)
  const px = v > 0.5 ? w - 0.35 : 0.35; m.tube([px, 0, z + 0.1], [px, base + 0.9, z + 0.1], 0.07, 0.07, 7, spire); m.tube([px, base + 0.9, z + 0.1], [px, y + 0.7, Z + 0.4], 0.07, 0.07, 7, spire); m.tube([px, 0.55, z + 0.1], [px, 0.62, z + 0.1], 0.12, 0.12, 8, lit(spire, 0.8)); void r
  return { z: z + 0.1, over: 1.22, roof: [mid, Math.max(tall + 0.1, y + k), Z + 0.35], right: mid + 1.1 }
}

/** The middle: drums with light between them, and a lid that doesn't touch. */
function drum(b: Build): Front {
  const { m, w, d, floors, wall, roof, trim, stone, spire, glow } = b, mid = w / 2, Z = d * 0.47, n = 8, turn = Math.PI / 8, R = 1.32, z = Z + R * Math.cos(Math.PI / 8)
  const one = (x: number, zz: number, k: number, up: number) => {
    m.tube([x, 0, zz], [x, 0.18, zz], k * 1.08, k * 1.08, n, stone, 'plain', turn); let y = 0.18
    for (let i = 0; i < up; i++) { m.tube([x, y, zz], [x, y + 1.08, zz], k, k, n, lit(wall, 1 - i * 0.05), 'plain', turn); for (let q = 0; q < n; q++) { const a = turn + (q / n) * 6.283; m.tube([x + Math.cos(a) * k, y, zz + Math.sin(a) * k], [x + Math.cos(a) * k, y + 1.08, zz + Math.sin(a) * k], 0.05, 0.05, 4, stone) } y += 1.08; m.tube([x, y, zz], [x, y + 0.09, zz], k * 0.94, k * 0.94, n, glow, 'glow', turn); y += 0.09; k *= 0.9 }
    m.tube([x, y, zz], [x, y + 0.16, zz], k * 1.22, k * 1.16, n, roof, 'plain', turn); m.tube([x, y + 0.16, zz], [x, y + 0.44, zz], k * 0.9, k * 0.4, n, lit(roof, 1.1), 'plain', turn); m.tube([x, y + 0.44, zz], [x, y + 0.95, zz], 0.035, 0.02, 5, spire); m.soft(x, y + 0.98, zz, 0.08, 0.08, 0.08, glow, () => 0.5); return y + 0.44
  }
  if (w > 3.5) one(w - 0.72, Z - 0.35, 0.66, 1)
  const X = w > 3.5 ? mid - 0.12 : mid, top = one(X, Z, R, floors)
  m.box(mid - 0.42, 0, z - 0.2, 0.84, 1.24, 0.28, stone); m.box(mid - 0.36, 0, z + 0.06, 0.72, 1.18, 0.03, spire); m.box(mid - 0.28, 0, z + 0.08, 0.26, 1.08, 0.03, lit(roof, 0.8)); m.box(mid + 0.02, 0, z + 0.08, 0.26, 1.08, 0.03, lit(roof, 0.8)); m.box(mid - 0.42, 1.24, z - 0.2, 0.84, 0.06, 0.34, glow, 'glow')
  for (const s of [-1, 1]) { const x = X + s * 0.93, zz = z - 0.4; m.box(x - 0.09, 0.5, zz - 0.02, 0.18, 0.5, 0.18, trim); m.box(x - 0.05, 0.55, zz + 0.14, 0.1, 0.4, 0.04, glow, 'glow') }
  if (floors > 1) for (const s of [-1, 0, 1]) m.box(X + s * 0.32 - 0.09, 1.75, z - 0.12, 0.18, 0.36, 0.04, glow, 'glow')
  return { z: z + 0.1, over: 1.4, roof: [X, top, Z], right: w - 0.3 }
}

const MANNERS = [manor, boathouse, crooked, fort, trunk, croft, domed, boiler, drum]

/** A card that stands on something, tipped, both of its sides painted. */
function standing(m: Model, x: number, y: number, z: number, k: number, tip: number, c: RGB) {
  const u = Math.cos(tip), v = Math.sin(tip), at = (a: number, b: number, o: number): V3 => [x + (a * u - b * v) * k, y + (a * v + b * u) * k, z + o], face = (a0: number, b0: number, a1: number, b1: number, o: number, c: RGB, back = false) => (back ? m.quad(at(a1, b0, o), at(a0, b0, o), at(a0, b1, o), at(a1, b1, o), c) : m.quad(at(a0, b0, o), at(a1, b0, o), at(a1, b1, o), at(a0, b1, o), c))
  face(-0.36, 0, 0.36, 1, 0, hex('#2a2030')); face(-0.31, 0.05, 0.31, 0.95, 0.012, c); face(-0.24, 0.48, 0.24, 0.86, 0.024, mix(c, hex('#ffffff'), 0.62)); face(-0.24, 0.12, 0.24, 0.4, 0.024, CREAM); face(-0.36, 0, 0.36, 1, -0.03, hex('#5a3424'), true)
}

/** A board on a bracket beside the door, which says what is behind it to those who can't read, and to those who can. */
function board(m: Model, x: number, y: number, z: number, paint: (m: Model, x: number, y: number, z: number) => void, c = hex('#f3e6c4')) {
  m.box(x - 0.36, y + 0.62, z, 0.72, 0.06, 0.06, IRON); m.box(x - 0.03, y + 0.62, z - 0.45, 0.06, 0.06, 0.5, IRON); for (const s of [-0.24, 0.2]) m.box(x + s, y + 0.52, z + 0.01, 0.03, 0.12, 0.03, IRON); m.box(x - 0.33, y, z, 0.66, 0.54, 0.06, WOOD); m.box(x - 0.28, y + 0.05, z + 0.05, 0.56, 0.44, 0.02, c); paint(m, x, y + 0.27, z + 0.08)
}

/** What tells one house from the next: over the door, on the roof, or before the wall. */
const TRADES: ((b: Build, f: Front) => void)[] = [
  // The card shop: a hand of cards on the roof as tall as a person, and an awning in stripes.
  ({ m, w, spire }, { z, over, roof: [x, y, zz] }) => {
    m.box(x - 0.5, y - 0.16, zz - 0.1, 1, 0.14, 0.24, WOOD); for (const [i, t] of [[0, 0.62], [1, 0.31], [2, 0], [3, -0.31], [4, -0.62]]) standing(m, x - t * 0.62, y - 0.1 - Math.abs(t) * 0.16, zz + 0.05 + i * 0.045, 1.32, t, FRAMES[[4, 1, 0, 3, 2][i]])
    const n = 9, W = Math.min(2.5, w - 0.7), c = w / 2; for (let i = 0; i < n; i++) { const a = c - W / 2 + (i * W) / n, e = a + W / n, k = i % 2 ? CREAM : mix(spire, hex('#d84a3a'), 0.35); m.quad([a, over + 0.02, z + 0.62], [e, over + 0.02, z + 0.62], [e, over + 0.34, z + 0.02], [a, over + 0.34, z + 0.02], k); m.quad([e, over, z + 0.62], [a, over, z + 0.62], [a, over + 0.32, z + 0.02], [e, over + 0.32, z + 0.02], lit(k, 0.6)); m.tri([a, over + 0.02, z + 0.62], [(a + e) / 2, over - 0.12, z + 0.625], [e, over + 0.02, z + 0.62], lit(k, 0.92)) }
    for (const s of [-1, 1]) m.box(c + s * (W / 2 - 0.04) - 0.025, 0, z + 0.56, 0.05, over + 0.02, 0.05, WOOD)
  },
  // The inn: a moon to steer by, a lantern, and a bench for those who didn't quite get there.
  ({ m, r }, { z, over, right }) => { board(m, right - 0.12, over + 0.02, z + 0.3, (m, x, y, z) => { disc(m, x - 0.04, y, z, 0.17, GOLD, 'glow', 14); disc(m, x + 0.05, y + 0.04, z + 0.006, 0.145, hex('#2f3f68'), undefined, 14); for (const [u, v] of [[0.13, 0.12], [0.18, -0.06]]) m.box(x + u, y + v, z + 0.012, 0.035, 0.035, 0.01, CREAM, 'glow') }, hex('#2f3f68')); m.box(0.3, 0.22, z + 0.22, 0.95, 0.07, 0.28, WOOD); for (const x of [0.36, 1.12]) m.box(x, 0, z + 0.26, 0.08, 0.22, 0.2, lit(WOOD, 0.7)); m.tube([0.55, 0.29, z + 0.34], [0.55, 0.45, z + 0.34], 0.07, 0.08, 8, CREAM); void r },
  // The Duelists' Hall: swords crossed over the door, and a banner to each side.
  ({ m, w, spire }, { z, over }) => { const x = w / 2, y = over + 0.48; disc(m, x, y, z + 0.09, 0.3, hex('#5a2f34'), undefined, 14); disc(m, x, y, z + 0.1, 0.24, GOLD, undefined, 14); for (const s of [-1, 1]) { m.tube([x - s * 0.5, y - 0.42, z + 0.14], [x + s * 0.5, y + 0.44, z + 0.14], 0.045, 0.03, 4, STEEL); m.tube([x - s * 0.5, y - 0.25, z + 0.14], [x - s * 0.24, y - 0.4, z + 0.14], 0.035, 0.035, 5, GOLD); const X = x + s * Math.min(1.5, w / 2 - 0.35); m.box(X - 0.24, over + 0.62, z + 0.1, 0.48, 0.05, 0.05, GOLD); m.quad([X - 0.2, over - 0.25, z + 0.13], [X + 0.2, over - 0.25, z + 0.13], [X + 0.2, over + 0.62, z + 0.13], [X - 0.2, over + 0.62, z + 0.13], s < 0 ? spire : hex('#c8391f')); m.tri([X - 0.2, over - 0.25, z + 0.13], [X, over - 0.42, z + 0.13], [X + 0.2, over - 0.25, z + 0.13], s < 0 ? spire : hex('#c8391f')); disc(m, X, over + 0.2, z + 0.14, 0.1, CREAM, undefined, 10) } },
  // The elder's: a book, and a telescope on the roof that is pointed at everybody else.
  ({ m }, { z, over, right, roof: [x, y, zz] }) => { board(m, right - 0.1, over, z + 0.3, (m, x, y, z) => { m.quad([x - 0.2, y - 0.12, z], [x, y - 0.16, z], [x, y + 0.12, z], [x - 0.2, y + 0.15, z], hex('#8a3a34')); m.quad([x, y - 0.16, z], [x + 0.2, y - 0.12, z], [x + 0.2, y + 0.15, z], [x, y + 0.12, z], hex('#a84a3f')); for (let i = 0; i < 3; i++) for (const s of [-0.16, 0.05]) m.box(x + s, y - 0.05 + i * 0.06, z + 0.005, 0.11, 0.018, 0.004, CREAM) }); for (const s of [-1, 0, 1]) m.tube([x + s * 0.2, y - 0.25, zz + (s ? 0.12 : -0.16)], [x, y + 0.36, zz], 0.025, 0.025, 4, WOOD); m.tube([x - 0.34, y + 0.22, zz + 0.12], [x + 0.42, y + 0.68, zz - 0.02], 0.08, 0.13, 9, GOLD); m.tube([x + 0.42, y + 0.68, zz - 0.02], [x + 0.46, y + 0.705, zz - 0.03], 0.16, 0.16, 9, IRON) },
  // The smithy: an anvil by the door with something still hot on it, and a wheel to sharpen things on.
  ({ m }, { z, over, right }) => { board(m, right - 0.1, over, z + 0.3, (m, x, y, z) => { m.box(x - 0.2, y + 0.03, z, 0.38, 0.09, 0.01, IRON); m.box(x - 0.07, y - 0.08, z, 0.14, 0.12, 0.01, IRON); m.box(x - 0.14, y - 0.14, z, 0.28, 0.06, 0.01, IRON) }); m.tube([0.5, 0, z + 0.42], [0.5, 0.3, z + 0.42], 0.24, 0.2, 9, WOOD); m.box(0.24, 0.42, z + 0.3, 0.52, 0.13, 0.24, STEEL); m.box(0.38, 0.3, z + 0.34, 0.24, 0.13, 0.16, IRON); m.tube([0.24, 0.49, z + 0.42], [0.04, 0.52, z + 0.42], 0.07, 0.01, 6, STEEL); m.box(0.32, 0.555, z + 0.38, 0.36, 0.035, 0.07, hex('#ff8a3a'), 'glow') },
  // The chapel: a bell in a small house of its own, on the ridge.
  ({ m, stone, spire, w }, { roof: [x, y, zz], z, over }) => { m.box(x - 0.42, y - 0.5, zz - 0.32, 0.84, 0.5, 0.64, stone, 'brick'); for (const [u, v] of [[-0.42, -0.32], [0.3, -0.32], [-0.42, 0.2], [0.3, 0.2]]) m.box(x + u, y, zz + v, 0.12, 0.72, 0.12, stone); m.tube([x, y + 0.14, zz], [x, y + 0.5, zz], 0.24, 0.1, 11, GOLD); m.tube([x, y + 0.1, zz], [x, y + 0.15, zz], 0.27, 0.24, 11, GOLD); m.soft(x, y + 0.08, zz, 0.05, 0.06, 0.05, IRON, () => 0.5); m.spire(x - 0.45, y + 0.72, zz - 0.35, 0.9, 0.7, 1.1, spire); m.soft(x, y + 1.86, zz, 0.07, 0.07, 0.07, GOLD, () => 0.5); disc(m, w / 2, over + 0.35, z + 0.08, 0.27, GOLD, undefined, 16); disc(m, w / 2, over + 0.35, z + 0.09, 0.21, hex('#fff3c0'), 'glow', 16) },
  // A cottage with the washing out.
  ({ m, d }, { z }) => { const y = 1.05, Z = z + 0.42, xs = [0.1, 1.35]; for (const x of xs) m.box(x - 0.03, 0, Z, 0.06, 1.12, 0.06, WOOD); m.box(xs[0], y, Z + 0.02, 1.25, 0.02, 0.02, CREAM); for (const [i, c] of ['#d8573f', '#f3ead0', '#4f8fb8'].entries()) { const x = 0.2 + i * 0.38; m.box(x, y - 0.42 + (i % 2) * 0.1, Z + 0.02, 0.28, 0.42 - (i % 2) * 0.1, 0.02, hex(c)); if (i === 0) for (const s of [-0.07, 0.25]) m.box(x + s, y - 0.18, Z + 0.02, 0.1, 0.17, 0.02, hex(c)) } void d },
  // And one with pots: two with flowers in them, and one with a cat.
  ({ m, r }, { z, right }) => { for (const [x, k] of [[0.35, 1], [0.78, 0.8], [right - 0.05, 1.05]] as const) { m.tube([x, 0, z + 0.34], [x, 0.26 * k, z + 0.34], 0.13 * k, 0.18 * k, 9, hex('#b8623a')); if (x === 0.78) { m.soft(x, 0.32, z + 0.34, 0.14, 0.11, 0.12, hex('#e08a3a'), r); m.soft(x, 0.45, z + 0.4, 0.1, 0.09, 0.09, hex('#e08a3a'), r); for (const s of [-1, 1]) m.tri([x + s * 0.09, 0.48, z + 0.42], [x + s * 0.02, 0.5, z + 0.42], [x + s * 0.07, 0.6, z + 0.42], hex('#c8702a')) } else for (let i = 0; i < 6; i++) { const a = i * 1.05; m.box(x + Math.cos(a) * 0.1 - 0.05, 0.26 * k + 0.08 + (i % 3) * 0.08, z + 0.34 + Math.sin(a) * 0.08 - 0.05, 0.1, 0.1, 0.1, some(r, ['#e8574f', '#f4c542', '#d88ac8', '#5f9a48'].map(hex))) } } },
  // The shop for sale: boards over the window.
  ({ m }, { z }) => { for (const [y, t] of [[0.62, 0.05], [0.86, -0.06]]) for (const s of [0.55, 2.05]) m.quad([s - 0.1, y - t, z + 0.12], [s + 0.55, y + t, z + 0.12], [s + 0.55, y + t + 0.13, z + 0.12], [s - 0.1, y - t + 0.13, z + 0.12], lit(WOOD, 1.35)) },
]
/** Where a land's chapel is a gallery instead: a gold frame over the door, with a very small view in it. */
const gallery = ({ m, w }: Build, { z, over }: Front) => { const x = w / 2, y = over + 0.05; m.box(x - 0.55, y, z + 0.06, 1.1, 0.8, 0.08, GOLD); m.box(x - 0.45, y + 0.1, z + 0.14, 0.9, 0.6, 0.01, hex('#8fc8e0')); m.box(x - 0.45, y + 0.1, z + 0.15, 0.9, 0.22, 0.01, hex('#5f9a48')); m.tri([x - 0.3, y + 0.3, z + 0.165], [x + 0.15, y + 0.3, z + 0.165], [x - 0.08, y + 0.6, z + 0.165], hex('#8a7a9a')); disc(m, x + 0.27, y + 0.53, z + 0.165, 0.07, hex('#fff0a0'), 'glow', 9) }

/** A house in a town: door is the number of its door, and name what stands on it. */
export function houseModel(region: number, w: number, d: number, floors: number, v: number, door: number, name = ''): Model {
  const c = BUILD[region], b: Build = { m: new Model(), w, d, floors, v, r: rng(region * 91 + door * 7 + Math.floor(v * 40)), wall: lit(c.wall, 0.94 + v * 0.1), roof: lit(c.roof, 0.88 + ((v * 7) % 1) * 0.3), trim: c.trim, stone: c.stone, spire: c.spire, glow: c.glow, door }
  const front = MANNERS[region](b)
  if (name === 'The Gallery') gallery(b, front)
  else TRADES[door]?.(b, front)
  return b.m
}
