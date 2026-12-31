import * as THREE from 'three'
import { Model } from '../../../../art/models.ts'
import { hex, lit, mix } from '../../../../art/pixels.ts'
import { night, type Ray, sunOf } from '../../../../world/dungeons/keeps/citadel.ts'
import { roomAt } from '../../../../world/dungeons/deep.ts'
import { hash2, rng } from '../../../../world/rng.ts'
import { shaft } from '../../inside.ts'
import { candles } from '../crypt.ts'
import { ring, type Style } from '../frame.ts'

// The Dawn Citadel: cream stone and gold, tall mirrors on turning feet, and one long line of morning that goes from room to room as
// far as somebody has brought it. Where the night watch lives there is none of it, and every candle has been put out.

const CREAM = hex('#ead9b6'), GOLD = hex('#eab43c'), STONE = hex('#cdb68c'), RED = hex('#b83a30'), DARK = hex('#4a3a34'), SILVER = hex('#9cc0e4'), NIGHT = hex('#2c3470'), STRAW = hex('#e0b85a'), LEAF = hex('#5a9a4a'), MOON = hex('#f4f0d8'), OAK = hex('#7a5238')

/** A mirror as tall as a person, on a foot that turns. Its face looks south. */
function mirror(k: number): Model {
  const m = new Model()
  m.box(-0.42 * k, 0.3 * k, -0.045, 0.84 * k, 1.25 * k, 0.09, GOLD); m.box(-0.35 * k, 0.37 * k, -0.06, 0.7 * k, 1.11 * k, 0.12, SILVER)
  for (const s of [-1, 1]) for (let i = 0; i < 3; i++) for (let j = 0; j < 3; j++) m.box((-0.24 + i * 0.16 + j * 0.05) * k, (0.6 + i * 0.16 + j * 0.13) * k, s > 0 ? 0.061 : -0.069, 0.05 * k, 0.13 * k, 0.008, [255, 255, 255])
  // A small sun on top.
  m.tube([0, 1.68 * k, -0.04], [0, 1.68 * k, 0.04], 0.15 * k, 0.15 * k, 12, lit(GOLD, 1.15)); for (let i = 0; i < 9; i++) { const a = (i / 9) * 6.283, u = Math.cos(a), v = Math.sin(a); m.tri([(u * 0.16 - v * 0.04) * k, (1.68 + v * 0.16 + u * 0.04) * k, 0], [(u * 0.16 + v * 0.04) * k, (1.68 + v * 0.16 - u * 0.04) * k, 0], [u * 0.28 * k, (1.68 + v * 0.28) * k, 0], GOLD) }
  m.tube([0, 0.12, 0], [0, 0.32 * k, 0], 0.07 * k, 0.05 * k, 8, lit(GOLD, 0.8))
  return m
}
const foot = (k: number): Model => { const m = new Model(); m.tube([0, 0, 0], [0, 0.08, 0], 0.46 * k, 0.44 * k, 14, lit(STONE, 0.8)); m.tube([0, 0.08, 0], [0, 0.14, 0], 0.34 * k, 0.32 * k, 14, STONE); return m }

