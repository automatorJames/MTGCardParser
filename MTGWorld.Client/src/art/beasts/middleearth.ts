import { type Fill, hex, lit, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, INK, legs, sink, WHITE } from './tools.ts'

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
/** A thin line through several points. */
const thread = (p: Pixels, at: Pt[], f: Fill, wide = 1) => { for (let i = 1; i < at.length; i++) p.line(at[i - 1][0], at[i - 1][1], at[i][0], at[i][1], f, wide) }
/** A smooth way through a few points, as many more. */
const bend = (at: Pt[], n = 4): Pt[] => at.flatMap((b, i) => {
  if (i === at.length - 1) return [b]
  const a = at[Math.max(0, i - 1)], c = at[i + 1], d = at[Math.min(at.length - 1, i + 2)]
  return Array.from({ length: n }, (_, k): Pt => { const t = k / n, q = (j: 0 | 1) => 0.5 * (2 * b[j] + (c[j] - a[j]) * t + (2 * a[j] - 5 * b[j] + 4 * c[j] - d[j]) * t * t + (3 * b[j] - a[j] - 3 * c[j] + d[j]) * t * t * t); return [q(0), q(1)] })
})
/** Something in front of what is painted already, with a dark edge where the two meet to tell them apart. */
const before = (p: Pixels, draw: (q: Pixels) => void) => {
  const q = new Pixels(p.w, p.h), own = new Pixels(p.w, p.h)
  draw(q); own.data.set(q.data); q.outline()
  for (let y = 0; y < q.h; y++) for (let x = 0; x < q.w; x++) if (own.solid(x, y) || (q.solid(x, y) && p.solid(x, y))) { const k = (y * q.w + x) * 4; p.set(x, y, [q.data[k], q.data[k + 1], q.data[k + 2]]) }
}

interface Orc { cx: number; foot: number; s: number; d: number; pate: RGB; skin: RGB; low: boolean }
/** An orc in a crouch behind a drawn bow: bare pate, collar of spikes, leather, a skull at the belt. Seen from behind, left and right change places. */
const orc = (p: Pixels, view: string, { cx, foot, s, d, pate, skin, low }: Orc) => {
  const side = view === 'side', back = view === 'back', e = back ? -1 : 1, X = (u: number) => cx + e * u, sh = foot - 27 + d + (low ? 3 : 0)
  const leather = hex('#6b4028'), dark = hex('#35241f'), rust = hex('#a8683a'), wine = hex('#7c2c3a'), bow = hex('#70382c'), bone = hex('#e6dcc0'), cord = hex('#e8dcc4'), black = hex('#2a2630')
  const hide: Fill = (x, y) => ((y - sh + 60) % 5 < 1 ? dark : e * (x - cx) < -4 ? lit(leather, 1.25) : e * (x - cx) > 4 ? lit(leather, 0.75) : leather)
  const leg = (q: Pixels, x: number, knee: number, ft: number, lift: number, t: number) => {
    const f = foot - lift
    limb(q, [[x, foot - 13 + d], [knee, foot - 9 + d * 0.5]], 6.5, lit(pate, t)); limb(q, [[knee, foot - 8 + d * 0.5], [ft, f - 3]], 6, lit(leather, t), 5)
    q.rect(knee - 3, foot - 10 + d * 0.5, 6, 3, lit(rust, t)); q.rect(ft - (side ? 2 : 3), f - 2, side ? 7 : 6, 2, lit(dark, t * 1.25))
  }
  // The bow bends out from the hand and back twice, and its string runs to the other hand.
  const drawBow = (q: Pixels, g: Pt, h: Pt, strung: boolean) => {
    const dx = g[0] - h[0], dy = g[1] - h[1], n = Math.hypot(dx, dy), ux = dx / n, uy = dy / n, at = (a: number, b: number): Pt => [g[0] + ux * a - uy * b, g[1] + uy * a + ux * b], k = low ? 0.82 : 1
    const arc = (m: number) => bend([at(0, 0), at(1.5 * k, 5 * m * k), at(-3 * k, 9.5 * m * k), at(-8 * k, 11 * m * k), at(-10 * k, 15 * m * k)], 3)
    if (strung) { thread(q, [at(-10 * k, 15 * k), h], cord); thread(q, [at(-10 * k, -15 * k), h], cord); return }
    for (const m of [-1, 1]) { limb(q, arc(m), 3, bow, 2); const t = at(-10 * k, 15 * m * k); q.rect(t[0] - 1, t[1] - 1, 2, 2, black); const w = at(-3 * k, 9.5 * m * k); q.rect(w[0] - 1, w[1] - 1, 3, 2, black) }
    bar(q, at(1, -2.5), at(1, 2.5), 3.4, hex('#b4483a'))
  }
  const arrow = (q: Pixels, g: Pt, h: Pt) => { const dx = g[0] - h[0], dy = g[1] - h[1], n = Math.hypot(dx, dy), ux = dx / n, uy = dy / n; thread(q, [h, [g[0] + ux * 4, g[1] + uy * 4]], rust); const t: Pt = [g[0] + ux * 9, g[1] + uy * 9], b: Pt = [g[0] + ux * 3, g[1] + uy * 3]; q.poly([t, [b[0] - uy * 2.6, b[1] + ux * 2.6], [b[0] + uy * 2.6, b[1] - ux * 2.6]], black) }
  const reach: Pt = low ? [X(side ? 12 : 13), sh + 11 + s * 0.6] : [X(side ? 19 : -22), sh + 1 + s * 0.5]
  const pull: Pt = low ? [X(side ? 1 : -1), sh + 5] : [X(side ? 0 - s : 4 + s), sh + 1]
  const gripArm = (q: Pixels) => { const a: Pt = [X(low ? 7 : side ? 1 : -7), sh + 3], m: Pt = [(a[0] + reach[0]) / 2, (a[1] + reach[1]) / 2 + 1]; limb(q, [a, m, reach], 5, ball(skin, m[0], m[1], 9, 5), 3.6); bar(q, [m[0] * 0.5 + reach[0] * 0.5, m[1] * 0.5 + reach[1] * 0.5], [m[0] * 0.12 + reach[0] * 0.88, m[1] * 0.12 + reach[1] * 0.88], 4.6, dark); q.ellipse(reach[0], reach[1], 2.4, 2.4, skin) }
  const pullArm = (q: Pixels) => { const a: Pt = [X(low ? -7 : side ? -2 : 8), sh + 3], el: Pt = low ? [X(side ? -9 : -11), sh + 9] : [X(side ? -11 - s : 15 + s), sh + 2]; limb(q, [a, el, pull], 5, lit(skin, 0.94), 3.6); q.rect((el[0] + pull[0]) / 2 - 2, (el[1] + pull[1]) / 2 - 2, 4, 4, dark); q.ellipse(pull[0], pull[1], 2.3, 2.3, lit(skin, 1.1)) }
  const quiver = (q: Pixels, x: number, y: number, m: number) => { for (let i = 0; i < 4; i++) { const t: Pt = [x - m * (7 + i * 0.6), y - 9 + i * 2.6]; thread(q, [[x, y], t], rust); q.rect(t[0] - 1, t[1] - 1, 3, 2, black) } bar(q, [x - m * 2, y - 2], [x + m * 5, y + 6], 6, dark, 4.5); bar(q, [x - m * 1, y - 2], [x, y], 6.4, rust) }
  const collar = (q: Pixels) => { for (const [a, b, h] of [[-10, -6, 7], [-7, -3, 8], [7, 3, 8], [10, 6, 7]]) q.poly([[X(a), sh + 3], [X(a * 1.05), sh - h + (Math.abs(a) > 8 ? 1 : -1)], [X(b), sh + 3]], dark) }
  const trunk = (q: Pixels) => {
    const w = side ? 0.72 : 1
    q.poly([[cx - 10 * w, sh + 1], [cx - 6 * w, sh - 1], [cx + 6 * w, sh - 1], [cx + 10 * w, sh + 1], [cx + 8 * w, sh + 13], [cx - 8 * w, sh + 13]], hide); if (!side) { q.line(cx - 6, sh, cx + 5, sh + 11, rust, 2); q.line(cx + 5, sh, cx - 6, sh + 11, lit(rust, 0.8), 2) }
    q.poly([[cx - 8 * w, sh + 12], [cx + 8 * w, sh + 12], [cx + 9 * w, sh + 17], [cx + 5 * w, sh + 16], [cx + 3 * w + s, sh + 22], [cx, sh + 20], [cx - 3 * w + s, sh + 22], [cx - 5 * w, sh + 16], [cx - 9 * w, sh + 17]], x => ((x + 90) % 4 < 1 ? lit(wine, 0.7) : wine)); q.rect(cx - 8 * w, sh + 12, 16 * w, 2, dark)
    if (!back && !low) { const x = side ? cx + 4 : cx; q.ellipse(x, sh + 13.5, 2.8, 2.6, bone); q.rect(x - 1, sh + 15, 3, 2, bone); q.rect(x - 2, sh + 13, 1, 1, INK); q.rect(x + 1, sh + 13, 1, 1, INK); q.line(x - 3, sh + 11, x - 5, sh + 10, bone); q.line(x + 2, sh + 11, x + 4, sh + 10, bone) }
  }
  const head = (q: Pixels, ears = false) => {
    const y = sh - 6, x = side ? cx + 4 : cx
    if (ears) { if (!side) for (const m of [-1, 1]) { q.poly([[x + m * 5, y - 2], [x + m * 13, y - 5], [x + m * 10, y], [x + m * 5, y + 3]], m * e < 0 ? skin : lit(skin, 0.75)); if (!back) q.line(x + m * 7, y, x + m * 10, y - 2, lit(pate, 0.6)) } return }
    q.ellipse(x, y, 6.2, 7, ball(pate, x, y, 6.2, 7))
    if (back) { q.rect(x - 1, y - 2, 2, 5, lit(pate, 0.8)); return }
    if (side) {
      q.poly([[x - 2, y - 2], [x + 5, y - 2], [x + 8, y + 2], [x + 6, y + 3], [x + 7, y + 6], [x + 1, y + 7], [x - 2, y + 4]], skin); q.rect(x + 1, y - 2, 5, 1, dark); q.rect(x + 3, y - 1, 2, 1, hex('#ffb43c')); q.rect(x + 3, y + 4, 4, 1, INK); q.rect(x + 5, y + 2, 1, 2, WHITE)
      before(q, o => o.poly([[x - 1, y - 1], [x - 10, y - 5], [x - 8, y], [x - 3, y + 4]], skin)); q.line(x - 7, y - 2, x - 4, y, lit(skin, 0.65)); return
    }
    // A pale mask of a face, with the brow down over two sparks of eyes and the lower teeth outside.
    q.poly([[x - 5, y - 1], [x + 5, y - 1], [x + 6, y + 3], [x + 3, y + 7], [x - 3, y + 7], [x - 6, y + 3]], a => (a > x + 2 ? lit(skin, 0.85) : skin))
    q.line(x - 5, y - 3, x - 1, y - 1, dark); q.line(x + 4, y - 3, x, y - 1, dark); q.rect(x - 4, y - 1, 3, 2, INK); q.rect(x + 1, y - 1, 3, 2, INK); q.rect(x - 3, y, 2, 1, hex('#ffb43c')); q.rect(x + 1, y, 2, 1, hex('#ffb43c'))
    q.rect(x - 1, y + 1, 2, 2, lit(skin, 0.7)); q.rect(x - 3, y + 4, 6, 1, INK); q.rect(x - 3, y + 2, 1, 2, WHITE); q.rect(x + 2, y + 2, 1, 2, WHITE)
  }
  if (side) {
    before(p, q => leg(q, cx + 1, cx + 5 - s * 2, cx + 4 - s * 5, s < 0 ? 1 : 0, 0.7)); before(p, q => gripArm(q)); before(p, q => leg(q, cx - 2, cx + 3 + s * 3, cx - 2 + s * 5, s > 0 ? 1 : 0, 1))
    before(p, trunk); before(p, q => quiver(q, cx - 7, sh + 14, 1)); before(p, collar); drawBow(p, reach, pull, true); before(p, q => head(q, true)); before(p, q => head(q)); arrow(p, reach, pull); before(p, q => drawBow(q, reach, pull, false)); before(p, q => q.ellipse(reach[0], reach[1], 2.2, 2.4, skin)); before(p, pullArm); return
  }
  before(p, q => { leg(q, cx - 4, cx - 10, cx - 11, s > 0 ? 2 : 0, 1); leg(q, cx + 4, cx + 10, cx + 11, s < 0 ? 2 : 0, 0.85) })
  const arms = () => { drawBow(p, reach, pull, true); before(p, q => drawBow(q, reach, pull, false)); arrow(p, reach, pull); before(p, gripArm); before(p, pullArm) }
  if (back) { arms(); before(p, trunk); before(p, collar); before(p, q => head(q, true)); before(p, q => head(q)); before(p, q => quiver(q, cx + 8, sh + 14, -1)) }
  else { before(p, q => quiver(q, cx - 9, sh + 13, 1)); before(p, trunk); before(p, collar); drawBow(p, reach, pull, true); before(p, q => head(q, true)); before(p, q => head(q)); before(p, q => drawBow(q, reach, pull, false)); arrow(p, reach, pull); before(p, gripArm); before(p, pullArm) }
}

