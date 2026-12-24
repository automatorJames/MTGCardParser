import * as THREE from 'three'
import { rng } from '../world/rng.ts'
import { BUILD } from './palette.ts'
import { hex, lit, type RGB } from './pixels.ts'

// Buildings and other solid things, made of flat-coloured faces. x is east, z is south, y is up, and a tile is one unit.

export type Skin = 'plain' | 'brick' | 'roof' | 'glow'
type V3 = [number, number, number]

const scratch = new THREE.Color()
const linear = (c: RGB): V3 => {
  scratch.setRGB(Math.min(1, c[0] / 255), Math.min(1, c[1] / 255), Math.min(1, c[2] / 255), THREE.SRGBColorSpace)
  return [scratch.r, scratch.g, scratch.b]
}

export class Model {
  private readonly parts = new Map<Skin, { pos: number[]; nor: number[]; col: number[]; uv: number[] }>()

  tri(a: V3, b: V3, c: V3, color: RGB, skin: Skin = 'plain') {
    let p = this.parts.get(skin)
    if (!p) this.parts.set(skin, (p = { pos: [], nor: [], col: [], uv: [] }))
    const u = [b[0] - a[0], b[1] - a[1], b[2] - a[2]], v = [c[0] - a[0], c[1] - a[1], c[2] - a[2]]
    const n = [u[1] * v[2] - u[2] * v[1], u[2] * v[0] - u[0] * v[2], u[0] * v[1] - u[1] * v[0]]
    const l = Math.hypot(n[0], n[1], n[2]) || 1
    const rgb = linear(color)
    const ax = Math.abs(n[0]), ay = Math.abs(n[1]), az = Math.abs(n[2])
    for (const q of [a, b, c]) {
      p.pos.push(...q)
      p.nor.push(n[0] / l, n[1] / l, n[2] / l)
      p.col.push(...rgb)
      if (skin === 'roof') p.uv.push(q[0] + (ax > az ? q[2] : 0), q[1])
      else if (ay > ax && ay > az) p.uv.push(q[0], q[2])
      else if (ax > az) p.uv.push(q[2], q[1])
      else p.uv.push(q[0], q[1])
    }
  }
  quad(a: V3, b: V3, c: V3, d: V3, color: RGB, skin?: Skin) { this.tri(a, b, c, color, skin); this.tri(a, c, d, color, skin) }

  box(x: number, y: number, z: number, w: number, h: number, d: number, c: RGB, skin?: Skin) {
    const X = x + w, Y = y + h, Z = z + d
    this.quad([x, y, Z], [X, y, Z], [X, Y, Z], [x, Y, Z], c, skin)
    this.quad([X, y, z], [x, y, z], [x, Y, z], [X, Y, z], c, skin)
    this.quad([X, y, Z], [X, y, z], [X, Y, z], [X, Y, Z], c, skin)
    this.quad([x, y, z], [x, y, Z], [x, Y, Z], [x, Y, z], c, skin)
    this.quad([x, Y, Z], [X, Y, Z], [X, Y, z], [x, Y, z], lit(c, 1.06), skin)
  }

  /** A round or many-sided body, from one ring to another. */
  tube(from: V3, to: V3, r0: number, r1: number, sides: number, c: RGB, skin?: Skin, turn = 0) {
    const dir = new THREE.Vector3(to[0] - from[0], to[1] - from[1], to[2] - from[2]).normalize()
    const u = new THREE.Vector3(Math.abs(dir.y) > 0.9 ? 1 : 0, Math.abs(dir.y) > 0.9 ? 0 : 1, 0).cross(dir).normalize()
    const v = dir.clone().cross(u)
    const ring = (o: V3, r: number, i: number): V3 => {
      const a = turn + (i / sides) * Math.PI * 2, s = Math.cos(a) * r, t = Math.sin(a) * r
      return [o[0] + u.x * s + v.x * t, o[1] + u.y * s + v.y * t, o[2] + u.z * s + v.z * t]
    }
    for (let i = 0; i < sides; i++) {
      const a = ring(from, r0, i), b = ring(from, r0, i + 1), d = ring(to, r1, i), e = ring(to, r1, i + 1)
      if (r1 > 0.001) { this.quad(a, b, e, d, c, skin); this.tri(d, e, to, lit(c, 1.06), skin) }
      else this.tri(a, b, to, c, skin)
    }
  }

