import * as THREE from 'three'
import { Model } from '../../../../art/models.ts'
import { hex, lit, Pixels, type RGB } from '../../../../art/pixels.ts'
import { type Area, Hurdle } from '../../../../world/area.ts'
import { type Deep, roomAt } from '../../../../world/dungeons/deep.ts'
import { floatAt, type Mark, soundFor, tideOf } from '../../../../world/dungeons/keeps/spire.ts'
import { hash2, rng, type Rng } from '../../../../world/rng.ts'
import type { Stage, Style } from '../frame.ts'

// The Tidal Spire: a parliament in a lighthouse that the sea has the run of. Sea-green tiles, brass, oak benches that float, and one
// sheet of water under all of it, which rises and falls everywhere at once. Whatever has to do with one of its marks wears the
// color of that mark, and as many waves: one and yellow for low, two and green for middle, three and red for high.

const IVORY = hex('#efe8d6'), AQUA = hex('#a9d3d6'), TEAL = hex('#3b8794'), DEEP = hex('#1d4a5e'), NAVY = hex('#22406e'), BRASS = hex('#dcae4c'), OAK = hex('#8a5c3c'), PAPER = hex('#f4eedc'), INK = hex('#20283a'), CORAL = hex('#ff8a72'), SKIN = hex('#4d7fc4'), PALE = hex('#f2c9c4')
const TINT: RGB[] = [hex('#ffc53a'), hex('#4be38c'), hex('#ff6c80')]
/** How high the water stands at the low mark, and how far apart the marks are. */
const LOWEST = -1.42, APART = 0.68, height = (level: number) => LOWEST + level * APART

