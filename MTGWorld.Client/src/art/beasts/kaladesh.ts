import { type Fill, hex, lit, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, INK, legs, sink, slab, WHITE } from './tools.ts'

type Pt = [number, number]

/** A limb through several joints, round at each, from one thickness to another. */
const limb = (p: Pixels, at: Pt[], wide: number, f: Fill, end = wide) => at.forEach((a, i) => {
  const w = (k: number) => wide + ((end - wide) * k) / Math.max(1, at.length - 1)
  p.ellipse(a[0], a[1], w(i) / 2, w(i) / 2, f)
  if (!i) return
  const [x0, y0] = at[i - 1], [x1, y1] = a, n = Math.hypot(x1 - x0, y1 - y0) || 1, u = -(y1 - y0) / n / 2, v = (x1 - x0) / n / 2, s = w(i - 1), t = w(i)
  p.poly([[x0 + u * s, y0 + v * s], [x1 + u * t, y1 + v * t], [x1 - u * t, y1 - v * t], [x0 - u * s, y0 - v * s]], f)
})
/** Something in front of what is painted already, with a dark edge where the two meet to tell them apart. */
const before = (p: Pixels, draw: (q: Pixels) => void) => {
  const q = new Pixels(p.w, p.h), own = new Pixels(p.w, p.h)
  draw(q); own.data.set(q.data); q.outline()
  for (let y = 0; y < q.h; y++) for (let x = 0; x < q.w; x++) if (own.solid(x, y) || (q.solid(x, y) && p.solid(x, y))) { const k = (y * q.w + x) * 4; p.set(x, y, [q.data[k], q.data[k + 1], q.data[k + 2]]) }
}
/** A smooth way through some points, as so many more of them. */
const curve = (at: Pt[], n = 6): Pt[] => {
  const out: Pt[] = []
  for (let i = 0; i + 1 < at.length; i++) {
    const a = at[Math.max(0, i - 1)], b = at[i], c = at[i + 1], e = at[Math.min(at.length - 1, i + 2)]
    for (let k = 0; k < n; k++) { const t = k / n, f = (j: 0 | 1) => 0.5 * (2 * b[j] + (c[j] - a[j]) * t + (2 * a[j] - 5 * b[j] + 4 * c[j] - e[j]) * t * t + (3 * b[j] - a[j] - 3 * c[j] + e[j]) * t ** 3); out.push([f(0), f(1)]) }
  }
  return [...out, at[at.length - 1]]
}
const thread = (q: Pixels, at: Pt[], f: Fill, wide = 1) => { const c = curve(at); for (let i = 1; i < c.length; i++) q.line(c[i - 1][0], c[i - 1][1], c[i][0], c[i][1], f, wide) }
/** Points given from the middle of the body, turned about for the back, and sunk with the step. */
const from = (cx: number, e: number, d: number) => (...pts: Pt[]): Pt[] => pts.map(([u, v]) => [cx + e * u, v + d])
/** The curl that is on everything made in Kaladesh: it winds in from the rim, one way or the other. */
const curl = (q: Pixels, x: number, y: number, r: number, k: number, f: Fill, turn = 0, wide = 1) => {
  let was: Pt | null = null
  for (let i = 0; i <= 14; i++) { const t = i / 14, a = turn + t * 8, s = r * (1 - t * 0.72), at: Pt = [x + k * Math.cos(a) * s, y + Math.sin(a) * s]; if (was) q.line(was[0], was[1], at[0], at[1], f, wide); was = at }
}

interface Look { skin: RGB; iris: RGB; brow: RGB; lips: RGB; glance?: number; lash?: boolean; grin?: boolean }
/** A face from the front, its crown at y and its middle at x: eyes that glance aside, and a grin for who has one. */
const face = (q: Pixels, x: number, y: number, o: Look, wide = 7, long = 16) => {
  const dim = lit(o.skin, 0.8), g = o.glance ?? 0, m = y + long - 9
  q.poly([[x - wide, y], [x + wide, y], [x + wide, y + long - 7], [x + wide - 2, y + long - 3], [x + 2, y + long], [x - 2, y + long], [x - wide + 2, y + long - 3], [x - wide, y + long - 7]], u => (u > x + wide - 4 ? dim : o.skin))
  for (const k of [-1, 1]) {
    const l = k < 0 ? x - 5 : x + 2, i = g > 0 || (!g && k < 0) ? l + 1 : l
    q.rect(l, m, 3, 3, WHITE); q.rect(i, m, 2, 3, o.iris); q.rect(g > 0 ? i + 1 : i, m + 1, 1, 2, INK); q.rect(l, m - 1, 3, 1, o.lash ? INK : lit(o.brow, 0.8)); q.line(l - (k < 0 ? 1 : 0), m - 3, l + 2 + (k > 0 ? 1 : 0), m - 3, o.brow)
    if (o.lash) q.set(k < 0 ? l - 1 : l + 3, m, INK)
  }
  q.rect(x + (g < 0 ? -1 : 0), m + 3, 1, 2, lit(o.skin, 0.7))
  if (o.grin) { q.rect(x - 4, m + 5, 8, 1, o.lips); q.rect(x - 3, m + 5, 6, 2, WHITE); q.rect(x - 2, m + 7, 4, 1, o.lips) } else q.rect(x - 2 + Math.sign(g), m + 6, 4, 1, o.lips)
}
/** The same one from the side, looking right. */
const profile = (q: Pixels, x: number, y: number, o: Look, long = 16) => {
  const dim = lit(o.skin, 0.8), m = y + long - 9
  q.poly([[x - 5, y], [x + 6, y], [x + 6, m - 1], [x + 9, m + 3], [x + 7, m + 4], [x + 7, m + 7], [x + 4, y + long + 1], [x - 1, y + long], [x - 5, m + 4]], u => (u < x ? dim : o.skin))
  q.rect(x + 3, m, 3, 3, WHITE); q.rect(x + 4, m, 2, 3, o.iris); q.rect(x + 5, m + 1, 1, 2, INK); q.rect(x + 3, m - 1, 3, 1, o.lash ? INK : lit(o.brow, 0.8)); q.line(x + 2, m - 3, x + 6, m - 3, o.brow)
  if (o.grin) { q.rect(x + 3, m + 5, 5, 2, WHITE); q.rect(x + 2, m + 5, 1, 1, o.lips); q.rect(x + 4, m + 7, 3, 1, o.lips) } else q.rect(x + 4, m + 6, 3, 1, o.lips)
}

// The hulk's brass.
const BRASS = hex('#b07a34'), BRIGHT = hex('#e6b65a'), SHINE = hex('#ffe3a0'), BROWN = hex('#6b3d24'), SOOT = hex('#3a2420'), AETHER = hex('#6fd0f4')
/** A brass plate, bright along its upper left and dark under it. */
const brass = (cx: number, cy: number, rx: number, ry: number, f = 1): Fill => (x, y) => { const t = ((x - cx) / rx) * 0.6 + ((y - cy) / ry) * 0.75; return lit(t < -0.72 ? SHINE : t < -0.34 ? BRIGHT : t < 0.26 ? BRASS : BROWN, f) }

const drift = (step: number) => [0, 2, 0, -2][step % 4]

