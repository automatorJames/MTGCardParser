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
const before = (p: Pixels, draw: (q: Pixels) => void) => {
  const q = new Pixels(p.w, p.h), own = new Pixels(p.w, p.h)
  draw(q); own.data.set(q.data); q.outline()
  for (let y = 0; y < q.h; y++) for (let x = 0; x < q.w; x++) if (own.solid(x, y) || (q.solid(x, y) && p.solid(x, y))) { const k = (y * q.w + x) * 4; p.set(x, y, [q.data[k], q.data[k + 1], q.data[k + 2]]) }
}
/** A smooth line through points, as many short pieces. */
const curve = (at: Pt[], n = 6): Pt[] => {
  const out: Pt[] = [], g = (i: number) => at[Math.max(0, Math.min(at.length - 1, i))]
  for (let i = 0; i + 1 < at.length; i++) for (let k = 0; k < n; k++) {
    const t = k / n, [a, b, c, e] = [g(i - 1), g(i), g(i + 1), g(i + 2)], f = (j: 0 | 1) => 0.5 * (2 * b[j] + (c[j] - a[j]) * t + (2 * a[j] - 5 * b[j] + 4 * c[j] - e[j]) * t * t + (3 * b[j] - a[j] - 3 * c[j] + e[j]) * t * t * t)
    out.push([f(0), f(1)])
  }
  return [...out, at[at.length - 1]]
}

