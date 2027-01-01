import { type Fill, hex, lit, mix, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, INK, legs, sink, slab, WHITE } from './tools.ts'

type Pt = [number, number]

/** A straight piece as thick one way as another, which may taper. */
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
const before = (p: Pixels, draw: (q: Pixels) => void, dark = 0.32) => {
  const q = new Pixels(p.w, p.h), own = new Pixels(p.w, p.h)
  draw(q); own.data.set(q.data); q.outline(dark)
  for (let y = 0; y < q.h; y++) for (let x = 0; x < q.w; x++) if (own.solid(x, y) || (q.solid(x, y) && p.solid(x, y))) { const k = (y * q.w + x) * 4; p.set(x, y, [q.data[k], q.data[k + 1], q.data[k + 2]]) }
}
/** A smooth way through the points, in small steps. */
const curve = (at: Pt[], fine = 12): Pt[] => {
  const out: Pt[] = []
  for (let i = 0; i + 1 < at.length; i++) {
    const a = at[Math.max(0, i - 1)], b = at[i], c = at[i + 1], d = at[Math.min(at.length - 1, i + 2)]
    for (let k = 0; k < fine; k++) { const t = k / fine, f = (j: 0 | 1) => 0.5 * (2 * b[j] + (c[j] - a[j]) * t + (2 * a[j] - 5 * b[j] + 4 * c[j] - d[j]) * t * t + (3 * b[j] - a[j] - 3 * c[j] + d[j]) * t * t * t); out.push([f(0), f(1)]) }
  }
  out.push(at[at.length - 1]); return out
}
/** A length of cloth along a curve: two folds in it, and a bright edge. */
const ribbon = (p: Pixels, at: Pt[], wide: (t: number) => number, f: RGB) => before(p, q => {
  const c = curve(at, 30), n = c.length - 1, dim = lit(f, 0.84), low = lit(f, 0.68)
  c.forEach(([x, y], i) => { const r = wide(i / n), a = c[Math.max(0, i - 1)], b = c[Math.min(n, i + 1)], l = Math.hypot(b[0] - a[0], b[1] - a[1]) || 1, u = -(b[1] - a[1]) / l, v = (b[0] - a[0]) / l; for (let k = -r; k <= r; k += 0.4) { const t = k / r; q.rect(Math.round(x + u * k), Math.round(y + v * k), 1, 1, t > 0.8 ? low : Math.abs(t - 0.05 - 0.3 * Math.sin(i * 0.05)) < 0.1 || t < -0.82 ? dim : Math.abs(t + 0.5 - 0.2 * Math.sin(i * 0.07)) < 0.07 ? dim : t > 0.35 ? lit(f, 0.94) : f) } })
})

const LINEN = hex('#f1eee2'), UMBER = hex('#7d4b2c'), BRASS = hex('#dca93a')

