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
/** A rope, horn or tail along a curve, from one thickness to another; `f` may band it along its length. */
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
/** The same number for the same question, as good as chance. */
const chance = (i: number) => { const v = Math.sin(i * 127.1 + 3.7) * 43758.5453; return v - Math.floor(v) }
/** The cold violet flame that is left in Ashling: a tongue along a curve, pale at its heart. */
const violet = (p: Pixels, at: Pt[], wide: number, heart = 1) => { for (const [f, k, n] of [[hex('#7a2f8c'), 1, 1], [hex('#cf5fc4'), 0.66, 0.86], [hex('#fbdcf8'), 0.34 * heart, 0.62]] as [RGB, number, number][]) { const c = curve(at), m = c.length * n; c.forEach(([x, y], i) => { if (i < m) { const r = (wide / 2) * k * (1 - i / m) ** 0.7; if (r > 0.35) p.ellipse(x, y, Math.max(0.6, r), Math.max(0.6, r), f) } }) } }
/** A dead stick of wood, pale along its upper edge and dark along its lower. */
const stick = (q: Pixels, a: Pt, b: Pt, wide: number, f: RGB, end = wide * 0.6) => { bar(q, [a[0], a[1] + 1], [b[0], b[1] + 1], wide + 1, hex('#17120f'), end + 0.6); bar(q, a, b, wide, f, end); q.line(a[0], a[1] - wide * 0.3, b[0], b[1] - end * 0.3, lit(f, 1.25)) }

