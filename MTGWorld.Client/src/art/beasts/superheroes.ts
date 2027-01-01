import { type Fill, hex, lit, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, INK, legs, sink, slab, WHITE } from './tools.ts'

type Pt = [number, number]

/** A straight piece as thick one way as another; it may taper. */
const bar = (p: Pixels, [x0, y0]: Pt, [x1, y1]: Pt, wide: number, f: Fill, end = wide) => {
  const n = Math.hypot(x1 - x0, y1 - y0) || 1, u = -(y1 - y0) / n / 2, v = (x1 - x0) / n / 2
  p.poly([[x0 + u * wide, y0 + v * wide], [x1 + u * end, y1 + v * end], [x1 - u * end, y1 - v * end], [x0 - u * wide, y0 - v * wide]], f)
}
/** A limb through several joints, round at each, from one thickness to another. */
const limb = (p: Pixels, at: Pt[], wide: number, f: Fill, end = wide) => at.forEach((a, i) => {
  const w = (k: number) => wide + ((end - wide) * k) / Math.max(1, at.length - 1)
  p.ellipse(a[0], a[1], w(i) / 2, w(i) / 2, f); if (i) bar(p, at[i - 1], a, w(i - 1), f, w(i))
})
/** Something in front of what is painted already, with a dark edge where the two meet to tell them apart. */
const before = (p: Pixels, draw: (q: Pixels) => void) => {
  const q = new Pixels(p.w, p.h), own = new Pixels(p.w, p.h)
  draw(q); own.data.set(q.data); q.outline()
  for (let y = 0; y < q.h; y++) for (let x = 0; x < q.w; x++) if (own.solid(x, y) || (q.solid(x, y) && p.solid(x, y))) { const k = (y * q.w + x) * 4; p.set(x, y, [q.data[k], q.data[k + 1], q.data[k + 2]]) }
}

/** Scraps of shapes that look like big loose lettering from a way off, and say nothing. */
const SCRAPS = ['110101111', '101111101', '111100111', '010111101', '111010110', '101101111']
/** A long cloth banner hung through some points from left to right: black, with a pale hem and orange lettering. */
const banner = (p: Pixels, at: Pt[], tall: number) => {
  for (let i = 0; i + 1 < at.length; i++) for (let x = Math.round(at[i][0]); x < at[i + 1][0]; x++) {
    const t = (x - at[i][0]) / (at[i + 1][0] - at[i][0]), y = Math.round(at[i][1] + (at[i + 1][1] - at[i][1]) * t), u = Math.round(x - at[0][0]) - 2, c = u % 4, g = SCRAPS[Math.floor(u / 4) % SCRAPS.length]
    for (let v = 0; v < tall; v++) { const row = Math.floor(((v - 2) * 3) / (tall - 4)); p.set(x, y + v, v === 0 || v === tall - 1 ? hex('#d8c8b4') : u >= 0 && c < 3 && v > 1 && v < tall - 2 && g[row * 3 + c] === '1' ? hex(v < tall / 2 ? '#ffa04a' : '#ee6a2a') : hex('#1d171a')) }
  }
}

/** One of a crowd, a head taller in detail than the world's own people: where its feet are, its clothes, and what its hair is like. */
interface Fan { x: number; foot: number; skin: RGB; hair: RGB; top: RGB; legs: RGB; style: 'short' | 'long' | 'curls' | 'hood'; phase: number; hop?: number }
const fan = (p: Pixels, o: Fan, view: 'front' | 'side' | 'back', step: number) => {
  const { x, foot, skin, top, hair } = o, s = legs(step) * o.phase, side = view === 'side', back = view === 'back', y = foot - 20 + sink(step) - (o.hop ?? 0), hy = y - 11, dim = lit(o.legs, 0.72), shoe = hex('#3a2c2c')
  if (side) for (const [k, c] of [[-s, dim], [s, o.legs]] as [number, RGB][]) { bar(p, [x, foot - 10], [x + k * 3, foot - 1], 4, c); p.rect(x + k * 3 - 2, foot - 2, 6, 2, shoe) }
  else for (const [u, k] of [[-4, s], [1, -s]]) { const up = k > 0 ? 2 : 0; p.rect(x + u, foot - 11, 4, 10 - up, u < 0 ? o.legs : dim); p.rect(x + u - (u < 0 ? 1 : 0), foot - 2 - up, 5, 2, shoe) }
  const bw = side ? 8 : 11, l = x - Math.floor(bw / 2)
  p.rect(l, y + 1, bw, 10, slab(top, l, bw)); p.rect(l + 1, y, bw - 2, 1, top)
  p.rect(x - 2, y - 2, 4, 3, lit(skin, 0.75))
  const h = x - 5 + (side ? 1 : 0)
  p.rect(h, hy + 1, 10, 9, skin); p.rect(h + 1, hy, 8, 11, skin); p.rect(h + 8, hy + 2, 2, 7, lit(skin, 0.84))
  const hi = lit(hair, 1.25), lo = lit(hair, 0.72), rough: Fill = (a, b) => (o.style === 'curls' ? ((a + Math.floor(b / 2)) % 4 === 0 ? hi : (a + Math.floor(b / 2) * 3) % 4 === 2 ? lo : hair) : b < hy ? hi : (a - h) % 4 === 3 ? lo : hair)
  if (!back) {
    const mouth = hex('#7c2b33')
    if (side) { p.rect(h + 7, hy + 4, 1, 2, INK); p.rect(h + 10, hy + 5, 1, 2, skin); p.rect(h + 7, hy + 7, 3, 2, mouth); p.rect(h + 7, hy + 7, 3, 1, WHITE) }
    else { for (const u of [2, 6]) { p.rect(h + u, hy + 3, 2, 3, WHITE); p.rect(h + u + 1, hy + 3, 1, 2, INK) } p.rect(h + 3, hy + 7, 5, 2, mouth); p.rect(h + 3, hy + 7, 5, 1, WHITE) }
  }
  if (o.style === 'hood') { p.rect(h + 1, hy - 1, 8, 3, rough); p.rect(h, hy, 10, 4, rough); if (back) p.rect(h, hy, 10, 7, rough); if (side) p.rect(h, hy + 1, 4, 7, rough); p.rect(x - 5, y - 1, 10, 4, lit(top, 0.85)); return { h, hy, y, s } }
  const long = o.style === 'long' ? 15 : o.style === 'curls' ? 15 : 7, puff = o.style === 'curls' ? 2 : o.style === 'long' ? 1 : 0
  p.rect(h + 1, hy - 1 - (puff > 1 ? 1 : 0), 8, 3, rough); p.rect(h - (puff > 1 ? 1 : 0), hy, 10 + (puff > 1 ? 2 : 0), 2, rough)
  if (back) { p.rect(h - puff, hy + 1, 10 + puff * 2, long - 1, rough); p.rect(h + 1, hy + long, 8, 1, rough) }
  else if (side) { p.rect(h - puff, hy + 1, 5 + puff, long - 1, rough); if (o.style === 'short') p.rect(h + 4, hy + 5, 1, 2, skin) }
  else if (puff) { p.rect(h - puff, hy + 1, 2 + (puff > 1 ? 1 : 0), long, rough); p.rect(h + 9 - (puff > 1 ? 1 : 0), hy + 1, 1 + puff, long, rough) }
  else { p.rect(h, hy + 1, 1, 5, hair); p.rect(h + 9, hy + 1, 1, 5, lo) }
  return { h, hy, y, s }
}

