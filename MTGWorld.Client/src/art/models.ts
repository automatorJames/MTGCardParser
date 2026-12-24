import * as THREE from 'three'
import type { PropType } from '../world/area.ts'
import type { Look } from '../world/sim.ts'
import { rng } from '../world/rng.ts'
import { buildOf } from './characters.ts'
import { BUILD, MOODS } from './palette.ts'
import { hex, lit, mix, type RGB } from './pixels.ts'

// Low-poly models built from flat-coloured faces. x is east, z is south, y is up, and a tile is one unit.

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

  /** One geometry per skin; or, `flat`, everything that isn't glowing as one. */
  build(flat = false): { skin: Skin; geometry: THREE.BufferGeometry }[] {
    const made = new Map<Skin, { pos: number[]; nor: number[]; col: number[]; uv: number[] }>()
    for (const [skin, p] of this.parts) {
      const key = flat && skin !== 'glow' ? 'plain' : skin
      const m = made.get(key)
      if (!m) made.set(key, { pos: [...p.pos], nor: [...p.nor], col: [...p.col], uv: [...p.uv] })
      else for (const k of ['pos', 'nor', 'col', 'uv'] as const) for (const n of p[k]) m[k].push(n)
    }
    return [...made].map(([skin, p]) => {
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

/** Things that grow or stand, for the low-poly style. The origin is the ground beneath the middle. */
export function propModel(type: PropType, region: number, variant: number): Model {
  const m = new Model(), mood = MOODS[region], r = rng(variant * 91 + region * 13 + type.length * 7 + type.charCodeAt(0))
  const bark = hex(region === 2 ? '#4f4250' : '#7a5636')
  switch (type) {
    case 'oak': {
      const leaf = region === 0 ? mix(mood.leaf, hex(['#a8bd4e', '#d0a53a', '#86a848'][variant]), 0.65) : lit(mood.leaf, 0.95 + variant * 0.12)
      m.tube([0, 0, 0], [0.03, 0.75, 0], 0.13, 0.09, 5, bark)
      m.blob(0, 1.25, 0, 0.62, 0.56, 0.62, leaf, r); m.blob(0.38, 1, 0.18, 0.4, 0.34, 0.4, lit(leaf, 0.92), r); m.blob(-0.36, 1.02, -0.12, 0.42, 0.36, 0.42, lit(leaf, 1.06), r)
      break
    }
    case 'pine': {
      const leaf = lit(mood.leaf, 0.78 + variant * 0.12)
      m.tube([0, 0, 0], [0, 0.4, 0], 0.11, 0.09, 5, bark)
      for (let i = 0; i < 4; i++) m.tube([0, 0.32 + i * 0.42, 0], [0, 1.02 + i * 0.44, 0], 0.62 - i * 0.12, 0, 7, lit(leaf, 0.9 + i * 0.08), undefined, i * 0.5)
      break
    }
    case 'dead': {
      const wood = region === 2 ? hex('#6b5d70') : hex('#7a5644')
      m.tube([0, 0, 0], [0.06, 0.95, 0.03], 0.13, 0.06, 5, wood)
      for (let i = 0; i < 5; i++) {
        const a = i * 1.35 + variant, y = 0.55 + i * 0.12, l = 0.5 - i * 0.04
        const e: V3 = [Math.cos(a) * l, y + 0.42, Math.sin(a) * l]
        m.tube([0.03, y, 0.02], e, 0.05, 0.03, 4, wood)
        m.tube(e, [e[0] + Math.cos(a + 0.8) * 0.25, e[1] + 0.25, e[2] + Math.sin(a + 0.8) * 0.25], 0.03, 0, 3, wood)
      }
      break
    }
    case 'palm': {
      let at: V3 = [0, 0, 0]
      for (let i = 0; i < 4; i++) { const to: V3 = [at[0] + 0.05 * i, at[1] + 0.4, at[2] + 0.02]; m.tube(at, to, 0.1 - i * 0.012, 0.085 - i * 0.012, 5, lit(hex('#a88454'), i % 2 ? 1 : 0.88)); at = to }
      const leaf = hex('#4fb06a')
      for (let i = 0; i < 7; i++) {
        const a = (i / 7) * 6.283 + variant, c = Math.cos(a), s = Math.sin(a), w = 0.13
        const p = (d: number, y: number, k: number): V3 => [at[0] + c * d - s * k, at[1] + y, at[2] + s * d + c * k]
        const f = lit(leaf, 0.85 + (i % 3) * 0.14)
        for (const flip of [1, -1]) {
          const o = (d: number, y: number, k: number) => p(d, y, k * flip)
          m.quad(o(0, 0, -w * 0.4), o(0, 0, w * 0.4), o(0.42, 0.14, w), o(0.42, 0.14, -w), f)
          m.tri(o(0.42, 0.14, -w), o(0.42, 0.14, w), o(0.88, -0.2, 0), f)
        }
      }
      break
    }
    case 'rock': {
      const stone = region === 3 ? hex('#a5604a') : region === 1 ? hex('#95a3ab') : hex('#98948d')
      m.blob(0, 0.18, 0, 0.42, 0.34 + variant * 0.08, 0.36, stone, r, 0.3)
      if (variant) m.blob(0.32, 0.08, 0.2, 0.2, 0.18, 0.2, lit(stone, 0.9), r, 0.3)
      break
    }
    case 'peak': {
      const stone = hex('#9a5644'), cap = hex('#ffdcb8'), h = 1.9 + variant * 0.35, n = 7
      const ring = (rad: number, y: number, tw: number): V3[] => Array.from({ length: n }, (_, i) => { const a = (i / n) * 6.283 + tw, k = rad * (0.82 + r() * 0.36); return [Math.cos(a) * k, y + (r() - 0.5) * 0.14, Math.sin(a) * k] as V3 })
      const a = ring(0.82, -0.2, 0), b = ring(0.5, h * 0.45, 0.2), c = ring(0.2, h * 0.8, 0.1), tip: V3 = [0.04, h, 0]
      for (let i = 0; i < n; i++) {
        const j = (i + 1) % n
        m.quad(a[j], a[i], b[i], b[j], lit(stone, 0.9 + r() * 0.2)); m.quad(b[j], b[i], c[i], c[j], lit(stone, 0.98 + r() * 0.2)); m.tri(c[j], c[i], tip, cap)
      }
      break
    }
    case 'bush': m.blob(0, 0.2, 0, 0.34, 0.27, 0.32, mood.leaf, r); m.blob(0.2, 0.14, 0.14, 0.2, 0.18, 0.2, lit(mood.leaf, 1.1), r); break
    case 'wheat':
      for (let i = 0; i < 9; i++) {
        const x = ((i % 3) - 1) * 0.28 + (r() - 0.5) * 0.12, z = (Math.floor(i / 3) - 1) * 0.28 + (r() - 0.5) * 0.12, h = 0.36 + r() * 0.16
        m.tube([x, 0, z], [x + 0.03, h, z], 0.045, 0.03, 3, hex('#c9a040')); m.tube([x + 0.03, h, z], [x + 0.06, h + 0.2, z], 0.065, 0, 4, hex('#f2d066'))
      }
      break
    case 'flowers': {
      const petals = [['#ffffff', '#ffe066', '#ffb3c7'], ['#ff9fc0', '#ffffff', '#ffd166'], ['#9a7fd0', '#7fd0a0', '#c0c0d0'], ['#ffb347', '#ff704d', '#ffe066'], ['#ffffff', '#c79bff', '#ffd166']][region]
      for (let i = 0; i < 5; i++) { const x = (r() - 0.5) * 0.7, z = (r() - 0.5) * 0.7, h = 0.12 + r() * 0.1; m.tube([x, 0, z], [x, h, z], 0.02, 0.02, 3, mood.leaf); m.tube([x, h, z], [x, h + 0.07, z], 0.09, 0.03, 5, hex(petals[variant])) }
      break
    }
    case 'reeds': case 'tuft': {
      const leaf = type === 'reeds' ? mix(mood.leaf, hex('#8a9a5a'), 0.4) : lit(mood.ground[1], 0.85), tall = type === 'reeds' ? 0.55 : 0.24
      for (let i = 0; i < 6; i++) { const a = i * 1.05, x = Math.cos(a) * 0.16, z = Math.sin(a) * 0.16; m.tube([x, 0, z], [x * 1.9, tall * (0.6 + r() * 0.5), z * 1.9], 0.045, 0, 3, lit(leaf, 0.85 + r() * 0.35)) }
      break
    }
    case 'mushroom': for (const [x, z, s] of [[0, 0, 1], [0.24, 0.12, 0.6], [-0.18, 0.18, 0.5]]) { m.tube([x, 0, z], [x, 0.2 * s, z], 0.055 * s, 0.045 * s, 5, hex('#efe6d0')); m.tube([x, 0.18 * s, z], [x, 0.36 * s, z], 0.19 * s, 0.03, 6, hex(region === 2 ? '#7fd06a' : '#d8443a')) } break
    case 'grave': m.box(-0.2, 0, -0.07, 0.4, 0.5, 0.14, hex('#85818d')); m.box(-0.14, 0.5, -0.07, 0.28, 0.08, 0.14, hex('#85818d')); m.box(-0.26, 0, -0.12, 0.52, 0.07, 0.4, hex('#5d5865')); break
    case 'well': {
      const stone = hex('#a5a096')
      m.tube([0, 0, 0], [0, 0.5, 0], 0.56, 0.52, 8, stone, 'brick'); m.tube([0, 0.5, 0], [0, 0.51, 0], 0.4, 0.4, 8, hex('#2f6f9c'))
      m.box(-0.52, 0.4, -0.05, 0.08, 1, 0.1, bark); m.box(0.44, 0.4, -0.05, 0.08, 1, 0.1, bark); m.gable(-0.6, 1.35, -0.42, 1.2, 0.84, 0.42, hex('#b85a44'), bark)
      break
    }
    case 'stall': {
      const cloth = [hex('#d8443a'), hex('#3a7fc0'), hex('#4f9f4a')][variant]
      m.box(-0.75, 0, -0.1, 1.5, 0.5, 0.5, bark)
      for (const x of [-0.72, 0.64]) for (const z of [-0.45, 0.42]) m.box(x, 0, z, 0.07, 1.2, 0.07, bark)
      for (let i = 0; i < 6; i++) { const x = -0.84 + i * 0.28, c = i % 2 ? cloth : hex('#f3ead0'); m.quad([x, 1.1, 0.62], [x + 0.28, 1.1, 0.62], [x + 0.28, 1.45, -0.55], [x, 1.45, -0.55], c) }
      for (let i = 0; i < 5; i++) m.box(-0.6 + i * 0.26, 0.5, 0.05, 0.16, 0.12, 0.16, hex(['#ffd166', '#e85a4f', '#8fd06a'][i % 3]))
      break
    }
    case 'lamp': m.box(-0.04, 0, -0.04, 0.08, 1.35, 0.08, hex('#3f3a45')); m.box(-0.13, 1.35, -0.13, 0.26, 0.28, 0.26, hex('#ffe08a'), 'glow'); m.box(-0.17, 1.63, -0.17, 0.34, 0.05, 0.34, hex('#3f3a45')); break
  }
  return m
}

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

export interface FigureParts { body: Model; limbs: { model: Model; x: number; y: number; z: number; swing: number }[] }

/** A person or beast of blocks, facing +x, its limbs apart so they can swing. */
export function figureModel(look: Look, region: number): FigureParts {
  const body = new Model(), limbs: FigureParts['limbs'] = []
  const limb = (x: number, y: number, z: number, swing: number, w: number, len: number, d: number, c: RGB, tip: RGB) => {
    const model = new Model()
    model.box(-w / 2, -len, -d / 2, w, len, d, c); model.box(-w / 2 - 0.005, -len - 0.005, -d / 2 - 0.005, w + 0.03, 0.09, d + 0.01, tip)
    limbs.push({ model, x, y, z, swing })
    return model
  }
  if (look === 'wolf') {
    const fur = hex('#7a7680'), dark = hex('#55525c'), eye = hex('#ffd54a')
    body.box(-0.45, 0.34, -0.16, 0.85, 0.34, 0.32, fur); body.box(-0.42, 0.64, -0.12, 0.7, 0.07, 0.24, dark)
    body.box(0.3, 0.5, -0.17, 0.34, 0.34, 0.34, fur); body.box(0.62, 0.52, -0.09, 0.2, 0.15, 0.18, hex('#a9a4a8'))
    for (const z of [-0.15, 0.06]) { body.box(0.34, 0.84, z, 0.1, 0.13, 0.09, dark); body.box(0.62, 0.7, z + (z < 0 ? 0.02 : 0), 0.03, 0.05, 0.06, eye, 'glow') }
    body.tube([-0.42, 0.6, 0], [-0.8, 0.48, 0], 0.08, 0.02, 4, dark)
    for (const [x, z, s] of [[-0.32, -0.1, 1], [-0.32, 0.1, -1], [0.28, -0.1, -1], [0.28, 0.1, 1]]) limb(x, 0.38, z, s, 0.11, 0.38, 0.1, fur, dark)
    return { body, limbs }
  }
  const c = buildOf(look, region), low = c.short ? 0.12 : 0, w = 0.2 + (c.wide ?? 0) * 0.05
  const hip = 0.42 - low, neck = 0.86 - low
  body.box(-0.13, hip - 0.04, -w, 0.26, neck - hip + 0.04, w * 2, c.body); body.box(-0.14, hip, -w - 0.01, 0.28, 0.06, w * 2 + 0.02, c.trim)
  if (c.robe) body.box(-0.17, 0.05, -w - 0.03, 0.34, hip, w * 2 + 0.06, c.body)
  if (c.cape) body.quad([-0.2, 0.16, w + 0.04], [-0.2, 0.16, -w - 0.04], [-0.14, neck, -w], [-0.14, neck, w], c.cape)
  if (c.cape) body.quad([-0.2, 0.16, -w - 0.04], [-0.2, 0.16, w + 0.04], [-0.135, neck, w], [-0.135, neck, -w], lit(c.cape, 0.8))
  const hy = neck + 0.01, hs = 0.42
  body.box(-0.2, hy, -hs / 2, 0.4, hs, hs, c.skin)
  const eye = look === 'zombie' || look === 'goblin' ? hex('#ffe066') : DARK, big = c.head === 'skull' ? 0.1 : 0.06
  for (const z of [-0.12, 0.12 - big]) body.box(0.2, hy + 0.13, z, 0.015, 0.11, big, eye)
  const cap = (h: number, k: RGB, brow = 0) => { body.box(-0.22, hy + hs - h, -hs / 2 - 0.015, 0.425 + brow * 0.4, h + 0.04, hs + 0.03, k); body.box(-0.225, hy + 0.04, -hs / 2 - 0.015, 0.2, hs - 0.06, hs + 0.03, k) }
  switch (c.head) {
    case 'hair': cap(0.1, c.hair, 0.02); break
    case 'helm': cap(0.18, c.hair, 0.04); body.box(-0.2, hy + hs + 0.03, -0.03, 0.4, 0.14, 0.06, c.trim); break
    case 'hood': cap(0.12, c.cape ?? c.body, 0.05); for (const z of [-hs / 2 - 0.03, hs / 2 - 0.02]) body.box(-0.2, hy, z, 0.36, hs, 0.05, c.cape ?? c.body); break
    case 'hat': body.tube([0, hy + hs - 0.02, 0], [0, hy + hs + 0.03, 0], 0.4, 0.38, 8, c.trim); body.tube([0, hy + hs, 0], [-0.12, hy + hs + 0.55, 0], 0.26, 0, 7, c.hair); break
    case 'fin': cap(0.06, c.hair); body.box(-0.24, hy + 0.2, -0.03, 0.42, 0.42, 0.06, c.trim); break
    case 'ears': if (!c.short) cap(0.1, c.hair, 0.02); for (const s of [-1, 1]) body.tube([0, hy + 0.2, s * hs / 2], [-0.1, hy + 0.32, s * (hs / 2 + 0.26)], 0.07, 0, 4, c.skin); break
    case 'bald': if (look !== 'zombie') body.box(-0.1, hy + hs, -0.06, 0.2, 0.08, 0.12, c.hair); break
  }
  if (!c.robe) for (const s of [-1, 1]) limb(0, hip, s * 0.1, s, 0.17, hip, 0.16, c.legs, lit(c.legs, 0.65))
  const off = limb(0, neck - 0.03, -w - 0.06, 0.9, 0.12, 0.36, 0.11, lit(c.body, 0.92), c.skin)
  const hand = limb(0, neck - 0.03, w + 0.06, -0.9, 0.12, 0.36, 0.11, lit(c.body, 0.92), c.skin)
  void off
  const steel = hex('#e4eaf2'), wood = hex('#8a5f38')
  switch (c.hold) {
    case 'sword': hand.box(0.04, -0.36, -0.02, 0.08, 0.05, 0.05, wood); hand.box(0.12, -0.42, -0.02, 0.04, 0.17, 0.05, c.trim); hand.box(0.16, -0.36, -0.015, 0.5, 0.06, 0.03, steel); break
    case 'staff': hand.box(0.06, -0.75, -0.02, 0.05, 1.2, 0.05, wood); hand.box(0.02, 0.42, -0.06, 0.13, 0.13, 0.13, c.trim, 'glow'); break
    case 'trident': hand.box(0.06, -0.75, -0.02, 0.05, 1.2, 0.05, wood); for (const z of [-0.12, -0.02, 0.08]) hand.box(0.07, 0.42, z, 0.03, 0.22, 0.03, steel); hand.box(0.07, 0.42, -0.12, 0.03, 0.04, 0.23, steel); break
    case 'club': hand.tube([0.06, -0.34, 0], [0.5, -0.12, 0], 0.03, 0.1, 5, wood); break
    case 'bow': hand.tube([0.1, -0.75, 0], [0.2, -0.36, 0], 0.02, 0.03, 4, wood); hand.tube([0.2, -0.36, 0], [0.1, 0.03, 0], 0.03, 0.02, 4, wood); break
  }
  return { body, limbs }
}
