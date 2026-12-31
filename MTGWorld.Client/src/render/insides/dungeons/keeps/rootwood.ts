import * as THREE from 'three'
import { Model } from '../../../../art/models.ts'
import { hex, lit, mix, Pixels, type RGB } from '../../../../art/pixels.ts'
import { type Deep, type Room, within } from '../../../../world/dungeons/deep.ts'
import { BED, HAND, hallOf, LONG, planted, type Plot, type Seed, SEEDS, suits } from '../../../../world/dungeons/keeps/rootwood.ts'
import { spot } from '../../../../world/dungeons/keeps/drawing.ts'
import { hash2, type Rng, rng } from '../../../../world/rng.ts'
import { pixelated } from '../../inside.ts'
import type { Style } from '../frame.ts'

// The Rootwood Hall: a palace that nobody built, for it is still coming up. Trunks side by side are its walls and moss its roof, and
// daylight falls through the leaves. Everything is ready for a king, and of a size for one of an inch. To the west the Regent has his
// rooms, where the wood is bare and pale, the air is full of sawdust, and no chair has as many legs as it came with.

const BARK = hex('#8a6242'), PALEWOOD = hex('#e2b878'), OAK = hex('#b07a48'), MOSS = hex('#6a9a48'), LEAF = hex('#7cc255'), DEEP = hex('#3f7a48'), EARTH = hex('#5c4234'), CREAM = hex('#f4ead0'), GOLD = hex('#e8b84a'), RED = hex('#d8483a'), BLUE = hex('#6a86e0'), CLAY = hex('#c8744a'), STONE = hex('#a8a890'), INK = hex('#2a1e1a'), GLOW = hex('#e8ff9a'), FRESH = hex('#f8dca4'), PINK = hex('#f0a0c0'), ORANGE = hex('#f08a2a')

/** An acorn, as large as one likes, and with a crown on if it is of the family. */
function acorn(m: Model, x: number, y: number, z: number, k: number, r: Rng, crown = true, c = OAK) {
  m.soft(x, y + 0.2 * k, z, 0.15 * k, 0.2 * k, 0.15 * k, lit(c, 1.15), r); m.soft(x, y + 0.31 * k, z, 0.18 * k, 0.1 * k, 0.18 * k, lit(BARK, 0.8), r); m.tube([x, y + 0.38 * k, z], [x + 0.02 * k, y + 0.47 * k, z], 0.02 * k, 0.02 * k, 4, BARK)
  if (crown) { m.tube([x, y + 0.38 * k, z], [x, y + 0.44 * k, z], 0.1 * k, 0.11 * k, 8, GOLD); for (let i = 0; i < 5; i++) { const a = i * 1.257; m.tube([x + Math.cos(a) * 0.1 * k, y + 0.44 * k, z + Math.sin(a) * 0.1 * k], [x + Math.cos(a) * 0.12 * k, y + 0.53 * k, z + Math.sin(a) * 0.12 * k], 0.03 * k, 0, 4, GOLD) } }
}
/** Wood that has been bitten off: a pale point with marks in it. */
const bitten = (m: Model, x: number, y: number, z: number, w: number, h = 0.16) => { m.tube([x, y, z], [x, y + h * 0.5, z], w, w * 0.75, 7, FRESH); m.tube([x, y + h * 0.5, z], [x + 0.01, y + h, z], w * 0.75, 0.01, 7, lit(FRESH, 1.12)) }
/** A neat heap of chips. Somebody has patted it into shape. */
function chips(m: Model, x: number, z: number, k: number, r: Rng) {
  m.tube([x, 0, z], [x, 0.36 * k, z], 0.42 * k, 0.05 * k, 9, lit(FRESH, 0.92))
  for (let i = 0; i < 34; i++) { const q = r() * 0.6 * k, a = r() * 6.283, h = Math.max(0.01, 0.38 * k * (1 - q / (0.44 * k))), u = x + Math.cos(a) * q, v = z + Math.sin(a) * q; m.box(u, h, v, 0.05 + r() * 0.05, 0.02, 0.03 + r() * 0.03, lit(FRESH, 0.85 + r() * 0.25)) }
}
function fronds(m: Model, x: number, y: number, z: number, n: number, long: number, tall: number, c: RGB, r: Rng) {
  for (let i = 0; i < n; i++) { const a = i * 2.4 + r(), q = long * (0.7 + r() * 0.5), h = tall * (0.7 + r() * 0.5), u = Math.cos(a), v = Math.sin(a), g = lit(c, 0.8 + r() * 0.4); m.tube([x, y, z], [x + u * q * 0.55, y + h, z + v * q * 0.55], 0.025, 0.03, 4, g); m.tube([x + u * q * 0.55, y + h, z + v * q * 0.55], [x + u * q * 1.2, y + h * 0.72, z + v * q * 1.2], 0.055, 0.005, 4, lit(g, 1.12)) }
}
const pot = (m: Model, x: number, z: number, w: number, h: number, c: RGB, y = 0) => { m.tube([x, y, z], [x, y + h * 0.8, z], w * 0.68, w * 0.92, 9, c); m.tube([x, y + h * 0.78, z], [x, y + h, z], w * 1.08, w * 1.08, 9, lit(c, 1.12)); m.tube([x, y + h, z], [x, y + h + 0.004, z], w * 0.9, w * 0.9, 9, EARTH) }
/** A chair for somebody small. left is how many of its legs are. */
function chair(m: Model, x: number, z: number, c: RGB, left = 4) {
  const t = left < 4 ? 0.12 : 0
  for (const [i, u, v] of [[0, -0.18, -0.16], [1, 0.18, -0.16], [2, -0.18, 0.16], [3, 0.18, 0.16]]) if (i < left) m.tube([x + u, 0, z + v], [x + u, 0.36 - (u > 0 ? t : 0), z + v], 0.035, 0.04, 6, c); else bitten(m, x + u, 0, z + v, 0.04, 0.12)
  m.quad([x - 0.24, 0.42, z + 0.22], [x + 0.24, 0.42 - t, z + 0.22], [x + 0.24, 0.42 - t, z - 0.22], [x - 0.24, 0.42, z - 0.22], lit(c, 1.15)); m.box(x - 0.24, 0.34 - t * 0.5, z + 0.16, 0.48, 0.07, 0.06, c); m.box(x - 0.24, 0.34 - t * 0.5, z - 0.22, 0.48, 0.07, 0.06, c)
  for (const u of [-0.21, 0.17]) m.box(x + u, 0.4 - (u > 0 ? t : 0), z - 0.22, 0.045, left < 4 && u > 0 ? 0.3 : 0.6, 0.045, c); if (left < 4) bitten(m, x + 0.19, 0.58, z - 0.2, 0.035, 0.1); else m.box(x - 0.23, 0.84, z - 0.23, 0.46, 0.13, 0.06, lit(c, 1.1)); m.box(x - 0.17, 0.6, z - 0.21, 0.24, 0.06, 0.03, c)
}
function shroom(m: Model, x: number, y: number, z: number, k: number, c: RGB, r: Rng, glow = false) { m.tube([x, y, z], [x + 0.02 * k, y + 0.32 * k, z], 0.09 * k, 0.07 * k, 7, CREAM); if (glow) { m.tube([x + 0.02 * k, y + 0.27 * k, z], [x + 0.02 * k, y + 0.36 * k, z], 0.25 * k, 0.2 * k, 10, lit(c, 0.9), 'glow'); m.tube([x + 0.02 * k, y + 0.36 * k, z], [x + 0.02 * k, y + 0.48 * k, z], 0.2 * k, 0.05 * k, 10, c, 'glow') } else m.soft(x + 0.02 * k, y + 0.36 * k, z, 0.24 * k, 0.15 * k, 0.24 * k, c, r); for (let i = 0; i < 4; i++) { const a = i * 1.7 + 0.6; m.soft(x + Math.cos(a) * 0.13 * k, y + 0.47 * k, z + Math.sin(a) * 0.13 * k, 0.035 * k, 0.02 * k, 0.035 * k, CREAM, r) } }

