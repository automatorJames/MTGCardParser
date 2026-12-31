import { STORY, type Shop, type Stand } from '../../world/shops/house.ts'
import { HUNG } from '../../world/shops/scenes.ts'
import { STEP } from '../../world/sim/types.ts'
import { rng } from '../../world/rng.ts'
import { Model, type Skin } from '../models.ts'
import { hex, lit, mix, type RGB } from '../pixels.ts'
import { front, join, PACKS, plot, row, sides } from './kit.ts'

// The walls and floors of a card shop of several rooms, as of a doll's house: open to the front, its inner walls low there, and its upper
// story behind the lower one, on what would be its roof. A land says how its own look (Manner) and everything else is alike for all.
// Everything is in the tiles of the whole shop, with the ground floor at 0. A room is drawn in tiles of its own, and as if it had never been mirrored.

/** A room as its floor and its wall are drawn. */
export interface RoomArt {
  w: number; h: number; seed: number
  /** How high its wall behind is; and whether there is nothing over it, so that a gable or a chimney may stand out. */
  top: number; open: boolean
  name: string; look: string
  /** Whether it is the one with the counter, and whether it is upstairs. */
  counter: boolean; upper: boolean
  /** The column of the front door, if it is in this room. */
  door?: number
  /** What can't be walked on though nothing stands there: corners of tiles, both included. */
  shut: [number, number, number, number][]
}
export interface Manner {
  wall: RGB; cap: RGB; stone: RGB; lamp: RGB; mat: [RGB, RGB]
  /** What the stairs are made of, and what lies on them. */
  step: RGB; runner: RGB
  skin?: Skin; top: number; low?: number; thick?: number; ground?: { seed?: number; skin?: Skin; plants?: boolean }
  floor(m: Model, a: RoomArt): void
  /** The wall behind, which faces south at z 1, and what hangs on it. */
  back(m: Model, a: RoomArt): void
  /** What else is about the outer walls of a story, which begin at x 0 and z 0: tools on them, or ribs. */
  about?(m: Model, w: number, h: number, seed: number, upper: boolean): void
  /** Instead of a plot of ground with a wall about it, for whoever builds on water or in a tree. */
  outside?(m: Model, w: number, h: number, mid: number, seed: number): void
  /** Instead of walls, on the sides of a story. */
  sides?(m: Model, w: number, h: number, top: number, seed: number): void
}

/** How high the floor upstairs is over the one below. */
export const UP = STORY * STEP

/** A model as in a mirror, within so many tiles. */
export function flip(m: Model, w: number): Model {
  for (const p of m.parts.values()) for (let i = 0; i < p.pos.length; i += 9) {
    for (let j = i; j < i + 9; j += 3) { p.pos[j] = w - p.pos[j]; p.nor[j] = -p.nor[j] }
    // The other way round, or it would be seen from behind.
    for (const l of [p.pos, p.nor, p.col]) for (let j = 0; j < 3; j++) [l[i + 3 + j], l[i + 6 + j]] = [l[i + 6 + j], l[i + 3 + j]]
    const u = (i / 9) * 6; for (let j = 0; j < 2; j++) [p.uv[u + 2 + j], p.uv[u + 4 + j]] = [p.uv[u + 4 + j], p.uv[u + 2 + j]]
  }
  return m
}

type Corner = number[]
/** The parts of a face on either side of where one of its coordinates is so much. */
function halves(face: Corner[], axis: number, at: number): [Corner[], Corner[]] {
  const less: Corner[] = [], more: Corner[] = []
  face.forEach((a, i) => {
    const b = face[(i + 1) % face.length], p = a[axis] - at, q = b[axis] - at
    if (p <= 0) less.push(a)
    if (p >= 0) more.push(a)
    if (p * q < 0) { const t = p / (p - q), c = a.map((v, j) => v + (b[j] - v) * t); less.push(c); more.push(c) }
  })
  return [less.length > 2 ? less : [], more.length > 2 ? more : []]
}
/** Takes everything out of a model that is within a box, cutting through whatever goes across its edge. */
export function hollow(m: Model, from: [number, number, number], to: [number, number, number]) {
  for (const p of m.parts.values()) {
    const { pos, nor, col, uv } = p, n = pos.length / 9, keep = { pos: [] as number[], nor: [] as number[], col: [] as number[], uv: [] as number[] }
    let same = true
    const put = (face: Corner[]) => { for (let i = 1; i < face.length - 1; i++) for (const c of [face[0], face[i], face[i + 1]]) { keep.pos.push(c[0], c[1], c[2]); keep.nor.push(c[3], c[4], c[5]); keep.col.push(c[6], c[7], c[8]); keep.uv.push(c[9], c[10]) } }
    for (let i = 0; i < n; i++) {
      const o = i * 9
      let clear = false
      for (let k = 0; k < 3; k++) if (Math.max(pos[o + k], pos[o + 3 + k], pos[o + 6 + k]) <= from[k] || Math.min(pos[o + k], pos[o + 3 + k], pos[o + 6 + k]) >= to[k]) clear = true
      const face = [0, 1, 2].map(j => [...pos.slice(o + j * 3, o + j * 3 + 3), ...nor.slice(o + j * 3, o + j * 3 + 3), ...col.slice(o + j * 3, o + j * 3 + 3), ...uv.slice(i * 6 + j * 2, i * 6 + j * 2 + 2)])
      if (clear) { put(face); continue }
      same = false
      let rest: Corner[] = face
      for (let k = 0; k < 3 && rest.length; k++) { const [out, a] = halves(rest, k, from[k]); if (out.length) put(out); if (!a.length) { rest = []; break } const [b, off] = halves(a, k, to[k]); if (off.length) put(off); rest = b }
    }
    if (!same) Object.assign(p, keep)
  }
}

