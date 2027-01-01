import { type Fill, hex, lit, mix, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, INK, legs, sink, slab, WHITE } from './tools.ts'

type Pt = [number, number]
/** A point a coil goes through, and how thick it is there. */
type Knot = [x: number, y: number, r: number]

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
/** A smooth way through some knots. */
const smooth = (at: Knot[], n = 9): Knot[] => {
  const out: Knot[] = []
  for (let i = 0; i + 1 < at.length; i++) {
    const a = at[Math.max(0, i - 1)], b = at[i], c = at[i + 1], d = at[Math.min(at.length - 1, i + 2)]
    for (let k = 0; k < n; k++) { const t = k / n, f = (j: number) => 0.5 * (2 * b[j] + (c[j] - a[j]) * t + (2 * a[j] - 5 * b[j] + 4 * c[j] - d[j]) * t * t + (3 * b[j] - a[j] - 3 * c[j] + d[j]) * t * t * t); out.push([f(0), f(1), f(2)]) }
  }
  out.push(at[at.length - 1]); return out
}
/** A long round body along knots: `skin` gets how far across it a pixel lies, -1 to 1, and how far along. */
const coil = (q: Pixels, at: Knot[], skin: (across: number, along: number) => RGB) => {
  const c = smooth(at), far = [0]; for (let i = 1; i < c.length; i++) far.push(far[i - 1] + Math.hypot(c[i][0] - c[i - 1][0], c[i][1] - c[i - 1][1]))
  for (let y = 0; y < q.h; y++) for (let x = 0; x < q.w; x++) {
    let best = 1, n = -1
    for (let i = 0; i < c.length; i++) { const k = Math.hypot(x + 0.5 - c[i][0], y + 0.5 - c[i][1]) / c[i][2]; if (k < best) { best = k; n = i } }
    if (n < 0) continue
    const a = c[Math.max(0, n - 1)], b = c[Math.min(c.length - 1, n + 1)], u = b[0] - a[0], v = b[1] - a[1], l = Math.hypot(u, v) || 1, dx = x + 0.5 - c[n][0], dy = y + 0.5 - c[n][1]
    q.set(x, y, skin((u * dy - v * dx) / l / c[n][2], 120 + far[n] + (u * dx + v * dy) / l))
  }
}
/** A shaggy round thing: locks of hair stand out all about it and hang. */
const fur = (q: Pixels, cx: number, cy: number, rx: number, ry: number, f: Fill, long: number, n: number, stir = 0) => {
  for (let i = 0; i < n; i++) { const a = (i / n) * Math.PI * 2, w = (Math.PI / n) * 1.5, l = long * (0.7 + 0.3 * Math.sin(i * 2.7 + stir)), P = (b: number, k: number): Pt => [cx + Math.cos(b) * (rx + k), cy + Math.sin(b) * (ry + k)], t = P(a, l); q.poly([P(a - w, -1.5), [t[0], t[1] + l * 0.35], P(a + w, -1.5)], f) }
  q.ellipse(cx, cy, rx, ry, f)
}
/** Hair in short strands of three shades. */
const strands = (c: (x: number, y: number) => RGB): Fill => (x, y) => { const h = (((Math.floor(x) * 5 + Math.floor((y + (Math.floor(x) % 3) * 2) / 4) * 7) % 13) + 13) % 13, f = c(x, y); return h < 2 ? lit(f, 1.16) : h > 10 ? lit(f, 0.76) : f }

