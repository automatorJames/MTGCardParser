import { type Fill, hex, lit, mix, Pixels, type RGB } from '../pixels.ts'
import { type Beast, GOLD, INK, legs, sink, WHITE } from './tools.ts'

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
/** A horn, beak or tentacle along a curve, from one thickness to another. */
const rope = (p: Pixels, at: Pt[], wide: number, end: number, f: RGB | ((t: number, i: number) => RGB)) => { const c = curve(at); c.forEach(([x, y], i) => { const t = i / (c.length - 1), r = Math.max(0.6, (wide + (end - wide) * t) / 2); p.ellipse(x, y, r, r, typeof f === 'function' ? f(t, i) : f) }) }
const between = (a: Pt, b: Pt, t: number): Pt => [a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t]

// What the eternal gods have in common: blue-black lazotep over their bones, and old gold.
const LAZ = hex('#363b8a'), DEEP = hex('#1f2150'), SHEEN = hex('#7c86e6'), BRASS = hex('#a06c1e'), PALE = hex('#ffe9a0'), VIOLET = hex('#b98cff')
/** Ribs: bands that catch the light on their upper edge. */
const ribs = (cx: number, top: number, wide: number, gap = 4): Fill => (x, y) => { const u = (x + 0.5 - cx) / wide, k = (((y - top + Math.abs(u) * 3) % gap) + gap) % gap; return Math.abs(u) < 0.14 ? LAZ : k < 1 ? DEEP : k < 2 && u < 0.3 ? SHEEN : u > 0.45 ? lit(LAZ, 0.75) : LAZ }
/** An arm of bone and lazotep with a gold bracer before the hand. */
const bone = (q: Pixels, at: Pt[], wide: number, t: number, from = 0.25) => { const n = at.length - 1; limb(q, at, wide, (x, y) => lit((x + y) % 4 < 1 ? SHEEN : LAZ, t), wide - 0.5); bar(q, between(at[n - 1], at[n], from), between(at[n - 1], at[n], 0.84), wide + 1, (x, y) => lit((x - y + 90) % 4 < 1 ? BRASS : GOLD, t), wide + 0.4) }

