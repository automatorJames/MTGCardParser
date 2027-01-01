import { type Fill, hex, lit, mix, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, EMBER, FLAME, GOLD, INK, legs, orb, sink, slab, WHITE } from './tools.ts'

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
/** A smooth way through some points, as so many more of them. */
const curve = (at: Pt[], n = 6): Pt[] => {
  const out: Pt[] = []
  for (let i = 0; i + 1 < at.length; i++) {
    const a = at[Math.max(0, i - 1)], b = at[i], c = at[i + 1], e = at[Math.min(at.length - 1, i + 2)]
    for (let k = 0; k < n; k++) { const t = k / n, f = (j: 0 | 1) => 0.5 * (2 * b[j] + (c[j] - a[j]) * t + (2 * a[j] - 5 * b[j] + 4 * c[j] - e[j]) * t * t + (3 * b[j] - a[j] - 3 * c[j] + e[j]) * t ** 3); out.push([f(0), f(1)]) }
  }
  return [...out, at[at.length - 1]]
}

/** An angel's wing along its upper edge: wine red by the shoulder, cream at the long quills. */
const wing = (q: Pixels, edge: Pt[], k: number, long: number) => {
  const c = curve(edge, 5), n = c.length - 1, wine = hex('#7d3540'), rose = hex('#bd8f8c'), cream = hex('#f1e5d3')
  const tone = (t: number): RGB => (t < 0.55 ? mix(wine, rose, t / 0.55) : mix(rose, cream, Math.min(1, (t - 0.55) / 0.35)))
  const quill = (i: number, size: number, f: RGB, wide: number) => { const t = i / n, a = 1.62 - 1.2 * t ** 1.7, l = long * size * (0.72 + 0.42 * Math.sin(t * 2.5)); bar(q, c[i], [c[i][0] + k * Math.cos(a) * l, c[i][1] + Math.sin(a) * l], wide, f, 2) }
  for (let i = n; i >= 0; i--) quill(i, 1, lit(tone(i / n), i % 2 ? 1 : 0.8), 4.6)
  for (let i = n; i >= 0; i--) quill(i, 0.55, lit(tone(i / n * 0.8), i % 2 ? 0.92 : 0.74), 4)
  for (let i = n; i > 0; i--) bar(q, c[i - 1], c[i], 3.4, lit(tone(i / n * 0.9), 1.1))
}
/** A small skeleton soldier, bent and trudging; one has kept his helmet. */
const bones = (p: Pixels, x: number, foot: number, k: number, step: number, helmet: boolean, face: boolean) => {
  const bone = hex('#d3cbb2'), dim = hex('#8f8873'), rag = hex('#4c4650'), s = legs(step), d = sink(step), y = foot - 15 + d
  for (const u of [-1, 1]) before(p, q => limb(q, [[x + u * 2, y + 8], [x + u * 2 + s * u * 1.5 + k, y + 11], [x + u * 2.4 + s * u * 2, foot - (s * u > 0 ? 1 : 0)]], 2, u * k > 0 ? dim : bone))
  before(p, q => { q.rect(x - 1, y - 2, 2, 10, dim); for (let i = 0; i < 3; i++) q.rect(x - 4 + (i === 2 ? 1 : 0), y - 1 + i * 2.4, i === 2 ? 6 : 8, 1, bone); q.rect(x - 3, y + 6, 6, 3, rag) })
  before(p, q => limb(q, [[x + k * 4, y], [x + k * 6, y + 4 + s], [x + k * 8, y + 7 + s]], 2, bone)); before(p, q => limb(q, [[x - k * 4, y], [x - k * 5, y + 5 - s], [x - k * 3, y + 8 - s]], 2, dim))
  if (helmet) before(p, q => q.poly([[x - 6, y + 3], [x - 5, y - 2], [x, y - 3], [x + 5, y - 2], [x + 5, y + 1], [x, y]], hex('#6d6c78')))
  const hx = x + k * 2, hy = y - 7
  before(p, q => { q.ellipse(hx, hy, 4.6, 4.4, ball(bone, hx, hy, 5, 5)); q.rect(hx - 2 + k, hy + 3, 5, 3, bone) })
  if (face) { p.rect(hx - 2 + k, hy, 2, 2, INK); p.rect(hx + 1 + k, hy, 2, 2, INK); for (let i = 0; i < 3; i++) p.rect(hx - 2 + k + i * 2, hy + 4, 1, 2, dim) }
  if (helmet) before(p, q => { q.ellipse(hx, hy - 2, 4.6, 4, slab(hex('#9c9aa6'), hx - 5, 10)); q.rect(hx - 4, hy - 1, 9, 3, [0, 0, 0]); q.rect(hx - 7, hy - 2, 14, 2, hex('#b9b8c4')) ; q.data.forEach((_, j) => { if (j % 4 === 3 && Math.floor(j / 4 / q.w) > hy - 1) q.data[j] = 0 }) })
}

// One of the hydra's heads, its jaws wide: (u, v) is so far forward and so far up from where the neck ends.
const HIDE = hex('#d9713a'), SUN = hex('#f0995a'), DUSK = hex('#7c6470'), SPINE = hex('#8c3d2c'), TOOTH = hex('#fff1cf'), THROAT = hex('#5c1620')
const jaws = (p: Pixels, [x, y]: Pt, a: number, k: number, gape: number) => before(p, q => {
  const c = Math.cos(a), s = Math.sin(a), P = (u: number, v: number): Pt => [x + k * (u * c - v * s), y - (u * s + v * c)], g = gape
  for (const [u, v, w, z] of [[-1, 4, -9, 8], [-3, 2, -10, 3], [2, 4, -3, 10], [-2, -3, -8, -6]]) bar(q, P(u, v), P(w, z), 3, SPINE, 1)
  q.poly([P(0, 1), P(11, 5), P(10 - g * 0.5, -5 - g), P(0, -4)], THROAT)
  q.poly([P(-4, 3), P(1, 6), P(6, 6), P(9, 8), P(13, 6), P(13, 3.5), P(6, 2), P(1, 0), P(-4, -3)], HIDE); q.poly([P(-3, 3), P(1, 6), P(6, 6), P(9, 8), P(12, 6), P(5, 4)], SUN)
  q.poly([P(-4, 1), P(1, -1), P(4, -4 - g * 0.4), P(11, -5 - g), P(11, -7 - g), P(4, -8 - g * 0.5), P(-3, -4)], HIDE)
  for (const [u, v] of [[12, 4], [9, 3.4], [6, 2.4]]) bar(q, P(u, v), P(u - 0.5, v - 3), 2, TOOTH, 1)
  for (const [u, v] of [[10, -5 - g], [7, -4 - g * 0.7]]) bar(q, P(u, v), P(u, v + 3), 2, TOOTH, 1)
  const e = P(3, 4); q.rect(e[0] - 1, e[1] - 1, 2, 2, hex('#ffe27a')); const n = P(11, 6); q.rect(n[0], n[1], 1, 1, INK)
})
/** The same head as it comes straight at you: horns all round, and the rest is mouth. */
const maw = (p: Pixels, x: number, y: number, r: number, gape: number) => before(p, q => {
  for (const [u, v, w, z] of [[-4, -4, -11, -9], [4, -4, 12, -7], [-2, -6, -4, -13], [2, -6, 5, -13], [0, -6, 0, -12], [-6, 0, -11, -1], [6, 0, 12, 1]]) bar(q, [x + u * r, y + v * r], [x + w * r, y + z * r], 3.4, SPINE, 1)
  const low = 12 + gape
  q.poly([[x - 7 * r, y - 3 * r], [x - 3 * r, y - 7 * r], [x + 3 * r, y - 7 * r], [x + 7 * r, y - 3 * r], [x + 6.4 * r, y + 5 * r], [x + 3.4 * r, y + low * r], [x, y + (low + 2) * r], [x - 3.4 * r, y + low * r], [x - 6.4 * r, y + 5 * r]], slab(HIDE, x - 7 * r, 14 * r))
  q.poly([[x - 4.6 * r, y + 1 * r], [x - 2 * r, y - 1.4 * r], [x + 2 * r, y - 1.4 * r], [x + 4.6 * r, y + 1 * r], [x + 4 * r, y + 6 * r], [x + 1.8 * r, y + (low - 1) * r], [x - 1.8 * r, y + (low - 1) * r], [x - 4 * r, y + 6 * r]], THROAT); q.ellipse(x, y + (low - 3.4) * r, 1.8 * r, 2.4 * r, hex('#b8484a'))
  for (const u of r < 1 ? [-3.6, 0, 3.6] : [-3.4, -1.2, 1.2, 3.4]) bar(q, [x + u * r, y - (Math.abs(u) < 2 ? 1.4 : 0) * r], [x + u * r, y + 2.6 * r], 2, TOOTH, 1)
  for (const u of [-1, 1]) for (const [v, w] of [[2.6, low - 2.5], [3.7, low - 5]]) bar(q, [x + u * v * r, y + w * r], [x + u * (v - 0.4) * r, y + (w - 2.6) * r], 2, TOOTH, 1)
  for (const u of [-1, 1]) { q.rect(x + u * 3.8 * r - 1, y - 4 * r, 3, 2, hex('#ffe27a')); q.rect(x + u * 3.8 * r, y - 4 * r, 1, 2, INK) } q.rect(x - 2, y - 3 * r, 1, 1, INK); q.rect(x + 1, y - 3 * r, 1, 1, INK)
})
/** And as it is seen from behind. */
const nape = (p: Pixels, x: number, y: number, r: number) => before(p, q => {
  for (const [u, v, w, z] of [[-4, -3, -11, -8], [4, -3, 11, -8], [-2, -5, -4, -12], [2, -5, 4, -12], [-5, 1, -11, 1], [5, 1, 11, 1]]) bar(q, [x + u * r, y + v * r], [x + w * r, y + z * r], 3.4, SPINE, 1)
  orb(q, x, y, 7 * r, 7.4 * r, HIDE); for (let i = -1; i < 2; i++) bar(q, [x, y + i * 4 * r], [x, y - 3 + i * 4 * r], 3, SPINE, 1)
})
/** A neck, wide where it starts: the sun on one side of it, dusk on the other, and folds across. */
const neck = (p: Pixels, at: Pt[], wide: number, end: number) => before(p, q => {
  const c = curve(at, 7), n = c.length - 1
  limb(q, c, wide, DUSK, end); limb(q, c.map(([x, y]): Pt => [x - wide * 0.14, y - wide * 0.1]), wide * 0.72, (x, y) => ((Math.floor(y) * 2 + Math.floor(x / 2)) % 7 === 0 ? lit(HIDE, 0.84) : HIDE), end * 0.86)
  limb(q, c.slice(Math.floor(n * 0.3)).map(([x, y]): Pt => [x - wide * 0.24, y - wide * 0.16]), wide * 0.16, SUN, end * 0.3)
})

