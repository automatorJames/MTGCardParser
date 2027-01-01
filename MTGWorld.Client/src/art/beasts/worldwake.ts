import { type Fill, hex, lit, Pixels, type RGB } from '../pixels.ts'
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
/** A rope, horn or tail along a curve, from one thickness to another; `f` may band it along its length or shade it across. */
const rope = (p: Pixels, at: Pt[], wide: number, end: number, f: RGB | ((t: number, i: number) => Fill)) => { const c = curve(at); c.forEach(([x, y], i) => { const t = i / (c.length - 1), r = Math.max(0.6, (wide + (end - wide) * t) / 2); p.ellipse(x, y, r, r, typeof f === 'function' ? f(t, i) : f) }) }
/** Three tones on something round, lit from above and the left, in the colors given. */
const round = (x: number, y: number, rx: number, ry: number, hi: RGB, f: RGB, lo: RGB) => (u: number, v: number): RGB => { const k = ((u - x) / rx) * 0.5 + ((v - y) / ry) * 0.8; return k < -0.4 ? hi : k > 0.42 ? lo : f }
/** A horn: a rope, pale along its upper left edge. */
const horn = (p: Pixels, at: Pt[], wide: number, f: RGB, end = 1) => { rope(p, at, wide, end, lit(f, 0.66)); const c = curve(at); c.forEach(([x, y], i) => { const t = i / (c.length - 1), r = ((wide + (end - wide) * t) / 2) * 0.62; if (r > 0.45) p.ellipse(x - r * 0.45, y - r * 0.3, Math.max(0.6, r), Math.max(0.6, r), f) }) }