/** A door of gold with the sun on it, which is asleep. */
function sunDoor(): Model {
  const m = new Model()
  m.box(0, 0, -0.1, 3, 1.95, 0.2, lit(CREAM, 0.86)); m.box(0, 1.85, -0.13, 3, 0.14, 0.26, GOLD)
  for (const s of [-1, 1]) {
    const z = (k: number) => (s > 0 ? 0.1 + k : -0.1 - k)
    m.tube([1.5, 0.95, z(0)], [1.5, 0.95, z(0.06)], 0.55, 0.55, 20, lit(GOLD, 0.85))
    for (let i = 0; i < 16; i++) { const a = (i / 16) * 6.283, u = Math.cos(a), v = Math.sin(a), far = i % 2 ? 0.78 : 1.05; for (const [p, q] of [[0.05, -0.05], [-0.05, 0.05]]) m.tri([1.5 + u * 0.56 - v * p, 0.95 + v * 0.56 + u * p, z(0.03)], [1.5 + u * 0.56 - v * q, 0.95 + v * 0.56 + u * q, z(0.03)], [1.5 + u * far, 0.95 + v * far * 0.85, z(0.03)], GOLD) }
    for (const e of [-1, 1]) m.box(1.5 + e * 0.2 - 0.09, 1.0, s > 0 ? z(0.06) : z(0.075), 0.18, 0.03, 0.015, DARK)
    m.box(1.4, 0.74, s > 0 ? z(0.06) : z(0.075), 0.2, 0.03, 0.015, DARK)
  }
  return m
}
/** A star with five points, cut out of something that shines. */
function star(m: Model, x: number, y: number, z: number, r: number) {
  for (let i = 0; i < 5; i++) { const a = (i / 5) * 6.283 + 1.571, p = (b: number, q: number): [number, number, number] => [x + Math.cos(b) * q, y + Math.sin(b) * q, z]; m.tri(p(a - 0.628, r * 0.42), p(a + 0.628, r * 0.42), p(a, r), MOON, 'glow'); m.tri([x, y, z], p(a - 0.628, r * 0.42), p(a + 0.628, r * 0.42), MOON, 'glow') }
}
function saint(m: Model, x: number, z: number, v: number) {
  const r = rng(Math.floor(v * 999)), c = lit(CREAM, 1.05)
  m.box(x - 0.4, 0, z - 0.4, 0.8, 0.5, 0.8, STONE, 'brick'); m.box(x - 0.46, 0.5, z - 0.46, 0.92, 0.08, 0.92, GOLD)
  m.tube([x, 0.58, z], [x, 1.35, z], 0.27, 0.17, 9, c); m.soft(x, 1.55, z, 0.16, 0.18, 0.16, lit(c, 1.06), r)
  // Every one of them is a rooster.
  m.tri([x - 0.05, 1.7, z], [x + 0.05, 1.7, z], [x - 0.08, 1.9, z], RED); m.tri([x, 1.7, z], [x + 0.1, 1.7, z], [x + 0.05, 1.93, z], RED); m.tube([x, 1.53, z + 0.14], [x, 1.5, z + 0.28], 0.05, 0.005, 5, GOLD)
  for (const s of [-1, 1]) m.soft(x + s * 0.24, 1.08, z, 0.08, 0.25, 0.17, lit(c, 0.94), r)
}