interface Scout { cx: number; foot: number; s: number; d: number; archer: boolean }
/** A ranger of Gondor in hiding: a green hood deep over the face, a blue coat with the white tree, leather to the elbows. One has a bow and a silver shoulder, the other a hand on his sword. */
const ranger = (p: Pixels, view: string, { cx, foot, s, d, archer }: Scout) => {
  const side = view === 'side', back = view === 'back', e = back ? -1 : 1, X = (u: number) => cx + e * u, Y = (v: number) => foot - 46 + v + d
  const green = hex('#3f8a58'), moss = hex('#24513a'), blue = hex('#2f5f96'), navy = hex('#1f3c66'), pale = hex('#cfe0ee'), leather = hex('#7a4c30'), dark = hex('#3d2a22'), skin = hex('#d9a27c'), beard = hex('#4a3024'), steel = hex('#bcc8d4'), cloth = hex('#6a6450'), wood = hex('#a87a50')
  const leg = (q: Pixels, x: number, ft: number, lift: number, t: number) => { const f = foot - lift; limb(q, [[x, Y(33)], [(x + ft) / 2 + (side ? 1 : 0), 39 + foot - 46]], 5.6, lit(cloth, t)); limb(q, [[(x + ft) / 2 + (side ? 1 : 0), 39 + foot - 46], [ft, f - 3]], 5.4, lit(leather, t), 4.6); q.rect(ft - (side ? 2 : 3), f - 2, side ? 7 : 6, 2, lit(dark, t * 1.2)); q.rect(ft - 3, foot - 8 - lift, 6, 1, lit(leather, t * 1.3)) }
  const cloak = (q: Pixels) => {
    const fold: Fill = (x, y) => ((x - cx + 60 + Math.floor((y - foot) / 9)) % 6 < 1 ? lit(moss, 0.7) : e * (x - cx) < -6 ? lit(moss, 1.2) : moss)
    if (side) q.poly([[cx - 1, Y(16)], [cx - 7, Y(19)], [cx - 9, Y(30)], [cx - 13 - s, 42 + foot - 46], [cx - 8 - s, 43 + foot - 46], [cx - 4, 41 + foot - 46], [cx + 1, Y(30)]], fold)
    else q.poly([[cx - 8, Y(17)], [cx + 8, Y(17)], [X(11), Y(28)], [X(12 + s), 41 + foot - 46], [X(6), 43 + foot - 46], [X(0), 41 + foot - 46], [X(-7), 43 + foot - 46], [X(archer ? -12 : -18) + s, (archer ? 41 : 37) + foot - 46], [X(-11), Y(28)]], fold)
  }
  const coat = (q: Pixels) => {
    const w = side ? 5 : 7.5, c: Fill = x => (x < cx - w * 0.45 ? lit(blue, 1.15) : x > cx + w * 0.45 ? navy : blue)
    q.poly([[cx - w, Y(18)], [cx + w, Y(18)], [cx + w * 0.85, Y(29)], [cx - w * 0.85, Y(29)]], c); q.poly([[cx - w * 0.85, Y(28)], [cx + w * 0.85, Y(28)], [cx + w * 1.2 + s * 0.5, Y(37)], [cx + 1, Y(36)], [cx, Y(32)], [cx - 1, Y(37)], [cx - w * 1.2 + s * 0.5, Y(37)]], c)
    if (archer) { q.rect(cx - w * 0.9, Y(27), w * 1.8, 3, leather); if (!back) q.rect(side ? cx + 3 : cx - 1, Y(27), 3, 3, steel) } else q.rect(cx - w * 0.9, Y(28), w * 1.8, 2, dark)
    for (const u of [-5, 4]) for (const v of [32, 34]) q.rect(cx + (side ? u * 0.5 : u), Y(v), 2, 1, pale)
    if (!back && !side) { q.rect(cx - 1, Y(20), 1, 7, pale); for (const v of [20, 22, 24]) { q.line(cx - 2, Y(v) + 1, cx - 4, Y(v), pale); q.line(cx, Y(v) + 1, cx + 2, Y(v), pale) } }
  }
  /** A full sleeve slashed with white, then a laced bracer. */
  const arm = (q: Pixels, at: Pt[], t: number) => { const [a, b, c] = at; limb(q, [a, b], 6.4, lit(blue, t), 5); for (const k of [0.3, 0.75]) { const x = a[0] + (b[0] - a[0]) * k, y = a[1] + (b[1] - a[1]) * k; q.line(x - 1, y - 1, x, y + 1, pale) } limb(q, [b, c], 4.6, lit(leather, t * 1.1), 4); for (const k of [0.35, 0.65]) q.rect(b[0] + (c[0] - b[0]) * k, b[1] + (c[1] - b[1]) * k - 1, 1, 2, pale); q.ellipse(c[0], c[1], 2.3, 2.2, lit(skin, t)) }
  const hood = (q: Pixels) => {
    const x = side ? cx + 1 : cx, c: Fill = (a, b) => (e * (a - x) < -3 && b < Y(12) ? lit(green, 1.22) : e * (a - x) > 4 ? lit(green, 0.78) : green)
    if (side) q.poly([[x - 7, Y(21)], [x - 7, Y(10)], [x - 4, Y(4)], [x + 1, Y(2)], [x + 6, Y(5)], [x + 7, Y(9)], [x + 4, Y(17)], [x + 6, Y(20)], [x + 1, Y(23)]], c)
    else q.poly([[x - 9, Y(20)], [x - 7, Y(15)], [x - 8, Y(9)], [x - 5, Y(4)], [x, Y(1)], [x + 5, Y(4)], [x + 8, Y(9)], [x + 7, Y(15)], [x + 9, Y(20)], [x + 4, Y(22)], [x, Y(back ? 25 : 20)], [x - 4, Y(22)]], c)
    if (back) { q.line(x, Y(3), x, Y(22), lit(green, 0.75)); return }
    if (side) { q.poly([[x + 1, Y(7)], [x + 6, Y(7)], [x + 8, Y(12)], [x + 6, Y(17)], [x + 1, Y(16)]], skin); q.rect(x + 1, Y(6), 5, 1, moss); q.rect(x + 1, Y(7), 2, 6, beard); if (archer) q.poly([[x + 1, Y(13)], [x + 7, Y(13)], [x + 6, Y(18)], [x + 2, Y(17)]], beard); else q.rect(x + 5, Y(14), 2, 1, beard); q.rect(x + 4, Y(10), 1, 2, INK); q.rect(x + 3, Y(9), 3, 1, beard); return }
    q.ellipse(x, Y(12), 5.4, 6.4, moss); q.ellipse(x, Y(12.5), 4.6, 5.4, a => (a < x - 2 ? lit(skin, 0.8) : skin)); q.rect(x - 4, Y(7), 8, 1, moss); q.rect(x - 3, Y(8), 2, 1, beard); q.rect(x + 2, Y(8), 2, 1, beard); q.rect(x - 5, Y(9), 1, 5, beard); q.rect(x + 4, Y(9), 1, 5, beard)
    q.rect(x - 4, Y(10), 3, 1, beard); q.rect(x + 1, Y(10), 3, 1, beard); q.rect(x - 3, Y(11), 2, 1, WHITE); q.rect(x + 1, Y(11), 2, 1, WHITE); q.rect(x - 2, Y(11), 1, 2, INK); q.rect(x + 1, Y(11), 1, 2, INK); q.rect(x - 1, Y(13), 2, 1, lit(skin, 0.8))
    if (archer) { q.poly([[x - 4, Y(13)], [x - 2, Y(14)], [x + 2, Y(14)], [x + 4, Y(13)], [x + 3, Y(18)], [x, Y(19)], [x - 3, Y(18)]], beard); q.rect(x - 1, Y(16), 2, 1, skin) } else { q.line(x - 2, Y(15), x + 1, Y(15), INK); q.rect(x + 2, Y(14), 1, 1, INK); q.rect(x - 2, Y(17), 4, 1, lit(beard, 1.5)); q.rect(x - 4, Y(15), 1, 2, lit(beard, 1.5)); q.rect(x + 3, Y(15), 1, 2, lit(beard, 1.5)) }
  }
  const silver = (q: Pixels) => { const x = side ? cx - 2 : X(9), y = Y(21); q.ellipse(x, y, 5.6, 4.6, ball(steel, x, y, 5.6, 4.6)); q.line(x - 4, y, x + 3, y - 1, lit(steel, 0.6)); q.line(x - 3, y + 2, x + 3, y + 1, lit(steel, 0.6)) }
  const quiver = (q: Pixels) => { const x = side ? cx - 5 : X(back ? -6 : -8), m = side ? -1 : -e; for (const k of [0, 2, 4]) { q.rect(x + m * k - 1, Y(7 + k * 0.6), 2, 5, WHITE); q.rect(x + m * k - 1, Y(9 + k * 0.6), 2, 1, steel) } bar(q, [x + m * 2, Y(13)], [x - m * (back ? 8 : 2), Y(back ? 29 : 24)], 6, leather, 5); bar(q, [x + m * 2, Y(13)], [x + m * 1.2, Y(15)], 6.4, dark) }
  const sword = (q: Pixels) => { const x = side ? cx - 1 : X(-7), y = Y(28); bar(q, [x, y], [side ? cx - 9 : X(-10), y + 11], 3, dark, 2); bar(q, [x, y], [side ? cx + 4 : X(-4), y - 5], 1.6, steel); q.rect((side ? cx + 4 : X(-4)) - 1, y - 7, 3, 2, steel); q.line(x - 2, y - 2, x + 3, y, steel) }
  const long = (q: Pixels, g: Pt, h: Pt) => {
    const t = bend(side ? [[g[0] - 3, g[1] - 16], [g[0] + 1, g[1] - 9], g, [g[0] - 3, g[1] + 7], [g[0] - 10, g[1] + 9]] : [[X(-15), Y(36)], [X(-8), Y(37)], [g[0], g[1] + 1], [X(16), Y(30)], [X(22), Y(25)]])
    thread(q, [t[0], h, t[t.length - 1]], hex('#e8e4d4')); limb(q, t, 2.2, wood, 2); const u: Pt = [g[0] + (g[0] - h[0]) * 0.55, g[1] + (g[1] - h[1]) * 0.55 + (side ? 1 : 1)]; thread(q, [h, u], dark); q.rect(u[0] - 1, u[1] - 1, 3, 2, steel); q.rect(h[0] - 1, h[1] - 2, 4, 2, WHITE)
  }
  if (side) {
    const g: Pt = [cx + 16, Y(29) + s * 0.5], h: Pt = [cx + 5, Y(26)]
    if (archer) before(p, quiver); before(p, q => leg(q, cx + 1, cx + 1 - s * 5, s < 0 ? 1 : 0, 0.7)); if (archer) before(p, q => arm(q, [[cx + 2, Y(21)], [cx + 7, Y(26)], g], 0.8)); before(p, q => leg(q, cx - 1, cx - 1 + s * 5, s > 0 ? 1 : 0, 1)); before(p, coat); before(p, cloak)
    if (archer) { before(p, q => long(q, g, h)); before(p, q => q.ellipse(g[0], g[1], 2.2, 2.2, skin)); before(p, q => arm(q, [[cx - 1, Y(21)], [cx - 2, Y(29)], h], 1)); before(p, silver) } else { before(p, sword); before(p, q => arm(q, [[cx - 1, Y(21)], [cx - 3, Y(28)], [cx + 4, Y(25)]], 1)) }
    before(p, hood); return
  }
  const g: Pt = [X(8), Y(34) + s * 0.5], h: Pt = [X(-3), Y(30)]
  const limbs = () => {
    if (archer) { before(p, q => long(q, g, h)); before(p, q => arm(q, [[X(8), Y(21)], [X(11), Y(27)], g], 0.95)); before(p, q => arm(q, [[X(-8), Y(21)], [X(-10), Y(28)], h], 1.05)) }
    else { before(p, sword); before(p, q => arm(q, [[X(8), Y(21)], [X(10), Y(26)], [X(-3), Y(25)]], 0.95)); before(p, q => arm(q, [[X(-8), Y(21)], [X(-11), Y(26)], [X(-6), Y(27)]], 1.05)) }
  }
  const walk = (q: Pixels) => { leg(q, cx - 4, cx - 5, s > 0 ? 2 : 0, 1); leg(q, cx + 4, cx + 5, s < 0 ? 2 : 0, 0.85) }
  if (back) { before(p, walk); limbs(); before(p, cloak); if (archer) { before(p, silver) } before(p, hood); if (archer) before(p, quiver) }
  else { cloak(p); if (archer) before(p, quiver); before(p, walk); before(p, coat); limbs(); if (archer) before(p, silver); before(p, hood) }
}

