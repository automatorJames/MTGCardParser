import { type Fill, hex, lit, mix, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, INK, legs, sink, WHITE } from './tools.ts'

type Pt = [number, number]

/** A straight piece as thick one way as another, which a line is not; it may taper. */
const bar = (p: Pixels, [x0, y0]: Pt, [x1, y1]: Pt, wide: number, f: Fill, end = wide) => {
  const n = Math.hypot(x1 - x0, y1 - y0) || 1, u = -(y1 - y0) / n / 2, v = (x1 - x0) / n / 2
  p.poly([[x0 + u * wide, y0 + v * wide], [x1 + u * end, y1 + v * end], [x1 - u * end, y1 - v * end], [x0 - u * wide, y0 - v * wide]], f)
}
/** A spine, a claw or a lock of hair: thick where it grows, a point at its end. */
const thorn = (q: Pixels, a: Pt, b: Pt, wide: number, f: Fill) => bar(q, a, b, wide, f, 0.6)
/** Something in front of what is painted already, with a dark edge where the two meet to tell them apart. */
const before = (p: Pixels, draw: (q: Pixels) => void) => {
  const q = new Pixels(p.w, p.h), own = new Pixels(p.w, p.h)
  draw(q); own.data.set(q.data); q.outline()
  for (let y = 0; y < q.h; y++) for (let x = 0; x < q.w; x++) if (own.solid(x, y) || (q.solid(x, y) && p.solid(x, y))) { const k = (y * q.w + x) * 4; p.set(x, y, [q.data[k], q.data[k + 1], q.data[k + 2]]) }
}
/** A smooth way through the points, in small steps. */
const curve = (at: Pt[], fine = 12): Pt[] => {
  const out: Pt[] = []
  for (let i = 0; i + 1 < at.length; i++) {
    const a = at[Math.max(0, i - 1)], b = at[i], c = at[i + 1], d = at[Math.min(at.length - 1, i + 2)]
    for (let k = 0; k < fine; k++) { const t = k / fine, f = (j: 0 | 1) => 0.5 * (2 * b[j] + (c[j] - a[j]) * t + (2 * a[j] - 5 * b[j] + 4 * c[j] - d[j]) * t * t + (3 * b[j] - a[j] - 3 * c[j] + d[j]) * t ** 3); out.push([f(0), f(1)]) }
  }
  out.push(at[at.length - 1]); return out
}
/** Which way is across, to the left of the way a curve goes. */
const across = (c: Pt[], i: number): Pt => { const a = c[Math.max(0, i - 2)], b = c[Math.min(c.length - 1, i + 2)], n = Math.hypot(b[0] - a[0], b[1] - a[1]) || 1; return [(b[1] - a[1]) / n, -(b[0] - a[0]) / n] }
/** Something long, round and bent, as thick at each point as asked. Its color goes by how far along, how far across (1 on the left) and how far from the light a place is. */
const tube = (q: Pixels, at: Pt[], r: number[], f: (t: number, a: number, shade: number) => RGB) => {
  const c = curve(at), n = c.length - 1
  c.forEach(([x, y], i) => { const t = i / n, j = Math.min(r.length - 2, Math.floor(t * (r.length - 1))), w = r[j] + (r[j + 1] - r[j]) * (t * (r.length - 1) - j), [u, v] = across(c, i); q.ellipse(x, y, Math.max(0.7, w), Math.max(0.7, w), (a, b) => { const g = (a + 0.5 - x) / w, h = (b + 0.5 - y) / w; return f(t, g * u + h * v, g * 0.5 + h * 0.8) }) })
}
/** Three tones, for a tube. */
const round = (f: RGB) => (_: number, __: number, s: number) => (s < -0.35 ? lit(f, 1.25) : s > 0.4 ? lit(f, 0.68) : f)
/** Points given from the middle of the body, turned about for the back, and sunk with the step. */
const from = (cx: number, e: number, d: number) => (...pts: Pt[]): Pt[] => pts.map(([u, v]) => [cx + e * u, v + d])
/** Light that lies behind whatever is painted already. */
const behind = (p: Pixels, x: number, y: number, c: RGB) => { if (!p.solid(x, y)) p.set(x, y, c) }
/** Cloth in folds that run down it. */
const folds = (f: RGB, cx: number, top: number, flow = 0, n = 0.75): Fill => (x, y) => { const v = Math.sin((x - cx) * n / (1 + (y - top) * 0.02) + flow + (y - top) * 0.05 * Math.sign(x - cx)); return v > 0.6 ? lit(f, 1.22) : v < -0.45 ? lit(f, 0.68) : f }

interface Look { skin: RGB; iris: RGB; brow: RGB; lips: RGB; stern?: number; raised?: number }
/** A face from the front, its crown at y and its middle at x. */
const face = (q: Pixels, x: number, y: number, o: Look) => {
  const dim = lit(o.skin, 0.8), f = o.stern ?? 0
  q.poly([[x - 7, y], [x + 7, y], [x + 7, y + 9], [x + 5, y + 14], [x + 2, y + 17], [x - 2, y + 17], [x - 5, y + 14], [x - 7, y + 9]], u => (u > x + 3 ? dim : o.skin))
  for (const k of [-1, 1]) {
    const l = k < 0 ? x - 5 : x + 2, b = y + 5 - (k > 0 ? o.raised ?? 0 : 0)
    q.rect(l, y + 7, 3, 3, WHITE); q.rect(k < 0 ? l + 1 : l, y + 7, 2, 3, o.iris); q.rect(k < 0 ? l + 1 : l, y + 8, 1, 2, INK); q.rect(l, y + 6, 3, 1, lit(o.brow, 0.7))
    q.line(l - (k < 0 ? 1 : 0), b - (k < 0 ? 0 : -f), l + 2 + (k > 0 ? 1 : 0), b + (k < 0 ? f : 0), o.brow)
  }
  q.rect(x, y + 10, 1, 2, lit(o.skin, 0.68)); q.rect(x - 2, y + 14, 4, 1, o.lips)
}
/** The same one from the side, looking right. */
const profile = (q: Pixels, x: number, y: number, o: Look) => {
  const dim = lit(o.skin, 0.8)
  q.poly([[x - 4, y], [x + 6, y], [x + 6, y + 6], [x + 9, y + 10], [x + 7, y + 11], [x + 7, y + 14], [x + 4, y + 17], [x - 1, y + 16], [x - 5, y + 11]], u => (u < x ? dim : o.skin))
  q.rect(x + 3, y + 7, 3, 3, WHITE); q.rect(x + 4, y + 7, 2, 3, o.iris); q.rect(x + 5, y + 8, 1, 2, INK); q.rect(x + 3, y + 6, 3, 1, lit(o.brow, 0.7)); q.line(x + 2, y + 4 - (o.raised ?? 0), x + 6, y + 4 + (o.stern ?? 0), o.brow); q.rect(x + 4, y + 14, 3, 1, o.lips)
}
/** An open hand, its fingers spread about the way it points (in degrees, up is 90). */
const hand = (q: Pixels, [x, y]: Pt, way: number, f: RGB, r = 5, big = 2.4) => { for (const u of [-42, -14, 14, 42]) { const g = (way + u) * 0.01745; bar(q, [x, y], [x + Math.cos(g) * r, y - Math.sin(g) * r], 1.7, u > 20 ? lit(f, 0.82) : f, 1.2) } q.ellipse(x, y, big, big, f) }

