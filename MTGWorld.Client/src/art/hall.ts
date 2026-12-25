import { rng } from '../world/rng.ts'
import { Model } from './models.ts'
import { BUILD, COLOR_ACCENT, MOODS } from './palette.ts'
import { hex, lit, mix, type RGB } from './pixels.ts'

// The great halls of the keeps: one plan in six manners, by the land.

const DARK = hex('#2a2230'), GOLD = hex('#e5b83f'), BONE = hex('#e6dcc4'), IRON = hex('#5a5f6c')
const WALLS = 5.6

interface Manner { wall: RGB; floor: [RGB, RGB]; carpet: RGB; hem: RGB; glow: RGB }
const manner = (region: number): Manner => {
  const b = BUILD[region], own = hex(COLOR_ACCENT[region])
  const floor: [RGB, RGB] = region === 0 ? [hex('#efe6d2'), hex('#d9c9a4')] : region === 1 ? [hex('#7fb4c8'), hex('#5f95ae')] : region === 2 ? [hex('#4a4452'), hex('#3a3342')] : region === 3 ? [hex('#6b463e'), hex('#57352f')] : region === 4 ? [hex('#8a7048'), hex('#7a623d')] : [hex('#9ba1ab'), hex('#7f8691')]
  const carpet = region === 0 ? hex('#b8322e') : region === 1 ? hex('#2f5fae') : region === 2 ? hex('#5a2f78') : region === 3 ? hex('#d08a2c') : region === 4 ? hex('#3f7d3a') : hex('#3f7f78')
  return { wall: mix(b.wall, b.stone, 0.55), floor, carpet, hem: region === 0 || region === 8 ? GOLD : mix(own, [255, 240, 200], 0.4), glow: b.glow }
}

/** The walls, the floor, the windows and the carpet that leads to the dais. */
export function hallShell(region: number, w: number, h: number): Model {
  const m = new Model(), r = rng(region * 31 + 5), { wall, floor, carpet, hem, glow } = manner(region), b = BUILD[region], mid = w / 2, x1 = w - 1
  m.box(-0.5, -0.75, 0, w + 1, 0.25, h + 1.2, lit(MOODS[region].ground[1], 0.95))
  m.box(0.6, -0.55, 0.6, w - 1.2, 0.5, h - 1.25, b.stone, 'brick')
  for (let i = 0; i < 3; i++) m.box(mid - 0.9, -0.5 - i * 0.06, h - 0.55 + i * 0.5, 1.8, 0.06, 0.48, lit(b.stone, 1.05 - i * 0.05))
  for (let y = 1; y < h - 1; y++) for (let x = 1; x < x1; x++) m.box(x, -0.05, y, 0.985, 0.05, 0.985, lit(floor[(x + y) % 2], 0.94 + r() * 0.12))
  // The wall behind, in courses, with a plinth and a cornice.
  m.box(0.6, 0, 0.6, w - 1.2, WALLS, 0.4, wall, 'brick')
  m.box(0.95, 0, 0.98, w - 1.9, 0.5, 0.1, b.stone); m.box(0.95, 0.5, 0.98, w - 1.9, 0.07, 0.14, hem)
  m.box(0.6, WALLS - 0.35, 0.95, w - 1.2, 0.35, 0.16, b.trim); m.box(0.55, WALLS, 0.55, w - 1.1, 0.12, 0.6, lit(b.trim, 0.85))
  // Tall windows, and a round one over the throne.
  for (const x of [3.6, 11.4]) {
    m.box(x - 0.55, 1.3, 1, 1.1, 2.9, 0.06, b.trim); m.box(x - 0.42, 1.42, 1.02, 0.84, 2.6, 0.06, lit(glow, 0.93), 'glow')
    for (const u of [-0.03, -0.31, 0.25]) m.box(x + u, 1.42, 1.06, 0.05, 2.6, 0.05, b.trim); for (const y of [2.1, 2.9, 3.6]) m.box(x - 0.42, y, 1.06, 0.84, 0.05, 0.05, b.trim)
  }
  crest(m, region, mid, 4.15, 1.05)
  // Banners between them.
  for (const x of [1.9, 5.25, 9.75, 13.1]) banner(m, x, 4.75, 1.12, 0.85, 2.5, carpet, hem)
  // The side walls come down towards the front, so as to hide nothing.
  for (const s of [-1, 1]) {
    const inner = s < 0 ? 1 : x1, out = s < 0 ? 0.6 : x1 + 0.4, line: [number, number][] = [[0.6, WALLS], [h * 0.34, WALLS], [h * 0.5, 3.6], [h * 0.7, 1.7], [h - 0.75, 0.6]]
    for (let i = 0; i < line.length - 1; i++) {
      const [za, ha] = line[i], [zb, hb] = line[i + 1], lo = Math.min(inner, out), hi = Math.max(inner, out)
      if (s < 0) m.quad([inner, 0, zb], [inner, 0, za], [inner, ha, za], [inner, hb, zb], wall, 'brick')
      else m.quad([inner, 0, za], [inner, 0, zb], [inner, hb, zb], [inner, ha, za], wall, 'brick')
      m.quad([lo, hb, zb], [hi, hb, zb], [hi, ha, za], [lo, ha, za], b.trim)
    }
    m.box(Math.min(inner, out), 0, h - 0.76, 0.4, 0.6, 0.02, b.trim)
  }
  for (const [x, wide] of [[1, mid - 2.1], [mid + 1.1, w - mid - 2.1]]) { m.box(x, 0, h - 0.98, wide, 0.3, 0.24, wall, 'brick'); m.box(x, 0.3, h - 1, wide, 0.06, 0.28, b.trim) }
  // The carpet.
  m.box(mid - 0.95, 0, 4, 1.9, 0.02, h - 4.9, carpet); for (const u of [-0.95, 0.83]) m.box(mid + u, 0.02, 4, 0.12, 0.01, h - 4.9, hem)
  for (let z = 4.7; z < h - 1.4; z += 1.1) m.box(mid - 0.16, 0.02, z, 0.32, 0.01, 0.32, hem)
  return m
}

