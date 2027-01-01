import { type Fill, hex, lit, mix, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, GOLD, INK, legs, sink, slab, WHITE } from './tools.ts'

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
const curve = (at: Pt[], fine = 10): Pt[] => {
  const out: Pt[] = []
  for (let i = 0; i + 1 < at.length; i++) {
    const a = at[Math.max(0, i - 1)], b = at[i], c = at[i + 1], d = at[Math.min(at.length - 1, i + 2)]
    for (let k = 0; k < fine; k++) { const t = k / fine, f = (j: 0 | 1) => 0.5 * (2 * b[j] + (c[j] - a[j]) * t + (2 * a[j] - 5 * b[j] + 4 * c[j] - d[j]) * t * t + (3 * b[j] - a[j] - 3 * c[j] + d[j]) * t ** 3); out.push([f(0), f(1)]) }
  }
  out.push(at[at.length - 1]); return out
}
/** A spine, a leaf's tip or a claw: thick where it grows, a point at its end. */
const thorn = (q: Pixels, a: Pt, b: Pt, wide: number, f: Fill) => bar(q, a, b, wide, f, 0.6)
/** Points given from the middle of the body, turned about for the back, and sunk with the step. */
const from = (cx: number, e: number, d: number) => (...pts: Pt[]): Pt[] => pts.map(([u, v]) => [cx + e * u, v + d])
/** Light that lies behind whatever is painted already. */
const behind = (p: Pixels, x: number, y: number, c: RGB) => { if (!p.solid(Math.floor(x), Math.floor(y))) p.set(x, y, c) }

interface Look { skin: RGB; iris: RGB; brow: RGB; lips: RGB; white?: RGB; glance?: number; stern?: number; lash?: boolean }
/** A face from the front, its crown at y and its middle at x. */
const face = (q: Pixels, x: number, y: number, o: Look) => {
  const dim = lit(o.skin, 0.8), g = o.glance ?? 0, f = o.stern ?? 0
  q.poly([[x - 7, y], [x + 7, y], [x + 7, y + 8], [x + 5, y + 13], [x + 2, y + 16], [x - 2, y + 16], [x - 5, y + 13], [x - 7, y + 8]], u => (u > x + 3 ? dim : o.skin))
  for (const k of [-1, 1]) {
    const l = k < 0 ? x - 5 : x + 2, i = g > 0 || (!g && k < 0) ? l + 1 : l
    q.rect(l, y + 7, 3, 3, o.white ?? WHITE); q.rect(i, y + 7, 2, 3, o.iris); q.rect(g > 0 ? i + 1 : i, y + 8, 1, 2, INK); q.rect(l, y + 6, 3, 1, o.lash ? INK : lit(o.brow, 0.8))
    if (o.lash) q.set(k < 0 ? l - 1 : l + 3, y + 7, INK)
    q.line(l - (k < 0 ? 1 : 0), y + 4 - (k < 0 ? 0 : -f), l + 2 + (k > 0 ? 1 : 0), y + 4 + (k < 0 ? f : 0), o.brow)
  }
  q.rect(x + (g < 0 ? -1 : 0), y + 10, 1, 2, lit(o.skin, 0.7)); q.rect(x - 2 + Math.sign(g), y + 13, 4, 1, o.lips)
}
/** The same one from the side, looking right. */
const profile = (q: Pixels, x: number, y: number, o: Look) => {
  const dim = lit(o.skin, 0.8)
  q.poly([[x - 4, y], [x + 6, y], [x + 6, y + 6], [x + 9, y + 10], [x + 7, y + 11], [x + 7, y + 14], [x + 4, y + 17], [x - 1, y + 16], [x - 5, y + 11]], u => (u < x ? dim : o.skin))
  q.rect(x + 3, y + 7, 3, 3, o.white ?? WHITE); q.rect(x + 4, y + 7, 2, 3, o.iris); q.rect(x + 5, y + 8, 1, 2, INK); q.rect(x + 3, y + 6, 3, 1, o.lash ? INK : lit(o.brow, 0.8)); q.line(x + 2, y + 4, x + 6, y + 4 + (o.stern ?? 0), o.brow); q.rect(x + 4, y + 13, 3, 1, o.lips)
}

// Galazeth's colors, and the parts of Galazeth that every view has.
const INDIGO = hex('#3f3b78'), NIGHT = hex('#25234f'), HAZE = hex('#7a7cc8'), CORAL = hex('#e0623c'), BRICK = hex('#a83a34'), ROSE = hex('#d4466a'), WINE = hex('#8c2750'), PEACH = hex('#ffb07a'), BONE = hex('#f2e2c4')
/** One wing: blue-black bones, and skin from wine by the arm through rose to peach where the light comes through its edge. */
const sail = (q: Pixels, x: number, y: number, e: number, long: number, lift: number, t = 1) => {
  const w: Pt = [x + e * long * 0.4, y - long * 0.56 - lift], ends: Pt[] = [[x + e * long, y - long * 0.62 - lift * 1.4], [x + e * long * 1.06, y - long * 0.14 - lift], [x + e * long * 0.84, y + long * 0.26 - lift * 0.5], [x + e * long * 0.44, y + long * 0.42]], rim: Pt[] = [[x, y], w]
  ends.forEach((a, i) => { rim.push(a); const n = ends[i + 1] ?? [x, y + 8]; rim.push([(a[0] + n[0]) * 0.42 + w[0] * 0.16, (a[1] + n[1]) * 0.42 + w[1] * 0.16]) })
  q.poly(rim, (a, b) => { const k = Math.hypot(a - w[0], b - w[1]) / long + 0.04 * Math.sin(a * 1.1 + b * 0.8); return lit(k < 0.3 ? WINE : k < 0.58 ? mix(WINE, ROSE, 0.6) : k < 0.82 ? ROSE : PEACH, t) })
  for (const a of ends) bar(q, w, a, 2.8, lit(INDIGO, t), 1)
  bar(q, [x, y], w, 6, lit(INDIGO, t), 3.6); q.line(x, y - 2, w[0], w[1] - 1, lit(HAZE, t)); thorn(q, w, [w[0] + e, w[1] - 7], 3, lit(BONE, t))
}
/** The head thrown back in a roar, turned so many degrees up, a mane of blue-black locks behind it. */
const roar = (p: Pixels, x: number, y: number, e: number, up: number, gape: number, wave: number) => {
  const c = Math.cos(up * 0.01745), s = Math.sin(up * 0.01745), P = (u: number, v: number): Pt => [x + e * (u * c + v * s), y - u * s + v * c]
  before(p, q => { for (const [u, v, a, b] of [[-3, -5, -15, -13], [-5, -2, -20, -6], [-6, 1, -21, 2], [-5, 4, -18, 9], [0, -6, -9, -16]]) { thorn(q, P(u, v), P(a, b + wave * (a < -17 ? 1.4 : 0.6)), 6, NIGHT); q.line(...P(u * 1.4, v * 1.3), ...P(a * 0.8, b * 0.85 + wave * 0.5), HAZE) } })
  before(p, q => {
    q.poly([P(-2, 1), P(14, 1), P(11, 7 + gape), P(0, 8)], hex('#7c1f3a')); q.poly([P(1, 6), P(9, 4 + gape), P(10, 6 + gape), P(2, 8)], ROSE)
    q.poly([P(-6, 2), P(-1, 5), P(4, 7 + gape * 0.6), P(13, 7 + gape), P(12, 10 + gape), P(3, 11 + gape * 0.6), P(-6, 8)], CORAL)
    for (const u of [5, 8, 11]) thorn(q, P(u, 8 + gape * 0.8), P(u, 4 + gape * 0.8), 2, WHITE)
  })
  before(p, q => {
    q.poly([P(-7, -3), P(-2, -7), P(4, -6), P(8, -4), P(15, -5), P(18, -2), P(17, 2), P(7, 2), P(1, 5), P(-6, 5)], INDIGO); q.poly([P(-2, -7), P(4, -6), P(8, -4), P(15, -5), P(16, -4), P(8, -2), P(-2, -4)], HAZE)
    for (const u of [8, 11.5, 15]) thorn(q, P(u, 1), P(u, 5), 2.2, WHITE)
    const [a, b] = P(4, -1.5); q.rect(Math.round(a) - 2, Math.round(b) - 2, 4, 1, NIGHT); q.rect(Math.round(a) - 2, Math.round(b) - 1, 4, 2, hex('#ffd84a')); q.rect(Math.round(a) + (e > 0 ? 0 : -1), Math.round(b) - 1, 1, 2, INK); q.set(...P(16, -3), INK)
  })
}
/** The long tail: dark above, coral beneath, and a ragged fin of orange along its last part. */
const tail = (p: Pixels, at: Pt[], wide: number) => before(p, q => {
  const t = curve(at, 14), n = t.length, norm = (i: number): Pt => { const a = t[Math.max(0, i - 2)], b = t[Math.min(n - 1, i + 2)], r = Math.hypot(b[0] - a[0], b[1] - a[1]) || 1; return [-(b[1] - a[1]) / r, (b[0] - a[0]) / r] }
  for (let i = Math.floor(n * 0.62); i < n; i += 1) { const k = (i / n - 0.62) / 0.38, r = 1 + 7.5 * Math.sin(k * 3) * (1 - 0.3 * ((i % 6) / 6)), [u, v] = norm(i); for (const o of [-1, 1]) bar(q, t[i], [t[i][0] + u * o * r, t[i][1] + v * o * r], 2, i % 6 === 0 ? BRICK : i % 6 === 3 ? PEACH : CORAL, 1) }
  t.forEach(([x, y], i) => { const r = wide * (1 - (i / n) * 0.72), [u, v] = norm(i), low = v > 0 ? 1 : -1; q.ellipse(x, y, r, r, (a, b) => (((a - x) * u + (b - y) * v) * low / r > 0.3 ? (i % 7 < 2 ? BRICK : CORAL) : (i % 7 < 1 ? NIGHT : INDIGO))) })
})

