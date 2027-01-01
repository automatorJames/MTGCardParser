import { type Fill, hex, lit, mix, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, INK, legs, sink, WHITE } from './tools.ts'

type Pt = [number, number]

/** A straight piece as thick one way as another, which a line is not; it may taper. */
const bar = (p: Pixels, [x0, y0]: Pt, [x1, y1]: Pt, wide: number, f: Fill, end = wide) => {
  const n = Math.hypot(x1 - x0, y1 - y0) || 1, u = -(y1 - y0) / n / 2, v = (x1 - x0) / n / 2
  p.poly([[x0 + u * wide, y0 + v * wide], [x1 + u * end, y1 + v * end], [x1 - u * end, y1 - v * end], [x0 - u * wide, y0 - v * wide]], f)
}
/** Something in front of what is painted already, with a dark edge where the two meet to tell them apart. */
const before = (p: Pixels, draw: (q: Pixels) => void, edge?: number) => {
  const q = new Pixels(p.w, p.h), own = new Pixels(p.w, p.h)
  draw(q); own.data.set(q.data); q.outline(edge)
  for (let y = 0; y < q.h; y++) for (let x = 0; x < q.w; x++) if (own.solid(x, y) || (q.solid(x, y) && p.solid(x, y))) { const k = (y * q.w + x) * 4; p.set(x, y, [q.data[k], q.data[k + 1], q.data[k + 2]]) }
}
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
/** A spike. */
const thorn = (q: Pixels, a: Pt, b: Pt, wide: number, f: Fill) => bar(q, a, b, wide, f, 0.6)

// The lion: its hide, and the fleece it is named for.
const HIDE = hex('#b9713c'), FLEECE = hex('#d9d6cd'), CURL = hex('#fbf7ea'), FOLD = hex('#9a9ca8')
const wool: Skin = (t, a, s) => (Math.abs(a - 0.15) < 0.16 && t < 0.8 ? FOLD : s < -0.1 || a < -0.5 ? CURL : s > 0.55 ? FOLD : FLEECE)
/** One long lock that falls in a wave and curls up at its end, with a soft edge of its own. */
const lock = (p: Pixels, x: number, y: number, long: number, lean: number, turn: number, thick = 2.4) => before(p, q => tube(q, [[x, y], [x + lean * 0.75 - turn * 1.6, y + long * 0.35], [x + lean + turn * 1.6, y + long * 0.7], [x + lean - turn * 0.6, y + long], [x + lean + turn * 2.6, y + long + 1.6], [x + lean + turn * 3.8, y + long - 1.4], [x + lean + turn * 1.8, y + long - 2.4]], [thick, thick, thick * 0.86, thick * 0.5], wool), 0.6)
const paw = (q: Pixels, x: number, foot: number, k: number, f: RGB) => { q.ellipse(x + k * 1.5, foot - 3, 6.4, 4, ball(f, x, foot - 3, 7, 4)); q.rect(x - 5 + k * 1.5, foot - 1, 11, 2, lit(f, 0.7)); for (const u of [-3, 0, 3]) { q.rect(x + u + k * 2, foot - 4, 1, 4, lit(f, 0.55)); q.rect(x + u + 1 + k * 2, foot, 1, 1, CURL) } }

// The night sky that shows where a god is in shadow.
const DEEP = hex('#1a1f63'), BLUE = hex('#2b3fa6'), GLOW = hex('#4a72dc')
const night = (step: number, f = 1) => (x: number, y: number): RGB => {
  x = Math.floor(x); y = Math.floor(y); const h = (x * 73 + y * 151 + ((x * y) % 17) * 29) % 43, w = Math.sin(x * 0.33 + y * 0.21) + Math.sin(y * 0.37 - x * 0.15)
  return h === 0 || h === (step % 2 ? 19 : 27) ? WHITE : h === 7 ? hex('#a9c8ff') : lit(w > 0.9 ? GLOW : w > -0.35 ? BLUE : DEEP, f)
}
const CORAL = hex('#c2382e'), BONE = hex('#ead9b4'), PLUM = hex('#6b3f9c')
/** A god's tentacle: coral along one side, then plum, and night along the other. */
const arm = (step: number, side = 1, f = 1): Skin => (_, a, __, x, y) => { const u = a * side; return u < -0.55 ? lit(CORAL, 1.25 * f) : u < 0.02 ? lit(CORAL, f) : u < 0.3 ? lit(PLUM, f) : night(step, f)(x, y) }
/** Heaped clouds. */
const clouds = (p: Pixels, puffs: [number, number, number][]) => before(p, q => { for (const [x, y, r] of puffs) q.ellipse(x, y, r, r * 0.8, (a, b) => { const t = ((a - x) * 0.4 + (b - y)) / r; return t < -0.3 ? hex('#fffdf2') : t > 0.35 ? hex('#a9bcb9') : hex('#dbe3d6') }) })

// The dragon: dark blood red with black blots, wings like old leather, and a head all black thorns.
const RED = hex('#c5301f'), SCAB = hex('#5e1417'), HOT = hex('#ee5c35'), SOOT = hex('#2f1b20'), LEATHER = hex('#6d2c2a'), SPARK = hex('#7ff0f2'), BOLT = hex('#e6ffff')
const blotched: Skin = (t, a, s, x, y) => { const b = Math.sin(t * 66) + Math.sin(a * 5 + t * 29); return s > 0.62 ? SCAB : b > 0.85 ? SCAB : s < -0.3 && (x + y) % 5 ? HOT : s > 0.3 ? lit(RED, 0.74) : RED }
/** A ragged wing that hangs from a long arm with a hook at its end. */
const rags = (q: Pixels, at: Pt, wrist: Pt, ends: Pt[], f: number, k: number) => {
  const rim: Pt[] = [at, wrist]; ends.forEach((e, i) => { rim.push(e); const n = ends[i + 1]; if (n) { const m: Pt = [(e[0] + n[0]) / 2, (e[1] + n[1]) / 2]; rim.push([m[0] * 0.8 + wrist[0] * 0.2, m[1] * 0.8 + wrist[1] * 0.2]) } })
  q.poly(rim, (x, y) => { const a = Math.atan2(y - wrist[1], x - wrist[0]), v = Math.sin(a * 23); return lit(LEATHER, f * (v > 0.55 ? 1.3 : v < -0.4 ? 0.62 : 0.95)) })
  for (const e of ends) bar(q, wrist, e, 2.2, lit(hex('#8f3b33'), f), 1)
  tube(q, [at, [(at[0] + wrist[0]) / 2 - k * 2, (at[1] + wrist[1]) / 2 - 3], wrist], [4, 2.8, 3], (_, __, s) => lit(s < -0.2 ? hex('#b04a3c') : RED, f * (s > 0.4 ? 0.6 : 0.8)))
  tube(q, [wrist, [wrist[0] + k * 6, wrist[1] - 2], [wrist[0] + k * 9, wrist[1] + 2], [wrist[0] + k * 7, wrist[1] + 6]], [2.4, 1.8, 1.4, 0.7], (_, __, s) => (s < 0 ? hex('#a08a80') : hex('#4b3236')))
}
/** Lightning that forks: a thread of white in a cyan glow, and it is never in the same place twice. */
const fork = (p: Pixels, [x, y]: Pt, a: number, long: number, step: number, seed: number, deep = 2) => {
  let u = x, v = y; const n = Math.ceil(long / 5)
  for (let i = 0; i < n; i++) {
    const b = a + Math.sin(seed * 7.3 + i * 2.7 + step * 2.1) * 0.85, x1 = u + Math.cos(b) * 5, y1 = v + Math.sin(b) * 5
    if (deep > 1) p.line(u, v + 1, x1, y1 + 1, SPARK, 2); p.line(u, v, x1, y1, deep > 1 ? BOLT : SPARK); u = x1; v = y1
    if (deep && i % 2 === 1 && i < n - 1) fork(p, [u, v], a + (i % 4 === 1 ? 0.85 : -0.8), long * 0.42, step, seed + i + 1, deep - 1)
  }
}

