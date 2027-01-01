import { type Fill, hex, lit, mix, Pixels, type RGB } from '../pixels.ts'
import { type Beast, INK, legs, sink, WHITE } from './tools.ts'

type Pt = [number, number]

/** A straight piece as thick one way as another, which a line is not; it may taper. */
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
/** A smooth way through the points, in small steps. */
const curve = (at: Pt[], fine = 14): Pt[] => {
  const out: Pt[] = []
  for (let i = 0; i + 1 < at.length; i++) {
    const a = at[Math.max(0, i - 1)], b = at[i], c = at[i + 1], d = at[Math.min(at.length - 1, i + 2)]
    for (let k = 0; k < fine; k++) { const t = k / fine, f = (j: 0 | 1) => 0.5 * (2 * b[j] + (c[j] - a[j]) * t + (2 * a[j] - 5 * b[j] + 4 * c[j] - d[j]) * t * t + (3 * b[j] - a[j] - 3 * c[j] + d[j]) * t * t * t); out.push([f(0), f(1)]) }
  }
  out.push(at[at.length - 1])
  return out
}
/** A rope, horn or tail along a curve, from one thickness to another; `f` may band it along its length. */
const rope = (p: Pixels, at: Pt[], wide: number, end: number, f: RGB | ((t: number, i: number) => RGB)) => { const c = curve(at); c.forEach(([x, y], i) => { const t = i / (c.length - 1), r = Math.max(0.6, (wide + (end - wide) * t) / 2); p.ellipse(x, y, r, r, typeof f === 'function' ? f(t, i) : f) }) }
/** A round neck or tail along a curve, colored by how far along it is and how far across, from -1 on its left to 1 on its right. */
const tube = (p: Pixels, at: Pt[], wide: number, end: number, f: (t: number, v: number, n: Pt) => RGB) => {
  const c = curve(at, 40), m = c.length - 1
  c.forEach(([x, y], i) => {
    const a = c[Math.max(0, i - 1)], b = c[Math.min(m, i + 1)], l = Math.hypot(b[0] - a[0], b[1] - a[1]) || 1, n: Pt = [-(b[1] - a[1]) / l, (b[0] - a[0]) / l], t = i / m, r = (wide + (end - wide) * t) / 2
    for (let v = -r; v <= r; v += 0.5) p.set(x + n[0] * v, y + n[1] * v, f(t, v / r, n))
  })
}
/** Cloth in folds that spread from a point above. */
const folds = (f: RGB, cx: number, top: number, every = 6): Fill => { const hi = lit(f, 1.25), lo = lit(f, 0.76), deep = lit(f, 0.58); return (x, y) => { const k = (Math.floor((x - cx) * (30 / (30 + Math.max(0, y - top)))) + 600) % every; return k === 0 ? deep : k === 1 ? lo : k === every - 2 ? hi : f } }
/** Round and lit from above and the left. */
const round = (f: RGB, cx: number, cy: number, rx: number, ry = rx): Fill => { const hi = lit(f, 1.25), lo = lit(f, 0.7); return (x, y) => { const t = ((x - cx) / rx) * 0.55 + ((y - cy) / ry) * 0.75; return t < -0.45 ? hi : t > 0.42 ? lo : f } }

