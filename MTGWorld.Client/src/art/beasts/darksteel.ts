import { type Fill, hex, lit, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, INK, legs, sink, slab, WHITE } from './tools.ts'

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
/** Worn metal between two columns: a bright edge on the left, dark on the right, and a few dents. */
const plate = (f: RGB, x0: number, w: number): Fill => {
  const hi = lit(f, 1.3), lo = lit(f, 0.68), pit = lit(f, 0.8)
  return (x, y) => { const t = (x + 0.5 - x0) / w; return t < 0.2 ? hi : t > 0.7 ? lo : (x * 7 + y * 12 + 400) % 31 < 2 ? pit : f }
}
/** A bolt between two points: a ragged blue glow with a white thread that jumps about in it. */
const bolt = (p: Pixels, [x0, y0]: Pt, [x1, y1]: Pt, step: number, wide = 3) => {
  const n = Math.ceil(Math.hypot(x1 - x0, y1 - y0)), nx = -(y1 - y0) / n, ny = (x1 - x0) / n, at = (i: number): Pt => { const k = i === 0 || i >= n ? 0 : Math.sin(i * 1.9 + step * 2.3 + x0) * wide * 0.6; return [x0 + ((x1 - x0) * i) / n + nx * k, y0 + ((y1 - y0) * i) / n + ny * k] }
  bar(p, [x0, y0], [x1, y1], wide * 2, (x, y) => ((x * 3 + y * 5 + step * 3) % 7 < 2 ? hex('#9fdcff') : (x + y + step) % 2 ? hex('#5aa6e6') : null)); bar(p, [x0, y0], [x1, y1], wide, hex('#9fdcff'))
  for (let i = 0; i < n; i += 2) { const a = at(i), b = at(Math.min(n, i + 2)); p.line(a[0], a[1], b[0], b[1], WHITE) }
}