/** So many waves, one above the other, of small square stones: lying on a floor or up against something. */
function waves(m: Model, x: number, y: number, z: number, many: number, c: RGB, k: number, flat: boolean, skin: 'glow' | 'plain' = 'glow') {
  for (let n = 0; n < many; n++) for (let i = 0; i < 9; i++) {
    const u = x + (i - 4.5) * k, v = ([0, 1, 2, 1][i % 4] - 1) * k * 0.8 + (n - (many - 1) / 2) * k * 3.6
    if (flat) m.box(u, y, z - v - k / 2, k, 0.02, k * 1.15, c, skin); else m.box(u, y + v - k / 2, z, k, k * 1.15, 0.02, c, skin)
  }
}
/** What floats, from its northwestern corner: planks, and a hull that is painted all the way down, for when it stands out of the water. */
function deck(w: number, h: number, mark: Mark): Model {
  const m = new Model(), c = TINT[mark], r = rng(w * 7 + h + mark), across = w >= h, long = across ? w : h
  m.box(0.12, -2, 0.12, w - 0.24, 1.86, h - 0.24, lit(OAK, 0.62), 'brick'); m.box(0.04, -0.15, 0.04, w - 0.08, 0.12, h - 0.08, lit(OAK, 0.85))
  // Planks across the way one walks.
  for (let i = 0; i < long * 2; i++) { const p = lit(OAK, 1.05 + r() * 0.2), at = 0.06 + i * 0.5, by = i === long * 2 - 1 ? 0.38 : 0.46; if (across) m.box(at, -0.03, 0.06, by, 0.03, h - 0.12, p); else m.box(0.06, -0.03, at, w - 0.12, 0.03, by, p) }
  for (const y of [-0.42, -1.1]) m.box(0.1, y, 0.1, w - 0.2, 0.09, h - 0.2, c)
  const faces = Math.max(1, Math.floor(w / 2))
  for (let i = 0; i < faces; i++) waves(m, ((i + 0.5) / faces) * w, -0.76, h - 0.115, mark + 1, c, 0.055, false)
  for (let i = 0; i < w * 2; i++) m.soft(0.2 + r() * (w - 0.4), -1.25 - r() * 0.5, h - 0.12, 0.07, 0.07, 0.05, lit(IVORY, 0.8), r)
  return m
}
/** Its border and its mark, which shine while it can be walked on and are dull paint while it can't. */
function trim(w: number, h: number, mark: Mark, on: boolean): Model {
  const m = new Model(), c = on ? TINT[mark] : lit(TINT[mark], 0.55), skin = on ? 'glow' : 'plain', long = Math.max(w, h), many = Math.max(1, Math.round(long / 3)), k = Math.min(0.12, Math.min(w, h) * 0.075)
  for (const z of [0.04, h - 0.14]) m.box(0.04, -0.02, z, w - 0.08, 0.045, 0.1, c, skin)
  for (const x of [0.04, w - 0.14]) m.box(x, -0.02, 0.04, 0.1, 0.045, h - 0.08, c, skin)
  for (let i = 0; i < many; i++) { const at = ((i + 0.5) / many) * long; waves(m, w >= h ? at : w / 2, 0.004, w >= h ? h / 2 : at, mark + 1, c, k, true, skin) }
  return m
}
/** Its number, painted by hand, which is to say by the only one it has. */
function nine(m: Model, x: number, y: number, z: number, k: number, c: RGB) { for (const [u, v] of [[-1, 3], [0, 3], [1, 2], [1, 1], [1, 0], [1, -1], [0, 0], [-1, 0], [-2, 1], [-2, 2], [1, -2], [0, -3], [-1, -3]]) m.box(x + u * k, y + v * k, z, k * 1.05, k * 1.05, 0.02, c, 'glow') }
/** What hangs over a wheel: which mark it is for. */
function plate(m: Model, y: number, z: number, mark: Mark) { m.box(-0.42, y, z, 0.84, 0.5, 0.05, BRASS); m.box(-0.37, y + 0.05, z + 0.03, 0.74, 0.4, 0.03, INK); waves(m, 0, y + 0.25, z + 0.06, mark + 1, TINT[mark], 0.044, false) }
function wheel(mark: Mark): { post: Model; round: Model } {
  const post = new Model(), round = new Model(), c = TINT[mark], n = 14, at = (i: number): [number, number, number] => [Math.cos((i / n) * 6.283) * 0.44, Math.sin((i / n) * 6.283) * 0.44, 0]
  post.tube([0, 0, -0.08], [0, 0.12, -0.08], 0.42, 0.38, 12, lit(BRASS, 0.7)); post.tube([0, 0.12, -0.08], [0, 0.95, -0.08], 0.15, 0.12, 10, TEAL); for (const y of [0.3, 0.62]) post.tube([0, y, -0.08], [0, y + 0.07, -0.08], 0.19, 0.19, 10, BRASS)
  post.tube([0, 0.95, -0.16], [0, 0.95, 0.2], 0.11, 0.08, 8, BRASS); for (const x of [-0.3, 0.3]) post.tube([x, 0.02, -0.12], [x, 1.5, -0.12], 0.06, 0.06, 7, TEAL)
  plate(post, 1.48, -0.14, mark)
  for (let i = 0; i < n; i++) round.tube(at(i), at(i + 1), 0.058, 0.058, 6, c)
  for (let i = 0; i < 7; i++) { const [x, y] = at(i * 2); round.tube([0, 0, 0], [x, y, 0], 0.028, 0.028, 5, lit(BRASS, 0.9)); round.soft(x * 1.16, y * 1.16, 0, 0.06, 0.06, 0.06, lit(c, 1.2), rng(i)) }
  round.soft(0, 0, 0.03, 0.1, 0.1, 0.08, BRASS, rng(2))
  return { post, round }
}
/** A hand pump, whose handle goes up and down as long as it holds. */
function pump(): { post: Model; arm: Model } {
  const post = new Model(), arm = new Model(), c = TINT[2]
  post.tube([0, 0, 0], [0, 0.14, 0], 0.44, 0.4, 12, lit(BRASS, 0.7)); post.tube([0, 0.14, 0], [0, 1.05, 0], 0.24, 0.2, 12, c); for (const y of [0.3, 0.86]) post.tube([0, y, 0], [0, y + 0.07, 0], 0.27, 0.27, 12, BRASS)
  post.soft(0, 1.1, 0, 0.23, 0.16, 0.23, BRASS, rng(3)); post.tube([0, 0.66, 0.1], [0, 0.6, 0.44], 0.08, 0.06, 8, BRASS); for (const x of [-0.26, 0.26]) post.tube([x, 0, -0.2], [x, 1.6, -0.2], 0.05, 0.05, 6, TEAL)
  plate(post, 1.56, -0.22, 2)
  arm.tube([-0.12, 0, 0], [0.72, 0.1, 0], 0.045, 0.035, 6, lit(BRASS, 0.85)); arm.tube([0.72, 0.1, -0.14], [0.72, 0.1, 0.14], 0.05, 0.05, 7, c)
  return { post, arm }
}
/** The plug of the whole keep, on a chain. */
function plug(): { post: Model; arm: Model } {
  const post = new Model(), arm = new Model(), c = TINT[0]
  post.tube([0, 0, 0], [0, 0.1, 0], 0.46, 0.42, 14, lit(IVORY, 0.85)); post.tube([0, 0.1, 0], [0, 0.13, 0], 0.32, 0.32, 14, INK); for (const x of [-0.36, 0.36]) post.tube([x, 0, -0.14], [x, 1.55, -0.14], 0.055, 0.055, 7, BRASS); post.tube([-0.36, 1.5, -0.14], [0.36, 1.5, -0.14], 0.05, 0.05, 7, BRASS)
  plate(post, 1.52, -0.16, 0)
  arm.tube([0, 0.02, 0], [0, 0.22, 0], 0.27, 0.2, 14, hex('#c85a4a')); arm.tube([0, 0.22, 0], [0, 0.28, 0], 0.08, 0.08, 8, BRASS); for (let i = 0; i < 8; i++) arm.soft(0, 0.36 + i * 0.13, 0, i % 2 ? 0.07 : 0.025, 0.075, i % 2 ? 0.025 : 0.07, c, rng(i))
  return { post, arm }
}
/** An arm like the Speaker's, carved or alive, from where it stands up, with its suckers to the south; and where it ends. */
function curl(m: Model, at: [number, number, number], c: RGB, pale: RGB, k: number, bend = 1): [number, number, number] {
  const [X, Y, z] = at
  let x = X, y = Y, a = 1.571
  for (let i = 0; i < 9; i++) { const r = (0.2 - i * 0.018) * k, u = x + Math.cos(a) * 0.17 * k, v = y + Math.sin(a) * 0.17 * k; m.tube([x, y, z], [u, v, z], r, r - 0.018 * k, 9, c); if (i > 0 && i < 8) m.soft(u, v, z + r * 0.86, r * 0.42, r * 0.42, 0.04 * k, pale, rng(i)); x = u; y = v; a += (i < 3 ? 0.26 : i < 5 ? -0.5 : -0.62) * bend }
  return [x, y, z + 0.1]
}
function paddle(m: Model, [x, y, z]: [number, number, number], yes: boolean, k: number) {
  m.tube([x, y - 0.12 * k, z], [x, y + 0.2 * k, z], 0.025 * k, 0.025 * k, 5, OAK); m.tube([x, y + 0.36 * k, z - 0.03 * k], [x, y + 0.36 * k, z + 0.03 * k], 0.2 * k, 0.2 * k, 14, yes ? hex('#57c468') : hex('#e0574e'))
  const q = (u: number, v: number) => m.box(x + (u - 0.025) * k, y + (0.36 + v - 0.025) * k, z + 0.032 * k, 0.05 * k, 0.055 * k, 0.012, PAPER)
  if (yes) for (const [u, v] of [[-0.09, 0], [-0.05, -0.04], [-0.01, -0.06], [0.02, -0.02], [0.05, 0.03], [0.09, 0.08]]) q(u, v); else for (let i = -2; i <= 2; i++) { q(i * 0.04, i * 0.04); q(i * 0.04, -i * 0.04) }
}
/** The door that is put to the vote: oak and brass, and all eight arms of the Speaker on it. */
function voteDoor(): Model {
  const m = new Model()
  for (let i = 0; i < 8; i++) m.box(0.02 + i * 0.37, 0, -0.09, 0.355, 1.95, 0.18, lit(OAK, 0.86 + (i % 3) * 0.07)); m.box(0, 1.9, -0.13, 3, 0.13, 0.26, BRASS); m.box(1.46, 0, -0.11, 0.08, 1.9, 0.22, lit(BRASS, 0.8))
  for (const s of [-1, 1]) {
    const z = (k: number) => (s > 0 ? 0.09 + k : -0.09 - k)
    m.tube([1.5, 1.05, z(0)], [1.5, 1.05, z(0.07)], 0.3, 0.27, 16, BRASS); for (const e of [-1, 1]) m.box(1.5 + e * 0.11 - 0.035, 1.05, Math.min(z(0.07), z(0.085)), 0.07, 0.08, 0.015, INK)
    for (let i = 0; i < 8; i++) { const a = (i / 8) * 6.283 + 0.39; let u = 1.5 + Math.cos(a) * 0.28, v = 1.05 + Math.sin(a) * 0.28, b = a; for (let j = 0; j < 5; j++) { const p = u + Math.cos(b) * 0.15, q = Math.max(0.06, v + Math.sin(b) * 0.13); m.tube([u, v, z(0.02)], [p, q, z(0.02)], 0.06 - j * 0.009, 0.05 - j * 0.009, 6, lit(BRASS, 1.1)); u = p; v = q; b += Math.cos(a) > 0 ? 0.42 : -0.42 } }
  }
  return m
}
function tickets(): Model { const m = new Model(); m.tube([0, 0, 0], [0, 0.08, 0], 0.26, 0.22, 10, lit(BRASS, 0.7)); m.tube([0, 0.08, 0], [0, 0.8, 0], 0.06, 0.06, 7, TEAL); m.box(-0.22, 0.8, -0.14, 0.44, 0.46, 0.28, hex('#c8484a')); m.box(-0.16, 1.02, 0.14, 0.32, 0.16, 0.02, INK); waves(m, 0, 1.1, 0.16, 1, TINT[0], 0.028, false); m.box(-0.09, 0.62, 0.14, 0.18, 0.3, 0.012, PAPER); m.box(-0.26, 1.26, -0.18, 0.52, 0.06, 0.36, BRASS); return m }
/** What is moved, on its post, with room for three lamps. */
function motion(): Model { const m = new Model(); for (const x of [-0.5, 0.42]) m.box(x, 0, -0.04, 0.08, 1.1, 0.08, lit(OAK, 0.8)); m.box(-0.62, 0.55, 0.02, 1.24, 0.98, 0.06, OAK); m.box(-0.54, 0.62, 0.08, 1.08, 0.5, 0.015, PAPER); for (const [y, l] of [[1.02, 0.86], [0.93, 0.7], [0.84, 0.86], [0.75, 0.5]]) m.box(-l / 2, y, 0.095, l, 0.035, 0.01, INK); m.box(-0.66, 1.5, 0, 1.32, 0.08, 0.12, BRASS); for (const n of [-1, 0, 1]) m.tube([n * 0.34, 1.32, 0.08], [n * 0.34, 1.32, 0.11], 0.13, 0.13, 12, INK); return m }