/** What a seed looks like once it is up. */
function grownUp(s: Seed): Model {
  const m = new Model(), r = rng(s.length * 7 + 3)
  if (s === 'bean') { for (let i = 0; i < 9; i++) { const a = i * 0.9, b = a + 0.9, h = i * 0.13; m.tube([Math.cos(a) * 0.14, h, Math.sin(a) * 0.14], [Math.cos(b) * 0.14, h + 0.13, Math.sin(b) * 0.14], 0.05, 0.045, 5, lit(LEAF, 0.85)); if (i % 2) m.soft(Math.cos(b) * 0.3, h + 0.14, Math.sin(b) * 0.3, 0.17, 0.04, 0.12, lit(LEAF, 0.9 + r() * 0.3), r) } m.tube([0.1, 1.17, 0], [0.24, 1.36, 0.06], 0.04, 0.015, 5, LEAF); for (const u of [-0.2, 0.22]) m.tube([u, 0.8, 0.1], [u * 1.2, 0.5, 0.16], 0.045, 0.02, 5, lit(LEAF, 1.25)) }
  else if (s === 'cap') { m.tube([0, 0, 0], [0, 0.42, 0], 0.26, 0.2, 10, CREAM); m.tube([0, 0.36, 0], [0, 0.42, 0], 0.3, 0.52, 14, lit(CREAM, 0.85)); m.soft(0, 0.46, 0, 0.6, 0.26, 0.6, RED, r); for (let i = 0; i < 9; i++) { const a = i * 2.4, q = 0.12 + (i % 3) * 0.15; m.soft(Math.cos(a) * q, 0.7 - q * q * 0.55, Math.sin(a) * q, 0.075, 0.035, 0.075, CREAM, r) } }
  else if (s === 'bell') { m.tube([0, 0, 0], [0.03, 0.75, 0], 0.045, 0.035, 5, DEEP); m.tube([0.03, 0.75, 0], [0.22, 1.02, 0], 0.035, 0.025, 5, DEEP); m.tube([0.02, 0.6, 0], [-0.2, 0.84, 0.03], 0.03, 0.02, 5, DEEP); for (let i = 0; i < 4; i++) m.tube([0, 0.05, 0], [Math.cos(i * 1.6) * 0.3, 0.34, Math.sin(i * 1.6) * 0.3], 0.06, 0.005, 4, LEAF); for (const [u, y, v, k] of [[0.24, 0.98, 0, 1.15], [-0.22, 0.8, 0.03, 1], [0.06, 0.66, 0.16, 0.85]]) { m.tube([u, y - 0.24 * k, v], [u, y, v], 0.15 * k, 0.07 * k, 8, BLUE); m.tube([u, y - 0.27 * k, v], [u, y - 0.23 * k, v], 0.18 * k, 0.15 * k, 8, lit(BLUE, 1.25)); m.soft(u, y - 0.28 * k, v, 0.04 * k, 0.05 * k, 0.04 * k, GOLD, r) } }
  else { m.tube([0, 0, 0], [0.02, 0.8, 0], 0.13, 0.09, 8, lit(BARK, 1.1)); for (const [u, y, v, k] of [[0, 1.1, 0, 0.44], [-0.28, 0.92, 0.08, 0.3], [0.3, 0.98, -0.04, 0.31], [0.04, 1.4, 0.02, 0.28]]) m.soft(u, y, v, k, k * 0.8, k, lit(MOSS, 1 + r() * 0.3), r, 0.15); for (const [u, y] of [[-0.2, 0.9], [0.24, 1.1], [0, 1.25]]) m.soft(u, y, 0.34, 0.07, 0.08, 0.07, lit(PALEWOOD, 0.85), r) }
  return m
}
/** One row of what a bean makes of itself over a pit: a mat of stems and leaves as broad as three. It runs south as it is made, and its middle is at 0. */
function mat(): Model {
  const m = new Model(), r = rng(12)
  for (let i = 0; i < 7; i++) { const u = -1.32 + i * 0.44, c = lit(LEAF, 0.62 + r() * 0.3); m.tube([u, -0.08, -0.52], [u + (i % 2 ? 0.12 : -0.12), -0.03, 0], 0.09, 0.09, 5, c); m.tube([u + (i % 2 ? 0.12 : -0.12), -0.03, 0], [u, -0.08, 0.52], 0.09, 0.09, 5, c) }
  for (const v of [-0.33, 0, 0.33]) m.tube([-1.45, -0.04, v], [1.45, -0.04, v + 0.08], 0.07, 0.07, 5, lit(DEEP, 1.1))
  for (let i = 0; i < 30; i++) { const u = -1.35 + r() * 2.7, v = -0.48 + r() * 0.96; m.soft(u, 0.01, v, 0.17 + r() * 0.08, 0.025, 0.12 + r() * 0.06, lit(LEAF, 0.85 + r() * 0.4), r) }
  for (const s of [-1, 1]) { m.tube([s * 1.42, -0.02, -0.52], [s * 1.48, 0.16, 0], 0.06, 0.06, 5, LEAF); m.tube([s * 1.48, 0.16, 0], [s * 1.42, -0.02, 0.52], 0.06, 0.06, 5, LEAF); m.tube([s * 1.48, 0.16, 0], [s * 1.36, 0.36, 0.06], 0.03, 0.01, 4, LEAF); m.soft(s * 1.4, 0.2, 0.3, 0.07, 0.07, 0.07, r() < 0.5 ? PINK : CREAM, r) }
  return m
}
/** A door that is asleep: an old gentleman of oak, who looks the same from both sides, and has been given a quilt. */
function sleeper(): Model {
  const m = new Model(), r = rng(31), c = lit(BARK, 1.12)
  m.box(0.02, 0, -0.2, 2.96, 2.25, 0.4, c); for (let i = 0; i < 12; i++) for (const s of [-1, 1]) m.tube([0.14 + i * 0.247, 0, s * 0.19], [0.14 + i * 0.247 + (r() - 0.5) * 0.08, 2.25, s * 0.19], 0.07, 0.06, 5, lit(c, 0.78 + r() * 0.4))
  for (let i = 0; i < 12; i++) m.soft(0.1 + i * 0.255, 2.28, 0, 0.22, 0.15, 0.32, lit(MOSS, 0.85 + r() * 0.4), r)
  for (const s of [-1, 1]) {
    const f = (k: number) => s * (0.24 + k)
    for (const u of [0.92, 2.08]) { m.soft(u, 1.62, f(0.02), 0.34, 0.24, 0.14, lit(c, 1.3), r); m.box(u - 0.3, 1.5, s > 0 ? f(0.12) : f(0.17), 0.6, 0.055, 0.05, INK); for (const e of [-0.2, 0, 0.2]) m.tube([u + e, 1.52, f(0.13)], [u + e * 1.2, 1.4, f(0.18)], 0.025, 0.01, 4, INK); m.tube([u - 0.36, 1.92, f(0.06)], [u + 0.36, 1.9 + (u < 1.5 ? -0.05 : 0.05), f(0.06)], 0.09, 0.09, 6, lit(MOSS, 1.1)) }
    m.tube([1.5, 1.6, f(0)], [1.5, 1.18, f(0.24)], 0.13, 0.2, 7, lit(c, 1.2)); m.soft(1.5, 1.14, f(0.24), 0.24, 0.18, 0.17, hex('#d08a68'), r)
    m.soft(1.5, 0.82, f(0.04), 0.2, 0.13, 0.08, INK, r); for (let i = 0; i < 9; i++) { const u = 0.86 + i * 0.16; m.tube([1.5 + (u - 1.5) * 0.9, 1.0 - Math.abs(u - 1.5) * 0.15, f(0.08)], [u, 0.42 + Math.abs(u - 1.5) * 0.4, f(0.12)], 0.1, 0.03, 5, lit(MOSS, 0.95 + r() * 0.4)) }
    // The quilt.
    for (let i = 0; i < 6; i++) for (let j = 0; j < 2; j++) m.box(0.15 + i * 0.45, 0.02 + j * 0.24, s > 0 ? f(0.02) : f(0.12), 0.45, 0.24, 0.1, [hex('#c86a6a'), hex('#e8d8a8'), hex('#6a8ab0')][(i + j * 2) % 3])
  }
  return m
}
/** Logs, heaped in a doorway: three tiles from the west. */
function logs(): Model {
  const m = new Model(), r = rng(17)
  for (let j = 0; j < 5; j++) for (let i = 0; i < 2 - (j % 2 ? 0 : 0); i++) { const y = 0.2 + j * 0.36, z = (i - 0.5) * 0.42 + (j % 2 ? 0.08 : -0.08), w = 0.2 + r() * 0.03, c = lit(BARK, 0.8 + r() * 0.4), a = 0.06 + r() * 0.1, b = 2.94 - r() * 0.1; m.tube([a, y, z], [b, y, z], w, w, 9, c); for (const [u, s] of [[a, -1], [b, 1]]) { m.tube(s < 0 ? [u - 0.012, y, z] : [u, y, z], s < 0 ? [u, y, z] : [u + 0.012, y, z], w * 0.84, w * 0.84, 9, PALEWOOD) } if (r() < 0.6) m.soft(0.5 + r() * 2, y + w * 0.9, z, 0.3, 0.05, 0.14, lit(MOSS, 1 + r() * 0.3), r); if (r() < 0.5) m.tube([0.6 + r() * 1.8, y, z], [0.6 + r() * 1.8, y + 0.1, z + (i ? 0.36 : -0.36)], 0.06, 0.04, 5, c) }
  return m
}
/** Half of a thicket. It is pushed to the west as it is made. */
function brambles(seed: number): Model {
  const m = new Model(), r = rng(seed), c = hex('#5a7a3e')
  for (let i = 0; i < 16; i++) { let u = r() * 1.5, y = 0, z = (r() - 0.5) * 0.7, a = r() * 6.283; for (let j = 0; j < 5; j++) { const e = Math.max(0.02, Math.min(1.52, u + Math.cos(a) * 0.4)), h = Math.min(1.7, Math.max(0.05, y + 0.42 - j * 0.13)), v = Math.max(-0.55, Math.min(0.55, z + Math.sin(a) * 0.3)); m.tube([u, y, z], [e, h, v], 0.055, 0.045, 5, lit(c, 0.7 + r() * 0.5)); m.tube([e, h, v], [e + (r() - 0.5) * 0.12, h + 0.13, v + (r() - 0.5) * 0.12], 0.03, 0, 4, CREAM); if (r() < 0.4) m.soft(e, h, v, 0.14, 0.05, 0.11, lit(MOSS, 0.8 + r() * 0.4), r); if (r() < 0.22) m.soft(e, h + 0.05, v + 0.08, 0.06, 0.06, 0.06, hex('#7a3a8a'), r); u = e; y = h; z = v; a += (r() - 0.5) * 2.4 } }
  return m
}
/** The Regent's dam: sticks every way, mud between them, and a good door that he found somewhere. */
function dam(): Model {
  const m = new Model(), r = rng(23)
  m.box(0.05, 0, -0.26, 2.9, 1.3, 0.52, lit(EARTH, 1.1)); for (let i = 0; i < 44; i++) { const u = r() * 2.9 + 0.05, y = r() * 1.7, a = (r() - 0.5) * 1.1, s = i % 2 ? 1 : -1, w = 0.05 + r() * 0.05, k = 0.35 + r() * 0.4, u0 = Math.max(0.05, u - k), u1 = Math.min(2.95, u + k), c = lit(mix(BARK, PALEWOOD, r() * 0.6), 0.8 + r() * 0.35); m.tube([u0, y, s * (0.24 + r() * 0.12)], [u1, Math.max(0.05, y + a), s * (0.24 + r() * 0.12)], w, w, 6, c); m.tube([u1, Math.max(0.05, y + a), s * 0.3], [u1 + 0.06, Math.max(0.05, y + a) + 0.02, s * 0.3], w, 0.01, 6, PALEWOOD) }
  for (const s of [-1, 1]) { m.box(1.0, 0.75, s > 0 ? 0.36 : -0.42, 1.0, 0.5, 0.06, PALEWOOD); for (let i = 0; i < 3; i++) m.box(1.1, 0.88 + i * 0.11, s > 0 ? 0.42 : -0.432, 0.8 - (i === 0 ? 0.3 : 0), 0.035, 0.012, INK) }
  return m
}
/** A small z, for whoever is asleep. */
function snore(): Pixels { const p = new Pixels(8, 8); p.rect(1, 1, 6, 1, CREAM); p.rect(1, 6, 6, 1, CREAM); for (let i = 0; i < 6; i++) p.rect(6 - i, 1 + i, 1, 1, CREAM); return p }
/** A bed, of the kind for sleeping in: what grows in it is tucked up to its chin. */
function cot(c: RGB): Model {
  const m = new Model(), r = rng(9)
  for (const u of [-0.42, 0.36]) { for (const v of [-0.4, 0.34]) { m.box(u, 0, v, 0.07, v < 0 ? 0.85 : 0.5, 0.07, OAK); m.soft(u + 0.035, v < 0 ? 0.88 : 0.53, v + 0.035, 0.055, 0.055, 0.055, GOLD, r) } }
  m.box(-0.42, 0.14, -0.4, 0.84, 0.12, 0.8, OAK); m.box(-0.4, 0.4, -0.39, 0.8, 0.34, 0.05, lit(OAK, 1.15)); m.box(-0.4, 0.2, 0.36, 0.8, 0.22, 0.05, lit(OAK, 1.1)); m.box(-0.37, 0.24, -0.34, 0.74, 0.1, 0.7, EARTH); m.box(-0.26, 0.33, -0.32, 0.52, 0.09, 0.2, CREAM)
  for (let i = 0; i < 4; i++) for (let j = 0; j < 3; j++) m.box(-0.38 + i * 0.19, 0.34, -0.06 + j * 0.14, 0.19, 0.05, 0.14, (i + j) % 2 ? c : CREAM); m.box(-0.39, 0.34, -0.1, 0.78, 0.065, 0.07, lit(CREAM, 1.05))
  return m
}
/** The King's uncle: a trunk that takes up nine tiles, and has been dusted. */
function uncle(m: Model, x: number, z: number, r: Rng) {
  const c = lit(BARK, 1.05)
  m.tube([x, 0, z], [x, 0.6, z], 1.62, 1.28, 14, lit(c, 0.9)); m.tube([x, 0.6, z], [x, 2.5, z], 1.28, 1.18, 14, c); m.tube([x, 2.5, z], [x, 2.56, z], 1.18, 1.1, 14, lit(PALEWOOD, 0.95)); for (let i = 1; i < 5; i++) m.tube([x, 2.56 + i * 0.002, z], [x, 2.562 + i * 0.002, z], 1.1 - i * 0.22, 1.1 - i * 0.22, 14, i % 2 ? lit(PALEWOOD, 0.78) : lit(PALEWOOD, 1.02))
  for (let i = 0; i < 26; i++) { const a = (i / 26) * 6.283, k = 0.75 + r() * 0.45; m.tube([x + Math.cos(a) * 1.42, 0.05, z + Math.sin(a) * 1.42], [x + Math.cos(a + 0.05) * 1.18, 2.5, z + Math.sin(a + 0.05) * 1.18], 0.13, 0.09, 5, lit(c, k)) }
  for (let i = 0; i < 9; i++) { const a = i * 0.7 + 0.3; m.tube([x + Math.cos(a) * 1.3, 0.3, z + Math.sin(a) * 1.3], [x + Math.cos(a) * 1.9, 0, z + Math.sin(a) * 1.9], 0.24, 0.05, 6, lit(c, 0.9)) }
  for (let i = 0; i < 12; i++) { const a = r() * 6.283; m.soft(x + Math.cos(a) * 1.3, 0.3 + r() * 1.9, z + Math.sin(a) * 1.3, 0.22, 0.12, 0.22, lit(MOSS, 0.9 + r() * 0.4), r) }
  // He is awake, more or less, and has seen worse.
  const f = z + 1.3
  for (const s of [-1, 1]) { m.soft(x + s * 0.42, 1.72, f - 0.08, 0.24, 0.17, 0.12, CREAM, r); m.soft(x + s * 0.42 + 0.03, 1.68, f + 0.02, 0.09, 0.1, 0.05, INK, r); m.soft(x + s * 0.42, 1.84, f - 0.02, 0.27, 0.11, 0.13, lit(c, 1.2), r); m.tube([x + s * 0.16, 2.0, f], [x + s * 0.68, 2.08, f - 0.12], 0.08, 0.07, 6, lit(MOSS, 1.2)) }
  m.tube([x, 1.66, f - 0.05], [x + 0.03, 1.34, f + 0.2], 0.13, 0.19, 7, lit(c, 1.25)); m.soft(x + 0.03, 1.32, f + 0.2, 0.22, 0.17, 0.15, hex('#c87a58'), r); for (const s of [-1, 1]) for (let i = 0; i < 4; i++) m.tube([x + s * (0.06 + i * 0.1), 1.14 - i * 0.02, f + 0.1], [x + s * (0.2 + i * 0.16), 0.94 + i * 0.05, f + 0.08], 0.09, 0.03, 5, lit(MOSS, 1 + (i % 2) * 0.2))
  // A chain of office, and his name on a plate.
  m.box(x - 0.36, 0.46, f + 0.12, 0.72, 0.2, 0.04, GOLD); m.box(x - 0.28, 0.55, f + 0.162, 0.56, 0.03, 0.01, INK)
}