/** Kaldheim. */
export const KALDHEIM = {
  /** Loop upon loop of slate-blue serpent, pink beneath, with a bony thorned brow and jaws agape, blue inside; it takes its snowy crag and its bit of stormy sea along. */
  komaCosmosSerpent: { w: 108, h: 92, body: 36, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', X = (u: number) => (back ? 108 - u : u), w = (i: number) => Math.sin(step * Math.PI / 2 + i) * 1.6
    const slate = hex('#5d6d8c'), deep = hex('#3f4a68'), frost = hex('#a3b4cd'), pink = hex('#d98f95'), blush = hex('#f0bbb0'), bone = hex('#d3b395'), mist = hex('#98a9d2'), maw = hex('#3f8fc4')
    const hide = (belly: number, fog = 0) => (v: number, s: number): RGB => {
      const u = v * belly * (back ? -1 : 1), k = (Math.floor(s / 3) + Math.floor((u + 1) * 4)) % 2
      const c = u < -0.68 ? frost : u < 0.12 ? (k ? slate : lit(slate, 0.86)) : u < 0.28 ? deep : u < 0.84 ? (((s % 5) + 5) % 5 < 1 ? lit(pink, 0.8) : u < 0.55 ? pink : blush) : lit(pink, 0.72)
      return fog ? mix(c, mist, fog) : c
    }
    const K = (at: number[][]) => at.map(([x, y, r], i) => [X(x + (i ? w(i) : 0)), y + (i ? w(i + 2) * 0.7 : 0), r] as Knot)
    const thorn = (q: Pixels, a: Pt, b: Pt, t = 4) => bar(q, a, b, t, (x, y) => ((x + y) % 5 < 2 ? lit(bone, 1.2) : bone), 1)
    if (side) {
      before(p, q => coil(q, K([[46, 90, 7], [70, 80, 7], [86, 60, 7], [82, 26, 6.5], [62, 16, 6], [46, 34, 6], [44, 62, 6], [30, 90, 6]]), hide(-1, 0.5)))
      before(p, q => coil(q, K([[80, 94, 6], [87, 84, 5], [96, 77, 3.2], [102, 67, 1.2]]), hide(-1)))
      before(p, q => coil(q, K([[42, 94, 11], [21, 74, 11], [16, 42, 10.5], [27, 18, 10], [46, 14, 9.5], [56, 28, 9], [60, 42, 9], [72, 48, 9]]), hide(1)))
      const x = 72 + w(7), y = 46 + w(9) * 0.7, o = step % 2
      before(p, q => {
        for (const [a, b] of [[[-8, -5], [-17, -11]], [[-3, -8], [-11, -17]], [[3, -9], [-3, -18]], [[9, -8], [5, -15]]] as [Pt, Pt][]) thorn(q, [x + a[0], y + a[1]], [x + b[0], y + b[1]])
        q.poly([[x - 2, y + 3], [x + 8, y + 2], [x + 20, y + 13 + o], [x + 22, y + 16 + o], [x + 14, y + 20 + o], [x, y + 17], [x - 9, y + 9]], (u, v) => (v > y + 15 ? lit(pink, 0.75) : (u + v) % 6 < 1 ? lit(pink, 0.82) : pink))
        q.poly([[x + 2, y + 1], [x + 20, y], [x + 21, y + 12 + o], [x + 12, y + 13 + o]], maw); q.poly([[x + 1, y + 1], [x + 9, y + 2], [x + 14, y + 11 + o], [x + 9, y + 11]], deep)
        q.poly([[x + 8, y + 11 + o], [x + 16, y + 7 + o], [x + 19, y + 10 + o], [x + 14, y + 13 + o]], hex('#9fd4ea'))
        q.poly([[x - 11, y - 5], [x - 2, y - 11], [x + 9, y - 10], [x + 20, y - 6], [x + 25, y - 2], [x + 25, y + 2], [x + 12, y + 2], [x + 4, y + 5], [x - 6, y + 6]], (u, v) => (v < y - 7 ? lit(bone, 1.2) : v > y + 1 ? lit(slate, 0.85) : (Math.floor(u) * 3 + Math.floor(v) * 5) % 7 < 2 ? lit(bone, 0.78) : u < x - 3 ? slate : bone))
        for (const u of [24, 19, 14]) q.poly([[x + u - 2, y + 2], [x + u + 1, y + 2], [x + u, y + (u > 20 ? 7 : 5)]], WHITE); q.poly([[x + 18, y + 14 + o], [x + 21, y + 15 + o], [x + 21, y + 8 + o]], WHITE)
        q.rect(x + 5, y - 6, 4, 3, hex('#ffe9a0')); q.rect(x + 7, y - 6, 1, 3, INK); q.line(x + 3, y - 8, x + 10, y - 6, lit(bone, 0.55)); q.set(x + 22, y - 3, INK)
      })
    } else {
      const ring = () => before(p, q => coil(q, K([[20, 94, 8], [12, 74, 7.5], [16, 56, 7], [30, 47, 6.5], [44, 55, 6.5], [50, 72, 6.5], [60, 92, 7]]), hide(1, back ? 0.12 : 0.5)))
      const loop = () => before(p, q => coil(q, K([[64, 94, 6.5], [57, 74, 6.5], [62, 55, 6], [76, 46, 6], [88, 54, 6], [91, 72, 6]]), hide(1, back ? 0.2 : 0.62)))
      const body = () => before(p, q => coil(q, K([[70, 94, 11], [91, 70, 11], [92, 38, 10.5], [76, 16, 10], [56, 13, 9.5], [42, 21, 9], [38, 34, 9]]), hide(-1)))
      const x = X(38 + w(6)), y = 38 + w(8) * 0.7, o = step % 2
      const head = () => before(p, q => {
        for (const d of [-1, 1]) for (const [a, b] of [[[9, -6], [17, -12]], [[6, -9], [11, -18]], [[2, -10], [4, -20]]] as [Pt, Pt][]) thorn(q, [x + d * a[0], y + a[1]], [x + d * b[0], y + b[1]])
        if (back) { q.poly([[x - 12, y - 2], [x - 7, y - 11], [x + 7, y - 11], [x + 12, y - 2], [x + 9, y + 12], [x - 9, y + 12]], (u, v) => (v < y - 7 ? lit(bone, 1.15) : (Math.floor(u) + Math.floor(v)) % 4 < 1 ? deep : slate)); for (const v of [-7, -2, 3, 8]) q.poly([[x - 2, y + v + 3], [x, y + v - 2], [x + 2, y + v + 3]], bone); return }
        q.poly([[x - 11, y + 2], [x + 11, y + 2], [x + 11, y + 17 + o], [x + 6, y + 24 + o], [x - 6, y + 24 + o], [x - 11, y + 17 + o]], (u, v) => (u < x - 7 ? blush : u > x + 7 || v > y + 21 + o ? lit(pink, 0.76) : pink))
        q.poly([[x - 8, y + 3], [x + 8, y + 3], [x + 8, y + 15 + o], [x + 4, y + 19 + o], [x - 4, y + 19 + o], [x - 8, y + 15 + o]], (_, v) => (v < y + 9 ? deep : maw)); q.poly([[x - 3, y + 19 + o], [x - 4, y + 13 + o], [x, y + 11 + o], [x + 4, y + 13 + o], [x + 3, y + 19 + o]], hex('#9fd4ea'))
        q.poly([[x - 13, y - 2], [x - 8, y - 11], [x + 8, y - 11], [x + 13, y - 2], [x + 11, y + 4], [x + 6, y + 7], [x - 6, y + 7], [x - 11, y + 4]], (u, v) => (v < y - 8 ? lit(bone, 1.2) : (Math.floor(u) * 3 + Math.floor(v) * 5) % 7 < 2 ? lit(bone, 0.78) : Math.abs(u - x) > 9 ? slate : bone))
        for (const d of [-1, 1]) { q.poly([[x + d * 6 - 2, y + 6], [x + d * 6 + 2, y + 6], [x + d * 6, y + 13]], WHITE); q.poly([[x + d * 6 - 1.5, y + 18 + o], [x + d * 6 + 1.5, y + 18 + o], [x + d * 6, y + 13 + o]], WHITE); q.rect(x + d * 7 - 2, y - 4, 4, 3, hex('#ffe9a0')); q.rect(x + d * 7 - 0.5, y - 4, 1, 3, INK); bar(q, [x + d * 3, y - 3], [x + d * 11, y - 7], 2, lit(bone, 0.5)); q.rect(x + d * 2 - 0.5, y + 3, 1, 2, INK) }
      })
      if (back) { body(); head(); loop(); ring() } else { ring(); loop(); body(); head() }
    }
    // The crag with snow on it at one side, the sea at the other.
    const rock = hex('#8d6f7c'), snow = hex('#eef4fb'), sea = hex('#3b74b0'), foam = hex('#d9efff')
    before(p, q => { const c = (side ? 16 : X(22)); q.poly([[c - 15, 91], [c - 13, 83], [c - 6, 77], [c + 4, 78], [c + 12, 84], [c + 18, 91]], (x, y) => ((x + y * 2) % 9 < 3 ? lit(rock, 0.72) : rock)); q.poly([[c - 14, 84], [c - 6, 76], [c + 4, 77], [c + 12, 83], [c + 5, 82], [c + 1, 85], [c - 5, 81], [c - 9, 85]], snow); for (const [u, v] of [[-8, 78], [7, 80]]) { q.poly([[c + u - 3, v + 1], [c + u, v - 7], [c + u + 3, v + 1]], hex('#3d5a58')); q.rect(c + u - 1, v - 6, 1, 3, snow) } })
    before(p, q => { const a = side ? 42 : back ? 6 : 46, b = a + 52; for (let x = a; x < b; x++) { const t = (x - a) / (b - a), h = (5 + 3.5 * Math.sin(x * 0.42 + step * Math.PI / 2)) * Math.min(1, Math.min(t, 1 - t) * 7 + 0.15); for (let k = 0; k < h; k++) q.set(x, 90 - k, k > h - 2.4 ? foam : (x + k * 2 + step) % 9 < 2 ? lit(sea, 1.3) : k < 2 ? lit(sea, 0.75) : sea) } })
  }, spark(p, view, step) {
    for (let i = 0; i < 9; i++) { const x = (view === 'back' ? 10 : view === 'side' ? 46 : 50) + i * 5, y = 82 - ((i * 7 + step * 3) % 12); p.set(x, y, hex('#e8f6ff')); if (i % 3 === 0) p.set(x + 1, y, WHITE) }
  } },

  /** A crimson dragon with a cream ruff and three pale horns swept back, one wing red and the other lit gold, knots worked all over them; it has its claws around a length of the jeweled golden bridge and is taking it home. */
  goldspanDragon: { w: 108, h: 84, body: 41, flies: true, glow: 0.06, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, X = (u: number) => 54 + e * u, s = legs(step), up = [0, 7, 2, -6][step % 4], d = sink(step)
    const red = hex('#c5442e'), dark = hex('#7c2430'), rose = hex('#c03a4a'), amber = hex('#f0902e'), cream = hex('#f6dcb4'), horn = hex('#d9cfc6'), gold = hex('#e8a92c'), lace = hex('#8f4c12'), lips = hex('#4d1a24')
    const scale = (x0: number, y0: number, rx: number, ry: number): Fill => { const b = ball(red, x0, y0, rx, ry) as (x: number, y: number) => RGB; return (x, y) => { const c = b(x, y); return (Math.floor(x) + Math.floor(y) * 2) % 5 === 0 ? lit(c, 0.84) : c } }
    // A wing: a bony arm up to the wrist, fingers out to points, hollows between, and a great spiral worked in the skin.
    const wing = (q: Pixels, a: Pt, wrist: Pt, tips: Pt[], f: RGB, eye: Pt) => {
      const rim: Pt[] = [a, wrist], lo = lit(f, 0.72), hi = lit(f, 1.2)
      tips.forEach((t, i) => { rim.push(t); const n = tips[i + 1] ?? a; rim.push([(t[0] + n[0]) / 2 * 0.8 + wrist[0] * 0.2, (t[1] + n[1]) / 2 * 0.84 + wrist[1] * 0.16]) })
      q.poly(rim, (x, y) => { const r = Math.hypot(x - eye[0], y - eye[1]), g = Math.atan2(y - eye[1], x - eye[0]); return r < 9 ? (((r - (g / Math.PI) * 2 + 8) % 4) < 1.3 ? lo : f) : Math.abs(r - 10) < 1 ? hi : (Math.floor(x * 0.7 + y * 0.9) % 9 === 0 ? lo : f) })
      for (const t of tips) { bar(q, wrist, t, 2.2, lo, 1); q.rect(t[0] - 0.5, t[1] - 0.5, 2, 2, cream) }
      limb(q, [a, wrist], 5, hi, 3); q.poly([[wrist[0] - 2, wrist[1]], [wrist[0], wrist[1] - 5], [wrist[0] + 2, wrist[1]]], cream)
    }
    // The bridge: two rails with a plait between, and stones of three colors.
    const span = (q: Pixels, x0: number, y0: number, x1: number, y1: number) => { for (let x = x0; x <= x1; x++) { const t = (x - x0) / (x1 - x0), m = y0 + (y1 - y0) * t, k = Math.sin(x * 0.55) * 2.6; for (let v = -6; v <= 6; v++) q.set(x, m + v, Math.abs(v) === 6 ? lit(gold, 1.35) : Math.abs(v) === 5 ? gold : Math.abs(v - k) < 1.2 || Math.abs(v + k) < 1.2 ? lit(gold, 1.3) : lace) }
      for (let x = x0 + 5, i = 0; x < x1 - 2; x += 11, i++) { const m = y0 + ((y1 - y0) * (x - x0)) / (x1 - x0); q.ellipse(x + 1, m, 2.6, 2.6, gold); q.rect(x, m - 1, 3, 3, [hex('#62c8f0'), hex('#b98cf0'), hex('#6fe0b0')][i % 3]); q.set(x, m - 1, WHITE) } }
    const claw = (q: Pixels, x: number, y: number, t = 1) => { q.ellipse(x, y, 5.5, 3.6, lit(red, t)); for (const u of [-4, -1, 2]) { q.rect(x + u, y, 2, 5, lit(red, t * 0.9)); q.rect(x + u, y + 5, 2, 2, INK) } }
    if (side) {
      const hx = 80, hy = 31 + d
      before(p, q => wing(q, [56, 42 + d], [63, 12 - up * 0.5], [[103, 7 - up * 0.6], [90, 20 - up * 0.5], [84, 34 - up * 0.3], [74, 44 - up * 0.3]], amber, [80, 16 - up * 0.5]))
      before(p, q => coil(q, [[36, 58 + d, 7], [22, 64, 5.5], [12, 58 + s, 4], [6, 48 + s * 2, 2.5], [9, 40 + s * 2, 1]], (v, t) => (v > 0.5 ? dark : t % 6 < 1 ? dark : red)))
      before(p, q => { limb(q, [[58, 54 + d], [66, 60], [70, 66]], 7, lit(red, 0.66), 5); claw(q, 72, 67, 0.72) })
      before(p, q => span(q, 14, 79, 97, 71))
      before(p, q => coil(q, [[38, 54 + d, 12], [48, 50 + d, 13], [58, 45 + d, 12], [68, 39 + d, 8.5], [75, 33 + d, 6.5]], (v, t) => (v > 0.3 ? (t * 3 + v * 9) % 5 < 1.4 ? lit(cream, 0.82) : cream : v < -0.72 ? lit(red, 1.2) : (Math.floor(t * 1.3) + Math.floor(v * 7)) % 3 === 0 ? lit(red, 0.84) : red)))
      for (let i = 0; i < 6; i++) { const a = [[28, 47], [35, 42], [62, 34], [67, 29], [71, 25], [55, 36]][i]; p.poly([[a[0], a[1] + 4 + d], [a[0] - 2, a[1] - 2 + d], [a[0] + 5, a[1] + 1 + d]], dark) }
      before(p, q => { q.ellipse(38, 60 + d, 10, 9, scale(38, 60 + d, 10, 9)); limb(q, [[40, 65 + d], [43, 72]], 7, red); claw(q, 45, 73) })
      before(p, q => { limb(q, [[57, 52 + d], [54, 61 + d], [59, 69]], 8, red, 6); claw(q, 61, 70) })
      before(p, q => wing(q, [50, 44 + d], [38, 10 - up * 0.5 + 3], [[22, 7 - up * 0.3], [7, 22 - up * 0.9], [10, 42 - up], [22, 56 - up * 0.7]], rose, [26, 26 - up * 0.7]))
      before(p, q => {
        for (const [a, b, c] of [[[2, -5], [-4, -10], [-5, -18]], [[-1, -4], [-8, -8], [-11, -15]], [[-4, -2], [-11, -4], [-16, -10]]] as [Pt, Pt, Pt][]) limb(q, [[hx + a[0], hy + a[1]], [hx + b[0], hy + b[1]], [hx + c[0], hy + c[1]]], 3.6, (_, y) => (Math.floor(y) % 4 === 0 ? lit(horn, 0.7) : horn), 1.2)
        q.poly([[hx - 7, hy + 1], [hx + 3, hy + 3], [hx + 14, hy + 4], [hx + 12, hy + 8], [hx + 2, hy + 9], [hx - 6, hy + 9]], cream); for (const u of [-5, -2, 1]) q.poly([[hx + u - 2, hy + 7], [hx + u + 2, hy + 7], [hx + u - 1, hy + 13]], cream)
        q.poly([[hx - 7, hy - 3], [hx, hy - 7], [hx + 8, hy - 4], [hx + 15, hy - 3], [hx + 18, hy - 6], [hx + 18, hy + 3], [hx + 8, hy + 4], [hx - 5, hy + 4]], (_, y) => (y < hy - 4 ? lit(red, 1.2) : y > hy + 1 ? lit(red, 0.75) : red))
        q.line(hx + 4, hy + 4, hx + 16, hy + 3, lips); for (const u of [8, 12, 15]) q.rect(hx + u, hy + 4, 1, 2, WHITE)
        q.poly([[hx + 1, hy - 4], [hx + 8, hy - 2], [hx + 6, hy], [hx + 2, hy]], lips); q.rect(hx + 3, hy - 3, 3, 2, hex('#ffe066')); q.set(hx + 5, hy - 2, INK); q.rect(hx + 15, hy - 1, 2, 1, lips)
      })
      return
    }
    const wings = () => { for (const [k, f] of [[1, amber], [-1, rose]] as [number, RGB][]) before(p, q => wing(q, [X(k * 7), 44 + d], [X(k * 24), 12 - up * 0.5 + 3], [[X(k * 38), 9 - up * 0.3], [X(k * 50), 25 - up * 0.9], [X(k * 45), 43 - up], [X(k * 29), 55 - up * 0.6]], f, [X(k * 32), 28 - up * 0.7])) }
    const tail = () => before(p, q => coil(q, [[X(0), 58 + d, 7], [X(-10), 66, 6], [X(-22), 66 + s, 4.5], [X(-32), 60 + s * 2, 3], [X(-36), 52 + s * 2, 1]], (_, t) => (t % 6 < 1 ? dark : red)))
    const torso = () => before(p, q => { q.ellipse(54, 52 + d, 13.5, 15, scale(54, 52 + d, 13.5, 15)); if (back) for (const v of [39, 46, 53, 60]) q.poly([[51, v + 5 + d], [54, v - 2 + d], [57, v + 5 + d]], dark); else { q.ellipse(54, 54 + d, 8.5, 13, strands(() => cream)); for (const v of [56, 61]) q.rect(48, v + d, 12, 1, lit(cream, 0.75)) } })
    const neck = () => before(p, q => { limb(q, [[54, 42 + d], [54, 30 + d]], 17, red, 11); if (!back) fur(q, 54, 38 + d, 7, 7, strands(() => cream), 4, 12); else for (const v of [26, 33]) q.poly([[51, v + 5 + d], [54, v - 2 + d], [57, v + 5 + d]], dark) })
    const grip = () => { for (const k of [-1, 1]) before(p, q => { limb(q, [[X(k * 11), 57 + d], [X(k * 16), 65 + d], [X(k * 15), 71]], 8, lit(red, k > 0 ? 0.85 : 1), 6); claw(q, X(k * 15), 72, k > 0 ? 0.85 : 1) }); if (!back) for (const k of [-1, 1]) before(p, q => { limb(q, [[54 + k * 8, 47 + d], [54 + k * 9, 57 + d], [54 + k * 6, 67]], 6, lit(red, k > 0 ? 0.92 : 1.1), 5); claw(q, 54 + k * 6, 70) }) }
    const head = () => before(p, q => {
      const y = 23 + d
      for (const [a, b] of [[-5, -11], [0, 0], [5, 11]]) limb(q, [[54 + X(a) - 54, y - 4], [X((a + b) / 2 * 1.15), y - 11], [X(b * 0.95), y - 19]], 4, (_, v) => (Math.floor(v) % 4 === 0 ? lit(horn, 0.7) : horn), 1.4)
      for (const k of [-1, 1]) q.poly([[54 + k * 6, y - 2], [54 + k * 14, y - 1], [54 + k * 11, y + 2], [54 + k * 13, y + 5], [54 + k * 6, y + 6]], cream)
      if (back) { q.ellipse(54, y, 8.5, 7.5, ball(red, 54, y, 8.5, 7.5)); q.poly([[51, y + 5], [54, y - 4], [57, y + 5]], dark); return }
      q.poly([[46, y - 3], [50, y - 7], [58, y - 7], [62, y - 3], [61, y + 4], [59, y + 12], [49, y + 12], [47, y + 4]], (x, v) => (v < y - 4 ? lit(red, 1.2) : x > 59 ? lit(red, 0.76) : red))
      q.rect(49, y + 12, 10, 3, cream); q.rect(48, y + 10, 12, 1, lips); q.rect(49, y + 11, 1, 2, WHITE); q.rect(58, y + 11, 1, 2, WHITE); q.rect(50, y + 6, 2, 2, lips); q.rect(56, y + 6, 2, 2, lips)
      for (const k of [-1, 1]) { const c = 53.5 + k * 4.5; q.rect(c - 2, y - 1, 5, 4, lips); q.rect(c - 1, y, 3, 2, hex('#ffe066')); q.rect(c, y, 1, 2, INK); bar(q, [54 + k * 1.5, y], [54 + k * 8, y - 4], 2, dark) }
    })
    if (back) { before(p, q => span(q, 12, 76, 96, 76)); grip(); neck(); head(); torso(); wings(); tail() } else { tail(); wings(); before(p, q => span(q, 12, 76, 96, 76)); torso(); grip(); neck(); head() }
  }, spark(p, view, step) {
    if (view === 'back') return
    const side = view === 'side', c = [hex('#ffc27a'), hex('#e88f78'), hex('#c9a3a0')]
    for (const k of side ? [1] : [-1, 1]) for (let i = 0; i < 3; i++) { const t = (i + step * 0.75) % 3, x = side ? 99 + t * 1.5 : 54 + k * (6 + t * 3), y = (side ? 28 : 31) - t * 3; p.rect(x, y, 2, 2, c[Math.floor(t)]) }
    for (let i = 0; i < 4; i++) { const x = 20 + ((i * 23 + step * 29) % 70), y = (side ? 79 - (x - 14) * 0.096 : 76) - 5; p.set(x, y, WHITE); p.set(x - 1, y, hex('#fff0a8')); p.set(x + 1, y, hex('#fff0a8')); p.set(x, y - 1, hex('#fff0a8')); p.set(x, y + 1, hex('#fff0a8')) }
  } },

  /** A scowling dwarf with a mane of brown hair, a dark circlet, black leather and a red skirt, fist on her hip, who rides into the hall on a dragon of old gold: three horns, coals for eyes, and hooks on its wings to walk on. */
  magdaBrazenOutlaw: { w: 100, h: 84, body: 37, glow: 0.05, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', s = legs(step), d = sink(step)
    const gold = hex('#b17a28'), hi = hex('#eebb4e'), dark = hex('#573415'), coal = hex('#ff6a1e'), skin = hex('#e6a877'), hairy = hex('#6b4023'), leather = hex('#33262a'), red = hex('#b8321f'), pelt = hex('#8a5a34'), web = hex('#8c4a1c')
    const brass = (x0: number, y0: number, rx: number, ry: number, t = 1): Fill => (x, y) => { const k = ((x - x0) / rx) * 0.5 + ((y - y0) / ry) * 0.8, m = (Math.floor(x + y * 0.5) % 6 + 6) % 6; return lit(k < -0.5 ? hi : k > 0.5 ? dark : m === 0 ? lit(gold, 0.72) : gold, t) }
    const hook = (q: Pixels, x: number, y: number, k: number, t = 1) => { q.ellipse(x, y, 5.5, 4.5, brass(x, y, 5.5, 4.5, t)); q.poly([[x + k * 1, y - 3], [x + k * 9, y], [x + k * 9, y + 5], [x + k * 6, y + 9], [x + k * 5, y + 4], [x, y + 4]], lit(leather, t)); q.poly([[x - k * 4, y + 1], [x + k * 2, y + 2], [x, y + 9], [x - k * 2, y + 5]], lit(leather, t * 1.2)) }
    const face = (q: Pixels, x: number, y: number) => {
      // Head ten across, hair twice that.
      fur(q, x - (side ? 3 : 0), y + 3, side ? 7.5 : 9.5, 9, strands(() => hairy), 3, 15, step * 0.6)
      if (back) { q.rect(x - 9, y - 1, 18, 2, leather); return }
      if (side) { q.rect(x - 1, y - 3, 8, 11, skin); q.rect(x + 7, y + 2, 1, 2, skin); q.rect(x - 2, y - 4, 9, 2, hairy); q.rect(x - 7, y - 2, 14, 2, leather); q.set(x + 5, y - 2, coal); q.rect(x + 4, y + 1, 1, 2, INK); q.rect(x + 3, y, 4, 1, lit(hairy, 0.6)); q.rect(x + 4, y + 6, 3, 1, hex('#9a5a42')); q.rect(x - 1, y + 2, 2, 7, hairy); return }
      q.rect(x - 3, y + 9, 6, 2, lit(skin, 0.78)); q.rect(x - 6, y + 11, 12, 5, leather); q.line(x - 5, y + 11, x + 1, y + 15, lit(leather, 1.5)); q.line(x + 4, y + 11, x - 2, y + 15, lit(leather, 1.5)); q.rect(x - 5, y - 3, 10, 11, skin); q.rect(x - 4, y + 8, 8, 1, skin); q.rect(x + 3, y - 3, 2, 11, lit(skin, 0.82)); q.poly([[x - 7, y - 5], [x + 7, y - 5], [x + 6, y + 1], [x + 3, y - 2], [x - 3, y - 2], [x - 6, y + 1]], hairy); q.rect(x - 7, y - 3, 14, 2, leather); q.rect(x - 1, y - 3, 2, 2, coal)
      q.rect(x - 3, y + 2, 1, 2, INK); q.rect(x + 2, y + 2, 1, 2, INK); q.line(x - 5, y, x - 2, y + 1, lit(hairy, 0.6)); q.line(x + 4, y, x + 1, y + 1, lit(hairy, 0.6)); q.rect(x - 1, y + 4, 2, 1, lit(skin, 0.75)); q.rect(x - 2, y + 6, 4, 1, hex('#9a5a42'))
    }
    const horns = (q: Pixels, at: [Pt, Pt, Pt][]) => { for (const h of at) limb(q, h, 4.2, (_, y) => (Math.floor(y) % 4 === 0 ? gold : hex('#f8dc92')), 1.6) }
    if (side) {
      const wingArm = (q: Pixels, k: number, lift: number, t: number) => { const x = 62 + k; q.poly([[56, 48 + d], [47, 36 + d], [x - 2, 72 - lift], [44, 68], [34, 60 + d], [38, 50 + d]], (u, v) => lit((Math.floor(u * 1.2 - v * 0.4) % 7 + 7) % 7 === 0 ? dark : web, t)); limb(q, [[58, 50 + d], [47, 37 + d]], 7, lit(gold, t), 5); limb(q, [[47, 37 + d], [x, 72 - lift]], 6, brass(54, 56, 8, 18, t), 5); hook(q, x, 73 - lift, 1, t) }
      before(p, q => wingArm(q, 5 - s * 7, s < 0 ? 3 : 0, 0.66))
      before(p, q => { const x = 32 - s * 5; limb(q, [[32, 54 + d], [x + 6, 66], [x, 76 - (s > 0 ? 2 : 0)]], 8, lit(gold, 0.6), 5); q.rect(x - 3, 78 - (s > 0 ? 2 : 0), 10, 4, lit(leather, 0.8)) })
      before(p, q => coil(q, [[30, 52 + d, 9], [18, 58 + d, 6.5], [9, 66 + s, 4.5], [5, 74, 3], [11, 79, 1.5]], (v, t) => (v < -0.5 ? hi : t % 5 < 1 || v > 0.5 ? dark : gold)))
      before(p, q => { q.ellipse(44, 53 + d, 19, 11.5, brass(44, 53 + d, 19, 11.5)); for (const u of [34, 41, 48]) q.line(u, 57 + d, u + 5, 61 + d, coal) })
      before(p, q => { const x = 30 + s * 5; q.ellipse(33, 56 + d, 9, 9, brass(33, 56 + d, 9, 9)); limb(q, [[34, 60 + d], [x + 6, 68], [x, 76 - (s < 0 ? 2 : 0)]], 8, gold, 5); q.rect(x - 3, 78 - (s < 0 ? 2 : 0), 10, 4, leather) })
      // The rider, over the near wing's root but under its wrist.
      const y = 14 + d
      before(p, q => { q.poly([[36, 24 + d], [46, 23 + d], [45, 44 + d], [35, 49 + d + s], [29, 46 + d], [32, 34 + d]], strands(() => pelt)); q.poly([[40, 24 + d], [51, 24 + d], [52, 38 + d], [41, 39 + d]], slab(leather, 40, 12)); q.line(41, 31 + d, 51, 28 + d, lit(leather, 1.5)); q.rect(41, 37 + d, 11, 2, hi); q.poly([[40, 39 + d], [52, 39 + d], [60, 45 + d], [58, 51 + d], [46, 52 + d], [39, 46 + d]], slab(red, 40, 20)) })
      before(p, q => face(q, 46, y))
      before(p, q => wingArm(q, -3 + s * 7, s > 0 ? 3 : 0, 1))
      before(p, q => { limb(q, [[54, 46 + d], [57, 54 + d]], 7, red, 6); q.rect(54, 55 + d, 9, 4, leather) })
      before(p, q => { limb(q, [[44, 27 + d], [44, 34 + d], [53, 39 + d]], 5, skin, 4.4); q.rect(42, 31 + d, 5, 2, leather); bar(q, [46, 35 + d], [52, 38 + d], 5, leather); q.rect(53, 37 + d, 4, 4, skin) })
      const hx = 80, hy = 46 + d
      before(p, q => coil(q, [[56, 51 + d, 9.5], [66, 46 + d, 8.5], [74, 42 + d, 7.5], [79, 45 + d, 6.5]], (v, t) => (t % 5 < 1 ? dark : v < -0.45 ? hi : v > 0.6 ? coal : gold)))
      before(p, q => {
        horns(q, [[[hx - 4, hy - 5], [hx - 9, hy - 11], [hx - 5, hy - 19]], [[hx, hy - 6], [hx - 3, hy - 13], [hx + 2, hy - 20]], [[hx + 3, hy - 5], [hx + 3, hy - 11], [hx + 8, hy - 16]]])
        q.poly([[hx - 7, hy - 5], [hx, hy - 8], [hx + 7, hy - 4], [hx + 14, hy + 6], [hx + 15, hy + 11], [hx + 9, hy + 14], [hx + 1, hy + 9], [hx - 7, hy + 6]], brass(hx + 2, hy + 2, 11, 10)); q.line(hx + 1, hy + 9, hx + 13, hy + 11, dark); q.line(hx - 4, hy + 2, hx + 2, hy + 7, dark); q.rect(hx + 11, hy + 7, 2, 1, INK); q.rect(hx + 2, hy - 2, 5, 4, INK); q.rect(hx + 3, hy - 1, 3, 2, coal); q.set(hx + 4, hy - 1, hex('#ffe08a'))
      })
      return
    }
    const cx = 50
    const arms = () => { for (const k of [-1, 1]) { const l = k * s > 0 ? 3 : 0, t = k * (back ? -1 : 1) > 0 ? 0.85 : 1; before(p, q => { q.poly([[cx + k * 10, 46 + d], [cx + k * 26, 36 + d], [cx + k * 39, 66 - l], [cx + k * 30, 60 + d], [cx + k * 22, 68], [cx + k * 12, 64]], (x, y) => lit((Math.floor(Math.abs(x - cx) * 1.1 - y * 0.3) % 7 + 7) % 7 === 0 ? dark : web, t)); limb(q, [[cx + k * 10, 48 + d], [cx + k * 27, 38 + d]], 8, brass(cx + k * 18, 43 + d, 14, 6, t), 6); limb(q, [[cx + k * 27, 38 + d], [cx + k * 38, 71 - l]], 6.5, lit(gold, t), 5); hook(q, cx + k * 38, 73 - l, back ? k : -k, t) }) } }
    const hind = () => { for (const k of [-1, 1]) { const l = k * s < 0 ? 3 : 0; before(p, q => { limb(q, [[cx + k * 9, 60 + d], [cx + k * 13, 69], [cx + k * 11, 77 - l]], 9, lit(gold, 0.72), 6); q.rect(cx + k * 11 - 5, 78 - l, 10, 4, leather) }) } }
    const beast = () => before(p, q => { q.ellipse(cx, 55 + d, 15, 14, brass(cx, 55 + d, 15, 14)); if (back) for (const v of [48, 54, 60]) { q.line(cx - 9, v + d, cx, v + 3 + d, dark); q.line(cx + 9, v + d, cx, v + 3 + d, dark) } })
    const rider = () => {
      const y = 14 + d
      before(p, q => { q.poly([[cx - 10, 24 + d], [cx + 10, 24 + d], [cx + 14, 44 + d], [cx + 10, 49 + d + s], [cx + 4, 46 + d], [cx - 4, 49 + d - s], [cx - 10, 46 + d], [cx - 14, 44 + d]], strands(() => pelt)) })
      if (back) { before(p, q => face(q, cx, y)); return }
      for (const k of [-1, 1]) before(p, q => { limb(q, [[cx + k * 4, 41 + d], [cx + k * 13, 44 + d], [cx + k * 15, 52 + d]], 8, k > 0 ? lit(red, 0.8) : red, 7); q.rect(cx + k * 15 - 4, 54 + d, 8, 5, leather) })
      before(p, q => { q.poly([[cx - 8, 24 + d], [cx + 8, 24 + d], [cx + 7, 38 + d], [cx - 7, 38 + d]], slab(leather, cx - 8, 16)); q.rect(cx - 3, 23 + d, 6, 3, skin); q.line(cx - 7, 25 + d, cx + 5, 33 + d, lit(leather, 1.5)); q.line(cx + 6, 25 + d, cx - 6, 33 + d, lit(leather, 1.5)); q.rect(cx - 7, 36 + d, 14, 2, hi); q.poly([[cx - 7, 38 + d], [cx + 7, 38 + d], [cx + 8, 46 + d], [cx, 48 + d], [cx - 8, 46 + d]], slab(red, cx - 8, 16)) })
      // One arm straight down to the reins, the other fist on her hip.
      before(p, q => { limb(q, [[cx - 10, 27 + d], [cx - 12, 35 + d], [cx - 10, 42 + d]], 5.4, skin, 4.6); q.rect(cx - 14, 30 + d, 5, 2, leather); bar(q, [cx - 12, 36 + d], [cx - 11, 41 + d], 5.4, leather) })
      before(p, q => { limb(q, [[cx + 10, 27 + d], [cx + 15, 33 + d], [cx + 8, 38 + d]], 5.4, lit(skin, 0.9), 4.6); q.rect(cx + 10, 29 + d, 5, 2, leather); bar(q, [cx + 14, 35 + d], [cx + 10, 37 + d], 5.4, leather) })
      before(p, q => face(q, cx, y))
    }
    const hy = 55 + d
    const head = () => before(p, q => {
      horns(q, [[[cx - 5, hy - 5], [cx - 11, hy - 9], [cx - 9, hy - 17]], [[cx, hy - 6], [cx, hy - 12], [cx - 1, hy - 17]], [[cx + 5, hy - 5], [cx + 11, hy - 9], [cx + 9, hy - 17]]])
      if (back) { q.ellipse(cx, hy, 8, 8, gold); return }
      q.poly([[cx - 9, hy - 3], [cx - 5, hy - 8], [cx + 5, hy - 8], [cx + 9, hy - 3], [cx + 8, hy + 5], [cx + 5, hy + 16], [cx - 5, hy + 16], [cx - 8, hy + 5]], brass(cx, hy + 3, 10, 13)); q.line(cx, hy - 6, cx, hy + 6, hi)
      for (const k of [-1, 1]) { q.poly([[cx + k * 2, hy + 2], [cx + k * 8, hy - 2], [cx + k * 8, hy + 2], [cx + k * 4, hy + 4]], INK); q.rect(cx + k * 5.5 - 1.5, hy, 3, 2, coal); q.set(cx + k * 5.5 - 0.5, hy, hex('#ffe08a')); q.rect(cx + k * 3 - 1, hy + 11, 2, 1, INK) } q.rect(cx - 5, hy + 13, 10, 1, dark)
    })
    if (back) { arms(); beast(); rider(); hind(); before(p, q => coil(q, [[cx, 56 + d, 7], [cx - 3 * s, 64, 5.5], [cx - 6 - s * 2, 72, 4], [cx + 2 - s * 4, 79, 1.5]], (v, t) => (t % 5 < 1 || v < -0.5 ? dark : v > 0.55 ? hi : gold))) } else { hind(); beast(); arms(); rider(); head() }
  }, spark(p, view, step) {
    if (view === 'back') return
    for (let i = 0; i < 5; i++) { const x = view === 'side' ? 84 + ((i * 5) % 11) : 42 + ((i * 7) % 18), y = (view === 'side' ? 44 : 50) - ((i * 5 + step * 4) % 16); p.set(x, y, i % 2 ? hex('#ffb347') : hex('#ff7a2a')) }
  } },

  /** A bald dead man, grey as ash, with blank white eyes and a beard to his belt, in rags and mail and a great round buckle; one clawed hand calls, the other has a staff crowned with rune stones, and green ice comes up where he goes. */
  draugrNecromancer: { w: 80, h: 76, body: 45, glow: 0.04, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, X = (u: number) => 40 + e * u, s = legs(step), d = sink(step), foot = 74, sway = [0, 1.5, 0, -1.5][step % 4]
    const ash = hex('#b9b5a3'), grey = hex('#7f7c70'), beard = hex('#ece8da'), rag = hex('#5b4230'), rust = hex('#94552f'), pit = hex('#2e211c'), cloth = hex('#a87f55'), brass = hex('#d9a24c'), stone = hex('#8f7f6a'), rune = hex('#7df0cf'), wood = hex('#7a4e2c')
    const P = (q: Pixels, pts: Pt[], f: Fill) => q.poly(pts.map(([u, v]) => [X(u), v] as Pt), f)
    const staff = () => before(p, q => {
      const a: Pt = [X(21) + e * s * 0.5, foot - 1], b: Pt = [X(side ? 26 : 27), 18]; bar(q, a, b, 3.4, (x, y) => ((x + y) % 6 < 2 ? lit(wood, 0.75) : wood), 4.4)
      for (const [u, v, r] of [[-5, -4, 0], [1, -9, 1], [6, -2, 0]]) { const x = b[0] + e * u, y = b[1] + v; q.poly([[x - 3, y - 5], [x + 1, y - 6], [x + 4, y - 3], [x + 3, y + 6], [x - 2, y + 7], [x - 4, y + 2]], (k, m) => (k < x - 2 ? lit(stone, 1.25) : k > x + 2 ? lit(stone, 0.7) : m > y + 5 ? lit(stone, 0.8) : stone)); q.rect(x - 1, y - 3, 1, 7, rune); if (r) { q.line(x - 1, y, x + 1, y - 2, rune); q.line(x - 1, y, x - 3, y - 2, rune) } else { q.line(x - 1, y - 3, x + 1, y - 1, rune); q.line(x - 1, y - 3, x - 3, y - 1, rune) } }
      q.rect(b[0] - 3, b[1] + 5, 7, 3, rust)
    })
    const wraps = (q: Pixels, at: Pt[], t = 1) => limb(q, at, 6, (x, y) => lit(((Math.floor(x + y * 1.5) % 4) + 4) % 4 === 0 ? pit : rust, t), 5)
    const hand = (q: Pixels, x: number, y: number, k: number) => { q.ellipse(x, y, 3.4, 3.4, ash); const c = step % 2; for (const [u, v] of [[-6, -3], [-3, -8 - c], [1, -9 + c], [5, -7 - c]]) { limb(q, [[x + k * u * 0.4, y - 1], [x + k * u, y + v]], 2, lit(ash, 1.1), 1.4); q.rect(x + k * u - 0.5, y + v - 2, 1, 2, pit) } limb(q, [[x + k * 2, y + 1], [x + k * 7, y]], 2, ash, 1.4) }
    const robe = (q: Pixels, half: number) => {
      const f: Fill = (x, y) => { const k = ((Math.floor(x + (y - 44) * 0.18 * Math.sign(x - 40)) % 7) + 7) % 7; return k === 0 ? pit : k < 3 ? lit(rag, 1.25) : k === 6 ? lit(rag, 0.72) : rag }, n = 7, pts: Pt[] = [[40 - half * 0.55, 42 + d], [40 + half * 0.55, 42 + d]]
      for (let i = 0; i <= n * 2; i++) { const t = 1 - i / n; pts.push([40 + half * t + sway * (i % 2 ? 0.5 : 1.4), (i % 2 ? foot - 8 : foot - (i % 4 ? 0 : 3)) - (Math.abs(t) > 0.9 ? 3 : 0)]) } q.poly(pts, f)
    }
    for (const k of [-1, 1]) { const l = k * s > 0 ? 3 : 0, x = side ? 40 + k * s * 5 : 40 + k * 6; before(p, q => { bar(q, [side ? 40 : x, 56], [x, foot - 3 - l], 5, grey); q.poly([[x - 4, foot + 1 - l], [x - 3, foot - 4 - l], [x + 3, foot - 4 - l], [x + (side ? 8 : 4), foot + 1 - l]], lit(ash, k > 0 ? 0.8 : 1)); q.rect(x - 3, foot - 6 - l, 6, 2, rust) }) }
    if (side) {
      staff()
      before(p, q => { wraps(q, [[43, 31 + d], [52, 40 + d], [60, 42 + d]], 0.75); q.ellipse(63, 42 + d, 3.4, 3.2, lit(ash, 0.85)); q.rect(62, 41 + d, 4, 1, grey) })
      before(p, q => robe(q, 14))
      before(p, q => { q.poly([[32, 26 + d], [40, 22 + d], [47, 26 + d], [48, 44 + d], [33, 44 + d]], (x, y) => ((y - d) % 4 < 1 ? pit : x < 36 ? lit(rust, 0.75) : (Math.floor(x / 2) + y) % 3 === 0 ? brass : rust)); q.rect(32, 42 + d, 17, 3, pit); q.ellipse(46, 44 + d, 4, 4, brass); q.ellipse(46, 44 + d, 2, 2, rune) })
      before(p, q => q.poly([[30, 24 + d], [39, 21 + d], [42, 28 + d], [36, 36 + d], [34, 54 + sway], [30, 47], [26, 55 + sway], [28, 36 + d]], (x, y) => ((x + y) % 7 < 2 ? lit(cloth, 0.62) : lit(cloth, 0.8))))
      before(p, q => { q.ellipse(42, 13 + d, 7.5, 8, ball(ash, 42, 13 + d, 7.5, 8)); q.rect(47, 14 + d, 4, 3, ash); q.rect(46, 11 + d, 4, 3, pit); q.rect(47, 12 + d, 2, 2, WHITE); q.rect(45, 9 + d, 5, 2, grey); q.rect(39, 13 + d, 3, 4, lit(ash, 0.75)); q.line(37, 8 + d, 41, 7 + d, lit(ash, 0.75)) })
      before(p, q => q.poly([[41, 18 + d], [51, 17 + d], [54, 24 + d], [52, 33 + d], [50 + sway, 39 + d], [47, 33 + d], [43, 28 + d]], (x, y) => ((Math.floor(x + y * 0.3) % 3) === 0 ? lit(beard, 0.74) : beard)))
      before(p, q => { q.poly([[36, 29 + d], [26, 33 + d], [22, 37 + d], [24, 45 + sway + d], [28, 39 + d], [31, 47 - sway + d], [35, 37 + d]], (x, y) => ((x + y) % 6 < 2 ? lit(cloth, 0.6) : lit(cloth, 0.95))); q.ellipse(36, 28 + d, 4.6, 4.6, ball(ash, 36, 28 + d, 4.6, 4.6)); wraps(q, [[33, 31 + d], [24, 33 + d], [20, 20 + d + sway * 0.5]]); hand(q, 20, 16 + d + sway * 0.5, 1) })
      return
    }
    const call = () => before(p, q => { q.ellipse(X(-11), 27 + d, 5, 4.6, ball(ash, X(-11), 27 + d, 5, 4.6)); P(q, [[-13, 29 + d], [-22, 30 + d], [-24, 35 + d], [-21, 43 + sway + d], [-18, 37 + d], [-15, 45 - sway + d], [-12, 36 + d]], (x, y) => ((x + y) % 6 < 2 ? lit(cloth, 0.6) : lit(cloth, 0.85))); wraps(q, [[X(-15), 29 + d], [X(-25), 30 + d], [X(-27), 18 + d + sway * 0.5]]); hand(q, X(-27), 14 + d + sway * 0.5, -e) })
    const hold = () => before(p, q => { q.ellipse(X(11), 28 + d, 4.6, 4.6, ball(lit(ash, 0.9), X(11), 28 + d, 4.6, 4.6)); wraps(q, [[X(12), 31 + d], [X(16), 41 + d], [X(24), 42 + d]], 0.85); q.ellipse(X(24.5), 42 + d, 3.4, 3.4, lit(ash, 0.9)); for (const v of [0, 2]) q.rect(X(24.5) - 3, 40 + v + d, 6, 1, grey) })
    const body = () => {
      before(p, q => robe(q, 19))
      before(p, q => {
        P(q, [[-12, 25 + d], [-4, 22 + d], [5, 22 + d], [12, 26 + d], [10, 45 + d], [-9, 45 + d]], (x, y) => { const k = Math.floor(y + Math.abs(x - 40) * 0.3 - d) % 4; return back ? (k === 0 ? pit : lit(rag, 1.15)) : k === 0 ? pit : (Math.floor(x / 2) + Math.floor(y / 2)) % 4 === 0 ? brass : rust })
        q.rect(30, 42 + d, 20, 3, pit); if (back) { P(q, [[-13, 24 + d], [4, 21 + d], [12, 27 + d], [6, 36 + d], [9, 58 + sway], [2, 50], [-3, 62 + sway], [-7, 50], [-13, 57 + sway]], (x, y) => ((Math.floor(x + Math.sin(y * 0.25) * 1.5) % 5) === 0 ? lit(cloth, 0.6) : lit(cloth, 0.78))); return }
        for (let i = 0; i < 7; i++) q.rect(42 + i * 2, 45 + Math.sin(i * 0.52) * 4 + d, 1, 2, i % 2 ? brass : lit(brass, 1.3)); q.ellipse(37, 44 + d, 5, 5, brass); q.ellipse(37, 44 + d, 3.4, 3.4, hex('#1f4a46')); q.rect(35, 42 + d, 2, 2, rune); P(q, [[-12, 26 + d], [-8, 23 + d], [-4, 32 + d], [-10, 40 + d]], lit(cloth, 0.75))
      })
    }
    const skull = () => {
      const x = 40, y = 13 + d
      before(p, q => {
        q.rect(x - 8, y, 2, 4, grey); q.rect(x + 6, y, 2, 4, grey); q.ellipse(x, y, 7.2, 8.6, ball(ash, x, y, 7.2, 8.6)); q.line(x - 3, y - 6, x + 1, y - 5, lit(ash, 0.72)); if (back) { q.rect(x - 6, y + 5, 12, 2, lit(beard, 0.8)); return }
        for (const k of [-1, 1]) { const c = x - 0.5 + k * 3.5; q.rect(c - 1.5, y - 1, 4, 3, pit); q.rect(c - 0.5, y, 2, 2, WHITE); bar(q, [x + k, y - 0.5], [x + k * 6.5, y - 3], 2, grey) } q.rect(x - 1, y + 1, 2, 4, lit(ash, 0.82))
      })
      if (!back) before(p, q => { q.poly([[x - 7, y + 4], [x - 3, y + 6], [x + 3, y + 6], [x + 7, y + 4], [x + 8, y + 12], [x + 5, y + 20], [x + 3 + sway, y + 27], [x + 1, y + 22], [x - 2 + sway, y + 25], [x - 5, y + 19], [x - 8, y + 12]], (u, v) => ((Math.floor(u + Math.sin(v * 0.4)) % 3) === 0 ? lit(beard, 0.74) : beard)); q.rect(x - 2, y + 7, 4, 1, pit) })
    }
    if (back) { call(); staff(); hold(); body(); skull() } else { body(); skull(); staff(); hold(); call() }
  }, spark(p, view, step) {
    const e = view === 'back' ? -1 : 1, X = (u: number) => 40 + e * u, teal = hex('#4fd0b4'), pale = hex('#c8fff0')
    for (const [u, h, k] of [[-31, 9, 0], [-25, 14, 1], [-20, 6, 2], [14, 7, 3], [30, 12, 1], [34, 7, 2]]) { const t = h * (0.55 + 0.45 * Math.abs(Math.sin((step + k) * Math.PI / 4))), x = X(u); p.poly([[x - 3, 75], [x - 0.5, 75 - t], [x + 3, 75]], a => (a < x - 1 ? pale : teal)) }
    for (let i = 0; i < 6; i++) { const x = X((view === 'side' ? -20 : -27) + Math.cos(i * 1.05 + step * 0.7) * 9), y = 12 + Math.sin(i * 1.05 + step * 0.7) * 9; if (!p.solid(Math.floor(x), Math.floor(y))) p.set(x, y, i % 2 ? pale : teal) }
  } },

  /** A wolf as large as a hill: a black mane going to white behind, coals for eyes, beaded braids under the jaw, old arrows it never noticed in its back, and knots of colored light about all four legs. */
  sarulfRealmEater: { w: 108, h: 80, body: 35, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', s = legs(step), d = sink(step), foot = 78
    const coal = hex('#3b3f4c'), night = hex('#23242e'), smoke = hex('#7b8390'), snow = hex('#c9d2d8'), ember = hex('#ff7a1c'), hot = hex('#ffe27a'), bead = hex('#e0ad45'), shaft = hex('#9c7048')
    const arrow = (q: Pixels, x: number, y: number, u: number, v: number) => { q.line(x, y, x + u, y + v, shaft, 1); for (const k of [0, 0.16, 0.32]) { const a = x + u * (1 - k), b = y + v * (1 - k), c = k === 0.16 ? hex('#e8ebef') : hex('#c23f4a'); q.rect(a - 1, b, 1, 1, c); q.rect(a + 1, b, 1, 1, c) } }
    // Bands of light woven round a leg, sunset colors from the top down.
    const knots = (x0: number, t: number): ((x: number, y: number) => RGB | null) => (x, y) => { const k = Math.sin((y + step) * 1.05) * 2.6, u = x - x0; return Math.abs(u - k) < 1.1 || Math.abs(u + k) < 1.1 ? lit([hex('#ff8f6b'), hex('#ffc14a'), hex('#d8e85c'), hex('#67dca0')][((Math.floor((y - 55) / 5) % 4) + 4) % 4], t) : null }
    const leg = (q: Pixels, top: Pt, knee: Pt, x: number, lift: number, c: RGB, wide: number, t = 1) => {
      const y = foot - lift; limb(q, [top, knee], wide, strands(() => c), wide * 0.7); const a: Pt = [x, y - 4], n = Math.hypot(a[0] - knee[0], a[1] - knee[1])
      limb(q, [knee, a], wide * 0.7, lit(c, 0.85), 6)
      for (let i = 1; i < n - 1; i++) { const m = knee[0] + ((a[0] - knee[0]) * i) / n, h = knee[1] + ((a[1] - knee[1]) * i) / n, g = knots(m, t); for (let u = -4; u <= 4; u++) { const f = g(m + u, h); if (f && q.solid(Math.floor(m + u), Math.floor(h))) q.set(m + u, h, f) } }
      const w = side ? 1.5 : 0; q.ellipse(x + w, y - 2, 6, 3.4, lit(night, t * 1.1)); q.rect(x + w - 5, y, 11, 1, lit(night, t * 1.1)); for (const u of [-3, 1, 4]) q.rect(x + w + u, y, 1, 1, snow)
    }
    const braid = (q: Pixels, x: number, y: number, long: number, sw: number) => { for (let i = 0; i < long; i++) { const u = x + (sw * i) / long; q.rect(u - 1, y + i, 3, 1, i % 3 === 2 ? night : lit(coal, 0.95)) } q.rect(x + sw * 0.5 - 1, y + Math.floor(long * 0.5), 3, 1, bead); q.rect(x + sw - 1, y + long, 3, 2, bead); q.rect(x + sw, y + long + 2, 1, 2, night) }
    if (side) {
      const coat = (x: number, y: number): RGB => { const t = (x - 24) / 36 + (y - 36) / 90; return t < 0.12 ? snow : t < 0.34 ? mix(snow, smoke, 0.5) : t < 0.6 ? smoke : t < 0.85 ? mix(smoke, coal, 0.55) : coal }
      before(p, q => { const x = 30 - s * 6; leg(q, [30, 46 + d], [x + 5, 58], x, s > 0 ? 3 : 0, mix(smoke, coal, 0.3), 11, 0.75) }); before(p, q => { const x = 68 + s * 7; leg(q, [64, 46 + d], [x, 58 - (s < 0 ? 2 : 0)], x, s < 0 ? 4 : 0, lit(coal, 0.85), 11, 0.75) })
      before(p, q => { for (let i = 0; i < 7; i++) { const t = i / 6; fur(q, 20 - t * 12, 40 + t * 16 + d + s * t * 3, 5 - Math.abs(t - 0.5) * 3, 5.5 - Math.abs(t - 0.5) * 3, strands(() => (t > 0.75 ? smoke : snow)), 2.5, 8, i) } })
      before(p, q => { const x = 22 + s * 6; leg(q, [27, 46 + d], [x + 6, 60], x, s < 0 ? 3 : 0, snow, 14) })
      before(p, q => fur(q, 40, 37 + d, 25, 14, strands(coat), 3.5, 30)); before(p, q => { const x = 60 - s * 7; leg(q, [60, 46 + d], [x + 1, 58 - (s > 0 ? 2 : 0)], x, s > 0 ? 4 : 0, mix(coal, smoke, 0.25), 13) })
      for (const [x, y, u, v] of [[36, 24, -5, -12], [48, 18, -8, -10], [57, 15, -3, -12], [66, 15, 4, -11], [27, 27, -8, -8]]) arrow(p, x, y + d, u, v)
      before(p, q => { fur(q, 64, 33 + d, 19, 17, strands((x, y) => (x + y * 0.5 < 68 ? mix(coal, smoke, 0.5) : coal)), 5.5, 26, step * 0.5) })
      const x = 84, y = 36 + d
      for (const [u, v, l] of [[-16, 11, 11], [-10, 13, 13], [-4, 12, 9]]) before(p, q => braid(q, x + u, y + v, l, s * 2))
      before(p, q => {
        q.poly([[x - 6, y - 7], [x - 7, y - 17], [x, y - 9]], night); q.poly([[x - 1, y - 7], [x + 1, y - 17], [x + 5, y - 7]], lit(coal, 1.1)); q.poly([[x + 1, y - 9], [x + 1.5, y - 14], [x + 3, y - 8]], hex('#8a6a70'))
        fur(q, x - 3, y + 1, 9, 9, strands(() => coal), 3, 13); q.poly([[x - 4, y - 8], [x + 5, y - 7], [x + 10, y], [x + 20, y + 3], [x + 21, y + 7], [x + 18, y + 10], [x + 4, y + 11], [x - 5, y + 8]], (a, b) => (b > y + 7 ? night : (Math.floor(a) + Math.floor(b) * 2) % 7 === 0 || b < y - 3 - (a - x) * 0.3 ? mix(coal, smoke, 0.35) : mix(coal, smoke, 0.14)))
        q.rect(x + 18, y + 2, 4, 3, INK); q.line(x + 7, y + 8, x + 19, y + 8, INK); for (const u of [10, 14, 17]) q.rect(x + u, y + 8, 1, 2, WHITE); q.poly([[x + 3, y - 2], [x + 10, y + 1], [x + 9, y + 4], [x + 4, y + 2]], INK); q.rect(x + 5, y, 4, 2, ember); q.rect(x + 7, y, 1, 2, hot)
      })
      return
    }
    const cx = 54
    if (back) {
      for (const k of [-1, 1]) before(p, q => leg(q, [cx + k * 12, 46 + d], [cx + k * 13, 58], cx + k * 13, k * s < 0 ? 3 : 0, coal, 10, 0.75))
      before(p, q => { for (const k of [-1, 1]) { q.poly([[cx + k * 5, 14 + d], [cx + k * 12, 3 + d], [cx + k * 14, 16 + d]], night) } fur(q, cx, 31 + d, 25, 21, strands((_, y) => (y < 26 + d ? coal : mix(coal, smoke, 0.5))), 5.5, 30, step * 0.5) })
      for (const [x, y, u, v] of [[-14, 19, -7, -11], [-4, 14, -2, -11], [8, 17, 5, -12], [17, 25, 10, -9]]) arrow(p, cx + x, y + d, u, v)
      for (const k of [-1, 1]) before(p, q => leg(q, [cx + k * 11, 52 + d], [cx + k * 11, 60], cx + k * 11, k * s > 0 ? 3 : 0, snow, 15))
      before(p, q => fur(q, cx, 42 + d, 19, 16, strands((_, y) => (y < 33 + d ? smoke : y < 39 + d ? mix(snow, smoke, 0.5) : snow)), 3.5, 24))
      before(p, q => { for (let i = 0; i < 6; i++) { const t = i / 5; fur(q, cx + s * t * 5, 40 + t * 22 + d, 5.5 - Math.abs(t - 0.5) * 3, 5, strands(() => (t > 0.75 ? smoke : lit(snow, 1.1))), 2.5, 8, i) } }); return
    }
    for (const k of [-1, 1]) before(p, q => leg(q, [cx + k * 15, 46 + d], [cx + k * 17, 58], cx + k * 17, k * s > 0 ? 3 : 0, mix(snow, smoke, 0.4), 10, 0.75))
    before(p, q => fur(q, cx, 33 + d, 23, 16, strands(() => smoke), 4, 24))
    for (const k of [-1, 1]) before(p, q => leg(q, [cx + k * 9, 48 + d], [cx + k * 9, 57 - (k * s < 0 ? 2 : 0)], cx + k * 9, k * s < 0 ? 4 : 0, mix(coal, smoke, 0.25), 12))
    for (const [x, y, u, v] of [[-15, 17, -7, -9], [-5, 11, -3, -9], [13, 14, 4, -11], [19, 20, 9, -9]]) arrow(p, cx + x, y + d, u, v)
    before(p, q => fur(q, cx, 31 + d, 24, 20, strands((x, y) => (Math.hypot(x - cx, y - 34 - d) > 20 ? mix(coal, smoke, 0.45) : coal)), 5.5, 30, step * 0.5))
    const y = 36 + d
    for (const [u, v, l] of [[-15, 8, 9], [-9, 12, 11], [9, 12, 11], [15, 8, 9]]) before(p, q => braid(q, cx + u, y + v, l, s * 1.5))
    before(p, q => {
      for (const k of [-1, 1]) { q.poly([[cx + k * 3, y - 9], [cx + k * 11, y - 21], [cx + k * 12, y - 6]], night); q.poly([[cx + k * 7, y - 10], [cx + k * 10, y - 17], [cx + k * 10.5, y - 8]], hex('#8a6a70')) }
      fur(q, cx, y, 12, 10, strands(() => lit(coal, 0.9)), 3.5, 14); q.poly([[cx - 9, y - 7], [cx + 9, y - 7], [cx + 10, y + 2], [cx + 6, y + 7], [cx + 5, y + 16], [cx - 5, y + 16], [cx - 6, y + 7], [cx - 10, y + 2]], (a, b) => (b < y - 5 + Math.abs(a - cx) * 0.3 ? mix(coal, smoke, 0.35) : a > cx + 5 ? night : mix(coal, smoke, 0.14))); q.poly([[cx - 1, y - 7], [cx + 1, y - 7], [cx + 2.5, y + 9], [cx - 2.5, y + 9]], mix(coal, smoke, 0.45))
      q.rect(cx - 3, y + 8, 6, 4, INK); q.rect(cx - 2, y + 8, 2, 1, smoke); q.rect(cx - 0.5, y + 12, 1, 2, INK); q.rect(cx - 5, y + 14, 10, 1, INK); q.rect(cx - 4, y + 14, 1, 2, WHITE); q.rect(cx + 3, y + 14, 1, 2, WHITE)
      for (const k of [-1, 1]) { q.poly([[cx + k * 2, y + 3], [cx + k * 9, y - 2], [cx + k * 9, y + 2], [cx + k * 5, y + 4]], INK); q.rect(cx - 0.5 + k * 6 - 1, y + 0, 3, 2, ember); q.rect(cx - 0.5 + k * 6, y, 1, 2, hot) }
    })
  }, spark(p, view, step) {
    if (view === 'back') return
    // The eyes trail a little light as it turns its head.
    const c = hex('#ff9a3c'); if (view === 'side') { p.set(88 - step % 2, 35 + sink(step), c); p.set(86 - step % 2, 34 + sink(step), hex('#c9501c')) } else for (const k of [-1, 1]) { p.set(53.5 + k * 9, 34 + sink(step) - step % 2, c); p.set(53.5 + k * 11, 33 + sink(step) - step % 2, hex('#c9501c')) }
  } },
} satisfies Record<string, Beast>
