import * as THREE from 'three'
import { Model } from '../../../../art/models.ts'
import { hex, lit, mix, Pixels, type RGB } from '../../../../art/pixels.ts'
import { type Deep, type Room, within } from '../../../../world/dungeons/deep.ts'
import { BREATH, COUNTERS, crustOf, holdOf, MELTS, numberOf, RUNS, runTiles, type Stream, trayAt, TRAYS, WAYS } from '../../../../world/dungeons/keeps/cinders.ts'
import { named, spot } from '../../../../world/dungeons/keeps/drawing.ts'
import { hash2, type Rng, rng } from '../../../../world/rng.ts'
import { pixelated } from '../../inside.ts'
import type { Style } from '../frame.ts'

// The Cinder Hold: a very good house inside a volcano. Burgundy wallpaper, brass and cream china, all of it a little scorched, and
// lava let into the floor as other people have a pond. Each room is what somebody of rank has to have, and each has had a bad day.

const PAPER = hex('#8a3b40'), WOOD = hex('#5a3530'), BRASS = hex('#e0a84a'), CREAM = hex('#f0e4cc'), CHAR = hex('#2c2228'), BASALT = hex('#5b4d55'), IRON = hex('#4c4653'), SILVER = hex('#d6dce6'), HOT = hex('#ff8a2e'), WHITE_HOT = hex('#ffe89a'), LEATHER = hex('#a8623a'), PLUM = hex('#7a3558'), COPPER = hex('#d0784a'), CLOTH = hex('#e9e2dc'), BLUE = hex('#5f8fb0'), RED = hex('#d8453a')
type V3 = [number, number, number]

