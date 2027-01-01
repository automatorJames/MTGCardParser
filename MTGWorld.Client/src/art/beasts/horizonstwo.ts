import { type Fill, hex, lit, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, INK, legs, sink, WHITE } from './tools.ts'

type Pt = [number, number]

/** A straight piece as thick one way as another, which a line is not; it may taper. */
const bar = (p: Pixels, [x0, y0]: Pt, [x1, y1]: Pt, wide: number, f: Fill, end = wide) => {
  const n = Math.hypot(x1 - x0, y1 - y0) || 1, u = -(y1 - y0) / n / 2, v = (x1 - x0) / n / 2
  p.poly([[x0 + u * wide, y0 + v * wide], [x1 + u * end, y1 + v * end], [x1 - u * end, y1 - v * end], [x0 - u * wide, y0 - v * wide]], f)
}
/** A spike. */
const thorn = (q: Pixels, a: Pt, b: Pt, wide: number, f: Fill) => bar(q, a, b, wide, f, 0.6)
/** Something in front of what is painted already, with a dark edge where the two meet to tell them apart. */
const before = (p: Pixels, draw: (q: Pixels) => void, edge?: number) => {
  const q = new Pixels(p.w, p.h), own = new Pixels(p.w, p.h)
  draw(q); own.data.set(q.data); q.outline(edge)
  for (let y = 0; y < q.h; y++) for (let x = 0; x < q.w; x++) if (own.solid(x, y) || (q.solid(x, y) && p.solid(x, y))) { const k = (y * q.w + x) * 4; p.set(x, y, [q.data[k], q.data[k + 1], q.data[k + 2]]) }
}
/** The same the other way round, which is how the back of a thing stands to its front. */
const turned = (p: Pixels, draw: (q: Pixels) => void) => { const q = new Pixels(p.w, p.h); draw(q); p.data.set(q.mirror().data) }
/** A smooth way through some points, as so many more of them. */
const curve = (at: Pt[], n = 8): Pt[] => {
  const out: Pt[] = []
  for (let i = 0; i + 1 < at.length; i++) {
    const a = at[Math.max(0, i - 1)], b = at[i], c = at[i + 1], e = at[Math.min(at.length - 1, i + 2)]
    for (let k = 0; k < n; k++) { const t = k / n, f = (j: 0 | 1) => 0.5 * (2 * b[j] + (c[j] - a[j]) * t + (2 * a[j] - 5 * b[j] + 4 * c[j] - e[j]) * t * t + (3 * b[j] - a[j] - 3 * c[j] + e[j]) * t ** 3); out.push([f(0), f(1)]) }
  }
  return [...out, at[at.length - 1]]
}
/** How far along, how far to the right of the way it runs (-1 to 1), how deep in the shade (-1 to 1), and where. */
type Skin = (t: number, across: number, shade: number, x: number, y: number) => RGB | null
/** Something long and round that bends through some points, so thick at each of a few places along it. */
const tube = (q: Pixels, at: Pt[], thick: number[], f: Skin) => {
  const c = curve(at), n = c.length - 1, r = (t: number) => { const u = t * (thick.length - 1), i = Math.min(thick.length - 2, Math.floor(u)); return thick[i] + (thick[i + 1] - thick[i]) * (u - i) }, m = Math.max(...thick)
  const xs = c.map(a => a[0]), ys = c.map(a => a[1])
  for (let y = Math.floor(Math.min(...ys) - m); y <= Math.max(...ys) + m; y++) for (let x = Math.floor(Math.min(...xs) - m); x <= Math.max(...xs) + m; x++) {
    let best = 1, k = -1
    for (let i = 0; i <= n; i++) { const d = Math.hypot(x + 0.5 - c[i][0], y + 0.5 - c[i][1]) / r(i / n); if (d <= best) { best = d; k = i } }
    if (k < 0) continue
    const a = c[Math.max(0, k - 1)], b = c[Math.min(n, k + 1)], l = Math.hypot(b[0] - a[0], b[1] - a[1]) || 1, w = r(k / n), dx = (x + 0.5 - c[k][0]) / w, dy = (y + 0.5 - c[k][1]) / w
    const s = f(k / n, (dy * (b[0] - a[0]) - dx * (b[1] - a[1])) / l, dx * 0.55 + dy * 0.8, x, y); if (s) q.set(x, y, s)
  }
}
/** Three tones of one color for something round and long. */
const round = (f: RGB, hi = 1.22, lo = 0.7): Skin => { const a = lit(f, hi), b = lit(f, lo); return (_, __, s) => (s < -0.4 ? a : s > 0.4 ? b : f) }

// The monkey: silver fur, a coal-black face, and other people's things.
const FUR = hex('#e9e6e4'), FURLO = hex('#b3adbb'), COALS = hex('#3b3440'), GILT = hex('#e8b53a'), GILTHI = hex('#ffe694'), SILK = hex('#c92f2b'), VASE = hex('#2f63a8')
const fur: Skin = (_, __, s) => (s < 0 ? hex('#fdfbf6') : s > 0.5 ? FURLO : FUR)
/** The bottle: blue enamel with gold on it, and a pink crystal for a stopper. */
const bottle = (p: Pixels, x: number, y: number) => before(p, q => {
  q.poly([[x - 2, y - 9], [x, y - 12], [x + 2, y - 12], [x + 4, y - 9], [x + 2, y - 6], [x, y - 6]], (u, v) => (u + v < x + y - 9 ? hex('#ffe3f2') : hex('#f08cc0')))
  q.rect(x - 1, y - 6, 4, 2, GILT); q.ellipse(x + 1, y, 5, 4.6, ball(VASE, x + 1, y, 5, 4.6)); q.rect(x - 3, y, 9, 1, GILT); q.set(x - 1, y - 2, GILTHI); q.set(x + 3, y - 2, GILT); q.set(x + 1, y + 2, GILTHI); q.rect(x - 1, y + 4, 4, 1, GILT)
})
/** The fan, wide open: red silk with flowers on it, and gold along the rim. */
const fan = (p: Pixels, x: number, y: number, r: number, a0: number, a1: number) => before(p, q => {
  for (let v = Math.floor(y - r); v <= y + r; v++) for (let u = Math.floor(x - r); u <= x + r; u++) {
    const d = Math.hypot(u + 0.5 - x, v + 0.5 - y), a = Math.atan2(y - v - 0.5, u + 0.5 - x); if (d > r || a < a0 || a > a1) continue
    const fold = Math.floor((a - a0) * 7) % 2, bloom = (Math.floor(u / 2) * 7 + Math.floor(v / 2) * 11) % 13
    q.set(u, v, d > r - 1.3 ? GILT : d < r * 0.42 ? (fold ? hex('#5a2a22') : GILT) : d > r * 0.55 && d < r * 0.86 && bloom === 0 ? hex('#ffd0d8') : d > r * 0.5 && bloom === 5 ? hex('#5fa35a') : fold ? SILK : lit(SILK, 0.74))
  }
})
const specs = (p: Pixels, x: number, y: number) => { p.rect(x, y, 5, 5, GILT); p.rect(x + 1, y + 1, 3, 3, hex('#fff6cf')); p.rect(x + 2, y + 2, 2, 2, INK); p.set(x + 1, y + 1, WHITE) }
/** A string of pearls that hangs in a loop from a place. */
const pearls = (p: Pixels, x: number, y: number, sway: number) => before(p, q => { for (let i = 0; i < 12; i++) { const a = (i / 12) * Math.PI * 2, u = x + Math.sin(a) * 4.4 + sway * (1 - Math.cos(a)) * 0.8, v = y + 6 - Math.cos(a) * 6; q.rect(u, v, 2, 2, i % 2 ? hex('#fff0d0') : hex('#e0a56c')) } })

