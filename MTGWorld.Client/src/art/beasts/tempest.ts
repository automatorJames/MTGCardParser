import { type Fill, hex, lit, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, EMBER, FLAME, INK, IRON, legs, orb, sink, slab, STEEL, WHITE } from './tools.ts'

type Pt = [number, number]

/** A tapering, bending thing through several points, round all along: as thick as asked at each. */
const taper = (p: Pixels, at: [number, number, number][], f: Fill) => at.forEach(([x, y, r], i) => {
  const [u, v, q] = at[i - 1] ?? [x, y, r], n = Math.max(1, Math.ceil(Math.hypot(x - u, y - v)))
  for (let k = 0; k <= n; k++) { const t = k / n; p.ellipse(u + (x - u) * t, v + (y - v) * t, q + (r - q) * t, q + (r - q) * t, f) }
})
/** A bent stroke from one point to another, drawn toward a third. */
const bow = (p: Pixels, a: Pt, by: Pt, b: Pt, wide: number, f: Fill) => {
  const n = Math.ceil(Math.hypot(b[0] - a[0], b[1] - a[1]) * 1.3)
  for (let i = 0; i <= n; i++) { const t = i / n, w = Math.max(1, Math.round(wide * (1 - t * t * 0.7))); p.rect(Math.round((1 - t) ** 2 * a[0] + 2 * t * (1 - t) * by[0] + t * t * b[0]), Math.round((1 - t) ** 2 * a[1] + 2 * t * (1 - t) * by[1] + t * t * b[1]), w, w, f) }
}
/** What a fill comes to at one pixel. */
const shade = (f: Fill, x: number, y: number) => (typeof f === 'function' ? f(x, y) : f)
/** Something in front of what is painted already, with a dark edge where the two meet to tell them apart. */
const before = (p: Pixels, draw: (q: Pixels) => void) => {
  const q = new Pixels(p.w, p.h), own = new Pixels(p.w, p.h)
  draw(q); own.data.set(q.data); q.outline()
  for (let y = 0; y < q.h; y++) for (let x = 0; x < q.w; x++) if (own.solid(x, y) || (q.solid(x, y) && p.solid(x, y))) { const k = (y * q.w + x) * 4; p.set(x, y, [q.data[k], q.data[k + 1], q.data[k + 2]]) }
}

/** Where the Fanatic's fuse burns, by view and step. */
const fuse = (view: string, step: number): Pt => { const d = sink(step); return view === 'side' ? [45, 23 + d] : view === 'back' ? [39, 22 + d] : [8, 21 + d] }
/** Where the Rider holds the wind. */
const gale = (view: string, step: number): Pt => { const d = step === 1 ? 1 : step === 3 ? -1 : 0; return view === 'side' ? [50, 36 + d] : [31, 39 + d] }

