import { type Fill, hex, lit, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, EMBER, FLAME, INK, legs, sink, slab, WHITE } from './tools.ts'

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
  out.push(at[at.length - 1]); return out
}
/** Places given from the middle of the body, and turned over for a view from behind. */
const from = (cx: number, e: number, d: number) => (...at: Pt[]): Pt[] => at.map(([u, v]) => [cx + e * u, v + d])
/** A pointed tuft or claw from a root of some width to its tip. */
const spike = (q: Pixels, [x, y]: Pt, [dx, dy]: Pt, wide: number, f: Fill) => { const n = Math.hypot(dx, dy) || 1, u = (-dy / n) * wide / 2, v = (dx / n) * wide / 2; q.poly([[x - u, y - v], [x + u, y + v], [x + dx, y + dy]], f) }

// The wolf: nearly black, with the lamplight on its back.
const PELT = hex('#433434'), NIGHT = hex('#2a2026'), LAMP = hex('#a58a5e'), DUN = hex('#75584a')
const pelt = (cy: number, ry: number): Fill => (x, y) => { const u = Math.floor(x), v = Math.floor(y), t = (y - cy) / ry, k = (u * 2 + v * 3 + 400) % 13, r = Math.sin(u * 1.7) * 0.1; return t + r < -0.9 ? LAMP : t + r < -0.6 ? (k < 5 ? DUN : PELT) : t + r > 0.3 ? NIGHT : k < 1 ? DUN : k > 8 ? NIGHT : PELT }
const brush: Fill = (x, y) => { const k = (Math.floor(x) * 3 + Math.floor(y) + 400) % 11; return k < 3 ? NIGHT : k === 5 ? DUN : PELT }

// The troll: skin like raw roots, and armor of a pale lilac.
const HIDE = hex('#b47a80'), RAW = hex('#7d4450'), BONE = hex('#ecc8b8'), PLATE = hex('#c3b4cc'), DARK = hex('#7c6c92'), STRAP = hex('#7c3c2c')
/** Sinew that runs along a limb. */
const sinew = (lean: number) => (x: number, y: number): RGB => { const k = (Math.round(x + y * lean) + 400) % 6; return k === 0 ? RAW : k === 3 ? lit(HIDE, 1.28) : HIDE }

/** Feathers in a fan: one end of each along the arm of the wing, the other along the line of the tips. */
const fan = (p: Pixels, arm: Pt[], tips: Pt[], n: number, wide: number, tone: (i: number) => RGB) => before(p, q => {
  const a = curve(arm), b = curve(tips), at = (c: Pt[], t: number) => c[Math.round(t * (c.length - 1))]
  for (let i = 0; i < n; i++) { const t = i / (n - 1), u = at(a, t), v = at(b, t), f = tone(i), m: Pt = [u[0] * 0.25 + v[0] * 0.75, u[1] * 0.25 + v[1] * 0.75]; bar(q, u, m, wide * 0.8, f, wide); bar(q, m, v, wide, f, 1.2); q.line(u[0] * 0.4 + v[0] * 0.6, u[1] * 0.4 + v[1] * 0.6, v[0], v[1], lit(f, 0.76)) }
  for (let i = 0; i < n; i++) { const t = i / (n - 1), u = at(a, t), v = at(b, t), m: Pt = [u[0] * 0.5 + v[0] * 0.5, u[1] * 0.5 + v[1] * 0.5]; bar(q, u, m, wide, i % 2 ? WHITE : hex('#f4f0f4'), 1.6) }
  for (const u of a) q.ellipse(u[0], u[1], 2.2, 2.2, WHITE)
})
/** Her feathers go from white through straw to lilac. */
const plume = (i: number): RGB => [hex('#fbf8ee'), hex('#f3e9a6'), hex('#fbf8ee'), hex('#dccfe6')][i % 4]

