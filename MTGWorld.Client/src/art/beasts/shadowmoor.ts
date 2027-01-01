import { type Fill, hex, lit, mix, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, INK, legs, sink, WHITE } from './tools.ts'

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
/** A rope, horn or tail along a curve, from one thickness to another; `f` may band it along its length. */
const rope = (p: Pixels, at: Pt[], wide: number, end: number, f: RGB | ((t: number, i: number) => RGB)) => { const c = curve(at); c.forEach(([x, y], i) => { const t = i / (c.length - 1), r = Math.max(0.6, (wide + (end - wide) * t) / 2), g = typeof f === 'function' ? f(t, i) : f; p.ellipse(x, y, r, r, g); p.set(x, y, g) }) }
/** Points given for the right half, put on either side of a middle. */
const on = (cx: number, u: number, at: Pt[]): Pt[] => at.map(([x, y]) => [cx + u * x, y])
/** A number between 0 and 1 that is always the same for the same seed. */
const chance = (i: number) => { const s = Math.sin(i * 127.1 + 11.7) * 43758.5453; return s - Math.floor(s) }
/** A pointed petal from its root, one way and so long, with a vein of another color. */
const petal = (q: Pixels, x: number, y: number, a: number, long: number, wide: number, f: RGB, vein: RGB, curl = 0) => {
  for (let j = 0; j <= long; j += 0.4) {
    const t = j / long, r = (wide / 2) * Math.sin(Math.PI * Math.pow(t * 0.94 + 0.06, 0.75)) + 0.3, b = a + curl * t, u = Math.cos(b), v = Math.sin(b)
    for (let k = -r; k <= r; k += 0.4) q.set(x + u * j - v * k, y + v * j + u * k, Math.abs(k) < r * 0.3 && t < 0.8 ? mix(vein, f, t * 0.8) : k > r * 0.55 ? lit(f, 0.8) : k < -r * 0.6 ? lit(f, 1.25) : f)
  }
}

