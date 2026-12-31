import * as THREE from 'three'
import { Model } from '../../../../art/models.ts'
import { hex, lit, mix, type RGB } from '../../../../art/pixels.ts'
import type { Site } from '../../../../world/area.ts'
import { type Deep, roomAt } from '../../../../world/dungeons/deep.ts'
import { spot } from '../../../../world/dungeons/keeps/drawing.ts'
import { angleOf, armsOf, CALLS, calling, carAt, driven, engineOf, homely, QUIET, runs, type Shaft, squeaks, type Track, WAYS } from '../../../../world/dungeons/keeps/engine.ts'
import { hash2, type Rng, rng } from '../../../../world/rng.ts'
import type { Stage, Style } from '../frame.ts'

// The Quiet Engine: slate and brass, green felt wherever somebody might make a noise, and under half of the floors nothing but
// wheels. Wherever the power goes a shaft turns in the floor, and little lights run along it. Upstairs, where the bird lives, it is
// another house altogether: wood, flowers and sunshine, and a great many small clocks, all of them quite sure of the time.

const SLATE = hex('#5d687e'), STEEL = hex('#8791a6'), BRASS = hex('#d8a548'), COPPER = hex('#c47c50'), IVORY = hex('#f3ebd8'), FELT = hex('#3f8062'), INK = hex('#262a36'), WOOD = hex('#a8743f'), RED = hex('#c8483c'), PIT = hex('#2c3344'), GLOW = hex('#ffe08a'), PLUM = hex('#7a5a8c'), RUST = hex('#b8604e'), LEAF = hex('#4f9a58'), LINDEN = hex('#e6c48c')
type V3 = [number, number, number]
type Bird = [x: number, y: number, z: number, late: number, k: number]
/** What is told to the stage while it is built, to be set going afterwards. */
interface Moving { birds?: Bird[] }
const nesting = (s: Stage) => ((s as Moving).birds ??= [])

/** A piece of a flat ring, from one angle to another. */
function piece(m: Model, a: number, b: number, r0: number, r1: number, y0: number, y1: number, c: RGB) {
  const p = (t: number, q: number, y: number): V3 => [Math.cos(t) * q, y, Math.sin(t) * q]
  m.quad(p(b, r1, y1), p(a, r1, y1), p(a, r0, y1), p(b, r0, y1), lit(c, 1.08)); m.quad(p(a, r1, y1), p(b, r1, y1), p(b, r1, y0), p(a, r1, y0), c); m.quad(p(b, r0, y1), p(a, r0, y1), p(a, r0, y0), p(b, r0, y0), lit(c, 0.7))
  for (const t of [a, b]) { m.quad(p(t, r0, y0), p(t, r1, y0), p(t, r1, y1), p(t, r0, y1), lit(c, 0.82)); m.quad(p(t, r1, y0), p(t, r0, y0), p(t, r0, y1), p(t, r1, y1), lit(c, 0.82)) }
}
const ring = (m: Model, r0: number, r1: number, y0: number, y1: number, c: RGB, n = 28) => { for (let i = 0; i < n; i++) piece(m, (i / n) * 6.2832, ((i + 1) / n) * 6.2832, r0, r1, y0, y1, c) }
/** A toothed wheel lying flat. */
function cog(r: number, c: RGB, high = 0.24, spokes = 5): Model {
  const m = new Model(), teeth = Math.round(r * 9), t = 6.2832 / teeth
  ring(m, r * 0.74, r * 0.92, 0, high, c, Math.max(14, Math.round(r * 14)))
  for (let i = 0; i < teeth; i++) piece(m, i * t, (i + 0.5) * t, r * 0.92, r, 0.02, high - 0.02, lit(c, 0.94))
  for (let i = 0; i < spokes; i++) { const a = (i / spokes) * 6.2832, w = 0.1; piece(m, a - w, a + w, r * 0.2, r * 0.75, high * 0.25, high * 0.8, lit(c, 0.9)) }
  m.tube([0, 0, 0], [0, high * 1.35, 0], r * 0.22, r * 0.2, 12, lit(c, 1.12)); m.tube([0, high * 1.35, 0], [0, high * 1.9, 0], r * 0.09, r * 0.07, 8, lit(STEEL, 1.1))
  return m
}
/** The same standing up, seen from the south, to lean on something. */
function upright(m: Model, x: number, y: number, z: number, r: number, c: RGB, turn = 0) {
  m.tube([x, y, z - 0.05], [x, y, z + 0.05], r * 0.82, r * 0.82, 16, c, 'plain', turn); m.tube([x, y, z + 0.05], [x, y, z + 0.09], r * 0.56, r * 0.56, 14, lit(c, 0.66)); m.tube([x, y, z + 0.09], [x, y, z + 0.14], r * 0.2, r * 0.18, 8, lit(c, 1.25))
  const n = Math.round(6 + r * 12)
  for (let i = 0; i < n; i++) { const a = (i / n) * 6.2832 + turn, u = Math.cos(a), v = Math.sin(a), w = r * 0.13, p = (q: number, k: number): V3 => [x + u * r * q - v * w * k, y + v * r * q + u * w * k, z + 0.05]; m.quad(p(0.78, 1), p(0.78, -1), p(1, -0.7), p(1, 0.7), lit(c, 1.12)) }
}
/** The face of a clock, looking south. */
function face(m: Model, x: number, y: number, z: number, r: number, hour: number, minute: number, rim: RGB) {
  m.tube([x, y, z], [x, y, z + 0.03], r, r, 18, rim); m.tube([x, y, z + 0.03], [x, y, z + 0.04], r * 0.84, r * 0.84, 18, IVORY)
  for (let i = 0; i < 12; i++) { const a = (i / 12) * 6.2832; m.box(x + Math.sin(a) * r * 0.7 - 0.012, y + Math.cos(a) * r * 0.7 - 0.012, z + 0.045, 0.024, 0.024, 0.006, INK) }
  for (const [t, l, w] of [[hour / 12 + minute / 720, 0.44, 0.05], [minute / 60, 0.66, 0.035]]) { const a = t * 6.2832, u = Math.sin(a) * r, v = Math.cos(a) * r, p = (q: number, k: number): V3 => [x + u * q + v * w * k, y + v * q - u * w * k, z + 0.055]; m.quad(p(0, 1), p(l, 1), p(l, -1), p(0, -1), INK); m.quad(p(0, -1), p(l, -1), p(l, 1), p(0, 1), INK) }
}
/** A rail from one spot to another, along one side of a walk. */
function rail(m: Model, x0: number, z0: number, x1: number, z1: number, c = BRASS) {
  const n = Math.max(1, Math.round(Math.hypot(x1 - x0, z1 - z0)))
  for (let i = 0; i <= n; i++) { const x = x0 + ((x1 - x0) * i) / n, z = z0 + ((z1 - z0) * i) / n; m.box(x - 0.045, 0, z - 0.045, 0.09, 0.58, 0.09, lit(c, 0.82)) }
  for (const [y, w] of [[0.56, 0.055], [0.3, 0.03]]) m.box(Math.min(x0, x1) - w, y, Math.min(z0, z1) - w, Math.abs(x1 - x0) + w * 2, w * 1.6, Math.abs(z1 - z0) + w * 2, y > 0.5 ? lit(c, 1.1) : c)
}
/** A clock like a small house. It says one o'clock. The bird in it is somebody else's business. */
function chalet(m: Model, x: number, y: number, z: number, k: number, c: RGB) {
  m.box(x - 0.24 * k, y, z, 0.48 * k, 0.5 * k, 0.16 * k, c)
  for (const s of [-1, 1]) { const [a, b] = s > 0 ? [0, 0.34] : [-0.34, 0], [p, q] = s > 0 ? [0.78, 0.46] : [0.46, 0.78]; m.quad([x + a * k, y + p * k, z + 0.24 * k], [x + b * k, y + q * k, z + 0.24 * k], [x + b * k, y + q * k, z - 0.02 * k], [x + a * k, y + p * k, z - 0.02 * k], RED); m.quad([x + a * k, y + (p - 0.07) * k, z + 0.24 * k], [x + b * k, y + (q - 0.07) * k, z + 0.24 * k], [x + b * k, y + q * k, z + 0.24 * k], [x + a * k, y + p * k, z + 0.24 * k], lit(RED, 1.25)) }
  m.tri([x - 0.24 * k, y + 0.5 * k, z + 0.16 * k], [x + 0.24 * k, y + 0.5 * k, z + 0.16 * k], [x, y + 0.74 * k, z + 0.16 * k], lit(c, 1.12)); face(m, x, y + 0.22 * k, z + 0.16 * k, 0.17 * k, 1, 0, BRASS); m.box(x - 0.07 * k, y + 0.47 * k, z + 0.16 * k, 0.14 * k, 0.14 * k, 0.012, INK)
  for (const s of [-1, 1]) { m.box(x + s * 0.12 * k - 0.008, y - 0.34 * k, z + 0.08 * k, 0.016, 0.34 * k, 0.016, BRASS); m.tube([x + s * 0.12 * k, y - 0.42 * k, z + 0.09 * k], [x + s * 0.12 * k, y - 0.3 * k, z + 0.09 * k], 0.035 * k, 0.045 * k, 6, lit(WOOD, 0.6)) }
}
function coil(m: Model, x: number, z: number, r: number, high: number, c: RGB, turns = 5) { const n = turns * 9, p = (k: number): V3 => { const a = (k / 9) * 6.2832; return [x + Math.cos(a) * r, 0.06 + (k / n) * high, z + Math.sin(a) * r] }; for (let i = 0; i < n; i++) m.tube(p(i), p(i + 1), 0.032, 0.032, 5, c) }
function flowers(m: Model, x: number, y: number, z: number, long: number, r: Rng) { m.box(x - long / 2, y, z - 0.09, long, 0.17, 0.2, lit(WOOD, 0.8)); for (let i = 0; i < long * 9; i++) { const u = x - long / 2 + 0.06 + r() * (long - 0.12); m.soft(u, y + 0.2 + r() * 0.05, z + r() * 0.08, 0.075, 0.07, 0.07, LEAF, r); m.soft(u + 0.03, y + 0.28 + r() * 0.08, z + 0.05 + r() * 0.05, 0.05, 0.05, 0.05, i % 3 ? RED : hex('#f2a0b0'), r) } }