/** An inner wall, down the middle of its column from the wall behind to the front: high behind, and low where one goes through, which is between two posts. */
function between(m: Model, y0: number, end: number, gap: [number, number], top: number, s: Manner) {
  const x0 = 0.3, x1 = 0.7, low = 0.55, span = gap[0] - y0 - 1, line: [number, number][] = [[y0 + 0.9, top], [y0 + 1 + span * 0.28, top * 0.94], [y0 + 1 + span * 0.55, top * 0.55], [y0 + 1 + span * 0.82, low + 0.12], [gap[0], low]], { wall, cap, skin } = s
  for (let i = 0; i < line.length - 1; i++) {
    const [a, p] = line[i], [b, q] = line[i + 1]
    m.quad([x0, 0, a], [x0, 0, b], [x0, q, b], [x0, p, a], lit(wall, 0.92), skin); m.quad([x1, 0, b], [x1, 0, a], [x1, p, a], [x1, q, b], wall, skin)
    m.quad([x0 - 0.04, q, b], [x1 + 0.04, q, b], [x1 + 0.04, p, a], [x0 - 0.04, p, a], cap)
  }
  if (end > gap[1]) { m.box(x0, 0, gap[1], x1 - x0, low - 0.06, end - gap[1], wall, skin); m.box(x0 - 0.04, low - 0.06, gap[1], x1 - x0 + 0.08, 0.06, end - gap[1], cap) }
  // The floor goes on beneath it, with a sill at its foot; and between the rooms there is a step of wood, worn in the middle.
  m.box(0, -0.05, y0 + 1, 1, 0.048, end - y0 - 1, lit(cap, 0.8))
  for (const [a, b] of [[y0 + 1, gap[0]], [gap[1], end]]) if (b > a) for (const x of [0.06, 0.7]) m.box(x, 0, a, 0.24, 0.09, b - a, lit(cap, 0.92))
  m.box(0.06, -0.002, gap[0], 0.88, 0.016, gap[1] - gap[0], mix(cap, s.mat[0], 0.5)); m.box(0.3, 0.004, gap[0] + 0.12, 0.4, 0.016, gap[1] - gap[0] - 0.24, s.mat[1])
  for (const z of [gap[0] - 0.1, gap[1] - 0.1]) { m.box(0.24, 0, z, 0.52, 1.0, 0.2, cap); m.box(0.2, 1.0, z - 0.04, 0.6, 0.08, 0.28, lit(cap, 1.12)); m.box(0.43, 1.08, z + 0.03, 0.14, 0.15, 0.14, s.lamp, 'glow'); m.box(0.4, 1.23, z, 0.2, 0.04, 0.2, lit(cap, 0.8)) }
}