// Grief: blue skin under black splinters, with a cold light inside.
const SORROW = hex('#4a63b4'), SHARD = hex('#1b1c33'), MOON = hex('#a9d4ff')
/** Skin that has cracked like old bark. */
const bark = (f: number, lo = 0.62): Skin => (_, __, s, x, y) => { const c = Math.sin(x * 0.9 + y * 0.35) + Math.sin(y * 0.8 - x * 0.45); return c > 1.5 ? SHARD : lit(s < -0.35 ? hex('#7891d8') : s > 0.35 ? lit(SORROW, lo) : SORROW, f) }
/** A splinter of it, black with one blue edge. */
const splinter = (p: Pixels, a: Pt, b: Pt, wide = 3) => { thorn(p, a, b, wide, SHARD); if (wide > 2) p.line(a[0], a[1], a[0] + (b[0] - a[0]) * 0.6, a[1] + (b[1] - a[1]) * 0.6, hex('#5570c4')) }
/** A hand of long claws, spread from the wrist about an angle. */
const talons = (p: Pixels, [x, y]: Pt, a: number, long: number, f: RGB, n = 4, wide = 2.2, spread = 0.52) => { for (let i = 0; i < n; i++) { const b = a + (i - (n - 1) / 2) * spread; thorn(p, [x, y], [x + Math.cos(b) * long, y + Math.sin(b) * long], wide, f) } }

// Solitude: a storm of light with plum-dark fingers and a face like a burning crown.
const CREAM = hex('#fff2c2'), BUTTER = hex('#ffdc74'), PEACH = hex('#f2a765'), MAUVE = hex('#a8719f'), RUSSET = hex('#8f3a24'), AMBER = hex('#dd7f2c'), PLUM = hex('#71263c'), SHADE = hex('#4a2a22')
/** Light that streams down through cloud: palest along its middle, warm toward the edges and the ground. */
const storm = (step: number, cx: number, top: number, low: number, wide: (v: number) => number): Fill => (x, y) => {
  const v = (y - top) / (low - top), t = Math.abs(x - cx - Math.sin(v * 5 + step * 1.57) * 2) / wide(v) + Math.sin(x * 0.5 + Math.sin(y * 0.16 + step * 1.57) * 1.6) * 0.17 + Math.max(0, v - 0.62) * 1.1
  return t < 0.5 ? CREAM : t < 0.82 ? BUTTER : t < 1.08 ? PEACH : v < 0.4 ? hex('#dd93a0') : hex('#c9713f')
}
/** Lightning: a white thread that jumps about a little from step to step. */
const bolt = (p: Pixels, at: Pt[], step: number, seed: number) => { const c = at.map(([x, y], i): Pt => [x + (i % (at.length - 1) ? Math.sin(seed + i * 2.3 + step * 2.2) * 1.8 : 0), y + Math.cos(seed + i * 3.1 + step * 1.9) * 1.3]); for (let i = 0; i + 1 < c.length; i++) { p.line(c[i][0], c[i][1] + 1, c[i + 1][0], c[i + 1][1] + 1, hex('#ffd9ef')); p.line(c[i][0], c[i][1], c[i + 1][0], c[i + 1][1], WHITE) } }

// The general: black fur with a green gleam, and a tail bigger than the rest of it.
const PELT = hex('#37493f'), PELTHI = hex('#6d9679'), PELTLO = hex('#1d2726'), GLEAM = hex('#dcefd8'), TUSK = hex('#eadfbd'), HAZEL = hex('#a8683a')
const pelt: Skin = (t, a, s, x, y) => { const k = (x * 3 + y * 5) % 11 === 0; return s < -0.45 ? (k ? PELT : PELTHI) : s > 0.35 ? PELTLO : k ? lit(PELT, t + a > 1 ? 0.8 : 1.25) : PELT }
/** The great tail: dark at its edges, a pale gleam all down it, and tufts that stand off along the way. */
const brush = (p: Pixels, at: Pt[], thick: number[], light: number) => before(p, q => {
  const c = curve(at), n = c.length - 1
  for (let i = 2; i < n; i += 2) { const a = c[i - 1], b = c[i + 1], l = Math.hypot(b[0] - a[0], b[1] - a[1]) || 1, u = (b[0] - a[0]) / l, v = (b[1] - a[1]) / l, k = (i / n) * (thick.length - 1), j = Math.min(thick.length - 2, Math.floor(k)), r = thick[j] + (thick[j + 1] - thick[j]) * (k - j); for (const d of [-1, 1]) thorn(q, [c[i][0] - v * d * r * 0.6, c[i][1] + u * d * r * 0.6], [c[i][0] - v * d * (r + 2.5) + u * 5, c[i][1] + u * d * (r + 2.5) + v * 5], 5, d === light ? PELT : PELTLO) }
  tube(q, at, thick, (t, a) => { const u = a * light, w = Math.sin(t * 40 + a * 9) * 0.1; return u + w > 0.72 ? PELT : u + w > 0.52 ? PELTHI : u + w > 0.24 && t > 0.2 ? GLEAM : u + w > 0.06 ? PELTHI : u + w > -0.4 ? PELT : PELTLO })
})
const claws = (p: Pixels, x: number, y: number, a: number, long = 4) => talons(p, [x, y], a, long, hex('#141a1c'), 4, 1.9, 0.4)
/** One of the troops: small, brown and keen. */
const trooper = (p: Pixels, x: number, y: number, k: number, hop: number) => before(p, q => {
  const v = y - hop; tube(q, [[x - 3 * k, v - 2], [x - 7 * k, v - 3], [x - 7 * k, v - 9], [x - 9 * k, v - 11]], [1.5, 2.6, 2.8, 1.4], round(hex('#c98a52'))); q.ellipse(x, v - 3, 4, 3, ball(HAZEL, x, v - 3, 4, 3)); q.ellipse(x + 3.5 * k, v - 6.5, 3, 2.7, ball(HAZEL, x + 3.5 * k, v - 6.5, 3, 3)); q.rect(x + 2.5 * k, v - 10, 1, 2, HAZEL); q.rect(x + 4.5 * k, v - 7, 1, 1, INK); q.rect(x - 3, v - 1, 2, 2, lit(HAZEL, 0.6)); q.rect(x + 2, v - 1, 2, 2, lit(HAZEL, 0.6))
})