const SHH = ['111 101 101', '100 101 101', '111 111 111', '001 101 101', '111 101 101']

/** The things that only stand about. */
function stood(m: Model, what: string, x: number, z: number, v: number, r: Rng, s: Stage) {
  switch (what) {
    case 'slippers':
      for (const e of [-0.44, 0.38]) m.box(x + e, 0, z - 0.2, 0.06, 0.95, 0.4, WOOD)
      for (const y of [0.16, 0.52, 0.88]) { m.box(x - 0.44, y, z - 0.2, 0.88, 0.05, 0.42, lit(WOOD, 1.1)); for (let i = 0; i < 4; i++) { const c = [FELT, PLUM, RUST, hex('#4c6e9c')][Math.floor(r() * 4)], u = x - 0.32 + i * 0.21; m.soft(u, y + 0.1, z + 0.05, 0.075, 0.055, 0.15, c, r); m.soft(u, y + 0.13, z + 0.12, 0.055, 0.045, 0.06, lit(c, 1.2), r) } }
      return
    case 'clock': {
      const c = lit(hex('#7a5442'), 0.9 + v * 0.25)
      m.box(x - 0.3, 0, z - 0.2, 0.6, 0.22, 0.42, lit(c, 0.85)); m.box(x - 0.23, 0.22, z - 0.16, 0.46, 1, 0.34, c); m.box(x - 0.29, 1.2, z - 0.2, 0.58, 0.56, 0.4, lit(c, 1.1)); m.box(x - 0.33, 1.74, z - 0.23, 0.66, 0.07, 0.46, BRASS); m.box(x - 0.14, 0.36, z + 0.18, 0.28, 0.72, 0.01, INK); face(m, x, 1.48, z + 0.2, 0.21, 3 + Math.floor(v * 8), Math.floor(v * 57), BRASS)
      // The pendulum has a cushion tied to it.
      m.box(x - 0.012, 0.56, z + 0.19, 0.024, 0.5, 0.012, BRASS); m.soft(x, 0.54, z + 0.21, 0.1, 0.09, 0.05, FELT, r)
      return
    }
    case 'cosy': {
      // A bell in a knitted cosy, so that it is no trouble to anybody.
      const c = [RUST, FELT, PLUM, hex('#c49a4a')][Math.floor(v * 4)]
      m.box(x - 0.24, 0, z - 0.24, 0.48, 0.5, 0.48, SLATE); m.box(x - 0.28, 0.5, z - 0.28, 0.56, 0.05, 0.56, BRASS); m.soft(x, 0.74, z, 0.25, 0.23, 0.25, c, r); for (const y of [0.66, 0.78]) m.tube([x, y, z], [x, y + 0.035, z], 0.262, 0.255, 14, lit(c, 1.35)); m.soft(x, 1, z, 0.08, 0.08, 0.08, IVORY, r)
      return
    }
    case 'hush':
      m.box(x - 0.035, 0, z - 0.03, 0.07, 1.05, 0.06, BRASS); m.tube([x, 0, z], [x, 0.05, z], 0.22, 0.2, 10, lit(BRASS, 0.8)); m.box(x - 0.4, 0.98, z - 0.03, 0.8, 0.56, 0.06, BRASS); m.box(x - 0.36, 1.02, z + 0.03, 0.72, 0.48, 0.012, IVORY)
      // SHH, in letters for those at the back.
      SHH.forEach((row, j) => [...row].forEach((o, i) => { if (o === '1') m.box(x - 0.29 + i * 0.053, 1.35 - j * 0.062, z + 0.043, 0.05, 0.058, 0.008, RED) }))
      return
    case 'cogs': { const c = v > 0.5 ? BRASS : COPPER; upright(m, x - 0.12, 0.46, z - 0.12, 0.46, c, v); upright(m, x + 0.26, 0.25, z + 0.08, 0.26, lit(STEEL, 1.1), v * 3); m.tube([x + 0.05, 0, z + 0.3], [x + 0.05, 0.08, z + 0.3], 0.16, 0.16, 10, lit(c, 0.9)); return }
    case 'spindle': { const c = [hex('#d8d2e8'), hex('#a8c0b4'), hex('#d8b49a')][Math.floor(v * 3)]; m.tube([x, 0, z], [x, 0.1, z], 0.3, 0.28, 12, WOOD); m.tube([x, 0.1, z], [x, 1.5, z], 0.05, 0.03, 7, BRASS); m.tube([x, 0.18, z], [x, 0.62, z], 0.12, 0.25, 12, c); m.tube([x, 0.62, z], [x, 1.1, z], 0.25, 0.08, 12, lit(c, 1.05)); for (const y of [0.34, 0.5, 0.74, 0.9]) m.tube([x, y, z], [x, y + 0.02, z], 0.21, 0.21, 12, lit(c, 0.82)); return }
    case 'knitting': {
      // An armchair, and the next cosy, nearly done.
      m.box(x - 0.36, 0.08, z - 0.3, 0.72, 0.3, 0.62, PLUM); m.box(x - 0.36, 0.3, z - 0.38, 0.72, 0.62, 0.2, lit(PLUM, 1.1)); for (const e of [-0.42, 0.28]) m.box(x + e, 0.08, z - 0.3, 0.14, 0.46, 0.62, lit(PLUM, 1.18)); m.soft(x, 0.47, z + 0.04, 0.17, 0.12, 0.15, RUST, r)
      for (const e of [-1, 1]) m.tube([x - e * 0.05, 0.5, z + 0.06], [x + e * 0.22, 0.74, z + 0.14], 0.014, 0.01, 5, IVORY); m.soft(x + 0.12, 0.1, z + 0.44, 0.11, 0.1, 0.11, RUST, r)
      return
    }
    case 'bench':
      m.box(x - 0.48, 0.56, z - 0.28, 0.96, 0.08, 0.56, WOOD, 'roof'); for (const e of [-0.44, 0.36]) for (const q of [-0.24, 0.16]) m.box(x + e, 0, z + q, 0.08, 0.56, 0.08, lit(WOOD, 0.7)); m.tube([x - 0.22, 0.64, z], [x - 0.22, 0.69, z], 0.17, 0.17, 12, BRASS); m.tube([x - 0.22, 0.69, z], [x - 0.22, 0.73, z], 0.1, 0.1, 9, STEEL); m.box(x + 0.05, 0.64, z + 0.05, 0.32, 0.03, 0.05, STEEL); m.soft(x + 0.2, 0.7, z - 0.12, 0.07, 0.07, 0.07, COPPER, r); m.tube([x + 0.38, 0.64, z - 0.16], [x + 0.38, 0.98, z - 0.16], 0.02, 0.02, 5, BRASS); m.tube([x + 0.38, 0.92, z - 0.16], [x + 0.38, 1.04, z - 0.16], 0.13, 0.06, 9, hex('#ffe2a0'), 'glow')
      return
    case 'jars':
      // Every noise that was ever found in the house, each in a jar of its own with the lid on.
      for (const e of [-0.46, 0.4]) m.box(x + e, 0, z - 0.16, 0.06, 1.5, 0.34, lit(WOOD, 0.75))
      for (const y of [0.12, 0.58, 1.04]) { m.box(x - 0.46, y, z - 0.16, 0.92, 0.05, 0.36, WOOD); for (let i = 0; i < 4; i++) { const u = x - 0.3 + i * 0.2, c = [hex('#a8dcec'), hex('#ffb0a0'), hex('#d8f09a'), hex('#e0b8f4')][Math.floor(r() * 4)]; m.tube([u, y + 0.05, z + 0.04], [u, y + 0.28, z + 0.04], 0.075, 0.075, 9, lit(c, 0.75)); m.soft(u, y + 0.16, z + 0.105, 0.035, 0.05, 0.02, c, r); m.tube([u, y + 0.28, z + 0.04], [u, y + 0.32, z + 0.04], 0.08, 0.08, 9, BRASS) } }
      return
    case 'shelf':
      // Drawers for small parts, and what was too large for them on top.
      m.box(x - 0.46, 0, z - 0.3, 0.92, 1.15, 0.5, WOOD); m.box(x - 0.49, 1.15, z - 0.33, 0.98, 0.06, 0.56, lit(WOOD, 1.2)); for (let j = 0; j < 4; j++) for (let i = 0; i < 4; i++) { const u = x - 0.42 + i * 0.215, y = 0.08 + j * 0.265, out = r() > 0.85 ? 0.14 : 0.015; m.box(u, y, z + 0.2, 0.19, 0.22, out, lit(WOOD, 1.25)); m.soft(u + 0.095, y + 0.11, z + 0.21 + out, 0.025, 0.025, 0.02, BRASS, r) }
      upright(m, x - 0.16, 1.44, z - 0.04, 0.24, v > 0.5 ? COPPER : BRASS, v); upright(m, x + 0.24, 1.36, z + 0.06, 0.16, STEEL, v * 2)
      return
    case 'crate': m.box(x - 0.36, 0, z - 0.32, 0.72, 0.6, 0.64, WOOD, 'roof'); for (const y of [0, 0.52]) m.box(x - 0.39, y, z - 0.35, 0.78, 0.09, 0.7, lit(WOOD, 0.78)); for (let i = 0; i < 5; i++) m.soft(x + (r() - 0.5) * 0.45, 0.62, z + (r() - 0.5) * 0.4, 0.09, 0.05, 0.09, i % 2 ? BRASS : COPPER, r); return
    case 'barrel': { const c = v > 0.5 ? FELT : hex('#6a7288'); m.tube([x, 0, z], [x, 0.42, z], 0.29, 0.34, 12, c); m.tube([x, 0.42, z], [x, 0.84, z], 0.34, 0.29, 12, c); for (const y of [0.12, 0.66]) m.tube([x, y, z], [x, y + 0.06, z], 0.335, 0.345, 12, BRASS); m.soft(x + 0.08, 0.86, z + 0.06, 0.05, 0.04, 0.05, INK, r); m.box(x - 0.13, 0.34, z + 0.335, 0.26, 0.2, 0.014, IVORY); m.tri([x - 0.05, 0.4, z + 0.352], [x + 0.05, 0.4, z + 0.352], [x, 0.51, z + 0.352], INK); return }
    case 'drum':
      // The drum of a musical box, lying down, with a blanket over most of it.
      for (const e of [-0.44, 0.34]) m.box(x + e, 0, z - 0.26, 0.1, 0.5, 0.52, WOOD); m.tube([x - 0.34, 0.46, z], [x + 0.34, 0.46, z], 0.27, 0.27, 14, BRASS)
      for (let i = 0; i < 26; i++) { const a = r() * 3.1 - 0.4; m.box(x - 0.3 + r() * 0.6, 0.46 + Math.sin(a) * 0.27, z + Math.cos(a) * 0.27, 0.03, 0.04, 0.03, lit(BRASS, 1.3)) }
      if (v > 0.4) m.tube([x - 0.18, 0.46, z], [x + 0.2, 0.46, z], 0.3, 0.3, 14, FELT)
      return
    case 'springs': coil(m, x - 0.16, z - 0.08, 0.17, 0.8 + v * 0.4, lit(STEEL, 1.15)); coil(m, x + 0.2, z + 0.12, 0.12, 0.45, BRASS, 4); m.tube([x + 0.2, 0.52, z + 0.12], [x + 0.2, 0.55, z + 0.12], 0.13, 0.13, 9, RED); return
    case 'feathers': for (let i = 0; i < 6; i++) { const a = r() * 6.28, u = x + (r() - 0.5) * 0.8, w = z + (r() - 0.5) * 0.8, c = [BRASS, IVORY, hex('#e8c878')][i % 3], p = Math.cos(a) * 0.17, q = Math.sin(a) * 0.17; m.quad([u - p, 0.025, w - q], [u - q * 0.35, 0.03, w + p * 0.35], [u + p, 0.025, w + q], [u + q * 0.35, 0.03, w - p * 0.35], c) } return
    case 'cuckoos': m.box(x - 0.05, 0, z - 0.05, 0.1, 0.72, 0.1, lit(WOOD, 0.7)); m.tube([x, 0, z], [x, 0.06, z], 0.24, 0.22, 9, lit(WOOD, 0.8)); chalet(m, x, 0.66, z - 0.06, 1.15, v > 0.5 ? WOOD : lit(WOOD, 1.25)); nesting(s).push([x, 1.28, z + 0.1, v, 1.1]); return
    case 'egg': for (let i = 0; i < 9; i++) { const a = (i / 9) * 6.28; m.tube([x + Math.cos(a) * 0.36, 0.05, z + Math.sin(a) * 0.36], [x + Math.cos(a + 1) * 0.36, 0.2, z + Math.sin(a + 1) * 0.36], 0.05, 0.03, 5, i % 2 ? BRASS : lit(STEEL, 1.1)) } m.soft(x, 0.36, z, 0.22, 0.3, 0.22, hex('#e9d9a8'), r); m.tube([x, 0.34, z], [x, 0.39, z], 0.227, 0.227, 14, BRASS); return
    case 'geraniums': m.box(x - 0.34, 0, z - 0.08, 0.06, 0.4, 0.16, lit(WOOD, 0.7)); m.box(x + 0.28, 0, z - 0.08, 0.06, 0.4, 0.16, lit(WOOD, 0.7)); flowers(m, x, 0.38, z, 0.86, r); return
  }
}