/** A cup, as large as one likes, cracked or whole. */
function cup(m: Model, x: number, y: number, z: number, k: number, r: Rng, c = CREAM) {
  m.tube([x, y, z], [x, y + 0.015 * k, z], 0.13 * k, 0.15 * k, 10, lit(c, 0.92)); m.tube([x, y + 0.015 * k, z], [x, y + 0.13 * k, z], 0.05 * k, 0.095 * k, 9, c); m.tube([x, y + 0.131 * k, z], [x, y + 0.133 * k, z], 0.08 * k, 0.08 * k, 9, hex('#8a4a26'))
  m.tube([x + 0.09 * k, y + 0.1 * k, z], [x + 0.14 * k, y + 0.07 * k, z], 0.014 * k, 0.014 * k, 4, c); m.tube([x + 0.14 * k, y + 0.07 * k, z], [x + 0.07 * k, y + 0.04 * k, z], 0.014 * k, 0.014 * k, 4, c)
  if (r() < 0.6) m.box(x - 0.06 * k, y + 0.03 * k, z + 0.075 * k, 0.012 * k, 0.09 * k, 0.012 * k, CHAR)
}
function teapot(m: Model, x: number, y: number, z: number, k: number, r: Rng, c = CREAM) {
  m.tube([x, y, z], [x, y + 0.05 * k, z], 0.2 * k, 0.22 * k, 12, BRASS); m.soft(x, y + 0.27 * k, z, 0.34 * k, 0.25 * k, 0.34 * k, c, r); m.tube([x, y + 0.47 * k, z], [x, y + 0.53 * k, z], 0.18 * k, 0.12 * k, 12, lit(c, 1.05)); m.soft(x, y + 0.57 * k, z, 0.05 * k, 0.05 * k, 0.05 * k, BRASS, r)
  m.tube([x - 0.28 * k, y + 0.2 * k, z], [x - 0.5 * k, y + 0.46 * k, z], 0.08 * k, 0.045 * k, 7, lit(c, 0.95))
  const at = (a: number): V3 => [x + (0.32 + Math.cos(a) * 0.16) * k, y + (0.28 + Math.sin(a) * 0.17) * k, z]
  for (let i = 0; i < 5; i++) m.tube(at(-1.6 + i * 0.64), at(-0.96 + i * 0.64), 0.035 * k, 0.035 * k, 5, BRASS)
  // A crack, mended with gold.
  for (const [u, v, w] of [[-0.05, 0.38, 0.09], [0.0, 0.3, 0.1], [-0.04, 0.2, 0.09]]) m.box(x + u * k, y + v * k - 0.05 * k, z + (0.315 - Math.abs(v - 0.27) * 0.45) * k, 0.02 * k, w * k, 0.02 * k, lit(BRASS, 1.1))
}
/** A tray as large as a carpet, which is what they float on. Its corner is at 0. */
function tray(): Model {
  const m = new Model(), r = rng(5)
  m.box(0.04, -0.2, 0.04, 1.92, 0.12, 1.92, lit(SILVER, 0.6)); m.box(0, -0.08, 0, 2, 0.08, 2, SILVER); m.box(0.2, 0, 0.2, 1.6, 0.008, 1.6, lit(SILVER, 0.86)); m.box(0.26, 0.004, 0.26, 1.48, 0.008, 1.48, lit(SILVER, 1.02))
  for (let i = 0; i < 12; i++) { const a = (i / 12) * 6.283; m.tube([1 + Math.cos(a) * 0.52, 0.012, 1 + Math.sin(a) * 0.52], [1 + Math.cos(a) * 0.52, 0.02, 1 + Math.sin(a) * 0.52], 0.16, 0.16, 8, CLOTH) }
  m.tube([1, 0.012, 1], [1, 0.024, 1], 0.55, 0.55, 18, CLOTH); m.tube([1, 0.024, 1], [1, 0.028, 1], 0.3, 0.3, 14, lit(CLOTH, 0.9))
  for (const s of [0, 1.92]) { m.box(0, 0, s, 2, 0.1, 0.08, lit(SILVER, 1.12)); m.box(s, 0, 0, 0.08, 0.1, 2, lit(SILVER, 1.12)) }
  for (const s of [-0.12, 2.04]) { m.tube([s, 0.1, 0.65], [s, 0.1, 1.35], 0.05, 0.05, 6, BRASS); for (const v of [0.65, 1.35]) m.tube([s, 0.1, v], [s > 0 ? 1.96 : 0.04, 0.05, v], 0.05, 0.05, 6, BRASS) }
  cup(m, 0.34, 0.01, 0.34, 1, r); cup(m, 1.68, 0.01, 1.66, 1, r)
  return m
}
/** A slab of crust, of which no two edges are alike; pale, so that it can be of any color. */
function slab(seed: number): Model {
  const m = new Model(), r = rng(seed), n = 9, c = hex('#c8b8bc'), at = Array.from({ length: n }, (_, i) => { const a = (i / n) * 6.283, q = 0.5 / Math.max(Math.abs(Math.cos(a)), Math.abs(Math.sin(a))) * (0.9 + r() * 0.09); return [Math.cos(a) * q, Math.sin(a) * q] as const })
  for (let i = 0; i < n; i++) {
    const [a, b] = at[i], [e, f] = at[(i + 1) % n], k = 0.72
    m.quad([e, -0.3, f], [a, -0.3, b], [a, -0.03, b], [e, -0.03, f], lit(c, 0.55)); m.quad([e, -0.03, f], [a, -0.03, b], [a * k, 0, b * k], [e * k, 0, f * k], lit(c, 0.78 + r() * 0.16)); m.tri([e * k, 0, f * k], [a * k, 0, b * k], [0, 0.006, 0], lit(c, 0.92 + r() * 0.12))
  }
  for (let i = 0; i < 3; i++) m.soft((r() - 0.5) * 0.5, 0, (r() - 0.5) * 0.5, 0.06, 0.015, 0.05, lit(c, 0.8), r)
  return m
}
/** A valve wheel lying on a post, with an arrow on it that says which way it pours. */
function valve(k: number): { post: Model; round: Model } {
  const post = new Model(), round = new Model(), r = rng(8), n = 14
  post.tube([0, 0, 0], [0, 0.14, 0], 0.46 * k, 0.42 * k, 12, IRON); post.tube([0, 0.14, 0], [0, 0.72 * k, 0], 0.2 * k, 0.15 * k, 10, lit(IRON, 1.25)); for (const y of [0.24, 0.6]) post.tube([0, y * k, 0], [0, (y + 0.07) * k, 0], 0.24 * k, 0.24 * k, 10, BRASS)
  const at = (i: number, q = 0.5): V3 => [Math.cos((i / n) * 6.283) * q * k, 0.9 * k, Math.sin((i / n) * 6.283) * q * k]
  for (let i = 0; i < n; i++) round.tube(at(i), at(i + 1), 0.055 * k, 0.055 * k, 6, RED)
  for (let i = 0; i < 6; i++) { const [x, , z] = at((i * n) / 6); round.tube([0, 0.86 * k, 0], [x, 0.9 * k, z], 0.035 * k, 0.03 * k, 5, BRASS) }
  round.soft(0, 0.92 * k, 0, 0.13 * k, 0.1 * k, 0.13 * k, BRASS, r)
  // It points east as it is made.
  round.box(0.1 * k, 0.97 * k, -0.07 * k, 0.62 * k, 0.05 * k, 0.14 * k, lit(BRASS, 1.1)); round.tri([0.98 * k, 1.0 * k, 0], [0.66 * k, 1.02 * k, -0.2 * k], [0.66 * k, 1.02 * k, 0.2 * k], WHITE_HOT, 'glow'); round.tri([0.98 * k, 1.0 * k, 0], [0.66 * k, 1.02 * k, 0.2 * k], [0.66 * k, 1.02 * k, -0.2 * k], WHITE_HOT, 'glow'); round.box(0.62 * k, 0.94 * k, -0.2 * k, 0.05 * k, 0.09 * k, 0.4 * k, BRASS)
  return { post, round }
}
/** A flat piece with straight sides, seen from above as pts, which run with the clock as one looks down on them. */
function plate(m: Model, pts: [number, number][], y0: number, y1: number, c: RGB) { for (let i = 0; i < pts.length; i++) { const [e, f] = pts[i], [a, b] = pts[(i + 1) % pts.length]; m.quad([a, y0, b], [e, y0, f], [e, y1, f], [a, y1, b], lit(c, 0.8)); m.tri([0, y1, 0], [a, y1, b], [e, y1, f], c) } }
/** As for a hearth, but for somebody to jump on: two boards like a pear, a bag between them, and a brass snout. */
const PEAR: [number, number][] = [[0.62, 0.1], [0.42, 0.3], [0.1, 0.42], [-0.22, 0.3], [-0.5, 0.12], [-0.5, -0.12], [-0.22, -0.3], [0.1, -0.42], [0.42, -0.3], [0.62, -0.1]]
function bellows(): { base: Model; top: Model; bag: Model } {
  const base = new Model(), top = new Model(), bag = new Model(), less = (k: number) => PEAR.map(([x, z]) => [x * k, z * k] as [number, number])
  for (const [x, z] of [[-0.35, -0.16], [-0.35, 0.16], [0.4, -0.22], [0.4, 0.22]]) base.box(x - 0.05, 0, z - 0.05, 0.1, 0.16, 0.1, IRON)
  plate(base, PEAR, 0.16, 0.24, lit(WOOD, 1.2)); base.tube([-0.95, 0.12, 0], [-0.48, 0.24, 0], 0.05, 0.13, 9, BRASS); base.tube([-0.99, 0.11, 0], [-0.93, 0.125, 0], 0.08, 0.08, 9, lit(BRASS, 1.15))
  plate(top, PEAR.map(([x, z]) => [x + 0.5, z]), 0, 0.07, lit(RED, 0.92)); for (const [x, z] of PEAR) top.box(x * 0.88 + 0.48, 0.07, z * 0.86 - 0.02, 0.04, 0.02, 0.04, BRASS); top.tube([0.6, 0.07, 0], [0.6, 0.09, 0], 0.17, 0.17, 12, BRASS); top.tube([0.6, 0.09, 0], [0.6, 0.095, 0], 0.11, 0.11, 12, CHAR)
  for (const z of [-0.1, 0.1]) top.tube([1.1, 0.035, z], [1.32, 0.06, z], 0.04, 0.04, 6, WOOD); top.tube([1.32, 0.06, -0.14], [1.32, 0.06, 0.14], 0.05, 0.05, 7, BRASS)
  for (let i = 0; i < 4; i++) { plate(bag, less(0.95), i / 4, i / 4 + 0.13, lit(LEATHER, 1.1)); plate(bag, less(0.8), i / 4 + 0.13, i / 4 + 0.25, lit(LEATHER, 0.6)) }
  return { base, top, bag }
}
/** Three tiles of clinker, with the fire still in the cracks. */
function slag(): Model {
  const m = new Model(), r = rng(21)
  m.box(0.02, 0, -0.16, 2.96, 1.4, 0.32, lit(HOT, 0.8), 'glow')
  for (let i = 0; i < 64; i++) { const y = 0.14 + (i / 64) * 1.5, x = 0.16 + ((i * 0.618) % 1) * 2.68, k = 0.25 + r() * 0.13; m.soft(x, y, (i % 2 ? 0.16 : -0.16) + (r() - 0.5) * 0.08, k, k * 0.8, 0.22, lit(mix(CHAR, BASALT, r()), 0.85 + r() * 0.35), r, 0.5, undefined, 14) }
  return m
}
/** A gate of brass rods with a boiler's gauge on it. */
function steamGate(): Model {
  const m = new Model()
  for (let i = 0; i < 8; i++) { const x = 0.2 + i * 0.372; m.tube([x, 0, 0], [x, 1.75, 0], 0.055, 0.055, 7, i % 2 ? COPPER : BRASS); m.tube([x, 1.75, 0], [x, 1.95, 0], 0.09, 0, 6, BRASS) }
  for (const y of [0.25, 1.45]) m.box(0, y, -0.08, 3, 0.13, 0.16, IRON)
  for (const s of [-1, 1]) {
    const z = (k: number) => (s > 0 ? 0.08 + k : -0.08 - k)
    m.tube([1.5, 0.9, z(0)], [1.5, 0.9, z(0.08)], 0.42, 0.42, 16, BRASS); m.tube([1.5, 0.9, z(0.08)], [1.5, 0.9, z(0.1)], 0.34, 0.34, 16, CREAM)
    for (let i = 0; i < 7; i++) { const a = -0.5 + (i / 6) * 4.14; m.box(1.5 + Math.cos(a) * 0.27 - 0.015, 0.9 + Math.sin(a) * 0.27 - 0.015, s > 0 ? z(0.1) : z(0.115), 0.03, 0.03, 0.015, i > 4 ? CHAR : RED) }
    m.tube([1.5, 0.9, z(0.11)], [1.31, 0.78, z(0.11)], 0.018, 0.008, 4, RED)
  }
  return m
}
/** The Duchess in marble, being calm. The marble is cracked, and warm. */
function bust(m: Model, x: number, z: number, r: Rng) {
  const c = lit(CREAM, 1.02)
  m.box(x - 0.3, 0, z - 0.3, 0.6, 0.12, 0.6, CHAR); m.box(x - 0.24, 0.12, z - 0.24, 0.48, 0.62, 0.48, lit(BASALT, 1.2)); m.box(x - 0.3, 0.74, z - 0.3, 0.6, 0.08, 0.6, BRASS)
  m.soft(x, 0.96, z, 0.27, 0.17, 0.17, c, r); m.tube([x, 1.02, z], [x, 1.2, z], 0.09, 0.08, 8, c); m.soft(x, 1.33, z, 0.16, 0.18, 0.16, c, r)
  // A mountain for a head of hair, with a little black at the top.
  m.tube([x, 1.42, z - 0.02], [x, 1.78, z - 0.02], 0.19, 0.1, 9, lit(c, 0.94)); m.tube([x, 1.76, z - 0.02], [x, 1.8, z - 0.02], 0.11, 0.08, 9, CHAR)
  m.box(x - 0.07, 1.26, z + 0.145, 0.14, 0.018, 0.02, lit(CHAR, 1.6)); for (const s of [-1, 1]) m.box(x + s * 0.065 - 0.03, 1.36, z + 0.14, 0.06, 0.015, 0.02, lit(CHAR, 1.6)); m.box(x + 0.02, 1.16, z + 0.12, 0.012, 0.2, 0.03, lit(HOT, 0.9), 'glow')
}
function armchair(m: Model, x: number, z: number, c: RGB, v: number) {
  const s = v > 0.5 ? 1 : -1
  m.box(x - 0.36, 0.1, z - 0.26, 0.72, 0.3, 0.6, c); m.box(x - 0.36, 0.4, z - 0.32, 0.72, 0.62, 0.17, lit(c, 1.12)); for (const k of [-1, 1]) { m.box(x + k * 0.34 - 0.08, 0.1, z - 0.3, 0.16, 0.5, 0.62, lit(c, 0.92)); m.box(x + k * 0.36 - 0.05, 0.6, z - 0.3, 0.1, 0.34, 0.22, lit(c, 1.05)); m.tube([x + k * 0.3, 0, z + 0.26], [x + k * 0.3, 0.1, z + 0.26], 0.04, 0.05, 6, BRASS) }
  // Whoever sat here last got up in a temper: two black hands on the arms, and a hole in the seat.
  for (const k of [-1, 1]) m.box(x + k * 0.34 - 0.06, 0.6, z + 0.06, 0.12, 0.008, 0.14, CHAR); m.box(x - 0.14 + s * 0.05, 0.4, z - 0.02, 0.26, 0.008, 0.2, CHAR); m.box(x - 0.08 + s * 0.05, 0.405, z + 0.03, 0.14, 0.008, 0.1, lit(HOT, 0.8), 'glow')
}
function fern(m: Model, x: number, z: number, r: Rng) {
  m.tube([x, 0, z], [x, 0.34, z], 0.17, 0.25, 9, lit(BLUE, 0.9)); m.tube([x, 0.34, z], [x, 0.39, z], 0.28, 0.28, 9, CREAM)
  for (let i = 0; i < 11; i++) { const a = i * 2.4, q = 0.22 + r() * 0.2, h = 0.75 + r() * 0.35, u = Math.cos(a), v = Math.sin(a), c = r() < 0.6 ? mix(hex('#6b7a3a'), hex('#8a6a3a'), r()) : CHAR; m.tube([x, 0.38, z], [x + u * q * 0.6, h, z + v * q * 0.6], 0.03, 0.025, 4, c); m.tube([x + u * q * 0.6, h, z + v * q * 0.6], [x + u * q * 1.3, h - 0.18, z + v * q * 1.3], 0.05, 0.004, 4, lit(c, 1.15)) }
}
function flameOf(m: Model, x: number, y: number, z: number, k = 1) { m.tube([x, y, z], [x, y + 0.1 * k, z], 0.035 * k, 0.045 * k, 5, WHITE_HOT, 'glow'); m.tube([x, y + 0.1 * k, z], [x, y + 0.22 * k, z], 0.045 * k, 0, 5, HOT, 'glow') }
/** A sheet hung over something, with the mark of an iron on it that was left there to make a point. */
function sheet(m: Model, x0: number, x1: number, y: number, long: number, z: number, burnt: boolean) {
  m.box(x0, y - long, z, x1 - x0, long, 0.03, CLOTH); m.box(x0, y - long, z + 0.03, x1 - x0, 0.05, 0.006, lit(BLUE, 1.1))
  if (burnt) { const u = (x0 + x1) / 2, v = y - long * 0.5; m.box(u - 0.1, v - 0.14, z + 0.031, 0.2, 0.18, 0.006, hex('#7a4a30')); m.tri([u - 0.1, v + 0.04, z + 0.036], [u + 0.1, v + 0.04, z + 0.036], [u, v + 0.2, z + 0.036], hex('#7a4a30')) }
}
/** Her Grace in oils, by a painter who was in a hurry to leave. Some of them have caught fire since. */
function portrait(m: Model, x: number, z: number, w: number, h: number, y: number, n: number) {
  m.box(x - w / 2 - 0.07, y - 0.07, z, w + 0.14, h + 0.14, 0.06, BRASS); m.box(x - w / 2, y, z + 0.03, w, h, 0.045, n % 3 ? hex('#5f7a72') : hex('#8a6a8a'))
  const f = z + 0.08, face = [hex('#e88a6a'), hex('#e0563a'), hex('#d8382a')][n % 3], mid = y + h * 0.5
  if (n % 4 === 3) { m.tube([x, mid, z + 0.02], [x, mid, f], w * 0.38, w * 0.42, 9, CHAR); m.tube([x, mid, f], [x, mid, f + 0.004], w * 0.43, w * 0.43, 9, hex('#7a3a22')); m.tube([x, mid, f + 0.004], [x, mid, f + 0.008], w * 0.34, w * 0.34, 9, CHAR); return }
  m.tri([x - w * 0.36, y, f], [x + w * 0.36, y, f], [x, y + h * 0.5, f], PLUM); m.tube([x, mid, f - 0.01], [x, mid, f + 0.012], w * 0.2, w * 0.2, 12, face); m.tri([x - w * 0.17, mid + h * 0.08, f + 0.014], [x + w * 0.17, mid + h * 0.08, f + 0.014], [x, mid + h * 0.42, f + 0.014], hex('#5a3038'))
  for (const s of [-1, 1]) m.box(x + s * w * 0.08 - 0.02, mid + 0.01, f + 0.014, 0.04, 0.014, 0.006, CHAR); m.box(x - w * 0.08, mid - w * 0.11, f + 0.014, w * 0.16, 0.014, 0.006, CHAR); m.box(x - 0.13, y - 0.04, z + 0.06, 0.26, 0.05, 0.012, lit(BRASS, 1.2))
}
const pan = (m: Model, x: number, y: number, z: number, k: number, c: RGB) => { m.box(x - 0.015, y, z, 0.03, 0.2 * k, 0.03, IRON); m.tube([x, y - 0.12 * k, z], [x, y - 0.12 * k, z + 0.07], 0.16 * k, 0.14 * k, 11, c); m.tube([x, y - 0.12 * k, z + 0.07], [x, y - 0.12 * k, z + 0.074], 0.11 * k, 0.11 * k, 11, lit(c, 1.2)) }