/** Shadowmoor. */
export const SHADOWMOOR = {
  /** A hairy gray-brown ouphe at a stolen supper: long drooping ears, a mop of hair, blank white eyes, and one long arm tipping a whole copper pot of cream into his toothy mouth and all down his front, while a little one stands by with the scrubbing brush. */
  kitchenFinks: { w: 106, h: 78, body: 43, paint(p, view, step) {
    const s = legs(step), d = sink(step), foot = 75, back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = side ? 62 : back ? 42 : 64, X = (u: number) => cx + e * u, w = [0, 1, 0, -1][step % 4]
    const fur = hex('#7c6a5a'), dark = hex('#4b3d38'), mop = hex('#3a2e2e'), pale = hex('#a8937a'), cream = hex('#f4ecd2'), whey = hex('#cfc19c'), copper = hex('#a8694a'), claw = hex('#d8c8a4')
    const hide = (x: number, y: number, rx: number, ry: number, t = 1): Fill => { const b = ball(lit(fur, t), x, y, rx, ry) as (x: number, y: number) => RGB; return (u, v) => ((Math.round(u) * 3 + Math.round(v) * 2 + 300) % 17 < 1 || (Math.round(u) * 3 + Math.round(v) * 2 + 302) % 17 < 1 ? lit(b(u, v), 0.8) : b(u, v)) }
    const leg = (q: Pixels, x: number, x1: number, lift: number, t: number, toe: number) => { const f = foot - lift; limb(q, [[x, 58 + d], [(x + x1) / 2 + toe * 2, 65 + d], [x1, f - 3]], 9, hide(x, 62, 7, 9, t), 5); q.rect(x1 - 4 + toe, f - 3, 9, 3, lit(fur, t * 0.85)); for (const u of [-4, -1, 2]) q.rect(x1 + u + toe + (toe > 0 ? 2 : 0), f - 1, 2, 1, claw) }
    const hand = (q: Pixels, x: number, y: number, dir: number, t = 1) => { q.ellipse(x, y, 3.4, 3, lit(fur, t)); for (const u of [-3, 0, 3]) { q.line(x + u * 0.8, y + dir, x + u * 1.2, y + dir * 5, lit(fur, t * 0.9), 2); q.rect(x + u * 1.2, y + dir * 5 + (dir > 0 ? 1 : -1), 1, 2, claw) } }
    const pot = (rim: Pt, base: Pt) => before(p, q => {
      const n = Math.hypot(base[0] - rim[0], base[1] - rim[1]), ux = (base[0] - rim[0]) / n, uy = (base[1] - rim[1]) / n
      const round: Fill = (x, y) => { const k = -(x - rim[0]) * uy + (y - rim[1]) * ux; return k < -5 ? lit(copper, 1.3) : k < -3.5 ? lit(copper, 1.65) : k > 5 ? lit(copper, 0.62) : copper }
      bar(q, rim, base, 21, round, 18); bar(q, [base[0] - ux * 2, base[1] - uy * 2], [base[0] + ux, base[1] + uy], 17, lit(copper, 0.55), 14)
      bar(q, [rim[0] - ux * 2, rim[1] - uy * 2], [rim[0] + ux * 1.5, rim[1] + uy * 1.5], 24, (x, y) => lit((round as (x: number, y: number) => RGB)(x, y), 1.18))
      if (!back) for (const [f, k] of [[hex('#3a211c'), 1], [whey, 0.72], [cream, 0.58]] as [RGB, number][]) for (let a = -10; a <= 10; a += 0.5) for (let b = -4; b <= 4; b += 0.5) if ((a / 10) ** 2 + (b / 4) ** 2 <= k * k) q.set(rim[0] - ux * 2 - uy * (a - (1 - k) * 8) + ux * b, rim[1] - uy * 2 + ux * (a - (1 - k) * 8) + uy * b, f)
    })
    const splash = (q: Pixels, at: Pt[], a: number, b: number) => { const c = curve(at); c.forEach(([x, y], i) => { const t = i / (c.length - 1), r = a + (b - a) * t + Math.sin(i * 0.9 - step * 1.57) * 0.5; q.rect(x - r, y, r * 2, 1.5, cream); q.rect(x + r - 1, y, 1, 1, whey); if (i % 9 < 5) q.rect(x - 1, y, 1, 1, WHITE) }) }
    const puddle = (x: number) => before(p, q => { q.ellipse(x, 74.5, 21 + w, 2.5, whey); q.ellipse(x - 1, 74, 18, 1.8, cream); q.ellipse(x + 25 + w, 75, 2.5, 1.4, cream) })
    const ear = (x: number, y: number, tx: number, ty: number, t = 1) => before(p, q => { const k = Math.sign(tx - x); q.poly([[x, y - 5], [x + k * 9, y - 3], [tx, ty], [x + k * 7, y + 5], [x, y + 4]], lit(fur, t)); q.poly([[x + k * 2, y - 1], [x + k * 8, y], [tx - k * 5, ty - 2], [x + k * 6, y + 3]], lit(dark, back ? 1.25 : 1)) })
    const strands = (q: Pixels, x: number, y: number, list: Pt[], n = 4) => list.forEach(([u, v], i) => rope(q, [[x, y], [x + u * 0.65, y + v * 0.25 - 2], [x + u + w * 0.5, y + v]], n, 1, i % 3 ? mop : hex('#64504a')))
    /** The little one, who was told to wash up: the same eyes and hair, and a great soft brush. */
    const little = (x: number, u: number) => {
      const y = 51 + (1 - d), f = foot, k = side ? 2 : 0, n = -s
      for (const c of [-1, 1]) before(p, q => { const a = x + c * 4 + (side ? c * n * 3 : 0), g = f - (c * n > 0 ? 2 : 0); limb(q, [[x + c * 3, 64], [a, g - 2]], 5, lit(fur, c > 0 ? 0.75 : 0.95), 4); q.rect(a - 2 + k, g - 2, 5, 2, lit(fur, 0.8)) })
      before(p, q => q.poly(curve([[x - 6, 68], [x - 7, 61], [x, 57], [x + 7, 61], [x + 6, 68], [x - 6, 68]]), hide(x, 63, 8, 7, 1.08)))
      ear(x - 6, y + 1, x - (side ? 14 : 17), y + 2 - w * 1.5, 1.05); if (!side) ear(x + 6, y + 1, x + 17, y + 2 + w * 1.5, 0.95)
      before(p, q => q.ellipse(x + k, y + 1, 8.5, 8, hide(x, y, 9, 9, 1.1)))
      if (!back) { for (const c of side ? [3] : [-3, 3]) { p.ellipse(x + k + c, y + 1.5, 2.5, 2.5, WHITE) } p.rect(x + k - (side ? -4 : 1), y + 5, 3, 1, dark); p.rect(x + k - (side ? -3 : 2), y + 6, 1, 1, dark); if (!side) p.rect(x + k + 2, y + 6, 1, 1, dark); p.rect(x + k + (side ? 7 : 0), y + 3, side ? 3 : 1, 2, lit(fur, 1.3)) }
      before(p, q => { q.ellipse(x - (side ? 2 : 0), y - 6, side ? 7 : 8, 3.5, mop); strands(q, x - (side ? 2 : 0), y - 7, back ? [[-9, 8], [9, 8], [-5, 14], [5, 14], [0, 15], [-7, 12], [7, 12]] : side ? [[-9, 6], [-9, 12], [-6, 14], [-8, -1], [4, -2]] : [[-10, 6], [10, 6], [-10, 11], [10, 11], [-7, -2], [7, -3], [2, -4]], 4) })
      const h: Pt = [x + u * 11, 61 - w]
      before(p, q => { q.line(h[0], h[1] + 3, h[0] + u * 2, h[1] - 12, hex('#9a8460'), 2); q.ellipse(h[0] + u * 2, h[1] - 16, 5, 5.5, (a, b) => ((Math.round(a * 2 + b) + 90) % 5 < 2 ? whey : cream)) }); before(p, q => { limb(q, [[x + u * 6, 62], h], 4, lit(fur, 1.05)); q.ellipse(h[0], h[1], 2.6, 2.4, lit(fur, 1.2)) })
    }
    if (side) {
      const hx = 58, hy = 34 + d
      little(17, 1); puddle(64)
      before(p, q => leg(q, 55, 57 + s * 7, s > 0 ? 2 : 0, 0.75, 2))
      before(p, q => { limb(q, [[60, 48 + d], [68, 56 + d], [70 - s * 2, 64]], 6, hide(68, 56, 7, 8, 0.72), 4); hand(q, 70 - s * 2, 65, 1, 0.75) })
      before(p, q => q.poly(curve([[46, 60 + d], [42, 52 + d], [46, 43 + d], [56, 40 + d], [65, 45 + d], [67, 54 + d], [63, 63 + d], [52, 65 + d], [46, 60 + d]]), hide(54, 53 + d, 13, 13)))
      before(p, q => leg(q, 52, 52 - s * 7, s < 0 ? 2 : 0, 1, 2))
      pot([80, 21 + w], [93, 13 + w])
      // His head is thrown back, and his mouth is a funnel.
      before(p, q => {
        q.poly([[hx - 10, hy + 1], [hx - 7, hy - 8], [hx + 1, hy - 11], [hx + 7, hy - 11], [hx + 12, hy - 13], [hx + 14, hy - 11], [hx + 11, hy - 5], [hx + 7, hy + 1], [hx + 17, hy - 1], [hx + 18, hy + 3], [hx + 12, hy + 9], [hx + 3, hy + 11], [hx - 6, hy + 9]], hide(hx, hy, 15, 12))
        q.poly([[hx + 4, hy + 2], [hx + 12, hy - 9], [hx + 19, hy + 1], [hx + 10, hy + 5]], hex('#4a1c1e')); for (const u of [0, 1, 2, 3]) { q.rect(hx + 7 + u * 1.5, hy - 2 - u * 2, 2, 1, claw); q.rect(hx + 9 + u * 2.6, hy + 2 - u * 0.5, 1, 2, claw) }
        q.rect(hx + 2, hy - 7, 4, 3, WHITE); q.line(hx, hy - 9, hx + 6, hy - 9, dark)
      })
      before(p, q => { splash(q, [[78, 27 + w], [75, 29], [72, 35 + d]], 2.5, 3.5) })
      before(p, q => { splash(q, [[75, 37 + d], [73, 43 + d], [66, 47 + d]], 2, 1.5); splash(q, [[66, 46 + d], [65, 56 + d], [61, 64 + d]], 3, 1.5) })
      before(p, q => { strands(q, hx - 1, hy - 9, [[-16, 7], [-15, 14], [-11, 20], [-7, 16], [-3, 11], [-17, 0], [-12, -5], [-4, -5], [3, 3]], 5) })
      ear(hx - 4, hy + 2, hx - 23, hy + 11 + w * 2)
      before(p, q => { limb(q, [[54, 49 + d], [74, 56 + d], [87, 30 + w]], 8, hide(70, 50, 16, 14), 5); q.ellipse(87, 27 + w, 4, 3.4, lit(fur, 1.1)); for (const u of [-3, 0, 3]) { q.line(87 + u, 25 + w, 88 + u * 1.5, 19 + w, lit(fur, 1.1), 2); q.rect(88 + u * 1.5, 17 + w, 2, 2, claw) } }); return
    }
    const hx = X(-6), hy = 36 + d
    little(X(-44), -e); puddle(cx)
    for (const u of [-1, 1]) before(p, q => leg(q, cx + u * 6, cx + u * 10, u * s > 0 ? 3 : 0, u * e > 0 ? 0.85 : 1, u))
    before(p, q => { limb(q, [[X(-9), 48 + d], [X(-21), 56 + d], [X(-20), 65 + s]], 7, hide(X(-17), 56, 9, 10), 5); hand(q, X(-20), 66 + s, 1) })
    before(p, q => { q.poly(curve([[cx - 11, 61 + d], [cx - 13, 51 + d], [cx - 9, 43 + d], [cx, 41 + d], [cx + 9, 43 + d], [cx + 13, 51 + d], [cx + 11, 61 + d], [cx, 66 + d], [cx - 11, 61 + d]]), hide(cx, 53 + d, 14, 13)); if (!back) q.ellipse(cx, 57 + d, 7, 7, (x, y) => ((Math.round(x + y * 2) + 60) % 7 ? pale : fur)) })
    const over = () => {
      pot([X(18), 20 + w], [X(31), 13 + w])
      before(p, q => { limb(q, [[X(10), 48 + d], [X(32), 47 + d], [X(28), 31 + w]], 8, hide(X(24), 46, 13, 13), 5); q.ellipse(X(27), 27 + w, 4, 3.6, lit(fur, 1.1)); for (const u of [-3, 0, 3]) { q.line(X(27) + u, 25 + w, X(27) + u * 1.5, 20 + w, lit(fur, 1.1), 2); q.rect(X(27) + u * 1.5, 18 + w, 2, 2, claw) } })
    }
    if (back) {
      over(); ear(hx - 9, hy, hx - 26, hy + 9 + w * 2, 0.9); ear(hx + 9, hy, hx + 27, hy + 9 - w * 2, 0.9)
      before(p, q => { q.ellipse(hx, hy, 12, 11, mop); strands(q, hx, hy - 8, [[-15, 5], [15, 5], [-13, 15], [13, 15], [-10, 21], [10, 21], [-5, 24], [5, 24], [0, 25], [-9, -3], [8, -4]], 5) }); return
    }
    ear(hx - 9, hy, hx - 26, hy + 9 + w * 2); ear(hx + 9, hy, hx + 25, hy + 11 - w * 2, 0.85)
    before(p, q => q.poly(curve([[hx - 12, hy - 2], [hx - 9, hy - 9], [hx, hy - 11], [hx + 9, hy - 9], [hx + 12, hy - 2], [hx + 11, hy + 6], [hx + 5, hy + 11], [hx - 5, hy + 11], [hx - 11, hy + 6], [hx - 12, hy - 2]]), hide(hx, hy, 13, 12)))
    before(p, q => { q.poly([[hx - 9, hy + 2], [hx + 9, hy + 1], [hx + 8, hy + 7], [hx + 4, hy + 10 + d], [hx - 4, hy + 10 + d], [hx - 8, hy + 7]], hex('#4a1c1e')); for (let u = -8; u < 9; u += 3) { q.rect(hx + u, hy + 2, 2, 2, claw); if (Math.abs(u) < 6) q.rect(hx + u, hy + 8 + d, 2, 2, claw) } })
    for (const u of [-1, 1]) { p.rect(hx + u * 5 - 2, hy - 4, 4, 3, WHITE); p.line(hx + u * 8, hy - 7, hx + u * 2, hy - 5, dark) }
    p.rect(hx - 1, hy - 4, 3, 5, lit(fur, 1.25)); p.rect(hx - 2, hy, 5, 1, dark)
    before(p, q => strands(q, hx - 1, hy - 9, [[-15, 6], [13, 3], [-15, 14], [-9, 4], [8, 2], [-5, -1], [3, 3], [-13, -2], [11, -4], [-6, -5], [5, -6]], 5))
    over()
    before(p, q => { splash(q, [[X(12), 29 + w], [X(10), 31], [X(5), 40 + d]], 2, 3); splash(q, [[X(4), 40 + d], [X(0), 47 + d], [X(0), 54 + d]], 3.5, 4); splash(q, [[X(-4), 49 + d], [X(-5), 60 + d]], 1.5, 1); splash(q, [[X(4), 52 + d], [X(5), 63 + d]], 1.5, 1) })
  }, spark(p, view, step) {
    if (view === 'back') return
    for (let i = 0; i < 7; i++) { const t = (i * 0.37 + step * 0.25) % 1, x = (view === 'side' ? 72 : 66) + (i - 3) * (2 + t * 3), y = 46 - Math.sin(t * 2.6) * 10 + t * 24; p.rect(x, y, i % 3 ? 1 : 2, i % 3 ? 1 : 2, hex('#f4ecd2')) }
  } },

  /** The queen who is a garden: a pale still face and streaming white hair in a great white and blue bloom, a tulip at her throat, arms and gown all of little bluebells, white hands, red lilies with golden threads, and her faeries about her. */
  oona: { w: 104, h: 104, body: 47, flies: true, glow: 0.1, paint(p, view, step) {
    const d = sink(step), w = [0, 1.5, 0, -1.5][step % 4], back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = 52, X = (u: number) => cx + e * u
    const white = hex('#e6ecf8'), blue = hex('#6f9ad8'), violet = hex('#8f78bc'), plum = hex('#5f4a90'), red = hex('#b83648'), rose = hex('#ee8a8c'), gold = hex('#f2cf5a'), leaf = hex('#4f7a4a'), skin = hex('#ece4ee'), locks = hex('#fbf3d6')
    // Bluebells by the hundred, over whatever shape is asked for.
    const bells = (shape: (q: Pixels) => void, seed = 0, t = 1) => before(p, q => {
      shape(q); const lit0 = new Pixels(q.w, q.h); lit0.data.set(q.data)
      const kinds = [hex('#7f9cc4'), hex('#92a2d2'), hex('#6c8fae'), hex('#a3aee0'), hex('#7488bc')]
      for (let j = 0; j < 26; j++) for (let i = 0; i < 22; i++) {
        const k = i * 31 + j * 17 + seed, x = Math.round(i * 5 + (j % 2) * 2.5 + chance(k) * 1.5), y = Math.round(j * 4.2 + chance(k + 5) * 1.6 + d)
        if (!lit0.solid(x + 1, y + 1) || !lit0.solid(x + 2, y + 2)) continue
        const shade = t * (1.16 - Math.max(0, Math.min(0.42, ((x - 20) * 0.35 + (y - 40)) / 150))), c = lit(kinds[Math.floor(chance(k + 9) * 5)], shade)
        q.rect(x, y, 5, 3, c); q.rect(x + 1, y - 1, 3, 5, c); q.rect(x + 1, y - 1, 2, 1, lit(c, 1.35)); q.rect(x, y, 1, 2, lit(c, 1.35)); if (chance(k + 2) < 0.72) { q.rect(x + 2, y + 1, 2, 2, lit(hex('#36437a'), shade)); q.set(x + 3, y + 3, lit(c, 1.3)) } else q.rect(x + 3, y + 2, 1, 1, lit(c, 0.7))
      }
    })
    const deep = lit(hex('#3d4f80'), 1)
    const lily = (x: number, y: number, r: number, a: number) => {
      before(p, q => { for (const k of [0.5, 1.5, 2.5]) petal(q, x, y, a + k * 2.1, r * 0.92, r * 0.62, lit(red, 0.72), red) })
      before(p, q => { for (const k of [0, 1, 2]) petal(q, x, y, a + k * 2.1, r, r * 0.68, red, rose, 0.25) })
      p.ellipse(x, y, r * 0.22, r * 0.22, hex('#ffe9b0')); for (const k of [-0.5, -0.1, 0.3, 0.7]) { const u = a + 0.4 + k, tx = x + Math.cos(u) * r * 0.62 + w * 0.3, ty = y + Math.sin(u) * r * 0.62; p.line(x, y, tx, ty, gold); p.rect(tx - 0.5, ty - 0.5, 2, 2, lit(gold, 1.3)) }
    }
    const tulip = (x: number, y: number, a: number, r: number) => { for (const k of [-0.75, 0.75, -0.38, 0.38, 0]) before(p, q => petal(q, x, y, a + k, r * (1 - Math.abs(k) * 0.08), r * 0.36, k ? (Math.abs(k) > 0.5 ? lit(plum, 1.1) : violet) : lit(violet, 1.25), lit(violet, 1.5), k * 0.3)) }
    const hand = (x: number, y: number, a: number) => before(p, q => { q.ellipse(x, y, 3, 2.6, skin); for (const k of [-0.5, -0.1, 0.35]) q.line(x, y, x + Math.cos(a + k) * 8, y + Math.sin(a + k) * 8, skin, 2); for (const k of [-0.3, 0.15]) q.line(x + Math.cos(a + k) * 4, y + Math.sin(a + k) * 4, x + Math.cos(a + k) * 7, y + Math.sin(a + k) * 7, lit(skin, 0.75)) })
    const ribbon = (at: Pt[]) => before(p, q => rope(q, at, 5, 1, (_t, i) => (i % 12 < 3 ? rose : red)))
    const bloom = (x: number, y: number, list: [number, number, number][], t = 1) => { for (const [a, r, n] of list) before(p, q => petal(q, x, y, a + w * 0.02, r, n, lit(white, t), back ? hex('#a9bfe6') : blue, 0.12)) }
    const mane = (x: number, y: number, k: number) => before(p, q => { for (let i = 0; i < 6; i++) rope(q, [[x, y + i], [x - k * (9 + i), y - 7 + i * 1.6 + w * 0.5], [x - k * (19 + i * 0.6), y - 8 + i * 2 - w], [x - k * (28 - i * 1.8), y - 13 + i * 3.6 + w * 1.4]], 5, 1, i % 2 ? locks : hex('#dcd3cf')) })
    const gown = (l: number, r: number, seed: number, mid = cx) => {
      bells(q => { const at: Pt[] = [[mid - 15, 50 + d], [mid + 15, 50 + d], [mid + 20, 64 + d]], n = 7; if (!side) { q.ellipse(cx - 12, 53 + d, 15, 10, deep); q.ellipse(cx + 14, 52 + d, 15, 11, deep) } for (let i = 0; i <= n; i++) { const x = r - ((r - l) * i) / n; at.push([x + w * 0.7, 94 + (i % 2) * 4 + (i === 3 ? 3 : 0)]); if (i < n) at.push([x - (r - l) / n / 2 + w * 0.4, 88]) } at.push([mid - 20, 64 + d]); q.poly(at, deep) }, seed)
    }
    if (side) {
      const hx = 64, hy = 27 + d
      ribbon([[36, 82], [22, 86 + w], [14, 82 - w], [5, 90 + w]]); gown(20, 74, 3, 48); ribbon([[54, 88], [62, 95], [72 + w, 99]])
      bloom(hx - 8, hy + 2, [[-2.9, 20, 11], [-2.2, 22, 12], [2.7, 20, 11]], 0.86)
      before(p, q => { petal(q, hx - 6, hy + 2, -1.1, 22, 8, leaf, lit(leaf, 1.4)); petal(q, hx - 6, hy + 4, 2.2, 20, 8, leaf, lit(leaf, 1.4)) })
      bells(q => { q.ellipse(50, 52 + d, 20, 13, deep) }, 40)
      bloom(hx - 6, hy + 2, [[-1.65, 25, 13], [-0.95, 23, 11], [1.25, 20, 10]])
      before(p, q => { q.poly([[hx - 7, hy - 6], [hx - 2, hy - 10], [hx + 4, hy - 9], [hx + 6, hy - 4], [hx + 8, hy], [hx + 6, hy + 1], [hx + 6, hy + 5], [hx + 3, hy + 8], [hx - 3, hy + 7], [hx - 7, hy + 2]], x => (x < hx - 2 ? lit(skin, 0.84) : skin)); q.rect(hx + 2, hy - 2, 3, 1, plum); q.rect(hx + 3, hy - 1, 2, 1, blue); q.rect(hx + 1, hy - 5, 4, 1, hex('#b8a4c8')); q.rect(hx + 5, hy + 3, 2, 1, hex('#b07898')) })
      before(p, q => { for (let i = 0; i < 7; i++) rope(q, [[hx + 4 - i * 1.6, hy - 9 + i * 0.9], [hx - 6 - i, hy - 11 + i * 2], [hx - 16 - i, hy - 12 + i * 2.4 + w * 0.5], [hx - 30 + i * 1.5, hy - 17 + i * 4.6 + w * 1.4]], 4, 1, i % 2 ? hex('#dcd3cf') : locks) })
      tulip(hx - 4, hy + 23, -1.25, 18); before(p, q => { q.ellipse(hx + 1, hy + 13, 2.5, 3, WHITE); q.rect(hx, hy + 13, 1, 2, hex('#c8b8dc')) })
      tulip(32, 66 + d, 2.9, 20); bells(q => limb(q, [[46, 50 + d], [34, 62 + d], [50, 70 + d], [66, 65 + d + w]], 12, deep, 8), 80, 1.1); hand(72, 65 + d + w, 0.3)
      lily(44, 82 + d, 16, 0.5); lily(69, 80 + d, 12, -0.6); return
    }
    const hx = X(2), hy = 27 + d
    ribbon([[X(-20), 80], [X(-32), 84 + w], [X(-38), 80 - w], [X(-47), 90 + w]]); gown(cx - 31, cx + 31, back ? 9 : 2); ribbon([[X(0), 88], [X(8), 95], [X(6) + w, 100]])
    const petals = () => { bloom(hx, hy + 1, [[-2.45, 24, 13], [-0.15, 27, 13], [3.35, 29, 14], [0.75, 24, 12], [2.5, 27, 14], [-0.85, 27, 14], [-1.6, 25, 14]].map(([a, r, n]) => [back ? Math.PI - a : a, r, n]) as [number, number, number][]) }
    const greens = () => before(p, q => { for (const a of [-2.05, 0.3, 2.95, -1.2]) petal(q, hx, hy + 2, back ? Math.PI - a : a, 24, 8, leaf, lit(leaf, 1.4)) })
    const arms = () => {
      tulip(X(-34), 66 + d, back ? 0.25 : 2.9, 16)
      bells(q => limb(q, [[X(-16), 50 + d], [X(-31), 58 + d], [X(-30), 68 + d], [X(-20), 72 + d + w]], 13, deep, 7), 60)
      bells(q => limb(q, [[X(16), 50 + d], [X(30), 58 + d], [X(31), 70 + d]], 14, deep, 9), 70, 0.92)
    }
    if (back) {
      arms(); lily(X(33), 80 + d, 14, 0.4); petals()
      before(p, q => { for (let i = 0; i < 6; i++) petal(q, hx, hy + 1, i * 1.05 + 0.4, 12, 6, leaf, lit(leaf, 1.4)); q.ellipse(hx, hy + 1, 4, 4, ball(leaf, hx, hy + 1, 4, 4)); rope(q, [[hx, hy + 3], [hx - 1, hy + 14], [cx, 56 + d]], 4, 3, leaf) }); mane(hx + 6, hy - 11, -1); return
    }
    greens(); petals(); arms()
    mane(hx - 1, hy - 9, 1)
    before(p, q => q.poly(curve([[hx - 7, hy - 4], [hx - 5, hy - 10], [hx, hy - 12], [hx + 5, hy - 10], [hx + 7, hy - 4], [hx + 6, hy + 4], [hx + 2, hy + 9], [hx - 2, hy + 9], [hx - 6, hy + 4], [hx - 7, hy - 4]]), x => (x > hx + 3 ? lit(skin, 0.86) : skin)))
    for (const u of [-1, 1]) { const l = u < 0 ? hx - 5 : hx + 2; p.rect(l, hy - 2, 4, 1, plum); p.rect(l + 1, hy - 1, 2, 1, blue); p.rect(l, hy - 5, 4, 1, hex('#b8a4c8')) }
    p.rect(hx, hy, 1, 2, hex('#c8b4cc')); p.rect(hx - 1, hy + 4, 3, 1, hex('#b07898'))
    before(p, q => { for (const [u, v] of [[-8, 1], [-5, -3], [1, -4], [6, -1]] as Pt[]) rope(q, [[hx + 2, hy - 12], [hx + u * 0.6, hy - 11], [hx + u * 1.05, hy - 6 + v]], 3, 1, locks) })
    tulip(hx, hy + 25, -Math.PI / 2, 17.5); before(p, q => { q.ellipse(hx, hy + 16, 2.6, 3.2, WHITE); q.rect(hx, hy + 15, 1, 3, hex('#c8b8dc')) })
    lily(X(-8), 86 + d, 16, 0.2); lily(X(27), 80 + d, 15, -0.5); hand(X(-16), 71 + d + w, 0.7)
  }, spark(p, view, step) {
    for (const [i, [x, y]] of ([[8, 20], [14, 42], [95, 50], [22, 9]] as Pt[]).entries()) { const u = x + Math.sin(step * 1.57 + i * 2) * 2, v = y + Math.cos(step * 1.57 + i) * 2, k = (step + i) % 2; if (view === 'side' && i === 2) continue; for (const c of [-1, 1]) { p.rect(u + (c > 0 ? 1 : -3), v - 2 + k, 3, 2, hex('#dfe8ff')); p.rect(u + (c > 0 ? 3 : -4), v - 4 + k * 4, 2, 2, hex('#bccaf4')); p.rect(u + (c > 0 ? 1 : -2), v + 1, 2, 1, hex('#bccaf4')) } p.rect(u, v - 2, 1, 2, hex('#f6dcd8')); p.rect(u, v, 1, 4, hex('#c76a86')) }
  } },

  /** A spirit of stone and spite: blue-black rock with fire in the cracks, a small horned head in chains under a crest of black slabs, and two vast rotten wings whose ends curl into hooks above him, with a sick green moonlight through their holes. */
  demigodOfRevenge: { w: 120, h: 102, body: 44, flies: true, glow: 0.14, paint(p, view, step) {
    const d = sink(step), w = [0, 2.5, 0, -1.6][step % 4], back = view === 'back', side = view === 'side', cx = 60
    const steel = hex('#46586e'), edge = hex('#8fa9b8'), night = hex('#1f2a38'), stone = hex('#566a80'), rot = hex('#4a4a2c'), rust = hex('#6b3a26'), moon = hex('#c4ecA0'), ember = [hex('#ff6a2a'), hex('#ff9a3c'), hex('#e84420')], horn = hex('#b0a890')
    // Broken rock: each pixel belongs to the nearest stone, and where two meet is a crack, some with fire in them.
    const rock = (ox: number, oy: number, hot: (x: number, y: number) => boolean, t = 1, back2 = 0): Fill => (x, y) => {
      const a = x - ox, b = y - oy; let d1 = 99, d2 = 99, id = 0, top = 0
      for (let j = Math.floor(b / 6) - 1; j <= Math.floor(b / 6) + 1; j++) for (let i = Math.floor(a / 9) - 1; i <= Math.floor(a / 9) + 1; i++) { const k = i * 13 + j * 37 + back2, u = (i + 0.15 + chance(k) * 0.7) * 9, v = (j + 0.15 + chance(k + 3) * 0.7) * 6, q = Math.hypot((a - u) * 0.75, b - v); if (q < d1) { d2 = d1; d1 = q; id = k; top = b - v } else if (q < d2) d2 = q }
      if (d2 - d1 < 1) return hot(a, b) ? ember[Math.floor(chance(Math.round(a * 0.3) + Math.round(b * 0.5) + step * 7) * 3)] : lit(night, t)
      const f = lit(stone, t * (0.78 + chance(id + 1) * 0.35) * (1 - b * 0.006)); return top < -1 ? lit(f, 1.25) : top > 1.5 ? lit(f, 0.75) : f
    }
    // A wing: the great bar arches from its low far end to a hook over the head, and what is left of the skin hangs from it in strings.
    const wing = (bx: number, u: number, t: number, at: Pt[], low: Pt[], holes: [number, number, number, number][]) => {
      const c = curve(at, 24), L = low.map(([x, y]): Pt => [bx + u * x, y])
      before(p, q => {
        const rim: Pt[] = c.slice(0, Math.round(c.length * 0.68)).map(([x, y]) => [bx + u * x, y]); rim.push(...L)
        q.poly(rim, (x, y) => { const k = (Math.round(u * (x - bx) * 0.9 - y * 0.45) + 600) % 7, g = Math.max(0, Math.min(1, (y - 25) / 60)); return lit(mix(k < 2 ? night : k < 4 ? rust : rot, hex('#3f5226'), g * 0.7), t) })
        for (const [x, y, rx, ry] of holes) for (let k = 0; k < 3; k++) { const a = x + (chance(x + k) - 0.5) * rx * 2, b = y + (k - 1) * ry * 0.95; q.ellipse(bx + u * a, b + w * 0.5, rx * (0.6 + chance(y + k) * 0.5), ry * 0.75, (_x, v) => lit(v + chance(Math.floor(_x / 3)) * 9 < 46 ? hex('#8fd0b0') : chance(Math.floor(_x / 2) * 7 + Math.floor(v / 3)) < 0.12 ? hex('#8fbf70') : moon, t)) }
        // Strings across the holes.
        for (let i = 0; i < 9; i++) { const a = c[Math.round(c.length * (0.08 + i * 0.065))], b = L[Math.min(L.length - 1, 1 + i)]; for (const [x, y] of curve([[bx + u * a[0], a[1]], [(bx + u * a[0] + b[0]) / 2 + u * (i % 2 ? 3 : -2), (a[1] + b[1]) / 2], b], 40)) q.rect(Math.round(x), Math.round(y), 2, 1, lit(i % 2 ? night : rust, t)) }
      })
      before(p, q => { c.forEach(([x, y], i) => { const k = i / (c.length - 1), r = k < 0.65 ? 1.4 + k * 3.6 : Math.max(0.8, 3.8 - (k - 0.65) * 9); q.ellipse(bx + u * x, y, r, r, lit(steel, t)) }); c.forEach(([x, y], i) => { const k = i / (c.length - 1); if (k < 0.85) { q.rect(bx + u * x - 0.5, y - (k < 0.65 ? 0.6 + k * 2.6 : 2), 2, 1, lit(edge, t)); q.rect(bx + u * x - 0.5, y + (k < 0.65 ? k * 3 : 1.2), 2, 1, lit(night, t)) } }) })
    }
    const arch = (k: number): Pt[] => [[54 - k, 66 + w * 2.2], [51, 42 + w * 1.7], [41, 21 + w], [27, 8 + w * 0.6], [13, 6 + w * 0.3], [6, 12 + w * 0.2], [9, 17 + w * 0.2], [13, 14 + w * 0.2]]
    const fringe: Pt[] = [[50, 78 + w], [47, 72 + w], [44, 90 + w * 0.6], [40, 77], [36, 94], [31, 78], [27, 90], [23, 74], [18, 82], [13, 66], [12, 46], [18, 36], [23, 22]]
    const holes: [number, number, number, number][] = [[43, 48, 4, 7], [34, 38, 4, 8], [35, 62, 4, 7], [25, 50, 3, 7], [44, 65, 2.5, 5], [26, 68, 2.5, 5], [27, 28, 3, 5]]
    const tails = (x: number, r: number, t = 1) => before(p, q => { const n = 6; for (let i = 0; i < n; i++) { const a = x - r + (2 * r * (i + 0.5)) / n, l = [84, 93, 88, 97, 90, 82][i]; rope(q, [[a, 62 + d], [a + (i - 2.5) * 0.8 + w * 0.3, 74], [a + (i - 2.5) * 1.6 - w * 0.8, l]], 6, 1, k => lit(mix(stone, k > 0.5 ? hex('#4f6a34') : rot, Math.min(1, k * 1.3)), t * (i % 2 ? 0.72 : 1))) } })
    const chain = (q: Pixels, a: Pt, b: Pt, sag: number) => { const n = Math.ceil((Math.hypot(b[0] - a[0], b[1] - a[1]) + Math.abs(sag)) / 1.4); for (let i = 0; i <= n; i++) { const t = i / n, x = a[0] + (b[0] - a[0]) * t, y = a[1] + (b[1] - a[1]) * t + Math.sin(t * Math.PI) * sag; if (i % 2) q.rect(x, y, 1, 1, night); else q.rect(x - 0.5, y, 2, 2, hex('#a8a08c')) } }
    const slabAt = (q: Pixels, x: number, y: number, a: number) => { const u = Math.cos(a), v = Math.sin(a); bar(q, [x, y], [x + u * 8, y + v * 8], 3.6, hex('#16181e'), 4.4); q.line(x - v * -1.4, y - u * 1.4, x + u * 7 + v * 1.4, y + v * 7 - u * 1.4, hex('#6f7f74')) }
    const hot = (a: number, b: number) => b > -9 && b < 14 && Math.abs(b - Math.sin(a * 0.35) * 3 - 1) < 8.5
    if (side) {
      const x = 64, hx = 84, hy = 36 + d
      wing(x + 4, -1, 0.66, arch(4).map(([a, b]): Pt => [a * 0.72 - 8, b + 1]), fringe.map(([a, b]): Pt => [a * 0.7 - 6, b * 0.92]), holes.map(([a, b, c, f]) => [a * 0.7 - 5, b, c * 0.7, f]))
      tails(x - 2, 11)
      before(p, q => q.poly(curve([[x - 15, 44 + d], [x - 8, 36 + d], [x + 4, 35 + d], [x + 15, 41 + d], [x + 15, 52 + d], [x + 8, 66 + d], [x - 2, 82 + d], [x - 10, 68 + d], [x - 16, 55 + d], [x - 15, 44 + d]]), rock(x, 50 + d, hot)))
      before(p, q => limb(q, [[x + 6, 42 + d], [hx - 4, hy + 2]], 12, rock(x + 3, 40 + d, () => false, 0.85), 10))
      before(p, q => { for (const [u, v, a] of [[-8, -3, -2.95], [-7, -6, -2.5], [-4, -8, -2.05], [0, -9, -1.6], [4, -8, -1.15]] as [number, number, number][]) slabAt(q, hx + u, hy + v, a) })
      before(p, q => {
        q.poly([[hx - 8, hy - 4], [hx - 3, hy - 9], [hx + 5, hy - 8], [hx + 9, hy - 3], [hx + 13, hy + 1], [hx + 11, hy + 3], [hx + 5, hy + 3], [hx + 11, hy + 7 + d], [hx + 8, hy + 10 + d], [hx, hy + 9], [hx - 7, hy + 4]], ball(stone, hx, hy, 11, 10)); q.poly([[hx + 4, hy + 3], [hx + 11, hy + 3], [hx + 10, hy + 7 + d]], night); q.rect(hx + 6, hy + 3, 1, 2, horn); q.rect(hx + 9, hy + 3, 1, 2, horn); q.rect(hx + 8, hy + 5 + d, 1, 2, horn)
        q.line(hx + 2, hy - 5, hx + 9, hy - 2, night, 2); q.rect(hx + 5, hy - 2, 4, 2, hex('#ff9a3c')); q.rect(hx + 6, hy - 2, 1, 1, hex('#fff0a0')); q.rect(hx + 11, hy, 1, 1, night)
      })
      before(p, q => { chain(q, [hx - 7, hy - 6], [hx + 8, hy - 5], 1); chain(q, [hx - 3, hy + 8], [x + 12, 50 + d], 5) })
      before(p, q => rope(q, [[hx - 5, hy - 2], [hx - 10, hy + 4], [hx - 7, hy + 11], [hx, hy + 13], [hx + 5, hy + 8]], 5, 1, (_t, i) => (i % 7 < 2 ? lit(horn, 0.65) : i > 30 ? night : horn)))
      wing(x - 3, -1, 1, arch(0).map(([a, b]): Pt => [a * 1.02 - 2, b + 1]), fringe.map(([a, b]): Pt => [a - 4, b]), holes.map(([a, b, c, f]) => [a - 3, b, c, f])); return
    }
    const hx = cx, hy = 33 + d
    const bulk = () => { tails(cx, 15); before(p, q => q.poly(curve([[cx - 20, 44 + d], [cx - 14, 37 + d], [cx, 39 + d], [cx + 14, 37 + d], [cx + 20, 44 + d], [cx + 17, 56 + d], [cx + 11, 66 + d], [cx + 5, 76 + d], [cx, 84 + d], [cx - 5, 76 + d], [cx - 11, 66 + d], [cx - 17, 56 + d], [cx - 20, 44 + d]]), rock(cx, 52 + d, back ? (a, b) => hot(a, b) && Math.abs(a) < 7 : hot, 1, back ? 50 : 0))) }
    const wings = () => { for (const u of [-1, 1]) wing(cx, u, u > 0 ? 0.9 : 1, arch(0), fringe, holes) }
    const crest = () => before(p, q => { for (const a of [-2.5, -2.03, -1.57, -1.1, -0.63]) slabAt(q, hx + Math.cos(a) * 7, hy - 2 + Math.sin(a) * 7, a) })
    const horns = () => { for (const u of [-1, 1]) before(p, q => rope(q, on(hx, u, [[10, hy + 1], [15, hy + 3], [20, hy - 1], [19, hy - 9]]), 6.5, 1, (t, i) => (t > 0.8 ? night : i % 7 < 2 ? lit(horn, 0.65) : horn))) }
    if (back) { bulk(); wings(); before(p, q => limb(q, [[hx, hy + 4], [cx, 46 + d]], 13, rock(cx, 44 + d, () => false, 0.9), 18)); crest(); before(p, q => q.ellipse(hx, hy, 8.5, 9, ball(stone, hx, hy, 9, 9))); before(p, q => { chain(q, [hx - 8, hy], [hx + 8, hy], 4); chain(q, [hx - 9, hy + 9], [hx + 9, hy + 9], 5) }); horns(); before(p, q => { for (const v of [-7, -1, 5]) slabAt(q, hx - 0.5, hy + v + 5, -1.57) }); return }
    wings(); bulk(); crest()
    before(p, q => {
      q.poly([[hx - 8, hy - 5], [hx - 4, hy - 9], [hx + 4, hy - 9], [hx + 8, hy - 5], [hx + 8, hy + 3], [hx + 5, hy + 11 + d], [hx - 5, hy + 11 + d], [hx - 8, hy + 3]], ball(stone, hx, hy, 10, 11)); q.poly([[hx - 5, hy + 4], [hx + 5, hy + 4], [hx + 4, hy + 9 + d], [hx - 4, hy + 9 + d]], night); for (const u of [-4, -1, 2]) { q.rect(hx + u, hy + 4, 2, 2, horn); q.rect(hx + u + 1, hy + 8 + d, 1, 1, horn) }
      for (const u of [-1, 1]) { const l = u < 0 ? hx - 6 : hx + 2; q.rect(l, hy - 2, 4, 3, night); q.rect(l + (u < 0 ? 1 : 0), hy - 1, 3, 2, hex('#ff9a3c')); q.rect(l + (u < 0 ? 2 : 1), hy - 1, 1, 1, hex('#fff0a0')); q.line(hx + u * 7, hy - 4, hx + u * 2, hy - 3, night, 1) } q.rect(hx - 1, hy, 2, 3, lit(stone, 1.3))
    })
    before(p, q => { chain(q, [hx - 8, hy - 7], [hx + 7, hy - 7], 2); chain(q, [hx - 8, hy + 6], [hx - 15, 52 + d], 3); chain(q, [hx + 8, hy + 6], [hx + 15, 52 + d], 3) }); horns()
  } },

  /** The king of the scarecrows: a great rotten yellow-green pumpkin with a crooked stem, row upon row of hollow eyes and a jaw in rags, hung before a torn old shirt on a body of branches bound with straw, all spikes and black curling roots, with a shrunken head on a string. */
  reaperKing: { w: 120, h: 104, body: 44, paint(p, view, step) {
    const s = legs(step), d = sink(step), w = [0, 1.5, 0, -1.5][step % 4], foot = 102, back = view === 'back', side = view === 'side', cx = 60
    const gourd = hex('#b4b43c'), high = hex('#e4e07c'), moss = hex('#6a7a2c'), wood = hex('#8a7a48'), straw = hex('#d6c47a'), bark = hex('#4a4230'), black = hex('#1c2422'), rag = hex('#c2cc98'), dim = hex('#7f9268')
    /** A branch, and one bound round and round with straw. */
    const branch = (q: Pixels, at: Pt[], a: number, b: number, t = 1) => { const c = curve(at); c.forEach(([x, y], i) => { const k = i / (c.length - 1), r = Math.max(0.7, (a + (b - a) * k) / 2); q.ellipse(x, y, r, r, lit(bark, t * 1.25)) }); c.forEach(([x, y], i) => { const k = i / (c.length - 1), r = (a + (b - a) * k) / 2; if (r > 1) { q.rect(x - r * 0.5, y - r * 0.5, Math.max(1, r), 1, lit(wood, t)); if (i % 11 === 4) q.rect(x, y, 1, 2, lit(bark, t * 0.6)) } }) }
    const bound = (q: Pixels, at: Pt[], a: number, b: number, t = 1) => { rope(q, at, a, b, (_k, i) => lit(i % 6 < 1 ? bark : i % 6 < 3 ? wood : i % 12 < 6 ? straw : lit(straw, 0.84), t)); const c = curve(at); for (let i = 9; i < c.length - 4; i += 17) q.line(c[i][0], c[i][1], c[i][0] + (i % 2 ? 6 : -6), c[i][1] + 3, lit(straw, t)) }
    const curls = (x: number, y: number, list: [number, number, number][]) => before(p, q => { for (const [u, l, k] of list) rope(q, [[x + u * 0.4, y], [x + u, y + l * 0.55], [x + u + k * 3 + w * 0.6, y + l], [x + u + k * 7 + w, y + l - 3], [x + u + k * 5 + w, y + l - 6]], 3, 1, black) })
    const spike = (q: Pixels, a: Pt, b: Pt, n = 4) => { bar(q, a, b, n, lit(bark, 1.3), 0.8); q.line(a[0], a[1], b[0], b[1], wood) }
    const hole = (q: Pixels, x: number, y: number, rx: number, ry: number, glint = false) => { q.ellipse(x, y, rx + 1, ry + 1, moss); q.ellipse(x, y + 0.4, rx, ry, hex('#20220f')); q.rect(x - 0.5, y - ry - 1, 1, 2, hex('#20220f')); q.rect(x - rx * 0.6, y - ry - 1, rx * 1.4, 1, high); if (glint) q.rect(x - 0.5, y - 0.5, 2, 2, hex('#fff08a')) }
    // The head, wherever it hangs: a wide ribbed cap with points at its brim.
    const cap = (q: Pixels, x: number, y: number, r: number, l: number) => q.poly(curve([[x - l, y + 2], [x - l * 0.86, y - 7], [x - l * 0.45, y - 14], [x, y - 16], [x + r * 0.5, y - 14], [x + r * 0.85, y - 7], [x + r, y + 3]]).concat([[x + r * 0.84, y + 6], [x + r * 0.7, y + 12], [x - l * 0.7, y + 12], [x - l * 0.84, y + 6]]), (u, v) => { const k = (u - x) / (u < x ? l : r), rib = Math.abs(Math.sin(Math.asin(Math.max(-1, Math.min(1, k * 0.95))) * 4.5)); return v < y - 11 + Math.abs(k) * 8 && rib > 0.35 ? high : rib < 0.2 ? moss : v > y + 7 || k > 0.72 ? lit(gourd, 0.78) : gourd })
    const stem = (q: Pixels, x: number, y: number, k: number) => { rope(q, [[x, y], [x + k, y - 7], [x + k * 5, y - 13], [x + k * 13 + w * 0.5, y - 14]], 8, 4, (_t, i) => (i % 5 < 2 ? moss : gourd)); rope(q, [[x - k * 2, y - 1], [x - k * 10, y - 9], [x - k * 17, y - 7], [x - k * 15, y - 3]], 2, 1, bark) }
    const shrunken = (x: number, y: number) => { p.line(x, y, x + w * 1.5, y + 9, straw); before(p, q => { q.ellipse(x + w * 1.5, y + 13, 4, 4.5, ball(hex('#8d8a58'), x, y + 13, 4, 5)); q.rect(x + w * 1.5 - 3, y + 12, 2, 2, INK); q.rect(x + w * 1.5 + 1, y + 12, 2, 2, INK); q.rect(x + w * 1.5 - 1, y + 16, 3, 1, INK) }) }
    const shirt = (x: number, r: number, t = 1, holes = true) => {
      before(p, q => { for (let i = 0; i < 9; i++) q.poly([[x - r + i * r * 0.22, 40 + d], [x - r + i * r * 0.22 + 5, 40 + d], [x - r - 2 + i * r * 0.26 - (i < 4 ? 6 : -4), 76 + (i % 3) * 4 + w]], i % 2 ? black : bark) })
      before(p, q => { const at: Pt[] = [[x - r, 36 + d], [x - r * 0.4, 33 + d], [x + r * 0.4, 33 + d], [x + r, 36 + d], [x + r * 0.85, 50 + d]], n = 5; for (let i = 0; i <= n; i++) { const a = x + r * 1.02 - (2.04 * r * i) / n; at.push([a + w * 0.6, [78, 70, 83, 72, 80, 74][i]]); if (i < n) at.push([a - r / n + w * 0.4, 65 + (i % 2) * 4]) } at.push([x - r * 0.85, 50 + d]); q.poly(at, (u, v) => lit((Math.round(u * 1.2 + Math.sin(v * 0.3) * 2) + 90) % 7 < 2 ? dim : rag, t)) })
      if (holes) for (const [u, v, a, b] of [[-0.5, 48, 2, 4], [0.35, 54, 3, 4], [-0.15, 62, 2.5, 4], [0.6, 65, 2, 3]] as [number, number, number, number][]) p.ellipse(x + u * r, v + d, a, b, hex('#2a3020'))
      for (let i = 0; i < 4; i++) p.line(x - r * 0.5 + i * 2, 42 + d + i * 8, x + r * 0.5 - i, 45 + d + i * 7, bark)
    }
    if (side) {
      const x = 50, hx = 86, hy = 33 + d
      // The far side of him: an arm and a leg in the dark.
      before(p, q => { branch(q, [[x + 2, 38 + d], [x + 14, 30 + d], [x + 26, 46 + d], [x + 30 + s * 2, 66]], 5, 3, 0.62); branch(q, [[x + 30 + s * 2, 66], [x + 25 + s * 2, 74], [x + 31 + s * 2, 80]], 2.5, 1, 0.62); branch(q, [[x + 30 + s * 2, 66], [x + 35 + s * 2, 72], [x + 37 + s * 2, 79]], 2.5, 1, 0.62) })
      before(p, q => { bound(q, [[x, 74 + d], [x - 8 + s * 2, 84 + d], [x - 4 + s * 9, foot - 3 - (s > 0 ? 3 : 0)]], 7, 4, 0.66); branch(q, [[x - 5 + s * 9, foot - 2 - (s > 0 ? 3 : 0)], [x + 6 + s * 9, foot - 1 - (s > 0 ? 3 : 0)]], 4, 1, 0.66) })
      curls(x + 8, 74, [[2, 20, 1], [7, 23, 1], [-3, 22, -1]])
      before(p, q => { for (const [a, b] of [[[x - 6, 36], [x - 16, 14]], [[x, 34], [x - 4, 11]], [[x + 8, 34], [x + 9, 15]], [[x + 12, 38], [x + 22, 22]]] as [Pt, Pt][]) spike(q, [a[0], a[1] + d], [b[0], b[1] + d]); rope(q, [[x + 4, 32 + d], [x + 8, 12 + d], [x + 20, 7 + d], [x + 24, 14 + d]], 2.4, 1, bark) })
      shirt(x, 14)
      before(p, q => bound(q, [[x + 8, 42 + d], [x + 18, 41 + d], [hx - 12, hy + 4]], 6, 5))
      before(p, q => bound(q, [[x - 2, 72 + d], [x + 12 - s * 2, 74 + d], [x + 19 - s * 6, 86 + d * 0.5], [x + 22 - s * 9, foot - 4 - (s < 0 ? 3 : 0)]], 10, 5)); before(p, q => { const f = foot - 2 - (s < 0 ? 3 : 0), a = x + 21 - s * 9; for (const u of [14, 9, -6]) branch(q, [[a, f - 1], [a + u * 0.6, f - 3], [a + u, f]], 4, 1) })
      before(p, q => { q.poly([[hx - 15, hy + 8], [hx + 15, hy + 8], [hx + 17, hy + 17], [hx + 9, hy + 21 + d], [hx + 3, hy + 29 + d], [hx - 7, hy + 26 + d], [hx - 5, hy + 20], [hx - 13, hy + 18]], (u, v) => ((Math.round(u * 0.8 + v) + 90) % 6 < 2 ? moss : lit(gourd, 0.85))); for (const u of [-12, -6, 9]) q.line(hx + u, hy + 16, hx + u - 1 + w * 0.5, hy + 28 + (u % 4) * 2, moss) })
      for (const [u, v] of [[-9, 14], [-3, 15], [3, 15], [9, 14], [0, 21], [14, 13]] as Pt[]) p.ellipse(hx + u, hy + v + 1 + (v > 18 ? d : 0), 2, 3.4, hex('#20220f'))
      before(p, q => { stem(q, hx + 3, hy - 12, 1); q.poly([[hx + 18, hy - 4], [hx + 31, hy - 3], [hx + 25, hy + 3], [hx + 29, hy + 8], [hx + 18, hy + 7]], gourd); q.poly([[hx - 16, hy - 6], [hx - 29, hy - 10], [hx - 23, hy - 1], [hx - 16, hy + 2]], gourd); cap(q, hx, hy, 26, 24) })
      for (const [u, v, a, b] of [[-14, -2, 2, 3.5], [-6, -3, 2.6, 4.4], [3, -3, 2.6, 4.4], [12, -2, 2.4, 4], [19, 0, 2, 3], [-12, 7, 2, 2.4], [-5, 8, 2, 2.6], [2, 8, 2, 2.6], [9, 8, 2, 2.6], [15, 7, 2, 2.2]]) hole(p, hx + u, hy + v, a, b, v < 0 && Math.round(u / 9) + 1 === step)
      shrunken(hx - 14, hy + 14)
      const ex = 18, ey = 37 + d
      before(p, q => { branch(q, [[x + 4, 34 + d], [x - 12, 33 + d], [ex, ey]], 7, 6); branch(q, [[ex + 4, ey], [ex - 6, ey + 6], [ex - 15, ey + 10]], 4, 1); spike(q, [ex, ey + 2], [ex - 1, 10 + d], 5); spike(q, [ex + 14, ey - 3], [ex + 8, 17 + d]) })
      curls(ex, 58, [[-4, 17, -1], [2, 22, 1], [7, 14, 1]])
      before(p, q => bound(q, [[ex, ey], [ex - 2, ey + 12], [ex, 60]], 7, 10)); before(p, q => { branch(q, [[ex - 2, 62], [ex - 8, 74], [ex - 5 + s * 2, 88], [ex + 7 + s * 3, 97], [ex + 20 + s * 4, 96]], 6, 2.5); branch(q, [[ex + 3, 61], [ex + 14, 67], [ex + 18 + w, 76], [ex + 12 + w, 81]], 3.5, 1); branch(q, [[ex + 7 + s * 3, 97], [ex + 13 + s * 3, 101]], 2.5, 1) }); return
    }
    const hx = cx, hy = 35 + d
    const head = () => before(p, q => { stem(q, hx, hy - 12, back ? -1 : 1); for (const u of [-1, 1]) q.poly([[hx + u * 24, hy - 4], [hx + u * 37, hy - 5 + w * 0.3], [hx + u * 31, hy + 2], [hx + u * 35, hy + 7], [hx + u * 24, hy + 7]], gourd); cap(q, hx, hy, 31, 31) })
    const poles = () => before(p, q => { for (const u of [-1, 1]) { spike(q, [cx + u * 14, 38 + d], [cx + u * 32, 13 + d]); spike(q, [cx + u * 16, 38 + d], [cx + u * 24, 19 + d]) } })
    const limbs = () => { for (const u of [-1, 1]) {
      const t = u * (back ? -1 : 1) > 0 ? 0.88 : 1, f = foot - 2 - (u * s > 0 ? 3 : 0), ex = cx + u * 41, ey = 42 + d
      curls(cx + u * 9, 78, [[u * 1, 18, -u], [u * -3, 15, u]])
      before(p, q => { bound(q, [[cx + u * 5, 72 + d], [cx + u * 17, 80 + d], [cx + u * 15, f - 3]], 9, 5, t); for (const k of [u * 12, u * 5, -u * 7]) branch(q, [[cx + u * 15, f - 2], [cx + u * 15 + k * 0.6, f - 3], [cx + u * 15 + k, f]], 4, 1, t) })
      before(p, q => { branch(q, [[cx + u * 8, 40 + d], [cx + u * 24, 42 + d], [ex, ey]], 6, 6, t); spike(q, [ex, ey + 2], [ex + u * 2, 15 + d], 5); branch(q, [[ex, ey], [ex + u * 7, ey + 1], [ex + u * 14, ey - 3]], 4, 1, t); spike(q, [cx + u * 32, ey], [cx + u * 34, 28 + d]) })
      curls(ex, 60, [[u * 4, 15, u], [-u * 2, 20, -u], [u * 1, 22, u]])
      before(p, q => bound(q, [[ex, ey], [ex + u * 2, ey + 11], [ex, 62 - u * s]], 7, 10, t)); before(p, q => { const y = 64 - u * s; branch(q, [[ex + u, y], [ex + u * 7, y + 12], [ex + u * 3, y + 25], [ex - u * 8, y + 31], [ex - u * 14, y + 27]], 5.5, 1.5, t); branch(q, [[ex - u * 2, y], [ex - u * 9, y + 7], [ex - u * 10, y + 15], [ex - u * 5, y + 17]], 3.5, 1, t) })
    } }
    poles()
    if (back) { head(); limbs(); shirt(cx, 17, 0.94); return }
    limbs(); shirt(cx, 17, 1, false)
    before(p, q => { q.poly([[hx - 20, hy + 8], [hx + 20, hy + 8], [hx + 19, hy + 17], [hx + 14, hy + 24], [hx + 11, hy + 22], [hx + 9, hy + 28 + d], [hx + 4, hy + 33 + d], [hx + 1, hy + 30 + d], [hx - 3, hy + 34 + d], [hx - 8, hy + 27 + d], [hx - 12, hy + 21], [hx - 15, hy + 25], [hx - 19, hy + 18]], (u, v) => ((Math.round(u * 0.8 + v) + 90) % 6 < 2 ? moss : lit(gourd, 0.85))); for (const u of [-16, -11, 11, 16]) q.line(hx + u, hy + 17, hx + u + w * 0.5, hy + 29 + (u % 3) * 2, moss) })
    for (const [i, [u, v]] of ([[-15, 15], [-9, 17], [-3, 17], [3, 18], [9, 16], [15, 15], [-6, 24], [0, 26], [6, 23]] as Pt[]).entries()) p.ellipse(hx + u, hy + v + (v > 18 ? d : 0), 1.6 + (i % 3) * 0.5, 3 + (i % 2), hex('#20220f'))
    head()
    for (const [u, v, a, b] of [[-22, 0, 2, 3], [-13, -2, 3, 4], [-4.5, -3, 3, 4.6], [4.5, -3, 3, 4.6], [13, -2, 3, 4], [22, 0, 2, 3], [-18, 8, 2, 2.2], [-11, 8.5, 2.3, 2.6], [-4, 9, 2.3, 2.6], [4, 9, 2.3, 2.6], [11, 8.5, 2.3, 2.6], [18, 8, 2, 2.2]]) hole(p, hx + u, hy + v, a, b, v < 0 && Math.round((u + 13) / 8.7) === step)
    shrunken(hx + 17, hy + 15)
  } },

  /** Great white swans at sundown: long necks stretched out, heads dark as soot, and wings that are feathers at the shoulder and a marbled rose-colored cloud at the end. One leads, and another keeps it company. */
  swansOfBrynArgoll: { w: 140, h: 98, body: 46, flies: true, glow: 0.1, paint(p, view, step) {
    const beat = [0, 1, 0.15, -1][step % 4], d = [0, 1, 0, -1][step % 4], back = view === 'back', side = view === 'side', cx = 70
    const white = hex('#fff4ea'), cream = hex('#f3d6c6'), pink = hex('#f2a890'), salmon = hex('#d9705f'), dusk = hex('#a8485a'), soot = hex('#2a2026'), ash = hex('#8c7270')
    // A wing: from every place along its arm a wisp, white where it begins, and waved and red where it ends.
    const wing = (q: Pixels, arm: Pt[], wisps: Pt[], t = 1, n = 34) => {
      const a = curve(arm, 20), b = curve(wisps, 20)
      for (let i = 0; i < n; i++) {
        const g = i / (n - 1), [x0, y0] = a[Math.round(g * (a.length - 1))], [vx, vy] = b[Math.round(g * (b.length - 1))], L = Math.hypot(vx, vy), k = 0.82 + chance(i * 3) * 0.26, nx = -vy / L, ny = vx / L
        for (let j = 0; j <= L * k; j += 0.5) { const h = j / L, wave = Math.sin(h * 10 + i * 0.55 - step * 1.57) * 1.8 * Math.max(0, h - 0.3) * 1.6, r = h < 0.45 ? 1.7 : 1.7 * (1.25 - h * 0.75), band = Math.sin(h * 13 + i * 0.9 - step * 1.57)
          const c = h > 0.1 && h < 0.3 && (i * 3 + Math.round(h * 44)) % 9 === 0 ? cream : h < 0.28 ? white : h < 0.42 ? (i % 3 ? white : cream) : h < 0.56 ? (i % 3 ? cream : pink) : h < 0.8 ? (band > 0.35 ? cream : band < -0.45 ? salmon : pink) : band > 0.5 ? pink : i % 3 ? salmon : dusk
          for (let v = -r; v <= r; v += 0.5) q.set(x0 + (vx * j) / L + nx * (v + wave), y0 + (vy * j) / L + ny * (v + wave), lit(c, t)) }
      }
      for (const [x, y] of a) { q.rect(x - 1, y - 1, 2.5, 2.5, lit(white, t)) }
    }
    const plume = (_x: number, y0: number, r: number): Fill => (x, y) => { const k = (y - y0) / r; return k > 0.55 ? hex('#c99a90') : k > 0.15 ? cream : (Math.round(x * 0.7 + y) + 300) % 9 === 0 ? cream : white }
    /** A neck from the breast to the head, going dark toward its end. */
    const neck = (q: Pixels, at: Pt[], a: number, b: number) => rope(q, at, a, b, t => (t > 0.86 ? soot : t > 0.72 ? ash : t > 0.55 ? cream : white))
    const profile = (q: Pixels, x: number, y: number, k = 1, u = 1) => { q.ellipse(x, y, 4.6 * k, 3.6 * k, soot); q.poly([[x + u * 2 * k, y - 3 * k], [x + u * 6 * k, y - k], [x + u * 11 * k, y + 5 * k], [x + u * 8 * k, y + 5 * k], [x + u * k, y + 3 * k]], x0 => ((x0 - x) * u > 6 * k ? hex('#54434a') : soot)); if (k > 0.7) { q.rect(x + (u > 0 ? 1 : -2), y - 1.5, 2, 2, WHITE); q.rect(x + (u > 0 ? 2 : -2), y - 1, 1, 1, INK) } }
    /** The other one, farther off. */
    const friend = (x: number, y: number, u: number) => { const f = -beat
      before(p, q => wing(q, [[x + u * 1, y - 1], [x - u * 3, y - 5 - f * 3], [x - u * 8, y - 7 - f * 4]], [[-u * 9, 1], [-u * 12, 2], [-u * 9, 3]], 0.82, 12))
      before(p, q => { q.ellipse(x, y, 7, 3.6, plume(x, y, 4)); rope(q, [[x + u * 5, y - 1], [x + u * 11, y - 3], [x + u * 17, y - 3]], 3.4, 2, t => (t > 0.7 ? soot : t > 0.5 ? ash : white)); profile(q, x + u * 18, y - 3, 0.5, u) })
      before(p, q => wing(q, [[x + u * 2, y], [x - u * 2, y + 3 - f * 3], [x - u * 7, y + 6 - f * 4]], [[-u * 11, 1], [-u * 14, 3], [-u * 10, 5]], 1, 12)) }
    if (side) {
      const x = 75, y = 50 + d
      friend(23, 17 - d, 1)
      before(p, q => wing(q, [[x + 10, y - 6], [x + 8, y - 18 - beat * 4], [x + 3, y - 32 - beat * 8]], [[-22, 6], [-31, 3], [-24, 5]], 0.84))
      before(p, q => { q.poly([[x - 16, y - 3], [x - 33, y - 1 + d], [x - 30, y + 4 + d], [x - 35, y + 7 + d], [x - 14, y + 7]], (u, v) => ((Math.round(v * 1.5 - u * 0.2) + 90) % 4 < 1 ? pink : cream)); q.poly(curve([[x - 20, y + 1], [x - 10, y - 8], [x + 6, y - 9], [x + 19, y - 4], [x + 18, y + 5], [x + 6, y + 10], [x - 10, y + 8], [x - 20, y + 1]]), plume(x, y, 10)) })
      before(p, q => { neck(q, [[x + 13, y - 1], [x + 27, y - 5], [x + 40, y - 9 - d], [x + 50, y - 8 - d]], 11, 5); profile(q, x + 51, y - 8 - d) })
      before(p, q => wing(q, [[x + 12, y - 2], [x + 8, y + 11 - beat * 4], [x - 6, y + 25 - beat * 7]], [[-26, 8], [-42, 13 + beat * 3], [-36, 20 + beat * 6]])); return
    }
    const y = 63 + d, e = back ? -1 : 1
    const wings = () => { for (const u of [-1, 1]) before(p, q => wing(q, [[cx + u * 6, y - 4], [cx + u * 20, y - 17 - beat * 3], [cx + u * 37, y - 16 - beat * 8], [cx + u * 53, y - 6 - beat * 13]], [[u * 1, 32], [u * 3, 44], [u * 8, 44 + beat * 4], [u * 12, 22 + beat * 6]], u * e > 0 ? 0.94 : 1, 46)) }
    friend(cx - e * 48, 16 - d, e)
    if (back) {
      before(p, q => { neck(q, [[cx, y - 6], [cx - 3, y - 18], [cx + 2, y - 28], [cx, y - 36]], 10, 6); q.ellipse(cx, y - 37, 4.6, 4.8, soot) }); wings()
      before(p, q => { q.poly([[cx - 7, y + 6], [cx + 7, y + 6], [cx + 10, y + 27], [cx + 5, y + 24], [cx, y + 30], [cx - 5, y + 24], [cx - 10, y + 27]], u => ((Math.round(u) + 90) % 4 < 1 ? pink : cream)); q.ellipse(cx, y + 2, 11, 13, plume(cx, y + 2, 13)) }); return
    }
    wings(); before(p, q => { for (const u of [-1, 0, 1]) petal(q, cx + u * 3, y + 8, Math.PI / 2 - u * 0.25, 20, 7, cream, pink) })
    before(p, q => q.ellipse(cx, y + 2, 12, 13, plume(cx, y + 2, 13)))
    before(p, q => neck(q, [[cx, y + 3], [cx + 4, y - 9], [cx - 3, y - 20], [cx, y - 32]], 12, 7))
    before(p, q => { q.ellipse(cx, y - 34, 5.6, 5.4, soot); q.poly([[cx - 3, y - 33], [cx + 3, y - 33], [cx + 2, y - 24], [cx, y - 22], [cx - 2, y - 24]], u => (u < cx ? hex('#6a565c') : hex('#54434a'))); for (const u of [-5, 3]) { q.rect(cx + u, y - 36, 2, 3, WHITE); q.rect(cx + u + (u < 0 ? 1 : 0), y - 35, 1, 2, INK) } })
  } },
} satisfies Record<string, Beast>