/** Twelve steps up northward, two tiles wide, with a runner; and beside them, where there would be a bannister, shelves that go up with them. */
function flight(m: Model, side: number, s: Manner, seed: number) {
  const r = rng(seed * 5 + 9)
  for (let i = 0; i < 12; i++) {
    const y = (i + 1) * 0.25, z = 4 - (i + 1) / 3
    m.box(0, 0, z, 2, y - 0.05, 1 / 3, lit(s.step, 0.72 + (i % 2) * 0.05)); m.box(0, y - 0.05, z - 0.01, 2, 0.05, 1 / 3 + 0.04, lit(s.step, 0.95 + r() * 0.12))
    m.box(0.45, y, z, 1.1, 0.012, 1 / 3 + 0.03, s.runner); m.box(0.45, y - 0.24, z + 1 / 3 + 0.03, 1.1, 0.25, 0.012, lit(s.runner, 0.82))
  }
  const x = side > 0 ? 2.08 : -0.92, out = side > 0 ? x + 0.84 : x
  for (let k = 1; k < 4; k++) {
    const high = 3 - 0.75 * k + 0.12, z = k + 0.02, d = 0.96
    m.box(x, 0, z, 0.84, high, d, lit(s.step, 0.82)); m.box(x - 0.03, high, z - 0.01, 0.9, 0.06, d + 0.03, lit(s.step, 1.1))
    // Boxes and books in it, to the side of the room and to the front.
    for (let y = 0.1; y + 0.5 < high + 0.12; y += 0.56) {
      const lay = new Model(); row(lay, 0, 0, 0, d - 0.12, r, PACKS, 0.05, 0.4)
      for (const p of lay.parts.values()) for (let i = 0; i < p.pos.length; i += 3) { const [u, v, n, o] = [p.pos[i], p.pos[i + 2], p.nor[i], p.nor[i + 2]]; p.pos[i] = side > 0 ? v : -v; p.pos[i + 2] = side > 0 ? d - 0.12 - u : u; p.nor[i] = side > 0 ? o : -o; p.nor[i + 2] = side > 0 ? -n : n }
      m.box(side > 0 ? out - 0.005 : out - 0.005, y - 0.02, z + 0.05, 0.01, 0.46, d - 0.1, lit(s.step, 0.45)); join(m, lay, out, y, z + 0.06)
      if (k === 3 || y > high - 0.75) { m.box(x + 0.06, y - 0.02, z + d, 0.72, 0.46, 0.006, lit(s.step, 0.45)); row(m, x + 0.08, y, z + d - 0.02, 0.68, r, PACKS, 0.05, 0.4) }
    }
  }
  // Something on each step of it.
  const on = (k: number) => 3 - 0.75 * k + 0.18, mid = x + 0.42
  m.box(mid - 0.12, on(1), 1.35, 0.24, 0.16, 0.24, hex('#b8683a')); for (let i = 0; i < 7; i++) m.soft(mid + (r() - 0.5) * 0.26, on(1) + 0.28 + r() * 0.2, 1.47 + (r() - 0.5) * 0.26, 0.12, 0.11, 0.12, lit(hex('#5a9a4a'), 0.85 + r() * 0.35), r)
  m.box(mid - 0.2, on(2), 2.3, 0.4, 0.06, 0.3, PACKS[1]); m.box(mid - 0.16, on(2) + 0.06, 2.33, 0.36, 0.06, 0.28, PACKS[2]); m.box(mid - 0.19, on(2) + 0.12, 2.31, 0.34, 0.05, 0.28, PACKS[3])
  m.box(mid - 0.12, on(3), 3.35, 0.24, 0.05, 0.24, lit(s.cap, 0.8)); m.box(mid - 0.09, on(3) + 0.05, 3.38, 0.18, 0.2, 0.18, s.lamp, 'glow'); m.spire(mid - 0.13, on(3) + 0.25, 3.34, 0.26, 0.26, 0.12, lit(s.cap, 0.8))
}