/** A picture of lava, that repeats at its edges. */
function lavaSkin(): Pixels {
  const p = new Pixels(48, 48)
  p.rect(0, 0, 48, 48, (x, y) => {
    const a = (x / 48) * 6.283, b = (y / 48) * 6.283, v = Math.sin(a * 2 + Math.sin(b * 2) * 1.3) + Math.sin(b * 3 + Math.sin(a * 2 + 1) * 1.2) + Math.sin(a + b + Math.sin(a * 3 - b) * 0.8)
    const q = Math.abs(v)
    return q < 0.18 ? hex('#ffe27a') : q < 0.5 ? hex('#ffa52e') : q < 1.2 ? hex('#f56a18') : q < 1.8 ? hex('#d8420f') : hex('#a82a10')
  })
  return p
}
/** Three by five to a digit, from 0 to 9. */
const DIGITS = ['111101101101111', '010110010010111', '111001111100111', '111001011001111', '101101111001001', '111100111001111', '111100111101111', '111001010010010', '111101111101111', '111101111001111']
/** The number the house is at, as it hangs on the wall: calm for as long as the crust holds. n is 0 for nothing and 11 for a breath that is held. */
function number(n: number): Pixels {
  const p = new Pixels(22, 16), hot = n / 10, c: RGB = n === 11 ? hex('#a8e0ff') : hot > 0.95 ? hex('#ff4a22') : mix(hex('#fff0c0'), hex('#ff9a3a'), Math.max(0, hot - 0.4) * 1.6)
  p.rect(0, 0, 22, 16, hex(n === 10 ? '#5a1410' : '#2a1c22'))
  const put = (d: number, x: number) => { for (let i = 0; i < 15; i++) if (DIGITS[d][i] === '1') p.rect(x + (i % 3) * 2, 3 + Math.floor(i / 3) * 2, 2, 2, c) }
  if (n === 10) { put(1, 4); put(0, 12) } else if (n === 11) for (let x = 3; x < 19; x++) p.rect(x, 7 + Math.round(Math.sin(x * 0.8) * 2), 1, 2, c)
  else if (n) put(n, 8)
  return p
}

/** A carpet with a border, and a burn or two. */
function carpet(w: number, h: number, c: RGB, edge: RGB): Pixels {
  const p = new Pixels(w, h), r = rng(w * 7 + h)
  p.rect(0, 0, w, h, (x, y) => { const e = Math.min(x, y, w - 1 - x, h - 1 - y), u = Math.abs(((x + 4) % 16) - 8) + Math.abs(((y + 4) % 16) - 8); return (x === 0 || x === w - 1) && y % 2 ? null : e < 2 ? edge : e < 4 ? lit(c, 0.8) : e === 4 ? edge : u < 2 ? edge : u === 6 ? lit(c, 1.25) : c })
  for (let i = 0; i < 3; i++) { const x = 8 + r() * (w - 16), y = 8 + r() * (h - 16), k = 2 + r() * 3; p.ellipse(x, y, k + 1, k, lit(c, 0.55)); p.ellipse(x, y, k - 0.5, k - 1.2, CHAR) }
  return p
}
/** A rug from a nursery, with the numbers from one to ten on it to learn. Whoever learned them got to four, and then there is a hole. */
function sums(): Pixels {
  const w = 120, h = 80, p = new Pixels(w, h), tones = [hex('#e8b04a'), hex('#5f9fb0'), hex('#d86a5a'), hex('#7aa86a')]
  p.rect(0, 0, w, h, (x, y) => (Math.min(x, y, w - 1 - x, h - 1 - y) < 3 ? (Math.floor((x + y) / 4) % 2 ? CREAM : RED) : CREAM))
  for (let n = 1; n <= 10; n++) {
    const i = (n - 1) % 5, j = n > 5 ? 1 : 0, x0 = 6 + i * 22, y0 = 7 + j * 35, ds = n === 10 ? [1, 0] : [n]
    p.rect(x0, y0, 20, 32, (x, y) => (Math.min(x - x0, y - y0, x0 + 19 - x, y0 + 31 - y) < 1 ? CHAR : tones[(i + j * 2) % 4]))
    ds.forEach((v, q) => { const k = ds.length > 1 ? 3 : 4; for (let b = 0; b < 15; b++) if (DIGITS[v][b] === '1') p.rect(x0 + (ds.length > 1 ? 1 + q * 9 : 4) + (b % 3) * k, y0 + 6 + Math.floor(b / 3) * 4, k, 4, CREAM) })
  }
  // The hole, with its edges still at it.
  for (let y = 0; y < h; y++) for (let x = 0; x < w; x++) { const a = Math.atan2(y - 48, x - 88), q = Math.hypot((x - 88) * 0.75, y - 48) - 25 - Math.sin(a * 5) * 3 - Math.sin(a * 11 + 1) * 2 - hash2(x >> 1, y >> 1, 3) * 3; if (q < 0) p.set(x, y, CHAR, 0); else if (q < 1.6) p.set(x, y, hash2(x, y, 5) > 0.5 ? HOT : hex('#e8501e')); else if (q < 6) p.set(x, y, q < 3.4 ? CHAR : hex('#8a6a50')) }
  return p
}

/** What the floor of a room is. */
const LAID: Record<string, 'marble' | 'wood' | 'tiles' | 'burnt'> = { morning: 'marble', tearoom: 'marble', china: 'marble', saucers: 'marble', throne: 'marble', gallery: 'wood', ballroom: 'wood', smoking: 'wood', fuming: 'wood', cloak: 'wood', kitchen: 'tiles', scullery: 'tiles', larder: 'tiles', laundry: 'tiles', airing: 'tiles', mangle: 'tiles', nursery: 'burnt', lodging: 'burnt', trove: 'burnt' }
const roomOf = (d: Deep, x: number, y: number): Room | undefined => d.rooms.find(o => within(o, x, y))
/** Where her temper lives, which she lost years ago and has told nobody. */
const hers = (o: Room | undefined) => !!o && ['nursery', 'lodging', 'trove'].includes(o.name!)
const BELOW = ['kitchen', 'scullery', 'larder', 'laundry', 'airing', 'mangle']

