import { type Fill, hex, lit, Pixels, type RGB } from '../pixels.ts'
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
/** A thin line through points, for a tattoo or a seam. */
const thread = (p: Pixels, at: Pt[], f: RGB) => { const c = curve(at, 5); for (let i = 1; i < c.length; i++) p.line(c[i - 1][0], c[i - 1][1], c[i][0], c[i][1], f) }

/** A pointed leaf with a rib down the middle. */
const leaf = (q: Pixels, [x, y]: Pt, a: number, len: number, f: RGB, fat = 0.26) => {
  const c = Math.cos(a), s = Math.sin(a), w = len * fat, t: Pt = [x + c * len, y + s * len]
  q.poly([[x, y], [x + c * len * 0.4 - s * w, y + s * len * 0.4 + c * w], t, [x + c * len * 0.4 + s * w, y + s * len * 0.4 - c * w]], f)
  q.line(x, y, x + c * len * 0.7, y + s * len * 0.7, lit(f, 0.74))
}

// The hydra: olive above, brown plates below, a red seam and quills along the back.
const OLIVE = hex('#a9a545'), BONE = hex('#dcd48c'), PLATE = hex('#8c7354'), QUILL = hex('#34351f'), RUST = hex('#a32f22'), SHELL = hex('#5d5c34')
/** One of its necks. The belly is to the right of the way it goes, or for -1 to the left. */
const neck = (p: Pixels, at: Pt[], wide: number, end: number, belly: number, o: { dim?: number; rings?: boolean; long?: number; from?: number } = {}) => {
  const c = curve(at, 12), n = c.length - 1, dim = o.dim ?? 1, long = o.long ?? 9, run: number[] = [0]
  for (let i = 1; i <= n; i++) run.push(run[i - 1] + Math.hypot(c[i][0] - c[i - 1][0], c[i][1] - c[i - 1][1]))
  const way = (i: number): Pt => { const a = c[Math.max(0, i - 1)], b = c[Math.min(n, i + 1)], l = Math.hypot(b[0] - a[0], b[1] - a[1]) || 1; return [(b[0] - a[0]) / l, (b[1] - a[1]) / l] }, rad = (i: number) => (wide + ((end - wide) * i) / n) / 2
  before(p, q => { let next = run[n] * (o.from ?? 0.25); for (let i = 0; i <= n; i++) if (run[i] >= next) {
    next = run[i] + 4; const [tx, ty] = way(i), nx = ty * belly, ny = -tx * belly, r = rad(i), l = long * (0.6 + 0.5 * (i / n)) * (i % 2 ? 1 : 0.8), a: Pt = [c[i][0] + nx * (r - 1), c[i][1] + ny * (r - 1)], b: Pt = [a[0] + (nx * 0.7 - tx * 0.75) * l, a[1] + (ny * 0.7 - ty * 0.75) * l]
    bar(q, a, b, 3, lit(QUILL, dim), 1); q.rect(b[0], b[1], 1, 1, lit(OLIVE, dim))
  } })
  before(p, q => { for (let y = 0; y < q.h; y++) for (let x = 0; x < q.w; x++) {
    let best = 1e9, k = 0; for (let i = 0; i <= n; i++) { const d = (x + 0.5 - c[i][0]) ** 2 + (y + 0.5 - c[i][1]) ** 2; if (d < best) { best = d; k = i } }
    const r = rad(k); if (best > r * r) continue
    const [tx, ty] = way(k), dx = x + 0.5 - c[k][0], dy = y + 0.5 - c[k][1], off = ((tx * dy - ty * dx) * belly) / r, s = run[k] + (tx * dx + ty * dy)
    let f: RGB
    if (off > -0.05) { const u = (((s + off * off * 3) % 6) + 6) % 6; f = u < 1.1 || off < 0.08 ? hex('#43331f') : u < 2.4 ? hex('#b89b70') : off > 0.7 ? lit(PLATE, 0.72) : PLATE }
    else f = off < -0.8 ? ((Math.floor(s / 2) % 4) ? RUST : OLIVE) : off < -0.5 ? hex('#cfca66') : (Math.floor(s) % 5 === 0 && Math.floor(off * 8) % 2) ? lit(OLIVE, 0.72) : OLIVE
    if (o.rings && off < 0.9 && s > run[n] * 0.5 && s % 11 < 2.6) f = RUST
    q.set(x, y, lit(f, dim))
  } })
  return c[n]
}
/** Its head: a horned, beaked shell with coals for eyes, a fringe of teeth, and a red web in the jaws. */
const snap = (p: Pixels, [x, y]: Pt, a: number, k: number, z: number, gape: number, away = false, dim = 1) => {
  const c = Math.cos(a), s = Math.sin(a), P = (u: number, v: number): Pt => [x + k * (u * c - v * s) * z, y - (u * s + v * c) * z], g = gape, D = (f: RGB) => lit(f, dim)
  before(p, q => { for (const [u, v, w, h] of [[-4, 3, -10, 9], [-2, 5, -7, 12], [-5, 1, -12, 4]]) bar(q, P(u, v), P(w, h), 3, D(QUILL), 1) })
  before(p, q => {
    q.poly([P(0, 0), P(10, -3), P(8, -10 - g), P(1, -6)], D(hex('#6e1a18'))); for (const t of [0.25, 0.55, 0.85]) q.line(...P(1 + t * 8, -2 - t), ...P(1 + t * 7, -5 - t * 5 - g * t), D(hex('#d65a3a')))
    q.poly([P(-4, -1), P(0, -3), P(4, -8 - g), P(10, -10 - g), P(12, -9 - g), P(9, -13 - g), P(3, -11 - g), P(-3, -6)], D(SHELL)); q.line(...P(-2, -4), ...P(4, -9.5 - g), D(OLIVE)); bar(q, P(6, -9 - g), P(6, -6.5 - g), 2, D(BONE), 1)
  })
  before(p, q => bar(q, P(-1, -4), P(-10, -7), 4.5 * z * 0.7, D(SHELL), 1))
  before(p, q => {
    bar(q, P(1, 5), P(0, 10), 5 * z, D(SHELL), 3.4 * z); bar(q, P(0, 10), P(-3, 15), 3.4 * z, D(QUILL), 1)
    q.poly([P(-6, -2), P(-6, 3), P(-2, 6), P(3, 7), P(8, 5.5), P(12.5, 1), P(14, -4), P(12, -6), P(9, -4), P(4, -3), P(0, -3)], D(SHELL))
    q.poly([P(-6, 1), P(-5, 4), P(-2, 6), P(3, 7), P(7, 6), P(3, 4.6), P(-2, 3.4)], D(BONE)); q.poly([P(-6, -2), P(-3, 1), P(0, -1), P(-1, -3)], D(BONE)); q.line(...P(8, 4.6), ...P(12.4, -1), D(OLIVE)); q.line(...P(5, 3.6), ...P(10, 0), D(QUILL)); q.line(...P(1, 2), ...P(3, -2), D(QUILL))
    for (let i = 0; i < 5; i++) { const m = P(6.5 + i * 1.7, -3.2 - i * 0.55), w = P(6.5 + i * 1.7, -5.6 - i * 0.6); q.line(m[0], m[1], w[0], w[1], D(i % 2 ? BONE : SHELL)) }
    if (away) return
    const e = P(4.5, 1); q.rect(e[0] - 1, e[1] - 1, z > 1.2 ? 4 : 3, z > 1.2 ? 4 : 3, hex('#d8481c')); q.rect(e[0], e[1], 2, 2, hex('#ffd27a')); const o = P(9.4, 1); q.rect(o[0], o[1], 2, 2, hex('#ff9a3c'))
  })
}
/** A block out of a white tower that was standing until just now. */
const rubble = (p: Pixels, x: number, y: number, w: number, h: number, tilt: number) => before(p, q => {
  const t = tilt * w * 0.25; q.poly([[x, y - h + t], [x + w, y - h - t], [x + w + tilt, y], [x + tilt, y]], slab(hex('#d9d2bd'), x, w)); q.poly([[x, y - h + t], [x + w, y - h - t], [x + w, y - h - t + 2], [x, y - h + t + 2]], hex('#f7f3e4'))
  for (let i = 2; i < w - 2; i += 4) q.rect(x + i, y - h * 0.5 - (t * (i - w / 2)) / w, 2, h * 0.5 - 2, hex('#9a9078'))
})