/** The shop with all its rooms and stories, as if nothing stood in it. */
export function houseModel(shop: Shop, s: Manner): Model {
  const m = new Model(), { rooms, ground: deep, stairs, tone: seed, region } = shop, low = rooms.filter(r => r.level === 1), up = rooms.filter(r => r.level > 1)
  const from = (l: Stand[]) => Math.min(...l.map(r => r.x)), to = (l: Stand[]) => Math.max(...l.map(r => r.x + r.w)), gx = from(low), gw = to(low) - gx, gh = shop.h - deep, mid = shop.door + 0.5 - gx, top = up.length ? Math.min(s.top, UP - 0.12) : s.top
  const at = (x: number, y: number, z: number, make: (o: Model) => void) => { const o = new Model(); make(o); join(m, o, x, y, z) }

  at(gx, 0, deep, o => {
    if (s.outside) s.outside(o, gw, gh, mid, seed)
    else { plot(o, region, gw, gh, s.stone, s.ground?.seed, { ...s.ground, mid }); front(o, gw, gh, s.wall, s.cap, s.lamp, s.mat, s.skin, mid) }
    if (s.sides) s.sides(o, gw, gh, top, seed); else sides(o, gw, gh, top, s.wall, s.cap, { skin: s.skin, low: s.low, thick: s.thick })
    s.about?.(o, gw, gh, seed, false)
  })
  rooms.forEach(r => {
    const upper = r.level > 1, base = upper ? UP : 0, local = (x: number) => (shop.mirrored ? r.x + r.w - 1 - x : x - r.x), over = !upper && up.length > 0
    const shut = shop.shut.filter(([a, b, c, d]) => a >= r.x && c < r.x + r.w && b >= r.y && d < r.y + r.h && (upper ? d <= deep : b >= deep)).map(([a, b, c, d]): [number, number, number, number] => (shop.mirrored ? [local(c), b - r.y, local(a), d - r.y] : [local(a), b - r.y, local(c), d - r.y]))
    const art: RoomArt = { w: r.w, h: r.h, seed, top: over ? top : s.top, open: !over, name: r.name, look: r.look, counter: r.counter, upper, shut, door: !upper && shop.door > r.x && shop.door < r.x + r.w - 1 ? local(shop.door) : undefined }
    at(r.x, base, r.y, o => {
      s.floor(o, upper ? { ...art, h: r.h + 0.68 } : art)
      const wall = new Model(); s.back(wall, art)
      for (const { piece, on } of shop.furniture) if ((HUNG.has(piece.slice(4)) || piece === 'store tourney') && on[1] === r.y + 1 && on[0] > r.x && on[2] < r.x + r.w - 1) { const a = local(on[shop.mirrored ? 2 : 0]); hollow(wall, [a - 0.05, 0.86, 1.012], [a + on[2] - on[0] + 1.05, art.top - 0.12, 2]) }
      join(o, wall, 0, 0, 0)
      if (shop.mirrored) flip(o, r.w)
      if (stairs && !upper && stairs.x0 > r.x && stairs.x0 < r.x + r.w) hollow(o, [stairs.x0 - r.x, 0.03, -1], [stairs.x1 + 1 - r.x, 9, 2.4])
      if (stairs && upper && stairs.x0 >= r.x && stairs.x0 < r.x + r.w) hollow(o, [stairs.x0 - r.x, -1, r.h - 1], [stairs.x1 + 1 - r.x, 0.6, r.h + 2])
    })
  })
  shop.gaps.forEach(g => {
    const r = rooms.find(o => o.x === g.x && g.y0 >= o.y && g.y1 < o.y + o.h)!, upper = r.level > 1
    at(g.x, upper ? UP : 0, 0, o => between(o, r.y, r.y + r.h - (upper ? 0.3 : 0.75), [g.y0, g.y1 + 1], upper ? s.top : top, s))
  })
  if (!up.length || !stairs) return m
  const ux = from(up), uw = to(up) - ux
  at(ux, UP, 0, o => { if (s.sides) s.sides(o, uw, deep + 1.2, s.top, seed); else sides(o, uw, deep + 1.4, s.top, s.wall, s.cap, { skin: s.skin, low: 0.6, thick: s.thick }); s.about?.(o, uw, deep + 1, seed, true) })
  // What the upper story stands on, which is seen from the front only where there is no room before it.
  m.box(ux + 0.72, -0.5, 0.7, uw - 1.44, UP + 0.44, deep - 0.1, lit(s.wall, 0.7), s.skin)
  for (const [a, b] of [[ux + 0.72, gx + 0.8], [gx + gw - 0.8, ux + uw - 0.72]]) if (b > a) m.box(a, -0.5, deep + 0.5, b - a, UP + 0.44, 0.5, lit(s.wall, 0.85), s.skin)
  // Its edge, and a rail along it, open where the stairs come up.
  const { x0, x1 } = stairs, z = deep + 0.62
  for (const [a, b] of [[ux + 0.8, x0], [x1 + 1, ux + uw - 0.8]]) if (b - a > 0.05) {
    m.box(a, UP - 0.16, deep + 0.7, b - a, 0.16, 0.38, s.cap); m.box(a, UP - 0.22, deep + 0.7, b - a, 0.06, 0.34, lit(s.cap, 0.8))
    m.box(a, UP + 0.56, z - 0.04, b - a, 0.07, 0.12, lit(s.step, 1.1)); m.box(a, UP + 0.02, z - 0.03, b - a, 0.05, 0.1, s.step)
    for (let x = a + 0.12; x < b - 0.06; x += 0.31) m.box(x, UP + 0.06, z, 0.05, 0.5, 0.05, lit(s.step, 0.92))
  }
  for (const x of [x0 - 0.08, x1 + 0.94]) if (x > ux + 0.9 && x < ux + uw - 1) { m.box(x, UP, z - 0.08, 0.16, 0.74, 0.18, s.step); m.box(x + 0.01, UP + 0.74, z - 0.06, 0.14, 0.14, 0.14, s.lamp, 'glow') }
  // The sides of the way up through the floor.
  for (const [x, w] of [[x0 - 0.02, 0.02], [x1 + 1, 0.02]]) m.box(x, 0, deep, w, UP - 0.02, 1, lit(s.wall, 0.8), s.skin)
  at(x0, 0, deep, o => flight(o, stairs.bannister > x0 ? 1 : -1, s, seed))
  return m
}
