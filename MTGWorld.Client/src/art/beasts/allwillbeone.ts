import { type Fill, hex, lit, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, legs, orb, sink, slab, WHITE } from './tools.ts'

type Pt = [number, number]

/** Something in front of what is painted already, with a dark edge where the two meet to tell them apart. */
const before = (p: Pixels, draw: (q: Pixels) => void) => {
  const q = new Pixels(p.w, p.h), own = new Pixels(p.w, p.h)
  draw(q); own.data.set(q.data); q.outline()
  for (let y = 0; y < q.h; y++) for (let x = 0; x < q.w; x++) if (own.solid(x, y) || (q.solid(x, y) && p.solid(x, y))) { const k = (y * q.w + x) * 4; p.set(x, y, [q.data[k], q.data[k + 1], q.data[k + 2]]) }
}
/** Along a bend from a to b by way of c: what is at each part of the way. */
const along = (a: Pt, c: Pt, b: Pt, t: number): Pt => [a[0] * (1 - t) ** 2 + 2 * c[0] * t * (1 - t) + b[0] * t * t, a[1] * (1 - t) ** 2 + 2 * c[1] * t * (1 - t) + b[1] * t * t]
/** A horn, a tail, a tentacle: a bent thing that goes from one thickness to another, its color by how far along it is. */
const curve = (p: Pixels, a: Pt, c: Pt, b: Pt, w0: number, w1: number, f: RGB | ((t: number) => Fill)) => {
  const n = Math.ceil(Math.hypot(c[0] - a[0], c[1] - a[1]) + Math.hypot(b[0] - c[0], b[1] - c[1]))
  for (let i = 0; i <= n; i++) { const t = i / n, [x, y] = along(a, c, b, t), r = Math.max(0.55, (w0 + (w1 - w0) * t) / 2); p.ellipse(x, y, r, r, typeof f === 'function' ? f(t) : f) }
}
/** An arm of two straight parts. */
const arm = (p: Pixels, a: Pt, b: Pt, c: Pt, w: number, f: RGB) => { curve(p, a, [(a[0] + b[0]) / 2, (a[1] + b[1]) / 2], b, w + 1, w, f); curve(p, b, [(b[0] + c[0]) / 2, (b[1] + c[1]) / 2], c, w, w - 0.6, lit(f, 1.1)) }
/** Fingers from a palm, each so far along and down. */
const fingers = (p: Pixels, [x, y]: Pt, ends: Pt[], f: RGB) => { p.ellipse(x, y, 1.9, 1.9, f); for (const [u, v] of ends) p.line(x - 0.5, y - 0.5, x + u - 0.5, y + v - 0.5, f) }
/** Cuts a round hole through what is painted. */
const hole = (p: Pixels, cx: number, cy: number, rx: number, ry: number) => { for (let y = Math.floor(cy - ry); y <= cy + ry; y++) for (let x = Math.floor(cx - rx); x <= cx + rx; x++) if (((x + 0.5 - cx) / rx) ** 2 + ((y + 0.5 - cy) / ry) ** 2 <= 1) p.set(x, y, WHITE, 0) }

/** From -1 to 1 and back in four steps. */
const swing = (step: number) => Math.cos(step * Math.PI / 2)
/** Where the eyes on Unctus's feelers are. */
const feelers = (side: boolean, step: number): Pt[] => { const w = (i: number) => Math.sin(i * 1.9 + step * Math.PI / 2) * 2; return (side ? [[-22, 8], [-33, 20], [-36, 38], [-27, 51]] : [[-21, 9], [-35, 19], [-36, 39], [24, 8], [36, 20], [35, 40]]).map(([u, v], i) => [u + w(i + 3), v + w(i)] as Pt) }
/** Where the four outer hands of the Rotpriest are. */
const palms = (side: boolean, s: number): Pt[] => (side ? [[16, 40 + s], [18, 55 - s], [17, 37 - s], [20, 51 + s]] : [[-22, 37 + s], [22, 37 - s], [-28, 53 - s], [28, 53 + s]])

