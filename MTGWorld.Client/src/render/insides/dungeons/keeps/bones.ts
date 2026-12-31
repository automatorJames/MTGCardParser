import * as THREE from 'three'
import { Model } from '../../../../art/models.ts'
import { hex, lit, Pixels, type RGB } from '../../../../art/pixels.ts'
import { type Deep, roomAt } from '../../../../world/dungeons/deep.ts'
import { blowing, courtOf, type Flame, LASTS } from '../../../../world/dungeons/keeps/bones.ts'
import { hash2, rng, type Rng } from '../../../../world/rng.ts'
import { shining } from '../../../three.ts'
import { pixelated } from '../../inside.ts'
import { candles } from '../crypt.ts'
import type { Stage, Style } from '../frame.ts'

// The Bone Keep: a palace of plum and old ivory in which it is always about to be evening, and everybody in it is well, thank you. What
// light there is comes from two kinds of flame. The cold one is blue, and what it holds together lies in a heap below until it comes
// near; the warm one is orange, and so is every bowl that waits for it.

const BONE = hex('#efe4c8'), PLUM = hex('#54405f'), DARK = hex('#2c2236'), GOLD = hex('#d8a848'), OAK = hex('#6e4a3c'), INK = hex('#1a1322'), IRON = hex('#565066'), BLUSH = hex('#ff8f96'), RED = hex('#a83a4a'), PAPER = hex('#f8f0dc'), STONE = hex('#7a7088'), GUM = hex('#d8647a'), CLINIC = hex('#cfe8d8'), GREEN = hex('#4fae74')
const COLD = '#5cc8ff', WARM = '#ff9a4a', GAY = ['#e87a8a', '#f0c060', '#8ac8a0', '#8ab0e8'].map(hex)

const WOODEN = new Set(['study', 'wardrobe', 'bedroom', 'portraits']), TILED = new Set(['kitchen', 'ward']), LOW = new Set(['ossuary', 'vault', 'closet']), DOCTOR = new Set(['surgery', 'trove'])

/** A long bone with a knob at either end. */
function bone(m: Model, a: [number, number, number], b: [number, number, number], k: number, c: RGB, r: Rng) {
  m.tube(a, b, k, k, 6, c)
  const dx = b[0] - a[0], dz = b[2] - a[2], n = Math.hypot(dx, dz) || 1, u = (-dz / n) * k * 0.8, v = (dx / n) * k * 0.8
  for (const [x, y, z] of [a, b]) for (const s of [-1, 1]) m.soft(x + u * s, y, z + v * s, k * 1.35, k * 1.25, k * 1.35, c, r)
}
/** A skull that looks south, with a little color in its cheeks, for that is the fashion here. */
function skull(m: Model, x: number, y: number, z: number, k: number, r: Rng, blush = true, c = BONE) {
  m.soft(x, y + 0.16 * k, z, 0.15 * k, 0.15 * k, 0.15 * k, c, r); m.box(x - 0.09 * k, y, z - 0.03 * k, 0.18 * k, 0.08 * k, 0.14 * k, lit(c, 0.92))
  for (const s of [-1, 1]) { m.soft(x + s * 0.06 * k, y + 0.17 * k, z + 0.125 * k, 0.042 * k, 0.048 * k, 0.03 * k, INK, r); if (blush) m.soft(x + s * 0.105 * k, y + 0.095 * k, z + 0.1 * k, 0.04 * k, 0.03 * k, 0.03 * k, BLUSH, r) }
  m.box(x - 0.014 * k, y + 0.1 * k, z + 0.14 * k, 0.028 * k, 0.04 * k, 0.012 * k, INK); for (let i = 0; i < 4; i++) m.box(x + (-0.07 + i * 0.037) * k, y + 0.025 * k, z + 0.11 * k, 0.028 * k, 0.04 * k, 0.012 * k, lit(c, 1.1))
}
/** Somebody at court: bones in a good coat, standing or on a chair. */
function person(m: Model, x: number, z: number, coat: RGB, r: Rng, seated = false, wig = true) {
  const y = seated ? 0.12 : 0.5
  if (!seated) for (const s of [-1, 1]) { m.tube([x + s * 0.09, 0.05, z], [x + s * 0.09, 0.6, z], 0.035, 0.035, 5, BONE); m.soft(x + s * 0.09, 0.05, z + 0.05, 0.06, 0.05, 0.11, INK, r) }
  m.tube([x, y, z], [x, y + 0.62, z], 0.25, 0.15, 9, coat); m.tube([x, y + 0.62, z], [x, y + 0.74, z], 0.05, 0.05, 6, BONE); m.box(x - 0.06, y + 0.4, z + 0.13, 0.12, 0.22, 0.05, PAPER); m.box(x - 0.02, y + 0.12, z + 0.2, 0.04, 0.04, 0.03, GOLD)
  for (const s of [-1, 1]) { m.tube([x + s * 0.16, y + 0.56, z], [x + s * 0.25, y + 0.3, z + 0.08], 0.065, 0.055, 6, lit(coat, 1.15)); m.tube([x + s * 0.25, y + 0.3, z + 0.08], [x + s * 0.1, y + 0.34, z + 0.26], 0.025, 0.025, 5, BONE) }
  skull(m, x, y + 0.72, z + 0.02, 1.05, r)
  if (wig) { m.soft(x, y + 1.0, z - 0.03, 0.19, 0.1, 0.17, PAPER, r); for (const s of [-1, 1]) m.soft(x + s * 0.17, y + 0.84, z - 0.03, 0.055, 0.12, 0.08, PAPER, r) }
}
/** The King as his painters have him: pink, stout of cheek, and with an apple, a dumbbell or a racket. */
function portrait(m: Model, x: number, z: number, what: number) {
  m.box(x + 0.08, 0.78, z, 0.84, 1.14, 0.07, GOLD); m.box(x + 0.16, 0.86, z + 0.05, 0.68, 0.98, 0.03, [hex('#4f7a6a'), hex('#5a6a96'), hex('#8a5a4a')][what % 3])
  const c = x + 0.5, w = z + 0.085, b = (u: number, y: number, a: number, h: number, col: RGB, up = 0) => m.box(c + u - a / 2, y, w + up, a, h, 0.012, col)
  b(0, 0.86, 0.5, 0.24, RED); b(0, 1.06, 0.36, 0.06, PAPER); b(0, 1.12, 0.3, 0.34, hex('#f2dfc0'), 0.004); b(0, 1.09, 0.2, 0.05, hex('#f2dfc0'), 0.004)
  for (const s of [-1, 1]) { b(s * 0.07, 1.29, 0.07, 0.08, INK, 0.01); b(s * 0.11, 1.19, 0.08, 0.06, BLUSH, 0.01) } b(0, 1.23, 0.03, 0.04, INK, 0.01); b(0, 1.14, 0.18, 0.03, PAPER, 0.01); for (let i = -1; i <= 1; i++) b(i * 0.05, 1.14, 0.012, 0.03, INK, 0.014)
  b(0, 1.46, 0.32, 0.07, GOLD, 0.01); for (const s of [-1, 0, 1]) b(s * 0.12, 1.53, 0.05, 0.07, GOLD, 0.01)
  if (what % 3 === 0) { b(0.24, 0.96, 0.12, 0.12, hex('#d84a3a'), 0.02); b(0.25, 1.08, 0.03, 0.05, GREEN, 0.02) } else if (what % 3 === 1) { b(0.2, 0.98, 0.2, 0.04, IRON, 0.02); for (const s of [-1, 1]) b(0.2 + s * 0.1, 0.94, 0.05, 0.12, IRON, 0.02) } else { b(0.24, 0.9, 0.03, 0.2, OAK, 0.02); b(0.24, 1.08, 0.13, 0.16, GOLD, 0.02); b(0.24, 1.1, 0.09, 0.12, PAPER, 0.025) }
}