// The hydra: tan behind and charcoal before, flame-colored sails down its necks, and heads like vultures with horns.
const TAN = hex('#cf9a67'), CREAM = hex('#f1cfa2'), COAL = hex('#4d4845'), SMOKE = hex('#7c7268'), SAIL = hex('#e2572c'), SALMON = hex('#f6a276'), RUST = hex('#7c4031'), CLAW = hex('#26201f')
/** A neck with its sail: charcoal with rusty bands, cream toward the back of it. The sail stands on the left of the way it runs, or the right. */
const neck = (p: Pixels, at: Pt[], thick: number[], sail: number, pale: number, high = 6) => {
  before(p, q => { const c = curve(at), n = c.length - 1; for (let i = 1; i < n; i++) { const t = i / n, a = c[i - 1], b = c[i + 1], l = Math.hypot(b[0] - a[0], b[1] - a[1]) || 1, u = (sail * (b[1] - a[1])) / l, v = (-sail * (b[0] - a[0])) / l, r = thick[0] + (thick[thick.length - 1] - thick[0]) * t, h = r * 0.8 + high * Math.sin(Math.min(1, t * 1.25) * 2.9 + 0.1) * (i % 4 < 2 ? 1 : 0.72); bar(q, c[i], [c[i][0] + u * (h + 1.5), c[i][1] + v * (h + 1.5)], 3, SAIL); bar(q, c[i], [c[i][0] + u * (h - 1.5), c[i][1] + v * (h - 1.5)], 3, i % 4 < 2 ? SALMON : lit(SAIL, 1.2)) } })
  before(p, q => tube(q, at, thick, (t, a, s) => { const u = -a * sail, band = Math.floor(t * 15) % 3 === 0; return u < -0.72 || s > 0.85 ? lit(COAL, 0.62) : u > 1 - pale ? (band && u < 0.75 ? hex('#d98a5c') : u > 0.55 ? CREAM : TAN) : band ? RUST : u > 0.1 ? SMOKE : COAL }))
}
/** Its head, a hooked beak wide open: at the end of a neck, looking along an angle, left or right. */
const beak = (p: Pixels, [x, y]: Pt, a: number, k: number, z: number, gape: number, f: RGB) => before(p, q => {
  const c = Math.cos(a) * z, s = Math.sin(a) * z, P = (u: number, v: number): Pt => [x + k * (u * c - v * s), y - (u * s + v * c)], g = gape, hi = lit(f, 1.35), lo = lit(f, 0.62)
  for (const [u, v, w, h, t] of [[0, 4, -12, 10, 4], [-2, 1, -14, 4, 3.4], [-1, -3, -10, -3, 3], [-1, -6, -8, -10, 3]]) thorn(q, P(u, v), P(w, h), t * z, (_, b) => (b < P(u, v)[1] - 2 ? SMOKE : lo))
  q.poly([P(0, 1), P(12, 1), P(11, -7 - g), P(1, -6)], hex('#5e1518')); bar(q, P(2, -4), P(10, -4 - g * 0.5), 2.8 * z, hex('#c9453c'), 1.4 * z)
  q.poly([P(-3, -2), P(2, -4), P(6, -6 - g * 0.6), P(12, -5 - g), P(13, -6.5 - g), P(9, -10 - g), P(2, -9 - g * 0.4), P(-3, -6)], lo)
  q.poly([P(-5, -3), P(-5, 4), P(0, 7), P(6, 6.5), P(12, 5), P(16, 1), P(16.6, -4.5), P(13.6, -1), P(8, 0), P(2, -2)], f)
  q.poly([P(-4, 4), P(0, 7), P(6, 6.5), P(12, 5), P(15, 2), P(10, 3.4), P(4, 4.4)], hi); q.poly([P(12, 2.5), P(16, 1), P(16.6, -4.5), P(13.6, -1)], lo)
  const e = P(5, 2.4); q.rect(e[0] - 1, e[1] - 1, 3, 2, INK); q.rect(e[0], e[1] - 1, z > 0.9 ? 2 : 1, 1, hex('#fff0a8')); const n = P(12, 3); q.rect(n[0], n[1], 1, 1, INK)
})

// The merchant: old gold, an olive sack, copper bands, and a gray hide that died some time ago.
const AURUM = hex('#e2b13c'), SHINE = hex('#fbe58a'), OCHRE = hex('#94661f'), SACK = hex('#7b7549'), COPPER = hex('#b8693f'), SCARF = hex('#b5573a'), ASH = hex('#b7aaa4'), GLOVE = hex('#2c2629')
const cloth = (f: RGB, n = 9): Skin => (t, a) => { const w = Math.sin(a * 4 + t * n); return w > 0.45 ? lit(f, 1.25) : w < -0.5 ? lit(f, 0.66) : f }
const band = (q: Pixels, at: Pt[], r: number) => tube(q, at, [r, r], (_, a) => (Math.abs(a) > 0.62 ? SHINE : a < 0 ? lit(COPPER, 1.15) : lit(COPPER, 0.84)))
const seal = (q: Pixels, x: number, y: number, r: number) => { q.ellipse(x, y, r, r, hex('#4f4a30')); q.ellipse(x, y, r - 1, r - 1, hex('#a59a63')); q.rect(x - 1, y - 1, 2, 2, hex('#605a38')) }
const coin = (q: Pixels, x: number, y: number, flat = false) => { if (flat) { q.rect(x - 1, y, 3, 1, SHINE); q.rect(x - 1, y + 1, 3, 1, AURUM) } else { q.ellipse(x, y, 2, 2, AURUM); q.rect(x - 1, y - 1, 1, 2, SHINE) } }