/** Where in each room the marks are shown on its north wall: how many tiles from the west. */
const GAUGES: Record<string, number> = { gate: 8, waiting: 9.5, well: 11.5, records: 9, drying: 7.5, cloaks: 9.5, ninth: 9.5, jury: 11, gallery: 7.5, robing: 2.5, court: 5.5, clerks: 3, whip: 5.5, chamber: 9.8, pumps: 7.8, committee: 7, tea: 10, basin: 9, trove: 1.5 }
const gauges = (d: Deep) => d.rooms.filter(o => GAUGES[o.name!] !== undefined).map(o => ({ x: o.x0 + GAUGES[o.name!], z: o.y0 }))
function gauge(): Model {
  const m = new Model()
  m.box(-0.46, 0.28, 0, 0.92, 1.66, 0.06, lit(BRASS, 0.8)); m.box(-0.5, 1.9, 0, 1, 0.1, 0.12, BRASS); m.box(-0.5, 0.22, 0, 1, 0.1, 0.12, BRASS)
  for (const n of [0, 1, 2]) { m.box(-0.2, 0.36 + n * 0.51, 0.05, 0.6, 0.46, 0.03, INK); waves(m, 0.1, 0.59 + n * 0.51, 0.08, n + 1, TINT[n], 0.042, false) }
  m.box(-0.38, 0.36, 0.05, 0.1, 1.48, 0.03, [150, 220, 236])
  return m
}

/** The tiles with water under them, whether anything is afloat there or not, and how wide the area is. */
const wet = new WeakMap<Deep, { all: Set<number>; w: number }>()
function waters(d: Deep, area: Area): Set<number> {
  const all = new Set([...area.hurdle.keys()].filter(k => area.hurdle[k] === Hurdle.Pit))
  for (const f of tideOf(d).floats) for (let y = f.y0; y <= f.y1; y++) for (let x = f.x0; x <= f.x1; x++) all.add(y * area.w + x)
  wet.set(d, { all, w: area.w })
  return all
}
const WOODEN = new Set(['records', 'clerks', 'committee', 'tea', 'gallery', 'whip']), CARPETED = new Set(['court', 'chamber']), ALONE = new Set(['ninth', 'trove']), DAMP = new Set(['drying', 'cloaks', 'robing', 'pumps'])

function caustics(): Pixels {
  const p = new Pixels(64, 64)
  p.rect(0, 0, 64, 64, (x, y) => {
    // Repeats at its edges.
    const a = (x / 64) * 6.283, b = (y / 64) * 6.283, v = Math.sin(a * 2 + Math.sin(b * 2) * 1.3) + Math.sin(b * 3 + Math.sin(a * 2 + 2) * 1.2) + Math.sin(a * 2 - b * 2 + Math.sin(b * 3) * 0.6), q = Math.max(0, 1 - Math.abs(v) * 2.2)
    return q > 0.62 ? [170, 232, 226] : q > 0.25 ? [60, 122, 132] : [0, 0, 0]
  })
  return p
}

