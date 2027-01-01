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
/** What hangs or flies loose: to and fro with the steps. */
const sway = (step: number, i = 0) => Math.sin(step * 1.571 + i * 1.3)

/** A gray wolf's head from the front, low and staring. */
const wolfFace = (q: Pixels, x: number, y: number) => {
  const fur = hex('#5b5a66'), dark = hex('#33323e'), pale = hex('#a9a6ae')
  for (const k of [-1, 1]) q.poly([[x + k * 1.5, y - 3], [x + k * 6, y - 9], [x + k * 6.5, y - 1]], dark)
  q.poly([[x - 7, y - 1], [x - 3, y - 5], [x + 3, y - 5], [x + 7, y - 1], [x + 5, y + 3], [x + 3, y + 8], [x - 3, y + 8], [x - 5, y + 3]], fur)
  q.poly([[x - 7, y], [x - 2, y + 2], [x - 2, y + 7], [x - 5, y + 4]], pale); q.poly([[x + 7, y], [x + 2, y + 2], [x + 2, y + 7], [x + 5, y + 4]], pale)
  q.rect(x - 1, y - 5, 2, 8, dark)
  q.rect(x - 4, y, 2, 1, hex('#ffe27a')); q.rect(x + 2, y, 2, 1, hex('#ffe27a')); q.rect(x - 2, y + 4, 4, 2, INK); q.rect(x - 2, y + 7, 1, 1, WHITE); q.rect(x + 1, y + 7, 1, 1, WHITE)
}

