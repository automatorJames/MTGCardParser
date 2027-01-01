import { type Fill, hex, lit, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, INK, legs, sink, WHITE } from './tools.ts'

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
/** A smooth way through the points, in small steps. */
const curve = (at: Pt[], fine = 12): Pt[] => {
  const out: Pt[] = []
  for (let i = 0; i + 1 < at.length; i++) {
    const a = at[Math.max(0, i - 1)], b = at[i], c = at[i + 1], d = at[Math.min(at.length - 1, i + 2)]
    for (let k = 0; k < fine; k++) { const t = k / fine, f = (j: 0 | 1) => 0.5 * (2 * b[j] + (c[j] - a[j]) * t + (2 * a[j] - 5 * b[j] + 4 * c[j] - d[j]) * t * t + (3 * b[j] - a[j] - 3 * c[j] + d[j]) * t * t * t); out.push([f(0), f(1)]) }
  }
  out.push(at[at.length - 1])
  return out
}
/** Pointed tufts or spikes, each from a place along an edge and so far out of it. */
const tufts = (q: Pixels, at: Pt[], [dx, dy]: Pt, f: Fill, wide = 2.4) => at.forEach(([x, y]) => { const n = Math.hypot(dx, dy) || 1, u = (-dy / n) * wide, v = (dx / n) * wide; q.poly([[x - u, y - v], [x + u, y + v], [x + dx, y + dy]], f) })

// Arcum's things.
const TEAL = hex('#2f8ba6'), TEAL_LO = hex('#1f6079'), TEAL_HI = hex('#5cb4c6'), SABLE = hex('#2e2a2c'), SABLE_HI = hex('#575054'), TAN = hex('#c58f68'), TAN_LO = hex('#94603f'), GREY = hex('#aaa59c'), GREY_LO = hex('#787269'), HIDE = hex('#7c4b2a'), HIDE_LO = hex('#50301c'), COPPER = hex('#dc8a30'), COPPER_HI = hex('#ffd07a'), COPPER_LO = hex('#94501c'), VIAL = hex('#b4ecff')
/** Where the prongs of the fork end, for the sparks. */
const arcumFork = (view: string, step: number): Pt => view === 'side' ? [71 + legs(step), 60 - legs(step)] : view === 'front' ? [8, 62 - legs(step)] : [71, 62 - legs(step)]

// The viper's scales.
const SLATE = hex('#566a9e'), SLATE_HI = hex('#93aad6'), SLATE_LO = hex('#354272'), NIGHT = hex('#1f2646'), PALE = hex('#dff4ff'), LICK = hex('#9a8fe0'), ROCK = hex('#54474a'), ROCK_HI = hex('#7c6c6c'), ROCK_LO = hex('#33292e')
const coil = (q: Pixels, way: Pt[], r: number, end = r, dim = 1) => {
  const c = curve(way), w = (i: number) => r + ((end - r) * i) / c.length
  c.forEach(([x, y], i) => q.ellipse(x, y, w(i), w(i), lit(SLATE_LO, dim)))
  c.forEach(([x, y], i) => q.ellipse(x - 0.4, y - 0.9, Math.max(0.6, w(i) - 1.2), Math.max(0.6, w(i) - 1.2), lit(SLATE, dim)))
  if (r > 2) c.forEach(([x, y], i) => { if (i % 3 && w(i) > 1.6) q.ellipse(x - w(i) * 0.25, y - w(i) * 0.5, w(i) * 0.3, w(i) * 0.3, lit(SLATE_HI, dim)) })
}

// Haakon's iron and what is left of him.
const PLATE = hex('#747d8f'), PLATE_HI = hex('#bcc5d4'), PLATE_LO = hex('#434a5b'), JET = hex('#23222c'), ROT = hex('#b7a06a'), ROT_LO = hex('#7d6a45'), BONE = hex('#d8cda8'), RAG = hex('#9c3222'), RAG_LO = hex('#641e1a'), BRASS = hex('#9a7a3e'), COAL = hex('#ff9a2c')
const plate = (x: number, y: number, rx: number, ry: number): Fill => (a, b) => { const t = ((a - x) / rx) * 0.5 + ((b - y) / ry) * 0.8; return t < -0.45 ? PLATE_HI : t > 0.35 ? PLATE_LO : PLATE }
const mail: Fill = (x, y) => { const u = Math.round(x), v = Math.round(y); return (u + (v % 4 < 2 ? 0 : 2) + 80) % 4 < 2 ? (v % 2 ? PLATE_LO : PLATE) : v % 2 ? JET : PLATE_LO }

// The giant's furs and the log.
const PELT = hex('#3c3432'), PELT_HI = hex('#6b605a'), PELT_LO = hex('#241e20'), CHILL = hex('#c6a995'), CHILL_HI = hex('#e2d1c4'), CHILL_LO = hex('#917363'), VEST = hex('#674335'), VEST_LO = hex('#432c25'), TUSK = hex('#eadfbe'), TUSK_LO = hex('#b39c70'), LOG = hex('#5d4636'), LOG_LO = hex('#3b2b24'), HAIR = hex('#1d181c')
const pelt: Fill = (x, y) => { const u = Math.round(x), v = Math.round(y), a = u + Math.round(Math.sin(v * 0.9) * 1.5), k = (a * 7 + Math.floor(v / 3) * 5 + 700) % 11, n = Math.floor(Math.abs(Math.sin(u * 12.99 + v * 78.23) * 43758.5)) % 41; return n === 0 ? WHITE : k < 2 ? PELT_HI : k < 5 ? PELT_LO : PELT }
/** A tusk, curved, from a thick root to its point. */
const tusk = (q: Pixels, way: Pt[], r: number) => { const c = curve(way, 8); c.forEach(([x, y], i) => q.ellipse(x, y, Math.max(0.6, r * (1 - i / c.length)), Math.max(0.6, r * (1 - i / c.length)), TUSK_LO)); c.forEach(([x, y], i) => q.ellipse(x - 0.2, y - 0.7, Math.max(0.5, r * (1 - i / c.length) - 0.8), Math.max(0.5, r * (1 - i / c.length) - 0.8), TUSK)) }

// The yeti's long hair, the color of snow in shade.
const DRIFT = hex('#b3c3f0'), DRIFT_HI = hex('#e4ebff'), DRIFT_LO = hex('#8699da'), DRIFT_DK = hex('#6475bd'), LEATHER = hex('#70665c'), LEATHER_LO = hex('#3f3835'), HORN = hex('#575143'), HORN_HI = hex('#a0977c'), MAW = hex('#6a1a26'), GUM = hex('#c8505a')
/** Locks of hair that fall along a slant, lit from above. */
const locks = (cy: number, ry: number, slant: number, t = 1): Fill => (x, y) => {
  const u = Math.floor(x), v = Math.floor(y), a = Math.floor(u - v * slant + 400), row = Math.floor((v + Math.sin(a * 1.7) * 3 + 400) / 7), k = (a + row * 3) % 6, h = (v - cy) / ry + Math.sin(a * 0.9) * 0.16
  const c = k === 0 ? (h > 0.3 ? DRIFT_DK : DRIFT_LO) : h < -0.35 || (k === 2 && h < 0.35) ? DRIFT_HI : h > 0.62 ? DRIFT_LO : DRIFT
  return t === 1 ? c : lit(c, t)
}