// Sheoldred: a red queen on a tower of dark, ribbed shell.
const BLOOD = hex('#b3283a'), SCARLET = hex('#e0503f'), GORE = hex('#6a1628'), SHELL = hex('#62503e'), RIDGE = hex('#94795a'), PIT = hex('#2e2422'), VIOLET = hex('#9b4fe6'), PEARL = hex('#f0ddcb')
const scythe = (p: Pixels, at: Pt[], r: number[], f: number, k: number, spurs: number[]) => before(p, q => {
  const c = curve(at)
  for (const t of spurs) { const i = Math.floor(t * (c.length - 1)), [u, v] = across(c, i); thorn(q, c[i], [c[i][0] + k * u * (r[0] + 5) + (c[Math.max(0, i - 3)][0] - c[i][0]) * 0.8, c[i][1] + k * v * (r[0] + 5)], r[0] * 0.9, lit(RIDGE, f)) }
  tube(q, at, r, (t, a, s) => lit(t > 0.9 ? PEARL : a * k > 0.35 ? RIDGE : s > 0.35 ? PIT : t * 16 % 4 < 0.7 ? lit(SHELL, 0.7) : SHELL, f))
})
/** The woman at the top of it, her crown at y. */
const queen = (p: Pixels, x: number, y: number, view: string, wave: number) => {
  const side = view === 'side', back = view === 'back', horn = (t: number, _: number, s: number) => (t * 15 % 3 < 0.6 ? GORE : s < -0.45 ? SCARLET : s > 0.4 ? lit(BLOOD, 0.66) : BLOOD)
  const arm = (at: Pt[], f: number, way: number) => before(p, q => { hand(q, at[2], way, lit(SCARLET, f), 6, 2); tube(q, at, [2.8, 2.3, 1.7], round(lit(BLOOD, f))); for (const u of [0, 3, 6]) thorn(q, [at[0][0], at[0][1]], [at[0][0] + Math.sign(at[2][0] - at[0][0]) * (u - 1), at[0][1] - 8 + u * 0.8], 3, GORE) })
  if (side) {
    arm([[x + 1, y + 20], [x + 9, y + 26 - wave], [x + 17, y + 24 - wave * 2]], 0.72, 20)
    before(p, q => { q.poly([[x - 4, y + 15], [x + 4, y + 16], [x + 6, y + 21], [x + 2, y + 28], [x + 5, y + 36], [x - 7, y + 36], [x - 4, y + 28], [x - 6, y + 21]], a => (a < x - 2 ? GORE : a > x + 2 ? SCARLET : BLOOD)); q.poly([[x + 1, y + 18], [x + 6, y + 21], [x + 2, y + 25]], PEARL); q.line(x - 1, y + 27, x + 3, y + 33, PEARL) })
    before(p, q => tube(q, [[x + 3, y], [x + 8, y - 4], [x + 13, y - 2], [x + 17, y - 7], [x + 14, y - 13]], [3.6, 3.2, 2.7, 1.9, 0.7], (t, a, s) => lit(horn(t, a, s), 0.74)))
    before(p, q => { q.poly([[x - 4, y + 2], [x + 5, y + 2], [x + 5, y + 7], [x + 7, y + 9], [x + 5, y + 13], [x + 2, y + 15], [x - 3, y + 13]], a => (a < x ? lit(PEARL, 0.72) : lit(PEARL, 0.95))); q.rect(x + 2, y + 7, 3, 2, hex('#ffb020')); q.rect(x + 4, y + 8, 1, 1, INK); q.rect(x + 3, y + 11, 3, 1, GORE) })
    before(p, q => { tube(q, [[x + 1, y], [x - 6, y - 3], [x - 13, y + 1], [x - 20, y - 3], [x - 20, y - 9], [x - 15, y - 14]], [4.2, 3.9, 3.5, 2.8, 1.9, 0.7], horn); q.poly([[x - 1, y + 4], [x + 7, y + 5], [x + 6, y - 2], [x + 2, y - 5], [x - 2, y]], BLOOD); q.line(x + 6, y + 4, x + 4, y - 3, SCARLET) })
    before(p, q => tube(q, [[x - 2, y + 5], [x - 5, y + 11], [x - 1, y + 16], [x + 3, y + 15]], [2.6, 2.2, 1.6, 0.7], horn))
    arm([[x - 2, y + 20], [x + 1, y + 28 + wave], [x + 10, y + 31 + wave * 2]], 1, -5); return
  }
  const e = back ? -1 : 1
  for (const k of [-1, 1]) arm([[x + k * 7, y + 19], [x + k * 15, y + 25 + k * wave], [x + k * 23, y + 27 + k * e * 2 + k * wave * 2]], k * e > 0 ? 0.88 : 1, k > 0 ? -25 : 205)
  before(p, q => {
    q.poly([[x - 7, y + 16], [x + 7, y + 16], [x + 8, y + 21], [x + 4, y + 28], [x + 7, y + 36], [x - 7, y + 36], [x - 4, y + 28], [x - 8, y + 21]], a => (a < x - 3 ? SCARLET : a > x + 3 ? GORE : BLOOD)); q.rect(x - 2, y + 13, 4, 4, BLOOD)
    if (back) { for (let i = 0; i < 5; i++) q.poly([[x - 2.4, y + 19 + i * 4], [x, y + 15 + i * 4], [x + 2.4, y + 19 + i * 4]], i % 2 ? GORE : PEARL) } else { for (const k of [-1, 1]) { q.poly([[x + k, y + 21], [x + k * 7, y + 18], [x + k * 6, y + 23], [x + k * 2, y + 25]], PEARL); q.line(x + k * 3, y + 27, x + k, y + 32, PEARL) } q.rect(x - 1, y + 26, 2, 9, GORE) }
  })
  for (const k of [-1, 1]) before(p, q => tube(q, [[x + k * 3, y - 1], [x + k * 11, y - 3], [x + k * 19, y + 1], [x + k * 26, y - 3], [x + k * 26, y - 9], [x + k * 21, y - 14]], [4.2, 3.9, 3.5, 2.9, 2, 0.7], horn))
  before(p, q => q.poly([[x - 8, y + 2], [x + 8, y + 2], [x + 10, y + 9], [x + 7, y + 17], [x - 7, y + 17], [x - 10, y + 9]], a => (Math.abs(a + 0.5 - x) > 7.5 ? GORE : hex('#3a1020'))))
  if (back) before(p, q => q.poly([[x - 6, y], [x + 6, y], [x + 7, y + 8], [x + 3, y + 15], [x - 3, y + 15], [x - 7, y + 8]], (a, b) => ((b - y) % 4 < 1 ? GORE : a > x + 1 ? lit(BLOOD, 0.75) : BLOOD)))
  else before(p, q => {
    q.poly([[x - 5, y + 2], [x + 5, y + 2], [x + 5, y + 9], [x + 2, y + 15], [x - 2, y + 15], [x - 5, y + 9]], a => (a > x + 1 ? lit(PEARL, 0.78) : PEARL)); for (const k of [-1, 1]) q.poly([[x + k, y + 9], [x + k * 5, y + 5], [x + k * 5, y + 8]], hex('#3a1020')); for (const k of [-4, 2]) { q.rect(x + k, y + 7, 2, 2, hex('#ffb020')); q.rect(x + k + (k < 0 ? 1 : 0), y + 8, 1, 1, INK) } q.rect(x - 2, y + 12, 4, 1, BLOOD); q.set(x + 2, y + 11, BLOOD)
    q.poly([[x - 7, y + 5], [x - 6, y - 1], [x, y - 5], [x + 6, y - 1], [x + 7, y + 5], [x + 2, y + 3], [x, y + 8], [x - 2, y + 3]], a => (a < x ? SCARLET : BLOOD))
  })
  for (const k of [-1, 1]) before(p, q => tube(q, [[x + k * 7, y + 3], [x + k * 12, y + 6], [x + k * 12, y + 12], [x + k * 8, y + 13]], [2.3, 2, 1.5, 0.7], horn))
}

// Jodah's clothes.
const COAT = hex('#3b2f42'), CLARET = hex('#8c2741'), FUR = hex('#7a5638'), BRASS = hex('#d0a050'), LILAC = hex('#a95fd0'), BRUN = hex('#6b4128'), FAIR = hex('#f0c0a0'), JODAH: Look = { skin: FAIR, iris: hex('#5a7a8c'), brow: hex('#4a2c1c'), lips: hex('#a85a50'), raised: 1 }
/** A rope of wisteria, hung so. */
const garland = (p: Pixels, at: Pt[], w: number) => before(p, q => { const c = curve(at, 8); c.forEach(([x, y], i) => { if (i % 2) return; const u = (i / 2) % 3 - 1; q.ellipse(x + u * 0.8 + w * i / c.length, y, 2.2 - i / c.length * 0.7, 1.7, i % 4 ? LILAC : hex('#8444b0')); q.set(x + u * 1.2 + w * i / c.length, y - 1, hex('#d8a0ee')); q.set(x - u + w * i / c.length, y + 1, hex('#5e2c86')) }) })
/** His staff: an orb as pale as the moon in an iron claw. */
const moonstaff = (p: Pixels, a: Pt, b: Pt) => before(p, q => {
  const n = Math.hypot(b[0] - a[0], b[1] - a[1]), u = (b[0] - a[0]) / n, v = (b[1] - a[1]) / n, P = (i: number, j: number): Pt => [b[0] + u * i - v * j, b[1] + v * i + u * j], IRON = hex('#4c4654')
  bar(q, a, b, 3, hex('#5a4a50')); for (const k of [-1, 1]) { bar(q, P(-3, 0), P(3, k * 6), 3.4, IRON); thorn(q, P(3, k * 6), P(11, k * 5), 3.4, lit(IRON, 1.15)); thorn(q, P(0, k * 2), P(-5, k * 7), 3, IRON) }
  const [x, y] = P(8, 0); q.ellipse(x, y, 4.4, 4.4, ball(hex('#a8c0cc'), x, y, 4.4, 4.4)); q.rect(x - 2, y - 3, 2, 2, WHITE)
})
const tousled = (q: Pixels, x: number, y: number, locks: [number, number, number, number][], wave: number) => { for (const [a, b, c, d] of locks) thorn(q, [x + a, y + b], [x + c, y + d + (d > 8 ? wave : 0)], 5, (c + d) % 2 ? BRUN : lit(BRUN, 0.75)) }

// The Devastator: brick red and rose, with pale spines.
const RUST = hex('#b23a3c'), FLUSH = hex('#dc6c5e'), GARNET = hex('#702030'), BLUSH = hex('#e8a08c'), SPINE = hex('#f2cdb4'), SOOT = hex('#40343e'), SKIN = hex('#c25a62')
const wing = (q: Pixels, x: number, y: number, e: number, long: number, lift: number, t = 1) => {
  const w: Pt = [x + e * long * 0.42, y - long * 0.6 - lift], ends: Pt[] = [[x + e * long * 1.02, y - long * 0.5 - lift * 1.4], [x + e * long * 1.08, y - long * 0.02 - lift], [x + e * long * 0.86, y + long * 0.34 - lift * 0.5], [x + e * long * 0.42, y + long * 0.42]], rim: Pt[] = [[x, y], w]
  ends.forEach((a, i) => { rim.push(a); const n = ends[i + 1] ?? [x, y + 8]; rim.push([(a[0] + n[0]) * 0.43 + w[0] * 0.14, (a[1] + n[1]) * 0.43 + w[1] * 0.14]) })
  q.poly(rim, (a, b) => { const k = Math.hypot(a - w[0], b - w[1]) / long + 0.04 * Math.sin(a * 0.9 + b * 0.7); return lit(k < 0.3 ? lit(SKIN, 0.72) : k < 0.66 ? SKIN : k < 0.9 ? hex('#d8807a') : BLUSH, t) })
  for (const a of ends) bar(q, w, a, 2.8, lit(GARNET, t), 1)
  for (let i = 1; i < 8; i++) { const a: Pt = [x + (w[0] - x) * i / 8, y + (w[1] - y) * i / 8]; thorn(q, a, [a[0] - e * 4, a[1] - 5], 3.4, lit(SOOT, t)) }
  bar(q, [x, y], w, 7, lit(RUST, t), 4); q.line(x, y - 2, w[0], w[1] - 1, lit(FLUSH, t)); thorn(q, w, [w[0] + e * 2, w[1] - 9], 4, lit(SOOT, t)); thorn(q, w, [w[0] + e * 7, w[1] - 6], 3.4, lit(SOOT, t))
}
/** A neck: pale rings along its throat, spines along its other side. */
const neck = (p: Pixels, at: Pt[], r: number[], k: number, t = 1, throat = true) => before(p, q => {
  const c = curve(at); if (k) for (let i = 3; i < c.length - 2; i += 4) { const [u, v] = across(c, i), w = (r[0] + (r[r.length - 1] - r[0]) * i / c.length) + 4; thorn(q, c[i], [c[i][0] + k * u * w, c[i][1] + k * v * w], 4, lit(SPINE, t)) }
  tube(q, at, r, (u, a, s) => lit((k ? a * k < -0.35 : throat && Math.abs(a) < 0.55) ? (u * c.length % 4 < 1.2 ? RUST : BLUSH) : s > 0.62 ? GARNET : a * k > 0.35 ? FLUSH : (Math.floor(u * c.length) % 5 === 0 ? lit(RUST, 0.84) : RUST), t))
})
/** One of its heads from the side, turned so many degrees up. */
const drake = (p: Pixels, [x, y]: Pt, up: number, e: number, z: number, gape: number, t = 1) => {
  const c = Math.cos(up * 0.01745) * z, s = Math.sin(up * 0.01745) * z, P = (u: number, v: number): Pt => [x + e * (u * c + v * s), y - u * s + v * c]
  before(p, q => tube(q, [P(-2, -5), P(-9, -11), P(-19, -12)], [2.6 * z, 1.8 * z, 0.7], round(lit(hex('#6a5862'), t * 0.8))))
  before(p, q => {
    q.poly([P(0, 1), P(16, 1), P(14, 6 + gape), P(1, 8)], hex('#571425')); q.poly([P(3, 5), P(12, 4 + gape * 0.8), P(13, 6 + gape), P(3, 8)], hex('#e88a6a'))
    q.poly([P(-6, 3), P(1, 6), P(6, 7 + gape * 0.6), P(15, 6 + gape), P(14, 9 + gape), P(5, 11 + gape * 0.5), P(-5, 9)], lit(BLUSH, t)); for (const u of [6, 9.5, 13]) thorn(q, P(u, 7 + gape * 0.8), P(u, 3.6 + gape * 0.8), 2, WHITE)
    for (const u of [-3, 2, 7]) thorn(q, P(u, 9 + gape * 0.3), P(u - 4, 14 + gape * 0.3), 3, lit(SPINE, t))
  })
  before(p, q => {
    for (const [a, b] of [[-5, -2], [-5, 3]]) thorn(q, P(a, b), P(a - 8, b + 1), 4, lit(SPINE, t))
    q.poly([P(-7, -3), P(-3, -7), P(3, -7), P(9, -4), P(16, -5), P(19, -2), P(18, 2), P(8, 2), P(1, 5), P(-6, 6)], lit(RUST, t)); q.poly([P(-3, -7), P(3, -7), P(9, -4), P(16, -5), P(17, -3.6), P(8, -2), P(-3, -4)], lit(FLUSH, t))
    for (const u of [9, 12.5, 16]) thorn(q, P(u, 1), P(u, 5), 2.2, WHITE)
    const [a, b] = P(4, -1); q.rect(Math.round(a) - 1, Math.round(b) - 1, 3, 2, hex('#ffe05a')); q.rect(Math.round(a), Math.round(b) - 1, 1, 2, INK); q.set(...P(17, -3), INK)
  })
  before(p, q => tube(q, [P(0, -5), P(-6, -12), P(-16, -15)], [2.8 * z, 2 * z, 0.7], round(lit(hex('#7a6670'), t))))
}
/** Fire poured straight down from a mouth onto the ground, where it splashes. */
const pour = (p: Pixels, x: number, y: number, foot: number, e: number, step: number) => {
  const n = foot - y
  for (let i = 0; i <= n; i++) { const t = i / n, w = 1.6 + t * 2.2 + Math.sin(i * 0.9 + step * 1.57) * 0.7, u = x - e * t * 3; p.rect(u - w, y + i, w * 2, 1, hex('#ff7a2c')); p.rect(u - w * 0.55, y + i, w * 1.1, 1, hex('#ffd84a')); if (i % 5 !== step) p.set(u, y + i, WHITE) }
  for (let i = -5; i <= 5; i++) { const h = (11 - Math.abs(i) * 1.6) * (0.7 + 0.3 * Math.sin(i * 2.3 + step * 1.57)), u = x - e * 3 + i * 2.2; thorn(p, [u, foot + 1], [u + i * 0.5, foot - h], 4, hex('#e2501e')); thorn(p, [u, foot + 1], [u + i * 0.3, foot - h * 0.6], 2.6, hex('#ffb030')) }
  p.rect(x - e * 3 - 5, foot - 1, 10, 2, hex('#fff0a0'))
}