  blob(x: number, y: number, z: number, rx: number, ry: number, rz: number, c: RGB, r: () => number, rough = 0.18) {
    const g = new THREE.IcosahedronGeometry(1, 1).getAttribute('position')
    const push = new Map<string, number>()
    const at = (i: number): V3 => {
      const key = `${g.getX(i).toFixed(3)},${g.getY(i).toFixed(3)},${g.getZ(i).toFixed(3)}`
      let k = push.get(key)
      if (k === undefined) push.set(key, (k = 1 + (r() - 0.5) * rough * 2))
      return [x + g.getX(i) * rx * k, y + g.getY(i) * ry * k, z + g.getZ(i) * rz * k]
    }
    for (let i = 0; i < g.count; i += 3) this.tri(at(i), at(i + 1), at(i + 2), lit(c, 0.94 + r() * 0.14))
  }

  gable(x: number, y: number, z: number, w: number, d: number, rise: number, roof: RGB, wall: RGB) {
    const o = 0.12, m = z + d / 2, X = x + w, Z = z + d, low = y - o * (rise / (d / 2))
    this.tri([X, y, Z], [X, y, z], [X, y + rise, m], wall)
    this.tri([x, y, z], [x, y, Z], [x, y + rise, m], wall)
    this.quad([x - o, low, Z + o], [X + o, low, Z + o], [X + o, y + rise, m], [x - o, y + rise, m], roof, 'roof')
    this.quad([X + o, low, z - o], [x - o, low, z - o], [x - o, y + rise, m], [X + o, y + rise, m], roof, 'roof')
  }

  spire(x: number, y: number, z: number, w: number, d: number, rise: number, c: RGB) {
    const o = 0.08, X = x + w + o, Z = z + d + o, tip: V3 = [x + w / 2, y + rise, z + d / 2]
    x -= o; z -= o
    this.tri([x, y, Z], [X, y, Z], tip, c, 'roof'); this.tri([X, y, Z], [X, y, z], tip, c, 'roof')
    this.tri([X, y, z], [x, y, z], tip, c, 'roof'); this.tri([x, y, z], [x, y, Z], tip, c, 'roof')
  }

  /** One geometry per skin. */
  build(): { skin: Skin; geometry: THREE.BufferGeometry }[] {
    return [...this.parts].map(([skin, p]) => {
      const g = new THREE.BufferGeometry()
      g.setAttribute('position', new THREE.Float32BufferAttribute(p.pos, 3))
      g.setAttribute('normal', new THREE.Float32BufferAttribute(p.nor, 3))
      g.setAttribute('color', new THREE.Float32BufferAttribute(p.col, 3))
      g.setAttribute('uv', new THREE.Float32BufferAttribute(p.uv, 2))
      return { skin, geometry: g }
    })
  }
}

const DARK = hex('#2a1f30')

/** Windows and doors are thin boxes proud of the wall. */
const opening = (m: Model, x: number, y: number, z: number, w: number, h: number, c: RGB, glow = true, east = false) =>
  east ? m.box(x - 0.02, y, z, 0.05, h, w, c, glow ? 'glow' : 'plain') : m.box(x, y, z - 0.02, w, h, 0.05, c, glow ? 'glow' : 'plain')

export function townModel(region: number, v: number): Model {
  const m = new Model(), c = BUILD[region]
  const hut = (x: number, z: number, w: number, d: number, roof = c.roof) => {
    m.box(x, 0, z, w, 0.55, d, c.wall); m.gable(x, 0.55, z, w, d, 0.48, roof, c.wall)
    opening(m, x + w * 0.38, 0, z + d, w * 0.24, 0.34, DARK, false); opening(m, x + w, 0.2, z + d * 0.35, d * 0.28, 0.2, c.glow, true, true)
    opening(m, x + w * 0.12, 0.22, z + d, w * 0.18, 0.18, c.glow)
  }
  hut(-1.35, -1.3, 0.85, 0.8); hut(0.35, -1.35, 0.9, 0.8, lit(c.roof, 0.85))
  hut(-1.4, 0.25, 0.95, 0.8, lit(c.roof, v > 0.5 ? 1.12 : 0.92)); hut(0.45, 0.2, 0.95, 0.85)
  m.box(-0.45, 0, -0.75, 0.85, 1.45, 0.85, c.stone, 'brick'); m.spire(-0.45, 1.45, -0.75, 0.85, 0.85, 1.05, c.spire)
  opening(m, -0.15, 0.85, 0.1, 0.24, 0.32, c.glow); opening(m, 0.4, 0.85, -0.45, 0.24, 0.32, c.glow, true, true)
  return m
}