/** Coldsnap. */
export const COLDSNAP = {
  /** An old artificer who looks at you over his spectacles as at a loose screw: a black fur hat, a long grey beard, a sea-blue coat down to a hem of black fur, straps and vials, a copper staff with a ring at its top in one hand and in the other, in a long leather glove, a copper fork on a hose that spits lightning. */
  arcumDagsson: { w: 80, h: 74, body: 52, paint(p, view, step) {
    const s = legs(step), d = sink(step), foot = 70, back = view === 'back', side = view === 'side', cx = side ? 35 : 40, y = 25 + d, e = back ? -1 : 1
    const coat = (wide: number): Fill => (a, b) => { const k = (a - cx) / wide, n = (Math.round(a + (b > y + 16 ? s : 0)) + 90) % 8; return k < -0.55 ? TEAL_HI : k > 0.5 || (b > y + 15 && n < 2) ? TEAL_LO : TEAL }
    const hem = (q: Pixels, l: number, r: number) => { for (let x = l; x <= r; x++) { const v = 62 + ((x + step) % 3 ? 0 : 1); q.rect(x, 59, 1, v - 58, (x + 60) % 4 ? SABLE : SABLE_HI); if ((x + step) % 4 === 0) q.rect(x, v, 1, 2, SABLE) } }
    const boot = (q: Pixels, x: number, lift: number, t: number) => { q.rect(x - 3, 57, 6, foot - 58 - lift, lit(HIDE, t)); q.rect(x - 3, 65 - lift, 6, 1, lit(HIDE_LO, t)); q.rect(x - 3, foot - 2 - lift, side ? 8 : 6, 3, lit(HIDE_LO, t)) }
    const staff = (q: Pixels, x: number, lift: number) => {
      q.rect(x - 1, 14, 3, foot - 13 - lift, a => (a < x ? COPPER_HI : a > x ? COPPER_LO : COPPER)); for (const v of [20, 42, 56]) q.rect(x - 2, v, 5, 2, COPPER_LO); q.rect(x - 2, 54, 5, 2, COPPER)
      q.ellipse(x + 0.5, 9, 4.5, 6, (a, b) => { const u = (a + 0.5 - x - 0.5) / 2.3, v = (b + 0.5 - 9) / 3.6; return u * u + v * v < 1 ? null : a < x ? COPPER_HI : COPPER })
      const k = side ? -1 : e; q.poly([[x + 0.5 + k * 2, 4], [x + 0.5 + k * 10, 7], [x + 0.5 + k * 3, 10]], hex('#f0662a')); q.rect(x + k * 4, 6, 2, 2, COPPER_HI)
    }
    /** The fork, from the hand so far out and down. */
    const fork = (q: Pixels, [x, v]: Pt, [tx, ty]: Pt) => {
      const n = Math.hypot(tx - x, ty - v), u = (tx - x) / n, w = (ty - v) / n, at = (k: number, o = 0): Pt => [x + u * k - w * o, v + w * k + u * o]
      bar(q, at(-5), at(n * 0.6), 3.4, COPPER); bar(q, at(1), at(n * 0.5), 5.4, COPPER); bar(q, at(1, u > 0 ? -1.5 : 1.5), at(n * 0.5, u > 0 ? -1.5 : 1.5), 1.4, COPPER_HI); bar(q, at(n * 0.5), at(n * 0.5 + 1.6), 7.5, COPPER_LO)
      bar(q, at(n * 0.62, -3), at(n * 0.62, 3), 2, COPPER); for (const o of [-3, 0, 3]) q.line(...at(n * 0.62, o), ...at(n * (o ? 0.95 : 1.05), o), o ? COPPER : COPPER_HI, 1)
      const g = at(3, u > 0 ? 3 : -3); q.ellipse(g[0], g[1], 1.8, 1.8, VIAL)
    }
    const glove = (q: Pixels, a: Pt, b: Pt) => { bar(q, a, b, 7.5, HIDE, 5); bar(q, a, [a[0] * 0.8 + b[0] * 0.2, a[1] * 0.8 + b[1] * 0.2], 8.6, HIDE_LO); q.line(a[0] - 1, a[1] + 2, b[0] - 1, b[1], lit(HIDE, 1.25)); q.ellipse(b[0], b[1], 3.3, 3, HIDE); q.rect(b[0] - 1, b[1], 3, 1, HIDE_LO) }
    const vials = (q: Pixels, x: number) => { q.rect(x - 1, y + 13, 11, 8, HIDE); q.rect(x - 1, y + 20, 11, 1, HIDE_LO); for (const u of [0, 3, 6]) { q.rect(x + u + 0.5, y + 12, 2, 2, COPPER); q.rect(x + u + 0.5, y + 14, 2, 5, VIAL); q.rect(x + u + 0.5, y + 17, 2, 2, hex('#5aa8dc')) } }
    const hat = (q: Pixels, x: number, h: number, rx: number) => q.poly([[x - rx, h + 1], [x - rx, h - 5], [x - rx + 2, h - 7], [x + rx - 2, h - 7], [x + rx, h - 5], [x + rx, h + 1]], (a, b) => ((Math.round(a) * 3 + Math.round(b) * 5 + 90) % 7 < 2 ? SABLE_HI : SABLE))
    const tip = arcumFork(view, step), hy = 16 + d

    if (side) {
      before(p, q => staff(q, 15, s < 0 ? 2 : 0))
      before(p, q => { limb(q, [[31, y + 3], [23, y + 8]], 8, TEAL_LO, 9); bar(q, [21, y + 7], [16, y + 3], 5, HIDE_LO); q.ellipse(15.5, y + 3, 3, 3, HIDE) })
      before(p, q => boot(q, cx - 1 - s * 5, s > 0 ? 2 : 0, 0.75)); before(p, q => boot(q, cx + s * 5, s < 0 ? 2 : 0, 1))
      before(p, q => { q.poly([[cx - 6, y], [cx + 4, y - 1], [cx + 8, y + 7], [cx + 7, y + 15], [cx + 12 + s, 62], [cx - 11 + s, 62], [cx - 7, y + 15], [cx - 8, y + 6]], coat(10)); hem(q, cx - 11 + s, cx + 11 + s) })
      p.rect(cx - 7, y + 14, 15, 3, HIDE); p.rect(cx - 7, y + 16, 15, 1, HIDE_LO); p.line(cx + 2, y + 1, cx - 6, y + 13, HIDE, 2); before(p, q => vials(q, cx - 8))
      before(p, q => { for (const [a, b] of curve([[cx - 2, y + 20], [cx + 3, y + 28], [cx + 11, y + 26], [cx + 15, y + 19]])) q.ellipse(a, b, 1, 1, SABLE) })
      const h: Pt = [cx + 17 + s, y + 18 - s]
      before(p, q => fork(q, h, tip))
      before(p, q => { limb(q, [[cx, y + 4], [cx + 6, y + 11]], 9, (a, b) => (b < y + 5 && a < cx + 3 ? TEAL_HI : TEAL), 10); q.line(cx, y + 9, cx + 6, y + 5, SABLE, 2); q.line(cx + 3, y + 12, cx + 9, y + 8, SABLE, 2) }); before(p, q => glove(q, [cx + 8, y + 12], h))
      before(p, q => { q.ellipse(cx + 2, hy + 1, 7, 7.5, (a, b) => (a < cx - 1 || b > hy + 6 ? TAN_LO : TAN)); q.poly([[cx + 8, hy - 1], [cx + 12, hy + 3], [cx + 8, hy + 4]], TAN); q.rect(cx - 2, hy, 3, 4, TAN_LO) })
      before(p, q => { q.poly([[cx - 2, hy + 3], [cx + 3, hy + 4], [cx + 10, hy + 4], [cx + 12, hy + 7], [cx + 11, hy + 13], [cx + 8 + s, hy + 18], [cx + 4, hy + 14], [cx - 1, hy + 9]], (a, b) => ((Math.round(a) + Math.floor(b / 5)) % 3 ? GREY : GREY_LO)); q.rect(cx + 7, hy + 7, 4, 1, GREY_LO) })
      p.ellipse(cx + 7.5, hy + 0.5, 2.6, 2.6, SABLE); p.ellipse(cx + 7.5, hy + 0.5, 1.7, 1.7, VIAL); p.rect(cx + 8, hy - 1, 2, 2, INK); p.line(cx, hy - 1, cx + 5, hy, SABLE); p.line(cx + 4, hy - 4, cx + 10, hy - 2, GREY_LO, 1)
      before(p, q => hat(q, cx + 2, hy - 4, 8)); return
    }
    const X = (u: number) => cx + u * e
    before(p, q => staff(q, Math.round(X(20)), s * e > 0 ? 2 : 0))
    before(p, q => boot(q, cx - 4, s > 0 ? 2 : 0, back ? 0.85 : 1)); before(p, q => boot(q, cx + 4, s < 0 ? 2 : 0, back ? 1 : 0.85))
    // The arm with the staff, held well out.
    before(p, q => { limb(q, [[X(8), y + 4], [X(15), y + 6]], 8, e > 0 ? TEAL_LO : TEAL, 9); q.poly([[X(12), y + 1], [X(19), y - 2], [X(20), y + 9], [X(15), y + 13]], e > 0 ? TEAL_LO : TEAL); q.ellipse(X(20) + 0.5, y + 1, 3.4, 3.2, HIDE); q.rect(X(20) - 1, y + 1, 3, 1, HIDE_LO) })
    before(p, q => { q.poly([[cx - 10, y + 2], [cx - 6, y - 1], [cx + 6, y - 1], [cx + 10, y + 2], [cx + 9, y + 15], [cx + 14 + s, 62], [cx - 14 + s, 62], [cx - 9, y + 15]], coat(13)); hem(q, cx - 14 + s, cx + 13 + s); if (!back) q.line(cx, y + 16, cx + s, 58, TEAL_LO, 1) })
    for (const u of [-1, 1]) { p.line(cx + u * 7 - 1, y, cx + u * (back ? -5 : 3) - 1, y + 13, HIDE, 2); p.line(cx + u * 7 + 1, y, cx + u * (back ? -5 : 3) + 1, y + 13, HIDE_LO) }
    p.rect(cx - 9, y + 13, 18, 3, HIDE); p.rect(cx - 9, y + 15, 18, 1, HIDE_LO); if (!back) p.rect(cx - 2, y + 13, 4, 3, COPPER)
    before(p, q => vials(q, back ? cx - 9 : cx + 1)); before(p, q => { q.rect(X(-4) - 2, y + 17, 5, 7, HIDE); q.rect(X(-4) - 2, y + 19, 5, 1, HIDE_LO) })
    const h: Pt = [X(-16), y + 18 - s]
    before(p, q => { for (const [a, b] of curve([[X(-9), y + 15], [X(-7), y + 26], [X(-13), y + 29], [h[0] - e, h[1] + 1]])) q.ellipse(a, b, 1, 1, SABLE) })
    before(p, q => fork(q, h, tip))
    before(p, q => { limb(q, [[X(-8), y + 4], [X(-13), y + 10]], 9, e > 0 ? TEAL_HI : TEAL_LO, 10); q.line(X(-15), y + 5, X(-8), y + 8, SABLE, 2); q.line(X(-17), y + 9, X(-10), y + 12, SABLE, 2) }); before(p, q => glove(q, [X(-14), y + 12], h))
    if (back) { before(p, q => { q.ellipse(cx, hy + 1, 7.5, 7.5, TAN_LO); q.rect(cx - 6, hy - 2, 12, 6, (a, b) => ((Math.round(a) + Math.round(b)) % 3 ? GREY_LO : GREY)); q.rect(cx - 5, hy + 7, 10, 3, TEAL_HI) }); before(p, q => hat(q, cx, hy - 2, 8.5)); return }
    before(p, q => { q.ellipse(cx, hy + 1, 8, 8, (a, b) => (a > cx + 4 || b < hy - 3 ? TAN_LO : TAN)); q.rect(cx - 9, hy, 2, 3, TAN); q.rect(cx + 7, hy, 2, 3, TAN_LO) })
    before(p, q => { q.poly([[cx - 8, hy + 3], [cx - 3, hy + 4], [cx + 3, hy + 4], [cx + 8, hy + 3], [cx + 6, hy + 11], [cx + 3 + s, hy + 17], [cx + s, hy + 20], [cx - 3, hy + 16], [cx - 6, hy + 11]], (a, b) => ((Math.round(a) + Math.floor(b / 5)) % 3 ? GREY : GREY_LO)); q.rect(cx - 3, hy + 7, 6, 1, INK); q.rect(cx - 5, hy + 5, 10, 2, lit(GREY, 1.2)) })
    p.rect(cx - 1, hy + 1, 2, 4, TAN); p.rect(cx + 1, hy + 2, 1, 3, TAN_LO)
    for (const u of [-4, 4]) { p.ellipse(cx + u, hy + 1, 3, 2.8, SABLE); p.ellipse(cx + u, hy + 1, 2, 1.9, VIAL); p.rect(cx + u - 2, hy - 1, 4, 1, TAN_LO); p.rect(cx + u - 1 + (step === 2 ? -1 : 0), hy, 2, 2, INK) }
    p.rect(cx - 1, hy, 2, 1, SABLE); for (const u of [-1, 1]) p.line(cx - 0.5 + u * 7, hy - 4, cx - 0.5 + u * 1, hy - 1, lit(GREY, 1.3), 2)
    before(p, q => hat(q, cx, hy - 4, 9))
  }, spark(p, view, step) {
    const [x, y] = arcumFork(view, step), e = view === 'front' ? -1 : 1, k = step % 2 ? 1 : -1
    p.line(x - 2, y - 2, x + k, y + 3, WHITE); p.line(x + e, y, x + e * 4, y - 3 * k, VIAL); p.line(x + e * 4, y - 3 * k, x + e * 3, y - 6 * k, WHITE); p.line(x - e * 3, y + 3, x - e * 6, y + 5 + k, VIAL); p.set(x + e * 5, y + 4, WHITE); p.set(x + e * 2, y - 7, VIAL)
  } },

  /** A great snake of blue slate wound about a broken spike of dark rock, just as it hangs in the cave, and hopping along on the point of it: snow on its coils, a crest of thorns, blind white eyes, and a long forked tongue out of an open mouth. */
  ohranViper: { w: 78, h: 82, body: 48, glow: 0.08, paint(p, view, step) {
    const s = legs(step), d = sink(step), side = view === 'side', back = view === 'back', m = side || back ? -1 : 1, c = 39, X = (u: number) => c + u * m, t = s * 2.2, w = [0, 1, 0, -1][step % 4]
    const arc = (y: number, rx: number, r: number, front: boolean, o = 0) => before(p, q => coil(q, front ? [[X(-rx + o), y - 1], [X(-rx * 0.6 + o), y + 4], [X(o), y + 5], [X(rx * 0.6 + o), y + 1], [X(rx + o), y - 6]] : [[X(-rx + o), y - 1], [X(-rx * 0.5 + o), y - 6], [X(rx * 0.5 + o), y - 10], [X(rx + o), y - 6]], r, r, front ? 1 : 0.72))
    // Behind the rock.
    arc(23 + d, 15, 5, false, -2 + t); arc(37 + d, 14, 5, false, t * 0.6); arc(51, 10, 4, false, 4); arc(58, 8, 3.8, false, 5)
    before(p, q => {
      q.poly([[X(-16 + t * 1.5), 8], [X(-11 + t * 1.5), 3], [X(-6 + t * 1.5), 6], [X(0 + t * 1.5), 2], [X(6 + t * 1.5), 5], [X(11 + t * 1.5), 3], [X(13), 26], [X(13), 46], [X(12), 60], [X(10), 79], [X(4), 64], [X(-3), 48], [X(-9), 30]], (a, b) => { const k = (a - c) * m + b * -0.18, n = (Math.round(a * 2 + b * 0.6) + 200) % 11; return n < 2 ? ROCK_LO : k < -9 ? ROCK_HI : k > 1 ? ROCK_LO : n === 5 ? ROCK_HI : ROCK })
      for (const [u, v, l] of [[-12, 4, 4], [-1, 3, 5], [8, 3, 5]]) q.rect(X(u + t * 1.5) - 2, v, l, 2, WHITE)
    })
    // The tail, out to one side and into a curl.
    before(p, q => coil(q, [[X(11), 58], [X(19), 60], [X(24 + w), 53], [X(21 + w), 43], [X(24 + w * 2), 34], [X(30 + w * 2), 33], [X(32 + w * 2), 38], [X(28 + w * 2), 40], [X(26 + w * 2), 37]], 3.8, 0.8))
    arc(57, 8, 3.8, true, 5); arc(50, 10, 4, true, 4)
    const snow = (at: Pt[]) => { for (const [u, v] of at) { p.rect(X(u) - 1, v, 3, 1, WHITE); p.set(X(u), v - 1, PALE) } }
    if (back) {
      // Its head is on the far side, and only the crest looks round the rock.
      before(p, q => coil(q, [[X(-13), 34 + d], [X(-20), 37 + d], [X(-22 - w), 43 + d], [X(-20 - w), 46 + d]], 5, 5))
      before(p, q => { const x = X(-20 - w), y = 48 + d; for (const u of [-7, 7]) tufts(q, [[x + u, y - 3]], [u * 0.7, -5], SLATE_HI, 2); q.poly([[x - 9, y], [x - 5, y - 6], [x + 5, y - 6], [x + 9, y], [x + 5, y + 6], [x + 3, y + 10], [x - 3, y + 10], [x - 5, y + 6]], (_, b) => (b < y - 3 ? SLATE_HI : b > y + 3 ? SLATE_LO : SLATE)); for (const v of [-4, 0, 4]) q.poly([[x - 1.5, y + v], [x + 0.5, y + v - 3], [x + 2.5, y + v]], v < 0 ? WHITE : SLATE_HI) })
      arc(37 + d, 14, 5, true, t * 0.6); arc(23 + d, 15, 5, true, -2 + t)
      snow([[-10, 22 + d], [1, 24 + d], [9, 20 + d], [-4, 38 + d], [8, 50], [20, 57]]); return
    }
    arc(23 + d, 15, 5, true, -2 + t); arc(37 + d, 14, 5.2, true, t * 0.6)
    if (side) {
      const x = 59 + w, y = 46 + d
      before(p, q => coil(q, [[52, 35 + d], [58, 31 + d], [62 + w, 35 + d], [59 + w, 41 + d]], 5.2, 5))
      before(p, q => {
        q.poly([[x - 3, y + 2], [x + 10, y + 2], [x + 8, y + 9], [x + 1, y + 9]], NIGHT); q.poly([[x - 7, y], [x - 2, y + 3], [x + 2, y + 7], [x + 8, y + 9 + d], [x + 7, y + 12 + d], [x - 1, y + 11], [x - 7, y + 6]], SLATE_LO)
        for (const [u, v] of [[-7, -1], [-5, -5], [0, -7]]) tufts(q, [[x + u, y + v]], [-6, -4], SLATE_HI, 2.4)
        q.poly([[x - 8, y + 2], [x - 7, y - 5], [x - 1, y - 8], [x + 6, y - 6], [x + 13, y - 1], [x + 14, y + 3], [x + 10, y + 5], [x + 3, y + 4], [x - 2, y + 5]], (_, b) => (b < y - 4 ? SLATE_HI : b > y + 2 ? SLATE_LO : SLATE)); q.line(x + 1, y - 4, x + 8, y - 2, NIGHT); q.rect(x + 2, y - 2, 5, 3, PALE); q.rect(x + 2, y - 3, 2, 1, PALE); q.rect(x + 12, y, 1, 1, NIGHT)
        q.poly([[x + 8, y + 4], [x + 11, y + 4], [x + 9, y + 10]], WHITE); q.poly([[x + 4, y + 4], [x + 6, y + 4], [x + 5, y + 7]], WHITE)
      })
      const l = step === 2 ? 2 : 0; for (const [a, b] of curve([[x + 4, y + 8], [x + 9, y + 9], [x + 11, y + 13 + l]], 8)) p.rect(a, b, 2, 1, LICK); p.line(x + 11, y + 13 + l, x + 13, y + 17 + l, LICK); p.line(x + 11, y + 13 + l, x + 9, y + 17 + l, LICK)
      snow([[-10, 22 + d], [1, 24 + d], [9, 20 + d], [4, 38 + d], [-2, 51], [20, 57]]); p.rect(x - 2, y - 7, 3, 1, WHITE); return
    }
    const x = 21 + w, y = 47 + d
    before(p, q => coil(q, [[24, 36 + d], [16, 34 + d], [10 + w, 38 + d], [15 + w, 45 + d]], 5.2, 5))
    before(p, q => {
      const g = d * 1.5
      for (const u of [-1, 1]) { tufts(q, [[x + u * 8, y - 4]], [u * 5, -5], SLATE_HI, 2.4); tufts(q, [[x + u * 4, y - 7]], [u * 3, -7], SLATE_HI, 2.4) }
      q.poly([[x - 7, y + 3], [x + 7, y + 3], [x + 6, y + 13 + g], [x + 3, y + 15 + g], [x - 3, y + 15 + g], [x - 6, y + 13 + g]], SLATE_LO); q.ellipse(x, y + 8 + g / 2, 5, 5 + g / 2, NIGHT)
      q.poly([[x - 11, y + 1], [x - 9, y - 6], [x - 4, y - 9], [x + 4, y - 9], [x + 9, y - 6], [x + 11, y + 1], [x + 6, y + 6], [x + 3, y + 7], [x - 3, y + 7], [x - 6, y + 6]], (a, b) => (b < y - 5 || (Math.abs(a - x) < 2 && b < y + 2) ? SLATE_HI : a > x + 6 || b > y + 4 ? SLATE_LO : SLATE))
      for (const u of [-1, 1]) { q.line(x - 0.5 + u * 9, y - 4, x - 0.5 + u * 3, y, NIGHT, 1); q.poly([[x + u * 9, y - 2], [x + u * 3, y + 1], [x + u * 4, y + 3], [x + u * 8, y + 2]], PALE); q.rect(x - 0.5 + u * 2, y + 4, 1, 1, NIGHT); q.poly([[x + u * 4 - 1.5, y + 6], [x + u * 4 + 1.5, y + 6], [x + u * 4, y + 12]], WHITE) }
    })
    const l = step === 2 ? 2 : 0; for (const [a, b] of curve([[x, y + 9], [x + 1, y + 14], [x + 4 + w, y + 19 + l]], 8)) p.rect(a, b, 2, 1, LICK); p.line(x + 4 + w, y + 19 + l, x + 2 + w, y + 24 + l, LICK); p.line(x + 5 + w, y + 19 + l, x + 9 + w, y + 23 + l, LICK)
    snow([[-10, 22 + d], [1, 24 + d], [9, 20 + d], [5, 38 + d], [10, 50], [20, 57]]); p.rect(x - 5, y - 8, 4, 1, WHITE)
  }, spark(p, view, step) {
    for (const [x, y] of [[8, 18], [66, 20], [64, 68], [16, 70]] as Pt[]) p.rect(x, y + step * 2, 1, 1, WHITE)
    if (view === 'back') return
    const w = [0, 1, 0, -1][step % 4], d = sink(step)
    if (view === 'side') p.rect(63 + w, 44 + d, 2, 2, WHITE); else for (const u of [-6, 5]) p.rect(21 + w + u, 47 + d, 2, 2, WHITE)
  } },

  /** The dead lord of the Stromgald knights: a pointed iron cap on a yellow skull of a face with embers for eyes, shoulder plates as wide as a door with skulls and black thorns on them, a breastplate of ribs, a belt with teeth, a skirt of mail, a saw of a sword, and a red rag of a banner behind him. */
  haakon: { w: 82, h: 80, body: 54, glow: 0.05, paint(p, view, step) {
    const s = legs(step), d = sink(step), side = view === 'side', back = view === 'back', e = back ? -1 : 1, foot = 77, cx = side ? 40 : 38, y = 25 + d, w = [0, 1, 0, -1][step % 4], X = (u: number) => cx + u * e
    const greave = (q: Pixels, x: number, lift: number, t: number, lean = 0) => { const f = foot - lift; bar(q, [x - lean, 52], [x, f - 2], 8, lit(PLATE_LO, t), 7); q.rect(x - 4, f - 4, side ? 11 : 8, 5, lit(PLATE, t)); q.rect(x - 4, f, side ? 11 : 8, 1, lit(JET, t)); q.rect(x - 4, f - 7, 8, 1, lit(BRASS, t)); const k = f - 13, z = x - lean * 0.4 + (side ? 1 : 0); tufts(q, [[z, k - 2]], [0, -6], lit(hex('#c4a258'), t), 1.8); tufts(q, [[z - 3, k]], [-4, -3], lit(BRASS, t), 1.8); tufts(q, [[z + 3, k]], [4, -3], lit(BRASS, t), 1.8); q.ellipse(z, k + 1, 5, 4.4, lit(BRASS, t)); q.ellipse(z - 0.5, k, 3, 2.4, lit(hex('#b5924a'), t)); q.rect(z - 4, k + 3, 8, 1, lit(HIDE_LO, t)) }
    const skirt = (q: Pixels, l: number, r: number) => { q.poly([[l + 2, y + 15], [r - 2, y + 15], [r + 1 + w, y + 28], [l - 1 + w, y + 28]], mail); for (let x = l - 1; x < r; x += 4) q.poly([[x + w, y + 28], [x + 4 + w, y + 28], [x + 2 + w, y + 31]], PLATE_LO) }
    const saw = (q: Pixels, [x, v]: Pt, [tx, ty]: Pt) => {
      const n = Math.hypot(tx - x, ty - v), u = (tx - x) / n, h = (ty - v) / n, at = (k: number, o: number): Pt => [x + u * k - h * o, v + h * k + u * o]
      bar(q, at(-6, 0), at(1, 0), 2.6, HIDE_LO); q.poly([at(3, -3), at(n - 3, -3), at(n, 2), at(n - 1, 3), at(3, 3)], PLATE_LO); q.poly([at(3, -3), at(n - 3, -3), at(n - 2, 0), at(3, -0.5)], PLATE_HI)
      for (let k = 5; k < n - 2; k += 3.4) q.poly([at(k - 1.7, 2.5), at(k + 1.7, 2.5), at(k + 1.4, 5.4)], PLATE_HI)
      bar(q, at(2.5, -6), at(2.5, 6), 2.6, PLATE); q.poly([at(1, -7), at(5, -7), at(3, -4)], PLATE); q.poly([at(1, 7), at(5, 7), at(3, 4)], PLATE)
    }
    const arm = (q: Pixels, a: Pt, b: Pt, c: Pt, t: number) => { limb(q, [a, b], 6, lit(ROT, t)); q.line(a[0] + 1, a[1] + 2, b[0] + 1, b[1], lit(ROT_LO, t)); const f = plate((b[0] + c[0]) / 2, (b[1] + c[1]) / 2, 5, 8); bar(q, [b[0], b[1] - 2], c, 10, f, 7); bar(q, [b[0], b[1] - 3], [b[0] * 0.85 + c[0] * 0.15, b[1] * 0.85 + c[1] * 0.15 - 1], 11, hex('#6a4a30')); bar(q, [b[0] * 0.4 + c[0] * 0.6, b[1] * 0.4 + c[1] * 0.6], [b[0] * 0.3 + c[0] * 0.7, b[1] * 0.3 + c[1] * 0.7], 9, PLATE_LO) }
    const claw = (q: Pixels, x: number, v: number, k: number) => { q.ellipse(x, v, 3.4, 3, PLATE_LO); for (const [u, l, n] of [[-3, 4, -2], [-1, 7, -1], [1.5, 7, 0], [4, 4, 2]]) { q.line(x + u * k, v + 1, x + (u + n * 0.5) * k, v + l, ROT, 2); q.set(x + (u + n * 0.5) * k, v + l + 1, INK) } }
    const shoulder = (q: Pixels, x: number, k: number) => {
      for (const [u, v, a, b] of [[7, -3, 7, -5], [3, -6, 3, -7], [-2, -6, -1, -6], [8, 1, 7, 0]]) tufts(q, [[x + u * k, y + 1 + v]], [a * k, b], JET, 2)
      q.poly([[x - 7 * k, y + 2], [x - 6 * k, y - 5], [x + 2 * k, y - 7], [x + 9 * k, y - 2], [x + 11 * k, y + 5], [x + 6 * k, y + 8], [x - 4 * k, y + 8]], plate(x, y, 10, 7)); q.line(x - 6 * k, y + 1, x + 9 * k, y + 3, PLATE_LO); q.line(x - 5 * k, y + 7, x + 6 * k, y + 7, JET)
    }
    const skull = (q: Pixels, x: number, v: number) => { q.ellipse(x, v, 3.2, 3, BRASS); q.ellipse(x - 0.4, v - 0.6, 2.4, 2.2, hex('#c9ad6c')); q.rect(x - 2, v, 1, 2, INK); q.rect(x + 1, v, 1, 2, INK); q.rect(x - 1, v + 2, 3, 2, hex('#c9ad6c')); q.set(x, v + 3, INK) }
    /** A ragged band of cloth on the wind, its end torn in two. */
    const banner = (q: Pixels, way: Pt[], wide: number) => { const c = curve(way), n = c.length; c.forEach(([a, b], i) => { for (let v = 0; v < wide + [0, 1, 1, 0, 2, 1, 0][Math.floor(i / 2) % 7]; v++) { if ((i > n * 0.74 && Math.abs(v - wide * 0.55) < (i / n - 0.74) * wide * 1.5) || (i % 23 === 11 && v > wide - 2)) continue; const f = v + Math.sin(i * 0.16) * 2; q.rect(Math.round(a), Math.round(b + v), 2, 1, v > wide * 0.72 || (f > wide * 0.3 && f < wide * 0.42) ? RAG_LO : RAG) } }) }
    const hy = 15 + d
    if (side) {
      before(p, q => banner(q, [[38, y + 10], [29, y + 9 + w], [21, y + 15 - w], [13, y + 12 + w], [4, y + 18 + w * 2]], 9))
      const o: Pt = [cx + 14 - s * 3, y + 19]
      before(p, q => saw(q, [o[0] + 1, o[1] + 2], [o[0] + 17, 70])); before(p, q => { arm(q, [cx + 3, y + 5], [cx + 11 - s * 2, y + 9], o, 0.75); q.ellipse(o[0] + 1, o[1] + 1, 3.6, 3.2, PLATE_LO) })
      before(p, q => greave(q, cx - s * 7, s > 0 ? 3 : 0, 0.72, -s * 5)); before(p, q => greave(q, cx - 1 + s * 7, s < 0 ? 3 : 0, 1, s * 5))
      before(p, q => skirt(q, cx - 9, cx + 8))
      before(p, q => { q.poly([[cx - 8, y - 2], [cx + 4, y - 3], [cx + 9, y + 3], [cx + 7, y + 16], [cx - 8, y + 16], [cx - 10, y + 6]], JET); for (let i = 0; i < 4; i++) { q.line(cx - 1, y + 3 + i * 3, cx + 7, y + 5 + i * 3, BONE); q.line(cx - 1, y + 4 + i * 3, cx + 6, y + 6 + i * 3, PLATE_LO) } q.rect(cx - 9, y + 14, 17, 4, a => ((Math.round(a) + 90) % 4 ? PLATE : JET)); q.rect(cx + 4, y + 13, 4, 6, PLATE_HI) })
      before(p, q => q.ellipse(cx + 1, y - 2, 9, 4.5, (a, b) => ((Math.round(a) + Math.round(b)) % 3 ? hex('#3f3129') : hex('#6a513c'))))
      before(p, q => {
        const x = cx + 3; q.ellipse(x, hy, 7, 8, (a, b) => (a < x - 2 || b > hy + 5 ? ROT_LO : ROT)); q.poly([[x + 6, hy], [x + 9, hy + 3], [x + 6, hy + 3]], ROT); q.poly([[x - 1, hy + 4], [x + 8, hy + 4], [x + 7, hy + 9], [x + 1, hy + 9]], BONE); for (let u = 0; u < 7; u += 2) q.rect(x + 1 + u, hy + 4, 1, 4, INK); q.rect(x + 1, hy + 6, 7, 1, INK); q.ellipse(x + 4.5, hy + 0.5, 2.4, 2.4, INK)
        q.poly([[x - 8, hy], [x - 7, hy - 6], [x - 2, hy - 10], [x + 1, hy - 13], [x + 3, hy - 10], [x + 8, hy - 5], [x + 9, hy - 2], [x - 2, hy - 2], [x - 3, hy + 5], [x - 7, hy + 5]], plate(x, hy - 5, 8, 7)); q.rect(x - 7, hy - 3, 16, 1, PLATE_LO)
      })
      const h: Pt = [cx - 3 + s * 6, y + 23 - Math.abs(s)]
      before(p, q => claw(q, h[0] + 1, h[1] + 2, 1)); before(p, q => arm(q, [cx - 2, y + 6], [cx - 5 + s * 2, y + 12], h, 1))
      before(p, q => shoulder(q, cx - 2, -1)); before(p, q => skull(q, cx - 1, y + 4)); return
    }
    if (!back) before(p, q => banner(q, [[cx + 4, y + 12], [cx + 14, y + 14 + w], [cx + 24, y + 9 - w], [cx + 32, y + 13 + w], [cx + 39, y + 8 + w * 2]], 9))
    before(p, q => greave(q, cx - 7, s > 0 ? 3 : 0, back ? 0.82 : 1)); before(p, q => greave(q, cx + 7, s < 0 ? 3 : 0, back ? 1 : 0.82))
    before(p, q => skirt(q, cx - 12, cx + 12))
    before(p, q => {
      q.poly([[cx - 12, y - 2], [cx + 12, y - 2], [cx + 10, y + 16], [cx - 10, y + 16]], JET)
      if (back) { for (let i = 0; i < 5; i++) { q.rect(cx - 2, y + i * 3, 4, 2, BONE); for (const u of [-1, 1]) q.line(cx + u * 4 - 0.5, y + 1 + i * 3, cx + u * 9 - 0.5, y + i * 3, PLATE_LO) } }
      else { for (let i = 0; i < 4; i++) for (const u of [-1, 1]) { q.line(cx - 0.5 + u * 4, y + 2 + i * 3, cx - 0.5 + u * 9, y + i * 3, BONE); q.line(cx - 0.5 + u * 4, y + 3 + i * 3, cx - 0.5 + u * 9, y + 1 + i * 3, PLATE_LO) } q.rect(cx - 3, y - 1, 6, 16, a => (a < cx - 1 ? PLATE_HI : a > cx ? PLATE_LO : PLATE)); for (const v of [3, 7, 11]) q.rect(cx - 1, y + v, 2, 1, JET) }
      q.rect(cx - 11, y + 14, 22, 4, a => ((Math.round(a) + 90) % 4 ? PLATE : JET))
    })
    if (!back) before(p, q => { q.ellipse(cx, y + 16, 5.5, 4, PLATE_HI); q.rect(cx - 4, y + 15, 8, 3, INK); for (const u of [-4, -1, 2]) q.poly([[cx + u, y + 15], [cx + u + 3, y + 15], [cx + u + 1.5, y + 18]], WHITE) })
    if (back) before(p, q => { for (let i = 0; i < 18; i++) { const x = cx - 9 + i; q.rect(x + (i > 9 ? w : 0), y + 15, 1, 15 + [0, 2, 5, 3, 1, 4, 6, 2, 0][(i + 0) % 9] + (i % 2 ? w : 0), i % 5 < 2 ? RAG_LO : RAG) } })
    const o: Pt = [X(22), y + 23 - s], h: Pt = [X(-24), y + 23 + s]
    before(p, q => saw(q, [o[0], o[1] + 2], [X(29), 75])); before(p, q => { arm(q, [X(15), y + 6], [X(19), y + 13], o, back ? 1 : 0.85); q.ellipse(o[0], o[1] + 2, 3.8, 3.2, PLATE_LO); q.rect(o[0] - 2, o[1] + 2, 4, 1, JET) })
    before(p, q => claw(q, h[0], h[1] + 2, e)); before(p, q => arm(q, [X(-15), y + 6], [X(-20), y + 13], h, back ? 0.85 : 1))
    before(p, q => q.ellipse(cx, y, 12, 4, (a, b) => ((Math.round(a) + Math.round(b)) % 3 ? hex('#3f3129') : hex('#6a513c'))))
    for (const u of [-1, 1]) { before(p, q => shoulder(q, cx + u * 16, u)); if (!back) before(p, q => skull(q, cx + u * 13, y + 5)) }
    before(p, q => {
      const x = cx; q.ellipse(x, hy, 7.5, 7.5, (a, b) => (a > x + 4 || b > hy + 5 ? ROT_LO : ROT))
      if (!back) { q.poly([[x - 5, hy + 4], [x + 5, hy + 4], [x + 4, hy + 10], [x - 4, hy + 10]], BONE); for (const u of [-4, -2, 0, 2]) q.rect(x + u, hy + 5, 1, 4, INK); q.rect(x - 4, hy + 7, 8, 1, INK); for (const u of [-3.5, 3.5]) q.ellipse(x + u, hy + 0.5, 2.8, 2.7, INK); q.rect(x - 1, hy + 2, 2, 2, ROT_LO) }
      q.poly([[x - 9, hy - 1], [x - 8, hy - 6], [x - 4, hy - 10], [x, hy - 13], [x + 4, hy - 10], [x + 8, hy - 6], [x + 9, hy - 1]], plate(x, hy - 5, 9, 7)); if (back) { q.rect(x - 8, hy - 1, 16, 6, plate(x, hy - 5, 9, 9)); q.rect(x - 8, hy + 4, 16, 1, JET) } else q.rect(x - 2, hy - 1, 4, 2, PLATE)
      q.rect(x - 9, hy - 2, 18, 1, PLATE_LO); q.rect(x - 0.5, hy - 11, 1, 9, PLATE_LO)
    })
  }, spark(p, view, step) {
    if (view === 'back') return
    const y = 15 + sink(step)
    for (const x of view === 'side' ? [47] : [34, 41]) { p.rect(x, y, 2, 2, COAL); if (step !== 2) p.set(x, y, hex('#ffe08a')) }
  } },

  /** A giant in black furs who was sitting quietly in the snow until the little men came: black hair on end, a sour pale face and smoking breath, a necklace and a cuff of bones, half a tree with tusks for a club, and one of the little men, bald and cross, tucked under his arm. */
  jotunGrunt: { w: 92, h: 86, body: 42, paint(p, view, step) {
    const s = legs(step), d = sink(step), side = view === 'side', back = view === 'back', e = back ? -1 : 1, foot = 82, cx = side ? 42 : 46, y = 38 + d, X = (u: number) => cx + u * e
    const leg = (q: Pixels, x: number, lift: number, t: number, lean = 0) => { const f = foot - lift; bar(q, [x - lean, 60], [x, f - 6], 12, lit(CHILL, t), 10); q.ellipse(x - lean * 0.5 - 1, f - 16, 3.5, 3, lit(CHILL_HI, t)); q.rect(x - 6, f - 11, 12, 11, lit(VEST_LO, t)); for (let v = 0; v < 3; v++) q.line(x - 6, f - 9 + v * 3, x + 5, f - 10 + v * 3, lit(VEST, t * 1.1)); q.rect(x - 6, f - 1, side ? 15 : 12, 2, lit(PELT_LO, t)); q.rect(x - 6, f - 4, side ? 14 : 12, 4, lit(VEST_LO, t)); for (let u = -6; u < 6; u += 3) q.poly([[x + u, f - 12], [x + u + 3, f - 12], [x + u + 1, f - 9]], lit(PELT, t)) }
    const kilt = (q: Pixels, l: number, r: number) => { q.poly([[l + 2, y + 16], [r - 2, y + 16], [r + 1, y + 28], [l - 1, y + 28]], (a, b) => ((Math.round(a + b * 0.2) + 90) % 6 < 2 ? VEST_LO : VEST)); for (let x = l - 1, i = 0; x < r; x += 5, i++) q.poly([[x, y + 27], [x + 5.5, y + 27], [x + 2 + s * 0.7, y + 33 - (i % 2) * 2]], i % 2 ? VEST_LO : VEST) }
    /** Half a tree from the hand to its sawn end, and a tusk to either side of that. */
    const club = (q: Pixels, a: Pt, b: Pt, t1: Pt[], t2: Pt[]) => { tusk(q, t1, 3.2); tusk(q, t2, 3.2); bar(q, a, b, 7, LOG, 12); const n = Math.hypot(b[0] - a[0], b[1] - a[1]), u = (b[0] - a[0]) / n, v = (b[1] - a[1]) / n; for (const o of [-3, 0, 3]) q.line(a[0] - v * o * 0.6, a[1] + u * o * 0.6, b[0] - v * o * 1.3, b[1] + u * o * 1.3, o < 0 ? hex('#8a6d54') : LOG_LO); q.ellipse(b[0], b[1], 6.4, 6, LOG_LO); q.ellipse(b[0], b[1], 5, 4.6, hex('#b08c62')); q.ellipse(b[0], b[1], 3.2, 2.9, hex('#85633f')); q.ellipse(b[0], b[1], 2, 1.8, hex('#b08c62')); q.rect(b[0], b[1], 1, 1, LOG_LO) }
    const cuff = (q: Pixels, [ax, ay]: Pt, [bx, by]: Pt) => { const n = Math.hypot(bx - ax, by - ay), u = -(by - ay) / n, v = (bx - ax) / n; bar(q, [ax, ay], [bx, by], 11, VEST_LO); for (const o of [-4, -1.4, 1.2, 3.8]) bar(q, [ax + u * o, ay + v * o], [bx + u * o, by + v * o], 1.5, TUSK) }
    const shag = (q: Pixels, x: number, v: number, rx: number, ry: number) => { for (let i = 0; i < 16; i++) { const a = (i / 16) * 6.283, o: Pt = [Math.cos(a), Math.sin(a)]; tufts(q, [[x + o[0] * (rx - 2), v + o[1] * (ry - 2)]], [o[0] * 4.6, o[1] * 4.4 + 1], i % 3 ? PELT : PELT_LO, 2.6) } q.ellipse(x, v, rx, ry, pelt) }
    const fist = (q: Pixels, x: number, v: number) => { q.ellipse(x, v, 5, 4.6, CHILL); for (const u of [-3, 0, 3]) q.line(x + u, v, x + u, v + 3, CHILL_LO); q.rect(x - 4, v - 3, 6, 1, CHILL_HI) }
    const hx = side ? cx + 9 : cx, hy = 23 + d
    const mane = (q: Pixels, a0: number, a1: number, n: number, rx: number, ry: number) => { for (let i = 0; i <= n; i++) { const a = a0 + ((a1 - a0) * i) / n, l = 6 + ((i * 5) % 3) * 1.6, o: Pt = [Math.cos(a), Math.sin(a)]; tufts(q, [[hx + o[0] * (rx - 2), hy - 2 + o[1] * (ry - 2)]], [o[0] * l, o[1] * l + (step % 2 ? 0.8 : 0)], HAIR, 3) } }

    if (side) {
      // The little man's legs behind, and his head before.
      before(p, q => { for (const u of [0, 1]) { const k = u ? s : -s; limb(q, [[28, y + 16 + u * 2], [18, y + 17 + u * 2 + k * 2], [12, y + 20 + k * 4]], 4.6, u ? CHILL : CHILL_LO, 4); q.rect(9, y + 18 + k * 4, 5, 5, VEST_LO) } })
      before(p, q => { q.ellipse(cx + 18, y + 15, 6, 5, pelt); q.ellipse(cx + 25, y + 14 - d, 5.5, 5.5, ball(CHILL_HI, cx + 25, y + 14, 6, 6)); q.rect(cx + 27, y + 13 - d, 2, 2, INK); q.line(cx + 25, y + 10 - d, cx + 29, y + 12 - d, CHILL_LO); q.rect(cx + 27, y + 17 - d, 3, 1, INK); q.rect(cx + 30, y + 14 - d, 2, 2, CHILL); limb(q, [[cx + 19, y + 18], [cx + 23 + s, y + 24], [cx + 27 + s * 2, y + 22 + s]], 3.4, CHILL) })
      before(p, q => tusk(q, [[cx - 12, y - 4], [cx - 20, y - 11], [cx - 21, y - 22], [cx - 17, y - 29]], 3.8))
      before(p, q => leg(q, cx - 1 - s * 8, s > 0 ? 3 : 0, 0.74, -s * 6)); before(p, q => leg(q, cx - 1 + s * 8, s < 0 ? 3 : 0, 1, s * 6))
      before(p, q => kilt(q, cx - 15, cx + 14))
      before(p, q => { q.poly([[cx - 14, y - 6], [cx + 8, y - 8], [cx + 15, y + 3], [cx + 13, y + 18], [cx - 14, y + 18], [cx - 17, y + 6]], (a, b) => (a < cx - 9 || b > y + 14 ? VEST_LO : VEST)); q.rect(cx - 15, y + 15, 29, 3, PELT_LO) })
      before(p, q => { shag(q, cx - 3, y - 4, 16, 9) })
      before(p, q => { q.poly([[hx - 7, hy + 2], [hx - 6, hy - 9], [hx + 7, hy - 9], [hx + 9, hy - 3], [hx + 13, hy + 2], [hx + 12, hy + 4], [hx + 9, hy + 5], [hx + 10, hy + 9], [hx + 8, hy + 13], [hx + 1, hy + 13], [hx - 5, hy + 9]], (a, b) => (b < hy - 4 ? CHILL_HI : a < hx - 1 || b > hy + 10 ? CHILL_LO : CHILL)); q.poly([[hx + 4, hy - 5], [hx + 11, hy - 3], [hx + 10, hy - 1], [hx + 4, hy - 2]], HAIR); q.rect(hx + 7, hy - 1, 2, 2, WHITE); q.rect(hx + 8, hy - 1, 1, 2, INK); q.line(hx + 4, hy + 3, hx + 6, hy + 8, CHILL_LO); q.rect(hx + 6, hy + 7, 4, 3, hex('#3c1a1e')); q.rect(hx + 8, hy + 7, 1, 1, WHITE) })
      before(p, q => { mane(q, 2.5, 5.2, 7, 9, 10); q.poly([[hx - 9, hy + 5], [hx - 9, hy - 8], [hx - 2, hy - 13], [hx + 6, hy - 11], [hx + 8, hy - 7], [hx + 3, hy - 7], [hx + 1, hy - 2], [hx - 2, hy], [hx - 3, hy + 6]], HAIR) }); before(p, q => q.poly([[hx - 3, hy], [hx - 7, hy - 5], [hx, hy - 1], [hx, hy + 4], [hx - 2, hy + 4]], CHILL))
      const h: Pt = [cx + 10 + s * 3, y + 23 - Math.abs(s)], b: Pt = [cx + 30 + s * 2, 76 - Math.abs(s) * 2]
      before(p, q => club(q, [h[0] - 7, h[1] - 5], b, [[b[0] - 2, b[1]], [b[0] - 9, b[1] + 3], [b[0] - 16, b[1] + 2]], [[b[0] + 2, b[1]], [b[0] + 9, b[1] + 2], [b[0] + 16, b[1] - 4]]))
      before(p, q => limb(q, [[cx - 3, y + 2], [cx - 5 + s, y + 12], h], 11, (a, v) => (a < cx - 6 ? CHILL_LO : v < y + 8 ? CHILL_HI : CHILL), 8)); before(p, q => cuff(q, [cx - 2 + s * 1.4, y + 14], [h[0] - 4, h[1] - 2])); before(p, q => fist(q, h[0], h[1])); before(p, q => shag(q, cx - 4, y - 1, 9, 7)); return
    }
    before(p, q => tusk(q, [[X(13), y - 6], [X(20), y - 12], [X(22), y - 22], [X(26), y - 31]], 3.8))
    before(p, q => leg(q, cx - 9, s > 0 ? 4 : 0, back ? 0.85 : 1)); before(p, q => leg(q, cx + 9, s < 0 ? 4 : 0, back ? 1 : 0.85))
    before(p, q => kilt(q, cx - 17, cx + 17))
    before(p, q => { q.poly([[cx - 16, y - 6], [cx + 16, y - 6], [cx + 18, y + 6], [cx + 16, y + 18], [cx - 16, y + 18], [cx - 18, y + 6]], (a, b) => (a > cx + 10 || b > y + 15 ? VEST_LO : VEST)); if (!back) for (let v = 0; v < 3; v++) for (const u of [-7, 1]) q.rect(cx + u, y + 2 + v * 5, 6, 4, hex('#7c5240')); q.rect(cx - 17, y + 15, 34, 3, PELT_LO); q.rect(cx - 3, y + 14, 6, 5, back ? PELT_LO : TUSK_LO) })
    // The little man: from the front his face, from behind his boots.
    if (back) before(p, q => { for (const u of [-3, 3]) { const k = u * s > 0 ? 3 : -1; limb(q, [[X(24) + u, y + 15], [X(25) + u, y + 21 + k]], 5, CHILL_LO); q.rect(X(25) + u - 3, y + 21 + k, 6, 6, VEST_LO); q.rect(X(25) + u - 3, y + 26 + k, 6, 1, PELT_LO) } q.ellipse(X(24), y + 13, 6, 5, pelt) })
    else before(p, q => { const x = X(26), v = y + 17; q.ellipse(x, v - 4, 7, 6, pelt); for (const u of [-1, 1]) limb(q, [[x + u * 5, v + 1], [x + u * 7, v + 8 + s * u], [x + u * 3 + s, v + 12 + s * u]], 3.6, CHILL_LO) })
    const h: Pt = [X(-21), y + 21 + s], b: Pt = [X(-3), 76 + (s < 0 ? -2 : 0)]
    const arm1 = () => { before(p, q => limb(q, [[X(-17), y + 2], [X(-23), y + 11], h], 12, (_, v) => (v < y + 9 ? CHILL_HI : back ? CHILL_LO : CHILL), 9)); before(p, q => cuff(q, [X(-23), y + 9], [X(-22), y + 17 + s])); before(p, q => fist(q, h[0], h[1])) }
    const arm2 = () => before(p, q => { limb(q, [[X(17), y + 2], [X(30), y + 9], [X(31), y + 16]], 11, (_, v) => (v > y + 11 ? CHILL_LO : v < y + 5 ? CHILL_HI : CHILL), 9); if (!back) { limb(q, [[X(31), y + 16], [X(20), y + 20]], 9, CHILL_LO, 8); fist(q, X(18), y + 20) } })
    if (back) { const c: Pt = [X(-28), 75]; before(p, q => club(q, [h[0] + 2, h[1] - 7], c, [[c[0] - 2, c[1]], [c[0] - 6, c[1] + 2], [c[0] - 12, c[1] - 1]], [[c[0] + 3, c[1]], [c[0] + 8, c[1] + 2], [c[0] + 13, c[1] - 1]])); arm1(); arm2() }
    else {
      const c: Pt = [b[0], b[1]]; before(p, q => club(q, [h[0] - 7, h[1] - 6], c, [[c[0] - 3, c[1]], [c[0] - 11, c[1] + 3], [c[0] - 21, c[1] + 1]], [[c[0] + 3, c[1]], [c[0] + 11, c[1] + 2], [c[0] + 20, c[1] - 2]])); arm1(); arm2()
      const x = X(26), v = y + 13 - d; before(p, q => { q.ellipse(x, v, 6.4, 6.6, ball(CHILL_HI, x, v, 7, 7)); for (const u of [-1, 1]) { q.line(x - 0.5 + u * 5, v - 3, x - 0.5 + u * 1, v - 1, INK); q.rect(x - 0.5 + u * 3, v, 1, 2, INK) } q.ellipse(x, v + 4, 2, step % 2 ? 2 : 1, MAW) })
    }
    if (back) before(p, q => shag(q, cx, y - 1, 21, 11)); else { before(p, q => shag(q, cx - 16, y - 2, 11, 9)); before(p, q => shag(q, cx + 16, y - 2, 11, 9)); before(p, q => { q.poly([[cx - 10, y - 5], [cx + 10, y - 5], [cx + 6, y + 2], [cx, y + 4], [cx - 6, y + 2]], CHILL_LO); for (let i = -4; i <= 4; i++) { const t = y - 1 + (4 - Math.abs(i)) * 0.9; q.rect(cx + i * 2.6 - 1, t, 2, 7 - Math.abs(i) * 0.5, i % 2 ? TUSK_LO : TUSK) } }) }
    if (back) { before(p, q => { mane(q, 2.6, 6.8, 12, 11, 12); q.ellipse(hx, hy - 1, 11, 12, (a, v) => ((Math.round(a) + Math.floor(v / 4)) % 5 ? HAIR : PELT)); tufts(q, [[hx - 7, hy + 8], [hx, hy + 9], [hx + 7, hy + 8]], [0, 6], HAIR, 3) }); return }
    before(p, q => { mane(q, 2.9, 6.5, 11, 11, 12); q.ellipse(hx, hy - 3, 11, 11, HAIR); for (const u of [-1, 1]) q.poly([[hx + u * 8, hy], [hx + u * 14, hy - 5], [hx + u * 13, hy + 3], [hx + u * 8, hy + 6]], u > 0 ? CHILL_LO : CHILL) })
    before(p, q => {
      q.poly([[hx - 9, hy - 5], [hx - 5, hy - 10], [hx + 5, hy - 10], [hx + 9, hy - 5], [hx + 9, hy + 5], [hx + 6, hy + 12], [hx + 3, hy + 14], [hx - 3, hy + 14], [hx - 6, hy + 12], [hx - 9, hy + 5]], (a, v) => (v < hy - 4 ? CHILL_HI : a > hx + 5 || v > hy + 11 ? CHILL_LO : CHILL))
      tufts(q, [[hx - 5, hy - 9], [hx, hy - 10], [hx + 5, hy - 9]], [1, 5], HAIR, 2.4)
      for (const u of [-1, 1]) { const x = hx - 0.5; q.rect(x + u * 4 - 1.5, hy - 1, 4, 3, CHILL_LO); q.rect(x + u * 4 - 1, hy, 3, 2, WHITE); q.rect(x + u * 4 - (u > 0 ? 1 : -1), hy, 1, 2, INK); q.line(x + u * 8, hy - 4, x + u * 2, hy - 1, HAIR, 1); q.line(x + u * 8, hy - 3, x + u * 2, hy, HAIR, 1); q.line(x + u * 7, hy + 4, x + u * 5, hy + 8, CHILL_LO) }
      q.poly([[hx - 1.5, hy], [hx + 1.5, hy], [hx + 3, hy + 6], [hx - 3, hy + 6]], CHILL_HI); q.rect(hx - 2, hy + 6, 4, 1, CHILL_LO); q.rect(hx - 4, hy + 8, 8, 3 + d, hex('#3c1a1e')); q.rect(hx - 3, hy + 8, 2, 1, WHITE); q.rect(hx + 1, hy + 8, 2, 1, WHITE); q.rect(hx - 4, hy + 7, 8, 1, CHILL_LO)
    })
  }, spark(p, view, step) {
    // His breath in the cold.
    if (view !== 'side' || step === 0) return
    const [x, y]: Pt = [64, 32]
    for (const [u, v, r] of [[0, 0, 2], [3, -2, 3], [8, -4, 2]].slice(0, step)) p.rect(x + u + step, y + v, r, r, hex('#e8eef4'))
  } },

  /** A storm of long hair, pale blue like snow in shade, leaning into its stride with no neck at all: a dark bare face set low in front with a roar in it, and arms to the ground that end in great black sickles. */
  stalkingYeti: { w: 88, h: 70, body: 40, paint(p, view, step) {
    const s = legs(step), d = sink(step), side = view === 'side', back = view === 'back', foot = 66, g = d * 2
    /** A hand of leather, and three sickles that curl on round from it. */
    const sickles = (q: Pixels, [x, y]: Pt, k: number, t = 1) => {
      q.ellipse(x, y, 5, 4.6, lit(LEATHER, t)); q.ellipse(x - 1, y - 1, 3, 2.4, lit(hex('#8d8272'), t))
      const hook = (way: Pt[], r: number) => { const c = curve(way.map(([u, v]): Pt => [x + u * k, y + v]), 9); c.forEach(([a, b], i) => { const w = Math.max(0.7, r * (1 - (i / c.length) ** 1.6)); q.ellipse(a, b, w, w, lit(HORN, t)) }); c.forEach(([a, b], i) => { if (i < c.length * 0.75) q.rect(a - 0.5, b - r * 0.5, 1, 1, lit(HORN_HI, t)) }) }
      hook([[-2, 0], [-10, 0], [-13, 6], [-9, 13]], 3.6); before(q, z => { const o = new Pixels(z.w, z.h); o.data.set(q.data); hook([[4, 1], [7, 4], [6, 8], [3, 10]], 2.1); hook([[1, 3], [3, 6], [2, 10], [-1, 12]], 2.1); hook([[-3, 3], [-2, 6], [-3, 9], [-5, 10]], 1.9); for (let b = 0; b < z.h; b++) for (let a = 0; a < z.w; a++) { const m = (b * z.w + a) * 4; if (q.data[m] !== o.data[m] || q.data[m + 3] !== o.data[m + 3]) z.data.set(q.data.subarray(m, m + 4), m) } })
    }
    const hairy = (q: Pixels, at: Pt[], wide: number, end: number, slant: number, t = 1) => { const a = at[0], b = at[at.length - 1], f = locks((a[1] + b[1]) / 2, Math.abs(b[1] - a[1]) / 2 + 6, slant, t); limb(q, at, wide, f, end); const c = curve(at, 4); c.forEach(([x, y], i) => { if (i < 2) return; const r = (wide + ((end - wide) * i) / c.length) / 2; for (const u of [-1, 1]) tufts(q, [[x + u * (r - 1.5), y]], [u * 2.6 - slant * 2, 5], lit(i % 2 ? DRIFT : DRIFT_LO, t), 2.2) }) }
    const leg = (q: Pixels, x: number, x1: number, lift: number, t: number) => { const f = foot - lift; hairy(q, [[x, 46], [(x + x1) / 2 + (side ? 2 : 0), 54], [x1, f - 5]], 15, 12, 0, t); q.rect(x1 - 5, f - 2, side ? 13 : 11, 3, lit(LEATHER, t)); for (const u of [0, 3, 6]) q.rect(x1 - 4 + u + (side ? 4 : 1), f - 1, 2, 2, lit(HORN_HI, t)); for (let u = -6; u < 6; u += 3) q.poly([[x1 + u, f - 6], [x1 + u + 4, f - 6], [x1 + u + 1, f - 1]], lit(u % 2 ? DRIFT : DRIFT_LO, t)) }
    if (side) {
      const y = 28 + d
      // The far arm flung back, the near one swung across.
      before(p, q => sickles(q, [20 + s * 3, y + 15 + s * 2], 1, 0.85)); before(p, q => hairy(q, [[36, y - 6], [22 + s * 2, y + 2], [21 + s * 3, y + 11 + s * 2]], 16, 10, 0.4, 0.88))
      before(p, q => leg(q, 38, 40 - s * 9, s > 0 ? 3 : 0, 0.82)); before(p, q => leg(q, 44, 44 + s * 9, s < 0 ? 3 : 0, 1))
      before(p, q => {
        for (const [u, v] of [[24, -4], [28, -14], [35, -20], [44, -23]]) tufts(q, [[u, y + v]], [-6, 1], DRIFT, 3); for (const [u, v] of [[29, 14], [34, 18], [41, 20], [48, 19], [54, 15]]) tufts(q, [[u, y + v]], [-2, 7], DRIFT_LO, 3.4)
        q.poly([[24, y + 4], [25, y - 8], [32, y - 19], [43, y - 25], [55, y - 25], [64, y - 20], [66, y - 8], [63, y + 4], [57, y + 16], [46, y + 21], [34, y + 20], [27, y + 14]], locks(y - 3, 22, -0.7))
      })
      // The face, and the wind in the hair about it.
      const x = 62, v = y - 12
      before(p, q => {
        q.poly([[x - 4, v - 7], [x + 4, v - 8], [x + 8, v - 5], [x + 9, v - 2], [x + 13, v + 1], [x + 12, v + 4], [x + 8, v + 5], [x + 3, v + 8], [x + 7, v + 15 + g], [x + 11, v + 15 + g], [x + 11, v + 18 + g], [x + 5, v + 20 + g], [x - 2, v + 15 + g], [x - 5, v + 4]], (_, b) => (b < v - 4 ? hex('#8d8272') : b > v + 16 ? LEATHER_LO : LEATHER))
        q.poly([[x + 1, v + 6], [x + 12, v + 4], [x + 11, v + 15 + g], [x + 4, v + 16 + g], [x, v + 11]], MAW); q.ellipse(x + 6, v + 13 + g, 3.4, 2, GUM)
        for (const [u, l] of [[10.5, 6], [7, 3], [4, 4]]) q.poly([[x + u - 1.6, v + 5], [x + u + 1.6, v + 5], [x + u, v + 5 + l]], WHITE); for (const [u, l] of [[10, 6], [6.5, 3]]) q.poly([[x + u - 1.6, v + 16 + g], [x + u + 1.6, v + 16 + g], [x + u, v + 16 + g - l]], WHITE)
        q.line(x - 1, v - 5, x + 8, v - 2, LEATHER_LO, 1); q.line(x - 1, v - 4, x + 8, v - 1, LEATHER_LO, 1); q.rect(x + 3, v - 1, 4, 2, WHITE); q.rect(x + 5, v - 1, 1, 2, INK); q.rect(x + 11, v + 1, 1, 2, LEATHER_LO); q.line(x + 2, v + 3, x + 7, v + 3, LEATHER_LO)
      })
      before(p, q => { for (const [u, w, a, b] of [[4, -8, -13, -1], [0, -6, -13, 1], [-2, -2, -13, 3], [-3, 2, -12, 5], [-3, 7, -11, 7], [-2, 12, -9, 9], [0, 17 + g, -7, 9]]) tufts(q, [[x + u - 1, v + w]], [a, b + d], (m, n) => ((Math.round(m * 0.5 + n) + 90) % 4 ? DRIFT_HI : DRIFT), 3.6) })
      const h: Pt = [41 - s * 9, y + 26 - Math.abs(s) * 2]
      before(p, q => sickles(q, [h[0], h[1] - 1], s < 0 ? -1 : 1)); before(p, q => hairy(q, [[45, y - 1], [45 - s * 4, y + 12], [h[0] + 1, h[1] - 5]], 19, 12, s * 0.3)); return
    }
    const cx = 44, y = 30 + d
    for (const u of [-1, 1]) before(p, q => leg(q, cx + u * 9, cx + u * 11, u * s < 0 ? 3 : 0, u > 0 ? 0.9 : 1))
    const arm = (u: number) => { const h: Pt = [cx + u * 27, y + 22 + u * s * 3]; before(p, q => sickles(q, h, -u)); before(p, q => hairy(q, [[cx + u * 18, y - 8], [cx + u * 28, y + 5], [h[0], h[1] - 5]], 18, 11, u * -0.25, u > 0 ? 0.94 : 1)) }
    arm(-1); arm(1)
    const left = locks(y - 3, 24, -0.25) as (x: number, y: number) => RGB, right = locks(y - 3, 24, 0.25) as typeof left
    before(p, q => {
      for (const [u, v] of [[8, -25], [16, -21], [22, -13]]) for (const k of [-1, 1]) tufts(q, [[cx + u * k, y + v + 2]], [k * 5, -2], k > 0 ? DRIFT : DRIFT_HI, 3); tufts(q, [[cx - 3, y - 25], [cx + 3, y - 25]], [1, -4], DRIFT_HI, 3); for (const u of [-15, -9, -3, 3, 9, 15]) tufts(q, [[cx + u, y + 19 - Math.abs(u) * 0.2]], [0, 8], DRIFT_LO, 3.4)
      q.poly([[cx - 21, y - 2], [cx - 23, y - 12], [cx - 15, y - 22], [cx - 6, y - 26], [cx + 6, y - 26], [cx + 15, y - 22], [cx + 23, y - 12], [cx + 21, y - 2], [cx + 18, y + 17], [cx + 8, y + 22], [cx - 8, y + 22], [cx - 18, y + 17]], (a, b) => (a < cx ? left : right)(a, b))
    })
    if (back) { for (const [u, v] of [[-10, -12], [6, -14], [-3, -2], [11, -2], [-12, 6], [3, 9]]) { p.line(cx + u, y + v, cx + u - 1, y + v + 7, DRIFT_LO); p.line(cx + u + 2, y + v + 1, cx + u + 1, y + v + 6, DRIFT_HI) } return }
    const v = y - 10
    before(p, q => {
      q.poly([[cx - 9, v - 5], [cx - 5, v - 9], [cx + 5, v - 9], [cx + 9, v - 5], [cx + 11, v + 4], [cx + 9, v + 16 + g], [cx + 4, v + 20 + g], [cx - 4, v + 20 + g], [cx - 9, v + 16 + g], [cx - 11, v + 4]], (a, b) => (b < v - 4 ? hex('#8d8272') : a > cx + 7 || b > v + 17 ? LEATHER_LO : LEATHER))
      q.ellipse(cx, v + 11 + g / 2, 7.6, 6.4 + g / 2, MAW); q.ellipse(cx, v + 14 + g, 4.4, 2.6, GUM)
      for (const [u, l] of [[-5.5, 6], [-2, 3], [2, 3], [5.5, 6]]) q.poly([[cx + u - 1.7, v + 5], [cx + u + 1.7, v + 5], [cx + u, v + 5 + l]], WHITE); for (const u of [-4.5, 4.5]) q.poly([[cx + u - 1.6, v + 17 + g], [cx + u + 1.6, v + 17 + g], [cx + u, v + 12 + g]], WHITE)
      q.poly([[cx - 8, v + 5], [cx - 4, v + 1], [cx + 4, v + 1], [cx + 8, v + 5], [cx, v + 6]], LEATHER); q.rect(cx - 3, v + 2, 2, 2, LEATHER_LO); q.rect(cx + 1, v + 2, 2, 2, LEATHER_LO)
      for (const u of [-1, 1]) { const x = cx - 0.5; q.rect(x + u * 5 - 1.5, v - 2, 4, 2, WHITE); q.rect(x + u * 4, v - 2, 1, 2, INK); q.line(x + u * 9, v - 5, x + u * 2, v - 2, LEATHER_LO, 1); q.line(x + u * 9, v - 4, x + u * 3, v - 2, LEATHER_LO, 1) }
    })
    before(p, q => { for (const k of [-1, 1]) for (const [u, w, a, b] of [[4, -9, 9, -6], [8, -6, 11, -2], [10, -1, 11, 3], [11, 5, 9, 7], [10, 11, 7, 9], [8, 17 + g, 4, 10]]) tufts(q, [[cx + u * k, v + w]], [a * k, b + d], k > 0 ? DRIFT : DRIFT_HI, 3.4) })
  }, spark(p, view, step) {
    // Snow shaken out of it.
    for (const [x, y] of (view === 'side' ? [[16, 12], [22, 20], [80, 30], [8, 28]] : [[8, 14], [80, 18], [16, 6], [72, 8]]) as Pt[]) p.rect(x - step, y + step * 3, step % 2 ? 1 : 2, 1, WHITE)
  } },
} satisfies Record<string, Beast>