// The dragon of the grotto: gray scales, a blue belly with torn edges, and teal fins.
const SCALE = hex('#8e7f7b'), SCALEHI = hex('#c0b0a4'), SCALELO = hex('#564b55'), DEEP = hex('#232a5c'), TEAL = hex('#1f8782'), TEALHI = hex('#4cc4ac'), ROYAL = hex('#3558cf'), FOAM = hex('#eaf8fb'), SEA = hex('#2f8fb0')
const scales = (belly: number, half: number): Skin => (t, a, s, x, y) => {
  const z = Math.abs(((t * 15) % 1) - 0.5) * 0.42
  if (Math.abs(a - belly) < half + z - 0.1) return Math.abs(a - belly) < half * 0.45 ? hex('#6d8cf0') : ROYAL
  const k = (x + (y % 6 < 3 ? 0 : 3)) % 6 === 0 && y % 3 === 0; return s < -0.35 ? (k ? SCALE : SCALEHI) : s > 0.4 ? (k ? SCALE : SCALELO) : k ? SCALELO : SCALE
}
/** A wing with a torn hem: night blue by the arm, then teal, then royal blue to the ragged edge. */
const sail = (p: Pixels, at: Pt, wrist: Pt, ends: Pt[], root: Pt, f = 1) => before(p, q => {
  const hem: Pt[] = [], all = [...ends, root]
  all.forEach((e, i) => { hem.push(e); const n = all[i + 1]; if (!n) return; const m = Math.max(3, Math.round(Math.hypot(n[0] - e[0], n[1] - e[1]) / 4)); for (let j = 1; j < m; j++) { const t = j / m, sag = Math.sin(t * Math.PI) * 0.14, x = e[0] + (n[0] - e[0]) * t, y = e[1] + (n[1] - e[1]) * t, d = sag + (j % 2 ? 0.1 : -0.03); hem.push([x + (wrist[0] - x) * d, y + (wrist[1] - y) * d]) } })
  const ring = (k: number): Pt[] => [at, wrist, ...hem.map(([x, y]): Pt => [wrist[0] + (x - wrist[0]) * k, wrist[1] + (y - wrist[1]) * k])]
  q.poly(ring(1), lit(ROYAL, f)); q.poly(ring(0.84), lit(TEALHI, f * 0.84)); q.poly(ring(0.76), lit(TEAL, f)); q.poly(ring(0.5), lit(hex('#235a80'), f)); q.poly(ring(0.34), lit(DEEP, f))
  for (const e of ends) bar(q, wrist, e, 2.4, lit(SCALELO, f), 1)
  tube(q, [at, [(at[0] * 0.55 + wrist[0] * 0.45), (at[1] * 0.55 + wrist[1] * 0.45) - 2], wrist], [4.4, 3.2, 2.4], (_, __, s) => lit(s < -0.2 ? SCALEHI : s > 0.4 ? SCALELO : SCALE, f))
  thorn(q, wrist, [wrist[0] + Math.sign(wrist[0] - at[0]) * 3, wrist[1] - 6], 3, lit(SCALEHI, f))
})
/** Its head in profile, chin up, with a crest of fins behind: looking right. */
const regent = (p: Pixels, x: number, y: number, jaw: number) => {
  before(p, q => {
    const rays: Pt[] = [[3, -19], [-7, -17], [-15, -12], [-19, -4], [-16, 5]], rim: Pt[] = [[x + 2, y - 5]]
    rays.forEach(([a, b], i) => { rim.push([x + a, y + b]); const n = rays[i + 1]; if (n) rim.push([x + (a + n[0]) * 0.33, y + (b + n[1]) * 0.33]) }); rim.push([x - 3, y + 5])
    q.poly(rim, TEAL); for (const [a, b] of rays) q.line(x - 2, y - 1, x + a * 0.92, y + b * 0.92, TEALHI, 2)
  })
  before(p, q => {
    thorn(q, [x + 6, y + 4 + jaw], [x + 5, y + 12 + jaw], 4, TEAL)
    q.poly([[x - 2, y + 1], [x + 7, y + 1 + jaw], [x + 14, y + jaw], [x + 13, y + 4 + jaw], [x + 4, y + 7 + jaw], [x - 4, y + 7]], (_, v) => (v > y + 3 + jaw ? hex('#dcd2c4') : SCALEHI)); q.poly([[x + 3, y + 2], [x + 14, y - 2], [x + 14, y + 1 + jaw], [x + 5, y + 3 + jaw]], hex('#b03a3c'))
    q.poly([[x - 6, y + 4], [x - 6, y - 3], [x - 1, y - 7], [x + 5, y - 7], [x + 9, y - 5], [x + 15, y - 5], [x + 17, y - 3], [x + 16, y], [x + 8, y + 1], [x + 3, y + 3]], (u, v) => (v < y - 4 ? SCALEHI : (u + v * 2) % 5 === 0 ? SCALELO : SCALE))
    for (const u of [8, 11, 14]) q.rect(x + u, y, 1, 2, WHITE); q.set(x + 15, y - 4, INK)
  })
  p.rect(x + 3, y - 4, 4, 1, INK); p.rect(x + 4, y - 3, 3, 2, hex('#ffd86a')); p.rect(x + 5, y - 3, 1, 2, INK)
}
/** The water it has brought with it: first all of it, and then what laps in front of whoever stands there. */
const pool = (p: Pixels, cx: number, foot: number, r: number, step: number, front = false) => {
  const wave = (x: number, y: number) => { const w = Math.sin(x * 0.3 + y * 1.4 + step * 1.57); return w > 0.86 ? hex('#8fd6e0') : y > foot - 2 ? hex('#226a8c') : SEA }
  if (!front) { before(p, q => q.ellipse(cx, foot - 5, r, 6, wave)); return }
  const was = new Pixels(p.w, p.h); was.data.set(p.data)
  for (let x = Math.ceil(cx - r); x < cx + r; x++) {
    const u = (x + 0.5 - cx) / r, low = foot - 5 + 6 * Math.sqrt(Math.max(0, 1 - u * u)), top = foot - 6 + Math.round(Math.sin(x * 0.55 + step * 1.57)), wet = was.solid(x, top - 4), lap = wet ? 2 + ((x * 7 + step * 3) % 5 === 0 ? 2 : 0) : 0
    for (let y = top - (lap > 2 ? 2 : 0); y < low; y++) p.set(x, y, y < top + 1 && wet ? FOAM : y < top + 2 && wet ? hex('#b6e6ee') : wave(x, y))
  }
  for (let x = 0; x < p.w; x++) { const u = (x + 0.5 - cx) / r, low = foot - 5 + 6 * Math.sqrt(Math.max(0, 1 - u * u)); for (let y = Math.ceil(low); y < p.h; y++) p.set(x, y, INK, 0) }
}
const gull = (p: Pixels, x: number, y: number, up: boolean) => { const k = up ? -2 : 1; p.rect(x - 1, y, 3, 1, WHITE); p.line(x - 2, y, x - 4, y + k, WHITE); p.line(x + 2, y, x + 4, y + k, hex('#dfe6ee')) }