/** Darksteel. */
export const DARKSTEEL = {
  /** A tower of black iron with a head like a small stove: two coals for eyes, chimneys smoking on both shoulders, one arm all shoulder and gauntlet, embers in every joint, and rings of yellow light that turn about it. */
  darksteelColossus: { w: 96, h: 98, body: 39, glow: 0.05, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = 48, foot = 96, s = legs(step), d = sink(step) + 4, X = (u: number) => cx + e * u
    const iron = hex('#4b4e59'), dark = hex('#2a2c35'), pale = hex('#8b90a0'), coal = hex('#ff8a1e'), hot = hex('#ffc84a')
    const P = (q: Pixels, pts: Pt[], f: Fill) => q.poly(pts.map(([u, v]) => [X(u), v + d] as Pt), f)
    const pipe = (q: Pixels, a: Pt, b: Pt, t = 1) => { const A: Pt = [X(a[0]), a[1] + d], B: Pt = [X(b[0]), b[1] + d]; bar(q, A, B, 4.4, lit(iron, 0.8 * t)); bar(q, [A[0] - 1, A[1] - 1], [B[0] - 1, B[1] - 1], 1.4, lit(iron, 1.15 * t)); q.ellipse(B[0], B[1], 2.6, 2.6, lit(iron, 1.25 * t)); q.ellipse(B[0], B[1], 1.5, 1.5, hex('#17171d')) }
    const leg = (q: Pixels, x: number, x1: number, lift: number, t: number) => {
      const f = foot - lift, k = 76 - lift + d * 0.5, m = (x + x1) / 2 + (side ? 1.5 : 0), c = lit(iron, t)
      bar(q, [x, 56 + d], [m, k], 14, plate(c, m - 7, 14), 12.5); for (const v of [62, 67]) q.line(m - 5, v + d, m + 5, v + 1 + d, lit(dark, t))
      bar(q, [m, k], [x1, f - 2], 11, plate(c, x1 - 6, 12), 13); q.rect(m - 5, k + 4, 10, 1, coal); q.ellipse(m, k, 7.4, 5, ball(lit(c, 1.12), m, k, 7.4, 5)); q.line(m - 5, k + 2, m + 4, k + 2, lit(dark, t))
      const l = side ? x1 - 7 : x1 - 8; q.poly([[l + 2, f - 5], [l + (side ? 13 : 14), f - 5], [l + (side ? 18 : 16), f], [l, f]], plate(c, l, 17))
    }
    const head = (q: Pixels, x: number) => {
      const y = 5 + d; q.rect(x - 2, y + 9, 5, 5, dark); q.rect(x - 5, y + 1, 10, 9, plate(iron, x - 5, 10)); q.rect(x - 4, y, 8, 1, pale); q.rect(x - 5, y + 2, 10, 1, lit(iron, 0.7)); if (back) return
      if (side) { q.rect(x + 1, y + 4, 3, 3, coal); q.rect(x + 2, y + 4, 2, 2, hot) } else for (const u of [-4, 1]) { q.rect(x + u, y + 4, 3, 3, coal); q.rect(x + u + 1, y + 4, 1, 2, hot) }
    }
    // The great arm: a ball of a shoulder, two hoses, and a gauntlet as long as a leg.
    const great = (q: Pixels, u: number, sw: number, lift: number) => {
      const a = X(u), w = (k: number) => a + sw * k, y = d - lift
      limb(q, [[a - 4, 35 + d], [w(0.3) - 7, 41 + y], [w(0.5) - 3, 48 + y]], 4.4, lit(iron, 1.1)); limb(q, [[a + 4, 35 + d], [w(0.3) + 5, 41 + y], [w(0.5) + 3, 48 + y]], 4.4, lit(iron, 0.8)); q.rect(w(0.5) - 4, 44 + y, 7, 3, coal)
      q.poly([[w(0.5) - 9, 48 + y], [w(0.5) - 4, 45 + y], [w(0.5) + 6, 45 + y], [w(0.5) + 10, 50 + y], [w(1) + 9, 66 + y], [w(1) - 8, 67 + y], [w(0.6) - 11, 58 + y]], plate(iron, w(0.7) - 10, 20)); q.line(w(0.6) - 9, 53 + y, w(0.6) + 8, 52 + y, dark); q.line(w(0.9) - 8, 63 + y, w(0.9) + 7, 62 + y, dark); q.rect(w(0.7) - 4, 56 + y, 2, 2, pale); q.rect(w(0.7) + 2, 56 + y, 2, 2, dark)
      q.poly([[w(1) - 8, 68 + y], [w(1) + 8, 67 + y], [w(1) + 9, 74 + y], [w(1) + 5, 80 + y], [w(1) - 6, 80 + y], [w(1) - 9, 74 + y]], plate(lit(iron, 1.08), w(1) - 9, 18)); for (const k of [-5, -1, 3]) q.rect(w(1) + k, 73 + y, 1, 8, dark); q.rect(w(1) - 7, 72 + y, 14, 1, dark)
      q.ellipse(a, 27 + d, 11.5, 11, ball(iron, a, 27 + d, 11.5, 11)); q.ellipse(a - 4, 21 + d, 3, 1.6, pale); q.line(a - 9, 31 + d, a + 8, 32 + d, dark); q.line(a - 7, 34 + d, a + 6, 35 + d, dark)
    }
    const small = (q: Pixels, pts: Pt[], t: number) => {
      const [a, b, c] = pts, f = lit(iron, t); limb(q, [a, b], 7, lit(f, 0.85)); q.rect(b[0] - 3, b[1] - 1, 6, 2, coal); bar(q, [b[0], b[1] + 1], c, 9, plate(f, (b[0] + c[0]) / 2 - 5, 10), 11); q.line(b[0] - 3, b[1] + 5, b[0] + 4, b[1] + 5, dark)
      for (const [u, v, w] of [[-5, 4, -4], [-2, 8, -3], [1, 9, 1], [4, 7, 5]]) { bar(q, [c[0] + u * 0.8, c[1]], [c[0] + u, c[1] + v * 0.6], 2.6, lit(f, 1.1)); q.line(c[0] + u, c[1] + v * 0.6, c[0] + w, c[1] + v + 1, lit(f, 0.85), 2) }
    }
    if (side) {
      for (const [a, b] of [[[7, 20], [16, 10]], [[3, 18], [-7, 7]]] as [Pt, Pt][]) pipe(p, a, b, 0.75)
      small(p, [[cx + 5, 28 + d], [cx + 8 + s * 4, 43 + d], [cx + 13 + s * 7, 54 + d]], 0.7)
      before(p, q => leg(q, cx - 1, cx - 2 - s * 9, s < 0 ? 3 : 0, 0.7)); before(p, q => leg(q, cx + 1, cx + 1 + s * 9, s > 0 ? 3 : 0, 1))
      before(p, q => { q.rect(cx - 8, 46 + d, 16, 13, plate(iron, cx - 8, 16)); q.rect(cx - 7, 44 + d, 13, 3, dark); q.rect(cx + 2, 45 + d, 5, 3, coal); q.rect(cx - 8, 52 + d, 16, 1, dark) })
      before(p, q => { P(q, [[-12, 20], [-6, 15], [7, 16], [15, 22], [15, 32], [9, 45], [-7, 45], [-13, 33]], plate(iron, cx - 13, 28)); q.line(cx + 5, 31 + d, cx + 14, 29 + d, dark); P(q, [[10, 35], [13, 33], [11, 39], [8, 40]], coal) })
      before(p, q => head(q, cx + 4)); before(p, q => { for (const [a, b] of [[[-10, 20], [-19, 9]], [[-12, 26], [-25, 21]], [[-11, 31], [-22, 34]]] as [Pt, Pt][]) pipe(q, a, b) }); before(p, q => pipe(q, [-8 - s * 3, 58], [-19 - s * 3, 61]))
      before(p, q => great(q, -6, -s * 7 + 1, 0)); return
    }
    const lf = s > 0 ? 3 : 0, rf = s < 0 ? 3 : 0
    before(p, q => leg(q, X(-9), X(-11), lf, back ? 0.85 : 1)); before(p, q => leg(q, X(9), X(10), rf, back ? 1 : 0.85))
    // The hips, the belt and what hangs from it, with fire showing at the seams.
    P(p, [[-10, 42], [10, 42], [13, 58], [-13, 58]], dark); P(p, [[-10, 50], [-7, 49], [-9, 60], [-11, 61]], coal); P(p, [[8, 48], [11, 50], [10, 60], [8, 58]], coal); P(p, [[-8, 46], [-3, 46], [-4, 48], [-7, 48]], hot)
    before(p, q => { P(q, [[-6, 54], [6, 54], [6, 62], [3, 66], [-3, 66], [-6, 62]], plate(iron, cx - 6, 12)); q.rect(cx - 7, 49 + d, 14, 6, plate(lit(iron, 1.1), cx - 7, 14)); q.rect(cx - 5, 51 + d, 10, 2, dark) })
    before(p, q => P(q, [[-10, 49], [-16, 49], [-22, 57], [-19, 60], [-14, 55], [-11, 59]], iron)); before(p, q => P(q, [[10, 47], [16, 48], [20, 56], [14, 59], [11, 54]], lit(iron, 0.85)))
    before(p, q => { for (const [a, b] of [[[14, 19], [18, 7]], [[18, 19], [25, 10]], [[21, 22], [33, 17]]] as [Pt, Pt][]) pipe(q, a, b, 0.95) }); before(p, q => pipe(q, [25, 47 + s * 2], [37, 43 + s * 2])); before(p, q => small(q, [[X(20), 28 + d], [X(25), 42 + d + s * 2], [X(28), 55 + d + s * 2]], back ? 1 : 0.88))
    before(p, q => {
      P(q, [[-19, 20], [-6, 16], [8, 16], [22, 18], [25, 25], [20, 30], [15, 38], [10, 46], [-9, 45], [-15, 36], [-20, 30]], plate(iron, cx - 20, 46))
      if (back) { q.rect(cx - 2, 19 + d, 4, 26, dark); for (const v of [22, 27, 32, 37, 42]) q.rect(cx - 2, v + d, 4, 2, iron); for (const u of [-1, 1]) { q.line(cx + u * 5, 20 + d, cx + u * 14, 28 + d, dark); q.line(cx + u * 14, 28 + d, cx + u * 6, 38 + d, dark) } return }
      P(q, [[-10, 19], [0, 21], [4, 29], [-6, 31], [-15, 26]], lit(iron, 1.18)); P(q, [[5, 20], [18, 20], [20, 25], [15, 30], [7, 28]], lit(iron, 0.95)); q.line(cx - 15, 27 + d, cx - 6, 32 + d, dark); q.line(cx - 6, 32 + d, cx + 5, 30 + d, dark); q.line(cx + 6, 30 + d, cx + 16, 31 + d, dark); q.line(cx + 2, 31 + d, cx + 1, 44 + d, dark); q.line(cx + 2, 37 + d, cx + 12, 36 + d, dark)
      P(q, [[-13, 32], [-6, 34], [-7, 37], [-13, 35]], coal); P(q, [[-11, 38], [-5, 39], [-6, 42], [-10, 41]], coal); q.rect(cx - 11, 33 + d, 4, 1, hot); q.rect(cx - 9, 39 + d, 3, 1, hot); P(q, [[12, 33], [16, 32], [13, 37]], coal)
    })
    before(p, q => head(q, X(1))); before(p, q => { for (const [a, b] of [[[-23, 18], [-25, 7]], [[-29, 20], [-39, 10]], [[-33, 25], [-44, 20]], [[-33, 31], [-43, 33]]] as [Pt, Pt][]) pipe(q, a, b) }); before(p, q => pipe(q, [-30, 62 - s * 2], [-42, 66 - s * 2])); before(p, q => great(q, -26, 0, s * 2))
    before(p, q => pipe(q, [-18, 57 - s * 2], [-11, 54 - s * 2]))
  }, spark(p, view, step) {
    const side = view === 'side', e = view === 'back' ? -1 : 1, d = sink(step) + 4, X = (u: number) => 48 + e * u
    // Smoke from the chimneys, thinning as it climbs.
    for (const [u, v] of side ? [[-19, 9], [16, 10]] : [[-25, 7], [-39, 10], [18, 7], [25, 10]]) for (let k = 0; k < 3; k++) { const a = (step + k * 1.34) % 4, y = v + d - 3 - a * 2, x = X(u + Math.sign(u) * a * 0.9) + Math.sin(a * 2 + u); if (y > 1) p.rect(x - 1, y, a < 2.4 ? 3 : 2, a < 2.4 ? 2 : 1, hex(a < 1.2 ? '#57524e' : a < 2.4 ? '#7d766e' : '#a39b8f')) }
    // The rings: behind it at the far side, across it at the near one.
    const rings = [[0, 27, side ? 27 : 41, 5, -0.05], [-2, 43, side ? 25 : 38, 5, 0.05], [1, 58, side ? 27 : 42, 6, -0.06], [0, 72, side ? 24 : 34, 5, 0.06]]
    rings.forEach(([u, v, rx, ry, tilt], i) => { for (let k = 0; k < 600; k++) {
      const a = (k / 600) * Math.PI * 2, x = Math.floor(X(u) + Math.cos(a) * rx), y = Math.floor(v + 4 + Math.sin(a) * ry + Math.cos(a) * rx * tilt * e), turn = (k / 600 + step / 4 + i * 0.3) % 1
      if (Math.sin(a) < 0.1 && p.solid(x, y)) continue
      p.set(x, y, turn < 0.18 ? hex('#fffbc0') : turn < 0.7 ? hex('#f6e23c') : hex('#c9b02a'))
    } })
  } },

  /** All mouth: a dome of old iron with fangs over a bucket of blue-white fire, a ribbed back, and scythes for legs that hang on it by nothing but lightning. */
  arcboundRavager: { w: 92, h: 58, body: 38, glow: 0.08, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', cx = 46, foot = 56, s = legs(step), d = sink(step), e = back ? -1 : 1, X = (u: number) => cx + e * u
    const iron = hex('#625f50'), dark = hex('#302f27'), pale = hex('#a39e84'), glow = hex('#dff6ff'), blue = hex('#86c8f2')
    // A leg of plates: a long shell curving to a point, and a shorter blade inside it.
    const scythe = (q: Pixels, x: number, lift: number, dir: number, t: number, k = 1) => {
      const f = foot - lift, c = lit(iron, t), Y = (v: number) => f - v * k, U = (u: number) => x + dir * u * k
      q.poly([[U(2), Y(31)], [U(9), Y(26)], [U(13), Y(16)], [U(12), Y(0)], [U(8), Y(10)], [U(3), Y(17)]], lit(c, 0.72))
      q.poly([[U(-1), Y(37)], [U(-6), Y(32)], [U(-9), Y(22)], [U(-7), Y(11)], [U(-1), Y(3)], [U(7), Y(0)], [U(2), Y(8)], [U(1), Y(17)], [U(5), Y(25)], [U(5), Y(34)]], (a, b) => { const u = ((a - x) * dir) / k, v = (f - b) / k; return u < -5 + Math.abs(v - 20) * 0.18 ? pale : u > 1 ? lit(c, 0.74) : c })
      q.line(U(-6), Y(26), U(3), Y(24), lit(dark, t)); q.line(U(-7), Y(16), U(1), Y(14), lit(dark, t)); for (const u of [-3, 0, 3]) q.rect(U(u) - 1, Y(39.5), 2, 3, lit(pale, t * 0.8))
    }
    const node = (q: Pixels, x: number, y: number, dir: number, t: number) => { q.ellipse(x, y, 6, 5, ball(lit(iron, t), x, y, 6, 5)); q.rect(x + dir * 5 - 1, y - 4, 3, 9, lit(dark, t * 1.2)); q.rect(x + dir * 7 - 1, y - 3, 2, 7, lit(pale, t)); q.line(x - dir * 2, y - 4, x - dir * 2, y + 4, lit(dark, t)) }
    const rib = (q: Pixels, a: Pt, m: Pt, b: Pt, t: number) => { limb(q, [a, m, b], 5, lit(iron, t), 4); q.line(a[0], a[1] - 2, m[0], m[1] - 2, lit(pale, t)) }
    const fang = (q: Pixels, x: number, y: number, long: number) => q.poly([[x - 2.5, y], [x + 3, y], [x + 0.5, y + long + 1.5]], lit(dark, 0.8))
    if (side) {
      node(p, 62, 8, -1, 0.65); node(p, 23, 11, -1, 0.65); scythe(p, 61 + s * 4, s > 0 ? 3 : 0, 1, 0.62); scythe(p, 19 - s * 4, s < 0 ? 2 : 0, 1, 0.62, 0.8)
      before(p, q => { q.poly([[16, 30 + d], [20, 20 + d], [32, 13 + d], [48, 12 + d], [60, 18 + d], [60, 34 + d], [42, 40 + d], [24, 38 + d]], dark); for (let i = 0; i < 6; i++) { const x = 19 + i * 7; rib(q, [x + 3, 21 - Math.sin((i + 1) * 0.55) * 6 + d], [x, 28 + d], [x + 3, 37 - i * 0.3 + d], i % 2 ? 1 : 0.85) } })
      // The jaw hangs open like the bucket of a digger, and what is in it lights the ground.
      before(p, q => { q.poly([[54, 28 + d], [62, 28 + d], [62, 48], [80, 48], [82, 54], [58, 55], [53, 46]], iron); q.poly([[55, 30 + d], [57, 30 + d], [57, 47], [55, 44]], pale); q.rect(60, 52, 20, 1, dark); q.poly([[60, 28 + d], [81, 27 + d], [79, 48], [61, 49]], x => (x < 63 || x > 78 ? blue : x < 65 || x > 76 ? glow : WHITE)) })
      before(p, q => { q.poly([[49, 30 + d], [50, 21 + d], [57, 15 + d], [70, 14 + d], [80, 19 + d], [85, 27 + d], [83, 31 + d], [70, 30 + d], [58, 33 + d]], ball(iron, 67, 23 + d, 18, 10)); q.line(56, 18 + d, 68, 16 + d, pale); q.line(54, 27 + d, 82, 26 + d, dark) }); for (const [x, l] of [[62, 5], [67, 7], [72, 5], [77, 8], [82, 6]]) fang(p, x, 30 + d, l)
      p.ellipse(64, 23 + d, 4.4, 3.6, dark); p.ellipse(64, 23 + d, 2.9, 2.4, blue); p.ellipse(64, 23 + d, 1.8, 1.4, WHITE)
      before(p, q => scythe(q, 14 + s * 3, s > 0 ? 2 : 0, 1, 1, 0.82)); before(p, q => node(q, 13, 9 + d, -1, 1)); before(p, q => scythe(q, 41 - s * 4, s < 0 ? 3 : 0, 1, 1)); before(p, q => node(q, 41, 7 + d, -1, 1)); return
    }
    const l = s > 0 ? 3 : 0, r = s < 0 ? 3 : 0
    const claws = () => { before(p, q => scythe(q, X(-34), l, e, back ? 0.9 : 1)); before(p, q => scythe(q, X(33), r, -e, back ? 1 : 0.9)); node(p, X(-34), 8 + d, -e, 1); node(p, X(33), 7 + (1 - d), e, 1) }
    if (back) {
      node(p, cx - 17, 21 + d, -1, 0.9); node(p, cx + 17, 21 + d, 1, 0.9)
      // The bucket of its jaw from behind, with light spilling out past it.
      p.poly([[cx - 16, 40], [cx + 16, 40], [cx + 18, 53], [cx - 18, 53]], (x, y) => ((x + y + step) % 2 ? blue : glow)); before(p, q => { q.poly([[cx - 15, 36 + d], [cx + 15, 36 + d], [cx + 13, 55], [cx - 13, 55]], slab(lit(iron, 0.85), cx - 15, 30)); q.rect(cx - 12, 52, 24, 1, dark) })
      before(p, q => { q.poly([[cx - 15, 40 + d], [cx - 17, 24 + d], [cx - 9, 12 + d], [cx + 9, 12 + d], [cx + 17, 24 + d], [cx + 15, 40 + d], [cx + 5, 48 + d], [cx - 5, 48 + d]], dark); for (let i = 0; i < 6; i++) { const y = 14 + i * 6 + d, w = [9, 13, 15, 15, 12, 7][i]; limb(q, [[cx - w, y + 4], [cx, y], [cx + w, y + 4]], 4.4, x => (x < cx - w * 0.5 ? pale : x > cx + w * 0.5 ? lit(iron, 0.75) : iron)) } q.rect(cx - 1, 13 + d, 3, 34, dark); for (let i = 0; i < 6; i++) q.rect(cx - 1, 14 + i * 6 + d, 3, 3, pale) }); claws(); return
    }
    before(p, q => { q.poly([[30, 24 + d], [33, 12 + d], [46, 8 + d], [60, 12 + d], [66, 24 + d], [60, 36 + d], [44, 30 + d]], dark); for (let i = 0; i < 5; i++) rib(q, [36 + i * 6, 11 + Math.abs(i - 1.5) * 1.2 + d], [40 + i * 6, 17 + i + d], [41 + i * 5.5, 27 + i * 1.5 + d], i % 2 ? 1 : 0.84) })
    node(p, 25, 21 + d, -1, 0.95); node(p, 69, 20 + d, 1, 0.85)
    before(p, q => { q.poly([[27, 28 + d], [60, 28 + d], [60, 42], [57, 55], [30, 55], [28, 42]], iron); q.rect(28, 31 + d, 2, 20, pale); q.rect(57, 31 + d, 2, 18, lit(iron, 0.7)); q.rect(31, 53, 26, 1, dark); q.poly([[31, 28 + d], [56, 28 + d], [55, 44], [53, 51], [34, 51], [32, 44]], (x, y) => (x < 33 || x > 53 || y > 49 ? blue : x < 35 || x > 51 || y > 47 ? glow : WHITE)) })
    before(p, q => { q.poly([[23, 31 + d], [25, 23 + d], [32, 17 + d], [43, 15 + d], [54, 17 + d], [61, 23 + d], [63, 31 + d], [56, 30 + d], [43, 32 + d], [30, 31 + d]], ball(iron, 43, 24 + d, 19, 9)); q.line(31, 20 + d, 43, 17 + d, pale); q.line(27, 27 + d, 50, 27 + d, dark) }); for (const [x, t] of [[32, 5], [37, 7], [42, 5], [47, 8], [52, 6], [56, 5]]) fang(p, x, 30 + d, t)
    p.ellipse(57, 23 + d, 4.6, 4, dark); p.ellipse(57, 23 + d, 3.2, 2.7, blue); p.ellipse(57, 23 + d, 2, 1.6, WHITE)
    p.ellipse(30, 24 + d, 2.4, 2, dark); p.ellipse(30, 24 + d, 1.5, 1.2, blue)
    claws()
  }, spark(p, view, step) {
    const s = legs(step), d = sink(step), e = view === 'back' ? -1 : 1, X = (u: number) => 46 + e * u
    if (view === 'side') { bolt(p, [41, 11 + d], [41 - s * 4, 18 + d], step, 2); bolt(p, [47, 7 + d], [56, 15 + d], step + 1, 2); bolt(p, [13, 14 + d], [14 + s * 3, 23 + d], step + 2, 2); bolt(p, [18, 11 + d], [26, 18 + d], step + 3, 2); bolt(p, [66, 12], [69, 16 + d], step, 1.6); return }
    bolt(p, [X(-34), 13 + d], [X(-34), 17 + d], step, 3); bolt(p, [X(33), 13], [X(33), 17 + d], step + 1, 3); bolt(p, [X(-29), 9 + d], [X(-20), 18 + d], step + 2, 2.6); bolt(p, [X(28), 9], [X(21), 17 + d], step + 3, 2.6)
  } },

  /** A bald goblin all ears, elbows and goggles, with eyes like two fried eggs: a claw hammer held high, a chisel in the other hand, a pail of tools at his hip, and the tarpaulin he sleeps under for a kilt. */
  slobadGoblinTinkerer: { w: 68, h: 48, body: 33, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = side ? 31 : back ? 36 : 32, foot = 46, s = legs(step), d = sink(step), X = (u: number) => cx + e * u, Y = (v: number) => v + d
    const skin = hex('#8fb03c'), dim = hex('#5d7a2a'), lime = hex('#c3d860'), vest = hex('#4a4650'), wrap = hex('#98a0aa'), cloth = hex('#8d8550'), shade = hex('#5f5836'), steel = hex('#b9c2cc'), wood = hex('#9a6434'), warm = hex('#e8763a'), yolk = hex('#ffc62e')
    const leg = (q: Pixels, x: number, x1: number, lift: number, t: number) => { const f = foot - lift; limb(q, [[x, 35 + d], [(x + x1) / 2 + (side ? 2 : x < cx ? -1.5 : 1.5), 39], [x1, f - 2]], 3.6, lit(skin, t * 0.9), 3); const l = side ? x1 - 2 : x1 - 3.5; q.rect(l, f - 2, 7, 2, lit(skin, t)); for (const k of [1, 3, 5]) q.rect(l + k, f - 1, 1, 1, lit(dim, t)); q.rect(x1 - 2, f - 4, 4, 2, lit(wrap, t * 0.8)) }
    const hammer = (q: Pixels, x: number, y: number, lean: number) => {
      const t: Pt = [x + lean, y - 15], u = (k: number) => t[0] + e * k; bar(q, [x - lean * 0.4, y + 6], t, 2.6, wood); q.rect(u(0) - 2, t[1] - 3, 4, 6, steel)
      q.poly([[u(1), t[1] - 3], [u(5), t[1] - 2], [u(5), t[1] + 1], [u(1), t[1] + 2]], lit(steel, 0.85)); q.rect(Math.min(u(5), u(9)), t[1] - 4, 4, 7, (_, v) => (v < t[1] - 2 ? WHITE : steel)); q.poly([[u(-1), t[1] - 3], [u(-6), t[1] - 2], [u(-10), t[1] + 3], [u(-5), t[1] + 1], [u(-1), t[1] + 2]], (_, v) => (v < t[1] - 1 ? WHITE : lit(steel, 0.85)))
    }
    const arm = (q: Pixels, at: Pt[], t: number, wrapped: boolean) => { limb(q, at, 3.8, lit(skin, t), 3.2); if (wrapped) bar(q, [at[1][0] + (at[2][0] - at[1][0]) * 0.2, at[1][1] + (at[2][1] - at[1][1]) * 0.2], [at[1][0] + (at[2][0] - at[1][0]) * 0.75, at[1][1] + (at[2][1] - at[1][1]) * 0.75], 4.4, lit(wrap, t)); q.ellipse(at[2][0], at[2][1], 3, 2.8, lit(skin, t * 1.1)) }
    const chisel = (q: Pixels, x: number, y: number, dir: number) => { bar(q, [x - dir * 4, y + 3], [x + dir * 2, y - 2], 3, wood); bar(q, [x + dir * 2, y - 2], [x + dir * 7, y - 6], 3, steel, 4); q.line(x + dir * 2, y - 3, x + dir * 6, y - 7, WHITE) }
    const pail = (q: Pixels, x: number, y: number) => { q.rect(x + 1, y - 5, 2, 6, wood); q.rect(x + 4, y - 4, 2, 5, steel); q.rect(x + 7, y - 6, 1, 7, lit(steel, 0.7)); q.rect(x + 6, y - 6, 3, 2, steel); q.poly([[x, y], [x + 10, y], [x + 9, y + 9], [x + 1, y + 9]], (u, v) => (u < x + 3 ? WHITE : v === Math.floor(y) || u > x + 7 ? lit(steel, 0.65) : steel)) }
    const ear = (q: Pixels, x: number, y: number, dir: number, t: number, long = 14) => { const w = s * 0.8; q.poly([[x, y - 3], [x + dir * long, y - 7 + w], [x + dir * long * 0.55, y + 2], [x, y + 4]], lit(skin, t)); if (!back) q.poly([[x + dir * 2, y - 1], [x + dir * (long - 4), y - 5 + w], [x + dir * long * 0.5, y + 1], [x + dir * 2, y + 2]], warm) }
    const tarp = (q: Pixels, a: number, b: number) => { const w = b - a; q.poly([[a + 2, Y(29)], [b - 2, Y(29)], [b + 1, 38], [b - 1, 40 + s * 0.6], [b - w * 0.22, 37], [b - w * 0.38, 41 - s * 0.6], [a + w * 0.45, 37.5], [a + w * 0.25, 41 + s * 0.6], [a + w * 0.12, 37], [a - 1, 39]], x => ((x + 60) % 5 < 1 ? shade : x > a + w * 0.7 ? lit(cloth, 0.8) : cloth)); q.rect(a + 2, Y(29), w - 4, 1, wood) }
    if (side) {
      before(p, q => leg(q, cx, cx - s * 5, s < 0 ? 1 : 0, 0.75)); before(p, q => { hammer(q, cx + 17, Y(21) - s, 1); arm(q, [[cx + 2, Y(24)], [cx + 10, Y(27)], [cx + 17, Y(21) - s]], 0.82, false) }); before(p, q => leg(q, cx, cx + s * 5, s > 0 ? 1 : 0, 1))
      // Bent like a hook, the head well out in front.
      before(p, q => { q.poly([[cx - 6, Y(31)], [cx - 7, Y(25)], [cx - 3, Y(20)], [cx + 4, Y(20)], [cx + 6, Y(25)], [cx + 5, Y(31)]], x => (x < cx - 4 ? lit(vest, 1.25) : vest)); tarp(q, cx - 8, cx + 7) }); before(p, q => pail(q, cx - 15, 29 + (s ? 1 : 0)))
      const hx = cx + 6, hy = Y(15)
      before(p, q => {
        q.poly([[hx - 8, hy + 3], [hx - 7, hy - 4], [hx - 2, hy - 10], [hx + 1, hy - 11], [hx + 5, hy - 5], [hx + 6, hy], [hx + 11, hy + 5], [hx + 5, hy + 5], [hx + 6, hy + 8], [hx + 2, hy + 10], [hx - 3, hy + 6]], (x, y) => (y < hy - 5 && x < hx ? lime : x < hx - 5 ? dim : skin)); q.line(hx + 1, hy + 7, hx + 6, hy + 6, INK); q.rect(hx + 3, hy + 7, 1, 1, WHITE)
        q.rect(hx - 7, hy - 2, 8, 2, vest); q.ellipse(hx + 3, hy - 1, 4.4, 4.6, wrap); q.ellipse(hx + 4, hy - 1, 3, 3.3, yolk); q.rect(hx + 5, hy - 2, 2, 2, INK)
      }); before(p, q => ear(q, hx - 4, hy + 1, -1, 1, 15)); before(p, q => { chisel(q, cx + 8 + s * 2, Y(33), 1); arm(q, [[cx - 1, Y(23)], [cx - 1 + s, Y(30)], [cx + 8 + s * 2, Y(33)]], 1, true) }); return
    }
    if (!back) pail(p, cx - 20, 29 + (s ? 1 : 0))
    before(p, q => { leg(q, cx - 4, cx - 6, s > 0 ? 2 : 0, back ? 0.85 : 1); leg(q, cx + 4, cx + 6, s < 0 ? 2 : 0, back ? 1 : 0.85) })
    const armed = (q: Pixels) => { hammer(q, X(20), Y(22) - s * 1.5, e * (1 + s)); arm(q, [[X(6), Y(23)], [X(13), Y(28)], [X(20), Y(22) - s * 1.5]], back ? 1 : 0.9, false) }, other = (q: Pixels) => { chisel(q, X(-7), Y(33) + s * 0.6, e); arm(q, [[X(-6), Y(23)], [X(-13), Y(28)], [X(-7), Y(33) + s * 0.6]], back ? 0.9 : 1, true) }
    if (back) { before(p, other); before(p, armed) }
    before(p, q => { q.poly([[cx - 6, Y(21)], [cx + 6, Y(21)], [cx + 7, Y(31)], [cx - 7, Y(31)]], x => (x < cx - 4 ? lit(vest, 1.25) : x > cx + 3 ? lit(vest, 0.75) : vest)); if (!back) q.poly([[cx - 2, Y(22)], [cx + 3, Y(22)], [cx, Y(27)]], dim); else q.line(cx - 5, Y(22), cx + 4, Y(29), wood, 2); tarp(q, cx - 9, cx + 9) })
    if (back) before(p, q => pail(q, cx + 7, 30 + (s ? 1 : 0))); else { before(p, armed); before(p, other) }
    const hy = Y(15)
    before(p, q => { ear(q, cx - 7, hy + 1, -1, 1); ear(q, cx + 7, hy + 1, 1, 0.85) })
    before(p, q => q.poly([[cx - 8, hy + 1], [cx - 7, hy - 4], [cx - 2, hy - 10], [cx, hy - 12], [cx + 2, hy - 10], [cx + 7, hy - 4], [cx + 8, hy + 1], [cx + 5, hy + 7], [cx, hy + (back ? 8 : 11)], [cx - 5, hy + 7]], (x, y) => (x < cx - 1 && y < hy - 4 ? lime : x > cx + 4 ? dim : skin)))
    if (back) { p.rect(cx - 8, hy - 1, 16, 2, vest); p.rect(cx - 1, hy - 2, 3, 4, wrap); return }
    p.rect(cx - 8, hy - 1, 16, 2, vest); p.line(cx - 3, hy + 7, cx + 3, hy + 7, INK); p.set(cx - 4, hy + 6, INK); p.set(cx + 4, hy + 6, INK); p.rect(cx - 2, hy + 7, 1, 1, WHITE); p.rect(cx + 2, hy + 7, 1, 1, WHITE)
    for (const u of [-1, 1]) { const x = cx + u * 4.5; before(p, q => q.ellipse(x, hy, 4.8, 4.8, ball(wrap, x, hy, 4.8, 4.8))); p.ellipse(x, hy, 3.4, 3.4, yolk); p.rect(x - 1 + (u < 0 ? 1 : 0), hy - 1, 2, 3, INK); p.set(x - 2, hy - 2, WHITE) }
    p.poly([[cx - 1.5, hy + 1], [cx + 1.5, hy + 1], [cx + 2, hy + 5], [cx, hy + 7.5], [cx - 2, hy + 5]], lime)
  } },

  /** A mind too big for its body: three black domes veined with blue light over a pinched little face and a bronze chest, two small hands that want things, and four great legs like a spider's, each a shell, a brass joint and a scythe. */
  memnarch: { w: 100, h: 84, body: 42, glow: 0.07, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', cx = 50, foot = 82, s = legs(step), d = sink(step), b = [0, 1, 0, -1][step % 4]
    const steel = hex('#465070'), dark = hex('#262a40'), pale = hex('#98a6d0'), brass = hex('#d0a040'), bronze = hex('#a8803c'), blue = hex('#3d9cf5'), light = hex('#a8e0ff')
    const gear = (q: Pixels, x: number, y: number, t: number) => { for (let i = 0; i < 8; i++) { const a = (i / 8) * Math.PI * 2 + step * 0.4; q.rect(Math.round(x + Math.cos(a) * 4.4 - 0.5), Math.round(y + Math.sin(a) * 4.4 - 0.5), 2, 2, lit(brass, t * 0.85)) } q.ellipse(x, y, 4.2, 4.2, lit(brass, t)); q.ellipse(x, y, 1.6, 1.6, lit(dark, t)) }
    // From the shoulder out to a brass joint, down a hunched shell, through two rods, to a blade that stands on its point.
    const leg = (q: Pixels, root: Pt, knee: Pt, tip: Pt, dir: number, t: number, k = 1) => {
      const c = lit(steel, t), ax = knee[0] + dir * 7 * k, ay = knee[1] + 21 * k, sx = tip[0] - ax, sy = tip[1] - ay
      limb(q, [root, [(root[0] + knee[0]) / 2, (root[1] + knee[1]) / 2 + 2], knee], 12 * k, (_, y) => (y < (root[1] + knee[1]) / 2 - 2 ? lit(c, 1.25) : y > (root[1] + knee[1]) / 2 + 5 ? lit(c, 0.7) : c), 9 * k); const m: Pt = [root[0] + (knee[0] - root[0]) * 0.5, root[1] + (knee[1] - root[1]) * 0.5 + 2]; bar(q, [m[0] - 1, m[1] - 5 * k], [m[0] + 1, m[1] + 5 * k], 2, lit(brass, t))
      for (const u of [-2, 2]) bar(q, [ax + u - dir * 2, ay - 8 * k], [ax + u, ay + 5 * k], 1.8, lit(brass, t))
      // The blade, widest at the top, bowing outward.
      q.poly([[ax - dir * 4 * k, ay + 2], [ax + dir * 2, ay - 1], [ax + dir * 7 * k, ay + 4], [ax + sx * 0.5 + dir * 6 * k, ay + sy * 0.45], [tip[0] + dir, tip[1]], [tip[0] - dir, tip[1]], [ax + sx * 0.5 - dir * 1, ay + sy * 0.5]], x => { const u = (x - ax - sx * 0.3) * dir; return u > 3 ? lit(c, 1.3) : u < -1 ? lit(c, 0.7) : c }); if (k === 1) q.line(ax - dir * 3, ay + 6, ax + dir * 5, ay + 9, lit(dark, t))
      gear(q, knee[0], knee[1], t)
      q.poly([[knee[0] - dir * 1, knee[1] - 5 * k], [knee[0] + dir * 6 * k, knee[1] - 5 * k], [knee[0] + dir * 12 * k, knee[1] + 3 * k], [knee[0] + dir * 14 * k, knee[1] + 14 * k], [knee[0] + dir * 9 * k, knee[1] + 12 * k], [knee[0] + dir * 8 * k, knee[1] + 17 * k], [knee[0] + dir * 3 * k, knee[1] + 17 * k], [knee[0] + dir * 3 * k, knee[1] + 5 * k]], x => { const u = (x - knee[0]) * dir; return u > 9 * k ? lit(c, 1.35) : u < 4 * k ? lit(c, 0.72) : c }); q.ellipse(knee[0] + dir * 6 * k, knee[1] + 13 * k, 1.6, 1.6, lit(pale, t))
    }
    const hand = (q: Pixels, at: Pt[], dir: number, t: number) => { limb(q, at, 3.2, lit(steel, t * 1.2), 2.4); const [x, y] = at[2]; q.ellipse(at[1][0], at[1][1], 1.8, 1.8, lit(brass, t)); q.ellipse(x, y, 2, 2, lit(pale, t)); for (const [u, v] of [[5, -1], [5, 2], [3, 5], [0, 5]]) q.line(x, y, x + dir * u, y + v + b * 0.5, lit(pale, t)) }
    const lobe = (q: Pixels, x: number, y: number, rx: number, ry: number, t = 1) => { q.ellipse(x, y, rx, ry, ball(lit(steel, t), x, y, rx, ry)); q.ellipse(x - rx * 0.35, y - ry * 0.55, rx * 0.34, ry * 0.16, lit(pale, t * 1.1)) }
    const vein = (q: Pixels, pts: Pt[]) => { for (let i = 0; i + 1 < pts.length; i++) q.line(pts[i][0], pts[i][1], pts[i + 1][0], pts[i + 1][1], blue, 2); pts.forEach(([x, y], i) => { if ((i + step) % 2 === 0) q.rect(x, y, 2, 2, light) }) }
    const step1 = s > 0 ? 3 : 0, step2 = s < 0 ? 3 : 0
    if (side) {
      const y = 40 + d
      leg(p, [cx + 4, y], [cx + 17, y - 9], [cx + 30 - s * 5, foot - step2], 1, 0.66, 0.85); leg(p, [cx - 8, y], [cx - 20, y - 7], [cx - 29 + s * 5, foot - step1], -1, 0.66, 0.85)
      before(p, q => hand(q, [[cx + 6, y + 5], [cx + 11, y + 12], [cx + 18 + s, y + 11]], 1, 0.75))
      before(p, q => { q.ellipse(cx - 4, y + 3, 15, 9.5, ball(steel, cx - 4, y + 3, 15, 9.5)); for (const u of [-13, -7]) q.line(cx + u, y - 4, cx + u - 1, y + 9, dark); bar(q, [cx + 1, y - 5], [cx - 1, y + 12], 2, brass); q.poly([[cx + 4, y - 4], [cx + 10, y - 2], [cx + 11, y + 6], [cx + 5, y + 10]], bronze); q.line(cx + 6, y + 2, cx + 10, y + 1, lit(bronze, 0.6)); q.line(cx + 6, y + 5, cx + 10, y + 4, lit(bronze, 0.6)) })
      before(p, q => leg(q, [cx - 7, y + 3], [cx - 19, y - 5], [cx - 36 - s * 5, foot - step2], -1, 1)); before(p, q => leg(q, [cx + 1, y + 3], [cx + 22, y - 2], [cx + 38 + s * 4, foot - step1], 1, 1)); before(p, q => hand(q, [[cx + 2, y + 8], [cx + 5, y + 15], [cx + 12 - s, y + 16]], 1, 1))
      // The face, under all that and well forward of the rest.
      before(p, q => { q.poly([[cx + 9, y - 13], [cx + 20, y - 13], [cx + 21, y - 8], [cx + 23, y - 5], [cx + 20, y - 4], [cx + 20, y], [cx + 14, y + 1], [cx + 10, y - 5]], steel); q.poly([[cx + 16, y - 6], [cx + 22, y - 6], [cx + 20, y], [cx + 15, y + 1]], bronze); q.rect(cx + 17, y - 2, 4, 1, INK); q.rect(cx + 17, y - 9, 4, 2, light); q.line(cx + 12, y - 9, cx + 15, y - 8, blue, 2) })
      const u = cx + 7, v = 15 + d; p.poly([[u - 10, v + 10], [u + 4, v + 10], [u + 3, v + 21], [u - 7, v + 21]], dark)
      before(p, q => { lobe(q, u + 6, v, 15, 13.5); q.poly([[u - 6, v + 8], [u + 17, v + 8], [u + 12, v + 14], [u, v + 14]], lit(steel, 0.75)) }); before(p, q => lobe(q, u - 7, v + 2, 13, 13.5)); vein(p, [[u + 1, v - 12], [u + 5, v - 5], [u + 5, v + 3], [u + 2, v + 10], [u + 7, v + 12], [u + 14, v + 11]]); vein(p, [[u + 5, v - 3], [u + 12, v - 1], [u + 19, v - 3]]); vein(p, [[u + 2, v + 10], [u - 4, v + 13], [u - 11, v + 12]]); return
    }
    const y = 41 + d
    leg(p, [cx - 8, y + 2], [cx - 17, y - 2], [cx - 21, foot - 2 - step2], -1, 0.64, 0.8); leg(p, [cx + 8, y + 2], [cx + 17, y - 2], [cx + 21, foot - 2 - step1], 1, 0.64, 0.8)
    const fore = () => { before(p, q => leg(q, [cx - 7, y + 3], [cx - 27, y - 10], [cx - 35, foot - step1], -1, back ? 0.9 : 1)); before(p, q => leg(q, [cx + 7, y + 3], [cx + 27, y - 10], [cx + 35, foot - step2], 1, back ? 1 : 0.9)) }
    fore()
    before(p, q => { q.poly([[cx - 10, y - 4], [cx + 10, y - 4], [cx + 9, y + 6], [cx + 4, y + 12], [cx - 4, y + 12], [cx - 9, y + 6]], ball(steel, cx, y + 3, 11, 9)); if (back) { q.rect(cx - 1, y - 3, 3, 14, dark); for (const v of [0, 4, 8]) q.rect(cx - 1, y + v - 1, 3, 2, brass); return } q.poly([[cx - 6, y - 4], [cx + 6, y - 4], [cx + 4, y + 4], [cx, y + 7], [cx - 4, y + 4]], bronze); q.rect(cx, y - 4, 1, 10, lit(bronze, 0.6)); q.line(cx - 5, y, cx + 4, y, lit(bronze, 0.6)); q.rect(cx - 4, y - 3, 3, 1, lit(bronze, 1.4)) })
    if (!back) { before(p, q => { hand(q, [[cx - 8, y + 6], [cx - 11, y + 14], [cx - 15 - b, y + 19]], -1, 1); hand(q, [[cx + 8, y + 6], [cx + 12, y + 13], [cx + 18 + b, y + 15]], 1, 0.9) }) }
    if (!back) before(p, q => { q.poly([[cx - 5, y - 13], [cx + 5, y - 13], [cx + 6, y - 8], [cx + 3, y - 2], [cx - 3, y - 2], [cx - 6, y - 8]], steel); q.rect(cx - 2, y - 6, 4, 4, bronze); q.rect(cx - 2, y - 4, 4, 1, INK); q.rect(cx - 4, y - 8, 3, 2, light); q.rect(cx + 1, y - 8, 3, 2, light); q.rect(cx - 1, y - 9, 2, 3, dark) })
    // Three domes, the middle one foremost.
    if (back) before(p, q => { q.poly([[cx - 7, y - 14], [cx + 7, y - 14], [cx + 5, y - 2], [cx - 5, y - 2]], lit(steel, 0.8)); for (const v of [-9, -6]) q.rect(cx - 5, y + v, 10, 1, brass) })
    const hy = 17 + d
    before(p, q => { lobe(q, cx - 13, hy + 1, 10.5, 13.5); lobe(q, cx + 13, hy + 1, 10.5, 13.5, 0.88); q.poly([[cx - 18, hy + 8], [cx + 18, hy + 8], [cx + 8, hy + 14], [cx + 4, hy + 12], [cx - 4, hy + 12], [cx - 8, hy + 14]], lit(steel, 0.74)) })
    before(p, q => lobe(q, cx, hy - 2, 12, 13)); for (const u of [-1, 1]) { const x = (k: number) => cx + u * k - 1; vein(p, [[x(9), hy - 13], [x(12), hy - 6], [x(11), hy + 2], [x(6), hy + 8], [x(0), hy + 11]]); vein(p, [[x(11), hy + 3], [x(16), hy + 8], [x(20), hy + 9]]); if (!back) vein(p, [[x(2), hy + 12], [x(7), hy + 10], [x(10), hy + 13]]) }
  } },

  /** One stout rat on its hind legs, grinning with far too many teeth: quills of steel down its back, a tail like a chain, claws like table knives; and the rest of them, green as marsh light, showing and going about it. */
  chitteringRats: { w: 74, h: 50, body: 36, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', cx = side ? 32 : 37, foot = 48, s = legs(step), d = sink(step), bite = step % 2
    const coat = hex('#9a6234'), dark = hex('#5c3820'), pale = hex('#c98f52'), steel = hex('#c3cad8'), dim = hex('#7d869a')
    // Skin in folds that run round the neck like the rings of an onion.
    const hide = (x0: number, y0: number, rx: number, ry: number, u: number, v: number): Fill => { const f = ball(coat, x0, y0, rx, ry) as (x: number, y: number) => RGB; return (x, y) => (Math.hypot(x - u, y - v) % 4.5 < 1 ? lit(dark, 1.15) : f(x, y)) }
    const quill = (q: Pixels, x: number, y: number, u: number, v: number) => { q.poly([[x - v * 0.25, y + u * 0.25], [x + u, y + v], [x + v * 0.25, y - u * 0.25]], steel); q.line(x, y, x + u * 0.8, y + v * 0.8, WHITE) }
    const paw = (q: Pixels, x: number, lift: number, t: number) => { const f = foot - lift; if (side) { q.rect(x - 3, f - 6, 5, 4, lit(pale, t)); q.rect(x - 3, f - 2, 6, 2, lit(steel, t)); q.line(x + 1, f - 5, x + 8, f - 6, lit(steel, t)); q.line(x + 1, f - 4, x + 9, f - 4, lit(WHITE, t)); q.line(x + 2, f - 2, x + 10, f - 2, lit(steel, t)); q.line(x + 2, f - 1, x + 8, f - 1, lit(WHITE, t)); q.line(x - 3, f - 1, x - 6, f - 1, lit(steel, t)) } else { q.rect(x - 2, f - 6, 5, 4, lit(pale, t)); for (const u of [-5, -2, 1, 4]) { q.line(x + u * 0.4, f - 3, x + u, f - 1, lit(steel, t), 2); q.rect(x + u, f - 1, 1, 1, WHITE) } } }
    const tail = (q: Pixels, at: Pt[]) => { limb(q, at, 5, dim, 2); for (let i = 0; i + 1 < at.length; i++) for (let k = 0; k < 3; k++) { const t = k / 3, x = at[i][0] + (at[i + 1][0] - at[i][0]) * t, y = at[i][1] + (at[i + 1][1] - at[i][1]) * t, w = 2.5 - (i + t) * (1.4 / at.length); q.line(x, y - w, x, y + w, k % 2 ? steel : WHITE) } }
    const claws = (q: Pixels, x: number, y: number, dir: number, long: number, t: number) => { q.ellipse(x, y, 3, 2.8, lit(coat, t)); for (const [u, v] of side ? [[1, -0.35], [1, 0.05], [0.9, 0.42], [0.65, 0.75]] : [[0.75, 0.55], [0.45, 0.85], [0.1, 1], [-0.25, 0.9]]) { const a = x + dir * u * 2, b = y + v * 2; q.line(a, b, x + dir * u * long, y + v * long, lit(steel, t), 2); q.line(a, b, x + dir * u * long, y + v * long, lit(WHITE, t)) } }
    const ear = (q: Pixels, x: number, y: number, dir: number, t: number) => { q.poly([[x - 3, y + 2], [x + dir * 4, y - 8], [x + 3, y + 2]], lit(coat, t)); q.poly([[x - 1, y + 1], [x + dir * 3, y - 5], [x + 2, y + 1]], dark) }
    if (side) {
      tail(p, [[cx - 11, 38 + d], [cx - 18, 38 + d + s], [cx - 24, 36 - s], [cx - 29, 37 + s * 2]])
      before(p, q => { bar(q, [cx + 2, 36], [cx + 1 - s * 4, 44], 6, lit(coat, 0.7)); paw(q, cx + 2 - s * 4, s < 0 ? 2 : 0, 0.75) }); before(p, q => { limb(q, [[cx + 9, 25 + d], [cx + 12, 31 + d], [cx + 17, 29 + d - s]], 4.5, lit(coat, 0.72)); claws(q, cx + 18, 29 + d - s, 1, 12, 0.8) })
      for (let i = 0; i < 9; i++) { const a = 2.7 + i * 0.27; quill(p, cx - 1 + Math.cos(a) * 12.5, 30 + d + Math.sin(a) * 13, Math.cos(a + 0.1) * 6 - 2, Math.sin(a) * 4 - 2) }
      before(p, q => { q.ellipse(cx - 1, 30 + d, 13.5, 13, hide(cx - 1, 30 + d, 13.5, 13, cx + 15, 12 + d)); q.ellipse(cx + 7, 31 + d, 5, 7, (x, y) => ((x + y) % 6 < 1 ? coat : pale)) })
      before(p, q => { bar(q, [cx - 5, 37], [cx - 4 + s * 4, 44], 7.5, lit(coat, 0.95)); paw(q, cx - 3 + s * 4, s > 0 ? 2 : 0, 1) })
      const hx = cx + 11, hy = 15 + d
      before(p, q => ear(q, hx + 2, hy - 6, 1, 0.8))
      before(p, q => {
        q.poly([[hx - 9, hy + 6], [hx - 8, hy - 3], [hx - 2, hy - 7], [hx + 5, hy - 6], [hx + 13, hy - 1], [hx + 16, hy + 2], [hx + 14, hy + 5], [hx + 4, hy + 6], [hx + 3, hy + 9 + bite], [hx + 11, hy + 9 + bite], [hx + 9, hy + 12 + bite], [hx - 2, hy + 12 + bite]], (x, y) => (y > hy + 8 || x < hx - 6 ? lit(coat, 0.8) : coat))
        q.poly([[hx + 2, hy + 4], [hx + 14, hy + 4], [hx + 11, hy + 9 + bite], [hx + 2, hy + 10 + bite]], hex('#3a1418')); for (let i = 0; i < 6; i++) { q.poly([[hx + 1.5 + i * 2.1, hy + 4], [hx + 3.6 + i * 2.1, hy + 4], [hx + 2.6 + i * 2.1, hy + 7]], WHITE); if (i < 5) q.rect(hx + 2 + i * 2, hy + 8 + bite, 1, 2, WHITE) }
        q.line(hx + 1, hy - 6, hx + 13, hy - 1, WHITE, 2); q.rect(hx + 14, hy, 3, 3, dark); q.poly([[hx + 3, hy - 3], [hx + 8, hy - 1], [hx + 5, hy + 1], [hx + 2, hy]], INK); q.rect(hx + 5, hy - 1, 1, 1, WHITE)
      });
      for (let i = 0; i < 4; i++) quill(p, hx - 1 - i * 3, hy - 6 + i * 1.6, -4, -5); before(p, q => ear(q, hx - 4, hy - 4, -1, 1)); before(p, q => { limb(q, [[cx + 4, 26 + d], [cx + 6, 34 + d], [cx + 12, 34 + d + s]], 5.5, coat, 4.5); claws(q, cx + 13, 34 + d + s, 1, 15, 1) }); return
    }
    const hy = 17 + d
    if (!back) tail(p, [[cx - 8, 40], [cx - 15, 42 + d], [cx - 22, 39 + s], [cx - 27, 33 + s * 2], [cx - 26, 27 + s * 2]])
    for (let i = 0; i < 9; i++) { const a = Math.PI * (1.02 + i * 0.12); quill(p, cx + Math.cos(a) * 12, 30 + d + Math.sin(a) * 12, Math.cos(a) * 7, Math.sin(a) * 6) }
    before(p, q => { q.rect(cx - 8, 38, 6, 6, coat); q.rect(cx + 2, 38, 6, 6, lit(coat, 0.8)); paw(q, cx - 6, s > 0 ? 2 : 0, 1); paw(q, cx + 6, s < 0 ? 2 : 0, 0.88) })
    if (back) before(p, q => { claws(q, cx - 14, 32 + d + s, -1, 11, 0.9); claws(q, cx + 14, 32 + d - s, 1, 11, 0.9) })
    before(p, q => { q.ellipse(cx, 31 + d, 13.5, 12.5, hide(cx, 31 + d, 13.5, 12.5, cx, 8 + d)); if (!back) q.ellipse(cx, 32 + d, 7, 8, (x, y) => ((y * 2 + Math.round(Math.abs(x - cx) * 0.6)) % 8 < 1 ? coat : pale)) })
    if (!back) before(p, q => { limb(q, [[cx - 9, 26 + d], [cx - 15, 31 + d], [cx - 9, 32 + d + s]], 5, coat, 4.5); claws(q, cx - 9, 32 + d + s, 1, 9.5, 1); limb(q, [[cx + 9, 26 + d], [cx + 15, 31 + d], [cx + 9, 32 + d - s]], 5, lit(coat, 0.85), 4.5); claws(q, cx + 9, 32 + d - s, -1, 9.5, 0.92) })
    before(p, q => { ear(q, cx - 8, hy - 4, -1, 1); ear(q, cx + 8, hy - 4, 1, 0.85) })
    before(p, q => { q.ellipse(cx, hy, 11, 8, ball(coat, cx, hy, 11, 8)); if (!back) q.poly([[cx - 11, hy + 1], [cx + 11, hy + 1], [cx + 9, hy + 8 + bite], [cx + 4, hy + 10 + bite], [cx - 4, hy + 10 + bite], [cx - 9, hy + 8 + bite]], lit(coat, 0.85)) })
    if (back) {
      for (let i = 0; i < 8; i++) for (const u of [-1, 1]) quill(p, cx + u, hy - 4 + i * 4, u * 4, -4); before(p, q => tail(q, [[cx, 40], [cx + 3 + s, 44], [cx + 12, 44 + s], [cx + 20, 40 + s], [cx + 26, 33 + s * 2], [cx + 25, 27 + s * 2]])); return
    }
    p.poly([[cx - 10, hy + 1], [cx, hy + 3], [cx + 10, hy + 1], [cx + 8, hy + 7 + bite], [cx, hy + 9 + bite], [cx - 8, hy + 7 + bite]], hex('#3a1418'))
    for (let i = -4; i <= 4; i++) { p.poly([[cx + i * 2 - 1.2, hy + 2], [cx + i * 2 + 1, hy + 2], [cx + i * 2, hy + 5]], WHITE); if (Math.abs(i) < 4) p.rect(cx + i * 2, hy + 6 + bite, 1, 2, WHITE) }
    p.ellipse(cx, hy, 4, 3, pale); p.rect(cx - 1, hy - 8, 2, 7, WHITE); p.rect(cx - 2, hy - 1, 4, 2, dark); for (const u of [-1, 1]) { const x = cx + u * 6; p.poly([[x - 3, hy - (u < 0 ? 5 : 2)], [x + 3, hy - (u < 0 ? 2 : 5)], [x + 1, hy], [x - 1, hy]], INK); p.rect(x - 0.5, hy - 2, 1, 1, WHITE) }
  }, spark(p, view, step) {
    const green = hex('#9be04a'), mist = hex('#d6ff9a'), deep = hex('#5c9a34'), e = view === 'back' ? -1 : 1, d = sink(step), b = [0, 1, 2, 1][step % 4]
    // Whiskers, which an outline would only thicken.
    if (view === 'side') for (const [u, v] of [[7, -3], [8, 0], [7, 3]]) p.line(56, 18 + d, 56 + u, 18 + d + v + d, INK)
    else if (view === 'front') for (const u of [-1, 1]) for (const v of [-2, 1, 4]) p.line(37 + u * 9, 18 + d, 37 + u * 16, 18 + d + v, INK)
    // One of the others: a rat's grinning head, and under it a wisp that isn't all there.
    const FACE = ['.gg..g......', '.gdg.gg.....', '.gmmmmgg....', 'gmmkkmmmmg..', 'ggmmkmmmmmgk', '.ggggggggg..', '..gdwdwdwd..', '...gggggg...']
    const ghost = (x: number, y: number, dir: number, seed: number) => {
      const put = (u: number, v: number, c: RGB) => { const a = Math.floor(x + dir * (u - 5.5)); if (!p.solid(a, y + v)) p.set(a, y + v, c) }
      FACE.forEach((row, v) => [...row].forEach((c, u) => { if (c !== '.') put(u, v, c === 'g' ? green : c === 'm' ? mist : c === 'd' ? deep : c === 'w' ? WHITE : INK) }))
      for (let v = 0; v < 9; v++) { const w = 5 - v * 0.5, m = 4.5 + Math.sin(v * 0.8 + step * 1.57 + seed) * 1.3 - v * 0.15; for (let u = Math.round(m - w / 2); u < m + w / 2; u++) if (v < 3 || (u + v + seed) % 2 || v === 8) put(u, 8 + v, v < 4 ? green : deep) }
    }
    if (view === 'side') { ghost(9, 7 + b, 1, 0); ghost(66, 3 - b, -1, 2) } else { ghost(37 - e * 27, 5 + b, e, 0); ghost(37 + e * 28, 16 - b, -e, 2) }
  } },
} satisfies Record<string, Beast>
