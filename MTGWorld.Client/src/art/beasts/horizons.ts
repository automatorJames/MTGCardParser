import { type Fill, hex, lit, mix, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, GOLD, INK, legs, sink, slab, STEEL, WHITE } from './tools.ts'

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
/** Points given from the middle of the body, turned about for the back, and sunk with the step. */
const from = (cx: number, e: number, d: number) => (...pts: Pt[]): Pt[] => pts.map(([u, v]) => [cx + e * u, v + d])

interface Look { skin: RGB; iris: RGB; brow: RGB; lips: RGB; glance?: number; stern?: number; lash?: boolean }
/** A face from the front, its crown at y and its middle at x: eyes that glance aside, brows that may frown. */
const face = (q: Pixels, x: number, y: number, o: Look) => {
  const dim = lit(o.skin, 0.8), g = o.glance ?? 0, f = o.stern ?? 0
  q.poly([[x - 7, y], [x + 7, y], [x + 7, y + 8], [x + 5, y + 13], [x + 2, y + 16], [x - 2, y + 16], [x - 5, y + 13], [x - 7, y + 8]], u => (u > x + 3 ? dim : o.skin))
  for (const k of [-1, 1]) {
    const l = k < 0 ? x - 5 : x + 2, i = g > 0 || (!g && k < 0) ? l + 1 : l
    q.rect(l, y + 7, 3, 3, WHITE); q.rect(i, y + 7, 2, 3, o.iris); q.rect(g > 0 ? i + 1 : i, y + 8, 1, 2, INK); q.rect(l, y + 6, 3, 1, o.lash ? INK : lit(o.brow, 0.8))
    if (o.lash) q.set(k < 0 ? l - 1 : l + 3, y + 7, INK)
    q.line(l - (k < 0 ? 1 : 0), y + 4 - (k < 0 ? 0 : -f), l + 2 + (k > 0 ? 1 : 0), y + 4 + (k < 0 ? f : 0), o.brow)
  }
  q.rect(x + (g < 0 ? -1 : 0), y + 10, 1, 2, lit(o.skin, 0.7)); q.rect(x - 2 + Math.sign(g), y + 13, 4, 1, o.lips)
}
/** The same one from the side, looking right. */
const profile = (q: Pixels, x: number, y: number, o: Look) => {
  const dim = lit(o.skin, 0.8)
  q.poly([[x - 4, y], [x + 6, y], [x + 6, y + 6], [x + 9, y + 10], [x + 7, y + 11], [x + 7, y + 14], [x + 4, y + 17], [x - 1, y + 16], [x - 5, y + 11]], u => (u < x ? dim : o.skin))
  q.rect(x + 3, y + 7, 3, 3, WHITE); q.rect(x + 4, y + 7, 2, 3, o.iris); q.rect(x + 5, y + 8, 1, 2, INK); q.rect(x + 3, y + 6, 3, 1, o.lash ? INK : lit(o.brow, 0.8)); q.line(x + 2, y + 4, x + 6, y + 4 + (o.stern ?? 0), o.brow); q.rect(x + 4, y + 13, 3, 1, o.lips)
}
const fist = (q: Pixels, [x, y]: Pt, f: RGB, r = 2.8) => { q.ellipse(x, y, r, r, f); q.rect(x - 1, y, 3, 1, lit(f, 0.72)) }

/** A straight piece, which may taper. */
const bar = (p: Pixels, [x0, y0]: Pt, [x1, y1]: Pt, wide: number, f: Fill, end = wide) => {
  const n = Math.hypot(x1 - x0, y1 - y0) || 1, u = -(y1 - y0) / n / 2, v = (x1 - x0) / n / 2
  p.poly([[x0 + u * wide, y0 + v * wide], [x1 + u * end, y1 + v * end], [x1 - u * end, y1 - v * end], [x0 - u * wide, y0 - v * wide]], f)
}
/** Roots and bones grown into one lump: lit from above, with pale strands winding over it and dark gaps between. */
const tangle = (f: RGB, cx: number, cy: number, rx: number, ry: number): Fill => {
  const round = ball(f, cx, cy, rx, ry) as (x: number, y: number) => RGB, pale = lit(mix(f, hex('#d8a768'), 0.55), 1), gap = lit(f, 0.45)
  return (x, y) => {
    const u = x - cx, v = y - cy, k = Math.sin(u * 0.55 + 2.6 * Math.sin(v * 0.3 + 1)), m = Math.sin(v * 0.62 + 2.4 * Math.sin(u * 0.27)), low = (u / rx) * 0.55 + (v / ry) * 0.8 > 0.42
    return k > 0.8 ? (low ? lit(pale, 0.66) : pale) : m > 0.84 ? gap : round(x, y)
  }
}
/** A gravestone that stands out from a place at a slant. */
const tomb = (p: Pixels, x: number, y: number, lean: number, wide: number, tall: number, t = 1) => before(p, q => {
  const grey = lit(hex('#838a90'), t), a: Pt = [x, y], b: Pt = [x + Math.sin(lean) * tall, y - Math.cos(lean) * tall], r = wide / 2
  bar(q, a, b, wide, grey); q.ellipse(b[0], b[1], r, r * 0.9, grey); bar(q, [a[0] + r * 0.55, a[1]], [b[0] + r * 0.55, b[1]], wide * 0.4, lit(grey, 0.66)); q.line(b[0] - r * 0.7, b[1] - r * 0.3, b[0] + r * 0.2, b[1] - r * 0.8, lit(grey, 1.35))
  if (wide > 7) { const c: Pt = [x + Math.sin(lean) * tall * 0.8, y - Math.cos(lean) * tall * 0.8]; q.rect(c[0] - 1, c[1] - 2, 1, 5, lit(grey, 0.5)); q.rect(c[0] - 2, c[1] - 1, 3, 1, lit(grey, 0.5)) }
})
/** A little skull, looking one way or straight ahead. */
const skull = (q: Pixels, x: number, y: number, t = 1, g = 0) => { const bone = lit(hex('#e0cda0'), t); q.rect(x - 2, y - 2, 5, 3, bone); q.rect(x - 1, y - 3, 3, 1, bone); q.rect(x - 1, y + 1, 3, 1, lit(bone, 0.8)); q.set(x - 1 + g, y - 1, INK); q.set(x + 1 + g, y - 1, INK) }
/** One of those who came along: a skeleton to the waist, with an arm in the air. */
const rider = (p: Pixels, x: number, y: number, k: number, wave: number) => before(p, q => { const bone = hex('#d9c596'); q.rect(x, y - 4, 1, 5, bone); q.rect(x - 2, y - 4, 5, 1, bone); q.rect(x - 1, y - 2, 3, 1, bone); q.line(x + k * 2, y - 4, x + k * 4, y - 7 - wave, bone); q.line(x - k * 2, y - 4, x - k * 3, y - 1, bone); skull(q, x, y - 7) })

/** A ribbon of fire along a way: deep at the rim and pale within, with tongues that lick off it. */
const blaze = (p: Pixels, at: Pt[], wide: (t: number) => number, step: number, lick = 4) => {
  const way = curve(at, 9), n = way.length - 1
  for (const [f, k] of [[hex('#d9481c'), 1], [hex('#ff8a2c'), 0.74], [hex('#ffc94a'), 0.48], [hex('#fff3b4'), 0.24]] as [RGB, number][]) way.forEach(([x, y], i) => {
    const t = i / n, r = Math.max(0.5, wide(t) * k * (0.85 + 0.25 * Math.sin(i * 1.7 + step * 1.57)))
    p.ellipse(x, y + (1 - k) * 0.6, r, r, f)
    if (k > 0.5 && i % 5 === 2) { const l = lick * k * (0.7 + 0.5 * Math.sin(i * 2.1 + step * 1.57)); p.line(x, y - r * 0.6, x - l * 0.5, y - r - l, f, k > 0.9 ? 2 : 1) }
  })
}

