import { type Fill, hex, lit, mix, Pixels, type RGB } from '../pixels.ts'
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
/** Something in front of what is painted already, with a dark edge where the two meet to tell them apart; with a rim, its own edge shines too. */
const before = (p: Pixels, draw: (q: Pixels) => void, rim?: RGB) => {
  const q = new Pixels(p.w, p.h), own = new Pixels(p.w, p.h)
  draw(q); own.data.set(q.data)
  if (rim) for (let y = 0; y < q.h; y++) for (let x = 0; x < q.w; x++) if (own.solid(x, y) && (!own.solid(x - 1, y) || !own.solid(x + 1, y) || !own.solid(x, y - 1))) q.set(x, y, rim)
  q.outline()
  for (let y = 0; y < q.h; y++) for (let x = 0; x < q.w; x++) if (own.solid(x, y) || (q.solid(x, y) && p.solid(x, y))) { const k = (y * q.w + x) * 4; p.set(x, y, [q.data[k], q.data[k + 1], q.data[k + 2]]) }
}
/** A smooth way through the points, in small steps. */
const curve = (at: Pt[], fine = 12): Pt[] => {
  const out: Pt[] = []
  for (let i = 0; i + 1 < at.length; i++) {
    const a = at[Math.max(0, i - 1)], b = at[i], c = at[i + 1], d = at[Math.min(at.length - 1, i + 2)]
    for (let k = 0; k < fine; k++) { const t = k / fine, f = (j: 0 | 1) => 0.5 * (2 * b[j] + (c[j] - a[j]) * t + (2 * a[j] - 5 * b[j] + 4 * c[j] - d[j]) * t * t + (3 * b[j] - a[j] - 3 * c[j] + d[j]) * t * t * t); out.push([f(0), f(1)]) }
  }
  out.push(at[at.length - 1]); return out
}
/** A round thing along a curve, from one thickness to another, colored by how far along it is. */
const rope = (p: Pixels, at: Pt[], wide: number, end: number, f: RGB | ((t: number) => RGB)) => {
  const c = curve(at); c.forEach(([x, y], i) => { const t = i / (c.length - 1), r = (wide + (end - wide) * t) / 2, k = typeof f === 'function' ? f(t) : f; if (r < 0.8) p.set(x, y, k); else p.ellipse(x, y, r, r, k) })
}
/** A horn: ringed, pale where the light is, thin at its end. */
const horn = (p: Pixels, at: Pt[], wide: number, f: RGB, rings = 9) => before(p, q => { rope(q, at, wide, 1, t => ((t * rings) % 1 < 0.28 ? lit(f, 0.62) : lit(f, 0.9 + t * 0.35))); if (wide > 3) curve(at).forEach(([x, y], i, c) => { if (i < c.length * 0.75 && i % 3) q.set(x - 1, y - wide * 0.3 * (1 - i / c.length), lit(f, 1.35)) }) })
/** Chain along a curve: a link seen flat, then one on its edge. */
const chain = (p: Pixels, at: Pt[], r: number, f: RGB, end = r) => {
  const c = curve(at, 24); let gone = 0, n = 0, last = c[0]
  before(p, q => c.forEach((a, i) => {
    gone += Math.hypot(a[0] - last[0], a[1] - last[1]); last = a; const k = r + (end - r) * (i / c.length)
    if (i && gone < k * 1.5) return
    gone = 0; const b = c[Math.min(c.length - 1, i + 2)], z = c[Math.max(0, i - 2)], m = Math.hypot(b[0] - z[0], b[1] - z[1]) || 1, u = (b[0] - z[0]) / m, v = (b[1] - z[1]) / m
    if (n++ % 2) bar(q, [a[0] - u * k, a[1] - v * k], [a[0] + u * k, a[1] + v * k], Math.max(1.4, k * 0.6), lit(f, 1.3))
    else { q.ellipse(a[0], a[1], k, k, (_x, y) => (y < a[1] ? lit(f, 1.15) : lit(f, 0.75))); if (k > 1.6) q.ellipse(a[0], a[1], k * 0.52, k * 0.52, INK) }
  }))
}
/** Lightning from one place to another, never twice by the same way. */
const bolt = (p: Pixels, [x0, y0]: Pt, [x1, y1]: Pt, seed: number, wide = 3) => {
  const n = Math.max(3, Math.round(Math.hypot(x1 - x0, y1 - y0) / 5)), m = Math.hypot(x1 - x0, y1 - y0) || 1, u = -(y1 - y0) / m, v = (x1 - x0) / m, at: Pt[] = []
  for (let i = 0; i <= n; i++) { const k = i && i < n ? (((seed * 37 + i * 53) % 11) - 5) * 0.62 : 0; at.push([x0 + ((x1 - x0) * i) / n + u * k, y0 + ((y1 - y0) * i) / n + v * k]) }
  for (const [w, f] of [[wide, hex('#f08a28')], [wide - 1, hex('#ffd860')], [wide - 2, hex('#fffbe6')]] as [number, RGB][]) if (w > 0) for (let i = 0; i < n; i++) p.line(at[i][0] - (w >> 1), at[i][1], at[i + 1][0] - (w >> 1), at[i + 1][1], f, w)
  return at
}
/** Cloth in folds that run down from one point. */
const folds = (f: RGB, x0: number, y0: number, every = 6, t = 0): Fill => (x, y) => { const k = (((x - x0) * 46) / (y - y0 + 46) + 600 + t) % every; return k < 1.1 ? lit(f, 0.55) : k < 2.6 ? lit(f, 0.78) : k > every - 1.6 ? lit(f, 1.22) : f }
/** Long hair in locks that hang down, lit here and there. */
const shag = (f: RGB, glow?: (x: number, y: number) => number, fire: RGB = f): Fill => (x, y) => {
  const c = Math.floor((x + y * 0.2 + 300) / 2), h = (c * 7919 + ((c * c) % 101) * 31) % 17, k = (Math.floor(y) + h + 340) % 15, g = glow ? glow(x, y) + (h - 8) * 0.014 : 0
  const s = k < 2 ? 0.5 : k < 6 ? 0.76 : k > 11 && h % 3 ? 1.24 : h % 4 ? 1 : 0.88
  return g > 0 ? mix(lit(f, s), lit(fire, s > 1 ? 1.3 : s), Math.min(0.9, g)) : lit(f, s)
}
/** Points of hair that stand out past an edge. */
const tufts = (p: Pixels, at: Pt[], dx: number, dy: number, f: Fill, wide = 4) => { for (const [x, y] of at) p.poly([[x - wide / 2, y - 1], [x + wide / 2, y - 1], [x + dx, y + dy]], f) }

