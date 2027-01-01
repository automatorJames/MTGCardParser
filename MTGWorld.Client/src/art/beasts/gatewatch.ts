import { type Fill, hex, lit, mix, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, INK, legs, sink, slab, WHITE } from './tools.ts'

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
const curve = (at: Pt[], fine = 10): Pt[] => {
  const out: Pt[] = []
  for (let i = 0; i + 1 < at.length; i++) {
    const a = at[Math.max(0, i - 1)], b = at[i], c = at[i + 1], d = at[Math.min(at.length - 1, i + 2)]
    for (let k = 0; k < fine; k++) { const t = k / fine, f = (j: 0 | 1) => 0.5 * (2 * b[j] + (c[j] - a[j]) * t + (2 * a[j] - 5 * b[j] + 4 * c[j] - d[j]) * t * t + (3 * b[j] - a[j] - 3 * c[j] + d[j]) * t * t * t); out.push([f(0), f(1)]) }
  }
  return [...out, at[at.length - 1]]
}
/** Something long and round along a way, thick to thin, with the light on its upper side and the dark on its lower. */
const tube = (p: Pixels, way: Pt[], wide: number, end: number, hi: RGB, f: RGB, lo: RGB) => {
  const r = (i: number) => Math.max(0.7, (wide + ((end - wide) * i) / (way.length - 1)) / 2)
  way.forEach(([x, y], i) => p.ellipse(x, y, r(i), r(i), lo))
  way.forEach(([x, y], i) => { const k = r(i); if (k > 0.9) p.ellipse(x - k * 0.18, y - k * 0.28, k * 0.78, k * 0.72, f) })
  way.forEach(([x, y], i) => { const k = r(i); if (k > 1.5) p.ellipse(x - k * 0.35, y - k * 0.5, k * 0.34, k * 0.3, hi) })
}
/** A thorn: a broad foot and a sharp end. */
const thorn = (p: Pixels, a: Pt, b: Pt, wide: number, f: Fill) => bar(p, a, b, wide, f, 0.5)
/** What hangs or flies loose: to and fro with the steps. */
const sway = (step: number, i = 0) => Math.sin(step * 1.571 + i * 1.3)
/** The same number for the same question, as good as chance. */
const chance = (i: number) => { const v = Math.sin(i * 127.1 + 3.7) * 43758.5453; return v - Math.floor(v) }
/** Rough hide or bark: a base, light where it bulges and dark in the cracks, lit from the upper left. */
const bark = (hi: RGB, f: RGB, lo: RGB, x: number, y: number, rx: number, ry: number) => (u: number, v: number): RGB => {
  const n = Math.sin(u * 0.75 + Math.sin(v * 0.5) * 1.6) + Math.sin(v * 0.8 - u * 0.25), k = ((u - x) / rx) * 0.6 + ((v - y) / ry) * 0.6
  const m = n * 0.8 - k * 1.9
  return m > 1.35 ? hi : m > 0.95 ? lit(f, 1.18) : m < -1.3 ? lo : m < -0.95 ? lit(f, 0.78) : f
}
/** Lightning along a way: blue at its edges, white within, never twice the same. */
const lightning = (p: Pixels, at: Pt[], step: number, seed: number, wide = 3) => {
  const way = curve(at, 4).map(([x, y], i, all): Pt => (i === 0 || i === all.length - 1 ? [x, y] : [x + (chance(i * 3 + step * 17 + seed * 31) - 0.5) * 4.5, y + (chance(i * 5 + step * 13 + seed * 47) - 0.5) * 4.5]))
  for (const [f, w] of [[hex('#3f8ef0'), wide + 2], [hex('#a9dcff'), wide], [WHITE, wide - 1]] as [RGB, number][]) if (w > 0) way.forEach((a, i) => { if (i) p.line(way[i - 1][0] - w / 2, way[i - 1][1], a[0] - w / 2, a[1], f, w) })
}