export function keepModel(region: number): Model {
  const m = new Model(), c = BUILD[region], tall = [0, 0.8, 0.45, -0.25, 0.25][region]
  const tower = (x: number, z: number, h: number) => {
    const w = 0.95
    m.box(x - w / 2, 0, z - w / 2, w, h, w, c.stone, 'brick'); m.spire(x - w / 2, h, z - w / 2, w, w, [1.4, 1.9, 1.5, 0.9, 1.4][region], c.spire)
    opening(m, x - 0.1, h - 0.7, z + w / 2, 0.2, 0.38, c.glow); opening(m, x + w / 2, h - 0.7, z - 0.1, 0.2, 0.38, c.glow, true, true)
  }
  tower(-1.8, -1.8, 2.5 + tall); tower(1.8, -1.8, 2.5); tower(-1.8, 1.8, 2.5); tower(1.8, 1.8, 2.5)
  m.box(-1.4, 0, -2, 2.8, 1.4, 0.4, c.stone, 'brick'); m.box(-2, 0, -1.4, 0.4, 1.4, 2.8, c.stone, 'brick')
  m.box(1.6, 0, -1.4, 0.4, 1.4, 2.8, c.stone, 'brick'); m.box(-1.4, 0, 1.6, 2.8, 1.4, 0.4, c.stone, 'brick')
  for (let i = 0; i < 6; i++) { m.box(-1.3 + i * 0.46, 1.4, 1.85, 0.24, 0.2, 0.15, c.stone); m.box(1.85, 1.4, -1.3 + i * 0.46, 0.15, 0.2, 0.24, c.stone) }
  m.box(-1, 0, -1, 2, 3 + tall, 2, c.wall, 'brick')
  for (let i = 0; i < 5; i++) { m.box(-1 + i * 0.44, 3 + tall, 0.85, 0.24, 0.2, 0.15, c.wall); m.box(0.85, 3 + tall, -1 + i * 0.44, 0.15, 0.2, 0.24, c.wall) }
  for (const y of [1.6, 2.35]) for (const u of [-0.65, -0.08, 0.45]) { opening(m, u, y, 1, 0.18, 0.36, c.glow); opening(m, 1, y, u, 0.18, 0.36, c.glow, true, true) }
  m.box(-0.45, 3 + tall, -0.45, 0.9, 1.1 + tall, 0.9, c.stone, 'brick'); m.spire(-0.45, 4.1 + tall * 2, -0.45, 0.9, 0.9, 1.7, c.spire)
  opening(m, -0.42, 0, 2, 0.84, 0.95, c.trim, false); opening(m, -0.32, 0, 2.02, 0.64, 0.82, DARK, false)
  if (region === 4) { const r = rng(8); for (const [x, y, z] of [[-1.8, 3, -1.8], [1.8, 3, -1.8], [-1.8, 3, 1.8], [1.8, 3, 1.8]]) m.blob(x, y, z, 0.8, 0.6, 0.8, hex('#4f9a48'), r) }
  return m
}

export function dungeonModel(region: number): Model {
  const m = new Model(), c = BUILD[region], stone = lit(c.stone, 0.8)
  m.box(-0.85, 0, -0.7, 1.7, 0.9, 1.2, stone, 'brick'); m.box(-0.6, 0.9, -0.55, 1.2, 0.35, 0.9, stone, 'brick')
  opening(m, -0.4, 0, 0.5, 0.8, 0.72, hex('#0f0a16'), false); opening(m, -0.2, 0.3, 0.53, 0.1, 0.1, c.glow); opening(m, 0.1, 0.3, 0.53, 0.1, 0.1, c.glow)
  m.box(-0.85, 0, 0.5, 0.25, 1.2, 0.3, stone); m.box(0.6, 0, 0.5, 0.25, 1.2, 0.3, stone)
  return m
}