/** Ravnica: City of Guilds. */
export const RAVNICA = {
  /** A handsome young man with a brown quiff and pale eyes that slide aside, a wide black mantle under gilded scrolls, lilac sleeves and a lilac scarf, a black staff wound in gold with a lantern smoking at its head, and an open hand that asks what it is worth to you. */
  darkConfidant: { w: 70, h: 78, body: 52, paint(p, view, step) {
    const s = legs(step), d = sink(step), side = view === 'side', back = view === 'back', e = back ? -1 : 1, foot = 75, cx = side ? 24 : back ? 33 : 37, at = from(cx, e, d)
    const skin = hex('#efb98f'), tan = hex('#c07c58'), brown = hex('#9c5a2a'), glint = hex('#d08e48'), coat = hex('#2a2430'), gilt = hex('#a8994e'), pale = hex('#e6d9f2'), lilac = hex('#b49ad0'), teal = hex('#2f6670'), azure = hex('#7d9cd6'), rim = hex('#e0863a'), boot = hex('#5a3a2c')
    const scroll: Fill = (x, y) => { const u = (Math.floor(x) + 403) % 7 - 3, v = (Math.floor(y - d) + 400) % 6 - 3, r = u * u + v * v; return r < 3 ? coat : r < 10 ? gilt : coat }
    const staff = (q: Pixels, a: Pt, b: Pt, u: number) => {
      bar(q, a, b, 3.4, (x, y) => ((Math.floor(y) + Math.floor(x) * u + 400) % 7 < 2 ? hex('#e2bd58') : coat))
      const [x, y] = a, k = (m: number, n: number): Pt => [x + u * m, y + n]
      q.poly([k(-2, 3), k(3, 4), k(9, 3), k(13, -3), k(12, -7), k(8, -3), k(5, -3), k(5, -7), k(1, -4), k(-4, -7), k(-9, -4), k(-10, 0), k(-6, -2), k(-3, 0)], (_, n) => (n < y - 2 ? hex('#d6cf7c') : gilt)); q.ellipse(x + u * 2, y, 1.6, 1.6, hex('#6c6230'))
    }
    const lantern = (q: Pixels, x: number, y: number) => { q.line(x, y - 4, x, y, gilt); q.poly([[x - 2, y], [x + 3, y], [x + 4, y + 3], [x - 3, y + 3]], gilt); q.rect(x - 2, y + 3, 5, 4, hex('#ffe9a0')); q.rect(x, y + 3, 1, 4, gilt); q.rect(x - 3, y + 7, 7, 2, gilt); q.rect(x - 1, y + 9, 3, 2, hex('#6c6230')) }
    const shoe = (q: Pixels, x: number, lift: number, t: number) => { const f = foot - lift; q.poly([[x - 3, 56 + d], [x + 3, 56 + d], [x + 3, f], [x - 3, f]], lit(boot, t)); q.rect(x - 3, 62, 6, 1, lit(boot, t * 0.6)); q.rect(x - 3, f - 2, 6 + (side ? 3 : 0), 3, lit(boot, t * 0.7)) }
    if (side) {
      before(p, q => shoe(q, cx - s * 4, s > 0 ? 2 : 0, 0.75)); before(p, q => shoe(q, cx + s * 4, s < 0 ? 2 : 0, 1))
      // The hand that is held out, and the sleeve that hangs from it.
      before(p, q => { q.poly(at([2, 35], [9, 41], [18, 42], [19, 49], [13, 58], [5, 50]), coat); q.poly(at([12, 44], [20, 43], [20, 49], [14, 54]), lilac); bar(q, [cx + 15, 46 + d], [cx + 25, 42 + d], 6, azure); q.poly(at([24, 40], [29, 39], [34, 36 + s], [35, 39 + s], [31, 43], [25, 45]), skin); q.line(cx + 27, 38 + d, cx + 28, 35 + d, skin, 2); q.line(cx + 31, 40 + d + s, cx + 35, 38 + d + s, skin, 2) })
      before(p, q => { q.poly(at([-7, 33], [6, 33], [8, 47], [11 + s, 65], [3, 62], [-4, 66], [-12 - s, 64], [-8, 48]), slab(coat, cx - 10, 20)); q.poly(at([5, 35], [7, 46], [10 + s, 63], [7 + s, 61], [3, 46]), lilac); q.line(cx - 12 - s, 63 + d, cx - 4, 65 + d, rim); q.poly(at([-8, 47], [8, 46], [8, 50], [-8, 51]), hex('#7c6d92')); for (const v of [38, 42]) q.line(cx - 6, v + d, cx + 4, v + d, hex('#574637')) })
      before(p, q => { q.poly(at([-5, 27], [4, 28], [10, 34], [9, 40], [0, 43], [-11, 41], [-11, 34]), scroll); q.line(cx - 11, 41 + d, cx, 43 + d, rim); q.line(cx, 43 + d, cx + 9, 40 + d, gilt) })
      before(p, q => { q.poly(at([-5, 14], [5, 14], [6, 18], [9, 21], [6, 22], [6, 25], [4, 28], [0, 28], [-5, 26]), x => (x < cx ? tan : skin)); q.rect(cx + 3, 18 + d, 3, 1, WHITE); q.rect(cx + 5, 18 + d, 1, 1, hex('#6a58b8')); q.line(cx + 2, 15 + d, cx + 6, 16 + d, hex('#5e3418')); q.rect(cx + 3, 24 + d, 3, 1, hex('#8c4438')); q.ellipse(cx - 2, 20 + d, 1.6, 2.4, tan) })
      before(p, q => { q.poly(at([-3, 22], [-7, 24], [-9, 16], [-8, 9], [-3, 5], [1, 2], [4, 3], [8, 2], [8, 5], [10, 7], [8, 11], [6, 12], [2, 13], [0, 17], [-3, 18]), brown); q.line(cx - 5, 9 + d, cx + 6, 6 + d, glint); q.line(cx - 6, 13 + d, cx + 1, 10 + d, glint); q.line(cx - 7, 18 + d, cx - 5, 14 + d, glint) })
      before(p, q => { q.poly(at([-7, 32], [-4, 23], [-2, 27], [5, 29], [6, 32], [0, 32]), coat); q.line(cx - 7, 31 + d, cx - 4, 24 + d, gilt); q.line(cx - 2, 28 + d, cx + 5, 30 + d, gilt) })
      const hx = cx + 17 + s, hy = 29 + d
      before(p, q => { staff(q, [cx + 20 + s, 9 + d], [cx + 17 + s * 3, foot], -1) }); before(p, q => lantern(q, cx + 29 + s * 2, 13 + d))
      before(p, q => { q.poly(at([-8, 41], [1, 40], [5, 44], [2, 54], [-7, 58], [-10, 48]), coat); q.poly(at([-5, 46], [3, 43], [1, 52], [-5, 55]), pale); q.line(cx - 10, 48 + d, cx - 7, 57 + d, rim) }); before(p, q => { bar(q, [cx + 2, 45 + d], [hx - 1, hy + 4], 8, teal, 6); q.ellipse(hx, hy, 3, 3.4, skin); q.line(hx + 1, hy - 1, hx + 2, hy - 1, tan); q.line(hx + 1, hy + 1, hx + 2, hy + 1, tan) })
      return
    }
    for (const u of [-1, 1]) before(p, q => shoe(q, cx + u * 6, u * s > 0 ? 3 : 0, u > 0 ? 0.78 : 1))
    before(p, q => { q.poly(at([-10, 34], [10, 34], [11, 47], [16 + s, 65], [8, 62], [0, 66], [-8, 62], [-16 + s, 65], [-11, 47]), slab(coat, cx - 14, 30)); for (const u of [-1, 1]) q.line(cx + u * 9, 62 + d, cx + u * 15 + s, 64 + d, u < 0 ? rim : gilt) })
    if (back) {
      before(p, q => { q.poly(at([-11, 46], [11, 46], [11, 50], [-11, 50]), hex('#7c6d92')); q.line(cx, 50 + d, cx, 64 + d, hex('#4c4258')) })
    } else before(p, q => {
      q.poly(at([-7, 35], [7, 35], [7, 48], [-7, 48]), hex('#c8a486')); q.poly(at([0, 36], [1, 39], [5, 37], [3, 42], [6, 47], [-6, 47], [-3, 42], [-5, 37], [-1, 39]), coat)
      q.poly(at([-11, 47], [11, 47], [11, 50], [-11, 50]), hex('#7c6d92')); q.poly(at([-3, 45], [1, 45], [1 + s, 64], [-3 + s, 67], [-7 + s, 64]), (x, y) => ((Math.floor(x) + Math.floor(y / 9)) % 4 === 0 ? lilac : pale))
      for (const u of [-1, 1]) q.line(cx - 0.5 + u * 7, 36 + d, cx + u, 43 + d, hex('#d6cf7c')); q.ellipse(cx, 44 + d, 3, 2.6, gilt); q.ellipse(cx, 44 + d, 1.2, 1.2, hex('#d6cf7c'))
    })
    // The open hand and its sleeve.
    before(p, q => { q.poly(at([12, 36], [18, 41], [21, 50], [17 + s, 59], [12, 50]), coat); q.poly(at([11, 44], [18, 44], [17, 53], [12, 50]), lilac); q.line(cx + e * 21, 50 + d, cx + e * 17 + s, 58 + d, rim) })
    const hx = cx - e * 19, hy = 28 + d - s
    const arm = () => { before(p, q => { q.poly(at([-12, 35], [-9, 44], [-13, 56], [-22, 58], [-23, 48], [-18, 39]), coat); q.poly(at([-22, 47], [-12, 45], [-13, 54], [-20, 56]), pale); q.line(cx - e * 23, 48 + d, cx - e * 22, 57 + d, rim) }); before(p, q => { bar(q, [cx - e * 18, 48 + d], [hx, hy + 5], 8, teal, 6); q.line(hx - 3, hy + 9, hx + 3, hy + 9, hex('#1d444e')) }) }
    const grip = () => { before(p, q => staff(q, [cx - e * 21, 11 + d], [cx - e * 16, foot], e)); before(p, q => lantern(q, cx - e * 30 + s, 15 + d)); before(p, q => { q.ellipse(hx, hy, 3.4, 4, skin); if (!back) for (const v of [-2, 0, 2]) q.line(hx, hy + v, hx + 2, hy + v, tan) }) }
    if (back) { grip(); arm() } else { arm(); grip() }
    before(p, q => { q.poly(at([-6, 29], [6, 29], [15, 33], [18, 38], [11, 41], [6, back ? 41 : 36], [0, back ? 42 : 35], [-6, back ? 41 : 36], [-11, 41], [-18, 38], [-15, 33]), scroll); q.line(cx - 18, 38 + d, cx - 11, 41 + d, rim, 2); q.line(cx + 16, 38 + d, cx + 10, 41 + d, gilt, 2) })
    before(p, q => {
      if (back) { q.poly(at([-7, 20], [7, 20], [6, 27], [-6, 27]), tan); return }
      for (const u of [-1, 1]) q.ellipse(cx + u * 7.4, 19.5 + d, 1.8, 2.8, u > 0 ? tan : skin)
      q.poly(at([-7, 12], [7, 12], [7, 20], [5, 25], [2, 29], [-2, 29], [-5, 25], [-7, 20]), x => (x > cx + 3 ? tan : skin))
      for (const x of [cx - 5, cx + 2]) { q.rect(x, 18 + d, 4, 2, WHITE); q.rect(x + 2, 18 + d, 2, 2, hex('#6a58b8')); q.rect(x, 17 + d, 4, 1, hex('#5e3418')) } q.rect(cx - 6, 15 + d, 4, 1, hex('#5e3418')); q.rect(cx + 2, 14 + d, 4, 1, hex('#5e3418'))
      q.rect(cx, 20 + d, 1, 3, tan); q.rect(cx - 2, 25 + d, 4, 1, hex('#8c4438')); q.rect(cx + 2, 24 + d, 1, 1, hex('#8c4438'))
    })
    before(p, q => {
      if (back) { q.poly(at([-7, 20], [-8, 11], [-6, 6], [-3, 5], [-1, 2], [1, 4], [5, 2], [5, 5], [8, 9], [7, 20], [4, 23], [0, 24], [-4, 23]), brown); for (const u of [-5, -1, 3]) q.line(cx + u, 8 + d, cx + u * 0.6, 17 + d + u % 2, glint) }
      else { q.poly(at([-8, 18], [-8, 11], [-7, 6], [-4, 5], [-3, 2], [0, 3], [3, 1], [4, 3], [8, 2], [7, 5], [9, 9], [8, 18], [7, 13], [5, 10], [1, 11], [-4, 10], [-6, 12]), brown); q.line(cx - 6, 9 + d, cx + 1, 4 + d, glint); q.line(cx - 2, 10 + d, cx + 5, 5 + d, glint); q.line(cx + 4, 9 + d, cx + 7, 8 + d, glint) }
    })
    for (const u of [-1, 1]) before(p, q => { q.poly([[cx + u * 2, 32 + d], [cx + u * 6, 28 + d], [cx + u * 9, 22 + d], [cx + u * 11, 32 + d], [cx + u * 6, 35 + d]], coat); q.line(cx + u * 9, 23 + d, cx + u * 10, 31 + d, u < 0 ? rim : gilt) })
    if (!back) before(p, q => { q.ellipse(cx, 33 + d, 2.4, 2, gilt) })
    if (!back) before(p, q => { bar(q, [cx + 20, 50 + d], [cx + 17, 42 + d], 7, azure); q.poly(at([13, 42], [20, 42], [22, 37], [19, 36], [14, 38], [10, 37], [10, 39]), skin); [0, 1, 2].forEach(i => q.line(cx + 12 + i * 3, 38 + d, cx + 8 + i * 4, 33 + d - i % 2 + (step === i + 1 ? 2 : 0), skin, 2)); q.line(cx + 20, 38 + d, cx + 24, 34 + d, skin, 2); q.line(cx + 14, 40 + d, cx + 18, 39 + d, tan) })
  }, spark(p, view, step) {
    // What smokes in the lantern is not for asking.
    const s = legs(step), d = sink(step), x = view === 'side' ? 53 + s * 2 : view === 'back' ? 63 + s : 7 + s, y = 13 + d
    for (let i = 0; i < 3; i++) { const v = (i * 4 + step * 3) % 11; p.rect(x + Math.round(Math.sin(v * 0.9) * 1.6) - 1, y - 3 - v * 0.7, 2, 2, v < 5 ? hex('#fff3c0') : hex('#cfe0c0')) }
    p.rect(x - 1, y + 4, 1, 2, WHITE)
  } },

  /** A wolf as big as a horse, near black, that comes out of the fog with its head below its shoulders: lamplight along its back, tall ears, and two eyes like lanterns that never leave you. */
  watchwolf: { w: 88, h: 62, body: 42, paint(p, view, step) {
    const s = legs(step), d = sink(step), foot = 59
    const paw = (q: Pixels, x: number, lift: number, t: number) => { const f = foot - lift; q.poly([[x - 4, f - 3], [x + 3, f - 4], [x + 6, f - 1], [x + 5, f + 1], [x - 4, f + 1]], lit(PELT, t)); for (const u of [1, 4]) q.rect(x + u, f - 1, 1, 2, NIGHT) }
    if (view === 'side') {
      const y = 27 + d
      before(p, q => { const c = curve([[17, y - 2], [11, y + 2], [9 - s, y + 11], [7 - s, y + 20]]); c.forEach(([a, b], i) => { const r = 2.4 + Math.sin((i / c.length) * 3.1) * 2.4; q.ellipse(a, b, r, r, brush) }) })
      const hind = (q: Pixels, k: number, lift: number, t: number) => { limb(q, [[20, y + 5], [22 + k * 0.4, y + 13], [16 + k * 0.7, y + 20], [17 + k, foot - 3 - lift]], 11, (a, b) => (b < y + 16 && (Math.floor(a) * 2 + Math.floor(b) * 3) % 13 < 2 ? lit(DUN, t) : lit(PELT, t)), 4.6); paw(q, 18 + k, lift, t) }
      const fore = (q: Pixels, k: number, lift: number, t: number) => { limb(q, [[53, y + 6], [52 + k * 0.5, y + 17], [53 + k - (lift ? 2 : 0), foot - 3 - lift]], 10, lit(PELT, t), 5); paw(q, 54 + k - (lift ? 2 : 0), lift, t) }
      before(p, q => hind(q, 4 - s * 7, s < 0 ? 3 : 0, 0.66)); before(p, q => fore(q, 3 + s * 7, s > 0 ? 5 : 0, 0.66))
      before(p, q => {
        q.poly([[13, y - 3], [20, y - 10], [34, y - 11], [44, y - 17], [54, y - 17], [63, y - 9], [64, y + 4], [57, y + 13], [45, y + 13], [33, y + 8], [22, y + 11], [13, y + 6]], pelt(y - 1, 15))
        for (const [x, v, u, w] of [[36, -11, -5, -3], [43, -15, -5, -3], [50, -16, -5, -3], [24, -10, -5, -2]]) spike(q, [x, y + v], [u, w], 5, DUN); for (const x of [38, 44, 50, 56]) spike(q, [x, y + 11], [-3, 4], 5, NIGHT)
      })
      before(p, q => hind(q, -2 + s * 7, s > 0 ? 3 : 0, 1)); before(p, q => fore(q, -2 - s * 7, s < 0 ? 5 : 0, 1)); p.line(26, y + 2, 28, y + 8, DUN); p.line(50, y + 4, 52, y + 10, DUN)
      // The neck runs down to a head that hangs forward.
      const hx = 65, hy = 29 + d * 2
      before(p, q => { q.poly([[49, y - 15], [60, y - 13], [69, hy - 8], [70, hy + 5], [62, hy + 11], [52, y + 9]], pelt(y, 16)); for (const [a, b] of [[60, 9], [64, 8], [56, 8]]) spike(q, [a, hy + b], [-2, 7], 5, DUN) })
      before(p, q => q.poly([[hx + 1, hy - 7], [hx + 3, hy - 17], [hx + 7, hy - 8]], NIGHT))
      before(p, q => {
        q.poly([[hx - 5, hy - 5], [hx + 1, hy - 9], [hx + 7, hy - 7], [hx + 11, hy - 3], [hx + 19, hy], [hx + 20, hy + 4], [hx + 17, hy + 6], [hx + 9, hy + 7], [hx + 2, hy + 10], [hx - 5, hy + 6]], (a, b) => (b < hy - 4 + (a - hx) * 0.25 ? DUN : a < hx + 1 ? ((a + b * 2) % 5 < 2 ? DUN : PELT) : b > hy + 2 ? NIGHT : PELT))
        q.rect(hx + 17, hy - 1, 4, 3, INK); q.line(hx + 9, hy + 5, hx + 18, hy + 4, INK); q.rect(hx + 15, hy + 5, 1, 2, WHITE); q.rect(hx + 6, hy - 4, 5, 1, INK); q.rect(hx + 7, hy - 3, 3, 2, WHITE); for (const v of [3, 7]) spike(q, [hx, hy + v], [-6, 4], 4, DUN)
      })
      before(p, q => { q.poly([[hx - 5, hy - 5], [hx - 4 - d, hy - 18], [hx + 3, hy - 8]], PELT); q.line(hx - 3 - d, hy - 15, hx - 1, hy - 8, LAMP) })
      return
    }
    const cx = 44, back = view === 'back'
    const leg = (q: Pixels, u: number, lift: number, t: number, top: number) => { const f = foot - lift; bar(q, [cx + u, top], [cx + u * 0.86, f - 2], 10, lit(PELT, t), 6.4); q.ellipse(cx + u * 0.86, f - 1.5, 4.6, 2.6, lit(PELT, t)); for (const k of [-2, 1]) q.rect(cx + u * 0.86 + k, f - 1, 1, 2, NIGHT) }
    if (back) {
      const y = 28 + d
      for (const u of [-1, 1]) before(p, q => q.poly([[cx + u * 2, 15 + d], [cx + u * 8, 3 + d], [cx + u * 10, 16 + d]], u > 0 ? NIGHT : PELT))
      before(p, q => q.ellipse(cx, 18 + d, 12, 8, pelt(20 + d, 9)))
      for (const u of [-1, 1]) before(p, q => leg(q, u * 11, u * s < 0 ? 4 : 0, 0.62, y + 10)); before(p, q => { q.ellipse(cx, y - 3, 17, 13, pelt(y - 1, 14)); for (const u of [-10, 0, 9]) spike(q, [cx + u, y - 14], [u * 0.3, -4], 5, DUN) })
      for (const u of [-1, 1]) before(p, q => { q.ellipse(cx + u * 8, y + 9, 7.5, 9, PELT); leg(q, u * 9, u * s > 0 ? 4 : 0, u > 0 ? 0.84 : 1, y + 8) }); before(p, q => { q.ellipse(cx, y + 3, 13.5, 11, pelt(y + 5, 12)) })
      before(p, q => { const c = curve([[cx, y], [cx + s, y + 9], [cx + 2 + s * 3, y + 17], [cx + s * 5, y + 24]]); c.forEach(([a, b], i) => { const r = 2.4 + Math.sin((i / c.length) * 3.1) * 2.6; q.ellipse(a, b, r, r, brush) }) })
      return
    }
    // From the front: the shoulders like a hill, and the head hung before them.
    const y = 23 + d
    for (const u of [-1, 1]) before(p, q => leg(q, u * 13, u * s < 0 ? 4 : 0, 0.55, y + 12)); before(p, q => { q.ellipse(cx, y + 1, 18, 17, pelt(y, 17)); for (const [a, b, c] of [[-9, -13, -2], [-4, -15, -1], [2, -16, 1], [8, -14, 2]]) spike(q, [cx + a, y + b], [c, -4], 6, DUN); for (const u of [-1, 1]) for (const v of [2, 8]) spike(q, [cx + u * 16, y + v], [u * 5, 4], 6, PELT) })
    for (const u of [-1, 1]) before(p, q => leg(q, u * 7, u * s > 0 ? 6 : 0, u > 0 ? 0.84 : 1, y + 14)); before(p, q => { q.ellipse(cx, y + 11, 11, 10, NIGHT); for (const u of [-6, 0, 6]) spike(q, [cx + u, y + 18], [0, 8], 6, PELT) })
    const hy = 31 + d * 2
    for (const u of [-1, 1]) before(p, q => { q.poly([[cx + u * 3, hy - 9], [cx + u * 13, hy - 25 + d], [cx + u * 17, hy - 12], [cx + u * 12, hy - 3]], DUN); q.poly([[cx + u * 6, hy - 9], [cx + u * 12.5, hy - 21 + d], [cx + u * 13, hy - 6]], NIGHT); q.line(cx + u * 13, hy - 23 + d, cx + u * 16, hy - 11, LAMP) })
    before(p, q => {
      // A ruff either side, then the long wedge of the face.
      for (const u of [-1, 1]) for (const [a, b, l, m] of [[9, -3, 5, 4], [10, 2, 5, 5], [8, 7, 4, 6], [5, 10, 3, 6]]) spike(q, [cx + u * a, hy + b], [u * l, m], 8, DUN)
      q.poly([[cx - 6, hy - 11], [cx + 6, hy - 11], [cx + 11, hy - 6], [cx + 11, hy + 3], [cx + 7, hy + 8], [cx - 7, hy + 8], [cx - 11, hy + 3], [cx - 11, hy - 6]], (a, b) => ((Math.round(Math.abs(a + 0.5 - cx)) * 2 + Math.floor(b) + 40) % 7 < 2 ? NIGHT : b < hy - 9 ? DUN : PELT))
      q.poly([[cx - 2, hy - 9], [cx + 2, hy - 9], [cx + 5, hy + 3], [cx + 5, hy + 14], [cx + 2, hy + 18], [cx - 2, hy + 18], [cx - 5, hy + 14], [cx - 5, hy + 3]], (a, b) => (a > cx + 2 || a < cx - 3 ? NIGHT : b < hy ? PELT : lit(PELT, 1.14)))
      q.poly([[cx - 4, hy + 10], [cx + 4, hy + 10], [cx + 2, hy + 14], [cx - 2, hy + 14]], INK); q.rect(cx - 3, hy + 10, 2, 1, LAMP); q.rect(cx - 4, hy + 16, 8, 1, INK); q.rect(cx - 4, hy + 17, 1, 1, WHITE); q.rect(cx + 3, hy + 17, 1, 1, WHITE)
      for (const u of [-1, 1]) { const x = cx - 0.5; q.line(x + u * 10, hy - 6, x + u * 3, hy - 2, INK, 1); q.line(x + u * 10, hy - 5, x + u * 3, hy - 1, INK, 1); q.line(x + u * 9, hy + 2, x + u * 5, hy + 2, INK, 1) }
    })
  }, spark(p, view, step) {
    if (view === 'back') return
    const d = sink(step) * 2, eye = hex('#fdfbe0'), halo = hex('#e6dd8c')
    if (view === 'side') { p.rect(72, 26 + d, 3, 2, eye); p.rect(71, 26 + d, 1, 1, halo); p.rect(75, 27 + d, 1, 1, halo); return }
    for (const x of [36, 49]) { p.rect(x - 1, 29 + d, 5, 3, halo); p.rect(x, 29 + d, 3, 3, eye); p.set(x + (x < 44 ? -1 : 3), 31 + d, halo); p.rect(x, 30 + d, 3, 1, WHITE) }
  } },

  /** A hunched troll the pink of old roots, under lilac plate: two ringed horns, a skull's grin that will not shut, a shoulder all spikes, great cuffs of iron, two small heads at its belt, and claws already out for you. */
  golgariGraveTroll: { w: 114, h: 88, body: 46, paint(p, view, step) {
    const s = legs(step), d = sink(step), side = view === 'side', back = view === 'back', e = back ? -1 : 1, foot = 85, cx = side ? 46 : 57, at = from(cx, e, d)
    const hand = (q: Pixels, x: number, y: number, way: number, open: number, big = 1) => {
      // Four long fingers and what they end in.
      q.ellipse(x, y, 5 * big, 4.4 * big, sinew(0.3))
      for (let i = 0; i < 4; i++) { const a = way + (i - 1.5) * (0.5 + open * 0.1), u = Math.cos(a), v = Math.sin(a), k = (i === 0 || i === 3 ? 9 : 11) * big, m: Pt = [x + u * k, y + v * k]; bar(q, [x + u * 2, y + v * 2], m, 3.4 * big, (x1, y1) => (Math.round(x1 * u + y1 * v) % 5 === 0 ? RAW : HIDE), 2.8); const b = a + (Math.cos(way) * e >= 0 ? 1 : -1) * 0.5 * e; spike(q, m, [Math.cos(b) * 7, Math.sin(b) * 7], 3.4, hex('#6e2c3a')) }
    }
    const cuff = (q: Pixels, a: Pt, b: Pt, w0: number, w1: number) => { bar(q, a, b, w0, PLATE, w1); const m = (t: number): Pt => [a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t], w = (t: number) => w0 + (w1 - w0) * t; bar(q, m(0.34), m(0.5), w(0.4), DARK); bar(q, m(0.86), b, w1, lit(PLATE, 1.5)); bar(q, a, m(0.12), w0, lit(PLATE, 1.5)) }
    const shin = (q: Pixels, x: number, y: number, lift: number, t: number, out: number) => {
      const f = foot - lift, k = lit(HIDE, t)
      bar(q, [x, y + 5], [x + out, f - 4], 10, (a, b) => { return lit(sinew(0)(a, b), t) }, 8); q.poly([[x + out - 7, f - 3], [x + out + 6, f - 4], [x + out + 9, f - 1], [x + out + 8, f + 1], [x + out - 8, f + 1]], k); for (const u of [-7, -2, 3, 7]) spike(q, [x + out + u, f - 1], [side ? 4 : u * 0.15, side ? 1.5 : 2.5], 3, hex('#5a2432'))
      q.poly([[x + out * 0.6 - 6, y + 9], [x + out * 0.6 + 6, y + 9], [x + out + 7, f - 5], [x + out - 7, f - 5]], lit(PLATE, t)); q.rect(x + out - 7, f - 7, 14, 2, lit(PLATE, 1.5)); q.line(x + out * 0.8 - 6, y + 12, x + out * 0.8 + 5, y + 12, lit(DARK, t)); for (const u of [-4, 0, 3]) q.rect(x + out * 0.8 + u, f - 9, 1, 1, lit(DARK, t))
      // Shards of it stand out above the iron.
      for (const [u, v, l] of [[-7, -3, 8], [6, -3, 8], [-3, -7, 9], [3, -6, 8], [0, -3, 8]]) spike(q, [x + u * 0.7, y + 11], [u * 0.8, v - l * 0.5], 6.5, u < 0 ? lit(BONE, t) : lit(HIDE, t * 1.1))
    }
    const horn = (q: Pixels, c: Pt[]) => c.forEach(([x, y], i) => { const r = 3.9 - (i / c.length) * 3; q.ellipse(x, y, r, r, i % 7 < 2 ? RAW : BONE) })
    const spiked = (q: Pixels, x: number, y: number) => { for (const [u, v, a, b] of [[-11, 0, -6, -5], [-6, -5, -4, -9], [1, -7, 1, -10], [7, -4, 5, -8], [-3, 0, -3, -7], [4, 1, 4, -7]]) spike(q, [x + u, y + v], [a, b], 5.5, BONE); q.ellipse(x, y + 2, 13, 9.5, ball(PLATE, x, y + 2, 13, 9.5)); for (const [u, v] of [[-6, -1], [1, -3], [6, 1]]) { spike(q, [x + u, y + v], [u * 0.2, -8], 5, BONE); q.line(x + u - 2, y + v + 1, x + u + 2, y + v + 1, DARK) } q.line(x - 11, y + 7, x + 11, y + 7, DARK, 1); q.rect(x - 10, y + 9, 20, 2, lit(PLATE, 1.5)) }
    const heads = (q: Pixels, x: number, y: number) => { for (const [u, v] of [[0, 0], [6, 2]]) { q.ellipse(x + u, y + v, 3.4, 3.8, hex('#d99a68')); q.rect(x + u - 2, y + v - 1, 1, 2, INK); q.rect(x + u + 1, y + v - 1, 1, 2, INK); q.rect(x + u - 1, y + v + 2, 2, 1, INK) } }
    const mail: Fill = (x, y) => ((Math.floor(x) + Math.floor(y) * 2) % 4 < 2 ? hex('#6b6076') : hex('#3c3346'))
    const j = d * 2
    if (side) {
      before(p, q => shin(q, cx + 5 - s * 11, 56 + d, s > 0 ? 3 : 0, 0.66, 2))
      // The farther arm goes before it, feeling the way.
      before(p, q => limb(q, [[cx + 14, 34 + d], [cx + 23, 44 + d - s], [cx + 32, 50 + d - s * 2]], 8, sinew(0.6))); before(p, q => { cuff(q, [cx + 24, 45 + d - s], [cx + 33, 52 + d - s * 2], 11, 14); hand(q, cx + 37, 55 + d - s * 2, 0.5, 1) })
      before(p, q => { q.poly(at([-15, 26], [0, 18], [16, 23], [18, 36], [10, 50], [6, 60], [-12, 60], [-16, 46]), sinew(0.5)); q.line(cx - 12, 30 + d, cx + 12, 46 + d, STRAP, 3) })
      before(p, q => { q.poly(at([-14, 54], [8, 54], [11, 66 + s], [3, 64], [-4, 69], [-10, 65], [-17, 67 - s]), mail); q.poly(at([-13, 52], [1, 52], [3, 62], [-6, 66], [-15, 61]), PLATE); q.line(cx - 14, 57 + d, cx + 2, 57 + d, DARK) })
      before(p, q => shin(q, cx - 6 + s * 11, 57 + d, s < 0 ? 3 : 0, 1, 0)); before(p, q => { q.poly(at([-15, 49], [10, 49], [10, 54], [-15, 54]), STRAP); q.rect(cx + 5, 48 + d, 5, 7, hex('#d9a04a')); q.rect(cx + 7, 50 + d, 2, 3, STRAP) }); before(p, q => heads(q, cx - 7, 56 + d))
      const hx = cx + 20, hy = 27 + d
      before(p, q => horn(q, curve([[hx + 4, hy - 8], [hx + 9, hy - 15], [hx + 5, hy - 22], [hx - 2, hy - 23]])))
      before(p, q => { q.poly([[hx + 1, hy + 6], [hx + 12, hy + 5], [hx + 13, hy + 12 + j], [hx + 9, hy + 22 + j], [hx + 5, hy + 15 + j], [hx - 1, hy + 11]], RAW); q.poly([[hx, hy + 11], [hx + 4, hy + 11 + j], [hx + 14, hy + 9 + j], [hx + 13, hy + 13 + j], [hx + 10, hy + 21 + j], [hx + 7, hy + 15 + j], [hx + 1, hy + 15]], HIDE); for (const u of [5, 8, 11]) spike(q, [hx + u, hy + 11 + j], [0, -4], 2.6, WHITE) })
      before(p, q => { q.poly([[hx - 8, hy - 7], [hx + 2, hy - 11], [hx + 10, hy - 7], [hx + 12, hy - 1], [hx + 15, hy + 1], [hx + 14, hy + 5], [hx + 4, hy + 6], [hx + 1, hy + 11], [hx - 7, hy + 8]], (x, y) => (y < hy - 5 ? BONE : (Math.round(x - y) + 400) % 6 === 0 ? RAW : lit(HIDE, 1.15))); q.poly([[hx + 5, hy - 4], [hx + 11, hy - 3], [hx + 10, hy + 1], [hx + 6, hy + 1]], INK); q.rect(hx + 12, hy + 1, 2, 2, INK); for (const u of [6, 9, 12]) spike(q, [hx + u, hy + 5], [0, 4], 2.6, WHITE); for (const u of [-5, 0, 5]) spike(q, [hx + u, hy - 9], [-3, -5], 4, HIDE) })
      before(p, q => horn(q, curve([[hx - 3, hy - 6], [hx - 1, hy - 15], [hx - 8, hy - 22], [hx - 16, hy - 20], [hx - 17, hy - 15]])))
      before(p, q => limb(q, [[cx - 4, 32 + d], [cx - 12 - s, 44 + d], [cx - 5 - s * 2, 53 + d]], 9, sinew(0.5), 7)); before(p, q => { cuff(q, [cx - 11 - s, 45 + d], [cx - 1 - s * 2, 56 + d], 11, 16); hand(q, cx + 2 - s * 2, 61 + d, 1.15, 0) }); before(p, q => spiked(q, cx - 3, 27 + d))
      return
    }
    for (const u of [-1, 1]) before(p, q => limb(q, [[cx + u * 7, 54 + d], [cx + u * 18, 60 + d]], 12, sinew(0.4), 11))
    before(p, q => { q.poly(at([-18, 28], [18, 28], [15, 44], [11, 58], [-11, 58], [-15, 44]), sinew(0.2)); q.line(cx - e * 13, 32 + d, cx + e * 11, 50 + d, STRAP, 3); if (back) for (let v = 30; v < 48; v += 5) spike(q, [cx, v + d + 4], [0, -7], 7, BONE) })
    before(p, q => { q.poly(at([-15, 54], [15, 54], [18, 65], [10, 69], [4, 66], [-4, 66], [-10, 69], [-18, 65]), mail) }); before(p, q => { q.poly(at([-6, 54], [6, 54], [8, 63], [s, 73], [-8, 63]), (x, y) => (Math.abs(x + 0.5 - cx) < 1 ? DARK : y > 70 + d ? DARK : PLATE)); for (const u of [-5, 4]) q.rect(cx + u, 62 + d, 1, 1, WHITE) }); before(p, q => { q.poly(at([-18, 50], [-7, 53], [-9, 66], [-22, 62]), PLATE); q.line(cx - e * 20, 57 + d, cx - e * 9, 60 + d, DARK) })
    for (const u of [-1, 1]) before(p, q => shin(q, cx + u * 20, 59 + d, u * s > 0 ? 4 : 0, u * e > 0 ? 1 : 0.9, u * 3))
    before(p, q => { q.poly(at([-15, 49], [15, 49], [15, 54], [-15, 54]), STRAP); if (!back) { q.ellipse(cx, 51.5 + d, 5, 4.6, hex('#d9a04a')); q.ellipse(cx, 51.5 + d, 2.6, 2.4, STRAP) } }); if (!back) before(p, q => heads(q, cx - 17, 51 + d))
    // One arm hangs, all claws; the other is stretched out.
    before(p, q => limb(q, [[cx - e * 20, 30 + d], [cx - e * 31, 34 + d + s], [cx - e * 35, 42 + d + s]], 9, sinew(0.3), 7)); before(p, q => { hand(q, cx - e * 40, 58 + d + s, Math.PI / 2 + e * 0.2, 0, 0.95) }); before(p, q => cuff(q, [cx - e * 34, 38 + d + s], [cx - e * 40, 54 + d + s], 11, 17))
    before(p, q => limb(q, [[cx + e * 20, 34 + d], [cx + e * 28, 44 + d - s], [cx + e * 33, 53 + d - s]], 9, sinew(0.3), 7)); before(p, q => cuff(q, [cx + e * 28, 44 + d - s], [cx + e * 35, 57 + d - s], 11, 15)); before(p, q => hand(q, cx + e * 39, 62 + d - s, e > 0 ? 0.75 : Math.PI - 0.75, 1.6, 1.1))
    before(p, q => { const x = cx + e * 20, y = 30 + d; q.ellipse(x, y, 11.5, 9, ball(PLATE, x, y, 11.5, 9)); q.poly(at([12, 32], [30, 30], [32, 39], [22, 43], [13, 40]), PLATE); q.line(x - e * 8, y + 3, x + e * 11, y + 2, DARK, 1); q.line(x - e * 7, y + 11, x + e * 11, y + 9, lit(PLATE, 1.5), 1) }); before(p, q => spiked(q, cx - e * 20, 26 + d))
    const hx = cx + e * 2, hy = 32 + d
    if (back) { for (const u of [-1, 1]) before(p, q => horn(q, curve(u > 0 ? [[hx + 5, hy - 8], [hx + 11, hy - 13], [hx + 13, hy - 21], [hx + 7, hy - 27], [hx + 1, hy - 24]] : [[hx - 5, hy - 8], [hx - 12, hy - 11], [hx - 18, hy - 17], [hx - 20, hy - 26]]))); before(p, q => { q.ellipse(hx, hy - 6, 10, 9, sinew(0)); for (const u of [-5, 0, 5]) spike(q, [hx + u, hy - 9], [u * 0.3, -9], 6, BONE) }); before(p, q => q.poly(at([-16, 32], [0, 25], [16, 32], [12, 42], [0, 47], [-12, 42]), (x, y) => ((y - d) % 6 < 1 ? DARK : x < cx ? PLATE : lit(PLATE, 0.86)))); for (let v = 30; v < 46; v += 5) before(p, q => spike(q, [cx, v + d + 3], [0, -8], 6, BONE)); return }
    for (const u of [-1, 1]) before(p, q => horn(q, curve(u < 0 ? [[hx - 5, hy - 8], [hx - 11, hy - 13], [hx - 13, hy - 21], [hx - 7, hy - 27], [hx - 1, hy - 24]] : [[hx + 5, hy - 8], [hx + 12, hy - 11], [hx + 18, hy - 17], [hx + 20, hy - 26]])))
    before(p, q => {
      q.poly([[hx - 8, hy + 4], [hx + 8, hy + 4], [hx + 7, hy + 13 + j], [hx + 3, hy + 16 + j], [hx + 1, hy + 24 + j], [hx - 2, hy + 24 + j], [hx - 3, hy + 16 + j], [hx - 7, hy + 13 + j]], HIDE); for (const u of [-2, 1]) q.line(hx + u, hy + 15 + j, hx + u * 0.5, hy + 22 + j, BONE)
      q.ellipse(hx, hy - 2, 11, 10, (x, y) => { const k = (Math.round(Math.abs(x + 0.5 - hx) * 1 + y) + 400) % 5; return y < hy - 7 ? BONE : k === 0 ? RAW : lit(HIDE, 1.18) }); q.poly([[hx - 6, hy + 4], [hx + 6, hy + 4], [hx + 5, hy + 12 + j], [hx - 5, hy + 12 + j]], hex('#4a1420')); q.rect(hx - 3, hy + 9 + j, 6, 2, hex('#a8404a'))
      for (const u of [-5, -2, 1, 4]) spike(q, [hx + u + 0.5, hy + 4], [0, u === -5 || u === 4 ? 6 : 4], 3, WHITE); for (const u of [-4, 4]) spike(q, [hx + u, hy + 12 + j], [0, -5], 3, WHITE)
      for (const u of [-1, 1]) q.poly([[hx + u * 9, hy - 6], [hx + u * 2, hy - 2], [hx + u * 3, hy + 1], [hx + u * 8, hy]], INK); q.poly([[hx - 2, hy + 3], [hx, hy - 1], [hx + 2, hy + 3]], INK); for (const u of [-6, 0, 6]) spike(q, [hx + u, hy - 9], [u * 0.4, -7], 5, u ? HIDE : BONE)
    })
  }, spark(p, view, step) {
    // A little light far back in the sockets.
    if (view === 'back') return
    const d = sink(step); if (view === 'side') p.rect(74, 25 + d, 2, 2, hex('#ffe9a0')); else for (const x of [53, 63]) p.rect(x, 29 + d, 2, 2, hex('#ffe9a0'))
  } },

  /** A pale lord in black and oxblood with a topknot, a widow's peak and blank white eyes, a fan of gold on each shoulder, both hands folded on the head of his staff, and black hair that drifts as if he stood in water. */
  szadek: { w: 76, h: 86, body: 54, glow: 0.06, paint(p, view, step) {
    const s = legs(step), d = sink(step), w = [0, 1, 0, -1][step % 4], side = view === 'side', back = view === 'back', e = back ? -1 : 1, foot = 83, cx = side ? 36 : 39, at = from(cx, e, d)
    const pale = hex('#f2d3c0'), ash = hex('#b98a86'), hair = hex('#1c1722'), sheen = hex('#4c5a7c'), blood = hex('#8a2026'), wine = hex('#521420'), gold = hex('#d9ae4a'), bronze = hex('#8a6a30'), robe = hex('#232036'), sea = hex('#37508c'), cord = hex('#c8402c')
    const gown: Fill = (x, y) => { const k = (Math.round(x + (y > 52 ? (cx - x) * 0.012 * (y - 52) : 0)) + 400 + (y > 66 ? s : 0)) % 8; return k < 1 ? sea : k < 3 ? robe : k === 5 ? hex('#322d4e') : hex('#191626') }
    const brocade: Fill = (x, y) => { const k = Math.abs(((Math.floor(Math.abs(x + 0.5 - cx)) + Math.floor(y)) % 6) - 3); return k === 0 ? hex('#c0a04c') : k === 3 ? hex('#3a2c22') : hex('#70552c') }
    // Pleats of stiff gold, fanned out from the neck.
    const ruff = (q: Pixels, root: Pt, tips: Pt[], wide: number) => tips.forEach(([x, y], i) => { const t: Pt = [root[0] + x, root[1] + y]; bar(q, root, t, wide * 0.5, i % 2 ? bronze : hex('#a8843a'), wide); q.line(root[0], root[1], t[0], t[1], i % 2 ? gold : hex('#f4d98a'), 2); q.ellipse(t[0], t[1], 1.5, 1.5, hex('#f4d98a')) })
    const wisp = (c: Pt[], wide: number) => before(p, q => { const k = curve(c); k.forEach(([x, y], i) => { const r = wide * (1 - (i / k.length) ** 1.5) * 0.5 + 0.5; q.ellipse(x, y, r, r, hair) }); k.forEach(([x, y], i) => { if (i > 5 && i < k.length * 0.8 && i % 16 < 10) q.set(x, y - 1, sheen) }) })
    const knot = (x: number, y: number) => { before(p, q => { for (const [u, v] of [[-5, -4], [-2, -6], [2, -6], [5, -3]]) spike(q, [x, y - 2], [u + w * 0.5, v], 4, hair); q.ellipse(x, y, 3.6, 3, hair) }); before(p, q => { q.rect(x - 3, y + 2, 6, 3, cord); q.rect(x - 3, y + 3, 6, 1, gold) }) }
    const tassel = (q: Pixels, x: number, y: number, l: number) => { q.line(x, y, x + w, y + l, cord); q.rect(x + w - 1, y + l, 3, 2, gold); q.rect(x + w - 1, y + l + 2, 3, 5, cord) }
    if (side) {
      wisp([[cx - 5, 20 + d], [cx - 12, 34 + d], [cx - 16 - w, 46], [cx - 25, 54 + w * 2], [cx - 30, 51 - w * 2]], 7); wisp([[cx - 6, 36 + d], [cx - 15, 52], [cx - 18 - w, 64], [cx - 28, 68 - w * 2]], 5)
      before(p, q => { q.poly(at([-8, 38], [6, 38], [8, 54], [11, 68]), gown); q.poly([[cx - 8, 38 + d], [cx + 6, 38 + d], [cx + 8, 54 + d], [cx + 12 + w, foot - 1], [cx + 4, foot + 1], [cx - 6 + w, foot - 1], [cx - 14, foot + 1], [cx - 20 - w * 2, foot - 2], [cx - 11, 56 + d]], gown); q.poly(at([0, 38], [7, 38], [8, 54], [1, 55]), brocade) })
      const hx = cx + 17, hy = 43 + d
      before(p, q => { bar(q, [hx, hy + 1], [hx + 1, foot], 3, (x, y) => ((Math.floor(y) + Math.floor(x)) % 6 < 2 ? gold : hex('#7a2c24'))) })
      before(p, q => { q.poly(at([-7, 36], [3, 35], [9, 43], [17, 41], [17, 48], [9, 57], [-3, 56], [-9, 47]), (x, y) => ((Math.round(x - y * 0.6) + 400) % 7 < 2 ? wine : blood)); q.line(cx - 8, 48 + d, cx - 2, 55 + d, wine); q.poly(at([12, 48], [17, 47], [13, 57 + w], [9, 57]), wine) })
      before(p, q => { q.rect(hx - 3, hy - 2, 3, 6, sea); q.rect(hx - 2, hy - 2, 1, 6, hex('#8fb0e8')); q.poly([[hx, hy - 2], [hx + 3, hy - 4], [hx + 6, hy - 1], [hx + 5, hy + 3], [hx, hy + 4]], pale); q.line(hx + 2, hy - 1, hx + 5, hy, ash); q.line(hx + 2, hy + 1, hx + 5, hy + 2, ash) }); before(p, q => tassel(q, cx + 7, 51 + d, 12))
      before(p, q => { ruff(q, [cx + 1, 36 + d], [[-17, 2], [-18, -4], [-15, -9], [-10, -13]], 7) }); before(p, q => ruff(q, [cx + 1, 37 + d], [[10, -4], [9, 2]], 5))
      before(p, q => { q.poly(at([-5, 14], [5, 14], [7, 18], [8, 21], [10, 24], [7, 25], [7, 28], [5, 33], [1, 33], [-4, 28]), x => (x < cx + 1 ? ash : pale)); q.rect(cx + 4, 21 + d, 4, 2, WHITE); q.line(cx + 2, 18 + d, cx + 7, 20 + d, INK, 2); q.rect(cx + 5, 29 + d, 3, 1, hex('#7c2c34')); q.line(cx + 2, 27 + d, cx + 3, 30 + d, ash) })
      before(p, q => { q.poly(at([-7, 28], [-9, 17], [-6, 11], [0, 9], [5, 11], [8, 17], [3, 14], [1, 17], [-1, 22], [-2, 30]), hair); q.line(cx - 6, 15 + d, cx - 1, 11 + d, sheen); q.line(cx - 7, 20 + d, cx - 4, 26 + d, sheen) }); before(p, q => { q.poly(at([-1, 20], [2, 24], [0, 28], [-3, 25]), pale); q.poly(at([-1, 20], [-4, 16], [1, 22]), pale) }); knot(cx - 3, 8 + d); wisp([[cx - 1, 27 + d], [cx, 36 + d], [cx + 2 + w, 46 + d]], 2.4)
      return
    }
    wisp([[cx - e * 6, 24 + d], [cx - e * 14, 46 + d], [cx - e * 19, 56 + w], [cx - e * 27, 62 - w * 2], [cx - e * 33, 58 + w * 2]], 7); wisp([[cx - e * 8, 44 + d], [cx - e * 17, 62], [cx - e * 24 - w, 71], [cx - e * 33, 72 - w * 2]], 6)
    before(p, q => { q.poly([[cx - 10, 38 + d], [cx + 10, 38 + d], [cx + 11, 56 + d], [cx + 17 + w, foot - 1], [cx + 9, foot + 1], [cx + w * 2, foot - 1], [cx - 9, foot + 1], [cx - 17 + w, foot - 1], [cx - 11, 56 + d]], gown) })
    if (!back) { before(p, q => { q.poly(at([-8, 38], [8, 38], [9, 53], [0, 60], [-9, 53]), brocade) }); before(p, q => { q.poly(at([-10, 55], [10, 55], [10, 58], [-10, 58]), wine); q.line(cx - 10, 55 + d, cx + 9, 55 + d, gold) }); before(p, q => bar(q, [cx, 44 + d], [cx, foot], 3, (x, y) => ((Math.floor(y) + Math.floor(x)) % 6 < 2 ? gold : hex('#7a2c24')))) }
    // Great sleeves, elbows out.
    for (const u of [-1, 1]) before(p, q => {
      const k = (a: number, b: number): Pt => [cx + u * a, b + d], shade = u > 0 ? 0.84 : 1
      q.poly(back ? [k(8, 36), k(18, 37), k(24, 46), k(21, 54), k(13, 55), k(9, 48)] : [k(8, 36), k(18, 37), k(25, 46), k(22, 54), k(12, 53), k(5, 48), k(5, 42), k(11, 43)], (x, y) => lit((Math.round(x * u + y * 0.8) + 400) % 8 < 2 ? wine : blood, shade)); q.poly([k(14, 52), k(22, 53), k(20 + w * u, 62), k(15, 59)], wine)
    })
    if (!back) for (const u of [-1, 1]) before(p, q => tassel(q, cx + u * 12 - (u > 0 ? 1 : 0), 50 + d, u < 0 ? 17 : 8))
    for (const u of [-1, 1]) before(p, q => ruff(q, [cx + u * 6, 38 + d], [[u * 17, 0], [u * 18, -6], [u * 15, -11], [u * 10, -14], [u * 4, -14]], 7))
    if (back) { before(p, q => { q.poly(at([-10, 34], [10, 34], [11, 44], [0, 49], [-11, 44]), brocade); q.line(cx - 11, 44 + d, cx, 49 + d, gold); q.line(cx, 49 + d, cx + 11, 44 + d, gold) }) }
    if (!back) before(p, q => { q.poly(at([-7, 30], [7, 30], [8, 40], [-8, 40]), wine); q.poly(at([-4, 30], [4, 30], [3, 37], [0, 40], [-3, 37]), ash) })
    if (!back) before(p, q => {
      for (const u of [-1, 1]) q.poly([[cx + u * 6, 20 + d], [cx + u * 10, 17 + d], [cx + u * 9, 24 + d], [cx + u * 6, 27 + d]], u > 0 ? ash : pale)
      q.poly(at([-7, 13], [7, 13], [7, 24], [5, 30], [2, 34], [-2, 34], [-5, 30], [-7, 24]), (x, y) => (x > cx + 3 || (y > 27 + d && Math.abs(x + 0.5 - cx) > 3) ? ash : pale))
      for (const u of [-1, 1]) { const x = cx - 0.5; q.line(x + u * 6, 17 + d, x + u * 1, 21 + d, INK); q.line(x + u * 6, 18 + d, x + u * 2, 21 + d, INK); q.rect(u < 0 ? cx - 6 : cx + 2, 22 + d, 4, 2, WHITE); q.line(x + u * 5, 25 + d, x + u * 3, 25 + d, ash) }
      q.rect(cx, 23 + d, 1, 4, ash); q.rect(cx - 2, 27 + d, 4, 1, ash); q.rect(cx - 3, 30 + d, 6, 1, hex('#7c2c34')); q.rect(cx - 1, 31 + d, 2, 1, ash)
    })
    before(p, q => { if (back) { q.ellipse(cx, 21 + d, 9, 12, hair); q.poly(at([-8, 24], [8, 24], [5, 44], [2, 50 + w], [-2, 47], [-5, 46 - w]), hair); for (const u of [-4, 0, 4]) q.line(cx + u, 13 + d, cx + u, 40 + d, sheen) } else { q.poly(at([-8, 24], [-9, 15], [-6, 10], [0, 8], [6, 10], [9, 15], [8, 24], [6, 15], [3, 14], [0, 20], [-3, 14], [-6, 15]), hair); q.line(cx - 6, 12 + d, cx - 2, 9 + d, sheen); q.line(cx + 2, 10 + d, cx + 5, 12 + d, sheen) } })
    knot(cx, 8 + d); if (!back) { wisp([[cx - 8, 22 + d], [cx - 9, 32 + d], [cx - 7 + w, 46 + d]], 2.6); wisp([[cx + 8, 22 + d], [cx + 9, 32 + d], [cx + 7 + w, 45 + d]], 2.6) }
    if (!back) before(p, q => {
      for (const u of [-1, 1]) { q.rect(u < 0 ? cx - 9 : cx + 6, 41 + d, 3, 6, sea); q.rect(u < 0 ? cx - 8 : cx + 7, 41 + d, 1, 6, hex('#8fb0e8')) }
      q.poly(at([-6, 43], [6, 41], [7, 45], [3, 49], [-3, 49], [-6, 46]), ash); for (const u of [-4, -1, 2]) q.rect(cx + u, 45 + d, 2, 4, pale); q.poly(at([-7, 41], [-3, 38], [3, 38], [6, 41], [5, 44], [-1, 45], [-7, 45]), pale); for (const u of [-1, 2]) q.line(cx + u, 40 + d, cx + u + 2, 43 + d, ash); q.line(cx - 6, 46 + d, cx + 5, 45 + d, ash)
    })
  }, spark(p, view, step) {
    if (view === 'back') return
    const d = sink(step); if (view === 'side') p.rect(40, 21 + d, 4, 2, WHITE); else { p.rect(33, 22 + d, 4, 2, WHITE); p.rect(41, 22 + d, 4, 2, WHITE) }
  } },

  /** An archangel in the middle of her swing: white wings that fill the sky, a winged helm, dark steel over red, one knee drawn up, and both hands behind her head on a sword that is a yard of fire. */
  razia: { w: 120, h: 104, body: 46, flies: true, glow: 0.14, paint(p, view, step) {
    const s = legs(step), d = sink(step), a = [0, 4, 1, -4][step % 4], side = view === 'side', back = view === 'back', e = back ? -1 : 1, cx = side ? 76 : 60, at = from(cx, e, d), foot = 101
    const skin = hex('#d99a6c'), tan = hex('#a8683f'), steel = hex('#565a68'), shine = hex('#a2a8b8'), red = hex('#9c2e30'), bronze = hex('#a8783c')
    const metal: Fill = (x, y) => { const k = (Math.floor(y - d) + 400) % 6; return k === 0 ? (Math.floor(x) % 4 ? shine : steel) : k === 5 ? hex('#353844') : steel }
    const greave = (q: Pixels, k: Pt, f: Pt, toe: Pt) => { bar(q, k, f, 8, metal, 6); q.ellipse(k[0], k[1], 4.4, 4.2, shine); q.ellipse(k[0], k[1] + 1, 2.6, 2.4, steel); const m: Pt = [(k[0] + f[0]) / 2, (k[1] + f[1]) / 2]; bar(q, m, [m[0] * 0.8 + f[0] * 0.2, m[1] * 0.8 + f[1] * 0.2], 8, red); bar(q, f, toe, 5.4, steel, 1.6) }
    const crest = (q: Pixels, x: number, y: number, u: number) => { for (const [m, n] of [[1, -12], [4, -10], [6, -7]]) bar(q, [x, y], [x + u * m, y + n], 4, m === 4 ? hex('#f3e9a6') : WHITE, 1.4) }
    if (side) {
      // The painting turned about: everything streams back from her.
      fan(p, [[cx - 1, 38 + d], [cx + 9, 28 - a], [cx + 16, 12 - a * 0.6]], [[cx + 5, 46 + d], [cx + 20, 34 - a], [cx + 23, 6 - a * 0.3]], 6, 6, plume)
      fan(p, [[cx - 4, 42 + d], [cx - 16, 48 + a * 0.5], [cx - 32, 52 + a]], [[cx - 8, 84 + a], [cx - 32, 90 + a], [cx - 57, 70 + a * 1.6]], 9, 8, plume)
      fan(p, [[cx - 4, 38 + d], [cx - 20, 26 - a], [cx - 32, 8 - a * 0.5]], [[cx - 18, 54 + a * 0.3], [cx - 54, 46 - a], [cx - 67, 16 - a * 1.6], [cx - 46, 8 - a * 0.2]], 13, 8, plume)
      before(p, q => { limb(q, [[cx + 1, 60 + d], [cx + 3, 74 + d]], 9, red, 7); greave(q, [cx + 3, 76 + d], [cx - 2 + s * 2, 91 + d], [cx - 2 + s * 3, foot]) })
      before(p, q => { q.poly(at([-5, 36], [6, 36], [9, 42], [5, 47], [4, 53], [-5, 53], [-6, 46]), red); q.poly(at([-6, 35], [6, 35], [10, 42], [6, 47], [-5, 46]), metal); q.line(cx - 5, 46 + d, cx + 6, 47 + d, bronze) })
      before(p, q => { limb(q, [[cx + 1, 59 + d], [cx + 16, 62 + d - s]], 10, red, 8); greave(q, [cx + 18, 62 + d - s], [cx + 9 + s, 77 + d], [cx + 2 + s * 2, 81 + d]) })
      before(p, q => { q.poly(at([-7, 51], [7, 51], [10, 60], [3, 64], [-5, 63], [-9, 60]), metal); for (const u of [-5, 0, 5]) q.rect(cx + u, 59 + d, 2, 2, bronze); q.line(cx - 7, 52 + d, cx + 6, 52 + d, bronze, 2) })
      before(p, q => { q.poly(at([-4, 20], [5, 20], [6, 24], [8, 27], [6, 28], [5, 32], [1, 34], [1, 37], [-4, 37]), x => (x < cx ? tan : skin)); q.rect(cx + 3, 24 + d, 2, 2, INK); q.line(cx + 2, 23 + d, cx + 5, 23 + d, hex('#3a2020')); q.rect(cx + 4, 30 + d, 2, 1, hex('#8c2c30')) })
      before(p, q => { q.poly(at([-6, 31], [-8, 22], [-5, 16], [1, 14], [6, 17], [7, 22], [2, 21], [1, 27], [-2, 32]), metal); q.line(cx + 2, 21 + d, cx + 7, 22 + d, bronze); q.ellipse(cx + 5, 18.5 + d, 1.6, 1.8, red) }); before(p, q => crest(q, cx - 2, 20 + d, -1))
      before(p, q => { limb(q, [[cx - 2, 38 + d], [cx - 2, 27 + d]], 6, skin); q.ellipse(cx - 2, 38 + d, 4.6, 4, metal); limb(q, [[cx - 2, 27 + d], [cx - 9, 17 + d]], 6, metal); q.line(cx - 6, 24 + d, cx - 2, 20 + d, red, 2) }); before(p, q => { q.ellipse(cx - 10, 15 + d, 3.4, 3.4, skin); q.rect(cx - 15, 10 + d, 2, 11, bronze); q.rect(cx - 13, 14 + d, 2, 3, steel) })
      return
    }
    // Two pairs of wings, the upper flung up and the lower swept down.
    const wings = () => { for (const u of [-1, 1]) { const k = (x: number, y: number): Pt => [cx + u * x, y]; fan(p, [k(3, 42 + d), k(14, 48 + a * 0.4), k(26, 50 + a)], [k(6, 84 + a), k(26, 92 + a), k(46, 70 + a * 1.6)], 8, 8, plume); fan(p, [k(3, 40 + d), k(18, 28 - a), k(30, 10 - a * 0.5)], [k(16, 56 + a * 0.3), k(50, 50 - a), k(57, 18 - a * 1.4), k(40, 7 - a * 0.2)], 12, 8, plume) } }
    if (!back) wings()
    const arms = () => { const k = (x: number, y: number): Pt => [cx + e * x, y + d]; before(p, q => { limb(q, [k(-7, 37), k(-14, 27), k(-6, 17)], 6, skin); bar(q, k(-14, 26), k(-6, 17), 7, metal); q.line(k(-13, 22)[0], 22 + d, k(-9, 24)[0], 24 + d, red, 2) }); before(p, q => { limb(q, [k(7, 37), k(16, 28), k(12, 17)], 6, skin); bar(q, k(16, 27), k(12, 17), 7, metal); q.line(k(12, 22)[0], 22 + d, k(17, 22)[0], 22 + d, red, 2) }); before(p, q => { q.ellipse(cx + e * 12, 14 + d, 3.6, 3.4, skin); q.rect(cx + e * 17 - 1, 9 + d, 2, 11, bronze); q.rect(cx + e * 15 - 1, 13 + d, 2, 3, steel) }) }
    if (!back) arms()
    // One leg hangs, one is drawn up.
    const long = () => before(p, q => { limb(q, [[cx - e * 4, 60 + d], [cx - e * 4, 74 + d]], 9, red, 7); greave(q, [cx - e * 4, 76 + d], [cx - e * 3 + s, 91 + d], [cx - e * 3 + s * 2, foot]) })
    const bent = () => before(p, q => { greave(q, [cx + e * 9, 69 + d - s], [cx + e * 5 + s, 84 + d], [cx + e * 3 + s * 2, 91 + d]); if (!back) { limb(q, [[cx + 5, 59 + d], [cx + 9, 67 + d - s]], 10, red, 9); q.ellipse(cx + 9, 69 + d - s, 5, 4.6, shine); q.ellipse(cx + 9, 70 + d - s, 3, 2.8, steel) } else limb(q, [[cx - 5, 59 + d], [cx - 9, 66 + d]], 9, red, 7) })
    if (back) { bent(); long() } else { long(); bent() }
    before(p, q => { q.poly(at([-8, 36], [8, 36], [7, 46], [6, 53], [-6, 53], [-7, 46]), red); q.poly(at([-9, 35], [9, 35], [9, 43], [5, 47], [-5, 47], [-9, 43]), metal); if (!back) { q.line(cx, 37 + d, cx, 46 + d, hex('#353844')); q.line(cx - 8, 44 + d, cx - 1, 47 + d, bronze); q.line(cx + 7, 44 + d, cx, 47 + d, bronze); q.poly(at([-4, 34], [4, 34], [0, 39]), red) } })
    before(p, q => { q.poly(at([-7, 51], [7, 51], [11, 60], [5, 64], [0, 61], [-5, 64], [-11, 60]), metal); q.rect(cx - 7, 51 + d, 14, 2, bronze); for (const u of [-8, -3, 2, 7]) q.rect(cx + u, 58 + d, 2, 2, bronze) })
    for (const u of [-1, 1]) before(p, q => { q.ellipse(cx + u * 8.5, 37 + d, 4.6, 4.2, metal); q.line(cx + u * 12, 38 + d, cx + u * 6, 41 + d, bronze) })
    if (back) wings()
    before(p, q => { if (back) { q.rect(cx - 3, 30 + d, 6, 5, tan); return } q.rect(cx - 3, 31 + d, 6, 5, tan); q.poly(at([-6, 18], [6, 18], [6, 26], [4, 31], [1, 34], [-1, 34], [-4, 31], [-6, 26]), x => (x > cx + 2 ? tan : skin)); for (const u of [-1, 1]) { const x = u < 0 ? cx - 5 : cx + 2; q.rect(x, 24 + d, 3, 1, hex('#3a2020')); q.rect(x, 25 + d, 3, 2, WHITE); q.rect(x + 1, 25 + d, 1, 2, INK) } q.rect(cx, 27 + d, 1, 2, tan); q.rect(cx - 1, 31 + d, 3, 1, hex('#8c2c30')) })
    before(p, q => { if (back) q.poly(at([-7, 31], [-8, 20], [-4, 14], [4, 14], [8, 20], [7, 31], [0, 33]), metal); else { q.poly(at([-7, 30], [-8, 20], [-5, 15], [0, 13], [5, 15], [8, 20], [8, 29], [6, 25], [6, 21], [0, 23], [-6, 21], [-6, 25]), metal); q.line(cx - 6, 21 + d, cx - 1, 23 + d, bronze); q.line(cx + 5, 21 + d, cx, 23 + d, bronze); q.ellipse(cx, 18 + d, 2.2, 2.4, red); q.rect(cx - 1, 17 + d, 1, 1, EMBER) } })
    for (const u of [-1, 1]) before(p, q => crest(q, cx + u * 7, 21 + d, u)); if (back) arms()
  }, spark(p, view, step) {
    // The sword, which has no steel in it.
    const d = sink(step), side = view === 'side', dir = view === 'front' ? 1 : -1, x = side ? 60 : 60 + dir * 19, y = 15 + d, long = side ? 54 : 38
    const at = (t: number, v: number, w: number, h: number, f: RGB) => p.rect(Math.round(x + dir * t) - (dir < 0 ? w - 1 : 0), Math.round(y + v), w, h, f)
    for (let t = 3; t < long; t++) { const k = Math.min(t / long, (long - t) * 0.16), up = 2 + k * 9 * (0.55 + 0.45 * Math.sin(t * 0.8 + step * 1.57)), dn = 1.5 + k * 8 * (0.5 + 0.5 * Math.sin(t * 0.6 - step * 1.57 + 2)); at(t, -up, 1, up + dn, hex('#e2501e')); at(t, -up * 0.66, 1, (up + dn) * 0.66, EMBER) }
    for (let t = 0; t < long - 3; t++) { at(t, -1, 1, 3, FLAME); at(t, 0, 1, 1, hex('#fffbe0')) }
    for (let i = 0; i < 5; i++) { const t = long * (0.55 + i * 0.1), v = (i * 5 + step * 3) % 12; at(t, i % 2 ? -7 - v * 0.4 : 7 + v, 2, 2, i % 3 ? EMBER : FLAME) }
  } },
} satisfies Record<string, Beast>
