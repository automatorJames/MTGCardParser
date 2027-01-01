import { hex, lit, type Pixels, type RGB } from '../pixels.ts'
import { type Beast, EMBER, FLAME, GOLD, INK, legs, orb, sink, WHITE } from './tools.ts'

type At = [number, number]
type Knot = [number, number, number]

/** A smooth line through the knots, a point for about every half pixel. */
const trail = (knots: Knot[]): Knot[] => {
  const out: Knot[] = []
  for (let i = 0; i + 1 < knots.length; i++) {
    const a = knots[i - 1] ?? knots[i], b = knots[i], c = knots[i + 1], d = knots[i + 2] ?? c, n = Math.max(2, Math.ceil(Math.hypot(c[0] - b[0], c[1] - b[1]) * 1.6))
    const at = (k: 0 | 1 | 2, t: number) => 0.5 * (2 * b[k] + (c[k] - a[k]) * t + (2 * a[k] - 5 * b[k] + 4 * c[k] - d[k]) * t * t + (3 * b[k] - a[k] - 3 * c[k] + d[k]) * t * t * t)
    for (let j = 0; j < n; j++) out.push([at(0, j / n), at(1, j / n), Math.max(0.5, at(2, j / n))])
  }
  out.push(knots[knots.length - 1])
  return out
}
/** Something round and long (a neck, a tail, a limb) along the knots. Its ink is told how far along it is in pixels, how far across from -1 to 1 (below is 1 where it runs to the right), how far from the light, and how far along from 0 to 1. */
const tube = (p: Pixels, knots: Knot[], ink: (s: number, u: number, l: number, t: number, x: number, y: number) => RGB) => {
  const path = trail(knots), near = new Map<number, [number, number, number, number, number]>()
  let s = 0
  path.forEach(([cx, cy, r], i) => {
    const a = path[Math.max(0, i - 1)], b = path[Math.min(path.length - 1, i + 1)], long = Math.hypot(b[0] - a[0], b[1] - a[1]) || 1, tx = (b[0] - a[0]) / long, ty = (b[1] - a[1]) / long
    if (i) s += Math.hypot(cx - a[0], cy - a[1])
    for (let y = Math.floor(cy - r); y <= cy + r; y++) for (let x = Math.floor(cx - r); x <= cx + r; x++) {
      const dx = x + 0.5 - cx, dy = y + 0.5 - cy, d = Math.hypot(dx, dy)
      if (d > Math.max(r, 0.75) || x < 0 || x >= p.w) continue
      const k = y * p.w + x, old = near.get(k)
      if (!old || d / r < old[0]) near.set(k, [d / r, s, (tx * dy - ty * dx) / r, (dx * 0.5 + dy * 0.85) / r, i / (path.length - 1)])
    }
  })
  for (const [k, [, along, u, l, t]] of near) { const x = k % p.w, y = Math.floor(k / p.w); p.set(x, y, ink(along, u, l, t, x, y)) }
}
const tone = (f: RGB, l: number) => (l < -0.42 ? lit(f, 1.2) : l > 0.45 ? lit(f, 0.7) : f)
const plain = (f: RGB) => (_s: number, _u: number, l: number) => tone(f, l)
/** A back of one color and a ribbed belly of another, on the side that `way` says. */
const ribbed = (f: RGB, belly: RGB, way: number, from = 0.1, every = 3) => (s: number, u: number, l: number) => (u * way > from ? (Math.floor(s) % every === 0 ? lit(belly, 0.72) : tone(belly, l)) : tone(f, l))

/** A wing of long feathers that hang from an arm: each has its way to point, in degrees with down at 90, and its length. */
const plumes = (p: Pixels, arm: Knot[], n: number, aim: (t: number) => At, ink: (k: number, i: number) => RGB, wide = 2) => {
  const path = trail(arm)
  for (let i = 0; i < n; i++) {
    const t = i / (n - 1), [x, y] = path[Math.round(t * (path.length - 1))], [way, long] = aim(t), a = way * Math.PI / 180, u = Math.cos(a) * long, v = Math.sin(a) * long
    tube(p, [[x, y, wide * 0.8], [x + u * 0.6, y + v * 0.6, wide], [x + u, y + v, 0.7]], (_s, c, _l, k) => (c > 0.35 ? lit(ink(k, i), 0.7) : ink(k, i)))
  }
}
/** A wing of skin: from the shoulder to the wrist, and from there on ribs to the tips, the last of them nearest to the body. */
const sail = (p: Pixels, root: At, wrist: At, tips: At[], skin: RGB, rib: RGB, thick = 2) => {
  const rim: At[] = [root, wrist]
  tips.forEach((e, i) => { rim.push(e); const n = tips[i + 1]; if (n) rim.push([(e[0] + n[0]) * 0.41 + wrist[0] * 0.18, (e[1] + n[1]) * 0.41 + wrist[1] * 0.18]) })
  const far = Math.max(...tips.map(e => Math.hypot(e[0] - wrist[0], e[1] - wrist[1])))
  p.poly(rim, (x, y) => { const k = Math.hypot(x - wrist[0], y - wrist[1]) / far; return k > 0.72 ? lit(skin, 1.18) : k > 0.38 ? skin : lit(skin, 0.78) })
  for (const e of tips) p.line(wrist[0], wrist[1], e[0], e[1], rib)
  p.line(root[0], root[1], wrist[0], wrist[1], rib, thick); p.line(root[0], root[1] - 1, wrist[0], wrist[1] - 1, lit(rib, 1.25))
}
/** A horn or spine that glows at its end. */
const tine = (p: Pixels, x0: number, y0: number, x1: number, y1: number, dark: RGB, wide = 2) => {
  const n = Math.ceil(Math.max(Math.abs(x1 - x0), Math.abs(y1 - y0)))
  for (let i = 0; i <= n; i++) { const k = i / n, c = k < 0.42 ? dark : k < 0.62 ? hex('#b23a1e') : k < 0.84 ? EMBER : FLAME; for (let w = 0; w < (k > 0.66 ? 1 : wide); w++) p.set(Math.round(x0 + (x1 - x0) * k) + w, Math.round(y0 + (y1 - y0) * k), c) }
}
/** A bolt along the points. */
const bolt = (p: Pixels, pts: At[], wide = 1) => {
  const violet = hex('#c65cff'), hot = hex('#ffe6ff')
  for (let i = 0; i + 1 < pts.length; i++) p.line(pts[i][0] - 1, pts[i][1], pts[i + 1][0] - 1, pts[i + 1][1], violet, wide + 2)
  for (let i = 0; i + 1 < pts.length; i++) p.line(pts[i][0], pts[i][1], pts[i + 1][0], pts[i + 1][1], hot, wide)
}
const claws = (p: Pixels, x: number, y: number, d: number, f: RGB, n = 3) => { for (let i = 0; i < n; i++) p.rect(x + d * i * 2, y, 1, 2, f) }