// The hydra's hide.
const TAN = hex('#a86f3a'), SUNNY = hex('#dca85e'), UMBER = hex('#5f3b2c'), RAW = hex('#c23a2c'), BLOODY = hex('#7c2026'), THROAT = hex('#2f93b8'), SKY = hex('#7cd8e6'), QUILL = hex('#7a5228'), TIP = hex('#e8c078')
/** One bristle, broad where it grows and pale at the point. */
const quill = (q: Pixels, a: Pt, b: Pt, t: number) => { const l = Math.hypot(b[0] - a[0], b[1] - a[1]) || 1, u = (-(b[1] - a[1]) / l) * 1.9, v = ((b[0] - a[0]) / l) * 1.9, m: Pt = [a[0] + (b[0] - a[0]) * 0.6, a[1] + (b[1] - a[1]) * 0.6]; q.poly([[a[0] + u, a[1] + v], b, [a[0] - u, a[1] - v]], lit(QUILL, t)); q.line(a[0], a[1], m[0], m[1], lit(QUILL, t)); q.line(m[0], m[1], b[0], b[1], lit(TIP, t * 0.94)) }
/** A neck: bristles all down the one side of it, k, and a blue throat down the other. */
const neck = (p: Pixels, way: Pt[], wide: number, end: number, k: number, t: number) => {
  const c = curve(way), n = c.length - 1, off = (i: number, by: number): Pt => { const a = c[Math.max(0, i - 1)], b = c[Math.min(n, i + 1)], l = Math.hypot(b[0] - a[0], b[1] - a[1]) || 1, w = (wide + ((end - wide) * i) / n) / 2; return [c[i][0] + ((b[1] - a[1]) / l) * k * w * by, c[i][1] - ((b[0] - a[0]) / l) * k * w * by] }
  before(p, q => {
    for (let i = 3; i <= n; i += 2) { const a = off(i, 0.7), b = off(i, 1), g = c[Math.max(0, i - 2)], l = Math.hypot(c[i][0] - g[0], c[i][1] - g[1]) || 1, o: Pt = [(b[0] - c[i][0]) * 0.95, (b[1] - c[i][1]) * 0.95]; quill(q, a, [b[0] + o[0] - ((c[i][0] - g[0]) / l) * 4, b[1] + o[1] - ((c[i][1] - g[1]) / l) * 4], t) }
    limb(q, c, wide, lit(UMBER, t), end); limb(q, c.map((_, i) => off(i, 0.2)), wide * 0.78, lit(TAN, t), end * 0.78); limb(q, c.map((_, i) => off(i, 0.5)), wide * 0.3, lit(SUNNY, t), end * 0.3)
    for (let i = Math.floor(n * 0.45); i <= n; i++) { const a = off(i, -0.95), b = off(i, -0.45); q.line(a[0], a[1], b[0], b[1], lit(i % 3 ? THROAT : SKY, t)) }
    for (let i = 2; i < n; i += 3) { const a = off(i, -0.35), b = off(i, 0.25); q.line(a[0], a[1], b[0], b[1], lit(UMBER, t * 1.1)) }
  })
}
/** A head from the side, looking along k and nodding by so much: raw and red in the face, its mouth shut tight, blue under the jaw, bristles back from the crown. */
const snout = (p: Pixels, [x, y]: Pt, s: number, k: number, nod: number, t: number) => before(p, q => {
  const c = Math.cos(nod) * s, z = Math.sin(nod) * s, P = (u: number, v: number): Pt => [x + k * (u * c - v * z), y + u * z + v * c]
  for (const [u, v, a, b] of [[5, -5, 0, -13], [2, -6, -5, -14], [-1, -6, -10, -13], [-4, -5, -14, -10], [-6, -2, -17, -5], [-6, 2, -15, 1]]) quill(q, P(u, v), P(a, b), t)
  q.poly([P(-8, 2), P(11, 4), P(9, 8), P(4, 9), P(-1, 11), P(-7, 11), P(-10, 6)], lit(THROAT, t)); for (const u of [-6, -2, 2, 6]) q.line(...P(u, 5), ...P(u - 2, 10 - Math.max(0, u) * 0.3), lit(SKY, t))
  q.poly([P(-9, 3), P(-8, -3), P(-4, -6), P(3, -7), P(8, -5), P(15, -4), P(17, -1), P(17, 3), P(15, 8), P(8, 8), P(-2, 6)], lit(TAN, t)); q.poly([P(-6, -3), P(-3, -6), P(3, -7), P(5, -5), P(-2, -3)], lit(SUNNY, t))
  q.poly([P(3, -5), P(8, -5), P(15, -4), P(17, -1), P(17, 3), P(15, 8), P(8, 8), P(1, 5), P(0, -1)], lit(RAW, t)); q.poly([P(4, 5), P(16, 4), P(15, 8), P(8, 8)], lit(hex('#9c2c2a'), t)); q.line(...P(9, -4), ...P(15, -3), lit(hex('#ee7a58'), t)); q.line(...P(10, -1), ...P(13, 1), lit(hex('#ee7a58'), t))
  q.line(...P(2, 6), ...P(6, 4), lit(BLOODY, t * 0.8)); q.line(...P(6, 4), ...P(16, 4), lit(BLOODY, t * 0.8)); q.line(...P(1, 1), ...P(4, 2), lit(BLOODY, t)); q.rect(...P(15, -1), 1, 1, lit(BLOODY, 0.6))
  const [a, b] = P(6, -2); q.rect(a - 1, b - 2, 3, 1, lit(BLOODY, 0.7)); q.rect(a - 1, b - 1, 3, 2, hex('#a8f0ff')); q.rect(k > 0 ? a + 1 : a - 1, b - 1, 1, 2, INK)
})
/** The same from the front; or, for the back, the crown with its bristles alone. */
const mug = (p: Pixels, [x, y]: Pt, s: number, back: boolean) => before(p, q => {
  const P = (u: number, v: number): Pt => [x + u * s, y + v * s]
  for (let i = -5; i <= 5; i++) { const a = i * 0.34; quill(q, P(Math.sin(a) * 6, -Math.cos(a) * 6), P(Math.sin(a) * (14 + (i % 2)), -Math.cos(a) * (14 + (i % 2) * 2)), i > 2 ? 0.8 : 1) }
  if (!back) { q.poly([P(-8, 2), P(8, 2), P(7, 9), P(3, 13), P(-3, 13), P(-7, 9)], THROAT); for (const u of [-6, -3, 0, 3, 6]) q.line(...P(u, 7), ...P(u * 0.6, 12), SKY) }
  q.poly([P(-9, 1), P(-7, -5), P(-3, -8), P(3, -8), P(7, -5), P(9, 1), P(7, 6), P(-7, 6)], ball(TAN, x, y, 8.5 * s, 8 * s))
  if (back) { for (const [u, v] of [[-5, -3], [0, -5], [5, -3], [-3, 0], [3, 0], [0, 2]]) quill(q, P(u, v), P(u * 1.5, v + 7), 1); return }
  // The muzzle comes toward us, broad and blunt, with the folds of a scowl over it.
  q.poly([P(-8, -1), P(-4, -4), P(4, -4), P(8, -1), P(8, 3), P(6, 7), P(3, 9), P(-3, 9), P(-6, 7), P(-8, 3)], u => (u > x + 4 * s ? lit(RAW, 0.8) : RAW))
  q.poly([P(-3, -3), P(3, -3), P(5, 4), P(-5, 4)], hex('#dc6244')); q.line(...P(-2, -1), ...P(2, -1), RAW); q.line(...P(-3, 1), ...P(3, 1), RAW); for (const k of [-1, 1]) q.rect(x + k * 2.6 * s - (k > 0 ? 1 : 0), y + 3 * s, 2, 1, BLOODY)
  q.line(...P(-7, 7), ...P(-3, 5), BLOODY); q.line(...P(-3, 5), ...P(3, 5), BLOODY); q.line(...P(3, 5), ...P(7, 7), BLOODY)
  for (const k of [-1, 1]) { const a = Math.round(x + k * 5 * s) - 1, b = Math.round(y - 1.5 * s); q.rect(a, b, 3, 2, hex('#a8f0ff')); q.rect(k < 0 ? a + 2 : a, b, 1, 2, INK); q.line(a + (k < 0 ? -1 : 3), b - 2, a + (k < 0 ? 3 : -1), b, INK) }
})