/** A door quilted from top to bottom, with an ear trumpet in the middle of it. */
function listener(): Model {
  const m = new Model(), r = rng(4)
  m.box(0, 0, -0.09, 3, 1.95, 0.18, lit(FELT, 0.85)); m.box(0, 1.9, -0.13, 3, 0.1, 0.26, BRASS); m.box(0, 0, -0.12, 3, 0.1, 0.24, BRASS)
  for (const s of [-1, 1]) {
    for (let j = 0; j < 4; j++) for (let i = 0; i < 7; i++) m.soft(0.22 + i * 0.427, 0.32 + j * 0.43, s * 0.09, 0.2, 0.2, 0.055, lit(FELT, 1.05), r)
    for (let j = 0; j < 3; j++) for (let i = 0; i < 6; i++) m.soft(0.43 + i * 0.427, 0.535 + j * 0.43, s * 0.12, 0.035, 0.035, 0.03, BRASS, r)
    m.tube([1.5, 0.98, s * 0.1], [1.5, 1.02, s * 0.3], 0.08, 0.13, 10, BRASS); m.tube([1.5, 1.02, s * 0.3], [1.5, 1.12, s * 0.62], 0.13, 0.38, 14, lit(BRASS, 1.1)); m.tube([1.5, 1.115, s * 0.6], [1.5, 1.12, s * 0.63], 0.31, 0.31, 14, INK)
  }
  return m
}
function slats(): Model { const m = new Model(); for (let i = 0; i < 8; i++) m.box(0, i * 0.24, -0.05 - (i % 2) * 0.02, 3, 0.22, 0.12, lit(STEEL, i % 2 ? 0.95 : 1.15)); m.box(0, 1.9, -0.12, 3, 0.12, 0.24, BRASS); m.box(1.3, 0.1, 0.07, 0.4, 0.08, 0.06, BRASS); return m }
/** And one with cotton in both its ears. */
function deaf(): Model {
  const m = new Model(), r = rng(9)
  for (let i = 0; i < 9; i++) m.box(0.02 + i * 0.33, 0, -0.08, 0.32, 1.92, 0.16, lit(WOOD, 0.95 + (i * 5 % 4) * 0.08)); m.box(0, 1.88, -0.12, 3, 0.12, 0.24, RED)
  for (const s of [-1, 1]) { const z = (k: number) => s * (0.08 + k); for (const e of [0.62, 2.38]) { m.soft(e, 1.15, z(0.02), 0.24, 0.34, 0.09, hex('#e8b896'), r); m.soft(e, 1.15, z(0.1), 0.13, 0.16, 0.12, IVORY, r) } for (const k of [-0.07, 0.07]) m.soft(1.5 + k, 1.22, z(0), 0.1, 0.1, 0.03, RED, r); m.soft(1.5, 1.12, z(0), 0.09, 0.12, 0.03, RED, r) }
  return m
}
/** Something round of one color that is its own light. */
function lampOf(size: number, c: RGB): Model { const ball = new Model(), m = new Model(); ball.soft(0, 0, 0, size, size, size, c, () => 0.5); for (const [, { pos: p }] of ball.parts) for (let i = 0; i < p.length; i += 9) m.tri([p[i], p[i + 1], p[i + 2]], [p[i + 3], p[i + 4], p[i + 5]], [p[i + 6], p[i + 7], p[i + 8]], c, 'glow'); return m }

/** How many tiles there are to a row: the door of a way east stands on three, one below the other. */
const widthOf = (d: Deep): number => { const { tiles } = d.links.find(l => !l.ns)!; return tiles[1] - tiles[0] }
const BARE = ['table', 'crossing', 'rails', 'choir', 'ferry']