/** Two rows of teeth, three tiles wide: the upper hangs from its gum, the lower stands on its own. */
function jaws(): { upper: Model; lower: Model } {
  const upper = new Model(), lower = new Model(), r = rng(8)
  upper.box(0, 1.5, -0.24, 3, 0.42, 0.48, GUM); lower.box(0, 0, -0.24, 3, 0.4, 0.48, GUM); upper.box(-0.02, 1.88, -0.28, 3.04, 0.14, 0.56, lit(BONE, 0.9)); for (let i = 0; i < 7; i++) { upper.soft(0.22 + i * 0.43, 1.52, 0, 0.22, 0.12, 0.27, lit(GUM, 1.12), r); lower.soft(0.22 + i * 0.43, 0.4, 0, 0.22, 0.12, 0.27, lit(GUM, 1.12), r) }
  for (let i = 0; i < 7; i++) { const x = 0.03 + i * 0.425, c = i === 4 ? GOLD : lit(BONE, 0.98 + (i % 3) * 0.03), long = i === 1 || i === 5 ? 0.12 : 0; upper.box(x, 0.98 - long, -0.15, 0.39, 0.56 + long, 0.3, c); upper.box(x + 0.05, 0.92 - long, -0.11, 0.29, 0.08, 0.22, lit(c, 0.92)); lower.box(x, 0.4, -0.15, 0.39, 0.5 - long, 0.3, i === 2 ? hex('#cdbb8a') : lit(BONE, 0.95)); lower.box(x + 0.05, 0.88 - long, -0.11, 0.29, 0.07, 0.22, lit(BONE, 0.88)) }
  return { upper, lower }
}
/** What burns by itself: a basin on three legs of bone. */
function brazier(flame: Flame): Model {
  const m = new Model(), r = rng(4), c = flame === 'warm' ? hex('#c8743a') : hex('#4a78a8')
  for (let i = 0; i < 3; i++) { const a = i * 2.094 + 0.52; bone(m, [Math.cos(a) * 0.36, 0.06, Math.sin(a) * 0.36], [Math.cos(a) * 0.12, 0.66, Math.sin(a) * 0.12], 0.05, BONE, r) }
  m.tube([0, 0.56, 0], [0, 0.82, 0], 0.18, 0.44, 14, c); m.tube([0, 0.82, 0], [0, 0.9, 0], 0.48, 0.48, 14, lit(c, 1.3)); m.tube([0, 0.9, 0], [0, 0.905, 0], 0.4, 0.4, 14, INK); mark(m, 0, 0.68, 0.36, 0.055, flame)
  return m
}
/** A bowl on a pillar, with a sign on it for the flame it is there for. */
function bowl(jaw: boolean): Model {
  const m = new Model(), r = rng(9)
  m.box(-0.34, 0, -0.34, 0.68, 0.12, 0.68, lit(STONE, 0.9)); m.box(-0.24, 0.12, -0.24, 0.48, 0.5, 0.48, STONE, 'brick'); m.box(-0.3, 0.6, -0.3, 0.6, 0.08, 0.6, lit(STONE, 1.2))
  m.tube([0, 0.66, 0], [0, 0.88, 0], 0.2, 0.42, 12, BONE); m.tube([0, 0.88, 0], [0, 0.93, 0], 0.44, 0.44, 12, lit(BONE, 1.05)); m.tube([0, 0.93, 0], [0, 0.935, 0], 0.36, 0.36, 12, INK); for (let i = 0; i < 4; i++) m.soft(-0.14 + r() * 0.28, 0.94, -0.14 + r() * 0.28, 0.09, 0.05, 0.09, DARK, r)
  m.box(-0.19, 0.17, 0.24, 0.38, 0.4, 0.02, INK); mark(m, 0, 0.37, 0.27, 0.05, jaw ? 'warm' : 'cold')
  return m
}
/** A little flame of small squares, orange or blue. */
function mark(m: Model, x: number, y: number, z: number, k: number, flame: Flame) { const c = hex(flame === 'warm' ? WARM : COLD); for (const [u, v] of [[0, 3], [0, 2], [1, 2], [-1, 1], [0, 1], [1, 1], [-1, 0], [1, 0], [0, -1], [-1, -1], [1, -1], [0, 0]]) m.box(x + (u - 0.5) * k, y + (v - 0.5) * k, z, k, k, 0.015, u === 0 && v < 1 ? PAPER : c, 'glow') }
/** A tile of a bridge: ribs side by side on two long ones. */
function ribs(): Model { const m = new Model(), r = rng(3); for (let i = 0; i < 4; i++) bone(m, [-0.38 + i * 0.25, -0.08, -0.42], [-0.36 + i * 0.25, -0.08, 0.42], 0.075, lit(BONE, 0.9 + (i % 2) * 0.12), r); for (const z of [-0.27, 0.27]) m.tube([-0.5, -0.19, z], [0.5, -0.19, z], 0.06, 0.06, 6, lit(BONE, 0.72)); return m }
/** Where bones would be, if there were a flame. */
function ghost(): Pixels { const p = new Pixels(16, 16), c: RGB = [90, 190, 255]; for (let i = 0; i < 4; i++) { p.rect(1 + i * 4, 2, 1, 12, c); p.rect(3 + i * 4, 2, 1, 12, c); p.rect(1 + i * 4, 1, 3, 1, c); p.rect(1 + i * 4, 14, 3, 1, c) } return p }
/** How far a cold flame reaches: a light on the floor that ends at an edge one can see. */
function reach(): Pixels { const p = new Pixels(96, 96); p.rect(0, 0, 96, 96, (x, y) => { const q = Math.hypot(x - 47.5, y - 47.5) / 47.5, k = q > 1 ? 0 : q > 0.955 ? 0.75 : 0.1 + Math.floor(q * 5) * 0.035; return [70 * k, 170 * k, 255 * k] as RGB }); return p }
function coldFlame(n: number): Pixels { const p = new Pixels(14, 18), lean = [-1, 1, 0][n], tongue = (w: number, h: number, c: string) => p.poly([[7 - w, 18], [7 - w * 0.9, 18 - h * 0.4], [7 + lean, 18 - h], [7 + w * 0.8, 18 - h * 0.5], [7 + w, 18]], hex(c)); tongue(6, 17, '#2a6ae0'); tongue(4.6, 12 + n, '#46b4ff'); tongue(3, 8, '#a8ecff'); tongue(1.6, 4, '#ffffff'); return p }
/** A footman, with a candle under glass. */
function footman(): Model {
  const m = new Model(), r = rng(6); person(m, 0, 0, hex('#5a3a86'), r); m.box(-0.13, 0.7, 0.17, 0.05, 0.4, 0.03, GOLD); m.box(0.08, 0.7, 0.17, 0.05, 0.4, 0.03, GOLD)
  m.tube([0.25, 0.8, 0.1], [0.46, 1.12, 0.2], 0.03, 0.03, 5, BONE); m.tube([0.46, 1.0, 0.2], [0.46, 1.05, 0.2], 0.17, 0.17, 10, GOLD); m.tube([0.46, 1.5, 0.2], [0.46, 1.62, 0.2], 0.17, 0.03, 10, GOLD); for (let i = 0; i < 4; i++) { const a = i * 1.571 + 0.785; m.tube([0.46 + Math.cos(a) * 0.15, 1.05, 0.2 + Math.sin(a) * 0.15], [0.46 + Math.cos(a) * 0.15, 1.5, 0.2 + Math.sin(a) * 0.15], 0.014, 0.014, 4, GOLD) }
  return m
}