/** What the floor of a room is. */
const LAID: Record<string, 'parquet' | 'brick' | 'tiles' | 'earth' | 'bare'> = { porch: 'brick', potting: 'brick', boots: 'brick', seedroom: 'brick', kitchen: 'brick', great: 'parquet', gallery: 'parquet', council: 'parquet', throne: 'parquet', dormitory: 'parquet', cradle: 'parquet', conservatory: 'tiles', orangery: 'tiles', solar: 'tiles', basin: 'tiles', cellar: 'earth', workshop: 'bare', lodging: 'bare', trove: 'bare' }
const roomOf = (d: Deep, x: number, y: number): Room | undefined => d.rooms.find(o => within(o, x, y))
/** Where the Regent lives, and has had something to eat. */
const his = (o: Room | undefined) => !!o && ['workshop', 'lodging', 'trove'].includes(o.name!)

export const rootwood: Style = {
  mood: { light: [238, 255, 196], sky: [150, 196, 150], bright: 0.78, fog: [14, 32, 24], haze: 0.07, mote: [236, 255, 150], moteFall: 0.05, motes: 1 },
  lantern: ['#fff0c0', 7, 9],
  // The Regent's rooms are the color of sawdust, and full of it.
  other: {
    mood: { light: [255, 214, 142], sky: [216, 156, 92], bright: 0.82, fog: [66, 40, 18], haze: 0.09, mote: [255, 226, 160], moteFall: 0.32, motes: 1.6 },
    at: (d, x, y) => Math.max(0, ...d.rooms.filter(his).map(o => Math.min(1, 1 - Math.max(o.x0 - x, x - o.x1 - 1, o.y0 - y, y - o.y1 - 1, 0) / 3))),
  },
  floor(p, kind) {
    if (kind < 3) { const c = hex('#b8854e'); p.rect(0, 0, 16, 16, (x, y) => { const v = kind === 1 ? x : y, w = kind === 1 ? y : x, row = v >> 2, b = lit(c, 0.86 + hash2(row, kind, 5) * 0.22); return v % 4 === 0 ? lit(c, 0.66) : (w + row * 7) % 16 === 0 ? lit(c, 0.72) : hash2(x, y, kind) > 0.95 ? lit(b, 0.86) : b }); if (kind === 2) { p.ellipse(8, 8, 3.4, 5, lit(DEEP, 1.15)); p.line(8, 3, 8, 13, lit(LEAF, 1)) } return }
    if (kind < 5) { const c = kind === 3 ? hex('#b8694a') : hex('#a85f44'); p.rect(0, 0, 16, 16, (x, y) => { const row = y >> 2, u = (x + (row % 2) * 4) % 8; return y % 4 === 0 || u === 0 ? (hash2(x, y, kind) > 0.55 ? lit(MOSS, 0.85) : hex('#6e4a3a')) : hash2((x + (row % 2) * 4) >> 3, row, kind) > 0.6 ? lit(c, 1.1) : c }); return }
    if (kind < 7) { const c = kind === 5 ? hex('#e4e6cc') : hex('#8fb890'); p.rect(0, 0, 16, 16, (x, y) => (x === 0 || y === 0 ? lit(c, 0.76) : Math.abs(x - 8) + Math.abs(y - 8) < 3 ? (kind === 5 ? hex('#8fb890') : hex('#e4e6cc')) : hash2(x >> 1, y >> 1, kind) > 0.93 ? lit(c, 0.9) : c)); return }
    if (kind === 7 || kind === 9) { const c = hex('#6e5440'); p.rect(0, 0, 16, 16, (x, y) => { const n = hash2(x, y, kind * 13); return n > 0.95 ? lit(c, 1.3) : n < 0.08 ? lit(c, 0.72) : hash2(x >> 2, y >> 2, kind) > 0.7 ? lit(c, 1.1) : c }); if (kind === 9) { p.line(0, 5, 7, 8, BARK, 2); p.line(7, 8, 16, 6, lit(BARK, 0.9), 2) } return }
    if (kind === 8) { p.rect(0, 0, 16, 16, (x, y) => { const u = (x + y) % 8, v = (x - y + 16) % 8; return u === 0 || v === 0 ? lit(MOSS, 1.15) : hash2(x, y, 2) > 0.9 ? lit(MOSS, 0.95) : lit(MOSS, 0.74) }); return }
    // Floorboards that have been tasted.
    const c = hex('#a87a4c'); p.rect(0, 0, 16, 16, (x, y) => (y % 5 === 0 ? lit(c, 0.7) : (x + (y > 4 ? 5 : 0)) % 16 === 0 ? lit(c, 0.76) : hash2(x, y, kind) > 0.9 ? lit(c, 1.18) : hash2(x >> 1, y, kind) < 0.06 ? lit(c, 0.84) : c)); if (kind === 11) for (let i = 0; i < 9; i++) p.rect(1 + hash2(i, 3) * 12, 1 + hash2(i, 8) * 13, 2 + (i % 2), 1 + (i % 3 === 0 ? 1 : 0), lit(FRESH, 0.8 + (i % 3) * 0.1))
  },
  lay(d, i, j) {
    const o = roomOf(d, i + 0.5, j + 0.5)
    if (!o) return 8
    const how = LAID[o.name!]
    return how === 'parquet' ? ((i * 2 + j) % 7 === 0 && (i - j) % 3 === 0 ? 2 : (i + j) % 2) : how === 'brick' ? (hash2(i, j, 3) > 0.5 ? 3 : 4) : how === 'tiles' ? 5 + ((i + j) % 2) : how === 'earth' ? (hash2(i, j, 8) > 0.82 ? 9 : 7) : hash2(i, j, 5) > 0.93 ? 11 : 10
  },
  wall: { side: BARK, cap: MOSS, foot: lit(BARK, 0.7), skin: 'plain', tall: 2.2 },
  front(m, x, z, _, r, s) {
    const o = roomOf(s.d, x + 0.5, z + 0.5), u = o ? x - Math.floor(o.x) : 0, what = o?.name ?? '', k = (u + 24) % 12, bare = his(o)
    // Trunks, side by side, as they came up.
    for (let i = 0; i < 3; i++) { const w = 0.17 + hash2(x, i, 4) * 0.05, h = 2.0 + hash2(i, x, 5) * 0.35, c = lit(BARK, 0.84 + hash2(x, i, 6) * 0.42), a = x + 0.17 + i * 0.33; if (bare && hash2(x, i, 9) < 0.55) { const at = 0.45 + hash2(x, i, 7) * 0.5; m.tube([a, 0, z + 0.02], [a, at, z + 0.02], w, w, 7, c); m.tube([a, at, z + 0.02], [a, at + 0.17, z + 0.02], w, w * 0.45, 7, PALEWOOD); m.tube([a, at + 0.17, z + 0.02], [a, at + 0.34, z + 0.02], w * 0.45, w, 7, PALEWOOD); m.tube([a, at + 0.34, z + 0.02], [a, h, z + 0.02], w, w * 0.9, 7, c) } else { m.tube([a, 0, z + 0.02], [a, h, z + 0.02], w, w * 0.88, 7, c); if (hash2(x, i, 8) < 0.2) m.soft(a, 0.7 + hash2(i, x, 1) * 0.9, z + 0.02 + w * 0.9, 0.09, 0.12, 0.05, lit(c, 0.66), r) } }
    if (bare) { if (k % 4 === 1) { m.box(x + 0.15, 0.95, z + 0.2, 0.7, 0.5, 0.04, PALEWOOD); for (let i = 0; i < 3; i++) m.box(x + 0.23, 1.06 + i * 0.12, z + 0.243, 0.54 - (i ? 0 : 0.2), 0.035, 0.008, INK) } else if (k % 4 === 3) { m.box(x + 0.44, 1.2, z + 0.2, 0.12, 0.1, 0.1, OAK); m.tube([x + 0.5, 1.3, z + 0.27], [x + 0.5, 1.55, z + 0.27], 0.1, 0.13, 8, hex('#ffd890'), 'glow'); s.light(x + 0.5, 1.4, z + 0.8, 8, '#ffcf80') } return }
    // Moss that hangs over the top, and ivy.
    for (let i = 0; i < 3; i++) m.soft(x + 0.17 + i * 0.33, 2.15 - r() * 0.08, z + 0.14, 0.22, 0.16 + r() * 0.1, 0.16, lit(MOSS, 0.85 + r() * 0.45), r)
    if (r() < 0.45) { let a = x + r(), y = 2.0; const g = lit(LEAF, 0.75 + r() * 0.3); while (y > 0.5 + r() * 0.7) { const b = a + (r() - 0.5) * 0.2, w = y - 0.2; m.tube([b, w, z + 0.22], [a, y, z + 0.22], 0.02, 0.02, 4, lit(DEEP, 0.9)); m.soft(b + 0.05, w, z + 0.25, 0.09, 0.07, 0.03, lit(g, 0.9 + r() * 0.3), r); m.soft(a - 0.06, y - 0.08, z + 0.25, 0.08, 0.06, 0.03, g, r); a = b; y = w } }
    if (what === 'conservatory' || what === 'solar' || what === 'orangery' || what === 'basin') {
      // Panes of leaf, with the day behind them.
      if (k % 2) { m.box(x + 0.02, 0.55, z + 0.16, 0.96, 1.4, 0.05, lit(OAK, 1.1)); for (const [a, b, c] of [[0.08, 0.62, '#d8f0a0'], [0.54, 0.62, '#f0f4b8'], [0.08, 1.28, '#f4f0b0'], [0.54, 1.28, '#c0e898']] as const) m.box(x + a, b, z + 0.2, 0.38, 0.58, 0.02, hex(c), 'glow'); if (k % 4 === 1) s.light(x + 0.5, 1.3, z + 1.0, 9, '#eaffb0') }
      return
    }
    if (what === 'gallery' || what === 'council' || what === 'great') {
      // The family, in oils: one acorn after another. And how the King has grown, on a rule.
      if (what === 'gallery' && u === -3) { m.box(x + 0.3, 0.1, z + 0.18, 0.4, 1.9, 0.05, CREAM); for (let i = 0; i < 9; i++) m.box(x + 0.3, 0.2 + i * 0.2, z + 0.23, i % 2 ? 0.14 : 0.24, 0.025, 0.008, INK); for (let i = 0; i < 4; i++) m.box(x + 0.36 + i * 0.07, 0.25 + i * 0.012, z + 0.235, 0.06, 0.02, 0.008, RED); return }
      if (k % 2 === 0) { m.box(x + 0.12, 0.85, z + 0.17, 0.76, 0.92, 0.06, GOLD); m.box(x + 0.19, 0.92, z + 0.2, 0.62, 0.78, 0.045, [hex('#5a8a7a'), hex('#8a6a8a'), hex('#a88a5a')][k % 3]); acorn(m, x + 0.5, 0.98, z + 0.26, 1.1 + (k % 5) * 0.12, r, true, [OAK, lit(OAK, 0.75), hex('#c89a5a')][(k >> 1) % 3]) }
      else if (k % 4 === 1) { m.box(x + 0.45, 1.3, z + 0.18, 0.1, 0.08, 0.16, OAK); m.tube([x + 0.5, 1.02, z + 0.32], [x + 0.5, 1.26, z + 0.32], 0.1, 0.1, 8, GLOW, 'glow'); m.tube([x + 0.5, 1.26, z + 0.32], [x + 0.5, 1.31, z + 0.32], 0.08, 0.05, 8, GOLD); s.light(x + 0.5, 1.2, z + 0.9, 8, '#f0ffa0') }
      return
    }
    if (what === 'throne') { if (k % 3 === 0) { m.box(x + 0.45, 1.3, z + 0.18, 0.1, 0.08, 0.16, OAK); m.tube([x + 0.5, 1.02, z + 0.32], [x + 0.5, 1.26, z + 0.32], 0.1, 0.1, 8, GLOW, 'glow'); s.light(x + 0.5, 1.2, z + 0.9, 8, '#f0ffa0') } return }
    if (what === 'cellar') { if (r() < 0.6) for (let i = 0; i < 3; i++) shroom(m, x + 0.2 + i * 0.3, 0.5 + r() * 1.1, z + 0.26, 0.5 + r() * 0.4, [hex('#8ae0d0'), hex('#b8a0f0')][i % 2], r, true); if (k % 4 === 2) s.light(x + 0.5, 1.2, z + 0.8, 8, '#8ff0e0'); return }
    if (what === 'dormitory') { if (k % 4 === 0) { m.box(x + 0.1, 0.9, z + 0.17, 0.8, 0.8, 0.05, hex('#33406a')); m.tube([x + 0.5, 1.3, z + 0.22], [x + 0.5, 1.3, z + 0.23], 0.24, 0.24, 14, CREAM); m.tube([x + 0.6, 1.36, z + 0.23], [x + 0.6, 1.36, z + 0.24], 0.2, 0.2, 14, hex('#33406a')) } return }
    // A rack of tools, seed packets on a string, jars.
    if (k % 3 === 0) for (const y of [0.75, 1.3]) { m.box(x + 0.02, y, z + 0.15, 0.96, 0.05, 0.24, lit(OAK, 1.1)); for (let i = 0; i < 3; i++) { const a = x + 0.2 + i * 0.3; if (what === 'kitchen') { const c = [RED, hex('#a85aa0'), ORANGE][Math.floor(r() * 3)]; m.tube([a, y + 0.05, z + 0.27], [a, y + 0.27, z + 0.27], 0.09, 0.09, 8, c); m.tube([a, y + 0.27, z + 0.27], [a, y + 0.32, z + 0.27], 0.1, 0.08, 8, CREAM) } else if (r() < 0.8) { m.tube([a, y + 0.05, z + 0.27], [a, y + 0.2, z + 0.27], 0.07, 0.1, 8, CLAY); fronds(m, a, y + 0.2, z + 0.27, 5, 0.14, 0.14, LEAF, r) } } }
    else if (k % 3 === 1) { m.tube([x, 1.62, z + 0.24], [x + 1, 1.62, z + 0.24], 0.012, 0.012, 4, CREAM); for (let i = 0; i < 3; i++) { const a = x + 0.1 + i * 0.3; m.box(a, 1.32, z + 0.235, 0.2, 0.28, 0.02, CREAM); m.soft(a + 0.1, 1.46, z + 0.258, 0.06, 0.07, 0.01, [RED, LEAF, BLUE, ORANGE, PINK][Math.floor(r() * 5)], r) } }
    else if (k % 6 === 2) { m.box(x + 0.45, 1.3, z + 0.18, 0.1, 0.08, 0.16, OAK); m.tube([x + 0.5, 1.02, z + 0.32], [x + 0.5, 1.26, z + 0.32], 0.1, 0.1, 8, GLOW, 'glow'); m.tube([x + 0.5, 1.26, z + 0.32], [x + 0.5, 1.31, z + 0.32], 0.08, 0.05, 8, GOLD); s.light(x + 0.5, 1.2, z + 0.9, 8, '#f0ffa0') }
  },
  stand(m, what, x, z, v, r, s) {
    const wood = lit(OAK, 0.92 + v * 0.25)
    switch (what) {
      case 'can': { m.tube([x, 0, z], [x, 0.36, z], 0.24, 0.21, 11, hex('#6aa0a0')); m.tube([x, 0.36, z], [x, 0.4, z], 0.23, 0.23, 11, hex('#8ac0be')); m.tube([x + 0.2, 0.12, z], [x + 0.5, 0.46, z], 0.05, 0.035, 6, hex('#6aa0a0')); m.tube([x + 0.48, 0.44, z], [x + 0.56, 0.52, z], 0.05, 0.1, 8, GOLD); for (let i = 0; i < 4; i++) { const a = i * 0.7 - 0.2, b = a + 0.7; m.tube([x - 0.16 - Math.sin(a) * 0.18, 0.22 + Math.cos(a) * 0.24, z], [x - 0.16 - Math.sin(b) * 0.18, 0.22 + Math.cos(b) * 0.24, z], 0.03, 0.03, 5, GOLD) } return }
      case 'fern': pot(m, x, z, 0.24, 0.32, CLAY); fronds(m, x, 0.32, z, 12, 0.42, 0.6, MOSS, r); return
      case 'firefly': { m.tube([x, 0, z], [x, 0.9, z], 0.05, 0.04, 6, wood); m.tube([x, 0, z], [x, 0.08, z], 0.2, 0.12, 8, wood); m.tube([x, 0.9, z], [x, 1.24, z], 0.17, 0.17, 10, mix(GLOW, CREAM, 0.3), 'glow'); m.tube([x, 1.24, z], [x, 1.31, z], 0.18, 0.12, 10, GOLD); m.tube([x, 0.87, z], [x, 0.92, z], 0.19, 0.19, 10, GOLD); s.light(x, 1.2, z + 0.4, 9, '#f0ffa0'); return }
      case 'boots': { for (const k of [-0.15, 0.15]) { const c = v > 0.5 ? hex('#5a8a4a') : hex('#a8623a'); m.tube([x + k, 0.05, z - 0.05], [x + k, 0.42, z - 0.05], 0.1, 0.115, 8, c); m.soft(x + k, 0.09, z + 0.09, 0.1, 0.09, 0.17, c, r); m.tube([x + k, 0.4, z - 0.05], [x + k, 0.45, z - 0.05], 0.125, 0.125, 8, lit(c, 1.25)) } if (v < 0.4) fronds(m, x + 0.15, 0.42, z - 0.05, 5, 0.16, 0.24, LEAF, r); return }
      case 'pots': { pot(m, x - 0.18, z - 0.05, 0.2, 0.32, CLAY); fronds(m, x - 0.18, 0.32, z - 0.05, 6, 0.2, 0.26, LEAF, r); pot(m, x + 0.22, z + 0.08, 0.15, 0.24, lit(CLAY, 0.86)); m.tube([x + 0.22, 0.24, z + 0.08], [x + 0.22, 0.44, z + 0.08], 0.015, 0.015, 4, LEAF); m.soft(x + 0.22, 0.48, z + 0.08, 0.08, 0.08, 0.05, [RED, GOLD, PINK][Math.floor(v * 3)], r); m.tube([x + 0.1, 0.1, z + 0.32], [x + 0.36, 0.12, z + 0.32], 0.09, 0.13, 8, CLAY); return }
      case 'sacks': { for (const [u, w, y, k] of [[-0.18, 0.05, 0, 1], [0.2, 0, 0, 0.9], [0, 0.02, 0.32, 0.85]]) { m.soft(x + u, 0.2 + y, z + w, 0.24 * k, 0.22 * k, 0.2 * k, lit(hex('#d0b888'), 0.9 + r() * 0.2), r, 0.1); m.tube([x + u, 0.36 + y, z + w], [x + u, 0.48 + y, z + w], 0.05, 0.09, 6, hex('#a89058')) } m.soft(x - 0.18, 0.2, z + 0.25, 0.07, 0.08, 0.02, LEAF, r); return }
      case 'shelf': case 'drawers': { m.box(x - 0.46, 0, z - 0.24, 0.92, 1.35, 0.44, wood); m.box(x - 0.5, 1.35, z - 0.28, 1, 0.07, 0.52, lit(wood, 1.2)); for (let j = 0; j < 4; j++) for (let i = 0; i < 4; i++) { const open = r() < 0.16, u = x - 0.42 + i * 0.215, y = 0.08 + j * 0.31; m.box(u, y, z + 0.2, 0.195, 0.27, open ? 0.2 : 0.025, lit(wood, open ? 1.35 : 1.16)); m.soft(u + 0.097, y + 0.13, z + (open ? 0.41 : 0.235), 0.025, 0.025, 0.02, GOLD, r); if (open) fronds(m, u + 0.1, y + 0.24, z + 0.32, 4, 0.1, 0.12, LEAF, r) } pot(m, x - 0.2, z, 0.13, 0.2, CLAY, 1.42); fronds(m, x - 0.2, 1.62, z, 5, 0.2, 0.2, MOSS, r); return }
      case 'bench': { m.box(x - 0.46, 0.32, z - 0.18, 0.92, 0.09, 0.4, wood); for (const k of [-0.36, 0.28]) m.box(x + k, 0, z - 0.14, 0.09, 0.32, 0.32, lit(wood, 0.8)); m.soft(x, 0.42, z, 0.42, 0.06, 0.18, lit(MOSS, 1.1), r); if (v > 0.5) m.soft(x + 0.24, 0.5, z, 0.13, 0.12, 0.1, PINK, r); return }
      case 'chips': chips(m, x, z, 0.75 + v * 0.45, r); return
      case 'scales': { m.box(x - 0.3, 0, z - 0.22, 0.6, 0.55, 0.44, wood); m.tube([x, 0.55, z], [x, 1.1, z], 0.03, 0.03, 6, GOLD); m.tube([x - 0.3, 1.0, z], [x + 0.3, 1.16, z], 0.022, 0.022, 5, GOLD); for (const [u, y] of [[-0.3, 0.78], [0.3, 0.94]]) { m.tube([x + u, y, z], [x + u, y + 0.03, z], 0.1, 0.16, 10, GOLD); for (const k of [-0.12, 0.12]) m.tube([x + u + k, y + 0.03, z], [x + u, y + 0.22, z], 0.008, 0.008, 4, GOLD) } acorn(m, x - 0.3, 0.8, z, 0.5, r); m.soft(x + 0.3, 0.98, z, 0.03, 0.03, 0.03, INK, r); return }
      case 'heir': { m.tube([x, 0, z], [x, 0.12, z], 0.34, 0.3, 8, STONE); m.tube([x, 0.12, z], [x, 0.72, z], 0.2, 0.18, 8, lit(STONE, 1.15)); m.tube([x, 0.72, z], [x, 0.82, z], 0.27, 0.3, 8, STONE); acorn(m, x, 0.82, z, 1.6, r, true, lit(STONE, 1.2)); m.soft(x + 0.14, 0.14, z + 0.2, 0.16, 0.07, 0.12, MOSS, r); return }
      case 'halfheir': { m.tube([x, 0, z], [x, 0.12, z], 0.34, 0.3, 8, OAK); m.tube([x, 0.12, z], [x, 0.35, z], 0.22, 0.2, 8, OAK); m.tube([x, 0.35, z], [x, 0.5, z], 0.2, 0.09, 8, PALEWOOD); m.tube([x, 0.5, z], [x, 0.62, z], 0.09, 0.2, 8, PALEWOOD); m.tube([x, 0.62, z], [x + 0.04, 0.78, z], 0.2, 0.2, 8, OAK); m.soft(x + 0.05, 0.95, z, 0.24, 0.18, 0.24, lit(OAK, 1.2), r); bitten(m, x + 0.05, 1.05, z, 0.2, 0.14); chips(m, x + 0.16, z + 0.3, 0.45, r); return }
      case 'orchid': { pot(m, x, z, 0.2, 0.36, hex('#7a9ac0')); fronds(m, x, 0.36, z, 6, 0.26, 0.18, DEEP, r); const c = [PINK, CREAM, hex('#c89af0')][Math.floor(v * 3)]; for (const k of [-1, 1]) { m.tube([x, 0.36, z], [x + k * 0.1, 0.95, z], 0.018, 0.014, 4, DEEP); m.tube([x + k * 0.1, 0.95, z], [x + k * 0.34, 1.08, z + 0.05], 0.014, 0.01, 4, DEEP); for (let i = 0; i < 3; i++) { const u = x + k * (0.12 + i * 0.1), y = 0.96 + i * 0.04; for (let j = 0; j < 4; j++) m.soft(u + Math.cos(j * 1.57 + 0.78) * 0.05, y + Math.sin(j * 1.57 + 0.78) * 0.05, z + 0.05, 0.045, 0.045, 0.02, c, r); m.soft(u, y, z + 0.08, 0.022, 0.022, 0.02, GOLD, r) } } return }
      case 'palm': { pot(m, x, z, 0.26, 0.38, lit(CLAY, 1.05)); for (let i = 0; i < 4; i++) m.tube([x + i * 0.03, 0.38 + i * 0.2, z], [x + (i + 1) * 0.03, 0.58 + i * 0.2, z], 0.085, 0.07, 7, lit(BARK, 0.9 + (i % 2) * 0.2)); fronds(m, x + 0.12, 1.16, z, 11, 0.56, 0.24, LEAF, r); return }
      case 'chair': chair(m, x, z, wood); m.soft(x, 0.46, z, 0.19, 0.05, 0.17, lit(MOSS, 1.1), r); return
      case 'halfchair': chair(m, x, z, wood, 3); chips(m, x + 0.3, z + 0.26, 0.4, r); return
      case 'tea': { m.tube([x, 0, z], [x, 0.46, z], 0.09, 0.07, 7, wood); m.tube([x, 0.46, z], [x, 0.52, z], 0.42, 0.42, 13, lit(wood, 1.2)); m.soft(x - 0.08, 0.63, z - 0.05, 0.14, 0.11, 0.14, LEAF, r); m.tube([x + 0.04, 0.62, z - 0.05], [x + 0.17, 0.7, z - 0.05], 0.03, 0.02, 5, LEAF); for (const [u, w] of [[0.2, 0.14], [-0.2, 0.2]]) { m.soft(x + u, 0.56, z + w, 0.06, 0.05, 0.06, OAK, r); m.tube([x + u, 0.59, z + w], [x + u, 0.594, z + w], 0.045, 0.045, 7, hex('#7a4a26')) } return }
      case 'oven': { m.box(x - 0.46, 0, z - 0.32, 0.92, 0.95, 0.62, CLAY, 'brick'); m.tube([x, 0.95, z], [x, 1.2, z], 0.46, 0.28, 10, lit(CLAY, 0.9)); m.tube([x, 1.2, z - 0.05], [x, 1.9, z - 0.1], 0.13, 0.12, 8, lit(CLAY, 0.8)); m.box(x - 0.26, 0.2, z + 0.3, 0.52, 0.42, 0.015, INK); m.box(x - 0.2, 0.22, z + 0.316, 0.4, 0.2, 0.01, ORANGE, 'glow'); for (const u of [-0.16, 0.1]) m.soft(x + u, 1.0, z + 0.22, 0.12, 0.08, 0.09, PALEWOOD, r); s.light(x, 0.6, z + 0.8, 8, '#ffa050'); return }
      case 'barrel': { for (const [y, a, b] of [[0, 0.27, 0.34], [0.25, 0.34, 0.34], [0.45, 0.34, 0.27]]) m.tube([x, y, z], [x, y + 0.25, z], a, b, 10, wood, 'roof'); for (const y of [0.12, 0.55]) m.tube([x, y, z], [x, y + 0.05, z], 0.34, 0.345, 10, DEEP); m.tube([x, 0.7, z], [x, 0.71, z], 0.25, 0.25, 10, lit(wood, 1.3)); m.box(x - 0.1, 0.3, z + 0.345, 0.2, 0.14, 0.01, CREAM); return }
      case 'table': { m.box(x - 0.5, 0.48, z - 0.36, 1, 0.08, 0.72, lit(wood, 1.1)); for (const k of [-0.4, 0.4]) m.tube([x + k, 0, z], [x + k, 0.48, z], 0.05, 0.06, 6, wood); m.tube([x - 0.16, 0.56, z], [x - 0.16, 0.59, z], 0.17, 0.19, 11, CREAM); for (let i = 0; i < 4; i++) m.soft(x - 0.16 + (r() - 0.5) * 0.18, 0.63, z + (r() - 0.5) * 0.16, 0.06, 0.06, 0.06, [RED, ORANGE, LEAF][Math.floor(r() * 3)], r); m.soft(x + 0.24, 0.62, z + 0.06, 0.15, 0.09, 0.1, PALEWOOD, r); return }
      case 'jam': { for (const y of [0.42, 0.88]) m.box(x - 0.45, y, z - 0.2, 0.9, 0.05, 0.4, lit(wood, 1.1)); for (const k of [-0.44, 0.38]) m.box(x + k, 0, z - 0.2, 0.06, 0.95, 0.4, wood); for (const y of [0.02, 0.47, 0.93]) for (let i = 0; i < 4; i++) if (r() < 0.85) { const c = [RED, hex('#8a3a8a'), ORANGE, LEAF][Math.floor(r() * 4)], u = x - 0.32 + i * 0.21; m.tube([u, y, z + 0.04], [u, y + 0.22, z + 0.04], 0.085, 0.085, 8, c); m.tube([u, y + 0.22, z + 0.04], [u, y + 0.27, z + 0.04], 0.1, 0.08, 8, CREAM) } return }
      case 'crib': { m.box(x - 0.36, 0.26, z - 0.24, 0.72, 0.06, 0.48, wood); for (const w of [-0.24, 0.2]) { for (let i = 0; i < 7; i++) m.box(x - 0.36 + i * 0.113, 0.3, z + w, 0.035, 0.34, 0.035, lit(wood, 1.15)); m.box(x - 0.38, 0.64, z + w - 0.01, 0.76, 0.05, 0.06, lit(wood, 1.2)) } for (const k of [-0.34, 0.3]) { m.box(x + k, 0.1, z - 0.24, 0.05, 0.6, 0.48, wood); m.tube([x + k, 0.1, z - 0.34], [x + k, 0.03, z], 0.035, 0.035, 5, wood); m.tube([x + k, 0.03, z], [x + k, 0.1, z + 0.34], 0.035, 0.035, 5, wood) } m.soft(x, 0.38, z, 0.28, 0.08, 0.17, CREAM, r); m.soft(x, 0.46, z, 0.06, 0.05, 0.05, lit(MOSS, 1.2), r); m.tube([x + 0.32, 0.7, z - 0.2], [x + 0.32, 1.35, z - 0.2], 0.02, 0.02, 4, GOLD); m.tube([x + 0.32, 1.35, z - 0.2], [x, 1.4, z], 0.02, 0.015, 4, GOLD); for (let i = 0; i < 3; i++) { const u = x - 0.14 + i * 0.14; m.tube([u, 1.12 + (i % 2) * 0.08, z], [u, 1.4, z], 0.006, 0.006, 3, CREAM); acorn(m, u, 0.95 + (i % 2) * 0.08, z, 0.42, r, false) } return }
      case 'blocks': { for (const [u, w, y, c] of [[-0.17, 0, 0, RED], [0.12, 0.08, 0, GOLD], [-0.03, 0.02, 0.24, BLUE]] as const) { m.box(x + u - 0.12, y, z + w - 0.12, 0.24, 0.24, 0.24, c); m.soft(x + u, y + 0.12, z + w + 0.125, 0.06, 0.07, 0.008, CREAM, r) } return }
      case 'rattle': { m.tube([x - 0.3, 0.12, z + 0.1], [x + 0.1, 0.2, z], 0.04, 0.04, 6, wood); acorn(m, x + 0.2, 0.0, z, 1.1, r, false, GOLD); return }
      case 'easel': { for (const k of [-0.28, 0.28]) m.tube([x + k, 0, z + 0.12], [x + k * 0.3, 1.5, z - 0.06], 0.03, 0.025, 5, wood); m.tube([x, 0, z - 0.34], [x, 1.4, z - 0.08], 0.025, 0.025, 5, wood); m.box(x - 0.34, 0.5, z + 0.08, 0.68, 0.72, 0.03, CREAM); acorn(m, x, 0.62, z + 0.13, 0.9, r); m.box(x - 0.36, 0.45, z + 0.06, 0.72, 0.05, 0.12, wood); return }
      case 'shrooms': { const c = [hex('#8ae0d0'), hex('#b8a0f0')][v > 0.5 ? 1 : 0]; shroom(m, x, 0, z, 1.7 + v * 0.6, c, r, true); shroom(m, x + 0.32, 0, z + 0.22, 0.9, c, r, true); shroom(m, x - 0.3, 0, z + 0.16, 0.7, ORANGE, r); s.light(x, 0.9, z + 0.5, 7, v > 0.5 ? '#c0a8ff' : '#8ff0e0'); return }
      case 'orange': { m.box(x - 0.28, 0, z - 0.28, 0.56, 0.44, 0.56, lit(wood, 1.1)); for (const u of [-0.3, 0.24]) for (const w of [-0.3, 0.24]) { m.box(x + u, 0, z + w, 0.06, 0.52, 0.06, CREAM); m.soft(x + u + 0.03, 0.54, z + w + 0.03, 0.045, 0.045, 0.045, CREAM, r) } m.tube([x, 0.44, z], [x, 0.85, z], 0.06, 0.05, 6, BARK); m.soft(x, 1.15, z, 0.42, 0.38, 0.42, lit(DEEP, 1.15), r, 0.12); for (let i = 0; i < 9; i++) { const a = i * 2.4, h = 0.92 + (i % 4) * 0.14, q = 0.4 - Math.abs(h - 1.12) * 0.35; m.soft(x + Math.cos(a) * q, h, z + Math.sin(a) * q, 0.075, 0.075, 0.075, ORANGE, r) } return }
      case 'ladder': { for (const k of [-0.2, 0.2]) { m.tube([x + k, 0, z + 0.26], [x + k * 0.7, 1.5, z], 0.03, 0.03, 5, wood); m.tube([x + k, 0, z - 0.26], [x + k * 0.7, 1.5, z], 0.025, 0.025, 5, lit(wood, 0.8)) } for (let i = 1; i < 6; i++) m.box(x - 0.2 + i * 0.01, i * 0.25, z + 0.26 - i * 0.045 - 0.03, 0.4 - i * 0.02, 0.035, 0.07, lit(wood, 1.15)); return }
      case 'basket': { m.tube([x, 0, z], [x, 0.3, z], 0.26, 0.35, 11, hex('#c89a58'), 'roof'); m.tube([x, 0.28, z], [x, 0.33, z], 0.37, 0.37, 11, hex('#a87a40')); for (let i = 0; i < 10; i++) m.soft(x + (r() - 0.5) * 0.44, 0.36 + r() * 0.08, z + (r() - 0.5) * 0.44, 0.085, 0.085, 0.085, lit(ORANGE, 0.9 + r() * 0.2), r); return }
      case 'stool': { m.tube([x, 0, z], [x, 0.3, z], 0.21, 0.19, 9, BARK); m.tube([x, 0.3, z], [x, 0.31, z], 0.18, 0.18, 9, PALEWOOD); if (v > 0.3) { m.box(x - 0.13, 0.31, z - 0.13, 0.26, 0.09, 0.26, [RED, BLUE, DEEP][Math.floor(v * 3)]); if (v > 0.55) acorn(m, x, 0.39, z, 0.6, r) } return }
      case 'round': { m.tube([x, 0, z], [x, 0.3, z], 0.5, 0.36, 10, BARK); m.tube([x, 0.3, z], [x, 0.42, z], 0.92, 0.95, 16, lit(OAK, 1.05)); for (let i = 0; i < 4; i++) m.tube([x, 0.42 + i * 0.003, z], [x, 0.423 + i * 0.003, z], 0.86 - i * 0.2, 0.86 - i * 0.2, 16, i % 2 ? lit(PALEWOOD, 0.85) : PALEWOOD); for (let i = 0; i < 5; i++) bitten(m, x + Math.cos(0.4 + i * 0.22) * 0.9, 0.36, z + Math.sin(0.4 + i * 0.22) * 0.9, 0.11, 0.12); m.box(x - 0.3, 0.435, z - 0.1, 0.24, 0.01, 0.3, CREAM); m.box(x + 0.05, 0.435, z + 0.1, 0.26, 0.01, 0.2, CREAM); m.tube([x + 0.3, 0.43, z - 0.3], [x + 0.3, 0.55, z - 0.3], 0.06, 0.05, 7, INK); m.tube([x + 0.3, 0.52, z - 0.3], [x + 0.4, 0.86, z - 0.34], 0.012, 0.035, 4, LEAF); return }
      case 'papers': { for (let i = 0; i < 18; i++) m.box(x - 0.2 + (r() - 0.5) * 0.06, i * 0.035, z - 0.15 + (r() - 0.5) * 0.06, 0.4, 0.033, 0.3, lit(CREAM, 0.84 + r() * 0.2)); acorn(m, x, 0.63, z, 0.55, r, false); return }
      case 'couch': { m.box(x - 0.46, 0.12, z - 0.24, 0.92, 0.22, 0.5, wood); m.soft(x, 0.38, z + 0.02, 0.44, 0.11, 0.24, lit(MOSS, 1.15), r); m.box(x - 0.46, 0.3, z - 0.28, 0.92, 0.46, 0.09, lit(wood, 1.1)); m.soft(x - 0.3, 0.52, z, 0.13, 0.12, 0.13, PINK, r); m.soft(x + 0.3, 0.52, z, 0.13, 0.12, 0.13, CREAM, r); for (const k of [-0.4, 0.4]) m.tube([x + k, 0, z + 0.18], [x + k, 0.12, z + 0.18], 0.03, 0.04, 5, GOLD); return }
      case 'bed': { m.box(x - 0.36, 0.12, z - 0.42, 0.72, 0.14, 0.88, wood); m.box(x - 0.38, 0, z - 0.46, 0.76, 0.85, 0.07, lit(wood, 1.15)); m.box(x - 0.38, 0, z + 0.42, 0.76, 0.42, 0.06, lit(wood, 1.1)); m.box(x - 0.33, 0.26, z - 0.38, 0.66, 0.1, 0.8, CREAM); m.soft(x, 0.42, z - 0.26, 0.24, 0.08, 0.12, lit(CREAM, 1.05), r); for (let i = 0; i < 4; i++) for (let j = 0; j < 3; j++) m.box(x - 0.35 + i * 0.175, 0.3, z - 0.06 + j * 0.16, 0.175, 0.1, 0.16, (i + j) % 2 ? [hex('#c86a6a'), BLUE, DEEP][Math.floor(v * 3)] : CREAM); return }
      case 'slippers': { for (const k of [-0.1, 0.1]) m.soft(x + k, 0.05, z, 0.075, 0.05, 0.14, PINK, r); return }
      case 'spare': {
        // A door that is off duty, asleep against the wall.
        m.box(x - 0.42, 0, z - 0.2, 0.84, 1.55, 0.16, lit(BARK, 1.1)); for (let i = 0; i < 5; i++) m.tube([x - 0.34 + i * 0.17, 0, z - 0.04], [x - 0.34 + i * 0.17, 1.5, z - 0.04], 0.05, 0.045, 5, lit(BARK, 0.85 + r() * 0.4)); for (const u of [-0.17, 0.17]) { m.soft(x + u, 1.12, z, 0.12, 0.085, 0.06, lit(BARK, 1.4), r); m.box(x + u - 0.1, 1.07, z + 0.05, 0.2, 0.025, 0.02, INK) } m.soft(x, 0.9, z + 0.04, 0.09, 0.09, 0.09, hex('#d08a68'), r); m.soft(x, 0.7, z + 0.01, 0.07, 0.06, 0.05, INK, r); for (let i = 0; i < 3; i++) for (let j = 0; j < 2; j++) m.box(x - 0.42 + i * 0.28, j * 0.24, z - 0.02, 0.28, 0.24, 0.07, (i + j) % 2 ? BLUE : CREAM); return }
      case 'sawhorse': { m.box(x - 0.42, 0.5, z - 0.05, 0.84, 0.1, 0.1, wood); for (const k of [-0.32, 0.32]) for (const w of [-0.2, 0.2]) m.tube([x + k * 1.1, 0, z + w], [x + k, 0.5, z], 0.035, 0.035, 5, wood); m.tube([x - 0.45, 0.72, z], [x + 0.2, 0.72, z], 0.13, 0.13, 9, BARK); m.tube([x + 0.2, 0.72, z], [x + 0.42, 0.72, z], 0.13, 0.02, 9, PALEWOOD); chips(m, x + 0.3, z + 0.2, 0.5, r); return }
      case 'logs': { for (const [u, y] of [[-0.24, 0.17], [0.18, 0.17], [-0.02, 0.46]]) { const c = lit(BARK, 0.85 + r() * 0.35); m.tube([x + u, y, z - 0.42], [x + u, y, z + 0.38], 0.18, 0.18, 9, c); m.tube([x + u, y, z + 0.38], [x + u, y, z + 0.54], 0.18, 0.02, 9, lit(PALEWOOD, 1.05)) } return }
      case 'halftable': { m.quad([x - 0.48, 0.5, z + 0.36], [x + 0.4, 0.16, z + 0.36], [x + 0.4, 0.16, z - 0.36], [x - 0.48, 0.5, z - 0.36], lit(wood, 1.2)); m.quad([x - 0.48, 0.42, z + 0.36], [x + 0.4, 0.08, z + 0.36], [x + 0.4, 0.16, z + 0.36], [x - 0.48, 0.5, z + 0.36], wood); for (const w of [-0.28, 0.28]) { m.tube([x - 0.38, 0, z + w], [x - 0.38, 0.44, z + w], 0.045, 0.05, 6, wood); bitten(m, x + 0.3, 0, z + w, 0.05, 0.12) } for (let i = 0; i < 4; i++) bitten(m, x + 0.38, 0.1, z - 0.27 + i * 0.18, 0.07, 0.1); chips(m, x + 0.42, z + 0.42, 0.45, r); return }
      case 'stump': { m.tube([x, 0, z], [x, 0.4, z], 0.42, 0.34, 10, BARK); bitten(m, x, 0.4, z, 0.34, 0.34); return }
    }
  },
  hole: { side: lit(EARTH, 1.05), floor: hex('#18261e'), down: 1.7 },
  fountain: { stone: mix(STONE, MOSS, 0.2), water: '#a0ffd8' },
  fit(s) {
    const { d, kit } = s, t = hallOf(d), at = new THREE.Matrix4(), q = new THREE.Quaternion(), pos = new THREE.Vector3(), one = new THREE.Vector3(), up = new THREE.Vector3(0, 1, 0)
    // What never moves: soil with stones around it, the uncle, and what grows at the bottom of the pits.
    const still = new Model(), r = rng(41)
    { const [x, z] = spot(d, 'great'); uncle(still, x, z, r) }
    for (const p of t.plots) p.sites.forEach((o, side) => {
      still.tube([o.x, 0, o.y], [o.x, 0.035, o.y], 0.6, 0.5, 12, lit(EARTH, 0.9)); still.tube([o.x, 0.035, o.y], [o.x, 0.05, o.y], 0.34, 0.2, 10, lit(EARTH, 1.12)); for (let i = 0; i < 11; i++) { const a = i * 0.571 + 0.2; still.soft(o.x + Math.cos(a) * 0.58, 0.04, o.y + Math.sin(a) * 0.58, 0.085, 0.06, 0.075, lit(STONE, 0.9 + r() * 0.3), r) }
      if (p.kind !== 'pit') return
      // A finger post beside it, to say how far it is.
      const b = p.sites[1 - side], u = Math.sign(b.x - o.x), v = Math.sign(b.y - o.y), wide = p.rows.length > LONG, x = o.x + (v ? 1.05 : u * 0.12), z = o.y + (u ? -1.05 : v * 0.12), c = wide ? RED : LEAF
      still.tube([x, 0, z], [x, 0.62, z], 0.04, 0.035, 5, OAK); if (u) { still.box(x + (u > 0 ? -0.14 : -0.26), 0.5, z - 0.03, 0.4, 0.2, 0.06, c); still.tri([x + u * 0.26, 0.46, z + 0.031], [x + u * (u > 0 ? 0.46 : 0.26), u > 0 ? 0.6 : 0.74, z + 0.031], [x + u * (u > 0 ? 0.26 : 0.46), u > 0 ? 0.74 : 0.6, z + 0.031], c) } else { still.box(x - 0.17, 0.42, z - 0.03, 0.34, 0.26, 0.06, c); still.tri([x - 0.24, v < 0 ? 0.66 : 0.44, z + 0.035], v < 0 ? [x + 0.24, 0.66, z + 0.035] : [x, 0.24, z + 0.035], v < 0 ? [x, 0.86, z + 0.035] : [x + 0.24, 0.44, z + 0.035], c) }
      for (let i = 0; i < (wide ? 2 : 1); i++) still.soft(x + (wide ? (i - 0.5) * 0.16 : 0), 0.56, z + 0.045, 0.05, 0.05, 0.02, CREAM, r)
    })
    const lamps: [number, number][] = []
    for (const k of t.pits) { if (hash2(k, 5) > 0.15) continue; const x = (k % s.area.w) + 0.3 + hash2(k, 2) * 0.4, z = Math.floor(k / s.area.w) + 0.3 + hash2(k, 3) * 0.4, c = [hex('#7ae0c0'), hex('#a0f090'), hex('#8ac0f0')][k % 3]; shroom(still, x, -1.7, z, 1.1 + hash2(k, 4) * 1.1, c, r, true); if (hash2(k, 6) < 0.3) lamps.push([x, z]) }
    for (const [x, z] of lamps) s.light(x, -0.5, z, 6, '#80ffc0')
    kit.add(still)
    // Rugs.
    const rug = (p: Pixels, room: string, u: number, v: number, w: number, h: number) => { const [x, z] = spot(d, room, u, v), g = new THREE.Mesh(kit.keep(new THREE.PlaneGeometry(w, h)), kit.keep(new THREE.MeshLambertMaterial({ map: kit.keep(pixelated(p)), transparent: true, alphaTest: 0.5 }))); g.rotation.x = -Math.PI / 2; g.position.set(x, 0.012, z); g.receiveShadow = true; kit.group.add(g) }
    rug(leafRug(72, 72, DEEP, GOLD), 'great', 0, 0, 8.4, 8.4); rug(leafRug(64, 64, hex('#a8483e'), GOLD), 'council', 0, 0, 7, 7); rug(leafRug(40, 40, hex('#4a6a9a'), CREAM), 'cradle', 0, 0, 4.4, 4.4); rug(leafRug(72, 72, hex('#8a3a4a'), GOLD, true), 'lodging', 0, 1, 7, 7); rug(leafRug(40, 40, DEEP, CREAM), 'porch', 0, 0, 4, 4)
    // The beds, with what sleeps in them.
    const up2: Record<Seed, Model> = { bean: grownUp('bean'), cap: grownUp('cap'), bell: grownUp('bell'), nut: grownUp('nut') }, SMALL: Record<Seed, number> = { bean: 0.6, cap: 0.55, bell: 0.7, nut: 0.55 }
    const beds = SEEDS.map(k => { const o = t.beds[k]; s.put(cot({ bean: LEAF, cap: RED, bell: BLUE, nut: GOLD }[k]), o.x, o.y, o); const g = new THREE.Group(); kit.add(up2[k], g, o); g.position.set(o.x, 0.34, o.y - 0.12); kit.group.add(g); s.light(o.x, 1.2, o.y + 0.7, 6, '#fff0b0'); return { k, g } })
    // What is carried, over one's head, and what is planted. Of a bean, a walnut and a bluebell there is one; a mushroom has a twin on the far side.
    const hand = SEEDS.map(k => { const g = new THREE.Group(); kit.add(up2[k], g); g.scale.setScalar(SMALL[k] * 1.15); g.visible = false; kit.group.add(g); return g })
    const plants = SEEDS.map(k => [0, 1].map(() => { const g = new THREE.Group(); kit.add(up2[k], g); g.visible = false; kit.group.add(g); return g })), press = [0, 0]
    // Rows of leaves over the pits.
    const rows = t.plots.flatMap(p => p.rows.map((row, i) => ({ p, i, x: (row[1] % s.area.w) + 0.5, z: Math.floor(row[1] / s.area.w) + 0.5, side: p.sites[0].y === p.sites[1].y, size: 0 }))), mats = s.many(mat(), rows.length)
    // The doors.
    const doors = t.plots.filter(p => p.link).map(p => {
      const l = p.link!, g = new THREE.Group(), a = new THREE.Group(), b = new THREE.Group()
      if (p.kind === 'sleeper') { s.gate(l, sleeper()); s.light(l.x, 1.5, l.y + 0.8, 7, '#ffe0a0') }
      else {
        g.position.set(l.ns ? l.x - 1.5 : l.x, 0, l.ns ? l.y : l.y + 1.5); if (!l.ns) g.rotation.y = Math.PI / 2
        if (p.kind === 'brambles') { kit.add(brambles(3), a, p.door); kit.add(brambles(4), b, p.door); b.position.x = 3; b.rotation.y = Math.PI } else kit.add(p.kind === 'logs' ? logs() : dam(), a, p.door)
        if (p.kind === 'logs') { const m = new Model(); for (const u of [0.22, 2.78]) { m.tube([u, 0, 0], [u, 1.75, 0], 0.17, 0.13, 8, CREAM); m.soft(u, 1.8, 0, 0.36, 0.17, 0.4, RED, rng(5)); m.soft(u, 1.95, 0.14, 0.07, 0.03, 0.07, CREAM, rng(6)) } kit.add(m, b) }
        g.add(a, b); kit.group.add(g)
      }
      return { p, a, b, open: l.open ? 1 : 0 }
    })
    const zs = doors.filter(o => o.p.kind === 'sleeper').flatMap(o => [0, 1, 2].map(i => { const g = s.sheet(snore(), 0.34, 0.34); g.renderOrder = 4; kit.group.add(g); return { o, i, g } }))
    let tossed = false
    const size = new Float32Array(rows.length)
    return {
      frame(sim, clock, dt) {
        const ease = (k: number) => 1 - Math.exp(-dt * k), me = sim.player, out = (k: number) => (k <= 0 ? 0 : k >= 1 ? 1 : 1 + 2.4 * (k - 1) ** 3 + 1.4 * (k - 1) ** 2)
        beds.forEach(({ k, g }) => { const home = t.at[k] === BED, to = home ? SMALL[k] : 0; g.scale.setScalar(Math.max(0.001, g.scale.x + (to - g.scale.x) * ease(9))); g.visible = g.scale.x > 0.02; g.rotation.z = Math.sin(clock * 1.2 + k.length) * 0.05; g.scale.y = g.scale.x * (1 + Math.sin(clock * 1.7 + k.length) * 0.03) })
        SEEDS.forEach((k, i) => {
          const g = hand[i], p = t.plots[t.at[k]] as Plot | undefined
          g.visible = t.at[k] === HAND
          if (g.visible) { g.position.set(me.x + 0.1, me.z + 1.72 + Math.sin(clock * 4) * 0.02, me.y); g.rotation.z = Math.sin(clock * 5) * 0.06 - me.vx * 0.03 }
          plants[i].forEach((o, side) => {
            const site = p?.sites[side]
            o.visible = !!p && !!site && (side === p.from || (p.kind === 'pit' && (k === 'cap' || k === 'bean') && suits(p, k)))
            if (!p || !site || !o.visible) return
            const good = suits(p, k), late = side === p.from ? 0 : k === 'bean' ? 0.7 : 0.35, n = out(Math.max(0, Math.min(1, (p.grown - late) / (1 - late)))), big = (good ? (k === 'cap' && p.kind !== 'pit' ? 0.8 : 1) : 0.6) * (k === 'bean' && good ? 0.75 : 1)
            // One that somebody has just been thrown by is pressed flat, and springs up.
            press[side] *= 1 - ease(5); const flat = k === 'cap' ? 1 - press[side] * Math.cos(press[side] * 14) * 0.6 : 1
            const ring = k === 'bell' && good && p.since > 0 && p.since < 2.4 ? Math.sin(clock * 26) * 0.22 : 0, chewed = p.kind === 'dam' && good && p.since > 0.2 ? Math.sin(clock * 34) * 0.07 + Math.max(0, p.since - 1.4) * 2.2 : 0
            o.position.set(site.x, 0.03, site.y); o.scale.set(Math.max(0.001, n * big * (2 - flat)), Math.max(0.001, n * big * flat), Math.max(0.001, n * big * (2 - flat))); o.rotation.z = ring + chewed + Math.sin(clock * 1.6 + i) * 0.03
          })
        })
        if (sim.blown && !tossed) { const p = t.plots[t.at.cap]; p?.sites.forEach((o, i) => { if (Math.hypot(o.x - me.x, o.y - me.y) < 1.2) press[i] = 1 }) }
        tossed = !!sim.blown
        rows.forEach((o, n) => {
          const { p, i } = o, has = planted(t, p), len = p.rows.length, ran = has === 'bean' && suits(p, 'bean') ? p.grown * (len + 0.4) : 0, to = t.calm ? 1 : Math.max(0, Math.min(1, ran - (p.from ? len - 1 - i : i)))
          size[n] += (to - size[n]) * ease(to > size[n] ? 16 : 9)
          const k = size[n], pop = k * (1 + Math.sin(k * Math.PI) * 0.18)
          at.compose(pos.set(o.x, -0.02 - (1 - k) * 0.35 + Math.sin(clock * 1.5 + i * 0.9) * 0.012 * k, o.z), q.setFromAxisAngle(up, o.side ? Math.PI / 2 : i % 2 ? Math.PI : 0), k < 0.01 ? one.setScalar(0.0001) : one.set(pop, k, k)); mats.setMatrixAt(n, at)
        })
        mats.instanceMatrix.needsUpdate = true
        for (const o of doors) {
          const { p, a, b } = o, to = p.link!.open ? 1 : 0
          o.open += (to - o.open) * ease(to ? 5 : 8)
          if (p.kind === 'logs') { a.position.y = o.open * 1.85; b.scale.set(1, Math.max(0.001, o.open), 1); b.visible = o.open > 0.03 }
          else if (p.kind === 'brambles') { a.scale.x = b.scale.x = 1 - o.open * 0.86; a.scale.y = b.scale.y = 1 - o.open * 0.15 }
          else if (p.kind === 'dam') { a.scale.y = Math.max(0.02, 1 - o.open * 0.97); a.position.x = p.since > 0.2 && !to && planted(t, p) === 'nut' ? Math.sin(clock * 40) * 0.025 : 0; a.visible = o.open < 0.97 }
        }
        for (const { o, i, g } of zs) { const l = o.p.link!, u = (clock * 0.32 + i / 3) % 1, asleep = !l.open && !(planted(t, o.p) === 'bell' && o.p.since > 0.8); g.visible = asleep; const back = l.ns ? 0 : -0.7; g.position.set(l.x + back + 0.3 + u * 0.5 + Math.sin(u * 7) * 0.12, 1.9 + u * 1.2, l.y + (l.ns ? 0.7 : 0)); g.scale.setScalar(0.5 + u * 0.9); (g.material as THREE.MeshBasicMaterial).opacity = Math.sin(u * Math.PI) * 0.9 }
      },
    }
  },
}

