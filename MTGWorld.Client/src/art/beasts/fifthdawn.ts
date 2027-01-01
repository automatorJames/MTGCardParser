import { type Fill, hex, lit, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, GOLD, INK, legs, orb, sink, slab, STEEL, WHITE } from './tools.ts'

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

export const FIFTHDAWN = {
  /** A lion on two legs, all gold and scaled steel, in a spiked silver helm, his mane in dark locks that fly behind him: one claw raised to make his point, a double-crescent axe in the other. */
  rakshaGoldenCub: { w: 76, h: 64, body: 41, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = side ? 42 : back ? 41 : 35, e = back ? -1 : 1, foot = 62, s = legs(step), d = sink(step), w = [0, 1.6, 0, -1.6][step % 4], X = (u: number) => cx + e * u
    const fur = hex('#dd9a3c'), pale = hex('#f6d38c'), steel = hex('#a3abba'), dark = hex('#646b80'), shine = hex('#e6ecf5'), gold = hex('#e0a032'), red = hex('#a8242e'), glove = hex('#7a4128'), lock = hex('#4a3431'), tan = hex('#80604c')
    const scale: Fill = (x, y) => ((y + (x % 4 < 2 ? 0 : 1)) % 4 === 0 ? dark : (x + y) % 7 < 2 ? shine : steel), dim: Fill = (x, y) => ((y + (x % 4 < 2 ? 0 : 1)) % 4 === 0 ? lit(dark, 0.8) : dark)
    const lockAt = (q: Pixels, from: Pt, to: Pt, bend: number, i: number) => { const c = curve([from, [(from[0] + to[0]) / 2, (from[1] + to[1]) / 2 + bend], [to[0], to[1] + Math.sin(i * 1.9 + step * 1.57) * 1.6]], 8); limb(q, c, 2.8, i % 2 ? tan : lock, 1.4) }
    const claw = (q: Pixels, [x, y]: Pt, k: number) => { q.ellipse(x, y, 3.2, 3, glove); for (const [u, v] of [[-3, -4], [0, -5.5], [3, -4]]) { limb(q, [[x + u * 0.5, y - 1], [x + u, y + v * 0.7]], 2, glove, 1.6); q.line(x + u - 0.5, y + v * 0.8 - 1, x + u + k * 1.4 - 0.5, y + v - 2, shine) } }
    const foot1 = (q: Pixels, x: number, y: number, f: Fill, k = 0) => { q.poly([[x - 4 + k, y], [x - 3 + k, y - 4], [x + 3 + k, y - 4], [x + 4 + k * 2, y]], f); for (const u of [-3, 0, 3]) q.rect(x + u + k * 1.4, y - 1, 1, 1, shine) }
    // Two crescents back to back on a shaft, the edges outward.
    const axe = (q: Pixels, [x0, y0]: Pt, [x1, y1]: Pt) => {
      const n = Math.hypot(x1 - x0, y1 - y0), a = (x1 - x0) / n, b = (y1 - y0) / n, P = (u: number, v: number): Pt => [x1 + a * u - b * v, y1 + b * u + a * v]
      bar(q, [x0, y0], P(3, 0), 2.4, (x, y) => ((x + y * 2) % 6 < 2 ? hex('#54586a') : hex('#8b90a2')))
      for (const k of [-1, 1]) { q.poly([P(-2, 0), P(-3, 5 * k), P(-9, 9 * k), P(0, 11 * k), P(8, 9 * k), P(13, 3 * k), P(5, 5 * k), P(3, 0)], k < 0 ? shine : STEEL); q.poly([P(-2, 0), P(-2, 5 * k), P(0, 8 * k), P(4, 4 * k), P(2, 0)], steel) }
      q.ellipse(x1, y1, 2, 2, gold)
    }
    if (side) {
      const hx = cx + 7, hy = 19 + d
      before(p, q => { const h: Pt = [cx - 13, 41 + d + s]; axe(q, [cx - 2, 44 + d + s], [cx - 25, 37 + d + s]); limb(q, [[cx - 4, 32 + d], [cx - 12, 36 + d], h], 5, dim, 4); q.ellipse(h[0], h[1], 2.8, 2.6, glove) })
      for (let i = 0; i < 9; i++) lockAt(p, [hx - 3 + (i % 3), hy - 5 + i], [hx - 27 + Math.abs(i - 3) * 1.8, hy - 9 + i * 3.1], -3 + i * 0.3, i)
      // The near leg and the far one, well bent: he is always about to leap.
      const leg = (q: Pixels, k: number, f: Fill) => { const x = cx + k * 6, up = k > 0 && step % 2 ? 1 : 0; limb(q, [[cx - 1, 44 + d], [x + 4, 50 + d], [x - 1, 59 - up]], 7.4, f, 4.6); foot1(q, x, foot - up, f, 2) }
      leg(p, s === 0 ? -0.5 : -s, dim); before(p, q => leg(q, s === 0 ? 0.5 : s, scale))
      before(p, q => { q.poly([[cx - 6, 28 + d], [cx + 6, 28 + d], [cx + 8, 35 + d], [cx + 4, 45 + d], [cx - 5, 45 + d]], slab(steel, cx - 6, 14)); q.poly([[cx + 1, 29 + d], [cx + 7, 29 + d], [cx + 8, 35 + d], [cx + 3, 37 + d]], fur) })
      for (let i = 0; i < 2; i++) p.rect(cx - 2, 38 + i * 3 + d, 7 - i, 1, dark)
      before(p, q => { q.poly([[cx - 6, 43 + d], [cx + 5, 42 + d], [cx + 5, 46 + d], [cx - 5, 46 + d], [cx - 17, 52 + w + d], [cx - 13, 47 + w * 0.5 + d]], red); q.poly([[cx + 1, 46 + d], [cx + 6, 45 + d], [cx + 8 + s, 55], [cx + 3 + s, 53]], red) }); p.rect(cx + 2, 43 + d, 3, 3, gold)
      before(p, q => { limb(q, [[cx - 1, 32 + d], [cx + 4, 41 + d], [cx + 14, 38 + d - s]], 5.4, scale, 4.4); limb(q, [[cx + 11, 39 + d - s], [cx + 16, 34 + d - s]], 4.6, glove); claw(q, [cx + 16, 32 + d - s], 1) })
      before(p, q => { orb(q, cx - 1, 31 + d, 6, 4.4, gold); q.line(cx - 6, 33 + d, cx + 3, 34 + d, shine) })
      const roar = d
      before(p, q => {
        q.poly([[hx - 6, hy + 6], [hx - 6, hy - 4], [hx, hy - 7], [hx + 5, hy - 3], [hx + 11, hy - 1], [hx + 11, hy + 3], [hx + 4, hy + 4], [hx + 2, hy + 9]], ball(fur, hx + 1, hy + 1, 9, 9)); q.poly([[hx + 1, hy + 4], [hx + 4, hy + 4], [hx + 9, hy + 7 + roar], [hx + 8, hy + 9 + roar], [hx + 1, hy + 9]], fur)
        q.poly([[hx + 4, hy + 2], [hx + 11, hy + 2], [hx + 9, hy + 7 + roar], [hx + 5, hy + 6]], hex('#7c1f2c')); q.rect(hx + 5, hy + 1, 6, 1, pale); q.rect(hx + 9, hy - 2, 3, 2, INK); q.rect(hx + 9, hy + 2, 1, 3, WHITE); q.rect(hx + 8, hy + 5 + roar, 1, 2, WHITE); q.poly([[hx - 2, hy + 7], [hx + 8, hy + 9 + roar], [hx + 3, hy + 14 + roar], [hx, hy + 12]], lock)
      })
      before(p, q => { q.poly([[hx - 5, hy - 2], [hx - 9, hy - 14], [hx - 2, hy - 7], [hx - 1, hy - 14], [hx + 3, hy - 7], [hx + 8, hy - 11], [hx + 8, hy - 3], [hx + 3, hy], [hx - 2, hy + 3]], steel); q.line(hx - 8, hy - 12, hx - 4, hy - 5, shine); q.line(hx - 1, hy - 12, hx, hy - 6, shine); q.rect(hx + 1, hy - 5, 5, 1, gold) })
      p.rect(hx + 3, hy - 2, 3, 2, INK); p.rect(hx + 5, hy - 2, 1, 1, hex('#ffe27a'))
      return
    }
    const hx = cx, hy = 19 + d
    const mane = (q: Pixels) => { orb(q, hx, hy + 2, 10, 10, lock); for (let i = 0; i < 6; i++) lockAt(q, [hx + 4, hy - 5 + i * 2.4], [hx + 17 - i, hy - 3 + i * 4], -3, i); for (let i = 0; i < 5; i++) lockAt(q, [hx - 5, hy - 4 + i * 2.6], [hx - 13 + i * 1.3, hy + 2 + i * 3.6], -2, i) }
    const arms = (q: Pixels) => {
      limb(q, [[X(9), 32 + d], [X(15), 38 + d + s], [X(20), 40 + d + s]], 5.4, scale, 4.4); limb(q, [[X(18), 40 + d + s], [X(21), 40 + d + s]], 5, glove)
    }
    const point = (q: Pixels) => { limb(q, [[X(-9), 32 + d], [X(-15), 39 + d - s], [X(-18), 33 + d - s]], 5.4, scale, 4.6); limb(q, [[X(-17.5), 34 + d - s], [X(-18), 29 + d - s]], 4.8, glove); claw(q, [X(-18), 27 + d - s], e) }
    const weapon = (q: Pixels) => axe(q, [X(19), 58 + s], [X(25), 20 + d + s])
    before(p, weapon); before(p, arms); if (back) before(p, point)
    for (const k of [-1, 1]) { const up = s * k > 0 ? 2 : 0; before(p, q => { limb(q, [[cx + k * 4, 45 + d], [cx + k * 8, 51 + d - up], [cx + k * 7.5, 58 - up]], 7.2, scale, 5); foot1(q, cx + k * 8, foot - up, steel) }) }
    before(p, q => { q.poly([[cx - 10, 29 + d], [cx + 10, 29 + d], [cx + 8, 37 + d], [cx + 6, 46 + d], [cx - 6, 46 + d], [cx - 8, 37 + d]], slab(steel, cx - 10, 20)); if (!back) { q.poly([[cx - 6, 29 + d], [cx + 6, 29 + d], [cx + 7, 35 + d], [cx, 38 + d], [cx - 7, 35 + d]], fur); q.rect(cx - 1, 31 + d, 1, 6, lit(fur, 0.7)) } })
    if (back) p.rect(cx - 1, 36 + d, 1, 7, dark); else { for (let i = 0; i < 2; i++) p.rect(cx - 4, 39 + i * 2 + d, 8, 1, dark); p.rect(cx - 1, 38 + d, 1, 5, dark) }
    before(p, q => { q.rect(cx - 7, 43 + d, 14, 3, red); q.poly([[cx - 5, 46 + d], [cx + 5, 46 + d], [cx + 5 + w, 55], [cx + w, 58], [cx - 5 + w, 55]], slab(red, cx - 5, 10)); q.poly([[X(6), 44 + d], [X(14), 50 + w + d], [X(10), 52 + w + d], [X(5), 47 + d]], red) })
    if (!back) { p.poly([[cx - 3, 46 + d], [cx + 3, 46 + d], [cx + 2, 51 + d], [cx, 54 + d], [cx - 2, 51 + d]], shine); p.ellipse(cx, 44.5 + d, 2, 2, gold) }
    if (!back) before(p, point)
    for (const k of [-1, 1]) before(p, q => { orb(q, cx + k * 10, 31 + d, 5, 4, gold); q.line(cx + k * 13, 33 + d, cx + k * 8, 34 + d, shine) })
    if (!back) before(p, mane)
    const helm = (q: Pixels) => { q.poly([[hx - 8, hy + 3], [hx - 8, hy - 3], [hx - 13, hy - 12], [hx - 5, hy - 7], [hx - 2, hy - 8], [hx, hy - 15], [hx + 2, hy - 8], [hx + 5, hy - 7], [hx + 13, hy - 12], [hx + 8, hy - 3], [hx + 8, hy + 3], [hx + 5, hy], [hx + 2, hy - 1], [hx, hy + 3], [hx - 2, hy - 1], [hx - 5, hy]], (x, y) => (x < hx - 3 || (x === hx - 1 && y < hy - 5) ? shine : x > hx + 3 ? dark : steel)); q.poly([[hx - 2, hy - 5], [hx, hy - 8], [hx + 2, hy - 5], [hx, hy - 2]], gold) }
    if (back) { before(p, q => { orb(q, hx, hy, 7, 7, lock); helm(q) }); before(p, q => { for (let i = 0; i < 10; i++) lockAt(q, [hx + (i - 4.5) * 1.4 * e, hy + Math.abs(i - 4.5) * 0.3], [X(-11 + i * 3.1), hy + 18 - i * (i > 5 ? 1.5 : 0.8)], i < 4 ? 1 : -3, i) }); return }
    before(p, q => {
      orb(q, hx, hy + 2, 7.4, 7.6, fur); q.ellipse(hx - 2.4, hy + 5, 3, 2.4, pale); q.ellipse(hx + 2.4, hy + 5, 3, 2.4, pale); q.poly([[hx - 5, hy + 9], [hx + 5, hy + 9], [hx + 2, hy + 14 + d], [hx, hy + 16 + d], [hx - 2, hy + 14 + d]], lock)
      q.rect(hx - 3, hy + 6, 6, 3 + d, hex('#7c1f2c')); q.rect(hx - 3, hy + 6, 1, 2, WHITE); q.rect(hx + 2, hy + 6, 1, 2, WHITE); q.rect(hx - 1, hy + 8 + d, 2, 1, hex('#e07a78')); q.rect(hx - 1, hy + 3, 3, 2, INK)
    })
    before(p, helm)
    for (const k of [-1, 1]) { const x = k < 0 ? hx - 5 : hx + 2; p.rect(x, hy + 1, 3, 2, hex('#ffe27a')); p.rect(x + (k < 0 ? 2 : 0), hy + 1, 1, 2, INK) }
  } },

  /** Bent over his work even when he walks: a violet hood like a beetle's back, lenses all about his eyes, and a jointed arm of blue steel over his shoulder that mends the glowing bug in his hands. */
  trinketMage: { w: 58, h: 62, body: 42, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = side ? 25 : back ? 32 : 26, e = back ? -1 : 1, foot = 60, s = legs(step), d = sink(step), X = (u: number) => cx + e * u
    const robe = hex('#585a8c'), deep = hex('#3b3964'), plum = hex('#6a4680'), pink = hex('#b692bd'), skin = hex('#d3ab86'), teal = hex('#62aebe'), sea = hex('#33697e'), ice = hex('#c6eef0'), lens = hex('#5a4fe0'), rust = hex('#b04a34')
    const fold: Fill = (x, y) => { const k = (x * 1.2 + Math.sin(y * 0.2) * 3 + 90) % 8; return k < 1.8 ? deep : k > 6.6 ? lit(robe, 1.25) : robe }
    const eye = (q: Pixels, x: number, y: number, r = 2.2) => { q.ellipse(x, y, r + 1.1, r + 1.1, hex('#7a4f1c')); q.ellipse(x - 0.4, y - 0.4, r + 0.5, r + 0.5, hex('#c98f2e')); q.ellipse(x, y, r, r, lens); q.rect(x - 1, y - 1, 1, 1, hex('#cfd4ff')) }
    const tap = step % 2 ? 2 : 0
    // The arm: two joints, a disc with a light in it, and a little hammer that taps.
    const arm = (q: Pixels, at: Pt[], end: Pt) => {
      limb(q, at, 3.4, teal, 2.6); at.forEach(([x, y]) => { q.ellipse(x, y, 2.5, 2.5, sea); q.set(x - 0.5, y - 0.5, ice) })
      q.ellipse(end[0], end[1], 6, 2.8, sea); q.ellipse(end[0], end[1] - 0.6, 5.4, 2.1, teal); q.rect(end[0] - 3, end[1] - 1, 2, 1, hex('#fff0a0')); q.rect(end[0] + 1, end[1] - 1, 2, 1, hex('#fff0a0')); q.rect(end[0] - 1, end[1] + 2, 1, 2 + tap, ice); q.rect(end[0] - 2, end[1] + 4 + tap, 3, 2, teal)
    }
    const bug = (q: Pixels, x: number, y: number, look: number) => {
      for (const k of [-1, 1]) for (const [u, v] of [[5, -3], [6, 1], [4, 4]]) { const t = (step + u + (k > 0 ? 1 : 0)) % 2; q.line(x + k * 3 - 0.5, y, x + k * (u + 1) - 0.5, y + v - t, hex('#d98a3a')) }
      q.ellipse(x, y, 5.4, 3.6, ball(rust, x, y, 5.4, 3.6)); q.ellipse(x, y - 0.6, 3, 2, hex('#ffb13c')); q.ellipse(x, y - 1, 1.8, 1.2, hex('#fff6b8')); q.ellipse(x + look * 5, y, 2.2, 2, hex('#d98a3a')); q.set(x + look * 5.6, y - 1, ice)
    }
    const hem = (q: Pixels, wide: number) => { q.poly([[cx - 7, 33 + d], [cx + 7, 33 + d], [cx + wide + s, foot - 5], [cx + wide - 2 + s, foot - 2], [cx - wide + 2 + s, foot - 2], [cx - wide + s, foot - 5]], fold); q.rect(cx - wide + 2 + s, foot - 3, wide * 2 - 4, 1, plum) }
    const boots = () => { for (const k of [-1, 1]) p.rect(side ? cx + k * (s * 5 || 1) - 2 : cx + k * 5 - 3, foot - 4 - (s * k > 0 ? 2 : 0), side ? 7 : 6, 5, hex('#4a3046')) }
    const shoulder = (q: Pixels, x: number, y: number, r: number) => { orb(q, x, y, r, 4, plum); q.ellipse(x - 0.6, y - 1, r - 2, 1.8, pink); q.ellipse(x, y + 3.5, 1.2, 1.2, GOLD) }
    if (side) {
      const hx = cx + 6, hy = 19 + d
      boots(); hem(p, 11); before(p, q => { q.poly([[cx - 8, 36 + d], [cx - 6, 26 + d], [cx + 3, 24 + d], [cx + 9, 29 + d], [cx + 8, 42 + d], [cx - 8, 42 + d]], fold) }); p.rect(cx - 7, 41 + d, 15, 2, plum); p.rect(cx + 2, 41 + d, 2, 3, GOLD)
      before(p, q => { q.poly([[hx - 9, hy + 9], [hx - 10, hy], [hx - 8, hy - 8], [hx - 2, hy - 13], [hx + 5, hy - 11], [hx + 8, hy - 5], [hx + 6, hy + 8], [hx, hy + 11]], ball(plum, hx - 1, hy - 1, 10, 12)) })
      p.line(hx - 7, hy - 7, hx + 1, hy - 11, pink, 2); for (let i = 0; i < 4; i++) p.line(hx - 8 + i * 3, hy - 4 - i * 1.6, hx - 6 + i * 3, hy - 1 - i * 1.6, deep)
      before(p, q => { q.poly([[hx + 1, hy - 4], [hx + 7, hy - 5], [hx + 8, hy], [hx + 11, hy + 3], [hx + 8, hy + 4], [hx + 8, hy + 7], [hx + 3, hy + 8], [hx + 1, hy + 4]], skin) }); p.rect(hx + 6, hy + 5, 3, 1, hex('#8a4f48')); eye(p, hx + 7, hy - 1); eye(p, hx + 3, hy - 4, 1.6); eye(p, hx + 2, hy + 1.5, 1.6)
      before(p, q => arm(q, [[cx - 4, 28 + d], [cx - 8, 12 + d], [cx + 10, 5 + d]], [cx + 21, 24 + d])); before(p, q => { limb(q, [[cx + 10, 5 + d], [cx + 23, 10 + d], [cx + 21, 21 + d]], 2.8, teal); q.ellipse(cx + 23, 10 + d, 2.4, 2.4, sea); q.ellipse(cx + 10, 5 + d, 2.5, 2.5, sea); q.set(cx + 9, 4 + d, ice) })
      before(p, q => { limb(q, [[cx, 30 + d], [cx + 5, 40 + d], [cx + 13, 41 + d]], 6, fold, 7); q.rect(cx + 14, 38 + d, 2, 6, GOLD); q.ellipse(cx + 18, 42 + d, 3, 2, skin) }); before(p, q => bug(q, cx + 21, 38 + d, 1)); before(p, q => shoulder(q, cx - 1, 28 + d, 6))
      return
    }
    const hx = cx + (back ? 0 : 1), hy = 19 + d
    boots(); hem(p, 12)
    if (back) { before(p, q => arm(q, [[X(8), 28 + d], [X(18), 18 + d], [X(20), 30 + d]], [X(18), 37 + d])) }
    before(p, q => q.poly([[cx - 10, 27 + d], [cx + 10, 27 + d], [cx + 9, 42 + d], [cx - 9, 42 + d]], fold)); p.rect(cx - 9, 41 + d, 18, 2, plum); p.rect(cx - 1, 41 + d, 2, 3, GOLD)
    if (back) for (const k of [-1, 1]) before(p, q => limb(q, [[cx + k * 10, 31 + d], [cx + k * 13, 38 + d], [cx + k * 9, 42 + d]], 6, fold, 6))
    else {
      for (const k of [-1, 1]) before(p, q => { limb(q, [[cx + k * 10, 31 + d], [cx + k * 14, 40 + d], [cx + k * 8, 45 + d]], 6, fold, 7); q.ellipse(cx + k * 6, 46 + d, 2.8, 2.2, skin); q.line(cx + k * 9, 42 + d, cx + k * 9, 48 + d, GOLD) })
      before(p, q => bug(q, cx, 43 + d, step % 4 < 2 ? 1 : -1))
    }
    for (const k of [-1, 1]) before(p, q => shoulder(q, cx + k * 10, 28.5 + d, 5))
    // The hood, ridged like a wing case, with two knobs.
    before(p, q => { q.poly([[hx - 9, hy + 9], [hx - 10, hy - 1], [hx - 8, hy - 8], [hx - 4, hy - 12], [hx + 4, hy - 12], [hx + 8, hy - 8], [hx + 10, hy - 1], [hx + 9, hy + 9], [hx + 4, hy + 12], [hx - 4, hy + 12]], ball(plum, hx, hy, 10, 12)) })
    for (const k of [-1, 1]) { p.ellipse(hx + k * 5, hy - 7, 2.4, 3, pink); p.ellipse(hx + k * 5, hy - 6, 1.4, 2, plum) } p.rect(hx - 1, hy - 13, 2, back ? 23 : 7, pink); p.rect(hx + 1, hy - 12, 1, back ? 21 : 5, deep)
    if (back) { for (let i = 0; i < 4; i++) { p.line(hx - 2, hy - 4 + i * 4, hx - 8, hy - 1 + i * 3, deep); p.line(hx + 2, hy - 4 + i * 4, hx + 8, hy - 1 + i * 3, deep) } return }
    before(p, q => { q.ellipse(hx, hy + 2.5, 6, 7.4, skin); q.rect(hx - 1, hy + 3, 2, 3, lit(skin, 0.76)); q.rect(hx - 2, hy + 7, 5, 1, hex('#8a4f48')); q.set(hx + 3, hy + 6, hex('#8a4f48')); q.rect(hx - 3, hy - 3, 6, 1, lit(skin, 0.76)) })
    for (const k of [-1, 1]) { eye(p, hx + k * 7.4, hy - 3.5, 1.4); eye(p, hx + k * 7.8, hy + 4.5, 1.4); eye(p, hx + k * 3.5, hy + 0.5, 2.4) }
    before(p, q => arm(q, [[X(9), 29 + d], [X(21), 21 + d], [X(18), 32 + d]], [X(9), 32.5 + d]))
  }, spark(p, view, step) {
    if (view === 'back') return
    const x = view === 'side' ? 46 : 26, y = (view === 'side' ? 37 : 42) + sink(step), f = hex('#ffe88a')
    for (const [u, v] of step % 2 ? [[-8, -4], [7, -6], [0, -8]] : [[-6, -7], [8, -3], [3, -9]]) p.set(x + u, y + v, f)
  } },

  /** A brooding thing from the black swamp: a brass skull-helm for a head, riveted brass arms, fingers as long as scythes, wings like torn night, and a whip of a tail curled about it all. */
  mephidrossVampire: { w: 94, h: 70, body: 43, flies: true, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = side ? 52 : 47, e = back ? 1 : -1, s = legs(step), d = sink(step), up = [0, 4, 0, -4][step % 4], w = [0, 1.5, 0, -1.5][step % 4]
    const brass = hex('#cf9f36'), dim = hex('#85581f'), glow = hex('#f7dc7c'), night = hex('#37313d'), deep = hex('#221e2a'), rib = hex('#6d6350'), fur = hex('#1c1822'), bone = hex('#b7ad88'), cloth = hex('#4a3236')
    const wing = (q: Pixels, x: number, y: number, k: number, size: number, f: RGB) => {
      const P = (u: number, v: number): Pt => [x + k * u * size, y + v * size], wrist = P(15, -15 - up), ends = [P(38, -12 - up * 1.2), P(36, 10 - up * 0.7), P(25, 23 - up * 0.3), P(12, 28)]
      const rim: Pt[] = [[x, y], wrist]; ends.forEach((a, i) => { rim.push(a); const n = ends[i + 1]; if (n) rim.push([(a[0] + n[0]) * 0.39 + wrist[0] * 0.22, (a[1] + n[1]) * 0.39 + wrist[1] * 0.22]) })
      q.poly(rim, (a, b) => ((a * k * 0.8 + b * 1.1 + 200) % 11 < 4 ? lit(f, 0.72) : f)); for (const a of ends) { limb(q, curve([wrist, [(wrist[0] + a[0]) / 2 + k * 2, (wrist[1] + a[1]) / 2 - 2], a], 5), 1.8, rib, 1) } limb(q, [[x, y], wrist], 3.4, rib, 2.6); limb(q, [wrist, [wrist[0] + k, wrist[1] - 4]], 2, bone, 1)
    }
    const whip = (q: Pixels, at: Pt[]) => { const c = curve(at, 8); limb(q, c, 4.2, deep, 1.6); c.forEach(([x, y], i) => { const r = 1.9 - (i / c.length) * 1.1; q.ellipse(x - 0.3, y - 0.3, r, r, i % 3 ? hex('#63573f') : hex('#a08a54')) }) }
    const scythe = (q: Pixels, from: Pt, to: Pt, bend: number) => limb(q, curve([from, [(from[0] + to[0]) / 2 + bend, (from[1] + to[1]) / 2 - Math.abs(bend) * 0.4], to], 6), 2.6, bone, 1)
    const arm = (q: Pixels, at: Pt[], f: RGB) => { limb(q, at, 6, f, 4.4); at.forEach((a, i) => { if (i) q.line(at[i - 1][0] - 1, at[i - 1][1] - 2, a[0] - 1, a[1] - 2, lit(f, 1.35)) }); q.ellipse(at[1][0], at[1][1], 2.6, 2.6, dim); q.set(at[1][0] - 0.5, at[1][1] - 0.5, glow) }
    const plate = (q: Pixels, x: number, y: number) => { orb(q, x, y, 5.4, 6, brass); for (const [u, v] of [[-2, -2], [2, 0], [-1, 3]]) q.set(x + u, y + v, deep) }
    const ruff = (q: Pixels, x: number, y: number, r: number) => { q.ellipse(x, y, r, 4, fur); for (let i = 0; i < 9; i++) { const a = Math.PI + (i / 8) * Math.PI; q.line(x + Math.cos(a) * r * 0.8, y + Math.sin(a) * 2, x + Math.cos(a) * (r + 2.5), y + Math.sin(a) * 6 - (i + step) % 2, i % 2 ? fur : hex('#453d4b'), 2) } }
    const bat = (x: number, y: number, k: number) => { const f = (step + k) % 2 ? -2 : 1; p.rect(x - 1, y, 3, 2, night); p.line(x - 2, y, x - 5, y + f, night, 1); p.line(x + 2, y, x + 5, y + f, night, 1); p.set(x - 6, y + f + 1, night); p.set(x + 6, y + f + 1, night) }
    const hang = (q: Pixels, x: number, k: number) => { q.poly([[x - 7, 30 + d], [x + 7, 30 + d], [x + 6, 48], [x + 8 + w, 62], [x + 3, 57], [x + w, 65], [x - 4, 57], [x - 8 + w, 61], [x - 6, 46]], (a, b) => ((a * 1.4 + Math.sin(b * 0.2) * 3 + 90) % 6 < 2 ? deep : k ? night : cloth)) }
    if (side) {
      const hx = cx + 8, hy = 19 + d
      bat(75 + s, 11 + d * 2, 1); bat(85 - s, 24 - d * 2, 0)
      wing(p, cx - 1, 27 + d, 1, 0.56, deep); hang(p, cx, 0)
      for (const k of [-1, 1]) before(p, q => { limb(q, [[cx + k * 2, 50], [cx + k * 3 + 2, 58], [cx + k * 3 - 2 + w * k, 66]], 3.4, k < 0 ? dim : brass, 2); q.line(cx + k * 3 - 2 + w * k, 66, cx + k * 3 + 2 + w * k, 67, bone) })
      before(p, q => { limb(q, [[cx + 4, 31 + d], [cx + 9, 41 + d], [cx + 20, 35 + d - s]], 4.6, dim, 4); for (let i = 0; i < 2; i++) scythe(q, [cx + 21 + i * 2, 35 + d - s], [cx + 24 + i * 7, 56 + d - i * 3], 6) })
      before(p, q => wing(q, cx - 3, 27 + d, -1, 1.14, night))
      before(p, q => whip(q, [[cx - 3, 48], [cx - 12, 61], [cx - 26, 64], [cx - 38, 56 + w], [cx - 39, 42 + w], [cx - 30, 34 + w], [cx - 23, 39 + w], [cx - 26, 45 + w]]))
      before(p, q => ruff(q, cx + 1, 28 + d, 9))
      before(p, q => { q.poly([[hx - 7, hy + 4], [hx - 8, hy - 4], [hx - 4, hy - 10], [hx + 2, hy - 10], [hx + 6, hy - 6], [hx + 7, hy], [hx + 9, hy + 2], [hx + 8, hy + 8], [hx + 2, hy + 9], [hx - 3, hy + 7]], ball(brass, hx, hy - 1, 9, 10)) })
      p.line(hx - 7, hy - 2, hx + 6, hy - 3, dim); p.rect(hx + 1, hy, 6, 2, INK); p.rect(hx + 4, hy, 2, 1, hex('#ff5a3c')); for (let i = 0; i < 3; i++) p.rect(hx + 3 + i * 2, hy + 4, 1, 4, deep); p.line(hx - 3, hy - 8, hx + 1, hy - 8, glow); p.ellipse(hx - 3, hy + 2, 1.6, 1.6, dim)
      before(p, q => { arm(q, [[cx - 1, 32 + d], [cx + 2, 45 + d], [cx + 16, 38 + d + s]], brass); q.ellipse(cx + 17, 38 + d + s, 3.2, 2.8, dim); for (let i = 0; i < 3; i++) scythe(q, [cx + 16 + i * 2, 39 + d + s], [cx + 15 + i * 7, 62 + d - i * 3], 4 + i) }); before(p, q => plate(q, cx - 2, 31 + d))
      return
    }
    const hx = cx, hy = 18 + d
    bat(cx - 38, 62 - d * 2, 1); bat(cx + 39, 58 + d * 2, 0)
    if (!back) { wing(p, cx - 5, 27 + d, -1, 1, night); wing(p, cx + 5, 27 + d, 1, 1, night) }
    for (const k of [-1, 1]) { limb(p, [[cx + k * 4, 50], [cx + k * 6, 58], [cx + k * 4 + w, 66]], 3.4, k < 0 ? brass : dim, 2); for (const u of [-2, 0, 2]) p.rect(cx + k * 4 + w + u, 66, 1, 2, bone) }
    before(p, q => hang(q, cx, back ? 1 : 0))
    const tail: Pt[] = [[cx + e * 3, 48], [cx + e * 12, 62], [cx + e * 25, 64], [cx + e * 36, 54 + w], [cx + e * 36, 40 + w], [cx + e * 27, 33 + w], [cx + e * 21, 38 + w], [cx + e * 24, 44 + w]]
    if (back) { for (const k of [-1, 1]) before(p, q => { limb(q, [[cx + k * 9, 30 + d], [cx + k * 13, 42 + d], [cx + k * 7, 40 + d]], 5, dim) }); before(p, q => { wing(q, cx - 4, 27 + d, -1, 1, night); wing(q, cx + 4, 27 + d, 1, 1, night) }); before(p, q => whip(q, tail)); for (let i = 0; i < 5; i++) { p.rect(cx - 1, 33 + i * 4 + d, 2, 2, dim) } for (const k of [-1, 1]) before(p, q => plate(q, cx + k * 9, 30 + d)) }
    else {
      before(p, q => whip(q, tail))
      // One hand in the other, and all those fingers hanging down.
      before(p, q => { arm(q, [[cx + 10, 32 + d], [cx + 13, 44 + d - s], [cx + 2, 42 + d - s]], dim); for (let i = 0; i < 3; i++) scythe(q, [cx + 2 - i * 2, 42 + d - s], [cx - 2 - i * 4, 62 + d - i * 3], -2 - i) })
      before(p, q => { arm(q, [[cx - 10, 32 + d], [cx - 13, 45 + d + s], [cx + 2, 40 + d + s]], brass); q.ellipse(cx + 3, 39 + d + s, 3.4, 2.8, dim); for (let i = 0; i < 3; i++) scythe(q, [cx + 2 + i * 2, 40 + d + s], [cx + 3 + i * 7, 63 + d - i * 3], 4 + i) })
      for (const k of [-1, 1]) before(p, q => plate(q, cx + k * 10, 31 + d))
    }
    before(p, q => ruff(q, cx, 27 + d, 9))
    before(p, q => { q.poly([[hx - 6, hy - 6], [hx - 3, hy - 10], [hx + 3, hy - 10], [hx + 6, hy - 6], [hx + 7, hy], [hx + 5, hy + 8], [hx + 2, hy + 10], [hx - 2, hy + 10], [hx - 5, hy + 8], [hx - 7, hy]], ball(brass, hx, hy - 1, 8, 11)) })
    p.line(hx - 7, hy - 3, hx + 6, hy - 3, dim); p.rect(hx, hy - 10, 1, back ? 19 : 7, dim); p.rect(hx - 4, hy - 8, 3, 1, glow)
    if (back) { p.line(hx - 6, hy + 3, hx + 5, hy + 3, dim); return }
    p.poly([[hx - 6, hy - 1], [hx, hy + 1], [hx + 6, hy - 1], [hx + 5, hy + 3], [hx, hy + 3], [hx - 5, hy + 3]], INK); p.rect(hx - 4, hy + 1, 2, 1, hex('#ff5a3c')); p.rect(hx + 2, hy + 1, 2, 1, hex('#ff5a3c')); for (let i = 0; i < 4; i++) p.rect(hx - 4 + i * 2 + (i > 1 ? 1 : 0), hy + 5, 1, 4, deep)
  } },

  /** A bulb of molten light as large as a house on a stalk as thin as a root, with a small, sour skull of a face under all that weight, and a tail that drags along the ground. */
  cosmicLarva: { w: 64, h: 88, body: 42, glow: 0.3, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = side ? 36 : 31, e = side || back ? -1 : 1, d = sink(step), w = [0, 1, 0, -1][step % 4], bx = cx + w * 1.4 + (side ? -2 : 0), by = 26 + d
    const hot = hex('#ffc23a'), orange = hex('#fb8a1e'), ember = hex('#df4f17'), flesh = hex('#a55a42'), dark = hex('#6a2f2c'), ash = hex('#d9a184'), white = hex('#fff3b4'), neck = (y: number) => cx + (bx - cx) * Math.max(0, (66 - y) / 40)
    // The tail: down from the bulb, a bend, and away over the ground.
    before(p, q => { const c = curve([[neck(58), 56], [cx - e, 66], [cx + e * 2, 76], [cx + e * 10, 82.5 - (w > 0 ? 1 : 0)], [cx + e * 19, 83 + (w > 0 ? 1 : 0)], [cx + e * 27, 81 - w]], 7); limb(q, c, 6.4, dark, 2.6); c.forEach(([x, y], i) => { q.ellipse(x - 0.6, y - 0.6, 2.2 - i * 0.04, 2.2 - i * 0.04, (i + step) % 4 === 0 ? dark : i % 4 === 2 ? ash : flesh) }) })
    // Roots that hang from the jaw of the bulb, and never quite keep still.
    const roots = (k: number) => { for (let i = 0; i < 5; i++) { const y = 41 + i * 4 + d, x = bx + k * (17 - i * 3.1), t = Math.sin(i * 2 + step * 1.57 + k); limb(p, curve([[x - k * 2, y - 1], [x + k * 3, y + 2], [x + k * (2 + t), y + 6], [x + k * (4.5 + t), y + 8]], 4), 2.2, i % 2 ? dark : flesh, 1.1) } }
    roots(-1); roots(1)
    const drip = [0, 3, 6, 4, 1, 0, 2, 7, 9, 5, 2, 0, 1, 4, 5, 2]
    const bulb: Fill = (x, y) => {
      const u = (x + 0.5 - bx) / 22, v = (y + 0.5 - by) / 22, r = u * u + v * v, line = by + 7 + drip[(Math.round(x - bx) + 64 + (back ? 5 : side ? 9 : 0)) % 16] - Math.abs(u) * 9
      if (y > line) { const k = (x + Math.sin(y * 0.3) * 2 + 60) % 5; return y < line + 1 ? ash : k < 1.3 ? dark : k > 3.8 ? ash : flesh }
      const h = ((u + 0.34) / 0.3) ** 2 + ((v + 0.42) / 0.24) ** 2
      if (h < 0.5) return white; if (h < 1) return hex('#ffe07a')
      return r > 0.86 ? flesh : r > 0.66 ? ember : (u + 0.25) ** 2 + (v + 0.25) ** 2 > 0.42 ? orange : hot
    }
    before(p, q => { q.ellipse(bx, by, 22, 22 + d * 0.5, bulb); q.poly([[bx - 19, by + 10], [bx + 19, by + 10], [bx + 13, by + 20], [neck(54) + 5, 54 + d], [neck(60) + 3.4, 62], [neck(60) - 3.4, 62], [neck(54) - 5, 54 + d], [bx - 13, by + 20]], bulb) })
    for (const [a, b, c, f] of [[6, -16, 13, -7], [10, -2, 16, 6], [-14, 2, -9, 8]]) p.line(bx + a, by + b, bx + c, by + f, ember)
    // A ring through it, as if somebody had once meant to keep it.
    const ring = (q: Pixels) => { const x = neck(62), y = 63 + d; for (let i = 0; i < 26; i++) { const a = (i / 26) * Math.PI * 2; q.rect(x + Math.cos(a) * 6 - 1, y + Math.sin(a) * 3.4 - 1, 2, 2, Math.sin(a) < 0 ? hex('#8a5a22') : GOLD) } }
    before(p, ring); if (!back) { p.rect(neck(60) - 2, 57 + d, 4, 5, flesh); p.rect(neck(60) - 2, 57 + d, 1, 5, ash) }
    if (back) return
    const bone = hex('#dda585'), fy = 45 + d, blink = step === 3
    if (side) {
      const x = bx + 12
      before(p, q => { q.poly([[x - 7, fy - 6], [x, fy - 8], [x + 5, fy - 5], [x + 5, fy - 1], [x + 7, fy + 2], [x + 4, fy + 4], [x + 4, fy + 7], [x - 1, fy + 9], [x - 6, fy + 5]], ball(bone, x, fy, 8, 9)) }); p.rect(x, fy - 3, 4, 4, INK); if (!blink) p.rect(x + 2, fy - 2, 2, 2, hex('#ff4326')); p.rect(x + 1, fy + 5, 4, 1, INK); p.set(x, fy + 6, INK); p.line(x - 1, fy - 4, x + 4, fy - 3, dark); p.set(x + 5, fy + 2, INK)
      return
    }
    const x = neck(45)
    before(p, q => { q.poly([[x - 8, fy - 5], [x - 4, fy - 8], [x + 4, fy - 8], [x + 8, fy - 5], [x + 7, fy + 2], [x + 4, fy + 5], [x + 3, fy + 9], [x - 3, fy + 9], [x - 4, fy + 5], [x - 7, fy + 2]], ball(bone, x, fy, 9, 10)) })
    for (const k of [-1, 1]) { const u = k < 0 ? x - 6 : x + 2; p.rect(u, fy - 3, 4, 4, INK); if (!blink) p.rect(k < 0 ? u + 1 : u + 1, fy - 1, 2, 2, hex('#ff4326')); p.line(x + k * 6, fy - 5, x + k * 1.5, fy - 3, dark) }
    p.rect(x - 1, fy + 2, 1, 2, INK); p.rect(x + 1, fy + 2, 1, 2, INK); p.rect(x - 2, fy + 6, 4, 1, INK); p.set(x - 3, fy + 7, INK); p.set(x + 2, fy + 7, INK)
  }, spark(p, view, step) {
    const cx = view === 'side' ? 34 : 31
    for (let i = 0; i < 6; i++) { const x = cx + Math.round(Math.sin(i * 2.4 + 1) * 27), y = 10 + ((i * 19 - step * 4 + 80) % 60); if (!p.solid(x, y)) p.set(x, y, i % 2 ? hex('#ffd84a') : hex('#ff8a2c')) }
  } },

  /** A woman crouched low in a hood of leaves, with long hair of blue and silver and freckles like lichen, feeling the ground for what once lay there: it lights up under her fingers. */
  eternalWitness: { w: 58, h: 50, body: 41, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = side ? 26 : 29, e = back ? -1 : 1, foot = 48, s = legs(step), d = sink(step), X = (u: number) => cx + e * u, w = [0, 1, 0, -1][step % 4]
    const moss = hex('#4c7a34'), deep = hex('#294a26'), leaf = hex('#86b344'), skin = hex('#d99a6c'), shade = hex('#a86a4a'), hairs = hex('#8fa8e0'), silver = hex('#dfe8fb'), navy = hex('#4a5aa0'), bark = hex('#6b4a34')
    const hose = hex('#9a7248'), leafy: Fill = (x, y) => { const row = Math.floor((y + 40) / 4), u = (x + 40 + (row % 2) * 3) % 6, v = (y + 40) % 4; return v === 3 - (u === 0 || u === 5 ? 2 : u === 1 || u === 4 ? 1 : 0) ? deep : u === 2 && v === 0 ? leaf : moss }
    const tuft = (q: Pixels, x: number, y: number, k: number, r = 4) => q.poly([[x, y - 2], [x + k * r, y - 1], [x + k * (r + 2), y + 3], [x + k * 1.5, y + 3]], (_, b) => (b < y ? leaf : moss))
    const strand = (q: Pixels, at: Pt[], f: RGB) => limb(q, curve(at, 6), 3, f, 1.4)
    const shin = (q: Pixels, hip: Pt, knee: Pt, ankle: Pt, toe: number) => { limb(q, [hip, knee], 7, hose, 6.4); q.line(hip[0], hip[1] - 3, knee[0], knee[1] - 3, lit(hose, 1.3)); limb(q, [[knee[0], knee[1] + 2], ankle], 6, moss, 5); tuft(q, knee[0], knee[1] + 2, 1, 2); tuft(q, knee[0], knee[1] + 2, -1, 2); q.poly([[ankle[0] - 3, ankle[1]], [ankle[0] + 3, ankle[1]], [ankle[0] + 3 + toe, foot - (48 - ankle[1] > 5 ? 2 : 0)], [ankle[0] - 3 + Math.min(0, toe), foot - (48 - ankle[1] > 5 ? 2 : 0)]], bark) }
    const hand = (q: Pixels, [x, y]: Pt) => { q.ellipse(x, y, 2.4, 2, skin); for (const u of [-2, 0, 2]) q.line(x + u - 0.5, y + 1, x + u * 1.3 - 0.5, y + 4, u ? skin : shade) }
    const sleeve = (q: Pixels, at: Pt[]) => { limb(q, at, 4.6, skin, 3.8); const [a, b] = at.slice(-2); limb(q, [a, [(a[0] + b[0] * 2) / 3, (a[1] + b[1] * 2) / 3]], 5.6, leaf, 5); q.line(a[0] - 2, a[1] + 1, a[0] + 2, a[1] + 3, deep); tuft(q, a[0], a[1], a[0] < cx ? -1 : 1, 2); q.line(at[0][0] - 1, at[0][1] + 2, at[1][0], at[1][1] - 1, moss) }
    if (side) {
      const hx = cx + 5, hy = 15 + d
      before(p, q => sleeve(q, [[cx + 5, 27 + d], [cx + 13, 31 + d], [cx + 18, 42 + s]])); before(p, q => hand(q, [cx + 18, 42 + s]))
      before(p, q => shin(q, [cx - 4, 37 + d], [cx + 5 - s * 2, 36 + d], [cx - s * 4, 44], 3))
      before(p, q => { q.poly([[cx - 11, 38 + d], [cx - 8, 28 + d], [cx + 1, 21 + d], [cx + 8, 25 + d], [cx + 5, 34 + d], [cx - 1, 41 + d], [cx - 9, 42 + d]], leafy) }); for (let i = 0; i < 3; i++) tuft(p, cx - 8 + i * 3, 41 + d, -1, 3)
      before(p, q => shin(q, [cx - 5, 39 + d], [cx + 11 + s * 2, 35 + d], [cx + 4 + s * 4, 44 - (s > 0 ? 1 : 0)], 4))
      before(p, q => { q.poly([[hx - 9, hy + 12], [hx - 10, hy + 1], [hx - 13, hy - 5], [hx - 5, hy - 9], [hx + 2, hy - 13], [hx + 7, hy - 8], [hx + 6, hy + 2], [hx + 5, hy + 11], [hx - 2, hy + 15]], ball(moss, hx - 2, hy, 11, 14)) })
      for (let i = 0; i < 4; i++) p.line(hx - 8 + i * 2, hy - 3 - i * 2, hx - 7 + i * 3, hy + 7 - i, i % 2 ? deep : leaf); p.line(hx - 11, hy - 5, hx + 2, hy - 12, leaf, 2)
      before(p, q => { q.poly([[hx, hy - 5], [hx + 6, hy - 6], [hx + 7, hy - 1], [hx + 9, hy + 2], [hx + 7, hy + 3], [hx + 7, hy + 6], [hx + 3, hy + 8], [hx - 1, hy + 5]], skin) })
      p.rect(hx + 4, hy - 1, 2, 3, INK); p.set(hx + 5, hy - 1, hex('#c9a0ff')); p.rect(hx + 3, hy - 3, 4, 1, navy); p.rect(hx + 5, hy + 5, 2, 1, hex('#8a3c48')); for (const [u, v] of [[2, 3], [4, 3], [3, 5], [2, 0]]) p.set(hx + u, hy + v, hex('#7a6a34'))
      before(p, q => { strand(q, [[hx + 5, hy - 7], [hx, hy - 3], [hx + 1, hy + 6], [hx - 1 + w, hy + 15], [hx + 2 + w, hy + 20]], hairs); strand(q, [[hx + 2, hy - 5], [hx - 2, hy + 4], [hx - 3 + w, hy + 13], [hx - 1 + w, hy + 17]], silver) })
      before(p, q => { q.poly([[cx - 5, 27 + d], [cx + 2, 24 + d], [cx + 6, 30 + d], [cx, 33 + d], [cx - 5, 33 + d]], leafy) }); before(p, q => { sleeve(q, [[cx - 1, 28 + d], [cx + 3, 32 + d], [cx + 10, 30 + d]]); q.ellipse(cx + 12, 30.5 + d, 2.4, 2, skin) })
      return
    }
    const hx = cx, hy = 15 + d
    const reach = (q: Pixels) => { const h: Pt = [X(-16), 42 + s]; sleeve(q, [[X(-7), 28 + d], [X(-13), 33 + d], h]); hand(q, h) }, rest = (q: Pixels) => { sleeve(q, [[X(7), 28 + d], [X(13), 31 + d], [X(8), 33 + d]]); q.ellipse(X(8), 33 + d, 2.6, 2, skin) }
    if (back) { before(p, reach); before(p, rest) }
    for (const k of [-1, 1]) { const up = s * k > 0 ? 2 : 0; before(p, q => shin(q, [cx + k * 3, 39 + d], [cx + k * 11, 36 + d - up * 0.5], [cx + k * 8, 45 - up], k)) }
    before(p, q => q.poly([[cx - 8, 25 + d], [cx + 8, 25 + d], [cx + 5, 34 + d], [cx + 4, 42 + d], [cx, 44 + d], [cx - 4, 42 + d], [cx - 5, 34 + d]], leafy)); for (const k of [-1, 1]) for (let i = 0; i < 2; i++) tuft(p, cx + k * (1 + i * 3), 40 + d - i * 2, k, 2)
    if (!back) { before(p, reach); before(p, rest) }
    before(p, q => { q.poly([[cx - 10, 31 + d], [cx - 8, 24 + d], [cx + 8, 24 + d], [cx + 10, 31 + d], [cx + 5, 30 + d], [cx, 33 + d], [cx - 5, 30 + d]], leafy) })
    before(p, q => { q.poly([[hx - 9, hy + 8], [hx - 10, hy - 2], [hx - 6, hy - 9], [hx + e * 3, hy - 13], [hx + 6, hy - 9], [hx + 10, hy - 2], [hx + 9, hy + 8], [hx + 4, hy + 12], [hx - 4, hy + 12]], ball(moss, hx, hy, 10, 13)) })
    for (const k of [-1, 1]) { p.line(hx + k * 2, hy - 10, hx + k * 8, hy - 2, leaf); p.line(hx + k * 2, hy - 7, hx + k * 7, hy + 1, deep) }
    if (back) { p.rect(hx, hy - 12, 1, 23, deep); for (let i = 0; i < 4; i++) for (const k of [-1, 1]) p.line(hx + k, hy - 3 + i * 4, hx + k * (7 - i), hy - 6 + i * 4, i % 2 ? leaf : deep); before(p, q => { strand(q, [[X(6), hy + 8], [X(8), hy + 14], [X(7) + w, hy + 21]], hairs) }); return }
    before(p, q => { q.ellipse(hx, hy + 1.5, 6.6, 7.4, skin) })
    for (const k of [-1, 1]) { const x = k < 0 ? hx - 4 : hx + 2; p.rect(x, hy + 1, 2, 3, INK); p.set(k < 0 ? x : x + 1, hy + 1, hex('#c9a0ff')); p.rect(k < 0 ? hx - 5 : hx + 2, hy - 1, 3, 1, navy) }
    p.rect(hx - 1, hy + 6, 3, 1, hex('#8a3c48')); p.set(hx, hy + 4, shade); for (const [u, v] of [[2, 5], [4, 4], [5, 5], [3, -3], [5, -2], [4, 6]]) p.set(hx + u, hy + v, hex('#7a6a34'))
    before(p, q => { strand(q, [[hx + 3, hy - 6], [hx - 4, hy - 4], [hx - 7, hy + 3], [hx - 6 + w, hy + 12], [hx - 8 + w, hy + 19]], hairs); strand(q, [[hx + 1, hy - 5], [hx - 5, hy - 1], [hx - 5, hy + 8], [hx - 4 + w, hy + 16]], silver); strand(q, [[hx + 3, hy - 6], [hx + 6, hy - 2], [hx + 7, hy + 4], [hx + 7 - w, hy + 12]], hairs) })
  }, spark(p, view, step) {
    const x = view === 'side' ? 44 : view === 'back' ? 45 : 13, a = hex('#e6ff7a'), b = hex('#a6d83a'), t = step % 4
    const o = x + (view === 'side' ? 5 : view === 'back' ? 6 : -6); p.ellipse(o, 46, 1.8, 1.8, b); p.set(o - 1, 45, WHITE)
    for (let i = -6; i < 7; i++) if ((i + t) % 3) p.set(x + i, 47 + (Math.abs(i) < 4 ? 0 : 1) - 1, i % 2 ? a : b)
    for (let i = 0; i < 4; i++) { const y = 44 - ((i * 5 + t * 3) % 17), u = x + Math.round(Math.sin(y * 0.6 + i * 2) * 4) + (view === 'back' ? 2 : view === 'side' ? 3 : -3); p.set(u, y, a); if (i % 2) p.set(u, y - 1, b) }
  } },
} satisfies Record<string, Beast>