export const bones: Style = {
  mood: { light: [186, 170, 222], sky: [96, 84, 140], bright: 0.54, fog: [14, 9, 24], haze: 0.08, mote: [214, 206, 255], moteFall: 0.06, motes: 0.5 },
  lantern: ['#ffe6d2', 7, 9],
  // The doctor's rooms are as clean as he can get them.
  other: {
    mood: { light: [196, 244, 212], sky: [104, 160, 128], bright: 0.5, fog: [6, 26, 18], haze: 0.09, mote: [170, 255, 190], moteFall: 0.03, motes: 0.8 },
    at: (d, x, y) => Math.max(0, ...d.rooms.filter(o => DOCTOR.has(o.name!)).map(o => Math.min(1, 1 - Math.max(o.x0 - x, x - o.x1 - 1, o.y0 - y, y - o.y1 - 1, 0) / 3))),
  },
  floor(p, kind) {
    if (kind === 4 || kind === 5) { const base = hex(kind === 4 ? '#6a4648' : '#5e3e44'); p.rect(0, 0, 16, 16, (x, y) => { const row = y >> 2; return y % 4 === 0 || (x + row * 7 + kind * 5) % 16 === 0 ? lit(base, 0.66) : hash2(row, x >> 3, kind) > 0.6 ? lit(base, 1.1) : base }); return }
    if (kind === 7 || kind === 8) { const base = hex('#7a2f52'); p.rect(0, 0, 16, 16, (x, y) => (kind === 8 && x < 2 ? GOLD : hash2(x, y, 7) > 0.8 ? lit(base, 0.88) : (x + y) % 8 === 0 || (x - y + 16) % 8 === 0 ? lit(base, 1.2) : base)); return }
    const base = hex(['#cfc4b4', '#5d4c6c', '#c2b6aa', '#54445f', '', '', '#8d8a9c', '', '', '#efe4c8', '#d6ecdc', '#8fc4a4'][kind])
    p.rect(0, 0, 16, 16, (x, y) => (x === 0 || y === 0 ? lit(base, 0.68) : x === 1 || y === 1 ? lit(base, 1.12) : hash2(x, y, kind) > 0.94 ? lit(base, 0.88) : base))
    // A crack in one or two, small tiles where it has to be wiped, and knuckles along every edge.
    if (kind === 2) for (const [x, y] of [[4, 3], [5, 4], [5, 5], [6, 6], [7, 6], [8, 7], [8, 8], [9, 9], [6, 7], [5, 8]]) p.rect(x, y, 1, 1, lit(base, 0.62))
    if (kind === 6 || kind > 9) for (let n = 0; n < 16; n++) { p.rect(n, 8, 1, 1, lit(base, 0.8)); p.rect(8, n, 1, 1, lit(base, 0.8)) }
    if (kind === 9) { p.rect(3, 3, 10, 10, lit(base, 0.9)); p.ellipse(8, 7.5, 3, 2.8, lit(base, 1.1)); p.rect(6, 7, 2, 2, DARK); p.rect(9, 7, 2, 2, DARK) }
  },
  lay(d, i, j) {
    const o = d.rooms.find(q => i >= q.x0 && i <= q.x1 && j >= q.y0 && j <= q.y1), name = o?.name ?? '', holes = open.get(d)
    if (holes) for (let v = -1; v <= 1; v++) for (let u = -1; u <= 1; u++) if (holes.all.has((j + v) * holes.w + i + u)) return 9
    if (DOCTOR.has(name)) return 10 + ((i + j) % 2)
    if (o && ['court', 'banquet', 'chapel'].includes(name) && Math.abs(i - Math.floor(o.x)) < 2) return i < Math.floor(o.x) ? 8 : 7
    if (WOODEN.has(name)) return 4 + (hash2(i, j, 21) > 0.5 ? 1 : 0)
    if (TILED.has(name)) return 6
    if (LOW.has(name)) return (i + j) % 2 ? 3 : 1
    return (i + j) % 2 ? 1 : hash2(i, j, 5) > 0.9 ? 2 : 0
  },
  wall: { side: hex('#7a688a'), cap: hex('#a294b4'), foot: lit(BONE, 0.8) },
  front(m, x, z, nth, _, s) {
    const name = roomAt(s.d, x + 0.5, z + 0.5)?.name ?? '', at = nth % 6, r = rng(nth)
    if (DOCTOR.has(name)) {
      // White tiles, a cross, a shelf of what he has taken out, and a chart to be read from over there.
      for (let u = 0; u < 4; u++) for (let v = 0; v < 8; v++) m.box(x + u * 0.25 + 0.01, v * 0.245 + 0.01, z, 0.23, 0.225, 0.04, lit(CLINIC, 0.92 + hash2(x * 4 + u, v, 3) * 0.12))
      if (nth % 4 === 1) { m.box(x + 0.2, 1.0, z + 0.04, 0.6, 0.6, 0.03, PAPER); m.box(x + 0.42, 1.06, z + 0.07, 0.16, 0.48, 0.02, GREEN, 'glow'); m.box(x + 0.26, 1.22, z + 0.07, 0.48, 0.16, 0.02, GREEN, 'glow') }
      else if (nth % 4 === 3) { m.box(x + 0.04, 1.1, z + 0.04, 0.92, 0.06, 0.24, OAK); for (let i = 0; i < 3; i++) jar(m, x + 0.2 + i * 0.3, 1.16, z + 0.16, hash2(nth, i, 4), r) }
      return
    }
    // Where it blows from there is a mouth, and nothing beside it.
    if (courtOf(s.d).drafts.some(o => o.y0 === z && x >= o.x0 - 1 && x <= o.x1 + 1)) { m.box(x, 0, z, 1, 0.3, 0.06, lit(STONE, 0.8), 'brick'); return }
    if (LOW.has(name)) {
      if (at === 0) { m.box(x + 0.3, 0, z, 0.4, 1.95, 0.18, lit(STONE, 0.9), 'brick'); m.box(x + 0.22, 1.86, z, 0.56, 0.16, 0.26, lit(STONE, 1.2)); return }
      for (const y of [0.42, 1.14]) { m.box(x + 0.04, y, z, 0.92, 0.54, 0.02, INK); m.box(x, y - 0.07, z, 1, 0.08, 0.26, lit(STONE, 1.2)); for (let i = 0; i < 3; i++) if (hash2(nth * 3 + i, y * 10, 3) > 0.25) skull(m, x + 0.2 + i * 0.3, y + 0.01, z + 0.1, 0.85, r) }
      return
    }
    // Paper with stripes on it above, bone below, and a rail between them.
    for (let i = 0; i < 4; i++) m.box(x + i * 0.25, 0.7, z, 0.25, 1.28, 0.03, lit(TILED.has(name) ? hex('#7a8a9c') : PLUM, i % 2 ? 1.28 : 1.05))
    m.box(x, 0, z, 1, 0.66, 0.05, lit(BONE, 0.72)); m.box(x, 0.64, z, 1, 0.07, 0.1, GOLD); for (const u of [0.07, 0.53]) m.box(x + u, 0.13, z + 0.04, 0.4, 0.42, 0.03, lit(BONE, 0.88))
    if (name === 'cards') { strung(m, x, z, nth); for (let i = 0; i < 2; i++) card(m, x + 0.28 + i * 0.44, 0.86 + hash2(nth, i, 2) * 0.16, z + 0.06, nth * 2 + i); return }
    if (name === 'banquet' && nth % 2) { strung(m, x, z, nth); return }
    if (at === 1 || (at === 4 && name === 'portraits') || (at === 3 && ['court', 'gate', 'portraits'].includes(name))) portrait(m, x, z, Math.floor(nth / 2))
    else if (at === 0) { m.box(x + 0.38, 0.7, z, 0.24, 1.26, 0.12, BONE); m.box(x + 0.3, 1.84, z, 0.4, 0.14, 0.2, lit(BONE, 1.05)); skull(m, x + 0.5, 1.5, z + 0.14, 0.9, r, false) }
    else if (at === 4 && nth % 12 === 4) { m.box(x + 0.44, 1.0, z, 0.12, 0.2, 0.16, GOLD); s.fire(x + 0.5, 1.2, z + 0.2, 0.26, 7) }
  },
  stand(m, what, x, z, v, r, s) { (THINGS[what] ?? THINGS.flowers)(m, x, z, v, r, s) },
  holes(d, area) { const all = new Set([...area.hurdle.keys()].filter(k => area.hurdle[k])); for (const k of courtOf(d).bones.keys()) all.add(k); open.set(d, { all, w: area.w }); return all },
  hole: { side: hex('#6a5a7c'), floor: hex('#120c1c'), down: 2.3 },
  fountain: { stone: lit(BONE, 0.92), water: '#9ad8ff' },
  fit(s) {
    const { d, area, kit } = s, { group } = kit, t = courtOf(d), m4 = new THREE.Matrix4(), q = new THREE.Quaternion(), e = new THREE.Euler(), at = new THREE.Vector3(), big = new THREE.Vector3()
    // The cold fire, which has its own three pictures, and how far it reaches.
    const cold = [0, 1, 2].map(i => kit.keep(shining(new THREE.MeshBasicMaterial({ map: kit.keep(pixelated(coldFlame(i))), alphaTest: 0.5, side: THREE.DoubleSide }), 0.8)))
    const flame = (size: number) => { const f = new THREE.Mesh(s.flames.sheet, cold[0]); f.scale.setScalar(size); group.add(f); return f }
    const halo = (r: number) => { const h = s.sheet(reach(), r * 2, r * 2, { blending: THREE.AdditiveBlending, opacity: 0.6 }); h.rotation.x = -Math.PI / 2; h.position.y = 0.03; h.renderOrder = 2; group.add(h); return h }
    const fires = t.fires.map(f => {
      const { x, y } = f.site
      s.put(f.brazier ? brazier(f.flame!) : bowl(!!f.jaw), x, y, f.site)
      if (f.flame === 'warm' || !f.brazier) s.fire(x, 0.88, y + 0.02, 0.85, 17, () => (f.flame === 'warm' ? 1 : 0))
      const mine = f.flame === 'cold' || !f.brazier
      if (mine) s.light(x, 1.3, y + 0.35, 19, COLD, () => (f.flame === 'cold' ? 1 : 0))
      const blue = mine ? flame(0.85) : null, h = mine && !f.jaw ? halo(3.6) : null
      blue?.position.set(x, 0.88, y + 0.02); if (h) { h.position.x = x; h.position.z = y }
      return { f, blue, h, grown: f.flame === 'cold' ? 1 : 0 }
    })
    const mouths = t.fires.filter(f => f.jaw).map(f => {
      const { upper, lower } = jaws(), l = f.jaw!, g = new THREE.Group(), up = new THREE.Group(), down = new THREE.Group(); g.position.set(l.ns ? l.x - 1.5 : l.x, 0, l.ns ? l.y : l.y + 1.5); if (!l.ns) g.rotation.y = Math.PI / 2
      kit.add(upper, up); kit.add(lower, down); g.add(up, down); group.add(g); s.light(l.x + (l.ns ? 0 : -0.6), 1.5, l.y + 0.8, 7, '#ffb0b8')
      return { l, up, down, wide: l.open ? 1 : 0 }
    })
    // Every tile of a bridge lies in a heap at the bottom until there is a flame for it.
    const tiles = [...t.bones.keys()].map(k => ({ k, x: (k % area.w) + 0.5, y: Math.floor(k / area.w) + 0.5, up: t.bones.get(k) ? 1 : 0, a: hash2(k, 1, 5), b: hash2(k, 2, 5) })), all = s.many(ribs(), tiles.length)
    const dim = kit.keep(new THREE.MeshBasicMaterial({ map: kit.keep(pixelated(ghost())), transparent: true, depthWrite: false, blending: THREE.AdditiveBlending, opacity: 0.3 })), ghosts = new THREE.InstancedMesh(kit.keep(new THREE.PlaneGeometry(1, 1).rotateX(-Math.PI / 2)), dim, Math.max(1, tiles.length))
    ghosts.frustumCulled = false; ghosts.count = tiles.length; group.add(kit.keep(ghosts)); tiles.forEach((o, i) => ghosts.setMatrixAt(i, m4.makeTranslation(o.x, -0.12, o.y)))
    // The torch in the player's hand, and what is left of it.
    const stick = new Model(); bone(stick, [0, 0, 0], [0.02, 0.5, 0], 0.035, BONE, rng(1)); stick.tube([0.02, 0.48, 0], [0.02, 0.6, 0], 0.05, 0.085, 8, OAK)
    const hand = new THREE.Group(); kit.add(stick, hand); group.add(hand)
    const mine = flame(0.6), theirs = new THREE.Mesh(s.flames.sheet, s.flames.pictures[0]), round = halo(2.7), held = new THREE.Vector3(); group.add(theirs)
    for (const [kind, color] of [['cold', COLD], ['warm', WARM]] as const) s.fires.push({ at: held, on: () => (t.torch?.flame === kind ? 0.5 + 0.5 * Math.min(1, t.torch.left / 6) : 0), bright: 26, color: new THREE.Color(color), flame: null, size: 0, grown: 0 })
    const still = new Model(), puffs = s.sheet(((p: Pixels) => { p.ellipse(8, 8, 5, 5, [150, 146, 170]); p.ellipse(6, 6, 3, 3, [190, 186, 210]); return p })(new Pixels(16, 16)), 0.5, 0.5, { opacity: 0 }); group.add(puffs)
    // Footmen, each with a light of his own.
    const men = t.footmen.map(f => { const g = new THREE.Group(), body = new THREE.Group(), candle = new THREE.Mesh(s.flames.sheet, cold[0]), h = halo(2.6), lamp = new THREE.Vector3(f.x, 1.5, f.y); candle.scale.setScalar(0.34); kit.add(footman(), body); g.add(body); group.add(g, candle); s.fires.push({ at: lamp, on: () => 1, bright: 20, color: new THREE.Color(COLD), flame: null, size: 0, grown: 0 }); return { f, g, body, candle, h, lamp, was: f.x, turn: 0 } })
    // Where it blows: a mouth in the wall, and what comes out of it.
    const mouth = (o: { x0: number; x1: number; y0: number }) => { const c = (o.x0 + o.x1 + 1) / 2, z = o.y0; still.tube([c, 1.2, z], [c, 1.2, z + 0.16], 0.78, 0.7, 18, lit(STONE, 1.15)); still.tube([c, 1.2, z + 0.1], [c, 1.2, z + 0.19], 0.42, 0.42, 16, INK); for (const k of [-1, 1]) { still.soft(c + k * 0.38, 1.68, z + 0.16, 0.13, 0.1, 0.06, INK, rng(2)); still.soft(c + k * 0.56, 1.1, z + 0.14, 0.2, 0.18, 0.12, lit(STONE, 1.3), rng(3)) } }
    t.drafts.forEach(mouth); for (const o of t.drafts) for (let y = o.y0 + 1; y <= o.y1; y += 2) for (let i = 0; i < 3; i++) if (!area.hurdle[y * area.w + o.x0] && !t.bones.has(y * area.w + o.x0)) for (const k of [-1, 1]) still.quad([o.x0 + 1, 0.012, y + 0.5 + i * 0.16], [o.x0 + 1, 0.012, y + 0.42 + i * 0.16], [o.x0 + 1 + k * 0.3, 0.012, y + 0.2 + i * 0.16], [o.x0 + 1 + k * 0.3, 0.012, y + 0.28 + i * 0.16], [150, 170, 200])
    kit.add(still)
    const LINES = 26, streak = kit.keep(new THREE.PlaneGeometry(0.05, 1.3).rotateX(-Math.PI / 2)), gusts = t.drafts.map(o => { const stuff = kit.keep(new THREE.MeshBasicMaterial({ color: '#dcecff', transparent: true, depthWrite: false, opacity: 0 })), lines = new THREE.InstancedMesh(streak, stuff, LINES); lines.frustumCulled = false; lines.renderOrder = 3; group.add(kit.keep(lines)); return { o, stuff, lines } })
    // What the doctor has on his table for looking through people.
    for (const o of d.rooms.filter(n => n.role === 'lodger')) { kit.add(plate(o.x, o.y + 1.6)); for (const k of [-1, 1]) s.light(o.x + k * 3, 1.6, o.y + 2.4, 10, '#7affb0') }
    let fresh = true
    return {
      frame(sim, clock, dt) {
        const p = sim.player, ease = (k: number) => 1 - Math.exp(-dt * k), pic = (i: number) => Math.floor(clock * 9 + i * 1.7) % 3, lick = (i: number) => 1.1 + Math.sin(clock * 11 + i * 2) * 0.13
        fires.forEach((o, i) => { if (!o.blue) return; o.grown += ((o.f.flame === 'cold' ? 1 : 0) - o.grown) * ease(6); o.blue.visible = o.grown > 0.03; o.blue.material = cold[pic(i)]; o.blue.scale.set(0.85 * o.grown, 0.85 * o.grown * lick(i), 1); if (o.h) { o.h.visible = o.grown > 0.03 && !t.risen; o.h.scale.setScalar(Math.max(0.01, o.grown)) } })
        for (const [i, o] of mouths.entries()) { o.wide += Math.max(-dt * 1.6, Math.min(dt * 1.6, (o.l.open ? 1 : 0) - o.wide)); const chat = o.wide < 0.01 && Math.sin(clock * 0.9 + i * 2) > 0.55 ? Math.abs(Math.sin(clock * 26)) * 0.05 : 0, k = o.wide * o.wide * (3 - 2 * o.wide); o.up.position.y = k * 0.98 + chat; o.down.position.y = -k * 0.98; o.down.visible = k < 0.99 }
        tiles.forEach((o, i) => {
          const holds = t.bones.get(o.k)
          if (o.up === (holds ? 1 : 0) && !fresh) return
          o.up = Math.max(0, Math.min(1, o.up + (holds ? dt * 5.5 : -dt * 2.4)))
          const k = o.up * o.up * (3 - 2 * o.up), loose = 1 - k
          all.setMatrixAt(i, m4.compose(at.set(o.x + (o.a - 0.5) * 0.5 * loose, -1.95 * loose, o.y + (o.b - 0.5) * 0.4 * loose), q.setFromEuler(e.set((o.a - 0.5) * 1.1 * loose, (o.b - 0.5) * 5 * loose, (o.b - 0.5) * 0.9 * loose)), big.setScalar(1 - loose * 0.12)))
          all.instanceMatrix.needsUpdate = true
        })
        fresh = false
        dim.opacity = t.risen ? 0 : 0.26 + Math.sin(clock * 1.8) * 0.08
        // It burns lower the less there is of it, and stutters before the end.
        const { torch } = t, weak = torch ? (torch.left < 5 ? 0.62 + Math.sin(clock * 17) * 0.16 : 0.75 + 0.25 * (torch.left / LASTS)) : 0, hx = p.x + (Math.cos(p.facing) < -0.3 ? -0.52 : 0.52), hz = p.y + 0.3
        hand.visible = !!torch; hand.position.set(hx, p.z + 0.42, hz); mine.visible = torch?.flame === 'cold'; theirs.visible = torch?.flame === 'warm'
        for (const f of [mine, theirs]) { f.position.set(hx + 0.02, p.z + 0.98, hz + 0.02); f.scale.set(0.6 * weak, 0.66 * weak * lick(3), 1) } mine.material = cold[pic(5)]; theirs.material = s.flames.pictures[pic(5)]; held.set(p.x, p.z + 1.5, p.y + 0.5)
        round.visible = torch?.flame === 'cold'; round.position.set(p.x, 0.032, p.y); round.material.opacity = 0.55 * weak
        const gone = sim.time - t.out.at; puffs.visible = gone >= 0 && gone < 1.2; puffs.position.set(t.out.x + 0.4, 1.1 + gone * 0.9, t.out.y + 0.1); puffs.scale.setScalar(0.6 + gone * 1.1); puffs.material.opacity = Math.max(0, 0.8 - gone * 0.66)
        for (const o of men) {
          const { f } = o, moved = f.x - o.was, walks = Math.abs(moved) > 0.001; o.was = f.x
          o.turn += ((walks ? Math.sign(moved) * 1.05 : 0) - o.turn) * ease(7); o.g.position.set(f.x, walks ? Math.abs(Math.sin(clock * 9)) * 0.07 : 0, f.y); o.body.rotation.y = o.turn; o.body.rotation.z = walks ? Math.sin(clock * 9) * 0.04 : 0
          const c = Math.cos(o.turn), n = Math.sin(o.turn), u = 0.46 * c + 0.2 * n, w = -0.46 * n + 0.2 * c; o.candle.position.set(f.x + u, o.g.position.y + 1.05, f.y + w + 0.01); o.candle.material = cold[pic(7)]; o.lamp.set(f.x + u, 1.7, f.y + w + 0.4); o.h.position.set(f.x, 0.031, f.y); o.h.visible = !t.risen
        }
        for (const { o, stuff, lines } of gusts) {
          const hard = blowing(t, o); stuff.opacity += (hard * 0.6 - stuff.opacity) * ease(12); lines.visible = stuff.opacity > 0.02
          if (!lines.visible) continue
          const long = o.y1 - o.y0 + 1
          for (let i = 0; i < LINES; i++) { const u = hash2(i, 1, 9), go = (clock * (1.1 + hash2(i, 2, 9) * 0.7) + hash2(i, 3, 9)) % 1; lines.setMatrixAt(i, m4.makeTranslation(o.x0 + 0.1 + u * (o.x1 - o.x0 + 0.8) + Math.sin(go * 9 + i) * 0.08, 0.2 + hash2(i, 4, 9) * 1.2, o.y0 + 0.4 + go * (long - 0.9))) }
          lines.instanceMatrix.needsUpdate = true
        }
      },
    }
  },
}
/** The holes of each, and how wide the area is they are in. */
const open = new WeakMap<Deep, { all: Set<number>; w: number }>()

