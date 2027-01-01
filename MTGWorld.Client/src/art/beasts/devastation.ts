import { type Fill, hex, lit, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, legs, sink, WHITE } from './tools.ts'

type Pt = [number, number]

/** A smooth way through several points. */
const bend = (at: Pt[], per = 8): Pt[] => {
  const out: Pt[] = [], g = (i: number) => at[Math.max(0, Math.min(at.length - 1, i))]
  for (let i = 0; i + 1 < at.length; i++) for (let k = 0; k < per; k++) {
    const t = k / per, [a, b, c, d] = [g(i - 1), g(i), g(i + 1), g(i + 2)]
    const f = (n: 0 | 1) => 0.5 * (2 * b[n] + (c[n] - a[n]) * t + (2 * a[n] - 5 * b[n] + 4 * c[n] - d[n]) * t * t + (3 * b[n] - a[n] - 3 * c[n] + d[n]) * t * t * t)
    out.push([f(0), f(1)])
  }
  out.push(at[at.length - 1])
  return out
}
/** Something round and long through several points, from one thickness to another, lit from above and the left. */
const tube = (p: Pixels, at: Pt[], wide: number, f: RGB, end = wide, skin?: Fill) => {
  const way = bend(at), n = way.length - 1
  for (const [k, off, c] of [[1, 0, lit(f, 0.66)], [0.74, 0.13, skin ?? f], [0.3, 0.24, lit(f, 1.28)]] as [number, number, Fill][]) {
    if (skin && k === 0.3) continue
    way.forEach(([x, y], i) => { const w = wide + ((end - wide) * i) / n; if (w * k >= 1) p.ellipse(x - w * off, y - w * off, Math.max(0.8, (w * k) / 2), Math.max(0.8, (w * k) / 2), c) })
  }
}
/** Something in front of what is painted already, with a dark edge where the two meet to tell them apart. */
const before = (p: Pixels, draw: (q: Pixels) => void) => {
  const q = new Pixels(p.w, p.h), own = new Pixels(p.w, p.h)
  draw(q); own.data.set(q.data); q.outline()
  for (let y = 0; y < q.h; y++) for (let x = 0; x < q.w; x++) if (own.solid(x, y) || (q.solid(x, y) && p.solid(x, y))) { const k = (y * q.w + x) * 4; p.set(x, y, [q.data[k], q.data[k + 1], q.data[k + 2]]) }
}
/** A bright edge on the left, dark on the right. */
const plate = (f: RGB, x0: number, w: number): Fill => { const hi = lit(f, 1.28), lo = lit(f, 0.7); return x => { const t = (x + 0.5 - x0) / w; return t < 0.22 ? hi : t > 0.7 ? lo : f } }
/** A light that only shows where nothing stands before it. */
const gleam = (p: Pixels, x: number, y: number, c: RGB) => { if (!p.solid(x, y)) p.set(x, y, c) }

