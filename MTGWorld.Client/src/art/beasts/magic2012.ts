import { type Fill, hex, lit, mix, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, INK, legs, orb, sink, slab, WHITE } from './tools.ts'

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
const before = (p: Pixels, draw: (q: Pixels) => void, dark = 0.32) => {
  const q = new Pixels(p.w, p.h), own = new Pixels(p.w, p.h)
  draw(q); own.data.set(q.data); q.outline(dark)
  for (let y = 0; y < q.h; y++) for (let x = 0; x < q.w; x++) if (own.solid(x, y) || (q.solid(x, y) && p.solid(x, y))) { const k = (y * q.w + x) * 4; p.set(x, y, [q.data[k], q.data[k + 1], q.data[k + 2]]) }
}
/** A smooth way through some points, as so many more of them. */
const curve = (at: Pt[], n = 8): Pt[] => {
  const out: Pt[] = []
  for (let i = 0; i + 1 < at.length; i++) {
    const a = at[Math.max(0, i - 1)], b = at[i], c = at[i + 1], e = at[Math.min(at.length - 1, i + 2)]
    for (let k = 0; k < n; k++) { const t = k / n, f = (j: 0 | 1) => 0.5 * (2 * b[j] + (c[j] - a[j]) * t + (2 * a[j] - 5 * b[j] + 4 * c[j] - e[j]) * t * t + (3 * b[j] - a[j] - 3 * c[j] + e[j]) * t ** 3); out.push([f(0), f(1)]) }
  }
  return [...out, at[at.length - 1]]
}
/** Something long and round along a curve. Its skin is told how far along a pixel is (0 to 1), how far across (-1 to 1, the right-hand side of the way it runs being above 0) and how much in the shade (-1 to 1). */
const tube = (p: Pixels, at: Pt[], r0: number, r1: number, skin: (along: number, across: number, shade: number, x: number, y: number) => RGB) => {
  const c = curve(at), best = new Map<number, [number, RGB]>()
  c.forEach(([cx, cy], i) => {
    const t = i / (c.length - 1), r = r0 + (r1 - r0) * t, a = c[Math.max(0, i - 1)], b = c[Math.min(c.length - 1, i + 1)], n = Math.hypot(b[0] - a[0], b[1] - a[1]) || 1, u = (b[0] - a[0]) / n, v = (b[1] - a[1]) / n
    for (let y = Math.floor(cy - r); y <= cy + r; y++) for (let x = Math.floor(cx - r); x <= cx + r; x++) {
      const dx = (x + 0.5 - cx) / r, dy = (y + 0.5 - cy) / r, far = Math.hypot(dx, dy), k = y * 1000 + x
      if (far <= 1 && far < (best.get(k)?.[0] ?? 2)) best.set(k, [far, skin(t, u * dy - v * dx, dx * 0.5 + dy * 0.85, x, y)])
    }
  })
  for (const [k, [, f]] of best) { const y = Math.round(k / 1000); p.set(k - y * 1000, y, f) }
}
/** Places on something that is turned by an angle, so many times as large, and perhaps the other way up: along it, and across. */
const turned = (x: number, y: number, a: number, k = 1, flip = 1) => (u: number, v: number): Pt => [x + k * (u * Math.cos(a) - v * flip * Math.sin(a)), y + k * (u * Math.sin(a) + v * flip * Math.cos(a))]
/** A point of horn or bone. */
const thorn = (p: Pixels, [x0, y0]: Pt, [x1, y1]: Pt, wide: number, f: Fill) => { const n = Math.hypot(x1 - x0, y1 - y0) || 1, u = (-(y1 - y0) / n / 2) * wide, v = ((x1 - x0) / n / 2) * wide; p.poly([[x0 + u, y0 + v], [x1, y1], [x0 - u, y0 - v]], f); p.line(x0, y0, x1 - (x1 - x0) * 0.15, y1 - (y1 - y0) * 0.15, f) }

const ghost = hex('#d3e9e8'), pearl = hex('#f6fffb'), haze = hex('#9cc3c7'), deep = hex('#5f929c'), gloom = hex('#2f5a68')
/** The dragon's scales, white above and the color of deep ice below. */
const scales = (along: number, _: number, shade: number, x: number, y: number): RGB => { const f = shade < -0.35 ? pearl : shade > 0.45 ? haze : ghost; const row = Math.floor(y / 3), u = (x + (row % 2) * 3) % 6; return (y % 3 === 2 && u > 0 && u < 4) || (y % 3 === 1 && (u === 0 || u === 4)) ? mix(f, haze, 0.55) : along > 0.8 ? mix(f, haze, 0.5) : f }
/** One of the dragon's wings: a veil that thins out to mist at the edge. */
const veil = (p: Pixels, base: Pt, wrist: Pt, ends: Pt[], t: number) => {
  const rim: Pt[] = [base, wrist]
  ends.forEach((a, i) => { rim.push(a); const n = ends[i + 1]; if (n) rim.push([(a[0] + n[0]) * 0.41 + wrist[0] * 0.18, (a[1] + n[1]) * 0.41 + wrist[1] * 0.18]) })
  const far = Math.max(...ends.map(a => Math.hypot(a[0] - wrist[0], a[1] - wrist[1])))
  p.poly(rim, (x, y) => { const k = Math.hypot(x - wrist[0], y - wrist[1]) / far + (((x * 3 + y * 5) % 7) - 3) * 0.02, f = k < 0.35 ? ghost : k < 0.62 ? haze : k < 0.84 ? mix(haze, deep, 0.5) : deep; return lit(f, t) })
  for (const a of ends) { limb(p, curve([wrist, [(wrist[0] + a[0]) / 2, (wrist[1] + a[1]) / 2 - (a === ends[0] ? 0 : 2)], a], 6), 2.2, lit(pearl, t), 1) }
  limb(p, [base, wrist], 5, lit(ghost, t), 3.4); p.line(base[0] - 1, base[1] - 1, wrist[0] - 1, wrist[1] - 1, lit(pearl, t))
  for (const u of [-2, 1]) thorn(p, wrist, [wrist[0] + u * 1.6, wrist[1] - 5], 2, lit(pearl, t))
}
/** A dragon's hand, hanging, with long claws. */
const talons = (p: Pixels, x: number, y: number, t: number, k = 1) => { p.ellipse(x, y, 3.6, 3, lit(ghost, t)); for (const u of [-3, 0, 3]) { limb(p, [[x + u * 0.8, y + 1], [x + u * 1.5 + k, y + 4]], 2.4, lit(ghost, t), 2); thorn(p, [x + u * 1.5 + k, y + 4], [x + u * 1.3 + k * 2, y + 9], 2.4, pearl) } }

const moss = hex('#b3b85c'), sun = hex('#dfe296'), fern = hex('#7f8c3e'), bark = hex('#47451f'), gum = hex('#a23a3c'), gullet = hex('#4f1820'), tooth = hex('#fbf3cf')
/** The hydra's hide: pale on top, with moss in rings about its necks. */
const hide = (dim: number) => (along: number, across: number, shade: number, x: number, y: number): RGB => { const f = shade < -0.3 ? sun : shade > 0.42 ? fern : moss, ring = (along * 23 + Math.abs(across) * 0.8) % 2 < 0.45; return lit(ring && shade > -0.6 ? lit(f, 0.84) : (x * 7 + y * 11) % 23 === 0 ? lit(f, 0.78) : f, dim) }

const white = hex('#ffffd8'), blaze = hex('#ffd94a'), orange = hex('#ff9a26'), red = hex('#e2481a'), coal = hex('#9c2014')
/** A tongue of flame: white hot where it starts and in the middle, red at the end. */
const tongue = (p: Pixels, at: Pt[], r: number, hot = 1) => tube(p, at, r, 0.7, (t, u) => { const k = t * 1.05 + Math.abs(u) * 0.55 - (hot - 1); return k < 0.3 ? white : k < 0.68 ? blaze : k < 1.02 ? orange : red })
/** The phoenix's own flesh: molten, dark red with bright cracks. */
const molten = (step: number) => (along: number, across: number, shade: number, x: number, y: number): RGB => { const c = Math.abs(Math.sin(x * 0.55 + y * 0.3 + Math.sin(y * 0.5) + step * 0.4) + Math.sin(y * 0.6 - x * 0.25)); return c < 0.13 ? blaze : c < 0.3 ? orange : shade > 0.5 || across > 0.8 ? coal : along > 0.9 ? orange : red }

