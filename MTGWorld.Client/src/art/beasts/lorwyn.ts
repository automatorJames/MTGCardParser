import { type Fill, hex, lit, mix, Pixels, type RGB } from '../pixels.ts'
import { type Beast, EMBER, FLAME, GOLD, INK, legs, sink, WHITE } from './tools.ts'

type Pt = [number, number]

/** A limb through several joints, round at each, from one thickness to another. */
const limb = (p: Pixels, at: Pt[], wide: number, f: Fill, end = wide) => at.forEach((a, i) => {
  const w = (k: number) => wide + ((end - wide) * k) / Math.max(1, at.length - 1), b = at[i - 1]
  p.ellipse(a[0], a[1], w(i) / 2, w(i) / 2, f)
  if (b) { const n = Math.hypot(a[0] - b[0], a[1] - b[1]) || 1, u = -(a[1] - b[1]) / n / 2, v = (a[0] - b[0]) / n / 2; p.poly([[b[0] + u * w(i - 1), b[1] + v * w(i - 1)], [a[0] + u * w(i), a[1] + v * w(i)], [a[0] - u * w(i), a[1] - v * w(i)], [b[0] - u * w(i - 1), b[1] - v * w(i - 1)]], f) }
})
/** Something in front of what is painted already, with a dark edge where the two meet to tell them apart. */
const before = (p: Pixels, draw: (q: Pixels) => void) => {
  const q = new Pixels(p.w, p.h), own = new Pixels(p.w, p.h)
  draw(q); own.data.set(q.data); q.outline()
  for (let y = 0; y < q.h; y++) for (let x = 0; x < q.w; x++) if (own.solid(x, y) || (q.solid(x, y) && p.solid(x, y))) { const k = (y * q.w + x) * 4; p.set(x, y, [q.data[k], q.data[k + 1], q.data[k + 2]]) }
}
/** Something behind all that is painted already. */
const behind = (p: Pixels, draw: (q: Pixels) => void) => {
  const q = new Pixels(p.w, p.h); draw(q)
  for (let y = 0; y < q.h; y++) for (let x = 0; x < q.w; x++) if (q.solid(x, y) && !p.solid(x, y)) { const k = (y * q.w + x) * 4; p.set(x, y, [q.data[k], q.data[k + 1], q.data[k + 2]]) }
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
/** A rope or tail along a curve, from one thickness to another; `f` may band it along its length. */
const rope = (p: Pixels, at: Pt[], wide: number, end: number, f: RGB | ((t: number, i: number) => RGB)) => { const c = curve(at); c.forEach(([x, y], i) => { const t = i / (c.length - 1), r = Math.max(0.6, (wide + (end - wide) * t) / 2); p.ellipse(x, y, r, r, typeof f === 'function' ? f(t, i) : f) }) }
/** A thick body along a curve, colored by how far along it a pixel is, in pixels, and how far across, -1 to 1. */
const tube = (p: Pixels, at: Pt[], wide: (t: number) => number, f: (along: number, across: number, t: number) => RGB) => {
  const c = curve(at, 24); let far = 0
  c.forEach(([x, y], i) => {
    const [a, b] = c[Math.max(0, i - 1)], [u, v] = c[Math.min(c.length - 1, i + 1)], n = Math.hypot(u - a, v - b) || 1, nx = -(v - b) / n, ny = (u - a) / n, t = i / (c.length - 1), r = wide(t) / 2
    far += Math.hypot(x - a, y - b)
    for (let k = -r; k <= r; k += 0.4) for (const e of [0, 0.5]) p.set(x + nx * k + (nx ? 0 : e), y + ny * k + (ny ? 0 : e), f(far, k / r, t))
  })
}
/** Points given for the right half, put on either side of a middle. */
const on = (cx: number, u: number, at: Pt[]): Pt[] => at.map(([x, y]) => [cx + u * x, y])
/** A wing of quills: each from somewhere along the arm to its own tip, the first from the wrist and the last from the shoulder. */
const quills = (q: Pixels, arm: Pt[], tips: Pt[], wide: number, f: (t: number, i: number) => RGB, far = 1, m = tips.length * 2 - 1) => {
  const a = curve(arm).reverse(), c = curve(tips, 8)
  for (let i = 0; i < m; i++) {
    const g = i / (m - 1), [x0, y0] = a[Math.round(g * (a.length - 1))], [x1, y1] = c[Math.round(g * (c.length - 1))], k = (i % 2 ? 0.9 : 1) * far, x2 = x0 + (x1 - x0) * k, y2 = y0 + (y1 - y0) * k, l = Math.hypot(x2 - x0, y2 - y0) || 1, nx = -(y2 - y0) / l, ny = (x2 - x0) / l
    for (let j = 0; j <= l; j += 0.5) { const t = j / l, r = (wide / 2) * (t < 0.72 ? 0.75 + t * 0.35 : Math.max(0.12, (1 - t) / 0.28)); for (let v = -r; v <= r; v += 0.5) q.set(x0 + ((x2 - x0) * j) / l + nx * v, y0 + ((y2 - y0) * j) / l + ny * v, v > r - 0.9 ? mix(f(t, i), hex('#5f93b8'), 0.42) : f(t, i)) }
  }
}
/** Chance that is the same every time for the same place. */
const chance = (x: number, y: number) => { const v = Math.sin(Math.floor(x) * 12.9898 + Math.floor(y) * 78.233) * 43758.5453; return v - Math.floor(v) }

/** Flames from a root to a tip, thick at the root, one inside another: red, orange, yellow. */
const tongue = (q: Pixels, x: number, y: number, dx: number, dy: number, wide: number, sway: number) => {
  for (const [k, c] of [[1, hex('#e2501e')], [0.74, EMBER], [0.48, FLAME], [0.26, hex('#fff6c8')]] as [number, RGB][]) rope(q, [[x, y], [x + dx * 0.5 * k + sway * 0.5, y + dy * 0.5 * k], [x + dx * k - sway, y + dy * k]], wide * k, 0.8, c)
}

/** A cloud of leaves out of round clumps, lit from above. */
const leaves = (q: Pixels, clumps: [number, number, number, number][], step: number) => {
  const tones = [hex('#454c22'), hex('#656d2c'), hex('#8d8f38'), hex('#b3ab48'), hex('#d8ca70')]
  clumps.forEach(([cx, cy, rx, ry], n) => {
    const sway = Math.round(Math.sin(step * 1.57 + n * 1.3))
    for (let y = Math.floor(cy - ry - 2); y <= cy + ry + 2; y++) for (let x = Math.floor(cx - rx - 2); x <= cx + rx + 2; x++) {
      const gx = Math.floor((x + (Math.floor(y / 2) % 2) * 2) / 3), gy = Math.floor(y / 2), c = chance(gx + n * 7, gy), u = (x - cx) / rx, v = (y - cy) / ry
      if (u * u + v * v > 0.78 + c * 0.35) continue
      const t = 2.1 - u * 0.9 - v * 1.7 + (c - 0.5) * 1.7
      q.set(x + sway, y, tones[Math.max(0, Math.min(4, Math.round(t)))])
    }
  })
}

export const LORWYN = {
  /** A kithkin running to a fight: a head too wide for her, round ears, auburn hair in a tight bun, teeth bared, a cream breastplate and shoulder plates, striped breeches, and a sling already swinging. */
  goldmeadowHarrier: { w: 76, h: 66, body: 46, paint(p, view, step) {
    const s = legs(step), d = sink(step), back = view === 'back', side = view === 'side', foot = 63, w = [0, 3, 0, -3][step % 4]
    const skin = hex('#eaa888'), dim = hex('#c67f68'), hair = hex('#7c3b2a'), lock = hex('#a95a3c'), deep = hex('#55261f'), cream = hex('#e9dfc0'), shade = hex('#b3a586'), leather = hex('#6a4632'), dark = hex('#3b2a28'), stripe = hex('#c99a62'), cord = hex('#3a2a2a')
    const strands = (x0: number, y0: number): Fill => (x, y) => { const t = (Math.round(Math.abs(x - x0) * 1.5 + (y - y0) * 0.5) + 90) % 5; return t === 0 ? deep : t === 2 ? lock : hair }
    const breeches: Fill = x => ((Math.round(x) + 90) % 4 < 2 ? stripe : hex('#8f6338'))
    const sling = (x: number, y: number, u: number) => { const at: Pt = [x + u * (5 + Math.abs(w)), y - 17 + w]; for (const [a, c] of [[-6, cord], [0, hex('#6b4b38')]] as [number, RGB][]) curve([[x, y], [x + u * (a - 1), y - 8], [x + u * (a + 1), y - 15 + w * 0.5], at], 20).forEach(([m, n]) => { p.set(m, n, c); p.set(m + 1, n, c) }); before(p, q => { q.ellipse(at[0], at[1], 4, 3.4, leather); q.ellipse(at[0], at[1] - 1, 2.8, 2.4, hex('#a89a92')); q.set(at[0] - 1, at[1] - 2, WHITE) }) }
    const fist = (q: Pixels, x: number, y: number) => { q.ellipse(x, y, 3.6, 3.4, skin); for (const k of [-1, 1]) q.rect(x + k, y - 1, 1, 3, dim) }
    const bracer = (q: Pixels, a: Pt, b: Pt) => { limb(q, [a, b], 6.5, leather, 6); const n = 3; for (let i = 1; i <= n; i++) { const t = i / (n + 1); q.ellipse(a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t, 1.2, 3, hex('#a0714a')) } }
    const plates = (x: number, y: number, u: number) => { for (const k of [2, 1, 0]) before(p, q => q.ellipse(x + u * k * 1.2, y + k * 3, 5.6 - k * 0.5, 3.6, (_a, b) => (b > y + k * 3 + 1 ? shade : cream))) }
    const bun = (x: number, y: number) => before(p, q => { q.ellipse(x, y, 6.5, 4.8, strands(x, y)); q.ellipse(x - 2, y - 2, 2.4, 1.2, lock); q.rect(x - 4, y + 4, 9, 2, deep) })
    const ear = (x: number, y: number, ring = false) => before(p, q => { q.ellipse(x, y, 4.2, 5, skin); q.ellipse(x, y + 0.5, 2.2, 3, dim); if (ring) { q.rect(x - 1, y + 5, 3, 3, GOLD); q.set(x, y + 6, dim) } })
    if (side) {
      const cx = 36
      const leg = (k: number, t: number) => { const kn: Pt = k ? [cx + k * 8 + 2, 52 - (k > 0 ? 2 : 0)] : [cx + (t < 1 ? 6 : 1), 53], an: Pt = k ? (k > 0 ? [cx + 11, 59] : [cx - 14, 56]) : t < 1 ? [cx - 3, 56] : [cx, 59]; before(p, q => { limb(q, [[cx - 1, 46 + d], kn], 11.5, (x, y) => lit((breeches as (x: number, y: number) => RGB)(x, y), t), 10); limb(q, [kn, an], 7, lit(leather, t), 5.5); if (k < 0) q.poly([[an[0] - 3, an[1] - 3], [an[0] + 3, an[1]], [an[0] + 1, an[1] + 7], [an[0] - 4, an[1] + 6]], lit(dark, t)); else q.poly([[an[0] - 3, an[1]], [an[0] + 3, an[1] - 1], [an[0] + 8, an[1] + 2], [an[0] + 8, an[1] + 4], [an[0] - 3, an[1] + 4]], lit(dark, t)) }) }
      before(p, q => { limb(q, [[cx + 7, 34 + d], [cx + 14, 39 + d]], 6.5, dim); bracer(q, [cx + 13, 39 + d], [cx + 18, 35 + d - s]); fist(q, cx + 20, 33 + d - s) })
      leg(-s, 0.72); leg(s, 1)
      before(p, q => { q.poly([[cx - 6, 30 + d], [cx + 7, 30 + d], [cx + 10, 36 + d], [cx + 6, 43 + d], [cx - 7, 43 + d]], (x, y) => (x < cx - 2 ? shade : y > 40 + d ? shade : cream)); q.rect(cx - 7, 42 + d, 14, 2, dark) })
      before(p, q => q.poly([[cx - 7, 44 + d], [cx + 7, 44 + d], [cx + 9 + s, 48 + d], [cx - 1, 48 + d], [cx - 9, 49 + d]], x => (x > cx + 1 ? hex('#4b3a36') : leather)))
      before(p, q => { q.ellipse(cx - 2, 48 + d, 4.6, 4, cream); q.rect(cx - 6, 50 + d, 9, 1, shade) }); before(p, q => { q.ellipse(cx - 9, 45 + d, 4.4, 4, leather); q.rect(cx - 12, 43 + d, 7, 2, hex('#8c6244')) })
      before(p, q => { q.ellipse(cx + 7, 19 + d, 12.5, 11, (x, y) => (x < cx + 1 || y > 27 + d ? dim : skin)); q.poly([[cx + 16, 17 + d], [cx + 22, 22 + d], [cx + 17, 24 + d]], skin); q.poly([[cx + 6, 24 + d], [cx + 18, 23 + d], [cx + 17, 30 + d], [cx + 10, 31 + d]], skin) })
      before(p, q => { q.poly([[cx - 7, 21 + d], [cx - 6, 12 + d], [cx, 7 + d], [cx + 10, 6 + d], [cx + 18, 11 + d], [cx + 17, 13 + d], [cx + 8, 12 + d], [cx + 4, 17 + d], [cx + 1, 26 + d], [cx - 4, 27 + d]], strands(cx + 4, 8)) })
      bun(cx + 1, 7 + d); ear(cx + 4, 21 + d, true)
      p.line(cx + 10, 15 + d, cx + 17, 18 + d, deep, 1); p.line(cx + 10, 14 + d, cx + 17, 17 + d, deep, 1); p.rect(cx + 13, 18 + d, 4, 3, WHITE); p.rect(cx + 15, 18 + d, 2, 3, INK); p.rect(cx + 12, 25 + d, 6, 3, INK); p.rect(cx + 13, 25 + d, 5, 2, WHITE); p.set(cx + 15, 26 + d, shade)
      const hand: Pt = [cx - 20, 33 + d + s * 2]
      sling(hand[0], hand[1] - 1, 1)
      before(p, q => { limb(q, [[cx - 2, 34 + d], [cx - 11, 37 + d]], 8, skin, 6.5); bracer(q, [cx - 11, 37 + d], [cx - 17, 34 + d + s * 2]); fist(q, hand[0], hand[1]) })
      return
    }
    const cx = 40, e = back ? -1 : 1, X = (u: number) => cx + e * u
    const hand: Pt = [X(-24), 31 + d + s]
    const sidearm = () => before(p, q => { limb(q, [[X(-9), 33 + d], [X(-16), 37 + d]], 8, skin, 6.5); bracer(q, [X(-16), 37 + d], [X(-22), 33 + d + s]); fist(q, hand[0], hand[1]) })
    if (back) { sling(hand[0], hand[1] - 2, -1); sidearm() }
    for (const u of [-1, 1]) before(p, q => { const l = u * s > 0 ? 4 : 0, t = u > 0 ? 0.86 : 1, f: Fill = (x, y) => lit((breeches as (x: number, y: number) => RGB)(x, y), t); limb(q, [[cx + u * 5, 46 + d], [cx + u * 7, 52 - l * 0.5]], 12, f, 11); limb(q, [[cx + u * 7, 55 - l], [cx + u * 7, 60 - l]], 7, lit(leather, t), 6); q.ellipse(cx + u * 7.5, foot - 2 - l, 5, 3, lit(dark, t)); q.rect(cx + u * 7 - 4, 56 - l, 8, 1, dark) })
    before(p, q => { q.poly([[cx - 9, 30 + d], [cx + 9, 30 + d], [cx + 8, 43 + d], [cx - 8, 43 + d]], x => (x > cx + 4 ? shade : cream)); if (back) { q.poly([[cx - 4, 30 + d], [cx + 4, 30 + d], [cx, 42 + d]], leather) } else { q.ellipse(cx, 30 + d, 6, 4, skin); q.rect(cx, 32 + d, 1, 2, dim); q.rect(cx, 35 + d, 1, 7, shade) } })
    before(p, q => { for (const u of [-1, 1]) q.poly([[cx + u, 43 + d], [cx + u * 9, 43 + d], [cx + u * 12, 48 + d], [cx + u * 3, 49 + d]], u > 0 ? hex('#4b3a36') : leather); q.rect(cx - 9, 42 + d, 19, 2, dark); if (!back) q.rect(cx - 1, 41 + d, 4, 4, hex('#c9ccd6')) })
    before(p, q => { q.ellipse(X(-8), 47 + d, 4.8, 4.2, cream); q.rect(X(-8) - 4, 49 + d, 9, 1, shade) }); before(p, q => { q.ellipse(X(-13), 44 + d, 4, 4.4, leather); q.rect(X(-13) - 3, 42 + d, 7, 2, hex('#8c6244')) })
    if (!back) { sling(hand[0], hand[1] - 2, 1); sidearm(); before(p, q => { limb(q, [[X(11), 33 + d], [X(15), 40 + d - s]], 7, skin, 6.5); bracer(q, [X(15), 40 + d - s], [X(8), 38 + d - s]); fist(q, X(5), 37 + d - s) }) }
    else before(p, q => { limb(q, [[X(11), 33 + d], [X(15), 40 + d - s]], 7, skin, 6.5); bracer(q, [X(15), 40 + d - s], [X(11), 41 + d - s]) })
    plates(X(13), 31 + d, e)
    ear(cx - 14, 20 + d); ear(cx + 14, 20 + d); before(p, q => { q.rect(X(14) - 1, 25 + d, 3, 3, GOLD); q.set(X(14), 26 + d, dim) })
    if (back) { before(p, q => { q.ellipse(cx, 18 + d, 13.5, 11, strands(cx, 8)); q.rect(cx - 6, 28 + d, 12, 2, deep) }); bun(cx, 7 + d); return }
    before(p, q => { q.ellipse(cx, 19 + d, 14, 10.5, x => (x > cx + 8 ? dim : skin)); q.poly([[cx - 10, 24 + d], [cx + 10, 24 + d], [cx + 5, 31 + d], [cx - 5, 31 + d]], x => (x > cx + 4 ? dim : skin)) })
    before(p, q => q.poly([[cx - 14, 18 + d], [cx - 12, 11 + d], [cx - 6, 7 + d], [cx + 6, 7 + d], [cx + 12, 11 + d], [cx + 14, 18 + d], [cx + 11, 15 + d], [cx + 5, 12 + d], [cx, 11 + d], [cx - 5, 12 + d], [cx - 11, 15 + d]], strands(cx, 6)))
    bun(cx, 7 + d)
    for (const u of [-1, 1]) { const l = u < 0 ? cx - 8 : cx + 4; p.line(cx + u * 9, 15 + d, cx + u * 2, 18 + d, deep); p.line(cx + u * 9, 16 + d, cx + u * 2, 19 + d, deep); p.rect(l, 19 + d, 5, 3, WHITE); p.rect(u < 0 ? l + 2 : l + 1, 19 + d, 2, 3, INK); p.set(cx + u * 2, 18 + d, deep) }
    p.rect(cx - 1, 20 + d, 2, 4, lit(skin, 1.3)); p.rect(cx - 2, 23 + d, 5, 1, dim); p.poly([[cx - 6, 26 + d], [cx + 7, 24 + d], [cx + 7, 28 + d], [cx - 5, 30 + d]], INK); p.poly([[cx - 5, 26 + d], [cx + 6, 25 + d], [cx + 6, 28 + d], [cx - 4, 29 + d]], WHITE); for (const u of [-3, 0, 3]) p.rect(cx + u, 25 + d, 1, 4, shade)
  } },

  /** A sorrowful silver fish as long as a cow, with white wings of running water, a stripe of sunset along its back, torn red fins, and a tail that comes apart into a flight of little white sparks. */
  mulldrifter: { w: 120, h: 82, body: 46, flies: true, glow: 0.12, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', w = [0, 5, 0, -5][step % 4], v = Math.sin(step * 1.57)
    const silver = hex('#aeb6d2'), pale = hex('#e4e9f6'), grey = hex('#7d86aa'), fin = hex('#a8402f'), rust = hex('#6e2c2c'), eye = hex('#e08a2c'), foam = hex('#f6fcff'), sea = hex('#a9dcea'), blue = hex('#6aa6c6'), glass = hex('#8fd0d0')
    const scales = (top: number, low: number): Fill => (x, y) => { const t = (y - top) / (low - top), a = (Math.round(x) + 90) % 4, b = (Math.round(y) + (Math.floor((x + 90) / 4) % 2) * 2 + 90) % 4, f = t < 0.18 ? lit(silver, 1.25) : t < 0.58 ? silver : pale; return t < 0.62 && a === 0 && b < 2 ? grey : f }
    const water = (t: number, i: number): RGB => { const k = (Math.floor(t * 8 + (i % 4) * 1.3 - step * 2) % 8 + 8) % 8; return t > 0.84 ? foam : k === 0 ? blue : k < 3 ? sea : foam }
    const wing = (arm: Pt[], tips: Pt[], k: number) => { before(p, q => quills(q, arm, tips, 7.5, (t, i) => lit(water(t, i), k), 1, 17)); before(p, q => { quills(q, arm, tips, 6, (t, i) => lit(t > 0.75 ? sea : i % 2 ? foam : pale, k), 0.42, 13); rope(q, arm, 6, 3, (_t, i) => lit(i % 7 < 2 ? sea : foam, k)) }) }
    const spiny = (q: Pixels, root: Pt[], tips: Pt[]) => { const a = curve(root, 6), b = curve(tips, 6); q.poly([...root, ...[...tips].reverse()], fin); a.forEach(([x, y], i) => { const g = b[Math.min(b.length - 1, Math.round((i / (a.length - 1)) * (b.length - 1)))]; if (i % 2 === 0) q.line(x, y, g[0], g[1], i % 4 ? rust : hex('#d0694a')) }) }
    const glare = (x: number, y: number, r: number, look: number) => { p.ellipse(x, y, r + 1.4, r + 1.2, rust); p.ellipse(x, y, r, r, eye); p.ellipse(x + look, y + 0.5, r * 0.5, r * 0.62, INK); p.set(x + look - 1, y - 1, WHITE) }
    const stripe = (at: Pt[], wide: number, to = 2) => { rope(p, at, wide, to, hex('#c93a2c')); rope(p, at, wide * 0.66, to * 0.66, hex('#ff9a4a')); rope(p, at.map(([x, y]) => [x, y] as Pt), wide * 0.32, 0.8, hex('#fff3cf')) }
    if (side) {
      const y = 54, t = v * 2
      wing([[74, y - 9], [78, y - 24 + w * 0.5], [72, y - 33 + w]], [[70, 8 + w], [62, 9 + w], [55, 13 + w], [51, 20 + w], [52, 28 + w], [60, 40]], 0.8)
      before(p, q => spiny(q, [[62, y + 10], [50, y + 7]], [[52, y + 21], [45, y + 17], [38, y + 18 + t * 0.4]]))
      before(p, q => q.poly([[26, y - 3 + t], [38, y - 6 + t * 0.5], [56, y - 10], [78, y - 14], [92, y - 13], [103, y - 6], [109, y + 2], [111, y + 7], [107, y + 11], [96, y + 15], [80, y + 15], [60, y + 11], [42, y + 5 + t * 0.5], [26, y + 2 + t]], scales(y - 13, y + 15)))
      // The head is smooth: scales end at the gill.
      p.poly([[90, y - 12], [102, y - 6], [108, y + 2], [110, y + 7], [106, y + 10], [96, y + 14], [88, y + 14], [85, y + 1]], (_x, b) => (b < y - 6 ? lit(silver, 1.25) : b < y + 3 ? silver : pale))
      rope(p, [[89, y - 9], [85, y], [88, y + 12]], 3.4, 2.4, rust); rope(p, [[88, y - 7], [84.5, y], [87, y + 10]], 1.6, 1, hex('#d0694a'))
      stripe([[81, y - 3], [70, y - 4], [56, y - 1 + t * 0.3], [44, y - 1 + t * 0.5], [32, y - 0.5 + t]], 8)
      rope(p, [[111, y + 8], [105, y + 8], [99, y + 10], [95, y + 8]], 1.6, 1.4, grey); rope(p, [[110, y + 11], [104, y + 12], [98, y + 13]], 2, 1, foam)
      glare(98, y - 1, 3.6, 1); p.line(93, y - 6, 100, y - 7, grey); for (const k of [0, 3]) p.line(94 + k, y - 5, 92 + k, y - 8, rust); p.rect(107, y + 1, 1, 2, grey)
      before(p, q => quills(q, [[84, y + 8], [80, y + 11]], [[74, y + 25 + w * 0.3], [67, y + 22 + w * 0.3], [62, y + 16 + w * 0.3]], 4, (a, i) => (a > 0.8 ? foam : i % 2 ? glass : sea)))
      wing([[76, y - 8], [70, y - 23 + w * 0.7], [60, y - 34 + w]], [[50, 8 + w], [38, 10 + w], [28, 15 + w], [21, 22 + w], [22, 30 + w * 0.8], [34, 38 + w * 0.5], [52, 44]], 1)
      before(p, q => spiny(q, [[58, y - 9], [48, y - 7], [36, y - 5 + t * 0.5]], [[50, y - 20], [43, y - 15], [35, y - 17 + t * 0.4], [29, y - 11 + t * 0.6], [24, y - 12 + t * 0.7]]))
      return
    }
    const cx = 60
    const wings = (y: number) => { for (const u of [-1, 1]) wing(on(cx, u, [[10, y], [26, y - 14 - w * 0.5], [40, y - 15 - w]]), on(cx, u, [[54, y - 18 - w], [56, y - 6 - w], [53, y + 4 - w], [46, y + 12 - w * 0.6], [36, y + 17], [22, y + 15]]), u > 0 ? 0.92 : 1) }
    if (back) {
      const y = 39, x = cx + v * 2
      wings(y)
      before(p, q => q.ellipse(cx, y - 6, 12, 10, (_a, b) => (b < y - 12 ? lit(silver, 1.25) : silver)))
      before(p, q => q.poly([[cx - 13, y - 4], [cx - 8, y - 11], [cx + 8, y - 11], [cx + 13, y - 4], [cx + 13, y + 8], [cx + 9, y + 20], [x + 6, y + 31], [x - 6, y + 31], [cx - 9, y + 20], [cx - 13, y + 8]], scales(y - 14, y + 60)))
      for (const u of [-1, 1]) { before(p, q => spiny(q, [[cx + u * 11, y + 8], [cx + u * 9, y + 18]], [[cx + u * 21, y + 20 - v], [cx + u * 15, y + 28 - v]])); stripe([[cx + u * 7, y - 7], [cx + u * 8, y + 6], [cx + u * 5, y + 17], [x + u * 3, y + 29]], 5) }
      before(p, q => { q.poly([[cx - 2, y + 18], [cx + 2, y + 18], [cx + 3 + v, y - 6], [cx + 1 + v * 2, y - 19], [cx - 3 + v, y - 4]], (a, b) => ((Math.round(b + a) + 90) % 5 < 1 ? rust : (Math.round(b) + 90) % 5 === 2 ? hex('#d0694a') : fin)) })
      return
    }
    const y = 53
    wings(y - 8)
    // The rest of it trails off behind, up and to one side, and comes apart.
    before(p, q => spiny(q, [[cx - 7, y - 16], [cx - 4, y - 25], [cx + 2, y - 33]], [[cx - 18, y - 22 + v], [cx - 11, y - 27], [cx - 13, y - 35 + v], [cx - 5, y - 36], [cx - 4, y - 43 + v]]))
    before(p, q => q.poly([[cx - 11, y - 8], [cx - 7, y - 24], [cx + 2 + v, y - 37], [cx + 10 + v, y - 37], [cx + 13, y - 24], [cx + 13, y - 8]], scales(y - 50, y + 20)))
    for (const u of [-1, 1]) before(p, q => quills(q, [[cx + u * 13, y + 9], [cx + u * 16, y + 4]], on(cx, u, [[19, y + 26 + w * 0.3], [26, y + 22 + w * 0.3], [30, y + 14 + w * 0.3]]), 4.5, (a, i) => (a > 0.8 ? foam : i % 2 ? glass : sea)))
    for (const u of [-1, 1]) before(p, q => q.poly([[cx + u * 13, y - 8], [cx + u * 20, y - 2], [cx + u * 19, y + 9], [cx + u * 13, y + 13]], (_a, b) => ((Math.round(b) + 90) % 4 < 1 ? rust : fin)))
    before(p, q => q.poly([[cx - 8, y - 16], [cx + 8, y - 16], [cx + 15, y - 8], [cx + 17, y + 2], [cx + 15, y + 13], [cx + 9, y + 21], [cx, y + 24], [cx - 9, y + 21], [cx - 15, y + 13], [cx - 17, y + 2], [cx - 15, y - 8]], (a, b) => (b > y + 13 ? pale : a > cx + 9 ? lit(silver, 0.88) : b < y - 9 || a < cx - 11 ? lit(silver, 1.25) : silver)))
    p.poly([[cx - 8, y - 8], [cx + 8, y - 8], [cx + 12, y - 15], [cx + 12, y - 21], [cx - 7, y - 21], [cx - 10, y - 14]], (a, b) => ((Math.round(a) + 90) % 4 === 0 && (Math.round(b) + 90) % 4 < 2 && b < y - 10 ? grey : silver)); stripe([[cx + 5, y - 10], [cx + 6, y - 23], [cx + 7 + v, y - 34]], 7, 3)
    for (const u of [-1, 1]) { glare(cx + u * 12, y + 2, 3.8, -u); p.line(cx + u * 7, y - 3, cx + u * 15, y - 4 + 1, grey); for (const k of [10, 13]) p.line(cx + u * k, y - 3, cx + u * (k + 2), y - 6, rust); p.rect(cx + u * 3, y + 8, 1, 2, grey) }
    rope(p, [[cx - 14, y + 17], [cx - 7, y + 14], [cx, y + 13], [cx + 7, y + 14], [cx + 14, y + 17]], 1.8, 1.8, hex('#5f6890')); rope(p, [[cx - 11, y + 19], [cx - 5, y + 17], [cx, y + 16], [cx + 5, y + 17], [cx + 11, y + 19]], 2, 2, foam)
  }, spark(p, view, step) {
    const c = [WHITE, hex('#d8f6ff'), hex('#9fe0ee')], chip = (x: number, y: number, i: number) => { const f = c[i % 3]; p.set(x, y, f); p.set(x - 1, y - 1, f); p.set(x + 1, y - 1, f); if (i % 2) { p.set(x - 2, y - 2, f); p.set(x + 2, y - 2, f) } }
    const v = Math.sin(step * 1.57)
    for (let i = 0; i < 64; i++) {
      const a = chance(i, 3), b = chance(i, 9) - 0.5, t = (a + step * 0.25) % 1
      if (view === 'side') chip(38 - t * 34, 54 + v * 2 + b * (7 + t * 26), i)
      else if (view === 'back') { if (i < 46) chip(60 + v * 2 + b * (12 + t * 34), 60 + t * 19, i) }
      else if (i < 40) chip(66 + v + t * 6 + b * (9 + t * 26), 22 - t * 18, i)
    }
  } },

  /** A serpent in coils, leopard at one end and black with blue moons at the other, whose mouth is two owlish birds' heads, one for each jaw, under a moth's wing for a crest; orange ribbons hang from its throat, and it sits up on two striped arms. */
  shriekmaw: { w: 116, h: 96, body: 46, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', s = legs(step), d = sink(step), v = Math.sin(step * 1.57), gape = [0, 2, 3, 1][step % 4]
    const ochre = hex('#d2a63c'), straw = hex('#ecd07a'), black = hex('#1e1a24'), moon = hex('#62b4ea'), brown = hex('#5b4234'), bark = hex('#392a2a'), tan = hex('#a07a50'), orange = hex('#ee8a30'), amber = hex('#ffbe62'), eye = hex('#dff0b0'), beak = hex('#4a3a3e'), tongue = hex('#7fd4e4')
    const spots = (a: number, c: number): RGB => { const r = Math.floor((c + 1) * 2.2), u = a + (r % 2) * 4 + 200 - step * 2, k = ((u % 8) + 8) % 8, e = (((c + 1) * 2.2) % 1); return k < 4.6 && e > 0.15 && e < 0.85 ? black : c > 0.55 ? lit(ochre, 0.72) : c < -0.5 ? straw : ochre }
    const moons = (a: number, c: number): RGB => { const u = (((a + 200 - step * 2.5) % 10) + 10) % 10; const m = (u - 5) * (u - 5) / 9 + (c + 0.35) * (c + 0.35) / 0.1; return m < 1 ? (m < 0.35 ? lit(moon, 1.3) : moon) : c > 0.45 ? (u < 5 + (c - 0.45) * 7 ? ochre : black) : black }
    const scaled = (x: number, y: number): RGB => { const r = Math.floor((y + 90) / 4), u = Math.abs(((Math.round(x) + (r % 2) * 3 + 90) % 6) - 2.5), k = (Math.round(y) + 90) % 4; return (u < 2 ? k === 3 : k === 1 || k === 2) ? bark : k === 2 ? hex('#83634a') : brown }
    const arm = (at: Pt[], t: number, u: number) => before(p, q => { tube(q, at, k => 8 - k * 2.5, (a, c) => lit((a + Math.abs(c) * 1.5) % 5 < 2.2 ? black : c > 0.3 ? orange : ochre, t)); const [x, y] = at[at.length - 1]; q.ellipse(x, y, 4, 3.4, lit(orange, t)); for (const k of [-3, 0, 3, 6]) { q.line(x + u * k * 0.6, y, x + u * k, y + 5, lit(k % 2 ? amber : orange, t), 2) } })
    const ribbon = (at: Pt[], wide: number) => before(p, q => { rope(q, at, wide, 1.4, orange); rope(q, at.map(([x, y]) => [x - 0.8, y - 0.4] as Pt), wide * 0.4, 0.7, amber) })
    const disc = (x: number, y: number, r: number) => { p.ellipse(x, y, r + 1.4, r + 1.2, black); p.ellipse(x, y, r, r, eye); p.rect(x - r, y - r, r * 2, 1.5, black); p.rect(x - 1, y - 1, 2, 3, INK); p.set(x - 2, y, WHITE) }
    /** The moth's wing: black with moons along its upper edge and orange slashes below, and eyed tails. */
    const crest = (root: Pt, tip: Pt, low: Pt, tails: Pt[]) => before(p, q => {
      for (const [x, y] of tails) { rope(q, [[(root[0] + tip[0] * 2) / 3, (root[1] + tip[1] * 2) / 3], [x, y]], 2.4, 2.2, black); q.ellipse(x, y, 3.2, 2.4, orange); q.ellipse(x, y, 1.4, 1.2, black) }
      const mid = (a: Pt, b: Pt, t: number): Pt => [a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t], n = Math.hypot(tip[0] - root[0], tip[1] - root[1]), nx = (tip[1] - root[1]) / n, ny = -(tip[0] - root[0]) / n, g = nx * (low[0] - root[0]) + ny * (low[1] - root[1]) > 0 ? -1 : 1, up = mid(root, tip, 0.45)
      q.poly([root, [up[0] + nx * g * 4, up[1] + ny * g * 4], tip, mid(tip, low, 0.5), low], black)
      for (const t of [0.2, 0.36, 0.52, 0.68, 0.84]) { const [x, y] = mid(root, tip, t); q.ellipse(x - nx * g * 0.5, y - ny * g * 0.5, 2, 1.7, moon); const a = mid(root, low, t * 0.9), b = mid(a, [x, y], 0.5); q.line(a[0], a[1], b[0], b[1], t > 0.6 ? amber : orange, 2) }
    })
    if (side) {
      const coil = (at: Pt[], wide: (t: number) => number, f: (a: number, c: number, t: number) => RGB) => before(p, q => tube(q, at, wide, f))
      // The far side of the ring, then the body that rises from it, then the near side.
      coil([[50, 54], [36, 50 + v * 0.5], [22, 52 - v * 0.5], [12, 62], [14, 74]], t => 11 + t * 4, moons)
      coil([[103, 70], [102, 60 - v], [92, 55], [88, 47 + v], [95, 42], [101, 46 + v]], t => 9 - t * 7, spots)
      arm([[66, 46 + d], [74, 54], [77 - s * 2, 66 - (s < 0 ? 2 : 0)]], 0.75, 1)
      before(p, q => q.poly([[44, 34 + d], [34, 25 + v * 2], [22, 24 + v * 3], [14, 30 + v * 3], [11, 40 + v * 3], [18, 35 + v * 2], [24, 38 + v * 2], [30, 37 + v], [38, 44 + d], [48, 46 + d]], (x, y) => ((Math.round(x + y * 0.7) + 90) % 6 < 2 ? bark : y < 28 + v * 3 ? tan : brown)))
      before(p, q => q.poly([[48, 26 + d], [60, 24 + d], [70, 34 + d], [70, 48 + d], [65, 60], [60, 72], [56, 86], [38, 86], [40, 70], [41, 56], [42, 40 + d]], scaled))
      for (const [a, b, c, h] of [[78, 38, 87, 54], [72, 39, 84, 70], [65, 40, 71, 64]]) ribbon([[a, b + d - 2], [a - 1, b + 11 + d], [c - 5, h - 4], [c + v, h], [c + 8 + v * 2, h - 5 + v * 2]], 7.5)
      before(p, q => tube(q, [[14, 70], [20, 82], [36, 87], [58, 87], [80, 86], [96, 81], [103, 70]], t => 15 - t * 5, (a, c, t) => (t + Math.sin(c * 7) * 0.035 < 0.42 ? moons(a, c) : spots(a, c))))
      arm([[56, 50 + d], [60, 62], [66 + s * 2, 73 - (s > 0 ? 2 : 0)]], 1, 1)
      // The tongue, between the two beaks.
      before(p, q => rope(q, [[66, 27 + d], [80, 27 + d + v], [94, 25 + d - v * 2], [103, 29 + d + v], [107, 24 + d + v * 2]], 2.6, 1, tongue))
      // The lower head.
      before(p, q => { q.poly([[48, 28 + d], [58, 27 + d], [70, 29 + d], [80, 31 + d + gape * 0.5], [88, 33 + d + gape], [91, 38 + d + gape], [84, 37 + d + gape], [78, 42 + d + gape], [68, 44 + d], [56, 42 + d]], (x, y) => (x > 80 ? beak : scaled(x, y))); for (let i = 0; i < 5; i++) q.line(62 + i * 4, 41 + d, 60 + i * 4, 46 + d, i % 2 ? tan : bark) })
      disc(73, 35 + d + gape * 0.5, 3); rope(p, [[60, 27 + d], [70, 29 + d], [84, 32 + d + gape]], 1.6, 1, orange)
      // The upper head, thrown back.
      crest([68, 13 + d - gape], [26, 7 + d + v], [42, 24 + d], [[14, 7 + v * 2], [16, 15 - v], [23, 22 + v]])
      before(p, q => { q.poly([[50, 25 + d], [60, 13 + d - gape], [70, 7 + d - gape], [80, 8 + d - gape], [90, 11 + d - gape], [96, 18 + d - gape], [96, 22 + d - gape], [90, 18 + d - gape], [82, 19 + d - gape], [72, 21 + d - gape], [60, 27 + d]], (x, y) => (x > 86 ? beak : (Math.round(x * 0.7 - y * 1.2) + 90) % 5 < 2 ? bark : x > 68 ? straw : brown)); for (const k of [0, 3, 6]) q.line(74 + k, 8 + d - gape, 71 + k, 4 + d - gape, bark) })
      disc(80, 12 + d - gape, 3); rope(p, [[60, 26 + d], [74, 20 + d - gape], [92, 18 + d - gape]], 1.4, 1, orange)
      return
    }
    const cx = 58, e = back ? -1 : 1
    const ring = (q: Pixels, near: boolean) => tube(q, near ? [[cx - 42, 72], [cx - 34, 84], [cx - 14, 87], [cx + 14, 87], [cx + 34, 84], [cx + 42, 72]] : [[cx - 42, 72], [cx - 36, 60 + v * 0.5], [cx - 14, 56], [cx + 14, 56], [cx + 36, 60 - v * 0.5], [cx + 42, 72]], () => (near ? 14 : 11), (a, c, t) => ((t - 0.5 + Math.sin(c * 7) * 0.035) * e < 0 ? moons(a, c) : spots(a, c)))
    const tailtip = () => before(p, q => tube(q, on(cx, e, [[40, 66], [48, 56 + v], [44, 46], [50, 39 - v], [53, 44 - v]]), t => 9 - t * 7, spots))
    const wings = () => { for (const u of [-1, 1]) before(p, q => q.poly(on(cx, u, [[9, 42 + d], [20, 31 + v * 2], [31, 30 + v * 3], [39, 36 + v * 3], [41, 47 + v * 3], [34, 42 + v * 2], [28, 45 + v], [22, 45], [10, 52 + d]]), (x, y) => ((Math.round(Math.abs(x - cx) - y * 0.7) + 90) % 6 < 2 ? bark : y < 35 + v * 3 ? tan : brown))) }
    const moth = () => { for (const u of [-1, 1]) crest([cx + u * 4, 16 + d], [cx + u * 37, 8 + d - v], [cx + u * 20, 27 + d], [[cx + u * 46, 5 - v], [cx + u * 47, 14 + v], [cx + u * 39, 21 - v]]) }
    const trunk = () => before(p, q => q.poly([[cx - 9, 28 + d], [cx + 9, 28 + d], [cx + 14, 44 + d], [cx + 13, 62], [cx + 11, 80], [cx - 11, 80], [cx - 13, 62], [cx - 14, 44 + d]], scaled))
    const arms = () => { for (const u of [-1, 1]) arm([[cx + u * 11, 47 + d], [cx + u * 19, 57], [cx + u * 20, 71 - (u * s > 0 ? 3 : 0)]], u > 0 ? 0.88 : 1, u) }
    if (back) {
      for (const u of [-1, 1]) arm([[cx + u * 11, 47 + d], [cx + u * 19, 57], [cx + u * 20, 68 - (u * s < 0 ? 3 : 0)]], 0.85, u)
      tailtip(); before(p, q => ring(q, false)); trunk(); wings(); before(p, q => ring(q, true)); moth()
      before(p, q => { q.ellipse(cx, 18 + d, 12, 13, (x, y) => ((Math.round(y * 1.2 + Math.abs(x - cx) * 0.6) + 90) % 5 < 2 ? bark : y < 12 + d ? straw : brown)); for (const u of [-6, -3, 0, 3, 6]) q.line(cx + u, 7 + d, cx + u * 1.4, 3 + d, bark) }); return
    }
    tailtip(); before(p, q => ring(q, false)); wings(); trunk()
    for (const [u, k] of [[-8, 0], [7, 1], [-1, 2]]) ribbon([[cx + u, 42 + d], [cx + u * 1.3, 54 + d], [cx + u * 0.8 + v, 66 - k], [cx + u * 1.4 + (u < -4 ? -5 : 5) + v * 2, 73 - k * 2]], 7.5)
    before(p, q => ring(q, true)); arms(); moth()
    // The gullet, and a beaked head above and below it.
    before(p, q => q.ellipse(cx, 28 + d, 10, 9, hex('#7a2c34')))
    before(p, q => { q.poly([[cx - 12, 30 + d + gape], [cx - 6, 33 + d + gape], [cx + 6, 33 + d + gape], [cx + 12, 30 + d + gape], [cx + 13, 38 + d + gape], [cx + 6, 44 + d + gape], [cx - 6, 44 + d + gape], [cx - 13, 38 + d + gape]], scaled); q.poly([[cx - 4, 31 + d + gape], [cx + 4, 31 + d + gape], [cx + 2, 40 + d + gape], [cx, 37 + d + gape], [cx - 2, 40 + d + gape]], beak); for (const u of [-9, -5, 5, 9]) q.line(cx + u, 42 + d + gape, cx + u * 1.1, 46 + d + gape, tan) })
    for (const u of [-1, 1]) disc(cx + u * 8.5, 36.5 + d + gape, 2.6)
    before(p, q => rope(q, [[cx, 28 + d], [cx + 4, 31 + d], [cx + 13 + v, 29 + d], [cx + 19 + v * 2, 33 + d], [cx + 23 + v * 2, 29 + d]], 2.6, 1, tongue))
    before(p, q => { q.poly([[cx - 14, 19 + d - gape], [cx - 11, 10 + d - gape], [cx - 5, 6 + d - gape], [cx + 5, 6 + d - gape], [cx + 11, 10 + d - gape], [cx + 14, 19 + d - gape], [cx + 8, 24 + d - gape], [cx, 23 + d - gape], [cx - 8, 24 + d - gape]], (x, y) => ((Math.round(y * 1.2 - Math.abs(x - cx) * 0.8) + 90) % 5 < 2 ? bark : Math.abs(x - cx) < 9 ? straw : brown)); q.poly([[cx - 4, 14 + d - gape], [cx + 4, 14 + d - gape], [cx + 4, 21 + d - gape], [cx, 29 + d - gape], [cx - 4, 21 + d - gape]], x => (x < cx - 1 ? lit(beak, 1.4) : beak)); for (const u of [-6, -3, 0, 3, 6]) q.line(cx + u, 7 + d - gape, cx + u * 1.5, 3 + d, bark) })
    for (const u of [-1, 1]) disc(cx + u * 8.5, 15.5 + d - gape, 3)
  } },

  /** A pilgrim of black stone painted with white spirals, in mid leap with her arms flung wide and her fingers spread: a mask of black thorns, yellow eyes, a mane of fire, a dun wrap with a red sash, and fire at her heels. */
  ashlingThePilgrim: { w: 104, h: 78, body: 46, glow: 0.3, paint(p, view, step) {
    const s = legs(step), d = sink(step), back = view === 'back', side = view === 'side', v = Math.sin(step * 1.57)
    const coal = hex('#33293a'), pitch = hex('#1f1826'), chalk = hex('#dfe3ef'), dun = hex('#b8935a'), sand = hex('#dcbd82'), umber = hex('#7c5c38'), red = hex('#b02a2e'), band = hex('#e08a5a')
    const stone = (t: number): Fill => lit(coal, t)
    const curl = (q: Pixels, x: number, y: number, u = 1, r = 3) => (r > 2.4 ? ['.###..', '#...#.', '#.#..#', '#.##.#', '.#...#', '..###.'] : ['.##.', '#..#', '#.#.', '#...', '.##.']).forEach((l, j, a) => [...l].forEach((c, i) => { if (c === '#') q.set(x + (i - l.length / 2 + 0.5) * u, y + j - a.length / 2, chalk) }))
    const hand = (q: Pixels, x: number, y: number, a: number, t: number) => { q.ellipse(x, y, 2.6, 2.6, lit(coal, t)); for (const k of [-0.9, -0.35, 0.2, 0.75]) q.line(x, y, x + Math.cos(a + k) * 7, y + Math.sin(a + k) * 7, lit(coal, t)); q.line(x, y + 1, x + Math.cos(a + 1.5) * 5, y + 1 + Math.sin(a + 1.5) * 5, lit(coal, t)) }
    const ring = (q: Pixels, a: Pt, b: Pt, t: number, r: number) => { const x = a[0] + (b[0] - a[0]) * t, y = a[1] + (b[1] - a[1]) * t, n = Math.hypot(b[0] - a[0], b[1] - a[1]), u = -(b[1] - a[1]) / n, w = (b[0] - a[0]) / n; for (let k = -r; k <= r; k += 0.5) q.set(x + u * k, y + w * k, band) }
    const cloth = (x0: number): Fill => (x, y) => { const k = (Math.round((x - x0) * 1.1 + y * 0.3) + 180) % 8; return k < 1 ? umber : k < 4 ? sand : dun }
    if (side) {
      const hip: Pt = [44, 47 + d], sh: Pt = [57, 31 + d], hd: Pt = [66, 21 + d]
      const leg = (k: number, t: number) => { const kn: Pt = k > 0 ? [62, 53 + d] : k < 0 ? [37, 60] : t < 1 ? [56, 56] : [49, 60], an: Pt = k > 0 ? [64, 70] : k < 0 ? [21, 65] : t < 1 ? [42, 66] : [46, 72]; before(p, q => { limb(q, [hip, kn], 9.5, stone(t), 7.5); limb(q, [kn, an], 7, stone(t), 4.5); if (k < 0) q.poly([[an[0] + 2, an[1] - 3], [an[0] - 5, an[1] + 1], [an[0] - 4, an[1] + 7], [an[0] - 1, an[1] + 3], [an[0] + 3, an[1] + 2]], lit(coal, t)); else q.poly([[an[0] - 3, an[1] - 1], [an[0] + 2, an[1] - 1], [an[0] + 9, an[1] + 3], [an[0] - 3, an[1] + 3]], lit(coal, t)); if (t === 1) { curl(q, (hip[0] + kn[0]) / 2 + 2, (hip[1] + kn[1]) / 2, 1, 3.4); curl(q, (kn[0] + an[0]) / 2, (kn[1] + an[1]) / 2, -1, 2.4) } }) }
      const fore: Pt = [79, 37 + d], up: Pt = [88, 23 + d - s * 2]
      before(p, q => { limb(q, [[sh[0] + 2, sh[1] + 1], fore], 6.5, stone(0.85), 5.5); limb(q, [fore, up], 5.5, stone(0.85), 4); hand(q, up[0], up[1] - 3, -1.5 + v * 0.1, 0.9); ring(q, [sh[0], sh[1]], fore, 0.55, 3); ring(q, fore, up, 0.8, 2); curl(q, (fore[0] + up[0]) / 2, (fore[1] + up[1]) / 2, 1, 1.8) })
      leg(-s, 0.72)
      // The skirt streams out behind her in pleats, one panel of it red and white.
      const fold = (a: Pt[], f: RGB) => before(p, q => { q.poly(a, f); q.line(a[1][0], a[1][1], a[2][0], a[2][1], lit(f, 1.25)); q.line(a[0][0], a[0][1] + 2, (a[2][0] + a[1][0]) / 2, (a[2][1] + a[1][1]) / 2, lit(f, 0.72)) })
      fold([[46, 41 + d], [24, 30 + d - v * 2], [18, 37 - v * 2], [42, 46 + d]], umber); fold([[47, 48 + d], [20, 50 - v], [19, 58 - v], [46, 55 + d]], umber)
      fold([[48, 44 + d], [15, 43 + v * 2], [13, 51 + v * 2], [46, 53 + d]], dun); fold([[50, 47 + d], [26, 52 + v], [29, 60 + v], [52, 54 + d]], sand)
      before(p, q => { q.poly([[46, 39 + d], [21, 35 + d - v], [15, 44 - v], [43, 47 + d]], sand); q.poly([[42, 40 + d], [25, 37 + d - v], [21, 43 - v], [41, 45 + d]], red); q.line(39, 41 + d, 27, 39 + d - v, chalk); q.line(38, 44 + d, 25, 42 + d - v, chalk) })
      leg(s, 1)
      before(p, q => { q.poly([[46, 48 + d], [52, 52 + d], [58, 42 + d], [62, 32 + d], [56, 27 + d], [49, 34 + d], [42, 41 + d]], stone(1)); curl(q, 54, 42 + d, 1, 2.6) })
      before(p, q => q.poly([[60, 25 + d], [64, 30 + d], [57, 39 + d], [47, 45 + d], [44, 42 + d], [50, 33 + d]], cloth(50)))
      before(p, q => { limb(q, [[43, 42 + d], [51, 50 + d]], 5, (x, y) => ((Math.round(x - y) + 90) % 4 < 1 ? pitch : red)); q.ellipse(43, 41 + d, 2.6, 2.4, band) })
      const el: Pt = [41, 27 + d + s], fa: Pt = [27, 22 + d + s * 2]
      before(p, q => { limb(q, [[sh[0] - 3, sh[1]], el], 6.5, stone(1.05), 5.5); limb(q, [el, fa], 5.5, stone(1.05), 3.6); hand(q, fa[0] - 2, fa[1] - 1, 3.3 - v * 0.1, 1.05); ring(q, [sh[0], sh[1]], el, 0.55, 3); ring(q, el, fa, 0.85, 2); curl(q, (el[0] + fa[0]) / 2 + 1, (el[1] + fa[1]) / 2, 1, 1.9) })
      before(p, q => { limb(q, [[59, 29 + d], [63, 25 + d]], 5, stone(1)); q.poly([[hd[0] - 8, hd[1] - 4], [hd[0] - 3, hd[1] - 9], [hd[0] + 5, hd[1] - 8], [hd[0] + 8, hd[1] - 3], [hd[0] + 8, hd[1]], [hd[0] + 11, hd[1] + 3], [hd[0] + 8, hd[1] + 4], [hd[0] + 8, hd[1] + 8], [hd[0] + 4, hd[1] + 9], [hd[0] - 3, hd[1] + 6]], stone(1)) })
      before(p, q => { for (const [a, b, c, e] of [[3, -6, 6, -14], [-1, -7, -2, -14], [-5, -5, -11, -11], [-6, -1, -12, -3]]) q.poly([[hd[0] + a - 3, hd[1] + b + 2], [hd[0] + a + 3, hd[1] + b], [hd[0] + c, hd[1] + e]], pitch); q.ellipse(hd[0] - 1, hd[1] - 3, 6, 5, pitch) })
      curl(p, hd[0], hd[1] + 3, 1, 2.3); p.line(hd[0] + 3, hd[1] - 6, hd[0] + 7, hd[1] - 4, chalk); p.rect(hd[0] + 6, hd[1] + 6, 2, 1, hex('#8a4a58')); return
    }
    const cx = 52, e = back ? -1 : 1, X = (u: number) => cx + e * u, hy = 22 + d
    const arms = () => {
      const a: Pt = [X(-20), 31 + d + s], b: Pt = [X(-33), 27 + d + s * 2], c: Pt = [X(20), 34 + d], f: Pt = [X(25), 20 + d - s * 2], out = e > 0 ? 3.3 : -0.15
      before(p, q => { limb(q, [[X(-8), 34 + d], a], 6.5, stone(1.05), 5.5); limb(q, [a, b], 5.5, stone(1.05), 3.6); hand(q, b[0] - e * 2, b[1] - 1, out, 1.05); ring(q, [X(-8), 34 + d], a, 0.6, 3); ring(q, a, b, 0.85, 2); if (!back) curl(q, (a[0] + b[0]) / 2, (a[1] + b[1]) / 2, 1, 1.9) })
      before(p, q => { limb(q, [[X(8), 34 + d], c], 6.5, stone(0.9), 5.5); limb(q, [c, f], 5.5, stone(0.9), 4); hand(q, f[0], f[1] - 3, -1.5, 0.95); ring(q, [X(8), 34 + d], c, 0.6, 3); ring(q, c, f, 0.8, 2); if (!back) curl(q, (c[0] + f[0]) / 2, (c[1] + f[1]) / 2, 1, 1.9) })
    }
    const thighs = () => { for (const u of [-1, 1]) { const l = u * s > 0 ? 6 : 0, t = u > 0 ? 0.88 : 1; before(p, q => { const kn: Pt = [cx + u * 8, 59 - l], an: Pt = [cx + u * 7, 71 - l]; limb(q, [[cx + u * 5, 49 + d], kn], 9.5, stone(t), 7.5); limb(q, [kn, an], 7, stone(t), 4.5); q.ellipse(an[0] + u, an[1] + 2, 4.4, 2.6, lit(coal, t)); curl(q, cx + u * 7, 56 - l, u, 3); curl(q, cx + u * 7.5, 65 - l, -u, 2.2) }) } }
    const skirt = () => { before(p, q => { q.poly(back ? [[cx - 8, 44 + d], [cx + 8, 44 + d], [cx + 17 + v, 58], [cx + 11, 57], [cx + 9 + v, 63], [cx + 2, 59], [cx - 2 + v, 64], [cx - 7, 59], [cx - 13 + v, 61], [cx - 17 + v, 55]] : [[cx - 8, 44 + d], [cx + 8, 44 + d], [cx + 18 + v, 56], [cx + 12, 55], [cx + 9 + v, 59], [cx + 3, 52], [cx - 3, 52], [cx - 8 + v, 60], [cx - 12, 55], [cx - 18 + v, 57]], cloth(cx)); const r = back ? cx : X(9); q.poly([[r - 3, 45 + d], [r + 3, 45 + d], [r + 5 + v, 55], [r - 4 + v, 55]], red); q.line(r - 1, 47 + d, r - 2 + v, 54, chalk); q.line(r + 2, 47 + d, r + 3 + v, 53, chalk) }); before(p, q => { q.rect(cx - 8, 42 + d, 17, 4, (x, y) => ((x + y + 90) % 4 < 1 ? pitch : red)); if (!back) q.ellipse(X(-5), 44 + d, 2.8, 2.6, band) }) }
    if (!back) arms()
    thighs()
    before(p, q => { q.poly([[cx - 10, 31 + d], [cx + 10, 31 + d], [cx + 7, 44 + d], [cx - 7, 44 + d]], stone(1)); if (!back) { curl(q, cx - 3, 40 + d, 1, 2); curl(q, cx + 4, 40 + d, -1, 2) } })
    before(p, q => { if (back) q.poly([[cx - 10, 30 + d], [cx + 10, 30 + d], [cx + 7, 43 + d], [cx - 7, 43 + d]], cloth(cx)); else q.poly([[cx - 10, 30 + d], [cx - 5, 29 + d], [cx + 7, 41 + d], [cx, 43 + d], [cx - 10, 36 + d]], dun) })
    if (!back) before(p, q => { q.poly([[cx + 10, 30 + d], [cx + 5, 29 + d], [cx - 7, 41 + d], [cx, 43 + d], [cx + 10, 36 + d]], sand); q.line(cx + 9, 34 + d, cx - 1, 42 + d, umber) })
    skirt(); if (back) arms()
    before(p, q => { q.rect(cx - 2, hy + 6, 5, 4, coal); q.poly([[cx - 8, hy - 4], [cx - 4, hy - 9], [cx + 4, hy - 9], [cx + 8, hy - 4], [cx + 7, hy + 3], [cx + 3, hy + 9], [cx - 3, hy + 9], [cx - 7, hy + 3]], stone(1)) })
    before(p, q => { for (const u of [-1, 1]) for (const [a, b, c, f] of [[3, -6, 4, -14], [6, -4, 11, -10], [7, 0, 12, -3]]) q.poly([[cx + u * (a - 3), hy + b], [cx + u * (a + 2), hy + b + 3], [cx + u * c, hy + f]], pitch); q.poly([[cx - 8, hy - 2], [cx - 5, hy - 9], [cx + 5, hy - 9], [cx + 8, hy - 2], [cx + 3, hy - 4], [cx, hy], [cx - 3, hy - 4]], pitch); if (back) q.ellipse(cx, hy, 8, 9, pitch) })
    if (back) return
    for (const u of [-1, 1]) { curl(p, cx + u * 4, hy + 5, u, 1.7); p.line(cx + u * 2, hy - 6, cx + u * 6, hy - 5, chalk) } p.rect(cx - 1, hy + 7, 3, 1, hex('#8a4a58'))
  }, spark(p, view, step) {
    const s = legs(step), d = sink(step), v = Math.sin(step * 1.57), w = (i: number) => Math.sin(step * 1.57 + i * 1.9) * 2
    if (view === 'side') {
      behind(p, q => { for (const [i, x, y, a, b, t] of [[0, 60, 25, -38, -3, 14], [1, 62, 18, -40, -10, 15], [2, 65, 13, -28, -10, 12], [3, 58, 28, -20, 3, 9], [4, 68, 13, -12, -11, 9]]) tongue(q, x, y + d, a + w(i), b + w(i + 1) * 0.5, t, w(i)) })
      const near: Pt = s > 0 ? [64, 72] : s < 0 ? [20, 67] : [46, 74], far: Pt = s < 0 ? [64, 72] : s > 0 ? [20, 67] : [42, 67]
      behind(p, q => { for (const [i, at] of [near, far].entries()) { tongue(q, at[0], at[1], -16, -4 + w(i) * 0.5, 8, w(i)); tongue(q, at[0] + 2, at[1] - 2, -9, -11, 8, w(i + 1)) } })
      p.rect(69, 18 + d, 4, 2, hex('#fff0a0')); p.rect(71, 18 + d, 2, 2, FLAME); p.set(68, 17 + d, FLAME)
    } else {
      const cx = 52, hy = 22 + d
      behind(p, q => { for (const [i, x, a, b, t] of [[0, -6, -11, -15, 15], [1, 6, 11, -15, 15], [2, 0, 1, -18, 16], [3, -7, -19, -6, 13], [4, 7, 18, -6, 13], [5, -6, -16, 5, 9], [6, 6, 16, 5, 9]]) tongue(q, cx + x, hy, a + w(i), b + Math.abs(w(i)) * 0.8, t, w(i)) })
      if (view === 'back') for (const [i, x, b] of [[0, -4, 15], [1, 4, 15], [2, 0, 18]]) tongue(p, cx + x, hy + 4, x * 1.2 + w(i) * 0.5, -b, 10, w(i) * 0.5)
      behind(p, q => { for (const u of [-1, 1]) { const l = u * s > 0 ? 6 : 0; tongue(q, cx + u * 9, 73 - l, u * 7, -14 + w(u + 1) * 0.5, 9, w(u + 2)); tongue(q, cx + u * 5, 73 - l, -u * 3, -7, 5, w(u)) } })
      if (view === 'front') for (const u of [-1, 1]) { const l = u < 0 ? cx - 6 : cx + 3; p.rect(l, hy, 4, 2, hex('#fff0a0')); p.rect(u < 0 ? l + 2 : l, hy, 2, 2, FLAME); p.set(u < 0 ? l : l + 3, hy - 1, FLAME) }
    }
    for (let i = 0; i < 5; i++) { const t = (chance(i, 5) + step * 0.25) % 1, y = 60 - t * 50; p.set((view === 'side' ? 14 : 18) + chance(i, 2) * (view === 'side' ? 40 : 68) + v, y, i % 2 ? EMBER : FLAME) }
  } },

  /** The siege tower: an old black poplar on two stumps, bent under a crown of yellow leaves on great forked boughs, with a beard of roots, sad ember eyes under a heavy brow, and long arms that end in roots. */
  doran: { w: 120, h: 126, body: 46, paint(p, view, step) {
    const s = legs(step), d = sink(step), back = view === 'back', side = view === 'side', v = Math.sin(step * 1.57), foot = 122
    const wood = hex('#9a7f58'), pale = hex('#c2a878'), dusk = hex('#6b5440'), pit = hex('#3c2e2a'), ember = hex('#d8692c')
    /** Bark with its grain running down and round. */
    const bark = (t = 1, mx = 60): Fill => (x, y) => { const u = x - mx, k = (Math.round(y + (u * u) * 0.035 + Math.sin(x * 0.5) * 1.3) + 180) % 8, c = chance(Math.floor(x / 5), Math.floor((y + u * u * 0.035) / 8)); return lit(k === 0 && c > 0.18 ? dusk : k === 1 && c > 0.4 ? pale : u > 9 ? mix(wood, dusk, 0.45) : u < -11 ? mix(wood, pale, 0.45) : wood, t) }
    const ringed = (t = 1) => (a: number, c: number): RGB => lit((a + c * 2.5 + 90) % 6 < 1.2 ? dusk : c < -0.45 ? pale : c > 0.5 ? mix(wood, dusk, 0.7) : wood, t)
    const bough = (q: Pixels, at: Pt[], a: number, b: number, t = 1) => tube(q, at, k => a + (b - a) * k, ringed(t))
    const roots = (q: Pixels, x: number, y: number, tips: Pt[], t = 1) => { for (const [i, [a, b]] of tips.entries()) { rope(q, [[x, y], [x + a * 0.8 + (i % 2 ? 1 : -1), y + b * 0.45], [x + a, y + b]], 4.6, 1.8, lit(i % 2 ? wood : pale, t)); q.ellipse(x + a * 0.85, y + b * 0.5, 2.3, 2.3, lit(wood, t)) } }
    const beard = (q: Pixels, x: number, y: number, n: number, gap: number) => { for (let i = 0; i < n; i++) { const l = 11 + chance(i, 4) * 12 - Math.abs(i - n / 2) * 0.8; rope(q, [[x + i * gap, y], [x + i * gap + (i % 2 ? 1 : -1), y + l * 0.5], [x + i * gap + v * 1.2, y + l]], 3.2, 0.9, i % 2 ? wood : pale) } }
    const stump = (x: number, l: number, t: number) => before(p, q => { q.poly([[x - 9, 98], [x + 9, 98], [x + 11, foot - 6 - l], [x + 16, foot - l], [x - 16, foot - l], [x - 11, foot - 6 - l]], bark(t, x)); for (const u of [-12, -4, 5, 12]) q.ellipse(x + u, foot - 2 - l, 4.4, 2.8, lit(u % 2 ? wood : pale, t)) })
    if (side) {
      const cx = 52, hy = 60 + d
      before(p, q => leaves(q, [[32, 38, 18, 13], [50, 42, 16, 11], [78, 36, 18, 13], [24, 24, 14, 12]], step))
      before(p, q => { bough(q, [[cx + 4, 60 + d], [cx - 6, 44], [cx - 18, 30]], 11, 5, 0.85); bough(q, [[cx + 10, 58 + d], [cx + 18, 42], [cx + 27, 28]], 13, 6); bough(q, [[cx + 15, 46], [cx + 12, 34], [cx + 6, 24]], 7, 4) })
      before(p, q => leaves(q, [[42, 14, 20, 11], [66, 12, 22, 10], [88, 22, 16, 12], [20, 30, 12, 9]], step))
      // The far arm.
      before(p, q => { const x = cx + 30 - s * 3; bough(q, [[cx + 10, 68 + d], [cx + 24, 76], [x, 92]], 10, 7, 0.72); roots(q, x, 92, [[-5, 16], [0, 22], [6, 18], [11, 9]], 0.72) })
      stump(cx - 1 - s * 8, s < 0 ? 3 : 0, 0.75); stump(cx + 1 + s * 8, s > 0 ? 3 : 0, 1)
      before(p, q => { q.poly([[cx - 12, 58 + d], [cx + 10, 58 + d], [cx + 15, 74 + d], [cx + 13, 97], [cx - 15, 97], [cx - 19, 82 + d]], bark(1, cx)); for (const [x, y] of [[-17, 74], [-18, 84], [-16, 94]]) q.poly([[cx + x + 2, y + d - 3], [cx + x - 7, y + d - 6], [cx + x + 1, y + d + 3]], dusk) })
      p.poly([[cx - 15, 95], [cx + 13, 95], [cx + 9 + s * 4, 104], [cx - 10 + s * 4, 104]], bark(1, cx))
      before(p, q => beard(q, cx + 8, hy + 8, 7, 3.3))
      before(p, q => q.poly([[cx - 12, hy - 4], [cx - 4, hy - 11], [cx + 10, hy - 11], [cx + 24, hy - 7], [cx + 29, hy - 2], [cx + 31, hy + 4], [cx + 28, hy + 11], [cx + 14, hy + 12], [cx, hy + 10]], bark(1.08, cx + 8)))
      p.poly([[cx + 13, hy - 2], [cx + 27, hy - 2], [cx + 24, hy + 3], [cx + 16, hy + 3]], pit); p.rect(cx + 20, hy - 1, 4, 3, ember); p.rect(cx + 21, hy - 1, 2, 2, FLAME); p.line(cx + 12, hy - 4, cx + 28, hy - 2, pale, 2); p.line(cx + 14, hy + 9, cx + 25, hy + 10, pit)
      before(p, q => bough(q, [[cx + 26, hy + 1], [cx + 31, hy + 3], [cx + 34, hy + 8], [cx + 33, hy + 14]], 8, 3, 1.05))
      before(p, q => { const x = cx + 15 + s * 4; bough(q, [[cx - 6, 64 + d], [cx - 2, 78 + d], [cx + 6, 86], [x, 97]], 13, 7); roots(q, x, 97, [[-7, 15], [-1, 21], [6, 19], [11, 10]]) })
      return
    }
    const cx = 60, e = back ? -1 : 1, X = (u: number) => cx + e * u, at = (pts: Pt[]): Pt[] => pts.map(([x, y]) => [X(x), y]), hy = 58 + d
    const crownBack = () => before(p, q => leaves(q, [[X(-30), 32, 18, 13], [X(32), 34, 19, 15], [X(0), 29, 20, 15], [X(43), 46, 13, 11]], step))
    const crownTop = () => before(p, q => leaves(q, [[X(-36), 24, 13, 11], [X(-20), 13, 18, 9], [X(6), 11, 20, 8], [X(28), 16, 18, 11], [X(42), 29, 12, 11]], step))
    const boughs = () => before(p, q => { bough(q, at([[-4, 56 + d], [-12, 42], [-19, 26]]), 17, 9); bough(q, at([[-14, 38], [-25, 34], [-32, 28]]), 6, 3); bough(q, at([[5, 56 + d], [12, 38], [21, 21]]), 19, 9); bough(q, at([[15, 36], [28, 36], [36, 30]]), 7, 3) })
    const right = () => before(p, q => { const x = X(-38), y = 86 + s * 2; bough(q, at([[-12, 61 + d], [-27, 63 + d], [-34, 74 + d], [-38, y]]), 12, 7); roots(q, x, y, [[-9 * e, 18], [-4 * e, 27], [4 * e, 25], [10 * e, 15]]) })
    const left = () => before(p, q => { const y = 88 - s * 2; bough(q, at([[12, 58 + d], [28, 58 + d], [37, 70 + d], [34, y]]), 13, 9, 0.9); roots(q, X(34), y, back ? [[-6, 13], [0, 17], [6, 12]] : [[-14, 2], [-15, 8], [-9, 13], [-2, 15]], 0.95) })
    crownBack()
    if (back) { right(); left() }
    for (const u of [-1, 1]) stump(cx + u * 13, u * s > 0 ? 4 : 0, u > 0 ? 0.85 : 1)
    before(p, q => { for (const y of [70, 80, 90]) q.poly(at([[14, y + d], [27, y - 7 + d], [15, y + 6 + d]]), dusk) })
    before(p, q => { q.poly([[cx - 15, 60 + d], [cx + 15, 60 + d], [cx + 17, 80 + d], [cx + 19, 98], [cx - 19, 98], [cx - 17, 80 + d]], bark(1)) })
    p.poly([[cx - 18, 96], [cx + 18, 96], [cx + 20, 103], [cx + 5, 108], [cx - 5, 108], [cx - 20, 103]], bark(1))
    rope(p, [[cx - 12, 74 + d], [cx + 2, 82 + d], [cx + 8, 94], [cx + 4, 107]], 1.8, 1.4, pit); rope(p, [[cx - 13, 74 + d], [cx + 1, 82 + d], [cx + 7, 94]], 1, 1, pale)
    if (back) {
      crownBack(); boughs(); before(p, q => q.ellipse(cx, hy + 3, 18, 13, bark())); before(p, q => { q.ellipse(cx + 3, hy + 4, 4, 5, dusk); q.ellipse(cx + 3, hy + 4, 2, 3, pit) }); crownTop(); return
    }
    boughs(); crownTop(); right()
    // A third little branch of a hand, held before the chest.
    before(p, q => { const x = X(8), y = 86 + d + v; bough(q, at([[22, 74 + d], [15, 79 + d], [8, 86 + d + v]]), 6, 4, 1.05); for (const [a, b] of [[-8, -2], [-8, 4], [-3, 8]]) rope(q, [[x, y], [x + a * 0.7, y + b * 0.3], [x + a, y + b]], 2.6, 1.2, pale) })
    left()
    before(p, q => beard(q, cx - 14, hy + 9, 9, 3.4))
    before(p, q => q.poly([[cx - 20, hy - 3], [cx - 13, hy - 9], [cx - 3, hy - 8], [cx, hy - 5], [cx + 4, hy - 8], [cx + 14, hy - 9], [cx + 20, hy - 3], [cx + 18, hy + 7], [cx + 11, hy + 13], [cx - 11, hy + 13], [cx - 18, hy + 7]], bark(1.08)))
    for (const u of [-1, 1]) { p.poly(on(cx, u, [[4, hy + 1], [15, hy - 2], [15, hy + 3], [6, hy + 5]]), pit); p.rect(u < 0 ? cx - 11 : cx + 8, hy + 1, 4, 3, ember); p.rect(u < 0 ? cx - 10 : cx + 8, hy + 1, 2, 2, FLAME); p.line(cx + u * 3, hy, cx + u * 17, hy - 4, pale, 2) }
    before(p, q => q.poly([[cx - 3, hy - 3], [cx + 3, hy - 3], [cx + 5, hy + 8], [cx + 1, hy + 14], [cx - 4, hy + 9]], x => (x < cx ? pale : wood))); p.line(cx - 11, hy + 11, cx - 5, hy + 10, pit); p.line(cx + 6, hy + 10, cx + 11, hy + 11, pit)
  } },
} satisfies Record<string, Beast>