/** Oath of the Gatewatch. */
export const GATEWATCH = {
  /** A shield of a head, teal above and mossy black below, under a broad crest like an anvil: one huge glass eye with a torn pupil, a necklace of little eyes around it in molten gold that drips down its chin, and it all goes on two great arms bent like a spider's. */
  thoughtKnotSeer: { w: 116, h: 98, body: 46, glow: 0.05, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', e = back ? -1 : 1, cx = 58, s = legs(step), d = sink(step), X = (u: number) => cx + e * u
    const teal = hex('#3f7078'), ice = hex('#86b4b4'), deep = hex('#1f3a46'), moss = hex('#5c6440'), lichen = hex('#919a5e'), pit = hex('#272c28'), horn = hex('#5a4650'), bone = hex('#a08a88'), night = hex('#2c222e'), plum = hex('#7c4068'), rose = hex('#c07a90'), wine = hex('#3e2040'), clay = hex('#8c6a5e'), blush = hex('#d2a890'), glass = hex('#a9baa4'), milk = hex('#e6eedc'), smoke = hex('#64776c'), hot = hex('#ff9a2c'), sun = hex('#ffe66a')
    const P = (q: Pixels, pts: Pt[], f: Fill) => q.poly(pts.map(([u, v]) => [X(u), v + d] as Pt), f)
    const skull = (x: number, y: number, rx: number): Fill => { const up = bark(ice, teal, deep, x, y - 8, rx, 16), low = bark(lichen, moss, pit, x, y + 8, rx, 22); return (u, v) => { const g = v - y - Math.sin(u * 0.4) * 2.5; return g < 0 ? up(u, v) : low(u, v) } }
    // An arm: down from the shoulder to an elbow hung with claws, up to a knobby wrist, and from there a column to the ground.
    const arm = (at: Pt[], lift: number, hi: RGB, f: RGB, lo: RGB) => {
      const [a, b, c, g] = at, m = (u: Pt, v: Pt, t: number): Pt => [u[0] + (v[0] - u[0]) * t, u[1] + (v[1] - u[1]) * t], k = Math.sign(c[0] - a[0]) || 1, foot: Pt = [g[0], g[1] - lift]
      before(p, q => { for (const [u, v] of [[-5, 10], [0, 13], [5, 10]]) thorn(q, [b[0] + u * 0.7, b[1] + 2], [b[0] + u * 1.3, b[1] + v], 5, night); limb(q, [a, m(a, b, 0.5), b], 9, bark(lit(lichen, 0.9), moss, pit, b[0], b[1] - 8, 10, 16), 11); limb(q, [b, m(b, c, 0.5), c], 10, bark(hi, mix(moss, f, 0.6), lo, b[0], b[1] - 8, 10, 16), 9) })
      before(p, q => {
        for (const u of [-5, 0, 5]) thorn(q, [foot[0] + u * 0.8, foot[1] - 4], [foot[0] + u * 1.4 + (side ? 2 : 0), foot[1] + 0.5], 4.5, night)
        thorn(q, [c[0] + k * 1, c[1] - 1], [c[0] + k * 5, c[1] - 11], 8, f); thorn(q, [c[0] + k * 3, c[1] + 8], [c[0] + k * 10, c[1] + 4], 5, night); thorn(q, [c[0] + k * 3, c[1] + 20], [c[0] + k * 11, c[1] + 16], 5, night)
        const bow = (g: number, o: number): Pt => { const n = m(c, foot, g); return [n[0] + k * o, n[1]] }; limb(q, [foot, bow(0.86, 0), bow(0.72, 1)].map(([u, v], n): Pt => [u, v - (n ? 0 : 5)]), 11, lo, 8); limb(q, [c, bow(0.22, 1), bow(0.5, 2.5), bow(0.74, 1), bow(0.93, 0)], 15, bark(hi, f, lo, c[0], (c[1] + foot[1]) / 2, 7, 34), 9)
      })
    }
    const trunk = (x: number, r: number) => before(p, q => { for (const [v, k] of [[62, -1], [67, 1], [74, -1], [80, 1], [86, -1]]) thorn(q, [x + k * (r - 3), v + d], [x + k * (r + 6), v - 4 + d], 6, k < 0 ? deep : night); q.poly([[x - r + 1, 48 + d], [x + r - 1, 48 + d], [x + r - 2, 62 + d], [x + r + 1, 76], [x + r + 5, 90], [x + r + 8, 96], [x + r, 94], [x + 3, 96.5], [x - 4, 94], [x - r - 3, 96.5], [x - r - 7, 95], [x - r - 2, 82], [x - r, 66 + d]], (u, v) => { const k = (u - x) / r, c = Math.sin(v * 0.62 + Math.sin(u * 0.55) * 1.5 + k) + Math.sin(u * 0.95 + v * 0.16) * 0.55; return v < 60 ? pit : c < -0.95 ? night : c - k * 0.9 > 1 ? blush : c - k * 0.9 < -0.35 ? (k > 0.3 ? wine : lit(clay, 0.68)) : k > 0.5 ? lit(clay, 0.6) : clay }) })
    const eye = (q: Pixels, x: number, y: number, rx: number, ry: number) => {
      q.ellipse(x, y, rx, ry, (u, v) => { const k = Math.hypot((u - x) / rx, (v - y) / ry), g = ((u - x) / rx) * 0.5 + ((v - y) / ry) * 0.8; return k > 0.86 ? smoke : g < -0.35 ? milk : g > 0.45 ? smoke : glass })
      const look = side ? 1 : [0, -1, 0, 1][step % 4], px = x + look + (side ? 1 : 0), t = side ? 0.6 : 1
      q.poly([[px - 1, y - 7], [px + 2 * t, y - 6], [px + 5 * t, y - 7], [px + 4 * t, y - 3], [px + 6 * t, y - 1], [px + 3 * t, y + 1], [px + 4 * t, y + 4], [px + 1, y + 4], [px, y + 8], [px - 2 * t, y + 4], [px - 5 * t, y + 4], [px - 3 * t, y + 1], [px - 6 * t, y - 1], [px - 3 * t, y - 2], [px - 4 * t, y - 6]], (u, v) => (v < y - 3 && u < px ? hex('#3f5a58') : hex('#14201f')))
      q.rect(x - rx * 0.5, y - ry * 0.62, 3, 2, WHITE)
    }
    // The molten band with the little eyes set in it, and black teeth between them and the great one.
    const necklace = (x: number, y: number, rx: number, ry: number, from: number, to: number, n: number) => {
      const at = (a: number, k: number): Pt => [x + Math.cos(a) * rx * k, y + Math.sin(a) * ry * k]
      for (let i = 0; i <= 60; i++) { const a = from + ((to - from) * i) / 60, [u, v] = at(a, 1); p.ellipse(u, v, 3.6, 3.4, (g, h) => ((g + h * 2 + step) % 5 < 2 ? sun : hot)) }
      for (let i = 0; i <= n * 2; i++) { const a = from + ((to - from) * i) / (n * 2), b = at(a, 0.82), c = at(a, 1.02); if (i % 2) p.line(b[0], b[1], c[0], c[1], INK, 2) }
      for (let i = 0; i <= n; i++) { const a = from + ((to - from) * i) / n, [u, v] = at(a, 1.06 + (i % 2) * 0.12), r = i % 3 === 0 ? 3.4 : 2.7; if ((i + step) % 5 === 0) { p.ellipse(u, v, r, r, moss); p.line(u - r + 1, v, u + r - 1, v, INK) } else { p.ellipse(u, v, r, r, smoke); p.ellipse(u - 0.3, v - 0.4, r - 0.9, r - 0.9, milk); p.rect(u - 0.5, v - 0.5, 1.5, 1.5, INK) } }
    }
    const crest = (pts: Pt[], ridge: Pt[]) => before(p, q => { P(q, pts, (x, y) => { const n = Math.sin((x - cx) * 0.09 + y * 0.95) + Math.sin((x - cx) * 0.43 + y * 0.3) * 0.6; return n > 1.1 ? lit(horn, 1.25) : n < -0.75 ? night : y > 17 + d ? lit(horn, 0.75) : horn }); const r = curve(ridge.map(([u, v]) => [X(u), v + d] as Pt)); limb(q, r, 2, bone) })
    if (side) {
      arm([[cx - 2, 40 + d], [cx + 4, 56 + d], [cx + 18, 40 + d], [cx + 20 + s * 7, 95]], s > 0 ? 4 : 0, lit(rose, 0.7), lit(plum, 0.7), wine)
      trunk(cx - 12, 9)
      crest([[-44, 9], [-34, 3], [-14, 6], [4, 8], [18, 5], [30, 1.5], [26, 9], [17, 16], [4, 20], [-12, 21], [-30, 18]], [[-43, 9], [-34, 4], [-14, 7], [4, 9], [18, 6], [29, 2.5]])
      before(p, q => { P(q, [[-14, 15], [6, 15], [14, 26], [-22, 28]], bark(ice, teal, deep, cx - 3, 20, 14, 8)); thorn(q, [cx + 6, 22 + d], [cx + 14, 15 + d], 5, ice) })
      before(p, q => { thorn(q, [cx - 22, 30 + d], [cx - 34, 20 + d], 9, teal); thorn(q, [cx - 22, 38 + d], [cx - 35, 33 + d], 7, deep); P(q, [[-25, 27], [-10, 21], [8, 21], [22, 26], [27, 36], [24, 48], [15, 60], [6, 66], [-3, 60], [-12, 50], [-22, 43]], skull(cx, 34 + d, 26)) })
      necklace(cx + 18, 36 + d, 10, 14, Math.PI * 0.32, Math.PI * 1.25, 6)
      before(p, q => eye(q, cx + 20, 35 + d, 7.5, 10))
      arm([[cx - 12, 44 + d], [cx - 20, 62 + d], [cx - 2, 50 + d], [cx + 2 - s * 8, 95]], s < 0 ? 4 : 0, rose, plum, wine); return
    }
    if (back) crest([[-50, 8], [-44, 3], [-22, 5], [0, 8], [18, 11], [32, 8], [44, 1.5], [42, 9], [34, 16], [20, 20], [4, 18], [-14, 21], [-34, 19], [-42, 13]], [[-49, 8], [-43, 4], [-22, 6], [0, 9], [18, 12], [32, 9], [43, 2.5]])
    trunk(X(2), 10)
    arm([[X(-22), 38 + d], [X(-30), 62 + d], [X(-43), 42 + d], [X(-46 + s * 1), 95]], s > 0 ? 5 : 0, rose, plum, wine)
    arm([[X(24), 38 + d], [X(32), 62 + d], [X(43), 42 + d], [X(46 + s * 1), 95]], s < 0 ? 5 : 0, blush, mix(plum, moss, 0.5), pit)
    if (!back) crest([[-50, 8], [-44, 3], [-22, 5], [0, 8], [18, 11], [32, 8], [44, 1.5], [42, 9], [34, 16], [20, 20], [4, 18], [-14, 21], [-34, 19], [-42, 13]], [[-49, 8], [-43, 4], [-22, 6], [0, 9], [18, 12], [32, 9], [43, 2.5]])
    before(p, q => { P(q, [[-12, 12], [6, 12], [18, 26], [-20, 27]], bark(ice, teal, deep, X(-2), 18 + d, 14, 9)) })
    before(p, q => {
      for (const [a, b, w, f] of [[[-26, 30], [-34, 19], 9, teal], [[-26, 37], [-40, 29], 7, deep], [[24, 29], [32, 20], 8, teal], [[27, 34], [38, 26], 7, deep], [[-14, 52], [-18, 62], 5, pit], [[18, 54], [21, 63], 5, pit]] as [Pt, Pt, number, RGB][]) thorn(q, [X(a[0]), a[1] + d], [X(b[0]), b[1] + d], w, f)
      P(q, [[-30, 29], [-18, 23], [-6, 20], [10, 21], [24, 25], [30, 32], [28, 44], [18, 56], [10, 66], [2, 67], [-8, 58], [-20, 48], [-29, 41]], skull(cx, 34 + d, 32))
    })
    if (back) { before(p, q => { for (let i = 0; i < 4; i++) q.poly([[cx - 5 + i * 0.5, 26 + i * 9 + d], [cx, 19 + i * 9 + d], [cx + 5 - i * 0.5, 26 + i * 9 + d], [cx, 30 + i * 9 + d]], i < 2 ? ice : lichen) }); return }
    before(p, q => { thorn(q, [cx - 4, 23 + d], [cx - 11, 26 + d], 4, ice); thorn(q, [cx - 4, 20 + d], [cx - 4, 24 + d], 5, ice) })
    necklace(cx + 6, 38 + d, 15.5, 14.5, -0.35, Math.PI * 1.12, 10)
    before(p, q => eye(q, cx + 6, 37 + d, 11.5, 11.5))
  }, spark(p, view, step) {
    if (view === 'back') return
    const d = sink(step), xs = view === 'side' ? [70, 75, 79] : [55, 61, 66, 71]
    xs.forEach((x, i) => { const n = 5 + ((step + i * 2) % 4) * 2 + (i % 2) * 2, y = (view === 'side' ? 50 : 54) + d - (i === xs.length - 1 ? 2 : 0); p.rect(x, y, 1, n, hex('#ffd84a')); p.rect(x, y + n - 2, 1, 2, hex('#ff7a2c')); if (i % 2) p.rect(x + 1, y, 1, n * 0.5, hex('#f05a8a')) })
  } },
  /** A beast all green shell and pink sinew, full of holes: a fist of a shoulder for a head, a fin of thorns, black glass standing in its back, one arm crooked up over it with the claws hanging, one reaching out, and one that goes into the ground in a shower of splinters. */
  realitySmasher: { w: 124, h: 108, body: 44, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', e = back ? -1 : 1, cx = 62, s = legs(step), d = sink(step) + 10, w = sway(step), X = (u: number) => cx + e * u
    const green = hex('#7f9c52'), lime = hex('#c2d488'), olive = hex('#45582f'), pink = hex('#a8527e'), rose = hex('#dc94a8'), wine = hex('#5a2850'), tan = hex('#b08468'), cream = hex('#dcbc98'), umber = hex('#6a4048'), black = hex('#1d1b24'), glass = hex('#4a4a5c'), gap = hex('#c6d8cc')
    const shell = (q: Pixels, x: number, y: number, rx: number, ry: number) => q.ellipse(x, y, rx, ry, (u, v) => { const k = ((u - x) / rx) * 0.4 + ((v - y) / ry) * 0.8, n = Math.sin((u - x) * 0.5 + (v - y) * 0.9); return k < -0.35 ? lime : k > 0.45 ? olive : n > 0.86 ? olive : green })
    // A gap in it, slantwise, with the sky behind and the far rim in shadow.
    const hole = (q: Pixels, x: number, y: number, rx: number, ry: number) => { const on = (a: number, b: number, g: number) => Math.hypot((a + 0.5 - x) / (rx + g), (b + 0.5 - y + (a - x) * 0.28) / (ry + g)) < 1; for (let b = Math.floor(y - ry - rx); b < y + ry + rx; b++) for (let a = Math.floor(x - rx - 3); a < x + rx + 3; a++) if (on(a, b, 1.3)) q.set(a, b, !on(a, b, 0) ? lit(olive, 0.62) : on(a - 1, b - 1.2, 0) ? gap : hex('#7f9a86')) }
    const shard = (q: Pixels, pts: Pt[]) => { const l = Math.min(...pts.map(a => a[0])), r = Math.max(...pts.map(a => a[0])); q.poly(pts, (x, y) => ((x - l) / (r - l) + y * 0.02 < 0.5 ? glass : black)); q.line(pts[0][0], pts[0][1], pts[1][0], pts[1][1], hex('#7c7c92')) }
    const claws = (q: Pixels, [x, y]: Pt, tips: Pt[]) => { for (const [u, v] of tips) { const m: Pt = [x + u * 0.62 - v * 0.12, y + v * 0.55]; limb(q, [[x, y], m], 3.6, pink, 2.8); thorn(q, m, [x + u, y + v], 2.8, black) } q.ellipse(x, y, 3.4, 3.2, rose) }
    const sinew = (q: Pixels, at: Pt[], r: number, end: number) => tube(q, curve(at), r, end, cream, tan, umber)
    const flesh = (q: Pixels, at: Pt[], r: number, end: number) => tube(q, curve(at), r, end, rose, pink, wine)
    // A hind leg: pink, thin, long in the shank, with a black spur at the hip and toes on the ground.
    const leg = (at: Pt[], lift: number, k: number, t = 1) => before(p, q => {
      const [a, b, c] = at, f: Pt = [c[0], c[1] - lift]; thorn(q, [b[0], b[1]], [b[0] - k * 5, b[1] - 15], 5, black)
      for (const u of [-5, -1, 4]) limb(q, [[f[0], f[1] - 5], [f[0] + u, f[1] - 1]], 3, lit(pink, t), 2.2)
      tube(q, curve([a, b]), 8, 6, lit(cream, t), lit(tan, t), umber); tube(q, curve([b, [(b[0] + f[0]) / 2 + k * 1.5, (b[1] + f[1]) / 2], [f[0], f[1] - 4]]), 6.5, 3.6, lit(rose, t), lit(pink, t), wine)
    })
    // The arm that strikes: whole at the shoulder, splinters at the fist.
    const smash = (x: number, y: number, k: number) => {
      before(p, q => { thorn(q, [x + k * 2, y - 1], [x + k * 6, y - 11], 5, black); sinew(q, [[x - k * 5, y - 1], [x + k * 1, y + 1], [x + k * 3, y + 17]], 9, 7); for (const v of [7, 13]) thorn(q, [x + k * 4, y + v], [x + k * 10, y + v - 3], 3.5, black) })
      for (let i = 0; i < 9; i++) { const u = (i % 3) * 4 - 4, v = Math.floor(i / 3) * 7, j = (chance(i + step * 11) - 0.5) * 2, top = y + 19 + v + j, h = 8 + chance(i) * 4; before(p, q => q.poly([[x + k * 2 + u * 1.25 - 2.5, top + 2], [x + k * 2 + u * 1.25 + 1, top - 4], [x + k * 2 + u * 1.25 + 3, top + 1], [x + k * 2 + u * 1.4 + 2, Math.min(105, top + h - 2)], [x + k * 2 + u * 1.5, Math.min(108, top + h + 3)], [x + k * 2 + u * 1.3 - 2, Math.min(105, top + h - 2)]], [pink, olive, rose, green, wine, pink, lime, pink, olive][i])) }
      for (let i = 0; i < 9; i++) { const a = i * 0.72 + step * 0.35, r = 9 + chance(i * 3) * 9, u = x + k * 2 + Math.cos(a) * r, v = Math.min(104, y + 24 + Math.sin(a) * r * 1.2 + (i % 3) * 4); before(p, q => q.poly([[u, v - 2.5], [u + 2, v], [u + 0.5, v + 3], [u - 1.5, v + 1]], [pink, green, lime, wine][i % 4])) }
    }
    const reach = (a: Pt, b: Pt, c: Pt, tips: Pt[], k: number) => before(p, q => { for (const t of [0.25, 0.6]) thorn(q, [a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t], [a[0] + (b[0] - a[0]) * t + k * 4, a[1] + (b[1] - a[1]) * t - 10], 4, black); for (const t of [0.3, 0.55, 0.8]) thorn(q, [b[0] + (c[0] - b[0]) * t, b[1] + (c[1] - b[1]) * t], [b[0] + (c[0] - b[0]) * t + k * 6, b[1] + (c[1] - b[1]) * t - 4], 3, black); sinew(q, [a, b, c], 9, 5.5); claws(q, c, tips) })
    // The arm over its back, and what hangs from its wrist.
    const raised = (a: Pt, b: Pt, c: Pt, k: number) => { before(p, q => { flesh(q, [b, [b[0] + k * 1, b[1] - 5], [b[0] - k * 1, b[1] - 10]], 4.5, 3); for (const u of [-3, 1]) thorn(q, [b[0] - k, b[1] - 9], [b[0] - k + u, b[1] - 13], 2, black) }); before(p, q => { tube(q, curve([a, [(a[0] + b[0]) / 2, (a[1] + b[1]) / 2 + 2], b]), 9, 6, lime, green, olive); flesh(q, [b, [(b[0] + c[0]) / 2, (b[1] + c[1]) / 2 - 3], c], 6, 4.4); claws(q, c, [[k * 6, 8], [k * 2, 12 + w], [-k * 3, 11], [-k * 6, 6]]) }) }
    const glassOn = (x: number, y: number, k: number) => before(p, q => { const b = w * 0.8; shard(q, [[x + k * 1, y - 25 + b], [x + k * 9, y - 32 + b], [x + k * 11, y - 18 + b], [x + k * 7, y], [x - k * 3, y + 3]]); shard(q, [[x - k * 11, y - 29 - b], [x - k * 2, y - 23 - b], [x - k * 4, y - 10 - b], [x - k * 7, y - 6 - b]]); shard(q, [[x - k * 13, y - 12 + b], [x - k * 9, y - 9 + b], [x - k * 5, y + 1], [x - k * 10, y - 1]]); shard(q, [[x + k * 13, y - 21 - b], [x + k * 17, y - 11 - b], [x + k * 11, y - 9 - b]]) })
    // The head, if it is one: a knot of muscle in a green hood.
    const knot = (x: number, y: number, r: number, k: number) => before(p, q => { shell(q, x + k * r * 0.35, y - r * 0.45, r * 1.05, r * 0.95); q.ellipse(x, y + 1, r, r * 1.05, (u, v) => { const a = Math.atan2(v - y - r * 0.55, (u - x) * k - r * 0.4), n = Math.sin(a * 6 + Math.hypot(u - x, v - y) * 0.25), g = ((u - x) / r) * 0.4 + ((v - y) / r) * 0.8; return n < -0.72 ? wine : g < -0.3 && n > 0 ? rose : n > 0.9 ? rose : g > 0.62 ? wine : pink }) })
    const fin = (x: number, y: number, k: number, z = 1) => before(p, q => {
      for (const [a, b, c, g] of [[-4, -8, -20, -24], [-9, -6, -24, -15], [-11, -1, -25, -7], [-10, 4, -21, 1]]) thorn(q, [x + k * a * z, y + b], [x + k * c * z, y + g], 6, black)
      q.poly([[x + k * 6 * z, y - 8], [x - k * 6 * z, y - 14], [x - k * 17 * z, y - 15], [x - k * 14 * z, y - 7], [x - k * 19 * z, y - 2], [x - k * 14 * z, y + 2], [x - k * 15 * z, y + 9], [x - k * 4 * z, y + 8], [x + k * 6 * z, y + 6]], (u, v) => (Math.sin((v - y) * 0.9 + (u - x) * k * 0.35) > 0.35 ? green : Math.sin(u * 0.8 + v) > 0.6 ? rose : pink)); hole(q, x - k * 5 * z, y - 7, 2.6 * z, 1.8); hole(q, x - k * 10 * z, y + 3, 3 * z, 1.8); hole(q, x - k * 12 * z, y - 11, 1.2, 1)
    })
    if (side) {
      leg([[32, 57 + d], [15, 53 + d], [12 - s * 5, 107]], s < 0 ? 3 : 0, -1, 0.72)
      reach([78, 47 + d], [92, 55 + d + w], [107 - s * 2, 72 + d + w * 2], [[12, 2], [11, 7], [6, 10], [-1, 9]], 1)
      glassOn(63, 26 + d, 1)
      raised([57, 31 + d], [38, 17 + d - w], [18, 25 + d + w], -1)
      before(p, q => { shell(q, 42, 58 + d, 14, 8); shell(q, 63, 59 + d, 12, 9.5); hole(q, 39, 56 + d, 5, 2); hole(q, 66, 62 + d, 3.4, 1.8); for (let i = 0; i < 4; i++) q.line(51 + i, 53 + i * 3 + d, 55 + i, 55 + i * 3 + d, olive) })
      leg([[33, 57 + d], [22, 55 + d], [19 + s * 6, 107]], s > 0 ? 3 : 0, -1)
      fin(51, 36 + d, 1)
      before(p, q => { q.poly([[24, 49 + d], [30, 44 + d], [40, 42 + d], [54, 44 + d], [66, 50 + d], [54, 53 + d], [38, 52 + d]], (x, y) => { const g = y - d - 42 - Math.abs(x - 42) * 0.17; return g < 2.2 ? hex('#8f6f92') : g < 6 ? hex('#4e3a58') : x % 3 < 1 ? rose : wine }) })
      knot(67, 38 + d, 10.5, 1)
      smash(80, 47 + d + Math.max(0, w) * 2, 1); return
    }
    if (back) {
      reach([X(-12), 48 + d], [X(-27), 56 + d + w], [X(-43), 70 + d + w], [[9, 5], [5, 10], [-1, 11], [-6, 9]].map(([u, v]) => [u, v] as Pt), 1); smash(X(19), 48 + d + Math.max(0, w) * 2, -1)
      glassOn(cx - 2, 27 + d, -1); knot(cx, 38 + d, 12, -1); fin(cx - 2, 38 + d, 1, 0.8); raised([X(8), 34 + d], [X(28), 17 + d - w], [X(46), 26 + d + w], e)
      before(p, q => { shell(q, cx, 54 + d, 17, 9); shell(q, cx, 64 + d, 15, 10.5); hole(q, cx - 7, 65 + d, 5, 2); hole(q, cx + 7, 56 + d, 4, 1.6); hole(q, cx + 8, 68 + d, 2, 1.3); q.rect(cx - 1, 46 + d, 2, 28, olive) })
      leg([[cx - 12, 65 + d], [cx - 24, 62 + d], [cx - 25, 107]], s > 0 ? 4 : 0, -1); leg([[cx + 12, 65 + d], [cx + 24, 62 + d], [cx + 25, 107]], s < 0 ? 4 : 0, 1); return
    }
    leg([[cx - 10, 62 + d], [cx - 20, 58 + d], [cx - 18, 101]], s > 0 ? 3 : 0, -1, 0.7); leg([[cx + 12, 62 + d], [cx + 27, 58 + d], [cx + 27, 101]], s < 0 ? 3 : 0, 1, 0.7)
    glassOn(cx - 2, 25 + d, -1); fin(cx + 9, 38 + d, -1); raised([cx + 8, 32 + d], [cx + 28, 17 + d - w], [cx + 46, 26 + d + w], 1)
    before(p, q => { shell(q, cx + 1, 62 + d, 16, 10); hole(q, cx - 5, 66 + d, 5.5, 2); hole(q, cx + 10, 61 + d, 2.4, 1.6); q.poly([[cx - 16, 47 + d], [cx, 51 + d], [cx + 17, 46 + d], [cx + 10, 56 + d], [cx, 59 + d], [cx - 10, 56 + d]], (x, y) => ((x + y) % 4 < 1 ? pink : wine)) })
    knot(cx - 1, 39 + d, 13, -1)
    reach([cx - 13, 49 + d], [cx - 28, 55 + d + w], [cx - 43, 71 + d + w * 2], [[-12, 4], [-9, 10], [-3, 12], [5, 9]], -1); smash(cx + 20, 48 + d + Math.max(0, w) * 2, -1)
  } },
  /** A tower of mossy scales that leans back with no head on it, only a crown of black glass that hangs in the air; at one side a whirl of mauve flesh spins about a white star, at the other two thin thorny arms, and the sky goes round his foot in streaks. */
  kozilekTheGreatDistortion: { w: 128, h: 122, body: 48, glow: 0.08, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', e = back ? -1 : 1, cx = 64, d = sink(step), w = sway(step), X = (u: number) => cx + e * u
    const moss = hex('#5a5a3c'), gold = hex('#a8a668'), pale = hex('#d8d69a'), umber = hex('#39362a'), pit = hex('#211f1e'), mauve = hex('#a4788a'), rose = hex('#dcb0b4'), dusk = hex('#5c4258'), mist = hex('#eadfe4'), glass = hex('#23232e'), slate = hex('#4c5468'), sheen = hex('#8fa0b8'), wind = hex('#a8cfe4')
    const P = (q: Pixels, pts: Pt[], f: Fill) => q.poly(pts.map(([u, v]) => [X(u), v] as Pt), f)
    const streak = (from: number, to: number, rx: number, ry: number, y: number, f: RGB) => { const at: Pt[] = []; for (let i = 0; i <= 90; i++) { const a = from + ((to - from) * i) / 90; at.push([cx + e * Math.cos(a) * rx, y + Math.sin(a) * ry]) } before(p, q => at.forEach((g, i) => { const r = 0.7 + Math.sin((i / 90) * Math.PI) * 1.3; q.ellipse(g[0], g[1], r, r, f) })) }
    const g = (step * Math.PI) / 2
    streak(Math.PI * 1.02 + w * 0.15, Math.PI * 1.42, 46, 9, 110, lit(wind, 0.8)); streak(Math.PI * 1.6 - w * 0.12, Math.PI * 1.93, 36, 12, 110, lit(wind, 0.8))
    // The thin arms, pink and thorny, held away from it all.
    const thin = (at: Pt[], r: number, t: number, i: number) => before(p, q => {
      const way = curve(at.map(([u, v]) => [X(u), v] as Pt)), n = way.length - 1, end = way[n]
      for (let k = 5; k < n; k += 5) thorn(q, way[k], [way[k][0] - e * 3, way[k][1] + (k % 2 ? -r : r) * 1.35], 3.4, lit(dusk, t))
      for (const [u, v] of [[9, -4], [10, 3], [6, 9], [0, 9]]) limb(q, curve([end, [end[0] + e * u * 0.7, end[1] + v * 0.4 - 1], [end[0] + e * u, end[1] + v + sway(step, i)]], 5), 3.2, lit(mauve, t), 1)
      tube(q, way, r, r * 0.62, lit(rose, t), lit(mauve, t), lit(dusk, t))
    })
    const ax = side ? -1 : 1
    thin([[ax * 12, 78 + d], [ax * 28, 76 + d + w], [ax * 44, 70 + d + w]].map(a => a as Pt), 6, 0.78, 1)
    // The crown: plates of black glass, each with a bright facet, that never touch him.
    const plate = (pts: Pt[], i: number) => { const b = sway(step, i) * 1.4, l = Math.min(...pts.map(a => a[0])), r = Math.max(...pts.map(a => a[0])); before(p, q => { P(q, pts.map(([u, v]) => [u, v + b] as Pt), (x, y) => { const k = ((x - cx) * e - l) / (r - l) + (y - 24) * 0.012; return k < 0.3 ? slate : k > 0.44 && k < 0.5 ? sheen : glass }) }) }
    const z = side ? 0.7 : 1, crown = ([[[-29, 8], [-17, 4], [-10, 22], [-13, 35], [-24, 27]], [[3, 2], [12, 8], [15, 24], [6, 33], [-1, 20]], [[17, 9], [27, 3], [29, 20], [39, 52], [22, 37], [16, 24]], [[-37, 23], [-31, 19], [-28, 32], [-33, 35]], [[33, 15], [38, 22], [34, 31]], [[-9, 7], [-4, 3], [-4, 15]]] as Pt[][]).map(pts => pts.map(([u, v]) => [u * z + (side ? -2 : 0), v] as Pt))
    crown.forEach((c, i) => { if (i !== 2 || back) plate(c, i) })
    // His trunk, all shells and lichen, lit down one side.
    const body: Pt[] = side ? [[-16, 44], [-4, 38], [8, 40], [15, 50], [17, 64], [13, 76], [14, 90], [10, 104], [13, 119], [-18, 119], [-14, 112], [-18, 106], [-13, 98], [-17, 90], [-14, 80], [-19, 68], [-19, 54]]
      : [[-26, 47], [-16, 41], [-4, 41], [4, 36], [14, 39], [22, 48], [27, 60], [25, 70], [20, 76], [18, 88], [14, 98], [17, 108], [21, 119], [-27, 119], [-22, 113], [-28, 110], [-20, 103], [-24, 97], [-15, 90], [-19, 83], [-13, 76], [-18, 66], [-24, 57]]
    before(p, q => P(q, body.map(([u, v]) => [u, v < 100 ? v + d : v] as Pt), (x, y) => {
      // Flakes like those of old bark, each hanging over the next, bright down the one side.
      const u = (x - cx) * e, k = side ? -u / 18 : u / 22, bent = u + 300 + Math.sin(y * 0.09) * 3.5 + Math.sin(y * 0.31) * 1.2, col = Math.floor(bent / 7), a = bent % 7, v = y + (col % 2) * 6 + Math.sin(col * 2.1) * 3 + 120, b = v % 12, tip = 11 - Math.abs(a - 3) * 1.5, row = Math.floor(v / 12), m = k + (chance(col * 7 + row) - 0.5) * 0.7
      if (b > tip || a < 0.5) return m > 0.55 ? moss : pit
      const f = m > 0.95 ? pale : m > 0.5 ? gold : m > -0.45 ? moss : umber
      return b > tip - 3 && a > 3 ? lit(f, 0.78) : b < 4 && a < 3 ? lit(f, 1.15) : f
    }))
    // The big scales over his shoulder, like eyelids.
    before(p, q => { const x = X(side ? -4 : 7), y = 48 + d; q.ellipse(x, y, 9, 9, ball(gold, x, y, 9, 9)); q.ellipse(x + e, y + 3, 6.5, 6, ball(moss, x + e, y + 2, 6.5, 6)) }); before(p, q => { const x = X(side ? 8 : -12), y = 49 + d; q.ellipse(x, y, 8, 6, ball(hex('#8a8260'), x, y, 8, 6)) })
    if (back) before(p, q => { for (let i = 0; i < 7; i++) q.poly([[cx - 4, 50 + i * 9 + d], [cx, 43 + i * 9 + d], [cx + 4, 50 + i * 9 + d], [cx, 54 + i * 9 + d]], i % 2 ? moss : gold) })
    thin([[ax * (side ? 14 : 19), 82 + d], [ax * 30, 91 + d - w], [ax * 45, 88 + d - w]], 9.5, 1, 2)
    // The whirl: an arm wound about a star until it is no arm any more.
    const vx = X(side ? 32 : -37), vy = 62 + d, rx = side ? 15 : 20, ry = 20, turn = side ? -1 : 1
    const grasp = (at: Pt[], r: number) => before(p, q => { const c = curve(at), n = c.length - 1; for (let k = 5; k < n - 3; k += 6) thorn(q, c[k], [c[k][0] + (k % 4 ? -7 : 7), c[k][1] - 4], 4, dusk); for (const [u, v] of [[-6, -4], [-1, -8], [5, -6]]) limb(q, [c[n], [c[n][0] + u, c[n][1] + v]], 2.8, mauve, 1); tube(q, c, r, r * 0.55, rose, mauve, dusk) })
    grasp(side ? [[vx + 2, vy - 10], [vx + 9, vy - 24], [vx + 3, vy - 36 + w]] : [[vx - e * 6, vy - 10], [vx - e * 15, vy - 24], [vx - e * 8, vy - 37 + w]], 8); grasp([[X(side ? 10 : -17), 50 + d], [X(side ? 19 : -25), 40 + d], [X(side ? 15 : -20), 27 + d - w]], 8)
    before(p, q => limb(q, curve([[X(side ? 8 : -12), 54 + d], [X(side ? 16 : -20), 54 + d], [vx, vy]]), 15, (x, y) => { const n = Math.sin(y * 0.55 + (x - cx) * e * 0.18 + Math.sin(x * 0.4) * 0.8); return n > 0.75 ? rose : n < -0.75 ? dusk : mauve }, 13))
    before(p, q => q.ellipse(vx, vy, rx, ry, (x, y) => { const u = (x - vx) / rx, v = (y - vy) / ry, r = Math.hypot(u, v), a = Math.atan2(v, u) * e * turn, n = Math.sin(a * 2 + r * 11 - g); if (r > 0.9 + 0.1 * Math.sin(a * 5 + r * 4 - g)) return null; return r < 0.2 ? WHITE : r < 0.36 ? hex('#ffe9c0') : n > 0.55 ? mist : n > 0 ? rose : n > -0.65 ? mauve : dusk }))
    if (!back) plate(crown[2], 2)
    // The sky going round.
    streak(0.1 + w * 0.2, Math.PI * 0.36, 48, 11, 108, wind); streak(Math.PI * 0.5 + w * 0.2, Math.PI * 0.8, 44, 7, 112, wind); streak(Math.PI * 0.6 - w * 0.2, Math.PI * 1.02, 38, 8, 106, hex('#dcf0f8')); streak(-0.1 + w * 0.15, Math.PI * 0.3, 33, 9, 103, hex('#dcf0f8'))
  }, spark(p, view, step) {
    const x = view === 'side' ? 96 : view === 'back' ? 101 : 27, y = 62 + sink(step), n = [17, 13, 19, 14][step % 4], gleam = hex('#fff0c8')
    for (let i = -n; i <= n; i++) p.rect(x + i, y, 1, Math.abs(i) < n * 0.4 ? 2 : 1, Math.abs(i) < n * 0.6 ? WHITE : gleam)
    for (let i = -6; i <= 6; i++) p.rect(x, y + i, Math.abs(i) < 4 ? 2 : 1, 1, WHITE)
    p.ellipse(x + 0.5, y + 1, 4, 4, WHITE)
  } },
  /** A man hung in the air in the middle of his own storm: shaven at the sides with two black topknots bound in gold, a beard at the chin, a blue scarf, red straps over dark leather, high black boots, a red sash blown far out; one hand at his temple, the other flung wide, and lightning out of both. */
  stormchaserMage: { w: 100, h: 90, body: 42, flies: true, glow: 0.1, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', e = back ? -1 : 1, cx = 48, s = legs(step), d = sink(step), w = sway(step), X = (u: number) => cx + e * u
    const skin = hex('#e2b394'), tan = hex('#b9806a'), navy = hex('#2c3c5c'), blue = hex('#4a6aa8'), dark = hex('#1c2236'), red = hex('#c4302c'), flame = hex('#ec6248'), wine = hex('#741c28'), gray = hex('#7f8a9c'), steel = hex('#c2ccd8'), boot = hex('#2b2a36'), shine = hex('#5a5c70'), gold = hex('#e8c04a'), hairs = hex('#17151d')
    const sash = (x: number, y: number, k: number) => before(p, q => { const a = w * 1.5, pts: Pt[] = [...curve([[x, y], [x + k * 12, y + 8 + a * 0.5], [x + k * 24, y + 3 - a], [x + k * 36, y + 2 + a], [x + k * 43, y - 4 + a]]), ...curve([[x + k * 43, y - 3 + a], [x + k * 35, y + 10 + a], [x + k * 24, y + 17 - a], [x + k * 12, y + 17 + a * 0.5], [x - k * 2, y + 9]])]; q.poly(pts, (u, v) => { const t = (u - x) * k, n = Math.sin(t * 0.2 - (v - y) * 0.36 + w * 0.5); return n > 0.8 ? flame : n < -0.72 ? wine : red }) })
    const leg = (hip: Pt, knee: Pt, foot: Pt, t: number) => before(p, q => {
      limb(q, [hip, knee], 7.5, lit(gray, t), 7); q.line(hip[0] - 2, hip[1] + 2, knee[0] - 2, knee[1], lit(steel, t))
      limb(q, [[(hip[0] + knee[0]) / 2, (hip[1] + knee[1]) / 2], knee, foot], 7.5, lit(boot, t), 5); q.line(knee[0] - 2, knee[1], foot[0] - 1, foot[1], lit(shine, t))
      q.poly([[foot[0] - 2.5, foot[1] - 1], [foot[0] + 2.5, foot[1] - 1], [foot[0] + (side ? 5 : 2), foot[1] + 7], [foot[0] - 1, foot[1] + 7]], lit(boot, t)); q.poly([[knee[0] - 4, knee[1] + 2], [knee[0] - 1, knee[1] - 7], [knee[0] + 4, knee[1] + 2], [knee[0], knee[1] + 5]], lit(gray, t)); q.line(knee[0] - 1, knee[1] - 5, knee[0] - 1, knee[1] + 3, lit(steel, t))
    })
    const knots = (x: number, y: number) => { const k = side ? -1 : e; for (const [u, n] of [[-2.6, 18], [2.6, 15]]) before(p, q => { limb(q, curve([[x + u * k, y], [x + u * k, y - 5], [x + u * k + k * (1 + w * 0.5), y - n * 0.66], [x + u * k + k * (u > 0 ? 6 : 2) + w * 1.4, y - n]], 6), 4.8, (a, b) => ((a + b) % 5 < 1 ? hex('#454358') : hairs), 1.4); q.rect(x + u - 2, y - 4, 4, 2, gold) }) }
    const sleeve = (q: Pixels, a: Pt, b: Pt, c: Pt) => { limb(q, [a, b], 6.5, navy, 6); limb(q, [b, c], 6, dark, 4.6); for (const t of [0.35, 0.6, 0.85]) { const x = b[0] + (c[0] - b[0]) * t, y = b[1] + (c[1] - b[1]) * t; q.rect(x - 2, y - 1, 4, 1, red) } q.ellipse(c[0], c[1], 2.8, 2.8, skin) }
    const hand = (q: Pixels, x: number, y: number, tips: Pt[]) => { q.ellipse(x, y, 2.8, 2.8, skin); for (const [u, v] of tips) q.line(x, y, x + u, y + v, skin) }
    if (side) {
      const hx = cx + 3, hy = 29 + d
      sash(cx - 4, 50 + d, -1)
      before(p, q => { sleeve(q, [cx + 2, 40 + d], [cx + 12, 44 + d + w], [cx + 22, 42 + d + w]); hand(q, cx + 23, 42 + d + w, [[4, -2], [5, 1], [3, 3]]) })
      leg([cx + 1, 55 + d], [cx + 6 + s * 3, 65 + d], [cx + 3 + s * 4, 79 + d], 0.75); leg([cx - 1, 55 + d], [cx + 1 - s * 3, 67 + d], [cx - 5 - s * 4, 80 + d], 1)
      before(p, q => q.poly([[cx - 6, 50 + d], [cx + 6, 50 + d], [cx + 7, 58 + d], [cx + 1, 62 + d], [cx - 7, 60 + d]], slab(red, cx - 7, 14)))
      before(p, q => { q.poly([[cx - 6, 37 + d], [cx + 5, 37 + d], [cx + 7, 43 + d], [cx + 5, 51 + d], [cx - 5, 51 + d]], slab(navy, cx - 6, 13)); for (const v of [41, 44, 47]) q.line(cx, v + d, cx + 6, v - 1 + d, red, 1) }); p.rect(cx - 5, 50 + d, 11, 2, tan); p.rect(cx + 3, 50 + d, 2, 2, gold)
      knots(hx - 1, hy - 7)
      before(p, q => { q.ellipse(hx, hy, 6.5, 7.5, skin); q.rect(hx + 6, hy, 1, 2, skin); q.poly([[hx - 5, hy - 5], [hx - 3, hy - 8], [hx + 4, hy - 8], [hx + 4, hy - 6]], hairs) }); p.rect(hx + 2, hy - 2, 4, 1, INK); p.rect(hx + 4, hy - 1, 2, 2, INK); p.rect(hx - 2, hy, 2, 3, tan); p.poly([[hx + 2, hy + 4], [hx + 6, hy + 3], [hx + 6, hy + 8], [hx + 3, hy + 8]], hairs); p.rect(hx + 4, hy + 4, 2, 1, tan)
      before(p, q => q.poly([[cx - 7, 35 + d], [cx - 2, 33 + d], [cx + 6, 36 + d], [cx + 7, 40 + d], [cx - 5, 40 + d]], (x, y) => ((x + y) % 5 < 2 ? navy : blue)))
      before(p, q => { sleeve(q, [cx - 2, 41 + d], [cx - 10, 40 + d], [cx - 8, 29 + d - w]); hand(q, cx - 8, 27 + d - w, [[-2, -4], [1, -4], [3, -2]]) }); before(p, q => q.ellipse(cx - 3, 41 + d, 4, 3.6, ball(gray, cx - 3, 41 + d, 4, 3.6))); return
    }
    const hx = X(0), hy = 29 + d
    const flung = () => before(p, q => { sleeve(q, [X(6), 40 + d], [X(15), 46 + d + w], [X(25), 42 + d + w]); hand(q, X(26), 42 + d + w, [[e * 4, -3], [e * 5, 0], [e * 3, 3]]) })
    const temple = () => before(p, q => { sleeve(q, [X(-6), 40 + d], [X(-15), 40 + d], [X(-14), 27 + d - w]); hand(q, X(-14), 25 + d - w, [[-3, -3], [0, -5], [3, -4]]) })
    if (!back) sash(X(4), 50 + d, e)
    leg([X(-2), 55 + d], [X(-1 - s), 66 + d], [X(3 - s * 2), 80 + d - (s > 0 ? 3 : 0)], back ? 1 : 0.95); leg([X(3), 55 + d], [X(6 + s), 65 + d], [X(8 + s * 2), 78 + d - (s < 0 ? 3 : 0)], 0.8)
    before(p, q => q.poly([[cx - 7, 50 + d], [cx + 7, 50 + d], [X(9), 58 + d], [X(5), 62 + d], [X(0), 56 + d], [X(-5), 61 + d], [X(-9), 58 + d]], slab(red, cx - 9, 18)))
    if (back) { flung(); temple() }
    before(p, q => { q.poly([[cx - 8, 37 + d], [cx + 8, 37 + d], [cx + 6, 51 + d], [cx - 6, 51 + d]], slab(navy, cx - 8, 16)); if (!back) for (const v of [41, 44, 47]) { q.line(cx - 6, v - 1 + d, cx - 1, v + 1 + d, red, 1); q.line(cx + 1, v + 1 + d, cx + 5, v - 1 + d, flame, 1) } else q.rect(cx - 1, 40 + d, 1, 10, dark) }); p.rect(cx - 6, 50 + d, 12, 2, tan); if (!back) p.rect(cx - 2, 50 + d, 3, 2, gold)
    if (back) sash(X(4), 50 + d, e)
    knots(hx, hy - 6)
    before(p, q => {
      q.ellipse(hx, hy, 7.5, 8, skin); for (const k of [-1, 1]) q.rect(hx + k * 7.5 - 1, hy - 1, 2, 3, tan)
      if (back) q.poly([[hx - 4, hy - 8], [hx + 4, hy - 8], [hx + 3, hy + 2], [hx, hy + 5], [hx - 3, hy + 2]], hairs); else q.poly([[hx - 4, hy - 8], [hx + 4, hy - 8], [hx + 3, hy - 5], [hx - 3, hy - 5]], hairs)
    })
    if (!back) {
      for (const k of [-1, 1]) { const x = hx + (k < 0 ? -5 : 2); p.rect(x, hy - 3, 3, 1, hairs); p.rect(x + 1, hy - 1, 2, 2, INK); p.set(x + 1, hy - 1, hex('#bfe6ff')) }
      p.rect(hx - 1, hy + 1, 2, 2, tan); p.poly([[hx - 4, hy + 3], [hx + 4, hy + 3], [hx + 3, hy + 8], [hx - 3, hy + 8]], hairs); p.rect(hx - 2, hy + 4, 4, 1, tan)
    }
    before(p, q => { q.poly([[cx - 9, 36 + d], [cx - 5, 34 + d], [cx, 38 + d], [cx + 5, 34 + d], [cx + 9, 36 + d], [cx + 6, 41 + d], [cx, 43 + d], [cx - 6, 41 + d]], (x, y) => ((x + y) % 5 < 2 ? navy : blue)) })
    if (!back) { flung(); temple() }
    for (const u of [-8, 8]) before(p, q => { q.ellipse(X(u), 40 + d, 4, 3.6, ball(gray, X(u), 40 + d, 4, 3.6)); if (u > 0) thorn(q, [X(7), 38 + d], [X(10), 29 + d], 4, steel) })
  }, spark(p, view, step) {
    const d = sink(step), w = sway(step), back = view === 'back', at = (pts: Pt[]) => pts.map(([u, v]) => [48 + (back ? -u : u), v + d] as Pt), j = w * 2
    if (view === 'side') {
      lightning(p, at([[24, 42 + w], [32, 34], [36, 20], [44 + j, 8]]), step, 1); lightning(p, at([[24, 42 + w], [36, 40], [43, 30 + j]]), step, 2, 2); lightning(p, at([[24, 43 + w], [36, 48], [44, 46]]), step, 3)
      lightning(p, at([[-8, 24 - w], [-18, 14], [-32, 18], [-40, 34 + j]]), step, 4); lightning(p, at([[-8, 24 - w], [-16, 8], [-28 + j, 5]]), step, 5, 2); lightning(p, at([[-40, 34 + j], [-41, 56], [-34, 74], [-12, 83], [14, 80], [32, 70]]), step, 6)
      return
    }
    lightning(p, at([[27, 42 + w], [33, 30], [34, 16], [40 + j, 5]]), step, 1); lightning(p, at([[27, 42 + w], [38, 34], [43, 20 + j]]), step, 2, 2); lightning(p, at([[27, 43 + w], [38, 46], [44, 42]]), step, 3)
    lightning(p, at([[-14, 22 - w], [-22, 10], [-34, 14], [-40, 30 + j]]), step, 4); lightning(p, at([[-14, 22 - w], [-12, 10], [-24 + j, 5]]), step, 5, 2); lightning(p, at([[-40, 30 + j], [-42, 52], [-36, 72], [-16, 82], [12, 84], [36, 74]]), step, 6)
    if (!back) lightning(p, at([[-15, 26 - w], [-20, 42], [-16, 58], [-4, 70], [14, 82]]), step, 7, 2)
  } },
  /** An angel on two pairs of wings, cream and dusky rose: a round gold shield with a pair of scales on it, a long staff with a point below and a great gold ring above held slantwise across the sky, flaxen hair and endless mauve and peach silks all blown one way. */
  linvalaThePreserver: { w: 126, h: 100, body: 47, flies: true, glow: 0.05, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = side ? 65 : X0(back), e = back ? -1 : 1, d = sink(step) + 9, w = sway(step), X = (u: number) => cx + e * u, lift = [-0.08, 0.04, 0.13, 0.02][step % 4]
    const cream = hex('#ecd2bc'), pale = hex('#fff0dc'), quill = hex('#b58a8c'), dusk = hex('#775468'), gold = hex('#d4a03a'), shine = hex('#ffe490'), bronze = hex('#7c5226'), skin = hex('#f2c6a6'), flax = hex('#ecd6a4'), lock = hex('#fff2cc'), sand = hex('#b08c5c'), mauve = hex('#9a7c9a'), plum = hex('#5e4a6c'), peach = hex('#f6c48c'), silk = hex('#dcb8b4')
    // A wing: an arm out to the wrist, and a fan of long quills from hanging to level.
    const wing = (x: number, y: number, k: number, z: number, up: number, t = 1) => before(p, q => {
      const wrist: Pt = [x + k * 15 * z, y - 15 * z - up * 6], n = 15
      for (let i = 0; i <= n; i++) {
        const g = i / n, a = -1.15 + g * 1.6 + up * g + lift * g, l = (13 + 17 * g) * z, b: Pt = [x + (wrist[0] - x) * g, y + (wrist[1] - y) * Math.sqrt(g)], c: Pt = [b[0] + k * Math.cos(a) * l, b[1] - Math.sin(a) * l]
        limb(q, [b, c], 5.4, lit(i % 2 ? cream : quill, t), 3); q.line(b[0], b[1], c[0], c[1], lit(i % 2 ? pale : cream, t)); q.ellipse(c[0], c[1], 1.2, 1.2, lit(dusk, t))
      }
      for (let i = 0; i <= 7; i++) { const g = i / 7, a = -1.2 + g * 1.3 + lift * g, b: Pt = [x + (wrist[0] - x) * g, y + (wrist[1] - y) * Math.sqrt(g)]; limb(q, [b, [b[0] + k * Math.cos(a) * 9 * z, b[1] - Math.sin(a) * 9 * z]], 4, lit(i % 2 ? pale : cream, t), 2) }
      limb(q, curve([[x, y], [x + k * 4 * z, y - 9 * z], wrist, [wrist[0] + k * 8 * z, wrist[1] - 1 - up * 5]]), 4.6, lit(pale, t), 2.6)
    })
    const ribbon = (pts: Pt[], wide: number, f: RGB, hi: RGB, lo: RGB, i: number) => before(p, q => { const way = curve(pts.map(([u, v], k) => [X(u), v + d + sway(step, i + k) * k * 0.6] as Pt)); way.forEach(([x, y], k) => { const t = k / way.length, r = wide * (0.55 + 0.45 * Math.sin(t * 7 + i)) * (1 - t * 0.35); q.rect(x - 1, y - r / 2, 2, r, (_, v) => (v < y - r * 0.2 ? hi : v > y + r * 0.22 ? lo : f)) }) })
    const drape: Fill = (x, y) => { const a = (x - cx) * (side ? -1 : e) + 8, b = y - 46 - d, r = Math.hypot(a, b), n = Math.sin(Math.atan2(b, a) * 9 + Math.sin(r * 0.16) * 0.9 + w * 0.4), g = r + Math.sin(a * 0.9 + b) * 1.5, f = g < 20 ? mauve : g < 33 ? silk : peach; return n > 0.45 ? (g < 20 ? silk : g < 33 ? pale : lit(peach, 1.5)) : n < -0.5 ? (g < 26 ? plum : mauve) : f }
    const skirt = (k: number) => before(p, q => q.poly(([[-6, 52], [6, 51], [14, 54], [24, 52 + w], [34, 56 + w], [43, 54 + w * 2], [46, 62 + w * 2], [40, 67 + w], [45, 75 + w], [36, 77 + w], [32, 84], [24, 80], [17, 87], [10, 80], [4, 84], [1, 74], [-4, 72], [-7, 62]] as Pt[]).map(([u, v]) => [cx + k * u, v + d] as Pt), drape))
    const staff = (q: Pixels, [x0, y0]: Pt, [x1, y1]: Pt) => { const n = Math.hypot(x1 - x0, y1 - y0), a = (x1 - x0) / n, b = (y1 - y0) / n; bar(q, [x0, y0], [x1, y1], 2.6, (x, y) => ((x + y * 2) % 9 < 2 ? shine : bronze)); thorn(q, [x0 + a, y0 + b], [x0 - a * 8, y0 - b * 8], 5, shine); const rx = x1 + a * 7, ry = y1 + b * 7; q.ellipse(rx, ry, 7.4, 7.4, (x, y) => { const r = Math.hypot(x + 0.5 - rx, y + 0.5 - ry); return r < 5 ? null : x + y < rx + ry - 3 ? shine : gold }); q.ellipse(x1, y1, 2.2, 2.2, shine) }
    const shield = (x: number, y: number, rx: number, inside = false) => before(p, q => {
      q.ellipse(x, y, rx, 11, gold); q.ellipse(x - 0.6, y - 0.8, rx - 1, 9.8, shine); q.ellipse(x, y, rx - 2, 9, inside ? bronze : ball(gold, x, y, rx - 1, 9)); const t = rx / 11
      if (inside) { q.rect(x - 1, y - 6, 2, 12, sand); return } q.rect(x - 0.5, y - 6, 1, 12, bronze); q.rect(x - 2, y + 5, 4, 1, bronze); for (const k of [-1, 1]) { q.line(x, y - 4, x + k * 5 * t, y - 3, bronze); q.line(x + k * 5 * t, y - 3, x + k * 5 * t, y + 1, bronze); q.rect(x + k * 5 * t - 2 * t, y + 1, 4 * t, 2, bronze) }
    })
    const tress = (x: number, y: number, k: number, n: number, long: number) => before(p, q => { for (let i = 0; i < n; i++) { const a = sway(step, i), l = long - Math.abs(i - 1) * 3; limb(q, curve([[x, y + i * 2.4], [x + k * l * 0.33, y - 3 + i * 3 + a], [x + k * l * 0.68, y + 2 + i * 3.2 - a], [x + k * l, y - 3 + i * 3.8 + a * 1.5]], 6), 4.6, [flax, lock, sand][i % 3], 1.5) } })
    const greave = (hip: Pt, knee: Pt, ankle: Pt) => before(p, q => { limb(q, [hip, knee], 6.5, skin, 6); limb(q, [knee, ankle], 5.6, gold, 4.4); q.ellipse(knee[0], knee[1], 3.6, 3.4, ball(shine, knee[0], knee[1], 4, 4)); q.line(knee[0] + 1, knee[1] + 3, ankle[0] + 1, ankle[1], bronze); thorn(q, [ankle[0], ankle[1]], [ankle[0] + (side ? 5 : 1), ankle[1] + 7], 4.6, gold) })
    const cuirass = (x: number, r: number) => before(p, q => { q.poly([[x - r, 38 + d], [x + r, 38 + d], [x + r * 0.85, 46 + d], [x + r * 0.75, 53 + d], [x - r * 0.75, 53 + d], [x - r * 0.85, 46 + d]], back ? slab(silk, x - r, r * 2) : (u, v) => ((u * 2 + v * 3) % 7 < 2 ? bronze : slab(gold, x - r, r * 2) instanceof Function ? (u < x - r * 0.3 ? shine : gold) : gold)); q.rect(x - r * 0.8, 52 + d, r * 1.6, 2, bronze) })
    if (side) {
      const hx = cx + 4, hy = 30 + d
      wing(cx - 3, 50 + d, -1, 0.95, -0.55, 0.8); wing(cx + 1, 42 + d, -1, 1.05, 0.6, 0.82); wing(cx - 3, 42 + d, -1, 1.25, 0.15)
      before(p, q => staff(q, [cx - 16, 84 + d + w], [cx + 31, 17 + d]))
      skirt(-1); greave([cx + 2, 56 + d], [cx + 10, 64 + d - w], [cx + 7 + w, 76 + d]); ribbon([[-3, 53], [-16, 57], [-28, 50], [-44, 54]], 7, peach, lit(peach, 1.5), quill, 0)
      tress(hx - 2, hy - 3, -1, 6, 27); cuirass(cx, 6.5)
      before(p, q => { q.ellipse(hx, hy, 6, 6.8, skin); q.rect(hx + 5, hy, 2, 2, skin); q.poly([[hx - 7, hy + 7], [hx - 7, hy - 3], [hx - 3, hy - 8], [hx + 3, hy - 8], [hx + 6, hy - 4], [hx + 1, hy - 3], [hx - 1, hy + 2], [hx - 3, hy + 9]], (x, y) => ((x * 2 + y) % 5 < 2 ? lock : flax)) }); p.rect(hx + 3, hy - 1, 2, 2, hex('#4a3a5a')); p.rect(hx + 3, hy + 4, 3, 1, hex('#b0504c'))
      before(p, q => { limb(q, [[cx + 1, 41 + d], [cx + 10, 44 + d], [cx + 18, 37 + d]], 4.6, skin, 4); limb(q, [[cx + 11, 43 + d], [cx + 16, 39 + d]], 5, gold) })
      shield(cx + 6, 49 + d, 7); return
    }
    const hx = cx, hy = 30 + d
    const wings = () => { wing(X(5), 50 + d, e, 1, -0.6, 0.82); wing(X(-5), 50 + d, -e, 1, -0.6, 0.82); wing(X(4), 41 + d, e, 1.28, 0.2); wing(X(-4), 41 + d, -e, 1.2, 0.25) }
    const rod = () => before(p, q => staff(q, [X(-30), 80 + d + w], [X(25), 17 + d]))
    const raised = () => before(p, q => { limb(q, [[X(6), 40 + d], [X(13), 38 + d], [X(18), 27 + d]], 4.8, skin, 4.2); limb(q, [[X(14), 36 + d], [X(17), 30 + d]], 5.2, gold); q.ellipse(X(18), 25.5 + d, 2.8, 2.6, skin) })
    if (back) { shield(X(-18), 42 + d, 10, true); rod(); raised(); skirt(e); cuirass(cx, 8); wings(); ribbon([[3, 53], [16, 58], [28, 52], [44, 54]], 7, peach, lit(peach, 1.5), quill, 0); tress(hx, hy - 3, e, 6, 30); before(p, q => { q.ellipse(hx, hy, 7.5, 8, (x, y) => ((x * 2 + y) % 5 < 2 ? lock : flax)); q.poly([[hx - 7, hy + 2], [hx + 7, hy + 2], [hx + 8, hy + 12], [hx + 2, hy + 15], [hx - 5, hy + 12]], (x, y) => ((x * 2 + y + Math.round(Math.sin(y) * 2)) % 6 < 2 ? lock : (x + y) % 7 < 2 ? sand : flax)) }); return }
    wings(); ribbon([[-5, 54], [-16, 62], [-26, 58], [-38, 66]], 6, mauve, silk, plum, 2)
    rod(); tress(hx + 2, hy - 7, 1, 7, 36); skirt(1); greave([cx - 1, 56 + d], [cx - 3 + w, 64 + d], [cx + 2 + w * 2, 77 + d]); ribbon([[4, 52], [16, 46], [28, 50], [44, 42]], 6, peach, lit(peach, 1.5), quill, 0)
    cuirass(cx, 8); raised()
    before(p, q => { q.ellipse(hx, hy - 1, 7.4, 7.8, flax); q.rect(hx - 6, hy, 12, 8, sand); q.ellipse(hx, hy + 1, 5.6, 6.2, skin); limb(q, [[hx - 2, hy - 7], [hx - 6, hy - 2], [hx - 6.5, hy + 5]], 3, lock, 2); limb(q, [[hx + 1, hy - 7], [hx + 6, hy - 3], [hx + 7, hy + 4]], 3, flax, 2.4) })
    for (const x of [hx - 4, hx + 2]) { p.rect(x, hy - 1, 2, 3, hex('#4a3a5a')); p.set(x, hy - 1, WHITE); p.rect(x, hy - 3, 2, 1, sand) } p.rect(hx - 1, hy + 5, 2, 1, hex('#b0504c'))
    before(p, q => limb(q, [[cx - 7, 41 + d], [cx - 13, 45 + d]], 5, gold)); shield(cx - 18, 42 + d, 11)
  } },
} satisfies Record<string, Beast>

/** Where she stands on the canvas: the silks need the room on the side they blow to. */
function X0(back: boolean) { return back ? 66 : 60 }