/** Modern Horizons 2. */
export const HORIZONSTWO = {
  /** A small white monkey with a black face and somebody's gold spectacles: it admires a blue bottle with a pink stopper, with a red silk fan stuck on its back and pearls trailing from its other hand. */
  ragavan: { w: 60, h: 54, body: 35, paint(p, view, step) {
    const foot = 52, s = legs(step), d = sink(step), w = [0, 1, 0, -1][step % 4]
    const hind = (x: number, k: number, lift: number, f = 1) => { before(p, q => tube(q, [[x, 39 + d], [x + k * 5, 43 - lift], [x + k * 2, foot - 2 - lift]], [4, 3.4, 2], (t, a, e, u, v) => lit(fur(t, a, e, u, v)!, f))); before(p, q => { q.ellipse(x + k * 4, foot - 1 - lift, 4.4, 2, lit(COALS, f)); q.rect(x + k * 6, foot - 2 - lift, 2, 1, lit(COALS, 1.3)) }) }
    const hand = (x: number, y: number) => before(p, q => { q.ellipse(x, y, 2.6, 2.4, COALS); q.rect(x - 1, y - 1, 2, 1, lit(COALS, 1.35)) })
    if (view === 'side') {
      before(p, q => tube(q, [[22, 41 + d], [13, 41 + d], [7, 33 + w], [10, 24 + w], [5, 18 + w], [3.5, 23 + w]], [2.6, 2.2, 2, 1.9, 1.7, 1.3], fur))
      fan(p, 21, 31 + d, 17, 1.25, 2.95)
      hind(26 - s * 3, 1, s < 0 ? 2 : 0, 0.8)
      before(p, q => tube(q, [[34, 27 + d], [41, 31 + d], [43, 36 + d - w]], [3, 2.4, 2], (t, a, e, u, v) => lit(fur(t, a, e, u, v)!, 0.8))); pearls(p, 44, 37 + d - w, -w); hand(44, 37 + d - w)
      before(p, q => tube(q, [[24, 39 + d], [26, 32 + d], [31, 26 + d]], [8, 8, 6], fur))
      hind(24 + s * 3, 1, s > 0 ? 2 : 0)
      before(p, q => { q.ellipse(33, 16 + d, 10, 9.5, ball(FUR, 33, 16 + d, 10, 9.5)); for (const [a, b, c, e] of [[27, 20, 22, 25], [25, 16, 20, 19], [28, 23, 26, 29], [31, 9, 26, 5]]) thorn(q, [a, b + d], [c, e + d], 5, FUR) })
      before(p, q => { q.poly([[36, 11 + d], [42, 11 + d], [43, 16 + d], [47, 18 + d], [47, 21 + d], [43, 24 + d], [37, 22 + d], [35, 17 + d]], (_, y) => (y < 14 + d ? lit(COALS, 1.2) : COALS)) }); p.rect(44, 21 + d, 3, 1, hex('#a07f86')); p.set(46, 18 + d, INK)
      before(p, q => q.ellipse(30, 17 + d, 2.3, 2.8, lit(COALS, 1.5))); p.rect(32, 13 + d, 8, 1, GILT); specs(p, 39, 11 + d)
      before(p, q => tube(q, [[30, 29 + d], [37, 35 + d], [47, 31 + d + w]], [3.4, 2.8, 2.2], fur)); bottle(p, 50, 25 + d + w); hand(49, 30 + d + w); return
    }
    const back = view === 'back'
    const both = (p: Pixels) => {
      const hind = (x: number, k: number, lift: number) => { before(p, q => tube(q, [[x, 39 + d], [x + k * 5, 42 - lift], [x + k * 3, foot - 2 - lift]], [4, 3.6, 2.2], fur)); before(p, q => { q.ellipse(x + k * 4.5, foot - 1 - lift, 4.6, 2, COALS); q.rect(x + k * 4 - 2, foot - 2 - lift, 3, 1, lit(COALS, 1.35)) }) }
      const hand = (x: number, y: number) => before(p, q => { q.ellipse(x, y, 2.6, 2.4, COALS); q.rect(x - 1, y - 1, 2, 1, lit(COALS, 1.35)) })
      const tail = () => before(p, q => tube(q, [[32, 42 + d], [42, 45 + d], [51, 40 + w], [50, 31 + w], [55, 26 + w], [56, 31 + w]], [2.6, 2.3, 2.1, 1.9, 1.7, 1.3], fur))
      const head = () => {
        before(p, q => { q.ellipse(19.5, 17 + d, 2.4, 3, lit(COALS, 1.5)); q.ellipse(40.5, 17 + d, 2.4, 3, lit(COALS, 1.2)) })
        before(p, q => { q.ellipse(30, 16 + d, 10.5, 9.5, ball(FUR, 30, 16 + d, 10.5, 9.5)); for (const [a, b, c, e] of [[22, 20, 18, 25], [38, 20, 42, 25], [25, 23, 23, 27], [35, 23, 37, 27], [30, 9, 33, 4]]) thorn(q, [a, b + d], [c, e + d], 5, FUR) })
      }
      const arms = () => {
        before(p, q => tube(q, [[24, 29 + d], [16, 34 + d], [12, 28 + d + w]], [3.4, 2.8, 2.2], fur)); bottle(p, 10, 22 + d + w); hand(11, 27 + d + w)
        before(p, q => tube(q, [[36, 29 + d], [43, 33 + d], [44, 38 + d - w]], [3.4, 2.8, 2.2], fur)); pearls(p, 45, 38 + d - w, w); hand(45, 39 + d - w)
      }
      if (!back) { tail(); fan(p, 36, 29 + d, 19, 0.15, 1.5) }
      hind(27, -1, s > 0 ? 2 : 0); hind(33, 1, s < 0 ? 2 : 0)
      if (back) arms()
      before(p, q => tube(q, [[30, 39 + d], [30, 33 + d], [30, 27 + d]], [8.5, 8, 6.5], fur))
      if (back) { tail(); head(); fan(p, 32, 37 + d, 18, 0.55, 2.3); return }
      arms(); head()
      before(p, q => { q.poly([[24, 13 + d], [27, 11 + d], [30, 13 + d], [33, 11 + d], [36, 13 + d], [37, 18 + d], [34, 23 + d], [30, 25 + d], [26, 23 + d], [23, 18 + d]], (_, y) => (y > 20 + d ? lit(COALS, 1.3) : COALS)) })
      specs(p, 24, 13 + d); specs(p, 32, 13 + d); p.rect(29, 15 + d, 3, 1, GILT); p.rect(29, 19 + d, 1, 1, INK); p.rect(31, 19 + d, 1, 1, INK); p.rect(28, 22 + d, 5, 1, hex('#c99aa0')); p.set(33, 21 + d, hex('#c99aa0'))
    }
    if (back) turned(p, both); else both(p)
  } },
  /** A gaunt blue shape in a crouch, coming apart into black splinters that stream from its head and shoulders, with long claws flung out behind and moonlight shining through its ribs. */
  grief: { w: 78, h: 66, body: 37, glow: 0.12, paint(p, view, step) {
    const foot = 64, s = legs(step), d = sink(step), w = [0, 1, 0, -1][step % 4]
    const limb = (at: Pt[], r: number[], f = 1) => before(p, q => tube(q, at, r, bark(f)), 0.2)
    if (view === 'side') {
      limb([[42, 30 + d], [51, 41 + d], [59, 42 + d - w * 2]], [3.4, 2.6, 2], 0.7); before(p, q => talons(q, [59, 42 + d - w * 2], 0.15, 11, SHARD, 4, 2.2), 0.2)
      const leg = (k: number, lift: number, f: number) => { limb([[27, 43 + d], [39 + k * 3, 45 - lift], [31 + k * 4, 54 - lift], [29 + k * 4, foot - 2 - lift]], [6.5, 5, 3.4, 2.4], f); before(p, q => { talons(q, [30 + k * 4, foot - 1 - lift], 0, 8, SHARD, 3, 3, 0.16); for (const a of [-2.4, -2.9]) splinter(q, [30 + k * 4, 57 - lift], [30 + k * 4 + Math.cos(a) * 8, 57 - lift + Math.sin(a) * 8]) }, 0.2) }
      leg(-s, s < 0 ? 2 : 0, 0.7); leg(s, s > 0 ? 2 : 0, 1)
      limb([[27, 42 + d], [33, 35 + d], [43, 29 + d]], [6, 5, 6.5])
      before(p, q => { splinter(q, [24, 39 + d], [14, 36 + d], 4); splinter(q, [25, 42 + d], [36, 49 + d], 4); splinter(q, [42, 36 + d], [39, 45 + d], 5) }, 0.2)
      limb([[46, 27 + d], [53, 22 + d]], [3, 3], 0.8)
      limb([[42, 27 + d], [30, 24 + d], [16, 20 + d + w * 2]], [4, 3, 2]); before(p, q => talons(q, [17, 20 + d + w * 2], Math.PI + 0.35, 12, SHARD, 5, 1.8), 0.2)
      before(p, q => { splinter(q, [34, 24 + d], [25, 16 + d]); splinter(q, [28, 25 + d], [21, 30 + d]); for (const [a, b, c, e, z] of [[44, 27, 35, 12, 6], [47, 27, 42, 14, 5], [41, 28, 30, 19, 4], [48, 30, 52, 40, 5]]) splinter(q, [a, b + d], [c, e + d], z) }, 0.2)
      before(p, q => { q.poly([[50, 14 + d], [54, 10 + d], [61, 10 + d], [66, 15 + d], [67, 21 + d], [66, 26 + d], [61, 27 + d], [54, 24 + d], [50, 20 + d]], (x, y) => bark(1)(0, 0, (x - 58) * 0.04 + (y - 18) * 0.09, x, y)) }, 0.2)
      p.poly([[57, 15 + d], [65, 15 + d], [65, 19 + d], [59, 19 + d]], INK); p.rect(62, 17 + d, 2, 1, MOON); p.rect(62, 20 + d, 1, 3 + step % 2, MOON); p.line(63, 24 + d, 66, 23 + d, INK)
      before(p, q => { splinter(q, [54, 12 + d], [43, 3 + d + w]); splinter(q, [58, 11 + d], [48, 2 + d]); splinter(q, [62, 12 + d], [55, 3 + d - w]); splinter(q, [64, 14 + d], [67, 6 + d]); splinter(q, [65, 26 + d], [70, 31 + d + w], 2.5); splinter(q, [62, 26 + d], [63, 31 + d], 2.5) }, 0.2)
      thorn(p, [62, 5 + w], [67, 8 + w], 2.5, SHARD); thorn(p, [70, 10 - w], [73, 15 - w], 2.5, SHARD); thorn(p, [11, 50 + w], [18, 53 + w], 3, SHARD); return
    }
    const back = view === 'back', both = (p: Pixels) => {
      const limb = (at: Pt[], r: number[], f = 1) => before(p, q => tube(q, at, r, bark(f)), 0.2)
      const leg = (k: number, lift: number, f: number) => { limb([[39 + k * 4, 43 + d], [39 + k * 13, 45 - lift], [39 + k * 9, 54 - lift], [39 + k * 11, foot - 2 - lift]], [5.5, 5, 3.4, 2.4], f); before(p, q => { talons(q, [39 + k * 11, foot - 3 - lift], Math.PI / 2 - k * 0.5, 5, SHARD, 3, 3, 0.7); splinter(q, [39 + k * 11, 57 - lift], [39 + k * 19, 53 - lift]); splinter(q, [39 + k * 13, 46 - lift], [39 + k * 20, 41 - lift], 4) }, 0.2) }
      leg(-1, s > 0 ? 2 : 0, 1); leg(1, s < 0 ? 2 : 0, 0.8)
      limb([[46, 29 + d], [56, 35 + d], [62, 29 + d - w * 2]], [4, 3, 2], 0.85); before(p, q => talons(q, [62, 30 + d - w * 2], -0.75, 12, SHARD, 5, 1.8), 0.2)
      limb([[32, 29 + d], [22, 29 + d], [14, 21 + d + w * 2]], [4, 3, 2]); before(p, q => { talons(q, [15, 22 + d + w * 2], Math.PI + 0.75, 12, SHARD, 5, 1.8); splinter(q, [24, 28 + d], [18, 35 + d]); splinter(q, [56, 34 + d], [64, 39 + d]) }, 0.2)
      limb([[39, 45 + d], [39, 37 + d], [39, 30 + d]], [6, 5.5, 8])
      before(p, q => { for (const k of [-1, 1]) { splinter(q, [39 + k * 5, 28 + d], [39 + k * 14, 15 + d], 6); splinter(q, [39 + k * 7, 29 + d], [39 + k * 17, 23 + d], 4); splinter(q, [39 + k * 2, 42 + d], [39 + k * 4, 51 + d], 5) } splinter(q, [44, 28 + d], [back ? 36 : 42, 40 + d], 6) }, 0.2)
      before(p, q => { q.poly([[31, 14 + d], [35, 9 + d], [43, 9 + d], [47, 14 + d], [47, 20 + d], [43, 26 + d], [39, back ? 26 : 30 + d], [35, 26 + d], [31, 20 + d]], (x, y) => bark(1)(0, 0, (x - 39) * 0.06 + (y - 18) * 0.08, x, y)) }, 0.2)
      if (!back) { for (const k of [-1, 1]) { const x = k < 0 ? 38 : 39; p.poly([[39 + k * 1.5, 15 + d], [39 + k * 4, 14 + d], [39 + k * 7.5, 18 + d], [39 + k * 7, 22 + d], [39 + k * 3, 21 + d]], INK); p.rect(x + k * 4, 18 + d, 1, 2, MOON); p.rect(x + k * 4, 22 + d, 1, 3 + (step % 2), MOON) } p.rect(38, 25 + d, 2, 1, INK); p.set(37, 26 + d, INK); p.set(40, 26 + d, INK) } else { splinter(p, [36, 12 + d], [41, 22 + d], 4); splinter(p, [43, 11 + d], [45, 20 + d]) }
      before(p, q => { for (const [a, b, c, e] of [[33, 12, 25, 4 + w], [36, 10, 31, 2], [40, 10, 41, 2 - w], [44, 11, 51, 3], [46, 14, 56, 8 + w]]) splinter(q, [a, b + d], [c, e + d], 3.4); if (!back) { splinter(q, [35, 26 + d], [31, 30 + d], 2.5); splinter(q, [43, 26 + d], [47, 30 + d], 2.5) } }, 0.2)
      thorn(p, [58, 4 - w], [62, 7 - w], 2.5, SHARD); thorn(p, [18, 8 + w], [22, 12 + w], 2.5, SHARD); thorn(p, [63, 47 + w], [69, 49 + w], 3, SHARD)
    }
    if (back) turned(p, both); else both(p)
  }, spark(p, view, step) {
    // The light between its ribs, with the shadows of twigs across.
    const d = sink(step), x0 = view === 'side' ? 31 : view === 'front' ? 32 : 36, y0 = (view === 'side' ? 28 : 30) + d
    ;['....bww...', '..bwwwb.b.', '.bwwwb.bww', '.wwwb.bwwb', '..bb.b.wb.', 'bwwb.ww.b.', '.bww.wwb..', '..bw.bw...', '...b..b...'].forEach((r, j) => [...r].forEach((c, i) => { if (c !== '.') p.set(x0 + i, y0 + j, c === 'w' ? (step % 2 ? hex('#d9efff') : hex('#f2fbff')) : c === 'b' ? hex('#79aef5') : SHARD) }))
  } },
  /** A storm of golden light as big as a hill: a russet face under a crown of rays, five plum-dark fingers reaching down, a star in its other hand, lightning all about it, and far below one small wanderer with a staff. */
  solitude: { w: 100, h: 92, body: 41, glow: 0.45, paint(p, view, step) {
    const foot = 90, d = [0, 1, 2, 1][step % 4], w = [0, 1, 0, -1][step % 4], side = view === 'side', back = view === 'back'
    const both = (p: Pixels) => {
      const cx = side ? 44 : 52, hx = side ? 54 : 53, hy = 26 + d
      // The mist it stands in.
      before(p, q => { for (const [x, r] of side ? [[20, 8], [66, 8], [32, 10], [56, 10], [44, 11]] : [[22, 9], [82, 8], [34, 11], [70, 11], [52, 12]]) q.ellipse(x + w * (x < cx ? 1 : -1), foot - 6, r * 1.3, 7, (u, v) => { const t = (v - foot + 6) / 7 + Math.sin(u * 0.5 + step * 1.57) * 0.25; return t < -0.3 ? BUTTER : t < 0.25 ? PEACH : t < 0.7 ? hex('#b5603a') : SHADE }) }, 0.6)
      // The light that slants in over its shoulder, and the rays that stand behind the crown.
      before(p, q => { const ox = 46, oy = 48 + d; for (let y = 0; y < 60; y++) for (let x = 2; x < ox; x++) { const along = (ox - x) * 0.78 + (oy - y) * 0.62, off = (x - ox) * 0.62 - (y - oy) * 0.78, band = Math.floor((off + 15) / 3.4); if (along < 0 || band < 0 || band > 8 || along > 37 + ((band * 7 + step * 2) % 5) * 3 - Math.abs(band - 4) * 1.5) continue; q.set(x, y, [MAUVE, PEACH, hex('#ffe9b0'), BUTTER, hex('#ffe9b0'), PEACH, CREAM, hex('#e3a0b4'), MAUVE][band]) } }, 0.6)
      before(p, q => { for (const [a, l] of [[-0.62, 24], [-0.25, 23], [0.12, 24], [0.48, 24], [0.85, 21]]) { const k = l + (Math.round(a * 10 + step) % 2 ? 1 : -1); thorn(q, [hx, hy], [hx + Math.sin(a) * k, hy - Math.cos(a) * k], 6, a < 0 ? hex('#e3a0b4') : BUTTER) } }, 0.6)
      const reach = side ? [[40, 44 + d], [57, 49 + d], [71, 46 + d + w]] as Pt[] : [[38, 42 + d], [25, 39 + d], [14, 43 + d + w]] as Pt[], star = side ? [[48, 44 + d], [60, 60 + d], [70, 71 + d - w]] as Pt[] : [[66, 42 + d], [80, 48 + d], [84, 60 + d - w]] as Pt[]
      const arm = (q: Pixels, at: Pt[], f: number) => tube(q, at, [9, 6.5, 5], (_, __, s, x, y) => lit(s < 0.1 + Math.sin(x * 0.4 + y * 0.3 + step) * 0.2 ? CREAM : s < 0.55 ? BUTTER : PEACH, f))
      before(p, q => arm(q, star, side ? 0.9 : 1), 0.6)
      // Its body: a fall of light and cloud from the shoulders, wider the lower it gets.
      before(p, q => {
        const k = side ? 0.72 : 1, edge = storm(step, cx, 32 + d, 88, v => (v < 0.2 ? 24 : 19 + v * 12) * k); if (!side) arm(q, reach, 1)
        for (const [x, y, r, v] of [[-16, 45, 10, 9], [16, 45, 10, 9], [-6, 40, 12, 9], [7, 40, 12, 9], [0, 52, 23, 15], [-8 + w, 64, 17, 13], [8 - w, 65, 17, 13], [-11 - w, 76, 17, 12], [11 + w, 76, 17, 12], [0, 74, 16, 14]]) q.ellipse(cx + x * k, y + d * (y < 60 ? 1 : 0), r * k + 1, v, edge); if (side) arm(q, reach, 1)
      }, 0.6)
      // Its face.
      before(p, q => { for (const [a, l] of [[-0.95, 14], [0.95, 14], [-0.48, 18], [0.48, 18], [0, 20], [-0.72, 16], [0.72, 16], [-0.24, 20], [0.24, 20]]) thorn(q, [hx + a * 7, hy + 3], [hx + Math.sin(a) * l * 1.05, hy + 2 - Math.cos(a) * l], 4, [0.95, 0.48, 0].includes(Math.abs(a)) ? RUSSET : AMBER); if (side) q.poly([[hx - 7, hy], [hx + 7, hy - 1], [hx + 10, hy + 7], [hx + 14, hy + 15], [hx + 7, hy + 12], [hx + 3, hy + 13], [hx - 6, hy + 8]], (x, y) => (x + 0.5 - hx > (y - hy) * 0.5 + 6 ? RUSSET : x < hx - 3 ? lit(AMBER, 0.8) : AMBER)); else if (back) q.poly([[hx - 8, hy], [hx + 8, hy], [hx + 7, hy + 6], [hx + 3, hy + 10], [hx - 3, hy + 10], [hx - 7, hy + 6]], x => (Math.abs(x + 0.5 - hx) % 5 < 2 ? RUSSET : AMBER)); else q.poly([[hx - 8, hy], [hx + 8, hy], [hx + 8, hy + 6], [hx + 3, hy + 11], [hx, hy + 19], [hx - 3, hy + 11], [hx - 8, hy + 6]], (x, y) => (Math.abs(x + 0.5 - hx) < 1.2 ? RUSSET : (x + y) % 7 < 2 ? lit(AMBER, 0.8) : AMBER)) })
      if (!back && !side) for (const k of [-1, 1]) { const at = (a: number, b: number, f: RGB) => p.rect(hx - (k < 0 ? 1 : 0) + k * a, hy + b, 1, 1, f); for (const [a, b] of [[2, 3], [3, 2], [4, 1], [5, 1], [6, 2], [7, 3], [8, 2], [9, 1]]) at(a, b, CREAM); for (const [a, b] of [[3, 5], [4, 5], [5, 5], [3, 6], [4, 6], [5, 6]]) at(a, b, a === 4 ? WHITE : hex('#fff0a8')); for (const a of [2, 6]) at(a, 5, SHADE); for (const a of [3, 4, 5]) at(a, 4, SHADE) }
      if (side) { for (const [a, b] of [[1, 3], [2, 2], [3, 1], [4, 1], [5, 2], [6, 3], [7, 2], [8, 1]]) p.rect(hx + a, hy + b, 1, 1, CREAM); p.rect(hx + 2, hy + 4, 5, 1, SHADE); p.rect(hx + 2, hy + 5, 1, 2, SHADE); p.rect(hx + 3, hy + 5, 3, 2, WHITE); p.rect(hx + 3, hy + 7, 3, 1, lit(AMBER, 0.7)) }
      const [fx, fy] = reach[2], fingers = side ? [[-5, 1, -8, 16], [-1, 3, -1, 21], [4, 2, 7, 20], [6, -2, 15, 12]] : [[5, 2, 11, 14], [2, 4, 5, 20], [-3, 4, -2, 21], [-6, 1, -9, 16]]
      before(p, q => { for (const [a, b, c, e] of fingers) { const m: Pt = [fx + a + (c - a) * 0.35, fy + b + (e - b) * 0.45], t: Pt = [fx + c, fy + e + (a % 2 ? w : 0)]; bar(q, [fx + a * 0.6, fy + b - 2], m, 3, PEACH, 2.6); q.poly([[fx + a, fy + b + 1], [m[0] + 2.2, m[1]], t, [m[0] - 2.2, m[1]]], PLUM); q.line(fx + a, fy + b + 3, m[0] - 1, m[1] + 2, hex('#b5495a')) } }, 0.5)
      // The wanderer.
      const mx = side ? 86 : 10, my = foot, g = legs(step)
      before(p, q => { q.rect(mx - 3 - g, my - 5, 2, 5 - (g > 0 ? 1 : 0), SHADE); q.rect(mx + 2 + g, my - 5, 2, 5 - (g < 0 ? 1 : 0), SHADE); q.poly([[mx - 4, my - 4], [mx - 2, my - 13], [mx + 3, my - 13], [mx + 5, my - 4]], x => hex(x < mx + 1 ? '#9a5a38' : '#6b3d2a')); q.rect(mx - 1, my - 17, 3, 4, hex('#c98a5a')); q.rect(mx - 2, my - 18, 5, 2, SHADE); q.rect(mx - 6, my - 21, 1, 21, SHADE); q.line(mx - 6, my - 17, mx - 8, my - 21, SHADE); q.line(mx - 5, my - 10, mx - 2, my - 11, hex('#6b3d2a'), 2) })
    }
    if (back) turned(p, both); else both(p)
  }, spark(p, view, step) {
    const d = [0, 1, 2, 1][step % 4], w = [0, 1, 0, -1][step % 4], side = view === 'side', both = (p: Pixels) => {
      const at = side ? [72, 72 + d - w] : [85, 65 + d - w], r = step % 2 ? 3.6 : 3
      p.ellipse(at[0], at[1], r + 1.6, r + 1.6, hex('#ffe98a')); p.ellipse(at[0], at[1], r, r, WHITE); for (const [u, v] of [[1, 0], [-1, 0], [0, 1], [0, -1]]) p.line(at[0] + u * 4, at[1] + v * 4, at[0] + u * (6 + step % 2), at[1] + v * (6 + step % 2), hex('#fff6c8'))
      const all: Pt[][] = side ? [[[40, 30], [32, 32], [28, 40], [22, 44], [24, 54], [19, 62]], [[60, 16], [68, 14], [71, 20], [66, 24]], [[40, 52], [44, 60], [40, 68], [48, 76], [47, 84]], [[58, 42], [66, 40], [73, 36], [80, 42], [82, 50]]] : [[[62, 30], [70, 36], [76, 28], [82, 36], [89, 38], [90, 47], [86, 52]], [[62, 14], [70, 12], [73, 18], [66, 22]], [[44, 32], [36, 30], [30, 34], [22, 30], [17, 38]], [[44, 50], [42, 58], [49, 64], [47, 72], [55, 82]], [[66, 54], [72, 62], [68, 70], [75, 76]]]
      all.forEach((a, i) => bolt(p, a.map(([x, y]): Pt => [x, y + d]), step, i * 2))
    }
    if (view === 'back') { const q = new Pixels(p.w, p.h); both(q); const m = q.mirror(); for (let y = 0; y < p.h; y++) for (let x = 0; x < p.w; x++) if (m.solid(x, y)) { const k = (y * p.w + x) * 4; p.set(x, y, [m.data[k], m.data[k + 1], m.data[k + 2]]) } } else both(p)
  } },
  /** A huge black squirrel with a green gleam to its fur, one eye shut for good, a collar of thorns and fangs, and a tail bigger than the rest of it; one of its brown troops hops alongside. */
  chatterfang: { w: 92, h: 72, body: 38, paint(p, view, step) {
    const foot = 70, s = legs(step), d = sink(step), w = [0, 1, 0, -1][step % 4]
    const ear = (q: Pixels, x: number, y: number, k: number) => { thorn(q, [x, y], [x + k * 3, y - 13], 7, PELT); thorn(q, [x, y], [x + k * 2, y - 8], 3, hex('#8d7a72')); thorn(q, [x + k * 2, y - 9], [x + k * 5, y - 15], 2.4, PELTLO) }
    if (view === 'side') {
      trooper(p, 76, foot, 1, step % 2 ? 4 : 0)
      brush(p, [[26, 52 + d], [15, 49 + d], [15, 35 + w], [24, 24 + w], [19, 14 + w], [9, 14 + w]], [5, 9, 10, 9.5, 7, 2], -1)
      const leg = (k: number, lift: number, f: number) => { before(p, q => tube(q, [[30, 50 + d], [40 + k * 3, 53 - lift], [32 + k * 5, 60 - lift], [33 + k * 5, foot - 3 - lift]], [8, 6, 3.4, 2.8], (t, a, e, x, y) => lit(pelt(t, a, e, x, y)!, f))); before(p, q => { q.ellipse(37 + k * 5, foot - 2 - lift, 6, 2.6, lit(PELT, f)); claws(q, 41 + k * 5, foot - 2 - lift, 0.15, 5) }) }
      const arm = (at: Pt[], f: number, a: number) => { before(p, q => { const e = at[at.length - 1]; claws(q, e[0], e[1], a, 7) }); before(p, q => tube(q, at, [4.6, 3.6, 2.8], (t, b, e, x, y) => lit(pelt(t, b, e, x, y)!, f))) }
      leg(-s, s < 0 ? 2 : 0, 0.75); arm([[48, 38 + d], [58, 40 + d], [66, 36 + d - w * 2]], 0.78, 0)
      before(p, q => tube(q, [[28, 49 + d], [37, 42 + d], [46, 34 + d]], [10, 9.5, 8], pelt)); leg(s, s > 0 ? 2 : 0, 1)
      before(p, q => { ear(q, 53, 16 + d, 0.4); ear(q, 47, 17 + d, -0.8) })
      before(p, q => { q.ellipse(52, 23 + d, 10, 9, ball(PELT, 52, 23 + d, 10, 9)); q.poly([[56, 17 + d], [63, 21 + d], [68, 25 + d], [67, 29 + d], [58, 32 + d], [52, 30 + d]], (_, y) => (y < 23 + d ? PELTHI : y > 28 + d ? PELTLO : PELT)) })
      p.rect(66, 24 + d, 3, 2, INK); p.rect(63, 29 + d, 2, 4, TUSK); p.line(58, 29 + d, 65, 29 + d, INK); p.line(55, 21 + d, 60, 23 + d, INK); p.line(56, 17 + d, 58, 26 + d, GLEAM); p.rect(54, 23 + d, 2, 1, INK)
      before(p, q => { tube(q, [[41, 28 + d], [46, 34 + d], [56, 34 + d]], [1.6, 1.6, 1.6], round(hex('#7a5433'))); for (const [a, b, c, e] of [[41, 30, 34, 30], [44, 33, 38, 38], [48, 35, 47, 43], [53, 35, 56, 44], [56, 33, 64, 37]]) thorn(q, [a, b + d], [c, e + d], 3.6, TUSK) })
      arm([[42, 38 + d], [47, 48 + d], [56, 52 + d + w * 2]], 1, 0.5); return
    }
    const back = view === 'back', both = (p: Pixels) => {
      const arm = (at: Pt[], a: number) => { before(p, q => { const e = at[at.length - 1]; claws(q, e[0], e[1], a, 7) }); before(p, q => tube(q, at, [4.8, 3.8, 2.8], pelt)) }
      const leg = (k: number, lift: number) => { before(p, q => tube(q, [[48 + k * 5, 51 + d], [48 + k * 12, 54 - lift], [48 + k * 10, foot - 4 - lift]], [7, 6, 3.4], pelt)); before(p, q => { q.ellipse(48 + k * 12, foot - 3 - lift, 5.6, 3, ball(PELT, 48 + k * 12, foot - 3 - lift, 5.6, 3)); if (!back) for (const u of [-3, 0, 3]) thorn(q, [48 + k * 12 + u, foot - 2 - lift], [48 + k * 13 + u * 1.3, foot + 1 - lift], 2, hex('#141a1c')) }) }
      const tail = () => brush(p, back ? [[47, 56 + d], [38, 50 + d], [28, 38 + w], [27, 25 + w], [19, 16 + w], [10, 18 + w]] : [[44, 54 + d], [31, 51 + d], [22, 40 + w], [23, 26 + w], [17, 16 + w], [9, 16 + w]], [5, 9, 11.5, 11, 7.5, 2], -1)
      trooper(p, 78, foot, back ? 1 : -1, step % 2 ? 4 : 0)
      if (!back) tail()
      leg(-1, s > 0 ? 2 : 0); leg(1, s < 0 ? 2 : 0)
      if (back) { arm([[56, 37 + d], [65, 40 + d], [73, 34 + d - w * 2]], -0.3); arm([[40, 38 + d], [32, 45 + d], [30, 53 + d + w * 2]], 1.8) }
      before(p, q => { tube(q, [[48, 52 + d], [48, 44 + d], [48, 36 + d]], [10, 9.5, 9], pelt); if (!back) q.ellipse(48, 46 + d, 5.4, 8, (x, y) => ((x * 3 + y * 5) % 7 === 0 ? PELT : lit(PELT, 1.3))) })
      before(p, q => { ear(q, 41, 18 + d, -1); ear(q, 55, 18 + d, 1) })
      before(p, q => { q.ellipse(48, 23 + d, 11, 9.5, ball(PELT, 48, 23 + d, 11, 9.5)); thorn(q, [38, 25 + d], [34, 31 + d], 5, PELT); thorn(q, [58, 25 + d], [62, 31 + d], 5, PELTLO) })
      const collar = (y: number) => before(p, q => { tube(q, [[39, y - 2], [48, y + 1], [57, y - 2]], [1.6, 1.6, 1.6], round(hex('#7a5433'))); for (const [a, b, c, e] of [[39, -2, 30, 0], [42, 0, 37, 7], [48, 1, 48, back ? 6 : 10], [54, 0, 59, 7], [57, -2, 66, 1]]) thorn(q, [a, y + b], [c, y + e], 3.8, TUSK) })
      if (back) { collar(34 + d); tail(); return }
      // One good eye, one shut behind an old scar, and the two teeth of its trade.
      before(p, q => { q.ellipse(48, 28 + d, 6, 5, ball(hex('#5c7766'), 48, 28 + d, 6, 5)) }, 0.5); p.rect(46, 24 + d, 4, 2, INK); p.rect(47, 26 + d, 1, 3, INK); p.line(43, 29 + d, 52, 29 + d, INK); p.rect(46, 30 + d, 2, 4, TUSK); p.rect(49, 30 + d, 2, 4, lit(TUSK, 0.88)); p.rect(48, 30 + d, 1, 3, INK)
      p.ellipse(54, 21 + d, 3, 3, INK); p.ellipse(54, 21 + d, 2, 2, hex('#c8e05a')); p.rect(53, 20 + d, 2, 3, INK); p.set(53, 20 + d, WHITE); p.line(51, 17 + d, 57, 16 + d, PELTLO, 1)
      p.line(39, 22 + d, 44, 22 + d, INK); p.line(40, 23 + d, 43, 23 + d, INK); p.line(40, 17 + d, 43, 27 + d, GLEAM)
      arm([[56, 40 + d], [65, 43 + d], [73, 37 + d - w * 2]], -0.3); arm([[40, 40 + d], [32, 46 + d], [30, 54 + d + w * 2]], 1.8); collar(37 + d)
    }
    if (back) turned(p, both); else both(p)
  } },
  /** A great gray dragon that rises chin up out of its own water: a royal blue belly with torn edges, a crest of teal fins, wings that go from night blue to teal to a ragged blue hem, a loop of tail, and gulls about it. */
  murktideRegent: { w: 124, h: 94, body: 45, paint(p, view, step) {
    const foot = 92, d = sink(step), w = [0, 3, 0, -3][step % 4], n = [0, 1, 0, -1][step % 4], s = legs(step)
    const loop = (p: Pixels, x: number, k: number) => { before(p, q => { const c = [[x, 88], [x + k * 2, 74 + n], [x + k * 13, 71 - n], [x + k * 18, 88]] as Pt[]; for (const e of curve(c).filter((_, i) => i % 4 === 2)) thorn(q, e, [e[0] - k * 2, e[1] - 8], 5, TEAL); tube(q, c, [4, 4.6, 5.2, 5.6], (t, a, e, u, v) => (Math.floor(t * 22) % 3 === 0 ? SCALELO : scales(9, 0)(t, a, e, u, v))) }) }
    const column = (p: Pixels, x: number, y: number, lift: number, f: number, k: number) => { before(p, q => { tube(q, [[x, y + d], [x + k * 4, y + 13], [x + k * 3, 88 - lift]], [7.5, 5.6, 5], (t, a, e, u, v) => lit(scales(9, 0)(t, a, e, u, v)!, f)); thorn(q, [x - k * 2, y + 14], [x - k * 9, y + 7], 4, lit(TEAL, f)) }) }
    if (view === 'side') {
      sail(p, [58, 46 + d], [80, 15 - w], [[104, 24 - w], [106, 44 - w * 0.6], [96, 58]], [66, 62 + d], 0.72)
      pool(p, 60, foot, 50, step); loop(p, 12, 1)
      column(p, 76, 60, s > 0 ? 2 : 0, 0.74, 1)
      before(p, q => tube(q, [[30, 90], [42, 72 + d], [60, 60 + d], [74, 48 + d], [78, 36 + d], [82, 27 + d]], [9, 14, 14.5, 11, 7.5, 5.5], scales(0.62, 0.3)))
      column(p, 48, 70, 0, 1, 0.4); column(p, 66, 60, s < 0 ? 2 : 0, 1, 1)
      sail(p, [56, 54 + d], [44, 16 + w], [[11, 23 + w], [4, 42 + w * 0.7], [14, 60 + w * 0.4], [32, 68]], [54, 66 + d])
      pool(p, 60, foot, 50, step, true)
      regent(p, 88, 22 + d, step % 2); return
    }
    const back = view === 'back', both = (p: Pixels) => {
      const wings = () => { sail(p, [50, 47 + d], [30, 13 + w], [[5, 20 + w], [4, 44 + w * 0.7], [14, 65 + w * 0.4]], [44, 68 + d]); sail(p, [72, 47 + d], [98, 19 + w], [[119, 27 + w], [119, 47 + w * 0.7], [108, 66 + w * 0.4]], [78, 68 + d], 0.88) }
      const neck = () => { before(p, q => tube(q, [[60, 88], [59, 70 + d], [60, 53 + d], [65, 39 + d], [66, 27 + d]], [16, 16, 13, 8, 5.5], back ? scales(9, 0) : scales(0.3, 0.3))); if (back) before(p, q => { for (const [x, y] of [[61, 74], [60, 64], [61, 54], [64, 44], [66, 35]]) thorn(q, [x, y + 3 + d], [x, y - 7 + d], 7, TEAL) }) }
      if (!back) wings()
      pool(p, 62, foot, 54, step)
      if (back) { column(p, 44, 64, s > 0 ? 2 : 0, 0.8, -1); column(p, 78, 64, s < 0 ? 2 : 0, 0.7, 1); neck(); wings(); neck(); loop(p, 14, 1) } else { loop(p, 14, 1); neck(); column(p, 46, 62, s > 0 ? 2 : 0, 1, -1); column(p, 75, 62, s < 0 ? 2 : 0, 0.86, 1) }
      pool(p, 62, foot, 54, step, true)
      if (!back) regent(p, 70, 21 + d, step % 2)
      else { before(p, q => { for (const [a, b] of [[-15, -12], [-7, -17], [3, -18], [12, -14], [18, -6]]) thorn(q, [67 + a * 0.2, 22 + d], [67 + a, 21 + b + d], 7, a > 0 ? lit(TEAL, 0.85) : TEAL) }); before(p, q => { q.ellipse(68, 22 + d, 7, 7, (x, y) => scales(9, 0)(0, 0, (x - 68) * 0.08 + (y - 22 - d) * 0.11, x, y)!); thorn(q, [73, 20 + d], [82, 18 + d], 6, SCALE) }) }
    }
    if (back) turned(p, both); else both(p)
  }, spark(p, view, step) { const u = step % 2 === 0, k = view === 'back' ? -1 : 1, c = 62; gull(p, c - k * 20, 5 + step % 3, u); gull(p, c + k * (view === 'side' ? 52 : 50), 76 - step % 3, !u) } },
} satisfies Record<string, Beast>
