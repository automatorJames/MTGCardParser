import { type Fill, hex, lit, type Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, feathers, INK, legs, orb, sink, slab, WHITE } from './tools.ts'

type Spot = [number, number]
/** A bent limb: through the points in straight runs, from one thickness to another. */
const rope = (p: Pixels, pts: Spot[], from: number, to: number, f: Fill) => {
  const n = 14 * (pts.length - 1)
  for (let i = 0; i <= n; i++) {
    const k = Math.min(pts.length - 2, Math.floor(i / 14)), t = i / 14 - k, [a, b] = [pts[k], pts[k + 1]], r = from + (to - from) * (i / n), x = a[0] + (b[0] - a[0]) * t, y = a[1] + (b[1] - a[1]) * t
    if (r < 1) p.rect(Math.floor(x), Math.floor(y), 1, 1, f); else p.ellipse(x, y, r, r, f)
  }
}
/** A spike with its foot at one point and its tip at another. */
const spike = (p: Pixels, [x, y]: Spot, [u, v]: Spot, wide: number, f: Fill) => { const n = Math.hypot(u - x, v - y) || 1, a = (-(v - y) / n) * wide / 2, b = ((u - x) / n) * wide / 2; p.poly([[x + a, y + b], [u, v], [x - a, y - b]], f) }

const ARM = hex('#9a3f58'), SUCKER = hex('#f0b8b4')
/** An arm of an octopus through the points in a smooth curve, thinning to a tip, with suckers down one side of it (1 or -1). */
const tentacle = (p: Pixels, pts: Spot[], from: number, to: number, side: number, f = 1) => {
  const n = 12, path: Spot[] = [], at = (i: number) => pts[Math.max(0, Math.min(pts.length - 1, i))]
  for (let k = 0; k + 1 < pts.length; k++) for (let i = 0; i < n; i++) {
    const t = i / n, [a, b, c, d] = [at(k - 1), at(k), at(k + 1), at(k + 2)], go = (q: 0 | 1) => 0.5 * (2 * b[q] + (c[q] - a[q]) * t + (2 * a[q] - 5 * b[q] + 4 * c[q] - d[q]) * t * t + (3 * b[q] - a[q] - 3 * c[q] + d[q]) * t ** 3)
    path.push([go(0), go(1)])
  }
  const wide = (i: number) => from + ((to - from) * i) / path.length
  path.forEach(([x, y], i) => p.ellipse(x, y, Math.max(1, wide(i)), Math.max(1, wide(i)), lit(ARM, 0.72 * f)))
  path.forEach(([x, y], i) => p.ellipse(x - 0.4, y - 0.6, Math.max(0.8, wide(i) - 0.7), Math.max(0.8, wide(i) - 0.7), lit(ARM, f)))
  let gone = 9
  path.forEach(([x, y], i) => {
    const [u, v] = path[Math.min(path.length - 1, i + 1)], [a, b] = path[Math.max(0, i - 1)], l = Math.hypot(u - a, v - b) || 1; gone += l / 2
    if (gone >= 3 && i < path.length - 3) { gone = 0; const r = Math.max(0.5, wide(i) - 0.8) * side; p.rect(x - ((v - b) / l) * r, y + ((u - a) / l) * r, 1, 1, lit(SUCKER, f)) }
  })
}

/** Cobbled hide: rows of round scales, each with a light corner and a dark seam, over the three tones of something round. */
const cobbles = (f: RGB, cx: number, cy: number, rx: number, ry: number): Fill => {
  const tone = ball(f, cx, cy, rx, ry) as (x: number, y: number) => RGB
  return (x, y) => { const row = Math.floor(y / 3), u = (((x + (row % 2) * 2) % 4) + 4) % 4, v = ((y % 3) + 3) % 3, c = tone(x, y); return v === 2 && u !== 1 ? lit(c, 0.72) : u === 3 ? lit(c, 0.8) : u === 1 && v === 0 ? lit(c, 1.25) : c }
}