/** Marvel Super Heroes. */
export const SUPERHEROES = {
  /** A great brown tyrant lizard with its head thrown up in a roar, all teeth, on two huge wrinkled thighs; its little arms paw at the air, and the long black banner that fell on it still hangs across its body. */
  ravenousTyrannosaurus: { w: 104, h: 76, body: 33, paint(p, view, step) {
    const s = legs(step), d = sink(step), foot = 74, hide = hex('#7d5745'), pale = hex('#b98f70'), dark = hex('#4a302a'), tooth = hex('#f6ead0'), maw = hex('#8e2f30'), tongue = hex('#d06a62'), cx = 52
    const skin = (f: RGB, x: number, y: number, rx: number, ry: number): Fill => { const b = ball(f, x, y, rx, ry) as (a: number, c: number) => RGB; return (a, c) => ((a * 2 + c * 5 + 200) % 17 < 2 ? lit(b(a, c), 0.82) : b(a, c)) }
    const claw = (q: Pixels, x: number, y: number) => { q.rect(x, y, 2, 2, tooth) }
    if (view === 'side') {
      const leg = (q: Pixels, k: number, t: number) => {
        const f = lit(hide, t), up = k > 0 ? 3 : 0, hip: Pt = [44, 46 + d], knee: Pt = [52 + k * 4, 56 + d - up * 0.5], heel: Pt = [43 + k * 7, 65 - up], toe: Pt = [46 + k * 8, 72 - up]
        bar(q, heel, toe, 6, f); bar(q, knee, heel, 9, f, 6); q.ellipse(hip[0] + 2 + k, hip[1] + 2, 11, 12, skin(f, hip[0] + 2, hip[1] + 2, 11, 12)); q.ellipse(knee[0], knee[1], 5.5, 5, f)
        q.poly([[toe[0] - 4, foot - 5 - up], [toe[0] + 4, foot - 5 - up], [toe[0] + 11, foot - 1 - up], [toe[0] + 11, foot + 1 - up], [toe[0] - 4, foot + 1 - up]], f); for (const u of [3, 6, 9]) claw(q, toe[0] + u, foot - 1 - up)
        for (const v of [0, 4, 8]) q.line(hip[0] - 4 + k, hip[1] + v, hip[0] + 4 + k, hip[1] + v + 3, lit(f, 0.76))
      }
      leg(p, -s, 0.68)
      before(p, q => limb(q, [[40, 40 + d], [27, 40 + d], [15, 37 + d - s], [7, 31 - s * 2], [3, 26 - s * 3]], 17, (x, y) => ((x * 2 + y * 5) % 17 < 2 ? dark : y > 43 + d ? lit(hide, 0.72) : hide), 2))
      before(p, q => {
        q.ellipse(50, 39 + d, 17, 13, skin(hide, 50, 39 + d, 17, 13)); limb(q, [[58, 36 + d], [67, 29 + d], [72, 21 + d]], 20, (x, y) => (x - y > 41 - d ? pale : (x * 2 + y * 5) % 17 < 2 ? dark : hide), 15)
        q.ellipse(56, 48 + d, 10, 3.5, pale)
      })
      // The head: two jaws as far apart as they go.
      before(p, q => {
        const y = d - (s ? 1 : 0)
        q.poly([[69, 20 + y], [80, 16 + y], [93, 14 + y], [93, 27 + y], [77, 29 + y]], maw); q.poly([[78, 25 + y], [88, 24 + y], [93, 27 + y], [82, 29 + y]], tongue)
        q.poly([[66, 20 + y], [76, 25 + y], [84, 29 + y], [95, 28 + y], [98, 31 + y], [94, 35 + y], [82, 36 + y], [70, 31 + y]], (_, v) => (v > 32 + y ? pale : hide))
        q.poly([[63, 15 + y], [66, 8 + y], [73, 4 + y], [79, 6 + y], [91, 2 + y], [98, 3 + y], [101, 7 + y], [99, 12 + y], [89, 14 + y], [79, 19 + y], [70, 23 + y], [64, 21 + y]], (u, v) => (v < 7 + y ? lit(hide, 1.2) : (u * 3 + v * 5) % 19 < 2 ? dark : hide))
        q.rect(72, 7 + y, 6, 2, dark); q.rect(74, 9 + y, 3, 3, hex('#ffb52e')); q.rect(75, 9 + y, 1, 3, INK); q.rect(97, 5 + y, 2, 1, dark)
        for (const [u, v, n] of [[81, 18, 3], [84, 16, 4], [87, 15, 3], [90, 14, 4], [93, 13, 3], [96, 13, 4]]) { q.rect(u, v + y, 2, n - 1, tooth); q.set(u, v + y + n - 1, tooth) }
        for (const [u, v] of [[82, 26], [86, 26], [90, 26], [94, 25]]) { q.rect(u, v + y, 1, 1, tooth); q.rect(u, v + 1 + y, 2, 2, tooth) }
      })
      before(p, q => { const k = s * 2; limb(q, [[64, 40 + d], [68, 45 + d], [73, 43 + d + k]], 4, lit(hide, 0.9), 3); q.line(74, 43 + d + k, 76, 45 + d + k, tooth); q.line(74, 41 + d + k, 77, 42 + d + k, tooth) })
      before(p, q => leg(q, s, 1))
      before(p, q => banner(q, [[10, 54 + s * 2], [18, 50 - s], [28, 51 + s], [42, 44 + d], [56, 35 + d], [67, 24 + d], [75, 21 + d]], 9))
      return
    }
    const back = view === 'back', e = back ? -1 : 1, X = (u: number) => cx + e * u
    const leg = (q: Pixels, side: number, up: number) => { const x = X(side * 14), f = side * e < 0 ? hide : lit(hide, 0.85); bar(q, [x, 54 + d], [x + side * e, 70 - up], 9, f, 7); q.ellipse(x, 49 + d, 9, 12, skin(f, x, 49 + d, 9, 12)); for (const v of [46, 51, 56]) q.line(x - 4, v + d, x + 4, v + 1 + d, lit(f, 0.76)); q.rect(x - 7, foot - 4 - up, 14, 5, f); if (!back) for (const u of [-7, -1, 5]) claw(q, x + u, foot - 1 - up) }
    const lf = s > 0 ? 3 : 0, rf = s < 0 ? 3 : 0
    if (!back) limb(p, [[cx, 44 + d], [cx + 20, 46 + d], [cx + 31, 42 - s], [cx + 37, 33 - s * 2]], 13, lit(hide, 0.7), 2)
    before(p, q => leg(q, -1, lf)); before(p, q => leg(q, 1, rf))
    before(p, q => { q.ellipse(cx, 41 + d, 15, 16, skin(hide, cx, 41 + d, 15, 16)); if (!back) { q.ellipse(cx, 46 + d, 9, 11, pale); for (const v of [42, 46, 50, 54]) q.line(cx - 6, v + d, cx + 6, v + d, lit(pale, 0.84)) } })
    if (!back) for (const u of [-1, 1]) before(p, q => { const k = u * s * 2; limb(q, [[cx + u * 12, 40 + d], [cx + u * 15, 45 + d], [cx + u * 10, 47 + d + k]], 4, hide, 3); q.rect(cx + u * 9 - 1, 48 + d + k, 1, 3, tooth); q.rect(cx + u * 9 + 1, 48 + d + k, 1, 3, tooth) })
    before(p, q => banner(q, back ? [[28, 31 + d + s], [38, 31 + d], [52, 38 + d], [66, 46 + d], [78, 51 - s], [87, 48 + s]] : [[17, 48 + s], [26, 51 - s], [38, 46 + d], [52, 40 + d], [66, 32 + d], [76, 31 + d + s]], 9))
    if (back) {
      before(p, q => { limb(q, [[cx, 34 + d], [cx, 20 + d]], 20, (x, y) => ((x * 2 + y * 5) % 17 < 2 ? dark : x > cx + 5 ? lit(hide, 0.75) : hide), 13); q.poly([[cx - 7, 20 + d], [cx - 12, 15 + d], [cx - 11, 8 + d], [cx - 5, 4 + d], [cx + 5, 4 + d], [cx + 11, 8 + d], [cx + 12, 15 + d], [cx + 7, 20 + d], [cx, 23 + d]], (x, y) => (x > cx + 5 ? lit(hide, 0.75) : y < 8 + d ? lit(hide, 1.2) : hide)); for (const u of [-1, 1]) { q.line(cx + u * 10, 9 + d, cx + u * 6, 6 + d, dark, 2); q.rect(cx + u * 9 - 1, 14 + d, 2, 2, dark) } })
      for (let v = 14; v < 36; v += 4) p.rect(cx - 1, v + d, 2, 2, dark)
      before(p, q => limb(q, [[cx, 42 + d], [cx + s * 2, 52 + d], [cx + s * 6, 62], [cx + 5 + s * 8, 69]], 16, (x, y) => ((x * 2 + y * 5) % 17 < 2 ? dark : x > cx + 3 + s * 3 ? lit(hide, 0.75) : hide), 3)); return
    }
    before(p, q => {
      const y = d - (s ? 1 : 0)
      q.poly([[cx - 11, 16 + y], [cx + 11, 16 + y], [cx + 9, 36 + y], [cx + 5, 40 + y], [cx - 5, 40 + y], [cx - 9, 36 + y]], (_, v) => (v > 35 + y ? pale : lit(hide, 0.9))); q.poly([[cx - 8, 18 + y], [cx + 8, 18 + y], [cx + 7, 33 + y], [cx + 3, 36 + y], [cx - 3, 36 + y], [cx - 7, 33 + y]], maw); q.ellipse(cx, 32 + y, 4, 4, tongue)
      q.poly([[cx - 11, 20 + y], [cx - 12, 11 + y], [cx - 8, 5 + y], [cx - 3, 3 + y], [cx + 3, 3 + y], [cx + 8, 5 + y], [cx + 12, 11 + y], [cx + 11, 20 + y], [cx + 6, 22 + y], [cx - 6, 22 + y]], (x, v) => (v < 6 + y ? lit(hide, 1.2) : x > cx + 7 ? lit(hide, 0.78) : (x * 3 + v * 5) % 19 < 2 ? dark : hide))
      for (const u of [-1, 1]) { const a = cx + u * 8 - 2; q.rect(a, 10 + y, 4, 3, hex('#ffb52e')); q.rect(a + 1 + (u < 0 ? 1 : 0), 10 + y, 1, 3, INK); q.line(cx + u * 10 - (u > 0 ? 1 : 0), 7 + y, cx + u * 5 - (u > 0 ? 1 : 0), 10 + y, dark); q.rect(cx + u * 3 - 1, 17 + y, 2, 2, dark) }
      for (const [u, n] of [[-10, 3], [-7, 5], [-4, 4], [2, 4], [5, 5], [8, 3]]) { q.rect(cx + u, 21 + y, 2, n - 1, tooth); q.rect(cx + u + (u < 0 ? 1 : 0), 20 + y + n, 1, 1, tooth) }
      for (const u of [-7, -4, 2, 5]) q.rect(cx + u, 32 + y + (Math.abs(u) < 5 ? 2 : 0), 2, 3, tooth)
    })
  } },

  /** A flying ant the size of a horse, glossy rust red: a long face with dark netted eyes, feelers that curl like whips, thin legs that hang in hoops, and four long amber wings. */
  giantSizedFlyingAnt: { w: 104, h: 70, body: 36, flies: true, paint(p, view, step) {
    const red = hex('#a8402a'), deep = hex('#6e2420'), shine = hex('#e98a5c'), wing = hex('#dc9a62'), vein = hex('#9a5230'), eye = hex('#3b1a24'), back = view === 'back', d = sink(step), beat = [0, 1, 0, -1][step], s = legs(step)
    /** A wing out to its tip, broad toward the end, with veins. */
    const pane = (q: Pixels, [x, y]: Pt, [u, v]: Pt, wide: number, t = 1) => {
      const n = Math.hypot(u - x, v - y), a = (u - x) / n, b = (v - y) / n, turn = a < 0 ? -1 : 1, nx = -b * turn, ny = a * turn, at = (k: number, w: number): Pt => [x + a * n * k + nx * w, y + b * n * k + ny * w], f = lit(wing, t)
      q.poly([at(0, -1), at(0.5, -wide * 0.28), at(0.9, -wide * 0.25), at(1, wide * 0.1), at(0.93, wide * 0.6), at(0.6, wide * 0.8), at(0.25, wide * 0.5), at(0, 1)], (i, j) => ((i * 2 + j * 3 + 300) % 23 < 4 ? lit(f, 1.25) : f))
      const c = lit(vein, t); for (const [k, w] of [[0.97, 0], [0.92, 0.35], [0.7, 0.62]]) { const e = at(k, wide * w); q.line(x, y, e[0], e[1], c) } for (const k of [0.45, 0.65, 0.82]) { const g = at(k, 0), h = at(k + 0.04, wide * 0.5); q.line(g[0], g[1], h[0], h[1], c) }
      const g = at(0.02, -1), h = at(0.5, -wide * 0.28), m = at(0.9, -wide * 0.25); q.line(g[0], g[1], h[0], h[1], lit(red, t)); q.line(h[0], h[1], m[0], m[1], lit(red, t))
    }
    const gloss = (q: Pixels, x: number, y: number, rx: number, ry: number, f = red) => { q.ellipse(x, y, rx, ry, ball(f, x, y, rx, ry)); q.ellipse(x - rx * 0.35, y - ry * 0.5, Math.max(1, rx * 0.3), Math.max(1, ry * 0.2), shine) }
    const shank = (q: Pixels, at: Pt[], f: RGB) => { limb(q, at, 3.2, f, 2); q.rect(at[1][0] - 1, at[1][1] - 1, 2, 2, lit(f, 1.3)) }
    const feeler = (q: Pixels, at: Pt[]) => { for (let i = 0; i + 1 < at.length; i++) q.line(at[i][0], at[i][1], at[i + 1][0], at[i + 1][1], i ? red : lit(red, 1.2), 2) }
    if (view === 'side') {
      const y = 37 + d
      pane(p, [51, y - 6], [30, 12 - beat * 7], 15, 0.72); pane(p, [55, y - 7], [64, 4 - Math.min(0, beat) * 12], 14, 0.72)
      for (const [x, k, f] of [[44, -6, 1], [52, 4, -1], [58, 11, 1]]) shank(p, [[x, y + 3], [x + k, y - 2], [x + k * 1.9 + s * f, y + 14], [x + k * 1.5 + s * 2 * f, 62]], deep)
      before(p, q => { q.ellipse(41, y + 1, 4, 3, red); gloss(q, 25, y + 5 - s, 17, 8.5); for (const u of [14, 21, 28, 35]) q.line(u + 1, y - 2 - s + Math.abs(u - 25) * 0.25, u - 1, y + 11 - s - Math.abs(u - 25) * 0.25, deep) ; q.rect(6, y + 6 - s, 3, 2, deep) })
      before(p, q => { gloss(q, 53, y - 1, 11, 8); q.line(51, y - 7, 48, y + 5, deep); q.line(58, y - 7, 57, y + 5, deep) })
      before(p, q => { limb(q, [[63, y - 4], [68, y - 7]], 5, deep); q.poly([[66, y - 15], [74, y - 18], [83, y - 13], [87, y - 3], [84, y + 3], [76, y + 1], [67, y - 5]], ball(red, 75, y - 8, 12, 11)); q.ellipse(75, y - 10, 4.5, 5, eye); q.rect(73, y - 14, 2, 2, hex('#8a5a66')); for (const [a, b] of [[75, -11], [77, -9], [73, -9], [75, -7]]) q.set(a, y + b, hex('#6a3a48')); q.line(69, y - 14, 74, y - 17, shine) })
      before(p, q => { const g = step % 2; q.poly([[82, y], [89, y + 1 - g], [91, y + 6], [86, y + 10], [87, y + 5], [82, y + 4]], deep); q.poly([[78, y + 1], [83, y + 2], [84, y + 7 + g], [80, y + 11 + g], [80, y + 6], [76, y + 3]], hex('#8a3526')) })
      feeler(p, [[79, y - 17], [80, y - 27 - s], [85, y - 31 - s], [90, y - 29 - s], [92, y - 25 - s]]); before(p, q => feeler(q, [[82, y - 14], [89, y - 21 + s], [96, y - 20 + s], [99, y - 13 + s], [99, y - 9 + s]]))
      for (const [x, k, f] of [[46, -9, -1], [53, 2, 1], [60, 10, -1]]) before(p, q => shank(q, [[x, y + 4], [x + k * 0.9, y - 1], [x + k * 1.7 + s * f, y + 16], [x + k * 1.3 + s * 2 * f, 67]], red))
      before(p, q => { pane(q, [53, y - 6], [10, 9 - beat * 7 + (beat < 0 ? 6 : 0)], 17) }); return
    }
    const cx = 52, y = 35 + d, tip = 15 - beat * 11
    for (const u of [-1, 1]) { pane(p, [cx + u * 5, y - 2], [cx + u * 40, tip + 22 + beat * 3], 13, 0.8); before(p, q => pane(q, [cx + u * 5, y - 5], [cx + u * 46, tip + 2], 16)) }
    for (const u of [-1, 1]) for (const [a, b, c, k] of [[20, 1, 22, 1], [16, 8, 15, -1], [10, 13, 8, 1]]) { const m = u * k * s * 2; before(p, q => shank(q, [[cx + u * 5, y + 4], [cx + u * a, y - 5 + b], [cx + u * (c + 3), y + 14 + b * 0.5], [cx + u * c + m, 67 - (k < 0 ? 3 : 0)]], back ? red : lit(red, k < 0 ? 0.75 : 0.95))) }
    if (back) {
      for (const u of [-1, 1]) feeler(p, [[cx + u * 4 - 1, y - 14], [cx + u * 9 - 1, y - 25 + s * u], [cx + u * 15 - 1, y - 28 + s * u], [cx + u * 20 - 1, y - 23 + s * u]])
      before(p, q => gloss(q, cx, y - 12, 9, 8, lit(red, 0.9))); for (const u of [-1, 1]) p.ellipse(cx + u * 8, y - 11, 2.5, 4, eye)
      before(p, q => { gloss(q, cx, y - 2, 9.5, 8); q.line(cx, y - 9, cx, y + 4, deep) }); before(p, q => { const a = cx + s; gloss(q, a, y + 15, 10.5, 13.5); for (const v of [7, 12, 17, 22]) { const r = Math.sqrt(1 - ((v - 15) / 13.5) ** 2) * 10; q.line(a - r, y + v, a, y + v + 2, deep); q.line(a, y + v + 2, a + r - 1, y + v, deep) } q.rect(a - 1, y + 27, 2, 3, deep) }); return
    }
    before(p, q => gloss(q, cx + s, y + 12, 7, 10, lit(red, 0.72))); before(p, q => gloss(q, cx, y + 1, 10, 9))
    before(p, q => {
      q.poly([[cx - 9, y - 17], [cx - 4, y - 20], [cx + 4, y - 20], [cx + 9, y - 17], [cx + 11, y - 8], [cx + 7, y + 3], [cx + 3, y + 7], [cx - 3, y + 7], [cx - 7, y + 3], [cx - 11, y - 8]], ball(red, cx, y - 6, 12, 14)); q.ellipse(cx, y - 15, 4, 1.6, shine); q.line(cx, y - 12, cx, y + 2, deep); q.rect(cx - 3, y + 1, 7, 1, deep)
      for (const u of [-1, 1]) { const a = cx + u * 9; q.ellipse(a, y - 9, 4.5, 6, eye); q.rect(a - 2, y - 13, 2, 2, hex('#8a5a66')); for (const [i, j] of [[0, -11], [1, -8], [-2, -8], [0, -6]]) q.set(a + i, y + j, hex('#6a3a48')) }
    })
    for (const u of [-1, 1]) { const g = step % 2; before(p, q => q.poly([[cx + u * 6, y + 2], [cx + u * (8 + g), y + 7], [cx + u * (5 + g), y + 13], [cx + u * (g + 0.5), y + 14], [cx + u * 3, y + 9], [cx + u * 2, y + 5]], hex(u < 0 ? '#8a3526' : '#742a22'))); before(p, q => feeler(q, [[cx + u * 4 - 1, y - 18], [cx + u * 10 - 1, y - 28 + s * u], [cx + u * 17 - 1, y - 30 + s * u], [cx + u * 23 - 1, y - 24 + s * u], [cx + u * 24 - 1, y - 19 + s * u]])) }
  } },

  /** A gorilla in khaki battle dress with pouches on belt and strap, roaring: a long blade in either hand, one up and one across the chest, and a hatchet held in one foot. */
  guerrillaGorilla: { w: 72, h: 62, body: 36, paint(p, view, step) {
    const fur = hex('#3d3a47'), furHi = hex('#656274'), face = hex('#6f6672'), khaki = hex('#a08552'), pants = hex('#7c6540'), strap = hex('#505a30'), pouch = hex('#a3ac62'), steel = hex('#cbd3de'), s = legs(step), d = sink(step), foot = 60, side = view === 'side', back = view === 'back', cx = 36, e = back ? -1 : 1, X = (u: number) => cx + e * u
    const shag = (t = 1): Fill => (x, y) => lit((x + Math.floor(y / 4) * 3 + 200) % 6 === 0 && y % 4 < 3 ? furHi : (x + Math.floor(y / 4) * 3 + 200) % 6 === 3 && y % 4 > 1 ? lit(fur, 0.72) : fur, t)
    const cut = (q: Pixels, [x, y]: Pt, [u, v]: Pt) => { const n = Math.hypot(u - x, v - y), a = (u - x) / n, b = (v - y) / n; bar(q, [x - a * 3, y - b * 3], [x + a * 2, y + b * 2], 3, hex('#5a3d2c')); bar(q, [x + a * 2, y + b * 2], [x + a * (n - 5), y + b * (n - 5)], 3.5, steel, 5); q.poly([[x + a * (n - 5) - b * 2.5, y + b * (n - 5) + a * 2.5], [u, v], [x + a * (n - 5) + b * 2.5, y + b * (n - 5) - a * 2.5]], steel); q.line(x + a * 3, y + b * 3, u - a, v - b, WHITE) }
    const axe = (q: Pixels, x: number, y: number, dir: number) => { q.line(x - dir * 6, y + 2, x + dir * 11, y - 3, hex('#6c4a30'), 2); q.poly([[x + dir * 8, y - 4], [x + dir * 12, y - 5], [x + dir * 15, y - 10], [x + dir * 17, y - 1], [x + dir * 14, y + 2], [x + dir * 9, y]], steel); q.line(x + dir * 15, y - 9, x + dir * 16, y - 2, WHITE) }
    const fist = (q: Pixels, x: number, y: number) => { q.ellipse(x, y, 3.6, 3.2, face); q.rect(x - 2, y, 1, 2, fur); q.rect(x + 1, y, 1, 2, fur) }
    const arm = (q: Pixels, at: Pt[], t: number) => { limb(q, at, 9.5, shag(t), 7); q.ellipse(at[0][0], at[0][1], 6, 5.5, ball(lit(khaki, t), at[0][0], at[0][1], 6, 5.5)) }
    if (side) {
      const leg = (q: Pixels, k: number, t: number, held: boolean) => { const up = k > 0 ? 3 : 0, x = cx - 1 + k * 7; bar(q, [cx - 1, 42 + d], [cx + 2 + k * 5, 49 + d - up], 11, lit(pants, t), 9); bar(q, [cx + 2 + k * 5, 49 + d - up], [x, 56 - up], 8, lit(pants, t)); q.rect(x - 3, foot - 6 - up, 7, 3, shag(t)); q.rect(x - 4, foot - 3 - up, 11, 4, lit(face, t)); if (held) { axe(q, x + 4, foot - 2 - up, 1); q.rect(x + 2, foot - 4 - up, 4, 2, face) } }
      before(p, q => { cut(q, [57 - s * 2, 23 + d], [65 - s, 5 + d]); arm(q, [[38, 25 + d], [49 - s, 30 + d], [57 - s * 2, 23 + d]], 0.72); fist(q, 57 - s * 2, 23 + d) })
      leg(p, -s, 0.7, false); before(p, q => leg(q, s, 1, true))
      before(p, q => { q.poly([[25, 22 + d], [31, 17 + d], [41, 19 + d], [45, 27 + d], [44, 39 + d], [41, 44 + d], [29, 44 + d], [25, 36 + d]], slab(khaki, 25, 20)); q.rect(28, 39 + d, 16, 3, strap); for (const u of [29, 35, 40]) { q.rect(u, 38 + d, 4, 5, pouch); q.rect(u, 40 + d, 4, 1, lit(strap, 0.8)) } q.line(31, 19 + d, 43, 35 + d, strap, 3); for (const [u, v] of [[36, 26], [40, 31]]) q.rect(u, v + d, 4, 4, pouch) })
      before(p, q => { const y = d; q.ellipse(41, 13 + y, 8, 9, shag()); q.ellipse(38, 7 + y, 5, 4, shag()); q.poly([[43, 8 + y], [48, 9 + y], [49, 13 + y], [52, 15 + y], [51, 17 + y], [45, 17 + y], [43, 14 + y]], face); q.rect(44, 8 + y, 5, 2, lit(fur, 0.7)); q.rect(46, 10 + y, 2, 2, WHITE); q.rect(47, 10 + y, 1, 2, INK); q.rect(45, 17 + y, 6, 5, hex('#a33a3c')); q.rect(44, 22 + y, 7, 2, face); q.rect(49, 17 + y, 2, 3, WHITE); q.rect(46, 20 + y, 3, 2, hex('#e08a80')); q.rect(49, 20 + y, 2, 2, WHITE); q.rect(38, 12 + y, 3, 4, face) })
      before(p, q => { const k = s * 2; cut(q, [47 + k, 34 + d], [29 + k, 48 + d]); arm(q, [[32, 25 + d], [35 + k * 0.5, 34 + d], [46 + k, 34 + d]], 1); fist(q, 47 + k, 34 + d) }); return
    }
    const leg = (q: Pixels, u: number, up: number, t: number, held: boolean) => { const x = X(u), o = Math.sign(u) * e; bar(q, [X(u * 0.6), 42 + d], [x, 50 + d * 0.5 - up], 12, lit(pants, t), 10); bar(q, [x, 50 - up], [x, 56 - up], 9, lit(pants, t)); q.rect(x - 4, foot - 6 - up, 8, 3, shag(t)); q.rect(x - 5 + (o > 0 ? 1 : 0), foot - 3 - up, 10, 4, lit(face, t)); if (held) { axe(q, x + o * 3, foot - 2 - up, o); q.rect(x - 2, foot - 4 - up, 2, 3, lit(face, 1.2)); q.rect(x + 1, foot - 4 - up, 2, 3, lit(face, 1.2)) } }
    const raised = (q: Pixels) => { const k = s; cut(q, [X(25), 19 + d - k], [X(32), 2 + d - k]); arm(q, [[X(12), 24 + d], [X(20), 27 + d], [X(25), 19 + d - k]], back ? 1 : 0.9); fist(q, X(25), 19 + d - k) }
    const across = (q: Pixels) => { const k = s; cut(q, [X(-4), 33 + d + k], [X(-27), 41 + d + k]); arm(q, [[X(-12), 24 + d], [X(-19), 32 + d], [X(-6), 33 + d + k]], 1); fist(q, X(-5), 33 + d + k) }
    if (back) before(p, across)
    before(p, q => leg(q, -8, s > 0 ? 3 : 0, back ? 0.85 : 1, false)); before(p, q => leg(q, 9, 1 + (s < 0 ? 3 : 0), back ? 1 : 0.88, true))
    before(p, raised)
    before(p, q => {
      q.poly([[cx - 11, 20 + d], [cx - 5, 17 + d], [cx + 5, 17 + d], [cx + 11, 20 + d], [cx + 13, 30 + d], [cx + 11, 44 + d], [cx - 11, 44 + d], [cx - 13, 30 + d]], slab(khaki, cx - 13, 26)); q.rect(cx - 12, 39 + d, 24, 3, strap)
      for (const u of back ? [-9, 5] : [-11, -5, 2, 8]) { q.rect(cx + u, 38 + d, 5, 5, pouch); q.rect(cx + u, 40 + d, 5, 1, lit(strap, 0.8)) }
      q.line(X(8), 18 + d, X(-10), 37 + d, strap, 3); if (!back) for (const [u, v] of [[4, 22], [0, 27]]) { q.rect(cx + u, v + d, 5, 4, pouch); q.rect(cx + u, v + 1 + d, 5, 1, strap) }
    })
    before(p, q => {
      const y = d; q.ellipse(cx, 13 + y, 9.5, 9, shag()); q.ellipse(cx, 6 + y, 5.5, 4, shag()); for (const [u, v] of [[-7, 4], [-4, 2], [0, 1], [3, 2], [6, 4]]) q.rect(cx + u, v + y, 2, 3, u % 2 ? furHi : fur); for (const u of [-1, 1]) q.ellipse(cx + u * 9, 12 + y, 2, 2.6, face); if (back) return
      q.ellipse(cx, 11 + y, 7, 4.5, face); q.ellipse(cx, 18 + y, 7, 6, face); for (const u of [-1, 1]) q.line(cx + u * 7 - (u > 0 ? 1 : 0), 7 + y, cx + u * 1.5 - 0.5, 9 + y, lit(fur, 0.6), 2); for (const u of [-5, 2]) { q.rect(cx + u, 10 + y, 3, 2, WHITE); q.rect(cx + u + 1, 10 + y, 1, 2, INK) } q.rect(cx - 2, 13 + y, 1, 1, INK); q.rect(cx + 1, 13 + y, 1, 1, INK)
      q.rect(cx - 4, 15 + y, 8, 7, hex('#a33a3c')); q.rect(cx - 3, 19 + y, 6, 2, hex('#e08a80')); q.rect(cx - 4, 15 + y, 8, 1, WHITE); q.rect(cx - 4, 16 + y, 2, 2, WHITE); q.rect(cx + 2, 16 + y, 2, 2, WHITE); q.rect(cx - 4, 21 + y, 1, 1, WHITE); q.rect(cx + 3, 21 + y, 1, 1, WHITE)
    })
    if (!back) before(p, across)
  } },

  /** A ghoul with ears like a bat's, clawing itself out of its grave: a blue crown, a pale face that is all white eyes and fangs, raw pink shoulders, torn blue skin hung from its arms, and the earth still flying about it. */
  unlivingLegionnaire: { w: 76, h: 54, body: 31, paint(p, view, step) {
    const blue = hex('#3f74c4'), deep = hex('#27407e'), pink = hex('#d2689a'), rose = hex('#f0a0bc'), wan = hex('#cfd8cc'), soil = hex('#5f4736'), loam = hex('#3a2a26'), s = legs(step), d = sink(step), side = view === 'side', back = view === 'back', cx = 38, e = back ? -1 : 1, X = (u: number) => cx + e * u
    const earth = (q: Pixels, near: boolean) => {
      if (!near) { q.ellipse(cx, 45, 24, 6, soil); q.ellipse(cx, 45, 18, 4, loam); return }
      q.poly([[14, 46], [20, 47], [26, 49 - d], [33, 48], [40, 49], [47, 47 + d], [55, 47], [62, 45], [65, 50], [58, 53], [18, 53], [11, 50]], (x, y) => ((x * 3 + y * 7) % 13 < 3 ? lit(soil, 1.3) : (x * 5 + y * 3) % 11 < 2 ? loam : soil)); for (const [x, y, c] of [[22, 50, '#c98a3c'], [44, 51, '#a8642c'], [56, 49, '#c98a3c']] as [number, number, string][]) q.rect(x, y, 3, 1, hex(c))
    }
    /** A hand of long hooked fingers, reaching one way. */
    const hand = (q: Pixels, [x, y]: Pt, dy: number, f: RGB) => { q.ellipse(x, y, 3, 2.6, f); for (const [u, v] of [[-4, 5], [-1, 7], [2, 7], [5, 4]]) { q.line(x + u * 0.5, y, x + u, y + dy * v * 0.6, f, 2); q.line(x + u, y + dy * v * 0.6, x + u + (dy < 0 ? 1 : 0), y + dy * v, lit(f, 1.3)) } }
    /** Torn skin below an arm, in points. */
    const rag = (q: Pixels, at: Pt[], f: RGB) => { q.poly(at, (x, y) => ((x * 2 + y + 100) % 9 < 2 ? lit(f, 0.72) : f)) }
    const ear = (q: Pixels, x: number, y: number, dir: number, t: number, inside: boolean) => { q.poly([[x, y - 3], [x + dir * 7, y - 8], [x + dir * 18, y - 9], [x + dir * 15, y - 1], [x + dir * 8, y + 5], [x, y + 6]], lit(blue, t)); if (inside) { q.poly([[x + dir * 3, y - 2], [x + dir * 8, y - 5], [x + dir * 15, y - 7], [x + dir * 12, y - 1], [x + dir * 6, y + 3]], lit(deep, t * 1.1)); q.line(x + dir * 4, y, x + dir * 12, y - 5, lit(pink, t)) } }
    before(p, q => earth(q, false))
    if (side) {
      const k = s * 3
      before(p, q => { rag(q, [[36, 26 + d], [50, 22 + d - k], [48, 31 + d], [44, 29 + d], [42, 36 + d], [37, 34 + d]], deep); limb(q, [[39, 27 + d], [53, 30 + d - k], [63, 21 + d - k]], 5, lit(pink, 0.8), 4); hand(q, [64, 18 + d - k], -1, lit(rose, 0.85)) })
      before(p, q => { q.poly([[24, 32 + d], [30, 24 + d], [39, 22 + d], [45, 27 + d], [44, 36 + d], [39, 47], [27, 47]], (x, y) => ((x + y * 3) % 10 < 2 ? lit(pink, 0.72) : x < 31 ? blue : pink)); q.line(34, 27 + d, 41, 31 + d, rose) })
      before(p, q => { limb(q, [[40, 41 + d], [48, 39 + d + s], [51, 47]], 6, blue, 5); q.rect(49, 46, 9, 3, blue); q.rect(56, 48, 3, 1, wan) })
      before(p, q => ear(q, 38, 11 + d, -1, 0.72, false))
      before(p, q => { const y = d; q.ellipse(44, 13 + y, 9, 9.5, (a, b) => (a > 46 && b > 7 + y ? wan : (a * 3 + b) % 10 === 0 ? deep : blue)); q.poly([[45, 9 + y], [54, 10 + y], [57, 14 + y], [54, 16 + y], [54, 24 + y], [47, 25 + y], [44, 18 + y]], wan); q.rect(46, 8 + y, 7, 2, deep); q.rect(49, 10 + y, 4, 3, WHITE); q.rect(51, 11 + y, 1, 1, INK); q.rect(48, 16 + y, 6, 7, hex('#5c1c34')); for (const u of [48, 50, 52]) { q.rect(u, 16 + y, 1, 2, WHITE); q.rect(u, 21 + y, 1, 2, WHITE) } q.rect(53, 16 + y, 1, 3, WHITE) })
      before(p, q => ear(q, 42, 12 + d, -1, 1, true))
      before(p, q => { rag(q, [[29, 27 + d], [37, 29 + d], [44 + k, 38], [37, 36 + d], [35, 43], [31, 38 + d], [27, 44], [26, 34 + d]], blue); limb(q, [[33, 28 + d], [39 + k * 0.5, 35 + d], [47 + k, 40]], 6, pink, 4); hand(q, [48 + k, 41], 1, lit(blue, 1.15)) })
      before(p, q => earth(q, true)); return
    }
    // One arm is flung up, the other takes hold of the ground.
    const up = (q: Pixels) => { const k = s * 2; rag(q, [[X(-8), 25 + d], [X(-17), 27 + d], [X(-25), 20 + d - k], [X(-24), 29 + d], [X(-20), 28 + d], [X(-20), 36 + d], [X(-15), 33 + d], [X(-13), 41], [X(-8), 37 + d]], blue); limb(q, [[X(-9), 26 + d], [X(-19), 25 + d], [X(-25), 15 + d - k]], 6, pink, 4); q.line(X(-10), 25 + d, X(-17), 24 + d, rose); hand(q, [X(-26), 13 + d - k], -1, rose) }
    const down = (q: Pixels) => { const k = s * 2; rag(q, [[X(8), 26 + d], [X(17), 27 + d], [X(20), 33 + d], [X(16), 32 + d], [X(15), 40], [X(11), 35 + d], [X(8), 41]], lit(blue, 0.85)); limb(q, [[X(9), 26 + d], [X(19), 28 + d], [X(21 + k * 0.5), 39]], 6, lit(pink, 0.92), 4); q.line(X(11), 25 + d, X(18), 27 + d, rose); hand(q, [X(21 + k * 0.5), 41], 1, lit(blue, 1.15)) }
    before(p, up); before(p, down)
    before(p, q => { q.poly([[cx - 11, 24 + d], [cx, 21 + d], [cx + 11, 24 + d], [cx + 9, 34 + d], [cx + 7, 48], [cx - 7, 48], [cx - 9, 34 + d]], (x, y) => ((x * 2 + y * 3) % 13 < 2 ? lit(pink, 0.74) : x > cx + 5 ? lit(pink, 0.8) : pink)); if (back) { rag(q, [[cx - 11, 24 + d], [cx, 21 + d], [cx + 11, 24 + d], [cx + 9, 37], [cx + 5, 34], [cx + 2, 42], [cx - 2, 36], [cx - 6, 42], [cx - 9, 36]], blue); q.line(cx, 24 + d, cx, 35, deep) } else { q.line(cx - 8, 29 + d, cx - 2, 31 + d, rose); q.line(cx + 2, 31 + d, cx + 8, 29 + d, rose); q.line(cx, 31 + d, cx, 42, lit(pink, 0.66)); for (const v of [35, 39]) q.line(cx - 5, v, cx + 5, v, lit(pink, 0.74)) } })
    if (!back) before(p, q => { limb(q, [[cx + 5, 41], [cx + 9, 40 + s], [cx + 8, 47]], 7, blue, 5); q.rect(cx + 5, 46, 8, 4, blue); for (const u of [5, 8, 11]) q.rect(cx + u, 49, 1, 2, wan) })
    for (const u of [-1, 1]) before(p, q => ear(q, cx + u * 7, 12 + d, u, u < 0 ? 1 : 0.85, !back))
    before(p, q => {
      const y = d; q.ellipse(cx, 12 + y, 9.5, 9.5, ball(blue, cx, 12 + y, 9.5, 9.5)); q.line(cx - 4, 4 + y, cx - 5, 8 + y, deep); q.line(cx + 2, 3 + y, cx + 3, 8 + y, deep); if (back) { q.line(cx, 6 + y, cx - 1, 18 + y, deep); return }
      q.poly([[cx - 8, 9 + y], [cx - 1, 11 + y], [cx + 1, 11 + y], [cx + 8, 9 + y], [cx + 8, 17 + y], [cx + 5, 26 + y], [cx - 5, 26 + y], [cx - 8, 17 + y]], (x, v) => (v < 10 + y + (x * 5) % 3 || (Math.abs(x + 0.5 - cx) < 2 && v < 14 + y) || (Math.abs(x + 0.5 - cx) > 6 && v < 17 + y + x % 2) ? lit(blue, x > cx + 4 ? 0.95 : 1.15) : x > cx + 4 ? lit(wan, 0.8) : v > 24 + y ? lit(wan, 0.9) : wan)); for (const u of [-7, 2]) { q.rect(cx + u, 10 + y, 5, 4, hex('#7f8ea0')); q.rect(cx + u, 10 + y, 5, 3, WHITE); q.rect(cx + u + 2, 11 + y, 1, 1, INK) } q.line(cx - 8, 7 + y, cx - 2, 9 + y, deep, 2); q.line(cx + 7, 7 + y, cx + 1, 9 + y, deep, 2); q.rect(cx - 2, 14 + y, 1, 1, INK); q.rect(cx + 1, 14 + y, 1, 1, INK)
      q.ellipse(cx, 20 + y, 5, 5, hex('#5c1c34')); q.rect(cx - 2, 22 + y, 4, 2, hex('#b8475c')); for (const u of [-4, -2, 1, 3]) { q.rect(cx + u, 16 + y, 1, Math.abs(u + 0.5) > 3 ? 4 : 2, WHITE); q.rect(cx + u, 23 + y - (Math.abs(u + 0.5) > 3 ? 1 : 0), 1, 2, WHITE) }
    })
    before(p, q => earth(q, true))
  }, spark(p, _view, step) {
    for (const [x, y, k] of [[12, 38, 0], [20, 41, 2], [58, 36, 1], [66, 41, 3], [62, 30, 2]]) { const t = (step + k) % 4, v = y - [0, 4, 6, 3][t]; p.rect(x + (x < 38 ? -t : t) * 0.7, v, 2, 2, hex(k % 2 ? '#c98a3c' : '#6b4e3a')) }
  } },

  /** A little crowd of ordinary people with their faces turned up in delight: a bearded father in glasses and a brown leather jacket with a small child in red on his arm who reaches for the sky, a woman with brown curls hugging her drawing, a fair-haired woman in pale blue, and someone in a gray hood with a knapsack. */
  crowdOfTrueBelievers: { w: 84, h: 46, body: 32, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', fair = hex('#f0c4a0'), brown = hex('#8e5a40'), jacket = hex('#6e4630'), curls = hex('#4a2c26'), blond = hex('#ecc468'), sky = hex('#a9c6e2'), gray = hex('#8a93a6'), jeans = hex('#4a587e'), s = legs(step)
    const arm = (q: Pixels, at: Pt[], f: RGB, skin: RGB) => { limb(q, at, 3.6, f, 3); const [x, y] = at[at.length - 1]; q.rect(x - 1, y - 1, 3, 3, skin) }
    const blonde = (x: number, foot: number) => before(p, q => { const m = fan(q, { x, foot, skin: fair, hair: blond, top: sky, legs: hex('#5d5a78'), style: 'long', phase: -1, hop: step === 2 ? 1 : 0 }, view, step); if (!side && !back) { q.rect(x - 2, m.y, 4, 1, fair); arm(q, [[x - 5, m.y + 3], [x - 6, m.y + 8], [x - 1, m.y + 6]], lit(sky, 1.1), fair); arm(q, [[x + 5, m.y + 3], [x + 5, m.y + 8], [x + 2, m.y + 6]], lit(sky, 0.85), fair) } else if (side) arm(q, [[x, m.y + 3], [x + 2, m.y + 8], [x + 6, m.y + 4 - s]], lit(sky, 0.85), fair) })
    const hood = (x: number, foot: number) => before(p, q => { const m = fan(q, { x, foot, skin: hex('#d9a47e'), hair: hex('#4b4550'), top: gray, legs: hex('#3f4560'), style: 'hood', phase: 1 }, view, step); if (back) { q.rect(x - 4, m.y + 2, 8, 9, slab(hex('#5f7fa6'), x - 4, 8)); q.rect(x - 3, m.y + 6, 6, 4, hex('#86a3c4')); q.rect(x - 3, m.y + 7, 6, 1, hex('#48627f')) } else if (side) q.rect(x - 8, m.y + 1, 5, 9, slab(hex('#5f7fa6'), x - 8, 5)); arm(q, side ? [[x, m.y + 3], [x + 3, m.y + 7], [x + 7, m.y + 3 - s]] : [[x + (back ? 5 : -5), m.y + 3], [x + (back ? 8 : -8), m.y - 2], [x + (back ? 8 : -8), m.y - 9 + s]], lit(gray, 0.85), hex('#d9a47e')) })
    const curly = (x: number, foot: number) => before(p, q => { const m = fan(q, { x, foot, skin: brown, hair: curls, top: hex('#557a80'), legs: jeans, style: 'curls', phase: 1, hop: step === 0 ? 1 : 0 }, view, step); if (back) return; const l = side ? x + 2 : x - 3; if (!side) { q.rect(x - 2, m.y, 4, 1, brown) } q.rect(l, m.y + 3, side ? 3 : 6, 7, hex('#f3ead8')); if (!side) { q.line(l + 1, m.y + 5, l + 3, m.y + 4, hex('#8d8494')); q.rect(l + 2, m.y + 8, 3, 1, hex('#8d8494')) } arm(q, side ? [[x - 1, m.y + 3], [x, m.y + 8], [x + 4, m.y + 7]] : [[x - 5, m.y + 3], [x - 5, m.y + 8], [x - 1, m.y + 7]], brown, brown); if (!side) arm(q, [[x + 5, m.y + 3], [x + 5, m.y + 9], [x + 2, m.y + 7]], lit(brown, 0.85), brown) })
    /** The child, sitting on an arm and reaching up and out. */
    const child = (q: Pixels, x: number, y: number, dir: number) => {
      const red = hex('#c8403e'), wave = s * 2; q.rect(x - 3, y, 7, 7, slab(red, x - 3, 7)); q.rect(x - 3, y + 6, 3, 5, hex('#5b4a86')); q.rect(x + 1, y + 6, 3, 5, hex('#4a3b70')); arm(q, [[x + dir * 2, y + 2], [x + dir * 7, y - 2 - wave]], red, fair); if (!side) arm(q, [[x - dir * 2, y + 2], [x - dir * 4, y + 5]], red, fair)
      q.rect(x - 4, y - 7, 8, 7, fair); q.rect(x - 3, y - 8, 7, 9, fair); q.rect(x - 4, y - 8, 8, 2, curls); q.rect(x - 3, y - 9, 6, 1, lit(curls, 1.3)); if (back) { q.rect(x - 4, y - 8, 8, 6, curls); return }
      if (side) { q.rect(x - 4, y - 7, 4, 5, curls); q.rect(x + 2, y - 5, 1, 2, INK); q.rect(x + 2, y - 2, 2, 1, hex('#7c2b33')) } else { q.rect(x - 2, y - 5, 1, 2, INK); q.rect(x + 2, y - 5, 1, 2, INK); q.rect(x - 1, y - 2, 3, 2, hex('#7c2b33')); q.set(x - 3, y - 3, hex('#e98a80')); q.set(x + 3, y - 3, hex('#e98a80')) }
    }
    const father = (x: number, foot: number) => {
      const e = back ? -1 : 1; let y = 0
      if (back) before(p, q => child(q, x - 9, foot - 23 + sink(step), -1))
      before(p, q => {
        const m = fan(q, { x, foot, skin: fair, hair: hex('#5b3826'), top: jacket, legs: jeans, style: 'short', phase: -1 }, view, step), h = m.h, v = m.hy, beard = hex('#5b3826'); y = m.y
        if (!back) { if (side) { q.rect(h + 6, v + 9, 4, 2, beard); q.rect(h + 6, v + 3, 4, 1, INK); q.rect(h + 9, v + 3, 1, 4, INK); q.rect(h + 6, v + 6, 4, 1, INK); q.rect(h + 3, v + 4, 3, 1, INK) } else { q.rect(h + 2, v + 9, 7, 2, beard); q.rect(h + 2, v + 7, 1, 2, beard); q.rect(h + 8, v + 7, 1, 2, beard); for (const u of [1, 6]) { q.rect(h + u, v + 3, 4, 1, INK); q.rect(h + u, v + 6, 4, 1, INK); q.rect(h + u, v + 3, 1, 4, INK); q.rect(h + u + 3, v + 3, 1, 4, INK); q.rect(h + u + 1, v + 4, 2, 2, WHITE); q.rect(h + u + 2, v + 4, 1, 2, INK) } q.rect(x - 1, m.y + 1, 2, 9, hex('#3f4c66')); q.rect(x - 3, m.y, 2, 3, lit(jacket, 1.3)); q.rect(x + 1, m.y, 2, 3, lit(jacket, 1.3)) } }
        else q.rect(x - 5, m.y + 9, 11, 1, lit(jacket, 0.6))
        if (!side) arm(q, [[x - e * 6, m.y + 3], [x - e * 7, m.y + 8 + s]], lit(jacket, 1.15), fair)
      })
      if (!back) before(p, q => child(q, x + (side ? 11 : 9), foot - 23 + sink(step), 1))
      before(p, q => arm(q, side ? [[x - 1, y + 3], [x + 3, y + 9], [x + 12, y + 8]] : [[x + e * 6, y + 3], [x + e * 7, y + 9], [x + e * 11, y + 8]], lit(jacket, 1.1), fair))
    }
    if (side) { hood(13, 40); curly(71, 41); blonde(26, 43); father(43, 44) }
    else if (back) { father(49, 41); blonde(66, 43); curly(13, 42); hood(27, 44) }
    else { hood(58, 39); blonde(17, 42); curly(71, 43); father(33, 44) }
  } },
} satisfies Record<string, Beast>