/** Eventide. */
export const EVENTIDE = {
  /** A small kithkin with great blank shining eyes under black tousled hair, a shaggy black fur about the shoulders, a leaf-shaped sword and a round golden shield; and behind stands what will become of him, a blue giant like a ghost with the same eyes, holding the green sword. */
  figureOfDestiny: { w: 100, h: 88, body: 43, glow: 0.12, paint(p, view, step) {
    const s = legs(step), d = sink(step), foot = 86, back = view === 'back', side = view === 'side', w = [0, 1, 0, -1][step % 4], a = (step * Math.PI) / 2, e = back ? -1 : 1, cx = 50, X = (u: number) => cx + e * u
    const ghost = hex('#587089'), pale = hex('#9cb9ca'), deep = hex('#31445c'), skin = hex('#b9805a'), warm = hex('#dca67c'), dusk = hex('#7e5038'), black = hex('#211b20'), tuft = hex('#4b3d3c'), garb = hex('#2b332f'), jade = hex('#4f9a6e'), gold = hex('#c99a4a'), glint = hex('#f0d086'), rust = hex('#7c5424'), eye = hex('#f4fbff')
    const leaf = (q: Pixels, x: number, y: number, long: number, half: number, tilt: number, f: Fill) => q.poly(([[-0.5, 0], [-0.62, 0.2], [-1, 0.55], [-0.95, 0.75], [-0.5, 0.92], [0.1, 1], [0.55, 0.85], [0.85, 0.62], [0.8, 0.4], [0.5, 0.16], [0.5, 0]] as Pt[]).map(([u, v]) => [x + u * half + tilt * v, y - v * long]), f)
    // The sword that is waiting for him.
    const great = (x: number, y: number) => before(p, q => {
      leaf(q, x, y, 43, 8, -e * 5, (u, v) => { const t = u - x + e * 5 * ((y - v) / 43), k = (y - v) / 43; return t > 4.5 ? hex('#1d3336') : t < -4.5 ? hex('#a6e88a') : mix(hex('#3f6a5c'), hex('#5ccf52'), Math.min(1, k * 1.3)) })
      const m = x - e * 2.4, n = y - 22; q.ellipse(m, n, 4.2, 11, hex('#173a2c')); q.ellipse(m, n, 3.2, 9.6, hex('#3f9a54')); q.ellipse(m, n - 5, 1.6, 3, hex('#173a2c')); q.ellipse(m, n + 5, 1.6, 3, hex('#173a2c')); q.ellipse(m, n, 2, 2, hex('#c9f7a4')); for (const u of [-1, 1]) { q.line(m, n, m + u * 3, n - 4, hex('#c9f7a4')); q.line(m, n, m + u * 3, n + 3, hex('#c9f7a4')) }
      q.poly([[x - 9, y - 2], [x - 3, y + 1], [x + 3, y + 1], [x + 9, y - 2], [x + 6, y + 4], [x - 6, y + 4]], hex('#46586a')); q.rect(x - 2, y + 3, 4, 14, deep); q.ellipse(x, y + 18, 3, 2.6, hex('#46586a'))
    })
    const fist = (x: number, y: number) => before(p, q => { q.ellipse(x, y, 5.4, 4.6, round(x, y, 5, 5, pale, ghost, deep)); for (const v of [-2, 0, 2]) q.rect(x - 3, y + v, 6, 1, deep) })
    // He thins out into the air from the chest down.
    const bust = (x: number, y: number, l: number, r: number) => before(p, q => {
      const at: Pt[] = [[x - 8, y], [x + 8, y], [r - 3, y + 5], [r, y + 13]], n = 7; for (let i = 0; i <= n; i++) { const u = r - ((r - l) * i) / n; at.push([u, y + 27 + (i % 2 ? 9 : 0) + Math.sin(a + i * 2) * 2]) } at.push([l, y + 13], [l + 3, y + 5])
      q.poly(at, (u, v) => { const k = (u - l) / (r - l); const m = k + (v - y) * 0.008 + Math.sin(v * 0.35 + k * 9) * 0.05; const z = v + Math.sin(u * 0.4 + a) * 1.6; return z > y + 30 ? hex('#a9c6d6') : z > y + 25 ? hex('#7f9db4') : m < 0.22 ? pale : m > 0.8 ? deep : Math.abs(k - 0.5) < 0.05 && v > y + 6 ? deep : ghost })
      if (!back) for (const [u, v] of [[l + 7, y + 10], [l + 15, y + 16], [l + 6, y + 20], [x + 6, y + 9]]) { q.ellipse(u, v, 4, 4, hex('#b9d0dc')); q.ellipse(u, v, 3, 3, deep); q.ellipse(u, v, 1.6, 1.6, hex('#b9d0dc')) }
      else { q.rect(x - 1, y + 4, 2, 22, deep); for (const v of [8, 14, 20]) q.line(x - 9, y + v - 2, x + 8, y + v - 2, deep) }
    })
    const giant = (x: number, y: number) => before(p, q => {
      q.ellipse(x, y, 12, 14, round(x, y, 12, 14, pale, ghost, deep))
      if (back) { q.ellipse(x - 12, y + 2, 2, 4, ghost); q.ellipse(x + 12, y + 2, 2, 4, deep); q.line(x - 5, y + 7, x + 5, y + 7, deep); q.line(x - 4, y + 10, x + 5, y + 10, deep); return }
      if (side) { q.poly([[x + 10, y], [x + 15, y + 5], [x + 14, y + 7], [x + 8, y + 7]], ghost); q.poly([[x + 4, y + 7], [x + 12, y + 7], [x + 13, y + 9], [x + 11, y + 10], [x + 12, y + 12], [x + 6, y + 14]], ghost); q.ellipse(x + 6, y - 2, 4.8, 4.8, deep); q.ellipse(x + 6.5, y - 2, 3.8, 3.8, eye); q.rect(x + 5, y + 8, 7, 1, deep); q.line(x + 1, y - 9, x + 9, y - 7, deep, 1); q.ellipse(x - 4, y + 1, 2.4, 4, pale); q.rect(x - 4, y, 1, 3, deep); return }
      for (const u of [-1, 1]) { q.ellipse(x + u * 5.5, y - 2, 5, 5, deep); q.ellipse(x + u * 5.5, y - 2, 4, 4, eye); q.line(x + u * 11, y - 9, x + u * 2, y - 7, deep, 1); q.ellipse(x + u * 12, y + 1, 1.8, 4, u < 0 ? pale : deep); q.line(x + u * 4, y + 4, x + u * 7, y + 8, deep) }
      q.ellipse(x, y + 4, 3.2, 2.4, pale); q.rect(x - 3, y + 6, 2, 1, deep); q.rect(x + 1, y + 6, 2, 1, deep); q.rect(x - 4, y + 9, 8, 1, deep); q.rect(x - 5, y + 10, 1, 1, deep); q.rect(x + 4, y + 10, 1, 1, deep)
    })
    const shag = (q: Pixels, x: number, y: number, half: number, long: number) => { for (let r = 0; r < 3; r++) for (let i = 0; i < 9; i++) { const u = (i - 4 + (r % 2) * 0.5) / 4.5, x0 = x + u * half, y0 = y + r * long * 0.26 + u * u * 4; q.poly([[x0 - 3, y0], [x0 + 3, y0], [x0 + u * 4 + w * 0.6, y0 + long * (0.48 + chance(i + r * 9) * 0.25)]], (i + r) % 3 === 0 ? tuft : (i + r) % 3 === 1 ? black : hex('#362b2c')) } q.ellipse(x, y + 1, half * 0.75, 4, hex('#362b2c')) }
    const sword = (x: number, y: number, tilt = e * 3) => before(p, q => { leaf(q, x, y - 3, 28, 4.6, tilt, (u, v) => { const t = u - x - tilt * ((y - v) / 28); return t > 1.2 ? hex('#6d6a62') : t < -1.8 ? WHITE : hex('#c2c0b0') }); q.poly([[x - 7, y - 4], [x + 6, y - 3], [x + 7, y - 6], [x + 7, y - 1], [x - 6, y - 1], [x - 8, y - 1]], hex('#8b8578')); q.rect(x - 1, y - 1, 3, 10, hex('#5a3a26')); q.ellipse(x + 0.5, y + 9, 2, 1.8, hex('#8b8578')); q.ellipse(x + 0.5, y + 3, 4, 3.6, round(x, y + 3, 4, 4, warm, skin, dusk)); for (const v of [1, 3, 5]) q.rect(x - 2, y + v, 4, 1, dusk) })
    const shield = (x: number, y: number, rx: number, ry: number) => before(p, q => {
      q.ellipse(x, y, rx, ry, round(x, y, rx, ry, glint, gold, rust)); q.ellipse(x, y, rx - 1.6, ry - 1.6, round(x, y, rx, ry, gold, hex('#b98a3e'), hex('#94682c')))
      if (back) { q.rect(x - 1, y - ry + 3, 2, ry * 2 - 6, rust); q.rect(x - rx + 3, y - 1, rx * 2 - 6, 2, rust); return }
      const k = rx / 14; q.poly([[x, y - ry + 1], [x + 7 * k, y - 3], [x + 7 * k, y + 3], [x, y + ry - 1], [x - 7 * k, y + 3], [x - 7 * k, y - 3]], rust); q.poly([[x, y - ry + 3], [x + 5.6 * k, y - 3], [x + 5.6 * k, y + 3], [x, y + ry - 3], [x - 5.6 * k, y + 3], [x - 5.6 * k, y - 3]], gold)
      for (const u of [-1, 1]) { q.ellipse(x, y + u * 5.5, 3.4 * k, 3.6, rust); q.ellipse(x, y + u * 5.5, 2 * k, 2.2, glint); for (const v of [-4, 0, 4]) q.line(x, y, x + u * 6.4 * k, y + v, glint) } q.ellipse(x, y, 2.6 * k, 2, WHITE)
    })
    const boots = (q: Pixels, x: number, lift: number, f: number, toe = 0) => { q.rect(x - 4, 73 + d, 8, 11 - d - lift, lit(hex('#3a3230'), f)); q.rect(x - 5 + toe, foot - 4 - lift, 10, 4, lit(hex('#5a4434'), f)) }
    // Hair that has never been combed: tufts every way, over a brow left clear for the eyes.
    const mop = (q: Pixels, x: number, y: number, fringe = true) => { q.ellipse(x, y - 7, 10.5, 5, black); [[-13, -6, -15, -1], [-11, -9, -16, -10], [-7, -10, -11, -17], [-3, -11, -5, -15], [1, -11, 3, -19], [5, -11, 8, -15], [8, -9, 14, -14], [11, -7, 16, -6], [12, -5, 14, 1]].forEach(([u, v, m, n], i) => q.poly([[x + u * 0.8 - 3, y + v + 4], [x + u * 0.8 + 3, y + v + 4], [x + m + w * 0.5, y + n]], i % 3 === 1 ? tuft : black)); if (fringe) for (const [u, v] of [[-8, -4], [-4, -3], [0, -5], [4, -2], [8, -4]]) q.poly([[x + u - 2.5, y - 8], [x + u + 2.5, y - 8], [x + u + 1, y + v - 1]], black) }
    if (side) {
      const x = 52, hx = 55, hy = 49 + d, g = 21 + w
      great(83, 46 + w); before(p, q => limb(q, [[40, g + 24], [60, g + 30], [82, 52 + w]], 11, round(60, g + 26, 20, 9, pale, ghost, deep), 8)); fist(83, 54 + w); bust(27, g + 12, 8, 48); giant(31, g)
      shield(x + 17, 69 + d - s * 0.5, 6.5, 13)
      before(p, q => boots(q, x + 1 + s * 5, s > 0 ? 2 : 0, 0.7, 2)); before(p, q => boots(q, x - 1 - s * 5, s < 0 ? 2 : 0, 1, 2))
      before(p, q => { q.poly([[x - 8, 58 + d], [x + 8, 58 + d], [x + 9, 77 + d], [x - 10, 77 + d]], slab(garb, x - 9, 18)); for (const v of [64, 69, 74]) q.rect(x + 5, v + d, 2, 2, jade) }); before(p, q => shag(q, x - 2, 57 + d, 11, 17))
      before(p, q => { q.ellipse(hx, hy, 10, 10, round(hx, hy, 10, 10, warm, skin, dusk)); q.poly([[hx + 8, hy], [hx + 13, hy + 3], [hx + 8, hy + 5]], skin); q.ellipse(hx + 5, hy + 1, 4.2, 4, dusk); q.ellipse(hx + 5.5, hy + 1, 3.4, 3.2, eye); q.rect(hx + 5, hy + 7, 4, 1, dusk); q.ellipse(hx - 4, hy + 2, 2.4, 3, warm); q.rect(hx - 4, hy + 2, 1, 2, dusk) })
      before(p, q => { q.ellipse(hx - 6, hy - 2, 5, 7, black); mop(q, hx - 2, hy, false); for (const [u, v] of [[1, -4], [5, -5]]) q.poly([[hx + u - 3, hy - 8], [hx + u + 2, hy - 8], [hx + u + 1, hy + v]], black) })
      sword(x - 1 + s * 3, 73 + d, -13); return
    }
    const gx = X(-20), g = 21 + w, lo = back ? X(6) : X(-44), hi = back ? X(-44) : X(6)
    great(X(36), 46 + w); before(p, q => limb(q, [[X(0), g + 23], [X(20), g + 29], [X(35), 52 + w]], 12, round(X(18), g + 26, 22, 9, pale, ghost, deep), 9)); fist(X(36), 54 + w); bust(gx, g + 12, lo, hi); giant(gx, g)
    const x = X(1), hy = 49 + d
    for (const u of [-1, 1]) before(p, q => boots(q, x + u * 5.5, u * s > 0 ? 3 : 0, u > 0 ? 0.82 : 1, u))
    if (back) { shield(X(18), 69 + d + s, 13, 13); sword(X(-17), 71 + d - s) }
    before(p, q => { q.poly([[x - 10, 58 + d], [x + 10, 58 + d], [x + 11, 77 + d], [x - 11, 77 + d]], slab(garb, x - 11, 22)); if (!back) { for (const [u, v] of [[-7, 66], [-6, 72], [6, 66]]) { q.ellipse(x + u, v + d, 2, 2, jade); q.rect(x + u, v + d, 1, 1, INK) } q.line(x - 2, 60 + d, x + 1, 64 + d, hex('#b8a78c')); q.line(x + 2, 60 + d, x - 1, 64 + d, hex('#b8a78c')); q.line(x, 64 + d, x + 1 + w, 74 + d, hex('#b8a78c')); q.rect(x - 11, 75 + d, 22, 2, hex('#4a3a30')) } })
    before(p, q => { if (back) shag(q, x, 58 + d, 15, 20); else for (const u of [-1, 1]) shag(q, x + u * 13, 57 + d, 7, 19) })
    before(p, q => { q.ellipse(x, hy, 11, 10.5, round(x, hy, 11, 11, warm, skin, dusk)); for (const u of [-1, 1]) q.ellipse(x + u * 11, hy + 1, 2, 3.4, u < 0 ? warm : dusk); if (back) return
      for (const u of [-1, 1]) { q.ellipse(x + u * 5, hy + 1.5, 4.7, 4.3, dusk); q.ellipse(x + u * 5, hy + 1.5, 3.8, 3.5, eye) } q.ellipse(x, hy + 4.5, 2.6, 1.8, warm); q.rect(x - 2, hy + 6, 4, 1, dusk); q.rect(x - 3, hy + 8, 6, 1, dusk) })
    before(p, q => { if (back) q.ellipse(x, hy, 11.5, 10, black); mop(q, x, hy) })
    if (!back) { shield(X(18), 69 + d + s, 13, 13); sword(X(-17), 71 + d - s) }
  } },
  /** A woman of charred black rock in full lunge, cracked through with embers, violet fire where her hair and her heart were and in both her long-clawed hands, rings of bone on her wrists, and a skirt of black shards flying behind. */
  ashlingTheExtinguisher: { w: 108, h: 86, body: 43, glow: 0.22, paint(p, view, step) {
    const s = legs(step), d = sink(step), foot = 84, back = view === 'back', side = view === 'side', a = (step * Math.PI) / 2, e = back ? -1 : 1, cx = 54, X = (u: number) => cx + e * u, w = [0, 1.5, 0, -1.5][step % 4]
    const coal = hex('#2c2933'), ash = hex('#565266'), pit = hex('#15121a'), ember = hex('#d9802e'), bone = hex('#d9cfc0'), rag = hex('#1c1920'), hem = hex('#3b3542'), pink = hex('#cf5fc4'), white = hex('#fbdcf8')
    const char = (x: number, y: number, rx: number, ry: number, t = 1): Fill => (u, v) => { const n = (Math.round(u) * 7 + Math.round(v) * 11 + Math.floor(v / 3) * 5 + 400) % 29; return n === 0 || n === 7 ? lit(ember, t) : lit(round(x, y, rx, ry, ash, coal, pit)(u, v), t) }
    const shards = (at: Pt[], root: Pt) => before(p, q => at.forEach(([x, y], i) => { const k = Math.sin(a + i * 1.7) * 2, x1 = x + k, y1 = y + Math.cos(a + i * 1.3) * 1.5, mx = (root[0] + x1) / 2, my = (root[1] + y1) / 2 - 3; q.poly([[root[0] - 2, root[1] - 2], [mx, my - 2], [x1, y1], [mx, my + 4], [root[0] + 2, root[1] + 3]], i % 3 === 1 ? hem : rag) }))
    // A hand of hooks with the fire held among them.
    const claw = (x: number, y: number, dx: number, t = 1) => {
      const hook = (q: Pixels, n: number, at: Pt[]) => rope(q, at.map(([u, v], i) => [x + dx * u, y + v + (i === 2 ? w * 0.5 * n : 0)] as Pt), 4.2, 0.8, k => lit(k < 0.25 ? coal : k < 0.7 ? ash : hex('#85809a'), t))
      before(p, q => { violet(q, [[x - dx, y + 1], [x + dx * 4, y - 5], [x + dx * 1, y - 13 - w], [x - dx * 5, y - 18 + w]], 13); violet(q, [[x + dx * 3, y], [x + dx * 7, y - 6], [x + dx * 6, y - 13 + w]], 8) })
      before(p, q => { hook(q, 1, [[1, -2], [10, -3], [14, -11]]); hook(q, -1, [[1, 2], [11, 5], [16, -1]]); hook(q, 1, [[0, 3], [6, 12], [13, 10]]); q.ellipse(x, y, 4, 4, lit(coal, t)); q.ellipse(x + dx * 0.5, y - 0.5, 2.2, 1.6, pink); q.rect(x - 0.5, y - 1, 2, 1, white) })
    }
    const arm = (at: Pt[], t = 1) => { before(p, q => limb(q, at, 7.5, char(at[1][0], at[1][1], 9, 8, t), 5.5)); const [m, h] = [at[1], at[2]]; before(p, q => { for (const k of [0.62, 0.8]) { const x = m[0] + (h[0] - m[0]) * k, y = m[1] + (h[1] - m[1]) * k, l = Math.hypot(h[0] - m[0], h[1] - m[1]), nx = -(h[1] - m[1]) / l, ny = (h[0] - m[0]) / l; bar(q, [x - nx * 4.5, y - ny * 4.5], [x + nx * 4.5, y + ny * 4.5], 2.4, lit(bone, t)) } }) }
    const leg = (at: Pt[], dir: number, t = 1) => { before(p, q => { limb(q, at, 10.5, char(at[1][0], at[1][1], 9, 14, t), 6); const [x, y] = at[2]; q.poly([[x - 3 * dir, y - 2], [x + 3 * dir, y - 2], [x + 9 * dir, y + 3], [x - 4 * dir, y + 3]], lit(coal, t)); q.rect(x + (dir > 0 ? 5 : -7), y + 1, 2, 2, lit(ash, t)) }); const k = at[1]; before(p, q => violet(q, [[k[0] + 2, k[1] + 3], [k[0] - 1, k[1] - 2], [k[0] - 4, k[1] - 8 - w]], 6)) }
    const blaze = (at: Pt[][], wide: number) => before(p, q => at.forEach((c, i) => violet(q, c.map(([x, y], j) => [x + Math.sin(a + i * 1.6 + j) * j * 0.8, y + Math.cos(a + i * 1.6 + j) * j * 0.7] as Pt), wide - (i % 3) * 1.5)))
    if (side) {
      const x = 54, hx = 71, hy = 25 + d
      arm([[x + 7, 37 + d], [x + 15, 49 + d + s], [x + 29, 43 + d + s]], 0.72); claw(x + 32, 42 + d + s, 1, 0.8)
      leg([[x - 1, 57 + d], [x + 10 - s * 8, 65 + d], [x + 2 - s * 17, foot - 3 - (s < 0 ? 2 : 0)]], 1, 0.68)
      shards([[8, 50], [4, 59], [10, 68], [18, 76], [28, 81]], [x - 4, 57 + d])
      leg([[x - 3, 57 + d], [x + 9 + s * 8, 64 + d], [x - 1 + s * 17, foot - 3 - (s > 0 ? 2 : 0)]], 1)
      shards([[22, 60], [32, 72], [43, 75], [x + 6, 74]], [x - 2, 57 + d])
      before(p, q => { q.poly([[x - 7, 58 + d], [x - 5, 48 + d], [x - 1, 36 + d], [x + 7, 32 + d], [x + 14, 36 + d], [x + 14, 43 + d], [x + 7, 49 + d], [x + 5, 58 + d]], char(x + 3, 45 + d, 11, 15)); q.poly([[x + 2, 38 + d], [x + 14, 36 + d], [x + 15, 42 + d], [x + 4, 45 + d]], rag) })
      before(p, q => { violet(q, [[x + 3, 55 + d], [x - 1, 50 + d], [x + 2, 43 + d]], 8); violet(q, [[x - 4, 55 + d], [x - 8, 50 + d], [x - 12, 47 + d + w]], 7) })
      shards([[30, 34], [28, 41], [34, 46]], [x + 3, 40 + d])
      blaze([[[hx - 3, hy - 4], [hx - 14, hy - 12], [hx - 27, hy - 14], [hx - 40, hy - 21]], [[hx - 5, hy + 2], [hx - 16, hy - 1], [hx - 27, hy + 1], [hx - 36, hy - 5]], [[hx, hy - 7], [hx - 9, hy - 16], [hx - 20, hy - 21]], [[hx - 5, hy + 6], [hx - 14, hy + 8], [hx - 23, hy + 8]], [[hx - 1, hy - 5], [hx - 13, hy - 6], [hx - 26, hy - 7], [hx - 34, hy - 13]]], 13)
      before(p, q => { bar(q, [x + 10, 36 + d], [hx - 2, hy + 6], 7, coal); q.poly([[hx - 7, hy - 6], [hx, hy - 9], [hx + 7, hy - 6], [hx + 8, hy - 1], [hx + 10, hy + 3], [hx + 7, hy + 4], [hx + 8, hy + 6], [hx + 5, hy + 10], [hx, hy + 8], [hx - 6, hy + 4]], char(hx + 1, hy, 10, 10)); q.poly([[hx + 2, hy - 2], [hx + 8, hy], [hx + 7, hy + 2], [hx + 3, hy + 1]], white); q.line(hx, hy - 4, hx + 8, hy - 1, pit); q.rect(hx + 5, hy + 6, 3, 1, pink) })
      before(p, q => violet(q, [[hx - 3, hy + 4], [hx - 6, hy - 2], [hx - 11, hy - 8 + w]], 7))
      arm([[x + 3, 37 + d], [x - 12, 40 + d - s], [x - 29, 32 + d - s]]); claw(x - 31, 31 + d - s, -1); return
    }
    const hx = X(3), hy = 24 + d, hip = 57 + d
    const torso = () => { before(p, q => { q.poly([[cx - 11, 36 + d], [cx - 5, 33 + d], [cx + 5, 33 + d], [cx + 11, 36 + d], [cx + 9, 44 + d], [cx + 6, 50 + d], [cx + 8, 59 + d], [cx - 8, 59 + d], [cx - 6, 50 + d], [cx - 9, 44 + d]], char(cx, 46 + d, 12, 14)); q.poly([[cx - 11, 37 + d], [cx + 11, 37 + d], [cx + 9, 45 + d], [cx, 46 + d], [cx - 9, 45 + d]], rag); if (!back) { q.line(cx - 7, 44 + d, cx - 2, 44 + d, ash); q.line(cx + 2, 44 + d, cx + 7, 44 + d, hem) } else q.rect(cx - 1, 38 + d, 1, 20, pit) }); before(p, q => { violet(q, [[X(-2), 57 + d], [X(-5), 51 + d], [X(-4), 45 + d]], 9); violet(q, [[X(4), 56 + d], [X(7), 50 + d], [X(11), 46 + d + w]], 6); if (!back) violet(q, [[cx, 41 + d], [cx + 1, 37 + d], [hx - 2, 31 + d]], 5) }) }
    const head = () => { before(p, q => { q.rect(cx - 2 + e, 29 + d, 5, 6, coal); q.poly([[hx - 8, hy - 5], [hx - 4, hy - 9], [hx + 4, hy - 9], [hx + 8, hy - 5], [hx + 8, hy + 2], [hx + 4, hy + 8], [hx, hy + 10], [hx - 4, hy + 8], [hx - 8, hy + 2]], round(hx, hy, 9, 10, ash, coal, pit)); q.rect(hx - 5, hy - 6, 1, 3, ember); q.rect(hx + 5, hy + 4, 1, 2, ember); if (back) return; for (const u of [-1, 1]) { q.poly([[hx + u * 1, hy + 2], [hx + u * 7.5, hy - 3], [hx + u * 7, hy + 1], [hx + u * 3, hy + 3.5]], white); q.line(hx + u * 1, hy, hx + u * 7, hy - 4, pit) } q.rect(hx - 2, hy + 6, 4, 1, pink) }) }
    const hair = () => blaze([[[hx - e * 3, hy - 4], [hx - e * 13, hy - 9], [hx - e * 20, hy - 16], [hx - e * 31, hy - 18]], [[hx + e * 4, hy - 5], [hx + e * 3, hy - 13], [hx - e * 5, hy - 20]], [[hx - e * 5, hy], [hx - e * 14, hy], [hx - e * 21, hy - 5], [hx - e * 29, hy - 7]], [[hx, hy - 6], [hx - e * 5, hy - 14], [hx - e * 15, hy - 20]], [[hx + e * 6, hy - 3], [hx + e * 9, hy - 10], [hx + e * 5, hy - 17]]], 13)
    const arms = () => { arm([[X(-10), 38 + d], [X(-23), 38 + d + s], [X(-33), 31 + d + s]]); claw(X(-35), 30 + d + s, -e); arm([[X(10), 38 + d], [X(19), 51 + d - s], [X(33), 45 + d - s]], 0.92); claw(X(35), 43 + d - s, e) }
    const tails = () => { shards([[X(-46), 54], [X(-48), 63], [X(-41), 70], [X(-34), 77], [X(26), 66], [X(23), 74]], [X(-2), 57 + d]) }
    const stance = () => { leg([[cx - e * 4, hip], [X(-14), 67 + d - (s > 0 ? 2 : 0)], [X(-20), foot - 3 - (s > 0 ? 4 : 0)]], -e, 0.85); leg([[cx + e * 4, hip], [X(15), 65 + d - (s < 0 ? 2 : 0)], [X(21), foot - 3 - (s < 0 ? 4 : 0)]], e) }
    const apron = () => shards([[X(-23), 74], [X(-13), 78], [X(-4), 76], [X(6), 79], [X(14), 70]], [cx, 58 + d])
    if (back) { arms(); stance(); torso(); tails(); apron(); shards([[X(-26), 40], [X(-28), 47]], [X(-3), 42 + d]); head(); hair(); return }
    tails(); hair(); stance(); apron(); shards([[X(-26), 44], [X(-28), 50]], [X(-5), 42 + d]); arms(); torso(); head(); before(p, q => { for (const u of [-1, 1]) violet(q, [[hx + u * 9, hy + 3], [hx + u * 9.5, hy - 6], [hx + u * 6, hy - 14 - w]], 6); violet(q, [[hx, hy - 8], [hx - 1, hy - 11], [hx - 5, hy - 18]], 9) })
  }, spark(p, view, step) {
    const e = view === 'back' ? -1 : 1, side = view === 'side'
    for (let i = 0; i < 16; i++) { const t = (chance(i) + step / 4) % 1, at: Pt = i % 3 === 0 ? (side ? [88, 38] : [54 + e * 37, 38]) : i % 3 === 1 ? (side ? [20, 28] : [54 - e * 40, 25]) : (side ? [44, 12] : [54 - e * 14, 12]), x = at[0] + (chance(i + 40) - 0.5) * 24, y = at[1] - t * 16 + 4; if (!p.solid(x, y) && x > 1 && x < 106) p.rect(x, y, i % 4 ? 1 : 2, i % 4 ? 1 : 2, i % 2 ? hex('#f2a8ec') : hex('#a94cb4')) }
  } },
  /** A vast dark angel against a sickly green sky: wings like two storms, one high and one low, a wisp of a body with loose hair and two pale eyes, a long jagged blade held up, and the lit clouds boiling under it. */
  divinityOfPride: { w: 128, h: 110, body: 46, flies: true, glow: 0.08, paint(p, view, step) {
    const d = sink(step), back = view === 'back', side = view === 'side', a = (step * Math.PI) / 2, w = [0, 2.5, 0, -2.5][step % 4], e = back ? -1 : 1, cx = 64, X = (u: number) => cx + e * u
    const night = hex('#12261f'), pine = hex('#1f4435'), moss = hex('#33654c'), rim = hex('#9fd48a'), pale = hex('#e4f2b4'), sky = hex('#6fa468'), mist = hex('#b7d68c'), steel = hex('#47695c')
    const pen = (k: number) => (t: number, i: number): RGB => lit(t > 0.93 ? moss : t < 0.3 ? night : i % 3 === 1 ? moss : pine, k)
    // The light comes from under and behind: whatever hangs lowest is edged with it.
    const lined = (draw: (q: Pixels) => void) => before(p, q => { draw(q); const own = new Pixels(q.w, q.h); own.data.set(q.data); for (let y = 0; y < q.h; y++) for (let x = 0; x < q.w; x++) if (own.solid(x, y) && !own.solid(x, y + 1)) q.set(x, y, (x + y) % 5 ? rim : pale) })
    const wing = (arm: Pt[], tips: Pt[], k = 1, n = 17) => { lined(q => quills(q, arm, tips, 8.5, pen(k), 1, n)); before(p, q => { quills(q, arm, tips, 7, (t, i) => lit(t > 0.82 ? moss : i % 2 ? night : hex('#193a2d'), k), 0.52, 13); rope(q, arm, 6, 4, (t, i) => lit(i % 6 < 2 ? pine : t > 0.9 ? moss : night, k)) }) }
    // Cloud lit from behind: pale at the brim of each billow, dark in its hollow, and frayed out to the sides.
    const cloud = () => before(p, q => { const puffs: [number, number, number][] = [[40, 89, 7], [52, 85, 9], [66, 83, 10], [80, 87, 9], [92, 91, 6], [30, 93, 5], [20, 96, 3], [103, 95, 4], [112, 97, 2], [46, 93, 6], [60, 91, 7], [74, 93, 7], [87, 95, 5], [36, 96, 4], [54, 97, 3.5], [67, 97, 3.5], [97, 97, 3]]; puffs.forEach(([x0, y0, r], i) => { const y = Math.min(99 - r, y0 + Math.sin(a + i * 2.1) * 1.2), x = x0 + Math.cos(a + i * 1.7); q.ellipse(x, y, r * 1.35, r, (u, v) => { const k = ((u - x) / (r * 1.35)) * 0.35 + (v - y) / r; return k < -0.62 ? pale : k < -0.25 ? mist : k < 0.2 ? sky : hex('#3f6b4c') }); if (r > 5) { q.ellipse(x + r * 0.35, y + r * 0.1, r * 0.5, r * 0.4, mist); q.ellipse(x + r * 0.4, y + r * 0.3, r * 0.45, r * 0.35, hex('#3f6b4c')) } }) })
    // All of it is drawn ten rows high, and let down at the end to make room for the blade.
    const settle = () => { const n = 10 * p.w * 4; p.data.copyWithin(n, 0, p.data.length - n); p.data.fill(0, 0, n) }
    const blade = (x: number, y: number, dx: number) => before(p, q => { const at = (u: number, v: number): Pt => [x + dx * v + u, y - v]; q.poly([at(-1.5, -12), at(1.5, -12), at(1.5, 6), at(-1.5, 6)], hex('#2a4438')); q.poly([at(-3, 7), at(3, 6), at(5, 13), at(3, 19), at(5, 23), at(1, 30), at(-2, 37), at(-4, 28), at(-5, 17)], (u, v) => (u - x - dx * (y - v) < -0.6 ? hex('#bfe0b0') : steel)); q.poly([at(-9, 11), at(-3, 5), at(3, 5), at(9, 9), at(3, 8), at(-2, 8)], rim) })
    const tatters = (x: number, y: number, half: number, lean: number) => before(p, q => { for (let i = 0; i < 9; i++) { const u = (i - 4) / 4, k = Math.sin(a + i * 1.8), long = [14, 21, 17, 27, 23, 29, 19, 24, 13][i]; rope(q, [[x + u * half * 0.7, y], [x + u * half + lean * 0.3, y + long * 0.5], [x + u * (half + 3) + lean + k * 2, y + long]], 6, 1, t => (t > 0.75 ? moss : i % 2 ? pine : night)) } })
    const locks = (x: number, y: number, dir: number) => before(p, q => { for (let i = 0; i < 6; i++) rope(q, [[x, y - 3 + i], [x + dir * (7 + i % 2 * 2), y - 6 + i * 2.6], [x + dir * (15 - i), y - 4 + i * 4 + Math.sin(a + i) * 2]], 3.4, 0.8, i % 2 ? moss : night) })
    if (side) {
      const x = 68, hx = 76, hy = 37 + d
      wing([[x, 46 + d], [x + 8, 24 + w], [x + 2, 12 + w * 1.5]], [[x - 10, 9 + w * 2], [x - 28, 11 + w * 2], [x - 38, 19 + w * 2], [x - 34, 32 + w], [x - 20, 44]], 0.78, 17); cloud()
      tatters(x - 3, 56 + d, 7, -12); before(p, q => { q.poly([[x - 6, 44 + d], [x + 3, 41 + d], [x + 8, 46 + d], [x + 7, 53 + d], [x + 3, 61 + d], [x - 8, 61 + d]], slab(pine, x - 8, 17)); q.line(x + 7, 48 + d, x + 3, 60 + d, rim) })
      locks(hx - 4, hy, -1); before(p, q => { const f = hex('#5c9a72'); q.ellipse(hx, hy, 6.6, 7.2, round(hx, hy, 7, 8, f, f, moss)); q.poly([[hx + 5, hy], [hx + 8, hy + 3], [hx + 5, hy + 6]], f); q.poly([[hx - 7, hy + 7], [hx - 8, hy - 3], [hx - 3, hy - 8], [hx + 4, hy - 8], [hx + 7, hy - 4], [hx + 2, hy - 3], [hx, hy + 4], [hx - 3, hy + 11]], night); q.rect(hx + 3, hy - 1, 3, 2, WHITE); q.line(hx - 5, hy - 5, hx + 2, hy - 7, moss); q.rect(hx + 4, hy + 5, 2, 1, night) })
      wing([[x - 3, 46 + d], [x - 16, 33 + w], [x - 29, 32 + w * 1.5]], [[x - 46, 35 + w * 2.2], [x - 60, 48 + w * 2.2], [x - 62, 63 + w * 2], [x - 54, 76 + w], [x - 38, 81], [x - 20, 74]])
      blade(x + 26, 36 + d - w * 0.4, 0.28); before(p, q => { limb(q, [[x + 1, 46 + d], [x + 14, 50 + d], [x + 25, 40 + d - w * 0.4]], 6.5, pine, 4.5); q.ellipse(x + 25, 38 + d - w * 0.4, 3, 3, moss); q.line(x + 2, 49 + d, x + 14, 53 + d, rim) }); settle(); return
    }
    const hx = X(0), hy = 36 + d
    const high = () => wing([[X(6), 47 + d], [X(17), 25 + w], [X(33), 13 + w * 1.4]], [[X(47), 12 + w * 2], [X(58), 24 + w * 2], [X(61), 40 + w * 2], [X(53), 54 + w * 1.5], [X(38), 62 + w], [X(20), 64]])
    const low = () => wing([[X(-6), 47 + d], [X(-20), 39 + w], [X(-34), 42 + w * 1.5]], [[X(-50), 50 + w * 2.2], [X(-60), 64 + w * 2], [X(-58), 79 + w * 1.4], [X(-44), 86 + w], [X(-28), 83], [X(-13), 72]])
    const body = () => { tatters(cx, 58 + d, 9, e * 3); before(p, q => { q.poly([[cx - 9, 45 + d], [cx - 3, 42 + d], [cx + 3, 42 + d], [cx + 9, 45 + d], [cx + 7, 53 + d], [cx + 6, 62 + d], [cx - 6, 62 + d], [cx - 7, 53 + d]], slab(pine, cx - 9, 18)); q.line(cx + 8, 48 + d, cx + 6, 60 + d, rim); q.line(cx - 6, 56 + d, cx + 6, 54 + d, moss); if (!back) q.poly([[cx - 4, 44 + d], [cx + 4, 44 + d], [cx, 52 + d]], night) }) }
    const face = () => { locks(hx + e * 3, hy, e); before(p, q => { q.ellipse(hx, hy, 7, 8, round(hx, hy, 7, 8, moss, pine, night)); if (back) { for (let i = -2; i < 3; i++) q.line(hx + i * 2.5, hy - 6, hx + i * 3 + w * 0.4, hy + 10, i % 2 ? moss : night, 2); return } const f = hex('#5c9a72'); q.ellipse(hx, hy + 1, 5.6, 7, round(hx, hy + 1, 6, 7, f, f, moss)); q.poly([[hx - 8, hy + 7], [hx - 7, hy - 4], [hx - 2, hy - 9], [hx + 3, hy - 9], [hx + 8, hy - 4], [hx + 8, hy + 10], [hx + 5, hy + 5], [hx + 5, hy - 2], [hx + 1, hy - 5], [hx - 4, hy - 1], [hx - 5, hy + 5]], night); q.rect(hx - 4, hy + 1, 3, 2, WHITE); q.rect(hx + 1, hy + 1, 3, 2, WHITE); q.set(hx - 4, hy + 1, night); q.set(hx + 3, hy + 1, night); q.rect(hx - 1, hy + 6, 2, 1, night); q.line(hx - 4, hy - 6, hx - 1, hy - 8, moss) }) }
    const arm = () => { const y = 38 + d + w * 0.4; blade(X(-20), y - 4, -e * 0.3); before(p, q => { limb(q, [[X(-8), 46 + d], [X(-15), 47 + d], [X(-20), y]], 7, pine, 4.5); q.ellipse(X(-19), y - 1, 3.2, 3, moss); q.line(X(-9), 49 + d, X(-15), 50 + d, rim) }); before(p, q => limb(q, [[X(8), 47 + d], [X(14), 56 + d], [X(10), 65 + d + w * 0.4]], 6, night, 4)) }
    if (back) { arm(); cloud(); body(); high(); low(); face(); settle(); return }
    high(); low(); cloud(); body(); arm(); face(); settle()
  } },
  /** A brown, long-armed woman of the water with lank black hair to her waist, the body of a seal below it and webbed claws, leaning on her dark rock and looking past you; the rock stands in its own bit of cold river, where two seals put up their heads. */
  wistfulSelkie: { w: 104, h: 78, body: 38, paint(p, view, step) {
    const d = [0, 1, 0, 1][step % 4], w = [0, 1, 0, -1][step % 4], foot = 76, a = (step * Math.PI) / 2, back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = 52, X = (u: number) => cx + e * u
    const skin = hex('#a3714e'), tan = hex('#d2a077'), dusk = hex('#65402f'), hide = hex('#84513f'), sheen = hex('#b98268'), deep = hex('#4a2b26'), ink = hex('#1b1719'), gloss = hex('#453b44'), rock = hex('#40343a'), edge = hex('#75626a'), pit = hex('#211a20'), river = hex('#7fb0ac'), foam = hex('#d8ece2'), cold = hex('#4f8585')
    const mottle = (x: number, y: number, rx: number, ry: number): Fill => (u, v) => (chance(Math.floor(u / 2) * 7 + Math.floor(v) * 131) > 0.9 ? lit(dusk, 1.25) : round(x, y, rx, ry, tan, skin, dusk)(u, v))
    const coat = (x: number, y: number, rx: number, ry: number): Fill => (u, v) => ((Math.round(u) * 3 + Math.round(v) * 7 + 300) % 31 === 0 ? deep : round(x, y, rx, ry, sheen, hide, deep)(u, v))
    const water = () => before(p, q => { q.ellipse(cx, 65, 47, 10.5, (x, y) => { const k = Math.sin(x * 0.23 + y * 0.9 + a) + Math.sin(x * 0.11 - y * 0.6 - a); return k > 1.25 ? foam : k < -0.9 ? cold : river }) })
    const ripple = (x: number, y: number, r: number) => { for (let i = -r; i <= r; i++) p.set(x + i, y + Math.round(Math.sqrt(Math.max(0, 1 - (i / r) ** 2)) * 2), foam) }
    const seal = (x: number, y: number, dir: number, t = 1) => { const c = lit(hex('#6d6560'), t); before(p, q => { q.poly([[x - 6, y + 8], [x - 5.5, y], [x - 3, y - 4], [x + 3, y - 4], [x + 5.5, y], [x + 6, y + 8]], round(x, y + 1, 6, 7, hex('#a39a90'), c, hex('#433c3c'))); if (!dir) return; if (Math.abs(dir) === 1) { q.ellipse(x + dir * 5, y + 1, 3, 2.4, hex('#8f867c')); q.rect(x + dir * 7, y, 1, 1, INK); q.rect(x + dir * 2, y - 2, 2, 2, INK); return } q.ellipse(x, y + 2, 3.4, 2.6, hex('#a39a90')); q.rect(x - 1, y, 2, 1, INK); q.rect(x - 4, y - 2, 2, 2, INK); q.rect(x + 2, y - 2, 2, 2, INK); q.set(x - 4, y - 2, WHITE); q.set(x + 2, y - 2, WHITE) }); ripple(x, y + 7, 8) }
    const stone = (at: Pt[]) => before(p, q => { let l = 99, r = 0, t = 99; for (const [x, y] of at) { l = Math.min(l, x); r = Math.max(r, x); t = Math.min(t, y) } q.poly(at, (x, y) => { const m = x * 0.5 + y + Math.sin(x * 0.45) * 2 + Math.sin(y * 0.5 + x * 0.2) * 1.5, k = ((m % 9) + 9) % 9; return y < t + 3 ? edge : k < 1.4 ? pit : k < 2.6 && Math.sin(x * 0.7 + y) > -0.3 ? edge : (x - l) / (r - l) > 0.75 ? lit(rock, 0.7) : rock }); for (let x = l + 2; x < r - 2; x++) if (chance(x + 9) > 0.3) q.rect(x, foot - 2 - Math.round(chance(x) * 2), 1, 1, foam) })
    const hand = (x: number, y: number, dir: number) => before(p, q => { q.ellipse(x, y, 3.4, 2.8, tan); for (const u of [-3.5, 0, 3.5]) rope(q, [[x + u * 0.5, y], [x + u + dir * 2, y + 3], [x + u * 1.3 + dir * 3, y + 7]], 2.8, 1, t => (t > 0.66 ? ink : skin)) })
    const strand = (q: Pixels, at: Pt[], i: number) => rope(q, at, 4, 1, i % 3 === 1 ? gloss : ink)
    const fluke = (x: number, y: number, dir: number) => before(p, q => { for (const [u, v] of [[11, -9], [13, -3], [11, 3]]) q.poly([[x, y - 3], [x, y + 3], [x + dir * u + w * 0.5, y + v + w], [x + dir * (u - 4), y + v - 3]], v === -3 ? hide : deep) })
    if (side) {
      const x = 46, hx = 52, hy = 17 + d
      water(); seal(91, 60 + w, 1); fluke(15, 62, -1)
      before(p, q => rope(q, [[13, 62], [22, 58], [32, 54], [42, 46 + d], [46, 38 + d]], 7, 15, () => hide)); before(p, q => { const c = curve([[13, 62], [22, 58], [31, 55], [39, 49 + d], [44, 40 + d]]); c.forEach(([u, v], i) => { const t = i / (c.length - 1), r = 3.5 + Math.sin(Math.min(1, t * 1.15) * Math.PI * 0.62) * 8; q.ellipse(u, v, r, r, coat(u, v, r, r)) }) })
      stone([[40, 62], [50, 55], [62, 48], [74, 44], [82, 47], [83, 56], [88, 68], [86, foot], [38, foot], [34, 70]])
      before(p, q => { q.poly([[34, 60], [43, 54], [47, 58], [43, 70], [33, 73], [30, 70]], coat(39, 63, 8, 10)); q.line(36, 66, 33, 72, deep); q.line(40, 64, 38, 71, deep) })
      before(p, q => { limb(q, [[x + 5, 31 + d], [x + 18, 35 + d], [x + 31, 41 + d * 0.5]], 6, lit(skin, 0.72), 4.5) }); hand(x + 33, 42, 1)
      before(p, q => { q.poly([[x - 6, 29 + d], [x + 2, 26 + d], [x + 8, 29 + d], [x + 8, 37 + d], [x + 5, 45 + d], [x - 8, 46 + d], [x - 7, 37 + d]], mottle(x + 1, 36 + d, 10, 11)); q.rect(x + 2, 22 + d, 6, 7, skin) })
      before(p, q => { q.poly([[hx - 7, hy - 6], [hx, hy - 9], [hx + 6, hy - 6], [hx + 7, hy - 1], [hx + 10, hy + 2], [hx + 7, hy + 4], [hx + 6, hy + 8], [hx, hy + 9], [hx - 6, hy + 5]], round(hx, hy, 9, 9, tan, skin, dusk)); q.rect(hx + 3, hy - 1, 3, 1, ink); q.rect(hx + 4, hy, 2, 2, WHITE); q.rect(hx + 5, hy, 1, 2, INK); q.rect(hx + 5, hy + 6, 2, 1, hex('#7a3b38')); q.line(hx + 1, hy - 4, hx + 6, hy - 3, dusk) })
      before(p, q => { q.ellipse(hx - 2.5, hy - 6.5, 8.5, 4.6, ink); q.ellipse(hx - 7, hy, 4.4, 8, ink); for (let i = 0; i < 8; i++) strand(q, [[hx - 10 + i * 0.95, hy], [x - 9 + i * 2.1, 30 + d], [x - 11 + i * 2.6 + w * (1 + (i % 2)), 42 + d + (i % 3) * 3]], i); q.line(hx - 6, hy - 8, hx + 1, hy - 10, gloss); q.line(hx - 9, hy - 3, hx - 9, hy + 6, gloss) })
      before(p, q => limb(q, [[x + 1, 32 + d], [x + 11, 40 + d], [x + 23, 45 + d * 0.5]], 6.5, mottle(x + 10, 39 + d, 9, 7), 5)); hand(x + 25, 47, 1); seal(68, 67 - w, 1); return
    }
    const hx = X(1), hy = 18 + d
    const tail = () => { before(p, q => { const c = curve([[X(0), 46 + d], [X(-14), 51 + d], [X(-26), 57], [X(-36), 62]]); c.forEach(([u, v], i) => { const t = i / (c.length - 1), r = 11.5 - t * 7.5; q.ellipse(u, v, r, r * 0.92, coat(u, v, r, r)) }) }); fluke(X(-36), 62, -e) }
    const trunk = () => before(p, q => { q.poly([[cx - 11, 31 + d], [cx - 4, 27 + d], [cx + 4, 27 + d], [cx + 11, 31 + d], [cx + 8, 40 + d], [cx + 9, 49 + d], [cx - 9, 49 + d], [cx - 8, 40 + d]], mottle(cx, 38 + d, 12, 12)); q.rect(cx - 3, 23 + d, 6, 6, skin) })
    const boulder = (): void => stone([[cx - 24, 59], [cx - 12, 53], [cx, 51], [cx + 14, 50], [cx + 23, 54], [cx + 27, 65], [cx + 28, foot], [cx - 29, foot], [cx - 28, 66]])
    water(); seal(X(42), 55 + w, back ? 0 : 2, 0.9)
    if (back) {
      boulder(); tail(); for (const u of [-1, 1]) { before(p, q => limb(q, [[cx + u * 10, 33 + d], [cx + u * 15, 42 + d], [cx + u * 17, 51]], 6, mottle(cx + u * 14, 41, 7, 10), 5)); hand(cx + u * 17, 52, u) }
      trunk(); before(p, q => q.ellipse(cx, 51 + d, 13, 10, coat(cx, 51 + d, 13, 10)))
      before(p, q => { q.ellipse(hx, hy - 1, 9.5, 10, ink); for (let i = 0; i < 11; i++) { const u = (i - 5) / 5; strand(q, [[hx + u * 7, hy], [cx + u * 10, 32 + d], [cx + u * 11 + w * (i % 2 + 0.6), 45 + d + (i * 5) % 7]], i) } q.line(hx - 5, hy - 7, hx - 7, hy + 4, gloss); q.line(hx + 2, hy - 9, hx + 3, hy + 2, gloss) }); seal(X(-26), 68 - w, 0); return
    }
    tail(); trunk(); before(p, q => q.ellipse(cx, 51 + d, 13, 8, coat(cx, 51 + d, 13, 8)))
    before(p, q => { q.ellipse(hx, hy - 3, 10.5, 9.5, ink); for (let i = 0; i < 12; i++) { const u = (i - 5.5) / 5.5; strand(q, [[hx + u * 9, hy - 2], [cx + u * 9.5, 30 + d], [cx + u * 10 + w * (i % 2 + 0.5), 42 + d + (i * 5) % 6]], i) } })
    before(p, q => { q.poly([[hx - 7, hy - 4], [hx - 3, hy - 8], [hx + 4, hy - 8], [hx + 7, hy - 3], [hx + 6, hy + 4], [hx + 2, hy + 9], [hx - 2, hy + 9], [hx - 6, hy + 4]], round(hx, hy, 9, 10, tan, skin, dusk)); for (const u of [-4, 3]) { q.rect(hx + u - 1, hy - 1, 3, 1, ink); q.rect(hx + u - 1, hy, 3, 2, WHITE); q.rect(hx + u + 1, hy, 1, 2, INK) } q.line(hx - 6, hy - 2, hx - 2, hy - 4, dusk); q.line(hx + 5, hy - 2, hx + 1, hy - 4, dusk); q.rect(hx, hy + 2, 1, 2, dusk); q.rect(hx - 1, hy + 6, 3, 1, hex('#7a3b38')) })
    before(p, q => { q.poly([[hx - 9, hy - 3], [hx - 4, hy - 10], [hx + 5, hy - 10], [hx + 9, hy - 2], [hx + 6, hy - 5], [hx + 1, hy - 8], [hx - 5, hy - 5]], ink); strand(q, [[hx - 9, hy - 2], [hx - 8, hy + 5], [cx - 7, 31 + d], [cx - 6 + w, 42 + d]], 1); strand(q, [[hx + 9, hy - 2], [hx + 8, hy + 5], [cx + 7, 31 + d], [cx + 6 + w, 42 + d]], 0); rope(q, [[hx + 1, hy - 9], [hx - 1, hy - 4], [hx - 0.5 + w * 0.5, hy + 1]], 2, 0.8, ink); q.line(hx - 3, hy - 9, hx + 3, hy - 10, gloss) })
    boulder(); for (const u of [-1, 1]) { before(p, q => limb(q, [[cx + u * 11, 33 + d], [cx + u * 17, 42 + d], [cx + u * 14, 53]], 6.5, mottle(cx + u * 15, 42, 7, 11), 5)); hand(cx + u * 14, 55, u * 0.3) }
    seal(X(-34), 66 - w, 2)
  } },
  /** A great shaggy hill of dead branches that walks: antlers of bare boughs held low before it, two slits of green light for eyes, a beard and feet of hanging roots, and small birds that will not leave it alone. */
  primalcrux: { w: 124, h: 94, body: 42, glow: 0.05, paint(p, view, step) {
    const s = legs(step), d = sink(step), foot = 92, back = view === 'back', side = view === 'side', w = [0, 1, 0, -1][step % 4]
    const bark = [hex('#55463a'), hex('#6d5a48'), hex('#43372f'), hex('#837058'), hex('#4d4338')], dead = hex('#a08a6c'), gloom = hex('#1f1915'), fel = hex('#b4f24a')
    // Sticks laid along the hill's own round, from the rim to the middle, the upper ones lighter; then the ends that stand out all about.
    const heap = (x: number, y: number, rx: number, ry: number, seed: number, lean: number) => before(p, q => {
      for (let i = 0; i < 46; i++) { const t = (i / 46) * Math.PI * 2, c = Math.cos(t), v = Math.sin(t), k = chance(i + seed), long = 5 + k * 6 + (i % 7 === step * 2 ? 1 : 0), g = t + lean + (k - 0.5) * 1.2; stick(q, [x + c * rx * 0.92, y + v * ry * 0.92], [x + c * rx * 0.95 + Math.cos(g) * long, y + v * ry * 0.95 + Math.sin(g) * long * 0.8], 3, bark[i % 5]) }
      q.ellipse(x, y, rx, ry, gloom)
      const n = Math.round(rx * ry * 0.19)
      for (let i = 0; i < n; i++) { const r = Math.sqrt(1 - i / n) * 0.93, t = i * 2.39996, c = Math.cos(t) * r, v = Math.sin(t) * r, g = Math.atan2(c * ry, -v * rx) + (chance(i + seed) - 0.5) * 1.3, long = 4 + chance(i + seed + 50) * 4, u = x + c * rx, z = y + v * ry, tone = lit(bark[(i * 3 + seed) % 5], v * 0.8 + c * 0.3 < -0.3 ? 1.12 : v * 0.8 + c * 0.3 > 0.35 ? 0.62 : 0.86); stick(q, [u - Math.cos(g) * long, z - Math.sin(g) * long], [u + Math.cos(g) * long, z + Math.sin(g) * long], 2.6, tone) }
    })
    // A foot is a fistful of boughs, all hanging one way.
    const root = (x: number, y: number, x1: number, lift: number, t: number, n = 6) => before(p, q => { for (let i = 0; i < n; i++) { const u = (i - (n - 1) / 2) / ((n - 1) / 2), b = foot - 1 - lift - (i % 3) * 2, m = (x + x1) / 2 + u * 9; limb(q, [[x + u * 6, y + (i % 2) * 3], [m, (y + b) / 2], [x1 + u * 12, b]], 5.5, lit(bark[(i * 2 + 1) % 5], t), 1.8); q.line(x + u * 6 - 1, y + 2, m - 1, (y + b) / 2, lit(bark[(i * 2 + 1) % 5], t * 1.3)) } })
    const antler = (at: Pt[], tines: [number, number, number][], t = 1) => before(p, q => { const c = curve(at), f = lit(dead, t); for (const [k, u, v] of tines) { const [x, y] = c[Math.round(k * (c.length - 1))]; rope(q, [[x, y], [x + u * 0.7, y + v * 0.35], [x + u, y + v]], 3.8, 1.2, r => lit(r > 0.6 ? hex('#c4ae8c') : dead, t)) } rope(q, at, 6, 1.6, (r, i) => (i % 9 < 2 ? lit(f, 0.75) : r > 0.75 ? lit(hex('#c4ae8c'), t) : f)) })
    const beard = (x: number, y: number, half: number, long: number) => { for (const r of [1, 0]) before(p, q => { for (let i = 0; i < 4 + r; i++) { const u = (i - (3 + r) / 2) / ((3 + r) / 2), k = long * (1 - Math.abs(u) * 0.25 - r * 0.2) + (i % 2) * 2, m = w * (1 + r) * 0.7; rope(q, [[x + u * half * 0.7, y], [x + u * (half + 2), y + k * 0.4], [x + u * (half + 5) + m - 1, y + k * 0.72], [x + u * (half + 2) + m * 1.5 - 3, y + k]], 5, 1, t => lit(t > 0.78 ? dead : bark[(i * 2 + 1) % 5], r ? 0.55 : 1.05)) } }) }
    if (side) {
      const x = 52, y = 42 + d, hx = 90, hy = 48 + d
      root(x + 14, 60 + d, x + 20 - s * 6, s < 0 ? 3 : 0, 0.55); root(x - 16, 60 + d, x - 14 + s * 6, s > 0 ? 3 : 0, 0.55)
      antler([[hx + 2, hy - 8], [hx + 8, hy - 22], [hx + 20, hy - 28], [hx + 24, hy - 42]], [[0.45, -4, -13], [0.7, 9, -7]], 0.7)
      heap(x, y, 42, 29, 3, 0); root(x - 25, 61 + d, x - 27 - s * 6, s < 0 ? 3 : 0, 1, 7); root(x + 20, 60 + d, x + 25 + s * 6, s > 0 ? 3 : 0, 1, 7)
      beard(hx + 2, hy + 6, 10, 24)
      before(p, q => { q.ellipse(hx - 1, hy, 14, 12, gloom); for (let i = 0; i < 26; i++) { const r = Math.sqrt(1 - i / 26) * 0.9, t = i * 2.4, u = hx - 2 + Math.cos(t) * r * 13, v = hy + Math.sin(t) * r * 10, g = 0.25 + (chance(i) - 0.5) * 0.9; stick(q, [u - 6 * Math.cos(g), v - 6 * Math.sin(g)], [u + 6 * Math.cos(g), v + 6 * Math.sin(g)], 2.6, lit(bark[i % 5], v < hy - 3 ? 1.15 : 0.8)) } stick(q, [hx - 8, hy - 8], [hx + 15, hy + 3], 4, dead); q.ellipse(hx + 6, hy + 2, 5, 4, gloom) })
      before(p, q => q.poly([[hx + 1, hy - 1], [hx + 11, hy + 3], [hx + 9, hy + 6], [hx + 4, hy + 4]], fel))
      antler([[hx - 4, hy - 6], [hx + 4, hy - 12], [hx + 17, hy - 12], [hx + 28, hy - 22], [hx + 29, hy - 34]], [[0.3, -7, -16], [0.52, 3, -18], [0.72, 4, -15]]); antler([[hx - 8, hy - 5], [hx - 13, hy - 18], [hx - 9, hy - 30], [hx - 14, hy - 40]], [[0.45, 9, -10], [0.6, -9, -9]], 0.9); return
    }
    const cx = 62, y = 42 + d
    if (back) {
      for (const u of [-1, 1]) antler([[cx + u * 18, 40 + d], [cx + u * 34, 40 + d], [cx + u * 47, 32 + d], [cx + u * 56, 12 + d]], [[0.55, u * 2, -18], [0.75, u * 3, -17]], 0.75)
      for (const u of [-1, 1]) root(cx + u * 17, 60 + d, cx + u * 20, u * s > 0 ? 4 : 0, u > 0 ? 0.8 : 1, 7)
      heap(cx, y, 34, 31, 11, 0); beard(cx, 64 + d, 8, 15); return
    }
    for (const u of [-1, 1]) root(cx + u * 21, 58 + d, cx + u * 24, u * s > 0 ? 4 : 0, u > 0 ? 0.8 : 1, 7)
    heap(cx, y, 34, 31, 5, 0); beard(cx, 62 + d, 13, 25)
    before(p, q => { q.ellipse(cx, 55 + d, 17, 12, gloom); for (let i = 0; i < 26; i++) { const u = i % 2 ? 1 : -1, r = (i >> 1) / 13, x0 = cx + u * (3 + chance(i) * 8), v = 45 + d + r * 19, g = 0.45 - r * 0.7; stick(q, [x0 - u * 6, v + 6 * g + 2], [x0 + u * 7, v - 7 * g + 1], 2.8, lit(bark[i % 5], r < 0.4 ? 1.15 : 0.8)) } q.ellipse(cx - 7, 55 + d, 5, 3.6, gloom); q.ellipse(cx + 7, 55 + d, 5, 3.6, gloom); stick(q, [cx - 15, 47 + d], [cx - 2, 54 + d], 3.6, dead); stick(q, [cx + 15, 47 + d], [cx + 2, 54 + d], 3.6, dead) })
    before(p, q => { for (const u of [-1, 1]) q.poly([[cx + u * 3, 57 + d], [cx + u * 11, 52 + d], [cx + u * 11, 56 + d], [cx + u * 5, 59 + d]], fel) })
    for (const u of [-1, 1]) { antler([[cx + u * 10, 46 + d], [cx + u * 24, 44 + d], [cx + u * 42, 42 + d], [cx + u * 54, 30 + d], [cx + u * 56, 13 + d]], [[0.42, u * 2, -19], [0.6, u * 3, -19], [0.78, u * 2, -18]], u > 0 ? 0.88 : 1); antler([[cx + u * 8, 44 + d], [cx + u * 13, 30 + d], [cx + u * 8, 18 + d], [cx + u * 14, 6 + d]], [[0.5, u * 10, -9], [0.35, -u * 7, -9]], u > 0 ? 0.88 : 1) }
  }, spark(p, view, step) {
    // The green light that leaks from it, and the birds.
    const d = sink(step)
    if (view === 'front') for (const u of [-1, 1]) { p.rect(62 + u * 7 - 1, 55 + d, 2, 2, hex('#f2ffc4')); p.set(62 + u * 8, 60 + d + step, hex('#8fd03a')) }
    if (view === 'side') { p.rect(96, 51 + d, 2, 2, hex('#f2ffc4')); p.set(95, 56 + d + step, hex('#8fd03a')) }
    for (let i = 0; i < 4; i++) { const t = (step / 4) * Math.PI * 2 + i * 1.6, x = (view === 'side' ? 40 : view === 'back' ? 74 : 50) + i * 9 - 14 + Math.cos(t) * 3, y = 5 + (i * 5) % 9 - (view === 'side' ? 1 : 1) + Math.sin(t) * 2, up = (step + i) % 2, c = hex('#1a1820'); p.rect(x, y, 2, 1, c); for (const u of [-2, 3]) p.rect(x + u - (u > 0 ? 1 : 0), y - (up ? 1 : -1), 2, 1, c) }
  } },
} satisfies Record<string, Beast>
