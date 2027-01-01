import { type Fill, hex, lit, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, INK, legs, sink, WHITE } from './tools.ts'

type Pt = [number, number]
/** Three tones of one thing: in the light, as it is, and in the shade. */
type Tones = [hi: RGB, f: RGB, lo: RGB]
const tones = (hi: string, f: string, lo: string): Tones => [hex(hi), hex(f), hex(lo)]
const dim = (t: Tones, k: number): Tones => [lit(t[0], k), lit(t[1], k), lit(t[2], k)]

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
/** A smooth way through the points, in steps of about a pixel. */
const curve = (at: Pt[], pace = 1): Pt[] => {
  const out: Pt[] = []
  for (let i = 0; i + 1 < at.length; i++) {
    const a = at[Math.max(0, i - 1)], b = at[i], c = at[i + 1], d = at[Math.min(at.length - 1, i + 2)], fine = Math.max(2, Math.ceil(Math.hypot(c[0] - b[0], c[1] - b[1]) / pace))
    for (let k = 0; k < fine; k++) { const t = k / fine, f = (j: 0 | 1) => 0.5 * (2 * b[j] + (c[j] - a[j]) * t + (2 * a[j] - 5 * b[j] + 4 * c[j] - d[j]) * t * t + (3 * b[j] - a[j] - 3 * c[j] + d[j]) * t * t * t); out.push([f(0), f(1)]) }
  }
  out.push(at[at.length - 1])
  return out
}
/** A ribbon along a curve, as wide at each place as `wide` says; `f` colors it by where across it (-1 to 1) and how far along (0 to 1). */
const band = (p: Pixels, at: Pt[], wide: (t: number) => number, f: (v: number, t: number) => RGB | null) => {
  const c = curve(at)
  for (let i = 0; i + 1 < c.length; i++) {
    const t = i / (c.length - 1), [x, y] = c[i], [x1, y1] = c[i + 1], l = Math.hypot(x1 - x, y1 - y) || 1, nx = -(y1 - y) / l, ny = (x1 - x) / l, r = Math.max(0.5, wide(t) / 2)
    for (let k = 0; k < l; k += 0.5) for (let v = -r; v <= r; v += 0.4) { const g = f(v / r, t); if (g) p.set(x + ((x1 - x) * k) / l + nx * v, y + ((y1 - y) * k) / l + ny * v, g) }
  }
}
/** Lightning from one place to another, by sharp turns that change with the step; it may fork. */
const jag = (p: Pixels, [x0, y0]: Pt, [x1, y1]: Pt, seed: number, wide: number, edge: RGB, core: RGB) => {
  const n = Math.max(2, Math.round(Math.hypot(x1 - x0, y1 - y0) / 5)), l = Math.hypot(x1 - x0, y1 - y0) || 1, at: Pt[] = []
  for (let i = 0; i <= n; i++) { const k = i === 0 || i === n ? 0 : Math.sin(i * 2.9 + seed * 2.3) * 3, t = i / n; at.push([x0 + (x1 - x0) * t - ((y1 - y0) / l) * k, y0 + (y1 - y0) * t + ((x1 - x0) / l) * k]) }
  for (const [f, w] of [[edge, wide], [core, 1]] as [RGB, number][]) for (let i = 0; i < n; i++) p.line(at[i][0], at[i][1], at[i + 1][0], at[i + 1][1], f, w)
  const m = at[n >> 1]; p.line(m[0], m[1], m[0] + (x1 > x0 ? 3 : -3), m[1] + (seed % 2 ? 4 : -4), edge)
}
const shade = (x: number, w: number, [hi, f, lo]: Tones): Fill => u => (u < x + w * 0.24 ? hi : u >= x + w * 0.68 ? lo : f)
const round = (x: number, y: number, rx: number, ry: number, [hi, f, lo]: Tones): Fill => (u, v) => { const k = ((u - x) / rx) * 0.5 + ((v - y) / ry) * 0.8; return k < -0.4 ? hi : k > 0.42 ? lo : f }

/** A loose leaf on the air, covered in writing, turned so far. */
const sheet = (p: Pixels, x: number, y: number, a: number, k = 1) => before(p, q => {
  const c = Math.cos(a), s = Math.sin(a), P = (u: number, v: number): Pt => [x + (u * c - v * s) * k, y + (u * s + v * c) * k], dark = hex('#9a6f45')
  q.poly([P(-5, -6.5), P(5, -6.5), P(5, 6.5), P(-5, 6.5)], (u, v) => ((u - x) * s - (v - y) * c < -3 ? hex('#cfae82') : hex('#ecd5ab')))
  for (const v of [-4, -1.5, 1, 3.5]) { const [u0, v0] = P(-3.4, v), [u1, v1] = P(v > 3 ? 1 : 3.4, v), n = 7; for (let i = 0; i < n; i++) if (i % 4 !== 2) q.set(u0 + ((u1 - u0) * i) / (n - 1), v0 + ((v1 - v0) * i) / (n - 1), dark) }
})

/** One of the drowned soldiers on his leash: a crested helm, two hollow eyes, a spear, and nothing below the waist but mist. */
const soldier = (p: Pixels, x: number, y: number, step: number, view: 'front' | 'side' | 'back') => {
  const pale = hex('#c8fff0'), mint = hex('#6fe8cf'), teal = hex('#2fa9a2'), deep = hex('#176a78'), w = step % 2
  p.line(x + 8, y - 13 + w, x + 8, y + 17, teal); p.rect(x + 7, y - 15 + w, 3, 3, pale); p.set(x + 8, y - 17 + w, pale)
  p.poly([[x - 5, y + 1], [x + 5, y + 1], [x + 4, y + 11], [x + 5, y + 19 - w], [x + 2, y + 14], [x, y + 20 + w], [x - 2, y + 14], [x - 5, y + 18 + w], [x - 4, y + 10]], (u, v) => (v > y + 11 && (u + v + step) % 3 === 0 ? null : u < x - 2 ? mint : u > x + 2 ? deep : teal))
  for (const v of [4, 7]) p.rect(x - 3, y + v, 6, 1, deep)
  p.line(x + 4, y + 3, x + 8, y + 5 + w, mint, 2); p.ellipse(x - 6, y + 6 - w, 3.6, 4.6, mint); p.ellipse(x - 6, y + 6 - w, 2, 3, teal); p.set(x - 7, y + 5 - w, pale)
  p.rect(x - 4, y - 7, 8, 8, mint); p.rect(x + 2, y - 7, 2, 8, teal); p.rect(x - 3, y - 8, 6, 1, pale)
  if (view === 'side') { p.rect(x - 6, y - 11, 9, 3, pale); p.rect(x - 7, y - 9, 2, 8, pale); p.rect(x + 1, y - 4, 2, 2, INK); p.rect(x + 2, y - 1, 2, 2, deep) }
  else { p.rect(x - 4, y - 12, 8, 2, pale); p.rect(x - 1, y - 10, 2, 2, mint); p.rect(x - 2, y - 14, 4, 2, pale); if (view === 'back') p.rect(x - 1, y - 9, 2, 10, pale); else { p.rect(x - 3, y - 4, 2, 2, INK); p.rect(x + 1, y - 4, 2, 2, INK); p.rect(x - 1, y - 4, 1, 5, deep) } }
}