/** A round rug with a wreath of leaves on it, or what the Regent has left of one. */
function leafRug(w: number, h: number, c: RGB, edge: RGB, eaten = false): Pixels {
  const p = new Pixels(w, h), cx = w / 2 - 0.5, cy = h / 2 - 0.5, R = w / 2 - 1
  p.rect(0, 0, w, h, (x, y) => {
    const a = Math.atan2(y - cy, x - cx), q = Math.hypot(x - cx, y - cy) / R
    if (q > 1 || (eaten && [[0.7, 0.62, 0.34], [-0.75, 0.55, 0.26], [0.2, 0.98, 0.3], [-0.95, -0.35, 0.24], [0.98, -0.2, 0.2]].some(([u, v, k]) => { const e = Math.hypot((x - cx) / R - u, (y - cy) / R - v), n = Math.atan2((y - cy) / R - v, (x - cx) / R - u); return e < k - Math.abs(Math.sin(n * 7)) * 0.05 }))) return null
    const leaf = Math.abs(Math.sin(a * 8)), ring = q > 0.62 && q < 0.86
    return q > 0.94 ? edge : q > 0.9 ? lit(c, 0.7) : ring && Math.abs(q - 0.74) < 0.1 * leaf ? (Math.abs(q - 0.74) < 0.018 ? lit(LEAF, 0.8) : LEAF) : q < 0.3 && Math.abs(Math.sin(a * 2.5)) > q * 2.6 ? edge : q > 0.42 && q < 0.45 ? edge : hash2(x >> 1, y >> 1, 7) > 0.85 ? lit(c, 1.12) : c
  })
  return p
}