export const MIDDLEEARTH = {
  /** Two orcs in one crouch: the first with a bare blue pate and a pale scowl, his horn bow bent flat out to one side and the arrow at his chin; the green one behind him aims low the other way. Spiked collars, leather, a skull at the belt. */
  orcishBowmasters: { w: 86, h: 50, body: 34, paint(p, view, step) {
    const s = legs(step), d = sink(step), blue = { pate: hex('#6f9ab0'), skin: hex('#c9d2c0') }, green = { pate: hex('#7f8f4e'), skin: hex('#b9bf86') }
    const first = () => orc(p, view, { cx: view === 'side' ? 50 : view === 'back' ? 52 : 34, foot: 48, s, d, low: false, ...blue }), second = () => orc(p, view, { cx: view === 'side' ? 24 : view === 'back' ? 27 : 60, foot: view === 'back' ? 48 : 46, s: -s, d, low: true, ...green })
    if (view === 'back') { first(); second() } else { second(); first() }
  } },

  /** A little person with a present: red hair that flicks up at every end, pointed ears, two long braids, freckles and all her teeth in a smile, a green coat with gold clasps under a plum cape, and a great bow of cream paper held up to look at. */
  delightedHalfling: { w: 54, h: 50, body: 38, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', e = back ? -1 : 1, cx = side ? 23 : back ? 29 : 25, foot = 48, s = legs(step), d = sink(step), X = (u: number) => cx + e * u, Y = (v: number) => v + d
    const red = hex('#a03a2a'), glow = hex('#c8583a'), deep = hex('#6e2230'), skin = hex('#f6c29c'), green = hex('#7d8a44'), olive = hex('#5a6634'), plum = hex('#7c2f4a'), gold = hex('#f0c050'), cream = hex('#fff0c0'), fold = hex('#e0bf7c'), blush = hex('#f0917c')
    const foot1 = (q: Pixels, x: number, lift: number, t: number) => { const f = foot - lift; q.rect(x - 2, 41, 4, f - 42, lit(skin, t * 0.9)); q.rect(x - (side ? 2 : 3), f - 3, side ? 8 : 6, 3, lit(skin, t)); q.rect(x - (side ? 1 : 2), f - 4, 4, 2, lit(red, t)) }
    const braid = (q: Pixels, x: number, y: number, n: number, m: number) => { for (let i = 0; i < n; i++) { const u = x + (i % 2 ? 0.6 : -0.6) + m * (i / n) * 2; q.ellipse(u, y + i * 3, 2.7, 2.2, i % 2 ? red : glow); q.line(u - 2, y + i * 3 + 1, u + 1, y + i * 3 - 1, deep) } const u = x + m * 2, v = y + n * 3 - 1; q.rect(u - 1, v, 3, 1, gold); q.poly([[u - 1, v + 1], [u + 2, v + 1], [u + 3, v + 5], [u, v + 4], [u - 2, v + 5]], glow) }
    const dress = (q: Pixels) => {
      const w = side ? 6 : 8; q.poly([[cx - w + 2, Y(25)], [cx + w - 2, Y(25)], [cx + w + 1, 42], [cx - w - 1, 42]], x => (x < cx - 4 ? lit(green, 1.2) : x > cx + 3 ? olive : green)); q.rect(cx - w - 1, 41, w * 2 + 2, 1, olive)
      if (!back) for (const v of [28, 32, 36]) { const x = side ? cx + 4 : cx; q.rect(x - 2, Y(v), 5, 1, gold); q.rect(x, Y(v), 1, 2, lit(gold, 0.7)) }
    }
    const cape = (q: Pixels) => {
      if (side) { q.poly([[cx - 1, Y(23)], [cx - 6, Y(25)], [cx - 9 - s, 41], [cx - 2, 42], [cx + 2, Y(30)], [cx + 3, Y(24)]], x => (x < cx - 6 ? lit(plum, 1.2) : plum)); q.line(cx + 2, Y(25), cx - 2, 41, gold); return }
      if (back) { q.poly([[cx - 7, Y(23)], [cx + 7, Y(23)], [cx + 11 + s, 41], [cx + 3, 42], [cx - 3, 41], [cx - 11 + s, 42]], (x, y) => ((x + y / 6) % 7 < 1 ? deep : x < cx - 5 ? lit(plum, 1.2) : plum)); for (let i = -9; i < 10; i += 3) q.rect(cx + i, 39, 2, 1, gold); return }
      for (const m of [-1, 1]) { q.poly([[cx + m * 2, Y(23)], [cx + m * 8, Y(24)], [cx + m * 11, 40 - m * s], [cx + m * 6, 42], [cx + m * 6, Y(29)]], m < 0 ? lit(plum, 1.15) : lit(plum, 0.85)); q.line(cx + m * 3, Y(24), cx + m * 6, Y(29), gold) }
    }
    // The paper bow: two wings up, two curled tails, and it flutters.
    const paper = (q: Pixels, x: number, y: number) => {
      const f = [0, 1, 0, -1][step % 4], u = side ? -1 : -e
      for (const m of [-1, 1]) {
        const k = m === u ? 0.72 : 1.05, at = (a: number, b: number): Pt => [x + m * a * k, y + b * k]; q.poly([[x, y], at(1, -7), at(4, -9 - f * m), at(5, -13 - f * m), at(8, -11), at(11, -11 + f), at(10, -6), at(11, -2), at(5, 1)], cream); thread(q, [at(1, -1), at(4, -4), at(7, -9)], fold); thread(q, [at(3, 0), at(6, -2), at(9, -3)], fold)
        limb(q, bend([[x, y], [x + m * 3, y + 5], [x + m * (4 + f), y + 10], [x + m * (8 + f), y + 11], [x + m * 9, y + 8]], 3), 3, m < 0 ? cream : lit(cream, 0.9), 2)
      }
      q.ellipse(x + 0.5, y, 2.4, 2.4, fold); q.rect(x - 1, y - 1, 2, 1, WHITE)
    }
    const arm = (q: Pixels, at: Pt[], t: number) => { limb(q, at, 5, lit(green, t), 4.4); const a = at[at.length - 1]; q.ellipse(a[0], a[1], 2.5, 2.4, lit(skin, t)); q.rect(a[0] - 2, a[1] + 2, 4, 1, gold) }
    const hy = Y(14), locks: Fill = (x, y) => { const t = (x - cx) * 0.06 + (y - hy) * 0.09; return t < -0.95 ? hex('#e88a58') : t < -0.35 ? glow : t > 0.5 ? deep : red }
    const flick = (q: Pixels, x: number, y: number, m: number, c: RGB) => q.poly([[x, y], [x + m * 4, y + 1], [x + m * 8, y - 3], [x + m * 6, y + 4], [x, y + 6]], c)
    const wisps = (q: Pixels, x: number) => { thread(q, [[x - 2, hy - 9], [x - 4, hy - 11 + s * 0.5]], red); thread(q, [[x + 1, hy - 9], [x + 2, hy - 11], [x + 5, hy - 12 - s * 0.5]], glow) }
    const ear = (q: Pixels, x: number, m: number, t: number) => { q.poly([[x, hy + 4], [x + m * 6, hy - 3], [x + m * 2, hy - 1], [x, hy - 2]], lit(skin, t)); q.line(x + m, hy + 1, x + m * 3, hy - 1, blush) }
    if (side) {
      before(p, q => foot1(q, cx + 1 - s * 4, s < 0 ? 1 : 0, 0.8)); const at: Pt = [cx + 18, Y(21) - s * 0.7]
      before(p, q => arm(q, [[cx + 2, Y(27)], [cx + 9, Y(29)], [at[0] + 2, at[1] + 3]], 0.8)); before(p, q => foot1(q, cx - 1 + s * 4, s > 0 ? 1 : 0, 1)); before(p, dress); before(p, cape)
      before(p, q => { wisps(q, cx); q.ellipse(cx, hy, 9, 9, locks); q.poly([[cx - 1, hy - 4], [cx + 7, hy - 4], [cx + 8, hy], [cx + 10, hy + 2], [cx + 8, hy + 3], [cx + 7, hy + 7], [cx + 2, hy + 9], [cx - 2, hy + 6]], skin) })
      p.poly([[cx - 2, hy - 6], [cx + 6, hy - 8], [cx + 10, hy - 4], [cx + 13, hy - 5], [cx + 10, hy - 1], [cx + 5, hy - 3], [cx + 1, hy - 1]], glow); p.rect(cx + 5, hy - 1, 2, 3, INK); p.rect(cx + 5, hy - 1, 1, 1, WHITE); p.rect(cx + 3, hy + 3, 2, 1, blush); p.rect(cx + 5, hy + 4, 4, 1, WHITE); p.rect(cx + 5, hy + 5, 3, 1, deep); p.rect(cx + 4, hy + 3, 1, 1, deep)
      before(p, q => ear(q, cx - 1, -1, 1)); before(p, q => braid(q, cx - 3 - s, hy + 8, 5, -s)); before(p, q => flick(q, cx - 5, hy + 2, -1, red)); before(p, q => paper(q, at[0], at[1])); before(p, q => arm(q, [[cx - 1, Y(27)], [cx + 7, Y(31)], [at[0] - 2, at[1] + 3]], 1)); return
    }
    before(p, q => { foot1(q, cx - 4, s > 0 ? 2 : 0, 1); foot1(q, cx + 4, s < 0 ? 2 : 0, 0.9) })
    const at: Pt = [X(15), Y(23) - s * 0.7], hands = () => { before(p, q => paper(q, at[0], at[1])); before(p, q => arm(q, [[X(7), Y(28)], [X(14), Y(32)], [at[0] + e * 3, at[1] + 4]], 0.9)); before(p, q => arm(q, [[X(-7), Y(28)], [X(-4), Y(34)], [at[0] - e * 3, at[1] + 4]], 1.05)) }
    if (back) hands()
    before(p, dress); before(p, cape)
    if (back) {
      before(p, q => { ear(q, cx - 8, -1, 1); ear(q, cx + 8, 1, 0.85) }); before(p, q => { wisps(q, cx); q.ellipse(cx, hy, 9.5, 9.5, locks); flick(q, cx - 6, hy + 4, -1, red); flick(q, cx + 6, hy + 4, 1, lit(red, 0.8)); q.line(cx, hy - 8, cx, hy + 7, deep) })
      for (const m of [-1, 1]) before(p, q => braid(q, cx + m * 5, hy + 9, 5, s)); return
    }
    before(p, q => { ear(q, cx - 8, -1, 1); ear(q, cx + 8, 1, 0.85) })
    before(p, q => { wisps(q, cx); q.ellipse(cx, hy, 9.5, 9.5, locks); q.ellipse(cx, hy + 2, 7.2, 7.4, x => (x > cx + 4 ? lit(skin, 0.88) : skin)); q.poly([[cx + 1, hy - 7], [cx - 7, hy - 4], [cx - 8, hy + 2], [cx - 5, hy], [cx - 2, hy - 3]], glow); q.poly([[cx, hy - 7], [cx + 2, hy - 3], [cx + 6, hy - 1], [cx + 8, hy + 2], [cx + 8, hy - 4]], red) })
    before(p, q => { flick(q, cx - 7, hy + 2, -1, glow); flick(q, cx + 7, hy + 2, 1, lit(red, 0.85)) })
    for (const u of [-4, 2]) { p.rect(cx + u, hy, 2, 4, INK); p.rect(cx + u, hy, 1, 1, WHITE); p.set(cx + u + 1, hy + 2, hex('#6a8a3c')) }
    p.rect(cx - 6, hy + 4, 2, 1, blush); p.rect(cx + 4, hy + 4, 2, 1, blush); p.set(cx - 2, hy + 4, blush); p.set(cx + 1, hy + 4, blush); p.rect(cx - 3, hy + 5, 6, 1, WHITE); p.rect(cx - 3, hy + 6, 6, 1, deep); p.rect(cx - 2, hy + 7, 4, 1, blush); p.set(cx - 4, hy + 4, deep); p.set(cx + 3, hy + 4, deep)
    for (const m of [-1, 1]) before(p, q => braid(q, cx + m * 7, hy + 9, m < 0 ? 5 : 4, s)); hands()
  } },

  /** The war beast of the south: a hill of brown hide with a trunk flung out before it, tusks upon tusks, the lowest like banded pillars, horns of ivory on its brow, and up on its back red cloth, red banners and two small riders who do not feel the ground. */
  oliphaunt: { w: 126, h: 100, body: 39, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = 63, foot = 98, s = legs(step), d = sink(step), Y = (v: number) => v + d
    const hide = hex('#8a7058'), dim = hex('#5c4a3e'), fur = hex('#a88a62'), ivory = hex('#f0e6cc'), band = hex('#7a5844'), red = hex('#c03a30'), wine = hex('#7e2228'), wood = hex('#6a4630'), gold = hex('#d8a040')
    const skin = (x0: number, y0: number, rx: number, ry: number, t = 1): Fill => { const b = ball(lit(hide, t), x0, y0, rx, ry) as (x: number, y: number) => RGB; return (x, y) => ((x * 5 + y * 11 + 900) % 37 < 2 ? lit(dim, t) : b(x, y)) }
    const leg = (q: Pixels, x: number, ft: number, lift: number, t: number, w = 15) => { const f = foot - lift; q.poly([[x - w / 2, Y(54)], [x + w / 2, Y(54)], [ft + w * 0.43, f - 7], [ft + w * 0.54, f], [ft - w * 0.54, f], [ft - w * 0.43, f - 7]], (a, b) => ((b + 3) % 9 < 1 && a % 4 ? lit(dim, t) : a < x - w * 0.2 ? lit(hide, t * 1.12) : a > x + w * 0.2 ? lit(hide, t * 0.78) : lit(hide, t))); for (const k of [-0.36, -0.05, 0.26]) q.rect(ft + k * w, f - 2, 3, 2, lit(ivory, t * 0.9)) }
    const tusk = (q: Pixels, at: Pt[], w: number, rings: boolean, t = 1) => { const path = bend(at, 5); limb(q, path, w, lit(ivory, t), 1.6); path.forEach((a, i) => { if (i % 2) q.rect(a[0] + w * 0.1, a[1] + w * 0.1, w * 0.25, 1, lit(ivory, t * 0.8)); if (rings && i > 1 && i < path.length - 2 && i % 3 < 2) { const n = path[i + 1], g = Math.hypot(n[0] - a[0], n[1] - a[1]) || 1, v = Math.max(0.5, (w + ((1.6 - w) * i) / (path.length - 1)) * 0.5 - 1); q.line(a[0] + ((n[1] - a[1]) / g) * v, a[1] - ((n[0] - a[0]) / g) * v, a[0] - ((n[1] - a[1]) / g) * v, a[1] + ((n[0] - a[0]) / g) * v, lit(band, t)) } }) }
    const trunk = (q: Pixels, at: Pt[], w: number, end: number) => { const path = bend(at, 5); limb(q, path, w, hide, end); path.forEach((a, i) => { const v = (w + (end - w) * (i / path.length)) / 2; q.ellipse(a[0] - v * 0.15, a[1] - v * 0.35, v * 0.55, v * 0.45, lit(hide, 1.16)); if (i % 2 && i < path.length - 1) { const n = path[i + 1], g = Math.hypot(n[0] - a[0], n[1] - a[1]) || 1; q.line(a[0], a[1], a[0] - ((n[1] - a[1]) / g) * v, a[1] + ((n[0] - a[0]) / g) * v, dim) } }); const t = path[path.length - 1]; q.ellipse(t[0], t[1], end / 2, end / 2, lit(hide, 1.1)); q.rect(t[0] - 1, t[1] - 1, 2, 2, dim) }
    const flag = (q: Pixels, x: number, y: number, m: number, long: number) => { q.rect(x, y, 1, 24, wood); const w = (k: number) => Math.sin(k * 1.7 + step * 1.57) * 1.4; q.poly([[x, y], [x + m * long * 0.5, y + w(1)], [x + m * long, y + 1 + w(2)], [x + m * long * 0.8, y + 3 + w(2)], [x + m * long, y + 6 + w(2)], [x + m * long * 0.5, y + 5 + w(1)], [x, y + 6]], (a, b) => ((a + b) % 7 < 1 ? wine : red)) }
    const rider = (q: Pixels, x: number, y: number, m: number) => { q.poly([[x - 4, y + 12], [x - 3, y + 5], [x + 3, y + 5], [x + 4, y + 12]], a => (a > x ? wine : red)); q.ellipse(x, y + 3, 3.4, 3.8, wine); if (!back) { q.rect(x - (m ? 0 : 2), y + 2, m ? 3 : 4, 3, hex('#c98e64')); q.rect(x + (m ? 1 : -1), y + 3, 1, 1, INK); if (!m) q.rect(x + 1, y + 3, 1, 1, INK) } }
    const tower = (q: Pixels, x0: number, x1: number, y: number) => { q.rect(x0, y, x1 - x0, 8, (a, b) => (b === y || (a - x0) % 6 < 1 ? lit(wood, 0.7) : wood)); q.rect(x0 - 1, y - 2, x1 - x0 + 2, 2, lit(wood, 1.3)); for (let x = x0 + 2; x < x1 - 2; x += 8) q.poly([[x, y + 1], [x + 5, y + 1], [x + 2.5, y + 6]], red) }
    const cloth = (q: Pixels, pts: Pt[]) => q.poly(pts, (x, y) => ((x * 2 + Math.floor(y / 5)) % 13 < 2 ? wine : red))
    if (side) {
      const sway = s * 2
      before(p, q => leg(q, 30, 31 - s * 4, s < 0 ? 2 : 0, 0.66)); before(p, q => leg(q, 72, 71 + s * 4, s > 0 ? 2 : 0, 0.66))
      before(p, q => tusk(q, [[90, Y(62)], [99, Y(76)], [104, Y(87)], [110, Y(93)]], 7, true, 0.78))
      before(p, q => thread(q, bend([[14, Y(48)], [7, Y(58)], [6 + s * 2, Y(70)]]), dim, 3))
      before(p, q => leg(q, 20, 20 + s * 4, s > 0 ? 2 : 0, 1)); before(p, q => leg(q, 62, 63 - s * 4, s < 0 ? 2 : 0, 1))
      before(p, q => { flag(q, 24, 4, -1, 18); flag(q, 52, 3, -1, 20) }); before(p, q => { rider(q, 33, Y(11), 1); rider(q, 46, Y(10), 1) })
      before(p, q => { q.ellipse(44, Y(52), 33, 23, skin(44, Y(52), 33, 23)); for (let x = 16; x < 74; x += 4) q.line(x, Y(70 - Math.abs(x - 44) * 0.25), x - 1, Y(74 - Math.abs(x - 44) * 0.25), dim, 2) })
      before(p, q => { cloth(q, [[24, Y(31)], [60, Y(30)], [64, Y(50)], [58, Y(56)], [53, Y(50)], [47, Y(62)], [41, Y(52)], [34, Y(60)], [29, Y(50)], [22, Y(54)]]); q.line(24, Y(36), 61, Y(35), gold, 1) }); before(p, q => tower(q, 24, 58, Y(23)))
      before(p, q => tusk(q, [[96, Y(52)], [108, Y(50)], [114, Y(40)], [113, Y(29)]], 5, false, 0.78))
      before(p, q => trunk(q, [[92, Y(42)], [102, Y(58)], [109, Y(72) + sway * 0.5], [118, Y(70) + sway], [119, Y(58) + sway]], 16, 6))
      before(p, q => { tusk(q, [[78, Y(28)], [80, Y(17)], [74, Y(8)]], 6, false, 0.9); tusk(q, [[86, Y(28)], [92, Y(17)], [89, Y(7)]], 6, false); tusk(q, [[93, Y(32)], [102, Y(24)], [101, Y(13)]], 6, false) })
      before(p, q => { q.ellipse(83, Y(42), 16, 18, skin(83, Y(42), 16, 18)); q.ellipse(88, Y(54), 9, 9, hide); for (let i = 0; i < 7; i++) q.line(78 + i * 3, Y(26 + Math.abs(i - 3)), 77 + i * 3, Y(31 + Math.abs(i - 3)), fur, 2) })
      before(p, q => cloth(q, [[74, Y(26)], [84, Y(24)], [89, Y(30)], [84, Y(36)], [80, Y(33)], [76, Y(40)]]))
      p.rect(89, Y(38), 5, 3, INK); p.rect(91, Y(39), 2, 2, hex('#f2b23c')); p.line(87, Y(36), 94, Y(37), dim, 2)
      before(p, q => tusk(q, [[88, Y(61)], [93, Y(76)], [97, Y(88)], [104, Y(95)]], 9, true)); before(p, q => tusk(q, [[92, Y(57)], [104, Y(58)], [112, Y(49)], [113, Y(36)]], 6.5, false))
      before(p, q => { const f = s * 2; cloth(q, [[62, Y(60)], [68, Y(58)], [67 - f, Y(74)], [64, Y(70)], [61 - f, Y(73)]]); cloth(q, [[70, Y(60)], [76, Y(57)], [75 - f, Y(70)], [72, Y(67)]]) })
      before(p, q => { const f = s * 2; q.poly([[77, Y(32)], [68, Y(31)], [59 - f, Y(38)], [56 - f, Y(50)], [60 - f, Y(54)], [60 - f, Y(61)], [66, Y(60)], [71, Y(63)], [77, Y(54)], [80, Y(42)]], (x, y) => (x + y * 0.3 < 76 - f ? lit(hide, 1.12) : x > 75 ? dim : hide)); q.line(65 - f, Y(42), 66, Y(56), dim) }); return
    }
    for (const m of [-1, 1]) before(p, q => flag(q, cx + m * 15, 4, m, 18))
    before(p, q => { leg(q, cx - 13, cx - 14, 0, 0.55, 13); leg(q, cx + 13, cx + 14, 0, 0.5, 13) })
    const big = (q: Pixels) => { leg(q, cx - 20, cx - 21, s > 0 ? 3 : 0, 1, 17); leg(q, cx + 20, cx + 21, s < 0 ? 3 : 0, 0.88, 17) }
    const ears = (q: Pixels) => { for (const m of [-1, 1]) { const f = s * 1.5; q.poly([[cx + m * 13, Y(30)], [cx + m * 27, Y(27)], [cx + m * (37 + f), Y(34)], [cx + m * (39 + f), Y(46)], [cx + m * (35 + f), Y(49)], [cx + m * (35 + f), Y(57)], [cx + m * 29, Y(56)], [cx + m * 25, Y(61)], [cx + m * 15, Y(54)]], (x, y) => (Math.abs(x - cx) < 20 ? dim : y < Y(33) ? lit(hide, 1.2) : lit(hide, m < 0 ? 1 : 0.84))); if (!back) q.line(cx + m * 30, Y(36), cx + m * 27, Y(53), dim) } }
    if (back) {
      before(p, q => { for (const m of [-1, 1]) tusk(q, [[cx + m * 24, Y(58)], [cx + m * 38, Y(60)], [cx + m * 45, Y(50)], [cx + m * 45, Y(37)]], 5.5, false, 0.9) }); before(p, ears); before(p, q => { rider(q, cx - 7, Y(10), 0); rider(q, cx + 7, Y(11), 0) })
      before(p, big); before(p, q => { q.ellipse(cx, Y(53), 31, 26, skin(cx, Y(53), 31, 26)); q.line(cx, Y(62), cx, Y(78), dim, 2) }); before(p, q => { cloth(q, [[cx - 21, Y(30)], [cx + 21, Y(30)], [cx + 27, Y(50)], [cx + 21, Y(56)], [cx + 15, Y(50)], [cx + 8, Y(58)], [cx, Y(50)], [cx - 8, Y(58)], [cx - 15, Y(50)], [cx - 21, Y(56)], [cx - 27, Y(50)]]); q.rect(cx - 23, Y(36), 46, 1, gold) }); before(p, q => tower(q, cx - 18, cx + 18, Y(22)))
      before(p, q => { const t = bend([[cx, Y(56)], [cx + s, Y(68)], [cx + s * 4, Y(79)]]); limb(q, t, 4, hide, 3); q.ellipse(cx + s * 4, Y(81), 3, 4, dim) }); return
    }
    before(p, q => { rider(q, cx - 5, Y(7), 0); rider(q, cx + 5, Y(5), 0) }); before(p, q => tower(q, cx - 18, cx + 18, Y(18)))
    before(p, q => { q.ellipse(cx, Y(50), 30, 25, skin(cx, Y(50), 30, 25, 0.8)); q.rect(cx - 24, Y(56), 48, 14, lit(hide, 0.55)) }); before(p, big)
    for (const m of [-1, 1]) before(p, q => { const f = s * 1.5; cloth(q, [[cx + m * 24, Y(56)], [cx + m * 31, Y(54)], [cx + m * 32 + f, Y(70)], [cx + m * 29, Y(66)], [cx + m * 26 + f, Y(72)]]) })
    before(p, ears)
    before(p, q => { for (const m of [-1, 1]) { const t = m < 0 ? 1 : 0.9; tusk(q, [[cx + m * 15, Y(32)], [cx + m * 27, Y(25)], [cx + m * 29, Y(13)]], 6.5, false, t); tusk(q, [[cx + m * 9, Y(28)], [cx + m * 16, Y(19)], [cx + m * 16, Y(9)]], 6, false, t) } })
    before(p, q => { q.ellipse(cx, Y(41), 19, 17, skin(cx, Y(41), 19, 17)); q.ellipse(cx, Y(54), 13, 11, skin(cx, Y(50), 15, 14)); for (let i = -4; i < 5; i++) q.line(cx + i * 4, Y(27 + Math.abs(i)), cx + i * 4 + (i < 0 ? -1 : 1), Y(32 + Math.abs(i)), fur, 2) })
    before(p, q => { cloth(q, [[cx - 10, Y(25)], [cx + 10, Y(25)], [cx + 7, Y(34)], [cx + 3, Y(33)], [cx, Y(42)], [cx - 3, Y(33)], [cx - 7, Y(34)]]); q.rect(cx - 1, Y(30), 2, 4, gold) })
    for (const m of [-1, 1]) { const x = cx + m * 12 - 2; p.rect(x - 1, Y(41), 6, 4, INK); p.rect(x + 1, Y(42), 2, 2, hex('#f2b23c')); p.line(x - 1 + (m > 0 ? 0 : 0), Y(m > 0 ? 41 : 39), x + 5, Y(m > 0 ? 39 : 41), dim, 1); p.line(x - 1, Y(m > 0 ? 40 : 38), x + 5, Y(m > 0 ? 38 : 40), lit(hide, 1.2), 1) }
    for (const m of [1, -1]) before(p, q => tusk(q, [[cx + m * 9, Y(61)], [cx + m * 13, Y(76)], [cx + m * 12, Y(88)], [cx + m * 7, Y(95)]], 9, true, m < 0 ? 1 : 0.92))
    before(p, q => trunk(q, [[cx, Y(48)], [cx - 1, Y(64)], [cx - 12, Y(75)], [cx - 29, Y(76) + s], [cx - 42, Y(68) + s * 2], [cx - 45, Y(55) + s * 2]], 15, 6))
    for (const m of [1, -1]) before(p, q => tusk(q, [[cx + m * 10, Y(56)], [cx + m * 24, Y(61)], [cx + m * 35, Y(53)], [cx + m * 36, Y(37)]], 7, false, m < 0 ? 1 : 0.92))
  } },

  /** The great eagle of the painting: one wing thrown up with its flight feathers alight in rust and orange, every quill apart, white under the tail, a pale hooked beak open to cry; and two more of them small in the distance, wheeling. */
  eaglesOfTheNorth: { w: 108, h: 82, body: 36, flies: true, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', b = [0, 1, 0, -1][step % 4]
    const brown = hex('#7a5034'), dark = hex('#4a3026'), rust = hex('#b85a28'), flame = hex('#ec9440'), tan = hex('#b88a58'), white = hex('#f4ead8'), yolk = hex('#f2c04a'), grey = hex('#a89a8c')
    /** An arm up to the wrist, quills fanned from there, more along the arm, and dark mottled coverts over the roots of them all. */
    const wing = (q: Pixels, r: Pt, a: number, L: number, trail: number, t: number, lights: boolean) => {
      const at = (o: Pt, ang: number, n: number): Pt => [o[0] + Math.cos(ang) * n, o[1] - Math.sin(ang) * n], wrist = at(r, a, L * 0.48), quill = lights ? rust : brown, tip = lights ? flame : dark
      const feather = (o: Pt, ang: number, n: number, i: number, w: number) => { const c = lit(quill, t * (i % 2 ? 1.05 : 0.85)); limb(q, [o, at(o, ang, n)], w, c, w * 0.75); bar(q, at(o, ang, n * 0.72), at(o, ang, n), w * 0.5, lit(tip, t)) }
      for (let i = 0; i < 7; i++) { const f = i / 6; feather([r[0] + (wrist[0] - r[0]) * f, r[1] + (wrist[1] - r[1]) * f], a + trail * (1.85 - f * 0.5), L * (0.4 + f * 0.08), i, 4.4) }
      for (let i = 7; i >= 0; i--) { const f = i / 7; feather(wrist, a + trail * (f * 1.35 - 0.1), L * (0.66 - f * 0.16), i, 3.6) }
      const mid = at(r, a, L * 0.24), mott: Fill = (x, y) => ((x * 5 + y * 3 + 300) % 23 < 2 && y % 2 ? lit(grey, t) : (x + Math.floor(y / 3) * 3 + 300) % 6 < 1 ? lit(dark, t) : lit(brown, t))
      q.poly([at(r, a + Math.PI, 3), at(mid, a - trail * 1.57, 3.5), at(wrist, a - trail * 1.2, 3.5), at(wrist, a, 7), at(wrist, a + trail * 0.9, 8), at(mid, a + trail * 1.6, L * 0.24), at(r, a + trail * 1.9, L * 0.24)], mott)
      for (let i = 0; i < 6; i++) { const o = at(wrist, a + trail * (0.1 + i * 0.3), 7 + (i % 2)); q.rect(o[0] - 1, o[1] - 1, 2, 2, lit(i % 2 ? white : grey, t)) }
      thread(q, [at(mid, a - trail * 1.57, 3), at(wrist, a - trail * 1.2, 3)], lit(tan, t), 2)
    }
    /** One far off, its wings beating out of time with this one's. */
    const far = (x: number, y: number, m: number, k: number) => before(p, q => { const f = [3, 0, -2, 0][(step + k) % 4]; for (const u of [-1, 1]) { q.poly([[x, y - 1], [x + u * 5, y - 2 - f], [x + u * 10, y - f * 1.3 - 1], [x + u * 9, y + 2 - f], [x + u * 4, y + 3 - f * 0.5], [x, y + 3]], u < 0 ? brown : lit(brown, 0.8)); q.rect(x + u * 7 - 1, y - f, 2, 2, rust) } q.ellipse(x + 0.5, y + 1, 2, 3.4, dark); q.rect(x - 1, y + 4, 3, 2, white); q.rect(x + m, y - 3, 2, 2, tan) })
    if (side) {
      far(95, 29, 1, 0); far(94, 73, 1, 2)
      const y = 60 + b
      before(p, q => wing(q, [54, y - 5], 2.5 - b * 0.28, 38, 1, 0.78, false))
      before(p, q => { for (let i = 0; i < 5; i++) { const t: Pt = [20 + Math.abs(i - 2), y + 2 + i * 3 - b * 0.5]; limb(q, [[40, y + 3], t], 5, i % 2 ? white : lit(white, 0.85), 4); bar(q, [(40 + t[0] * 3) / 4, (y + 3 + t[1] * 3) / 4], t, 4.4, i % 2 ? rust : brown) } })
      before(p, q => { for (const [x, l] of [[46, 0], [51, 2]]) { limb(q, [[x, y + 7], [x - 2, y + 11]], 7, lit(brown, 0.85), 5); q.rect(x - 4, 74, 4, 4, yolk); for (const k of [-5, -2, 1]) q.rect(x + k - 1, 77 - (l && k < 0 ? 1 : 0), 2, 3, dark) } })
      before(p, q => { q.ellipse(54, y + 2, 20, 9, (u, v) => ((u * 3 + v * 7) % 11 < 2 ? dark : v < y - 1 ? lit(brown, 1.15) : v > y + 6 ? lit(brown, 0.75) : brown)); q.poly([[62, y - 5], [74, y - 11], [80, y - 3], [72, y + 7]], (u, v) => ((u + v) % 5 < 1 ? tan : brown)) })
      before(p, q => { const x = 79, h = y - 8; q.ellipse(x, h, 7.6, 6.6, ball(tan, x, h, 7.6, 6.6)); q.poly([[x + 5, h - 4], [x + 11, h - 3], [x + 13, h + 1], [x + 12, h + 5], [x + 10, h + 1], [x + 5, h + 1]], (_, v) => (v < h - 1 ? lit(yolk, 1.3) : yolk)); q.poly([[x + 4, h + 2], [x + 9, h + 4], [x + 5, h + 6]], lit(yolk, 0.75)); q.rect(x + 1, h - 2, 3, 3, yolk); q.rect(x + 2, h - 2, 2, 2, INK); q.line(x - 1, h - 4, x + 5, h - 3, dark, 1); q.poly([[x - 7, h - 3], [x - 11, h + 1], [x - 6, h + 1], [x - 9, h + 6], [x - 2, h + 6]], brown) })
      before(p, q => wing(q, [60, y - 2], 1.42 - b * (b < 0 ? 0.6 : 0.24), 43, 1, 1, true)); return
    }
    const cx = 54, y = 52 + b
    far(back ? 92 : 16, 72, 1, 0); far(back ? 20 : 90, 75, -1, 2)
    for (const m of [-1, 1]) before(p, q => { const a = 0.52 + b * 0.34; wing(q, [cx + m * 6, y - 5], m > 0 ? a : Math.PI - a, b < 0 ? 39 : 43, m > 0 ? -1 : 1, m < 0 ? 1 : 0.9, true) })
    const tail = (q: Pixels) => { for (let i = -2; i < 3; i++) { const t: Pt = [cx + i * (back ? 5 : 7), 77 - Math.abs(i)]; limb(q, [[cx + i * 1.5, y + 8], t], 5, i % 2 ? white : lit(white, 0.88), 4.4); bar(q, [t[0] - i, t[1] - 6], t, 4.6, i % 2 ? rust : brown) } }
    const body = (q: Pixels) => q.ellipse(cx, y + 3, 10, 14, (u, v) => ((u * 3 + v * 7) % 11 < 2 ? (back ? dark : tan) : u < cx - 4 ? lit(brown, 1.15) : u > cx + 4 ? lit(brown, 0.75) : brown))
    if (!back) before(p, tail)
    before(p, body)
    if (back) { before(p, tail); before(p, q => { const h = y - 13; q.ellipse(cx, h, 6.5, 7, ball(tan, cx, h, 6.5, 7)); q.poly([[cx - 6, h + 2], [cx + 6, h + 2], [cx + 8, h + 9], [cx + 3, h + 7], [cx, h + 11], [cx - 3, h + 7], [cx - 8, h + 9]], (u, v) => ((u + v) % 4 < 1 ? dark : tan)) }); return }
    for (const m of [-1, 1]) before(p, q => { const x = cx + m * 6; limb(q, [[x, y + 10], [x, y + 15]], 8, lit(brown, m < 0 ? 0.95 : 0.8), 6); q.rect(x - 2, y + 18, 4, 5, yolk); for (const k of [-4, -1, 2]) { q.rect(x + k, y + 22, 2, 2, yolk); q.rect(x + k, y + 24, 2, 2, dark) } })
    before(p, q => {
      const h = y - 12; q.poly([[cx - 7, h], [cx + 7, h], [cx + 9, h + 9], [cx + 4, h + 8], [cx, h + 13], [cx - 4, h + 8], [cx - 9, h + 9]], (u, v) => ((u + v) % 5 < 1 ? dark : brown)); q.ellipse(cx, h, 8, 7.4, ball(tan, cx, h, 8, 7.4))
      for (const m of [-1, 1]) { const x = cx + (m < 0 ? -6 : 3); q.rect(x, h - 1, 3, 3, yolk); q.rect(x + (m < 0 ? 1 : 0), h - 1, 2, 2, INK); q.line(x + (m < 0 ? -1 : 3), h - 4, x + (m < 0 ? 3 : -1), h - 2, dark) }
      q.poly([[cx - 3, h], [cx, h - 2], [cx + 3, h], [cx + 2, h + 5], [cx, h + 8], [cx - 2, h + 5]], u => (u < cx ? lit(yolk, 1.3) : yolk)); q.rect(cx - 1, h + 5, 2, 3, dark)
    })
  } },

  /** Two men who were not there a moment ago: green hoods, blue coats stitched with the white tree, sleeves slashed with white. The bearded one has an arrow on a long bow held low and a silver shoulder; the one behind him smiles with a hand on his hilt. */
  rangersOfIthilien: { w: 82, h: 50, body: 42, paint(p, view, step) {
    const s = legs(step), d = sink(step)
    const first = () => ranger(p, view, { cx: view === 'side' ? 51 : view === 'back' ? 33 : 49, foot: 48, s, d, archer: true }), second = () => ranger(p, view, { cx: view === 'side' ? 28 : view === 'back' ? 56 : 25, foot: view === 'back' ? 48 : 46, s: -s, d: d + 2, archer: false })
    if (view === 'back') { first(); second() } else { second(); first() }
  } },
} satisfies Record<string, Beast>