export const spire: Style = {
  mood: { light: [206, 236, 236], sky: [120, 178, 196], bright: 0.6, fog: [8, 34, 48], haze: 0.14, mote: [190, 240, 250], moteFall: -0.14, motes: 0.7 },
  lantern: ['#fff0cf', 8, 9],
  // Where nobody lives, officially, it is as at the bottom of the sea.
  other: {
    mood: { light: [188, 146, 236], sky: [92, 66, 160], bright: 0.42, fog: [22, 8, 44], haze: 0.12, mote: [255, 170, 236], moteFall: -0.3, motes: 1 },
    at: (d, x, y) => Math.max(0, ...d.rooms.filter(o => ALONE.has(o.name!)).map(o => Math.min(1, 1 - Math.max(o.x0 - x, x - o.x1 - 1, o.y0 - y, y - o.y1 - 1, 0) / 3))),
  },
  floor(p, kind) {
    if (kind >= 6 && kind <= 8) {
      const base = kind === 7 ? hex('#8d6748') : hex('#80593d')
      p.rect(0, 0, 16, 16, (x, y) => { const row = y >> 2, seam = (x + row * 7 + kind * 5) % 16 === 0; return y % 4 === 0 || seam ? lit(base, 0.68) : hash2(x >> 2, y, kind) > 0.86 ? lit(base, 0.88) : hash2(row, kind, 5) > 0.5 ? lit(base, 1.09) : base })
      return
    }
    if (kind === 9 || kind === 11) { p.rect(0, 0, 16, 16, (x, y) => (kind === 9 && (x < 2 || x === 3) ? BRASS : hash2(x, y, kind) > 0.82 ? lit(NAVY, 0.88) : (x + y) % 8 === 0 && (x - y + 16) % 8 === 0 ? lit(NAVY, 1.35) : NAVY)); return }
    if (kind === 3) { p.rect(0, 0, 16, 16, (x, y) => { const q = hash2(x >> 2, y >> 2, 3); return x % 4 === 0 || y % 4 === 0 ? hex('#2a1f46') : q > 0.9 ? hex('#5ad6c8') : q > 0.8 ? hex('#a85aa8') : lit(hex('#54407e'), 0.85 + q * 0.4) }); return }
    const base = hex(kind === 10 ? '#e6dcc0' : kind === 5 ? '#3f7f8c' : kind === 4 ? '#4a8f9a' : kind % 2 ? '#8fc0c4' : '#c9e2dc')
    p.rect(0, 0, 16, 16, (x, y) => (x === 0 || y === 0 ? lit(base, 0.7) : x === 1 || y === 1 ? lit(base, 1.1) : hash2(x, y, kind) > 0.94 ? lit(base, 0.9) : base))
    // Small tiles in the damp rooms, a shell in one stone of the rest now and then, and a stud in those by the water.
    if (kind === 4 || kind === 5) for (let n = 0; n < 16; n++) { p.rect(n, 8, 1, 1, lit(base, 0.74)); p.rect(8, n, 1, 1, lit(base, 0.74)) }
    if (kind === 2) { p.ellipse(8, 8, 5, 4.6, (x, y) => (x % 2 ? lit(CORAL, 1.1) : lit(CORAL, y > 9 ? 0.9 : 1.3))); p.rect(6, 12, 5, 1, lit(CORAL, 0.8)) }
    if (kind === 10) { p.rect(2, 2, 12, 12, lit(base, 1.05)); p.rect(7, 7, 2, 2, lit(BRASS, 0.9)) }
  },
  lay(d, i, j) {
    const o = d.rooms.find(q => i >= q.x0 && i <= q.x1 && j >= q.y0 && j <= q.y1), sea = wet.get(d), name = o?.name ?? ''
    if (sea) for (let v = -1; v <= 1; v++) for (let u = -1; u <= 1; u++) if (sea.all.has((j + v) * sea.w + i + u)) return 10
    if (ALONE.has(name)) return 3
    if (o && CARPETED.has(name) && Math.abs(i - Math.floor(o.x)) < 2) return i < Math.floor(o.x) ? 9 : 11
    if (WOODEN.has(name)) return 6 + Math.floor(hash2(i, j, 21) * 3)
    if (DAMP.has(name)) return 4 + ((i + j) % 2)
    return (i + j) % 2 ? 1 : hash2(i, j, 5) > 0.93 ? 2 : 0
  },
  wall: { side: hex('#8fc3c6'), cap: hex('#e3efe6'), foot: TEAL, tall: 2.2 },
  front(m, x, z, nth, _, s) {
    if (ALONE.has(roomAt(s.d, x + 0.5, z + 0.5)?.name ?? '')) {
      // Rock, what grows on it and shines by itself, and windows on the deep, from which somebody looks in. And whose room it is.
      const c = hex('#4c3a78'); for (let i = 0; i < 4; i++) m.soft(x + 0.14 + i * 0.25, 0.2 + hash2(x, i, 3) * 0.2, z, 0.2, 0.3 + hash2(x, i, 4) * 0.2, 0.1, lit(c, 0.8 + hash2(x, i, 5) * 0.4), rng(nth + i)); m.box(x, 0, z, 1, 2.05, 0.05, c, 'brick')
      if (gauges(s.d).some(g => g.z === z && Math.abs(g.x - x - 0.5) < 1.15)) return
      if (nth % 4 === 1) { m.tube([x + 0.5, 1.25, z], [x + 0.5, 1.25, z + 0.12], 0.46, 0.42, 14, lit(c, 1.5)); m.tube([x + 0.5, 1.25, z + 0.03], [x + 0.5, 1.25, z + 0.13], 0.34, 0.34, 14, hex('#0c1430')); for (const k of [-1, 1]) m.soft(x + 0.5 + k * 0.1, 1.27, z + 0.14, 0.055, 0.07, 0.02, hex('#ffe884'), rng(1)); for (const k of [-1, 1]) m.box(x + 0.485 + k * 0.1, 1.24, z + 0.155, 0.03, 0.06, 0.01, INK) }
      else if (nth % 4 === 3) { nine(m, x + 0.5, 1.2, z + 0.07, 0.1, hash2(x, z, 8) > 0.5 ? hex('#ff8ae0') : hex('#6af0dc')) }
      else for (let i = 0; i < 3; i++) { let u = x + 0.2 + i * 0.3; const h = 0.8 + hash2(x, i, 6) * 0.9, k = hex(i % 2 ? '#4ae0c0' : '#c86af0'); for (let y = 0; y < h; y += 0.2) { const v = u + Math.sin(y * 7 + i * 2 + x) * 0.05; m.tube([u, y, z + 0.1], [v, y + 0.2, z + 0.1], 0.035, 0.028, 5, k, 'glow'); u = v } }
      return
    }
    m.box(x, 0, z, 1, 0.62, 0.05, lit(OAK, 0.92)); m.box(x, 0.62, z, 1, 0.07, 0.09, BRASS); for (const u of [0.08, 0.54]) m.box(x + u, 0.12, z + 0.04, 0.38, 0.4, 0.03, lit(OAK, 1.12))
    if (gauges(s.d).some(g => g.z === z && Math.abs(g.x - x - 0.5) < 1.15)) return
    const at = nth % 6
    if (at === 0) { m.box(x + 0.3, 0, z, 0.4, 1.94, 0.16, IVORY); m.box(x + 0.22, 1.88, z, 0.56, 0.16, 0.24, lit(IVORY, 1.05)); for (let i = -2; i <= 2; i++) m.tri([x + 0.5, 1.62, z + 0.17], [x + 0.5 + i * 0.1 + 0.05, 1.86, z + 0.17], [x + 0.5 + i * 0.1 - 0.05, 1.86, z + 0.17], lit(CORAL, 1 + (i & 1) * 0.2)) }
    else if (at === 2 || at === 4) {
      // A porthole, with the sea behind it.
      m.tube([x + 0.5, 1.32, z], [x + 0.5, 1.32, z + 0.09], 0.42, 0.4, 16, BRASS); m.tube([x + 0.5, 1.32, z + 0.02], [x + 0.5, 1.32, z + 0.1], 0.3, 0.3, 16, hex('#3aa6c8'), 'glow'); m.soft(x + 0.38, 1.4, z + 0.09, 0.05, 0.05, 0.02, hex('#c8f4ff'), rng(nth)); m.soft(x + 0.6, 1.24, z + 0.1, 0.09, 0.045, 0.02, nth % 4 ? CORAL : BRASS, rng(nth)); m.tri([x + 0.68, 1.24, z + 0.11], [x + 0.76, 1.18, z + 0.11], [x + 0.76, 1.3, z + 0.11], nth % 4 ? CORAL : BRASS)
      if (at === 2) s.light(x + 0.5, 1.3, z + 0.9, 6, '#8fe8ff')
    // One of the eight, in oils.
    } else if (nth % 12 === 5) { m.box(x + 0.14, 0.8, z, 0.72, 1.1, 0.06, BRASS); m.box(x + 0.21, 0.87, z + 0.04, 0.58, 0.96, 0.03, DEEP); curl(m, [x + 0.42, 0.87, z + 0.06], SKIN, PALE, 0.6) }
  },
  stand(m, what, x, z, v, r, s) { (THINGS[what] ?? THINGS.coral)(m, x, z, v, r, s) },
  holes: waters,
  hole: { side: hex('#5fa9b2'), floor: hex('#123a4c'), down: 1.9 },
  fountain: { stone: hex('#dfe4d6'), water: '#7ae6ff' },
  fit(s) {
    const { d, area, kit, still } = s, { group } = kit, t = tideOf(d), { all, w } = wet.get(d)!, tint = (n: number) => `rgb(${TINT[n].join()})`
    // The marks, as stripes along the sides of every basin.
    for (const k of all) if (!all.has(k - w)) for (const n of [0, 1, 2]) still.box(k % w, height(n) - 0.02, Math.floor(k / w), 1, 0.07, 0.03, TINT[n], 'glow')
    const decks = t.floats.map(f => { const w = f.x1 - f.x0 + 1, h = f.y1 - f.y0 + 1, g = s.put(deck(w, h, f.mark), f.x0, f.y0), trims = [false, true].map(on => { const q = new THREE.Group(); kit.add(trim(w, h, f.mark, on), q); g.add(q); return q }); return { f, g, trims } })
    const wheels = t.wheels.filter(o => o.how === 'wheel').map(o => {
      const { post, round } = wheel(o.mark), g = s.put(post, o.site.x, o.site.y, o.site), q = new THREE.Group(), note = new THREE.Group()
      q.position.set(0, 0.95, 0.22); kit.add(round, q, o.site); g.add(q)
      s.light(o.site.x, 1.5, o.site.y + 0.9, 6, tint(o.mark), () => (o.desk && o.mark === 1 && !t.green ? 0 : t.mark === o.mark ? 0.35 : 1))
      // One that is with a committee has a note on it.
      if (o.desk && o.mark === 1) { const n = new Model(); n.box(-0.24, 0.72, 0.3, 0.48, 0.42, 0.015, PAPER); for (const [y, l] of [[1.03, 0.36], [0.95, 0.28], [0.87, 0.36], [0.79, 0.2]]) n.box(-l / 2, y, 0.318, l, 0.03, 0.008, INK); kit.add(n, note, o.site); g.add(note) }
      return { o, q, note }
    })
    const pumps = t.wheels.filter(o => o.how !== 'wheel').map(o => { const { post, arm } = o.how === 'pump' ? pump() : plug(), g = s.put(post, o.site.x, o.site.y, o.site), a = new THREE.Group(); a.position.y = o.how === 'pump' ? 1.14 : 0.1; kit.add(arm, a, o.site); g.add(a); s.light(o.site.x, 1.5, o.site.y + 0.9, 7, tint(o.mark)); return { o, a } })
    const ayes = t.ayes.map(a => {
      const urn = new Model(), arm = new Model(); urn.tube([0, 0, 0], [0, 0.42, 0], 0.27, 0.36, 12, NAVY); urn.tube([0, 0.42, 0], [0, 0.5, 0], 0.4, 0.4, 12, BRASS)
      paddle(arm, curl(arm, [0, 0, 0], SKIN, PALE, 1), true, 1.15)
      const g = s.put(urn, a.site.x, a.site.y, a.site), q = new THREE.Group(); q.position.y = 0.4; kit.add(arm, q, a.site); g.add(q)
      s.light(a.site.x, 1.6, a.site.y + 0.8, 9, '#8affa0', () => (a.up ? 1.2 : 0.25))
      return { a, q }
    })
    // The motion, with a lamp for every aye, and the same again over the door.
    const board = area.sites.find(o => o.piece === 'motion')!, { vote } = t, lamps: { g: THREE.Object3D; n: number }[] = [], beam = new Model()
    s.put(motion(), board.x, board.y, board)
    beam.box(vote.x + 0.72, 2, vote.y - 1.6, 0.36, 0.14, 3.2, lit(OAK, 0.9))
    for (const n of [0, 1, 2]) {
      const small = new Model(), large = new Model(), at = vote.y + (n - 1) * 0.9
      small.tube([0, 0, 0], [0, 0, 0.03], 0.1, 0.1, 12, hex('#5cff8a'), 'glow'); large.tube([0, 0, 0], [0, 0.16, 0], 0.13, 0.13, 10, hex('#5cff8a'), 'glow'); large.tube([0, 0.16, 0], [0, 0.25, 0], 0.13, 0.04, 10, hex('#b8ffc8'), 'glow')
      beam.tube([vote.x + 0.9, 2.14, at], [vote.x + 0.9, 2.2, at], 0.17, 0.15, 10, BRASS); beam.tube([vote.x + 0.9, 2.2, at], [vote.x + 0.9, 2.36, at], 0.11, 0.11, 10, INK)
      lamps.push({ g: s.put(small, board.x + (n - 1) * 0.34, board.y + 0.11, undefined, 1.32), n }, { g: s.put(large, vote.x + 0.9, at, undefined, 2.2), n })
    }
    kit.add(beam); s.gate(vote, voteDoor()); s.light(vote.x + 1.4, 1.6, vote.y, 9, '#ffe0a0')
    // Its rug, which has nine arms on it, and one of them in gold.
    for (const o of d.rooms.filter(q => q.role === 'lodger')) {
      const m = new Model(), z = o.y + 0.9, disc = (u: number, v: number, y: number, r: number, c: RGB) => m.tube([o.x + u, 0, z + v], [o.x + u, y, z + v], r, r, 16, c)
      m.tube([o.x, 0, z], [o.x, 0.012, z], 4.1, 4.1, 40, hex('#ff8ae0')); m.tube([o.x, 0, z], [o.x, 0.02, z], 3.95, 3.95, 40, hex('#2b1c52'))
      for (let i = 0; i < 9; i++) { let a = (i / 9) * 6.283 + 1.571, u = Math.cos(a) * 0.8, v = Math.sin(a) * 0.8; for (let j = 0; j < 17; j++) { disc(u, v, 0.03 + i * 0.001, 0.36 - j * 0.017, i ? hex('#5a7fd8') : BRASS); if (j % 3 === 1) disc(u, v, 0.045, 0.1, i ? PALE : PAPER); u += Math.cos(a) * 0.2; v += Math.sin(a) * 0.2; a += j < 8 ? 0.05 : 0.24 } }
      disc(0, 0, 0.05, 1.05, hex('#6a8fe4')); for (const k of [-1, 1]) { disc(k * 0.36, 0.1, 0.06, 0.22, PAPER); disc(k * 0.36, 0.14, 0.07, 0.1, INK) }
      kit.add(m); for (const k of [-1, 1]) { s.light(o.x + k * 4, 1.8, o.y - 2, 11, '#ff8ae8'); s.light(o.x + k * 4.5, 1.6, o.y + 3, 9, '#6af0e0') }
    }
    for (const o of s.sites('tickets')) s.put(tickets(), o.x, o.y, o)
    const boards = gauges(d), point = new Model(), m4 = new THREE.Matrix4(); for (const g of boards) s.put(gauge(), g.x, g.z)
    point.box(-0.44, -0.05, 0, 0.22, 0.1, 0.06, lit(CORAL, 0.9)); point.tri([-0.22, -0.09, 0.05], [-0.1, 0, 0.05], [-0.22, 0.09, 0.05], CORAL)
    const points = s.many(point, boards.length)
    // One sheet of water under everything, and as far as one can see around the keep, and the light off it on every floor.
    const light = kit.keep(new THREE.CanvasTexture(caustics().canvas()))
    light.wrapS = light.wrapT = THREE.RepeatWrapping; light.magFilter = THREE.NearestFilter; light.colorSpace = THREE.SRGBColorSpace
    const plane = (more: THREE.MeshBasicMaterialParameters, k: number, past: number) => { const W = area.w + past * 2, H = area.h + past * 2, g = kit.keep(new THREE.PlaneGeometry(W, H)), uv = g.getAttribute('uv'), stuff = kit.keep(new THREE.MeshBasicMaterial({ transparent: true, depthWrite: false, ...more })); for (let i = 0; i < uv.count; i++) uv.setXY(i, uv.getX(i) * W * k, uv.getY(i) * H * k); g.rotateX(-Math.PI / 2); const m = new THREE.Mesh(g, stuff); m.position.set(area.w / 2, 0, area.h / 2); m.renderOrder = 2; group.add(m); return { m, stuff } }
    const sea = plane({ color: '#1c86a8', opacity: 0.62 }, 1, 40), shine = plane({ map: light, blending: THREE.AdditiveBlending, opacity: 0.5 }, 0.2, 40), over = plane({ map: light, blending: THREE.AdditiveBlending, opacity: 0.1 }, 0.2, 0)
    sea.m.renderOrder = 1; over.m.position.y = 0.035
    // One of the eight looks out of the water now and then, and has a view on the matter.
    const open = (k: number) => all.has(k) && !floatAt(t, (k % w) + 0.5, Math.floor(k / w) + 0.5), spots = [...all].filter(k => [0, -1, 1, -w, w].every(o => open(k + o))).map(k => ({ x: (k % w) + 0.5, z: Math.floor(k / w) + 0.5 }))
    const views = [true, false].map(yes => { const m = new Model(), g = new THREE.Group(); paddle(m, curl(m, [0, 0, 0], SKIN, PALE, 0.95), yes, 1); kit.add(m, g); group.add(g); g.visible = false; return g })
    let up = 0, since = 0, who = 0, at = spots[0], shown = t.level
    return {
      frame(sim, clock, dt) {
        const p = sim.player, ease = (k: number) => 1 - Math.exp(-dt * k)
        shown += (t.level - shown) * ease(14)
        const y = height(shown) + Math.sin(clock * 1.3) * 0.015
        sea.m.position.y = y; shine.m.position.y = y + 0.015; over.stuff.opacity = 0.04 + shown * 0.025 + (t.rests ? 0 : 0.1)
        light.offset.set(clock * 0.017, Math.sin(clock * 0.3) * 0.05 + clock * 0.011)
        decks.forEach(({ f, g, trims }, i) => { const flush = soundFor(t, f.mark), to = flush ? 0 : Math.max(-1.5, (shown - f.mark) * APART) + Math.sin(clock * 1.5 + i) * 0.02; g.position.y += (to - g.position.y) * ease(t.risen ? 2 : 16); trims[0].visible = !flush; trims[1].visible = flush })
        for (const { o, q, note } of wheels) { const k = (sim.time - o.turned) / 1.4; q.rotation.z = k < 1 && k >= 0 ? (o.mark ? 9 : -9) * (1 - k) * (1 - k) : 0; note.visible = !t.green }
        for (const { o, a } of pumps) { const on = t.back !== null && sim.time - o.turned < 7; if (o.how === 'pump') a.rotation.z = on ? Math.sin(clock * 9) * 0.32 : 0.22; else a.position.y += ((on ? 0.55 : 0.1) - a.position.y) * ease(9) }
        for (const { a, q } of ayes) { const k = a.up ? Math.min(1, (sim.time - a.since) / 0.5) : 0; q.rotation.z = a.up ? Math.sin(clock * 2.2) * 0.06 + (1 - k) * 0.9 : 0.95; q.scale.y = a.up ? 0.7 + 0.3 * k : 0.62 + Math.sin(clock * 1.7) * 0.02 }
        const ayesHad = t.ayes.filter(a => a.up).length; for (const o of lamps) o.g.visible = o.n < ayesHad || vote.open
        boards.forEach((b, i) => points.setMatrixAt(i, m4.makeTranslation(b.x, 0.59 + shown * 0.51 + Math.sin(clock * 1.7 + i) * 0.012, b.z + 0.09))); points.instanceMatrix.needsUpdate = true
        since += dt
        const far = Math.hypot(at.x - p.x, at.z - p.y), out = since > 1 && since < 4.4 && far > 1.8 && far < 9 && t.rests
        up += ((out ? 1 : 0) - up) * ease(out ? 5 : 8)
        if (since > 9 && up < 0.03) { since = 0; const near = spots.filter(o => { const q = Math.hypot(o.x - p.x, o.z - p.y); return q > 2.4 && q < 7 }); if (near.length) { at = near[Math.floor(hash2(Math.floor(clock * 7), 3, 1) * near.length)]; who = 1 - who } }
        views.forEach((g, i) => { g.visible = i === who && up > 0.03; if (!g.visible) return; g.position.set(at.x, y - 1.75 * (1 - up), at.z); g.rotation.z = Math.sin(clock * 5) * 0.1 * up; g.rotation.y = Math.sin(clock * 0.7) * 0.3 })
      },
    }
  },
}

