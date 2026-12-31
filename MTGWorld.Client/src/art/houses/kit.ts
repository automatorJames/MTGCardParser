import { BUILD } from '../palette.ts'
import { Model, type Skin } from '../models.ts'
import { hex, lit, type RGB } from '../pixels.ts'

// What the houses of the towns are put together from: roofs of every shape, windows, doors and chimneys. x is east, z south, y up.

const WOOD = hex('#8a5f3a'), BONE = hex('#f3ead4')

export type V3 = [number, number, number]
export type Rect = { x0: number; z0: number; x1: number; z1: number }

/** Half the outline of a roof from its eave to its ridge: how far out, and how high. */
const PROFILES = {
  gable: [[1, 0], [0, 1]],
  gambrel: [[1, 0], [0.66, 0.68], [0, 1]],
  barrel: [[1, 0], [0.92, 0.4], [0.7, 0.72], [0.38, 0.94], [0, 1]],
  thatch: [[1, 0], [0.8, 0.36], [0.42, 0.8], [0.14, 0.98], [0, 1]],
  flared: [[1, 0], [0.7, 0.16], [0.3, 0.62], [0, 1]],
} as const
/** One that goes up from all sides: how wide it is, and how high. */
const LOFTS = {
  cone: [[1, 0], [0, 1]],
  dome: [[1, 0], [0.95, 0.35], [0.78, 0.67], [0.45, 0.92], [0, 1]],
  onion: [[0.9, 0], [1.1, 0.2], [0.98, 0.42], [0.5, 0.64], [0.13, 0.82], [0, 1]],
  witch: [[1, 0], [0.55, 0.24], [0.3, 0.55], [0, 1]],
  tent: [[1, 0], [0.62, 0.24], [0.28, 0.6], [0, 1]],
  mansard: [[1, 0], [0.74, 0.72], [0, 1]],
  cap: [[0.7, -0.12], [1, 0], [0.96, 0.3], [0.75, 0.66], [0.4, 0.92], [0, 1]],
} as const
export type Ridged = keyof typeof PROFILES
export type Pointed = keyof typeof LOFTS

export class Builder extends Model {
  readonly r: () => number
  readonly c: (typeof BUILD)[number]
  readonly region: number
  constructor(region: number, r: () => number) { super(); this.r = r; this.c = BUILD[region]; this.region = region }

  /** What the corners and the face of a wall are made of, in the manner of the land. */
  dress({ x0, x1, z1 }: Rect, y0: number, y1: number, wall: RGB) {
    const { c, r, region } = this, b = this, h = y1 - y0, wide = x1 - x0, z = z1
    if (region === 0) {
      for (const x of [x0 - 0.02, x1 - 0.1]) b.box(x, y0, z - 0.08, 0.12, h, 0.12, c.trim)
      b.box(x0, y1 - 0.1, z - 0.04, wide, 0.1, 0.08, c.trim)
      if (y0 > 0.5) { b.box(x0, y0, z - 0.04, wide, 0.1, 0.08, c.trim); for (const [a, e] of [[x0 + 0.08, x0 + 0.42], [x1 - 0.08, x1 - 0.42]]) b.beam([a, y0 + 0.1, z + 0.01], [e, y1 - 0.1, z + 0.01], 0.05, c.trim) }
    } else if (region === 1) for (let y = y0 + 0.2; y < y1 - 0.05; y += 0.2) b.box(x0 - 0.01, y, z - 0.03, wide + 0.02, 0.03, 0.045, lit(wall, 0.84))
    else if (region === 2) { for (let i = 0; i < 3; i++) { const x = x0 + 0.15 + r() * (wide - 0.6), y = y0 + 0.25 + r() * (h - 0.4); b.box(x, y, z - 0.02, 0.4, 0.07, 0.035, lit(wall, 0.7)) } b.beam([x0 + 0.04, y0, z], [x0 + 0.1, y1, z], 0.06, c.trim); b.beam([x1 - 0.04, y0, z], [x1 - 0.12, y1, z], 0.06, c.trim) }
    else if (region === 3) for (let x = x0 + 0.2; x < x1 - 0.1; x += 0.36) b.tube([x, y1 - 0.2, z - 0.05], [x, y1 - 0.2, z + 0.13], 0.05, 0.05, 5, c.trim)
    else if (region === 4) { for (let y = y0 + 0.12; y < y1; y += 0.24) for (const x of [x0, x1]) b.tube([x, y, z - 0.1], [x, y, z + 0.1], 0.115, 0.115, 6, y % 0.48 < 0.24 ? lit(WOOD, 1.15) : WOOD); for (let y = y0 + 0.24; y < y1 - 0.05; y += 0.24) b.box(x0, y - 0.015, z - 0.03, wide, 0.03, 0.04, lit(wall, 0.72)) }
    else if (region === 5) { if (y0 < 0.1) b.box(x0 - 0.03, 0, z - 0.03, wide + 0.06, 0.5, 0.05, c.stone, 'brick') }
    else if (region === 6) for (const [x, s] of [[x0, 1], [x1, -1]]) { b.tube([x, y0, z], [x + s * 0.05, y0 + h * 0.55, z + 0.05], 0.08, 0.065, 6, BONE); b.tube([x + s * 0.05, y0 + h * 0.55, z + 0.05], [x, y1, z], 0.065, 0.09, 6, BONE) }
    else if (region === 7) { for (const y of [y0 + 0.02, y1 - 0.12]) { b.box(x0 - 0.02, y, z - 0.03, wide + 0.04, 0.1, 0.06, c.trim); for (let x = x0 + 0.12; x < x1; x += 0.34) b.box(x, y + 0.03, z + 0.025, 0.05, 0.05, 0.02, c.spire) } }
    else { for (let x = x0 + wide / 3; x < x1 - 0.1; x += wide / 3) b.box(x, y0, z - 0.03, 0.03, h, 0.045, lit(wall, 0.78)); b.box(x0 - 0.02, y1 - 0.1, z - 0.03, wide + 0.04, 0.08, 0.06, c.spire) }
  }