/** Core Set 2021. */
export const CORE2021 = {
  /** Cropped dark hair and a short beard, bronze leather in layers with a skirt of scales, and the long curved saber held level across the chest, the other palm under it. */
  seasonedHallowblade: { w: 62, h: 55, body: 43, glow: 0.05, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', cx = side ? 24 : 31, foot = 53, s = legs(step), d = sink(step), e = back ? -1 : 1, X = (u: number) => cx + e * u
    const skin = hex('#c98f62'), dusk = hex('#96613f'), hairy = hex('#37241b'), bronze = hex('#9a6c38'), gilt = hex('#e6bb62'), dark = hex('#4c331f'), mail = hex('#4a4440'), boot = hex('#6a4428')
    const P = (q: Pixels, pts: Pt[], f: Fill) => q.poly(pts.map(([u, v]) => [X(u), v + d] as Pt), f)
    // The saber: nearly straight from the hilt, and swept up at the point.
    const saber = (q: Pixels, x: number, y: number, dir: number, long: number) => {
      for (let i = 0; i <= long; i++) { const t = i / long, v = y + Math.sin(t * 2.6) * 2.2 - t * t * t * 7, w = t > 0.9 ? Math.max(1, Math.round((1 - t) * 30)) : 3; for (let k = 0; k < w; k++) q.set(x + dir * i, v + k, k === 0 ? WHITE : k === w - 1 ? hex('#9aa0aa') : hex('#dfe3e6')) }
      q.rect(dir > 0 ? x - 1 : x, y - 2, 2, 7, gilt); bar(q, [x - dir, y + 1.5], [x - dir * 6, y + 1], 3, dark); q.rect(dir > 0 ? x - 8 : x + 6, y, 2, 3, gilt)
    }
    const leg = (q: Pixels, x0: number, x1: number, lift: number, t: number, bend = 0) => {
      const f = foot - lift, k: Pt = [(x0 + x1) / 2 + bend, 42 - lift * 0.6]
      limb(q, [[x0, 31 + d], k], 7, lit(mail, t), 6.4); for (let y = 35; y < 40; y += 2) for (let u = -3; u < 3; u += 2) q.set(k[0] + u + (y % 4 === 1 ? 1 : 0), y + d, lit(mail, t * 1.45))
      bar(q, k, [x1, f - 1], 6.4, slab(lit(boot, t), x1 - 3, 6), 5.4); q.rect(x1 - 3, f - 3, side ? 8 : 6, 3, lit(dark, t)); q.ellipse(k[0], k[1], 3.8, 2.8, lit(bronze, t)); q.rect(k[0] - 2, k[1] - 2, 3, 1, lit(gilt, t))
    }
    const skirt = (q: Pixels, l: number, r: number) => { q.poly([[l + 1, 26 + d], [r - 1, 26 + d], [r + 2, 34 + d], [l - 2, 34 + d]], dark); for (let j = 0; j < 3; j++) for (let x = l - 1 - (j ? 1 : 0); x < r + 1; x += 3) { q.rect(x, 27 + j * 3 + d, 2, 2, lit(bronze, (x < cx ? 1.1 : 0.85) - j * 0.06)); q.set(x, 27 + j * 3 + d, lit(gilt, x < cx ? 1 : 0.8)) } }
    const guard = (q: Pixels, x: number, y: number, t: number) => { q.ellipse(x, y, 5.2, 4.4, ball(lit(bronze, t), x, y, 5, 4)); q.line(x - 4, y + 1, x + 3, y + 1, lit(dark, t)); q.line(x - 3, y - 2, x + 1, y - 3, lit(gilt, t)) }
    const head = (q: Pixels, x: number) => {
      const y = 4 + d
      q.rect(x - 4, y, 9, 11, slab(skin, x - 4, 9)); q.rect(x - 5, y + 4, 11, 4, slab(skin, x - 5, 11)); q.rect(x - 3, y - 2, 7, 2, hairy); q.rect(x - 4, y - 1, 9, 3, hairy); q.rect(x - 2, y - 2, 4, 1, hex('#5c3f2e'))
      if (back) { q.rect(x - 5, y, 11, 8, hairy); q.rect(x - 4, y + 8, 9, 1, hairy); q.rect(x - 3, y, 3, 2, hex('#5c3f2e')); return }
      if (side) { q.rect(x - 5, y, 5, 5, hairy); q.rect(x - 4, y + 5, 2, 2, hairy); q.rect(x - 1, y + 5, 2, 2, dusk); q.rect(x + 6, y + 5, 1, 2, skin); q.rect(x + 3, y + 4, 1, 2, INK); q.rect(x + 2, y + 3, 4, 1, hairy); q.poly([[x - 1, y + 7], [x + 6, y + 7], [x + 6, y + 12], [x + 2, y + 12]], hairy); q.rect(x + 3, y + 9, 3, 1, dusk); return }
      q.rect(x - 5, y + 1, 1, 5, hairy); q.rect(x + 5, y + 1, 1, 5, hairy); for (const u of [-3, 2]) q.rect(x + u, y + 4, 2, 2, INK); q.line(x - 4, y + 2, x - 1, y + 3, hairy); q.line(x + 5, y + 2, x + 2, y + 3, hairy)
      q.rect(x, y + 5, 1, 2, dusk); q.rect(x - 4, y + 8, 9, 3, hairy); q.rect(x - 5, y + 6, 1, 3, hairy); q.rect(x + 5, y + 6, 1, 3, hairy); q.rect(x - 2, y + 7, 5, 1, hairy); q.rect(x - 1, y + 8, 3, 1, hex('#8a4a36')); q.rect(x - 2, y + 11, 5, 1, hairy)
    }
    if (side) {
      before(p, q => limb(q, [[cx + 2, 19 + d], [cx + 7, 24 + d], [cx + 12, 27 + d + s]], 4.4, lit(bronze, 0.7), 3.6)); before(p, q => q.rect(cx + 11, 26 + d + s, 5, 2, skin))
      before(p, q => leg(q, cx, cx - 1 - s * 7, s < 0 ? 0 : s > 0 ? 3 : 0, 0.7, s > 0 ? 1 : 1)); before(p, q => leg(q, cx, cx - 1 + s * 7, s < 0 ? 3 : 0, 1, 1))
      before(p, q => { P(q, [[-5, 16], [4, 15], [7, 19], [6, 27], [-5, 27]], slab(bronze, cx - 5, 12)); q.line(cx - 4, 22 + d, cx + 6, 21 + d, dark) }); before(p, q => { skirt(q, cx - 6, cx + 6); q.rect(cx - 5, 25 + d, 11, 2, dark); q.rect(cx - 7, 27 + d, 4, 5, boot) })
      before(p, q => head(q, cx + 1)); before(p, q => saber(q, cx + 4, 22 + d - s, 1, 31))
      before(p, q => limb(q, [[cx - 2, 19 + d], [cx - 7, 24 + d], [cx + 1, 24 + d - s]], 5, slab(bronze, cx - 9, 11), 4)); p.ellipse(cx + 1, 24 + d - s, 2.4, 2.4, skin); before(p, q => guard(q, cx - 2, 18 + d, 1)); return
    }
    if (back) before(p, q => saber(q, X(-15), 23 + d + s, e, 40))
    before(p, q => leg(q, X(-4), X(-4), s > 0 ? 4 : 0, s > 0 ? 0.75 : 1)); before(p, q => leg(q, X(4), X(4), s < 0 ? 4 : 0, s < 0 ? 0.65 : 0.88))
    const arms = () => {
      before(p, q => limb(q, [[X(-9), 18 + d], [X(-17), 19 + d + s], [X(-20), 24 + d + s]], 5.4, slab(bronze, Math.min(X(-9), X(-20)), 11), 4)); before(p, q => q.ellipse(X(-19), 25 + d + s, 2.8, 2.6, skin))
    }
    before(p, q => skirt(q, cx - 8, cx + 8))
    before(p, q => { P(q, [[-9, 16], [-4, 14], [4, 14], [9, 16], [8, 27], [-8, 27]], slab(bronze, cx - 9, 18)); q.rect(cx - 8, 25 + d, 16, 2, dark); q.rect(cx - 1, 25 + d, 3, 2, gilt); for (const v of [19, 22]) q.line(cx - 7, v + d, cx + 7, v + d, lit(bronze, 0.62)); if (!back) { q.rect(cx - 3, 14 + d, 7, 3, mail); q.line(cx, 17 + d, cx, 24 + d, lit(bronze, 0.62)) } else q.line(cx - 7, 16 + d, cx + 7, 25 + d, dark) })
    if (back) { arms(); before(p, q => limb(q, [[X(9), 18 + d], [X(13), 23 + d]], 5, lit(bronze, 1.05), 4)) }
    before(p, q => guard(q, X(-10), 17 + d, back ? 0.85 : 1)); before(p, q => guard(q, X(10), 17 + d, back ? 1 : 0.85)); before(p, q => head(q, cx))
    if (back) return
    before(p, q => limb(q, [[X(11), 20 + d], [X(12), 27 + d], [X(3), 29 + d]], 5, lit(bronze, 0.9), 4)); before(p, q => { q.rect(cx - 4, 28 + d, 7, 4, skin); for (const u of [-6, -4, -2, 0]) q.rect(cx + u, 30 + d, 1, 4 - (u === -6 ? 1 : 0), skin); q.rect(cx - 5, 30 + d, 1, 2, dusk); q.rect(cx - 3, 31 + d, 1, 2, dusk) })
    before(p, q => saber(q, X(-15), 23 + d + s, 1, 41)); arms()
  } },

  /** Long white hair and a thin beard to the belt, a great collar of bronze set with rubies over a wine-red robe, the hourglass at the hip, one hand on a chained book, and the blue worlds of the orrery going round behind. */
  barrinTolarianArchmage: { w: 66, h: 60, body: 42, glow: 0.06, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', cx = 33, foot = 58, s = legs(step), d = sink(step), e = back ? -1 : 1, X = (u: number) => cx + e * u
    const wine = hex('#8c2440'), deep = hex('#5a1630'), bronze = hex('#b98a4c'), brass = hex('#e8c47c'), umber = hex('#6e4526'), ruby = hex('#e0323e'), navy = hex('#2c3a86'), blue = hex('#3f7ae8'), gray = hex('#b4b6c4'), white = hex('#e9e8ec'), skin = hex('#dca07c')
    const P = (q: Pixels, pts: Pt[], f: Fill) => q.poly(pts.map(([u, v]) => [X(u), v + d] as Pt), f)
    // The orrery: a hoop of brass behind, and four globes that go round it, each with a ring.
    const rx = side ? 20 : 25, ox = side ? cx - 4 : cx
    for (let k = 0; k < 200; k++) { const a = (k / 200) * 6.283; p.rect(ox + Math.cos(a) * rx, 23 + Math.sin(a) * 16, 2, 2, k % 100 < 50 ? bronze : brass) }
    for (let i = 0; i < 4; i++) { const a = -2.2 + e * (i + step / 4) * 1.5708, x = ox + 1 + Math.cos(a) * rx, y = 23 + Math.sin(a) * 16; before(p, q => { q.ellipse(x, y, 4.6, 4.6, ball(blue, x, y, 4.6, 4.6)); q.rect(x - 2, y - 3, 2, 1, hex('#cfe4ff')); q.line(x - 6, y + 1, x + 6, y - 1, brass) }) }
    const head = (q: Pixels, x: number) => {
      const y = 11 + d, lock = hex('#c4c2ca')
      if (back) { q.ellipse(x + 0.5, y + 5, 6.5, 6.5, white); q.rect(x - 6, y + 5, 13, 11, white); for (const u of [-4, -1, 2, 5]) q.line(x + u, y + 3, x + u, y + 16, lock); q.rect(x - 3, y, 5, 1, WHITE); return }
      if (side) { q.ellipse(x - 1, y + 5, 6.5, 6.5, white); q.rect(x - 7, y + 5, 7, 11, white); q.line(x - 5, y + 4, x - 6, y + 15, lock); q.line(x - 2, y + 7, x - 3, y + 15, lock); q.rect(x - 1, y + 1, 6, 10, skin); q.rect(x + 5, y + 5, 2, 2, skin); q.rect(x + 3, y + 4, 1, 2, INK); q.rect(x + 2, y + 2, 3, 1, white); q.rect(x - 2, y + 2, 2, 6, white); q.rect(x + 1, y + 7, 5, 2, white); q.poly([[x, y + 8], [x + 6, y + 8], [x + 6, y + 16], [x + 4, y + 23], [x + 2, y + 16]], white); q.line(x + 3, y + 10, x + 4, y + 21, lock); return }
      q.ellipse(x + 0.5, y + 5, 6.5, 6.5, white); q.rect(x - 6, y + 5, 3, 11, white); q.rect(x + 4, y + 5, 3, 11, lock); q.rect(x - 4, y + 1, 9, 9, skin); q.rect(x - 3, y, 7, 2, skin); q.rect(x - 2, y, 4, 1, lit(skin, 1.3)); q.line(x - 4, y + 1, x - 5, y + 6, white); q.line(x + 5, y + 1, x + 5, y + 6, lock)
      for (const u of [-3, 2]) { q.rect(x + u, y + 4, 2, 2, INK); q.rect(x + u, y + 3, 2, 1, white) } q.rect(x, y + 5, 1, 3, lit(skin, 0.75)); q.rect(x - 2, y + 7, 5, 1, white); q.rect(x - 1, y + 8, 3, 1, hex('#a85c50'))
      q.poly([[x - 4, y + 8], [x - 1, y + 9], [x + 2, y + 9], [x + 5, y + 8], [x + 3, y + 14], [x + 2, y + 25], [x, y + 26], [x - 1, y + 14]], white); q.rect(x - 1, y + 9, 3, 1, white); for (let v = 13; v < 25; v += 3) q.line(x - 1, y + v, x + 2, y + v + 1, lock)
    }
    const collar = (q: Pixels, l: number, r: number, low: number) => {
      const m = side ? cx + 3 : cx
      q.poly([[l + 3, 23 + d], [m - 4, 20 + d], [m + 4, 20 + d], [r - 3, 23 + d], [r, 30 + d], [m + (r - m) * 0.5, 32 + d], [m, low + d], [m - (m - l) * 0.5, 32 + d], [l, 30 + d]], (x, y) => { const c = Math.hypot(x - m, (y - 19 - d) * 1.35); return c > 8.5 && c < 10 ? brass : c >= 10 && c < 12.4 && (x + y) % 3 === 0 ? umber : x < m ? hex('#a5653f') : hex('#844a34') })
      q.line(l + 1, 30 + d, m - (m - l) * 0.5, 32 + d, brass); q.line(m - (m - l) * 0.5, 32 + d, m, low + d, brass); q.line(m, low + d, m + (r - m) * 0.5, 32 + d, brass); q.line(m + (r - m) * 0.5, 32 + d, r - 1, 30 + d, brass)
      for (const u of side ? [-7, 0] : [-9, 9]) { q.rect(m + u - 1, 26 + Math.abs(u) * 0.2 + d, 3, 3, ruby); q.set(m + u - 1, 26 + Math.abs(u) * 0.2 + d, hex('#ffb0a0')) }
    }
    const hourglass = (q: Pixels, x: number, y: number) => { q.rect(x - 3, y + 2, 7, 7, umber); q.rect(x - 4, y, 9, 2, brass); q.rect(x - 4, y + 9, 9, 2, bronze); q.rect(x - 4, y + 2, 1, 7, bronze); q.rect(x + 4, y + 2, 1, 7, umber); q.poly([[x - 3, y + 2], [x + 4, y + 2], [x + 1, y + 5.5], [x + 4, y + 9], [x - 3, y + 9], [x, y + 5.5]], hex('#d9ecf6')); q.rect(x - 1, y + 7, 3, 2, brass); q.rect(x, y + 3 + (step % 2), 1, 2, brass) }
    const book = (q: Pixels, x: number, y: number) => { q.rect(x - 7, y, 13, 2, hex('#8f9a86')); q.rect(x - 6, y + 2, 12, 2, hex('#efe6cc')); q.rect(x - 7, y + 4, 13, 2, hex('#6c7666')); q.rect(x - 7, y, 2, 6, hex('#5b6456')) }
    const sleeve = (q: Pixels, a: Pt, b: Pt, c: Pt, t: number) => { limb(q, [a, b], 7, lit(wine, t), 8); bar(q, b, c, 8, slab(lit(wine, t), c[0] - 5, 10), 11); bar(q, [c[0] - 4, c[1]], [c[0] + 5, c[1]], 2, brass) }
    if (side) {
      before(p, q => { P(q, [[-5, 27], [-9, 40], [-12 - s, 57 - d], [2, 57 - d], [4, 27]], navy); q.line(cx - 6, 34 + d, cx - 9 - s, 55, lit(navy, 0.7)) })
      before(p, q => { q.poly([[cx - 5, 36 + d], [cx + 6, 36 + d], [cx + 8 + s, foot], [cx - 8 + s, foot]], slab(wine, cx - 8, 16)); q.poly([[cx + 3, 37 + d], [cx + 6, 37 + d], [cx + 8 + s, foot], [cx + 3 + s, foot]], gray); q.line(cx - 2, 42, cx - 4 + s * 3, foot - 2, deep); q.rect(cx - 7 + s, foot - 1, 14, 1, brass); q.rect(cx + 5 + s * 2, foot - 2, 5, 2, umber) })
      before(p, q => { P(q, [[-6, 26], [6, 26], [7, 38], [-6, 38]], wine); q.rect(cx - 6, 36 + d, 13, 3, navy); q.rect(cx - 1, 39 + d, 2, 5, blue); q.rect(cx - 1, 38 + d, 2, 1, brass); q.rect(cx - 4, 39 + d, 2, 4, blue); q.rect(cx - 4, 38 + d, 2, 1, brass) })
      before(p, q => book(q, cx + 14, 38 + d)); before(p, q => { q.rect(cx + 11, 36 + d, 6, 2, skin); sleeve(q, [cx, 29 + d], [cx + 3, 34 + d], [cx + 10, 37 + d], 1) }); for (let i = 0; i < 5; i++) p.set(cx + 7 + i * 2, 44 + d + (i % 2) + Math.sin(i * 0.7) * 2, brass)
      before(p, q => collar(q, cx - 9, cx + 9, 35)); before(p, q => head(q, cx + 1)); return
    }
    // A cape of dark blue, its lining checked blue and white over one shoulder.
    before(p, q => { P(q, [[-9, 26], [9, 26], [15, 44], [16 + s, 57 - d], [-15 + s, 57 - d], [-13, 44]], slab(navy, cx - 15, 31)); if (back) for (const u of [-8, -2, 4, 10]) q.line(cx + u * 0.7, 32 + d, cx + u + s, 55, lit(navy, 0.72)) })
    if (!back) {
      before(p, q => { q.poly([[cx - 8, 38 + d], [cx + 8, 38 + d], [cx + 12, foot], [cx - 12, foot]], slab(wine, cx - 12, 24)); q.poly([[cx - 5, 38 + d], [cx + 5, 38 + d], [cx + 7, foot], [cx - 7, foot]], gray); q.rect(cx - 11, foot - 1, 22, 1, brass); for (const [u, v] of [[-4, 44], [-5, 50], [3, 52], [0, 47], [-1, 53]] as Pt[]) { q.line(cx + u + s * 0.5, v, cx + u + 2 + s * 0.5, v + 3, blue); q.set(cx + u + 2 + s * 0.5, v, blue) } q.rect(cx - 6, foot - 2 - (s > 0 ? 1 : 0), 5, 2, umber); q.rect(cx + 2, foot - 2 - (s < 0 ? 1 : 0), 5, 2, umber) })
      before(p, q => { P(q, [[-9, 26], [9, 26], [8, 39], [-8, 39]], slab(wine, cx - 9, 18)); for (const v of [31, 34]) { q.line(cx - 6, v + d + 2, cx, v + d, gray); q.line(cx + 6, v + d + 2, cx, v + d, gray) } q.rect(cx - 8, 37 + d, 17, 3, navy); q.rect(cx - 8, 36 + d, 17, 1, blue); q.rect(cx - 1, 37 + d, 3, 3, brass); for (const u of [-8, -5]) { q.rect(cx + u, 41 + d, 2, 4, blue); q.rect(cx + u, 40 + d, 2, 1, brass) } })
      before(p, q => book(q, cx - 15, 41 + d + s)); before(p, q => { q.rect(cx - 18, 39 + d + s, 6, 2, skin); sleeve(q, [cx - 10, 29 + d], [cx - 13, 34 + d], [cx - 15, 39 + d + s], 1.05) }); for (let i = 0; i < 6; i++) p.set(cx - 9 + i, 46 + d + Math.sin(i * 0.6) * 2 + (i % 2), brass)
      before(p, q => { q.ellipse(cx + 14, 43 + d - s, 2.4, 2.4, skin); sleeve(q, [cx + 10, 29 + d], [cx + 13, 34 + d], [cx + 14, 41 + d - s], 0.85) }); before(p, q => P(q, [[8, 26], [14, 27], [19, 35], [17, 40], [13, 35]], (x, y) => (((x >> 1) + (y >> 1)) % 2 ? white : blue)))
      before(p, q => hourglass(q, cx + 8, 42 + d))
    } else for (const [u, w] of [[-14, s], [14, -s]]) before(p, q => { q.ellipse(X(u), 43 + d + w, 2.4, 2.4, skin); sleeve(q, [X(u * 0.72), 29 + d], [X(u * 0.94), 34 + d], [X(u), 41 + d + w], u < 0 ? 0.85 : 1.05); if (u < 0) book(q, X(-15), 43 + d + w) })
    before(p, q => collar(q, cx - 14, cx + 14, back ? 34 : 36)); before(p, q => head(q, cx))
  }, spark(p, view, step) {
    // Pale rose lightning out of the air behind, a different fork of it each time.
    const e = view === 'back' ? -1 : 1, forks: Pt[][] = [[[-13, 2], [-8, 7], [-10, 10], [-4, 14]], [[11, 15], [16, 22], [14, 27], [21, 33], [19, 38], [27, 47]], [[-14, 3], [-7, 5], [-9, 11], [-3, 12]], [[12, 12], [19, 20], [17, 28], [23, 36], [21, 43], [28, 52]]]
    const bright: Pt[] = [], own = new Pixels(p.w, p.h); own.data.set(p.data)
    for (const f of [forks[step % 4], forks[(step + 1) % 4]]) for (let i = 1; i < f.length; i++) { const [a, b] = [f[i - 1], f[i]], n = 10; for (let k = 0; k <= n; k++) { const x = Math.round(33 + e * (a[0] + ((b[0] - a[0]) * k) / n)), y = Math.round(a[1] + ((b[1] - a[1]) * k) / n); for (const [u, v] of [[2, 0], [-1, 0], [0, 1], [0, -1]]) if (!p.solid(x + u, y + v)) p.set(x + u, y + v, hex('#f39aac')); bright.push([x, y], [x + 1, y]) } }
    for (const [x, y] of bright) if (!own.solid(x, y)) p.set(x, y, hex('#fff4f2'))
  } },

  /** Eyes like coals under a horned crown that burns, a breastplate of dark red leather, black quills down one side, and a rope of fire from the low hand over the chest into the raised one. */
  kaervekTheSpiteful: { w: 66, h: 60, body: 41, glow: 0.14, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', cx = side ? 30 : 31, foot = 58, s = legs(step), d = sink(step), e = back ? -1 : 1, X = (u: number) => cx + e * u
    const skin = hex('#6b4230'), warm = hex('#b56a3c'), black = hex('#1f1c26'), quill = hex('#222b36'), sheen = hex('#40596a'), robe = hex('#37465a'), shade = hex('#232d3d'), red = hex('#8a2c34'), blood = hex('#571a26'), crown = hex('#4a2a28'), ember = hex('#e2501e')
    const P = (q: Pixels, pts: Pt[], f: Fill) => q.poly(pts.map(([u, v]) => [X(u), v + d] as Pt), f)
    const feather = (q: Pixels, a: Pt, b: Pt, t: number) => { bar(q, a, [(a[0] + b[0]) / 2, (a[1] + b[1]) / 2], 2, lit(quill, t), 4); bar(q, [(a[0] + b[0]) / 2, (a[1] + b[1]) / 2], b, 4, lit(quill, t), 0.6); q.line(a[0], a[1], a[0] + (b[0] - a[0]) * 0.8, a[1] + (b[1] - a[1]) * 0.8, lit(sheen, t)) }
    const skirt = (q: Pixels, l: number, r: number, l1: number, r1: number) => { q.poly([[l, 36 + d], [r, 36 + d], [r1, foot], [l1, foot]], slab(robe, l1, r1 - l1)); for (let i = 1; i < 5; i++) q.line(l + ((r - l) * i) / 5, 40 + d, l1 + ((r1 - l1) * i) / 5 + s * 2, foot - 1, i % 2 ? shade : lit(robe, 1.2)); for (let x = l1 + 1; x < r1 - 1; x += 4) q.rect(x, foot - 1, 2, 1, shade) }
    const head = (q: Pixels, x: number) => {
      const y = 14 + d
      if (back) { q.ellipse(x + 0.5, y + 5, 6.6, 6, black); q.poly([[x - 6, y + 5], [x + 7, y + 5], [x + 9, y + 17], [x + 5, y + 20], [x, y + 18], [x - 5, y + 21], [x - 8, y + 16]], black); for (const u of [-5, -2, 1, 4]) q.line(x + u, y + 4, x + u * 1.3, y + 17, hex('#3a3542')) }
      else if (side) { q.rect(x - 5, y + 1, 7, 9, black); q.poly([[x - 6, y + 4], [x, y + 4], [x + 1, y + 16], [x - 3, y + 21], [x - 8, y + 18]], black); q.line(x - 4, y + 5, x - 5, y + 18, hex('#3a3542')); q.rect(x - 1, y + 2, 7, 9, skin); q.rect(x + 6, y + 5, 1, 3, skin); q.rect(x + 1, y + 9, 4, 3, black); q.rect(x + 4, y + 8, 2, 1, hex('#3b211b')); q.rect(x + 3, y + 4, 3, 2, hex('#ffb04a')); q.rect(x + 4, y + 4, 1, 2, WHITE); q.line(x + 4, y + 7, x + 5, y + 7, warm) }
      else { q.rect(x - 6, y + 1, 13, 10, black); q.poly([[x - 6, y + 6], [x - 3, y + 8], [x - 4, y + 21], [x - 8, y + 19]], black); q.poly([[x + 7, y + 6], [x + 4, y + 8], [x + 5, y + 18], [x + 8, y + 16]], black); q.rect(x - 4, y + 2, 9, 9, skin); q.rect(x - 3, y + 11, 7, 1, black); q.rect(x - 4, y + 4, 1, 5, warm); q.rect(x + 4, y + 4, 1, 5, warm); for (const u of [-3, 2]) { q.rect(x + u, y + 4, 2, 2, hex('#ffe9a0')); q.rect(x + u, y + 6, 2, 1, hex('#ff7a24')) } q.rect(x, y + 5, 1, 3, warm); q.rect(x - 1, y + 9, 3, 1, hex('#2e1712')); q.rect(x - 3, y + 10, 7, 1, black) }
      // The crown, its points turned out like horns.
      const w = side ? 5 : 6; q.rect(x - w, y - 1, w * 2 + 1, 3, crown); q.rect(x - w, y - 1, w * 2 + 1, 1, lit(crown, 1.5)); limb(q, curve([[x - w + 1, y], [x - w - 2, y - 3], [x - w, y - 8]], 4), 3, crown, 1); limb(q, curve([[x + w, y], [x + w + 3, y - 3], [x + w + 1, y - 8]], 4), 3, crown, 1); for (const u of [-3, 0, 3]) q.poly([[x + u - 1, y], [x + u + 0.5, y - 4], [x + u + 2, y]], crown); if (!back) q.rect(x + (side ? 3 : 0), y, 1, 1, ember)
    }
    if (side) {
      before(p, q => limb(q, [[cx + 2, 29 + d], [cx + 8, 33 + d], [cx + 15, 25 + d]], 4.6, shade, 3.4)); before(p, q => { q.ellipse(cx + 16, 24 + d, 2.8, 2, skin); for (const u of [0, 2, 4]) q.line(cx + 14 + u, 23 + d, cx + 14 + u * 1.3, 20 + d, warm) })
      before(p, q => { for (let i = 0; i < 8; i++) feather(q, [cx - 3, 27 + d + i * 0.6], [cx - 25 + i * 2.4, 36 + i * 2.6 + d + ((i + step) % 2)], i % 2 ? 0.85 : 1.1) })
      before(p, q => { skirt(q, cx - 5, cx + 5, cx - 9, cx + 8); q.rect(cx + 4 + s * 2, foot - 2, 6, 2, black) })
      before(p, q => { P(q, [[-5, 25], [4, 25], [6, 30], [6, 37], [1, 42], [-5, 38]], slab(red, cx - 5, 11)); q.line(cx - 4, 33 + d, cx + 5, 32 + d, blood); P(q, [[-5, 27], [-12, 20], [0, 25]], blood) })
      before(p, q => head(q, cx + 1)); before(p, q => limb(q, [[cx - 1, 29 + d], [cx - 3, 36 + d], [cx - 1 - s * 2, 43 + d]], 5.2, slab(shade, cx - 5, 7), 4)); p.ellipse(cx - 1 - s * 2, 45 + d, 2.2, 2.6, warm); return
    }
    const quills = () => before(p, q => { for (let i = 9; i >= 0; i--) { const t = i / 9; feather(q, [X(7 - t * 3), 26 + d + t * 3], [X(31 - t * t * 19), 27 + t * 28 + d + ((i + step) % 2)], i % 2 ? 0.85 : 1.15) } for (const [u, v] of [[15, 15], [20, 17]] as Pt[]) feather(q, [X(8), 27 + d], [X(u), v + d], 1) })
    if (!back) quills()
    before(p, q => { skirt(q, cx - 7, cx + 7, cx - 12, cx + 12) })
    before(p, q => { P(q, [[-9, 25], [-4, 24], [5, 24], [9, 26], [8, 38], [0, 44], [-7, 39]], slab(red, cx - 9, 18)); if (!back) { q.line(X(-6), 37 + d, cx, 41 + d, blood); q.line(cx, 41 + d, X(6), 36 + d, blood); q.line(cx, 31 + d, cx, 41 + d, blood); q.line(X(-7), 30 + d, X(-2), 34 + d, lit(red, 1.25)) } })
    before(p, q => P(q, [[5, 27], [13, 16], [13, 29]], blood))
    if (back) quills()
    // One hand low and open, white with heat; the other up, with the fire standing in it.
    before(p, q => limb(q, [[X(-9), 28 + d], [X(-12), 35 + d], [X(-15), 42 + d + s]], 5, shade, 3.6)); before(p, q => { q.ellipse(X(-16), 44 + d + s, 2.4, 2.2, warm); for (const u of [-2, 0, 2]) q.line(X(-16 + u * 0.6), 45 + d + s, X(-16 + u), 48 + d + s, warm) })
    before(p, q => limb(q, [[X(9), 29 + d], [X(15), 32 + d], [X(18), 25 + d - s]], 4.8, hex('#2b4444'), 3.6)); before(p, q => { q.ellipse(X(19), 23 + d - s, 3, 2, skin); for (const u of [-3, -1, 1, 3]) q.line(X(19 + u * 0.7), 22 + d - s, X(19 + u * 1.3), 19 + d - s, warm) })
    before(p, q => head(q, cx))
  }, spark(p, view, step) {
    const back = view === 'back', side = view === 'side', cx = side ? 30 : 31, d = sink(step), s = legs(step), e = back ? -1 : 1, X = (u: number) => cx + e * u, w = (k: number) => Math.sin(step * 1.571 + k)
    const tones: [RGB, number][] = [[hex('#d8431a'), 4.4], [hex('#ff8a2c'), 2.8], [hex('#fff0a8'), 1.2]]
    const flame = (x: number, y: number, tall: number, k: number, r = 1) => { for (const [f, t] of tones) { const q = tall * (t > 4 ? 1 : t > 2 ? 0.72 : 0.42); for (let i = 0; i <= q; i++) { const u = i / q; p.ellipse(x + Math.sin(i * 0.55 + step * 1.571 + k) * u * 2.2, y - i, Math.max(0.6, t * r * 0.72 * (1 - u * 0.75)), 1, f) } } }
    const rope = (at: Pt[]) => { const c = curve(at, 7); for (const [f, t] of tones) c.forEach(([x, y], i) => { const r = (t * (0.85 + 0.25 * Math.sin(i * 0.9 + step * 1.571))) / 2; p.ellipse(x + 0.5, y + 0.5, Math.max(0.6, r), Math.max(0.6, r), f) }) }
    // The crown's own fire.
    const hx = side ? cx + 1 : cx
    flame(hx - 3, 12 + d, 6, 1, 0.7); flame(hx + 3.5, 12 + d, 7, 3, 0.7); flame(hx + 0.5, 11 + d, 9, 0, 0.9)
    if (side) { rope([[cx - 1 - s * 2, 46 + d], [cx - 6, 42 + w(0)], [cx - 4, 35 + w(1)], [cx + 3, 31 + d], [cx + 9, 30 + w(2)], [cx + 16, 21 + d]]); flame(cx + 17, 20 + d, 13, 2, 1.1); return }
    const low: Pt[] = [[X(-16), 47 + d + s], [X(-20 + w(0)), 41], [X(-16 + w(1)), 35], [X(-20 + w(2)), 29], [X(-17), 23 + w(3)], [X(-12), 25 + d]], over: Pt[] = [[X(-12), 25 + d], [X(-6), 30 + d + w(0) * 0.7], [X(0), 32 + d + w(1) * 0.7], [X(6), 28 + d], [X(12), 25 + w(2)], [X(19), 20 + d - s]]
    rope(back ? low : [...low, ...over.slice(1)]); p.ellipse(X(-16), 46 + d + s, 2, 2, hex('#fff6c8')); flame(X(19), 20 + d - s, 16, 2, 1.25)
    for (const [u, v, k] of [[-25, 30, 0], [-12, 50, 1], [26, 14, 2], [-10, 16, 3]]) if ((step + k) % 4 < 3) p.set(X(u + ((step + k) % 4)), v - ((step + k) % 4) * 2, hex('#ffb04a'))
  } },

  /** Black and brown as burnt rock, hunched low with the head thrust out and the mouth a furnace; spikes over the shoulders, hooked wings of gray skin, and a long tail with red spines that curls round in front. */
  terrorOfThePeaks: { w: 108, h: 84, body: 41, flies: true, glow: 0.06, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', cx = 54, foot = 82, s = legs(step), up = [0, 5, 2, -3][step % 4], d = sink(step)
    const hide = hex('#4c3b44'), dark = hex('#2a2430'), rim = hex('#7f8396'), brown = hex('#70433b'), skin = hex('#75687a'), pale = hex('#9c8b98'), red = hex('#c23a34'), hot = hex('#ff5a24'), sun = hex('#ffc04a'), bone = hex('#f0dcc4'), claw = hex('#a9a2b8')
    const rough = (f: RGB, x0: number, y0: number, rx: number, ry: number): Fill => { const g = ball(f, x0, y0, rx, ry); return (x, y) => { const c = (g as (x: number, y: number) => RGB)(x, y); return (x * 3 + y * 5 + (y >> 1)) % 9 < 1 ? lit(c, 0.72) : c } }
    const spike = (q: Pixels, x: number, y: number, dx: number, dy: number, w: number, f = dark) => { const n = Math.hypot(dx, dy), a = (-dy / n) * w / 2, b = (dx / n) * w / 2; q.poly([[x + a, y + b], [x + dx, y + dy], [x - a, y - b]], f); q.line(x + a * 0.6, y + b * 0.6, x + dx * 0.9, y + dy * 0.9, rim) }
    // A wing: an arm up to a hooked wrist, and long fingers with the skin slack between.
    const wing = (q: Pixels, x: number, y: number, dir: number, k: number, t: number) => {
      const at = (u: number, v: number, l = 1): Pt => [x + dir * u * k, y + v * k - up * l], el = at(11, -9, 0.5), wr = at(25, -25), ends = [at(46, 4, 0.2), at(36, 17, 0), at(23, 19, 0), at(8, 15, 0)], rimmed: Pt[] = [[x, y], el, wr, at(39, -16, 0.9)]
      ends.forEach((a, i) => { rimmed.push(a); const n = ends[i + 1]; if (n) rimmed.push([(a[0] + n[0]) / 2 * 0.8 + wr[0] * 0.2, (a[1] + n[1]) / 2 * 0.8 + wr[1] * 0.2]) })
      q.poly(rimmed, (a, b) => { const u = (a - x) * dir / k, v = (b - y) / k; return lit(u + ((a + b) % 2) * 4 < 15 - v * 0.2 && v > -3 ? hex('#85545a') : (u * 1.2 - v * 0.5 + 60) % 15 < 5 ? pale : skin, t) })
      for (const a of ends.slice(1, 3)) bar(q, wr, a, 2.4, lit(hide, t), 1)
      limb(q, curve([wr, at(39, -16, 0.9), ends[0]], 6), 3.6, lit(dark, t), 1.4); limb(q, [[x, y], el, wr], 6, lit(hide, t), 4.4); q.line(x, y - 2, el[0], el[1] - 2, lit(rim, t)); q.line(el[0], el[1] - 2, wr[0], wr[1] - 2, lit(rim, t)); q.line(wr[0], wr[1] - 2, at(39, -16, 0.9)[0], at(39, -16, 0.9)[1] - 2, lit(rim, t))
      limb(q, [wr, at(22, -29), at(18, -27), at(18, -23)], 3, lit(dark, t), 1)
    }
    const paw = (q: Pixels, x: number, f: number, t: number, w = 11) => { for (let i = 0; i < 3; i++) { const u = x - w / 2 + 1.5 + (i * (w - 3)) / 2; q.ellipse(u, f - 5, 2.6, 2.6, lit(rim, t * 0.85)); q.poly([[u - 1.6, f - 5], [u + 1.8, f - 5], [u + (side ? 2 : 0), f + 0.5]], lit(claw, t)) } }
    const tail = (q: Pixels, at: Pt[], wide: number, out: number) => { const c = curve(at, 6); c.forEach((a, i) => { const n = c[i + 1], r = wide * (1 - i / c.length); if (!n || i % 2) return; const l = Math.hypot(n[0] - a[0], n[1] - a[1]) || 1; spike(q, a[0], a[1], out * ((n[1] - a[1]) / l) * (r * 0.5 + 4) + 1, -out * ((n[0] - a[0]) / l) * (r * 0.5 + 4), 3.6, i > c.length * 0.35 ? red : dark) }); limb(q, c, wide, (x, y) => ((x + y * 2) % 7 < 2 ? dark : hide), 1.4) }
    if (side) {
      before(p, q => wing(q, 54, 34 + d, 1, 0.84, 0.62))
      before(p, q => tail(q, [[34, 48 + d], [20, 52 + d], [9, 60 + s], [8, 71 + s], [18, 77], [32, 76 - s], [44, 70 - s * 2]], 9, 1))
      before(p, q => { limb(q, [[40, 48 + d], [36 - s * 3, 62], [31 - s * 5, 76]], 9, lit(hide, 0.65), 6); paw(q, 33 - s * 5, foot - (s > 0 ? 2 : 0), 0.7) }); before(p, q => { limb(q, [[66, 46 + d], [64 + s * 3, 60], [70 + s * 5, 75]], 8, lit(hide, 0.65), 6); paw(q, 72 + s * 5, foot - (s < 0 ? 2 : 0), 0.7) })
      before(p, q => { for (const [x, y, dx, dy] of [[34, 38, -5, -6], [42, 31, -4, -9], [50, 27, -3, -12], [58, 25, 0, -14], [66, 26, 2, -11]]) spike(q, x, y + d, dx, dy, 7); q.ellipse(46, 43 + d, 17, 12, rough(hide, 46, 43 + d, 17, 12)); q.ellipse(60, 37 + d, 14, 13, rough(hide, 60, 37 + d, 14, 13)); q.poly([[46, 51 + d], [62, 48 + d], [70, 42 + d], [66, 51 + d], [54, 55 + d]], hex('#a83e38')); q.line(52, 53 + d, 64, 49 + d, red) })
      // The neck arches over and down, plates along it, to the head.
      before(p, q => { for (const [x, y, dx, dy] of [[70, 28, 4, -10], [77, 33, 6, -8]]) spike(q, x, y + d, dx, dy, 7); limb(q, curve([[62, 34 + d], [72, 33 + d], [79, 41 + d]], 5), 15, rough(brown, 72, 36 + d, 12, 9), 11) })
      before(p, q => { const y = d + s * 0.5, o: Pt = [80, 42 + y]
        q.poly([[o[0] - 2, o[1] + 6], [o[0] + 4, o[1] + 5], [o[0] + 17, o[1] + 13], [o[0] + 18, o[1] + 16], [o[0] + 12, o[1] + 19], [o[0] + 2, o[1] + 13]], dark); q.poly([[o[0] + 2, o[1] + 4], [o[0] + 20, o[1] + 5], [o[0] + 15, o[1] + 14], [o[0] + 5, o[1] + 10]], (x, b) => (x < o[0] + 9 ? sun : (x + b + step) % 3 ? hot : sun))
        spike(q, o[0] - 1, o[1] - 2, -11, -8, 5); spike(q, o[0] + 3, o[1] - 4, -6, -11, 5); spike(q, o[0] - 2, o[1] + 5, -9, 2, 4)
        q.poly([[o[0] - 5, o[1] - 5], [o[0] + 5, o[1] - 7], [o[0] + 14, o[1] - 2], [o[0] + 22, o[1] + 1], [o[0] + 22, o[1] + 6], [o[0] + 8, o[1] + 5], [o[0] - 3, o[1] + 7]], rough(brown, o[0] + 7, o[1], 13, 7)); q.line(o[0] + 2, o[1] - 5, o[0] + 20, o[1] + 1, lit(red, 0.9)); q.rect(o[0] + 7, o[1] - 2, 4, 2, sun); q.rect(o[0] + 9, o[1] - 2, 1, 2, WHITE); q.line(o[0] + 5, o[1] - 4, o[0] + 11, o[1] - 3, dark); q.set(o[0] + 20, o[1] + 2, dark)
        for (const u of [9, 13, 17, 20]) q.rect(o[0] + u, o[1] + 5, 1, 3, bone); for (const [u, v] of [[9, 10], [13, 12], [16, 12]]) q.rect(o[0] + u, o[1] + v - 1, 1, 2, bone) })
      before(p, q => { limb(q, [[42, 47 + d], [45 + s * 3, 62], [39 + s * 5, 76]], 12, rough(hide, 42, 56, 7, 14), 7); paw(q, 42 + s * 5, foot - (s < 0 ? 2 : 0), 1, 13) })
      before(p, q => { spike(q, 57, 40 + d, -10, -4, 7); limb(q, [[62, 42 + d], [56 - s * 3, 52 + d], [61 - s * 5, 75]], 11, rough(brown, 59, 54, 7, 16), 7); paw(q, 64 - s * 5, foot - (s > 0 ? 2 : 0), 1, 13) })
      before(p, q => wing(q, 50, 35 + d, -1, 0.98, 1)); return
    }
    const wings = () => { before(p, q => wing(q, cx - 7, 36 + d, -1, 0.95, back ? 0.85 : 1)); before(p, q => wing(q, cx + 7, 36 + d, 1, 0.95, back ? 1 : 0.85)) }
    const fore = (dir: number, lift: number, t: number) => before(p, q => { const f = foot - 5 - lift; spike(q, cx + dir * 21, 41 + d, dir * 7, -8, 7); limb(q, [[cx + dir * 10, 41 + d], [cx + dir * 21, 44 + d], [cx + dir * 21, 58], [cx + dir * 23, f - 7]], 11, rough(lit(dir < 0 ? brown : hide, t), cx + dir * 21, 54, 7, 16), 7.5); paw(q, cx + dir * 23, f, t, 14) })
    if (back) {
      fore(-1, s > 0 ? 3 : 0, 0.7); fore(1, s < 0 ? 3 : 0, 0.7)
      for (const dir of [-1, 1]) before(p, q => { const l = dir * s > 0 ? 3 : 0; limb(q, [[cx + dir * 9, 54 + d], [cx + dir * 13, 64], [cx + dir * 12, foot - 7 - l]], 12, rough(hide, cx + dir * 11, 62, 8, 12), 8); paw(q, cx + dir * 12, foot - l, 1, 13) })
      before(p, q => { for (const dir of [-1, 1]) spike(q, cx + dir * 5, 24 + d, dir * 7, -8, 5); q.ellipse(cx, 28 + d, 9, 7, rough(brown, cx, 28 + d, 9, 7)); q.ellipse(cx, 42 + d, 15, 16, rough(hide, cx, 42 + d, 15, 16)) })
      wings(); before(p, q => tail(q, [[cx, 52 + d], [cx + 2, 64], [cx - 6 + s, 73], [cx - 20, 77 - s], [cx - 32, 72 - s * 2]], 10, -1))
      for (const [v, w, h] of [[56, 6, 7], [48, 8, 9], [40, 9, 11], [32, 8, 11], [24, 6, 8]].reverse()) before(p, q => { q.poly([[cx - w / 2, v + d], [cx + 0.5, v - h + d], [cx + w / 2 + 1, v + d]], dark); q.line(cx - w / 2 + 1, v - 1 + d, cx, v - h + 1 + d, rim) }); return
    }
    wings()
    for (const dir of [-1, 1]) before(p, q => { limb(q, [[cx + dir * 8, 54 + d], [cx + dir * 12, 64], [cx + dir * 10, 72]], 9, lit(hide, 0.55), 7); paw(q, cx + dir * 10, 77, 0.55, 11) })
    before(p, q => { for (const [u, v, dx, dy, w] of [[-15, 32, -5, -8, 6], [-9, 27, -3, -12, 7], [11, 28, 3, -11, 7], [16, 33, 5, -7, 6], [1, 25, 0, -15, 8]]) spike(q, cx + u, v + d, dx, dy, w); q.ellipse(cx, 42 + d, 18, 16, rough(hide, cx, 42 + d, 18, 16)); q.ellipse(cx, 54 + d, 10, 8, hex('#a83e38')) })
    fore(-1, s > 0 ? 3 : 0, 1); fore(1, s < 0 ? 3 : 0, 0.9)
    before(p, q => tail(q, [[cx - 36, 64 + s], [cx - 37, 73 + s], [cx - 26, 79], [cx - 6, 80], [cx + 14, 77 - s], [cx + 31, 70 - s * 2]], 7.5, 1))
    // The head, low in front of all the rest, and what burns in it.
    before(p, q => { const x = cx + 0.5, y = 36 + d + s * 0.5
      for (const dir of [-1, 1]) { spike(q, x + dir * 7, y + 5, dir * 12, -11, 6); spike(q, x + dir * 9, y + 11, dir * 9, -3, 5); spike(q, x + dir * 8, y + 17, dir * 7, 3, 4) }
      q.poly([[x - 9, y + 17], [x + 9, y + 17], [x + 6, y + 31], [x, y + 36], [x - 6, y + 31]], dark); q.poly([[x - 7, y + 15], [x + 7, y + 15], [x + 5, y + 28], [x, y + 32], [x - 5, y + 28]], (a, b) => (b < y + 21 && Math.abs(a - x) < 4 ? hex('#fff0a8') : b < y + 25 && Math.abs(a - x) < 5 ? sun : hot))
      q.poly([[x - 7, y], [x + 7, y], [x + 11, y + 8], [x + 8, y + 18], [x + 4, y + 17], [x, y + 19], [x - 4, y + 17], [x - 8, y + 18], [x - 11, y + 8]], rough(brown, x, y + 8, 11, 10))
      for (const [v, w] of [[-2, 7], [3, 6], [8, 4]]) q.poly([[x - w / 2, y + v + 4], [x, y + v - 2], [x + w / 2, y + v + 4]], v < 0 ? rim : hex('#5d5868'))
      for (const dir of [-1, 1]) { q.poly([[x + dir * 3, y + 11], [x + dir * 9, y + 7], [x + dir * 8, y + 11]], sun); q.rect(x + dir * 6 - 0.5, y + 9, 1, 2, WHITE); q.line(x + dir * 2, y + 9, x + dir * 10, y + 5, dark); q.rect(x + dir * 2 - 0.5, y + 15, 1, 1, dark); q.rect(x + dir * 7 - 0.5, y + 17, 1, 4, bone); q.rect(x + dir * 4 - 0.5, y + 17, 1, 3, bone); q.rect(x + dir * 3 - 0.5, y + 27, 1, 3, bone); q.rect(x + dir * 5 - 0.5, y + 25, 1, 2, bone) } })
  }, spark(p, view, step) {
    if (view === 'back') return
    const [x, y] = view === 'side' ? [102, 54] : [54, 70]
    for (let i = 0; i < 6; i++) { const t = (step + i * 1.7) % 4; p.set(x + Math.sin(i * 2.3) * (view === 'side' ? 3 : 11) + (view === 'side' ? t * 0.5 : 0), y - i * 2 - t * 2 + 6, t < 2 ? hex('#ffc04a') : hex('#ff5a24')) }
  } },

  /** A hill that walks: pale and mossy above, brown as bark below, the neck reared up like a tower; a head grown over with leaves, two little white horns, and two great ones that sweep back and up, dripping moss. Red birds live about it. */
  elderGargaroth: { w: 96, h: 96, body: 36, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', cx = 48, foot = 94, s = legs(step), d = sink(step)
    const stone = hex('#c3c7b4'), ash = hex('#959b88'), bark = hex('#7b6a4c'), deep = hex('#4d4030'), moss = hex('#b3bb62'), leaf = hex('#7f9440'), shade = hex('#56692f'), ivory = hex('#f1eedd'), strand = hex('#d5d8c0')
    // Pale where the sky lights it, and bark where it doesn't.
    const skin = (x0: number, w: number, top: number, low: number, t = 1): Fill => (x, y) => { const v = (y - top) / (low - top) + ((x - x0) / w - 0.4) * 0.5 + (((x * 5 + y * 3) % 11) - 5) * 0.012; return lit(v < 0.2 ? stone : v < 0.48 ? ash : v < 0.72 ? mix(ash, bark, 0.65) : v < 1 ? bark : deep, t) }
    const tuft = (q: Pixels, x: number, y: number, r: number) => { for (const [u, v, k] of [[-0.8, 0.3, 0.7], [0.8, 0.35, 0.7], [0, -0.3, 0.9], [0.1, 0.4, 0.8]]) q.ellipse(x + u * r, y + v * r, r * k, r * k * 0.85, leaf); q.ellipse(x - r * 0.2, y - r * 0.55, r * 0.6, r * 0.45, moss); q.rect(x + r * 0.5, y + r * 0.4, 2, 1, shade); q.rect(x - r * 0.7, y + r * 0.5, 2, 1, shade) }
    const drips = (q: Pixels, pts: [number, number, number][]) => { for (const [x, y, l] of pts) { const sway = (Math.round(x) + step) % 4 === 0 ? 1 : 0; q.rect(x, y, 2, l * 0.6, strand); q.rect(x + sway, y + l * 0.6, 1, l * 0.4, lit(strand, 0.85)) } }
    // A great horn: thick as a trunk, leaves growing along the inside of its curve.
    const horn = (q: Pixels, at: Pt[], wide: number, t: number, grow: Pt[]) => { const c = curve(at, 6); drips(q, [3, 7, 11].map((i): [number, number, number] => [c[i][0], c[i][1] + wide * 0.3, 4 + (i % 3) * 2])); for (const [x, y] of grow) tuft(q, x, y, 2.4); limb(q, c, wide, lit(ash, t), wide * 0.5); limb(q, c.map(([x, y]): Pt => [x - 0.6, y - 0.8]), wide * 0.66, lit(stone, t), wide * 0.3) }
    const leg = (q: Pixels, a: Pt, k: Pt, f: Pt, wide: number, t: number) => { limb(q, [a, k, [f[0], f[1] - 5]], wide, skin(a[0] - wide, wide * 2.6, a[1] - 22, f[1] + 4, t), wide * 0.86); q.poly([[f[0] - wide * 0.55, f[1] - 6], [f[0] + wide * 0.5, f[1] - 6], [f[0] + wide * (side ? 0.85 : 0.62), f[1]], [f[0] - wide * 0.62, f[1]]], lit(bark, t)); for (const u of side ? [0.1, 0.45, 0.75] : [-0.45, 0, 0.4]) q.rect(f[0] + u * wide - 1, f[1] - 3, 2, 3, lit(strand, t * 0.9)) }
    const curl = (q: Pixels, x: number, y: number, dir: number, k = 1) => limb(q, curve([[x, y], [x - dir * 4 * k, y - 4 * k], [x - dir * 3 * k, y - 9 * k], [x + dir * 3 * k, y - 11 * k]], 4), 3, ivory, 1.2)
    if (side) {
      const l = (n: number) => (n > 0 ? 3 : 0)
      before(p, q => leg(q, [36, 62 + d], [38 - s * 3, 76], [34 - s * 6, foot - l(-s)], 12, 0.62)); before(p, q => leg(q, [68, 58 + d], [72 + s * 4, 74], [70 + s * 6, foot - l(s)], 12, 0.62))
      before(p, q => horn(q, [[62, 27 + d], [47, 28 + d], [34, 20 + d], [30, 7 + d]], 9, 0.85, [[40, 18 + d], [36, 10 + d], [47, 22 + d]]))
      before(p, q => { const f = skin(14, 72, 30 + d, 78 + d); q.ellipse(36, 58 + d, 24, 18, f); q.poly([[30, 42 + d], [50, 34 + d], [60, 22 + d], [72, 20 + d], [80, 34 + d], [80, 54 + d], [76, 68 + d], [56, 74 + d], [34, 72 + d]], f); for (const [x, y] of [[21, 47], [28, 44], [36, 43], [44, 44]]) tuft(q, x, y + d, 3.2) })
      // The curtain of moss down its chest.
      before(p, q => drips(q, [[72, 32 + d, 14], [75, 36 + d, 18], [78, 34 + d, 22], [80, 42 + d, 16], [73, 50 + d, 12]]))
      before(p, q => horn(q, [[69, 25 + d], [52, 35 + d], [31, 35 + d], [15, 27 + d], [10, 12 + d]], 11, 1, [[21, 23 + d], [16, 15 + d], [31, 29 + d]]))
      before(p, q => { curl(q, 60, 14 + d, 1, 0.8) })
      before(p, q => { q.poly([[74, 23 + d], [79, 22 + d], [86, 33 + d], [84, 34 + d]], ash); q.poly([[58, 18 + d], [66, 11 + d], [78, 10 + d], [88, 8 + d], [91, 12 + d], [89, 16 + d], [80, 20 + d], [88, 21 + d], [86, 25 + d], [76, 27 + d], [64, 28 + d], [58, 25 + d]], skin(58, 60, 6 + d, 38 + d)); q.poly([[80, 18 + d], [89, 17 + d], [87, 21 + d], [80, 21 + d]], deep); q.rect(86, 17 + d, 1, 2, ivory); q.rect(83, 18 + d, 1, 2, ivory); q.rect(88, 10 + d, 1, 1, deep); q.rect(74, 14 + d, 4, 3, INK); q.rect(75, 14 + d, 1, 1, WHITE); q.rect(74, 13 + d, 5, 1, ash); for (const [x, y, r] of [[60, 16, 3.4], [66, 12, 3.6], [72, 10, 3], [84, 6, 3.2]]) tuft(q, x, y + d, r); drips(q, [[66, 26 + d, 7], [71, 27 + d, 9], [77, 25 + d, 6]]) })
      before(p, q => curl(q, 70, 13 + d, 1, 0.9))
      before(p, q => { leg(q, [27, 62 + d], [30 + s * 3, 76], [24 + s * 6, foot - l(s)], 15, 1); q.ellipse(27, 62 + d, 14, 15, skin(12, 46, 42 + d, 84)) }); before(p, q => leg(q, [64, 62 + d], [67 - s * 3, 76], [64 - s * 6, foot - l(-s)], 14, 1)); return
    }
    const fl = s > 0 ? 4 : 0, fr = s < 0 ? 4 : 0
    const head = () => {
      for (const dir of [-1, 1]) before(p, q => horn(q, [[cx + dir * 7, 24 + d], [cx + dir * 20, 32 + d], [cx + dir * 35, 27 + d], [cx + dir * 39, 10 + d]], 11, dir < 0 ? 1 : 0.88, [[cx + dir * 30, 22 + d], [cx + dir * 34, 14 + d], [cx + dir * 21, 27 + d]]))
      for (const dir of [-1, 1]) before(p, q => curl(q, cx + dir * 7, 13 + d, -dir, 0.8))
      before(p, q => {
        q.ellipse(cx, 19 + d, 11, 10, skin(cx - 11, 40, 8 + d, 44 + d)); for (const [u, v, r] of [[-7, 12, 3.4], [6, 12, 3.4], [0, 9, 4]]) tuft(q, cx + u, v + d, r); if (back) { for (const [u, v, r] of [[-5, 18, 3.4], [5, 18, 3.4], [0, 23, 3.2]]) tuft(q, cx + u, v + d, r); return }
        q.ellipse(cx, 24 + d, 8, 6, stone); q.rect(cx - 3, 21 + d, 1, 2, deep); q.rect(cx + 2, 21 + d, 1, 2, deep); q.rect(cx - 6, 26 + d, 12, 2, deep); q.rect(cx - 5, 26 + d, 1, 1, ivory); q.rect(cx + 4, 26 + d, 1, 1, ivory); for (const u of [-8, 6]) { q.rect(cx + u, 17 + d, 2, 3, INK); q.set(cx + u, 17 + d, WHITE); q.rect(cx + u - (u < 0 ? 1 : 0), 15 + d, 3, 1, ash) }
        for (const dir of [-1, 1]) q.poly([[cx + dir * 4, 28 + d], [cx + dir * 7, 27 + d], [cx + dir * 8, 36 + d]], ash); tuft(q, cx, 18 + d, 2.6)
      })
    }
    const trunk = (q: Pixels) => { const f = skin(cx - 26, 60, 32 + d, 84 + d); q.ellipse(cx, 58 + d, 25, 21, f); q.poly([[cx - 16, 46 + d], [cx - 9, 24 + d], [cx + 9, 24 + d], [cx + 16, 46 + d]], f) }
    if (back) {
      for (const [dir, l] of [[-1, fr], [1, fl]]) before(p, q => leg(q, [cx + dir * 13, 64 + d], [cx + dir * 15, 76], [cx + dir * 14, foot - 3 - l], 12, 0.62))
      head(); before(p, q => { trunk(q); for (const [u, v] of [[-9, 40], [0, 37], [8, 40], [-15, 46], [14, 46], [-4, 45], [5, 47], [-7, 31], [6, 32], [0, 35], [-5, 26], [5, 26], [0, 28]]) tuft(q, cx + u, v + d, 3.4) })
      for (const [dir, l] of [[-1, fl], [1, fr]]) before(p, q => { leg(q, [cx + dir * 15, 66 + d], [cx + dir * 17, 76], [cx + dir * 16, foot - l], 15, 1); q.ellipse(cx + dir * 15, 66 + d, 12, 13, skin(cx + dir * 15 - 14, 46, 46 + d, 88)) }); return
    }
    for (const dir of [-1, 1]) before(p, q => leg(q, [cx + dir * 10, 66 + d], [cx + dir * 11, 76], [cx + dir * 10, foot - 3], 12, 0.58))
    before(p, trunk); for (const [dir, l] of [[-1, fl], [1, fr]]) before(p, q => leg(q, [cx + dir * 18, 58 + d], [cx + dir * 20, 74], [cx + dir * 19, foot - l], 15, dir < 0 ? 1 : 0.9))
    before(p, q => { for (const [u, v] of [[-19, 44], [18, 44], [-14, 41]]) tuft(q, cx + u, v + d, 3) })
    before(p, q => drips(q, [[-10, 34, 16], [-6, 36, 24], [-2, 36, 30], [2, 36, 27], [6, 36, 22], [9, 34, 15]].map(([u, v, l]): [number, number, number] => [cx + u, v + d, l]))); head()
  }, spark(p, view, step) {
    const red = hex('#d92f2c'), dim = hex('#8f1c24'), e = view === 'back' ? -1 : 1, at: Pt[] = view === 'side' ? [[44, 12], [88, 46]] : [[22, 8], [78, 46]]
    at.forEach(([x0, y0], i) => { const a = (step / 4 + i * 0.4) * 6.283, x = (e < 0 ? 96 - x0 : x0) + Math.cos(a) * 3, y = y0 + Math.sin(a) * 2, up = (step + i) % 2; p.rect(x, y, 4, 2, red); p.rect(x + 4, y - 1, 2, 2, red); p.set(x + 6, y, hex('#f0c060')); p.line(x - 1, y + 1, x - 5, y + 3, dim); p.line(x + 1, y, x - 1, up ? y - 3 : y + 3, red, 2) })
  } },
} satisfies Record<string, Beast>