export const MAGIC2012 = {
  /** A huge knight seen as if from below: a small white pointed helm with eyes of gold light, a collar of golden thorns as wide as wings, two tall blades behind it, gray plate with gold veins under white cloth, and across it all a golden staff with a spiked star on a chain at either end. */
  grandAbolisher: { w: 108, h: 76, body: 44, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = side ? 48 : 54, e = back ? -1 : 1, foot = 74, s = legs(step), d = sink(step), w = [0, 2, 0, -2][step % 4], X = (u: number) => cx + e * u
    const steel = hex('#77788c'), dark = hex('#434156'), shine = hex('#bcbfd0'), gold = hex('#c8922f'), glow = hex('#f6d77c'), brown = hex('#7b5320'), cloth = hex('#f1f2e6'), fold = hex('#c5cfc4'), mint = hex('#a3c6b4')
    const drape: Fill = (x, y) => { const k = (x * 1.1 + Math.sin(y * 0.16) * 3 + 120) % 9; return k < 1.6 ? fold : k > 7.9 ? mint : cloth }
    const star = (q: Pixels, x: number, y: number, a: number) => {
      for (let i = 0; i < 6; i++) { const b = a + (i * Math.PI) / 3; thorn(q, [x + Math.cos(b) * 2, y + Math.sin(b) * 2], [x + Math.cos(b) * (i % 2 ? 7 : 9), y + Math.sin(b) * (i % 2 ? 7 : 9)], 5, Math.sin(b) + Math.cos(b) * 0.5 < 0 ? glow : gold) }
      q.ellipse(x, y, 3.6, 3.6, gold); q.ellipse(x, y, 1.6, 1.6, brown); q.rect(x - 2, y - 3, 2, 1, glow)
    }
    const chain = (q: Pixels, at: Pt[]) => curve(at, 6).forEach(([x, y], i) => q.rect(x - 1, y - 1, 2, 2, i % 2 ? brown : gold))
    const flail = (from: Pt, by: Pt, to: Pt, a: number) => { before(p, q => chain(q, [from, by, to])); before(p, q => star(q, to[0], to[1], a)) }
    const staff = (q: Pixels, a: Pt, b: Pt) => {
      bar(q, a, b, 3.4, (x, y) => ((x * 1.3 + y * 2) % 5 < 1.6 ? brown : (x + y * 2) % 5 < 2 ? glow : gold))
      for (const [at, o] of [[a, b], [b, a]]) { const P = turned(at[0], at[1], Math.atan2(at[1] - o[1], at[0] - o[0])); q.poly([P(-5, -2), P(0, -3), P(4, -7), P(5, -2.4), P(12, 0), P(5, 2.4), P(3, 6), P(0, 3), P(-5, 2)], gold); q.line(...P(-3, -1), ...P(8, 0), glow); q.line(...P(-1, -3), ...P(-1, 3), brown) }
    }
    const boss = (q: Pixels, x: number, y: number) => { q.poly([[x - 5, y], [x, y - 4], [x + 5, y], [x, y + 4]], gold); q.poly([[x - 3, y], [x, y - 2], [x + 2, y], [x, y + 1]], glow) }
    const fist = (q: Pixels, x: number, y: number) => { q.ellipse(x, y, 4, 4.2, dark); for (const u of [-3, -1, 1, 3]) { q.rect(x + u - 0.5, y - 3, 1, 5, gold); q.set(x + u, y - 4, glow) } }
    const arm = (q: Pixels, a: Pt, b: Pt, c: Pt) => { limb(q, [a, b], 8, slab(steel, b[0] - 5, 10), 7); limb(q, [b, c], 7.6, slab(steel, b[0] - 5, 12), 5.4); q.ellipse(b[0], b[1], 3.4, 2.6, gold); q.rect(b[0] - 2, b[1] - 1, 3, 1, glow) }
    const shoulder = (q: Pixels, x: number, y: number, r = 7.5) => { orb(q, x, y, r, r * 0.9, steel); q.line(x - r * 0.5, y - r * 0.5, x + 1, y - r * 0.7, shine); q.line(x - r * 0.9, y + 2, x + r * 0.8, y + 3, gold); q.line(x - r * 0.7, y + 4, x + r * 0.6, y + 5, glow) }
    const leg = (q: Pixels, x0: number, x: number, up: number, t: number) => { limb(q, [[x0, 50 + d], [x, 60 + d * 0.5 - up], [x, 69 - up]], 9.5, slab(lit(steel, t), x - 5, 10), 7); q.line(x - 3, 53 + d, x, 59 + d - up, gold); q.line(x + 2, 53 + d, x, 59 + d - up, gold); q.ellipse(x, 60 + d * 0.5 - up, 2.4, 2.2, gold); q.line(x, 62 - up, x - 1, 69 - up, gold); q.poly([[x - 5, foot - up], [x - 4, foot - 5 - up], [x + 4, foot - 5 - up], [x + (side ? 9 : 5), foot - up]], lit(dark, t)); q.rect(x - 4, foot - 5 - up, 8, 1, gold) }
    // A tall blade with a hook at the top, standing up behind the shoulder.
    const fin = (q: Pixels, x: number, k: number) => { q.poly([[x - 3 * k, 27 + d], [x - 3 * k, 14 + d], [x, 7 + d], [x + 6 * k, 1 + d], [x + 5 * k, 9 + d], [x + 8 * k, 14 + d], [x + 6 * k, 20 + d], [x + 6 * k, 27 + d]], (u, v) => ((u - x) * k < (v < 12 + d ? 2 : 0) ? shine : (u - x) * k > 4 ? dark : steel)) }
    const spikes = (q: Pixels, x: number, k: number, long: number) => {
      const P = (u: number, v: number): Pt => [x + k * u * long, 24.5 + d + v + Math.max(0, u - 10) * 0.28]
      q.poly([P(-2, 0), P(4, -3), P(8, -3), P(9, -10), P(13, -4), P(17, -4), P(20, -9), P(22, -3), P(33, 3), P(25, 3), P(29, 10), P(21, 5), P(22, 13), P(16, 7), P(14, 13), P(10, 7), P(7, 10), P(4, 6), P(-2, 6)], (u, y) => { const v = y - 24.5 - d - Math.max(0, Math.abs(u - x) / long - 10) * 0.28; return v < -2.5 ? glow : v > 3.5 ? brown : gold }); for (const u of [7, 12, 18]) q.line(...P(u, 0), ...P(u + 3, 6), brown)
    }
    const helm = (q: Pixels, x: number, y: number) => {
      if (side) { q.poly([[x - 4, y + 9], [x - 7, y + 3], [x - 6, y - 2], [x - 2, y - 8], [x + 2, y - 11], [x + 5, y - 5], [x + 7, y + 1], [x + 6, y + 8], [x + 1, y + 10]], (u, v) => (v > y + 4 ? steel : u < x - 3 ? fold : cloth)); q.poly([[x + 2, y], [x + 7, y - 1], [x + 7, y + 6], [x + 4, y + 9], [x + 2, y + 6]], brown); q.line(x + 2, y - 1, x + 2, y + 7, gold); q.line(x + 2, y - 2, x + 6, y - 3, gold); q.rect(x + 4, y + 4, 3, 3, gold); return }
      q.poly([[x - 6, y + 7], [x - 7, y], [x - 4, y - 6], [x, y - 11], [x + 4, y - 6], [x + 7, y], [x + 6, y + 7], [x + 3, y + 10], [x - 3, y + 10]], (u, v) => (v > y + 4 && !back ? steel : u > x + 2 ? fold : cloth)); q.rect(x - 0.5, y - 10, 1, back ? 19 : 7, back ? gold : fold)
      if (!back) { q.poly([[x - 5, y - 1], [x, y - 3], [x + 5, y - 1], [x + 4, y + 6], [x, y + 10], [x - 4, y + 6]], brown); q.line(x - 5, y - 2, x - 1, y - 4, gold); q.line(x + 4, y - 2, x, y - 4, gold); q.poly([[x - 1.5, y + 1], [x + 1.5, y + 1], [x + 3, y + 6], [x, y + 9], [x - 3, y + 6]], gold); q.rect(x - 1, y + 2, 1, 4, glow); q.rect(x - 1, y + 6, 2, 1, brown) }
    }
    const halo = (x: number, y: number, k: number) => before(p, q => limb(q, curve([[x + k * 6, y + 6], [x + k * 11, y + 1], [x + k * 9, y - 5], [x + k * 5, y - 7]], 5), 2, gold, 1))
    if (side) {
      before(p, q => q.poly([[cx - 5, 26 + d], [cx + 3, 28 + d], [cx + 2, 60], [cx - 8 + w, 72], [cx - 14 + w, 69], [cx - 21 + w * 1.4, 72], [cx - 18 + w, 56], [cx - 11, 40]], drape))
      before(p, q => fin(q, cx - 5, -1)); flail([cx - 14, 52 + d], [cx - 23, 50 + d], [cx - 26 - w, 60 + d], 0.5 + w * 0.2)
      before(p, q => arm(q, [cx + 2, 32 + d], [cx + 8, 42 + d], [cx + 15, 43 + d]))
      leg(p, cx, cx - s * 6, s < 0 ? 0 : s ? 1 : 0, 0.7); before(p, q => leg(q, cx, cx + s * 6 + 1, s < 0 ? 1 : 0, 1))
      before(p, q => { q.poly([[cx - 7, 29 + d], [cx + 4, 28 + d], [cx + 10, 33 + d], [cx + 8, 42 + d], [cx + 4, 48 + d], [cx - 5, 48 + d]], ball(steel, cx, 37 + d, 9, 11)); for (const v of [37, 41]) q.line(cx + 2, v + 2 + d, cx + 9, v - 1 + d, gold) })
      before(p, q => { q.poly([[cx - 7, 36 + d], [cx + 7, 44 + d], [cx + 6, 49 + d], [cx + 5 + w, 66], [cx - 2 + w, 68], [cx - 1, 54 + d], [cx - 7, 46 + d]], drape) })
      before(p, q => spikes(q, cx + 1, -1, 0.7)); before(p, q => spikes(q, cx + 1, 1, 0.55)); helm(p, cx + 3, 16 + d); before(p, q => helm(q, cx + 3, 16 + d)); halo(cx + 1, 17 + d, -1)
      before(p, q => staff(q, [cx - 13, 52 + d], [cx + 32, 39 + d])); before(p, q => fist(q, cx + 21, 42 + d)); flail([cx + 38, 37 + d], [cx + 44, 42 + d], [cx + 42 + w, 52 + d], 0.2 + w * 0.2)
      before(p, q => { arm(q, [cx - 2, 34 + d], [cx - 5, 44 + d], [cx + 3, 47 + d]); fist(q, cx + 4, 47 + d) }); before(p, q => shoulder(q, cx - 2, 33 + d)); return
    }
    const ends: [Pt, Pt] = [[X(-33), 38 + d], [X(33), 55 + d]], hands: [Pt, Pt] = [[X(-11), 43.5 + d], [X(15), 50.5 + d]]
    const arms = () => { for (const [i, k] of [[0, -1], [1, 1]]) before(p, q => { arm(q, [X(k * 15), 35 + d], [X(k * 20), 44 + d], hands[i]); if (!back) fist(q, ...hands[i]) }) }
    const flails = () => { flail([X(-39), 37 + d], [X(-42), 43 + d], [X(-36 + w * 0.7), 58 + d], 0.3 + w * 0.15); flail([X(38), 58 + d], [X(46), 44 + d], [X(38 - w * 0.5), 27 + d + w], 0.1 + w * 0.3) }
    const cape = (q: Pixels) => q.poly([[X(-12), 30 + d], [X(12), 30 + d], [X(14), 50], [X(17 + w), 68], [X(9 + w), 71], [X(2 + w), 67], [X(-8 + w), 72], [X(-15 + w), 68], [X(-26 + w * 1.5), 71], [X(-22 + w), 56]], drape)
    if (back) { before(p, q => staff(q, ...ends)); flails(); arms() } else before(p, cape)
    for (const k of [-1, 1]) before(p, q => fin(q, cx + k * 11, k))
    for (const k of [-1, 1]) before(p, q => leg(q, cx + k * 5, cx + k * 7, s * k > 0 ? 3 : 0, k * e < 0 ? 1 : 0.86))
    before(p, q => { q.poly([[cx - 14, 30 + d], [cx + 14, 30 + d], [cx + 12, 39 + d], [cx + 8, 50 + d], [cx - 8, 50 + d], [cx - 12, 39 + d]], ball(steel, cx, 38 + d, 15, 13)) })
    if (!back) { for (const k of [-1, 1]) { p.line(cx, 34 + d, cx + k * 11, 32 + d, gold, 1); p.line(cx, 38 + d, cx + k * 10, 36 + d, gold, 1); p.line(cx + k * 3, 39 + d, cx + k * 7, 44 + d, gold) } p.rect(cx - 1, 33 + d, 2, 11, gold) }
    if (back) before(p, cape)
    else {
      before(p, q => q.poly([[X(-10), 46 + d], [X(9), 47 + d], [X(8), 53 + d], [X(5 + w), 69], [X(-1 + w), 72], [X(-5 + w), 68], [X(-4), 56 + d]], drape))
      before(p, q => q.poly([[X(14), 31 + d], [X(10), 30 + d], [X(5), 41 + d], [X(-11), 46 + d], [X(-10), 51 + d], [X(8), 49 + d], [X(13), 40 + d]], drape))
    }
    for (const k of [-1, 1]) before(p, q => spikes(q, cx + k * 4, k, 1)); for (const k of [-1, 1]) before(p, q => shoulder(q, cx + k * 16.5, 35 + d))
    for (const k of [-1, 1]) halo(cx, 17 + d, k); before(p, q => helm(q, cx, 17 + d))
    if (!back) { arms(); for (const k of [-1, 1]) before(p, q => shoulder(q, cx + k * 17, 34 + d)); before(p, q => staff(q, ...ends)); before(p, q => boss(q, cx + 1, 47 + d)); for (const h of hands) before(p, q => fist(q, ...h)); flails() }
  }, spark(p, view, step) {
    const d = sink(step), f = hex('#fff3a0')
    if (view === 'side') p.rect(54, 17 + d, 3, 1, f)
    else if (view === 'front') for (const k of [-4, 2]) { p.rect(54 + k, 17 + d, 2, 1, f) }
  } },

  /** A dragon of pale mist stooping on its prey: white and ice-blue all over, bristling with spines, wings like torn veils held high, its head hung low and gaping, and a tail that curls up at the end. */
  phantasmalDragon: { w: 104, h: 84, body: 44, flies: true, glow: 0.22, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', up = [0, 3, 0, -5][step % 4], d = [0, 1, 1, 0][step % 4], w = [0, 2, 0, -2][step % 4], gape = step % 2
    const spine = (q: Pixels, x: number, y: number, u: number, v: number) => thorn(q, [x, y], [x + u, y + v], 4, (_, b) => (b > y - 1 ? ghost : pearl))
    const tail = (at: Pt[], r: number) => { const c = curve(at, 5); before(p, q => { for (let i = 1; i < c.length - 4; i += 3) { const a = c[i - 1], b = c[i + 1], n = Math.hypot(b[0] - a[0], b[1] - a[1]) || 1, k = side ? -1 : back ? (i % 2 ? 1 : -1) : 1; spine(q, c[i][0], c[i][1], (k * (b[1] - a[1]) / n) * 7, (-k * (b[0] - a[0]) / n) * 7) } tube(q, at, r, 1, scales) }) }
    if (side) {
      const sx = 54, sy = 39 + d
      before(p, q => veil(q, [sx + 2, sy - 6], [sx + 13, sy - 27 - up * 0.7], [[sx + 45, sy - 31 - up], [sx + 40, sy - 17 - up * 0.5], [sx + 27, sy - 7], [sx + 13, sy - 2]], 0.84))
      tail([[sx - 24, sy + 7], [sx - 33, sy + 18], [sx - 34, sy + 32], [sx - 22, 76], [sx - 7, 76 + w * 0.4], [sx - 2, 68], [sx - 10, 63 + w * 0.4], [sx - 13, 69]], 6.5)
      before(p, q => { tube(q, [[sx - 15, sy + 8], [sx - 9, sy + 15 + w], [sx - 14, sy + 23 + w]], 5, 3, (a, b, c, x, y) => lit(scales(a, b, c, x, y), 0.78)); talons(q, sx - 14, sy + 25 + w, 0.78) })
      before(p, q => { tube(q, [[sx + 4, sy + 4], [sx + 9, sy + 13 - w], [sx + 6, sy + 20 - w]], 4.6, 2.8, (a, b, c, x, y) => lit(scales(a, b, c, x, y), 0.78)); talons(q, sx + 7, sy + 22 - w, 0.78) })
      before(p, q => { for (const [x, y, u, v] of [[-26, 2, -8, -6], [-19, -2, -6, -9], [6, -8, 2, -11], [13, -9, 6, -10], [19, -6, 9, -8], [23, 0, 10, -4], [24, 5, 9, 0]] as [number, number, number, number][]) spine(q, sx + x, sy + y, u, v); tube(q, [[sx - 24, sy + 7], [sx - 12, sy + 3], [sx + 2, sy + 1]], 8.5, 11.5, scales) })
      const P = turned(sx + 20, sy + 13, 0.3 + gape * 0.05)
      before(p, q => { tube(q, [[sx + 2, sy + 1], [sx + 13, sy - 1], [sx + 19, sy + 5], [sx + 20, sy + 12]], 11, 6.5, (t, across, shade, x, y) => (across > 0.25 && t > 0.15 ? (Math.floor(t * 22) % 3 === 0 ? haze : pearl) : scales(t * 0.7, across, shade, x, y))) })
      before(p, q => { for (const [u, v, a, b] of [[-3, -3, -11, -8], [1, -4, -7, -13], [-4, 1, -11, 0], [-3, 5, -10, 7]]) thorn(q, P(u, v), P(a, b), 3.6, pearl)
        q.poly([P(0, 2), P(21, 3), P(18, 13 + gape), P(11, 20 + gape * 2), P(3, 13), P(-1, 8)], gloom); q.poly([P(3, 9), P(11, 9), P(14, 15 + gape), P(10, 18 + gape)], deep)
        q.poly([P(-4, 5), P(0, 7), P(5, 12), P(13, 18 + gape * 2), P(17, 20 + gape * 2), P(16, 24 + gape * 2), P(10, 23 + gape * 2), P(6, 26 + gape * 2), P(4, 20 + gape), P(-3, 20), P(-1, 15), P(-7, 13)], (x, y) => ((x + y) % 5 === 0 ? haze : ghost))
        q.poly([P(-5, 7), P(-5, -3), P(1, -7), P(8, -5), P(13, -3), P(20, -4), P(25, 0), P(24, 4), P(17, 4), P(9, 4), P(3, 6)], (x, y) => (y < P(8, -2)[1] + (x - P(8, 0)[0]) * 0.3 ? pearl : (x * 2 + y) % 6 === 0 ? haze : ghost))
        for (const u of [7, 11, 15, 19, 23]) thorn(q, P(u, 3), P(u - 0.5, 8.5 + (u === 19 ? 2 : 0)), 2.6, WHITE); for (const [u, v] of [[6, 13], [9, 16], [12, 18]]) thorn(q, P(u, v + gape), P(u + 2, v - 5 + gape), 2.4, WHITE)
      }); const [ex, ey] = P(6, -2); p.rect(ex - 2, ey - 1, 4, 1, deep); p.rect(ex - 1, ey, 3, 2, INK); p.set(...P(22, -1), gloom); for (const u of [10, 14]) thorn(p, P(u, -3), P(u - 2, -7), 2, pearl)
      before(p, q => veil(q, [sx - 3, sy - 4], [sx - 10, sy - 29 - up], [[sx - 46, sy - 30 - up * 1.3], [sx - 49, sy - 13 - up * 0.7], [sx - 37, sy - 1 - up * 0.3], [sx - 20, sy + 4]], 1))
      before(p, q => { tube(q, [[sx - 21, sy + 7], [sx - 17, sy + 18 - w], [sx - 24, sy + 27 - w]], 7, 3.4, scales); talons(q, sx - 23, sy + 29 - w, 1) })
      before(p, q => { tube(q, [[sx - 2, sy + 3], [sx - 5, sy + 14 + w], [sx + 1, sy + 23 + w]], 6.2, 3.2, scales); thorn(q, [sx - 6, sy + 13 + w], [sx - 12, sy + 10 + w], 4, pearl); talons(q, sx + 1, sy + 25 + w, 1) }); return
    }
    const cx = 52, e = back ? -1 : 1, y = 38 + d
    const wings = () => { for (const k of [-1, 1]) before(p, q => veil(q, [cx + k * 7, y - 5], [cx + k * 19, y - 29 - up], [[cx + k * 48, y - 27 - up * 1.2], [cx + k * 49, y - 8 - up * 0.6], [cx + k * 38, y + 5 - up * 0.3], [cx + k * 20, y + 9]], k < 0 ? 1 : 0.9)) }
    const curl = () => tail([[cx, y + 11], [cx - e * 4, y + 26], [cx - e * 15, y + 37], [cx - e * 27, y + 39 + w * 0.4], [cx - e * 31, y + 31], [cx - e * 25, y + 27 + w * 0.4], [cx - e * 22, y + 32]], 6.5)
    const hind = () => { for (const k of [-1, 1]) before(p, q => { tube(q, [[cx + k * 7, y + 10], [cx + k * 13, y + 20 + k * w], [cx + k * 10, y + 29 + k * w]], 6, 3.2, scales); talons(q, cx + k * 10, y + 31 + k * w, k < 0 ? 1 : 0.86, 0) }) }
    const fore = () => { for (const k of [-1, 1]) before(p, q => { tube(q, [[cx + k * 10, y - 1], [cx + k * 19, y + 7 - k * w], [cx + k * 18, y + 16 - k * w]], 5.6, 3.2, scales); thorn(q, [cx + k * 20, y + 7 - k * w], [cx + k * 26, y + 4 - k * w], 4, pearl); talons(q, cx + k * 18, y + 18 - k * w, k < 0 ? 1 : 0.86, 0) }) }
    if (!back) { wings(); curl(); hind() } else { fore(); hind() }
    before(p, q => { for (const k of [-1, 1]) for (const [u, v, a, b] of [[7, -7, 6, -7], [10, -3, 8, -4], [11, 2, 7, 0]]) spine(q, cx + k * u, y + v, k * a, b); q.ellipse(cx, y + 2, 12, 14, (x, b) => scales(0, 0, ((x - cx) / 12) * 0.5 + ((b - y) / 14) * 0.85, x, b)) })
    if (back) {
      wings(); before(p, q => { for (const k of [-1, 1]) { thorn(q, [cx + k * 4, y - 10], [cx + k * 9, y - 20], 4, pearl) } q.ellipse(cx, y - 8, 7.5, 7, ball(ghost, cx, y - 8, 7.5, 7)) }); curl()
      before(p, q => { for (let i = 0; i < 6; i++) q.poly([[cx - 3, y - 7 + i * 4], [cx, y - 14 + i * 4], [cx + 3, y - 7 + i * 4]], (x) => (x < cx ? pearl : haze)) }); return
    }
    fore()
    const hy = y + 4
    before(p, q => {
      for (const k of [-1, 1]) for (const [u, v, a, b] of [[5, -6, 10, -18], [8, -3, 17, -10], [8, 2, 16, 1], [7, 7, 14, 10]]) thorn(q, [cx + k * u, hy + v], [cx + k * a, hy + b], 4, pearl)
      q.poly([[cx - 8, hy + 2], [cx + 8, hy + 2], [cx + 8, hy + 16 + gape], [cx + 4, hy + 23 + gape * 2], [cx - 4, hy + 23 + gape * 2], [cx - 8, hy + 16 + gape]], (x, b) => ((x + b) % 5 === 0 ? haze : ghost))
      q.poly([[cx - 6, hy + 5], [cx + 6, hy + 5], [cx + 6, hy + 15 + gape], [cx + 3, hy + 20 + gape * 2], [cx - 3, hy + 20 + gape * 2], [cx - 6, hy + 15 + gape]], gloom); q.ellipse(cx, hy + 16 + gape, 2.6, 3.4, deep)
      q.poly([[cx - 9, hy + 2], [cx - 9, hy - 4], [cx - 5, hy - 9], [cx + 5, hy - 9], [cx + 9, hy - 4], [cx + 9, hy + 2], [cx + 6, hy + 5], [cx - 6, hy + 5]], (x, b) => (b < hy - 5 ? pearl : x > cx + 4 ? haze : ghost))
      for (const u of [-3.5, 3.5]) thorn(q, [cx + u, hy + 21 + gape * 2], [cx + u * 0.9, hy + 16 + gape * 2], 2.8, WHITE)
    })
    for (const k of [-1, 1]) { p.poly([[cx + k * 4, hy], [cx + k * 9, hy - 5], [cx + k * 9, hy - 1], [cx + k * 6, hy + 1]], INK); p.line(cx + k * 3 - 0.5, hy - 2, cx + k * 9 - 0.5, hy - 6, pearl) }
    // The long snout comes straight at us.
    before(p, q => { for (const u of [-7, -4, 4, 7]) thorn(q, [cx + u, hy + 8], [cx + u, hy + (Math.abs(u) > 5 ? 17 : 14)], 3.4, WHITE); for (const u of [-1.5, 1.5]) thorn(q, [cx + u, hy + 9], [cx + u, hy + 13], 2.4, WHITE); q.poly([[cx - 3, hy - 6], [cx + 3, hy - 6], [cx + 6, hy + 2], [cx + 9, hy + 5], [cx + 8, hy + 10], [cx - 8, hy + 10], [cx - 9, hy + 5], [cx - 6, hy + 2]], (x, b) => (Math.abs(x + 0.5 - cx) < 2 || b < hy + 4 ? pearl : b > hy + 8 ? haze : ghost)) }, 0.5)
    for (const k of [-1, 1]) { p.rect(cx + k * 4 - 1, hy + 6, 2, 1, deep); p.rect(cx - 1, hy - 4 + k * 2, 2, 1, haze) }
  } },

  /** A vampire lord with cropped black hair and long ears, all in dark plate under a blood-red cloak that streams out to one side: one gauntlet on the pommel of a broad sword, point to the ground, the other held up before his face, closing on something. */
  bloodlordOfVaasgoth: { w: 84, h: 68, body: 44, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = side ? 42 : back ? 48 : 36, e = back ? -1 : 1, foot = 66, s = legs(step), d = sink(step), w = [0, 2, 0, -2][step % 4], X = (u: number) => cx + e * u, shut = step === 1 || step === 2
    const plate = hex('#5b5c68'), dark = hex('#33323e'), shine = hex('#a9adb9'), cloak = hex('#9c2822'), deepred = hex('#651619'), bright = hex('#d4503a'), skin = hex('#bdb3a2'), shade = hex('#857b72'), hairs = hex('#2b2428'), belt = hex('#5d4632'), steel = hex('#d6dce4')
    const cloth: Fill = (x, y) => { const k = (x * 0.8 + y * 0.9 + Math.sin(x * 0.2) * 3 + 90) % 9; return k < 2.6 ? deepred : k > 7.4 ? bright : cloak }
    const sword = (q: Pixels, a: Pt, b: Pt) => { const P = turned(a[0], a[1], Math.atan2(b[1] - a[1], b[0] - a[0])), n = Math.hypot(b[0] - a[0], b[1] - a[1]); q.poly([P(7, -3.4), P(n - 5, -2.8), P(n, 0), P(n - 5, 2.8), P(7, 3.4)], steel); q.poly([P(7, 0.4), P(n - 1, 0), P(n - 5, 2.8), P(7, 3.4)], hex('#8f98a8')); q.line(...P(9, -1.5), ...P(n - 7, -1.2), WHITE); bar(q, P(0, 0), P(7, 0), 2.6, belt); bar(q, P(6, -8), P(7, 8), 2.4, shine); for (const k of [-8, 8]) q.ellipse(...P(6, k), 1.6, 1.6, plate); q.ellipse(...P(-1, 0), 2.2, 2.2, shine) }
    const claw = (q: Pixels, x: number, y: number, kind: 'up' | 'down', k = 1) => { q.ellipse(x, y, 3.6, 3.6, plate); q.rect(x - 2, y - 2, 2, 1, shine); for (const u of [-3, -1, 1, 3]) { if (kind === 'down') { q.line(x + u, y, x + u * 1.5, y + 4, u % 2 && u < 0 ? shine : dark); continue } if (shut) { q.rect(x + u - 0.5, y - 4, 1, 3, u < 0 ? shine : dark); q.rect(x + u - 0.5, y - 2, 1, 1, INK) } else { q.line(x + u, y - 2, x + u * 1.5, y - 6, u < 0 ? shine : plate); q.set(x + u * 1.5 - k, y - 7, shine) } } }
    const arm = (q: Pixels, at: Pt[], t = 1) => { limb(q, at, 6.4, slab(lit(plate, t), at[1][0] - 4, 8), 5); q.ellipse(at[1][0], at[1][1], 3, 2.8, lit(dark, t)); q.rect(at[1][0] - 2, at[1][1] - 1, 2, 1, shine); thorn(q, [at[1][0], at[1][1] + 1], [at[1][0] + (at[1][0] > cx ? 5 : -5), at[1][1] + 3], 3, lit(plate, t)) }
    const leg = (q: Pixels, x0: number, x: number, up: number, t: number) => { limb(q, [[x0, 43 + d], [x, 52 + d * 0.5 - up], [x - (side ? 1 : 0), 61 - up]], 8, slab(lit(dark, t * 1.15), x - 4, 8), 5.6); q.ellipse(x, 52 + d * 0.5 - up, 3.2, 3, lit(plate, t)); q.rect(x - 2, 51 + d * 0.5 - up, 2, 1, shine); for (const v of [56, 59]) q.rect(x - 3, v - up, 5, 1, lit(plate, t)); q.poly([[x - 4, foot - up], [x - 4, foot - 4 - up], [x + 3, foot - 4 - up], [x + (side ? 8 : 4), foot - up]], lit(plate, t * 0.8)) }
    const scabbard = (a: Pt, b: Pt) => before(p, q => { bar(q, a, b, 4.4, dark, 2.4); bar(q, b, [b[0] + (b[0] - a[0]) * 0.1, b[1] + (b[1] - a[1]) * 0.1], 3, shine, 1) })
    const shoulder = (q: Pixels, x: number, y: number) => { orb(q, x, y, 5.6, 4.8, plate); q.line(x - 4, y + 1, x + 3, y + 2, dark); q.line(x - 3, y - 2, x, y - 3, shine) }
    // The cloak's long end, blown out sideways and rolled over at the tip.
    const sail = (q: Pixels, k: number, x: number) => { q.poly(curve([[x, 24 + d], [x + k * 10, 32 + d], [x + k * 20, 32 + w + d], [x + k * 30, 27 + w * 1.5 + d], [x + k * 38, 32 + w * 1.5 + d], [x + k * 36, 39 + w * 1.5 + d], [x + k * 30, 36 + w * 1.5 + d], [x + k * 32, 45 + w], [x + k * 38, 54 + w], [x + k * 27, 52 + w], [x + k * 18, 59 + w], [x + k * 9, 55], [x, 60]], 5), cloth) }
    const head = (q: Pixels, x: number, y: number) => {
      if (side) { thorn(q, [x - 1, y + 2], [x - 7, y - 3], 5, skin); q.poly([[x - 6, y + 6], [x - 7, y - 2], [x - 4, y - 7], [x + 3, y - 7], [x + 6, y - 3], [x + 6, y], [x + 9, y + 3], [x + 6, y + 4], [x + 6, y + 8], [x + 2, y + 10], [x - 3, y + 9]], (u) => (u < x - 2 ? shade : skin)); q.poly([[x - 7, y + 4], [x - 7, y - 3], [x - 4, y - 8], [x + 3, y - 8], [x + 6, y - 4], [x + 2, y - 5], [x, y - 1], [x - 3, y], [x - 4, y + 5]], hairs); q.poly([[x - 2, y + 4], [x - 8, y - 4], [x, y + 1]], skin); q.line(x + 2, y - 2, x + 6, y, INK); q.rect(x + 4, y, 2, 1, hex('#f3ead2')); q.rect(x + 5, y, 1, 1, INK); q.line(x + 2, y + 6, x + 6, y + 6, INK); q.rect(x + 5, y + 7, 1, 2, WHITE); return }
      for (const k of [-1, 1]) thorn(q, [x + k * 6, y + 2], [x + k * 11, y - 3], 5, k < 0 ? skin : shade)
      q.poly([[x - 7, y + 2], [x - 7, y - 4], [x - 4, y - 8], [x + 4, y - 8], [x + 7, y - 4], [x + 7, y + 2], [x + 5, y + 7], [x + 2, y + 10], [x - 2, y + 10], [x - 5, y + 7]], back ? hairs : (u, v) => (u > x + 3 || (v > y + 4 && Math.abs(u - x + 0.5) > 3.5) ? shade : skin))
      if (back) { q.poly([[x - 4, y + 6], [x + 4, y + 6], [x + 3, y + 10], [x - 3, y + 10]], shade); return }
      q.poly([[x - 7, y], [x - 7, y - 4], [x - 4, y - 8], [x + 4, y - 8], [x + 7, y - 4], [x + 7, y], [x + 5, y - 4], [x + 2, y - 5], [x, y - 3], [x - 2, y - 5], [x - 5, y - 4]], hairs); q.line(x - 3, y - 7, x, y - 7, hex('#57494d'))
      q.line(x - 5, y - 2, x - 2, y, INK); q.line(x + 4, y - 2, x + 1, y, INK); q.rect(x - 4, y, 2, 1, hex('#f3ead2')); q.rect(x + 2, y, 2, 1, hex('#f3ead2')); q.rect(x - 3, y, 1, 1, INK); q.rect(x + 2, y, 1, 1, INK); q.rect(x - 4, y + 1, 2, 1, shade); q.rect(x + 2, y + 1, 2, 1, shade); q.rect(x - 1, y + 2, 2, 2, shade); q.rect(x - 3, y + 6, 6, 1, INK); q.rect(x - 2, y + 7, 1, 1, WHITE); q.rect(x + 1, y + 7, 1, 1, WHITE)
    }
    if (side) {
      const hx = cx + 3, hy = 13 + d
      before(p, q => sail(q, -1, cx - 1)); before(p, q => arm(q, [[cx + 3, 28 + d], [cx + 9, 36 + d], [cx + 15, 26 + d]], 0.8)); before(p, q => claw(q, cx + 15, 22 + d, 'up'))
      leg(p, cx, cx - s * 6 - 1, s > 0 ? 1 : 0, 0.72); before(p, q => leg(q, cx, cx + s * 6 + 1, s < 0 ? 1 : 0, 1))
      before(p, q => { q.poly([[cx - 6, 26 + d], [cx + 4, 25 + d], [cx + 8, 30 + d], [cx + 6, 42 + d], [cx - 5, 42 + d]], slab(plate, cx - 6, 14)); q.rect(cx - 5, 38 + d, 11, 2, belt); q.poly([[cx - 6, 41 + d], [cx + 6, 41 + d], [cx + 7, 47 + d], [cx, 45 + d], [cx - 6, 48 + d]], dark) }); scabbard([cx - 3, 41 + d], [cx - 20, 47 + d + w * 0.5])
      before(p, q => head(q, hx, hy)); before(p, q => q.poly([[cx - 8, 30 + d], [cx - 6, 22 + d], [cx, 21 + d], [cx + 7, 25 + d], [cx + 5, 29 + d], [cx - 1, 27 + d], [cx - 4, 36 + d]], cloth))
      before(p, q => sword(q, [cx + 12, 34 + d], [cx + 20 + s * 2, 65])); before(p, q => { arm(q, [[cx - 2, 30 + d], [cx, 38 + d], [cx + 9, 36 + d]]); claw(q, cx + 12, 34 + d, 'down') }); before(p, q => shoulder(q, cx - 2, 29 + d)); return
    }
    const cape = (q: Pixels) => { q.poly([[X(-11), 26 + d], [X(11), 26 + d], [X(13), 44], [X(12), 62], [X(4), 59], [X(-5), 63], [X(-14), 59], [X(-13), 44]], cloth); sail(q, e, X(4)) }
    const swordArm = () => { before(p, q => sword(q, [X(-17), 35 + d], [X(-7 + s), 65])); before(p, q => { arm(q, [[X(-11), 30 + d], [X(-19), 35 + d], [X(-17), 34 + d]]); claw(q, X(-17), 34 + d, 'down') }) }
    const fist = () => before(p, q => { arm(q, [[X(11), 30 + d], [X(18), 35 + d], [X(15), 22 + d]]); claw(q, X(14.5), 17 + d, 'up', e) })
    if (back) { swordArm(); fist() } else { before(p, cape); scabbard([X(5), 42 + d], [X(-27), 50 + d + w * 0.5]) }
    for (const k of [-1, 1]) before(p, q => leg(q, cx + k * 4, cx + k * 5.5, s * k > 0 ? 2 : 0, k < 0 ? 1 : 0.85))
    before(p, q => { q.poly([[cx - 10, 26 + d], [cx + 10, 26 + d], [cx + 9, 34 + d], [cx + 6, 42 + d], [cx - 6, 42 + d], [cx - 9, 34 + d]], slab(plate, cx - 10, 20)); q.poly([[cx - 7, 41 + d], [cx + 7, 41 + d], [cx + 9, 48 + d], [cx + 2, 46 + d], [cx, 49 + d], [cx - 2, 46 + d], [cx - 9, 48 + d]], dark) })
    p.rect(cx - 7, 38 + d, 14, 3, belt); p.rect(cx - 2, 38 + d, 4, 3, shine); p.line(cx - 7, 30 + d, cx - 1, 33 + d, dark); p.line(cx + 6, 30 + d, cx, 33 + d, dark); p.rect(cx - 0.5, 28 + d, 1, 9, shine); p.line(cx - 6, 28 + d, cx - 4, 30 + d, shine)
    for (const k of [-1, 1]) before(p, q => shoulder(q, cx + k * 10.5, 29 + d))
    if (back) { before(p, cape); before(p, q => head(q, cx, 14 + d)); before(p, q => q.poly([[cx - 10, 29 + d], [cx - 7, 22 + d], [cx + 7, 22 + d], [cx + 10, 29 + d], [cx, 31 + d]], cloth)); return }
    before(p, q => head(q, cx, 14 + d)); before(p, q => q.poly([[cx - 11, 29 + d], [cx - 8, 22 + d], [cx - 5, 22 + d], [cx, 26 + d], [cx + 5, 22 + d], [cx + 8, 22 + d], [cx + 11, 29 + d], [cx + 4, 29 + d], [cx + 1, 34 + d], [cx - 2, 29 + d]], cloth)); swordArm(); fist()
  } },

  /** A bird of molten rock and white fire, screaming: its head thrown back, a hooked beak straight up and the long toothed jaw straight out, with whiskers of flame about its throat and wings that are nothing but fire. */
  chandrasPhoenix: { w: 100, h: 84, body: 44, flies: true, glow: 0.55, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', up = [0, 6, 1, -5][step % 4], d = [0, 1, 1, 0][step % 4], f = (i: number, k = 2) => Math.sin(i * 2.1 + step * 1.57) * k, gape = step % 2, skin = molten(step)
    // A wing is an arm with tongues of fire along it, the longest at the end.
    const wing = (q: Pixels, at: Pt[], lick: (t: number) => Pt, n: number, hot: number) => { const c = curve(at, 6); for (let i = n; i >= 0; i--) { const t = i / n, a = c[Math.round(t * (c.length - 1))], [u, v] = lick(t); tongue(q, [a, [a[0] + u * 0.5 + f(i, 1.5), a[1] + v * 0.5], [a[0] + u + f(i), a[1] + v + f(i + 1)]], 4.2, hot - (i % 2) * 0.22) } tube(q, at, 4.6, 2.2, (_, u) => (Math.abs(u) < 0.45 ? white : blaze)) }
    const foot = (q: Pixels, x: number, y: number) => { limb(q, [[x, y - 9], [x + 1, y - 3]], 4, red, 3); for (const u of [-3, 0, 3]) { q.line(x + 1, y - 3, x + u + 1, y, orange, 2); q.rect(x + u + 1, y + 1, 1, 2, coal) } }
    if (side) {
      const cx = 50, y = 46 + d
      before(p, q => wing(q, [[cx + 2, y - 4], [cx - 2, y - 22 - up * 0.4], [cx + 5, y - 36 - up * 0.3]], t => [-6 - t * 9, -4 - t * 2 + 8 * (1 - t)], 6, 0.85), 0.5)
      before(p, q => { for (const [i, [u, v]] of ([[-34, 20], [-38, 28], [-26, 32], [-16, 33]] as Pt[]).entries()) tongue(q, [[cx - 9, y + 10], [cx - 9 + u * 0.5, y + 12 + v * 0.35 + f(i, 1.5)], [cx - 9 + u, y + v + f(i)]], 5, 1 - (i % 2) * 0.15) }, 0.5)
      before(p, q => foot(q, cx + 2, y + 27 + f(1, 1)), 0.5); before(p, q => foot(q, cx + 10, y + 24 - f(1, 1)), 0.5)
      before(p, q => tube(q, [[cx - 11, y + 11], [cx, y + 9], [cx + 9, y], [cx + 13, y - 11], [cx + 15, y - 18]], 7.5, 7, (t, a, s, x, v) => (a < -0.55 ? blaze : a < -0.3 ? orange : skin(t * 0.8, a, s, x, v))), 0.5)
      for (const k of [0, 1, 2, 3, 4]) before(p, q => tongue(q, [[cx + 11 - k * 1.5, y - 19 + k * 5], [cx + 1 - k * 2, y - 22 + k * 5 + f(k, 1.5)], [cx - 10 - k * 1.5, y - 17 + k * 6 + f(k + 1)]], 3.2), 0.5)
      const hx = cx + 17, hy = y - 20, j = gape
      before(p, q => {
        q.poly([[hx - 4, hy + 8], [hx - 1, hy - 8], [hx + 7, hy - 9], [hx + 12, hy + 2], [hx + 18, hy + 7 + j], [hx + 6, hy + 11]], hex('#c2281c')); q.poly([[hx + 1, hy + 5], [hx + 3, hy - 8], [hx + 5, hy - 8], [hx + 7, hy + 6]], orange)
        // The upper beak, up and hooked over; then the jaw.
        q.poly(curve([[hx - 7, hy + 4], [hx - 7, hy - 6], [hx - 4 - j, hy - 15], [hx + 3 - j, hy - 19], [hx + 10 - j, hy - 17], [hx + 12 - j, hy - 11], [hx + 8 - j, hy - 14], [hx + 3, hy - 12], [hx + 1, hy - 4], [hx - 1, hy + 4]], 4), (x, v) => (x < hx - 3 || v < hy - 16 ? blaze : (x + v) % 6 === 0 ? coal : orange))
        q.poly([[hx - 4, hy + 5], [hx + 4, hy + 6], [hx + 13, hy + 4 + j], [hx + 25, hy + 5 + j * 2], [hx + 27, hy + 2 + j * 2], [hx + 29, hy + 8 + j * 2], [hx + 22, hy + 12 + j * 2], [hx + 8, hy + 13 + j], [hx - 3, hy + 13]], (x, v) => (v > hy + 9 + j ? red : (x * 2 + v) % 7 === 0 ? coal : orange))
        for (const u of [10, 14, 18, 22]) thorn(q, [hx + u, hy + 5 + j * (u > 15 ? 2 : 1)], [hx + u + 0.5, hy + 0.5 + j * (u > 15 ? 2 : 1)], 3, hex('#fff0b8'))
      }, 0.25); p.rect(hx - 5, hy - 5, 3, 2, INK); p.rect(hx - 4, hy - 5, 1, 1, white); for (const k of [0, 1, 2]) before(p, q => tongue(q, [[hx + k * 4, hy + 12], [hx + 3 + k * 4, hy + 17 + f(k, 1)], [hx + 9 + k * 5, hy + 18 - k + f(k)]], 1.9, 0.9), 0.5)
      before(p, q => wing(q, [[cx - 2, y + 3], [cx - 18, y - 9 - up], [cx - 30, y - 5 - up * 1.3]], t => [-8 - t * 6, 20 - t * 10 - up * 0.3], 7, 1.05), 0.5); return
    }
    const cx = 50, y = 46 + d
    const tail = (q: Pixels) => { for (const [i, u] of [-14, 14, -7, 7, 0].entries()) tongue(q, [[cx, y + 12], [cx + u * 0.6 + f(i, 1.5), y + 21], [cx + u + f(i), y + 30 + (i > 1 ? 4 : 0)]], 4.6, 1 - (i % 2) * 0.1) }
    const wings = () => { for (const k of [-1, 1]) before(p, q => wing(q, [[cx + k * 6, y - 2], [cx + k * 20, y - 18 - up * 0.7], [cx + k * 32, y - 28 - up]], t => [k * (4 + t * 9), 30 - t * 36], 9, k < 0 ? 1.05 : 0.95), 0.5) }
    wings(); if (!back) before(p, tail, 0.5)
    for (const k of [-1, 1]) before(p, q => foot(q, cx + k * 6, y + 25 + k * f(1, 1)), 0.5)
    before(p, q => { q.ellipse(cx, y + 5, 11, 13, (x, v) => skin(0, 0, ((x - cx) / 11) * 0.5 + ((v - y - 5) / 13) * 0.85, x, v)); tube(q, [[cx, y], [cx, y - 10], [cx, y - 18]], 9, 7.5, (_, a, s, x, v) => skin(0, a, s, x, v)) }, 0.5)
    if (back) {
      before(p, tail, 0.5); before(p, q => { for (const [i, [u, v]] of ([[-10, 4], [10, 4], [-6, 12], [6, 12], [0, 16]] as Pt[]).entries()) tongue(q, [[cx + u * 0.3, y - 14], [cx + u * 0.8 + f(i, 1), y - 12 + v * 0.5], [cx + u * 1.3 + f(i), y - 10 + v]], 4) }, 0.5)
      before(p, q => { q.ellipse(cx, y - 22, 7.5, 9, (x, v) => ((x + v) % 6 === 0 ? coal : x < cx - 2 ? blaze : orange)); q.poly([[cx - 5, y - 28], [cx, y - 37], [cx + 5, y - 28]], orange); q.rect(cx - 1, y - 34, 1, 10, blaze) }, 0.4); return
    }
    for (const k of [-1, 1]) for (const i of [0, 1, 2]) before(p, q => tongue(q, [[cx + k * 5, y - 17 + i * 5], [cx + k * 12, y - 16 + i * 6 + f(i, 1.5)], [cx + k * (18 - i * 2), y - 10 + i * 7 + f(i + k)]], 3.2), 0.5)
    const hy = y - 18, j = gape
    before(p, q => {
      // Straight into the scream: the beak above, the gullet, and the jaw toward us with its teeth.
      q.poly([[cx - 8, hy + 2], [cx - 8, hy - 8], [cx - 5, hy - 15], [cx, hy - 20], [cx + 5, hy - 15], [cx + 8, hy - 8], [cx + 8, hy + 2]], (x, v) => (v < hy - 15 || x < cx - 5 ? blaze : (x + v) % 6 === 0 ? coal : orange))
      q.poly([[cx - 7, hy - 4], [cx - 4, hy - 9], [cx, hy - 11], [cx + 4, hy - 9], [cx + 7, hy - 4], [cx + 7, hy + 8 + j], [cx - 7, hy + 8 + j]], hex('#a31c18')); q.poly([[cx - 2, hy - 6], [cx + 2, hy - 6], [cx + 3, hy + 8], [cx - 3, hy + 8]], orange); q.poly([[cx - 2, hy - 12], [cx + 2, hy - 12], [cx, hy - 6]], white)
      q.poly([[cx - 9, hy + 1], [cx - 7, hy + 2], [cx - 5, hy + 8 + j], [cx, hy + 10 + j], [cx + 5, hy + 8 + j], [cx + 7, hy + 2], [cx + 9, hy + 1], [cx + 8, hy + 11 + j], [cx + 3, hy + 17 + j], [cx - 3, hy + 17 + j], [cx - 8, hy + 11 + j]], (x, v) => (v > hy + 13 + j ? red : (x * 2 + v) % 7 === 0 ? coal : orange))
      for (const u of [-6, -3, 0, 3, 6]) thorn(q, [cx + u, hy + 9 + j - Math.abs(u) * 0.7], [cx + u, hy + 4 + j - Math.abs(u) * 0.7], 2.8, hex('#fff0b8'))
    }, 0.25)
    for (const k of [-1, 1]) { p.rect(cx + k * 6 - 1, hy - 8, 2, 2, INK); p.line(cx + k * 4 - 0.5, hy - 9, cx + k * 7 - 0.5, hy - 11, coal) }
  }, spark(p, view, step) {
    const x = view === 'side' ? 42 : 50
    for (let i = 0; i < 9; i++) { const u = ((i * 37 + step * 5) % 84) - 42, v = 8 + ((i * 23 + (4 - step) * 7) % 62); if (x + u > 2 && x + u < 98) p.set(x + u, v, i % 3 ? blaze : orange) }
  } },

  /** Nothing but necks: a knot of pale moss-green ones as thick as trees, and on every one a blunt head with a red mouth full of teeth and a ruff of thorns. The lowest heads do the walking. */
  primordialHydra: { w: 116, h: 100, body: 42, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = side ? 52 : 58, e = back ? -1 : 1, s = legs(step), d = sink(step), sway = (i: number, k = 2) => Math.sin(i * 1.7 + step * 1.57) * k
    // A head from the side: where the neck ends, the way it looks, its size, and how wide it gapes.
    const head = (q: Pixels, [x, y]: Pt, a: number, k: number, gape: number, dim: number) => {
      const flip = Math.cos(a) < 0 ? -1 : 1, P = turned(x, y, a, k, flip), c = (f: RGB) => lit(f, dim), up = turned(x, y, a - gape * 0.45 * flip, k, flip), lo = turned(x, y, a + gape * 0.55 * flip, k, flip)
      for (const [u, v, m, n] of [[-2, -6, -9, -11], [0, -7, -4, -13], [-3, -3, -11, -5], [-2, 5, -9, 9], [-3, 2, -11, 3]]) thorn(q, P(u, v), P(m, n), 2.6 * k, c(bark))
      if (back) { const f: Fill = (u, v) => hide(dim)(0.5, 9, ((u - x) * 0.3 + (v - y) * 0.9) / (6.5 * k), u, v); q.ellipse(x, y, 7.4 * k, 7 * k, f); q.poly([P(0, -6), P(9, -5), P(13, 0), P(9, 5), P(0, 6)], f); for (const u of [-4, 0, 4]) thorn(q, P(u + 1, -2), P(u - 5, -5), 2.8 * k, c(bark)); return }
      q.poly([P(0, -4), up(12, 2), lo(12, -1), P(0, 5)], c(gullet)); q.poly([P(1, 1), lo(9, -2), lo(10, 1), P(1, 4)], c(gum))
      q.poly([P(-5, 6), P(-1, 1), lo(5, 1), lo(13, 0), lo(14, 3), lo(9, 6), P(0, 8)], c(fern)); q.poly([P(-6, 4), P(-5, -5), up(0, -7), up(7, -7), up(13, -4), up(15, 0), up(13, 2), up(5, 1), P(0, 2), P(-2, 6)], (u, v) => { const [m, n] = up(5, -4); return c((v - n) * flip * Math.cos(a) * flip + (u - m) * 0.3 < 0 ? sun : moss) })
      q.line(...up(5, 1), ...up(13, 2), c(gum))
      for (const u of gape < 0.6 ? [6, 12] : [5, 9, 13]) thorn(q, up(u, 1), up(u - 0.5, 5.2), 2.6 * k, c(tooth)); if (gape >= 0.6) for (const u of [7, 11.5]) thorn(q, lo(u, 1), lo(u, -3.4), 2.2 * k, c(tooth))
      const [ex, ey] = up(3, -3); q.rect(ex - 1, ey - 1, 2, 2, INK); q.set(ex - 1, ey - 1, c(tooth))
    }
    // One that looks straight at us, and is mostly mouth.
    const maw = (q: Pixels, x: number, y: number, r: number, open: number) => {
      for (let i = 0; i < 11; i++) { const a = (i / 11) * Math.PI * 2 + 0.3; thorn(q, [x + Math.cos(a) * r * 0.9, y + Math.sin(a) * r * 0.9], [x + Math.cos(a) * (r + 4.5), y + Math.sin(a) * (r + 4) - 1], 2.8, bark) }
      orb(q, x, y, r, r * 1.05, moss); q.ellipse(x - 2, y - r * 0.62, r * 0.6, r * 0.3, sun); const my = y + r * 0.2, ry = r * 0.55 + open
      q.ellipse(x, my, r * 0.74, ry, gum); q.ellipse(x, my + 0.5, r * 0.56, ry * 0.76, gullet); q.ellipse(x, my + ry * 0.55, r * 0.34, ry * 0.3, hex('#d27a6c'))
      for (const u of [-0.5, -0.18, 0.18, 0.5]) { thorn(q, [x + u * r, my - ry * (1 - Math.abs(u) * 0.6)], [x + u * r * 0.9, my - ry * 0.25 + Math.abs(u) * 2], 2.8, tooth); thorn(q, [x + u * r * 0.9, my + ry * (1 - Math.abs(u) * 0.6)], [x + u * r * 0.8, my + ry * 0.4], 2.4, tooth) }
      for (const k of [-1, 1]) q.rect(x + k * r * 0.5 - 1, y - r * 0.62, 2, 2, INK)
    }
    const neck = (at: Pt[], r0: number, r1: number, a: number, k: number, gape: number, dim = 1) => { before(p, q => tube(q, at, r0, r1, hide(dim))); before(p, q => head(q, at[at.length - 1], a, k, gape, dim)) }
    const turn = (a: number) => (back ? Math.PI - a : a), M = (at: Pt[]): Pt[] => at.map(([x, y]) => [cx + e * x, y]), PI = Math.PI
    if (side) {
      const y = 56 + d
      neck(M([[-4, y - 8], [-16, y - 20], [-20, y - 32 + sway(1)], [-12, y - 39 + sway(1)]]), 7, 5, -0.15, 0.8, 0.9, 0.74); neck(M([[4, y - 8], [10, y - 24], [6, y - 36 + sway(2)], [14, y - 40 + sway(2)]]), 7, 5, 0.1, 0.8, 0.7, 0.74)
      neck(M([[8, y + 2], [22, y + 6], [30, y + 16 + sway(3)], [28, y + 24 - (s > 0 ? 2 : 0)]]), 8, 5.5, 0.5, 0.85, 0.5, 0.74); neck(M([[-10, y + 4], [-26, y + 8], [-36, y + 18], [-32, y + 30 - (s < 0 ? 3 : 0)]]), 8, 6, 0.3, 0.85, 0.3, 0.74)
      neck(M([[-10, y - 2], [-28, y - 8], [-37, y - 18 + sway(4)], [-32, y - 25 + sway(4)]]), 8, 5.5, -0.5, 0.95, 0.9, 0.9)
      before(p, q => tube(q, M([[-16, y + 10], [-8, y - 2], [6, y - 4], [14, y + 4]]), 12, 12, hide(1)))
      neck(M([[-8, y + 6], [-12, y + 18], [-16 - s * 3, y + 26], [-8 - s * 4, 88 - (s < 0 ? 3 : 0)]]), 10, 7, 0.1, 1, 0.4)
      neck(M([[-2, y - 6], [-6, y - 20], [4, y - 30 + sway(5)], [14, y - 27 + sway(5)]]), 9, 6, 0.1, 1.1, 1)
      neck(M([[10, y + 6], [16, y + 16], [12 + s * 3, y + 24], [18 + s * 4, 88 - (s > 0 ? 3 : 0)]]), 10, 7, 0.1, 1, 0.5)
      neck(M([[8, y - 2], [22, y - 10], [34, y - 4 + sway(6)], [41, y - 2 + sway(6)]]), 10, 7.5, 0.15, 1.25, 1.1 + (step % 2) * 0.15); return
    }
    const y = 54 + d
    const far = () => {
      neck(M([[-2, y - 8], [-6, y - 22], [-16, y - 32 + sway(1)], [-22, y - 34 + sway(1)]]), 7, 5, turn(PI - 0.15), 0.8, 0.8, 0.74); neck(M([[6, y - 8], [12, y - 24], [4, y - 37 + sway(2)], [10, y - 40 + sway(2)]]), 7, 5, turn(0.1), 0.8, 0.9, 0.74)
      neck(M([[10, y + 4], [28, y + 4], [40, y - 2 + sway(3)], [42, y - 10 + sway(3)]]), 7.5, 5.5, turn(-0.9), 0.85, 0.6, 0.76)
    }
    const near = () => {
      neck(M([[10, y - 4], [20, y - 16], [30, y - 24 + sway(4)], [36, y - 27 + sway(4)]]), 9, 6, turn(-0.1), 1.05, 1)
      neck(M([[-8, y + 6], [-22, y + 16], [-34, y + 22], [-37, 88 - (s > 0 ? 3 : 0)]]), 9, 6.5, turn(PI - 0.2), 0.9, 0.3, 0.9); neck(M([[10, y + 8], [26, y + 14], [36, y + 22], [36, 88 - (s < 0 ? 3 : 0)]]), 9, 6.5, turn(0.2), 0.95, 0.4, 0.9)
      before(p, q => tube(q, M([[-14, y + 8], [-4, y - 3], [6, y - 3], [14, y + 8]]), 12, 12, hide(1)))
    }
    const front = () => {
      neck(M([[-6, y + 6], [-10, y + 18], [-15, y + 26], [-13, 87 - (s < 0 ? 3 : 0)]]), 9.5, 7, turn(PI - 0.3), 1, 0.5); neck(M([[6, y + 6], [8, y + 18], [14, y + 26], [13, 87 - (s > 0 ? 3 : 0)]]), 9.5, 7, turn(0.2), 1.05, 0.9)
      neck(M([[-2, y - 6], [-2, y - 20], [-12, y - 26 + sway(5)], [-20, y - 20 + sway(5)]]), 9, 6.5, turn(PI - 0.5), 1, 0.9)
    }
    if (back) { front(); near(); far(); before(p, q => tube(q, M([[-12, y + 10], [-3, y], [6, y], [12, y + 10]]), 11, 11, hide(0.92))); before(p, q => { tube(q, M([[-8, y + 2], [-24, y + 6], [-34, y]]), 10, 8, hide(1)) }); before(p, q => { const x = cx - e * 37, v = y - 2 + sway(6, 1); for (let i = 0; i < 11; i++) { const a = (i / 11) * PI * 2 + 0.3; thorn(q, [x + Math.cos(a) * 8, v + Math.sin(a) * 8], [x + Math.cos(a) * 14, v + Math.sin(a) * 13.5], 2.8, bark) } q.ellipse(x, v, 9.5, 10, (a, b) => hide(1)(0.5, 9, ((a - x) * 0.3 + (b - v) * 0.9) / 10, a, b)); for (const k of [-4, 0, 4]) thorn(q, [x + k, v], [x + k * 1.4 + 2, v - 7], 3, bark) }); return }
    far(); near(); front()
    before(p, q => tube(q, [[cx - 6, y], [cx - 20, y + 7], [cx - 33, y + 3], [cx - 37, y - 2]], 10, 8, hide(1))); before(p, q => maw(q, cx - 37, y - 2 + sway(6, 1), 11, (step % 2) * 1.2))
  } },
} satisfies Record<string, Beast>