export const GATECRASH = {
  /** A minotaur in worn silver plate edged with gold, the sun of the Boros on its chest: long horns out to the sides that turn up and two short ones on the crown, a great sword low in one hand, and white-hot lightning pouring off the arm it holds out. */
  borosReckoner: { w: 120, h: 94, body: 46, glow: 0.12, paint(p, view, step) {
    const s = legs(step), d = sink(step), back = view === 'back', side = view === 'side', e = back ? -1 : 1, w = [0, 1, 0, -1][step % 4], foot = 91, cx = side ? 50 : back ? 64 : 56
    const steel = hex('#9a938c'), gold = hex('#d99a3a'), fur = hex('#6a4230'), cloth = hex('#e2d2bc'), hide = hex('#4a3029'), bone = hex('#a98a62'), ember = hex('#ff8a30'), dark = hex('#2f2226')
    const M = (at: Pt[]): Pt[] => at.map(([u, v]) => [cx + e * u, v])
    const plate = (x: number, y: number, rx: number, ry: number, t = 1): Fill => { const f = lit(steel, t); return (a, b) => { const k = ((a - x) / rx) * 0.5 + ((b - y) / ry) * 0.85; return k < -0.62 ? lit(f, 1.5) : k < -0.3 ? lit(f, 1.2) : k > 0.5 ? lit(f, 0.52) : k > 0.2 ? lit(f, 0.76) : f } }
    const leg = (x0: number, x: number, lift: number, t: number) => before(p, q => { const y = foot - lift; limb(q, [[x0, 62], [(x0 + x) / 2 + (side ? 2 : 0), 73], [x, y - 5]], 11, lit(fur, t), 8); q.poly([[x - 5, y - 15], [x + 5, y - 15], [x + 5, y - 3], [x - 5, y - 3]], plate(x, y - 9, 6, 8, t)); q.rect(x - 5, y - 15, 10, 1, lit(gold, t)); q.poly([[x - 5, y - 3], [x + (side ? 8 : 6), y - 3], [x + (side ? 9 : 7), y + 1], [x - 6, y + 1]], lit(hide, t)) })
    const shoulder = (x: number, y: number, u: number, t: number) => before(p, q => { q.ellipse(x, y, 11, 10, lit(gold, t)); q.ellipse(x - u * 0.5, y - 1, 10, 8.4, plate(x, y, 11, 10, t)); q.poly([[x - 9, y + 6], [x + 9, y + 6], [x + 8, y + 11], [x - 8, y + 11]], plate(x, y + 7, 12, 6, t)); q.rect(x - 8, y + 10, 16, 1, lit(gold, t)); q.ellipse(x + u * 5, y + 3, 1.6, 1.6, lit(gold, t * 1.1)) })
    const sword = (x: number, y: number, dx: number, dy: number) => before(p, q => {
      const n = Math.hypot(dx, dy), u = dx / n, v = dy / n, at = (k: number, j: number): Pt => [x + u * k - v * j, y + v * k + u * j]
      bar(q, at(-8, 0), at(4, 0), 3, hide); q.ellipse(...at(-9, 0), 2, 2, gold)
      q.poly([at(5, -4), at(n - 6, -4), at(n, 0), at(5, 0)], hex('#e9dfd0')); q.poly([at(5, 0), at(n, 0), at(n - 6, 4), at(5, 4)], hex('#8d8078')); bar(q, at(8, 0), at(n - 8, 0), 1.5, hex('#5a4c4c'))
      for (const j of [-1, 1]) q.poly([at(3, 0), at(5, j * 8), at(11, j * 8), at(8, j * 5), at(9, j * 3)], j < 0 ? hex('#c9beb0') : hex('#7c7070'))
    })
    const hand = (x: number, y: number, t: number) => before(p, q => { q.ellipse(x, y, 4.6, 4.2, lit(fur, t)); for (let i = -1; i < 2; i++) q.rect(x - 3, y + i * 2, 5, 1, lit(fur, t * 0.6)) })
    const forearm = (a: Pt, b: Pt, t: number) => before(p, q => { bar(q, a, b, 11, plate((a[0] + b[0]) / 2, (a[1] + b[1]) / 2, 9, 8, t), 9); const g = (k: number): Pt => [a[0] + (b[0] - a[0]) * k, a[1] + (b[1] - a[1]) * k]; bar(q, g(0.84), g(1), 9.5, lit(gold, t)); bar(q, g(0), g(0.12), 11.5, lit(gold, t)) })
    // The hand held out, with its fingers spread.
    const reach = (x: number, y: number, u: number, t: number) => before(p, q => { q.ellipse(x, y, 5, 4.6, lit(fur, t)); for (const [i, [a, b]] of ([[7, -5], [10, -1 + w], [9, 4], [4, 8 - w]] as Pt[]).entries()) { rope(q, [[x + u * 2, y - 2 + i * 1.3], [x + u * a * 0.7, y + b * 0.6], [x + u * a, y + b + 1]], 3, 2.2, lit(fur, t * (1.12 - i * 0.06))) } })
    const cape = (at: Pt[]) => before(p, q => q.poly(at, folds(lit(cloth, 0.86), cx, 30, 8, w)))
    if (side) {
      const hx = 65, hy = 27 + d
      cape([[46, 33 + d], [36, 35 + d], [27 - w, 60], [20 - w * 2, 84], [30 - w, 81], [36 - w, 86], [48, 80], [52, 50]])
      before(p, q => limb(q, [[56, 42 + d], [68, 47 + d]], 10, lit(fur, 0.72))); forearm([68, 47 + d], [84, 45 + d - w], 0.8); reach(88, 45 + d - w, 1, 0.85)
      leg(53, 54 - s * 8, s > 0 ? 2 : 0, 0.68); leg(50, 51 + s * 8, s < 0 ? 2 : 0, 1)
      before(p, q => q.poly([[40, 58 + d], [61, 58 + d], [64 + w, 78], [59, 75], [55 + w, 80], [48, 76], [43 + w, 81], [36 + w, 76]], folds(cloth, 50, 44, 7, w)))
      before(p, q => { q.poly([[40, 38 + d], [47, 31 + d], [57, 31 + d], [65, 38 + d], [65, 47 + d], [60, 58 + d], [41, 58 + d]], plate(52, 44 + d, 14, 15)); for (const [a, b] of [[64, 36], [67, 39], [68, 43], [66, 48]]) q.poly([[62, b + d - 2], [62, b + d + 2], [a + 3, b + d - 1]], gold) })
      before(p, q => { q.poly([[40, 55 + d], [62, 55 + d], [64, 63 + d], [60, 70 + d], [55, 66 + d], [40, 62 + d]], slab(hide, 40, 24)); q.rect(40, 55 + d, 22, 1, gold) })
      // The head of a bull, under a mask of chased metal.
      before(p, q => { q.ellipse(hx - 7, hy + 5, 9, 9, shag(fur)); q.poly([[hx - 5, hy + 4], [hx + 9, hy + 8], [hx + 6, hy + 15], [hx + 2, hy + 18], [hx - 3, hy + 13]], shag(hide)) })
      for (let i = 0; i < 5; i++) p.rect(hx - 11 + i * 3, hy + 13 + (i > 1 ? 1 : 0), 2, 2, WHITE)
      before(p, q => { q.poly([[hx - 8, hy - 7], [hx, hy - 10], [hx + 6, hy - 6], [hx + 15, hy + 3], [hx + 16, hy + 8], [hx + 12, hy + 11], [hx + 4, hy + 9], [hx - 6, hy + 5]], ball(fur, hx + 2, hy, 13, 10)); q.rect(hx + 13, hy + 5, 2, 2, INK); q.line(hx + 7, hy + 9, hx + 14, hy + 9, dark) })
      before(p, q => { q.poly([[hx - 7, hy - 7], [hx, hy - 11], [hx + 6, hy - 7], [hx + 13, hy + 1], [hx + 9, hy + 3], [hx + 5, hy + 1], [hx + 1, hy + 4], [hx - 5, hy + 1]], slab(steel, hx - 7, 22)); q.line(hx, hy - 11, hx + 13, hy + 1, gold, 1); q.line(hx - 5, hy + 1, hx + 1, hy + 4, gold); q.rect(hx + 2, hy - 3, 4, 3, INK); q.rect(hx + 3, hy - 2, 2, 1, ember) })
      horn(p, [[hx, hy - 9], [hx + 4, hy - 14], [hx + 1, hy - 21]], 4, bone, 5)
      horn(p, [[hx - 4, hy - 3], [hx - 12, hy - 1], [hx - 20, hy - 4], [hx - 22, hy - 12], [hx - 16, hy - 15]], 6.5, bone)
      sword(38, 65 + d, -25, -28); before(p, q => limb(q, [[47, 42 + d], [41, 52 + d]], 10, fur)); forearm([42, 51 + d], [38, 62 + d], 1); hand(38, 65 + d, 1.1); shoulder(47, 39 + d, -1, 1); return
    }
    const hx = cx, hy = 23 + d, Y = (v: number) => v + d
    if (!back) cape(M([[-14, 34], [20, 34], [27, 52], [30 + w, 82], [22 + w, 78], [14, 84], [-16, 80], [-20 + w, 84]]))
    for (const u of [-1, 1]) leg(cx + u * 7, cx + u * 9, u * s > 0 ? 3 : 0, u > 0 ? 0.86 : 1)
    before(p, q => q.poly(M([[-12, 58], [12, 58], [18 + w, 76], [13, 80], [8 + w, 76], [3, 78], [-4, 76], [-9 + w, 81], [-14, 77], [-18 + w, 79]]), folds(cloth, cx, 40, 7, w)))
    const armR = () => { sword(X(-29), Y(66), e * -24, -27); before(p, q => limb(q, M([[-21, Y(42)], [-27, Y(53)]]), 10, fur)); forearm([X(-26), Y(51)], [X(-29), Y(63)], 1); hand(X(-29), Y(66), 1.1) }
    const armL = () => { before(p, q => limb(q, M([[21, Y(42)], [31, Y(45)]]), 11, lit(fur, 0.9))); forearm([X(29), Y(45)], [X(44), Y(43) - w], 0.95); reach(X(48), Y(43) - w, e, 1) }
    const X = (u: number) => cx + e * u
    if (back) { armR(); armL() }
    before(p, q => { q.poly([[cx - 19, Y(36)], [cx - 10, Y(31)], [cx + 10, Y(31)], [cx + 19, Y(36)], [cx + 15, Y(50)], [cx + 12, Y(59)], [cx - 12, Y(59)], [cx - 15, Y(50)]], plate(cx, Y(45), 18, 15)) })
    if (!back) {
      before(p, q => { const y = Y(50); for (let i = 0; i < 9; i++) { const a = Math.PI * (1.14 - (i / 8) * 1.28), l = i % 2 ? 11 : 13.5; bar(q, [cx + Math.cos(a) * 6, y - Math.sin(a) * 6], [cx + Math.cos(a) * l, y - Math.sin(a) * l], 5, i % 2 ? hex('#f0b648') : gold, 0.8) } q.ellipse(cx, y, 7.8, 7.8, hex('#f0b648')); q.poly([[cx - 4, y + 4], [cx + 4, y + 4], [cx + 8, y + 10], [cx - 8, y + 10]], gold); q.ellipse(cx, y, 5.6, 5.6, hex('#fff2dc')); q.poly([[cx - 3, y + 3], [cx + 3, y + 3], [cx + 6, y + 10], [cx - 6, y + 10]], folds(hex('#fff2dc'), cx, 44, 4)) })
      before(p, q => { q.rect(cx - 2, Y(72), 5, 12, dark); for (const v of [75, 79, 83]) q.rect(cx, Y(v), 1, 1, gold) })
      before(p, q => { q.poly([[cx - 9, Y(58)], [cx + 9, Y(58)], [cx + 11, Y(64)], [cx + 9, Y(70)], [cx + 4, Y(73)], [cx - 4, Y(73)], [cx - 9, Y(70)], [cx - 11, Y(64)]], ball(hide, cx, Y(65), 12, 11)); for (const u of [-1, 1]) { q.line(cx - 0.5 + u * 7, Y(64), cx - 0.5 + u * 6, Y(69), lit(hide, 1.5)); q.line(cx - 0.5 + u * 6, Y(69), cx - 0.5 + u * 2, Y(71), lit(hide, 1.5)) } })
      before(p, q => { q.poly([[cx - 13, Y(57)], [cx, Y(60)], [cx + 13, Y(57)], [cx + 13, Y(60)], [cx, Y(63)], [cx - 13, Y(60)]], slab(lit(hide, 1.3), cx - 13, 26)); q.rect(cx - 2, Y(59), 4, 4, gold) })
      armR(); armL()
    } else cape(M([[-17, 32], [17, 32], [20, 52], [25 + w, 84], [17 + w, 80], [9, 86], [1 + w, 81], [-8, 86], [-15 + w, 81], [-23 + w, 85], [-20, 52]]))
    for (const u of [-1, 1]) shoulder(X(u * 22), Y(39), e * u, u > 0 ? 0.92 : 1)
    before(p, q => { q.ellipse(hx, hy + 8, 11, 8, shag(hide)); if (!back) q.poly([[hx - 9, hy + 6], [hx + 9, hy + 6], [hx + 4, hy + 14], [hx, hy + 16], [hx - 4, hy + 14]], shag(lit(hide, 0.8))) })
    for (const u of [-1, 1]) { horn(p, [[hx + u * 7, hy - 5], [hx + u * 15, hy - 2], [hx + u * 24, hy - 4], [hx + u * 27, hy - 11], [hx + u * 21, hy - 15]], 6.5, lit(bone, u > 0 ? 0.88 : 1)); horn(p, [[hx + u * 4, hy - 10], [hx + u * 9, hy - 14], [hx + u * 7, hy - 21]], 4, bone, 5); before(p, q => q.poly([[hx + u * 7, hy - 2], [hx + u * 16, hy + 2 + (u * s > 0 ? 1 : 0)], [hx + u * 8, hy + 4]], lit(fur, 0.85))) }
    if (back) { before(p, q => { q.ellipse(hx, hy, 9, 11, shag(fur)); q.poly([[hx - 8, hy - 5], [hx, hy - 11], [hx + 8, hy - 5], [hx + 5, hy - 2], [hx - 5, hy - 2]], slab(steel, hx - 8, 16)); q.rect(hx - 5, hy - 2, 10, 1, gold) }); return }
    for (let i = -3; i < 4; i++) p.rect(hx + i * 3 - 1, hy + 11 + (Math.abs(i) < 2 ? 3 : Math.abs(i) < 3 ? 2 : 0), 2, 2, WHITE)
    before(p, q => { q.poly([[hx - 9, hy - 6], [hx - 4, hy - 11], [hx + 4, hy - 11], [hx + 9, hy - 6], [hx + 7, hy + 3], [hx + 6, hy + 10], [hx + 3, hy + 13], [hx - 3, hy + 13], [hx - 6, hy + 10], [hx - 7, hy + 3]], ball(fur, hx, hy + 2, 10, 14)); q.ellipse(hx, hy + 9, 5.8, 3.6, lit(fur, 1.2)); q.rect(hx - 4, hy + 8, 2, 2, INK); q.rect(hx + 2, hy + 8, 2, 2, INK); q.rect(hx - 3, hy + 11, 6, 1, dark) })
    before(p, q => { q.poly([[hx - 9, hy - 6], [hx, hy - 13], [hx + 9, hy - 6], [hx + 8, hy + 1], [hx + 3, hy + 3], [hx + 2, hy + 6], [hx - 2, hy + 6], [hx - 3, hy + 3], [hx - 8, hy + 1]], slab(steel, hx - 9, 18)); q.line(hx - 9, hy - 6, hx - 1, hy - 1, gold); q.line(hx + 8, hy - 6, hx, hy - 1, gold); q.rect(hx - 1, hy - 11, 2, 16, gold); for (const u of [-1, 1]) { q.rect(u < 0 ? hx - 7 : hx + 2, hy - 2, 5, 3, INK); q.rect(u < 0 ? hx - 5 : hx + 3, hy - 1, 2, 1, ember) } })
  }, spark(p, view, step) {
    const d = sink(step), w = [0, 1, 0, -1][step % 4], side = view === 'side', e = view === 'back' ? -1 : 1, cx = side ? 50 : view === 'back' ? 64 : 56, q = step + 1
    const x = side ? 92 : cx + e * 50, y = 43 + d - w, far = side ? 117 : cx + e * 60
    const arms: [Pt, Pt, number][] = [[[x, y - 3], [far, 20 + q], 4], [[x, y + 3], [far, 54], 5], [[x - e * 3, y + 5], [far - e * 3, 72 - q], 3], [[x - e * 12, y + 5], [x - e * 2, 84], 4], [[x - e * 18, y + 6], [x - e * 13, 66 + q], 2]]
    arms.forEach(([a, b, k], i) => { const at = bolt(p, a, b, q * 3 + i, k), m = at[at.length >> 1]; if (k > 2) bolt(p, m, [Math.max(2, Math.min(117, m[0] + e * (i % 2 ? 8 : -7))), m[1] + 10], q * 5 + i, 2) })
    // Some of it has found the sword.
    const sx = side ? 38 : cx - e * 29, sy = 66 + d; bolt(p, [sx, sy - 6], [sx - e * 21, sy - 20], q * 7, 2); bolt(p, [sx - e * 3, sy + 3], [sx - e * 16, 84], q * 2 + 1, 3); bolt(p, [sx + e * 2, sy + 4], [sx - e * 3, 88], q + 4, 2)
  } },

  /** The five dead who own the guild, in one pale green crowd: a skull in a cowl over folded hands, a scowling hood behind it, a mountain of warts at the back, a bald one shouting, and a cowl with no face that is all long fingers; and in their midst the little silver bishop. */
  obzedat: { w: 116, h: 94, body: 50, flies: true, glow: 0.3, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = 58, a = (step * Math.PI) / 2, b = (i: number) => Math.round(Math.sin(a + i * 1.9) * 1.4)
    const robe = hex('#3f6461'), rim = hex('#a9e3cd'), skin = hex('#8fb3a4'), bone = hex('#dfeadb'), night = hex('#122024'), silver = hex('#d4e2e6')
    const veil = (x0: number, y0: number, f = robe): Fill => (x, y) => { const k = (((x - x0) * 40) / (y - y0 + 50) + 600) % 7, c = k < 1.2 ? lit(f, 0.55) : k > 5.4 ? lit(f, 1.3) : f; return y > 74 ? mix(c, rim, Math.min(0.5, Math.floor((y - 74) / 4) * 0.14)) : c }
    // A robe which comes to nothing below, in rags that drift.
    const shroud = (x: number, top: number, half: number, foot: number, low: number, i: number, f = robe) => before(p, q => {
      const at: Pt[] = [[x - half * 0.45, top], [x + half * 0.45, top], [x + half * 0.9, top + 7], [x + half, top + 16], [x + foot, low - 8]], n = 5
      for (let k = 0; k <= n * 2; k++) at.push([x + foot - (k / (n * 2)) * foot * 2 + Math.sin(a + i + k) * 1.5, low - (k % 2 ? 9 : 0) - ((k * 5 + i * 3) % 4)])
      at.push([x - foot, low - 8], [x - half, top + 16], [x - half * 0.9, top + 7]); q.poly(at, veil(x, top, f))
    }, rim)
    const hood = (x: number, y: number, r: number, f = robe, lean = 0) => before(p, q => q.poly([[x - r * 1.05, y + r * 1.25], [x - r, y - r * 0.2], [x - r * 0.6 + lean, y - r], [x + lean, y - r * 1.3], [x + r * 0.6 + lean, y - r], [x + r, y - r * 0.2], [x + r * 1.05, y + r * 1.25], [x, y + r * 1.6]], veil(x, y - r, f)), rim)
    const fingers = (x: number, y: number, at: Pt[], f = skin) => before(p, q => { q.ellipse(x, y, 4, 3.4, f); for (const [u, v] of at) rope(q, [[x, y], [x + u * 0.55, y + v * 0.55 - 2.5], [x + u, y + v]], 2.4, 1, t => (t > 0.85 ? bone : t > 0.42 && t < 0.52 ? lit(f, 0.65) : lit(f, 1.1))) })
    const mountain = (x: number, dir: number) => {
      const y = 18 + b(0); shroud(x, y + 8, 27, 22, 89, 0, lit(robe, 0.92))
      if (dir || back) for (const u of [-1, 1]) before(p, q => q.poly([[x + u * 3, y + 9], [x + u * 15, y + 8], [x + u * 20, y + 15], [x + u * 9, y + 34], [x + u * 4, y + 24]], lit(robe, 1.15)))
      before(p, q => { q.ellipse(x, y, 13, 12, ball(skin, x, y, 13, 12)); q.ellipse(x - 7, y - 7, 6, 5, lit(skin, 1.12)); q.ellipse(x + 6, y - 8, 6, 5, skin); q.ellipse(x - 10, y + 5, 5, 6, skin); q.ellipse(x + 10, y + 5, 5, 6, lit(skin, 0.8)); q.ellipse(x, y + 9, 9, 5, lit(skin, 0.85)) }, rim)
      for (const [u, v] of [[-9, -5], [-3, -10], [5, -7], [10, 1], [-11, 4], [9, 7], ...(back ? [[0, 0], [-4, 5], [4, 3]] : [])]) { p.rect(x + u, y + v, 2, 2, lit(skin, 1.3)); p.rect(x + u + 1, y + v + 2, 2, 1, lit(skin, 0.6)) }
      if (back) return
      const f = x + dir * 4; if (dir) { p.rect(f + 1, y - 2, 4, 2, night); p.set(f + 3, y - 2, bone); before(p, q => q.ellipse(f + 7, y + 2, 3, 3, lit(skin, 1.15))); p.rect(f, y + 6, 6, 2, night) } else { for (const u of [-1, 1]) { p.rect(u < 0 ? x - 6 : x + 3, y - 3, 4, 2, night); p.set(u < 0 ? x - 4 : x + 4, y - 3, bone); p.line(x + u * 7, y - 5, x + u * 3, y - 4, lit(skin, 0.5)); p.line(x + u * 7, y + 3, x + u * 5, y + 8, lit(skin, 0.6)) } before(p, q => q.ellipse(x, y + 1, 3, 2.6, lit(skin, 1.2))); p.rect(x - 4, y + 6, 8, 2, night); p.rect(x - 3, y + 8, 6, 1, lit(skin, 1.2)) }
    }
    const shouter = (x: number, dir: number) => {
      const y = 22 + b(1), c = lit(skin, 1.12); shroud(x, y + 9, 14, 11, 88, 1, hex('#34545a'))
      before(p, q => { q.poly([[x - 8, y + 9], [x + 8, y + 9], [x + 10, y + 17], [x, y + 22], [x - 10, y + 17]], lit(robe, 0.75)); for (const v of [20, 26, 32]) q.rect(x - 1 + dir * 4, y + v, 3, 2, skin) })
      if (dir) { before(p, q => { q.poly([[x - 7, y - 3], [x - 4, y - 10], [x + 2, y - 11], [x + 7, y - 7], [x + 8, y - 2], [x + 11, y + 1], [x + 8, y + 3], [x + 7, y + 4], [x + 8, y + 11], [x + 3, y + 13], [x - 2, y + 9], [x - 6, y + 5]], ball(c, x, y, 9, 12)) }, rim); p.line(x + 3, y - 4, x + 8, y - 2, night); p.rect(x + 5, y - 2, 3, 2, bone); p.poly([[x + 2, y + 4], [x + 8, y + 4], [x + 7, y + 9], [x + 3, y + 9]], night); p.rect(x + 4, y + 4, 3, 1, WHITE) }
      else { before(p, q => q.poly([[x - 8, y - 3], [x - 5, y - 10], [x, y - 12], [x + 5, y - 10], [x + 8, y - 3], [x + 7, y + 6], [x + 3, y + 12], [x - 3, y + 12], [x - 7, y + 6]], ball(c, x, y, 9, 12)), rim); if (!back) { for (const u of [-1, 1]) { p.line(x + u * 6 - 0.5, y - 5, x + u * 2 - 0.5, y - 2, night, 1); p.rect(u < 0 ? x - 5 : x + 2, y - 2, 3, 2, bone); p.line(x + u * 6, y + 2, x + u * 5, y + 7, lit(c, 0.6)) } p.ellipse(x, y + 7, 3.4, 3.6, night); p.rect(x - 2, y + 4, 4, 1, WHITE); p.rect(x - 1, y + 9, 2, 1, hex('#5f8a86')); p.rect(x - 1, y - 1, 2, 4, lit(c, 1.25)) } }
      for (const u of dir ? [-1] : [-1, 1]) before(p, q => q.poly([[x + u * 6, y + 2], [x + u * (dir ? 9 : 13), y - 6], [x + u * 8, y + 5]], c), rim)
    }
    const scowler = (x: number, dir: number) => {
      const y = 41 + b(2), c = hex('#4a6a70'); shroud(x, y + 8, 13, 11, 88, 2, hex('#2c474c')); hood(x, y, 11, hex('#34535a')); if (back) return
      const f = x + dir * 3; before(p, q => { q.ellipse(f, y + 2, 7, 9, night); q.poly([[f - 5, y - 4], [f + 5, y - 4], [f + 5 + dir, y + 5], [f + 2, y + 11], [f - 2, y + 11], [f - 5 + dir * 2, y + 5]], slab(c, f - 5, 10)) })
      for (const u of dir ? [1] : [-1, 1]) { p.line(f + u * 5, y - 3, f + u, y, night); p.rect(u < 0 ? f - 4 : f + 2, y + 1, 2, 1, rim) } p.rect(f - 1 + dir * 4, y, 2, 5, lit(c, 1.4)); p.line(f - 3 + dir * 2, y + 8, f + 3, y + 7, night)
    }
    // The bishop is small, all metal, and looks the other way.
    const bishop = (x: number) => { const y = 51 + b(3); before(p, q => { q.poly([[x - 4, y + 8], [x + 3, y + 8], [x + 7, y + 20], [x + 6, y + 30], [x + 3, y + 36], [x + 1, y + 32], [x - 2, y + 38], [x - 5, y + 32], [x - 8, y + 35], [x - 8, y + 18]], slab(hex('#8fa9b2'), x - 8, 15)); q.line(x - 4, y + 12, x + 4, y + 20, silver, 1) }); before(p, q => { q.poly([[x - 4, y + 8], [x - 5, y - 1], [x - 4, y - 9], [x, y - 15], [x + 3, y - 9], [x + 4, y - 2], [x + 6, y + 2], [x + 4, y + 4], [x + 4, y + 8], [x, y + 10]], (u, v) => (u < x - 2 ? hex('#8fa9b2') : v < y - 2 ? WHITE : silver)); q.rect(x - 4, y - 3, 8, 1, night); q.rect(x + 2, y, 2, 1, night); q.rect(x + 2, y + 5, 2, 1, night); q.rect(x - 1, y - 11, 1, 7, hex('#8fa9b2')) }) }
    const skull = (x: number, dir: number) => {
      const y = 49 + b(4); shroud(x, y + 10, 19, 15, 90, 4); hood(x, y, 15, robe); if (back) return
      const f = x + dir * 4; before(p, q => q.ellipse(f, y + 2, 11, 13, night))
      if (dir) before(p, q => { q.poly([[f - 7, y - 3], [f - 4, y - 9], [f + 2, y - 11], [f + 8, y - 7], [f + 9, y], [f + 9, y + 6], [f + 8, y + 12], [f, y + 12], [f - 2, y + 7], [f - 6, y + 4]], ball(bone, f, y, 11, 13)); q.ellipse(f + 5, y, 3, 3.2, night); q.rect(f + 5, y, 2, 1, WHITE); q.rect(f + 8, y + 3, 2, 3, night); for (let i = 0; i < 4; i++) q.rect(f + 1 + i * 2, y + 8, 1, 4, night); q.rect(f, y + 9 + (step % 2), 9, 1, night) })
      else before(p, q => { q.poly([[f - 9, y - 2], [f - 7, y - 8], [f - 2, y - 11], [f + 2, y - 11], [f + 7, y - 8], [f + 9, y - 2], [f + 7, y + 5], [f + 6, y + 12], [f - 6, y + 12], [f - 7, y + 5]], ball(bone, f, y, 11, 13)); for (const u of [-1, 1]) { q.ellipse(f + u * 4, y + 0.5, 3, 3.2, night); q.rect(f + u * 4 - 1, y, 2, 1, WHITE) } q.poly([[f - 2, y + 7], [f, y + 3], [f + 2, y + 7]], night); for (let i = -2; i < 3; i++) q.rect(f + i * 2, y + 8, 1, 4, night); q.rect(f - 6, y + 9 + (step % 2), 12, 1, night); q.line(f + 1, y - 10, f + 3, y - 6, lit(bone, 0.6)) })
      // Its hands, folded, and the fingers that drum.
      const gx = x + dir * 9 + (dir ? 2 : 4), gy = y + 23; before(p, q => { limb(q, [[x - 11, y + 20], [x - 5, y + 29], [gx, gy + 3]], 9, veil(x, y), 6); if (!dir) limb(q, [[x + 15, y + 20], [x + 13, y + 28], [gx + 2, gy + 3]], 8, veil(x, y), 6) }, rim)
      before(p, q => { q.ellipse(gx, gy, 6, 4.4, skin); for (let i = 0; i < 4; i++) { rope(q, [[gx - 5, gy - 3 + i * 2], [gx + 1, gy - 5 + i * 2 - (i === step ? 1 : 0)], [gx + 7, gy - 1 + i * 2]], 2, 1.6, lit(bone, 0.95 - (i % 2) * 0.25)) } })
    }
    const claws = (x: number, dir: number) => {
      const y = 48 + b(5); shroud(x, y + 9, 16, 14, 90, 5, hex('#4a706b')); const reach = (gx: number, gy: number, u: number) => { before(p, q => limb(q, [[x + u * 7, y + 17 + (gy > 68 ? 8 : 0)], [(x + gx) / 2, gy + 3], [gx - u * 4, gy]], 6, skin, 3)); fingers(gx, gy, [[u * 14, -1 + b(6)], [u * 15, 4], [u * 12, 9 + b(7)], [u * 6, 11], [u * 4, -5]]) }
      if (dir) { reach(x + 16, y + 14, 1); hood(x, y, 14, hex('#4a706b'), 3); before(p, q => q.poly([[x + 7, y - 8], [x + 13, y - 2], [x + 13, y + 12], [x + 6, y + 15]], night)) }
      else { hood(x, y, 14, hex('#4a706b'), -3); if (!back) before(p, q => q.poly([[x - 12, y + 12], [x - 12, y - 2], [x - 8, y - 11], [x - 7, y + 2], [x - 6, y + 14]], night)); if (!back) { reach(x - 17, y + 13, -1); reach(x - 10, y + 26, -1) } }
    }
    const X = (u: number) => cx + e * u
    if (side) { shouter(63, 1); claws(79, 1); mountain(35, 1); scowler(51, 1); bishop(86); skull(62, 1) }
    else if (back) { claws(X(37), 0); skull(X(-36), 0); shouter(X(26), 0); scowler(X(-18), 0); mountain(cx, 0) }
    else { mountain(cx, 0); before(p, q => limb(q, [[cx - 20, 42 + b(0)], [cx - 27, 31 + b(0)], [cx - 29, 25 + b(0)]], 8, robe, 6), rim); fingers(cx - 30, 20 + b(0), [[-9, 4], [-7, 9], [-2, 10], [5, 8]]); shouter(cx + 26, 0); scowler(cx - 15, 0); bishop(cx + 1); skull(cx - 36, 0); claws(cx + 37, 0) }
  }, spark(p, view, step) {
    for (let i = 0; i < 9; i++) { const x = 12 + ((i * 37) % 94), y = 88 - ((i * 13 + step * 5) % 30); if (view === 'side' && (x < 20 || x > 96)) continue; p.set(x, y, i % 2 ? hex('#d9fff0') : hex('#8fd8bf')) }
  } },

  /** The speaker of the merfolk with all her fins spread: long tongues striped blue, white and black that stand out behind her like a lionfish's, a tall trident with a ring in it, a veil of pale strips over ember eyes, and a dress of bronze scales under a cream sash and silver chains. */
  primeSpeakerZegana: { w: 116, h: 102, body: 56, paint(p, view, step) {
    const s = legs(step), d = sink(step), back = view === 'back', side = view === 'side', e = back ? -1 : 1, w = [0, 1, 0, -1][step % 4], foot = 99, cx = side ? 54 : back ? 60 : 56, a = (step * Math.PI) / 2
    const blue = hex('#3f9cc0'), pale = hex('#a4dce6'), black = hex('#18222f'), violet = hex('#4c48a0'), scale = hex('#94705a'), skin = hex('#5d98a0'), face = hex('#8fb0b4'), cream = hex('#e6d2ae'), silver = hex('#dfe8ee'), olive = hex('#98a070'), iron = hex('#6f7468')
    const X = (u: number) => cx + e * u, Y = (v: number) => v + d
    const fin = (x: number, y: number, ang: number, long: number, wide: number, i: number) => before(p, q => {
      const r = (ang * Math.PI) / 180 + Math.sin(a + i * 1.3) * 0.06, u = Math.cos(r) * e, v = -Math.sin(r), bend = (Math.cos(r) >= 0 ? 1 : -1) * 0.16 * long * e, at = curve([[x, y], [x + u * long * 0.35 - v * bend * 0.5 * e, y + v * long * 0.35 + 2], [x + u * long * 0.72, y + v * long * 0.72 + 1], [x + u * long, y + v * long - Math.abs(bend) * 0.6 + Math.sin(a + i) * 1.5]], 16)
      at.forEach(([m, n], k) => { const t = k / (at.length - 1), rad = (wide * (0.55 + Math.sin(Math.min(1, t * 1.25 + 0.1) * Math.PI * 0.62) * 0.5) * (t > 0.7 ? 1 - ((t - 0.7) / 0.3) * 0.85 : 1)) / 2; q.ellipse(m, n, Math.max(0.8, rad), Math.max(0.8, rad), (b, c) => { const z = (t * long + Math.abs((b - m) * v - (c - n) * u) * 1.1 + i * 2) % 7; return t > 0.9 ? violet : z < 2.2 ? black : z < 3.4 ? pale : t > 0.72 ? mix(blue, violet, 0.5) : blue }) })
    })
    const scales = (f: RGB, x0: number, half: number): Fill => (x, y) => { const r = Math.floor(y / 3), k = (((Math.floor(x) + (r % 2) * 2) % 4) + 4) % 4, l = ((Math.floor(y) % 3) + 3) % 3, t = (x - x0) / half > 0.35 ? 0.76 : (x - x0) / half < -0.5 ? 1.16 : 1; return lit(f, t * (k === 0 && l < 2 ? 0.62 : l === 2 && k === 2 ? 0.66 : l === 0 && k === 2 ? 1.25 : 1)) }
    const spots = (f: RGB): Fill => (x, y) => ((Math.floor(x) * 3 + Math.floor(y) * 5 + 300) % 11 < 2 ? lit(f, 0.55) : (Math.floor(x) * 5 + Math.floor(y) * 3 + 300) % 13 < 2 ? pale : f)
    const leg = (x0: number, x: number, lift: number, t: number) => before(p, q => { const y = foot - lift; limb(q, [[x0, 66], [(x0 + x) / 2 + (side ? 2 : 0), 80], [x, y - 4]], 10, scales(lit(scale, t), x, 6), 5); q.poly(side ? [[x - 3, y - 5], [x + 3, y - 5], [x + 11, y + 1], [x - 4, y + 1]] : [[x - 2, y - 5], [x + 2, y - 5], [x + 6, y + 1], [x - 6, y + 1]], lit(skin, t)); for (const u of side ? [3, 7] : [-3, 0, 3]) q.line(x, y - 3, x + u, y, lit(skin, t * 0.55)) })
    // Three barbed prongs, the two outer ones sprung from the ring.
    const trident = (x: number, hand: number) => {
      before(p, q => { rope(q, [[x, 44], [x - 1, 58], [x + 1, 74], [x, 97]], 2.6, 2.4, t => ((t * 11) % 1 < 0.3 ? lit(iron, 0.55) : iron)); for (const y of [50, 61, 78]) q.ellipse(x + 0.5, y, 2.2, 1.6, lit(iron, 0.8)) })
      before(p, q => { q.ellipse(x, 35, 10.5, 10.5, (u, v) => { const r = Math.hypot(u + 0.5 - x, v + 0.5 - 35); return r < 7.6 ? null : u < x ? lit(iron, 1.35) : iron }); for (const u of [-1, 1]) { rope(q, [[x + u * 3, 30], [x + u * 9, 25], [x + u * 9, 17], [x + u * 6, 9]], 3, 1.6, lit(iron, u < 0 ? 1.3 : 0.9)); q.poly([[x + u * 6, 4], [x + u * 11, 12], [x + u * 7, 11], [x + u * 4, 13]], lit(iron, 1.2)) } q.rect(x - 1, 8, 3, 38, slab(iron, x - 1, 3)); q.poly([[x + 0.5, 2], [x + 5, 11], [x + 1, 9], [x - 4, 11]], lit(iron, 1.4)); q.line(x - 5, 31, x, 38, lit(iron, 1.3), 2); q.line(x + 5, 31, x, 38, iron, 2); q.line(x - 5, 40, x, 34, lit(iron, 1.1), 2); q.line(x + 5, 40, x, 34, iron, 2) })
      before(p, q => { q.ellipse(x, hand, 3.6, 3.6, skin); for (let i = -1; i < 2; i++) q.rect(x - 3, hand + i * 2, 5, 1, lit(skin, 0.62)) })
    }
    const swag = (x0: number, y0: number, x1: number, y1: number, drop: number) => curve([[x0, y0], [(x0 + x1) / 2, Math.max(y0, y1) + drop], [x1, y1]], 10).forEach(([x, y], i) => p.set(x, y, i % 2 ? silver : hex('#8d9aa4')))
    if (side) {
      const hx = 58, hy = 23 + d
      for (const [i, [x, y, g, l, k]] of ([[50, 46, 128, 38, 7], [48, 50, 148, 44, 8], [48, 54, 168, 46, 8], [48, 60, 188, 44, 8], [48, 64, 207, 42, 8], [49, 68, 226, 36, 8], [51, 20, 112, 17, 5], [50, 22, 140, 24, 6], [50, 26, 165, 26, 6]]).entries()) fin(x, Y(y), g, l, k, i)
      leg(55, 56 - s * 8, s > 0 ? 2 : 0, 0.72); leg(53, 54 + s * 8, s < 0 ? 2 : 0, 1)
      before(p, q => limb(q, [[58, Y(43)], [66, Y(54)], [79, 55]], 4, lit(skin, 0.7)))
      before(p, q => { q.poly([[48, Y(40)], [56, Y(37)], [62, Y(42)], [63, Y(48)], [59, Y(57)], [62, Y(64)], [60, Y(74)], [47, Y(74)], [46, Y(64)], [50, Y(56)]], scales(scale, 54, 8)) })
      before(p, q => q.poly([[59, Y(40)], [63, Y(46)], [61, Y(57)], [64, Y(66)], [64 + w, 86], [58 + w, 88], [58, Y(64)], [57, Y(54)]], folds(cream, 60, 30, 4)))
      swag(47, Y(63), 61, Y(63), 4); swag(47, Y(63), 62, Y(66), 8); p.rect(47, Y(61), 15, 2, silver)
      for (const [i, g] of [200, 222, 244, 262].entries()) fin(50, Y(63), g, 27 - i * 1.5, 8, i + 9)
      before(p, q => q.poly([[63, Y(40)], [57, Y(33)], [51, Y(34)], [39, Y(28)], [43, Y(36)], [37, Y(37)], [46, Y(44)], [54, Y(45)]], (x, y) => ((x + y * 2) % 5 < 1 ? lit(olive, 0.55) : olive)))
      before(p, q => { q.poly([[hx - 7, hy - 4], [hx - 3, hy - 10], [hx + 4, hy - 9], [hx + 7, hy - 4], [hx + 7, hy], [hx + 9, hy + 3], [hx + 7, hy + 5], [hx + 7, hy + 9], [hx + 3, hy + 12], [hx - 3, hy + 9]], ball(face, hx + 1, hy, 9, 12)); q.rect(hx + 4, hy, 3, 2, hex('#ff8a30')); q.rect(hx + 5, hy, 1, 2, INK); q.line(hx + 3, hy - 1, hx + 7, hy - 2, black); q.rect(hx + 5, hy + 7, 3, 1, hex('#5c3468')); for (const [u, v] of [[0, 2], [2, 5], [0, 6]]) q.rect(hx + u, hy + v, 2, 1, hex('#2f5f78')) })
      before(p, q => { q.poly([[hx + 7, hy - 5], [hx + 3, hy - 12], [hx - 4, hy - 12], [hx - 10, hy - 5], [hx - 12, hy + 8], [hx - 9, hy + 18], [hx - 6, hy + 12], [hx - 3, hy + 17], [hx - 1, hy + 7], [hx, hy - 1]], (x, y) => { const k = (Math.floor(x - y * 0.25) + 600) % 5; return k < 1 ? black : k < 3 ? hex('#d3e6ee') : hex('#6f9fb8') }) })
      for (const [u, v] of [[5, -18], [0, -21], [-5, -20]]) before(p, q => bar(q, [hx + u * 0.6, hy - 11], [hx + u, hy + v], 2.4, silver, 0.8))
      before(p, q => q.poly([[hx - 2, Y(37)], [hx + 7, Y(36)], [hx + 5, Y(45)]], silver))
      trident(81, 56); before(p, q => { limb(q, [[53, Y(43)], [60, Y(56)], [78, 56]], 5, spots(skin), 4); q.ellipse(53, Y(42), 4, 4, skin) }); before(p, q => { q.ellipse(81, 56, 3.4, 3.4, skin); for (let i = -1; i < 2; i++) q.rect(79, 56 + i * 2, 4, 1, lit(skin, 0.62)) }); return
    }
    const hx = cx, hy = 24 + d, fins: [number, number, number, number, number][] = [[6, 50, 52, 44, 8], [8, 52, 33, 49, 9], [8, 56, 15, 48, 9], [8, 60, -3, 47, 9], [7, 64, -21, 47, 9], [6, 66, -40, 42, 8], [-6, 50, 126, 38, 7], [-7, 54, 145, 38, 7], [-7, 62, 190, 36, 8], [-7, 64, 208, 38, 8], [-6, 66, 226, 36, 8], [4, 20, 60, 15, 5], [6, 21, 38, 23, 6], [7, 24, 16, 27, 6], [-4, 19, 122, 14, 5], [-6, 21, 148, 19, 5]]
    const fan = () => fins.forEach(([u, v, g, l, k], i) => fin(X(u), Y(v), g, l, k, i))
    if (!back) fan(); else trident(X(-31), 56)
    for (const u of [-1, 1]) leg(cx + u * 4, cx + u * 6, u * s > 0 ? 3 : 0, u > 0 ? 0.82 : 1)
    const armR = () => { before(p, q => limb(q, [[X(-10), Y(44)], [X(-18), Y(55)], [X(-28), 57]], 5, spots(skin), 4)) }
    const armL = () => { before(p, q => { limb(q, [[X(11), Y(44)], [X(16), Y(56)], [X(14), Y(68)]], 5.4, spots(lit(skin, 0.9)), 4); for (const u of [-1, 1, 3]) q.line(X(14) + u - 1, Y(69), X(14) + u - 1, Y(74) - Math.abs(u - 1), skin) }); p.rect(X(13) - 2, Y(47), 5, 1, silver) }
    if (back) { armR(); armL() }
    before(p, q => q.poly([[cx - 10, Y(41)], [cx - 5, Y(37)], [cx + 5, Y(37)], [cx + 10, Y(41)], [cx + 9, Y(49)], [cx + 6, Y(56)], [cx + 10, Y(65)], [cx + 9, Y(76)], [cx - 9, Y(76)], [cx - 10, Y(65)], [cx - 6, Y(56)], [cx - 9, Y(49)]], scales(scale, cx, 10)))
    if (!back) { before(p, q => q.poly([[cx - 3, Y(40)], [cx + 3, Y(40)], [cx + 2, Y(54)], [cx + 4, Y(64)], [cx + 5 + w, 88], [cx + w, 92], [cx - 5 + w, 87], [cx - 4, Y(64)], [cx - 2, Y(54)]], folds(cream, cx, 30, 4))); swag(cx - 9, Y(47), cx - 2, Y(46), 3); swag(cx + 2, Y(46), cx + 9, Y(47), 3); swag(cx - 9, Y(50), cx + 9, Y(50), 4) }
    before(p, q => { q.poly([[cx - 10, Y(62)], [cx, Y(65)], [cx + 10, Y(62)], [cx + 10, Y(65)], [cx, Y(69)], [cx - 10, Y(65)]], silver) }); swag(cx - 10, Y(66), cx - 1, Y(68), 5); swag(cx + 1, Y(68), cx + 10, Y(66), 5); swag(cx - 10, Y(66), cx, Y(69), 9); swag(cx, Y(69), cx + 10, Y(66), 9)
    for (const [i, [u, g]] of ([[10, -52], [9, -72], [-10, 232], [-9, 252]] as Pt[]).entries()) fin(X(u), Y(64), g, 28, 8, i + 20)
    if (!back) { armR(); armL(); trident(X(-31), 57) } else fan()
    for (const u of [-1, 1]) before(p, q => q.poly([[cx + u * 3, Y(42)], [cx + u * 4, Y(35)], [cx + u * 13, Y(34)], [cx + u * 21, Y(26)], [cx + u * 19, Y(34)], [cx + u * 23, Y(34)], [cx + u * 15, Y(44)], [cx + u * 9, Y(45)]], (x, y) => ((Math.abs(x + 0.5 - cx) + y * 2) % 5 < 1.2 ? lit(olive, 0.55) : lit(olive, u > 0 ? 0.85 : 1.05))))
    const strips: Fill = (x, y) => { const u = Math.abs(x + 0.5 - hx), k = (u - (y - hy) * 0.16 + 60) % 5; return k < 1.3 ? black : k < 3.4 ? hex('#d3e6ee') : hex('#6f9fb8') }
    for (const [u, v] of [[-9, -17], [-5, -20], [0, -22], [5, -20], [9, -17]]) before(p, q => bar(q, [hx + u * 0.6, hy - 10], [hx + u, hy + v], 2.6, silver, 0.8))
    if (back) { before(p, q => q.poly([[hx - 9, hy - 3], [hx - 5, hy - 11], [hx + 5, hy - 11], [hx + 9, hy - 3], [hx + 11, hy + 10], [hx + 8, hy + 21], [hx + 4, hy + 15], [hx, hy + 23], [hx - 4, hy + 15], [hx - 8, hy + 21], [hx - 11, hy + 10]], strips)); return }
    before(p, q => q.poly([[cx - 8, Y(37)], [cx + 8, Y(37)], [cx + 3, Y(43)], [cx, Y(49)], [cx - 3, Y(43)]], slab(silver, cx - 8, 16)))
    before(p, q => { q.poly([[hx - 7, hy - 6], [hx + 7, hy - 6], [hx + 7, hy + 3], [hx + 3, hy + 11], [hx, hy + 13], [hx - 3, hy + 11], [hx - 7, hy + 3]], ball(face, hx, hy + 1, 8, 12)); for (const u of [-1, 1]) { q.rect(u < 0 ? hx - 5 : hx + 2, hy + 1, 3, 2, hex('#ff8a30')); q.rect(u < 0 ? hx - 4 : hx + 3, hy + 1, 1, 2, INK); q.line(hx - 0.5 + u * 5.5, hy - 1, hx - 0.5 + u * 1.5, hy, black); for (const [m, n] of [[6, 4], [4, 6], [5, 8]]) q.rect(hx - 0.5 + u * m, hy + n, 1, 1, hex('#2f5f78')) } q.rect(hx - 1, hy + 2, 2, 4, lit(face, 1.25)); q.rect(hx - 2, hy + 8, 4, 1, hex('#5c3468')); q.rect(hx - 1, hy + 9, 2, 1, hex('#7a4a84')); q.poly([[hx - 2, hy - 6], [hx + 2, hy - 6], [hx, hy - 1]], hex('#2f5f78')) })
    for (const u of [-1, 1]) before(p, q => q.poly([[hx, hy - 13], [hx + u * 6, hy - 11], [hx + u * 10, hy - 3], [hx + u * 12, hy + 9], [hx + u * 9, hy + 20], [hx + u * 7, hy + 12], [hx + u * 6, hy + 2], [hx + u * 3, hy - 5], [hx, hy - 8]], strips))
  } },

  /** A mountain of dark green shag that has torn itself loose: one shackled fist up in the air with its broken chain swinging, heavy links still wound about the other arm, ram's horns and boar's tusks around a roaring mouth, and the light of a fire along its edges. */
  ghorClanRampager: { w: 120, h: 102, body: 42, glow: 0.06, paint(p, view, step) {
    const s = legs(step), d = sink(step), back = view === 'back', side = view === 'side', e = back ? -1 : 1, w = [0, 1, 0, -1][step % 4], foot = 99, cx = side ? 52 : back ? 62 : 58
    const fur = hex('#4b5638'), hide = hex('#5a6540'), fire = hex('#e0602a'), bone = hex('#a68a64'), iron = hex('#8a6a58'), fang = hex('#f0e4c4'), claw = hex('#2c2622')
    const X = (u: number) => cx + e * u, Y = (v: number) => v + d, M = (at: Pt[]): Pt[] => at.map(([u, v]) => [X(u), v])
    // The fire is below and to one side.
    const coat = (t = 1): Fill => shag(lit(fur, t), (x, y) => (y - 58) / 48 + (e * (x - cx)) / 110 - 0.02, fire)
    const shackle = (a: Pt, b: Pt, r: number) => before(p, q => { bar(q, a, b, r, slab(iron, Math.min(a[0], b[0]) - r / 2, r)); const g: Pt = [(a[0] + b[0]) / 2, (a[1] + b[1]) / 2]; q.rect(g[0] - 1, g[1] - 1, 2, 2, lit(iron, 1.6)) })
    const fist = (x: number, y: number, t: number, down = false) => before(p, q => { q.ellipse(x, y, 9, 8, ball(lit(hide, t), x, y, 9, 8)); for (let i = 0; i < 4; i++) { const u = x - 7 + i * 4.2; q.rect(u, down ? y + 1 : y - 7, 3, 7, lit(hide, t * (i % 2 ? 1.1 : 0.92))); q.rect(u + 3, down ? y + 1 : y - 7, 1, 7, lit(hide, t * 0.45)); q.poly(down ? [[u, y + 7], [u + 3, y + 7], [u + 1, y + 11]] : [[u, y + 1], [u + 3, y + 1], [u + 1, y + 5]], claw) } })
    const leg = (x0: number, x: number, lift: number, t: number) => before(p, q => { const y = foot - lift; limb(q, [[x0, 74], [(x0 + x) / 2 + (side ? 3 : 0), 83], [x, y - 7]], 21, coat(t), 15); tufts(q, [[x - 7, y - 5], [x - 2, y - 4], [x + 3, y - 5], [x + 7, y - 6]], -1, 6, coat(t)); q.poly([[x - 8, y - 4], [x + 8, y - 4], [x + (side ? 13 : 10), y + 1], [x - 9, y + 1]], lit(hide, t * 0.85)); for (const u of side ? [3, 7, 11] : [-8, -3, 2, 7]) q.rect(x + u, y - 1, 3, 2, claw) })
    if (side) {
      const hx = 80, hy = 38 + d
      // The far arm, with the chain around it.
      before(p, q => { limb(q, [[62, Y(44)], [78, 62], [86, 76 + w]], 16, coat(0.75), 13) }); shackle([83, 69 + w], [86, 74 + w], 16); fist(88, 82 + w, 0.8, true); chain(p, [[74, 56], [90, 62], [78, 68], [94, 73]], 3.6, iron); chain(p, [[94, 74], [103, 70 + w], [110, 58 - w * 2], [115, 46 - w * 2]], 4, iron, 2.2)
      leg(52, 56 - s * 9, s > 0 ? 3 : 0, 0.72); leg(44, 42 + s * 9, s < 0 ? 3 : 0, 1)
      before(p, q => { q.poly(curve([[34, 82], [25, 68], [25, 50], [34, 34], [50, 27 + d], [66, 31 + d], [74, 44], [72, 60], [64, 76], [54, 84], [34, 82]], 6), coat()); tufts(q, [[28, 42], [25, 52], [24, 62], [27, 72], [32, 80]], -6, 6, coat(), 6); tufts(q, [[38, 82], [45, 84], [52, 84], [59, 79]], 1, 9, coat(), 7) })
      // The head, thrust out and roaring.
      before(p, q => { q.ellipse(hx - 8, hy, 15, 14, coat()); tufts(q, [[hx - 18, hy + 10], [hx - 12, hy + 13], [hx - 6, hy + 14]], -2, 10, coat(), 7) })
      horn(p, [[hx - 8, hy + 7], [hx + 2, hy + 17], [hx + 14, hy + 17], [hx + 21, hy + 8]], 6, lit(bone, 0.8))
      before(p, q => { q.poly([[hx - 4, hy + 6], [hx + 12, hy + 12 + w], [hx + 15, hy + 9 + w], [hx + 15, hy + 14 + w], [hx + 8, hy + 19 + w], [hx - 5, hy + 15]], lit(hide, 0.85)); q.poly([[hx - 2, hy + 2], [hx + 14, hy + 2], [hx + 12, hy + 12 + w], [hx, hy + 9]], hex('#6a1f1c')); for (const u of [2, 6, 10]) q.poly([[hx + u, hy + 13 + w], [hx + u + 3, hy + 13 + w], [hx + u + 1, hy + 7 + w]], fang) })
      before(p, q => { q.poly([[hx - 10, hy - 4], [hx - 4, hy - 13], [hx + 5, hy - 11], [hx + 13, hy - 6], [hx + 19, hy - 5], [hx + 20, hy + 1], [hx + 16, hy + 4], [hx, hy + 4]], ball(hide, hx + 4, hy - 3, 16, 9)); q.rect(hx + 16, hy - 3, 2, 2, INK); q.line(hx + 2, hy - 8, hx + 11, hy - 5, INK, 2); q.rect(hx + 5, hy - 5, 4, 2, hex('#ffc03a')); q.rect(hx + 7, hy - 5, 1, 2, INK); for (const u of [3, 7, 11, 15]) q.poly([[hx + u - 1, hy + 3], [hx + u + 2, hy + 3], [hx + u + 1, hy + 9]], fang); for (const u of [10, 13]) q.line(hx + u, hy - 5, hx + u + 1, hy - 1, lit(hide, 0.6)) })
      horn(p, [[hx + 9, hy + 13 + w], [hx + 19, hy + 13 + w], [hx + 24, hy + 4 + w], [hx + 21, hy - 3 + w]], 5, fang, 5)
      horn(p, [[hx - 3, hy - 9], [hx - 13, hy - 15], [hx - 22, hy - 7], [hx - 20, hy + 5], [hx - 9, hy + 7], [hx - 7, hy - 1]], 8, bone, 12)
      // The near arm is the one that got away.
      before(p, q => { limb(q, [[43, Y(43)], [27, 32], [26, 19 - w]], 18, coat(1.08), 12); tufts(q, [[34, 46], [28, 42], [23, 38], [20, 33]], -2, 9, coat(), 7) })
      p.ellipse(45, 45, 12, 11, coat()); shackle([26, 24 - w], [26, 18 - w], 15); fist(26, 12 - w, 1.05); chain(p, [[18, 23 - w], [14 - w, 32], [15 + w * 2, 44], [9 + w * 3, 56]], 4.2, iron, 3); return
    }
    const hx = X(4), hy = 42 + d
    const upper = () => { before(p, q => { limb(q, M([[-22, Y(42)], [-37, 35], [-40, 21 - w]]), 19, coat(1.08), 12); tufts(q, M([[-22, 51], [-29, 47], [-36, 44], [-41, 39]]), e * -1, 10, coat(), 7) }); shackle([X(-40), 26 - w], [X(-40), 20 - w], 16); fist(X(-40), 14 - w, 1.05); chain(p, M([[-47, 25 - w], [-51 + w, 35], [-49 - w, 47], [-51 + w * 2, 60]]), 4.2, iron, 3) }
    const lower = () => { before(p, q => { limb(q, M([[23, Y(44)], [34, 58], [35, 74 + w]]), 19, coat(0.95), 14); tufts(q, M([[42, 54], [43, 62], [42, 70]]), e * 5, 7, coat(0.9), 5) }); shackle([X(35), 72 + w], [X(35), 78 + w], 17); fist(X(35), 86 + w, 0.95, true); chain(p, M([[25, 52], [42, 56], [26, 63], [44, 68]]), 4, iron); chain(p, M([[43, 70], [50, 74 + w], [54, 64 - w], [51, 52 - w * 2], [55, 40 - w * 2]]), 4, iron, 2.2) }
    if (back) { upper(); lower() }
    for (const u of [-1, 1]) leg(X(u * 12), X(u * 14), u * s > 0 ? 3 : 0, u > 0 ? 0.9 : 1)
    before(p, q => { q.poly(curve(M([[-20, 84], [-28, 66], [-31, 46], [-22, 30 + d], [0, 24 + d], [22, 30 + d], [31, 46], [28, 66], [20, 84], [0, 88], [-20, 84]]), 6), coat()); tufts(q, M([[-29, 54], [-28, 63], [-25, 72]]), e * -5, 7, coat(), 6); tufts(q, M([[29, 54], [28, 63], [25, 72]]), e * 5, 7, coat(), 6); tufts(q, M([[-15, 84], [-8, 86], [0, 87], [8, 86], [15, 84]]), 0, 9, coat(), 8) })
    if (back) {
      for (const u of [-1, 1]) horn(p, [[hx + u * 8, 27 + d], [hx + u * 17, 20 + d], [hx + u * 25, 27 + d], [hx + u * 22, 38 + d]], 8, bone, 10)
      before(p, q => { q.ellipse(hx, 29 + d, 13, 11, coat(1.1)); tufts(q, [[hx - 9, 38 + d], [hx - 3, 39 + d], [hx + 3, 39 + d], [hx + 9, 38 + d]], 0, 11, coat(1.1), 8) }); return
    }
    upper(); lower()
    for (const u of [-1, 1]) horn(p, [[hx + u * 10, hy + 4], [hx + u * 21, hy + 14], [hx + u * 28, hy + 8], [hx + u * 29, hy - 3]], 6, lit(bone, 0.82))
    before(p, q => { q.ellipse(hx, hy - 2, 16, 15, coat(1.05)); tufts(q, [[hx - 13, hy + 7], [hx - 7, hy + 17], [hx, hy + 20], [hx + 7, hy + 17], [hx + 13, hy + 7]], 0, 11, coat(), 8) })
    before(p, q => { q.poly([[hx - 11, hy + 3], [hx + 11, hy + 3], [hx + 11, hy + 14 + w], [hx + 6, hy + 20 + w], [hx - 6, hy + 20 + w], [hx - 11, hy + 14 + w]], lit(hide, 0.85)); q.poly([[hx - 9, hy + 2], [hx + 9, hy + 2], [hx + 8, hy + 13 + w], [hx + 4, hy + 16 + w], [hx - 4, hy + 16 + w], [hx - 8, hy + 13 + w]], hex('#6a1f1c')); q.ellipse(hx, hy + 13 + w, 4, 2.5, hex('#b5483c')); for (const u of [-6, -2, 2, 6]) q.poly([[hx + u - 1.5, hy + 17 + w], [hx + u + 1.5, hy + 17 + w], [hx + u, hy + 11 + w]], fang) })
    before(p, q => { q.poly([[hx - 12, hy - 8], [hx - 5, hy - 14], [hx + 5, hy - 14], [hx + 12, hy - 8], [hx + 11, hy], [hx + 8, hy + 5], [hx - 8, hy + 5], [hx - 11, hy]], ball(hide, hx, hy - 4, 13, 11)); for (const u of [-1, 1]) { q.line(hx - 0.5 + u * 10, hy - 9, hx - 0.5 + u * 3, hy - 5, INK, 1); q.line(hx - 0.5 + u * 10, hy - 8, hx - 0.5 + u * 3, hy - 4, INK, 1); q.rect(u < 0 ? hx - 8 : hx + 4, hy - 5, 4, 2, hex('#ffc03a')); q.rect(u < 0 ? hx - 6 : hx + 5, hy - 5, 1, 2, INK) } q.ellipse(hx, hy + 1, 6, 3.6, lit(hide, 1.15)); q.rect(hx - 4, hy, 2, 2, INK); q.rect(hx + 2, hy, 2, 2, INK); for (const v of [-4, -2]) q.rect(hx - 2, hy + v, 4, 1, lit(hide, 0.6)); tufts(q, [[hx - 3, hy - 13], [hx, hy - 12], [hx + 3, hy - 13]], 0, 7, coat(1.15), 4); for (const u of [-1, 1]) tufts(q, [[hx + u * 10, hy - 2], [hx + u * 9, hy + 1]], u, 7, coat(1.1), 4); for (const u of [-7, -3, 1, 5]) q.poly([[hx + u - 0.5, hy + 4], [hx + u + 2.5, hy + 4], [hx + u + 1, hy + 10]], fang) })
    for (const u of [-1, 1]) { horn(p, [[hx + u * 7, hy + 15 + w], [hx + u * 15, hy + 14 + w], [hx + u * 18, hy + 6 + w], [hx + u * 14, hy - 1 + w]], 5, fang, 5); before(p, q => tufts(q, [[hx + u * 3, hy + 19 + w], [hx + u * 7, hy + 17 + w]], 0, 8, coat(1.1), 5)); horn(p, [[hx + u * 7, hy - 12], [hx + u * 15, hy - 20], [hx + u * 25, hy - 14], [hx + u * 25, hy - 3], [hx + u * 17, hy - 1], [hx + u * 16, hy - 8]], 8, lit(bone, u > 0 ? 0.9 : 1), 12) }
  }, spark(p, view, step) {
    // Embers that have come along from the pit.
    for (let i = 0; i < 8; i++) { const x = 20 + ((i * 31) % 84), y = 96 - ((i * 17 + step * 6) % 40); if (i % 3 === 0 || !p.solid(x, y)) p.set(x + (view === 'back' ? 3 : 0), y, i % 2 ? hex('#ffb040') : hex('#f0642a')) }
  } },

  /** A bald white vampire afloat with his arms thrown wide: blank eyes and a sour mouth over a collar of black thorns, quills fanned out behind it, hooked gauntlets with long claws, skulls at his belt, a ragged cape, and a yellow-green mist where his feet should be. */
  duskmantleSeer: { w: 120, h: 102, body: 54, flies: true, glow: 0.1, paint(p, view, step) {
    const d = sink(step), back = view === 'back', side = view === 'side', e = back ? -1 : 1, w = [0, 1, 0, -1][step % 4], cx = side ? 54 : 58, a = (step * Math.PI) / 2
    const skin = hex('#dcc8bc'), robe = hex('#3a3450'), armor = hex('#56605a'), dark = hex('#23202e'), quill = hex('#8c8a80'), mist = hex('#c3d672'), bone = hex('#a8ac94')
    const X = (u: number) => cx + e * u, Y = (v: number) => v + d, M = (at: Pt[]): Pt[] => at.map(([u, v]) => [X(u), v])
    const gown = (x0: number): Fill => { const f = folds(robe, x0, 20, 7, w) as (x: number, y: number) => RGB; return (x, y) => { const g = (y - 74 + Math.sin(x * 0.35 + a) * 3) / 20; return g > 0 ? mix(f(x, y), mist, Math.min(0.9, Math.ceil(g * 4) / 4)) : f(x, y) } }
    const mail: Fill = (x, y) => { const k = (Math.floor(y + Math.abs(x + 0.5 - cx) * 0.6) + 600) % 5; return k < 1 ? dark : k === 1 ? lit(armor, 1.4) : k > 3 ? lit(armor, 0.75) : armor }
    const thorn = (q: Pixels, x: number, y: number, u: number, v: number, wide = 4, f: Fill = armor) => { const n = Math.hypot(u, v) || 1; q.poly([[x - (v / n) * wide / 2, y + (u / n) * wide / 2], [x + (v / n) * wide / 2, y - (u / n) * wide / 2], [x + u, y + v]], f) }
    const quills = (x: number, y: number, at: Pt[]) => before(p, q => { for (const [u, v] of at) { bar(q, [x, y], [x + u, y + v], 3, quill, 1); q.line(x + u * 0.55, y + v * 0.55, x + u, y + v, lit(quill, 1.4)) } })
    // An arm from the shoulder: bare and banded, then a gauntlet full of hooks, then the claws.
    const arm = (at: Pt[], up: number, t: number, claws: Pt[], glove: boolean) => {
      const [m, n] = [at[1], at[2]], g = (k: number): Pt => [m[0] + (n[0] - m[0]) * k, m[1] + (n[1] - m[1]) * k]
      before(p, q => { limb(q, [at[0], m], 8, lit(skin, t), 7); for (const k of [0.55, 0.8]) bar(q, [at[0][0] + (m[0] - at[0][0]) * k, at[0][1] + (m[1] - at[0][1]) * k], [at[0][0] + (m[0] - at[0][0]) * (k + 0.1), at[0][1] + (m[1] - at[0][1]) * (k + 0.1)], 8, dark) })
      const dir = Math.sign(n[0] - m[0]) || 1
      before(p, q => { for (const [k, l] of [[0.1, 8], [0.45, 10], [0.8, 7]]) { const [x, y] = g(k); thorn(q, x, y, -dir * 3, l + 3, 5, lit(armor, t * 1.1)); thorn(q, x, y, -dir * 4, -l, 4, lit(armor, t * 0.9)) } bar(q, g(-0.05), g(1), 9, (x, y) => lit((mail as (x: number, y: number) => RGB)(x, y), t), 7) })
      before(p, q => { const f = glove ? lit(armor, t) : lit(skin, t); q.ellipse(n[0] + dir * 2, n[1], 4.6, 4.2, f); for (const [u, v] of claws) { rope(q, [n, [n[0] + u * 0.75 + dir * 2, n[1] + v * 0.5], [n[0] + u, n[1] + v]], 2.6, 1, k => (k > 0.62 ? (glove ? lit(bone, 1.1) : dark) : k > 0.5 && glove ? dark : f)) } if (glove) for (const u of [-3, 0, 3]) thorn(q, n[0] + u, n[1] + 2, -dir * 2 + u * 0.5, up * 8, 3, lit(armor, 1.2)) })
    }
    const cape = (at: Pt[], holes: Pt[]) => { const q = new Pixels(p.w, p.h); q.poly(at, folds(lit(robe, 0.72), cx, 24, 8, w)); for (const [x, y] of holes) for (let j = -2; j < 3; j++) for (let i = -1; i < 2; i++) if (Math.abs(i) + Math.abs(j) < 3) q.data[(Math.round(y + j) * q.w + Math.round(x + i)) * 4 + 3] = 0; before(p, r => r.data.set(q.data)) }
    const skullAt = (x: number, y: number, r: number) => before(p, q => { q.ellipse(x, y, r, r, ball(bone, x, y, r, r)); q.rect(x - r * 0.5, y + r * 0.6, r, 2, bone); q.rect(x - r * 0.65, y - 0.5, 1.4, 2, INK); q.rect(x + r * 0.3, y - 0.5, 1.4, 2, INK) })
    if (side) {
      const hx = 60, hy = 24 + d
      quills(50, Y(36), [[-29, -14], [-27, -23], [-20, -30], [-11, -34]])
      arm([[58, Y(43)], [76, Y(38)], [92, 27 - w]], 1, 0.74, [[3, -10], [8, -8], [11, -3], [9, 4]], true)
      cape([[44, Y(38)], [54, Y(38)], [50, 66], [42, 88], [34 + w, 82], [28 + w, 90], [22 + w, 80], [12 + w * 2, 80], [18 + w, 70], [8 + w * 2, 64], [26, 54]], [[24, 72], [29, 66], [22, 66]])
      before(p, q => q.poly([[44, Y(42)], [62, Y(42)], [62, Y(54)], [60, Y(62)], [68 + w, 92], [60, 96], [44, 96], [34 + w, 91], [44, Y(62)]], gown(54)))
      before(p, q => { q.poly([[45, Y(40)], [62, Y(39)], [64, Y(48)], [61, Y(59)], [46, Y(59)]], mail) })
      before(p, q => { q.poly([[44, Y(57)], [62, Y(57)], [63, Y(63)], [44, Y(63)]], armor); thorn(q, 46, Y(60), -7, 2, 5); thorn(q, 61, Y(64), 2, 16, 5, bone) }); skullAt(61, Y(60), 3.6); skullAt(53, Y(61), 3)
      // Plates of thorns on the shoulder, and a ringed collar.
      before(p, q => { q.poly([[40, Y(43)], [46, Y(36)], [60, Y(35)], [66, Y(40)], [64, Y(46)], [56, Y(49)], [46, Y(48)]], mail); for (const [x, y, u, v] of [[44, 40, -11, -3], [45, 44, -10, 4], [51, 47, -3, 9], [59, 47, 2, 8], [64, 42, 9, 2]]) thorn(q, x, Y(y), u, v, 6, lit(armor, 1.15)) })
      before(p, q => { q.poly([[hx - 9, hy + 7], [hx + 5, hy + 10], [hx + 6, hy + 15], [hx - 10, hy + 15]], dark); for (const v of [9, 12]) q.line(hx - 9, hy + v, hx + 5, hy + v + 1, lit(armor, 1.3)) })
      before(p, q => { q.poly([[hx - 9, hy - 3], [hx - 6, hy - 10], [hx, hy - 12], [hx + 6, hy - 9], [hx + 7, hy - 3], [hx + 10, hy + 2], [hx + 7, hy + 4], [hx + 7, hy + 8], [hx + 4, hy + 11], [hx - 3, hy + 10], [hx - 7, hy + 5]], ball(skin, hx - 1, hy, 10, 13)); q.line(hx + 2, hy - 3, hx + 7, hy - 1, lit(skin, 0.45)); q.rect(hx + 4, hy - 1, 3, 2, WHITE); q.line(hx + 4, hy + 7, hx + 7, hy + 6, hex('#5a3040')); q.line(hx + 1, hy + 3, hx + 3, hy + 8, lit(skin, 0.7)); q.ellipse(hx - 4, hy + 1, 2, 3, lit(skin, 0.75)) })
      arm([[52, Y(44)], [68, Y(54)], [86, 51 + w]], -1, 1, [[2, -11], [8, -11], [12, -6], [12, 1]], false); return
    }
    const hx = X(-1), hy = 24 + d
    const low = () => arm(M([[-13, Y(42)], [-30, Y(46)], [-43, 43 + w]]), -1, 1, M([[1, -11], [-5, -11], [-10, -7], [-11, 0]]).map(([x, y]) => [x - cx, y]), false)
    const high = () => arm(M([[13, Y(42)], [30, Y(33)], [42, 23 - w]]), 1, 0.92, M([[1, -12], [7, -11], [12, -6], [13, 0]]).map(([x, y]) => [x - cx, y]), true)
    const wrap = () => cape(M([[10, Y(38)], [24, Y(40)], [32, 54], [43 - w, 66], [51 - w * 2, 70], [44 - w, 75], [50 - w * 2, 83], [39 - w, 81], [36 - w, 91], [28, 85], [20, 92], [8, 80]]), M([[32, 62], [36, 66], [31, 69]]))
    const spread: Pt[] = [[-27, -17], [-21, -27], [-10, -33], [8, -34], [19, -29], [27, -19]]
    if (!back) { quills(cx, Y(38), spread); wrap() } else { low(); high() }
    before(p, q => q.poly(M([[-10, Y(42)], [11, Y(42)], [10, Y(60)], [18 + w, 90], [13, 97], [4, 94], [-4, 97], [-13, 95], [-16 + w, 89], [-9, Y(60)]]), gown(cx)))
    before(p, q => { q.poly([[cx - 12, Y(39)], [cx + 12, Y(39)], [cx + 11, Y(50)], [cx + 9, Y(60)], [cx - 9, Y(60)], [cx - 11, Y(50)]], back ? lit(robe, 0.9) : mail) })
    if (!back) {
      // The belt: three skulls, and below it a frame like a spider's legs.
      before(p, q => { q.poly([[cx - 11, Y(57)], [cx + 11, Y(57)], [cx + 10, Y(63)], [cx, Y(68)], [cx - 10, Y(63)]], armor); for (const u of [-1, 1]) { thorn(q, cx + u * 10, Y(60), u * 7, 3, 5); q.line(cx + u * 2, Y(66), cx + u * 7, Y(71), bone); q.line(cx + u * 7, Y(71), cx + u * 4, Y(83), bone); q.line(cx + u, Y(67), cx + u * 3, Y(73), bone); q.line(cx + u * 3, Y(73), cx + u * 1.5, Y(79), bone) } })
      skullAt(cx - 7, Y(59), 3.2); skullAt(cx + 7, Y(59), 3.2); skullAt(cx, Y(62), 4.4); low(); high()
    } else { cape(M([[-13, Y(38)], [14, Y(38)], [28, 56], [43 - w, 66], [51 - w * 2, 70], [44 - w, 75], [49 - w * 2, 83], [38 - w, 81], [33 - w, 91], [22, 84], [12, 91], [3, 85], [-6, 91], [-15, 86], [-14, 60]]), M([[32, 64], [36, 68], [31, 71]])); quills(cx, Y(40), spread) }
    for (const u of [-1, 1]) before(p, q => { const f = lit(armor, u > 0 ? 0.95 : 1.1); q.poly([[cx + u * 2, Y(38)], [cx + u * 11, Y(35)], [cx + u * 15, Y(38)], [cx + u * 14, Y(44)], [cx + u * 7, Y(47)], [cx, Y(50)]], (x, y) => lit((mail as (x: number, y: number) => RGB)(x, y), u > 0 ? 0.9 : 1.1)); for (const [x, y, i, j] of [[9, 36, 7, -9], [13, 37, 10, -5], [14, 41, 8, 1], [11, 45, 4, 8], [5, 47, 1, 9]]) thorn(q, cx + u * x, Y(y), u * i, j, 6, f) })
    before(p, q => { q.poly([[hx - 7, hy + 7], [hx + 7, hy + 7], [hx + 9, hy + 16], [hx - 9, hy + 16]], dark); for (const v of [9, 12, 15]) q.line(hx - 7, hy + v, hx + 6, hy + v, lit(armor, 1.3)) })
    before(p, q => {
      q.poly([[hx - 8, hy - 4], [hx - 5, hy - 11], [hx, hy - 13], [hx + 5, hy - 11], [hx + 8, hy - 4], [hx + 7, hy + 4], [hx + 4, hy + 11], [hx - 4, hy + 11], [hx - 7, hy + 4]], ball(skin, hx, hy, 9, 13))
      if (back) { q.line(hx - 3, hy + 6, hx + 3, hy + 6, lit(skin, 0.7)); return }
      for (const u of [-1, 1]) { const x = hx - 0.5; q.line(x + u * 6, hy - 4, x + u * 1.5, hy - 1, lit(skin, 0.4)); q.rect(u < 0 ? hx - 6 : hx + 2, hy - 1, 4, 3, lit(skin, 0.4)); q.rect(u < 0 ? hx - 5 : hx + 2, hy - 1, 3, 2, WHITE); q.line(x + u * 5, hy + 4, x + u * 3.5, hy + 8, lit(skin, 0.66)); q.rect(x + u * 3.5, hy + 8, 1, 1, hex('#5a3040')) } q.rect(hx - 1, hy, 2, 4, lit(skin, 1.2)); q.rect(hx - 1, hy + 4, 2, 1, lit(skin, 0.6)); q.rect(hx - 3, hy + 7, 6, 1, hex('#5a3040')); q.line(hx + 1, hy - 11, hx + 3, hy - 7, lit(skin, 0.72)); q.rect(hx - 2, hy - 6, 4, 1, lit(skin, 0.75))
    })
  }, spark(p, view, step) {
// The mist is thick in its middle and comes apart at its edges.
    const c = view === 'side' ? 52 : 58, a = (step * Math.PI) / 2, tone = [hex('#8fa24e'), hex('#b4c860'), hex('#dcec94')]
    for (let y = 72; y < 100; y++) for (let x = c - 34; x < c + 36; x++) {
      const v = 1.15 - Math.hypot((x - c) / 34, (y - 93) / 13) + Math.sin(x * 0.27 + y * 0.35 + a) * 0.16 + Math.sin(x * 0.13 - y * 0.5 - a) * 0.14
      if (v > 0.5 || (v > 0.3 && (x + y) % 2) || (v > 0.16 && x % 3 === 0 && (y + x / 3) % 3 === 0)) p.set(x, y, tone[v > 0.98 ? 2 : v > 0.66 ? 1 : 0])
    }
    for (let i = 0; i < 8; i++) { const x = c - 26 + ((i * 19) % 52), y = 86 - ((i * 7 + step * 4) % 24); p.set(x, y, i % 2 ? tone[2] : tone[1]) }
  } },
} satisfies Record<string, Beast>