/** Somebody seen through, larger than life, on a table with a light in it: everything is where it should be, and there is nothing else. */
function plate(x: number, z: number): Model {
  const m = new Model(), c = hex('#a8ffd0'), w = 7.6, h = 4.4, b = (u: number, v: number, a: number, k: number, col = c) => m.box(x + u - a / 2, 0.035, z + v - k / 2, a, 0.012, k, col, 'glow')
  m.box(x - w / 2 - 0.12, 0, z - h / 2 - 0.12, w + 0.24, 0.02, h + 0.24, lit(CLINIC, 0.8)); m.box(x - w / 2, 0.008, z - h / 2, w, 0.02, h, hex('#0e2c22'))
  // It lies with its head to the west.
  const disc = (u: number, v: number, r: number, col: RGB) => m.tube([x + u, 0.02, z + v], [x + u, 0.04 + (col === c ? 0 : 0.012), z + v], r, r, 18, col, 'glow'); disc(-2.75, 0, 0.62, c); b(-2.12, 0, 0.36, 0.6); for (const s of [-1, 1]) disc(-2.72, s * 0.25, 0.17, hex('#0e2c22')); disc(-2.42, 0, 0.07, hex('#0e2c22')); for (let i = -2; i <= 2; i++) m.box(x - 2.1, 0.05, z + i * 0.12 - 0.015, 0.2, 0.012, 0.03, hex('#0e2c22'))
  for (let i = 0; i < 11; i++) b(-1.78 + i * 0.26, 0, 0.17, 0.2); for (let i = 0; i < 6; i++) for (const s of [-1, 1]) { const long = 0.95 - Math.abs(i - 2) * 0.12; for (let n = 0; n < 6; n++) b(-1.42 + i * 0.27 + n * n * 0.012, s * (0.2 + (n / 6) * long), 0.09, long / 6 + 0.02) }
  for (const s of [-1, 1]) { b(-1.72, s * 0.62, 0.12, 0.9); b(-1.02, s * 1.28, 1.2, 0.12); b(0.28, s * 1.42, 1.1, 0.1); for (let i = 0; i < 4; i++) b(1.06, s * (1.26 + i * 0.1), 0.36, 0.05); b(1.12, s * 0.36, 0.42, 0.42); b(1.98, s * 0.5, 1.2, 0.15); disc(2.62, s * 0.52, 0.11, c); b(3.12, s * 0.54, 0.85, 0.12); b(3.6, s * 0.66, 0.14, 0.4) }
  return m
}
function jar(m: Model, x: number, y: number, z: number, v: number, r: Rng) { const c = v > 0.66 ? hex('#7ae88a') : v > 0.33 ? hex('#e8d06a') : hex('#b08ae0'); m.tube([x, y, z], [x, y + 0.26, z], 0.1, 0.1, 9, c, 'glow'); m.tube([x, y + 0.26, z], [x, y + 0.32, z], 0.11, 0.11, 9, OAK); m.soft(x, y + 0.13, z + 0.075, 0.05, 0.06, 0.04, v > 0.5 ? PAPER : BLUSH, r) }
/** A card with a heart, a flower or a sun on it. */
function card(m: Model, x: number, y: number, z: number, n: number) {
  m.box(x - 0.15, y, z, 0.3, 0.38, 0.02, [PAPER, hex('#ffe0e4'), hex('#e0f0ff'), hex('#fff0c0')][n % 4]); const c = GAY[(n * 3) % 4], q = (u: number, v: number) => m.box(x + u * 0.035 - 0.018, y + 0.22 + v * 0.035 - 0.018, z + 0.02, 0.036, 0.036, 0.01, c)
  for (const [u, v] of n % 2 ? [[-1, 1], [1, 1], [-2, 0], [-1, 0], [0, 0], [1, 0], [2, 0], [-1, -1], [0, -1], [1, -1], [0, -2]] : [[0, 2], [0, -2], [2, 0], [-2, 0], [0, 0], [1, 1], [-1, 1], [1, -1], [-1, -1]]) q(u, v)
  m.box(x - 0.1, y + 0.06, z + 0.02, 0.2, 0.025, 0.008, INK)
}
/** Little flags on a string, up since the first time he was better. */
function strung(m: Model, x: number, z: number, nth: number) { for (let i = 0; i < 4; i++) { const u = x + 0.02 + i * 0.25, sag = (k: number) => 1.86 - Math.sin(((((nth % 3) + k) / 3) % 1) * Math.PI) * 0.22, a = sag(i / 4), b = sag((i + 0.99) / 4); m.tube([u, a, z + 0.09], [u + 0.25, b, z + 0.09], 0.01, 0.01, 4, PAPER); m.tri([u + 0.12, (a + b) / 2 - 0.26, z + 0.1], [u + 0.22, b, z + 0.1], [u + 0.02, a, z + 0.1], GAY[(nth + i) % 4]) } }