/** A cloth that hangs from a rod, with a point at its foot. */
function banner(m: Model, x: number, y: number, z: number, wide: number, long: number, c: RGB, hem: RGB) {
  m.box(x - wide / 2 - 0.08, y, z - 0.03, wide + 0.16, 0.07, 0.07, GOLD)
  const X0 = x - wide / 2, X1 = x + wide / 2, B = y - long
  m.quad([X0, B, z], [X1, B, z], [X1, y, z], [X0, y, z], c); m.tri([X0, B, z], [x, B - 0.4, z], [X1, B, z], c)
  m.box(X0, B, z, 0.07, long, 0.015, hem); m.box(X1 - 0.07, B, z, 0.07, long, 0.015, hem)
  m.tube([x, B + long * 0.52, z], [x, B + long * 0.52, z + 0.03], 0.22, 0.22, 10, hem)
}

/** What hangs over the throne: a sun, a wave in a shell, a skull, a flame, a tree, a wheel. */
function crest(m: Model, region: number, x: number, y: number, r: number) {
  const { glow, hem, carpet } = manner(region), z = 1.02, disc = (far: number, c: RGB, at: number, skin?: 'glow') => m.tube([x, y, z], [x, y, z + at], far, far, 20, c, skin)
  disc(r, BUILD[region].trim, 0.05); disc(r * 0.88, lit(glow, 0.9), 0.08, 'glow')
  const ray = (a: number, near: number, far: number, wide: number, c: RGB, up = 0.12) => { const u = Math.cos(a), v = Math.sin(a); m.tri([x + u * near - v * wide, y + v * near + u * wide, z + up], [x + u * near + v * wide, y + v * near - u * wide, z + up], [x + u * far, y + v * far, z + up], c); m.tri([x + u * near + v * wide, y + v * near - u * wide, z + up], [x + u * near - v * wide, y + v * near + u * wide, z + up], [x + u * far, y + v * far, z + up], c) }
  if (region === 0) { for (let i = 0; i < 16; i++) ray((i / 16) * 6.283, 0.4, i % 2 ? 1.0 : 1.4, 0.12, GOLD); disc(0.45, lit(GOLD, 1.15), 0.16) }
  else if (region === 1) { for (let i = 0; i < 9; i++) ray(0.35 + (i / 8) * 2.44, 0.1, 1.0, 0.1, i % 2 ? hem : hex('#2f6fb8')); m.box(x - 0.5, y - 0.3, z + 0.1, 1, 0.22, 0.06, hem) }
  else if (region === 2) { disc(0.55, BONE, 0.14); m.box(x - 0.28, y - 0.78, z + 0.08, 0.56, 0.4, 0.08, BONE); for (const u of [-0.22, 0.22]) m.tube([x + u, y - 0.02, z + 0.1], [x + u, y - 0.02, z + 0.18], 0.15, 0.15, 8, DARK); for (const u of [-0.18, -0.03, 0.12]) m.box(x + u, y - 0.76, z + 0.17, 0.05, 0.22, 0.02, DARK) }
  else if (region === 3) for (const [u, far, c] of [[-0.42, 0.75, '#c33a1e'], [0.42, 0.75, '#c33a1e'], [-0.2, 1.05, '#e8641f'], [0.22, 1.0, '#e8641f'], [0, 1.35, '#c33a1e'], [0, 0.85, '#ffb03a']] as const) m.tri([x + u - 0.3, y - 0.7, z + 0.12], [x + u + 0.3, y - 0.7, z + 0.12], [x + u, y - 0.7 + far, z + 0.12 + (c === '#ffb03a' ? 0.03 : 0)], hex(c))
  else if (region === 4) { m.box(x - 0.1, y - 0.8, z + 0.1, 0.2, 0.8, 0.06, hex('#5d4527')); for (const [u, v, q] of [[0, 0.35, 0.42], [-0.35, 0.1, 0.33], [0.35, 0.1, 0.33]]) m.tube([x + u, y + v, z + 0.08], [x + u, y + v, z + 0.2], q, q * 0.9, 9, lit(carpet, 1.15)) }
  else { for (let i = 0; i < 10; i++) { const a = (i / 10) * 6.283; m.tube([x + Math.cos(a) * 0.62, y + Math.sin(a) * 0.62, z + 0.1], [x + Math.cos(a) * 0.85, y + Math.sin(a) * 0.85, z + 0.1], 0.1, 0.08, 4, GOLD) } disc(0.66, GOLD, 0.14); disc(0.36, IRON, 0.18); disc(0.14, glow, 0.22, 'glow') }
}

