import { type Fill, hex, lit, mix, Pixels, type RGB } from '../pixels.ts'
import { type Beast, INK, legs, sink, WHITE } from './tools.ts'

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
/** A rope or horn along a curve, from one thickness to another; `f` may band it along its length. */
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
/** A petal, a leaf or an insect's wing from its root to its tip, widest at `fat` of the way. */
const petal = (p: Pixels, a: Pt, b: Pt, wide: number, f: (t: number, across: number) => RGB, fat = 0.55) => {
  const l = Math.hypot(b[0] - a[0], b[1] - a[1]) || 1, ux = (b[0] - a[0]) / l, uy = (b[1] - a[1]) / l, e = Math.log(0.5) / Math.log(fat)
  for (let j = 0; j <= l; j += 0.4) { const t = j / l, r = (wide / 2) * Math.pow(Math.sin(Math.PI * Math.pow(t, e)), 0.7) || 0; for (let k = -r; k <= r; k += 0.4) p.set(a[0] + ux * j - uy * k, a[1] + uy * j + ux * k, f(t, r ? k / r : 0)) }
}
/** Points given for the right half, put on either side of a middle. */
const on = (cx: number, u: number, at: Pt[]): Pt[] => at.map(([x, y]) => [cx + u * x, y])
/** Chance that is the same every time for the same place. */
const chance = (x: number, y: number) => { const v = Math.sin(Math.floor(x) * 12.9898 + Math.floor(y) * 78.233) * 43758.5453; return v - Math.floor(v) }
/** A flower of round petals about an eye. */
const blossom = (p: Pixels, x: number, y: number, r: number, f: RGB, eye: RGB, n = 5) => before(p, q => { for (let i = 0; i < n; i++) { const a = (i / n) * 6.283 - 1.57; q.ellipse(x + Math.cos(a) * r * 0.6, y + Math.sin(a) * r * 0.6, r * 0.52, r * 0.52, i > 0 && i < 3 ? lit(f, 0.8) : f) } q.ellipse(x, y, r * 0.36, r * 0.36, eye) })
/** A rose or a peony: one petal inside another. */
const rose = (p: Pixels, x: number, y: number, r: number, f: RGB) => before(p, q => q.ellipse(x, y, r, r * 0.94, (a, b) => { const u = a + 0.5 - x, v = b + 0.5 - y, m = Math.hypot(u, v) + Math.sin(Math.atan2(v, u) * 2.5 + 0.8) * 0.9; return Math.round(m) % 3 === 0 ? lit(f, 0.62) : u + v < -r * 0.3 ? lit(f, 1.3) : u + v > r * 0.7 ? lit(f, 0.8) : f }))

/** A tulip that opens the way (dx, dy), with a light burning in it. */
const tulip = (p: Pixels, x: number, y: number, dx: number, dy: number, r: number) => {
  const l = Math.hypot(dx, dy), pink = hex('#c75480'), at = (a: number, b: number): Pt => [x + (dx * a - dy * b) * r / l, y + (dy * a + dx * b) * r / l]
  before(p, q => {
    for (const b of [-0.5, 0.5]) petal(q, at(-0.5, b * 0.4), at(1.35, b), r * 0.95, () => hex('#7c2f5c'), 0.6)
    q.ellipse(...at(0.35, 0), r * 0.86, r * 0.86, hex('#ff9e58')); q.ellipse(...at(0.45, 0), r * 0.58, r * 0.58, hex('#ffe9a8'))
    for (const b of [-0.55, 0, 0.55]) q.line(...at(0.3, b * 0.3), ...at(1.5, b), hex('#c4f6ff'))
    for (const b of [-1, 1]) petal(q, at(-1.05, 0), at(0.85, b * 1.05), r * 1.1, (t, c) => (t > 0.86 ? lit(pink, 1.4) : c * b < -0.3 ? lit(pink, 0.68) : b < 0 ? lit(pink, 1.16) : pink), 0.5)
    petal(q, at(-1.05, 0), at(0.25, 0), r * 1.05, (t, c) => (Math.abs(c) > 0.78 && t > 0.2 ? hex('#7c2f5c') : Math.abs(c) < 0.16 ? lit(pink, 0.84) : t > 0.8 ? lit(pink, 1.5) : lit(pink, 1.26)), 0.55)
  })
}

/** One of the little faeries that go about with Maralen. */
const faerie = (p: Pixels, x: number, y: number, u: number, beat: number, f: RGB) => {
  const wing = hex('#bfeef0')
  for (const [a, b] of [[-7, -5 + beat * 2], [-8, 0 - beat]]) petal(p, [x, y], [x + u * a, y + b], 4, t => (t > 0.5 ? wing : hex('#7cc3cc')))
  p.ellipse(x + u, y, 2, 2.6, f); p.line(x, y + 2, x - u * 3, y + 6, f, 2); p.line(x + u * 2, y, x + u * 5, y + 2 - beat, f); p.ellipse(x + u * 2, y - 4, 2.4, 2.2, lit(f, 1.25)); p.line(x + u * 2, y - 6, x + u * 5, y - 8, f); p.set(x + u * 3, y - 4, hex('#ffe38a'))
}

/** A spur of rock, broken off at the foot, hanging in the air with its point up. */
const spur = (p: Pixels, x: number, y: number, w: number, h: number, lean: number) => before(p, q => q.poly([[x + lean, y - h], [x + w * 0.34, y - h * 0.3], [x + w * 0.62, y + h * 0.1], [x + w * 0.24, y + h * 0.3], [x, y + h * 0.16], [x - w * 0.34, y + h * 0.34], [x - w * 0.6, y], [x - w * 0.26, y - h * 0.44]], (a, b) => { const k = a + 0.5 - x - lean * ((y - b) / h); return Math.abs(k + w * 0.3 - (b - y + h * 0.5) * 0.3) < 0.7 ? hex('#4d655a') : k > w * 0.1 ? hex('#3d5049') : k > -w * 0.08 ? hex('#5f7a6c') : hex('#8fae98') }))

