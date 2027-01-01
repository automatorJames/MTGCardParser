import { type Fill, hex, lit, mix, Pixels, type RGB } from '../pixels.ts'
import { type Beast, INK, legs, sink, slab, WHITE } from './tools.ts'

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
/** A lock of hair, a tail or a horn along a curve, from one thickness to another; `f` may band it along its length. */
const rope = (p: Pixels, at: Pt[], wide: number, end: number, f: RGB | ((t: number, i: number) => RGB)) => { const c = curve(at); c.forEach(([x, y], i) => { const t = i / (c.length - 1), r = Math.max(0.6, (wide + (end - wide) * t) / 2); p.ellipse(x, y, r, r, typeof f === 'function' ? f(t, i) : f) }) }
/** A wing of quills: each from somewhere along the arm to its own tip, the first from the wrist and the last from the shoulder, a darker spine between each and the next. */
const quills = (q: Pixels, arm: Pt[], tips: Pt[], wide: number, f: (t: number, i: number) => RGB, far = 1, m = tips.length * 2 - 1) => {
  const a = curve(arm).reverse(), c = curve(tips, 8)
  for (let i = 0; i < m; i++) {
    const g = i / (m - 1), [x0, y0] = a[Math.round(g * (a.length - 1))], [x1, y1] = c[Math.round(g * (c.length - 1))], k = (i % 2 ? 0.88 : 1) * far, x2 = x0 + (x1 - x0) * k, y2 = y0 + (y1 - y0) * k, l = Math.hypot(x2 - x0, y2 - y0) || 1, nx = -(y2 - y0) / l, ny = (x2 - x0) / l
    for (let j = 0; j <= l; j += 0.5) { const t = j / l, r = (wide / 2) * (t < 0.72 ? 0.75 + t * 0.35 : Math.max(0.12, (1 - t) / 0.28)); for (let v = -r; v <= r; v += 0.5) q.set(x0 + ((x2 - x0) * j) / l + nx * v, y0 + ((y2 - y0) * j) / l + ny * v, v > r - 0.9 ? lit(f(t, i), 0.58) : f(t, i)) }
  }
}
/** Three tones on something round, lit from above and the left, in the colors given. */
const round = (x: number, y: number, rx: number, ry: number, hi: RGB, f: RGB, lo: RGB) => (u: number, v: number): RGB => { const k = ((u - x) / rx) * 0.5 + ((v - y) / ry) * 0.8; return k < -0.4 ? hi : k > 0.42 ? lo : f }

/** Where the candles of Saint Traft hang, and how tall they are; some are behind him. */
const LIGHTS = (view: string, step: number): [number, number, number, boolean][] => ([[8, 97, 19, true], [15, 100, 11, false], [99, 100, 9, false], [107, 96, 21, true], [6, 64, 9, true], [109, 64, 8, true], [78, 101, 6, false]] as [number, number, number, boolean][]).map(([x, y, tall, far], i) => [view === 'back' ? 115 - x : x, Math.min(101, Math.round(y + Math.sin((step * Math.PI) / 2 + i * 2) * 1.4)), tall, far])