/** The dais with the throne on it, about the spot its lord stands on. */
export function daisModel(region: number): Model {
  const m = new Model(), b = BUILD[region], { carpet, hem, glow } = manner(region), stone = lit(b.stone, 1.08)
  m.box(-2.5, 0, -1.6, 5, 0.18, 2.9, stone, 'brick'); m.box(-2.1, 0.18, -1.6, 4.2, 0.18, 2.5, lit(stone, 1.05), 'brick')
  for (const [y, z] of [[0.13, 1.3], [0.31, 0.9]]) m.box(y < 0.2 ? -2.5 : -2.1, y, z, y < 0.2 ? 5 : 4.2, 0.06, 0.03, hem)
  m.box(-0.95, 0.36, -1, 1.9, 0.02, 1.9, carpet); m.box(-0.95, 0.18, 0.9, 1.9, 0.02, 0.4, carpet)
  // The seat stands well back, as whoever it is for is on their feet.
  const wood = region === 1 ? hex('#7fb0c4') : region === 2 ? BONE : region === 4 ? hex('#6d4f2c') : region === 3 ? DARK : region === 8 ? IRON : hex('#f3ead2'), back = 2.6
  m.box(-0.9, 0.36, -1.55, 1.8, 0.7, 0.8, wood); m.box(-0.78, 1.06, -1.5, 1.56, 0.1, 0.75, carpet)
  m.box(-0.95, 0.36, -1.62, 1.9, back, 0.2, wood); m.box(-0.7, 1.3, -1.44, 1.4, back - 1.15, 0.05, carpet)
  for (const s of [-1, 1]) {
    m.box(s * 0.95 - 0.13, 0.36, -1.6, 0.26, 1.15, 0.9, wood); m.tube([s * 0.95, 0.36 + back, -1.52], [s * 0.95, 0.36 + back + 0.75, -1.52], 0.16, 0, 6, hem)
    if (region === 2) m.tube([s * 0.95, 2.4, -1.5], [s * 1.7, 3.5, -1.5], 0.12, 0.02, 5, BONE)
    if (region === 4) for (const v of [0.8, 1.6, 2.4]) m.tube([s * 1.0, v, -1.45], [s * (1.35 + v * 0.1), v + 0.5, -1.4], 0.09, 0.02, 5, lit(carpet, 1.2))
    if (region === 3) m.box(s * 0.95 - 0.1, 1.5, -0.72, 0.2, 0.05, 0.04, glow, 'glow')
  }
  m.tube([0, 0.36 + back, -1.52], [0, 0.36 + back + 0.3, -1.52], 0.3, 0.18, 8, hem)
  return m
}