/** Worldwake. */
export const WORLDWAKE = {
  /** A white-haired smith in dark leather, eyes shut and legs crossed on a red rug that carries her along, one arm wrapped in red; on either side of her hangs a black boulder cracked through with fire, a white-hot sword lying in its mold, and threads of heat run from one to the other. */
  stoneforgeMystic: { w: 122, h: 86, body: 42, glow: 0.14, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', a = (step * Math.PI) / 2, e = back ? -1 : 1, d = sink(step), cx = 61, X = (u: number) => cx + e * u, hot = step % 2
    const rock = hex('#352b35'), rim = hex('#5d4c55'), pit = hex('#1d1620'), lava = hex('#e0501c'), fire = hex('#ff9a34'), glow = hex('#ffdc62'), heart = hex('#fffbe2'), clay = hex('#8c5930')
    const skin = hex('#f0d3b8'), blush = hex('#fff0dc'), dusk = hex('#b98d78'), hide = hex('#5a3530'), tan = hex('#8a5640'), dark = hex('#33222a'), red = hex('#cf3a30'), pale = hex('#f6ecd2'), straw = hex('#c9b48e'), rug = hex('#7e2529')
    // `m` is which way its mold lies, toward her; `up` whether its sword stands on its hilt.
    const boulder = (x: number, y: number, m: number, k: number, up: boolean, dim = 1) => before(p, q => {
      const P = (u: number, v: number): Pt => [x + m * u * 19 * k, y + v * 24 * k], on = (c: RGB) => lit(c, dim)
      q.poly([P(-1, -0.2), P(-0.82, -0.62), P(-0.35, -0.72), P(0.1, -0.95), P(0.6, -0.9), P(0.95, -0.5), P(0.9, 0.55), P(0.5, 0.78), P(0.1, 0.96), P(-0.4, 0.74), P(-0.85, 0.5)], (u, v) => { const s = (u - x) / (19 * k), t = (v - y) / (24 * k), c = Math.sin(s * 4 + t * 2.4) + Math.sin(t * 5.2 - s * 3.1); return on(t < -0.5 + Math.sin(s * 9) * 0.1 ? rim : c > 0.75 ? rim : c < -0.5 || t > 0.6 ? pit : rock) })
      const crack = (at: Pt[], hotter = false) => at.forEach((b, i) => { if (i) q.line(...P(...at[i - 1]), ...P(...b), on(hotter && i === 1 ? fire : i > 2 && !hot ? hex('#a8381c') : lava)) })
      crack([[0.3, -0.5], [0, -0.42], [-0.25, -0.55], [-0.6, -0.4]], true); crack([[0, -0.42], [-0.15, -0.12], [-0.5, -0.1], [-0.88, 0.1]]); crack([[0.35, 0], [0.05, 0.08], [-0.15, -0.12]], true); crack([[0.05, 0.08], [-0.05, 0.4], [-0.4, 0.35], [-0.65, 0.5]], true); crack([[0.45, 0.5], [0.15, 0.6], [-0.05, 0.4]], true); crack([[0.15, 0.6], [0.05, 0.85]])
      const A = P(0.5, -0.98), B = P(0.98, 0.78), L = Math.hypot(B[0] - A[0], B[1] - A[1]), T: Pt = [(B[0] - A[0]) / L, (B[1] - A[1]) / L], N: Pt = [-T[1], T[0]], at = (t: number, n = 0): Pt => { const t1 = up ? 1 - t : t; return [A[0] + T[0] * L * t1 + N[0] * n, A[1] + T[1] * L * t1 + N[1] * n] }
      q.poly([at(-0.08, -3), at(-0.06, 4), at(0.2, 6), at(0.8, 6), at(1.05, 4), at(1.07, -3), at(0.8, -6), at(0.2, -6)], on(clay)); q.line(...at(0.02, 5), ...at(0.96, 5), on(lit(clay, 0.6))); q.line(...at(0.02, -5), ...at(0.96, -5), on(lit(clay, 1.3)))
      for (const [c, w] of [[lava, 7], [fire, 5], [glow, 3.6], [heart, 1.9]] as [RGB, number][]) { bar(q, at(0.02), at(0.22), w * 0.75, c); bar(q, at(0.24, -w / 2 - 3), at(0.24, w / 2 + 3), w * 0.75, c); bar(q, at(0.24), at(0.86), w, c); bar(q, at(0.86), at(1.02), w, c, 0.8) }
    })
    const bob = Math.round(Math.sin(a) * 1.6), near = 37 + bob, far = 35 - bob
    boulder(X(-38), near, e, 1, false, back ? 0.85 : 1); boulder(X(38), far, -e, side ? 0.86 : 1, true, side || back ? 0.85 : 1)
    // The rug, which ripples along just off the ground.
    before(p, q => { for (let u = -37; u <= 37; u++) { const y = 75 + Math.round(Math.sin(u * 0.22 - a) * 1.3), x = cx + u, t = Math.abs(u); q.rect(x, y, 1, 8, t > 35 ? straw : t > 31 ? hex('#3d1620') : rug); if (t < 31) { q.set(x, y + 1, hex('#3d1620')); q.set(x, y + 6, hex('#3d1620')); if (u % 6 === 0) q.rect(x, y + 3, 2, 2, hex('#d08a4a')) } q.set(x, y + 7, lit(rug, 0.55)); if (t > 35 && u % 2) q.set(x, y + 8, straw) } })
    const lace = (q: Pixels, x0: number, y0: number, x1: number, y1: number, f: RGB, n = 3) => { for (let i = 1; i <= n; i++) { const t = i / (n + 1), l = Math.hypot(x1 - x0, y1 - y0), nx = -(y1 - y0) / l, ny = (x1 - x0) / l, x = x0 + (x1 - x0) * t, y = y0 + (y1 - y0) * t; q.line(x - nx * 3, y - ny * 3, x + nx * 2.4, y + ny * 2.4, f) } }
    const arm = (sh: Pt, el: Pt, ha: Pt, wrap: RGB) => before(p, q => { limb(q, [sh, el], 6.4, round(sh[0], sh[1] + 4, 5, 8, tan, hide, dark), 5.6); lace(q, ...sh, ...el, dark); limb(q, [el, ha], 5.6, wrap, 4.6); lace(q, ...el, ...ha, lit(wrap, 0.55)); q.ellipse(ha[0], ha[1] + 1, 3.3, 2.7, skin); q.rect(ha[0] - 2, ha[1] + 2, 1, 2, dusk); q.rect(ha[0] + 1, ha[1] + 2, 1, 2, dusk) })
    const spikes = (q: Pixels, x: number, y: number, at: [number, number, number, number][]) => at.forEach(([u, v, m, n], i) => q.poly([[x + u - 2.5, y + v], [x + u + 2.5, y + v], [x + m + Math.sin(a + i) * 0.6, y + n]], i % 3 === 1 ? straw : pale))
    if (side) {
      const x = 55, hx = 59, hy = 36 + d
      before(p, q => limb(q, [[x + 2, 69], [x + 21, 69], [x + 9, 74]], 9, lit(hide, 0.7), 7))
      before(p, q => { q.poly([[x - 6, 51 + d], [x + 1, 48 + d], [x + 6, 51 + d], [x + 7, 57 + d], [x + 4, 62 + d], [x + 6, 72], [x - 7, 72], [x - 5, 62 + d]], slab(hide, x - 6, 13)); q.rect(x - 5, 63 + d, 10, 2, dark); q.rect(x - 2, 64 + d, 5, 5, tan); q.line(x + 2, 51 + d, x + 5, 60 + d, dark); q.ellipse(x - 1, 50 + d, 5, 2.4, skin) })
      before(p, q => { limb(q, [[x, 69], [x + 20, 70]], 10, round(x + 10, 69, 14, 6, tan, hide, dark), 9); limb(q, [[x + 19, 71], [x + 3, 75]], 8, dark, 6); q.ellipse(x + 1, 76, 4, 2.6, hex('#4a3a40')) })
      before(p, q => { q.rect(hx - 4, hy + 7, 5, 6, dusk); q.ellipse(hx, hy, 9, 9.5, round(hx + 4, hy + 2, 11, 11, blush, skin, dusk)); q.poly([[hx + 8, hy], [hx + 11, hy + 3], [hx + 7, hy + 5]], skin); q.rect(hx + 3, hy + 2, 5, 1, INK); q.set(hx + 4, hy + 3, INK); q.rect(hx + 6, hy + 7, 2, 1, hex('#a8574c')) })
      before(p, q => { q.ellipse(hx - 4, hy - 3, 8.5, 8, round(hx - 4, hy - 3, 9, 9, WHITE, pale, straw)); spikes(q, hx, hy, [[-9, 2, -13, 11], [-6, 3, -8, 13], [-2, 2, -3, 11], [-7, -6, -15, -9], [-3, -9, -10, -15], [1, -8, 3, -14], [3, -6, 7, 1]]); q.line(hx - 9, hy - 2, hx - 7, hy + 6, straw); q.line(hx - 4, hy, hx - 3, hy + 7, straw) })
      arm([x - 1, 52 + d], [x + 5, 62 + d], [x + 17, 66], tan); return
    }
    const hy = 36 + d, hx = cx
    const shins = () => { before(p, q => limb(q, [[cx + e * 20, 71], [cx - e * 6, 76]], 8, dark, 7)); before(p, q => limb(q, [[cx - e * 20, 71], [cx + e * 6, 76]], 8, hex('#43323a'), 7)) }
    const thighs = () => { for (const u of [-1, 1]) before(p, q => { limb(q, [[cx + u * 5, 69], [cx + u * 21, 70]], 10, round(cx + u * 14, 69, 14, 6, tan, hide, dark), 9); q.line(cx + u * 17, 66, cx + u * 18, 74, dark) }) }
    if (!back) { thighs(); shins() }
    before(p, q => { q.poly([[cx - 10, 50 + d], [cx - 5, 47 + d], [cx + 5, 47 + d], [cx + 10, 50 + d], [cx + 8, 56 + d], [cx + 6, 62 + d], [cx + 9, 71], [cx - 9, 71], [cx - 6, 62 + d], [cx - 8, 56 + d]], slab(hide, cx - 9, 18)); if (back) { q.poly([[cx - 9, 50 + d], [cx - 5, 47 + d], [cx + 5, 47 + d], [cx + 9, 50 + d], [cx, 54 + d]], skin); q.rect(cx, 54 + d, 1, 10, dark); for (const v of [55, 58, 61]) { q.line(cx - 2, v + d, cx + 2, v + 2 + d, straw) } q.rect(cx - 7, 64 + d, 14, 2, dark); return }
      q.poly([[cx - 9, 50 + d], [cx - 5, 47 + d], [cx + 5, 47 + d], [cx + 9, 50 + d], [cx + 6, 52 + d], [cx - 6, 52 + d]], skin); q.line(cx - 4, 47 + d, cx - 7, 54 + d, dark, 2); q.line(cx + 3, 47 + d, cx + 6, 54 + d, dark, 2); q.rect(cx - 7, 53 + d, 14, 1, tan); q.rect(cx, 54 + d, 1, 9, dark); for (const v of [56, 59]) { q.set(cx - 2, v + d, straw); q.set(cx + 2, v + d, straw) } q.rect(cx - 7, 63 + d, 14, 2, dark); q.rect(cx - 1, 63 + d, 3, 2, hex('#d9a24a')); q.poly([[cx - 6, 65 + d], [cx + 6, 65 + d], [cx + 8, 72], [cx, 74], [cx - 8, 72]], hex('#6e2628')); q.rect(cx - 10, 64 + d, 5, 6, tan); q.rect(cx - 10, 66 + d, 5, 1, dark) })
    if (back) thighs()
    arm([X(-10), 52 + d], [X(-17), 61 + d], [X(-21), 67], tan); arm([X(10), 52 + d], [X(17), 61 + d], [X(21), 67], red)
    before(p, q => { q.rect(cx - 2, hy + 7, 5, 6, dusk); q.ellipse(hx, hy, 9.5, 9.5, round(hx, hy, 10, 10, blush, skin, dusk)); if (back) return; for (const u of [-1, 1]) { const x = hx + u * 4 - 2; q.rect(x, hy + 3, 4, 1, INK); q.set(x - 1 + (u > 0 ? 5 : 0), hy + 2, INK); q.rect(x, hy, 4, 1, straw) } q.rect(hx, hy + 5, 1, 1, dusk); q.rect(hx - 1, hy + 7, 3, 1, hex('#a8574c')); q.rect(cx - 4, 47 + d, 8, 1, dark); q.rect(cx - 1, 48 + d, 2, 2, hex('#b8a890')) })
    before(p, q => {
      if (back) { q.ellipse(hx, hy - 1, 10.5, 10, round(hx, hy, 11, 10, WHITE, pale, straw)); spikes(q, hx, hy, [[-8, 5, -11, 13], [-4, 7, -5, 14], [0, 7, 1, 15], [4, 7, 6, 14], [8, 5, 11, 12], [-2, -8, -9, -15], [-6, -6, -15, -9], [3, -8, 2, -14]]); for (const u of [-5, 0, 5]) q.line(hx + u, hy - 4, hx + u * 1.2, hy + 6, straw); return }
      q.poly([[hx - 10, hy + 1], [hx - 9, hy - 6], [hx - 4, hy - 10], [hx + 4, hy - 10], [hx + 9, hy - 6], [hx + 10, hy + 1], [hx + 7, hy - 1], [hx + 3, hy - 4], [hx - 2, hy - 1], [hx - 7, hy]], round(hx, hy - 3, 11, 9, WHITE, pale, straw)); spikes(q, hx, hy, [[-8, -2, -10, 11], [8, -2, 10, 11], [-7, -1, -6, 8], [2, -8, 8, -15], [5, -7, 15, -10], [-2, -8, 1, -14], [0, -6, -5, 2]]); q.line(hx - 1, hy - 8, hx - 6, hy - 3, straw); q.line(hx + 3, hy - 8, hx + 7, hy - 3, straw)
    })
  }, spark(p, view, step) {
    const a = (step * Math.PI) / 2, e = view === 'back' ? -1 : 1
    for (let i = 0; i < 5; i++) for (let u = -19; u <= 19; u++) { const y = Math.round(12 + i * 5 + Math.sin(u * 0.16 + i * 1.9 + a) * 2.4 + e * u * 0.05), x = 61 + u; if (!p.solid(x, y) && (u * 3 + i * 7 + step * 5 + 200) % 17 > 2) p.set(x, y, i % 2 ? hex('#e0501c') : hex('#ff9a34')) }
    for (let i = 0; i < 6; i++) { const x = 45 + ((i * 29) % 33), y = 30 - ((i * 11 + step * 4) % 26); if (!p.solid(x, y)) p.set(x, y, hex('#ffdc62')) }
  } },
  /** A tall pale vampire in black, her chin high under horns and a headdress like the bones of a bat's wing, one long arm and one short, with cords swinging from it, spikes on her shoulders and a skirt of ragged tiers; at her side shuffles a bald bent servant in white fur, blindfolded, all grin and red claws. */
  kalastriaHighborn: { w: 114, h: 100, body: 46, paint(p, view, step) {
    const s = legs(step), d = sink(step), foot = 98, back = view === 'back', side = view === 'side', e = back ? -1 : 1, sway = [0, 1, 0, -1][step % 4]
    const black = hex('#262638'), sheen = hex('#5a6690'), pit = hex('#14131f'), rim = hex('#7fa0aa'), skin = hex('#ecdbe2'), shade = hex('#b79ab4'), rouge = hex('#c23a52'), iron = hex('#3c3d55'), silver = hex('#9fb0bd')
    const fur = hex('#d5d3dd'), snow = hex('#f6f5f8'), ash = hex('#8886a0'), robe = hex('#4a4068'), flesh = hex('#dba9a0'), claw = hex('#d2504a'), band = hex('#6e1f30')
    const x = side ? 72 : back ? 48 : 65, sx = side ? 32 : back ? 86 : 27
    // The servant.
    const hand = (u: number, v: number, m: number) => before(p, q => { for (const [k, n, o, r] of [[-7, -3, -10, 2], [-6, -8, -9, -5], [-1, -10, -4, -12], [4, -8, 3, -12], [6, -1, 8, -5]]) rope(q, [[u, v], [u + m * k, v + n], [u + m * o + m * sway, v + r]], 3.6, 1, t => (t > 0.75 ? hex('#7a2230') : claw)); q.ellipse(u, v, 3.6, 3.6, claw); q.rect(u - 2, v - 1, 2, 2, hex('#ef8a78')) })
    const servant = () => {
      const b = 1 - d, hy = 60 + b, hx = side ? sx + 11 : sx + e * 5, m = back ? 1 : -1
      before(p, q => { for (const u of [-1, 1]) { const l = side ? s * u * 4 : 0; q.rect(sx + u * 6 - 4 + l, foot - 4 - (u * s > 0 ? 2 : 0), 9, 4, pit) } q.poly([[sx - 11, 74], [sx + 11, 74], [sx + 13, foot - 2], [sx + 7, foot - 5], [sx + 2, foot - 2], [sx - 4, foot - 5], [sx - 9, foot - 2], [sx - 13, foot - 4]], slab(robe, sx - 13, 26)); q.line(sx - 3, 80, sx - 4 + sway, 94, lit(robe, 0.65)); q.line(sx + 4, 82, sx + 5 + sway, 94, lit(robe, 0.65)) })
      const arm = () => { const sh: Pt = side ? [sx - 5, 69 + b] : [sx + m * 10, 70 + b], el: Pt = side ? [sx - 14, 64 + b] : [sx + m * 17, 66 + b], ha: Pt = side ? [sx - 12, 51 + b + s] : [sx + m * 15, 52 + b + s]; before(p, q => { limb(q, [sh, el, ha], 7, robe, 5); bar(q, [el[0] + (ha[0] - el[0]) * 0.5, el[1] + (ha[1] - el[1]) * 0.5], ha, 6.4, black); q.line(el[0] - 2, el[1] - 7, el[0] + 3, el[1] - 7, silver) }); hand(ha[0], ha[1] - 4, side ? 1 : -m) }
      arm()
      const shag = () => before(p, q => { q.ellipse(sx - (side ? 2 : 0), 71 + b, 15, 12, round(sx, 71 + b, 16, 13, snow, fur, ash)); for (let r = 0; r < 3; r++) for (let i = 0; i < 7; i++) { const u = sx - 15 + i * 4.6 + (r % 2) * 2, v = 68 + b + r * 6; q.poly([[u - 1, v], [u + 5, v], [u + 2 + sway * 0.5, v + 8]], (i + r) % 3 === 0 ? ash : (i + r) % 3 === 1 ? snow : fur) } })
      const skull = () => before(p, q => {
        q.ellipse(hx, hy, 8, 8, round(hx, hy, 9, 9, hex('#f6d3c8'), flesh, hex('#9c6a78')))
        if (back) { q.poly([[hx - 7, hy], [hx - 13, hy - 4], [hx - 7, hy + 4]], claw); q.poly([[hx + 7, hy], [hx + 13, hy - 4], [hx + 7, hy + 4]], claw); q.rect(hx - 8, hy - 2, 16, 3, band); q.rect(hx - 1, hy - 3, 3, 5, lit(band, 1.4)); q.line(hx + 1, hy + 2, hx + 3, hy + 6, band); return }
        if (side) { q.poly([[hx + 6, hy + 1], [hx + 11, hy + 4], [hx + 6, hy + 5]], flesh); q.rect(hx - 8, hy - 3, 17, 5, band); q.rect(hx + 2, hy - 2, 6, 2, lit(band, 1.6)); q.poly([[hx, hy + 4], [hx + 8, hy + 4], [hx + 6, hy + 8], [hx + 1, hy + 7]], pit); for (let i = 0; i < 4; i++) q.rect(hx + 1 + i * 2, hy + 4, 1, 3, WHITE); q.poly([[hx - 5, hy + 2], [hx - 12, hy - 4], [hx - 2, hy - 1]], claw); return }
        q.poly([[hx - 7, hy - 1], [hx - 12, hy - 5], [hx - 7, hy + 4]], claw); q.poly([[hx + 7, hy - 1], [hx + 13, hy - 6], [hx + 7, hy + 4]], claw); q.rect(hx - 8, hy - 3, 16, 5, band); q.rect(hx - 6, hy - 2, 5, 2, lit(band, 1.6)); q.rect(hx + 1, hy - 2, 5, 2, lit(band, 1.6))
        q.poly([[hx - 6, hy + 3], [hx + 6, hy + 3], [hx + 4, hy + 7], [hx - 4, hy + 7]], pit); for (let i = 0; i < 6; i++) { q.rect(hx - 5 + i * 2, hy + 3, 1, 2, WHITE); if (i && i < 5) q.rect(hx - 5 + i * 2, hy + 6, 1, 1, WHITE) }
      })
      if (back) { skull(); shag() } else { shag(); skull() }
    }
    servant()
    // The lady.
    const hy = 31 + d, hx = x + (side ? 1 : 0), L = side ? -1 : e
    const bone = (at: Pt[], wide: number, end = 1) => { rope(p, at, wide, end, black); const c = curve(at); c.forEach(([u, v], i) => { const t = i / (c.length - 1), r = ((wide + (end - wide) * t) / 2) * 0.7; if (r > 0.7) p.ellipse(u, v - r * 0.6, Math.max(0.6, r * 0.6), 0.7, t < 0.8 ? sheen : iron) }) }
    const P = (u: number, v: number): Pt => [hx + L * u, hy + v]
    const dress = () => {
      const tier = (y: number, top: number, low: number, long: number, n: number, f: RGB) => before(p, q => { const at: Pt[] = [[x - top, y], [x + top, y]]; for (let i = 0; i <= n * 2; i++) at.push([x + low - (low * 2 * i) / (n * 2) + (i % 2 ? sway * 0.7 : 0), y + long - (i % 2 ? 0 : 5)]); q.poly(at, (u, v) => { const k = (u - x) / low; return v > y + long - 2 ? rim : k < -0.62 ? sheen : k > 0.55 ? pit : (Math.round(u - sway * ((v - y) / long)) + 300) % 5 === 0 ? lit(f, 0.66) : f }) })
      tier(78, 11, 16, foot - 78, 7, black); tier(68, 10, 14, 20, 6, iron); tier(60, 6, 14, 15, 5, black)
      for (const u of [-1, 1]) before(p, q => { for (const [k, n] of [[17, 70], [18, 65], [15, 75]]) q.poly([[x + u * 6, 59], [x + u * 9, 68], [x + u * k, n + sway]], n === 70 ? sheen : black) })
      before(p, q => { q.poly(side ? [[x - 5, 43 + d], [x + 1, 41 + d], [x + 6, 45 + d], [x + 7, 50 + d], [x + 4, 56 + d], [x + 5, 63], [x - 6, 63], [x - 3, 56 + d]] : [[x - 10, 43 + d], [x - 3, 40 + d], [x + 3, 40 + d], [x + 10, 43 + d], [x + 8, 50 + d], [x + 5, 56 + d], [x + 7, 63], [x - 7, 63], [x - 5, 56 + d], [x - 8, 50 + d]], slab(black, x - 8, 16))
        if (side) { q.line(x + 2, 46 + d, x + 4, 55 + d, silver); q.line(x - 4, 60, x + 4, 62, silver); return }
        if (back) { q.rect(x, 43 + d, 1, 18, sheen); for (const v of [47, 51, 55]) q.line(x - 3, v + d, x + 3, v + d, silver) } else { q.poly([[x - 4, 40 + d], [x + 4, 40 + d], [x, 49 + d]], skin); q.line(x - 5, 41 + d, x, 50 + d, silver); q.line(x + 5, 41 + d, x, 50 + d, silver); q.rect(x, 51 + d, 1, 9, silver); for (const v of [53, 56]) q.rect(x - 2, v + d, 5, 1, sheen) } q.line(x - 6, 60, x, 63, silver); q.line(x + 6, 60, x, 63, silver); q.ellipse(x, 62.5, 2, 2, rouge) })
    }
    const arm = (u: number) => { const w = side ? 0 : u, h: Pt = side ? [x + 1 + s * 4, 65] : [x + w * 14, 65 + u * s]; before(p, q => { limb(q, [[x + w * 10 - (side ? 1 : 0), 46 + d], [side ? x - 3 + s : x + w * 13, 55 + d], h], 5, black, 4); q.line(h[0] - 1, h[1] - 9, h[0] - 1, h[1] - 3, sheen); q.ellipse(h[0], h[1], 2.4, 2.6, skin); for (const k of [-1, 1]) q.line(h[0] + k, h[1] + 2, h[0] + k + (side ? 1 : 0), h[1] + 5, k > 0 ? shade : skin) })
      before(p, q => { const c: Pt = side ? [x - 1, 44 + d] : [x + w * 11, 44 + d], m = side ? -1 : w; horn(q, [[c[0], c[1]], [c[0] + m * 6, c[1] - 3], [c[0] + m * 8, c[1] - 9]], 4, iron); horn(q, [[c[0], c[1] + 2], [c[0] + m * 6, c[1] + 2], [c[0] + m * 10, c[1] - 2]], 3.4, iron); q.ellipse(c[0], c[1], 4.6, 4, round(c[0], c[1], 5, 4, sheen, black, pit)) }) }
    const crown = (q: Pixels) => { const keep = p; p = q
      bone([P(4, -5), P(14, -14), P(29, -14), P(43, -5)], 8); bone([P(13, -13), P(17, -20), P(23, -22)], 4.6); bone([P(19, -14), P(24, -7), P(22, 0)], 4); bone([P(31, -13), P(36, -6), P(34, 1)], 3.4); bone([P(5, -1), P(14, -3), P(24, 4), P(25, 9)], 5)
      if (!side) { bone([P(-4, -5), P(-12, -11), P(-20, -8), P(-22, -1)], 5.6); bone([P(-12, -10), P(-15, -15), P(-19, -16)], 3); bone([P(-5, -1), P(-11, -2), P(-14, 4)], 4) } p = keep }
    if (!back) before(p, crown)
    dress(); if (side) arm(1); else { arm(-1); arm(1) }
    before(p, q => {
      q.rect(x - 2, hy + 6, 4, 6 + (side ? 1 : 0), shade)
      if (back) { q.ellipse(hx, hy, 7.4, 8.4, round(hx, hy, 8, 9, sheen, black, pit)); q.line(hx, hy - 7, hx, hy + 7, sheen); q.poly([[hx - 7, hy], [hx - 11, hy - 3], [hx - 7, hy + 4]], skin); q.poly([[hx + 7, hy], [hx + 11, hy - 3], [hx + 7, hy + 4]], shade); return }
      if (side) { q.ellipse(hx, hy, 6.8, 8, round(hx - 1, hy, 9, 10, WHITE, skin, shade)); q.poly([[hx + 5, hy - 1], [hx + 8.5, hy + 2], [hx + 5, hy + 3]], skin); q.poly([[hx, hy + 5], [hx + 6, hy + 5], [hx + 5, hy + 9], [hx + 1, hy + 8]], skin); q.rect(hx + 4, hy - 1, 2, 2, rouge); q.line(hx + 2, hy - 3, hx + 6, hy - 2, pit); q.rect(hx + 5, hy + 5, 2, 1, rouge); q.poly([[hx - 7, hy + 1], [hx - 7, hy - 7], [hx, hy - 9], [hx + 6, hy - 5], [hx, hy - 4], [hx - 2, hy + 1], [hx - 3, hy + 7]], black); q.poly([[hx - 2, hy + 1], [hx - 7, hy - 3], [hx - 2, hy + 4]], shade); return }
      q.poly([[hx - 6.5, hy - 6], [hx + 6.5, hy - 6], [hx + 7, hy + 1], [hx + 4, hy + 7], [hx + 1, hy + 9], [hx - 1, hy + 9], [hx - 4, hy + 7], [hx - 7, hy + 1]], round(hx, hy, 9, 11, WHITE, skin, shade)); q.poly([[hx - 7, hy], [hx - 10, hy - 3], [hx - 6, hy + 3]], skin); q.poly([[hx + 7, hy], [hx + 10, hy - 3], [hx + 6, hy + 3]], shade)
      for (const u of [-1, 1]) { q.rect(hx + u * 3.5 - 1.5, hy, 3, 2, rouge); q.set(hx + u * 3.5 - 0.5, hy, WHITE); q.line(hx + u * 1, hy - 1, hx + u * 6, hy - 3, pit) } q.rect(hx, hy + 3, 1, 1, shade); q.rect(hx - 2, hy + 5, 4, 1, rouge); q.set(hx - 1, hy + 6, rouge); q.set(hx - 5, hy + 3, shade); q.set(hx + 4, hy + 3, shade)
      q.poly([[hx - 8, hy - 2], [hx - 7, hy - 8], [hx, hy - 10], [hx + 7, hy - 8], [hx + 8, hy - 2], [hx + 4, hy - 5], [hx, hy - 3], [hx - 4, hy - 5]], black); q.line(hx - 6, hy - 7, hx - 1, hy - 8, sheen)
    })
    if (back) before(p, crown)
    before(p, q => { const u = side ? [1, -4] : [-1, 1]; for (const k of u) { const m = side ? 1 : k, c = side ? hx + k : hx + k * 3; horn(q, [[c, hy - 7], [c + m * 4, hy - 12], [c + m * 2, hy - 20]], 4.4, sheen); if (!side) horn(q, [[hx + k * 6, hy - 5], [hx + k * 10, hy - 9], [hx + k * 10, hy - 14]], 3, sheen) } })
  }, spark(p, view, step) {
    const d = sink(step), side = view === 'side', back = view === 'back', hx = side ? 73 : back ? 48 : 65, hy = 31 + d, L = side ? -1 : back ? -1 : 1, sw = [0, 1.5, 0, -1.5][step % 4], cord = hex('#4d4560')
    const hang = (x0: number, y0: number, x1: number, y1: number, drop: number) => { for (let i = 0; i <= 50; i++) { const t = i / 50, k = Math.sin(t * Math.PI); const x = hx + L * (x0 + (x1 - x0) * t) + sw * k, y = hy + y0 + (y1 - y0) * t + drop * k; if (!side || x > hx - 16 || !p.solid(x, y)) p.set(x, y, i % 7 === 0 ? hex('#9a8fb0') : cord) } }
    hang(42, -4, 15, 38, 14); hang(34, 1, 12, 16, 16); hang(22, 0, 8, 14, 8); if (!side) hang(-21, 0, -11, 14, 8)
  } },
  /** A giant of living green light with no face, only a white swirl burning in its great round body like an eye; two long wavering legs that trail away like veils, arms on arms with long hanging fingers, and streamers of mana flowing out of it every way. */
  omnathLocusOfMana: { w: 124, h: 100, body: 36, glow: 0.5, paint(p, view, step) {
    const s = legs(step), d = sink(step), foot = 98, back = view === 'back', side = view === 'side', a = (step * Math.PI) / 2, e = back ? -1 : 1, cx = 62, X = (u: number) => cx + e * u, by = 38 + d
    const deep = hex('#0f5c3a'), dim = hex('#1c9152'), leaf = hex('#35c26c'), lime = hex('#86f29c'), mist = hex('#d2ffd6'), white = hex('#fbfff6')
    // Light in front of light: the edge between is a deeper green and not a dark line.
    const veil = (draw: (q: Pixels) => void) => { const q = new Pixels(p.w, p.h), own = new Pixels(p.w, p.h); draw(q); own.data.set(q.data); q.outline(0.3); for (let y = 0; y < q.h; y++) for (let x = 0; x < q.w; x++) if (own.solid(x, y)) { const k = (y * q.w + x) * 4; p.set(x, y, [q.data[k], q.data[k + 1], q.data[k + 2]]) } else if (q.solid(x, y) && p.solid(x, y)) p.set(x, y, deep) }
    const wave = (at: Pt[], i: number, k = 1): Pt[] => at.map(([x, y], j) => [x + Math.sin(a + i * 1.7 + j) * j * 0.8 * k, y + Math.cos(a + i * 1.3 + j) * j * 0.9 * k])
    // Streamers: a wide band of light that comes apart into threads at its end.
    const stream = (at: Pt[], i: number, wide: number, t = 1) => veil(q => { const c = wave(at, i), n = c.length - 1; for (const [o, w, f, r] of [[2.6, 0.6, deep, -5], [-2.6, 0.6, dim, 4], [0, 0.85, leaf, 0], [-0.9, 0.28, lime, 1]] as [number, number, RGB, number][]) rope(q, c.map(([u, v], j) => [u, v + o * (wide / 9) + (j === n ? r + Math.sin(a + i + o) : 0)]), wide * w, 0.7, k => lit(k > 0.8 && f === lime ? leaf : f, t)) })
    const arm = (at: Pt[], i: number, m: number, t = 1) => veil(q => {
      const c = wave(at, i, 0.7), [x, y] = c[c.length - 1], z = Math.sin(a + i) * 1.2
      for (const [u, v, k, n, f] of [[-3, 5, -4, 13, dim], [0, 7, 0, 16, leaf], [3, 6, 5, 14, lime], [6, 2, 9, 7, leaf]] as [number, number, number, number, RGB][]) rope(q, [[x, y - 1], [x + m * u, y + v], [x + m * k + z, y + n]], 4, 0.8, lit(f, t))
      rope(q, c, 9.5, 5.5, lit(dim, t)); rope(q, c.map(([u, v]) => [u - 0.6, v - 0.8]), 6, 3.6, lit(leaf, t)); rope(q, c.map(([u, v], j) => [u - 1 + (j % 2), v - 1.6]), 1.9, 1.2, lit(lime, t))
    })
    // Legs like veils hung from the body, knotted at the knee and torn at the hem.
    const leg = (q: Pixels, at: Pt[], i: number, t = 1) => {
      const c = curve(at), n = c.length - 1
      c.forEach(([x, y], j) => { const k = j / n, r = k < 0.5 ? 8 - Math.sin(k * 2 * Math.PI) * 1.6 : 7.4 - Math.sin((k - 0.5) * 2 * Math.PI) * 1.8 + Math.max(0, k - 0.75) * 15; for (let u = -r; u <= r; u += 0.5) { const z = Math.sin(u * 1.05 + k * 7 + i * 2 - a) + Math.sin(u * 0.5 - k * 4) * 0.5; for (let v = 0; v < 2; v++) q.set(x + u, y + v, lit(z > 1 ? lime : z > -0.1 ? leaf : z > -1 ? dim : deep, t)) } })
      const [x, y] = c[n]; for (let u = -11; u <= 11; u += 3) { const l = 2 + Math.abs(Math.sin(u * 2 + a + i)) * 3; q.poly([[x + u - 2, y - 1], [x + u + 2, y - 1], [x + u * 1.15, Math.min(foot + 0.5, y + l + 1)]], lit(u % 2 ? lime : leaf, t)) }
    }
    const orbit = (x: number, y: number, seen: boolean, gx: number, gy: number, under: (q: Pixels) => void) => {
      veil(q => {
        under(q)
        for (let i = 0; i < 17; i++) { const t = -Math.PI * 1.06 + (i / 16) * Math.PI * 1.12, r = 24 + (i % 3) * 2 + Math.sin(a + i * 2.1) * 1.5, l = side ? -0.25 : t < -Math.PI / 2 ? -0.16 : 0.16; rope(q, [[x + Math.cos(t) * 17, y + Math.sin(t) * 15], [x + Math.cos(t + l * 0.4) * 21, y + Math.sin(t + l * 0.4) * 20], [x + Math.cos(t + l) * r, y + Math.sin(t + l) * r * 0.92]], 5, 0.8, i % 2 ? dim : leaf) }
        q.ellipse(x, y, 21, 19, (u, v) => { const r = Math.hypot(u - gx, (v - gy) * 1.05), g = Math.atan2(v - gy, u - gx), z = Math.sin(g * 7 + r * 0.35 - a) * 1.8, y1 = Math.sin(g * 15 + r * 0.22 + a * 0.5); return r + z < 11 ? mist : r + z < 15 ? lime : r + z < 21 ? (y1 > 0.82 ? lime : leaf) : r + z < 29 ? (y1 > 0.6 ? leaf : dim) : y1 > 0.6 ? dim : deep })
        // It hangs down into its legs in strands.
        for (const u of side ? [-9, -4, 1, 6] : [-12, -8, -4, 0, 4, 8, 12]) rope(q, [[x + u * 1.15, y + 11], [x + u * 1.05 + Math.sin(a + u) * 0.8, y + 18], [x + u * 0.9, y + 23 + (Math.abs(u) % 8 ? 2 : 6)]], 4, 1, Math.abs(u) % 8 ? leaf : lime)
      })
      if (!seen) { p.ellipse(gx, gy, 7, 6.4, lime); p.ellipse(gx, gy, 4, 3.6, mist); return }
      const rx = side ? 6.5 : 9.5; p.ellipse(gx, gy, rx, 9.5, white)
      for (const [r, n] of [[3.4, 0], [6.2, 2], [8.4, 4]]) for (let i = 0; i < 26; i++) { const t = a + n + (i / 26) * 4.4, k = r + i * 0.04; p.set(gx + (Math.cos(t) * k * rx) / 9.5, gy + Math.sin(t) * k, r > 8 ? lime : hex('#7fd99a')) } p.ellipse(gx, gy, 1.8, 1.8, hex('#2c9a58'))
    }
    const lift = (k: number) => foot - 4 - (k > 0 ? 3 : 0)
    if (side) {
      const x = 59, c = by
      stream([[x - 8, c - 8], [x - 24, c - 20], [x - 40, c - 17], [x - 52, c - 24]], 0, 10); stream([[x - 2, c - 14], [x - 9, c - 25], [x - 26, c - 31]], 1, 8); stream([[x - 10, c + 4], [x - 27, c + 7], [x - 40, c], [x - 52, c + 3]], 2, 8, 0.92); stream([[x - 6, c + 12], [x - 15, c + 30], [x - 30, c + 42], [x - 48, c + 50]], 3, 9, 0.92)
      arm([[x + 12, c - 1], [x + 30, c - 1], [x + 41, c + 12]], 4, 1, 0.72); arm([[x + 11, c + 7], [x + 24, c + 12], [x + 31, c + 25]], 5, 1, 0.8)
      orbit(x, c, true, x + 12, c - 5, q => { leg(q, [[x - 1, c + 14], [x + 2 - s * 3, c + 34], [x - 1 - s * 10, lift(-s)]], 0, 0.68); leg(q, [[x + 1, c + 14], [x + 3 + s * 3, c + 34], [x + 1 + s * 10, lift(s)]], 1) })
      arm([[x - 9, c + 4], [x - 18, c + 17], [x - 13, c + 31]], 7, -1, 0.94); arm([[x - 2, c + 6], [x + 1, c + 20], [x + 14, c + 27]], 6, 1); return
    }
    stream([[X(-12), by - 9], [X(-26), by - 21], [X(-42), by - 20], [X(-57), by - 13]], 0, 11); stream([[X(8), by - 13], [X(18), by - 25], [X(36), by - 31]], 1, 9); stream([[X(13), by - 5], [X(30), by - 8], [X(44), by - 16], [X(57), by - 14]], 2, 10); stream([[X(-14), by - 2], [X(-30), by - 6], [X(-46), by + 4]], 4, 7, 0.9); stream([[X(10), by + 12], [X(20), by + 31], [X(33), by + 45], [X(50), by + 52]], 3, 11, 0.94)
    arm([[X(-15), by + 1], [X(-33), by + 4], [X(-44), by + 18]], 5, -e, 0.86); arm([[X(15), by + 1], [X(33), by + 3], [X(45), by + 16]], 6, e, 0.86)
    arm([[X(-13), by + 8], [X(-25), by + 15], [X(-28), by + 30]], 7, -e); arm([[X(13), by + 8], [X(26), by + 14], [X(30), by + 28]], 8, e)
    orbit(cx, by, !back, cx + (back ? 1 : -1), by - 4, q => { leg(q, [[X(6), by + 14], [X(11), by + 36], [X(13), lift(-s)]], 1, 0.88); leg(q, [[X(-6), by + 14], [X(-10), by + 36], [X(-14), lift(s)]], 0) })
  }, spark(p, _view, step) { for (let i = 0; i < 12; i++) { const x = 10 + ((i * 41) % 104), y = 90 - ((i * 23 + step * 5) % 84); if (!p.solid(x, y)) { p.set(x, y, hex('#a8ffb4')); if (i % 3 === 0) p.set(x, y + 1, hex('#2fb765')) } } } },
  /** A great horned demon, dark against wings that glow orange as if the sun stood behind them; embers for eyes, a fan of curved horns, a ragged kilt, one fist clenched, and a long notched black sword that he trails point down. */
  abyssalPersecutor: { w: 136, h: 104, body: 37, glow: 0.08, paint(p, view, step) {
    const s = legs(step), d = sink(step), foot = 102, back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = 68, X = (u: number) => cx + e * u, w = [0, 2, 3, 1][step % 4]
    const hide = hex('#65504a'), lit1 = hex('#b98058'), dark = hex('#35282c'), pit = hex('#1a1218'), bone = hex('#a8917c'), blade = hex('#3a3238'), edge = hex('#8d7f80'), fur = hex('#57412f'), tuft = hex('#8a6a48'), brass = hex('#c49a5c'), ember = hex('#ff5a26'), flame = hex('#ffd35a')
    const flesh = (x: number, y: number, rx: number, ry: number, t = 1): Fill => (u, v) => lit(round(x, y, rx, ry, lit1, hide, dark)(u, v), t)
    // Wings with the light behind them: pale gold by the shoulder, out through orange to dusk at the tips.
    const sheet = (root: Pt, wrist: Pt, tips: Pt[], t = 1) => before(p, q => {
      const rim: Pt[] = [root, wrist]; tips.forEach((b, i) => { rim.push(b); const n = tips[i + 1]; if (n) { const m: Pt = [(b[0] + n[0]) / 2, (b[1] + n[1]) / 2], z = 0.2; for (const [k, f] of [[0.25, 0.75], [0.5, 1], [0.75, 0.75]]) { const u = b[0] + (n[0] - b[0]) * k, v = b[1] + (n[1] - b[1]) * k; rim.push([u + (wrist[0] - m[0]) * z * f, v + (wrist[1] - m[1]) * z * f]) } } })
      const far = Math.hypot(tips[0][0] - root[0], tips[0][1] - root[1]), tone = [hex('#ffe39a'), hex('#ffb04e'), hex('#ee7a2c'), hex('#b8482a'), hex('#73303a'), hex('#3c2434')]
      q.poly(rim, (u, v) => { const k = (Math.hypot(u - root[0], (v - root[1]) * 1.15) / far) * 5.3 - 0.5 + Math.sin(u * 0.5 + v * 0.3) * 0.16; return lit(tone[Math.max(0, Math.min(5, Math.floor(k)))], t) })
      for (const b of tips) bar(q, wrist, b, 2.4, lit(hex('#4a2c2c'), t), 1)
      bar(q, root, wrist, 6.5, lit(hide, t), 4); q.line(root[0] - 1, root[1], wrist[0] - 1, wrist[1], lit(lit1, t)); q.ellipse(wrist[0], wrist[1], 2.6, 2.6, lit(bone, t))
    })
    const horns = (x: number, y: number) => { for (const u of side ? [0.55, 1] : [-1, 1]) before(p, q => { const m = side ? -1 : u, t = side && u < 1 ? 3 : 0; horn(q, [[x + m * 7 + t, y - 4], [x + m * 17 + t, y - 4], [x + m * 23 + t, y - 13], [x + m * 18 + t, y - 24]], 7.5, bone); horn(q, [[x + m * 3 + t, y - 8], [x + m * 8 + t, y - 15], [x + m * 6 + t, y - 23], [x + m * 10 + t, y - 32]], 6.2, bone) }); before(p, q => horn(q, [[x + (side ? 4 : 0), y - 8], [x + (side ? 8 : 0), y - 13], [x + (side ? 7 : 0), y - 18]], 4.4, bone)) }
    const sword = (h: Pt, tip: Pt) => before(p, q => {
      const l = Math.hypot(tip[0] - h[0], tip[1] - h[1]), T: Pt = [(tip[0] - h[0]) / l, (tip[1] - h[1]) / l], N: Pt = [-T[1], T[0]], at = (t: number, n: number): Pt => [h[0] + T[0] * t + N[0] * n, h[1] + T[1] * t + N[1] * n]
      const rim: Pt[] = [at(5, -3.4)]; for (let t = 9; t < l - 8; t += 5) rim.push(at(t, -4.6), at(t + 3, -3)); rim.push(at(l, 0)); for (let t = l - 10; t > 6; t -= 5) rim.push(at(t, 4.6), at(t - 3, 3)); rim.push(at(5, 3.4))
      q.poly(rim, blade); bar(q, at(7, 2.2), at(l - 7, 1.6), 1.4, edge); bar(q, at(7, -0.6), at(l - 9, -0.6), 1.2, pit); bar(q, at(-10, 0), at(6, 0), 3.4, fur); bar(q, at(5, -6), at(5, 6), 3, edge); q.ellipse(...at(-12, 0), 3.2, 3.2, round(...at(-12, 0), 3, 3, brass, edge, blade))
    })
    const fist = (x: number, y: number, t = 1) => before(p, q => { q.ellipse(x, y, 6, 5.4, flesh(x, y, 6, 6, t)); for (const u of [-3, 0, 3]) q.rect(x + u, y, 1, 4, dark); q.rect(x - 4, y - 1, 8, 1, dark) })
    const arm = (at: Pt[], m: number, t = 1) => before(p, q => { const [a, b, c] = at; for (const k of [0.1, 0.45, 0.8]) { const x = b[0] + (c[0] - b[0]) * k, y = b[1] + (c[1] - b[1]) * k; q.poly([[x - 2, y - 3], [x + 2, y + 3], [x + m * 9, y - 5]], lit(bone, t * 0.85)) } limb(q, at, 12, flesh(b[0], b[1] - 4, 13, 13, t), 8); q.ellipse(a[0], a[1], 9, 8, flesh(a[0], a[1], 9, 9, t)); bar(q, [b[0] + (c[0] - b[0]) * 0.72, b[1] + (c[1] - b[1]) * 0.72], [b[0] + (c[0] - b[0]) * 0.9, b[1] + (c[1] - b[1]) * 0.9], 9.5, lit(fur, t)) })
    const leg = (at: Pt[], m: number, t = 1) => { before(p, q => { const [, k, f] = at; limb(q, at, 14, flesh(k[0], k[1] - 2, 11, 17, t), 8.5); q.poly([[f[0] - 5, f[1] - 3], [f[0] + 5, f[1] - 3], [f[0] + 6 + (m > 0 ? 4 : 0), foot - (at[2][1] < foot - 5 ? 3 : 0)], [f[0] - 6 - (m < 0 ? 4 : 0), foot - (at[2][1] < foot - 5 ? 3 : 0)]], lit(hide, t)); const y = foot - (at[2][1] < foot - 5 ? 3 : 0); for (const u of [-6, -1, 4]) q.rect(f[0] + u + m * 2, y - 2, 3, 2, lit(bone, t)) }); before(p, q => q.ellipse(at[1][0] + (side ? 2 : 0), at[1][1], 4, 3.4, lit(lit1, t * 0.9))) }
    const kilt = (x: number, half: number) => { before(p, q => { for (let r = 0; r < 2; r++) for (let i = 0; i < 7; i++) { const u = x - half + (i * half * 2) / 6; q.poly([[u - 3.5, 70 + d + r * 4], [u + 3.5, 70 + d + r * 4], [u + (u - x) * 0.18 - s * (i % 2 ? 1.5 : 0.5), 83 + d + r * 5 - Math.abs(i - 3)]], (i + r) % 3 === 0 ? tuft : (i + r) % 3 === 1 ? fur : lit(fur, 0.68)) } }); before(p, q => { q.rect(x - half - 1, 68 + d, half * 2 + 2, 4, dark); for (let i = 0; i < 4; i++) q.ellipse(x - half + 3 + i * ((half * 2 - 6) / 3), 70 + d, 2.8, 2.8, round(x - half + 3 + i * ((half * 2 - 6) / 3), 70 + d, 3, 3, hex('#f0d49a'), brass, fur)) }) }
    if (side) {
      const x = 66, hx = 84, hy = 42 + d
      sheet([x - 1, 46 + d], [x + 1, 9 + w], [[x - 22, 4 + w * 1.5], [x - 44, 20 + w * 2], [x - 45, 44 + w], [x - 25, 56 + w]], 0.72)
      arm([[x + 9, 48 + d], [x + 20, 58 + d - s], [x + 32, 55 + d - s]], -1, 0.7); fist(x + 35, 55 + d - s, 0.75)
      leg([[x - 1, 75 + d], [x + 7 - s * 6, 84 + d], [x - 1 - s * 13, foot - 4 - (s < 0 ? 3 : 0)]], 1, 0.68); leg([[x - 1, 75 + d], [x + 8 + s * 6, 84 + d], [x + s * 13, foot - 4 - (s > 0 ? 3 : 0)]], 1)
      before(p, q => { q.poly([[x - 9, 72 + d], [x - 11, 60 + d], [x - 8, 46 + d], [x + 2, 40 + d], [x + 14, 43 + d], [x + 15, 54 + d], [x + 8, 62 + d], [x + 8, 73 + d]], flesh(x + 2, 56 + d, 15, 18)); q.line(x + 4, 56 + d, x + 12, 55 + d, dark); q.line(x + 4, 62 + d, x + 7, 61 + d, dark); q.line(x + 4, 66 + d, x + 7, 65 + d, dark) }); kilt(x - 1, 10)
      horns(hx, hy)
      before(p, q => { bar(q, [x + 8, 46 + d], [hx - 2, hy + 2], 12, hide, 10); q.poly([[hx - 8, hy - 7], [hx, hy - 10], [hx + 8, hy - 6], [hx + 9, hy - 2], [hx + 13, hy + 2], [hx + 11, hy + 5], [hx + 2, hy + 5], [hx - 7, hy + 5]], flesh(hx, hy, 11, 10)); q.poly([[hx - 4, hy + 5], [hx + 2, hy + 9], [hx + 10, hy + 9], [hx + 9, hy + 13], [hx, hy + 13], [hx - 7, hy + 6]], hide); q.poly([[hx + 1, hy + 5], [hx + 11, hy + 5], [hx + 9, hy + 9], [hx + 2, hy + 9]], ember); for (const u of [3, 6, 9]) { q.rect(hx + u, hy + 5, 1, 2, bone); q.rect(hx + u - 1, hy + 8, 1, 2, bone) } q.poly([[hx + 2, hy - 3], [hx + 9, hy - 1], [hx + 8, hy + 1], [hx + 3, hy]], ember); q.rect(hx + 5, hy - 2, 2, 2, flame); q.line(hx, hy - 5, hx + 9, hy - 3, pit, 1) })
      sheet([x - 5, 47 + d], [x - 14, 8 + w * 1.5], [[x - 40, 5 + w * 2], [x - 58, 28 + w * 2], [x - 53, 54 + w], [x - 33, 62 + w], [x - 17, 60 + w]])
      sword([x + 26, 65 + d + s], [x + 55, 100]); arm([[x + 1, 50 + d], [x + 8, 64 + d + s], [x + 23, 64 + d + s]], -1); fist(x + 26, 65 + d + s); return
    }
    const wings = () => { for (const u of [-1, 1]) sheet([cx + u * 7, 48 + d], [cx + u * 25, 5 + w * 1.5], [[cx + u * 52, 6 + w * 2.5], [cx + u * 65, 30 + w * 2], [cx + u * 56, 56 + w], [cx + u * 35, 64 + w], [cx + u * 15, 62]]) }
    if (!back) wings()
    leg([[X(-7), 76 + d], [X(-15), 84 + d], [X(-13), foot - 4 - (s > 0 ? 4 : 0)]], -e, 0.86); leg([[X(7), 76 + d], [X(13), 85 + d], [X(14), foot - 4 - (s < 0 ? 4 : 0)]], e)
    if (back) sword([X(-39), 64 + d + s], [X(-58), 101])
    const torso = () => before(p, q => { q.poly([[cx - 22, 48 + d], [cx - 12, 42 + d], [cx + 12, 42 + d], [cx + 22, 48 + d], [cx + 17, 58 + d], [cx + 11, 73 + d], [cx - 11, 73 + d], [cx - 17, 58 + d]], flesh(cx, 56 + d, 21, 16)); if (back) { q.rect(cx, 46 + d, 1, 24, dark); for (const u of [-1, 1]) { q.line(cx + u * 5, 50 + d, cx + u * 13, 58 + d, dark); q.line(cx + u * 4, 62 + d, cx + u * 9, 65 + d, dark) } return } q.rect(cx, 52 + d, 1, 17, dark); for (const u of [-1, 1]) { q.line(cx + u * 2, 59 + d, cx + u * 13, 57 + d, dark); q.line(cx + u * 2, 63 + d, cx + u * 8, 62 + d, dark); q.line(cx + u * 2, 66 + d, cx + u * 7, 66 + d, dark) } })
    torso(); kilt(cx, 12); if (back) wings()
    arm([[X(-20), 50 + d], [X(-32), 58 + d + s], [X(-38), 64 + d + s]], -e); if (!back) sword([X(-39), 64 + d + s], [X(-58), 101]); fist(X(-39), 64 + d + s); arm([[X(20), 50 + d], [X(33), 59 + d - s], [X(31), 71 + d - s]], e, 0.92); fist(X(31), 74 + d - s, 0.92)
    const hx = cx, hy = 43 + d
    if (back) { before(p, q => q.ellipse(hx, hy - 2, 9.5, 9, flesh(hx, hy - 2, 10, 10))); horns(hx, hy); return }
    horns(hx, hy)
    before(p, q => {
      q.poly([[hx - 10, hy - 6], [hx - 4, hy - 10], [hx + 4, hy - 10], [hx + 10, hy - 6], [hx + 10, hy + 2], [hx + 7, hy + 6], [hx + 7, hy + 12], [hx + 3, hy + 16], [hx - 3, hy + 16], [hx - 7, hy + 12], [hx - 7, hy + 6], [hx - 10, hy + 2]], flesh(hx, hy + 1, 12, 13))
      for (const u of [-1, 1]) { q.poly([[hx + u * 2, hy], [hx + u * 9, hy - 4], [hx + u * 9, hy], [hx + u * 4, hy + 2]], ember); q.rect(hx + u * 5 - 1, hy - 2, 2, 2, flame); q.line(hx + u * 1, hy - 1, hx + u * 9, hy - 6, pit); q.line(hx + u * 1, hy - 2, hx + u * 9, hy - 7, lit1); q.poly([[hx + u * 10, hy], [hx + u * 16, hy - 2], [hx + u * 10, hy + 5]], hide) } q.rect(hx - 1, hy + 3, 1, 1, pit); q.rect(hx + 1, hy + 3, 1, 1, pit)
      q.poly([[hx - 6, hy + 5], [hx + 6, hy + 5], [hx + 5, hy + 13], [hx - 5, hy + 13]], hex('#c8381e')); q.rect(hx - 3, hy + 8, 6, 2, flame); for (const u of [-5, -2, 1, 4]) q.rect(hx + u, hy + 5, 1, u === -5 || u === 4 ? 4 : 2, hex('#f0e0c0')); for (const u of [-4, -1, 0, 3]) q.rect(hx + u, hy + 11, 1, 2, hex('#f0e0c0'))
    })
  } },
  /** A red goblin in a long-eared red helmet, grinning, a hooked black blade flung out behind, on the saddle of a beast that is mostly mouth: jaws agape with splayed pale teeth and a blue gullet, a red hide drawn over the top like a hood, and a fat orange tail that curls. */
  goblinRoughrider: { w: 132, h: 100, body: 45, paint(p, view, step) {
    const s = legs(step), d = sink(step), foot = 98, back = view === 'back', side = view === 'side', a = (step * Math.PI) / 2, e = back ? -1 : 1, gape = [2, 0, 2, 4][step % 4], sw = Math.sin(a) * 2
    const red = hex('#c03a2a'), blaze = hex('#ef7a34'), wine = hex('#742030'), flank = hex('#7d6a78'), pale = hex('#b3a2a4'), dusk = hex('#493a50'), gum = hex('#5a6fa0'), maw = hex('#241a38'), tooth = hex('#f2e4bc'), old = hex('#b59a72'), skin = hex('#dc7350'), glow = hex('#f8b88a'), dim = hex('#9c3c38'), strap = hex('#4a3026'), steel = hex('#3b4450'), shine = hex('#b9c8cc'), ivory = hex('#e6d9b8')
    const tail = (at: Pt[], wide: number) => before(p, q => { const c = curve(at), n = c.length; rope(q, at, wide, 3, (t, i) => (u, v) => { const [x, y] = c[Math.min(n - 1, i)], k = (v - y) / (wide * (1 - t) + 3) + (u - x) * 0.01; return i % 7 === 0 ? wine : k < -0.12 ? blaze : k > 0.2 ? dusk : red }) })
    const fang = (q: Pixels, x: number, y: number, x1: number, y1: number, wide = 4) => { const mx = (x + x1) / 2, my = (y + y1) / 2; rope(q, [[x, y], [mx + (y1 - y) * 0.1, my], [x1, y1]], wide, 0.8, old); rope(q, [[x - 0.6, y - 0.6], [mx + (y1 - y) * 0.1 - 0.6, my - 0.6], [x1, y1]], wide * 0.6, 0.6, tooth) }
    const limbs = (x: number, top: number, f: number, t = 1, m = 1) => before(p, q => { const y = foot - 4 - (f ? 3 : 0); limb(q, [[x, top], [x + m * 4, top + 10], [x + m * f, y - 1]], 13, (u, v) => lit(round(x, top + 6, 10, 14, pale, flank, dusk)(u, v), t), 9); q.ellipse(x + m * (f + 2), y + 1, 8, 4, lit(flank, t)); for (const u of [-5, 0, 5]) fang(q, x + m * (f + 3) + u, y + 1, x + m * (f + 5) + u, y + 4, 3.4) })
    const knob = (q: Pixels, x: number, y: number, lean: number) => { bar(q, [x, y], [x + lean, y - 7], 4, red); q.ellipse(x + lean, y - 8, 3, 2.6, round(x + lean, y - 8, 3, 3, blaze, red, wine)) }
    const ring = (x: number, y: number) => before(p, q => { q.ellipse(x, y, 4.4, 4.4, round(x, y, 5, 5, ivory, hex('#8d8478'), steel)); q.ellipse(x, y, 1.8, 1.8, maw) })
    const hook = (h: Pt, m: number) => before(p, q => { const [x, y] = h; bar(q, [x - m * 2, y + 1], [x + m * 9, y - 4], 3.4, strap); q.poly([[x + m * 8, y - 7], [x + m * 16, y - 12], [x + m * 23, y - 12], [x + m * 27, y - 7], [x + m * 28, y], [x + m * 23, y - 5], [x + m * 19, y - 6], [x + m * 15, y - 2], [x + m * 16, y + 3], [x + m * 10, y - 1]], steel); q.line(x + m * 14, y - 3, x + m * 19, y - 7, shine); q.line(x + m * 19, y - 7, x + m * 24, y - 6, shine); q.line(x + m * 24, y - 6, x + m * 27, y - 2, shine) })
    const arm = (at: Pt[], t = 1) => before(p, q => { limb(q, at, 6.5, (u, v) => lit(round(at[1][0], at[1][1] - 1, 9, 6, glow, skin, dim)(u, v), t), 4.6); const [b, c] = [at[1], at[2]]; bar(q, [b[0] + (c[0] - b[0]) * 0.55, b[1] + (c[1] - b[1]) * 0.55], [b[0] + (c[0] - b[0]) * 0.85, b[1] + (c[1] - b[1]) * 0.85], 6.4, strap); q.ellipse(c[0], c[1], 3.4, 3.2, lit(skin, t)) })
    // His helmet grows ears like a hare's, blown sideways, and a knob behind.
    const head = (x: number, y: number, turn: 'f' | 's' | 'b') => {
      before(p, q => { const f = turn === 's' ? -1 : 1, ear = (m: number, l: number, u: number) => rope(q, [[x + m * 6, y - 3], [x + m * 13, y - 6 - u], [x + m * l, y - 3 - u + sw * 0.6]], 7, 1, t => (t < 0.3 ? red : t < 0.75 ? blaze : red)); ear(-1, 20, turn === 's' ? 2 : 3); ear(1, turn === 's' ? 13 : 20, f < 0 ? 6 : 3) })
      before(p, q => {
        q.ellipse(x, y, 9, 8.6, round(x, y, 9, 9, glow, skin, dim)); if (turn === 'b') { q.ellipse(x, y - 1, 9.6, 8.8, round(x, y, 10, 9, blaze, red, wine)); q.rect(x - 1, y - 8, 2, 14, wine); horn(q, [[x, y - 8], [x - 1, y - 13], [x - 5, y - 15]], 4, red); return }
        const u = turn === 's' ? 3 : 0
        if (turn === 's') { q.poly([[x + 7, y - 1], [x + 14, y + 3], [x + 7, y + 4]], skin); q.rect(x + 3, y - 2, 4, 3, hex('#ffe25a')); q.rect(x + 5, y - 2, 2, 2, INK); q.poly([[x + 1, y + 4], [x + 10, y + 3], [x + 8, y + 8], [x + 3, y + 8]], maw); for (const k of [2, 4, 6, 8]) q.rect(x + k, y + 4, 1, 2, tooth); q.rect(x + 4, y + 7, 1, 1, tooth) }
        else { for (const m of [-1, 1]) { q.rect(x + m * 4 - 2, y - 2, 4, 3, hex('#ffe25a')); q.rect(x + m * 3 - 0.5, y - 2, 2, 2, INK) } q.poly([[x - 1.5, y], [x + 1.5, y], [x + 2, y + 3], [x - 2, y + 3]], glow); q.poly([[x - 7, y + 3], [x + 7, y + 3], [x + 4, y + 8], [x - 4, y + 8]], maw); for (let i = 0; i < 6; i++) { q.rect(x - 6 + i * 2.3, y + 3, 1, 2, tooth); if (i > 1 && i < 5) q.rect(x - 7 + i * 2.3, y + 7, 1, 1, tooth) } }
        q.poly([[x - 9.5, y + (turn === 's' ? 3 : -1)], [x - 8, y - 7], [x - 3, y - 10], [x + 3, y - 10], [x + 8, y - 7], [x + 9.5, y - 2], [x + 4 + u, y - 4], [x + u, y - 3], [x - 3, y - 4]], round(x, y - 5, 10, 7, blaze, red, wine)); horn(q, [[x - 1, y - 9], [x - 2, y - 13], [x - 6, y - 15]], 4, red); q.rect(x - 4, y - 8, 1, 2, ivory); q.rect(x + 1, y - 9, 1, 2, ivory); q.rect(x + 5, y - 7, 1, 2, ivory)
      })
    }
    if (side) {
      const b = 62 + d, gx = 54, gy = 46 + d
      tail([[42, b + 6], [23, b + 14], [13, b + 2], [16, b - 13], [28, b - 16 + sw], [31, b - 8 + sw]], 21)
      limbs(44, b + 10, -s * 5, 0.66); limbs(72, b + 12, s * 5, 0.66)
      // The body, and the jaws that it all runs out into.
      before(p, q => { q.ellipse(53, b + 5, 24, 17, (u, v) => { const t = (v - b - 5) / 17 + Math.sin(u * 0.45) * 0.12; return t < -0.62 ? blaze : t < -0.25 ? red : (Math.round(u * 1.2 + v * 0.5) + 300) % 9 === 0 ? dusk : t < 0.3 ? pale : t < 0.62 ? flank : dusk }); q.ellipse(72, b + 1, 16, 20, round(70, b, 17, 20, pale, flank, dusk)) })
      const lower = b + 22 + gape, up = b - 24 - gape
      before(p, q => { q.poly([[72, b - 14], [86, b - 18], [102, up + 11], [110, up + 12], [98, b - 4], [94, b + 6], [102, lower - 5], [96, lower], [84, lower - 1], [74, b + 14]], maw); q.poly([[76, b - 12], [88, b - 13], [101, up + 13], [90, b - 5], [85, b + 2], [88, b + 10], [96, lower - 4], [84, lower - 4], [78, b + 6]], gum); q.poly([[80, b - 7], [89, b - 7], [85, b + 2], [89, b + 12], [82, b + 9], [79, b]], hex('#33325c')); rope(q, [[82, b + 8], [90, b + 10 + gape * 0.5], [98, b + 7 + sw]], 6, 2, hex('#d8708a')) })
      before(p, q => { for (const [x, y, u, v] of [[82, lower - 3, 85, lower - 12], [89, lower - 3, 93, lower - 13], [96, lower - 2, 102, lower - 13], [102, lower - 1, 113, lower - 8]]) fang(q, x, y, u, v, 5); q.poly([[66, b + 9], [76, b + 12], [88, lower - 4], [103, lower - 5], [107, lower], [98, lower + 5], [82, lower + 3], [68, b + 21]], round(86, lower - 2, 22, 9, pale, flank, dusk)); q.line(76, b + 16, 90, lower, dusk); q.line(80, b + 21, 94, lower + 2, dusk) })
      before(p, q => { for (const [x, y, u, v] of [[84, b - 16, 84, b - 6], [91, up + 10, 94, b - 6], [98, up + 9, 103, up + 22], [104, up + 7, 112, up + 20], [109, up + 5, 121, up + 15], [110, up + 2, 125, up + 7]]) fang(q, x, y, u, v, 5.5) })
      before(p, q => { knob(q, 88, up + 4, -1); knob(q, 101, up + 1, 2); q.poly([[60, b - 11], [70, b - 18], [84, up + 3], [98, up - 1], [111, up], [114, up + 4], [107, up + 9], [92, up + 11], [80, b - 11], [72, b - 3], [64, b - 3]], (u, v) => { const t = v - (b - 18 - (u - 70) * 0.17); return t < 3 ? blaze : t < 9 ? red : wine }); q.line(72, b - 9, 106, up + 7, wine); q.ellipse(78, b - 9, 3.2, 2.8, hex('#ffe25a')); q.rect(78, b - 10, 2, 3, INK); q.line(74, b - 13, 82, b - 12, wine) })
      limbs(36, b + 12, s * 5); limbs(66, b + 14, -s * 5)
      before(p, q => { q.poly([[42, b - 10], [66, b - 12], [66, b - 6], [42, b - 4]], strap); q.ellipse(42, b - 9, 5, 4, ivory); q.ellipse(42, b - 9, 2.4, 2, old) }); ring(69, b - 17); ring(77, b - 19)
      arm([[gx + 4, gy - 14], [gx + 11, gy - 6], [gx + 17, gy - 6]], 0.75); before(p, q => { const c = curve([[gx + 17, gy - 4], [gx + 16, gy + 6], [gx + 17, gy + 18 + sw], [gx + 29, b + 16]]); for (const [u, v] of c) q.rect(u, v, 2, 1, strap) })
      before(p, q => { q.poly([[gx - 6, gy - 17], [gx + 6, gy - 17], [gx + 7, gy - 8], [gx + 4, gy + 1], [gx + 5, gy + 6], [gx - 7, gy + 6], [gx - 5, gy - 4]], round(gx, gy - 9, 9, 12, glow, skin, dim)); q.line(gx - 5, gy - 15, gx + 5, gy - 3, strap, 2); q.rect(gx - 6, gy, 12, 3, strap); q.rect(gx + 1, gy, 3, 3, ivory); for (const u of [-5, -1, 3]) q.poly([[gx + u - 2, gy + 2], [gx + u + 3, gy + 2], [gx + u, gy + 9]], hex('#7b6a5c')) })
      before(p, q => { limb(q, [[gx - 1, gy + 6], [gx + 11, gy + 10], [gx + 7, gy + 23]], 7.5, round(gx + 6, gy + 11, 10, 10, glow, skin, dim), 5.5); q.poly([[gx + 3, gy + 22], [gx + 10, gy + 22], [gx + 16, gy + 27], [gx + 3, gy + 27]], strap) })
      head(gx + 4, gy - 25, 's'); hook([gx - 22, gy - 19 - s], -1); arm([[gx - 4, gy - 14], [gx - 13, gy - 15 - s], [gx - 22, gy - 18 - s]]); return
    }
    const cx = 66, X = (u: number) => cx + e * u, b = 66 + d, gy = 44 + d
    const rider = () => {
      if (!back) { arm([[X(5), gy - 14], [X(12), gy - 7], [X(8), gy + 1]], 0.85) }
      before(p, q => { q.poly([[cx - 8, gy - 17], [cx + 8, gy - 17], [cx + 8, gy - 9], [cx + 5, gy], [cx + 7, gy + 7], [cx - 7, gy + 7], [cx - 5, gy], [cx - 8, gy - 9]], round(cx, gy - 8, 11, 13, glow, skin, dim)); q.line(X(-7), gy - 15, X(5), gy - 2, strap, 2); q.rect(cx - 7, gy, 14, 3, strap); if (!back) { q.rect(cx - 2, gy, 4, 3, ivory); q.line(cx - 4, gy - 9, cx - 1, gy - 9, dim); q.line(cx + 2, gy - 9, cx + 5, gy - 9, dim) } else q.rect(cx, gy - 14, 1, 12, dim); for (const u of [-6, -2, 2, 6]) q.poly([[cx + u - 3, gy + 2], [cx + u + 3, gy + 2], [cx + u, gy + 10]], hex('#7b6a5c')) })
      for (const u of [-1, 1]) before(p, q => { limb(q, [[cx + u * 5, gy + 6], [cx + u * 15, gy + 9], [cx + u * 17, gy + 20]], 7.5, round(cx + u * 12, gy + 10, 9, 9, glow, skin, dim), 5.5); q.poly([[cx + u * 17 - 4, gy + 19], [cx + u * 17 + 4, gy + 19], [cx + u * 19 + 4, gy + 25], [cx + u * 19 - 5, gy + 25]], strap) })
      if (back) arm([[X(5), gy - 14], [X(13), gy - 8], [X(11), gy + 2]], 0.85)
      hook([X(-25), gy - 18 - s], -e); arm([[X(-6), gy - 14], [X(-15), gy - 14 - s], [X(-25), gy - 17 - s]]); head(cx, gy - 25, back ? 'b' : 'f')
    }
    if (back) {
      for (const u of [-1, 1]) limbs(cx + u * 20, b + 8, u * s > 0 ? 1 : 0, 0.9, u)
      before(p, q => { q.ellipse(cx, b + 2, 26, 22, (u, v) => { const t = (v - b) / 22, k = Math.abs(u - cx) / 26; return t + k * 0.5 < -0.1 ? blaze : k < 0.35 || t < -0.2 ? red : (Math.round(u + v * 0.6) + 300) % 9 === 0 ? dusk : t < 0.35 ? flank : dusk }); q.rect(cx - 14, b - 17, 28, 6, strap) })
      rider(); tail([[cx, b + 2], [cx + 3, b + 21], [cx - 20, b + 24], [cx - 44, b + 16], [cx - 51, b - 2], [cx - 42, b - 14 + sw], [cx - 36, b - 7 + sw]], 25); return
    }
    tail([[cx + 12, b + 4], [cx + 32, b + 16], [cx + 50, b + 4], [cx + 51, b - 12], [cx + 40, b - 17 + sw], [cx + 36, b - 9 + sw]], 20)
    for (const u of [-1, 1]) limbs(cx + u * 22, b + 8, u * s > 0 ? 1 : 0, 0.9, u)
    before(p, q => q.ellipse(cx, b, 26, 22, round(cx, b, 27, 22, pale, flank, dusk))); rider()
    // Nothing but mouth, from in front.
    const o = gape * 0.6, my = b + 9
    before(p, q => { q.ellipse(cx, my, 26, 20 + o, round(cx, my, 27, 22, pale, flank, dusk)); q.ellipse(cx, my + 1, 21.5, 16 + o, gum); q.ellipse(cx, my + 2, 17, 12.5 + o, maw); q.ellipse(cx, my + 2, 9, 7 + o, hex('#120c20')); rope(q, [[cx, my + 9 + o], [cx + 1, my + 13 + o], [cx + 4 + sw, my + 17 + o]], 9, 5, hex('#d8708a')) })
    before(p, q => { for (const u of [-1, 1]) { for (const [x, y, m, n] of [[19, 11, 13, 1], [13, 16, 10, 5], [6, 18, 5, 10], [23, 5, 25, -7]]) fang(q, cx + u * x, my + y + o * 0.8, cx + u * m, my + n + o * 0.6, 5) } })
    before(p, q => { for (const u of [-1, 1]) for (const [x, y, m, n] of [[3, -15, 3, -4], [10, -14, 11, -1], [17, -11, 20, 1], [23, -7, 30, 2]]) fang(q, cx + u * x, my + y - o * 0.6, cx + u * m, my + n - o * 0.4, 5.4) })
    before(p, q => { for (const u of [-1, 1]) knob(q, cx + u * 18, my - 17 - o, u * 2); q.poly([[cx - 29, my - 3], [cx - 27, my - 13 - o], [cx - 17, my - 20 - o], [cx, my - 22 - o], [cx + 17, my - 20 - o], [cx + 27, my - 13 - o], [cx + 29, my - 3], [cx + 22, my - 8 - o], [cx + 12, my - 13 - o], [cx, my - 14 - o], [cx - 12, my - 13 - o], [cx - 22, my - 8 - o]], (u, v) => { const t = v - (my - 22 - o) - ((u - cx) / 27) ** 2 * 9; return t < 2.5 ? blaze : t < 6 ? red : wine }); for (const u of [-1, 1]) { q.ellipse(cx + u * 11, my - 16 - o, 3.4, 2.8, hex('#ffe25a')); q.rect(cx + u * 10 - 1, my - 17 - o, 2, 3, INK); q.line(cx + u * 7, my - 18 - o, cx + u * 15, my - 20 - o, wine) } })
  } },
} satisfies Record<string, Beast>