/** Reality Fracture: everyone is who they might have been. */
export const REALITYFRACTURE = {
  /** The healer who never failed: lilac skin, dark hair streaming to one side, a gold circlet and great curled earrings; a white gown with gold lapels and points at the collar, parted over one leg; a winged golden staff in one hand, and the other held flat against the veil of light that keeps one very cross rat out. */
  lilianaTheFaultless: { w: 104, h: 78, body: 48, glow: 0.12, paint(p, view, step) {
    const s = legs(step), d = sink(step), side = view === 'side', back = view === 'back', e = back ? -1 : 1, foot = 75, cx = 50, w = [0, 1.5, 0, -1.5][step % 4], X = (u: number) => cx + e * u, at = (...a: Pt[]): Pt[] => a.map(([u, v]) => [X(u), v + d])
    const skin = hex('#cfc6f0'), shadow = hex('#9c8fd0'), night = hex('#3a2560'), sheen = hex('#6d4aa6'), dusk = hex('#241640'), white = hex('#f4f2fc'), pearl = hex('#cbc8ea'), grey = hex('#9d97cc'), gold = hex('#dba344'), bright = hex('#ffdf8c'), bronze = hex('#94602a'), teal = hex('#7fe0d8'), rose = hex('#f07fb8')
    const cloth: Fill = (x, y) => { const k = (x * 1.2 + Math.sin(y * 0.14) * 2.5 + 104) % 9; return k < 1.6 ? grey : k < 3.8 ? pearl : white }
    const arm = (q: Pixels, pts: Pt[], t: number) => { limb(q, pts, 5, lit(white, t), 3.8); const [a, b] = pts.slice(-2); for (const k of [0.25, 0.5, 0.75]) q.rect(a[0] + (b[0] - a[0]) * k - 1, a[1] + (b[1] - a[1]) * k - 1, 2, 2, lit(grey, t)) }
    const staff = (q: Pixels, x: number, lean: number) => {
      const top = 21 + d * 0.5, g = (pts: Pt[], f: Fill) => q.poly(pts.map(([u, v]) => [x + lean + u, top + v] as Pt), f)
      bar(q, [x + lean, top], [x, foot - 1], 2.6, (u, v) => (v % 9 < 1 ? gold : u < x + lean * 0.5 ? hex('#b9c4f2') : hex('#7c86c8')))
      for (const k of [-1, 1]) { g([[k * 1, 0], [k * 6, -3], [k * 8, -9], [k * 5, -7], [k * 6.5, -14], [k * 3, -10], [k * 1, -4]], k < 0 ? bright : gold) }
      q.ellipse(x + lean, top - 12, 4.5, 5.5, gold); q.ellipse(x + lean, top - 12, 3.2, 4.2, (u, v) => ((u + v) % 3 < 1 ? rose : (u + v) % 3 < 2 ? teal : hex('#a88cf0'))); q.rect(x + lean - 2, top - 1, 4, 3, bronze); q.rect(x + lean - 2, top - 1, 2, 2, bright)
    }
    const hair = (q: Pixels, pts: Pt[], wide: number) => band(q, pts, t => wide * (1 - t) ** 0.7 + 0.8, v => (v * -e > 0.35 ? sheen : v * -e < -0.45 ? dusk : night))
    // What the magic leaves on the air behind her.
    for (const [v, f, g] of [[40, '#b45ac8', '#e88ad8'], [49, '#4aa9a8', '#8fe8dc']] as [number, string, string][]) band(p, at([-6, v], [-17, v - 4 + w], [-28, v + 2 - w], [-42, v - 5 + w]), t => 5 * Math.sin((t * 0.85 + 0.15) * Math.PI) + 0.8, k => (k < -0.2 ? hex(g) : hex(f)))
    if (!back) before(p, q => { hair(q, at([-3, 14], [-11, 10 + w * 0.4], [-17, 13 - w], [-23, 8 + w]), 8); hair(q, at([-3, 18], [-11, 18], [-17, 21 + w], [-25, 17 - w]), 8); hair(q, at([-4, 22], [-10, 25 - w * 0.5], [-16, 26 + w], [-22, 30 - w]), 7) })
    const skirt = (l: number, r: number) => before(p, q => q.poly([[X(-5), 44 + d], [X(5), 44 + d], [X(r * 0.6 + w * 0.5), 56], [X(r + w), foot - 4], [X(r * 0.7 + w), foot], [X(0), foot - 2], [X(l * 0.7 + w), foot], [X(l + w), foot - 4], [X(l * 0.6 + w * 0.5), 56]], cloth))
    const shoe = (q: Pixels, x: number, up: number) => { limb(q, [[X(0), 50 + d], [x, foot - 4 - up]], 5, skin, 4); q.rect(x - 2, foot - 3 - up, side ? 6 : 5, 3, white); q.rect(x - 2, foot - 1 - up, side ? 6 : 5, 1, gold) }
    if (side) {
      before(p, q => { arm(q, at([2, 33], [12, 34], [22, 30 - s * 0.5]), 0.86); q.rect(cx + 23, 25 + d, 3, 6, shadow) })
      skirt(-20, 13); before(p, q => shoe(q, cx + 4 + s * 5, s > 0 ? 2 : 0))
      before(p, q => { q.poly(at([-5, 44], [4, 44], [5, 58], [-2 - s, foot - 2], [-14, foot], [-20 + w, foot - 4], [-10, 55]), cloth); band(q, at([4, 45], [4, 56], [-2 - s * 2, foot - 2 - d]), () => 3, v => (v > 0 ? bronze : gold)) })
      before(p, q => { q.poly(at([-5, 30], [4, 30], [7, 36], [4, 46], [-5, 46], [-6, 37]), cloth); q.poly(at([3, 31], [6, 36], [4, 45], [1, 45], [2, 37]), gold); q.rect(cx - 5, 44 + d, 10, 3, gold); q.rect(cx - 5, 46 + d, 10, 1, bronze) })
      before(p, q => { q.poly(at([-4, 31], [-11, 22], [-1, 29]), white); q.rect(cx - 1, 26 + d, 4, 5, shadow) })
      before(p, q => {
        const x = cx + 1, y = 13 + d; q.poly([[x - 4, y], [x + 6, y], [x + 6, y + 6], [x + 9, y + 10], [x + 7, y + 11], [x + 7, y + 14], [x + 4, y + 17], [x - 1, y + 16], [x - 5, y + 11]], u => (u < x ? shadow : skin))
        q.rect(x + 3, y + 7, 3, 3, WHITE); q.rect(x + 4, y + 7, 2, 3, hex('#8a3fc0')); q.rect(x + 5, y + 8, 1, 2, INK); q.rect(x + 2, y + 6, 4, 1, INK); q.line(x + 2, y + 4, x + 6, y + 3, night); q.rect(x + 5, y + 13, 3, 1, hex('#b0387c'))
      })
      before(p, q => q.poly(at([6, 13], [4, 10], [-2, 9], [-8, 12], [-10, 19], [-7, 27], [-3, 25], [-1, 18], [3, 17]), (x, y) => ((x + y * 2 + 90) % 9 < 1.5 ? sheen : night)))
      before(p, q => { q.poly(at([-3, 11], [5, 12], [7, 8], [9, 15], [7, 16], [-3, 14]), gold); q.rect(cx + 5, 13 + d, 2, 2, bright); q.ellipse(cx - 1, 24 + d, 3.4, 3.8, gold); q.ellipse(cx - 1, 24 + d, 1.6, 1.9, shadow); q.set(cx - 3, 22 + d, bright) })
      before(p, q => staff(q, cx - 23 - s * 2, -4)); before(p, q => { const h: Pt = [cx - 25 - s, 41 + d]; arm(q, [[cx - 2, 33 + d], [cx - 13, 41 + d], h], 1); q.ellipse(h[0], h[1], 2.7, 2.7, skin); q.rect(h[0] - 1, h[1], 3, 1, shadow) })
    } else {
      if (back) before(p, q => staff(q, X(-29), 3))
      skirt(-19, 20)
      if (!back) {
        before(p, q => { q.poly(at([-1, 45], [2, 45], [9, foot - d - 1], [-9, foot - d - 1]), hex('#8478bc')); shoe(q, cx - 3 - (s < 0 ? 1 : 0), s > 0 ? 2 : 0); shoe(q, cx + 4, s < 0 ? 2 : 0) })
        before(p, q => { q.poly(at([-5, 44], [0, 45], [-7, 57], [-12 + w, foot - 1], [-20 + w, foot - 4], [-11, 56]), cloth); q.poly(at([5, 44], [0, 45], [7, 57], [12 + w, foot - 1], [21 + w, foot - 4], [12, 56]), cloth) })
        band(p, at([0, 45], [-5, 55], [-11 + w, foot - 2 - d]), t => 2.5 + t * 2, v => (v > 0.1 ? bright : v < -0.6 ? bronze : gold)); band(p, at([0, 45], [6, 55], [13 + w, foot - 2 - d]), t => 2.5 + t * 2.5, v => (v > 0.1 ? gold : v < -0.5 ? bronze : bright))
      } else band(p, at([-19 + w, foot - 4 - d], [-9, foot - 1 - d], [9, foot - 1 - d], [20 + w, foot - 4 - d]), () => 2, () => gold)
      before(p, q => { q.poly(at([-7, 30], [7, 30], [5, 39], [6, 46], [-6, 46], [-5, 39]), cloth) })
      if (!back) { p.poly(at([-7, 31], [-3, 31], [1, 38], [0, 45], [-5, 44], [-3, 38]), gold); p.poly(at([7, 31], [3, 31], [0, 38], [1, 45], [5, 44], [4, 38]), bronze); p.poly(at([-3, 31], [3, 31], [1, 36], [-1, 36]), skin); for (const k of [-1, 1]) { p.line(X(k * 4), 33 + d, X(k * 2), 37 + d, k < 0 ? teal : rose); p.line(X(k * 3), 39 + d, X(k * 3), 43 + d, k < 0 ? rose : teal) } p.ellipse(cx, 38 + d, 2, 2, INK); p.set(cx - 1, 37 + d, bright) }
      before(p, q => { q.rect(cx - 6, 44 + d, 12, 3, gold); q.rect(cx - 6, 46 + d, 12, 1, bronze); if (!back) q.rect(cx - 2, 44 + d, 4, 3, bright) })
      const ward = (q: Pixels) => { arm(q, at([7, 33], [15, 32], [25, 28 - s * 0.5]), back ? 1 : 0.94); const x = X(27), y = 26 + d - s * 0.5; q.rect(x - 2, y - 2, 4, 5, skin); for (const k of [-2, 0, 2]) q.rect(x + k * 0.9 - 0.5, y - 5, 1, 4, skin); q.rect(x - 1, y, 2, 1, shadow) }
      before(p, ward)
      before(p, q => { q.poly(at([-5, 31], [-13, 21], [-10, 32], [-6, 35]), white); q.poly(at([5, 31], [13, 21], [10, 32], [6, 35]), pearl) }); for (const k of [-1, 1]) p.line(X(k * 12), 23 + d, X(k * 9), 31 + d, k < 0 ? teal : rose)
      if (back) {
        before(p, q => { hair(q, at([-3, 14], [-11, 10 + w * 0.4], [-17, 13 - w], [-23, 8 + w]), 8); hair(q, at([-3, 18], [-11, 18], [-17, 21 + w], [-25, 17 - w]), 8); hair(q, at([-2, 24], [-10, 26 - w * 0.5], [-16, 27 + w], [-22, 31 - w]), 8); q.poly(at([-8, 15], [-4, 10], [4, 10], [8, 15], [8, 24], [4, 30], [-5, 31], [-8, 25]), (x, y) => ((x + (y - 20) * 0.9 * -e + 90) % 6 < 1.4 ? sheen : night)) })
        before(p, q => { q.rect(cx - 7, 15 + d, 14, 2, gold); q.rect(cx - 7, 15 + d, 5, 1, bright) })
      } else {
        before(p, q => q.rect(cx - 2, 27 + d, 4, 5, shadow))
        before(p, q => {
          const x = cx, y = 13 + d; q.poly([[x - 7, y], [x + 7, y], [x + 7, y + 8], [x + 5, y + 13], [x + 2, y + 16], [x - 2, y + 16], [x - 5, y + 13], [x - 7, y + 8]], u => (u > x + 3 ? shadow : skin))
          for (const k of [-1, 1]) { const l = k < 0 ? x - 5 : x + 2; q.rect(l, y + 7, 3, 3, WHITE); q.rect(l + 1, y + 7, 2, 3, hex('#8a3fc0')); q.rect(l + 2, y + 8, 1, 2, INK); q.rect(l, y + 6, 3, 1, INK); q.set(k < 0 ? l - 1 : l + 3, y + 6, INK); q.line(l - (k < 0 ? 1 : 0), y + 4, l + 2 + (k > 0 ? 1 : 0), y + 4, night) }
          q.rect(x, y + 10, 1, 2, shadow); q.rect(x - 2, y + 13, 5, 1, hex('#b0387c')); q.set(x + 3, y + 12, hex('#b0387c'))
        })
        before(p, q => q.poly(at([-9, 20], [-8, 13], [-4, 9], [4, 9], [8, 13], [9, 19], [6, 17], [3, 14], [-3, 14], [-6, 18]), (x, y) => ((x + y + 90) % 7 < 1.5 ? sheen : night)))
        before(p, q => { q.poly(at([-8, 15], [-4, 16], [0, 19], [4, 16], [8, 15], [8, 13], [3, 13], [0, 10], [-3, 13], [-8, 13]), (u, v) => (u < cx ? bright : v > 16 + d ? bronze : gold)); q.rect(cx - 1, 14 + d, 2, 2, teal) })
        before(p, q => { for (const k of [-1, 1]) { const x = cx + k * 9; q.ellipse(x, 26 + d, 3.5, 4.5, k < 0 ? bright : gold); q.ellipse(x - k * 0.8, 25.5 + d, 1.9, 2.6, night); q.rect(x - 1, 21 + d, 2, 2, bronze); q.rect(x - 1, 25 + d, 2, 2, bronze) } })
        before(p, q => staff(q, cx - 29, -3))
      }
      before(p, q => { const h: Pt = [X(-30), 39 + d]; arm(q, [[X(-7), 33 + d], [X(-18), 38 + d], h], back ? 0.94 : 1); q.ellipse(h[0], h[1], 2.7, 2.7, skin); q.rect(h[0] - 1, h[1], 3, 1, shadow) })
    }
    // The rat, which is not to come any nearer.
    const rx = X(41), hop = step % 2, fur = hex('#4a3f58'), t = e * (hop ? 1 : 0)
    before(p, q => { q.ellipse(rx + e, foot - 3 - hop, 4, 3.4, ball(fur, rx, foot - 3, 4, 3.4)); q.ellipse(rx - e * 3, foot - 3 - hop, 2.4, 2, fur); q.rect(rx - e * 2 - 1, foot - 7 - hop, 2, 2, hex('#b77f93')); q.rect(rx - 2 + t, foot - 1, 1, 1, fur); q.rect(rx + 2 - t, foot - 1, 1, 1, fur); q.set(rx - e * 3.6, foot - 4 - hop, hex('#ff6a5a')) })
    p.line(rx + e * 5, foot - 2 - hop, rx + e * 7, foot - 5 + hop, hex('#b77f93'))
  }, spark(p, view, step) {
    const d = sink(step), e = view === 'back' ? -1 : 1, X = (u: number) => 50 + e * u, tint = ['#8ff0e2', '#b79cff', '#f29be0', '#9fd0ff'].map(hex)
    // The veil, bowed outward, its colors running along it, and the blow it stops.
    for (let y = 8; y < 70; y++) { const k = 1 - ((y - 38) / 32) ** 2, out = 21 + 14 * Math.sqrt(Math.max(0, k)), deep = 11 * k; for (let u = out - deep; u < out; u++) { const x = Math.floor(X(u)), t = (u - out + deep) / deep; if ((x + y) % 2 === 0 && (t > 0.55 || (x + y * 3 + step * 2) % 4 === 0)) p.set(x, y + d, tint[Math.floor((y + u * 0.8) / 9 + step) % 4]) } }
    band(p, [[X(22), 6 + d], [X(30), 15 + d], [X(34), 28 + d], [X(35), 42 + d], [X(32), 58 + d], [X(25), 68 + d]], t => 1 + Math.sin(t * Math.PI) * 2, (v, t) => { const c = tint[Math.floor(t * 7 + step) % 4]; return v * e < -0.5 ? WHITE : v * e > 0.45 ? (Math.floor(t * 34 + step) % 3 ? lit(c, 0.72) : null) : c })
    const y = 47 + d, pink = hex('#ff5fae'); for (const [u, v] of [[9, -6], [13, 0], [9, 6]]) p.line(X(36), y + v * 0.3, X(34 + u), y + v, pink); p.rect(X(36) - 1, y - 2, 3, 5, WHITE); p.rect(X(36) - 2, y - 1, 5, 3, hex('#ffc4e4'))
  } },

  /** A man of dark iron who has come to fight: a smooth helmet of a head with Karn's own stern face, shoulders in three layers of plate, banded arms and legs, a blue rune alight on his chest, one fist up by his chin and the other low. */
  karnArgentDefender: { w: 88, h: 88, body: 50, glow: 0.05, paint(p, view, step) {
    const s = legs(step), d = sink(step), side = view === 'side', back = view === 'back', e = back ? -1 : 1, cx = 44, foot = 85, X = (u: number) => cx + e * u, at = (...a: Pt[]): Pt[] => a.map(([u, v]) => [X(u), v + d])
    const iron = tones('#8098bc', '#424b66', '#25293c'), umber = tones('#8d8296', '#564c60', '#2e2838'), dark = hex('#181a28'), cyan = hex('#5fd0f2'), sea = hex('#4f9fa4'), pale = hex('#cfe6f4')
    const plate = (x: number, y: number, rx: number, ry: number, t: Tones = iron): Fill => { const f = round(x, y, rx, ry, t) as (u: number, v: number) => RGB; return (u, v) => (((u - x) / rx) ** 2 + ((v - y) / ry) ** 2 > 0.72 && u > x && v < y + ry * 0.5 ? sea : f(u, v)) }
    const leg = (q: Pixels, hip: Pt, knee: Pt, ankle: Pt, k: number, toe: number) => {
      const t = dim(iron, k), m = dim(umber, k)
      bar(q, hip, knee, 13, shade((hip[0] + knee[0]) / 2 - 7, 14, t), 11); for (const r of [0.35, 0.65]) { const x = hip[0] + (knee[0] - hip[0]) * r, y = hip[1] + (knee[1] - hip[1]) * r; q.line(x - 5, y + 1, x, y + 2, dark); q.line(x, y + 2, x + 5, y + 1, dark) }
      bar(q, knee, ankle, 11, shade((knee[0] + ankle[0]) / 2 - 6, 12, m), 10.5); for (const r of [0.45, 0.75]) { const x = knee[0] + (ankle[0] - knee[0]) * r, y = knee[1] + (ankle[1] - knee[1]) * r; q.line(x - 5, y, x + 4, y + 1, dark); q.line(x - 4, y + 1, x - 1, y + 1, t[0]) }
      q.ellipse(knee[0], knee[1], 6.6, 5.4, plate(knee[0], knee[1], 6.6, 5.4, t)); q.line(knee[0] - 4, knee[1] + 2, knee[0] + 4, knee[1] + 2, dark)
      const l = ankle[0] - 6 + Math.min(0, toe), r = ankle[0] + 6 + Math.max(0, toe); q.poly([[l, ankle[1] + 6], [l + 1, ankle[1] + 1], [r - 3, ankle[1]], [r, ankle[1] + 4], [r, ankle[1] + 6]], shade(l, r - l, t)); q.rect(l + 2, ankle[1] + 3, r - l - 4, 1, dark)
    }
    const arm = (q: Pixels, a: Pt, b: Pt, c: Pt, k: number) => {
      const t = dim(iron, k), m = dim(umber, k); limb(q, [a, b], 8, shade((a[0] + b[0]) / 2 - 4, 8, m)); bar(q, b, c, 11, shade((b[0] + c[0]) / 2 - 5.5, 11, t), 9)
      const n = Math.hypot(c[0] - b[0], c[1] - b[1]), ux = (c[0] - b[0]) / n, uy = (c[1] - b[1]) / n; for (const r of [0.3, 0.65]) q.line(b[0] + ux * n * r - uy * 4.5, b[1] + uy * n * r + ux * 4.5, b[0] + ux * n * r + uy * 4.5, b[1] + uy * n * r - ux * 4.5, dark); q.ellipse(b[0], b[1], 5, 4.4, plate(b[0], b[1], 5, 4.4, t))
    }
    const fist = (q: Pixels, x: number, y: number, k: number, up: boolean) => { q.ellipse(x, y, 6, 5.6, round(x, y, 6, 5.6, dim(iron, k))); for (const u of [-3, 0, 3]) { q.rect(x + u, up ? y - 4 : y, 1, 5, dark); q.rect(x + u - 1, up ? y - 4 : y + 3, 1, 1, lit(pale, k)) } q.line(x - 4, y + (up ? 1 : -1), x + 3, y + (up ? 1 : -1), dark) }
    const shoulder = (q: Pixels, u: number, v: number, k: number, out: number) => { const t = dim(iron, k); for (const [a, b, r] of [[out * 3, 8, 8.4], [out * 1.6, 4, 9.6], [0, 0, 10.5]]) { const x = X(u + a), y = v + b + d; q.ellipse(x, y, r, r * 0.72, dark); q.ellipse(x, y - 1, r, r * 0.72, plate(x, y - 1, r, r * 0.72, t)) } q.line(X(u) - 5, v - 5 + d, X(u) + 1, v - 6 + d, lit(pale, k)) }
    const rune = (q: Pixels, x: number, y: number, k: number) => { for (const m of [-1, 1]) for (const [u0, v0, u1, v1] of [[1, 0, 4, -4], [4, -4, 7, -4], [7, -4, 8, -2], [1, 1, 4, 4], [4, 4, 6, 3], [6, 3, 5, 1]]) q.line(x + m * u0 * k - (m < 0 ? 1 : 0), y + v0, x + m * u1 * k - (m < 0 ? 1 : 0), y + v1, u0 > 5 ? pale : cyan); q.rect(x - 1, y - 1, 2, 3, pale) }
    const lf = s > 0 ? 3 : 0, rf = s < 0 ? 3 : 0
    if (side) {
      before(p, q => { arm(q, [cx + 2, 32 + d], [cx + 1 - s * 4, 44 + d], [cx + 8 - s * 6, 53 + d], 0.72); fist(q, cx + 10 - s * 6, 57 + d, 0.72, false) })
      before(p, q => leg(q, [cx - 1, 52 + d], [cx + 5 - s * 7, 65 - rf], [cx - 1 - s * 11, foot - 6 - rf], 0.74, 5)); before(p, q => leg(q, [cx - 1, 52 + d], [cx + 6 + s * 7, 65 - lf], [cx + s * 11, foot - 6 - lf], 1, 5))
      before(p, q => { q.poly(at([-8, 42], [8, 42], [9, 54], [5, 58], [-7, 58], [-10, 53]), shade(cx - 9, 18, umber)); for (const v of [46, 50]) q.line(cx - 8, v + d, cx + 8, v + 1 + d, dark) })
      before(p, q => { q.poly(at([-12, 27], [-5, 20], [8, 21], [15, 29], [14, 38], [8, 45], [-8, 45], [-13, 36]), plate(cx, 32 + d, 15, 14)); q.line(cx + 3, 41 + d, cx + 13, 39 + d, dark) }); rune(p, cx + 11, 32 + d, 0.45)
      before(p, q => q.poly(at([-7, 23], [-6, 17], [7, 20], [11, 25], [4, 27]), shade(cx - 7, 18, umber)))
      before(p, q => { const x = cx + 8, y = 13 + d; q.ellipse(x - 1, y - 1, 7.5, 8.4, plate(x - 1, y - 1, 7.5, 8.4)); q.poly([[x, y - 5], [x + 6, y - 4], [x + 7, y], [x + 9, y + 3], [x + 7, y + 4], [x + 7, y + 8], [x + 3, y + 10], [x - 2, y + 7]], (u, v) => (v < y - 1 ? iron[0] : u < x + 2 ? iron[2] : iron[1])); q.rect(x + 1, y - 1, 6, 2, dark); q.rect(x + 4, y, 2, 1, cyan); q.rect(x + 4, y + 5, 4, 1, dark); q.line(x - 4, y - 6, x - 3, y + 6, dark); q.ellipse(x - 4, y + 1, 2, 2.6, umber[0]); q.ellipse(x - 4, y + 1, 1, 1.6, dark); q.line(x - 1, y - 8, x + 4, y - 6, pale) })
      before(p, q => { arm(q, [cx - 5, 32 + d], [cx + 2 + s, 44 + d], [cx + 17 + s, 38 + d], 1); fist(q, cx + 21 + s, 33 + d, 1, true) }); before(p, q => shoulder(q, -5, 26, 1, -0.5)); return
    }
    before(p, q => leg(q, [X(-7), 52 + d], [X(-14), 65 - lf], [X(-13), foot - 6 - lf], back ? 0.86 : 1, -e * 3)); before(p, q => leg(q, [X(7), 52 + d], [X(12), 66 - rf], [X(14), foot - 6 - rf], back ? 1 : 0.86, e * 3))
    before(p, q => { q.poly(at([-10, 41], [10, 41], [12, 53], [6, 56], [0, 60], [-6, 56], [-12, 53]), shade(cx - 12, 24, umber)); for (const v of [45, 49]) { q.line(cx - 10, v + d, cx, v + 2 + d, dark); q.line(cx, v + 2 + d, cx + 10, v + d, dark) } })
    const low = (q: Pixels) => { arm(q, [X(19), 32 + d], [X(26), 44 + d - s], [X(28), 56 + d - s], back ? 1 : 0.86); fist(q, X(28), 61 + d - s, back ? 1 : 0.86, false) }
    const high = (q: Pixels) => { arm(q, [X(-20), 32 + d], [X(-30), 41 + d + s], [X(-27), 27 + d + s], back ? 0.86 : 1); fist(q, X(-26), 20 + d + s, back ? 0.86 : 1, true) }
    if (back) before(p, high); before(p, low)
    before(p, q => q.poly(at([-19, 24], [-9, 19], [9, 19], [19, 24], [18, 34], [11, 45], [0, 47], [-11, 45], [-18, 34]), plate(cx, 33 + d, 20, 15)))
    if (back) { p.rect(cx - 1, 22 + d, 2, 23, dark); for (const k of [-1, 1]) { p.line(cx + k * 4, 24 + d, cx + k * 14, 30 + d, dark); p.line(cx + k * 14, 31 + d, cx + k * 4, 39 + d, dark); p.line(cx + k * 4, 25 + d, cx + k * 9, 28 + d, iron[0]) } }
    else { p.line(cx - 15, 37 + d, cx - 1, 41 + d, dark); p.line(cx, 41 + d, cx + 15, 37 + d, dark); p.line(cx, 42 + d, cx, 46 + d, dark); rune(p, cx, 33 + d, 1) }
    before(p, q => q.poly(at([-10, 24], [-9, 16], [9, 16], [10, 24], [0, 28]), shade(cx - 10, 20, umber)))
    before(p, q => shoulder(q, 20, 26, back ? 1 : 0.88, 1)); before(p, q => shoulder(q, -20, 26, back ? 0.88 : 1, -1))
    before(p, q => {
      const x = cx, y = 13 + d; q.ellipse(x, y - 1, 8, 9, plate(x, y - 1, 8, 9)); if (back) { q.line(x - 5, y + 2, x + 4, y + 2, dark); q.rect(x - 1, y - 8, 2, 10, iron[0]); return }
      q.poly([[x - 7, y - 3], [x + 7, y - 3], [x + 6, y + 6], [x + 3, y + 10], [x - 3, y + 10], [x - 6, y + 6]], u => (u < x - 2 ? iron[0] : u > x + 3 ? iron[2] : iron[1]))
      q.line(x - 7, y - 3, x - 1, y - 1, dark); q.line(x, y - 1, x + 6, y - 3, dark); for (const u of [-5, 2]) { q.rect(x + u, y - 1, 3, 3, dark); q.rect(x + u + 1, y, 2, 1, cyan) } q.rect(x - 1, y - 7, 2, 10, iron[0]); q.rect(x, y + 1, 1, 3, pale); q.rect(x - 3, y + 6, 6, 1, dark); q.rect(x - 2, y + 9, 4, 1, sea); q.line(x - 4, y - 8, x - 1, y - 9, pale)
    })
    if (!back) before(p, high)
  } },

  /** Gideon as he would be with nothing to believe in: cropped hair, a scar and a crooked smile, black plum-dark plate with a red sash and a ragged studded skirt; four green whips curl from the burning grip at his hip, and from his other hand runs the leash of light with one of his drowned soldiers at the end of it. */
  gideonTheOathless: { w: 116, h: 80, body: 49, glow: 0.08, paint(p, view, step) {
    const s = legs(step), d = sink(step), side = view === 'side', back = view === 'back', e = back ? -1 : 1, foot = 77, cx = 56, w = [0, 1.5, 0, -1.5][step % 4], X = (u: number) => cx + e * u, at = (...a: Pt[]): Pt[] => a.map(([u, v]) => [X(u), v + d])
    const skin = hex('#b87c5c'), shadow = hex('#855044'), beard = hex('#5b3a3c'), black = hex('#2a2028'), plum = tones('#9a8bb6', '#544a6e', '#2e2743'), steel = tones('#84a6a8', '#4b6070', '#2a3344'), dark = hex('#191526'), red = hex('#a82f44'), wine = hex('#641d38'), stud = hex('#a9a0c0')
    const skirt: Fill = (x, y) => ((Math.floor(x) + Math.floor(y / 4) * 2 + 120) % 4 === 0 && Math.floor(y) % 4 === 0 ? stud : (x * 1.1 + 100) % 7 < 1.6 ? hex('#171f2c') : hex('#2f3b4c'))
    const leg = (q: Pixels, hip: Pt, knee: Pt, ankle: Pt, k: number, toe: number) => { const t = dim(steel, k); limb(q, [hip, knee], 7.5, lit(hex('#33324a'), k)); bar(q, knee, ankle, 7.5, shade((knee[0] + ankle[0]) / 2 - 4, 8, t), 6); q.ellipse(knee[0], knee[1], 4.4, 3.8, round(knee[0], knee[1], 4.4, 3.8, t)); q.line(ankle[0] - 3, ankle[1] - 4, ankle[0] + 2, ankle[1] - 4, dark); const l = ankle[0] - 4 + Math.min(0, toe), r = ankle[0] + 4 + Math.max(0, toe); q.poly([[l, ankle[1] + 4], [l + 1, ankle[1]], [r - 2, ankle[1]], [r, ankle[1] + 4]], shade(l, r - l, t)) }
    const arm = (q: Pixels, a: Pt, b: Pt, c: Pt, k: number) => { const t = dim(plum, k); limb(q, [a, b], 7, shade((a[0] + b[0]) / 2 - 3.5, 7, t)); bar(q, b, c, 8, shade((b[0] + c[0]) / 2 - 4, 8, t), 6); q.ellipse(b[0], b[1], 3.8, 3.8, round(b[0], b[1], 3.8, 3.8, t)); const x = (b[0] + c[0]) / 2, y = (b[1] + c[1]) / 2; q.line(x - 3, y, x + 3, y + 1, dark) }
    const hand = (q: Pixels, x: number, y: number, f: RGB) => { q.ellipse(x, y, 3, 2.9, f); q.rect(x - 1, y, 3, 1, lit(f, 0.7)) }
    const pad = (q: Pixels, u: number, v: number, k: number, out: number) => { const t = dim(plum, k); for (const [a, b, r] of [[out * 2.5, 7, 5], [out * 1.5, 3.5, 6], [0, 0, 7]]) { const x = X(u + a), y = v + b + d; q.ellipse(x, y + 1, r, r * 0.66, dark); q.ellipse(x, y, r, r * 0.66, round(x, y, r, r * 0.66, t)) } }
    const hem = (l: number, r: number) => { const pts: Pt[] = [[-7, 48], [7, 48]], n = 7; for (let i = 0; i <= n * 2; i++) pts.push([r + w * 0.6 - ((r - l) * i) / (n * 2), (i % 2 ? 58 : 66) + (i % 4 === 0 ? 2 : 0) + (i > 5 && i < 9 ? -3 : 0)]); before(p, q => q.poly(at(...pts), skirt)) }
    const lf = s > 0 ? 2 : 0, rf = s < 0 ? 2 : 0
    if (side) {
      before(p, q => { arm(q, [cx + 2, 33 + d], [cx + 8, 40 + d], [cx + 16, 43 + d - s], 0.78); hand(q, cx + 19, 43 + d - s, hex('#9fe8d4')) })
      before(p, q => leg(q, [cx, 52 + d], [cx + 2 - s * 5, 62 - rf], [cx - 1 - s * 9, foot - 4 - rf], 0.74, 4)); before(p, q => leg(q, [cx, 52 + d], [cx + 2 + s * 5, 62 - lf], [cx - 1 + s * 9, foot - 4 - lf], 1, 4))
      hem(-14, 8)
      before(p, q => { q.poly(at([-7, 29], [5, 28], [9, 35], [7, 46], [-6, 46], [-8, 37]), shade(cx - 8, 17, plum)); for (const v of [39, 43]) q.line(cx - 5, v + d, cx + 7, v - 1 + d, dark) })
      before(p, q => { q.rect(cx - 7, 46 + d, 14, 4, red); q.rect(cx - 7, 49 + d, 14, 1, wine); q.poly(at([-7, 47], [-3, 49], [-8 - w, 64], [-13 - w, 61]), red) })
      before(p, q => q.rect(cx - 2, 26 + d, 6, 5, shadow))
      before(p, q => {
        const x = cx + 1, y = 12 + d; q.poly([[x - 4, y], [x + 6, y], [x + 7, y + 6], [x + 9, y + 10], [x + 7, y + 11], [x + 8, y + 15], [x + 5, y + 18], [x - 1, y + 17], [x - 5, y + 11]], (u, v) => (v > y + 11 && !(u > x + 6 && v < y + 14) ? beard : u < x ? shadow : skin))
        q.rect(x + 4, y + 7, 3, 2, WHITE); q.rect(x + 5, y + 7, 2, 2, INK); q.line(x + 2, y + 4, x + 7, y + 6, black, 2); q.rect(x + 4, y + 14, 3, 1, hex('#f0dcd0')); q.line(x + 2, y + 6, x + 4, y + 12, hex('#e8b59a'))
        q.poly([[x + 7, y + 2], [x + 5, y - 2], [x - 1, y - 3], [x - 6, y], [x - 7, y + 7], [x - 4, y + 12], [x - 2, y + 8], [x - 1, y + 4], [x + 3, y + 2]], (u, v) => ((u + v) % 5 < 1 ? hex('#4b3c4a') : black)); q.rect(x - 2, y + 8, 2, 3, skin)
      })
      before(p, q => { const h: Pt = [cx - 6 - s, 47 + d]; arm(q, [cx - 2, 33 + d], [cx - 11, 41 + d], h, 1); hand(q, h[0], h[1], hex('#f0a070')) }); before(p, q => pad(q, -3, 29, 1, -0.6)); return
    }
    before(p, q => leg(q, [X(-5), 52 + d], [X(-8), 62 - lf], [X(-8), foot - 4 - lf], back ? 0.84 : 1, -e * 2)); before(p, q => leg(q, [X(5), 52 + d], [X(7), 62 - rf], [X(9), foot - 4 - rf], back ? 1 : 0.84, e * 2))
    hem(-13, 14)
    const whip = (q: Pixels) => { const h: Pt = [X(-11), 48 + d + s * 0.5]; arm(q, [X(-10), 34 + d], [X(-20), 40 + d], h, back ? 0.86 : 1); hand(q, h[0], h[1], hex('#f0a070')) }
    const leash = (q: Pixels) => { arm(q, [X(10), 34 + d], [X(15), 42 + d], [X(18), 49 + d - s], back ? 1 : 0.84); hand(q, X(19), 52 + d - s, hex('#9fe8d4')) }
    if (back) { before(p, whip); before(p, leash) }
    before(p, q => q.poly(at([-10, 29], [10, 29], [10, 36], [7, 46], [-7, 46], [-10, 36]), shade(cx - 10, 20, plum)))
    if (back) { p.rect(cx - 1, 31 + d, 2, 14, dark); for (const v of [34, 39, 43]) p.line(cx - 7, v + d, cx + 6, v + d, dark) }
    else { p.line(cx, 31 + d, cx, 38 + d, dark); for (const v of [37, 41]) { p.line(cx - 8, v + d, cx, v + 2 + d, dark); p.line(cx, v + 2 + d, cx + 8, v + d, dark) } p.line(cx - 6, 32 + d, cx - 3, 31 + d, WHITE); p.rect(cx + 4, 32 + d, 2, 3, red); p.rect(cx + 3, 33 + d, 4, 1, red) }
    before(p, q => { q.rect(cx - 8, 46 + d, 16, 4, red); q.rect(cx - 8, 49 + d, 16, 1, wine); q.poly(at([-4, 48], [1, 49], [-1 + w, 65], [-6 + w, 62]), u => (u < X(-3) ? red : wine)) })
    if (!back) { before(p, whip); before(p, leash) }
    before(p, q => q.poly(at([-7, 31], [-6, 27], [6, 27], [7, 31], [0, 33]), shade(cx - 7, 14, steel)))
    before(p, q => pad(q, 11, 29, back ? 1 : 0.88, 1)); before(p, q => pad(q, -11, 29, back ? 0.88 : 1, -1))
    if (back) before(p, q => q.poly(at([-7, 14], [-4, 9], [4, 9], [7, 14], [7, 24], [5, 29], [-5, 29], [-7, 24]), (x, y) => (y > 22 + d ? shadow : (x + y) % 5 < 1 ? hex('#4b3c4a') : black)))
    else before(p, q => {
      const x = cx, y = 12 + d; q.poly([[x - 7, y], [x + 7, y], [x + 7, y + 9], [x + 6, y + 15], [x + 3, y + 18], [x - 3, y + 18], [x - 6, y + 15], [x - 7, y + 9]], (u, v) => (v > y + 11 + (Math.abs(u + 0.5 - x) < 4 && v < y + 15 ? 9 : 0) || v > y + 15 ? beard : u > x + 3 ? shadow : skin))
      for (const k of [-1, 1]) { const l = k < 0 ? x - 5 : x + 2; q.rect(l, y + 7, 3, 2, WHITE); q.rect(l + 1, y + 7, 2, 2, INK); q.line(l - (k < 0 ? 1 : 0), y + (k < 0 ? 4 : 6), l + 2 + (k > 0 ? 1 : 0), y + (k < 0 ? 6 : 3), black, 1); q.line(l, y + (k < 0 ? 5 : 6), l + 2, y + (k < 0 ? 6 : 5), black) }
      q.rect(x - 1, y + 9, 2, 3, shadow); q.rect(x - 3, y + 14, 6, 1, hex('#f0dcd0')); q.rect(x + 3, y + 13, 1, 1, hex('#f0dcd0')); q.line(x + 4, y + 9, x + 3, y + 13, hex('#e8b59a')); q.line(x - 5, y + 10, x - 3, y + 12, hex('#e8b59a'))
      q.poly([[x - 8, y + 6], [x - 8, y], [x - 4, y - 3], [x + 4, y - 3], [x + 8, y], [x + 8, y + 6], [x + 6, y + 3], [x + 4, y + 2], [x - 4, y + 2], [x - 6, y + 3]], (u, v) => ((u + v) % 5 < 1 ? hex('#4b3c4a') : black))
    })
  }, spark(p, view, step) {
    const s = legs(step), d = sink(step), side = view === 'side', e = view === 'back' ? -1 : 1, X = (u: number) => 56 + e * u, w = (i: number) => Math.sin((step * Math.PI) / 2 + i * 1.7) * 2
    const green = hex('#5ff08a'), pale = hex('#d8ffd0'), deep = hex('#2ba06a'), hot = hex('#ff8a3c')
    const gx = side ? -8 - s : -13, gy = 48 + d
    // The four whips of the sural, notched like blades, hot where they leave the grip.
    const whips: Pt[][] = [[[gx, gy], [-30, 44], [-46, 32], [-44, 16], [-28, 6], [-13, 5]], [[gx, gy], [-28, 40], [-38, 28], [-30, 16], [-18, 13]], [[gx, gy + 1], [-28, 49], [-42, 47], [-52, 38]], [[gx, gy + 2], [-26, 56], [-40, 64], [-52, 65]]]
    whips.forEach((at, i) => band(p, at.map(([u, v], k) => [X(u + (k > 1 ? w(i + k) * 0.5 : 0)), v + (k > 1 ? w(i + k + 1) : 0)] as Pt), t => (t > 0.8 ? 2.6 * (1 - t) * 5 + 0.6 : 2.4), (v, t) => (t < 0.13 ? hex('#ffd27a') : t < 0.24 ? hot : Math.floor(t * 26 + step) % 3 === 0 ? pale : v * e > 0.2 ? green : deep)))
    for (const [a, b] of [[-3, -3], [2, -4], [-4, 2], [3, 3]]) p.line(X(gx), gy, X(gx + a * (step % 2 ? 1.5 : 1)), gy + b, hex('#ffd27a')); p.rect(X(gx) - 1, gy - 1, 3, 3, WHITE)
    // The leash, from his palm to the soldier's neck.
    const hx = side ? 20 : 20, hy = (side ? 43 : 52) + d - s, gh = 46 + w(2) * 0.6
    band(p, [[X(hx), hy], [X(hx + 6), hy - 8 + w(1) * 0.5], [X(hx + 13), 33 + w(3)], [X(33), 42], [X(38), gh + 11]], t => 2 + t * 3.5, (v, t) => (Math.floor(t * 20 + v * 2 - step + 8) % 4 === 0 ? hex('#c8fff0') : v * e < 0 ? hex('#6fe8cf') : hex('#2fa9a2'))); p.ellipse(X(hx), hy, 2.4, 2.4, hex('#c8fff0'))
    const q = new Pixels(p.w, p.h), ghost = e < 0 ? (soldier(q, 104, gh + 6, step, view), q.mirror()) : (soldier(q, 100, gh + 6, step, view), q)
    for (let y = 0; y < p.h; y++) for (let x = 0; x < p.w; x++) if (ghost.solid(x, y)) { const k = (y * p.w + x) * 4; p.set(x, y, [ghost.data[k], ghost.data[k + 1], ghost.data[k + 2]]) }
  } },

  /** The end of things, hanging in its storm: a black crown like a manta's, two long spikes out to either side and two shorter below; under it a trunk of wine-red sinew with a cleft and a ladder of ribs; a broken ring of bone about it, a blade of bone flung out, and a thicket of bent, knuckled legs that feel their way along the ground. */
  emrakulTheExigentDoom: { w: 128, h: 112, body: 44, flies: true, glow: 0.1, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', a = (step * Math.PI) / 2, d = sink(step), w = (i: number) => Math.sin(a + i * 1.7)
    // Placed as in the painting, whose measures these are.
    const T = ([x, y]: Pt): Pt => { const u = (x - 95) * 0.235 + 3.5; return [back ? 128 - u : u, y * 0.232 + 2 + d] }, N = (pts: Pt[]) => pts.map(T)
    const bone = tones('#dfe4ee', '#9aa3bd', '#59607f'), vein = tones('#c05a78', '#7e2c4c', '#40162f'), root = tones('#a291c4', '#675889', '#372f56'), far = tones('#7f97bd', '#4f6590', '#303f63')
    const edge = hex('#8fa4d0'), slate = hex('#4a4f78'), night = hex('#272744'), pit = hex('#170f24'), M = T([325, 100])[0]
    const arc = (pts: Pt[], wide: (t: number) => number) => before(p, q => band(q, N(pts), wide, (v, t) => { const k = v * (back ? -1 : 1); return Math.sin(t * 90) > 0.93 && Math.abs(v) < 0.8 ? bone[2] : k > 0.35 ? bone[0] : k < -0.35 ? bone[2] : bone[1] }))
    const arms = (list: Pt[][], t: Tones, wide: number, end: number, seed: number) => list.forEach((pts, i) => before(p, q => {
      const c = pts.map((z, k): Pt => { const [x, y] = T(side ? [322 + (z[0] - 322) * 0.78, z[1]] : z); return [x + (k > 1 ? w(seed + i + k) * 1.7 : 0), Math.min(108, y - d + (k > 1 && k < pts.length - 1 ? w(seed + i * 2 + k) * 1.7 : 0))] })
      limb(q, c, wide, t[2], end); limb(q, c.map(([x, y]): Pt => [x - wide * 0.1, y - wide * 0.16]), wide * 0.62, t[1], end * 0.6)
      for (let k = 1; k < c.length; k++) { const [x0, y0] = c[k - 1], [x1, y1] = c[k]; if (k > 1) q.ellipse(x0, y0 - 0.5, wide * 0.4, wide * 0.36, t[1]); q.line(x0 * 0.8 + x1 * 0.2 - 1, y0 * 0.8 + y1 * 0.2 - wide * 0.25, x0 * 0.35 + x1 * 0.65 - 1, y0 * 0.35 + y1 * 0.65 - wide * 0.25, t[0]) }
    }))
    const sinew: Fill = (x, y) => { const u = (x - M) * (1 + Math.max(0, y - 30) * 0.004), n = Math.sin(u * 0.95 + Math.sin(y * 0.17) * 2.2), m = Math.sin(u * 0.5 - y * 0.35); return n > 0.66 ? vein[0] : n < -0.45 || m > 0.93 ? vein[2] : vein[1] }
    // A shell of slate: its upper edge takes the lightning, and its furrows run out to the spikes.
    const shell = (pts: Pt[], dark = 1) => before(p, q => {
      const m = new Pixels(q.w, q.h); m.poly(N(pts), INK)
      for (let x = 0; x < q.w; x++) { let t = -1; for (let y = 0; y < q.h; y++) { if (!m.solid(x, y)) continue; if (!m.solid(x, y - 1)) t = y; const g = Math.sin((y - d) * 1.5 + Math.abs(x - M) * 0.28); q.set(x, y, lit(y < t + 1 ? edge : y < t + 3 && g > -0.3 ? slate : g > 0.75 ? slate : night, dark)) } }
    })
    if (side) {
      arms([[[300, 320], [220, 330], [180, 400], [130, 380], [110, 440]], [[350, 320], [430, 340], [450, 410], [520, 400], [545, 450]]], far, 4, 2, 2)
      arc([[330, 8], [245, 25], [190, 85], [165, 160], [180, 235], [240, 290], [300, 305]], t => 2 + Math.sin(Math.min(1, t * 1.15) * Math.PI) * 9)
      shell([[215, 186], [290, 165], [380, 165], [500, 200], [410, 208], [290, 212]], 0.85)
      before(p, q => q.poly(N([[268, 130], [395, 125], [412, 165], [398, 220], [352, 285], [362, 330], [365, 452], [345, 430], [328, 462], [305, 435], [284, 458], [278, 330], [288, 290], [266, 220]]), sinew))
      for (let i = 0; i < 6; i++) before(p, q => { const [x, y] = T([414 - i * 9, 172 + i * 16]); limb(q, [[x - 8, y - 3], [x - 3, y - 1], [x, y + 1]], 2.8, i % 2 ? hex('#d98a98') : vein[0], 2) })
      shell([[185, 192], [205, 160], [235, 132], [262, 122], [290, 88], [318, 92], [345, 66], [380, 80], [425, 112], [480, 142], [592, 196], [500, 184], [425, 168], [398, 146], [345, 140], [300, 150], [275, 180], [225, 186]])
      arc([[350, 300], [420, 292], [510, 262], [600, 214]], t => 8 * (1 - t) + 1)
    } else {
      arms([[[290, 330], [215, 325], [165, 350], [150, 420], [105, 455]], [[370, 330], [450, 330], [470, 400], [540, 390], [580, 450]], [[300, 310], [230, 300], [205, 270], [170, 300], [165, 350]], [[365, 300], [440, 300], [520, 330], [545, 300], [600, 330]]], far, 4, 2, 2)
      arc([[330, 8], [250, 25], [202, 80], [176, 150], [184, 222], [232, 278], [305, 300]], t => 2 + Math.sin(Math.min(1, t * 1.15) * Math.PI) * 10)
      shell([[142, 181], [215, 168], [325, 160], [432, 168], [498, 178], [425, 198], [385, 214], [265, 214], [215, 196]], 0.85)
      before(p, q => q.poly(N([[255, 128], [395, 128], [398, 180], [380, 245], [366, 288], [392, 320], [394, 448], [372, 425], [352, 460], [326, 430], [300, 462], [280, 425], [258, 450], [262, 320], [286, 288], [272, 245], [254, 180]]), sinew))
      if (!back) {
        p.poly(N([[305, 138], [345, 138], [338, 172], [325, 186], [312, 172]]), pit); before(p, q => { for (const k of [-1, 1]) limb(q, N([[325 + k * 22, 134], [325 + k * 17, 160], [325 + k * 5, 176]]), 3, vein[0], 1.6) })
        for (let i = 0; i < 6; i++) before(p, q => { const r = 30 - i * 3, y = 186 + i * 15; limb(q, N([[325 - r, y + 7], [325, y], [325 + r, y + 7]]), 2.6, i % 2 ? vein[0] : hex('#d98a98'), 2) })
      }
      shell([[97, 163], [190, 138], [238, 110], [250, 86], [280, 92], [300, 66], [325, 82], [348, 64], [368, 88], [405, 92], [420, 112], [460, 136], [549, 163], [455, 168], [415, 168], [392, 146], [355, 128], [295, 128], [262, 146], [240, 166], [195, 168]])
      if (back) for (let i = 0; i < 7; i++) before(p, q => { const r = 34 - i * 3.5, y = 138 + i * 21; q.poly(N([[325 - r, y], [325, y - 9], [325 + r, y], [325 + r * 0.6, y + 15], [325, y + 24], [325 - r * 0.6, y + 15]]), (_, v) => (v < T([0, y + 1])[1] ? slate : night)) })
      arc([[345, 297], [410, 272], [510, 228], [612, 168]], t => 8.5 * (1 - t) + 1)
    }
    arms([[[300, 350], [235, 345], [200, 400], [140, 395], [110, 452]], [[300, 330], [240, 318], [190, 322], [160, 300], [125, 385]], [[310, 380], [255, 385], [240, 440], [205, 456]], [[355, 350], [405, 325], [440, 322], [485, 420], [560, 385], [598, 385]], [[350, 380], [395, 385], [425, 330], [470, 345], [480, 456]], [[345, 400], [400, 400], [430, 456]]], root, 5, 2.4, 0)
  }, spark(p, view, step) {
    const d = sink(step), e = view === 'back' ? -1 : 1, X = (x: number) => 64 + e * (x - 64), blue = hex('#56b4e8'), ice = hex('#e4fbff')
    const bolts: [Pt, Pt][] = [[[12, 39], [22, 62]], [[62, 20], [84, 4]], [[101, 40], [93, 68]], [[74, 22], [104, 8]], [[22, 42], [8, 66]], [[108, 42], [118, 64]], [[44, 30], [22, 10]]]
    bolts.forEach(([a, b], i) => { if ((i + step) % 2) return; jag(p, [X(a[0]), a[1] + d], [X(b[0]), b[1]], i + step, 2, blue, ice) })
  } },

  /** A book with an appetite: pages between two covers of green bronze worked like a monster's jaws, one wide green eye in the lid, fangs, a strap with a diamond clasp for a tongue, two horns that hang in the air beside it, all of it crackling pink on an iron lectern that has learned to waddle, with the leaves it hasn't eaten yet circling about. */
  codieRavenousCodex: { w: 92, h: 84, body: 52, glow: 0.15, paint(p, view, step) {
    const s = legs(step), side = view === 'side', back = view === 'back', cx = 46, foot = 81, a = (step * Math.PI) / 2, w = (i: number) => Math.sin(a + i * 1.6) * 2, gape = step % 2 ? 3 : 0
    const moss = tones('#b0a352', '#716a32', '#3f3d22'), iron = tones('#6d6a80', '#3a3848', '#211f2c'), inlay = hex('#9a8c78'), brass = tones('#f0cf72', '#b08a3a', '#6b4f22'), page = hex('#f1dfbd'), crease = hex('#b98f78'), flush = hex('#e7a9c4'), fang = hex('#efe6c8')
    sheet(p, 10, 15 + w(0), -0.35 + w(1) * 0.06); sheet(p, 82, 17 + w(2), 0.4 + w(3) * 0.06); sheet(p, 9, 53 + w(3), 0.25 + w(0) * 0.07, 0.9); sheet(p, 83, 56 + w(1), -0.45 + w(2) * 0.07)
    // The lectern: a post on two splayed feet, a tray, and the round carved back of it.
    const feet = () => { before(p, q => { for (const k of [-1, 1]) { const up = s === -k ? 2 : 0, x = cx + k * (side ? 5 + 0 : 8) + (side ? s * k * 2 : 0); bar(q, [cx, 71], [x, foot - 3 - up], 5, shade(x - 3, 6, iron)); q.poly([[x - 5, foot - up], [x - 4, foot - 4 - up], [x + 4, foot - 4 - up], [x + (side ? 7 : 5), foot - up]], shade(x - 5, 11, iron)) } }); before(p, q => { q.poly([[cx - 4, 57], [cx + 4, 57], [cx + 5, 73], [cx - 5, 73]], shade(cx - 5, 10, iron)); q.poly([[cx, 60], [cx + 2, 65], [cx, 71], [cx - 2, 65]], inlay) }) }
    const teeth = (x: number, y: number, up: number, k = 1) => before(p, q => q.poly([[x - 2.5, y], [x + 2.5, y], [x + k, y + up * 7]], u => (u < x ? fang : lit(fang, 0.75))))
    const pages = (l: number, r: number, t: number, b: number) => before(p, q => q.rect(l, t, r - l, b - t, (x, y) => { const k = (y + Math.round(Math.sin(x * 0.45 + y * 0.9) * 0.9) + step) % 3; return x < l + 2 || x > r - 3 ? flush : k === 0 ? crease : page }))
    const eye = (q: Pixels, x: number, y: number, rx: number) => { q.ellipse(x, y, rx + 1.4, 7.4, brass[2]); q.ellipse(x, y, rx, 6, WHITE); const g = side ? 1 : [0, 1, 0, -1][step % 4]; q.ellipse(x + g, y, rx * 0.68, 4.2, hex('#2f9a8c')); q.ellipse(x + g, y, rx * 0.45, 3, hex('#7fe08a')); q.ellipse(x + g, y, rx * 0.26, 1.9, INK); q.rect(x + g - 2, y - 3, 2, 2, WHITE) }
    const horn = (pts: Pt[], t = 1, thick = 9) => before(p, q => band(q, pts, k => thick * (1 - k) ** 0.8 * Math.min(1, 0.45 + k * 5) + 1, v => (v < -0.35 ? lit(moss[0], t) : v > 0.4 ? lit(moss[2], t) : lit(moss[1], t))))
    const arch = (q: Pixels) => { q.ellipse(cx, 29, 24, 25, shade(cx - 24, 48, iron)); q.ellipse(cx, 29, 20, 21, inlay); q.ellipse(cx, 29, 18.6, 19.6, iron[2]); for (let i = 0; i < (back ? 16 : 9); i++) { const t = Math.PI * (1 + i / 8), x = cx + Math.cos(t) * 18, y = 29 + Math.sin(t) * 19; bar(q, [cx, 29], [x, y], 2, inlay, 4); bar(q, [cx, 29], [x, y], 0.8, iron[1], 1.6) } q.ellipse(cx, 29, 7, 7, iron[1]); q.ellipse(cx, 29, 4, 4, inlay); q.ellipse(cx, 29, 2.4, 2.4, iron[2]) }
    if (side) {
      before(p, q => { q.poly([[cx - 17, 55], [cx - 20, 8], [cx - 15, 5], [cx - 13, 9], [cx - 11, 55]], shade(cx - 20, 9, iron)); for (const y of [14, 24, 34, 44]) q.rect(cx - 16, y, 2, 6, inlay) })
      feet(); before(p, q => { q.poly([[cx - 18, 53], [cx + 19, 56], [cx + 22, 50], [cx + 24, 51], [cx + 21, 60], [cx - 18, 57]], iron[1]); q.line(cx - 17, 54, cx + 19, 57, iron[0]) })
      pages(cx - 12, cx + 15, 33 - gape, 49)
      before(p, q => { q.poly([[cx - 15, 47], [cx + 17, 47], [cx + 19, 51], [cx + 15, 55], [cx - 15, 54]], round(cx, 50, 18, 4, moss)) }); teeth(cx + 9, 48, -1, 1); teeth(cx - 3, 48, -1, 1)
      before(p, q => { const g = gape; q.poly([[cx - 21, 26 - g], [cx - 9, 19 - g], [cx + 3, 15 - g], [cx + 13, 17 - g], [cx + 19, 24 - g], [cx + 18, 33 - g], [cx + 11, 37 - g], [cx - 2, 36 - g], [cx - 13, 33 - g]], round(cx, 26 - g, 21, 12, moss)); q.line(cx - 13, 31 - g, cx - 1, 34 - g, moss[2]); q.line(cx - 1, 34 - g, cx + 17, 33 - g, moss[2]); for (const u of [-9, -5]) q.line(cx + u, 23 - g, cx + u + 3, 29 - g, moss[2]) })
      teeth(cx + 5, 36 - gape, 1, 1); teeth(cx - 7, 34 - gape, 1, 1)
      before(p, q => { q.poly([[cx + 15, 34 - gape], [cx + 19, 32 - gape], [cx + 18, 52], [cx + 15, 53]], shade(cx + 15, 4, brass)); q.rect(cx + 15, 41, 5, 4, brass[0]) })
      before(p, q => eye(q, cx + 13, 26 - gape, 4.6)); before(p, q => { q.poly([[cx - 1, 18 - gape], [cx + 4, 13 - gape], [cx + 14, 15 - gape], [cx + 19, 21 - gape], [cx + 9, 20 - gape]], round(cx + 9, 17 - gape, 10, 4, moss)); for (const u of [3, 7, 11]) q.rect(cx + u, 16 - gape + (u > 9 ? 1 : 0), 2, 2, brass[1]) })
      horn([[cx - 3, 7 + w(2) * 0.3], [cx - 11, 9 + w(2) * 0.3], [cx - 20, 8 + w(2) * 0.4], [cx - 30, 4 + w(2) * 0.6]], 1, 6); return
    }
    if (!back) before(p, arch); feet()
    const book = () => {
      pages(cx - 17, cx + 17, 33 - gape, 49); before(p, q => q.poly([[cx - 19, 47], [cx + 19, 47], [cx + 20, 51], [cx + 14, 55], [cx - 14, 55], [cx - 20, 51]], round(cx, 50, 20, 4, moss)))
      if (!back) for (const u of [-13, 13]) teeth(cx + u, 48, -1, -Math.sign(u))
      before(p, q => { const g = gape; q.poly([[cx - 21, 31 - g], [cx - 19, 23 - g], [cx - 12, 16 - g], [cx - 4, 13 - g], [cx + 4, 13 - g], [cx + 12, 16 - g], [cx + 19, 23 - g], [cx + 21, 31 - g], [cx + 14, 35 - g], [cx, 38 - g], [cx - 14, 35 - g]], round(cx, 26 - g, 22, 13, moss)); q.line(cx - 18, 31 - g, cx, 35 - g, moss[2]); q.line(cx, 35 - g, cx + 18, 31 - g, moss[2]); for (const k of [-1, 1]) { q.line(cx + k * 12, 20 - g, cx + k * 16, 27 - g, moss[2]); q.line(cx + k * 15, 27 - g, cx + k * 11, 29 - g, moss[2]); q.line(cx + k * 13, 20 - g, cx + k * 9, 21 - g, moss[0]) } })
    }
    book()
    if (!back) {
      for (const u of [-9, 9]) teeth(cx + u, 36 - gape, 1, -Math.sign(u) * 0.5)
      before(p, q => { q.rect(cx - 3, 34 - gape, 6, 21 + gape, shade(cx - 3, 6, brass)); q.rect(cx - 2, 52, 4, 1, brass[2]) }); before(p, q => { q.poly([[cx, 38], [cx + 5, 43], [cx, 48], [cx - 5, 43]], brass[0]); q.poly([[cx, 41], [cx + 2, 43], [cx, 45], [cx - 2, 43]], brass[2]) })
      before(p, q => eye(q, cx, 27 - gape, 7)); before(p, q => { const g = gape; q.poly([[cx - 10, 21 - g], [cx - 7, 15 - g], [cx + 7, 15 - g], [cx + 10, 21 - g], [cx + 4, 20 - g], [cx - 4, 20 - g]], round(cx, 17 - g, 11, 4, moss)); for (const u of [-6, -2, 2, 5]) q.rect(cx + u, 17 - g, 2, 2, brass[1]) })
      before(p, q => { q.poly([[cx - 21, 54], [cx + 21, 54], [cx + 23, 50], [cx + 25, 51], [cx + 22, 59], [cx - 22, 59], [cx - 25, 51], [cx - 23, 50]], iron[1]); q.rect(cx - 20, 55, 40, 1, iron[0]) })
    } else { before(p, arch); before(p, q => { q.poly([[cx - 21, 54], [cx + 21, 54], [cx + 22, 59], [cx - 22, 59]], iron[1]); q.rect(cx - 20, 55, 40, 1, iron[0]) }) }
    const y = (i: number) => 14 + w(i) * 0.7; horn([[cx - 20, y(1) + 4], [cx - 26, y(1) - 1], [cx - 32, y(1) - 9]]); horn([[cx + 20, y(2) + 4], [cx + 26, y(2) - 1], [cx + 32, y(2) - 9]], back ? 1 : 0.9)
  }, spark(p, view, step) {
    const cx = 46, pink = hex('#e05ad0'), ice = hex('#ffe6fb'), violet = hex('#a05ae8'), side = view === 'side'
    const bolts: [Pt, Pt][] = side ? [[[62, 42], [78, 36]], [[34, 40], [18, 46]], [[62, 46], [76, 48]], [[36, 44], [22, 36]], [[28, 12], [14, 18]]] : [[[cx - 18, 38], [cx - 37, 32]], [[cx + 18, 38], [cx + 37, 34]], [[cx - 18, 44], [cx - 32, 46]], [[cx + 18, 44], [cx + 32, 48]], [[cx - 19, 24], [cx - 35, 24]], [[cx + 19, 24], [cx + 34, 22]]]
    bolts.forEach(([a, b], i) => { if ((i + step) % 3 < 2) jag(p, a, b, i + step, 2, i % 2 ? violet : pink, ice) })
  } },
} satisfies Record<string, Beast>