export const DRAGONSMAZE = {
  /** A stag made of sunlight in the leaves: a shining long face with dark eyes, ears straight out, antlers of bark like two great hooks that curl in over it, a blazing ruff, shoulders of big pointed leaves, and a vine down its chest. */
  voiceOfResurgence: { w: 84, h: 84, body: 41, glow: 0.3, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', e = back ? -1 : 1, cx = 42, foot = 82, s = legs(step), d = sink(step) + 2, w = [0, 1, 0, -1][step % 4]
    const bark = hex('#5d5424'), sun = hex('#f3e35a'), gold = hex('#c9b62e'), moss = hex('#8f9a2c'), fern = hex('#5f7a26'), dusk = hex('#39401a'), pale = hex('#fffbd0')
    const X = (u: number) => cx + e * u, tones = [moss, gold, hex('#748a28'), hex('#e6d24a'), hex('#a8a82e'), hex('#748a28')]
    const leg = (q: Pixels, at: Pt[], t: number, lift: number) => { const c = at.map(([x, y], i): Pt => [x, y - (i ? lift : 0)]); limb(q, c, 7.5, lit(gold, t), 4); const [x, y] = c[2]; for (let i = 0; i < 3; i++) q.line(c[1][0] - 2, c[1][1] + i * 3 - 2, c[1][0] + 2, c[1][1] + i * 3 - 3, lit(bark, t)); limb(q, [c[1], c[2]].map(([a, b], i): Pt => [a + 1, b + (i ? 0 : 4)]), 2, lit(bark, t)); q.poly([[x - 2, y - 1], [x + 2, y - 1], [x + 3, foot - lift], [x - 3, foot - lift]], dusk) }
    const maple = (q: Pixels, at: Pt, a: number, len: number, f: RGB) => { leaf(q, at, a - 0.75, len * 0.72, lit(f, 0.84)); leaf(q, at, a + 0.75, len * 0.72, lit(f, 0.84)); leaf(q, at, a, len, f, 0.3) }
    const sprig = (q: Pixels, at: Pt[], n: number) => { const c = curve(at, 6); limb(q, c, 2, bark); for (let i = 1; i <= n; i++) { const k = c[Math.floor((i / n) * (c.length - 1))]; leaf(q, k, (i % 2 ? 0.5 : 2.6) + w * 0.12, 6, i % 3 ? dusk : fern, 0.34) } }
    const antler = (q: Pixels, at: Pt[], t = 1) => {
      const c = curve(at, 8), n = c.length - 1; limb(q, c, 4.6, lit(bark, t), 2); limb(q, c.slice(0, n - 1).map(([x, y]): Pt => [x - 0.6, y - 1]), 1.6, lit(hex('#d8cc5a'), t), 1)
      for (const [i, a] of [[0.34, 1.7], [0.52, 0.3], [0.7, -1.2]]) { const k = c[Math.floor(n * i)]; leaf(q, k, (k[0] < cx === !side ? Math.PI - a : a) + w * 0.15, 6, lit(i === 0.52 ? moss : dusk, t), 0.34) }
    }
    if (side) {
      const hx = 60, hy = 30 + d + w * 0.5
      before(p, q => leg(q, [[26, 56 + d], [22 - s * 3, 66], [24 - s * 6, 77]], 0.68, s < 0 ? 2 : 0)); before(p, q => leg(q, [[50, 56 + d], [52 + s * 3, 66], [51 + s * 6, 77]], 0.68, s > 0 ? 2 : 0))
      before(p, q => antler(q, [[hx - 1, hy - 7], [hx + 4, hy - 9], [hx + 8, hy - 16], [hx + 7, hy - 23], [hx, hy - 25], [hx - 3, hy - 21]].map(([x, y]): Pt => [x + 5, y]), 0.72))
      before(p, q => leg(q, [[22, 56 + d], [19 + s * 3, 66], [21 + s * 6, 77]], 1, s > 0 ? 2 : 0)); before(p, q => leg(q, [[46, 57 + d], [48 - s * 3, 66], [47 - s * 6, 77]], 1, s < 0 ? 2 : 0))
      before(p, q => { leaf(q, [17, 47 + d], 2.5 + w * 0.2, 9, pale, 0.34); leaf(q, [17, 48 + d], 2 + w * 0.2, 8, sun) })
      before(p, q => {
        q.ellipse(22, 52 + d, 9.5, 10, ball(gold, 22, 52 + d, 10, 10)); q.ellipse(34, 52 + d, 16, 9, ball(gold, 34, 51 + d, 16, 9)); q.ellipse(46, 51 + d, 9, 11, gold)
        for (const [u, v, a, l, i] of [[22, 58, 2.2, 10, 2], [32, 57, 2.1, 10, 4], [41, 58, 2, 11, 0], [18, 51, 2.6, 10, 1], [28, 51, 2.5, 13, 5], [38, 52, 2.4, 13, 3], [47, 52, 2.2, 14, 4], [20, 46, 2.95, 10, 4], [30, 45, 2.85, 13, 0], [40, 45, 2.8, 14, 2], [49, 44, 2.6, 14, 1]]) maple(q, [u + 2, v + d], a + (i % 2 ? w : -w) * 0.07, l, tones[i])
      })
      before(p, q => { q.poly([[54, 26 + d], [63, 32 + d], [60, 44 + d], [56, 56 + d], [49, 62 + d], [43, 55 + d], [44, 42 + d]], sun); for (let i = 0; i < 7; i++) leaf(q, [60 - i * 1.6, 36 + i * 3.4 + d], 1.9 + w * 0.08, 9, i % 2 ? pale : sun, 0.3); for (let i = 0; i < 4; i++) leaf(q, [51 - i * 1.5, 32 + i * 5 + d], 2.3, 9, i % 2 ? moss : gold) })
      before(p, q => sprig(q, [[57, 44 + d], [52, 54 + d], [54, 64 + d]], 5))
      before(p, q => leaf(q, [hx - 4, hy - 2], 2.9 + w * 0.15, 11, pale, 0.3))
      before(p, q => { q.poly([[hx - 6, hy - 6], [hx, hy - 8], [hx + 5, hy - 5], [hx + 14, hy + 4], [hx + 14, hy + 8], [hx + 9, hy + 10], [hx + 2, hy + 7], [hx - 5, hy + 5]], (_, y) => (y > hy + 5 ? sun : pale)); q.poly([[hx + 11, hy + 2], [hx + 14, hy + 4], [hx + 14, hy + 7], [hx + 11, hy + 6]], dusk); q.line(hx + 8, hy + 8, hx + 13, hy + 8, dusk); q.rect(hx + 1, hy - 3, 3, 3, dusk); q.rect(hx + 2, hy - 3, 1, 1, WHITE); q.line(hx - 1, hy + 2, hx + 7, hy + 5, sun) })
      before(p, q => antler(q, [[hx - 2, hy - 7], [hx - 10, hy - 8], [hx - 18, hy - 14], [hx - 18, hy - 23], [hx - 9, hy - 27], [hx - 4, hy - 22]])); return
    }
    for (const k of [-1, 1]) before(p, q => leg(q, [[X(k * 7), 58 + d], [X(k * 8), 66], [X(k * 7), 76]], 0.62, s * k < 0 ? 2 : 0))
    for (const k of [-1, 1]) before(p, q => leg(q, [[X(k * 12), 56 + d], [X(k * 13), 66], [X(k * 12), 77]], back ? 0.9 : 1, s * k > 0 ? 3 : 0))
    before(p, q => {
      orb(q, cx, 54 + d, 17, 13, gold)
      for (const k of [-1, 1]) for (const [u, v, a, l, i] of [[8, 60, 1.2, 12, 2], [13, 56, 0.9, 13, 0], [7, 52, 1.1, 14, 1], [14, 48, 0.55, 15, 4], [9, 43, 0.5, 15, 3], [12, 41, -0.25, 13, 2], [7, 39, 0.3, 11, 0]]) { const b = a + w * k * 0.06; maple(q, [X(k * u), v + d], k * e > 0 ? b : Math.PI - b, l, tones[i]) }
    })
    const hy = 31 + d
    const horns = () => { for (const k of [-1, 1]) before(p, q => antler(q, [[X(k * 4), hy - 8], [X(k * 13), hy - 7], [X(k * 24), hy - 3], [X(k * 31), hy - 11], [X(k * 28), hy - 22], [X(k * 18), hy - 27 + w * k * 0.5], [X(k * 12), hy - 22]])) }
    const ears = () => { for (const k of [-1, 1]) before(p, q => { const a = 0.22 + (k > 0 ? w : -w) * 0.14, r = k * e > 0 ? a : Math.PI - a; leaf(q, [X(k * 5), hy - 2], r, 13, pale, 0.28) }) }
    if (back) {
      before(p, q => { q.poly([[cx - 8, 30 + d], [cx + 8, 30 + d], [cx + 11, 46 + d], [cx, 56 + d], [cx - 11, 46 + d]], gold); for (let i = 0; i < 9; i++) maple(q, [cx - 6 + (i % 3) * 6, 32 + Math.floor(i / 3) * 6 + d], 1.57 + ((i % 3) - 1) * 0.5, 11, tones[(i * 5 + 2) % 6]) })
      before(p, q => { leaf(q, [cx, 55 + d], 1.57 + w * 0.25, 13, pale, 0.34); leaf(q, [cx, 55 + d], 1.57 + w * 0.25, 9, sun, 0.3) }); ears()
      before(p, q => { q.ellipse(cx, hy, 6.5, 8.5, ball(sun, cx, hy, 7, 9)); for (let i = 0; i < 3; i++) leaf(q, [cx + (i - 1) * 3, hy + 2], 1.57, 9, i % 2 ? gold : moss) }); horns(); return
    }
    before(p, q => { for (let i = 0; i < 14; i++) { const r = Math.floor(i / 5), u = ((i % 5) - 2) * (5 - r); leaf(q, [X(u), 54 - r * 7 + d], 1.57 - u * 0.05 + w * 0.05, 14, i % 2 ? pale : sun, 0.34) } q.ellipse(cx, 42 + d, 9, 8, sun) })
    before(p, q => sprig(q, [[X(7), 40 + d], [X(5), 50 + d], [X(-1), 60 + d], [X(1), 74]], 8)); horns(); ears()
    before(p, q => {
      for (const k of [-1, 1]) q.poly([[cx + k * 2, hy - 8], [cx + k * 6, hy - 8], [cx + k * 6, hy - 14]], sun)
      q.poly([[cx - 6, hy - 9], [cx + 6, hy - 9], [cx + 7, hy - 3], [cx + 5, hy + 5], [cx + 5, hy + 10], [cx + 2, hy + 13], [cx - 2, hy + 13], [cx - 5, hy + 10], [cx - 5, hy + 5], [cx - 7, hy - 3]], x => (x > cx + 2 ? sun : pale))
      q.poly([[cx - 4, hy + 5], [cx + 4, hy + 5], [cx + 2, hy + 9], [cx - 2, hy + 9]], dusk); q.rect(cx - 3, hy + 11, 6, 1, bark); q.rect(cx - 1, hy + 9, 2, 2, bark); for (const k of [-1, 1]) { q.rect(cx + (k > 0 ? 4 : -7), hy - 3, 3, 4, dusk); q.rect(cx + (k > 0 ? 4 : -7) + 1, hy - 3, 1, 1, WHITE) } q.line(cx - 1, hy - 6, cx - 1, hy + 3, WHITE)
    })
  }, spark(p, view, step) { for (let i = 0; i < 11; i++) { const x = 8 + ((i * 29 + 7) % 68) + (view === 'back' ? 1 : 0), y = 12 + ((i * 23 - step * 3 + 90) % 60); if ((i + step) % 4) { p.set(x, y, hex(i % 2 ? '#fff6a0' : '#f3e35a')); if (i % 3 === 0) p.rect(x, y, 2, 2, hex('#fffbd0')) } } } },

  /** An ogre with two heads that agree on very little: a pale mountain of muscle under green tattoos, dark faces with tusks like hooks, one looking at you and the other at something to hit, a slate on one shoulder, a red cloth with skulls at the hip, and a black axe tied to his fist. */
  ruricTharTheUnbowed: { w: 118, h: 88, body: 37, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', e = back ? -1 : 1, cx = 63, foot = 86, s = legs(step), d = sink(step), X = (u: number) => (back ? 55 : cx) + e * u
    const skin = hex('#d6b78c'), tan = hex('#ecd3a6'), umber = hex('#97754f'), ink = hex('#55764a'), face = hex('#55464c'), mane = hex('#241f26'), horn = hex('#8f949c'), slate = hex('#59646e'), cloth = hex('#96202a'), iron = hex('#3c3a42'), bone = hex('#e8dcbc')
    const P = (q: Pixels, pts: Pt[], f: Fill) => q.poly(pts.map(([u, v]) => [X(u), v + d] as Pt), f), T = (q: Pixels, pts: Pt[]) => thread(q, pts.map(([u, v]) => [X(u), v + d] as Pt), ink)
    const flesh = (x: number, y: number, rx: number, ry: number): Fill => (a, b) => { const t = ((a - x) / rx) * 0.6 + ((b - y) / ry) * 0.7; return t < -0.35 ? tan : t > 0.5 ? umber : skin }
    const leg = (q: Pixels, x: number, x1: number, lift: number, t: number) => {
      const f = foot - lift, c = (r: Fill): Fill => (a, b) => lit(typeof r === 'function' ? r(a, b)! : r, t)
      limb(q, [[x, 58 + d], [(x + x1) / 2 + (side ? 3 : 0), 70 - lift]], 17, c(flesh(x, 62, 9, 16)), 13); limb(q, [[(x + x1) / 2 + (side ? 3 : 0), 70 - lift], [x1, f - 4]], 12.5, c(flesh(x1, 74, 8, 14)), 10)
      for (const v of [64, 67]) q.line(x - 6, v, x + 6, v + 2, lit(ink, t)); q.line(x1 - 4, 76 - lift, x1 + 4, 75 - lift, lit(ink, t))
      q.poly([[x1 - 7, f - 5], [x1 + (side ? 6 : 6), f - 5], [x1 + (side ? 12 : 8), f], [x1 - (side ? 7 : 8), f]], c(flesh(x1, f - 3, 9, 5))); for (let i = 0; i < 3; i++) q.rect(side ? x1 + 9 - i * 3 : x1 - 5 + i * 4, f - 2, 2, 2, lit(iron, t))
    }
    // A face from the front: a brow, two coals, a short snarl and two pairs of tusks that hook upward.
    const full = (x: number, y: number) => {
      before(p, q => { for (const [u, v] of [[-8, -4], [-5, -9], [0, -11], [5, -9], [8, -4]]) bar(q, [x + u * 0.5, y + v * 0.4], [x + u * 1.1, y + v], 4, mane, 1) })
      before(p, q => { q.ellipse(x, y, 7.5, 8, ball(face, x, y, 7.5, 8)); if (back) { q.ellipse(x, y - 1, 6.5, 7, mane); for (const u of [-3, 0, 3]) q.line(x + u, y, x + u * 1.3, y + 8, mane, 2); return } q.rect(x - 6, y - 3, 12, 2, mane); for (const u of [-4, 2]) { q.rect(x + u, y - 1, 3, 2, hex('#ff7a2a')); q.rect(x + u + 1, y - 1, 1, 1, hex('#ffe6a0')) } q.rect(x - 1, y + 1, 3, 2, lit(face, 1.35)); q.rect(x - 4, y + 3, 8, 4, hex('#6a1a1c')); for (const u of [-4, -2, 1, 3]) q.rect(x + u, y + 3, 1, 1, bone); for (const u of [-3, 0, 2]) q.rect(x + u, y + 6, 1, 1, bone) })
      for (const k of [-1, 1]) before(p, q => { limb(q, curve([[x + k * 7, y + 6], [x + k * 12, y + 5], [x + k * 15, y - 1], [x + k * 12, y - 10]], 5), 4.2, horn, 1.4); if (!back) limb(q, curve([[x + k * 5, y + 5], [x + k * 9, y + 2], [x + k * 9, y - 4]], 4), 2.4, lit(horn, 1.3), 1) })
    }
    // The same in profile, looking one way.
    const turned = (x: number, y: number, k: number, blind = false) => {
      before(p, q => { for (const [u, v] of [[-3, -9], [-7, -8], [-10, -3], [-10, 2]]) bar(q, [x + k * u * 0.4, y + v * 0.4], [x + k * u, y + v], 4.5, mane, 1) })
      before(p, q => { q.ellipse(x, y, 7.5, 7, ball(face, x, y, 8, 7)); q.poly([[x + k * 2, y - 4], [x + k * 9, y - 1], [x + k * 11, y + 4], [x + k * 8, y + 8], [x, y + 7]], lit(face, 1.12)); if (blind) return; q.rect(x + k * 4 - 1, y - 4, 4, 2, mane); q.rect(x + k * 4 - 1, y - 2, 3, 2, hex('#ff7a2a')); q.line(x + k * 4, y + 4, x + k * 10, y + 4, hex('#3a1014'), 1); q.rect(x + k * 9, y + 1, 1, 1, mane); for (const u of [5, 8]) q.rect(x + k * u, y + 4, 1, 2, bone) })
      before(p, q => { limb(q, curve([[x + k * 4, y + 7], [x + k * 12, y + 9], [x + k * 17, y + 3], [x + k * 16, y - 7]], 5), 4.6, horn, 1.4) }); before(p, q => limb(q, curve([[x + k * 5, y + 5], [x + k * 10, y + 5], [x + k * 12, y - 3]], 4), 3, lit(horn, 1.2), 1))
    }
    const skull = (q: Pixels, x: number, y: number) => { q.ellipse(x, y, 3.6, 3.4, bone); q.rect(x - 2, y + 2, 4, 3, lit(bone, 0.85)); q.rect(x - 2, y, 1, 2, INK); q.rect(x + 1, y, 1, 2, INK) }
    // The fist with the axe in it: wrappings with hooks on, and a great crude blade at the end of a short haft.
    const axe = (x: number, y: number, k: number) => {
      before(p, q => bar(q, [x - k * 5, y - 4], [x + k * 18, y + 14], 4, hex('#6a4a34')))
      before(p, q => { const B = (at: Pt[]): Pt[] => at.map(([u, v]) => [x + k * u, y + v]); q.poly(B([[10, 5], [15, 1], [21, -1], [24, 6], [24, 14], [20, 21], [13, 25], [5, 25], [8, 19], [9, 14]]), iron); q.poly(B([[21, -1], [24, 6], [24, 14], [20, 21], [13, 25], [5, 25], [13, 21], [18, 17], [21, 11], [21, 6]]), hex('#a3a0aa')); q.line(x + k * 12, y + 7, x + k * 17, y + 12, hex('#6b6872'), 2); for (const [u, v] of [[23, 9], [18, 21]]) q.rect(x + k * u, y + v, 2, 2, iron) })
      before(p, q => { q.ellipse(x, y, 6.5, 6, ball(iron, x, y, 7, 6)); for (let i = 0; i < 3; i++) q.line(x - 5, y - 3 + i * 3, x + 5, y - 2 + i * 3, hex('#85796c')); bar(q, [x, y + 5], [x + k, y + 11], 3, iron, 1); bar(q, [x - k * 4, y + 4], [x - k * 5, y + 10], 3, iron, 1) })
    }
    const arm = (q: Pixels, a: Pt, b: Pt, c: Pt) => { limb(q, [a, b], 16, flesh(a[0], a[1], 12, 16), 12); limb(q, [b, c], 12.5, flesh(b[0], b[1], 9, 12), 9) }
    const claw = (x: number, y: number, k: number) => before(p, q => { bar(q, [x - k * 2, y - 7], [x, y], 10, slab(iron, x - 5, 10), 11); q.line(x - 5, y - 4, x + 5, y - 4, hex('#85796c')); for (const u of [-5, -1.5, 2, 5]) limb(q, [[x + u * 0.8, y + 1], [x + u * 1.35, y + 6], [x + u * 1.5 - k, y + 12]], 2.8, u === 2 || u === -5 ? lit(iron, 1.2) : iron, 1); bar(q, [x + k * 4, y - 5], [x + k * 9, y - 9], 3, iron, 1) })
    if (side) {
      const C = 54, L = (pts: Pt[]) => pts.map(([u, v]): Pt => [C + u, v + d])
      before(p, q => arm(q, [C + 5, 32 + d], [C + 13 - s * 2, 43 + d], [C + 20 - s * 4, 48 + d])); claw(C + 23 - s * 4, 53 + d, 1)
      before(p, q => leg(q, C + 2, C + 2 - s * 9, s < 0 ? 3 : 0, 0.72)); before(p, q => leg(q, C - 1, C - 1 + s * 9, s > 0 ? 3 : 0, 1))
      turned(C + 5, 14 + d, 1)
      before(p, q => { q.poly(L([[-14, 27], [-6, 18], [6, 18], [15, 27], [17, 38], [13, 52], [-10, 54], [-13, 42]]), flesh(C, 36, 16, 20)); for (const v of [30, 34, 46, 49]) thread(q, L([[5, v], [11, v + 2], [16, v - 1]]), ink) })
      before(p, q => { q.poly(L([[-11, 50], [14, 49], [15, 55], [12, 69], [7, 62], [0, 70], [-7, 63], [-13 - s, 72], [-14, 58]]), slab(cloth, C - 13, 28)); q.rect(C - 11, 50 + d, 25, 2, hex('#4e1016')) }); before(p, q => skull(q, C + 6, 56 + d))
      turned(C + 14, 29 + d, 1)
      const b: Pt = [C - 9 - s * 2, 46 + d], h: Pt = [C - 3 + s * 5, 57 + d]
      before(p, q => { arm(q, [C - 7, 33 + d], b, h); for (const i of [0, 3]) q.line(b[0] - 5, b[1] - 2 + i, b[0] + 5, b[1] + i, ink) })
      before(p, q => { q.poly(L([[-17, 42], [-16, 28], [-8, 21], [2, 25], [4, 36], [-6, 38]]), slab(slate, C - 17, 21)); q.line(C - 15, 31 + d, C - 7, 24 + d, lit(slate, 1.5)); q.line(C - 14, 38 + d, C + 1, 31 + d, lit(slate, 0.6)) }); axe(h[0] + 2, h[1] + 2, 1); return
    }
    for (const k of [-1, 1]) before(p, q => leg(q, X(k * 10), X(k * 13 + (k > 0 ? 1 : 0)), s * k > 0 ? 3 : 0, k * e < 0 ? 1 : 0.9))
    before(p, q => { P(q, [[10, 52], [22, 52], [34, 57 + s], [42, 54 - s], [38, 61 - s], [28, 63 + s], [14, 62]], lit(cloth, 0.8)) })
    if (back) { turned(X(-15), 21 + d, -e, true); full(X(6), 15 + d) }
    const L: Pt[] = [[X(-24), 35 + d], [X(-30), 46 + d + s], [X(-35), 54 + d + s * 2]], R: Pt[] = [[X(27), 33 + d], [X(36), 43 + d - s], [X(40), 50 + d - s * 2]]
    before(p, q => { arm(q, R[0], R[1], R[2]); for (const i of [0, 3, 6]) thread(q, [[R[0][0] - 6, R[0][1] + i - 2], [R[0][0], R[0][1] + i + 1], [R[0][0] + 7, R[0][1] + i - 3]], ink); q.line(R[1][0] - 5, R[1][1] + 1, R[1][0] + 5, R[1][1] - 3, cloth) }); claw(R[2][0] + e * 2, R[2][1] + 4, e)
    before(p, q => {
      P(q, [[-24, 30], [-16, 22], [-4, 20], [14, 20], [25, 24], [28, 33], [21, 42], [15, 54], [-13, 54], [-16, 43], [-25, 38]], flesh(X(2) - 2, 36, 27, 22))
      if (back) { q.rect(X(1), 24 + d, 2, 28, umber); for (const k of [-1, 1]) { T(q, [[k * 5, 26], [k * 12, 32], [k * 7, 40]]); T(q, [[k * 8, 25], [k * 15, 32], [k * 10, 42]]); T(q, [[k * 4, 46], [k * 9, 48], [k * 13, 46]]) } return }
      thread(q, [[X(-14), 35 + d], [X(-6), 39 + d], [X(3), 36 + d], [X(12), 39 + d], [X(21), 35 + d]], umber); q.line(X(3), 24 + d, X(3), 51 + d, umber); for (const v of [43, 48]) q.line(X(-4), v + d, X(10), v + d, umber)
      for (const i of [0, 3]) { T(q, [[10 + i, 23], [14 + i, 29], [11 + i, 35]]); T(q, [[-10 - i, 41], [-7 - i, 46], [-9 - i, 52]]); T(q, [[13, 42 + i], [9, 45 + i], [12, 50 + i]]); T(q, [[-4 - i, 23], [-9 - i, 29], [-6 - i, 34]]) }
    })
    before(p, q => { P(q, [[-17, 51], [18, 51], [21, 60], [14, 66], [8, 62], [5, 74 + s], [-2, 66], [-7, 73 - s], [-12, 64], [-20, 64]], slab(cloth, X(0) - 18, 38)); P(q, [[-17, 51], [18, 51], [18, 53], [-17, 53]], hex('#4e1016')); q.line(X(-4), 55 + d, X(-6), 69 + d, lit(cloth, 0.66)); q.line(X(6), 55 + d, X(5), 70 + d, lit(cloth, 0.66)) })
    if (!back) { before(p, q => skull(q, X(20), 52 + d)); before(p, q => skull(q, X(13), 57 + d)) }
    before(p, q => { arm(q, L[0], L[1], L[2]); for (const i of [0, 3]) q.line(L[1][0] - 6, L[1][1] - 2 + i, L[1][0] + 5, L[1][1] - 4 + i, ink) })
    before(p, q => { P(q, [[-18, 23], [-13, 30], [-20, 38], [-35, 46], [-36, 38], [-29, 28]], slab(slate, X(e > 0 ? -36 : -13), 23)); q.line(X(-34), 39 + d, X(-20), 26 + d, lit(slate, 1.5)); q.line(X(-32), 43 + d, X(-16), 32 + d, lit(slate, 0.6)) })
    axe(L[2][0] - e, L[2][1] + 3, -e); if (!back) { turned(X(-14), 21 + d, -1); full(X(6), 15 + d) }
  } },

  /** The Baron in his treasury: a pale smirk under a black skullcap with a golden band, a white breastplate edged with gold and one shoulder like a beehive, a plum-colored coil behind his neck, one hand on his hip, a red ribbon behind him, and a long knotted staff with two golden prongs. */
  bloodBaronOfVizkopa: { w: 76, h: 76, body: 42, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', e = back ? -1 : 1, cx = 40, s = legs(step), d = sink(step), w = [0, 1.5, 0, -1.5][step % 4], X = (u: number) => (back ? 36 : cx) + e * u
    const white = hex('#f0e6d2'), shade = hex('#bfa98c'), gold = hex('#d9962e'), black = hex('#2b212c'), cream = hex('#ecc877'), plum = hex('#6c4a72'), skin = hex('#f0cfae'), red = hex('#c42a2c'), brown = hex('#6d3c1e')
    const P = (q: Pixels, pts: Pt[], f: Fill) => q.poly(pts.map(([u, v]) => [X(u), v + d] as Pt), f), L = (q: Pixels, a: Pt, b: Pt, f: RGB, k = 1) => q.line(X(a[0]), a[1] + d, X(b[0]), b[1] + d, f, k)
    const staff = ([x0, y0]: Pt, [x1, y1]: Pt, k: number) => {
      before(p, q => { const n = 26; bar(q, [x0, y0], [x1, y1], 3, brown); for (let i = 1; i < n; i += 2) { const t = i / n; q.rect(x0 + (x1 - x0) * t - 1, y0 + (y1 - y0) * t, 3, 1, i % 4 === 1 ? gold : hex('#94622c')) } })
      before(p, q => { q.poly([[x1 - k * 5, y1 + 1], [x1 - k * 5, y1 - 6], [x1 - k, y1 - 1], [x1 + k * 1, y1 - 7], [x1 + k * 8, y1 - 15], [x1 + k * 7, y1 - 5], [x1 + k * 3, y1 + 4], [x1 - k * 2, y1 + 4]], gold); q.poly([[x1 + k * 1, y1 - 3], [x1 + k * 7, y1 - 12], [x1 + k * 5, y1 - 5], [x1 + k * 2, y1 + 1]], brown); q.line(x1 - k * 5, y1 - 5, x1 - k * 4, y1, hex('#ffe08a')) }); before(p, q => { const a: Pt = [x1 + (x0 - x1) * 0.16, y1 + (y0 - y1) * 0.16]; q.rect(a[0] - 3, a[1], 6, 2, gold); q.poly([[a[0], a[1] + 2], [a[0] + 4, a[1] + 3], [a[0] + 3, a[1] + 8]], red) })
    }
    const ribbon = (at: Pt[]) => before(p, q => { const c = curve(at, 8), n = c.length - 1, h = (i: number) => 1 + (i / n) * 4.5, k = Math.sign(at[3][0] - at[0][0]); q.poly([...c.map(([x, y], i): Pt => [x, y - h(i)]), [c[n][0] + k * 4, c[n][1] - 1], [c[n][0] - k * 2, c[n][1] + 1], [c[n][0] + k * 3, c[n][1] + 6], [c[n][0] - k * 3, c[n][1] + 6], ...[...c].reverse().map(([x, y], i): Pt => [x, y + h(n - i)])], (x, y) => { const i = Math.max(0, Math.min(n, Math.round(((x - at[0][0]) / (at[3][0] - at[0][0])) * n))); return y < c[i][1] - h(i) * 0.3 ? hex('#e0503c') : y > c[i][1] + h(i) * 0.4 ? hex('#8a1c24') : red }) })
    const boots = (q: Pixels, x: number, lift: number, t: number) => { q.rect(x - 3, 62, 6, 9 - lift, lit(black, t * 1.2)); q.rect(x - 3, 70 - lift, side ? 8 : 6, 4, lit(black, t)); q.rect(x - 3, 69 - lift, 6, 1, gold) }
    if (side) {
      const C = 36, S = (q: Pixels, pts: Pt[], f: Fill) => q.poly(pts.map(([u, v]) => [C + u, v + d] as Pt), f)
      ribbon([[C - 3, 45 + d], [C - 12, 48 + d + w], [C - 19, 46 + d - w], [C - 27, 53 + d + w]])
      before(p, q => boots(q, C + 1 - s * 5, s < 0 ? 2 : 0, 0.8)); before(p, q => boots(q, C - 1 + s * 5, s > 0 ? 2 : 0, 1))
      before(p, q => { S(q, [[-7, 42], [6, 42], [8 + Math.max(0, s * 3), 65], [-10 + Math.min(0, s * 2), 66]], slab(black, C - 9, 18)); S(q, [[4, 43], [7, 43], [9 + Math.max(0, s * 3), 65], [5 + s, 66]], cream); for (const u of [-3, 1]) q.line(C + u, 46 + d, C + u * 1.3 + s, 65 + d, gold) })
      before(p, q => { S(q, [[-7, 26], [5, 25], [9, 31], [8, 39], [6, 44], [-6, 44]], (x, y) => (y > 39 + d ? black : x > C + 4 ? white : shade)); q.line(C + 4, 27 + d, C + 4, 39 + d, gold); q.rect(C - 6, 41 + d, 13, 3, hex('#58424a')); q.rect(C + 4, 41 + d, 3, 4, gold) })
      staff([C + 19 + s, 73], [C + 13, 17 + d], 1)
      const hx = C + 4, hy = 16 + d
      before(p, q => { for (const [u, v, r] of [[-9, 4, 4], [-7, 8, 4.4], [-3, 10, 4]]) orb(q, hx + u, hy + v, r, r * 0.85, plum) })
      before(p, q => { q.rect(hx - 5, hy - 4, 10, 12, skin); q.poly([[hx + 4, hy], [hx + 7, hy + 4], [hx + 4, hy + 5]], skin); q.rect(hx + 1, hy + 7, 5, 3, skin); q.rect(hx - 6, hy - 1, 5, 8, black); q.rect(hx - 1, hy + 2, 2, 5, black); q.ellipse(hx - 0.5, hy - 4, 6.6, 6, ball(black, hx, hy - 4, 7, 6)); q.rect(hx - 6, hy - 2, 12, 3, gold); for (let i = 0; i < 4; i++) q.rect(hx - 5 + i * 3, hy - 1, 1, 1, brown); q.rect(hx + 2, hy + 1, 4, 1, INK); q.rect(hx + 3, hy + 2, 2, 2, hex('#4f8a5c')); q.line(hx + 2, hy + 7, hx + 5, hy + 6, hex('#8c2a2a')); q.rect(hx + 4, hy + 7, 1, 1, WHITE) })
      before(p, q => { limb(q, [[C - 1, 33 + d], [C + 1, 40 + d], [C + 11, 38 + d]], 7, white, 5.4); bar(q, [C + 9, 38 + d], [C + 13, 37 + d], 6, black); orb(q, C + 15, 36 + d, 3.2, 3.2, skin) })
      before(p, q => { S(q, [[-10, 38], [-10, 29], [-4, 24], [4, 27], [6, 37], [-2, 40]], white); for (const v of [31, 34, 37]) q.line(C - 10, v + d, C + 5, v - 1 + d, v === 34 ? brown : gold, 1); q.line(C - 9, 29 + d, C - 4, 25 + d, WHITE) }); return
    }
    if (!back) ribbon([[X(7), 45 + d], [X(15), 50 + d + w], [X(23), 47 + d - w], [X(31), 54 + d + w]])
    for (const k of [-1, 1]) before(p, q => boots(q, X(k * 4.5), s * k > 0 ? 3 : 0, k * e < 0 ? 1 : 0.8))
    before(p, q => {
      P(q, [[-7, 42], [8, 42], [13 + s, 65], [8, 67], [-9, 67], [-14 + s, 64]], slab(black, X(0) - 13, 27))
      if (back) { for (const u of [-5, 0, 5]) L(q, [u, 46], [u * 1.7 + s, 65], gold); return }
      P(q, [[-3, 44], [4, 44], [6 + s, 67], [-4 + s, 67]], (x, y) => (x > X(2) ? hex('#c8973f') : (x + y) % 9 === 0 ? gold : cream)); L(q, [-4, 46], [-6 + s, 66], gold); L(q, [5, 46], [8 + s, 66], gold); L(q, [8, 48], [11 + s, 64], hex('#8a5226'))
    })
    if (back) { const k = [0, 1.5, 0, -1.5][step % 4]; ribbon([[X(7), 45 + d], [X(14), 50 + d + k], [X(21), 47 + d - k], [X(29), 54 + d + k]]) }
    before(p, q => { P(q, [[6, 24], [15, 26], [12, 32], [4, 30]], plum); if (back) for (const u of [-5, 0, 5]) orb(q, X(u), 25 + d, 4, 3.6, plum); else for (const [u, v] of [[6, 16], [9, 19], [11, 23]]) orb(q, X(u), v + d, 4, 3.6, plum) })
    // The arm on the hip, in a wide white sleeve.
    before(p, q => { limb(q, [[X(13), 34 + d], [X(19), 41 + d], [X(15), 45 + d]], 7.5, slab(white, X(16) - 5, 10), 6); bar(q, [X(16), 44 + d], [X(11), 46 + d], 5.4, black); orb(q, X(9), 46 + d, 3.2, 2.6, skin) })
    before(p, q => {
      P(q, [[-9, 27], [-4, 25], [7, 25], [12, 29], [10, 39], [8, 45], [-7, 45], [-9, 38]], (x, y) => (y > 38 + d ? black : (x - X(0)) * e > 5 ? shade : white)); if (back) { L(q, [0, 28], [0, 38], shade); L(q, [-8, 38], [9, 38], gold); q.rect(X(0) - 7, 42 + d, 15, 2, gold); return }
      L(q, [-9, 29], [-6, 38], gold); L(q, [3, 29], [3, 38], gold, 2); for (let i = 0; i < 3; i++) q.rect(X(3), 30 + i * 3 + d, 1, 1, brown); L(q, [-6, 38], [7, 38], gold); L(q, [-5, 28], [3, 28], gold, 2); q.rect(X(-3), 36 + d, 3, 2, gold); for (const u of [-5, -2, 1]) q.rect(X(u), (u === -2 ? 34 : 35) + d, 1, 1, gold)
      q.rect(X(-8), 42 + d, 17, 2, hex('#58424a')); q.ellipse(X(0.5), 44 + d, 4, 3.6, gold); q.ellipse(X(0.5), 44 + d, 2.8, 2.5, black); q.rect(X(0), 43 + d, 1, 3, cream)
    })
    before(p, q => { P(q, [[5, 30], [9, 24], [16, 25], [22, 33], [21, 39], [9, 38]], (x, y) => { const v = y - d; return v > 36 ? gold : v === 35 || v === 32 ? brown : v > 32 ? gold : (x - X(18)) * e > 0 ? shade : white }); L(q, [10, 25], [16, 27], WHITE); for (let i = 0; i < 5; i++) q.rect(X(10 + i * 2.4), 37 + d, 1, 1, brown) })
    staff([X(-25), 73], [X(-16), 20 + d], e)
    before(p, q => { limb(q, [[X(-9), 31 + d], [X(-14), 41 + d], [X(-19), 39 + d]], 7.5, white, 5.6); bar(q, [X(-17.5), 41 + d], [X(-18.5), 35 + d], 6, black); bar(q, [X(-18), 39 + d], [X(-18.2), 38 + d], 6, white) }); before(p, q => { orb(q, X(-18.5), 33 + d, 3.6, 3.2, skin); q.line(X(-20), 33 + d, X(-17), 33 + d, lit(skin, 0.7)) })
    before(p, q => { P(q, [[-11, 33], [-11, 28], [-6, 25], [-3, 29], [-7, 34]], white); L(q, [-11, 33], [-7, 34], gold) })
    const hx = X(-1), hy = 17 + d
    before(p, q => {
      if (back) { q.rect(hx - 6, hy - 2, 12, 10, black); q.ellipse(hx, hy - 4, 7, 6.4, ball(black, hx, hy - 4, 7, 6)); q.rect(hx - 6, hy - 2, 13, 3, gold); return }
      q.rect(hx - 6, hy - 2, 12, 9, skin); q.poly([[hx - 6, hy + 7], [hx + 6, hy + 7], [hx + 2, hy + 11], [hx - 3, hy + 11]], skin); q.rect(hx + 4, hy - 1, 2, 7, lit(skin, 0.78)); q.rect(hx - 7, hy, 2, 5, black); q.rect(hx + 5, hy, 2, 7, black)
      q.ellipse(hx, hy - 4, 7, 6.4, ball(black, hx, hy - 4, 7, 6)); q.rect(hx - 7, hy - 3, 14, 3, gold); for (let i = 0; i < 4; i++) q.rect(hx - 5 + i * 3, hy - 2, 1, 1, brown); q.poly([[hx - 2, hy], [hx + 2, hy], [hx, hy + 2]], gold)
      q.line(hx - 5, hy + 1, hx - 2, hy + 2, INK); q.line(hx + 2, hy + 2, hx + 5, hy + 0, INK); for (const u of [-4, 2]) { q.rect(hx + u, hy + 3, 2, 2, hex('#4f8a5c')); q.rect(hx + u + (u < 0 ? 0 : 0), hy + 3, 1, 2, INK) } q.rect(hx - 1, hy + 4, 1, 2, lit(skin, 0.75)); q.line(hx - 3, hy + 8, hx + 2, hy + 8, hex('#8c2a2a')); q.line(hx + 2, hy + 7, hx + 4, hy + 6, hex('#8c2a2a')); q.rect(hx - 2, hy + 8, 1, 2, WHITE); q.rect(hx + 1, hy + 8, 1, 2, WHITE)
    })
  } },

  /** A hydra rearing out of the white towers it has just been through: thick olive necks plated brown underneath, a red seam and black quills down their backs, and on the biggest, arched like a hook, a horned shell of a head with coals for eyes and a red web in its jaws. */
  savagebornHydra: { w: 116, h: 98, body: 40, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', e = back ? -1 : 1, X = (u: number) => 58 + e * u, d = sink(step), w = (i: number) => Math.sin(step * 1.57 + i * 1.7) * 2, g = (i: number) => [0, 2, 3, 1][(step + i) % 4]
    const at = (i: number, pts: Pt[]): Pt[] => pts.map(([u, y], j): Pt => { const t = j / (pts.length - 1); return [X(u + w(i) * t), y + (w(i + 2) * 0.7 + d * 0.5) * Math.sin(t * 2)] })
    const dust = hex('#a98c5c')
    const ground = () => { before(p, q => { for (const [u, r, v] of [[-42, 9, 5], [-26, 12, 8], [-8, 13, 6], [12, 12, 8], [28, 12, 6], [42, 9, 5]]) q.ellipse(X(u), 95, r, v + ((u + 90 + step) % 2), (x, y) => (y > 95 ? null : y < 91 && (x + y) % 2 ? lit(dust, 1.25) : y > 93 ? lit(dust, 0.84) : dust)) }); rubble(p, X(-34) - 9, 95, 16, 13, 1); rubble(p, X(33) - 7, 95, 18, 10, -1); rubble(p, X(4) - 6, 96, 12, 8, 1) }
    if (side) {
      neck(p, at(4, [[-44, 86], [-42, 76], [-32, 68], [-22, 76], [-18, 86]]), 11, 15, 1, { dim: 0.8, from: 0.1, long: 8 })
      const A = neck(p, at(1, [[-4, 86], [-34, 66], [-42, 46], [-38, 28], [-29, 24]]), 15, 10, 1, { dim: 0.84, rings: true }); snap(p, A, -0.15, 1, 1, g(1), false, 0.9)
      const B = neck(p, at(2, [[10, 86], [20, 80], [30, 72], [37, 73]]), 15, 10, 1); snap(p, B, -0.2, 1, 0.95, g(2) * 0.5)
      const M = neck(p, at(0, [[-8, 86], [-24, 76], [-26, 52], [-12, 37], [6, 38], [14, 46]]), 20, 14, 1, { long: 13 }); snap(p, M, -0.45, 1, 1.55, g(0)); ground(); return
    }
    const A = at(1, [[10, 86], [20, 68], [16, 46], [20, 28], [29, 24]]), B = at(2, [[-12, 86], [-30, 78], [-40, 60], [-36, 42], [-41, 34]]), M = at(0, [[-6, 86], [-22, 76], [-24, 52], [-10, 37], [7, 38], [15, 46]]), loop = at(3, [[8, 86], [14, 78], [26, 70], [38, 78], [42, 86]])
    const main = () => { const m = neck(p, M, 20, 14, e, { long: 13 }); snap(p, m, -0.45, e, 1.55, g(0), back) }
    if (back) main()
    snap(p, neck(p, A, 15, 10, e, { dim: back ? 1 : 0.84, rings: true }), -0.1, e, 1, g(1), back, back ? 1 : 0.9); snap(p, neck(p, B, 15, 10, -e, { dim: back ? 1 : 0.88 }), -0.1, -e, 1, g(2), back)
    neck(p, loop, 15, 11, e, { from: 0.1, long: 8 }); if (!back) main(); ground()
  } },

  /** A black knight of a demon with all the time in the world: a skull of a face, two thick horns up and two thin ones curling out and down, a breastplate that shines violet, shoulders in layers of thorns, one claw hanging, a ragged brown cloak, and a tall spear hooked at both ends. */
  masterOfCruelties: { w: 84, h: 96, body: 42, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', e = back ? -1 : 1, foot = 94, s = legs(step), d = sink(step), w = [0, 1.5, 0, -1.5][step % 4], X = (u: number) => (back ? 46 : 38) + e * u
    const iron = hex('#4a3643'), dark = hex('#2c2029'), face = hex('#64393c'), shine = hex('#9d93c4'), blood = hex('#7c3b3c'), horn = hex('#6d4a50'), tip = hex('#b0939a'), cloak = hex('#96683a'), ash = hex('#5c3d28')
    const P = (q: Pixels, pts: Pt[], f: Fill) => q.poly(pts.map(([u, v]) => [X(u), v + d] as Pt), f), M = (pts: Pt[]) => pts.map(([u, v]): Pt => [X(u), v + d])
    const metal = (x: number, y: number, rx: number, ry: number): Fill => (a, b) => { const t = ((a - x) / rx) * 0.55 + ((b - y) / ry) * 0.65; return t < -0.72 ? shine : t < -0.3 ? hex('#6d5568') : t > 0.35 ? dark : iron }
    const tatter = (q: Pixels, pts: Pt[]) => q.poly(pts, (x, y) => { const t = Math.sin(x * 0.75 + y * 0.05) + Math.sin(x * 0.31 - y * 0.08); return t < -0.9 ? ash : t > 1.1 ? lit(cloak, 1.15) : y > 70 + Math.sin(x) * 3 ? lit(cloak, 0.76) : cloak })
    const leg = (q: Pixels, x: number, x1: number, lift: number, t: number) => {
      const f = foot - lift, k: Pt = [(x + x1) / 2 + (side ? 2 : 0), 72 - lift], m = (a: Fill): Fill => (u, v) => lit(typeof a === 'function' ? a(u, v)! : a, t)
      limb(q, [[x, 56 + d], k], 11, m(metal(x, 62, 6, 12)), 9); limb(q, [k, [x1, f - 5]], 9, m(metal(k[0], 82, 5, 12)), 7); q.poly([[k[0] - 5, k[1] - 3], [k[0], k[1] - 7], [k[0] + 5, k[1] - 3], [k[0], k[1] + 5]], m(hex('#7d6680'))); q.poly([[x1 - 5, f - 5], [x1 + 5, f - 5], [x1 + (side ? 11 : 6), f], [x1 - 6, f]], m(slab(iron, x1 - 6, 14)))
    }
    const thorns = (q: Pixels, u: number, v: number, k: number, big: number) => { for (let i = 2; i >= 0; i--) { const y = v + i * 5; for (const [a, b] of [[0, -2], [-3, 1]]) limb(q, curve([[X(u + k * (4 + a) * big), y + b + 1 + d], [X(u + k * (10 - i + a) * big), y + b - 1 + d], [X(u + k * (16 - i * 1.5 + a) * big), y + b - 5 + d + w * 0.3]], 4), 3.6, a ? iron : blood, 0.8); q.ellipse(X(u), y + 1 + d, 6 * big, 4.2, metal(X(u), y + 1 + d, 7 * big, 5)) } }
    const claw = (x: number, y: number, k: number) => before(p, q => { for (const u of [-4, -1, 2, 5]) limb(q, [[x + u * 0.7, y], [x + u * 1.25, y + 5], [x + u * 1.3 - k, y + 12]], 2.6, u === -1 || u === 5 ? hex('#6d5568') : iron, 0.8); q.ellipse(x, y, 4.4, 3.6, metal(x, y, 5, 4)) })
    const spear = (x: number, lift: number, k: number) => before(p, q => {
      bar(q, [x, 18 + lift], [x, 84 + lift], 2.6, hex('#3a3139')); q.line(x - 1, 22 + lift, x - 1, 80 + lift, hex('#7d7584'))
      q.poly([[x - k * 2, 23 + lift], [x - k * 2, 15 + lift], [x - k * 1, 9 + lift], [x - k * 5, 2 + lift], [x + k * 2, 7 + lift], [x + k * 4, 14 + lift], [x + k * 2, 23 + lift]], a => ((a - x) * k < 1 ? hex('#a49bb0') : hex('#5d5566'))); limb(q, curve([[x, 82 + lift], [x - k * 4, 86 + lift], [x - k * 2, 92 + lift]], 4), 2.6, hex('#5d5566'), 1); limb(q, curve([[x, 82 + lift], [x + k * 5, 85 + lift], [x + k * 5, 92 + lift]], 4), 2.6, hex('#8a8296'), 1)
    })
    const curl = (at: Pt[], wide: number, t = 1) => before(p, q => { const c = curve(at, 6), n = c.length - 1; limb(q, c, wide, (x, y) => ((x + y * 2) % 7 === 0 ? lit(horn, 0.75 * t) : lit(horn, t)), 1.4); limb(q, c.slice(Math.floor(n * 0.66)), wide * 0.5, lit(tip, t), 1) })
    if (side) {
      const C = 40, Q = (pts: Pt[]) => pts.map(([u, v]): Pt => [C + u, v + d])
      before(p, q => tatter(q, Q([[-6, 32], [2, 34], [0, 60], [-6, 76], [-9 - w, 70], [-14 - w, 84], [-17 - w, 74], [-24 - w, 82], [-20 - w, 64], [-12, 46]])))
      before(p, q => limb(q, [[C + 3, 36 + d], [C + 9, 46 + d], [C + 19, 41 + d]], 7, metal(C + 9, 42 + d, 9, 8)))
      before(p, q => leg(q, C + 1, C + 1 - s * 9, s < 0 ? 3 : 0, 0.7)); before(p, q => leg(q, C - 1, C - 1 + s * 9, s > 0 ? 3 : 0, 1))
      before(p, q => tatter(q, Q([[1, 53], [8, 52], [10 + s * 2, 70], [8 + s * 2, 82], [5 + s, 76], [3 + s, 84], [1, 70]])))
      before(p, q => { q.poly(Q([[-9, 34], [-3, 29], [7, 30], [12, 37], [10, 45], [7, 56], [-7, 57], [-8, 46]]), metal(C + 2, 42 + d, 12, 16)); q.line(C - 7, 47 + d, C + 9, 45 + d, dark); q.line(C - 6, 53 + d, C + 7, 52 + d, blood) })
      spear(C + 22, Math.min(0, d - 1), 1)
      const hx = C + 4, hy = 22 + d
      curl([[hx, hy - 5], [hx - 3, hy - 12], [hx + 2, hy - 18]], 5, 0.72); before(p, q => { q.rect(hx - 4, hy + 4, 7, 6, dark); q.ellipse(hx, hy, 6.4, 6.8, ball(face, hx, hy, 7, 7)); q.poly([[hx, hy + 1], [hx + 7, hy + 1], [hx + 6, hy + 9], [hx + 1, hy + 8]], lit(face, 1.15)); q.rect(hx + 3, hy - 1, 4, 3, INK); q.rect(hx + 4, hy, 2, 1, hex('#e0663c')); q.rect(hx + 6, hy + 4, 1, 1, INK); q.rect(hx + 2, hy + 6, 5, 1, INK); for (const u of [3, 5]) q.rect(hx + u, hy + 6, 1, 2, tip) })
      curl([[hx - 2, hy - 4], [hx - 7, hy - 10], [hx - 5, hy - 16], [hx - 9, hy - 19]], 6.4); curl([[hx - 4, hy - 1], [hx - 11, hy - 4], [hx - 15, hy + 2], [hx - 12, hy + 7]], 4)
      before(p, q => orb(q, C + 22, 41 + d, 4, 4, iron)); const h: Pt = [C - 1 - s * 5, 62 + d]
      before(p, q => { limb(q, [[C - 2, 39 + d], [C - 5 - s * 2, 50 + d], h], 8, metal(C - 3, 50 + d, 6, 14), 7); bar(q, [C - 7 - s * 2, 50 + d], [C - 12 - s * 2, 44 + d], 4, hex('#6d5568'), 1) }); claw(h[0], h[1] + 2, 1)
      before(p, q => { for (let i = 2; i >= 0; i--) { const y = 33 + i * 5 + d; for (const a of [0, 4]) bar(q, [C - 4 + a, y], [C - 15 + i * 2 + a, y - 4 + w * 0.2], 5, i % 2 ? blood : iron, 1); q.ellipse(C - 1, y, 8 - i * 0.6, 4.6, metal(C - 1, y, 8, 5)) } }); return
    }
    const cape = () => before(p, q => tatter(q, back ? M([[-12, 30], [14, 30], [18, 48], [26, 64], [33 + w, 82], [24 + w, 74], [20 + w, 86], [13 + w, 76], [8, 87], [2 + w, 78], [-4, 85], [-9, 74], [-14, 80], [-15, 50]]) : M([[8, 36], [18, 40], [24, 58], [37 + w, 84], [28 + w, 74], [26 + w, 86], [18 + w, 74], [14, 80], [8, 62]])))
    if (!back) cape()
    const arm = () => { before(p, q => limb(q, [[X(15), 38 + d], [X(22), 48 + d], [X(31), 41 + d]], 8, metal(X(22), 44 + d, 9, 9), 7)) }
    if (back) arm()
    for (const k of [-1, 1]) before(p, q => leg(q, X(k * 7), X(k * 8.5), s * k > 0 ? 3 : 0, k * e < 0 ? 1 : 0.84))
    before(p, q => { tatter(q, M([[-5, 54], [5, 54], [6 + s, 74], [4 + s, 84], [1 + s, 78], [-2 + s, 86], [-5 + s, 76]])); if (!back) for (const u of [-3, 0, 3]) q.line(X(u), 58 + d, X(u + s), 76 + d, ash) })
    before(p, q => {
      P(q, [[-14, 33], [-8, 29], [8, 29], [15, 33], [14, 42], [9, 50], [10, 57], [0, 60], [-10, 57], [-9, 50], [-14, 42]], metal(X(0), 43 + d, 16, 17)); if (back) { q.rect(X(0), 31 + d, 1, 26, dark); return }
      P(q, [[-10, 32], [-6, 31], [-5, 38], [-9, 40]], shine); P(q, [[3, 31], [6, 32], [5, 37], [3, 38]], lit(shine, 0.8)); thread(q, M([[-13, 41], [-6, 45], [0, 46], [6, 45], [13, 41]]), blood); thread(q, M([[-8, 51], [0, 48], [8, 51]]), blood); q.line(X(0), 33 + d, X(0), 45 + d, dark); thread(q, M([[-9, 55], [0, 58], [9, 55]]), blood); q.ellipse(X(0), 52 + d, 2, 2, shine)
    })
    if (back) cape(); else arm()
    const swing = s * 2, h: Pt = [X(-21), 62 + d + swing]
    before(p, q => { limb(q, [[X(-16), 38 + d], [X(-20), 50 + d + swing * 0.5], h], 8.5, metal(X(-18), 48 + d, 6, 15), 7); bar(q, [X(-21), 51 + d + swing * 0.5], [X(-25), 44 + d + swing * 0.5], 4.5, hex('#6d5568'), 1); q.line(X(-23), 55 + d + swing, X(-17), 54 + d + swing, blood) }); claw(h[0], h[1] + 3, -e)
    before(p, q => thorns(q, -14, 33, -1, 0.8)); before(p, q => thorns(q, 14, 31, 1, 1.05))
    spear(X(33), Math.min(0, d - 1), e); before(p, q => { q.ellipse(X(33), 40 + d, 4.6, 5, metal(X(33), 40 + d, 5, 5)); for (const v of [38, 40, 42]) q.line(X(33) - 3, v + d, X(33) + 3, v + d, dark) })
    const hx = X(0), hy = 23 + d
    curl([[X(4), hy - 3], [X(12), hy - 9], [X(18), hy - 7], [X(18), hy], [X(24), hy - 2]], 4.4); curl([[X(-4), hy - 2], [X(-10), hy - 6], [X(-13), hy], [X(-11), hy + 5]], 4)
    before(p, q => {
      q.rect(hx - 4, hy + 5, 8, 5, dark); q.ellipse(hx, hy, 7, 7.4, ball(face, hx, hy, 7, 7.4)); if (back) { q.rect(hx - 1, hy - 5, 2, 12, dark); return }
      q.poly([[hx - 5, hy + 3], [hx + 5, hy + 3], [hx + 3, hy + 10], [hx - 3, hy + 10]], lit(face, 1.15)); for (const k of [-1, 1]) { q.poly([[hx + k, hy + 1], [hx + k * 6, hy - 3], [hx + k * 6, hy + 2], [hx + k * 3, hy + 3]], INK); q.rect(hx + (k > 0 ? 2 : -4), hy, 2, 1, hex('#e0663c')) } q.rect(hx - 1, hy + 3, 2, 2, INK); q.rect(hx - 3, hy + 6, 6, 1, INK); for (const u of [-3, -1, 1]) q.rect(hx + u, hy + 7, 1, 2, tip)
    })
    curl([[X(-3), hy - 5], [X(-8), hy - 10], [X(-6), hy - 15], [X(-9), hy - 19]], 6.4); curl([[X(3), hy - 5], [X(8), hy - 10], [X(7), hy - 16], [X(13), hy - 20]], 6.4)
  } },
} satisfies Record<string, Beast>