/** Strixhaven: School of Mages. */
export const STRIXHAVEN = {
  /** The founder of Prismari, showing off: a slim dragon reared upright, blue-black above and coral beneath, head thrown back to roar with a mane of dark locks, one long arm flung up to the sky, wings of wine and rose lit through at the edge, a looping tail with an orange fin, and ribbons of bright paint flying round it all. */
  galazethPrismari: { w: 128, h: 108, body: 44, flies: true, glow: 0.1, paint(p, view, step) {
    const s = legs(step), d = sink(step), up = [2, 8, 3, -5][step % 4], wave = [0, 2, 1, -2][step % 4], back = view === 'back', gape = d * 2
    const claws = (q: Pixels, x: number, y: number, a: number, r = 5) => { for (const u of [-38, 0, 38]) { const g = (a + u) * 0.01745; thorn(q, [x, y], [x + Math.cos(g) * r, y - Math.sin(g) * r], 2.4, BONE) } }
    const leg = (q: Pixels, a: Pt[], f: number, e: number) => { const n = a.length - 1, [x, y] = a[n]; limb(q, a, 11, lit(INDIGO, f), 5); bar(q, [a[0][0] + e * 2, a[0][1]], [a[1][0] + e * 2, a[1][1]], 5, lit(CORAL, f), 2); bar(q, [x - e, y + 1], [x + e * 7, y + 2], 4, lit(INDIGO, f)); for (const u of [3, 6, 9]) thorn(q, [x + e * (u - 2), y + 2], [x + e * u, y + 5], 2.2, BONE) }
    const arm = (q: Pixels, a: Pt[], f: number, way: number) => { const [x, y] = a[a.length - 1]; claws(q, x, y, way, 7); limb(q, a, 6.5, lit(INDIGO, f), 4); q.line(a[1][0], a[1][1], x, y, lit(CORAL, f), 2); q.ellipse(x, y, 2.8, 2.8, lit(CORAL, f)) }
    if (view === 'side') {
      const cx = 62
      before(p, q => sail(q, cx - 2, 56 + d, -1, 44, up + 8, 0.72))
      tail(p, [[cx - 6, 78 + d], [cx - 20, 90], [cx - 38, 90 + s], [cx - 44, 78 + s], [cx - 32, 72], [cx - 24, 82], [cx - 28, 94], [cx - 41, 95 - s], [cx - 50, 83 - s * 2], [cx - 53, 70 - s * 3]], 6)
      before(p, q => leg(q, [[cx - 1, 78 + d], [cx + 9 - s * 2, 86], [cx + 3 - s * 4, 98 - (s < 0 ? 2 : 0)]], 0.74, 1))
      before(p, q => arm(q, [[cx + 5, 54 + d], [cx + 16, 45 + s], [cx + 23, 31 + s]], 0.78, 70))
      before(p, q => { const t = curve([[cx - 3, 79 + d], [cx + 3, 67 + d], [cx + 1, 54 + d], [cx + 5, 44 + d], [cx + 10, 37 + d]]); t.forEach(([x, y], i) => { const r = 9.5 - (4.2 * i) / t.length + (i > 14 && i < 26 ? 1.5 : 0); q.ellipse(x, y, r, r, a => (a > x + r * 0.05 ? (i % 6 < 2 ? BRICK : CORAL) : a < x - r * 0.55 ? NIGHT : INDIGO)) }) })
      roar(p, cx + 13, 33 + d, 1, 32, gape, wave)
      before(p, q => leg(q, [[cx - 4, 79 + d], [cx + 6 + s * 2, 88], [cx - 1 + s * 4, 98 - (s > 0 ? 2 : 0)]], 1, 1))
      before(p, q => sail(q, cx - 5, 56 + d, -1, 47, up))
      before(p, q => arm(q, [[cx + 1, 57 + d], [cx + 9, 67 - s], [cx + 20, 64 - s * 2]], 1, 10))
      return
    }
    const cx = 64, e = back ? -1 : 1, at = from(cx, e, d)
    const wings = () => { for (const k of [-1, 1]) before(p, q => sail(q, cx + k * 7, 56 + d, k, 49, up, k > 0 ? 0.88 : 1)) }
    const train = () => tail(p, at([2, 78], [16, 88], [30, 84 + s], [32, 74 + s], [22, 72], [18, 82], [26, 93], [41, 94 - s], [51, 82 - s * 2], [57, 69 - s * 3]), 6)
    const reach = () => before(p, q => arm(q, at([8, 54], [17, 47 + s], [18, 25 + s * 2]), back ? 1 : 0.9, 90)), low = () => before(p, q => arm(q, at([-8, 55], [-17, 62 - s], [-14, 72 - s * 2]), back ? 0.86 : 1, back ? 285 : 255))
    if (back) { reach(); low() } else { wings(); train() }
    for (const k of [-1, 1]) before(p, q => { const r = k * s > 0 ? 3 : 0; leg(q, [[cx + k * 5, 77 + d], [cx + k * 12, 86 - r], [cx + k * 7, 98 - r]], k > 0 ? 0.84 : 1, k) })
    before(p, q => {
      q.poly(at([-5, 44], [5, 44], [12, 53], [8, 66], [9, 78], [0, 83], [-9, 78], [-8, 66], [-12, 53]), (x, y) => { const u = Math.abs(x + 0.5 - cx); return !back && u < 7 - Math.abs(y - 56 - d) * 0.06 ? ((y - d + Math.floor(u * 0.4)) % 5 === 0 ? BRICK : CORAL) : x > cx + 6 ? NIGHT : INDIGO })
      if (back) for (let y = 48; y < 80; y += 6) q.poly([[cx - 3, y + 5 + d], [cx, y - 2 + d], [cx + 3, y + 5 + d]], HAZE)
    })
    if (back) { train(); wings() }
    before(p, q => { const t = curve(at([0, 52], [2, 44], [0, 36])); t.forEach(([x, y], i) => q.ellipse(x, y, 6.4 - i * 0.05, 5, a => (back ? (i % 6 < 2 ? NIGHT : INDIGO) : Math.abs(a - x + 1) < 3.6 ? (i % 6 < 2 ? BRICK : CORAL) : INDIGO))) })
    roar(p, cx, 33 + d, -e, 40, gape, wave)
    if (back) before(p, q => { q.ellipse(cx + 1, 32 + d, 8.5, 8.5, INDIGO); for (const [u, v] of [[-10, 46], [-5, 52], [1, 55], [6, 50], [-14, 38]]) { thorn(q, [cx + u * 0.5, 29 + d], [cx + u, v + d + wave * 0.5], 6, NIGHT); q.line(cx + u * 0.55, 30 + d, cx + u * 0.9, v - 6 + d, HAZE) } })
    if (!back) { reach(); low() }
  }, spark(p, view, step) {
    const k = view === 'back' ? -1 : 1, cx = 64
    // Each ribbon is a stream of paint, widest in its middle, with gaps and bright places that run along it.
    const ribbon = (at: Pt[], f: RGB, g: RGB, off: number, wide: number) => { const c = curve(at.map(([u, v]) => [cx + k * u, v] as Pt), 50); c.forEach(([x, y], i) => { const t = i / c.length, n = (i + off - step * 22 + 880) % 88, r = Math.round(wide * Math.sin(t * 3.14)); if (n > 76) return; for (let j = 0; j <= r; j++) behind(p, x, y + j, j === 0 && n < 26 ? WHITE : j < r * 0.6 ? f : g) }) }
    ribbon([[-58, 58], [-46, 82], [-22, 96], [8, 92], [34, 72], [54, 40], [60, 12]], PEACH, CORAL, 0, 3)
    ribbon([[-60, 74], [-46, 95], [-20, 103], [10, 99], [42, 80], [61, 52]], hex('#ff8fb0'), ROSE, 30, 2)
    ribbon([[-61, 44], [-58, 66], [-44, 86], [-30, 90]], hex('#a8d8ff'), HAZE, 50, 2)
  } },

  /** The mage of the world championship, hung in the air in a long dark coat with its tails flying: dark hair swept up, a short beard, one black glove under a floating ball of silver bands and the other hand thrown out flat, rings within rings of gold light at his back, and a ribbon of blue light that winds from the ball round his waist and away. */
  eliteSpellbinder: { w: 120, h: 92, body: 47, flies: true, glow: 0.12, paint(p, view, step) {
    const s = legs(step), d = sink(step), side = view === 'side', back = view === 'back', e = back ? -1 : 1, cx = 60, at = from(cx, e, d), P = (u: number, v: number) => at([u, v])[0], z = [0, 2, 0, -2][step % 4]
    const coat = hex('#4a4450'), dark = hex('#2c2833'), pale = hex('#77707f'), vest = hex('#b9bcc8'), strap = hex('#6d7284'), leather = hex('#3b3029'), shine = hex('#7d6a58'), glove = hex('#26232c'), skin = hex('#e6b48e'), brown = hex('#2e2320'), lock = hex('#5f4a40')
    const look: Look = { skin, iris: hex('#5a4630'), brow: brown, lips: hex('#9c5f4c'), stern: 1 }
    const cloth: Fill = (x, y) => { const k = (x * 1.2 + y * 0.35 * (x > cx ? -1 : 1) + 120) % 9; return k < 2 ? dark : k > 7.6 ? pale : coat }
    const boot = (q: Pixels, a: Pt[], f: number, toe: number) => { const [x, y] = a[a.length - 1]; limb(q, a, 7, lit(leather, f), 5); q.line(a[0][0] - 1, a[0][1], a[1][0] - 1, a[1][1], lit(shine, f)); const m = a[1]; q.rect(m[0] - 3, m[1] + 2, 7, 2, lit(shine, f)); q.poly([[x - 3, y - 2], [x + 3, y - 2], [x + 3 + toe, y + 5], [x + toe, y + 7], [x - 3 + toe * 0.3, y + 3]], lit(dark, f)) }
    const ballAt = (x: number, y: number) => before(p, q => { q.ellipse(x, y, 6.5, 6.5, ball(hex('#9aa0b0'), x, y, 6.5, 6.5)); for (const r of [-3.5, 0, 3.5]) for (let i = -6; i < 7; i++) q.set(x + i, y + r + Math.sin(i * 0.45 + step * 1.57 + r) * 2, (i + 6) % 4 < 2 ? WHITE : hex('#565c70')) })
    const hand = (q: Pixels, [x, y]: Pt, way: number, f: RGB) => { q.ellipse(x, y, 2.6, 2.6, f); for (const u of [-50, -18, 14, 46]) { const g = (way + u) * 0.01745; bar(q, [x, y], [x + Math.cos(g) * 6, y - Math.sin(g) * 6], 1.8, f, 1.3) } }
    if (side) {
      const x = 56, on = from(x, 1, d)
      before(p, q => { hand(q, [x + 21, 39 + d + s], 15, lit(skin, 0.85)); limb(q, on([3, 41], [12, 42 + s * 0.5], [19, 39 + s]), 6.5, lit(coat, 0.75), 5) })
      before(p, q => q.poly(on([-6, 50], [5, 50], [5, 60], [-3, 66 + z * 0.5], [-14, 76 + z], [-27, 79 + z], [-22, 70 + z * 0.5], [-14, 60]), cloth))
      before(p, q => boot(q, on([1, 56], [9 - s, 65], [3 - s * 2, 77]), 0.75, 3)); before(p, q => boot(q, on([-2, 57], [3 + s, 68], [-5 + s * 2, 80]), 1, 3))
      before(p, q => { q.poly(on([-6, 36], [4, 36], [7, 42], [6, 56], [-6, 56], [-8, 42]), cloth); q.poly(on([2, 37], [5, 37], [7, 43], [6, 57], [3, 57]), vest); for (const v of [42, 47, 52]) q.rect(x + 2, v + d, 5, 1, strap) })
      before(p, q => q.rect(x - 2, 33 + d, 5, 4, lit(skin, 0.75)))
      before(p, q => { profile(q, x, 17 + d, look); q.poly(on([-2, 27], [3, 28], [7, 29], [7, 31], [4, 34], [-1, 33]), (u, v) => ((u + v) % 2 ? hex('#4d372e') : hex('#7d5844'))); q.rect(x + 4, 30 + d, 3, 1, look.lips) })
      before(p, q => { q.poly(on([-4, 30], [-6, 26], [-6, 19], [-4, 15], [-1, 13], [1, 10], [3, 12], [7, 9], [9, 13], [7, 17], [3, 19], [1, 24], [-1, 28]), brown); q.line(x - 3, 17 + d, x + 4, 14 + d, lock); q.line(x - 4, 21 + d, x, 18 + d, lock) })
      before(p, q => { q.poly(on([-7, 33], [1, 34], [5, 38], [-1, 40], [-9, 38]), pale) })
      before(p, q => { hand(q, [x + 13, 33 + d - s], 75, glove); limb(q, on([-3, 41], [4, 48 - s * 0.5], [12, 37 - s]), 7, coat, 5); bar(q, [x + 9, 41 + d - s], [x + 12.5, 36 + d - s], 6, dark); q.line(x - 4, 39 + d, x + 2, 47 + d, pale) })
      ballAt(x + 17, 18 - s); return
    }
    // The tails of the coat, flung out to both sides.
    before(p, q => { q.poly(at([-7, 50], [7, 50], [13, 58], [27, 68 + z], [33, 78 + z], [21, 76 + z], [12, 73], [4, 62], [-4, 62], [-10, 74], [-18, 82 - z], [-22, 84 - z], [-19, 70 - z], [-11, 57]), cloth) })
    before(p, q => boot(q, at([4, 56], [9, 68 + s], [13, 80 + s]), back ? 1 : 0.82, e * 2)); before(p, q => boot(q, at([-3, 56], [-1, 67 - s], [3, 77 - s]), back ? 0.84 : 1, e * 2))
    const raised = () => before(p, q => { const h = P(-20, 38 + s); hand(q, h, back ? 80 : 100, glove); limb(q, [P(-9, 41), P(-17, 47 + s), P(-20, 41 + s)], 7, back ? lit(coat, 0.85) : coat, 5.4); q.line(...P(-10, 39), ...P(-16, 45 + s), pale); bar(q, P(-19, 44 + s), P(-20, 40 + s), 6.4, dark) })
    const flung = () => before(p, q => { const h = P(26, 39 - s); hand(q, h, back ? 160 : 20, skin); limb(q, [P(9, 40), P(17, 42 - s * 0.5), P(24, 40 - s)], 7, back ? coat : lit(coat, 0.85), 5); bar(q, P(21, 41 - s), P(24, 40 - s), 6, dark) })
    if (back) { raised(); flung() }
    before(p, q => {
      q.poly(at([-6, 35], [6, 35], [12, 39], [8, 48], [8, 58], [-8, 58], [-8, 48], [-12, 39]), cloth); if (back) { q.line(cx, 38 + d, cx, 57 + d, dark); q.rect(cx - 7, 50 + d, 14, 2, dark); return }
      q.poly(at([-4, 35], [4, 35], [5, 48], [5, 60], [0, 63], [-5, 60], [-5, 48]), (x, y) => ((x * 2 + y + 90) % 8 < 1.5 ? strap : x > cx + 1 ? lit(vest, 0.84) : vest)); q.rect(cx - 5, 50 + d, 10, 3, dark); q.rect(cx - 1, 50 + d, 3, 3, hex('#dfe6f0')); q.line(cx - 7, 37 + d, cx + 5, 48 + d, dark, 2)
    })
    before(p, q => q.rect(cx - 3, 32 + d, 6, 4, lit(skin, 0.75)))
    if (!back) before(p, q => { for (const k of [-1, 1]) q.ellipse(cx + k * 7.4, 26 + d, 1.6, 2.4, skin); face(q, cx, 17 + d, look); q.poly(at([-7, 26], [-5, 28], [-3, 28], [3, 28], [5, 28], [7, 26], [6, 31], [2, 34], [-2, 34], [-6, 31]), (u, v) => ((u + v) % 2 && v > 29 + d ? brown : hex('#7d5844'))); q.rect(cx - 2, 30 + d, 4, 1, look.lips) })
    before(p, q => { q.poly(at(...(back ? [[-6, 30], [-8, 24], [-8, 17], [-6, 13], [-3, 13], [-2, 10], [1, 12], [4, 9], [5, 12], [8, 13], [8, 24], [6, 30], [0, 32]] : [[-8, 26], [-9, 19], [-7, 14], [-4, 13], [-2, 9], [1, 11], [5, 8], [6, 11], [9, 12], [8, 15], [9, 19], [8, 26], [7, 21], [5, 18], [2, 17], [-2, 19], [-4, 17], [-7, 21]]) as Pt[]), brown); q.line(...P(-5, 17), ...P(-1, 13), lock); q.line(...P(0, 16), ...P(5, 13), lock); if (back) q.line(...P(2, 20), ...P(3, 29), lock) })
    before(p, q => { if (back) q.poly(at([-8, 33], [8, 33], [12, 39], [0, 42], [-12, 39]), pale); else for (const k of [-1, 1]) q.poly([[cx + k * 3, 33 + d], [cx + k * 8, 34 + d], [cx + k * 12, 39 + d], [cx + k * 6, 43 + d], [cx + k * 5, 39 + d]], pale) })
    if (!back) { raised(); flung() }
    ballAt(...P(-20, 22 - s))
  }, spark(p, view, step) {
    const side = view === 'side', k = view === 'back' ? -1 : 1, cx = 60, gold = hex('#ffcf5a'), honey = hex('#d8952e'), blue = hex('#6f9cf4'), sky = hex('#c6dcff')
    const ring = (x: number, y: number, rx: number, ry: number, lean: number, n: number) => { const m = Math.ceil((rx + ry) * 4); for (let i = 0; i < m; i++) { const a = (i / m) * Math.PI * 2, t = (Math.floor((i / m) * 12) + n + step * (n % 2 ? 1 : 11)) % 12, u = Math.cos(a) * rx, v = Math.sin(a) * ry; if (t < 10) behind(p, x + k * (u + v * lean), y + v, t < 3 ? hex('#fff3b8') : t < 7 ? gold : honey) } }
    const far = (u: number) => cx + k * u
    for (const [i, r] of (side ? [10, 20, 30] : [6, 12, 18, 24, 30]).entries()) ring(side ? 28 : far(-24), 42, r * (side ? 0.42 : 0.86), r * 1.25, 0.12, i)
    for (const [i, r] of (side ? [8, 20] : [5, 10, 15, 20]).entries()) ring(side ? 94 : far(34), 36, r * (side ? 0.45 : 0.72), r * 1.3, -0.14, i + 3)
    const way: Pt[] = side ? [[73, 26], [79, 36], [66, 50], [44, 54], [30, 60], [44, 67], [70, 62], [96, 56], [112, 42]] : [[-20, 29], [-11, 36], [-14, 46], [-34, 56], [-50, 55], [-46, 47], [-24, 49], [0, 56], [28, 64], [50, 60], [48, 48], [36, 36], [40, 24], [57, 16]]
    const line = curve(side ? way : way.map(([u, v]) => [far(u), v] as Pt), 48)
    line.forEach(([x, y], i) => { const hid = side && y < 58 && x < 62 && x > 36, n = (i - step * 20 + 800) % 80, r = n < 24 ? 2 : 1, put = (a: number, b: number, c: RGB) => (hid ? behind(p, a, b, c) : p.set(a, b, c)); put(x, y - 1, blue); put(x, y + r, blue); put(x, y, n < 40 ? WHITE : sky); if (r > 1) put(x, y + 1, sky) })
  } },

  /** The dryad of Witherbloom with something brewed for you: olive skin, eyes like embers, and for hair a great heap of leaves and vines with red berries in it, tumbling down to her waist; a sage cape sewn with circles and a toothed hem; and in both hands a gnarled green cup that steams. */
  dina: { w: 66, h: 80, body: 49, glow: 0.05, paint(p, view, step) {
    const s = legs(step), d = sink(step), side = view === 'side', back = view === 'back', e = back ? -1 : 1, foot = 77, cx = side ? 29 : 34, at = from(cx, e, d), P = (u: number, v: number) => at([u, v])[0], w = [0, 1.5, 0, -1.5][step % 4]
    const skin = hex('#98a06c'), dim = lit(skin, 0.78), deep = hex('#1d3322'), leafy = hex('#356034'), fresh = hex('#6b9a45'), berry = hex('#f0502a'), sage = hex('#a3ab7c'), moss = hex('#7b8459'), seam = hex('#d8dfae'), gown = hex('#4c4a38'), fold = hex('#35342a'), plum = hex('#4a3a3e'), cup = hex('#4c5c2c'), vein = hex('#8a9a48'), brew = hex('#eaff7a')
    const look: Look = { skin, iris: hex('#ff8a2c'), white: hex('#ffd84a'), brow: deep, lips: hex('#6a4038'), lash: true, glance: -1, stern: 1 }
    const leaf = (q: Pixels, [x, y]: Pt, a: number, r: number, f: RGB) => { const g = a * 0.01745, u = Math.cos(g), v = -Math.sin(g); q.poly([[x, y], [x + u * r * 0.5 - v * r * 0.3, y + v * r * 0.5 + u * r * 0.3], [x + u * r, y + v * r], [x + u * r * 0.5 + v * r * 0.3, y + v * r * 0.5 - u * r * 0.3]], f); q.line(x + u, y + v, x + u * r * 0.7, y + v * r * 0.7, lit(f, 1.25)) }
    const leaves = (at: [number, number, number, number][], t = 1) => at.forEach(([u, v, a, r], i) => before(p, q => leaf(q, P(u, v), e < 0 ? 180 - a : a, r, lit([leafy, fresh, leafy][i % 3], t))))
    const berries = (...a: Pt[]) => a.forEach(([u, v]) => before(p, q => { const [x, y] = P(u, v); q.rect(Math.round(x) - 1, Math.round(y) - 1, 3, 2, berry); q.rect(Math.round(x) - 1, Math.round(y) + 1, 2, 1, hex('#b0341e')); q.set(Math.round(x) - 1, Math.round(y) - 1, hex('#ffc08a')) }))
    const strand = (q: Pixels, a: Pt[], r: number) => { const c = curve(at(...a)); limb(q, c, r, deep, 2); c.forEach(([x, y], i) => { if (i % 4 === 0) leaf(q, [x, y], i % 8 ? 235 : 305, 5, i % 3 ? leafy : fresh) }) }
    const teeth = (l: number, r: number, v: number, n: number): Pt[] => Array.from({ length: n * 2 + 1 }, (_, i) => [l + ((r - l) * i) / (n * 2), v + (i % 2 ? 4 : 0)] as Pt).reverse()
    const skirt = (l: number, r: number) => before(p, q => {
      q.poly([[cx - 7, 52 + d], [cx + 7, 52 + d], [cx + r * 0.8 + w * 0.5, 64], [cx + r + w, foot], [cx + l + w, foot], [cx + l * 0.8 + w * 0.5, 64]], (x, y) => ((x * 1.2 + Math.sin(y * 0.14) * 2 + 120) % 8 < 2 ? fold : gown))
      if (!back) q.poly([[cx - (side ? 0 : 4), 52 + d], [cx + 5, 52 + d], [cx + 7 + w + s, foot - 3], [cx + 4 + w + s, foot], [cx - (side ? -1 : 5) + w + s, foot - 2]], (x, y) => ((y + Math.floor(Math.abs(x - cx - w) * 0.8)) % 8 === 0 ? seam : moss))
      for (let x = cx + l + 1 + w; x < cx + r + w - 2; x += 5) q.poly([[x, foot], [x + 2.5, foot - 4], [x + 5, foot]], sage)
    })
    // The sign sewn on her cape: a circle with arcs across it.
    const sign = (q: Pixels, x: number, y: number) => { for (const [u, v] of [[-2, -5], [-1, -5], [0, -5], [1, -5], [2, -5], [-2, 5], [-1, 5], [0, 5], [1, 5], [2, 5], [-5, -2], [-5, -1], [-5, 0], [-5, 1], [-5, 2], [5, -2], [5, -1], [5, 0], [5, 1], [5, 2], [-4, -3], [-3, -4], [4, -3], [3, -4], [-4, 3], [-3, 4], [4, 3], [3, 4], [-4, -1], [-3, 0], [-2, 1], [-1, 1], [0, 1], [1, 1], [2, 1], [3, 0], [4, -1], [1, -4], [0, -3], [-1, -2], [-1, -1], [-1, 0], [-1, 2], [0, 3], [1, 4]]) if (q.solid(Math.round(x + u), Math.round(y + v))) q.set(Math.round(x + u), Math.round(y + v), seam) }
    const brewed = (x: number, y: number) => before(p, q => { q.poly([[x - 6, y - 5], [x + 6, y - 5], [x + 5, y + 2], [x + 2, y + 5], [x + 3, y + 8], [x - 3, y + 8], [x - 2, y + 5], [x - 5, y + 2]], (a, b) => ((a * 2 + b + 120) % 7 < 2 ? vein : a > x + 2 ? lit(cup, 0.72) : cup)); q.rect(x - 6, y - 5, 12, 2, brew); q.rect(x - 4, y - 5, 8, 1, WHITE) })
    if (side) {
      before(p, q => strand(q, [[-3, 20], [-10, 32], [-10, 46], [-13 - w, 60]], 8))
      before(p, q => { limb(q, at([3, 41], [8, 49], [16, 47 + s * 0.5]), 5, lit(plum, 0.8), 4); q.ellipse(cx + 18, 46 + d + s * 0.5, 2.6, 2.6, dim) })
      skirt(-11, 11)
      before(p, q => { q.poly(at([-5, 35], [4, 35], [8, 42], [7, 54], [-6, 54], [-7, 42]), moss) })
      before(p, q => { q.rect(cx - 2, 31 + d, 6, 5, dim); q.rect(cx - 3, 34 + d, 8, 2, INK) })
      before(p, q => profile(q, cx + 1, 17 + d, look))
      const c: Pt = [cx + 20, 42 + d + s * 0.5]; brewed(...c)
      before(p, q => { limb(q, at([-1, 42], [2, 52], [13, 50 + s * 0.5]), 6, plum, 4); q.poly([[c[0] - 7, c[1] + 6], [c[0] - 3, c[1] + 8], [c[0] + 5, c[1] + 7], [c[0] + 6, c[1] + 9], [c[0] - 2, c[1] + 11], [c[0] - 8, c[1] + 10]], skin) })
      before(p, q => { q.poly([...at([-5, 36], [3, 36], [6, 42], [7, 48]), ...at(...teeth(-9, 7, 48, 3))], (x, y) => (x < cx - 4 ? moss : y < 38 + d ? seam : sage)); sign(q, cx + 1, 44 + d) })
      before(p, q => { strand(q, [[-4, 16], [-7, 28], [-5, 40], [-9 + w, 54]], 7) })
      before(p, q => q.poly(at([-7, 28], [-8, 18], [-6, 10], [0, 6], [7, 10], [9, 17], [5, 20], [1, 24], [-2, 30]), deep))
      leaves([[-5, 27, 260, 8], [-2, 22, 265, 8], [2, 19, 280, 7], [6, 16, 300, 7], [-7, 20, 220, 8], [-4, 15, 190, 7], [1, 13, 320, 8]])
      before(p, q => q.ellipse(cx - 4, 9 + d, 8, 6, deep)); leaves([[-9, 12, 200, 7], [-10, 8, 165, 6], [-6, 6, 120, 5], [-2, 7, 70, 5], [2, 8, 30, 7], [-4, 11, 340, 8], [-7, 13, 230, 7]]); berries([-7, 9], [1, 11], [-5, 24], [-8, 38])
      return
    }
    const load = () => { const c = P(-9, 46 + s * 0.5); brewed(...c); return c }
    const sleeves = () => { before(p, q => limb(q, at([-10, 42], [-16, 52], [-15, 50]), 5.4, plum, 4)); before(p, q => limb(q, at([11, 43], [13, 55], [2, 57]), 5.4, lit(plum, 0.9), 4.4)) }
    const hands = (c: Pt) => { before(p, q => { q.ellipse(c[0] - 6.5, c[1] + 1, 2.4, 3.4, skin); q.rect(c[0] - 8, c[1], 4, 1, dim); q.rect(c[0] - 8, c[1] + 2, 4, 1, dim) }); before(p, q => q.poly([[c[0] - 6, c[1] + 6], [c[0] - 2, c[1] + 8], [c[0] + 5, c[1] + 7], [c[0] + 12, c[1] + 8], [c[0] + 12, c[1] + 12], [c[0] + 3, c[1] + 12], [c[0] - 4, c[1] + 10]], skin)) }
    if (back) load(); else before(p, q => { strand(q, [[-6, 20], [-10, 34], [-11, 48], [-13 + w, 60]], 6); strand(q, [[6, 20], [11, 32], [12, 46], [14 + w, 64]], 9) })
    skirt(-13, 13)
    if (back) for (const k of [-1, 1]) before(p, q => limb(q, at([k * 10, 42], [k * 13, 50]), 5.4, plum))
    before(p, q => q.poly(at([-7, 36], [7, 36], [8, 54], [-8, 54]), moss))
    before(p, q => { q.rect(cx - 3, 31 + d, 6, 6, dim); q.rect(cx - 4, 34 + d, 8, 2, INK) })
    if (!back) sleeves()
    before(p, q => {
      if (back) { q.poly([...at([-6, 35], [6, 35], [14, 41], [16, 50]), ...at(...teeth(-16, 16, 50, 6))], x => (x > cx + 9 ? moss : sage)); return }
      for (const k of [-1, 1]) q.poly([...at([k * 3, 35], [k * 10, 37], [k * 15, 44], [k * 16, 48]), ...at(...teeth(k * 6, k * 16, 47, 2))], (_, y) => (y < 38 + d ? seam : k > 0 ? lit(sage, 0.9) : sage)); sign(q, cx + 10, 43 + d)
      q.poly(at([-4, 36], [0, 39], [4, 36], [5, 41], [0, 44], [-5, 41]), seam); q.rect(cx - 1, 40 + d, 2, 2, GOLD)
    })
    if (!back) hands(load())
    if (!back) before(p, q => face(q, cx, 18 + d, look))
    else before(p, q => { q.poly(at([-9, 16], [9, 16], [11, 30], [10, 44], [6, 52 + w], [0, 58 + w], [-7, 53 + w], [-10, 44], [-11, 30]), deep); for (let r = 0; r < 6; r++) for (let u = -2; u <= 2; u++) leaf(q, P(u * 4 + (r % 2 ? 2 : 0), 22 + r * 6), 270 + u * 14, 7.5, (r + u + 9) % 3 ? leafy : fresh) })
    before(p, q => q.poly(at(...(back ? [[-9, 24], [-10, 16], [-6, 9], [6, 9], [10, 16], [9, 24]] : [[-9, 28], [-10, 19], [-7, 11], [0, 8], [7, 11], [10, 19], [9, 29], [7, 22], [0, 20], [-7, 22]]) as Pt[]), deep))
    if (!back) leaves([[-8, 21, 262, 9], [8, 21, 278, 10], [-6, 17, 250, 8], [6, 17, 290, 8], [-3, 16, 262, 7], [3, 16, 280, 7], [0, 15, 268, 7], [-7, 14, 215, 7], [7, 14, 325, 7]])
    if (back) leaves([[-7, 24, 262, 9], [-3, 25, 268, 9], [1, 25, 272, 9], [5, 25, 275, 9], [8, 23, 285, 9], [-8, 18, 250, 9], [-4, 18, 262, 9], [0, 18, 270, 9], [4, 18, 280, 9], [8, 17, 295, 9], [-6, 13, 245, 8], [-1, 13, 265, 8], [4, 13, 290, 8]])
    before(p, q => q.ellipse(...P(2, 9), 9, 6, deep))
    leaves([[-5, 11, 200, 7], [-5, 8, 160, 6], [-2, 6, 120, 5], [2, 6, 90, 5], [6, 7, 55, 5], [9, 9, 20, 6], [8, 12, 335, 7], [4, 9, 315, 7], [0, 9, 225, 7], [2, 11, 275, 6]])
    berries([-3, 9], [7, 7], ...(back ? [[-5, 26], [5, 36], [-3, 44]] : [[10, 27]]) as Pt[])
  }, spark(p, view, step) {
    const side = view === 'side', back = view === 'back', d = sink(step), k = side ? 1 : back ? 1 : -1, x = side ? 49 : back ? 43 : 25, y = side ? 35 : 39
    const wisp = (o: number, tall: number, f: RGB, wide: number) => { for (let i = 0; i < tall; i++) { const t = i / tall, u = Math.round(x + o * (1 - t * 0.4) + k * t * 9 + Math.sin(i * 0.34 - step * 1.57 + o) * (0.6 + t * 1.6)), r = Math.round(wide * Math.sin(Math.min(1, t * 1.2 + 0.25) * 3)); for (let j = 0; j <= r; j++) { const c = j === r && r ? lit(f, 0.78) : f; if (view === 'front' && u + j < 30) p.set(u + j, y + d - i, c); else behind(p, u + j, y + d - i, c) } } }
    wisp(-3, 20, hex('#a3c84a'), 2); wisp(3, 23, hex('#bfe060'), 2); wisp(0, 31, hex('#eaffa0'), 1)
  } },

  /** The young scholar of Lorehold: a stout grey elephant in a leather flying cap, ears spread wide, a trunk wound with straps and curled at the tip, in a wine red coat with gold braid, buckles and red stones, a great book on his hip; over his open hand floats an old stone head that breaks apart and shines, and its shards drift round him. */
  quintorius: { w: 112, h: 84, body: 45, glow: 0.06, paint(p, view, step) {
    const s = legs(step), d = sink(step), side = view === 'side', back = view === 'back', e = back ? -1 : 1, foot = 81, cx = side ? 46 : back ? 51 : 61, at = from(cx, e, d), P = (u: number, v: number) => at([u, v])[0], flap = [0, 2, 0, -1][step % 4], curl = [0, 1, 0, -1][step % 4]
    const hide = hex('#96908e'), dim = hex('#6f6a6c'), inner = hex('#a8584c'), cap = hex('#7a4630'), ridge = hex('#a8683f'), wine = hex('#96302c'), dark = hex('#641f24'), tan = hex('#c8a06a'), trouser = hex('#4a3c36'), boot = hex('#33272a'), strap = hex('#2e2429'), gem = hex('#ff3c34'), ivory = hex('#f0e4c8'), book = hex('#5c3a2a')
    const coat: Fill = (x, y) => ((x * 1.1 + y * 0.2 + 120) % 10 < 2 ? dark : wine)
    const leg = (q: Pixels, x: number, lift: number, f: number, toe = 0) => { q.poly([[x - 6, 58 + d], [x + 6, 58 + d], [x + 5, foot - 9 - lift], [x - 5, foot - 9 - lift]], lit(trouser, f)); q.rect(x - 5, foot - 10 - lift, 10 + toe, 10, lit(boot, f)); q.rect(x - 5, foot - 10 - lift, 10, 2, lit(tan, f * 0.8)); q.rect(x - 6, foot - 2 - lift, 13 + toe, 3, lit(boot, f * 0.8)) }
    const arm = (q: Pixels, a: Pt[], f: number, way: number, open = true) => {
      const [x, y] = a[a.length - 1], m = a[a.length - 2]
      if (open) for (const u of [-42, -12, 18, 62]) { const g = (way + u) * 0.01745; bar(q, [x, y], [x + Math.cos(g) * 7, y - Math.sin(g) * 7], 2.8, lit(hide, f), 2) }
      q.ellipse(x, y, 3.6, 3.6, lit(hide, f)); limb(q, a.slice(0, -1), 9, (u, v) => lit((coat as (x: number, y: number) => RGB)(u, v), f), 7.5); bar(q, m, [m[0] + (x - m[0]) * 0.7, m[1] + (y - m[1]) * 0.7], 7, lit(tan, f * 0.85)); const c: Pt = [m[0] + (x - m[0]) * 0.3, m[1] + (y - m[1]) * 0.3]; bar(q, c, [c[0] + (x - m[0]) * 0.15, c[1] + (y - m[1]) * 0.15], 7, lit(strap, f)); bar(q, [m[0] - (x - m[0]) * 0.1, m[1] - (y - m[1]) * 0.1], m, 9.5, lit(GOLD, f))
    }
    const tome = (x: number, y: number) => before(p, q => { q.poly([[x - 7, y - 4], [x + 6, y - 5], [x + 7, y + 7], [x - 6, y + 8]], book); q.rect(x - 6, y + 5, 12, 2, ivory); q.rect(x - 4, y - 5, 2, 13, tan); q.rect(x + 3, y - 5, 2, 13, tan); q.rect(x - 1, y, 3, 2, GOLD) })
    /** The old stone head, its back half still whole, its face in pieces. */
    const relic = (x: number, y: number, k: number) => {
      const stone = hex('#a39a90'), shade = hex('#6a625f')
      before(p, q => { q.poly([[x - k * 11, y], [x - k * 10, y - 6], [x - k * 6, y - 10], [x, y - 11], [x + k * 4, y - 9], [x + k * 2, y - 5], [x + k * 3, y - 2], [x - k * 1, y], [x - k * 2, y + 4], [x - k * 5, y + 3], [x - k * 7, y + 6]], (_, b) => (b > y - 1 ? shade : b < y - 7 ? lit(stone, 1.2) : stone)); q.line(x - k * 7, y - 8, x - k * 5, y - 4, shade); q.line(x - k * 5, y - 4, x - k * 7, y - 1, shade) }); before(p, q => thorn(q, [x - k * 1, y - 9], [x + k * 1, y - 15], 4.5, stone))
      before(p, q => { q.poly([[x + k * 7, y - 8], [x + k * 10, y - 6], [x + k * 11, y - 2], [x + k * 14, y + 2], [x + k * 11, y + 3], [x + k * 12, y + 5], [x + k * 11, y + 6], [x + k * 10, y + 10], [x + k * 5, y + 8], [x + k * 6, y + 2], [x + k * 5, y - 3]], stone); q.rect(x + k * 9 - 1, y - 2, 2, 2, INK); q.rect(x + k * 10 - 1, y + 5, 2, 1, INK) })
    }
    const shard = (x: number, y: number, r: number, n: number) => before(p, q => { const v = y + [0, 1, 2, 1][(step + n) % 4], m = n % 2 ? -1 : 1; q.poly([[x - m * r, v + r * 0.3], [x - m * r * 0.4, v - r * 1.3], [x + m * r, v - r * 0.5], [x + m * r * 0.5, v + r]], a => (a < x ? hex('#9a918a') : hex('#5f5858'))) })
    const trunk = (a: Pt[], bands: number[]) => before(p, q => { const t = curve(a, 10); t.forEach(([x, y], i) => { const r = (side ? 5 : 4.4) - (2.1 * i) / t.length; q.ellipse(x, y, r, r, (u, v) => (bands.includes(Math.floor(i / 3)) ? (i % 3 ? tan : strap) : i % 4 === 0 ? dim : (u - x) + (v - y) * 0.4 > r * 0.4 ? dim : hide)) }); const [x, y] = t[t.length - 1]; q.rect(x - 1, y - 1, 2, 2, dark) })
    if (side) {
      shard(18, 26, 3, 0); shard(12, 48, 2.6, 2); shard(92, 54, 3, 1); shard(24, 66, 2, 3)
      before(p, q => leg(q, cx - s * 6, s > 0 ? 2 : 0, 0.74, 1))
      before(p, q => arm(q, at([4, 45], [18, 47 - s * 0.5], [28, 40 - s], [34, 36 - s]), 0.84, 70)); relic(cx + 36, 18 - s, 1)
      before(p, q => leg(q, cx + s * 6, s < 0 ? 2 : 0, 1, 2))
      before(p, q => { q.poly(at([-10, 40], [5, 38], [12, 48], [12, 60], [-2, 66 + curl], [-14, 67 + curl], [-13, 50]), coat); q.line(...P(12, 60), ...P(-2, 66 + curl), GOLD); q.line(...P(-2, 66 + curl), ...P(-13, 66 + curl), GOLD); q.rect(cx - 13, 56 + d, 25, 3, strap); q.rect(cx + 7, 56 + d, 3, 3, GOLD); q.line(...P(-6, 40), ...P(10, 54), strap, 2); q.rect(cx + 6, 46 + d, 4, 3, gem) })
      tome(cx - 4, 61 + d)
      trunk(at([14, 28], [20, 37], [20, 47], [25, 54 + curl], [33, 53 + curl], [35, 47 + curl * 2], [31, 46 + curl * 2]), [3, 5, 8, 10])
      before(p, q => { q.ellipse(cx + 6, 25 + d, 12, 11.5, ball(hide, cx + 6, 25 + d, 12, 11.5)); q.poly(at([12, 18], [19, 26], [19, 33], [10, 35]), hide) })
      before(p, q => thorn(q, P(14, 34), P(23, 37), 4, ivory)); before(p, q => bar(q, P(13.5, 34), P(15.5, 34.8), 4, GOLD))
      before(p, q => { q.poly(at([-7, 26], [-5, 17], [2, 12], [11, 13], [17, 19], [15, 22], [9, 21], [4, 27], [3, 36], [-1, 36]), cap); for (const v of [[-5, 20, 12, 15], [-2, 16, 9, 13]]) q.line(cx + v[0], v[1] + d, cx + v[2], v[3] + d, ridge, 2); q.line(...P(9, 21), ...P(16, 21), GOLD); q.line(...P(0, 27), ...P(1, 35), ridge) })
      p.rect(cx + 11, 24 + d, 3, 3, WHITE); p.rect(cx + 12, 24 + d, 2, 3, hex('#8a5a2a')); p.rect(cx + 13, 25 + d, 1, 1, INK); p.line(cx + 10, 23 + d, cx + 14, 22 + d, dim)
      before(p, q => { q.poly(at([2, 21], [-4, 15 - flap], [-14 - flap, 14 - flap], [-20 - flap, 22], [-17 - flap, 33], [-8, 38], [-1, 33]), hide); q.poly(at([0, 23], [-5, 18 - flap], [-13 - flap, 17 - flap], [-17 - flap, 23], [-14 - flap, 31], [-7, 34], [-2, 31]), inner) })
      before(p, q => arm(q, at([-4, 46], [-6, 53], [2 + s, 57], [10 + s, 58]), 1, 0, false))
      return
    }
    for (const [u, v, r, n] of [[-44, 42, 3, 0], [-36, 62, 3.4, 1], [34, 24, 2.6, 2], [37, 58, 3, 3], [-22, 8, 2, 2], [-48, 28, 2, 3]]) shard(P(u, 0)[0], v, r, n)
    for (const k of [-1, 1]) before(p, q => leg(q, cx + k * 7, k * s > 0 ? 3 : 0, k > 0 ? 0.84 : 1))
    const offer = () => { const y = s; before(p, q => arm(q, [P(-12, 45), P(-20, 49 + y * 0.5), P(-28, 42 + y), P(-33, 37 + y)], back ? 0.86 : 1, back ? 75 : 105)) }, other = () => before(p, q => arm(q, [P(12, 45), P(20, 52 - s), P(19, 58 - s), P(14, 60 - s)], back ? 1 : 0.86, 0, false))
    if (back) { offer(); relic(...P(-37, 18 + s), 1) }
    before(p, q => {
      q.poly(at([-8, 38], [8, 38], [15, 44], [14, 56], [17, 66 + curl], [6, 67], [0, 63], [-6, 67], [-17, 66 - curl], [-14, 56], [-15, 44]), coat); for (const k of [-1, 1]) q.line(...P(k * 17, 65 + curl * k), ...P(k * 6, 66), GOLD)
      q.rect(cx - 14, 57 + d, 28, 3, strap)
      if (back) { q.line(cx, 42 + d, cx, 64 + d, dark); q.line(...P(-10, 42), ...P(11, 56), strap, 2); return }
      q.rect(cx - 2, 57 + d, 4, 3, GOLD); q.line(...P(1, 40), ...P(1, 56), GOLD); q.line(...P(12, 42), ...P(-9, 56), strap, 2); for (const [u, v] of [[5, 44], [9, 48]]) { q.rect(cx + u - 1, v - 1 + d, 7, 5, GOLD); q.rect(cx + u, v + d, 5, 3, gem); q.rect(cx + u, v + d, 2, 1, hex('#ffb0a0')) }
    })
    if (!back) tome(cx - 8, 62 + d); else tome(cx + 9, 62 + d)
    other()
    for (const k of [-1, 1]) before(p, q => { const f = k * e > 0 ? 0.84 : 1; q.poly(at([k * 7, 20], [k * 14, 13 - flap], [k * (23 + flap), 13 - flap], [k * (27 + flap), 21], [k * (23 + flap), 32], [k * 15, 38], [k * 8, 33]), lit(hide, f)); if (!back) q.poly(at([k * 9, 22], [k * 15, 17 - flap], [k * (22 + flap), 17 - flap], [k * (24 + flap), 22], [k * (20 + flap), 30], [k * 14, 34], [k * 9, 31]), lit(inner, f)); else q.line(...P(k * 10, 25), ...P(k * (22 + flap), 21), dim) })
    before(p, q => { q.ellipse(cx, 25 + d, 11.5, 12, ball(hide, cx, 25 + d, 11.5, 12)); if (!back) q.poly(at([-9, 27], [9, 27], [6, 37], [-6, 37]), hide) })
    before(p, q => {
      if (back) { q.ellipse(cx, 24 + d, 11.5, 12, cap); q.rect(cx - 10, 33 + d, 20, 2, GOLD); for (const u of [-6, 0, 6]) q.line(cx + u * 0.5, 13 + d, cx + u, 32 + d, ridge, 2); return }
      q.poly(at([-12, 30], [-12, 21], [-8, 14], [-3, 11], [3, 11], [8, 14], [12, 21], [13, 32], [11, 33], [10, 23], [5, 20], [0, 22], [-5, 20], [-10, 23], [-11, 33], [-13, 32]), cap); for (const u of [-5, 0, 5]) q.line(...P(u * 0.6, 12), ...P(u * 1.3, 18), ridge, 2); q.line(...P(-8, 21), ...P(-4, 19), GOLD); q.line(...P(-4, 19), ...P(0, 21), GOLD); q.line(...P(0, 21), ...P(4, 19), GOLD); q.line(...P(4, 19), ...P(8, 21), GOLD)
    })
    if (back) return
    for (const k of [-1, 1]) { const x = cx + (k < 0 ? -10 : 6); p.rect(x, 25 + d, 4, 3, WHITE); p.rect(x, 25 + d, 3, 3, hex('#8a5a2a')); p.rect(x, 26 + d, 2, 2, INK); p.rect(x, 24 + d, 4, 1, dim); p.rect(x, 28 + d, 4, 1, dim) }
    for (const k of [-1, 1]) { before(p, q => thorn(q, P(k * 6, 34), P(k * 12, 42), 4.4, ivory)); before(p, q => bar(q, P(k * 6.5, 34.5), P(k * 7.6, 36), 4, GOLD)) }
    offer(); relic(...P(-37, 18 + s), -1)
    trunk(at([0, 28], [0, 36], [-1, 46], [-8, 53 + curl], [-17, 52 + curl], [-20, 46 + curl * 2], [-15, 44 + curl * 2]), [4, 6, 9, 11])
  }, spark(p, view, step) {
    // What shines out of the broken head, between its face and the rest.
    const s = legs(step), side = view === 'side', k = view === 'front' ? -1 : 1, x = (side ? 82 : view === 'back' ? 88 : 24) + k * 4, y = 18 + (side ? -s : s), hot = hex('#fff6d8'), warm = hex('#ffd88a')
    for (const [a, r] of [[75, 15], [25, 17], [-20, 15], [-75, 14], [-125, 12], [150, 15], [110, 13]]) { const g = (a + (step % 2) * 8) * 0.01745; for (let i = 3; i < r; i += 0.5) behind(p, x + k * Math.cos(g) * i, y - Math.sin(g) * i, i < 9 ? hot : warm) }
    for (let v = -5; v < 7; v++) p.set(x + (v % 3 === 0 ? k : 0), y + v, v % 4 ? hot : warm); p.rect(x - 1, y - 1, 3, 4, hot)
  } },

  /** The youngest and quickest of Quandrix, solving something: a great soft puff of black curls with gold bands in front, round spectacles too big for her and full of blue light, a stiff shoulder plate like a folded chart, a dress of white, blue and gold facets, bangles, and between her hands a shining figure of lines and circles that turns as she walks. */
  zimone: { w: 76, h: 70, body: 47, glow: 0.05, paint(p, view, step) {
    const s = legs(step), d = sink(step), side = view === 'side', back = view === 'back', e = back ? -1 : 1, foot = 67, cx = side ? 32 : 36, at = from(cx, e, d), P = (u: number, v: number) => at([u, v])[0], w = [0, 1.5, 0, -1.5][step % 4]
    const skin = hex('#93603f'), dim = lit(skin, 0.78), coil = hex('#2c2227'), curl = hex('#5b4244'), sky = hex('#4f93dc'), deep = hex('#2f62ac'), ice = hex('#b4dcf4'), snow = hex('#eef6fa'), sand = hex('#dcc272'), plate = hex('#5a7fa8'), net = hex('#f0d48a'), glass = hex('#a8e4f4'), shoe = hex('#34466e')
    const look: Look = { skin, iris: hex('#3a2a24'), brow: coil, lips: hex('#b0584e'), lash: true, glance: 1 }
    const puff = (x: number, y: number, rx: number, ry: number) => before(p, q => { for (let i = 0; i < 14; i++) { const a = (i / 14) * 6.283; q.ellipse(x + Math.cos(a) * (rx - 2), y + Math.sin(a) * (ry - 2) + (i % 2), 3, 3, coil) } q.ellipse(x, y, rx - 1, ry - 1, coil); for (let v = -ry + 2; v < ry - 1; v += 4) for (let u = -rx + 2; u < rx - 2; u += 5) { const a = x + u + ((v + 40) % 8 < 4 ? 2 : 0), b = y + v; if ((u / rx) ** 2 + (v / ry) ** 2 < 0.8) { q.rect(a, b, 2, 1, curl); q.set(a + 2, b + 1, curl) } } })
    const foots = (x: number, lift: number, f: number, toe = 0) => before(p, q => { q.rect(x - 2, 56, 4, foot - 56 - lift, lit(skin, f)); q.rect(x - 3, foot - 3 - lift, 6 + toe, 4, lit(shoe, f)); q.rect(x - 3, foot - 3 - lift, 6, 1, lit(net, f)) })
    /** A skirt of flat pieces, each its own color, with gold along the seams. */
    const skirt = (l: number, r: number) => before(p, q => {
      const top = 46 + d, low = foot - 6, n = 5, x = (t: number, y: number) => { const k = (y - top) / (low - top); return cx - 6 + 12 * t + (l + 6 + (r - l - 12) * t) * Math.min(1, k * 1.05) * (0.75 + k * 0.25) + w * k }
      for (let i = 0; i < n; i++) { const a = i / n, b = (i + 1) / n, m = low - 7 + (i % 2) * 5, u: Pt[] = [[x(a, top), top], [x(b, top), top], [x(b, m), m], [x(a, m - 4), m - 4]]; q.poly(u, [sky, ice, snow, ice, deep][(i + (back ? 1 : 0)) % n]); q.poly([[x(a, m - 4), m - 4], [x(b, m), m], [x(b, low), low + (i % 2 ? 2 : 0)], [x(a, low), low + (i % 2 ? 0 : 2)]], [sand, sky, deep, sand, sky][(i + (back ? 2 : 0)) % n]); q.line(x(a, m - 4), m - 4, x(b, m), m, net); if (i) q.line(x(a, top), top, x(a, low), low, [deep, sky, sky, deep][i - 1]) }
    })
    const chart = (q: Pixels, a: Pt[], f: number) => { q.poly(a, lit(plate, f)); const [m, n, o, r] = a, mid = (u: Pt, v: Pt, t = 0.5): Pt => [u[0] + (v[0] - u[0]) * t, u[1] + (v[1] - u[1]) * t], g = lit(net, f); for (const [u, v] of [[m, n], [n, o], [o, r], [r, m], [mid(m, n), mid(o, r)], [mid(n, o), mid(r, m)], [mid(m, n), mid(n, o)]]) q.line(...u, ...v, g) }
    const arm = (q: Pixels, a: Pt[], f: number, up: boolean) => { limb(q, a, 4.6, lit(skin, f), 3.6); const [x, y] = a[a.length - 1], m = a[a.length - 2], c: Pt = [m[0] + (x - m[0]) * 0.72, m[1] + (y - m[1]) * 0.72]; q.ellipse(x, y, 2.5, 2.5, lit(skin, f)); if (up) { q.rect(x - 1, y - 4, 1, 3, lit(skin, f)); q.rect(x + 1, y - 4, 1, 3, lit(skin, f)) } q.rect(c[0] - 2, c[1] - 1, 4, 1, GOLD); q.rect(c[0] - 2, c[1] + 1, 4, 1, GOLD) }
    if (side) {
      foots(cx - s * 4, s > 0 ? 2 : 0, 0.75); foots(cx + s * 4, s < 0 ? 2 : 0, 1, 1)
      before(p, q => arm(q, at([3, 37], [11, 40], [20, 34 + s * 0.5]), 0.8, true))
      skirt(-12, 12)
      before(p, q => { q.poly(at([-5, 33], [4, 33], [6, 38], [5, 47], [-5, 47]), slab(sky, cx - 5, 11)); q.poly(at([1, 33], [4, 33], [6, 38], [5, 47], [2, 47]), snow); q.rect(cx - 5, 45 + d, 11, 2, sand) })
      before(p, q => { q.rect(cx - 2, 29 + d, 5, 5, dim); q.rect(cx - 2, 32 + d, 6, 2, snow) })
      puff(cx - 7, 14 + d, 13, 11)
      before(p, q => profile(q, cx + 1, 15 + d, look))
      before(p, q => { q.poly(at([-5, 27], [-6, 17], [-2, 12], [5, 12], [8, 15], [7, 19], [2, 20], [0, 26]), coil); for (const [a, b, c, g] of [[1, 21, -3, 15], [4, 18, -2, 13], [7, 16, 1, 12]]) q.line(cx + a, b + d, cx + c, g + d, hex('#d8a850')) }); p.set(cx - 1, 27 + d, GOLD); p.set(cx - 1, 28 + d, GOLD)
      before(p, q => { q.ellipse(cx + 6, 23.5 + d, 3.6, 4, GOLD); q.ellipse(cx + 6, 23.5 + d, 2.5, 3, glass); q.line(cx, 22 + d, cx + 3, 22 + d, GOLD) }); p.rect(cx + 6, 23 + d, 2, 2, INK); p.set(cx + 5, 21 + d, WHITE)
      before(p, q => chart(q, at([-3, 31], [5, 35], [1, 46], [-10, 40]), 1))
      before(p, q => arm(q, at([0, 42], [6, 48], [16, 45 - s * 0.5]), 1, false))
      return
    }
    for (const k of [-1, 1]) foots(cx + k * 4, k * s > 0 ? 3 : 0, k > 0 ? 0.84 : 1)
    const lift = () => before(p, q => arm(q, at([9, 38], [20, 42], [23, 33 + s * 0.5]), back ? 1 : 0.9, true)), hold = () => before(p, q => arm(q, at([-9, 40], [-5, 48], [9, 45 - s * 0.5]), back ? 0.9 : 1, false))
    if (back) lift()
    skirt(-16, 16)
    before(p, q => { q.poly(at([-7, 32], [7, 32], [8, 36], [6, 47], [-6, 47], [-8, 36]), slab(sky, cx - 8, 16)); if (!back) { q.poly(at([-3, 34], [3, 34], [4, 47], [-4, 47]), snow); q.line(...P(-5, 34), ...P(-3, 46), net); q.line(...P(5, 34), ...P(3, 46), net) } q.rect(cx - 6, 45 + d, 12, 2, sand) })
    before(p, q => { q.rect(cx - 3, 30 + d, 6, 4, dim); q.rect(cx - 4, 32 + d, 8, 2, snow); if (!back) { q.rect(cx - 4, 35 + d, 8, 1, INK); q.rect(cx - 1, 34 + d, 2, 3, GOLD) } })
    if (!back) puff(...P(-4, 13), 15, 10)
    before(p, q => chart(q, at([6, 33], [13, 32], [16, 41], [9, 42]), back ? 1 : 0.84))
    before(p, q => chart(q, at([-6, 33], [-13, 27], [-19, 38], [-11, 46]), back ? 0.9 : 1))
    if (back) { puff(...P(-2, 17), 14.5, 14); return }
    before(p, q => { for (const k of [-1, 1]) q.ellipse(cx + k * 7.4, 24 + d, 1.6, 2.2, skin); face(q, cx, 15 + d, look) })
    before(p, q => { q.poly(at([-8, 24], [-9, 17], [-6, 12], [0, 10], [7, 13], [9, 18], [8, 24], [6, 19], [2, 17], [-3, 18], [-6, 20]), coil); for (const [a, b, c, g] of [[-6, 18, -3, 12], [-2, 17, -1, 11], [3, 17, 1, 11], [7, 19, 3, 13]]) q.line(...P(a, b), ...P(c, g), hex('#d8a850')) }); for (const k of [-1, 1]) p.rect(cx + k * 8 - (k < 0 ? 0 : 1), 27 + d, 1, 2, GOLD)
    for (const k of [-1, 1]) { const x = cx + k * 4 - 0.5, y = 23.5 + d; before(p, q => { q.ellipse(x, y, 4, 4, hex('#c99a3a')); q.ellipse(x, y, 3, 3, glass) }); p.rect(x, y - 1, 2, 3, INK); p.set(x + 1, y - 1, WHITE); p.rect(x - 2, y - 1, 1, 2, WHITE) } p.rect(cx - 1, 23 + d, 2, 1, GOLD)
    lift(); hold()
  }, spark(p, view, step) {
    // The figure: a square stood on its corner, a circle through it, and a curl on top; it turns with the steps.
    const side = view === 'side', back = view === 'back', d = sink(step), x = side ? 53 : back ? 18 : 54, y = 37 + d, line = hex('#8cecff'), pale = hex('#e6fcff'), blue = hex('#3fa8e8'), put = (a: number, b: number, c: RGB) => (back ? behind(p, a, b, c) : p.set(a, b, c)), r = 8, turn = step * 0.39
    const seg = (a: Pt, b: Pt, c: RGB) => { const n = Math.ceil(Math.hypot(b[0] - a[0], b[1] - a[1])) + 1; for (let i = 0; i <= n; i++) put(Math.round(a[0] + ((b[0] - a[0]) * i) / n), Math.round(a[1] + ((b[1] - a[1]) * i) / n), c) }
    const o = [0, 1, 2, 3].map(i => [x + Math.cos(turn + i * 1.571) * r, y + Math.sin(turn + i * 1.571) * r] as Pt)
    for (let i = 0; i < 48; i++) { const a = i * 0.131; put(Math.round(x + Math.cos(a) * r), Math.round(y + Math.sin(a) * r), blue) }
    o.forEach((a, i) => { seg(a, o[(i + 1) % 4], line); seg(a, [x, y], i % 2 ? blue : line) }); o.forEach(([a, b]) => put(Math.round(a), Math.round(b), WHITE)); put(x, y, WHITE)
    for (const [u, v] of [[0, -10], [-1, -11], [-1, -12], [0, -13], [1, -14], [3, -14], [4, -13], [4, -12], [3, -11]]) put(x + u, y + v, pale)
  } },
} satisfies Record<string, Beast>