/** A house in a town, its north-west ground corner at the origin. */
export function houseModel(region: number, w: number, d: number, floors: number, v: number): Model {
  const m = new Model(), c = BUILD[region], h = floors * 1.3 + 0.3, b = 0.15
  const wall = lit(c.wall, 0.94 + Math.floor(v * 3) * 0.06), roof = lit(c.roof, 0.9 + Math.floor(v * 3) * 0.12), front = d - b, right = w - b
  m.box(b, 0, b, w - 2 * b, h, d - 2 * b, wall); m.box(b - 0.04, 0, b - 0.04, w - 2 * b + 0.08, 0.28, d - 2 * b + 0.08, c.stone, 'brick')
  m.gable(b, h, b, w - 2 * b, d - 2 * b, 1.5, roof, wall)
  for (const x of [b, right - 0.1]) m.box(x, 0, front - 0.06, 0.12, h, 0.12, c.trim)
  for (let f = 0; f < floors; f++) {
    const y = f * 1.3 + 0.62
    if (f) { m.box(b, f * 1.3 + 0.2, front - 0.06, w - 2 * b, 0.12, 0.12, c.trim); m.box(right - 0.06, f * 1.3 + 0.2, b, 0.12, 0.12, d - 2 * b, c.trim) }
    for (let i = 0; i < w; i++) {
      if (f === 0 && Math.abs(i + 0.5 - w / 2) < 0.8) continue
      m.box(i + 0.25, y - 0.05, front - 0.03, 0.5, 0.62, 0.05, c.trim); opening(m, i + 0.32, y, front + 0.02, 0.36, 0.52, c.glow)
    }
    for (let j = 0; j < d; j++) { m.box(right - 0.03, y - 0.05, j + 0.25, 0.05, 0.62, 0.5, c.trim); opening(m, right + 0.02, y, j + 0.32, 0.36, 0.52, c.glow, true, true) }
  }
  m.box(w / 2 - 0.38, 0, front - 0.03, 0.76, 1.2, 0.07, c.trim); m.box(w / 2 - 0.29, 0, front, 0.58, 1.08, 0.08, hex('#7a4a2e'))
  m.box(w * 0.72, h + 0.4, d * 0.28, 0.3, 1.2, 0.3, c.stone, 'brick')
  return m
}

/** Nine standing stones about a paved ring, with a gap to the south. */
export function shrineModel(region: number): Model {
  const m = new Model(), c = BUILD[region], r = rng(region + 40)
  m.tube([0, 0, 0], [0, 0.05, 0], 1.25, 1.2, 12, lit(c.stone, 1.05), 'brick')
  for (let i = 0; i < 9; i++) {
    const a = Math.PI * (0.72 + (i / 8) * 1.56), x = Math.cos(a) * 1.45, z = Math.sin(a) * 1.45, h = 0.75 + r() * 0.6
    m.box(x - 0.15, 0, z - 0.12, 0.3, h, 0.24, lit(c.stone, 0.8 + r() * 0.2), 'brick')
    m.box(x - 0.05, h * 0.55, z + 0.11, 0.1, 0.14, 0.03, c.glow, 'glow')
  }
  return m
}

/** One tile of something low lying across the way, in the manner of the land. It runs east to west, or north to south. */
export function addHurdle(m: Model, region: number, i: number, y: number, j: number, alongX: boolean, v: number) {
  const box = (along: number, up: number, across: number, w: number, h: number, d: number, c: RGB, skin?: Skin) =>
    alongX ? m.box(i + along, y + up, j + across, w, h, d, c, skin) : m.box(i + across, y + up, j + along, d, h, w, c, skin)
  const c = BUILD[region]
  if (region === 0) {
    // A dry stone wall.
    box(0, 0, 0.32, 1, 0.34, 0.36, c.stone, 'brick')
    for (let n = 0; n < 3; n++) box(n / 3 + 0.01, 0.34, 0.3, 0.31, 0.08 + ((v * 7 + n) % 1) * 0.05, 0.4, lit(c.stone, 0.9 + ((v * 5 + n * 0.3) % 1) * 0.2))
  } else if (region === 2) {
    // A leaning fence.
    for (let n = 0; n < 4; n++) box(n / 4 + 0.05, 0, 0.4, 0.14, 0.4 + ((v * 9 + n * 0.37) % 1) * 0.16, 0.2, hex('#a99cb3'))
    box(0, 0.2, 0.38, 1, 0.1, 0.24, hex('#8a7d95'))
  } else {
    // A fallen trunk.
    const bark = hex(region === 1 ? '#c2ab88' : '#7d5a38'), end = lit(bark, 1.3)
    const p = (along: number): [number, number, number] => (alongX ? [i + along, y + 0.2, j + 0.5] : [i + 0.5, y + 0.2, j + along])
    m.tube(p(0), p(1), 0.23, 0.23, 7, lit(bark, 0.92 + v * 0.16))
    m.tube(p(0.99), p(1.005), 0.235, 0.2, 7, end)
    m.tube(p(0.01), p(-0.005), 0.235, 0.2, 7, end)
    if (v > 0.6) box(0.4, 0.36, 0.4, 0.2, 0.1, 0.16, hex('#5f9a48'))
  }
}