/** Conflux. */
export const CONFLUX = {
  /** The dark-skinned druid of Bant under her great hood, navy without and sage within, with gold along every hem, a navy bodice with its golden sign, a sleeve that hangs to the ground, and a tall crooked staff strung with coins that swing as she goes. */
  nobleHierarch: { w: 84, h: 88, body: 52, paint(p, view, step) {
    const s = legs(step), d = sink(step), w = [0, 1, 0, -1][step % 4], foot = 86, side = view === 'side', back = view === 'back', e = back ? -1 : 1, cx = side ? 36 : back ? 46 : 38, X = (u: number) => cx + e * u
    const navy = hex('#33405c'), sage = hex('#a9c3a0'), gold = hex('#e0a63a'), skin = hex('#8a5234'), dusk = hex('#2c2a3c'), wood = hex('#9a7a4c'), pale = hex('#dfe6d4')
    const hood: Fill = (x, y) => { const t = (x - cx) / 14 + (y - 34) / 26; return t < -0.75 ? hex('#5c6e8c') : t > 0.55 ? hex('#222b42') : navy }
    const foots = () => { for (const u of [1, -1]) { const g = side ? u * s * 6 : u * 6, up = u * s > 0 ? 2 : 0; before(p, q => { q.poly(side ? [[cx - 6, 64 + d], [cx + 6, 64 + d], [cx + g + 5, foot - 4 - up], [cx + g - 5, foot - 4 - up]] : [[cx + (u > 0 ? 0 : -11), 63 + d], [cx + (u > 0 ? 11 : 0), 63 + d], [cx + g + 6, foot - 4 - up], [cx + g - 6, foot - 4 - up]], folds(lit(dusk, side && u > 0 ? 0.8 : 1.12), cx + g, 60, 5)); q.rect(cx + g - 4, foot - 4 - up, side ? 10 : 8, 4, hex('#6b4a30')); q.rect(cx + g - 4, foot - 4 - up, side ? 10 : 8, 1, gold) }) } }
    const coin = (q: Pixels, x: number, y: number, r: number) => { q.ellipse(x, y, r, r, round(gold, x, y, r)); if (r > 2) q.rect(x - 1, y, 2, 1, hex('#9c6420')) }
    const staff = (a: Pt, b: Pt) => before(p, q => {
      const at = (t: number): Pt => [a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t]
      rope(q, [a, [at(0.35)[0] + 1, at(0.35)[1]], [at(0.7)[0] - 1, at(0.7)[1]], b], 3.4, 3, (t, i) => (i % 9 < 1 ? lit(wood, 0.6) : t > 0.5 && i % 3 === 0 ? lit(wood, 1.25) : wood))
      for (const [t, u, l, r] of [[0.97, 4, 3, 2], [0.89, 5, 5, 3.2], [0.81, -5, 3, 3.2], [0.78, 5, 7, 2], [0.5, 4, 5, 2.2], [0.42, 5, 7, 2.2]]) { const [x, y] = at(t), g = x + e * u + w * (l > 4 ? 1 : 0.5); q.line(x + e * (u > 0 ? 1 : -1), y, g, y + l - 1, hex('#5a4028')); coin(q, g, y + l + 1, r) }
    })
    const fist = (x: number, y: number) => before(p, q => { q.ellipse(x, y, 3.4, 3, round(skin, x, y, 3.4, 3)); q.rect(x - 2, y, 4, 1, lit(skin, 0.68)) })
    const sleeve = (q: Pixels, a: Pt, b: Pt, wide: number, end: number, t = 1) => { const n: Pt = [b[0] - a[0], b[1] - a[1]], l = Math.hypot(...n); bar(q, a, b, wide, (x, y) => { const v = ((x - a[0]) * -n[1] + (y - a[1]) * n[0]) / l * (n[0] < 0 ? -1 : 1), u = ((x - a[0]) * n[0] + (y - a[1]) * n[1]) / l; return u > l - 2.5 ? gold : lit(sage, (v < -1.5 ? 1.25 : v > 2 ? 0.66 : (Math.floor(u * 0.5 + v) + 90) % 6 < 1 ? 0.78 : 1) * t) }, end) }
    const trail = (x: number, y: number, dir: number) => before(p, q => q.poly([[x - dir * 5, y - 3], [x + dir * 4, y - 5], [x + dir * 7, y + 2], [x + dir * (9 + w), y + 14], [x + dir * (13 + w * 2), y + 25], [x + dir * (17 + w * 2), y + 33], [x + dir * (10 + w * 2), y + 31], [x + dir * (6 + w * 2), y + 35], [x + dir * (3 + w), y + 22], [x - dir * 2, y + 9]], (a, b) => { const k = (Math.floor((a - x) * dir - (b - y) * 0.3) + 200) % 6; return k === 0 ? lit(sage, 0.6) : k === 1 ? lit(sage, 0.8) : k === 4 ? lit(sage, 1.35) : sage }))
    if (side) {
      const hx = cx + 3, hy = 32 + d
      trail(cx + 15, 52 + d, 1); before(p, q => { limb(q, [[cx + 2, 48 + d], [cx + 15, 53 + d]], 7, lit(skin, 0.75), 6); sleeve(q, [cx + 14, 53 + d], [cx + 23, 41], 9, 6, 0.85) })
      foots()
      before(p, q => { q.poly([[cx - 7, 46 + d], [cx + 7, 46 + d], [cx + 8, 56 + d], [cx + 7, 66 + d], [cx - 7, 66 + d]], folds(sage, cx, 40, 5)); q.poly([[cx - 3, 46 + d], [cx + 8, 46 + d], [cx + 10, 54 + d], [cx + 7, 58 + d], [cx - 3, 56 + d]], navy); for (let u = -3; u < 8; u++) q.rect(cx + u, 57 + d, 1, 3, u & 1 ? pale : lit(sage, 0.7)); q.rect(cx + 4, 49 + d, 3, 1, gold); q.rect(cx + 4, 49 + d, 1, 5, gold); q.rect(cx + 4, 53 + d, 4, 1, gold); q.rect(cx - 8, 65 + d, 16, 3, dusk); coin(q, cx - 1, 66 + d, 2.6) })
      staff([cx + 20, foot], [cx + 26, 3])
      before(p, q => { q.poly([[hx - 2, hy - 9], [hx + 7, hy - 8], [hx + 8, hy - 3], [hx + 10, hy + 1], [hx + 8, hy + 2], [hx + 8, hy + 5], [hx + 6, hy + 8], [hx + 2, hy + 9], [hx + 2, hy + 14], [hx - 4, hy + 14]], (x) => (x < hx + 2 ? lit(skin, 0.72) : skin)); q.rect(hx + 1, hy - 6, 7, 2, gold); q.rect(hx + 5, hy - 2, 2, 3, INK); q.rect(hx + 5, hy - 2, 1, 1, WHITE); q.rect(hx + 4, hy - 4, 4, 1, hex('#3a2018')); q.rect(hx + 6, hy + 4, 2, 1, hex('#5c2c24')) })
      before(p, q => { q.poly([[hx - 5, hy + 2], [hx + 1, hy + 3], [hx + 5, hy + 15], [hx - 1, hy + 18], [hx - 11, hy + 16], [hx - 12, hy + 6]], folds(sage, hx - 3, hy, 5)); q.line(hx + 1, hy + 4, hx + 5, hy + 15, gold); q.line(hx + 5, hy + 15, hx - 9, hy + 17, gold) })
      before(p, q => { q.poly([[hx + 7, hy - 11], [hx + 3, hy - 16], [hx - 3, hy - 17], [hx - 10, hy - 12], [hx - 13, hy - 2], [hx - 13, hy + 8], [hx - 3, hy + 5], [hx, hy - 4], [hx + 3, hy - 8]], hood); q.line(hx + 7, hy - 11, hx + 2, hy - 8, gold); q.line(hx + 2, hy - 8, hx - 1, hy - 3, gold); q.line(hx - 1, hy - 3, hx - 3, hy + 5, gold) })
      before(p, q => { q.ellipse(hx + 1, hy + 7, 2.4, 2.8, gold); q.rect(hx + 1, hy + 7, 1, 1, lit(skin, 0.7)) })
      before(p, q => { limb(q, [[cx - 2, 50 + d], [cx - 3 + s, 60 + d]], 7, round(skin, cx - 3, 54, 6, 9), 6); q.poly([[cx - 7 + s, 59 + d], [cx + 1, 59 + d], [cx, 70 + d], [cx - 5, 76 + d + w], [cx - 9, 72 + d]], folds(sage, cx - 3, 50, 4)); sleeve(q, [cx - 4 + s, 60 + d], [cx + 18, 65], 9, 6) }); fist(cx + 21, 64); fist(cx + 24, 40); return
    }
    const hx = cx, hy = 32 + d, up: Pt = [X(20), 40 - s], low: Pt = [X(11), 66]
    const body = () => before(p, q => {
      q.poly([[cx - 11, 45 + d], [cx + 11, 45 + d], [cx + 9, 58 + d], [cx + 11, 66 + d], [cx - 11, 66 + d], [cx - 9, 58 + d]], folds(sage, cx, 40, 6))
      q.rect(cx - 11, 65 + d, 22, 4, dusk); q.rect(cx - 11, 65 + d, 22, 1, lit(navy, 1.1)); for (const u of [-7, 7]) coin(q, cx + u, 67 + d, 3.2)
    })
    const highArm = () => { trail(X(24), 54 + d, e); before(p, q => { limb(q, [[X(10), 48 + d], [X(23), 54 + d]], 7, round(skin, X(16), 50, 9, 6), 6); sleeve(q, [X(23), 54 + d], [X(21), 45 - s], 9, 6) }) }
    const pole = () => { staff([X(5), foot - 1], [X(27), 4]); before(p, q => q.ellipse(X(17.5), 41 - s, 0.1, 0.1, skin)) }
    const lowArm = () => { before(p, q => { limb(q, [[X(-12), 49 + d], [X(-16), 61 + d]], 7.5, round(skin, X(-14), 54, 7, 9), 6); q.poly([[X(-21), 58 + d], [X(-11), 58 + d], [X(-8), 69 + d], [X(-15), 80 + d + w], [X(-21 + w), 75 + d]], folds(sage, X(-15), 50, 4)) }); if (!back) { before(p, q => sleeve(q, [X(-16), 61 + d], [X(8), 67], 10, 6)); fist(low[0], low[1]) } }
    if (back) {
      pole(); highArm(); fist(X(17), 41 - s); foots(); body(); lowArm()
      before(p, q => { q.poly([[cx - 13, 40 + d], [cx + 13, 40 + d], [cx + 15, 54 + d], [cx + 5, 59 + d], [cx, 61 + d], [cx - 5, 59 + d], [cx - 15, 54 + d]], folds(sage, cx, 34, 6)); for (const u of [-1, 1]) { q.line(cx + u * 15, 53 + d, cx + u * 5, 58 + d, gold, 2); q.line(cx + u * 5, 58 + d, cx, 60 + d, gold, 1) } })
      before(p, q => { q.poly([[hx - 12, hy + 15], [hx - 13, hy], [hx - 10, hy - 11], [hx - 4, hy - 16], [hx + 1, hy - 17], [hx + 6, hy - 15], [hx + 11, hy - 9], [hx + 13, hy + 1], [hx + 12, hy + 15], [hx, hy + 19]], hood); q.line(hx, hy - 15, hx + 1, hy + 16, hex('#222b42')); q.line(hx - 12, hy + 14, hx, hy + 18, gold); q.line(hx, hy + 18, hx + 12, hy + 14, gold) }); return
    }
    highArm(); foots(); body()
    before(p, q => q.poly([[hx - 12, hy + 12], [hx - 13, hy], [hx - 11, hy - 10], [hx - 6, hy - 16], [hx - 1, hy - 19], [hx + 2, hy - 18], [hx + 7, hy - 15], [hx + 11, hy - 10], [hx + 13, hy], [hx + 12, hy + 12]], hood))
    before(p, q => { q.rect(cx - 3, hy + 6, 6, 9, lit(skin, 0.72)); q.poly([[cx - 4, hy + 14], [cx + 4, hy + 14], [cx, hy + 20]], skin) })
    for (const u of [-1, 1]) {
      before(p, q => { q.poly([[hx + u * 8, hy + 2], [hx + u * 13, hy + 2], [hx + u * 17, hy + 14], [hx + u * 11, hy + 18], [hx + u * 4, hy + 13]], (x, y) => ((Math.floor(Math.abs(x + 0.5 - hx) * 2 - y) + 200) % 7 < 2 ? lit(sage, 0.76) : lit(sage, 1.12))); q.line(hx + u * 8, hy + 1, hx + u * 13, hy + 2, gold); q.line(hx + u * 17, hy + 14, hx + u * 11, hy + 17, gold) })
      before(p, q => { q.poly([[cx + u * 2, hy + 14], [cx + u * 7, hy + 12], [cx + u * 13, hy + 16], [cx + u * 12, hy + 24], [cx + u * 6, hy + 27], [cx + u * 1, hy + 25]], u > 0 ? lit(navy, 0.85) : navy); q.line(cx + u * 2, hy + 13, cx + u * 7, hy + 12, gold); q.line(cx + u * 7, hy + 12, cx + u * 13, hy + 16, gold, 1); for (let k = 1; k < 12; k++) q.rect(cx + u * k - (u < 0 ? 1 : 0), hy + 26 - (k > 8 ? 1 : 0), 1, 3, k & 1 ? pale : lit(sage, 0.68)) })
      const g = (a: number, b: number, l: number, h: number) => p.rect(u > 0 ? cx + a : cx - a - l, hy + b, l, h, gold)
      g(1, 21, 5, 1); g(4, 17, 1, 5); g(4, 17, 4, 1); g(7, 19, 2, 1); g(6, 21, 1, 2)
    }
    p.rect(cx - 1, hy + 18, 2, 2, gold); p.rect(cx, hy + 22, 1, 3, gold)
    before(p, q => {
      q.poly([[hx - 7, hy - 9], [hx + 7, hy - 9], [hx + 8, hy - 1], [hx + 6, hy + 6], [hx + 2, hy + 10], [hx - 2, hy + 10], [hx - 6, hy + 6], [hx - 8, hy - 1]], (x) => (x > hx + 3 ? lit(skin, 0.76) : x < hx - 4 ? lit(skin, 1.15) : skin))
      q.rect(hx - 7, hy - 9, 14, 3, hex('#2a1a1c')); q.rect(hx - 7, hy - 7, 14, 2, gold); for (let k = -6; k < 7; k += 3) q.rect(hx + k, hy - 7, 1, 1, hex('#fff0b0'))
      for (const u of [-1, 1]) { const l = u < 0 ? hx - 6 : hx + 2; q.rect(l, hy - 3, 4, 1, hex('#3a2018')); q.rect(l, hy - 1, 4, 3, hex('#f4ead8')); q.rect(l + 1, hy - 1, 2, 3, INK); q.rect(l + 1, hy - 1, 1, 1, WHITE) }
      q.rect(hx, hy + 1, 1, 3, lit(skin, 0.66)); q.rect(hx - 2, hy + 6, 4, 1, hex('#5c2c24')); q.rect(hx - 1, hy + 7, 2, 1, hex('#b06a50'))
    })
    for (const u of [-1, 1]) before(p, q => { q.ellipse(hx + u * 8, hy + 7 + w * 0.5, 2.8, 3.2, gold); q.rect(hx + u * 8 - 1, hy + 7, 2, 1, navy) })
    staff([X(5), foot - 1], [X(27), 4]); fist(up[0] - 2, up[1]); lowArm()
  } },

  /** The soul of the worlds over its own small country: five pale necks as long as rivers arching out of a storm, each with a crest of thorns, an eye of its own color and its own mind about where to look, and under the cloud and the rain the tops of a forest, to show how large it is. */
  progenitus: { w: 128, h: 106, body: 42, flies: true, glow: 0.1, paint(p, view, step) {
    const cx = 64, side = view === 'side', back = view === 'back', a = (step * Math.PI) / 2
    const pale = hex('#d8d2c4'), mid = hex('#a9a29e'), dim = hex('#77717c'), dark = hex('#514c60'), fog = hex('#6a6480')
    const eyes = ['#fff6c8', '#5cc4ff', '#c07aff', '#ff5a3c', '#6cf06a'].map(hex)
    // Far necks fade into the weather, and all do where they leave the cloud.
    const neck = (at: Pt[], far: number, wide = 11) => before(p, q => tube(q, at, wide, 6, (t, v, n) => { const l = -(n[0] * v * 0.35 + n[1] * v * -0.9), up = n[1] < 0 ? v : -v, k = Math.floor(t * 26) !== Math.floor(t * 26 + 0.22), c = up * Math.sign(n[1] || 1) * 0 + l > 0.45 ? pale : l > -0.2 ? mid : dim; return mix(mix(k ? lit(c, 0.84) : c, fog, far), fog, Math.max(0, 0.75 - t * 2.4)) }))
    const head = ([x, y]: Pt, ang: number, e: number, eye: RGB, far: number, gape = 0) => {
      const F: Pt = [Math.cos(ang), Math.sin(ang)], U: Pt = [Math.sin(ang) * e, -Math.cos(ang) * e], P = (f: number, u: number): Pt => [x + F[0] * f + U[0] * u, y + F[1] * f + U[1] * u], c = (f: RGB) => mix(f, fog, far)
      before(p, q => { for (const [f, u, f1, u1] of [[-1, 4, -13, 8], [0, 4, -11, 13], [2, 5, -6, 15], [-3, 2, -12, 3], [4, 4, 0, 11]]) bar(q, P(f, u), P(f1, u1), 3, c(f1 < -11 ? dim : mid), 0.8) })
      before(p, q => { q.poly([P(-3, -2), P(4, -3), P(11, -5 - gape), P(12, -3 - gape), P(4, 0)], c(dim)); q.poly([P(-5, -4), P(-5, 4), P(0, 6), P(5, 5), P(10, 2), P(15, 1), P(16, -2), P(11, -2), P(5, -2), P(1, -5)], (u, v) => { const k = (u - x) * U[0] + (v - y) * U[1]; return c(k > 2 ? pale : k > -1 ? mid : dim) }); for (const f of [8, 11, 14]) { const t = P(f, -3); q.rect(t[0], t[1], 1, 1, WHITE) } const n = P(14, 0); q.rect(n[0], n[1], 1, 1, c(dark)) })
      if (!back) { const t = P(4, 2); p.rect(Math.floor(t[0]) - 1, Math.floor(t[1]), 3, 2, c(dark)); p.rect(Math.floor(t[0]), Math.floor(t[1]), 2, 2, eye) }
    }
    const sway = (k: number, r: number) => Math.sin(a + k * 1.3) * r
    const cloud = (y: number, n: number, r: number, c: RGB, k: number, span: number) => before(p, q => { for (const [f, o, z] of [[lit(c, 0.8), 1.5, 1], [lit(c, 1.5), 0, 0.96], [lit(c, 1.18), 1.5, 0.9], [c, 3.5, 0.78]] as [RGB, number, number][]) for (let i = 0; i < n; i++) { const u = (i / (n - 1)) * 2 - 1, x = cx + u * span + sway(i + k, 1), v = y + u * u * 4 + ((i * 7 + k) % 3) * 2, m = r * (1 - u * u * 0.35); q.ellipse(x + o * 0.4, v + o, m * 1.35 * z, m * z, f) } })
    const land = () => {
      // The forest, with a river in it.
      before(p, q => { for (let i = 0; i < 17; i++) { const u = i / 8 - 1, x = cx + u * 43, y = 97 + (1 - u * u) * 2 - ((i * 5) % 3), r = 3.2 + ((i * 7) % 3) * 0.9; q.ellipse(x, y, r * 1.1, r, (g, h) => (h < y - 1 && g < x + 1 ? hex('#4f8048') : h > y + 1 ? hex('#1c3626') : hex('#33603a'))) } q.poly([[cx - 30, 100], [cx - 14, 97], [cx - 4, 98], [cx + 8, 96], [cx + 14, 97], [cx, 100], [cx - 12, 101]], hex('#d8dccc')); q.line(cx - 18, 99, cx - 4, 99, hex('#8fb0b8')) })
    }
    type Head = [Pt[], number, number, number, number]
    const run = (list: Head[]) => list.forEach(([at, ang, e, i, far]) => { const n = at.length, move = at.map(([x, y], k): Pt => [x + sway(i * 2, 2.2) * (k / n) ** 1.5 * 1.3, y + sway(i * 2 + 1, 1.6) * (k / n)]); neck(move, far); head(move[n - 1], ang + sway(i, 0.1), e, eyes[i], far * 0.8, step % 4 === i % 4 ? 2 : 0) })
    if (side) {
      cloud(76, 9, 8, hex('#57536e'), 1, 44)
      run([[[[62, 84], [36, 79], [16, 72], [7, 60], [11, 51], [19, 51]], 0.55, 1, 2, 0.4], [[[76, 82], [82, 62], [82, 42], [92, 30], [102, 36]], 0.7, 1, 4, 0.42],
        [[[58, 84], [42, 64], [32, 44], [30, 27], [37, 18], [47, 22]], 0.75, 1, 1, 0.2], [[[72, 84], [60, 66], [54, 42], [62, 25], [77, 19], [88, 26]], 0.6, 1, 0, 0], [[[82, 84], [72, 70], [71, 55], [80, 46], [92, 50]], 0.5, 1, 3, 0.08]])
    } else {
      const m = back ? -1 : 1, X = (u: number) => cx + m * u, g = (e: number) => (m * e > 0 ? 1 : -1), list: Head[] = [
        [[[X(-10), 82], [X(-30), 72], [X(-44), 58], [X(-43), 46], [X(-48), 41]], 0, 0, 2, 0.35], [[[X(10), 82], [X(30), 74], [X(46), 62], [X(42), 48], [X(47), 43]], 0, 0, 4, 0.35],
        [[[X(-8), 82], [X(-22), 62], [X(-20), 40], [X(-28), 25], [X(-38), 25]], 0, 0, 1, 0.12], [[[X(8), 82], [X(20), 60], [X(17), 36], [X(25), 22], [X(36), 23]], 0, 0, 3, 0.12]]
      const ang = (e: number) => (g(e) > 0 ? 0.75 : Math.PI - 0.75)
      cloud(76, 9, 8, hex('#57536e'), 1, 44); run(list.map(([at, , , i, far], k): Head => [at, ang(k % 2 ? 1 : -1), g(k % 2 ? 1 : -1), i, far]))
      // The one in the middle, which looks at you.
      const x = cx + sway(0, 1.6), y = 28 + sway(1, 1.2)
      neck([[cx, 84], [X(-7), 66], [X(5), 48], [x, y + 2]], 0, 13)
      before(p, q => { for (const u of [-1, 1]) for (const [f, h, f1, h1] of [[4, -3, 15, -8], [3, -5, 11, -15], [1, -6, 5, -19], [5, 0, 15, 0]]) bar(q, [x + u * f, y + h], [x + u * f1, y + h1], 3, f1 > 12 ? dim : mid, 0.8) })
      before(p, q => { q.poly([[x - 7, y - 4], [x - 3, y - 8], [x + 3, y - 8], [x + 7, y - 4], [x + 7, y + 1], [x + 4, y + 6], [x + 4, y + 12], [x + 2, y + 14], [x - 2, y + 14], [x - 4, y + 12], [x - 4, y + 6], [x - 7, y + 1]], u => (u < x - 2 ? pale : u > x + 2 ? dim : mid)); if (!back) { for (const u of [-1, 1]) { q.line(x + u * 7, y - 4, x + u * 2, y, dark, 1); q.rect(u < 0 ? x - 6 : x + 3, y, 3, 2, eyes[0]); q.rect(u < 0 ? x - 5 : x + 3, y, 1, 2, INK); q.rect(x + u * 2 - 0.5, y + 10, 1, 1, dark) } q.rect(x - 3, y + 12, 6, 1, dark) } else { q.line(x, y - 7, x, y + 10, pale, 1); for (const v of [-3, 1, 5]) q.rect(x - 3, y + v, 6, 1, dim) } })
    }
    cloud(82, 8, 7, hex('#7d7892'), 4, 41); land()
  }, spark(p, view, step) {
    // Rain out of the cloud, onto the trees.
    for (let i = 0; i < 30; i++) { const x = (view === 'back' ? 20 : 18) + i * 3.1, y = 86 + ((i * 5 + step * 3) % 8); p.line(x, y, x - 1, y + 3, i % 3 ? hex('#a9a8c4') : hex('#dfe2ee')) }
  } },

  /** The seeker of lost holy places: a white shawl wound about her head, armor of old bronze with a great medal on the shoulder, a red baldric and belt with a pouch, a long white coat hemmed with gold, a dark square shield on her back and her sword held low; and behind her the ruin's own arches, drawn in light. */
  knightOfTheReliquary: { w: 92, h: 88, body: 52, glow: 0.05, paint(p, view, step) {
    const s = legs(step), d = sink(step), w = [0, 1, 0, -1][step % 4], foot = 86, side = view === 'side', back = view === 'back', e = back ? -1 : 1, cx = 46, X = (u: number) => cx + e * u
    const white = hex('#dcd6c6'), bronze = hex('#a67c3c'), old = hex('#5e4526'), gleam = hex('#f0cf7c'), red = hex('#a8442c'), skin = hex('#e6b48e'), dark = hex('#34343e'), steel = hex('#a9b4c2')
    const plate = (x: number, y: number, r: number, t = 1): Fill => (u, v) => { const k = ((u - x) / r) * 0.5 + ((v - y) / r) * 0.8; return lit(k < -0.6 ? gleam : k < 0.05 ? bronze : k < 0.6 ? hex('#7c5a2e') : old, t) }
    const medal = (q: Pixels, x: number, y: number, r: number) => { q.ellipse(x, y, r, r, gleam); q.ellipse(x, y, r - 1, r - 1, bronze); q.ellipse(x, y, r - 2.4, r - 2.4, gleam) }
    const boots = () => { for (const u of [1, -1]) { const g = side ? u * s * 7 : u * 6, up = u * s > 0 ? 3 : 0; before(p, q => { limb(q, [[cx + g * 0.5, 66 + d], [cx + g, foot - 5 - up]], 8, plate(cx + g, 74, 9, side && u > 0 ? 0.7 : 1), 7); q.rect(cx + g - 4, foot - 4 - up, side ? 11 : 8, 4, side && u > 0 ? lit(old, 0.8) : old); q.rect(cx + g - 3, foot - 4 - up, 5, 1, bronze) }) } }
    const coat = (l: number, r: number, from: number, to: number, split: number | null) => before(p, q => { q.poly([[l, from], [r, from], [r + 5 + w, to], [(l + r) / 2, to + 2], [l - 5 + w, to]], folds(white, (l + r) / 2, from - 12, 6)); q.line(l - 5 + w, to - 1, (l + r) / 2, to + 1, gleam, 1); q.line((l + r) / 2, to + 1, r + 4 + w, to - 1, gleam, 1); if (split !== null) { q.line(split, from, split - 2 + w, to, old, 1); q.line(split + 1, from, split - 1 + w, to, gleam, 2); q.line(split - 2, from, split - 4 + w, to, gleam, 1) } })
    const shield = (x: number, y: number, k: number) => before(p, q => { const at: Pt[] = ([[-13, -12], [11, -17], [17, 8], [-6, 17]] as Pt[]).map(([u, v]) => [x + u * k, y + v]); q.poly(at, hex('#6c6a72')); q.poly(at.map(([u, v]): Pt => [x + (u - x) * 0.84, y + (v - y) * 0.86]), (u, v) => ((Math.floor(u * k + v * 0.3) + 200) % 9 < 1 ? hex('#26262e') : u * k + v < x * k + y - 6 ? hex('#4c4a54') : dark)); for (const [u, v] of at) q.rect(u + (x - u) * 0.14 - 1, v + (y - v) * 0.14 - 1, 2, 2, bronze) })
    const sword = (at: Pt, to: Pt) => before(p, q => { const l = Math.hypot(to[0] - at[0], to[1] - at[1]), u: Pt = [(to[0] - at[0]) / l, (to[1] - at[1]) / l], n: Pt = [-u[1], u[0]]; bar(q, [at[0] + u[0] * 3, at[1] + u[1] * 3], [to[0] - u[0] * 4, to[1] - u[1] * 4], 5, steel); bar(q, [to[0] - u[0] * 5, to[1] - u[1] * 5], to, 5, steel, 0.5); q.line(at[0] + u[0] * 4, at[1] + u[1] * 4, to[0] - u[0] * 5, to[1] - u[1] * 5, WHITE); bar(q, [at[0] + u[0] * 3 + n[0] * 5, at[1] + u[1] * 3 + n[1] * 5], [at[0] + u[0] * 3 - n[0] * 5, at[1] + u[1] * 3 - n[1] * 5], 2.6, gleam); bar(q, at, [at[0] - u[0] * 5, at[1] - u[1] * 5], 2.5, red); q.ellipse(at[0] - u[0] * 6, at[1] - u[1] * 6, 2, 2, gleam) })
    const gauntlet = (x: number, y: number) => before(p, q => { q.ellipse(x, y, 3.8, 3.6, plate(x, y, 4)); q.rect(x - 2, y, 4, 1, old) })
    const arm = (a: Pt, b: Pt, c: Pt, t = 1) => before(p, q => { limb(q, [a, b, c], 9, plate((a[0] + b[0]) / 2, (a[1] + c[1]) / 2, 10, t), 7); medal(q, b[0], b[1], 3.2); for (let i = 1; i < 4; i++) { const k = i / 4, x = b[0] + (c[0] - b[0]) * k, y = b[1] + (c[1] - b[1]) * k; q.rect(x - 3, y, 6, 1, old) } })
    const pauldron = (x: number, y: number, e1: number, t = 1) => { before(p, q => { q.poly([[x - e1 * 2, y - 4], [x + e1 * 3, y - 4], [x + e1 * 6, y - 12]], lit(hex('#6f5330'), t)) }); before(p, q => { q.ellipse(x, y, 7, 6, plate(x, y, 7, t)); q.ellipse(x + e1 * 1, y + 4, 6, 4, plate(x, y + 2, 7, t * 0.9)); medal(q, x, y, 3.6) }) }
    // The shawl over one shoulder, which she wears as a cape.
    const cape = (at: Pt[], x: number) => before(p, q => { q.poly(at, folds(white, x, 38, 5)); const n = at.length; for (let i = 2; i < n - 1; i++) q.line(at[i][0], at[i][1] - 1, at[i + 1][0], at[i + 1][1] - 1, bronze, 1) })
    const belt = (q: Pixels, l: number, r: number) => { q.rect(l, 62 + d, r - l, 4, red); q.rect(l, 62 + d, r - l, 1, lit(red, 1.35)); for (let x = l + 2; x < r; x += 4) q.rect(x, 63 + d, 1, 1, gleam) }
    if (side) {
      const hx = cx + 2, hy = 31 + d
      sword([cx + 12 + s * 2, 66 + d], [cx + 34, 82]); arm([cx + 3, 48 + d], [cx + 7, 57 + d], [cx + 12 + s * 2, 66 + d], 0.75)
      shield(cx - 13, 50 + d, -0.8); boots(); coat(cx - 7, cx + 7, 64 + d, 78, cx + 4)
      before(p, q => { q.poly([[cx - 8, 45 + d], [cx + 6, 44 + d], [cx + 10, 50 + d], [cx + 9, 57 + d], [cx + 7, 65 + d], [cx - 7, 65 + d]], plate(cx + 1, 53 + d, 12)); bar(q, [cx - 6, 46 + d], [cx + 9, 60 + d], 3.4, red); belt(q, cx - 8, cx + 8) }); before(p, q => { q.rect(cx + 2, 66 + d, 6, 7, red); q.rect(cx + 2, 66 + d, 6, 2, lit(red, 0.7)); q.rect(cx + 4, 68 + d, 2, 2, gleam) })
      arm([cx - 2, 49 + d], [cx - 4 - s, 58 + d], [cx + 1 - s * 4, 67 + d]); gauntlet(cx + 1 - s * 4, 69 + d)
      cape([[cx + 5, 43 + d], [cx + 5, 50 + d], [cx, 60 + d], [cx - 10 + w, 69 + d], [cx - 21 + w * 2, 72 + d], [cx - 17 + w, 58 + d], [cx - 9, 43 + d]], cx - 4); pauldron(cx + 1, 48 + d, -1)
      before(p, q => { q.poly([[hx - 1, hy - 8], [hx + 7, hy - 8], [hx + 8, hy - 2], [hx + 10, hy + 2], [hx + 8, hy + 3], [hx + 8, hy + 6], [hx + 5, hy + 9], [hx - 1, hy + 9]], x => (x < hx + 2 ? lit(skin, 0.78) : skin)); q.poly([[hx, hy - 9], [hx + 8, hy - 9], [hx + 7, hy - 5], [hx + 1, hy]], hex('#6b452c')); q.rect(hx + 5, hy - 1, 2, 3, INK); q.rect(hx + 5, hy - 1, 1, 1, WHITE); q.rect(hx + 6, hy + 5, 2, 1, hex('#b0604e')) })
      before(p, q => { q.poly([[hx + 8, hy - 9], [hx + 4, hy - 14], [hx - 3, hy - 15], [hx - 10, hy - 10], [hx - 11, hy], [hx - 10, hy + 9], [hx - 13, hy + 15], [hx - 4, hy + 17], [hx + 6, hy + 16], [hx + 9, hy + 11], [hx + 2, hy + 8], [hx, hy + 1], [hx + 2, hy - 6]], (x, y) => { const k = (Math.floor(Math.hypot(x - hx - 6, y - hy)) + 1) % 5; return y > hy + 9 ? ((y - hy + Math.floor(x / 4)) % 4 < 1 ? lit(white, 0.66) : white) : k < 1 ? lit(white, 0.72) : x < hx - 8 ? lit(white, 0.8) : lit(white, 1.15) }) }); return
    }
    const hx = cx - (back ? -1 : 1), hy = 31 + d
    const trunk = () => before(p, q => { q.poly([[cx - 12, 46 + d], [cx + 12, 46 + d], [cx + 11, 56 + d], [cx + 9, 65 + d], [cx - 9, 65 + d], [cx - 11, 56 + d]], plate(cx, 54 + d, 13)); if (!back) { q.rect(cx, 48 + d, 1, 13, old); q.line(cx - 9, 57 + d, cx - 1, 60 + d, gleam); q.line(cx + 9, 57 + d, cx + 1, 60 + d, gleam); q.line(cx - 8, 59 + d, cx - 1, 62 + d, old); q.line(cx + 8, 59 + d, cx + 1, 62 + d, old) } bar(q, [X(11), 45 + d], [X(-9), 62 + d], 4, red); bar(q, [X(11), 46 + d], [X(-8), 62 + d], 1, lit(red, 0.65)); belt(q, cx - 10, cx + 10) })
    const swordArm = () => { const h: Pt = [X(-21), 66 + d + s]; sword(h, [X(-37), 83]); arm([X(-14), 50 + d], [X(-18), 58 + d], h); gauntlet(h[0], h[1]) }
    const offArm = () => { arm([X(14), 50 + d], [X(19), 59 + d], [X(18), 68 + d - s], 0.88); gauntlet(X(18), 70 + d - s) }
    const mantle = () => cape([[X(-3), 42 + d], [X(-4), 48 + d], [X(-12), 57 + d], [X(-17), 65 + d], [X(-28 + w), 69 + d], [X(-25), 56 + d], [X(-17), 45 + d]], X(-12))
    const shawl = (q: Pixels) => q.poly([[hx - 11, hy + 9], [hx - 11, hy - 3], [hx - 8, hy - 11], [hx - 3, hy - 15], [hx + 4, hy - 15], [hx + 9, hy - 10], [hx + 11, hy - 2], [hx + 11, hy + 9], [hx + 13, hy + 15], [hx + 5, hy + 19], [hx - 5, hy + 19], [hx - 13, hy + 15]], (x, y) => { const k = back ? (Math.floor(y - (x - hx) ** 2 * 0.045) + 200) % 5 : (Math.floor(Math.hypot((x - hx) * 1.1, y - hy)) + 1) % 5; return y > hy + 9 ? ((y - hy + Math.floor(Math.abs(x - hx) / 4)) % 4 < 1 ? lit(white, 0.66) : white) : k < 1 ? lit(white, 0.74) : x > hx + 6 ? lit(white, 0.84) : lit(white, 1.15) })
    if (back) {
      swordArm(); offArm(); boots(); trunk(); coat(cx - 10, cx + 10, 64 + d, 79, null); pauldron(X(14), 48 + d, e, 0.9); mantle(); pauldron(X(-15), 48 + d, -e); shield(X(5), 51 + d, -1); before(p, shawl); return
    }
    shield(cx + 17, 40 + d, 1); boots(); coat(cx - 10, cx + 10, 64 + d, 79, cx - 2); trunk()
    before(p, q => { q.rect(cx - 12, 66 + d, 7, 8, red); q.rect(cx - 12, 66 + d, 7, 3, lit(red, 0.7)); q.rect(cx - 9, 68 + d, 2, 2, gleam) }); before(p, q => { q.line(cx + 6, 66 + d, cx + 6 + w, 72 + d, old); medal(q, cx + 6 + w, 74 + d, 3) })
    offArm(); pauldron(cx + 14, 48 + d, 1, 0.9); swordArm(); mantle(); pauldron(cx - 15, 48 + d, -1); before(p, shawl)
    before(p, q => {
      const f = hx - 1
      q.poly([[f - 7, hy - 7], [f - 3, hy - 9], [f + 4, hy - 9], [f + 7, hy - 6], [f + 7, hy + 2], [f + 4, hy + 8], [f + 1, hy + 10], [f - 3, hy + 9], [f - 6, hy + 5], [f - 7, hy]], x => (x > f + 3 ? lit(skin, 0.8) : x < f - 4 ? lit(skin, 1.12) : skin))
      q.poly([[f - 7, hy - 7], [f - 3, hy - 9], [f + 4, hy - 9], [f + 7, hy - 6], [f + 7, hy], [f + 4, hy - 5], [f - 1, hy - 7], [f - 6, hy - 4]], hex('#6b452c'))
      for (const l of [f - 6, f + 1]) { q.rect(l, hy - 3, 4, 1, hex('#5a3a28')); q.rect(l, hy - 1, 4, 3, WHITE); q.rect(l + (l < f ? 0 : 1), hy - 1, 2, 3, hex('#33506c')) } q.rect(f - 2, hy + 2, 1, 2, lit(skin, 0.72)); q.rect(f - 3, hy + 6, 4, 1, hex('#b0604e'))
    })
  }, spark(p, view, step) {
    // The arches that were here once, in lines of light; they stand behind her.
    const m = view === 'back' ? -1 : 1, mid = view === 'side' ? 44 : 46
    const arch = (x: number, r: number, top: number, foot: number, k: number) => { const high = r * 1.5, big = (r * r + high * high) / (2 * r); let was = 0; for (let y = top; y < foot; y++) { const up = Math.max(0, top + high - y), h = Math.sqrt(big * big - up * up) - (big - r); for (const u of [-1, 1]) for (let g = Math.min(was, h - 1); g < h; g++) { const c = (y + step * 4 + k * 5 + (u > 0 ? 6 : 0)) % 19 < 6 ? hex('#fffad0') : hex('#e6cf62'), a = Math.round(x + u * m * g); if (!p.solid(a, y)) p.set(a, y, c) } was = h } }
    arch(mid, 41, 2, 80, 0); arch(mid, 36, 9, 80, 1)
    for (const u of [-1, 1]) for (const v of [56, 79]) for (let k = -1; k < 8; k++) { const x = mid + u * (35 + k) - (u < 0 ? 0 : 1); if (!p.solid(x, v)) p.set(x, v, hex('#e6cf62')) }
  } },

  /** The demon dragon who hates everyone: slate-black and sinewy, four arms with claws like sickles all held up at once, two tall horns, an ember for an eye, wings that the fire shines through, and no legs at all but a tail that coils in the flames. */
  malfegor: { w: 128, h: 108, body: 42, flies: true, glow: 0.16, paint(p, view, step) {
    const d = sink(step), w = [0, 2, 0, -2][step % 4], side = view === 'side', back = view === 'back', e = back ? -1 : 1, cx = side ? 58 : 64, X = (u: number) => cx + e * u
    const slate = hex('#4c474f'), hi = hex('#857c80'), lo = hex('#2b262e'), rim = hex('#d9763a'), horn = hex('#3a3236'), claw = hex('#2a2228'), eye = hex('#ffb13c')
    const flesh = (x: number, y: number, rx: number, ry: number, t = 1): Fill => (u, v) => { const k = ((u - x) / rx) * 0.45 + ((v - y) / ry) * 0.8, s = (Math.floor(u * 0.8 + v * 1.7) + 400) % 7 < 1; return lit(k < -0.45 ? hi : k > 0.72 ? rim : k > 0.3 ? lo : s ? lit(slate, 0.8) : slate, t) }
    const wing = (root: Pt, wrist: Pt, tips: Pt[], heel: Pt, t: number) => before(p, q => {
      const rim2: Pt[] = [root, wrist], all = [...tips, heel], far = Math.hypot(tips[1][0] - wrist[0], tips[1][1] - wrist[1])
      all.forEach((a, i) => { rim2.push(a); const n = all[i + 1]; if (n) rim2.push([((a[0] + n[0]) / 2) * 0.82 + wrist[0] * 0.18, ((a[1] + n[1]) / 2) * 0.82 + wrist[1] * 0.18]) })
      // Dark by the bones, and lit through from behind toward the edge.
      q.poly(rim2, (x, y) => { const g = Math.hypot(x - wrist[0], (y - wrist[1]) * 0.9) / far, k = Math.floor(Math.atan2(y - wrist[1], Math.abs(x - wrist[0])) * 8) & 1, c = g > 1.02 ? hex('#e08a3c') : g > 0.8 ? hex('#b0582e') : g > 0.52 ? hex('#7c3e2c') : hex('#4e2d2c'); return lit(k ? c : lit(c, 0.82), t) })
      for (const a of tips) curve([wrist, [(wrist[0] + a[0]) / 2 + (a[0] - wrist[0]) * 0.04, (wrist[1] + a[1]) / 2 - 2], a]).forEach(([x, y], i) => q.rect(x, y, i < 15 ? 2 : 1, 2, lit(lo, t * 1.1)))
      limb(q, [root, [(root[0] + wrist[0]) / 2 + (wrist[0] - root[0]) * 0.18, (root[1] + wrist[1]) / 2 + 3], wrist], 7, flesh((root[0] + wrist[0]) / 2, (root[1] + wrist[1]) / 2, 16, 22, t), 5); q.ellipse(wrist[0], wrist[1], 3.4, 3.4, lit(slate, 1.2 * t))
      const u = Math.sign(wrist[0] - root[0]); rope(q, [[wrist[0], wrist[1] - 1], [wrist[0] - u * 4, wrist[1] - 6], [wrist[0] - u * 9, wrist[1] - 4]], 3.4, 1, hex('#8d7c74'))
    })
    /** A hand as wide as a man, with its claws crooked up and apart; `u` is which side its thumb is not on. */
    const hand = ([x, y]: Pt, u: number, t = 1, k = 1) => { const g = w * 0.3; for (const [a, b, c, h] of [[-6, -1, -11, -9], [-1, -5, -4, -16], [4, -4, 5, -15], [8, 0, 12, -8]]) before(p, q => { const m: Pt = [x + u * a * k, y + b * k], j: Pt = [x + u * (a * 1.45 + g) * k, y + (b * 1.2 - 3) * k], e2: Pt = [x + u * (c + g) * k, y + h * k]; limb(q, [[x + u * a * 0.4, y], m, j], 3.6, lit(slate, 1.1 * t), 3); rope(q, [j, [(j[0] + e2[0]) / 2 + u * (a < 0 ? -1.5 : 1.5), (j[1] + e2[1]) / 2], [e2[0] - u * (a < 0 ? -1.5 : 1.5), e2[1]]], 2.6, 0.8, (v) => (v < 0.3 ? claw : lit(hex('#a8968a'), t))) }); before(p, q => q.ellipse(x, y, 4.6 * k, 4 * k, flesh(x, y, 5, 5.5, t))) }
    const sinew = (t: number) => (_t: number, v: number, n: Pt): RGB => { const l = (v * n[1] + v * n[0] * 0.25) * (n[1] < 0 ? 1 : 1); return lit(l < -0.5 ? hi : l > 0.72 ? rim : l > 0.3 ? lo : slate, t) }
    const arm = (a: Pt, b: Pt, c: Pt, u: number, t = 1, k = 1) => { before(p, q => { q.poly([[b[0] + u * 1, b[1] - 1], [b[0] - u * 4, b[1] + 2], [b[0] + u * 5, b[1] + 9]], lit(claw, 1.3)); tube(q, [a, [(a[0] + b[0]) / 2, (a[1] + b[1]) / 2 - 1], b, [(b[0] + c[0]) / 2 + u * 1.5, (b[1] + c[1]) / 2 + 1], c], 12 * k, 6 * k, sinew(t)) }); hand(c, u, t, k) }
    const flames = (k: number, l: number, r: number, tall: number) => before(p, q => { for (const [c, m, lift] of [[hex('#d84a1c'), 1, 0], [hex('#ff8a2c'), 0.68, 0], [hex('#ffd84a'), 0.36, 0]] as [RGB, number, number][]) { const n = 7, at: Pt[] = [[l + (1 - m) * 9 + 8, 105], [l + (1 - m) * 9, 101 - lift]]; for (let i = 0; i < n; i++) { const t = (i + 0.5) / n, x = l + (1 - m) * 9 + (r - l - (1 - m) * 18) * t, h = tall * m * (0.55 + 0.45 * Math.sin(i * 2.3 + step * 1.57 + k)) * (1 - Math.abs(t - 0.5) * 0.6); at.push([x + w * 0.6, 101 - h], [x + (r - l) / n / 2, 101 - h * 0.3]) } at.push([r - (1 - m) * 9, 101], [r - (1 - m) * 9 - 8, 105]); q.poly(at, c) } })
    const tail = (at: Pt[], wide: number) => before(p, q => tube(q, at, wide, 2.5, (t, v, n) => { const l = -(v * n[1]) - v * n[0] * 0.3, k = Math.floor(t * 30) !== Math.floor(t * 30 + 0.25); return l * Math.sign(n[1] || 1) * Math.sign(n[1] || 1) > 0.45 ? hi : l < -0.55 ? rim : k ? lo : slate }))
    const ring = (_t: number, i: number): RGB => (i % 5 < 1 ? hex('#6e5f5c') : i % 5 === 3 ? lit(horn, 0.7) : horn)
    if (side) {
      const hx = cx + 16, hy = 33 + d
      wing([cx - 2, 48 + d], [cx - 5, 12 + w], [[cx - 27, 5 + w * 1.5], [cx - 46, 24 + w * 2], [cx - 36, 46 + w]], [cx - 12, 60], 0.7)
      flames(1, cx - 32, cx + 26, 26)
      arm([cx + 8, 50 + d], [cx + 29, 63 + d], [cx + 50, 52 + d - w], 1, 0.74, 0.9); arm([cx + 6, 62 + d], [cx + 24, 79 + d], [cx + 46, 78 + d + w], 1, 0.74, 0.85)
      tail([[cx, 72 + d], [cx - 2, 86], [cx + 12, 97], [cx - 6, 101], [cx - 26, 97], [cx - 40, 99], [cx - 52, 88 + w]], 17)
      before(p, q => { q.poly([[cx - 10, 47 + d], [cx - 2, 40 + d], [cx + 10, 42 + d], [cx + 14, 50 + d], [cx + 12, 60 + d], [cx + 8, 72 + d], [cx + 7, 80 + d], [cx - 8, 80 + d], [cx - 11, 62 + d]], (x, y) => { const u = (x - cx) / 12; return u < -0.55 ? hi : u > 0.75 ? rim : u > 0.3 ? lo : (Math.floor(x * 0.6 + y * 1.1) + 400) % 7 < 1 ? lit(slate, 0.78) : slate }); for (const v of [56, 61, 66]) q.line(cx + 4, v + d, cx + 11 - (v - 56) * 0.3, v - 2 + d, lo) })
      before(p, q => { limb(q, [[cx + 4, 46 + d], [hx - 4, hy + 2]], 14, flesh(cx + 9, 42 + d, 10, 10), 11); for (let i = 0; i < 5; i++) q.poly([[cx - 6 + i * 3.4, 46 - i * 2.4 + d], [cx - 2 + i * 3.4, 43 - i * 2.4 + d], [cx - 9 + i * 3, 38 - i * 2.4 + d]], lo) })
      before(p, q => rope(q, [[hx - 1, hy - 6], [hx, hy - 16], [hx + 5, hy - 27]], 6, 1.2, (t, i) => lit(ring(t, i), 0.8)))
      before(p, q => { q.poly([[hx - 7, hy - 3], [hx - 3, hy - 8], [hx + 4, hy - 7], [hx + 10, hy - 2], [hx + 15, hy + 2], [hx + 14, hy + 5], [hx + 6, hy + 5], [hx + 11, hy + 8], [hx + 8, hy + 15], [hx + 5, hy + 10], [hx + 1, hy + 9], [hx - 6, hy + 6]], flesh(hx + 2, hy + 1, 12, 11)); q.poly([[hx + 5, hy + 4], [hx + 14, hy + 4], [hx + 10, hy + 7]], hex('#ff8a2c')); q.rect(hx + 8, hy + 4, 1, 2, WHITE); q.rect(hx + 12, hy + 4, 1, 2, WHITE); q.line(hx + 1, hy - 5, hx + 9, hy - 2, lo, 2); q.rect(hx + 4, hy - 2, 4, 2, eye); q.rect(hx + 6, hy - 2, 1, 2, hex('#fff2b0')); q.poly([[hx - 5, hy], [hx - 1, hy + 4], [hx - 11, hy + 6]], lo); q.rect(hx + 13, hy + 2, 1, 1, INK) })
      before(p, q => rope(q, [[hx - 4, hy - 5], [hx - 7, hy - 15], [hx - 4, hy - 28]], 7, 1.2, ring))
      wing([cx - 7, 50 + d], [cx - 20, 17 + w], [[cx - 42, 12 + w * 2], [cx - 54, 38 + w * 2], [cx - 44, 62 + w]], [cx - 14, 72], 1)
      arm([cx + 1, 64 + d], [cx + 10, 82 + d], [cx + 27, 86 + d - w], 1, 1, 0.9); arm([cx - 1, 50 + d], [cx + 11, 66 + d], [cx + 30, 63 + d + w], 1); flames(3, cx - 24, cx + 16, 11); return
    }
    const hx = cx, hy = 33 + d
    const wings = () => { for (const u of [-1, 1]) wing([cx + u * 10, 48 + d], [cx + u * 27, 13 + w * 0.7], [[cx + u * 54, 8 + w * 1.5], [cx + u * (60 - Math.abs(w) * 0.5), 38 + w * 1.5], [cx + u * 50, 72 + w]], [cx + u * 12, 76], u * e > 0 ? 1.1 : 0.95) }
    const arms = (t = 1) => { for (const u of [-1, 1]) { arm([cx + u * 10, 62 + d], [cx + u * 24, 77 + d], [cx + u * 37, 76 + d - u * e * w * 0.6], u, t * 0.9, 0.95); arm([cx + u * 15, 48 + d], [cx + u * 30, 57 + d], [cx + u * 41, 44 + d + u * e * w * 0.6], u, t) } }
    const hide: Fill = (x, y) => { const u = (x + 0.5 - cx) / 19, v = (y - 42 - d) / 40, k = (Math.floor(Math.abs(x + 0.5 - cx) * 0.6 + y * 1.1) + 400) % 7 < 1; return u < -0.55 + v * 0.3 ? hi : u > 0.62 - v * 0.3 ? rim : u > 0.3 - v * 0.15 ? lo : k ? lit(slate, 0.78) : v < 0.12 ? lit(slate, 1.15) : slate }
    const trunk = () => before(p, q => { q.poly([[cx - 20, 46 + d], [cx - 8, 40 + d], [cx + 8, 40 + d], [cx + 20, 46 + d], [cx + 17, 56 + d], [cx + 11, 66 + d], [cx + 8, 82 + d], [cx - 8, 82 + d], [cx - 11, 66 + d], [cx - 17, 56 + d]], hide); if (!back) { q.rect(cx, 48 + d, 1, 26, lo); q.line(cx - 12, 56 + d, cx - 2, 58 + d, lo); q.line(cx + 12, 56 + d, cx + 2, 58 + d, lo); for (const v of [63, 68, 73]) { q.line(cx - 7, v + d, cx - 2, v + 1 + d, lo); q.line(cx + 7, v + d, cx + 3, v + 1 + d, lo) } } else for (let i = 0; i < 7; i++) q.poly([[cx - 3, 44 + i * 5 + d], [cx + 3, 44 + i * 5 + d], [cx, 50 + i * 5 + d]], i & 1 ? hi : lo) })
    const coil: Pt[] = [[cx, 76 + d], [X(-3), 88], [X(8), 98], [X(24), 98], [X(36), 92], [X(46 + w * 0.5), 97]]
    const horns = () => { for (const u of [-1, 1]) { before(p, q => rope(q, [[hx + u * 5, hy - 5], [hx + u * 9, hy - 15], [hx + u * 8, hy - 22], [hx + u * (u * e < 0 ? 12 : 5), hy - 29]], 7, 1.2, ring)); before(p, q => q.poly([[hx + u * 6, hy - 3], [hx + u * 7, hy + 4], [hx + u * 16, hy - 5]], lo)) } }
    flames(1, cx - 36, cx + 36, 30)
    if (back) { arms(); tail(coil, 17); trunk(); before(p, q => q.ellipse(hx, hy, 9, 10, flesh(hx, hy, 10, 11))); horns(); before(p, q => { for (const v of [-7, -2, 3, 8]) q.poly([[hx - 3, hy + v], [hx + 3, hy + v], [hx, hy + v + 6]], v & 1 ? hi : lo) }); wings(); flames(3, cx - 24, cx + 24, 12); return }
    wings(); tail(coil, 17); trunk(); arms(); horns()
    before(p, q => {
      q.poly([[hx - 8, hy - 5], [hx - 4, hy - 9], [hx + 4, hy - 9], [hx + 8, hy - 5], [hx + 8, hy + 2], [hx + 5, hy + 7], [hx + 5, hy + 12], [hx + 2, hy + 14], [hx, hy + 19], [hx - 2, hy + 14], [hx - 5, hy + 12], [hx - 5, hy + 7], [hx - 8, hy + 2]], flesh(hx, hy + 3, 10, 15))
      for (const u of [-1, 1]) { q.line(hx + u * 8, hy - 6, hx + u * 1.5, hy - 2, lo, 2); q.rect(u < 0 ? hx - 7 : hx + 3, hy - 1, 4, 3, INK); q.rect(u < 0 ? hx - 6 : hx + 3, hy - 1, 3, 2, eye); q.rect(u < 0 ? hx - 4 : hx + 3, hy - 1, 1, 2, hex('#fff2b0')); q.rect(hx + u * 2 - 0.5, hy + 5, 1, 1, INK) }
      q.rect(hx - 4, hy + 8, 8, 3 + (step % 2), hex('#ff8a2c')); q.rect(hx - 2, hy + 9, 4, 1, eye); for (const u of [-4, -1, 2]) q.rect(hx + u, hy + 8, 1, 2, WHITE); q.rect(hx + 3, hy + 8, 1, 2, WHITE)
    }); flames(3, cx - 24, cx + 24, 12)
  }, spark(p, view, step) { for (let i = 0; i < 12; i++) { const x = 64 + Math.sin(i * 4.1 + (view === 'back' ? 2 : 0)) * (18 + i * 3) + (step & 1), y = 98 - ((i * 17 + step * 7) % 64); p.rect(x, y, i % 3 ? 1 : 2, i % 3 ? 1 : 2, i % 2 ? hex('#ffd84a') : hex('#ff8a2c')) } } },

  /** The artificer of Esper at her work: long pale hair, a cream dress overgrown with black thorns of etherium, one arm bent over her head and the other all wire to the fingertips, and above her two worlds, one of iron and one of light, swinging on rings of white. */
  masterTransmuter: { w: 96, h: 100, body: 52, glow: 0.12, paint(p, view, step) {
    const s = legs(step), d = sink(step), w = [0, 1, 0, -1][step % 4], foot = 98, side = view === 'side', back = view === 'back', e = back ? -1 : 1, cx = side ? 42 : back ? 50 : 46, X = (u: number) => cx + e * u
    const skin = hex('#f0cdb8'), blond = hex('#f0e2a4'), cream = hex('#e3cf86'), wire = hex('#2c2830'), shine = hex('#8f8a96'), hy = 46 + d, hx = side ? cx + 2 : cx
    /** Wire that curls and bristles along a line. */
    const thorns = (q: Pixels, at: Pt[], wide: number, k = 0) => { const c = curve(at); rope(q, at, wide, wide * 0.7, (_t, i) => (i % 7 < 2 ? shine : wire)); c.forEach(([x, y], i) => { if (i % 9 !== 2 || i > c.length - 3) return; const n = c[i + 1], l = Math.hypot(n[0] - x, n[1] - y) || 1, u = (Math.floor(i / 9) + k) % 2 ? 1 : -1, a: Pt = [(n[0] - x) / l, (n[1] - y) / l]; q.line(x, y, x - a[1] * u * 4 + a[0] * 2, y + a[0] * u * 4 + a[1] * 2, wire, 1) }) }
    const dress = (l: number, r: number) => {
      for (const u of [1, -1]) { const g = side ? u * s * 6 : u * 5, up = u * s > 0 ? 2 : 0; before(p, q => q.rect(cx + g - 3, foot - 3 - up, side ? 8 : 6, 3, wire)) }
      before(p, q => { q.poly([[l, 74 + d], [r, 74 + d], [r + 4, 85], [r + 6 + w, foot - 4], [r + 1 + w, foot - 2], [cx + w, foot - 4], [l - 2 + w, foot - 2], [l - 7 + w, foot - 4], [l - 4, 85]], folds(cream, cx, 62, 5)) })
    }
    const hand = (x: number, y: number, u: number, v = -1) => before(p, q => { q.ellipse(x, y, 3, 3, round(skin, x, y, 3)); for (const k of [-2, 0, 2]) q.line(x + k, y + v, x + k + u * 1.5, y + v * 5, skin, 1) })
    const claws = (x: number, y: number, u: number) => before(p, q => { q.ellipse(x, y, 2.6, 2.6, wire); for (const [a, b] of [[-3, -6], [1, -8], [5, -6], [6, -2]]) { q.line(x, y, x + u * a, y + b, wire, 1); q.line(x + u, y, x + u * (a + 1), y + b + 1, shine, 1) } })
    const arm = (at: Pt[]) => before(p, q => limb(q, at, 7, round(skin, at[1][0], at[1][1] + 4, 9, 10), 5))
    if (side) {
      const far = (): void => { arm([[cx + 2, 62 + d], [cx + 18, 49 + d], [cx + 13, 32 - w]]); hand(cx + 13, 30 - w, 1); before(p, q => thorns(q, [[cx + 19, 45 + d], [cx + 13, 42 + d], [cx + 17, 38 + d]], 2)) }
      far(); dress(cx - 6, cx + 6)
      before(p, q => { q.poly([[cx - 6, 60 + d], [cx + 5, 60 + d], [cx + 8, 66 + d], [cx + 6, 76 + d], [cx - 6, 76 + d]], folds(cream, cx, 50, 5)); q.rect(cx, 55 + d, 5, 6, lit(skin, 0.85)) })
      before(p, q => { thorns(q, [[cx - 5, 62 + d], [cx + 4, 65 + d], [cx + 6, 71 + d], [cx - 2, 74 + d]], 2); thorns(q, [[cx - 6, 69 + d], [cx, 76 + d], [cx + 7, 77 + d], [cx + 7, 86 + d], [cx - 1, 90 + d]], 2, 1); q.ellipse(cx + 4, 81 + d, 3, 3, wire); q.rect(cx + 3, 80 + d, 2, 1, shine) })
      before(p, q => { q.poly([[hx - 2, hy - 8], [hx + 6, hy - 8], [hx + 8, hy - 2], [hx + 10, hy + 2], [hx + 8, hy + 3], [hx + 7, hy + 7], [hx + 4, hy + 9], [hx - 2, hy + 8]], x => (x < hx + 1 ? lit(skin, 0.84) : skin)); q.rect(hx + 5, hy - 1, 2, 3, hex('#5a3c30')); q.rect(hx + 5, hy - 1, 1, 1, WHITE); q.rect(hx + 4, hy - 3, 4, 1, hex('#b59a5c')); q.rect(hx + 6, hy + 5, 2, 1, hex('#d0705c')) })
      before(p, q => { q.poly([[hx + 7, hy - 7], [hx + 4, hy - 12], [hx - 3, hy - 13], [hx - 9, hy - 8], [hx - 11, hy + 4], [hx - 14 + w, hy + 20], [hx - 18 + w * 2, hy + 34], [hx - 12 + w * 2, hy + 31], [hx - 10 + w, hy + 37], [hx - 5, hy + 26], [hx - 3, hy + 10], [hx, hy + 1], [hx + 2, hy - 6]], (x, y) => ((Math.floor(x + (y - hy) * 0.18) + 200) % 4 < 1 ? lit(blond, 0.76) : x < hx - 8 ? lit(blond, 0.9) : lit(blond, 1.15))); q.line(hx - 9, hy - 3, hx - 17 + w, hy + 6, blond, 1); q.line(hx - 9, hy + 2, hx - 19 + w, hy + 14, blond, 1) })
      arm([[cx - 1, 63 + d], [cx + 6, 70 + d], [cx + 13, 69 + d]]); before(p, q => { thorns(q, [[cx + 2, 65 + d], [cx + 6, 73 + d], [cx + 12, 67 + d]], 2); thorns(q, [[cx + 9, 70 + d], [cx + 18, 68 + d], [cx + 24, 58 + d], [cx + 27, 50 + w]], 4, 1) }); claws(cx + 27, 48 + w, 1); return
    }
    const highArm = () => { arm([[X(9), 62 + d], [X(17), 44 + d], [X(7), 32 + d], [X(-7), 29 - w]]); before(p, q => { thorns(q, [[X(19), 48 + d], [X(13), 46 + d], [X(18), 41 + d]], 2); thorns(q, [[X(0), 34 + d], [X(-2), 29 + d], [X(-5), 33 + d]], 2, 1) }); hand(X(-9), 28 - w, -e) }
    const wireArm = () => { arm([[X(-9), 63 + d], [X(0), 69 + d], [X(12), 69 + d]]); before(p, q => { thorns(q, [[X(-3), 64 + d], [X(1), 73 + d], [X(7), 65 + d], [X(13), 71 + d]], 2); thorns(q, [[X(8), 69 + d], [X(20), 69 + d], [X(27), 59 + d], [X(30), 50 + w]], 4, 1) }); claws(X(30), 48 + w, e) }
    const bodice = () => before(p, q => { q.poly([[cx - 10, 61 + d], [cx - 4, 59 + d], [cx + 4, 59 + d], [cx + 10, 61 + d], [cx + 8, 69 + d], [cx + 8, 77 + d], [cx - 8, 77 + d], [cx - 8, 69 + d]], folds(cream, cx, 50, 5)) })
    const growth = () => { const q = new Pixels(p.w, p.h); thorns(q, [[X(-9), 62 + d], [X(-3), 66 + d], [X(5), 62 + d], [X(9), 67 + d]], 2); thorns(q, [[X(8), 69 + d], [X(0), 73 + d], [X(3), 79 + d], [X(9), 82 + d]], 2, 1); q.ellipse(X(9), 83 + d, 3.6, 3.6, wire); thorns(q, [[X(0), 92 + d], [X(0), 84 + d], [X(6), 78 + d], [X(14), 79 + d], [X(15), 87 + d], [X(10), 92 + d]], 2); q.rect(X(8), 81 + d, 2, 2, shine); q.rect(X(10), 84 + d, 1, 1, shine); for (let y = 0; y < p.h; y++) for (let x = 0; x < p.w; x++) if (q.solid(x, y)) { const k = (y * p.w + x) * 4; p.set(x, y, [q.data[k], q.data[k + 1], q.data[k + 2]]) } }
    const mane = (l: number) => (q: Pixels) => { q.poly([[hx - 9, hy - 7], [hx - 4, hy - 12], [hx + 4, hy - 12], [hx + 9, hy - 7], [hx + 10, hy + 6], [hx + 11, hy + 18], [hx + 8 + w, hy + l], [hx + 4 + w, hy + l - 5], [hx + w, hy + l + 2], [hx - 5 + w, hy + l - 4], [hx - 10 + w, hy + l + 1], [hx - 12, hy + 16], [hx - 10, hy + 4]], (x, y) => ((Math.floor(x - (x - hx) * Math.max(0, y - hy) * 0.006) + 200) % 4 < 1 ? lit(blond, 0.76) : x > hx + 5 ? lit(blond, 0.9) : lit(blond, 1.12))) }
    if (back) { wireArm(); highArm(); dress(cx - 8, cx + 8); bodice(); growth(); before(p, mane(27)); return }
    highArm(); before(p, mane(28)); before(p, q => { q.line(hx - 9, hy - 2, hx - 17 + w, hy + 5, blond, 1); q.line(hx - 9, hy + 3, hx - 20 + w, hy + 12, blond, 1) })
    dress(cx - 8, cx + 8); before(p, q => { q.rect(cx - 3, 54 + d, 6, 7, lit(skin, 0.84)) }); bodice(); growth(); wireArm()
    before(p, q => {
      q.poly([[hx - 7, hy - 8], [hx + 7, hy - 8], [hx + 8, hy - 1], [hx + 6, hy + 5], [hx + 2, hy + 9], [hx - 2, hy + 9], [hx - 6, hy + 5], [hx - 8, hy - 1]], x => (x > hx + 4 ? lit(skin, 0.86) : lit(skin, 1.06)))
      for (const l of [hx - 6, hx + 2]) { q.rect(l, hy - 3, 4, 1, hex('#b59a5c')); q.rect(l, hy - 1, 4, 3, WHITE); q.rect(l + 1, hy - 1, 2, 3, hex('#6a4636')); q.rect(l + 1, hy - 1, 1, 1, WHITE) } q.rect(hx, hy + 2, 1, 2, lit(skin, 0.78)); q.rect(hx - 1, hy + 5, 3, 1, hex('#d0705c'))
      // A fringe swept to one side, half over an eye.
      q.poly([[hx - 9, hy - 3], [hx - 8, hy - 11], [hx + 6, hy - 11], [hx + 9, hy - 5], [hx + 8, hy], [hx + 5, hy - 6], [hx + 1, hy - 7], [hx - 4, hy - 3], [hx - 7, hy + 4]], (x, y) => ((x + y + 200) % 4 < 1 ? lit(blond, 0.8) : lit(blond, 1.18)))
    })
  }, spark(p, view, step) {
    // The rings and the two little worlds on them.
    const e = view === 'back' ? -1 : 1, cx = view === 'side' ? 54 : 48, cy = 19, tilt = 0.36 * e, c = Math.cos(tilt), n = Math.sin(tilt), at = (a: number, rx: number, ry: number): Pt => [cx + Math.cos(a) * rx * c - Math.sin(a) * ry * n, cy + Math.cos(a) * rx * n + Math.sin(a) * ry * c]
    const k = view === 'side' ? 0.9 : 1, ring = (rx: number, ry: number, f: RGB, gap: number) => { for (let i = 0; i < 260; i++) { const a = (i / 260) * Math.PI * 2, [x, y] = at(a, rx * k, ry); if ((i + step * 11) % 65 >= gap && x >= 2 && x < 94 && y >= 1) p.set(x, y, f) } }
    ring(46, 10, hex('#8fb4c4'), 14); ring(43, 4, hex('#d8f0f4'), 0); ring(39, 7, hex('#ffffff'), 5)
    const spin = [0, 0.22, 0, -0.22][step % 4], dark = at(Math.PI + spin, 30 * k, 5), light = at(spin, 30 * k, 5)
    p.ellipse(dark[0], dark[1], 6, 6, hex('#a8dcea')); p.ellipse(dark[0], dark[1], 5, 5, hex('#1e1c26')); p.line(dark[0] - 3, dark[1] - 1, dark[0] + 2, dark[1] - 3, hex('#8f8a96')); p.line(dark[0] - 3, dark[1] + 2, dark[0] + 3, dark[1], hex('#4c4854'))
    p.ellipse(light[0], light[1], 6, 6, hex('#a8dcea')); p.ellipse(light[0], light[1], 5, 5, hex('#e8fbff')); for (const r of [2, 4]) for (let i = 0; i < 20; i++) { const a = (i / 20) * Math.PI * 2; if ((i + step * 2 + r) % 10 > 2) p.set(light[0] + Math.cos(a) * r, light[1] + Math.sin(a) * r, hex('#4f8ca4')) }
  } },
} satisfies Record<string, Beast>