/** Tempest. */
export const TEMPEST = {
  /** A stern angel in black, with a high tail of hair and great plum wings, all quills, that curl where they begin. */
  selenia: { w: 68, h: 56, body: 34, flies: true, paint(p, view, step) {
    const cx = 34, foot = 54, s = legs(step), d = sink(step), back = view === 'back', side = view === 'side', up = step === 1 ? 7 : step === 3 ? -6 : step === 2 ? 2 : 0
    const plum = hex('#8a5a86'), deep = hex('#55345f'), bone = hex('#c39ab4'), skin = hex('#dca884'), brown = hex('#5a3830'), bronze = hex('#a87848'), black = hex('#2e2836'), skirt = hex('#4c465c'), trim = hex('#9a86a8'), top = 25
    const wing = (q: Pixels, dir: number, x: number, y: number, k: number, tone: number) => {
      const end = (i: number): Pt => { const a = ((side ? 52 : 62) - i * (side ? 13 : 14) + up * 0.7) * Math.PI / 180, n = i < 5 ? 25 + 4.5 * Math.sin((i + 0.6) * 0.7) : 34 - i * 2.2; return [x + dir * Math.cos(a) * n * k, y - Math.sin(a) * n] }
      for (let i = 8; i >= 0; i--) { const e = end(i), by: Pt = [x + dir * (6 + i) * k, y - 15 + i * 2.1 - up * 0.4]; bow(q, [x + dir * i * 0.4, y - 1 + i * 0.7], by, e, 5, lit(i % 2 ? deep : plum, tone)); if (!(i % 2)) bow(q, [x + dir * i * 0.4, y - 1 + i * 0.7], by, [e[0] - dir * 2, e[1]], 1, lit(bone, tone)) }
      const c: Pt = [x + dir * 11 * k, y + 1 - up * 0.3]
      for (const [u, v] of [[-2, 1], [-2, 0], [-1, -1], [0, -2], [1, -2], [2, -1], [2, 0], [1, 1], [0, 1], [0, 0]]) q.set(Math.round(c[0]) + dir * u, Math.round(c[1]) + v, lit(bronze, 1.3 * tone))
    }
    const tail = (q: Pixels, x: number, y: number, dir: number) => { bow(q, [x, y], [x + dir * 9, y - 6], [x + dir * 9, y + 12 + s * 2], 5, brown); bow(q, [x + 1, y], [x + 1 + dir * 7, y - 4], [x + dir * 8, y + 10 + s * 2], 1, lit(brown, 1.35)) }
    const sword = (x: number, y: number, lean: number) => { p.line(x, y, x + lean, foot - 2, STEEL, 2); p.line(x + 1, y, x + lean + 1, foot - 3, IRON); p.rect(x - 2, y, 6, 2, bronze); p.rect(x, y - 4, 2, 3, brown); p.set(x, y - 5, bronze) }
    if (side) {
      const x = cx + 4
      wing(p, -1, x - 2, top + 5, 0.72, 0.7)
      p.rect(x - 1 - s, foot - 4, 3, 4, lit(black, 0.8)); p.rect(x + 1 + s, foot - 5, 3, 4, black)
      p.poly([[x - 3, top + 10], [x + 4, top + 10], [x + 6 + s, foot - 4], [x + 1, foot - 5], [x - 9 - d * 2, foot - 2 - d]], (a, b) => (((a - x) * 3 + (b - top) * 0.7) % 9 < -4 ? lit(skirt, 1.25) : a < x - 2 ? lit(skirt, 0.75) : skirt))
      p.poly([[x - 3, top], [x + 3, top], [x + 5, top + 4], [x + 3, top + 11], [x - 3, top + 11]], slab(black, x - 3, 8)); p.rect(x + 1, top + 1, 4, 1, trim); p.rect(x - 3, top + 10, 7, 1, bronze); p.rect(x - 2, top - 1, 4, 3, skin)
      tail(p, x - 4, 10 + d, -1)
      p.rect(x - 3, 13, 7, 10, skin); p.rect(x - 4, 14, 9, 7, skin); p.rect(x + 4, 17, 2, 2, skin); p.rect(x - 4, 12, 5, 8, brown); p.rect(x - 4, 19, 3, 3, brown); p.rect(x - 3, 12, 8, 3, bronze); p.rect(x + 3, 11, 2, 2, bronze); p.rect(x - 2, 9, 4, 4, bronze); p.rect(x - 3, 12, 8, 1, lit(bronze, 1.3))
      p.rect(x + 2, 16, 3, 1, brown); p.rect(x + 3, 17, 1, 2, INK); p.rect(x + 3, 20, 2, 1, hex('#6d2f52'))
      wing(p, -1, x - 3, top + 5, 0.98, 1)
      before(p, q => { taper(q, [[x, top + 3, 2.2], [x + 1 + s, top + 9, 1.8], [x + 4 + s, top + 14, 1.6]], skin); taper(q, [[x + 2 + s, top + 10, 1.9], [x + 4 + s, top + 13, 1.9]], black) })
      sword(x + 5 + s, top + 17, 3); p.rect(x + 4 + s, top + 14, 3, 3, skin)
      return
    }
    if (!back) { wing(p, -1, cx - 3, top + 4, 1, 1); wing(p, 1, cx + 2, top + 4, 1, 0.84) }
    p.rect(cx - 4, foot - 5 - (s > 0 ? 1 : 0), 3, 5, black); p.rect(cx + 1, foot - 5 - (s < 0 ? 1 : 0), 3, 5, lit(black, 0.8))
    p.poly([[cx - 4, top + 10], [cx + 4, top + 10], [cx + 9 + s * 2, foot - 3], [cx + 3, foot - 5], [cx - 4, foot - 4], [cx - 9 + s * 2, foot - 2]], (a, b) => { const t = (a - cx) / (b - top + 1) * 30; return t > 9 ? lit(skirt, 0.72) : Math.round(t) % 6 === 0 ? lit(skirt, 1.3) : skirt })
    if (!back) { p.poly([[cx - 1, top + 14], [cx + 2, top + 14], [cx + 3, foot - 4], [cx - 3, foot - 4]], black); p.rect(cx - 2, foot - 11, 4, 1, bronze) }
    p.poly([[cx - 6, top], [cx + 6, top], [cx + 4, top + 11], [cx - 4, top + 11]], slab(black, cx - 6, 12)); p.rect(cx - 4, top + 10, 8, 2, bronze)
    if (!back) {
      p.rect(cx - 5, top, 10, 2, skin); p.rect(cx - 2, top - 3, 4, 4, lit(skin, 0.8)); p.rect(cx - 5, top + 2, 4, 1, trim); p.rect(cx + 1, top + 2, 4, 1, trim); p.set(cx - 1, top + 3, trim); p.set(cx, top + 3, trim)
      p.line(cx - 4, top + 5, cx - 1, top + 7, trim); p.line(cx + 3, top + 5, cx, top + 7, trim); p.rect(cx - 1, top + 5, 2, 5, lit(black, 1.35))
    }
    const arm = (e: number, n: number, tone: number) => { taper(p, [[cx + e * 7, top + 2, 2.2], [cx + e * 9, top + 8, 1.8], [cx + e * 10, top + 13 + n, 1.6]], lit(skin, tone)); taper(p, [[cx + e * 9, top + 9, 2], [cx + e * 10, top + 12 + n, 2]], lit(black, tone)); p.rect(cx + e * 10 - 1, top + 14 + n, 3, 3, lit(skin, tone)) }
    if (back) { wing(p, -1, cx - 2, top + 4, 1, 1); wing(p, 1, cx + 1, top + 4, 1, 0.84); p.poly([[cx - 3, top], [cx + 3, top], [cx + 4, top + 10], [cx - 4, top + 10]], slab(black, cx - 4, 8)); p.rect(cx - 4, top + 10, 8, 2, bronze); for (let i = 0; i < 4; i++) p.rect(cx - 1, top + 2 + i * 2, 2, 1, trim) }
    arm(-1, s, back ? 0.84 : 1); arm(1, -s, back ? 1 : 0.84)
    const h = back ? 1 : -1; sword(cx + h * 10, top + 17 - h * s, h * 3)
    if (!back) tail(p, cx + 1, 9 + d, 1)
    p.rect(cx - 4, 13, 8, 10, skin); p.rect(cx - 5, 14, 10, 7, skin); p.rect(cx + 3, 14, 2, 7, lit(skin, 0.8)); p.rect(cx - 3, 23, 6, 1, lit(skin, 0.85))
    if (back) { p.rect(cx - 5, 12, 10, 9, brown); p.rect(cx - 4, 21, 8, 2, brown); p.rect(cx - 5, 14, 10, 1, bronze); p.rect(cx - 2, 8, 4, 5, bronze); tail(p, cx - 1, 9 + d, 1); return }
    p.rect(cx - 5, 12, 10, 3, bronze); p.rect(cx - 4, 12, 7, 1, lit(bronze, 1.35)); p.rect(cx - 1, 14, 2, 2, bronze); p.rect(cx - 2, 8, 4, 5, bronze); p.rect(cx - 2, 8, 1, 4, lit(bronze, 1.35)); p.rect(cx - 6, 14, 1, 6, brown); p.rect(cx + 5, 14, 1, 6, brown)
    p.line(cx - 4, 16, cx - 2, 17, brown); p.line(cx + 3, 16, cx + 1, 17, brown); p.rect(cx - 3, 18, 1, 2, INK); p.rect(cx + 2, 18, 1, 2, INK); p.set(cx - 4, 18, WHITE); p.set(cx + 3, 18, WHITE); p.rect(cx - 1, 21, 2, 1, hex('#6d2f52'))
  } },

  /** A pale bald spirit of cloud from the waist on, its long tail curled about it, frowning over a ball of wind in its hands. */
  tradewindRider: { w: 64, h: 50, body: 32, flies: true, glow: 0.22, paint(p, view, step) {
    const s = legs(step), d = s, back = view === 'back', side = view === 'side'
    const pale = hex('#d3e2f0'), cloud = hex('#b4c6e2'), haze = hex('#8b9cc8'), dusk = hex('#6b74ac'), violet = hex('#b79af0')
    const puff = (q: Pixels, x: number, y: number, r: number, f = cloud) => orb(q, x, y, r, r, f)
    const trail = (at: [number, number, number][]) => { taper(p, at, haze); taper(p, at.map(([x, y, r]) => [x - 0.6, y - r * 0.35, r * 0.6] as [number, number, number]), cloud); taper(p, at.map(([x, y, r]) => [x - 0.6, y - r * 0.6, r * 0.25] as [number, number, number]), WHITE) }
    const [gx, gy] = gale(view, step)
    if (side) {
      trail([[11, 24, 6], [8 - s * 0.6, 31, 4.5], [12 - s, 38, 3.4], [22, 43 + s, 2.6], [33, 44 - s, 2], [43, 46 + s, 1.2]])
      const hy = 19 + d
      taper(p, [[42, 24 + d, 3.2], [47, 30 + d, 2.4], [gx - 2, gy + 1, 2]], haze)
      taper(p, [[42, 23 + d, 7.5], [34, 17 + d * 0.6, 9], [24, 15, 8.6], [15, 19, 7.4]], (x, y) => (y < 10 + Math.abs(x - 28) * 0.35 ? WHITE : y > 21 + (x > 30 ? 3 : 0) ? haze : cloud))
      for (const [x, y, r] of [[13, 16, 4], [19, 11, 4], [27, 9, 4], [10, 23, 4], [20, 18, 3]]) puff(p, x, y + (x > 24 ? d * 0.5 : 0), r, x === 20 ? pale : cloud)
      p.line(33, 13 + d, 37, 19 + d, haze); p.line(28, 21, 32, 24, dusk); p.line(27, 18, 31, 20, dusk)
      before(p, q => { orb(q, 50, hy - 1, 6.6, 6.4, pale); q.poly([[48, hy + 2], [56, hy], [57, hy + 5], [53, hy + 8], [49, hy + 7]], pale); q.rect(56, hy + 1, 2, 2, pale); q.poly([[47, hy], [42, hy - 4], [46, hy + 4]], cloud) })
      p.line(52, hy - 3, 55, hy - 1, dusk, 1); p.rect(53, hy - 1, 2, 2, INK); p.set(53, hy - 1, violet); p.line(52, hy + 5, 55, hy + 4, dusk); p.set(51, hy + 4, dusk); p.line(48, hy - 6, 51, hy - 6, WHITE, 2); p.line(49, hy + 3, 49, hy + 5, haze)
      before(p, q => { taper(q, [[39, 23 + d, 4], [40, 31 + d, 3], [gx - 6, gy + 2, 2.4]], pale); q.rect(gx - 7, gy + 2, 8, 3, pale); q.rect(gx + 1, gy + 2, 3, 1, pale); q.rect(gx, gy + 4, 3, 1, pale); q.rect(gx - 4, gy + 5, 3, 1, pale) }); p.line(38, 27 + d, 39, 31 + d, haze)
      before(p, q => { orb(q, gx, gy - 1.5, 3.8, 3.8, violet); q.rect(gx - 2, gy - 4, 2, 2, WHITE) })
      return
    }
    const cx = 32, hy = back ? 13 + d : 20 + d
    const round = () => trail([[cx + 8, 18, 6], [cx + 19, 20, 5], [cx + 25 + s * 0.6, 27, 4], [cx + 23 + s, 36, 3.2], [cx + 13, 43 - s, 2.6], [cx, 46 + s * 0.5, 2], [cx - 12, 44 - s, 1.5], [cx - 20, 40 + s, 1]])
    if (back) {
      before(p, q => { orb(q, cx, hy - 1, 6.6, 6.2, pale); q.poly([[cx - 6, hy - 2], [cx - 12, hy - 5], [cx - 6, hy + 3]], cloud); q.poly([[cx + 6, hy - 2], [cx + 12, hy - 5], [cx + 6, hy + 3]], haze); q.rect(cx - 3, hy - 6, 3, 2, WHITE) })
      before(p, q => { for (const e of [-1, 1]) taper(q, [[cx + e * 11, 21 + d, 4], [cx + e * 14, 29 + d, 3], [cx + e * 9, 35 + d, 2.4]], e < 0 ? pale : cloud) })
      before(p, q => { q.ellipse(cx, 24 + d * 0.5, 13.5, 9.5, ball(cloud, cx, 24, 13, 10)); for (const [x, y, r] of [[-7, 18, 4.4], [1, 16, 5], [8, 19, 4.2], [-9, 25, 4], [9, 26, 4]]) puff(q, cx + x, y + d * 0.5, r) })
      p.line(cx - 1, 20, cx - 1, 27, haze, 2)
      before(p, q => { const at: [number, number, number][] = [[cx, 30, 8], [cx + 3, 36, 6], [cx + 11, 42, 4.4], [cx + 20, 42 + s, 3], [cx + 26, 36 + s, 2], [cx + 25, 29 + s * 2, 1]]; taper(q, at, haze); taper(q, at.map(([x, y, r]) => [x - 0.6, y - r * 0.35, r * 0.6] as [number, number, number]), cloud); puff(q, cx - 2, 28, 5, pale); puff(q, cx + 4, 33, 4) })
      return
    }
    round()
    for (const [x, y, r] of [[-8, 13, 4.6], [0, 10, 5.4], [8, 13, 4.6], [13, 18, 4], [-13, 18, 3.6]]) puff(p, cx + x, y + d * 0.4, r)
    before(p, q => { q.poly([[cx - 14, 23 + d], [cx - 10, 17 + d], [cx + 10, 17 + d], [cx + 14, 23 + d], [cx + 8, 33 + d], [cx - 8, 33 + d]], ball(pale, cx, 25, 14, 9)); q.line(cx - 6, 29 + d, cx - 1, 31 + d, haze); q.line(cx + 5, 29 + d, cx + 1, 31 + d, haze) })
    before(p, q => { for (const e of [-1, 1]) { taper(q, [[cx + e * 13, 22 + d, 4], [cx + e * 14, 30 + d, 3.2], [cx + e * 7, gy, 2.6]], e < 0 ? pale : cloud); q.poly([[cx + e * 8, gy - 2], [cx + e * 1, gy + 2], [cx + e * 2, gy + 5], [cx + e * 9, gy + 3]], e < 0 ? pale : cloud) } })
    before(p, q => { orb(q, gx, gy - 2.5, 4.8, 4.6, violet); q.rect(gx - 3, gy - 5, 2, 2, WHITE) }); for (const e of [-1, 1]) for (let i = 0; i < 2; i++) p.rect(cx + e * (4 + i) - 1, gy - 1 + i * 2, 2, 1, WHITE)
    before(p, q => {
      q.poly([[cx - 6, hy - 1], [cx - 13, hy - 5], [cx - 7, hy + 4]], cloud); q.poly([[cx + 6, hy - 1], [cx + 13, hy - 5], [cx + 7, hy + 4]], haze)
      orb(q, cx, hy - 2, 7.6, 6.8, pale); q.poly([[cx - 7, hy], [cx + 7, hy], [cx + 4, hy + 8], [cx - 4, hy + 8]], slab(pale, cx - 7, 14)); q.rect(cx - 4, hy - 8, 4, 2, WHITE)
    })
    p.line(cx - 5, hy - 2, cx - 2, hy, dusk); p.line(cx + 4, hy - 2, cx + 1, hy, dusk); p.rect(cx - 4, hy, 2, 2, INK); p.rect(cx + 2, hy, 2, 2, INK); p.set(cx - 3, hy, violet); p.set(cx + 2, hy, violet); p.rect(cx - 1, hy + 2, 2, 2, haze); p.rect(cx - 2, hy + 5, 4, 1, dusk); p.set(cx - 3, hy + 6, dusk); p.set(cx + 2, hy + 6, dusk); p.rect(cx - 2, hy - 5, 4, 1, haze)
  }, spark(p, view, step) {
    const [x, y] = gale(view, step), c = hex('#dccbff')
    if (view === 'back') return
    for (let i = 0; i < 4; i++) { const a = i * 1.57 + step * 0.8, r = 7 + (i + step) % 2; p.rect(x + Math.cos(a) * r, y - 2 + Math.sin(a) * r * 0.75, 1 + (i % 2), 1, c) }
  } },

  /** A rabbit gone very wrong: a great pale hunched back, a raw red face all teeth, and still the ears and the cotton tail. */
  kezzerdrix: { w: 66, h: 58, body: 33, paint(p, view, step) {
    const cx = 33, foot = 56, s = legs(step), d = sink(step), y = d + 8, back = view === 'back', side = view === 'side'
    const fur = hex('#cdbdb2'), dim = lit(fur, 0.68), red = hex('#b23a34'), gore = hex('#4c121c'), pink = hex('#e8958c'), eye = hex('#ffd23e'), claw = hex('#6a3a34'), puff = hex('#fbf5ec')
    const ear = (q: Pixels, a: Pt, b: Pt, tip: Pt, tone: number, open: boolean) => { taper(q, [[a[0], a[1], 2.2], [b[0], b[1], 3.3], [tip[0], tip[1], 1]], lit(fur, tone)); if (open) taper(q, [[a[0], a[1], 0.9], [b[0], b[1], 1.8], [b[0] + (tip[0] - b[0]) * 0.6, b[1] + (tip[1] - b[1]) * 0.6, 0.8]], lit(pink, tone)) }
    const hand = (q: Pixels, x: number, v: number, tone: number) => { q.ellipse(x, v, 3.2, 2.6, lit(fur, tone)); for (const i of [-1, 0, 1]) q.line(x + i * 2.4 - 0.5, v + 1, x + i * 3 - 0.5, foot - 1, lit(claw, tone * 1.1), 1) }
    const cotton = (q: Pixels, x: number, v: number, r: number) => { orb(q, x, v, r, r, puff); for (const [a, b] of [[-1, -0.3], [-0.6, 0.8], [0.3, 1], [0.9, 0.4], [0.5, -0.9], [-0.5, -0.95]]) q.rect(x + a * r - 0.5, v + b * r - 0.5, 2, 2, puff) }
    if (side) {
      const hop = s * 2
      // The far limbs, then the back, bent like a bridge.
      taper(p, [[25, 32 + y, 5], [31 - hop, 45, 3.4], [24 - hop, 53, 2.4]], dim); p.rect(23 - hop, foot - 3, 11, 3, dim)
      taper(p, [[45, 20 + y, 4], [47 - hop, 39, 3], [52 - hop * 1.5, 50, 2.4]], dim); hand(p, 53 - hop * 1.5, 51 - (s < 0 ? 1 : 0), 0.66)
      cotton(p, 8, 32 + y - s, 4.8)
      p.poly([[10, 36 + y], [9, 27 + y], [12, 17 + y], [18, 9 + y], [26, 4 + y], [36, 4 + y], [44, 9 + y], [49, 18 + y], [45, 26 + y], [37, 26 + y], [30, 27 + y], [25, 33 + y]], ball(fur, 29, 18 + y, 21, 15))
      for (let i = 0; i < 6; i++) { const a = 3.5 + i * 0.3, x = 29 + Math.cos(a) * 19.5, v = 20 + y + Math.sin(a) * 15; p.rect(x, v, 3, 2, lit(fur, 1.3)); p.rect(x + 1, v + 2, 2, 1, dim) }
      for (let i = 0; i < 3; i++) p.line(29 + i * 4, 18 + y, 27 + i * 4, 24 + y, dim)
      p.line(37, 9 + y, 35, 16 + y, dim); p.line(20, 14 + y, 23, 21 + y, dim)
      before(p, q => { q.ellipse(18, 33 + y, 10.5, 7.6, ball(fur, 18, 33 + y, 11, 8)); taper(q, [[26, 33 + y, 4], [20 + hop, 48, 3.2], [15 + hop, 53, 2.4]], fur); q.rect(13 + hop, foot - 3 - (s > 0 ? 1 : 0), 14, 3, fur); q.rect(24 + hop, foot - 1 - (s > 0 ? 1 : 0), 4, 1, claw) }); p.line(14, 30 + y, 21, 29 + y, dim); p.line(13, 35 + y, 19, 36 + y, dim)
      const hx = 51, hy = 20 + y
      before(p, q => ear(q, [hx, hy - 5], [hx + 2 - s, hy - 13], [hx + 1 - s * 2, hy - 21], 0.76, false))
      before(p, q => { taper(q, [[42, 18 + y, 5.4], [40 + hop, 36, 4], [46 + hop, 48, 2.6]], ball(fur, 42, 34, 7, 14)); hand(q, 47 + hop, 51 - (s > 0 ? 1 : 0), 1) }); p.line(41, 17 + y, 40, 25 + y, dim)
      before(p, q => { q.poly([[hx - 7, hy - 3], [hx - 2, hy - 7], [hx + 4, hy - 5], [hx + 11, hy + 1], [hx + 11, hy + 4], [hx + 3, hy + 6], [hx - 1, hy + 10 + d], [hx - 7, hy + 6]], (u, v) => (u - hx > -1 + (v - hy) * 0.5 ? v - hy < -2 ? lit(red, 1.2) : red : shade(ball(fur, hx, hy, 9, 9), u, v))); q.poly([[hx - 4, hy + 6], [hx, hy + 7], [hx + 7, hy + 11 + d], [hx + 6, hy + 13 + d], [hx - 1, hy + 12 + d]], lit(red, 0.75)) })
      p.poly([[hx + 1, hy + 5], [hx + 10, hy + 4], [hx + 7, hy + 11 + d], [hx + 2, hy + 9 + d]], gore); p.rect(hx + 8, hy + 4, 2, 5, WHITE); for (let i = 0; i < 3; i++) { p.rect(hx + 2 + i * 2, hy + 4, 1, 2, WHITE); p.rect(hx + 2 + i * 2, hy + 8 + d, 1, 2, WHITE) }
      p.rect(hx + 10, hy, 2, 2, pink); p.rect(hx + 1, hy - 3, 4, 4, INK); p.rect(hx + 2, hy - 2, 2, 2, eye); p.set(hx + 3, hy - 1, INK); p.line(hx + 4, hy + 2, hx + 8, hy + 1, lit(red, 0.65))
      before(p, q => ear(q, [hx - 4, hy - 4], [hx - 6 + s, hy - 13], [hx - 5 + s * 2, hy - 23], 1.08, true))
      return
    }
    const haunch = (e: number, tone: number) => { const l = e * s > 0 ? 1 : 0; p.ellipse(cx + e * 14, 35 + y, 7, 8.5, ball(lit(fur, tone), cx + e * 14, 43, 8, 9)); p.rect(cx + e * 17 - 5, foot - 3 - l, 9, 3, lit(fur, tone)); for (let i = 0; i < 3; i++) p.rect(cx + e * 17 - 4 + i * 3, foot - 1 - l, 1, 1, claw) }
    const arm = (e: number, tone: number, far: boolean) => before(p, q => { const l = e * s < 0 ? 2 : 0; taper(q, [[cx + e * 13, 18 + y, 5.4], [cx + e * (far ? 19 : 17), 28 + y, 4], [cx + e * 12, 48 - l, 2.8]], lit(fur, tone)); hand(q, cx + e * 11, 51 - l, tone) })
    if (back) {
      for (const e of [-1, 1]) ear(p, [cx + e * 4, 9 + y], [cx + e * 7 - s, 2 + y], [cx + e * 9 - s * 2, 4 + d], e < 0 ? 1 : 0.8, false)
      arm(-1, 1, true); arm(1, 0.78, true)
      before(p, q => { q.poly([[cx - 16, 24 + y], [cx - 13, 13 + y], [cx - 7, 8 + y], [cx - 3, 6 + y], [cx + 3, 6 + y], [cx + 7, 8 + y], [cx + 13, 13 + y], [cx + 16, 24 + y], [cx + 13, 38 + y], [cx - 13, 38 + y]], ball(fur, cx, 22 + y, 17, 16)) })
      for (let i = 0; i < 7; i++) { p.rect(cx - 1, 9 + y + i * 3, 3, 2, lit(fur, 1.3)); p.rect(cx - 1, 11 + y + i * 3, 3, 1, dim) }
      for (const e of [-1, 1]) { p.line(cx + e * 5, 13 + y, cx + e * 9, 20 + y, dim); p.line(cx + e * 5, 23 + y, cx + e * 10, 25 + y, dim); p.line(cx + e * 4, 27 + y, cx + e * 9, 29 + y, dim) }
      before(p, q => { for (const e of [-1, 1]) { const l = e * s > 0 ? 1 : 0, f = lit(fur, e < 0 ? 1.04 : 0.82); q.ellipse(cx + e * 9, 35 + y, 8.4, 8, ball(f, cx + e * 9, 43, 9, 9)); q.rect(cx + e * 12 - 5, foot - 4 - l, 9, 4, f) } })
      before(p, q => cotton(q, cx + s, 33 + y, 5.4))
      return
    }
    haunch(-1, 0.86); haunch(1, 0.66)
    p.poly([[cx - 17, 22 + y], [cx - 14, 12 + y], [cx - 9, 6 + y], [cx - 3, 4 + y], [cx + 3, 4 + y], [cx + 9, 6 + y], [cx + 14, 12 + y], [cx + 17, 22 + y], [cx + 9, 36 + y], [cx - 9, 36 + y]], ball(lit(fur, 0.86), cx, 19 + y, 17, 15))
    for (const e of [-1, 1]) p.line(cx + e * 10, 12 + y, cx + e * 13, 18 + y, dim)
    arm(-1, 1.04, false); arm(1, 0.8, false)
    const hy = 23 + y
    // One ear is up, and the other never quite is.
    before(p, q => ear(q, [cx - 4, hy - 6], [cx - 7 - s, hy - 15], [cx - 8 - s * 2, 4 + d], 1.12, true))
    before(p, q => { if (s < 0) ear(q, [cx + 4, hy - 6], [cx + 7, hy - 15], [cx + 9, 4 + d], 0.96, true); else { ear(q, [cx + 4, hy - 6], [cx + 7, hy - 13], [cx + 8, hy - 17], 0.96, true); taper(q, [[cx + 9, hy - 18, 2.6], [cx + 14, hy - 17, 2.6], [cx + 17, hy - 12 + s, 1]], lit(fur, 0.72)) } })
    before(p, q => { q.poly([[cx - 6, hy - 8], [cx + 6, hy - 8], [cx + 10, hy - 2], [cx + 9, hy + 7], [cx + 4, hy + 13 + d], [cx - 4, hy + 13 + d], [cx - 9, hy + 7], [cx - 10, hy - 2]], (u, v) => (Math.abs(u + 0.5 - cx) < 6 + (v - hy) * 0.4 && v - hy > -6 + Math.abs(u + 0.5 - cx) * 0.4 ? (u < cx ? red : lit(red, 0.84)) : shade(ball(fur, cx, hy, 11, 10), u, v))); q.rect(cx - 1, hy - 4, 2, 6, lit(red, 1.22)) })
    p.poly([[cx - 6, hy + 5], [cx + 6, hy + 5], [cx + 5, hy + 10 + d], [cx + 2, hy + 12 + d], [cx - 2, hy + 12 + d], [cx - 5, hy + 10 + d]], gore)
    p.rect(cx - 2, hy + 4, 4, 5, WHITE); p.rect(cx, hy + 5, 1, 4, hex('#c9bcb4')); for (const u of [-6, -4, 3, 5]) p.rect(cx + u, hy + 5, 1, 2, WHITE); for (const u of [-5, -3, 2, 4]) p.rect(cx + u, hy + 9 + d, 1, 1 + d, WHITE)
    p.rect(cx - 2, hy + 2, 4, 1, pink); p.rect(cx - 1, hy + 3, 2, 1, pink)
    for (const e of [-1, 1]) { const x = e < 0 ? cx - 7 : cx + 3; p.rect(x, hy - 3, 4, 4, INK); p.rect(x + 1, hy - 2, 2, 2, eye); p.set(e < 0 ? x + 2 : x + 1, hy - 1, INK); p.line(cx + e * 7 - (e > 0 ? 1 : 0), hy - 5, cx + e * 2, hy - 3, lit(red, 0.5)) }
  } },

  /** A spotted orange goblin all ears, grin and elbows, who hugs a powder keg with the fuse lit and couldn't be happier. */
  moggFanatic: { w: 50, h: 46, body: 32, paint(p, view, step) {
    const cx = 24, foot = 44, s = legs(step), d = sink(step), back = view === 'back', side = view === 'side'
    const skin = hex('#dd8238'), spot = hex('#a94f22'), lite = hex('#f3ad62'), wood = hex('#8f5a30'), cloth = hex('#5b4a3c'), eye = hex('#ffe860'), mouth = hex('#5a1a1c'), tooth = hex('#fff3d0')
    const hand = (q: Pixels, x: number, y: number, f: RGB, wave: number) => { q.ellipse(x, y, 2.4, 2.4, f); for (const [u, v] of [[-4, -2], [-1.5, -5], [1.5, -5], [4, -2]]) q.line(x - 0.5, y, x + u + wave - 0.5, y + v, f, u && Math.abs(u) < 3 ? 2 : 1) }
    const keg = (q: Pixels, x: number, y: number, rx: number) => { const [u, v] = fuse(view, step); bow(q, [x, y - 7], [x, y - 11], [u, v + 1], 1, tooth); q.ellipse(x, y, rx, 7.4, slab(wood, x - rx, rx * 2)); for (const v of [-5, 3]) { q.rect(x - rx + 1, y + v, rx * 2 - 2, 2, IRON); q.rect(x - rx + 1, y + v, 3, 1, STEEL) } q.rect(x - rx + 2, y - 7, rx * 2 - 4, 1, lit(wood, 0.6)); }
    const leg = (x: number, dx: number, lift: number, f: RGB) => { taper(p, [[x, foot - 9, 2.6], [x + dx * 0.5 + 1, foot - 5 - lift, 2], [x + dx, foot - 2 - lift, 1.7]], f); p.rect(x + dx - 2, foot - 2 - lift, side ? 7 : 5, 2, f); p.rect(x + dx + (side ? 4 : -2), foot - 1 - lift, 1, 1, tooth) }
    const spots = (at: Pt[]) => at.forEach(([x, y], i) => p.rect(x, y, i % 3 ? 2 : 1, i % 2 ? 1 : 2, spot))
    const top = 24 + d
    if (side) {
      leg(cx - 1, -s * 6, s > 0 ? 2 : 0, lit(skin, 0.68))
      taper(p, [[cx - 1, top + 3, 2.4], [cx - 10, top + 1 - s * 2, 1.8], [cx - 15, top - 9 - s, 1.5]], lit(skin, 0.74)); hand(p, cx - 15, top - 11 - s, lit(skin, 0.74), 0)
      leg(cx, s * 6, s < 0 ? 2 : 0, skin)
      p.poly([[cx - 5, top + 1], [cx + 3, top], [cx + 6, top + 6], [cx + 4, top + 13], [cx - 4, top + 13]], ball(skin, cx, top + 6, 6, 8)); p.poly([[cx - 5, top + 9], [cx + 4, top + 9], [cx + 4, top + 14], [cx + 1, top + 16], [cx - 6, top + 14]], cloth); p.rect(cx - 5, top + 9, 9, 1, lit(cloth, 0.6)); spots([[cx - 3, top + 3], [cx - 1, top + 6]])
      before(p, q => keg(q, cx + 12, top + 10, 5.6))
      before(p, q => { taper(q, [[cx, top + 3, 2.6], [cx + 3, top + 10, 2], [cx + 12, top + 11, 1.8]], lit(skin, 1.08)); for (let i = 0; i < 3; i++) q.rect(cx + 12, top + 9 + i * 2, 4 - (i % 2), 1, lite) })
      const hx = cx + 4, hy = 16 + d
      before(p, q => { orb(q, hx, hy - 1, 8.6, 7.6, skin); q.poly([[hx + 2, hy - 1], [hx + 10, hy + 1], [hx + 12, hy + 4], [hx + 9, hy + 5], [hx + 8, hy + 9], [hx, hy + 8]], skin) })
      p.poly([[hx + 1, hy + 4], [hx + 9, hy + 3], [hx + 7, hy + 7 + (s ? 1 : 0)], [hx + 3, hy + 7]], mouth); for (let i = 0; i < 4; i++) p.rect(hx + 2 + i * 2, hy + 4 - (i > 2 ? 1 : 0), 1, 2, tooth); p.rect(hx + 5, hy + 7, 1, 1, tooth)
      p.rect(hx + 3, hy - 4, 4, 4, INK); p.rect(hx + 4, hy - 4, 3, 3, eye); p.rect(hx + 5, hy - 3, 1, 1, INK); p.line(hx + 2, hy - 6, hx + 7, hy - 5, spot)
      before(p, q => { q.poly([[hx, hy - 2], [hx - 5, hy - 5 + s], [hx - 16, hy - 8 + s * 2], [hx - 8, hy + 2], [hx, hy + 4]], lite); q.poly([[hx - 1, hy - 1], [hx - 5, hy - 3 + s], [hx - 12, hy - 6 + s * 2], [hx - 6, hy + 1]], spot) }); spots([[hx - 3, hy - 7], [hx + 1, hy - 8], [hx - 6, hy - 5], [hx - 1, hy - 5]])
      return
    }
    const e = back ? 1 : -1
    leg(cx - 3, -2, s > 0 ? 3 : 0, skin); leg(cx + 4, 2, s < 0 ? 3 : 0, lit(skin, 0.76))
    // One arm is always waving.
    const w = s * 2, wave = (q: Pixels) => { taper(q, [[cx - e * 5, top + 3, 2.6], [cx - e * 13, top + 4 - Math.abs(s), 1.9], [cx - e * 17, top - 6, 1.6]], back ? skin : lit(skin, 0.86)); hand(q, cx - e * 17 + (s ? w * 0.5 : 0), top - 8, back ? skin : lit(skin, 0.86), w * 0.7) }
    if (back) keg(p, cx + 10, top + 9, 4.6)
    wave(p)
    p.poly([[cx - 6, top], [cx + 6, top], [cx + 4, top + 13], [cx - 4, top + 13]], ball(skin, cx, top + 5, 7, 8)); p.poly([[cx - 5, top + 9], [cx + 5, top + 9], [cx + 6, top + 14], [cx + 2, top + 13], [cx, top + 16], [cx - 3, top + 13], [cx - 6, top + 14]], cloth); p.rect(cx - 5, top + 9, 10, 1, lit(cloth, 0.6))
    if (back) { p.line(cx, top + 1, cx, top + 7, spot); spots([[cx - 4, top + 3], [cx + 3, top + 5]]); before(p, q => taper(q, [[cx + 6, top + 3, 2.6], [cx + 10, top + 7, 2], [cx + 9, top + 11, 1.8]], lit(skin, 0.84))) }
    else { spots([[cx + 1, top + 5], [cx + 3, top + 7]]); taper(p, [[cx - 6, top + 2, 2.6], [cx - 15, top + 4, 2], [cx - 17, top + 11, 1.8]], skin); before(p, q => keg(q, cx - 9, top + 9, 6.4)); before(p, q => { q.rect(cx - 18, top + 10, 5, 4, skin); for (let i = 0; i < 3; i++) q.rect(cx - 14, top + 9 + i * 2, 5 - (i % 2), 1, i ? skin : lite) }) }
    const hy = 16 + d
    before(p, q => {
      for (const g of [-1, 1]) { const f = g < 0 ? lite : lit(lite, 0.8), t = g * s; q.poly([[cx + g * 6, hy - 4], [cx + g * 11, hy - 7 - t], [cx + g * 19, hy - 9 - t * 2], [cx + g * 13, hy + 1 - t], [cx + g * 6, hy + 4]], f); if (!back) q.poly([[cx + g * 7, hy - 2], [cx + g * 11, hy - 4 - t], [cx + g * 15, hy - 6 - t * 1.5], [cx + g * 11, hy], [cx + g * 7, hy + 2]], spot) }
      orb(q, cx, hy - 2, 8.8, 7.8, skin); if (!back) q.poly([[cx - 8, hy], [cx + 8, hy], [cx + 6, hy + 8], [cx + 2, hy + 10], [cx - 2, hy + 10], [cx - 6, hy + 8]], slab(skin, cx - 8, 16))
    })
    spots([[cx - 4, hy - 8], [cx + 1, hy - 9], [cx + 4, hy - 7], [cx - 1, hy - 7], ...(back ? [[cx - 5, hy - 3], [cx + 1, hy - 2], [cx + 3, hy + 1], [cx - 3, hy + 1]] as Pt[] : [])])
    if (back) return
    // A grin from ear to ear, and one eye much wider than the other.
    p.rect(cx - 6, hy - 4, 5, 5, INK); p.rect(cx - 5, hy - 4, 4, 4, eye); p.rect(cx - 3, hy - 2, 1, 1, INK); p.rect(cx + 2, hy - 3, 4, 3, INK); p.rect(cx + 2, hy - 2, 3, 2, eye); p.rect(cx + 3, hy - 2, 1, 1, INK); p.rect(cx - 1, hy, 2, 2, spot)
    p.poly([[cx - 7, hy + 2], [cx - 4, hy + 4], [cx + 4, hy + 4], [cx + 7, hy + 2], [cx + 5, hy + 7], [cx + 2, hy + 8 + d], [cx - 2, hy + 8 + d], [cx - 5, hy + 7]], mouth); for (let i = 0; i < 6; i++) p.rect(cx - 6 + i * 2 + (i > 2 ? 1 : 0), hy + (i === 0 || i === 5 ? 3 : 4), 1, 2, tooth); p.rect(cx - 3, hy + 6 + d, 1, 1, tooth); p.rect(cx + 2, hy + 6 + d, 1, 1, tooth)
  }, spark(p, view, step) {
    const [x, y] = fuse(view, step)
    p.rect(x - 1, y - 1, 3, 3, EMBER); p.rect(x, y - 1, 1, 2, WHITE)
    for (const [u, v] of [[[-3, -2], [3, -3], [0, -4]], [[-2, -4], [3, -1], [-4, 0]], [[2, -4], [-3, -3], [4, 0]], [[0, -5], [-4, -1], [3, -2]]][step]) p.set(x + u, y + v, FLAME)
  } },

  /** An ochre thing of plates and hooks, reared up on its forked tail, that has only the one arm and is very proud of it. */
  muscleSliver: { w: 66, h: 56, body: 33, paint(p, view, step) {
    const cx = 33, s = legs(step), d = sink(step), back = view === 'back', side = view === 'side'
    const shell = hex('#cf8f3f'), rust = hex('#a24b28'), bone = hex('#f1e2bc'), dark = hex('#5a2c1c'), eye = hex('#ffe04a'), flex = s ? 1.4 : 0
    const plates = (q: Pixels, at: [number, number, number][], belly: number) => {
      taper(q, at, shell)
      at.slice(1).forEach(([x, y, r], i) => { const [u, v, o] = at[i], n = Math.max(1, Math.round(Math.hypot(x - u, y - v) / 3.2)); for (let k = 0; k < n; k++) { const t = k / n, a = u + (x - u) * t, b = v + (y - v) * t, m = o + (r - o) * t, l = Math.hypot(x - u, y - v), c = (x - u) / l, e = (y - v) / l; q.line(a - e * m * 0.75, b + c * m * 0.75, a + e * m * 0.75, b - c * m * 0.75, (k + step) % 2 ? lit(shell, 0.72) : lit(shell, 1.2)); if (belly) q.ellipse(a - e * m * belly * 0.6, b + c * m * belly * 0.6, m * 0.34, m * 0.34, rust) } })
    }
    const barb = (q: Pixels, a: Pt, b: Pt, tip: Pt) => { taper(q, [[a[0], a[1], 1.8], [b[0], b[1], 1.6]], rust); taper(q, [[b[0], b[1], 1.8], [tip[0], tip[1], 0.7]], bone) }
    const hook = (q: Pixels, x: number, y: number, u: number, v: number, tone = 1) => { bow(q, [x, y], [x + u * 0.2, y + v * 0.9], [x + u, y + v], 4, lit(bone, tone)); q.ellipse(x + 1, y + 1, 2, 2, lit(rust, tone)) }
    if (side) {
      const x = cx - 3, y = d
      barb(p, [9, 46], [4, 38 - s], [6 + s, 30 - s]); barb(p, [10, 45], [11, 37 + s], [15 + s, 31 + s])
      plates(p, [[8, 47, 2.4], [16, 50 - s * 0.6, 3], [26, 49.5 + s * 0.6, 4], [34, 46, 5.4], [35, 39 + y, 6.4], [31, 31 + y, 7.6], [33, 23 + y, 8]], 0)
      for (const [u, v, k] of [[30, 45, 4], [28, 38, 5], [23, 32, 6], [24, 25, 7]]) p.poly([[u + 1, v - 3 + y], [u - k, v - 3 + y - 2], [u + 2, v + 2 + y]], bone)
      p.poly([[36, 25 + y], [40, 30 + y], [40, 38 + y], [38, 45 + y], [35, 44 + y], [35, 35 + y]], rust); for (let i = 0; i < 5; i++) p.rect(35, 28 + i * 4 + y, 5, 1, dark)
      // The long skull, with its crest swept back.
      const hx = x + 11, hy = 17 + y
      p.poly([[hx - 4, hy - 1], [hx - 12, hy - 7], [hx - 25, hy - 12 + s], [hx - 14, hy - 1], [hx - 4, hy + 5]], lit(bone, 0.76)); p.poly([[hx, hy - 7], [hx - 10, hy - 12], [hx - 22, hy - 15 + s], [hx - 12, hy - 5], [hx - 3, hy + 1]], bone); p.line(hx - 3, hy - 5, hx - 16, hy - 11 + s, lit(bone, 0.76))
      before(p, q => { q.poly([[hx - 6, hy + 1], [hx - 3, hy - 7], [hx + 4, hy - 8], [hx + 13, hy - 3], [hx + 22, hy + 3], [hx + 21, hy + 6], [hx + 12, hy + 4], [hx + 3, hy + 6]], ball(shell, hx + 5, hy - 1, 15, 8)); q.poly([[hx - 3, hy + 4], [hx + 3, hy + 6], [hx + 15, hy + 7 + d], [hx + 17, hy + 10 + d], [hx + 8, hy + 11 + d], [hx - 1, hy + 9]], rust) })
      p.poly([[hx + 4, hy + 5], [hx + 20, hy + 5], [hx + 15, hy + 7 + d], [hx + 5, hy + 7]], dark); for (let i = 0; i < 6; i++) p.rect(hx + 6 + i * 2.6, hy + 4, 1, 2, bone); for (let i = 0; i < 4; i++) p.rect(hx + 7 + i * 2.6, hy + 7 + d, 1, 1, bone)
      p.line(hx - 1, hy - 5, hx + 12, hy - 2, bone, 2); p.poly([[hx + 3, hy - 1], [hx + 9, hy], [hx + 8, hy + 2], [hx + 4, hy + 2]], INK); p.rect(hx + 5, hy, 3, 1, eye)
      // The arm, bent to show it off.
      before(p, q => { orb(q, 34, 28 + y, 6, 5.4, rust); taper(q, [[36, 30 + y, 4.4], [46, 38 + y, 3.4]], rust); orb(q, 42, 33 + y - flex, 5 + flex, 4.4 + flex, lit(rust, 1.12)); taper(q, [[46, 38 + y, 3.2], [56, 36 + y - flex, 3.4], [58, 33 + y - flex, 2.8]], shell); hook(q, 57, 32 + y - flex, 5, -6); hook(q, 59, 35 + y - flex, 5, 5); q.poly([[45, 40 + y], [42, 45 + y], [49, 41 + y]], bone) })
      p.line(38, 31 + y - flex, 43, 30 + y - flex * 2, hex('#e08a5a'), 2); p.line(32, 25 + y, 36, 25 + y, hex('#e08a5a'))
      return
    }
    const y = d, e = back ? -1 : 1
    const tail = (q: Pixels) => { barb(q, [cx - e * 21, 47], [cx - e * 27, 41 - s], [cx - e * 26, 32 - s]); barb(q, [cx - e * 20, 47], [cx - e * 20, 39 + s], [cx - e * 17, 32 + s]); plates(q, [[cx - e * 20, 48, 2.4], [cx - e * 13, 50 - s * 0.7, 3], [cx - e * 4, 50, 3.4], [cx + e * 7, 49, 4.4]], 0) }
    const arm = (q: Pixels) => { const t = back ? 0.92 : 1; orb(q, cx + e * 9, 28 + y, 6, 5.6, lit(rust, t)); taper(q, [[cx + e * 11, 29 + y, 4.4], [cx + e * 22, 33 + y, 3.4]], lit(rust, t)); orb(q, cx + e * 16, 28 + y - flex, 5 + flex * 0.8, 4.6 + flex, lit(rust, 1.12 * t)); taper(q, [[cx + e * 22, 33 + y, 3.2], [cx + e * 25, 25 + y, 3.6], [cx + e * 23, 20 + y - flex, 2.6]], lit(shell, t)); hook(q, cx + e * 22 - 1, 19 + y - flex, -e * 6, -5, t); hook(q, cx + e * 24 - 1, 19 + y - flex, e * 3, -8, t); q.poly([[cx + e * 21, 35 + y], [cx + e * 26, 39 + y], [cx + e * 25, 32 + y]], bone) }
    if (!back) tail(p)
    else arm(p)
    for (const g of [-1, 1]) for (const [v, k] of [[26, 15], [33, 13], [40, 11]]) p.poly([[cx + g * 5, v - 3 + y], [cx + g * k, v - 5 + y], [cx + g * 5, v + 3 + y]], lit(bone, g < 0 ? 1 : 0.8))
    plates(p, [[cx + e * 5, 49, 5.4], [cx, 42 + y, 6.6], [cx, 33 + y, 8], [cx, 25 + y, 8.6]], 0)
    if (!back) { p.poly([[cx - 4, 22 + y], [cx + 4, 22 + y], [cx + 5, 34 + y], [cx + 3, 46 + y], [cx - 2, 46 + y], [cx - 5, 34 + y]], slab(rust, cx - 5, 10)); for (let i = 0; i < 6; i++) p.rect(cx - 4, 27 + i * 4 + y, 9, 1, dark) } else for (let i = 0; i < 6; i++) p.poly([[cx - 3, 28 + i * 4 + y], [cx, 23 + i * 4 + y], [cx + 3, 28 + i * 4 + y]], bone)
    if (back) before(p, tail)
    if (!back) { before(p, arm); p.line(cx + 13, 26 + y - flex * 2, cx + 18, 25 + y - flex * 2, hex('#e08a5a'), 2); p.line(cx + 6, 25 + y, cx + 10, 24 + y, hex('#e08a5a')) }
    const hy = 17 + y
    before(p, q => {
      for (const g of [-1, 1]) { q.poly([[cx + g * 1, hy - 4], [cx + g * 5, hy - 11], [cx + g * (11 + (s ? 1 : 0)), hy - 15], [cx + g * 10, hy - 6], [cx + g * 6, hy + 1]], lit(bone, g < 0 ? 1 : 0.84)); q.poly([[cx + g * 5, hy - 2], [cx + g * 15, hy - 6], [cx + g * 6, hy + 5]], lit(bone, g < 0 ? 0.8 : 0.66)) }
      q.poly([[cx - 6, hy - 5], [cx, hy - 9], [cx + 6, hy - 5], [cx + 8, hy + 1], [cx + 4, hy + 8], [cx + 2, hy + 12], [cx - 2, hy + 12], [cx - 4, hy + 8], [cx - 8, hy + 1]], ball(shell, cx, hy, 9, 10))
    })
    if (back) { p.poly([[cx - 2, hy + 6], [cx, hy - 6], [cx + 2, hy + 6]], bone); return }
    p.poly([[cx - 2, hy - 6], [cx + 2, hy - 6], [cx + 1, hy + 5], [cx - 1, hy + 5]], bone)
    for (const g of [-1, 1]) { p.poly([[cx + g * 2, hy + 3], [cx + g * 7, hy - 1], [cx + g * 6, hy + 3], [cx + g * 3, hy + 5]], INK); p.rect(cx + g * 4 - 1, hy + 1, 2, 2, eye) }
    p.rect(cx - 4, hy + 7, 8, 3 + d, dark); for (const u of [-4, -2, 1, 3]) p.rect(cx + u, hy + 7, 1, 2, bone); p.rect(cx - 2, hy + 10 + d, 4, 2, rust); p.set(cx - 2, hy + 9 + d, bone); p.set(cx + 1, hy + 9 + d, bone)
  } },
} satisfies Record<string, Beast>