export const engine: Style = {
  mood: { light: [222, 226, 246], sky: [140, 154, 190], bright: 0.62, fog: [20, 24, 36], haze: 0.07, mote: [255, 230, 170], moteFall: 0.05, motes: 0.45 },
  // Upstairs it is a fine day, and always about lunchtime.
  other: {
    mood: { light: [255, 232, 176], sky: [190, 216, 236], bright: 0.95, fog: [70, 92, 110], haze: 0.05, mote: [255, 246, 210], moteFall: 0.18, motes: 1 },
    at: (d, x, y) => Math.max(0, ...d.rooms.filter(homely).map(o => Math.min(1, 1 - Math.max(o.x0 - x, x - o.x1 - 1, o.y0 - y, y - o.y1 - 1, 0) / 3))),
  },
  lantern: ['#ffeccc', 8, 9],
  floor(p, kind) {
    if (kind === 4 || kind === 5) { const c = lit(FELT, kind === 4 ? 1 : 0.95); p.rect(0, 0, 16, 16, (x, y) => (hash2(x, y, kind) > 0.8 ? lit(c, 1.1) : hash2(x, y, kind + 7) > 0.8 ? lit(c, 0.9) : c)); return }
    if (kind === 6 || kind === 7) { const c = lit(BRASS, kind === 6 ? 0.66 : 0.6); p.rect(0, 0, 16, 16, (x, y) => (x === 0 || y === 0 ? lit(c, 0.62) : (x - y + 32) % 8 === 0 && (x + y) % 8 > 3 ? lit(c, 1.3) : (x + y) % 8 === 0 && (x - y + 32) % 8 > 3 ? lit(c, 1.22) : c)); return }
    if (kind === 8 || kind === 9) { p.rect(0, 0, 16, 16, (x, y) => { const c = lit(LINDEN, [0.84, 0.94, 0.88, 0.98][(y >> 2) % 4]); return y % 4 === 0 ? lit(LINDEN, 0.6) : x === (kind === 8 ? 3 + (y >> 2) * 4 : 14 - (y >> 2) * 3) % 16 ? lit(LINDEN, 0.66) : hash2(x >> 1, y, kind) > 0.9 ? lit(c, 0.88) : c }); return }
    const base = kind % 2 ? hex('#69748a') : hex('#7c879c')
    p.rect(0, 0, 16, 16, (x, y) => (x === 0 || y === 0 ? lit(base, 0.72) : x === 1 || y === 1 ? lit(base, 1.1) : hash2(x, y, kind) > 0.94 ? lit(base, 0.92) : base))
    if (kind > 9) { p.ellipse(8, 8, 4.5, 4.5, lit(BRASS, 0.8)); p.ellipse(8, 8, 2.8, 2.8, base); p.rect(7, 2, 2, 12, lit(BRASS, 0.8)); p.rect(2, 7, 12, 2, lit(BRASS, 0.8)); p.rect(7, 7, 2, 2, base) }
  },
  lay(d, i, j) {
    if (engineOf(d).felt[j * widthOf(d) + i]) return 4 + ((i + j) % 2)
    const o = roomAt(d, i + 0.5, j + 0.5)
    if (o && BARE.includes(o.name!)) return 6 + ((i + j) % 2)
    if (o ? homely(o) : [1, 2, 3, 4].some(n => [n, -n].some(q => { const near = roomAt(d, i + 0.5, j + 0.5 + q); return near && homely(near) }))) return 8 + (i % 2)
    return hash2(i, j, 5) > 0.965 ? 10 + ((i + j) % 2) : (i + j) % 2
  },
  wall: { side: SLATE, cap: hex('#99a4ba'), foot: lit(BRASS, 0.72), skin: 'plain', tall: 2.2 },
  front(m, x, z, nth, r, s) {
    const o = roomAt(s.d, x + 0.5, z + 0.5), at = s.d.stands.some(q => q.x === x + 0.5 && q.y === z + 0.5) ? 1 : nth % 7
    if (o && homely(o)) {
      for (let i = 0; i < 4; i++) m.box(x + i * 0.25 + 0.01, 0.14, z, 0.23, 1.9, 0.05, lit(LINDEN, 0.84 + ((nth * 3 + i) % 4) * 0.05)); m.box(x, 1.98, z, 1, 0.14, 0.12, RED); m.box(x, 0.74, z + 0.04, 1, 0.07, 0.05, lit(WOOD, 0.8))
      if (nth % 3 === 0) { chalet(m, x + 0.5, 1.12, z + 0.05, 1, lit(WOOD, 1.1)); nesting(s).push([x + 0.5, 1.66, z + 0.2, r(), 1]) }
      // A window with a sky in it, which is painted on.
      else if (nth % 3 === 1) { m.box(x + 0.08, 0.92, z + 0.04, 0.84, 0.96, 0.03, IVORY); m.box(x + 0.14, 0.98, z + 0.065, 0.72, 0.84, 0.012, hex('#8ccbe8')); m.tri([x + 0.14, 0.98, z + 0.08], [x + 0.86, 0.98, z + 0.08], [x + 0.56, 1.52, z + 0.08], hex('#7fae7c')); m.tri([x + 0.45, 1.34, z + 0.083], [x + 0.65, 1.36, z + 0.083], [x + 0.56, 1.52, z + 0.083], IVORY); m.box(x + 0.48, 0.98, z + 0.085, 0.04, 0.84, 0.01, IVORY); flowers(m, x + 0.5, 0.82, z + 0.14, 0.8, r) }
      return
    }
    // Panels with a molding, and now and then a dial, a train of wheels or a pipe with a sock on it.
    m.box(x, 0.14, z, 1, 0.62, 0.04, lit(SLATE, 0.82)); m.box(x, 0.76, z, 1, 0.07, 0.07, BRASS); m.box(x + 0.12, 0.24, z + 0.04, 0.76, 0.42, 0.02, lit(SLATE, 1.12)); m.box(x, 2.02, z, 1, 0.09, 0.09, lit(BRASS, 0.85))
    if (at === 0) { m.box(x + 0.36, 0.14, z, 0.28, 1.9, 0.13, lit(SLATE, 1.15)); m.box(x + 0.32, 1.86, z, 0.36, 0.16, 0.18, BRASS) }
    else if (at === 2) { upright(m, x + 0.4, 1.42, z + 0.08, 0.4, BRASS, nth); upright(m, x + 0.86, 1.13, z + 0.06, 0.2, COPPER, nth * 2) }
    else if (at === 4) { face(m, x + 0.5, 1.4, z + 0.01, 0.42, (nth * 5) % 12, (nth * 13) % 60, BRASS); s.light(x + 0.5, 1.7, z + 1, 5, '#ffe6b0') }
    else if (at === 5) { m.tube([x + 0.3, 0.8, z + 0.12], [x + 0.3, 2, z + 0.12], 0.07, 0.07, 8, COPPER); m.tube([x + 0.7, 0.8, z + 0.12], [x + 0.7, 2, z + 0.12], 0.05, 0.05, 8, STEEL); m.tube([x + 0.3, 1.1, z + 0.12], [x + 0.3, 1.6, z + 0.12], 0.12, 0.1, 8, [FELT, PLUM, RUST][nth % 3]) }
  },
  stand: stood,
  holes: d => new Set([...d.rock.keys()].filter(k => d.rock[k] === 2)),
  hole: { side: PIT, floor: hex('#0d1018'), down: 5 },
  fountain: { stone: hex('#b9c0d0'), water: '#a8dcec' },
  fit(s) {
    const { d, kit, area } = s, t = engineOf(d), { group } = kit, still = new Model(), spin: { o: THREE.Object3D; on: () => boolean; by: number; axis: 'x' | 'y'; now: number }[] = []
    const turns = (o: THREE.Object3D, by: number, on: () => boolean, axis: 'x' | 'y' = 'y') => { spin.push({ o, by, on, axis, now: on() ? 1 : 0 }) }
    const at = (room: string, u = 0, v = 0) => spot(d, room, u, v), named = (n: string) => d.rooms.find(o => o.name === n)!

    // Wheels upon wheels under the rooms without a floor, which go when what is over them does.
    const under: [room: string, on: () => boolean, all: [u: number, v: number, r: number, y: number, c: RGB][]][] = [
      ['table', () => runs(t, 'table'), [[0, 0, 3.1, -1.7, COPPER], [-4.6, -3.1, 2.1, -2.3, BRASS], [4.7, 3.2, 2.2, -2.5, BRASS], [4.3, -3.4, 1.7, -1.5, STEEL], [-4.4, 3.6, 1.8, -1.6, STEEL]]],
      ['crossing', () => runs(t, 'crossing'), [[0, 0, 2.7, -1.6, BRASS], [4.6, 3.4, 2.1, -2.1, COPPER], [-4.6, -3.4, 2.1, -2.1, COPPER], [-4.3, 3.5, 1.7, -1.4, STEEL], [4.3, -3.5, 1.7, -1.4, STEEL]]],
      ['rails', () => runs(t, 'car'), [[0, 0, 1.4, -1, BRASS], [-3.9, 3.7, 2.2, -2.2, COPPER], [3.8, 3.6, 2.4, -1.9, STEEL], [0.2, 3.9, 1.5, -2.6, BRASS], [-4.4, -4, 1.3, -1.8, STEEL], [4.5, -4, 1.3, -1.8, BRASS]]],
      ['ferry', () => runs(t, 'belt'), [[0, 0, 2.1, -2, COPPER], [2.6, 3.6, 1.8, -2.7, BRASS], [-2, -4, 1.8, -2.4, STEEL], [2.5, -3.6, 1.4, -2, BRASS]]],
      ['choir', () => runs(t, 'wheel'), [[0, 0, 4, -2.1, BRASS], [-5.2, -4.4, 2.2, -2.8, COPPER], [5.3, 4.4, 2.3, -2.8, COPPER], [5.2, -4.5, 1.9, -1.7, STEEL], [-5.1, 4.5, 1.9, -1.7, STEEL]]],
    ]
    for (const [room, on, all] of under) {
      all.forEach(([u, v, r, y, c], i) => { const [x, z] = at(room, u, v), g = s.put(cog(r, lit(c, 0.92), 0.3, r > 2.5 ? 8 : 6), x, z, undefined, y); turns(g, ((i % 2 ? 1 : -1) * 1.1) / r, on); still.tube([x, -5, z], [x, y, z], 0.16, 0.16, 8, lit(STEEL, 0.6)) })
      const [x, z] = at(room); s.light(x, 1.9, z + 1, 11, '#ffe2ac'); for (const e of [-1, 1]) s.light(x - 2.5 * e, -0.9, z + 2.6 * e, 9, '#ffb060', () => (on() ? 1 : 0.35))
    }

    // The edges of what floor there is: a rail, and where something may come alongside, a bar that is down as long as it has.
    const bars: { o: THREE.Object3D; open: () => boolean; now: number }[] = [], bar = new Model(), [belt, car] = t.tracks, w = area.w
    bar.box(-1.42, 0.5, -0.05, 2.84, 0.1, 0.1, IVORY); for (let i = 0; i < 5; i++) bar.box(-1.2 + i * 0.56, 0.495, -0.056, 0.28, 0.11, 0.112, RED)
    const brink = (room: string, f: (i: number, j: number, u: number, v: number) => void) => { const o = named(room); for (let j = o.y0; j <= o.y1; j++) for (let i = o.x0; i <= o.x1; i++) if (d.rock[j * w + i] === 0) for (const [u, v] of WAYS) if (d.rock[(j + v) * w + i + u] === 2) f(i, j, u, v) }
    for (const [room, reach] of [['table', 3], ['crossing', 3], ['rails', 3], ['choir', 4]] as const) {
      const [cx, cz] = at(room), disc = t.discs.find(q => q.x === cx && q.y === cz)
      brink(room, (i, j, u, v) => {
        const x = i + 0.5 + u * 0.5, z = j + 0.5 + v * 0.5
        still.box(x - (u ? 0.05 : 0.5), -0.3, z - (v ? 0.05 : 0.5), u ? 0.1 : 1, 0.32, v ? 0.1 : 1, lit(BRASS, 0.8))
        if (Math.abs(u ? j + 0.5 - cz : i + 0.5 - cx) > 1.1) rail(still, x - v * 0.5 - u * 0.06, z - u * 0.5 - v * 0.06, x + v * 0.5 - u * 0.06, z + u * 0.5 - v * 0.06)
      })
      WAYS.forEach(([u, v], way) => {
        if (room === 'rails' && way === 2) return
        const x = cx + u * (reach + 0.62), z = cz + v * (reach + 0.62), g = s.put(bar, x, z), open = disc ? () => disc.going === null && armsOf(disc).includes(way) : () => car.to === null && car.at === [4, 8, -1, 0][way]
        if (u) g.rotation.y = Math.PI / 2
        for (const e of [-1.5, 1.5]) still.tube([x + v * e, 0, z + u * e], [x + v * e, 0.74, z + u * e], 0.09, 0.08, 8, BRASS)
        bars.push({ o: g, open, now: open() ? 1 : 0 })
      })
    }
    // Over the pit with the belt there is none, but the edge is painted.
    brink('ferry', (i, j, u, v) => { for (let n = 0; n < 4; n++) still.box(i + (u ? (u > 0 ? 0.86 : 0) : n * 0.25), -0.2, j + (v ? (v > 0 ? 0.86 : 0) : n * 0.25), u ? 0.14 : 0.25, 0.225, v ? 0.14 : 0.25, n % 2 ? INK : BRASS) })

    // The tables and the great wheel.
    const plate = (m: Model, u: number, v: number) => { m.box(u - 0.5, -0.2, v - 0.5, 1, 0.215, 1, lit(COPPER, 0.6)); m.box(u - 0.46, 0.015, v - 0.46, 0.92, 0.012, 0.92, lit(BRASS, (u + v + 20) % 2 ? 0.88 : 0.98)); for (const e of [-0.36, 0.36]) m.box(u + e - 0.03, 0.027, v + e - 0.03, 0.06, 0.02, 0.06, lit(BRASS, 1.3)) }
    const discs = t.discs.map(o => {
      const m = new Model(), has = (u: number, v: number) => Math.max(Math.abs(u), Math.abs(v)) <= 1 || o.arms.some(a => { const [p, q] = WAYS[a], out = u * p + v * q; return out > 0 && out <= o.r && Math.abs(u * q) + Math.abs(v * p) <= 1 })
      for (let v = -o.r; v <= o.r; v++) for (let u = -o.r; u <= o.r; u++) if (has(u, v)) { plate(m, u, v); for (const [p, q] of WAYS) if (!has(u + p, v + q) && Math.max(Math.abs(u + p), Math.abs(v + q)) <= o.r) rail(m, u + p * 0.44 - q * 0.5, v + q * 0.44 - p * 0.5, u + p * 0.44 + q * 0.5, v + q * 0.44 + p * 0.5) }
      // The rim it runs on, a little below, with teeth.
      const rim = o.r + 0.32, teeth = Math.round(rim * 11), k = 6.2832 / teeth; ring(m, rim - 0.42, rim - 0.12, -0.46, -0.22, lit(STEEL, 0.95), 40); for (let i = 0; i < teeth; i++) piece(m, i * k, (i + 0.5) * k, rim - 0.12, rim, -0.44, -0.24, STEEL)
      for (let i = 0; i < 8; i++) piece(m, i * 0.7854 - 0.045, i * 0.7854 + 0.045, 0.6, rim - 0.4, -0.42, -0.26, lit(STEEL, 0.8)); m.tube([0, -1.6, 0], [0, -0.2, 0], 0.5, 0.6, 14, lit(BRASS, 0.8))
      if (o.auto) { ring(m, 0.55, 0.85, 0.027, 0.045, COPPER, 20); for (const a of o.arms) { const [p, q] = WAYS[a], y = 0.05; m.tri([p * 3.2, y, q * 3.2], [p * 2.5 + q * 0.4, y, q * 2.5 - p * 0.4], [p * 2.5 - q * 0.4, y, q * 2.5 + p * 0.4], IVORY); m.tri([p * 3.2, y, q * 3.2], [p * 2.5 - q * 0.4, y, q * 2.5 + p * 0.4], [p * 2.5 + q * 0.4, y, q * 2.5 - p * 0.4], IVORY) } }
      return { o, g: s.put(m, o.x, o.y) }
    })
    const grip = new Model(), post = new Model()
    ring(grip, 0.26, 0.35, 0.74, 0.82, RED, 16); for (let i = 0; i < 4; i++) { const a = i * 1.5708; piece(grip, a - 0.12, a + 0.12, 0.05, 0.28, 0.75, 0.81, lit(BRASS, 1.1)) } grip.tube([0, 0.7, 0], [0, 0.88, 0], 0.07, 0.06, 8, BRASS)
    post.tube([0, 0, 0], [0, 0.08, 0], 0.27, 0.25, 12, STEEL); post.tube([0, 0.08, 0], [0, 0.76, 0], 0.11, 0.08, 9, BRASS)
    const hands = s.sites('handle').map(site => { const o = t.discs.find(q => Math.hypot(q.x - site.x, q.y - site.y) < 7)!, g = s.put(post, site.x, site.y, site), turn = new THREE.Group(); kit.add(grip, turn, site); g.add(turn); return { site, o, hub: o.hub!.site === site, g, turn } })

    // The belt and the car.
    const slab = new Model(), cabin = new Model()
    for (let v = -1; v <= 1; v++) for (let u = -1; u <= 1; u++) { plate(slab, u, v); plate(cabin, u, v) }
    for (const e of [-1.4, 1.4]) { slab.box(-1.5, -0.24, e - 0.08, 3, 0.2, 0.16, STEEL); slab.box(e - 0.08, -0.24, -1.5, 0.16, 0.2, 3, STEEL); for (const q of [-1.4, 1.4]) { cabin.tube([e, 0, q], [e, 0.72, q], 0.07, 0.07, 8, BRASS); cabin.soft(e, 0.78, q, 0.1, 0.1, 0.1, lit(BRASS, 1.2), rng(3)) } }
    ring(slab, 0.4, 0.62, 0.028, 0.046, IVORY, 18); rail(cabin, -1.4, 1.42, 1.4, 1.42); cabin.box(-1.5, -0.42, -1.5, 3, 0.22, 3, lit(COPPER, 0.7)); ring(cabin, 0.45, 0.65, 0.028, 0.046, FELT, 18)
    const chain = (o: Track, y: number) => o.path.forEach(([x, z], i) => { const [u, v] = o.path[(i + 1) % o.path.length]; for (const e of [-0.5, 0.5]) still.box(Math.min(x, u) + (v - z) * e - 0.06, y, Math.min(z, v) + (u - x) * e - 0.06, Math.abs(u - x) + 0.12, 0.1, Math.abs(v - z) + 0.12, lit(STEEL, 0.9)); still.box(x - 0.6, y - 0.08, z - 0.09, 1.2, 0.07, 0.18, lit(COPPER, 0.6)) })
    chain(belt, -0.55); chain(car, -0.62)
    const slabs = belt.cars.map(() => { const g = new THREE.Group(), leaf = new THREE.Group(); kit.add(slab, leaf); g.add(leaf); group.add(g); return { g, leaf } }), room = s.put(cabin, 0, 0)
    const foot = new Model(), arm = new Model(); foot.box(-0.2, 0, -0.17, 0.4, 0.5, 0.34, lit(SLATE, 1.1)); foot.box(-0.23, 0.5, -0.2, 0.46, 0.06, 0.4, BRASS); arm.tube([0, 0, 0], [0, 0.55, 0], 0.035, 0.03, 6, BRASS); arm.soft(0, 0.6, 0, 0.09, 0.09, 0.09, RED, rng(1))
    const levers = s.sites('lever').map(site => { const g = s.put(foot, site.x, site.y, site), a = new THREE.Group(); a.position.y = 0.52; kit.add(arm, a, site); g.add(a); return { site, g, a } })
    s.light(0, 1.2, 0, 7, '#ffe0a0'); const lamp = s.fires.at(-1)!

    // The shafts, each a straight rod after another with a gearbox at every corner, and lights that run along the ones that turn.
    const DEEP = -0.52, HIGH = 0.05, legs: { key: Shaft; x0: number; z0: number; x1: number; z1: number; y: number; long: number }[] = []
    const line = (key: Shaft, y: number, ...pts: [number, number][]) => pts.slice(1).forEach(([x1, z1], i) => { const [x0, z0] = pts[i]; legs.push({ key, x0, z0, x1, z1, y, long: Math.hypot(x1 - x0, z1 - z0) }); if (i) { still.box(x0 - 0.24, y - 0.05, z0 - 0.24, 0.48, 0.26, 0.48, lit(BRASS, 0.9)); still.box(x0 - 0.17, y + 0.21, z0 - 0.17, 0.34, 0.03, 0.34, lit(BRASS, 1.2)) } })
    line('west', HIGH, at('works', -1.5), at('table', 3.6)); line('west', DEEP, at('table', 3.6), at('table', 0.4))
    line('north', HIGH, at('works', 0, -1.5), at('crossing', 0, 3.6)); line('north', DEEP, at('crossing', 0, 3.6), at('crossing', 0, 0.4))
    line('east', HIGH, at('works', 1.5), at('ferry', -4.6), at('ferry', -4.6, -4.7), at('ferry', 4.6, -4.7), at('ferry', 4.6, -1), at('pinions', -3, -1), at('pinions', -3, -1.6))
    line('belt', HIGH, at('pinions', -2.6, -2), at('pinions', -1.6, -2), at('pinions', -1.6, 1), at('ferry', 3.6, 1)); line('belt', DEEP, at('ferry', 3.6, 1), at('ferry', 2, 1))
    line('shutter', HIGH, at('pinions', -3, -2.4), at('pinions', -3, -3), at('pinions', 1.2, -3), at('pinions', 1.2, 6.6))
    line('side', HIGH, at('crossing', 3.6), at('rails', -3.6)); line('side', DEEP, at('rails', -3.6), at('rails', -0.3))
    line('choir', HIGH, at('crossing', 0, -3.6), at('choir', 0, 4.6)); line('choir', DEEP, at('choir', 0, 4.6), at('choir', 0, 0.4))
    const rod = (long: number): Model => { const m = new Model(), n = Math.max(2, Math.round(long * 2.5)); m.tube([-long / 2, 0, 0], [long / 2, 0, 0], 0.1, 0.1, 8, lit(STEEL, 0.95)); for (let i = 0; i < n; i++) for (const q of [0, 3.1416]) { const a = i * 0.7 + q, x = ((i + 0.5) / n - 0.5) * long, p = (e: number, b: number): V3 => [x + (e * long) / n / 2, Math.cos(b) * 0.085, Math.sin(b) * 0.085]; m.tube(p(-1, a), p(1, a + 0.7), 0.045, 0.045, 4, lit(BRASS, 1.15)) } return m }
    for (const o of legs) {
      const g = new THREE.Group(), r = new THREE.Group(), x = Math.min(o.x0, o.x1), z = Math.min(o.z0, o.z1), ew = o.z0 === o.z1
      kit.add(rod(o.long), r); g.add(r); g.position.set((o.x0 + o.x1) / 2, o.y, (o.z0 + o.z1) / 2); if (!ew) g.rotation.y = Math.PI / 2; group.add(g); turns(r, 5, () => driven(t, o.key), 'x')
      if (o.y > 0) still.box(x - (ew ? 0 : 0.21), 0.004, z - (ew ? 0.21 : 0), ew ? o.long : 0.42, 0.012, ew ? 0.42 : o.long, INK)
    }
    // The one that lies across the crossing goes round with it.
    { const g = new THREE.Group(), r = new THREE.Group(); kit.add(rod(6.9), r); g.position.y = -0.32; g.add(r); discs[1].g.add(g); turns(r, 5, () => runs(t, 'crossing') && t.discs[1].going === null, 'x') }
    const sparks = legs.flatMap(o => { const n = Math.max(1, Math.round(o.long / 1.7)); return Array.from({ length: n }, (_, i) => ({ o, from: i / n })) }), running = s.many(lampOf(0.1, GLOW), sparks.length)
    running.castShadow = false

    // The great spring, coiled in its barrel.
    const [main] = s.sites('mainspring'), barrel = new Model(), strip = new Model()
    barrel.tube([0, 0, 0], [0, 0.16, 0], 1.46, 1.42, 28, lit(STEEL, 0.8)); ring(barrel, 1.2, 1.38, 0.1, 0.95, BRASS, 32); ring(barrel, 1.14, 1.44, 0.95, 1.03, lit(BRASS, 1.15), 32); for (let i = 0; i < 10; i++) { const a = (i / 10) * 6.2832; barrel.soft(Math.cos(a) * 1.29, 1.05, Math.sin(a) * 1.29, 0.07, 0.05, 0.07, lit(BRASS, 1.35), rng(2)) }
    barrel.tube([0, 0.16, 0], [0, 0.18, 0], 1.2, 1.2, 24, INK)
    for (let i = 0, n = 132; i < n; i++) { const p = (k: number, y: number, e = 0): V3 => { const a = (k / 24) * 6.2832, r = 0.22 + (k / n) * 0.9 + e; return [Math.cos(a) * r, y, Math.sin(a) * r] }, c = mix(lit(STEEL, 1.25), BRASS, i / n); strip.quad(p(i, 0.86, 0.05), p(i + 1, 0.86, 0.05), p(i + 1, 0.2, 0.05), p(i, 0.2, 0.05), c); strip.quad(p(i + 1, 0.86), p(i, 0.86), p(i, 0.2), p(i + 1, 0.2), lit(c, 0.7)); strip.quad(p(i + 1, 0.86, 0.05), p(i, 0.86, 0.05), p(i, 0.86), p(i + 1, 0.86), lit(c, 1.25)) }
    strip.tube([0, 0.16, 0], [0, 1.25, 0], 0.19, 0.17, 6, lit(BRASS, 1.1)); strip.box(-0.1, 1.25, -0.1, 0.2, 0.16, 0.2, STEEL)
    s.put(barrel, main.x, main.y, main); const spring = s.put(strip, main.x, main.y, main)
    for (const e of [-1.8, 1.8]) s.light(main.x + e, 1.9, main.y + 1.4, 15, '#ffdf9c')

    // A clutch has a dial on it, whose arrow points where the power goes.
    const dial = (o: Site, ways: number[], now: () => number) => {
      const m = new Model(), a = new Model()
      m.tube([0, 0, 0], [0, 0.1, 0], 0.42, 0.4, 14, STEEL); m.tube([0, 0.1, 0], [0, 0.62, 0], 0.24, 0.3, 12, lit(SLATE, 1.15)); m.tube([0, 0.62, 0], [0, 0.72, 0], 0.46, 0.46, 20, BRASS); m.tube([0, 0.72, 0], [0, 0.735, 0], 0.4, 0.4, 20, IVORY)
      for (const w of ways) { const u = Math.cos(w) * 0.32, v = -Math.sin(w) * 0.32; m.tube([u, 0.735, v], [u, 0.75, v], 0.05, 0.05, 8, INK) }
      a.quad([-0.16, 0.77, 0.05], [0.12, 0.77, 0.05], [0.12, 0.77, -0.05], [-0.16, 0.77, -0.05], RED); a.tri([0.12, 0.77, 0.15], [0.38, 0.77, 0], [0.12, 0.77, -0.15], RED); a.tube([0, 0.74, 0], [0, 0.84, 0], 0.07, 0.05, 8, BRASS); a.tube([-0.1, 0.8, 0], [-0.34, 1.12, 0], 0.035, 0.03, 6, BRASS); a.soft(-0.36, 1.15, 0, 0.09, 0.09, 0.09, RED, rng(1))
      s.put(m, o.x, o.y, o); const g = s.put(a, o.x, o.y, o); g.rotation.y = ways[now()]
      s.light(o.x, 1.4, o.y + 0.6, 8, '#ffe6b0')
      return { g, ways, now }
    }
    const dials = [dial(t.clutch, [Math.PI, Math.PI / 2, 0], () => t.main), dial(t.small, [Math.PI * 1.25, 0], () => t.second)]

    // Doors: those that listen, with a row of lamps for how quiet it has been, the shutter, and the deaf one.
    const doors = [...t.ears.map(e => ({ link: e.link, full: () => e.hush / QUIET })), { link: t.deaf.link, full: () => t.deaf.loud }], lamps = s.many(lampOf(0.08, [255, 255, 255]), doors.length * 5), up: number[] = doors.map(o => (o.link.open ? 0 : 1))
    const color = new THREE.Color(), LIT = new THREE.Color('#7af090'), LOUD = new THREE.Color('#ffa040'), OUT = new THREE.Color('#2a3038')
    lamps.castShadow = false; for (let i = 0; i < doors.length * 5; i++) lamps.setColorAt(i, OUT)
    for (const e of t.ears) { s.gate(e.link, listener()); s.light(e.link.x, 1.6, e.link.y + (e.link.ns ? 1 : 0.4), 9, '#c8ffd4', () => (e.link.open ? 0.7 : 0.25 + e.hush / QUIET / 2)) }
    s.gate(t.shutter, slats()); s.gate(t.deaf.link, deaf()); s.light(t.deaf.link.x, 1.6, t.deaf.link.y + 1.2, 9, '#ffc070')

    // Gears that squeak, the can, and the clock by the door upstairs.
    const box = new Model(), large = new Model(), small = new Model(); box.box(-0.42, 0, -0.3, 0.84, 0.3, 0.6, lit(SLATE, 1.1)); box.box(-0.45, 0.3, -0.33, 0.9, 0.05, 0.66, BRASS); upright(large, 0, 0, 0, 0.32, COPPER); upright(small, 0, 0, 0, 0.21, STEEL)
    const squeaky = t.oil.gears.map(o => { const g = s.put(box, o.site.x, o.site.y, o.site), p = new THREE.Group(), q = new THREE.Group(); p.position.set(-0.13, 0.68, 0); q.position.set(0.31, 0.5, 0.02); kit.add(large, p, o.site); kit.add(small, q, o.site); g.add(p, q); return { o, g, p, q } })
    const stool = new Model(), can = new Model(), tin = t.oil.can; stool.tube([0, 0, 0], [0, 0.5, 0], 0.3, 0.26, 10, STEEL); stool.tube([0, 0.5, 0], [0, 0.56, 0], 0.36, 0.36, 14, BRASS); stool.tube([0, 0.56, 0], [0, 0.575, 0], 0.31, 0.31, 14, FELT)
    can.tube([0, 0, 0], [0, 0.2, 0], 0.2, 0.2, 12, RED); can.tube([0, 0.2, 0], [0, 0.34, 0], 0.2, 0.05, 12, lit(RED, 1.1)); can.tube([0, 0.32, 0], [0.32, 0.56, 0], 0.035, 0.012, 6, BRASS); can.tube([-0.18, 0.08, 0], [-0.32, 0.16, 0], 0.025, 0.025, 5, BRASS); can.tube([-0.32, 0.16, 0], [-0.18, 0.26, 0], 0.025, 0.025, 5, BRASS)
    s.put(stool, tin.x, tin.y, tin); const oil = s.put(can, tin.x, tin.y, tin, 0.58); s.light(tin.x, 1.5, tin.y + 0.7, 10, '#ffd890', () => (t.oil.has ? 0.2 : 1))
    const loud = new Model(); loud.box(-0.06, 0, -0.06, 0.12, 0.7, 0.12, lit(WOOD, 0.7)); chalet(loud, 0, 0.66, -0.1, 1.7, WOOD); s.put(loud, t.clock.x, t.clock.y, t.clock); s.light(t.clock.x, 1.7, t.clock.y + 1, 10, '#ffd49a')
    // A bird to each of them, that comes out whenever it is one o'clock, which is often.
    const bird = new Model(), r = rng(5); bird.soft(0, 0, 0.04, 0.055, 0.06, 0.08, BRASS, r); bird.soft(0, 0.06, 0.11, 0.045, 0.045, 0.045, lit(BRASS, 1.2), r); bird.tri([-0.02, 0.06, 0.15], [0.02, 0.06, 0.15], [0, 0.05, 0.21], RED); bird.box(-0.006, -0.02, -0.12, 0.012, 0.012, 0.14, STEEL)
    const nests: Bird[] = [...nesting(s), [t.clock.x, 1.62, t.clock.y + 0.16, 0, 1.9]], birds = s.many(bird, nests.length)
    // What is laid into the floors, or lies on them.
    const band = (x: number, z: number, r0: number, r1: number, c: RGB, y = 0.012, n = 40, wide = 1) => { for (let i = 0; i < n; i++) { const p = (k: number, r: number): V3 => { const a = (k / n) * 6.2832; return [x + Math.cos(a) * r * wide, y, z + Math.sin(a) * r] }; still.quad(p(i + 1, r1), p(i, r1), p(i, r0), p(i + 1, r0), c) } }
    const lay = (x: number, z: number, long: number, wide: number, c: RGB, y = 0.012) => still.box(x - long / 2, 0.002, z - wide / 2, long, y, wide, c)
    { const [x, z] = at('porch', 0, 1); lay(x, z, 3.4, 1.7, lit(PLUM, 0.8)); lay(x, z, 3.1, 1.4, PLUM, 0.016); SHH.forEach((row, j) => [...row].forEach((o, i) => { if (o === '1') lay(x - 1.1 + i * 0.22, z - 0.44 + j * 0.22, 0.2, 0.2, IVORY, 0.022) })) }
    // A key to wind something up with, in the hall floor: there is another like it in the wrong place.
    { const [x, z] = at('vestibule', 0, 1.2); band(x, z, 2.35, 2.5, BRASS); band(x, z, 2.05, 2.12, BRASS); for (const e of [-0.62, 0.62]) band(x - 0.75, z + e, 0.26, 0.56, BRASS, 0.014, 24); lay(x + 0.35, z, 2.3, 0.26, BRASS, 0.014); lay(x + 1.35, z, 0.3, 1.1, BRASS, 0.014) }
    { const [x, z] = at('works'); band(x, z, 1.85, 2.0, BRASS); band(x, z, 2.0, 2.5, lit(SLATE, 0.62)); band(x, z, 2.5, 2.65, BRASS); for (let i = 0; i < 24; i++) { const a = (i / 24) * 6.2832; lay(x + Math.cos(a) * 2.25, z + Math.sin(a) * 2.25, 0.12, 0.12, BRASS, 0.02) } }
    // A rug as people make who have wool left over.
    { const [x, z] = at('spindles', 0, 2.2); [PLUM, IVORY, RUST, hex('#c49a4a'), FELT, IVORY, PLUM].forEach((c, i) => band(x, z, 1.75 - (i + 1) * 0.25, 1.75 - i * 0.25, c, 0.014, 32, 1.35)) }
    // The roll of a tune, which has two notes.
    { const [x, z] = at('drums', 0, 1.5); lay(x, z, 8.4, 1.9, lit(IVORY, 0.92)); for (const e of [-0.9, 0.9]) lay(x, z + e, 8.4, 0.06, RED, 0.02); for (const e of [-4.25, 4.25]) still.tube([x + e, 0.14, z - 1.05], [x + e, 0.14, z + 1.05], 0.14, 0.14, 10, lit(IVORY, 1.02)); for (let i = 0; i < 7; i++) { const u = x - 3.6 + i * 1.12; lay(u, z - 0.35, 0.24, 0.14, INK, 0.02); lay(u + 0.42, z + 0.25, 0.42, 0.14, INK, 0.02) } }
    // Somebody's plan of how it all goes together.
    { const [x, z] = at('pinions', -0.9, 3); lay(x, z, 2.5, 1.7, hex('#3a6ea8')); lay(x, z, 2.3, 1.5, hex('#4a82c0'), 0.016); for (const [u, v, r] of [[-0.55, 0.1, 0.45], [0.2, -0.25, 0.3], [0.72, 0.25, 0.32]]) { band(x + u, z + v, r - 0.05, r, IVORY, 0.024, 20); band(x + u, z + v, 0.04, 0.09, IVORY, 0.024, 10) } }
    // Oil gets everywhere, and shows all colors where the light falls on it.
    { const n = rng(31), oily = (x: number, z: number, r: number, c: RGB, y: number) => { const k = [...Array(14)].map(() => r * (0.72 + n() * 0.45)), p = (i: number): V3 => { const a = (i / 14) * 6.2832; return [x + Math.cos(a) * k[i % 14] * 1.35, y, z + Math.sin(a) * k[i % 14]] }; for (let i = 0; i < 14; i++) still.tri(p(i + 1), p(i), [x, y, z], c) }
      for (const [u, v, r] of [[-2.7, 2.3, 0.62], [2.7, 1.5, 0.8], [-3.4, -1.6, 0.5], [0.9, 3, 0.42], [-1.6, 2.9, 0.2], [3.9, 2.3, 0.22], [-2.3, -2.2, 0.16], [0.1, 1.2, 0.14]]) { const [x, z] = at('oilery', u, v); oily(x, z, r, hex('#23253a'), 0.01); if (r > 0.3) { oily(x - r * 0.35, z - r * 0.3, r * 0.42, hex('#54407e'), 0.012); oily(x - r * 0.38, z - r * 0.32, r * 0.26, hex('#2f7c8c'), 0.014); oily(x + r * 0.5, z + r * 0.2, r * 0.2, hex('#8a7a3a'), 0.013) } } }
    { const [x, z] = at('vault', 0, 0.6); band(x, z, 2.7, 3, BRASS); band(x, z, 0.5, 0.8, BRASS); band(x, z, 1.7, 1.85, COPPER); for (let i = 0; i < 8; i++) { const a = (i / 8) * 6.2832, c = Math.cos(a), q = Math.sin(a), p = (r: number, e: number): V3 => [x + c * r - q * e, 0.011, z + q * r + c * e]; still.quad(p(0.8, -0.07), p(0.8, 0.07), p(2.7, 0.07), p(2.7, -0.07), BRASS) } }
    { const [x, z] = at('basin'); band(x, z, 1.7, 1.95, hex('#5a9ab8')); band(x, z, 2.1, 2.2, IVORY); band(x, z, 2.35, 2.75, hex('#3f7ea0')) }
    // The clock by the bird's door has a face as large as the room. When its hand comes to one, it calls, and that is all it does.
    const [fx, fz] = at('regulator'), sweep = new Model(); band(fx, fz, 3.35, 3.55, BRASS, 0.012, 56); band(fx, fz, 2.5, 3.35, IVORY, 0.011, 56); band(fx, fz, 2.38, 2.5, BRASS, 0.012, 56)
    for (let i = 0; i < 60; i++) { const a = (i / 60) * 6.2832; if (i % 5) lay(fx + Math.sin(a) * 3.2, fz - Math.cos(a) * 3.2, 0.07, 0.07, INK, 0.02); else if (i !== 5) lay(fx + Math.sin(a) * 2.92, fz - Math.cos(a) * 2.92, 0.26, 0.26, INK, 0.02) }
    { const x = fx + Math.sin(0.5236) * 2.92, z = fz - Math.cos(0.5236) * 2.92; band(x, z, 0, 0.42, RED, 0.018, 20); lay(x + 0.02, z, 0.12, 0.5, IVORY, 0.026); lay(x - 0.07, z - 0.16, 0.12, 0.1, IVORY, 0.026); lay(x + 0.02, z + 0.24, 0.32, 0.08, IVORY, 0.026) }
    sweep.quad([-0.09, 0.034, 0.5], [0.09, 0.034, 0.5], [0.05, 0.034, -2.3], [-0.05, 0.034, -2.3], INK); sweep.tri([-0.2, 0.034, -2.2], [0.2, 0.034, -2.2], [0, 0.034, -2.95], RED); sweep.tube([0, 0, 0], [0, 0.05, 0], 0.24, 0.22, 16, BRASS); const hand = s.put(sweep, fx, fz)
    // A rug for whoever still isn't sure of the time.
    { const [x, z] = at('clocks', 0, -0.4); band(x, z, 1.72, 1.95, IVORY, 0.016); band(x, z, 0, 1.72, RED, 0.014); band(x, z, 1.4, 1.5, IVORY, 0.018); lay(x + 0.05, z, 0.34, 1.7, IVORY, 0.018); lay(x - 0.24, z - 0.62, 0.36, 0.3, IVORY, 0.018); lay(x + 0.05, z + 0.78, 1.1, 0.26, IVORY, 0.018) }
    // Moldings along the walls at the sides, but for the one that isn't a wall, and boards where the bird lives.
    const high = new Map(s.walls.map(q => [q.j * w + q.i, q.up])), tallest = (k: number) => high.get(k) ?? 0
    for (const o of d.rooms) if (!homely(o) && o.role !== 'boss') for (const [i, x] of [[o.x0 - 1, o.x0], [o.x1 + 1, o.x1 + 0.94]]) if (d.secret.k % w !== i) for (let j = o.y0; j <= o.y1; j++) for (const [y, tall] of [[0.76, 0.07], [2.02, 0.09]]) if (y + tall <= tallest(j * w + i)) still.box(x, y, j, 0.06, tall, 1, y > 1 ? lit(BRASS, 0.85) : BRASS)
    for (const o of d.rooms) if (homely(o)) for (let j = o.y0; j <= o.y1; j++) for (const [i, x] of [[o.x0 - 1, o.x0], [o.x1 + 1, o.x1 + 0.95]]) if (tallest(j * w + i) > 2.1) { for (let n = 0; n < 4; n++) still.box(x, 0, j + n * 0.25 + 0.005, 0.05, 2.02, 0.24, lit(LINDEN, 0.8 + ((j * 3 + n) % 4) * 0.05)); still.box(x - 0.02, 2.02, j, 0.09, 0.14, 1, RED); still.box(x - 0.02, 0.74, j, 0.09, 0.07, 1, lit(WOOD, 0.8)) }
    // The cloth on her floor, for whenever it is lunchtime.
    { const o = named('nest'), m = new Model(); for (let j = 0; j < 7; j++) for (let i = 0; i < 9; i++) m.box(o.x - 4.5 + i, 0.005, o.y - 2.6 + j, 1, 0.018, 1, i % 2 && j % 2 ? RED : i % 2 || j % 2 ? hex('#e88f80') : IVORY); for (const e of [-4.62, 4.5]) m.box(o.x + e, 0.004, o.y - 2.7, 0.12, 0.024, 7.2, RED); for (const e of [-2.72, 4.4]) m.box(o.x - 4.62, 0.004, o.y + e, 9.24, 0.024, 0.12, RED); kit.add(m) }
    // Rooms without anything of their own to see by.
    for (const [n, c] of [['porch', '#ffe8c0'], ['vestibule', '#ffe8c0'], ['slippers', '#d8ffe0'], ['stores', '#ffe0b0'], ['spindles', '#fff0d8'], ['pinions', '#ffe6b8'], ['drums', '#ffe0b0'], ['oilery', '#ffd8a0'], ['vault', '#ffe8c0'], ['stillroom', '#d8f0e0'], ['regulator', '#ffd49a'], ['clocks', '#ffe2a8'], ['nest', '#ffe2a8']] as const) for (const e of [-2.6, 2.6]) { const [x, z] = at(n, e); s.light(x, 1.9, z + 0.6, 9, c) }
    kit.add(still)

    const mat = new THREE.Matrix4(), pos = new THREE.Vector3(), q = new THREE.Quaternion(), big = new THREE.Vector3(), power = new Map<Shaft, number>(legs.map(o => [o.key, driven(t, o.key) ? 1 : 0]))
    const set = (all: THREE.InstancedMesh, i: number, x: number, y: number, z: number, k: number) => all.setMatrixAt(i, mat.compose(pos.set(x, y, z), q, big.setScalar(Math.max(0.001, k))))
    return {
      frame(sim, clock, dt) {
        const ease = (k: number) => 1 - Math.exp(-dt * k), p = sim.player
        for (const o of spin) { o.now += ((o.on() ? 1 : 0) - o.now) * ease(3); if (o.now > 0.002) o.o.rotation[o.axis] += o.by * o.now * dt }
        for (const { o, g } of discs) g.rotation.y = -angleOf(o) * (Math.PI / 2)
        for (const h of hands) { if (h.hub) { const a = angleOf(h.o) * (Math.PI / 2), { u, v } = h.o.hub!; h.g.position.set(h.o.x + u * Math.cos(a) - v * Math.sin(a), 0, h.o.y + u * Math.sin(a) + v * Math.cos(a)) } if (h.o.going !== null) h.turn.rotation.y += 5 * dt }
        for (const b of bars) { b.now += ((b.open() ? 1 : 0) - b.now) * ease(9); b.o.position.y = -0.62 * b.now; b.o.visible = b.now < 0.97 }
        // Without power the slabs of the belt hang down on their hinges.
        slabs.forEach(({ g, leaf }, n) => { const [x, z] = carAt(belt, n), k = 1 - belt.up; g.position.set(x, 0, z); leaf.rotation.x = k * 1.35; leaf.position.y = -k * 1.5 })
        const [cx, cz] = carAt(car, 0), shake = squeaks(t, 'car') ? Math.sin(clock * 34) * 0.008 : 0
        room.position.set(cx, shake, cz); lamp.at.set(cx, 1.3, cz + 0.6)
        for (const { site, g, a } of levers) { if (site === car.lever) g.position.set(cx + 1, shake, cz + 1); a.rotation.z += ((car.to !== null ? -0.6 : 0.4) - a.rotation.z) * ease(10) }
        // Little lights along whatever turns.
        for (const [key, k] of power) power.set(key, k + ((driven(t, key) ? 1 : 0) - k) * ease(4))
        sparks.forEach(({ o, from }, i) => { const k = (from + (clock * 1.6) / o.long) % 1; set(running, i, o.x0 + (o.x1 - o.x0) * k, o.y + 0.12, o.z0 + (o.z1 - o.z0) * k, power.get(o.key)! * Math.min(1, k * o.long * 2, (1 - k) * o.long * 2)) })
        running.instanceMatrix.needsUpdate = true
        spring.rotation.y -= dt * 0.12; hand.rotation.y = -(sim.time / CALLS + 1 / 12) * 6.2832
        for (const o of dials) { let off = (o.ways[o.now()] - o.g.rotation.y) % 6.2832; if (off > Math.PI) off -= 6.2832; if (off < -Math.PI) off += 6.2832; o.g.rotation.y += off * ease(9) }
        doors.forEach(({ link: l, full }, n) => { const f = full(); up[n] = Math.max(0, Math.min(1, up[n] + (l.open ? -dt : dt) / 1.2)); for (let i = 0; i < 5; i++) { const e = (i - 2) * 0.32; set(lamps, n * 5 + i, l.x + (l.ns ? e : 0), 2.06 - (1 - up[n]) * 2.2, l.y + (l.ns ? 0 : e), up[n]); lamps.setColorAt(n * 5 + i, color.copy(f * 5 > i + 0.5 ? (n === doors.length - 1 ? LOUD : LIT) : OUT)) } })
        lamps.instanceMatrix.needsUpdate = true; lamps.instanceColor!.needsUpdate = true
        for (const { o, g, p: a, q: b } of squeaky) { const bad = squeaks(t, o.name); if (runs(t, o.name)) { a.rotation.z += dt * 2; b.rotation.z -= dt * 3.05 } g.rotation.z = bad ? Math.sin(clock * 41) * 0.022 : 0; g.position.y = bad ? Math.abs(Math.sin(clock * 27)) * 0.025 : 0 }
        oil.visible = !t.oil.has; oil.rotation.y = Math.sin(clock * 0.8) * 0.5
        const now = calling(sim.time), part = sim.time % 1
        nests.forEach(([x, y, z, late, k], i) => { const on = now && Math.abs(x - p.x) + Math.abs(z - p.y) < 30 ? Math.sin(Math.min(1, Math.max(0, part * 1.25 - late * 0.25)) * Math.PI) : 0; set(birds, i, x, y, z - 0.1 + on * 0.2 * k, on > 0.02 ? k : 0) })
        birds.instanceMatrix.needsUpdate = true
      },
    }
  },
}