  /** Draws something, and then moves every corner of it: to lean, to turn or to bend it. */
  moved(draw: () => void, f: (p: V3) => V3) {
    const from = new Map([...this.parts].map(([skin, p]) => [skin, p.pos.length]))
    draw()
    for (const [skin, { pos, nor }] of this.parts) for (let i = from.get(skin) ?? 0; i < pos.length; i += 9) {
      const [a, b, c] = [0, 3, 6].map(k => f([pos[i + k], pos[i + k + 1], pos[i + k + 2]]))
      const u = [b[0] - a[0], b[1] - a[1], b[2] - a[2]], v = [c[0] - a[0], c[1] - a[1], c[2] - a[2]]
      const n = [u[1] * v[2] - u[2] * v[1], u[2] * v[0] - u[0] * v[2], u[0] * v[1] - u[1] * v[0]], l = Math.hypot(n[0], n[1], n[2]) || 1
      ;[a, b, c].forEach((p, k) => { for (let j = 0; j < 3; j++) { pos[i + k * 3 + j] = p[j]; nor[i + k * 3 + j] = n[j] / l } })
    }
  }
  /** Turned about a spot, seen from above: a quarter turn takes what faces south to the east. */
  turned(x: number, z: number, a: number, draw: () => void) { const s = Math.sin(a), c = Math.cos(a); this.moved(draw, ([u, y, w]) => [x + (u - x) * c + (w - z) * s, y, z - (u - x) * s + (w - z) * c]) }
  /** Tipped to the side about a spot, as a hanging or a leaning thing is. */
  tipped(x: number, y: number, a: number, draw: () => void) { const s = Math.sin(a), c = Math.cos(a); this.moved(draw, ([u, v, w]) => [x + (u - x) * c - (v - y) * s, y + (u - x) * s + (v - y) * c, w]) }