// The Djinn, who knows how good he looks.
const AZURE = hex('#3f9fd8'), DEEP = hex('#2a5fa8'), PLUM = hex('#6a3cb0'), VEST = hex('#2f3040'), COPPER = hex('#c8783c'), GILT = hex('#f0b868'), TEAL = hex('#24574a'), RUBY = hex('#e8324a'), DJINN: Look = { skin: AZURE, iris: hex('#f0d048'), brow: hex('#35206a'), lips: DEEP, raised: 2, stern: 1 }
/** His staff: a broken ring of copper with an iron ball afloat in it. */
const ringstaff = (p: Pixels, a: Pt, b: Pt, e: number, bob: number) => before(p, q => {
  bar(q, a, b, 2.8, COPPER); for (const t of [0.3, 0.72]) { const x = a[0] + (b[0] - a[0]) * t, y = a[1] + (b[1] - a[1]) * t; q.rect(x - 2, y - 1, 5, 3, GILT) }
  const x = b[0] - e, y = b[1] - 9
  for (let i = -20; i <= 218; i += 4) { const g = (i + 150 * (e > 0 ? 1 : 0.93)) * 0.01745; q.ellipse(x + Math.cos(g) * 9, y - Math.sin(g) * 9, 1.5, 1.5, i % 40 < 12 ? GILT : COPPER) }
  for (const [u, v, c, d] of [[-9, 2, -15, 4], [9, 2, 15, 0], [-7, 7, -10, 12], [0, 9, 0, 13]]) thorn(q, [x + e * u, y + v], [x + e * c, y + d], 3, GILT)
  q.ellipse(x + e * 4, y + 7, 4, 2.4, COPPER); q.ellipse(x + e * 4, y + 7, 2, 1, INK)
  q.ellipse(x - e, y - 1 + bob, 4.6, 4.6, ball(hex('#7c8a86'), x - e, y - 1 + bob, 4.6, 4.6)); q.line(x - 4, y + bob, x + 2, y + bob, hex('#44504e'))
})

// The Loamspeaker: dusky skin painted with blue, leaves of violet, branches growing at the shoulders.
const UMBER = hex('#b88468'), WOAD = hex('#3c3a68'), HOOD = hex('#46325a'), MOSS = hex('#5a8a5c'), SASH = hex('#8e3a7c'), BARK = hex('#8f7560'), ROOT = hex('#5a4840'), ELF: Look = { skin: UMBER, iris: hex('#4f8a4a'), brow: hex('#241c2c'), lips: hex('#8a4a44') }
/** Skin with its painted bands. */
const inked = (f = 1) => (t: number, _: number, s: number): RGB => lit((t * 7 + s * 0.5 + 8) % 1.5 < 0.6 ? WOAD : s > 0.45 ? lit(UMBER, 0.74) : s < -0.4 ? lit(UMBER, 1.15) : UMBER, f)
const branch = (p: Pixels, x: number, y: number, e: number, w: number, f = 1) => before(p, q => { const c = round(lit(BARK, f)); tube(q, [[x, y], [x + e * 7, y + 1], [x + e * 13, y - 3], [x + e * 19, y - 2 + w], [x + e * 22, y - 7 + w]], [3, 2.4, 1.9, 1.5, 0.7], c); tube(q, [[x + e * 10, y - 2], [x + e * 14, y - 8], [x + e * 12, y - 12 + w]], [1.8, 1.3, 0.7], c); tube(q, [[x + e * 5, y + 1], [x + e * 11, y + 5], [x + e * 16, y + 4]], [1.8, 1.3, 0.7], c) })
const crook = (p: Pixels, x: number, top: number, foot: number, e: number) => before(p, q => { tube(q, [[x + e * 3, foot], [x + e, foot - 22], [x - e, top + 24], [x + e * 2, top + 15], [x - e * 5, top + 9], [x - e * 1, top + 2], [x - e * 8, top + 3]], [1.4, 1.5, 1.9, 2.4, 2.4, 1.9, 0.8], (t, a, s) => (t > 0.45 && a > 0.3 ? hex('#d8c4b4') : s > 0.4 ? lit(BARK, 0.66) : t < 0.4 ? lit(BARK, 0.84) : BARK)); thorn(q, [x, top + 17], [x + e * 7, top + 11], 3, BARK) })
/** What he has talked out of the ground: a log with a face, on roots, with a green eye. */
const loam = (p: Pixels, x: number, foot: number, view: string, e: number, s: number, d: number) => {
  const bark: Fill = (a, b) => { const g = Math.sin((a - x) * 0.25 + b * 0.9 + Math.sin(a * 0.3) * 1.4); return b < foot - 24 + d ? lit(ROOT, 1.35) : g > 0.7 ? lit(ROOT, 1.22) : g < -0.6 ? lit(ROOT, 0.66) : ROOT }
  before(p, q => { for (const [u, k] of [[-12, 1], [-4, -1], [5, 1], [13, -1]]) { const l = k * s > 0 ? 3 : 0; tube(q, [[x + u, foot - 10 + d], [x + u * 1.25, foot - 5 - l], [x + u * 1.3 + e * k * s * 2, foot - 1 - l]], [4, 3, 1.6], round(lit(ROOT, k > 0 ? 0.95 : 0.7))) } })
  before(p, q => { for (const [u, v, a, b] of [[-10, -22, -17, -33], [-3, -25, -6, -36], [6, -24, 10, -34], [-14, -16, -21, -21]]) tube(q, [[x + e * u, foot + v + d], [x + e * (u + a) / 2 + 2, foot + (v + b) / 2 + d], [x + e * a, foot + b + d]], [2.6, 1.8, 0.7], round(BARK)); q.poly(from(x, e, foot + d)([-17, -12], [-14, -22], [-5, -27], [8, -25], [16, -19], [18, -11], [13, -5], [-12, -5]), bark) })
  if (view === 'back') { p.ellipse(x, foot - 14 + d, 6, 5, lit(ROOT, 1.3)); p.ellipse(x, foot - 14 + d, 4, 3.4, lit(ROOT, 0.7)); p.ellipse(x, foot - 14 + d, 2, 1.6, lit(ROOT, 1.3)); return }
  const eyes = view === 'side' ? [8] : [-6, 7]
  for (const u of eyes) { const a = x + e * u, b = foot - 17 + d; p.ellipse(a, b, 4.6, 3.6, hex('#1e1618')); p.ellipse(a, b + 0.4, 2.8, 2.2, hex('#7ee05a')); p.rect(a, b - 1, 1, 3, hex('#15401c')); p.set(a - 1, b - 1, WHITE) }
  const m = view === 'side' ? [4, 17] : [-9, 11]; for (let u = m[0]; u < m[1]; u++) p.rect(x + e * u, foot - 9 + d + ((u + 20) % 4 < 2 ? 0 : 1), 1, 2, hex('#1e1618'))
  for (const [u, v] of [[-10, -24], [3, -26], [12, -21]]) { p.ellipse(x + e * u, foot + v + d, 2.6, 1.6, MOSS); p.set(x + e * u, foot + v - 1 + d, lit(MOSS, 1.3)) }
}