export const MAGIC2014 = {
  /** An angel in pale scale and steel, a wine-red scarf at her neck, her long dark red hair blown to one side: great wings that turn from wine to cream, and a burning golden sword held low in both hands. */
  archangelOfThune: { w: 108, h: 68, body: 40, flies: true, glow: 0.12, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = side ? 55 : 54, e = back ? -1 : 1, d = sink(step), w = [0, 1.5, 0, -1.5][step % 4], X = (u: number) => cx + e * u, up = [3, 0, 4, 8][step % 4]
    const scale = hex('#cfc8c0'), dull = hex('#8f8880'), steel = hex('#b9bac4'), shine = hex('#f2f0ee'), wine = hex('#8a2232'), rose = hex('#c8506a'), black = hex('#3b2a38'), skin = hex('#f0cdb4'), lock = hex('#47202a'), red = hex('#8c2c34')
    const mail: Fill = (x, y) => ((x + (y % 4 < 2 ? 0 : 2)) % 4 === 0 && y % 2 ? dull : x > cx + 4 ? lit(scale, 0.86) : scale)
    const hairs = (q: Pixels, from: Pt, reach: number, n: number) => { for (let i = 0; i < n; i++) limb(q, curve([[from[0], from[1] + i * 1.5], [from[0] - e * reach * 0.5, from[1] + i * 2.2 - 2 + w * 0.6], [from[0] - e * (reach - Math.abs(i - 2) * 2), from[1] + i * 3 + 1 - w * (i % 2 ? 1 : -0.6)]], 6), 3.4, i % 3 === 1 ? red : i % 3 ? lock : lit(lock, 0.8), 1.2) }
    const sword = (q: Pixels, [x0, y0]: Pt, [x1, y1]: Pt) => {
      const n = Math.hypot(x1 - x0, y1 - y0), a = (x1 - x0) / n, b = (y1 - y0) / n, P = (u: number, v: number): Pt => [x0 + a * u - b * v, y0 + b * u + a * v]
      bar(q, P(-7, 0), P(0, 0), 2.2, hex('#5a3a34')); q.poly([P(3, -2.2), P(n - 3, -2.2), P(n + 2, 0), P(n - 3, 2.2), P(3, 2.2)], GOLD); q.poly([P(3, -1), P(n - 4, -1), P(n - 1, 0), P(n - 4, 1), P(3, 1)], hex('#fff3b4')); bar(q, P(2.5, -5), P(2.5, 5), 2.4, steel)
    }
    const boot = (q: Pixels, at: Pt[]) => { limb(q, at, 6, steel, 4.4); const [x, y] = at[at.length - 1]; q.poly([[x - 2, y - 2], [x + 2, y - 2], [x + (side ? 5 : 2), y + 4], [x - 1, y + 4]], dull); q.ellipse(at[1][0], at[1][1], 3.2, 3, shine); q.line(at[1][0] - 1, at[1][1] + 3, x - 1, y - 2, shine) }
    if (side) {
      before(p, q => wing(q, [[cx - 3, 31 + d], [cx - 3, 15 + up], [cx + 4, 5 + up], [cx + 20, 7 + up * 1.5]], 1, 18))
      before(p, q => { q.poly([[cx - 5, 42 + d], [cx + 5, 42 + d], [cx + 6, 54], [cx - 2, 63], [cx - 19 + w, 65], [cx - 12 + w, 54]], black); q.poly([[cx + 1, 44 + d], [cx + 6, 43 + d], [cx + 9 + w, 56], [cx + 3, 60]], rose); q.line(cx - 5, 47, cx - 14 + w, 62, lit(black, 1.3)) })
      before(p, q => boot(q, [[cx, 46 + d], [cx + 3, 53 + d], [cx - 1, 61 + d]]))
      before(p, q => { q.poly([[cx - 6, 28 + d], [cx + 5, 28 + d], [cx + 7, 35 + d], [cx + 4, 45 + d], [cx - 5, 45 + d]], mail); q.rect(cx - 5, 42 + d, 10, 2, hex('#6d4a42')) })
      before(p, q => wing(q, [[cx - 4, 31 + d], [cx - 12, 14 + up], [cx - 21, 6 + up], [cx - 32, 13 + up * 1.5]], -1, 23))
      before(p, q => sword(q, [cx + 12, 44 + d], [cx + 37, 56 + d]))
      before(p, q => { limb(q, [[cx, 32 + d], [cx + 4, 40 + d], [cx + 12, 43 + d]], 5, mail, 4.4); limb(q, [[cx + 8, 42 + d], [cx + 13, 44 + d]], 4.6, hex('#6a5650')) })
      before(p, q => { orb(q, cx - 1, 31 + d, 5.4, 4.4, steel); q.line(cx - 5, 33 + d, cx + 3, 33 + d, shine) })
      const hx = cx + 3, hy = 20 + d
      before(p, q => hairs(q, [hx - 2, hy - 5], 19, 7))
      before(p, q => { q.ellipse(hx + 1, hy, 6, 7, skin); q.rect(hx + 6, hy + 1, 2, 2, skin); q.poly([[hx - 5, hy + 8], [hx + 4, hy + 7], [hx + 4, hy + 10], [hx - 6, hy + 11]], wine) })
      before(p, q => { q.poly([[hx - 6, hy + 7], [hx - 7, hy - 3], [hx - 3, hy - 8], [hx + 3, hy - 8], [hx + 7, hy - 4], [hx + 2, hy - 4], [hx, hy + 1], [hx - 1, hy + 6]], lock); q.line(hx - 3, hy - 6, hx + 3, hy - 7, red, 2) })
      p.rect(hx + 4, hy, 2, 3, INK); p.rect(hx + 3, hy - 2, 3, 1, lock); p.rect(hx + 5, hy + 5, 2, 1, hex('#b04a50'))
      return
    }
    const hx = cx, hy = 20 + d
    const wings = () => { before(p, q => wing(q, [[X(-4), 31 + d], [X(-13), 14 + up], [X(-22), 7 + up], [X(-33), 15 + up * 1.6]], -e, 22)); before(p, q => wing(q, [[X(4), 31 + d], [X(12), 13 + up], [X(19), 4 + up], [X(32), 9 + up * 1.6]], e, 23)) }
    if (!back) wings()
    // The skirts, black with a rose lining, and one leg of steel before them.
    before(p, q => { q.poly([[cx - 6, 42 + d], [cx + 6, 42 + d], [X(9) + w, 64], [X(1) + w, 62], [X(-5) + w, 66], [X(-17) + w, 62], [X(-9), 52]], black); if (!back) q.poly([[X(2), 44 + d], [X(6), 43 + d], [X(10) + w, 56], [X(11) + w, 64], [X(6) + w, 60]], rose); for (const u of [-5, 0, 4]) q.line(X(u * 0.6), 48, X(u * 1.7 - 1) + w, 61, lit(black, 1.25)) })
    if (!back) before(p, q => boot(q, [[X(-2), 47 + d], [X(-4), 54 + d], [X(-3), 61 + d]])); else for (const k of [-1, 1]) p.rect(cx + k * 3 - 1, 61 + d, 3, 5, dull)
    if (back) { before(p, q => sword(q, [X(-9), 44 + d], [X(-36), 57 + d])); before(p, q => { for (const k of [-1, 1]) limb(q, [[cx + k * 7, 32 + d], [cx + k * 10, 39 + d], [X(k * e < 0 ? -9 : 4), 43 + d]], 5, mail, 4) }) }
    before(p, q => { q.poly([[cx - 8, 28 + d], [cx + 8, 28 + d], [cx + 6, 37 + d], [cx + 6, 45 + d], [cx - 6, 45 + d], [cx - 6, 37 + d]], mail); q.rect(cx - 6, 42 + d, 12, 2, hex('#6d4a42')); if (!back) { q.poly([[cx - 4, 44 + d], [cx + 1, 44 + d], [cx - 1, 52 + d]], steel); q.line(cx, 32 + d, cx, 41 + d, dull) } })
    if (back) { wings(); before(p, q => { q.ellipse(hx, hy, 7, 7.4, lock); hairs(q, [hx + e * 2, hy - 4], 20, 5); q.poly([[hx - 7, hy], [hx + 7, hy], [hx + 6, hy + 9], [hx + 2, hy + 14], [hx - 3, hy + 12], [hx - 6, hy + 8]], (x, y) => ((x + Math.floor(y / 5)) % 5 === 0 ? red : (x + 2) % 5 === 0 ? lit(lock, 0.8) : lock)); q.line(hx - 3, hy - 6, hx + 2, hy - 6, red, 2) }); return }
    before(p, q => { for (const k of [-1, 1]) orb(q, cx + k * 9, 31 + d, 4.6, 4, steel); for (const k of [-1, 1]) q.line(cx + k * 9 - 3, 33 + d, cx + k * 9 + 3, 33 + d, shine) })
    before(p, q => sword(q, [cx - 9, 46 + d], [cx - 36, 58 + d]))
    for (const k of [1, -1]) before(p, q => { limb(q, [[cx + k * 9, 34 + d], [cx + k * 9 - 1, 40 + d], [cx - (k < 0 ? 9 : 3), 44 + d]], 5, mail, 4.4); limb(q, [[cx + (k < 0 ? -9 : 1), 42.5 + d], [cx - (k < 0 ? 8 : 4), 45 + d]], 4.6, hex('#6a5650')) })
    before(p, q => hairs(q, [hx - 2, hy - 4], 21, 8))
    before(p, q => q.poly([[hx - 6, hy + 6], [hx + 6, hy + 6], [hx + 5, hy + 11], [hx, hy + 13], [hx - 5, hy + 11]], wine))
    before(p, q => { q.ellipse(hx + 1, hy + 1, 6, 7, skin); q.rect(hx + 5, hy, 2, 5, lit(skin, 0.86)) })
    before(p, q => { q.poly([[hx - 7, hy + 6], [hx - 7, hy - 4], [hx - 3, hy - 8], [hx + 4, hy - 8], [hx + 8, hy - 3], [hx + 8, hy + 1], [hx + 6, hy - 2], [hx + 3, hy - 5], [hx + 1, hy - 5], [hx - 3, hy - 2], [hx - 5, hy + 2], [hx - 5, hy + 7]], lock); q.line(hx - 3, hy - 7, hx + 3, hy - 7, red, 2) })
    p.rect(hx - 2, hy + 1, 2, 3, INK); p.rect(hx + 3, hy + 1, 2, 3, INK); p.set(hx - 1, hy + 1, WHITE); p.set(hx + 4, hy + 1, WHITE); p.rect(hx - 3, hy - 1, 3, 1, lock); p.rect(hx + 3, hy - 1, 3, 1, lock); p.rect(hx, hy + 6, 3, 1, hex('#b04a50'))
  }, spark(p, view, step) {
    const d = sink(step), [x, y, k] = view === 'side' ? [87, 53 + d, 1] : view === 'back' ? [85, 54 + d, 1] : [23, 54 + d, -1]
    // Smoke and fire come off the point of the blade.
    for (const [f, z] of [[hex('#a8401f'), 1], [EMBER, 0.72], [FLAME, 0.42]] as [RGB, number][]) for (let i = 0; i < 4; i++) { const u = k * (i * 3.4 - 6), t = (13 - Math.abs(i - 1.6) * 3 + Math.sin(step * 1.57 + i * 2) * 2) * z; bar(p, [x + u, y + i * 1.3], [x + u - k * 3.5, y + i * 1.3 - t], 4.6 * (0.5 + z / 2), f, 1) }
    for (let i = 0; i < 9; i++) { const t = ((i * 5 + step * 3) % 12) / 12; p.rect(x + k * (((i * 7) % 15) - 7) + Math.sin(i + step) * 1.5, y - t * 13, t < 0.5 ? 2 : 1, t < 0.5 ? 2 : 1, t < 0.35 ? hex('#fff3b4') : t < 0.7 ? FLAME : EMBER) }
  } },

  /** A merfolk with a crown of orange fins that end in dark spines, a mantle of the same on one shoulder, flasks at her hip: she draws a wave up out of a little bottle with the other hand. */
  tidebinderMage: { w: 72, h: 64, body: 41, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = side ? 28 : back ? 29 : 43, e = back || side ? -1 : 1, foot = 62, s = legs(step), d = sink(step), w = [0, 1.4, 0, -1.4][step % 4], X = (u: number) => cx + e * u
    const skin = hex('#5d9fb0'), pale = hex('#8fc6cc'), deep = hex('#37697e'), fin = hex('#ee9a2c'), sun = hex('#ffd05a'), rust = hex('#b8552a'), spine = hex('#2f3a44'), robe = hex('#43383f'), gold = hex('#d99a3a'), jade = hex('#58c79a')
    const fold: Fill = (x, y) => ((x * 1.1 + Math.sin(y * 0.22) * 2 + 90) % 7 < 2 ? lit(robe, 0.72) : (x + 90) % 7 > 5 ? lit(robe, 1.22) : robe)
    // The wave: wide and ragged above, thin at the bottle.
    const wave = (q: Pixels, [x, y]: Pt) => {
      const c = curve([[x, y], [x - e * 5, y - 5], [x - e * 8 + w * 0.5, y - 15], [x - e * 5 + w, y - 21], [x - e * 2 + w * 1.4, y - 27]], 7), n = c.length - 1, r = (t: number) => 1.6 + 5.8 * Math.sin(Math.min(1, t * 1.5) * 1.7) * (t > 0.6 ? 1 - (t - 0.6) * 0.9 : 1)
      const water = hex('#86cbd6'), foam = hex('#e8fbfa')
      c.forEach((a, i) => q.ellipse(a[0], a[1], r(i / n), r(i / n), water))
      for (const [o, f] of [[-0.62, foam], [-0.1, hex('#b9e8ec')], [0.45, hex('#5ba5bd')]] as [number, RGB][]) for (let i = 1; i <= n; i++) { const a = (k: number): Pt => [c[k][0] + r(k / n) * (o + Math.sin(k * 0.8 + step * 1.57) * 0.16), c[k][1]]; const [ax, ay] = a(i - 1), [bx, by] = a(i); if ((i + step * 2) % 8 > 1) q.line(ax, ay, bx, by, f, i > 8 ? 2 : 1) }
      const top = c[n]; for (let i = 0; i < 5; i++) bar(q, [top[0] + (i - 2) * 2.4, top[1] + 3], [top[0] + (i - 2) * 3.6 + e, top[1] - 4 - ((i * 3 + step * 2 + 1) % 5)], 4.4, i % 2 ? foam : i === 2 ? hex('#b9e8ec') : water, 1)
    }
    const vial = (q: Pixels, [x, y]: Pt) => { bar(q, [x + e * 3, y + 2], [x - e * 2, y - 1], 4, hex('#dcebf2')); bar(q, [x - e * 1, y - 1], [x - e * 3, y - 2], 5, WHITE) }
    const bangle = (q: Pixels, x: number, y: number) => { q.rect(x - 1, y - 2, 3, 5, gold); q.rect(x, y - 1, 1, 2, jade) }
    const hand = (q: Pixels, [x, y]: Pt, v: number) => { q.ellipse(x, y, 2.4, 2.2, skin); for (const o of [-1, 0, 1]) q.line(x - e * 1, y + o * 1.5, x - e * 5, y + o * 2 + v, o ? skin : pale) }
    const fins = (q: Pixels, [x, y]: Pt, from: number, to: number, n: number, long: number) => { for (let i = 0; i <= n; i++) { const a = from + ((to - from) * i) / n, l = long * (i % 2 ? 0.78 : 1) + (i % 3 === step % 3 ? 1 : 0), u = Math.cos(a), v = -Math.sin(a); bar(q, [x + u * 4, y + v * 4], [x + u * l, y + v * l], 4, spine, 1); bar(q, [x + u * 4, y + v * 4], [x + u * l * 0.72, y + v * l * 0.72], 4, i % 2 ? rust : fin, 2) } }
    const mantle = (q: Pixels, x: number, y: number) => { for (let i = 0; i < 5; i++) bar(q, [x - e * 3, y - 1 + i * 0.6], [x + e * (11 - i * 0.8), y - 4 + i * 4 + (i % 2 ? w * 0.5 : 0)], 4, i % 2 ? rust : fin, 1); orb(q, x, y, 4.4, 3.4, gold) }
    const flasks = (q: Pixels, x: number, y: number) => { for (const i of [0, 1]) { bar(q, [x, y + i * 6 - s * 0.4], [x + e * 5, y + 2 + i * 6 - s * 0.4], 4.4, i ? hex('#a9cbe0') : hex('#d3e8f2')); q.rect(x - e * 2 - 0.5, y - 1 + i * 6 - s * 0.4, 2, 2, WHITE) } }
    const gown = (q: Pixels) => { q.poly([[cx - 6, 42 + d], [cx + 6, 42 + d], [cx + 11 + w, foot - 4], [cx + 8 + w, foot - 2], [cx - 7 + w, foot - 2], [cx - 11 + w, foot - 5]], fold) }
    const sash = (q: Pixels, x: number) => { q.poly([[x - 3, 42 + d], [x + 3, 42 + d], [x + 3 + w * 0.6, 51], [x + w * 0.8, 55], [x - 3 + w * 0.6, 51]], (u, v) => ((v + (u % 4 < 2 ? 0 : 1)) % 3 === 0 ? rust : fin)) }
    const feet = () => { for (const k of [-1, 1]) before(p, q => { const x = side ? cx + k * (s * 5 || 1.5) : cx + k * 4.5, lift = s * k > 0 ? 2 : 0; limb(q, [[side ? cx : cx + k * 3, 48], [x, foot - 3 - lift]], 5, k < 0 && side ? deep : skin, 3.6); q.poly([[x - 3, foot - lift], [x - 2, foot - 4 - lift], [x + 2, foot - 4 - lift], [x + (side ? 6 : 3), foot - lift]], k < 0 && side ? deep : skin) }) }
    const cape = (q: Pixels) => q.poly([[X(0), 29 + d], [X(9), 30 + d], [X(15) + w, 50], [X(13) + w * 1.5, 58], [X(8) + w, 54], [X(4), 56]], (x, y) => ((x + Math.floor(y / 9)) % 5 === 0 ? lit(rust, 0.55) : lit(rust, 0.75)))
    if (side) {
      const hx = cx + 3, hy = 19 + d, v: Pt = [cx + 20, 41 + d]
      before(p, cape); feet(); before(p, gown); before(p, q => sash(q, cx + 3)); before(p, q => flasks(q, cx - 5, 44 + d))
      before(p, q => limb(q, [[cx + 2, 33 + d], [cx + 10, 32 + d], [cx + 19, 30 + d + s]], 4.4, deep, 3)); p.ellipse(cx + 20, 30 + d + s, 2, 2, deep)
      before(p, q => wave(q, [v[0] + 3, v[1] - 2])); before(p, q => hand(q, [cx + 21, 30 + d + s], 2)); before(p, q => bangle(q, cx + 16, 31 + d + s))
      before(p, q => { q.poly([[cx - 5, 29 + d], [cx + 5, 29 + d], [cx + 7, 34 + d], [cx + 4, 43 + d], [cx - 5, 43 + d]], slab(gold, cx - 5, 12)); q.line(cx - 4, 37 + d, cx + 5, 35 + d, rust); q.rect(cx - 5, 41 + d, 10, 2, rust) })
      before(p, q => { limb(q, [[cx, 32 + d], [cx + 4, 41 + d], [cx + 17, 43 + d]], 4.8, skin, 3.4); q.line(cx + 5, 41 + d, cx + 15, 42 + d, pale) }); before(p, q => vial(q, v)); before(p, q => q.ellipse(v[0] - 2, v[1] + 2, 2.6, 2, skin))
      before(p, q => mantle(q, cx - 2, 31 + d))
      before(p, q => fins(q, [hx - 1, hy - 1], 1.1, 3.6, 8, 16))
      before(p, q => { q.ellipse(hx + 1, hy + 1, 6, 7, skin); q.rect(hx + 6, hy + 1, 3, 2, skin); q.ellipse(hx + 2, hy + 4, 3, 2, pale); q.rect(hx - 2, hy + 7, 5, 4, skin); q.rect(hx - 3, hy + 9, 7, 2, jade) })
      before(p, q => { q.poly([[hx - 6, hy + 4], [hx - 6, hy - 5], [hx, hy - 9], [hx + 6, hy - 7], [hx + 8, hy - 3], [hx + 2, hy - 2], [hx - 1, hy + 1], [hx - 2, hy + 6]], fin); q.line(hx - 4, hy - 4, hx + 4, hy - 6, sun, 2) })
      p.rect(hx + 4, hy, 3, 2, WHITE); p.rect(hx + 5, hy, 1, 2, INK); p.rect(hx + 4, hy - 1, 3, 1, deep); p.rect(hx + 5, hy + 5, 3, 1, deep)
      return
    }
    const hx = cx, hy = 19 + d, v: Pt = [X(-17), 42 + d]
    const far = (q: Pixels) => limb(q, [[X(-7), 32 + d], [X(-14), 32 + d], [X(-20), 30 + d + s]], 4.4, skin, 3), near = (q: Pixels) => { limb(q, [[X(7), 33 + d], [X(3), 42 + d], [X(-14), 43 + d]], 4.8, skin, 3.4); q.line(X(0), 42 + d, X(-12), 42 + d, pale) }
    if (!back) before(p, cape)
    feet()
    if (back) { before(p, q => wave(q, [v[0] - e * 3, v[1] - 2])); before(p, far); before(p, q => hand(q, [X(-21), 30 + d + s], 2)); before(p, q => bangle(q, X(-17), 31 + d + s)); before(p, near); before(p, q => vial(q, v)) }
    before(p, gown); if (!back) before(p, q => sash(q, cx - 1)); before(p, q => flasks(q, X(7), 43 + d))
    before(p, q => { q.poly([[cx - 7, 29 + d], [cx + 7, 29 + d], [cx + 6, 36 + d], [cx + 6, 43 + d], [cx - 6, 43 + d], [cx - 6, 36 + d]], slab(gold, cx - 7, 14)); q.rect(cx - 6, 41 + d, 12, 2, rust); if (!back) { q.poly([[cx - 4, 28 + d], [cx + 4, 28 + d], [cx, 32 + d]], skin); q.line(cx - 5, 36 + d, cx, 38 + d, rust); q.line(cx, 38 + d, cx + 5, 36 + d, rust) } })
    if (back) before(p, cape)
    else { before(p, q => wave(q, [v[0] - e * 3, v[1] - 2])); before(p, far); before(p, q => hand(q, [X(-21), 30 + d + s], 2)); before(p, q => bangle(q, X(-17), 31 + d + s)); before(p, near); before(p, q => vial(q, v)); before(p, q => q.ellipse(v[0] + 2, v[1] + 2, 2.6, 2, skin)) }
    before(p, q => mantle(q, X(8), 31 + d))
    before(p, q => fins(q, [hx, hy - 1], back ? -0.1 : -0.2, back ? 3.24 : 3.34, 12, 16))
    if (back) { before(p, q => { orb(q, hx, hy, 7, 7.4, fin); q.rect(hx - 3, hy + 7, 6, 3, skin); for (const u of [-4, 0, 4]) q.line(hx + u * 0.6, hy - 6, hx + u, hy + 5, rust); q.rect(hx - 4, hy + 9, 8, 2, jade) }); return }
    before(p, q => { q.ellipse(hx, hy + 1, 6.4, 7.4, skin); q.ellipse(hx - 2, hy + 4, 3, 2.4, pale); q.rect(hx + 4, hy, 2, 5, deep); q.rect(hx - 5, hy + 9, 10, 2, gold); for (const u of [-4, -1, 2]) q.rect(hx + u, hy + 9, 2, 2, jade) })
    before(p, q => { q.poly([[hx - 7, hy + 5], [hx - 8, hy - 4], [hx - 4, hy - 9], [hx + 4, hy - 9], [hx + 8, hy - 4], [hx + 7, hy + 5], [hx + 5, hy - 1], [hx, hy - 3], [hx - 5, hy - 1]], fin); q.poly([[hx - 2, hy - 9], [hx + 2, hy - 9], [hx, hy]], sun); q.line(hx - 6, hy - 4, hx - 4, hy - 7, sun) })
    for (const k of [-1, 1]) { const x = k < 0 ? hx - 5 : hx + 2; p.rect(x, hy + 1, 3, 2, WHITE); p.rect(x, hy + 1, 2, 2, INK); p.rect(x, hy, 3, 1, deep) } p.rect(hx - 2, hy + 6, 4, 1, deep)
  }, spark(p, view, step) {
    const x = view === 'front' ? 23 : view === 'side' ? 54 : 49
    for (let i = 0; i < 7; i++) { const u = ((i * 11 + step * 2) % 19) - 9, v = (i * 7 + step * 5) % 24; p.set(x + u, 3 + v, i % 2 ? WHITE : hex('#b9e8ec')) }
  } },

  /** A tall bearded man in ragged robes the blue of smoke, his face in the shadow of a scaled helm, two ringed horns growing from his shoulders: one clawed hand is stretched out in pale blue mist, and the dead get up and walk beside him. */
  xathridNecromancer: { w: 94, h: 68, body: 40, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = side ? 38 : back ? 51 : 43, e = back ? -1 : 1, foot = 66, s = legs(step), d = sink(step), w = [0, 1.5, 0, -1.5][step % 4], X = (u: number) => cx + e * u
    const robe = hex('#474a63'), deep = hex('#2c2c40'), pale = hex('#656a88'), steel = hex('#8c8a92'), shine = hex('#c4c2c6'), dark = hex('#4d4a54'), horn = hex('#6e5a4c'), ring = hex('#b39a80'), hand = hex('#c3d0f2'), beard = hex('#2a2226'), lock = hex('#463a3c'), face = hex('#a5705c'), bronze = hex('#8f8672'), sheen = hex('#cdc4a8')
    const fold: Fill = (x, y) => { const k = (x * 1.1 + Math.sin(y * 0.17) * 3 + 90) % 9; return k < 2.4 ? deep : k > 7.4 ? pale : robe }
    const scales: Fill = (x, y) => ((x + (y % 4 < 2 ? 0 : 2)) % 4 === 0 ? dark : (x + y) % 5 === 0 ? sheen : bronze)
    const rags = (q: Pixels, l: number, r: number, y: number) => { for (let i = 0, x = l; x < r; i++, x += 4) q.poly([[x - 0.5, y - 2], [x + 4.5, y - 2], [x + 2 + w * 0.7, y + 2 + ((i * 5) % 4)]], i % 2 ? robe : deep) }
    // One horn hooks outward at the top, the other turns its point up again.
    const spire = (q: Pixels, x: number, y: number, k: number, hook: boolean) => { const c = curve(hook ? [[x, y], [x + k * 4, y - 9], [x + k * 5, y - 18], [x + k * 8, y - 21], [x + k * 14, y - 18]] : [[x, y], [x + k * 4, y - 7], [x + k * 10, y - 14], [x + k * 9, y - 18], [x + k * 6, y - 24]], 7); limb(q, c, 5.4, (u, v) => ((Math.floor(v) + Math.floor(u / 3)) % 3 === 0 ? ring : horn), 1.4); q.rect(x + k * 1.5 - 2, y - 5, 5, 2, hex('#a8492e')); q.ellipse(x, y, 4, 3, dark) }
    const sleeve = (q: Pixels, [x0, y0]: Pt, [x1, y1]: Pt) => { q.poly([[x0, y0 - 4], [x1, y1 - 3], [x1 + e, y1 + 3], [x1 - e * 3 + w, y1 + 13], [x1 - e * 6 + w, y1 + 9], [x1 - e * 9 + w, y1 + 17], [x1 - e * 13 + w, y1 + 12], [x0 + e * 2 + w, y0 + 20], [x0 - e * 2, y0 + 10]], fold) }
    const claw = (q: Pixels, [x, y]: Pt) => { limb(q, [[x - e * 2, y], [x + e * 3, y - 1]], 4, hand); for (const [i, u, v] of [[0, 9, 7], [1, 6, 9], [2, 3, 9], [3, 0, 6]]) { const t = (i + step) % 2; q.line(x + e * (u * 0.5 + 1) - 0.5, y, x + e * u - 0.5, y + 3, i % 2 ? hand : WHITE, 2); q.line(x + e * u - 0.5, y + 3, x + e * (u - 0.6) - 0.5, y + v - t, i % 2 ? hand : WHITE) } }
    const plate = (q: Pixels, x: number, y: number) => { orb(q, x, y, 6.8, 4.6, steel); q.line(x - 5, y + 2, x + 4, y + 2, shine); q.line(x - 4, y, x + 2, y - 2, shine) }
    const gown = (q: Pixels, wide: number) => { q.poly([[cx - 10, 28 + d], [cx + 10, 28 + d], [cx + wide + w * 0.5, foot - 4], [cx - wide + w * 0.5, foot - 4]], fold); rags(q, cx - wide, cx + wide - 2, foot - 4) }
    if (side) {
      const hx = cx + 4, hy = 18 + d
      bones(p, cx - 25, foot, 1, step + 1, false, true)
      before(p, q => spire(q, cx + 7, 27 + d, 1, false)); before(p, q => gown(q, 13))
      before(p, q => { q.poly([[cx + 2, 30 + d], [cx + 9, 30 + d], [cx + 10, 44 + d], [cx + 4, 46 + d]], dark); q.rect(cx + 4, 35 + d, 5, 2, steel); q.rect(cx + 4, 40 + d, 5, 2, steel) })
      bones(p, cx + 30, foot, 1, step, true, true)
      before(p, q => claw(q, [cx + 28, 29 + d - s])); before(p, q => sleeve(q, [cx, 32 + d], [cx + 26, 29 + d - s]))
      before(p, q => spire(q, cx - 6, 28 + d, -1, true)); before(p, q => plate(q, cx - 3, 31 + d))
      before(p, q => { q.ellipse(hx + 1, hy + 2, 6.4, 7, face); q.rect(hx + 7, hy + 2, 2, 3, face) })
      before(p, q => { q.poly([[hx - 7, hy], [hx + 1, hy], [hx + 2, hy + 6], [hx + 8, hy + 6], [hx + 8, hy + 12], [hx + 4, hy + 19], [hx - 2, hy + 15], [hx - 8, hy + 14]], beard); for (let i = 0; i < 4; i++) q.line(hx - 6 + i * 3.5, hy + 5 + (i > 2 ? 3 : 0), hx - 6 + i * 3, hy + 13, lock) })
      before(p, q => { q.poly([[hx - 7, hy + 4], [hx - 7, hy - 4], [hx - 5, hy - 8], [hx - 1, hy - 11], [hx + 3, hy - 11], [hx + 7, hy - 8], [hx + 8, hy - 4], [hx + 9, hy], [hx + 1, hy], [hx - 2, hy + 4]], scales); q.line(hx, hy - 1, hx + 8, hy - 1, sheen); q.line(hx - 4, hy - 7, hx, hy - 11, sheen) })
      p.rect(hx + 3, hy + 1, 5, 1, INK); p.rect(hx + 4, hy + 2, 3, 1, INK); p.set(hx + 6, hy + 2, hex('#e6ecff'))
      return
    }
    const hx = cx, hy = 18 + d, h: Pt = [X(32), 29 + d - s]
    const reach = () => { before(p, q => claw(q, h)); before(p, q => sleeve(q, [X(8), 32 + d], [X(30), 29 + d - s])) }
    const low = (q: Pixels) => { q.poly([[X(-10), 29 + d], [X(-15), 34 + d], [X(-18) + w, 50 + d + s], [X(-12) + w, 54 + d + s], [X(-6), 42 + d]], fold) }
    const horns = () => { before(p, q => spire(q, X(-11), 28 + d, -e, true)); before(p, q => spire(q, X(11), 28 + d, e, false)) }
    if (back) { bones(p, X(-30), foot, e, step + 1, false, false); bones(p, X(33), foot, e, step, true, false); reach() }
    before(p, q => gown(q, 16))
    if (back) { before(p, low); horns() }
    else {
      before(p, q => { q.poly([[cx - 6, 29 + d], [cx + 6, 29 + d], [cx + 5, 44 + d], [cx, 48 + d], [cx - 5, 44 + d]], dark); for (const i of [0, 1]) { q.rect(cx - 5, 38 + i * 4 + d, 10, 3, steel); q.rect(cx - 5, 38 + i * 4 + d, 7, 1, shine) } })
      before(p, low); p.ellipse(X(-15) + w, 54 + d + s, 2, 2, hand)
      bones(p, cx - 30, foot, 1, step + 1, false, true); bones(p, cx + 33, foot, 1, step, true, true); reach(); horns()
    }
    before(p, q => plate(q, X(-11), 31 + d))
    if (!back) before(p, q => q.ellipse(hx, hy + 3, 6.4, 7, face))
    // Hair and beard in one dark mass, then the helm.
    before(p, q => { q.poly(back ? [[hx - 8, hy], [hx + 8, hy], [hx + 9, hy + 13], [hx + 4, hy + 18], [hx - 2, hy + 16], [hx - 8, hy + 17]] : [[hx - 8, hy], [hx - 5, hy], [hx - 4, hy + 6], [hx + 4, hy + 6], [hx + 5, hy], [hx + 8, hy], [hx + 9, hy + 13], [hx + 4, hy + 14], [hx, hy + 17], [hx - 4, hy + 14], [hx - 9, hy + 14]], beard); for (const u of [-6, -2, 2, 6]) q.line(hx + u, hy + 8, hx + u * 0.8, hy + 14, lock) })
    before(p, q => { q.poly([[hx - 8, hy + 4], [hx - 8, hy - 4], [hx - 6, hy - 8], [hx - 2, hy - 11], [hx + 2, hy - 11], [hx + 6, hy - 8], [hx + 8, hy - 4], [hx + 8, hy + 4], ...(back ? [[hx, hy + 7] as Pt] : [[hx + 6, hy], [hx - 6, hy]] as Pt[])], scales); q.line(hx - 5, hy - 6, hx - 1, hy - 10, sheen, 2); if (!back) q.rect(hx - 7, hy - 1, 14, 1, sheen) })
    if (back) return
    p.rect(hx - 5, hy + 1, 10, 2, INK); p.rect(hx - 4, hy + 2, 2, 1, hex('#e6ecff')); p.rect(hx + 2, hy + 2, 2, 1, hex('#e6ecff')); p.rect(hx - 1, hy + 3, 2, 3, lit(face, 1.15))
  }, spark(p, view, step) {
    const e = view === 'back' ? -1 : 1, x = view === 'side' ? 69 : view === 'back' ? 16 : 78, y = 26 + sink(step) - legs(step)
    for (let j = 0; j < 3; j++) for (let i = 0; i < 16; i++) { const t = i / 16, u = x + e * (Math.sin(t * 6 + j * 2.1 + step * 1.57) * (2 + t * 4) + (j - 1) * 3), v = y - t * 21; if ((i + j * 3 + step * 2) % 8 < 6) p.rect(u, v, t < 0.5 && j === 1 ? 2 : 1, 2, [mix(hex('#c9d8ff'), hex('#6a62c8'), t), hex('#8fa6f4'), hex('#7d7ae0')][j]) }
    for (let i = 0; i < 4; i++) p.set(x + e * ((i * 7) % 15 - 9), 60 - ((i * 9 + step * 5) % 22), EMBER)
  } },

  /** A boy who is enjoying this far too much: red hair, round brass goggles full of firelight, a sleeveless vest with its collar up and a medallion, one arm in leather bands, and a fire burning in his open hand. */
  youngPyromancer: { w: 68, h: 62, body: 42, glow: 0.1, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = side ? 25 : back ? 26 : 42, e = back ? -1 : 1, s = legs(step), d = sink(step), w = [0, 1.4, 0, -1.4][step % 4], X = (u: number) => cx + e * u
    const skin = hex('#f2c793'), shade = hex('#c98d62'), shirt = hex('#e9d3b0'), vest = hex('#7a3128'), vestD = hex('#4f2026'), vestL = hex('#a84a34'), band = hex('#5a3226'), pants = hex('#7d4a30'), hairR = hex('#d8331f'), hairL = hex('#ff6b35'), hairD = hex('#8e1d1c'), red = hex('#a3222a'), glove = hex('#3d3440'), brass = hex('#9a6426')
    const boots = hex('#3e2a2c')
    const leg = (q: Pixels, a: Pt, b: Pt, c: Pt, f: RGB, k: number) => { limb(q, [a, b, c], 7.4, (x, y) => ((x + Math.floor(y / 2)) % 6 === 0 ? lit(f, 0.78) : f), 6); q.poly([[c[0] - 3, c[1] - 1], [c[0] + 3, c[1] - 1], [c[0] + 3 + Math.max(0, k) * 2, c[1] + 4], [c[0] - 3 + Math.min(0, k) * 2, c[1] + 4]], boots) }
    const arm = (q: Pixels, a: Pt, b: Pt, c: Pt, k: number) => {
      limb(q, [a, b, c], 5.6, skin, 4.6)
      for (const [m, n, ts] of [[a, b, [0.55, 1]], [b, c, [0.32, 0.66]]] as [Pt, Pt, number[]][]) for (const t of ts) { const x = m[0] + (n[0] - m[0]) * t, y = m[1] + (n[1] - m[1]) * t, l = Math.hypot(n[0] - m[0], n[1] - m[1]), u = (n[0] - m[0]) / l, v = (n[1] - m[1]) / l; bar(q, [x - u * 0.8, y - v * 0.8], [x + u * 0.8, y + v * 0.8], 6.4, band) }
      // The glove, and the open palm.
      q.ellipse(c[0], c[1], 3.2, 3, vestL); q.ellipse(c[0] + k * 3, c[1] + 1, 3, 2.8, skin); for (const [u, v] of [[6, -2], [7.5, 1], [7, 4], [4, 5.5]]) limb(q, [[c[0] + k * 3, c[1] + 1], [c[0] + k * u, c[1] + v]], 2, skin, 1.6)
    }
    const other = (q: Pixels, at: Pt[]) => { limb(q, at, 5.4, skin, 4.4); const [x, y] = at[at.length - 1]; bar(q, [x, y - 4], [x, y], 5, glove); q.ellipse(x, y + 1, 3, 3, glove) }
    const sash = (q: Pixels, x: number) => { q.poly([[x - 3, 42 + d], [x + 3, 42 + d], [x + 4 + w, 51], [x + 1 + w, 54], [x - 3 + w, 51]], slab(red, x - 3, 7)) }
    if (side) {
      const hx = cx + 3, hy = 18 + d, h: Pt = [cx + 19, 36 + d - s]
      const k = s === 0 ? 0.3 : s
      before(p, q => other(q, [[cx, 32 + d], [cx - 5 - s, 39 + d], [cx - 4 - s * 2, 45 + d]]))
      before(p, q => leg(q, [cx, 45 + d], [cx - k * 4 + 1, 51 + d], [cx - k * 7 - 1, 56 - (s < 0 ? 1 : 0)], lit(pants, 0.72), 1)); before(p, q => leg(q, [cx, 45 + d], [cx + k * 4 + 1, 51 + d], [cx + k * 7, 56 - (s > 0 ? 1 : 0)], pants, 1))
      before(p, q => { q.poly([[cx - 4, 29 + d], [cx + 4, 29 + d], [cx + 5, 43 + d], [cx - 4, 43 + d]], shirt) })
      before(p, q => sash(q, cx + 2)); p.rect(cx - 4, 42 + d, 9, 2, band); p.rect(cx + 2, 42 + d, 3, 2, GOLD)
      before(p, q => { q.poly([[cx - 6, 28 + d], [cx + 4, 28 + d], [cx + 5, 33 + d], [cx + 2, 39 + d], [cx - 6, 40 + d]], slab(vest, cx - 6, 10)); q.line(cx - 6, 39 + d, cx + 2, 38 + d, vestL) })
      before(p, q => arm(q, [cx, 32 + d], [cx + 8, 36 + d], h, 1))
      before(p, q => { q.ellipse(hx + 1, hy + 1, 6.4, 7, skin); q.rect(hx + 7, hy + 1, 2, 3, skin); q.rect(hx - 2, hy + 7, 5, 3, shade) })
      before(p, q => { q.poly([[hx - 7, hy + 6], [hx - 8, hy - 3], [hx - 4, hy - 9], [hx + 3, hy - 9], [hx + 8, hy - 4], [hx + 8, hy - 1], [hx + 3, hy - 3], [hx + 1, hy + 2], [hx - 1, hy + 8], [hx - 4, hy + 9 + d]], hairR); for (const [a, b, c, g] of [[-5, -6, -6, 5], [-1, -8, -3, 7], [3, -8, 6, -4]]) q.line(hx + a, hy + b, hx + c, hy + g, hairL, 2); q.line(hx - 3, hy - 4, hx - 4, hy + 6, hairD) })
      before(p, q => q.poly([[cx - 7, 30 + d], [cx - 6, 24 + d], [cx - 2, 27 + d], [cx + 4, 27 + d], [cx + 3, 31 + d]], vestL))
      before(p, q => { q.ellipse(hx + 6, hy + 1, 3, 3.2, band); q.ellipse(hx + 6.5, hy + 1, 2.2, 2.4, FLAME) }); p.line(hx + 3, hy, hx - 2, hy - 1, band, 1); p.rect(hx + 5, hy - 1, 2, 2, hex('#fff6c0')); p.rect(hx + 3, hy + 5, 4, 2, WHITE); p.rect(hx + 3, hy + 4, 1, 1, hex('#8e4a3a'))
      return
    }
    const hx = cx, hy = 18 + d, h: Pt = [X(-24), 41 + d - s]
    const loose = (q: Pixels) => other(q, [[X(9), 32 + d], [X(12), 38 + d + s], [X(12), 44 + d + s]])
    if (back) { before(p, loose); before(p, q => arm(q, [X(-9), 32 + d], [X(-16), 36 + d], h, -e)) }
    for (const k of [-1, 1]) { const up = s * k > 0 ? 2 : 0; before(p, q => leg(q, [cx + k * 3, 45 + d], [cx + k * 5, 51 + d - up], [cx + k * 5, 56 - up], k > 0 ? lit(pants, 0.86) : pants, k * 0.5)) }
    before(p, q => q.poly([[cx - 6, 29 + d], [cx + 6, 29 + d], [cx + 6, 44 + d], [cx - 6, 44 + d]], slab(shirt, cx - 6, 12)))
    if (!back) before(p, q => sash(q, X(3))); p.rect(cx - 6, 42 + d, 12, 2, band); if (!back) p.rect(cx - 3, 42 + d, 3, 2, GOLD)
    if (!back) before(p, loose)
    if (back) before(p, q => { q.poly([[cx - 9, 28 + d], [cx + 9, 28 + d], [cx + 7, 39 + d], [cx - 7, 39 + d]], slab(vest, cx - 9, 18)); q.line(cx, 30 + d, cx, 38 + d, vestD); q.rect(cx - 7, 38 + d, 14, 1, vestL) })
    else {
      for (const k of [-1, 1]) before(p, q => { q.poly([[cx + k * 9, 28 + d], [cx + k * 3, 28 + d], [cx + k * 2, 33 + d], [cx + k * 4, 40 + d], [cx + k * 8, 39 + d]], k < 0 ? vest : lit(vest, 0.8)); q.line(cx + k * 3, 30 + d, cx + k * 4, 38 + d, vestL) })
      p.line(cx - 2, 29 + d, cx, 34 + d, brass); p.line(cx + 2, 29 + d, cx, 34 + d, brass); before(p, q => { q.ellipse(cx, 36 + d, 2.6, 2.6, GOLD); q.rect(cx - 1, 35 + d, 2, 2, brass) })
      before(p, q => arm(q, [X(-9), 32 + d], [X(-16), 36 + d], h, -1))
    }
    if (back) { before(p, q => q.poly([[cx - 9, 31 + d], [cx - 7, 25 + d], [cx, 27 + d], [cx + 7, 25 + d], [cx + 9, 31 + d]], vestL)); before(p, q => { q.poly([[hx - 7, hy + 8], [hx - 8, hy - 3], [hx - 4, hy - 9], [hx + 4, hy - 9], [hx + 8, hy - 3], [hx + 8, hy + 8], [hx + 4, hy + 6 + d], [hx + 1, hy + 9], [hx - 3, hy + 6 + d], [hx - 8, hy + 8]], hairR); for (const u of [-5, -1, 3]) q.line(hx + u * 0.5, hy - 7, hx + u, hy + 6, hairL, 2); q.line(hx + 6, hy - 3, hx + 6, hy + 5, hairD, 1) }); p.rect(hx - 7, hy + 1, 14, 1, band); return }
    for (const k of [-1, 1]) before(p, q => q.poly([[cx + k * 9, 31 + d], [cx + k * 9, 23 + d], [cx + k * 5, 26 + d], [cx + k * 2, 31 + d]], k < 0 ? vestL : vest))
    before(p, q => { q.rect(hx - 2, hy + 6, 5, 6, shade); q.ellipse(hx, hy + 1, 6.6, 7.2, skin); q.rect(hx + 4, hy + 2, 2, 4, shade) })
    // Goggles first, then the hair that falls over them.
    for (const k of [-1, 1]) before(p, q => { q.ellipse(hx + k * 3.6, hy + 1, 3.5, 3.5, brass); q.ellipse(hx + k * 3.6, hy + 1, 2.5, 2.5, EMBER); q.ellipse(hx + k * 3.6 - 0.4, hy + 0.6, 1.8, 1.8, FLAME); q.rect(hx + k * 3.6 - 1.5, hy - 1, 1, 1, WHITE) })
    p.rect(hx - 3, hy + 5, 6, 1, hex('#7c3a30')); p.rect(hx - 2, hy + 6, 4, 1, WHITE); p.set(hx + 3, hy + 4, hex('#7c3a30'))
    before(p, q => { q.poly([[hx - 7, hy + 8], [hx - 8, hy - 3], [hx - 4, hy - 9], [hx + 4, hy - 9], [hx + 8, hy - 3], [hx + 8, hy + 6 + d], [hx + 7, hy], [hx + 4, hy - 4], [hx + 1, hy - 5], [hx - 3, hy - 2], [hx - 6, hy - 1], [hx - 6, hy + 4]], hairR); q.line(hx - 6, hy - 3, hx + 1, hy - 7, hairL, 2); q.line(hx - 7, hy - 1, hx - 7, hy + 4, hairL); q.line(hx + 4, hy - 7, hx + 7, hy - 2, hairD) })
  }, spark(p, view, step) {
    const d = sink(step) - legs(step), [x, y] = view === 'side' ? [48, 35 + d] : view === 'back' ? [53, 40 + d] : [15, 40 + d]
    for (const [f, r, tall] of [[hex('#f0641e'), 5, 17], [EMBER, 3.8, 13], [FLAME, 2.8, 9], [hex('#fff6c0'), 1.6, 5]] as [RGB, number, number][]) { p.ellipse(x, y - r * 0.5, r, r, f); for (const k of [-1, 0, 1]) { const t = tall * (k ? 0.68 : 1) * (0.82 + 0.18 * Math.sin(step * 1.57 + k * 2)); bar(p, [x + k * r * 0.55, y - r * 0.6], [x + k * r * 0.8 + Math.sin(step * 1.57 + k) * 1.6, y - t], r * 1.05, f, 1) } }
    for (let i = 0; i < 4; i++) p.set(x - 6 + ((i * 7 + step * 2) % 13), y - 12 - ((i * 5 + step * 4) % 11), i % 2 ? FLAME : EMBER)
  } },

  /** Six heads on six long necks, orange in the sun and dusky underneath, every mouth wide open: a hill of a beast that wades through the treetops, with drakes no bigger than sparrows round it. */
  kalonianHydra: { w: 110, h: 86, body: 37, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', e = back ? -1 : 1, cx = side ? 42 : 54, X = (u: number) => cx + e * u, foot = 84, s = legs(step), d = sink(step)
    const sway = (i: number) => Math.round(Math.sin(step * 1.57 + i * 1.9) * 1.6), gape = (i: number) => ((step + i) % 4 === 1 ? 2 : (step + i) % 4 === 3 ? 0 : 1)
    const leaf = hex('#2f4a30'), moss = hex('#48693a'), night = hex('#1d3026')
    const bush = (q: Pixels, x: number, y: number, r: number) => { for (const [u, v, k] of [[0, 0.3, 0.8], [-0.85, 0.5, 0.5], [0.85, 0.5, 0.5], [-0.4, -0.25, 0.5], [0.45, -0.4, 0.55], [0, -0.7, 0.4]]) q.ellipse(x + u * r, y + v * r, r * k, r * k, (a, b) => { const t = (Math.floor(a) * 3 + Math.floor(b) * 5 + 90) % 7; return (a - x) * 0.5 + b < y - r * 0.5 + (t % 3) ? moss : b > y + r * 0.5 || t === 0 ? night : leaf }) }
    const drake = (x: number, y: number, k: number, i: number) => { const up = (step + i) % 2 ? -2 : 1; p.rect(x - 2, y, 5, 1, hex('#5e7a3c')); p.line(x, y, x - k * 2, y + up * 1.5, hex('#8aa34c')); p.line(x + 1, y, x + 1 + k * 2, y + up * 1.5, hex('#8aa34c')); p.set(x + k * 3, y - 1, hex('#8aa34c')) }
    const stump = (x: number, lift: number, f: RGB) => before(p, q => { q.poly([[x - 6, 64], [x + 6, 64], [x + 7, foot - lift], [x - 7, foot - lift]], slab(f, x - 7, 14)); for (const u of [-5, -1, 3]) q.rect(x + u, foot - 2 - lift, 3, 2, TOOTH); for (let i = 0; i < 3; i++) q.rect(x - 5 + i, 67 + i * 4 - lift, 8, 1, lit(f, 0.75)) })
    const at = (i: number, pts: Pt[]): Pt[] => pts.map(([u, y], j): Pt => { const t = j / (pts.length - 1); return [X(u) + sway(i) * t, y + 2 + d * (1 - t) + sway(i + 2) * 0.6 * t] })
    const last = (c: Pt[]) => c[c.length - 1]
    if (side) {
      for (const [u, k] of [[-12, -1], [12, 1]]) stump(cx + u + s * k * 3, s * k > 0 ? 2 : 0, DUSK)
      const C = at(2, [[4, 60], [2, 42], [-6, 28], [-5, 17]]), D = at(3, [[8, 60], [12, 42], [10, 26], [16, 14]]), F = at(5, [[12, 60], [28, 46], [36, 34], [38, 24]])
      neck(p, C, 13, 8); jaws(p, last(C), 0.9, 1, gape(2)); neck(p, F, 12, 8); jaws(p, last(F), 0.6, 1, gape(5)); neck(p, D, 14, 9); jaws(p, last(D), 0.75, 1, gape(3))
      for (const [u, k] of [[-17, 1], [7, -1]]) stump(cx + u + s * k * 3, s * k > 0 ? 2 : 0, HIDE)
      before(p, q => { q.ellipse(cx - 3, 64 + d, 25, 12, (x, y) => (y > 68 + d + Math.sin(x * 0.5) ? DUSK : (x * 2 + Math.floor(y)) % 11 === 0 ? lit(HIDE, 0.84) : y < 57 + d ? SUN : HIDE)) })
      const A = at(0, [[6, 62], [20, 54], [32, 50], [42, 47]]), B = at(1, [[2, 62], [14, 56], [26, 58], [32, 66]]), E = at(4, [[-4, 62], [-10, 44], [-18, 32], [-24, 34]])
      neck(p, E, 14, 9); jaws(p, last(E), 0.15, -1, gape(4)); neck(p, A, 13, 9); jaws(p, last(A), 0.1, 1, gape(0)); neck(p, B, 13, 9); jaws(p, last(B), -0.5, 1, gape(1))
      before(p, q => bush(q, cx - 24, 75, 10)); before(p, q => bush(q, cx + 1, 77, 8))
      drake(84 + step, 9, 1, 0); drake(16 - step, 16, -1, 1); return
    }
    const A = at(0, [[-4, 62], [-17, 47], [-27, 40], [-35, 39]]), B = at(1, [[-8, 64], [-19, 53], [-30, 52], [-35, 59]]), C = at(2, [[-4, 60], [-13, 43], [-20, 32], [-20, 23]]), D = at(3, [[0, 60], [-5, 42], [-6, 28], [0, 17]]), E = at(4, [[6, 62], [12, 42], [18, 31], [24, 34], [23, 42]]), F = at(5, [[8, 62], [25, 54], [39, 42], [39, 28]])
    const body = () => { for (const k of [-1, 1]) stump(cx + k * 12, s * k > 0 ? 3 : 0, k < 0 ? HIDE : lit(HIDE, 0.84)); before(p, q => q.ellipse(cx, 65 + d, 19, 12, (x, y) => (((x - cx + 4) / 19) ** 2 + ((y - 62 - d) / 11) ** 2 > 1 ? DUSK : (x * 2 + Math.floor(y)) % 11 === 0 ? lit(HIDE, 0.84) : HIDE))) }
    const high = () => { neck(p, F, 12, 8); jaws(p, last(F), 1, -e, gape(5)); neck(p, A, 12, 8); jaws(p, last(A), 0.25, -e, gape(0)); neck(p, C, 12, 8); jaws(p, last(C), 1.1, -e, gape(2)) }
    if (back) { neck(p, E, 15, 11); nape(p, last(E)[0], last(E)[1], 1.15); neck(p, B, 13, 9); nape(p, last(B)[0], last(B)[1], 0.85); high(); neck(p, D, 14, 9); jaws(p, last(D), 0.9, e, gape(3)); body() }
    else { high(); neck(p, D, 14, 9); jaws(p, last(D), 0.9, e, gape(3)); body(); neck(p, B, 13, 10); maw(p, last(B)[0], last(B)[1], 0.85, gape(1)); neck(p, E, 16, 12); maw(p, last(E)[0], last(E)[1], 1.15, gape(4)) }
    for (const [u, r] of [[-22, 9], [23, 11]]) before(p, q => bush(q, X(u) + s * 0.5, 84 - r, r))
    drake(X(22) + e * step, 9, e, 0); drake(X(-42) + step, 22, -e, 1)
  } },
} satisfies Record<string, Beast>