/** Innistrad. */
export const INNISTRAD = {
  /** A stern young wizard with short black hair and a clockwork eyepiece, a great ribbed collar and pointed shoulders of riveted silver over a long dark coat; one forearm is a huge glass vial in silver filigree with a pale green ghost of a spell turning in it, and the other hand holds a black jointed rod. */
  snapcasterMage: { w: 102, h: 88, body: 43, glow: 0.1, paint(p, view, step) {
    const s = legs(step), d = sink(step), foot = 86, back = view === 'back', side = view === 'side', w = [0, 1, 0, -1][step % 4], e = back ? -1 : 1, cx = 51, X = (u: number) => cx + e * u
    const coat = hex('#2f3d44'), sheen = hex('#4d626a'), pit = hex('#1a2127'), silver = hex('#8d8f8e'), shine = hex('#cfcdbd'), dull = hex('#4c4f52'), skin = hex('#d3a279'), warm = hex('#efc79c'), dusk = hex('#93644a'), hair = hex('#1b1a20'), brass = hex('#b48a4a'), glass = hex('#8fd8c4'), mist = hex('#d8fff0'), deep = hex('#3f8f86'), hide = hex('#5a4232')
    const metal = (x: number, y: number, rx: number, ry: number) => round(x, y, rx, ry, shine, silver, dull)
    const rod = (at: Pt, to: Pt) => before(p, q => { bar(q, at, to, 3.4, hex('#3b3436')); q.line(at[0], at[1] - 1, to[0], to[1] - 1, hex('#6f6464')); for (const k of [0.02, 0.2, 0.4, 0.62, 0.82, 0.98]) { const x = at[0] + (to[0] - at[0]) * k, y = at[1] + (to[1] - at[1]) * k; q.ellipse(x, y, 2.6, 2.6, hex('#8a7a5c')); q.rect(x - 1, y - 1, 1, 1, shine) } })
    // The vial he wears for a forearm: from the elbow, so far along x and y.
    const vial = (x: number, y: number, dx: number, dy: number) => {
      const n = Math.hypot(dx, dy), ux = dx / n, uy = dy / n, at = (l: number, v = 0): Pt => [x + ux * l - uy * v, y + uy * l + ux * v]
      before(p, q => { for (const [l, v] of [[-4, 11], [0, 9], [4, 6]]) rope(q, [at(n - 9, -6), at(n - 3 + l, -v - 3), at(n + 3 + l, -v), at(n + 4 + l, -v + 4)], 4, 1, k => (k < 0.5 ? hex('#3a3f47') : hex('#23262b'))) })
      before(p, q => {
        bar(q, at(n - 4), at(n + 5), 11, (u, v) => (((u - x) * -uy + (v - y) * ux) < -2 ? mist : glass)); bar(q, at(n + 3), at(n + 5), 11, deep)
        bar(q, at(4), at(n - 4), 17, (u, v) => { const t = (u - x) * -uy + (v - y) * ux; return t < -7 ? WHITE : t > 6 ? deep : t > 3.5 ? hex('#64b3a5') : glass })
        rope(q, [at(n - 7, 3), at(n - 11, -4), at(n - 16, 2 + w), at(n - 20, -1 - w), at(8, 2)], 2, 3.4, mist); const [gx, gy] = at(9 + w * 0.5, 1.5); q.ellipse(gx, gy, 3.4, 3, WHITE); q.rect(gx - 2, gy - 1, 1, 2, deep); q.rect(gx + 1, gy - 1, 1, 2, deep)
        for (const l of [1, n - 5]) { bar(q, at(l - 2.6), at(l + 2.6), 21, (u, v) => { const t = (u - x) * -uy + (v - y) * ux; return Math.round(t) % 4 === 0 ? dull : t < -3 ? shine : t > 6 ? dull : silver }) }
        bar(q, at(1, 8.5), at(n - 5, 8.5), 4.4, (u, v) => ((Math.round(u) + Math.round(v)) % 4 === 0 ? dull : silver))
        for (const l of [7, n - 11]) { const [u, v] = at(l, 9); q.ellipse(u, v, 4, 4, dull); q.ellipse(u, v, 3, 3, shine); q.ellipse(u, v, 1.4, 1.4, deep) }
      })
    }
    const boot = (x: number, lift: number, f: number, toe: number) => before(p, q => { q.rect(x - 4, 72, 8, 11 - lift, lit(hex('#3a3430'), f)); q.rect(x - 4 + Math.min(0, toe), foot - 4 - lift, 8 + Math.abs(toe), 4, lit(hex('#4f443c'), f)) })
    const cuff = (x: number, y: number, rx: number, tall: number) => before(p, q => { q.rect(x - rx, y, rx * 2, tall, metal(x, y + tall / 2, rx, tall)); for (let v = 2; v < tall; v += 3) q.rect(x - rx, y + v, rx * 2, 1, dull) })
    if (side) {
      const x = 49, hx = 52, hy = 20 + d
      boot(x + 1 - s * 6, s < 0 ? 2 : 0, 0.7, 3)
      rod([x - 12, 78 + d - s], [x + 44, 54 + d + s]); before(p, q => { limb(q, [[x + 6, 42 + d], [x + 13, 53 + d], [x + 20, 62 + d]], 8, lit(coat, 0.8), 7); q.ellipse(x + 22, 64 + d, 4, 3.6, skin) })
      boot(x - 1 + s * 6, s > 0 ? 2 : 0, 1, 3)
      before(p, q => { q.poly([[x - 9, 54 + d], [x + 8, 54 + d], [x + 11 + s, 78 + d], [x - 15 - w * 2, 79 + d]], (u, v) => { const k = u - x + (v - 54) * 0.2; return k < -7 ? sheen : k > 5 ? pit : Math.round(u - (v - 54) * -0.2 - x) === -1 ? pit : coat }); q.rect(x - 15, 77 + d, 27, 1, sheen) })
      before(p, q => { q.poly([[x - 10, 34 + d], [x + 8, 34 + d], [x + 11, 44 + d], [x + 8, 56 + d], [x - 9, 56 + d]], round(x, 45 + d, 12, 14, sheen, coat, pit)); q.rect(x - 9, 54 + d, 18, 3, hide); q.rect(x + 5, 53 + d, 4, 5, brass); for (const v of [60, 65, 70]) q.rect(x + 7, v + d, 2, 2, brass) })
      before(p, q => { q.poly([[x - 9, 30 + d], [x + 8, 29 + d], [x + 14, 37 + d], [x + 11, 46 + d], [x + 2, 43 + d], [x - 10, 41 + d]], metal(x, 36 + d, 14, 11)); for (const v of [33, 37, 41]) q.line(x + 3, v + d, x + 12, v + d + 1, dull) })
      before(p, q => { q.ellipse(hx, hy, 9, 11, round(hx, hy, 9, 11, warm, skin, dusk)); q.poly([[hx + 7, hy - 2], [hx + 12, hy + 3], [hx + 7, hy + 5]], skin); q.rect(hx + 4, hy + 7, 5, 1, dusk); q.ellipse(hx - 2, hy + 1, 2, 3, warm); q.rect(hx - 2, hy + 1, 1, 2, dusk)
        q.poly([[hx - 9, hy + 5], [hx - 10, hy - 5], [hx - 6, hy - 12], [hx + 3, hy - 13], [hx + 9, hy - 9], [hx + 9, hy - 5], [hx + 3, hy - 6], [hx - 3, hy - 3], [hx - 4, hy + 5]], hair); q.line(hx - 4, hy - 10, hx + 4, hy - 10, hex('#484656'))
        q.rect(hx + 3, hy - 3, 6, 1, hair); q.line(hx - 8, hy - 1, hx + 9, hy, brass); q.ellipse(hx + 7, hy + 1, 3.4, 3.4, brass); q.ellipse(hx + 7, hy + 1, 2.3, 2.3, WHITE); q.rect(hx + 7, hy, 1, 2, INK) })
      before(p, q => { q.ellipse(hx + 11, hy, 2.4, 3, brass); q.ellipse(hx + 11.5, hy, 1.4, 2, glass) })
      before(p, q => { q.poly([[x - 9, 25 + d], [x - 4, 24 + d], [x + 1, 31 + d], [x + 8, 31 + d], [x + 9, 35 + d], [x - 8, 38 + d]], metal(x, 31 + d, 10, 7)); q.line(x - 6, 26 + d, x + 1, 34 + d, dull) })
      before(p, q => limb(q, [[x - 2, 41 + d], [x - 3 + s, 50 + d], [x + 2 + s * 2, 54 + d]], 10, round(x - 2, 48 + d, 7, 10, sheen, coat, pit)))
      vial(x + 1 + s * 2, 50 + d, 23, 20 + s)
      before(p, q => { q.poly([[x - 9, 37 + d], [x + 3, 34 + d], [x + 8, 40 + d], [x - 1, 52 + d], [x - 11, 45 + d]], metal(x - 2, 42 + d, 11, 9)); q.line(x - 7, 42 + d, x + 4, 39 + d, dull); q.line(x - 5, 46 + d, x + 3, 43 + d, dull); q.rect(x - 2, 48 + d, 2, 2, shine) })
      return
    }
    const hy = 20 + d
    for (const u of [-1, 1]) boot(X(u * 6), u * s > 0 ? 3 : 0, u > 0 ? 0.85 : 1, e * u * 2)
    if (back) { rod([X(-10), 80 + d - s], [X(42), 50 + d + s]); before(p, q => limb(q, [[X(16), 42 + d], [X(21), 52 + d], [X(15), 62 + d]], 10, round(X(18), 50 + d, 9, 12, sheen, coat, pit), 8)) }
    before(p, q => {
      q.poly([[cx - 11, 54 + d], [cx + 11, 54 + d], [cx + 17 + w, 79 + d], [cx - 17 + w, 79 + d]], (u, v) => { const t = (u - cx) / (11 + (v - 54) * 0.25); return Math.abs(t) < 0.07 ? pit : t < -0.72 ? sheen : t > 0.62 ? pit : Math.abs(Math.abs(t) - 0.45) < 0.045 ? pit : coat }); q.rect(cx - 17 + w, 77 + d, 34, 1, sheen)
      if (!back) for (const v of [61, 67, 73]) for (const u of [-3, 3]) { q.rect(X(u) - 1, v + d, 3, 3, silver); q.rect(X(u) - 1, v + d, 1, 1, shine) }
    })
    before(p, q => {
      q.poly([[cx - 13, 36 + d], [cx + 13, 36 + d], [cx + 11, 57 + d], [cx - 11, 57 + d]], slab(coat, cx - 13, 26)); q.rect(cx - 11, 53 + d, 22, 4, hide); if (back) { q.rect(cx - 1, 38 + d, 2, 15, pit); return }
      q.rect(cx - 3, 52 + d, 7, 6, brass); q.rect(cx - 1, 54 + d, 3, 2, pit); for (const u of [-6, 5]) q.rect(cx + u, 44 + d, 2, 9, pit)
    })
    before(p, q => { q.rect(X(-10) - 4, 57 + d, 9, 9, round(X(-10), 61 + d, 5, 6, lit(hide, 1.35), hide, lit(hide, 0.6))); q.rect(X(-10) - 4, 60 + d, 9, 1, hex('#2e211a')); q.rect(X(-10), 60 + d, 2, 2, brass) })
    before(p, q => limb(q, [[X(-16), 42 + d], [X(-21), 50 + d]], 11, round(X(-18), 46 + d, 9, 9, sheen, coat, pit)))
    if (!back) {
      before(p, q => { limb(q, [[X(16), 42 + d], [X(22), 52 + d], [X(18), 58 + d]], 11, round(X(19), 50 + d, 9, 11, sheen, coat, pit), 9); for (const v of [47, 50, 53]) q.line(X(16), v + d, X(25), v + d - 1, pit) })
      rod([X(-9), 80 + d - s], [X(43), 50 + d + s]); cuff(X(16), 56 + d, 5, 8); before(p, q => { q.ellipse(X(14), 66 + d, 5, 4, round(X(14), 66 + d, 5, 4, warm, skin, dusk)); for (const u of [-2, 1]) q.rect(X(14) + u, 65 + d, 1, 4, dusk) })
    }
    vial(X(-23), 46 + d, -e * 13, 29 + s)
    // The collar stands up about his jaw.
    for (const u of [-1, 1]) before(p, q => { q.poly([[X(u * 9), 35 + d], [X(u * 20), 31 + d], [X(u * 25), 38 + d], [X(u * 33), 46 + d], [X(u * 22), 47 + d], [X(u * 12), 50 + d]], metal(X(u * 20), 40 + d, 14, 9)); q.line(X(u * 12), 46 + d, X(u * 29), 44 + d, dull); q.line(X(u * 14), 41 + d, X(u * 23), 37 + d, dull); q.line(X(u * 20), 33 + d, X(u * 26), 42 + d, shine); for (const [m, n] of [[15, 38], [18, 44], [25, 43]]) q.rect(X(u * m), n + d, 1, 1, INK) })
    if (back) {
      before(p, q => { q.ellipse(cx, hy, 10, 11.5, hair); q.rect(cx - 5, hy + 8, 10, 5, skin); q.poly([[cx - 10, hy + 2], [cx + 10, hy + 2], [cx + 7, hy + 9], [cx - 7, hy + 9]], hair); for (const u of [-1, 1]) q.ellipse(cx + u * 10, hy + 1, 1.6, 3, skin); q.line(cx - 6, hy - 7, cx + 1, hy - 9, hex('#484656')); q.rect(cx - 10, hy, 20, 1, brass) })
      before(p, q => { q.poly([[cx - 13, 28 + d], [cx - 6, 31 + d], [cx + 6, 31 + d], [cx + 13, 28 + d], [cx + 14, 42 + d], [cx, 50 + d], [cx - 14, 42 + d]], metal(cx, 37 + d, 15, 11)); q.rect(cx - 1, 32 + d, 2, 15, dull); for (const u of [-1, 1]) q.line(cx + u * 6, 33 + d, cx + u * 7, 44 + d, dull) }); return
    }
    before(p, q => { q.rect(cx - 9, 27 + d, 18, 9, pit); q.rect(cx - 4, hy + 8, 8, 6, dusk) })
    before(p, q => {
      q.ellipse(cx, hy, 9.5, 11.5, round(cx, hy, 10, 12, warm, skin, dusk)); for (const u of [-1, 1]) q.ellipse(cx + u * 10, hy + 1, 1.8, 3, u < 0 ? warm : dusk)
      q.poly([[cx - 10, hy], [cx - 11, hy - 7], [cx - 7, hy - 13], [cx + 4, hy - 14], [cx + 10, hy - 9], [cx + 10, hy], [cx + 8, hy - 5], [cx - 3, hy - 7], [cx - 8, hy - 4]], hair); q.line(cx - 5, hy - 11, cx + 4, hy - 12, hex('#484656'))
      q.line(cx - 7, hy - 4, cx - 2, hy - 3, hair); q.line(cx + 2, hy - 3, cx + 7, hy - 4, hair); q.rect(cx - 1, hy + 4, 3, 1, dusk); q.rect(cx - 3, hy + 7, 6, 1, hex('#8a4f44'))
      q.rect(cx - 10, hy - 1, 20, 1, brass)
      q.ellipse(cx - 4.5, hy + 0.5, 3.6, 3.6, brass); q.ellipse(cx - 4.5, hy + 0.5, 2.5, 2.5, hex('#fff6e6')); q.rect(cx - 5, hy, 2, 2, INK)
    })
    before(p, q => { q.ellipse(cx + 5, hy, 4.6, 4.6, metal(cx + 5, hy, 5, 5)); q.ellipse(cx + 5, hy, 3.1, 3.1, deep); q.ellipse(cx + 5, hy, 2, 2, glass); q.rect(cx + 4, hy - 1, 1, 1, WHITE); q.ellipse(cx + 11, hy - 1, 2.6, 2.6, brass); q.rect(cx + 10, hy - 2, 2, 2, glass); q.rect(cx + 6, hy - 7, 1, 3, brass); q.rect(cx + 10, hy - 6, 1, 3, brass) })
    before(p, q => {
      q.poly([[cx - 14, 25 + d], [cx - 9, 27 + d], [cx - 4, 35 + d], [cx, 36 + d], [cx + 4, 35 + d], [cx + 9, 27 + d], [cx + 14, 25 + d], [cx + 14, 40 + d], [cx + 7, 48 + d], [cx, 51 + d], [cx - 7, 48 + d], [cx - 14, 40 + d]], metal(cx, 38 + d, 15, 13))
      q.ellipse(cx, 43 + d, 6, 5.5, pit); for (const u of [-4, -2, 0, 2, 4]) q.line(cx + u * 0.7, 39 + d, cx + u, 46 + d - Math.abs(u) * 0.4, u ? silver : shine); for (const u of [-1, 1]) { q.line(cx + u * 12, 29 + d, cx + u * 6, 37 + d, dull); q.line(cx + u * 12, 38 + d, cx + u * 7, 45 + d, dull); q.rect(cx + u * 9, 39 + d, 1, 1, INK) }
    })
  }, spark(p, view, step) {
    const d = sink(step), e = view === 'back' ? -1 : 1, lens = [WHITE, hex('#8fd8c4'), hex('#8fd8c4'), WHITE][step % 4]; if (view === 'front') p.rect(55, 19 + d, 2, 1, lens)
    const [x, y] = view === 'side' ? [66, 51] : [51 - e * 32, 48]; for (let i = 0; i < 4; i++) { const k = (step + i * 2) % 4; p.set(x + [-9, 7, 1, -6][i], y - 4 - k * 3 + [3, 1, -3, -6][i], k > 2 ? hex('#8fd8c4') : hex('#d8fff0')) }
  } },
  /** A pale warrior's ghost, seated as if his throne were still there, head bowed in thought over a silver clasp, one hand on the hilt of a great sword that stands on its point; behind him leans his hooded angel, all veils and wings, and candles burn around them both. */
  geistOfSaintTraft: { w: 116, h: 104, body: 48, glow: 0.3, paint(p, view, step) {
    const d = [0, 1, 2, 1][step % 4], foot = 102, back = view === 'back', side = view === 'side', a = (step * Math.PI) / 2, e = back ? -1 : 1, cx = 56, X = (u: number) => cx + e * u
    const pale = hex('#d5d6da'), white = hex('#f8f7f4'), shade = hex('#8c8d9a'), cloth = hex('#565a5c'), fold = hex('#7e8382'), dark = hex('#34383d'), veil = hex('#b4b6c0'), dim = hex('#7f818f'), gloom = hex('#565868'), steel = hex('#a5a7ad'), wax = hex('#f0dca6'), melt = hex('#c79a55')
    const wing = (root: Pt, dir: number, t = 1) => before(p, q => {
      const f = Math.sin(a) * 2, at = (u: number, v: number): Pt => [root[0] + dir * u, root[1] + v]
      const arm = [at(0, 4), at(6, -8), at(15, -15 - f), at(25, -13 - f)], tips = [at(33, -8 - f), at(33, 8 - f), at(27, 23), at(17, 33), at(7, 36)]
      quills(q, arm, tips, 6, (k, i) => lit(k > 0.8 ? white : k < 0.3 ? shade : i % 2 ? veil : pale, t)); quills(q, arm, [at(29, -6 - f), at(25, 5), at(16, 14), at(5, 18)], 5, k => lit(k > 0.75 ? white : veil, t))
      rope(q, arm, 5, 3, lit(white, t))
    })
    // A hood, and in it a face that says nothing.
    const angel = (x: number, y: number) => {
      before(p, q => { q.poly([[x - 8, y + 10], [x + 8, y + 10], [x + 15, y + 30], [x + 18, y + 52], [x + 11, y + 48], [x + 5, y + 56], [x - 2, y + 49], [x - 8, y + 57], [x - 12, y + 48], [x - 18, y + 52], [x - 14, y + 28]], (u, v) => { const k = Math.sin((u - x) * 0.75 + Math.sin(v * 0.12 + a) * 1.2); return v > y + 46 ? dim : k > 0.5 ? veil : k < -0.55 ? gloom : dim }) })
      before(p, q => { q.poly([[x - 2, y - 11], [x + 4, y - 11], [x + 10, y - 3], [x + 11, y + 11], [x + 5, y + 15], [x - 5, y + 15], [x - 11, y + 11], [x - 9, y - 4]], round(x, y, 11, 14, white, veil, dim)); if (back) { q.line(x, y - 8, x - 1, y + 13, dim); return }
        const m = side ? x + 4 : x; q.ellipse(m, y + 2, side ? 5.5 : 7, 9, gloom); q.ellipse(m, y + 3, side ? 4.4 : 5, 7, pale); q.ellipse(m + (side ? 2 : -2.5), y + 2, 1.8, 1.6, hex('#3f4150')); if (!side) q.ellipse(m + 2.5, y + 2, 1.8, 1.6, hex('#3f4150')); q.rect(m - 1 + (side ? 2 : 0), y + 7, 3, 1, gloom); q.rect(m - 4, y - 4, 8, 2, gloom) })
    }
    const staff = (x: number, y: number) => before(p, q => { q.rect(x - 1, y, 2, 54, shade); q.rect(x - 1, y, 1, 54, pale); q.ellipse(x, y, 3, 4, pale); q.ellipse(x, y, 1.4, 2.2, gloom) })
    const sword = (x: number, y: number) => before(p, q => { q.ellipse(x, y - 8, 2.6, 2.6, steel); q.rect(x - 1, y - 6, 3, 13, dark); q.poly([[x - 4, y + 8], [x + 5, y + 8], [x + 4, 91], [x + 0.5, 97], [x - 3, 91]], u => (u < x - 1 ? white : u > x + 1 ? shade : steel)); q.rect(x, y + 12, 1, 42, dim); q.rect(x - 8, y + 6, 17, 3, slab(steel, x - 8, 17)); q.rect(x - 8, y + 8, 17, 1, shade) })
    const fist = (x: number, y: number) => before(p, q => { q.ellipse(x, y, 4.6, 4.4, round(x, y, 5, 5, white, pale, shade)); for (const v of [-2, 0, 2]) q.rect(x - 2, y + v, 5, 1, shade) })
    // He is there down to the knees, and less and less below them.
    const garb = (x: number, y: number, rx: number, ry: number): Fill => (u, v) => mix(round(x, y, rx, ry, fold, cloth, dark)(u, v), veil, Math.max(0, Math.min(0.8, Math.floor((v - 72) / 4) * 0.13)))
    const mist = (l: number, r: number) => before(p, q => { for (let i = 0; i < 9; i++) { const k = i / 8, x = l + (r - l) * k; const y = foot - 3 - Math.sin(k * 3.1) * 2 + Math.sin(a + i * 1.9); q.ellipse(x, y, 6 + (i % 3) * 1.5, 3.6, (_, v) => (v < y - 1 ? pale : v > y + 1 ? dim : veil)) } })
    const candle = (x: number, y: number, tall: number) => before(p, q => { q.rect(x - 2, y - tall, 4, tall, slab(wax, x - 2, 4)); q.rect(x - 2, y - 1, 4, 1, melt); q.rect(x - 2, y - tall + 1, 1, tall * 0.5, WHITE); q.rect(x + 1, y - tall + 3, 2, 3, wax) })
    const lights = (far: boolean) => LIGHTS(view, step).filter(c => c[3] === far).forEach(([x, y, tall]) => candle(x, y, tall))
    lights(true)
    if (side) {
      wing([38, 30 + d], -1, 0.8); angel(38, 24 + d); wing([36, 34 + d], -1); staff(53, 14 + d); mist(24, 90)
      const x = 52, y = d + 6, hx = 64, hy = 31 + y
      before(p, q => { limb(q, [[x + 3, 69 + y], [x + 24, 67 + y], [x + 24, 92]], 11, lit(cloth, 0.7), 8); q.rect(x + 19, 93, 14, 5, dim) })
      before(p, q => { q.poly([[x - 7, 74 + y], [x - 6, 56 + y], [x - 3, 45 + y], [x + 6, 41 + y], [x + 14, 45 + y], [x + 14, 56 + y], [x + 9, 74 + y]], garb(x + 2, 56 + y, 13, 18)); for (const v of [50, 55, 60]) q.line(x - 3, v + y + 2, x + 12, v + y, dark) })
      before(p, q => { limb(q, [[x + 1, 71 + y], [x + 21, 71 + y], [x + 18, 92]], 13, garb(x + 12, 72 + y, 16, 13), 8); q.poly([[x + 12, 91], [x + 21, 91], [x + 28, 96], [x + 28, 99], [x + 12, 99]], shade); q.line(x + 13, 93, x + 21, 93, veil) })
      before(p, q => { bar(q, [x + 6, 44 + y], [hx - 2, hy + 6], 9, pale); q.poly([[hx - 8, hy - 6], [hx - 2, hy - 11], [hx + 6, hy - 9], [hx + 10, hy - 3], [hx + 10, hy + 2], [hx + 13, hy + 7], [hx + 9, hy + 8], [hx + 9, hy + 11], [hx + 4, hy + 13], [hx - 3, hy + 8], [hx - 8, hy + 3]], round(hx, hy, 11, 12, white, pale, shade)); q.line(hx + 4, hy + 2, hx + 9, hy + 1, INK); q.rect(hx + 5, hy + 4, 4, 2, dark); q.rect(hx + 5, hy + 10, 4, 1, shade); q.ellipse(hx - 2, hy + 3, 2, 3, white); q.rect(hx - 2, hy + 3, 1, 2, shade)
        q.poly([[hx - 9, hy + 3], [hx - 9, hy - 6], [hx - 3, hy - 13], [hx + 7, hy - 11], [hx + 9, hy - 6], [hx + 2, hy - 7], [hx - 3, hy - 2], [hx - 5, hy + 5]], (u, v) => ((Math.round(u) + Math.round(v)) % 3 ? gloom : dim)) })
      before(p, q => { q.ellipse(x + 15, 53 + y, 3, 3.4, white); q.ellipse(x + 15, 53 + y, 1.3, 1.6, dark) })
      sword(82, 50 + y); before(p, q => limb(q, [[x + 3, 49 + y], [x + 9, 60 + y], [80, 50 + y]], 9, garb(x + 9, 55 + y, 16, 9), 6)); fist(82, 50 + y); lights(false); return
    }
    const ax = X(back ? 13 : 17), ay = 20 + d, y = d + 6
    const ghost = () => {
      const hx = X(-9), hy = 32 + y
      if (!back) { before(p, q => { q.poly([[cx - 13, 47 + y], [cx - 5, 43 + y], [cx + 4, 43 + y], [cx + 13, 47 + y], [cx + 11, 72 + y], [cx - 11, 72 + y]], garb(cx, 58 + y, 14, 18)); for (const v of [53, 58, 63]) { q.line(cx - 10, v + y - 1, cx, v + y + 1, dark); q.line(cx, v + y + 1, cx + 10, v + y - 1, dark) } })
        for (const u of [-1, 1]) before(p, q => { limb(q, [[cx + u * 6, 70 + y], [cx + u * 11, 74 + y], [cx + u * 10, 94]], 13, garb(cx + u * 10, 76 + y, 9, 14), 9); q.rect(cx + u * 10 - 5, 93, 11, 7, shade); q.rect(cx + u * 10 - 5, 93, 11, 1, veil) })
        before(p, q => { limb(q, [[cx + 13, 50 + y], [cx + 19, 61 + y], [cx + 8, 67 + y]], 9, garb(cx + 15, 57 + y, 9, 11), 6); q.ellipse(cx + 4, 68 + y, 5, 3.4, round(cx + 4, 68 + y, 5, 4, white, pale, shade)); q.rect(cx, 69 + y, 7, 1, shade) })
      } else before(p, q => { q.poly([[cx - 13, 47 + y], [cx + 13, 47 + y], [cx + 12, 78 + y], [cx + 6, 86 + y], [cx, 79 + y], [cx - 6, 87 + y], [cx - 12, 78 + y]], garb(cx, 60 + y, 14, 20)); q.rect(cx - 1, 50 + y, 2, 24, dark) })
      // His head is bowed: much crown, and the face low.
      before(p, q => { q.rect(hx - 4, hy + 6, 8, 9, shade); q.ellipse(hx, hy, 9.5, 11.5, round(hx, hy, 10, 12, white, pale, shade)); for (const u of [-1, 1]) q.ellipse(hx + u * 9.5, hy + 1, 1.8, 3, u < 0 ? white : shade)
        if (back) { q.ellipse(hx, hy - 2, 10, 10.5, (u, v) => ((Math.round(u) + Math.round(v)) % 3 ? gloom : dim)); return }
        q.poly([[hx - 10, hy + 1], [hx - 10, hy - 7], [hx - 5, hy - 12], [hx + 5, hy - 12], [hx + 10, hy - 7], [hx + 10, hy + 1], [hx + 8, hy - 5], [hx + 4, hy - 7], [hx, hy - 6], [hx - 4, hy - 7], [hx - 8, hy - 5]], (u, v) => ((Math.round(u) + Math.round(v)) % 3 ? gloom : dim))
        for (const u of [-1, 1]) { q.line(hx + u * 7, hy + 2, hx + u * 2, hy, INK); q.rect(hx + u * 4.5 - 2, hy + 3, 4, 2, gloom) } q.rect(hx - 1, hy + 2, 2, 5, white); q.rect(hx + 1, hy + 5, 1, 2, shade); q.rect(hx - 3, hy + 9, 6, 1, gloom) })
      if (!back) before(p, q => { q.line(cx - 8, 46 + y, cx - 2, 52 + y, pale); q.line(cx + 6, 46 + y, cx, 52 + y, pale); q.ellipse(cx - 1, 55 + y, 4, 4, white); q.ellipse(cx - 1, 55 + y, 2, 2.2, dark); q.rect(cx - 2, 57 + y, 2, 3, dark); q.rect(cx - 5, 58 + y, 3, 2, white); q.rect(cx, 58 + y, 3, 2, white) })
      const sx = X(-26); sword(sx, 46 + y); before(p, q => limb(q, [[X(-12), 51 + y], [X(-20), 60 + y], [X(-25), 48 + y]], 9, garb(X(-18), 54 + y, 10, 10), 6)); fist(sx, 46 + y)
    }
    if (back) { ghost(); mist(20, 94); staff(X(34), 12 + d); angel(ax, ay); wing([ax + 5, 30 + d], 1); wing([ax - 5, 30 + d], -1) }
    else { wing([ax + 5, 30 + d], 1); wing([ax - 5, 30 + d], -1); angel(ax, ay); staff(X(35), 14 + d); mist(20, 94); ghost() }
    lights(false)
  }, spark(p, view, step) {
    for (const [x, y, tall] of LIGHTS(view, step)) { const t = y - tall - 3, k = Math.round(Math.sin(step * 1.9 + x)); p.ellipse(x + 0.5, t - 2, 2, 3, hex('#ff9f3c')); p.rect(x, t - 6, 1, 3, hex('#ffc65a')); p.set(x + k, t - 7, hex('#ffb04a')); p.rect(x - 0, t - 3, 1, 3, hex('#fff7cf')) }
  } },
  /** A vampire noblewoman adrift in the air, chin up and quite sure of herself: a great mane of red hair hung with black thorns, a black gown of feathers and scales, one hand lifting its grey silk off tiers of white ruffles and bare feet, the other holding out a glass of something red. */
  oliviaVoldaren: { w: 104, h: 98, body: 46, flies: true, glow: 0.06, paint(p, view, step) {
    const d = [0, 1, 2, 1][step % 4], back = view === 'back', side = view === 'side', a = (step * Math.PI) / 2, w = [0, 1.5, 0, -1.5][step % 4], e = back ? -1 : 1, cx = 52, X = (u: number) => cx + e * u
    const skin = hex('#e6d9cf'), fair = hex('#fbf3ea'), dusk = hex('#a98f8c'), red = hex('#b8371c'), fire = hex('#dc5826'), rust = hex('#6f1d16'), black = hex('#2b2830'), sheen = hex('#55505e'), pit = hex('#16141a'), silk = hex('#7d7a80'), light = hex('#aaa6a8'), deep = hex('#4d4a53'), lace = hex('#f0ebe2'), crease = hex('#b9b0a8'), wine = hex('#a3142a')
    const lock = (q: Pixels, at: Pt[], wide: number, i: number) => { const c = at.map(([u, v], j) => [u + Math.sin(a + i * 1.3 + j) * j * 0.6, v + Math.cos(a + i + j) * j * 0.4] as Pt); rope(q, c, wide + 1.4, 1.5, rust); rope(q, c.map(([u, v]) => [u - 0.6, v - 0.8] as Pt), wide, 1, t => (t > 0.82 ? red : i % 2 ? red : fire)) }
    const thorn = (q: Pixels, at: Pt[]) => rope(q, at, 2.6, 0.8, k => (k < 0.3 ? sheen : pit))
    // Black feathers all along an arm, each tip standing off it.
    const sleeve = (at: Pt[], out: number) => before(p, q => { const c = curve(at, 7); c.forEach(([x, y], i) => { if (i % 2 === 0) q.poly([[x - 2, y - 3], [x + 2, y + 3], [x + out * 9, y + 6]], i % 4 ? sheen : black) }); limb(q, at, 8, (u, v) => ((Math.round(u) * Math.sign(out) + Math.round(v) + 600) % 6 < 2 ? sheen : black), 6.5) })
    const goblet = (x: number, y: number) => before(p, q => { const t = e * (1 + w * 0.5); q.poly([[x - 5, y - 11], [x + 5, y - 11], [x + 5, y - 6], [x + 2, y - 2], [x - 2, y - 2], [x - 5, y - 6]], hex('#dfe3e2')); q.poly([[x - 4, y - 7 - t], [x + 4, y - 7 + t], [x + 4, y - 5], [x + 2, y - 3], [x - 2, y - 3], [x - 4, y - 5]], wine); q.rect(x - 4, y - 10, 1, 4, WHITE); q.rect(x - 0.5, y - 2, 1, 9, hex('#dfe3e2')); q.rect(x - 3, y + 7, 7, 1, WHITE) })
    const hand = (x: number, y: number, r = 3.4) => before(p, q => { q.ellipse(x, y, r, r - 0.4, round(x, y, r, r, fair, skin, dusk)); q.rect(x - 1, y + 1, 3, 1, dusk) })
    const scale = (x: number, y: number, rx: number, ry: number): Fill => (u, v) => { const k = round(x, y, rx, ry, sheen, black, pit)(u, v); return (Math.round(u) + (Math.floor(v / 3) % 2) * 2) % 4 === 0 && Math.round(v) % 3 === 0 ? lit(k, 1.16) : k }
    const ruffles = (top: Pt[], n: number, fall: number) => before(p, q => { for (let r = n - 1; r >= 0; r--) { const c = curve(top, 8); c.forEach(([x, y], i) => { const k = (r + 1) / n, v = y + fall * k + Math.sin(i * 1.15 + r * 2 + a) * 1.7; q.rect(x - 1, v - fall / n - 3, 3, fall / n + 3, i % 4 === 0 ? crease : i % 4 === 1 ? skin : lace); q.rect(x - 1, v - 1, 3, 1, (i + r) % 3 ? crease : WHITE) }) } })
    const foot = (x: number, y: number, dx: number) => before(p, q => { limb(q, [[x - dx * 4, y - 5], [x - dx, y], [x + dx * 3, y + 2]], 4.4, round(x, y - 2, 6, 6, fair, skin, dusk), 2.6) })
    if (side) {
      const x = 58, hx = 64, hy = 21 + d, y = d
      before(p, q => [[[-4, -4], [-18, -4], [-29, 2], [-40, -2]], [[-3, 2], [-16, 6], [-26, 14], [-36, 13]], [[-4, 6], [-12, 15], [-20, 25], [-29, 27]], [[0, -8], [-14, -11], [-25, -7], [-33, -10]], [[-3, 4], [-15, 2], [-25, 7], [-38, 6]]].forEach((c, i) => lock(q, c.map(([u, v]) => [hx + u, hy + v] as Pt), 9, i)))
      goblet(93, 30 + y); before(p, q => { limb(q, [[x + 7, 40 + y], [x + 17, 44 + y], [90, 35 + y]], 5, lit(skin, 0.9), 4) }); sleeve([[x + 6, 40 + y], [x + 16, 45 + y], [x + 24, 41 + y]], -0.8); hand(92, 34 + y)
            ruffles([[x + 1, 76], [x - 10, 78 + w * 0.5], [x - 22, 78], [x - 32, 80 + w]], 3, 13)
      before(p, q => { q.poly([...curve([[x - 7, 54 + y], [x - 17, 62 + y], [x - 30, 72 + w], [x - 46, 84 + w * 1.5]], 6), ...curve([[x - 34, 86 + w], [x - 16, 82], [x + 2, 80], [x + 8, 66 + y], [x + 7, 54 + y]], 6)], (u, v) => { const k = (u - (x - 46)) / 54, m = v - (84 - k * 34) ; return m < 3 ? sheen : k > 0.62 ? (Math.sin((u + v * 0.5) * 0.7) > 0.4 ? light : Math.sin((u + v * 0.5) * 0.7) < -0.5 ? deep : silk) : Math.sin((u + v) * 0.45) > 0.6 ? sheen : Math.round(u + v * 2) % 7 === 0 ? hex('#3d3945') : black }); q.line(x - 12, 62 + y, x - 27, 82, crease) })
      foot(15 - w, 89 - y * 0.5, -1); foot(21 - w * 0.5, 93 - y * 0.5, -1)
      before(p, q => { q.poly([[x - 6, 56 + y], [x - 6, 48 + y], [x - 5, 38 + y], [x + 3, 34 + y], [x + 9, 39 + y], [x + 9, 45 + y], [x + 5, 50 + y], [x + 7, 57 + y]], scale(x + 1, 46 + y, 9, 12)); q.rect(x - 6, 54 + y, 13, 2, sheen) })
      before(p, q => { q.poly([[hx - 7, hy + 6], [hx, hy + 9], [hx + 1, hy + 18], [hx - 8, hy + 18]], skin); q.poly([[hx - 6, hy - 8], [hx + 2, hy - 11], [hx + 8, hy - 7], [hx + 9, hy - 2], [hx + 13, hy + 1], [hx + 9, hy + 3], [hx + 10, hy + 5], [hx + 7, hy + 9], [hx, hy + 9], [hx - 6, hy + 4]], round(hx + 1, hy, 10, 11, fair, skin, dusk)); q.line(hx + 4, hy - 4, hx + 9, hy - 5, rust); q.line(hx + 4, hy - 2, hx + 9, hy - 2, INK); q.rect(hx + 6, hy - 1, 2, 1, wine); q.rect(hx + 7, hy + 4, 3, 1, wine); q.rect(hx + 7, hy + 5, 2, 1, wine); q.line(hx + 4, hy + 4, hx + 6, hy + 4, wine); q.ellipse(hx - 1, hy + 1, 1.6, 2.8, fair) })
      before(p, q => { lock(q, [[hx + 3, hy - 11], [hx - 4, hy - 13], [hx - 11, hy - 10], [hx - 18, hy - 1]], 9, 0); lock(q, [[hx - 2, hy - 8], [hx - 8, hy - 3], [hx - 10, hy + 7], [hx - 17, hy + 14]], 9, 1) })
      before(p, q => { thorn(q, [[hx - 2, hy - 11], [hx - 3, hy - 17], [hx + 4, hy - 18]]); thorn(q, [[hx - 9, hy - 9], [hx - 14, hy - 15], [hx - 9, hy - 19]]); thorn(q, [[hx - 14, hy - 3], [hx - 23, hy - 8], [hx - 21, hy - 15]]) })
      before(p, q => { for (const [u, v, m, n] of [[-9, 40, -14, 26], [-5, 42, -7, 25], [0, 42, 1, 29], [5, 42, 9, 33]]) q.poly([[x + u - 3, v + y], [x + u + 4, v + y], [x + m, n + y]], u % 2 ? black : sheen) })
      sleeve([[x - 1, 42 + y], [x - 5, 53 + y], [x + 5, 62 + y]], -1); hand(x + 6, 64 + y); return
    }
    const y = d, hx = X(-7), hy = 21 + d
    const mane = (q: Pixels) => [[[2, -6], [14, -7], [21, 2], [23, 15], [30, 22]], [[4, 0], [13, 6], [17, 19], [14, 31]], [[-3, -7], [-14, -8], [-19, 1], [-17, 12], [-24, 19]], [[-4, 0], [-11, 8], [-12, 20], [-18, 28]], [[3, 4], [9, 15], [9, 28], [17, 37]], [[2, -8], [11, -12], [20, -7], [28, 3], [28, 11]]].forEach((c, i) => lock(q, c.map(([u, v]) => [hx + e * u, hy + v] as Pt), 9, i))
    if (!back) before(p, mane)
        ruffles([[X(-15), 73], [X(-4), 76 + w * 0.5], [X(8), 79], [X(20), 79 + w], [X(33), 82 + w]], 3, 12)
    // The train of the gown goes out behind her, and the silk in front is gathered up in her hand.
    before(p, q => { q.poly([...curve([[X(-3), 52 + y], [X(10), 58 + y], [X(22), 69], [X(32), 77 + w], [X(41), 88 + w]], 6), ...curve([[X(33), 88 + w], [X(22), 81], [X(6), 74], [X(back ? -14 : -10), back ? 76 : 62 + y], [X(-11), 52 + y]], 6)], (u, v) => { const k = e * (u - cx), m = v - 50 - k * 0.85; return m < 3 ? sheen : Math.sin(k * 0.5 - v * 0.3) > 0.75 ? sheen : Math.round(u + v * 2) % 7 === 0 ? hex('#413c49') : Math.sin(k * 0.5 - v * 0.3) < -0.7 ? pit : black }) })
    foot(X(40) + w, 89 - y * 0.5, e); foot(X(34) + w, 93 - y * 0.5, e)
    if (!back) before(p, q => { q.poly([...curve([[X(-4), 53 + y], [X(6), 64 + y], [X(16), 74], [X(30), 84 + w]], 6), ...curve([[X(14), 83], [X(0), 79], [X(-18), 78 + w * 0.5]], 6), [X(-21), 62 + y], [X(-19), 57 + y], [X(-11), 53 + y]], (u, v) => { const k = Math.sin(Math.atan2(v - 50, e * (u - X(-16)) + 6) * 11); return k > 0.45 ? light : k < -0.5 ? deep : silk }); q.line(X(-4), 54 + y, X(6), 65 + y, lace); q.line(X(6), 65 + y, X(16), 75, crease); q.line(X(16), 75, X(29), 84 + w, lace) })
    if (back) { goblet(X(38), 26 + y); before(p, q => limb(q, [[X(7), 39 + y], [X(20), 44 + y], [X(35), 31 + y]], 5.5, round(X(20), 38 + y, 16, 8, fair, skin, dusk), 4)); sleeve([[X(6), 39 + y], [X(18), 45 + y], [X(27), 39 + y]], e * 0.6); hand(X(37), 30 + y); sleeve([[X(-15), 41 + y], [X(-20), 50 + y], [X(-20), 58 + y]], -e); hand(X(-21), 61 + y) }
    before(p, q => { q.poly([[X(-15), 38 + y], [X(-8), 34 + y], [X(3), 34 + y], [X(8), 38 + y], [X(5), 47 + y], [X(2), 52 + y], [X(5), 58 + y], [X(-12), 57 + y], [X(-11), 50 + y]], scale(X(-4), 45 + y, 12, 13)); if (!back) { q.poly([[X(-10), 35 + y], [X(0), 35 + y], [X(-5), 40 + y]], skin); for (const v of [44, 48, 52]) q.rect(X(-5) - 2, v + y, 4, 1, light) } q.line(X(-11), 55 + y, X(4), 56 + y, silk) })
    if (!back) { goblet(X(38), 26 + y); before(p, q => limb(q, [[X(7), 39 + y], [X(20), 44 + y], [X(35), 31 + y]], 5.5, round(X(20), 38 + y, 16, 8, fair, skin, dusk), 4)); sleeve([[X(6), 39 + y], [X(18), 45 + y], [X(27), 39 + y]], e * 0.6); hand(X(37), 30 + y); sleeve([[X(-15), 41 + y], [X(-20), 50 + y], [X(-20), 58 + y]], -e); hand(X(-21), 60 + y) }
    before(p, q => { for (const [u, v, m, n] of [[7, 41, 17, 24], [4, 41, 10, 24], [11, 42, 22, 31], [-14, 41, -22, 31], [-11, 40, -17, 27]]) q.poly([[X(u - 4), v + y], [X(u + 4), v + y], [X(m), n + y]], u % 2 ? black : sheen) })
    if (!back) before(p, q => {
      q.rect(hx - 3, hy + 7, 7, 9, dusk); q.poly([[hx - 9, hy - 4], [hx - 5, hy - 11], [hx + 5, hy - 11], [hx + 9, hy - 4], [hx + 8, hy + 3], [hx + 3, hy + 10], [hx - 3, hy + 10], [hx - 8, hy + 3]], round(hx, hy, 10, 12, fair, skin, dusk))
      for (const u of [-1, 1]) { q.line(hx + u * 7, hy - 5, hx + u * 2, hy - 4, rust); q.rect(hx + u * 4.5 - 2, hy - 2, 4, 1, INK); q.rect(hx + u * 4.5 - 1, hy - 1, 2, 2, wine); q.rect(hx + u * 4.5 - 2, hy + 1, 4, 1, dusk) } q.rect(hx, hy + 3, 2, 1, dusk); q.rect(hx - 3, hy + 6, 6, 2, wine); q.rect(hx + 3, hy + 5, 1, 1, wine); q.rect(hx - 1, hy + 8, 2, 1, wine)
    })
    before(p, q => { if (back) { q.ellipse(hx, hy - 1, 11, 12, red); mane(q); lock(q, [[hx, hy - 6], [hx + 2, hy + 6], [hx - 2, hy + 18], [hx + 3, hy + 32]], 11, 3); lock(q, [[hx - e * 4, hy - 9], [hx - e * 7, hy + 4], [hx - e * 5, hy + 16], [hx - e * 10, hy + 30]], 9, 4) } else { lock(q, [[hx - 1, hy - 11], [hx - 8, hy - 10], [hx - 12, hy - 2], [hx - 11, hy + 9]], 7, 0); lock(q, [[hx - 2, hy - 11], [hx + 7, hy - 11], [hx + 12, hy - 3], [hx + 12, hy + 9]], 7, 1) } })
    before(p, q => { for (const u of [-1, 1]) { thorn(q, [[hx + u * 4, hy - 11], [hx + u * 7, hy - 17], [hx + u * 2, hy - 18]]); thorn(q, [[hx + u * 10, hy - 8], [hx + u * 17, hy - 14], [hx + u * 13, hy - 18]]); thorn(q, [[hx + u * 13, hy], [hx + u * 21, hy - 2], [hx + u * 20, hy - 9]]) } })
  }, spark(p, view, step) { const x = view === 'side' ? 89 : view === 'back' ? 10 : 86, k = [0, 1, 2, 1][step % 4]; p.set(x, 17 + k, WHITE); if (step === 1) { p.set(x - 1, 17 + k, WHITE); p.set(x + 1, 17 + k, WHITE); p.set(x, 16 + k, WHITE); p.set(x, 18 + k, WHITE) } } },
  /** A village's own hero: a tricorn pulled down till it shades the eyes, a long notched sword over one shoulder, on the other a huge riveted silver plate with a black star, a coat of silver panels and black straps, a ribbed bronze gauntlet with a dagger, and a tattered red-brown cloak. */
  championOfTheParish: { w: 104, h: 92, body: 45, paint(p, view, step) {
    const s = legs(step), d = sink(step), foot = 90, back = view === 'back', side = view === 'side', a = (step * Math.PI) / 2, w = [0, 1.5, 0, -1.5][step % 4], e = back ? -1 : 1, cx = 50, X = (u: number) => cx + e * u
    const plate = hex('#a19e93'), shine = hex('#d8d3c2'), dull = hex('#5d5a54'), trim = hex('#a07a58'), hide = hex('#3d2a24'), worn = hex('#6b4a3a'), pit = hex('#1e1618'), skin = hex('#b87650'), warm = hex('#d9996c'), shade = hex('#5d3527'), bronze = hex('#a9683a'), copper = hex('#d99a58'), brown = hex('#5f3520'), cloak = hex('#7d3f2a'), rag = hex('#55291f'), steel = hex('#d3d3c8')
    const metal = (x: number, y: number, rx: number, ry: number) => round(x, y, rx, ry, shine, plate, dull), leather = (x: number, y: number, rx: number, ry: number) => round(x, y, rx, ry, worn, hide, pit)
    // A long blade with bites out of its edge; from the grip, so far along x and y.
    const sword = (x: number, y: number, dx: number, dy: number) => before(p, q => {
      const n = Math.hypot(dx, dy), ux = dx / n, uy = dy / n, at = (l: number, v = 0): Pt => [x + ux * l - uy * v, y + uy * l + ux * v], up = dx > 0 ? -1 : 1
      q.poly([at(8, -4), at(n - 8, -4), at(n, 0.5 * -up), at(n - 8, 4), at(8, 4)], (u, v) => { const t = ((u - x) * -uy + (v - y) * ux) * up, l = (u - x) * ux + (v - y) * uy; return t > 2.6 && Math.round(l) % 7 === 0 ? null : t > 1.4 ? shine : t > -0.8 ? steel : dull })
      bar(q, at(-10), at(6), 3.6, hex('#4a3a34')); for (const l of [-7, -3, 1]) bar(q, at(l), at(l + 1), 3.8, worn); bar(q, at(-13), at(-9), 6.5, dull); bar(q, at(6, -9), at(6, 9), 3.4, dull); for (const u of [-1, 1]) { const [m, k] = at(7, u * 9); q.ellipse(m, k, 2.6, 2.6, plate) } bar(q, at(8), at(13), 6, dull)
    })
    const boot = (x: number, lift: number, f: number, toe: number) => before(p, q => { q.rect(x - 5, 72, 9, 15 - lift, lit(hide, f)); q.rect(x - 5, 76 - lift, 9, 2, lit(worn, f)); q.rect(x - 5 + Math.min(0, toe), foot - 4 - lift, 9 + Math.abs(toe), 4, lit(worn, f * 0.8)) })
    const cape = (l: number, r: number, top: number, t = 1) => before(p, q => { const at: Pt[] = [[l + 8, top], [r - 8, top], [r, top + 18]], n = 7; for (let i = 0; i <= n; i++) at.push([r + 2 - ((r - l + 4) * i) / n + w, 81 - (i % 2 ? 7 : 0) + Math.sin(a + i * 2) * 1.5]); at.push([l, top + 18]); q.poly(at, (u, v) => { const k = Math.sin((u - w * (v - top) * 0.03) * 0.65); return lit(k > 0.55 ? hex('#9a5437') : k < -0.45 ? rag : cloak, t) }) })
    const star = (q: Pixels, x: number, y: number, r: number) => q.poly(Array.from({ length: 10 }, (_, i) => { const m = (i * Math.PI) / 5 - Math.PI / 2, k = i % 2 ? r * 0.42 : r; return [x + Math.cos(m) * k, y + Math.sin(m) * k] as Pt }), pit)
    const dagger = (x: number, y: number, dx: number) => before(p, q => { q.poly([[x, y - 2], [x + dx * 15, y + 5], [x, y + 2.5]], (_, v) => (v < y + 1.5 ? shine : plate)); bar(q, [x - dx * 3, y - 1], [x + dx * 2, y + 0.5], 3, pit) })
    const gauntlet = (x: number, y: number, tall: number) => before(p, q => { q.poly([[x - 6, y], [x + 6, y], [x + 4.5, y + tall], [x - 4.5, y + tall]], (u, v) => { const k = (v - y) % 4, t = (u - x) / 6; return k < 1 ? brown : t < -0.35 ? copper : t > 0.45 ? brown : bronze }); q.rect(x - 7, y - 1, 14, 2, copper) })
    const glove = (x: number, y: number) => before(p, q => { q.ellipse(x, y, 5, 4.6, leather(x, y, 5, 5)); for (const v of [-2, 0, 2]) q.rect(x - 2, y + v, 5, 1, pit) })
    const skirts = (x: number, l: number, r: number, half: number) => before(p, q => {
      q.poly([[x - half, 56 + d], [x + half, 56 + d], [x + r, 80 + d], [x + l, 80 + d]], (u, v) => { const k = (v - 56 - d) / 24, lo = -half + (l + half) * k, hi = half + (r - half) * k, t = (u - x - lo) / (hi - lo); return Math.abs(t - 0.44) < 0.1 && !back && !side ? pit : t < 0.06 || t > 0.95 ? dull : t < 0.32 ? shine : t > 0.78 ? dull : plate })
      for (const v of [62, 69, 76]) for (const u of side ? [0] : back ? [-1, 1] : [-1, 1]) { const m = x + u * (half * 0.62 + (v - 56) * 0.2); q.rect(m - 5, v + d, 10, 3, hide); q.rect(m - 6, v + d + 1, 1, 1, pit); q.rect(m + (u < 0 ? -4 : 3), v + d + 1, 1, 1, shine) }
    })
    if (side) {
      const x = 52, hx = 56, hy = 25 + d
      cape(x - 25, x + 2, 38 + d); boot(x + 1 - s * 7, s < 0 ? 2 : 0, 0.7, 4)
      dagger(x + 21 - s, 68 + d, 1); before(p, q => limb(q, [[x + 7, 42 + d], [x + 13, 50 + d], [x + 16 - s, 58 + d]], 8, hide, 7)); gauntlet(x + 17 - s, 56 + d, 9); glove(x + 18 - s, 67 + d)
      boot(x - 1 + s * 7, s > 0 ? 2 : 0, 1, 4); skirts(x, -15 - w, 13 + s, 10)
      before(p, q => { q.poly([[x - 10, 36 + d], [x + 9, 36 + d], [x + 13, 45 + d], [x + 10, 58 + d], [x - 10, 58 + d]], round(x, 46 + d, 13, 14, worn, hide, pit)); for (const v of [42, 47]) q.rect(x + 4, v + d, 8, 2, copper); q.rect(x - 10, 54 + d, 21, 4, pit); q.rect(x + 5, 53 + d, 6, 6, plate); q.rect(x + 7, 55 + d, 2, 2, pit) })
      before(p, q => { q.poly([[x + 3, 33 + d], [x + 14, 31 + d], [x + 19, 37 + d], [x + 17, 46 + d], [x + 6, 42 + d]], metal(x + 11, 38 + d, 9, 8)); q.rect(x + 13, 36 + d, 2, 2, pit) })
      before(p, q => { q.ellipse(hx, hy + 2, 9, 10, round(hx, hy - 2, 9, 12, shade, skin, shade)); q.poly([[hx + 7, hy], [hx + 12, hy + 5], [hx + 7, hy + 6]], skin); q.rect(hx - 5, hy - 2, 15, 4, shade); q.rect(hx + 5, hy + 1, 3, 1, WHITE); q.rect(hx + 7, hy + 1, 1, 1, INK); q.rect(hx + 4, hy + 8, 5, 1, shade); q.ellipse(hx - 5, hy + 2, 4, 6, pit) })
      before(p, q => { q.poly([[x - 9, 32 + d], [x + 2, 30 + d], [x + 13, 33 + d], [x + 12, 39 + d], [x - 10, 40 + d]], leather(x, 35 + d, 12, 6)); q.line(x - 7, 36 + d, x + 9, 35 + d, worn) })
      before(p, q => { q.poly([[hx - 6, hy - 10], [hx - 5, hy - 18], [hx + 2, hy - 20], [hx + 9, hy - 16], [hx + 10, hy - 8]], pit); q.poly([[hx - 21, hy - 16], [hx - 9, hy - 14], [hx + 1, hy - 15], [hx + 10, hy - 11], [hx + 21, hy - 3], [hx + 12, hy], [hx - 8, hy - 1], [hx - 15, hy - 5]], leather(hx, hy - 8, 20, 9)); for (const [u, v, m, n] of [[-20, -15, -9, -14], [-9, -14, 1, -15], [1, -15, 10, -11], [10, -11, 20, -4]]) q.line(hx + u, hy + v, hx + m, hy + n, trim); q.rect(hx - 1, hy - 9, 2, 2, trim) })
      sword(x + 18, 51 + d + s * 0.5, -58, -33); before(p, q => { limb(q, [[x - 2, 42 + d], [x + 3, 54 + d], [x + 15, 52 + d + s * 0.5]], 9.5, round(x + 4, 50 + d, 11, 10, hex('#8a6450'), worn, hide), 7); q.line(x + 6, 50 + d, x + 9, 57 + d, worn) }); glove(x + 18, 51 + d + s * 0.5)
      before(p, q => { q.poly([[x - 10, 40 + d], [x - 4, 35 + d], [x + 4, 36 + d], [x + 7, 42 + d], [x - 1, 46 + d], [x - 9, 46 + d]], metal(x - 1, 40 + d, 10, 7)); q.rect(x - 6, 42 + d, 1, 1, pit); q.rect(x + 2, 41 + d, 1, 1, pit) }); return
    }
    const hy = 26 + d
    const blade = () => sword(X(back ? -25 : -30), (back ? 47 : 49) + d - s * 0.5, e * (back ? 64 : 72), -38)
    const right = () => { before(p, q => limb(q, [[X(-13), 43 + d], [X(-23), 57 + d], [X(-26), 48 + d - s * 0.5]], 10, leather(X(-19), 50 + d, 11, 10), 8)); glove(X(-26), 47 + d - s * 0.5) }
    const left = () => { dagger(X(25), 73 + d + s, e); before(p, q => limb(q, [[X(17), 46 + d], [X(22), 56 + d], [X(22), 62 + d + s]], 10, leather(X(20), 52 + d, 8, 10), 8)); gauntlet(X(22), 56 + d + s, 13); glove(X(22), 72 + d + s) }
    const guard = () => { before(p, q => { for (const [u, v] of [[27, 36], [30, 41]]) q.poly([[X(u - 2), v + d - 2], [X(u - 2), v + d + 3], [X(u + 7), v + d - 3]], shine); q.poly([[X(7), 32 + d], [X(24), 30 + d], [X(31), 40 + d], [X(30), 50 + d], [X(18), 47 + d], [X(9), 45 + d]], metal(X(19), 39 + d, 14, 11)); q.line(X(9), 43 + d, X(29), 48 + d, dull); for (const [u, v] of [[10, 35], [12, 42], [27, 46], [23, 32]]) q.rect(X(u), v + d, 1, 1, pit); star(q, X(20), 39 + d, 6) }) }
    if (!back) { cape(X(-4), X(31), 42 + d, 0.9) }
    for (const u of [-1, 1]) boot(X(u * 7), u * s > 0 ? 3 : 0, u > 0 ? 0.8 : 1, e * u * 2)
    if (back) { left(); right() }
    skirts(cx, -18 + w * 0.6, 18 + w * 0.6, 11)
    before(p, q => {
      q.poly([[cx - 14, 37 + d], [cx + 14, 37 + d], [cx + 11, 58 + d], [cx - 11, 58 + d]], leather(cx, 47 + d, 14, 13))
      if (!back) { for (const u of [-1, 1]) q.poly([[cx + u * 14, 37 + d], [cx + u * 6, 37 + d], [cx + u * 4, 42 + d], [cx + u * 8, 51 + d], [cx + u * 12, 50 + d]], metal(cx + u * 9, 43 + d, 8, 9)); for (const v of [43, 47, 51]) { q.rect(cx - 4, v + d, 8, 2, bronze); q.rect(cx - 4, v + d, 2, 2, copper) } }
      q.rect(cx - 12, 54 + d, 24, 4, pit); if (!back) { q.rect(cx - 5, 52 + d, 9, 8, plate); q.rect(cx - 5, 52 + d, 9, 1, shine); q.rect(cx - 2, 54 + d, 4, 4, pit) }
    })
    if (back) { cape(cx - 18, cx + 18, 39 + d); blade() }
    if (!back) { before(p, q => limb(q, [[X(-13), 43 + d], [X(-24), 58 + d], [X(-31), 52 + d]], 10, leather(X(-19), 50 + d, 11, 10), 8)) }
    if (!back) left(); guard(); before(p, q => { q.poly([[X(-7), 34 + d], [X(-17), 36 + d], [X(-20), 44 + d], [X(-10), 46 + d]], metal(X(-14), 40 + d, 8, 7)); q.rect(X(-14), 40 + d, 1, 1, pit) })
    if (!back) { blade(); glove(X(-30), 49 + d - s * 0.5) }
    before(p, q => { q.ellipse(cx, hy + 2, 9, 10.5, back ? round(cx, hy, 9, 10, hide, hex('#33241f'), pit) : round(cx, hy - 2, 10, 13, shade, skin, shade)); if (back) return
      q.rect(cx - 8, hy - 3, 16, 5, shade); q.rect(cx - 5, hy + 2, 10, 2, skin); for (const u of [-1, 1]) { q.rect(cx + u * 4 - 2, hy + 1, 4, 1, WHITE); q.rect(cx + u * 4 - 1, hy + 1, 2, 1, INK); q.rect(cx + u * 4 - 2, hy, 4, 1, pit) } q.rect(cx - 1, hy + 2, 2, 3, warm); q.rect(cx - 3, hy + 8, 6, 1, shade); q.rect(cx - 5, hy + 4, 2, 2, warm) })
    before(p, q => { q.poly([[cx - 11, 33 + d], [cx - 5, 36 + d], [cx + 5, 36 + d], [cx + 11, 33 + d], [cx + 11, 40 + d], [cx + 4, 43 + d], [cx - 5, 42 + d], [cx - 11, 40 + d]], leather(cx, 37 + d, 11, 6)); q.line(cx - 9, 37 + d, cx + 2, 40 + d, worn) })
    // The tricorn: its brim turned up all round, a point to either side and one before, over the eyes.
    before(p, q => {
      q.poly([[cx - 23, hy - 15], [cx - 11, hy - 15], [cx - 5, hy - 20], [cx + 5, hy - 20], [cx + 11, hy - 15], [cx + 23, hy - 15], [cx + 14, hy - 5], [cx - 14, hy - 5]], (_, v) => (v < hy - 16 ? worn : pit))
      if (back) { q.poly([[cx - 24, hy - 16], [cx - 10, hy - 13], [cx, hy - 16], [cx + 10, hy - 13], [cx + 24, hy - 16], [cx + 13, hy - 3], [cx - 13, hy - 3]], leather(cx, hy - 9, 20, 7)); for (const u of [-1, 1]) { q.line(cx + u * 23, hy - 15, cx + u * 10, hy - 13, trim); q.line(cx + u * 10, hy - 13, cx, hy - 16, trim) } return }
      for (const u of [-1, 1]) { q.poly([[cx, hy], [cx + u * 14, hy - 4], [cx + u * 25, hy - 17], [cx + u * 12, hy - 15], [cx + u * 4, hy - 13], [cx, hy - 9]], u < 0 ? worn : hide); q.poly([[cx, hy], [cx + u * 14, hy - 4], [cx + u * 17, hy - 7], [cx, hy - 3]], u < 0 ? hide : pit); q.line(cx + u * 24, hy - 16, cx + u * 12, hy - 15, trim); q.line(cx + u * 12, hy - 15, cx + u * 4, hy - 13, trim); q.line(cx + u * 4, hy - 13, cx, hy - 9, trim); q.rect(cx + u * 13 - 1, hy - 10, 2, 2, trim) }
      q.line(cx, hy - 8, cx, hy - 1, pit)
    })
  } },
  /** An old porcelain doll, its face cracked about a black hole where one eye was while the other stares, rouge on its cheeks, brown ringlets tied up with dark bows, a plum dress striped at the waist and all yellowed lace; before it, in both small hands, a pair of bronze shears larger than itself, which it opens and shuts. */
  creepyDoll: { w: 88, h: 80, body: 46, paint(p, view, step) {
    const s = legs(step), d = sink(step), foot = 78, back = view === 'back', side = view === 'side', w = [0, 1, 0, -1][step % 4], e = back ? -1 : 1, cx = 44, X = (u: number) => cx + e * u, open = [1, 0.55, 1, 1.35][step % 4]
    const bisque = hex('#ecc79a'), glaze = hex('#fff0cf'), dim = hex('#b07f52'), crack = hex('#4a2c1e'), rouge = hex('#d2694a'), curl = hex('#85502a'), gleam = hex('#bd8348'), dark = hex('#47260f'), dress = hex('#573448'), plum = hex('#835069'), pit = hex('#2c1a27'), lace = hex('#e3c48c'), yellow = hex('#b08a50'), iron = hex('#9c8468'), glint = hex('#dcc8a2'), rust = hex('#57453a'), bow = hex('#33263a')
    const ringlet = (x: number, y: number, long: number, wide: number, i: number) => before(p, q => { for (let v = 0; v < long; v++) { const k = v / long, r = (wide / 2) * (k < 0.15 ? 0.8 : 1 - k * 0.3), u = x + Math.sin(k * 2 + i) * 0.8 + w * k * 1.5; for (let m = -r; m <= r; m += 0.5) { const t = (v + m * 0.55) % 5; q.set(u + m, y + v, t < 1 && t >= 0 ? dark : m > r * 0.5 ? lit(curl, 0.75) : t < 2.7 ? gleam : curl) } } })
    const ribbon = (x: number, y: number) => before(p, q => { for (const u of [-1, 1]) q.poly([[x, y], [x + u * 6, y - 4], [x + u * 5, y + 3]], u < 0 ? lit(bow, 1.18) : bow); q.rect(x - 1, y - 1, 3, 3, lit(bow, 1.35)) })
    const loop = (q: Pixels, x: number, y: number, rx: number, ry: number) => { for (let i = 0; i < 90; i++) { const t = (i / 90) * Math.PI * 2, u = x + Math.cos(t) * rx, v = y + Math.sin(t) * ry; q.ellipse(u, v, 1.9, 1.9, Math.sin(t) < -0.2 ? glint : Math.sin(t) > 0.5 ? rust : iron) } }
    const knife = (q: Pixels, a: Pt, b: Pt, wide: number, up: number) => { const n = Math.hypot(b[0] - a[0], b[1] - a[1]), nx = -(b[1] - a[1]) / n, ny = (b[0] - a[0]) / n; q.poly([[a[0] + nx * wide / 2, a[1] + ny * wide / 2], [b[0] + nx, b[1] + ny], [b[0] - nx * 0.5, b[1] - ny * 0.5], [a[0] - nx * wide / 2, a[1] - ny * wide / 2]], (u, v) => { const t = ((u - a[0]) * nx + (v - a[1]) * ny) * up; return t > 1.5 ? glint : t > -1 ? iron : rust }) }
    const frill = (q: Pixels, l: number, r: number, y: number, tall = 3) => { for (let x = Math.round(l); x < r; x++) { q.rect(x, y, 1, tall - (Math.abs(x) % 3 === 0 ? 1 : 0), Math.abs(x) % 3 === 1 ? yellow : lace) } }
    const fist = (x: number, y: number) => before(p, q => { q.ellipse(x, y, 4, 3.6, round(x, y, 4, 4, glaze, bisque, dim)); for (const u of [-2, 0, 2]) q.rect(x + u, y, 1, 3, dim) })
    const shoe = (x: number, lift: number, toe: number, f = 1) => before(p, q => { q.rect(x - 2, 68, 5, 8 - lift, lit(lace, f)); q.rect(x - 4 + Math.min(0, toe), foot - 4 - lift, 7 + Math.abs(toe), 4, lit(bow, f)); q.rect(x - 2, foot - 5 - lift, 5, 1, lit(crack, f)) })
    const cap = (x: number, y: number) => round(x, y, 15, 15, gleam, curl, dark)
    if (side) {
      const x = 36, hx = 38, hy = 22 + d
      shoe(x + 2 - s * 5, s < 0 ? 2 : 0, 3, 0.75); shoe(x + s * 5, s > 0 ? 2 : 0, 3)
      before(p, q => { q.poly([[x - 8, 52 + d], [x + 7, 52 + d], [x + 14 + s, 72 + d], [x - 18 - w, 72 + d]], (u, v) => { const k = Math.sin((u - x) / (1 + (v - 52) * 0.05) * 0.9); return k > 0.5 ? plum : k < -0.5 ? pit : dress }); frill(q, x - 18 - w, x + 14 + s, 70 + d, 4) })
      before(p, q => { q.poly([[x - 7, 37 + d], [x + 6, 37 + d], [x + 10, 43 + d], [x + 6, 54 + d], [x - 7, 54 + d]], (u, v) => (Math.round(u - x + (v - 37) * 0.1) % 4 === 0 ? plum : u < x - 4 ? plum : dress)); frill(q, x - 2, x + 9, 38 + d) })
      // The shears go before it, on a level with its heart.
      const px = 62, py = 55 + d, k = open * 7
      before(p, q => { loop(q, 50, py + 7, 6.5, 4); bar(q, [55, py + 5], [px, py], 4.5, rust); knife(q, [px - 2, py + 1], [85, py - k], 8, -1) })
      before(p, q => { loop(q, 49, py - 7, 6.5, 4); bar(q, [54, py - 5], [px, py], 4.5, iron); knife(q, [px - 2, py - 1], [85, py + k], 8, -1); q.ellipse(px, py, 3, 3, rust); q.ellipse(px, py, 1.8, 1.8, glint) })
      for (const [u, v] of [[-15, -3], [-11, 2]]) ringlet(hx + u, hy + v, 24, 8, u)
      before(p, q => { q.rect(hx - 4, hy + 12, 7, 6, dim); q.ellipse(hx, hy, 12.5, 14.5, round(hx, hy, 14, 16, glaze, bisque, dim)); q.poly([[hx + 11, hy], [hx + 15, hy + 4], [hx + 10, hy + 6]], bisque); q.rect(hx + 8, hy + 9, 3, 2, hex('#b0392c')); q.ellipse(hx + 4, hy + 6, 3, 2.4, rouge)
        q.ellipse(hx + 7, hy, 3.2, 3.6, crack); q.ellipse(hx + 7, hy, 2.3, 2.7, INK); for (const c of [[[7, -3], [5, -8], [8, -12]], [[9, -2], [11, -6]], [[5, 2], [2, 4], [1, 9]], [[8, 3], [9, 7]]] as Pt[][]) for (let i = 0; i + 1 < c.length; i++) q.line(hx + c[i][0], hy + c[i][1], hx + c[i + 1][0], hy + c[i + 1][1], crack) })
      before(p, q => { q.poly([[hx - 12, hy + 7], [hx - 14, hy - 4], [hx - 10, hy - 14], [hx, hy - 18], [hx + 9, hy - 14], [hx + 10, hy - 11], [hx + 2, hy - 12], [hx - 3, hy - 5], [hx - 6, hy + 7]], cap(hx - 2, hy - 5)); for (const u of [-9, -5, -1]) q.line(hx + u, hy - 14, hx + u - 3, hy - 2, dark) })
      for (const [u, v] of [[-9, 1], [-4, -1]]) ringlet(hx + u, hy + v, 21, 7, u); ribbon(hx - 6, hy - 5)
      before(p, q => { limb(q, [[x, 41 + d], [x + 2, 49 + d], [x + 9, 50 + d]], 9, round(x + 2, 45 + d, 8, 8, plum, dress, pit), 8) }); before(p, q => { for (let v = 0; v < 10; v++) q.rect(x + 8 + (v % 3 ? 0 : 1), 45 + d + v, 4, 1, v % 3 ? lace : yellow) }); fist(x + 15, 49 + d); return
    }
    const hy = 21 + d
    for (const u of [-1, 1]) shoe(X(u * 6), u * s > 0 ? 3 : 0, e * u * 2)
    const py = 59 + d, k = open * 9
    const shears = () => {
      before(p, q => { loop(q, X(26), py - 13 + open * 2, 9, 5.5); bar(q, [X(19), py - 9 + open], [cx, py], 5, rust); knife(q, [cx + e, py - 1], [X(-33 + open * 2), py + 4 + k], 10, e) })
      before(p, q => { loop(q, X(-26), py - 13 + open * 2, 9, 5.5); bar(q, [X(-19), py - 9 + open], [cx, py], 5, iron); knife(q, [cx - e, py - 1], [X(33 - open * 2), py + 4 + k], 10, -e); q.ellipse(cx, py, 3.6, 3.6, rust); q.ellipse(cx, py, 2.4, 2.4, glint); q.rect(cx - 2, py, 4, 1, rust) })
    }
    const arms = () => { for (const u of [-1, 1]) { before(p, q => limb(q, [[X(u * 10), 41 + d], [X(u * 16), 46 + d]], 10, round(X(u * 13), 43 + d, 8, 8, plum, dress, pit), 9)); before(p, q => frill(q, X(u * 17) - 6, X(u * 17) + 6, 47 + d, 7)) } }
    if (back) { shears(); arms() }
    before(p, q => {
      q.poly([[cx - 9, 53 + d], [cx + 9, 53 + d], [cx + 19 + w, 73 + d], [cx - 19 + w, 73 + d]], (u, v) => { const t = (u - cx) / (9 + (v - 53 - d) * 0.5), m = Math.sin(t * 9); return !back && Math.abs(t) < 0.34 ? ((Math.round(u) + Math.round(v)) % 5 === 0 ? yellow : lace) : m > 0.5 ? plum : m < -0.55 ? pit : dress }); frill(q, cx - 19 + w, cx + 19 + w, 71 + d, 4)
    })
    before(p, q => { q.poly([[cx - 11, 37 + d], [cx + 11, 37 + d], [cx + 8, 50 + d], [cx, 56 + d], [cx - 8, 50 + d]], (u, v) => { const t = Math.abs(Math.round((u - cx) * (1 + (v - 37) * 0.02))); return t % 4 === 2 ? plum : t > 8 ? pit : dress }); if (back) { for (const v of [41, 45, 49]) { q.line(cx - 3, v + d, cx + 2, v + d + 2, lace); q.line(cx + 2, v + d, cx - 3, v + d + 2, lace) } } else { q.rect(cx - 7, 35 + d, 14, 4, bisque); frill(q, cx - 8, cx + 8, 38 + d) } })
    if (back) { before(p, q => { q.ellipse(cx, hy, 15, 16, cap(cx, hy)); q.rect(cx - 0.5, hy - 15, 1, 12, dark) }); for (const [u, v] of [[-3, 6], [3, 6], [-9, 4], [9, 4], [-15, -1], [15, -1]]) ringlet(cx + u, hy + v, 14 + Math.abs(u) * 0.6, 8, u); ribbon(cx - 12, hy - 9); ribbon(cx + 12, hy - 9); return }
    for (const u of [-1, 1]) { ringlet(cx + u * 18, hy - 7, 24, 8, u); ringlet(cx + u * 14, hy - 3, 24, 8, u * 2) }
    before(p, q => { q.rect(cx - 3, hy + 12, 7, 6, dim); q.ellipse(cx, hy - 2, 14, 15, cap(cx, hy - 4)) })
    // Nobody is quite sure it isn't smiling.
    before(p, q => {
      q.ellipse(cx, hy + 1, 12.5, 13.5, round(cx, hy, 14, 17, glaze, bisque, dim)); for (const u of [-1, 1]) q.ellipse(cx + u * 8, hy + 6, 3, 2.6, rouge)
      q.ellipse(cx - 5, hy, 4, 4, crack); q.ellipse(cx - 5, hy, 3, 3.2, INK)
      for (const c of [[[-5, -4], [-7, -8], [-4, -13]], [[-2, -2], [1, -6], [0, -9]], [[-8, 1], [-11, -2]], [[-6, 4], [-8, 8], [-6, 11]], [[-3, 3], [-2, 6]]] as Pt[][]) for (let i = 0; i + 1 < c.length; i++) q.line(cx + c[i][0], hy + c[i][1], cx + c[i + 1][0], hy + c[i + 1][1], crack)
      q.ellipse(cx + 5, hy, 4, 4, crack); q.ellipse(cx + 5, hy, 3.1, 3.1, WHITE); q.ellipse(cx + 5, hy, 1.9, 1.9, hex('#6f8a86')); q.rect(cx + 4.5, hy - 1, 1, 2, INK); q.line(cx + 2, hy - 6, cx + 8, hy - 6, dim)
      q.rect(cx - 1, hy + 5, 2, 1, dim); q.rect(cx - 2, hy + 8, 4, 2, hex('#b0392c')); q.rect(cx - 3, hy + 8, 1, 1, hex('#b0392c')); q.rect(cx + 2, hy + 8, 1, 1, hex('#b0392c'))
    })
    for (const u of [-1, 1]) ribbon(cx + u * 13, hy - 11)
    shears(); arms(); for (const u of [-1, 1]) fist(X(u * 20), 51 + d + open * 2)
  } },
} satisfies Record<string, Beast>
