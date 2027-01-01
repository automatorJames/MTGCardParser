import { type Fill, hex, lit, Pixels, type RGB } from '../pixels.ts'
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

/** A crow: on the wing, looking one way, its wings up or down. */
const crow = (p: Pixels, x: number, y: number, k: number, up: number, size = 1) => {
  const coal = hex('#2b2a38'), sheen = hex('#5a5f80'), dark = hex('#191822'), P = (u: number, v: number): Pt => [x + k * u * size, y + v * size]
  before(p, q => {
    q.poly([P(-1, -1), P(-4, -7 * up), P(-9, -11 * up), P(-8, -6 * up), P(-11, -6 * up), P(-7, -2 * up), P(-4, 1)], dark)
    q.poly([P(-5, -2), P(-12, 0), P(-13, 3), P(-5, 2)], coal); q.ellipse(x, y, 5.6 * size, 2.9 * size, ball(coal, x, y, 6, 3)); q.ellipse(...P(6, -2), 2.8 * size, 2.5 * size, coal)
    q.poly([P(8, -3.4), P(13, -1), P(8, -0.4)], hex('#77727e'))
  })
  before(p, q => { q.poly([P(3, -1), P(2, -8 * up), P(-2, -14 * up), P(-3, -9 * up), P(-6, -11 * up), P(-6, -6 * up), P(-9, -5 * up), P(-5, 1)], coal); for (const [u, v] of [[-2, -12], [-5, -9], [-7, -5]]) { const [a, b] = P(u, v * up), [m, n] = P(0, -2 * up); q.line(a, b, m, n, sheen) } })
  p.rect(x + k * 6 * size, y - 3 * size, 1, 1, WHITE)
}

