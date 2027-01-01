import { type Fill, hex, lit, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, EMBER, FLAME, INK, legs, orb, sink, slab, WHITE } from './tools.ts'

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

export const CORE2020 = {
  /** An angel in a golden breastplate, chestnut hair blown out to one side, wide wings brown above and cream below, one arm flung out to command the four great swords that hang in the air about her. */
  sepharaSkysBlade: { w: 124, h: 78, body: 45, flies: true, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = side ? 64 : 62, e = back ? -1 : 1, d = sink(step), up = [0, 4, 0, -4][step % 4], w = [0, 1.5, 0, -1.5][step % 4], X = (u: number) => cx + e * u
    const skin = hex('#dca27a'), hairs = hex('#7d4426'), shine = hex('#b8743a'), gold = hex('#d9ab45'), pale = hex('#f8e29a'), deep = hex('#8f6526'), teal = hex('#4f8082'), cloth = hex('#f0e6cc'), blue = hex('#4d5f8c'), night = hex('#333c5e'), boot = hex('#5b3b2b'), gem = hex('#6fe08a')
    const brown = hex('#6b4a33'), dark = hex('#4a3226'), cream = hex('#f3d9a6'), peach = hex('#dba86c')
    const wing = (q: Pixels, x: number, y: number, k: number, size: number, far = 1, skip = 0) => {
      const arm = curve([[x, y], [x + k * 9 * size, y - (15 + up * 0.5) * size], [x + k * 18 * size, y - (21 + up) * size], [x + k * 29 * size, y - (14 + up * 1.2) * size]], 6), n = arm.length - 1
      const row = (from: number, long: number, wide: number, a: RGB, b: RGB, tip: RGB, count: number) => {
        for (let i = Math.round(skip * count); i <= count; i++) {
          const t = i / count, [u, v] = arm[Math.round(t * n)], ang = 1.62 - t * 0.74, l = long * size * (0.72 + 0.34 * Math.sin(0.5 + t * 1.9)), dx = Math.cos(ang) * k, dy = Math.sin(ang)
          const f: Fill = (g, h) => { const r = ((g - u) * dx + (h - v) * dy) / l; return lit(r > 0.86 ? tip : r > from ? a : b, far * (i % 2 ? 0.86 : 1)) }
          limb(q, [[u, v], [u + dx * l * 0.9, v + dy * l * 0.9]], wide * size, f, wide * size * 0.8)
        }
      }
      row(0.5, 42, 5, cream, peach, hex('#c98f5c'), 13); row(0.45, 20, 5, brown, dark, hex('#a87648'), 11); row(0.4, 9, 4, hex('#8a6242'), brown, hex('#b98a55'), 9)
      limb(q, arm, 3.2 * size, lit(hex('#8a6242'), far), 2.4 * size)
    }
    // Hilt first, the blade away from her.
    const sword = (q: Pixels, x: number, y: number, a: number, long: number) => {
      const u = Math.cos(a), v = Math.sin(a), P = (m: number, n: number): Pt => [x + u * m - v * n, y + v * m + u * n]
      q.poly([P(2, -2.2), P(long - 6, -1.8), P(long, 0), P(long - 6, 1.8), P(2, 2.2)], (g, h) => { const n = (g + 0.5 - x) * -v + (h + 0.5 - y) * u, m = (g - x) * u + (h - y) * v; return m < 6 ? (Math.abs(n) < 1 ? pale : hex('#cfd68a')) : n < -0.3 ? hex('#f4f8ff') : hex('#9fb4cf') })
      limb(q, [P(-7, 0), P(0, 0)], 2.2, teal); q.ellipse(...P(-7.5, 0), 1.9, 1.9, gold)
      limb(q, [P(2.5, -6), P(0, 0), P(2.5, 6)], 2.8, teal); q.ellipse(...P(3, -6.4), 1.7, 1.7, gold); q.ellipse(...P(3, 6.4), 1.7, 1.7, gold); q.ellipse(...P(0, 0), 2.4, 2.4, gold); q.ellipse(...P(0, 0), 1.3, 1.3, gem)
    }
    const bob = (i: number) => Math.round(Math.sin(step * 1.57 + i * 1.6) * 1.5)
    const tress = (q: Pixels, pts: Pt[], wide: number, i: number) => limb(q, curve(pts, 7), wide, i % 2 ? shine : hairs, 1.2)
    const ruff = (q: Pixels, x: number, y: number, k: number) => { for (let i = 0; i < 4; i++) limb(q, [[x - k * 2 + k * i * 1.6, y - 1], [x + k * (i * 2 - 1), y + 5 - i * 0.9]], 2.8, i % 2 ? teal : lit(teal, 1.35), 1.4) }
    const cuff = (q: Pixels, a: Pt, b: Pt) => { bar(q, a, b, 4.6, gold, 3.8); q.line(a[0], a[1] - 1.5, b[0], b[1] - 1.5, pale) }
    const fingers = (q: Pixels, x: number, y: number, k: number) => { q.ellipse(x, y, 2, 2, skin); q.line(x, y - 1, x + k * 4, y - 3, skin); q.line(x, y, x + k * 4, y, skin); q.line(x, y + 1, x + k * 2, y + 3, skin) }
    if (side) {
      const hx = cx + 4, hy = 21 + d
      wing(p, cx + 1, 31 + d, -1, 0.86, 0.72)
      before(p, q => wing(q, cx - 3, 32 + d, -1, 1.04))
      // Skirt and legs trail behind as she leans into the air.
      before(p, q => { limb(q, [[cx, 48 + d], [cx - 3, 58], [cx - 9 - w, 70]], 5.4, lit(boot, 0.7), 3) })
      before(p, q => { limb(q, [[cx + 1, 48 + d], [cx + 4, 57], [cx - 1 + w, 65]], 5.6, (_, y) => (y < 57 ? skin : boot), 4); limb(q, [[cx - 1 + w, 65], [cx - 2 + w, 74]], 3.8, boot, 2.4) })
      before(p, q => q.poly([[cx - 5, 44 + d], [cx + 4, 44 + d], [cx + 4, 53], [cx - 5, 60 + w], [cx - 18, 68 + w], [cx - 26, 67 - w], [cx - 14, 57]], (x, y) => ((x + y * 1.5 + 200) % 8 < 3 ? night : blue)))
      before(p, q => q.poly([[cx - 1, 44 + d], [cx + 5, 45 + d], [cx + 4, 53], [cx - 7, 61 - w], [cx - 24, 62 + w], [cx - 11, 55]], (x, y) => ((x + y * 2 + 200) % 9 < 2 ? hex('#c9b78e') : cloth)))
      before(p, q => { q.poly([[cx - 5, 31 + d], [cx + 3, 30 + d], [cx + 7, 34 + d], [cx + 6, 38 + d], [cx + 3, 41 + d], [cx + 4, 46 + d], [cx - 5, 46 + d], [cx - 4, 40 + d]], slab(gold, cx - 5, 12)); q.rect(cx - 5, 43 + d, 9, 2, deep); q.rect(cx + 1, 43 + d, 2, 2, gem) })
      before(p, q => { for (let i = 0; i < 6; i++) tress(q, [[hx - 2, hy - 4 + i * 1.6], [hx - 11, hy - 5 + i * 2.4 + w * 0.6], [hx - 20, hy - 1 + i * 2.6 - w], [hx - 29 + i * 1.6, hy - 3 + i * 3.2 + w]], 4, i) })
      before(p, q => { q.ellipse(hx, hy, 6, 6.6, skin); q.rect(hx + 5, hy, 2, 2, skin); q.poly([[hx - 7, hy + 4], [hx - 6, hy - 5], [hx, hy - 8], [hx + 5, hy - 5], [hx + 1, hy - 2], [hx - 1, hy + 5]], hairs) })
      p.line(hx - 6, hy - 2, hx + 5, hy - 4, gold, 1); p.line(hx - 5, hy - 3, hx + 5, hy - 5, pale, 1); p.rect(hx + 4, hy - 7, 2, 3, gold); p.rect(hx + 5, hy - 5, 1, 1, gem); p.rect(hx + 3, hy - 1, 2, 2, INK); p.rect(hx + 4, hy - 1, 1, 1, hex('#ffe27a')); p.rect(hx + 4, hy + 3, 2, 1, hex('#9a4a3c')); p.rect(hx - 1, hy + 3, 1, 3, gold)
      before(p, q => { limb(q, [[cx, 33 + d], [cx + 8, 37 + d], [cx + 17, 31 + d + w]], 3.8, skin, 3); cuff(q, [cx + 10, 36 + d], [cx + 16, 32 + d + w]); fingers(q, cx + 19, 30 + d + w, 1) }); before(p, q => ruff(q, cx, 31 + d, -1))
      before(p, q => sword(q, cx + 23, 16 + bob(0), -0.22, 32)); before(p, q => sword(q, cx + 21, 50 + bob(1), 0.3, 35)); before(p, q => sword(q, cx - 31, 21 + bob(2), Math.PI + 0.22, 27)); before(p, q => sword(q, cx - 30, 54 + bob(3), Math.PI - 0.3, 28))
      return
    }
    const hx = cx, hy = 20 + d
    if (!back) { wing(p, cx - 3, 31 + d, -1, 1.04); wing(p, cx + 3, 31 + d, 1, 1.04) }
    for (const k of [-1, 1]) before(p, q => { const t = k * e; limb(q, [[cx + k * 3, 48 + d], [cx + k * 4, 57 + (t > 0 ? -1 : 0)], [cx + k * 2.5 + w * t, 66 - (t > 0 ? 3 : 0)]], 5.4, (_, y) => (y < 56 ? skin : boot), 4); limb(q, [[cx + k * 2.5 + w * t, 66 - (t > 0 ? 3 : 0)], [cx + k * 2 + w * t, 75 - (t > 0 ? 4 : 0)]], 3.8, boot, 2.2) })
    before(p, q => q.poly([[cx - 6, 44 + d], [cx + 6, 44 + d], [X(9), 56 + w], [X(4), 59], [X(1), 53], [X(-8), 66 - w], [X(-21), 72 + w], [X(-14), 60]], (x, y) => ((x * e + y * 1.4 + 200) % 8 < 3 ? night : blue)))
    before(p, q => q.poly([[X(-3), 44 + d], [X(4), 45 + d], [X(3), 54], [X(-7), 63 + w], [X(-25), 67 - w], [X(-12), 57]], (x, y) => ((x * e + y * 1.8 + 200) % 9 < 2 ? hex('#c9b78e') : cloth)))
    const low = (q: Pixels) => { limb(q, [[X(-8), 33 + d], [X(-14), 41 + d], [X(-7), 45 + d - w]], 3.8, skin, 3); cuff(q, [X(-14), 41 + d], [X(-9), 44 + d - w]); fingers(q, X(-5), 45 + d - w, e) }
    const high = (q: Pixels) => { limb(q, [[X(8), 32 + d], [X(14), 29 + d], [X(19), 21 + d + w]], 3.8, skin, 3); cuff(q, [X(15), 28 + d], [X(18), 22.5 + d + w]); fingers(q, X(20), 19 + d + w, e) }
    if (back) { before(p, low); before(p, high) }
    before(p, q => { q.poly([[cx - 7, 31 + d], [cx + 7, 31 + d], [cx + 7, 37 + d], [cx + 4, 41 + d], [cx + 6, 46 + d], [cx - 6, 46 + d], [cx - 4, 41 + d], [cx - 7, 37 + d]], slab(gold, cx - 7, 14)); q.rect(cx - 5, 43 + d, 11, 2, deep); if (!back) { q.rect(cx - 1, 42 + d, 3, 3, teal); q.rect(cx, 43 + d, 1, 1, gem) } })
    if (back) { p.rect(cx - 1, 33 + d, 1, 9, deep) } else { p.line(cx - 5, 37 + d, cx - 1, 38 + d, deep); p.line(cx + 1, 38 + d, cx + 5, 37 + d, deep); p.rect(cx, 32 + d, 1, 8, deep); p.rect(cx - 4, 33 + d, 2, 1, WHITE) }
    if (back) { before(p, q => { wing(q, cx - 3, 31 + d, -1, 1.04, 1, 0.2); wing(q, cx + 3, 31 + d, 1, 1.04, 1, 0.2) }) } else { before(p, low); before(p, high) }
    for (const k of [-1, 1]) before(p, q => ruff(q, cx + k * 7, 30 + d, k))
    // All that hair goes one way.
    const mane = (q: Pixels) => { for (let i = 0; i < 7; i++) tress(q, [[X(-2), hy - 5 + i * 1.5], [X(-10), hy - 6 + i * 2.3 + w * 0.6], [X(-19), hy - 2 + i * 2.5 - w], [X(-28 + i * 2), hy - 5 + i * 3.4 + w]], 4.2, i) }
    before(p, mane)
    if (back) { before(p, q => { orb(q, hx, hy, 7, 7.4, hairs); for (const u of [-3, 1]) q.line(X(u), hy - 5, X(u - 4), hy + 5, shine) }); p.line(hx - 6, hy - 3, hx + 5, hy - 3, gold); p.rect(hx - 1, hy - 4, 2, 3, pale) }
    else {
      before(p, q => { orb(q, hx, hy - 1, 7.4, 7.4, hairs); q.ellipse(hx, hy + 1, 5.6, 6.2, skin); q.rect(hx - 6, hy + 2, 2, 7, hairs); q.rect(hx + 5, hy + 1, 2, 7, shine) })
      p.poly([[hx - 6, hy - 3], [hx - 2, hy - 6], [hx, hy - 9], [hx + 2, hy - 6], [hx + 6, hy - 3], [hx + 2, hy - 4], [hx, hy - 2], [hx - 2, hy - 4]], gold); p.rect(hx - 1, hy - 6, 2, 2, gem); p.set(hx - 4, hy - 4, pale); p.set(hx + 3, hy - 4, pale)
      for (const k of [-1, 1]) { const x = k < 0 ? hx - 4 : hx + 2; p.rect(x, hy, 2, 2, INK); p.rect(k < 0 ? x + 1 : x, hy, 1, 1, hex('#ffe27a')); p.line(x, hy - 1 - (k < 0 ? 1 : 0), x + 1, hy - 1 - (k < 0 ? 0 : 1), hairs) } p.rect(hx - 1, hy + 4, 2, 1, hex('#9a4a3c'))
    }
    before(p, q => sword(q, cx - 35, 27 + bob(0), Math.PI + 0.22, 24)); before(p, q => sword(q, cx + 35, 28 + bob(1), -0.22, 24)); before(p, q => sword(q, cx - 28, 52 + bob(2), Math.PI - 0.3, 32)); before(p, q => sword(q, cx + 27, 50 + bob(3), 0.34, 32))
  } },

  /** A reef that got up and walked: crimson shelves of coral heaped on one shoulder, an orange sea fan for a crest, black rock arms with blue veins that arch over the surf, and gulls about it. */
  risenReef: { w: 104, h: 76, body: 41, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = side ? 50 : back ? 54 : 50, e = back ? -1 : 1, s = legs(step), d = sink(step), X = (u: number) => cx + e * u, foot = 73
    const red = hex('#cf2430'), wine = hex('#8c1428'), rose = hex('#f05a55'), orange = hex('#f58a2a'), amber = hex('#ffb84a'), rust = hex('#c2541e'), rock = hex('#2b2c3a'), slate = hex('#4b4e63'), blue = hex('#2f74e0'), azure = hex('#62b4ff'), sea = hex('#2fa694'), depth = hex('#1c7478'), glass = hex('#7fdcc4')
    // Black rock, with veins of blue running down it.
    const stone: Fill = (x, y) => { const k = (x * 0.9 + Math.sin(y * 0.33) * 2.4 + 200) % 7.5; return k < 1 ? azure : k < 2.1 ? blue : (x + y * 2) % 9 < 2 ? slate : rock }
    const arm = (q: Pixels, at: Pt[], wide: number, end: number, dim = 1) => { const c = curve(at, 6); limb(q, c, wide, (x, y) => lit(rock, (x * 3 + y * 2) % 11 < 3 ? 1.3 * dim : dim), end); const v = c.slice(2, -3); v.forEach(([x, y], i) => { if (i) q.line(v[i - 1][0] - 1, v[i - 1][1] + Math.sin(i - 1) * 1.4, x - 1, y + Math.sin(i) * 1.4, i % 5 === 0 ? azure : blue) }) }
    // Shelves of coral, thin and broad, the topmost widest.
    const shelf = (q: Pixels, x: number, y: number, r: number, i: number) => { q.ellipse(x, y + 1.3, r, 2, wine); q.ellipse(x, y, r, 1.9, i % 3 === 1 ? lit(red, 0.86) : red); q.rect(x - r * 0.6, y - 1.5, r * 0.9, 1, rose) }
    const heap = (q: Pixels, x: number, y: number, k: number, size: number, rows = 6) => { for (let i = rows; i >= 0; i--) for (const u of i % 2 ? [0.8, -0.8] : [1.3, -1.2, 0.1]) { const m = (1 - i * 0.1) * size; before(q, r => shelf(r, x + u * 6 * m + k * (rows - i) * 1.1 * size, y + i * 3.1 * size + (u > 1 || u < -1 ? 1.4 : 0), 6 * m, Math.round(i * 2 + u * 3 + 9))) } }
    const hand = (q: Pixels, x: number, y: number, k: number) => { for (const u of [-1, 0, 1]) limb(q, [[x + u * 2, y - 1], [x + u * 4.4, y + 4], [x + u * 4 - k * 1.5, y + 9 - Math.abs(u)]], 2.8, u ? rock : slate, 1.2) }
    const branch = (q: Pixels, x: number, y: number, a: number, l: number, n: number, i: number) => {
      const t = a + Math.sin(step * 1.57 + i) * 0.05, u = x + Math.cos(t) * l, v = y + Math.sin(t) * l
      q.line(x, y, u, v, n > 2 ? orange : n > 1 ? amber : hex('#ffd27a'), n > 2 ? 2 : 1); if (n > 1) { branch(q, u, v, a - 0.45, l * 0.8, n - 1, i + 1); branch(q, u, v, a + 0.45, l * 0.8, n - 1, i + 2) }
    }
    const fan = (q: Pixels, x: number, y: number, size: number, lean = 0) => { for (let i = 0; i < 5; i++) branch(q, x + (i - 2) * 3.4 * size, y, -1.57 + lean + (i - 2) * 0.36, 7.2 * size, i % 2 ? 4 : 3, i) }
    const tube = (q: Pixels, x: number, y: number, u: number, v: number, r = 4) => { limb(q, [[x, y], [x + u, y + v]], r, (g, h) => ((g - h + 200) % 5 < 1 ? rust : orange), r + 0.6); q.ellipse(x + u, y + v, r / 2 + 0.4, 1.5, rust); q.ellipse(x + u, y + v, r / 2 - 0.5, 0.9, hex('#5e2018')) }
    const gull = (x: number, y: number, k: number, i: number) => { const f = (step + i) % 4, v = f === 0 ? -4 : f === 2 ? 3 : -1, grey = hex('#8a93a6'); for (const u of [-1, 1]) { limb(p, [[x, y], [x + u * 4, y + v - 1], [x + u * 8, y + v + 1]], 2.4, u * k > 0 ? hex('#d3dae6') : WHITE, 1.2); p.rect(x + u * 8 - 1, y + v, 2, 2, grey) } p.ellipse(x, y + 0.5, 3.6, 2, WHITE); p.ellipse(x + k * 3, y, 1.8, 1.6, WHITE); p.rect(x + k * 5 - (k > 0 ? 0 : 1), y, 2, 1, hex('#f0a52e')) }
    // The wave it wades in, which curls as it goes.
    const surf = (q: Pixels, l: number, r: number) => {
      const top = (x: number) => 62 + Math.sin(x * 0.17 + step * 1.57) * 2.4 + Math.sin(x * 0.41 - step * 1.57) * 1.2 + Math.max(0, 7 - (x - l) * 0.8) + Math.max(0, 7 - (r - x) * 0.8)
      for (let x = l; x <= r; x++) { const t = Math.round(top(x)); for (let y = t; y <= foot; y++) { if (y > foot - Math.max(0, 3 - Math.min(x - l, r - x))) continue; const k = y - t, a = Math.sin(x * 0.24 + y * 1.5 + Math.sin(x * 0.13) * 2 + step * 1.57); q.set(x, y, k < 2 ? WHITE : k < 3 && a > 0 ? WHITE : y > foot - 2 ? (a > 0 ? WHITE : glass) : a > 0.72 ? glass : a < -0.55 ? depth : sea) } }
    }
    const spray = (q: Pixels, x: number, y: number) => { for (const [u, v, r] of [[-4, 1, 2.4], [0, -1, 3], [4, 1, 2.2], [1, -4 - d, 1.4], [-3, -4 + d, 1]]) q.ellipse(x + u, y + v, r, r, u ? hex('#dff5f2') : WHITE) }
    if (side) {
      gull(13, 14 - d * 2, 1, 0); gull(90, 10 + d * 2, 1, 1)
      arm(p, [[cx + 2, 34 + d], [cx + 16, 21 + d], [cx + 30 + s * 2, 30 + d], [cx + 32 + s * 3, 47 + d]], 8, 6, 0.8); hand(p, cx + 32 + s * 3, 48 + d, 1)
      before(p, q => fan(q, cx - 6, 27 + d, 1.05, -0.12))
      before(p, q => { q.poly([[cx - 16, 30 + d], [cx - 8, 22 + d], [cx + 8, 22 + d], [cx + 16, 30 + d], [cx + 12, 46], [cx + 9, 68], [cx - 9, 68], [cx - 12, 46]], stone) })
      for (const [x, y, u, v] of [[-10, 46, -7, -4], [-10, 38, -8, -5], [-9, 31, -7, -8], [-4, 28, -3, -9]] as [number, number, number, number][]) before(p, q => tube(q, cx + x, y + d, u, v))
      before(p, q => heap(q, cx + 5, 17 + d, 1, 1.05, 6))
      before(p, q => { arm(q, [[cx - 3, 36 + d], [cx + 5, 30 + d], [cx + 15 - s * 4, 38 + d], [cx + 11 - s * 7, 66]], 9, 7) }); before(p, q => heap(q, cx + 12 - s * 3, 34 + d, 0.2, 0.66, 4))
      before(p, q => surf(q, 8, 96)); before(p, q => spray(q, cx + 11 - s * 7, 63))
      return
    }
    gull(X(-37), 11 + d * 2, e, 0); gull(X(39), 10 - d * 2, e, 1)
    before(p, q => fan(q, X(7), 25 + d, 1.15, e * 0.1))
    const left = (q: Pixels) => { arm(q, [[X(-8), 38 + d], [X(-22), 32 + d], [X(-33), 38 + d - s], [X(-34 - s), 66]], 8, 9) }
    // The far arm hangs from its elbow, and the fingers trail.
    const right = (q: Pixels) => { arm(q, [[X(8), 35 + d], [X(19), 24 + d], [X(31), 24 + d + s], [X(38), 35 + d + s], [X(37 + s), 47 + d + s]], 9, 6); hand(q, X(37 + s), 48 + d + s, e) }
    before(p, left); before(p, right)
    before(p, q => heap(q, X(-34), 31 + d - s, -e * 0.3, 0.72, 5)); before(p, q => heap(q, X(37), 24 + d + s, e * 0.4, 0.72, 4))
    // The trunk: a spout of rock, wide above and narrow where it stands in the water.
    before(p, q => q.poly([[X(-18), 28 + d], [X(-8), 22 + d], [X(10), 22 + d], [X(16), 30 + d], [X(13), 44], [X(10), 68], [X(-9), 68], [X(-11), 46]], stone))
    for (const [x, y, u, v] of [[11, 52, 7, -4], [11, 45, 8, -5], [11, 37, 7, -7], [8, 31, 5, -11], [3, 29, 1, -11]] as [number, number, number, number][]) before(p, q => tube(q, X(x), y + d, e * u, v))
    if (back) before(p, q => { for (let i = 0; i < 4; i++) q.poly([[cx - 5 + i, 30 + i * 8 + d], [cx, 26 + i * 8 + d], [cx + 5 - i, 30 + i * 8 + d], [cx, 35 + i * 8 + d]], i % 2 ? slate : lit(slate, 0.8)) })
    before(p, q => heap(q, X(-12), 16 + d, -e, 1.25, 7))
    before(p, q => surf(q, Math.min(X(-46), X(46)), Math.max(X(-46), X(46)))); before(p, q => spray(q, X(-34 - s), 64)); before(p, q => spray(q, X(14), 64))
  } },

  /** A dead tyrant of the swamp, all moss and dry sticks: a jaw hung open on violet light, two long horns swept back, a hedge of spikes down its spine and small arms with very large claws. */
  rottingRegisaur: { w: 112, h: 74, body: 42, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = side ? 56 : 54, s = legs(step), d = sink(step), w = [0, 1.5, 0, -1.5][step % 4], foot = 71, gape = step % 2 ? 2 : 0
    const moss = hex('#6f7152'), dark = hex('#43473a'), gloom = hex('#2e332e'), bone = hex('#a89f78'), pale = hex('#d6cda4'), stick = hex('#7d6c4e'), violet = hex('#b33ad6'), pink = hex('#f08cf2'), plum = hex('#5c1f5e'), tooth = hex('#eee6c4'), teal = hex('#5a7a6e')
    // Hide that hangs in strands.
    const hide: Fill = (x, y) => { const k = (x * 1.3 + Math.sin(y * 0.45 + x * 0.2) * 2.6 + 200) % 8; return k < 1.8 ? dark : k > 6.6 ? lit(moss, 1.28) : (x * 7 + y * 5) % 23 === 0 ? bone : moss }
    const dim: Fill = (x, y) => ((x * 1.3 + Math.sin(y * 0.4) * 2 + 200) % 7 < 2 ? gloom : dark)
    const spike = (q: Pixels, x: number, y: number, u: number, v: number, wide = 4, f: RGB = bone) => { q.poly([[x - wide / 2, y + 1], [x + u, y + v], [x + wide / 2, y + 1]], (a, b) => ((a + b) % 5 === 0 ? stick : b < y + v * 0.6 ? lit(f, 1.15) : f)) }
    const horn = (q: Pixels, at: Pt[], f: RGB) => { const c = curve(at, 7); limb(q, c, 6.4, f, 1.2); c.forEach(([x, y], i) => { if (i % 3 === 1 && i < c.length - 4) q.line(x, y - 2, x + 1, y + 2, stick) }) }
    const claws = (q: Pixels, x: number, y: number, k: number, long = 6) => { for (let i = 2; i >= 0; i--) before(q, r => limb(r, curve([[x + k * (i * 3 - 2), y], [x + k * (i * 4.4), y + long * 0.45], [x + k * (i * 4.4 - 2.5), y + long]], 4), 3, pale, 1)) }
    const fang = (q: Pixels, x: number, y: number, v: number) => { q.line(x, y, x, y + v, tooth); q.line(x + 1, y, x + 1, y + v * 0.45, lit(tooth, 0.82)) }
    const hole = (q: Pixels, x: number, y: number, a: number, b: number) => { q.ellipse(x, y, a + 1, b + 1, gloom); q.ellipse(x, y, a, b, plum); q.ellipse(x - 0.6, y - 0.4, a * 0.6, b * 0.6, violet); q.rect(x - 1, y - 1, 1, 1, pink) }
    const toes = (q: Pixels, x: number, y: number, f: Fill) => { q.poly([[x - 5, y + 1], [x - 4, y - 4], [x + 4, y - 4], [x + 8, y + 1]], f); for (const u of [0, 3, 6]) q.rect(x + u, y - 1, 2, 2, pale) }
    if (side) {
      const hx = 78, hy = 21 + d
      const leg = (q: Pixels, k: number, f: Fill) => { const up = k > 0 && s ? 2 : 0, x = 37 + k * 7; limb(q, [[38, 40 + d], [x + 6, 50 + d], [x - 2, 62 - up], [x + 1, foot - 3 - up]], 13, f, 5.4); toes(q, x + 2, foot - up, f) }
      const arm = (q: Pixels, k: number, f: Fill) => { const x = 62 + k; limb(q, [[x - 1, 36 + d], [x - 4, 46 + d], [x + 6, 50 + d + s * (k ? -1 : 1)]], 6, f, 4); claws(q, x + 6, 50 + d + s * (k ? -1 : 1), 1, 10) }
      leg(p, s ? -s : -0.7, dim); before(p, q => arm(q, 11, dim))
      // A brush of a tail.
      before(p, q => { for (let i = 0; i < 13; i++) { const t = i / 12, x = 31 - t * 21, y = 36 + d + t * 3 + w * t * 1.6; limb(q, [[x + 3, y], [x - 6 - t, y + (i % 2 ? 9 : -10) * (1 - t * 0.5)]], 4.5, i % 3 ? teal : lit(teal, 0.72), 1.4) } limb(q, [[32, 37 + d], [18, 38 + d + w], [9, 39 + d + w * 1.6]], 8, (x, y) => ((x * 2 + y * 3 + 200) % 9 < 3 ? lit(teal, 0.7) : teal), 3) })
      for (let i = 0; i < 11; i++) { const x = 24 + i * 3.9, y = 29 + d - Math.sin((i / 10) * 2.6) * 5; spike(p, x, y + 4, -3 + i * 0.5, -17 - ((i * 5) % 4) + (i > 7 ? (i - 7) * 2 : 0), 5, i % 2 ? bone : stick) }
      before(p, q => { limb(q, curve([[34, 37 + d], [48, 34 + d], [60, 33 + d], [71, 26 + d]], 5), 23, hide, 15); q.ellipse(40, 39 + d, 12, 12, hide); for (let i = 0; i < 9; i++) { const x = 42 + i * 3; q.line(x, 43 + d, x - 1 + w * 0.5, 50 + d + (i % 3) * 2 - i * 0.6, i % 2 ? moss : dark, 2) } })
      hole(p, 62, 33 + d, 4, 5.6); hole(p, 50, 38 + d, 2.4, 3.4); for (let i = 0; i < 3; i++) p.line(57 + i * 4, 26 + d, 58 + i * 4, 40 + d, bone)
      for (const [x, y, u, v] of [[56, 42, -3, -20], [54, 40, 8, -14], [47, 44, 13, -3]]) before(p, q => bar(q, [x, y + d], [x + u, y + v + d], 3, stick, 2))
      before(p, q => leg(q, s ? s : 0.5, hide)); before(p, q => arm(q, 0, hide))
      before(p, q => horn(q, [[hx + 2, hy - 7], [hx - 8, hy - 9], [hx - 20, hy - 11], [hx - 29, hy - 14], [hx - 33, hy - 19]], lit(bone, 0.72)))
      // The far side of the maw, then the jaws about it.
      before(p, q => { q.poly([[hx - 7, hy - 5], [hx + 20, hy], [hx + 15, hy + 21 + gape], [hx - 2, hy + 15]], (x, y) => { const t = Math.hypot(x - hx - 1, (y - hy - 6) * 1.2); return t < 5 ? pink : t < 10 ? violet : plum }) })
      before(p, q => { q.poly([[hx - 8, hy + 5], [hx - 3, hy + 9], [hx + 3, hy + 16 + gape], [hx + 14, hy + 18 + gape], [hx + 17, hy + 21 + gape], [hx + 12, hy + 25 + gape], [hx + 1, hy + 23 + gape], [hx - 8, hy + 16]], hide) })
      for (let i = 0; i < 5; i++) fang(p, hx + 3 + i * 3, hy + 17 + gape + Math.min(i, 2) * 0.5, -5 + (i % 2))
      for (let i = 0; i < 5; i++) p.line(hx - 4 + i * 4, hy + 20 + gape, hx - 5 + i * 4 + w * 0.5, hy + 24 + gape + (i % 2) * 2, i % 2 ? moss : stick)
      before(p, q => { q.poly([[hx - 9, hy + 7], [hx - 9, hy - 5], [hx - 3, hy - 10], [hx + 5, hy - 9], [hx + 10, hy - 6], [hx + 17, hy - 8], [hx + 24, hy - 5], [hx + 26, hy], [hx + 24, hy + 5], [hx + 12, hy + 4], [hx + 3, hy + 5], [hx - 2, hy + 11]], hide) })
      for (let i = 0; i < 7; i++) fang(p, hx + 4 + i * 3, hy + 4, 4 + (i % 2) * 2)
      p.line(hx + 4, hy + 3, hx + 24, hy + 3, gloom); p.ellipse(hx + 21, hy - 3, 2, 1.6, gloom); p.line(hx + 8, hy - 3, hx + 16, hy - 4, lit(moss, 1.4))
      p.ellipse(hx + 2, hy - 4, 3.6, 2.8, gloom); p.ellipse(hx + 2.5, hy - 4, 2.4, 1.8, violet); p.rect(hx + 2, hy - 5, 2, 2, pink); p.line(hx - 2, hy - 8, hx + 6, hy - 6, bone, 2)
      before(p, q => horn(q, [[hx - 3, hy - 4], [hx - 13, hy - 2], [hx - 26, hy - 4], [hx - 37, hy - 8], [hx - 43, hy - 16]], bone)); for (let i = 0; i < 4; i++) p.line(hx - 10 - i * 5, hy, hx - 11 - i * 5 + w * 0.5, hy + 5 + (i % 2) * 2, i % 2 ? moss : dark)
      return
    }
    const leg = (k: number) => { const up = s * k > 0 ? 2 : 0; before(p, q => { limb(q, [[cx + k * 13, 46 + d], [cx + k * 18, 54 + d - up], [cx + k * 16, 67 - up]], 13, hide, 8); q.poly([[cx + k * 16 - 7, foot + 1 - up], [cx + k * 16 - 5, 63 - up], [cx + k * 16 + 5, 63 - up], [cx + k * 16 + 7, foot + 1 - up]], hide); if (!back) for (const u of [-5, -1, 3]) q.rect(cx + k * 16 + u, foot - 2 - up, 3, 3, pale) }) }
    if (back) {
      for (const k of [-1, 1]) before(p, q => horn(q, [[cx + k * 5, 19 + d], [cx + k * 17, 19 + d], [cx + k * 30, 13 + d], [cx + k * 36, 4 + d]], bone))
      before(p, q => q.ellipse(cx, 19 + d, 11, 9, hide)); for (const k of [-1, 1]) before(p, q => { limb(q, [[cx + k * 15, 36 + d], [cx + k * 23, 44 + d], [cx + k * 24, 49 + d + s * k]], 5, dim, 4); claws(q, cx + k * 24, 50 + d + s * k, k, 7) })
      leg(-1); leg(1)
      for (let i = 0; i < 9; i++) spike(p, cx - 18 + i * 4.5, 29 + d - Math.sin(((i + 0.5) / 9) * 3.14) * 6, (i - 4) * 1.5, -11 - (i % 2) * 4, 3.6, i % 2 ? bone : stick)
      before(p, q => orb(q, cx, 41 + d, 20, 18, moss)); p.ellipse(cx, 41 + d, 20, 18, (x, y) => { const c = hide(x, y); return c === moss ? null : c })
      for (let j = 0; j < 4; j++) before(p, q => { for (const k of [-1, 0, 1]) spike(q, cx + k * (9 - j), 31 + j * 6 + d + Math.abs(k) * 2, k * 4, -9, 5, (j + k) % 2 ? bone : stick) })
      before(p, q => { for (let i = 0; i < 14; i++) { const t = i / 13, x = cx + Math.sin(t * 2.2) * w * 2.4, y = 44 + d + t * 21; for (const k of [-1, 1]) limb(q, [[x, y - 3], [x + k * (12 - t * 7), y + 5 - t * 2]], 3.6, (i + k) % 3 ? teal : lit(teal, 0.7), 1.4) } limb(q, [[cx, 44 + d], [cx + w, 55], [cx + w * 2.2, 66]], 8, (x, y) => ((x * 2 + y * 3 + 200) % 9 < 3 ? lit(teal, 0.7) : teal), 4) })
      return
    }
    for (const k of [-1, 1]) for (let i = 0; i < 4; i++) limb(p, [[cx + k * (18 - i * 2), 42 - i * 4 + d], [cx + k * (31 - i * 3 - (i % 2) * 3), 33 - i * 6 + d]], 4, i % 2 ? bone : stick, 1)
    leg(-1); leg(1)
    before(p, q => { q.ellipse(cx, 42 + d, 21, 17, hide); for (let i = 0; i < 9; i++) q.line(cx - 15 + i * 3.6, 53 + d, cx - 15 + i * 3.6 + w * 0.5, 59 + d + (i % 2) * 2, i % 2 ? moss : dark, 2) })
    hole(p, cx - 14, 38 + d, 3, 5); hole(p, cx + 14, 42 + d, 2.4, 4)
    for (const k of [-1, 1]) before(p, q => { limb(q, [[cx + k * 16, 36 + d], [cx + k * 24, 43 + d], [cx + k * 21, 50 + d + s * k]], 6.4, hide, 4.6); claws(q, cx + k * 22, 51 + d + s * k, -k, 10) })
    const hy = 21 + d
    for (const k of [-1, 1]) before(p, q => horn(q, [[cx + k * 7, hy - 4], [cx + k * 18, hy - 1], [cx + k * 31, hy - 6], [cx + k * 39, hy - 16]], bone))
    before(p, q => q.poly([[cx - 10, hy + 8], [cx + 10, hy + 8], [cx + 10, hy + 22 + gape], [cx + 6, hy + 30 + gape], [cx - 6, hy + 30 + gape], [cx - 10, hy + 22 + gape]], hide))
    p.poly([[cx - 8, hy + 8], [cx + 8, hy + 8], [cx + 8, hy + 21 + gape], [cx + 5, hy + 26 + gape], [cx - 5, hy + 26 + gape], [cx - 8, hy + 21 + gape]], (x, y) => { const t = Math.hypot(x + 0.5 - cx, (y - hy - 16) * 0.8); return t < 3.4 ? pink : t < 6.6 ? violet : plum })
    for (let i = 0; i < 5; i++) fang(p, cx - 6 + i * 3 - (i > 2 ? 1 : 0), hy + 25 + gape - Math.abs(i - 2), -4)
    before(p, q => q.poly([[cx - 12, hy + 4], [cx - 11, hy - 6], [cx - 5, hy - 11], [cx + 5, hy - 11], [cx + 11, hy - 6], [cx + 12, hy + 4], [cx + 9, hy + 11], [cx - 9, hy + 11]], hide))
    before(p, q => q.ellipse(cx, hy + 5, 8.5, 5.5, (x, y) => (y < hy + 3 ? lit(moss, 1.35) : (x + y * 2) % 9 < 2 ? dark : lit(moss, 1.12))))
    for (let i = 0; i < 6; i++) fang(p, cx - 8 + i * 3, hy + 10, 4 + (i % 2) * 2)
    p.rect(cx - 8, hy + 9, 17, 1, gloom); p.rect(cx - 1, hy - 9, 2, 8, lit(moss, 1.35))
    for (const k of [-1, 1]) { const x = cx + k * 7; p.ellipse(x, hy - 1, 3.6, 2.8, gloom); p.ellipse(x, hy - 1, 2.4, 1.8, violet); p.rect(x - 1, hy - 2, 2, 2, pink); p.line(cx + k * 3, hy - 2, cx + k * 10, hy - 6, bone, 2); p.rect(cx + k * 4 - 1, hy + 3, 2, 2, gloom) }
  }, spark(p, view, step) {
    if (view === 'back') return
    // What it breathes.
    for (const [u, v, k] of [[0, 0, 0], [5, 6, 1], [-5, 9, 2], [2, 13, 3]]) { const t = (step + k) % 4; p.set((view === 'side' ? 102 + t : 54 + u), (view === 'side' ? 30 + v * 0.7 - t : 40 + v * 0.5 - t), t < 2 ? hex('#f08cf2') : hex('#b33ad6')) }
  } },

  /** A rider of cooling rock on a horse of the same, reared up with the fire showing through every crack: a long curved blade held high behind, a burning lance beyond the horse's neck, a mane of flame. */
  cavalierOfFlame: { w: 92, h: 88, body: 46, glow: 0.3, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = 46, e = back ? -1 : 1, s = legs(step), d = sink(step), w = [0, 1.5, 0, -1.5][step % 4], foot = 84, X = (u: number) => cx + e * u
    const coal = hex('#2b2630'), slate = hex('#464757'), ember = hex('#e2501e'), hot = hex('#ffb52e'), white = hex('#fff0a8')
    // Long cracks that run down and about, with the blue of cold stone between.
    const rock: Fill = (x, y) => { const k = Math.sin(x * 0.34 + Math.sin(y * 0.3) * 1.5 + y * 0.2), v = Math.abs(k); return v < 0.24 && Math.sin(y * 0.45 + x * 0.2) > -0.5 ? (Math.sin(y * 0.45 + x * 0.2) > 0.6 ? hot : ember) : k > 0.72 ? slate : coal }
    const mail: Fill = (x, y) => ((x * 2 + y) % 13 === 0 ? ember : (y + x) % 8 < 2 ? lit(slate, 1.15) : hex('#3b3b4a'))
    const dim: Fill = (x, y) => (Math.abs(Math.sin(x * 0.45 + y * 0.35)) < 0.14 ? ember : lit(coal, 0.85))
    // Where a leg ends it is fire already.
    const shin = (y0: number, y1: number, f: Fill): Fill => (x, y) => { const t = (y - y0) / (y1 - y0) + Math.sin(x * 1.7 + y) * 0.1; return t > 0.8 ? white : t > 0.6 ? hot : t > 0.45 ? ember : typeof f === 'function' ? f(x, y) : f }
    const tongue = (q: Pixels, x: number, y: number, wide: number, u: number, v: number, f: RGB) => q.poly([[x - wide / 2, y], [x - wide * 0.4 + u * 0.35, y + v * 0.45], [x + u, y + v], [x + wide * 0.45 + u * 0.3, y + v * 0.4], [x + wide / 2, y], [x, y + wide * 0.3]], f)
    const flames = (q: Pixels, pts: Pt[], tall: number, lean: number, wide = 7) => { for (const [f, m] of [[ember, 1], [EMBER, 0.72], [hot, 0.5], [white, 0.25]] as [RGB, number][]) pts.forEach(([x, y], i) => { const t = tall * (0.7 + 0.3 * Math.sin(i * 2.4 + step * 1.57)); tongue(q, x, y, wide * (0.4 + m * 0.6), lean * t * m, -t * m, f) }) }
    const ground = () => { for (let x = cx - 27; x < cx + 28; x++) { const a = Math.sin(x * 0.6 + step * 1.57); p.rect(x, foot - 1, 1, 3, a > 0.3 ? white : hot) } const pts: Pt[] = []; for (let i = 0; i < 10; i++) pts.push([cx - 24 + i * 5.4, foot]); flames(p, pts, 9, 0.1, 6) }
    const blade1 = (q: Pixels, x: number, y: number, k: number) => { const c = curve([[x - k * 2.5, y + 13], [x, y], [x - k * 2, y - 14], [x - k * 7, y - 29]], 8); limb(q, c, 3.6, (a, b) => ((a + b) % 9 === 0 ? white : b < y - 2 ? hot : ember), 1.4); c.forEach(([a, b]) => q.line(a - (k > 0 ? 1.6 : -0.6), b, a - (k > 0 ? 1.6 : -0.6), b, hex('#7a3a24'))); q.rect(x - 1, y - 2, 3, 5, coal) }
    const lance = (q: Pixels, a: Pt, b: Pt) => { const m: Pt = [a[0] + (b[0] - a[0]) * 0.62, a[1] + (b[1] - a[1]) * 0.62], n = Math.hypot(b[0] - a[0], b[1] - a[1]), u = (b[0] - a[0]) / n, v = (b[1] - a[1]) / n; bar(q, a, m, 2.4, hex('#8a4524')); q.poly([[m[0] - v * 3.2, m[1] + u * 3.2], b, [m[0] + v * 3.2, m[1] - u * 3.2], [m[0] - u * 3, m[1] - v * 3]], ember); q.poly([[m[0] - v * 1.8, m[1] + u * 1.8], [b[0] - u * 2, b[1] - v * 2], [m[0] + v * 1.8, m[1] - u * 1.8]], white) }
    const helm = (q: Pixels, x: number, y: number) => {
      q.poly([[x - 6, y + 4], [x - 6, y - 3], [x - 2, y - 7], [x + 3, y - 7], [x + 6, y - 3], [x + 6, y + 3], [x + 3, y + 7], [x - 2, y + 7]], ball(slate, x, y, 7, 8))
    }
    if (side) {
      const hx = cx - 11, hy = 22 + d
      ground()
      const hind = (q: Pixels, x: number, f: Fill, up: number) => { limb(q, [[x, 56 + d], [x + 5, 64 + d], [x - 3, 73 - up], [x, foot - 1 - up]], 11, shin(62, foot, f), 4.6); q.rect(x - 2, foot - 2 - up, 6, 2, white) }
      const fore = (q: Pixels, x: number, y: number, k: number, f: Fill) => { limb(q, [[cx + 9, 41 + d], [x, y + d - k], [x + 2, y + 9 + d - k * 2], [x + 6, y + 13 + d - k * 2]], 8, shin(y - 4, y + 12, f), 3.4); q.ellipse(x + 6, y + 13 + d - k * 2, 2.8, 2.2, white) }
      flames(p, [[cx - 20, 56], [cx - 22, 61], [cx - 24, 65]], 15, -0.7)
      hind(p, cx - 13 - s * 2, dim, s > 0 ? 0 : d * 2); before(p, q => fore(q, cx + 24, 38, -w, dim)); before(p, q => lance(q, [cx - 8, 38 + d], [90, 24 + d]))
      flames(p, [[hx - 4, hy + 16], [hx - 5, hy + 10], [hx - 5, hy + 4], [hx - 3, hy - 2], [hx + 1, hy - 4]], 13, -0.5)
      flames(p, [[cx + 1, 36 + d], [cx + 2, 30 + d], [cx + 3, 24 + d], [cx + 6, 19 + d], [cx + 10, 16 + d], [cx + 15, 15 + d]], 13, -0.7)
      // The body slants up from haunch to chest, and the neck goes on from there.
      before(p, q => { limb(q, curve([[cx - 12, 56 + d], [cx, 50 + d], [cx + 8, 41 + d]], 5), 20, rock, 19); limb(q, curve([[cx + 8, 38 + d], [cx + 11, 28 + d], [cx + 10, 20 + d]], 5), 16, rock, 9) })
      for (let i = 0; i < 6; i++) { const x = cx - 7 + i * 3, y = 61 + d - i * 2.4; p.line(x, y, x - 4, y - 6, i % 2 ? hot : ember); p.line(x - 4, y - 6, x - 3, y - 9, ember) }
      before(p, q => { q.poly([[cx + 5, 22 + d], [cx + 7, 14 + d], [cx + 15, 13 + d], [cx + 24, 16 + d], [cx + 31, 20 + d], [cx + 31, 24 + d], [cx + 27, 25 + d], [cx + 19, 24 + d], [cx + 12, 28 + d]], rock); q.poly([[cx + 7, 15 + d], [cx + 6, 8 + d], [cx + 11, 14 + d]], slate) })
      p.line(cx + 9, 14 + d, cx + 24, 16 + d, hot); p.line(cx + 23, 24 + d, cx + 30, 23 + d, ember); p.rect(cx + 15, 17 + d, 3, 2, white); p.rect(cx + 28, 20 + d, 2, 1, hot)
      before(p, q => hind(q, cx - 15 + s * 2, rock, s < 0 ? 0 : d * 2)); before(p, q => fore(q, cx + 20, 46, w, rock))
      // The rider, low in the saddle.
      before(p, q => { limb(q, [[hx - 1, 46 + d], [hx + 9, 50 + d], [hx + 6, 60 + d]], 6.4, mail, 4.4); q.ellipse(hx + 8, 61 + d, 3.4, 1.8, slate) })
      before(p, q => q.poly([[hx - 5, hy + 9], [hx + 4, hy + 8], [hx + 6, hy + 14], [hx + 3, 48 + d], [hx - 5, 48 + d]], mail))
      before(p, q => limb(q, [[hx + 1, hy + 11], [hx + 6, hy + 18], [hx + 13, hy + 15]], 4, slate, 3)); before(p, q => { blade1(q, hx - 20, 36 + d - s, 1); limb(q, [[hx - 2, hy + 11], [hx - 11, hy + 14], [hx - 19, 36 + d - s]], 4.4, mail, 3.2); q.ellipse(hx - 19, 36 + d - s, 2.4, 2.4, slate) })
      before(p, q => orb(q, hx - 1, hy + 10, 4, 3.4, slate)); before(p, q => helm(q, hx, hy)); p.poly([[hx + 1, hy - 1], [hx + 6, hy - 2], [hx + 6, hy + 4], [hx + 2, hy + 5]], INK); p.rect(hx + 2, hy, 4, 2, hot); p.rect(hx + 4, hy, 1, 1, white); p.line(hx - 4, hy - 4, hx, hy + 5, ember)
      return
    }
    const hx = X(-9), hy = 21 + d
    ground()
    before(p, q => lance(q, [X(-1), 42 + d], [X(41), 5 + d]))
    flames(p, [[hx - 7, hy + 12], [hx - 6, hy + 5], [hx - 5, hy - 1], [hx, hy - 4], [hx + 5, hy - 1], [hx + 7, hy + 6]], 12, e * -0.15)
    if (back) flames(p, [[X(6), 26 + d], [X(8), 20 + d], [X(11), 17 + d], [X(14), 20 + d]], 12, 0.2)
    const hind = (k: number) => before(p, q => { const up = s * k > 0 ? 2 : 0; limb(q, [[cx + k * 7, 58 + d], [cx + k * 12, 66 + d], [cx + k * 8, 74 - up], [cx + k * 9, foot - 2 - up]], 11, shin(62, foot, rock), 5); q.rect(cx + k * 9 - 3, foot - 2 - up, 6, 2, white) })
    const head = (q: Pixels) => {
      const x = X(9), y = 24 + d
      for (const k of [-1, 1]) q.poly([[x + k * 6, y - 5], [x + k * 6, y - 13], [x + k, y - 7]], slate)
      q.poly([[x - 6, y - 8], [x + 6, y - 8], [x + 7, y - 2], [x + 4, y + 6], [x + 5, y + 12], [x + 2, y + 16], [x - 2, y + 16], [x - 5, y + 12], [x - 4, y + 6], [x - 7, y - 2]], (a, b) => (a < x - 2 ? slate : a > x + 3 ? lit(coal, 0.85) : b > y + 9 ? slate : coal))
    }
    const neck = (q: Pixels) => limb(q, curve([[X(0), 46 + d], [X(5), 36 + d], [X(8), 25 + d]], 5), 19, rock, 10)
    const arms = (q: Pixels) => { blade1(q, hx - e * 20, 36 + d - s, e); limb(q, [[hx - e * 5, hy + 11], [hx - e * 12, hy + 16], [hx - e * 19, 36 + d - s]], 4.6, mail, 3.4); q.ellipse(hx - e * 19, 36 + d - s, 2.5, 2.5, slate) }
    const rider = (q: Pixels) => q.poly([[hx - 7, hy + 8], [hx + 7, hy + 8], [hx + 6, hy + 16], [hx + 5, 50 + d], [hx - 5, 50 + d], [hx - 6, hy + 16]], mail)
    if (back) {
      before(p, neck); before(p, head); flames(p, [[X(5), 38 + d], [X(7), 32 + d], [X(8), 26 + d], [X(9), 20 + d]], 12, 0.25)
      hind(-1); hind(1); before(p, q => q.ellipse(cx, 55 + d, 14, 14, rock))
      for (const k of [-1, 1]) before(p, q => { limb(q, [[hx + k * 4, 47 + d], [hx + k * 11, 52 + d], [hx + k * 11, 61 + d]], 6, mail, 4); q.ellipse(hx + k * 11, 62 + d, 3, 1.8, slate) })
      before(p, rider); before(p, arms); for (const k of [-1, 1]) before(p, q => orb(q, hx + k * 7, hy + 10, 4, 3.2, slate)); before(p, q => helm(q, hx, hy)); p.line(hx, hy - 6, hx, hy + 5, ember); p.line(hx, hy + 11, hx, 46 + d, hot)
      flames(p, [[cx - 3, 74], [cx, 78], [cx + 3, 73], [cx, 68]], 15, w * 0.15)
      return
    }
    hind(-1); hind(1)
    before(p, rider); before(p, arms); for (const k of [-1, 1]) before(p, q => orb(q, hx + k * 7, hy + 10, 4, 3.2, slate))
    before(p, q => helm(q, hx, hy)); p.poly([[hx - 4, hy - 2], [hx, hy], [hx + 4, hy - 2], [hx + 4, hy + 3], [hx, hy + 6], [hx - 4, hy + 3]], INK); for (const k of [-1, 1]) { p.rect(k < 0 ? hx - 3 : hx + 1, hy, 2, 2, hot); p.set(k < 0 ? hx - 2 : hx + 1, hy, white) } p.line(hx - 2, hy - 7, hx, hy - 2, ember)
    before(p, q => { limb(q, [[hx - 2, 48 + d], [hx - 8, 54 + d], [hx - 8, 62 + d]], 6, mail, 4); q.ellipse(hx - 8, 63 + d, 3, 1.8, slate) })
    flames(p, [[X(14), 38 + d], [X(15), 31 + d], [X(13), 24 + d], [X(10), 17 + d], [X(5), 17 + d], [X(2), 24 + d]], 11, 0.2)
    before(p, q => { q.ellipse(cx + 1, 53 + d, 13, 15, rock) }); before(p, neck)
    // Ribs, with the furnace behind them.
    for (let i = 0; i < 5; i++) { const y = 52 + i * 3 + d; p.line(cx - 7 + i * 0.8, y, cx + 1, y + 2, i % 2 ? hot : ember); p.line(cx + 1, y + 2, cx + 9 - i * 0.8, y, i % 2 ? hot : ember) }
    for (const k of [-1, 1]) before(p, q => { const u = k * w; limb(q, [[cx + k * 8 + 1, 46 + d], [cx + k * 16 + 1, 42 + d - u], [cx + k * 17 + 1, 52 + d - u], [cx + k * 13 + 1, 56 + d - u]], 7.4, shin(38, 56, rock), 4); q.ellipse(cx + k * 13 + 1, 57 + d - u, 3, 2.4, white) })
    before(p, head); const x = X(9), y = 24 + d
    p.line(x, y - 8, x, y + 3, hot); p.line(x, y + 3, x - 3, y + 7, ember); p.line(x, y + 3, x + 3, y + 7, ember); for (const k of [-1, 1]) { p.rect(k < 0 ? x - 6 : x + 4, y - 2, 2, 3, white); p.rect(k < 0 ? x - 4 : x + 2, y + 11, 2, 2, hot) }
  }, spark(p, view, step) {
    for (const [x, y, k] of [[8, 60, 0], [84, 52, 1], [78, 70, 2], [14, 74, 3], [70, 26, 2], [26, 12, 1]]) { const t = (step + k) % 4; p.set(view === 'back' ? 91 - x : x, y - t * 2, t % 2 ? EMBER : FLAME); if (!t) p.set((view === 'back' ? 91 - x : x) + 1, y, EMBER) }
  } },

  /** A tall pilgrim of polished steel under a wide metal hat, in a torn red cloak, with a wooden staff as long as the road and bits of colored glass from everywhere set in its chest. */
  golosTirelessPilgrim: { w: 56, h: 76, body: 46, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = side ? 27 : back ? 30 : 26, e = back ? -1 : 1, s = legs(step), d = sink(step), w = [0, 1.5, 0, -1.5][step % 4], foot = 73, X = (u: number) => cx + e * u
    const steel = hex('#a9b1bd'), shade = hex('#686f80'), dark = hex('#3e414f'), shine = hex('#eaf0f6'), red = hex('#bd2420'), blood = hex('#7e1420'), scarlet = hex('#e2483a'), wood = hex('#8a4630'), joint = hex('#d8622c'), hatc = hex('#6f6a66')
    const plate = (x: number, wide: number): Fill => u => (u < x + wide * 0.3 ? shine : u < x + wide * 0.65 ? steel : shade)
    const cloak: Fill = (x, y) => { const k = (x * e + Math.sin(y * 0.16) * 2.4 + 200) % 7; return k < 2 ? blood : k > 5.8 ? scarlet : red }
    const disc = (q: Pixels, x: number, y: number, r = 2.2) => { q.ellipse(x, y, r, r, joint); q.ellipse(x, y, r * 0.45, r * 0.45, dark) }
    const staff = (q: Pixels, x: number, lift: number) => { limb(q, [[x + 1, 5 + lift], [x, 20 + lift], [x + 1, 40 + lift], [x, foot + lift]], 2.6, (a, b) => ((a + Math.floor(b / 5)) % 4 === 0 ? lit(wood, 0.7) : wood)); q.rect(x, 4 + lift, 2, 2, lit(wood, 1.3)); q.rect(x - 1, 12 + lift, 3, 1, lit(wood, 0.6)) }
    const fist = (q: Pixels, x: number, y: number) => { q.ellipse(x, y, 2.8, 2.8, steel); for (const v of [-2, 0, 2]) q.rect(x - 2, y + v - 0.5, 4, 1, v ? shade : shine) }
    const leg = (q: Pixels, a: Pt, b: Pt, c: Pt, f: number, k = 0) => {
      const g: Fill = (x, y) => { const t = y < b[1] ? (y - a[1]) / (b[1] - a[1]) : (y - b[1]) / (c[1] - b[1]), m = y < b[1] ? a[0] + (b[0] - a[0]) * t : b[0] + (c[0] - b[0]) * t; return lit(x < m - 0.8 ? shine : x < m + 1.2 ? steel : shade, f) }
      limb(q, [a, b], 6.2, g, 5); limb(q, [b, c], 5.4, g, 4); disc(q, b[0], b[1]); q.poly([[c[0] - 3, c[1] + 4], [c[0] - 2, c[1]], [c[0] + 2, c[1]], [c[0] + 3 + k, c[1] + 4]], lit(steel, f)); q.rect(c[0] - 2, c[1] + 1, 4, 1, dark)
    }
    const hat = (q: Pixels, x: number, y: number) => {
      q.ellipse(x, y + 2, 14, 2.8, dark); q.poly([[x - 14, y + 2], [x - 11, y - 1], [x - 6, y - 5], [x - 2, y - 7], [x + 2, y - 7], [x + 6, y - 5], [x + 11, y - 1], [x + 14, y + 2], [x + 8, y + 3], [x - 8, y + 3]], (a, b) => { const t = (a + 0.5 - x) / Math.max(3, b - y + 9); return t < -0.75 ? lit(hatc, 1.3) : t < -0.25 ? hex('#a39c94') : t < 0.5 ? hatc : lit(hatc, 0.7) })
      for (const u of [-9, -3, 4, 9]) q.line(x + u * 0.25, y - 6, x + u, y + 2, lit(hatc, 0.62)); q.rect(x - 1, y - 8, 3, 1, shine)
    }
    if (side) {
      const hx = cx + 3, hy = 17 + d, sx = cx + 18
      const c: Pt[] = [[cx - 1, 25 + d], [cx - 8, 30 + d], [cx - 12, 46], [cx - 19 - w, 60 + w], [cx - 14 - w, 59], [cx - 12 - w, 64], [cx - 9, 59], [cx - 7, 62 - w], [cx - 4, 55], [cx - 3, 42], [cx + 1, 30 + d]]
      before(p, q => staff(q, sx, -d))
      before(p, q => leg(q, [cx, 47 + d], [cx + 2 - s * 4, 57 + d], [cx - 1 - s * 7, 68 - (s < 0 ? 2 : 0)], 0.72, 3))
      before(p, q => leg(q, [cx + 1, 47 + d], [cx + 3 + s * 4, 57 + d], [cx + s * 7, 68 - (s > 0 ? 2 : 0)], 1, 3))
      before(p, q => { q.poly([[cx - 4, 27 + d], [cx + 5, 27 + d], [cx + 7, 32 + d], [cx + 4, 41 + d], [cx + 4, 48 + d], [cx - 3, 48 + d]], plate(cx - 4, 11)); q.rect(cx - 2, 42 + d, 6, 5, joint) }); disc(p, cx + 4, 33 + d, 2); p.rect(cx + 1, 38 + d, 3, 3, hex('#3fa85e')); p.rect(cx - 1, 36 + d, 2, 3, hex('#3f78d8')); disc(p, cx + 1, 45 + d, 1.6)
      before(p, q => q.poly(c, cloak))
      before(p, q => { limb(q, [[cx + 1, 30 + d], [cx + 7, 36 + d], [sx - 1, 32 + d]], 4.8, (_, y) => (y < 32 + d ? shine : steel), 3.8); disc(q, cx + 7, 36 + d, 1.8); fist(q, sx + 0.5, 32 + d) })
      before(p, q => { q.ellipse(cx + 1, 29 + d, 4.6, 3.8, steel); q.line(cx - 2, 27 + d, cx + 2, 26 + d, shine) })
      before(p, q => { q.poly([[hx - 4, hy], [hx + 4, hy], [hx + 5, hy + 4], [hx + 3, hy + 8], [hx - 3, hy + 8]], plate(hx - 4, 9)); q.rect(hx, hy + 1, 5, 2, INK); q.rect(hx + 3, hy + 2, 1, 1, hex('#ffb45a')); q.rect(hx + 1, hy + 5, 3, 1, dark) })
      before(p, q => q.poly([[cx - 4, 25 + d], [cx + 5, 24 + d], [cx + 6, 28 + d], [cx, 29 + d], [cx - 5, 29 + d]], cloak)); before(p, q => hat(q, hx, hy - 5))
      return
    }
    const hx = X(-1), hy = 17 + d
    const fall = (q: Pixels) => q.poly([[X(-7), 25 + d], [X(7), 25 + d], [X(13), 33 + d], [X(15 + w * 0.6), 50], [X(12 + w), 57], [X(9), 52], [X(3), 60], [X(-2), 57], [X(-6), 65 + w], [X(-9), 61], [X(-12), 66 - w], [X(-15), 58], [X(-20 - w), 55], [X(-15), 41], [X(-11), 30 + d]], cloak)
    if (!back) before(p, fall)
    for (const k of [1, -1]) before(p, q => { const up = s * k > 0 ? 2 : 0; leg(q, [cx + k * 3.4, 47 + d], [cx + k * 4, 57 + d - up], [cx + k * 4, 69 - up], k * e > 0 ? 0.88 : 1) })
    const torso = (q: Pixels) => q.poly([[cx - 8, 27 + d], [cx + 8, 27 + d], [cx + 8, 33 + d], [cx + 5, 41 + d], [cx + 6, 49 + d], [cx - 6, 49 + d], [cx - 5, 41 + d], [cx - 8, 33 + d]], plate(cx - 8, 16))
    const far = (q: Pixels) => { limb(q, [[X(-9), 31 + d], [X(-11), 40 + d], [X(-10), 48 + d - s]], 4.8, (x, _) => (x < X(-10.5) ? shine : shade), 3.6); disc(q, X(-11), 40 + d, 1.8); fist(q, X(-10), 50 + d - s) }
    const near = (q: Pixels) => { limb(q, [[X(9), 30 + d], [X(15), 35 + d], [X(18), 26 + s * 0.5]], 4.8, (x, y) => ((x + y) % 7 < 3 ? shine : steel), 3.8); disc(q, X(15), 35 + d, 1.8) }
    before(p, torso)
    if (!back) {
      // Pipes, lenses and keepsakes.
      p.rect(cx - 5, 42 + d, 11, 2, dark); for (let i = 0; i < 4; i++) p.line(cx + 2, 34 + i * 2 + d, cx + 6, 33 + i * 2 + d, joint); disc(p, cx - 1, 34 + d, 3); p.rect(cx - 6, 36 + d, 3, 3, hex('#3f78d8')); p.rect(cx - 2, 39 + d, 3, 4, hex('#3fa85e')); p.rect(cx + 1, 40 + d, 2, 3, scarlet); p.poly([[cx - 2, 44 + d], [cx + 6, 44 + d], [cx + 5, 51 + d], [cx + 1, 53 + d], [cx - 2, 50 + d]], joint); p.line(cx + 1, 45 + d, cx + 1, 51 + d, hex('#8c3a1c'))
      before(p, far)
      before(p, q => q.poly([[X(-10), 27 + d], [X(-3), 25 + d], [X(6), 25 + d], [X(-4), 31 + d], [X(-8), 40 + d], [X(-11), 56], [X(-16 - w), 55], [X(-13), 38 + d]], cloak))
      before(p, near); before(p, q => staff(q, X(18), d ? -1 : 0)); before(p, q => fist(q, X(18.5), 26 + s * 0.5)); before(p, q => { orb(q, cx + 9, 29 + d, 4.6, 3.8, steel); q.line(cx + 6, 27 + d, cx + 10, 26 + d, shine) })
      before(p, q => { q.poly([[hx - 5, hy], [hx + 5, hy], [hx + 5, hy + 5], [hx + 2, hy + 9], [hx - 2, hy + 9], [hx - 5, hy + 5]], plate(hx - 5, 10)); q.rect(hx - 4, hy + 1, 8, 3, INK); q.rect(hx - 3, hy + 2, 2, 1, hex('#ffb45a')); q.rect(hx + 1, hy + 2, 2, 1, hex('#ffb45a')); q.rect(hx - 1, hy + 4, 2, 2, shade); q.rect(hx - 2, hy + 7, 4, 1, dark) })
    } else {
      before(p, far); before(p, near); before(p, q => staff(q, X(18), d ? -1 : 0)); before(p, q => fist(q, X(18.5), 26 + s * 0.5)); before(p, fall); before(p, q => orb(q, X(10), 29 + d, 4, 3.4, steel))
      before(p, q => q.poly([[hx - 5, hy], [hx + 5, hy], [hx + 4, hy + 8], [hx - 4, hy + 8]], plate(hx - 5, 10))); before(p, q => q.poly([[cx - 8, 26 + d], [cx - 4, 23 + d], [cx + 4, 23 + d], [cx + 8, 26 + d], [cx, 30 + d]], cloak))
    }
    before(p, q => hat(q, hx, hy - 5))
  } },
} satisfies Record<string, Beast>