/** Theros. */
export const THEROS = {
  /** A great tawny lion, roaring, all but lost in its fleece: a silver-white mane in long curling locks that hang to the ground, with a beard to match and pale eyes. */
  fleecemaneLion: { w: 88, h: 66, body: 42, paint(p, view, step) {
    const foot = 64, s = legs(step), d = sink(step), w = [0, 1, 0, -1][step % 4], roar = step % 2 ? 2 : 0, dim = lit(HIDE, 0.7)
    const leg = (x: number, y: number, lift: number, k: number, f: RGB, to = 0, r = 5) => before(p, q => { tube(q, [[x, y], [x + to * 0.4 - k, (y + foot) / 2 - lift], [x + to, foot - 5 - lift]], [r + 1, r, r - 0.6], round(f)); paw(q, x + to, foot - 1 - lift, k, f) })
    const tail = (at: Pt[]) => { const e = at[at.length - 1]; before(p, q => tube(q, at, [2.4, 1.6], round(HIDE))); before(p, q => { q.ellipse(e[0], e[1] + 1, 3, 4, ball(FLEECE, e[0], e[1] + 1, 3, 4)); thorn(q, [e[0], e[1] + 2], [e[0] + w, e[1] + 8], 4, FLEECE) }) }
    if (view === 'side') {
      tail([[10, 28 + d], [6, 33], [8 + w, 40], [7 - w, 47]])
      leg(23, 40, s < 0 ? 2 : 0, 1, dim, s * 5, 4.4); leg(56, 42, s > 0 ? 2 : 0, 1, dim, -s * 5, 4.6)
      before(p, q => { q.poly([[10, 24 + d], [18, 19 + d], [32, 21 + d], [52, 17 + d], [60, 30 + d], [56, 44 + d], [44, 45 + d], [30, 39 + d], [20, 42 + d], [9, 38 + d], [7, 30 + d]], (x, y) => (y < 25 + d ? lit(HIDE, 1.22) : y > 37 + d ? dim : x > 24 && x < 30 && (x + y) % 9 < 2 ? lit(HIDE, 0.8) : HIDE)) })
      leg(16, 36, s > 0 ? 2 : 0, 1, HIDE, -s * 5, 5); leg(50, 42, s < 0 ? 2 : 0, 1, HIDE, s * 5, 5)
      before(p, q => q.ellipse(54, 26 + d, 16, 19, ball(FLEECE, 54, 26 + d, 16, 19)))
      for (const [x, y, l, e, k] of [[42, 17, 18, -5, -1], [44, 24, 20, -4, 1], [67, 32, 18, 0, 1], [48, 27, 24, -3, -1], [63, 34, 19, 0, -1], [53, 30, 25, -1, 1], [58, 33, 21, 0, -1]]) lock(p, x, y + d, l, e + w, k)
      for (const [x, y, l, e, k] of [[48, 9, 17, -11, -1], [51, 8, 24, -9, 1], [54, 8, 27, -6, -1], [57, 9, 28, -3, 1], [60, 12, 26, 0, -1]]) lock(p, x, y + d, l, e + w, k)
      before(p, q => {
        // The head, with its mouth open as wide as it will go.
        const y = d + 1
        q.poly([[64, 26 + y], [79, 26 + y], [78, 32 + y + roar], [68, 34 + y + roar]], hex('#6e1d22')); q.poly([[68, 31 + y + roar], [76, 30 + y + roar], [76, 33 + y + roar], [68, 34 + y + roar]], hex('#dc7477'))
        q.poly([[62, 27 + y], [67, 32 + y], [70, 33 + y + roar], [78, 32 + y + roar], [79, 36 + y + roar], [74, 38 + y + roar], [63, 35 + y]], HIDE)
        q.poly([[61, 17 + y], [65, 13 + y], [70, 13 + y], [73, 17 + y], [80, 18 + y], [82, 21 + y], [81, 27 + y], [73, 27 + y], [68, 30 + y], [62, 30 + y]], (_, b) => (b < 17 + y ? lit(HIDE, 1.24) : HIDE)); q.poly([[74, 21 + y], [81, 21 + y], [81, 27 + y], [74, 27 + y]], hex('#e0b083')); q.poly([[78, 17 + y], [82, 18 + y], [83, 21 + y], [79, 21 + y]], INK)
      })
      for (const [x, y, h] of [[78, 28, 4], [73, 28, 3]]) thorn(p, [x + 0.5, y + d], [x + 0.5, y + h + d], 2.6, WHITE); thorn(p, [76, 34 + d + roar], [76, 30 + d + roar], 2.4, WHITE)
      p.rect(68, 18 + d, 5, 1, INK); p.rect(69, 19 + d, 3, 2, hex('#d6f0fa')); p.rect(71, 19 + d, 1, 2, INK)
      before(p, q => { q.ellipse(62, 14 + d, 2.8, 3.2, HIDE); q.ellipse(62, 15 + d, 1.4, 1.8, lit(HIDE, 0.55)) })
      for (const [x, y, l, k] of [[70, 38 + roar, 7, 1], [63, 22, 20, -1], [66, 34, 14, 1]]) lock(p, x, y + d, l, w * 0.6, k, 2.2); return
    }
    if (view === 'back') {
      leg(31, 42, s < 0 ? 2 : 0, 0, dim, -2); leg(57, 42, s > 0 ? 2 : 0, 0, dim, 2)
      before(p, q => q.ellipse(44, 24 + d, 20, 20, ball(FLEECE, 44, 24 + d, 20, 20))); for (const [u, v, l, e] of [[17, 18, 24, 5], [14, 22, 26, 4], [10, 26, 26, 3]]) for (const k of [-1, 1]) lock(p, 44 + k * u, v + d, l, k * e + w, k)
      before(p, q => { for (const k of [-1, 1]) { q.ellipse(44 + k * 11, 8 + d, 3.6, 4, HIDE) } }); for (const [u, v, l, e] of [[10, 9, 20, 9], [7, 7, 24, 8], [5, 6, 27, 6], [2.5, 5, 29, 2]]) for (const k of [-1, 1]) lock(p, 44 + k * u, v + d, l, k * e + w, k)
      before(p, q => { q.ellipse(44, 39 + d, 17, 15, ball(HIDE, 44, 39 + d, 17, 15)); q.line(44, 42 + d, 44, 52 + d, dim) })
      leg(34, 46, s > 0 ? 2 : 0, 0, HIDE, -1, 6.4); leg(54, 46, s < 0 ? 2 : 0, 0, HIDE, 1, 6.4)
      tail([[44, 32 + d], [47 + w, 38], [44 + w * 3, 46]]); return
    }
    // From the front it stands a little aslant, as it does in the painting: the long back runs off to one side.
    leg(16, 42, s > 0 ? 2 : 0, 0, dim, -1, 6); leg(28, 42, s < 0 ? 2 : 0, 0, lit(HIDE, 0.55), 0)
    before(p, q => { q.ellipse(26, 31 + d, 19, 13, ball(HIDE, 26, 31 + d, 19, 13)); q.ellipse(16, 35 + d, 11, 13, ball(HIDE, 16, 34 + d, 11, 13)); for (const x of [22, 28]) q.line(x, 22 + d, x - 4, 36 + d, lit(HIDE, 0.82)) })
    leg(67, 40, s > 0 ? 3 : 0, 0, lit(HIDE, 0.86), 1, 6); leg(36, 42, s < 0 ? 3 : 0, 0, HIDE, 0, 6)
    before(p, q => q.ellipse(51, 25 + d, 21, 21, ball(FLEECE, 51, 25 + d, 21, 21)))
    for (const [u, v, l, e] of [[18, 18, 27, 5], [15, 24, 28, 3], [11, 28, 27, 2]]) for (const k of [-1, 1]) lock(p, 51 + k * u, v + d, l, k * e + w, k, 2.6)
    for (const [x, l, k] of [[46, 17, -1], [56, 17, 1]]) lock(p, x, 38 + d, l, w * 0.6, k, 2.6)
    for (const [u, v, l, e] of [[7, 5, 18, 14], [10, 9, 24, 9], [11, 13, 28, 5], [10, 20, 27, 2]]) for (const k of [-1, 1]) lock(p, 51 + k * u, v + d, l, k * e + w, k, 2.6)
    before(p, q => q.ellipse(51, 8 + d, 11, 5, (x, y) => ((x * 3 + y) % 7 < 1 ? FOLD : y < 9 + d ? CURL : FLEECE)))
    before(p, q => { for (const k of [-1, 1]) { q.ellipse(51 + k * 10, 12 + d, 2.8, 2.8, HIDE); q.ellipse(51 + k * 10, 13 + d, 1.4, 1.4, lit(HIDE, 0.55)) } })
    before(p, q => {
      const y = 12 + d
      q.poly([[44, y + 1], [48, y - 2], [54, y - 2], [58, y + 1], [60, y + 8], [59, y + 15], [57, y + 24 + roar], [53, y + 27 + roar], [49, y + 27 + roar], [45, y + 24 + roar], [43, y + 15], [42, y + 8]], (x, b) => (b < y + 2 ? lit(HIDE, 1.24) : x > 56 ? lit(HIDE, 0.8) : HIDE))
      q.poly([[45, y + 14], [57, y + 14], [56, y + 22 + roar], [53, y + 25 + roar], [49, y + 25 + roar], [46, y + 22 + roar]], hex('#6e1d22')); q.ellipse(51, y + 22 + roar, 3.4, 3, hex('#dc7477'))
      q.poly([[48, y + 7], [54, y + 7], [59, y + 12], [58, y + 16], [53, y + 17], [51, y + 15], [49, y + 17], [44, y + 16], [43, y + 12]], hex('#e0b083')); q.poly([[47, y + 8], [55, y + 8], [52, y + 12], [50, y + 12]], INK); q.rect(50.5, y + 12, 1, 3, INK)
    })
    for (const k of [-1, 1]) { const x = 51 + k * 5; p.rect(x - 2, 16 + d, 5, 1, INK); p.rect(x - 1.5, 17 + d, 3, 2, hex('#d6f0fa')); p.rect(x - 0.5, 17 + d, 1, 2, INK); thorn(p, [51 + k * 4, 28 + d], [51 + k * 4, 33 + d], 2.8, WHITE); thorn(p, [51 + k * 3, 37 + d + roar], [51 + k * 3, 33 + d + roar], 2.4, WHITE) }
    lock(p, 48, 39 + d + roar, 9, -1, -1, 2.2); lock(p, 54, 39 + d + roar, 9, 1, 1, 2.2); lock(p, 51, 39 + d + roar, 12, 0, 1, 2.2)
  } },

  /** The god of the sea, head and shoulders above the clouds she rises from: a bone-white mask streaked with red between two tall fins, crab claws for curls, coral tentacles about her shoulders, a two-tined spear, and the night full of stars wherever a shadow falls on her. */
  thassaGodOfTheSea: { w: 112, h: 112, body: 43, glow: 0.14, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', e = back ? -1 : 1, cx = 54, d = 11 + [0, 1, 0, -1][step % 4], w = [0, 2, 0, -2][step % 4], stars = night(step), X = (u: number) => cx + e * u, at = (pts: number[][]): Pt[] => pts.map(([u, v]) => [X(u), v + d])
    const tent = (pts: number[][], thick: number[], k = 1, f = 1) => before(p, q => tube(q, at(pts), thick, arm(step, k * e, f)))
    const shaft = (a: Pt, b: Pt) => before(p, q => {
      const n = Math.hypot(b[0] - a[0], b[1] - a[1]), c = (b[0] - a[0]) / n, s = (b[1] - a[1]) / n, P = (u: number, v: number): Pt => [b[0] + c * u - s * v, b[1] + s * u + c * v], edge = e
      bar(q, a, b, 5, stars, 5.6); bar(q, [a[0] + s * 2 * edge, a[1] - c * 2 * edge], [b[0] + s * 2 * edge, b[1] - c * 2 * edge], 2, CORAL)
      for (const k of [-1, 1]) { q.poly([P(-3, 0), P(-1, k * 4), P(5, k * 8), P(12, k * 8.4), P(21, k * 6), P(13, k * 4.4), P(6, k * 3.6), P(2, 0)], stars); const r = [P(-1, k * 4), P(5, k * 8), P(12, k * 8.4), P(20, k * 6)]; r.forEach((m, i) => { if (i) bar(q, r[i - 1], m, 1.6, CORAL) }) }
    })
    // A hand like a crab's: long black fingers and one red.
    const claw = (x: number, y: number, k: number) => before(p, q => { q.ellipse(x, y, 3.4, 3.6, hex('#3a2440')); for (const [u, v, a, b] of [[-3, -1, -6, -8], [-1, -3, -3, -12], [1, -3, 1, -12]]) { bar(q, [x + k * u, y + v], [x + k * a, y + b + w * 0.4], 2.6, hex('#2b2140'), 1.2) } tube(q, [[x + k * 3, y + 1], [x + k * 6, y - 3], [x + k * 5, y - 8 + w * 0.3]], [1.8, 0.8], () => CORAL) })
    const limb = (pts: number[][], f = 1) => before(p, q => tube(q, at(pts), [4, 3.4, 3], (t, a, s, x, y) => (a * e > 0.25 || t > 0.72 ? stars(x, y) : lit(BONE, f * (s < -0.2 ? 1.1 : 0.9)))))
    const loops = () => {
      before(p, q => { for (const [u, v, a, b] of [[38, 98, 20, 84], [40, 100, 26, 92]]) bar(q, [X(u), v], [X(a), b + w * 0.5], 6, hex('#8a6ac2'), 1) })
      before(p, q => tube(q, [[X(17), 103], [X(20), 93 + w * 0.4], [X(29), 84 + w * 0.6], [X(39), 86 + w * 0.4], [X(42), 96], [X(40), 103]], [4.6, 5.4, 5, 4], arm(step, e)))
      before(p, q => { q.poly([[X(36), 85 + w * 0.5], [X(40), 74 + w * 0.5], [X(43), 79 + w * 0.5], [X(51), 72 + w * 0.5], [X(49), 82 + w * 0.5], [X(44), 90 + w * 0.4]], CORAL); for (const [a, b] of [[40, 76], [50, 74], [48, 82]]) q.line(X(39), 85 + w * 0.5, X(a), b + w * 0.5, lit(CORAL, 0.66)) })
    }
    // The tall fins on her head: red ribs with skin the color of bone between them.
    const fin = (x: number, y: number, k: number, z = 1) => before(p, q => { q.poly([[x, y], [x + k * 1 * z, y - 12 * z], [x + k * 9 * z, y - 21 * z], [x + k * 9 * z, y - 14 * z], [x + k * 13 * z, y - 12 * z], [x + k * 11 * z, y - 7 * z], [x + k * 14 * z, y - 4 * z], [x + k * 5 * z, y + 2]], (a, b) => (Math.sin(Math.atan2(y - b, (a - x) * k + 2) * 15) > 0.5 ? lit(BONE, 0.74) : BONE)); tube(q, [[x, y + 1], [x + k * 0.5 * z, y - 11 * z], [x + k * 4 * z, y - 17 * z], [x + k * 10 * z, y - 22 * z]], [2.2, 1.7, 1.3, 0.7], () => CORAL); bar(q, [x + k * 2, y], [x + k * 13 * z, y - 11 * z], 1.6, CORAL) })
    // Crab claws, curled up like hair.
    const crab = (x: number, y: number, k: number, f = 1) => before(p, q => { tube(q, [[x - k * 7, y + 6], [x - k * 1, y + 6], [x + k * 2, y + 2]], [2.6, 3.6], (t, a, _, u, v) => (a > 0.4 && t < 0.8 ? stars(u, v) : lit(CORAL, f))); tube(q, [[x + k * 2, y + 2], [x + k * 8, y], [x + k * 9, y - 5], [x + k * 5, y - 9 + w * 0.3]], [3.4, 2.8, 2.2, 0.6], (_, __, s) => lit(CORAL, s < -0.2 ? 1.25 : f)); tube(q, [[x + k * 1, y], [x, y - 4], [x + k * 2, y - 8 - w * 0.3]], [2.4, 1.8, 0.6], () => lit(CORAL, 0.78 * f)) })
    const hair = () => before(p, q => { tube(q, at([[0, 24], [10, 38], [14, 54], [9 + w * 0.5, 70], [15 + w, 80]]), [9, 9, 7, 1.5], (_, __, ___, x, y) => stars(x, y)); tube(q, at([[-2, 24], [-9, 34], [-10, 44]]), [8, 2], (_, __, ___, x, y) => stars(x, y)) })
    const hips = () => {
      before(p, q => q.poly(at([[-10, 62], [9, 62], [13, 76], [12, 98], [-20, 98], [-14, 78]]), (x, y) => { const t = y - 74 - d + Math.sin(x * 0.9) * 2.4; return t > 2 ? stars(x, y) : t > -2 ? hex('#5a3a78') : lit(CORAL, x * e < cx * e - 4 ? 1.1 : 0.82) }))
      before(p, q => { for (const [u, v, a, b] of [[9, 65, 19, 79], [7, 68, 13, 83], [-9, 66, -19, 82]]) q.poly(at([[u - 4, v - 3], [u + 2, v - 2], [a, b + w * 0.4], [(u + a) / 2 - 3, (v + b) / 2 + 1]]), (x, y) => ((x * 2 + y) % 7 < 2 ? lit(CORAL, 0.68) : lit(CORAL, 0.95))) })
    }
    const torso = () => before(p, q => {
      q.poly(at([[-13, 41], [13, 41], [12, 48], [8, 55], [10, 66], [3, 70], [-9, 68], [-8, 56], [-12, 49]]), (x, y) => { const u = (x - cx) * e; return u > 6.5 + Math.sin(y * 0.7) || u < -10 ? stars(x, y) : u > 2 ? lit(BONE, 0.84) : BONE })
      if (back) { for (let i = 0; i < 6; i++) q.rect(cx - 1, 45 + i * 4 + d, 2, 2, lit(BONE, 0.66)); return }
      q.poly(at([[-12, 46], [0, 48], [12, 46], [10, 53], [4, 55], [0, 52], [-5, 55], [-11, 53]]), stars); q.line(X(-2), 57 + d, X(-3), 65 + d, lit(BONE, 0.72)); for (const [u, v] of [[-6, 59], [2, 60], [-6, 64]]) q.rect(X(u), v + d, 2, 1, lit(BONE, 0.62))
      q.poly(at([[-9, 68], [-6, 62], [-4, 68], [-1, 64], [2, 69], [6, 62], [9, 67], [3, 72]]), CORAL)
    })
    const puff = (): [number, number, number][] => [[X(-28), 105, 6], [X(-20) - w * 0.4, 101, 8], [X(-8), 103, 8.5], [X(4) + w * 0.4, 102, 9], [X(15), 104, 7.5], [X(25) + w * 0.4, 104, 7], [X(36), 105, 6.5], [X(45), 106, 4]]
    if (side) {
      const S: [number, number, number][] = [[14, 105, 5.5], [23, 105, 6], [34 - w * 0.4, 102, 8], [47, 103, 9], [61 + w * 0.4, 102, 9], [73, 105, 6]]
      // Her tail comes up out of the clouds again behind her.
      before(p, q => { for (const b of [82, 90]) bar(q, [17, 100], [33, b + w * 0.5], 6, hex('#8a6ac2'), 1) }); before(p, q => tube(q, [[36, 103], [33, 93 + w * 0.4], [24, 85 + w * 0.6], [15, 89 + w * 0.4], [14, 103]], [4.4, 5, 4.6, 4], arm(step, -1))); before(p, q => { q.poly([[18, 88 + w * 0.5], [14, 76 + w * 0.5], [11, 81 + w * 0.5], [3, 75 + w * 0.5], [6, 86 + w * 0.5], [11, 94 + w * 0.4]], CORAL); for (const [a, b] of [[14, 78], [4, 77], [7, 86]]) q.line(15, 88 + w * 0.5, a, b + w * 0.5, lit(CORAL, 0.66)) })
      shaft([62, 100], [89, 27 + d]); tent([[2, 42], [16, 48], [25, 46]], [3.6, 3], 1, 0.9)
      before(p, q => { tube(q, [[50, 24 + d], [38, 36 + d], [38, 52 + d], [35 + w * 0.5, 74], [40 + w, 86]], [9, 9, 7, 1.5], (_, __, ___, x, y) => stars(x, y)) })
      before(p, q => q.poly([[46, 62 + d], [60, 62 + d], [63, 76 + d], [64, 104], [42, 104], [43, 78 + d]], (x, y) => { const t = y - 74 - d + Math.sin(x * 0.9) * 2.4; return t > 2 ? stars(x, y) : t > -2 ? hex('#5a3a78') : CORAL })); before(p, q => { for (const [u, v, a, b] of [[48, 66, 37, 80], [53, 68, 49, 84], [58, 66, 66, 80]]) q.poly([[u - 3, v - 3 + d], [u + 3, v - 3 + d], [a, b + d]], (x, y) => ((x * 2 + y) % 7 < 2 ? lit(CORAL, 0.68) : CORAL)) })
      before(p, q => { q.poly([[46, 42 + d], [60, 41 + d], [64, 48 + d], [58, 55 + d], [61, 66 + d], [54, 70 + d], [46, 67 + d], [49, 56 + d]], (x, y) => (x < 50 + Math.sin(y * 0.7) ? stars(x, y) : x > 58 ? lit(BONE, 1.08) : BONE)); q.poly([[50, 46 + d], [63, 45 + d], [63, 51 + d], [56, 54 + d], [49, 52 + d]], stars) })
      tent([[-4, 36], [-15, 38], [-19, 48], [-10, 55], [-4, 50]], [3.6, 4.4, 3.6, 1.2], -1)
      // Her face in profile, hard as a shell.
      fin(56, 15 + d, -1, 0.66); before(p, q => { q.ellipse(55, 25 + d, 9, 10, (x, y) => stars(x, y)); q.poly([[53, 15 + d], [62, 14 + d], [66, 19 + d], [66, 23 + d], [69, 27 + d], [66, 29 + d], [66, 32 + d], [62, 37 + d], [56, 34 + d], [53, 26 + d]], (x, y) => (x < 57 || y > 33 + d ? lit(BONE, 0.8) : lit(BONE, 1.12))) })
      p.line(61, 14 + d, 64, 20 + d, CORAL); p.line(57, 15 + d, 59, 21 + d, CORAL); p.line(59, 28 + d, 57, 33 + d, CORAL); p.line(62, 28 + d, 61, 34 + d, CORAL); p.rect(61, 23 + d, 4, 2, hex('#3f7fe0')); p.rect(63, 23 + d, 2, 1, hex('#bfe4ff')); p.rect(60, 22 + d, 5, 1, hex('#3a2440')); p.rect(64, 32 + d, 2, 1, hex('#4a2c3c'))
      crab(47, 21 + d, -1); fin(55, 14 + d, -1)
      tent([[-10, 36], [-2, 41], [9, 38], [17, 41], [15, 50], [7, 53]], [3.4, 4.4, 3.8, 1.2], 1)
      before(p, q => { q.ellipse(78, 44 + d, 3.6, 3.6, hex('#2b2140')); q.rect(76, 42 + d, 5, 1, hex('#5b4a86')); q.rect(77, 45 + d, 5, 1, hex('#5b4a86')) })
      limb([[-5, 45], [-17, 58], [-25, 52]]); before(p, q => tube(q, [[30, 54 + d], [25, 46 + d], [23, 38 + d]], [3.4, 2.8], (_, a, __, x, y) => (a > 0.3 ? CORAL : stars(x, y)))); claw(23, 35 + d, 1)
      clouds(p, S); return
    }
    loops(); if (!back) hair()
    const spear = () => shaft([X(4), 100], [X(36), 27 + d])
    spear()
    const arms = () => {
      limb([[11, 44], [21, 50], [29, 42]], 0.95); before(p, q => { q.ellipse(X(29), 41 + d, 4, 3.8, hex('#2b2140')); for (const v of [39, 41, 43]) q.rect(X(29) - 3, v + d, 6, 1, hex('#5b4a86')) })
      limb([[-11, 44], [-20, 57], [-27, 51]]); before(p, q => tube(q, at([[-26, 53], [-31, 46], [-33, 38]]), [3.4, 2.8], (_, a, __, x, y) => (a * e > 0.3 ? CORAL : stars(x, y)))); claw(X(-33), 35 + d, e)
    }
    if (back) arms()
    hips(); torso(); if (!back) arms()
    const head = () => {
      fin(X(-4), 14 + d, -e); fin(X(5), 14 + d, e); crab(X(-13), 20 + d, -e); crab(X(13), 20 + d, e, 0.9)
      if (back) { before(p, q => q.ellipse(cx, 25 + d, 10, 11, (x, y) => stars(x, y))); hair(); return }
      before(p, q => {
        q.poly(at([[-3, 11], [0, 7], [3, 11]]), CORAL)
        q.poly(at([[-8, 13], [-4, 10], [5, 10], [9, 13], [10, 19], [8, 28], [4, 35], [1, 37], [-3, 35], [-7, 28], [-9, 19]]), x => (x < cx - 5 ? lit(BONE, 1.15) : x > cx + 5 ? lit(BONE, 0.78) : lit(BONE, 1.05)))
        for (const k of [-1, 1]) { q.line(cx + k * 2, 11 + d, cx + k * 3, 17 + d, CORAL); q.line(cx + k * 5, 11 + d, cx + k * 7, 18 + d, CORAL); q.line(cx + k * 7, 25 + d, cx + k * 4, 32 + d, CORAL); q.line(cx + k * 4, 26 + d, cx + k * 3, 29 + d, CORAL); const x = cx + (k < 0 ? -7 : 3); q.rect(x, 19 + d, 5, 1, hex('#3a2440')); q.rect(x + (k < 0 ? -1 : 5), 18 + d, 1, 1, hex('#3a2440')); q.rect(x, 20 + d, 5, 3, hex('#2f63d6')); q.rect(x + 1, 20 + d, 2, 2, hex('#dff4ff')); q.rect(x + 1, 23 + d, 3, 1, hex('#8a5a62')) }
        q.rect(cx - 0.5, 18 + d, 2, 8, hex('#8fb7dd')); q.rect(cx - 1, 26 + d, 3, 1, lit(BONE, 0.6)); q.rect(cx - 2, 31 + d, 5, 1, hex('#4a2c3c')); q.rect(cx, 32 + d, 1, 4, hex('#5f8fce'))
      })
    }
    if (!back) tent([[-15, 32], [-4, 36], [10, 34], [20, 30], [27, 35], [22 + w * 0.4, 44]], [3, 4.4, 4, 1.6], 1, 0.85)
    head()
    tent([[-3, 40], [-16, 38], [-24, 45], [-22, 55], [-13 + w * 0.5, 58], [-11, 52]], [4, 4.6, 4, 1.2], -1)
    if (back) tent([[-8, 38], [6, 40], [20, 36], [26, 42], [20 + w * 0.5, 50]], [4, 4.6, 1.4], 1)
    else tent([[20, 38], [8, 40], [1, 46], [4, 55], [13 + w * 0.5, 55], [15, 49]], [4, 4.8, 4, 1.2], -1)
    clouds(p, puff())
  } },

  /** A red dragon like a great snake, blotched with black, its back bent in a bow: leather wings that hang from long hooked arms, little legs that dangle, a tuft on its tail, and out of a head that is all black thorns comes forked lightning. */
  stormbreathDragon: { w: 124, h: 90, body: 43, flies: true, glow: 0.1, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', up = [0, 4, 0, -6][step % 4], d = [0, 1, 0, -1][step % 4], w = [0, 2, 0, -2][step % 4]
    const quills = (q: Pixels, at: Pt[], k: number, from: number, to: number, long: number) => { const c = curve(at), n = c.length - 1; for (let i = Math.max(1, Math.floor(n * from)); i < n * to; i += 2) { const a = c[i - 1], b = c[i + 1], l = Math.hypot(b[0] - a[0], b[1] - a[1]) || 1, u = (b[0] - a[0]) / l, v = (b[1] - a[1]) / l, m = long * (i % 4 < 2 ? 1 : 0.7); thorn(q, c[i], [c[i][0] + k * v * m - u * 3, c[i][1] - k * u * m - v * 3], 3, SOOT) } }
    const tuft = (q: Pixels, [x, y]: Pt, k: number) => { for (const [u, v] of [[-5, -5], [0, -9], [5, -8], [8, -3], [-6, 0]]) thorn(q, [x, y + 2], [x + k * u, y + v], 3, (_, b) => (b < y - 4 ? lit(RED, 0.8) : SCAB)) }
    const foot = (x: number, y: number, k: number, f: number) => before(p, q => { tube(q, [[x, y], [x + k * 4, y + 7 - w * 0.5], [x + k * 2, y + 14 - w * 0.5]], [3, 1.9, 1.5], (_, __, s) => lit(s > 0.3 ? SCAB : RED, f)); for (const u of [-3, 0, 3]) thorn(q, [x + k * 2, y + 14 - w * 0.5], [x + k * 2 + u + k, y + 19 - w * 0.5], 1.8, SOOT) })
    if (side) {
      before(p, q => rags(q, [52, 32 + d], [85, 20 - up * 0.6], [[30, 12 - up * 0.5], [22, 22 - up * 0.3], [32, 34]], 0.72, 1))
      const spine: Pt[] = [[90, 46 + d], [80, 52 + d], [71, 44 + d], [62, 33 + d], [49, 30 + d], [38, 39 + d], [36, 53], [44, 65], [56, 71 + w * 0.3], [54, 80], [68, 84], [84, 81 + w * 0.3], [91, 73 + w]]
      before(p, q => { quills(q, spine, -1, 0.02, 0.4, 6); tuft(q, [91, 74 + w], 1) })
      foot(55, 38 + d, 1, 0.7)
      before(p, q => tube(q, spine, [5, 5, 6.2, 7.4, 8, 8.2, 8.4, 8.6, 8, 6.4, 4.4, 2.8, 1.6], blotched))
      foot(61, 36 + d, 1, 1); foot(47, 68, -1, 0.9)
      // The head: a black snout with a hooked lip, whiskers of thorn streaming off it, and a light in its throat.
      const hx = 92, hy = 44 + d, g = step % 2
      before(p, q => { for (const [u, v, a, b] of [[-4, -3, -17, -9], [-2, -5, -11, -13], [2, -5, -4, -12], [-5, 0, -19, -2], [-4, 4, -16, 8], [-1, 6, -10, 15], [3, 8, -2, 18]]) thorn(q, [hx + u, hy + v], [hx + a, hy + b + w * 0.3], 3.6, SOOT) })
      before(p, q => {
        q.poly([[hx, hy], [hx + 15, hy + 1], [hx + 12, hy + 9 + g], [hx + 3, hy + 9]], SPARK); q.ellipse(hx + 8, hy + 4, 4, 3, BOLT)
        q.poly([[hx - 5, hy + 4], [hx + 2, hy + 6], [hx + 8, hy + 10 + g], [hx + 14, hy + 9 + g], [hx + 11, hy + 14 + g], [hx + 3, hy + 13], [hx - 4, hy + 9]], SOOT)
        q.poly([[hx - 7, hy + 5], [hx - 6, hy - 5], [hx, hy - 7], [hx + 8, hy - 5], [hx + 16, hy - 4], [hx + 20, hy], [hx + 18, hy + 3], [hx + 14, hy + 1], [hx + 3, hy + 3], [hx, hy + 6]], (_, y) => (y < hy - 3 ? hex('#6a3a3c') : y < hy ? hex('#472529') : SOOT))
      })
      for (const u of [12, 7]) thorn(p, [hx + u, hy + 2], [hx + u, hy + 5], 2, WHITE); p.rect(hx + 1, hy - 3, 4, 2, INK); p.rect(hx + 2, hy - 3, 3, 1, SPARK)
      before(p, q => rags(q, [47, 33 + d], [78, 9 - up * 0.3], [[14, 9 - up * 0.9], [3, 21 - up * 0.9], [7, 36 - up * 0.6], [22, 43 - up * 0.3], [34, 42]], 1, 1)); return
    }
    const cx = 62, e = back ? -1 : 1, X = (u: number) => cx + e * u
    const wings = () => { for (const k of [-1, 1]) before(p, q => rags(q, [cx + k * 6, 38 + d], [cx + k * 27, 12 - up * 0.5], [[cx + k * 52, 16 - up], [cx + k * 58, 31 - up * 0.9], [cx + k * 49, 42 - up * 0.6], [cx + k * 35, 50 - up * 0.3], [cx + k * 17, 52]], k < 0 ? 1 : 0.86, k)) }
    const low: Pt[] = [[X(0), 38 + d], [X(7), 50 + d], [X(2), 63], [X(-9), 70], [X(-4), 80], [X(10), 83], [X(25), 80 + w * 0.3], [X(31), 71 + w]]
    if (!back) wings()
    before(p, q => tuft(q, [X(31), 72 + w], e)); before(p, q => { if (back) quills(q, low, 1, 0, 0.7, 6); tube(q, low, [8, 9, 8.4, 7.4, 5.6, 3.8, 2.6, 1.4], blotched) })
    for (const k of [-1, 1]) foot(cx + k * 9, 46 + d, k, k < 0 ? 1 : 0.85); foot(X(-8), 69, -e, 0.9)
    if (back) {
      const up2: Pt[] = [[cx, 44 + d], [cx + 2, 32 + d], [cx, 21 + d], [cx - 1, 13 + d]]
      before(p, q => { for (const [u, v] of [[-10, -3], [-7, -9], [7, -9], [10, -3], [-10, 5], [10, 5], [0, -11]]) thorn(q, [cx - 1, 14 + d], [cx - 1 + u, 14 + v + d], 4, SOOT); q.ellipse(cx - 1, 14 + d, 5.4, 6, ball(hex('#472529'), cx - 1, 14 + d, 6, 6)) })
      before(p, q => tube(q, up2, [8, 7, 6, 4.6], blotched)); before(p, q => { for (let i = 0; i < 6; i++) thorn(q, [cx + 1, 46 - i * 5 + d], [cx + (i % 2 ? 4 : -3), 39 - i * 5 + d], 4, SOOT) }); wings(); before(p, q => { for (let i = 0; i < 3; i++) thorn(q, [cx, 46 - i * 5 + d], [cx + (i % 2 ? 3 : -3), 38 - i * 5 + d], 4, SOOT) }); return
    }
    // Seen from before, the neck goes up, over and down again, and the head hangs from the bow of it.
    before(p, q => { for (const u of [-8, -4, 0, 4, 8]) thorn(q, [cx + u * 0.8, 18 + d], [cx + u * 1.5, 7 + Math.abs(u) * 0.5 + d], 3.6, SOOT); tube(q, [[cx - 2, 42 + d], [cx - 6, 28 + d], [cx, 19 + d], [cx + 5, 26 + d], [cx, 36 + d]], [8, 7.6, 7, 6], blotched) })
    const hy = 35 + d, g = step % 2
    before(p, q => { for (const k of [-1, 1]) for (const [u, v, a, b] of [[5, -6, 10, -17], [7, -3, 17, -11], [8, 1, 19, -2], [7, 5, 17, 8], [5, 9, 12, 17]]) thorn(q, [cx + k * u, hy + v], [cx + k * a, hy + b + w * 0.3], 3.6, SOOT) })
    before(p, q => {
      q.poly([[cx - 8, hy], [cx + 8, hy], [cx + 7, hy + 11 + g], [cx + 3, hy + 17 + g], [cx - 3, hy + 17 + g], [cx - 7, hy + 11 + g]], SOOT); q.poly([[cx - 5, hy + 4], [cx + 5, hy + 4], [cx + 5, hy + 10 + g], [cx + 2, hy + 15 + g], [cx - 2, hy + 15 + g], [cx - 5, hy + 10 + g]], SPARK); q.ellipse(cx, hy + 9 + g, 3, 4, BOLT)
      q.poly([[cx - 8, hy], [cx - 7, hy - 7], [cx - 3, hy - 9], [cx + 3, hy - 9], [cx + 7, hy - 7], [cx + 8, hy], [cx + 5, hy + 6], [cx + 2, hy + 7], [cx - 2, hy + 7], [cx - 5, hy + 6]], (x, y) => (y < hy - 6 || Math.abs(x + 0.5 - cx) < 2 ? hex('#6a3a3c') : hex('#472529')))
    })
    for (const k of [-1, 1]) { p.poly([[cx + k * 2, hy], [cx + k * 7, hy - 4], [cx + k * 7, hy]], INK); p.rect(cx + k * 5 - 1, hy - 2, 3, 1, SPARK); p.rect(cx + k * 2 - 0.5, hy + 4, 1, 1, INK); thorn(p, [cx + k * 4, hy + 6], [cx + k * 4, hy + 10], 2.2, WHITE); thorn(p, [cx + k * 3, hy + 15 + g], [cx + k * 3, hy + 12 + g], 2, WHITE) }
  }, spark(p, view, step) {
    const d = [0, 1, 0, -1][step % 4]; if (view === 'back') return
    if (view === 'side') { const at: Pt = [104, 50 + d]; fork(p, at, -0.35, 20, step, 1, 1); fork(p, at, 1.25, 34, step, 3); fork(p, at, 0.45, 20, step, 5, 1); p.ellipse(103, 49 + d, 2.6, 2, WHITE); return }
    const at: Pt = [62, 47 + d]; fork(p, at, 1.05, 32, step, 2); fork(p, at, 2.1, 32, step, 4); p.ellipse(62, 46 + d, 2.4, 2.6, WHITE)
  } },

  /** Five heads like horned vultures on a beast built like a bear: charcoal necks as thick as trees with flame-colored sails down their backs, a chest hung with rows of scales, black spikes at its elbows, tan haunches, and a tail that ends in a fin. */
  polukranosWorldEater: { w: 124, h: 98, body: 37, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', foot = 96, s = legs(step), d = sink(step), sway = (i: number) => Math.round(Math.sin(step * 1.57 + i * 1.9) * 1.8), gape = (i: number) => [1, 3, 1, 0][(step + i) % 4]
    const leg = (x: number, y: number, to: number, lift: number, k: number, r: number, f: RGB, o = -1) => before(p, q => {
      const b = foot - lift, kx = x + to * 0.3 - k * 4, ky = (y + b) / 2
      for (const [u, v] of [[6, -9], [8, -4], [8, 1], [6, 6]]) thorn(q, [kx + o * r * 0.5, ky + v * 0.7], [kx + o * (u + r), ky + v - 4], 4, CLAW)
      tube(q, [[x, y], [kx, ky], [x + to, b - 5]], [r + 2, r + 0.5, r - 1], round(f)); q.ellipse(x + to + k * 2, b - 4, r + 2, 4.6, ball(f, x + to + k * 2, b - 4, r + 2, 5)); for (const u of [-5, 0, 5]) thorn(q, [x + to + k * 2 + u, b - 4], [x + to + k * 4 + u * 1.3, b + 0.5], 3.6, CLAW)
    })
    const plates = (q: Pixels, x0: number, x1: number, y0: number, rows: number, bend: number) => { for (let j = 0; j < rows; j++) for (let x = x0 + (j % 2) * 2.5; x < x1; x += 5) { const t = (x - (x0 + x1) / 2) / ((x1 - x0) / 2), y = y0 + j * 5 - t * t * bend + d; q.poly([[x - 2.5, y], [x + 2.5, y], [x + 2, y + 3], [x, y + 6.5], [x - 2, y + 3]], (a, b) => (b < y + 1 ? lit(COAL, 0.6) : a > x ? hex('#8a5f3c') : j === rows - 1 ? CREAM : hex('#b98652'))) } }
    const tail = (at: Pt[], k: number) => before(p, q => { const e = at[at.length - 1]; q.poly([[e[0] - k * 2, e[1] + 4], [e[0] - k * 11, e[1] - 3], [e[0] - k * 5, e[1] - 4], [e[0] - k * 3, e[1] - 8], [e[0] + k * 3, e[1] - 2], [e[0] + k * 2, e[1] + 6]], SAIL); tube(q, at, [6, 4, 3, 2], (t, a, sh) => (a * k < -0.45 && t > 0.45 ? SAIL : sh > 0.4 ? lit(TAN, 0.75) : sh < -0.3 ? CREAM : TAN)) })
    const BROWN = hex('#85664b'), DUSK = hex('#4a4440'), GRAY = hex('#6a625b')
    if (side) {
      const A: Pt[] = [[44, 52], [33, 38], [25, 27 + sway(0) * 0.5], [15, 27 + sway(0)], [12, 35 + sway(0)]], B: Pt[] = [[70, 46], [74, 27], [84, 15], [94, 12 + sway(3)]], C: Pt[] = [[62, 58 + d], [70, 40 + d], [82, 31], [93, 34 + sway(2)]], D: Pt[] = [[72, 66 + d], [84, 62], [96, 61 + sway(4)]], E: Pt[] = [[62, 60 + d], [53, 38 + d], [56, 22 + d], [67, 21 + sway(1)], [71, 36 + sway(1)]]
      tail([[22, 66 + d], [12, 62], [9, 50], [13 + sway(2), 42]], 1)
      neck(p, B, [9, 7, 5.5], 1, 0.9, 6); beak(p, B[3], -0.05, 1, 0.86, gape(3), BROWN)
      neck(p, A, [9, 8, 6.5, 5.5], -1, 0.4, 8); beak(p, A[4], -0.9, -1, 0.8, gape(0), DUSK)
      leg(36, 72, -s * 5, s < 0 ? 3 : 0, 1, 6, lit(TAN, 0.66)); leg(82, 70, s * 6, s > 0 ? 3 : 0, 1, 7, lit(COAL, 0.72))
      neck(p, D, [9, 7, 5.5], 1, 0.3, 5); beak(p, D[2], -0.25, 1, 0.84, gape(4), GRAY)
      before(p, q => { q.ellipse(36, 67 + d, 21, 16, (x, y) => { const t = (x - 36) * 0.02 + (y - 67 - d) / 16; return t < -0.5 ? CREAM : t > 0.5 ? lit(TAN, 0.72) : (x * 3 + y * 5) % 23 === 0 ? lit(TAN, 0.84) : TAN }); q.ellipse(66, 62 + d, 24, 19, (x, y) => { const t = (y - 62 - d) / 19; return x < 50 && (x + y) % 2 ? TAN : t > 0.45 ? lit(COAL, 0.66) : t < -0.4 ? SMOKE : COAL }); plates(q, 56, 88, 66, 3, 5) })
      neck(p, C, [13, 10, 8], 1, 0.75, 8); beak(p, C[3], -0.25, 1, 1.15, gape(2), BROWN)
      leg(28, 72, s * 5, s > 0 ? 3 : 0, 1, 7.4, TAN)
      neck(p, E, [13, 10.5, 9, 7], 1, 0.35, 8); beak(p, E[4], -1, 1, 1.25, gape(1), DUSK)
      leg(56, 70, -s * 6, s < 0 ? 3 : 0, 1, 8.6, hex('#8d6a4a')); return
    }
    const cx = 62, e = back ? -1 : 1, X = (u: number) => cx + e * u, at = (i: number, pts: number[][]): Pt[] => pts.map(([u, v], j) => [X(u), v + (j === pts.length - 1 ? sway(i) : j ? sway(i) * 0.5 : d)])
    const A = at(0, [[-12, 58], [-27, 44], [-34, 32], [-43, 34]]), B = at(3, [[6, 50], [13, 30], [22, 16], [33, 14]]), C = at(2, [[12, 58], [26, 40], [35, 34], [42, 39]]), D = at(4, [[16, 66], [30, 62], [39, 63]]), E = at(1, [[-3, 52], [-10, 36], [-6, 22], [1, 24]])
    const outer = () => { neck(p, B, [10, 8, 5.6], e, 0.85, 6); beak(p, B[3], -0.05, e, 0.9, gape(3), BROWN); neck(p, A, [11, 9, 6.4], -e, 0.4, 8); beak(p, A[3], -0.6, -e, 0.95, gape(0), DUSK); neck(p, D, [9, 7, 5.5], e, 0.3, 5); beak(p, D[2], -0.3, e, 0.84, gape(4), GRAY) }
    const right = () => { neck(p, C, [13, 10, 7.6], e, 0.75, 8); beak(p, C[3], -0.45, e, 1.1, gape(2), BROWN) }
    if (back) {
      outer(); right(); neck(p, E, [14, 12, 9], e, 0.4, 8)
      before(p, q => { const [x, y] = E[3]; for (const k of [-1, 1]) for (const [u, v, a, b] of [[3, -3, 12, -13], [5, 0, 16, -4], [5, 4, 12, 7]]) thorn(q, [x + k * u, y + v], [x + k * a, y + b], 4, SMOKE); q.ellipse(x, y, 7.4, 8, ball(DUSK, x, y, 7.4, 8)) })
      before(p, q => { const c = curve(E); c.forEach((m, i) => { if (i > 3 && i < c.length - 1) thorn(q, [m[0], m[1] + 3], [m[0] + (i % 4 < 2 ? 2 : -2), m[1] - 6], 5, i % 4 < 2 ? SAIL : SALMON) }) })
      for (const k of [-1, 1]) leg(cx + k * 23, 68, 0, s * k > 0 ? 0 : 3, k, 7, lit(COAL, 0.8), k)
      before(p, q => q.ellipse(cx, 68 + d, 25, 21, (x, y) => { const t = ((x - cx) / 25) * 0.5 + ((y - 68 - d) / 21) * 0.8; return t < -0.42 ? CREAM : t > 0.42 ? lit(TAN, 0.72) : (x * 3 + y * 5) % 23 === 0 ? lit(TAN, 0.84) : TAN }))
      for (const k of [-1, 1]) leg(cx + k * 15, 74, 0, s * k > 0 ? 3 : 0, k, 8, k < 0 ? TAN : lit(TAN, 0.86), k)
      tail([[cx, 66 + d], [cx + 5, 80], [cx + 19, 86], [cx + 34, 78], [cx + 37 + sway(2), 62]], -1); return
    }
    outer(); right()
    for (const k of [-1, 1]) leg(cx + k * 12, 74, 0, s * k > 0 ? 0 : 2, k, 6, lit(TAN, 0.6))
    before(p, q => { q.ellipse(cx, 62 + d, 25, 20, (x, y) => { const t = ((x - cx) / 25) * 0.5 + ((y - 62 - d) / 20) * 0.8; return t < -0.5 ? SMOKE : t > 0.5 ? lit(COAL, 0.66) : COAL }); plates(q, cx - 15, cx + 17, 60, 5, 4) })
    for (const k of [-1, 1]) leg(cx + k * 25, 66, k * 2, s * k > 0 ? 3 : 0, k, 8.4, k < 0 ? hex('#8d6a4a') : hex('#765840'), k)
    // The middle one comes down to have a look at you.
    neck(p, E, [13, 12.5, 11, 9], e, 0.35, 8)
    before(p, q => {
      const x = cx, y = 38 + sway(1), g = gape(1)
      for (const k of [-1, 1]) for (const [u, v, a, b, t] of [[5, -7, 15, -24, 5], [8, -3, 19, -9, 4], [8, 3, 17, 5, 3.4]]) tube(q, [[x + k * u, y + v], [x + k * (a * 0.8 + 1), y + (v + b) / 2 + 2], [x + k * a, y + b]], [t * 0.6, t * 0.45, 0.6], (_, __, sh) => (sh < 0 ? SMOKE : COAL))
      q.poly([[x - 7, y + 4], [x + 7, y + 4], [x + 6, y + 17 + g], [x, y + 23 + g], [x - 6, y + 17 + g]], lit(DUSK, 0.7)); q.poly([[x - 5, y + 6], [x + 5, y + 6], [x + 4, y + 16 + g], [x, y + 20 + g], [x - 4, y + 16 + g]], hex('#5e1518')); q.ellipse(x, y + 15 + g, 2.4, 4, hex('#c9453c'))
      q.poly([[x - 9, y - 3], [x - 5, y - 10], [x + 5, y - 10], [x + 9, y - 3], [x + 8, y + 5], [x + 5, y + 9], [x + 3, y + 10], [x, y + 17], [x - 3, y + 10], [x - 5, y + 9], [x - 8, y + 5]], (a, b) => { const u = a + 0.5 - x; return Math.abs(u) < 2 && b < y + 9 ? lit(SMOKE, 1.25) : b > y + 9 ? lit(CLAW, 1.5) : u < -4 ? SMOKE : u > 4 ? lit(DUSK, 0.8) : hex('#5c544d') })
      for (const k of [-1, 1]) { q.poly([[x + k * 2, y + 1], [x + k * 8, y - 4], [x + k * 8, y + 1]], INK); q.rect(x + k * 5 - 1, y - 1, 2, 1, hex('#fff0a8')); q.rect(x + k * 2 - 0.5, y + 7, 1, 2, INK) }
    })
  } },

  /** A dead man bent double under an olive sack bigger than he is, tied with copper bands: a gold mask with round hollow eyes and two tusks, a rust-red scarf, black gloves tight on the neck of the sack, ribbons of cloth blowing behind him, and coins dropping from a hole he hasn't noticed. */
  grayMerchantOfAsphodel: { w: 106, h: 82, body: 42, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', foot = 80, s = legs(step), d = sink(step), w = [0, 2, 0, -2][step % 4]
    const ribbon = (at: Pt[], f: RGB, r: number[]) => before(p, q => tube(q, at, r, cloth(f, 12)))
    const robe = (pts: Pt[], x0: number, x1: number) => { for (const [x, l, f] of [[x0 + (x1 - x0) * 0.28, s > 0 ? 2 : 0, 1], [x0 + (x1 - x0) * 0.68, s < 0 ? 2 : 0, 0.8]]) before(p, q => q.rect(x - 3 + (side ? (l ? 3 : 0) : 0), foot - 4 - l, 8, 5, lit(GLOVE, f * 1.2)))
      before(p, q => { q.poly(pts, (x, y) => { const v = Math.sin(x * 0.5 - y * 0.11 + s * 0.7); return lit(mix(hex('#9a7a6c'), hex('#4b2f2d'), Math.round(Math.max(0, Math.min(1, (y - 44) / 26)) * 4) / 4), v > 0.72 ? 1.24 : v < -0.6 ? 0.76 : 1) }); for (let x = x0 - 2; x < x1 + 2; x += 6) thorn(q, [x + 3, foot - 8], [x - 1 + s * 1.5, foot - 1 - (x % 3)], 7, hex('#4b2f2d')) }) }
    const trim = (at: Pt[]) => before(p, q => { at.forEach(([x, y], i) => { const k = i % 2 ? 1 : -1; tube(q, [[x - 2, y], [x + 2.4, y + 0.5], [x + 1.5, y + 3.4], [x - 2 * k, y + 3]], [1.2, 0.9], () => hex('#8b8556')) }) })
    const sack = (x: number, y: number, rx: number, ry: number, k: number) => { for (const u of [-0.5, -0.1, 0.35, 0.65]) thorn(p, [x + u * rx, y + ry * 0.7], [x + u * rx + w * 0.4, y + ry + 5 - Math.abs(u) * 5], 5, lit(SACK, 0.6)); before(p, q => q.ellipse(x, y, rx, ry, (a, b) => { const u = (a - x) / rx, v = (b - y) / ry, t = u * 0.45 * k + v * 0.85, g = Math.sin(Math.atan2(v + 1.3, u + k * 0.9) * 19); return t > 0.5 ? lit(SACK, g > 0.3 ? 0.68 : 0.52) : t < -0.45 ? lit(SACK, g < -0.5 ? 0.95 : 1.28) : lit(SACK, g > 0.55 ? 1.14 : g < -0.55 ? 0.7 : 0.95) })) }
    const hands = (x: number, y: number, k: number) => {
      before(p, q => q.poly([[x - 3, y + 6], [x + 3, y + 6], [x + 5 - k, y + 15], [x + 1, y + 14], [x - 1, y + 16], [x - 5 - k, y + 14]], (a, b) => ((a + b) % 3 ? lit(SACK, 0.8) : lit(SACK, 1.15))))
      for (const v of [5, 0]) before(p, q => { q.ellipse(x + (v ? 0 : k), y + v, 5.4, 4, ball(GLOVE, x, y + v, 5, 4)); for (const u of [-3, 0, 3]) q.line(x + u, y + v - 2, x + u - 1, y + v + 2, hex('#574b4f')) })
    }
    if (side) {
      ribbon([[46, 11 + d], [34, 6 + w * 0.4], [22, 9 - w * 0.6], [12, 6 + w], [5, 8 + w]], COPPER, [3, 2.6, 2]); ribbon([[50, 48 + d], [34, 58], [22, 54 + w * 0.5], [12, 60 - w * 0.5], [4, 56 + w]], lit(SACK, 1.1), [4, 3.4, 2.4])
      robe([[42, 34 + d], [64, 32 + d], [66, 42 + d], [67, 60], [72, foot - 5], [40, foot - 5], [42, 56]], 40, 72)
      sack(35, 32 + d, 21, 20, 1); before(p, q => band(q, [[46, 10 + d], [34, 15 + d], [28, 27 + d], [34, 42 + d], [46, 48 + d]], 2.6)); before(p, q => band(q, [[38, 11 + d], [22, 19 + d], [17, 31 + d], [24, 43 + d], [43, 51 + d]], 2.6)); before(p, q => seal(q, 47, 47 + d, 3.6)); before(p, q => seal(q, 45, 53 + d, 3.6))
      // The cloth comes over his shoulder, and both hands are at the end of it.
      before(p, q => tube(q, [[40, 16 + d], [54, 14 + d], [66, 22 + d], [72, 34 + d], [75, 42 + d]], [7, 8, 6, 3.4], cloth(SACK, 4)))
      before(p, q => { q.poly([[54, 32 + d], [70, 32 + d], [74, 40 + d], [66, 45 + d], [55, 42 + d]], (x, y) => ((x + y * 2) % 7 < 2 ? lit(SCARF, 0.72) : (x + y * 2) % 7 < 4 ? lit(SCARF, 1.2) : SCARF)) })
      before(p, q => q.ellipse(68, 24 + d, 9, 10, ball(ASH, 68, 24 + d, 9, 10)))
      before(p, q => { q.poly([[69, 16 + d], [75, 17 + d], [78, 22 + d], [82, 27 + d], [79, 29 + d], [78, 33 + d], [71, 35 + d], [67, 30 + d], [66, 22 + d]], (x, y) => (x + y < 92 + d ? SHINE : y > 31 + d ? OCHRE : AURUM)); q.ellipse(74, 24 + d, 3.6, 3.6, OCHRE); q.ellipse(74.5, 24 + d, 2.4, 2.4, INK) }); p.rect(74, 24 + d, 1, 1, SHINE); p.line(68, 19 + d, 72, 21 + d, OCHRE)
      before(p, q => tube(q, [[71, 32 + d], [76, 36 + d], [83, 36 + d]], [2.4, 0.8], (_, __, t) => (t < 0 ? SHINE : AURUM)))
      before(p, q => tube(q, [[54, 38 + d], [58, 51 + d], [70, 49 + d]], [6, 4.6, 3.6], (t, _, sh) => (t > 0.72 ? GLOVE : sh < -0.35 ? lit(ASH, 1.2) : sh > 0.4 ? lit(ASH, 0.62) : ASH))); before(p, q => { for (const [x, y] of [[54, 42], [57, 47], [52, 47]]) coin(q, x, y + d) })
      hands(76, 42 + d, 1); trim([[63, 52], [64, 57], [65, 62], [66, 67], [68, 72]]); return
    }
    const e = back ? -1 : 1, X = (u: number) => 53 + e * u
    const R = (pts: number[][]): Pt[] => pts.map(([u, v]) => [X(u), v])
    ribbon(R([[-12, 16 + d], [-20, 9 + w * 0.5], [-30, 11 - w * 0.5], [-37, 7 + w], [-46, 7 + w]]), COPPER, [3, 2.6, 2])
    ribbon(R([[-14, 30 + d], [-25, 24 + w * 0.3], [-33, 27 - w * 0.5], [-40, 20 + w], [-47, 22 + w]]), SACK, [6, 5, 3])
    if (back) {
      ribbon(R([[2, 50 + d], [-12, 56], [-26, 53 + w * 0.5], [-38, 58 - w * 0.5], [-45, 54 + w]]), lit(SACK, 1.15), [3.6, 3, 2])
      robe(R([[-13, 30 + d], [14, 30 + d], [13, 52], [18, foot - 5], [-17, foot - 5], [-12, 54]]), 35, 70); before(p, q => q.ellipse(X(-10), 17 + d, 8, 9, ball(ASH, X(-10), 17 + d, 8, 9)))
      before(p, q => tube(q, R([[6, 14 + d], [-8, 22 + d], [-20, 31 + d], [-25, 37 + d]]), [9, 9, 5, 3], cloth(SACK, 4))); hands(X(-24), 35 + d, -e)
      sack(X(4), 33 + d, 22, 21, 1); before(p, q => band(q, R([[-2, 12 + d], [-10, 24 + d], [-9, 38 + d], [0, 52 + d]]), 2.8)); before(p, q => band(q, R([[10, 12 + d], [5, 25 + d], [6, 40 + d], [12, 52 + d]]), 2.8)); return
    }
    robe([[36, 34 + d], [62, 30 + d], [64, 46 + d], [62, 60], [66, foot - 5], [33, foot - 5], [37, 58], [35, 46]], 33, 66)
    sack(70, 32 + d, 20, 20, -1)
    before(p, q => band(q, [[60, 11 + d], [74, 16 + d], [78, 28 + d], [71, 39 + d], [61, 45 + d]], 2.7)); before(p, q => band(q, [[70, 12 + d], [84, 21 + d], [87, 34 + d], [78, 45 + d], [62, 52 + d]], 2.7))
    before(p, q => tube(q, [[68, 18 + d], [54, 12 + d], [38, 15 + d], [28, 27 + d], [25, 36 + d]], [8, 9, 7, 5, 3], cloth(SACK, 4)))
    // His gray shoulder, with coins stuck to it, and the arm that comes across.
    before(p, q => { tube(q, [[59, 35 + d], [56, 49 + d], [42, 49 + d], [31, 42 + d]], [7, 5.6, 4.6, 3.4], (t, _, sh) => (t > 0.74 ? GLOVE : sh < -0.35 ? lit(ASH, 1.2) : sh > 0.4 ? lit(ASH, 0.62) : ASH)); q.line(58, 33 + d, 61, 35 + d, lit(ASH, 0.6)); q.line(61, 35 + d, 58, 38 + d, lit(ASH, 0.6)) }); before(p, q => seal(q, 64, 45 + d, 3.6)); before(p, q => seal(q, 64, 52 + d, 4))
    before(p, q => q.poly([[34, 32 + d], [52, 20 + d], [57, 27 + d], [55, 38 + d], [45, 43 + d], [36, 41 + d]], (x, y) => { const v = (x + y * 2 + 200) % 8; return v < 2 ? lit(SCARF, 0.7) : v < 4 ? lit(SCARF, 1.22) : SCARF })); before(p, q => { for (const [x, y] of [[54, 42], [58, 46], [53, 47]]) coin(q, x, y + d) })
    before(p, q => q.ellipse(43, 24 + d, 10, 11, ball(ASH, 43, 24 + d, 10, 11)))
    before(p, q => {
      const y = 18 + d
      q.poly([[36, y + 1], [41, y - 1], [43, y + 2], [46, y - 2], [52, y - 1], [53, y + 7], [50, y + 13], [45, y + 18], [41, y + 18], [36, y + 13], [34, y + 7]], (x, b) => (x + b < 58 + d ? SHINE : x > 49 || b > y + 15 ? lit(AURUM, 0.78) : AURUM)); q.rect(42, y - 4, 3, 3, AURUM); q.rect(43, y + 3, 2, 8, SHINE)
      for (const x of [39, 48]) { q.ellipse(x, y + 7, 4, 4, OCHRE); q.ellipse(x, y + 7, 3, 3, INK) } q.rect(41, y + 14, 5, 1, OCHRE)
    }); for (const x of [39, 48]) { p.rect(x - 1, 25 + d, 2, 1, SHINE); p.rect(x - 2, 23 + d, 2, 1, AURUM) }
    before(p, q => { const g: Skin = (_, __, t) => (t < 0 ? SHINE : AURUM); tube(q, [[37, 32 + d], [34, 37 + d], [30, 43 + d]], [2, 1.7, 0.7], g); tube(q, [[51, 31 + d], [56, 32 + d], [62, 31 + d]], [2, 1.7, 0.7], g) })
    hands(25, 36 + d, -1); ribbon([[56, 52 + d], [44, 59], [30, 56 + w * 0.5], [18, 60 - w * 0.5], [6, 55 + w]], lit(SACK, 1.15), [3.4, 3, 2]); trim([[56, 52], [57, 57], [58, 62], [59, 67], [61, 72]])
  }, spark(p, view, step) {
    // What falls out of the sack, turning as it drops.
    const x = view === 'side' ? 24 : view === 'back' ? 38 : 78, e = view === 'front' ? 1 : -1
    for (let i = 0; i < 3; i++) { const t = ((step + i * 1.33) % 4) / 4, a = x + e * (i * 3 - 3 + t * 3), y = 54 + t * 25; coin(p, a, Math.min(78, y), (step + i) % 2 === 0) }
  } },
} satisfies Record<string, Beast>