/** Time Spiral. */
export const TIMESPIRAL = {
  /** A tall bald man who has all the time there is: a stern brown face with long red earrings, a slate-blue coat edged in gold over white sleeves, a wine-red sash, a white scarf on a wind of its own, and two dark clubs with golden hooks held low. */
  teferi: { w: 94, h: 82, body: 52, paint(p, view, step) {
    const s = legs(step), d = sink(step), back = view === 'back', side = view === 'side', w = [0, 1.6, 0, -1.6][step % 4], foot = 79, cx = 47, hy = 19 + d, top = 29 + d, e = back ? -1 : 1, X = (u: number) => cx + e * u
    const blue = hex('#55709c'), navy = hex('#34466a'), wine = hex('#8c2f3a'), dark = hex('#3a2c30'), red = hex('#b8473a'), skin = ball(UMBER, cx - 1, hy, 7, 9)
    const club = (q: Pixels, a: Pt, b: Pt) => {
      const n = Math.hypot(b[0] - a[0], b[1] - a[1]), u = (b[0] - a[0]) / n, v = (b[1] - a[1]) / n
      bar(q, a, b, 3.6, (x, y) => { const t = (x - a[0]) * u + (y - a[1]) * v, k = (x - a[0]) * v - (y - a[1]) * u; return (Math.floor(t) + 60) % 4 === 0 ? hex('#8d7f86') : k * (u < 0 ? -1 : 1) > 0.5 ? hex('#4a4050') : hex('#2b2430') }, 6)
      q.ellipse(b[0] + u, b[1] + v, 3.4, 3.4, ball(BRASS, b[0] + u, b[1] + v, 3.4, 3.4))
      curve([[b[0] + u * 2, b[1] + v * 2], [b[0] + u * 7, b[1] + v * 4], [b[0] + u * 11, b[1] + v], [b[0] + u * 11, b[1] - 4], [b[0] + u * 6, b[1] - 6]], 7).forEach(([x, y], i) => { const r = 2.3 - i * 0.055; q.ellipse(x, y, r, r, i > 18 ? hex('#ffe59a') : BRASS) })
    }
    const boot = (q: Pixels, x: number, lift: number, t: number) => { q.rect(x - 3, foot - 9 - lift, 6, 8, lit(hex('#4d3a36'), t)); q.rect(x - 3, foot - 2 - lift, side ? 8 : 6, 3, lit(dark, t)); q.rect(x - 3, foot - 7 - lift, 6, 1, lit(BRASS, t)) }
    const fist = (q: Pixels, x: number, y: number) => { q.ellipse(x, y, 3, 2.6, UMBER); q.rect(x - 2, y - 1, 4, 1, lit(UMBER, 1.2)) }
    const sleeve = (q: Pixels, a: Pt, b: Pt, c: Pt, f: Pt, t = 1) => { q.poly([a, b, c, f], (x, y) => { const k = ((x - f[0]) * (c[1] - f[1]) - (y - f[1]) * (c[0] - f[0])) / (Math.hypot(c[0] - f[0], c[1] - f[1]) || 1); return Math.abs(Math.abs(k) - 2.6) < 0.6 ? lit(red, t) : lit(LINEN, (Math.round(x) % 4 === 0 ? 0.84 : 1) * t) }) }
    if (side) {
      ribbon(p, [[cx - 2, top + 1], [cx - 10, top - 5 + w], [cx - 19, hy - 8 - w], [cx - 37, hy - 12 + w]], t => (4 + 2.4 * Math.sin(t * 3)) * (t > 0.6 ? 1 - (t - 0.6) * 2.1 : 1), LINEN)
      ribbon(p, [[cx - 2, top + 1], [cx - 12, top + 3 - w], [cx - 24, top + 9 + w], [cx - 21, top + 21 - w], [cx - 29, top + 33], [cx - 33 + w, top + 42]], t => (4.6 + 2 * Math.sin(t * 9)) * (t > 0.7 ? 1 - (t - 0.7) * 2.8 : 1), LINEN)
      before(p, q => { limb(q, [[cx + 3, top + 6], [cx + 9 - s * 2, top + 15], [cx + 13 - s * 3, top + 22]], 5, lit(dark, 0.9), 4); club(q, [cx + 9 - s * 3, top + 19], [cx + 26 - s * 3, top + 30]); fist(q, cx + 13 - s * 3, top + 22) })
      before(p, q => boot(q, cx - 1 - s * 7, s < 0 ? 2 : 0, 0.72)); before(p, q => boot(q, cx - 1 + s * 7, s > 0 ? 2 : 0, 1))
      const robe = 5 + Math.abs(s) * 3
      before(p, q => q.poly([[cx - 4, top + 18], [cx + 6, top + 18], [cx + 6 + robe, foot - 7], [cx - 2, foot - 7]], x => (Math.round(x) % 5 < 1 ? hex('#cfcabb') : LINEN)))
      before(p, q => { q.poly([[cx - 7, top + 18], [cx + 4, top + 18], [cx + 5 + s * 2, foot - 9], [cx - 9 - Math.abs(s) * 4, foot - 8]], (x, y) => (y > foot - 11 || x > cx + 2.5 + ((y - top - 18) / 30) * s * 2 ? BRASS : (Math.round(x - (y - top) * 0.1 * s) + 70) % 6 < 2 ? navy : blue)) })
      before(p, q => { q.poly([[cx - 7, top], [cx + 4, top], [cx + 8, top + 7], [cx + 6, top + 18], [cx - 7, top + 18]], slab(blue, cx - 8, 17)); q.poly([[cx + 3, top], [cx + 8, top + 7], [cx + 6, top + 13], [cx + 4, top + 12]], LINEN); q.line(cx + 2, top, cx + 4, top + 14, BRASS, 1) })
      before(p, q => { q.rect(cx - 7, top + 15, 14, 7, x => (Math.round(x) % 4 === 0 ? lit(wine, 0.75) : wine)); q.rect(cx - 7, top + 17, 14, 3, dark); q.rect(cx + 4, top + 16, 4, 5, BRASS) })
      before(p, q => { q.rect(cx - 1, hy + 5, 6, 6, lit(UMBER, 0.75)); q.ellipse(cx, hy - 1, 7.4, 8.4, skin); q.poly([[cx - 1, hy], [cx + 7, hy - 3], [cx + 7, hy + 1], [cx + 10, hy + 4], [cx + 7, hy + 5], [cx + 7, hy + 9], [cx + 2, hy + 9], [cx - 2, hy + 5]], UMBER); q.rect(cx + 3, hy - 2, 4, 1, hex('#3c2114')); q.rect(cx + 3, hy, 3, 2, WHITE); q.rect(cx + 5, hy, 1, 2, INK); q.rect(cx + 5, hy + 6, 3, 1, hex('#4a2418')); q.rect(cx + 4, hy + 9, 3, 1, lit(UMBER, 0.7)); q.rect(cx - 3, hy - 1, 3, 4, lit(UMBER, 0.78)); q.rect(cx - 2, hy, 1, 2, lit(UMBER, 1.15)); q.rect(cx - 3, hy - 7, 4, 2, lit(UMBER, 1.5)) })
      before(p, q => { q.rect(cx - 2, hy + 3, 2, 2, BRASS); q.rect(cx - 2, hy + 5, 2, 4 + d, red) })
      const ax = cx + 5 + s * 3
      before(p, q => { limb(q, [[cx, top + 10], [ax, top + 24]], 5.4, dark, 4.6); q.line(cx + 2, top + 17, ax + 1, top + 20, BRASS) })
      before(p, q => club(q, [ax - 5, top + 20], [ax + 13, top + 33])); before(p, q => fist(q, ax, top + 24))
      before(p, q => sleeve(q, [cx - 5, top + 2], [cx + 4, top + 2], [cx + 7 + s, top + 14], [cx - 5 + s, top + 16]))
      before(p, q => { q.poly([[cx - 8, top + 1], [cx - 3, top - 3], [cx + 4, top - 1], [cx + 5, top + 5], [cx - 6, top + 6]], lit(blue, 1.1)); q.line(cx - 6, top + 5, cx + 4, top + 4, BRASS); q.line(cx - 3, top - 2, cx + 3, top, BRASS) }); return
    }
    const scarf = () => {
      ribbon(p, [[X(4), top], [X(13), hy - 2 + w], [X(22), hy - 7 - w], [X(41), hy - 13 + w]], t => (2.6 + 4 * Math.sin(Math.min(1, t * 1.3) * 2.3)) * (t > 0.55 ? 1 - (t - 0.55) * 1.9 : 1), LINEN)
      ribbon(p, [[X(-5), top + 1], [X(-16), top - 2 - w], [X(-29), top + 1 + w], [X(-22), top + 14 - w], [X(-25), top + 26], [X(-33 + w), top + 43]], t => (4.4 + 2.2 * Math.sin(t * 9)) * (t > 0.7 ? 1 - (t - 0.7) * 2.8 : 1), LINEN)
    }
    if (!back) scarf()
    for (const u of [-1, 1]) before(p, q => boot(q, cx + u * 6, u * s > 0 ? 3 : 0, u > 0 ? 0.8 : 1))
    before(p, q => q.poly([[cx - 7, top + 18], [cx + 7, top + 18], [cx + 8, foot - 7], [cx - 8, foot - 7]], x => ((Math.round(x) + 2) % 5 < 1 ? hex('#cfcabb') : LINEN)))
    for (const u of [-1, 1]) before(p, q => { const k = u * s > 0 ? 2 : 0, x0 = back ? 0 : 2; q.poly([[cx + u * x0, top + 18], [cx + u * 9, top + 18], [cx + u * (15 + k), foot - 8 - k], [cx + u * (back ? 1 : 6), foot - 6 - k]], (x, y) => { const t = (y - top - 18) / (foot - top - 25), inn = (back ? 1 : x0 + 4 * t); return y > foot - 11 - k || Math.abs(x + 0.5 - cx) < inn + (back ? 0.4 : 2) ? BRASS : (Math.round(Math.abs(x - cx) - t * 5) + 70) % 6 < 2 ? navy : u > 0 ? lit(blue, 0.88) : blue }) })
    // Arms bare of cloth below the wide sleeves, in dark bracers.
    const arms = (u: number) => { before(p, q => { limb(q, [[X(u * 13), top + 10], [X(u * 16), top + 24 + u * s]], 5.4, dark, 4.6); q.rect(X(u * 15) - 2, top + 17, 5, 1, BRASS) }) }
    const sleeves = () => { for (const u of [-1, 1]) before(p, q => sleeve(q, [cx + u * 7, top + 1], [cx + u * 12, top + 1], [cx + u * 20, top + 14], [cx + u * 9, top + 17], u > 0 ? 0.92 : 1)) }
    if (back) { club(p, [X(-12), top + 21 - s], [X(-26), top + 34 - s]); before(p, q => club(q, [X(20), top + 20 + s], [X(10), top + 34 + s])) }
    arms(1); arms(-1)
    before(p, q => {
      q.poly([[cx - 10, top], [cx + 10, top], [cx + 11, top + 8], [cx + 8, top + 19], [cx - 8, top + 19], [cx - 11, top + 8]], slab(blue, cx - 11, 22))
      if (back) { q.line(cx - 1, top + 2, cx - 1, top + 18, navy); q.line(cx - 6, top + 2, cx - 5, top + 16, BRASS); q.line(cx + 5, top + 2, cx + 4, top + 16, BRASS) }
      else { q.poly([[cx - 5, top - 1], [cx + 5, top - 1], [cx + 1, top + 15], [cx - 1, top + 15]], LINEN); q.poly([[cx - 2, top - 1], [cx + 3, top - 1], [cx + 0.5, top + 6]], UMBER); q.line(cx - 6, top, cx - 2, top + 15, BRASS); q.line(cx + 5, top, cx + 1, top + 15, BRASS) }
    })
    before(p, q => { q.rect(cx - 9, top + 15, 18, 7, (x, y) => ((Math.round(x) + Math.round(y)) % 5 === 0 ? lit(wine, 0.72) : wine)); q.rect(cx - 9, top + 17, 18, 3, (x) => (Math.round(x) % 4 === 0 ? BRASS : dark)) })
    if (!back) before(p, q => { q.ellipse(cx, top + 18.5, 3.4, 3.2, BRASS); q.rect(cx - 1, top + 17, 2, 2, hex('#ffe59a')); q.line(cx + 3, top + 21, cx + 8 + w * 0.4, top + 33, BRASS); q.ellipse(cx, top + 27, 1.9, 2.4, BRASS); q.rect(cx - 0.5, top + 29, 1, 5, BRASS) })
    sleeves()
    for (const u of [-1, 1]) before(p, q => { q.poly([[cx + u * 4, top - 3], [cx + u * 12, top], [cx + u * 15, top + 5], [cx + u * 9, top + 6], [cx + u * 5, top + 3]], lit(blue, u > 0 ? 0.95 : 1.12)); q.line(cx + u * 14 - 0.5, top + 5, cx + u * 8 - 0.5, top + 5, BRASS); q.line(cx + u * 5 - 0.5, top - 2, cx + u * 12 - 0.5, top + 1, BRASS) })
    if (!back) { before(p, q => club(q, [X(-12), top + 20 - s], [X(-25), top + 33 - s])); before(p, q => club(q, [X(20), top + 20 + s], [X(6), top + 35 + s])) }
    for (const u of [-1, 1]) before(p, q => fist(q, X(u * 16), top + 24 + u * s))
    if (back) scarf()
    before(p, q => {
      q.rect(cx - 3, hy + 6, 6, 5, lit(UMBER, 0.72)); q.ellipse(cx, hy - 1, 7.4, 8.6, skin); for (const u of [-8, 7]) q.rect(cx + u, hy - 1, 1, 4, lit(UMBER, 0.85))
      if (back) { q.rect(cx - 4, hy - 7, 4, 2, lit(UMBER, 1.5)); q.rect(cx - 3, hy + 5, 6, 1, lit(UMBER, 0.7)); return }
      q.poly([[cx - 7, hy + 1], [cx + 7, hy + 1], [cx + 4, hy + 10], [cx - 4, hy + 10]], x => (x > cx + 3 ? lit(UMBER, 0.76) : UMBER)); q.rect(cx - 4, hy - 8, 4, 2, lit(UMBER, 1.5)); q.rect(cx - 3, hy - 5, 6, 1, lit(UMBER, 0.85))
      // A look that has waited three hundred years.
      for (const u of [-1, 1]) { const x = u < 0 ? cx - 5 : cx + 1; q.rect(x, hy - 1, 4, 1, hex('#3c2114')); q.rect(u < 0 ? x + 3 : x, hy, 1, 1, hex('#3c2114')); q.rect(x, hy + 1, 4, 2, WHITE); q.rect(x + 1, hy + 1, 2, 2, INK) }
      q.rect(cx - 1, hy + 2, 2, 3, lit(UMBER, 1.22)); q.rect(cx - 2, hy + 5, 4, 1, lit(UMBER, 0.6)); q.rect(cx - 2, hy + 7, 5, 1, hex('#4a2418')); q.rect(cx - 2, hy + 8, 4, 1, hex('#a05a48'))
    })
    for (const u of [-9, 7]) before(p, q => { q.rect(cx + u, hy + 3, 2, 2, BRASS); q.rect(cx + u, hy + 5, 2, 4 + d, red) })
  } },

  /** A sack of a doll, hunched in its rope seams and streaked with wet paint: a blue smear across its button eyes, a sewn grin that minds nothing, a red skull on its belly, stuffing at every hole, and long pins stuck in it whose heads are little silver faces. It carries an eye under one arm, and it isn't its own. */
  stuffyDoll: { w: 92, h: 72, body: 46, paint(p, view, step) {
    const s = legs(step), d = sink(step), back = view === 'back', side = view === 'side', foot = 69, cx = 45, by = 43 + d, e = back ? -1 : 1, X = (u: number) => cx + e * u, n = s * 1.2
    const sack = hex('#c2893a'), rope = hex('#8f5a30'), blue = hex('#3450c8'), red = hex('#c93a26'), green = hex('#4e9c3c'), wool = hex('#f3d9b4'), violet = hex('#7a62c4')
    const burlap = (x0: number, y0: number, rx: number, ry: number): Fill => { const f = ball(sack, x0, y0, rx, ry); return (x, y) => { const c = (f as (x: number, y: number) => RGB)(x, y), u = Math.floor(x), v = Math.floor(y); return (u + Math.floor(v / 6) * 3 + 90) % 6 === 0 && (v + 60) % 6 < 4 ? lit(c, 0.78) : c } }
    const seam = (q: Pixels, at: Pt[]) => curve(at, 9).forEach(([x, y], i) => q.rect(x - 1, y - 1, 2, 2, i % 4 < 2 ? rope : hex('#e0aa62')))
    const tuft = (q: Pixels, x: number, y: number, r = 2.6) => { for (const [u, v, k] of [[-0.9, 0.1, 1], [0.9, -0.2, 1], [-0.3, 0.9, 0.84], [0.7, 0.8, 0.8], [0, -0.7, 1.08]]) q.ellipse(x + u * r, y + v * r, r * 0.66, r * 0.66, lit(wool, k)); q.rect(x - r * 0.4, y, 1, 1, lit(wool, 0.7)); q.rect(x + r * 0.5, y + 0.5, 1, 1, lit(wool, 0.7)) }
    // A pin: a silver face on a twisted neck on a long needle.
    const pin = (x: number, y: number, x1: number, y1: number) => before(p, q => {
      const l = Math.hypot(x1 - x, y1 - y), u = (x1 - x) / l, v = (y1 - y) / l; q.line(x, y, x1, y1, hex('#c3c8d2'), 1)
      for (let i = 3; i < 9; i += 2) q.rect(x1 - u * i - 0.5, y1 - v * i - 0.5, 2, 2, i % 4 === 1 ? hex('#8d94a3') : hex('#e6ebf3'))
      q.ellipse(x1 + u * 2, y1 + v * 2, 3.6, 4.4, ball(hex('#cfd5df'), x1 + u * 2, y1 + v * 2, 3.6, 4.4)); const fx = Math.round(x1 + u * 2), fy = Math.round(y1 + v * 2); if (!back) { q.rect(fx - 2, fy - 1, 1, 1, INK); q.rect(fx + 1, fy - 1, 1, 1, INK); q.rect(fx - 1, fy + 2, 2, 1, hex('#5b606e')) }
    })
    const foot1 = (q: Pixels, x: number, lift: number, t: number, c: RGB) => { const y = foot - 5 - lift; q.ellipse(x, y, 7.5, 6, (a, b) => lit((burlap(x, y, 7.5, 6) as (x: number, y: number) => RGB)(a, b), t)); seam(q, [[x - 7, y + 3], [x, y + 5], [x + 7, y + 3]]); q.ellipse(x + 1, y - 3, 4, 1.6, c); q.rect(x + 3, y - 2, 2, 3, c) }
    const eyeball = (x: number, y: number) => before(p, q => { q.ellipse(x, y, 7, 7, ball(hex('#f0d9c4'), x, y, 7, 7)); q.line(x - 6, y + 2, x - 3, y + 4, red); q.line(x + 3, y + 5, x + 5, y + 3, red); if (back) { q.line(x - 3, y - 2, x + 2, y + 1, red); return } q.ellipse(x - (side ? -2 : 1), y - 1, 4.2, 4.2, hex('#f07a24')); q.ellipse(x - (side ? -2 : 1), y - 1, 2.8, 3.2, hex('#ffc23a')); q.rect(x - (side ? -2 : 1) - 0.5, y - 4, 1, 6, INK) })
    if (side) {
      pin(cx - 8, by - 10, cx - 19, by - 26 + n); pin(cx + 12, by - 6, cx + 30, by - 19 + n)
      before(p, q => foot1(q, cx + 1 - s * 7, s < 0 ? 3 : 0, 0.74, violet))
      before(p, q => limb(q, [[cx + 6, by - 7], [cx + 15, by - 1 - s]], 9, lit(sack, 0.72), 8)); eyeball(cx + 20, by + 2 - s)
      before(p, q => { q.ellipse(cx - 2, by, 17, 18, burlap(cx - 2, by, 17, 18)); q.ellipse(cx + 2, by + 6, 15, 13, burlap(cx, by, 18, 18)); seam(q, [[cx - 9, by - 15], [cx - 17, by - 4], [cx - 16, by + 8], [cx - 9, by + 17]]); q.poly([[cx + 12, by + 2], [cx + 17, by + 2], [cx + 16, by + 13], [cx + 13, by + 10], [cx + 9, by + 13]], red); q.rect(cx + 13, by + 5, 2, 3, hex('#7d4b18')); q.line(cx + 3, by - 9, cx + 13, by - 4, blue, 3) })
      pin(cx + 16, by + 8, cx + 35, by + 9 - n)
      before(p, q => foot1(q, cx - 1 + s * 7, s > 0 ? 3 : 0, 1, blue))
      const hx = cx + 4 + d, hy = by - 22
      before(p, q => { q.ellipse(hx, hy, 14, 14, burlap(hx, hy, 14, 14)); q.ellipse(hx + 6, hy + 6, 9, 7, burlap(hx, hy, 15, 15)); q.poly([[hx + 1, hy - 6], [hx + 14, hy - 4], [hx + 15, hy + 1], [hx + 7, hy + 3], [hx, hy]], blue); q.rect(hx + 2, hy, 2, 5, blue); q.rect(hx + 5, hy - 11, 6, 2, red); q.rect(hx + 8, hy - 12, 2, 4, red); q.ellipse(hx + 10, hy - 2, 3, 3, INK); q.rect(hx + 9, hy - 4, 1, 1, WHITE); q.rect(hx + 11, hy - 2, 1, 1, rope); q.poly([[hx + 4, hy + 5], [hx + 9, hy + 7], [hx + 15, hy + 5], [hx + 14, hy + 9], [hx + 9, hy + 11], [hx + 5, hy + 9]], LINEN); q.line(hx + 3, hy + 4, hx + 9, hy + 7, hex('#5a3212')); q.line(hx + 9, hy + 7, hx + 14, hy + 5, hex('#5a3212')); for (const u of [6, 9, 12]) q.rect(hx + u, hy + 7, 1, 4, rope); q.ellipse(hx + 1, hy + 9, 2.4, 2, green) })
      before(p, q => seam(q, [[hx + 6, hy - 13], [hx - 2, hy - 13], [hx - 11, hy - 7], [hx - 12, hy + 3], [hx - 6, hy + 12]])); before(p, q => tuft(q, hx - 5, hy - 3))
      before(p, q => { const ax = cx - 2 - s * 4; limb(q, [[cx - 5, by - 8], [ax - 3, by + 1], [ax, by + 9]], 11, burlap(ax - 2, by, 8, 13), 9); q.line(ax - 7, by - 6, ax + 1, by - 3, blue, 3); q.rect(ax - 4, by + 2, 7, 2, red); q.rect(ax - 3, by, 1, 7, red); q.rect(ax + 1, by, 1, 7, red); q.ellipse(ax + 1, by + 10, 2.5, 1.6, green); seam(q, [[ax - 8, by + 2], [ax - 5, by + 11], [ax + 1, by + 14]]) }); return
    }
    // The pins on the far side of it, then the sack.
    const needles = () => { pin(X(-10), by - 8, X(-26 + n * 0.5), by - 31); pin(X(11), by - 12, X(29), by - 33 + n); pin(X(9), by - 4, X(36), by - 18 - n) }
    if (back) needles()
    for (const u of [-1, 1]) before(p, q => foot1(q, cx + u * (back ? 9 : 11), u * s > 0 ? 3 : 0, u > 0 ? 0.88 : 1, u * e > 0 ? blue : LINEN))
    if (back) eyeball(X(-24), by + 9 - s)
    const arm = (u: number) => before(p, q => { const k = u * s, x = X(u * 21), y = by + 7 - k * 2; limb(q, [[X(u * 13), by - 9], [X(u * 20), by - 2], [x, y]], 11, burlap(X(u * 18), by, 9, 13), 10); if (u < 0) { q.line(X(-20) - 2, by - 6, X(-20) + 3, by - 3, blue, 3); q.rect(x - 3, by, 7, 2, red); q.rect(x - 2, by - 2, 1, 7, red); q.rect(x + 2, by - 2, 1, 6, red); q.ellipse(x, y + 2, 2.6, 1.6, green) } else { q.line(x - 1, by - 2, x, by + 9, violet, 3); tuft(q, X(17), by - 8, 2) } seam(q, [[x + e * u * 2, by - 7], [x + e * u * 5, by + 1], [x + e * u * 4, y + 3], [x - e * u * 1, y + 6]]) })
    arm(1); arm(-1)
    before(p, q => {
      q.ellipse(cx, by, 18, 18, burlap(cx, by, 18, 18)); q.ellipse(cx, by + 6, 17, 13, burlap(cx, by, 18, 19))
      if (back) { seam(q, [[cx, by - 16], [cx - 1, by], [cx, by + 18]]); q.line(cx - 12, by - 6, cx - 6, by - 1, blue, 3); q.ellipse(cx + 9, by + 5, 4, 2.4, red); q.rect(cx + 9, by + 6, 2, 5, red); q.ellipse(cx - 9, by + 9, 3, 1.8, green); return }
      q.line(X(13), by - 14, X(-15), by + 6, blue, 4); q.line(X(-13), by + 6, X(-13), by + 12, blue, 2)
      // The red skull, still running.
      const kx = cx + 2, ky = by + 5
      q.ellipse(kx, ky - 1, 9, 6.5, red); q.rect(kx - 5, ky + 4, 10, 4, red); for (const u of [-4, 0, 3]) q.rect(kx + u, ky + 7, 2, 2 + ((u + 4) % 3), red); for (const u of [-1, 1]) q.ellipse(kx + u * 4, ky, 2.5, 2.3, hex('#6e3a14')); q.rect(kx - 0.5, ky + 2, 1, 2, hex('#6e3a14')); q.rect(kx - 3, ky + 5, 1, 2, hex('#6e3a14')); q.rect(kx, ky + 5, 1, 2, hex('#6e3a14')); q.rect(kx + 3, ky + 5, 1, 2, hex('#6e3a14')); q.ellipse(X(12), by - 7, 2, 2.6, green)
    })
    if (back) before(p, q => tuft(q, cx - 6, by + 2, 3.2)); else { before(p, q => tuft(q, cx - 10, by - 1, 3.6)); eyeball(X(-24), by + 9 - s * 1) }
    const hx = X(2 + s), hy = by - 23
    before(p, q => {
      q.ellipse(hx, hy, 15, 13.5, burlap(hx, hy, 15, 14)); q.ellipse(hx, hy + 5, 12, 10, burlap(hx, hy, 15, 15))
      if (back) { seam(q, [[hx, hy - 13], [hx, hy], [hx, hy + 14]]); q.ellipse(hx - 7, hy - 2, 3, 2, blue); q.rect(hx - 7, hy, 2, 4, blue); q.ellipse(hx + 7, hy + 4, 2.4, 2, green); return }
      const k = hx, j = hy
      q.poly([[k - 11, j - 5], [k - 2, j - 4], [k + 12, j - 1], [k + 11, j + 4], [k, j + 2], [k - 11, j + 1]], blue); q.rect(k - 10, j + 1, 2, 4, blue)
      q.rect(k + 2, j - 9, 7, 2, red); q.rect(k + 4, j - 10, 2, 5, red); q.rect(k + 8, j - 7, 2, 4, red)
      q.ellipse(k - 5, j - 1.5, 3, 3, INK); q.rect(k - 7, j - 3, 1, 1, WHITE); q.rect(k - 5, j - 1, 1, 1, rope); q.ellipse(k + 6, j + 1.5, 3, 3, INK); q.rect(k + 4, j, 1, 1, WHITE); q.rect(k + 6, j + 2, 1, 1, rope)
      // The grin, sewn on crooked.
      const c = curve([[k - 8, j + 5], [k - 2, j + 10], [k + 7, j + 8]], 8); q.poly([...c, [k + 5, j + 11] as Pt, [k - 2, j + 13] as Pt, [k - 7, j + 9] as Pt], LINEN); c.forEach(([x, y]) => q.rect(x, y - 1, 1, 1, hex('#5a3212'))); for (const u of [-5, -2, 1, 4]) q.rect(k + u, j + 8, 1, 4, hex('#8f5a30')); q.ellipse(k - 11, j + 6, 1.8, 2.6, green)
    })
    before(p, q => seam(q, back ? [[hx - 13, hy + 7], [hx - 14, hy - 4], [hx, hy - 14], [hx + 14, hy - 4], [hx + 13, hy + 7]] : [[hx - 10, hy + 12], [hx - 14, hy + 4], [hx - 13, hy - 7], [hx - 3, hy - 14], [hx + 8, hy - 12], [hx + 14, hy - 5]])); before(p, q => tuft(q, hx - 2, hy - 9, 2.4))
    if (!back) { needles(); pin(X(6), by + 8, X(37), by + 4 + n) }
  } },

  /** A shaggy man on the point of leaving: bent knees wide apart, black hair everywhere, eyes that go left and right, a stone hammer on his back that he has never swung, odd plates of stone strapped to one arm and one leg, a basket of tusks in one hand, and a forked brass torch held out as far from himself as it will go. */
  norinTheWary: { w: 96, h: 70, body: 48, glow: 0.05, paint(p, view, step) {
    const s = legs(step), d = sink(step), back = view === 'back', side = view === 'side', foot = 67, cx = 44, e = back ? -1 : 1, X = (u: number) => cx + e * u
    const tan = hex('#a8683e'), hide = hex('#96603a'), strap = hex('#54301e'), stone = hex('#a7a396'), slate = hex('#6a675f'), mane = hex('#2b1d1c'), sand = hex('#c99a5c'), ivory = hex('#f0dda6')
    const plate = (q: Pixels, a: Pt, b: Pt, wide: number) => { bar(q, a, b, wide, (x, y) => (x + y > (a[0] + b[0] + a[1] + b[1]) / 2 + 1 ? lit(stone, 0.82) : lit(stone, 1.15))); q.rect((a[0] + b[0]) / 2 - 1, (a[1] + b[1]) / 2 - 1, 2, 2, slate) }
    const boot = (q: Pixels, x: number, y: number, t: number, dir: number) => { q.rect(x - 3, y - 7, 6, 6, lit(strap, 1.25 * t)); q.rect(x - 3, y - 5, 6, 1, lit(sand, t)); q.ellipse(x + dir * 2, y - 1, 5, 2.4, lit(strap, t)); q.rect(x - 3 + Math.min(0, dir * 3), y, 9, 1, lit(strap, 0.6 * t)) }
    const torch = (q: Pixels, x: number, y: number) => { q.rect(x - 1, y - 7, 3, 15, BRASS); q.rect(x + 1, y - 7, 1, 15, lit(BRASS, 0.7)); q.rect(x - 2, y + 7, 5, 2, lit(BRASS, 0.8)); q.rect(x - 2, y - 7, 5, 2, lit(BRASS, 1.3)); for (const u of [-1, 1]) curve([[x + u, y - 7], [x + u * 5, y - 11], [x + u * 5, y - 15], [x + u * 2, y - 19]], 7).forEach(([a, b], i) => q.rect(a - 0.5, b - 0.5, i < 15 ? 2 : 1, 2, i < 15 ? BRASS : hex('#ffe59a'))) }
    const basket = (x: number, y: number) => { const g = [0, 1, 0, -1][step % 4]; for (const [u, l, k] of [[-5, 10, -3], [-1, 13, 1], [4, 10, 3]]) before(p, q => { const c = curve([[x + u, y + 3], [x + u + k, y + 3 + l * 0.6], [x + u * 0.8 + g, y + 3 + l]], 8); c.forEach(([a, b], i) => q.ellipse(a, b, 1.9 - i * 0.07, 1.9 - i * 0.07, i > 10 ? lit(ivory, 0.8) : ivory)) }); before(p, q => { q.poly([[x - 6, y - 4], [x + 6, y - 4], [x + 5, y + 6], [x - 5, y + 6]], (a, b) => ((Math.floor(a) + (Math.floor(b / 2) % 2) * 2 + 80) % 4 < 2 ? hide : sand)); q.rect(x - 7, y - 5, 14, 2, strap) }) }
    const hammer = (q: Pixels, [x, y]: Pt, [x1, y1]: Pt) => { const l = Math.hypot(x1 - x, y1 - y), u = (x1 - x) / l, v = (y1 - y) / l; bar(q, [x, y], [x1, y1], 2.6, hex('#7a4a2a')); const a: Pt = [x1 - v * 9, y1 + u * 9], b: Pt = [x1 + v * 8, y1 - u * 8]; bar(q, a, b, 9, (m, n) => ((m - x1) * -u + (n - y1) * -v > 1.5 ? lit(stone, 0.78) : stone)); for (const k of [-5, 4]) { const m = x1 - v * k, n = y1 + u * k; q.rect(m - 2, n - 2, 5, 5, slate); q.rect(m - 1, n - 1, 3, 3, lit(stone, 1.2)); q.rect(m, n, 1, 1, slate) } }
    const locks = (q: Pixels, at: [number, number, number, number][]) => at.forEach(([x, y, u, v], i) => limb(q, [[x, y], [x + u * 0.5 + (i % 2), y + v * 0.6], [x + u, y + v]], 4.4, i % 3 === 1 ? hex('#4c3430') : mane, 1.6))
    // The tunic: patches of hide, held together by straps and hope.
    const patch = (ox: number): Fill => (x, y) => { const u = Math.floor((x - ox + 60) / 5), v = Math.floor((y + (u % 2) * 3) / 6), k = (u * 7 + v * 5) % 4; return (x - ox + 60) % 5 < 1 || (y + (u % 2) * 3) % 6 < 1 ? lit(hide, 0.66) : k === 0 ? sand : k === 1 ? lit(hide, 0.85) : hide }
    if (side) {
      const top = 25 + d, hip = 44 + d, hx = cx + 7, hy = 20 + d
      before(p, q => hammer(q, [cx + 2, top + 12], [cx - 15, top - 10]))
      const leg = (k: number, t: number, near: boolean) => before(p, q => { const f = foot - (k > 0 ? 2 : 0), x = cx - 2 + k * 9 + (near ? 1 : -1) * (k ? 0 : 3); limb(q, [[cx - 3, hip], [x + 4, (hip + f) / 2 - 1], [x, f - 6]], 7, lit(tan, t), 5); if (near) { plate(q, [x + 2, (hip + f) / 2 - 3], [x + 6, (hip + f) / 2 + 1], 6); plate(q, [x + 1, f - 11], [x, f - 6], 7) } boot(q, x, f, t, 1) })
      leg(-s, 0.72, false)
      const fx = cx - 4 - s * 2; before(p, q => limb(q, [[cx - 1, top + 5], [cx - 8, top + 13], [fx - 8, top + 20]], 5, lit(tan, 0.75), 4)); basket(fx - 9, top + 25 - s)
      leg(s, 1, true)
      before(p, q => { q.poly([[cx - 6, top + 2], [cx + 6, top - 1], [cx + 9, top + 8], [cx + 6, hip + 1], [cx + 9, hip + 8], [cx + 1, hip + 6], [cx - 5, hip + 9], [cx - 11, hip + 5], [cx - 9, hip - 4]], patch(cx)); q.line(cx - 9, hip - 3, cx + 6, hip - 2, strap, 2); q.rect(cx + 3, hip - 4, 4, 4, stone); q.line(cx - 6, top + 4, cx + 7, hip - 6, strap, 2) })
      before(p, q => locks(q, [[hx - 4, hy - 4, -13, 1], [hx - 5, hy, -13, 7], [hx - 4, hy + 2, -10, 12]]))
      before(p, q => { q.ellipse(hx, hy, 7, 8, tan); q.poly([[hx, hy - 3], [hx + 7, hy - 3], [hx + 7, hy], [hx + 10, hy + 4], [hx + 7, hy + 5], [hx + 7, hy + 8], [hx + 3, hy + 10], [hx - 1, hy + 7]], tan); q.rect(hx + 2, hy + 7, 5, 3, lit(tan, 0.7)); q.rect(hx + 3, hy - 3, 5, 1, mane); q.rect(hx + 3, hy - 1, 4, 3, WHITE); q.rect(step === 2 ? hx + 3 : hx + 5, hy - 1, 2, 2, INK); q.rect(hx + 5, hy + 6, 3, 1, strap) })
      before(p, q => { q.ellipse(hx - 2, hy - 6, 9, 5, mane); q.ellipse(hx - 5, hy - 1, 5, 7, mane); locks(q, [[hx + 4, hy - 8, 5, 3], [hx + 1, hy - 9, 7, -1], [hx - 6, hy - 8, -8, -3], [hx - 7, hy - 4, -9, 2], [hx - 5, hy + 2, -5, 11], [hx - 2, hy + 1, -1, 10]]); q.line(hx - 6, hy - 7, hx - 1, hy - 9, hex('#6a4a42')) })
      const tx = cx + 31, ty = top + 3 - s
      before(p, q => { limb(q, [[cx, top + 7], [cx + 14, top + 8], [tx - 2, ty + 1]], 6.6, tan, 4.4); plate(q, [cx + 14, top + 7], [cx + 22, top + 5], 8); q.line(cx + 25, top + 2, cx + 26, top + 7, sand, 2) })
      before(p, q => plate(q, [cx - 5, top + 6], [cx + 3, top + 6], 8)); before(p, q => torch(q, tx, ty)); before(p, q => { q.ellipse(tx, ty + 1, 3.4, 3.2, tan); q.rect(tx - 2, ty, 5, 1, lit(tan, 1.2)) }); return
    }
    const top = 27 + d, hip = 44 + d, hx = X(-2) , hy = 20 + d
    if (!back) before(p, q => hammer(q, [X(0), top + 10], [X(18), top - 13]))
    for (const u of [-1, 1]) before(p, q => {
      const up = u * s > 0 ? 3 : 0, f = foot - up, t = u > 0 ? 1 : 0.86, kx = X(u * 14), x = X(u * 13 + (u < 0 ? -2 : 1)); limb(q, [[X(u * 5), hip + 1], [kx, hip + 7 - up], [x, f - 6]], 7.6, lit(tan, t), 5.4)
      if (u > 0 && !back) { plate(q, [kx - 2, hip + 4 - up], [kx + 3, hip + 9 - up], 7); plate(q, [x, f - 11], [x, f - 5], 8) } else q.rect(x - 3, f - 9, 6, 2, lit(sand, t)); boot(q, x, f, t, e * u)
    })
    const left = (q: Pixels) => { limb(q, [[X(-9), top + 4], [X(-18), top + 9], [X(-24), top + 14 - s]], 6.4, lit(tan, 0.9), 4.6); q.rect(X(-21) - 2, top + 10, 4, 3, strap) }
    const right = (q: Pixels) => { limb(q, [[X(9), top + 4], [X(20), top + 3], [X(32), top - 1 + s]], 6.6, tan, 4.4); if (!back) plate(q, [X(17), top + 2], [X(25), top], 8.5); q.line(X(27), top - 2, X(28), top + 4, sand, 2) }
    before(p, left); basket(X(-26), top + 19 - s)
    if (back) { before(p, q => torch(q, X(35), top - 2 + s)) ; before(p, right); before(p, q => q.ellipse(X(35), top - 1 + s, 3.2, 3, tan)) }
    before(p, q => {
      q.poly([[cx - 9, top + 1], [cx + 9, top + 1], [cx + 8, hip - 2], [cx + 13, hip + 8], [cx + 8, hip + 6], [cx + 4, hip + 10], [cx - 1, hip + 6], [cx - 6, hip + 10], [cx - 8, hip + 6], [cx - 13, hip + 8], [cx - 8, hip - 2]], patch(cx)); q.rect(cx - 9, hip - 4, 18, 3, strap); q.line(X(-9), top + 3, X(7), hip - 5, strap, 2)
      if (!back) { q.rect(cx - 2, hip - 5, 5, 5, stone); q.rect(cx - 1, hip - 4, 2, 2, lit(stone, 1.3)); q.ellipse(cx + 5, top + 8, 2.4, 2.8, stone) }
    })
    if (back) before(p, q => hammer(q, [X(-7), hip], [X(17), top - 9]))
    else { before(p, right); before(p, q => torch(q, X(35), top - 2 + s)); before(p, q => { q.ellipse(X(35), top - 1 + s, 3.4, 3.2, tan); for (const u of [-2, 0, 2]) q.rect(X(35) - 2, top - 1 + s + u * 0.9, 5, 1, lit(tan, 1.15 - (u + 2) * 0.08)) }) }
    for (const u of [-1, 1]) before(p, q => { q.poly([[cx + u * 5, top - 1], [cx + u * 12, top], [cx + u * 14, top + 6], [cx + u * 7, top + 6]], u * e > 0 ? hide : lit(stone, 0.95)); q.line(cx + u * 7, top + 5, cx + u * 13, top + 5, strap) })
    before(p, q => locks(q, [[hx - 5, hy, -9, 6], [hx - 5, hy + 3, -6, 11], [hx + 4, hy, 9, 7], [hx + 4, hy + 3, 5, 11], [hx - 5, hy - 4, -11, 0], [hx + 4, hy - 4, 10, 1]]))
    if (back) { before(p, q => { q.ellipse(hx, hy - 1, 9, 10, mane); locks(q, [[hx - 5, hy + 2, -3, 12], [hx - 1, hy + 2, -1, 14], [hx + 4, hy + 2, 2, 12], [hx - 6, hy - 6, -7, 0], [hx + 5, hy - 7, 8, -2], [hx + 6, hy - 3, 7, 4]]); for (const u of [-5, -1, 4]) q.line(hx + u * 0.7, hy - 7, hx + u, hy + 5, hex('#5a403a')) }); return }
    before(p, q => {
      q.ellipse(hx, hy, 7.4, 8, tan); q.poly([[hx - 6, hy + 2], [hx + 6, hy + 2], [hx + 4, hy + 10], [hx - 3, hy + 10]], x => (x < hx - 2 ? lit(tan, 0.8) : tan)); q.rect(hx - 3, hy + 7, 7, 3, lit(tan, 0.7))
      // Is that a noise? And that?
      const g = [-1, 0, 1, 0][step % 4]; for (const u of [-1, 1]) { const x = u < 0 ? hx - 5 : hx + 1; q.rect(x, hy - 1, 4, 4, WHITE); q.rect(x + 1 + g, hy, 2, 2, INK); q.rect(x, hy - 3 + (u * e > 0 ? 0 : 1), 4, 1, mane) }
      q.rect(hx - 1, hy + 2, 2, 3, lit(tan, 1.25)); q.rect(hx - 3, hy + 6, 7, 2, strap); for (const u of [-2, 0, 2]) q.rect(hx + u, hy + 6, 1, 1, WHITE)
    })
    before(p, q => { q.ellipse(hx, hy - 8, 9, 5, mane); locks(q, [[hx - 7, hy - 6, -3, 11], [hx + 7, hy - 6, 2, 11], [hx - 5, hy - 8, -9, 0], [hx + 4, hy - 9, 8, -2], [hx - 3, hy - 7, -2, 3], [hx + 2, hy - 7, 3, 2], [hx + 7, hy - 7, 7, 3]]); q.line(hx - 5, hy - 9, hx + 1, hy - 10, hex('#6a4a42')) })
  }, spark(p, view, step) {
    // The light between the prongs, and what it throws off.
    const s = legs(step), d = sink(step), [x, y] = view === 'side' ? [75, 15 + d - s] : view === 'front' ? [79, 12 + d + s] : [9, 12 + d + s], r = [4, 3, 4.4, 3][step % 4]
    p.ellipse(x + 0.5, y, r, r, hex('#ffc93a')); p.ellipse(x + 0.5, y, r - 1.4, r - 1.4, hex('#fff6c8')); for (const [u, v] of [[0, -7], [5, -5], [-5, -5], [7, 1], [-6, 2]].filter((_, i) => (i + step) % 2)) if (x + u > 1 && x + u < p.w - 2) p.rect(x + u, y + v, 1, 1, hex('#ffe27a'))
  } },

  /** A wanderer squatting over a secret: a green cloak with gold work on its hems that the storm blows out behind, black braids, a gold band on the brow, a forked staff taller than any man held upright, and one open hand low over the ground, letting fall the dust of something that was there a moment ago. */
  mangara: { w: 92, h: 74, body: 50, paint(p, view, step) {
    const s = legs(step), d = sink(step), back = view === 'back', side = view === 'side', foot = 71, cx = 50, e = back ? -1 : 1, X = (u: number) => (back ? 92 - cx : cx) + e * u, w = [0, 2, 0, -2][step % 4]
    const green = hex('#3f8f3c'), moss = hex('#27602c'), leaf = hex('#68b455'), tan = hex('#94593a'), mane = hex('#2a1a1e'), cuff = hex('#8c3e26'), staff = hex('#a98a4c'), boot = hex('#5d3a24'), gilt = hex('#d9b048')
    const cloth = (x0: number, y0: number, rx: number, ry: number, k = 1): Fill => { const f = ball(green, x0, y0, rx, ry); return (x, y) => { const c = (f as (x: number, y: number) => RGB)(x, y), t = Math.round(x + (y - y0) * 0.35 * k + Math.sin(y * 0.2) * 2) + 90; return t % 7 === 0 ? mix(c, moss, 0.6) : c } }
    // Gold knots along a hem.
    const hem = (q: Pixels, at: Pt[]) => curve(at, 10).forEach(([x, y], i) => { q.rect(x - 1, y - 2, 2, 4, moss); q.rect(x - 0.5, y - 1.5 + [0, 1, 2, 1][Math.floor(i / 2) % 4], 1, 1, gilt) })
    const braids = (q: Pixels, at: [number, number, number, number][]) => at.forEach(([x, y, u, v], i) => { const c = curve([[x, y], [x + u * 0.3 - 1, y + v * 0.5], [x + u, y + v]], 8); c.forEach(([a, b], j) => q.ellipse(a, b, 1.7, 1.7, (j + i) % 4 === 0 ? hex('#5b3e3a') : mane)) })
    const rod = (q: Pixels, x: number) => { q.rect(x - 1, 13, 3, foot - 12, (a, b) => (a < x ? lit(staff, 1.25) : (Math.floor(b) * 7) % 23 < 2 ? lit(staff, 0.6) : staff)); for (const u of [-1, 1]) curve([[x + 0.5, 14], [x + u * 3, 9], [x + u * 4, 5], [x + u * 5.5, 2]], 7).forEach(([a, b], i) => q.rect(a - 0.5, b - 0.5, i < 14 ? 2 : 1, 2, u < 0 ? lit(staff, 1.25) : staff)); q.rect(x - 1, 15, 3, 1, cuff); q.rect(x - 1, 17, 3, 1, cuff) }
    const band = (q: Pixels, a: Pt, b: Pt) => { const n = Math.hypot(b[0] - a[0], b[1] - a[1]); bar(q, a, b, 6, (x, y) => { const t = ((x - a[0]) * (b[0] - a[0]) + (y - a[1]) * (b[1] - a[1])) / n; return t < 1.4 || t > n - 1.4 ? gilt : Math.floor(t * 1.2 + x * 0.4) % 4 === 0 ? gilt : cuff }, 5) }
    const shoe = (q: Pixels, x: number, lift: number, t: number, dir: number) => { const f = foot - lift; q.rect(x - 4, f - 10, 7, 9, lit(boot, t)); q.rect(x - 4, f - 7, 7, 1, lit(boot, 1.4 * t)); q.ellipse(x + dir * 2, f - 1.5, 6, 3, lit(boot, t)); q.rect(x - 4 + Math.min(0, dir * 3), f, 10, 1, lit(boot, 0.55 * t)) }
    const palm = (q: Pixels, x: number, y: number, dir: number) => { q.ellipse(x, y, 3.6, 2.2, tan); for (const u of [0, 1, 2]) q.line(x + dir * 2, y - 1 + u, x + dir * (7 - u), y - 1 + u * 1.3, u === 1 ? lit(tan, 0.8) : lit(tan, 1.18)); q.line(x, y - 1, x + dir * 2, y - 4, tan, 2) }
    const billow = (x0: number, y0: number, dir: number, long: number) => {
      // The cloak on the wind: a dark inside, a bright back, and a curled tip.
      const P = (u: number, v: number): Pt => [x0 + dir * long * u, y0 + v]
      before(p, q => q.poly([P(0, 6), P(0.3, 4), P(0.62, 10 + w), P(0.92, 2 + w), P(0.8, 14 + w), P(0.55, 20 + w * 0.5), P(0.2, 20), P(0, 24)], (x, y) => ((Math.round(x * 0.8 + y * 0.5) + 90) % 6 < 2 ? hex('#173f22') : moss)))
      before(p, q => { const a = curve([P(0, 0), P(0.2, -5), P(0.42, -6 - w * 0.5), P(0.66, 1 + w), P(0.9, 1 + w), P(0.94, -11 + w)], 8), b = curve([P(1, -9 + w), P(1, 5 + w), P(0.84, 11 + w), P(0.58, 7 + w), P(0.34, 3), P(0, 12)], 8); q.poly([...a, ...b], (x, y) => { const t = (x - x0) / (dir * long), k = Math.round(y * 0.8 - Math.sin(t * 5) * 6 + 90) % 6; return k === 0 ? moss : k === 1 ? leaf : green }); hem(q, [P(0.97, -8 + w), P(0.985, 4 + w), P(0.84, 9 + w)]) })
    }
    const dust = (x: number, y: number) => { for (let i = 0; i < 16; i++) { const t = ((i * 5 + step * 4) % 16) / 16, u = Math.sin(i * 2.4) * (1 + t * 4); if (y + t * (foot - y) < foot) p.rect(x + u, y + t * (foot - y), i % 3 ? 1 : 2, 1, i % 4 ? hex('#3b3440') : hex('#8a7a6a')) } }
    if (side) {
      const c0 = 38, hy = 27 + d, hx = c0 + 8, sx = c0 + 23
      billow(c0 - 4, 33 + d, -1, 31)
      before(p, q => shoe(q, c0 + 7 - s * 5, s < 0 ? 2 : 0, 0.7, 1))
      before(p, q => limb(q, [[c0 + 8, 40 + d], [c0 + 17, 48 + d], [sx - 1, 40 + d]], 5.4, lit(cuff, 0.75), 4)); before(p, q => rod(q, sx)); before(p, q => { q.ellipse(sx + 0.5, 39 + d, 3.2, 3.4, tan); for (const u of [-2, 0, 2]) q.rect(sx - 1, 39 + d + u, 4, 1, lit(tan, 1.18)) })
      before(p, q => shoe(q, c0 - 1 + s * 5, s > 0 ? 2 : 0, 1, 1))
      before(p, q => { q.poly([[c0 - 10, 38 + d], [c0 - 2, 32 + d], [c0 + 8, 34 + d], [c0 + 10, 45 + d], [c0 + 17, 50 + d], [c0 + 13, 58 + d], [c0 + 6, 62], [c0 - 9, 64], [c0 - 13, 53]], cloth(c0, 48, 15, 17)); hem(q, [[c0 + 14, 56 + d], [c0 + 5, 61], [c0 - 9, 62]]) })
      before(p, q => { limb(q, [[c0 + 1, 42 + d], [c0 + 8, 53 + d]], 9, cloth(c0 + 4, 46, 8, 9), 7.5); band(q, [c0 + 9, 53 + d], [c0 + 19, 57 + d]); palm(q, c0 + 23, 58 + d, 1); q.ellipse(c0 + 3, 44 + d, 2.4, 2.4, gilt); q.rect(c0 + 2, 43 + d, 2, 2, moss) })
      before(p, q => braids(q, [[hx - 5, hy, -5, 15], [hx - 7, hy - 3, -7, 12], [hx - 2, hy + 2, -2, 15]]))
      before(p, q => { q.ellipse(hx, hy, 7.4, 8.4, tan); q.poly([[hx, hy - 4], [hx + 7, hy - 4], [hx + 7, hy], [hx + 10, hy + 4], [hx + 7, hy + 5], [hx + 7, hy + 9], [hx + 2, hy + 10], [hx - 2, hy + 6]], tan); q.rect(hx + 3, hy - 2, 5, 1, mane); q.rect(hx + 4, hy, 3, 2, WHITE); q.rect(hx + 5, hy, 2, 2, INK); q.rect(hx + 5, hy + 7, 3, 1, hex('#5a2a1e')); q.rect(hx - 2, hy - 1, 2, 3, lit(tan, 0.75)) })
      before(p, q => { q.ellipse(hx - 2, hy - 6, 9, 5, mane); q.ellipse(hx - 5, hy - 1, 5, 7.5, mane); braids(q, [[hx - 3, hy + 1, 0, 14], [hx - 7, hy + 2, -3, 12]]); q.rect(hx - 1, hy - 5, 9, 2, gilt); q.rect(hx + 5, hy - 5, 1, 2, cuff); q.line(hx - 5, hy - 9, hx + 1, hy - 10, hex('#5b4246')); q.line(hx + 1, hy - 11, hx + 5, hy - 12, mane); q.line(hx - 7, hy - 9, hx - 11, hy - 11, mane) })
      dust(c0 + 27, 61 + d); return
    }
    const m = X(0), hy = 27 + d, hx = X(1)
    if (!back) billow(X(-7), 32 + d, -1, 38)
    for (const u of [-1, 1]) before(p, q => shoe(q, m + u * 9, u * s > 0 ? 3 : 0, u > 0 ? 0.84 : 1, u))
    const low = () => { before(p, q => { limb(q, [[X(-10), 43 + d], [X(-17), 51 + d]], 8, moss, 6.5); band(q, [X(-17), 51 + d], [X(-25), 57 + d]); palm(q, X(-28), 58 + d, -e) }); dust(X(-33), 61 + d) }
    low()
    before(p, q => {
      q.poly([[m - 10, 36 + d], [m - 5, 32 + d], [m + 7, 32 + d], [m + 13, 38 + d], [m + 17, 50 + d], [m + 15, 61], [m - 15, 61], [m - 17, 50 + d]], cloth(m, 47, 18, 18)); if (!back) q.poly([[m - 3, 50 + d], [m + 3, 50 + d], [m + 5, 62], [m - 5, 62]], hex('#173f22'))
    })
    if (back) {
      before(p, q => { q.poly([[m - 11, 35 + d], [m + 11, 35 + d], [m + 17, 52], [m + 16, 65], [m + 6, 66 + Math.abs(s)], [m - 6, 65], [m - 16, 65], [m - 17, 52]], cloth(m, 48, 18, 20)); hem(q, [[m - 16, 63], [m - 5, 63], [m + 6, 64], [m + 16, 63]]) })
      billow(X(-7), 32 + d, 1, 38)
      before(p, q => rod(q, X(-13))); before(p, q => q.ellipse(X(-13), 36 + d, 3.4, 3.4, tan)); before(p, q => { limb(q, [[X(-5), 39 + d], [X(-12), 41 + d]], 8, cloth(X(-8), 40, 7, 7), 6) })
      before(p, q => { q.ellipse(hx, hy - 1, 9.4, 10, mane); braids(q, [[hx - 6, hy + 2, -3, 15], [hx - 2, hy + 4, -1, 16], [hx + 2, hy + 4, 1, 15], [hx + 6, hy + 2, 3, 14]]); q.rect(hx - 9, hy - 4, 18, 2, gilt); q.line(hx - 4, hy - 8, hx + 2, hy - 9, hex('#5b4246')) }); return
    }
    // Two knees under the cloth, gold at their hems.
    for (const u of [1, -1]) before(p, q => { const x = m + u * 9.5, k = u * s > 0 ? 2 : 0; q.ellipse(x, 52 + d - k, 8.5, 8, cloth(x, 51 + d - k, 9, 9, u)); q.poly([[x - 8, 52 + d - k], [x + 8, 52 + d - k], [x + 7, 62 - k], [x - 7, 62 - k]], cloth(x, 51 + d - k, 9, 11, u)); hem(q, [[x - 7, 61 - k], [x, 62 - k], [x + 7, 61 - k]]) })
    before(p, q => { q.poly([[X(3), 33 + d], [X(11), 35 + d], [X(16), 42 + d], [X(15), 51 + d], [X(7), 50 + d]], cloth(X(10), 42 + d, 8, 10)); const x = X(11), y = 42 + d; q.poly([[x, y - 5], [x + 4, y + 3], [x - 4, y + 3]], gilt); q.poly([[x, y - 2], [x + 2, y + 2], [x - 2, y + 2]], moss); hem(q, [[X(7), 49 + d], [X(11), 51 + d], [X(15), 50 + d]]) })
    before(p, q => { q.poly([[X(-9), 35 + d], [X(-3), 33 + d], [X(3), 40 + d], [X(-1), 50 + d], [X(-8), 47 + d]], cloth(X(-5), 41 + d, 7, 9)) })
    before(p, q => rod(q, X(-13)))
    before(p, q => braids(q, [[hx - 7, hy - 2, -4, 17], [hx - 8, hy - 5, -7, 15], [hx + 6, hy, 3, 11], [hx - 4, hy + 2, -3, 16]]))
    before(p, q => {
      q.ellipse(hx, hy, 7.6, 8.4, tan); q.poly([[hx - 7, hy + 1], [hx + 7, hy + 1], [hx + 4, hy + 10], [hx - 4, hy + 10]], x => (x < hx - 3 ? lit(tan, 0.78) : tan))
      for (const u of [-1, 1]) { const x = u < 0 ? hx - 5 : hx + 1; q.rect(x, hy - 2, 4, 1, mane); q.rect(x, hy, 4, 2, WHITE); q.rect(x + 2, hy, 2, 2, INK) }
      q.rect(hx - 1, hy + 2, 3, 3, lit(tan, 1.25)); q.rect(hx - 2, hy + 7, 5, 1, hex('#5a2a1e')); q.rect(hx + 3, hy + 6, 1, 1, hex('#5a2a1e'))
    })
    before(p, q => { q.ellipse(hx, hy - 7, 9, 5, mane); q.rect(hx - 9, hy - 6, 3, 10, mane); q.rect(hx + 7, hy - 6, 2, 9, mane); q.rect(hx - 7, hy - 5, 14, 2, gilt); for (const u of [-4, 0, 4]) q.rect(hx + u, hy - 5, 1, 2, cuff); for (const [u, v] of [[-7, -3], [-2, -4], [5, -4], [9, -1]]) q.line(hx + u * 0.7, hy - 10, hx + u, hy - 10 + v * 0.8, mane, 2); q.line(hx - 5, hy - 9, hx + 1, hy - 10, hex('#5b4246')) })
    before(p, q => { band(q, [X(-2), 48 + d], [X(-11), 39 + d]); q.ellipse(X(-12.5), 36 + d, 3.6, 3.8, tan); for (const u of [-3, -1, 1]) q.rect(X(-15), 36 + d + u, 5, 1, lit(tan, 1.2)) })
  } },

  /** The ghost of a whole forest, out for a walk: pale grained wood from its long sour face down to the mist it stands in, a great mane of light green leaves about its head and shoulders, hands too large for it with talons like roots, and a few small birds that haven't noticed the trees are dead. */
  spectralForce: { w: 108, h: 96, body: 46, glow: 0.3, paint(p, view, step) {
    const s = legs(step), d = sink(step), back = view === 'back', side = view === 'side', foot = 94, cx = 54, e = back ? -1 : 1, X = (u: number) => cx + e * u
    const wood = hex('#dfe5d3'), vein = hex('#a3b195'), glade = hex('#8fbd93'), fern = hex('#5f9a72'), SOFT = 0.66
    const moon = (f: RGB, x0: number, y0: number, rx: number, ry: number): Fill => (x, y) => { const t = ((x - x0) / rx) * 0.45 + ((y - y0) / ry) * 0.75 + Math.sin(x * 0.9) * 0.05 + Math.sin(x * 0.37 + 1) * 0.07; return t < -0.45 ? mix(f, WHITE, 0.55) : t > 0.5 ? mix(f, hex('#8fa88c'), 0.5) : t > 0.3 ? mix(f, hex('#8fa88c'), 0.22) : f }
    // Wood all through: veins that run the way the limb does.
    const grain = (f: Fill, dx: number, dy: number): Fill => { const n = Math.hypot(dx, dy) || 1, u = dx / n, v = dy / n; return (x, y) => { const c = typeof f === 'function' ? f(x, y) : f; if (!c) return c; const a = x * -v + y * u, l = x * u + y * v, k = Math.floor(a + Math.sin(l * 0.17 + a * 0.25) * 1.6 + 200) % 5; return k === 0 && Math.floor(l + 200) % 13 > 2 ? mix(c, vein, 0.8) : c } }
    const leaves = (q: Pixels, at: [number, number, number][], t = 1) => { for (const [x, y, r] of at) { const R = r + 1.4; for (let b = Math.floor(y - R - 1); b <= y + R + 1; b++) for (let a = Math.floor(x - R - 1); a <= x + R + 1; a++) { const g = Math.atan2(b - y, a - x), l = Math.hypot(a - x, b - y); if (l > R * (0.87 + 0.13 * Math.sin(g * 7 + x))) continue; const k = (a - x) * 0.4 + (b - y) * 0.85 + Math.sin(a * 1.1 + b * 0.5) * 1.5 + Math.sin(b * 1.4 - a * 0.6) * 1.5; q.set(a, b, lit(k < -r * 0.4 ? hex('#cbe6c0') : k < r * 0.1 ? hex('#a9d2a6') : k < r * 0.6 ? glade : fern, t)) } } }
    const mane = (at: [number, number, number][], t = 1) => at.forEach((a, i) => before(p, q => leaves(q, [[a[0] + Math.sin(step * 1.57 + i) * 0.7, a[1], a[2]]], t), 0.88))
    const arm = (q: Pixels, at: Pt[], t: number) => { const a = at[0], b = at[2]; limb(q, at, 15, grain(moon(lit(wood, t), (a[0] + b[0]) / 2, (a[1] + b[1]) / 2, 12, 22), b[0] - a[0], b[1] - a[1]), 10) }
    const claws = (x: number, y: number, dir: number, t: number, k: number) => {
      for (const [u, l, b] of [[8, 13, 5], [4, 18, 4], [-2, 19, 0], [-7, 13, -6]]) before(p, q => { const c = curve([[x + dir * u * 0.6, y], [x + dir * (u + b), y + l * 0.5], [x + dir * (u + b * 0.6 - 1), y + l * 0.85 + k], [x + dir * (u - 4), y + l + k]], 8); c.forEach(([a, v], i) => { const r = 3.1 - (i / c.length) * 2.4; q.ellipse(a, v, r, r, i > 17 ? lit(hex('#b9a98a'), t) : i % 8 === 3 ? lit(vein, t) : lit(wood, t)) }) }, SOFT)
      before(p, q => q.ellipse(x, y, 7.5, 6, grain(moon(lit(wood, t), x, y, 8, 6), 1, 3)), SOFT)
    }
    const leg = (x: number, kx: number, lift: number, t: number) => before(p, q => { const f = foot - lift; limb(q, [[x, 62 + d], [kx, 76 + d * 0.5 - lift], [kx + (side ? -2 : 0), f - 3]], 16, grain(moon(lit(wood, t), kx, 74, 11, 20), 0.15, 1), 11); for (const u of [-6, -1, 4]) limb(q, [[kx + u * 0.8, f - 4], [kx + u * 1.5 + (side ? 2 : 0), f - 1]], 4, lit(wood, t * 0.92), 2) }, SOFT)
    if (side) {
      const hx = cx + 13, hy = 27 + d
      before(p, q => arm(q, [[cx + 8, 42 + d], [cx + 19, 54 + d], [cx + 27 - s * 3, 64 + d]], 0.8), SOFT); claws(cx + 30 - s * 3, 67 + d, 1, 0.82, s)
      leg(cx - 1, cx + 2 - s * 10, s < 0 ? 3 : 0, 0.8)
      before(p, q => q.poly([[cx - 13, 38 + d], [cx + 2, 33 + d], [cx + 16, 42 + d], [cx + 15, 52 + d], [cx + 9, 68 + d], [cx - 9, 68 + d], [cx - 14, 52 + d]], grain(moon(wood, cx, 50 + d, 18, 20), 0.1, 1)), SOFT)
      leg(cx - 3, cx - 1 + s * 10, s > 0 ? 3 : 0, 1)
      mane([[cx - 14, 50 + d, 6], [cx - 15, 41 + d, 8], [cx - 9, 31 + d, 10], [cx - 4, 20 + d, 11], [cx + 6, 13 + d, 10], [cx + 16, 13 + d, 6]])
      before(p, q => { q.poly([[hx - 6, hy - 9], [hx + 6, hy - 11], [hx + 11, hy - 6], [hx + 10, hy - 2], [hx + 15, hy + 4], [hx + 11, hy + 7], [hx + 10, hy + 13], [hx + 6, hy + 24], [hx + 1, hy + 29], [hx - 5, hy + 20], [hx - 9, hy + 8]], grain(moon(wood, hx, hy + 4, 12, 18), -0.1, 1)); q.line(hx + 4, hy - 5, hx + 11, hy - 2, fern, 2); q.rect(hx + 6, hy - 2, 4, 2, INK); q.rect(hx + 8, hy - 2, 1, 1, hex('#f4ffb0')); q.poly([[hx + 5, hy + 8], [hx + 11, hy + 7], [hx + 10, hy + 13], [hx + 6, hy + 13]], hex('#35423a')); q.line(hx + 7, hy + 1, hx + 9, hy + 6, vein) }, SOFT)
      mane([[cx + 2, 29 + d, 8], [cx + 8, 18 + d, 7]])
      const wx = cx + 5 + s * 5; before(p, q => arm(q, [[cx - 5, 44 + d], [cx - 6 + s * 2, 57 + d], [wx, 66 + d]], 1.03), SOFT); claws(wx + 3, 69 + d, 1, 1, -s); return
    }
    const hy = 29 + d
    for (const u of [-1, 1]) leg(cx + u * 9, cx + u * 12, u * s > 0 ? 4 : 0, u > 0 ? 0.88 : 1)
    if (!back) mane([[X(-25), 52 + d, 6], [X(-24), 41 + d, 8], [X(-20), 30 + d, 9], [X(20), 30 + d, 9], [X(15), 18 + d, 10], [X(-15), 19 + d, 10], [X(5), 12 + d, 9], [X(-6), 11 + d, 8]])
    const both = () => { for (const u of [1, -1]) { const k = u * s * 2, x = X(u * 36); before(p, q => arm(q, [[X(u * 21), 43 + d], [X(u * 33), 52 + d], [x, 66 + d + k]], u > 0 ? 0.9 : 1), SOFT); claws(x - e * u, 69 + d + k, u * e, u > 0 ? 0.92 : 1, u * s) } }
    if (back) both()
    before(p, q => {
      q.poly([[cx - 24, 40 + d], [cx - 15, 34 + d], [cx + 15, 34 + d], [cx + 24, 40 + d], [cx + 21, 53 + d], [cx + 13, 64 + d], [cx + 16, 72 + d], [cx, 78 + d], [cx - 16, 72 + d], [cx - 13, 64 + d], [cx - 21, 53 + d]], grain(moon(wood, cx, 51 + d, 25, 24), 0, 1))
      if (!back) for (const u of [-1, 1]) curve([[cx + u * 20, 51 + d], [cx + u * 12, 56 + d], [cx + u * 3, 54 + d]]).forEach(([x, y]) => q.rect(x, y, 1, 2, vein))
    }, SOFT)
    if (!back) both()
    if (back) { mane([[X(-25), 51 + d, 6], [X(-22), 42 + d, 8], [X(20), 32 + d, 9], [X(-20), 32 + d, 9], [X(15), 20 + d, 10], [X(-15), 20 + d, 10], [X(5), 13 + d, 9], [X(-6), 12 + d, 8], [X(-10), 41 + d, 9], [X(9), 40 + d, 9], [X(8), 27 + d, 11], [X(-7), 27 + d, 11], [X(0), 48 + d, 7]]); return }
    before(p, q => {
      // The face: a narrow brow over a beard that is half the tree.
      q.poly([[cx - 8, hy - 11], [cx + 8, hy - 11], [cx + 11, hy - 2], [cx + 10, hy + 10], [cx + 9, hy + 20], [cx + 5, hy + 27], [cx + 3, hy + 23], [cx, hy + 32], [cx - 3, hy + 24], [cx - 6, hy + 28], [cx - 9, hy + 20], [cx - 10, hy + 10], [cx - 11, hy - 2]], grain(moon(lit(wood, 1.06), cx, hy + 6, 14, 22), 0, 1))
      for (const u of [-1, 1]) { const x = cx - 0.5; q.line(x + u * 9, hy - 6, x + u * 2, hy - 2, fern, 2); q.poly([[x + u * 9 + 0.5, hy - 3], [x + u * 3 + 0.5, hy], [x + u * 3.5 + 0.5, hy + 2], [x + u * 8 + 0.5, hy + 1]], INK); q.rect(Math.round(x + u * 5), hy - 1, 1, 2, hex('#f4ffb0')); q.line(x + u * 8, hy + 4, x + u * 6, hy + 12, vein) }
      q.poly([[cx - 1, hy - 3], [cx + 1, hy - 3], [cx + 3, hy + 6], [cx - 3, hy + 6]], lit(wood, 1.2)); q.rect(cx - 3, hy + 6, 2, 1, vein); q.rect(cx + 1, hy + 6, 2, 1, vein)
      q.poly([[cx - 4, hy + 9], [cx + 4, hy + 9], [cx + 6, hy + 15], [cx + 2, hy + 14], [cx - 2, hy + 14], [cx - 6, hy + 15]], hex('#35423a')); for (const u of [-3, 0, 2]) q.rect(cx + u, hy + 9, 1, 2, wood)
    }, 0.8)
    mane([[X(-10), 20 + d, 6], [X(9), 19 + d, 6], [X(0), 15 + d, 6]])
  }, spark(p, view, step) {
    // No dark edge to it but a shine; below the knee it goes to mist; and the birds go round.
    const on = (x: number, y: number) => p.solid(x, y), rim: Pt[] = []
    for (let y = 0; y < p.h; y++) for (let x = 0; x < p.w; x++) if (on(x, y) && (!on(x - 1, y) || !on(x + 1, y) || !on(x, y - 1) || !on(x, y + 1) || !on(x - 1, y - 1) || !on(x + 1, y - 1) || !on(x - 1, y + 1) || !on(x + 1, y + 1))) rim.push([x, y])
    for (const [x, y] of rim) if (p.data[(y * p.w + x) * 4 + 1] < 150) p.set(x, y, hex('#a6cc84'))
    for (let y = 80; y < p.h; y++) for (let x = 0; x < p.w; x++) if (on(x, y)) { const k = (y * p.w + x) * 4, t = (y - 80) / 16; p.set(x, y, mix([p.data[k], p.data[k + 1], p.data[k + 2]], (x + y) % 2 ? hex('#b9dcae') : hex('#8fbd93'), t * 0.75)) }
    for (const [i, x, y] of [[0, 15, 12], [1, 90, 16], [2, 97, 27], [3, 9, 24]]) { const a = step * 1.57 + i * 2, u = x + Math.cos(a) * 3, v = y + Math.sin(a) * 2, up = (step + i) % 2, f = view === 'back' ? hex('#26362c') : hex('#1c2a22'); p.rect(u, v, 2, 1, f); for (const k of [-1, 1]) { p.rect(u + (k < 0 ? -1 : 2), v + (up ? -1 : 1), 1, 1, f); p.rect(u + (k < 0 ? -2 : 3), v + (up ? -2 : 1), 1, 1, f) } }
  } },
} satisfies Record<string, Beast>
