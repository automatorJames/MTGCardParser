import { type Fill, hex, lit, Pixels, type RGB } from '../pixels.ts'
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
/** A lock of hair, a stalk or a bow along a curve, from one thickness to another; `f` may band it along its length. */
const rope = (p: Pixels, at: Pt[], wide: number, end: number, f: RGB | ((t: number) => RGB)) => { const c = curve(at); c.forEach(([x, y], i) => { const t = i / (c.length - 1), r = Math.max(0.6, (wide + (end - wide) * t) / 2); p.ellipse(x, y, r, r, typeof f === 'function' ? f(t) : f) }) }
/** Three tones on something round, lit from above and the left, in the colors given. */
const round = (x: number, y: number, rx: number, ry: number, hi: RGB, f: RGB, lo: RGB) => (u: number, v: number): RGB => { const k = ((u - x) / rx) * 0.5 + ((v - y) / ry) * 0.8; return k < -0.4 ? hi : k > 0.42 ? lo : f }

interface Face { skin: RGB; hi: RGB; lo: RGB; eye: RGB; brow: RGB; lip: RGB }
/** A bare head, without its hair: `dir` is which way a profile looks. */
const face = (q: Pixels, x: number, y: number, view: string, c: Face, dir = 1) => {
  if (view === 'back') { q.ellipse(x, y, 8.5, 10, round(x, y, 9, 11, c.hi, c.skin, c.lo)); return }
  if (view === 'side') {
    const R = (u: number, v: number, w: number, h: number, f: RGB) => q.rect(dir > 0 ? x + u : x - u - w, y + v, w, h, f)
    q.ellipse(x, y - 1, 8.5, 9, round(x - dir * 2, y - 2, 11, 12, c.hi, c.skin, c.lo)); q.poly([[x - dir * 2, y + 2], [x + dir * 8, y + 2], [x + dir * 7, y + 9], [x + dir * 2, y + 10]], c.skin); q.poly([[x + dir * 7, y - 2], [x + dir * 11, y + 3], [x + dir * 7, y + 4]], c.hi)
    R(3, -1, 4, 2, WHITE); R(5, -1, 2, 2, c.eye); R(2, -3, 6, 1, c.brow); R(4, 6, 4, 1, c.lip); R(-1, 5, 3, 3, c.lo); return
  }
  q.ellipse(x, y - 1, 8.5, 9, round(x, y - 1, 10, 13, c.hi, c.skin, c.lo)); q.poly([[x - 7.5, y + 2], [x + 7.5, y + 2], [x + 3, y + 10], [x - 3, y + 10]], (u, v) => (u > x + 4 || v > y + 8 ? c.lo : c.skin))
  for (const u of [-1, 1]) { const m = u < 0 ? x - 6 : x + 2; q.rect(m, y - 1, 4, 2, WHITE); q.rect(m + 1, y - 1, 2, 2, c.eye); q.rect(m, y - 2, 4, 1, c.lo); q.line(x + u * 6 - (u > 0 ? 1 : 0), y - 4, x + u * 2 - (u > 0 ? 1 : 0), y - 3, c.brow) }
  q.rect(x - 1, y, 1, 4, c.hi); q.rect(x - 1, y + 4, 3, 1, c.lo); q.rect(x - 2, y + 7, 5, 1, c.lip)
}