const FROST = hex('#c9d2e4'), SLATE = hex('#7b88a6'), CRIMSON = hex('#a8222e'), SCARLET = hex('#ff5a34'), PITCH = hex('#2b2c3c')
const ojutaiQuill = (fingers: number) => (k: number, i: number): RGB => (i >= fingers ? (k < 0.5 ? SLATE : k < 0.68 ? CRIMSON : SCARLET) : k < 0.3 ? SLATE : k < 0.82 ? (i % 2 ? CRIMSON : lit(CRIMSON, 0.78)) : hex('#d23a34'))
const ojutaiHead = (p: Pixels, hx: number, hy: number, d: number, face: boolean) => {
  const X = (x: number) => hx + d * x
  for (const [a, b, u, v, e, f] of [[-2, -1, -7, -3, -12, -8], [-1, -2, -4, -6, -7, -13], [1, -3, 0, -8, 0, -14]]) { p.line(X(a), hy + b, X(u), hy + v, PITCH, 2); p.line(X(u), hy + v, X(e), hy + f, PITCH) }
  p.poly([[X(0), hy - 2], [X(3), hy - 11], [X(5), hy - 8], [X(5), hy - 1]], hex('#d8283a')); p.line(X(3), hy - 9, X(3), hy - 3, lit(CRIMSON, 0.7))
  p.line(X(-3), hy + 2, X(-8), hy + 2, PITCH, 1); p.line(X(-3), hy + 3, X(-6), hy + 6, SLATE, 1)
  orb(p, hx, hy, 4, 3.3, FROST)
  p.poly([[X(1), hy - 2], [X(5), hy - 1], [X(8), hy + 3], [X(8), hy + 6], [X(5), hy + 3], [X(1), hy + 3]], PITCH); p.line(X(4), hy - 1, X(7), hy + 2, lit(PITCH, 1.35))
  if (face) { p.rect(X(1) - (d < 0 ? 1 : 0), hy - 1, 2, 2, hex('#ffd0a0')); p.set(X(2), hy - 1, INK); p.line(X(-1), hy + 2, X(3), hy + 2, CRIMSON) }
}

const HIDE = hex('#9a4a2a'), SAGE = hex('#cfc79a'), HORN = hex('#35303f'), COAL = hex('#3a2c30')
/** Atarka's rack: one side of it. */
const rack = (p: Pixels, x: number, y: number, d: number, f: RGB, big = 1) => {
  const X = (u: number) => x + d * u * big, Y = (v: number) => y + v * big
  tube(p, [[X(0), Y(0), 2.2], [X(7), Y(-3), 2.2], [X(12), Y(-9), 1.8], [X(13), Y(-15), 1.2]], plain(f))
  tine(p, X(13), Y(-14), X(9), Y(-24), f, 3); tine(p, X(12), Y(-11), X(20), Y(-20), f, 3); tine(p, X(9), Y(-5), X(20), Y(-10), f, 3); tine(p, X(5), Y(-3), X(5), Y(-13), f, 3); tine(p, X(6), Y(-1), X(16), Y(1), f, 2)
}

const SCALE = hex('#4d564e'), PALE = hex('#8f9a80'), PLUM = hex('#6d4690'), BONE = hex('#2c2a36')
const scaly = (f: RGB) => (_s: number, _u: number, l: number, _t: number, x: number, y: number) => ((x + (y >> 1) * 3) % 5 === 0 && y % 2 === 0 ? lit(tone(f, l), 0.72) : tone(f, l))

const FLARE = hex('#d8502c'), CREAM = hex('#f0c48a'), SOOT = hex('#3b2430')
const regentQuill = (k: number, i: number): RGB => (k < 0.34 ? (i % 2 ? hex('#e8743c') : FLARE) : k < 0.62 ? hex('#a8402c') : SOOT)
const regentHead = (p: Pixels, hx: number, hy: number, d: number, face: boolean) => {
  const X = (x: number) => hx + d * x
  for (const [a, b, u, v] of [[-3, -2, -15, -4], [-3, -3, -14, -10], [-2, -3, -10, -14], [0, -3, -5, -16], [-3, 1, -12, 3]]) { p.line(X(a), hy + b, X((a + u) / 2), hy + (b + v) / 2, SOOT, 3); p.line(X((a + u) / 2), hy + (b + v) / 2, X(u), hy + v, SOOT) }
  p.poly([[X(-3), hy + 1], [X(-9), hy + 9], [X(-5), hy + 7], [X(-3), hy + 10], [X(0), hy + 5]], CREAM); p.line(X(-3), hy + 3, X(-7), hy + 7, lit(CREAM, 0.7))
  orb(p, hx, hy, 5.4, 4.8, FLARE)
  p.poly([[X(-1), hy + 2], [X(5), hy + 4], [X(10), hy + 10], [X(8), hy + 12], [X(2), hy + 9], [X(-3), hy + 5]], lit(FLARE, 0.66))
  if (face) p.poly([[X(3), hy + 3], [X(14), hy + 4], [X(10), hy + 10], [X(5), hy + 5]], hex('#ffd0ff'))
  p.poly([[X(0), hy - 5], [X(6), hy - 4], [X(13), hy], [X(16), hy + 5], [X(15), hy + 8], [X(11), hy + 4], [X(3), hy + 4]], FLARE); p.line(X(1), hy - 4, X(12), hy, lit(FLARE, 1.25)); p.poly([[X(11), hy], [X(13), hy], [X(16), hy + 5], [X(15), hy + 8], [X(13), hy + 4]], SOOT)
  p.poly([[X(6), hy - 3], [X(6), hy - 9], [X(11), hy - 1]], SOOT)
  p.poly([[X(-1), hy - 4], [X(6), hy - 2], [X(5), hy - 1], [X(-1), hy - 1]], SOOT)
  if (face) { p.rect(X(2) - (d < 0 ? 2 : 0), hy - 1, 3, 2, hex('#f2a0ff')); p.rect(X(3), hy - 1, 1, 1, WHITE); for (const u of [6, 9]) p.rect(X(u), hy + 4, 1, 2, WHITE) }
}
/** Violet light among the spines, where nothing else is painted. */
const haze = (p: Pixels, lines: [number, number, number, number][]) => { for (const [x0, y0, x1, y1] of lines) { const n = Math.ceil(Math.hypot(x1 - x0, y1 - y0)); for (let i = 0; i <= n; i++) { const x = x0 + (x1 - x0) * i / n, y = y0 + (y1 - y0) * i / n; for (const u of [0, 1]) if (!p.solid(x + u, y)) p.set(x + u, y, i > n * 0.6 ? hex('#9a3fd0') : hex('#e85cf0')) } } }

const RUST = hex('#a8642e'), BARK = hex('#5e3420'), AMBER = hex('#d79a4c'), GUM = hex('#c98a86'), MAW = hex('#4a1a2c')
const raptorSkin = (f: RGB) => (s: number, _u: number, l: number, _t: number, x: number, y: number) => ((x + y * 2) % 5 === 0 ? lit(tone(f, l), 0.74) : s > 2 && Math.floor(s) % 6 === 0 && l < 0 ? AMBER : tone(f, l))
/** A hand of three long hooked claws. */
const talons = (p: Pixels, x: number, y: number, d: number, f: RGB) => { orb(p, x, y, 2.8, 2.4, f); for (const [u, v, w, z] of [[5, -2, 9, 2], [4, 2, 6, 8], [0, 3, 1, 9]]) { p.line(x, y, x + d * u, y + v, f, 2); p.line(x + d * u, y + v, x + d * w, y + (v + z) / 2 - 1, INK); p.line(x + d * w, y + (v + z) / 2 - 1, x + d * (w - 1), y + z, INK) } }