export const cinders: Style = {
  mood: { light: [255, 222, 188], sky: [166, 140, 150], bright: 0.66, fog: [30, 16, 20], haze: 0.06, mote: [255, 160, 70], moteFall: -0.35, motes: 0.7 },
  // Where the Temper is, nobody pretends.
  other: {
    mood: { light: [255, 150, 62], sky: [255, 78, 34], bright: 0.78, fog: [74, 14, 6], haze: 0.08, mote: [255, 214, 90], moteFall: -1.7, motes: 1.6 },
    at: (d, x, y) => Math.max(0, ...d.rooms.filter(hers).map(o => Math.min(1, 1 - Math.max(o.x0 - x, x - o.x1 - 1, o.y0 - y, y - o.y1 - 1, 0) / 3))),
  },
  lantern: ['#ffdcae', 8, 9],
  floor(p, kind) {
    const edge = (x: number, y: number) => x === 0 || y === 0
    if (kind < 2) { const c = lit(BASALT, kind ? 0.94 : 1.04); p.rect(0, 0, 16, 16, (x, y) => (edge(x, y) ? lit(c, 0.62) : x === 1 || y === 1 ? lit(c, 1.12) : hash2(x, y, kind + 3) > 0.92 ? lit(c, 0.82) : c)); return }
    if (kind < 4) { const c = kind === 2 ? hex('#e2d3bb') : hex('#5a4248'); p.rect(0, 0, 16, 16, (x, y) => { const v = hash2(x >> 1, y >> 1, kind * 5); return edge(x, y) ? lit(c, 0.84) : v > 0.93 ? lit(c, 0.88) : kind === 2 && Math.abs(x - y - 3 + Math.sin(y * 0.8) * 2) < 0.7 ? lit(c, 0.93) : c }); return }
    if (kind < 6) { p.rect(0, 0, 16, 16, (x, y) => { const [across, along] = kind === 4 ? [y, x] : [x, y], row = across >> 2, c = lit(hex('#9a6238'), 0.84 + hash2(row, kind, 7) * 0.26); return across % 4 === 0 ? lit(c, 0.66) : (along + row * 5) % 16 === 0 ? lit(c, 0.7) : hash2(x, y, kind) > 0.94 ? lit(c, 0.85) : c }); return }
    if (kind < 8) { const c = kind === 6 ? hex('#8fa6a2') : hex('#839a98'); p.rect(0, 0, 16, 16, (x, y) => (x % 8 === 0 || y % 8 === 0 ? hex('#5f6c6e') : hash2(x >> 3, y >> 3, kind) > 0.7 ? lit(c, 0.88) : x % 8 === 1 || y % 8 === 1 ? lit(c, 1.12) : c)); return }
    if (kind === 8) { p.rect(0, 0, 16, 16, (x, y) => ((x + y) % 8 === 0 || (x - y + 16) % 8 === 0 ? hex('#a84a44') : hex('#8a2f38'))); return }
    const c = hex('#5a4038')
    p.rect(0, 0, 16, 16, (x, y) => (edge(x, y) ? lit(c, 0.7) : hash2(x >> 1, y >> 1, kind * 7) > 0.72 ? lit(CHAR, 1.1) : hash2(x, y, kind) > 0.95 ? lit(c, 1.4) : c))
    if (kind === 11) { p.line(2, 3, 9, 8, hex('#e8601e')); p.line(9, 8, 13, 14, hex('#c8440e')); p.line(9, 8, 14, 5, hex('#8a2a10')) }
  },
  lay(d, i, j) {
    const o = roomOf(d, i + 0.5, j + 0.5)
    if (!o) return 8
    const how = LAID[o.name!]
    return how === 'marble' ? 2 + ((i + j) % 2) : how === 'wood' ? 4 + ((i + j) % 2) : how === 'tiles' ? (hash2(i, j, 4) > 0.5 ? 7 : 6) : how === 'burnt' ? (hash2(i, j, 9) > (o.name === 'nursery' ? 0.8 : 0.66) ? 11 : 9 + ((i * 3 + j) % 2)) : hash2(i, j, 21) > 0.5 ? 1 : 0
  },
  wall: { side: PAPER, cap: hex('#6a5058'), foot: WOOD, skin: 'plain', tall: 2.15 },
  front(m, x, z, _, r, s) {
    const o = roomOf(s.d, x + 0.5, z + 0.5), u = o ? x - Math.floor(o.x) : 0, what = o?.name ?? '', k = (u + 24) % 12, sill = z + 0.02, board = COUNTERS.some(c => c[0] === what && Math.abs(u - c[1]) < 2)
    if (what === 'caldera') {
      // The mountain itself, which nobody has papered over: columns of basalt with the fire behind them.
      m.box(x, 0, z, 1, 1.9, 0.03, lit(HOT, 0.55), 'glow'); for (let i = 0; i < 3; i++) { const h = 1.5 + hash2(x, i, 2) * 0.7, w = 0.17 + hash2(i, x, 3) * 0.04; m.tube([x + 0.17 + i * 0.33, 0, z + 0.05], [x + 0.17 + i * 0.33, h, z + 0.05], w, w, 6, lit(BASALT, 0.8 + hash2(x, i, 5) * 0.4)) }
      if (k % 5 === 4) s.light(x + 0.5, 1, z + 0.8, 7, '#ff7a30')
      return
    }
    if (what === 'nursery' || what === 'lodging' || what === 'trove') {
      // It had paper with ducks on it once. It has been kicked, bitten and shouted at.
      m.box(x, 0, z, 1, 0.2, 0.05, CHAR); for (let i = 0; i < 3; i++) { const h = 0.4 + r() * 1.3; m.box(x + i * 0.34 + r() * 0.1, 0.15, sill, 0.12 + r() * 0.2, h, 0.02, lit(CHAR, 1 + r() * 0.3)) }
      // Somebody has been told to count to ten, and has got as far as three.
      if (what === 'lodging' && k % 3 === 2) { for (let i = 0; i < 3; i++) m.box(x + 0.2 + i * 0.2, 0.9 + r() * 0.1, z + 0.045, 0.05, 0.6, 0.012, WHITE_HOT, 'glow'); m.quad([x + 0.1, 0.95, z + 0.062], [x + 0.17, 0.9, z + 0.062], [x + 0.8, 1.45, z + 0.062], [x + 0.73, 1.5, z + 0.062], HOT, 'glow'); return }
      if (board) return
      if (k % 3 === 1) { const a = x + 0.5, y = 0.95 + r() * 0.3; m.tube([a, y, z + 0.02], [a, y, z + 0.07], 0.3, 0.24, 9, lit(CHAR, 0.8)); for (let i = 0; i < 6; i++) { const t = i * 1.05 + r(); m.tube([a, y, z + 0.075], [a + Math.cos(t) * (0.3 + r() * 0.25), y + Math.sin(t) * (0.3 + r() * 0.3), z + 0.075], 0.022, 0.006, 4, HOT, 'glow') } s.light(a, 1, z + 0.7, 6, '#ff6a28') }
      else if (k % 4 === 2) { m.box(x + 0.18, 0.75, z + 0.03, 0.64, 0.6, 0.02, CREAM); m.tube([x + 0.5, 1.05, z + 0.05], [x + 0.5, 1.05, z + 0.056], 0.18, 0.18, 9, RED); for (const e of [-1, 1]) { m.box(x + 0.5 + e * 0.08 - 0.02, 1.07, z + 0.058, 0.04, 0.04, 0.005, CHAR); m.tri([x + 0.5 + e * 0.1 - 0.05, 1.2, z + 0.058], [x + 0.5 + e * 0.1 + 0.05, 1.2, z + 0.058], [x + 0.5 + e * 0.17, 1.33, z + 0.058], RED) } m.box(x + 0.42, 0.94, z + 0.058, 0.16, 0.03, 0.005, CHAR) }
      return
    }
    if (BELOW.includes(what)) {
      m.box(x, 0, z, 1, 1.45, 0.04, lit(CREAM, 0.9)); for (let i = 0; i < 4; i++) m.box(x, 0.35 + i * 0.35, z + 0.04, 1, 0.015, 0.004, lit(CREAM, 0.7)); for (const v of [0.02, 0.5]) m.box(x + v, 0, z + 0.04, 0.015, 1.45, 0.004, lit(CREAM, 0.7)); m.box(x, 1.45, z, 1, 0.08, 0.08, hex('#4f7d8a'))
      if (board) return
      if (what === 'laundry' || what === 'airing') { m.tube([x, 1.82, z + 0.3], [x + 1, 1.82, z + 0.3], 0.015, 0.015, 4, lit(CREAM, 0.8)); if (k % 2) sheet(m, x + 0.08, x + 0.92, 1.82, 0.75 + r() * 0.3, z + 0.29, r() < 0.5); else if (r() < 0.6) for (const v of [0.25, 0.65]) { m.box(x + v, 1.5, z + 0.29, 0.13, 0.32, 0.03, [RED, BLUE, PLUM][Math.floor(r() * 3)]); m.box(x + v + 0.06, 1.42, z + 0.29, 0.14, 0.1, 0.03, CHAR) } }
      else if (what === 'mangle') { m.tube([x, 1.72, z + 0.14], [x + 1, 1.72, z + 0.14], 0.09, 0.09, 8, COPPER); if (k % 3 === 0) { m.tube([x + 0.5, 0, z + 0.14], [x + 0.5, 1.72, z + 0.14], 0.08, 0.08, 8, COPPER); m.tube([x + 0.5, 1.1, z + 0.14], [x + 0.5, 1.1, z + 0.28], 0.16, 0.16, 11, BRASS); m.tube([x + 0.5, 1.1, z + 0.28], [x + 0.5, 1.1, z + 0.29], 0.13, 0.13, 11, CREAM); m.box(x + 0.49, 1.1, z + 0.295, 0.02, 0.1, 0.008, RED) } }
      else { m.box(x, 1.72, z + 0.06, 1, 0.05, 0.05, IRON); for (const v of [0.25, 0.72]) if (r() < 0.8) pan(m, x + v, 1.5, z + 0.07, 0.8 + r() * 0.6, r() < 0.7 ? COPPER : IRON) }
      return
    }
    // Everywhere else there is paper with a stripe in it, over panels, under a brass rail.
    m.box(x, 0, z, 1, 0.62, 0.05, WOOD); m.box(x + 0.1, 0.16, z + 0.05, 0.8, 0.34, 0.012, lit(WOOD, 1.25)); m.box(x, 0.62, z, 1, 0.05, 0.08, BRASS); m.box(x, 1.98, z, 1, 0.05, 0.06, BRASS)
    for (const v of [0.12, 0.62]) m.box(x + v, 0.67, sill, 0.24, 1.31, 0.006, lit(PAPER, 1.14))
    if (board) return
    if (what === 'gallery') { if (Math.abs(u) !== 2) portrait(m, x + 0.5, z + 0.03, 0.62, 0.82, 0.9, Math.abs(u * 7 + 3)); return }
    if (what === 'ballroom' || what === 'throne') {
      if (k % 3 === 1) { m.box(x + 0.1, 0.5, z + 0.05, 0.8, 1.4, 0.04, BRASS); m.box(x + 0.17, 0.57, z + 0.08, 0.66, 1.26, 0.025, hex('#8a6a78'), 'glow'); m.quad([x + 0.2, 0.7, z + 0.107], [x + 0.35, 0.6, z + 0.107], [x + 0.75, 1.7, z + 0.107], [x + 0.6, 1.78, z + 0.107], hex('#c8a0a0'), 'glow') }
      else if (k % 3 === 0) { m.box(x + 0.44, 1.1, z + 0.04, 0.12, 0.2, 0.08, BRASS); for (const v of [-0.2, 0, 0.2]) { m.tube([x + 0.5, 1.15, z + 0.12], [x + 0.5 + v, 1.25, z + 0.2], 0.02, 0.02, 4, BRASS); m.tube([x + 0.5 + v, 1.25, z + 0.2], [x + 0.5 + v, 1.4, z + 0.2], 0.03, 0.03, 6, CREAM); flameOf(m, x + 0.5 + v, 1.4, z + 0.2, 0.8) } s.light(x + 0.5, 1.4, z + 0.8, 8, '#ffb060') }
      return
    }
    if (what === 'morning' || what === 'tearoom' || what === 'china' || what === 'saucers') {
      // Plates on their edges, of which not one is whole.
      if ((k % 2 && what !== 'morning') || k % 4 === 1) for (const y of [0.98, 1.5]) {
        m.box(x + 0.02, y - 0.05, z, 0.96, 0.04, 0.16, lit(WOOD, 1.2))
        for (const v of [0.26, 0.74]) { if (r() > 0.85) continue; const c = r() < 0.5 ? CREAM : lit(BLUE, 1.3); if (r() < 0.6) { m.tube([x + v, y + 0.17, z + 0.06], [x + v, y + 0.17, z + 0.1], 0.18, 0.18, 12, c); m.tube([x + v, y + 0.17, z + 0.1], [x + v, y + 0.17, z + 0.105], 0.11, 0.11, 12, lit(c, 0.88)); m.box(x + v - 0.01, y + 0.05, z + 0.107, 0.014, 0.17, 0.005, CHAR) } else cup(m, x + v, y - 0.01, z + 0.09, 1.1, r, c) }
      } else if (k % 6 === 0) { m.box(x + 0.46, 1.05, z + 0.04, 0.08, 0.25, 0.1, BRASS); m.tube([x + 0.5, 1.3, z + 0.14], [x + 0.5, 1.55, z + 0.14], 0.16, 0.1, 9, hex('#ffd9a0'), 'glow'); s.light(x + 0.5, 1.4, z + 0.8, 7, '#ffc080') }
      return
    }
    if (what === 'cloak') { if (k % 2 === 0) m.box(x + 0.44, 1.5, z + 0.05, 0.12, 0.06, 0.1, BRASS); else if (k % 4 === 1) { m.box(x + 0.24, 0.72, z + 0.06, 0.52, 0.8, 0.16, [PLUM, hex('#4a5a6a'), hex('#6a5a3a')][k % 3]); m.box(x + 0.24, 0.72, z + 0.06, 0.52, 0.14, 0.165, CHAR) } return }
    if (what === 'smoking' || what === 'fuming') {
      if (k % 3 === 1) { m.box(x + 0.03, 0.5, z, 0.94, 1.4, 0.2, lit(WOOD, 0.8)); for (const y of [0.56, 0.98, 1.4]) { let v = 0.08; while (v < 0.85) { const w = 0.05 + r() * 0.06; m.box(x + v, y, z + 0.06, w, 0.26 + r() * 0.1, 0.16, r() < 0.2 ? CHAR : [PLUM, hex('#4a6a5a'), hex('#a8703a'), hex('#a83a3a')][Math.floor(r() * 4)]); v += w + 0.01 } } }
      else for (let i = 0; i < 3; i++) if (r() < 0.6) { const a = x + r() * 0.7, y = 0.8 + r() * 0.8, f = z + 0.03 + i * 0.004; m.box(a, y, f, 0.24, 0.17, 0.006, CREAM); m.box(a + 0.03, y + 0.1, f + 0.007, 0.16, 0.014, 0.004, CHAR); m.box(a + 0.03, y + 0.05, f + 0.007, 0.12, 0.022, 0.004, RED) }
      return
    }
    if (k % 6 === 3) { m.box(x + 0.46, 1.05, z + 0.04, 0.08, 0.25, 0.1, BRASS); m.tube([x + 0.5, 1.3, z + 0.14], [x + 0.5, 1.55, z + 0.14], 0.16, 0.1, 9, hex('#ffd9a0'), 'glow'); s.light(x + 0.5, 1.4, z + 0.8, 8, '#ffc080') }
  },
  stand(m, what, x, z, v, r, s) {
    switch (what) {
      case 'fern': fern(m, x, z, r); return
      case 'bust': bust(m, x, z, r); return
      case 'armchair': armchair(m, x, z, v > 0.4 ? hex('#3f6a62') : PLUM, v); return
      case 'umbrellas': { m.tube([x, 0, z], [x, 0.55, z], 0.17, 0.21, 9, lit(BLUE, 0.85)); for (let i = 0; i < 4; i++) { const a = i * 1.7, u = Math.cos(a) * 0.1, w = Math.sin(a) * 0.1; m.tube([x + u, 0.3, z + w], [x + u * 2.4, 0.95, z + w * 2.4], 0.05, 0.02, 6, i === 1 ? CHAR : [PLUM, hex('#4a6a5a'), hex('#a83a3a')][i % 3]); m.tube([x + u * 2.4, 0.95, z + w * 2.4], [x + u * 3, 1.08, z + w * 3], 0.022, 0.022, 5, WOOD) } return }
      case 'teatable': { m.tube([x, 0, z], [x, 0.05, z], 0.22, 0.2, 8, WOOD); m.tube([x, 0.05, z], [x, 0.5, z], 0.05, 0.05, 6, WOOD); m.tube([x, 0.5, z], [x, 0.55, z], 0.44, 0.45, 14, CLOTH); m.tube([x, 0.55, z], [x, 0.556, z], 0.2, 0.2, 12, lit(CLOTH, 0.88)); teapot(m, x - 0.06, 0.55, z - 0.1, 0.62, r, v > 0.5 ? CREAM : lit(BLUE, 1.25)); cup(m, x + 0.24, 0.55, z + 0.14, 1, r); if (v > 0.3) cup(m, x - 0.24, 0.55, z + 0.18, 1, r); m.box(x + 0.02, 0.557, z + 0.2, 0.14, 0.006, 0.1, CHAR); return }
      case 'lamp': { m.tube([x, 0, z], [x, 0.06, z], 0.2, 0.17, 9, BRASS); m.tube([x, 0.06, z], [x, 1.25, z], 0.035, 0.035, 6, BRASS); m.tube([x, 1.22, z], [x, 1.6, z], 0.32, 0.17, 11, hex('#ffcf90'), 'glow'); for (let i = 0; i < 11; i++) { const a = (i / 11) * 6.283; m.box(x + Math.cos(a) * 0.31 - 0.012, 1.13, z + Math.sin(a) * 0.31 - 0.012, 0.024, 0.09, 0.024, BRASS) } s.light(x, 1.4, z + 0.5, 11, '#ffc27a'); return }
      case 'coats': { m.tube([x, 0, z], [x, 1.5, z], 0.05, 0.04, 6, WOOD); [0.4, 2.5, 4.6].forEach((a, i) => { const u = Math.cos(a), w = Math.sin(a), c = [PLUM, hex('#5a6a7a'), hex('#8a6a3a')][i]; m.tube([x, 1.4, z], [x + u * 0.24, 1.5, z + w * 0.24], 0.025, 0.025, 5, WOOD); m.tube([x + u * 0.26, 0.45, z + w * 0.26], [x + u * 0.2, 1.38, z + w * 0.2], 0.2, 0.1, 8, c); m.tube([x + u * 0.26, 0.36, z + w * 0.26], [x + u * 0.26, 0.46, z + w * 0.26], 0.21, 0.205, 8, CHAR) }); return }
      case 'trunk': { m.box(x - 0.4, 0, z - 0.25, 0.8, 0.42, 0.5, LEATHER); m.box(x - 0.42, 0.42, z - 0.27, 0.84, 0.12, 0.54, lit(LEATHER, 1.12)); for (const k of [-0.26, 0.2]) m.box(x + k, 0, z + 0.25, 0.07, 0.54, 0.025, BRASS); m.box(x - 0.05, 0.34, z + 0.25, 0.1, 0.12, 0.03, BRASS); m.box(x - 0.1, 0.54, z - 0.1, 0.24, 0.006, 0.16, CREAM); return }
      case 'dishes': { m.box(x - 0.42, 0, z - 0.3, 0.84, 0.5, 0.6, lit(WOOD, 1.1)); m.box(x - 0.45, 0.5, z - 0.33, 0.9, 0.06, 0.66, lit(CREAM, 0.85)); let y = 0.56, lean = 0; const n = 6 + Math.floor(v * 7); for (let i = 0; i < n; i++) { lean += (r() - 0.45) * 0.03; m.tube([x - 0.18 + lean, y, z], [x - 0.18 + lean, y + 0.035, z], 0.13, 0.18, 11, i % 3 ? CREAM : lit(BLUE, 1.2)); y += 0.045 } cup(m, x + 0.22, 0.56, z + 0.1, 1.2, r); cup(m, x + 0.24, 0.72, z + 0.1, 1.1, r, lit(BLUE, 1.3)); return }
      case 'tub': { m.tube([x, 0.08, z], [x, 0.48, z], 0.34, 0.42, 12, lit(SILVER, 0.72)); m.tube([x, 0.44, z], [x, 0.5, z], 0.44, 0.44, 12, lit(SILVER, 0.9)); m.tube([x, 0.5, z], [x, 0.505, z], 0.38, 0.38, 12, hex('#bfe0ea')); for (let i = 0; i < 9; i++) { const a = r() * 6.283, q = r() * 0.3; m.soft(x + Math.cos(a) * q, 0.53, z + Math.sin(a) * q, 0.07 + r() * 0.06, 0.06, 0.08, [255, 255, 255], r) } m.box(x + 0.1, 0.3, z + 0.3, 0.26, 0.5, 0.04, lit(WOOD, 1.5)); return }
      case 'urn': { m.box(x - 0.24, 0, z - 0.24, 0.48, 0.5, 0.48, WOOD); m.tube([x, 0.5, z], [x, 0.56, z], 0.2, 0.18, 10, BRASS); m.soft(x, 0.84, z, 0.26, 0.3, 0.26, lit(COPPER, 1.1), r); m.tube([x, 1.1, z], [x, 1.22, z], 0.14, 0.18, 10, BRASS); teapot(m, x, 1.22, z, 0.42, r); m.tube([x, 0.72, z + 0.22], [x, 0.68, z + 0.38], 0.03, 0.03, 5, BRASS); m.box(x - 0.05, 0.76, z + 0.3, 0.1, 0.02, 0.02, BRASS); return }
      case 'jars': { for (const y of [0.42, 0.88]) m.box(x - 0.45, y, z - 0.2, 0.9, 0.05, 0.4, lit(WOOD, 1.2)); for (const k of [-0.44, 0.38]) m.box(x + k, 0, z - 0.2, 0.06, 1.0, 0.4, WOOD); for (const y of [0.02, 0.47, 0.93]) for (let i = 0; i < 4; i++) if (r() < 0.85) { const c = [RED, HOT, hex('#8a2a2a'), hex('#e8c04a')][Math.floor(r() * 4)]; m.tube([x - 0.32 + i * 0.21, y, z + 0.04], [x - 0.32 + i * 0.21, y + 0.24, z + 0.04], 0.085, 0.085, 8, c); m.tube([x - 0.32 + i * 0.21, y + 0.24, z + 0.04], [x - 0.32 + i * 0.21, y + 0.29, z + 0.04], 0.1, 0.08, 8, CLOTH) } return }
      case 'sacks': { for (const [u, w, y, k] of [[-0.18, 0.05, 0, 1], [0.2, 0, 0, 0.9], [0, 0.02, 0.32, 0.85]]) { m.soft(x + u, 0.2 + y, z + w, 0.24 * k, 0.22 * k, 0.2 * k, lit(hex('#c4a080'), 0.9 + r() * 0.2), r, 0.1); m.tube([x + u, 0.36 + y, z + w], [x + u, 0.48 + y, z + w], 0.05, 0.09, 6, hex('#a08058')) } return }
      case 'hams': { for (const k of [-0.4, 0.4]) m.tube([x + k, 0, z], [x + k, 1.6, z], 0.04, 0.04, 5, WOOD); m.tube([x - 0.45, 1.58, z], [x + 0.45, 1.58, z], 0.04, 0.04, 5, WOOD); for (const [u, k] of [[-0.2, 1], [0.12, 0.85]]) { m.tube([x + u, 1.35, z], [x + u, 1.56, z], 0.012, 0.012, 4, CLOTH); m.soft(x + u, 1.1, z, 0.15 * k, 0.24 * k, 0.13 * k, hex('#a8503a'), r); m.tube([x + u, 1.3, z], [x + u, 1.38, z], 0.03, 0.04, 6, CREAM) } return }
      case 'basket': { m.tube([x, 0, z], [x, 0.4, z], 0.28, 0.37, 11, hex('#b88a50'), 'roof'); m.tube([x, 0.37, z], [x, 0.43, z], 0.4, 0.4, 11, hex('#9a7040')); for (let i = 0; i < 6; i++) m.soft(x + (r() - 0.5) * 0.4, 0.45 + r() * 0.1, z + (r() - 0.5) * 0.36, 0.17, 0.1, 0.15, [CLOTH, lit(BLUE, 1.2), hex('#d8786a')][i % 3], r); return }
      case 'horse': { for (const k of [-0.36, 0.36]) for (const w of [-0.2, 0.2]) m.tube([x + k, 0, z + w], [x + k, 1.15, z], 0.025, 0.025, 5, lit(WOOD, 1.4)); m.tube([x - 0.4, 1.15, z], [x + 0.4, 1.15, z], 0.025, 0.025, 5, lit(WOOD, 1.4)); sheet(m, x - 0.34, x + 0.3, 1.17, 0.85, z + 0.03, v > 0.35); m.box(x - 0.34, 0.5, z - 0.05, 0.64, 0.66, 0.03, lit(CLOTH, 0.85)); return }
      case 'rollers': { for (const k of [-0.42, 0.36]) m.box(x + k, 0, z - 0.2, 0.08, 1.3, 0.4, lit(IRON, 1.2)); for (const y of [0.7, 1.02]) m.tube([x - 0.36, y, z], [x + 0.36, y, z], 0.15, 0.15, 12, y > 0.9 ? lit(CREAM, 0.9) : CREAM); m.box(x - 0.3, 0.42, z + 0.05, 0.6, 0.42, 0.03, CLOTH); m.box(x - 0.44, 1.3, z - 0.22, 0.9, 0.08, 0.44, BRASS); m.tube([x + 0.44, 0.9, z], [x + 0.52, 0.9, z], 0.28, 0.28, 12, RED); m.tube([x + 0.52, 1.1, z + 0.08], [x + 0.72, 1.1, z + 0.08], 0.03, 0.03, 5, WOOD); return }
      case 'pipes': { m.tube([x, 0, z], [x, 1.2, z], 0.3, 0.3, 12, COPPER); m.soft(x, 1.2, z, 0.3, 0.2, 0.3, COPPER, r); for (const y of [0.2, 0.95]) m.tube([x, y, z], [x, y + 0.07, z], 0.33, 0.33, 12, BRASS); m.tube([x, 1.3, z], [x, 2.1, z - 0.2], 0.08, 0.08, 7, COPPER); m.tube([x, 0.65, z + 0.28], [x, 0.65, z + 0.34], 0.13, 0.13, 10, CREAM); m.box(x - 0.01, 0.65, z + 0.345, 0.02, 0.09, 0.008, RED); return }
      case 'pot': teapot(m, x, 0, z, 1.9, r); return
      case 'stove': { m.box(x - 0.46, 0.08, z - 0.34, 0.92, 0.74, 0.66, CHAR); m.box(x - 0.48, 0.82, z - 0.36, 0.96, 0.07, 0.72, IRON); m.box(x - 0.3, 0.2, z + 0.32, 0.6, 0.38, 0.03, IRON); m.box(x - 0.22, 0.28, z + 0.345, 0.44, 0.2, 0.012, HOT, 'glow'); for (const k of [-0.13, 0, 0.13]) m.box(x + k - 0.015, 0.28, z + 0.355, 0.03, 0.2, 0.01, CHAR); m.box(x - 0.2, 0.64, z + 0.34, 0.4, 0.04, 0.05, BRASS); m.tube([x - 0.12, 0.89, z], [x - 0.12, 1.16, z], 0.2, 0.22, 11, COPPER); m.tube([x - 0.12, 1.16, z], [x - 0.12, 1.165, z], 0.18, 0.18, 11, hex('#e8a04a')); m.tube([x + 0.3, 0.89, z - 0.24], [x + 0.3, 2.2, z - 0.24], 0.09, 0.09, 8, IRON); s.light(x, 0.6, z + 0.8, 9, '#ff8a3a'); return }
      case 'block': { m.box(x - 0.4, 0, z - 0.3, 0.8, 0.62, 0.6, lit(WOOD, 1.35)); m.box(x - 0.43, 0.62, z - 0.33, 0.86, 0.1, 0.66, hex('#c89a60')); m.soft(x - 0.12, 0.8, z, 0.17, 0.12, 0.14, hex('#a83a3a'), r); m.box(x + 0.16, 0.72, z - 0.08, 0.05, 0.3, 0.02, SILVER); m.box(x + 0.15, 0.98, z - 0.09, 0.07, 0.16, 0.04, CHAR); return }
      case 'cake': { m.box(x - 0.45, 0, z - 0.4, 0.9, 0.5, 0.8, lit(WOOD, 1.3)); m.box(x - 0.48, 0.5, z - 0.43, 0.96, 0.05, 0.86, CLOTH); m.tube([x, 0.55, z], [x, 0.58, z], 0.36, 0.38, 14, SILVER); m.tube([x, 0.58, z], [x, 0.84, z], 0.31, 0.31, 14, hex('#f2c8c0')); m.tube([x, 0.84, z], [x, 1.04, z], 0.21, 0.21, 12, CREAM); m.tube([x, 1.04, z], [x, 1.18, z], 0.12, 0.12, 10, hex('#f2c8c0')); for (const [y, q] of [[0.84, 0.31], [1.04, 0.21]]) for (let i = 0; i < 10; i++) m.soft(x + Math.cos(i * 0.628) * q, y, z + Math.sin(i * 0.628) * q, 0.045, 0.035, 0.045, lit(CREAM, 1.05), r); for (let i = 0; i < 5; i++) { const u = x + (i - 2) * 0.05, h = 1.18 + (i === 2 ? 0.05 : 0); m.tube([u, h, z], [u, h + 0.09, z], 0.013, 0.013, 4, RED); flameOf(m, u, h + 0.09, z, 0.5) } m.box(x - 0.2, 0.62, z + 0.29, 0.1, 0.14, 0.03, CHAR); s.light(x, 1.3, z + 0.4, 5, '#ffb060'); return }
      case 'pies': { m.box(x - 0.44, 0, z - 0.3, 0.88, 0.5, 0.6, lit(WOOD, 1.2)); m.box(x - 0.47, 0.5, z - 0.33, 0.94, 0.05, 0.66, CLOTH); for (const [u, w, c] of [[-0.25, -0.08, hex('#c88a48')], [0.02, 0.12, CHAR], [0.28, -0.06, hex('#c88a48')]] as const) { m.tube([x + u, 0.55, z + w], [x + u, 0.62, z + w], 0.13, 0.17, 10, SILVER); m.soft(x + u, 0.63, z + w, 0.15, 0.06, 0.15, c, r); m.tube([x + u, 0.68, z + w], [x + u, 0.72, z + w], 0.03, 0.02, 5, CREAM) } return }
      case 'bench': { m.box(x - 0.46, 0.26, z - 0.18, 0.92, 0.1, 0.38, hex('#a83a42')); m.box(x - 0.48, 0.2, z - 0.2, 0.96, 0.07, 0.42, BRASS); for (const k of [-0.4, 0.4]) for (const w of [-0.12, 0.14]) m.tube([x + k, 0, z + w], [x + k, 0.2, z + w], 0.03, 0.045, 5, BRASS); return }
      case 'toybox': { m.box(x - 0.38, 0, z - 0.26, 0.76, 0.42, 0.52, hex('#a85a3a')); m.box(x - 0.4, 0.3, z - 0.28, 0.8, 0.05, 0.56, hex('#e0b04a')); m.box(x - 0.4, 0.42, z - 0.34, 0.8, 0.44, 0.07, lit(hex('#a85a3a'), 1.15)); m.soft(x - 0.16, 0.5, z, 0.14, 0.14, 0.14, RED, r); m.soft(x + 0.16, 0.48, z + 0.05, 0.12, 0.12, 0.12, BLUE, r); m.tube([x + 0.05, 0.4, z - 0.1], [x + 0.1, 0.75, z - 0.12], 0.03, 0.03, 5, CHAR); return }
      case 'pony': { const c = mix(CHAR, hex('#a8825a'), v * 0.5), rail = lit(RED, 0.8); m.soft(x, 0.55, z, 0.32, 0.17, 0.15, c, r); m.tube([x - 0.24, 0.62, z], [x - 0.38, 0.92, z], 0.1, 0.08, 7, c); m.soft(x - 0.46, 0.93, z, 0.15, 0.08, 0.08, c, r); m.tube([x + 0.3, 0.6, z], [x + 0.46, 0.4, z], 0.04, 0.01, 5, HOT, 'glow'); for (const w of [-1, 1]) { for (const k of [-0.2, 0.2]) m.tube([x + k * 1.3, 0.12, z + w * 0.13], [x + k, 0.45, z + w * 0.1], 0.035, 0.04, 5, c); for (const [a, b, e, f] of [[-0.45, 0.2, -0.2, 0.06], [-0.2, 0.06, 0.2, 0.06], [0.2, 0.06, 0.45, 0.2]]) m.tube([x + a, b, z + w * 0.14], [x + e, f, z + w * 0.14], 0.035, 0.035, 5, rail) } return }
      case 'blocks': { for (const [u, w, y, c] of [[-0.18, 0, 0, RED], [0.12, 0.08, 0, hex('#e0b04a')], [-0.04, 0.02, 0.24, BLUE]] as const) { m.box(x + u - 0.12, y, z + w - 0.12, 0.24, 0.24, 0.24, r() < 0.3 ? CHAR : c); m.box(x + u - 0.07, y + 0.06, z + w + 0.12, 0.14, 0.12, 0.006, CREAM) } m.box(x + 0.26, 0, z - 0.26, 0.2, 0.2, 0.2, CHAR); return }
      case 'wreck': { for (let i = 0; i < 7; i++) { const a = r() * 6.283, q = 0.1 + r() * 0.25; m.tube([x + Math.cos(a) * q, 0.05, z + Math.sin(a) * q], [x + Math.cos(a + 2) * q * 1.6, 0.15 + r() * 0.7, z + Math.sin(a + 2) * q * 1.6], 0.05, 0.03, 5, i % 3 ? CHAR : lit(WOOD, 0.9)) } m.box(x - 0.26, 0, z - 0.2, 0.52, 0.16, 0.4, lit(PLUM, 0.6)); m.soft(x, 0.12, z, 0.3, 0.1, 0.26, lit(CHAR, 0.8), r, 0.35); flameOf(m, x + 0.1, 0.2, z + 0.12, 1.6); s.light(x, 0.6, z + 0.4, 5, '#ff7a30'); return }
      case 'cabinet': { m.box(x - 0.46, 0, z - 0.24, 0.92, 1.7, 0.44, WOOD); m.box(x - 0.5, 1.7, z - 0.28, 1, 0.1, 0.52, BRASS); m.box(x - 0.38, 0.5, z + 0.18, 0.76, 1.12, 0.03, hex('#c8b8a8')); for (const y of [0.52, 0.9, 1.28]) { m.box(x - 0.38, y - 0.03, z + 0.17, 0.76, 0.03, 0.1, lit(WOOD, 1.3)); for (let i = 0; i < 3; i++) if (r() < 0.75) cup(m, x - 0.24 + i * 0.24, y, z + 0.24, 0.8 + r() * 0.3, r, i % 2 ? lit(BLUE, 1.3) : CREAM) } for (const k of [-0.36, 0.02]) m.box(x + k, 0.08, z + 0.2, 0.34, 0.34, 0.02, lit(WOOD, 1.3)); return }
      case 'shards': { for (let i = 0; i < 16; i++) { const a = r() * 6.283, q = r() * 0.42, u = x + Math.cos(a) * q, w = z + Math.sin(a) * q, k = 0.05 + r() * 0.07, h = 0.02 + r() * 0.12; m.tri([u, 0.02, w], [u + k, h, w + k * 0.4], [u + k * 0.3, 0.02, w - k], r() < 0.7 ? CREAM : BLUE); m.tri([u, 0.02, w], [u + k * 0.3, 0.02, w - k], [u + k, h, w + k * 0.4], lit(CREAM, 0.8)) } m.box(x + 0.2, 0, z - 0.3, 0.3, 0.05, 0.2, hex('#a83a3a')); m.tube([x + 0.35, 0.05, z - 0.2], [x + 0.1, 1.1, z - 0.32], 0.02, 0.02, 5, WOOD); return }
      case 'candelabrum': { m.tube([x, 0, z], [x, 0.07, z], 0.22, 0.17, 9, BRASS); m.tube([x, 0.07, z], [x, 1.15, z], 0.045, 0.035, 7, BRASS); for (const k of [-0.28, -0.14, 0, 0.14, 0.28]) { m.tube([x, 0.95, z], [x + k, 1.15, z], 0.022, 0.022, 4, BRASS); m.tube([x + k, 1.15, z], [x + k, 1.34 - Math.abs(k) * 0.3, z], 0.035, 0.03, 6, CREAM); flameOf(m, x + k, 1.34 - Math.abs(k) * 0.3, z, 0.9) } s.light(x, 1.4, z + 0.4, 9, '#ffb060'); return }
      case 'harp': { m.tube([x - 0.22, 0.1, z], [x - 0.26, 1.6, z], 0.05, 0.05, 7, BRASS); m.tube([x - 0.26, 1.6, z], [x + 0.26, 1.25, z], 0.05, 0.05, 6, BRASS); m.tube([x + 0.26, 1.25, z], [x - 0.18, 0.1, z], 0.07, 0.09, 7, lit(BRASS, 0.8)); m.box(x - 0.3, 0, z - 0.16, 0.36, 0.1, 0.32, WOOD); for (let i = 0; i < 6; i++) if (i !== 3) m.box(x - 0.18 + i * 0.07, 0.35 + i * 0.14, z, 0.008, 1.15 - i * 0.18, 0.008, CREAM); return }
      case 'desk': { m.box(x - 0.44, 0.52, z - 0.28, 0.88, 0.07, 0.56, lit(WOOD, 1.3)); for (const k of [-0.42, 0.18]) m.box(x + k, 0, z - 0.25, 0.24, 0.52, 0.5, WOOD); for (let i = 0; i < 6; i++) m.box(x - 0.34 + r() * 0.42, 0.59 + i * 0.008, z - 0.2 + r() * 0.2, 0.22, 0.008, 0.16, i === 2 ? hex('#8a5a3a') : CREAM); m.tube([x + 0.3, 0.59, z - 0.12], [x + 0.3, 0.68, z - 0.12], 0.06, 0.05, 7, CHAR); m.tube([x + 0.3, 0.66, z - 0.12], [x + 0.38, 0.95, z - 0.18], 0.012, 0.03, 4, RED); return }
      case 'letters': { for (let i = 0; i < 26; i++) { const q = r() * 0.4, a = r() * 6.283, h = 0.5 * (1 - q / 0.45) * r(); m.box(x + Math.cos(a) * q - 0.09, h, z + Math.sin(a) * q - 0.06, 0.18, 0.02, 0.13, r() < 0.15 ? CHAR : lit(CREAM, 0.85 + r() * 0.2)) } m.soft(x, 0.1, z, 0.36, 0.22, 0.32, lit(CREAM, 0.86), r, 0.3); return }
      case 'globe': { m.tube([x, 0, z], [x, 0.06, z], 0.24, 0.2, 9, WOOD); m.tube([x, 0.06, z], [x, 0.42, z], 0.045, 0.045, 6, BRASS); m.soft(x, 0.74, z, 0.3, 0.3, 0.3, hex('#4a7a8a'), r); for (let i = 0; i < 5; i++) { const a = i * 1.3; m.soft(x + Math.cos(a) * 0.2, 0.74 + Math.sin(i * 2) * 0.14, z + Math.sin(a) * 0.2, 0.13, 0.11, 0.13, hex('#c8583a'), r) } m.tube([x, 1.02, z], [x, 1.1, z], 0.03, 0.03, 5, BRASS); return }
    }
  },
  hole: { side: lit(BASALT, 0.8), floor: hex('#2a1a1c'), down: 0.5 },
  fountain: { stone: hex('#9a8486'), water: '#a8dcff' },
  fit(s) {
    const { d, kit } = s, t = holdOf(d), hot = kit.keep(pixelated(lavaSkin())), at = new THREE.Matrix4(), pos = new THREE.Vector3(), q = new THREE.Quaternion(), one = new THREE.Vector3(), up = new THREE.Vector3(0, 1, 0), color = new THREE.Color()
    hot.wrapS = hot.wrapT = THREE.RepeatWrapping
    type Tile = [x0: number, z0: number, x1: number, z1: number]
    const flat = (tiles: Tile[], y: number) => { const g = kit.keep(new THREE.BufferGeometry()), p: number[] = [], uv: number[] = []; for (const [x0, z0, x1, z1] of tiles) for (const [x, z] of [[x0, z0], [x0, z1], [x1, z1], [x0, z0], [x1, z1], [x1, z0]]) { p.push(x, y, z); uv.push(x / 3, z / 3) } g.setAttribute('position', new THREE.Float32BufferAttribute(p, 3)); g.setAttribute('uv', new THREE.Float32BufferAttribute(uv, 2)); return g }
    // The lava of each stream, which rises in its bed when it is sent there and sinks when it isn't.
    const streams = Object.keys(t.level) as Stream[], pools = streams.map(k => { const tiles = t.lava.filter(l => MELTS[l.melt].stream === k), g = new THREE.Mesh(flat(tiles.map(l => [l.x - 0.5, l.y - 0.5, l.x + 0.5, l.y + 0.5]), 0), kit.keep(new THREE.MeshBasicMaterial({ map: hot }))); if (tiles.length) kit.group.add(g); return { k, g } })
    // And what runs under the gratings from the wheels to the doors.
    const grate = new Model(), rail = lit(BRASS, 0.8)
    const runs = streams.map(k => {
      const strips: Tile[] = []
      for (const run of RUNS) {
        if (run[0] !== k) continue
        const pts = runTiles(d, run)
        for (let i = 1; i < pts.length; i++) {
          const [ax, az] = pts[i - 1], [bx, bz] = pts[i], x0 = Math.min(ax, bx), x1 = Math.max(ax, bx), z0 = Math.min(az, bz), z1 = Math.max(az, bz), along = x1 - x0 > z1 - z0, w = 0.3
          const b: Tile = along ? [x0 - 0.5, z0 - w, x1 + 0.5, z0 + w] : [x0 - w, z0 - 0.5, x0 + w, z1 + 0.5], long = along ? b[2] - b[0] : b[3] - b[1]
          strips.push(b)
          grate.quad([b[0], 0.008, b[3]], [b[2], 0.008, b[3]], [b[2], 0.008, b[1]], [b[0], 0.008, b[1]], CHAR)
          if (along) for (const e of [b[1] - 0.08, b[3]]) grate.box(b[0], 0, e, long, 0.045, 0.08, rail); else for (const e of [b[0] - 0.08, b[2]]) grate.box(e, 0, b[1], 0.08, 0.045, long, rail)
          for (let u = 0.1; u < long; u += 0.25) if (along) grate.box(b[0] + u, 0.012, b[1], 0.07, 0.03, w * 2, IRON); else grate.box(b[0], 0.012, b[1] + u, w * 2, 0.03, 0.07, IRON)
        }
      }
      const g = new THREE.Mesh(flat(strips, 0.011), kit.keep(new THREE.MeshBasicMaterial({ map: hot, transparent: true, depthWrite: false })))
      if (strips.length) kit.group.add(g)
      return { k, g }
    })
    kit.add(grate)
    // Rugs, which are only paint.
    const rug = (p: Pixels, room: string, u: number, v: number, w: number, h: number) => { const [x, z] = spot(d, room, u, v), g = new THREE.Mesh(kit.keep(new THREE.PlaneGeometry(w, h)), kit.keep(new THREE.MeshLambertMaterial({ map: kit.keep(pixelated(p)), transparent: true, alphaTest: 0.5 }))); g.rotation.x = -Math.PI / 2; g.position.set(x, 0.012, z); g.receiveShadow = true; kit.group.add(g) }
    rug(carpet(80, 48, PLUM, BRASS), 'step', 0, 0, 5, 3); rug(carpet(112, 48, hex('#3f6a62'), CREAM), 'cloak', -1, 1, 7, 3); rug(carpet(64, 48, hex('#3f6a62'), BRASS), 'smoking', -1, 2.5, 4, 2.4); rug(carpet(64, 32, hex('#3f4a6a'), CREAM), 'morning', 0, 4, 4, 2)
    rug(sums(), 'lodging', 0, 1, 7.5, 5)
    // The crusts: two slabs, turned every way, of any color from ash to white-hot.
    const HARD = new THREE.Color('#8f7f86'), COLD = new THREE.Color('#6d646c'), GLOWS = new THREE.Color(2.6, 0.95, 0.32)
    const halves = [0, 1].map(n => { const all = t.lava.filter((_, i) => i % 2 === n); return { all, mesh: s.many(slab(31 + n), all.length) } }), low = new Map(t.lava.map(l => [l.k, -0.45])), heat = new Map(t.lava.map(l => [l.k, 0]))
    const wheels = t.wheels.map(w => { const { post, round } = valve(w.which === 'a' ? 1.4 : 1); s.put(post, w.site.x, w.site.y, w.site); return { w, g: s.put(round, w.site.x, w.site.y, w.site) } })
    const TURNS: Record<string, number> = { east: 0, north: Math.PI / 2, west: Math.PI }, faces = (w: (typeof wheels)[number]['w']) => TURNS[WAYS[w.which][t[w.which]][0]]
    for (const { w, g } of wheels) g.rotation.y = faces(w)
    const puffs = t.bellows.map(b => { const { base, top, bag } = bellows(), way = b.site.x > d.rooms[b.room].x ? 1 : -1, g = s.put(base, b.site.x, b.site.y, b.site), bagged = new THREE.Group(), lid = new THREE.Group(); if (way < 0) g.rotation.y = Math.PI; g.scale.setScalar(1.1); kit.add(bag, bagged, b.site); kit.add(top, lid, b.site); bagged.position.y = 0.24; lid.position.set(-0.5, 0.3, 0); g.add(bagged, lid); return { b, bagged, lid } })
    // The damper's lever, and the plate it lifts, at the lake's east side.
    const stand = new Model(), arm = new Model(), plate = new Model(), at0 = t.lever
    stand.box(-0.34, 0, -0.24, 0.68, 0.2, 0.48, IRON); for (const x of [-0.22, 0.12]) stand.box(x, 0.2, -0.1, 0.1, 0.42, 0.24, BRASS); arm.box(-0.06, 0, -0.04, 0.12, 1.0, 0.09, SILVER); arm.soft(0, 1.04, 0, 0.12, 0.12, 0.12, RED, rng(3))
    s.put(stand, at0.x, at0.y, at0); const lever = s.put(arm, at0.x, at0.y, at0, 0.4)
    plate.box(-0.1, 0, -0.55, 0.2, 0.75, 1.1, lit(IRON, 1.2)); for (const z of [-0.42, 0, 0.42]) plate.box(-0.13, 0.12, z - 0.05, 0.26, 0.5, 0.1, BRASS); plate.box(-0.14, 0.75, -0.6, 0.28, 0.09, 1.2, BRASS)
    const [px, pz] = spot(d, 'caldera', 5, 0), damper = s.put(plate, px + 0.42, pz)
    for (const o of t.doors) { s.gate(o.link, o.steam ? steamGate() : slag()); s.light(o.link.x, 1, o.link.y + 0.6, o.steam ? 6 : 11, o.steam ? '#ffd9a0' : '#ff7a2a', () => (o.link.open ? 0 : o.lit ? 1.6 : 0.5)) }
    const trays = Array.from({ length: TRAYS }, () => s.put(tray(), 0, 0))
    // The count, on a board on the wall.
    const pictures = Array.from({ length: 12 }, (_, n) => kit.keep(new THREE.MeshBasicMaterial({ map: kit.keep(pixelated(number(n))) }))), page = kit.keep(new THREE.PlaneGeometry(1.5, 1.09))
    const boards = COUNTERS.map(([name, u, melt]) => { const room = named(d, name), x = Math.floor(room.x) + 0.5 + u, m = new Model(); m.box(-0.86, -0.64, -0.06, 1.72, 1.28, 0.08, BRASS); m.tri([-0.3, 0.64, 0.02], [0.3, 0.64, 0.02], [0, 0.86, 0.02], lit(BRASS, 1.2)); s.put(m, x, room.y0 + 0.22, undefined, 1.3); const g = new THREE.Mesh(page, pictures[0]); g.position.set(x, 1.3, room.y0 + 0.25); kit.group.add(g); s.light(x, 1.4, room.y0 + 1, 4, '#ffd9a0'); return { g, melt, room } })
    // Light off the lava, for the lamps to go to: from a tile here and there.
    for (const l of t.lava) { if (Math.floor(l.x) % 4 || Math.floor(l.y) % 3) continue; const m = MELTS[l.melt]; s.light(l.x, 0.6, l.y, 9, '#ff7a2c', sim => (t.calm ? 0.1 : t.level[m.stream] * (m.round && crustOf(t, l, sim.time) !== 'molten' ? 0.45 : 1))) }
    // Bubbles that rise and burst, and steam.
    const MANY = 26, bead = new Model(), wisp = new Model(); bead.soft(0, 0, 0, 1, 1, 1, [255, 160, 60], rng(4)); wisp.soft(0, 0, 0, 1, 1, 1, [255, 250, 245], rng(6))
    const bubbles = s.many(bead, MANY), pop = Array.from({ length: MANY }, (_, i) => ({ x: 0, z: 0, t: -i * 0.13, k: 0, on: false })), steam = s.many(wisp, 24), gates = t.doors.filter(o => o.steam), r = rng(77)
    bubbles.castShadow = bubbles.receiveShadow = steam.castShadow = false
    steam.material = kit.keep(new THREE.MeshBasicMaterial({ color: '#fff4ea', transparent: true, opacity: 0.22, depthWrite: false }))
    return {
      frame(sim, clock, dt) {
        const now = sim.time, ease = (k: number) => 1 - Math.exp(-dt * k), me = sim.player
        hot.offset.set(Math.sin(clock * 0.11) * 0.2 + clock * 0.013, clock * 0.021)
        for (const { k, g } of pools) { const l = t.calm ? 0 : t.level[k]; g.visible = l > 0.02; g.position.y = -0.48 + l * 0.34 + Math.sin(clock * 1.3) * 0.012 }
        for (const { k, g } of runs) { const l = t.calm ? 0 : t.level[k]; g.visible = l > 0.02; g.material.opacity = l }
        for (const { all, mesh } of halves) {
          all.forEach((l, i) => {
            const state = crustOf(t, l, now), want = state === 'molten' ? -0.42 : state === 'cold' ? -0.05 : 0, glow = state === 'going' ? 0.75 + Math.sin(clock * 17 + l.x * 2 + l.y) * 0.25 : state === 'molten' ? 1 : 0
            const y = low.get(l.k)! + (want - low.get(l.k)!) * ease(want < -0.3 ? 9 : 14), h = heat.get(l.k)! + (glow - heat.get(l.k)!) * ease(glow ? 7 : 3), shake = state === 'going' ? Math.sin(clock * 31 + l.k) * 0.012 : 0
            low.set(l.k, y); heat.set(l.k, h)
            mesh.setColorAt(i, color.copy(state === 'cold' ? COLD : HARD).lerp(GLOWS, h * 0.8))
            at.compose(pos.set(l.x + shake, y + (l.k % 5) * 0.004 - 0.008, l.y - shake), q.setFromAxisAngle(up, ((l.k * 7) % 4) * 1.5708), one.setScalar(1)); mesh.setMatrixAt(i, at)
          })
          mesh.instanceMatrix.needsUpdate = true; if (mesh.instanceColor) mesh.instanceColor.needsUpdate = true
        }
        for (const { w, g } of wheels) { let off = (faces(w) - g.rotation.y) % 6.283; if (off > Math.PI) off -= 6.283; if (off < -Math.PI) off += 6.283; g.rotation.y += off * ease(7) }
        for (const { b, bagged, lid } of puffs) { const left = Math.max(0, Math.min(1, (t.breath[b.room] - now) / BREATH)), full = left > 0 ? Math.min(1, (1 - left) * 12) * (0.25 + 0.75 * left) : 0.12 + Math.sin(clock * 1.4 + b.site.x) * 0.02; bagged.scale.y = 0.14 + full * 0.62; lid.rotation.z = full * 0.24; lid.position.y = 0.36 + full * 0.52 }
        lever.rotation.z += ((t.damper ? -0.7 : 0.7) - lever.rotation.z) * ease(8)
        damper.position.y += ((t.damper ? -0.72 : 0) - damper.position.y) * ease(4)
        trays.forEach((g, n) => { const o = trayAt(d, n, now), on = t.calm ? 0 : t.level.E; g.position.set(o.x, -0.1 + on * 0.1 + Math.sin(clock * 1.9 + n * 2) * 0.008, o.y) })
        for (const o of boards) { const m = MELTS[o.melt], n = t.calm || t.level[m.stream] < 0.5 ? 0 : t.breath[o.room.id] > now ? 11 : numberOf(o.melt, now), beat = n && n < 11 ? 1 - Math.min(1, ((now / m.beat!) % 1) * 4) : 0; o.g.material = pictures[n]; o.g.scale.setScalar(1 + beat * 0.05) }
        pop.forEach((o, i) => {
          o.t += dt * (0.8 + (i % 5) * 0.12)
          if (o.t >= 1) { const l = t.lava[Math.floor(r() * t.lava.length)], near = Math.abs(l.x - me.x) < 13 && Math.abs(l.y - me.y) < 10; o.t = near ? 0 : 0.9; o.on = near && crustOf(t, l, now) === 'molten'; o.x = l.x + (r() - 0.5) * 0.7; o.z = l.y + (r() - 0.5) * 0.7; o.k = 0.06 + r() * 0.1 }
          const k = o.on && o.t > 0 ? o.k * Math.min(1, o.t * 1.6) * (o.t > 0.94 ? 1.5 : 1) : 0.0001
          at.compose(pos.set(o.x, -0.14 + o.t * 0.06, o.z), q.identity(), one.set(k, k * 0.8, k)); bubbles.setMatrixAt(i, at)
        })
        bubbles.instanceMatrix.needsUpdate = true
        for (let i = 0; i < 24; i++) { const o = gates[i % gates.length], u = (clock * 0.7 + i * 0.137) % 1, side = i % 4 < 2 ? 1 : -1, k = o.lit > 0 && !t.calm ? (0.05 + u * 0.2) * (1 - u) * 1.6 : 0.0001; at.compose(pos.set(o.link.x + Math.sin(i * 3 + clock) * 0.12 * u, 0.3 + u * 1.9, o.link.y + side * 1.35), q.identity(), one.setScalar(k)); steam.setMatrixAt(i, at) }
        steam.instanceMatrix.needsUpdate = true
      },
    }
  },
}