  /** A roof with a ridge over a rectangle, east to west or north to south, with its two ends walled up. */
  ridged(kind: Ridged, { x0, z0, x1, z1 }: Rect, y: number, rise: number, roof: RGB, wall: RGB, ns = false, over = 0.16) {
    const at = (along: number, across: number, up: number): V3 => (ns ? [across, up, along] : [along, up, across])
    const [a0, a1, c0, c1] = ns ? [z0, z1, x0, x1] : [x0, x1, z0, z1], mid = (c0 + c1) / 2, half = (c1 - c0) / 2, p = PROFILES[kind]
    const face = (a: V3, b: V3, c: V3, d: V3, flip: boolean, color: RGB, skin: Skin) => { if (flip) this.quad(d, c, b, a, color, skin); else this.quad(a, b, c, d, color, skin) }
    for (const s of [-1, 1]) for (let i = 0; i + 1 < p.length; i++) {
      const [u, v] = p[i], [u2, v2] = p[i + 1], steep = (v2 - v) / Math.max(0.05, u - u2)
      const low = i ? 0 : over, n = mid + s * (half * u + low), f = mid + s * half * u2, yn = y + 0.05 + rise * v - (i ? 0 : low * steep * rise / half), yf = y + 0.05 + rise * v2, flip = (s > 0) === ns
      face(at(a0 - over, n, yn), at(a1 + over, n, yn), at(a1 + over, f, yf), at(a0 - over, f, yf), flip, lit(roof, 1 - i * 0.02), 'roof')
      // The edge of it, seen from the end, as thick as a hand.
      for (const [a, out] of [[a0 - over, true], [a1 + over, false]] as const) { const q: [V3, V3, V3, V3] = [at(a, n, yn - 0.09), at(a, f, yf - 0.09), at(a, f, yf), at(a, n, yn)]; this.quad(...q, lit(roof, 0.72)); this.quad(q[3], q[2], q[1], q[0], lit(roof, 0.72)); void out }
      if (!i) { const q: [V3, V3, V3, V3] = [at(a0 - over, n, yn - 0.09), at(a1 + over, n, yn - 0.09), at(a1 + over, n, yn), at(a0 - over, n, yn)]; face(...q, flip, lit(roof, 0.72), 'plain') }
      for (const [a, east] of [[a0, false], [a1, true]] as const) {
        const t: [V3, V3, V3] = [at(a, mid, y), at(a, mid + s * half * u, y + rise * v), at(a, mid + s * half * u2, y + rise * v2)]
        this.tri(...t, wall); this.tri(t[2], t[1], t[0], wall); void east
      }
    }
  }

  /** A roof that rises from all sides, over a rectangle, whose long side keeps a ridge. */
  hipped(kind: Pointed, { x0, z0, x1, z1 }: Rect, y: number, rise: number, c: RGB, over = 0.14, skin: Skin = 'roof') {
    const cx = (x0 + x1) / 2, cz = (z0 + z1) / 2, hx = (x1 - x0) / 2 + over, hz = (z1 - z0) / 2 + over, k = Math.min(hx, hz)
    const ring = ([s, v]: readonly [number, number]): V3[] => { const a = hx - k * (1 - s), b = hz - k * (1 - s), h = y + rise * v; return [[cx - a, h, cz + b], [cx + a, h, cz + b], [cx + a, h, cz - b], [cx - a, h, cz - b]] }
    this.rings(LOFTS[kind].map(ring), c, skin)
    this.box(cx - hx, y - 0.07, cz - hz, hx * 2, 0.07, hz * 2, lit(c, 0.72))
  }
  /** The same over a round wall. */
  round(kind: Pointed, x: number, z: number, y: number, r: number, rise: number, c: RGB, sides = 10, skin: Skin = 'roof') {
    this.rings(LOFTS[kind].map(([s, v]) => Array.from({ length: sides }, (_, i): V3 => { const a = Math.PI / 2 - ((i + 0.5) / sides) * Math.PI * 2; return [x + Math.cos(a) * r * s, y + rise * v, z + Math.sin(a) * r * s] })), c, skin)
  }
  private rings(all: V3[][], c: RGB, skin: Skin) {
    for (let i = 0; i + 1 < all.length; i++) { const a = all[i], b = all[i + 1], n = a.length; for (let k = 0; k < n; k++) this.quad(a[k], a[(k + 1) % n], b[(k + 1) % n], b[k], lit(c, 0.94 + (i / all.length) * 0.12), skin) }
  }

  /** A flat round thing facing south, as a window, a clock or a sign. */
  disc(x: number, y: number, z: number, r: number, deep: number, c: RGB, skin: Skin = 'plain', sides = 10) { this.tube([x, y, z], [x, y, z + deep], r, r, sides, c, skin) }
  /** A small one is of few faces: a petal is no more than a pixel or two. */
  ball(x: number, y: number, z: number, r: number, c: RGB, squash = 1) { if (r < 0.1) { const h = r * squash; this.tube([x, y - h, z], [x, y + h * 0.1, z], r * 0.3, r, 5, lit(c, 0.92)); this.tube([x, y + h * 0.1, z], [x, y + h, z], r, r * 0.25, 5, c); return }
    this.blob(x, y, z, r, r * squash, r, c, () => 0.5, 0) }
  beam(a: V3, b: V3, thick: number, c: RGB) { this.tube(a, b, thick, thick, 4, c, 'plain', Math.PI / 4) }