export const MAGIC2010 = {
  /** An angel in the wind: cream wings straight up, a long sword raised, gold breastplate and laurels, a mane of auburn curls, and a great white skirt that all blows one way off one golden boot. */
  baneslayerAngel: { w: 88, h: 82, body: 45, flies: true, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = side ? 46 : back ? 40 : 48, e = back ? -1 : 1, d = sink(step), w = sway(step), X = (u: number) => cx + e * u
    const cream = hex('#f3e3b8'), quill = hex('#cfae78'), pale = hex('#fff8e2'), dress = hex('#f1ecd8'), fold = hex('#bdb293'), deep = hex('#8a7f6a'), hairs = hex('#8e3420'), lock = hex('#c4592c'), dusk = hex('#54201c'), skin = hex('#f0c096'), gold = hex('#dca034'), shine = hex('#ffe08a'), bronze = hex('#8a5a20')
    const lift = [0, 0.16, 0.3, 0.14][step % 4]
    const wing = (q: Pixels, x: number, y: number, k: number, z: number) => {
      const wrist: Pt = [x + k * 7 * z, y - 11 * z]
      for (let i = 0; i <= 8; i++) {
        const t = i / 8, a = 0.1 + t * 1.1 - lift, n = (10 + 10 * t) * z, b: Pt = [x + (wrist[0] - x) * t, y + (wrist[1] - y) * t], c: Pt = [b[0] + k * Math.cos(a) * n, b[1] - Math.sin(a) * n]
        limb(q, [b, c], 4.6, i % 2 ? cream : quill, 2.4); q.line(b[0], b[1], c[0], c[1], i % 2 ? pale : cream)
      }
      limb(q, curve([[x, y], [x + k * 2 * z, y - 7 * z], wrist, [wrist[0] + k * 2 * z, wrist[1] - 9 * z]]), 5, pale, 3)
    }
    const curls = (q: Pixels, x: number, y: number, n: number, long: number, k: number) => { for (let i = 0; i < n; i++) { const l = long - Math.abs(i - 1) * 2.4, a = sway(step, i); limb(q, curve([[x, y + i * 2], [x + k * l * 0.35, y - 3 + i * 3.4 + a], [x + k * l * 0.7, y + 3 + i * 3.2 - a], [x + k * l, y - 1 + i * 3.6 + a * 1.5]], 6), 4.6, i % 3 === 0 ? dusk : i % 3 === 1 ? hairs : lock, 1.6) } }
    const ribbon = (q: Pixels, x: number, y: number, k: number, long: number, f: RGB, i: number) => limb(q, curve([[x, y], [x + k * long * 0.3, y + 2 + sway(step, i) * 1.5], [x + k * long * 0.6, y - 1 - sway(step, i) * 1.5], [x + k * long, y - 3 + sway(step, i) * 2]], 7), 3, (a, b) => ((a + b) % 7 < 2 ? lit(f, 0.65) : f), 1.4)
    const silk: Fill = (x, y) => { const u = (x - cx) * e, v = ((u * 0.55 + y * 0.9) + Math.sin(u * 0.25) * 2 + 200) % 9; return v < 1.6 ? fold : v > 7.6 ? deep : v < 5 ? pale : dress }
    const skirt = (q: Pixels) => q.poly([[X(-5), 48 + d], [X(5), 48 + d], [X(12), 57], [X(20), 64 + w], [X(19), 71 + w], [X(14), 68], [X(11), 75], [X(6), 72], [X(1), 78], [X(-5), 74], [X(-10), 79 + w * 0.6], [X(-16), 73], [X(-22), 77 + w], [X(-27), 71], [X(-33), 74 + w * 1.5], [X(-36), 69 + w * 2], [X(-42), 70 + w * 2], [X(-40), 64 + w * 2], [X(-33), 63 + w], [X(-29), 59 + w], [X(-16), 56]], silk)
    const sword = (q: Pixels, [x, y]: Pt, [u, v]: Pt) => { const n = Math.hypot(u - x, v - y), a = (u - x) / n, b = (v - y) / n; bar(q, [x + a * 2, y + b * 2], [u - a * 4, v - b * 4], 4, STEEL, 3); bar(q, [u - a * 5, v - b * 5], [u, v], 3, STEEL, 0.6); q.line(x + a * 3, y + b * 3, u - a * 2, v - b * 2, hex('#8d98b0')); bar(q, [x + b * 5 + a * 2, y - a * 5 + b * 2], [x - b * 5 + a * 2, y + a * 5 + b * 2], 2, gold); bar(q, [x, y], [x - a * 5, y - b * 5], 2, bronze); q.ellipse(x - a * 5.5, y - b * 5.5, 1.5, 1.5, shine) }
    const plate = (q: Pixels, at: Pt[]) => { limb(q, at.slice(0, 2), 4.6, skin); limb(q, at.slice(1), 5, gold, 4); q.line(at[1][0], at[1][1] - 2, at[2][0], at[2][1] - 1, shine) }
    const shield = (q: Pixels, x: number, y: number, rx: number) => { q.ellipse(x, y, rx, 9, gold); q.ellipse(x, y, rx - 1.4, 7.6, hex('#3d4a34')); q.ellipse(x - 0.5, y - 1, rx * 0.5, 4.4, bronze); q.rect(x - 1, y - 3, 2, 4, gold); q.set(x - 1, y - 4, shine) }
    const boot = (q: Pixels, hip: Pt, knee: Pt, ankle: Pt, k: number) => { limb(q, [hip, knee], 6, dress, 6.4); q.line(hip[0] - 1, hip[1], knee[0] - 2, knee[1] - 2, fold); limb(q, [knee, ankle], 6, gold, 5); q.ellipse(knee[0], knee[1], 3.2, 3, shine); for (let i = 1; i < 4; i++) q.rect(knee[0] + ((ankle[0] - knee[0]) * i) / 4 - 2, knee[1] + ((ankle[1] - knee[1]) * i) / 4, 5, 1, bronze); q.poly([[ankle[0] - 3, ankle[1]], [ankle[0] + 3, ankle[1]], [ankle[0] + 3 + k * 3, ankle[1] + 5], [ankle[0] - 3 + k, ankle[1] + 5]], gold) }
    const laurel = (q: Pixels, x0: number, x1: number, y: number) => { for (let x = x0; x <= x1; x++) { q.rect(x, y, 1, 2, x % 2 ? gold : shine); if (x % 3 === 0) q.rect(x, y - 2, 1, 2, shine) } }
    if (side) {
      const hx = cx + 4, hy = 29 + d
      before(p, q => wing(q, cx - 1, 38 + d, -0.55, 0.95)); ribbon(p, cx - 4, 47 + d, -1, 34, hex('#7a3a30'), 2)
      before(p, q => wing(q, cx - 4, 38 + d, -1, 1.12))
      ribbon(p, cx - 4, 50 + d, -1, 32, hex('#3f8a4a'), 0)
      before(p, q => shield(q, cx + 10, 45 + d, 5))
      before(p, q => { skirt(q) }); p.poly([[cx + 1, 54 + d], [cx + 7, 52 + d], [cx + 16, 66], [cx + 9, 74], [cx + 3, 70]], hex('#4a3e46'))
      before(p, q => boot(q, [cx + 3, 53 + d], [cx + 11, 59 + d - w], [cx + 9 + w, 68], 1))
      before(p, q => { q.poly([[cx - 5, 36 + d], [cx + 3, 35 + d], [cx + 7, 41 + d], [cx + 4, 50 + d], [cx - 4, 50 + d]], ball(gold, cx + 1, 42 + d, 7, 9)); q.ellipse(cx + 4, 41 + d, 2.6, 2.6, shine) }); p.rect(cx - 4, 49 + d, 9, 1, bronze)
      before(p, q => curls(q, hx - 2, hy - 2, 6, 28, -1))
      before(p, q => { q.ellipse(hx, hy, 6, 6.6, skin); q.rect(hx + 5, hy, 2, 2, skin); q.poly([[hx - 7, hy + 6], [hx - 7, hy - 3], [hx - 3, hy - 8], [hx + 3, hy - 8], [hx + 6, hy - 4], [hx + 1, hy - 3], [hx - 1, hy + 2], [hx - 2, hy + 9]], (x, y) => ((x * 2 + y) % 5 < 2 ? lock : hairs)) })
      laurel(p, hx - 5, hx + 6, hy - 4); p.rect(hx + 3, hy - 1, 2, 2, INK); p.rect(hx + 3, hy + 4, 3, 1, hex('#a83c3c'))
      before(p, q => sword(q, [cx + 15, 38 + d - w], [cx + 29, 3 + d])); before(p, q => { plate(q, [[cx - 1, 39 + d], [cx + 6, 45 + d], [cx + 14, 39 + d - w]]); q.ellipse(cx + 15, 38 + d - w, 2.6, 2.4, skin) }); before(p, q => orb(q, cx - 1, 38 + d, 4, 3, dress))
      return
    }
    const hx = cx, hy = 29 + d, blade = (q: Pixels) => sword(q, [X(-19), 40 + d + w], [X(-36), 5 + d + w]), arm = (q: Pixels) => { plate(q, [[X(-6), 39 + d], [X(-12), 45 + d], [X(-18), 41 + d + w]]); q.ellipse(X(-19), 40 + d + w, 2.6, 2.4, skin) }
    const wings = () => { before(p, q => wing(q, X(5), 38 + d, e, 0.95)); before(p, q => wing(q, X(-4), 38 + d, -e, 1.18)) }
    const held = (q: Pixels) => { limb(q, [[X(6), 39 + d], [X(11), 44 + d]], 4.6, skin); shield(q, X(12), 47 + d, 6.5) }
    if (!back) wings()
    ribbon(p, X(-5), 46 + d, -e, 34, hex('#7a3a30'), 2)
    if (!back) before(p, q => { curls(q, hx - 2, hy - 3, 6, 29, -1); curls(q, hx + 3, hy, 4, 12, 1) }); else { before(p, blade); before(p, arm); before(p, held) }
    before(p, skirt); before(p, q => ribbon(q, X(-3), 51 + d, -e, 32, hex('#3f8a4a'), 0))
    if (!back) { p.poly([[cx + 1, 53 + d], [cx + 5, 52 + d], [cx + 12, 74], [cx + 1, 77], [cx - 5, 73]], hex('#4a3e46')); before(p, q => boot(q, [cx + 3, 53 + d], [cx + 5 + w, 61 + d], [cx + 3 + w * 2, 70], 0)) }
    before(p, q => { q.poly([[cx - 7, 36 + d], [cx + 7, 36 + d], [cx + 6, 43 + d], [cx + 5, 50 + d], [cx - 5, 50 + d], [cx - 6, 43 + d]], slab(back ? dress : gold, cx - 7, 14)); if (!back) { for (const k of [-1, 1]) { q.ellipse(cx + k * 3, 42 + d, 2.8, 2.6, shine); q.ellipse(cx + k * 3 + 0.5, 42.7 + d, 1.8, 1.6, gold) } q.rect(cx - 4, 47 + d, 8, 1, bronze) } }); p.rect(cx - 5, 50 + d, 10, 1, bronze)
    if (!back) { before(p, held); before(p, q => { orb(q, cx - 7, 38 + d, 4, 3, dress) }); before(p, blade); before(p, arm) }
    if (back) { wings(); before(p, q => { curls(q, hx + 2, hy - 3, 6, 24, 1); curls(q, hx - 3, hy, 4, 12, -1); q.ellipse(hx, hy, 7, 8, (x, y) => ((x * 2 + y) % 5 < 2 ? lock : hairs)); q.poly([[hx - 6, hy + 2], [hx + 7, hy + 2], [hx + 9, hy + 13], [hx + 3, hy + 16], [hx - 4, hy + 13]], (x, y) => ((x * 2 + y + Math.round(Math.sin(y) * 2)) % 6 < 2 ? lock : (x + y) % 7 < 2 ? dusk : hairs)) }); laurel(p, hx - 6, hx + 5, hy - 4); return }
    before(p, q => { q.ellipse(hx, hy - 1, 7.4, 7.6, hairs); q.ellipse(hx, hy + 1, 5.4, 6.2, skin); for (const k of [-1, 1]) limb(q, [[hx + k * 2, hy - 6], [hx + k * 6, hy - 1], [hx + k * 6.4, hy + 6 + w * k * 0.5]], 3, k < 0 ? lock : hairs, 2) })
    laurel(p, hx - 5, hx + 4, hy - 5)
    for (const k of [-1, 1]) { p.rect(k < 0 ? hx - 4 : hx + 1, hy, 2, 2, INK); p.line(hx + (k < 0 ? -5 : 4), hy - 2, hx + (k < 0 ? -2 : 1), hy - 1, dusk) } p.rect(hx - 1, hy + 5, 2, 1, hex('#a83c3c'))
  } },

  /** A blue lady in a great pink shell that rides its own wave: a tall gold crown full of red coral, two long feelers down to her belt, a finger at her lips, the other hand held out, and arms of an octopus about her shoulders. */
  merfolkSovereign: { w: 84, h: 80, body: 48, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = side ? 40 : 42, e = back ? -1 : 1, d = sink(step), w = sway(step), v = sway(step, 1.2), X = (u: number) => cx + e * u
    const skin = hex('#5b9fe0'), shade = hex('#3a6fb8'), pale = hex('#a8d8f4'), navy = hex('#232f5e'), cloth = hex('#34508f'), coral = hex('#d8553f'), rose = hex('#f09a78'), teal = hex('#1f5f6b'), sea = hex('#3c929a'), gold = hex('#e6b73a'), shine = hex('#fff0a0'), pink = hex('#d98a86'), blush = hex('#f3bfae'), plum = hex('#7a4560'), foam = hex('#e4f4fb')
    const veil = (q: Pixels, at: Pt[], wide: number) => {
      const c = curve(at, 8), n = c.length - 1, off = (i: number, k: number): Pt => { const [x0, y0] = c[Math.max(0, i - 1)], [x1, y1] = c[Math.min(n, i + 1)], l = Math.hypot(x1 - x0, y1 - y0) || 1, u = wide * (0.35 * (1 - i / n) + Math.sin((i / n) * 3.1)) * k * 0.5; return [c[i][0] - ((y1 - y0) / l) * u, c[i][1] + ((x1 - x0) / l) * u] }
      for (const [lo, hi, f] of [[-1, -0.45, lit(cloth, 1.25)], [-0.45, 0.1, cloth], [0.1, 0.45, navy], [0.45, 1, cloth]] as [number, number, RGB][]) for (let i = 0; i < n; i++) q.poly([off(i, lo), off(i + 1, lo), off(i + 1, hi), off(i, hi)], f)
    }
    const shell = (q: Pixels, wide: number, cut: number) => {
      const rim: Pt[] = []; for (let i = 0; i <= 12; i++) { const t = i / 12, u = (t * 2 - 1) * wide; rim.push([cx + u, 54 - Math.abs(t * 2 - 1) ** 1.6 * 11 + (i % 3 === 1 ? 2.5 : i % 3 === 2 ? 1 : -1.5) + (u * e > 0 ? -cut : 0)]) }
      q.poly([...rim, [cx + wide * 0.8, 62], [cx + wide * 0.42, 73], [cx, 77], [cx - wide * 0.42, 73], [cx - wide * 0.8, 62]], (x, y) => {
        const a = Math.atan2(x + 0.5 - cx, 84 - y), r = Math.hypot(x + 0.5 - cx, 84 - y), c = a * 5 + Math.sin(r * 0.25) * 0.18, b = Math.abs(Math.round(c) - c)
        return b > 0.42 || r < 14 ? plum : r < 21 ? hex('#a4606e') : b < 0.16 && r > 27 ? blush : r > 33 ? pink : hex('#c47a7c')
      })
      rim.forEach(([x, y], i) => { if (i) q.line(rim[i - 1][0], rim[i - 1][1], x, y, blush, 1) })
    }
    const wave = () => { for (let x = 8; x < 76; x++) { const t = Math.sin(x * 0.42 + step * 1.571), y = Math.round(75 + t * 1.4 + Math.abs(x - 42) * 0.03); p.rect(x, y, 1, 79 - Math.round(((x - 42) / 34) ** 4 * 4) - y, (x + step * 2) % 9 < 3 ? hex('#4d8cc4') : hex('#3470ae')); p.rect(x, y - 1, 1, 2, foam) } for (const [x, y] of [[9, 70], [15, 72], [70, 70], [75, 72]] as Pt[]) p.ellipse(x, y + w * (x < 42 ? 1 : -1) + 2, 3, 2.4, foam) }
    const arm8 = (q: Pixels, at: Pt[], wide: number, end: number) => { const c = curve(at, 7); limb(q, c, wide, teal, end); c.forEach(([x, y], i) => { if (i % 3 === 1 && wide > 5) q.rect(x, y + wide * 0.15, 1, 1, pale); q.set(x, y - wide * 0.28, sea) }) }
    const fronds = (q: Pixels, x: number, y: number, list: Pt[]) => list.forEach(([u, t], i) => { const a = sway(step, i) * 0.8; limb(q, curve([[x + u * 0.25, y], [x + u * 0.6, y + t * 0.45], [x + u + a, y + t]], 5), 3.6, i % 2 ? coral : rose, 1.6); q.line(x + u * 0.25, y, x + u * 0.6, y + t * 0.45, lit(coral, 0.7)); limb(q, [[x + u * 0.62, y + t * 0.5], [x + u * 1.1 + a + Math.sign(u) * 2, y + t * 0.62]], 2.4, coral, 1.4) })
    const crown = (q: Pixels, x: number, y: number, wide: number) => { q.poly([[x - wide, y], [x - wide - 1, y - 7], [x - wide * 0.72, y - 19], [x - wide * 0.4, y - 8], [x, y - 11], [x + wide * 0.4, y - 8], [x + wide * 0.72, y - 19], [x + wide + 1, y - 7], [x + wide, y]], slab(gold, x - wide, wide * 2)); q.rect(x - wide, y - 1, wide * 2, 1, shine); q.line(x - wide * 0.72, y - 16, x - wide * 0.8, y - 6, shine); for (const u of [-0.5, 0, 0.5]) q.rect(x + u * wide, y - 5, 1, 2, hex('#8a5a1c')) }
    const hand = (q: Pixels, x: number, y: number, k: number) => { q.ellipse(x, y, 2.4, 2, skin); for (const [a, b] of [[4, -3], [5.5, -0.5], [5, 2]]) q.line(x + k, y, x + k * a - 0.5, y + b, skin); q.line(x, y - 1, x + k * 0.5, y - 4, skin) }
    const feeler = (q: Pixels, x: number, y: number, k: number, i: number) => limb(q, curve([[x, y], [x + k * 0.5, y + 9], [x - k * 1.5 + sway(step, i), y + 19], [x + k * 1.5 + sway(step, i) * 1.5, y + 26]], 6), 2.8, (a, b) => ((a + b) % 9 === 0 ? skin : pale), 1.8)
    const leg = (q: Pixels, x: number, k: number) => { limb(q, [[x, 52 + d], [x + k, 61 + d * 0.5], [x + k * 0.5, 71]], 6.2, skin, 4.6); q.rect(x - 2, 59, 5, 1, navy); q.ellipse(x + k, 61, 1.6, 1.6, lit(skin, 1.25)); q.ellipse(x + k, 72, 3, 1.8, shade) }
    if (side) {
      const hx = cx + 3, hy = 25 + d
      veil(p, [[cx - 4, 32 + d], [cx - 14, 26 + v], [cx - 22, 15 - v], [cx - 35, 11 + w * 1.5]], 11)
      before(p, q => shell(q, 27, 0))
      before(p, q => fronds(q, hx - 1, hy - 7, [[-16, -5], [-15, -11], [-10, -15], [1, -15], [9, -14], [12, -8]]))
      before(p, q => { arm8(q, [[cx, 35 + d], [cx - 9, 34 + d], [cx - 14, 41 + v], [cx - 20, 38 + v], [cx - 18, 34 + v]], 6, 2.4); arm8(q, [[hx - 4, hy - 1], [hx - 11, hy + 3 + w], [hx - 15, hy - 1 + w], [hx - 18, hy + 3]], 4, 1.8) })
      before(p, q => { leg(q, cx - 2, -1) }); before(p, q => leg(q, cx + 3, 1))
      before(p, q => { q.poly([[cx - 5, 34 + d], [cx + 4, 34 + d], [cx + 6, 41 + d], [cx + 4, 47 + d], [cx + 6, 56 + d], [cx - 7, 56 + d], [cx - 4, 47 + d]], slab(navy, cx - 5, 11)) }); p.line(cx + 4, 35 + d, cx + 4, 47 + d, gold); p.rect(cx - 5, 48 + d, 10, 2, gold); p.rect(cx - 6, 55 + d, 12, 1, gold)
      before(p, q => { limb(q, [[cx, 36 + d], [cx + 9, 36 + d + w], [cx + 18, 33 + d + w]], 4.4, skin, 3.6); q.rect(cx + 14, 32 + d + w, 3, 5, hex('#9a6a80')); hand(q, cx + 20, 32.5 + d + w, 1) })
      before(p, q => { q.ellipse(hx, hy, 6, 7, skin); q.poly([[hx + 4, hy], [hx + 8, hy + 2], [hx + 4, hy + 4]], skin); q.poly([[hx - 6, hy - 5], [hx - 1, hy - 5], [hx - 2, hy + 7], [hx - 7, hy + 5]], teal); q.poly([[hx - 2, hy + 1], [hx - 8, hy - 2], [hx - 4, hy + 4]], pale) })
      p.rect(hx + 2, hy - 1, 3, 2, INK); p.rect(hx + 4, hy - 1, 1, 1, WHITE); p.rect(hx + 3, hy + 5, 3, 1, navy)
      before(p, q => crown(q, hx, hy - 4, 6)); before(p, q => feeler(q, hx + 2, hy + 6, 1, 0))
      before(p, q => { limb(q, [[cx - 1, 37 + d], [cx + 5, 43 + d], [cx + 9, 34 + d]], 4.6, skin, 3.4); q.ellipse(hx + 6.5, hy + 7, 2, 2, skin); q.line(hx + 6, hy + 6, hx + 6, hy + 3, skin) }); before(p, q => { arm8(q, [[cx - 6, 34 + d], [cx, 33 + d], [cx + 3, 39 + d]], 6, 3); q.line(cx - 2, 31 + d, cx - 2, 36 + d, gold, 2) })
      wave(); return
    }
    const hx = cx, hy = 25 + d
    veil(p, [[X(-5), 32 + d], [X(-14), 25 + v], [X(-22), 13 - v], [X(-37), 10 + w * 1.5]], 11); veil(p, [[X(5), 32 + d], [X(17), 30 - v], [X(27), 20 + v], [X(26), 9 + v], [X(37), 8 - w]], 11)
    if (!back) before(p, q => shell(q, 30, 2))
    const reach = (q: Pixels) => { limb(q, [[X(-6), 36 + d], [X(-15), 37 + d + w], [X(-24), 33 + d + w]], 4.6, skin, 3.6); q.rect(X(-21) - 1, 32 + d + w, 3, 5, hex('#9a6a80')); hand(q, X(-27), 32 + d + w, -e) }
    const suckers = (q: Pixels) => { arm8(q, [[X(6), 34 + d], [X(13), 34 + d], [X(18), 40 - v], [X(24), 38 - v], [X(23), 33 - v]], 6, 2.4); arm8(q, [[X(-5), 34 + d], [X(-12), 32 + d], [X(-15), 38 + d + v], [X(-12), 44 + v], [X(-17), 47 + v]], 6, 2.2) }
    const hairs = (q: Pixels) => { for (const k of [-1, 1]) for (let i = 0; i < 3; i++) { const a = sway(step, i * 2 + k); arm8(q, [[hx + k * 4, hy - 3 + i * 3], [hx + k * 10, hy - 5 + i * 5 + a], [hx + k * (14 - i), hy - 1 + i * 4 - a], [hx + k * (18 - i * 2), hy - 5 + i * 5 + a]], 3.6, 1.6) } }
    const sprays: Pt[] = [[-18, -5], [-17, -11], [-12, -15], [-3, -15], [3, -15], [12, -15], [17, -11], [18, -5]]
    before(p, q => fronds(q, hx, hy - 6, sprays)); before(p, hairs)
    if (back) { before(p, reach); before(p, suckers) }
    before(p, q => leg(q, cx - 4, -1)); before(p, q => leg(q, cx + 4, 1))
    before(p, q => { q.poly([[cx - 7, 34 + d], [cx + 7, 34 + d], [cx + 5, 45 + d], [cx + 8, 52 + d], [cx + 5, 58 + d], [cx, 60 + d + w * 0.5], [cx - 5, 58 + d], [cx - 8, 52 + d], [cx - 5, 45 + d]], slab(back ? navy : cloth, cx - 8, 16)) })
    if (!back) for (const k of [-1, 1]) before(p, q => { q.poly([[cx + k * 3, 33 + d], [cx + k * 7, 34 + d], [cx + k * 7, 49 + d], [cx + k * 3, 49 + d]], navy); q.line(cx + k * 3 - (k > 0 ? 0 : 1), 34 + d, cx + k * 3 - (k > 0 ? 0 : 1), 48 + d, gold) })
    p.poly([[cx - 8, 49 + d], [cx + 8, 49 + d], [cx + 4, 52 + d], [cx, 55 + d], [cx - 4, 52 + d]], gold); p.ellipse(cx, 51.5 + d, 1.6, 1.6, shine)
    if (back) { before(p, q => { q.ellipse(hx, hy, 7, 8, teal); q.poly([[hx - 6, hy + 3], [hx + 6, hy + 3], [hx + 4, hy + 14], [hx, hy + 17 + d], [hx - 4, hy + 14]], (x, y) => ((x + Math.round(Math.sin(y * 0.6 + step) * 1.2)) % 4 === 0 ? sea : teal)) }); before(p, q => crown(q, hx, hy - 4, 6.5)); before(p, q => shell(q, 30, 2)); wave(); return }
    before(p, reach); before(p, suckers); for (const k of [-1, 1]) p.line(hx + k * 11, 31 + d, hx + k * 11, 36 + d, gold, 2)
    before(p, q => { for (const k of [-1, 1]) q.poly([[hx + k * 5, hy - 1], [hx + k * 11, hy - 3], [hx + k * 5, hy + 4]], pale); q.poly([[hx - 6, hy - 5], [hx + 6, hy - 5], [hx + 6, hy + 1], [hx + 3, hy + 7], [hx, hy + 9], [hx - 3, hy + 7], [hx - 6, hy + 1]], (x, y) => (x > hx + 3 && y > hy - 3 ? shade : skin)) })
    for (const k of [-1, 1]) { const x = k < 0 ? hx - 5 : hx + 2; p.rect(x, hy - 1, 3, 2, WHITE); p.rect(k < 0 ? x + 1 : x, hy - 1, 2, 2, INK); p.rect(x, hy - 2, 3, 1, navy) }
    before(p, q => { feeler(q, hx - 4, hy + 6, -1, 0); feeler(q, hx + 4, hy + 6, 1, 1) })
    before(p, q => crown(q, hx, hy - 4, 7)); for (const k of [-1, 1]) for (let i = 0; i < 3; i++) p.rect(hx + k * 7.5 - 0.5, hy - 3 + i * 2, 1, 1, shine)
    before(p, q => { limb(q, [[cx + 7, 36 + d], [cx + 12, 44 + d], [cx + 5, 35 + d]], 4.6, skin, 3.6); q.ellipse(hx + 3, hy + 8.5, 2.6, 2, skin); q.line(hx + 2, hy + 8, hx, hy + 5, skin); q.line(hx + 4, hy + 8, hx + 2, hy + 5, lit(skin, 1.2)) }); p.rect(hx - 2, hy + 5, 2, 1, navy)
    wave()
  } },

  /** A tall black shape lit from below: a mask of gold that scowls, hair in stiff black spikes with the moon on them, a ladder of clasps down his front, and rags that glow like lampshades between his arms and his coat. */
  vampireNocturnus: { w: 72, h: 76, body: 48, glow: 0.18, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = side ? 34 : 36, e = back ? -1 : 1, foot = 74, s = legs(step), d = sink(step), X = (u: number) => cx + e * u
    const black = hex('#2b2028'), coat = hex('#43303a'), edge = hex('#6e4c48'), gold = hex('#f2b632'), shine = hex('#fff08c'), brass = hex('#b8772a'), amber = hex('#e88a2a'), blaze = hex('#ffc24a'), rust = hex('#8e4420'), moon = hex('#eaf4ee')
    // Skin thin as paper, brightest near the fires below.
    const lamp: Fill = (x, y) => { const t = y + Math.sin(x * 0.7 + step * 1.2) * 2.4; return (x * 3 + y * 2) % 17 === 0 ? rust : t > 60 ? shine : t > 53 ? blaze : t > 44 ? amber : rust }
    const rag = (q: Pixels, k: number) => { const t = sway(step, k); q.poly([[cx + k * 6, 37 + d], [cx + k * 13, 39 + d], [cx + k * 20, 51 + d], [cx + k * 22 + t, 58], [cx + k * 19, 56], [cx + k * 19 + t, 66], [cx + k * 15, 61], [cx + k * 13 + t, 70], [cx + k * 9, 64], [cx + k * 6, 69]], lamp) }
    const arm = (q: Pixels, k: number) => { const y = d - s * k, h: Pt = [cx + k * 25, 55 + y]; limb(q, [[cx + k * 11, 33 + d], [cx + k * 18, 43 + y], h], 6.6, (x, b) => ((x * k + b) % 6 < 1 ? edge : coat), 4.6); q.poly([[cx + k * 16, 42 + y], [cx + k * 24, 38 + y], [cx + k * 21, 46 + y]], black); q.ellipse(h[0], h[1] + 1, 2.8, 2.6, black); for (const u of [-2, 0.5, 3]) limb(q, [[h[0] + u * 0.6, h[1] + 2], [h[0] + k * 1 + u, h[1] + 7]], 1.8, black, 1) }
    const mane = (q: Pixels, x: number, y: number, list: Pt[]) => list.forEach(([u, t], i) => { const lit2 = i >= list.length * 0.6, r: Pt = [x + u * 0.45, y - 4], c: Pt = [x + u + sway(step, i) * 0.4, y + t]; q.poly([[r[0] - 3.6, r[1] + 1], c, [r[0] + 3.6, r[1] + 1]], lit2 ? hex('#9aa6a4') : hex('#3a3038')); q.line(r[0], r[1] - 2, c[0], c[1] + 1, lit2 ? moon : hex('#5e4c50')) })
    const clasps = (q: Pixels, x: number, wide: number) => { for (let i = 0; i < 10; i++) { const y = 34 + i * 3 + d; q.rect(x - wide, y, wide * 2, 1, i < 3 ? brass : gold); q.rect(x - wide, y, 1, 1, shine) } }
    const shoe = (q: Pixels, x: number, k: number, f: RGB, toe: number) => { const up = s * k > 0 ? 2 : 0; limb(q, [[cx + (x - cx) * 0.7, 56 + d], [x, 70 - up]], 7, f, 5); q.poly([[x - 3, 69 - up], [x + 3, 69 - up], [x + 4 + toe, foot - up], [x - 4 + Math.min(0, toe), foot - up]], black) }
    if (side) {
      const hx = cx + 3, hy = 22 + d, t = sway(step)
      before(p, q => q.poly([[cx - 4, 31 + d], [cx - 14, 30 + d], [cx - 19, 38 + d], [cx - 21 + t, 50], [cx - 17, 48], [cx - 22 + t, 62], [cx - 16, 58], [cx - 15 + t, 70], [cx - 9, 63], [cx - 4, 69], [cx, 50]], lamp))
      before(p, q => q.poly([[cx + 2, 40 + d], [cx + 10, 46 + d], [cx + 14 + t, 62], [cx + 10, 59], [cx + 8 + t, 69], [cx + 3, 62]], lamp))
      before(p, q => shoe(q, cx - s * 6 + 1, -1, lit(coat, 0.7), 3)); before(p, q => shoe(q, cx + s * 6 - 1, 1, coat, 3))
      before(p, q => q.poly([[cx - 8, 31 + d], [cx + 5, 30 + d], [cx + 8, 37 + d], [cx + 5, 48 + d], [cx + 8, 63 + d], [cx + 2, 61 + d], [cx - 2, 66 + d], [cx - 8, 60 + d], [cx - 6, 46 + d]], slab(coat, cx - 8, 15))); for (let i = 0; i < 9; i++) p.rect(cx + (i < 3 ? 4 : 2), 34 + i * 3 + d, 3, 1, i < 3 ? brass : gold)
      before(p, q => { limb(q, [[cx - 2, 34 + d], [cx - 3 - s, 45 + d], [cx + 6 - s * 3, 54 + d]], 6.6, (x, b) => ((x + b) % 6 < 1 ? edge : coat), 4.6); q.poly([[cx - 4, 42 + d], [cx - 11, 42 + d], [cx - 5, 48 + d]], black); const h: Pt = [cx + 7 - s * 3, 55 + d]; q.ellipse(h[0], h[1], 2.6, 2.4, black); for (const u of [0, 2, 4]) limb(q, [h, [h[0] + 2 + u, h[1] + 7 - u]], 1.8, black, 1) })
      before(p, q => { q.poly([[cx - 11, 35 + d], [cx - 9, 29 + d], [cx, 27 + d], [cx + 6, 31 + d], [cx + 2, 36 + d]], slab(coat, cx - 11, 17)); q.line(cx - 9, 30 + d, cx, 28 + d, edge) })
      before(p, q => mane(q, hx - 1, hy, [[-13, 1], [-15, -5], [-13, -11], [-9, -16], [-4, -19], [1, -17]]))
      before(p, q => { q.poly([[hx - 7, hy + 9], [hx - 8, hy - 5], [hx - 3, hy - 8], [hx + 3, hy - 7], [hx, hy + 1], [hx + 2, hy + 10]], black); q.poly([[hx - 2, hy - 5], [hx + 4, hy - 7], [hx + 7, hy - 2], [hx + 9, hy + 3], [hx + 6, hy + 5], [hx + 4, hy + 10], [hx, hy + 5], [hx - 2, hy]], ball(gold, hx + 2, hy, 6, 8)) })
      p.line(hx + 1, hy - 3, hx + 7, hy, INK, 2); p.rect(hx + 3, hy - 1, 4, 3, INK); p.rect(hx + 4, hy, 2, 1, shine); p.line(hx + 1, hy + 4, hx + 4, hy + 6, rust); p.rect(hx + 5, hy + 5, 1, 2, brass); return
    }
    const hx = cx, hy = 22 + d
    before(p, q => q.poly([[X(-6), 31 + d], [X(-12), 25 + d], [X(-19), 26 + d], [X(-25), 34 + d], [X(-26), 44 + d], [X(-22), 41 + d], [X(-20), 47 + d], [X(-10), 42 + d]], (x, y) => ((x * 2 + y) % 11 === 0 ? rust : y < 31 + d ? hex('#d68a44') : hex('#a85c28'))))
    for (const k of [-1, 1]) before(p, q => rag(q, k))
    if (back) for (const k of [-1, 1]) before(p, q => arm(q, k))
    for (const k of [-1, 1]) before(p, q => shoe(q, cx + k * 5, k, k < 0 ? coat : lit(coat, 0.75), 0))
    before(p, q => q.poly([[cx - 11, 31 + d], [cx + 11, 31 + d], [cx + 8, 42 + d], [cx + 6, 49 + d], [cx + 9, 62 + d], [cx + 5, 60 + d], [cx, 67 + d], [cx - 5, 60 + d], [cx - 9, 62 + d], [cx - 6, 49 + d], [cx - 8, 42 + d]], slab(coat, cx - 11, 22)))
    if (back) { p.rect(cx - 1, 33 + d, 2, 30, black); for (let i = 0; i < 6; i++) p.rect(cx - 2, 35 + i * 5 + d, 4, 1, edge) }
    else { clasps(p, cx, 3); for (const k of [-1, 1]) { p.line(cx + k * 9, 34 + d, cx + k * 5, 45 + d, edge); p.ellipse(cx + k * 6, 41 + d, 2.2, 2.2, edge); p.ellipse(cx + k * 6, 41 + d, 1.1, 1.1, black) } for (const k of [-1, 1]) before(p, q => arm(q, k)) }
    for (const k of [-1, 1]) before(p, q => { q.poly([[cx + k * 3, 31 + d], [cx + k * 6, 27 + d], [cx + k * 12, 28 + d], [cx + k * 19, 32 + d], [cx + k * 14, 36 + d], [cx + k * 7, 35 + d]], coat); q.line(cx + k * 6, 28 + d, cx + k * 16, 31 + d, edge) })
    const spikes: Pt[] = [[-14, -7], [-12, -12], [-8, -17], [-4, -15], [0, -19], [4, -18], [8, -18], [11, -13], [13, -8]]
    before(p, q => mane(q, hx, hy, back ? spikes.map(([u, t]): Pt => [-u, t]) : spikes))
    if (back) { before(p, q => { q.poly([[hx - 5, hy + 10], [hx - 9, hy + 3], [hx - 7, hy - 5], [hx - 3, hy - 8], [hx + 3, hy - 8], [hx + 7, hy - 5], [hx + 9, hy + 3], [hx + 5, hy + 10]], black); for (let i = -2; i < 3; i++) q.line(hx + i * 2.6, hy - 6, hx + i * 2.4, hy + 7, hex('#5e4c50')) }); return }
    before(p, q => { for (const k of [-1, 1]) q.poly([[hx + k * 2, hy + 12], [hx + k * 10, hy - 3], [hx + k * 9, hy + 11]], black); q.poly([[hx - 7, hy - 5], [hx - 3, hy - 7], [hx, hy - 5], [hx + 3, hy - 7], [hx + 7, hy - 5], [hx + 6, hy + 2], [hx + 3, hy + 6], [hx, hy + 12], [hx - 3, hy + 6], [hx - 6, hy + 2]], (x, y) => (x > hx + 3 ? brass : y < hy - 4 ? brass : gold)) })
    for (const k of [-1, 1]) { p.line(hx + k * 6 - (k > 0 ? 1 : 0), hy - 3, hx + k * 1.5 - (k > 0 ? 1 : 0), hy, INK, 1); p.line(hx + k * 6 - (k > 0 ? 1 : 0), hy - 2, hx + k * 1.5 - (k > 0 ? 1 : 0), hy + 1, INK, 1); p.rect(k < 0 ? hx - 5 : hx + 2, hy, 3, 2, INK); p.rect(k < 0 ? hx - 4 : hx + 2, hy, 2, 1, shine); p.line(hx + k * 5 - (k > 0 ? 1 : 0), hy + 4, hx + k * 3 - (k > 0 ? 1 : 0), hy + 6, rust) }
    p.rect(hx - 1, hy - 4, 2, 6, shine); p.rect(hx - 2, hy + 5, 1, 2, INK); p.rect(hx + 1, hy + 5, 1, 2, INK); p.rect(hx - 1, hy + 3, 2, 1, brass)
  }, spark(p, view, step) {
    const c = view === 'side' ? 34 : 36
    for (let i = 0; i < 6; i++) { const x = c + [-23, -15, -9, 10, 16, 23][i], t = 4 + 3 * Math.abs(sway(step, i * 1.7)); for (let y = 0; y < t; y++) { const wide = y === 0 ? 2 : Math.max(1, Math.min(3, Math.round((t - y) * 0.7))); p.rect(x - Math.floor(wide / 2), 74 - y, wide, 1, y < t * 0.4 ? hex('#fff3a0') : y < t * 0.75 ? hex('#ffb52e') : hex('#ef6a20')) } p.set(x + sway(step, i) * 2, 74 - t - 3 - ((step * 3 + i * 5) % 9), hex('#ffb52e')) }
  } },

  /** A goblin caught in mid-swing, one knee up, all ears, nose and teeth under a horned iron helmet: a mace with a head at either end, and the one behind him on fire. */
  goblinChieftain: { w: 80, h: 62, body: 38, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = side ? 38 : 40, e = back ? -1 : 1, s = legs(step), d = sink(step), X = (u: number) => cx + e * u
    const green = hex('#7c9a36'), pale = hex('#aac452'), moss = hex('#4f6a28'), iron = hex('#7a4238'), rim = hex('#b06a52'), dark = hex('#46262a'), steel = hex('#a9aebd'), blue = hex('#5f7f96'), rust = hex('#b5532e')
    const mail: Fill = (x, y) => { const row = Math.floor((y + 40) / 4), u = (x + 40 + (row % 2) * 3) % 6, v = (y + 40) % 4, c = Math.floor((x + 40 + (row % 2) * 3) / 6); return v === 3 - (u === 0 || u === 5 ? 2 : u === 1 || u === 4 ? 1 : 0) ? hex('#283240') : (x - cx) * e < -5 || (c * 5 + row * 3) % 7 === 0 ? (v === 1 && u === 2 ? lit(rust, 1.3) : rust) : v === 1 && (u === 2 || u === 3) ? hex('#9cbccb') : blue }
    const A: Pt = [X(-28), 22 + d + s * 2], B: Pt = [X(28), 9 + d - s * 2], at = (t: number): Pt => [A[0] + (B[0] - A[0]) * t, A[1] + (B[1] - A[1]) * t]
    const spikes = (q: Pixels, [x, y]: Pt, r: number, long: number, turn: number) => { for (let i = 0; i < 6; i++) { const a = turn + (i * Math.PI) / 3, c = Math.cos(a), b = Math.sin(a); q.poly([[x + c * r * 0.6 - b * 2, y + b * r * 0.6 + c * 2], [x + c * (r + long), y + b * (r + long)], [x + c * r * 0.6 + b * 2, y + b * r * 0.6 - c * 2]], hex('#5a4450')) } }
    const mace = (q: Pixels) => {
      bar(q, A, B, 2.6, (x, y) => ((x + y) % 7 < 2 ? dark : hex('#7c5236')))
      spikes(q, A, 6, 5, 0.3 + s * 0.3); q.ellipse(A[0], A[1], 6.4, 6.2, ball(hex('#e2501e'), A[0], A[1], 6.4, 6.2)); q.ellipse(A[0] - 0.6, A[1] - 0.6, 3.6, 3.4, hex('#ff8a2c')); q.ellipse(A[0] - 1, A[1] - 1, 1.8, 1.8, hex('#ffe27a'))
      spikes(q, B, 3, 3.4, 0.1); bar(q, at(0.9), [B[0] + e * 1.5, B[1] - 0.4], 6, steel); q.line(at(0.9)[0], at(0.9)[1] - 2, B[0] + e, B[1] - 2.4, WHITE)
    }
    const fist = (q: Pixels, [x, y]: Pt) => { q.ellipse(x, y, 3, 2.8, green); for (const u of [-1.5, 0.5]) q.line(x + u, y - 1, x + u, y + 1, moss) }
    const guard = (q: Pixels, a: Pt, b: Pt) => { limb(q, [a, b], 5.6, iron, 5); q.line(a[0], a[1] - 1, b[0], b[1] - 1, rim); const m: Pt = [(a[0] + b[0]) / 2, (a[1] + b[1]) / 2]; q.poly([[m[0] - 2, m[1] - 2], [m[0] + e * 2, m[1] - 7], [m[0] + 2, m[1] - 2]], dark) }
    const shin = (q: Pixels, hip: Pt, knee: Pt, ankle: Pt, plate: boolean, toe: number) => {
      limb(q, [hip, knee], 7, green, 6.4); limb(q, [knee, ankle], 5.4, green, 4.4); q.ellipse(knee[0] - 0.5, knee[1] - 1, 2, 1.8, pale)
      if (plate) { limb(q, [[knee[0], knee[1] + 3], [ankle[0], ankle[1] - 1]], 5.6, iron, 5); q.line(knee[0] - 1, knee[1] + 2, ankle[0] - 1, ankle[1] - 1, rim) }
      q.poly([[ankle[0] - 3, ankle[1]], [ankle[0] + 3, ankle[1]], [ankle[0] + 4 + Math.max(0, toe), ankle[1] + 4], [ankle[0] - 4 + Math.min(0, toe), ankle[1] + 4]], green); for (const u of [-3, 0, 3]) q.rect(ankle[0] + u + toe * 0.6, ankle[1] + 3, 1, 1, pale)
    }
    const hi1 = at(side ? 0.84 : 0.72), hi2 = at(side ? 0.94 : 0.84)
    if (side) {
      const hx = cx, hy = 22 + d, up = s > 0 ? 1 : 0
      before(p, mace)
      before(p, q => { limb(q, [[cx + 3, 33 + d], [cx + 24, 27 + d], hi2], 4.8, green, 4); guard(q, [cx + 24, 26 + d], [hi2[0], hi2[1] + 6]); fist(q, hi2) })
      before(p, q => shin(q, [cx - 2, 44 + d], [cx - 3 - s * 4, 50 + d], [cx - 9 - s * 3, 56 - (s < 0 ? 1 : 0)], false, 3))
      before(p, q => { q.poly([[cx - 8, 31 + d], [cx + 4, 29 + d], [cx + 7, 37 + d], [cx + 5, 47 + d], [cx - 3, 50 + d], [cx - 12, 48 + d + s], [cx - 8, 40 + d]], mail) }); p.rect(cx - 7, 42 + d, 13, 2, dark)
      before(p, q => shin(q, [cx, 45 + d], [cx + 11 + s, 42 + d], [cx + 8 + s * 4, 56 - up], true, 4))
      before(p, q => { q.poly([[hx - 2, hy + 1], [hx - 18, hy - 9 + d], [hx - 14, hy + 1], [hx - 3, hy + 6]], green); q.poly([[hx - 5, hy + 1], [hx - 15, hy - 6 + d], [hx - 12, hy + 1]], hex('#c07a4a')) })
      before(p, q => { q.ellipse(hx, hy + 1, 8, 8, ball(green, hx, hy, 8, 8)); q.poly([[hx + 5, hy - 2], [hx + 12, hy + 3], [hx + 13, hy + 7], [hx + 7, hy + 5]], pale); q.poly([[hx, hy + 6], [hx + 9, hy + 6], [hx + 8, hy + 11 + d], [hx + 2, hy + 11]], green) })
      p.rect(hx + 2, hy + 6, 7, 3, dark); for (let i = 0; i < 4; i++) p.rect(hx + 2 + i * 2, hy + 6, 1, 2, WHITE); p.rect(hx + 3, hy + 8, 1, 1, WHITE); p.rect(hx + 4, hy, 3, 2, hex('#ffd24a')); p.rect(hx + 5, hy, 2, 2, hex('#c81e1e'))
      before(p, q => { q.poly([[hx - 8, hy + 1], [hx - 9, hy - 6], [hx - 11, hy - 12], [hx - 4, hy - 9], [hx + 1, hy - 14], [hx + 3, hy - 9], [hx + 9, hy - 12], [hx + 8, hy - 3], [hx + 7, hy - 1], [hx, hy - 2], [hx - 1, hy + 7], [hx - 5, hy + 6]], iron); q.line(hx - 7, hy - 3, hx + 7, hy - 4, rim); q.line(hx + 1, hy - 12, hx + 1, hy - 5, rim) })
      before(p, q => { limb(q, [[cx - 3, 34 + d], [cx + 18, 35 + d], hi1], 5.4, green, 4.4); guard(q, [cx + 18, 33 + d], [hi1[0], hi1[1] + 8]); fist(q, hi1) }); before(p, q => q.ellipse(cx - 4, 33 + d, 4.6, 4.4, mail)); return
    }
    const hx = X(-1), hy = 22 + d, l = s > 0 ? 2 : 0, r = s < 0 ? 2 : 0
    const arms = () => { before(p, q => { limb(q, [[X(8), 34 + d], [X(18), 27 + d], hi2], 5, green, 4.2); guard(q, [X(18), 25 + d], [hi2[0], hi2[1] + 6]); fist(q, hi2) }); before(p, q => { limb(q, [[X(-8), 35 + d], [X(4), 36 + d], [X(13), 30 + d], hi1], 5.4, green, 4.4); guard(q, [X(5), 36 + d], [X(13), 30 + d]); fist(q, hi1) }) }
    before(p, mace); if (back) arms()
    before(p, q => shin(q, [X(-4), 45 + d], [X(-11), 49 + d - l], [X(-9), 56 - l], false, -e))
    if (back) before(p, q => shin(q, [X(4), 45 + d], [X(13), 44 + d - r], [X(13), 56 - r], true, e * 2))
    before(p, q => { q.poly([[X(-9), 32 + d], [X(8), 32 + d], [X(7), 41 + d], [X(9), 48 + d], [X(3), 51 + d], [X(-3), 49 + d], [X(-10), 52 + d + s], [X(-15), 48 + d + s], [X(-9), 42 + d]], mail) }); for (let i = -8; i < 8; i++) p.rect(X(i), 42 + d, 1, 2, i === 0 ? GOLD : dark)
    if (!back) before(p, q => shin(q, [X(4), 46 + d], [X(13), 42 + d - r], [X(13), 56 - r], true, e * 2))
    const ears = (q: Pixels) => { for (const k of [-1, 1]) { q.poly([[hx + k * 5, hy], [hx + k * 18, hy - 11 + d * 2], [hx + k * 15, hy + 1], [hx + k * 6, hy + 6]], green); if (!back) q.poly([[hx + k * 8, hy + 1], [hx + k * 16, hy - 8 + d * 2], [hx + k * 13, hy + 1]], hex('#c07a4a')) } }
    const helm = (q: Pixels) => { q.poly([[hx - 8, hy + 5], [hx - 9, hy - 4], [hx - 11, hy - 12], [hx - 5, hy - 9], [hx - 2, hy - 10], [hx, hy - 16], [hx + 2, hy - 10], [hx + 5, hy - 9], [hx + 11, hy - 12], [hx + 9, hy - 4], [hx + 8, hy + 5], [hx + 5, hy - 2], [hx + 2, hy - 2], [hx, hy + 1], [hx - 2, hy - 2], [hx - 5, hy - 2]], slab(iron, hx - 9, 18)); q.line(hx - 8, hy - 4, hx + 7, hy - 4, rim); q.line(hx, hy - 14, hx, hy - 1, rim); for (const k of [-1, 1]) q.rect(hx + k * 6 - 0.5, hy - 7, 1, 1, steel) }
    if (back) { before(p, ears); before(p, q => { orb(q, hx, hy + 1, 8, 8, green); q.poly([[hx - 8, hy + 4], [hx - 8, hy - 2], [hx + 8, hy - 2], [hx + 8, hy + 4], [hx + 4, hy + 7], [hx - 4, hy + 7]], iron); helm(q) }); return }
    arms(); before(p, q => q.ellipse(cx - 9, 34 + d, 4.4, 4.2, mail)); before(p, ears)
    before(p, q => { orb(q, hx, hy + 2, 8, 8.4, green) })
    p.poly([[hx - 6, hy + 5], [hx + 6, hy + 5], [hx + 4, hy + 9 + d], [hx - 4, hy + 9 + d]], dark); for (let i = 0; i < 6; i++) p.rect(hx - 5 + i * 2, hy + 5, 1, 2, WHITE); for (const u of [-3, 2]) p.rect(hx + u, hy + 7 + d, 1, 2, WHITE)
    before(p, q => q.poly([[hx - 2, hy], [hx + 2, hy], [hx + 4, hy + 5], [hx + 2, hy + 9], [hx - 1, hy + 5]], pale)); before(p, helm)
    for (const k of [-1, 1]) { const x = k < 0 ? hx - 6 : hx + 3; p.rect(x, hy + 1, 3, 2, hex('#ffd24a')); p.rect(x + 1, hy + 1, 2, 2, hex('#c81e1e')) }
  }, spark(p, view, step) {
    // The fire it drags after it: from the burning head up over him and down the other side, behind all else.
    const back = view === 'back', cx = view === 'side' ? 38 : 40, e = back ? -1 : 1, d = sink(step), s = legs(step), f = [hex('#ffd84a'), hex('#ff8a2c'), hex('#e2501e'), hex('#a8281c')]
    const at = curve([[-28, 20 + s * 2], [-20, 11], [-8, 5], [6, 4], [20, 7]].map(([u, y]): Pt => [cx + e * u, y + d]), 9), n = at.length
    at.forEach(([x, y], i) => { const t = i / n, r = 5.4 * (1 - t) + 1 + Math.sin(i * 1.9 + step * 1.6) * 0.9; for (let v = -6; v <= 6; v++) for (let u = -1; u <= 1; u++) { const a = Math.abs(v) / r + t * 0.9; if (Math.abs(v) <= r && y + v > 1 && !p.solid(x + u, y + v)) p.set(x + u, y + v, f[Math.min(3, Math.floor(a * 2.4))]) } })
    for (let i = 0; i < 9; i++) { const t = (i * 3 + step * 2) % 11, x = cx + e * (25 + Math.sin(i * 2.3 + step) * 5 + t * 0.4), y = 18 + i * 3.6 + step; if (!p.solid(x, y)) p.set(x, y, f[1 + (i % 2)]); if (i % 3 === 0 && !p.solid(x + 1, y)) p.set(x + 1, y, f[2]) }
  } },

  /** An old man as tall as the trees, in an iron mask with a moose's antlers hung with charms: a gray beard to his belt, a pale green cloak that sweeps the ground, one hand held out, and a wolf at either side. */
  masterOfTheWildHunt: { w: 88, h: 80, body: 54, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = side ? 38 : 44, e = back ? -1 : 1, foot = 77, s = legs(step), d = sink(step), w = sway(step), X = (u: number) => cx + e * u
    const green = hex('#5fb583'), leaf = hex('#8fd8a6'), deep = hex('#37805c'), horn = hex('#b89a78'), bone = hex('#e0c8a4'), mask = hex('#5b7490'), shine = hex('#a8c2d8'), night = hex('#2c3a52'), gray = hex('#b9b3b4'), white = hex('#ece8e6'), hide = hex('#8a4f30'), fur = hex('#5b5a66'), dark = hex('#33323e'), boots = hex('#54423e')
    const cloth: Fill = (x, y) => { const u = (x - cx) / (8 + (y - 28) * 0.36), v = ((u * 4.2 + 40) % 1); return v < 0.2 ? deep : v > 0.72 ? leaf : green }
    const antler = (q: Pixels, x: number, y: number, k: number, z = 1, f = horn) => {
      const P = (u: number, v: number): Pt => [x + k * u * z, y + v]
      limb(q, [P(0, 0), P(6, 0), P(12, -2)], 3.6, f, 4); q.poly([P(10, 0), P(14, 2), P(21, 0), P(26, -5), P(28, -11), P(24, -9), P(24, -15), P(20, -11), P(18, -17), P(15, -10), P(11, -14), P(11, -6)], f)
      q.line(...P(12, -1), ...P(23, -7), bone); q.line(...P(14, -3), ...P(18, -13), bone); q.line(...P(12, -4), ...P(11, -12), bone)
      for (const [u, n] of [[7, 7], [12, 5], [16, 6]]) { const t = sway(step, u) * 0.9; q.line(x + k * u * z, y + 2, x + k * u * z + t, y + 1 + n, gray); q.rect(x + k * u * z + t - 0.5, y + 1 + n, 2, 2, hex('#8a6a50')) }
    }
    const beard = (q: Pixels, x: number, y: number, wide: number, long: number) => q.poly([[x - wide, y], [x + wide, y], [x + wide + 0.5, y + long * 0.4], [x + wide * 0.6 + w * 0.5, y + long * 0.8], [x + w, y + long], [x - wide * 0.6 + w * 0.5, y + long * 0.8], [x - wide - 0.5, y + long * 0.4]], (a, b) => ((a + Math.round(Math.sin(b * 0.5 + step * 0.8) * 1)) % 3 === 0 ? gray : a > x + 2 ? hex('#cfc8c8') : white))
    const wolf = (x: number, k: number) => {
      const y = 60 + (k * s > 0 ? 1 : 0), tail = sway(step, k)
      if (back) {
        before(p, q => { for (const u of [-1, 1]) q.rect(x + u * 4 - 2, y + 4, 4, 13 - (u * k * s > 0 ? 2 : 0), dark); orb(q, x, y + 4, 7, 7.5, fur); for (const u of [-1, 1]) q.poly([[x + u, y - 5], [x + u * 5, y - 11], [x + u * 6, y - 3]], dark); q.ellipse(x, y - 3, 6, 4, fur) })
        before(p, q => limb(q, curve([[x, y + 1], [x + tail * 2, y + 7], [x + tail * 3.5, y + 13]]), 4, dark, 2.4)); return
      }
      before(p, q => limb(q, curve([[x + k * 3, y], [x + k * 8, y - 7], [x + k * 7 + tail * 2, y - 13]]), 4.4, fur, 3))
      before(p, q => { orb(q, x + k * 2, y + 2, 7, 7, fur); for (const u of [-1, 1]) { const up = u * k * s > 0 ? 2 : 0; q.rect(x + u * 4 - 2, y + 4, 4, 13 - up, u < 0 ? fur : dark); q.rect(x + u * 4 - 2, y + 16 - up, 4, 1, hex('#a9a6ae')) } })
      before(p, q => wolfFace(q, x, y + d))
    }
    const wolfSide = (x: number, t: number) => {
      const y = 62 + (t * s > 0 ? 1 : 0)
      before(p, q => {
        limb(q, curve([[x - 8, y - 2], [x - 13, y - 5 + sway(step, t)], [x - 17, y - 2 + sway(step, t) * 2]]), 4, dark, 2.4)
        for (const [u, k, f] of [[-7, -1, dark], [5, 1, dark], [-5, 1, fur], [7, -1, fur]] as [number, number, RGB][]) { const a = k * s * t; limb(q, [[x + u, y + 2], [x + u + a * 2 - 1, y + 8], [x + u + a * 4, foot - 2 - (a > 0 ? 1 : 0)]], 4, f, 2.6); q.rect(x + u + a * 4 - 1, foot - 1 - (a > 0 ? 1 : 0), 4, 1, hex('#a9a6ae')) }
        orb(q, x, y, 10, 5.6, fur); q.poly([[x + 2, y - 4], [x + 9, y - 7], [x + 11, y + 1], [x + 4, y + 4]], fur); for (let i = 0; i < 4; i++) q.line(x - 7 + i * 4, y - 5, x - 9 + i * 4, y - 3, dark)
      })
      before(p, q => { const a = x + 11, b = y - 6 + d; q.poly([[a - 4, b - 3], [a - 4, b - 10], [a + 1, b - 4]], dark); q.poly([[a - 6, b - 2], [a - 1, b - 5], [a + 4, b - 2], [a + 11, b + 1], [a + 11, b + 3], [a + 4, b + 5], [a - 4, b + 5]], fur); q.poly([[a - 3, b + 2], [a + 9, b + 2], [a + 4, b + 5], [a - 3, b + 5]], hex('#a9a6ae')); q.rect(a + 9, b, 2, 2, INK); q.rect(a + 2, b - 1, 2, 1, hex('#ffe27a')); q.rect(a + 7, b + 3, 1, 1, WHITE) })
    }
    const leg = (q: Pixels, x: number, up: number, toe: number) => { limb(q, [[x, 58 + d], [x, 72 - up]], 7.4, (_, y) => (y % 4 === 0 ? hex('#a08468') : boots), 6.4); q.poly([[x - 4, 72 - up], [x + 4, 72 - up], [x + 4 + toe, foot - up], [x - 4, foot - up]], lit(boots, 0.75)) }
    if (side) {
      const hx = cx + 3, hy = 24 + d
      wolfSide(20, -1)
      before(p, q => antler(q, hx - 1, hy - 4, 1, 0.6, lit(horn, 0.75)))
      before(p, q => leg(q, cx + 1 - s * 5, s < 0 ? 1 : 0, 3)); before(p, q => leg(q, cx + 3 + s * 5, s > 0 ? 1 : 0, 3))
      before(p, q => { q.poly([[cx - 5, 34 + d], [cx + 6, 34 + d], [cx + 9, 41 + d], [cx + 7, 49 + d], [cx + 10 + s, 64 + d], [cx - 4, 65 + d]], (x, y) => (y < 49 + d ? (y % 5 === 0 ? night : mask) : (x + 40) % 5 === 0 ? lit(hide, 0.65) : hide)) }); p.rect(cx - 3, 48 + d, 11, 2, night)
      before(p, q => { limb(q, [[cx + 2, 37 + d], [cx + 12, 38 + d], [cx + 21, 35 + d + w]], 5.6, night, 4.6); q.ellipse(cx + 23, 34.5 + d + w, 2.6, 2.2, hex('#e6b48c')); for (const [u, v] of [[6, -2], [6.5, 0.5], [5, 2.6]]) q.line(cx + 23, 34 + d + w, cx + 23 + u, 34 + d + w + v, hex('#e6b48c')); q.line(cx + 23, 33 + d + w, cx + 24, 30 + d + w, hex('#e6b48c')) })
      before(p, q => { q.poly([[cx + 3, 31 + d], [cx - 5, 31 + d], [cx - 11, 44 + d], [cx - 17, 62], [cx - 25 + w, foot - 2], [cx - 19, foot], [cx - 8, foot - 1], [cx + 1 + s, foot], [cx + 2, 58], [cx + 4, 42 + d]], cloth) })
      before(p, q => beard(q, hx + 4, hy + 4, 4, 23))
      before(p, q => { q.poly([[hx - 6, hy + 6], [hx - 7, hy - 4], [hx - 3, hy - 9], [hx + 1, hy - 13], [hx + 3, hy - 8], [hx + 6, hy - 4], [hx + 8, hy + 3], [hx + 5, hy + 7]], ball(mask, hx, hy - 1, 8, 9)) }); p.line(hx - 4, hy - 4, hx + 6, hy - 4, night); p.rect(hx + 3, hy - 1, 3, 2, INK); p.set(hx + 4, hy - 1, hex('#bfe8ff')); p.line(hx - 2, hy - 8, hx + 1, hy - 11, shine)
      before(p, q => antler(q, hx - 1, hy - 4, -1, 0.95)); before(p, q => q.ellipse(cx - 1, 34 + d, 5, 4, cloth))
      wolfSide(cx + 23, 1); return
    }
    const hx = cx, hy = 24 + d
    if (!back) before(p, q => { q.poly([[cx - 8, 31 + d], [cx + 8, 31 + d], [cx + 13, 42 + d], [cx + 19, 62], [cx + 29 + w, foot - 3], [cx + 24, foot], [cx + 10, foot - 2], [cx - 10, foot - 2], [cx - 24, foot], [cx - 29 + w, foot - 3], [cx - 19, 62], [cx - 13, 42 + d]], cloth); q.poly([[cx - 8, 34 + d], [cx + 8, 34 + d], [cx + 10, foot - 3], [cx - 10, foot - 3]], hex('#1f4a3a')) })
    const antlers = (q: Pixels) => { for (const k of [-1, 1]) antler(q, hx + k * 5, hy - 4, k) }
    for (const k of [-1, 1]) before(p, q => leg(q, cx + k * 4.5, s * k > 0 ? 2 : 0, 0))
    if (back) {
      before(p, q => { limb(q, [[X(-7), 37 + d], [X(-15), 42 + d], [X(-17), 38 + d + w]], 5.4, night, 4.6); q.ellipse(X(-17), 35 + d + w, 2.8, 2.6, hex('#e6b48c')) }); before(p, antlers)
      before(p, q => q.poly([[cx - 8, 31 + d], [cx + 8, 31 + d], [cx + 13, 42 + d], [cx + 19, 62], [cx + 29 + w, foot - 3], [cx + 24, foot], [cx + 12, foot - 2], [cx, foot], [cx - 12, foot - 2], [cx - 24, foot], [cx - 29 + w, foot - 3], [cx - 19, 62], [cx - 13, 42 + d]], cloth)); wolf(cx - 31, -1); wolf(cx + 31, 1)
      before(p, q => { q.poly([[hx - 7, hy + 7], [hx - 7, hy - 4], [hx - 3, hy - 9], [hx, hy - 14], [hx + 3, hy - 9], [hx + 7, hy - 4], [hx + 7, hy + 7], [hx, hy + 10]], slab(mask, hx - 7, 14)) }); p.rect(hx, hy - 11, 1, 18, night); p.rect(hx - 7, hy - 4, 14, 1, night); return
    }
    before(p, q => q.poly([[cx - 7, 46 + d], [cx + 7, 46 + d], [cx + 8 + s, 64 + d], [cx + 4, 66 + d], [cx, 64 + d], [cx - 4, 66 + d], [cx - 8 + s, 64 + d]], (x, y) => (Math.abs((((x - cx + 0.5) / (7 + (y - 46) * 0.08)) * 2.5 + 10.5) % 1 - 0.5) < 0.12 ? lit(hide, 0.65) : hide)))
    before(p, q => { q.poly([[cx - 8, 34 + d], [cx + 8, 34 + d], [cx + 7, 47 + d], [cx, 50 + d], [cx - 7, 47 + d]], slab(mask, cx - 8, 16)); q.rect(cx - 7, 44 + d, 14, 1, night); q.rect(cx - 6, 47 + d, 12, 1, shine) })
    before(p, antlers)
    before(p, q => beard(q, hx, hy + 4, 5.6, 24))
    before(p, q => { q.poly([[hx - 7, hy + 5], [hx - 7, hy - 4], [hx - 3, hy - 9], [hx, hy - 14], [hx + 3, hy - 9], [hx + 7, hy - 4], [hx + 7, hy + 5], [hx + 3, hy + 6], [hx, hy + 4], [hx - 3, hy + 6]], slab(mask, hx - 7, 14)) }); p.line(hx - 7, hy - 4, hx + 6, hy - 4, night); p.rect(hx, hy - 12, 1, 14, shine)
    for (const k of [-1, 1]) { const x = k < 0 ? hx - 5 : hx + 2; p.rect(x, hy - 1, 4, 3, INK); p.rect(x + 1, hy, 2, 1, hex('#bfe8ff')) }
    for (const k of [-1, 1]) before(p, q => q.poly([[cx + k * 6, 32 + d], [cx + k * 10, 33 + d], [cx + k * 14, 43 + d], [cx + k * 19, 62], [cx + k * 29 + w, foot - 3], [cx + k * 24, foot], [cx + k * 11, foot - 2], [cx + k * 10, 52]], cloth))
    // The hand comes straight at you.
    before(p, q => { limb(q, [[cx - 9, 37 + d], [cx - 11, 41 + d + w]], 7, night, 6.4); const a = cx - 12, b = 42 + d + w, c = hex('#e6b48c'); q.ellipse(a, b, 3.8, 3.4, c); for (const [u, v] of [[-4, 4], [-1.5, 6], [1.5, 6]]) limb(q, [[a + u * 0.6, b + 1], [a + u, b + v]], 2, c, 1.6); limb(q, [[a + 2, b], [a + 5.5, b + 1]], 2, c, 1.6); q.ellipse(a, b, 1.8, 1.4, hex('#c08a68')) })
    wolf(cx - 31, -1); wolf(cx + 31, 1)
  } },
} satisfies Record<string, Beast>
