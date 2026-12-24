import { Hurdle, type Area } from '../world/area.ts'
import { hash2, rng } from '../world/rng.ts'
import { Model } from './models.ts'
import { BUILD, COLOR_ACCENT, MOODS } from './palette.ts'
import { hex, lit, mix, Pixels, type RGB } from './pixels.ts'

// A dungeon's stone and what stands in it. x is east, z south, the floor at 0; loose pieces stand at the origin.

const GOLD = hex('#f0c040'), IRON = hex('#4a4450'), DARK = hex('#3d2c26'), BONE = hex('#e4dcc4')
type V3 = [number, number, number]

/** The stone of each land, seen by torchlight. */
export const stoneOf = (region: number): RGB => mix(BUILD[region].stone, hex('#8d8698'), 0.45)

const TALL = 2.1, LOW = 0.42
/** Whether a tile is a wall that shows, and how high: what stands between the viewer and a floor is cut away. */
function wallOf(a: Area, i: number, j: number): number {
  const rock = (u: number, v: number) => u < 0 || v < 0 || u >= a.w || v >= a.h || (a.blocked[v * a.w + u] !== 0 && solid(a, u, v))
  if (!rock(i, j)) return 0
  let near = false
  for (let v = -1; v <= 1; v++) for (let u = -1; u <= 1; u++) if (!rock(i + u, j + v)) near = true
  if (!near) return 0
  if (!rock(i, j - 1)) return LOW
  // The outer corners of a wall that is cut away.
  if ((!rock(i - 1, j - 1) && rock(i - 1, j)) || (!rock(i + 1, j - 1) && rock(i + 1, j))) return LOW
  return TALL
}
const things = new WeakMap<Area, Set<number>>()
/** Rock, that is, and not a pillar, a pot or the like, which stand on a floor. */
function solid(a: Area, i: number, j: number): boolean {
  let on = things.get(a)
  if (!on) {
    const den = a.den!, at = (x: number, y: number) => Math.floor(y) * a.w + Math.floor(x)
    on = new Set([...den.gate, ...den.pots.map(p => p.k), ...den.pillars.map(([x, y]) => at(x, y)), ...den.heaps.map(([x, y]) => at(x, y)), ...a.sites.map(s => at(s.x, s.y))])
    for (let v = 4; v <= 6; v++) for (let u = 6; u <= 14; u++) on.add(v * a.w + u)
    things.set(a, on)
  }
  return !on.has(j * a.w + i)
}
export const isFloor = (a: Area, i: number, j: number) => (a.blocked[j * a.w + i] === 0 || !solid(a, i, j)) && a.hurdle[j * a.w + i] !== Hurdle.Pit

/** One flagstone, sixteen pixels square, of a few kinds. */
export function flagstone(region: number, kind: number): Pixels {
  const p = new Pixels(16, 16), base = lit(stoneOf(region), 0.78), moss = mix(base, MOODS[region].leaf, 0.5), split = kind % 4
  p.rect(0, 0, 16, 16, (x, y) => {
    const n = hash2(x, y, kind * 17 + region)
    if (x === 0 || y === 0 || (split === 1 && x === 8) || (split === 2 && y === 7) || (split === 3 && x === 8 && y < 8)) return n > 0.86 ? moss : lit(base, 0.62)
    if (x === 1 || y === 1) return lit(base, 1.14)
    // A crack here and there, and a stone or two of another color.
    if (kind === 11 && Math.abs(x - 4 - y * 0.6 - (hash2(y, 3) > 0.5 ? 1 : 0)) < 0.7) return lit(base, 0.66)
    const shade = 0.95 + hash2(split === 1 ? x >> 3 : 0, split === 2 ? Math.floor(y / 7) : 0, kind) * 0.14
    return n < 0.07 ? lit(base, 0.86) : n > 0.95 ? lit(base, 1.12) : lit(base, shade)
  })
  return p
}