  window(kind: WindowKind, x: number, y: number, z: number, more: { shutters?: RGB; box?: RGB; w?: number } = {}) {
    const { c } = this, w = more.w ?? { square: 0.4, tall: 0.26, round: 0.4, wide: 0.62, arched: 0.34, slit: 0.14 }[kind], h = { square: 0.48, tall: 0.66, round: 0.4, wide: 0.42, arched: 0.44, slit: 0.5 }[kind]
    if (kind === 'round') { this.disc(x, y + 0.24, z - 0.02, 0.29, 0.05, c.trim); this.disc(x, y + 0.24, z, 0.21, 0.05, c.glow, 'glow'); this.box(x - 0.2, y + 0.225, z + 0.045, 0.4, 0.03, 0.02, c.trim); this.box(x - 0.015, y + 0.04, z + 0.045, 0.03, 0.4, 0.02, c.trim); return }
    if (kind === 'arched') { this.disc(x, y + h, z - 0.02, w / 2 + 0.07, 0.045, c.trim); this.disc(x, y + h, z, w / 2, 0.045, c.glow, 'glow') }
    this.box(x - w / 2 - 0.07, y - 0.06, z - 0.02, w + 0.14, h + (kind === 'arched' ? 0.06 : 0.13), 0.05, c.trim); this.box(x - w / 2, y, z, w, h, 0.045, c.glow, 'glow')
    this.box(x - w / 2 - 0.1, y - 0.1, z - 0.02, w + 0.2, 0.05, 0.12, lit(c.trim, 1.15))
    if (kind !== 'slit') this.box(x - 0.015, y, z + 0.04, 0.03, h, 0.02, c.trim)
    if (kind === 'wide' || kind === 'square') this.box(x - w / 2, y + h * 0.55, z + 0.04, w, 0.03, 0.02, c.trim)
    if (kind === 'wide') for (const s of [-1, 1]) this.box(x + s * w * 0.27 - 0.012, y, z + 0.04, 0.024, h, 0.02, c.trim)
    if (more.shutters) for (const s of [-1, 1]) { const X = x + s * (w / 2 + 0.16) - 0.085; this.box(X, y - 0.04, z - 0.01, 0.17, h + 0.08, 0.05, more.shutters); for (let i = 0; i < 3; i++) this.box(X + 0.025, y + 0.04 + i * h * 0.32, z + 0.04, 0.12, 0.05, 0.012, lit(more.shutters, 0.78)) }
    if (more.box) { this.box(x - w / 2 - 0.06, y - 0.2, z, w + 0.12, 0.13, 0.17, lit(c.trim, 1.35)); for (let i = 0; i < 4; i++) this.ball(x - w / 2 + 0.03 + (i * (w - 0.06)) / 3, y - 0.05, z + 0.09, 0.075, i % 2 ? more.box : hex('#5f9a48')) }
  }