/** Dominaria United. */
export const DOMINARIAUNITED = {
  /** A crimson queen in a crown of horns, before a burning sun, her arms held out over her people: below the waist she is a tower of dark ribbed shell with violet light between its ribs, which goes on four clawed legs and waves four thin scythes. */
  sheoldredApocalypse: { w: 136, h: 122, body: 46, glow: 0.12, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', foot = 119, s = legs(step), d = sink(step), w = [0, 1, 0, -1][step % 4], g = Math.abs(step % 4 - 2) / 2
    const lilac = mix(VIOLET, hex('#e2a8ff'), g * 0.7)
    const sun = (x: number, y: number) => { for (let b = -21; b <= 21; b++) for (let a = -21; a <= 21; a++) { const r = Math.hypot(a, b) + (step % 2) * 0.7; if (y + b > 1 && (r < 14 || (r < 17.5 && (a + b + 60) % 2 === 0))) behind(p, x + a, y + b, r < 10 ? hex('#fff6cc') : r < 14 ? hex('#ffdc88') : hex('#f8a860')) } }
    const foreleg = (at: Pt[], r: number, f: number, k: number) => scythe(p, at, [r * 0.8, r, r * 0.75, r * 0.5, 0.7], f, k, [0.2, 0.36, 0.5])
    if (side) {
      const cx = 64, qx = cx + 16
      const shell = () => before(p, q => {
        for (const [a, b, u, v] of [[-4, 62, -18, 50], [-14, 70, -29, 60], [-24, 80, -39, 73], [-30, 90, -44, 88]]) thorn(q, [cx + a, b + d], [cx + u, v + d], 11, RIDGE)
        q.poly([[cx + 9, 50 + d], [cx + 23, 50 + d], [cx + 27, 64 + d], [cx + 27, 82 + d], [cx + 19, 97 + d], [cx, 103 + d], [cx - 22, 101 + d], [cx - 34, 92 + d], [cx - 27, 79 + d], [cx - 12, 65 + d]], (x, y) => {
          const u = (cx + 30 - x) * 0.8 + (y - 50 - d) * 0.28, v = Math.floor(u) % 9, edge = x > cx + 20 - Math.abs(y - 72 - d) * 0.1
          return edge ? (x > cx + 24 ? SHELL : RIDGE) : y > 60 + d && y < 95 + d && v < 4 ? (v > 0 && v < 3 && (y + Math.floor(x / 3)) % 8 < 6 ? lilac : PIT) : y > 94 + d ? lit(SHELL, v < 4 ? 0.42 : 0.55) : v === 4 ? RIDGE : v > 6 ? lit(SHELL, 0.74) : SHELL
        })
        for (const y of [66, 76, 86]) thorn(q, [cx + 24, y + d], [cx + 34, y - 5 + d], 6, RIDGE)
      })
      scythe(p, [[cx + 8, 64 + d], [cx + 24, 58], [cx + 40, 50 + w], [cx + 44, 36 + w * 2], [cx + 37, 30 + w * 2]], [4, 3.4, 2.8, 2, 0.7], 0.66, 1, [0.3, 0.55])
      foreleg([[cx + 12, 90 + d], [cx + 30 + s, 80], [cx + 40 + s * 4, 96], [cx + 36 + s * 6, foot - (s > 0 ? 2 : 0)]], 6, 0.66, 1)
      foreleg([[cx - 16, 92 + d], [cx - 30 - s, 86], [cx - 38 - s * 4, 100], [cx - 32 - s * 6, foot - (s < 0 ? 2 : 0)]], 6, 0.66, -1)
      queen(p, qx, 18 + d, view, w); shell()
      foreleg([[cx - 10, 92 + d], [cx - 22 + s, 84], [cx - 29 + s * 4, 100], [cx - 20 + s * 6, foot - (s > 0 ? 2 : 0)]], 7.4, 1, -1)
      foreleg([[cx + 8, 90 + d], [cx + 21 - s, 82], [cx + 29 - s * 4, 98], [cx + 22 - s * 6, foot - (s < 0 ? 2 : 0)]], 7.4, 1, 1)
      scythe(p, [[cx - 14, 74 + d], [cx - 25, 66], [cx - 38, 54 - w], [cx - 42, 38 - w * 2], [cx - 34, 31 - w * 2]], [4.4, 3.8, 3, 2.1, 0.7], 1, -1, [0.3, 0.55])
      scythe(p, [[cx + 21, 76 + d], [cx + 30, 73], [cx + 42, 66 - w], [cx + 52, 54 - w * 2], [cx + 48, 45 - w * 2]], [4.4, 3.8, 3, 2.1, 0.7], 1, 1, [0.3, 0.55])
      sun(qx - 3, 19 + d); return
    }
    const cx = 68
    const tower = () => before(p, q => {
      for (const k of [-1, 1]) for (const [a, b, u, v] of [[10, 60, 20, 48], [16, 72, 30, 62], [21, 84, 36, 76], [23, 94, 37, 91]]) thorn(q, [cx + k * a, b + d], [cx + k * u, v + d], 10, k < 0 ? RIDGE : lit(RIDGE, 0.8))
      q.poly([[cx - 7, 49 + d], [cx + 7, 49 + d], [cx + 14, 60 + d], [cx + 20, 74 + d], [cx + 26, 90 + d], [cx + 17, 102 + d], [cx, 110 + d], [cx - 17, 102 + d], [cx - 26, 90 + d], [cx - 20, 74 + d], [cx - 14, 60 + d]], (x, y) => {
        const u = Math.abs(x + 0.5 - cx), v = y - d - 50 + (back ? -u * 0.4 : u * 0.55), m = Math.floor(v + 9) % 9, f = x > cx ? 0.8 : 1
        if (u < 4) return back ? (m < 3 ? RIDGE : u < 1 ? RIDGE : lit(SHELL, f)) : lit(x < cx ? RIDGE : SHELL, m === 0 ? 0.7 : 1)
        if (y > 62 + d && u < 8 + (y - 50 - d) * 0.3 && m < 4) return m > 0 && m < 3 && (Math.floor(u) + Math.floor(y / 9)) % 7 < 6 ? lilac : PIT
        return lit(m === 4 ? RIDGE : m > 6 ? lit(SHELL, 0.74) : SHELL, f)
      })
      if (!back) for (const [y, r] of [[62, 4], [74, 5], [88, 6]]) q.poly([[cx - r, y + d], [cx, y - 8 + d], [cx + r, y + d], [cx, y + 7 + d]], x => (x < cx ? lit(RIDGE, 1.2) : lit(SHELL, 1.05)))
    })
    const arms = () => { for (const k of [-1, 1]) {
      const f = k < 0 ? 1 : 0.84, a = k * w, near = k * (back ? -1 : 1) < 0
      scythe(p, near ? [[cx + k * 11, 64 + d], [cx + k * 26, 62], [cx + k * 36, 50 + a], [cx + k * 37, 36 + a * 2], [cx + k * 29, 33 + a * 2]] : [[cx + k * 11, 66 + d], [cx + k * 25, 66], [cx + k * 37, 58 + a], [cx + k * 41, 44 + a * 2], [cx + k * 34, 40 + a * 2]], [4.2, 3.6, 2.9, 2.1, 0.7], f, k, [0.3, 0.55])
      scythe(p, near ? [[cx + k * 16, 78 + d], [cx + k * 34, 76], [cx + k * 50, 68 - a], [cx + k * 59, 54 - a * 2], [cx + k * 53, 46 - a * 2]] : [[cx + k * 16, 80 + d], [cx + k * 34, 79], [cx + k * 50, 74 - a], [cx + k * 61, 64 - a * 2], [cx + k * 59, 54 - a * 2]], [4.8, 4, 3.2, 2.2, 0.7], f, k, [0.3, 0.55])
    } }
    const stand = (front: boolean) => { for (const k of [-1, 1]) { const l = (k * s > 0) === front ? 3 : 0, f = (front ? 1 : 0.7) * (k < 0 ? 1 : 0.86); foreleg(front ? [[cx + k * 10, 94 + d], [cx + k * 25, 88 - l], [cx + k * 33, 102 - l], [cx + k * 25, foot - l]] : [[cx + k * 16, 88 + d], [cx + k * 38, 80 - l], [cx + k * 50, 96 - l], [cx + k * 46, foot - 1 - l]], front ? 7.6 : 6.4, f, k) } }
    stand(false); if (back) { queen(p, cx, 18 + d, view, w); arms(); tower() } else { arms(); queen(p, cx, 18 + d, view, w); tower() } stand(true); sun(cx, 19 + d)
  } },

  /** A friendly young man in a hurry to explain: brown hair on end, a high white collar, a long dark coat over claret and brass, two ropes of lilac flowers that his hosts have hung on him, both palms held out, and his moon-topped staff on his back. */
  jodahUnifier: { w: 78, h: 76, body: 50, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', foot = 73, s = legs(step), d = sink(step), w = [0, 1.6, 0, -1.6][step % 4], cx = 39
    const boot = (x: number, l: number, f: number, k = 0) => before(p, q => { q.rect(x - 3, 54, 7, foot - 54 - l, lit(hex('#46322e'), f)); q.rect(x - 3, 61 - l, 7, 1, lit(BRASS, f * 0.8)); q.rect(x - 3 - (k < 0 ? 2 : 0), foot - 3 - l, 7 + (k ? 3 : 0), 4, lit(hex('#2c2024'), f)) })
    const arm = (at: Pt[], f: number, way: number) => before(p, q => { hand(q, at[3], way, lit(FAIR, f), 5, 2.4); tube(q, [at[0], at[1]], [4.6, 4], round(lit(COAT, 1.1 * f))); tube(q, [at[1], at[2]], [4.2, 3.4], (t, a, b) => lit((t * 9 + a * 2 + 9) % 3 < 1 ? lit(FUR, 0.72) : b < -0.3 ? lit(FUR, 1.25) : FUR, f)); bar(q, at[2], at[3], 5.4, lit(BRASS, f), 4.6) })
    const coat = (pts: Pt[], flow: number) => before(p, q => { q.poly(pts, folds(COAT, cx, 30, flow, 0.6)) })
    if (side) {
      const x = cx
      moonstaff(p, [x + 2, 62 + d], [x - 18, 17 + d])
      arm([[x + 3, 32 + d], [x + 8, 41 + d], [x + 16, 41 + d - w], [x + 19, 40 + d - w]], 0.78, 25)
      boot(x + 1 - s * 5, s < 0 ? 2 : 0, 0.72, 1); boot(x + 1 + s * 5, s > 0 ? 2 : 0, 1, 1)
      before(p, q => { q.poly([[x - 5, 27 + d], [x + 5, 27 + d], [x + 8, 34 + d], [x + 7, 42 + d], [x - 5, 42 + d]], CLARET); q.poly([[x - 4, 44 + d], [x + 7, 44 + d], [x + 10 + s, 62 + d], [x + 2, 64 + d]], folds(CLARET, x, 44)); q.poly([[x + 3, 44 + d], [x + 8, 44 + d], [x + 11 + s, 61 + d], [x + 6 + s, 62 + d]], BRUN); for (const y of [50, 56]) q.rect(x + 5 + s * (y - 44) * 0.05, y + d, 5, 1, BRASS); q.rect(x - 4, 41 + d, 12, 4, hex('#8ea6bc')); q.rect(x - 4, 42 + d, 12, 1, hex('#c4d6e2')) })
      coat([[x - 7, 27 + d], [x + 1, 27 + d], [x + 3, 40 + d], [x + 2, 52 + d], [x + 4 - w, 67 + d], [x - 6 - w, 69 + d], [x - 15 - w * 2, 66 + d], [x - 9, 46 + d]], 0)
      garland(p, [[x + 1, 25 + d], [x + 6, 32 + d], [x + 7, 45 + d], [x + 8, 60 + d]], w)
      before(p, q => q.poly([[x - 9, 28 + d], [x - 2, 25 + d], [x + 4, 27 + d], [x + 5, 31 + d], [x - 1, 34 + d], [x - 8, 33 + d]], (_, b) => (b > 31 + d ? BRASS : lit(FUR, 0.85))))
      arm([[x - 2, 34 + d], [x + 1, 44 + d], [x + 10, 45 + d + w], [x + 13, 44 + d + w]], 1, 15)
      before(p, q => q.poly([[x - 4, 22 + d], [x + 5, 23 + d], [x + 5, 28 + d], [x - 4, 28 + d]], a => (a < x ? lit(WHITE, 0.82) : WHITE)))
      before(p, q => profile(q, x + 1, 8 + d, JODAH))
      before(p, q => { q.poly([[x - 6, 7 + d], [x + 2, 4 + d], [x + 8, 7 + d], [x + 7, 10 + d], [x + 3, 11 + d], [x + 2, 17 + d], [x - 1, 17 + d], [x - 2, 24 + d], [x - 8, 20 + d]], a => (a < x - 3 ? lit(BRUN, 0.75) : BRUN)); tousled(q, x, 6 + d, [[3, 1, 11, 4], [2, 0, 8, -3], [-1, 1, -3, -3], [-5, 4, -12, 1], [-6, 9, -13, 10], [-6, 14, -11, 18], [-2, 14, -4, 20], [4, 2, 9, 7]], w); q.line(x - 3, 6 + d, x + 3, 6 + d, lit(BRUN, 1.3)) })
      return
    }
    const e = back ? -1 : 1, X = (u: number) => cx + e * u
    const limbs = () => { for (const k of [-1, 1]) arm([[cx + k * 10, 32 + d], [cx + k * 16, 42 + d], [cx + k * 23, 40 + d + k * w], [cx + k * 26, 38 + d + k * w]], k > 0 ? 0.84 : 1, k > 0 ? 45 : 135) }
    if (!back) { moonstaff(p, [cx + 9, 60 + d], [cx - 19, 19 + d]); coat([[cx - 11, 29 + d], [cx + 11, 29 + d], [cx + 14, 48 + d], [cx + 18 + w, 66 + d], [cx + 6, 68 + d], [cx - 6, 68 + d], [cx - 18 + w, 66 + d], [cx - 14, 48 + d]], 2) }
    for (const k of [-1, 1]) boot(cx + k * 5, k * s > 0 ? 3 : 0, k > 0 ? 0.8 : 1)
    if (back) {
      limbs(); coat([[cx - 11, 28 + d], [cx + 11, 28 + d], [cx + 12, 44 + d], [cx + 18 - w, 64 + d], [cx + 11 - w, 68 + d], [cx + 2 - w, 66 + d], [cx - 6 - w, 69 + d], [cx - 18 - w, 65 + d], [cx - 12, 44 + d]], 0)
      for (let y = 46; y < 66; y++) p.rect(cx, y + d, 1, 1, lit(COAT, 0.55))
      before(p, q => q.poly([[cx - 13, 30 + d], [cx - 7, 26 + d], [cx + 7, 26 + d], [cx + 13, 30 + d], [cx + 11, 34 + d], [cx, 37 + d], [cx - 11, 34 + d]], (a, b) => (b > 32 + d - Math.abs(a - cx) * 0.2 ? BRASS : lit(FUR, 0.85))))
      garland(p, [[cx - 7, 25 + d], [cx, 29 + d], [cx + 7, 25 + d]], 0)
      moonstaff(p, [X(9), 60 + d], [X(-19), 19 + d])
      before(p, q => { q.poly([[cx - 8, 7 + d], [cx, 4 + d], [cx + 8, 7 + d], [cx + 9, 18 + d], [cx + 5, 25 + d], [cx - 5, 25 + d], [cx - 9, 18 + d]], a => (a > cx + 3 ? lit(BRUN, 0.75) : BRUN)); tousled(q, cx, 6 + d, [[-3, 1, -8, -3], [2, 0, 5, -4], [6, 3, 13, 2], [7, 10, 13, 12], [-7, 9, -13, 10], [-6, 15, -11, 20], [6, 15, 10, 20], [-2, 16, -3, 23], [3, 15, 3, 22]], w); for (const [u, v] of [[-5, 8], [0, 6], [-2, 13]]) q.line(cx + u, v + d + 2, cx + u - 1, v + d + 7, lit(BRUN, 1.25)) })
      return
    }
    before(p, q => {
      q.poly([[cx - 8, 28 + d], [cx + 8, 28 + d], [cx + 7, 42 + d], [cx - 7, 42 + d]], folds(CLARET, cx, 20)); q.poly([[cx - 8, 44 + d], [cx + 8, 44 + d], [cx + 11, 62 + d], [cx - 11, 62 + d]], folds(CLARET, cx, 40, s))
      q.poly([[cx - 4, 45 + d], [cx + 4, 45 + d], [cx + 5, 64 + d], [cx, 66 + d], [cx - 5, 64 + d]], a => (a > cx + 1 ? lit(BRUN, 0.7) : lit(BRUN, 0.9))); for (const y of [49, 55, 61]) { q.rect(cx - 4, y + d, 9, 1, BRASS); q.rect(cx - 1, y + 1 + d, 3, 1, BRASS) }
      q.rect(cx - 8, 41 + d, 16, 4, hex('#8ea6bc')); q.rect(cx - 8, 42 + d, 16, 1, hex('#c4d6e2')); q.rect(cx - 2, 41 + d, 4, 4, hex('#dfe9f0'))
    })
    for (const k of [-1, 1]) before(p, q => q.poly([[cx + k * 5, 28 + d], [cx + k * 12, 30 + d], [cx + k * 12, 46 + d], [cx + k * 17 + w, 65 + d], [cx + k * 11 + w, 68 + d], [cx + k * 8, 46 + d]], a => (Math.abs(a + 0.5 - cx) < 9 ? lit(COAT, 1.35) : k > 0 ? lit(COAT, 0.8) : COAT)))
    limbs()
    for (const k of [-1, 1]) before(p, q => q.poly([[cx + k * 3, 27 + d], [cx + k * 9, 27 + d], [cx + k * 14, 31 + d], [cx + k * 12, 35 + d], [cx + k * 4, 31 + d]], (a, b) => (b > 31 + d + (Math.abs(a - cx) - 4) * 0.2 ? BRASS : lit(FUR, k > 0 ? 0.72 : 0.95))))
    before(p, q => q.poly([[cx - 4, 24 + d], [cx + 4, 24 + d], [cx + 5, 28 + d], [cx, 31 + d], [cx - 5, 28 + d]], a => (a > cx + 1 ? lit(WHITE, 0.8) : WHITE)))
    for (const k of [-1, 1]) garland(p, [[cx + k * 5, 27 + d], [cx + k * 8, 34 + d], [cx + k * 7, 46 + d], [cx + k * 9, 57 + d + (k > 0 ? 4 : 0)]], w)
    before(p, q => { face(q, cx, 8 + d, JODAH); q.set(cx - 3, 21 + d, JODAH.lips); q.set(cx + 2, 21 + d, JODAH.lips) })
    before(p, q => { q.poly([[cx - 9, 18 + d], [cx - 9, 8 + d], [cx - 4, 4 + d], [cx + 4, 4 + d], [cx + 9, 8 + d], [cx + 9, 18 + d], [cx + 7, 18 + d], [cx + 7, 11 + d], [cx, 9 + d], [cx - 5, 10 + d], [cx - 7, 18 + d]], a => (a > cx + 3 ? lit(BRUN, 0.75) : BRUN)); tousled(q, cx, 6 + d, [[-3, 1, -7, -4], [2, 0, 6, -4], [6, 3, 13, 1], [7, 9, 13, 11], [-7, 7, -14, 8], [-8, 11, -11, 17], [8, 11, 11, 17], [-3, 2, -5, 6], [2, 2, 5, 7]], w); q.line(cx - 6, 7 + d, cx - 1, 5 + d, lit(BRUN, 1.3)) })
  } },

  /** As many heads as you can pay for, and today that is five: a brick-red dragon with pale spines and rose-colored wings, one head roaring at the sky, two looking for somebody to bite, one looking at you, and one that is busy pouring fire on the ground. */
  shivanDevastator: { w: 164, h: 122, body: 46, flies: true, glow: 0.08, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', foot = 119, s = legs(step), d = sink(step), up = [2, 8, 3, -6][step % 4], sway = (i: number) => Math.round(Math.sin(step * 1.57 + i * 1.9) * 2), gape = (i: number) => [1, 4, 2, 0][(step + i) % 4]
    const leg = (at: Pt[], r: number, t: number, e: number) => before(p, q => { const [x, y] = at[at.length - 1]; for (const u of [-5, 0, 5]) thorn(q, [x + e * 2 + u, y], [x + e * 3 + u * 1.4, y + 5], 3.4, SOOT); tube(q, at, [r, r * 0.8, r * 0.55], round(lit(RUST, t))); q.ellipse(x + e * 2, y, r * 0.85, 3.4, ball(lit(RUST, t), x + e * 2, y, r, 4)); const [a, b] = at[1]; thorn(q, [a - e * 3, b], [a - e * 10, b - 4], 4, lit(SPINE, t)) })
    const tail = (at: Pt[], k: number) => neck(p, at, [10, 7, 4.5, 2.6, 0.8], k)
    if (side) {
      const cx = 74, at = (i: number, ...pts: Pt[]): Pt[] => pts.map(([u, v], j) => [cx + u + (j > 1 ? sway(i + 1) * 0.5 : 0), v + (j > 1 ? sway(i) : d)])
      before(p, q => wing(q, cx + 2, 62 + d, -1, 46, up + 14, 0.7))
      tail([[cx - 14, 86 + d], [cx - 34, 98], [cx - 52, 96 + sway(0)], [cx - 64, 84 + sway(0)], [cx - 58, 74 + sway(0)]], 1)
      leg([[cx - 12, 88 + d], [cx - 8 - s * 3, 100], [cx - 12 - s * 5, foot - 5 - (s < 0 ? 3 : 0)]], 9, 0.66, 1); leg([[cx + 16, 82 + d], [cx + 24 + s * 3, 96], [cx + 20 + s * 5, foot - 5 - (s > 0 ? 3 : 0)]], 8, 0.66, 1)
      const B = at(0, [10, 66], [4, 44], [16, 30], [28, 20]), C = at(2, [16, 70], [30, 52], [42, 46], [53, 47]), D = at(3, [18, 78], [36, 68], [49, 72], [54, 83]), A = at(1, [6, 72], [-4, 52], [6, 36], [19, 40], [22, 54])
      neck(p, B, [11, 8, 6.5, 5.5], 1, 0.86); drake(p, B[3], 48, 1, 0.9, gape(0) + 3, 0.9)
      neck(p, C, [11, 8, 6.5, 5.5], 1, 0.93); drake(p, C[3], 8, 1, 0.9, gape(1) + 2, 0.95)
      before(p, q => { q.ellipse(cx - 8, 84 + d, 20, 15, ball(RUST, cx - 8, 84 + d, 20, 15)); q.ellipse(cx + 8, 76 + d, 17, 17, ball(RUST, cx + 8, 76 + d, 17, 17)); for (let i = 0; i < 6; i++) q.line(cx + 2 + i * 4, 92 - i * 2 + d, cx + 10 + i * 3, 90 - i * 4 + d, i % 2 ? BLUSH : FLUSH, 2) })
      neck(p, D, [11, 8, 6.5, 5.5], 1); drake(p, D[3], -62, 1, 0.9, gape(3) * 0.5)
      leg([[cx - 16, 88 + d], [cx - 20 + s * 3, 101], [cx - 24 + s * 5, foot - 5 - (s > 0 ? 3 : 0)]], 11, 1, 1)
      leg([[cx + 6, 84 + d], [cx + 4 - s * 3, 99], [cx + 2 - s * 5, foot - 5 - (s < 0 ? 3 : 0)]], 9, 1, 1)
      before(p, q => wing(q, cx - 8, 68 + d, -1, 56, up))
      neck(p, A, [12, 10, 8, 7, 6], 1); const [x, y] = A[4]; pour(p, x + 4, y + 17, foot - 1, -1, step); drake(p, A[4], -84, 1, 1, 4); return
    }
    const cx = 82, e = back ? -1 : 1, at = (i: number, ...pts: Pt[]): Pt[] => pts.map(([u, v], j) => [cx + e * u + (j > 1 ? sway(i + 1) * 0.5 : 0), v + (j > 1 ? sway(i) : d)])
    const A = at(1, [-8, 72], [-24, 56], [-36, 52], [-43, 62]), B = at(0, [-4, 62], [-15, 42], [-12, 28], [-2, 19]), C = at(2, [8, 64], [18, 46], [30, 40], [40, 43]), D = at(3, [12, 74], [28, 66], [40, 69], [46, 80]), E = at(4, [0, 72], [3, 56], [1, 46])
    const fire = () => { const [x, y] = A[3]; pour(p, x - e * 3, y + 17, foot - 1, -e, step); drake(p, A[3], -80, -e, 1, 4) }
    const wings = () => { for (const k of [-1, 1]) before(p, q => wing(q, cx + k * 9, (back ? 58 : 66) + d, k, back ? 52 : 62, up + (back ? 6 : 0), k > 0 ? 0.88 : 1)) }
    const heads = () => { neck(p, B, [11, 8, 6.5, 5.5], e, 0.9); drake(p, B[3], 50, e, 0.9, gape(0) + 3, 0.92); neck(p, C, [11, 8, 6.5, 5.5], e, 0.95); drake(p, C[3], 10, e, 0.95, gape(1) + 2); neck(p, D, [10, 8, 6.5, 5.5], e); drake(p, D[3], -58, e, 0.95, gape(3) * 0.5); neck(p, A, [11, 9, 7, 6], -e); fire() }
    if (back) heads()
    else { wings(); tail([[cx + 8, 92 + d], [cx + 28, 104], [cx + 46, 104 + sway(0)], [cx + 58, 94 + sway(0)], [cx + 52, 86 + sway(0)]], 1) }
    for (const k of [-1, 1]) leg([[cx + k * 14, 88 + d], [cx + k * 25, 98], [cx + k * 24, foot - 6 - (k * s > 0 ? 0 : 3)]], 10, back ? 1 : 0.72, k)
    before(p, q => { q.ellipse(cx, 82 + d, 21, 22, ball(RUST, cx, 82 + d, 21, 22)); if (!back) { q.ellipse(cx, 86 + d, 12, 17, (_, y) => ((y - d) % 4 === 0 ? RUST : BLUSH)) } })
    if (back) {
      wings(); neck(p, E, [12, 10, 8.5], 0, 1, false)
      before(p, q => { const [x, y] = E[2]; for (const k of [-1, 1]) tube(q, [[x + k * 4, y - 4], [x + k * 10, y - 12], [x + k * 9, y - 21]], [3, 2.2, 0.7], round(hex('#7a6670'))); q.ellipse(x, y, 8, 8, ball(RUST, x, y, 8, 8)); for (const k of [-1, 0, 1]) thorn(q, [x + k * 4, y + 3], [x + k * 6, y - 5], 4, SPINE) })
      for (let i = 0; i < 6; i++) before(p, q => q.poly([[cx - 4, 74 + i * 5 + d], [cx, 64 + i * 5 + d], [cx + 4, 74 + i * 5 + d]], i % 2 ? SPINE : lit(SPINE, 0.88)))
      tail([[cx, 94 + d], [cx - 10, 106], [cx - 28, 108 + sway(0) * 0.5], [cx - 46, 102 + sway(0)], [cx - 50, 90 + sway(0)]], 1); return
    }
    for (const k of [-1, 1]) leg([[cx + k * 15, 78 + d], [cx + k * 20, 94], [cx + k * 15, foot - 5 - (k * s > 0 ? 3 : 0)]], 8.6, k < 0 ? 1 : 0.88, k)
    heads()
    // The one in the middle has noticed you.
    neck(p, E, [13, 11, 9], 0)
    before(p, q => {
      const [x, y] = E[2], g = gape(2)
      for (const k of [-1, 1]) { tube(q, [[x + k * 5, y - 5], [x + k * 12, y - 12], [x + k * 11, y - 23]], [3.2, 2.4, 0.7], round(hex('#7a6670'))); for (const v of [-1, 4, 9]) thorn(q, [x + k * 7, y + v], [x + k * 15, y + v - 2], 4, SPINE) }
      q.poly([[x - 7, y + 6], [x + 7, y + 6], [x + 5, y + 18 + g], [x, y + 21 + g], [x - 5, y + 18 + g]], lit(BLUSH, 0.85)); q.poly([[x - 5, y + 8], [x + 5, y + 8], [x + 3, y + 17 + g], [x - 3, y + 17 + g]], hex('#571425')); for (const k of [-1, 1]) thorn(q, [x + k * 4, y + 16 + g], [x + k * 4, y + 11 + g], 2, WHITE)
      q.poly([[x - 9, y - 3], [x - 5, y - 9], [x + 5, y - 9], [x + 9, y - 3], [x + 8, y + 5], [x + 5, y + 8], [x + 5, y + 13], [x + 2, y + 16], [x - 2, y + 16], [x - 5, y + 13], [x - 5, y + 8], [x - 8, y + 5]], (a, b) => { const u = a + 0.5 - x; return Math.abs(u) < 2 && b < y + 12 ? FLUSH : u > 4 ? lit(RUST, 0.78) : u < -5 ? FLUSH : RUST })
      for (const k of [-1, 1]) { q.poly([[x + k * 2, y + 1], [x + k * 8, y - 4], [x + k * 8, y + 2], [x + k * 3, y + 3]], GARNET); q.rect(x + (k < 0 ? -6 : 3), y - 1, 3, 2, hex('#ffe05a')); q.rect(x + k * 4 - 0.5, y - 1, 1, 2, INK); q.set(x + k * 2 - (k > 0 ? 0 : 0), y + 12, INK); thorn(q, [x + k * 4, y + 12], [x + k * 4, y + 17], 2.2, WHITE) }
    })
  } },

  /** The handsomest person in the sky, and the first to say so: blue, with a violet quiff blown over one pointed ear and the widest grin, a dark vest and a great copper belt with a ruby, a hand on his hip, a staff with an iron ball afloat in its ring, and green rags of cloud where his legs would be. */
  haughtyDjinn: { w: 92, h: 88, body: 46, flies: true, glow: 0.06, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', d = sink(step), w = [0, 2, 0, -2][step % 4], v = [0, 1, 2, 1][step % 4], cx = 48, foot = 85
    const rag = (at: Pt[], r: number[], f: number) => before(p, q => tube(q, at, r, (t, a) => lit(a > 0.3 ? hex('#3c7c60') : a < -0.35 ? hex('#183c38') : TEAL, f * (t > 0.85 ? 1.3 : 1))))
    const bracer = (q: Pixels, a: Pt, b: Pt, f: number) => { bar(q, a, b, 9, lit(VEST, f), 7); bar(q, a, [a[0] + (b[0] - a[0]) * 0.22, a[1] + (b[1] - a[1]) * 0.22], 10, lit(COPPER, f)); q.rect((a[0] + b[0]) / 2, (a[1] + b[1]) / 2 - 1, 2, 2, GILT) }
    const arm = (at: Pt[], f: number) => before(p, q => { tube(q, [at[0], at[1]], [5, 3.8], round(lit(AZURE, f))); tube(q, [at[1], at[2]], [3.6, 2.6], round(lit(AZURE, f))); const m = (t: number): Pt => [at[1][0] + (at[2][0] - at[1][0]) * t, at[1][1] + (at[2][1] - at[1][1]) * t]; bracer(q, m(0.2), m(0.85), f); q.ellipse(at[2][0], at[2][1], 3, 3, lit(AZURE, f)); q.line(at[2][0] - 1, at[2][1] - 1, at[2][0] + 1, at[2][1] - 1, lit(DEEP, f)) })
    const quiff = (q: Pixels, x: number, y: number, e: number, all = true) => { for (const [a, b, c, g] of [[-6, 3, -7, -3], [-3, 1, -2, -6], [0, 0, 4, -6], [3, 0, 10, -5], [5, 2, 15, -1], [6, 4, 15, 5], [7, 6, 13, 11], [7, 8, 10, 16]].slice(0, all ? 8 : 6)) thorn(q, [x + e * a, y + b], [x + e * c + (c > 9 ? w * 0.6 : 0), y + g], 6, (a + c + 20) % 3 ? PLUM : hex('#3e2280')); q.line(x - e * 2, y - 1, x + e * 7, y - 2, hex('#b07af0')); q.line(x + e * 5, y + 2, x + e * 10, y + 3, hex('#b07af0')) }
    const ear = (q: Pixels, x: number, y: number, e: number, f = 1) => { thorn(q, [x, y], [x + e * 8, y - 6], 5, lit(AZURE, f)); q.rect(x + e * 1, y + 3, 2, 3, GILT); q.set(x + e, y + 6, RUBY) }
    const grin = (q: Pixels, x: number, y: number, n: number) => { q.rect(x - 1, y - 1, 1, 2, WHITE); q.rect(x + n, y - 1, 1, 2, WHITE); q.rect(x, y, n, 3, WHITE); q.rect(x, y + 2, n, 1, lit(WHITE, 0.82)); q.rect(x, y + 3, n, 1, DEEP); q.rect(x - 1, y - 2, n + 2, 1, DEEP); q.rect(x, y - 1, n, 1, WHITE) }
    const belt = (q: Pixels, l: number, r: number, gem: number | null) => { q.poly([[l, 47 + d], [r, 47 + d], [r + 1, 55 + d], [l - 1, 55 + d]], (a, b) => (b < 48 + d || b > 53 + d ? GILT : (a + b) % 5 === 0 ? COPPER : lit(VEST, 1.2))); if (gem !== null) { q.ellipse(gem, 51 + d, 6, 5, COPPER); q.ellipse(gem, 51 + d, 4, 3.4, GILT); q.ellipse(gem, 51 + d, 2.4, 2.2, RUBY); q.set(gem - 1, 50 + d, WHITE) } }
    const skirt = (x: number, e: number, wide: number) => {
      const torn = (at: Pt[]) => before(p, q => { for (const [a, b] of at) thorn(q, [x + e * a, b - w], [x + e * (a - 4), b + 6 - w * 1.5], 5, hex('#1c443c')) }); torn([[-12, 75], [-19, 78], [-26, 76]])
      rag([[x - e * 2, 58 + d], [x + e * 4, 70], [x + e * 15, 75 + w], [x + e * 24, 70 + w], [x + e * 27, 64 + w]], [5, 5, 3.6, 2.2, 0.8], 0.8)
      rag([[x + e * 2, 58 + d], [x - e * 8, 68], [x - e * 20, 76 - w], [x - e * 31, 72 - w], [x - e * 34, 64 - w], [x - e * 28, 61 - w]], [6, 8, 6, 4, 2.4, 0.8], 0.9)
      before(p, q => { const t: Pt[] = [[x - wide, 53 + d], [x + wide, 53 + d], [x + wide + 4, 64]]; for (let i = 0; i <= 6; i++) { const u = (wide + 4) * (1 - i / 3); t.push([x + u * 0.94 + w * 0.5, foot - Math.abs(i - 3) * 4 - ((i + step) % 2) * 3]); if (i < 6) t.push([x + u * 0.94 - (wide + 4) / 6, 72 - Math.abs(i - 3) * 1.5]) } t.push([x - wide - 4, 64]); q.poly(t, folds(hex('#2f6a58'), x, 50, v, 0.7)) })
    }
    if (side) {
      const x = cx - 4
      ringstaff(p, [x + 14, 82 + d], [x + 21, 23 + d], 1, v)
      before(p, q => tube(q, [[x - 2, 32 + d], [x - 14, 33 + w * 0.5], [x - 24, 42 + w], [x - 32, 38 + w * 1.5], [x - 36, 46 + w * 2]], [3, 3.6, 3, 2.4, 0.8], (_, a) => (a > 0.2 ? hex('#3c7c60') : TEAL)))
      arm([[x + 4, 33 + d], [x + 12, 41 + d], [x + 18, 36 + d]], 0.78); skirt(x, 1, 8)
      before(p, q => { q.poly([[x - 7, 29 + d], [x + 5, 29 + d], [x + 9, 36 + d], [x + 7, 43 + d], [x + 6, 49 + d], [x - 6, 49 + d], [x - 8, 38 + d]], a => (a > x + 6 ? lit(AZURE, 1.15) : a > x + 4 ? COPPER : a < x - 4 ? lit(VEST, 0.75) : VEST)); q.line(x - 5, 42 + d, x + 4, 45 + d, COPPER); belt(q, x - 7, x + 7, x + 6) })
      arm([[x - 2, 34 + d], [x - 12, 42 + d], [x - 1, 50 + d]], 1)
      before(p, q => { q.poly([[x - 9, 31 + d], [x - 3, 28 + d], [x + 4, 31 + d], [x + 1, 36 + d], [x - 7, 36 + d]], (_, b) => (b > 33 + d ? COPPER : VEST)); thorn(q, [x - 6, 31 + d], [x - 12, 27 + d], 4, GILT) })
      before(p, q => { profile(q, x, 10 + d, DJINN); grin(q, x + 3, 23 + d, 3) })
      before(p, q => q.poly([[x - 7, 22 + d], [x - 1, 26 + d], [x + 4, 31 + d], [x - 6, 33 + d]], VEST))
      before(p, q => { q.poly([[x - 6, 15 + d], [x - 4, 9 + d], [x + 6, 9 + d], [x + 6, 12 + d], [x - 1, 13 + d], [x - 3, 18 + d]], hex('#3e2280')); quiff(q, x - 3, 9 + d, 1, false) }); before(p, q => ear(q, x - 1, 19 + d, -1)); return
    }
    const e = back ? -1 : 1, x = cx - (back ? 4 : 0)
    const staffArm = () => { ringstaff(p, [x - e * 9, 84 + d], [x - e * 25, 25 + d], -e, v); arm([[x - e * 9, 34 + d], [x - e * 15, 42 + d], [x - e * 21, 38 + d]], back ? 0.86 : 1) }, hip = () => arm([[x + e * 9, 34 + d], [x + e * 20, 43 + d], [x + e * 9, 51 + d]], back ? 1 : 0.84)
    const scarf = () => before(p, q => tube(q, [[x - e * 6, 31 + d], [x - e * 15, 28 + w * 0.5], [x - e * 24, 46 + w], [x - e * 34, 48 + w * 1.5], [x - e * 40, 57 + w * 2]], [3, 3.4, 3.2, 2.6, 0.8], (_, a) => (a > 0.2 ? hex('#3c7c60') : TEAL)))
    scarf(); if (back) { staffArm(); hip() } skirt(x, e, 9)
    before(p, q => {
      q.poly([[x - 11, 30 + d], [x + 11, 30 + d], [x + 10, 38 + d], [x + 8, 49 + d], [x - 8, 49 + d], [x - 10, 38 + d]], (a, b) => { const u = Math.abs(a + 0.5 - x), y = b - d; return back ? (u < 1 ? COPPER : a > x + 4 ? lit(VEST, 0.75) : VEST) : u < 7 - Math.abs(y - 37) * 0.35 ? (u < 1 || y === 38 || y === 43 ? DEEP : a < x ? lit(AZURE, 1.12) : AZURE) : u < 8.4 - Math.abs(y - 37) * 0.35 ? GILT : a > x ? lit(VEST, 0.8) : VEST })
      belt(q, x - 9, x + 9, back ? null : x + 1)
    })
    if (!back) { staffArm(); hip() }
    before(p, q => { q.poly([[x - 14, 33 + d], [x - 6, 27 + d], [x + 6, 27 + d], [x + 14, 33 + d], [x + 8, 36 + d], [x, 34 + d], [x - 8, 36 + d]], (_, b) => (b > 33 + d ? GILT : b > 31 + d ? COPPER : VEST)); for (const k of [-1, 1]) thorn(q, [x + k * 10, 32 + d], [x + k * 16, 26 + d], 4, GILT); if (!back) { q.ellipse(x, 34 + d, 2.4, 2.4, GILT); q.rect(x - 1, 33 + d, 2, 2, RUBY) } })
    if (back) {
      before(p, q => { for (const k of [-1, 1]) ear(q, x + k * 6, 19 + d, k, 0.9); q.poly([[x - 7, 10 + d], [x + 7, 10 + d], [x + 7, 21 + d], [x + 4, 27 + d], [x - 4, 27 + d], [x - 7, 21 + d]], (_, b) => (b > 20 + d ? AZURE : hex('#3e2280'))); quiff(q, x, 10 + d, -1); for (let i = 0; i < 4; i++) q.line(x - 4 + i * 3, 11 + d, x - 4 + i * 2.5, 19 + d, PLUM) })
      before(p, q => q.poly([[x - 9, 22 + d], [x - 4, 25 + d], [x + 4, 25 + d], [x + 9, 22 + d], [x + 7, 32 + d], [x - 7, 32 + d]], a => (a > x + 2 ? lit(VEST, 0.8) : VEST))); return
    }
    before(p, q => { for (const k of [-1, 1]) q.poly([[x + k * 3, 30 + d], [x + k * 10, 22 + d], [x + k * 9, 31 + d]], k > 0 ? lit(VEST, 0.8) : VEST); ear(q, x - 6, 19 + d, -1); ear(q, x + 6, 19 + d, 1, 0.85) })
    before(p, q => { face(q, x, 10 + d, DJINN); q.rect(x - 2, 24 + d, 4, 1, AZURE); grin(q, x - 2, 23 + d, 5) })
    before(p, q => { q.poly([[x - 8, 17 + d], [x - 7, 9 + d], [x + 7, 9 + d], [x + 8, 13 + d], [x, 13 + d], [x - 6, 14 + d]], hex('#3e2280')); quiff(q, x, 10 + d, 1) })
  } },

  /** An elf who speaks with the ground, and is answered: dusky skin painted all over in blue, a violet hood and collar of leaves, branches growing from his shoulders, orange ears, a long black braid, a crooked pale staff, a sash in the wind and bright leaves going up from his hand; beside him goes a log that has woken, with a green eye. */
  llanowarLoamspeaker: { w: 104, h: 80, body: 50, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', foot = 77, s = legs(step), d = sink(step), w = [0, 2, 0, -2][step % 4]
    const leg = (x: number, l: number, f: number, k = 0) => before(p, q => { tube(q, [[x, 50 + d], [x + (side ? k * s * 2 : 0), 62 - l], [x + (side ? k * s * 4 : 0), foot - 4 - l]], [4.4, 3.6, 2.8], inked(f)); q.poly(((a: number): Pt[] => [[a - 3, foot - 4 - l], [a + 3, foot - 4 - l], [a + (side ? 7 : 4), foot + 1 - l], [a - (side ? 3 : 4), foot + 1 - l]])(x + (side ? k * s * 4 : 0)), lit(hex('#5c4232'), f)) })
    const arm = (at: Pt[], f: number, way: number | null) => before(p, q => { if (way === null) q.ellipse(at[2][0], at[2][1], 2.9, 2.9, lit(UMBER, f)); else hand(q, at[2], way, lit(UMBER, f), 5.5, 2.3); tube(q, [at[0], at[1], at[2]], [4, 3.4, 2.4], inked(f)) })
    const braid = (at: Pt[]) => before(p, q => tube(q, at, [3, 3.2, 2.6, 2, 0.9], (t, a) => (t > 0.86 ? SASH : (t * 30 + a * 1.5 + 9) % 4 < 1.2 ? hex('#4c4460') : hex('#241e30'))))
    const sash = (at: Pt[], f: RGB) => before(p, q => tube(q, at, [2, 3, 3, 2.4, 0.8], (_, a) => (a > 0.2 ? lit(f, 1.25) : a < -0.4 ? lit(f, 0.7) : f)))
    const leaves = (x: number, y: number, e: number, rows: [number, number, number, number][]) => before(p, q => { for (const [a, b, u, v] of rows) { thorn(q, [x + e * a, y + b], [x + e * u, y + v], 7, (a + u) % 2 ? HOOD : lit(HOOD, 1.28)); q.line(x + e * a, y + b, x + e * (a + u) / 2, y + (b + v) / 2, lit(HOOD, 0.7)) } })
    if (side) {
      const x = 58
      braid([[x - 5, 22 + d], [x - 11, 28 + d], [x - 18, 31 + w], [x - 25, 29 + w], [x - 30, 34 + w * 1.5]])
      crook(p, x + 19, 4 + d, foot - 1, -1); arm([[x + 3, 31 + d], [x + 11, 39 + d], [x + 19, 35 + d]], 0.76, null)
      leg(x + 1, s < 0 ? 2 : 0, 0.74, -1)
      sash([[x - 4, 47 + d], [x - 13, 50 + w * 0.5], [x - 21, 58 + w], [x - 29, 56 + w], [x - 36, 62 + w]], MOSS)
      leg(x, s > 0 ? 2 : 0, 1, 1)
      before(p, q => { tube(q, [[x, 28 + d], [x + 1, 36 + d], [x, 46 + d]], [6.5, 6, 5.6], inked()); q.poly([[x + 1, 30 + d], [x + 8, 32 + d], [x + 6, 40 + d]], HOOD); q.poly([[x - 6, 48 + d], [x + 6, 48 + d], [x + 6 + s * 2, 66 + d], [x - 1, 62 + d], [x - 11 - w, 69 + d]], folds(MOSS, x, 44, w)); q.poly([[x - 6, 43 + d], [x + 6, 44 + d], [x + 7, 48 + d], [x - 7, 49 + d]], (_, b) => (b % 3 ? SASH : lit(SASH, 1.3))) })
      sash([[x - 4, 48 + d], [x - 10, 54 + w * 0.5], [x - 19, 51 + w], [x - 26, 47 + w], [x - 33, 51 + w]], SASH)
      arm([[x - 2, 32 + d], [x + 2, 42 + d], [x + 12, 44 + d + w * 0.5]], 1, 20)
      branch(p, x - 3, 29 + d, -1, -w * 0.4); leaves(x, 29 + d, 1, [[-3, -1, -12, 4], [-1, 0, -8, 9], [2, 0, 1, 10], [4, -1, 9, 6]])
      loam(p, 24, foot, view, 1, s, d)
      before(p, q => profile(q, x, 8 + d, ELF))
      before(p, q => { q.poly([[x + 7, 7 + d], [x + 3, 4 + d], [x - 3, 4 + d], [x - 8, 9 + d], [x - 9, 20 + d], [x - 6, 29 + d], [x + 4, 30 + d], [x + 5, 26 + d], [x - 1, 22 + d], [x - 2, 12 + d], [x + 4, 9 + d]], a => (a < x - 5 ? lit(HOOD, 0.74) : a > x - 1 ? lit(HOOD, 1.25) : HOOD)); thorn(q, [x - 3, 18 + d], [x - 10, 9 + d], 5, hex('#e08a50')) }); return
    }
    const e = back ? -1 : 1, x = back ? 42 : 62
    const far = () => arm([[x + e * 8, 31 + d], [x + e * 15, 40 + d], [x + e * 24, 40 + d + w * 0.5]], back ? 1 : 0.84, back ? 160 : 20), near = () => { crook(p, x - e * 20, 4 + d, foot - 1, e); arm([[x - e * 8, 31 + d], [x - e * 14, 40 + d], [x - e * 20, 34 + d]], back ? 0.84 : 1, null) }
    const streams = () => { sash([[x + e * 5, 47 + d], [x + e * 13, 54 + w * 0.5], [x + e * 21, 53 + w], [x + e * 29, 58 + w], [x + e * 35, 54 + w]], SASH); sash([[x + e * 5, 49 + d], [x + e * 11, 60 + w * 0.5], [x + e * 20, 64 + w], [x + e * 27, 69 + w], [x + e * 33, 64 + w]], MOSS) }
    loam(p, x - e * 36, foot, view, e, s, d); if (back) { far(); near() } else streams()
    for (const k of [-1, 1]) branch(p, x + k * 6, 27 + d, k, k * w * 0.4, k > 0 ? 0.85 : 1)
    for (const k of [-1, 1]) leg(x + k * 5, k * s > 0 ? 3 : 0, k > 0 ? 0.84 : 1)
    before(p, q => {
      q.poly([[x - 9, 28 + d], [x + 9, 28 + d], [x + 7, 38 + d], [x + 7, 46 + d], [x - 7, 46 + d], [x - 7, 38 + d]], (a, b) => { const u = Math.abs(a + 0.5 - x), m = Math.floor(b - d + u * 0.8) % 6; return m < 2 && u > 1 ? WOAD : a > x + 3 ? lit(UMBER, 0.78) : UMBER })
      if (!back) { q.poly([[x - 5, 28 + d], [x + 5, 28 + d], [x, 38 + d]], HOOD); q.poly([[x - 6, 46 + d], [x, 38 + d], [x + 6, 46 + d]], lit(HOOD, 1.25)); q.line(x, 40 + d, x, 45 + d, lit(HOOD, 0.7)) }
      q.poly(from(x, e, d)([-7, 46], [7, 46], [12, 66 + w * 0.3], [6, 70], [3, 63], [-1, 69], [-3, 56], [-8, 60]), folds(MOSS, x, 42, w * 0.4)); q.poly([[x - 8, 44 + d], [x + 8, 44 + d], [x + 9, 49 + d], [x - 9, 49 + d]], (_, b) => ((b - d) % 3 ? SASH : lit(SASH, 1.3))); if (!back) q.ellipse(x + 5, 47 + d, 2.6, 2.6, lit(SASH, 1.2))
    })
    if (back) streams(); else { far(); near() }
    for (const k of [-1, 1]) leaves(x, 28 + d, k, [[3, -1, 17, 2], [4, 1, 14, 8], [2, 1, 7, 9]])
    if (back) {
      before(p, q => { for (const k of [-1, 1]) thorn(q, [x + k * 6, 18 + d], [x + k * 13, 11 + d], 5, hex('#c87844')); q.poly([[x - 4, 4 + d], [x + 4, 4 + d], [x + 9, 9 + d], [x + 10, 21 + d], [x + 7, 31 + d], [x - 7, 31 + d], [x - 10, 21 + d], [x - 9, 9 + d]], a => (a < x - 4 ? lit(HOOD, 1.25) : a > x + 4 ? lit(HOOD, 0.72) : HOOD)); for (const y of [13, 20, 26]) for (const k of [-1, 1]) q.line(x, y + 4 + d, x + k * 7, y + d, lit(HOOD, 0.62)) })
      braid([[x + e * 2, 28 + d], [x + e * 5, 35 + d], [x + e * 13, 37 + w], [x + e * 20, 33 + w], [x + e * 27, 36 + w * 1.5]]); return
    }
    braid([[x + 7, 27 + d], [x + 14, 30 + w * 0.5], [x + 21, 28 + w], [x + 28, 24 + w], [x + 33, 28 + w * 1.5]])
    before(p, q => q.poly([[x - 4, 4 + d], [x + 4, 4 + d], [x + 9, 9 + d], [x + 10, 21 + d], [x + 7, 29 + d], [x - 7, 29 + d], [x - 10, 21 + d], [x - 9, 9 + d]], a => (a > x + 4 ? lit(HOOD, 0.74) : HOOD)))
    p.rect(x - 7, 12 + d, 14, 13, hex('#241e30')); before(p, q => q.poly([[x - 3, 22 + d], [x + 3, 22 + d], [x + 5, 31 + d], [x, 35 + d], [x - 5, 31 + d]], a => lit(UMBER, a > x ? 0.68 : 0.82)))
    before(p, q => { face(q, x, 9 + d, ELF); q.line(x - 5, 11 + d, x, 13 + d, WOAD); q.line(x, 13 + d, x + 5, 11 + d, WOAD); q.rect(x - 1, 10 + d, 2, 2, WOAD); for (const k of [-1, 1]) q.poly([[x + k * 3, 9 + d], [x + k * 8, 9 + d], [x + k * 8, 27 + d], [x + k * 6, 20 + d], [x + k * 6, 14 + d]], hex('#241e30')); for (const k of [-1, 1]) q.rect(x + (k < 0 ? -6 : 4), 20 + d, 2, 1, WOAD) })
    before(p, q => { q.poly([[x - 9, 20 + d], [x - 8, 9 + d], [x - 4, 5 + d], [x + 4, 5 + d], [x + 8, 9 + d], [x + 9, 20 + d], [x + 7, 19 + d], [x + 6, 12 + d], [x, 9 + d], [x - 6, 12 + d], [x - 7, 19 + d]], a => (a < x ? lit(HOOD, 1.25) : HOOD)); for (const k of [-1, 1]) thorn(q, [x + k * 8, 16 + d], [x + k * 13, 7 + d], 5, hex('#e08a50')) })
  }, spark(p, view, step) {
    const d = sink(step), side = view === 'side', e = view === 'back' ? -1 : 1, x = side ? 72 : view === 'back' ? 16 : 88, y = (side ? 41 : 37) + d
    for (let i = 0; i < 7; i++) { const t = ((i + step * 0.25) % 7) / 7, a = x + e * (2 + Math.sin(t * 5 + i) * 4 + t * 8), b = y - t * 24, f = i % 3 ? hex('#c8f060') : hex('#f4ffb0'); p.rect(a, b, 2, 1, f); p.set(a + (i % 2 ? 1 : 0), b - 1, f) }
  } },
} satisfies Record<string, Beast>