export const ORIGINS = {
  /** A curly-headed boy of Akros in a dark red tunic with silver braid, arms crossed and chin up, his ankles crossed when he stands, a sword slung over his back. */
  kytheonHeroOfAkros: { w: 54, h: 68, body: 47, paint(p, view, step) {
    const s = legs(step), d = sink(step), side = view === 'side', back = view === 'back', e = back ? -1 : 1, foot = 65, cx = 27, at = from(cx, e, d), P = (u: number, v: number) => at([u, v])[0]
    const skin = hex('#dc945c'), dim = lit(skin, 0.76), red = hex('#9c3128'), deep = hex('#6b2224'), silver = hex('#c9c3c4'), grey = hex('#847c84'), hide = hex('#7d4d2c'), strap = hex('#3f2c2a'), curl = hex('#70401f'), shine = hex('#b9702e'), dusk = hex('#482714')
    const look: Look = { skin, iris: hex('#5a3014'), brow: dusk, lips: hex('#9a4a38'), stern: 1, glance: 1 }
    // Sandals laced up to the knee, over bare legs.
    const leg = (q: Pixels, hip: Pt, knee: Pt, ankle: Pt, toe: number, f: number) => {
      limb(q, [hip, knee, ankle], 6.4, lit(skin, f), 4.6); limb(q, [[(knee[0] + ankle[0]) / 2, (knee[1] + ankle[1]) / 2 + 1], ankle], 5.8, lit(hide, f), 5)
      for (let i = 1; i < 4; i++) { const t = 0.3 + i * 0.24, x = knee[0] + (ankle[0] - knee[0]) * t, y = knee[1] + (ankle[1] - knee[1]) * t; q.line(x - 2.5, y + (i % 2), x + 2, y + 1 - (i % 2), i === 1 ? grey : strap) }
      q.poly([[ankle[0] - 3.5 + Math.min(0, toe), ankle[1] + 4], [ankle[0] - 3, ankle[1]], [ankle[0] + 3, ankle[1]], [ankle[0] + 3.5 + Math.max(0, toe), ankle[1] + 4]], lit(hide, f * 0.85)); q.rect(ankle[0] - 3 + Math.min(0, toe), ankle[1] + 3, 7 + Math.abs(toe), 1, strap)
    }
    const hilt = (q: Pixels, a: Pt, b: Pt) => { limb(q, [a, b], 2.6, hide); for (let i = 1; i < 4; i++) { const t = i / 4; q.rect(a[0] + (b[0] - a[0]) * t - 1, a[1] + (b[1] - a[1]) * t, 2, 1, GOLD) } q.ellipse(a[0], a[1], 1.8, 1.8, hex('#b98a3a')) }
    const mop = (q: Pixels, pts: Pt[]) => { for (const [u, v] of pts) q.ellipse(cx + e * u, v + d, 3.3, 3.1, curl); for (const [i, [u, v]] of pts.entries()) { const x = cx + e * u, y = v + d; if (i % 3 < 2) { q.line(x - 2, y, x - 1, y - 2, shine); q.set(x, y - 2, shine) } q.line(x - 1, y + 2, x + 2, y + 1, dusk); q.set(x + 2, y, dusk) } }
    const gem = (q: Pixels, x: number, y: number) => { q.set(x, y - 1, silver); q.rect(x - 1, y, 1, 1, silver); q.rect(x + 1, y, 1, 1, silver); q.set(x, y + 1, silver) }
    if (side) {
      before(p, q => { q.poly([[cx - 9, 42 + d], [cx - 6, 42 + d], [cx - 12, 58 + d], [cx - 14, 60 + d]], STEEL); q.line(cx - 7, 42 + d, cx - 13, 58 + d, grey) })
      before(p, q => hilt(q, [cx - 11, 15 + d], [cx - 5, 28 + d]))
      before(p, q => leg(q, [cx - 1, 46 + d], [cx - s * 3 + 2, 53], [cx - s * 7 + (s ? 0 : 3), foot - 4 - (s > 0 ? 1 : 0)], 3, 0.76)); before(p, q => leg(q, [cx, 46 + d], [cx + s * 4 + 1, 53], [cx + s * 7 - (s ? 0 : 2), foot - 4 - (s < 0 ? 1 : 0)], 3, 1))
      before(p, q => { q.poly([...at([-6, 42], [6, 42]), [cx + 9 + s, 49 + d], [cx - 8 - s, 49 + d]], slab(red, cx - 8, 17)); q.rect(cx - 8 - Math.max(0, s), 48 + d, 16, 1, grey); for (const u of [-3, 1, 5]) q.line(cx + u * 0.8, 44 + d, cx + u * 1.2, 47 + d, deep); q.poly(at([3, 43], [7, 43], [9, 51], [5, 51]), deep); q.line(cx + 5, 44 + d, cx + 7, 50 + d, silver) })
      before(p, q => { q.poly(at([-6, 28], [4, 27], [7, 32], [6, 43], [-6, 43], [-7, 34]), slab(red, cx - 7, 14)); q.poly(at([-6, 39], [6, 39], [6, 43], [-6, 43]), grey); q.line(cx - 6, 41 + d, cx + 5, 41 + d, silver); q.line(cx - 4, 28 + d, cx + 6, 37 + d, strap, 3); q.line(cx - 4, 27 + d, cx + 6, 36 + d, silver) })
      before(p, q => { q.poly(at([-3, 22], [3, 22], [4, 29], [-3, 29]), dim) })
      before(p, q => { const hy = 10 + d; profile(q, cx + 1, hy - 1, look); q.ellipse(cx - 1, hy + 8, 1.6, 2.2, skin) })
      before(p, q => mop(q, [[-5, 20], [-7, 16], [-7, 11], [-3, 15], [-5, 7], [-1, 10], [4, 9], [0, 5], [5, 5]]))
      // The far arm lies over the near one.
      before(p, q => { limb(q, [[cx, 31 + d], [cx - 1, 38 + d], [cx + 10, 36 + d]], 5.6, skin, 4.6); fist(q, [cx + 11, 35 + d], skin) }); before(p, q => { q.ellipse(cx + 5, 33 + d, 2.4, 1.8, skin); q.rect(cx + 4, 33 + d, 3, 1, dim) })
      before(p, q => { q.poly(at([-4, 27], [3, 28], [4, 35], [-4, 35]), red); q.rect(cx - 4, 34 + d, 8, 1, silver) })
      return
    }
    // Standing, one ankle before the other; walking, a swagger.
    const turn = step === 2 ? -1 : 1
    const L = (q: Pixels, k: number, f: number) => s === 0 ? leg(q, [cx + k * 4, 46 + d], [cx + k * 3, 52], [cx - k * 4.6, foot - 4], -k * 2, f) : leg(q, [cx + k * 4, 46 + d], [cx + k * 5, 53 - (k * s > 0 ? 1 : 0)], [cx + k * 5, foot - 4 - (k * s > 0 ? 2 : 0)], k, f)
    before(p, q => L(q, -turn, 0.68)); before(p, q => L(q, turn, 1))
    if (!back) { before(p, q => hilt(q, P(-15, 13), P(-7, 27))); before(p, q => { q.poly(at([8, 41], [11, 41], [17, 53], [17, 56], [14, 54]), STEEL); q.line(...P(10, 43), ...P(16, 54), grey) }) }
    before(p, q => { q.poly([[cx - 7, 41 + d], [cx + 7, 41 + d], [cx + 10 + s, 49 + d], [cx - 10 + s, 49 + d]], slab(red, cx - 10, 20)); for (const u of back ? [-7, -2, 3, 7] : [-7, 7]) q.line(cx + u * 0.8, 44 + d, cx + u + s, 47 + d, deep); q.line(cx - 9 + s, 48 + d, cx + 9 + s, 48 + d, grey) })
    if (!back) before(p, q => { q.poly([...at([-4, 42], [4, 42]), [cx + 5 + s, 50 + d], [cx + 3 + s, 53 + d], [cx - 3 + s, 53 + d], [cx - 5 + s, 50 + d]], deep); q.line(cx - 4, 43 + d, cx - 4 + s, 51 + d, silver); q.line(cx + 3, 43 + d, cx + 3 + s, 51 + d, silver); for (const v of [44, 48]) gem(q, cx + (v > 47 ? s : 0), v + d) })
    before(p, q => {
      q.poly(at([-10, 28], [-4, 26], [4, 26], [10, 28], [8, 35], [7, 43], [-7, 43], [-8, 35]), slab(red, cx - 10, 20)); q.rect(cx - 7, 39 + d, 14, 4, grey); q.rect(cx - 7, 40 + d, 14, 1, silver); q.rect(cx - 7, 42 + d, 14, 1, strap)
      if (!back) q.poly(at([-3, 26], [3, 26], [0, 29]), dim)
    })
    before(p, q => q.poly(at([back ? -8 : 4, 26], [back ? -4 : 9, 27], [back ? 8 : -5, 40], [back ? 4 : -8, 37]), strap)); if (!back) { p.line(...P(4, 27), ...P(-7, 37), silver); p.line(...P(8, 28), ...P(-5, 40), silver) }
    if (back) {
      before(p, q => { q.poly(at([-10, 24], [-7, 23], [12, 50], [16, 57], [10, 53]), STEEL); q.line(...P(-8, 25), ...P(13, 54), grey); limb(q, [P(-12, 26), P(-5, 22)], 2, GOLD) }); before(p, q => hilt(q, P(-16, 12), P(-9, 24)))
      for (const k of [-1, 1]) { before(p, q => limb(q, [[cx + k * 10, 31 + d], [cx + k * 13, 38 + d + s * k], [cx + k * 8, 37 + d]], 5.6, k > 0 ? dim : skin, 4.6)); before(p, q => { q.ellipse(cx + k * 10, 31 + d, 4, 4.4, red); q.line(cx + k * 12 - 1, 35 + d, cx + k * 8, 35 + d, silver) }) }
      before(p, q => q.rect(cx - 3, 22 + d, 6, 5, dim)); before(p, q => { q.ellipse(cx, 14 + d, 8, 9, curl); mop(q, [[-4, 22], [1, 22], [5, 20], [-7, 17], [7, 16], [-8, 12], [8, 11], [-2, 17], [3, 17], [-4, 12], [2, 11], [-5, 8], [5, 7], [0, 6]]) })
      return
    }
    for (const k of [-1, 1]) before(p, q => { limb(q, [[cx + k * 10, 31 + d], [cx + k * 13, 38 + d]], 5.6, k > 0 ? dim : skin) })
    before(p, q => limb(q, [[cx + 13, 38 + d], [cx + 2, 38.5 + d], [cx - 7, 36 + d]], 5.2, dim, 4.6))
    before(p, q => { limb(q, [[cx - 13, 38 + d], [cx - 4, 36 + d], [cx + 6, 33 + d]], 5.4, skin, 4.6); q.ellipse(cx + 9, 32 + d, 3.2, 2.5, skin); for (const v of [31, 33]) q.rect(cx + 9, v + d, 3, 1, dim) })
    for (const k of [-1, 1]) before(p, q => { q.ellipse(cx + k * 10, 30 + d, 4, 4, k > 0 ? lit(red, 0.84) : red); q.line(cx + k * 12 - 1, 34 + d, cx + k * 8, 33 + d, silver) })
    before(p, q => q.rect(cx - 3, 22 + d, 6, 5, dim)); before(p, q => face(q, cx, 9 + d, look))
    before(p, q => mop(q, [[-9, 18], [9, 18], [-9, 13], [10, 13], [-8, 9], [8, 9], [-5, 6], [5, 6], [0, 5], [-3, 9], [2, 9]]))
  } },

  /** A boy of Vryn who stands in the wind: tousled brown hair, a short slate cape, and a scarf and coat-tails that blow out behind him. */
  jaceVrynsProdigy: { w: 70, h: 68, body: 47, paint(p, view, step) {
    const s = legs(step), d = sink(step), side = view === 'side', back = view === 'back', e = back ? -1 : 1, foot = 65, cx = side ? 39 : 35, at = from(cx, e, d), P = (u: number, v: number) => at([u, v])[0], w = [0, 2, 0, -2][step % 4], z = [2, 0, -2, 0][step % 4]
    const skin = hex('#f0c29c'), dim = lit(skin, 0.78), slate = hex('#716f8c'), dusk = hex('#4b4964'), pale = hex('#a09fb8'), scarf = hex('#43587f'), sky = hex('#6f8ab4'), coat = hex('#5c5440'), deep = hex('#39342c'), sash = hex('#7f6f9c'), boot = hex('#40302a'), brown = hex('#54341f'), lock = hex('#8a5a34')
    const look: Look = { skin, iris: hex('#3f74c8'), brow: brown, lips: hex('#a8604c'), glance: -1 }
    const shoe = (q: Pixels, x: number, lift: number, f: number, toe = 0) => { q.poly([[x - 3.5, 47 + d], [x + 3.5, 47 + d], [x + 3, foot - lift], [x - 3, foot - lift]], lit(deep, f * 1.1)); q.rect(x - 3, 56, 6, foot - lift - 56, lit(boot, f)); q.rect(x - 3, 56, 6, 1, lit(boot, f * 1.5)); q.rect(x - 3, foot - 2 - lift, 7 + toe, 3, lit(boot, f * 0.8)) }
    // Two ends of the scarf, one over the other, each split at the tip.
    const tail = (q: Pixels, k: number) => {
      const end = (a: Pt[], f: RGB) => { limb(q, curve(at(...a), 6), 4, f, 5.4); const [x, y] = at(a[a.length - 1])[0]; q.poly([[x, y - 3], [x + k * 8, y - 5], [x + k * 5, y - 1], [x + k * 8, y + 2], [x, y + 3]], f); q.line(...at(a[1])[0], x + k * 3, y - 1, lit(f, 1.25)) }
      const u = k * e; end([[u * 5, 25], [u * 12, 23 + z * 0.5], [u * 18, 22 - z], [u * 23, 24 + w * 0.5]], dusk); end([[u * 4, 24], [u * 11, 19 - z * 0.5], [u * 17, 14 + z], [u * 22, 11 + w]], scarf)
    }
    const fold: Fill = (x, y) => { const k = (x * 1.1 - (y - 44) * 0.7 * e + 97) % 7; return k < 1.6 ? lit(coat, 0.72) : k > 5.8 ? lit(coat, 1.1) : coat }
    const arm = (q: Pixels, a: Pt[], f: number) => { const c = at(...a); limb(q, c, 6, lit(slate, f), 4.6); const [x, y] = c[c.length - 1]; for (const t of [0.4, 0.7]) q.line(c[1][0] + (x - c[1][0]) * t - 2, c[1][1] + (y - c[1][1]) * t, c[1][0] + (x - c[1][0]) * t + 2, c[1][1] + (y - c[1][1]) * t + 1, dusk); q.ellipse(x, y + 3.4, 2.4, 3, lit(skin, f)); q.rect(x - 1, y + 4, 1, 3, lit(skin, f * 0.76)) }
    const pouch = (x: number, y: number) => before(p, q => { q.poly([[x - 2, y], [x + 2, y], [x + 4, y + 3], [x + 3, y + 7], [x - 3, y + 7], [x - 4, y + 3]], (u, v) => ((u + v) % 3 === 0 ? sash : hex('#cdc6d2'))); q.rect(x - 2, y + 1, 4, 1, boot) })
    if (side) {
      before(p, q => tail(q, -1))
      before(p, q => shoe(q, cx - s * 5, s > 0 ? 2 : 0, 0.72)); before(p, q => shoe(q, cx + s * 5, s < 0 ? 2 : 0, 1, 1))
      before(p, q => arm(q, [[2, 31], [6, 37], [9 + s, 43]], 0.72))
      before(p, q => { q.poly([...at([-6, 42], [6, 42]), [cx + 7 + s, 54 + d], [cx + 2, 56 + d], [cx - 6, 54 + d], [cx - 13, 57 + d + z * 0.5], [cx - 22, 54 + d + z], [cx - 17, 51 + d + z * 0.5], [cx - 11, 47 + d]], fold) })
      before(p, q => { q.poly(at([-6, 28], [5, 28], [6, 43], [-6, 43]), slab(coat, cx - 6, 12)); q.rect(cx - 6, 40 + d, 13, 4, sash); q.rect(cx - 6, 40 + d, 13, 1, pale); q.rect(cx - 6, 42 + d, 13, 1, dusk) }); pouch(cx + 3, 44 + d)
      before(p, q => arm(q, [[-1, 31], [-4, 38], [-2 - s * 2, 44]], 1))
      before(p, q => { q.poly(at([-5, 25], [5, 25], [9, 31], [9, 37], [5, 36], [1, 39], [-4, 37], [-9, 39], [-10, 32]), (x, y) => ((x + y * 2 + 90) % 11 < 2 ? dusk : y < 30 + d ? pale : slate)) })
      before(p, q => profile(q, cx + 1, 9 + d, look)); before(p, q => q.ellipse(cx - 1, 18 + d, 1.6, 2.2, skin))
      before(p, q => { q.poly(at([-2, 18], [-4, 20], [-7, 18], [-8, 12], [-10, 10], [-7, 8], [-7, 4], [-3, 5], [0, 2], [3, 4], [7, 2], [7, 5], [10, 6], [8, 10], [5, 10], [2, 13], [-1, 13]), brown); q.line(cx - 5, 8 + d, cx + 1, 5 + d, lock); q.line(cx, 9 + d, cx + 7, 6 + d, lock); q.line(cx - 6, 15 + d, cx - 4, 11 + d, lock) })
      before(p, q => { limb(q, at([-5, 26], [1, 28], [6, 27]), 4.4, scarf); q.line(cx - 5, 25 + d, cx + 5, 27 + d, sky) })
      return
    }
    if (!back) before(p, q => tail(q, 1))
    for (const u of [-1, 1]) before(p, q => shoe(q, cx + u * 5 - 0.5, u * s > 0 ? 3 : 0, u > 0 ? 0.8 : 1))
    const hang = (q: Pixels) => arm(q, [[-10, 31], [-14, 38], [-15, 44 - s]], back ? 0.84 : 1), off = (q: Pixels) => arm(q, [[10, 31], [15, 37], [19, 42 + s]], back ? 1 : 0.84)
    before(p, hang); before(p, off)
    before(p, q => q.poly(at([-7, 42], [8, 42], [12, 47], [18, 51 + z * 0.5], [25, 53 + z], [19, 57 + z * 0.5], [12, 56], [7, 58], [0, 56], [-5, 57], [-9, 55]), fold))
    before(p, q => { q.poly(at([-8, 28], [8, 28], [7, 44], [-7, 44]), slab(coat, cx - 8, 16)); q.rect(cx - 8, 40 + d, 16, 4, sash); q.rect(cx - 8, 40 + d, 16, 1, pale); q.rect(cx - 8, 42 + d, 16, 1, dusk) }); if (!back) pouch(cx - 6, 44 + d)
    before(p, q => { q.poly(at([-5, 25], [5, 25], [12, 28], [16, 36], [11, 35], [7, 39], [2, 37], [-4, 40], [-8, 37], [-15, 39], [-16, 33], [-12, 28]), (x, y) => ((x * e * 2 + y + 90) % 13 < 2 ? dusk : y < 31 + d && x < cx + 2 ? pale : slate)) })
    if (back) { before(p, q => { q.poly(at([-7, 10], [7, 10], [6, 24], [-6, 24]), dim) }) } else before(p, q => { for (const k of [-1, 1]) q.ellipse(cx + k * 7.4, 18 + d, 1.6, 2.4, k > 0 ? dim : skin); face(q, cx, 9 + d, look) })
    before(p, q => {
      const tuft: Pt[] = back ? [[-5, 22], [-8, 19], [-9, 12], [-11, 10], [-8, 8], [-8, 4], [-4, 5], [-1, 2], [2, 4], [6, 2], [7, 5], [11, 6], [9, 10], [9, 17], [6, 22], [3, 20], [0, 23], [-3, 20]] : [[-8, 16], [-9, 12], [-11, 9], [-8, 7], [-8, 4], [-4, 4], [-2, 2], [2, 4], [6, 2], [7, 5], [11, 6], [9, 10], [9, 16], [7, 16], [6, 12], [3, 14], [1, 11], [-3, 14], [-4, 11], [-7, 13]]
      q.poly(at(...tuft), brown); for (const [a, b] of [[[-6, 9], [-2, 5]], [[-1, 9], [5, 5]], [[5, 10], [8, 7]]] as [Pt, Pt][]) q.line(...P(...a), ...P(...b), lock); if (back) for (const u of [-5, 0, 5]) q.line(...P(u, 18), ...P(u * 0.8 + 1, 12), lock)
    })
    if (back) before(p, q => tail(q, -1))
    before(p, q => { limb(q, at([-6, 26], [0, 28.5], [6, 26]), 4.4, scarf); q.line(...P(-6, 25), ...P(0, 27), sky); q.line(...P(0, 27), ...P(5, 25), sky) })
  } },

  /** A healer in a long white gown, striped cloth wound about her waist and a tan shawl hanging from one shoulder, one hand at her long black hair: and the crows that will not leave her alone. */
  lilianaHereticalHealer: { w: 90, h: 70, body: 47, paint(p, view, step) {
    const s = legs(step), d = sink(step), side = view === 'side', back = view === 'back', e = back ? -1 : 1, foot = 67, cx = 45, at = from(cx, e, d), P = (u: number, v: number) => at([u, v])[0], w = [0, 1.5, 0, -1.5][step % 4], beat = step % 2 ? -0.55 : 1
    const skin = hex('#f0cfb8'), dim = lit(skin, 0.8), gown = hex('#e3e4ee'), shade = hex('#a9abc4'), fold = hex('#c6c8da'), tan = hex('#c9a06c'), hem = hex('#8d6a45'), cream = hex('#ead0a2'), olive = hex('#3a3a2c'), moss = hex('#8b7a52'), night = hex('#272230'), gleam = hex('#57506c'), cuff = hex('#4a4534')
    const look: Look = { skin, iris: hex('#7a55a8'), brow: night, lips: hex('#a8455a'), lash: true, glance: -1 }
    const cloth: Fill = (x, y) => { const k = (x * 1.3 + Math.sin(y * 0.15) * 2 + 104) % 9; return k < 1.8 ? shade : k < 3.6 ? fold : gown }
    const skirt = (l: number, r: number) => before(p, q => { q.poly([[cx - 7, 44 + d], [cx + 7, 44 + d], [cx + r * 0.75 + w * 0.5, 56], [cx + r + w, foot - 2], [cx + r - 3 + w, foot], [cx + l + 3 + w, foot], [cx + l + w, foot - 2], [cx + l * 0.75 + w * 0.5, 56]], cloth); q.line(cx + l + 2 + w, foot - 1, cx + r - 3 + w, foot - 1, hem); q.poly([[cx - 2 + s * 4, foot - 9], [cx + 1 + s * 5, foot - 1], [cx - 3 + s * 5, foot - 1]], shade) })
    // Broad bands, dark and light by turns, wound on a slant.
    const sash: Fill = (x, y) => { const k = (y - d + (x - cx) * e * -0.3 + 2) % 6; return k < 3 ? olive : k < 4 ? hem : moss }
    const wing = (x: number, y: number, k: number, lag: number, size: number) => crow(p, x, y + (step % 2 ? 1 : 0) * lag, k, lag > 0 ? beat : -beat * 0.8 || 1, size)
    const sleeve = (q: Pixels, a: Pt, b: Pt, c: Pt, f: number) => { limb(q, [a, b], 7, lit(gown, f), 8); q.line(a[0], a[1], b[0] + 1, b[1] + 2, lit(shade, f)); limb(q, [b, c], 5, lit(gown, f), 4); q.ellipse(c[0], c[1], 2.8, 2.4, cuff); q.rect(c[0] - 2, c[1], 4, 1, GOLD) }
    if (side) {
      wing(13, 18, 1, 1, 0.9)
      before(p, q => { const h: Pt = [cx + 14, 24 + d]; sleeve(q, [cx + 3, 32 + d], [cx + 10, 37 + d], [cx + 13, 30 + d], 0.84); fist(q, h, dim, 2.5) })
      skirt(-14, 13)
      before(p, q => { q.poly(at([-5, 27], [4, 27], [7, 34], [6, 40], [-6, 40], [-6, 32]), cloth) }); before(p, q => q.poly(at([-6, 37], [7, 35], [8, 46], [-7, 48]), sash))
      before(p, q => profile(q, cx + 1, 10 + d, look))
      before(p, q => { q.poly(at([1, 15], [0, 22], [2, 27], [0, 32], [-3, 35 + w * 0.5], [-8, 34 + w], [-10, 25], [-9, 13], [-6, 6], [0, 4], [5, 5], [8, 9], [7, 13], [4, 11]), night); for (const u of [-7, -4]) q.line(cx + u, 12 + d, cx + u - 1, 31 + d, gleam); q.line(cx - 4, 7 + d, cx + 3, 6 + d, gleam) })
      before(p, q => { q.poly(at([-7, 28], [0, 31], [6, 27], [8, 31], [1, 35], [-3, 36], [-5, 47], [-10, 49 + w], [-15, 44 + w], [-13, 35]), (x, y) => ((x + 90) % 6 < 1 ? hem : y < 32 + d ? cream : tan)) })
      before(p, q => { const h: Pt = [cx + 1 + s * 3, 45 + d]; sleeve(q, [cx - 1, 33 + d], [cx - 2 + s, 39 + d], h, 1); q.ellipse(h[0] + 1, h[1] + 4, 2.3, 3, skin) })
      wing(75, 50, -1, -1, 0.9)
      return
    }
    const [hi, lo]: Pt[] = back ? [[14, 15], [76, 51]] : [[76, 16], [14, 51]]
    wing(hi[0], hi[1], back ? -1 : 1, 1, 0.9)
    if (!back) before(p, q => q.poly(at([5, 27], [14, 29], [20, 36], [22 + w, 45], [17 + w, 51], [7, 48]), (x, y) => ((x * 1.2 + y * 0.3 + 90) % 7 < 1.3 ? hem : tan)))
    skirt(back ? -14 : -17, back ? 17 : 14)
    before(p, q => q.poly(at([-8, 28], [8, 28], [7, 40], [-7, 40]), cloth)); before(p, q => q.poly(at([-7, 36], [7, 38], [8, 49], [-8, 46]), sash))
    const down = (q: Pixels) => { const h = P(-14, 44 - s); sleeve(q, P(-9, 32), P(-12, 38), h, back ? 0.86 : 1); q.ellipse(h[0], h[1] + 4, 2.3, 3, skin) }
    const raised = (q: Pixels) => { sleeve(q, P(9, 32), P(14, 36), P(13, 28), back ? 1 : 0.9); const h = P(11, 22 + s * 0.5); q.ellipse(h[0], h[1], 2.6, 3, skin); if (!back) { q.rect(h[0] - 2, h[1] - 1, 3, 1, dim); q.rect(h[0] - 2, h[1] + 1, 3, 1, dim) } }
    if (back) { before(p, raised) } before(p, down)
    if (back) before(p, q => q.poly(at([-10, 28], [0, 26], [11, 28], [17, 35], [19, 45 + w], [14, 51 + w], [6, 46], [-2, 38], [-9, 35]), (x, y) => (((x * -1.2 + y * 0.5 + 190) % 8) < 1.3 ? hem : tan)))
    else before(p, q => { q.poly(at([-7, 26], [0, 30], [7, 26], [12, 29], [7, 33], [0, 36], [-8, 34], [-11, 36], [-12, 31]), (x, y) => ((x - y + 90) % 7 < 1 ? hem : y < 32 + d ? cream : tan)) })
    if (back) { before(p, q => { q.poly(at([-8, 12], [-5, 6], [0, 4], [5, 6], [8, 12], [9, 24], [8, 34 + w], [3, 37 + w], [0, 35], [-4, 38 + w], [-8, 33 + w], [-9, 24]), night); for (const u of [-5, -1, 4]) q.line(cx + u, 8 + d, cx + u * 1.2, 33 + d, gleam) }) } else {
      before(p, q => q.poly(at([-8, 10], [8, 10], [10, 22], [9, 30], [6, 32], [4, 27], [-5, 27], [-6, 33 + w * 0.5], [-9, 34 + w * 0.5], [-10, 22]), night)); before(p, q => q.rect(cx - 2, 24 + d, 5, 5, dim)); before(p, q => face(q, cx, 10 + d, look))
      before(p, q => { q.poly(at([-1, 8], [-5, 12], [-6, 20], [-6, 27], [-7, 34 + w * 0.5], [-10, 33 + w * 0.5], [-10, 20], [-9, 11], [-5, 5], [0, 4], [5, 5], [9, 11], [10, 20], [9, 29], [7, 26], [6, 19], [5, 13]), night); q.line(cx - 7, 12 + d, cx - 8, 30 + d, gleam); q.line(cx + 2, 6 + d, cx + 7, 13 + d, gleam); q.line(cx - 2, 6 + d, cx - 6, 10 + d, gleam) })
      before(p, raised)
    }
    wing(lo[0], lo[1], back ? 1 : -1, -1, 0.9)
  } },

  /** A red-haired girl of Ghirapur caught in the act, low on her feet and ready to bolt: a green sleeveless coat with its tails flying, brown breeches, one metal gauntlet up by her ear and the other fist at her belt. */
  chandraFireOfKaladesh: { w: 68, h: 60, body: 45, paint(p, view, step) {
    const s = legs(step), d = sink(step) + 1, side = view === 'side', back = view === 'back', e = back ? -1 : 1, cx = 34, lean = side ? 4 : -3, at = from(cx + e * lean, e, d), P = (u: number, v: number) => at([u, v])[0], w = [0, 2, 0, -2][step % 4]
    const skin = hex('#f3bd94'), dim = lit(skin, 0.78), teal = hex('#4f9a80'), deep = hex('#2a5c50'), mint = hex('#8cc9ac'), brown = hex('#8a5330'), dark = hex('#4f2e20'), boot = hex('#3a2a28'), hide = hex('#6b3c24'), red = hex('#c23e22'), blaze = hex('#ef7a34'), rust = hex('#822418'), iron = hex('#8c8894'), copper = hex('#d8964a')
    const look: Look = { skin, iris: hex('#a8621e'), brow: rust, lips: hex('#a04438'), stern: 1, glance: -1 }, hx = cx + e * lean
    const leg = (q: Pixels, hip: Pt, knee: Pt, ankle: Pt, toe: number, f: number) => { limb(q, [hip, knee], 9, lit(brown, f), 7.4); limb(q, [knee, ankle], 7, lit(brown, f * 0.92), 5); limb(q, [[(knee[0] + ankle[0]) / 2, (knee[1] + ankle[1]) / 2], ankle], 6.4, lit(boot, f), 5.6); q.line(hip[0], hip[1] + 2, knee[0], knee[1] + 1, lit(dark, f)); q.poly([[ankle[0] - 3, ankle[1]], [ankle[0] + 3, ankle[1]], [ankle[0] + 3.5 + Math.max(0, toe), ankle[1] + 4], [ankle[0] - 3.5 + Math.min(0, toe), ankle[1] + 4]], lit(boot, f)) }
    const gauntlet = (q: Pixels, a: Pt, b: Pt) => { limb(q, [a, b], 5.4, hide, 6); const x = Math.round(b[0]), y = Math.round(b[1]); q.poly([[x - 4, y + 5], [x + 4, y + 5], [x + 3, y + 1], [x - 3, y + 1]], lit(iron, 0.8)); q.poly([[x - 4, y + 2], [x - 4, y - 2], [x - 2, y - 4], [x + 3, y - 4], [x + 4, y - 2], [x + 4, y + 2]], iron); for (const u of [-2, 0, 2]) { q.rect(x + u, y - 3, 1, 3, lit(iron, 0.55)); q.set(x + u - 1, y - 4, STEEL) } q.rect(x - 3, y + 1, 5, 1, STEEL); q.line(a[0] - 1, a[1] - 1, (a[0] + b[0]) / 2, (a[1] + b[1]) / 2, copper) }
    const coat: Fill = (x, y) => ((x * e + y * 0.6 + 200) % 8 < 1.7 ? deep : teal)
    if (side) {
      // At a run, or about to: the back leg long behind her.
      const B: [Pt, Pt] = s > 0 ? [[cx - 9, 46], [cx - 17, 52]] : s < 0 ? [[cx + 9, 44], [cx + 13, 53]] : [[cx - 7, 47], [cx - 13, 53]], F: [Pt, Pt] = s > 0 ? [[cx + 10, 43], [cx + 13, 53]] : s < 0 ? [[cx - 8, 46], [cx - 17, 51]] : [[cx + 10, 43], [cx + 8, 53]]
      before(p, q => leg(q, [cx, 39 + d], B[0], B[1], 4, 0.72))
      before(p, q => q.poly([...at([-7, 33], [1, 35]), [cx - 2, 43 + d], [cx - 11, 46 + d + w * 0.5], [cx - 24, 44 + d + w], [cx - 18, 40 + d + w * 0.5], [cx - 27, 37 + d - w], [cx - 12, 35 + d]], coat))
      before(p, q => { limb(q, [P(3, 28), P(10, 31)], 5, dim); gauntlet(q, P(10, 31), P(15, 24 + s)) })
      before(p, q => leg(q, [cx, 39 + d], F[0], F[1], 4, 1))
      before(p, q => { q.poly([...at([-5, 24], [5, 25], [7, 31]), [cx + 6, 39 + d], [cx - 5, 40 + d], ...at([-7, 30])], slab(teal, cx - 4, 14)); q.line(...P(-2, 25), cx + 5, 37 + d, hide, 2) }); before(p, q => { q.poly([[cx - 5, 37 + d], [cx + 6, 36 + d], [cx + 6, 40 + d], [cx - 5, 41 + d]], hide); q.rect(cx + 3, 37 + d, 3, 3, copper) })
      before(p, q => { limb(q, [P(-1, 28), P(-9, 33 + s)], 5.2, skin); limb(q, [P(-9, 33 + s), P(0, 36)], 5.4, hide, 5); q.line(...P(-8, 32 + s), ...P(-1, 34), copper); fist(q, P(2, 36), iron, 3) })
      before(p, q => { q.poly(at([-4, 26], [-3, 21], [4, 23], [6, 27], [0, 28]), mint) }); before(p, q => { profile(q, hx + 1, 6 + d, look); q.ellipse(hx - 1, 15 + d, 1.5, 2, skin) })
      before(p, q => { q.poly(at([0, 12], [-2, 16], [-5, 19], [-8, 17], [-12, 21 + w * 0.5], [-17, 18 + w], [-13, 16 + w * 0.5], [-16, 12 - w * 0.5], [-9, 12], [-8, 6], [-4, 2], [2, 1], [6, 3], [10, 3], [8, 7], [10, 10], [5, 9]), red); q.line(...P(-5, 6), ...P(4, 4), blaze); q.line(...P(-5, 12), ...P(1, 7), blaze); q.line(...P(-13, 14), ...P(-7, 13), blaze); q.line(...P(-7, 10), ...P(-7, 17), rust) })
      return
    }
    const wide = s ? 1 : 0
    const near = (q: Pixels) => leg(q, [cx - e * 4, 39 + d], [cx - e * (12 + wide), 43 - (s > 0 ? 1 : 0)], [cx - e * (14 - wide * 2), 53 - (s > 0 ? 2 : 0)], -e * 3, back ? 0.84 : 1), far = (q: Pixels) => leg(q, [cx + e * 4, 39 + d], [cx + e * 11, 46 - (s < 0 ? 1 : 0)], [cx + e * (19 - wide), 53 - (s < 0 ? 2 : 0)], e * 3, back ? 1 : 0.84)
    const tails = (q: Pixels) => q.poly([...at([-6, 33], [9, 33]), [cx + e * 14, 38 + d], [cx + e * 24, 42 + d - w], [cx + e * 20, 44 + d], [cx + e * 25, 49 + d + w], [cx + e * 12, 47 + d + w * 0.5], [cx + e * 5, 44 + d], [cx - e * 4, 47 + d + w * 0.5], [cx - e * 7, 41 + d]], coat)
    if (!back) before(p, tails)
    before(p, far); before(p, near); if (back) before(p, tails)
    const up = (q: Pixels) => { limb(q, [P(-8, 27), P(-16, 28)], 5.4, back ? dim : skin); gauntlet(q, P(-16, 28), P(-14, 18 + s)) }, hip = (q: Pixels) => { limb(q, [P(9, 27), P(17, 32 - s)], 5.4, back ? skin : dim); limb(q, [P(17, 32 - s), P(8, 36)], 5.6, hide, 5); q.line(...P(16, 31 - s), ...P(9, 34), copper); if (!back) fist(q, P(6, 36), iron, 3) }
    if (back) { before(p, up); before(p, hip) }
    before(p, q => { q.poly([...at([-8, 24], [8, 24], [8, 30]), [cx + e * 6, 39 + d], [cx - e * 6, 39 + d], ...at([-7, 30])], slab(teal, hx - 8, 18)); if (!back) { q.poly([...at([-2, 24], [3, 24]), [cx + 2, 37 + d], [cx - 1, 37 + d]], dark); q.line(...P(-6, 24), ...P(2, 36), hide, 2); q.line(...P(6, 24), ...P(2, 35), mint) } else q.line(...P(0, 26), cx, 37 + d, deep) })
    before(p, q => { q.poly([[cx - 7, 36 + d], [cx + 7, 36 + d], [cx + 7, 40 + d], [cx - 7, 40 + d]], hide); if (!back) q.rect(cx - 2, 37 + d, 4, 3, copper) })
    if (!back) before(p, hip)
    before(p, q => q.poly(at([-6, 21], [6, 21], [8, 25], [1, 27], [-7, 25]), mint))
    if (back) before(p, q => q.rect(hx - 3, 18 + d, 6, 5, dim)); else before(p, q => { for (const k of [-1, 1]) q.ellipse(hx + k * 7.4, 15 + d, 1.5, 2.2, k > 0 ? dim : skin); face(q, hx, 6 + d, look) })
    before(p, q => {
      q.poly(back ? at([-6, 19], [-9, 20], [-9, 9], [-11, 6], [-7, 4], [-3, 1], [3, 1], [7, 4], [11, 4], [9, 9], [10, 18], [6, 17], [5, 20], [-3, 20]) : at([-7, 14], [-8, 18], [-10, 19], [-9, 9], [-11, 6], [-7, 4], [-3, 1], [3, 1], [7, 4], [11, 4], [9, 9], [11, 18], [13, 21 + w * 0.5], [8, 20], [7, 12], [4, 9], [1, 12], [0, 8], [-5, 12]), red)
      q.line(...P(-6, 7), ...P(-1, 3), blaze); q.line(...P(0, 6), ...P(6, 5), blaze); q.line(...P(8, 9), ...P(9, 15), blaze); q.line(...P(-7, 10), ...P(-4, 8), rust)
    })
    if (back) before(p, q => { q.poly(at([-3, 12], [3, 12], [7, 20], [11, 25 + w * 0.5], [4, 24], [3, 29 + w * 0.5], [-2, 23]), red); q.rect(hx - 3, 12 + d, 6, 2, copper); q.line(...P(1, 15), ...P(5, 23), blaze) })
    if (!back) before(p, up)
  } },

  /** An elf on the prowl in dark leather, her long ears out and her hair bound back: a tall bow behind her shoulder, and a live green vine wound about the glove she holds out before her. */
  nissaVastwoodSeer: { w: 82, h: 68, body: 47, paint(p, view, step) {
    const s = legs(step), d = sink(step), side = view === 'side', back = view === 'back', e = back ? -1 : 1, cx = side ? 34 : back ? 35 : 47, at = from(cx, e, d), P = (u: number, v: number) => at([u, v])[0], w = [0, 1.5, 0, -1.5][step % 4]
    const skin = hex('#edbd94'), dim = lit(skin, 0.78), ear = hex('#e08a58'), olive = hex('#7d7a44'), moss = hex('#4f5c30'), bark = hex('#4b4038'), ash = hex('#7c7068'), night = hex('#2e2a2c'), hairs = hex('#33241f'), glint = hex('#6b4a38'), vine = hex('#4f9a38'), sap = hex('#9ad450'), wood = hex('#6e4a30'), glove = hex('#564c52')
    const look: Look = { skin, iris: hex('#3f9a3a'), brow: hairs, lips: hex('#b0604c'), lash: true, glance: -1 }
    const leg = (q: Pixels, hip: Pt, knee: Pt, ankle: Pt, toe: number, f: number) => { limb(q, [hip, knee], 7.6, lit(ash, f), 6.6); q.line(hip[0], hip[1] + 2, knee[0], knee[1] + 2, lit(bark, f)); limb(q, [knee, ankle], 6.4, lit(bark, f), 5.4); q.ellipse(knee[0], knee[1], 3.6, 3, lit(ash, f * 1.15)); q.line(knee[0] - 3, knee[1] + 4, knee[0] + 2, knee[1] + 4, lit(wood, f * 1.2)); q.poly([[ankle[0] - 3, ankle[1]], [ankle[0] + 3, ankle[1]], [ankle[0] + 3.5 + Math.max(0, toe), ankle[1] + 4], [ankle[0] - 3.5 + Math.min(0, toe), ankle[1] + 4]], lit(hex('#443a38'), f)) }
    // The vine: from about the glove, out ahead, its tip feeling the way.
    const tendril = (q: Pixels, a: Pt[]) => { const c = curve(a, 7); for (let i = 1; i < c.length; i++) q.line(...c[i - 1], ...c[i], vine, 2); c.forEach(([x, y], i) => { if (i % 6 === 3) { const k = i % 4 === 3 ? 1 : -1; q.poly([[x, y], [x - 3, y + k * 2], [x - 2, y + k * 5], [x + 1, y + k * 3]], sap) } }) }
    const arm = (q: Pixels, a: Pt, b: Pt, c: Pt) => { const M = (t: number): Pt => [b[0] + (c[0] - b[0]) * t, b[1] + (c[1] - b[1]) * t]; limb(q, [a, b], 5.4, skin); limb(q, [[a[0] + (b[0] - a[0]) * 0.45, a[1] + (b[1] - a[1]) * 0.45], [a[0] + (b[0] - a[0]) * 0.8, a[1] + (b[1] - a[1]) * 0.8]], 6.2, moss); limb(q, [M(0.25), c], 6.4, glove, 4.6); fist(q, c, glove, 3); for (const t of [0.5, 0.75, 1]) { const [x, y] = M(t); q.line(x - 2, y - 3, x + 2, y + 3, vine); q.set(x - 1, y - 2, sap) } }
    const bow = (q: Pixels, a: Pt[]) => { limb(q, curve(a, 7), 3, wood, 2.2); const c = curve(a, 7); c.forEach(([x, y], i) => { if (i % 3 === 0) q.set(x, y, lit(wood, 1.4)) }) }
    const point = (q: Pixels, x: number, y: number, k: number) => { q.poly([[x, y - 2], [x + k * 12, y - 7], [x + k * 9, y - 1], [x + k * 2, y + 3]], skin); q.line(x + k * 2, y, x + k * 8, y - 4, ear, 2) }
    const leafy = (q: Pixels, a: Pt[], f: RGB) => q.poly(a, (x, y) => ((x * 1.3 + y * 0.4 + 90) % 7 < 1.4 ? night : f))
    if (side) {
      before(p, q => bow(q, [[cx - 9, 3 + d], [cx - 13, 12 + d], [cx - 8, 24 + d], [cx - 9, 38 + d], [cx - 16, 48 + d], [cx - 15, 55 + d]])); before(p, q => { q.poly([[cx - 12, 23 + d], [cx - 6, 21 + d], [cx - 3, 36 + d], [cx - 8, 38 + d]], bark); q.line(cx - 12, 22 + d, cx - 14, 17 + d, sap); q.line(cx - 9, 21 + d, cx - 10, 16 + d, sap) })
      const A: [Pt, Pt] = s > 0 ? [[cx - 2, 53], [cx - 10, 60]] : s < 0 ? [[cx + 8, 50], [cx + 10, 60]] : [[cx - 1, 54], [cx - 7, 60]], B: [Pt, Pt] = s > 0 ? [[cx + 9, 50], [cx + 10, 61]] : s < 0 ? [[cx - 1, 53], [cx - 10, 60]] : [[cx + 9, 50], [cx + 6, 61]]
      before(p, q => leg(q, [cx - 1, 45 + d], A[0], A[1], 3, 0.76))
      before(p, q => { leafy(q, [[cx - 6, 41 + d], [cx + 2, 42 + d], [cx - 2, 51 + d], [cx - 9 - w, 59 + d], [cx - 9, 52 + d], [cx - 16 - w, 54 + d]], bark) })
      before(p, q => { limb(q, [[cx + 2, 32 + d], [cx + 8, 37 + d], [cx + 13, 41 + d - s]], 5.4, lit(bark, 0.84), 4.6); fist(q, [cx + 14, 41 + d - s], lit(glove, 0.84)) })
      before(p, q => leg(q, [cx, 45 + d], B[0], B[1], 3, 1))
      before(p, q => { q.poly(at([-5, 28], [5, 28], [7, 34], [5, 45], [-6, 45], [-7, 34]), slab(olive, cx - 7, 14)); q.line(cx - 5, 30 + d, cx + 6, 41 + d, bark, 2); q.poly(at([-6, 41], [6, 41], [6, 45], [-6, 45]), night); q.rect(cx + 2, 42 + d, 3, 2, GOLD) })
      before(p, q => { q.poly(at([-5, 30], [-5, 24], [3, 27], [6, 25], [5, 30]), bark) }); before(p, q => profile(q, cx + 1, 9 + d, look))
      before(p, q => { q.poly(at([1, 13], [-1, 18], [-4, 22], [-8, 21], [-8, 11], [-5, 6], [0, 4], [5, 5], [8, 9], [5, 10]), hairs); q.line(cx - 6, 11 + d, cx + 3, 6 + d, glint); q.line(cx - 6, 16 + d, cx, 11 + d, glint) }); before(p, q => { limb(q, at([-7, 19], [-9, 25 + w * 0.4], [-8, 31 + w]), 4.4, hairs, 2.4); for (const v of [22, 26, 30]) q.rect(cx - 10, v + d, 3, 1, glint) })
      before(p, q => point(q, cx - 1, 17 + d, -1))
      const h: Pt = [cx + 20, 32 + d + s]; before(p, q => tendril(q, [[h[0] + 1, h[1]], [h[0] + 7, h[1] - 3], [h[0] + 14, h[1] - 3 + w], [h[0] + 21, h[1] - 7 - w], [h[0] + 23, h[1] - 12 - w], [h[0] + 19, h[1] - 13 - w]])); before(p, q => arm(q, [cx, 32 + d], [cx + 9, 35 + d], h)); before(p, q => q.poly(at([-4, 28], [2, 27], [3, 31], [-4, 33]), bark))
      return
    }
    const arc: Pt[] = at([17, 3], [20, 10], [13, 21], [4, 33], [-7, 42], [-15, 46], [-16, 54]), quiver = (q: Pixels) => { q.poly(at([9, 20], [15, 23], [4, 41], [-1, 38]), bark); q.line(...P(10, 22), ...P(14, 24), wood); for (const u of [10, 13]) q.line(...P(u, 21), ...P(u + 3, 15), sap) }
    if (!back) { before(p, q => bow(q, arc)); before(p, quiver) }
    const tails = () => { before(p, q => { leafy(q, at([-7, 41], [-2, 43], [-5, 51], [-13 - w, 57], [-11, 51], [-17 - w, 50]), bark) }); before(p, q => leafy(q, at([7, 41], [back ? -2 : 3, 43], [back ? 0 : 7, 54], [12 + w, 56], [12, 50]), back ? bark : lit(bark, 0.84))) }
    if (!back) tails()
    for (const k of [1, -1]) { const u = k * e, up = s * k > 0 ? 3 : 0, near = u < 0 && !s ? 3 : 0; before(p, q => leg(q, [cx + k * 4, 45 + d], [cx + k * (8 + near * 0.3), 52 - up * 0.6 - near], [cx + k * 7.5, 61 - up], k * 2, u > 0 ? 0.8 : 1)) }
    if (back) tails()
    const other = (q: Pixels) => { const h = P(15, 42 + s); limb(q, [P(9, 31), P(14, 37), h], 5.8, lit(bark, 1.1), 4.6); q.line(...P(12, 35), ...P(15, 37), ash); fist(q, h, glove) }
    const h = P(-24, 34 - s), reach = (q: Pixels) => { q.ellipse(...P(-9, 30), 3.6, 3.4, skin); arm(q, P(-9, 30), P(-17, 35), h) }, feel = (q: Pixels) => tendril(q, [[h[0] - e, h[1]], [h[0] - e * 6, h[1] - 3], [h[0] - e * 12, h[1] - 3 + w], [h[0] - e * 17, h[1] - 8 - w], [h[0] - e * 17, h[1] - 13 - w], [h[0] - e * 13, h[1] - 13 - w]])
    if (back) { before(p, feel); before(p, reach) } before(p, other)
    before(p, q => { q.poly(at([-8, 28], [8, 28], [7, 36], [6, 45], [-6, 45], [-7, 36]), slab(olive, cx - 8, 16)); q.rect(cx - 6, 41 + d, 12, 4, night); q.rect(cx - 6, 42 + d, 12, 1, ash); if (!back) { q.line(...P(7, 29), ...P(-5, 40), bark, 2); q.line(...P(-6, 30), ...P(0, 40), moss); q.line(...P(6, 34), ...P(0, 40), moss); q.rect(cx - 1, 42 + d, 3, 2, GOLD) } else q.rect(cx, 30 + d, 1, 11, moss) })
    if (!back) { before(p, feel); before(p, reach) }
    before(p, q => { q.poly(at([-5, 30], [-9, 26], [-4, 25], [0, 29], [4, 25], [9, 27], [13, 31], [9, 34], [4, 31], [0, back ? 34 : 32], [-5, 30]), (x, y) => (y < 28 + d && x < cx ? ash : bark)) })
    if (back) { before(p, quiver); before(p, q => bow(q, arc)) }
    for (const k of [-1, 1]) before(p, q => point(q, cx + k * 6, 17 + d, k))
    if (back) before(p, q => { q.poly(at([-7, 9], [7, 9], [7, 19], [4, 24], [-4, 24], [-7, 19]), hairs) }); else before(p, q => { q.rect(cx - 2, 23 + d, 5, 5, dim); face(q, cx, 9 + d, look) })
    before(p, q => {
      if (back) { q.ellipse(cx, 13 + d, 8.4, 9, hairs); for (const u of [-5, -2, 2, 5]) q.line(cx + u * 1.2, 9 + d, cx + u * 0.4, 20 + d, glint) }
      else { q.poly(at([-7, 15], [-8, 17], [-9, 11], [-6, 6], [0, 4], [6, 6], [9, 11], [8, 17], [7, 15], [5, 10], [1, 8], [-4, 10]), hairs); q.line(cx - 6, 9 + d, cx - 1, 6 + d, glint); q.line(cx + 2, 6 + d, cx + 6, 9 + d, glint) }
    })
    if (back) before(p, q => { limb(q, at([0, 20], [1, 27], [0 + w * 0.5, 36]), 4.6, hairs, 3); for (const v of [23, 27, 31, 35]) q.rect(cx - 2, v + d, 4, 1, glint) })
  } },
} satisfies Record<string, Beast>
