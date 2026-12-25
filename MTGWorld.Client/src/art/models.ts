import * as THREE from 'three'
import { rng } from '../world/rng.ts'
import { BUILD } from './palette.ts'
import { hex, lit, type RGB } from './pixels.ts'

// Buildings and other solid things, made of flat-coloured faces. x is east, z is south, y is up, and a tile is one unit.

export type Skin = 'plain' | 'brick' | 'roof' | 'glow'
type V3 = [number, number, number]

const scratch = new THREE.Color()
/** The last color asked for, as most faces are of the same one as the face before. */
let was: RGB = [-1, 0, 0], is: V3 = [0, 0, 0]
const linear = (c: RGB): V3 => {
  if (c[0] === was[0] && c[1] === was[1] && c[2] === was[2]) return is
  scratch.setRGB(Math.min(1, c[0] / 255), Math.min(1, c[1] / 255), Math.min(1, c[2] / 255), THREE.SRGBColorSpace)
  was = [c[0], c[1], c[2]]
  return (is = [scratch.r, scratch.g, scratch.b])
}

/** A ball of so many faces: the corners of each, and for each of them which are at the same place, by a number. */
const balls: { at: THREE.Vector3[]; same: number[]; places: number }[] = []
function ball(detail: number) {
  if (balls[detail]) return balls[detail]
  const g = new THREE.IcosahedronGeometry(1, detail).getAttribute('position'), places = new Map<string, number>(), at: THREE.Vector3[] = [], same: number[] = []
  for (let i = 0; i < g.count; i++) {
    const v = new THREE.Vector3().fromBufferAttribute(g, i), key = `${v.x.toFixed(3)},${v.y.toFixed(3)},${v.z.toFixed(3)}`
    if (!places.has(key)) places.set(key, places.size)
    at.push(v); same.push(places.get(key)!)
  }
  return (balls[detail] = { at, same, places: places.size })
}

export class Model {
  readonly parts = new Map<Skin, { pos: number[]; nor: number[]; col: number[]; uv: number[] }>()