/** What holds the roof up, or would. */
export function columnModel(region: number): Model {
  const m = new Model(), b = BUILD[region], { hem, glow } = manner(region), c = region === 2 ? BONE : region === 4 ? hex('#6d5230') : region === 3 ? hex('#6b4038') : lit(b.stone, 1.08)
  m.box(-0.45, 0, -0.45, 0.9, 0.3, 0.9, lit(c, 0.9))
  if (region === 2) for (let i = 0; i < 7; i++) { m.tube([0, 0.3 + i * 0.5, 0], [0, 0.72 + i * 0.5, 0], 0.26, 0.33, 7, lit(c, 0.92 + (i % 2) * 0.1)); m.box(-0.42, 0.62 + i * 0.5, -0.1, 0.84, 0.1, 0.2, lit(c, 0.8)) }
  else if (region === 4) { m.tube([0, 0, 0], [0.05, 2, 0], 0.5, 0.3, 7, c); m.tube([0.05, 2, 0], [0, 3.8, 0], 0.3, 0.34, 7, lit(c, 1.05)); for (let i = 0; i < 6; i++) { const a = i * 1.05; m.tube([0, 3.2, 0], [Math.cos(a) * 0.85, 4.1 + (i % 2) * 0.3, Math.sin(a) * 0.5], 0.12, 0.04, 5, c); m.tube([Math.cos(a) * 0.85, 3.9, Math.sin(a) * 0.5], [Math.cos(a) * 0.85, 4.5, Math.sin(a) * 0.5], 0.42, 0.12, 6, lit(b.spire, 0.9 + (i % 3) * 0.15)) } }
  else if (region === 8) { m.tube([0, 0.3, 0], [0, 3.8, 0], 0.26, 0.26, 8, c); for (const y of [0.9, 1.9, 2.9]) { m.tube([0, y, 0], [0, y + 0.22, 0], 0.44, 0.44, 10, b.spire); m.tube([0, y + 0.3, 0], [0, y + 0.36, 0], 0.29, 0.29, 8, glow, 'glow') } }
  else { m.tube([0, 0.3, 0], [0, 3.75, 0], 0.34, 0.28, region === 3 ? 5 : 10, c, region === 3 ? 'brick' : 'plain'); if (region === 1) for (let i = 0; i < 8; i++) { const a = i * 1.3; m.tube([Math.cos(a) * 0.32, 0.5 + i * 0.4, Math.sin(a) * 0.32], [Math.cos(a + 0.9) * 0.34, 0.95 + i * 0.4, Math.sin(a + 0.9) * 0.34], 0.07, 0.07, 5, hem) } }
  if (region !== 4) { m.box(-0.42, 3.75, -0.42, 0.84, 0.16, 0.84, hem); m.box(-0.5, 3.9, -0.5, 1, 0.28, 1, lit(c, 0.95)) }
  return m
}

export function brazierModel(region: number): Model {
  const m = new Model(), iron = region === 0 || region === 8 ? GOLD : region === 2 ? BONE : IRON
  for (let i = 0; i < 3; i++) { const a = (i / 3) * 6.283 + 0.5; m.tube([Math.cos(a) * 0.3, 0, Math.sin(a) * 0.3], [Math.cos(a) * 0.12, 0.85, Math.sin(a) * 0.12], 0.045, 0.045, 5, iron) }
  m.tube([0, 0.72, 0], [0, 1.02, 0], 0.16, 0.4, 9, iron); m.tube([0, 1.0, 0], [0, 1.05, 0], 0.34, 0.34, 9, lit(manner(region).glow, 0.8), 'glow')
  return m
}