/** Hour of Devastation. */
export const DEVASTATION = {
  /** A lean god with a whole scarab for a head, its six legs curling about it and its jaws for a beard; a bronze khopesh swung high over it, a staff with a looped top, and little blue dead marching at its feet. */
  scarabGod: { w: 100, h: 96, body: 40, glow: 0.05, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = 50, foot = 94, s = legs(step), d = sink(step), X = (u: number) => cx + e * u, M = (pts: Pt[]) => pts.map(([u, v]) => [X(u), v + d] as Pt)
    const shell = hex('#3a4288'), dark = hex('#1d1f44'), sheen = hex('#7f92f0'), violet = hex('#5d4fb4'), skin = hex('#b0915f'), shade = hex('#76593c'), bronze = hex('#cf8b38'), gilt = hex('#ffd07a'), rust = hex('#874f24'), rod = hex('#54424a')
    const leg = (q: Pixels, x: number, x1: number, lift: number, t: number) => {
      const f = foot - lift, k = 80 - lift * 0.6, m = (x + x1) / 2 + (side ? 2 : 0)
      tube(q, [[x, 67 + d], [m, k]], 9, lit(skin, t), 7); tube(q, [[m, k], [x1, f - 2]], 6.5, lit(shell, t), 5); q.ellipse(m, k, 4, 3.6, ball(lit(shell, t * 1.1), m, k, 4, 3.6)); q.set(m - 2, k - 2, lit(sheen, t))
      const l = side ? x1 - 3 : x1 - 5; q.rect(l, f - 2, side ? 10 : 9, 3, lit(shell, t)); q.rect(l, f, side ? 10 : 9, 1, lit(dark, t)); for (const u of side ? [7, 9] : [1, 4, 7]) q.set(l + u, f - 1, lit(sheen, t))
    }
    const arm = (q: Pixels, a: Pt, b: Pt, c: Pt, t: number) => {
      const f = lit(shell, t); tube(q, M([a, b]), 6, f, 5); tube(q, M([b, c]), 5.5, f, 4); const [x, y] = M([b])[0]; q.ellipse(x, y, 3.2, 3.2, ball(f, x, y, 3.2, 3.2))
    }
    const fist = (q: Pixels, a: Pt, t: number) => { const [x, y] = M([a])[0], f = lit(shell, t * 0.9); q.ellipse(x, y, 4, 3.8, ball(f, x, y, 4, 3.8)); for (const v of [-2, 0, 2]) q.line(x - 3, y + v, x + 1, y + v, v ? dark : lit(sheen, t * 0.8)) }
    const khopesh = (q: Pixels, at: (u: number) => number, h: number) => {
      const Y = (v: number) => v + h, K = (pts: Pt[]) => pts.map(([u, v]) => [at(u), Y(v) + d] as Pt)
      tube(q, K([[-41, 7], [-25, 13]]), 3.6, rod); q.ellipse(at(-41), Y(7) + d, 2.6, 2.6, bronze)
      const rim = bend(K([[-27, 10], [-18, 8.5], [-8, 3.5], [6, 2], [18, 5], [25, 12], [29, 24]])), inner = bend(K([[29, 24], [24, 21], [18, 24], [19, 17], [14, 11], [5, 8], [-5, 9.5], [-14, 16.5], [-26, 16]]))
      q.poly([...rim, ...inner], bronze); for (let i = 0; i + 1 < inner.length; i++) q.line(inner[i][0], inner[i][1] - 1, inner[i + 1][0], inner[i + 1][1] - 1, i < 14 ? gilt : rust); for (let i = 2; i + 9 < rim.length; i++) q.line(rim[i][0], rim[i][1] + 1, rim[i + 1][0], rim[i + 1][1] + 1, gilt)
      q.line(at(-27), Y(9) + d, at(-25), Y(16) + d, gilt, 2)
    }
    const staff = (q: Pixels, a: Pt, b: Pt) => {
      const h = s < 0 ? -2 : 0, [x1, y1] = [X(b[0]), b[1] + h]; q.line(X(a[0]), a[1] + h, x1, y1, rod, 2); q.line(X(a[0]), a[1] + h, x1, y1, lit(rod, 1.5)); q.rect(x1 - 2, y1 - 3, 5, 5, plate(bronze, x1 - 2, 5))
      for (const k of [-1, 1]) { const loop = bend([[x1, y1 - 2], [x1 + k * 4, y1 - 6], [x1 + k * 8, y1 - 9], [x1 + k * 8, y1 - 14], [x1 + k * 4, y1 - 16], [x1 + k, y1 - 12]]); for (let i = 0; i + 1 < loop.length; i++) q.line(loop[i][0], loop[i][1], loop[i + 1][0], loop[i + 1][1], k < 0 ? gilt : bronze, 2) }
      q.ellipse(x1 + 0.5, y1 - 12, 3.6, 3.6, ball(hex('#3b3f63'), x1, y1 - 12, 3.6, 3.6)); q.set(x1 - 1, y1 - 14, WHITE)
    }
    // The scarab itself: legs, the long dome, the closed face with two cold lights in it, and the jaws.
    const scarab = (q: Pixels, x: number, y: number) => {
      const Y = (v: number) => y + v + d, w = s * 1.2, arms: [Pt, Pt, Pt, Pt][] = [[[7, -11], [12, -16 + w], [17, -15 + w], [18, -9 + w]], [[9, -3], [15, -6 - w], [19, -2 - w], [18, 4 - w]], [[8, 5], [13, 5 + w], [16, 9 + w], [14, 14 + w]]]
      for (const k of [-1, 1]) for (const a of arms) tube(q, a.map(([u, v]) => [x + k * u * (side && k > 0 ? 0.84 : 1), Y(v)] as Pt), 3.6, lit(shell, 0.95), 1.8)
      if (!back) for (const k of side ? [1] : [-1, 1]) { const o = side ? 6 : 0, j = k * (step % 2 ? 1 : 0); tube(q, [[x + o + k * 2, Y(17)], [x + o + k * 5 + j, Y(22)], [x + o + k * 5 + j, Y(27)], [x + o + k * 2, Y(31)]], 3.4, shell, 1.8) }
      const o = side ? 2 : 0
      if (!back) q.poly([[x - 7 + o, Y(6)], [x + 7 + o, Y(6)], [x + 7 + o, Y(13)], [x + 4 + o * 2, Y(19)], [x - 3 + o * 2, Y(19)], [x - 7 + o, Y(13)]], plate(lit(shell, 0.9), x - 7 + o, 14))
      q.ellipse(x, Y(-4), 10.5, 14.5, ball(shell, x, Y(-4), 10.5, 14.5)); for (let v = -8; v < 7; v++) { const u = Math.sqrt(Math.max(0, 1 - ((v + 4) / 14.5) ** 2)) * 10.5; q.rect(x + u - 4, Y(v), 2, 1, violet) } q.ellipse(x - 4, Y(-10), 2, 4, sheen); q.rect(x - 5, Y(-12), 1, 3, WHITE)
      if (back) { q.line(x, Y(-17), x, Y(10), dark); for (const k of [-1, 1]) q.line(x + k, Y(-9), x + k * 9, Y(-6), dark); q.line(x + 1, Y(-7), x + 1, Y(9), sheen); return }
      for (let u = -9; u <= 9; u++) q.set(x + u, Y(8 - Math.round((u * u) / 22)), dark)
      for (let u = -5; u <= 5; u++) q.set(x + u + o, Y(16 - Math.round((u * u) / 9)), dark)
      if (side) { q.rect(x + 5, Y(9), 3, 2, hex('#bfe4ff')); q.set(x + 7, Y(9), WHITE) } else for (const k of [-5, 3]) { q.rect(x + k, Y(9), 3, 2, hex('#bfe4ff')); q.set(x + k + 1, Y(9), WHITE) }
    }
    const ribs = (q: Pixels, k: number) => { for (const v of [54, 57, 60]) { q.line(X(k - 6), v + d, X(k - 2), v + 1 + d, shade); q.line(X(k + 2), v + 1 + d, X(k + 6), v + d, shade) } q.line(X(k), 52 + d, X(k), 66 + d, shade) }
    if (side) {
      before(p, q => staff(q, [19, 94], [29, 23])); before(p, q => arm(q, [4, 47], [12, 58], [23, 61], 0.75)); before(p, q => fist(q, [23.5, 61], 0.8))
      before(p, q => leg(q, cx - 1, cx - 1 - s * 8, s < 0 ? 3 : 0, 0.72)); before(p, q => leg(q, cx, cx + 1 + s * 8, s > 0 ? 3 : 0, 1))
      before(p, q => { q.poly(M([[-7, 43], [5, 42], [9, 49], [6, 58], [6, 70], [-6, 70], [-5, 58], [-9, 50]]), plate(skin, cx - 8, 16)); for (const v of [54, 57, 60]) q.line(cx + 1, v + d, cx + 6, v - 1 + d, shade); q.poly(M([[-8, 62], [-3, 60], [0, 66], [7, 65], [7, 71], [-7, 71]]), plate(shell, cx - 8, 15)) })
      before(p, q => q.poly(M([[-4, 69], [6, 69], [7, 82], [1, 84], [-3, 80]]), plate(violet, cx - 4, 11)))
      before(p, q => scarab(q, cx + 3, 28)); before(p, q => khopesh(q, u => cx - 20 + (u + 33) * 0.82, 0))
      before(p, q => arm(q, [-3, 47], [-16, 36], [-19, 13], 1.1)); before(p, q => fist(q, [-19, 11], 1.1)); before(p, q => { const [x, y] = M([[-3, 47]])[0]; q.ellipse(x, y, 6.5, 5.5, ball(shell, x, y, 6.5, 5.5)); q.rect(x - 4, y - 3, 3, 1, sheen) })
      return
    }
    before(p, q => khopesh(q, X, 0)); before(p, q => leg(q, X(-6), X(-8), s > 0 ? 3 : 0, back ? 0.85 : 1)); before(p, q => leg(q, X(6), X(8), s < 0 ? 3 : 0, back ? 1 : 0.85))
    if (back) before(p, q => staff(q, [19, 94], [33, 23]))
    before(p, q => arm(q, [-13, 46], [-25, 33], [-32, 12], 1.1)); before(p, q => fist(q, [-33, 10], 1.1)); if (!back) before(p, q => staff(q, [19, 94], [33, 23])); before(p, q => arm(q, [13, 47], [23, 57], [25, 66], 0.9))
    before(p, q => {
      q.poly(M([[-13, 43], [13, 43], [14, 50], [9, 58], [9, 70], [-9, 70], [-9, 58], [-14, 50]]), plate(skin, cx - 12, 24)); ribs(q, 0)
      // The shell creeps up over the hips and one flank.
      q.poly(M([[-9, 66], [-5, 68], [0, 66], [4, 67], [7, 61], [6, 54], [10, 52], [9, 71], [-9, 71]]), plate(shell, cx - 10, 20)); q.line(X(8), 56 + d, X(8), 66 + d, violet)
      if (back) for (const v of [46, 49, 52]) q.line(cx - 5, v + d, cx + 5, v + d, shade)
    })
    before(p, q => { q.poly(M([[-4, 68], [4, 68], [5, 82], [0, 86], [-5, 82]]), plate(violet, cx - 4, 9)); q.rect(cx - 5, 67 + d, 10, 2, bronze) })
    for (const k of [-1, 1]) before(p, q => { const [x, y] = M([[k * 13, 46]])[0]; q.ellipse(x, y, 6.5, 5.5, ball(shell, x, y, 6.5, 5.5)); q.rect(x - 4, y - 3, 3, 1, sheen) })
    before(p, q => fist(q, [25, 66], 0.95)); before(p, q => { if (back) q.rect(cx - 6, 34 + d, 12, 13, lit(shell, 0.75)) }); before(p, q => scarab(q, cx, 28))
  }, spark(p, view, step) {
    // The little blue dead, arms before them, out of step with one another.
    const e = view === 'back' ? -1 : 1, blue = hex('#8fb4ff'), pale = hex('#dce9ff'), deep = hex('#5470d8')
    for (const [i, u] of (view === 'side' ? [-22, -32, 36] : [-22, -33, 34]).entries()) {
      const x = Math.round(50 + e * u), h = (step + i) % 2, y = 82 + h, k = view === 'side' ? 1 : i % 2 ? -1 : 1, g = (a: number, b: number, c: RGB) => gleam(p, x + a * k, y + b, c)
      for (let a = -1; a < 2; a++) for (let b = 0; b < 3; b++) g(a, b, b === 1 && a > -1 && view !== 'back' ? hex('#22306e') : b ? blue : pale)
      for (let a = -1; a < 2; a++) for (let b = 3; b < 7; b++) g(a, b, b === 5 ? pale : blue)
      for (let a = 2; a < 5; a++) g(a, 4 - (h && a > 3 ? 1 : 0), blue); for (let b = 7; b < 12 - h; b++) { g(-1 - (h && b > 8 ? 1 : 0), b, deep); g(1 + (h && b > 8 ? 1 : 0), b, blue) }
    }
  } },

  /** A towering man of brown plates with a locust's long face, feelers hanging, mouthparts down to its chest, four clear wings trailing behind, arms thrown wide to lead its swarm. */
  locustGod: { w: 108, h: 96, body: 39, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = side ? 58 : 54, foot = 94, s = legs(step), d = sink(step), X = (u: number) => cx + e * u, M = (pts: Pt[]) => pts.map(([u, v]) => [X(u), v + d] as Pt)
    const shell = hex('#6d474a'), dark = hex('#37222c'), pale = hex('#b08478'), tan = hex('#b39a7c'), cream = hex('#dcc8a4'), umber = hex('#6e5a4a'), hand = hex('#bb6246'), glass = hex('#b9b6ac'), clear = hex('#dcdace'), vein = hex('#6d625c')
    const wing = (q: Pixels, a: Pt, b: Pt, wide: number, t = 1) => {
      const [[x0, y0], [x1, y1]] = M([a, b]), n = Math.hypot(x1 - x0, y1 - y0), ux = (x1 - x0) / n, uy = (y1 - y0) / n, w = (k: number) => wide * (0.24 + 0.76 * Math.sin(Math.min(1, k * 1.15) * 1.75)) * Math.sqrt(Math.max(0, 1 - Math.max(0, (k - 0.8) / 0.2) ** 2))
      const f: Fill = (x, y) => { const k = (x + 0.5 - x0) * ux + (y + 0.5 - y0) * uy, v = (x + 0.5 - x0) * -uy + (y + 0.5 - y0) * ux, h = w(k / n), r = v / (h || 1); return Math.abs(r) > 0.84 || Math.abs(r - 0.1) < 0.1 || (Math.floor(k + v * 0.6) % 8 === 0 && k > 8) ? lit(vein, t) : Math.sin(k * 0.42 + v * 0.8) > 0.45 ? lit(glass, t * 0.84) : r < 0 ? lit(clear, t) : lit(glass, t) }
      const up: Pt[] = [], low: Pt[] = []; for (let i = 0; i <= 20; i++) { const k = i / 20, h = w(k), x = x0 + ux * n * k, y = y0 + uy * n * k; up.push([x - uy * h, y + ux * h]); low.unshift([x + uy * h, y - ux * h]) }
      q.poly([...up, ...low], f)
    }
    const leg = (q: Pixels, x: number, x1: number, lift: number, t: number) => {
      const f = foot - lift, k = 80 - lift * 0.5, m = (x + x1) / 2 + (side ? 2 : 0); tube(q, [[x, 68 + d], [m, k]], 10, lit(shell, t), 7); tube(q, [[m, k], [x1, f - 2]], 6.5, lit(shell, t * 0.9), 4.5)
      for (const v of [4, 8]) q.rect(m + ((x1 - m) * v) / (f - 2 - k) - 3, k + v, 2, 1, lit(pale, t)); const l = side ? x1 - 3 : x1 - 5; q.rect(l, f - 2, side ? 10 : 9, 3, lit(shell, t)); q.rect(l, f, side ? 10 : 9, 1, lit(dark, t))
    }
    const arm = (q: Pixels, a: Pt, b: Pt, c: Pt, t: number) => {
      const f = lit(shell, t); tube(q, M([a, b]), 7.5, f, 6); tube(q, M([b, c]), 7, f, 4.5); for (const k of [0.25, 0.5, 0.75]) { const [x, y] = M([[b[0] + (c[0] - b[0]) * k, b[1] + (c[1] - b[1]) * k]])[0]; q.rect(x - 1, y + 2, 2, 3, lit(pale, t * 0.9)) }
    }
    const fingers = (q: Pixels, a: Pt, tips: Pt[], t: number) => { const [x, y] = M([a])[0]; q.ellipse(x, y, 4, 3.6, ball(lit(hand, t), x, y, 4, 3.6)); for (const [u, v] of tips) tube(q, [[x + e * u * 0.3, y + v * 0.3], [x + e * u, y + v]], 2.4, lit(hand, t), 1.8) }
    const face = (q: Pixels, x: number) => {
      const Y = (v: number) => v + d, w = s
      if (side) {
        q.poly([[x - 5, Y(9)], [x + 1, Y(16)], [x + 4, Y(25)], [x + 4, Y(35)], [x - 9, Y(35)], [x - 11, Y(24)], [x - 9, Y(14)]], plate(shell, x - 11, 15)); q.line(x - 9, Y(19), x + 1, Y(23), dark); q.line(x - 9, Y(26), x + 3, Y(29), dark); q.poly([[x - 6, Y(9)], [x - 2, Y(4)], [x + 5, Y(3)], [x + 10, Y(8)], [x + 13, Y(18)], [x + 14, Y(27)], [x + 9, Y(30)], [x + 5, Y(26)], [x + 1, Y(18)], [x - 5, Y(14)]], plate(tan, x - 6, 21))
        q.line(x + 4, Y(21), x + 13, Y(20), umber); q.line(x + 7, Y(26), x + 12, Y(25), dark); q.line(x + 9, Y(9), x + 12, Y(18), cream); q.ellipse(x + 2.5, Y(11), 4, 4.6, hex('#27365e')); q.ellipse(x + 2, Y(10), 2.4, 3, hex('#4f7dc4')); q.rect(x + 1, Y(8), 2, 2, WHITE)
        for (const [u, k] of [[6, 0], [9, 2]]) tube(q, [[x + u + 1, Y(28)], [x + u + 3, Y(34)], [x + u + w * 0.7, Y(41 - k)], [x + u - 3 + w, Y(46 - k)]], 2.8, umber, 1.8)
        tube(q, [[x + 7, Y(8)], [x + 14, Y(8 + w)], [x + 19, Y(15 + w)], [x + 18, Y(24 + w)]], 2.8, tan, 2); return
      }
      for (const k of [-1, 1]) tube(q, [[x + k * 4, Y(8)], [x + k * 12, Y(7 + w * k)], [x + k * 15, Y(14 + w * k)], [x + k * 13, Y(23 + w * k)]], 2.8, tan, 2)
      if (!back) for (const k of [-1, 1]) tube(q, [[x + k * 3, Y(25)], [x + k * 5, Y(32)], [x + k * 4 + w * 0.6, Y(40)], [x + k + w, Y(46)]], 2.8, umber, 1.8)
      q.poly([[x - 4, Y(4)], [x + 4, Y(4)], [x + 8, Y(9)], [x + 7, Y(19)], [x + 5, Y(27)], [x - 5, Y(27)], [x - 7, Y(19)], [x - 8, Y(9)]], plate(tan, x - 8, 16)); for (const k of [-1, 1]) { q.ellipse(x + k * 7.5, Y(12), 3.6, 5, hex('#27365e')); q.ellipse(x + k * 7.5 - 0.5, Y(11), 2.2, 3.4, hex('#4f7dc4')); q.rect(x + k * 7.5 - 2, Y(8), 2, 2, WHITE) }
      if (back) { for (const v of [9, 14, 19, 24]) q.line(x - 4, Y(v), x + 4, Y(v), umber); return }
      q.rect(x - 1, Y(6), 2, 11, cream); q.line(x - 5, Y(19), x + 5, Y(19), umber); q.poly([[x - 4, Y(21)], [x + 4, Y(21)], [x + 3, Y(29)], [x - 3, Y(29)]], umber); q.line(x, Y(21), x, Y(28), dark); q.rect(x - 3, Y(21), 2, 1, cream)
    }
    const f2 = s * 4
    if (side) {
      before(p, q => wing(q, [-4, 36], [-44, 76 - f2], 6.5, 0.8)); before(p, q => { arm(q, [3, 37], [14, 50], [27, 46 - s], 0.75); fingers(q, [30, 44 - s], [[-1, -8], [3, -9], [7, -7], [9, -2]], 0.8) })
      before(p, q => leg(q, cx - 1, cx - 1 - s * 8, s < 0 ? 3 : 0, 0.72)); before(p, q => leg(q, cx, cx + 1 + s * 8, s > 0 ? 3 : 0, 1))
      before(p, q => { q.poly(M([[-9, 32], [3, 28], [10, 36], [9, 48], [7, 58], [8, 73], [-8, 73], [-6, 58], [-11, 44]]), plate(shell, cx - 10, 20)); for (const v of [46, 52, 58, 64, 70]) { q.line(X(-7), v - 1 + d, X(7), v + 1 + d, dark); q.line(X(0), v + 1 + d, X(5), v + 2 + d, pale) } })
      before(p, q => face(q, cx + 1)); before(p, q => wing(q, [-5, 36], [-53, 56 + f2], 7.5))
      before(p, q => { arm(q, [-2, 38], [9, 42], [22, 27 + s * 2], 1.1); fingers(q, [25, 24 + s * 2], [[3, -4], [8, 0], [8, 5], [4, 8]], 1.1) }); before(p, q => { const [x, y] = M([[-3, 37]])[0]; q.ellipse(x, y, 6, 6, ball(shell, x, y, 6, 6)) })
      return
    }
    const wings = () => { for (const k of [-1, 1]) { before(p, q => wing(q, [k * 5, 40], [k * 33, 82 - f2], 6.5, k > 0 ? 0.84 : 0.94)); before(p, q => wing(q, [k * 7, 36], [k * 50, 62 + f2], 7.5, k > 0 ? 0.92 : 1)) } }
    if (!back) wings()
    before(p, q => leg(q, X(-5), X(-7), s > 0 ? 3 : 0, back ? 0.85 : 1)); before(p, q => leg(q, X(6), X(7), s < 0 ? 3 : 0, back ? 1 : 0.85))
    before(p, q => { arm(q, [-12, 35], [-28, 37], [-38, 20 + s * 2], 1.05); fingers(q, [-41, 17 + s * 2], [[3, -4], [-5, -4], [-10, 1], [-8, 7], [-3, 8]], 1.1) }); before(p, q => { arm(q, [12, 36], [25, 48], [37, 39 - s * 2], 0.92); fingers(q, [39, 35 - s * 2], [[-6, -4], [-2, -9], [3, -10], [7, -7], [9, -1]], 0.95) })
    before(p, q => {
      q.poly(M([[-10, 30], [10, 30], [15, 36], [12, 46], [8, 56], [9, 66], [12, 74], [-12, 74], [-9, 66], [-8, 56], [-12, 46], [-15, 36]]), plate(shell, cx - 13, 26))
      for (const [v, w] of [[43, 11], [49, 9], [55, 7], [61, 7], [67, 8]]) for (let u = -w; u <= w; u++) { const y = v + d + Math.round(((w * w - u * u) / (w * w)) * 3); q.set(cx + u, y, dark); if (u < 2 && u > -w + 2) q.set(cx + u, y + 1, pale) }
      if (back) q.line(cx, 33 + d, cx, 70 + d, dark)
    })
    for (const k of [-1, 1]) before(p, q => { const [x, y] = M([[k * 13, 35]])[0]; q.ellipse(x, y, 5.5, 5.5, ball(shell, x, y, 5.5, 5.5)) })
    if (back) { wings(); before(p, q => { q.poly(M([[-6, 22], [6, 22], [9, 35], [-9, 35]]), plate(shell, cx - 8, 16)); q.line(cx - 6, 30 + d, cx + 6, 30 + d, dark) }) } before(p, q => face(q, cx))
  }, spark(p, _view, step) {
    // The swarm, each on a little round of its own, wings up and wings down.
    const body = hex('#7c2f22'), wing = hex('#f0e6cc'), at: Pt[] = [[8, 42], [20, 8], [32, 15], [5, 78], [17, 88], [76, 9], [96, 14], [101, 50], [90, 84], [103, 74], [68, 20], [29, 90], [80, 90], [8, 26]]
    at.forEach(([x, y], i) => {
      const a = (step / 4 + i * 0.37) * Math.PI * 2, u = Math.round(x + Math.cos(a) * 2), v = Math.round(y + Math.sin(a) * 2), k = i % 2 ? 1 : -1, up = (step + i) % 2 ? -1 : 1
      for (const b of [-2, -1, 0, 1, 2]) gleam(p, u + b * k, v, body); gleam(p, u + 2 * k, v - 1, body); gleam(p, u + k, v + 1, body); gleam(p, u - k, v + 1, body); for (const [a, b] of [[1, 1], [0, 1], [0, 2], [-1, 2], [-1, 1], [-2, 2]]) gleam(p, u + a * k, v + (up < 0 ? -b : b - 2 < 0 ? -1 : 0), wing)
    })
  } },

  /** A black hulk smoldering at every seam, with a scorpion where its head should be: a bronze-edged mask with one blue stone for an eye, jointed legs about it, and the tail curled over the top, sting ready. */
  scorpionGod: { w: 108, h: 98, body: 39, glow: 0.05, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = side ? 50 : 54, foot = 96, s = legs(step), d = sink(step), X = (u: number) => cx + e * u, M = (pts: Pt[]) => pts.map(([u, v]) => [X(u), v + d] as Pt)
    const hide = hex('#503d3b'), dark = hex('#271b20'), pale = hex('#9a7565'), ember = hex('#ff7a24'), hot = hex('#ffc04a'), bronze = hex('#bd7f3c'), gilt = hex('#f2c078'), gem = hex('#3c6fe6')
    const leg = (q: Pixels, x: number, x1: number, lift: number, t: number) => {
      const f = foot - lift, k = 82 - lift * 0.5, m = (x + x1) / 2 + (side ? 2 : 0); tube(q, [[x, 70 + d], [m, k]], 14, lit(hide, t), 11); tube(q, [[m, k], [x1, f - 3]], 10, lit(hide, t * 0.92), 9); q.line(m - 4, k + 1, m + 3, k + 2, ember); q.rect(m - 2, k + 1, 3, 1, hot)
      const l = side ? x1 - 5 : x1 - 7; q.rect(l, f - 3, side ? 15 : 13, 4, lit(hide, t)); q.rect(l, f, side ? 15 : 13, 1, lit(dark, t)); for (const u of side ? [11, 13] : [1, 5, 9]) q.rect(l + u, f - 1, 2, 2, lit(pale, t))
    }
    const arm = (q: Pixels, a: Pt, b: Pt, c: Pt, t: number, k = 1) => {
      const f = lit(hide, t); tube(q, M([a, b]), 12 * k, f, 10 * k); tube(q, M([b, c]), 11 * k, f, 8 * k); const [x, y] = M([b])[0]; q.ellipse(x, y, 5.6 * k, 5.2 * k, ball(lit(f, 1.1), x, y, 5.6 * k, 5.2 * k))
      const [x1, y1] = M([c])[0]; for (const r of [0.35, 0.65]) q.line(x + (x1 - x) * r - 4 * k, y + (y1 - y) * r, x + (x1 - x) * r + 3 * k, y + (y1 - y) * r + 1, dark); q.line(x - 3, y + 5 * k, x + 2, y + 5 * k, ember)
    }
    const claw = (q: Pixels, a: Pt, tips: [Pt, Pt][], t: number) => { const [x, y] = M([a])[0]; q.ellipse(x, y, 6, 5, ball(lit(hide, t), x, y, 6, 5)); for (const [m, n] of tips) tube(q, [[x + e * m[0] * 0.5, y + m[1] * 0.5], [x + e * m[0], y + m[1]], [x + e * n[0], y + n[1]]], 4.4, lit(hide, t * 1.1), 1.6) }
    // The tail: beads that grow toward the top, then the bulb and its hook.
    const tail = (q: Pixels, at: Pt[], sting: [Pt, Pt, Pt]) => {
      const way = at.map(([u, v]) => M([[u, v + (v < 24 ? s : 0)]])[0]); way.forEach(([x, y], i) => before(q, r => { const w = 5.4 + i * 0.55; r.ellipse(x, y, w, w * 0.92, ball(lit(hide, 1.08), x, y, w, w * 0.92)); r.rect(x - w * 0.5, y - w * 0.55, 3, 1, lit(pale, 1.1)); r.line(x - 2, y + w * 0.6, x + 3, y + w * 0.6, i % 2 ? ember : dark) }))
      const t = sting.map(([u, v]) => M([[u, v + s]])[0]); before(q, r => { tube(r, t, 9, hide, 1.6); r.line((t[1][0] + t[2][0]) / 2, (t[1][1] + t[2][1]) / 2, t[2][0], t[2][1], ember, 1); r.set(t[2][0], t[2][1], hot) })
    }
    const spider = (q: Pixels, k: number, t: number) => { const w = s * k; for (const a of [[[k * 12, 36], [k * 23, 25 + w], [k * 29, 32 + w], [k * 31, 41 + w]], [[k * 13, 42], [k * 24, 35 - w], [k * 31, 42 - w]], [[k * 9, 31], [k * 17, 18 - w], [k * 24, 19 - w]]] as Pt[][]) tube(q, M(a), 4.6, lit(hide, t), 1.8) }
    const stone = (q: Pixels, x: number, y: number, r: number) => { q.ellipse(x, y, r + 1.4, r + 1.4, gilt); q.ellipse(x, y, r, r, ball(gem, x, y, r, r)); q.rect(x - 2, y - 2, 2, 2, hex('#cfe2ff')) }
    const bands = (q: Pixels, x: number, list: number[], w: number) => { for (const v of list) for (let u = -w; u <= w; u++) { const y = v + d - Math.round((1 - (u * u) / (w * w)) * 5); if (q.solid(x + u, y)) { q.set(x + u, y, dark); if (u < w * 0.2 && u > -w * 0.7 && q.solid(x + u, y + 1)) q.set(x + u, y + 1, pale) } } }
    if (side) {
      before(p, q => { arm(q, [6, 50], [13, 64], [26, 64 - s * 2], 0.72); claw(q, [30, 63 - s * 2], [[[7, -5], [12, 1]], [[8, 0], [12, 6]], [[5, 5], [8, 11]], [[0, 6], [1, 11]]], 0.8) })
      before(p, q => leg(q, cx - 2, cx - 2 - s * 9, s < 0 ? 3 : 0, 0.72)); before(p, q => leg(q, cx, cx + 1 + s * 9, s > 0 ? 3 : 0, 1))
      before(p, q => { q.poly(M([[-13, 44], [4, 40], [14, 48], [12, 60], [9, 77], [-10, 77], [-10, 64], [-17, 54]]), plate(hide, cx - 15, 29)); for (const v of [62, 67, 72]) q.line(X(1), v + d, X(9), v - 1 + d, dark); q.line(X(-9), 66 + d, X(-4), 74 + d, ember); q.rect(cx - 10, 76 + d, 19, 2, dark) })
      tail(p, [[-15, 42], [-23, 33], [-24, 22], [-16, 13], [-5, 9]], [[5, 8], [15, 8], [22, 19]])
      before(p, q => { q.poly(M([[-15, 36], [-9, 27], [2, 23], [14, 27], [23, 36], [26, 44], [18, 50], [6, 52], [-8, 50], [-15, 44]]), ball(hide, X(4), 38 + d, 20, 14)); for (const u of [-9, -3, 3]) { q.line(X(u), 26 + d + Math.abs(u) * 0.3, X(u - 3), 46 + d, dark); q.line(X(u + 1), 27 + d + Math.abs(u) * 0.3, X(u - 1), 38 + d, pale) } })
      before(p, q => { q.poly(M([[3, 33], [16, 31], [26, 42], [19, 49], [8, 50], [1, 43]]), lit(bronze, 0.72)); q.poly(M([[5, 35], [15, 33], [23, 42], [18, 47], [9, 48], [4, 42]]), lit(hide, 0.9)); const r = M([[3, 33], [16, 31], [26, 42]]); q.line(r[0][0], r[0][1], r[1][0], r[1][1], gilt); q.line(r[1][0], r[1][1], r[2][0], r[2][1], gilt); stone(q, X(14), 40 + d, 3) })
      before(p, q => { for (const a of [[[-5, 31], [-6, 19 + s], [3, 17 + s]], [[5, 29], [9, 18 - s], [18, 21 - s]], [[4, 48], [10, 58 - s], [18, 55 - s]]] as Pt[][]) tube(q, M(a), 4.4, hide, 1.8) })
      before(p, q => { arm(q, [-6, 52], [-9 - s * 3, 66], [1 - s * 6, 73], 1.05); claw(q, [4 - s * 6, 76], [[[6, 1], [10, 7]], [[4, 5], [6, 12]], [[-1, 6], [0, 12]]], 1.1) }); before(p, q => { const [x, y] = M([[-7, 50]])[0]; q.ellipse(x, y, 8, 7.5, ball(hide, x, y, 8, 7.5)); q.line(x - 6, y + 3, x + 5, y + 4, ember) })
      return
    }
    const top = () => tail(p, back ? [[0, 47], [-3, 38], [-8, 29], [-9, 19], [-3, 11]] : [[-6, 26], [-9, 18], [-4, 11]], [[5, 9], [15, 7], [21, 19]])
    if (!back) top()
    before(p, q => leg(q, X(-9), X(-11), s > 0 ? 3 : 0, back ? 0.85 : 1)); before(p, q => leg(q, X(9), X(11), s < 0 ? 3 : 0, back ? 1 : 0.85))
    before(p, q => { arm(q, [-21, 51], [-35, 54], [-37, 68 + s], 1.06, 1.12); claw(q, [-38, 72 + s], [[[-7, 4], [-8, 13]], [[-2, 7], [-2, 15]], [[4, 6], [5, 13]], [[7, 0], [12, 6]]], 1.1) }); before(p, q => { arm(q, [20, 52], [29, 66], [37, 73 - s], 0.9); claw(q, [39, 76 - s], [[[7, 0], [11, 6]], [[5, 5], [8, 12]], [[0, 7], [1, 14]], [[-5, 5], [-6, 11]]], 0.95) })
    before(p, q => {
      q.poly(M([[-20, 44], [20, 44], [23, 52], [17, 62], [13, 70], [14, 80], [-14, 80], [-13, 70], [-17, 62], [-23, 52]]), plate(hide, cx - 20, 40)); q.rect(cx - 14, 78 + d, 28, 2, dark)
      if (back) { for (const k of [-1, 1]) { q.line(cx + k * 5, 52 + d, cx + k * 15, 58 + d, dark); q.line(cx + k * 15, 58 + d, cx + k * 6, 68 + d, dark) } q.line(cx, 52 + d, cx, 77 + d, ember); return }
      q.line(cx, 56 + d, cx, 76 + d, dark); for (const k of [-1, 1]) { q.line(cx + k * 2, 62 + d, cx + k * 14, 58 + d, dark); q.line(cx + k * 2, 68 + d, cx + k * 9, 67 + d, dark); q.line(cx + k * 2, 73 + d, cx + k * 9, 72 + d, dark) } q.line(cx - 13, 66 + d, cx - 9, 76 + d, ember, 2); q.line(cx + 13, 64 + d, cx + 10, 74 + d, ember); q.rect(cx - 12, 69 + d, 2, 3, hot)
    })
    for (const k of [-1, 1]) before(p, q => { const [x, y] = M([[k * 21, 50]])[0]; q.ellipse(x, y, 8.5, 7.5, ball(hide, x, y, 8.5, 7.5)); q.line(x - 6, y + 3, x + 6, y + 4, ember); q.line(x - 5, y - 2, x + 5, y - 1, dark) })
    before(p, q => { spider(q, -1, 1.05); spider(q, 1, 0.9) })
    before(p, q => { q.ellipse(cx, 37 + d, 17, 14, ball(hide, cx, 37 + d, 17, 14)); bands(q, cx, back ? [34, 40, 46, 51] : [29, 34], 15) })
    if (back) { top(); return }
    before(p, q => {
      q.poly(M([[-17, 36], [-8, 33], [0, 35], [8, 33], [17, 36], [14, 46], [6, 51], [0, 57], [-6, 51], [-14, 46]]), bronze); q.poly(M([[-14, 38], [-7, 36], [0, 38], [7, 36], [14, 38], [12, 44], [5, 49], [0, 54], [-5, 49], [-12, 44]]), plate(lit(hide, 0.95), cx - 14, 28))
      const rim = M([[-17, 36], [-8, 33], [0, 35], [8, 33], [16, 36]]); for (let i = 0; i < 4; i++) q.line(rim[i][0], rim[i][1], rim[i + 1][0], rim[i + 1][1], gilt); for (const k of [-1, 1]) q.line(cx + k * 5, 45 + d, cx + k * 11, 41 + d, bronze); stone(q, cx, 43 + d, 3.6)
    })
  }, spark(p, view, step) {
    // Embers and smoke about its feet.
    const mid = view === 'side' ? 50 : 54
    for (let i = 0; i < 16; i++) { const t = (step / 4 + i * 0.29) % 1, x = mid + ((i * 23) % 76) - 38 + Math.sin(t * 5 + i) * 3, y = 95 - t * (14 + (i % 5) * 9), c = t < 0.35 ? hex('#ffd060') : t < 0.7 ? hex('#ff7a24') : hex('#b8401c'); const n = t < 0.55 ? 2 : 1; for (let a = 0; a < n; a++) for (let b = 0; b < n; b++) gleam(p, Math.floor(x) + a, Math.floor(y) - b, c) }
  } },

  /** A naga with a great pale head all scales, a green and gold collar, green bracers over gray hands and a tail that loops up behind, coaxing a red-leaved sprout out of dead sand with a curl of green light. */
  ramunapExcavator: { w: 92, h: 68, body: 42, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = side ? 42 : 46, foot = 66, s = legs(step), d = sink(step), X = (u: number) => cx + e * u, M = (pts: Pt[]) => pts.map(([u, v]) => [X(u), v + d] as Pt)
    const scale = hex('#c6bb8c'), seam = hex('#857b56'), pale = hex('#ece3b8'), dim = hex('#9c9168'), belly = hex('#a78f78'), green = hex('#2f7a5c'), teal = hex('#5ed0b0'), gold = hex('#dbb252'), cloth = hex('#4b4354'), hand = hex('#8b7c92')
    const scales = (ox: number, oy: number, rx: number, ry: number): Fill => (x, y) => { const r = Math.floor((y - oy + 80) / 4), a = (((x - ox + (r % 2) * 3 + 120) % 6) + 6) % 6, b = (((y - oy + 80) % 4) + 4) % 4, t = ((x - ox) / rx) * 0.5 + ((y - oy) / ry) * 0.8; return (a < 1 ? b < 2 : a < 2 || a >= 5 ? b >= 2 && b < 3 : b >= 3) ? (t < -0.35 ? dim : seam) : t < -0.3 ? pale : t > 0.5 ? dim : scale }
    const rings = (x: number, y: number) => ((x * 2 + y * 3) % 9 < 2 ? seam : scale) as RGB
    const arm = (q: Pixels, a: Pt, b: Pt, c: Pt, t: number) => {
      tube(q, M([a, b]), 7, lit(scale, t), 6); tube(q, M([b, c]), 7.5, lit(green, t), 6); const [[x0, y0], [x1, y1]] = M([b, c]), n = Math.hypot(x1 - x0, y1 - y0), ux = (x1 - x0) / n, uy = (y1 - y0) / n
      for (const [k, f] of [[0.1, gold], [0.25, gold], [0.95, teal]] as [number, RGB][]) q.line(x0 + ux * n * k - uy * 3.4, y0 + uy * n * k + ux * 3.4, x0 + ux * n * k + uy * 3.4, y0 + uy * n * k - ux * 3.4, lit(f, t))
      q.ellipse(x1 + ux * 3, y1 + uy * 3, 3.6, 3.4, ball(lit(hand, t), x1 + ux * 3, y1 + uy * 3, 3.6, 3.4)); for (const r of [-0.7, 0, 0.7]) { const vx = ux * Math.cos(r) - uy * Math.sin(r), vy = ux * Math.sin(r) + uy * Math.cos(r); tube(q, [[x1 + ux * 3 + vx * 2, y1 + uy * 3 + vy * 2], [x1 + ux * 3 + vx * 7, y1 + uy * 3 + vy * 7]], 2.4, lit(hand, t), 1.6) }
    }
    const sprout = (q: Pixels, u: number) => {
      const x = X(u), f = foot, w = s, red = hex('#e0482c'), leaf = hex('#5cc83c'); q.ellipse(x, f, 7, 2.2, hex('#7fdc4a')); q.line(x, f - 1, x + w * 0.5, f - 11, leaf, 2)
      for (const [k, v, l] of [[-1, -7, 6], [1, -8, 7], [-1, -4, 4], [1, -4, 5]]) { q.poly([[x, f + v], [x + k * l * 0.5, f + v - 4], [x + k * (l + 1), f + v - 2 + w], [x + k * l * 0.5, f + v]], v < -6 ? red : leaf); if (v < -6) q.line(x + k, f + v - 1, x + k * l, f + v - 2 + w, hex('#ff9466')) } q.ellipse(x + w * 0.5 + 1, f - 12, 1.8, 2, hex('#d8ff8a'))
    }
    if (side) {
      before(p, q => tube(q, [[cx - 2, foot - 5], [cx - 18, foot - 4 - s], [cx - 31, foot - 9], [cx - 33 + s, foot - 24], [cx - 24 + s, foot - 32], [cx - 16 + s, foot - 24 + s], [cx - 19 + s * 2, foot - 16 + s]], 11, scale, 2.5, rings))
      before(p, q => arm(q, [5, 36], [10, 48 + s], [20, 48 + s], 0.78))
      before(p, q => { tube(q, [[cx - 9, foot - 5], [cx - 1, foot - 5], [cx + 8 + s, foot - 5]], 12, scale, 8, rings) }); before(p, q => { q.poly(M([[-7, 32], [6, 33], [9, 44], [7, 60], [-9, 60], [-9, 44]]), plate(cloth, cx - 8, 17)); q.rect(cx - 9, 53 + d, 17, 2, gold); q.poly(M([[-2, 54], [4, 54], [5, 62], [-3, 62]]), green) })
      before(p, q => { tube(q, M([[-1, 34], [0, 26], [4, 18]]), 14, belly, 13); for (let k = 0; k < 5; k++) q.line(X(3), 20 + k * 3 + d, X(8 - k), 21 + k * 3 + d, lit(belly, 0.7)) })
      before(p, q => { q.poly(M([[-11, 29], [-7, 27], [0, 31], [8, 30], [11, 35], [7, 41], [-4, 41], [-12, 35]]), green); for (const u of [-7, -3, 1, 5]) q.line(X(u), 31 + d, X(u), 40 + d, teal); q.line(X(-11), 29 + d, X(-7), 27 + d, gold, 2); q.line(X(-7), 28 + d, X(8), 31 + d, gold); q.line(X(-12), 35 + d, X(-4), 41 + d, gold); q.line(X(-4), 41 + d, X(7), 41 + d, gold) })
      before(p, q => { q.poly(bend(M([[-7, 16], [-5, 7], [4, 3], [14, 5], [22, 11], [29, 16], [29, 20], [23, 23], [10, 23], [0, 24], [-7, 16]])), scales(cx + 10, 13 + d, 19, 11)); q.line(X(12), 21 + d, X(27), 20 + d, seam); q.line(X(9), 19 + d, X(12), 21 + d, seam); q.set(X(27), 16 + d, seam); q.ellipse(X(18.5), 13 + d, 3.2, 3, hex('#4a3426')); q.ellipse(X(18.5), 13 + d, 2, 2, hex('#f0a63c')); q.rect(X(18), 12 + d, 2, 3, hex('#1a1014')); q.set(X(17), 11 + d, WHITE); q.line(X(14), 9 + d, X(22), 11 + d, seam) })
      if (step === 2) { p.line(X(29), 20 + d, X(33), 21 + d, hex('#d8405a')); p.set(X(34), 20 + d, hex('#d8405a')); p.set(X(34), 22 + d, hex('#d8405a')) }
      before(p, q => arm(q, [-3, 37], [3, 49 - s], [17, 53 - s], 1.06)); before(p, q => sprout(q, 36)); return
    }
    const tail = () => before(p, q => tube(q, [[X(-2), foot - 5], [X(-16), foot - 4], [X(-29), foot - 9], [X(-33) + s, foot - 24], [X(-25) + s, foot - 34], [X(-16) + s, foot - 27 + s], [X(-18) + s * 2, foot - 18 + s]], 11, scale, 2.5, rings))
    if (!back) tail()
    before(p, q => sprout(q, 34)); before(p, q => tube(q, [[X(-11), foot - 5], [X(0), foot - 4], [X(13) + s, foot - 5], [X(9), foot - 12]], 12, scale, 11, rings))
    before(p, q => { q.poly(M([[-10, 33], [10, 33], [10, 44], [8, 59], [-8, 59], [-10, 44]]), plate(cloth, cx - 10, 20)); q.rect(cx - 9, 53 + d, 18, 2, gold); q.poly(M([[-4, 55], [4, 55], [3, 63], [0, 65], [-3, 63]]), plate(green, cx - 4, 8)) })
    before(p, q => arm(q, [-12, 37], [-18, 48 + s], [-15, 55 + s], back ? 0.9 : 1.05)); before(p, q => arm(q, [12, 37], [20, 44 - s], [25, 46 - s], back ? 1.05 : 0.9))
    before(p, q => { tube(q, M([[0, 35], [0, 27], [0, 20]]), 20, back ? scale : belly, 18, back ? rings : undefined); if (!back) for (const v of [25, 28, 31]) q.line(cx - 4, v + d, cx + 4, v + d, lit(belly, 0.7)) })
    before(p, q => { q.poly(M([[-15, 31], [-8, 28], [-5, 32], [5, 32], [8, 28], [15, 31], [14, 36], [8, 42], [-8, 42], [-14, 36]]), green); for (const u of [-11, -7, -3, 1, 5, 9]) q.line(cx + u + 1, 33 + d, cx + u * 0.8 + 1, 40 + d, teal); for (const k of [-1, 1]) { q.line(cx + k * 15, 31 + d, cx + k * 8, 28 + d, gold, 2); q.line(cx + k * 14, 36 + d, cx + k * 8, 42 + d, gold) } q.line(cx - 8, 42 + d, cx + 8, 42 + d, gold); q.line(cx - 6, 32 + d, cx + 6, 32 + d, gold) })
    before(p, q => {
      const w = bend(M([[0, 3], [8, 5], [13, 10], [15, 17], [10, 23], [0, 26], [-10, 23], [-15, 17], [-13, 10], [-8, 5], [0, 3]])); q.poly(w, scales(cx, 14 + d, 15, 12)); if (back) return
      for (const k of [-1, 1]) { const x = cx + k * 10 - 0.5; q.ellipse(x, 14 + d, 3.2, 3, hex('#4a3426')); q.ellipse(x, 14 + d, 2.1, 2, hex('#f0a63c')); q.rect(x, 12 + d, 1, 4, hex('#1a1014')); q.set(x - 1, 12 + d, WHITE); q.line(x - 3, 10 + d + (k < 0 ? 0 : 1), x + 3, 10 + d + (k < 0 ? 1 : 0), seam) }
      for (let u = -8; u <= 8; u++) q.set(cx + u, 23 + d - Math.round((u * u) / 20), hex('#5c5238')); q.rect(cx - 3, 18 + d, 1, 1, hex('#5c5238')); q.rect(cx + 2, 18 + d, 1, 1, hex('#5c5238'))
      if (step === 2) { q.line(cx, 24 + d, cx, 28 + d, hex('#d8405a')); q.set(cx - 1, 29 + d, hex('#d8405a')); q.set(cx + 1, 29 + d, hex('#d8405a')) }
    })
    if (back) tail()
  }, spark(p, view, step) {
    // The green curl over the sprout.
    const x = view === 'side' ? 78 : view === 'back' ? 12 : 80, k = view === 'back' ? -1 : 1
    for (let i = 0; i < 130; i++) { const t = i / 130, a = t * 8.4 + (step / 4) * Math.PI * 2, r = 3 + t * 6, u = x + k * Math.cos(a) * r, v = 62 - t * 30 + Math.sin(a) * 2.5, c = (i + step * 11) % 44 < 12 ? hex('#e6ffc0') : hex('#56e25e'); if (Math.sin(a) > -0.2 || !p.solid(u, v)) { p.set(u, v, c); if (t < 0.85) gleam(p, u, v + 1, hex('#35b84c')) } }
    for (const [u, v] of [[-8, 0], [7, -1], [-5, 1], [9, 1]]) gleam(p, x + u, 64 + v - ((step + u + 16) % 3), hex('#b6ff7a'))
  } },

  /** A black jackal in bronze plate, tall ears up and nose to the sky, driving a long glaive into the ground till it cracks with red light, with red streamers flying out behind. */
  earthshakerKhenra: { w: 96, h: 76, body: 48, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', cx = side ? 44 : back ? 50 : 54, foot = 74, s = legs(step), d = sink(step), e = side || back ? -1 : 1, X = (u: number) => cx + e * u, M = (pts: Pt[]) => pts.map(([u, v]) => [X(u), v + d] as Pt)
    const fur = hex('#54434f'), ink = hex('#241a24'), gold = hex('#dc9434'), gilt = hex('#ffd480'), rust = hex('#93501f'), red = hex('#c9342a'), wine = hex('#7c1f28'), cloth = hex('#5b3c5c'), wood = hex('#a9703c'), pink = hex('#e08a78')
    const ribbon = (q: Pixels, a: Pt, len: number, rise: number, wide: number, phase: number, f: RGB) => {
      for (let i = 0; i <= len; i++) { const t = i / len, x = X(a[0] + i), y = a[1] + d - rise * t + Math.sin(t * 6.5 + phase + step * 1.57) * 3.4 * t, w = wide * (1 - t * 0.55) * (0.72 + 0.28 * Math.cos(t * 6.5 + phase + step * 1.57)); for (let v = 0; v < w; v++) q.set(x, y + v, v < 1 ? lit(f, 1.3) : Math.cos(t * 6.5 + phase + step * 1.57) < -0.2 || v > w * 0.7 ? lit(f, 0.68) : f) }
    }
    const leg = (q: Pixels, x: number, x1: number, lift: number, t: number) => {
      const f = foot - lift, k = 58 - lift * 0.6, o = side ? 3 : 0, m = (x + x1) / 2 + o; tube(q, [[x, 45 + d], [m, k]], 9, lit(fur, t), 7.5)
      q.poly([[m - 5, k - 4], [m + 4, k - 5], [m + 5, k + 3], [x1 + 3, f - 3], [x1 - 3, f - 3], [m - 4, k + 4]], plate(lit(gold, t), (m + x1) / 2 - 5, 10)); q.line(m, k - 4, x1, f - 4, lit(gilt, t)); q.line(m - 4, k + 3, m + 4, k + 2, lit(rust, t)); q.line((m + x1) / 2 - 3, (k + f) / 2 + 2, (m + x1) / 2 + 3, (k + f) / 2 + 1, lit(rust, t))
      const l = side ? x1 - 3 : x1 - 4; q.rect(l, f - 3, side ? 10 : 8, 4, lit(fur, t)); q.rect(l, f, side ? 10 : 8, 1, ink); for (const u of side ? [6, 8] : [2, 5]) q.set(l + u, f - 1, lit(gilt, t))
    }
    const arm = (q: Pixels, a: Pt, b: Pt, c: Pt, t: number) => {
      tube(q, M([a, b]), 6, lit(fur, t), 5); tube(q, M([b, c]), 6, lit(gold, t), 5); const [[x0, y0], [x1, y1]] = M([b, c]); for (const k of [0.2, 0.5, 0.8]) { const x = x0 + (x1 - x0) * k, y = y0 + (y1 - y0) * k; q.line(x - 1, y - 2, x + 1, y + 2, lit(rust, t)) }
      q.ellipse(x1 + e * -2, y1 - 1, 3.4, 3.4, ball(lit(fur, t), x1 - e * 2, y1 - 1, 3.4, 3.4)); q.rect(x1 - e * 2 - 1, y1 - 2, 3, 1, lit(fur, 1.5))
    }
    // The glaive, lifted a little and driven home again.
    const h = s === 0 ? 0 : -3, glaive = (q: Pixels, a: Pt, b: Pt, c: Pt) => {
      const [A, B, C] = [a, b, c].map(([u, v]) => [X(u), v + h] as Pt); q.line(A[0], A[1], B[0], B[1], wood, 2); q.line(A[0], A[1], B[0], B[1], lit(wood, 1.3)); const n = Math.hypot(C[0] - B[0], C[1] - B[1]), ux = (C[0] - B[0]) / n, uy = (C[1] - B[1]) / n, at = (k: number, w: number): Pt => [B[0] + ux * n * k - uy * w, B[1] + uy * n * k + ux * w]
      q.poly([at(-0.12, 1.5), at(0.05, 4), at(0.5, 3), at(0.68, 4.4), at(1, 0), at(0.68, -4.4), at(0.5, -3), at(0.05, -4), at(-0.12, -1.5)], (x, y) => { const v = (x + 0.5 - B[0]) * -uy + (y + 0.5 - B[1]) * ux, k = ((x + 0.5 - B[0]) * ux + (y + 0.5 - B[1]) * uy) / n; return k > 0.72 ? hex('#ffb090') : Math.abs(v) < 0.8 ? wine : v * e < 0 ? hex('#e88a58') : hex('#a8482c') }); const g = at(-0.06, 0); q.ellipse(g[0], g[1], 2.6, 2.6, gold)
    }
    const ears = (q: Pixels, x: number, y: number) => {
      if (side) { q.poly([[x - 7, y + 1], [x - 10, y - 13], [x - 1, y - 2]], lit(fur, 0.8)); q.poly([[x - 4, y], [x - 3, y - 14], [x + 3, y - 1]], fur); q.poly([[x - 2, y - 2], [x - 2, y - 9], [x + 1, y - 2]], pink); return }
      for (const k of [-1, 1]) { q.poly([[x + k, y - 1], [x + k * 6, y - 14 + (s === k ? 1 : 0)], [x + k * 7.5, y + 2]], k > 0 ? lit(fur, 0.85) : fur); if (!back) q.poly([[x + k * 3, y - 1], [x + k * 5.5, y - 9], [x + k * 6, y + 1]], pink) }
    }
    const head = (q: Pixels, x: number, y: number) => {
      ears(q, x, y - 3)
      if (side) {
        // Nose up, howling as the glaive goes in.
        q.ellipse(x - 1, y, 6.5, 6, ball(fur, x - 1, y, 6.5, 6)); q.poly([[x + 1, y - 5], [x + 14, y - 8], [x + 15, y - 5], [x + 6, y + 1]], lit(fur, 1.12)); q.poly([[x + 2, y + 1], [x + 7, y + 1], [x + 12, y - 1 + (s ? 1 : -1)], [x + 11, y + 2 + (s ? 1 : -1)], [x + 2, y + 6]], lit(fur, 0.8)); q.rect(x + 13, y - 9, 3, 3, ink); q.line(x + 8, y - 2, x + 13, y - 4, WHITE); q.rect(x + 3, y - 3, 3, 2, hex('#ffcf3a')); q.set(x + 5, y - 3, ink); q.line(x + 1, y - 5, x + 6, y - 5, ink); return
      }
      q.ellipse(x, y, 7, 6.5, ball(fur, x, y, 7, 6.5)); if (back) { q.line(x, y - 5, x, y + 5, lit(fur, 0.7)); return }
      q.poly([[x - 4, y], [x + 4, y], [x + 3, y + 9], [x - 3, y + 9]], plate(lit(fur, 1.18), x - 4, 8)); q.rect(x - 2, y + 7, 4, 2, ink); for (const k of [-1, 1]) { const u = k < 0 ? x - 5 : x + 2; q.rect(u, y - 1, 3, 2, hex('#ffcf3a')); q.rect(k < 0 ? u + 2 : u, y - 1, 1, 2, ink) } q.line(x - 6, y - 3, x - 3, y - 2, ink); q.line(x + 2, y - 2, x + 5, y - 3, ink)
    }
    const ribbons = () => before(p, q => { ribbon(q, [5, 23], 27, 16, 4, 0.4, red); ribbon(q, [5, 43], 31, 9, 5, 2, red); ribbon(q, [4, 48], 33, 1, 5.5, 3.5, lit(red, 0.9)); ribbon(q, [4, 52], 23, -8, 3.5, 5, cloth) })
    const body = (q: Pixels, w: number) => {
      q.poly(M([[-w, 25], [w, 25], [w + 1, 31], [w - 2, 39], [w - 1, 47], [1 - w, 47], [2 - w, 39], [-w - 1, 31]]), plate(cloth, cx - w, w * 2)); q.poly(M([[-w, 24], [w, 24], [w, 29], [0, 33], [-w, 29]]), plate(gold, cx - w, w * 2)); q.line(X(-w + 1), 30 + d, X(0), 33 + d, gilt); q.line(X(0), 33 + d, X(w - 1), 30 + d, gilt)
      q.rect(cx - w + 1, 39 + d, w * 2 - 2, 5, plate(gold, cx - w, w * 2)); q.rect(cx - w + 1, 41 + d, w * 2 - 2, 1, rust); q.rect(cx - 1, 39 + d, 3, 5, gilt)
    }
    const skirt = (q: Pixels, w: number) => { q.poly(M([[-w, 44], [w, 44], [w + 4, 56], [w - 1, 59], [w - 4, 54], [0, 60], [4 - w, 54], [1 - w, 58], [-w - 3, 55]]), plate(wine, cx - w, w * 2)); q.poly(M([[-4, 44], [4, 44], [3, 58], [0, 61], [-3, 58]]), plate(gold, cx - 4, 8)); q.line(X(0), 46 + d, X(0), 58 + d, rust) }
    const pad = (q: Pixels, a: Pt, t: number) => { const [x, y] = M([a])[0]; q.ellipse(x, y, 6, 5.4, ball(lit(gold, t), x, y, 6, 5.4)); q.line(x - 5, y + 1, x + 5, y + 2, lit(rust, t)); q.line(x - 4, y + 3, x + 4, y + 4, lit(gilt, t)) }
    if (side) {
      ribbons(); before(p, q => arm(q, [-3, 30], [-12, 31], [-20, 24 + h], 0.78)); before(p, q => leg(q, cx - 1, cx - 2 - s * 9, s < 0 ? 3 : 0, 0.75)); before(p, q => leg(q, cx, cx + 3 + s * 8, s > 0 ? 3 : 0, 1))
      before(p, q => body(q, 7)); before(p, q => skirt(q, 6)); before(p, q => head(q, cx + 3, 18 + d)); before(p, q => glaive(q, [-15, 5], [-35, 52], [-42, 73])); before(p, q => arm(q, [1, 30], [-11, 40], [-26, 36 + h], 1.06)); before(p, q => pad(q, [1, 28], 1.05)); return
    }
    const E = back ? 1 : 0
    if (!back) ribbons(); if (back) { before(p, q => glaive(q, [-9, 5], [-31, 52], [-38, 73])); before(p, q => arm(q, [-8, 29], [-15, 22], [-17, 17 + h], 1)); before(p, q => arm(q, [-5, 31], [-14, 38], [-23, 33 + h], 0.9)) }
    before(p, q => leg(q, X(-5), X(-8), s > 0 ? 3 : 0, E ? 0.85 : 1)); before(p, q => leg(q, X(5), X(9), s < 0 ? 3 : 0, E ? 1 : 0.85))
    before(p, q => body(q, 9)); before(p, q => skirt(q, 8)); if (back) ribbons()
    before(p, q => head(q, X(0), 17 + d)); before(p, q => pad(q, [-10, 27], E ? 0.9 : 1.05)); if (back) { before(p, q => pad(q, [10, 27], 1)); return }
    before(p, q => glaive(q, [-9, 5], [-31, 52], [-38, 73])); before(p, q => arm(q, [-10, 29], [-19, 25], [-17, 18 + h], 1.05)); before(p, q => pad(q, [10, 27], 0.88)); before(p, q => arm(q, [9, 31], [-4, 38], [-22, 33 + h], 0.95))
  }, spark(p, view, step) {
    // Red light where the point goes in, running out along the ground.
    const x = view === 'front' ? 16 : view === 'side' ? 86 : 88, k = view === 'front' ? 1 : -1, hit = step % 2 === 0, c1 = hex('#ff4a4a'), c2 = hex('#ffb0a0')
    for (const [a, l] of [[0.1, 26], [0.5, 15], [1.1, 13], [1.9, 11], [2.7, 9], [3.05, 10]]) { const n = l * (hit ? 1 : 0.55); for (let i = 1; i < n; i++) { const u = x + k * Math.cos(a) * i, v = 73 - Math.sin(a) * i + (i % 4 < 2 ? 0 : 1); if ((i + step) % 5 < 4 && u < 94) gleam(p, u, v, i < n * 0.45 ? c2 : c1) } }
    for (let i = -14; i < 22; i++) if ((i * 7 + step * 5 + 70) % 6 < 3 && x + k * i < 94 && x + k * i > 1) gleam(p, x + k * i, 74 - (i % 3 ? 0 : 1), c1)
    if (hit) for (const [u, v] of [[0, 0], [1, 0], [-1, 0], [0, -1], [0, -2], [0, 1]]) p.set(x + u, 72 + v, WHITE)
  } },
} satisfies Record<string, Beast>