export const DRAGONSOFTARKIR = {
  /** Upright on its perch and teaching: pale and slender, one hand raised, one wing up and one out, all slate feathers with burning red ends, black horns about a red crest, and a long banded tail. */
  dragonlordOjutai: { w: 92, h: 72, body: 45, flies: true, paint(p, view, step) {
    const b = [0, 5, 2, -1][step % 4], s = legs(step), side = view === 'side', back = view === 'back'
    const neck = (way: number) => (q: number, u: number, l: number) => (!back && u * way > 0.35 ? (Math.floor(q) % 4 === 0 ? lit(CRIMSON, 0.72) : CRIMSON) : tone(FROST, l))
    const banded = (q: number, _u: number, l: number) => tone(Math.floor(q) % 5 < 2 ? SLATE : FROST, l)
    const leg = (x: number, y: number, k: number, f: RGB) => { tube(p, [[x, y, 4], [x + 1, y + 6, 2.6], [x - 1 + k, y + 11, 1.6]], plain(f)); p.rect(x - 3 + k, y + 11, 6, 2, PITCH); for (const u of [-3, 0, 3]) p.rect(x + u + k, y + 12, 1, 3, PITCH) }
    // The short feathers by the body, and the long ones at the hand that stand apart like fingers.
    const wing = (arm: Knot[], from: number, mid: number, to: number, long: number, way: (a: number) => number, f = 1) => {
      plumes(p, arm.map(([x, y]) => [x, y, 1] as Knot), 9, t => [way(from + (mid - from) * t), long * (0.82 + 0.1 * t)], (k, i) => lit(ojutaiQuill(9)(k, i), f), 2.4)
      const [x, y] = arm[2], [u, v] = arm[1]
      plumes(p, [[u * 0.45 + x * 0.55, v * 0.45 + y * 0.55, 1], [x, y, 1]], 6, t => [way(mid + (to - mid) * t), long * (1.1 + 0.12 * Math.sin(t * 3))], (k, i) => lit(ojutaiQuill(0)(k, i), f), 1.9)
      tube(p, arm, plain(lit(SLATE, f)))
    }
    if (side) {
      wing([[50, 37, 3], [60, 24 + b * 0.5, 2], [67, 14 + b, 1.2]], 75, 40, -15, 15, a => a, 0.72)
      tube(p, [[38, 52, 4], [28, 60, 3], [16, 61 + s, 2.3], [7, 55 - s, 1.6], [5, 47 - s * 2, 0.8]], banded)
      leg(44, 54, s * 1.5, lit(SLATE, 0.85)); leg(39, 55, -s * 1.5, FROST)
      tube(p, [[38, 54, 5], [43, 45, 6.6], [48, 37, 6], [52, 29, 3.3], [52, 21, 2.5], [55, 16, 2.3]], neck(1))
      ojutaiHead(p, 57, 18, 1, true)
      tube(p, [[49, 41, 2.2], [59, 44, 1.8], [65, 38, 1.5]], plain(SLATE)); p.rect(63, 35, 5, 3, PITCH); for (const u of [0, 2, 4]) p.line(63 + u, 35, 62 + u * 1.5, 29 + (s && u !== 2 ? 1 : 0), PITCH)
      wing([[44, 39, 4], [33, 26 + b * 0.6, 3], [22, 16 + b, 1.5]], 108, 145, 200, 18, a => a)
      return
    }
    const m = back ? -1 : 1, X = (x: number) => 46 + m * (x - 46), turn = (a: number) => (back ? 180 - a : a)
    const wings = () => {
      wing([[X(41), 39, 4], [X(32), 24 + b * 0.5, 3], [X(25), 11 + b, 1.5]], 118, 148, 204, 17, turn)
      wing([[X(50), 38, 4], [X(62), 29 + b * 0.6, 3], [X(72), 32 + b, 1.5]], 100, 78, 18, 15, turn)
    }
    const tail = () => tube(p, [[X(45), 53, 4.2], [X(37), 60, 3.2], [X(28), 65 + s, 2.6], [X(17), 64 - s, 2], [X(11), 57 - s, 1.5], [X(14), 51 - s, 0.8]], banded)
    if (!back) { wings(); tail() }
    leg(X(41), 54, -s, FROST); leg(X(49), 54, s, lit(FROST, 0.84))
    tube(p, [[X(45), 56, 5.5], [X(44), 47, 6.6], [X(45), 38, 6.2], [X(48), 29, 3.4], [X(47), 21, 2.6], [X(49), 15, 2.3]], back ? (q, u, l) => (Math.abs(u) < 0.2 && Math.floor(q) % 4 < 2 ? SLATE : tone(FROST, l)) : neck(1))
    if (back) { wings(); tail() }
    ojutaiHead(p, X(51), 18, m, !back)
    if (!back) {
      tube(p, [[40, 40, 2.2], [44, 44, 1.9], [37, 46, 1.5]], plain(SLATE)); for (const v of [-1, 1, 3]) p.line(37, 46, 31, 46 + v, PITCH)
      tube(p, [[50, 40, 2.4], [59, 42, 2], [63, 33, 1.6]], plain(lit(FROST, 0.9))); p.rect(61, 29, 5, 3, PITCH); for (const u of [0, 2, 4]) p.line(61 + u, 30, 59 + u * 2, 22 + (s && u !== 2 ? 1 : 0), PITCH)
    }
  } },

  /** A mountain on four legs: a pale, hungry face held low under a great dark rack of horns, brown and shaggy, with spines down its back and a brush at its tail that all glow like embers. */
  dragonlordAtarka: { w: 84, h: 64, body: 40, glow: 0.08, paint(p, view, step) {
    const foot = 62, s = legs(step), dip = sink(step), side = view === 'side', back = view === 'back', b = [0, 2, 0, -2][step % 4], skin = hex('#64504e')
    const furry = (_s: number, _u: number, l: number, _t: number, x: number, y: number) => ((x * 3 + y * 2) % 7 === 0 ? lit(tone(HIDE, l), 0.72) : tone(HIDE, l))
    const limb = (x: number, k: number, f: RGB, wide = 5) => { const up = k > 0 ? 2 : 0; tube(p, [[x, 44, wide + 1.5], [x + (side ? k : 0), 52, wide - 0.5], [x + (side ? k * 2.5 : 0), foot - 3 - up, wide - 1]], (_s, _u, l, t) => tone(t > 0.75 ? lit(f, 0.62) : f, l)); const fx = x + (side ? k * 2.5 : 0); p.rect(fx - wide, foot - 3 - up, wide * 2 + (side ? 2 : 0), 3, lit(f, 0.6)); for (let i = 0; i < 3; i++) p.rect(fx - wide + 1 + i * 4 + (side ? 2 : 0), foot - 1 - up, 2, 2, EMBER) }
    const brush = (x: number, y: number, d: number) => { for (const [u, v] of [[-3, -9], [0, -11], [4, -9], [7, -5], [7, 0]]) tine(p, x, y, x + d * u, y + v + (Math.abs(u) + step) % 2, hex('#b23a1e'), 2) }
    if (side) {
      sail(p, [38, 30], [27, 7 + b], [[7, 6 + b], [3, 18 + b], [9, 29 + b], [22, 36]], lit(skin, 0.75), lit(COAL, 0.9))
      tube(p, [[20, 42, 6], [10, 46, 4], [5, 38 + s, 2.8], [8, 29 + s, 2]], furry); brush(8, 29 + s, -0.7)
      limb(28, -s, lit(HIDE, 0.66)); limb(54, s, lit(HIDE, 0.66))
      for (let i = 0; i < 12; i++) { const y = 36 - Math.sin(i / 11 * 2.4) * 9 + dip; for (const u of [0, 1]) tine(p, 15 + i * 3.8 + u, y, 10 + i * 3.8, y - 13 - (i % 3) * 2, HIDE, 3) }
      tube(p, [[22, 42 + dip, 10], [34, 38 + dip, 12], [48, 36 + dip, 12.5], [58, 38 + dip, 8]], (q, u, l, t, x, y) => (u > 0.22 ? (Math.floor(q) % 4 === 0 ? lit(SAGE, 0.72) : lit(SAGE, 0.9)) : furry(q, u, l, t, x, y)))
      limb(24, s, HIDE, 6); limb(50, -s, HIDE, 6)
      sail(p, [47, 28], [39, 5 + b], [[21, 8 + b], [13, 17 + b], [16, 27 + b], [30, 33]], skin, COAL)
      const hx = 66, hy = 34 + dip
      rack(p, hx - 1, hy - 5, -0.75, lit(HORN, 0.75), 0.95)
      tube(p, [[54, 36 + dip, 9], [61, 35 + dip, 7.5], [hx, hy, 6]], (q, u, l, t, x, y) => (u > 0.1 ? tone(SAGE, l) : furry(q, u, l, t, x, y)))
      p.poly([[hx - 2, hy + 3], [hx + 5, hy + 5], [hx + 12, hy + 10], [hx + 9, hy + 13], [hx, hy + 11]], lit(SAGE, 0.78)); p.poly([[hx + 2, hy + 2], [hx + 14, hy + 4], [hx + 11, hy + 10], [hx + 3, hy + 7]], hex('#6a1a1c'))
      p.poly([[hx - 4, hy - 6], [hx + 5, hy - 6], [hx + 15, hy], [hx + 16, hy + 4], [hx + 3, hy + 4], [hx - 4, hy + 5]], SAGE); p.poly([[hx - 4, hy - 6], [hx + 5, hy - 6], [hx + 15, hy], [hx + 3, hy - 2]], HIDE)
      for (const u of [4, 7, 10, 13]) p.rect(hx + u, hy + 4, 1, 2, WHITE); for (const u of [5, 8]) p.rect(hx + u, hy + 7 + (u > 6 ? 1 : 0), 1, 2, WHITE); p.set(hx + 14, hy + 1, INK)
      p.rect(hx + 3, hy - 3, 3, 2, FLAME); p.set(hx + 5, hy - 2, INK); p.line(hx + 1, hy - 4, hx + 6, hy - 3, INK)
      rack(p, hx, hy - 5, 0.85, HORN, 0.95); rack(p, hx - 3, hy - 4, -0.85, HORN, 0.95); p.ellipse(hx - 4, hy - 1, 4, 3.4, HORN); p.ellipse(hx - 4, hy - 1, 2, 1.6, lit(HORN, 0.55))
      tine(p, hx - 3, hy + 6, hx - 5, hy + 15, HIDE, 2); tine(p, hx - 7, hy + 6, hx - 10, hy + 14, HIDE, 2)
      return
    }
    const cx = 42, hy = 31 + dip
    const wings = () => { for (const d of [-1, 1]) sail(p, [cx + d * 11, 34], [cx + d * 23, 8 + b], [[cx + d * 39, 11 + b], [cx + d * 38, 25 + b], [cx + d * 33, 37 + b], [cx + d * 20, 44]], d < 0 ? skin : lit(skin, 0.85), COAL) }
    const tail = (d: number) => { tube(p, [[cx + d * 10, 48, 5], [cx + d * 22, 54, 3.8], [cx + d * 32, 54 - s, 2.8], [cx + d * 35, 47 - s, 2]], furry); brush(cx + d * 35, 47 - s, d * 0.4) }
    const spines = (top: number) => { for (const [x, h] of [[-13, 9], [-10, 12], [-7, 13], [-4, 17], [-1, 19], [2, 17], [5, 15], [8, 13], [11, 9]]) for (const u of [0, 1]) tine(p, cx + x + u, top + Math.abs(x) * 0.5, cx + x * 1.35, top + Math.abs(x) * 0.5 - h, HIDE, 3) }
    if (!back) {
      wings(); tail(-1); spines(24 + dip)
      limb(cx - 10, -s, lit(HIDE, 0.62), 4); limb(cx + 10, s, lit(HIDE, 0.62), 4)
      tube(p, [[cx, 32 + dip, 13], [cx, 40 + dip, 15]], furry); p.ellipse(cx, 46 + dip, 9, 8, (_x, y) => (y % 3 === 0 ? lit(SAGE, 0.72) : lit(SAGE, 0.88)))
      limb(cx - 13, s, HIDE, 6); limb(cx + 13, -s, lit(HIDE, 0.88), 6)
      for (const d of [-1, 1]) { rack(p, cx + d * 5, hy - 4, d, d < 0 ? HORN : lit(HORN, 0.85)); p.ellipse(cx + d * 9, hy, 4, 3.4, HORN); p.ellipse(cx + d * 9, hy, 2, 1.6, lit(HORN, 0.55)) }
      for (const d of [-1, 1]) { tine(p, cx + d * 8, hy + 5, cx + d * 12, hy + 15, HIDE, 2); tine(p, cx + d * 7, hy + 9, cx + d * 9, hy + 18, HIDE, 2) }
      orb(p, cx, hy, 8.5, 7, SAGE); p.poly([[cx - 8, hy - 2], [cx - 5, hy - 7], [cx + 5, hy - 7], [cx + 8, hy - 2], [cx + 2, hy + 3], [cx - 2, hy + 3]], HIDE)
      p.poly([[cx - 7, hy + 3], [cx + 7, hy + 3], [cx + 7, hy + 10], [cx + 5, hy + 18], [cx - 5, hy + 18], [cx - 7, hy + 10]], lit(SAGE, 0.82)); p.poly([[cx - 6, hy + 8], [cx + 6, hy + 8], [cx + 4, hy + 16], [cx - 4, hy + 16]], hex('#6a1a1c')); p.rect(cx - 2, hy + 13, 4, 2, hex('#b04a4a'))
      p.rect(cx - 6, hy + 3, 12, 6, (x: number) => (x < cx - 2 ? lit(SAGE, 1.15) : x > cx + 2 ? lit(SAGE, 0.85) : SAGE)); p.rect(cx - 4, hy + 6, 2, 1, INK); p.rect(cx + 2, hy + 6, 2, 1, INK)
      for (const u of [-6, -3, 2, 5]) p.rect(cx + u, hy + 9, 1, 3, WHITE); for (const u of [-4, 0, 3]) p.rect(cx + u, hy + 14, 1, 2, WHITE)
      for (const d of [-1, 1]) { const ex = d < 0 ? cx - 6 : cx + 3; p.rect(ex, hy, 3, 2, FLAME); p.rect(d < 0 ? ex + 2 : ex, hy, 1, 2, hex('#c2201e')); p.line(cx + d * 7, hy - 2, cx + d * 2, hy, INK) }
      return
    }
    for (const d of [-1, 1]) rack(p, cx + d * 5, 29 + dip, d, d > 0 ? HORN : lit(HORN, 0.85))
    orb(p, cx, 28 + dip, 8, 7, HIDE); limb(cx - 13, -s, lit(HIDE, 0.7), 5); limb(cx + 13, s, lit(HIDE, 0.6), 5)
    tube(p, [[cx, 34 + dip, 13], [cx, 44 + dip, 15]], furry); wings(); limb(cx - 10, s, HIDE, 6); limb(cx + 10, -s, lit(HIDE, 0.88), 6)
    for (let i = 0; i < 5; i++) for (const d of [-1, 1, 0]) for (const u of [0, 1]) tine(p, cx + d * (4 + i) + u, 29 + i * 6 + Math.abs(d) * 2, cx + d * (7 + i * 1.8), 18 + i * 6 + Math.abs(d) * 3, i % 2 ? lit(HIDE, 0.7) : HIDE, 3)
    tail(1)
  } },

  /** At his ease: a long dark neck and the blunt, flat head of a serpent hung with gold, gold chains and bracelets, and a wing of violet skin held over it all. */
  dragonlordSilumgar: { w: 84, h: 66, body: 42, paint(p, view, step) {
    const s = legs(step), dip = sink(step), side = view === 'side', back = view === 'back', b = [0, 2, 1, -2][step % 4], sway = [0, 1, 0, -1][step % 4], dark = scaly(SCALE), dim = lit(GOLD, 0.72)
    const paw = (x: number, y: number, d: number, f: RGB) => { orb(p, x, y, 5, 2.8, f); claws(p, x + d * 1, y + 1, d, BONE, 3) }
    const rings = (x: number, y: number, w: number) => { for (const v of [0, 2, 5]) { p.rect(x, y + v, w, 1, GOLD); p.rect(x + w - 2, y + v, 2, 1, dim) } }
    if (side) {
      sail(p, [37, 41], [46, 14 + b], [[30, 2 + b], [16, 8 + b], [8, 20 + b], [17, 34 + b]], lit(PLUM, 0.68), BONE)
      tube(p, [[24, 52, 6], [14, 58, 3.4], [7, 57 + sway, 2.2], [3, 49 + sway, 1.2]], dark)
      tube(p, [[46, 50, 4], [52 + s * 2, 57, 3.2], [55 + s * 2, 61, 2.5]], plain(lit(SCALE, 0.66))); paw(57 + s * 2, 61, 1, lit(SCALE, 0.66))
      tube(p, [[22, 51 + dip, 8], [34, 50 + dip, 9], [47, 47 + dip, 9.5], [54, 40, 7.5], [57 + sway, 29, 6], [57 + sway, 19, 5.5], [59 + sway, 12, 5]], (q, u, l, t, x, y) => (u > 0.5 ? (Math.floor(q) % 4 === 0 ? lit(PALE, 0.74) : tone(PALE, l * 0.6)) : dark(q, u, l, t, x, y)))
      tube(p, [[24, 53, 7], [31 - s, 58, 4.4], [25 - s * 2, 61, 2.6]], dark); paw(27 - s * 2, 61, 1, SCALE)
      tube(p, [[46, 46, 6], [45 - s, 54, 4.2], [48 - s * 2, 60, 3.2]], dark); rings(42 - s * 1.5, 52, 8); paw(50 - s * 2, 61, 1, SCALE)
      const hx = 61 + sway, hy = 11
      p.poly([[hx - 7, hy - 3], [hx - 2, hy - 7], [hx + 6, hy - 6], [hx + 14, hy - 1], [hx + 15, hy + 3], [hx + 11, hy + 6], [hx, hy + 8], [hx - 6, hy + 6]], PALE)
      p.poly([[hx - 7, hy - 3], [hx - 2, hy - 7], [hx + 6, hy - 6], [hx + 14, hy - 1], [hx + 15, hy + 1], [hx + 4, hy], [hx - 6, hy + 5]], (x, y) => ((x + y * 2) % 5 === 0 ? lit(SCALE, 0.72) : y < hy - 4 ? lit(SCALE, 1.18) : SCALE)); p.line(hx + 1, hy + 5, hx + 13, hy + 4, BONE); p.set(hx + 13, hy + 1, INK)
      p.rect(hx + 4, hy - 1, 4, 2, hex('#d6f27a')); p.rect(hx + 6, hy - 1, 1, 2, INK); p.line(hx + 3, hy - 2, hx + 8, hy - 1, BONE)
      p.line(hx + 2, hy - 7, hx + 3, hy - 3, GOLD, 2); p.line(hx + 2, hy - 3, hx + 2, hy + 6, GOLD); p.line(hx + 2, hy + 6, hx, hy + 11, GOLD); p.line(hx + 9, hy - 4, hx + 10, hy + 1, GOLD)
      p.line(51 + sway, 25, 62 + sway, 30, GOLD, 1); p.line(50 + sway, 28, 62 + sway, 34, GOLD, 1); p.rect(61 + sway, 34, 3, 4, GOLD); p.rect(62 + sway, 38, 1, 3, dim)
      sail(p, [44, 40], [35, 10 + b], [[14, 4 + b], [5, 17 + b], [7, 31 + b], [20, 43 + b * 0.5], [32, 46]], PLUM, BONE, 3)
      return
    }
    const cx = 40, m = back ? -1 : 1, X = (x: number) => 42 + m * (x - 42), hx = X(cx - 3) + sway, hy = 15
    const wings = () => {
      sail(p, [X(33), 42], [X(22), 24 + b], [[X(7), 22 + b], [X(3), 36 + b], [X(10), 47 + b], [X(24), 52]], lit(PLUM, 0.72), BONE)
      sail(p, [X(46), 40], [X(58), 9 + b], [[X(74), 4 + b], [X(81), 19 + b], [X(79), 34 + b], [X(67), 46 + b * 0.5], [X(52), 49]], PLUM, BONE, 3)
    }
    const tail = () => tube(p, [[X(50), 54, 6], [X(62), 58, 3.6], [X(72), 57 + sway, 2.4], [X(78), 50 + sway, 1.3]], dark)
    const nape = (f: (s: number, u: number, l: number, t: number, x: number, y: number) => RGB) => tube(p, [[X(43), 52 + dip, 12], [X(41), 42 + dip, 9.6], [X(38), 31, 6], [hx, 22, 5.2], [hx, hy, 5.2]], f)
    if (!back) { wings(); tail() }
    tube(p, [[X(52), 50, 7], [X(57), 56, 4], [X(54) + s, 61, 3]], plain(lit(SCALE, 0.7))); paw(X(54) + s, 61, 1, lit(SCALE, 0.7))
    if (back) {
      nape(dark); tube(p, [[X(33), 50, 7], [X(28), 56, 4], [X(30) - s, 61, 3]], dark); paw(X(30) - s, 61, -1, SCALE)
      for (const v of [26, 29]) p.line(hx - 6, v, hx + 6, v, GOLD)
      for (let y = 18; y < 52; y += 4) p.poly([[cx + (hx - cx) * (1 - Math.max(0, y - 24) / 28) - 2 * 1, y + 3], [hx + (X(43) - hx) * Math.max(0, y - 22) / 30 + 0.5, y - 1], [cx + (hx - cx) * (1 - Math.max(0, y - 24) / 28) + 3, y + 3]], BONE)
      const top = (x: number, y: number) => ((x + y * 2) % 5 === 0 ? lit(SCALE, 0.72) : y < hy - 5 ? lit(SCALE, 1.18) : x > hx + 5 ? lit(SCALE, 0.78) : SCALE)
      p.poly([[hx - 11, hy], [hx - 10, hy - 5], [hx - 5, hy - 10], [hx + 5, hy - 10], [hx + 10, hy - 5], [hx + 11, hy], [hx + 6, hy + 5], [hx - 6, hy + 5]], top)
      for (const d of [-1, 1]) { p.line(hx + d * 10, hy - 3, hx + d * 9, hy + 4, d < 0 ? GOLD : dim); p.line(hx + d * 9, hy + 4, hx + d * 7, hy + 11, d < 0 ? GOLD : dim) } p.line(hx - 9, hy - 5, hx, hy - 7, GOLD); p.line(hx, hy - 7, hx + 9, hy - 5, dim)
      wings(); tail()
      return
    }
    nape((q, u, l, t, x, y) => (Math.abs(u) < 0.5 && q > 6 ? (Math.floor(q) % 4 === 0 ? lit(PALE, 0.74) : tone(PALE, l * 0.6)) : dark(q, u, l, t, x, y)))
    p.ellipse(41, 54, 7, 7, (_x, y) => (y % 4 === 0 ? lit(SCALE, 1.05) : y > 57 ? lit(SCALE, 1.1) : lit(PALE, 0.8)))
    tube(p, [[49, 46, 5.5], [54 + s * 0.5, 54, 4], [51, 60 - (s < 0 ? 2 : 0), 3]], plain(lit(SCALE, 1.1))); rings(50, 52, 8); paw(51, 61 - (s < 0 ? 2 : 0), 1, lit(SCALE, 1.1)); p.line(46, 50, 47, 59, BONE); p.line(45, 50, 46, 59, BONE)
    tube(p, [[32, 44, 6.5], [27 - s * 0.5, 53, 4.4], [29, 60 - (s > 0 ? 2 : 0), 3.2]], plain(lit(SCALE, 1.15))); rings(23, 50, 9); paw(29, 61 - (s > 0 ? 2 : 0), -1, lit(SCALE, 1.15))
    for (const [v, w] of [[27, 6], [30, 7], [33, 7]]) { p.line(hx - w, v - 2, hx, v + 1, GOLD); p.line(hx, v + 1, hx + w, v - 2, dim) } p.rect(hx - 2, 35, 4, 4, GOLD); p.rect(hx - 1, 39, 2, 4, dim); p.set(hx - 1, 36, PLUM)
    // The flat head: dark above, pale below, heavy lids, and gold let down from the brow over the cheeks.
    p.poly([[hx - 11, hy + 1], [hx - 10, hy - 5], [hx - 5, hy - 10], [hx + 5, hy - 10], [hx + 10, hy - 5], [hx + 11, hy + 1], [hx + 7, hy + 7], [hx - 7, hy + 7]], (x, y) => ((x + y * 2) % 5 === 0 ? lit(SCALE, 0.72) : y < hy - 6 ? lit(SCALE, 1.2) : x > hx + 6 ? lit(SCALE, 0.78) : SCALE))
    p.poly([[hx - 9, hy + 2], [hx - 4, hy - 4], [hx + 4, hy - 4], [hx + 9, hy + 2], [hx + 8, hy + 7], [hx + 4, hy + 10], [hx - 4, hy + 10], [hx - 8, hy + 7]], (x, y) => (x > hx + 4 || y > hy + 7 ? lit(PALE, 0.78) : x < hx - 4 ? lit(PALE, 1.12) : PALE))
    p.line(hx - 6, hy + 7, hx + 6, hy + 7, BONE); p.line(hx - 9, hy + 4, hx - 6, hy + 7, BONE); p.line(hx + 9, hy + 4, hx + 6, hy + 7, BONE); p.rect(hx - 3, hy + 3, 1, 2, INK); p.rect(hx + 2, hy + 3, 1, 2, INK)
    for (const d of [-1, 1]) {
      const ex = d < 0 ? hx - 7 : hx + 3, g = d < 0 ? GOLD : dim
      p.rect(ex, hy - 1, 4, 2, hex('#d6f27a')); p.rect(ex + 1 + (d < 0 ? 1 : 0), hy - 1, 1, 2, INK); p.rect(ex, hy - 2, 4, 1, BONE); p.set(d < 0 ? ex : ex + 3, hy - 1, BONE)
      p.line(hx + d * 3, hy - 9, hx + d * 4, hy - 4, g); p.line(hx + d * 10, hy - 4, hx + d * 10, hy + 4, g); p.line(hx + d * 10, hy + 4, hx + d * 7, hy + 12, g); p.line(hx + d * 2, hy - 4, hx + d * 2, hy + 1, g)
    }
    p.line(hx - 9, hy - 4, hx, hy - 5, GOLD); p.line(hx, hy - 5, hx + 9, hy - 4, dim)
  } },

  /** A storm with claws: red and orange over a ribbed cream belly, long wings that end in black feathers, legs that hang, and lightning in the black spines of its neck and out of its beak. */
  thunderbreakRegent: { w: 88, h: 64, body: 43, flies: true, glow: 0.1, paint(p, view, step) {
    const b = [0, 5, 1, -3][step % 4], s = legs(step), side = view === 'side', back = view === 'back'
    const body = (way: number, from = 0) => ribbed(FLARE, CREAM, way, from)
    const shank = (x: number, y: number, k: number, d: number, f: RGB) => { tube(p, [[x, y, 5], [x + d * 4, y + 7, 3.2], [x - d * 2 + k, y + 14, 1.8]], plain(f)); tube(p, [[x - d + k, y + 13, 2], [x + d * 2 + k, y + 17, 1.8]], plain(lit(f, 0.8))); for (const u of [-1, 1, 3]) p.rect(x + d * (u + 1) + k, y + 17, 1, 3, SOOT) }
    const spines = (pts: At[], dx: number, dy: number) => pts.forEach(([x, y], i) => p.line(x, y, x + dx, y + dy - (i % 2) * 3, SOOT, 2))
    if (side) {
      plumes(p, [[46, 28, 1], [56, 15 + b * 0.5, 1], [68, 8 + b, 1]], 11, t => [115 - t * 80, 12 + t * 4], (k, i) => lit(regentQuill(k, i), 0.7)); tube(p, [[46, 28, 3], [56, 15 + b * 0.5, 2.2], [68, 8 + b, 1.2]], plain(lit(FLARE, 0.7)))
      tube(p, [[28, 38, 4.5], [18, 44, 3], [10, 44 + s, 2]], body(1, 0.3)); for (const [u, v] of [[-8, -5], [-9, 0], [-7, 5], [-3, 7]]) p.line(10, 44 + s, 10 + u, 44 + s + v, SOOT, 2)
      shank(36, 41, s * 1.5, 1, lit(FLARE, 0.66)); shank(30, 41, -s * 1.5, 1, FLARE)
      spines([[30, 32], [34, 29], [50, 26], [54, 25], [58, 24]], -6, -11)
      tube(p, [[29, 39, 7], [38, 34, 8], [48, 31, 8], [56, 29, 5.5], [62, 27, 4.4], [66, 28, 4]], body(1, 0.05))
      tube(p, [[49, 37, 2.6], [54, 43 + s, 2], [51, 46 + s, 1.6]], plain(FLARE)); claws(p, 50, 47 + s, 1, SOOT); p.poly([[49, 38], [44, 45 + s], [52, 43 + s]], CREAM)
      regentHead(p, 68, 29, 1, true)
      plumes(p, [[46, 28, 1], [36, 14 + b * 0.6, 1], [19, 7 + b, 1]], 14, t => [85 + t * 80, 15 + t * 2], regentQuill, 2.2); tube(p, [[47, 28, 4], [36, 14 + b * 0.6, 3], [19, 7 + b, 1.5]], plain(FLARE))
      return
    }
    const m = back ? -1 : 1, X = (x: number) => 44 + m * (x - 44), turn = (way: number) => (back ? 180 - way : way)
    const wings = () => {
      for (const d of [-1, 1]) {
        plumes(p, [[X(48 + d * 5), 28, 1], [X(46 + d * 18), 17 + b * 0.5, 1], [X(44 + d * 31), 15 + b, 1]], 14, t => [turn(d > 0 ? 97 - t * 62 : 83 + t * 62), 14 + Math.sin(t * 3) * 3 - t * 2], regentQuill, 2.3)
        tube(p, [[X(48 + d * 4), 28, 4], [X(46 + d * 18), 17 + b * 0.5, 3], [X(44 + d * 31), 15 + b, 1.5]], plain(d < 0 ? FLARE : lit(FLARE, 0.88)))
      }
    }
    const tail = () => { tube(p, [[X(53), 42, 4.5], [X(61), 49, 3.2], [X(69), 49 - s, 2.2]], back ? plain(FLARE) : body(1, 0.3)); for (const [u, v] of [[6, -6], [9, -1], [7, 5], [2, 7]]) p.line(X(69), 49 - s, X(69 + u), 49 - s + v, SOOT, 2) }
    if (!back) { wings(); tail() }
    shank(X(55), 40, s, m, lit(FLARE, 0.75)); shank(X(46), 42, -s, m, FLARE)
    if (!back) spines([[34, 18], [38, 17], [42, 18], [46, 20], [50, 24]], 4, -11)
    tube(p, [[X(51), 43, 7.5], [X(49), 35, 8.5], [X(45), 27, 7.5], [X(39), 21, 5], [X(33), 20, 4.4], [X(28), 23, 4]], back ? plain(FLARE) : body(-1, -0.25))
    if (back) { wings(); tail(); spines([[X(34), 18], [X(39), 19], [X(44), 24], [X(47), 30], [X(49), 36]], -1, -8) }
    regentHead(p, X(25), 24, -m, !back)
    if (!back) { for (const [x, k] of [[43, s], [54, -s]]) { tube(p, [[x, 33, 2.6], [x - 4, 38 + k, 2], [x - 2, 41 + k, 1.6]], plain(lit(FLARE, 1.05))); p.poly([[x, 33], [x + 3, 41 + k], [x - 2, 39 + k]], CREAM); claws(p, x - 4, 42 + k, 1, SOOT) } }
  }, spark(p, view, step) {
    const j = step % 2 ? 2 : -1, k = step > 1 ? 2 : 0, side = view === 'side', back = view === 'back', X = (x: number) => (back ? 88 - x : x)
    if (side) {
      haze(p, [[64, 20, 55, 8 + k], [60, 22, 50, 10 + j], [56, 24, 47, 13 + k], [67, 20, 60, 8 + j], [52, 24, 42, 16 + k]])
      bolt(p, [[61, 19], [56, 15 + j], [57, 11], [51, 7 + k]]); bolt(p, [[53, 22], [49 + j, 18], [49, 14], [43, 11 - j]]); bolt(p, [[80, 37], [83, 43], [78 + j, 46], [82, 53], [77, 62]], 2)
    } else {
      haze(p, [[X(29), 15, X(36), 3 + k], [X(33), 15, X(42), 4 + j], [X(38), 15, X(47), 5 + k], [X(43), 17, X(52), 8 + j], [X(26), 15, X(30), 4 + j]])
      bolt(p, [[X(30), 13], [X(35), 10 + j], [X(33), 6], [X(39), 3 + k]]); bolt(p, [[X(41), 15], [X(45 + j), 11], [X(44), 8], [X(51), 4 + k]]); if (!back) bolt(p, [[13, 32], [10, 40], [15 + j, 43], [9, 52], [13 - j, 62]], 2)
    }
  } },

  /** It comes running with its mouth wide open: a brown raptor in a hood of scales and spikes, with a blue tongue, far too long claws, and its striped tail up behind it. */
  deathmistRaptor: { w: 64, h: 60, body: 37, paint(p, view, step) {
    const foot = 58, s = legs(step), dip = sink(step), side = view === 'side', back = view === 'back', skin = raptorSkin(RUST), far = raptorSkin(lit(RUST, 0.68)), wag = [0, 2, 0, -2][step % 4]
    const striped = (q: number, _u: number, l: number) => tone(q > 9 && Math.floor(q) % 6 < 2 ? BARK : RUST, l)
    const shin = (x: number, y: number, k: number, d: number, f: typeof skin, c: RGB) => { const up = k < 0 ? 4 : 0, fx = x + k * (side ? 4 : 1); tube(p, [[x, y, 5.4], [x + d * 3, y + 7 - up * 0.5, 3.8], [fx - d * 2, y + 13 - up, 2.2], [fx, foot - 2 - up, 2]], f); p.rect(fx - 3, foot - 2 - up, 7, 2, c); for (const u of [-3, 0, 3]) p.rect(fx + u + (d > 0 && side ? 1 : 0), foot - 1 - up, 1, 2, INK); p.line(fx + d * 3, foot - 4 - up, fx + d * 5, foot - 6 - up, INK) }
    if (side) {
      tube(p, [[26, 36, 5], [17, 33, 3.6], [9, 24 + wag, 2.4], [5, 12 + wag, 1.3], [7, 5 + wag, 0.7]], striped)
      shin(30, 38, s || 0.4, 1, far, lit(RUST, 0.6)); tube(p, [[40, 32, 2.6], [45, 37 - s, 2], [50, 34 - s, 1.7]], far); talons(p, 50, 34 - s, 1, lit(RUST, 0.75))
      tube(p, [[25, 37 + dip, 6.5], [33, 33 + dip, 7.6], [39, 26 + dip, 7.2], [41, 17 + dip, 6.5]], (q, u, l, t, x, y) => (u > 0.55 ? tone(AMBER, l) : skin(q, u, l, t, x, y)))
      shin(27, 39, -s || -0.4, 1, skin, lit(RUST, 0.8))
      tube(p, [[38, 31, 3], [41, 39 + s, 2.4], [46, 42 + s, 2]], skin); talons(p, 46, 42 + s, 1, RUST)
      for (let i = 0; i < 9; i++) for (let k = 0; k < 3; k++) p.rect(33 + i * 0.9 + k * 4 - i % 2, 36 - i * 2 + dip, 2, 1, k ? BARK : AMBER)
      const hx = 44, hy = 15 + dip
      for (const [u, v, w, z] of [[-3, -4, -10, -10], [-5, 0, -13, -4], [1, -5, -4, -13], [5, -5, 2, -12]]) { p.poly([[hx + u - 2, hy + v + 2], [hx + w, hy + z], [hx + u + 3, hy + v - 1]], AMBER); p.line(hx + u, hy + v, hx + w, hy + z, BARK) }
      for (const [u, v] of [[-5, 4], [-3, 8]]) tube(p, [[hx + u, hy + v, 2.2], [hx + u - 5, hy + v + 2, 1.5], [hx + u - 8, hy + v + 8, 0.5]], (_s, _u, l, t) => tone(t > 0.6 ? BARK : AMBER, l))
      orb(p, hx, hy, 6.5, 6.5, RUST)
      p.poly([[hx, hy + 2], [hx + 13, hy - 1], [hx + 12, hy + 10], [hx + 2, hy + 9]], MAW); p.line(hx + 2, hy + 1, hx + 2, hy + 8, GUM, 2)
      p.poly([[hx - 2, hy + 6], [hx + 3, hy + 8], [hx + 13, hy + 11], [hx + 11, hy + 14], [hx + 2, hy + 13]], lit(RUST, 0.8)); p.line(hx + 4, hy + 8, hx + 12, hy + 7, hex('#7f8ae0'), 2)
      p.poly([[hx - 3, hy - 6], [hx + 5, hy - 8], [hx + 15, hy - 4], [hx + 15, hy], [hx + 3, hy + 2]], RUST); p.line(hx, hy - 6, hx + 14, hy - 4, AMBER)
      for (const u of [5, 8, 11, 14]) p.rect(hx + u, hy + (u > 9 ? 0 : 1), 1, u === 11 ? 4 : 2, WHITE); for (const u of [6, 9, 12]) p.rect(hx + u, hy + 9, 1, 2, WHITE)
      p.rect(hx + 4, hy - 4, 3, 2, FLAME); p.set(hx + 5, hy - 4, INK); p.set(hx + 5, hy - 3, INK); p.set(hx + 14, hy - 3, INK)
      return
    }
    const cx = 32, m = back ? -1 : 1, X = (x: number) => cx + m * (x - cx), hx = X(31), hy = 17 + dip
    const tail = () => tube(p, [[X(36), 38, 5], [X(44), 31, 3.6], [X(49), 20 + wag * 0.5, 2.4], [X(53) + wag * 0.5, 10, 1.5], [X(58) + wag, 3, 0.7]], striped)
    const hood = () => { for (const d of [-1, 1]) for (const [u, v, w, z] of [[1, -6, 1, -13], [5, -5, 7, -12], [8, -3, 13, -9]]) { p.poly([[hx + d * (u - 3), hy + v], [hx + d * w, hy + z], [hx + d * (u + 3), hy + v + 2]], d < 0 ? AMBER : RUST); p.line(hx + d * u, hy + v, hx + d * w, hy + z, BARK) }
    for (const d of [-1, 1]) for (const [u, v, w, z, e, f] of [[8, 0, 13, 1, 16, 8], [8, 5, 12, 8, 13, 15]]) { tube(p, [[hx + d * u, hy + v, 2.2], [hx + d * w, hy + z, 1.5], [hx + d * e, hy + f, 0.5]], (_s, _u, l, t) => tone(t > 0.6 ? BARK : AMBER, l)) } }
    if (!back) tail()
    shin(X(29), 40, s || 0.4, -m, skin, lit(RUST, 0.8)); shin(X(38), 40, -s || -0.4, m, far, lit(RUST, 0.62))
    tube(p, [[X(34), 41 + dip, 5.8], [X(32), 32 + dip, 7.2], [X(31), 21 + dip, 8]], back ? (q, u, l, t, x, y) => (Math.abs(u) < 0.2 && Math.floor(q) % 4 < 2 ? BARK : skin(q, u, l, t, x, y)) : (q, u, l, t, x, y) => (Math.abs(u) < 0.42 && Math.floor(q) % 3 ? tone(AMBER, l * 0.6) : skin(q, u, l, t, x, y)))
    tube(p, [[X(26), 31, 3], [X(19), 37 - s, 2.2], [X(14), 44 - s, 1.8]], skin); talons(p, X(14), 44 - s, -m, RUST)
    tube(p, [[X(38), 31, 3], [X(45), 34 + s, 2.3], [X(52), 35 + s, 1.8]], far); talons(p, X(52), 35 + s, m, lit(RUST, 0.85))
    hood(); orb(p, hx, hy, 9.5, 8, RUST)
    if (back) { for (let y = 0; y < 3; y++) for (let x = -2; x < 3; x++) p.rect(hx + x * 3 + (y % 2), hy - 4 + y * 4, 2, 2, BARK); tail(); return }
    p.poly([[hx - 9, hy - 2], [hx + 9, hy - 2], [hx + 7, hy + 9], [hx + 4, hy + 14], [hx - 4, hy + 14], [hx - 7, hy + 9]], GUM); p.poly([[hx - 7, hy], [hx + 7, hy], [hx + 5, hy + 8], [hx + 3, hy + 12], [hx - 3, hy + 12], [hx - 5, hy + 8]], MAW)
    p.rect(hx - 1, hy + 5, 3, 9, hex('#6f7cd8')); p.rect(hx - 1, hy + 5, 1, 9, hex('#a0aaf0')); p.rect(hx - 1, hy + 14, 1, 2, hex('#6f7cd8')); p.rect(hx + 1, hy + 14, 1, 2, hex('#6f7cd8'))
    p.poly([[hx - 9, hy - 4], [hx - 4, hy - 8], [hx + 4, hy - 8], [hx + 9, hy - 4], [hx + 6, hy + 1], [hx - 6, hy + 1]], RUST); p.rect(hx - 1, hy - 8, 2, 6, AMBER); p.set(hx - 2, hy, INK); p.set(hx + 1, hy, INK)
    for (const [u, l] of [[-6, 3], [-4, 5], [-1, 2], [1, 2], [4, 5], [6, 3]]) p.rect(hx + u - (u > 0 ? 1 : 0), hy + 1, 1, l, WHITE); for (const u of [-4, 3]) p.rect(hx + u, hy + 8, 1, 3, WHITE)
    for (const d of [-1, 1]) { const ex = d < 0 ? hx - 7 : hx + 4; p.rect(ex, hy - 3, 3, 2, FLAME); p.rect(ex + 1, hy - 3, 1, 2, INK); p.line(hx + d * 8, hy - 5, hx + d * 3, hy - 3, BARK) }
  } },
} satisfies Record<string, Beast>