/** Odyssey. */
export const ODYSSEY = {
  /** An officer among the bird folk: a gold helm with a crest of points over a red eye and a hooked beak, plates of gold on neck and breast, brown wings, white skirts, and a staff that ends in a hook as big as himself. */
  lieutenantKirtar: { w: 92, h: 62, body: 33, flies: true, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = 46, s = legs(step), d = sink(step), lift = [3, 11, 4, -5][step % 4]
    const gold = hex('#dcab4e'), deep = hex('#8f6428'), skin = hex('#c89a68'), quill = hex('#8a6547'), pale = hex('#f3e6cc'), cloth = hex('#f4efe6'), fold = hex('#c9c0c4'), beak = hex('#e88a5a'), red = hex('#d8302a'), pole = hex('#6d4a33'), horn = hex('#d9ccb0')
    const talon = (x: number, y: number, dir: number, f: number) => { for (const u of [-2.6, 0.4, 3]) spike(p, [x + u * 0.4, y - 0.5], [x + u + dir, y + 4], 2.4, lit(deep, f * 1.1)); p.ellipse(x, y, 2, 1.6, lit(skin, f)) }
    const plates = (x: number, y: number, w: number, n: number) => { for (let i = 0; i < n; i++) { p.rect(x - w / 2 + (i > n - 2 ? 1 : 0), y + i * 3, w - (i > n - 2 ? 2 : 0), 3, slab(gold, x - w / 2, w)); p.rect(x - w / 2 + 1, y + i * 3 + 2, w - 2, 1, deep) } }
    /** The staff, from its foot at the hook to its top. */
    const hook = (x: number, y: number, k: number) => {
      p.line(x, y - 26, x, y + 12, pole, 2); p.line(x + 1, y - 26, x + 1, y + 12, lit(pole, 0.7)); p.rect(x - 1, y - 27, 4, 2, gold); for (const v of [7, 10]) p.rect(x - 1, y + v, 4, 2, horn)
      for (let i = 0; i <= 26; i++) { const t = i / 26, a = -0.35 + t * 3.7, r = Math.min(3.4, 1.2 + t * 14) * (1 - t) + 0.7, u = x + 1 - k * 7 + k * Math.cos(a) * 8, v = y + 15 + Math.sin(a) * 7.4; p.ellipse(u, v, Math.max(1, r), Math.max(1, r), lit(horn, 1.05 - t * 0.15)) }
      for (let i = 2; i <= 20; i++) { const t = i / 26, a = -0.35 + t * 3.7, r = Math.min(3.4, 1.2 + t * 14) * (1 - t) + 0.7; p.set(x + 1 - k * 7 + k * Math.cos(a) * (8 + r - 1), y + 15 + Math.sin(a) * (7.4 + r - 1), lit(horn, 0.62)) }
    }
    const skirt = (x: number, y: number, w: number, lean: number) => {
      const hem: Spot[] = []; for (let i = 0; i <= 6; i++) hem.push([x + w / 2 + 3 + lean - (i * (w + 6)) / 6, y + 11 + (i % 2 ? 3 : 0) + ((i + step) % 3 ? 0 : 1)])
      p.poly([[x - w / 2, y], [x + w / 2, y], ...hem], (a: number, b: number) => ((a + Math.floor(b / 3)) % 5 === 0 ? fold : cloth)); p.rect(x - w / 2, y, w, 2, deep); p.rect(x - 1, y, 3, 2, gold)
    }
    const y = 24 + d
    if (side) {
      const x = 42
      feathers(p, x - 2, y + 2, -1, 25, lift + 4, lit(quill, 0.7), lit(pale, 0.72))
      // The legs trail behind, as they do when he stoops.
      rope(p, [[x - 2, y + 18], [x + 5 - s, y + 21], [x + 1 - s * 2, y + 27]], 3.4, 1.6, lit(quill, 0.72)); talon(x + 1 - s * 2, y + 28, 2, 0.75)
      skirt(x - 2, y + 11, 11, -4); rope(p, [[x - 4, y + 19], [x + 1 + s, y + 23], [x - 5 + s * 2, y + 28]], 3.6, 1.6, quill); talon(x - 5 + s * 2, y + 29, 2, 1)
      plates(x, y - 1, 12, 4); hook(x + 20, y + 9, -1)
      p.poly([[x - 4, y + 1], [x + 1, y - 8], [x + 9, y - 6], [x + 6, y + 2]], ball(gold, x, y - 3, 7, 6)); p.line(x - 3, y, x + 6, y, deep)
      const h = y - 12
      p.poly([[x + 6, h - 1], [x + 12, h - 1], [x + 17, h + 3], [x + 17, h + 8], [x + 14, h + 5], [x + 7, h + 5]], beak); p.poly([[x + 7, h + 5], [x + 13, h + 6], [x + 11, h + 8], [x + 6, h + 7]], lit(beak, 0.7)); p.rect(x + 12, h + 1, 2, 1, deep)
      orb(p, x + 4, h, 6.6, 6.4, gold); p.poly([[x + 6, h - 3], [x + 12, h - 2], [x + 11, h + 2], [x + 6, h + 3]], lit(skin, 0.8)); p.rect(x + 8, h - 1, 3, 2, red); p.rect(x + 9, h - 1, 1, 1, WHITE); p.poly([[x + 3, h - 5], [x + 14, h - 4], [x + 8, h - 1], [x + 3, h - 2]], lit(gold, 1.2)); p.line(x + 2, h + 3, x + 7, h + 5, deep)
      for (const [u, v, a, b] of [[7, -5, 7, -9], [4, -6, 2, -11], [0, -5, -4, -10], [-2, -3, -8, -6]]) spike(p, [x + u, h + v + 1], [x + a, h + b], 4, u > 2 ? lit(gold, 1.15) : gold)
      rope(p, [[x + 1, y + 3], [x + 7, y + 9], [x + 19, y + 8]], 2.7, 1.8, skin); p.ellipse(x + 1, y + 2, 3.4, 3, ball(gold, x + 1, y + 2, 3, 3)); p.rect(x + 9, y + 6, 4, 5, gold); p.rect(x + 18, y + 7, 5, 3, skin); p.rect(x + 19, y + 9, 3, 1, deep)
      feathers(p, x - 3, y + 2, -1, 30, lift, quill, pale); return
    }
    for (const k of [-1, 1]) feathers(p, cx + k * 5, y + 3, k, 30, lift, k < 0 ? quill : lit(quill, 0.9), k < 0 ? pale : lit(pale, 0.92))
    for (const k of [-1, 1]) { const x = cx + k * 4 + k, v = y + 27 + k * s; rope(p, [[cx + k * 3, y + 18], [x, v]], 3.4, 1.7, lit(quill, k < 0 ? 1 : 0.8)); talon(x, v + 1, k * 0.6, k < 0 ? 1 : 0.85) }
    skirt(cx, y + 11, 12, 0)
    if (back) { for (const k of [-1, 1]) feathers(p, cx + k * 2, y + 4, k, 30, lift, k < 0 ? quill : lit(quill, 0.9), k < 0 ? pale : lit(pale, 0.92)); p.poly([[cx - 5, y + 1], [cx + 5, y + 1], [cx + 3, y + 11], [cx, y + 13], [cx - 3, y + 11]], (a: number, b: number) => ((a * 2 + b) % 5 < 2 ? lit(quill, 0.75) : quill)) }
    else plates(cx, y - 1, 13, 4)
    const e = back ? 1 : -1, hx = cx + e * 17, hy = y + 9 - s
    rope(p, [[cx - e * 7, y + 2], [cx - e * 12, y + 8], [cx - e * 9, y + 13 + s]], 2.6, 1.8, lit(skin, 0.86)); p.ellipse(cx - e * 8.6, y + 14 + s, 2.2, 2, lit(skin, 0.86)); p.rect(cx - e * 12 - 2, y + 8, 4, 3, gold)
    hook(hx - 1, hy, -e); rope(p, [[cx + e * 7, y + 2], [cx + e * 11, y + 9], [hx, hy]], 2.6, 1.8, skin); p.rect(cx + e * 12 - 2, y + 7, 4, 4, gold); p.ellipse(hx, hy + 0.5, 2.6, 2.1, skin)
    for (const k of [-1, 1]) { p.ellipse(cx + k * 7, y + 1, 4, 3, ball(gold, cx + k * 7, y + 1, 4, 3)); spike(p, [cx + k * 9, y], [cx + k * 13, y - 4], 3, gold) }
    p.rect(cx - 5, y - 4, 10, 4, slab(gold, cx - 5, 10)); p.rect(cx - 5, y - 1, 10, 1, deep)
    const h = y - 11
    for (const [u, a, b] of [[-5, -10, -6], [5, 10, -6], [-3.5, -6, -11], [3.5, 6, -11], [0, 0, -13]]) spike(p, [cx + u, h - 2], [cx + a, h + b], 4.4, u > 0 ? lit(gold, 0.9) : lit(gold, 1.12))
    orb(p, cx, h, 7.4, 7.2, gold)
    if (back) { p.rect(cx - 1, h - 6, 2, 12, lit(gold, 1.2)); p.rect(cx + 1, h - 6, 1, 12, deep); p.line(cx - 6, h + 3, cx + 5, h + 3, deep); return }
    p.poly([[cx - 6, h - 1], [cx + 6, h - 1], [cx + 5, h + 5], [cx - 5, h + 5]], lit(skin, 0.78))
    for (const k of [-1, 1]) { p.rect(k < 0 ? cx - 6 : cx + 3, h, 3, 2, red); p.set(k < 0 ? cx - 5 : cx + 4, h, WHITE); p.poly([[cx + k, h + 1], [cx + k * 8, h - 4], [cx + k * 7, h - 1]], lit(gold, 1.2)) }
    p.poly([[cx - 4, h + 6], [cx + 4, h + 6], [cx + 2, h + 9], [cx - 2, h + 9]], lit(beak, 0.6)); p.poly([[cx - 1, h - 1], [cx + 1, h - 1], [cx + 5, h + 5], [cx + 4, h + 7], [cx + 1.5, h + 8], [cx, h + 12], [cx - 1.5, h + 8], [cx - 4, h + 7], [cx - 5, h + 5]], slab(beak, cx - 5, 10)); p.rect(cx - 2, h + 3, 1, 1, deep); p.rect(cx + 1, h + 3, 1, 1, deep)
  } },

  /** The emperor of the squid folk, unimpressed: a great gold helm with two sea-green lenses, a night-blue cloak between gold collars, and arms coming out from under it everywhere, one of them curled up high behind him, one with a scepter. */
  aboshan: { w: 72, h: 62, body: 36, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = side ? 33 : 36, foot = 58, w = (i: number, a = 1) => Math.sin(step * Math.PI / 2 + i * 1.7) * a, d = sink(step)
    const gold = hex('#d8a835'), deep = hex('#7c5418'), glass = hex('#58d0c4'), cloak = hex('#333c68'), dark = hex('#1f2444'), face = hex('#8a5a92')
    const scepter = (x: number, y: number) => { p.line(x, y - 14, x, y + 12, gold, 2); p.line(x + 1, y - 14, x + 1, y + 12, deep); orb(p, x + 1, y - 17, 3.6, 5, gold); if (!back) { p.rect(x - 1, y - 18, 1, 2, INK); p.rect(x + 2, y - 18, 1, 2, INK); p.rect(x, y - 15, 2, 1, INK) } spike(p, [x + 1, y - 21], [x + 1, y - 25], 3, gold); p.rect(x - 1, y - 11, 4, 1, gold) }
    const lens = (x: number, y: number, r: number, rx = r) => { p.ellipse(x, y, rx + 1.4, r + 1.4, deep); p.ellipse(x, y, rx, r, ball(glass, x, y, rx, r)); p.rect(x - rx * 0.5 - 0.5, y - r * 0.5 - 0.5, 2, 1, WHITE); p.set(x - rx * 0.5 - 0.5, y - r * 0.5 + 0.5, WHITE) }
    const drape = (l: number, r: number, top: number, low: number, a: number, b: number) => {
      const hem: Spot[] = []; for (let i = 0; i <= 8; i++) hem.push([b - ((b - a) * i) / 8, low + (i % 2 ? 0 : -3) + w(i, 0.8)])
      p.poly([[l, top], [r, top], ...hem], (x: number, y: number) => { const t = (x - (l + r) / 2) / (1 + (y - top) * 0.045), k = ((Math.round(t) % 6) + 6) % 6; return k === 0 ? dark : k === 1 && t < 6 ? lit(cloak, 1.25) : t > 8 ? lit(cloak, 0.78) : cloak })
    }
    const coil = (x: number, y: number, k: number, f = 1) => { const q = w(0, 1.2); tentacle(p, [[x, y], [x + k * 9, y + 1], [x + k * 16, y - 7], [x + k * (17 + q), y - 18], [x + k * (11 + q), y - 25], [x + k * (4 + q), y - 21], [x + k * (5 + q), y - 14], [x + k * (10 + q), y - 14]], 3.2, 1, k, f); p.rect(x + k * 8 - 1, y - 2, 3, 6, gold); p.rect(x + k * 8 + 1, y - 2, 1, 6, deep) }
    const y = 15 + d
    if (side) {
      coil(cx - 8, 34 + d, -1, 0.72)
      for (const [i, a, b] of [[0, -20, -2], [1, 13, 0], [2, 21, -1]]) tentacle(p, [[cx + a * 0.4, 49], [cx + a * 0.75 + w(i), foot - 2], [cx + a + w(i, 2), foot + b - 1], [cx + a * 1.15 + w(i, 2), foot - 6 + b + w(i + 1, 1)]], 3.2, 1, a > 0 ? 1 : -1, 0.74)
      drape(cx - 8, cx + 8, 29 + d, 54, cx - 18, cx + 12)
      for (const [i, a] of [[3, -13], [4, -2], [5, 9], [6, 17]]) tentacle(p, [[cx + a * 0.6, 51], [cx + a + w(i), foot - 1], [cx + a + 5 + w(i, 2), foot - 1], [cx + a + 7 + w(i, 2), foot - 5 + w(i + 1, 1)]], 2.8, 1, 1)
      p.poly([[cx - 11, 30 + d], [cx - 10, 24 + d], [cx - 4, 28 + d], [cx + 8, 28 + d], [cx + 9, 32 + d], [cx - 7, 33 + d]], slab(gold, cx - 11, 20)); p.line(cx - 8, 32 + d, cx + 8, 31 + d, deep)
      p.poly([[cx + 1, y + 5], [cx + 11, y + 4], [cx + 10, y + 11], [cx + 3, y + 14], [cx - 1, y + 13]], face); p.rect(cx + 7, y + 6, 3, 2, hex('#f4e8a0')); p.rect(cx + 9, y + 6, 1, 2, INK); p.rect(cx + 6, y + 5, 5, 1, lit(face, 0.6)); for (const u of [5, 8]) tentacle(p, [[cx + u, y + 10], [cx + u + 1, y + 13], [cx + u + 3 + w(u, 0.8), y + 15]], 1.5, 1, 1)
      p.poly([[cx - 13, y - 6], [cx - 9, y - 11], [cx - 1, y - 13], [cx + 7, y - 10], [cx + 12, y - 2], [cx + 12, y + 5], [cx + 6, y + 4], [cx + 3, y + 8], [cx + 1, y + 14], [cx - 6, y + 13], [cx - 7, y + 6], [cx - 13, y + 2]], ball(gold, cx - 1, y, 13, 12))
      for (const [a, b, c, e] of [[-10, -5, -4, -9], [-10, -1, -5, -4], [-5, -4, -3, 1], [-3, 1, -8, 3], [-4, 6, 0, 3], [-4, 10, 0, 7], [-1, -11, 2, -8]]) p.line(cx + a, y + b, cx + c, y + e, deep); lens(cx + 6, y - 2, 4, 3.4); p.ellipse(cx - 1, y + 1, 1.6, 1.6, INK)
      tentacle(p, [[cx + 1, 35 + d], [cx + 8, 40 + d], [cx + 16, 38 + d], [cx + 20, 35 + d]], 3, 2, 1); scepter(cx + 20, 36 + d); tentacle(p, [[cx + 18, 38 + d], [cx + 23, 37 + d], [cx + 22, 34 + d], [cx + 18, 34 + d]], 1.7, 1, 1); return
    }
    const e = back ? -1 : 1
    coil(cx + e * 9, 34 + d, e)
    for (const [i, a] of [[0, -21], [1, 21], [2, -12], [3, 12]]) tentacle(p, [[cx + a * 0.4, 49], [cx + a * 0.8 + w(i), foot - 2], [cx + a + w(i, 2), foot - 2], [cx + a * 1.2 + w(i, 2), foot - 7 + w(i + 1, 1.4)]], 3.2, 1, Math.sign(a), i < 2 ? 0.74 : 0.9)
    drape(cx - 11, cx + 11, 29 + d, 54, cx - 19, cx + 19)
    for (const [i, a] of [[4, -6], [5, 5]]) tentacle(p, [[cx + a * 0.6, 52], [cx + a + w(i), foot - 1], [cx + a * 2 + w(i, 2), foot - 1], [cx + a * 2.7 + w(i, 2), foot - 4 + w(i, 1)]], 2.8, 1, Math.sign(a))
    for (const k of [-1, 1]) { p.poly([[cx + k * 4, 31 + d], [cx + k * 8, 28 + d], [cx + k * 14, 22 + d], [cx + k * 15, 30 + d], [cx + k * 9, 35 + d]], slab(gold, k < 0 ? cx - 15 : cx + 4, 12)); p.line(cx + k * 9, 33 + d, cx + k * 14, 29 + d, deep); p.set(cx + k * 11, 28 + d, deep) }
    const x = cx - e * 21, v = 36 + d
    tentacle(p, [[cx - e * 10, 35 + d], [cx - e * 15, 41 + d], [x, v + 2]], 3, 2, -e); scepter(x, v); tentacle(p, [[x + e * 3, v + 2], [x - e * 2, v + 2], [x - e, v - 2], [x + e * 4, v - 1]], 1.7, 1, 1)
    if (back) {
      orb(p, cx, y, 11.5, 12, gold); p.poly([[cx - 9, y + 5], [cx + 9, y + 5], [cx + 6, y + 14], [cx - 6, y + 14]], slab(gold, cx - 9, 18))
      for (const k of [-1, 1]) for (const [a, b, c, f] of [[1, -9, 6, -6], [6, -6, 7, -1], [7, -1, 3, 1], [3, 1, 3, -3], [2, 5, 7, 4], [2, 9, 5, 8]]) p.line(cx + k * a, y + b, cx + k * c, y + f, deep); return
    }
    for (const [a, b] of [[-5, 33], [-3, 35], [0, 36], [3, 35], [5, 33]]) { p.rect(cx + a, b + d - 1, 1, 3, gold); p.set(cx + a + 1, b + d, lit(gold, 1.3)) }
    p.poly([[cx - 7, y + 5], [cx + 7, y + 5], [cx + 5, y + 14], [cx - 5, y + 14]], face); p.rect(cx - 5, y + 5, 10, 2, lit(face, 0.62))
    for (const k of [-1, 1]) { const a = k < 0 ? cx - 5 : cx + 2; p.rect(a, y + 8, 3, 2, hex('#f4e8a0')); p.rect(a + 1, y + 8, 1, 2, INK); p.rect(a, y + 7, 3, 1, lit(face, 0.6)); tentacle(p, [[cx + k * 2, y + 12], [cx + k * 3, y + 15], [cx + k * (5 + w(k, 0.8)), y + 17]], 1.6, 1, k) } p.rect(cx - 1, y + 11, 2, 2, INK)
    p.poly([[cx - 8, y - 9], [cx - 3, y - 13], [cx + 3, y - 13], [cx + 8, y - 9], [cx + 12, y - 1], [cx + 11, y + 6], [cx + 7, y + 13], [cx + 6, y + 7], [cx, y + 5], [cx - 6, y + 7], [cx - 7, y + 13], [cx - 11, y + 6], [cx - 12, y - 1]], ball(gold, cx, y, 12, 12))
    for (const k of [-1, 1]) { for (const [a, b, c, f] of [[2, -11, 5, -8], [9, -4, 10, 1], [10, 1, 8, 5]]) p.line(cx + k * a, y + b, cx + k * c, y + f, deep); lens(cx + k * 5, y - 1, 4) } p.rect(cx - 1, y - 11, 2, 7, lit(gold, 1.25)); p.rect(cx - 1, y + 2, 2, 4, lit(gold, 0.8))
  } },

  /** A round head all grin, held aslant, on not much of a body: cobbled hide of bottle green, rows of long amber teeth, slit eyes under a scowl, and claws it doesn't know where to put. */
  psychatog: { w: 72, h: 56, body: 33, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = 36, foot = 53, s = legs(step), d = sink(step), gape = [0, 2.4, 0.4, 3][step % 4]
    const hide = hex('#456c5a'), tooth = hex('#f3cf7c'), old = hex('#cf9a48'), gum = hex('#8a2348'), maw = hex('#22101e'), eye = hex('#ff9a2e'), claw = hex('#ffd596'), dim = lit(hide, 0.68)
    const claws = (x: number, y: number, dirs: Spot[], f = 1) => { p.ellipse(x, y, 3.2, 2.8, cobbles(lit(hide, f), x, y, 3, 3)); for (const [u, v] of dirs) { const n = Math.hypot(u, v); p.ellipse(x + (u / n) * 3.4, y + (v / n) * 3.4, 1.9, 1.9, lit(hide, f * 1.12)); spike(p, [x + (u / n) * 4.2, y + (v / n) * 4.2], [x + u, y + v], 3, lit(claw, f)) } }
    const limb = (pts: Spot[], from: number, to: number, f = 1) => { const [x, y] = pts[1]; rope(p, pts, from, to, cobbles(lit(hide, f), x, y, 8, 8)) }
    const y = 21 + d
    if (side) {
      const x = 37
      limb([[x - 8, 41 + d], [x - 17, 46], [x - 24, 43 - s], [x - 27, 38 - s]], 4.4, 1, 0.9)
      limb([[x + 2, 44], [x + 3 - s * 4, foot - 3]], 4.4, 3, 0.7); claws(x + 4 - s * 4, foot - 2, [[6, 2], [3, 3]], 0.75)
      limb([[x + 3, 38 + d], [x + 13, 35 + d], [x + 22, 36 + d + s]], 3.4, 2.4, 0.7); claws(x + 23, 35 + d + s, [[3, -9], [9, -5], [9, 1]], 0.78)
      p.ellipse(x - 3, 41 + d, 10, 9, cobbles(hide, x - 3, 41, 10, 9)); limb([[x - 4, 44], [x - 4 + s * 4, foot - 3]], 5, 3.4); claws(x - 2 + s * 4, foot - 2, [[8, 1], [5, 3]])
      // In profile the grin runs back nearly to the nape.
      p.ellipse(x, y, 17, 17, cobbles(hide, x, y, 17, 17))
      const lip = (u: number, k: number) => y + 7 - ((15 - u) / 28) ** 2 * 9 + k * (2 + gape * 0.6 + 2.6 * Math.min(1, (u + 11) / 9))
      for (let u = -11; u <= 17; u++) { const a = Math.round(lip(u, -1)), b = Math.round(lip(u, 1)); for (let v = a - 1; v <= b + 1; v++) if (p.solid(x + u, v)) p.set(x + u, v, v < a + 1 || v > b - 1 ? gum : maw) }
      for (let u = -8, i = 0; u <= 13; u += 3.4, i++) { const n = 3 + Math.min(4, (u + 9) / 3); spike(p, [x + u, lip(u, -1)], [x + u + 1, lip(u, -1) + n], 3.4, tooth); spike(p, [x + u + 1.7, lip(u + 1.7, 1) + 1], [x + u + 2.2, lip(u + 1.7, 1) - n + 1], 3.2, old) }
      p.poly([[x + 11, y - 12], [x + 16, y - 7], [x + 19, y - 1], [x + 18, y + 2], [x + 9, y]], cobbles(hide, x + 8, y - 4, 13, 9)); p.rect(x + 16, y - 3, 2, 2, INK)
      p.poly([[x + 3, y - 6], [x + 11, y - 3], [x + 10, y - 1], [x + 5, y - 1]], eye); p.rect(x + 8, y - 4, 1, 4, INK); p.set(x + 6, y - 4, WHITE); p.poly([[x, y - 9], [x + 5, y - 10], [x + 13, y - 5], [x + 12, y - 3], [x + 2, y - 6]], lit(hide, 0.6)); p.line(x + 1, y - 9, x + 11, y - 6, lit(hide, 1.3))
      limb([[x - 6, 37 + d], [x + 3, 44 + d], [x + 11, 45 + d - s * 2]], 3.8, 2.6); claws(x + 12, 45 + d - s * 2, [[7, -6], [10, -1], [7, 4]]); return
    }
    const e = back ? -1 : 1
    if (!back) limb([[cx + 6, 45], [cx + 15, 48], [cx + 21, 46 - s], [cx + 23, 42 - s * 2]], 4, 1, 0.75)
    for (const k of [-1, 1]) { const up = k * s > 0 ? 2 : 0; limb([[cx + k * 5, 43 + d], [cx + k * 8, foot - 3 - up]], 5, 3.6, k < 0 ? 1 : 0.84); claws(cx + k * 8, foot - 2 - up, back ? [[-3, 2], [3, 2]] : [[-4, 3], [0, 4], [4, 3]], k < 0 ? 1 : 0.86) }
    p.ellipse(cx, 41 + d, 11, 9, cobbles(hide, cx, 41, 11, 9))
    // One hand up, as if holding back a wall, and one out low.
    limb([[cx - e * 9, 38 + d], [cx - e * 20, 34 + d], [cx - e * 25, 21 + s]], 3.8, 2.8, back ? 0.86 : 1); claws(cx - e * 26, 18 + s, [[-8 * e, -2], [-5 * e, -10], [3 * e, -10], [7 * e, 2]], back ? 0.86 : 1)
    limb([[cx + e * 9, 38 + d], [cx + e * 18, 34 + d], [cx + e * 25, 38 - s]], 3.8, 2.8, back ? 1 : 0.86); claws(cx + e * 26, 39 - s, [[-5 * e, 7], [2 * e, 10], [8 * e, 4], [6 * e, -5]], back ? 1 : 0.9)
    p.ellipse(cx, y, 17.5, 17, cobbles(hide, cx, y, 17, 17))
    if (back) { for (let i = 0; i < 5; i++) p.ellipse(cx, y - 13 + i * 6, 2.6, 2.4, ball(lit(hide, 1.2), cx, y - 13 + i * 6, 2.4, 2.4)); limb([[cx, 42 + d], [cx + 5, 48], [cx + 14, 50 - s], [cx + 19, 45 - s * 2]], 4.4, 1); return }
    const tilt = 0.36 + s * 0.05, co = Math.cos(tilt), si = Math.sin(tilt), at = (u: number, v: number): Spot => [cx + u * co - v * si, y + u * si + v * co]
    const mid = (u: number) => 7.5 - (u / 16) ** 2 * 8, half = (u: number) => (3.4 + gape * 0.5) * Math.sqrt(Math.max(0, 1 - (u / 17) ** 2)) + 1
    for (let b = y - 17; b <= y + 17; b++) for (let a = cx - 18; a <= cx + 18; a++) {
      if ((a + 0.5 - cx) ** 2 + (b + 0.5 - y) ** 2 > 16.6 ** 2) continue
      const X = a + 0.5 - cx, Y = b + 0.5 - y, u = X * co + Y * si, v = Y * co - X * si, t = Math.abs(v - mid(u)) - half(u); if (t < 0) p.set(a, b, maw); else if (t < 1.4) p.set(a, b, gum)
    }
    for (let u = -13.6, i = 0; u <= 13.8; u += 3.4, i++) { const n = half(u) * 1.35 + 1.2; spike(p, at(u, mid(u) - half(u) - 0.8), at(u * 0.98, mid(u) - half(u) + n), 3.6, i % 3 === 1 ? lit(tooth, 1.2) : tooth); if (i < 8) { const q = u + 1.7; spike(p, at(q, mid(q) + half(q) + 0.8), at(q, mid(q) + half(q) - half(q) * 1.2 - 1), 3.4, old) } }
    for (const k of [-1, 1]) {
      p.poly([at(k * 2.5, -1.5), at(k * 9, -6), at(k * 11, -3), at(k * 7, -0.4)], eye); const [a, b] = at(k * 7, -2.8); p.rect(a, b - 1, 1, 3, INK); p.set(a - 1, b - 1, hex('#ffe9a0'))
      p.poly([at(k * 1.5, -5), at(k * 3, -7), at(k * 12, -9.5), at(k * 12.5, -6), at(k * 2.5, -2)], dim); p.line(...at(k * 3, -7), ...at(k * 11, -9.5), lit(hide, 1.35)); const [m, n] = at(k * 1.8, 0.6); p.rect(m, n, 1, 1, INK)
    }
  } },

  /** The champion of the pits, bald and scowling: one shoulder and one arm under heaps of red plate, a skirt of yellow scales, a hide cloak edged with fur, and a notched sword taller than he is. */
  kamahl: { w: 66, h: 64, body: 37, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = 33, s = legs(step), d = sink(step), y = 31 + d
    const skin = hex('#c08058'), red = hex('#c23a2a'), wine = hex('#7c1f22'), grey = hex('#a9a4a4'), iron = hex('#6e6a72'), hide = hex('#7d5636'), dark = hex('#503420'), fur = hex('#cfc6ba'), scale = hex('#e6bf45'), boot = hex('#3a3038'), blade = hex('#b9b6c0')
    const rivets = (at: Spot[]) => { for (const [a, b] of at) p.rect(a, b, 1, 1, lit(grey, 1.4)) }
    /** The sword from the hand up: a boss with horns to it, and a blade with bites out of its edge. */
    const sword = (x: number, h: number, k: number) => {
      p.rect(x - 1, h - 1, 3, 9, scale); for (let i = 0; i < 4; i++) p.rect(x - 1, h + i * 2, 3, 1, hex('#9a6f20')); p.ellipse(x + 0.5, h + 9.5, 2.6, 2.4, ball(grey, x, h + 9, 2, 2)); p.set(x, h + 9, wine)
      const top = h - 38, w = 4; p.poly([[x - w, h - 8], [x - w, top + 6], [x + 0.5 + k * 3, top], [x + 1 + w, top + 9], [x + 1 + w, h - 8]], (a: number) => (k * (a - x) > 2 ? lit(blade, 1.35) : k * (a - x) < -2 ? iron : blade))
      p.line(x, top + 9, x, h - 10, iron); for (const [v, n] of [[13, 2], [21, 1], [26, 2]]) for (let i = 0; i < n; i++) for (let j = 0; j <= n - i; j++) p.set(x + 0.5 + k * (w + 0.4 - i), top + v + j + i, INK, 0)
      p.line(x - 2, top + 15, x + 1, top + 19, iron)
      for (const q of [-1, 1]) spike(p, [x + 0.5 + q * 2, h - 6], [x + 0.5 + q * 8, h - 11], 4, grey); p.ellipse(x + 0.5, h - 6, 4, 4, ball(grey, x, h - 6, 4, 4)); p.ellipse(x + 0.5, h - 6, 1.6, 1.6, iron)
    }
    /** The great shoulder: red plates over grey ones, with a rim that stands up behind the head. */
    const shoulder = (x: number, h: number, k: number) => {
      p.poly([[x - k * 6, h - 3], [x - k * 4, h - 9], [x + k * 2, h - 8], [x + k * 5, h - 11], [x + k * 9, h - 9], [x + k * 9, h - 2], [x + k * 11, h + 4], [x + k * 5, h + 8], [x - k * 5, h + 5]], (a: number, b: number) => (b < h - 7 ? lit(red, 1.25) : k * (a - x) > 6 ? lit(red, 0.76) : red))
      p.line(x - k * 4, h - 6, x + k * 8, h - 6, wine); p.poly([[x - k * 4, h - 3], [x + k * 7, h - 4], [x + k * 8, h], [x - k * 4, h + 1]], grey); p.rect(x + k * 1, h - 4, 1, 5, iron); p.rect(x + k * 5, h - 4, 1, 4, iron); p.line(x - k * 4, h + 2, x + k * 9, h + 2, wine); rivets([[x - k * 2, h - 2], [x + k * 3, h - 2], [x + k * 7, h - 2], [x + k * 7, h + 4], [x + k * 3, h + 5], [x - k * 1, h + 4], [x + k * 7, h - 8], [x - k * 2, h - 7]])
    }
    const cuffs = (x: number, h: number, f: RGB, k: number) => { p.rect(x - 3, h, 6, 7, slab(f, x - 3, 6)); p.rect(x - 3, h + 2, 6, 1, f === red ? wine : iron); p.rect(x - 3, h + 5, 6, 1, f === red ? wine : iron); rivets([[x - k, h + 1], [x + k, h + 4]]) }
    const leg = (x: number, up: number, f: number, toe: number) => {
      p.rect(x - 3, 45, 7, 12 - up, lit(dark, f)); p.rect(x - 3, 50 - up, 7, 4, lit(red, f)); p.rect(x - 2, 51 - up, 4, 2, lit(grey, f)); p.rect(x - 4, 55 - up, 8, 2, lit(fur, f)); for (let i = 0; i < 4; i++) p.set(x - 4 + i * 2, 57 - up, lit(fur, f))
      p.rect(x - 3, 57 - up, 7 + toe, 4, (a: number, b: number) => (b >= 60 - up ? INK : a < x ? lit(boot, 1.3 * f) : lit(boot, f))) }
    /** Hide with a ragged fur edge below. */
    const cloak = (l: number, r: number, top: number, a: number, b: number, low: number) => {
      p.poly([[l, top], [r, top], [b, low], [a, low]], (x: number, v: number) => { const t = (x - (l + r) / 2) / (1 + (v - top) * 0.03); return ((Math.round(t) % 5) + 5) % 5 === 0 ? dark : t < -5 ? lit(hide, 1.15) : hide })
      for (let i = 0; i <= 8; i++) { const x = a + ((b - a) * i) / 8; spike(p, [x, low - 2], [x + (i % 2 ? 1 : -1), low + 2.4], 4.6, i % 2 ? fur : lit(fur, 0.82)) }
    }
    const scales = (l: number, r: number, top: number, n: number) => { for (let i = 0; i < n; i++) for (let a = l - Math.floor(i / 2); a < r; a += 3) { p.rect(a + (i % 2), top + i * 2, 3, 2, i % 2 ? lit(scale, 0.86) : scale); p.rect(a + (i % 2) + 2, top + i * 2, 1, 2, hex('#8f6a1e')) } }
    const h = y - 13
    const head = (x: number) => { p.rect(x - 4, h + 9, 8, 6, lit(skin, 0.72)); p.rect(x - 4, h, 9, 12, skin); p.rect(x - 5, h + 2, 11, 8, skin); p.rect(x - 3, h - 1, 7, 1, lit(skin, 1.2)); p.rect(x - 3, h, 3, 2, lit(skin, 1.4)); p.rect(x + 4, h + 2, 2, 8, lit(skin, 0.8)) }
    if (side) {
      const x = 27
      shoulder(x + 1, y + 5, 1); leg(x + 1 - s * 4, s > 0 ? 1 : 0, 0.7, 2); cloak(x - 7, x + 3, y + 12, x - 17 - s, x + 1, 56); leg(x + 1 + s * 4, s < 0 ? 1 : 0, 1, 2)
      p.rect(x - 6, y, 13, 14, slab(red, x - 6, 13)); p.rect(x - 6, y + 8, 13, 5, slab(iron, x - 6, 13)); p.rect(x - 6, y + 10, 13, 1, grey); p.rect(x - 1, y + 2, 6, 4, grey); rivets([[x, y + 3], [x + 3, y + 4], [x - 4, y + 9], [x, y + 11], [x + 4, y + 9]]); scales(x - 4, x + 6, y + 13, 5); p.rect(x - 6, y + 12, 13, 2, dark); p.rect(x + 2, y + 12, 3, 2, scale)
      head(x + 1); p.rect(x + 6, h + 5, 2, 3, skin); p.rect(x + 7, h + 7, 1, 1, lit(skin, 0.7)); p.rect(x + 4, h + 4, 2, 2, WHITE); p.rect(x + 5, h + 4, 1, 2, INK); p.rect(x + 2, h + 2, 5, 2, hex('#6a3a28')); p.rect(x + 3, h + 9, 4, 1, hex('#5c2a22')); p.rect(x - 1, h + 10, 6, 2, hex('#94664e')); p.rect(x - 2, h + 4, 2, 4, lit(skin, 0.74)); p.set(x - 2, h + 5, dark)
      sword(x + 18, y + 11 - s, 1); rope(p, [[x - 1, y + 4], [x + 3, y + 11], [x + 10, y + 11 - s]], 3.6, 2.8, skin); p.ellipse(x - 1, y + 3, 4, 4, ball(skin, x - 1, y + 3, 4, 4)); p.rect(x + 8, y + 8 - s, 7, 6, (a: number) => ((a - x) % 3 === 0 ? iron : grey)); rivets([[x + 9, y + 9 - s], [x + 12, y + 11 - s]]); p.rect(x + 15, y + 9 - s, 6, 5, skin); for (const v of [1, 3]) p.rect(x + 18, y + 9 + v - s, 3, 1, lit(skin, 0.66)); return
    }
    const e = back ? 1 : -1
    if (!back) cloak(cx - 5, cx + 8, y + 12, cx - 8, cx + 17 + s, 57)
    leg(cx - 5, s > 0 ? 2 : 0, 1, 0); leg(cx + 5, s < 0 ? 2 : 0, 0.8, 0)
    p.rect(cx - 8, y, 16, 14, slab(red, cx - 8, 16))
    if (back) { p.poly([[cx - 8, y], [cx + 8, y], [cx + 8, y + 10], [cx - 8, y + 10]], slab(iron, cx - 8, 16)); p.line(cx - 7, y + 1, cx + 6, y + 9, dark, 2); rivets([[cx - 5, y + 6], [cx + 4, y + 3], [cx, y + 8]]); cloak(cx - 9, cx + 9, y + 9, cx - 16 + s, cx + 11 + s, 57); p.rect(cx - 9, y + 8, 18, 2, dark) }
    else {
      p.rect(cx - 6, y + 1, 5, 5, grey); p.rect(cx + 1, y + 1, 5, 5, lit(grey, 0.85)); p.rect(cx - 1, y, 2, 8, wine); p.rect(cx - 8, y + 7, 16, 6, slab(iron, cx - 8, 16)); for (const v of [8, 11]) p.rect(cx - 7, y + v, 14, 1, grey); rivets([[cx - 5, y + 2], [cx + 3, y + 2], [cx - 4, y + 10], [cx, y + 10], [cx + 4, y + 10]])
      scales(cx - 9, cx - 1, y + 14, 5); p.poly([[cx - 1, y + 14], [cx + 5, y + 14], [cx + 4, y + 23], [cx, y + 23]], hide); for (let i = 0; i < 3; i++) spike(p, [cx + i * 2, y + 22], [cx + i * 2, y + 26], 3, fur); p.rect(cx - 8, y + 13, 16, 2, dark); p.rect(cx - 2, y + 12, 4, 4, scale); p.rect(cx - 1, y + 13, 2, 2, wine)
    }
    head(cx - 0.5)
    // The plated arm, then the sword and the bare one.
    rope(p, [[cx - e * 11, y + 6], [cx - e * 13, y + 12 + s]], 3.6, 3, iron); cuffs(cx - e * 13, y + 9 + s, red, 1); p.ellipse(cx - e * 13, y + 18 + s, 3, 2.7, iron); shoulder(cx - e * 11, y + 1, -e)
    const hx = cx + e * 16, hy = y + 12 - s
    sword(hx, hy, e); p.ellipse(cx + e * 9, y + 3, 4, 4, ball(skin, cx + e * 9, y + 3, 4, 4)); rope(p, [[cx + e * 9, y + 4], [cx + e * 12, y + 11], [hx, hy + 1]], 3.4, 2.8, skin); p.rect(cx + e * 11 - 3, y + 8, 6, 5, slab(grey, cx + e * 11 - 3, 6)); p.rect(cx + e * 11 - 3, y + 10, 6, 1, iron); p.rect(hx - 2, hy - 1, 5, 5, skin); for (const v of [0, 2]) p.rect(hx - 1, hy + v, 4, 1, lit(skin, 0.66))
    if (back) { p.rect(cx - 4, h + 8, 8, 1, lit(skin, 0.8)); p.rect(cx - 3, h + 10, 6, 1, lit(skin, 0.7)); for (const k of [-6, 5]) p.rect(cx + k, h + 4, 1, 3, lit(skin, 0.8)); return }
    for (const k of [-1, 1]) { const a = k < 0 ? cx - 4 : cx + 1; p.rect(a, h + 4, 3, 2, WHITE); p.rect(a + 1, h + 4, 1, 2, INK); p.line(cx + k * 1 - 0.5, h + 4, cx + k * 5 - 0.5, h + 2, hex('#6a3a28'), 1); p.line(cx + k * 1 - 0.5, h + 3, cx + k * 5 - 0.5, h + 1, hex('#6a3a28'), 1) }
    p.rect(cx - 1, h + 5, 2, 3, lit(skin, 0.78)); p.rect(cx - 4, h + 9, 8, 3, hex('#94664e')); p.rect(cx - 3, h + 9, 6, 1, hex('#5c2a22')); p.set(cx - 4, h + 10, hex('#5c2a22')); p.set(cx + 3, h + 10, hex('#5c2a22')); p.line(cx + 2, h, cx + 4, h + 1, lit(skin, 0.7))
  } },

  /** A lean chestnut cur going flat out: a black streak from brow to tail, white stockings with dark feet, ears laid back, and every tooth it has on show; but the tail wags. */
  wildMongrel: { w: 74, h: 46, body: 29, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', foot = 43, s = legs(step), d = sink(step)
    const coat = hex('#a8562c'), dim = hex('#74381f'), ridge = hex('#33201e'), pale = hex('#ebe4e2'), ash = hex('#b9afb8'), eye = hex('#ffd23e'), gum = hex('#7a2740'), pink = hex('#d98a86')
    /** Short strokes in the coat, light and dark, scattered evenly. */
    const fur: Fill = (x: number, y: number) => { const row = Math.floor(y / 2), a = x + (y % 2) + row * 5, k = ((Math.floor(a / 7) * 3 + row * 5) % 4 + 4) % 4; return ((a % 7) + 7) % 7 < 2 && k < 2 ? (k ? lit(coat, 1.22) : lit(coat, 0.8)) : coat }
    if (side) {
      const y = 21 - (step === 1 ? 1 : 0)
      // It bounds: stretched out in one stride, gathered up in the next.
      const hind = (o: number, f: number) => { const k = s * 7 + (s ? 0 : o * 1.2), a = 17 + o; const up = s > 0 ? 3 : 0; rope(p, [[a, y + 3], [a + 4 - k * 0.4, y + 9]], 5.6, 3.4, lit(coat, f)); rope(p, [[a + 4 - k * 0.4, y + 10], [a - 3 - k * 0.8, y + 14], [a - 1 - k * 1.3, foot - 2 - up]], 2.7, 1.5, lit(coat, f)); p.rect(a - 3 - k * 1.3, foot - 2 - (s > 0 ? 3 : 0), 6, 3, lit(ridge, f + 0.1)) }
      const fore = (o: number, f: number) => { const k = s * 8 + (s ? o * 0.6 : -o * 1.2), a = 41 + o * 0.6, u = s > 0 ? 2 : 0; rope(p, [[a, y + 6], [a + k * 0.5, y + 13], [a + k, foot - 5 - u]], 3.6, 2, lit(pale, f)); rope(p, [[a + k * 0.9, foot - 6 - u], [a + k + 0.5, foot - 2 - u]], 2.2, 1.8, lit(ridge, f + 0.2)); p.rect(a + k - 1, foot - 2 - u, 6, 3, lit(ridge, f + 0.2)) }
      hind(4, 0.62); fore(5, 0.72)
      rope(p, [[14, y], [7, y + 1 - d], [3.5, y - 6 - s], [6, y - 13 - s * 2]], 2.6, 1, ridge)
      p.poly([[10, y + 1], [14, y - 6], [26, y - 8], [40, y - 9], [49, y - 5], [48, y + 6], [42, y + 11], [33, y + 9], [25, y + 4], [18, y + 7], [11, y + 6]], fur); p.poly([[25, y + 3], [33, y + 8], [42, y + 10], [36, y + 5]], ash)
      hind(-1, 1); fore(-1, 1); p.poly([[36, y + 1], [46, y + 1], [44, y + 7], [38, y + 7]], fur); for (const a of [37, 40, 43]) spike(p, [a, y + 6], [a - 1, y + 9], 3, coat)
      const x = 53, h = y - 3 + d
      p.poly([[40, y - 9], [50, h - 7], [55, h - 1], [50, h + 8], [43, y + 7]], fur)
      p.poly([[x - 3, h + 2], [x + 8, h + 4], [x + 13, h + 6 + d], [x + 10, h + 8 + d], [x, h + 8]], pale); p.poly([[x + 2, h + 2], [x + 15, h + 3], [x + 13, h + 6 + d], [x + 3, h + 5]], gum)
      p.poly([[x - 6, h - 4], [x - 1, h - 7], [x + 5, h - 5], [x + 15, h], [x + 16, h + 3], [x + 5, h + 3], [x - 1, h + 5], [x - 6, h + 5]], fur); p.poly([[x + 4, h], [x + 14, h + 2], [x + 14, h + 3], [x + 3, h + 3]], pale)
      for (const u of [5, 8, 11, 14]) spike(p, [x + u, h + 3], [x + u, h + 6], 2, WHITE); for (const u of [6.5, 9.5]) spike(p, [x + u, h + 7 + d], [x + u, h + 4 + d], 2, WHITE)
      p.rect(x + 14, h - 1, 4, 3, INK); p.rect(x + 14, h - 1, 1, 1, ash); p.rect(x + 2, h - 3, 4, 3, eye); p.rect(x + 4, h - 3, 1, 2, INK); p.line(x + 1, h - 5, x + 7, h - 3, ridge); p.rect(x + 5, h - 2, 2, 1, ridge)
      // The streak, tufted, and the ears.
      for (let a = 12; a < 52; a++) { const t = (a - 12) / 40, v = y - 5 - Math.sin(t * 2.2) * 4 + (a > 46 ? (a - 46) * 0.2 : 0); p.rect(a, v - ((a + step) % 4 === 0 ? 1 : 0), 1, 3, ridge) } p.line(x - 2, h - 7, x + 4, h - 5, ridge, 2)
      spike(p, [x - 2, h - 3], [x - 13, h - 7 - s], 5, coat); spike(p, [x - 3, h - 3], [x - 11, h - 6 - s], 2.4, pink); spike(p, [x + 1, h - 5], [x - 6, h - 11 - s], 4, dim); return
    }
    const cx = 37, y = 27 + d, wag = [4, -5, -4, 5][step % 4]
    if (!back) {
      rope(p, [[cx, y - 4], [cx + wag, y - 14], [cx + wag * 2.6, y - 21]], 2.4, 1, ridge)
      for (const k of [-1, 1]) { const up = k * s < 0 ? 3 : 0; rope(p, [[cx + k * 7, y + 2], [cx + k * 9, y + 9], [cx + k * 8, foot - 3 - up]], 3.6, 1.8, dim); p.rect(cx + k * 8 - 2, foot - 2 - up, 5, 3, ridge) }
      p.ellipse(cx, y, 9.4, 9, fur); p.poly([[cx - 5, y + 1], [cx + 5, y + 1], [cx + 3, y + 9], [cx, y + 11], [cx - 3, y + 9]], pale); for (const u of [-3, 0, 3]) spike(p, [cx + u, y + 8], [cx + u, y + 13], 3, u ? ash : pale)
      for (const k of [-1, 1]) { const up = k * s > 0 ? 3 : 0, f = k < 0 ? 1 : 0.86; rope(p, [[cx + k * 5, y + 4], [cx + k * 5, foot - 6 - up]], 3, 2, lit(pale, f)); rope(p, [[cx + k * 5, foot - 7 - up], [cx + k * 5, foot - 3 - up]], 2.3, 2, ridge); p.rect(cx + k * 5 - 3, foot - 2 - up, 6, 3, ridge); for (const u of [-2, 0, 2]) p.set(cx + k * 5 + u, foot - up, ash) }
      const h = 14 + d
      spike(p, [cx - 4, h - 4], [cx - 16, h - 6 - s], 7, coat); spike(p, [cx - 6, h - 4], [cx - 14, h - 5.5 - s], 3, pink); spike(p, [cx + 4, h - 4], [cx + 16, h - 6 + s], 7, dim); spike(p, [cx + 6, h - 4], [cx + 14, h - 5.5 + s], 3, pink)
      p.ellipse(cx, h, 8.6, 7.6, fur); p.poly([[cx - 8, h + 1], [cx + 8, h + 1], [cx + 6, h + 9], [cx, h + 14 + d], [cx - 6, h + 9]], pale); p.poly([[cx - 6, h + 5], [cx + 6, h + 5], [cx + 5, h + 12 + d], [cx + 3, h + 14 + d], [cx - 3, h + 14 + d], [cx - 5, h + 12 + d]], pale); p.poly([[cx - 6, h + 6], [cx + 6, h + 6], [cx + 4, h + 11 + d], [cx - 4, h + 11 + d]], gum); p.rect(cx - 2, h + 9 + d, 4, 2, pink)
      for (const k of [-1, 1]) { for (const [u, l] of [[4.6, 3], [2.8, 5], [1, 2]]) spike(p, [cx + k * u, h + 6], [cx + k * u, h + 6 + l], 2.2, WHITE); spike(p, [cx + k * 3, h + 12 + d], [cx + k * 3, h + 8 + d], 2, WHITE) }
      p.poly([[cx - 4, h - 2], [cx + 4, h - 2], [cx + 5, h + 6], [cx - 5, h + 6]], coat); p.rect(cx - 5, h + 5, 10, 1, pale); p.rect(cx - 2, h + 2, 5, 3, INK); p.set(cx - 1, h + 2, ash); p.poly([[cx - 2, h - 8], [cx + 3, h - 8], [cx + 1, h + 1], [cx, h + 1]], ridge)
      for (const k of [-1, 1]) { const a = k < 0 ? cx - 7 : cx + 4; p.rect(a, h - 2, 4, 3, eye); p.rect(k < 0 ? a + 2 : a + 1, h - 2, 1, 3, INK); p.line(cx + k * 2.5, h - 1, cx + k * 8, h - 5, ridge, 1); p.line(cx + k * 2.5, h - 2, cx + k * 8, h - 6, ridge, 1) } return
    }
    const h = 13 + d
    for (const k of [-1, 1]) { const up = k * s < 0 ? 3 : 0; rope(p, [[cx + k * 5, y + 4], [cx + k * 6, foot - 3 - up]], 3, 2, lit(pale, 0.7)) }
    spike(p, [cx - 4, h - 1], [cx - 15, h - 4 - s], 7, coat); spike(p, [cx + 4, h - 1], [cx + 15, h - 4 + s], 7, dim); p.ellipse(cx, h + 1, 8, 7, fur); p.poly([[cx - 7, h + 2], [cx + 7, h + 2], [cx + 9, y], [cx - 9, y]], fur)
    for (const k of [-1, 1]) { const up = k * s > 0 ? 3 : 0, f = k < 0 ? 1 : 0.84; rope(p, [[cx + k * 6, y + 3], [cx + k * 8, y + 8], [cx + k * 7, foot - 3 - up]], 4.6, 1.8, lit(coat, f)); p.rect(cx + k * 7 - 3, foot - 2 - up, 6, 3, ridge) }
    p.ellipse(cx, y, 9.6, 9, fur); p.poly([[cx - 2, h - 5], [cx + 2, h - 5], [cx + 1, y - 5], [cx - 1, y - 5]], ridge); p.rect(cx - 1, y + 4, 2, 5, dim)
    const tail: Spot[] = [[cx, y - 1], [cx + wag * 1.4, y - 5], [cx + wag * 2.8, y - 11], [cx + wag * 2.6, y - 18]]; rope(p, tail, 3.4, 1.8, lit(ridge, 0.7)); rope(p, tail, 2.4, 1, lit(ridge, 1.16))
  } },
} satisfies Record<string, Beast>