export const citadel: Style = {
  mood: { light: [255, 236, 200], sky: [220, 200, 190], bright: 0.66, fog: [48, 34, 30], haze: 0.05, mote: [255, 226, 150], moteFall: -0.08, motes: 0.8 },
  lantern: ['#ffe8c0', 8, 9],
  // The night watch has it dark, and likes it so.
  other: {
    mood: { light: [126, 142, 226], sky: [84, 92, 172], bright: 0.4, fog: [14, 14, 38], haze: 0.08, mote: [214, 224, 255], moteFall: 0.04, motes: 0.9 },
    at: (d, x, y) => Math.max(0, ...d.rooms.filter(night).map(o => Math.min(1, 1 - Math.max(o.x0 - x, x - o.x1 - 1, o.y0 - y, y - o.y1 - 1, 0) / 3))),
  },
  floor(p, kind) {
    const base = kind % 2 ? hex('#cbb083') : hex('#e2cfa4')
    p.rect(0, 0, 16, 16, (x, y) => {
      if (x === 0 || y === 0) return lit(base, 0.76)
      if (x === 1 || y === 1) return lit(base, 1.08)
      return hash2(x, y, kind) > 0.93 ? lit(base, 0.93) : base
    })
    if (kind > 9) p.poly([[8, 2], [14, 8], [8, 14], [2, 8]], (x, y) => { const q = Math.abs(x - 7.5) + Math.abs(y - 7.5); return q > 4.6 ? lit(GOLD, 0.8) : q < 2 ? GOLD : lit(base, 1.1) })
  },
  lay: (_, i, j) => (hash2(i, j, 5) > 0.95 ? 10 + ((i + j) % 2) : ((i + j) % 2) + 2 * Math.floor(hash2(i, j, 21) * 5)),
  wall: { side: CREAM, cap: hex('#fbf1da'), foot: lit(GOLD, 0.75) },
  front(m, x, z, nth, _, s) {
    const at = nth % 6
    if (night(roomAt(s.d, x + 0.5, z + 0.5))) {
      // Blue cloth with a moon on it, and stars that somebody has cut out and hung up.
      if (at === 0 || at === 3) { m.box(x + 0.1, 0.35, z, 0.8, 1.6, 0.05, NIGHT); m.box(x + 0.1, 0.35, z + 0.04, 0.8, 0.08, 0.02, MOON); m.tube([x + 0.5, 1.2, z + 0.05], [x + 0.5, 1.2, z + 0.08], 0.22, 0.22, 14, MOON); m.tube([x + 0.6, 1.27, z + 0.08], [x + 0.6, 1.27, z + 0.1], 0.19, 0.19, 14, NIGHT) }
      else for (let i = 0; i < 2; i++) { const u = x + 0.25 + i * 0.5, y = 1.15 + hash2(x * 2 + i, z, 6) * 0.65; m.box(u - 0.006, y, z + 0.12, 0.012, 2 - y, 0.012, DARK); star(m, u, y, z + 0.13, 0.1) }
      return
    }
    // Tall windows with nothing behind them yet but red cloth, and half columns.
    if (at === 0 || at === 3) { m.box(x + 0.12, 0, z, 0.24, 1.95, 0.16, lit(CREAM, 1.08)); m.box(x + 0.05, 1.86, z, 0.38, 0.13, 0.22, GOLD) }
    else if (at === 5) { m.box(x + 0.1, 0.6, z, 0.8, 1.35, 0.05, GOLD); m.box(x + 0.17, 0.67, z + 0.03, 0.66, 1.2, 0.04, mix(RED, [255, 200, 120], 0.15)); m.tube([x + 0.5, 1.25, z + 0.06], [x + 0.5, 1.25, z + 0.09], 0.2, 0.2, 12, lit(GOLD, 1.1)) }
    else if (at === 2 && nth % 12 === 2) { m.box(x + 0.42, 0.9, z, 0.16, 0.3, 0.14, GOLD); s.fire(x + 0.5, 1.15, z + 0.2, 0.3, 7) }
  },
  stand(m, what, x, z, v, r, s) {
    if (what === 'saint') { saint(m, x, z, v); return }
    if (what === 'pew') { m.box(x - 0.42, 0.25, z - 0.18, 0.84, 0.08, 0.4, OAK); m.box(x - 0.42, 0.3, z - 0.24, 0.84, 0.5, 0.07, lit(OAK, 1.1)); for (const k of [-1, 1]) m.box(x + k * 0.4 - 0.04, 0, z - 0.24, 0.08, 0.6, 0.46, lit(OAK, 0.85)); return }
    const w = (u: number, y: number, v: number): [number, number, number] => [x + u, y, z + v]
    if (what === 'sunflowers') {
      // In a trough, and all of them looking the same way, towards the court.
      m.box(x - 0.42, 0, z - 0.24, 0.84, 0.32, 0.48, OAK); m.box(x - 0.36, 0.3, z - 0.18, 0.72, 0.04, 0.36, DARK)
      for (let i = 0; i < 4; i++) {
        const u = -0.3 + i * 0.2, q = (i % 2) * 0.16 - 0.08, h = 0.85 + r() * 0.5
        m.tube(w(u, 0.32, q), w(u, h, q + 0.04), 0.022, 0.018, 5, LEAF); m.soft(x + u + 0.07, 0.55 + r() * 0.2, z + q, 0.09, 0.03, 0.05, LEAF, r)
        for (let k = 0; k < 9; k++) { const a = (k / 9) * 6.283; m.soft(x + u + Math.cos(a) * 0.11, h + Math.sin(a) * 0.11, z + q + 0.05, 0.045, 0.045, 0.018, hex('#ffc93a'), r) }
        m.tube(w(u, h, q + 0.04), w(u, h, q + 0.09), 0.075, 0.065, 8, OAK)
      }
      return
    }
    if (what === 'perch') {
      // Somebody who practises for tomorrow, on a pole.
      m.box(x - 0.45, 0, z - 0.05, 0.08, 0.8, 0.1, OAK); m.box(x + 0.37, 0, z - 0.05, 0.08, 0.8, 0.1, OAK); m.tube(w(-0.5, 0.78, 0), w(0.5, 0.78, 0), 0.04, 0.04, 6, lit(OAK, 1.15))
      const c = v > 0.5 ? hex('#fff4e0') : hex('#d8894a')
      m.soft(x, 1.0, z, 0.17, 0.2, 0.21, c, r); m.soft(x, 1.24, z + 0.1, 0.1, 0.12, 0.1, lit(c, 1.05), r); m.tri(w(-0.03, 1.33, 0.1), w(0.03, 1.33, 0.1), w(0, 1.44, 0.06), RED); m.tube(w(0, 1.24, 0.19), w(0, 1.22, 0.28), 0.03, 0.004, 5, GOLD); m.soft(x, 1.14, z - 0.2, 0.07, 0.16, 0.08, lit(c, 0.85), r)
      for (const s of [-1, 1]) m.box(x + s * 0.075 - 0.012, 1.26, z + 0.175, 0.024, 0.03, 0.02, DARK)
      return
    }
    if (what === 'song') {
      // Its song has one line, and one word.
      m.tube(w(0, 0, 0), w(0, 0.85, 0), 0.03, 0.03, 6, GOLD); for (let i = 0; i < 3; i++) { const a = i * 2.09; m.tube(w(0, 0.12, 0), w(Math.cos(a) * 0.24, 0, Math.sin(a) * 0.24), 0.025, 0.02, 5, GOLD) }
      m.quad(w(-0.27, 0.82, 0.12), w(0.27, 0.82, 0.12), w(0.27, 1.16, -0.04), w(-0.27, 1.16, -0.04), hex('#fff6e0')); m.quad(w(-0.27, 1.16, -0.05), w(0.27, 1.16, -0.05), w(0.27, 0.82, 0.11), w(-0.27, 0.82, 0.11), OAK)
      for (const q of [0.25, 0.5, 0.75]) m.quad(w(-0.22, 0.815 + q * 0.34, 0.125 - q * 0.16), w(0.22, 0.815 + q * 0.34, 0.125 - q * 0.16), w(0.22, 0.835 + q * 0.34, 0.115 - q * 0.16), w(-0.22, 0.835 + q * 0.34, 0.115 - q * 0.16), DARK)
      return
    }
    if (what === 'bunk') {
      // The guard is up and about, of course. It is well past four in the morning.
      for (const y of [0.22, 1.0]) { m.box(x - 0.44, y, z - 0.46, 0.88, 0.08, 0.92, OAK); m.box(x - 0.4, y + 0.08, z - 0.42, 0.8, 0.1, 0.84, hex('#f6ecd4')); m.box(x - 0.41, y + 0.1, z - 0.1, 0.82, 0.11, 0.54, y > 0.5 ? RED : lit(GOLD, 0.95)); m.soft(x, y + 0.22, z - 0.29, 0.24, 0.07, 0.12, [255, 255, 255], r) }
      for (const [u, q] of [[-0.44, -0.46], [0.37, -0.46], [-0.44, 0.39], [0.37, 0.39]]) m.box(x + u, 0, z + q, 0.07, 1.35, 0.07, lit(OAK, 0.8))
      return
    }
    if (what === 'boots' || what === 'slippers') {
      const c = what === 'boots' ? DARK : hex('#ff9ab8')
      for (const s of [-1, 1]) { m.soft(x + s * 0.13, 0.07, z + 0.06, 0.09, 0.08, 0.17, c, r); if (what === 'boots') m.tube(w(s * 0.13, 0.06, -0.05), w(s * 0.13, 0.42, -0.06), 0.085, 0.1, 8, c); else m.soft(x + s * 0.13, 0.15, z + 0.16, 0.045, 0.045, 0.045, [255, 255, 255], r) }
      return
    }
    if (what === 'breakfast') {
      // A boiled egg, by order; and nobody at this table cares to look at it.
      m.box(x - 0.45, 0.58, z - 0.36, 0.9, 0.07, 0.72, hex('#fff6e6')); m.box(x - 0.46, 0.44, z + 0.35, 0.92, 0.16, 0.015, hex('#fff6e6')); for (const [u, q] of [[-0.38, -0.3], [0.32, -0.3], [-0.38, 0.24], [0.32, 0.24]]) m.box(x + u, 0, z + q, 0.07, 0.58, 0.07, OAK)
      m.tube(w(-0.18, 0.65, 0.06), w(-0.18, 0.76, 0.06), 0.05, 0.075, 8, GOLD); m.soft(x - 0.18, 0.82, z + 0.06, 0.07, 0.09, 0.07, hex('#ffeedd'), r); m.tube(w(0.18, 0.65, 0), w(0.18, 0.68, 0), 0.16, 0.18, 12, hex('#a8c8e8')); m.soft(x + 0.18, 0.72, z, 0.12, 0.05, 0.08, hex('#d89a5a'), r); m.tube(w(0.0, 0.65, -0.2), w(0, 0.86, -0.2), 0.08, 0.06, 8, RED)
      return
    }
    if (what === 'sundial') {
      m.tube(w(0, 0, 0), w(0, 0.6, 0), 0.26, 0.17, 10, STONE); m.tube(w(0, 0.6, 0), w(0, 0.68, 0), 0.4, 0.42, 16, lit(CREAM, 1.05)); m.tri(w(-0.02, 0.68, 0.22), w(-0.02, 0.68, -0.2), w(-0.02, 1.02, -0.2), GOLD); m.tri(w(0.02, 0.68, 0.22), w(0.02, 1.02, -0.2), w(0.02, 0.68, -0.2), GOLD)
      for (let i = 0; i < 9; i++) { const a = Math.PI * (i / 8); m.box(x + Math.cos(a) * 0.33 - 0.02, 0.68, z - 0.1 + Math.sin(a) * 0.33, 0.04, 0.012, 0.05, DARK) }
      return
    }
    if (what === 'bell') {
      for (const s of [-1, 1]) m.box(x + s * 0.44 - 0.05, 0, z - 0.05, 0.1, 1.75, 0.1, OAK); m.box(x - 0.52, 1.7, z - 0.07, 1.04, 0.13, 0.14, lit(OAK, 1.1))
      const rings = [[0.62, 0.36], [0.68, 0.34], [0.95, 0.25], [1.3, 0.2], [1.5, 0.12], [1.56, 0.03]]
      for (let i = 0; i < 5; i++) m.tube(w(0, rings[i][0], 0), w(0, rings[i + 1][0], 0), rings[i][1], rings[i + 1][1], 14, lit(GOLD, 0.9 + i * 0.06)); m.soft(x, 0.6, z, 0.08, 0.08, 0.08, DARK, r); m.tube(w(0, 1.5, 0), w(0, 1.72, 0), 0.04, 0.04, 6, DARK)
      return
    }
    if (what === 'nest') {
      for (let i = 0; i < 22; i++) { const a = r() * 6.283, b = a + 0.7 + r() * 0.5, y = 0.06 + r() * 0.2, q = 0.3 + y * 0.45; m.tube(w(Math.cos(a) * q, y, Math.sin(a) * q), w(Math.cos(b) * q, y + 0.03, Math.sin(b) * q), 0.045, 0.03, 4, lit(STRAW, 0.8 + r() * 0.4)) }
      m.tube(w(0, 0.02, 0), w(0, 0.12, 0), 0.32, 0.3, 10, lit(STRAW, 0.8)); for (let i = 0; i < 3; i++) m.soft(x - 0.12 + i * 0.12, 0.2, z + (i % 2) * 0.12 - 0.05, 0.075, 0.1, 0.075, v > 0.8 && i === 1 ? GOLD : hex('#fff2e2'), r)
      return
    }
    if (what === 'bed') {
      // Hers. It has been made, for it is night, and she is at work.
      m.box(x - 0.48, 0.2, z - 0.48, 0.96, 0.16, 0.96, OAK); m.box(x - 0.44, 0.36, z - 0.44, 0.88, 0.14, 0.88, hex('#dfe4ff')); m.box(x - 0.46, 0.4, z - 0.12, 0.92, 0.15, 0.6, NIGHT); m.soft(x, 0.55, z - 0.29, 0.3, 0.09, 0.13, [255, 255, 255], r); m.box(x - 0.48, 0.2, z - 0.5, 0.96, 0.95, 0.07, lit(OAK, 1.1))
      m.tube(w(0, 0.86, -0.43), w(0, 0.86, -0.41), 0.17, 0.17, 12, MOON)
      return
    }
    if (what === 'snuffers') {
      // Her others, for best and for windows.
      m.box(x - 0.45, 0, z - 0.2, 0.9, 0.12, 0.3, OAK); m.box(x - 0.45, 1.0, z - 0.2, 0.9, 0.08, 0.1, OAK)
      for (let i = 0; i < 3; i++) { const u = -0.28 + i * 0.28; m.tube(w(u, 0.1, 0), w(u, 1.5 + i * 0.12, -0.12), 0.025, 0.025, 5, lit(OAK, 0.8)); m.tube(w(u, 1.42 + i * 0.12, -0.12), w(u, 1.68 + i * 0.12, -0.12), 0.11, 0.02, 8, GOLD) }
      return
    }
    if (what === 'snuffed') {
      // The same stand of candles, and not one alight.
      m.tube([x, 0, z], [x, 0.06, z], 0.2, 0.17, 8, lit(DARK, 0.9)); m.tube([x, 0.06, z], [x, 0.7, z], 0.035, 0.035, 6, DARK); m.tube([x, 0.7, z], [x, 0.76, z], 0.3, 0.34, 10, lit(DARK, 1.2))
      for (const [u, w] of [[0, 0], [-0.2, 0.05], [0.2, 0.04], [0.06, 0.2]]) { const t = 0.12 + r() * 0.2; m.tube([x + u, 0.76, z + w], [x + u, 0.76 + t, z + w], 0.05, 0.045, 6, hex('#cfc4d8')); m.box(x + u - 0.01, 0.76 + t, z + w - 0.01, 0.02, 0.06, 0.02, hex('#20182a')) }
      return
    }
    candles(m, x, z, r, s, GOLD)
  },
  hole: { side: STONE, floor: hex('#2a1c18') },
  fountain: { stone: lit(CREAM, 0.98), water: '#ffe6a0' },
  fit(s) {
    const t = sunOf(s.d), { kit } = s, up = 1.02
    const lean = (n: number) => (n ? Math.PI / 4 : -Math.PI / 4)
    const mirrors = t.mirrors.map(m => { s.put(foot(1), m.site.x, m.site.y, m.site); const g = s.put(mirror(1), m.site.x, m.site.y, m.site); g.rotation.y = lean(m.lean) + Math.PI / 2; return { m, g } })
    const great = s.put(mirror(1.5), t.great.x, t.great.y, t.great.site!); s.put(foot(1.6), t.great.x, t.great.y, t.great.site!)
    const facing = () => Math.atan2(t.great.dx, t.great.dy)
    great.rotation.y = facing()
    // What comes down from above into the court.
    for (const [w, k] of [[0.95, 0.34], [0.5, 0.5]] as const) for (const a of [0, 1.05, 2.1]) kit.group.add(kit.soft(shaft([[t.great.x - Math.cos(a) * w * 0.5, up, t.great.y - Math.sin(a) * w * 0.5], [t.great.x + Math.cos(a) * w * 0.5, up, t.great.y + Math.sin(a) * w * 0.5]], [[t.great.x - Math.cos(a) * w - 1.2, 7, t.great.y - Math.sin(a) * w - 1.5], [t.great.x + Math.cos(a) * w - 1.2, 7, t.great.y + Math.sin(a) * w - 1.5]], '#ffe2a0'), k))
    s.light(t.great.x, 1.9, t.great.y + 0.8, 26, '#ffdf98')
    const halo = ring(kit, '#ffe09a'); halo.position.set(t.great.x, 0.03, t.great.y); halo.scale.setScalar(1.5); kit.group.add(halo)
    // The slit in the choir's wall.
    const slit = new Model(); slit.box(t.slit.x - 0.56, 0.5, t.slit.y - 0.3, 0.08, 1.1, 0.6, [255, 240, 190], 'glow'); kit.add(slit)
    for (const o of t.doors) { s.gate(o.link, sunDoor()); s.light(o.link.x, 1.3, o.link.y + 0.7, 14, '#ffd880', () => (o.link.open ? 0.35 : o.lit ? 1.3 : 0.12)) }
    // A mirror shines while there is light on it.
    const glare = t.mirrors.map(m => { const h = kit.soft(shaft([[-0.36, up, 0], [0.36, up, 0]], [[-0.8, up + 1.3, 0], [0.8, up + 1.3, 0]], '#ffe6a8'), 0); h.position.set(m.site.x, 0, m.site.y); kit.group.add(h); return h })
    // The rug of the night watch, with the stars on it as they stand at midnight.
    for (const o of s.d.rooms.filter(q => q.role === 'lodger')) {
      const rug = new Model(), n = rng(12)
      rug.box(o.x - 4.6, 0.005, o.y - 2.6, 9.2, 0.02, 6.4, NIGHT); rug.box(o.x - 4.4, 0.012, o.y - 2.4, 8.8, 0.02, 6, lit(NIGHT, 0.82)); rug.tube([o.x, 0.03, o.y + 0.6], [o.x, 0.04, o.y + 0.6], 1.3, 1.3, 24, MOON); rug.tube([o.x + 0.5, 0.035, o.y + 0.3], [o.x + 0.5, 0.048, o.y + 0.3], 1.12, 1.12, 24, lit(NIGHT, 0.82))
      for (let i = 0; i < 40; i++) { const u = o.x + (n() - 0.5) * 8.4, v = o.y + 0.6 + (n() - 0.5) * 5.6, q = 0.03 + n() * 0.06; if (Math.hypot(u - o.x, v - o.y - 0.6) > 1.6) rug.box(u, 0.03, v, q, 0.012, q, MOON, 'glow') }
      kit.add(rug)
      for (const k of [-1, 1]) s.light(o.x + k * 4, 1.9, o.y - 1, 10, '#8a9cff')
    }
    // The light itself: three sheets to a stretch, so many stretches at most, and a spot of it on each mirror.
    const color = new THREE.Color('#ffd98a')
    const sheet = (h: number, flat: boolean) => { const g = new THREE.BufferGeometry(), at = flat ? [0, 0, -h, 1, 0, -h, 1, 0, h, 0, 0, h] : [0, -h, 0, 1, -h, 0, 1, h, 0, 0, h, 0], k = 1; g.setAttribute('position', new THREE.Float32BufferAttribute(at, 3)); g.setAttribute('color', new THREE.Float32BufferAttribute(Array.from({ length: 4 }, () => [color.r * k, color.g * k, color.b * k]).flat(), 3)); g.setIndex([0, 1, 2, 0, 2, 3]); return g }
    const beams = Array.from({ length: 40 }, () => { const g = new THREE.Group(); g.add(kit.soft(sheet(0.19, false), 0.4), kit.soft(sheet(0.19, true), 0.4), kit.soft(sheet(0.07, true), 0.8)); const low = kit.soft(sheet(0.3, true), 0.2); low.position.y = -up + 0.03; g.add(low); g.visible = false; kit.group.add(g); return { g, long: 0 } })
    // Lamps for the light: one to a stretch, in the middle of it.
    const lamp = { rays: [] as Ray[] }
    for (let i = 0; i < 24; i++) { const at = new THREE.Vector3(0, 1.1, 0); s.fires.push({ at, on: () => { const q = lamp.rays[i]; if (!q) return 0; at.set((q.x0 + q.x1) / 2, 1.1, (q.y0 + q.y1) / 2 + 0.3); return 1 }, bright: 9, color: new THREE.Color('#ffdc94'), flame: null, size: 0, grown: 0 }) }
    return {
      frame(_, clock, dt) {
        const ease = 1 - Math.exp(-dt * 9), toward = (g: THREE.Object3D, to: number) => { let off = (to - g.rotation.y) % 6.283; if (off > Math.PI) off -= 6.283; if (off < -Math.PI) off += 6.283; g.rotation.y += off * ease }
        for (const { m, g } of mirrors) toward(g, lean(m.lean) + Math.PI / 2)
        toward(great, facing())
        glare.forEach((h, i) => { const { site } = t.mirrors[i], on = t.rays.some(q => Math.hypot(q.x1 - site.x, q.y1 - site.y) < 0.1), stuff = h.material as THREE.MeshBasicMaterial; stuff.opacity += ((on ? 0.55 : 0) - stuff.opacity) * ease; h.visible = stuff.opacity > 0.02 })
        halo.scale.setScalar(1.5 + Math.sin(clock * 1.6) * 0.06)
        if (lamp.rays !== t.rays) { lamp.rays = t.rays; beams.forEach((b, i) => { const q = t.rays[i]; b.g.visible = !!q; if (!q) return; b.g.position.set(q.x0, up, q.y0); b.g.rotation.y = -Math.atan2(q.y1 - q.y0, q.x1 - q.x0); b.long = Math.hypot(q.x1 - q.x0, q.y1 - q.y0); b.g.scale.x = 0.01 }) }
        // It runs along the floor as fast as one can see it do.
        let before = 0
        beams.forEach((b, i) => { if (!t.rays[i]) return; const all = b.long; if (before < 0.5) b.g.scale.x = Math.min(all, b.g.scale.x + dt * 60); before = all - b.g.scale.x })
      },
    }
  },
}