  /** A face, as flat as it is or, given a direction for each corner, rounded. */
  tri(a: V3, b: V3, c: V3, color: RGB, skin: Skin = 'plain', round?: [V3, V3, V3]) {
    let p = this.parts.get(skin)
    if (!p) this.parts.set(skin, (p = { pos: [], nor: [], col: [], uv: [] }))
    const u = [b[0] - a[0], b[1] - a[1], b[2] - a[2]], v = [c[0] - a[0], c[1] - a[1], c[2] - a[2]]
    const n = [u[1] * v[2] - u[2] * v[1], u[2] * v[0] - u[0] * v[2], u[0] * v[1] - u[1] * v[0]]
    const l = Math.hypot(n[0], n[1], n[2]) || 1
    const rgb = linear(color)
    const ax = Math.abs(n[0]), ay = Math.abs(n[1]), az = Math.abs(n[2])
    for (const [i, q] of [a, b, c].entries()) {
      p.pos.push(...q)
      if (round) p.nor.push(...round[i])
      else p.nor.push(n[0] / l, n[1] / l, n[2] / l)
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
    const { at: g, same } = ball(1), push: number[] = []
    const at = (i: number): V3 => {
      const k = (push[same[i]] ??= 1 + (r() - 0.5) * rough * 2), v = g[i]
      return [x + v.x * rx * k, y + v.y * ry * k, z + v.z * rz * k]
    }
    for (let i = 0; i < g.length; i += 3) this.tri(at(i), at(i + 1), at(i + 2), lit(c, 0.94 + r() * 0.14))
  }

  /**
   * A smooth body: an egg or a cushion as it is, and with some wear given, a boulder of broad faces with worn edges. The
   * keener, the narrower the edge between one face and the next.
   */
  soft(x: number, y: number, z: number, rx: number, ry: number, rz: number, c: RGB, r: () => number, worn = 0, moss?: RGB, keen = 14) {
    const { at: g, same, places } = ball(worn > 0.15 ? 3 : 2), n = g.length
    // A keen one is cut on every side, so that no part of it is left a ball.
    const cuts = keen > 14 ? Array.from({ length: 13 }, (_, i) => {
      const up = 1 - ((i + 0.5) / 13) * 2, a = i * 2.4 + r() * 0.7, w = Math.sqrt(1 - up * up)
      return { d: new THREE.Vector3(Math.cos(a) * w + (r() - 0.5) * 0.4, up + (r() - 0.5) * 0.4, Math.sin(a) * w + (r() - 0.5) * 0.4).normalize(), at: 1 - worn * (0.4 + r() * 0.6) }
    }) : worn > 0 ? Array.from({ length: 9 }, () => { const d = new THREE.Vector3(r() - 0.5, r() - 0.4, r() - 0.5).normalize(); return { d, at: 1 - worn * (0.35 + r() * 0.65) } }) : []
    const pts: THREE.Vector3[] = [], cut: number[] = [], turned = Array.from({ length: places }, () => new THREE.Vector3()), u = new THREE.Vector3(), w = new THREE.Vector3()
    // The same place is cut the same way in every face it is a corner of.
    const known: number[] = []
    for (let i = 0; i < n; i++) {
      const v = g[i], before = known[same[i]]
      if (before !== undefined) { cut.push(cut[before]); pts.push(pts[before]); continue }
      known[same[i]] = i
      // The nearest cut decides how far out the surface lies, and two that meet are blended.
      let sum = Math.exp(-keen), least = 1, on = 0
      cuts.forEach(({ d, at }, c) => { const f = v.dot(d); if (f <= 0.05) return; sum += Math.exp((-keen * at) / f); if (at / f < least) { least = at / f; on = c + 1 } })
      const far = -Math.log(sum) / keen
      cut.push(on)
      pts.push(new THREE.Vector3(v.x * rx * far, v.y * ry * far, v.z * rz * far))
    }
    for (let i = 0; i < n; i += 3) {
      const f = u.subVectors(pts[i + 1], pts[i]).cross(w.subVectors(pts[i + 2], pts[i]))
      for (let k = i; k < i + 3; k++) turned[same[k]].add(f)
    }
    for (const t of turned) t.normalize()
    const at = (k: number): V3 => [x + pts[k].x, y + pts[k].y, z + pts[k].z], nor = (k: number): V3 => { const t = turned[same[k]]; return [t.x, t.y, t.z] }
    for (let i = 0; i < n; i += 3) {
      const up = (nor(i)[1] + nor(i + 1)[1] + nor(i + 2)[1]) / 3
      // Each face of a keen one has a shade of its own, as cut stone does.
      const shade = keen > 14 ? 0.86 + ((cut[i] * 37) % 11) * 0.025 : 1, face = keen > 14 && cut[i] && cut[i] === cut[i + 1] && cut[i] === cut[i + 2] ? cuts[cut[i] - 1].d : null
      // Lit as the one flat thing it is, and only its edges as round.
      const flat: V3 | null = face && ((n: THREE.Vector3): V3 => [n.x, n.y, n.z])(new THREE.Vector3(face.x / rx, face.y / ry, face.z / rz).normalize())
      this.tri(at(i), at(i + 1), at(i + 2), moss && up > (keen > 14 ? 0.86 : 0.72) ? moss : lit(c, (0.9 + up * 0.14) * shade), 'plain', flat ? [flat, flat, flat] : [nor(i), nor(i + 1), nor(i + 2)])
    }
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

  /** The same in pieces, by squares so many tiles wide, so that of something large only what is in view need be drawn. */
  split(size: number): Model[] {
    const all = new Map<string, Model>()
    for (const [skin, p] of this.parts) for (let t = 0; t < p.pos.length; t += 9) {
      const key = `${Math.floor(p.pos[t] / size)},${Math.floor(p.pos[t + 2] / size)}`
      let m = all.get(key)
      if (!m) all.set(key, (m = new Model()))
      let to = m.parts.get(skin)
      if (!to) m.parts.set(skin, (to = { pos: [], nor: [], col: [], uv: [] }))
      for (let k = t; k < t + 9; k++) { to.pos.push(p.pos[k]); to.nor.push(p.nor[k]); to.col.push(p.col[k]) }
      for (let k = (t / 9) * 6; k < (t / 9) * 6 + 6; k++) to.uv.push(p.uv[k])
    }
    return [...all.values()]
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

/** A town as a landmark: a square of houses about a tower in the manner of the land, behind a low wall with a gate to the south. It fills three and a half tiles each way. */
export function townModel(region: number, v: number): Model {
  const m = new Model(), c = BUILD[region], r = rng(region * 31 + (v > 0.5 ? 7 : 3))
  for (let i = 0; i < 4; i++) r()
  const house = (x: number, z: number, w: number, d: number, h: number, smoke = false) => {
    const wall = lit(c.wall, 0.94 + r() * 0.1), roof = lit(c.roof, 0.84 + r() * 0.34), X = x + w, Z = z + d
    m.box(x, 0, z, w, h, d, wall); m.box(x - 0.025, 0, z - 0.025, w + 0.05, 0.11, d + 0.05, c.stone, 'brick')
    m.gable(x, h, z, w, d, 0.42, roof, wall)
    for (const u of [x - 0.01, X - 0.05]) m.box(u, 0, Z - 0.03, 0.06, h, 0.05, c.trim)
    m.box(x, h - 0.05, Z - 0.02, w, 0.05, 0.04, c.trim)
    // A door, with a window beside it and more above where there is another floor.
    const door = x + w * 0.24
    m.box(door - 0.03, 0, Z - 0.01, 0.23, 0.36, 0.03, c.trim); m.box(door, 0, Z, 0.17, 0.32, 0.035, hex('#7a4a2e'))
    for (let y = 0.2; y < h - 0.2; y += 0.42) for (const u of y < 0.4 ? [0.66] : [0.2, 0.66]) {
      m.box(x + w * u - 0.025, y - 0.025, Z - 0.01, 0.2, 0.22, 0.025, c.trim); opening(m, x + w * u, y, Z + 0.012, 0.15, 0.17, c.glow)
    }
    for (let y = 0.2; y < h - 0.2; y += 0.42) { m.box(X - 0.01, y - 0.025, z + d * 0.4 - 0.025, 0.025, 0.22, 0.2, c.trim); opening(m, X + 0.012, y, z + d * 0.4, 0.15, 0.17, c.glow, true, true) }
    if (smoke) { m.box(x + w * 0.72, h + 0.1, z + d * 0.26, 0.13, 0.46, 0.13, c.stone, 'brick'); m.box(x + w * 0.72 - 0.02, h + 0.54, z + d * 0.26 - 0.02, 0.17, 0.05, 0.17, lit(c.stone, 0.8)) }
  }
  // Paving, and the way in.
  m.box(-1.05, 0, -0.75, 2.1, 0.03, 1.75, lit(c.stone, 0.92), 'brick'); m.box(-0.26, 0, 1, 0.52, 0.03, 0.72, lit(c.stone, 0.86), 'brick')
  house(-1.68, -1.68, 0.82, 0.7, 0.92, true); house(-0.68, -1.72, 0.66, 0.62, 0.56); house(0.86, -1.66, 0.8, 0.72, 0.98)
  house(-1.7, -0.62, 0.72, 0.68, 0.56); house(1, -0.6, 0.7, 0.7, 0.58, true)
  house(-1.62, 0.52, 0.86, 0.7, v > 0.5 ? 0.92 : 0.56, v > 0.5); house(0.78, 0.5, 0.88, 0.72, v > 0.5 ? 0.56 : 0.94, v <= 0.5)
  landmark()
  // A low wall across the front, with lamps at the gate.
  for (const s of [-1, 1]) {
    m.box(s < 0 ? -1.75 : 0.42, 0, 1.42, 1.33, 0.2, 0.12, c.stone, 'brick')
    for (let i = 0; i < 5; i++) m.box((s < 0 ? -1.72 : 0.46) + i * 0.27, 0.2, 1.42, 0.14, 0.06, 0.12, c.stone)
    m.box(s * 0.36 - 0.08, 0, 1.4, 0.16, 0.56, 0.16, lit(c.stone, 0.9), 'brick'); m.box(s * 0.36 - 0.055, 0.56, 1.425, 0.11, 0.13, 0.11, c.glow, 'glow'); m.box(s * 0.36 - 0.08, 0.69, 1.4, 0.16, 0.04, 0.16, c.trim)
  }
  // A stall in the square, a barrel and some crates.
  m.box(0.44, 0, 0.5, 0.05, 0.4, 0.05, c.trim); m.box(0.44, 0, 0.8, 0.05, 0.4, 0.05, c.trim); m.box(0.4, 0.14, 0.5, 0.24, 0.05, 0.35, lit(c.trim, 1.3))
  for (let i = 0; i < 4; i++) m.box(0.36, 0.4 + (i % 2) * 0.005, 0.45 + i * 0.11, 0.34, 0.04, 0.11, i % 2 ? hex('#f3ead0') : c.spire)
  m.tube([-0.58, 0, 0.86], [-0.58, 0.2, 0.86], 0.08, 0.08, 7, lit(c.trim, 1.25)); m.box(-0.66, 0, 0.58, 0.15, 0.15, 0.15, lit(c.trim, 1.5)); m.box(-0.63, 0.15, 0.6, 0.1, 0.1, 0.1, lit(c.trim, 1.35))
  return m

  /** What the town is known by from afar, which stands behind the square. */
  function landmark() {
    const x = 0.12, z = -0.5
    switch (region) {
      case 0: {
        // A bell tower.
        m.box(x - 0.32, 0, z - 0.32, 0.64, 1.7, 0.64, c.stone, 'brick'); m.box(x - 0.37, 1.7, z - 0.37, 0.74, 0.08, 0.74, c.trim)
        for (const [u, w] of [[-0.32, -0.32], [0.22, -0.32], [-0.32, 0.22], [0.22, 0.22]]) m.box(x + u, 1.78, z + w, 0.1, 0.36, 0.1, c.stone)
        m.tube([x, 1.82, z], [x, 2.06, z], 0.15, 0.07, 8, c.spire); m.spire(x - 0.34, 2.14, z - 0.34, 0.68, 0.68, 0.95, c.spire)
        opening(m, x - 0.09, 1.0, z + 0.32, 0.18, 0.34, c.glow); opening(m, x + 0.32, 1.0, z - 0.09, 0.18, 0.34, c.glow, true, true)
        break
      }
      case 1: {
        // A lighthouse, banded.
        for (let i = 0; i < 5; i++) m.tube([x, i * 0.42, z], [x, (i + 1) * 0.42, z], 0.42 - i * 0.035, 0.385 - i * 0.035, 10, i % 2 ? c.spire : c.wall)
        m.tube([x, 2.1, z], [x, 2.17, z], 0.36, 0.36, 10, c.trim); m.tube([x, 2.17, z], [x, 2.46, z], 0.18, 0.18, 8, c.glow, 'glow'); m.tube([x, 2.46, z], [x, 2.85, z], 0.32, 0, 10, c.spire)
        break
      }
      case 2: {
        // A tower that has settled, and graves before it.
        for (let i = 0; i < 4; i++) m.box(x - 0.3 + i * 0.045, i * 0.55, z - 0.3 - i * 0.02, 0.6 - i * 0.03, 0.57, 0.6 - i * 0.03, lit(c.stone, 0.9 + i * 0.07), 'brick')
        m.spire(x - 0.2, 2.2, z - 0.38, 0.54, 0.54, 1.25, c.spire)
        for (const y of [0.8, 1.45]) { opening(m, x - 0.05 + y * 0.05, y, z + 0.28 - y * 0.03, 0.16, 0.3, c.glow); opening(m, x + 0.3 + y * 0.04, y, z - 0.12, 0.16, 0.3, c.glow, true, true) }
        for (const [u, w] of [[-0.5, 0.02], [-0.32, 0.2], [0.4, 0.12]]) m.box(u, 0, w, 0.12, 0.2, 0.05, hex('#8d8996'))
        break
      }
      case 3: {
        // A forge, whose chimney glows.
        m.box(x - 0.46, 0, z - 0.34, 0.92, 0.7, 0.68, c.stone, 'brick'); m.box(x - 0.5, 0.7, z - 0.38, 1, 0.07, 0.76, c.trim); opening(m, x - 0.36, 0, z + 0.34, 0.34, 0.36, c.glow)
        m.tube([x + 0.16, 0.7, z], [x + 0.16, 2.2, z], 0.3, 0.2, 8, lit(c.stone, 0.85), 'brick'); m.tube([x + 0.16, 2.2, z], [x + 0.16, 2.32, z], 0.25, 0.25, 8, c.trim); m.tube([x + 0.16, 2.32, z], [x + 0.16, 2.36, z], 0.17, 0.17, 8, c.glow, 'glow')
        m.tube([x - 0.3, 0.7, z - 0.1], [x - 0.3, 1.3, z - 0.1], 0.13, 0.1, 7, lit(c.stone, 0.95), 'brick')
        break
      }
      case 5: {
        // A windmill.
        m.tube([x, 0, z], [x, 1.75, z], 0.42, 0.27, 8, c.wall); m.tube([x, 1.75, z], [x, 2.15, z], 0.32, 0, 8, c.roof); m.tube([x, 0.9, z], [x, 0.96, z], 0.4, 0.4, 8, c.trim)
        opening(m, x - 0.08, 1.2, z + 0.31, 0.16, 0.22, c.glow)
        const hub: V3 = [x, 1.78, z + 0.42]; m.tube([x, 1.78, z + 0.2], hub, 0.06, 0.06, 6, c.trim)
        for (let i = 0; i < 4; i++) {
          const a = 0.5 + i * 1.571, u = Math.cos(a), w = Math.sin(a), at = (d: number, s: number): V3 => [x + u * d - w * s, 1.78 + w * d + u * s, z + 0.4]
          m.tube(at(0, 0), at(0.98, 0), 0.028, 0.02, 4, c.trim)
          for (const back of [false, true]) { const q = [at(0.2, 0.02), at(0.95, 0.02), at(0.95, 0.24), at(0.2, 0.2)] as const; if (back) m.quad(q[3], q[2], q[1], q[0], hex('#f3e6ee')); else m.quad(q[0], q[1], q[2], q[3], i % 2 ? hex('#f3e6ee') : lit(c.spire, 1.15)) }
        }
        break
      }
      case 6: {
        // The ribs of something enormous, which the town has moved into, and a cistern on legs.
        for (let i = 0; i < 4; i++) for (const s of [-1, 1]) {
          const X = -1.2 + i * 0.8, big = 1 - Math.abs(i - 1.5) * 0.12, at = (t: number): V3 => [X + 0.12 * t, Math.sin(t * 1.75) * 2.35 * big, z + s * Math.cos(t * 1.62) * 1.15 * big]
          for (let k = 0; k < 6; k++) m.tube(at(k / 6), at((k + 1) / 6), 0.095 - k * 0.008, 0.087 - k * 0.008, 6, lit(hex('#f3ead4'), 0.86 + k * 0.03))
        }
        for (const [u, w] of [[-0.2, -0.2], [0.2, -0.2], [-0.2, 0.2], [0.2, 0.2]]) m.box(x + u - 0.03, 0, z + w - 0.03, 0.06, 1, 0.06, c.trim)
        m.tube([x, 1, z], [x, 1.55, z], 0.32, 0.32, 9, c.spire); m.tube([x, 1.55, z], [x, 1.8, z], 0.36, 0, 9, c.roof); opening(m, x - 0.06, 1.15, z + 0.31, 0.12, 0.2, c.glow)
        break
      }
      case 8: {
        // An orrery on a drum, which shows where everything is; or was.
        m.tube([x, 0, z], [x, 1.05, z], 0.44, 0.4, 10, c.stone, 'brick'); m.tube([x, 1.05, z], [x, 1.13, z], 0.48, 0.48, 10, c.trim); m.tube([x, 1.13, z], [x, 1.4, z], 0.4, 0.16, 10, c.roof); m.tube([x, 1.4, z], [x, 1.62, z], 0.05, 0.05, 6, c.trim)
        opening(m, x - 0.09, 0.45, z + 0.38, 0.18, 0.3, c.glow); rings(m, x, 1.98, z, 0.56, c.spire); m.blob(x, 1.98, z, 0.17, 0.17, 0.17, hex('#e6b95c'), r, 0)
        break
      }
      case 7: {
        // A clock tower, with some of its works outside.
        m.box(x - 0.34, 0, z - 0.34, 0.68, 1.95, 0.68, c.stone, 'brick'); m.box(x - 0.4, 1.95, z - 0.4, 0.8, 0.08, 0.8, c.trim); m.spire(x - 0.36, 2.03, z - 0.36, 0.72, 0.72, 0.7, c.roof)
        m.tube([x, 1.5, z + 0.33], [x, 1.5, z + 0.38], 0.27, 0.27, 12, c.trim); m.tube([x, 1.5, z + 0.38], [x, 1.5, z + 0.385], 0.22, 0.22, 12, c.glow, 'glow'); m.tube([x, 1.5, z + 0.385], [x, 1.5, z + 0.39], 0.22, 0, 12, c.glow, 'glow')
        m.box(x - 0.015, 1.5, z + 0.39, 0.03, 0.17, 0.02, c.trim); m.box(x, 1.485, z + 0.39, 0.12, 0.03, 0.02, c.trim)
        for (const [u, y, f] of [[0.5, 0.75, 0.34], [0.62, 1.28, 0.22]]) {
          m.tube([x + u, y, z + 0.24], [x + u, y, z + 0.34], f, f, 12, c.spire); m.tube([x + u, y, z + 0.34], [x + u, y, z + 0.345], f, 0, 12, lit(c.spire, 0.85)); m.tube([x + u, y, z + 0.3], [x + u, y, z + 0.4], 0.07, 0.07, 8, c.trim)
          for (let i = 0; i < 9; i++) { const a = (i / 9) * Math.PI * 2; m.tube([x + u + Math.cos(a) * f * 0.95, y + Math.sin(a) * f * 0.95, z + 0.29], [x + u + Math.cos(a) * f * 1.2, y + Math.sin(a) * f * 1.2, z + 0.29], 0.055, 0.045, 4, lit(c.spire, 0.95)) }
        }
        break
      }
      default: {
        // A great tree that people live in.
        const bark = hex('#6b4a30'), leaf = hex('#4f9a48')
        m.tube([x, 0, z], [x, 0.35, z], 0.46, 0.31, 8, lit(bark, 0.9)); m.tube([x, 0.35, z], [x, 1.7, z], 0.31, 0.24, 8, bark); m.tube([x, 1.05, z], [x, 1.12, z], 0.42, 0.42, 9, lit(bark, 1.4))
        opening(m, x - 0.08, 0, z + 0.36, 0.17, 0.32, DARK, false); opening(m, x - 0.07, 0.66, z + 0.29, 0.14, 0.18, c.glow); opening(m, x + 0.28, 1.22, z - 0.07, 0.14, 0.18, c.glow, true, true)
        for (let i = 0; i < 5; i++) { const a = i * 1.26 + 0.4; m.blob(x + Math.cos(a) * 0.5, 1.85, z + Math.sin(a) * 0.5, 0.45, 0.36, 0.45, lit(leaf, 0.85 + r() * 0.1), r, 0.12) }
        m.blob(x, 2.25, z, 0.66, 0.52, 0.66, lit(leaf, 1.08), r, 0.12)
      }
    }
  }
}

/** Three hoops of metal about one middle, each tipped its own way, with a small world on each. */
function rings(m: Model, x: number, y: number, z: number, far: number, c: RGB) {
  const n = 18
  for (const [i, [tip, way]] of [[0.35, 0.3], [1.15, 1.9], [0.8, 4.1]].entries()) {
    const d = far * (1 - i * 0.18), at = (k: number): V3 => {
      const a = (k / n) * Math.PI * 2, u = Math.cos(a) * d, v = Math.sin(a) * d
      return [x + u * Math.cos(way) - v * Math.cos(tip) * Math.sin(way), y + v * Math.sin(tip), z + u * Math.sin(way) + v * Math.cos(tip) * Math.cos(way)]
    }
    for (let k = 0; k < n; k++) m.tube(at(k), at(k + 1), far * 0.05, far * 0.05, 5, lit(c, 0.88 + i * 0.12))
    const q = at(2 + i * 5), s = far * 0.13; m.tube([q[0], q[1] - s, q[2]], q, s * 0.4, s, 7, lit(c, 0.8)); m.tube(q, [q[0], q[1] + s, q[2]], s, s * 0.4, 7, lit(c, 1.2))
  }
}

/** The keep of the land with no color: a great engine that has never been started, asleep on its steps. */
function engineModel(): Model {
  const m = new Model(), c = BUILD[8], n = 8, turn = Math.PI / 8, brass = c.spire
  m.tube([0, 0, 0], [0, 0.35, 0], 2.35, 2.3, n, c.stone, 'brick', turn); m.tube([0, 0.35, 0], [0, 0.42, 0], 2.36, 2.36, n, c.trim, 'plain', turn)
  m.tube([0, 0.42, 0], [0, 1.5, 0], 1.75, 1.65, n, c.wall, 'brick', turn); m.tube([0, 1.5, 0], [0, 1.62, 0], 1.78, 1.78, n, brass, 'plain', turn)
  m.tube([0, 1.62, 0], [0, 2.7, 0], 1.2, 1.1, n, c.stone, 'brick', turn); m.tube([0, 2.7, 0], [0, 2.82, 0], 1.24, 1.24, n, brass, 'plain', turn); m.tube([0, 2.82, 0], [0, 3.3, 0], 1.12, 0.5, n, c.roof, 'plain', turn)
  m.tube([0, 3.3, 0], [0, 3.55, 0], 0.3, 0.22, 8, c.trim)
  // Four stacks at the corners, tied to the middle by pipes.
  for (const sx of [-1, 1]) for (const sz of [-1, 1]) {
    const x = sx * 1.72, z = sz * 1.72, tall = sz < 0 ? 3.1 : 2.3
    m.tube([x, 0, z], [x, tall, z], 0.36, 0.28, 8, lit(c.wall, 0.94), 'brick'); for (const y of [0.7, 1.5, tall]) m.tube([x, y, z], [x, y + 0.09, z], 0.38, 0.38, 8, brass)
    m.tube([x, tall + 0.09, z], [x, tall + 0.14, z], 0.2, 0.2, 8, c.glow, 'glow'); m.tube([x, 1.95, z], [x * 0.5, 2.25, z * 0.5], 0.1, 0.1, 6, brass)
  }
  // What it is all for: hoops about a cold white light.
  rings(m, 0, 4.55, 0, 1.1, brass); m.tube([0, 4.2, 0], [0, 4.55, 0], 0, 0.28, 6, lit(c.glow, 0.86), 'glow'); m.tube([0, 4.55, 0], [0, 4.95, 0], 0.28, 0, 6, c.glow, 'glow')
  for (const y of [0.85, 2.0]) for (const u of [-0.75, 0.57]) { const d = y < 1 ? 1.6 : 1.08, w = u * (y < 1 ? 1 : 0.65); opening(m, w, y, d, 0.18, 0.34, c.glow); opening(m, d, y, w, 0.18, 0.34, c.glow, true, true) }
  // The wheel over the door, and the door.
  m.tube([0, 1.72, 1.55], [0, 1.72, 1.7], 0.42, 0.42, 12, brass); m.tube([0, 1.72, 1.7], [0, 1.72, 1.71], 0.28, 0.28, 12, c.trim); for (let i = 0; i < 10; i++) { const a = (i / 10) * Math.PI * 2; m.tube([Math.cos(a) * 0.4, 1.72 + Math.sin(a) * 0.4, 1.63], [Math.cos(a) * 0.54, 1.72 + Math.sin(a) * 0.54, 1.63], 0.08, 0.06, 4, brass) }
  m.box(-0.55, 0, 1.5, 1.1, 1.2, 0.72, c.stone, 'brick'); m.box(-0.6, 1.2, 1.46, 1.2, 0.09, 0.8, c.trim); opening(m, -0.42, 0, 2.22, 0.84, 0.95, c.trim, false); opening(m, -0.32, 0, 2.24, 0.64, 0.82, DARK, false)
  return m
}

export function keepModel(region: number): Model {
  if (region === 8) return engineModel()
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
  if (region === 0 || region === 7) {
    // A dry stone wall.
    box(0, 0, 0.32, 1, 0.34, 0.36, c.stone, 'brick')
    for (let n = 0; n < 3; n++) box(n / 3 + 0.01, 0.34, 0.3, 0.31, 0.08 + ((v * 7 + n) % 1) * 0.05, 0.4, lit(c.stone, 0.9 + ((v * 5 + n * 0.3) % 1) * 0.2))
  } else if (region === 8) {
    // A length of pipe.
    const p = (along: number): [number, number, number] => (alongX ? [i + along, y + 0.2, j + 0.5] : [i + 0.5, y + 0.2, j + along])
    m.tube(p(0), p(1), 0.2, 0.2, 9, lit(c.stone, 1.05 + v * 0.1)); for (const at of [0.02, 0.86]) m.tube(p(at), p(at + 0.12), 0.25, 0.25, 9, c.spire)
  } else if (region === 2) {
    // A leaning fence.
    for (let n = 0; n < 4; n++) box(n / 4 + 0.05, 0, 0.4, 0.14, 0.4 + ((v * 9 + n * 0.37) % 1) * 0.16, 0.2, hex('#a99cb3'))
    box(0, 0.2, 0.38, 1, 0.1, 0.24, hex('#8a7d95'))
  } else {
    // A fallen trunk.
    const bark = hex(region === 1 ? '#c2ab88' : region === 5 ? '#ddd5ca' : region === 6 ? '#d8cbb2' : '#7d5a38'), end = lit(bark, 1.3)
    const p = (along: number): [number, number, number] => (alongX ? [i + along, y + 0.2, j + 0.5] : [i + 0.5, y + 0.2, j + along])
    m.tube(p(0), p(1), 0.23, 0.23, 7, lit(bark, 0.92 + v * 0.16))
    m.tube(p(0.99), p(1.005), 0.235, 0.2, 7, end)
    m.tube(p(0.01), p(-0.005), 0.235, 0.2, 7, end)
    if (v > 0.6 && region !== 6) box(0.4, 0.36, 0.4, 0.2, 0.1, 0.16, hex('#5f9a48'))
  }
}