export const WAROFTHESPARK = {
  /** The cat goddess come back dead: a skull of blue-black with violet sparks for eyes under gold ears, one of them in pieces; bare ribs over a wasp waist, a violet skirt with gold chevrons that ends in mist, and the great gold bow always drawn on something up there. */
  godEternalOketra: { w: 82, h: 88, body: 46, glow: 0.08, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, s = legs(step), d = sink(step), cx = side ? 36 : back ? 37 : 45, foot = 85, top = 41 + d, hip = top + 18, hy = 29 + d, X = (u: number) => cx + e * u, pull = [0, 1, 2, 1][step % 4], wind = [0, 2, 3, 1][step % 4]
    const silk = hex('#3d2c68'), fold = hex('#2a1e4b'), hem = hex('#e08a3c'), red = hex('#e23a4e'), mist = hex('#8a6fd0')
    const aim = (grip: Pt, hand: Pt) => {
      const n = Math.hypot(grip[0] - hand[0], grip[1] - hand[1]), f: Pt = [(grip[0] - hand[0]) / n, (grip[1] - hand[1]) / n], at = (up: number, on: number): Pt => { const k = (side ? -1 : 1) * e; return [grip[0] - f[1] * up * k + f[0] * on, grip[1] + f[0] * up * k + f[1] * on] }
      const a = at(21, -9 - pull * 0.5), b = at(-21, -9 - pull * 0.5)
      return { bow: (q: Pixels) => { for (const u of [1, -1]) rope(q, [at(0, 0), at(u * 7, 2), at(u * 15, -2), at(u * 21, -9 - pull * 0.5), at(u * 26, -9)], 4.6, 1.4, (t, i) => (i % 9 < 1 ? BRASS : t < 0.5 ? GOLD : i % 9 < 4 ? PALE : GOLD)) },
        string: (q: Pixels) => { q.line(a[0], a[1], hand[0], hand[1], hex('#e9dcff')); q.line(b[0], b[1], hand[0], hand[1], hex('#e9dcff')) },
        arrow: (q: Pixels) => { const tip = at(0, 8); bar(q, hand, tip, 1.8, red); q.poly([at(2.5, 6), at(0, 12), at(-2.5, 6)], hex('#ff8aa0')) } }
    }
    const skirt = (q: Pixels) => {
      const l = side ? 6 : 8, r = side ? 5 : 8, w = side ? 13 : 17
      const shape: Pt[] = [[cx - l, hip - 1], [cx + r, hip - 1], [cx + r + 5, hip + 10], [cx + w - s, foot - 4], [cx + w - 6 - s, foot], [cx + 5, foot - 3 + d], [cx - 1 - s, foot], [cx - 8, foot - 2], [cx - w + 3 - s, foot], [cx - w - (side ? wind : 0) - s, foot - 5], [cx - l - 5, hip + 10]]
      q.poly(shape, (x, y) => { const u = Math.abs(x + 0.5 - cx - (side ? 3 : 0)), k = y - hip - u * 0.55; return (k > 3.5 && k < 6) || (k > 11 && k < 13) ? (u > w * 0.5 ? BRASS : hem) : y > foot - 3 ? mist : (Math.floor(x - (x - cx) * ((y - hip) / 55)) + 90 + s) % 6 < 2 ? fold : silk })
      q.rect(cx - l, hip - 3, l + r, 4, (x, y) => (y === hip || x > cx + r - 3 ? BRASS : x < cx - l + 3 ? PALE : GOLD)); q.rect(cx - 1, hip - 2, 3, 2, VIOLET)
    }
    const waist = (q: Pixels) => { for (let i = 0; i < 4; i++) { q.rect(cx - 2, top + 11 + i * 2, 4, 1, SHEEN); q.rect(cx - 1, top + 12 + i * 2, 3, 1, LAZ) } }
    // Two ears of gold; the other one has come apart, and the piece still hangs about.
    const ear = (q: Pixels, x: number, lean: number) => { q.poly([[x - 4, hy - 4], [x + lean, hy - 16], [x + 4, hy - 5]], (u, y) => (u + 0.5 - x > lean * ((hy - 4 - y) / 12) ? BRASS : GOLD)); q.poly([[x - 1.5, hy - 5], [x + lean * 0.6, hy - 11], [x + 1.5, hy - 5]], DEEP) }
    const shard = (q: Pixels, x: number) => { q.poly([[x - 4, hy - 5], [x - 3, hy - 11], [x + 3, hy - 9], [x + 4, hy - 4]], GOLD); q.line(x - 3, hy - 11, x + 3, hy - 9, PALE) }
    const loose = (q: Pixels, x: number) => { const y = hy - 15 - (wind > 1 ? 1 : 0); q.poly([[x - 3, y + 1], [x + 2 * e, y - 4], [x + 3, y + 2]], GOLD); q.poly([[x + 5 * e, y + 1], [x + 9 * e, y - 1], [x + 7 * e, y + 4]], BRASS) }
    const sheaf = (q: Pixels, from: Pt, to: Pt) => { for (const u of [-3, 0, 3]) { const a: Pt = [from[0], from[1] + u], b: Pt = [to[0] - Math.abs(u) * 0.5 * e, to[1] + u]; bar(q, a, b, 1.6, BRASS); bar(q, between(a, b, 0.62), b, 2.8, u ? GOLD : PALE) } }
    if (side) {
      const grip: Pt = [cx + 25, 33 + d * 0.5], hand: Pt = [cx - 3 - pull, top + 1], a = aim(grip, hand)
      before(p, q => sheaf(q, [cx - 2, top + 3], [cx - 19, top + 15]))
      before(p, q => bone(q, [[cx + 1, top + 3], [cx - 13 - pull, top + 5], hand], 4, 0.72))
      before(p, waist); before(p, skirt)
      before(p, q => { q.poly([[cx - 6, top], [cx + 4, top - 1], [cx + 7, top + 5], [cx + 3, top + 12], [cx - 2, top + 12], [cx - 5, top + 7]], ribs(cx + 3, top, 8, 3)); q.poly([[cx - 6, top - 1], [cx + 4, top - 2], [cx + 6, top + 2], [cx - 5, top + 3]], GOLD) })
      before(p, a.bow); before(p, a.arrow); a.string(p)
      before(p, q => { ear(q, cx - 2, -3) }); before(p, q => loose(q, cx - 17))
      before(p, q => { q.ellipse(cx + 1, hy, 7.5, 7, (x, y) => (x + y < cx + hy - 4 ? SHEEN : LAZ)); q.poly([[cx + 5, hy - 2], [cx + 12, hy + 2], [cx + 12, hy + 5], [cx + 3, hy + 6]], LAZ); q.rect(cx + 11, hy + 1, 2, 2, INK); q.poly([[cx, hy + 4], [cx + 12, hy + 5], [cx + 10, hy + 9], [cx + 2, hy + 9]], GOLD); for (let i = 0; i < 4; i++) q.rect(cx + 4 + i * 2, hy + 5, 1, 2, INK); q.ellipse(cx + 6, hy - 0.5, 2.4, 2.4, INK); q.rect(cx + 6, hy - 1, 2, 2, VIOLET) })
      before(p, q => { q.poly([[cx + 5, hy - 7], [cx - 4, hy - 6], [cx - 8, hy], [cx - 9, top + 2], [cx - 2, top + 3], [cx - 2, hy + 1], [cx + 1, hy - 3], [cx + 7, hy - 4]], (x, y) => ((y + 90) % 4 < 1 ? BRASS : x < cx - 5 ? PALE : GOLD)) })
      before(p, q => { bone(q, [[cx, top + 3], [cx + 12, top - 3], grip], 4.5, 1); q.ellipse(grip[0], grip[1], 2.8, 2.8, LAZ); q.rect(grip[0] - 1, grip[1] - 2, 2, 1, SHEEN) }); return
    }
    const grip: Pt = [X(-24), 25 + d * 0.5], hand: Pt = [X(8 + pull), top + 2], a = aim(grip, hand)
    const far = (q: Pixels) => bone(q, [[X(7), top + 3], [X(20 + pull), top + 7], hand], 4, back ? 1 : 0.8)
    const near = (q: Pixels) => { bone(q, [[X(-7), top + 3], [X(-15), top - 5], grip], 4.5, back ? 0.85 : 1); q.ellipse(grip[0], grip[1], 2.8, 2.8, LAZ); q.rect(grip[0] - 1, grip[1] - 2, 2, 1, SHEEN) }
    const chest = (q: Pixels) => { q.poly([[cx - 9, top], [cx + 9, top], [cx + 7, top + 7], [cx + 3, top + 12], [cx - 3, top + 12], [cx - 7, top + 7]], ribs(cx, top, 9, 3)) }
    if (back) {
      before(p, a.bow); before(p, a.arrow); a.string(p); before(p, near); before(p, far); before(p, waist); before(p, skirt); before(p, chest)
      before(p, q => { q.poly([[cx - 10, top - 1], [cx + 10, top - 1], [cx + 8, top + 4], [cx, top + 7], [cx - 8, top + 4]], (_, y) => ((y - top) % 3 === 0 ? BRASS : GOLD)) })
      before(p, q => sheaf(q, [X(4), top + 2], [X(21), top + 15]))
      before(p, q => { ear(q, X(-5), -2 * e); shard(q, X(5)) }); before(p, q => loose(q, X(7)))
      before(p, q => { q.ellipse(cx, hy, 8.5, 8, LAZ); q.poly([[cx - 8, hy - 4], [cx + 8, hy - 4], [cx + 9, top + 1], [cx - 9, top + 1]], (x, y) => ((y + 90) % 4 < 1 ? BRASS : x < cx - 4 ? PALE : x > cx + 4 ? lit(GOLD, 0.85) : GOLD)); q.rect(cx - 7, hy - 5, 14, 1, BRASS) }); return
    }
    before(p, q => sheaf(q, [X(5), top + 2], [X(24), top + 16]))
    before(p, waist); before(p, skirt); before(p, chest)
    before(p, q => { for (const u of [-1, 1]) { q.poly([[cx + u * 9, top - 2], [cx + u * 11, top + 3], [cx + u * 1, top + 10], [cx, top + 6]], u < 0 ? GOLD : lit(GOLD, 0.84)); q.line(cx + u * 9, top + 2, cx + u, top + 8, BRASS) } q.rect(cx - 1, top + 6, 3, 3, VIOLET) })
    before(p, far); before(p, a.bow); before(p, near); before(p, a.arrow); a.string(p)
    before(p, q => { ear(q, X(-5), -2); shard(q, X(5)) }); before(p, q => loose(q, X(7)))
    before(p, q => { for (const u of [-1, 1]) q.poly([[cx + u * 6, hy - 6], [cx + u * 10, hy], [cx + u * 11, top + 1], [cx + u * 6, top]], (_, y) => ((y + 90) % 4 < 1 ? BRASS : u < 0 ? PALE : GOLD)) })
    before(p, q => {
      q.ellipse(cx, hy, 8, 7.5, (x, y) => (x - cx + (y - hy) < -6 ? SHEEN : x - cx > 4 ? lit(LAZ, 0.8) : LAZ)); q.poly([[cx - 7, hy - 4], [cx, hy - 2], [cx + 7, hy - 4], [cx + 5, hy - 8], [cx - 5, hy - 8]], GOLD); q.line(cx - 6, hy - 5, cx - 1, hy - 3, PALE)
      for (const u of [-1, 1]) { q.ellipse(cx + u * 4, hy + 1, 2.8, 2.6, INK); q.rect(cx + u * 4 - 1, hy, 2, 2, VIOLET); q.set(cx + u * 4 - 1, hy, WHITE) }
      q.rect(cx - 1, hy + 3, 2, 2, INK); q.poly([[cx - 5, hy + 5], [cx + 5, hy + 5], [cx + 3, hy + 10], [cx - 3, hy + 10]], GOLD); for (let i = -1; i < 2; i++) q.rect(cx + i * 3 - 0.5, hy + 6, 1, 2, INK)
    })
  }, spark(p, view, step) {
    // The light of the Beacon runs about her.
    const at: Pt[][] = [[[4, 62], [9, 66], [7, 71], [13, 75]], [[69, 60], [73, 64], [70, 69], [76, 73]], [[10, 76], [15, 73], [18, 79], [23, 80]], [[62, 76], [66, 80], [70, 77], [75, 81]]]
    const c = at[(step + (view === 'back' ? 1 : 0)) % 4]; c.forEach((b, i) => { if (i) { p.line(c[i - 1][0], c[i - 1][1], b[0], b[1], VIOLET); p.set(b[0], b[1], WHITE) } })
  } },

  /** The ibis god, dead and aloft: a small gold skull with an endless dark beak, wide wings of gold bands hung with blue blades like a row of knives, a gold-edged mantle on bare ribs, a black robe all tatters, and a long forked staff with a blade at its foot. */
  godEternalKefnet: { w: 126, h: 92, body: 46, flies: true, glow: 0.04, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, lift = [0, 6, 1, -5][step % 4], bob = [0, 1, 2, 1][step % 4], wind = [0, 2, 3, 1][step % 4], cx = side ? 70 : 63, foot = 88, top = 37 + bob, hip = top + 18, hy = 24 + bob, X = (u: number) => cx + e * u
    const robe = hex('#3a3c50'), fold = hex('#24253a'), cloak = hex('#2a3070'), cyan = hex('#8fe6ff'), pole = hex('#5b6270')
    /** One wing: two bands of gold along the arm, and the blades in a row beneath. */
    const wing = (q: Pixels, at: Pt[], dir: number, t: number, n = 11) => {
      const c = curve(at, 20), m = c.length - 1, slope = (i: number): Pt => { const a = c[Math.max(0, i - 3)], b = c[Math.min(m, i + 3)], l = Math.hypot(b[0] - a[0], b[1] - a[1]) || 1; return [(b[0] - a[0]) / l, (b[1] - a[1]) / l] }
      for (let k = 0; k < n; k++) { const r = (k + 0.8) / n, [x, y] = c[Math.round(r * m)], l = 9 + Math.sin(r * 2.7) * 9, lean = dir * (1 + r * 2) - lift * 0.15 * dir; q.poly([[x - 2.3, y + 3], [x + 2.3, y + 3], [x + lean + 2, y + l - 3], [x + lean + dir, y + l + 3], [x + lean - 1.5, y + l - 3]], u => lit(u < x + lean * 0.5 - 0.5 ? SHEEN : LAZ, t)) }
      const edge = (g: number, f: RGB) => { let last: Pt | null = null; c.forEach(([x, y], i) => { const [u, v] = slope(i), w = 4.4 * (1 - (i / m) * 0.55) * g * dir, o: Pt = [x - v * w, y + u * w]; if (last) q.line(last[0], last[1], o[0], o[1], lit(f, t)); last = o }) }
      c.forEach(([x, y], i) => { const w = 4.6 * (1 - (i / m) * 0.55); q.ellipse(x, y, w, w, lit(GOLD, t)) }); edge(-0.85, PALE); edge(0.85, BRASS); edge(0, hex('#4b3616'))
    }
    const curl = (q: Pixels, x: number, y: number, dir: number, t: number) => rope(q, [[x, y], [x + dir * 7, y + 2], [x + dir * 15, y - 4], [x + dir * 20, y - 11], [x + dir * 14, y - 14], [x + dir * 9, y - 10]], 5, 1.4, (_, i) => lit(i % 11 < 2 ? BRASS : GOLD, t))
    const staff = (q: Pixels, a: Pt, b: Pt) => {
      const n = Math.hypot(b[0] - a[0], b[1] - a[1]), f: Pt = [(b[0] - a[0]) / n, (b[1] - a[1]) / n], at = (r: number, o: number): Pt => [a[0] + f[0] * r - f[1] * o, a[1] + f[1] * r + f[0] * o]
      bar(q, a, b, 2.4, pole); q.line(a[0], a[1], b[0], b[1], hex('#8f98aa'))
      for (const u of [-1, 1]) rope(q, [at(1, 0), at(-2, u * 3), at(-8, u * 3.6)], 2.6, 1.2, hex('#9aa4b8'))
      q.poly([at(n - 13, -1), at(n - 11, 3.5), at(n - 3, 3), at(n + 4, -1), at(n - 2, -2)], (x, y) => ((x - a[0]) * -f[1] + (y - a[1]) * f[0] > 1.2 ? hex('#c3ccdd') : hex('#6c7690')))
    }
    const claw = (q: Pixels, [x, y]: Pt, t: number) => { q.ellipse(x, y, 2.8, 2.8, lit(LAZ, t)); q.rect(x - 1, y - 2, 2, 1, lit(SHEEN, t)) }
    const palm = (q: Pixels, [x, y]: Pt, dir: number, t: number) => { for (const [u, v] of [[2, -5], [5, -4], [6, -1]]) q.line(x, y, x + dir * u, y + v, lit(GOLD, t)); q.ellipse(x, y, 2.4, 2.2, lit(GOLD, t)) }
    if (side) {
      const h: Pt = [cx + 15, top + 17]
      before(p, q => wing(q, [[cx + 2, top + 4], [cx + 20, top - 1], [cx + 34, 24 - lift], [cx + 46, 15 - lift * 1.3]], 1, 0.68, 8))
      before(p, q => { const a: Pt = [cx + 9, top + 20]; bone(q, [[cx + 2, top + 5], [cx + 1, top + 15], a], 4, 0.7); palm(q, a, 1, 0.75) })
      before(p, q => { for (const [x, y] of [[26, 0], [20, 10]]) q.poly([[cx - 2, hip + y], [cx - 12, hip + 6 + y + wind], [cx - x - wind, hip + 5 + y - wind], [cx - x + 4 - wind, hip + 9 + y - wind], [cx - x - wind, hip + 12 + y], [cx - 11, hip + 14 + y], [cx - 2, hip + 12 + y]], (_, v) => (v > hip + 9 + y ? fold : robe)) })
      before(p, q => q.poly([[cx - 5, hip - 2], [cx + 5, hip - 2], [cx + 10, hip + 9], [cx + 9, hip + 18], [cx + 4 - wind, foot - 2], [cx - 1, foot - 6], [cx - 6 - wind, foot], [cx - 9, foot - 5], [cx - 17 - wind, foot - 2], [cx - 11, foot - 14]], (x, y) => ((Math.floor(x + (y - hip) * 0.35) + 90 + wind) % 7 < 3 ? fold : robe)))
      before(p, q => { q.poly([[cx - 5, top + 2], [cx + 5, top + 2], [cx + 6, top + 9], [cx + 3, hip - 1], [cx - 4, hip - 1]], ribs(cx + 2, top, 7, 3)); q.rect(cx - 5, hip - 2, 11, 2, GOLD) })
      before(p, q => wing(q, [[cx - 2, top + 5], [cx - 18, top + 1], [cx - 37, 24 - lift], [cx - 58, 13 - lift * 1.3]], -1, 1))
      before(p, q => curl(q, cx - 2, top + 3, -1, 1))
      before(p, q => { q.poly([[cx - 7, top - 1], [cx + 5, top - 2], [cx + 8, top + 5], [cx + 6, top + 11], [cx - 4, top + 9]], cloak); q.line(cx - 4, top + 9, cx + 6, top + 11, GOLD, 2); q.line(cx + 5, top - 1, cx + 7, top + 6, GOLD, 2); q.line(cx - 6, top, cx + 2, top + 7, GOLD, 1) })
      before(p, q => staff(q, [cx + 25, 13 + bob], [cx + 4, foot - 2]))
      before(p, q => { bone(q, [[cx - 1, top + 5], [cx + 4, top + 15], h], 4.4, 1); claw(q, h, 1) })
      before(p, q => limb(q, [[cx, top + 1], [cx + 1, top - 4], [cx + 2, hy + 4]], 4.4, (_, y) => (y % 3 < 1 ? DEEP : LAZ), 4))
      before(p, q => { const at: Pt[] = [[cx + 7, hy + 1], [cx + 16, hy + 1], [cx + 23, hy + 8], [cx + 26, hy + 19]]; rope(q, at, 6, 1.6, hex('#5c6488')); rope(q, at.map(([x, y]) => [x + 0.4, y - 1] as Pt), 2.4, 1, hex('#c3cbe6')) })
      before(p, q => { q.ellipse(cx + 3, hy, 7, 6, (x, y) => (x + y < cx + hy - 1 ? PALE : y > hy + 2 ? BRASS : GOLD)); q.poly([[cx + 6, hy - 4], [cx + 13, hy - 1], [cx + 8, hy + 4]], GOLD); q.ellipse(cx + 5, hy - 0.5, 2.5, 2.3, INK); q.rect(cx + 5, hy - 1, 2, 1, cyan); q.line(cx - 3, hy + 2, cx + 1, hy + 4, BRASS) }); return
    }
    const wings = (q: Pixels, t: number) => { for (const u of [-1, 1]) wing(q, [[cx + u * 5, top + 5], [cx + u * 20, top], [cx + u * 36, 25 - lift], [cx + u * 54, 14 - lift * 1.3]], u, t) }
    const h: Pt = [X(-16), top + 20], a: Pt = [X(18), top + 16]
    const robes = (q: Pixels) => q.poly([[X(-6), hip - 2], [X(6), hip - 2], [X(13), hip + 12], [X(15) + wind, foot - 8], [X(9) + wind, foot - 3], [X(5), foot - 7], [X(0) + wind, foot], [X(-5), foot - 5], [X(-12) + wind, foot - 1], [X(-10), hip + 14]], (x, y) => ((Math.floor(x - (x - cx) * ((y - hip) / 60)) + 90 + wind) % 7 < 3 ? fold : robe))
    const tails = (q: Pixels) => { for (const [x, y] of [[27, 0], [22, 9]]) q.poly([[X(-3), hip + 1 + y], [X(-13), hip + 6 + y + wind], [X(-x - wind), hip + 5 + y - wind], [X(-x + 4 - wind), hip + 9 + y - wind], [X(-x - wind), hip + 12 + y], [X(-12), hip + 14 + y], [X(-3), hip + 12 + y]], (_, v) => (v > hip + 9 + y ? fold : robe)) }
    const BEAK: Pt[] = [[X(1), hy + 3], [X(5), hy + 11], [X(11), hy + 18], [X(20), hy + 22]]
    const arms = (q: Pixels) => { bone(q, [[X(7), top + 5], [X(13), top + 13], a], 4, back ? 1 : 0.85); palm(q, a, e, 1) }
    const holds = (q: Pixels) => { bone(q, [[X(-7), top + 5], [X(-13), top + 11], h], 4.4, back ? 0.85 : 1); claw(q, h, 1) }
    const rod = (q: Pixels) => staff(q, [X(-25), 12 + bob], [X(-8), foot - 2])
    const body = (q: Pixels) => { q.poly([[cx - 7, top + 2], [cx + 7, top + 2], [cx + 6, top + 10], [cx + 3, hip - 1], [cx - 3, hip - 1], [cx - 6, top + 10]], ribs(cx, top, 7, 3)); q.rect(cx - 6, hip - 2, 12, 2, GOLD) }
    if (back) {
      before(p, rod); before(p, q => rope(q, BEAK, 5, 1.6, hex('#8b93b6'))); before(p, tails); before(p, holds); before(p, arms); before(p, robes); before(p, body); before(p, q => wings(q, 0.94)); for (const u of [-1, 1]) before(p, q => curl(q, cx + u * 3, top + 2, u, 0.94))
      before(p, q => { q.poly([[cx - 9, top], [cx + 9, top], [cx + 8, top + 9], [cx, top + 15], [cx - 8, top + 9]], x => (x < cx - 3 ? lit(cloak, 1.2) : cloak)); q.line(cx - 8, top + 9, cx, top + 14, GOLD, 2); q.line(cx, top + 14, cx + 7, top + 9, GOLD, 2); q.rect(cx - 7, top, 14, 2, GOLD) })
      before(p, q => limb(q, [[cx, top + 1], [cx, hy + 4]], 4.6, (_, y) => (y % 3 < 1 ? DEEP : LAZ)))
      before(p, q => { q.ellipse(cx, hy, 7, 6.6, (x, y) => (x - cx + y - hy < -3 ? PALE : x - cx > 3 ? BRASS : GOLD)); q.line(cx, hy - 6, cx, hy + 4, BRASS); q.poly([[cx - 5, hy + 3], [cx + 5, hy + 3], [cx + 3, hy + 9], [cx - 3, hy + 9]], GOLD); q.rect(cx - 4, hy + 4, 8, 1, BRASS) }); return
    }
    before(p, q => wings(q, 1)); for (const u of [-1, 1]) before(p, q => curl(q, cx + u * 3, top + 2, u, 1))
    before(p, tails); before(p, robes); before(p, body); before(p, arms)
    before(p, q => { q.poly([[cx - 10, top], [cx + 10, top], [cx + 8, top + 8], [cx, top + 14], [cx - 8, top + 8]], x => (x < cx - 3 ? lit(cloak, 1.25) : cloak)); q.line(cx - 9, top + 7, cx - 1, top + 13, GOLD, 2); q.line(cx, top + 13, cx + 7, top + 7, GOLD, 2); q.line(cx - 9, top, cx - 1, top + 7, PALE, 2); q.line(cx + 8, top, cx, top + 7, GOLD, 2) })
    before(p, rod); before(p, holds)
    before(p, q => limb(q, [[cx, top + 1], [cx, hy + 4]], 4.6, (_, y) => (y % 3 < 1 ? DEEP : LAZ)))
    before(p, q => { q.ellipse(cx, hy, 7.5, 6.6, (x, y) => (x - cx + y - hy < -4 ? PALE : x - cx > 4 ? BRASS : GOLD)); q.poly([[cx - 4, hy + 2], [cx + 4, hy + 2], [cx + 1, hy + 8], [cx - 1, hy + 8]], GOLD); q.line(cx, hy - 6, cx, hy - 2, BRASS); for (const u of [-1, 1]) { q.ellipse(cx + u * 4, hy, 2.5, 2.5, INK); q.rect(cx + u * 4 - 1, hy, 2, 1, cyan) } })
    before(p, q => { rope(q, BEAK, 5.6, 1.6, hex('#5c6488')); rope(q, BEAK.map(([x, y]) => [x - 0.8, y - 0.6] as Pt), 2.6, 1, hex('#c3cbe6')) })
  } },

  /** The crocodile goddess, hunched and hungry: gold skull with the blue plate of her snout hanging wide open, ribbons of gold curling up behind, a chest of blue plates, one big claw ready to take something, a torn brown skirt with a gold grille, and a spear longer than she is tall. */
  godEternalBontu: { w: 104, h: 86, body: 42, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, s = legs(step), d = sink(step), cx = side ? 44 : 52, foot = 84, top = 32 + d, hip = top + 22, hy = 22 + d, X = (u: number) => cx + e * u, gape = [0, 2, 1, 3][step % 4], wind = [0, 1, 2, 1][step % 4]
    const hide = hex('#5a3a30'), dark = hex('#3a2424'), maw = hex('#5c1a34'), olive = hex('#8b8a4c'), pole = hex('#5d6656'), tooth = hex('#fff3d2')
    const spear = (q: Pixels, a: Pt, b: Pt) => {
      const n = Math.hypot(b[0] - a[0], b[1] - a[1]), f: Pt = [(b[0] - a[0]) / n, (b[1] - a[1]) / n], at = (r: number, o: number): Pt => [b[0] + f[0] * r - f[1] * o, b[1] + f[1] * r + f[0] * o]
      bar(q, a, b, 2.6, pole); q.line(a[0], a[1], b[0], b[1], hex('#97a088')); q.ellipse(b[0], b[1], 2.2, 2.2, GOLD)
      q.poly([at(1, -3), at(5, -2), at(6, -6), at(10, -2), at(16, 0), at(10, 3), at(5, 2), at(3, 6), at(1, 3)], hex('#33313f')); q.line(at(2, 0)[0], at(2, 0)[1], at(13, 0)[0], at(13, 0)[1], hex('#77748c'))
    }
    const leg = (q: Pixels, j: Pt[], t: number, dir: number) => { limb(q, j, 10, (x, y) => lit((x + y * 2) % 9 < 1 ? SHEEN : LAZ, t), 6.5); const [x, y] = j[j.length - 1]; q.poly([[x - 4, y - 2], [x + 4, y - 2], [x + 5 + dir * 3, y + 4], [x - 5 + dir * 3, y + 4]], lit(LAZ, t)); for (const u of [-4, 0, 4]) q.rect(x + u + dir * 3 - 1, y + 2, 2, 2, lit(GOLD, t)) }
    const skirt = (q: Pixels, l: number, r: number) => { const rim: Pt[] = [[cx - l, hip - 1], [cx + r, hip - 1]]; for (let i = 0; i <= 7; i++) rim.push([cx + r + 6 - ((l + r + 12) * i) / 7 - (side ? wind : s), hip + (i % 2 ? 14 : 19) + ((i + step) % 3)]); q.poly(rim, (x, y) => (y > hip + 15 ? dark : (Math.floor(x - (x - cx) * ((y - hip) / 40)) + 90) % 6 < 2 ? dark : hide)); q.rect(cx - l, hip - 2, l + r, 2, (x) => (x < cx - l + 4 ? PALE : GOLD)) }
    const grille = (q: Pixels, x: number, y: number, w: number, h: number, t = 1) => { q.poly([[x - w / 2, y], [x + w / 2, y], [x + w / 2 + 1, y + h - 3], [x, y + h], [x - w / 2 - 1, y + h - 3]], lit(GOLD, t)); for (let i = 0; i < Math.floor((h - 4) / 4); i++) { q.rect(x - w / 2 + 1, y + 2 + i * 4, w / 2 - 1.5, 3, DEEP); q.rect(x + 1, y + 2 + i * 4, w / 2 - 1.5, 3, DEEP) } }
    const ribbon = (q: Pixels, dir: number, x: number, tall = 1) => { rope(q, [[x, hy], [x + dir * 4, hy - 9 * tall], [x + dir * 10, hy - 15 * tall], [x + dir * 17, hy - 13 * tall + wind * 0.5], [x + dir * 18, hy - 7 * tall + wind * 0.5]], 4.4, 2, (_, i) => (i % 12 < 1 ? BRASS : i % 12 < 5 ? olive : GOLD)) }
    const shoulder = (q: Pixels, x: number, y: number, t: number) => { q.ellipse(x, y, 6, 5.5, (_, v) => lit((v - y + 30) % 4 < 1 ? BRASS : v < y - 1 ? PALE : GOLD, t)) }
    const arm = (q: Pixels, j: Pt[], t: number) => { limb(q, j, 6.5, lit(LAZ, t), 5); bar(q, between(j[1], j[2], 0), between(j[1], j[2], 0.85), 7.4, (_, y) => lit(y % 4 < 1 ? BRASS : GOLD, t), 6) }
    const talons = (q: Pixels, [x, y]: Pt, dir: number, t: number) => { q.ellipse(x, y, 4, 3.4, lit(LAZ, t)); q.rect(x - 2, y - 2, 3, 1, lit(SHEEN, t)); for (const u of [-5.5, 0, 5.5]) rope(q, [[x + u * 0.6, y + 1], [x + u * 1.3, y + 5], [x + u * 0.9 + dir * 2, y + 11 - Math.abs(u) * 0.3]], 2.8, 1, n => lit(n > 0.45 ? PALE : SHEEN, t)) }
    const chest = (q: Pixels, l: number, r: number) => q.poly([[cx - l, top], [cx + r, top], [cx + r + 1, top + 9], [cx + r - 5, hip], [cx - l + 5, hip], [cx - l - 1, top + 9]], ribs(cx, top, (l + r) / 2, 5))
    if (side) {
      const head: Pt = [cx + 15, hy + 7], open = gape * 0.8, tip: Pt = [head[0] + 30, head[1] - 2 - open * 0.5], jaw: Pt = [head[0] + 22, head[1] + 19 + open]
      before(p, q => leg(q, [[cx + 3, hip + 2], [cx + 8 - s * 3, hip + 14], [cx + 5 - s * 6, foot - 5 - (s < 0 ? 2 : 0)]], 0.68, 1))
      before(p, q => { const h: Pt = [cx + 17, hip - 2]; arm(q, [[cx + 6, top + 7], [cx + 7, top + 17], h], 0.72) })
      before(p, q => spear(q, [cx - 35, 21 + d], [cx + 41, 69 + d])); before(p, q => { q.ellipse(cx + 17, hip + 1, 3.6, 3.4, lit(LAZ, 0.8)); for (const u of [-2, 0, 2]) q.line(cx + 17 + u, hip - 1, cx + 16 + u, hip + 3, DEEP) })
      before(p, q => leg(q, [[cx - 3, hip + 2], [cx + 2 + s * 3, hip + 14], [cx - 2 + s * 6, foot - 5 - (s > 0 ? 2 : 0)]], 1, 1))
      before(p, q => { skirt(q, 9, 7); grille(q, cx + 7 + s, hip, 5, 18) })
      before(p, q => { q.poly([[cx - 8, top + 3], [cx, top - 3], [cx + 10, top + 1], [cx + 12, top + 9], [cx + 6, hip], [cx - 8, hip], [cx - 11, top + 12]], ribs(cx + 3, top, 13, 5)) })
      before(p, q => { ribbon(q, -1, cx + 9, 1.15); ribbon(q, -1, cx + 15, 0.8) })
      before(p, q => grille(q, cx + 11, top + 4, 6, 14))
      // The lower jaw hangs; the blue plate lies along the top of the upper one.
      before(p, q => { q.poly([[head[0] + 2, head[1] + 2], [tip[0] - 4, tip[1] + 5], [jaw[0] - 1, jaw[1] - 2], [head[0] + 4, head[1] + 9]], maw); q.line(head[0] + 9, head[1] + 7, jaw[0] - 5, jaw[1] - 5, hex('#c65a78'), 2) })
      before(p, q => { q.poly([[head[0] - 3, head[1] + 3], [head[0] + 8, head[1] + 7], [jaw[0], jaw[1] - 3], [jaw[0] + 2, jaw[1] + 1], [jaw[0] - 3, jaw[1] + 2], [head[0] + 3, head[1] + 13], [head[0] - 4, head[1] + 10]], (x, y) => ((x + y) % 7 < 1 ? BRASS : y > head[1] + 12 && x < head[0] + 12 ? BRASS : GOLD)); for (let i = 1; i < 5; i++) { const a = between([head[0] + 8, head[1] + 7], [jaw[0], jaw[1] - 3], (i + 0.5) / 5); q.poly([[a[0] - 1.5, a[1] + 1], [a[0] + 0.5, a[1] - 3], [a[0] + 1.5, a[1] + 1]], tooth) } })
      before(p, q => { q.ellipse(head[0], head[1], 9, 8.5, (x, y) => (x + y < head[0] + head[1] - 5 ? PALE : y > head[1] + 4 ? BRASS : GOLD)); for (let i = 1; i < 6; i++) { const a = between([head[0] + 8, head[1] + 5], [tip[0] - 2, tip[1] + 5], (i + 0.5) / 6); q.poly([[a[0] - 1.5, a[1] - 2], [a[0], a[1] + 4], [a[0] + 1.5, a[1] - 2]], tooth) } q.poly([[head[0] + 3, head[1] - 7], [tip[0] - 6, tip[1] - 2], [tip[0], tip[1] + 1], [tip[0], tip[1] + 5], [head[0] + 6, head[1] + 6]], (x, y) => (y > head[1] + 2 - (x - head[0]) * 0.05 ? GOLD : hex('#c9992e'))); for (const [x, y] of [[-3, 5], [1, 7], [6, 3]]) q.ellipse(head[0] + x, head[1] + y, 1.6, 2, DEEP) })
      before(p, q => { q.poly([[head[0] + 1, head[1] - 5], [head[0] + 7, head[1] - 9], [head[0] + 12, head[1] - 7], [tip[0] - 7, tip[1] - 2], [tip[0] - 3, tip[1] - 4], [tip[0] + 2, tip[1] - 1], [tip[0] + 2, tip[1] + 2], [head[0] + 10, head[1] - 0.5]], (x, y) => ((x + y) % 5 < 1 ? DEEP : y < head[1] - 4 ? SHEEN : LAZ)); q.rect(tip[0] - 2, tip[1] - 2, 2, 1, INK) })
      before(p, q => { q.ellipse(head[0] + 6, head[1] - 2, 2.8, 2.5, INK); q.rect(head[0] + 6, head[1] - 3, 2, 2, VIOLET) })
      before(p, q => { const h: Pt = [cx + 2 + s * 2, top + 25]; arm(q, [[cx - 4, top + 5], [cx - 11 + s, top + 16], h], 1); talons(q, h, 1, 1) }); before(p, q => shoulder(q, cx - 4, top + 4, 1)); return
    }
    const h: Pt = [X(-27), top + 17 - s], g: Pt = [X(18), hip + 1 + d]
    const stand = (q: Pixels, u: number) => { const up = s * u > 0 ? 3 : 0; leg(q, [[X(u * 6), hip + 2], [X(u * 12), hip + 14 - up * 0.5], [X(u * 13), foot - 5 - up]], u * e < 0 ? 1 : 0.78, 0) }
    const pole2 = (q: Pixels) => { spear(q, [X(-42), 24 + d], [X(36), 66 + d]) }
    const grab = (q: Pixels) => { arm(q, [[X(-13), top + 4], [X(-25), top + 4 - s], h], back ? 0.85 : 1); talons(q, h, e, back ? 0.85 : 1) }
    const hold = (q: Pixels) => { arm(q, [[X(13), top + 5], [X(21), top + 14], g], back ? 1 : 0.84); q.ellipse(g[0], g[1], 3.8, 3.5, LAZ); for (const u of [-2, 0, 2]) q.line(g[0] + u, g[1] - 2, g[0] + u - 1, g[1] + 2, DEEP) }
    for (const u of [1, -1]) before(p, q => stand(q, u))
    if (back) {
      before(p, pole2); before(p, grab); before(p, hold); before(p, q => skirt(q, 10, 10)); before(p, q => chest(q, 14, 14))
      for (const u of [-1, 1]) before(p, q => { ribbon(q, u, cx + u * 3); shoulder(q, cx + u * 14, top + 4, 1) })
      before(p, q => grille(q, cx, top + 5, 8, 15, 0.9))
      before(p, q => { q.ellipse(cx, hy + 3, 11, 10, (x, y) => (x - cx + y - hy < -5 ? PALE : x - cx > 5 ? BRASS : (y + 90) % 5 < 1 ? BRASS : GOLD)); for (const u of [-1, 1]) q.ellipse(cx + u * 6, hy - 6, 3, 2.8, LAZ); q.rect(cx - 1, hy - 6, 2, 18, LAZ) }); return
    }
    before(p, q => skirt(q, 10, 10)); before(p, pole2); before(p, q => grille(q, cx - s, hip, 7, 21))
    before(p, q => chest(q, 14, 14)); for (const u of [-1, 1]) before(p, q => ribbon(q, u, cx + u * 3))
    before(p, hold); before(p, grab); for (const u of [-1, 1]) before(p, q => shoulder(q, cx + u * 14, top + 4, u < 0 ? 1 : 0.86))
    const my = hy + 25 + gape
    before(p, q => { q.poly([[cx - 9, hy + 6], [cx + 9, hy + 6], [cx + 8, my], [cx + 4, my + 4], [cx - 4, my + 4], [cx - 8, my]], GOLD); q.poly([[cx - 6, hy + 8], [cx + 6, hy + 8], [cx + 5, my], [cx - 5, my]], maw); q.ellipse(cx, my - 2, 3, 3, hex('#c65a78')); for (const u of [-5, -1.6, 1.6, 5]) q.poly([[cx + u - 1.5, my + 1], [cx + u, my - 4], [cx + u + 1.5, my + 1]], tooth); for (const u of [-1, 1]) for (let i = 0; i < 2; i++) q.ellipse(cx + u * 8, hy + 12 + i * 5, 1.2, 1.5, BRASS) })
    before(p, q => { q.ellipse(cx, hy + 1, 12, 9, (x, y) => (x - cx + y - hy < -7 ? PALE : x - cx > 6 ? BRASS : GOLD)) })
    before(p, q => { for (const u of [-6, -2.2, 2.2, 6]) q.poly([[cx + u - 1.7, hy + 14], [cx + u, hy + 20], [cx + u + 1.7, hy + 14]], tooth); q.poly([[cx - 6, hy - 3], [cx, hy - 5], [cx + 6, hy - 3], [cx + 6, hy + 6], [cx + 9, hy + 11], [cx + 8, hy + 15], [cx - 8, hy + 15], [cx - 9, hy + 11], [cx - 6, hy + 6]], (x, y) => (y > hy + 13 ? DEEP : (y - hy + Math.abs(x + 0.5 - cx) * 0.6 + 60) % 5 < 1 ? DEEP : x < cx - 2 ? SHEEN : LAZ)); for (const u of [-1, 1]) q.rect(cx + u * 4 - 1, hy + 10, 2, 2, INK) })
    for (const u of [-1, 1]) before(p, q => { q.ellipse(cx + u * 8, hy - 3, 4, 3.8, u < 0 ? PALE : GOLD); q.ellipse(cx + u * 8, hy - 2.5, 2.8, 2.6, INK); q.rect(cx + u * 8 - 1, hy - 3, 2, 2, VIOLET); q.set(cx + u * 8 - 1, hy - 3, WHITE) })
  } },

  /** The angel of the Boros in all her plate: a mask of gray steel with red eyes under a crown of gold spikes, round pauldrons, two great wings of brown and orange and two small ones below, a star of fire at her shoulder, red and white rags at her hips, and a gold-bladed glaive as long as a boat. */
  featherTheRedeemed: { w: 124, h: 90, body: 45, flies: true, glow: 0.1, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, lift = [0, 6, 1, -6][step % 4], bob = [0, 1, 2, 1][step % 4], wind = [0, 1, 2, 1][step % 4], cx = side ? 66 : 62, top = 43 + bob, hip = top + 17, hy = 31 + bob, X = (u: number) => cx + e * u
    const steel = hex('#6f6a78'), shade = hex('#47424f'), gleam = hex('#a9a5b4'), quill = hex('#8c4526'), umber = hex('#5b2a1f'), tan = hex('#d08a45'), ember = hex('#ff8a2c'), cloth = hex('#f3e3d4'), red = hex('#c8322f'), gold = hex('#e0a23a'), sun: Pt = [X(side ? -7 : 15), top - 9]
    /** One wing: long quills, a row of shorter ones over them, and the bright edge of the arm; all of it redder the nearer the fire. */
    const wing = (q: Pixels, at: Pt[], n: number, a0: number, a1: number, l0: number, l1: number, t: number) => {
      const c = curve(at, 20), m = c.length - 1, tint = (f: RGB): Fill => (x, y) => { const g = Math.hypot(x - sun[0], y - sun[1]); return lit(g < 15 ? mix(f, hex('#ffb03a'), 0.75) : g < 24 ? mix(f, ember, 0.45) : f, t) }
      for (const [row, k, f, g, w] of [[0, 1, quill, umber, 5.6], [1, 0.58, tan, quill, 5], [2, 0.3, ember, tan, 4]] as [number, number, RGB, RGB, number][]) for (let i = 0; i <= n; i++) {
        const r = (i + row * 0.3) / (n + 0.6), [x, y] = c[Math.round(r * m)], a = a0 + (a1 - a0) * r, l = (l0 + (l1 - l0) * r) * k, tip: Pt = [x + Math.cos(a) * l, y + Math.sin(a) * l]
        bar(q, [x, y], tip, w, tint(i % 2 ? f : g), 2.6); q.ellipse(tip[0], tip[1], 1.4, 1.4, tint(row === 0 ? tan : i % 2 ? f : g))
      }
      c.forEach(([x, y], i) => { const r = 2.7 - (i / m) * 1.2; q.ellipse(x, y, r, r, tint(i % 6 < 2 ? hex('#f0b860') : tan)) })
    }
    const fire = (q: Pixels) => { for (let i = 0; i < 10; i++) { const a = (i / 10) * 6.28 + step * 0.35, r = i % 2 ? 12 : 9; q.poly([[sun[0] + Math.cos(a - 0.3) * 6, sun[1] + Math.sin(a - 0.3) * 6], [sun[0] + Math.cos(a) * r, sun[1] + Math.sin(a) * r], [sun[0] + Math.cos(a + 0.3) * 6, sun[1] + Math.sin(a + 0.3) * 6]], ember) } q.ellipse(sun[0], sun[1], 7.5, 7.5, hex('#ffc043')); q.ellipse(sun[0], sun[1], 5.5, 5.5, hex('#fff0a8')); q.ellipse(sun[0], sun[1], 3.4, 3.4, WHITE) }
    const glaive = (q: Pixels, a: Pt, b: Pt, k: number) => {
      const n = Math.hypot(b[0] - a[0], b[1] - a[1]), f: Pt = [(b[0] - a[0]) / n, (b[1] - a[1]) / n], at = (r: number, o: number): Pt => [a[0] + f[0] * r - f[1] * o * k, a[1] + f[1] * r + f[0] * o * k], two = (x: number, y: number) => ((x - a[0]) * -f[1] + (y - a[1]) * f[0]) * k
      bar(q, at(20, 0), b, 2.6, hex('#5c2f2a'))
      q.poly([at(0, 1), at(8, -3), at(25, -4), at(23, 0), at(25, 4), at(18, 4)], (x, y) => (two(x, y) > 0.5 ? hex('#a8742a') : PALE))
      q.poly([at(21, -7), at(26, -3), at(29, 0), at(26, 3), at(21, 7), at(23, 0)], gold)
      q.poly([at(n - 4, 0), at(n - 9, 10), at(n + 1, 5), at(n + 12, 1), at(n + 3, -3), at(n - 2, -6)], (x, y) => (two(x, y) > 2 ? PALE : hex('#c08a36')))
    }
    const star = (q: Pixels, x: number, y: number, r: number, t: number) => { for (let i = 0; i < 6; i++) { const a = (i / 6) * 6.28 - 1.57; q.poly([[x + Math.cos(a - 0.5) * r * 0.5, y + Math.sin(a - 0.5) * r * 0.5], [x + Math.cos(a) * r, y + Math.sin(a) * r], [x + Math.cos(a + 0.5) * r * 0.5, y + Math.sin(a + 0.5) * r * 0.5]], lit(gold, t)) } q.ellipse(x, y, r * 0.5, r * 0.5, lit(gold, t)) }
    const pad = (q: Pixels, x: number, y: number, r: number, t: number) => { q.ellipse(x, y, r, r * 0.94, (u, v) => { const g = Math.hypot(u + 0.5 - x, v + 0.5 - y) / r; return lit(g > 0.78 ? (v < y ? PALE : gold) : u + v < x + y - r * 0.45 ? gleam : u + v > x + y + r * 0.5 ? shade : steel, t) }) }
    const arm = (q: Pixels, j: Pt[], t: number) => { limb(q, j, 5.5, lit(shade, t), 5); bar(q, between(j[1], j[2], 0.1), between(j[1], j[2], 0.9), 7, lit(steel, t), 6.4); const c = between(j[1], j[2], 0.2); q.ellipse(c[0], c[1], 3.4, 2.6, lit(gold, t)) }
    const fist = (q: Pixels, [x, y]: Pt, r: number, t: number) => { q.ellipse(x, y, r, r, (u, v) => lit(u + v < x + y - 2 ? gleam : steel, t)); star(q, x, y, r * 0.85, t) }
    const leg = (q: Pixels, j: Pt[], t: number, dir: number) => { limb(q, j, 7, (x, y) => lit(x + y < j[1][0] + j[1][1] - 3 ? steel : shade, t), 5); star(q, j[1][0], j[1][1], 5, t); const [x, y] = j[2]; q.poly([[x - 3, y - 2], [x + 3, y - 2], [x + 2 + dir * 5, y + 4], [x - 1 + dir, y + 5], [x - 3, y + 3]], lit(gold, t)) }
    const rag = (q: Pixels, x: number, y: number, dir: number, long: number, t: number) => q.poly([[x, y], [x + dir * 5, y - 1], [x + dir * (long * 0.7), y + 3 - wind], [x + dir * (long + wind), y + 2 - wind], [x + dir * (long - 3), y + 7 - wind], [x + dir * (long + wind - 1), y + 12 - wind], [x + dir * (long * 0.6), y + 11], [x + dir * (long * 0.55), y + 16], [x + dir * 3, y + 11]], (u, v) => lit(Math.abs(u - x) > long * 0.62 ? red : (Math.floor(Math.abs(u - x) * 0.7 - (v - y) * 0.5) + 60) % 5 < 1 ? red : cloth, t))
    const spikes = (q: Pixels, pts: [number, number, number][]) => { for (const [x, y, l] of pts) q.poly([[cx + x - 2.6, hy - 2], [cx + x + y, hy - 5 - l], [cx + x + 2.6, hy - 2]], u => (u + 0.5 > cx + x + y * 0.5 ? gold : PALE)) }
    if (side) {
      before(p, q => wing(q, [[cx - 2, top + 3], [cx + 6, 22 - lift * 0.5], [cx + 26, 9 - lift]], 8, 1.9, 0.5, 20, 30, 0.72))
      before(p, q => wing(q, [[cx - 4, top + 9], [cx - 22, top + 12], [cx - 42, top + 9 + lift * 0.5]], 6, 2.1, 2.9, 10, 17, 0.85))
      before(p, q => wing(q, [[cx - 4, top + 3], [cx - 18, 25 - lift * 0.5], [cx - 42, 13 - lift]], 9, 1.5, 2.85, 24, 22, 1)); fire(p)
      before(p, q => leg(q, [[cx, hip + 2], [cx + 8 - wind, hip + 9], [cx + 1, hip + 18]], 0.72, 1))
      before(p, q => { rag(q, cx - 2, hip - 2, -1, 20, 1) })
      before(p, q => leg(q, [[cx - 2, hip + 2], [cx + 2 + wind, hip + 12], [cx - 5 + wind, foot(21)]], 1, 1))
      before(p, q => { const g: Pt = [cx + 18, top + 10]; arm(q, [[cx + 3, top + 5], [cx + 9, top + 13], g], 0.75); fist(q, g, 4.4, 0.8) })
      before(p, q => { q.poly([[cx - 6, top], [cx + 4, top - 1], [cx + 8, top + 5], [cx + 4, top + 12], [cx + 5, hip + 1], [cx - 5, hip + 1], [cx - 5, top + 10]], (x, y) => (y > top + 11 ? shade : x > cx + 3 ? gleam : steel)); q.line(cx + 7, top + 5, cx - 4, top + 11, gold, 2); q.rect(cx - 6, hip - 1, 12, 3, gold); q.poly([[cx + 1, hip + 1], [cx + 6, hip + 1], [cx + 8 + wind, hip + 10], [cx + 4, hip + 7]], red) })
      before(p, q => glaive(q, [cx + 32, 10 + bob], [cx + 10, top + 29], 1))
      before(p, q => { const h: Pt = [cx + 17, top + 14 - s1()]; arm(q, [[cx - 2, top + 5], [cx + 4, top + 15], h], 1); q.ellipse(h[0], h[1], 3.4, 3.4, gleam); q.line(h[0] - 2, h[1], h[0] + 2, h[1] + 1, shade) }); before(p, q => pad(q, cx - 2, top + 4, 7.5, 1))
      before(p, q => { spikes(q, [[-5, -5, 6], [5, 2, 8], [0, -1, 13]]); q.ellipse(cx + 1, hy, 7.5, 7.5, (x, y) => (x + y < cx + hy - 4 ? PALE : gold)); q.poly([[cx + 2, hy - 2], [cx + 9, hy - 1], [cx + 10, hy + 3], [cx + 8, hy + 7], [cx + 3, hy + 7]], x => (x > cx + 7 ? gleam : steel)); q.poly([[cx - 2, hy - 4], [cx + 11, hy - 3], [cx + 9, hy], [cx - 1, hy]], gold); q.rect(cx + 6, hy, 3, 2, INK); q.rect(cx + 7, hy, 2, 1, hex('#ff4a3a')); q.rect(cx + 8, hy + 4, 2, 2, INK); q.poly([[cx - 3, hy], [cx + 3, hy + 1], [cx + 4, hy + 9], [cx - 4, hy + 6]], gold); q.line(cx + 3, hy + 2, cx + 3, hy + 8, BRASS) }); return
    }
    const wings = (q: Pixels) => { for (const u of [-1, 1]) { const M = (a: number) => (u > 0 ? a : Math.PI - a); wing(q, [[cx + u * 5, top + 3], [cx + u * 20, 24 - lift * 0.5], [cx + u * 42, 12 - lift]], 10, M(back ? 1.2 : 1.45), M(0.3), back ? 22 : 25, 19, u * e > 0 ? 1 : 0.92) } }
    const small = (q: Pixels) => { for (const u of [-1, 1]) { const M = (a: number) => (u > 0 ? a : Math.PI - a); wing(q, [[cx + u * 5, top + 9], [cx + u * 20, top + 13], [cx + u * 38, top + 10 + lift * 0.5]], 6, M(1.2), M(0.2), 10, 17, 0.85) } }
    const h: Pt = [X(-20), top + 14 + wind * 0.5], g: Pt = [X(15), top + 17 - wind * 0.5]
    const limbs = (q: Pixels) => { leg(q, [[X(5), hip + 2], [X(8), hip + 12 - wind], [X(6), foot(20) - wind]], back ? 1 : 0.8, e * 0.3) }, limbs2 = (q: Pixels) => leg(q, [[X(-5), hip + 2], [X(-8), hip + 11 + wind], [X(-7), foot(20)]], back ? 0.8 : 1, -e * 0.3)
    const weapon = (q: Pixels) => glaive(q, [X(-31), 6 + bob], [X(-15), top + 30], e)
    const armed = (q: Pixels) => { arm(q, [[X(-11), top + 5], [X(-17), top + 13], h], back ? 0.85 : 1); q.ellipse(h[0], h[1], 3.6, 3.6, gleam); q.line(h[0] - 2, h[1], h[0] + 2, h[1] + 1, shade) }
    const other = (q: Pixels) => { arm(q, [[X(11), top + 5], [X(19), top + 12], g], back ? 1 : 0.86); fist(q, g, 5.4, back ? 1 : 0.95) }
    const plate = (q: Pixels) => { q.poly([[cx - 9, top], [cx + 9, top], [cx + 9, top + 7], [cx + 5, top + 12], [cx + 7, hip + 1], [cx - 7, hip + 1], [cx - 5, top + 12], [cx - 9, top + 7]], (x, y) => (y > top + 11 ? shade : x < cx - 3 ? gleam : x > cx + 4 ? shade : steel)); q.rect(cx - 7, hip - 1, 14, 3, gold); q.rect(cx - 7, hip + 1, 14, 1, BRASS) }
    const rags = (q: Pixels) => { rag(q, X(4), hip, e, 17, 1); rag(q, X(-4), hip + 1, -e, 11, 0.95) }
    if (back) {
      before(p, weapon); before(p, armed); before(p, other); before(p, limbs); before(p, limbs2); before(p, rags); before(p, plate); for (const u of [-1, 1]) before(p, q => pad(q, cx + u * 12, top + 4, 7, u < 0 ? 1 : 0.86))
      before(p, small); before(p, wings); fire(p)
      before(p, q => { spikes(q, [[-6, -4, 6], [6, 4, 6], [0, 0, 11]]); q.ellipse(cx, hy, 8, 8, (x, y) => (x - cx + y - hy < -4 ? PALE : x - cx > 4 ? BRASS : gold)); q.poly([[cx - 7, hy + 2], [cx + 7, hy + 2], [cx + 5, hy + 10], [cx, hy + 13], [cx - 5, hy + 10]], x => (x < cx ? steel : shade)); q.line(cx - 6, hy + 2, cx + 6, hy + 2, BRASS) }); return
    }
    before(p, small); before(p, wings); fire(p); before(p, limbs); before(p, limbs2); before(p, rags); before(p, plate)
    before(p, q => { q.poly([[cx - 7, top + 2], [cx, top + 7], [cx + 7, top + 2], [cx + 5, top + 8], [cx, top + 12], [cx - 5, top + 8]], x => (x < cx ? gold : lit(gold, 0.8))); q.poly([[cx - 3, hip + 2], [cx + 3, hip + 2], [cx + 2 + s1(), hip + 14], [cx - 2 + s1(), hip + 10]], red) })
    before(p, weapon); before(p, armed); before(p, other); for (const u of [-1, 1]) before(p, q => pad(q, cx + u * 12, top + 4, 7.5, u < 0 ? 1 : 0.9))
    before(p, q => {
      spikes(q, [[-7, -4, 5], [7, 4, 5], [-4, -2, 8], [4, 2, 8], [0, 0, 14]])
      q.ellipse(cx, hy, 8.5, 8, (x) => (x < cx - 4 ? PALE : x > cx + 4 ? BRASS : gold)); q.poly([[cx - 5, hy - 2], [cx + 5, hy - 2], [cx + 5, hy + 5], [cx + 2, hy + 9], [cx - 2, hy + 9], [cx - 5, hy + 5]], x => (x < cx ? gleam : steel))
      q.poly([[cx - 8, hy - 5], [cx + 8, hy - 5], [cx + 6, hy - 1], [cx, hy + 2], [cx - 6, hy - 1]], x => (x < cx ? PALE : gold))
      for (const u of [-1, 1]) { q.poly([[cx + u * 2, hy + 2], [cx + u * 5, hy], [cx + u * 5, hy + 3], [cx + u * 2, hy + 4]], INK); q.rect(cx + u * 3.5 - 1, hy + 1.5, 2, 1, hex('#ff4a3a')); q.poly([[cx + u * 6, hy - 1], [cx + u * 9, hy], [cx + u * 7, hy + 8], [cx + u * 4, hy + 10], [cx + u * 5, hy + 4]], u < 0 ? PALE : gold) }
      q.ellipse(cx, hy + 6, 1.5, 1.7, INK)
    })
    function foot(v: number) { return hip + v }
    function s1() { return wind - 1 }
  }, spark(p, view, step) {
    const x = view === 'side' ? 59 : view === 'back' ? 47 : 77
    for (let i = 0; i < 5; i++) { const t = 0.3 + 0.7 * ((i * 0.37 + step * 0.25) % 1); p.rect(x + Math.sin(i * 2.4) * (6 + t * 9), 34 - t * 26, t < 0.7 ? 2 : 1, t < 0.7 ? 2 : 1, t < 0.7 ? hex('#ffd84a') : hex('#ff8a2c')) }
  } },

  /** The guildmaster of the Simic, his own best experiment: a pale blue scowl under a dark crest, wings of a manta ray with hooks at their tips, his own two arms flung wide and two crab claws below them, lilac tentacles at the hip, a brown jerkin with a brass collar and a shell on his knee. */
  roaleskApexHybrid: { w: 124, h: 87, body: 45, flies: true, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, lift = [0, 6, 1, -6][step % 4], bob = [0, 1, 2, 1][step % 4], wind = [0, 1, 2, 1][step % 4], snap = [0, 3, 0, 1][step % 4], cx = side ? 66 : 62, top = 38 + bob, hip = top + 19, hy = 27 + bob, X = (u: number) => cx + e * u
    const skin = hex('#a9c3d6'), pale = hex('#dcebf2'), dim = hex('#6f8fa8'), blue = hex('#2f63d6'), navy = hex('#1f3d94'), bright = hex('#5c97f5'), teal = hex('#2b8f9c'), aqua = hex('#63cfd0'), murk = hex('#1b5a70'), hide = hex('#5e4838'), bark = hex('#3f2f2a'), brass = hex('#b58a48'), lilac = hex('#c79be0'), plum = hex('#8f62b4'), crest = hex('#26304f')
    /** One wing, the sail of a ray: speckled, ribbed, and ending in a long hook above and another behind. */
    const ray = (q: Pixels, root: Pt, dir: number, t: number, wide = 1) => {
      const [x, y] = root, P = (u: number, v: number): Pt => [x + dir * u * wide, y + v], l = lift
      const lead = curve([P(0, 0), P(12, -18 - l * 0.5), P(28, -27 - l), P(44, -20 - l * 1.1), P(51, -4 - l * 0.7)]), trail = curve([P(51, -4 - l * 0.7), P(43, 1 - l * 0.4), P(37, 14 - l * 0.2)]), inner = curve([P(37, 14 - l * 0.2), P(25, 10), P(17, 21 + l * 0.2)]), last = curve([P(17, 21 + l * 0.2), P(9, 13), P(0, 13)])
      q.poly([...lead, ...trail, ...inner, ...last], (u, v) => { const a = (u - x) * dir / wide, b = v - y, r = Math.hypot(a, b + 4), g = Math.atan2(b + 4, a), n = Math.sin(u * 12.9 + v * 78.2) * 43758.5, k = n - Math.floor(n); return lit(r > 45 ? navy : Math.abs(Math.sin(g * 4.5 + 0.9)) < 0.1 ? navy : b < -14 - l * 0.5 && k > 0.6 ? bright : k > 0.9 ? bright : k < 0.08 ? navy : blue, t) })
      rope(q, lead.filter((_, i) => i % 7 === 0), 4, 2, lit(navy, t)); rope(q, lead.filter((_, i) => i % 7 === 0).map(([u, v]) => [u, v - 1] as Pt), 1.6, 1, lit(bright, t))
      rope(q, [P(26, -26 - l), P(38, -31 - l), P(47, -28 - l), P(52, -21 - l)], 3, 1, lit(navy, t)); rope(q, [P(50, -6 - l * 0.7), P(53, 2 - l * 0.6), P(50, 9 - l * 0.6)], 3, 1, lit(navy, t)); rope(q, [P(17, 20 + l * 0.2), P(20, 26 + l * 0.2), P(26, 28 + l * 0.2)], 2.6, 1, lit(navy, t))
    }
    /** A crab's claw on its jointed arm: the two fingers open along a line from the wrist. */
    const pincer = (q: Pixels, j: Pt[], ang: number, size: number, t: number) => {
      limb(q, j, 5, (x, y) => lit((x + y) % 5 < 1 ? murk : teal, t), 5.5); const [x, y] = j[j.length - 1], at = (r: number, o: number): Pt => [x + (Math.cos(ang) * r - Math.sin(ang) * o) * size, y + (Math.sin(ang) * r + Math.cos(ang) * o) * size], gap = 2.6 + snap * 0.6
      q.poly([at(-1, -4), at(6, -6.5), at(14, -6 - gap), at(23, -1 - gap), at(14, -1 - gap * 0.6), at(8, 1), at(14, 1 + gap * 0.6), at(21, 2 + gap), at(13, 5 + gap), at(5, 5), at(-1, 3)], (u, v) => { const o = (-(u - x) * Math.sin(ang) + (v - y) * Math.cos(ang)) / size; return lit(o < -4 ? aqua : o > 3 ? murk : (u * 3 + v * 5) % 11 < 1 ? aqua : teal, t) })
      for (const r of [11, 15]) { q.set(at(r, -gap * 0.7)[0], at(r, -gap * 0.7)[1], lit(pale, t)); q.set(at(r, gap * 0.7)[0], at(r, gap * 0.7)[1], lit(pale, t)) }
      for (const r of [3, 9, 15]) { const a = at(r, r > 12 ? -7.5 - gap : -6.5); q.rect(a[0] - 0.5, a[1] - 0.5, 2, 2, lit(aqua, t)) }
    }
    const arm = (q: Pixels, j: Pt[], dir: number, t: number) => { limb(q, j, 6, (_, y) => lit(y < j[1][1] - 1 ? pale : y > j[1][1] + 1 ? dim : skin, t), 4); const [x, y] = j[2]; for (const [u, v] of [[3, -5], [6, -3], [7, 0], [4, 3]]) q.line(x, y, x + dir * u, y + v, lit(skin, t), 1); q.ellipse(x, y, 2.7, 2.5, lit(skin, t)) }
    const suckers = (q: Pixels, x: number, y: number, dir: number, t: number) => { for (let i = 0; i < 3; i++) { const k = [0, 2, -1, 1][(step + i) % 4]; rope(q, [[x, y + i * 2], [x + dir * (7 - i), y + 4 + i * 6 + k], [x + dir * (14 - i * 2), y + 4 + i * 8 - k], [x + dir * (20 - i * 3), y + 8 + i * 9 + k], [x + dir * (25 - i * 4), y + 5 + i * 9]], 3, 1, (_, n) => lit(n % 6 < 2 ? plum : lilac, t)) } }
    const leg = (q: Pixels, j: Pt[], t: number, dir: number, shell: boolean) => { limb(q, j, 8, (x, y) => lit((x + y) % 7 < 1 ? bark : hide, t), 5.5); const [x, y] = j[2]; q.poly([[x - 3, y - 2], [x + 3, y - 2], [x + 2 + dir * 4, y + 4], [x - 3 + dir, y + 4]], lit(bark, t)); if (shell) { const [u, v] = j[1]; q.ellipse(u, v, 5, 4.8, lit(brass, t)); q.ellipse(u, v, 3.8, 3.6, (a, b) => lit(a + b < u + v - 1 ? aqua : teal, t)) } }
    const jerkin = (x: number, y: number): RGB => ((x + y * 2) % 8 < 1 || (x - y * 2 + 200) % 8 < 1 ? bark : x < cx - 3 ? lit(hide, 1.18) : hide)
    const collar = (q: Pixels, u: number, t: number) => { q.poly([[cx + u * 4, top + 3], [cx + u * 9, top - 7], [cx + u * 15, top - 2], [cx + u * 14, top + 7], [cx + u * 7, top + 8]], lit(teal, t)); q.line(cx + u * 9, top - 7, cx + u * 15, top - 2, lit(hex('#e0bd74'), t), 2); q.line(cx + u * 15, top - 2, cx + u * 14, top + 6, lit(brass, t), 2); q.line(cx + u * 9, top - 6, cx + u * 5, top + 2, lit(brass, t), 2) }
    if (side) {
      before(p, q => ray(q, [cx + 1, top + 4], 1, 0.7, 0.72))
      before(p, q => pincer(q, [[cx + 2, top + 11], [cx + 8, top + 17], [cx + 13, top + 19]], 0.95, 0.75, 0.72))
      before(p, q => leg(q, [[cx + 1, hip + 1], [cx + 7 - wind, hip + 9], [cx - 1, hip + 18]], 0.72, 1, false)); before(p, q => suckers(q, cx - 4, hip - 3, -1, 1))
      before(p, q => leg(q, [[cx - 2, hip + 1], [cx + 2 + wind, hip + 12], [cx - 7 + wind, hip + 21]], 1, 1, true))
      before(p, q => { q.poly([[cx - 6, top], [cx + 4, top], [cx + 8, top + 6], [cx + 5, hip + 2], [cx - 6, hip + 2], [cx - 7, top + 8]], jerkin); q.rect(cx - 6, hip - 1, 12, 2, brass) })
      before(p, q => ray(q, [cx - 3, top + 4], -1, 1, 1))
      before(p, q => pincer(q, [[cx - 1, top + 12], [cx + 4, top + 21], [cx + 11, top + 23]], 0.35, 0.95, 1))
      before(p, q => arm(q, [[cx, top + 5], [cx + 12, top + 8], [cx + 24, top + 2 - wind]], 1, 1))
      before(p, q => { q.poly([[cx - 7, top + 6], [cx - 8, top - 6], [cx + 1, top - 3], [cx + 6, top + 4], [cx + 1, top + 9]], teal); q.line(cx - 8, top - 6, cx + 1, top - 3, hex('#e0bd74'), 2); q.line(cx + 1, top - 3, cx + 5, top + 4, brass, 2) })
      before(p, q => { q.ellipse(cx + 2, hy, 7.5, 8, (x, y) => (x > cx + 5 && y < hy + 2 ? pale : y > hy + 4 || x < cx - 1 ? dim : skin)); q.poly([[cx + 7, hy - 1], [cx + 12, hy + 3], [cx + 8, hy + 4]], pale); q.poly([[cx + 1, hy + 4], [cx + 9, hy + 4], [cx + 9, hy + 9], [cx + 4, hy + 10]], skin); q.line(cx + 5, hy - 2, cx + 9, hy, INK, 1); q.rect(cx + 6, hy, 3, 2, WHITE); q.rect(cx + 8, hy, 1, 2, INK); q.line(cx + 6, hy + 7, cx + 9, hy + 6, hex('#3d5068')); q.poly([[cx - 1, hy - 1], [cx + 2, hy], [cx, hy + 5]], dim) })
      before(p, q => { q.poly([[cx + 9, hy - 6], [cx + 6, hy - 10], [cx + 3, hy - 9], [cx - 1, hy - 13], [cx - 3, hy - 9], [cx - 9, hy - 10 - wind], [cx - 7, hy - 5], [cx - 12, hy - 2], [cx - 6, hy + 2], [cx - 2, hy - 3], [cx + 4, hy - 6]], (x, y) => ((x + y) % 5 < 1 ? hex('#4d6296') : crest)) }); return
    }
    const wings = (q: Pixels) => { for (const u of [-1, 1]) ray(q, [cx + u * 6, top + 4], u, u < 0 ? 1 : 0.94) }
    const claws = (q: Pixels) => { pincer(q, [[X(-7), top + 11], [X(-18), top + 14], [X(-25), top + 16]], back ? 0.42 : Math.PI - 0.42, 0.95, 1) }
    const claws2 = (q: Pixels) => pincer(q, [[X(7), top + 12], [X(14), top + 17], [X(16), top + 21]], 1.57 - 0.25 * e, 0.9, 0.95)
    const reach = (q: Pixels, u: number) => arm(q, [[cx + u * 10, top + 4], [cx + u * 22, top + 5 + u * wind * 0.5], [cx + u * 33, top - 1 + u * wind]], u, u < 0 ? 1 : 0.88)
    const stand = (q: Pixels) => leg(q, [[X(5), hip + 1], [X(8), hip + 12 - wind], [X(6), hip + 21 - wind]], 0.85, e * 0.4, false), stand2 = (q: Pixels) => leg(q, [[X(-5), hip + 1], [X(-8), hip + 11 + wind], [X(-6), hip + 22]], 1, -e * 0.4, !back)
    const torso = (q: Pixels) => { q.poly([[cx - 10, top], [cx + 10, top], [cx + 9, top + 9], [cx + 7, hip + 2], [cx - 7, hip + 2], [cx - 9, top + 9]], jerkin); q.rect(cx - 7, hip - 1, 14, 2, brass) }
    const mane = (x: number, y: number): RGB => ((x + y) % 5 < 1 ? hex('#4d6296') : crest)
    if (back) {
      before(p, claws); before(p, claws2); for (const u of [-1, 1]) before(p, q => reach(q, u)); before(p, stand); before(p, stand2); before(p, q => suckers(q, X(-5), hip - 2, -e, 1)); before(p, torso); before(p, wings)
      before(p, q => { q.poly([[cx - 5, top + 2], [cx + 5, top + 2], [cx + 3, hip - 3], [cx - 3, hip - 3]], jerkin) }); for (const u of [-1, 1]) before(p, q => collar(q, u, 1))
      before(p, q => { q.ellipse(cx, hy, 8, 8.5, x => (x < cx - 3 ? skin : dim)); q.rect(cx - 3, hy + 6, 6, 5, dim) }); before(p, q => q.poly([[cx - 7, hy - 4], [cx - 9, hy - 11], [cx - 4, hy - 9], [cx, hy - 14 - wind * 0.5], [cx + 4, hy - 9], [cx + 9, hy - 11], [cx + 7, hy - 4], [cx + 4, hy + 2], [cx, hy + 6], [cx - 4, hy + 2]], mane)); return
    }
    before(p, wings); before(p, q => suckers(q, X(-5), hip - 2, -1, 1)); before(p, stand); before(p, stand2); before(p, torso); before(p, claws); before(p, claws2)
    for (const u of [-1, 1]) { before(p, q => reach(q, u)); before(p, q => collar(q, u, u < 0 ? 1 : 0.88)) }
    before(p, q => q.poly([[cx - 7, hy - 3], [cx - 11, hy - 10], [cx - 5, hy - 10], [cx - 2, hy - 15 - wind * 0.5], [cx + 2, hy - 11], [cx + 7, hy - 14 - wind * 0.5], [cx + 7, hy - 8], [cx + 11, hy - 8], [cx + 7, hy - 2]], mane))
    before(p, q => {
      q.poly([[cx - 7, hy - 6], [cx - 3, hy - 9], [cx + 3, hy - 9], [cx + 7, hy - 6], [cx + 8, hy + 1], [cx + 5, hy + 8], [cx + 2, hy + 11], [cx - 2, hy + 11], [cx - 5, hy + 8], [cx - 8, hy + 1]], (x, y) => (x > cx + 4 || y > hy + 8 ? dim : Math.abs(x + 0.5 - cx) < 2 || y < hy - 4 ? pale : skin))
      q.poly([[cx - 2, hy - 9], [cx, hy - 4], [cx + 2, hy - 9]], crest)
      for (const u of [-1, 1]) { q.rect(cx + u * 4 - 1.5, hy, 3, 2, WHITE); q.rect(cx + u * 3.5 - 0.5, hy, 1, 2, INK); q.line(cx + u * 6, hy - 3, cx + u * 2, hy - 1, INK); q.line(cx + u * 5, hy + 4, cx + u * 3, hy + 6, dim) }
      q.rect(cx - 1, hy + 4, 2, 1, dim); q.rect(cx - 2, hy + 7, 4, 1, hex('#3d5068')); q.set(cx - 3, hy + 8, hex('#3d5068')); q.set(cx + 2, hy + 8, hex('#3d5068'))
    })
  } },
} satisfies Record<string, Beast>