type Thing = (m: Model, x: number, z: number, v: number, r: Rng, s: Stage) => void
/** What stands about, by the names the rooms know it by (world/dungeons/keeps/spire.ts). */
const THINGS: Record<string, Thing> = {
  bench(m, x, z) { m.box(x - 0.48, 0.3, z - 0.2, 0.96, 0.07, 0.42, OAK); m.box(x - 0.46, 0.37, z - 0.16, 0.92, 0.06, 0.36, NAVY); m.box(x - 0.48, 0.34, z - 0.27, 0.96, 0.5, 0.07, lit(OAK, 1.12)); m.box(x - 0.48, 0.82, z - 0.28, 0.96, 0.05, 0.1, BRASS); for (const k of [-1, 1]) m.box(x + k * 0.42 - 0.04, 0, z - 0.24, 0.08, 0.34, 0.44, lit(OAK, 0.8)) },
  coral(m, x, z, v, r) { const c = v > 0.6 ? CORAL : hex(v > 0.3 ? '#ffb84a' : '#d86ab0'); m.soft(x, 0.1, z, 0.38, 0.14, 0.34, lit(IVORY, 0.8), r); for (let i = 0; i < 6; i++) { const a = i * 1.05 + v * 3, h = 0.45 + r() * 0.5, u = x + Math.cos(a) * 0.3, w = z + Math.sin(a) * 0.24; m.tube([x + Math.cos(a) * 0.08, 0.1, z + Math.sin(a) * 0.08], [u, h, w], 0.075, 0.05, 6, c); m.tube([u, h, w], [u + Math.cos(a) * 0.06, h + 0.18, w], 0.05, 0.06, 6, lit(c, 1.15)); m.tube([(x + u) / 2, h * 0.6, (z + w) / 2], [u - Math.sin(a) * 0.16, h * 0.86, w + Math.cos(a) * 0.12], 0.045, 0.05, 5, lit(c, 1.08)) } },
  desk(m, x, z, v) { m.box(x - 0.46, 0.58, z - 0.28, 0.92, 0.07, 0.58, OAK); m.box(x - 0.42, 0, z - 0.22, 0.84, 0.58, 0.44, lit(OAK, 0.8)); m.box(x - 0.3, 0.14, z + 0.22, 0.6, 0.32, 0.02, lit(OAK, 1.1)); m.box(x - 0.34, 0.65, z - 0.14, 0.26, 0.05 + v * 0.16, 0.32, PAPER); m.tube([x + 0.12, 0.65, z - 0.1], [x + 0.12, 0.76, z - 0.1], 0.05, 0.04, 7, INK); m.tube([x + 0.12, 0.72, z - 0.1], [x + 0.22, 1.02, z - 0.16], 0.012, 0.035, 4, PAPER); m.tube([x + 0.18, 0.68, z + 0.1], [x + 0.4, 0.68, z + 0.16], 0.02, 0.02, 5, BRASS); m.tube([x + 0.36, 0.63, z + 0.08], [x + 0.4, 0.75, z + 0.22], 0.05, 0.05, 7, lit(OAK, 0.7)) },
  cabinet(m, x, z, v) { const c = hex('#5f8f8a'); m.box(x - 0.34, 0, z - 0.3, 0.68, 1.3, 0.56, c); for (let i = 0; i < 4; i++) { const out = i === Math.floor(v * 4) ? 0.2 : 0; m.box(x - 0.3, 0.06 + i * 0.31, z + 0.26, 0.6, 0.27, 0.03 + out, lit(c, 1.16)); m.box(x - 0.09, 0.17 + i * 0.31, z + 0.29 + out, 0.18, 0.04, 0.03, BRASS); if (out) for (let n = 0; n < 4; n++) m.box(x - 0.26, 0.3 + i * 0.31, z + 0.27 + n * 0.05, 0.52, 0.08, 0.01, PAPER) } m.soft(x + 0.1, 1.33, z, 0.16, 0.05, 0.14, hex('#4f9a6a'), rng(4)) },
  gown(m, x, z, v, r) { const c = v > 0.5 ? NAVY : v > 0.25 ? hex('#7a2f4a') : INK; m.tube([x, 0, z], [x, 0.06, z], 0.26, 0.22, 9, lit(BRASS, 0.7)); m.tube([x, 0.06, z], [x, 1.5, z], 0.03, 0.03, 6, BRASS); m.tube([x, 0.3, z], [x, 1.12, z], 0.36, 0.2, 9, c); m.tube([x, 1.12, z], [x, 1.3, z], 0.2, 0.07, 9, lit(c, 1.15)); for (const k of [-1, 1]) m.tube([x + k * 0.18, 1.1, z], [x + k * 0.34, 0.55, z + 0.08], 0.09, 0.12, 7, lit(c, 1.1)); for (const k of [-0.07, 0.02]) m.box(x + k, 0.9, z + 0.18, 0.05, 0.28, 0.02, PAPER); m.soft(x, 1.52, z, 0.06, 0.06, 0.06, BRASS, r) },
  // It has its back to whoever comes in, as all eight of them do.
  chair(m, x, z, v) { m.box(x - 0.26, 0.4, z - 0.26, 0.52, 0.08, 0.5, NAVY); m.box(x - 0.28, 0.36, z - 0.28, 0.56, 0.05, 0.54, OAK); for (const [a, b] of [[-0.26, -0.26], [0.2, -0.26], [-0.26, 0.2], [0.2, 0.2]]) m.box(x + a, 0, z + b, 0.07, 0.4, 0.07, lit(OAK, 0.8)); m.box(x - 0.28, 0.4, z + 0.18, 0.56, 0.72, 0.08, lit(OAK, 1.1)); m.box(x - 0.14, 0.84, z + 0.26, 0.28, 0.14, 0.015, BRASS); for (let i = 0; i <= Math.floor(v * 3); i++) m.box(x - 0.08 + i * 0.05, 0.87, z + 0.275, 0.025, 0.08, 0.01, INK) },
  clock(m, x, z) { m.box(x - 0.28, 0, z - 0.2, 0.56, 0.4, 0.42, lit(OAK, 0.85)); m.box(x - 0.2, 0.4, z - 0.16, 0.4, 0.8, 0.34, OAK); m.box(x - 0.12, 0.5, z + 0.18, 0.24, 0.6, 0.02, DEEP); m.tube([x, 0.62, z + 0.2], [x, 0.62, z + 0.23], 0.09, 0.09, 10, BRASS); m.box(x - 0.012, 0.66, z + 0.2, 0.024, 0.42, 0.015, BRASS); m.box(x - 0.29, 1.2, z - 0.2, 0.58, 0.6, 0.44, lit(OAK, 1.05)); m.tube([x, 1.5, z + 0.24], [x, 1.5, z + 0.27], 0.22, 0.22, 16, PAPER); m.box(x - 0.012, 1.5, z + 0.275, 0.024, 0.16, 0.01, INK); m.box(x, 1.49, z + 0.275, 0.11, 0.024, 0.01, INK); m.box(x - 0.33, 1.8, z - 0.23, 0.66, 0.08, 0.5, BRASS) },
  // A jellyfish on a pole, which gives a good light.
  lamp(m, x, z, _, r, s) { m.tube([x, 0, z], [x, 0.08, z], 0.26, 0.2, 10, lit(BRASS, 0.75)); m.tube([x, 0.08, z], [x, 1.2, z], 0.045, 0.035, 7, BRASS); m.soft(x, 1.42, z, 0.24, 0.2, 0.24, hex('#c8f6ff'), r); m.tube([x, 1.42, z], [x, 1.62, z], 0.23, 0.04, 12, hex('#8fe4f4'), 'glow'); for (let i = 0; i < 6; i++) { const a = i * 1.047; m.tube([x + Math.cos(a) * 0.16, 1.36, z + Math.sin(a) * 0.16], [x + Math.cos(a) * 0.2, 1.04, z + Math.sin(a) * 0.2], 0.018, 0.008, 4, hex('#a8ecf8'), 'glow') } s.light(x, 1.4, z + 0.5, 11, '#a8f0ff') },
  minutes(m, x, z, v, r) { for (const [a, b, h] of [[-0.18, -0.08, 0.7 + v * 0.7], [0.2, 0.04, 0.35 + v * 0.5], [-0.05, 0.24, 0.18 + v * 0.2]]) for (let n = 0; n * 0.06 < h; n++) { const o = (r() - 0.5) * 0.05, y = n * 0.06; m.box(x + a - 0.17 + o, y, z + b - 0.13 + o, 0.34, 0.05, 0.26, lit(PAPER, 0.84 + r() * 0.16)); if (n % 6 === 5) m.box(x + a - 0.175, y, z + b - 0.135, 0.35, 0.055, 0.27, hex('#c8484a')) } },
  teapot(m, x, z, _, r) { const c = hex('#3f6fb8'); for (const y of [0.2, 0.52]) m.box(x - 0.42, y, z - 0.26, 0.84, 0.06, 0.52, BRASS); for (const [a, b] of [[-0.4, -0.24], [0.35, -0.24], [-0.4, 0.2], [0.35, 0.2]]) m.box(x + a, 0.04, z + b, 0.05, 0.52, 0.05, lit(BRASS, 0.7)); m.soft(x - 0.12, 0.78, z, 0.22, 0.2, 0.2, c, r); m.tube([x + 0.04, 0.76, z], [x + 0.2, 0.92, z], 0.05, 0.03, 6, c); m.soft(x - 0.12, 0.99, z, 0.05, 0.05, 0.05, BRASS, r); for (const a of [0.24, 0.34]) m.tube([x + a, 0.58, z + 0.6 - a * 2], [x + a, 0.68, z + 0.6 - a * 2], 0.05, 0.07, 8, PAPER); for (let i = 0; i < 4; i++) m.tube([x - 0.24 + i * 0.16, 0.26, z], [x - 0.24 + i * 0.16, 0.29, z], 0.1, 0.1, 10, lit(CORAL, 0.9 + i * 0.1)) },
  buoy(m, x, z, _, r) { m.tube([x, 0, z], [x, 0.5, z], 0.3, 0.34, 12, hex('#d84a4a')); m.tube([x, 0.2, z], [x, 0.36, z], 0.335, 0.345, 12, PAPER); m.tube([x, 0.5, z], [x, 1.05, z], 0.2, 0.08, 8, PAPER); m.soft(x, 1.14, z, 0.1, 0.12, 0.1, TINT[0], r); for (let i = 0; i < 10; i++) { const a = i * 0.628, b = a + 0.628; m.tube([x + Math.cos(a) * 0.4, 0.06, z + Math.sin(a) * 0.36], [x + Math.cos(b) * 0.4, 0.06, z + Math.sin(b) * 0.36], 0.05, 0.05, 5, lit(BRASS, 0.8)) } },
  // One of the eight in stone, voting as it always does.
  member(m, x, z, v) { m.box(x - 0.36, 0, z - 0.36, 0.72, 0.36, 0.72, lit(IVORY, 0.9), 'brick'); m.box(x - 0.41, 0.36, z - 0.41, 0.82, 0.08, 0.82, BRASS); paddle(m, curl(m, [x, 0.44, z], lit(AQUA, 0.96), IVORY, 0.92, v > 0.5 ? 1 : -1), v > 0.4, 0.95) },
  umbrellas(m, x, z, v) { m.tube([x, 0, z], [x, 0.55, z], 0.22, 0.27, 10, TEAL); m.tube([x, 0.5, z], [x, 0.57, z], 0.29, 0.29, 10, BRASS); for (let i = 0; i < 4; i++) { const a = i * 1.57 + v, u = Math.cos(a), w = Math.sin(a), c = [NAVY, hex('#c8484a'), hex('#4f9a6a'), INK][i]; m.tube([x + u * 0.08, 0.2, z + w * 0.08], [x + u * 0.18, 0.96, z + w * 0.18], 0.03, 0.085, 6, c); m.tube([x + u * 0.18, 0.96, z + w * 0.18], [x + u * 0.23, 1.2, z + w * 0.23], 0.018, 0.018, 5, OAK) } },
  // A member of its own House. It has eight of them, each of them a sock, and they have never once voted against it.
  sock(m, x, z, v, r) { THINGS.chair(m, x, z, 0, r, null!); const c = [hex('#e05a7a'), hex('#5ac8a0'), hex('#f0b040'), hex('#7a9af0')][Math.floor(v * 4)], q = z + 0.02; m.tube([x, 0.48, q], [x, 1.2, q], 0.13, 0.14, 9, c); for (const y of [0.62, 0.86]) m.tube([x, y, q], [x, y + 0.09, q], 0.142, 0.144, 9, PAPER); m.soft(x, 1.3, q + 0.06, 0.18, 0.17, 0.24, c, r); m.box(x - 0.13, 1.24, q + 0.18, 0.26, 0.025, 0.14, INK); for (const k of [-1, 1]) { m.tube([x + k * 0.09, 1.42, q + 0.12], [x + k * 0.09, 1.42, q + 0.2], 0.055, 0.055, 9, PAPER); m.box(x + k * 0.09 - 0.015, 1.4, q + 0.2, 0.03, 0.04, 0.01, INK) } m.soft(x, 1.5, q - 0.02, 0.16, 0.07, 0.14, PAPER, r) },
  anemone(m, x, z, v, r, s) { m.tube([x, 0, z], [x, 0.45, z], 0.32, 0.22, 10, hex('#8a3a8a')); for (let i = 0; i < 14; i++) { const a = i * 0.449 + v, q = i % 2 ? 0.3 : 0.16, h = 0.8 + r() * 0.3; m.tube([x + Math.cos(a) * 0.14, 0.42, z + Math.sin(a) * 0.14], [x + Math.cos(a) * q, h, z + Math.sin(a) * q], 0.045, 0.03, 5, hex(i % 2 ? '#ff8ae0' : '#ffc0f0'), 'glow') } s.light(x, 1.1, z + 0.4, 10, '#ff9ae8') },
  // Elections, as it holds them. Every vote is for the same one.
  nines(m, x, z, _, r) { m.box(x - 0.36, 0, z - 0.28, 0.72, 0.7, 0.56, hex('#6a3a8a')); m.box(x - 0.4, 0.7, z - 0.32, 0.8, 0.08, 0.64, BRASS); nine(m, x, 0.34, z + 0.285, 0.07, BRASS); for (let i = 0; i < 12; i++) m.box(x - 0.3 + r() * 0.45, 0.78 + i * 0.018, z - 0.24 + r() * 0.3, 0.18, 0.015, 0.13, lit(PAPER, 0.86 + r() * 0.14)); for (let i = 0; i < 6; i++) m.box(x - 0.55 + r() * 0.95, 0.005, z + 0.28 + r() * 0.3, 0.17, 0.012, 0.12, PAPER) },
  // Where one looks into while a wig is put on.
  glass(m, x, z, v, r) { m.box(x - 0.46, 0.5, z - 0.3, 0.92, 0.07, 0.52, OAK); for (const k of [-1, 1]) m.box(x + k * 0.36 - 0.08, 0, z - 0.26, 0.16, 0.5, 0.44, lit(OAK, 0.85)); m.tube([x, 1.12, z - 0.22], [x, 1.12, z - 0.17], 0.42, 0.42, 18, BRASS); m.tube([x, 1.12, z - 0.18], [x, 1.12, z - 0.15], 0.35, 0.35, 18, hex('#b8e8f0')); m.box(x - 0.16, 1.02, z - 0.145, 0.05, 0.28, 0.01, [255, 255, 255]); m.box(x - 0.06, 1.12, z - 0.145, 0.04, 0.2, 0.01, [255, 255, 255]); m.tube([x + 0.24, 0.57, z], [x + 0.24, 0.68, z], 0.1, 0.1, 10, hex('#e8a8b8')); m.soft(x + 0.24, 0.72, z, 0.09, 0.07, 0.09, [255, 255, 255], r); if (v > 0.4) m.soft(x - 0.2, 0.64, z + 0.04, 0.15, 0.08, 0.11, PAPER, r) },
  // What the pumps are for, some of the time.
  boiler(m, x, z, v, r) { m.tube([x, 0, z], [x, 0.14, z], 0.44, 0.42, 14, lit(BRASS, 0.6)); m.tube([x, 0.14, z], [x, 1.25, z], 0.38, 0.38, 14, v > 0.5 ? TEAL : hex('#b8623c')); for (const y of [0.3, 1.05]) m.tube([x, y, z], [x, y + 0.08, z], 0.41, 0.41, 14, BRASS); m.soft(x, 1.25, z, 0.37, 0.2, 0.37, BRASS, r); m.tube([x, 1.35, z], [x, 2.1, z - 0.2], 0.09, 0.09, 8, BRASS); m.tube([x, 0.74, z + 0.36], [x, 0.74, z + 0.42], 0.17, 0.17, 14, BRASS); m.tube([x, 0.74, z + 0.41], [x, 0.74, z + 0.43], 0.13, 0.13, 14, PAPER); m.box(x - 0.01, 0.74, z + 0.43, 0.1, 0.02, 0.01, INK) },
  wig(m, x, z, _, r) { m.box(x - 0.24, 0, z - 0.2, 0.48, 0.66, 0.4, lit(OAK, 0.9)); m.box(x - 0.28, 0.66, z - 0.24, 0.56, 0.06, 0.48, OAK); m.soft(x, 1, z, 0.17, 0.2, 0.17, lit(OAK, 1.3), r); m.soft(x, 1.1, z - 0.02, 0.21, 0.15, 0.2, PAPER, r); for (const k of [-1, 1]) for (let i = 0; i < 3; i++) m.tube([x + k * 0.2, 0.8 + i * 0.12, z - 0.08], [x + k * 0.2, 0.8 + i * 0.12, z + 0.1], 0.06, 0.06, 7, lit(PAPER, 0.88 + i * 0.05)) },
  ballots(m, x, z, v, r) { m.box(x - 0.32, 0, z - 0.26, 0.64, 0.62, 0.52, NAVY); m.box(x - 0.36, 0.62, z - 0.3, 0.72, 0.08, 0.6, BRASS); m.box(x - 0.14, 0.7, z - 0.03, 0.28, 0.01, 0.06, INK); m.box(x - 0.1, 0.68, z - 0.01, 0.2, 0.22, 0.012, PAPER); waves(m, x, 0.32, z + 0.265, 1 + Math.floor(v * 3), BRASS, 0.04, false); for (let i = 0; i < 7; i++) m.box(x - 0.5 + r() * 0.9, 0.005, z + 0.2 + r() * 0.35, 0.16, 0.012, 0.11, lit(PAPER, 0.9 + r() * 0.1)) },
}
