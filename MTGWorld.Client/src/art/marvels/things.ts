import { rng } from '../../world/rng.ts'
import type { SmashKind } from '../../world/marvels/things.ts'
import { Model } from '../models.ts'
import { hex, lit, mix, type RGB } from '../pixels.ts'

// The things that can be broken, as they stand. How wide and how tall each is here is how wide and tall it is to a blow (SMASHABLE).

/** How many different ones there are of a kind; the notes a singing stone can have are its five. */
export const VARIANTS: Record<SmashKind, number> = { crate: 3, barrel: 2, pumpkin: 3, pot: 3, puffball: 2, chime: 5, snowman: 1, egg: 1, hive: 1 }
export const PUMPKIN = hex('#e8862c'), CLAY = [hex('#c0714a'), hex('#a88a6a'), hex('#7a6a8a')] as const, WOOD = hex('#a8743f')
export const chimeColor = (nth: number, region: number): RGB => mix([hex('#8fd8ff'), hex('#a8b8ff'), hex('#d0a0ff'), hex('#ffa8d8'), hex('#ffd0a0')][nth % 5], hex('#ffffff'), region === 8 ? 0.1 : 0.25)

function crate(v: number): Model {
  const m = new Model(), r = rng(v + 3), s = 0.29, h = [0.46, 0.4, 0.5][v], plank = (k: number) => lit(WOOD, 0.88 + r() * 0.24 + k * 0.02), dark = lit(WOOD, 0.62)
  m.box(-s + 0.02, 0, -s + 0.02, s * 2 - 0.04, h, s * 2 - 0.04, lit(WOOD, 0.55))
  for (let i = 0; i < 4; i++) { const x = -s + i * (s / 2) + 0.008; m.box(x, 0.02, s - 0.03, s / 2 - 0.016, h - 0.04, 0.03, plank(i)); m.box(x, h - 0.02, -s, s / 2 - 0.016, 0.03, s * 2, plank(i)); m.box(s - 0.03, 0.02, -s + i * (s / 2) + 0.008, 0.03, h - 0.04, s / 2 - 0.016, plank(i)); m.box(-s, 0.02, -s + i * (s / 2) + 0.008, 0.03, h - 0.04, s / 2 - 0.016, plank(i)) }
  for (const y of [0.02, h - 0.09]) m.box(-s - 0.015, y, s - 0.01, s * 2 + 0.03, 0.07, 0.03, dark)
  for (const x of [-s - 0.015, s - 0.055]) m.box(x, 0, s - 0.008, 0.07, h, 0.034, dark)
  // Which side is up, for whoever can read an arrow.
  const ink = hex('#3a2430')
  if (v === 0) { m.box(-0.02, 0.14, s + 0.002, 0.04, 0.16, 0.01, ink); m.box(-0.07, 0.24, s + 0.002, 0.14, 0.03, 0.01, ink); m.box(-0.045, 0.27, s + 0.002, 0.09, 0.03, 0.01, ink) }
  if (v === 2) { m.box(-0.16, 0.34, -0.1, 0.34, 0.22, 0.24, hex('#d8c59a')); m.box(-0.02, 0.33, -0.11, 0.05, 0.24, 0.26, hex('#b8483c')) }
  return m
}
function barrel(v: number): Model {
  const m = new Model(), wood = v ? hex('#8a5f48') : hex('#a5703c'), iron = hex('#5a5a70')
  m.tube([0, 0, 0], [0, 0.2, 0], 0.22, 0.275, 12, lit(wood, 0.92)); m.tube([0, 0.2, 0], [0, 0.42, 0], 0.275, 0.275, 12, wood); m.tube([0, 0.42, 0], [0, 0.6, 0], 0.275, 0.22, 12, lit(wood, 1.06))
  for (const [y, w] of [[0.1, 0.262], [0.46, 0.274]]) m.tube([0, y, 0], [0, y + 0.055, 0], w, w, 12, iron)
  m.tube([0, 0.56, 0], [0, 0.62, 0], 0.235, 0.225, 12, iron); m.tube([0, 0.6, 0], [0, 0.625, 0], 0.19, 0.19, 12, lit(wood, 0.8))
  m.box(-0.03, 0.27, 0.265, 0.06, 0.06, 0.03, hex('#3a2430'))
  return m
}
function pumpkin(v: number): Model {
  const m = new Model(), r = rng(v + 9), big = [1, 0.86, 1][v], ribs = 8, stem = hex('#6a7a3a')
  for (let i = 0; i < ribs; i++) { const a = (i / ribs) * 6.283 + 0.39, c = lit(PUMPKIN, 0.92 + (i % 2) * 0.12); m.soft(Math.cos(a) * 0.125 * big, 0.18 * big, Math.sin(a) * 0.125 * big, 0.155 * big, 0.18 * big, 0.155 * big, c, r) }
  m.tube([0, 0.32 * big, 0], [0.03, 0.42 * big, 0.02], 0.045, 0.03, 5, stem); m.tube([0.03, 0.41 * big, 0.02], [0.1, 0.42 * big, 0.04], 0.03, 0.025, 5, stem)
  if (v === 2) {
    // Somebody couldn't wait, and it has been smiling since.
    const ink = hex('#4a1f1c'), lamp = hex('#ffcf5a')
    for (const s of [-1, 1]) m.tri([s * 0.1 - 0.045, 0.2, 0.27], [s * 0.1 + 0.045, 0.2, 0.27], [s * 0.1, 0.285, 0.255], lamp, 'glow')
    for (let i = 0; i < 5; i++) m.box(-0.13 + i * 0.055, 0.09 + Math.abs(i - 2) * 0.017, 0.25 - Math.abs(i - 2) * 0.014, 0.042, 0.045, 0.03, i % 2 ? lamp : ink, i % 2 ? 'glow' : 'plain')
  } else { m.tube([0.05, 0.03, 0.2], [0.3, 0.02, 0.27], 0.018, 0.012, 4, stem); m.quad([0.24, 0.05, 0.3], [0.4, 0.03, 0.28], [0.36, 0.09, 0.14], [0.22, 0.09, 0.18], hex('#7a9a44')) }
  return m
}
function pot(v: number): Model {
  const m = new Model(), c = CLAY[v], band = [hex('#f0d8a8'), hex('#5a3a30'), hex('#d8c8f0')][v], n = 10
  const at = v === 1 ? [[0, 0.1], [0.12, 0.2], [0.3, 0.215], [0.42, 0.13], [0.5, 0.1], [0.55, 0.145]] : v === 2 ? [[0, 0.09], [0.2, 0.18], [0.36, 0.19], [0.46, 0.15], [0.5, 0.17]] : [[0, 0.12], [0.1, 0.19], [0.24, 0.22], [0.36, 0.18], [0.42, 0.12], [0.47, 0.17]]
  for (let i = 0; i + 1 < at.length; i++) m.tube([0, at[i][0], 0], [0, at[i + 1][0], 0], at[i][1], at[i + 1][1], n, i === 2 ? mix(c, band, 0.12) : lit(c, 0.9 + i * 0.05))
  const top = at[at.length - 1]
  m.tube([0, top[0], 0], [0, top[0] + 0.012, 0], top[1] * 0.72, top[1] * 0.72, n, hex('#2a1c28'))
  for (let i = 0; i < n; i++) { const a = ((i + 0.5) / n) * 6.283, y = v === 1 ? 0.24 : 0.2, w = v === 1 ? 0.212 : v === 2 ? 0.184 : 0.216; m.box(Math.cos(a) * w - 0.02, y + (i % 2) * 0.035, Math.sin(a) * w - 0.02, 0.04, 0.035, 0.04, band) }
  if (v === 1) for (const s of [-1, 1]) { m.tube([s * 0.11, 0.47, 0], [s * 0.21, 0.4, 0], 0.022, 0.022, 5, c); m.tube([s * 0.21, 0.4, 0], [s * 0.19, 0.3, 0], 0.022, 0.022, 5, c) }
  return m
}
function puffball(v: number): Model {
  const m = new Model(), r = rng(v + 21), skin = v ? hex('#f0dcc8') : hex('#f7ecd8'), w = v ? 0.19 : 0.225
  m.tube([0, 0, 0], [0, 0.1, 0], 0.1, 0.13, 8, lit(skin, 0.84)); m.soft(0, w * 0.95, 0, w, w * 0.86, w, skin, r)
  for (let i = 0; i < 9; i++) { const a = i * 2.4, up = 0.35 + (i % 4) * 0.17, k = Math.sqrt(1 - up * up); m.soft(Math.cos(a) * k * w * 0.98, w * 0.95 + up * w * 0.86, Math.sin(a) * k * w * 0.98, 0.026, 0.018, 0.026, hex('#c89a78'), r) }
  return m
}
function chime(nth: number, region: number): Model {
  const m = new Model(), c = chimeColor(nth, region), tall = 0.8 * (0.72 + nth * 0.16), base = hex('#8a7a86'), r = rng(nth + 31)
  m.soft(0, 0.03, 0, 0.17, 0.07, 0.15, base, r, 0.3)
  // Cut in six sides, the point off the middle, with a small one leaning on it.
  m.tube([0, 0.02, 0], [0.01, tall * 0.7, 0], 0.09, 0.125, 6, c); m.tube([0.01, tall * 0.7, 0], [0.03, tall, 0.01], 0.125, 0, 6, lit(c, 1.12))
  m.tube([0.1, 0.02, 0.05], [0.15, tall * 0.34, 0.08], 0.035, 0.05, 5, lit(c, 0.9)); m.tube([0.15, tall * 0.34, 0.08], [0.165, tall * 0.45, 0.085], 0.05, 0, 5, c)
  m.tube([0.012, tall * 0.2, 0.09], [0.02, tall * 0.62, 0.118], 0.012, 0.016, 4, hex('#ffffff'), 'glow')
  return m
}
export const SNOW = hex('#f4f7ff')
/** down: when he has lost his head. */
function snowman(down: boolean): Model {
  const m = new Model(), r = rng(5), coal = hex('#2a2030'), stick = hex('#6b4a32')
  m.soft(0, 0.24, 0, 0.33, 0.27, 0.31, SNOW, r); m.soft(0, 0.62, 0, 0.23, 0.21, 0.22, lit(SNOW, 1.02), r)
  for (const y of [0.55, 0.66]) m.box(-0.018, y, 0.215, 0.036, 0.036, 0.02, coal)
  for (const s of [-1, 1]) { m.tube([s * 0.2, 0.66, 0], [s * 0.42, 0.8, 0.02], 0.018, 0.012, 4, stick); m.tube([s * 0.36, 0.76, 0.02], [s * 0.42, 0.7, 0.05], 0.011, 0.008, 4, stick); m.tube([s * 0.37, 0.77, 0.02], [s * 0.36, 0.87, 0.02], 0.011, 0.008, 4, stick) }
  if (!down) snowhead(m, 0.93)
  // He is melting, a very little, and hasn't noticed.
  m.tube([0, 0, 0], [0, 0.012, 0], 0.42, 0.4, 12, hex('#9fd0ea'))
  return m
}
export function snowhead(m: Model, y: number): Model {
  const r = rng(6), coal = hex('#2a2030'), scarf = hex('#c8503c')
  m.tube([0, y - 0.13, 0], [0, y - 0.07, 0], 0.18, 0.17, 10, scarf); m.box(0.06, y - 0.28, 0.14, 0.07, 0.18, 0.035, lit(scarf, 0.9))
  m.soft(0, y, 0, 0.165, 0.155, 0.16, SNOW, r)
  m.box(-0.075, y + 0.02, 0.14, 0.035, 0.045, 0.02, coal); m.box(0.045, y + 0.02, 0.14, 0.035, 0.045, 0.02, coal)
  m.tube([0, y - 0.005, 0.14], [0.02, y - 0.02, 0.33], 0.03, 0, 6, hex('#f08a30')); for (let i = 0; i < 4; i++) m.box(-0.06 + i * 0.035, y - 0.065 - (i === 1 || i === 2 ? 0.012 : 0), 0.138, 0.02, 0.02, 0.02, coal)
  m.tube([0, y + 0.12, 0], [0, y + 0.14, 0], 0.2, 0.2, 10, hex('#3a2f4a')); m.tube([0, y + 0.14, 0], [0, y + 0.35, 0], 0.125, 0.135, 10, hex('#3a2f4a')); m.tube([0, y + 0.14, 0], [0, y + 0.19, 0], 0.13, 0.13, 10, hex('#ffb84a'))
  return m
}
function egg(): Model {
  const m = new Model(), r = rng(8), brass = hex('#d8a648'), dark = hex('#8a5f2c')
  m.soft(0, 0.3, 0, 0.215, 0.29, 0.215, brass, r); m.tube([0, 0.24, 0], [0, 0.29, 0], 0.219, 0.222, 14, dark); m.tube([0, 0, 0], [0, 0.05, 0], 0.13, 0.1, 10, dark)
  for (let i = 0; i < 8; i++) { const a = (i / 8) * 6.283; m.box(Math.cos(a) * 0.218 - 0.015, 0.25, Math.sin(a) * 0.218 - 0.015, 0.03, 0.03, 0.03, hex('#fff0b8')) }
  // The key it is wound with, and a small window to see it think.
  m.tube([0.2, 0.36, 0], [0.29, 0.38, 0], 0.02, 0.02, 5, dark); m.box(0.27, 0.32, -0.015, 0.03, 0.13, 0.03, lit(brass, 0.85)); m.tube([0, 0.4, 0.13], [0, 0.41, 0.19], 0.06, 0.055, 8, dark); m.tube([0, 0.405, 0.185], [0, 0.41, 0.195], 0.042, 0.04, 8, hex('#9ff0e0'), 'glow')
  return m
}
/** What comes out of it: legs, a beak, and the lid of the egg for a hat. */
export function chick(step: number): Model {
  const m = new Model(), r = rng(8), brass = hex('#d8a648'), dark = hex('#8a5f2c')
  for (const s of [-1, 1]) { const f = (step ? s : -s) * 0.08; m.tube([s * 0.08, 0.17, 0], [s * 0.09, 0.02, f], 0.017, 0.017, 4, dark); m.box(s * 0.09 - 0.035, 0, f - 0.02, 0.07, 0.02, 0.1, dark) }
  m.soft(0, 0.27, 0, 0.16, 0.14, 0.17, hex('#f2c85a'), r); m.soft(0, 0.42, 0.05, 0.11, 0.1, 0.1, hex('#f7d878'), r); m.tube([0, 0.41, 0.14], [0, 0.4, 0.23], 0.035, 0, 5, hex('#e0702c'))
  for (const s of [-1, 1]) { m.box(s * 0.055 - 0.015, 0.43, 0.13, 0.03, 0.035, 0.02, hex('#2a2030')); m.box(s * 0.15 - 0.02, 0.24, -0.06, 0.04, 0.09, 0.14, brass) }
  m.tube([0, 0.48, 0.03], [0, 0.6, 0.01], 0.13, 0.03, 10, brass); m.box(-0.015, 0.26, -0.26, 0.03, 0.12, 0.03, lit(brass, 0.85)); m.tube([0, 0.32, -0.16], [0, 0.32, -0.25], 0.018, 0.018, 4, dark)
  return m
}
function hive(): Model {
  const m = new Model(), wax = hex('#dba74a'), n = 11, at = [[0, 0.06], [0.08, 0.14], [0.17, 0.18], [0.26, 0.19], [0.35, 0.165], [0.43, 0.11], [0.49, 0.04]]
  for (let i = 0; i + 1 < at.length; i++) m.tube([0, at[i][0], 0], [0, at[i + 1][0], 0], at[i][1], at[i + 1][1] , n, lit(wax, i % 2 ? 0.88 : 1.06))
  m.tube([0.02, 0.17, 0.15], [0.02, 0.17, 0.196], 0.05, 0.045, 8, hex('#3a2418')); m.tube([0, 0.48, 0], [0, 0.6, -0.04], 0.03, 0.05, 5, hex('#6b4a32'))
  return m
}

const made = new Map<string, Model>()
/** The one of a kind, by which of them it is; part is a snowman without his head (1) or his head alone (2), or an egg on its left leg (1) or its right (2). */
export function thingModel(kind: SmashKind, v: number, region: number, part = 0): Model {
  const key = `${kind}/${v}/${kind === 'chime' ? region : 0}/${part}`
  let m = made.get(key)
  if (!m) made.set(key, (m = kind === 'crate' ? crate(v) : kind === 'barrel' ? barrel(v) : kind === 'pumpkin' ? pumpkin(v) : kind === 'pot' ? pot(v) : kind === 'puffball' ? puffball(v) : kind === 'chime' ? chime(v, region) : kind === 'snowman' ? (part === 2 ? snowhead(new Model(), 0.12) : snowman(part === 1)) : kind === 'egg' ? (part ? chick(part - 1) : egg()) : hive()))
  return m
}