/** Everything of stone, and whatever never moves. */
export function hallsModel(a: Area): Model {
  const m = new Model(), region = a.region[0], stone = stoneOf(region), den = a.den!, accent = hex(COLOR_ACCENT[region]), r = rng(31)
  for (let j = 0; j < a.h; j++) for (let i = 0; i < a.w; i++) {
    const h = wallOf(a, i, j), v = hash2(i, j, 4)
    if (h) {
      const up = h + (h === TALL ? (v > 0.8 ? 0.16 : v < 0.12 ? -0.22 : 0) : 0), c = lit(stone, 0.86 + v * 0.16)
      m.box(i, -0.4, j, 1, up + 0.4, 1, c, 'brick')
      m.box(i - 0.02, up, j - 0.02, 1.04, 0.1, 1.04, lit(stone, 1.02 + v * 0.1))
      if (h === TALL && j + 1 < a.h && isFloor(a, i, j + 1)) m.box(i, 0, j + 1, 1, 0.14, 0.1, lit(stone, 0.75))
    }
    if (a.hurdle[j * a.w + i] === Hurdle.Pit) {
      const pit = (u: number, w: number) => a.hurdle[(j + w) * a.w + i + u] === Hurdle.Pit, low = -1.7
      const wall = (p: [number, number], q: [number, number]) => {
        m.quad([p[0], low, p[1]], [q[0], low, q[1]], [q[0], -0.5, q[1]], [p[0], -0.5, p[1]], lit(stone, 0.22), 'brick')
        m.quad([p[0], -0.5, p[1]], [q[0], -0.5, q[1]], [q[0], 0, q[1]], [p[0], 0, p[1]], lit(stone, 0.55), 'brick')
      }
      if (!pit(0, -1)) wall([i, j], [i + 1, j])
      if (!pit(-1, 0)) wall([i, j + 1], [i, j])
      if (!pit(1, 0)) wall([i + 1, j], [i + 1, j + 1])
      m.quad([i, low, j + 1], [i + 1, low, j + 1], [i + 1, low, j], [i, low, j], [10, 7, 14])
    }
    if (den.coins.has(j * a.w + i)) for (let n = 0; n < 9; n++) coin(m, i + 0.12 + r() * 0.76, 0.005 + (n % 3) * 0.012, j + 0.12 + r() * 0.76, r)
  }
  for (const [x, z] of den.pillars) {
    m.box(x - 0.42, 0, z - 0.42, 0.84, 0.22, 0.84, lit(stone, 0.92), 'brick')
    const broken = hash2(x, z, 9) > 0.72, h = broken ? 0.9 + hash2(x, z, 2) * 0.5 : 1.75
    for (let i = 0; i < 4; i++) m.tube([x, 0.22 + (i * h) / 4, z], [x, 0.21 + ((i + 1) * h) / 4, z], 0.31 - (i % 2) * 0.015, 0.31 - (i % 2) * 0.015, 9, lit(stone, 1 + (i % 2) * 0.09))
    if (broken) { m.soft(x + 0.55, 0.12, z + 0.35, 0.2, 0.15, 0.17, lit(stone, 0.95), r, 0.35); m.soft(x + 0.05, 0.24 + h, z, 0.24, 0.1, 0.2, stone, r, 0.35) } else m.box(x - 0.4, 0.2 + h, z - 0.4, 0.8, 0.2, 0.8, lit(stone, 1.06), 'brick')
  }
  for (const [x, z] of den.heaps) heap(m, x, z, r, accent)
  for (const t of den.torches) {
    m.box(t.x - 0.05, 0.95, t.y, 0.1, 0.12, 0.2, IRON); m.tube([t.x, 0.9, t.y + 0.17], [t.x, 1.22, t.y + 0.22], 0.035, 0.05, 6, DARK); m.tube([t.x, 1.2, t.y + 0.22], [t.x, 1.27, t.y + 0.23], 0.085, 0.1, 7, IRON)
  }
  // Banners in the color of the land behind her, and either side of the gate.
  for (const [x, z] of [[7, 2], [13, 2], [8.1, 29], [11.9, 29]]) {
    m.box(x - 0.36, 1.86, z, 0.72, 0.07, 0.09, DARK)
    for (let i = 0; i < 6; i++) { const u = x - 0.3 + i * 0.1, low = 0.62 + Math.abs(i - 2.5) * 0.07; m.box(u, low, z + 0.02, 0.1, 1.88 - low, 0.035, i % 5 === 0 ? GOLD : lit(accent, 0.72 + (i % 2) * 0.08)) }
    m.box(x - 0.1, 1.2, z + 0.05, 0.2, 0.2, 0.02, GOLD)
  }
  // Bones of nothing in particular, in the corners.
  for (const [x, z] of [[6.4, 47.5], [14.5, 53], [3.4, 40.6], [17.5, 33.5], [4.3, 21.6]]) { m.tube([x - 0.2, 0.05, z], [x + 0.2, 0.05, z + 0.12], 0.035, 0.035, 5, BONE); m.soft(x - 0.21, 0.05, z, 0.06, 0.05, 0.06, BONE, r); m.soft(x + 0.21, 0.05, z + 0.12, 0.06, 0.05, 0.06, BONE, r); m.tube([x, 0.05, z + 0.25], [x + 0.26, 0.05, z - 0.05], 0.03, 0.03, 5, lit(BONE, 0.9)) }
  return m
}