  door(kind: DoorKind, x: number, z: number, c: RGB) {
    const { trim, stone, glow } = this.c, brass = hex('#e6c35c')
    this.box(x - 0.46, 0, z - 0.02, 0.92, 0.07, 0.2, stone, 'brick')
    if (kind === 'round') {
      this.disc(x, 0.56, z - 0.02, 0.59, 0.06, trim, 'plain', 14); this.disc(x, 0.56, z, 0.49, 0.07, c, 'plain', 14); this.disc(x, 0.72, z + 0.05, 0.13, 0.04, glow, 'glow', 8); this.disc(x + 0.26, 0.5, z + 0.06, 0.04, 0.05, brass, 'plain', 6)
      for (const u of [-0.24, 0, 0.24]) this.box(x + u - 0.01, 0.14, z + 0.068, 0.02, u ? 0.4 : 0.42, 0.008, lit(c, 0.75))
      return
    }
    const w = kind === 'double' ? 0.86 : 0.58, h = kind === 'arched' ? 0.88 : 1.06
    if (kind === 'arched') { this.disc(x, h, z - 0.02, w / 2 + 0.1, 0.06, trim); this.disc(x, h, z, w / 2, 0.07, c); this.disc(x, h + 0.02, z + 0.04, 0.14, 0.04, glow, 'glow', 8) }
    this.box(x - w / 2 - 0.1, 0, z - 0.03, w + 0.2, h + (kind === 'arched' ? 0 : 0.12), 0.07, trim); this.box(x - w / 2, 0.07, z, w, h - 0.07, 0.07, c)
    if (kind === 'double') { this.box(x - 0.015, 0.07, z + 0.065, 0.03, h - 0.07, 0.012, lit(c, 0.6)); for (const s of [-1, 1]) { this.box(x + s * 0.2 - 0.11, 0.62, z + 0.06, 0.22, 0.26, 0.02, glow, 'glow'); this.disc(x + s * 0.06, 0.52, z + 0.06, 0.03, 0.04, brass, 'plain', 6) } return }
    if (kind === 'planks') for (const u of [-0.15, 0, 0.15]) this.box(x + u - 0.01, 0.08, z + 0.065, 0.02, h - 0.1, 0.01, lit(c, 0.7))
    if (kind === 'half') { this.box(x - w / 2, 0.54, z + 0.06, w, 0.05, 0.05, lit(c, 0.7)); this.box(x - 0.17, 0.68, z + 0.055, 0.34, 0.27, 0.03, glow, 'glow') }
    if (kind === 'planks') for (const y of [0.24, 0.8]) this.box(x - w / 2, y, z + 0.066, w * 0.8, 0.05, 0.012, hex('#3a3640'))
    this.disc(x + w / 2 - 0.1, 0.5, z + 0.05, 0.035, 0.05, brass, 'plain', 6)
  }

  /** A chimney from a height to another, and where its smoke comes out. */
  chimney(kind: ChimneyKind, x: number, z: number, from: number, to: number): V3 {
    const { stone, trim, spire, glow } = this.c, h = to - from
    if (kind === 'pipe') { this.tube([x, from, z], [x, to, z], 0.09, 0.09, 7, lit(trim, 1.2)); this.tube([x, to - 0.04, z], [x, to + 0.12, z], 0.17, 0.02, 7, trim); this.tube([x, from + h * 0.5, z], [x, from + h * 0.5 + 0.06, z], 0.12, 0.12, 7, spire) }
    else if (kind === 'elbow') { this.tube([x, from, z], [x, to - 0.2, z], 0.1, 0.1, 7, lit(stone, 0.8)); this.tube([x, to - 0.22, z], [x + 0.26, to - 0.05, z], 0.1, 0.1, 7, lit(stone, 0.9)); return [x + 0.3, to, z] }
    else if (kind === 'crooked') { let u = x; const n = 4; for (let i = 0; i < n; i++) { this.box(u - 0.15 + i * 0.012, from + (h * i) / n, z - 0.15, 0.3 - i * 0.02, h / n + 0.02, 0.3, lit(stone, 0.9 + (i % 2) * 0.14), 'brick'); u += i % 2 ? -0.09 : 0.12 } this.box(u - 0.24, to, z - 0.19, 0.38, 0.07, 0.38, trim) }
    else if (kind === 'pots') { this.box(x - 0.28, from, z - 0.15, 0.56, h - 0.16, 0.3, stone, 'brick'); this.box(x - 0.32, to - 0.18, z - 0.19, 0.64, 0.06, 0.38, lit(stone, 0.8)); for (const u of [-0.15, 0.15]) this.tube([x + u, to - 0.12, z], [x + u, to + 0.12, z], 0.09, 0.07, 7, hex('#b8643e')) }
    else if (kind === 'forge') { this.tube([x, from, z], [x, to, z], 0.42, 0.25, 8, lit(stone, 0.9), 'brick'); this.tube([x, to, z], [x, to + 0.12, z], 0.31, 0.31, 8, trim); this.tube([x, to + 0.12, z], [x, to + 0.15, z], 0.2, 0.2, 8, glow, 'glow') }
    else { this.box(x - 0.16, from, z - 0.16, 0.32, h, 0.32, stone, 'brick'); this.box(x - 0.21, to - 0.03, z - 0.21, 0.42, 0.08, 0.42, lit(stone, 0.78)) }
    return [x, to + 0.1, z]
  }
}
export type WindowKind = 'square' | 'tall' | 'round' | 'wide' | 'arched' | 'slit'
export type DoorKind = 'plain' | 'planks' | 'arched' | 'round' | 'half' | 'double'
export type ChimneyKind = 'square' | 'pipe' | 'crooked' | 'pots' | 'elbow' | 'forge'