/** Phyrexia: All Will Be One. */
export const ALLWILLBEONE = {
  /** A white angel in the air with four arms and a thin dark staff: a long white crescent for a crest, a black face with a red slit, wings of violet and white that end in claws, a narrow dark skirt to a point, and a tail of scales. */
  atraxaGrandUnifier: { w: 120, h: 94, body: 36, flies: true, glow: 0.06, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', cx = 60, e = back ? -1 : 1, s = legs(step), d = sink(step), r = swing(step), X = (u: number) => cx + e * u
    const pale = hex('#ece6f4'), shade = hex('#b3a5d2'), violet = hex('#6a58b4'), deep = hex('#41357e'), dark = hex('#2c2648'), rose = hex('#d58cc0'), lilac = hex('#cdbfe8'), plum = hex('#9383c4'), pole = hex('#7f9ad6'), bone = hex('#8d86a6')
    const at = ([u, v]: Pt): Pt => [X(u), v + d], flap = s * 3
    const c = (q: Pixels, a: Pt, m: Pt, b: Pt, w0: number, w1: number, f: RGB | ((t: number) => Fill)) => curve(q, at(a), at(m), at(b), w0, w1, f)
    // A wing: a strong arm up and out, long violet claws hanging from it, and white ones inside them.
    const wing = (q: Pixels, k: number, sx: number, reach: number, t: number) => {
      const W = (u: number, v: number): Pt => [sx + k * u * reach, v - (flap * u) / 44], f = (x: RGB) => lit(x, t)
      const rim = (i: number) => along(W(6, 33), W(18, -8), W(46, 16), i)
      const claw = (i: number, to: Pt, out: number, w: number, a: RGB, b: RGB) => { const o = rim(i); c(q, o, [(o[0] + to[0]) / 2 + k * out * reach, (o[1] + to[1]) / 2 - 6], to, w, 0.8, h => (h < 0.5 ? f(a) : f(b))) }
      for (const [i, u, v, o, w] of [[1, 46, 62, 13, 8], [0.9, 37, 73, 13, 8], [0.76, 29, 66, 10, 7]]) claw(i, W(u, v), o, w, violet, deep)
      q.poly([W(8, 30), rim(0.2), rim(0.4), rim(0.6), rim(0.8), W(39, 24), W(30, 28), W(20, 34)].map(at), f(back ? violet : plum))
      for (const [i, u, v, o, w] of [[0.84, 33, 44, 9, 6], [0.68, 26, 51, 8, 6.5], [0.52, 19, 52, 6, 6.5], [0.34, 12, 45, 4, 6]]) { claw(i, W(u, v), o, w, back ? hex('#7d6cc6') : lilac, back ? violet : plum); if (!back) { const g = rim(i); c(q, [g[0] + k * 2, g[1] + 5], [g[0] + k * (o * 0.55 + 1), g[1] + 12], [(g[0] + sx + k * u * reach) / 2 + k * o * 0.5, (g[1] + v) / 2], 1.5, 0.8, f(rose)) } }
      c(q, W(6, 33), W(18, -8), W(46, 16), 5.5, 3, f(violet)); c(q, W(6, 32), W(18, -9), W(45, 15), 1.5, 1.2, f(hex('#a797e4')))
      const top = rim(0.5); c(q, top, [top[0], top[1] - 2], [top[0] - k * 2, top[1] - 6], 3, 0.8, f(deep))
    }
    const tail = (q: Pixels, a: Pt, m: Pt, b: Pt) => c(q, a, m, b, 6, 1.2, t => (Math.floor(t * 17) % 2 ? bone : shade))
    const staff = (q: Pixels, a: Pt, b: Pt) => { const [x0, y0] = at(a), [x1, y1] = at(b); q.line(x0, y0, x1, y1, pole, 2); q.line(x0 + 1, y0, x1 + 1, y1, dark); const ox = x0 - (x1 - x0) * 0.09, oy = y0 - 6; q.ellipse(ox, oy, 4.6, 6.6, pole); q.ellipse(ox, oy, 3, 5, dark); q.rect(ox - 0.5, oy - 5, 1, 10, pole); }
    const skirt = (q: Pixels, x: number, toe: number) => {
      const P: Pt[] = [[x - 7, 50], [x + 7, 50], [x + 6, 66], [toe + 2, 84], [toe, 91], [toe - 2, 84], [x - 6, 66]]
      q.poly(P.map(at), slab(hex('#584a8c'), X(x) - 7, 14)); for (const v of [57, 64, 71, 78]) { const m = x + (toe - x) * Math.max(0, (v - 62) / 26), w = v < 65 ? 5 : v < 72 ? 4 : 2; q.line(X(m - w), v + d, X(m + w), v + 2 + d, dark) }
      for (const [k, v] of [[-1, 58], [1, 61], [-1, 67], [1, 70]]) c(q, [x + k * 5, v], [x + k * 9, v - 1], [x + k * 11, v - 5], 2.4, 0.8, deep)
    }
    const raised = (q: Pixels, k: number, sw: number) => { arm(q, at([k * 7, 31]), at([k * 18, 35 + sw]), at([k * 24, 22 + sw]), 3.8, back ? shade : pale); const h = at([k * 24, 20 + sw]); fingers(q, h, [[-4, -4], [-1, -7], [2, -7], [5, -3]], pale) }
    if (side) {
      before(p, q => wing(q, -1, -1, 0.72, 0.72)); before(p, q => tail(q, [-4, 54], [-9, 78 + r * 2], [-30, 84 - r * 3]))
      before(p, q => { arm(q, at([2, 33]), at([11, 36 - s]), at([17, 25 - s]), 3.4, shade); fingers(q, at([18, 23 - s]), [[0, -6], [3, -5], [4, -1]], shade) })
      before(p, q => skirt(q, -1, -4 - s * 2))
      before(p, q => { q.poly(([[-6, 29], [4, 28], [7, 35], [5, 46], [9, 60 + r], [3, 57], [-3, 63], [-9, 57 - r], [-6, 45]] as Pt[]).map(at), slab(pale, cx - 7, 15)); for (const v of [35, 38, 41]) q.line(cx - 1, v + d, cx + 5, v + 1 + d, shade) })
      before(p, q => wing(q, -1, -3, 0.95, 1))
      before(p, q => { c(q, [-2, 17], [-10, 15], [-10, 25], 4, 1, dark); q.ellipse(cx + 1, 22 + d, 5.5, 6, dark); q.poly(([[2, 24], [7, 24], [6, 30], [1, 29]] as Pt[]).map(at), pale); q.rect(cx + 3, 21 + d, 4, 2, hex('#ff4038')) })
      before(p, q => { c(q, [5, 15], [-6, 6], [-23, 15], 7, 1, pale); c(q, [4, 15], [10, 15], [11, 22], 5, 1, pale); c(q, [3, 17], [-6, 10], [-18, 14], 1.6, 0.8, shade) })
      before(p, q => staff(q, [19 + s, 15], [11 - s, 83])); before(p, q => { arm(q, at([-1, 33]), at([5, 42 + s]), at([15, 41 + s]), 3.8, pale); fingers(q, at([16, 41 + s]), [[2, -1], [2, 1]], pale) })
      return
    }
    if (!back) { before(p, q => wing(q, -1, 0, 1, 1)); before(p, q => wing(q, 1, 0, 1, 0.92)); before(p, q => tail(q, [3, 52], [6, 80 + r * 2], [27 + r * 2, 89])) }
    before(p, q => skirt(q, 0, r * 2))
    if (!back) before(p, q => staff(q, [-35, 21 + s], [-13, 84]))
    before(p, q => {
      q.poly(([[-9, 29], [9, 29], [7, 38], [6, 45], [8, 56], [13, 62 + r * 2], [5, 60], [0, 65 - r], [-5, 58], [-10, 60], [-7, 50], [-6, 45], [-7, 38]] as Pt[]).map(at), slab(pale, cx - 10, 23))
      if (back) { for (const v of [32, 36, 40, 44, 48]) q.rect(cx - 1, v + d, 3, 2, violet) } else { for (const v of [35, 38, 41]) { q.line(cx - 4, v + d, cx - 1, v + 1 + d, hex('#8a78b4')); q.line(cx + 4, v + d, cx + 1, v + 1 + d, hex('#8a78b4')) } q.rect(cx, 33 + d, 1, 11, shade); q.line(cx - 2, 47 + d, cx - 4, 57 + d, shade); q.line(cx + 3, 47 + d, cx + 6, 58 + d, shade) }
    })
    if (back) before(p, q => tail(q, [0, 51], [5, 80 + r * 2], [27 + r * 2, 89]))
    const low = (k: number) => before(p, q => { const g = k < 0; arm(q, at([k * 7, 36]), at([k * 15, 45 - s * k]), g ? at([-28, 42 + s]) : at([22, 37 + s]), 3.4, back ? shade : pale); fingers(q, g ? at([-28, 41 + s]) : at([23, 36 + s]), g ? [[-2, 1], [2, 1]] : [[4, -3], [5, 0], [3, 3]], pale) })
    if (back) { before(p, q => staff(q, [-35, 21 + s], [-13, 84])) }
    low(-1); low(1); before(p, q => raised(q, -1, s)); before(p, q => raised(q, 1, -s))
    if (back) { before(p, q => wing(q, -1, 0, 1, 1)); before(p, q => wing(q, 1, 0, 1, 0.92)) }
    before(p, q => { for (const k of [-1, 1]) c(q, [k * 4, 15], [k * 13, 12], [k * 9, 25], 4, 1, dark); q.ellipse(cx, 21 + d, 6, 6.5, back ? shade : dark) })
    if (!back) before(p, q => { q.poly(([[-4, 24], [4, 24], [2, 31], [-2, 31]] as Pt[]).map(at), pale); q.line(cx, 26 + d, cx, 30 + d, shade) })
    before(p, q => { c(q, [3, 14], [-9, 5], [-23, 19], 7, 1, pale); c(q, [1, 14], [8, 9], [13, 18], 7, 1, pale); c(q, [0, 16], [-9, 10], [-17, 16], 1.4, 0.8, shade); q.ellipse(X(1), 11 + d, 1.6, 2, violet) })
  }, spark(p, view, step) {
    if (view !== 'front') return
    const d = sink(step), red = hex('#ff4038'); p.rect(57, 21 + d, 2, 1, red); p.rect(62, 21 + d, 2, 1, red); p.rect(58, 22 + d, 5, 1, red); p.rect(60, 22 + d, 1, 1, hex('#ffc0a0'))
  } },

  /** A cathedral that got up: a red spire with white ribs, a small proud head under bat wings at the very top, a red furnace of a mouth at the foot, and round it a great star of white porcelain with holes, held by red struts; cloud boils where its feet would be. */
  mondrakGloryDominus: { w: 96, h: 92, body: 33, glow: 0.04, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', cx = 48, e = back ? -1 : 1, s = legs(step), d = sink(step), X = (u: number) => cx + e * u
    const white = hex('#e4e2e6'), grey = hex('#a9a9b8'), red = hex('#b02a30'), deep = hex('#6c1722'), dark = hex('#35151f')
    const M = (pts: Pt[]): Pt[] => pts.map(([u, v]) => [X(u), v + d]), china: Fill = (x, y) => { const t = (x - cx) * 0.012 + (y - 40) * 0.016 + Math.sin((x - cx) * 0.3 * Math.sign(x - cx + 0.5) - y * 0.22) * 0.16; return t < -0.2 ? hex('#fbf9f6') : t > 0.36 ? grey : t > 0.16 ? hex('#c6c5d0') : white }
    const strut = (q: Pixels, a: Pt, m: Pt, b: Pt, w0: number, w1: number, f = red) => curve(q, [X(a[0]), a[1] + d], [X(m[0]), m[1] + d], [X(b[0]), b[1] + d], w0, w1, f)
    const knob = (q: Pixels, u: number, v: number) => { orb(q, X(u), v + d, 4, 4, red); q.ellipse(X(u), v + d, 1.8, 1.8, dark) }
    const cloud = (q: Pixels, wide: number) => { for (const [n, low] of [[9, 0], [7, 1]]) for (let i = 0; i < n; i++) { const t = i / (n - 1) - 0.5, r = (low ? 3.4 : 5.6) - Math.abs(t) * (low ? 2 : 4), x = cx + t * wide * (low ? 0.8 : 1), y = (low ? 86 : 84) - Math.cos(t * Math.PI) * (low ? 0 : 3) + Math.sin(i * 2.1 + step * Math.PI / 2 + low) * (low ? 0.6 : 1.5); q.ellipse(x, y, r + 2.4, r, ball(hex(low ? '#c6d0e4' : '#e4eaf5'), x, y, r + 2.4, r)) } }
    const head = (q: Pixels, u: number) => {
      const x = X(u), k = side ? 0.6 : 1; for (const g of side ? [-1] : [-1, 1]) q.poly([[x, 9 + d], [x + g * 3 * k, 5 + d], [x + g * 6 * k, 2 + d - s], [x + g * 12 * k, 3 + d + s], [x + g * 10 * k, 5 + d + s], [x + g * 9 * k, 8 + d + s], [x + g * 7 * k, 6 + d], [x + g * 5 * k, 9 + d], [x + g * 2, 11 + d]], hex(g < 0 ? '#6f7ea6' : '#525f86'))
      q.ellipse(x, 11 + d, 3.5, 4.3, white); q.rect(x - 1, 15 + d, 3, 3, red); if (back) return
      if (side) q.rect(x + 1, 11 + d, 2, 2, dark); else { q.rect(x - 2, 11 + d, 1, 2, dark); q.rect(x + 1, 11 + d, 1, 2, dark) } q.rect(x, 14 + d, side ? 2 : 1, 1, red)
    }
    const mouth = (q: Pixels, x: number, y: number, rx: number) => { const o = s ? 2.9 : 1.6; orb(q, x, y, rx + 2, 7.6, white); orb(q, x, y, rx, 6, red); q.ellipse(x, y + 0.5, rx * 0.62, o, dark); q.rect(x - rx * 0.5, y + 0.5 - o, rx, 1, hex('#ffb060')) }
    if (side) {
      const sw = s
      // The star edge on: its blades sweep away behind the spire.
      const fan = (q: Pixels, o: number, f: Fill) => { q.poly(M([[0, 30], [-3 + o, 16], [-9 + o + sw, 3], [-15 + o, 20], [-20 + o, 27], [-31 + o, 28 + sw], [-25 + o, 41], [-22 + o, 50], [-30 + o, 66 - sw], [-20 + o, 71], [-12 + o, 78], [0, 64]]), f); hole(q, X(-10 + o), 32 + d, 4, 5); hole(q, X(-12 + o), 47 + d, 4.5, 5.5); hole(q, X(-8 + o), 64 + d, 4, 5.5) }
      before(p, q => fan(q, 7, grey)); before(p, q => { strut(q, [4, 58], [2, 70], [8 + s * 3, 84], 6, 2, deep); strut(q, [0, 58], [-4, 70], [-5 - s * 3, 84], 7, 2) })
      before(p, q => fan(q, 0, china)); before(p, q => { strut(q, [2, 50], [-8, 42], [-17, 40], 5, 3); strut(q, [-17, 40], [-22, 36], [-30, 29 + sw], 4, 0.8); strut(q, [-17, 40], [-10, 30], [-9 + sw, 8], 3, 0.8); strut(q, [0, 56], [-10, 58], [-27, 65 - sw], 4, 0.8); knob(q, -17, 40) })
      before(p, q => { q.poly(M([[3, 16], [7, 16], [13, 52], [9, 58], [-2, 56]]), slab(red, cx - 2, 16)) }); before(p, q => { for (const [i, v] of [26, 32, 38, 44].entries()) q.poly(M([[6 + i, v - 2], [11 + i * 1.3, v + 2], [9 + i * 1.3, v + 5], [3 + i, v + 3]]), i % 2 ? white : hex('#f6f3ee')) })
      before(p, q => mouth(q, cx + 10, 56 + d, 5)); before(p, q => head(q, 5)); before(p, q => cloud(q, 42)); return
    }
    for (const k of [-1, 1]) before(p, q => {
      q.poly(M([[k * 4, 44], [k * 8, 28], [k * 11, 16], [k * (17 + s), 3], [k * 20, 13], [k * 24, 21], [k * 30, 25], [k * 42, 26 - s * 2], [k * 35, 35], [k * 32, 43], [k * 34, 52], [k * 44, 65 + s * 2], [k * 32, 67], [k * 24, 75], [k * 13, 79], [k * 2, 70]]), china)
      for (const [u, v, a, b] of [[13, 32, 3.5, 5.5], [25, 50, 4.5, 5], [12, 66, 4.5, 6], [14, 48, 4.5, 4], [26, 33, 3, 2.6]]) hole(q, X(k * u), v + d, a, b)
    })
    for (const k of [-1, 1]) before(p, q => {
      strut(q, [k * 5, 52], [k * 13, 40], [k * 21, 40], 7, 4, k * e < 0 ? red : lit(red, 0.84)); strut(q, [k * 21, 40], [k * 30, 34], [k * 41, 27 - s * 2], 5, 1, k * e < 0 ? red : deep); strut(q, [k * 21, 40], [k * 19, 24], [k * (17 + s), 7], 4, 0.9); strut(q, [k * 21, 40], [k * 19, 50], [k * 20, 60], 3, 1.4, deep); strut(q, [k * 5, 56], [k * 18, 58], [k * 41, 64 + s * 2], 5, 1, deep); knob(q, k * 21, 40)
    })
    for (const k of [-1, 1]) before(p, q => strut(q, [k * 4, 58], [k * 6, 70], [k * 8, k * s > 0 ? 80 : 86], 7, 2, k * e < 0 ? red : deep))
    before(p, q => q.poly(M([[-2, 16], [2, 16], [5, 34], [11, 54], [6, 60], [-6, 60], [-11, 54], [-5, 34]]), slab(red, cx - 9, 18)))
    before(p, q => { for (const [i, v] of [26, 32, 38, 44].entries()) { const w = 3 + i * 1.3; q.poly(M([[-w, v + 1], [0, v - 2], [w, v + 1], [w - 1, v + 4], [0, v + 3], [-w + 1, v + 4]]), (x, y) => (x > cx + w * 0.3 ? grey : y > v + d + 2 ? hex('#c6c5d0') : hex('#f6f3ee'))) } if (back) q.poly(M([[-7, 50], [0, 47], [7, 50], [5, 60], [0, 64], [-5, 60]]), slab(white, cx - 7, 14)) })
    if (!back) before(p, q => { for (const k of [-1, 1]) q.poly(M([[k * 4, 48], [k * 11, 50], [k * 14, 58], [k * 7, 56]]), k < 0 ? white : grey); mouth(q, cx, 56 + d, 6) })
    before(p, q => head(q, 0)); before(p, q => cloud(q, 62))
  }, spark(p, view, step) {
    // Crumbs of the towers about it go round, always two by two.
    const wide = view === 'side' ? 31 : 41
    for (let i = 0; i < 5; i++) { const a = i * 1.26 + step * 0.31, x = 48 + Math.cos(a) * wide, y = 48 + Math.sin(a * 2 + i) * 22; if (Math.sin(a) < 0 && p.solid(Math.floor(x), Math.floor(y))) continue; for (const k of [0, 4]) { p.rect(x + k - 2, y - k / 2, 2, 2, hex('#f2f0f4')); p.set(x + k - 1, y - k / 2 + 1, hex('#8f8fa4')) } }
  } },

  /** A tall gray horror hung with ragged strands: a hoop of iron thorns round a bearded skull, four thin arms with hot fingers, and an open chest full of coals from which the fire runs down its front. */
  solphimMayhemDominus: { w: 76, h: 94, body: 34, glow: 0.1, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', cx = 38, foot = 92, e = back ? -1 : 1, s = legs(step), d = sink(step), X = (u: number) => cx + e * u
    const grey = hex('#77707a'), dark = hex('#37313b'), pale = hex('#b5adb4'), iron = hex('#8b91a0'), hot = hex('#e8602a'), M = (pts: Pt[]): Pt[] => pts.map(([u, v]) => [X(u), v + d])
    const thorn = (q: Pixels, a: Pt, m: Pt, b: Pt, w: number, f: RGB) => { curve(q, [X(a[0]), a[1] + d], [X(m[0]), m[1] + d], [X(b[0]), b[1] + d], w, 0.8, f); q.line(X(a[0]) - 0.5, a[1] + d - 1, X(m[0]) - 0.5, m[1] + d - 1, lit(f, 1.35)) }
    const halo = (q: Pixels, x: number, rx: number) => {
      const cy = 27
      for (let i = 0; i < 9; i++) { const a = -Math.PI / 2 + (i - 4) * 0.5, u = Math.cos(a), v = Math.sin(a), l = i % 2 ? 9 : 12; thorn(q, [x + u * rx, cy + v * 12], [x + u * (rx + l * 0.5), cy + v * (12 + l * 0.5)], [x + u * (rx + l * (rx / 12)), cy + v * (12 + l)], 5.5, iron) }
      for (let k = 0; k < 120; k++) { const a = (k / 120) * Math.PI * 2, u = X(x + Math.cos(a) * rx), v = cy + d + Math.sin(a) * 12; q.ellipse(u, v, 1.9, 1.9, Math.cos(a) + Math.sin(a) < -0.5 ? hex('#c9ced8') : Math.cos(a) + Math.sin(a) > 0.7 ? hex('#545968') : iron) }
    }
    // Strands like roots from the shoulders to the ground, each with a mind of its own.
    const robe = (q: Pixels, top: number, hem: number, t: number, lean: number) => {
      q.poly([[cx - top, 41 + d], [cx - top * 0.5, 36 + d], [cx + top * 0.5, 36 + d], [cx + top, 41 + d], [cx + hem * 0.8 + lean, 80], [cx - hem * 0.8 + lean, 80]], lit(dark, t * 1.1))
      const n = Math.round(hem / 2) * 2
      for (let i = 0; i <= n; i++) { const k = i / n * 2 - 1, j = (i * 5) % n / n * 2 - 1, z = i % 2 ? j : k, sway = Math.sin(i * 1.7 + step * Math.PI / 2) * 1.8; curve(q, [cx + z * top, 40 + d - (1 - z * z) * 3], [cx + z * (top + 2), 62], [cx + z * hem + lean + sway, foot - (i * 3) % 5], 3.4, 1.4, h => lit(i % 3 === 0 ? pale : i % 3 === 1 ? grey : hex('#524b58'), t * (z > 0.3 ? 0.78 : 1) * (h > 0.75 ? 0.8 : 1))) }
    }
    const claw = (q: Pixels, a: Pt, b: Pt, c: Pt, f: RGB) => { const A = M([a, b, c]); arm(q, A[0], A[1], A[2], 3.6, f); q.ellipse(A[2][0], A[2][1], 2.2, 2.2, hex('#a8503c')); for (const u of [-3, 0, 3]) { q.line(A[2][0] + u * 0.5, A[2][1] + 1, A[2][0] + u, A[2][1] + 5, hot); q.set(A[2][0] + u, A[2][1] + 6, hex('#ffb84a')) } }
    const skull = (q: Pixels, x: number) => {
      const g = X(x); for (const [i, u] of [-3, -1, 1, 3].entries()) curve(q, [g + u, 31 + d], [g + u * 1.3, 35 + d], [g + u * 1.2 + Math.sin(i * 2 + step * 1.57), 41 + d - (i % 2) * 2], 2.4, 1, i % 2 ? grey : pale)
      q.ellipse(g, 25 + d, 5.3, 6.4, ball(pale, g, 25 + d, 5.3, 6.4)); if (back) { q.line(g, 20 + d, g, 30 + d, grey); return }
      if (side) { q.rect(g + 1, 24 + d, 4, 3, dark); q.rect(g + 4, 28 + d, 2, 2, pale); q.rect(g + 2, 30 + d, 4, 1, dark) } else { q.rect(g - 4, 24 + d, 3, 3, dark); q.rect(g + 1, 24 + d, 3, 3, dark); q.rect(g, 28 + d, 1, 1, dark); q.rect(g - 2, 30 + d, 5, 1, dark) }
    }
    if (side) {
      before(p, q => claw(q, [3, 43], [12, 51 - s * 2], [19, 57 - s * 3], lit(grey, 0.7))); before(p, q => claw(q, [2, 52], [9, 63 + s * 2], [15, 71 + s * 3], lit(grey, 0.7)))
      before(p, q => halo(q, -3, 4)); before(p, q => robe(q, 9, 17, 1, -3)); before(p, q => { q.poly(M([[3, 42], [10, 41], [12, 50], [11, 57], [4, 56]]), hex('#25141a')); q.ellipse(cx + 8, 46 + d, 2, 2, hot); q.ellipse(cx + 9, 52 + d, 2, 2, hot) })
      before(p, q => { thorn(q, [-2, 37], [-12, 38], [-18, 31], 6, iron); thorn(q, [3, 37], [10, 38], [15, 32], 5, iron) }); before(p, q => skull(q, 3))
      before(p, q => claw(q, [-1, 52], [1 - s, 65], [8 - s * 4, 74], grey)); before(p, q => claw(q, [-2, 43], [1 + s * 2, 54], [12 + s * 3, 62], lit(grey, 1.15))); return
    }
    before(p, q => halo(q, 0, 12)); 
    before(p, q => robe(q, 13, 25, 1, 0))
    if (!back) before(p, q => { q.ellipse(cx, 50 + d, 7.5, 9, hex('#25141a')); for (const [u, v] of [[-3, 45], [3, 44], [0, 49], [-4, 52], [4, 51], [0, 55]]) q.ellipse(cx + u, v + d, 1.9, 1.9, hot) })
    for (const k of [-1, 1]) before(p, q => claw(q, [k * 11, 50], [k * 17, 62 - k * s], [k * 17, 71 - k * s * 2], k * e < 0 ? grey : lit(grey, 0.85)))
    for (const k of [-1, 1]) before(p, q => claw(q, [k * 12, 41], [k * 22, 51 + k * s], [k * 28, 60 + k * s * 2], k * e < 0 ? lit(grey, 1.15) : grey))
    before(p, q => { for (const k of [-1, 1]) thorn(q, [k * 2, 38], [k * 15, 42], [k * 27, 29], 8, k * e < 0 ? iron : lit(iron, 0.82)) }); before(p, q => skull(q, 0))
  }, spark(p, view, step) {
    if (view === 'back') return
    const side = view === 'side', d = sink(step), blink = step % 2 ? '#ffd870' : '#ffa030'
    for (const [u, v] of side ? [[8, 46], [9, 52]] : [[-3, 45], [3, 44], [0, 49], [-4, 52], [4, 51], [0, 55]]) p.rect(38 + u - 1, v + d - 1, 2, 2, hex((u + v + step) % 3 ? '#ffb040' : '#fff0a0'))
    for (const [u, to] of side ? [[9, 88], [12, 82]] : [[-5, 82], [-2, 90], [1, 91], [4, 85]]) for (let y = 56 + d; y < to; y++) { const t = (y - 56) / 35, w = (y * 2 + u * 5 - step * 5 + 400) % 20 < 6; p.rect(38 + u + (side ? t * 3 : 0), y, 2, 1, w ? hex('#fff0a0') : hex(t < 0.35 ? '#ffc040' : t < 0.7 ? '#ff8428' : '#d8401c')) }
    if (side) p.rect(44, 25 + d, 2, 1, hex(blink)); else { p.rect(35, 25 + d, 1, 1, hex(blink)); p.rect(40, 25 + d, 1, 1, hex(blink)) }
  } },

  /** A blue vedalken surgeon: bald, white eyes over a beaked steel mask, a tall pale fin of a hood, a long needle held just so, and from the back a spray of ribbed feelers with an eye at each end. */
  unctusGrandMetatect: { w: 98, h: 72, body: 31, glow: 0.05, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', cx = 49, foot = 70, e = back ? -1 : 1, s = legs(step), d = sink(step), X = (u: number) => cx + e * u
    const blue = hex('#4a4fc0'), steel = hex('#7f8db4'), pale = hex('#cdd9f0'), dark = hex('#2e3350'), glove = hex('#3d4468'), M = (pts: Pt[]): Pt[] => pts.map(([u, v]) => [X(u), v + d])
    const eyes = feelers(side, step)
    const feeler = (q: Pixels, [u, v]: Pt, i: number) => { const a: Pt = [X(side ? -5 : Math.sign(u) * 4), 38 + d], b: Pt = [X(u), v + d]; curve(q, a, [X(u * 0.35 + (i % 2 ? 9 : -9) * (side ? 0.4 : Math.sign(u))), v + (i % 2 ? 13 : -7) + d], b, 4, 3, t => (Math.floor(t * 20) % 2 ? dark : steel)); orb(q, b[0], b[1], 4.6, 4.6, hex('#56618c')); q.ellipse(b[0], b[1], 2.9, 2.9, dark); const g = Math.sign(u) * e; q.line(b[0] + g * 4, b[1] - 3, b[0] + g * 6, b[1] - 5, steel) }
    const fin = (q: Pixels, pts: Pt[], t: number) => { q.poly(M(pts), (x, y) => { const k = (x - cx) * e, h = y - d; return Math.abs(Math.abs(k) - 4 - (34 - h) * 0.22) < 0.6 || Math.abs(Math.abs(k) - 9 - (34 - h) * 0.14) < 0.6 ? lit(hex('#8496c6'), t) : h < 16 ? lit(WHITE, t) : lit(pale, t) }) }
    const leg = (q: Pixels, x: number, f: number, t: number) => { q.poly([[x - 4, 50 + d], [x + 4, 50 + d], [x + 3, f - 3], [x - 3, f - 3]], slab(lit(dark, 1.15 * t), x - 4, 8)); q.rect(x - 3, 58, 6, 2, lit(steel, t)); q.rect(x - 3, f - 3, side ? 9 : 7, 3, lit(steel, t * 0.8)) }
    const skirt = (q: Pixels, w: number) => { q.poly(M([[-w, 46], [w, 46], [w + 4, 60], [w, 58], [w * 0.5, 63], [0, 58], [-w * 0.5, 63], [-w, 58], [-w - 4, 60]]), slab(hex('#4c567e'), cx - w, w * 2)); q.rect(cx - w, 47 + d, w * 2, 2, steel); q.ellipse(cx, 48 + d, 2, 2, pale) }
    const head = (q: Pixels, x: number) => {
      const g = X(x); q.ellipse(g, 21 + d, 6, 7, ball(blue, g, 21 + d, 6, 7)); if (back) { q.rect(g - 1, 15 + d, 3, 12, dark); return }
      if (side) { q.poly([[g - 1, 14 + d], [g + 4, 16 + d], [g + 5, 19 + d], [g, 17 + d]], dark); q.poly([[g, 23 + d], [g + 5, 21 + d], [g + 8, 25 + d], [g + 9, 34 + d], [g + 5, 30 + d], [g, 29 + d]], slab(steel, g - 1, 11)); q.line(g + 5, 22 + d, g + 8, 30 + d, pale); q.rect(g + 2, 26 + d, 2, 1, dark) }
      else { q.poly([[g - 3, 14 + d], [g + 3, 14 + d], [g, 19 + d]], dark); q.poly([[g - 5, 24 + d], [g - 1, 21 + d], [g + 1, 21 + d], [g + 5, 24 + d], [g + 4, 29 + d], [g + 1, 32 + d], [g - 1, 32 + d], [g - 4, 29 + d]], slab(steel, g - 5, 10)); q.line(g, 22 + d, g, 30 + d, pale); q.rect(g - 3, 27 + d, 2, 1, dark); q.rect(g + 2, 27 + d, 2, 1, dark) }
    }
    const needle = (q: Pixels, [x, y]: Pt, g: number) => { q.line(x - g * 5, y - 14, x, y, hex('#e0a878'), 2); q.line(x, y, x + g * 6, y + 17, hex('#eef4ff')); q.line(x + 1, y, x + g * 3 + 1, y + 8, steel) }
    const limb = (q: Pixels, a: Pt, b: Pt, c: Pt, t: number) => { const A = M([a, b, c]); curve(q, A[0], A[0], A[1], 6.4, 5.4, lit(blue, t * 1.1)); curve(q, A[1], A[1], A[2], 6, 5, lit(glove, t)); q.ellipse(A[1][0], A[1][1], 2.4, 2.4, lit(steel, t)) }
    const hand = (q: Pixels, [u, v]: Pt, ends: Pt[]) => fingers(q, [X(u), v + d], ends.map(([a, b]) => [a * e, b] as Pt), steel)
    const nib = Math.round(swing(step) * 1.4)
    if (side) {
      eyes.forEach((a, i) => before(p, q => feeler(q, a, i)))
      before(p, q => { limb(q, [3, 36], [11, 42 + s], [19, 38 + s], 0.7); hand(q, [20, 37 + s], [[3, -4], [5, -1], [4, 2]]) })
      before(p, q => leg(q, cx - 1 - s * 5, foot - (s > 0 ? 0 : s < 0 ? 2 : 0), 0.7)); before(p, q => leg(q, cx + s * 5, foot - (s > 0 ? 2 : 0), 1))
      before(p, q => fin(q, [[-4, 32], [-13, 28], [-16, 14], [-9, 3], [-4, 12], [-1, 26]], 1)); before(p, q => { q.poly(M([[-8, 31], [4, 30], [8, 36], [6, 47], [-7, 47]]), slab(steel, cx - 8, 15)); q.ellipse(cx + 5, 37 + d, 2, 2, dark); q.line(cx - 2, 41 + d, cx + 6, 43 + d, dark) }); before(p, q => skirt(q, 8))
      before(p, q => fin(q, [[-9, 32], [-8, 27], [0, 29], [4, 35], [-3, 38], [-10, 36]], 0.92)); before(p, q => head(q, 2)); before(p, q => limb(q, [-3, 37], [3, 47 - s], [14, 41 + nib], 1)); before(p, q => needle(q, [cx + 17, 40 + d + nib], 1)); before(p, q => hand(q, [16, 40 + nib], [[2, -2], [3, 1]])); return
    }
    if (!back) eyes.forEach((a, i) => before(p, q => feeler(q, a, i)))
    if (!back) { before(p, q => fin(q, [[2, 34], [3, 12], [11, 2], [14, 12], [19, 20], [19, 32], [12, 37]], 0.94)); before(p, q => fin(q, [[-3, 33], [-6, 19], [-12, 12], [-13, 22], [-15, 30], [-11, 35]], 1)) }
    before(p, q => leg(q, cx - 5, foot - (s * e > 0 ? 3 : 0), 1)); before(p, q => leg(q, cx + 5, foot - (s * e < 0 ? 3 : 0), 0.85))
    before(p, q => { q.poly(M([[-11, 32], [11, 32], [12, 38], [8, 47], [-8, 47], [-12, 38]]), slab(steel, cx - 12, 24)); if (back) { q.rect(cx - 1, 33 + d, 3, 14, dark); return } q.poly(M([[-4, 32], [4, 32], [2, 46], [-2, 46]]), dark); for (const v of [36, 40, 44]) q.rect(cx - 2, v + d, 4, 1, steel); for (const u of [-8, 8]) q.ellipse(cx + u, 37 + d, 2.4, 2.4, dark) })
    before(p, q => skirt(q, 9))
    before(p, q => { limb(q, [11, 36], [19, 43 + s], [20, 51 + s], 0.9); hand(q, [20, 53 + s], [[-3, 4], [0, 5], [3, 4], [4, 0]]) })
    if (!back) { before(p, q => head(q, 0)) }
    before(p, q => limb(q, [-11, 36], [-18, 46], [-25, 38 + nib], 1)); before(p, q => needle(q, [X(-26), 36 + d + nib], e)); before(p, q => hand(q, [-26, 36 + nib], [[-2, -2], [3, -2], [3, 1]]))
    if (back) { before(p, q => fin(q, [[2, 37], [1, 12], [11, 2], [14, 12], [19, 20], [19, 32], [12, 38]], 0.94)); before(p, q => fin(q, [[-2, 37], [-4, 18], [-12, 12], [-13, 22], [-15, 30], [-11, 37]], 1)); before(p, q => { q.ellipse(cx, 20 + d, 6, 6.5, ball(blue, cx, 20 + d, 6, 6.5)); q.rect(cx - 1, 14 + d, 2, 9, dark) }); eyes.forEach((a, i) => before(p, q => feeler(q, a, i))) }
  }, spark(p, view, step) {
    const side = view === 'side', e = view === 'back' ? -1 : 1, d = sink(step), ice = hex('#a8ecff')
    feelers(side, step).forEach(([u, v], i) => { const x = 49 + e * u, y = v + d; if (i === step) { p.rect(x - 2, y, 4, 1, ice); return } p.ellipse(x, y, 1.9, 1.9, ice); p.set(x - 1, y - 1, WHITE) })
    if (view === 'back') return
    if (side) { p.rect(54, 20 + d, 3, 2, WHITE); p.rect(53, 36 + d, 2, 2, ice) } else { p.rect(45, 20 + d, 3, 2, WHITE); p.rect(51, 20 + d, 3, 2, WHITE); p.rect(40, 36 + d, 2, 2, ice); p.rect(56, 36 + d, 2, 2, ice) }
  } },

  /** A priest of rot in copper vestments gone green: a great half-round fan for a headdress, a grin under a spiked copper visor, and six thin green arms, two with their hands folded, all running with bright slime. */
  veneratedRotpriest: { w: 76, h: 76, body: 32, glow: 0.05, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', cx = 38, e = back ? -1 : 1, s = legs(step), d = sink(step), X = (u: number) => cx + e * u
    const copper = hex('#c8632c'), rust = hex('#8a3c20'), shine = hex('#ee9a56'), green = hex('#5fa98a'), moss = hex('#3b7a68'), skin = hex('#86ad98'), dark = hex('#2e1a1c'), M = (pts: Pt[]): Pt[] => pts.map(([u, v]) => [X(u), v + d])
    const metal = (x0: number, w: number): Fill => (x, y) => { const t = (x - x0) / w; return (Math.floor((x + (y >> 1) % 2) / 3) * 7 + (y >> 1) * 11) % 31 === 0 ? green : t < 0.2 ? shine : t > 0.72 ? rust : copper }
    const fan = (q: Pixels, x: number, k: number) => {
      const R = 17, cy = 23 + d, g = X(x)
      for (let i = 0; i <= 6; i++) { const a = Math.PI + (i / 6) * Math.PI, l = i === 3 ? 22 : i % 6 ? 20.5 : 22; curve(q, [g + Math.cos(a) * 12 * k, cy + Math.sin(a) * 12], [g + Math.cos(a) * 16 * k, cy + Math.sin(a) * 16], [g + Math.cos(a) * l * k, cy + Math.sin(a) * l], 6, 0.6, i % 2 ? copper : shine) }
      for (let y = -R; y <= 1; y++) for (let u = -R; u <= R; u++) { const r = Math.hypot(u, y); if (r > R) continue; const a = Math.atan2(-y, u), ray = Math.abs(((a / Math.PI) * 12) % 1 - 0.5) > 0.36; q.set(g + u * k, cy + y, r > R - 1.6 ? ((u * 3 + y * 5 + 200) % 7 < 3 ? green : copper) : r < 8 ? moss : ray ? moss : y + u * 0.3 < -9 ? hex('#8fcdb0') : green) }
      q.rect(g - 18 * k, cy + 1, 36 * k, 2, rust)
    }
    const face = (q: Pixels, x: number) => {
      const g = X(x), y = 22 + d; q.ellipse(g, y + 1, 5.5, 6, ball(copper, g, y, 5.5, 6)); if (back) { q.rect(g, y - 4, 1, 9, rust); return }
      for (const u of side ? [0, 4] : [-4, 0, 4]) q.line(g + u * 0.7, y - 2, g + u * 1.6, y - 8 + Math.abs(u) * 0.5, shine, u ? 1 : 2)
      const l = side ? g : g - 4; q.rect(l, y + 1, side ? 5 : 8, 2, dark); q.rect(l, y + 4, side ? 5 : 8, 4, dark); for (let i = 0; i < (side ? 3 : 4); i++) q.rect(l + i * 2, y + 4, 1, 2, hex('#f0ecd0')); for (let i = 0; i < (side ? 3 : 4); i++) q.rect(l + i * 2, y + (s ? 7 : 6), 1, 1, hex('#f0ecd0'))
    }
    const reach = (q: Pixels, a: Pt, b: Pt, c: Pt, t: number, up = false) => { const A = M([a, b, c]), g = Math.sign(c[0] - a[0]) * e; arm(q, A[0], A[1], A[2], 3.4, lit(skin, t)); fingers(q, A[2], up ? [[-1, -6], [1, -7], [3, -5]] .map(([u, v]) => [u * g, v] as Pt) : [[g * 5, -1], [g * 6, 1], [g * 4, 3]], lit(skin, t * 1.15)); q.line(A[1][0] - g, A[1][1] + 1, A[1][0] - g * 2, A[1][1] + 4, lit(moss, t)) }
    const hands = palms(side, s)
    if (side) {
      for (const [i, j] of [[0, 1], [1, 0.95]]) before(p, q => reach(q, i ? [3, 46] : [4, 40], i ? [8, 54] : [9, 47], hands[i + 2], 0.72 * j, !i))
      before(p, q => fan(q, 0, 0.42)); before(p, q => { q.poly(M([[-8, 40], [7, 38], [11, 56], [13 + s, 73 - d], [6, 70 - d], [1, 73 - d], [-6, 70 - d], [-13, 73 - d], [-20 - s, 71 - d], [-14, 54]]), metal(cx - 17, 30)); q.poly(M([[4, 46], [8, 46], [11, 72 - d], [4, 70 - d]]), dark); for (const u of [-10, -4]) q.line(X(u * 0.7), 50 + d, X(u * 1.5), 70, rust) })
      before(p, q => { for (const [u, v] of [[-15, 42], [-17, 49]]) curve(q, M([[-6, v - 1]])[0], M([[-10, v]])[0], M([[u - 2, v - 4]])[0], 3, 0.8, shine); q.poly(M([[-6, 31], [5, 31], [9, 42], [8, 50], [3, 47], [-3, 52], [-8, 47], [-14, 50], [-11, 39]]), metal(cx - 13, 21)) }); before(p, q => q.poly(M([[-3, 28], [5, 29], [7, 37], [0, 40], [-5, 34]]), metal(cx - 5, 12))); before(p, q => face(q, 2))
      before(p, q => reach(q, [0, 46], [5, 56], hands[1], 0.95)); before(p, q => reach(q, [1, 39], [5, 48], hands[0], 1.1, true)); return
    }
    before(p, q => fan(q, 0, 1))
    const four = () => { for (const k of [-1, 1]) before(p, q => reach(q, [k * 11, 48], [k * 18, 56], hands[k < 0 ? 2 : 3], k * e < 0 ? 1 : 0.85)); for (const k of [-1, 1]) before(p, q => reach(q, [k * 11, 41], [k * 18, 47], hands[k < 0 ? 0 : 1], k * e < 0 ? 1.1 : 0.95, true)) }
    if (back) four()
    before(p, q => {
      q.poly(M([[-12, 40], [12, 40], [17, 55], [21 + s, 72 - d], [15, 70 - d], [11, 74 - d], [6, 70 - d], [0, 74 - d], [-6, 70 - d], [-11, 74 - d], [-15, 70 - d], [-21 + s, 72 - d], [-17, 55]]), metal(cx - 20, 40))
      if (back) { for (const u of [-9, 0, 9]) q.line(cx + u * 0.6, 48 + d, cx + u * 1.3, 71, rust); return }
      q.poly(M([[-7, 46], [7, 46], [13, 73 - d], [-13, 73 - d]]), dark); q.poly(M([[-4, 44], [4, 44], [4, 60], [7 + s, 73 - d], [2, 70 - d], [-2, 73 - d], [-7 + s, 71 - d], [-4, 60]]), metal(cx - 5, 11)); q.line(cx - 1, 50 + d, cx - 3, 70, rust); q.line(cx + 2, 50 + d, cx + 3, 69, rust)
    })
    before(p, q => {
      for (const k of [-1, 1]) for (const [u, v] of [[21, 35], [22, 42]]) curve(q, M([[k * 10, v + 1]])[0], M([[k * 15, v + 2]])[0], M([[k * u, v - 1]])[0], 3.4, 0.8, k * e < 0 ? shine : rust)
      q.poly(M([[-6, 31], [6, 31], [13, 36], [17, 46], [13, 45], [11, 51], [7, 46], [0, 54], [-7, 46], [-11, 51], [-13, 45], [-17, 46], [-13, 36]]), metal(cx - 16, 32)); if (!back) for (const k of [-1, 1]) q.line(cx + k * 5, 38 + d, cx + k * 9, 47 + d, rust); else q.line(cx, 36 + d, cx, 50 + d, rust)
    })
    before(p, q => q.poly(M([[-7, 29], [-3, 31], [3, 31], [7, 29], [8, 36], [4, 40], [-4, 40], [-8, 36]]), metal(cx - 8, 16))); before(p, q => face(q, 0))
    if (back) return
    four(); for (const k of [-1, 1]) before(p, q => { arm(q, [cx + k * 9, 41 + d], [cx + k * 8, 47 + d], [cx + k * 2, 42 + d], 3, k < 0 ? skin : lit(skin, 0.85)); }); before(p, q => { q.poly([[cx - 4, 40 + d], [cx - 1, 38 + d], [cx + 3, 38 + d], [cx + 5, 41 + d], [cx + 3, 45 + d], [cx - 3, 45 + d]], lit(skin, 1.22)); for (const v of [40, 42]) q.line(cx - 2, v + d, cx + 3, v + 1 + d, moss) })
  }, spark(p, view, step) {
    const side = view === 'side', back = view === 'back', e = back ? -1 : 1, s = legs(step), d = sink(step), slime = hex('#a8e83c'), bright = hex('#e4ff8c'), deep = hex('#5f9a24')
    const drop = (u: number, v: number, end: number, i: number) => { const x = 38 + e * u; for (let y = v; y < end; y++) { const b = (y - step * 3 + i * 5 + 90) % 12; p.set(x, y, b < 3 ? bright : slime); if (y < end - 6 || b < 4) p.set(x + 1, y, deep) } p.rect(x - 1, end - 1, 3, 2, slime); if (end > 72) p.rect(x - 2, 73, 6, 1, slime) }
    palms(side, s).forEach(([u, v], i) => { if (side && i > 1) return; const g = Math.sign(u); drop(u + g * (side ? 1 : 3), v + d + 2, 73, i); drop(u - g * (side ? 2 : 1), v + d + 3, v + 12 + ((i * 5 + step * 3) % 9), i + 2) })
    if (view === 'front') drop(-1, 44 + d, 73, 7)
  } },
} satisfies Record<string, Beast>