const coin = (m: Model, x: number, y: number, z: number, r: () => number) => m.tube([x, y, z], [x + (r() - 0.5) * 0.02, y + 0.018, z], 0.062, 0.062, 7, lit(GOLD, 0.85 + r() * 0.35))

/** A drift of gold with something sticking out of it. */
function heap(m: Model, x: number, z: number, r: () => number, accent: RGB) {
  const slope = (d: number) => 0.46 * Math.max(0, 1 - d / 0.62) ** 0.85
  for (let i = 0; i < 5; i++) { const d = 0.62 - i * 0.124; m.tube([x, slope(d), z], [x, slope(d - 0.124), z], d, Math.max(0.001, d - 0.124), 11, lit(GOLD, 0.66 + i * 0.05), 'plain', i * 0.3) }
  for (let i = 0; i < 64; i++) { const a = r() * 6.28, d = 0.74 * Math.sqrt(r()); coin(m, x + Math.cos(a) * d, slope(d) + 0.004, z + Math.sin(a) * d, r) }
  const what = r()
  if (what < 0.3) { m.tube([x - 0.1, 0.3, z], [x - 0.1, 0.52, z], 0.03, 0.03, 6, GOLD); m.tube([x - 0.1, 0.52, z], [x - 0.1, 0.7, z], 0.05, 0.13, 8, lit(GOLD, 1.12)) }
  else if (what < 0.6) { m.box(x + 0.05, 0.3, z - 0.02, 0.07, 0.55, 0.03, hex('#cfd6e2')); m.box(x - 0.05, 0.82, z - 0.03, 0.27, 0.05, 0.05, GOLD); m.box(x + 0.06, 0.86, z - 0.02, 0.05, 0.14, 0.04, DARK) }
  else for (const [u, w, c] of [[-0.2, 0.18, accent], [0.12, 0.3, hex('#d8546a')], [0.3, 0.02, hex('#5fc0a8')]] as const) m.soft(x + u, 0.36 - Math.abs(u) * 0.4, z + w, 0.075, 0.075, 0.075, c, r, 0.35)
}

export function brazierModel(region: number): Model {
  const m = new Model(), stone = stoneOf(region), r = rng(2)
  m.tube([0, 0, 0], [0, 0.12, 0], 0.4, 0.36, 8, lit(stone, 0.9), 'brick'); m.tube([0, 0.12, 0], [0, 0.55, 0], 0.13, 0.16, 8, stone)
  m.tube([0, 0.55, 0], [0, 0.8, 0], 0.2, 0.44, 10, IRON); m.tube([0, 0.8, 0], [0, 0.86, 0], 0.46, 0.46, 10, lit(IRON, 1.25)); m.tube([0, 0.86, 0], [0, 0.865, 0], 0.38, 0.38, 10, [22, 16, 22])
  for (let i = 0; i < 7; i++) m.soft(Math.cos(i * 0.9) * (i ? 0.22 : 0), 0.87, Math.sin(i * 0.9) * (i ? 0.22 : 0), 0.11, 0.08, 0.1, lit(DARK, 0.7 + r() * 0.5), r, 0.35)
  return m
}

export function potModel(region: number): Model {
  const m = new Model(), clay = hex('#b8653f'), band = hex(COLOR_ACCENT[region])
  const rings: [number, number][] = [[0, 0.17], [0.16, 0.29], [0.34, 0.31], [0.5, 0.22], [0.58, 0.15], [0.66, 0.2]]
  for (let i = 0; i < rings.length - 1; i++) m.tube([0, rings[i][0], 0], [0, rings[i + 1][0], 0], rings[i][1], rings[i + 1][1], 10, i === 2 ? mix(clay, band, 0.55) : lit(clay, 0.92 + (i % 2) * 0.12))
  m.tube([0, 0.66, 0], [0, 0.664, 0], 0.16, 0.16, 10, [34, 20, 20])
  return m
}

export function tabletModel(region: number): Model {
  const m = new Model(), stone = lit(stoneOf(region), 1.12)
  m.box(-0.42, 0, -0.16, 0.84, 0.16, 0.34, lit(stone, 0.85), 'brick'); m.box(-0.34, 0.16, -0.08, 0.68, 0.78, 0.16, stone); m.tube([0, 0.94, -0.08], [0, 0.94, 0.08], 0.34, 0.34, 14, stone)
  for (let i = 0; i < 5; i++) { const w = [0.3, 0.46, 0.4, 0.48, 0.26][i]; m.box(-w / 2, 0.98 - i * 0.15, 0.085, w, 0.05, 0.01, lit(stone, 0.5)) }
  return m
}