/** Innistrad: Crimson Vow. */
export const CRIMSONVOW = {
  /** A slug as big as a barn: a hump of violet knobs, a spotted golden belly reared up between two pink flaps, a round mouth all teeth, and a crown of long horns with red tips. Its young come with it. */
  toxrillTheCorrosive: { w: 116, h: 94, body: 38, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', s = legs(step), d = sink(step), a = (step * Math.PI) / 2, e = back ? -1 : 1, cx = 58, foot = 92, X = (u: number) => cx + e * u
    const hide = hex('#6a66a0'), pale = hex('#a5a6d8'), deep = hex('#3a3566'), gold = hex('#c99a52'), sun = hex('#e6c47c'), spot = hex('#84592f'), pink = hex('#c07a94'), rose = hex('#e5a5b4'), plum = hex('#7c4463'), horn = hex('#54466e'), tip = hex('#f0604f'), gum = hex('#b23a4c'), pit = hex('#240d1c'), tooth = hex('#f4ead0')
    const knobs = (x: number, y: number, rx: number, ry: number): Fill => (u, v) => {
      // Pebbles: each pixel belongs to the nearest of a loose net of centers, and is a seam where two are as near.
      const r0 = Math.round(v / 7); let n = 99, m = 99, du = 0, dv = 0
      for (let r = r0 - 1; r <= r0 + 1; r++) { const c0 = Math.round(u / 9.5); for (let c = c0 - 1; c <= c0 + 1; c++) { const X0 = (c + (r & 1) * 0.5) * 9.5 + Math.sin(r * 5.3 + c * 3.1) * 1.3, Y0 = r * 7 + Math.sin(r * 2.7 + c * 4.9) * 1.1, l = Math.hypot((u - X0) * 0.78, v - Y0); if (l < n) { m = n; n = l; du = u - X0; dv = v - Y0 } else if (l < m) m = l } }
      const k = ((u - x) / rx) * 0.5 + ((v - y) / ry) * 0.8, t = k < -0.35 ? 1.12 : k > 0.45 ? 0.74 : 0.95
      return m - n < 1.1 ? deep : du * 0.6 + dv < -1.6 ? lit(pale, t) : du * 0.5 + dv > 2 ? lit(hide, t * 0.78) : lit(hide, t)
    }
    const stalk = (q: Pixels, at: Pt[], wide: number, end = 3) => { rope(q, at, wide, end, t => (t > 0.86 ? tip : t > 0.78 ? plum : t < 0.35 ? hide : horn)); const c = curve(at), m = Math.floor(c.length * 0.75); for (let i = 2; i < m; i++) q.set(c[i][0] - wide * 0.2, c[i][1] - wide * 0.22, pale); const [x, y] = at[at.length - 1]; q.rect(x - 1, y - 1, 1, 1, rose) }
    const maw = (q: Pixels, x: number, y: number, rx: number, ry: number) => {
      q.ellipse(x, y, rx + 2, ry + 2, gum); q.ellipse(x, y, rx, ry, pit); q.ellipse(x + 1, y + ry * 0.3, rx * 0.45, ry * 0.4, hex('#5c1a30'))
      const n = 11; for (let i = 0; i < n; i++) { const t = (i / n) * Math.PI * 2 + 0.2, c = Math.cos(t), v = Math.sin(t); q.poly([[x + c * rx - v * 2.1, y + v * ry + c * 2.1], [x + c * rx + v * 2.1, y + v * ry - c * 2.1], [x + c * rx * 0.45, y + v * ry * 0.45]], tooth) }
    }
    const belly = (x: (v: number) => number, half: (v: number) => number): Fill => (u, v) => { const k = (u + 0.5 - x(v)) / half(v); return Math.abs(k) > 0.92 ? spot : (u * 5 + v * 9 + Math.floor(v / 3) * 4) % 17 < 4 ? spot : k < -0.25 ? sun : k > 0.6 ? lit(gold, 0.78) : gold }
    // The edge of its foot, which is what it goes on: a frill that ripples along.
    const frill = (q: Pixels, l: number, r: number, y: number) => { for (let x = l; x <= r; x++) { const k = Math.sin(x * 0.36 - a), t = Math.min(1, (x - l) / 8, (r - x) / 8), top = y + 3 + (1 - t) * 4 + k * 1.3; q.rect(x, top, 1, foot - top - (k > 0.6 ? 2 : 0), k > 0.55 ? rose : k < -0.75 ? plum : pink) } }
    const young = (x: number, y: number, dir: number, i: number) => before(p, q => {
      const b = Math.sin(a + i * 2) > 0.5 ? 1 : 0; q.poly([[x - dir * 13, y], [x - dir * 9, y - 6 + b], [x - dir * 2, y - 8 + b], [x + dir * 7, y - 8], [x + dir * 8, y]], round(x - dir * 2, y - 4, 11, 6, pale, hide, deep)); q.rect(Math.min(x - dir * 12, x + dir * 7), y - 1, 19, 1, pink)
      q.ellipse(x + dir * 4, y - 9 + b, 5.5, 5, round(x + dir * 4, y - 9, 6, 6, pale, hide, deep)); for (const [u, v] of [[-2, -19], [2, -21], [7, -18]]) rope(q, [[x + dir * (3 + u * 0.3), y - 12 + b], [x + dir * (4 + u), y + v + b + (u === 2 ? 1 - b : 0)]], 2.4, 1.8, t => (t > 0.7 ? tip : horn))
      if (back) return; const m = x + dir * 5; q.ellipse(m, y - 7 + b, 3.4, 2.8, pit); for (const u of [-2, 0, 2]) { q.rect(m + u, y - 10 + b, 1, 2, tooth); q.rect(m + u - 1, y - 5 + b, 1, 1, tooth) }
    })
    if (side) {
      before(p, q => { q.poly([[5, foot - 4], [10, 78], [22, 60], [40, 48 + d], [62, 52 + d], [84, 70], [96, 80], [98, foot - 3], [60, foot - 2]], round(50, 66, 48, 24, pale, hide, deep)); frill(q, 3, 100, 82) })
      before(p, q => q.poly(curve([[10, 80], [18, 58], [36, 43 + d], [56, 46 + d], [70, 62], [72, 80]] as Pt[]), knobs(42, 62, 32, 20)))
      // The neck, with the belly turned the way it goes.
      before(p, q => q.poly(curve([[66, 86], [66, 66], [68, 48 + d], [68, 30 + d], [88, 30 + d], [92, 46 + d], [98, 64], [99, 84]] as Pt[]), round(78, 56, 22, 34, pale, hide, deep)))
      const mid = (v: number) => 89 + (v - 36) * 0.14; p.poly([[85, 38 + d], [90, 40 + d], [92, 46 + d], [98, 64], [99, 84], [87, 84], [85, 62]], belly(mid, () => 7)); for (const v of [46, 54, 62, 70, 78]) p.line(86 + (v - 46) * 0.05, v + d, 90 + (v - 46) * 0.2, v + 1 + d, spot)
      before(p, q => { q.poly(curve([[76, 40 + d], [85, 46 + d], [88 + s, 60], [86 + s, 76], [78 - s, 80], [71 - s, 66], [73, 52]] as Pt[]), (u, v) => (u > 83 + (v - 50) * 0.08 ? rose : (u + v) % 9 < 2 ? plum : pink)) })
      for (const [x, y, x1, y1] of [[86, 18, 97, 9], [82, 14, 88, 4]]) stalk(p, [[x, y + d], [(x + x1) / 2 + 2, (y + y1) / 2 + d + 2], [x1 + s, y1 + d]], 5)
      before(p, q => { q.poly(curve([[66, 36 + d], [63, 24 + d], [70, 14 + d], [84, 12 + d], [97, 18 + d], [100, 25 + d], [97, 38 + d], [86, 42 + d], [74, 42 + d]] as Pt[]), round(80, 26 + d, 20, 17, pale, hide, deep)); for (const [x, y] of [[72, 24], [77, 20], [75, 30], [83, 18], [79, 27], [71, 33]]) { q.rect(x, y + d, 3, 2, deep); q.rect(x, y - 1 + d, 2, 1, pale) } })
      before(p, q => maw(q, 95, 29 + d, 5.6, 9.5)); before(p, q => { stalk(q, [[72, 19 + d], [62, 14 + d], [50 - s, 5 + d + s]], 7); stalk(q, [[77, 15 + d], [74, 9 + d], [70 + s, 3 + d]], 6) }); before(p, q => { stalk(q, [[72, 36 + d], [66, 40 + d], [62, 37 + d + s]], 3.4, 2.4); stalk(q, [[69, 29 + d], [62, 29 + d], [57, 25 + d - s]], 3.6, 2.4) })
      young(36, foot, 1, 0); young(68, foot, 1, 1); return
    }
    const hump = () => { before(p, q => q.poly(curve([[X(-52), foot - 4], [X(-50), 62], [X(-36), 41 + d], [X(-14), 36 + d], [X(8), 46 + d], [X(18), 66], [X(20), foot - 4]] as Pt[]), knobs(X(-18), 62, 36, 26))) }
    const neck = () => {
      for (const u of [-1, 1]) before(p, q => q.poly(curve([[X(14 + u * 9), 38 + d], [X(14 + u * 20), 50 + d], [X(14 + u * (24 + s * u)), 66], [X(14 + u * (22 - s * u)), 82], [X(14 + u * 10), 84]] as Pt[]), (x, y) => { const k = Math.abs(x - X(14)); return k > 20 ? rose : (x + y * 2) % 11 < 3 ? plum : pink }))
      before(p, q => q.poly([[X(2), 30 + d], [X(26), 30 + d], [X(28), 46 + d], [X(32), 64], [X(35), 84], [X(39), foot - 1], [X(-10), foot - 1], [X(-6), 84], [X(-3), 64], [X(1), 46 + d]], back ? knobs(X(14), 56, 18, 30) : round(X(14), 56, 18, 34, pale, hide, deep)))
      if (!back) { const half = (v: number) => 8.5 + Math.max(0, v - 40) * 0.1; p.poly([[X(6), 40 + d], [X(22), 40 + d], [X(26), 64], [X(27), foot - 4], [X(1), foot - 4], [X(2), 64]], belly(() => X(14), half)); for (let v = 50; v < 88; v += 8) p.line(X(14) - half(v) + 2, v + d, X(14) + half(v) - 2, v + d, spot) }
    }
    const crown = () => {
      const r = s * 1.2
      before(p, q => { stalk(q, [[X(4), 17 + d], [X(-10), 15 + d], [X(-28), 5 + d + r]], 7); stalk(q, [[X(10), 14 + d], [X(5), 9 + d], [X(-4) + s, 3 + d]], 6); stalk(q, [[X(17), 14 + d], [X(20), 9 + d], [X(20) - s, 3 + d]], 6.4); stalk(q, [[X(24), 18 + d], [X(36), 16 + d], [X(52), 8 + d - r]], 7.5) })
      before(p, q => { stalk(q, [[X(2), 23 + d], [X(-7), 24 + d], [X(-15), 20 + d - r]], 4, 2.6); stalk(q, [[X(2), 30 + d], [X(-6), 33 + d], [X(-12), 31 + d + r]], 3.6, 2.4); stalk(q, [[X(27), 26 + d], [X(37), 27 + d], [X(43), 21 + d + r]], 4, 2.6); stalk(q, [[X(26), 31 + d], [X(35), 35 + d], [X(38), 40 + d - r]], 3.6, 2.4) })
      before(p, q => { q.poly(curve([[X(0), 32 + d], [X(-1), 22 + d], [X(7), 13 + d], [X(21), 13 + d], [X(29), 21 + d], [X(28), 33 + d], [X(20), 41 + d], [X(7), 41 + d]] as Pt[]), back ? knobs(X(14), 26 + d, 16, 15) : round(X(14), 25 + d, 17, 16, pale, hide, deep)); if (!back) for (const [u, v] of [[6, 16], [11, 14], [17, 15], [22, 18], [3, 20]]) { q.rect(X(u), v + d, 3, 2, deep); q.rect(X(u), v - 1 + d, 2, 1, pale) } })
      if (!back) before(p, q => maw(q, X(12), 30 + d, 10.5, 9 + d))
    }
    if (back) { neck(); crown(); hump(); before(p, q => frill(q, X(40), X(-54), 83)); young(X(40), foot, -1, 1); return }
    hump(); before(p, q => frill(q, X(-54), X(40), 84)); neck(); before(p, q => frill(q, X(-13), X(40), 83)); crown(); young(X(-28), foot, 1, 0); young(X(41), foot - 1, -1, 1)
  } },

  /** A tower of cracked pale shell that stands up out of its own piece of sea, with lobsters' claws on every side of it and a thorny little head on top, and the two halves of a ship at its feet. */
  hullbreakerHorror: { w: 138, h: 116, body: 37, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', s = legs(step), d = sink(step), a = (step * Math.PI) / 2, e = back ? -1 : 1, cx = 69, foot = 114, X = (u: number) => cx + e * u
    const blue = hex('#4f6ba6'), pale = hex('#93b4e0'), deep = hex('#2b3560'), red = hex('#b0443f'), coral = hex('#ea8f72'), wine = hex('#67242f'), shell = hex('#c9b09a'), cream = hex('#efdcc2'), dun = hex('#8d7474'), crack = hex('#54414d'), sea = hex('#2f7f95'), foam = hex('#dff5f6'), wave = hex('#79c3d0'), plank = hex('#7c4f38'), tar = hex('#452a28'), flag = hex('#c8423c')
    // A claw: a palm, the great finger and the small one, which opens and shuts; saw-toothed within and knobbed without.
    const claw = (q: Pixels, x: number, y: number, deg: number, k: number, flip: number, open: number, hot = false) => {
      const t = (deg * Math.PI) / 180, ux = Math.cos(t), uy = Math.sin(t), P = (l: number, v: number, turn = 0): Pt => { const c = Math.cos(turn), z = Math.sin(turn), m = l - 9, L = 9 + m * c - v * z, V = (m * z + v * c) * flip; return [x + (ux * L - uy * V) * k, y + (uy * L + ux * V) * k] }
      const f = hot ? red : blue, hi = hot ? coral : pale, lo = hot ? wine : deep, o = 0.12 + open * 0.3
      q.poly(curve([P(9, 2, o), P(13, 9, o), P(20, 10, o), P(27, 4, o), P(21, 5, o), P(15, 3, o)], 6), (u, v) => (hot ? lo : (v * ux - u * uy - (y * ux - x * uy)) * flip > 7 * k ? red : wine))
      const A = curve([P(-1, -3), P(4, -9), P(12, -11), P(21, -9), P(30, 0), P(22, -2), P(15, -1), P(13, 4), P(8, 8), P(1, 5)], 8), c = P(9, -3)
      q.poly(A, round(c[0], c[1], 13 * k, 11 * k, hi, f, lo)); for (const l of [14, 18, 22]) { const [m, n] = P(l, -1.5); q.rect(m, n, 2, 2, hot ? cream : coral) } for (const [l, v] of [[4, -9.5], [9, -11.5], [15, -11.5], [21, -9.5]]) { const [m, n] = P(l, v); q.ellipse(m, n, 1.5 * k, 1.5 * k, hi) } for (const [l, v] of [[5, -2], [9, 2], [10, -6]]) { const [m, n] = P(l, v); q.rect(m, n, 2, 1, lo) }
    }
    const arm = (at: Pt[], deg: number, k: number, flip: number, i: number, hot = false) => {
      const b = Math.sin(a + i * 1.7) * 1.6, j = at.map(([u, v], n) => [side ? cx + u : X(u), v + d + (b * n) / (at.length - 1)] as Pt), z = j[j.length - 1], turn = back ? 180 - deg : deg
      before(p, q => { limb(q, j, 8.5 * k, round(z[0], z[1], 14, 12, pale, blue, deep), 6.5 * k); j.slice(1).forEach(([x, y]) => q.ellipse(x, y, 2 * k, 2 * k, pale)) }); before(p, q => claw(q, z[0], z[1], turn + b * 2, k, back ? -flip : flip, (Math.sin(a + i * 2.1) + 1) / 2, hot))
    }
    const plates = (mid: (v: number) => number, half: (v: number) => number): Fill => (x, y) => {
      const k = (x + 0.5 - mid(y)) / half(y), v = y + k * k * 5 + Math.sin(x * 0.9) * 1.2, r = Math.floor(v / 9), n = ((v % 9) + 9) % 9, m = (((k * 3 + (r % 2 ? 0.5 : 0) + Math.sin(r * 4.1 + n * 0.25) * 0.18) % 1) + 1) % 1
      return n < 1.1 || m < 0.1 ? crack : n < 2.6 && k < 0.5 ? cream : k > 0.55 ? dun : shell
    }
    const rings = (mid: (v: number) => number, half: (v: number) => number): Fill => (x, y) => { const k = (x + 0.5 - mid(y)) / half(y), n = (((y + k * k * 4) % 10) + 10) % 10; return n < 1.4 ? deep : n < 3.4 && k < 0.45 ? pale : k > 0.5 ? lit(blue, 0.72) : blue }
    // Half a ship, standing on its broken end, with the mast and a rag of sail still on it.
    const wreck = (x: number, dir: number, i: number) => { const r = Math.sin(a + i) * 1.3, c = Math.cos(0.5 + r * 0.05), z = Math.sin(0.5 + r * 0.05), P = (u: number, v: number): Pt => [x + dir * (u * c - v * z), 102 + r * 0.6 + u * z + v * c]; before(p, q => {
      bar(q, P(0, 0), P(1, -23), 2.4, tar); q.poly([P(1, -21), P(-11, -19 + r), P(-7, -15), P(-11, -11 + r), P(1, -10)], flag); bar(q, P(-3, -21), P(5, -21), 1.8, tar)
      q.poly([P(-15, -8), P(-9, -3), P(6, -4), P(9, -7), P(8, -1), P(12, 1), P(8, 4), P(10, 9), P(-7, 8), P(-13, 2)], (u, v) => { const k = (u - x) * dir * -z + (v - 102 - r * 0.6) * c; return Math.floor(k + 40) % 4 === 0 ? tar : plank }); for (const u of [-7, -2, 3]) { const [m, n] = P(u, 2); q.rect(m - 1, n - 1, 2, 2, INK) } }) }
    const surf = (front: boolean) => { for (let x = 8; x < 130; x++) { const t = Math.abs(x - cx) / 61, k = Math.sin(x * 0.42 + a) + Math.sin(x * 0.9 - a) * 0.6, near = Math.max(0, 1 - Math.abs(Math.abs(x - cx) - (side ? 16 : 20)) / 13), top = (front ? 103 : 97) + t * t * 5 - k * 1.3 - near * (front ? 7 : 10) * (0.7 + 0.3 * Math.sin(x * 1.9 + a)); for (let y = Math.floor(top); y < foot - t * t * 4; y++) p.set(x, y, y < top + 2 + near * 3 ? foam : (x * 3 + y * 7 + step * 5) % 13 < 2 ? wave : y < top + 5 ? wave : sea) } }
    const head = (x: number, y: number) => {
      // Thorns all round it, feelers for a beard, and two small mean eyes.
      before(p, q => { for (let i = 0; i < 9; i++) { const t = Math.PI * (1.02 + i * 0.12), l = i % 2 ? 22 : 18; q.poly([[x + Math.cos(t - 0.24) * 11, y + Math.sin(t - 0.24) * 8.5], [x + Math.cos(t + 0.24) * 11, y + Math.sin(t + 0.24) * 8.5], [x + Math.cos(t) * l, y + Math.sin(t) * l * 0.86]], i % 2 ? pale : blue) } q.ellipse(x, y, 13, 10, round(x, y, 13, 11, pale, blue, deep)) }); if (back) { for (const [u, v] of [[-6, -3], [0, -6], [5, -2], [-2, 1], [7, 3], [-8, 4]]) { p.rect(x + u, y + v, 3, 2, deep); p.rect(x + u, y + v - 1, 2, 1, pale) } return }
      const m = side ? x + 6 : x; before(p, q => { q.ellipse(m, y + 4, 6, 4.6, red); q.ellipse(m, y + 4, 4, 3, wine); for (const u of [-3, 0, 3]) { q.rect(m + u - 0.5, y + 1, 1, 2, cream); q.rect(m + u - 0.5, y + 6, 1, 2, cream) } })
      for (const [u, l] of side ? [[-3, 9], [1, 12], [5, 10]] : [[-9, 9], [-5, 12], [5, 12], [9, 9]]) rope(p, [[m + u, y + 6], [m + u * 1.25 + s * 0.6, y + 6 + l * 0.6], [m + u * 1.1 - s, y + 6 + l]], 2.4, 1.2, deep)
      for (const u of side ? [4] : [-6, 6]) { p.ellipse(x + u, y - 3, 3, 2.6, INK); p.ellipse(x + u, y - 3, 2, 1.6, hex('#ffe27a')); p.rect(x + u - 0.5, y - 4, 1, 2, INK); p.line(x + u - 3, y - 6 + (u < 0 ? 0 : 2), x + u + 2, y - 6 + (u < 0 ? 2 : 0), deep, 1) }
    }
    surf(false)
    if (side) {
      const mid = (v: number) => cx + 1 - Math.sin((v - 20) * 0.03) * 7 + (v - 20) * 0.03, half = (v: number) => 14 + (v - 20) * 0.06
      arm([[6, 40], [22, 40], [30, 30]], -62, 1, 1, 1); arm([[4, 60], [22, 66], [31, 60]], -12, 0.95, 1, 2); arm([[-4, 36], [-16, 34], [-22, 26]], -112, 0.8, -1, 3)
      before(p, q => { for (let v = 28; v < 92; v += 10) q.poly([[mid(v) - half(v) + 2, v - 3 + d], [mid(v) - half(v) - 7, v - 5 + d], [mid(v) - half(v) + 2, v + 5 + d]], pale); for (let v = 22; v < 106; v++) { const h = half(v), m = mid(v), b = rings(() => m, () => h), w = plates(() => m + h * 0.62, () => h * 0.55); for (let x = Math.floor(m - h); x < m + h; x++) q.set(x, v + d, x > m + h * 0.15 ? (w as (x: number, y: number) => RGB)(x, v) : (b as (x: number, y: number) => RGB)(x, v)) } })
      head(mid(18) + 2, 19 + d); arm([[-8, 30], [-16, 28], [-18, 24]], -92, 0.66, -1, 4, true); arm([[-6, 64], [-17, 72], [-22, 68]], -160, 0.8, 1, 5)
      arm([[-2, 46], [14, 56], [30, 48]], -34, 1.25, 1, 0); arm([[0, 68], [10, 80], [20, 80]], 30, 0.9, 1, 6, true); surf(true); wreck(26, 1, 0); wreck(112, -1, 2); return
    }
    const mid = (v: number) => X(Math.sin((v - 20) * 0.04) * 4 - 1), half = (v: number) => 15 + (v - 20) * 0.085
    const many = () => {
      arm([[-10, 38], [-24, 42], [-32, 33]], -108, 1, 1, 1); arm([[10, 32], [20, 30], [23, 25]], -72, 0.8, -1, 2); arm([[6, 22], [13, 18], [16, 14]], -38, 0.55, 1, 7); arm([[12, 66], [20, 70], [26, 72]], 8, 0.5, -1, 8)
      arm([[-12, 50], [-27, 60], [-34, 55]], -146, 1.25, 1, 0); arm([[12, 46], [26, 50], [34, 42]], -48, 1.25, -1, 3); arm([[13, 58], [26, 66], [33, 62]], -16, 0.9, -1, 4)
    }
    many()
    before(p, q => { for (let v = 20; v < 108; v++) { const h = half(v), m = mid(v), w = (back ? rings(() => m, () => h) : plates(() => m, () => h * 0.8)) as (x: number, y: number) => RGB; for (let x = Math.floor(m - h); x < m + h; x++) { const k = (x + 0.5 - m) / h; q.set(x, v + d, back || Math.abs(k) < 0.76 + Math.sin(v * 0.7) * 0.05 ? w(x, v) : (v + 2) % 8 < 2 ? deep : k < 0 ? pale : blue) } } if (back) for (let v = 30; v < 96; v += 10) q.poly([[mid(v) - 4, v + 4 + d], [mid(v) + 4, v + 4 + d], [mid(v), v - 5 + d]], pale) })
    head(X(0), 20 + d); if (!back) arm([[-12, 30], [-17, 27], [-18, 24]], -96, 0.66, 1, 9, true)
    if (!back) { arm([[-16, 62], [-26, 66], [-29, 70]], 100, 0.85, -1, 5, true); arm([[-15, 72], [-19, 80], [-15, 84]], 62, 0.85, 1, 6); arm([[17, 72], [25, 78], [29, 79]], 22, 0.75, -1, 10) } else { arm([[-18, 66], [-28, 70], [-32, 72]], 140, 0.85, -1, 5, true); arm([[18, 72], [27, 78], [31, 78]], 22, 0.75, -1, 10) }
    surf(true); wreck(X(-45), e, 0); wreck(X(45), -e, 2)
  } },

  /** A pale lord in crimson plate with thorns of gold on his shoulders, a white collar, a widow's peak and red eyes: he holds his long thin sword across himself, the hilt low in one hand and the point between the fingers of the other. */
  cemeteryGatekeeper: { w: 112, h: 98, body: 45, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', s = legs(step), d = sink(step), a = (step * Math.PI) / 2, w = [0, 1.5, 0, -1.5][step % 4], e = back ? -1 : 1, cx = 54, foot = 96, X = (u: number) => cx + e * u
    const red = hex('#962434'), hi = hex('#cf4a50'), lo = hex('#561425'), gold = hex('#c0a04a'), sun = hex('#f0db8c'), old = hex('#75602c'), white = hex('#ece8e6'), grey = hex('#b3adb6'), silver = hex('#cdcfda'), slate = hex('#70727f'), black = hex('#2a2029'), cloth = hex('#7a1c30')
    const F: Face = { skin: hex('#c6b9c2'), hi: hex('#e6dbe0'), lo: hex('#8d7c8c'), eye: hex('#e0222c'), brow: black, lip: hex('#8d4a5c') }
    const plate = (x: number, y: number, rx: number, ry: number) => round(x, y, rx, ry, hi, red, lo), gilt = (x: number, y: number, rx: number, ry: number) => round(x, y, rx, ry, sun, gold, old)
    const thorn = (q: Pixels, x: number, y: number, x1: number, y1: number) => { bar(q, [x, y], [x1, y1], 4.4, gold, 0.8); q.line(x - 1, y - 1, (x + x1) / 2 - 0.5, (y + y1) / 2 - 1, sun) }
    const boot = (x: number, lift: number, f: number, toe: number) => before(p, q => { q.poly([[x - 5, 66], [x + 5, 66], [x + 4, foot - 3 - lift], [x - 4, foot - 3 - lift]], (u, v) => lit((Math.floor(v) + lift) % 8 === 0 ? gold : u < x - 2 ? hi : u > x + 1 ? lo : red, f)); q.poly([[x - 5, 76 - lift], [x, 72 - lift], [x + 5, 76 - lift], [x, 80 - lift]], lit(gold, f)); q.rect(x - 5 + Math.min(0, toe), foot - 4 - lift, 10 + Math.abs(toe), 4, lit(red, f * 0.7)) })
    const cape = (l: number, r: number, top: number, n = 1) => before(p, q => { const at: Pt[] = [[l + 9, top], [r - 9, top], [r - 2, top + 18]]; for (let i = 0; i <= 8; i++) at.push([r + 2 - ((r - l + 4) * i) / 8 + w, 91 + Math.sin(a + i * 1.7) * 1.6]); at.push([l + 2, top + 18]); q.poly(at, (u, v) => { const k = Math.sin((u - w * (v - top) * 0.02) * 0.55); return lit(v > 88 ? old : k > 0.5 ? red : k < -0.45 ? lo : cloth, n) }) })
    const mail = (x: number, y: number, x1: number, y1: number, x2: number, y2: number) => before(p, q => { limb(q, [[x, y], [x1, y1]], 8.5, plate((x + x1) / 2, (y + y1) / 2, 8, 9), 8); limb(q, [[x1, y1], [x2, y2]], 9, plate((x1 + x2) / 2, (y1 + y2) / 2, 9, 8), 7); q.ellipse(x1, y1, 4.5, 4.5, gilt(x1, y1, 5, 5)) })
    const sword = (x: number, y: number, x1: number, y1: number) => before(p, q => { bar(q, [x, y], [x1, y1], 2.6, silver, 1); q.line(x, y - 1, x1, y1 - 1, WHITE) })
    // The hilt: a cage of gold leaves round the fist.
    const hilt = (x: number, y: number, dir: number) => before(p, q => { q.ellipse(x, y, 5.5, 5, F.skin); for (const v of [-2, 1]) q.rect(x - 3, y + v, 6, 1, F.lo); for (const v of [-4, 0, 4]) rope(q, [[x - dir * 7, y + v * 0.6 + 2], [x - dir, y + v * 1.7], [x + dir * 7, y + v * 0.5 - 2]], 2.2, 2, v < 0 ? sun : v ? old : gold); q.ellipse(x + dir * 7, y - 2, 2.6, 4.4, gilt(x + dir * 7, y - 2, 3, 5)); q.poly([[x - dir * 6, y - 4], [x - dir * 11, y - 9], [x - dir * 9, y + 1]], gold); q.poly([[x - dir * 6, y + 2], [x - dir * 10, y + 8], [x - dir * 3, y + 5]], old); q.poly([[x + dir * 4, y - 5], [x + dir * 3, y - 12], [x + dir * 8, y - 5]], sun) })
    const fingers = (x: number, y: number, dir: number) => before(p, q => { q.ellipse(x, y, 4, 4, F.skin); for (const [u, v] of [[-3, -7], [0, -9], [3, -8]]) bar(q, [x + u * 0.8, y - 2], [x + u * 1.2 + dir, y + v], 2.2, F.hi); bar(q, [x - dir * 2, y], [x - dir * 6, y - 3], 2.2, F.skin) })
    const hairy = (q: Pixels, x: number, y: number) => { if (back) { q.ellipse(x, y - 2, 9, 10, round(x, y - 4, 10, 11, hex('#4f4250'), black, hex('#191219'))); return }
      if (side) { q.poly([[x - 9, y + 5], [x - 10, y - 5], [x - 6, y - 11], [x + 1, y - 12], [x + 8, y - 9], [x + 7, y - 6], [x + 1, y - 7], [x - 1, y + 1], [x - 1, y + 5], [x - 4, y + 7]], (u, v) => (v < y - 9 && u < x + 3 ? hex('#4f4250') : black)); return }
      q.poly([[x - 9, y + 1], [x - 10, y - 5], [x - 6, y - 11], [x, y - 12], [x + 6, y - 11], [x + 10, y - 5], [x + 9, y + 1], [x + 7, y - 2], [x + 6, y - 7], [x + 2, y - 8], [x, y - 4], [x - 2, y - 8], [x - 6, y - 7], [x - 7, y - 2]], (u, v) => (v < y - 9 && u < x + 2 ? hex('#4f4250') : black)) }
    const ear = (x: number, y: number, dir: number) => p.poly([[x, y - 2], [x + dir * 5, y - 6], [x + dir * 4, y + 1], [x, y + 4]], hex('#d98a94'))
    if (side) {
      const x = 52, hx = 54, hy = 24 + d
      cape(x - 24, x + 4, 40 + d); boot(x + 2 - s * 7, s < 0 ? 2 : 0, 0.7, 4); mail(x + 5, 44 + d, x + 14, 52 + d, x + 23, 45 + d + s * 0.5); boot(x + s * 7, s > 0 ? 2 : 0, 1, 4)
      before(p, q => { q.poly([[x - 8, 60 + d], [x + 8, 60 + d], [x + 11 + s, 78 + d], [x - 12 - w, 78 + d]], (u, v) => (u > x + 5 + (v - 60) * 0.1 ? ((u + v) % 6 < 1 || (u - v + 200) % 6 < 1 ? grey : white) : v > 75 + d ? gold : u < x - 5 ? hi : u > x + 1 ? lo : red)) })
      before(p, q => { q.poly([[x - 9, 40 + d], [x + 7, 39 + d], [x + 12, 47 + d], [x + 9, 62 + d], [x - 8, 62 + d]], plate(x, 50 + d, 12, 13)); q.poly([[x + 6, 43 + d], [x + 12, 47 + d], [x + 9, 59 + d], [x + 4, 54 + d]], gilt(x + 8, 50 + d, 5, 9)); q.rect(x - 8, 59 + d, 18, 3, silver); q.rect(x - 8, 61 + d, 18, 1, slate) })
      ear(hx - 1, hy + 1, -1); before(p, q => { face(q, hx, hy, 'side', F); hairy(q, hx, hy) }); p.poly([[hx - 3, hy + 4], [hx - 6, hy - 4], [hx, hy - 1], [hx + 1, hy + 3]], hex('#e59aa2')); p.rect(hx - 2, hy, 1, 3, hex('#a85a6c'))
      before(p, q => { q.poly([[x - 9, 43 + d], [x - 10, 30 + d], [x - 4, 35 + d], [x + 5, 36 + d], [x + 11, 34 + d], [x + 8, 43 + d]], (u, v) => (u < x - 4 || v > 41 + d ? grey : white)); for (const u of [2, 4, 6]) q.rect(x + u, 38 + d, 1, 1, sun) })
      before(p, q => { thorn(q, x - 6, 42 + d, x - 21, 24 + d); thorn(q, x - 8, 46 + d, x - 23, 38 + d); thorn(q, x + 1, 40 + d, x - 9, 19 + d) })
      sword(x + 3, 66 + d, x + 53, 34 + d); mail(x - 2, 47 + d, x - 9, 58 + d, x + 1, 66 + d); hilt(x + 3, 66 + d, 1); fingers(x + 33, 46 + d + s * 0.3, 1)
      before(p, q => { q.poly([[x - 10, 46 + d], [x - 7, 39 + d], [x + 2, 38 + d], [x + 7, 44 + d], [x + 5, 51 + d], [x - 7, 52 + d]], round(x - 1, 45 + d, 9, 8, WHITE, silver, slate)); q.line(x - 7, 49 + d, x + 5, 48 + d, gold) }); return
    }
    const hy = 24 + d, low = s * 0.5
    const near = () => mail(X(-15), 47 + d, X(-25), 58 + d, X(-31), 67 + d + low), far = () => { mail(X(15), 47 + d, X(25), 60 + d, X(30), 52 + d - low); before(p, q => { thorn(q, X(27), 60 + d, X(38), 64 + d); thorn(q, X(29), 55 + d, X(40), 55 + d) }) }
    const pauldrons = () => {
      before(p, q => { thorn(q, X(-16), 42 + d, X(-30), 24 + d); thorn(q, X(-20), 45 + d, X(-35), 35 + d); thorn(q, X(-9), 42 + d, X(-20), 17 + d); thorn(q, X(18), 43 + d, X(29), 27 + d); thorn(q, X(21), 46 + d, X(35), 37 + d) })
      before(p, q => { q.poly([[X(-7), 39 + d], [X(-16), 37 + d], [X(-23), 43 + d], [X(-24), 51 + d], [X(-15), 52 + d], [X(-9), 47 + d]], round(X(-16), 44 + d, 9, 8, WHITE, silver, slate)); q.line(X(-23), 50 + d, X(-14), 51 + d, gold) })
      before(p, q => { q.poly([[X(8), 39 + d], [X(16), 37 + d], [X(23), 43 + d], [X(23), 51 + d], [X(15), 52 + d], [X(9), 47 + d]], plate(X(16), 44 + d, 9, 8)); q.line(X(14), 51 + d, X(22), 50 + d, gold); q.line(X(10), 46 + d, X(22), 45 + d, gold) })
    }
    if (back) { sword(X(-32), 67 + d + low, X(51), 35 + d); near(); hilt(X(-32), 68 + d + low, 1); far(); fingers(X(32), 46 + d - low, -1) } else cape(cx - 22, cx + 23, 42 + d)
    for (const u of [-1, 1]) boot(X(u * 7), u * s > 0 ? 3 : 0, u * e > 0 ? 0.8 : 1, e * u * 2)
    before(p, q => {
      q.poly([[cx - 10, 60 + d], [cx + 10, 60 + d], [cx + 16 + w * 0.5, 79 + d], [cx - 16 + w * 0.5, 79 + d]], (u, v) => (v > 76 + d ? gold : (v - d) % 6 < 1 ? lo : u < cx - 6 ? hi : u > cx + 7 ? lo : red)); if (!back) q.poly([[cx - 6, 60 + d], [cx + 6, 60 + d], [cx + 7 + w, 87], [cx + w, 90], [cx - 7 + w, 87]], (u, v) => ((u + v) % 7 < 1 || (u - v + 210) % 7 < 1 ? grey : white))
    })
    before(p, q => {
      q.poly([[cx - 15, 41 + d], [cx + 15, 41 + d], [cx + 14, 50 + d], [cx + 10, 62 + d], [cx - 10, 62 + d], [cx - 14, 50 + d]], plate(cx, 50 + d, 16, 14)); if (!back) { q.poly([[cx - 7, 46 + d], [cx, 50 + d], [cx + 6, 46 + d], [cx + 7, 55 + d], [cx, 61 + d], [cx - 8, 55 + d]], gilt(cx, 53 + d, 8, 8)); q.line(cx, 50 + d, cx, 60 + d, old); q.line(cx + 3, 46 + d, cx + 8, 54 + d, white, 2); q.line(cx + 13, 47 + d, cx + 9, 54 + d, white, 2) }
      q.rect(cx - 11, 59 + d, 22, 4, silver); q.rect(cx - 11, 62 + d, 22, 1, slate); if (!back) { q.rect(cx - 4, 58 + d, 8, 6, slate); q.rect(cx - 3, 59 + d, 6, 3, WHITE) }
    })
    pauldrons(); for (const u of [-1, 1]) ear(cx + u * 8, hy + 1, u)
    if (!back) before(p, q => q.poly([[cx - 11, 29 + d], [cx + 11, 29 + d], [cx + 8, 43 + d], [cx - 8, 43 + d]], grey))
    before(p, q => { face(q, cx, hy, view, F); hairy(q, cx, hy) })
    if (back) { cape(cx - 23, cx + 23, 40 + d); before(p, q => q.poly([[cx - 12, 29 + d], [cx - 5, 33 + d], [cx + 5, 33 + d], [cx + 12, 29 + d], [cx + 9, 42 + d], [cx - 9, 42 + d]], (_, v) => (v > 39 + d ? grey : white))); return }
    before(p, q => { for (const u of [-1, 1]) q.poly([[cx + u * 12, 29 + d], [cx + u * 9, 43 + d], [cx, 46 + d], [cx + u * 6, 35 + d]], u < 0 ? white : grey) }); for (const [u, v] of [[-4, 39], [-2, 41], [0, 42], [2, 41], [4, 39]]) p.rect(cx + u - 0.5, v + d, 1, 1, sun)
    near(); far()
    // The sun of gold at his shoulder.
    before(p, q => { q.ellipse(cx + 13, 44 + d, 5.4, 5.4, gilt(cx + 13, 44 + d, 6, 6)); q.ellipse(cx + 13, 44 + d, 2.4, 2.4, hi); for (const [u, v] of [[-4, 0], [3, 0], [0, -4], [0, 3]]) q.rect(cx + 13 + u, 44 + d + v, 1, 1, old) })
    sword(X(-32), 67 + d + low, X(51), 35 + d); hilt(X(-32), 68 + d + low, 1); fingers(X(32), 46 + d - low, 1)
  } },

  /** Two hunters back to back: one with dark curls and a collar of fur, drawing a longbow, and one in red leather with a red hood and a braid, a broad sword held out and a knife over the shoulder. */
  halanaAndAlenaPartners: { w: 138, h: 92, body: 43, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', s = legs(step), d = sink(step), dd = step === 1 || step === 2 ? 1 : 0, w = [0, 1.5, 0, -1.5][step % 4], e = back ? -1 : 1, foot = 90, X = (u: number) => 69 + e * u
    const red = hex('#b23327'), hot = hex('#e0603f'), wine = hex('#6b1c1d'), tan = hex('#b9813f'), honey = hex('#e2b468'), umber = hex('#6f4524'), dark = hex('#33241f'), olive = hex('#8d7a42'), moss = hex('#5b522d'), straw = hex('#c2ad68'), fur = hex('#d9cbb4'), snow = hex('#f6eddc'), dust = hex('#978773'), steel = hex('#cfd4da'), dull = hex('#7d838f'), yew = hex('#d7b98a'), hair = hex('#33211f'), curl = hex('#60403a')
    const A: Face = { skin: hex('#e3b18c'), hi: hex('#f7d3b2'), lo: hex('#a8704f'), eye: hex('#4b3526'), brow: hair, lip: hex('#a85448') }, B: Face = { ...A, eye: hex('#3e6a4c'), brow: hex('#8a3a22'), lip: hex('#b5453c') }
    const skin = (x: number, y: number) => round(x, y, 5, 5, A.hi, A.skin, A.lo), coat = (x: number, y: number, rx: number, ry: number) => round(x, y, rx, ry, hot, red, wine), hide = (x: number, y: number, rx: number, ry: number) => round(x, y, rx, ry, straw, olive, moss), strap = (x: number, y: number, rx: number, ry: number) => round(x, y, rx, ry, honey, tan, umber)
    const boot = (x: number, lift: number, f: number, toe: number, c: RGB) => before(p, q => { q.rect(x - 4, 66, 8, 10 - lift, lit(hex('#8a6a42'), f)); q.poly([[x - 5, 73 - lift], [x + 5, 73 - lift], [x + 4, foot - lift], [x - 4, foot - lift]], lit(c, f)); q.rect(x - 5, 73 - lift, 10, 2, lit(c, f * 1.25)); q.rect(x - 4 + Math.min(0, toe), foot - 4 - lift, 8 + Math.abs(toe), 4, lit(c, f * 0.72)) })
    const fist = (x: number, y: number) => before(p, q => { q.ellipse(x, y, 4.2, 4, skin(x, y)); for (const v of [-1, 1]) q.rect(x - 2, y + v, 4, 1, A.lo) })
    const cuff = (x: number, y: number, x1: number, y1: number) => before(p, q => { bar(q, [x, y], [x1, y1], 8, strap((x + x1) / 2, (y + y1) / 2, 7, 6), 7); for (const t of [0.3, 0.7]) q.ellipse(x + (x1 - x) * t, y + (y1 - y) * t, 1, 1, umber) })
    const skirts = (x: number, half: number, l: number, r: number, hem: number, split: number, f: (x: number, y: number, rx: number, ry: number) => Fill, dk: RGB, y: number) => before(p, q => { q.poly([[x - half, y], [x + half, y], [x + r, hem], [x + l, hem]], f(x, (y + hem) / 2, r, hem - y)); if (split) { q.line(x + split * 0.2, y + 4, x + split, hem, dk, 2) } q.line(x - half * 0.5, y + 5, x + l * 0.6, hem - 1, dk) })
    const sword = (x: number, y: number, x1: number, y1: number) => before(p, q => { const n = Math.hypot(x1 - x, y1 - y), ux = (x1 - x) / n, uy = (y1 - y) / n, P = (l: number, v: number): Pt => [x + ux * l - uy * v, y + uy * l + ux * v], t = ux > 0 ? 1 : -1; q.poly([P(4, -3.6), P(n - 7, -2.8), P(n, 0), P(n - 7, 2.8), P(4, 3.6)], (u, v) => { const k = ((u - x) * -uy + (v - y) * ux) * t; return k < -1 ? WHITE : k < 0.8 ? steel : dull }); bar(q, P(4, -8), P(4, 8), 3, dull); bar(q, P(-6, 0), P(3, 0), 3.4, umber); const c = P(-8, 0); q.ellipse(c[0], c[1], 2.4, 2.4, steel) })
    const knife = (x: number, y: number, dir: number) => before(p, q => { bar(q, [x + dir * 4, y + 2], [x - dir * 3, y - 1], 3.2, umber); q.poly([[x - dir * 3, y - 3.5], [x - dir * 14, y - 9], [x - dir * 19, y - 11], [x - dir * 13, y - 4], [x - dir * 4, y + 1.5]], (_, v) => (v < y - 4 ? WHITE : steel)) })
    const curls = (x: number, y: number, dir: number) => before(p, q => {
      const at: [number, number, number][] = back ? [[0, -4, 8.5], [-6, -4, 5], [6, -3, 5], [-5, 4, 4.6], [5, 4, 4.6], [0, 6, 5]] : side ? [[0, -8, 6.5], [-5, -6, 5.5], [-7, 0, 4.6], [-6, 6, 4], [5, -9, 3.6]] : [[-4, -10, 4.6], [4, -10, 4.8], [0, -11, 4.6], [-9, -5, 3.4], [9, -6, 3.6], [-10, 1, 2.8], [10, 1, 3], [-9, 7, 2.4], [10, 6, 2.8]]
      for (const [u, v, r] of at) q.ellipse(x + dir * u + (v > 4 ? w * 0.4 : 0), y + v, r, r, round(x + dir * u, y + v, r, r, curl, hair, hex('#1d1213'))); for (const [u, v] of at) q.line(x + dir * u - 2, y + v - 1, x + dir * u, y + v - 2, hex('#865c4e'))
      if (!back && !side) { q.line(x - 1, y - 7, x - 4, y - 5, hair, 2); q.line(x + 1, y - 7, x + 4, y - 3, hair); q.line(x - 6, y - 6, x - 7, y - 3, hair) }
    })
    const ruff = (x: number, y: number, rx: number) => before(p, q => { for (let i = 0; i < 9; i++) { const t = (i / 8) * Math.PI * (side || back ? 2 : 1), u = Math.cos(t) * rx, v = Math.sin(t) * 3.4; q.ellipse(x + u, y + v, 3.6, 3.2, i % 3 === 0 ? snow : i % 3 === 1 ? fur : dust); q.line(x + u, y + v, x + u * 1.25, y + v + 4, i % 2 ? snow : fur) } })
    // The hood: a red cloth tied close, with the end of the braid flying out behind.
    const braid = (x: number, y: number, dir: number) => before(p, q => { const at: Pt[] = [[x, y], [x + dir * 7, y + 5], [x + dir * 13, y + 5 - w], [x + dir * 18, y + 8 + w]]; rope(q, at, 4.6, 3.4, t => (Math.floor(t * 9) % 2 ? hot : hex('#8f2a1f'))); q.ellipse(x + dir * 18, y + 8 + w, 2.4, 2.4, honey); bar(q, [x + dir * 18, y + 8 + w], [x + dir * 22, y + 11 + w], 3, hot, 1) })
    const hood = (x: number, y: number) => before(p, q => {
      if (back) { q.poly(curve([[x - 9, y + 9], [x - 10, y - 3], [x - 5, y - 12], [x + 5, y - 12], [x + 10, y - 3], [x + 9, y + 9]] as Pt[]), coat(x, y - 1, 11, 13)); q.line(x - 8, y + 3, x + 8, y + 3, wine); return }
      if (side) { q.poly([[x + 7, y - 9], [x + 2, y - 13], [x - 5, y - 11], [x - 10, y - 4], [x - 9, y + 8], [x - 3, y + 11], [x + 1, y + 9], [x, y - 1], [x + 3, y - 5], [x + 8, y - 5]], coat(x - 3, y - 2, 10, 13)); return }
      q.poly([[x - 9, y + 9], [x - 11, y - 3], [x - 6, y - 12], [x, y - 14], [x + 6, y - 12], [x + 11, y - 3], [x + 9, y + 9], [x + 7, y + 7], [x + 7, y - 2], [x + 4, y - 6], [x - 4, y - 6], [x - 7, y - 2], [x - 7, y + 7]], coat(x, y - 4, 11, 13)); q.line(x - 5, y - 9, x + 5, y - 8, wine)
    })
    const lace = (q: Pixels, x: number, y: number, n: number, f: RGB) => { for (let i = 0; i < n; i++) { q.line(x - 2, y + i * 4, x + 2, y + i * 4 + 2, f); q.line(x + 2, y + i * 4, x - 2, y + i * 4 + 2, f) } }
    // The bow, from its upper end to the lower, by where the hand is and which way it points.
    const bow = (x: number, y: number, dir: number) => before(p, q => { rope(q, [[x - dir * 1, y - 39], [x + dir * 7, y - 24], [x + dir * 1, y]], 2.4, 3.8, t => (t < 0.05 ? umber : t < 0.55 ? snow : yew)); rope(q, [[x + dir * 1, y], [x - dir * 9, y + 15], [x - dir * 22, y + 25]], 3.8, 2.4, t => (t > 0.94 ? umber : t > 0.4 ? umber : yew)) })
    const arrow = (x: number, y: number, x1: number, y1: number) => before(p, q => { bar(q, [x, y], [x1, y1], 1.8, yew); const n = Math.hypot(x1 - x, y1 - y), u = (x1 - x) / n, v = (y1 - y) / n; q.poly([[x1 + u * 8, y1 + v * 8], [x1 - v * 3.4, y1 + u * 3.4], [x1 - u * 2, y1 - v * 2], [x1 + v * 3.4, y1 - u * 3.4]], steel); for (const k of [-1, 1]) q.line(x + k * v * 2, y - k * u * 2, x + u * 5 + k * v * 2, y + v * 5 - k * u * 2, snow) })
    const archer = (x: number, dir: number) => {
      const y = 25 + dd, hx = x + (side ? dir * 2 : 0), gx = x + dir * 27, gy = 50 + dd, nx = x + dir * (8 - (step % 2)), ny = 39 + dd, kind = side ? 'side' : view
      const draw = () => { bow(gx, gy, dir); cuff(x + dir * 14, 49 + dd, gx - dir * 4, gy + 2); fist(gx, gy + 1); arrow(nx, ny, gx + dir * 7, gy - 2) }
      if (back) { before(p, q => limb(q, [[x + dir * 8, 43 + dd], [x + dir * 16, 47 + dd]], 8, hide(x + dir * 12, 45 + dd, 8, 6))); draw() }
      for (const u of side ? [-1, 1] : [-1, 1]) boot(x + (side ? u * s * 6 : u * 5), u * s > 0 ? 2 : 0, u < 0 ? 0.8 : 1, side ? dir * 4 : 0, hex('#7a5430'))
      skirts(x, 8, -12 - w, 12 - w, 74 + dd, back ? 0 : dir * 4, coat, wine, 56 + dd)
      before(p, q => { q.poly([[x - 10, 38 + dd], [x + 10, 38 + dd], [x + 9, 60 + dd], [x - 9, 60 + dd]], hide(x, 48 + dd, 11, 13)); if (!back) lace(q, x + dir * 3, 42 + dd, 3, umber); q.rect(x - 9, 56 + dd, 18, 4, umber); q.rect(x + dir * 2 - 2, 56 + dd, 5, 4, honey) })
      if (!back) before(p, q => limb(q, [[x + dir * 7, 43 + dd], [x + dir * 15, 47 + dd]], 9, hide(x + dir * 11, 45 + dd, 8, 6)))
      before(p, q => face(q, hx, y, kind, A, dir)); ruff(x, 37 + dd, 9); curls(hx, y, side ? dir : 1)
      if (back) { before(p, q => { for (const [u, v] of [[9, 33], [13, 32], [16, 36]]) { bar(q, [x + u - 4, v + dd + 8], [x + u, v + dd - 3], 1.6, yew); q.rect(x + u - 2, v + dd - 5, 4, 5, u === 13 ? snow : hot) } bar(q, [x - 6, 62 + dd], [x + 9, 40 + dd], 8, strap(x + 1, 51 + dd, 8, 11)); bar(q, [x + 7, 43 + dd], [x + 10, 39 + dd], 9, umber) }); return }
      draw(); before(p, q => { limb(q, [[x - dir * 8, 44 + dd], [x - dir * 10, 50 + dd], [x + dir * 1, 45 + dd]], 8, hide(x - dir * 6, 47 + dd, 9, 7), 7) }); fist(nx - dir * 1, ny + 2)
    }
    const sworder = (x: number, dir: number) => {
      const y = 28 + d, hx = x + (side ? 2 : 0), gx = x + dir * (side ? 17 : 3), gy = 56 + d - s * 0.5
      const raised = () => { const kx = x + dir * (side ? -12 : 22), ky = (side ? 19 : 24) + d + s; before(p, q => limb(q, [[x + dir * (side ? -6 : 9), 44 + d], [x + dir * (side ? -14 : 21), 42 + d], [kx, ky + 8]], 8.5, coat(x + dir * 16, 42 + d, 9, 8), 7.5)); cuff(x + dir * (side ? -14 : 21.5), 38 + d, kx, ky + 4); knife(kx, ky, side ? -1 : dir); fist(kx, ky) }
      const held = () => { sword(gx, gy, x + dir * (side ? 56 : 48), side ? 40 + d : 33 + d); if (!back) { before(p, q => limb(q, side ? [[x - 1, 45 + d], [x + 4, 55 + d], [x + 11, 56 + d]] : [[x - dir * 11, 45 + d], [x - dir * 14, 54 + d], [x - dir * 5, 57 + d]], 9.5, coat(x - dir * (side ? -4 : 11), 50 + d, 10, 8), 8)); cuff(side ? x + 7 : x - dir * 7, 56.5 + d, gx - dir * 3, gy) } fist(gx, gy) }
      if (side) raised(); if (back) held()
      for (const u of [-1, 1]) boot(x + (side ? u * s * 6 : u * 6), u * s > 0 ? 2 : 0, u < 0 ? 0.8 : 1, side ? dir * 4 : dir * u * 2, hex('#9c5a2c'))
      skirts(x, 9, -14 - w, 15 - w, 78 + d, back ? 0 : dir * 5, coat, wine, 57 + d)
      before(p, q => { q.poly([[x - 11, 40 + d], [x + 11, 40 + d], [x + 9, 61 + d], [x - 9, 61 + d]], coat(x, 50 + d, 12, 13)); if (!back) lace(q, x + (side ? 6 : 1), 44 + d, 3, wine); q.rect(x - 9, 57 + d, 18, 4, dark); if (!back) { q.rect(x + 1, 56 + d, 6, 6, steel); q.rect(x + 3, 58 + d, 2, 2, dark) } })
      // The yoke of stamped leather over the shoulders.
      before(p, q => { q.poly([[x - 13, 45 + d], [x - 9, 38 + d], [x + 9, 38 + d], [x + 13, 45 + d], [x + 6, 47 + d], [x, back ? 50 + d : 43 + d], [x - 6, 47 + d]], strap(x, 42 + d, 13, 6)); for (const u of [-9, -5, 5, 9]) q.rect(x + u, 43 + d, 2, 1, umber) })
      if (!side) { if (back) raised(); else { braid(x + dir * 8, y + 6, dir) } } before(p, q => face(q, hx, y, side ? 'side' : view, B, dir)); hood(hx, y); if (back) braid(x, y + 7, dir); if (side) braid(hx - 7, y + 7, -1); if (back) return
      if (!side) raised(); held()
    }
    if (side) { archer(46, -1); sworder(72, 1) } else if (back) { sworder(X(12), -1); archer(X(-16), 1) } else { archer(X(-17), -1); sworder(X(11), 1) }
  }, spark(p, view, step) {
    // The string, drawn back to the cheek.
    const dd = step === 1 || step === 2 ? 1 : 0, side = view === 'side', back = view === 'back', dir = back ? 1 : -1, x = side ? 46 : back ? 85 : 52, gx = x + dir * 27, gy = 50 + dd, nx = x + dir * (8 - (step % 2)), f = hex('#e9dfc8')
    const seg = (x0: number, y0: number, x1: number, y1: number) => { const n = Math.ceil(Math.hypot(x1 - x0, y1 - y0)); for (let i = 0; i <= n; i++) { const u = x0 + ((x1 - x0) * i) / n, v = y0 + ((y1 - y0) * i) / n; if (!back || Math.abs(u - x) > 11) p.set(u, v, f) } }
    seg(gx - dir, gy - 38, nx, 39 + dd); seg(nx, 39 + dd, gx - dir * 22, gy + 24)
  } },

  /** A young vampire at her ease on a red couch that walks by itself: short brown hair, a black coat with a red collar and cuffs, high laced boots, one hand hanging from her knee, a golden goblet in the other, and rose petals coming down all round. */
  anjeMaidOfDishonor: { w: 118, h: 94, body: 43, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', s = legs(step), d = sink(step), e = back ? -1 : 1, cx = 59, foot = 92, X = (u: number) => cx + e * u
    const red = hex('#a3232f'), hot = hex('#d84a4c'), wine = hex('#5f1222'), wood = hex('#6f4530'), oak = hex('#a56f45'), tar = hex('#3a211f'), coal = hex('#3b363f'), ash = hex('#6e6874'), ink = hex('#211c26'), gold = hex('#d9a53c'), sun = hex('#f9dc86'), old = hex('#8a5f22'), hair = hex('#6b4430'), lock = hex('#a06f48'), dusk = hex('#40271f'), steel = hex('#c3c6d0')
    const F: Face = { skin: hex('#ecd6cb'), hi: hex('#fbeee6'), lo: hex('#b8938d'), eye: hex('#b8242c'), brow: dusk, lip: hex('#b8303c') }
    const plush = (x: number, y: number, rx: number, ry: number) => round(x, y, rx, ry, hot, red, wine), black = (x: number, y: number, rx: number, ry: number) => round(x, y, rx, ry, ash, coal, ink)
    const paw = (x: number, lift: number, t: number, lean: number) => before(p, q => { rope(q, [[x, 75 + d], [x + 2.5 + lean * 0.4, 80 - lift * 0.5], [x + lean, foot - 3 - lift]], 5, 3.4, lit(wood, t)); q.ellipse(x + lean, foot - 2 - lift, 3.6, 2.2, lit(oak, t)); q.rect(x - 2, 76 + d, 2, 2, lit(oak, t * 1.2)) })
    const button = (q: Pixels, x: number, y: number) => { q.ellipse(x, y, 2, 2, wine); q.set(x - 1, y - 1, hot); for (const [u, v] of [[-5, -3], [5, -3], [-5, 4], [5, 4]]) q.line(x + Math.sign(u) * 2, y + Math.sign(v), x + u, y + v, wine) }
    const goblet = (x: number, y: number) => before(p, q => { q.poly([[x - 6, y - 10], [x + 6, y - 10], [x + 4, y - 2], [x + 1, y], [x - 1, y], [x - 4, y - 2]], (u, v) => (v < y - 8 ? hex('#7c1020') : u < x - 2 ? sun : u > x + 2 ? old : gold)); q.rect(x - 6, y - 11, 12, 1, sun); q.rect(x - 1, y, 2, 7, gold); q.ellipse(x, y + 3, 2, 1.4, sun); q.rect(x - 4, y + 7, 8, 2, gold); q.rect(x - 1, y - 6, 2, 2, hot) })
    const hand = (x: number, y: number) => before(p, q => { q.ellipse(x, y, 4, 3.8, round(x, y, 4, 4, F.hi, F.skin, F.lo)); for (const v of [-2, 0, 2]) q.rect(x, y + v, 3, 1, F.lo) })
    const cuff = (x: number, y: number, x1: number, y1: number) => before(p, q => bar(q, [x, y], [x1, y1], 9, plush((x + x1) / 2, (y + y1) / 2, 6, 5), 8))
    const sleeve = (at: Pt[]) => before(p, q => { const m = at[1]; limb(q, at, 9.5, black(m[0], m[1] - 2, 10, 10), 8); for (const [i, t] of [[0, 0.35], [0, 0.75], [1, 0.35]]) { const a = at[i], b = at[i + 1], x = a[0] + (b[0] - a[0]) * t, y = a[1] + (b[1] - a[1]) * t; q.rect(x - 4, y, 8, 1, ink); q.rect(x - 1, y - 1, 3, 3, steel); q.rect(x, y, 1, 1, ink) } })
    // A boot laced from the knee to the ankle, and the thigh above it.
    const leg = (hip: Pt, knee: Pt, x1: number, lift: number, toe: number) => { before(p, q => limb(q, [hip, knee], 11, black((hip[0] + knee[0]) / 2, knee[1] - 1, 11, 7), 11)); before(p, q => {
      const y1 = foot - lift; limb(q, [[knee[0], knee[1] + 3], [x1, y1 - 5]], 10.5, round((knee[0] + x1) / 2, 74, 9, 22, ash, coal, ink), 7.5); q.poly([[x1 - 4, y1 - 7], [x1 + 4, y1 - 7], [x1 + 4 + Math.max(0, toe), y1], [x1 - 4 + Math.min(0, toe), y1]], ink); q.line(x1 - 3, y1 - 5, x1 + 2, y1 - 5, ash)
      for (let i = 0; i < 4; i++) { const t = 0.18 + i * 0.2, x = knee[0] + (x1 - knee[0]) * t, y = knee[1] + 3 + (y1 - 8 - knee[1]) * t; q.line(x - 3, y, x + 2, y + 2, steel); q.line(x + 2, y, x - 3, y + 2, ink) } q.rect(knee[0] - 5, knee[1] + 3, 10, 2, tar); q.rect(knee[0] - 1, knee[1] + 2, 3, 4, steel) }) }
    const tousle = (x: number, y: number) => before(p, q => {
      const f = round(x, y - 6, 12, 11, lock, hair, dusk)
      if (back) { q.ellipse(x, y - 2, 9.5, 10.5, f); q.ellipse(x, y + 3, 7.5, 7.5, hair); for (const [u, v, m, n] of [[-3, -10, 4, -13], [2, -10, 9, -11], [-6, 5, -7, 10], [0, 6, -1, 11], [5, 5, 6, 10], [-7, -6, -11, -7]]) bar(q, [x + u, y + v], [x + m, y + n], 5, hair, 1.4); for (const u of [-5, 0, 4]) q.line(x + u, y - 8, x + u - 1, y + 3, lock); return }
      if (side) { q.poly([[x - 6, y + 7], [x - 9, y + 1], [x - 12, y - 4], [x - 9, y - 7], [x - 10, y - 12], [x - 5, y - 12], [x - 2, y - 16], [x + 2, y - 13], [x + 8, y - 15], [x + 12, y - 10], [x + 9, y - 5], [x + 5, y - 4], [x + 1, y - 5], [x, y + 1], [x - 2, y + 4], [x - 4, y + 9]], f); q.line(x - 5, y - 9, x + 7, y - 11, lock); q.line(x - 6, y - 4, x - 5, y + 4, lock); return }
      q.poly([[x - 9, y + 2], [x - 10, y - 4], [x - 13, y - 7], [x - 9, y - 9], [x - 10, y - 14], [x - 5, y - 13], [x - 2, y - 17], [x + 2, y - 14], [x + 8, y - 16], [x + 8, y - 12], [x + 13, y - 9], [x + 10, y - 6], [x + 9, y + 1], [x + 7, y - 4], [x + 4, y - 7], [x + 1, y - 4], [x - 3, y - 7], [x - 6, y - 4], [x - 7, y - 1]], f); q.line(x - 6, y - 8, x - 2, y - 14, lock); q.line(x + 1, y - 7, x + 5, y - 13, lock); q.line(x + 6, y - 7, x + 9, y - 10, lock); q.line(x - 1, y - 8, x + 1, y - 12, dusk)
    })
    if (side) {
      const x = 50, hx = 55, hy = 24 + d
      paw(x - 18, s > 0 ? 2 : 0, 0.7, -s * 2); paw(x + 12, s < 0 ? 2 : 0, 0.7, s * 2)
      // The couch from its end: a back that rolls over, the seat, and a frame of carved wood.
      before(p, q => { q.poly(curve([[x - 12, 72 + d], [x - 14, 50 + d], [x - 18, 36 + d], [x - 29, 31 + d], [x - 35, 39 + d], [x - 30, 46 + d], [x - 27, 58 + d], [x - 27, 73 + d]] as Pt[]), plush(x - 22, 50 + d, 14, 24)); q.ellipse(x - 28, 38 + d, 4.5, 4.5, oak); q.ellipse(x - 28, 38 + d, 2.4, 2.4, tar) })
      leg([x + 2, 59 + d], [x + 21, 59 + d], x + 25 - s * 3, s < 0 ? 2 : 0, 6)
      before(p, q => { q.poly([[x - 24, 62 + d], [x + 13, 60 + d], [x + 18, 64 + d], [x + 17, 72 + d], [x - 25, 72 + d]], plush(x - 2, 66 + d, 22, 7)); q.rect(x - 27, 71 + d, 45, 5, wood); q.rect(x - 27, 71 + d, 45, 1, oak); for (let u = -24; u < 17; u += 6) q.rect(x + u, 73 + d, 3, 1, oak) })
      paw(x - 23, s < 0 ? 2 : 0, 1, s * 2); paw(x + 15, s > 0 ? 2 : 0, 1, -s * 2)
      before(p, q => { q.poly([[x + 7, 38 + d], [x + 12, 42 + d], [x + 9, 60 + d], [x, 60 + d], [x, 38 + d]], plush(x + 7, 48 + d, 7, 12)); q.poly([[x - 7, 39 + d], [x + 5, 38 + d], [x + 7, 47 + d], [x + 4, 58 + d], [x + 1, 66 + d], [x - 13, 66 + d], [x - 10, 52 + d]], black(x - 2, 49 + d, 11, 16)) }); p.ellipse(x + 11, 45 + d, 2, 3, gold)
      const gy = 37 + d - s * 0.6; sleeve([[x + 5, 44 + d], [x + 14, 51 + d], [x + 23, 46 + d]]); cuff(x + 21, 47 + d, x + 25, 43 + d); goblet(x + 30, gy - 2); hand(x + 29, gy + 2)
      before(p, q => face(q, hx, hy, 'side', F)); tousle(hx, hy); before(p, q => q.poly([[x - 6, 42 + d], [x - 7, 28 + d], [x, 33 + d], [x + 7, 36 + d], [x + 12, 33 + d], [x + 9, 42 + d]], plush(x + 1, 37 + d, 9, 7)))
      leg([x - 1, 61 + d], [x + 17, 62 + d], x + 17 + s * 3, s > 0 ? 2 : 0, 6); sleeve([[x - 2, 45 + d], [x + 2, 57 + d], [x + 15, 56 + d]]); cuff(x + 14, 56 + d, x + 19, 57 + d); before(p, q => { q.ellipse(x + 22, 59 + d, 3.4, 3.6, F.skin); for (const [u, v] of [[-2, 8], [1, 10], [4, 8]]) bar(q, [x + 22 + u * 0.6, 61 + d], [x + 22 + u + s * 0.7, 60 + d + v], 2, F.hi) }); return
    }
    const hx = X(1), hy = 23 + d, rim = (g: number): Pt[] => curve([[X(-52 - g), 74 + d], [X(-53 - g), 54 + d], [X(-48 - g), 34 + d - g], [X(-34), 26 + d - g], [X(-18), 32 + d - g], [X(-2), 46 + d - g], [X(20), 51 + d - g], [X(44 + g), 53 + d - g], [X(49 + g), 62 + d], [X(48 + g), 74 + d]] as Pt[])
    const couch = () => before(p, q => { q.poly(rim(0), (u, v) => ((u + v) % 2 ? oak : wood)); q.poly(rim(0), oak); q.poly(rim(-3), back ? (u, v) => ((u - 2) % 12 === 0 ? wine : v > 66 + d ? wine : red) : plush(X(-20), 52 + d, 46, 26)); if (!back) for (const [u, v] of [[-38, 40], [-26, 48], [-42, 55], [-28, 62], [24, 59], [38, 61]]) button(q, X(u), v + d); else { q.ellipse(X(-35), 47 + d, 8, 8, hot); q.ellipse(X(-35), 47 + d, 6.5, 6.5, wine); for (let i = 0; i < 8; i++) { const t = (i * Math.PI) / 4; q.ellipse(X(-35) + Math.cos(t) * 4, 47 + d + Math.sin(t) * 4, 1.8, 1.8, red) } q.ellipse(X(-35), 47 + d, 2, 2, hot) } })
    const frame = () => before(p, q => { q.rect(cx - 51, 73 + d, 102, 5, wood); q.rect(cx - 51, 73 + d, 102, 1, oak); for (let u = -47; u < 48; u += 8) { q.rect(cx + u, 75 + d, 4, 1, oak); q.rect(cx + u + 1, 76 + d, 2, 1, sun) } })
    const feet = () => { paw(X(-46), s > 0 ? 3 : 0, 1, s); paw(X(45), s < 0 ? 3 : 0, 1, s); paw(X(-22), s < 0 ? 2 : 0, 0.75, -s); paw(X(28), s > 0 ? 2 : 0, 0.75, -s) }
    const gx = X(30), gy = 30 + d - s * 0.6
    const torso = () => {
      before(p, q => { q.poly([[hx - 13, 40 + d], [hx + 13, 40 + d], [hx + 11, 63 + d], [hx - 11, 63 + d]], black(hx, 50 + d, 14, 15)); if (back) { q.line(hx, 42 + d, hx, 62 + d, ink); return } q.poly([[hx - 6, 38 + d], [hx + 6, 38 + d], [hx + 5, 62 + d], [hx - 5, 62 + d]], plush(hx, 48 + d, 9, 16)); q.line(hx - 4, 54 + d, hx + 4, 55 + d, wine); q.line(hx - 4, 58 + d, hx + 4, 59 + d, wine); for (const u of [-1, 1]) q.poly([[hx + u * 6, 38 + d], [hx + u * 12, 42 + d], [hx + u * 6, 52 + d]], u < 0 ? ash : coal) })
    }
    const ruff = () => before(p, q => { if (back) { q.poly([[hx - 13, 31 + d], [hx - 5, 34 + d], [hx + 5, 34 + d], [hx + 13, 31 + d], [hx + 10, 42 + d], [hx - 10, 42 + d]], plush(hx, 36 + d, 13, 7)); return } for (const u of [-1, 1]) q.poly([[hx + u * 5, 34 + d], [hx + u * 14, 28 + d], [hx + u * 11, 40 + d], [hx + u * 2, 42 + d]], u < 0 ? hot : red); q.rect(hx - 4, 35 + d, 8, 5, red); q.rect(hx - 4, 37 + d, 8, 1, wine) })
    const toast = () => { sleeve([[X(13), 45 + d], [X(23), 52 + d], [X(28), 42 + d]]); cuff(X(27.5), 44 + d, X(29.5), 38 + d); goblet(gx + e, gy - 1); hand(gx, gy + 4) }
    if (back) { toast(); torso(); before(p, q => face(q, hx, hy, 'back', F)); tousle(hx, hy); ruff(); sleeve([[X(-12), 45 + d], [X(-17), 52 + d], [X(-15), 60 + d]]); feet(); couch(); frame(); return }
    feet(); couch(); before(p, q => { q.poly([[cx - 48, 64 + d], [cx + 46, 64 + d], [cx + 49, 73 + d], [cx - 50, 73 + d]], (_, v) => (v < 66 + d ? hot : v > 70 + d ? wine : red)) }); frame()
    torso(); leg([hx + 5, 62 + d], [hx + 16, 62 + d], hx + 21, s < 0 ? 2 : 0, 4); leg([hx - 5, 62 + d], [hx - 16, 62 + d], hx - 20, s > 0 ? 2 : 0, -4)
    before(p, q => { face(q, hx, hy, 'front', F); for (const u of [-1, 1]) { const m = hx + u * 4; q.rect(m - 2, hy - 2, 4, 1, dusk); q.rect(u < 0 ? hx - 7 : hx + 6, hy - 3, 1, 2, dusk) } q.rect(hx - 2, hy + 6, 4, 2, F.lip); q.rect(hx + 2, hy + 5, 2, 1, F.lip) }); ruff(); tousle(hx, hy); before(p, q => { q.ellipse(hx, 45 + d, 3.4, 3.8, round(hx, 45 + d, 4, 4, sun, gold, old)); q.rect(hx - 1, 44 + d, 1, 3, old); q.rect(hx + 1, 44 + d, 1, 3, old) })
    toast(); sleeve([[hx - 12, 45 + d], [hx - 18, 56 + d], [hx - 10, 60 + d]]); cuff(hx - 11, 59 + d, hx - 6, 61 + d)
    before(p, q => { q.ellipse(hx - 3, 64 + d, 3.6, 4, F.skin); for (const [u, v] of [[-3, 8], [0, 10], [3, 8]]) bar(q, [hx - 3 + u * 0.7, 66 + d], [hx - 3 + u + s * 0.7, 66 + d + v], 2, F.hi) })
  }, spark(p, _view, step) {
    // Petals: each falls a quarter of its way with every step, and sways.
    const f = [hex('#d8303c'), hex('#9c1a2c'), hex('#ee5a58')]
    const dot = (x: number, y: number, c: RGB) => { if (!p.solid(x, y)) p.set(x, y, c) }
    for (let i = 0; i < 16; i++) { const k = ((step + (i * 7) % 4) % 4) / 4, x = Math.floor(4 + ((i * 37) % 107) + Math.sin(k * 6.3 + i) * 3), y = Math.floor(3 + ((i * 29) % 60) + k * 26), c = f[i % 3], n = f[(i + 1) % 3]; if ((i + step) % 2) { dot(x, y, c); dot(x + 1, y, c); dot(x + 2, y, c); dot(x + 1, y + 1, n); dot(x + 2, y + 1, n) } else { dot(x + 1, y, c); dot(x, y + 1, c); dot(x + 1, y + 1, c); dot(x, y + 2, n) } }
    for (const [x, c] of [[22, 0], [51, 1], [67, 2], [96, 0], [30, 2]]) { dot(x, 92, f[c]); dot(x + 1, 92, f[c]); dot(x + 1, 91, f[(c + 1) % 3]) }
  } },
} satisfies Record<string, Beast>