export const KALADESH = {
  /** A walking fountain of curled brass: a faceted mask sunk between enormous shoulders, a horn of plate on the one, and on the other arm, held high, a cup that shoots a column of water into the sky. */
  torrentialGearhulk: { w: 116, h: 104, body: 39, glow: 0.05, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', e = back ? -1 : 1, cx = side ? 50 : 58, foot = 102, s = legs(step), d = sink(step), at = from(cx, e, d), P = (u: number, v: number) => at([u, v])[0]
    const plate = (q: Pixels, pts: Pt[], f = 1) => { const a = at(...pts), xs = a.map(v => v[0]), ys = a.map(v => v[1]), l = Math.min(...xs), r = Math.max(...xs), t = Math.min(...ys), b = Math.max(...ys); q.poly(a, brass((l + r) / 2, (t + b) / 2, (r - l) / 2, (b - t) / 2, f)) }
    const etch = (q: Pixels, u: number, v: number, r: number, k: number, turn = 0) => { const [x, y] = P(u, v); curl(q, x, y + 1, r, k * e, SHINE, turn); curl(q, x, y, r, k * e, SOOT, turn, 2) }
    // A hole cut through the plate, and a blade that curls off its edge.
    const slot = (q: Pixels, ...pts: Pt[]) => { q.poly(at(...pts.map(([u, v]): Pt => [u, v + 1])), BRIGHT); q.poly(at(...pts), SOOT) }
    const hook = (q: Pixels, u: number, v: number, a: number, b: number, k: number, f = 1) => { const c = curve(at([u, v], [u + a * 0.7 + k * 2, v + b * 0.35], [u + a, v + b]), 5); limb(q, c, 6, lit(BRASS, f), 1); limb(q, c.map(([x, y]): Pt => [x - 1, y - 1]), 2, lit(BRIGHT, f), 1) }
    const leg = (q: Pixels, u: number, go: number, lift: number, f: number) => {
      const x = side ? cx + u + go : X(u), k = 80 - lift, b = foot - lift
      limb(q, [[side ? cx + u * 0.5 : X(u * 0.8), 66 + d], [x + (side ? 2 : 0), k]], 13, brass(x, 72, 8, 12, f * 0.8), 11)
      q.poly([[x - 6, k - 4], [x + 5, k - 5], [x + 9, b - 4], [x + 11, b], [x - 11, b], [x - 9, b - 5]], brass(x, k + 9, 11, 14, f))
      for (const o of side ? [1, 7] : [-9, -2, 5]) { q.poly([[x + o, b], [x + o + 2, b - 6], [x + o + 6, b]], lit(BRIGHT, f)) }
      q.poly([[x - 7, k - 1], [x - 2, k - 8], [x + 5, k - 7], [x + 8, k - 1], [x, k + 4]], brass(x, k - 2, 8, 7, f * 1.05)); curl(q, x, k + 10, 4, e, BRIGHT, 1); curl(q, x, k + 9, 4, e, SOOT, 1, 2)
    }
    const X = (u: number) => cx + e * u
    const mask = (q: Pixels, x: number, y: number) => {
      if (side) { q.poly([[x - 6, y - 6], [x + 4, y - 7], [x + 10, y + 1], [x + 7, y + 12], [x - 2, y + 6], [x - 6, y + 2]], (a, b) => (a + b * 0.5 > x + 5 + y * 0.5 ? SHINE : a > x - 1 ? BRIGHT : BRASS)); q.poly([[x + 1, y - 1], [x + 6, y + 1], [x + 3, y + 4]], SOOT); q.rect(x + 3, y + 1, 2, 2, AETHER); q.line(x + 2, y + 6, x + 6, y + 8, SOOT); return }
      q.poly([[x - 10, y - 5], [x - 5, y - 8], [x + 5, y - 8], [x + 10, y - 5], [x + 8, y + 4], [x + 2, y + 15], [x - 2, y + 15], [x - 8, y + 4]], a => (a < x - 5 ? BRASS : a < x ? SHINE : a < x + 5 ? BRIGHT : BROWN)); q.line(x, y - 8, x, y + 14, BRASS)
      for (const k of [-1, 1]) { const o = k < 0 ? 0 : 1; q.poly([[x + k * 2 + o, y + 3], [x + k * 9, y - 3], [x + k * 7, y + 3]], SOOT); q.rect(x + k * 5 - 1, y, 2, 2, AETHER); q.poly([[x + k * 2 + o, y + 6], [x + k * 6, y + 5], [x + k * 2 + o, y + 11]], SOOT); q.poly([[x + k * 2 + o, y - 3], [x + k * 6, y - 6], [x + k * 3, y - 6]], SOOT) }
    }
    // The arm that hangs: a fist as big as a cart.
    const fistarm = (q: Pixels, a: Pt, b: Pt, c: Pt) => {
      limb(q, [a, b], 11, brass((a[0] + b[0]) / 2, (a[1] + b[1]) / 2, 8, 12, 0.72)); q.poly([[b[0] - 9, b[1]], [b[0] - 3, b[1] - 6], [b[0] + 7, b[1] - 4], [c[0] + 10, c[1]], [c[0] - 9, c[1] + 1]], brass((b[0] + c[0]) / 2, (b[1] + c[1]) / 2, 11, 14)); curl(q, (b[0] + c[0]) / 2, (b[1] + c[1]) / 2 - 1, 4.5, -e, SOOT, 2, 2)
      for (const [u, v] of [[-8, 9], [-3, 12], [3, 12], [8, 9]]) { q.line(c[0] + u * 0.8, c[1] + 1, c[0] + u, c[1] + v * 0.55, BRASS, 4); q.line(c[0] + u + 1, c[1] + v * 0.55, c[0] + u * 0.6 + 1, c[1] + v, BRIGHT, 2) }
    }
    // The arm that is raised, with the cup at its end.
    const cup = (q: Pixels, a: Pt, b: Pt, c: Pt, f = 1) => {
      const k = side ? 1 : e; limb(q, [a, b], 11, brass((a[0] + b[0]) / 2, (a[1] + b[1]) / 2, 12, 8, 0.75 * f), 9)
      q.poly([[b[0] - k * 5, b[1] + 6], [b[0] + k * 6, b[1] + 7], [c[0] + k * 9, c[1] + 6], [c[0] + k * 13, c[1] - 8], [c[0] + k * 6, c[1] - 1], [c[0] - k * 6, c[1] - 1], [c[0] - k * 11, c[1] - 6], [c[0] - k * 9, c[1] + 6]], brass(c[0], c[1] + 8, 11, 13, f))
      q.ellipse(c[0], c[1], 6.5, 2.6, SOOT); q.ellipse(c[0], c[1], 5, 1.8, hex('#d8f6ff')); curl(q, c[0], c[1] + 10, 4.5, k, SOOT, 1, 2); q.line(c[0] - 7, c[1] + 2, c[0] + 7, c[1] + 2, SHINE)
    }
    const waist = (q: Pixels) => {
      const a = P(0, 62); q.ellipse(a[0], a[1], side ? 8 : 10, 9, SOOT); q.ellipse(a[0], a[1], 4, 5, hex('#2f7fa8'))
      for (const [u, v, w, z] of side ? [[-8, 58, -13, 70], [0, 62, -4, 73], [7, 60, 10, 71]] : [[-10, 58, -17, 71], [-4, 62, -8, 74], [4, 62, 7, 74], [10, 58, 17, 71]]) plate(q, [[u - 4, v - 4], [u + 4, v - 4], [(u + w) / 2 + 5, (v + z) / 2], [w, z], [(u + w) / 2 - 4, (v + z) / 2]], 0.85)
    }
    if (side) {
      before(p, q => cup(q, P(8, 36), P(25, 42 - s), P(36, 27 - s), 0.85))
      before(p, q => leg(q, 3, -s * 9, s < 0 ? 3 : 0, 0.7)); before(p, q => leg(q, -2, s * 9, s > 0 ? 3 : 0, 1)); before(p, waist)
      before(p, q => { plate(q, [[-20, 30], [-10, 19], [6, 18], [18, 28], [20, 42], [12, 55], [-6, 58], [-18, 48]]); etch(q, 12, 43, 5, 1); etch(q, 4, 51, 3.5, -1, 2) })
      before(p, q => mask(q, ...P(16, 26)))
      before(p, q => { plate(q, [[2, 36], [3, 24], [9, 17], [17, 15], [12, 11], [1, 12], [-8, 20], [-8, 34]], 0.95) })
      before(p, q => fistarm(q, P(-5, 36), P(-7 - s * 3, 54), P(-4 - s * 7, 69)))
      before(p, q => { plate(q, [[-20, 42], [-22, 26], [-17, 20], [-20, 4], [-10, 15], [2, 18], [10, 28], [8, 41], [1, 36], [-4, 44], [-11, 38]]); for (const [u, v, a, b, k] of [[-18, 38, -3, 9, -1], [-10, 40, -1, 9, 1], [4, 39, 2, 9, 1]]) hook(q, u, v, a, b, k); etch(q, -5, 29, 6, 1, 1); slot(q, [-19, 36], [-18, 26], [-15, 25], [-16, 33]); q.line(...P(-18, 19), ...P(-6, 19), SOOT) })
      return
    }
    const lo = (q: Pixels) => fistarm(q, P(-30, 38), P(-37, 55 - s), P(-35, 70 - s * 2)), hi = (q: Pixels) => cup(q, P(24, 38), P(38, 46 + s), P(42, 30 + s))
    before(p, q => leg(q, -12, 0, s > 0 ? 4 : 0, back ? 0.85 : 1)); before(p, q => leg(q, 12, 0, s < 0 ? 4 : 0, back ? 1 : 0.85)); before(p, waist)
    before(p, lo); before(p, hi)
    before(p, q => {
      plate(q, [[-25, 28], [-14, 18], [12, 18], [25, 28], [25, 42], [17, 54], [8, 59], [-8, 59], [-18, 54], [-26, 42]])
      if (back) { for (const v of [38, 44, 50]) slot(q, [-5, v], [0, v + 2], [5, v], [3, v + 4], [0, v + 5], [-3, v + 4]); etch(q, -14, 45, 6, 1, 2); etch(q, 14, 45, 6, -1, 2) } else { etch(q, -13, 46, 6, -1, 2); etch(q, 14, 44, 6, 1, 2); etch(q, 0, 51, 4.5, 1, 4); slot(q, [-9, 42], [0, 46], [9, 42], [0, 44]); slot(q, [-8, 56], [-12, 52], [-5, 55]) }
    })
    if (!back) { before(p, q => { q.ellipse(...P(0, 27), 13, 12, SOOT) }); before(p, q => mask(q, ...P(0, 27))) }
    // The hood that arches over the mask.
    before(p, q => plate(q, back ? [[-15, 32], [-16, 20], [-9, 11], [0, 8], [9, 11], [16, 20], [15, 32], [0, 36]] : [[-15, 36], [-17, 21], [-10, 11], [0, 8], [10, 11], [17, 21], [15, 36], [11, 24], [6, 18], [0, 16], [-6, 18], [-11, 24]])); before(p, q => { if (back) { for (const v of [14, 20, 26]) slot(q, [-8 - v * 0.1, v + 3], [0, v - 1], [8 + v * 0.1, v + 3], [0, v + 2]); hook(q, 0, 9, 0, -5, 0) } else { slot(q, [-13, 24], [-10, 14], [-6, 13], [-10, 19]); slot(q, [13, 24], [10, 14], [6, 13], [10, 19]); hook(q, -3, 11, 3, 6, -1); hook(q, 3, 11, -3, 6, 1) } })
    before(p, q => { plate(q, [[-47, 44], [-45, 28], [-38, 21], [-40, 3], [-29, 15], [-17, 22], [-15, 33], [-20, 41], [-27, 38], [-32, 46], [-38, 41]]); for (const [u, v, a, b, k] of [[-42, 38, -3, 10, -1], [-34, 42, -2, 9, 1], [-25, 39, 1, 9, 1]]) hook(q, u, v, a, b, k); etch(q, -29, 31, 6.5, 1, 1); slot(q, [-43, 38], [-41, 27], [-38, 26], [-40, 34]); q.line(...P(-37, 20), ...P(-24, 20), SOOT); q.line(...P(-38, 8), ...P(-34, 17), SHINE) })
    before(p, q => { plate(q, [[14, 30], [18, 22], [26, 14], [30, 21], [38, 26], [39, 38], [33, 45], [29, 39], [22, 43], [15, 39]]); for (const [u, v, a, b, k] of [[35, 40, 3, 8, 1], [20, 41, -1, 8, -1]]) hook(q, u, v, a, b, k); etch(q, 28, 32, 5.5, -1, 1); slot(q, [20, 25], [26, 18], [27, 22], [22, 28]) })
  }, spark(p, view, step) {
    const side = view === 'side', e = view === 'back' ? -1 : 1, s = legs(step), d = sink(step), x = side ? 86 : 58 + e * 42, y = side ? 26 - s + d : 29 + s + d
    for (let v = 2; v <= y; v++) { const t = (y - v) / y, w = 3.4 + t * 3.6 + Math.sin(v * 0.9 + step * 1.57) * 0.8, lean = e * t * 2; for (let u = -Math.round(w); u <= w; u++) { const k = Math.abs(u) / w; if (t > 0.5 && (u * 3 + v * 7 + step * 2 + 70) % 11 < (t - 0.5) * 11) continue; p.set(x + u + lean, v, k < 0.42 ? WHITE : (v + step * 3 + u) % 5 === 0 ? WHITE : k < 0.75 ? hex('#bdeefc') : AETHER) } }
    for (let i = 0; i < 12; i++) { const t = ((i * 5 + step * 3) % 12) / 12, k = i % 2 ? 1 : -1; p.rect(x + k * (6 + t * 5 + (i % 3)), 3 + t * t * 30 + (i % 4), 1, 1 + (i % 2), i % 3 ? AETHER : WHITE) }
  } },

  /** An elf in teal and copper, her dark locks heaped up and falling behind her, a diadem on her brow; over her raised hand turns a great wheel of scribbled light, blue at the heart and rose at the rim. */
  rashmiEternitiesCrafter: { w: 92, h: 80, body: 47, glow: 0.05, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', e = back ? -1 : 1, cx = side ? 38 : 46, s = legs(step), d = sink(step) + 4, w = [0, 1, 0, -1][step % 4], at = from(cx, e, d), P = (u: number, v: number) => at([u, v])[0], foot = 77
    const skin = hex('#8a5640'), dim = lit(skin, 0.74), teal = hex('#1f8f9c'), deep = hex('#125a70'), pale = hex('#4cc0c4'), green = hex('#2c6a4c'), copper = hex('#b8743c'), glint = hex('#f0b872'), rust = hex('#6b3c26'), lock = hex('#40261f'), sheen = hex('#7c4c34'), night = hex('#271615'), sheer = hex('#4a86b0')
    const look: Look = { skin, iris: hex('#4c9ad0'), brow: night, lips: hex('#a8443e'), glance: 1, lash: true }
    const cloth = (x0: number): Fill => (x, y) => { const t = Math.floor((x - x0) * 0.9 + Math.sin(y * 0.16 + w * 0.5) * 1.6); return t % 7 === 0 ? deep : t % 7 === 2 ? pale : teal }
    const strand = (q: Pixels, pts: Pt[], f = lock) => { const c = curve(at(...pts), 4); limb(q, c, 2.6, f, 1.8); c.forEach((a, i) => { if (i % 3 === 1) q.set(a[0], a[1], sheen) }) }
    const ruff = (q: Pixels, pts: Pt[], curls: [number, number, number][]) => { q.poly(at(...pts), rust); for (const [u, v, k] of curls) { const [x, y] = P(u, v); q.ellipse(x, y, 2.9, 2.9, copper); curl(q, x, y, 2.6, k * e, rust, 1); q.rect(x - 1, y - 2, 2, 1, glint) } }
    const hand = (q: Pixels, [x, y]: Pt) => { q.ellipse(x, y, 2.5, 2.4, hex('#8fb4dc')); for (const [u, v] of [[-3, -4], [-1, -6], [1, -6], [3, -4]]) q.line(x + u * 0.5, y - 1, x + u, y + v, hex('#cfe6fa')) }
    const shoes = (a: number, b: number) => { for (const [x, k] of [[a, s], [b, -s]]) p.rect(x - 3 + (side ? k * 3 : 0), foot - 2 - (k > 0 ? 1 : 0), side ? 7 : 5, 2, rust) }
    if (side) {
      shoes(cx - 2, cx + 2)
      // The sheer train that trails from her shoulders.
      before(p, q => q.poly([...at([-4, 28], [-10, 36]), [cx - 19 + w, foot - 11], [cx - 22 + w * 2, foot - 3], [cx - 8, foot - 4], ...at([0, 44])], (x, y) => ((x * 2 + y) % 9 < 2 ? lit(sheer, 1.25) : sheer)))
      before(p, q => { limb(q, at([3, 30], [13, 32], [22, 28 + w]), 6, teal, 5.4); q.poly(at([8, 33], [20, 31], [17, 40 + w], [12, 48 + w], [7, 42]), sheer); limb(q, at([19, 30 + w * 0.6], [24, 26 + w]), 6, copper); q.line(...P(19, 27 + w), ...P(22, 30 + w), glint); hand(q, P(26, 22 + w)) })
      before(p, q => { q.poly([...at([-5, 27], [6, 27], [7, 35], [5, 43]), [cx + 11 + s, 58 + d], [cx + 13 + s, foot - 3], [cx - 13 - s, foot - 3], [cx - 9 - s, 56 + d], ...at([-5, 43])], cloth(cx)); q.poly([...at([5, 35], [6, 43]), [cx + 12 + s, 59 + d], [cx + 14 + s, foot - 3], [cx + 8 + s, foot - 3], [cx + 7 + s, 58 + d], ...at([3, 44])], green); q.line(...P(3, 43), cx + 7 + s, foot - 4, glint); q.line(cx - 13 - s, foot - 3, cx + 13 + s, foot - 3, copper) })
      before(p, q => { limb(q, at([-1, 31], [-4 - s, 39], [3 - s, 44]), 5.4, lit(teal, 1.1), 4); q.ellipse(...P(5 - s, 44), 2.3, 2.3, skin); q.line(...P(1 - s, 42), ...P(1 - s, 46), glint) })
      before(p, q => q.rect(cx - 2, 22 + d, 5, 6, dim))
      before(p, q => ruff(q, [[-9, 32], [-6, 26], [6, 25], [9, 30], [4, 34], [-5, 35]], [[-6, 30, 1], [0, 31, -1], [6, 29, 1]]))
      before(p, q => profile(q, cx + 2, 8 + d, look))
      for (const pts of [[[-4, 10], [-11, 15], [-13, 23 + w], [-11, 29 + w]], [[-4, 8], [-15, 11], [-18, 19 + w], [-17, 25 + w]], [[-3, 12], [-7, 18], [-7, 25 + w * 0.5], [-9, 30]]] as Pt[][]) before(p, q => strand(q, pts))
      before(p, q => { q.poly(at([8, 8], [5, 11], [0, 12], [-3, 17], [-7, 15], [-14, 13], [-18, 8], [-15, 3], [-8, 1], [0, 1], [6, 4]), (x, y) => ((x + y * 2 + 60) % 5 === 0 ? sheen : (x + y * 2 + 60) % 5 === 1 ? night : lock)) })
      before(p, q => strand(q, [[-2, 3], [-9, 4], [-16, 7]], sheen)); before(p, q => strand(q, [[3, 7], [-4, 8], [-12, 12]]))
      before(p, q => q.poly(at([-1, 17], [-8, 11], [-2, 13], [1, 16], [0, 19]), skin)); p.line(...P(5, 9), ...P(9, 12), hex('#a8d8ec')); p.rect(...P(8, 11), 2, 2, WHITE)
      return
    }
    shoes(cx - 4, cx + 4)
    const train = (q: Pixels) => q.poly([...at([-9, 29], [9, 29], [14, 42]), [cx + e * (18 + w), foot - 5], [cx - e * (20 - w), foot - 5], ...at([-15, 42])], (x, y) => ((x * 2 + y + 90) % 9 < 2 ? lit(sheer, 1.25) : sheer))
    const arm = (q: Pixels) => { limb(q, at([8, 30], [17, 34], [22, 28 + w]), 6.2, teal, 5.4); q.poly(at([12, 35], [21, 32 + w], [20, 42 + w], [16, 52 + w], [11, 44]), sheer); q.line(...P(19, 35), ...P(16, 49 + w), lit(sheer, 1.3)); limb(q, at([20, 31 + w], [24, 26 + w]), 6.4, copper); q.line(...P(19, 28 + w), ...P(24, 30 + w), glint); q.line(...P(21, 25 + w), ...P(26, 27 + w), rust); hand(q, P(26, 21 + w)) }
    const low = (q: Pixels) => { q.poly(at([-10, 30], [-16, 40], [-18, 52 + w], [-12, 47]), sheer); limb(q, at([-8, 31], [-14, 39 + w], [-10, 45 + w]), 5.6, teal, 4.6); q.line(...P(-13, 42 + w), ...P(-9, 42 + w), glint, 1); if (!back) { q.ellipse(...P(-9, 46 + w), 2.5, 2.4, skin); q.rect(...P(-10, 46 + w), 3, 1, dim) } }
    if (!back) before(p, train); else { before(p, arm); before(p, low) }
    before(p, q => {
      q.poly([...at([-7, 27], [7, 27], [7, 36], [5, 42]), [cx + e * 11, 54 + d], [cx + e * (15 + w), foot - 3], [cx - e * (15 - w), foot - 3], [cx - e * 11, 54 + d], ...at([-5, 42], [-7, 36])], cloth(cx))
      if (!back) { q.poly([...at([-2, 30], [3, 30], [3, 42]), [cx + 6 + w, foot - 3], [cx - 4 + w, foot - 3], ...at([-2, 42])], green); q.line(...P(-3, 30), ...P(-3, 42), glint); q.line(...P(-3, 42), cx - 5 + w, foot - 4, glint); q.line(...P(3, 30), ...P(3, 42), glint); q.line(...P(3, 42), cx + 6 + w, foot - 4, glint); for (let y = 45; y < foot - 5; y += 4) q.rect(cx + Math.round((y - 42) / 28), y, 1, 2, glint); thread(q, at([-7, 34], [-3, 38], [3, 37], [7, 33]), glint) }
      q.line(cx - 15 + e * w, foot - 4, cx + 14 + e * w, foot - 4, copper)
    })
    if (back) before(p, q => q.poly([...at([-7, 31], [7, 31], [10, 44]), [cx - 12 - w, foot - 7], [cx + 12 - w, foot - 7], ...at([-10, 44])], (x, y) => ((x * 2 + y + 90) % 9 < 2 ? lit(sheer, 1.25) : sheer))); else before(p, low)
    before(p, q => q.rect(cx - 3, 22 + d, 6, 7, dim))
    before(p, q => ruff(q, [[-14, 33], [-11, 27], [-4, 25], [4, 25], [11, 27], [14, 31], [8, 34], [3, 31], [-3, 31], [-8, 35]], [[-11, 30, 1], [-6, 29, -1], [6, 29, 1], [11, 30, -1], [0, 29, 1]]))
    const fall: Pt[][] = [[[-5, 8], [-13, 9], [-16, 17 + w], [-14, 25 + w]], [[-6, 10], [-10, 15], [-11, 23 + w], [-10, 28]], [[-4, 5], [-16, 6], [-20, 13 + w], [-19, 20 + w]]]
    for (const pts of fall) before(p, q => strand(q, pts))
    if (!back) { before(p, q => { for (const k of [-1, 1]) q.poly([P(k * 6, 15), P(k * 13, 11), P(k * 7, 19)], k > 0 ? dim : skin); face(q, cx, 8 + d, look) }) }
    before(p, q => q.poly(back ? at([8, 17], [8, 7], [4, 2], [-4, 0], [-13, 2], [-17, 7], [-15, 13], [-9, 15], [-8, 20], [-3, 22], [4, 22]) : at([8, 13], [7, 9], [2, 9], [-4, 10], [-7, 15], [-9, 14], [-15, 12], [-18, 7], [-14, 2], [-5, 0], [3, 1], [8, 5], [9, 9]), (x, y) => ((x * e + y * 2 + 120) % 5 === 0 ? sheen : (x * e + y * 2 + 120) % 5 === 1 ? night : lock)))
    before(p, q => strand(q, [[6, 4], [-4, 3], [-15, 6]], sheen)); before(p, q => strand(q, [[4, 7], [-5, 6], [-14, 11]]))
    if (back) for (const pts of [[[-4, 12], [-5, 20], [-6, 30 + w]], [[0, 12], [0, 20], [-1, 31 + w]], [[4, 12], [5, 20], [4, 29 + w]]] as Pt[][]) before(p, q => strand(q, pts))
    else { p.line(...P(-5, 11), ...P(0, 13), hex('#a8d8ec')); p.line(...P(1, 13), ...P(6, 11), hex('#a8d8ec')); p.rect(...P(0, 12), 2, 3, WHITE); before(p, arm) }
  }, spark(p, view, step) {
    const side = view === 'side', e = view === 'back' ? -1 : 1, w = [0, 1, 0, -1][step % 4], x = side ? 66 : 46 + e * 27, y = 20 + w + sink(step), rose = hex('#f08a98'), ember = hex('#ffc8a8'), blue = hex('#4a9cff'), ice = hex('#c8f0ff'), lilac = hex('#b48af0')
    // Threads that wind out from the hand, each with a wave in it, and loops where they end.
    const dot = (a: number, r: number, c: RGB) => { const u = Math.cos(a) * r * 1.02, v = Math.sin(a) * r * 0.94; if (Math.abs(u) < 4 && v > -5 && v < 9) return; p.set(x + u, y + v, c) }
    for (let i = 0; i < 10; i++) for (let r = 4; r < 15.5; r += 0.2) { const a = (i / 10) * 6.283 + step * 0.2 + e * (r * 0.17 + Math.sin(r * 1.25 + i * 1.7) * 0.26); dot(a, r, r < 6.5 ? ice : r < 9.5 ? blue : r < 11.5 ? lilac : i % 2 ? rose : ember) }
    for (let i = 0; i < 120; i++) { const a = (i / 120) * 6.283; if ((i + step * 3) % 15 < 11) dot(a, 14.6 + Math.sin(a * 8 + step * 1.57) * 1.1, i % 30 < 15 ? rose : ember); if ((i + step * 2) % 18 < 11) dot(a, 8.4 + Math.sin(a * 5 - step * 1.57) * 1.3, i % 36 < 18 ? blue : ice) }
  } },

  /** Six heads on bristling necks, each with a raw red face, a blue throat and its mouth shut tight, looking every way at once over a tawny lizard's body; the one in front has its nose in the grass. */
  bristlingHydra: { w: 138, h: 104, body: 40, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', e = back ? -1 : 1, cx = side ? 72 : 69, foot = 102, s = legs(step), d = sink(step) + 6, X = (u: number) => cx + e * u
    const sway = (i: number) => Math.sin(step * 1.57 + i * 2.1) * 1.5, way = (i: number, pts: Pt[]): Pt[] => pts.map(([u, v], j): Pt => { const t = j / (pts.length - 1); return [X(u) + sway(i) * t, v + 6 + (d - 6) * (1 - t) + sway(i + 3) * t] }), last = (c: Pt[]) => c[c.length - 1]
    const hide = (x: number, y: number, rx: number, ry: number, t = 1): Fill => (a, b) => { const k = ((a - x) / rx) * 0.4 + ((b - y) / ry) * 0.85; return lit(k < -0.5 ? SUNNY : k > 0.45 ? UMBER : (a * 2 + b * 3) % 17 === 0 ? lit(TAN, 0.8) : TAN, t) }
    const leg = (hip: Pt, knee: Pt, toe: Pt, t: number) => before(p, q => { limb(q, [hip, knee], 15, hide(knee[0], (hip[1] + knee[1]) / 2, 9, 13, t), 11); limb(q, [knee, toe], 10, hide((knee[0] + toe[0]) / 2, (knee[1] + toe[1]) / 2, 8, 10, t), 8); q.ellipse(toe[0] + (side ? 2 : 0), toe[1] + 1, 7, 3.4, lit(TAN, t)); for (const u of [-5, 0, 5]) q.rect(toe[0] + u + (side ? 2 : 0), toe[1] + 2, 2, 2, lit(TIP, t)) })
    const tail = (pts: Pt[], wide: number) => before(p, q => { const c = curve(pts); c.forEach((a, i) => { if (i % 3 === 1) quill(q, a, [a[0] - 3 * (side ? 1 : 0) + (side ? 0 : i % 2 ? 4 : -4), a[1] - 9 + i * 0.25], 1) }); limb(q, c, wide, UMBER, 2); limb(q, c.map(([x, y]): Pt => [x, y - 1.4]), wide * 0.7, TAN, 1.4); limb(q, c.map(([x, y]): Pt => [x, y - 3]), wide * 0.26, SUNNY, 1) })
    const toes = foot - 3, up = (k: number) => (s * k > 0 ? 3 : 0)
    if (side) {
      const D = way(3, [[14, 62], [28, 44], [40, 37], [48, 42]]), E = way(4, [[16, 64], [34, 56], [44, 56], [49, 64]]), B = way(1, [[2, 60], [-10, 43], [-20, 31], [-15, 23]]), C = way(2, [[8, 60], [7, 40], [12, 23], [25, 18]]), A = way(0, [[0, 62], [-14, 47], [-30, 41], [-42, 48]]), F = way(5, [[12, 66], [24, 62], [32, 68], [32, 78]])
      neck(p, D, 12, 9, 1, 0.66); snout(p, last(D), 0.85, 1, 0.5, 0.72); neck(p, E, 11, 8, 1, 0.58); snout(p, last(E), 0.75, 1, 0.5, 0.66)
      leg([cx - 26, 72 + d], [cx - 30 - s * 2, 88], [cx - 29 - s * 5, toes - up(-1)], 0.66); leg([cx + 14, 72 + d], [cx + 20 + s * 2, 88], [cx + 19 + s * 5, toes - up(1)], 0.66)
      tail([[cx - 28, 74 + d], [cx - 42, 78 + d], [cx - 52 + drift(step), 97], [cx - 58 + drift(step), 97]], 15)
      neck(p, B, 14, 10, 1, 0.9); snout(p, last(B), 0.95, 1, 0.1, 0.92); neck(p, C, 17, 12, 1, 1); snout(p, last(C), 1.3, 1, 0.45, 1)
      before(p, q => { q.ellipse(cx - 9, 71 + d, 27, 13, hide(cx - 9, 71 + d, 27, 13)); q.ellipse(cx + 8, 68 + d, 15, 14, hide(cx + 8, 68 + d, 15, 14)); for (const u of [-28, -23, -18, -13, -8, -3]) quill(q, [cx + u, 61 + d - Math.abs(u + 9) * -0.1], [cx + u - 5, 53 + d], 1); for (const u of [-24, -18, -12]) q.line(cx + u, 64 + d, cx + u + 3, 72 + d, UMBER) })
      neck(p, A, 15, 10, -1, 1); snout(p, last(A), 1, -1, 0.1, 1)
      leg([cx - 20, 73 + d], [cx - 25 + s * 2, 89], [cx - 22 + s * 5, toes - up(1)], 1); leg([cx + 6, 72 + d], [cx + 9 - s * 2, 89], [cx + 7 - s * 5, toes - up(-1)], 1)
      neck(p, F, 13, 10, 1, 1); snout(p, last(F), 0.95, 1, 0.9, 1); return
    }
    const A = way(0, [[-10, 64], [-26, 50], [-38, 46], [-45, 54]]), B = way(1, [[-8, 62], [-20, 40], [-26, 28], [-36, 25]]), C = way(2, [[0, 62], [-3, 44], [-1, 32], [0, 20]]), D = way(3, [[8, 62], [20, 42], [28, 32], [38, 32]]), E = way(4, [[10, 64], [28, 54], [40, 52], [46, 61]]), F = way(5, [[4, 66], [15, 50], [22, 50], [22, 58]])
    const outer = () => { neck(p, D, 13, 9, e, 0.72); snout(p, last(D), 0.95, e, 0.3, 0.78); neck(p, B, 14, 10, -e, 0.92); snout(p, last(B), 1, -e, 0.2, 0.95); neck(p, E, 13, 9, e, 0.66); snout(p, last(E), 0.85, e, 0.5, 0.74); neck(p, A, 14, 10, -e, 1); snout(p, last(A), 1, -e, 0.4, 1) }
    const trunk = () => before(p, q => { q.ellipse(cx, 72 + d, 21, 15, hide(cx, 72 + d, 21, 15)); if (!back) { q.ellipse(cx, 78 + d, 12, 8, lit(SUNNY, 0.92)); for (const v of [74, 78, 82]) q.line(cx - 9, v + d, cx + 9, v + d, TAN) } })
    const stand = (t: number) => { for (const k of [-1, 1]) leg([cx + k * 14, 73 + d], [cx + k * 21, 89 - up(k)], [cx + k * 20, toes - up(k)], k * e > 0 ? 0.82 * t : t) }
    if (back) { neck(p, F, 14, 11, -1, 0.9); mug(p, last(F), 0.95, true); outer(); neck(p, C, 17, 13, 1, 1); mug(p, last(C), 1.3, true); trunk(); stand(1); for (const u of [-9, 0, 9]) before(p, q => quill(q, [cx + u, 66 + d], [cx + u * 1.3, 58 + d], 1)); tail([[cx, 74 + d], [cx + 3, 90], [cx - 6 + drift(step) * 2, 97], [cx - 24 + drift(step) * 2, 97]], 14); return }
    outer(); stand(0.95); trunk(); neck(p, C, 17, 13, 1, 1); mug(p, last(C), 1.3, false); neck(p, F, 14, 11, 1, 1); mug(p, last(F), 1, false)
  } },

  /** An old vedalken with a blue face painted over in copper, his hair swept up into a brown wrap, a wine-red brocade robe with brass on the shoulders, and his long blue fingers laid together; a brass thopter with lace wings waits on him. */
  padeemConsulOfInnovation: { w: 88, h: 88, body: 49, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', e = back ? -1 : 1, cx = side ? 40 : 44, s = legs(step), d = sink(step) + 8, w = [0, 1, 0, -1][step % 4], at = from(cx, e, d), P = (u: number, v: number) => at([u, v])[0], foot = 85
    const blue = hex('#5a9be0'), light = hex('#9ccaf6'), dusk = hex('#3766ac'), orange = hex('#d0602a'), ochre = hex('#f09a4e'), red = hex('#a82a24'), wine = hex('#742a3c'), dark = hex('#451a2e'), plum = hex('#8f4452'), brassy = hex('#cf9a3c'), gleam = hex('#ffe08c'), bronze = hex('#7c5222'), wrap = hex('#7a4a30'), knit = hex('#a87444'), slate = hex('#4c5878'), ash = hex('#8c9cbc')
    const look: Look = { skin: blue, iris: hex('#3f8ce0'), brow: red, lips: hex('#7a3030') }
    const brocade: Fill = (x, y) => { const u = Math.floor(x), v = Math.floor(y), k = (u + (Math.floor(v / 4) % 2) * 3 + 60) % 6; return v % 4 === 0 && k === 0 ? brassy : (v % 4 === 1 && (k === 1 || k === 5)) || (v % 4 === 3 && k === 0) ? plum : wine }
    const shoulder = (q: Pixels, [x, y]: Pt, k: number, f = 1) => { q.poly([[x - k * 6, y - 3], [x + k * 2, y - 4], [x + k * 7, y], [x + k * 8, y + 7], [x + k * 3, y + 9], [x - k * 5, y + 5]], lit(brassy, f)); q.line(x - k * 5, y - 2, x + k * 2, y - 3, lit(gleam, f)); q.line(x + k * 3, y + 8, x + k * 7, y + 6, lit(gleam, f)); curl(q, x + k * 3, y + 3, 2.8, k, bronze, 1); q.rect(x - k * 3, y, 1, 4, lit(bronze, f)) }
    const lace = (q: Pixels, pts: Pt[]) => { q.poly(pts, (x, y) => ((Math.floor(x) + Math.floor(y) * 2) % 4 === 0 ? bronze : brassy)); pts.forEach((a, i) => { const b = pts[(i + 1) % pts.length]; q.line(a[0], a[1], b[0], b[1], gleam) }) }
    const thopter = (x: number, y: number, k: number) => {
      const up = step % 2 ? 3 : 0
      before(p, q => { thread(q, [[x - k * 2, y + 4], [x - k * 6, y + 9], [x - k * 10, y + 8 + w], [x - k * 14, y + 12 + w]], hex('#4cb0d8'), 2) })
      before(p, q => { lace(q, [[x - k * 1, y], [x - k * 9, y - 5 + up], [x - k * 10, y - 15 + up * 2], [x - k * 4, y - 9 + up]]); lace(q, [[x + k * 2, y], [x + k * 5, y - 8 + up], [x + k * 9, y - 15 + up * 2], [x + k * 9, y - 5 + up]]) })
      before(p, q => { q.ellipse(x, y + 2, 3.2, 4, brassy); q.rect(x - 2, y + 1, 4, 1, bronze); q.rect(x - 1, y + 3, 2, 2, AETHER); q.ellipse(x + k * 2, y - 3, 2.4, 2, gleam); q.rect(x + k * 2, y - 3, 1, 1, INK); q.line(x + k * 4, y - 3, x + k * 6, y - 1, brassy); q.line(x - 1, y + 6, x - 2, y + 9, bronze); q.line(x + 1, y + 6, x + 3, y + 9, bronze) })
    }
    const shoes = () => { for (const [x, k] of [[cx - 4, s], [cx + 4, -s]]) p.rect(x - 3 + (side ? k * 3 + (x < cx ? 3 : -3) : 0), foot - 2 - (k > 0 ? 1 : 0), side ? 8 : 6, 2, bronze) }
    shoes()
    if (side) {
      before(p, q => { q.poly([...at([-7, 32], [7, 32], [8, 44]), [cx + 10 + s, foot - 3], [cx - 12 - s, foot - 3], ...at([-8, 46])], brocade); q.line(cx - 12 - s, foot - 4, cx + 9 + s, foot - 4, brassy, 2); q.line(...P(7, 42), cx + 8 + s, foot - 5, brassy); for (const u of [-6, 0]) q.line(...P(u, 52), cx + u * 1.3, foot - 6, dark) })
      // The fingers, tip to tip under his chin.
      before(p, q => { limb(q, at([9, 41], [12, 38]), 5, dusk); q.poly(at([9, 41], [10, 33], [15 + w, 24], [17 + w, 25], [15, 35], [13, 42]), blue); q.line(...P(11, 34), ...P(15 + w, 26), light); q.line(...P(13, 35), ...P(16 + w, 27), dusk) })
      before(p, q => { limb(q, at([-2, 35], [-3, 46], [7, 43]), 8, brocade, 7); q.line(...P(6, 39), ...P(7, 46), gleam, 2) })
      before(p, q => profile(q, cx + 1, 9 + d, look, 19))
      p.poly(at([0, 11], [7, 11], [7, 17], [10, 21], [8, 22], [8, 24], [3, 24], [1, 20]), (x, y) => ((x * 2 + y * 3) % 7 === 0 ? ochre : orange)); p.rect(...P(5, 26), 3, 3, orange); p.line(...P(7, 12), ...P(9, 21), red); p.rect(...P(4, 19), 3, 2, WHITE); p.rect(...P(5, 19), 2, 2, look.iris); p.rect(...P(6, 19), 1, 2, INK); p.rect(...P(3, 18), 4, 1, red); p.rect(...P(5, 24), 3, 1, look.lips)
      before(p, q => { q.poly(at([-2, 17], [-7, 14], [-4, 21], [-1, 22]), blue); q.rect(...P(-3, 22), 1, 2, gleam) })
      before(p, q => { q.poly(at([7, 12], [1, 13], [-3, 16], [-5, 20], [-8, 14], [-3, 7], [5, 8]), (x, y) => ((x + y * 2) % 4 < 2 ? ash : slate)) })
      before(p, q => q.poly(at([-10, 6], [-14, 1], [-11, -3], [-5, -3], [-1, 0], [-2, 5]), (x, y) => ((x + y * 2 + 90) % 4 < 1 ? ash : slate)))
      before(p, q => { q.poly(at([5, 10], [-1, 11], [-5, 17], [-10, 18], [-14, 11], [-11, 4], [-3, 1], [4, 4]), (x, y) => ((x * 2 + y) % 5 < 2 ? knit : wrap)); q.line(...P(5, 9), ...P(-1, 10), gleam); q.line(...P(-1, 10), ...P(-6, 17), gleam) })
      before(p, q => { q.poly(at([-9, 36], [-9, 26], [-4, 25], [2, 30], [7, 31], [6, 36]), plum); q.line(...P(-8, 26), ...P(3, 31), brassy); q.line(...P(3, 31), ...P(6, 32), brassy) })
      before(p, q => shoulder(q, P(-3, 35), -1)); thopter(cx - 25, 32 + w, 1); return
    }
    before(p, q => { q.poly([...at([-10, 31], [10, 31], [11, 46]), [cx + e * (14 + w), foot - 3], [cx - e * (14 - w), foot - 3], ...at([-11, 46])], brocade); q.rect(cx - 14 + e * w, foot - 5, 28, 2, brassy); if (!back) { q.line(...P(-2, 34), cx - 2, foot - 6, brassy); q.line(...P(1, 34), cx + 1, foot - 6, brassy); q.rect(cx - 1, 36 + d, 2, foot - 41 - d, dark) } else q.line(cx, 36 + d, cx + w, foot - 6, dark); for (const k of [-1, 1]) q.line(cx + k * 7, foot - 23, cx + k * 9 + e * w, foot - 6, dark) })
    const arms = (q: Pixels) => { for (const k of [-1, 1]) { limb(q, at([k * 10, 35], [k * 14, 46], [k * 5, 44]), 8, brocade, 7); q.line(...P(k * 6, 40), ...P(k * 5, 47), gleam, 2) } }
    if (back) before(p, arms)
    before(p, q => q.rect(cx - 3, 25 + d, 6, 7, dusk))
    if (!back) {
      before(p, q => { for (const k of [-1, 1]) { q.poly([P(k * 6, 19), P(k * 12, 14), P(k * 7, 23)], k > 0 ? dusk : blue); q.rect(P(k * 9, 23)[0], 22 + d, 1, 3, gleam) } face(q, cx, 9 + d, look, 7, 20) })
      // The copper paint: brow, cheeks, and a stripe down the chin.
      const x = cx, y = 9 + d; p.poly([[x - 6, y + 2], [x + 6, y + 2], [x + 6, y + 13], [x + 3, y + 15], [x - 3, y + 16], [x - 6, y + 15]], (a, b) => ((Math.floor(a) * 2 + Math.floor(b) * 3) % 7 === 0 ? ochre : orange)); p.rect(x - 1, y + 2, 2, 12, red)
      for (const k of [-1, 1]) { const l = k < 0 ? x - 5 : x + 2; p.rect(l, y + 11, 3, 2, WHITE); p.rect(l + (k < 0 ? 1 : 0), y + 11, 2, 2, look.iris); p.rect(l + 1, y + 11, 1, 2, INK); p.rect(l, y + 10, 3, 1, red); p.line(l, y + 8 - (k > 0 ? 0 : -1), l + 2, y + 8 + (k > 0 ? 1 : 0), red); p.rect(l, y + 13, 3, 1, lit(orange, 0.7)) }
      p.rect(x - 2, y + 17, 4, 1, look.lips); p.rect(x - 1, y + 18, 3, 2, orange)
    }
    // The tuft that stands out of the wrap.
    before(p, q => q.poly(at([-5, 4], [-6, -1], [-2, -4], [3, -3], [7, -1], [5, 4]), (x, y) => ((x * e + y * 2 + 90) % 4 < 1 ? ash : slate)))
    before(p, q => {
      const line: Pt[] = back ? [[-8, 22], [-11, 12], [-9, 4], [-3, 1], [3, 1], [9, 4], [11, 12], [8, 22], [0, 25]] : [[-8, 17], [-11, 11], [-9, 4], [-3, 1], [3, 1], [9, 4], [11, 11], [8, 17], [6, 10], [0, 7], [-6, 10]]
      q.poly(at(...line), (x, y) => ((x * 2 * e + y + 90) % 5 < 2 ? knit : wrap)); if (back) { q.line(...P(-9, 9), ...P(8, 13), gleam); q.line(...P(-9, 15), ...P(8, 19), brassy) } else { thread(q, at([-8, 15], [-6, 10], [0, 7], [6, 10], [8, 15]), gleam) }
    })
    if (!back) { p.poly(at([-6, 12], [-5, 9], [0, 8], [5, 9], [6, 12], [3, 10], [1, 12], [-1, 12], [-3, 10]), x => (x % 2 ? ash : slate)) }
    before(p, q => { for (const k of [-1, 1]) { q.poly(back ? at([0, 26], [k * 10, 25], [k * 12, 35], [0, 37]) : at([k * 1, 37], [k * 6, 30], [k * 9, 23], [k * 13, 27], [k * 12, 36], [k * 5, 41]), (x, y) => ((x + y * 2) % 6 === 0 ? brassy : plum)); if (!back) q.line(...P(k * 9, 24), ...P(k * 2, 37), gleam); else q.line(...P(0, 26), ...P(k * 10, 26), gleam) } })
    const brassed = () => before(p, q => { shoulder(q, P(-12, 34), -e); shoulder(q, P(12, 34), e, back ? 1 : 0.9) })
    if (back) brassed()
    if (!back) { before(p, arms); brassed(); before(p, q => { const o = step % 2 ? 1 : 0; for (const k of [1, -1]) { const f = k < 0 ? blue : dusk; q.poly(at([k * 1, 48], [k * 5, 46], [k * 4.5 + k * o, 39], [k * 1.5 + k * o, 30], [k * (o + 0.2), 30], [k * 0.4, 40]), f); q.line(...P(k * (1 + o) - (k < 0 ? 0 : 1), 32), ...P(k * 2, 42), k < 0 ? light : blue); q.line(...P(k * (3 + o) - (k < 0 ? 0 : 1), 35), ...P(k * 3.6, 42), k < 0 ? dusk : lit(dusk, 0.7)) } q.line(...P(0, 31), ...P(0, 47), dark) }) }
    thopter(cx + e * 27, 31 + w, -e)
  } },

  /** A dwarf with a grin from ear to ear, saluting: goggles up on a leather cap, a red scarf that streams out behind her, white sleeves and breeches, a violet sash, and a brass spyglass slung on her back. */
  depalaPilotExemplar: { w: 84, h: 66, body: 50, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', e = back ? -1 : 1, cx = side ? 46 : 42, s = legs(step), d = sink(step), w = [0, 2, 0, -2][step % 4], at = from(cx, e, d), P = (u: number, v: number) => at([u, v])[0], foot = 64
    const skin = hex('#eab08a'), dim = lit(skin, 0.78), cap = hex('#6b3a28'), stitch = hex('#9a5c3a'), bark = hex('#3f2420'), hair = hex('#7c4024'), red = hex('#cc4234'), rose = hex('#ee7454'), violet = hex('#7a4a9c'), lilac = hex('#a678cc'), navy = hex('#2c3050'), ink = hex('#1c1e36'), gold = hex('#e0ae4c'), linen = hex('#f2f0f6'), shade = hex('#b4bcd8'), hide = hex('#80502e'), boot = hex('#2b2e46')
    const look: Look = { skin, iris: hex('#7a4a28'), brow: bark, lips: hex('#a8423c'), grin: true, lash: true }
    const print: Fill = (x, y) => { const k = (Math.floor(x) * 3 + Math.floor(y) * 5 + 200) % 11; return k < 2 ? violet : k === 5 ? rose : red }
    const linenFill = (x: number, r: number) => (a: number): RGB => (a > x + r * 0.35 ? shade : linen)
    const leg = (q: Pixels, hip: Pt, x: number, lift: number, t: number) => { const b = foot - lift; limb(q, [hip, [x, 52 - lift]], 10, a => lit(linenFill(x, 5)(a), t), 9); q.rect(x - 4, 54 - lift, 8, b - 54 + lift - 1, lit(boot, t)); q.rect(x - 4, 54 - lift, 8, 2, lit(hide, t)); q.rect(x - 4, b - 3, side ? 11 : 8, 3, lit(boot, t * 1.2)); q.rect(x - 4, b - 1, side ? 11 : 8, 1, lit(ink, t)) }
    const glass = (q: Pixels, a: Pt, b: Pt) => { limb(q, [a, b], 3.4, gold, 4); q.ellipse(b[0], b[1], 2.8, 2.8, hide); q.ellipse(b[0], b[1], 1.6, 1.6, SKY); q.line(a[0], a[1] - 1, b[0], b[1] - 1, hex('#fff0b8')) }
    const tails = (q: Pixels, k: number) => { for (const [o, l] of [[0, 1], [8, 0.82]]) { const c = curve([P(k * 4, 28), P(k * 12, 31 + o * 0.6), P(k * 20 * l, 35 + o + w * 0.6), P(k * 30 * l, 34 + o * 1.3 - w)], 5); limb(q, c, 4, print, 7.5); const z = c[c.length - 1]; for (const v of [-3, 0, 3]) q.line(z[0], z[1] + v, z[0] + k * e * 4, z[1] + v + 2, rose) } }
    const goggles = (q: Pixels) => { if (side) { q.line(...P(-8, 9), ...P(4, 6), bark, 2); q.ellipse(...P(6, 6), 3.4, 3.4, gold); q.ellipse(...P(6.6, 6), 2, 2, lilac); q.set(...P(6, 5), WHITE); return } if (back) { q.line(...P(-9, 9), ...P(8, 9), bark, 2); q.rect(cx - 2, 9 + d, 4, 3, gold); return } for (const k of [-1, 1]) { const [x, y] = P(k * 4, 6); q.ellipse(x, y, 4, 3.5, gold); q.ellipse(x, y, 2.6, 2.1, lilac); q.rect(x - 2, y - 1, 2, 1, WHITE) } q.rect(cx - 1, 5 + d, 2, 2, bark); q.line(...P(-9, 9), ...P(-8, 7), bark, 2); q.line(...P(8, 7), ...P(8, 9), bark, 1) }
    // The arm that salutes: sleeve out to the side, bare to the glove, fingertips at the brow.
    const salute = (q: Pixels, a: Pt, b: Pt, c: Pt) => { limb(q, [b, c], 5.4, skin, 4.6); limb(q, [[b[0] + (c[0] - b[0]) * 0.5, b[1] + (c[1] - b[1]) * 0.5], c], 5.8, hide, 5); limb(q, [a, [(a[0] + b[0]) / 2, (a[1] + b[1]) / 2 - 1], b], 8, linenFill((a[0] + b[0]) / 2, 9), 6.5); q.line((a[0] + b[0] * 2) / 3, b[1] - 4, (a[0] + b[0] * 2) / 3, b[1] + 4, hide, 2) }
    const palm = (q: Pixels, [x, y]: Pt, k: number) => { q.poly([[x - k * 3, y + 3], [x - k * 3, y - 1], [x + k * 5, y - 4], [x + k * 6, y - 2], [x + k * 1, y + 3]], skin); q.line(x - k * 2, y + 1, x + k * 5, y - 2, dim) }
    const middle = (q: Pixels) => { q.rect(cx - (side ? 7 : 10), 39 + d, side ? 14 : 20, 3, violet); q.rect(cx - (side ? 7 : 10), 39 + d, side ? 14 : 20, 1, lilac); q.rect(cx - (side ? 7 : 10), 42 + d, side ? 14 : 20, 2, hide) }
    if (side) {
      before(p, q => leg(q, [cx, 44 + d], cx - s * 8 - 1, s < 0 ? 3 : 0, 0.76)); before(p, q => leg(q, [cx, 44 + d], cx + s * 8, s > 0 ? 3 : 0, 1))
      before(p, q => glass(q, P(-6, 42), P(-13, 24)))
      before(p, q => { q.poly(at([-7, 28], [6, 28], [8, 36], [6, 44], [-7, 44]), slab(navy, cx - 7, 15)); q.line(...P(5, 29), ...P(6, 43), gold, 2) })
      before(p, q => { q.poly([...at([-6, 43], [3, 43]), [cx + 1 + s, 54 + d], [cx - 8 + s, 54 + d]], navy); q.line(cx - 7 + s, 53 + d, cx + s, 53 + d, gold); q.poly([...at([3, 43], [7, 43]), [cx + 8 + s, 53 + d], [cx + 3 + s, 53 + d]], red) }); before(p, middle); before(p, q => { q.rect(cx - 2, 42 + d, 5, 5, hide); q.rect(cx - 2, 43 + d, 5, 1, stitch); q.set(cx, 44 + d, gold) })
      before(p, q => tails(q, -1))
      before(p, q => profile(q, cx + 1, 9 + d, look, 15)); p.rect(...P(4, 20), 2, 3, WHITE)
      before(p, q => { q.poly(at([7, 11], [3, 11], [1, 15], [-1, 25], [-6, 25], [-9, 17], [-8, 7], [-3, 3], [4, 3], [8, 7]), (x, y) => (y < 8 + d && x < cx + 3 ? stitch : cap)); q.line(...P(-3, 4), ...P(-5, 20), bark); q.rect(...P(4, 11), 4, 2, hair) }); before(p, goggles)
      before(p, q => { q.poly(at([-8, 24], [0, 26], [8, 25], [10, 29], [5, 33], [-5, 33], [-9, 29]), print); q.line(...P(-6, 27), ...P(7, 29), rose) })
      before(p, q => { salute(q, P(-1, 31), P(13, 32 + s * 0.5), P(15, 20)); palm(q, P(13, 14), -1) }); return
    }
    if (!back) before(p, q => { glass(q, P(4, 42), P(15, 22)) })
    before(p, q => leg(q, P(-5, 44), cx - e * 7, s > 0 ? 4 : 0, back ? 0.88 : 1)); before(p, q => leg(q, P(5, 44), cx + e * 7, s < 0 ? 4 : 0, back ? 1 : 0.88))
    if (!back) before(p, q => tails(q, -1))
    const rest = (q: Pixels) => { limb(q, at([10, 31], [17, 36 - s], [11, 42]), 5, skin, 4.8); limb(q, at([10, 31], [15, 34 - s * 0.6]), 8.6, linenFill(P(13, 0)[0], 6), 7.5); limb(q, at([15, 39 - s * 0.5], [11, 42]), 5.6, hide, 5); if (!back) q.ellipse(...P(10, 43), 2.5, 2.4, dim) }, raise = (q: Pixels) => salute(q, P(-10, 31), P(-20, 30 + s), P(-13, 20))
    if (back) { before(p, raise); before(p, rest); before(p, q => palm(q, P(-9, 15), e)) }
    before(p, q => { q.poly(at([-10, 28], [10, 28], [11, 37], [9, 44], [-9, 44], [-11, 37]), slab(navy, cx - 10, 22)); if (!back) { q.line(...P(-4, 30), ...P(-3, 40), gold); q.line(...P(4, 30), ...P(3, 40), gold); for (let v = 33; v < 39; v += 2) q.rect(cx - 1, v + d, 2, 1, gold) } else { q.line(...P(0, 32), ...P(0, 39), ink) } })
    before(p, q => { q.poly([...at([-7, 43], [1, 43]), [cx + e * (1 + s), 54 + d], [cx - e * (8 - s), 54 + d]], navy); q.line(cx - e * (7 - s), 53 + d, cx + e * s, 53 + d, gold); q.line(...P(-6, 44), cx - e * (7 - s), 53 + d, gold); q.poly([...at([1, 43], [6, 43]), [cx + e * (7 + s), 52 + d], [cx + e * (2 + s), 52 + d]], red) })
    before(p, middle); before(p, q => { if (!back) { q.rect(cx - 8, 41 + d, 6, 6, hide); q.rect(cx - 8, 42 + d, 6, 1, stitch); q.set(cx - 5, 44 + d, gold); q.rect(cx + 1, 41 + d, 4, 3, gold) } else q.rect(cx - 2, 42 + d, 4, 2, gold) })
    if (!back) before(p, rest)
    if (!back) before(p, q => face(q, cx, 9 + d, look, 8, 16)); else before(p, q => q.rect(cx - 4, 22 + d, 8, 5, dim))
    if (!back) { for (const [u, v] of [[-7, 19], [-6, 20], [-4, 20], [-5, 21], [-7, 22], [-5, 14], [-7, 15]]) p.rect(...P(u, v), 1, 1, WHITE) }
    before(p, q => { q.poly(back ? at([-9, 25], [-10, 12], [-7, 5], [-3, 3], [3, 3], [7, 5], [10, 12], [9, 25], [4, 27], [-4, 27]) : at([-7, 26], [-10, 24], [-10, 11], [-7, 5], [-3, 3], [3, 3], [7, 5], [10, 11], [10, 24], [7, 26], [8, 15], [6, 11], [-6, 11], [-8, 15]), (x, y) => (y < 7 + d ? stitch : x > cx + 6 ? lit(cap, 0.8) : cap)); if (back) q.line(...P(0, 4), ...P(0, 25), bark); else { q.poly(at([-7, 14], [-6, 11], [6, 11], [7, 14], [3, 12], [0, 13], [-3, 12]), hair) } }); before(p, goggles)
    before(p, q => { q.poly(at([-10, 27], [-7, 24], [0, 26], [7, 24], [10, 27], [9, 31], [3, 34], [-4, 34], [-9, 31]), print); q.line(...P(-7, 28), ...P(0, 30), rose); q.line(...P(1, 30), ...P(7, 28), rose) })
    if (back) { before(p, q => tails(q, -1)); before(p, q => { glass(q, P(-3, 43), P(13, 26)); q.line(...P(-7, 32), ...P(5, 42), hide) }) } else { before(p, raise); before(p, q => palm(q, P(-11, 15), 1)) }
  } },
} satisfies Record<string, Beast>