type Thing = (m: Model, x: number, z: number, v: number, r: Rng, s: Stage) => void
/** What stands about, by the names the rooms know it by (world/dungeons/keeps/bones.ts). */
const THINGS: Record<string, Thing> = {
  pew(m, x, z) { m.box(x - 0.5, 0.28, z - 0.16, 1, 0.08, 0.4, OAK); m.box(x - 0.5, 0.32, z + 0.2, 1, 0.5, 0.07, lit(OAK, 1.2)); m.box(x - 0.42, 0.36, z - 0.12, 0.84, 0.05, 0.3, RED); for (const k of [-1, 1]) m.box(x + k * 0.44 - 0.05, 0, z - 0.18, 0.1, 0.32, 0.44, lit(OAK, 0.8)) },
  // Made, and never slept in: nobody in this house is ill.
  bed(m, x, z, _, r) { m.box(x - 0.44, 0.22, z - 0.46, 0.88, 0.1, 0.92, IRON); for (const [u, w] of [[-0.42, -0.44], [0.36, -0.44], [-0.42, 0.38], [0.36, 0.38]]) m.box(x + u, 0, z + w, 0.06, w < 0 ? 0.9 : 0.6, 0.06, lit(IRON, 1.2)); m.box(x - 0.42, 0.78, z - 0.44, 0.84, 0.06, 0.06, lit(IRON, 1.3)); m.box(x - 0.4, 0.32, z - 0.42, 0.8, 0.14, 0.84, PAPER); m.box(x - 0.41, 0.36, z - 0.08, 0.82, 0.12, 0.52, hex('#9ab8d8')); m.soft(x, 0.51, z - 0.27, 0.26, 0.07, 0.12, [255, 255, 255], r); m.box(x - 0.1, 0.52, z + 0.44, 0.2, 0.16, 0.015, PAPER); m.box(x - 0.06, 0.59, z + 0.455, 0.12, 0.03, 0.006, GREEN) },
  coffin(m, x, z, v, r) { const c = v > 0.5 ? hex('#7a4a44') : hex('#4a3a5a'); m.box(x - 0.28, 0, z - 0.46, 0.56, 0.36, 0.9, c); m.box(x - 0.32, 0.36, z - 0.48, 0.64, 0.08, 0.95, lit(c, 1.3)); m.box(x - 0.035, 0.44, z - 0.32, 0.07, 0.02, 0.58, GOLD); m.box(x - 0.14, 0.44, z - 0.16, 0.28, 0.02, 0.07, GOLD); if (v > 0.6) { m.box(x - 0.22, 0.45, z + 0.2, 0.44, 0.02, 0.22, PAPER); for (const k of [0.25, 0.32]) m.box(x - 0.16, 0.47, z + k, 0.32, 0.005, 0.025, RED) } else m.soft(x, 0.48, z + 0.28, 0.12, 0.05, 0.08, BLUSH, r) },
  // The King's. There is a dent in the pillow, of the shape one would think.
  fourposter(m, x, z, _, r) { m.box(x - 0.48, 0.2, z - 0.48, 0.96, 0.24, 0.96, OAK); m.box(x - 0.44, 0.44, z - 0.44, 0.88, 0.12, 0.88, PAPER); m.box(x - 0.46, 0.48, z - 0.05, 0.92, 0.12, 0.52, RED); m.soft(x, 0.6, z - 0.27, 0.32, 0.1, 0.14, [255, 255, 255], r); for (const [u, w] of [[-0.48, -0.48], [0.4, -0.48], [-0.48, 0.4], [0.4, 0.4]]) m.box(x + u, 0, z + w, 0.08, 1.9, 0.08, lit(OAK, 1.2)); m.box(x - 0.52, 1.86, z - 0.52, 1.04, 0.14, 1.04, RED); m.box(x - 0.54, 1.82, z + 0.48, 1.08, 0.08, 0.06, GOLD); for (const k of [-1, 1]) m.box(x + k * 0.42 - 0.07, 0.6, z - 0.46, 0.14, 1.24, 0.1, lit(RED, 0.85)) },
  // There is soup on it, for the King. There has been since he went off solid food.
  stove(m, x, z, _, r, s) { m.box(x - 0.27, 0.24, z + 0.335, 0.54, 0.2, 0.01, hex('#ff8a3a'), 'glow'); s.light(x, 0.6, z + 0.9, 9, WARM); for (let i = 0; i < 3; i++) m.soft(x - 0.2 + (i - 1) * 0.09, 1.16, z + (i % 2) * 0.06, 0.05, 0.04, 0.05, hex('#d88a4a'), r); m.box(x - 0.46, 0, z - 0.32, 0.92, 0.82, 0.64, IRON); m.box(x - 0.49, 0.82, z - 0.35, 0.98, 0.07, 0.7, lit(IRON, 1.4)); m.box(x - 0.3, 0.2, z + 0.32, 0.6, 0.4, 0.03, INK); for (let i = 0; i < 4; i++) m.box(x - 0.24 + i * 0.14, 0.24, z + 0.35, 0.05, 0.32, 0.015, lit(IRON, 1.6)); m.tube([x - 0.2, 0.89, z], [x - 0.2, 1.12, z], 0.19, 0.21, 12, hex('#b8683c')); m.tube([x - 0.2, 1.12, z], [x - 0.2, 1.13, z], 0.17, 0.17, 12, hex('#8aa86a')); m.tube([x + 0.24, 0.89, z], [x + 0.24, 0.93, z], 0.17, 0.2, 12, INK); m.tube([x, 0.9, z - 0.26], [x, 2, z - 0.26], 0.08, 0.08, 8, lit(IRON, 0.8)) },
  flowers(m, x, z, v, r) { m.tube([x, 0, z], [x, 0.4, z], 0.16, 0.24, 10, v > 0.5 ? hex('#6a88c0') : hex('#c08aa0')); for (let i = 0; i < 7; i++) { const a = i * 0.9 + v * 5, k = i ? 0.24 : 0, h = 0.72 + r() * 0.24; m.tube([x + Math.cos(a) * 0.06, 0.38, z + Math.sin(a) * 0.06], [x + Math.cos(a) * k, h, z + Math.sin(a) * k], 0.016, 0.014, 4, hex('#7a8a4a')); m.soft(x + Math.cos(a) * k * 1.1, h, z + Math.sin(a) * k * 1.1, 0.1, 0.075, 0.1, lit(GAY[i % 4], 0.85), r); m.soft(x + Math.cos(a) * k * 1.1, h + 0.04, z + Math.sin(a) * k * 1.1 + 0.05, 0.035, 0.035, 0.03, GOLD, r) } m.box(x - 0.09, 0.5, z + 0.24, 0.18, 0.13, 0.012, PAPER) },
  robes(m, x, z, v, r) { const c = [RED, hex('#4a5a96'), hex('#4f8a6a'), hex('#8a5a96')][Math.floor(v * 4)]; m.tube([x, 0, z], [x, 0.06, z], 0.24, 0.2, 9, OAK); m.tube([x, 0.06, z], [x, 1.5, z], 0.03, 0.03, 6, OAK); m.tube([x, 0.22, z], [x, 1.1, z], 0.36, 0.2, 10, c); m.tube([x, 1.1, z], [x, 1.3, z], 0.21, 0.07, 10, lit(c, 1.1)); m.tube([x, 0.18, z], [x, 0.32, z], 0.4, 0.38, 10, PAPER); m.tube([x, 1.12, z], [x, 1.24, z], 0.25, 0.17, 10, PAPER); for (let i = 0; i < 6; i++) m.box(x + Math.cos(i * 1.05) * 0.36, 0.22, z + Math.sin(i * 1.05) * 0.36, 0.03, 0.06, 0.03, INK); m.soft(x, 1.52, z, 0.06, 0.06, 0.06, GOLD, r) },
  chair(m, x, z) { m.box(x - 0.26, 0.38, z - 0.24, 0.52, 0.09, 0.48, RED); for (const [a, b] of [[-0.26, -0.24], [0.2, -0.24], [-0.26, 0.18], [0.2, 0.18]]) m.box(x + a, 0, z + b, 0.06, 0.4, 0.06, GOLD); m.box(x - 0.27, 0.42, z - 0.28, 0.54, 0.7, 0.07, GOLD); m.box(x - 0.21, 0.5, z - 0.22, 0.42, 0.54, 0.03, RED); m.box(x - 0.17, 0.47, z - 0.1, 0.24, 0.05, 0.2, PAPER) },
  screen(m, x, z, v) { for (let i = 0; i < 3; i++) { const u = x - 0.45 + i * 0.3, w = z + (i % 2) * 0.12; m.box(u, 0.08, w, 0.28, 1.4, 0.05, lit(CLINIC, 0.9 + (i % 2) * 0.12)); m.box(u, 0.04, w - 0.01, 0.03, 1.5, 0.07, IRON); m.box(u + 0.25, 0.04, w - 0.01, 0.03, 1.5, 0.07, IRON) } if (v > 0.5) m.box(x - 0.1, 1.2, z + 0.18, 0.3, 0.3, 0.03, RED) },
  cauldron(m, x, z, _, r) { m.soft(x, 0.42, z, 0.42, 0.36, 0.42, IRON, r); m.tube([x, 0.66, z], [x, 0.76, z], 0.36, 0.4, 14, lit(IRON, 1.3)); m.tube([x, 0.76, z], [x, 0.765, z], 0.34, 0.34, 14, hex('#8a9a5a')); for (let i = 0; i < 3; i++) { const a = i * 2.09 + 0.5; m.tube([x + Math.cos(a) * 0.26, 0.2, z + Math.sin(a) * 0.26], [x + Math.cos(a) * 0.34, 0, z + Math.sin(a) * 0.34], 0.05, 0.04, 5, INK) } bone(m, [x + 0.08, 0.7, z], [x + 0.3, 1.2, z - 0.04], 0.04, BONE, r) },
  // To the King, from everybody, every week, for three hundred years.
  cards(m, x, z, v) { m.tube([x, 0, z], [x, 0.06, z], 0.3, 0.26, 10, OAK); m.tube([x, 0.06, z], [x, 1.55, z], 0.035, 0.035, 6, OAK); for (let y = 0; y < 3; y++) { m.box(x - 0.42, 0.34 + y * 0.42, z + 0.05, 0.84, 0.04, 0.09, OAK); for (let i = 0; i < 2; i++) card(m, x - 0.21 + i * 0.42, 0.38 + y * 0.42, z + 0.09, y * 2 + i + Math.floor(v * 7)) } },
  candles(m, x, z, _, r, s) { candles(m, x, z, r, s, GOLD, 9) },
  // Whoever leaves in good health leaves these behind. Nobody has asked how they left.
  crutches(m, x, z, v, r) { m.box(x - 0.42, 0, z - 0.26, 0.84, 0.1, 0.4, OAK); m.box(x - 0.44, 1.02, z - 0.28, 0.88, 0.07, 0.07, GOLD); for (let i = 0; i < 4; i++) { const u = x - 0.3 + i * 0.2, h = 1.2 + r() * 0.35, w = (v - 0.5) * 0.1; for (const k of [-0.05, 0.05]) m.tube([u, 0.1, z + 0.02], [u + k + w, h, z - 0.16], 0.02, 0.022, 5, lit(OAK, 1.5)); m.box(u + w - 0.12, h, z - 0.2, 0.24, 0.07, 0.08, RED); m.box(u + w * 0.6 - 0.06, h * 0.62, z - 0.1, 0.12, 0.035, 0.04, lit(OAK, 1.2)) } },
  // Drafts of the announcement. None of them has been found suitable.
  letters(m, x, z, v, r) { m.box(x - 0.46, 0.56, z - 0.28, 0.92, 0.07, 0.58, OAK); for (const k of [-1, 1]) m.box(x + k * 0.34 - 0.1, 0, z - 0.24, 0.2, 0.56, 0.5, lit(OAK, 0.8)); for (let i = 0; i < 4 + v * 5; i++) m.box(x - 0.36 + (i % 2) * 0.03, 0.63 + i * 0.03, z - 0.14, 0.24, 0.025, 0.32, lit(PAPER, 0.86 + r() * 0.14)); m.box(x + 0.02, 0.63, z - 0.12, 0.3, 0.01, 0.34, PAPER); for (let i = 0; i < 4; i++) m.box(x + 0.06, 0.642, z - 0.06 + i * 0.06, 0.2, 0.004, 0.02, i === 1 ? RED : INK); for (let i = 0; i < 5; i++) m.soft(x - 0.45 + r() * 0.9, 0.06, z + 0.3 + r() * 0.18, 0.07, 0.06, 0.07, PAPER, r, 0.5) },
  palm(m, x, z, v, r) { m.tube([x, 0, z], [x, 0.36, z], 0.2, 0.28, 10, hex('#8a5a78')); m.tube([x, 0.36, z], [x, 0.38, z], 0.24, 0.24, 10, INK); m.tube([x, 0.36, z], [x + 0.04, 0.95, z], 0.05, 0.035, 6, OAK); for (let i = 0; i < 7; i++) { const a = i * 0.9 + v * 4, u = Math.cos(a), w = Math.sin(a), c = lit(hex('#8a7a4a'), 0.8 + r() * 0.4); m.tube([x + 0.04, 0.95, z], [x + 0.04 + u * 0.26, 1.08, z + w * 0.26], 0.03, 0.045, 4, c); m.tube([x + 0.04 + u * 0.26, 1.08, z + w * 0.26], [x + 0.04 + u * 0.42, 0.72, z + w * 0.42], 0.045, 0.01, 4, c) } },
  barrel(m, x, z) { m.tube([x, 0, z], [x, 0.4, z], 0.28, 0.36, 12, OAK); m.tube([x, 0.4, z], [x, 0.8, z], 0.36, 0.28, 12, lit(OAK, 1.1)); for (const y of [0.12, 0.62]) m.tube([x, y, z], [x, y + 0.06, z], 0.34, 0.35, 12, IRON); m.tube([x, 0.8, z], [x, 0.81, z], 0.24, 0.24, 12, lit(OAK, 0.7)) },
  bones(m, x, z, _, r) { for (let j = 0; j < 5; j++) for (let i = 0; i < 5 - j; i++) bone(m, [x - 0.32 + i * 0.16 + j * 0.08, 0.07 + j * 0.13, z - 0.3], [x - 0.32 + i * 0.16 + j * 0.08, 0.07 + j * 0.13, z + 0.3], 0.05, lit(BONE, 0.84 + r() * 0.2), r); skull(m, x, 0.68, z + 0.04, 0.95, r) },
  guest(m, x, z, v, r) { THINGS.chair(m, x, z, v, r, null!); person(m, x, z - 0.02, [RED, hex('#4a6a96'), hex('#4f8a6a'), hex('#8a5a96')][Math.floor(v * 4)], r, true, v > 0.4); m.box(x - 0.1, 0.62, z + 0.18, 0.2, 0.16, 0.02, PAPER) },
  // Laid three hundred years ago, for they are all on a diet.
  table(m, x, z, v, r) {
    m.box(x - 0.5, 0.56, z - 0.42, 1, 0.07, 0.84, PAPER); m.box(x - 0.5, 0.3, z + 0.42, 1, 0.3, 0.02, lit(PAPER, 0.92)); m.box(x - 0.5, 0.3, z + 0.435, 1, 0.03, 0.01, RED); m.box(x - 0.44, 0, z - 0.36, 0.88, 0.56, 0.7, lit(OAK, 0.5))
    m.tube([x - 0.05, 0.63, z + 0.12], [x - 0.05, 0.65, z + 0.12], 0.19, 0.2, 12, lit(GOLD, 1.1))
    if (v > 0.7) { m.soft(x - 0.05, 0.75, z + 0.12, 0.15, 0.1, 0.11, hex('#9a6a4a'), r); for (const k of [-1, 1]) bone(m, [x - 0.05 + k * 0.1, 0.75, z + 0.18], [x - 0.05 + k * 0.2, 0.84, z + 0.22], 0.02, BONE, r) } else if (v > 0.4) { for (let i = 0; i < 3; i++) m.tube([x - 0.05, 0.65 + i * 0.09, z + 0.12], [x - 0.05, 0.73 + i * 0.09, z + 0.12], 0.16 - i * 0.045, 0.16 - i * 0.045, 12, i % 2 ? BLUSH : hex('#e8d8c0')); m.soft(x - 0.05, 0.94, z + 0.12, 0.035, 0.035, 0.035, RED, r) } else for (let i = 0; i < 5; i++) m.soft(x - 0.05 + Math.cos(i * 1.26) * 0.08, 0.71 + (i % 2) * 0.05, z + 0.12 + Math.sin(i * 1.26) * 0.07, 0.065, 0.06, 0.065, [hex('#8a9a4a'), hex('#a84a3a'), hex('#6a4a7a')][i % 3], r)
    m.tube([x + 0.32, 0.63, z + 0.16], [x + 0.32, 0.74, z + 0.16], 0.02, 0.02, 5, GOLD); m.tube([x + 0.32, 0.74, z + 0.16], [x + 0.32, 0.86, z + 0.16], 0.04, 0.07, 8, GOLD); m.tube([x + 0.3, 0.63, z - 0.24], [x + 0.3, 0.94, z - 0.24], 0.03, 0.025, 6, lit(PAPER, 0.9)); for (let i = 0; i < 4; i++) m.tube([x + 0.3, 0.94 - i * 0.02, z - 0.24], [x - 0.02 - i * 0.1, 0.64, z - 0.3 + i * 0.09], 0.004, 0.004, 3, [190, 186, 204])
  },
  armor(m, x, z, _, r) { m.box(x - 0.32, 0, z - 0.3, 0.64, 0.16, 0.6, lit(OAK, 0.8)); const c = hex('#8a8aa4'); for (const s of [-1, 1]) { m.tube([x + s * 0.11, 0.16, z], [x + s * 0.11, 0.68, z], 0.08, 0.09, 7, c); m.tube([x + s * 0.26, 1.12, z], [x + s * 0.28, 0.72, z + 0.06], 0.075, 0.065, 7, c); m.soft(x + s * 0.24, 1.16, z, 0.13, 0.1, 0.13, lit(c, 1.2), r) } m.tube([x, 0.66, z], [x, 1.2, z], 0.17, 0.24, 10, lit(c, 1.05)); m.box(x - 0.04, 0.8, z + 0.2, 0.08, 0.28, 0.03, GOLD); skull(m, x, 1.24, z + 0.02, 1, r); m.tube([x, 1.42, z - 0.02], [x, 1.62, z - 0.02], 0.18, 0.05, 10, lit(c, 1.15)); m.tube([x, 1.6, z - 0.04], [x - 0.02, 1.86, z - 0.14], 0.035, 0.07, 6, RED); m.tube([x + 0.38, 0.16, z + 0.1], [x + 0.38, 1.85, z + 0.1], 0.025, 0.025, 5, OAK); m.tube([x + 0.38, 1.85, z + 0.1], [x + 0.38, 2.1, z + 0.1], 0.07, 0, 4, lit(c, 1.3)) },
  courtier(m, x, z, v, r) { person(m, x, z, [hex('#a84a6a'), hex('#4a6a96'), hex('#4f8a6a'), hex('#b0843a'), hex('#7a5aa6')][Math.floor(v * 5)], r, false, v > 0.3) },
  chart(m, x, z) { m.tube([x - 0.3, 0, z], [x - 0.3, 1.7, z], 0.025, 0.025, 5, IRON); m.tube([x + 0.3, 0, z], [x + 0.3, 1.7, z], 0.025, 0.025, 5, IRON); m.box(x - 0.34, 0.6, z, 0.68, 1.12, 0.04, PAPER); for (let j = 0; j < 5; j++) { const k = 0.2 - j * 0.034, n = j + 1; for (let i = 0; i < n; i++) { const u = x + (i - (n - 1) / 2) * (0.5 / Math.max(2, n)); m.box(u - k / 2, 1.66 - j * 0.2 - k, z + 0.04, k, k * 0.3, 0.01, INK); m.box(u - k / 2, 1.66 - j * 0.2 - k, z + 0.04, k * 0.3, k, 0.01, INK); if (i % 2) m.box(u - k / 2, 1.66 - j * 0.2 - k * 0.3, z + 0.04, k, k * 0.3, 0.01, INK) } } },
  jars(m, x, z, v, r) { m.box(x - 0.44, 0, z - 0.24, 0.88, 0.1, 0.46, OAK); for (const y of [0.42, 0.84, 1.26]) m.box(x - 0.44, y, z - 0.24, 0.88, 0.05, 0.42, OAK); for (const k of [-1, 1]) m.box(x + k * 0.44 - 0.03, 0, z - 0.24, 0.06, 1.62, 0.44, lit(OAK, 0.8)); for (const [n, y] of [0.1, 0.47, 0.89, 1.31].entries()) for (let i = 0; i < 3; i++) if (hash2(i, n, v * 99) > 0.2) jar(m, x - 0.27 + i * 0.27, y, z + 0.02, hash2(n, i, v * 77), r) },
  cabinet(m, x, z, _, r) { m.box(x - 0.42, 0, z - 0.28, 0.84, 1.5, 0.52, CLINIC); m.box(x - 0.46, 1.5, z - 0.32, 0.92, 0.07, 0.6, lit(CLINIC, 0.8)); for (const k of [-1, 1]) { m.box(x + k * 0.2 - 0.18, 0.5, z + 0.24, 0.36, 0.92, 0.02, hex('#5a8a7a')); m.box(x + k * 0.2 - 0.18, 0.08, z + 0.24, 0.36, 0.36, 0.02, lit(CLINIC, 1.08)); m.soft(x + k * 0.05, 0.9, z + 0.28, 0.03, 0.03, 0.03, GOLD, r) } m.box(x - 0.05, 0.14, z + 0.26, 0.1, 0.24, 0.02, GREEN); m.box(x - 0.12, 0.21, z + 0.26, 0.24, 0.1, 0.02, GREEN); skull(m, x, 1.57, z, 0.9, r, false) },
}