/** Three tiles of iron bars, from its western end. */
export function gateModel(): Model {
  const m = new Model()
  for (let i = 0; i < 10; i++) { const x = 0.15 + i * 0.3; m.box(x - 0.035, 0, -0.035, 0.07, 1.75, 0.07, IRON); m.tube([x, 1.75, 0], [x, 1.98, 0], 0.06, 0, 4, lit(IRON, 1.3)) }
  for (const y of [0.35, 0.95, 1.5]) m.box(0, y, -0.055, 3, 0.09, 0.11, lit(IRON, 0.85))
  return m
}

/**
 * The dragon, curled up with her chin on her paws, the way a cat lies. Her body breathes and her head moves, so they are
 * apart: the head's own origin is where her neck meets it.
 */
export function dragonModel(region: number): { body: Model; head: Model; neck: V3 } {
  const body = new Model(), head = new Model(), r = rng(8), hide = mix(hex(COLOR_ACCENT[region]), [hex('#d9b25a'), hex('#4a86c8'), hex('#6a4f90'), hex('#c9483a'), hex('#4a9a58'), hex('#b070b8'), hex('#9fc0b8'), hex('#c08a3c'), hex('#b9c2cc')][region], 0.65)
  const pale = mix(hide, hex('#fff0cc'), 0.62), dark = lit(hide, 0.68), horn = hex('#f0e2bc'), web = mix(hide, hex('#ffb08a'), 0.35)
  // The hoard she lies on.
  body.soft(0, -0.05, 0.1, 4.1, 0.36, 1.75, lit(GOLD, 0.82), r, 0.1)
  for (let i = 0; i < 120; i++) { const a = r() * 6.28, d = 0.72 + r() * 0.33; coin(body, Math.cos(a) * 4 * d, Math.max(0.01, 0.34 * (1 - d * d)), 0.1 + Math.sin(a) * 1.7 * d, r) }
  // Hindquarters, back and shoulders, in one long curve.
  body.soft(0.5, 0.95, -0.35, 2.15, 1.15, 1.05, hide, r); body.soft(1.75, 0.85, 0.15, 1.05, 0.95, 0.95, hide, r); body.soft(-1.15, 0.85, -0.1, 1.05, 0.85, 0.9, lit(hide, 1.04), r)
  body.soft(0.45, 0.62, 0.45, 1.75, 0.62, 0.5, pale, r)
  body.soft(1.55, 0.6, 0.85, 0.72, 0.62, 0.5, lit(hide, 1.08), r); body.soft(0.95, 0.24, 1.3, 0.5, 0.2, 0.32, lit(hide, 1.05), r)
  for (let i = 0; i < 3; i++) body.tube([0.62 + i * 0.2, 0.2, 1.52], [0.56 + i * 0.2, 0.1, 1.72], 0.07, 0.01, 5, horn)
  // Neck, coming round to the front.
  const bends: [V3, number][] = [[[-1.5, 1.05, -0.1], 0.62], [[-2.15, 1, 0.15], 0.52], [[-2.55, 0.85, 0.55], 0.45], [[-2.6, 0.68, 0.95], 0.4], [[-2.4, 0.58, 1.25], 0.37]]
  bends.forEach(([p, w], i) => { body.soft(p[0], p[1], p[2], w, w * 0.9, w, lit(hide, 1 + (i % 2) * 0.04), r); if (i) body.tube(bends[i - 1][0], p, bends[i - 1][1] * 0.92, w * 0.95, 9, hide) })
  // Forepaws, for a pillow.
  for (const x of [-2.35, -1.55]) { body.soft(x, 0.2, 1.5, 0.36, 0.2, 0.42, lit(hide, 1.05), r); for (let i = 0; i < 3; i++) body.tube([x - 0.18 + i * 0.18, 0.18, 1.84], [x - 0.19 + i * 0.19, 0.07, 2.02], 0.06, 0.01, 5, horn) }
  // Tail, round the front, thinning to a spade.
  let last: V3 = [2.5, 0.7, 0.2], wide = 0.52
  for (const [p, w] of [[[3, 0.52, 0.65], 0.42], [[3.05, 0.38, 1.2], 0.33], [[2.6, 0.28, 1.65], 0.26], [[1.95, 0.22, 1.88], 0.2], [[1.3, 0.18, 1.98], 0.14], [[0.85, 0.16, 1.96], 0.09]] as [V3, number][]) {
    body.tube(last, p, wide, w, 9, hide); body.soft(p[0], p[1], p[2], w * 1.02, w * 1.02, w * 1.02, hide, r); last = p; wide = w
  }
  body.tri([0.9, 0.2, 1.78], [0.38, 0.22, 1.96], [0.9, 0.2, 2.14], dark); body.tri([0.9, 0.2, 2.14], [0.38, 0.22, 1.96], [0.9, 0.2, 1.78], dark); body.soft(0.78, 0.18, 1.96, 0.2, 0.06, 0.16, dark, r)
  // Spines along her back, tallest in the middle.
  for (const [x, y, z, s] of [[-2.5, 1.3, 0.45, 0.2], [-2.1, 1.48, 0.1, 0.24], [-1.5, 1.68, -0.15, 0.28], [-0.8, 1.86, -0.32, 0.34], [-0.05, 2.02, -0.38, 0.38], [0.7, 2.06, -0.38, 0.38], [1.4, 1.92, -0.25, 0.34], [2.05, 1.62, -0.02, 0.28], [2.65, 1.12, 0.25, 0.22]]) body.tube([x, y - 0.12, z], [x + 0.14, y + s, z - 0.06], s * 0.52, 0, 4, horn)
  // A wing folded against her side: ribs, and the skin between them.
  const root: V3 = [-0.75, 1.72, 0.3], tips: V3[] = [[-0.3, 0.52, 1.02], [0.45, 0.48, 1.08], [1.2, 0.62, 1.12], [1.85, 0.95, 1.05], [2.15, 1.45, 0.75]]
  tips.forEach((t, i) => {
    body.tube(root, t, 0.085, 0.035, 5, dark)
    if (!i) return
    const u = tips[i - 1], sag: V3 = [(t[0] + u[0]) / 2 - 0.06, (t[1] + u[1]) / 2 + 0.16, (t[2] + u[2]) / 2 + 0.03]
    for (const [p, q] of [[u, sag], [sag, t]]) { body.tri(root, p, q, lit(web, i % 2 ? 1 : 0.9)); body.tri(root, q, p, lit(web, 0.7)) }
  })
  body.soft(...root, 0.17, 0.15, 0.15, dark, r); body.tube(root, [-0.95, 2.02, 0.32], 0.06, 0, 5, horn)
  // Her head, chin on paws, facing out into the room.
  const neck: V3 = [-2.35, 0.62, 1.2]
  head.soft(0.18, 0.16, 0.14, 0.55, 0.42, 0.46, lit(hide, 1.06), r); head.soft(0.3, 0.04, 0.6, 0.38, 0.26, 0.42, lit(hide, 1.1), r); head.soft(0.3, -0.1, 0.56, 0.35, 0.17, 0.42, pale, r)
  for (const s of [-1, 1]) {
    head.soft(0.3 + s * 0.15, 0.2, 0.92, 0.085, 0.075, 0.08, lit(hide, 1.18), r); head.soft(0.3 + s * 0.16, 0.2, 0.985, 0.032, 0.032, 0.022, hex('#2a1420'), r)
    // Eyelids, shut, with lashes.
    head.soft(0.22 + s * 0.27, 0.32, 0.44, 0.145, 0.115, 0.13, lit(hide, 1.16), r); head.box(0.22 + s * 0.27 - 0.12, 0.275, 0.555, 0.24, 0.03, 0.03, hex('#2a1420')); head.box(0.22 + s * 0.27 + s * 0.11 - 0.015, 0.23, 0.56, 0.03, 0.06, 0.03, hex('#2a1420'))
    head.soft(0.24 + s * 0.42, 0.08, 0.52, 0.09, 0.06, 0.09, mix(hide, hex('#ff9a8a'), 0.55), r)
    head.tube([0.18 + s * 0.28, 0.46, 0], [0.18 + s * 0.44, 0.8, -0.3], 0.1, 0.055, 6, horn); head.tube([0.18 + s * 0.44, 0.8, -0.3], [0.18 + s * 0.42, 1.04, -0.36], 0.055, 0, 6, lit(horn, 1.06))
    const ear = (a: V3, b: V3, c: V3) => { head.tri(a, b, c, web); head.tri(a, c, b, lit(web, 0.75)) }
    ear([0.18 + s * 0.46, 0.34, 0.1], [0.18 + s * 0.95, 0.5, -0.12], [0.18 + s * 0.48, 0.08, -0.08])
  }
  for (const [y, z] of [[0.58, 0.02], [0.46, 0.34]]) head.tube([0.2, y - 0.06, z], [0.2, y + 0.16, z - 0.1], 0.07, 0, 4, horn)
  return { body, head, neck }
}