export const ECLIPSED = {
  /** A faerie like a beetle on its hind legs, mauve armor and a skull's grin under crimson stag-beetle horns, with dark wing cases flung up over two pairs of glass wings, and an armful of great pink flowers that burn inside. */
  bitterbloomBearer: { w: 120, h: 104, body: 52, flies: true, glow: 0.12, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', s = legs(step), d = sink(step), w = [0, 3, 0, -3][step % 4]
    const mauve = hex('#96688c'), pale = hex('#dba9ae'), deep = hex('#56385f'), crimson = hex('#a5283e'), blood = hex('#6d1b35'), navy = hex('#2f3a66'), night = hex('#1f2547'), stem = hex('#5d8440'), bone = hex('#c9a9b8')
    const shell = (_a: number, c: number): RGB => (Math.round(_a) % 6 === 5 ? deep : c > 0.45 ? lit(mauve, 0.72) : c < -0.25 ? pale : mauve)
    const shade = (a: number, c: number): RGB => lit(shell(a, c), 0.68)
    const glass = (t: number, c: number): RGB => (Math.abs(c) < 0.1 ? hex('#5a4f9c') : t > 0.86 ? hex('#ffc9ea') : Math.abs(c - 0.5) < 0.16 || (t > 0.5 && c < -0.5) ? hex('#67d6ea') : t > 0.5 ? hex('#a987dc') : hex('#7f68bf'))
    const wingcase = (at: Pt[], wide: number, k: number) => before(p, q => tube(q, at, t => 2 + wide * Math.pow(Math.sin(Math.PI * Math.min(1, 0.12 + t * 0.88)), 0.7), (a, c, t) => lit(Math.abs(c) > 0.72 ? hex('#5a76a8') : chance(a / 2, c * 4 + 9) > 0.86 && t > 0.15 ? hex('#9db7dc') : c > 0.15 ? night : navy, k)))
    const leg = (at: [Pt, Pt, Pt, Pt], f: typeof shell) => before(p, q => { tube(q, [at[0], at[1]], t => 8.5 - Math.abs(t - 0.45) * 4, f); tube(q, [at[1], at[2]], t => 7.5 - t * 4, f); tube(q, [at[2], at[3]], t => 3.6 - t * 2, () => deep); const u = Math.sign(at[1][0] - at[2][0]) || 1; q.poly([[at[1][0] - u * 2, at[1][1] - 4], [at[1][0] + u * 7, at[1][1] - 6], [at[1][0] + u, at[1][1] + 4]], crimson) })
    const arm = (at: [Pt, Pt, Pt]) => before(p, q => { tube(q, [at[0], at[1]], () => 5, shell); tube(q, [at[1], at[2]], t => 4.5 + t * 1.5, shell); const u = Math.sign(at[1][0] - at[2][0]) || 1; q.poly([[at[1][0] - 1, at[1][1] - 3], [at[1][0] + u * 6, at[1][1] + 1], [at[1][0], at[1][1] + 3]], crimson); q.ellipse(at[2][0], at[2][1], 3.6, 3.2, pale); for (const k of [-2, 0, 2]) q.rect(at[2][0] + k, at[2][1], 1, 3, deep) })
    const spikes = (x: number, y: number, u: number) => before(p, q => { for (const [a, b] of [[1, -9], [7, -7], [11, -1], [9, 5]]) q.poly([[x - u * 3, y - 3], [x + u * a, y + b], [x + u * 2, y + 5]], b < -6 ? lit(crimson, 1.2) : crimson); q.ellipse(x, y + 1, 5, 4.5, (_a, b) => (b > y + 2 ? blood : crimson)) })
    const horn = (q: Pixels, x: number, y: number, u: number) => { rope(q, [[x, y], [x + u * 10, y - 1], [x + u * 15, y - 8], [x + u * 11, y - 17]], 5.5, 1.4, t => (t > 0.65 ? lit(crimson, 1.3) : crimson)); rope(q, [[x + u * 12, y - 3], [x + u * 18, y - 6]], 3.4, 1, crimson); rope(q, [[x + u * 6, y - 3], [x + u * 4, y - 8]], 2.6, 1, blood) }
    const feeler = (at: Pt[]) => rope(p, at, 2, 1.2, hex('#7a68b4'))
    const stems = (q: Pixels, a: Pt, b: Pt) => { const l = Math.hypot(b[0] - a[0], b[1] - a[1]), nx = -(b[1] - a[1]) / l, ny = (b[0] - a[0]) / l; for (const k of [-4, 0, 4]) { const g = 1 + k * 0.03, m: Pt = [a[0] + nx * k, a[1] + ny * k], n: Pt = [a[0] + (b[0] - a[0]) * g + nx * k * 1.4, a[1] + (b[1] - a[1]) * g + ny * k * 1.4]; limb(q, [m, n], 4, (x, y) => { const c = (x + 0.5 - m[0]) * nx + (y + 0.5 - m[1]) * ny - k * 0.2 * Math.hypot(x - m[0], y - m[1]) / l, t = Math.hypot(x - m[0], y - m[1]) / l / g; return t > 0.95 ? hex('#b4cf88') : Math.abs(c) > 1.2 ? hex('#33512f') : stem }) } }
    if (side) {
      const cx = 50, y = 38 + d
      for (const [k, far] of [[0.7, 1], [1, 0]]) {
        before(p, q => { petal(q, [cx - 5, y + 2], [cx - 46, y - 4 - w * (far ? -1 : 1)], 14, (t, c) => lit(glass(t, c), k)); petal(q, [cx - 4, y + 6], [cx - 38, y + 20 + w], 12, (t, c) => lit(glass(t, c), k)) })
        wingcase([[cx - 3, y - 1], [cx - 9 + far * 6, y - 17 - w * 0.5], [cx - 22 + far * 9, y - 25 - w], [cx - 39 + far * 11, y - 22 - w]], 12, far ? 0.75 : 1)
      }
      leg([[cx - 1, y + 26], [cx + 11 + s * 2, y + 33], [cx + 2 + s * 3, y + 45], [cx + 8 + s * 3, y + 51]], shade)
      leg([[cx - 3, y + 26], [cx + 3 - s * 3, y + 40], [cx - 9 - s * 3, y + 53], [cx - 5 - s * 3, y + 61]], shell)
      before(p, q => { tube(q, [[cx, y + 10], [cx - 3, y + 20], [cx - 2, y + 27]], t => 7 + Math.abs(t - 0.4) * 5, (a, c) => shell(a * 1.5, -c)); tube(q, [[cx, y - 4], [cx + 2, y + 6], [cx - 1, y + 14]], t => 9 + Math.sin(t * 3.1) * 5, (a, c) => shell(a, c)) })
      arm([[cx + 4, y + 2], [cx + 12, y + 12], [cx + 18, y + 4]])
      tulip(p, cx + 33, y + 15, 0.6, 0.8, 8); tulip(p, cx + 46, y + 4, 1, 0.2, 8); tulip(p, cx + 27, y - 17, 0.1, -1, 8); tulip(p, cx + 43, y - 13, 0.7, -0.7, 8)
      before(p, q => stems(q, [cx + 27, y - 3], [cx - 7, y + 23])); tulip(p, cx + 31, y - 1, 0.8, -0.4, 9)
      before(p, q => { rope(q, [[cx + 6, y - 17], [cx + 13, y - 20], [cx + 16, y - 26], [cx + 13, y - 31]], 4, 1.2, blood); q.ellipse(cx + 3, y - 12, 7.5, 8, (a, b) => (a < cx ? mauve : b < y - 15 ? pale : bone)); q.poly([[cx + 1, y - 9], [cx + 11, y - 11], [cx + 11, y - 4], [cx + 6, y - 3]], bone) })
      before(p, q => { rope(q, [[cx, y - 17], [cx + 7, y - 19], [cx + 10, y - 26], [cx + 5, y - 33]], 5, 1.4, t => (t > 0.65 ? lit(crimson, 1.3) : crimson)); rope(q, [[cx + 8, y - 21], [cx + 14, y - 23]], 3, 1, crimson); rope(q, [[cx + 2, y - 19], [cx + 1, y - 25]], 3, 1, crimson) })
      p.ellipse(cx + 7.5, y - 11.5, 2.4, 2.6, INK); p.rect(cx + 7, y - 12, 2, 2, hex('#ffcf5a')); p.rect(cx + 6, y - 7, 6, 3, INK); for (const k of [6, 8, 10]) p.rect(cx + k, y - 7, 1, 2, WHITE)
      feeler([[cx + 5, y - 20], [cx - 4, y - 28 - s], [cx - 18, y - 25 - s], [cx - 30, y - 14 + s]])
      spikes(cx - 1, y + 1, -1); arm([[cx - 1, y + 4], [cx - 2, y + 17], [cx + 8, y + 13]])
      return
    }
    const cx = 60, y = 38 + d, e = back ? -1 : 1, X = (u: number) => cx + e * u
    const wings = () => { for (const u of [-1, 1]) before(p, q => { petal(q, [cx + u * 4, y + 2], [cx + u * 54, y - 3 - w], 15, glass); petal(q, [cx + u * 4, y + 8], [cx + u * 47, y + 25 + w], 13, glass) }); for (const u of [-1, 1]) wingcase(on(cx, u, [[4, y], [14, y - 15 - w * 0.5], [31, y - 25 - w], [51, y - 17 - w]]), 13, 1) }
    const nosegay = () => { tulip(p, X(-39), y - 7, -e * 0.8, -0.6, 8); tulip(p, X(-22), y - 15, -e * 0.15, -1, 8); tulip(p, X(-42), y + 10, -e * 0.95, 0.3, 8); tulip(p, X(-28), y + 20, -e * 0.4, 0.9, 8) }
    if (back) { nosegay(); before(p, q => stems(q, [X(-22), y + 3], [X(21), y + 31])) } else wings()
    leg([[X(4), y + 26], [X(10), y + 39 + s], [X(3), y + 52 + s], [X(6), y + 61 + s]], back ? shell : shade)
    leg([[X(-4), y + 26], [X(-12), y + 35 - s * 2], [X(-5), y + 47 - s * 2], [X(-10), y + 54 - s * 2]], shell)
    before(p, q => { q.ellipse(cx, y + 26, 7.5, 5, (a, b) => (b > y + 27 ? deep : a < cx - 2 ? pale : mauve)); tube(q, [[cx, y + 10], [cx, y + 24]], t => 7 + Math.abs(t - 0.5) * 5, (a, c) => shell(a * 1.5, -c)) })
    before(p, q => q.poly([[cx - 10, y - 4], [cx + 10, y - 4], [cx + 12, y + 4], [cx + 5, y + 14], [cx - 5, y + 14], [cx - 12, y + 4]], (a, b) => { const u = Math.abs(a + 0.5 - cx), r = (Math.round(b - y + u * 0.55) + 40) % 4; return u < 1 ? deep : r === 0 ? deep : a > cx + 5 ? mauve : r === 1 ? lit(pale, 1.15) : pale }))
    if (back) wings()
    spikes(cx - 12, y + 1, -1); spikes(cx + 12, y + 1, 1)
    before(p, q => { for (const u of [-1, 1]) horn(q, cx + u * 4, y - 17, u); q.ellipse(cx, y - 12, 8.5, 8, (a, b) => (back ? (a < cx - 2 ? pale : mauve) : b < y - 15 ? mauve : a > cx + 4 ? lit(bone, 0.8) : bone)); q.poly([[cx - 6, y - 8], [cx + 6, y - 8], [cx + 4, y - 1], [cx - 4, y - 1]], back ? mauve : bone) })
    for (const u of [-1, 1]) feeler(on(cx, u, [[2, y - 19], [7, y - 29 - s * u], [20, y - 28 - s * u], [31, y - 13 + s * u]]))
    if (back) { p.rect(cx, y - 18, 1, 13, deep); for (const k of [-15, -11, -7]) p.line(cx - 3, y + k - 1, cx + 3, y + k - 1, deep); return }
    for (const u of [-1, 1]) { p.ellipse(cx + u * 4, y - 11, 2.8, 2.8, INK); p.rect(cx + u * 4 - 1, y - 12, 2, 2, hex('#ffcf5a')) }
    p.rect(cx - 1, y - 8, 1, 2, deep); p.rect(cx + 1, y - 8, 1, 2, deep); p.rect(cx - 5, y - 5, 10, 3, INK); for (const k of [-4, -2, 0, 2, 4]) p.rect(cx + k, y - 5, 1, 3, WHITE)
    nosegay()
    before(p, q => stems(q, [X(-20), y + 3], [X(21), y + 31])); tulip(p, X(-24), y + 2, -e * 0.7, -0.5, 9)
    arm([[X(11), y + 5], [X(20), y + 16], [X(9), y + 21 + s * 0.5]]); arm([[X(-12), y + 5], [X(-19), y + 17], [X(-8), y + 12]])
  } },

  /** The elf grown into a flower: a collar of great sky-blue petals behind curled ram's horns, roses, peonies and pansies down one shoulder and arm, a bodice and breeches of green leaves, and her small faeries about her. */
  maralenFaeAscendant: { w: 116, h: 112, body: 62, glow: 0.06, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', s = legs(step), d = sink(step), v = Math.sin(step * 1.57)
    const skin = hex('#b3994f'), dim = hex('#7f7038'), glow = hex('#d8bf72'), dark = hex('#2f2024'), lock = hex('#543636'), horn = hex('#b08250'), groove = hex('#74492f'), sky = hex('#6fcbe2'), ice = hex('#c8f2f6'), sea = hex('#3590b4'), leaf = hex('#35803f'), moss = hex('#1f5a35'), fresh = hex('#6bb04f'), rope1 = hex('#c79a55'), twig = hex('#3c3a22')
    const pink = hex('#ea7098'), red = hex('#c82c4c'), yellow = hex('#ffc83c'), violet = hex('#8d78dc'), coral = hex('#ee6a44'), eye = hex('#8a3a1c'), blue = hex('#8fb6ec')
    const petals = (x: number, y: number, tips: [number, number][], wide: number, k = 1) => tips.forEach(([a, b], i) => before(p, q => petal(q, [x, y], [x + a, y + b + Math.sin(step * 1.57 + i * 1.4) * 1.3], wide, (t, c) => lit(Math.abs(c) < 0.1 ? sea : t > 0.92 || c < -0.6 ? ice : (Math.round(c * 5 + 20) % 3 === 0 && t > 0.3) || t < 0.35 ? mix(sky, sea, 0.45) : sky, k), 0.62)))
    const ram = (x: number, y: number, u: number, k = 1) => before(p, q => rope(q, [[x, y], [x + u * 6, y - 3], [x + u * 11, y + 1], [x + u * 10, y + 7], [x + u * 5, y + 8], [x + u * 4, y + 4]], 7, 2.4, (_t, i) => lit(i % 7 < 2 ? groove : i % 7 < 4 ? lit(horn, 1.25) : horn, k)))
    const point = (x: number, y: number, u: number) => before(p, q => rope(q, [[x, y], [x + u * 6, y + 2], [x + u * 12, y - 1]], 4, 1, horn))
    const leafy = (q: Pixels, a: Pt, b: Pt, wide: number, f: RGB) => petal(q, a, b, wide, (t, c) => (Math.abs(c) < 0.13 ? fresh : (Math.round(t * 14 + Math.abs(c) * 3) % 4 === 0) ? lit(f, 0.72) : c < 0 ? lit(f, 1.12) : f), 0.45)
    const hand = (q: Pixels, x: number, y: number, u: number, open: boolean) => { q.ellipse(x, y, 3, 2.6, skin); if (open) for (const [a, b] of [[7, -2], [8, 1], [6, 4], [1, 5]]) q.line(x, y, x + u * a, y + b, skin, a > 5 ? 2 : 1) }
    const swarm = (spots: [number, number, number][]) => spots.forEach(([x, y, u], i) => before(p, q => faerie(q, x + Math.round(Math.sin(step * 1.57 + i * 2)), y + Math.round(Math.cos(step * 1.57 + i * 1.7) * 2), u, (step + i) % 2 ? 1 : -1, [hex('#4a63a8'), hex('#a33a52'), hex('#5b4a94')][i % 3])))
    const leg = (at: Pt[], k: number) => before(p, q => { tube(q, at, t => 10.5 - t * 4, (a, c) => lit(Math.round(a + Math.abs(c) * 4) % 7 === 0 ? moss : c < -0.3 ? lit(leaf, 1.1) : leaf, k * 0.85)); const [x, y] = at[at.length - 1]; petal(q, [x - 2, y - 1], [side ? x + 8 : x + 1, side ? y + 2 : y + 4], 6, () => lit(twig, k * 1.3), 0.4) })
    if (side) {
      const cx = 56, y = 47 + d
      petals(cx - 5, y + 5, [[-14, -35], [-27, -30], [-37, -20], [-42, -8], [-40, 5], [-31, 15]], 13)
      rose(p, cx - 15, y - 2, 9, pink)
      // Long tattered leaves trail behind.
      before(p, q => { leafy(q, [cx - 3, y + 24], [cx - 32 - s * 2, y + 48], 13, moss); leafy(q, [cx - 2, y + 24], [cx - 22 - s * 2, y + 58], 12, lit(moss, 1.25)) })
      before(p, q => { limb(q, [[cx + 4, y + 7], [cx + 13, y + 18], [cx + 23, y + 13 + s]], 4.5, dim, 3.6); hand(q, cx + 24, y + 12 + s, 1, true) })
      leg([[cx + 1, y + 28], [cx + 3 - s * 5, y + 42], [cx - 1 - s * 9, y + 57 - (s < 0 ? 2 : 0)]], 0.68); leg([[cx, y + 28], [cx + 4 + s * 5, y + 42], [cx + s * 9, y + 58 - (s > 0 ? 2 : 0)]], 1)
      before(p, q => { q.poly([[cx - 6, y + 4], [cx + 5, y + 3], [cx + 9, y + 10], [cx + 4, y + 21], [cx + 6, y + 29], [cx - 7, y + 29], [cx - 4, y + 20]], a => (a < cx - 2 ? moss : leaf)); leafy(q, [cx + 1, y + 21], [cx + 6, y + 3], 9, leaf); leafy(q, [cx, y + 20], [cx - 7 - s, y + 41], 12, leaf); q.rect(cx - 5, y + 19, 10, 2, rope1); for (const k of [-4, -1, 2]) q.set(cx + k, y + 20, groove) })
      before(p, q => { q.rect(cx - 2, y - 4, 6, 9, dim); q.ellipse(cx + 1, y - 12, 9.5, 10, (a, b) => (b > y - 5 || a < cx - 2 ? dim : a > cx + 5 ? glow : skin)); q.poly([[cx + 8, y - 13], [cx + 13, y - 8], [cx + 9, y - 7]], skin) })
      before(p, q => { q.poly([[cx - 11, y - 10], [cx - 8, y - 20], [cx + 1, y - 24], [cx + 9, y - 20], [cx + 10, y - 17], [cx + 3, y - 17], [cx - 1, y - 9], [cx - 3, y + 2], [cx - 8, y + 8 + v], [cx - 12, y + 1]], (a, b) => ((Math.round(a + b * 0.3) + 90) % 4 === 0 ? lock : dark)) })
      p.line(cx + 5, y - 15, cx + 9, y - 15, dark); p.rect(cx + 6, y - 13, 3, 3, WHITE); p.rect(cx + 7, y - 13, 2, 3, hex('#4a2a22')); p.rect(cx + 7, y - 5, 2, 1, hex('#a8404a'))
      point(cx - 7, y - 7, -1); ram(cx + 1, y - 14, -1)
      rose(p, cx + 5, y + 5, 5.5, red); blossom(p, cx - 4, y + 2, 5.5, yellow, eye); before(p, q => q.ellipse(cx + 1, y + 1, 3, 3, (a, b) => ((a + b) % 2 ? blue : lit(blue, 1.3))))
      const el: Pt = [cx - 6, y + 20], hd: Pt = [cx + 5, y + 27 - s]
      before(p, q => { limb(q, [[cx - 4, y + 7], el, hd], 5, (a, b) => (a < cx - 6 ? dim : b > y + 24 ? glow : skin), 3.8); hand(q, hd[0], hd[1], 1, true) })
      blossom(p, cx - 9, y + 9, 5, violet, yellow); blossom(p, cx - 3, y + 12, 4, yellow, eye); blossom(p, cx - 9, y + 17, 4, violet, yellow); blossom(p, cx - 3, y + 20, 3.4, coral, yellow)
      swarm([[92, 30, -1], [20, 78, 1], [88, 80, -1]])
      return
    }
    const cx = 58, y = 47 + d, e = back ? -1 : 1, X = (u: number) => cx + e * u
    const collar = (k = 1) => petals(cx, y + 8, ([[-38, -2], [38, 4], [-39, -16], [41, -11], [-30, -30], [33, -27], [-16, -38], [19, -38], [2, -41]] as Pt[]).map(([a, b]) => [e * a, b]), 15, k)
    const garland = () => { blossom(p, X(12), y + 5, 5.5, yellow, eye); blossom(p, X(-11), y + 6, 4.5, violet, yellow); blossom(p, X(17), y + 12, 5, violet, yellow); blossom(p, X(12), y + 15, 3.8, yellow, eye); blossom(p, X(22), y + 18, 4, coral, yellow); blossom(p, X(17), y + 21, 3.6, violet, yellow) }
    const tails = () => before(p, q => { leafy(q, [X(3), y + 22], [X(22) + s, y + 62], 15, moss); leafy(q, [X(-3), y + 22], [X(-15) + s, y + 56], 13, moss); leafy(q, [X(5), y + 24], [X(33) + s * 2, y + 54], 11, lit(moss, 1.2)) })
    if (!back) { collar(); rose(p, X(17), y - 1, 9, pink); before(p, q => q.poly([[cx - 11, y - 12], [cx + 11, y - 12], [cx + 13, y + 8 + v], [cx + 8, y + 12], [cx - 9, y + 11], [cx - 13, y + 7 - v]], dark)); tails() }
    for (const u of [1, -1]) leg([[cx + u * 4, y + 27], [cx + u * 6, y + 42], [cx + u * 5, y + 57 - (u * s > 0 ? 4 : 0)]], u > 0 ? 0.82 : 1)
    const out = () => before(p, q => { limb(q, [[X(10), y + 8], [X(18), y + 20], [X(30), y + 28 + s]], 5.2, a => ((a - cx) * e > 20 ? glow : skin), 3.6); hand(q, X(31), y + 28 + s, e, true) })
    const up = () => { before(p, q => { limb(q, [[X(-10), y + 8], [X(-17), y + 20]], 5, dim) }); before(p, q => { limb(q, [[X(-17), y + 20], [X(-9), y + 9 - s]], 4.6, skin, 3.8); hand(q, X(-8), y + 7 - s, e, false); q.line(X(-9), y + 4 - s, X(-6), y + 5 - s, glow, 2) }) }
    if (back) { out(); up() }
    before(p, q => { if (!back) q.rect(cx - 3, y - 2, 6, 9, dim); q.poly([[cx - 9, y + 4], [cx - 4, y + 7], [cx + 4, y + 7], [cx + 9, y + 4], [cx + 8, y + 14], [cx + 5, y + 21], [cx + 9, y + 30], [cx - 9, y + 30], [cx - 5, y + 21], [cx - 8, y + 14]], a => (a > cx + 3 ? moss : leaf)); leafy(q, [cx - 1, y + 21], [cx - 8, y + 4], 8, leaf); leafy(q, [cx + 1, y + 21], [cx + 8, y + 4], 8, lit(leaf, 0.85)) })
    before(p, q => { leafy(q, [cx - 4, y + 21], [cx - 10 - s, y + 41], 11, leaf); leafy(q, [cx + 4, y + 21], [cx + 11 - s, y + 43], 11, lit(leaf, 0.85)); leafy(q, [cx, y + 21], [cx, y + 37], 9, lit(leaf, 1.12)) })
    before(p, q => { q.poly([[cx - 6, y + 19], [cx + 6, y + 20], [cx + 6, y + 23], [cx - 6, y + 22]], a => (Math.round(a) % 3 ? rope1 : groove)); q.line(X(5), y + 22, X(9), y + 30 + s, rope1) })
    if (back) { tails(); collar(0.92); rose(p, X(17), y - 1, 8, lit(pink, 0.85)) } else { out() }
    if (back) {
      before(p, q => q.poly([[cx - 10, y - 14], [cx - 6, y - 22], [cx + 6, y - 22], [cx + 10, y - 14], [cx + 11, y + 6 + v], [cx + 6, y + 14], [cx + 1, y + 11 - v], [cx - 5, y + 15], [cx - 11, y + 7 - v]], a => ((Math.round(a) + 90) % 4 === 0 ? lock : dark)))
      for (const u of [-1, 1]) { point(cx + u * 13, y - 8, u); ram(cx + u * 7, y - 15, u) }
      blossom(p, X(13), y + 8, 5.5, yellow, eye); blossom(p, X(19), y + 15, 5, violet, yellow); blossom(p, X(-13), y + 8, 4.5, violet, yellow); blossom(p, X(22), y + 22, 4, coral, yellow)
      swarm([[X(-42), 74, e], [X(42), 86, -e], [X(-40), 98, e]]); return
    }
    before(p, q => { q.ellipse(cx, y - 13, 9.5, 10, a => (a > cx + 4 ? dim : a < cx - 4 ? glow : skin)); q.poly([[cx - 8, y - 9], [cx + 8, y - 9], [cx + 3, y - 1], [cx - 3, y - 1]], a => (a > cx + 3 ? dim : skin)) })
    before(p, q => { for (const u of [-1, 1]) q.poly([[cx, y - 25], [cx + u * 8, y - 22], [cx + u * 11, y - 13], [cx + u * 11, y - 1], [cx + u * 8, y - 3], [cx + u * 8, y - 15], [cx, y - 21]], a => ((Math.round(a) + 90) % 4 === 0 ? lock : dark)) })
    for (const u of [-1, 1]) { point(cx + u * 13, y - 8, u); ram(cx + u * 8, y - 15, u) }
    for (const u of [-1, 1]) { const x = u < 0 ? cx - 6 : cx + 2; p.rect(x, y - 15, 4, 1, dark); p.rect(x, y - 14, 4, 4, WHITE); p.rect(x + 1, y - 14, 2, 4, hex('#4a2a22')); p.set(x + 1, y - 14, hex('#c98a50')); p.rect(x, y - 17, 4, 1, lock) }
    p.rect(cx - 1, y - 9, 2, 2, dim); p.rect(cx - 2, y - 5, 5, 1, hex('#8c2f40')); p.rect(cx - 1, y - 4, 3, 1, hex('#d06a70'))
    garland(); before(p, q => q.ellipse(X(6), y + 7, 3.4, 3, (a, b) => ((a + b) % 2 ? blue : lit(blue, 1.3)))); rose(p, X(-3), y + 6, 5.5, red); up()
    swarm([[X(-42), 62, e], [X(44), 86, -e], [X(-38), 92, e]])
  } },

  /** The old treefolk drowned in the coming night: a bone-pale skull of wood with embers for eyes, antlers that are whole boughs of tan leaves, a shaggy blue and violet body on four legs of knotted root with lightning in them, and red vines hanging over all. */
  doranBesiegedByTime: { w: 164, h: 121, body: 46, glow: 0.1, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', s = legs(step), d = sink(step), v = Math.sin(step * 1.57), foot = 116
    const bone = hex('#d6c8a4'), ivory = hex('#f2e8c8'), shade = hex('#94825f'), bark = hex('#8d7350'), grey = hex('#8e8c98'), ash = hex('#565568'), knot = hex('#c2bdbd'), vine = hex('#a03c44'), wine = hex('#642a40'), spark = hex('#b89cff'), bolt = hex('#7a5ce8')
    const coat = [hex('#23264a'), hex('#333c70'), hex('#4b5590'), hex('#6a62a6'), hex('#8a93bd')], fall = [hex('#7d6a42'), hex('#a88f58'), hex('#cbb57c'), hex('#e8d8a4'), hex('#a3713f')]
    /** Leaves for fur, in rows that overlap, longer and paler at the ends. */
    const shag = (q: Pixels, cx: number, cy: number, rx: number, ry: number, dark = 1) => {
      q.ellipse(cx, cy, rx, ry, lit(coat[0], dark))
      for (let y = -ry; y < ry * 0.95; y += 4.5) for (let x = -rx; x <= rx; x += 5) {
        const a = x + (Math.round(y / 4.5) % 2) * 2.5, c = chance(a + 50, y + 70)
        if ((a * a) / (rx * rx) + (y * y) / (ry * ry) > 1.02) continue
        const f = coat[Math.max(0, Math.min(4, Math.round(1.6 - (y / ry) * 1.2 - (a / rx) * 0.5 + (c - 0.5) * 2.6)))], l = 7 + c * 4, lean = (a / rx) * 5 + v * (c > 0.5 ? 1 : 0)
        petal(q, [cx + a, cy + y - 2], [cx + a + lean, cy + y + l], 6, (t, k) => lit(f, (k > 0.5 ? 0.66 : t > 0.8 ? 1.25 : 1) * dark), 0.5)
      }
    }
    const root = (at: Pt[], wide: number, k: number, u: number) => {
      const [x, y] = at[at.length - 1]
      before(p, q => { for (const [a, b] of [[-11, 2], [-5, 4], [2, 4], [9, 3]]) rope(q, [[x, y - 5], [x + a * 0.6, y - 2], [x + a, y + b - 1]], 5, 2.4, lit(a < 0 ? grey : ash, k)); tube(q, at, t => wide - t * 5 + Math.sin(t * 15) * 1.2, (a, c) => { const r = (((Math.round(a * 0.5 + c * 7 * u) + 200) % 7) + 7) % 7; return lit(r === 0 ? hex('#3b3a4c') : r === 1 ? knot : c > 0.4 ? ash : c < -0.5 ? knot : grey, k) }) })
      if (k < 0.8) return
      const c = curve(at, 8), jag = (n: number, off: number, f: RGB) => { let a: Pt = [c[3][0] + off, c[3][1]]; for (let i = 5; i < c.length; i += 2) { const b: Pt = [c[i][0] + off + ((i + n) % 4 < 2 ? 3 : -2), c[i][1]]; p.line(a[0], a[1], b[0], b[1], f); a = b } return a }
      jag(step, 1, bolt); jag(step, 0, spark); const m = c[Math.round(c.length * 0.55)]; p.line(m[0], m[1], m[0] + u * 5, m[1] + 5, spark); p.line(m[0] + u * 5, m[1] + 5, m[0] + u * 4, m[1] + 9, bolt)
    }
    const bough = (at: Pt[], wide: number, end = 2) => before(p, q => tube(q, at, t => wide + (end - wide) * t + Math.sin(t * 20) * 0.5, (a, c, t) => (((Math.round(a + c * 3) + 90) % 9) === 0 ? bark : c > 0.35 ? lit(shade, 1 - t * 0.15) : c < -0.3 ? ivory : mix(bone, hex('#b89a68'), t))))
    const spray = (spots: Pt[]) => spots.forEach(([x, y], n) => { for (let i = 0; i < 9; i++) { const c = chance(n * 5 + i * 3, n + i), a = (i / 9) * 6.283 + c, l = 7 + c * 3, x0 = x + Math.cos(a) * 3.5, y0 = y + Math.sin(a) * 2.4, sway = (i + n) % 3 === 0 ? v : 0; before(p, q => petal(q, [x0, y0], [x0 + Math.cos(a) * l + sway, y0 + Math.sin(a) * l * 0.55 + 3], 5, (t, k) => { const f = fall[Math.floor(c * 9.99) % 5]; return Math.abs(k) < 0.2 && t > 0.2 ? lit(f, 0.75) : f }, 0.36)) } })
    const hang = (a: Pt, b: Pt, sag: number) => { const c: Pt = [(a[0] + b[0]) / 2 + v * 1.5, (a[1] + b[1]) / 2 + sag]; before(p, q => rope(q, curve([a, c, b], 3), 2.6, 2.6, (_t, i) => (i % 6 < 2 ? wine : i % 6 === 3 ? lit(vine, 1.3) : vine))) }
    const ember = (x: number, y: number) => { p.ellipse(x, y, 3.6, 3.4, hex('#3a2320')); p.ellipse(x, y, 2.4, 2.2, hex('#ff7a2c')); p.rect(x - 1, y - 1, 2, 2, hex('#ffe08a')) }
    if (side) {
      const y = 65 + d
      root([[88, y + 2], [92 - s * 4, y + 22], [90 - s * 7, foot - 6 - (s < 0 ? 2 : 0)]], 15, 0.62, 1); root([[32, y + 4], [30 + s * 4, y + 24], [34 + s * 7, foot - 6 - (s > 0 ? 2 : 0)]], 14, 0.62, -1)
      bough([[108, y - 16], [99, y - 30], [84, y - 38], [66, y - 38]], 7); spray([[66, y - 42], [84, y - 46], [98, y - 42]])
      before(p, q => { for (const [a, b] of [[-14, 2], [-12, 10], [-6, 15]]) petal(q, [20, y - 4], [20 + a, y + b + v], 7, t => (t > 0.6 ? coat[3] : coat[2])); shag(q, 54, y - 2, 38, 23) })
      // Broken limbs stand up out of its back.
      for (const [x, a, b] of [[36, -8, -16], [50, -3, -13], [66, 4, -14]]) bough([[x, y - 17], [x + a * 0.4, y - 17 + b * 0.5], [x + a, y - 17 + b]], 6, 2)
      root([[26, y + 4], [22 - s * 4, y + 22], [20 - s * 7, foot - 4 - (s < 0 ? 3 : 0)]], 16, 1, 1); root([[80, y], [84 + s * 4, y + 22], [80 + s * 7, foot - 4 - (s > 0 ? 3 : 0)]], 17, 1, -1)
      before(p, q => shag(q, 84, y - 9, 16, 15))
      hang([137, y - 30], [90, y + 22], 24)
      // The neck, then the skull in profile, looking down its long nose.
      before(p, q => { q.poly([[96, y - 20], [108, y - 23], [118, y - 18], [124, y - 4], [130, y + 8], [127, y + 14], [118, y + 12], [110, y + 3], [100, y + 1], [95, y - 8]], (a, b) => { const k = a - 96 - (b - y + 20) * 0.7; return (Math.round(a * 0.8 - b * 0.6) + 300) % 9 === 0 ? shade : k > 9 ? ivory : k < -4 ? shade : bone }); for (const [a, b, l] of [[126, 12, 7], [122, 11, 9], [117, 9, 8], [112, 5, 7], [106, 1, 6]]) rope(q, [[a, y + b], [a - 1, y + b + l * 0.6], [a + v * 0.6, y + b + l]], 3, 1.2, bone) })
      ember(113, y - 9); p.line(108, y - 14, 118, y - 11, shade); p.rect(125, y + 5, 2, 3, hex('#5a4636')); p.line(112, y + 2, 126, y + 11, hex('#5a4636'))
      bough([[106, y - 19], [94, y - 27], [74, y - 26], [56, y - 32], [38, y - 29]], 8.5); bough([[76, y - 26], [66, y - 36], [52, y - 42]], 5); bough([[110, y - 20], [116, y - 32], [128, y - 38], [142, y - 34]], 7.5); bough([[120, y - 35], [122, y - 44], [130, y - 50]], 4.5); bough([[128, y - 37], [138, y - 27], [146, y - 25]], 4)
      spray([[40, y - 34], [52, y - 46], [64, y - 41], [122, y - 50], [133, y - 49], [141, y - 39]])
      hang([44, y - 28], [26, y + 12], 14); hang([60, y - 29], [82, y + 12], 22); hang([92, y - 24], [84, y + 14], 14)
      return
    }
    const cx = 82, y = 61 + d
    const crown = () => { for (const u of [-1, 1]) { const e = u * (back ? -1 : 1)
      bough(on(cx, u, [[7, y - 17], [20, y - 28], [38, y - 24], [54, y - 30], [69, y - 27]]), 9); bough(on(cx, u, [[24, y - 27], [30, y - 38], [42, y - 45]]), 6); bough(on(cx, u, [[42, y - 25], [53, y - 16], [66, y - 15 + e * 2]]), 5.5); bough(on(cx, u, [[6, y - 19], [8, y - 32], [16, y - 42]]), 5)
      spray(on(cx, u, [[18, y - 46], [31, y - 43], [44, y - 47], [55, y - 38], [66, y - 33], [8, y - 38], [66, y - 17]])) } }
    if (back) {
      for (const u of [-1, 1]) root(on(cx, u, [[24, y + 8], [32, y + 26], [30, foot - 8 - (u * s < 0 ? 2 : 0)]]), 14, 0.62, u)
      crown(); for (const u of [-1, 1]) hang([cx + u * 52, y - 27], [cx + u * 32, y + 8], 16)
      before(p, q => shag(q, cx, y + 8, 38, 30))
      for (const u of [-1, 1]) { bough(on(cx, u, [[20, y - 12], [25, y - 21], [32, y - 27]]), 6, 2); root(on(cx, u, [[20, y + 18], [25, y + 34], [20, foot - 4 - (u * s > 0 ? 4 : 0)]]), 17, 1, u) }
      before(p, q => { for (const [a, b] of [[-8, 18], [8, 18], [0, 24]]) petal(q, [cx, y + 16], [cx + a + v, y + 16 + b], 9, (t, c) => (Math.abs(c) < 0.15 ? coat[1] : t > 0.6 ? coat[4] : coat[3])) })
      hang([cx - 30, y - 6], [cx + 30, y - 8], 16); return
    }
    for (const u of [-1, 1]) root(on(cx, u, [[15, y + 14], [17, y + 32], [12, foot - 9 - (u * s < 0 ? 2 : 0)]]), 13, 0.58, u)
    before(p, q => shag(q, cx, y + 4, 40, 25))
    for (const u of [-1, 1]) { bough(on(cx, u, [[32, y - 8], [39, y - 15], [49, y - 13]]), 6, 2); root(on(cx, u, [[30, y + 4], [38, y + 24], [34, foot - 4 - (u * s > 0 ? 4 : 0)]]), 19, 1, u); before(p, q => shag(q, cx + u * 30, y + 1, 12, 10)) }
    crown()
    for (const u of [-1, 1]) { hang([cx + u * 50, y - 28], [cx + u * 38, y + 22], 12); hang([cx + u * 62, y - 15], [cx + u * 42, y + 32], 14) }
    hang([cx - 38, y + 14], [cx + 38, y + 18], 20)
    before(p, q => {
      for (const [a, b, l] of [[-10, 8, 9], [-6, 16, 11], [-2, 19, 9], [2, 19, 13], [6, 16, 9], [10, 8, 11]]) rope(q, [[cx + a, y + b], [cx + a * 1.1, y + b + l * 0.6], [cx + a + v * 0.7, y + b + l]], 3.4, 1.2, a > 2 ? shade : bone)
      q.poly([[cx - 11, y - 21], [cx - 4, y - 24], [cx + 4, y - 24], [cx + 11, y - 21], [cx + 17, y - 11], [cx + 15, y - 1], [cx + 11, y + 4], [cx + 9, y + 17], [cx + 4, y + 21], [cx - 4, y + 21], [cx - 9, y + 17], [cx - 11, y + 4], [cx - 15, y - 1], [cx - 17, y - 11]], (a, b) => { const k = Math.abs(a + 0.5 - cx); return (Math.round(b * 0.5 + k * 1.4 + Math.sin(b * 0.6) * 1.5) + 90) % 9 === 0 ? shade : a > cx + 8 || b > y + 15 ? lit(bone, 0.82) : k < 4 || b < y - 17 ? ivory : bone })
    })
    for (const u of [-1, 1]) { ember(cx + u * 9, y - 5); p.line(cx + u * 15, y - 11, cx + u * 4, y - 7, hex('#6d5a40')); p.line(cx + u * 15, y - 12, cx + u * 4, y - 8, ivory); p.ellipse(cx + u * 3.5, y + 11, 1.8, 2.8, hex('#4a3830')) }
    p.line(cx, y - 2, cx, y + 6, shade)
  } },

  /** A dragon the color of a bad sunset, fading to green stone at the claws, with ragged quills for wings, a shaggy crimson mane thrown back from a roar, curls of horn on its breast, and spurs of rock that hang in the air about it. */
  spinerockTyrant: { w: 152, h: 120, body: 44, flies: true, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', s = legs(step), v = Math.sin(step * 1.57), w = [0, 5, 0, -5][step % 4]
    const red = hex('#c23226'), flame = hex('#e85c38'), maroon = hex('#711f24'), umber = hex('#7a4934'), clay = hex('#a8694a'), soot = hex('#452c2c'), moss = hex('#707c62'), stone = hex('#a3b698'), claw = hex('#e6ecd2'), maw = hex('#3c0f18')
    const quill = (q: Pixels, arm: Pt[], tips: Pt[], k: number) => {
      const a = curve(arm).reverse(), c = curve(tips, 8), m = tips.length * 2 + 3
      for (let i = m - 1; i >= 0; i--) { const g = i / (m - 1), [x0, y0] = a[Math.round(g * (a.length - 1))], [x1, y1] = c[Math.round(g * (c.length - 1))], r = i % 2 ? 0.84 : 1; petal(q, [x0, y0], [x0 + (x1 - x0) * r, y0 + (y1 - y0) * r], 8.5, (t, n) => lit(Math.abs(n) < 0.16 && t < 0.85 ? maroon : mix(mix(red, umber, Math.min(1, g * 1.25)), i % 2 ? maroon : flame, (i % 2 ? 0.45 : 0.25) * (t < 0.5 ? 1 : 0.5)), (n > 0.5 ? 0.72 : 1) * k), 0.42) }
    }
    const wing = (arm: Pt[], tips: Pt[], k: number) => { before(p, q => quill(q, arm, tips, k)); before(p, q => { quill(q, arm, tips.map(([x, y], i) => { const g = curve(arm).reverse()[Math.round((i / (tips.length - 1)) * 28)]; return [g[0] + (x - g[0]) * 0.42, g[1] + (y - g[1]) * 0.42] as Pt }), k * 0.9); rope(q, arm, 7, 3.4, (_t, i) => lit(i % 6 < 2 ? red : maroon, k)) }) }
    const hide = (k: number): ((a: number, c: number, t: number) => RGB) => (a, c, t) => lit(mix(c < -0.35 ? clay : c > 0.4 ? soot : umber, c > 0.3 ? moss : stone, Math.max(0, t * 1.5 - 0.5)), (Math.round(a) % 7 === 0 ? 0.8 : 1) * k)
    const talon = (q: Pixels, x: number, y: number, u: number, k: number) => { q.ellipse(x, y, 4.4, 3.4, lit(stone, k)); for (const a of [-5, -1, 4]) { rope(q, [[x, y], [x + a + u, y + 3]], 3.4, 2.8, lit(moss, k)); rope(q, [[x + a + u, y + 4], [x + a + u * 2, y + 8]], 2.4, 1, lit(claw, k)) } }
    const limbs = (at: Pt[], wide: number, k: number, u: number) => before(p, q => { const [x, y] = at[at.length - 1]; talon(q, x, y, u, k); tube(q, at, t => wide - t * wide * 0.55, hide(k)) })
    const curl = (x: number, y: number, r: number, u: number) => before(p, q => { q.ellipse(x, y, r, r, clay); const a = Array.from({ length: 14 }, (_, i): Pt => [x + Math.cos(i * 0.62) * u * r * (1 - i / 16) * 0.72, y + Math.sin(i * 0.62) * r * (1 - i / 16) * 0.72]); rope(q, a, 1.2, 1, maroon) })
    const mane = (x: number, y: number, locks: [number, number][], k = 1) => locks.forEach(([a, b], i) => before(p, q => rope(q, [[x, y], [x + a * 0.55, y + b * 0.45 - 2], [x + a + (i % 2 ? v : -v), y + b]], 7, 1, t => lit(t < 0.3 ? maroon : t > 0.72 ? flame : i % 2 ? red : lit(red, 0.84), k))))
    const rocks = (at: [number, number, number, number, number][]) => at.forEach(([x, y, a, b, l], i) => spur(p, x, y + Math.round(Math.sin(step * 1.57 + i * 1.9) * 2), a, b, l))
    const fangs = (q: Pixels, at: Pt[], h: number) => at.forEach(([x, y]) => q.poly([[x - 1.2, y], [x + 1.4, y], [x + 0.2, y + h]], claw))
    if (side) {
      const y = 62
      wing([[78, y - 8], [84, y - 24 - w * 0.5], [80, y - 38 - w]], [[92, 9 - w * 0.4], [80, 7 - w * 0.4], [68, 9 - w * 0.4], [56, 16 - w * 0.4], [50, 26], [52, 36], [60, 46]], 0.68)
      limbs([[36, y + 4], [46 + s * 2, y + 18], [36 + s * 3, y + 30], [42 + s * 3, y + 42]], 13, 0.66, 1); limbs([[80, y + 4], [92 - s * 2, y + 14], [94 - s * 3, y + 25]], 11, 0.66, 1)
      // The tail is a sweep of long hair.
      for (const [a, b] of [[2, 7], [4, 19], [11, 31]]) before(p, q => rope(q, [[30, y], [18, y + 2 + b * 0.3], [a + 3, y + b + v * 2]], 10, 2.6, t => (t > 0.72 ? stone : t > 0.6 ? moss : t > 0.3 ? umber : maroon)))
      before(p, q => tube(q, [[28, y + 1], [44, y - 3], [64, y - 2], [84, y - 2]], t => 20 + Math.sin(t * 3.4 - 0.3) * 4 + t * 4, (a, c) => (c > 0.55 ? soot : c < -0.5 ? red : (Math.round(a + Math.abs(c) * 5) % 9 === 0 ? maroon : c < 0 ? umber : clay))))
      before(p, q => tube(q, [[82, y - 2], [95, y - 12], [101, y - 24], [108, y - 34]], t => 22 - t * 7, (a, c) => (c > 0.3 ? (Math.round(a) % 4 === 0 ? umber : clay) : Math.round(a) % 6 === 0 ? maroon : red)))
      limbs([[32, y + 4], [42 - s * 2, y + 20], [28 - s * 3, y + 33], [34 - s * 3, y + 47]], 17, 1, 1); limbs([[86, y + 4], [100 + s * 2, y + 12], [104 + s * 3, y + 27]], 13, 1, 1)
      curl(94, y + 3, 6, 1); curl(86, y + 9, 5, -1); curl(99, y - 7, 4.5, 1); curl(78, y + 11, 4, 1)
      mane(103, y - 32, [[-22, 14], [-25, 5], [-27, -4], [-23, -12], [-17, -18], [-9, -21]])
      before(p, q => { q.poly([[101, y - 44], [110, y - 47], [121, y - 46], [133, y - 42], [135, y - 38], [131, y - 36], [120, y - 36], [112, y - 32], [122, y - 27], [129, y - 25], [126, y - 21], [113, y - 20], [102, y - 26], [99, y - 36]], (a, b) => (b > y - 28 ? clay : b < y - 43 ? flame : a < 106 ? maroon : red)) })
      p.poly([[112, y - 34], [131, y - 36], [128, y - 26], [121, y - 27], [113, y - 31]], maw); p.poly([[114, y - 31], [124, y - 30], [125, y - 27], [118, y - 28]], hex('#d4566a')); fangs(p, [[130, y - 36], [125, y - 36], [120, y - 35]], 4); for (const a of [127, 122]) p.poly([[a - 1, y - 26], [a + 2, y - 26], [a + 1, y - 30]], claw)
      p.line(112, y - 42, 119, y - 40, maw); p.rect(114, y - 41, 4, 2, hex('#ffd84a')); p.rect(116, y - 41, 1, 2, INK); p.set(131, y - 41, maw)
      mane(106, y - 43, [[-23, -7], [-19, -13], [-11, -16]]); mane(111, y - 22, [[-6, 11], [5, 9], [0, 14]])
      wing([[74, y - 7], [68, y - 24 - w * 0.5], [56, y - 38 - w]], [[62, 8 - w * 0.4], [46, 7 - w * 0.4], [30, 11 - w * 0.4], [17, 18 - w * 0.4], [9, 29], [10, 41], [22, 50], [40, 56]], 1)
      rocks([[132, y + 34, 16, 26, 4], [117, y + 48, 10, 12, -2], [66, y + 45, 13, 19, 3], [140, y + 2, 9, 10, 2]])
      return
    }
    const cx = 76, y = 62, e = back ? -1 : 1
    const wings = () => { for (const u of [-1, 1]) wing(on(cx, u, [[9, y - 10], [22, y - 32 - w * 0.5], [40, y - 42 - w]]), on(cx, u, [[56, 9 - w * 0.4], [66, 15 - w * 0.4], [72, 25], [71, 38], [66, 50], [57, 61], [45, 69], [30, 72]]), u > 0 ? 0.9 : 1) }
    const tail = () => { for (const [a, b] of [[25, 17], [19, 27], [9, 35]]) before(p, q => rope(q, [[cx, y + 12], [cx - e * a * 0.5, y + 18 + b * 0.25], [cx - e * a - v * 2, y + 12 + b]], 8, 3, t => (t > 0.72 ? stone : t > 0.6 ? moss : t > 0.3 ? umber : maroon))) }
    if (!back) { wings(); tail() }
    for (const u of [-1, 1]) if (back) limbs(on(cx, u, [[12, y - 2], [22, y + 7], [20, y + 20 + u * s]]), 11, 0.7, u)
    else limbs(on(cx, u, [[9, y + 14], [16, y + 26 - u * s], [10, y + 36 - u * s], [13, y + 45 - u * s * 2]]), 14, 0.78, u)
    before(p, q => q.poly([[cx - 13, y - 13], [cx + 13, y - 13], [cx + 17, y - 2], [cx + 13, y + 16], [cx + 6, y + 23], [cx - 6, y + 23], [cx - 13, y + 16], [cx - 17, y - 2]], (a, b) => { const k = Math.abs(a + 0.5 - cx); return back ? (k < 3 && (Math.round(b) + 90) % 4 < 2 ? flame : k < 9 - Math.max(0, b - y + 4) * 0.4 ? red : a > cx ? maroon : umber) : k < 8 ? ((Math.round(b + k * 0.4) + 90) % 4 === 0 ? umber : clay) : a > cx ? soot : umber }))
    if (back) {
      for (const u of [-1, 1]) limbs(on(cx, u, [[9, y + 14], [17, y + 24 - u * s], [11, y + 35 - u * s], [14, y + 45 - u * s * 2]]), 16, 1, u)
      tail()
      before(p, q => tube(q, [[cx, y - 8], [cx, y - 22], [cx, y - 36]], t => 20 - t * 5, (a, c) => (Math.abs(c) < 0.2 ? flame : Math.round(a + Math.abs(c) * 4) % 6 === 0 ? maroon : red)))
      wings(); before(p, q => { q.ellipse(cx, y - 40, 10, 9, maroon) })
      mane(cx, y - 42, [[-20, -4], [20, -4], [-17, -13], [17, -13], [-8, -18], [8, -18], [-19, 8], [19, 8], [-13, 18], [13, 18], [-5, 22], [5, 22], [0, 14]])
    } else {
      before(p, q => tube(q, [[cx, y - 8], [cx, y - 20], [cx, y - 32]], t => 18 - t * 3, (a, c) => (Math.abs(c) < 0.5 ? (Math.round(a) % 4 === 0 ? umber : clay) : maroon)))
      for (const u of [-1, 1]) { curl(cx + u * 13, y - 4, 6, u); curl(cx + u * 12, y + 7, 5, -u); curl(cx + u * 9, y - 13, 5, u) }
      for (const u of [-1, 1]) limbs(on(cx, u, [[13, y - 1], [25, y + 9], [21, y + 21 + u * s]]), 12, 1, -u)
      mane(cx, y - 38, [[-19, 14], [19, 14], [-22, 3], [22, 3], [-21, -8], [21, -8], [-15, -16], [15, -16], [-6, -20], [6, -20]])
      before(p, q => { q.poly([[cx - 8, y - 27], [cx + 8, y - 27], [cx + 6, y - 15], [cx, y - 12], [cx - 6, y - 15]], a => (a > cx + 3 ? umber : clay)); q.poly([[cx - 10, y - 44], [cx - 5, y - 50], [cx + 5, y - 50], [cx + 10, y - 44], [cx + 11, y - 36], [cx + 8, y - 27], [cx - 8, y - 27], [cx - 11, y - 36]], (a, b) => (b < y - 46 ? flame : Math.abs(a + 0.5 - cx) < 3 ? flame : a > cx + 6 ? maroon : red)) })
      p.poly([[cx - 7, y - 30], [cx + 7, y - 30], [cx + 5, y - 17], [cx - 5, y - 17]], maw); p.ellipse(cx, y - 19, 3.4, 3, hex('#d4566a')); fangs(p, [[cx - 5, y - 30], [cx + 5, y - 30]], 6); fangs(p, [[cx - 2, y - 30], [cx + 2, y - 30]], 3); for (const u of [-4, 4]) p.poly([[cx + u - 1, y - 17], [cx + u + 1.6, y - 17], [cx + u, y - 21]], claw)
      for (const u of [-1, 1]) { p.line(cx + u * 9, y - 43, cx + u * 3, y - 40, maw); p.rect(u < 0 ? cx - 8 : cx + 4, y - 41, 4, 2, hex('#ffd84a')); p.rect(u < 0 ? cx - 6 : cx + 5, y - 41, 1, 2, INK); p.rect(cx + (u < 0 ? -3 : 2), y - 33, 1, 1, maw) }
    }
    rocks([[cx - e * 52, y + 38, 16, 28, e * 4], [cx + e * 53, y + 36, 18, 30, -e * 4], [cx - e * 34, y + 49, 11, 12, -e * 2], [cx + e * 35, y + 49, 10, 13, e * 2], [cx + e * 65, y + 6, 9, 10, e * 2]])
  } },

  /** The night walking: a tall slim woman of violet, ribbed in black and gold, hooded, with red hair, a bar of gold light for eyes and a broken ring of smoke over her, who from the waist down is a great scaled newt's body under a long rosy belly. */
  moonshadow: { w: 116, h: 124, body: 58, glow: 0.14, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', s = legs(step), d = sink(step), v = Math.sin(step * 1.57), foot = 119
    const violet = hex('#8a4bb0'), rose1 = hex('#d877b8'), blush = hex('#f0a8cc'), plum = hex('#4f2a72'), night = hex('#2a2347'), hood = hex('#3b2f5e'), slate = hex('#4d5384'), scale = hex('#7480b4'), ink = hex('#1b1730'), red = hex('#c92d2a'), ember = hex('#f2602f'), gold = hex('#ffcf4a')
    const scaled = (k: number) => (a: number, c: number): RGB => { const r = (Math.round(a) + 90) % 4, o = (Math.round(c * 4 + (Math.floor((a + 90) / 4) % 2) * 2) + 90) % 4; return lit(r === 0 && o < 2 ? scale : c > 0.45 ? night : o === 3 ? hood : slate, k) }
    const silk: Fill = (x, y) => { const k = (Math.round(x * 1.2 + Math.sin(y * 0.16) * 3) + 200) % 9; return k === 0 ? violet : k < 3 ? blush : rose1 }
    const leg = (at: Pt[], wide: number, k: number, u: number) => before(p, q => { const [x, y] = at[at.length - 1]; for (const a of [-5, 0, 5]) { rope(q, [[x, y], [x + a + u * 2, y + 3]], 3.4, 2, lit(slate, k)); q.set(x + a + u * 2, y + 4, hex('#d8cce8')) } tube(q, at, t => wide * (1 - t * 0.62), scaled(k)) })
    const arm = (at: [Pt, Pt, Pt], u: number, k = 1) => before(p, q => { tube(q, [at[0], at[1]], () => 4.6, (_a, c) => lit(c > 0.3 ? plum : violet, k)); tube(q, [at[1], at[2]], t => 6 - t * 1.4, (a, c) => lit(Math.round(a) % 3 === 0 ? gold : c > 0.2 ? ink : night, k)); const [x, y] = at[2], [a, b] = at[1]; q.poly([[a - u, b - 2], [a + u * 5, b - 6], [a + u * 3, b + 3]], lit(night, k)); q.ellipse(x, y, 2.6, 2.4, lit(rose1, k)); for (const [m, n] of [[6, -2], [7, 1], [5, 4], [1, 5]]) q.line(x, y, x + u * m, y + n, lit(m > 5 ? rose1 : violet, k)) })
    const cloak = (x: number, y: number, u: number) => before(p, q => { for (const [i, [a, b, c]] of ([[22, 29, 16], [42, 2, 14], [34, 17, 18]] as [number, number, number][]).entries()) tube(q, [[x, y + i], [x + u * a * 0.5, y + b * 0.35 - 2 + v * (i - 1)], [x + u * a, y + b - v * 2]], t => c * Math.sqrt(1 - t) + 1 + Math.sin(t * 9 + step * 1.57) * 0.7, (_f, m, t) => (i === 2 && Math.abs(m) < 0.55 ? mix(red, maroon, Math.min(1, t * 1.2)) : m * u < -0.5 ? ink : m * u > 0.4 ? night : hood)) })
    const maroon = hex('#6a1f3a')
    const ribs = (q: Pixels, cx: number, y: number, u: number) => { for (const [i, a] of [[0, 4], [1, 5], [2, 5], [3, 4]] as [number, number][]) { q.line(cx + u * 9 - u * i, y + i * 4, cx + u * (9 - i - a), y + 2 + i * 4, ink, 2); q.line(cx + u * 9 - u * i, y + 2 + i * 4, cx + u * (9 - i - a), y + 4 + i * 4, gold) } }
    if (side) {
      const cx = 72, y = 42 + d
      leg([[cx - 14, 78 + d], [cx - 20 + s * 2, 92], [cx - 14 + s * 5, foot - 5 - (s > 0 ? 2 : 0)]], 14, 0.62, 1); leg([[cx - 34, 86 + d], [cx - 42 - s * 2, 98], [cx - 36 - s * 5, foot - 5 - (s < 0 ? 2 : 0)]], 13, 0.62, 1)
      cloak(cx - 3, y - 12, -1)
      // The newt's back, ridged with thorns down to the tip of its tail.
      before(p, q => { for (const [a, b, l] of [[-12, 66, 7], [-20, 72, 8], [-29, 78, 8], [-38, 85, 8], [-46, 92, 7], [-53, 99, 5]]) q.poly([[cx + a + 4, b + d], [cx + a - l * 0.7, b - l + d], [cx + a - 4, b + 5 + d]], a % 4 ? slate : scale); tube(q, [[cx - 3, 64 + d], [cx - 15, 78 + d], [cx - 32, 90 + d], [cx - 50, 103 + d], [cx - 64, 110 + v]], t => 20 + Math.sin(t * 3.1) * 7 - t * 19, scaled(1)) })
      leg([[cx - 28, 88 + d], [cx - 38 + s * 2, 98], [cx - 28 + s * 5, foot - 4 - (s > 0 ? 3 : 0)]], 15, 1, 1)
      before(p, q => { q.poly([[cx - 6, y + 20], [cx + 4, y + 20], [cx + 11, y + 32], [cx + 12, y + 46], [cx + 6, y + 60], [cx + 5, foot - 5], [cx - 4, foot - 5], [cx - 7, y + 52], [cx - 10, y + 36]], (a, b) => (a < cx - 4 ? violet : (silk as (x: number, y: number) => RGB)(a, b))); for (const a of [0, 5]) q.ellipse(cx + a, foot - 3 - (s > 0 && a ? 1 : 0), 3.4, 2, violet) })
      leg([[cx - 8, 74 + d], [cx + 1 - s * 3, 92], [cx - 3 - s * 5, foot - 4 - (s < 0 ? 3 : 0)]], 17, 1, 1)
      arm([[cx + 3, y + 4], [cx + 11, y + 15], [cx + 20, y + 20 + s]], 1, 0.7)
      before(p, q => { q.poly([[cx - 7, y + 1], [cx + 3, y - 1], [cx + 9, y + 7], [cx + 5, y + 14], [cx + 4, y + 22], [cx - 6, y + 22], [cx - 5, y + 13]], a => (a < cx - 2 ? violet : a > cx + 4 ? blush : rose1)); for (const i of [0, 1, 2, 3]) { q.line(cx - 6, y + 3 + i * 5, cx + 1, y + 6 + i * 5, ink, 2); q.line(cx - 6, y + 5 + i * 5, cx, y + 8 + i * 5, gold) } q.rect(cx - 2, y - 6, 5, 8, violet) })
      for (const [a, b] of [[-15, 10], [-11, 15]]) before(p, q => petal(q, [cx, y - 18], [cx + a, y - 8 + b + v], 10, (t, c) => (t > 0.7 || c < -0.4 ? ember : red)))
      before(p, q => { q.ellipse(cx + 3, y - 14, 8, 9, (a, b) => (b > y - 9 ? violet : a > cx + 7 ? blush : rose1)); q.poly([[cx + 9, y - 14], [cx + 13, y - 10], [cx + 9, y - 8]], rose1) })
      before(p, q => q.poly([[cx + 9, y - 21], [cx + 2, y - 27], [cx - 7, y - 24], [cx - 11, y - 14], [cx - 9, y - 2], [cx - 2, y + 1], [cx - 1, y - 8], [cx + 1, y - 17]], a => (a < cx - 5 ? night : hood)))
      before(p, q => petal(q, [cx + 1, y - 17], [cx - 1, y + 6 + v], 8, (t, c) => (t > 0.75 || c < -0.3 ? ember : red)))
      p.rect(cx + 7, y - 6, 3, 1, plum)
      arm([[cx - 3, y + 4], [cx - 2, y + 17], [cx + 9, y + 22 - s]], 1)
      return
    }
    const cx = 60, y = 42 + d, e = back ? -1 : 1
    if (!back) cloak(cx - e * 3, y - 14, -e)
    const hind = (k: number) => { for (const u of [-1, 1]) leg(on(cx, u, [[10, 84 + d], [34, 88 + d], [38, foot - 6 - (u * s > 0 ? 3 : 0)]]), 15, k, u) }, fore = (k: number) => { for (const u of [-1, 1]) leg(on(cx, u, [[7, 72 + d], [24, 84 + d], [19, foot - 4 - (u * s < 0 ? 4 : 0)]]), 18, k, u) }
    if (back) fore(0.68); else hind(0.68)
    before(p, q => { if (!back) for (const u of [-1, 1]) for (const [a, b] of [[12, 64], [19, 70], [26, 77]]) q.poly([[cx + u * (a - 5), b + 2 + d], [cx + u * (a + 3), b - 5 + d], [cx + u * (a + 3), b + 6 + d]], slate) })
    if (!back) {
      fore(1)
      before(p, q => { q.poly([[cx - 5, y + 20], [cx + 5, y + 20], [cx + 10, y + 30], [cx + 13, y + 45], [cx + 9, y + 60], [cx + 8, foot - 4], [cx - 8, foot - 4], [cx - 9, y + 60], [cx - 13, y + 45], [cx - 10, y + 30]], (a, b) => (Math.abs(a + 0.5 - cx) > 8.5 - (b > y + 56 ? 3 : 0) ? violet : (silk as (x: number, y: number) => RGB)(a, b))); for (const u of [-1, 1]) q.ellipse(cx + u * 5, foot - 2 - (u * s > 0 ? 1 : 0), 4, 2.2, violet) })
    }
    for (const u of [-1, 1]) arm([[cx + u * 9, y + 4], [cx + u * 17, y + 15], [cx + u * 25, y + 23 + u * s]], u, u > 0 ? 0.88 : 1)
    before(p, q => { q.rect(cx - 3, y - 6, 6, 8, violet); q.poly([[cx - 10, y + 3], [cx - 4, y], [cx + 4, y], [cx + 10, y + 3], [cx + 9, y + 10], [cx + 5, y + 21], [cx - 5, y + 21], [cx - 9, y + 10]], a => (back ? (a > cx + 2 ? plum : violet) : a > cx + 5 ? violet : Math.abs(a - cx + 2) < 3 ? blush : rose1)); for (const u of [-1, 1]) ribs(q, cx, y + 4, u) })
    if (back) {
      before(p, q => tube(q, [[cx, y + 20], [cx, y + 36], [cx, y + 52], [cx, y + 62]], t => 13 + t * 26 - (t > 0.8 ? (t - 0.8) * 70 : 0), scaled(1)))
      hind(1)
      before(p, q => tube(q, [[cx, y + 46], [cx + v * 2, y + 60], [cx + 5 + v * 4, y + 70], [cx + 13 + v * 4, y + 75]], t => 17 - t * 14, scaled(1)))
      for (let i = 0; i < 6; i++) before(p, q => q.poly([[cx - 4, y + 29 + i * 6], [cx, y + 21 + i * 6], [cx + 4, y + 29 + i * 6]], i % 2 ? scale : lit(scale, 1.25)))
      cloak(cx + 3, y - 14, 1)
      for (const u of [-1, 1]) before(p, q => petal(q, [cx + u * 5, y - 18], [cx + u * 15, y + 1 + v * u], 12, (t, c) => (t > 0.75 || c < -0.4 ? ember : red)))
      before(p, q => q.poly([[cx, y - 29], [cx + 8, y - 23], [cx + 11, y - 12], [cx + 10, y + 6], [cx + 3, y + 13 + v], [cx - 4, y + 11], [cx - 10, y + 6], [cx - 11, y - 12], [cx - 8, y - 23]], a => ((Math.round(a) + 90) % 6 === 0 ? ink : a > cx + 4 ? night : hood)))
      return
    }
    before(p, q => q.poly([[cx, y - 29], [cx + 9, y - 23], [cx + 13, y - 12], [cx + 11, y + 2], [cx - 11, y + 2], [cx - 13, y - 12], [cx - 9, y - 23]], a => (a > cx + 3 ? night : hood)))
    for (const u of [-1, 1]) before(p, q => petal(q, [cx + u * 4, y - 20], [cx + u * 14, y + 2 + v * u], 14, (t, c) => (t > 0.78 || c * u > 0.5 ? ember : Math.abs(c) < 0.15 ? maroon : red), 0.6))
    before(p, q => { q.ellipse(cx, y - 14, 7.5, 9, a => (a > cx + 3 ? violet : a < cx - 2 ? blush : rose1)); q.poly([[cx - 6, y - 10], [cx + 6, y - 10], [cx + 2, y - 2], [cx - 2, y - 2]], rose1) })
    before(p, q => { for (const u of [-1, 1]) q.poly([[cx, y - 29], [cx + u * 9, y - 23], [cx + u * 10, y - 16], [cx + u * 7, y - 18], [cx, y - 23]], u > 0 ? night : hood) })
    p.rect(cx - 2, y - 6, 4, 1, plum); p.rect(cx - 1, y - 9, 2, 1, violet)
  }, spark(p, view, step) {
    const side = view === 'side', back = view === 'back', d = sink(step), cx = side ? 73 : 60, y = 42 + d, v = Math.sin(step * 1.57), smoke = hex('#cfd6f4'), mist = hex('#8f97c8'), gold = hex('#ffd65a')
    // The ring is broken before and behind her, and trails off in smoke.
    for (let i = 0; i < 64; i++) {
      const a = (i / 64) * 6.283, x = Math.cos(a), z = Math.sin(a); if (Math.abs(x) < 0.34) continue
      const u = cx + x * (side ? 24 : 29), b = y - 24 + z * 6 + v * 0.5; p.rect(u, b - 1, 2, 2, chance(i, step) > 0.35 ? smoke : mist); if (z < 0.2) p.rect(u, b, 2, 1, gold)
      if (i % 5 === step) { p.set(u + Math.sign(x) * 2, b - 3, smoke); p.set(u + Math.sign(x) * 4, b - 4, mist) }
    }
    for (const u of [-1, 1]) for (let k = 0; k < 9; k++) { const q = k / 9; p.rect(cx + u * ((side ? 24 : 29) + k), y - 23 - Math.sin(q * 3 + step * 0.8) * 3, 2, k < 5 ? 2 : 1, k < 5 ? smoke : mist) }
    if (!back) { const l = side ? cx + 4 : cx - 6, n = side ? 7 : 12; p.rect(l, y - 15, n, 3, hex('#ff9a3c')); p.rect(l + 1, y - 15, n - 2, 2, gold); p.rect(l + (side ? 3 : 2), y - 15, 2, 1, WHITE); if (!side) p.rect(l + 8, y - 15, 2, 1, WHITE) }
    for (let i = 0; i < 12; i++) { const a = chance(i, 4) * 92 + 12, b = 112 - ((chance(i, 8) * 50 + step * 5) % 50); p.set(a, b, i % 3 ? hex('#c58af0') : hex('#ff8a6a')) }
  } },
} satisfies Record<string, Beast>