/** Modern Horizons. */
export const HORIZONS = {
  /** A graveyard that got up: a hulk of roots, mud and old bones going on its knuckles, a crown of gravestones over its head and down its back, black pits for eyes and a beard of roots, skeletons riding along and crows about it. */
  hogaakArisenNecropolis: { w: 108, h: 90, body: 40, paint(p, view, step) {
    const s = legs(step), d = sink(step), side = view === 'side', back = view === 'back', e = back ? -1 : 1, cx = 54, foot = 88, X = (u: number) => cx + e * u
    const rust = hex('#87502c'), loam = hex('#564130'), moss = hex('#53583a'), bone = hex('#dcc492'), pit = hex('#1d1416')
    const arm = (q: Pixels, at: Pt[], f: RGB, wide: number, end: number, k: number) => {
      const [a, b, c] = at; limb(q, at, wide, tangle(f, (a[0] + c[0]) / 2, (a[1] + c[1]) / 2, 12, 26), end)
      // Knuckles on the ground.
      q.ellipse(c[0], c[1] + 1, end * 0.72, end * 0.5, tangle(f, c[0], c[1], 10, 6)); for (const u of [-6, -2, 2, 6]) { q.rect(c[0] + u - 1, foot - (foot - c[1] - 3 > 2 ? 3 : 0) - 3, 3, 3, lit(bone, k * 0.85)); q.rect(c[0] + u + 1, foot - (foot - c[1] - 3 > 2 ? 3 : 0) - 3, 1, 3, lit(f, 0.4)) }
      q.line(a[0] - 4, a[1] + 6, b[0] - 5, b[1], lit(bone, k * 0.9)); q.line(b[0] + 2, b[1] + 3, c[0] + 4, c[1] - 5, lit(bone, k * 0.7))
    }
    const hang = (q: Pixels, x: number, y: number, long: number, f: RGB) => q.line(x, y, x + ((x + step) % 2 ? 1 : 0), y + long, f, 2)
    const up = step % 2 ? 1 : 0
    if (side) {
      const hx = 80, hy = 36 + d
      before(p, q => arm(q, [[64, 42 + d], [76 - s * 3, 58], [82 - s * 7, foot - 5 - (s < 0 ? 3 : 0)]], lit(loam, 0.72), 14, 13, 0.6)); before(p, q => arm(q, [[30, 50 + d], [36 + s * 3, 66], [34 + s * 6, foot - 5 - (s > 0 ? 3 : 0)]], lit(loam, 0.72), 14, 12, 0.6))
      for (const [x, y, l, w, h] of [[16, 36, -0.75, 8, 11], [25, 27, -0.45, 9, 13], [36, 22, -0.2, 8, 12], [47, 20, -0.05, 10, 14], [58, 20, 0.1, 8, 12]]) tomb(p, x, y + d + 3, l, w, h, 0.9)
      before(p, q => { q.poly([[12, 54 + d], [13, 40 + d], [22, 28 + d], [38, 22 + d], [58, 20 + d], [72, 28 + d], [76, 46 + d], [66, 58 + d], [52, 56 + d], [40, 60 + d], [24, 64 + d]], tangle(loam, 44, 40 + d, 34, 22)); for (const [x, y, l] of [[44, 56, 7], [49, 54, 9], [55, 55, 6], [60, 55, 8]]) hang(q, x, y + d, l, lit(rust, 0.8)); q.ellipse(40, 27 + d, 13, 3, moss); q.ellipse(22, 34 + d, 6, 3, moss); skull(q, 33, 42 + d); skull(q, 46, 48 + d, 0.8); skull(q, 51, 34 + d, 0.9) })
      rider(p, 30, 28 + d, -1, up); rider(p, 42, 25 + d, 1, 1 - up)
      before(p, q => arm(q, [[24, 48 + d], [17 - s * 3, 65], [20 - s * 6, foot - 5 - (s < 0 ? 3 : 0)]], rust, 18, 14, 1)); before(p, q => { q.ellipse(24, 48 + d, 10, 10, tangle(loam, 24, 48 + d, 10, 10)); skull(q, 24, 48 + d) })
      // The head, low before the shoulders, and the jaw under it with roots for teeth.
      for (const [x, y, l, w, h] of [[68, 24, -0.55, 8, 11], [76, 20, -0.15, 9, 13], [85, 21, 0.25, 8, 12], [92, 25, 0.6, 7, 9]]) tomb(p, x, y + d, l, w, h)
      before(p, q => { q.poly([[68, 48 + d], [76, 47 + d], [95, 52 + d], [93, 58 + d + up], [84, 62 + d + up], [73, 58 + d]], tangle(lit(rust, 0.8), 82, 54 + d, 14, 8)); for (const [x, l] of [[74, 6], [78, 9], [82, 8], [86, 10], [90, 6]]) hang(q, x, 57 + d, l, x % 4 ? bone : rust) })
      before(p, q => {
        q.poly([[66, 30 + d], [72, 20 + d], [84, 17 + d], [95, 22 + d], [97, 32 + d], [102, 38 + d], [101, 44 + d], [95, 50 + d], [82, 50 + d], [70, 48 + d], [65, 40 + d]], tangle(rust, hx + 3, hy - 3, 18, 17))
        q.ellipse(89, 34 + d, 5.6, 4.6, pit); q.poly([[82, 29 + d], [97, 26 + d], [98, 30 + d], [84, 32 + d]], lit(rust, 1.25)); q.ellipse(99, 42 + d, 1.6, 2, pit)
        q.poly([[84, 50 + d], [101, 45 + d], [97, 53 + d], [85, 55 + d]], pit); for (const x of [85, 89, 93, 97]) q.rect(x, 48 + d - (x - 85) * 0.2, 2, 5, bone); skull(q, 75, 41 + d); q.line(70, 26 + d, 80, 23 + d, bone); q.line(72, 35 + d, 80, 33 + d, bone)
      })
      p.rect(90, 34 + d, 2, 2, hex('#ffb648'))
      before(p, q => arm(q, [[60, 42 + d], [57 + s * 4, 62], [64 + s * 8, foot - 5 - (s > 0 ? 3 : 0)]], rust, 20, 16, 1)); before(p, q => { q.ellipse(59, 40 + d, 12, 11, tangle(loam, 59, 40 + d, 12, 11)); q.ellipse(57, 31 + d, 8, 2.6, moss); skull(q, 61, 42 + d); skull(q, 53, 45 + d, 0.8) }); rider(p, 56, 31 + d, 1, up)
      return
    }
    for (const k of [-1, 1]) before(p, q => arm(q, [[X(k * 14), 56 + d], [X(k * 18), 68], [X(k * 17), foot - 6 - (k * s > 0 ? 0 : s ? 3 : 0)]], lit(loam, back ? 1 : 0.75), 16, 13, back ? 0.9 : 0.6))
    if (!back) for (const [u, v, l, w, h] of [[-30, 26, -0.6, 9, 12], [-21, 21, -0.35, 8, 13], [21, 21, 0.3, 9, 13], [31, 26, 0.6, 8, 12]]) tomb(p, X(u), v + d, l * e, w, h, 0.9)
    before(p, q => { q.poly([[cx - 38, 36 + d], [cx - 30, 24 + d], [cx - 14, 18 + d], [cx + 14, 18 + d], [cx + 30, 24 + d], [cx + 38, 36 + d], [cx + 30, 54 + d], [cx + 18, 68 + d], [cx, 70 + d], [cx - 18, 68 + d], [cx - 30, 54 + d]], tangle(loam, cx, 42 + d, 36, 26)); for (const u of [-13, -7, -1, 6, 12]) hang(q, cx + u, 68 + d, 5 + (u & 3), lit(rust, 0.8)); for (const u of [-24, 24]) q.ellipse(cx + u, 25 + d, 9, 3, moss) })
    for (const k of [-1, 1]) {
      const x = X(k * 32), lift = k * s > 0 ? 3 : 0
      before(p, q => arm(q, [[x, 38 + d], [X(k * 40), 58 - lift * 0.5], [X(k * 36), foot - 5 - lift]], back ? lit(rust, 0.85) : rust, 20, 16, 1)); before(p, q => { q.ellipse(X(k * 31), 37 + d, 12.5, 12, tangle(loam, X(k * 31), 37 + d, 13, 12)); q.ellipse(X(k * 30), 27 + d, 8, 2.6, moss); skull(q, X(k * 33), 40 + d); skull(q, X(k * 27), 46 + d, 0.8) })
    }
    rider(p, X(-33), 27 + d, -1, up); rider(p, X(36), 29 + d, 1, 1 - up)
    if (back) {
      // Down the spine, one row of stones behind the other.
      for (const [u, v, l, w, h] of [[-30, 32, -0.5, 8, 11], [28, 31, 0.5, 8, 11], [-13, 20, -0.3, 8, 12], [1, 18, 0, 9, 12], [14, 20, 0.35, 8, 11], [-19, 38, -0.35, 9, 13], [17, 40, 0.3, 9, 14], [-2, 36, -0.08, 10, 14], [8, 56, 0.16, 8, 12], [-10, 57, -0.2, 9, 13]]) tomb(p, X(u), v + d, l * e, w, h)
      before(p, q => { for (const [u, v] of [[-22, 52], [24, 54], [1, 64], [-4, 44]]) skull(q, X(u), v + d, 0.9) }); return
    }
    for (const [u, v, l, w, h] of [[-15, 27, -0.7, 7, 10], [-9, 22, -0.35, 8, 13], [0, 20, 0.05, 10, 12], [9, 22, 0.35, 8, 12], [16, 27, 0.7, 7, 10]]) tomb(p, cx + u, v + d, l, w, h)
    before(p, q => { q.poly([[cx - 14, 50 + d], [cx + 14, 50 + d], [cx + 13, 60 + d + up], [cx + 6, 65 + d + up], [cx - 6, 65 + d + up], [cx - 13, 60 + d + up]], tangle(lit(rust, 0.8), cx, 58 + d, 14, 8)); for (const [u, l] of [[-11, 7], [-7, 10], [-3, 9], [1, 12], [5, 9], [9, 8]]) hang(q, cx + u, 62 + d, l, u % 3 ? bone : rust) })
    before(p, q => {
      q.poly([[cx - 18, 42 + d], [cx - 17, 30 + d], [cx - 9, 22 + d], [cx + 9, 22 + d], [cx + 17, 30 + d], [cx + 18, 42 + d], [cx + 13, 52 + d], [cx - 13, 52 + d]], tangle(rust, cx, 37 + d, 18, 15))
      for (const k of [-1, 1]) { q.ellipse(cx + k * 8, 39 + d, 5, 4.6, pit); q.poly([[cx + k * 2, 36 + d], [cx + k * 15, 32 + d], [cx + k * 15, 36 + d], [cx + k * 3, 39 + d]], lit(rust, 1.25)); q.line(cx + k * 5, 26 + d, cx + k * 14, 30 + d, bone); q.line(cx + k * 15, 44 + d, cx + k * 11, 50 + d, bone) }
      q.poly([[cx, 42 + d], [cx + 3, 47 + d], [cx - 3, 47 + d]], pit); q.rect(cx - 10, 50 + d, 21, 5, pit); for (const u of [-10, -6, -2, 2, 6]) q.rect(cx + u, 49 + d, 3, 4 + (u & 1), bone); for (const u of [-8, 0, 7]) q.rect(cx + u, 54 + d, 2, 3, bone)
    })
    for (const k of [-1, 1]) p.rect(cx + k * 7 - 1, 39 + d, 2, 2, hex('#ffb648'))
  }, spark(p, view, step) {
    const k = view === 'back' ? -1 : 1, f = (n: number) => ((step + n) % 4 < 2 ? 0 : 1)
    for (const [u, v, g, n] of view === 'side' ? [[-46, 14, 1, 0], [30, 5, -1, 1], [48, 66, -1, 2]] : [[-47, 12, 1, 0], [46, 9, -1, 1]]) { const x = 54 + k * u, y = v + [0, 1, 2, 1][(step + n) % 4], c = hex('#1d1a26'), w = f(n); p.rect(x - 2, y, 4, 2, c); p.rect(x + g * k * 2, y - 1, 2, 2, c); p.line(x - 1, y, x - 4, y - (w ? 3 : -2), c, 2); p.line(x + 1, y, x + 4, y - (w ? 3 : -2), c) }
  } },

  /** The physician of the Thran: a pale man with long black hair parted in the middle, bronze on his shoulders and a breastplate open over ribs of iron, a red sash with a great ring, a cape lined with red; a powerstone in one hand and a syringe in the other. */
  yawgmothThranPhysician: { w: 66, h: 76, body: 47, glow: 0.03, paint(p, view, step) {
    const s = legs(step), d = sink(step), side = view === 'side', back = view === 'back', e = back ? -1 : 1, foot = 73, cx = 33, at = from(cx, e, d), P = (u: number, v: number) => at([u, v])[0], z = [0, 1, 0, -1][step % 4]
    const skin = hex('#e6cdb6'), jet = hex('#26212c'), gloss = hex('#585068'), bronze = hex('#a5855c'), black = hex('#37313a'), iron = hex('#8c8078'), red = hex('#a82a24'), deep = hex('#6d1c20'), cape = hex('#5a3c3a'), hide = hex('#2c262c')
    const look: Look = { skin, iris: hex('#8a3a2a'), brow: jet, lips: hex('#8f5a50'), stern: 1 }
    const boot = (q: Pixels, x: number, lift: number, f: number) => { q.rect(x - 3, 58, 6, foot - lift - 58, lit(hide, f)); q.rect(x - 3, foot - 3 - lift, side ? 8 : 7, 3, lit(hide, f * 1.3)); q.rect(x - 3, foot - lift - 1, side ? 8 : 7, 1, INK) }
    const pauldron = (q: Pixels, x: number, k: number, t = 1) => { const f = lit(bronze, t); for (const [v, r] of [[38, 6], [35, 6.6], [31, 7]]) { q.ellipse(x + k * (v - 31) * 0.2, v + d, r, 4.4, ball(f, x, v + d, r, 4.4)); q.line(x - 5, v + 3 + d, x + 5, v + 3 + d, lit(f, 0.55)) } q.line(x - 4, 29 + d, x + 1, 28 + d, lit(f, 1.5)) }
    const syringe = (q: Pixels, [x, y]: Pt, k: number) => { q.line(x - k * 2, y - 6, x - k, y - 3, iron); q.rect(x - k * 2 - 2, y - 7, 5, 1, STEEL); bar(q, [x - k, y - 3], [x + k * 3, y + 7], 4, STEEL); bar(q, [x, y + 1], [x + k * 3, y + 6], 2, hex('#f0a04a')); q.line(x + k * 3, y + 7, x + k * 5, y + 12, WHITE) }
    const stone = (q: Pixels, [x, y]: Pt) => { q.poly([[x - 4, y - 2], [x - 3, y - 9], [x + 1, y - 14], [x + 4, y - 8], [x + 4, y - 2], [x, y + 1]], u => (u < x - 1 ? hex('#ffd0a8') : u < x + 2 ? hex('#f58a52') : hex('#c4482c'))); q.line(x - 1, y - 9, x - 1, y, hex('#fff0dc')) }
    if (side) {
      before(p, q => boot(q, cx - s * 4, s > 0 ? 2 : 0, 0.8)); before(p, q => boot(q, cx + 1 + s * 4, s < 0 ? 2 : 0, 1.1))
      before(p, q => { limb(q, [[cx + 3, 34 + d], [cx + 8, 41 + d], [cx + 15, 37 + d]], 5, lit(black, 0.9), 4.4); fist(q, [cx + 17, 36 + d], lit(skin, 0.9)) }); before(p, q => stone(q, [cx + 18, 34 + d]))
      before(p, q => { q.poly([...at([-6, 46], [6, 46]), [cx + 8 + s, 63], [cx - 8 + s, 63]], slab(black, cx - 8, 16)); q.line(cx + 2, 50 + d, cx + 4 + s, 62, INK); q.line(cx - 3, 50 + d, cx - 4 + s, 62, INK) })
      before(p, q => { q.poly(at([-6, 29], [4, 28], [8, 33], [6, 46], [-6, 46]), slab(black, cx - 6, 14)); q.ellipse(cx + 5, 36 + d, 2.6, 5.4, INK); for (const v of [33, 36, 39]) q.line(cx + 2, v + 1 + d, cx + 7, v + d, iron); q.rect(cx - 6, 44 + d, 13, 4, red); q.rect(cx - 6, 47 + d, 13, 1, deep); q.ellipse(cx + 4, 48 + d, 2.6, 3.4, STEEL); q.ellipse(cx + 4, 48 + d, 1.3, 2, deep) })
      before(p, q => q.poly([...at([-3, 30], [3, 29], [-4, 46]), [cx - 7 - s, 70], [cx - 17 - s * 2, 70 + z], ...at([-11, 46], [-8, 33])], (x, y) => (x > cx - 7 - (y - 46) * 0.05 ? deep : (x + Math.floor(y / 9)) % 5 === 0 ? lit(cape, 0.75) : cape)))
      before(p, q => q.rect(cx - 3, 25 + d, 6, 5, lit(skin, 0.72)))
      before(p, q => profile(q, cx, 9 + d, look))
      before(p, q => { q.poly(at([-4, 32], [-9, 36 + s], [-9, 15], [-6, 8], [0, 6], [6, 8], [7, 12], [2, 12], [-1, 17], [-1, 27]), jet); q.line(cx - 6, 13 + d, cx - 7, 31 + d, gloss); q.line(cx - 3, 9 + d, cx + 2, 8 + d, gloss); q.line(cx - 4, 16 + d, cx - 4, 28 + d, gloss) })
      before(p, q => { limb(q, [[cx - 1, 35 + d], [cx - 3 - s * 2, 43 + d], [cx + 1 - s * 4, 50 + d]], 5.4, black, 4.6); q.rect(cx - 2 - s * 4, 47 + d, 5, 2, bronze) }); before(p, q => syringe(q, [cx + 2 - s * 4, 53 + d], 1)); before(p, q => fist(q, [cx + 2 - s * 4, 53 + d], skin, 2.6)); before(p, q => pauldron(q, cx - 1, 0))
      return
    }
    // The cape falls behind him, red within.
    if (!back) before(p, q => { q.poly([...at([-12, 32], [12, 32]), [cx + 21 + z, 69], [cx + 8, 71], [cx - 8, 71], [cx - 21 + z, 69]], (x, y) => { const u = Math.abs(x - cx - z * (y > 50 ? 1 : 0)), edge = 12 + (y - 32) * 0.24; return u > edge - 2 ? cape : (x + 40) % 6 === 0 ? deep : red }) })
    before(p, q => boot(q, cx - 5, s > 0 ? 2 : 0, back ? 0.8 : 1.1)); before(p, q => boot(q, cx + 5, s < 0 ? 2 : 0, back ? 1.1 : 0.8))
    if (!back) {
      before(p, q => { q.poly([...at([-8, 46], [8, 46]), [cx + 10 + s, 64], [cx - 10 + s, 64]], slab(black, cx - 10, 20)); q.poly([...at([-3, 47], [3, 47]), [cx + 4 + s, 66], [cx - 4 + s, 66]], lit(black, 1.25)); for (const k of [-1, 1]) q.line(cx + k * 3, 48 + d, cx + k * 4 + s, 65, INK); q.rect(cx - 9 + s, 57 + d, 6, 1, INK); q.rect(cx + 5 + s, 57 + d, 5, 1, INK) })
      before(p, q => {
        q.poly(at([-10, 30], [-4, 28], [4, 28], [10, 30], [9, 38], [7, 47], [-7, 47], [-9, 38]), slab(lit(black, 1.15), cx - 10, 20))
        // Open over the chest, with ribs across the dark.
        q.ellipse(cx, 36 + d, 7, 6.6, hex('#14101a')); q.rect(cx - 1, 30 + d, 2, 12, iron); for (const [v, w] of [[31, 5], [34, 6], [37, 6], [40, 4]]) for (const k of [-1, 1]) q.line(cx + (k > 0 ? 1 : -2), v + d, cx + (k > 0 ? w : -w - 1), v + 1 + d, k < 0 ? lit(iron, 1.25) : iron)
        q.rect(cx - 8, 44 + d, 16, 4, red); q.rect(cx - 8, 47 + d, 16, 1, deep); q.line(cx - 7, 45 + d, cx + 3, 45 + d, lit(red, 1.3)); q.poly([...at([4, 47], [8, 47]), [cx + 9 + s, 57 + d], [cx + 5 + s, 55 + d]], red)
      })
      before(p, q => { q.ellipse(cx - 4, 49 + d, 3.6, 4.4, STEEL); q.ellipse(cx - 4, 49 + d, 2, 2.8, black); q.line(cx - 4, 51 + d, cx - 3, 58 + d, STEEL) })
    }
    const L = P(-15, 50 + s * 1), R: Pt = [cx + e * 21, 41 + d - s]
    if (back) { before(p, q => { limb(q, [P(11, 34), P(19, 46), R], 5.2, black, 4.4) }); before(p, q => stone(q, [R[0], R[1] - 2])); before(p, q => fist(q, R, skin)); before(p, q => syringe(q, L, e * -1)); before(p, q => { limb(q, [P(-10, 34), P(-14, 42), L], 5.2, black, 4.4); fist(q, L, skin) }) }
    if (back) before(p, q => { q.poly([...at([-10, 29], [10, 29], [13, 36]), [cx - 19 + z, 69], [cx - 9, 71], [cx + 9, 71], [cx + 19 + z, 69], ...at([-13, 36])], (x, y) => { const u = (x - cx - (y > 50 ? z : 0)) / (11 + (y - 30) * 0.2); return y > 68 ? red : Math.abs((u * 3.5) % 1) < 0.14 ? lit(cape, 0.66) : u < -0.4 ? lit(cape, 1.2) : cape }) })
    else {
      before(p, q => { limb(q, [P(-11, 35), P(-14, 43), L], 5.2, lit(black, 1.15), 4.4); q.rect(L[0] - 3, L[1] - 5, 6, 2, bronze) }); before(p, q => syringe(q, L, -1)); before(p, q => fist(q, L, skin))
      before(p, q => { limb(q, [P(11, 35), P(18, 47), R], 5.2, black, 4.4); q.rect(R[0] - 3, R[1] + 3, 6, 2, bronze) }); before(p, q => stone(q, [R[0], R[1] - 2])); before(p, q => fist(q, R, lit(skin, 0.92)))
    }
    for (const k of [-1, 1]) before(p, q => pauldron(q, cx + k * 11, k, k > 0 ? 0.85 : 1))
    if (back) { before(p, q => { q.poly(at([-8, 14], [-5, 8], [0, 6], [5, 8], [8, 14], [9, 34], [4, 39 + s], [0, 37], [-4, 39 - s], [-9, 34]), jet); for (const u of [-5, -1, 4]) q.line(cx + u, 10 + d, cx + u * 1.3, 35 + d, gloss) }); return }
    before(p, q => q.poly(at([-8, 12], [8, 12], [10, 28], [-10, 28]), jet)); before(p, q => { q.rect(cx - 3, 24 + d, 6, 6, lit(skin, 0.72)); q.rect(cx - 5, 28 + d, 10, 2, INK) }); before(p, q => face(q, cx, 9 + d, look)); p.rect(cx + 2, 21 + d, 1, 1, look.lips)
    before(p, q => { for (const k of [-1, 1]) { q.poly(at([0, 6], [k * 6, 7], [k * 9, 13], [k * 11, 30 + (s * k > 0 ? 1 : 0)], [k * 8, 29], [k * 7, 17], [k * 6, 13], [k * 3, 10], [0, 9]), jet); q.line(cx + k * 8, 15 + d, cx + k * 9, 27 + d, gloss); q.line(cx + k * 2, 8 + d, cx + k * 6, 11 + d, gloss) } })
  }, spark(p, view, step) {
    const d = sink(step), s = legs(step), [x, y] = view === 'side' ? [51, 24 + d] : [33 + (view === 'back' ? -21 : 21), 30 + d - s], k = step % 4
    for (const [u, v, n] of [[-7, -5, 0], [7, -3, 1], [-6, 4, 2], [5, -9, 3]]) if (n === k || n === (k + 1) % 4) { p.rect(x + u, y + v, 1, 1, hex('#ffb07a')); if (n === k) { p.rect(x + u - 1, y + v, 3, 1, hex('#ffb07a')); p.rect(x + u, y + v - 1, 1, 3, hex('#ffb07a')) } }
  } },

  /** The old artificer with his mind made up: white hair and beard, a wide stance, one red gauntlet raised in a fist, a hooked thing of dark metal in the other hand, and a great blue cloak with a crimson hem that blows out in two sweeps. */
  urzaLordHighArtificer: { w: 100, h: 76, body: 47, paint(p, view, step) {
    const s = legs(step), d = sink(step), side = view === 'side', back = view === 'back', e = back ? -1 : 1, foot = 73, cx = side ? 58 : back ? 44 : 56, at = from(cx, e, d), P = (u: number, v: number) => at([u, v])[0], w = [0, 2, 0, -2][step % 4], z = [2, 0, -2, 0][step % 4]
    const skin = hex('#dfae88'), blue = hex('#3a3c80'), night = hex('#25264f'), sky = hex('#5c62ac'), crim = hex('#b82a4c'), rose = hex('#e0607c'), gold = hex('#dca63a'), brown = hex('#6e4a34'), dusk = hex('#452e26'), boot = hex('#3b3438'), white = hex('#e9e6ea'), ash = hex('#a7a3b2')
    const look: Look = { skin, iris: hex('#4a86d8'), brow: ash, lips: hex('#8f5444'), stern: 1 }
    const leg = (q: Pixels, hip: Pt, knee: Pt, ankle: Pt, toe: number, f: number) => { limb(q, [hip, knee, ankle], 7.4, lit(brown, f), 6); limb(q, [[(knee[0] + ankle[0]) / 2, (knee[1] + ankle[1]) / 2], ankle], 6.6, lit(boot, f * 1.25), 6); q.rect(ankle[0] - 3 + Math.min(0, toe), ankle[1] + 1, 7 + Math.abs(toe), 3, lit(boot, f * 1.25)); q.rect(ankle[0] - 3 + Math.min(0, toe), ankle[1] + 3, 7 + Math.abs(toe), 1, INK) }
    // A sweep of the cloak: a length of cloth between an upper and a lower edge, with the hem along the low side and at the end.
    const sweep = (q: Pixels, top: Pt[], low: Pt[], t = 1) => {
      const a = curve(top, 8), b = curve(low, 8), n = a.length - 1, f = lit(blue, t)
      for (let i = 0; i < n; i++) q.poly([a[i], a[i + 1], b[i + 1], b[i]], f)
      for (const [k, c] of [[0.3, lit(sky, t)], [0.62, lit(night, t)]] as [number, RGB][]) for (let i = 2; i < n; i++) q.line(a[i][0] + (b[i][0] - a[i][0]) * k, a[i][1] + (b[i][1] - a[i][1]) * k, a[i + 1][0] + (b[i + 1][0] - a[i + 1][0]) * k, a[i + 1][1] + (b[i + 1][1] - a[i + 1][1]) * k, c, i < n * 0.6 ? 2 : 1)
      for (let i = 0; i < n; i++) q.line(b[i][0], b[i][1] - 1, b[i + 1][0], b[i + 1][1] - 1, lit(crim, t), 2)
      q.poly([a[n - 3], a[n], b[n], b[n - 3]], lit(crim, t)); q.line(a[n][0], a[n][1], b[n][0], b[n][1], lit(rose, t))
    }
    const hook = (q: Pixels, [x, y]: Pt, k: number) => { q.line(x - k, y - 4, x, y + 5, gold, 2); limb(q, curve([[x, y + 4], [x - k * 4, y + 10], [x - k * 2, y + 17], [x + k * 5, y + 20]], 5), 4, hex('#5a5f70'), 1); q.line(x - k * 4, y + 10, x - k * 3, y + 15, STEEL); limb(q, [[x + k, y + 6], [x + k * 5, y + 10], [x + k * 7, y + 9]], 2.6, hex('#5a5f70'), 1) }
    const glove = (q: Pixels, [x, y]: Pt, k: number) => { q.ellipse(x, y, 3.8, 3.6, ball(crim, x, y, 4, 4)); for (const u of [-2, 0, 2]) q.set(x + u * k, y - 1, lit(crim, 0.5)); q.rect(x - 2, y - 3, 3, 1, rose); q.rect(x - 3, y + 3, 6, 2, gold) }
    const mane = (q: Pixels, pts: Pt[], lines: [Pt, Pt][]) => { q.poly(at(...pts), white); for (const [a, b] of lines) q.line(...P(...a), ...P(...b), ash) }
    if (side) {
      before(p, q => leg(q, [cx - 1, 49 + d], [cx - 3 - s * 2, 58], [cx - 8 - s * 3 + (s ? 0 : 2), foot - 4 - (s > 0 ? 2 : 0)], 3, 0.7))
      before(p, q => sweep(q, [P(-2, 40), P(-14, 44), [cx - 26, 52 + d + w], [cx - 38, 50 + z]], [P(3, 56), P(-8, 62), [cx - 23, 63 + w], [cx - 40, 55 + z]], 0.8))
      before(p, q => { limb(q, [P(3, 34), P(10, 39), P(17, 32 + s)], 5.6, lit(blue, 0.8), 6.4); q.ellipse(...P(14, 35 + s), 3, 3, crim) }); before(p, q => glove(q, P(19, 29 + s), 1))
      before(p, q => leg(q, [cx + 1, 49 + d], [cx + 5 + s * 2, 58], [cx + 5 + s * 4, foot - 4 - (s < 0 ? 2 : 0)], 3, 1))
      before(p, q => { q.poly([...at([-6, 30], [4, 29], [7, 35], [6, 46]), [cx + 7, 58 + d], [cx - 7, 62 + d], ...at([-6, 46])], slab(blue, cx - 7, 15)); q.line(...P(5, 46), cx + 6, 58 + d, crim, 2); q.rect(cx - 6, 44 + d, 13, 2, dusk); q.rect(cx + 4, 44 + d, 2, 2, gold) })
      before(p, q => sweep(q, [P(2, 29), P(-9, 29), [cx - 26, 22 + d + w], [cx - 44, 27 + z]], [P(-1, 45), P(-12, 43), [cx - 27, 37 + d + w], [cx - 50, 39 + z]]))
      before(p, q => { q.poly(at([-6, 29], [5, 27], [8, 32], [0, 36], [-7, 34]), crim); q.line(...P(-5, 32), ...P(6, 31), gold, 2) })
      before(p, q => profile(q, cx, 9 + d, look))
      before(p, q => mane(q, [[2, 22], [8, 21], [9, 26], [5, 31], [1, 27], [-2, 20], [1, 18]], [[[4, 23], [5, 29]]])); before(p, q => q.rect(cx + 4, 21 + d, 4, 1, white))
      before(p, q => mane(q, [[6, 11], [5, 7], [-1, 5], [-7, 8], [-10, 15], [-15, 24 + z * 0.5], [-9, 25], [-12, 30 + z * 0.5], [-4, 28], [-1, 19], [1, 12]], [[[-3, 9], [-7, 17]], [[-7, 17], [-11, 24]], [[-3, 15], [-6, 26]], [[1, 8], [-3, 9]]]))
      before(p, q => { limb(q, [P(-2, 35), P(-3 - s, 43), P(4 - s * 2, 47)], 6, blue, 7); q.ellipse(...P(3 - s * 2, 47), 2.6, 3.6, crim) }); before(p, q => hook(q, P(8 - s * 2, 48), -1)); before(p, q => fist(q, P(7 - s * 2, 48), skin, 2.6))
      return
    }
    const cloak = () => {
      before(p, q => sweep(q, [P(2, 42), P(-10, 46), [cx - e * 24, 50 + d + w], [cx - e * 36, 45 + z]], [P(6, 64), P(-8, 66), [cx - e * 22, 62 + w], [cx - e * 39, 50 + z]], 0.85))
      before(p, q => sweep(q, [P(0, 28), P(-12, 28), [cx - e * 28, 21 + d + w], [cx - e * 48, 23 + z]], [P(-4, 47), P(-14, 43), [cx - e * 30, 36 + d + w], [cx - e * 51, 35 + z]]))
    }
    const legPair = () => { before(p, q => leg(q, P(-3, 49), [cx - e * 8, 59], [cx - e * 11, foot - 4 - (s > 0 ? 3 : 0)], -e * 2, back ? 0.8 : 1)); before(p, q => leg(q, P(4, 49), [cx + e * 10, 57], [cx + e * 11, foot - 4 - (s < 0 ? 3 : 0)], e * 2, back ? 1 : 0.85)) }
    const fistUp = () => { before(p, q => { limb(q, [P(9, 34), P(16, 41), P(18, 33 - s)], 6, lit(blue, 0.85), 7); q.ellipse(...P(18, 35 - s), 3.8, 2.6, crim) }); before(p, q => glove(q, P(19, 29 - s), e)) }
    const hookArm = () => { const h = P(-16, 46 + s); before(p, q => hook(q, [h[0], h[1] + 1], e)); before(p, q => fist(q, h, skin)); before(p, q => { limb(q, [P(-9, 34), P(-15, 38), [h[0], h[1] - 4]], 6.4, blue, 7.6); q.line(h[0] - 4, h[1] - 2, h[0] + 3, h[1] - 2, crim, 2) }) }
    if (back) {
      legPair(); hookArm(); fistUp()
      before(p, q => q.poly([...at([-10, 30], [10, 30], [9, 46]), [cx + e * 11, 64 + d], [cx - e * 7, 68 + d], ...at([-9, 46])], (x, y) => ((x * 2 + y) % 11 < 2 ? night : blue))); cloak()
      before(p, q => { q.poly(at([-11, 31], [-5, 27], [5, 27], [11, 31], [6, 37], [0, 39], [-6, 37]), crim); q.line(...P(-9, 32), ...P(0, 37), gold, 2); q.line(...P(9, 32), ...P(0, 37), gold, 2) })
      before(p, q => mane(q, [[7, 9], [0, 5], [-7, 8], [-10, 16], [-14, 26 + z * 0.5], [-8, 26], [-9, 33 + z * 0.5], [-2, 30], [3, 33], [5, 28], [9, 27], [9, 15]], [[[0, 7], [-4, 20]], [[-4, 20], [-9, 28]], [[3, 9], [3, 29]], [[-5, 10], [-9, 20]], [[6, 12], [7, 24]]])); return
    }
    cloak(); legPair(); fistUp()
    before(p, q => {
      q.poly([...at([-9, 30], [9, 30], [8, 46]), [cx + 4, 58 + d], [cx - 6, 66 + d], [cx - 13, 66 + d], ...at([-8, 46])], slab(blue, cx - 10, 20)); q.poly(at([-1, 46], [7, 46], [9, 60], [3, 58]), brown); q.line(...P(5, 47), ...P(7, 59), dusk)
      for (const [u, v] of [[-4, 37], [0, 40], [4, 37], [-3, 42], [3, 42]]) q.set(...P(u, v), sky); q.rect(cx - 8, 45 + d, 16, 2, dusk); q.line(...P(7, 33), ...P(-1, 48), crim, 2); q.line(...P(-1, 48), cx - 6, 65 + d, crim, 2)
    })
    before(p, q => { q.poly(at([-12, 32], [-6, 27], [6, 27], [12, 32], [8, 36], [0, 34], [-8, 36]), crim); q.line(...P(-8, 31), ...P(-2, 35), gold, 2); q.line(...P(8, 31), ...P(1, 35), gold, 2); q.ellipse(...P(0, 36), 2.4, 2.4, gold); q.set(...P(-1, 35), WHITE) })
    hookArm()
    before(p, q => mane(q, [[-6, 8], [6, 8], [9, 16], [10, 28], [5, 28], [-8, 30], [-14, 28 + z * 0.5], [-9, 18]], [[[-9, 20], [-11, 27]]])); before(p, q => face(q, cx, 9 + d, look))
    before(p, q => mane(q, [[-6, 20], [-3, 21], [3, 21], [6, 20], [6, 26], [2, 32], [-2, 32], [-6, 26]], [[[-2, 26], [-1, 30]], [[3, 25], [2, 29]]])); p.rect(cx - 3, 21 + d, 7, 1, WHITE); p.rect(cx - 1, 23 + d, 3, 1, look.lips)
    before(p, q => mane(q, [[0, 8], [-4, 10], [-7, 15], [-8, 24], [-11, 22], [-10, 11], [-5, 6], [1, 5], [7, 7], [10, 13], [10, 24], [7, 23], [7, 14], [4, 9]], [[[-3, 7], [-8, 14]], [[4, 8], [8, 15]], [[-8, 14], [-9, 20]]]))
  } },

  /** Every creature at once, in glass of lilac, rose and blue: the grave face of a man with mammoth tusks, antlers that stream back from it like hair in water, branches along the spine, hoofs behind and long claws before, and a warm light in the chest. */
  morophonTheBoundless: { w: 116, h: 96, body: 42, glow: 0.12, paint(p, view, step) {
    const s = legs(step), d = sink(step), side = view === 'side', back = view === 'back', e = back ? -1 : 1, foot = 94, cx = 58, w = [0, 1, 2, 1][step % 4], z = [1, 2, 1, 0][step % 4]
    const lilac = hex('#b79be0'), rose = hex('#dfa3cf'), blue = hex('#8fb0f2'), plum = hex('#7f62b4'), pale = hex('#efe2ff'), warm = hex('#ffb964'), cream = hex('#f6dcc8')
    // Glass: blue where the light falls, rose below, and plum in the shade.
    const glass = (gx: number, gy: number, rx: number, ry: number, t = 1): Fill => (x, y) => { const k = ((x - gx) / rx) * 0.45 + ((y - gy) / ry) * 0.85; return lit(k < -0.86 ? pale : k < -0.25 ? blue : k < 0.25 ? lilac : k < 0.6 ? rose : plum, t) }
    const frond = (q: Pixels, pts: Pt[], wide: number, t = 1, end = 1.4) => { const way = curve(pts, 6); limb(q, way, wide, lit(lilac, t), end); way.forEach(([x, y], i) => { const n = way[i + 1]; if (n && i < way.length * 0.75) q.line(x - 1, y - wide * 0.3, n[0] - 1, n[1] - wide * 0.3, lit(wide > 4.5 ? blue : pale, t)) }) }
    const tusk = (q: Pixels, pts: Pt[], t = 1, wide = 5) => { const way = curve(pts, 8); limb(q, way, wide, lit(cream, t), 1.2); way.forEach(([x, y], i) => { if (i < way.length * 0.8) q.rect(x - 0.5, y + wide * 0.3 * (1 - i / way.length), 1, 1, lit(hex('#c98fb0'), t)) }) }
    const hoof = (q: Pixels, pts: Pt[], t: number) => { const [a, , c, f] = pts; limb(q, pts, 11, glass(a[0], (a[1] + f[1]) / 2, 9, 28, t), 5); q.ellipse(c[0], c[1], 3.4, 3.4, lit(lilac, t)); q.poly([[f[0] - 3.5, f[1] - 2], [f[0] + 3, f[1] - 2], [f[0] + 5, f[1] + 3], [f[0] - 4.5, f[1] + 3]], lit(plum, t)); q.rect(f[0], f[1], 1, 3, lit(pale, t * 0.8)) }
    // A long hand that is half a talon.
    const claw = (q: Pixels, pts: Pt[], t: number, k: number) => { const a = pts[0], f = pts[pts.length - 1]; limb(q, pts, 13, glass((a[0] + f[0]) / 2, (a[1] + f[1]) / 2, 12, 26, t), 7); for (const [u, l] of [[-3, 5], [0, 9], [3, 12]]) limb(q, [[f[0] + u * 0.8, f[1] - 1], [f[0] + (k ? k * l : u * 1.6), f[1] + 2]], 4, lit(u < 1 ? blue : rose, t), 1.4); q.line(pts[0][0] - 3, pts[0][1] + 3, pts[1][0] - 3, pts[1][1], lit(pale, t)) }
    const drop = (q: Pixels, x: number, y: number) => { q.rect(x, y, 2, 3, pale); q.rect(x + 1, y + 1, 1, 2, rose) }
    const heart = (q: Pixels, x: number, y: number, r: number) => { q.ellipse(x, y, r, r * 0.9, hex('#eeb0a8')); q.ellipse(x, y, r * 0.66, r * 0.6, warm); q.ellipse(x - 1, y - 1, r * 0.3, r * 0.28, hex('#ffe9a8')) }
    if (side) {
      before(p, q => hoof(q, [[30, 52 + d], [33 + s * 2, 66], [29 + s * 4, 78], [32 + s * 5, foot - 3 - (s > 0 ? 3 : 0)]], 0.74)); before(p, q => claw(q, [[66, 52 + d], [72 - s * 4, 66], [70 - s * 7, foot - 4 - (s < 0 ? 3 : 0)]], 0.74, 1))
      // The tail, and the branches down the spine.
      before(p, q => frond(q, [[18, 46 + d], [9, 54 + d], [8 - w, 68], [3 + z, 78]], 6, 0.9))
      for (const [x, y, l] of [[22, 39, 9], [31, 35, 12], [40, 33, 13], [49, 32, 14], [57, 30, 12]]) before(p, q => { frond(q, [[x, y + d + 3], [x - 4, y - l * 0.5 + d], [x - l - w * 0.5, y - l * 0.7 + d]], 5, 0.92); frond(q, [[x - 4, y - l * 0.5 + d], [x - 5, y - l + d - 1]], 3, 1) })
      before(p, q => { q.poly([[16, 46 + d], [22, 37 + d], [36, 34 + d], [52, 32 + d], [64, 30 + d], [76, 36 + d], [78, 50 + d], [68, 60 + d], [52, 59 + d], [38, 58 + d], [24, 62 + d], [17, 56 + d]], glass(46, 46 + d, 34, 16)); heart(q, 67, 50 + d, 8); for (const x of [42, 49, 56]) q.line(x, 42 + d, x - 2, 54 + d, lit(rose, 1.15)); q.line(24, 40 + d, 48, 36 + d, pale) })
      before(p, q => hoof(q, [[25, 51 + d], [27 - s * 2, 66], [20 - s * 4, 78], [23 - s * 5, foot - 3 - (s < 0 ? 3 : 0)]], 1))
      // Antlers, thin and webbed, streaming back.
      before(p, q => {
        const a = (x: number, v: number): Pt => [x, v + d]
        frond(q, [a(64, 14), a(58, 22 + z), a(48, 21 + w), a(40, 25 + z)], 5, 0.92); frond(q, [a(50, 11), a(47, 17 + w), a(38, 18 + w), a(31, 20 + z)], 4.4, 0.92, 2.4)
        frond(q, [a(80, 15), a(68, 13), a(56, 9 + w * 0.5), a(42, 11 + z), a(27, 7 + w)], 7.6, 1, 2.6); frond(q, [a(74, 12), a(66, 5), a(54, 5 + z * 0.5), a(46, 3.5 + w * 0.5)], 5, 1, 2.6); frond(q, [a(40, 11 + z), a(36, 5 + w), a(30, 3 + w)], 4, 1, 2.4); frond(q, [a(56, 9), a(50, 15), a(48, 20)], 3.6)
      })
      before(p, q => { q.poly([[60, 36 + d], [70, 22 + d], [80, 14 + d], [90, 24 + d], [86, 34 + d], [80, 48 + d], [66, 46 + d]], glass(76, 32 + d, 16, 18)); for (const [x, y] of [[64, 32], [68, 27]]) frond(q, [[x, y + d], [x - 6, y - 1 + d], [x - 10, y + 2 + w + d]], 3.4); q.line(74, 24 + d, 66, 38 + d, pale) })
      before(p, q => tusk(q, [[88, 32 + d], [98, 33 + d], [107, 27 + d], [109, 16 + d], [104, 8 + d]], 0.78, 4.4))
      before(p, q => {
        // His face, chin up and above it all.
        q.poly([[76, 20 + d], [78, 10 + d], [85, 6 + d], [93, 9 + d], [95, 15 + d], [99, 21 + d], [96, 23 + d], [97, 27 + d], [94, 32 + d], [85, 34 + d], [78, 29 + d]], glass(87, 20 + d, 12, 15)); q.poly([[90, 15 + d], [95, 14 + d], [95, 16 + d], [90, 17 + d]], plum); q.rect(91, 17 + d, 3, 2, WHITE); q.rect(93, 17 + d, 1, 2, hex('#3f6fd8')); q.rect(92, 27 + d, 5, 1, plum); q.line(87, 22 + d, 89, 28 + d, rose); q.ellipse(83, 20 + d, 1.8, 3, rose)
      })
      before(p, q => { for (const [x, l] of [[82, 17], [87, 11]]) frond(q, [[x, 32 + d], [x + 1, 32 + l * 0.5 + d], [x - 2 + z, 32 + l + d]], 5) }); before(p, q => tusk(q, [[84, 31 + d], [94, 37 + d], [105, 34 + d], [111, 24 + d], [108, 13 + d]]))
      before(p, q => claw(q, [[63, 47 + d], [60 + s * 4, 63], [70 + s * 5, 78], [74 + s * 7, foot - 4 - (s > 0 ? 3 : 0)]], 1, 1))
      p.rect(98, 46 + z, 2, 3, pale); p.rect(102, 53 + w, 1, 2, rose); return
    }
    const fan = (q: Pixels, k: number) => {
      const X = (u: number) => cx + k * u, a = (v: number) => v + d
      const A = (u: number, v: number): Pt => [X(u), a(v)]
      frond(q, [A(6, 12), A(17, 13), A(28, 9 + w * 0.5), A(42, 11 + z)], 7.4, 1, 2.6); frond(q, [A(12, 12), A(20, 6), A(30, 5 + w * 0.5)], 5, 1, 2.6); frond(q, [A(28, 10), A(36, 5 + z * 0.5), A(43, 6 + w * 0.5)], 4.4, 1, 2.4); frond(q, [A(14, 14), A(23, 21 + z), A(33, 19 + w)], 5, 0.92, 2.4); frond(q, [A(30, 10), A(34, 17), A(44, 20 + z)], 4.2, 0.92, 2.2)
    }
    const hinds = (t: number) => { for (const k of [-1, 1]) before(p, q => hoof(q, [[cx + k * 11, 54 + d], [cx + k * 15, 68], [cx + k * 12, 80], [cx + k * 13, foot - 3 - (k * e * s > 0 ? 3 : 0)]], t)) }
    const fronts = (t: number) => { for (const k of [-1, 1]) before(p, q => claw(q, [[cx + k * 15, 46 + d], [cx + k * 24, 62], [cx + k * 19, 76], [cx + k * 21, foot - 4 - (k * e * s < 0 ? 3 : 0)]], t, 0)) }
    const spine = () => { for (const [u, v, l] of [[-16, 36, 11], [16, 36, 11], [-8, 32, 13], [8, 32, 13]]) before(p, q => { const k = Math.sign(u); frond(q, [[cx + u, v + 4 + d], [cx + u + k * 3, v - l * 0.5 + d], [cx + u + k * (l * 0.6), v - l + w * 0.5 + d]], 5, 0.92); frond(q, [[cx + u + k * 2, v - l * 0.4 + d], [cx + u - k * 2, v - l + d]], 3) }) }
    if (back) {
      for (const k of [-1, 1]) before(p, q => tusk(q, [[cx + k * 6, 30 + d], [cx + k * 18, 35 + d], [cx + k * 29, 31 + d], [cx + k * 31, 21 + d]], 0.8, 4.6))
      fronts(0.78); for (const k of [-1, 1]) before(p, q => fan(q, k)); before(p, q => { q.ellipse(cx, 18 + d, 9.5, 11, glass(cx, 18 + d, 10, 12)); for (const u of [-4, 0, 4]) q.line(cx + u, 10 + d, cx + u * 1.3, 27 + d, rose) }); before(p, q => q.ellipse(cx, 36 + d, 12, 12, glass(cx, 36 + d, 12, 12)))
      before(p, q => { q.ellipse(cx, 48 + d, 20, 17, glass(cx, 48 + d, 20, 17)); q.line(cx - 12, 40 + d, cx - 15, 52 + d, pale) }); spine(); for (const v of [38, 46]) before(p, q => { for (const k of [-1, 1]) frond(q, [[cx + k, v + 5 + d], [cx + k * 5, v - 1 + d], [cx + k * 8, v - 6 + w * 0.5 + d]], 4) }); hinds(1); before(p, q => frond(q, [[cx, 54 + d], [cx + s * 2, 66], [cx + 2 - w * 2, 78], [cx + 5 - w * 2, 84]], 6)); return
    }
    hinds(0.72); spine()
    before(p, q => { q.ellipse(cx, 48 + d, 21, 17, glass(cx, 48 + d, 21, 17)); heart(q, cx, 53 + d, 8.5); for (const k of [-1, 1]) q.line(cx + k * 12, 44 + d, cx + k * 11, 56 + d, lit(rose, 1.15)) })
    fronts(1); for (const k of [-1, 1]) before(p, q => fan(q, k))
    before(p, q => q.poly([[cx - 9, 26 + d], [cx + 9, 26 + d], [cx + 12, 42 + d], [cx, 46 + d], [cx - 12, 42 + d]], glass(cx, 34 + d, 12, 12)))
    before(p, q => { for (const [u, l] of [[-5, 13], [5, 12], [0, 18]]) frond(q, [[cx + u, 30 + d], [cx + u + 1, 30 + l * 0.5 + d], [cx + u - 1 + z, 30 + l + d]], 5) })
    before(p, q => {
      q.poly([[cx - 9, 11 + d], [cx - 5, 6 + d], [cx + 5, 6 + d], [cx + 9, 11 + d], [cx + 9, 22 + d], [cx + 6, 31 + d], [cx, 34 + d], [cx - 6, 31 + d], [cx - 9, 22 + d]], glass(cx, 20 + d, 10, 14))
      for (const k of [-1, 1]) { q.rect(cx + (k < 0 ? -7 : 2), 18 + d, 4, 2, WHITE); q.rect(cx + (k < 0 ? -5 : 3), 18 + d, 2, 2, hex('#3f6fd8')); q.line(cx + k * 2 - (k < 0 ? 1 : 0), 17 + d, cx + k * 7 - (k < 0 ? 1 : 0), 15 + d, plum, 1); q.line(cx + k * 7 - (k < 0 ? 1 : 0), 23 + d, cx + k * 5 - (k < 0 ? 1 : 0), 27 + d, rose) }
      q.line(cx - 1, 18 + d, cx - 2, 24 + d, pale); q.rect(cx - 2, 24 + d, 4, 1, plum); q.rect(cx - 3, 28 + d, 6, 1, plum)
    })
    for (const k of [-1, 1]) before(p, q => tusk(q, [[cx + k * 9, 27 + d], [cx + k * 14, 36 + d], [cx + k * 26, 39 + d], [cx + k * 35, 30 + d], [cx + k * 33, 18 + d]], k > 0 ? 0.9 : 1))
    before(p, q => { drop(q, cx - 25, 44 + z); drop(q, cx + 29, 47 + w) })
  } },

  /** A fire shaman who has done this before: dark hair that blows out red, goggles pushed up, one shoulder of steel with a red gem, a black vest and red skirts, and a ribbon of fire swinging from each hand. */
  seasonedPyromancer: { w: 92, h: 78, body: 47, glow: 0.1, paint(p, view, step) {
    const s = legs(step), d = sink(step), side = view === 'side', back = view === 'back', e = back ? -1 : 1, foot = 75, cx = 46, at = from(cx, e, d), P = (u: number, v: number) => at([u, v])[0], w = [0, 2, 0, -2][step % 4], z = [1, 0, -1, 0][step % 4]
    const skin = hex('#dfa077'), dim = lit(skin, 0.76), black = hex('#3b3444'), coal = hex('#25202c'), red = hex('#bd2a26'), deep = hex('#7b1c22'), hide = hex('#875432'), dark = hex('#55302a'), steel = hex('#aab0bc'), boot = hex('#3d2e30')
    const look: Look = { skin, iris: hex('#8a4a1c'), brow: dark, lips: hex('#a0553f'), stern: 1, glance: 1 }
    const leg = (q: Pixels, x: number, lift: number, f: number, toe: number) => { q.rect(x - 3, 54, 6, foot - lift - 54, lit(boot, f)); q.rect(x - 3, 61 - lift, 6, 1, lit(hide, f)); q.rect(x - 3 + Math.min(0, toe), foot - 3 - lift, 7 + Math.abs(toe), 3, lit(boot, f * 1.2)); q.rect(x - 3 + Math.min(0, toe), foot - 1 - lift, 7 + Math.abs(toe), 1, INK) }
    const steelShoulder = (q: Pixels, x: number, k: number) => { q.ellipse(x + k, 39 + d, 5.6, 3.6, lit(steel, 0.8)); q.ellipse(x, 34 + d, 7.4, 6, ball(steel, x, 34 + d, 7.4, 6)); q.line(x - 5, 37 + d, x + 5, 37 + d, lit(steel, 0.5)); q.line(x - 4, 31 + d, x, 29 + d, WHITE) }
    const gem = (q: Pixels, x: number, y: number) => { q.ellipse(x, y, 2.8, 2.8, lit(steel, 0.7)); q.ellipse(x, y, 1.8, 1.8, hex('#f0322c')); q.set(x - 1, y - 1, WHITE) }
    const goggle = (q: Pixels, x: number, y: number) => { q.ellipse(x, y, 2.8, 2.4, hide); q.ellipse(x, y, 1.7, 1.4, hex('#ffb648')); q.set(x - 1, y - 1, WHITE) }
    // Hair: dark at the crown, and red where the wind has it.
    const wind = (p: Pixels, u: number) => before(p, q => {
      for (const [v, l, r, c, wide] of [[21, 21, 5, '#8c2a24', 8], [12, 20, -5, '#8c2a24', 7], [25, 15, 6, '#b52c26', 6], [18, 27, 0, '#b52c26', 8], [14, 23, -2, '#dd412c', 5], [22, 23, 3, '#dd412c', 4]] as [number, number, number, string, number][]) limb(q, curve([P(u + 2, v), P(u - l * 0.35, v + 1 + z), P(u - l * 0.7, v + r * 0.4 + w), P(u - l, v + r + z)], 6), wide, hex(c), 1.2)
      for (const v of [14, 19, 24]) { const way = curve([P(u, v), P(u - 7, v + 1 + z), P(u - 15, v - 1 + w)], 5); way.forEach((a, i) => { const n = way[i + 1]; if (n) q.line(...a, ...n, hex(v === 19 ? '#f0764a' : '#6e2222')) }) }
    })
    if (side) {
      before(p, q => leg(q, cx - s * 5, s > 0 ? 2 : 0, 0.8, 2)); before(p, q => leg(q, cx + 1 + s * 5, s < 0 ? 2 : 0, 1.15, 2))
      before(p, q => limb(q, [P(3, 36), P(11, 41), P(18, 37)], 5.4, dim, 4.6))
      before(p, q => { q.poly([...at([-6, 46], [6, 46]), [cx + 9 + s, 64], [cx + 1, 61], [cx - 9 - s, 68 + z], [cx - 17, 64 + w]], (x, y) => ((x + Math.floor(y / 6)) % 6 < 1 ? deep : x > cx + 3 ? lit(red, 0.8) : red)) })
      before(p, q => { q.poly(at([-6, 31], [4, 30], [7, 36], [6, 47], [-6, 47], [-7, 38]), slab(black, cx - 7, 14)); q.poly(at([4, 31], [7, 36], [6, 42], [4, 38]), skin); q.rect(cx - 6, 46 + d, 13, 3, hide); q.rect(cx + 3, 46 + d, 3, 3, GOLD); q.poly(at([-4, 48], [1, 48], [0, 56], [-5, 55]), lit(hide, 0.8)) })
      before(p, q => q.rect(cx - 2, 26 + d, 6, 6, dim)); wind(p, -4); before(p, q => profile(q, cx + 1, 10 + d, look))
      before(p, q => { q.poly(at([7, 15], [6, 10], [1, 7], [-5, 9], [-8, 16], [-6, 24], [-2, 27], [-1, 19], [2, 15]), dark); q.line(...P(-4, 13), ...P(-5, 22), hex('#8c2a24')); q.line(...P(-5, 11), ...P(5, 13), lit(hide, 0.7), 2) }); before(p, q => goggle(q, cx + 6, 13 + d))
      before(p, q => { limb(q, [P(-1, 38), P(-7 - s, 45), P(-15 - s * 2, 48)], 5.4, skin, 4.6) }); before(p, q => steelShoulder(q, cx - 1, 0)); before(p, q => gem(q, cx + 5, 35 + d))
      return
    }
    before(p, q => leg(q, cx - e * 5, s > 0 ? 3 : 0, back ? 0.8 : 1.15, -e)); before(p, q => leg(q, cx + e * 5, s < 0 ? 3 : 0, back ? 1.15 : 0.8, e))
    before(p, q => { q.poly([...at([-8, 46], [8, 46]), [cx + e * (11 + s), 63], [cx + e * 5, 66], [cx - e * 2, 62], [cx - e * 11, 69 + z], [cx - e * 19, 65 + w]], (x, y) => { const u = (x - cx) * e; return (u - (y - 46) * (u / 16)) % 5 < 1 && u % 3 ? deep : u > 5 ? lit(red, 0.8) : red }); q.line(...P(-6, 49), cx - e * 15, 64 + w, deep); q.line(...P(-1, 49), cx - e * 4, 62, deep); q.line(...P(5, 49), cx + e * 7, 63, deep) })
    before(p, q => limb(q, [P(9, 36), P(16, 43), P(20, 50 - s)], 5.4, back ? skin : dim, 4.6)); before(p, q => limb(q, [P(-9, 37), P(-16, 42), P(-21, 48 + s)], 5.4, back ? dim : skin, 4.6))
    before(p, q => {
      q.poly(at([-10, 32], [-4, 30], [4, 30], [10, 32], [8, 40], [7, 48], [-7, 48], [-8, 40]), slab(black, cx - 10, 20)); if (!back) { q.poly(at([-4, 30], [5, 30], [4, 36], [1, 42], [-2, 36]), skin); q.line(...P(1, 34), ...P(1, 40), dim); q.line(...P(-5, 31), ...P(0, 42), coal); q.line(...P(6, 31), ...P(2, 42), coal); q.line(...P(1, 42), ...P(1, 46), coal) } else q.line(...P(0, 33), ...P(0, 45), coal)
      q.rect(cx - 8, 46 + d, 16, 3, hide); q.line(...P(-7, 36), ...P(9, 33), lit(hide, 0.7), 2)
    })
    if (!back) before(p, q => { q.rect(cx, 46 + d, 4, 4, GOLD); q.rect(cx + 1, 47 + d, 2, 2, hide); q.poly(at([-7, 48], [-2, 48], [-3, 57], [-8, 56]), lit(hide, 0.85)); for (const v of [51, 54]) q.line(...P(-7, v), ...P(-3, v), lit(hide, 0.5)) })
    before(p, q => q.ellipse(...P(10, 34), 3.6, 4, black)); before(p, q => steelShoulder(q, cx - e * 11, -e)); if (!back) before(p, q => gem(q, cx - 4, 34 + d))
    if (back) { wind(p, -5); before(p, q => { q.poly(at([9, 14], [6, 8], [0, 6], [-6, 8], [-9, 14], [-9, 26], [-4, 31], [1, 29], [6, 31], [9, 25]), dark); for (const u of [5, 1, -3]) q.line(...P(u, 17), ...P(u - 1, 27), hex('#8c2a24')) }); before(p, q => q.rect(cx - 8, 13 + d, 16, 2, lit(hide, 0.7))); return }
    wind(p, -6); before(p, q => q.rect(cx - 3, 26 + d, 6, 5, dim)); before(p, q => face(q, cx, 10 + d, look))
    before(p, q => { q.poly(at([1, 12], [-4, 13], [-7, 18], [-8, 27], [-11, 25], [-10, 13], [-5, 8], [2, 7], [7, 9], [9, 14], [10, 26], [7, 22], [6, 14]), dark); q.line(...P(3, 9), ...P(7, 13), hex('#8c2a24')); q.line(...P(-3, 9), ...P(-8, 13), hex('#8c2a24')); q.line(...P(-9, 15), ...P(-9, 23), hex('#8c2a24')) }); p.rect(cx - 2, 25 + d, 5, 1, dim); p.rect(cx - 1, 24 + d, 1, 1, dim); before(p, q => { q.rect(cx - 8, 10 + d, 17, 1, lit(hide, 0.7)); goggle(q, cx - 3, 10 + d); goggle(q, cx + 4, 10 + d) })
  }, spark(p, view, step) {
    const s = legs(step), d = sink(step), side = view === 'side', e = view === 'back' ? -1 : 1, cx = 46, P = (u: number, v: number): Pt => [cx + e * u, v + d], w = [0, 2, 0, -2][step % 4], z = [2, 0, -2, 0][step % 4]
    const big = (t: number) => 5.4 - 4 * t, palm = (x: number, y: number) => { p.ellipse(x, y, 3.6, 3.6, hex('#ffc94a')); p.ellipse(x, y, 2.3, 2.3, hex('#fffbe0')) }
    if (side) {
      const a = P(-17 - s * 2, 48), b = P(20, 36)
      blaze(p, [a, [a[0] - 9, a[1] - 3 + z], [a[0] - 14, a[1] - 13 + w], [a[0] - 20, a[1] - 24 + z]], big, step); blaze(p, [b, [b[0] + 8, b[1] + 2 + z], [b[0] + 14, b[1] - 6 + w], [b[0] + 12, b[1] - 16 + z], [b[0] + 17, b[1] - 24]], big, step); palm(...a); palm(...b)
    } else {
      const a = P(-22, 49 + s), b = P(21, 51 - s)
      blaze(p, [a, [a[0] - e * 9, a[1] - 5 + z], [a[0] - e * 8, a[1] - 15 + w], [a[0] - e * 16, a[1] - 24 + z], [a[0] - e * 13, a[1] - 35]], big, step); blaze(p, [b, [b[0] + e * 11, b[1] - 3 + z], [b[0] + e * 12, b[1] - 14 + w], [b[0] + e * 4, b[1] - 24 + z], [b[0] + e * 9, b[1] - 37]], big, step); palm(...a); palm(...b)
    }
    for (let i = 0; i < 6; i++) { const k = (step * 5 + i * 7) % 20, x = cx + (i % 2 ? 1 : -1) * (26 + ((i * 5) % 11)); p.rect(x, 44 - k * 1.7, 1, 1, hex(k < 10 ? '#ffd84a' : '#ff8a2c')) }
  } },
} satisfies Record<string, Beast>
