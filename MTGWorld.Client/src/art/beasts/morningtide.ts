import { type Fill, hex, lit, mix, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, GOLD, INK, legs, sink, slab, WHITE } from './tools.ts'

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
const EDGE = hex('#6f5f9a')
/** A wing of quills: each from somewhere along the arm to its own tip, the first from the wrist and the last from the shoulder, a darker spine between each and the next. */
const quills = (q: Pixels, arm: Pt[], tips: Pt[], wide: number, f: (t: number, i: number) => RGB, far = 1, m = tips.length * 2 - 1) => {
  const a = curve(arm).reverse(), c = curve(tips, 8)
  for (let i = 0; i < m; i++) {
    const g = i / (m - 1), [x0, y0] = a[Math.round(g * (a.length - 1))], [x1, y1] = c[Math.round(g * (c.length - 1))], k = (i % 2 ? 0.88 : 1) * far, x2 = x0 + (x1 - x0) * k, y2 = y0 + (y1 - y0) * k, l = Math.hypot(x2 - x0, y2 - y0) || 1, nx = -(y2 - y0) / l, ny = (x2 - x0) / l
    for (let j = 0; j <= l; j += 0.5) { const t = j / l, r = (wide / 2) * (t < 0.72 ? 0.75 + t * 0.35 : Math.max(0.12, (1 - t) / 0.28)); for (let v = -r; v <= r; v += 0.5) q.set(x0 + ((x2 - x0) * j) / l + nx * v, y0 + ((y2 - y0) * j) / l + ny * v, v > r - 0.9 ? mix(f(t, i), EDGE, 0.55) : f(t, i)) }
  }
}
/** The same odd number for the same place, for leaves, scales and embers. */
const speck = (x: number, y: number, of: number) => { const n = Math.sin(Math.floor(x) * 127.1 + Math.floor(y) * 311.7) * 43758.5; return Math.floor((n - Math.floor(n)) * of) }
/** A thick round limb or tail: lit along one edge, dark along the other, with scales if `rough`. */
const tube = (p: Pixels, at: Pt[], wide: number, end: number, f: RGB, rough = false) => {
  const c = curve(at), hi = lit(f, 1.28), lo = lit(f, 0.58), dot = lit(f, 0.76), skin = (a: RGB, b: RGB): Fill => (rough ? (x, y) => { const k = speck(x, y, 9); return k === 0 ? b : k === 1 ? dot : a } : a)
  for (const [k, o, g] of [[1, 0, skin(lo, dot)], [0.76, 0.24, skin(f, hi)], [0.32, 0.46, skin(hi, lit(f, 1.5))]] as [number, number, Fill][]) c.forEach(([x, y], i) => { const r = (wide + ((end - wide) * i) / (c.length - 1)) / 2; if (r * k >= 0.5) p.ellipse(x - r * o, y - r * o * 0.7, r * k, r * k, g) })
}

/** Morningtide. */
export const MORNINGTIDE = {
  /** No bird at all, but what birds come from: a thicket of a nest full of veined golden eggs that shine, borne along by four great lilac wings turned about it like a pinwheel, with a pair of gulls for company. */
  reveillark: { w: 118, h: 106, body: 46, flies: true, glow: 0.22, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, w = [0, 3, 0, -3][step % 4], cx = side ? 66 : back ? 56 : 62, cy = 54 + [0, 1, 0, -1][step % 4]
    const snow = hex('#f6f1fa'), lilac = hex('#cdbfe2'), mauve = hex('#a08dc4'), leaf = hex('#8a9a3a'), lime = hex('#c5cc62'), moss = hex('#525f26'), night = hex('#343a1c')
    const at = (v: Pt[], f = 0): Pt[] => v.map(([x, y]) => [cx + e * x, Math.max(6, Math.min(101, cy + y + f))])
    const wing = (arm: Pt[], tips: Pt[], f: number, dim: number, wide = 7) => {
      const a = arm.map(([x, y], i) => [x, y + (f * i) / arm.length] as Pt)
      before(p, q => quills(q, at(a), at(tips, f), wide, (t, i) => lit(t > 0.8 ? snow : t > 0.45 ? (i % 4 < 2 ? snow : lit(lilac, 1.15)) : lilac, dim), 1, 17))
      before(p, q => quills(q, at(a), at(tips, f), wide - 0.5, (t, i) => lit(t > 0.72 ? lit(lilac, 1.2) : i % 4 < 2 ? lilac : mauve, dim), 0.6, 13))
      before(p, q => { quills(q, at(a), at(tips, f), 6, (t) => lit(t > 0.6 ? lilac : mauve, dim), 0.3, 9); rope(q, at(a), 6, 4, (t) => lit(t < 0.5 ? mauve : lilac, dim)) })
    }
    const gull = (x: number, y: number, k: number) => { const u = k % 2 ? 2 : -1; p.line(x, y, x - 4, y - 2 - u, snow); p.line(x + 1, y, x + 5, y - 2 - u, lilac); p.rect(x - 1, y, 3, 2, snow); p.rect(x + 2, y, 1, 1, GOLD) }
    // Leaves upon leaves, and the nest's own dark between them.
    const bush = (rx: number, ry: number) => {
      before(p, q => {
        for (let i = 0; i < 30; i++) { const a = (i / 30) * Math.PI * 2, k = 0.92 + speck(i, 3, 9) / 40, r = 3 + speck(i, 7, 3), u = (i + step) % 4 === 0 ? 1 : 0; q.ellipse(cx + Math.cos(a) * rx * k, cy + Math.sin(a) * ry * k + u, r, r - 0.6, (x, y) => [leaf, lime, moss, leaf, lime][speck(x, y - u, 5)]) }
        q.ellipse(cx, cy, rx, ry, (x, y) => { const k = speck(x >> 1, y >> 1, 8), v = (x - cx) / rx * 0.4 + (y - cy) / ry; return v > 0.55 ? (k < 3 ? night : k < 6 ? moss : leaf) : k < 2 ? night : k < 4 ? moss : k < 6 ? leaf : lime })
      })
      for (let i = 0; i < 5; i++) { const x = cx - rx * 0.6 + i * rx * 0.3; rope(p, [[x, cy + ry * 0.9], [x + 2, cy + ry + 4], [x + w * 0.5, cy + ry + 7 + (i % 2) * 3]], 2, 1, (_t, j) => (j % 5 < 3 ? leaf : moss)) }
    }
    const egg = (x: number, y: number, r: number, i: number) => before(p, q => {
      const j = i === step * 2 + 1 ? 1 : 0, X = cx + e * x + j, Y = cy + y - j
      q.ellipse(X, Y, r, r * 0.92, (u, v) => { const t = Math.hypot(u - X + r * 0.3, v - Y + r * 0.3) / r; return t < 0.5 ? hex('#fffbd6') : t < 1 ? hex('#ffe58a') : hex('#e2a83a') })
      // The veins, like twigs seen against a lamp.
      const v = hex('#9a7430'), m = i % 2 ? -1 : 1; if (r > 4) { q.line(X + m * r * 0.5, Y + r * 0.7, X, Y, v); q.line(X, Y, X - m * r * 0.3, Y - r * 0.75, v); q.line(X - m * r * 0.1, Y - 1, X - m * r * 0.75, Y, v); q.line(X + m, Y + 1, X + m * r * 0.8, Y - r * 0.3, v) } else q.line(X + m * 2, Y + r * 0.6, X - m, Y - r * 0.5, v)
    })
    if (side) {
      wing([[6, -12], [18, -24], [18, -40]], [[10, -50], [-2, -48], [-10, -38], [-10, -26], [-4, -12]], w, 0.8)
      wing([[6, 12], [18, 22], [18, 34]], [[10, 49], [0, 47], [-8, 40], [-10, 28], [-4, 14]], -w, 0.8)
      wing([[-6, -10], [6, -26], [0, -43]], [[-44, -48], [-53, -38], [-54, -26], [-46, -14], [-26, -6]], w, 1)
      wing([[-6, 10], [4, 24], [-4, 38]], [[-34, 48], [-46, 42], [-54, 30], [-50, 18], [-28, 8]], -w, 1)
      bush(20, 18); [[-9, -8, 5], [1, -11, 4], [10, -8, 5], [14, 5, 3.6], [-12, 3, 5], [-3, 0, 4], [-4, 10, 4.4], [5, 12, 3.4], [7, 2, 6]].forEach(([x, y, r], i) => egg(x, y, r, i)); gull(106, 24 - w, step); return
    }
    const wings = () => {
      wing([[8, -12], [17, -28], [10, -44]], [[-50, -49], [-54, -39], [-48, -28], [-36, -18], [-18, -8]], w, 0.96, 8)
      wing([[18, -8], [28, -19], [37, -33]], [[44, -49], [50, -42], [53, -31], [50, -19], [38, -6]], w * 0.8, 1, 6)
      wing([[-8, 10], [6, 26], [0, 42]], [[-38, 49], [-50, 43], [-56, 33], [-52, 21], [-30, 8]], -w, 1, 8)
      wing([[18, 8], [34, 15], [43, 30]], [[45, 48], [37, 49], [28, 46], [21, 38], [15, 22]], -w * 0.8, 0.88, 6)
    }
    if (back) {
      // The underside: twigs every way, and the light coming through.
      wings(); bush(28, 20); for (let i = 0; i < 15; i++) { const t = i * 2.4, k = Math.sqrt(i / 15), x = cx + Math.cos(t) * 19 * k, y = cy + Math.sin(t) * 12 * k, u = speck(i, 1, 9) - 4, l = 8 - Math.abs(u) * 0.5; rope(p, [[x - l, y - u], [x, y + 1.5], [x + l, y + u]], 2, 1.2, i % 2 ? hex('#8a683c') : hex('#4a3826')) } for (const [x, y] of [[-9, -5], [6, -8], [10, 4], [-4, 6], [0, -1], [-15, 2], [16, -3]]) p.rect(cx + x, cy + y, 2, 2, hex('#ffe58a'))
    }
    else { wings(); bush(28, 20); [[-9, -11, 5.4], [0, -13, 3.4], [9, -12, 5.4], [18, -7, 5], [-5, -2, 4.6], [-16, 1, 6], [-19, -9, 3.2], [-3, 8, 4.8], [17, 5, 5.4], [8, 12, 3.4], [-12, 11, 3.6], [7, 0, 6.4]].forEach(([x, y, r], i) => egg(x, y, r, i)) }
    gull(cx + e * 30, 9 + w * 0.5, step); gull(cx - e * 48, 52 - w, step + 1)
  }, spark(p, view, step) {
    // One egg, nearly ready, brighter than all the rest.
    const cx = view === 'side' ? 73 : 69, cy = 55 + [0, 1, 0, -1][step % 4], r = [7, 9, 11, 9][step]
    if (view === 'back') return
    for (const [u, v] of [[1, 0], [-1, 0], [0, 1], [0, -1]]) for (let i = 0; i < r; i++) p.set(cx + u * i, cy + v * i, i < r * 0.6 ? WHITE : hex('#fff3b0'))
    for (const [u, v] of [[1, 1], [-1, 1], [1, -1], [-1, -1]]) for (let i = 0; i < r * 0.5; i++) p.set(cx + u * i, cy + v * i, hex('#fffbd6'))
    p.rect(cx - 1, cy - 1, 3, 3, WHITE)
  } },

  /** Three faeries in one knot of mischief: the yellow one with the black thorns of hair, a hand to his cheek at what he has just been told; the gray lady in armor who holds the lance; and the little red one with the long feelers, creeping along below. Curled boots, claws, and wings like old leaves. */
  vendilionClique: { w: 122, h: 102, body: 50, flies: true, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', a = (step * Math.PI) / 2
    const SKIN = [hex('#d6b043'), hex('#98a1b8'), hex('#bd6a3c')], HAIR = [hex('#22201f'), hex('#262a40'), hex('#35242c')], ear = hex('#b03a2c'), steel = hex('#7d8698'), dark = hex('#2e2a30'), brown = hex('#6e4c30'), ocher = hex('#b98a3e'), pane = hex('#dcc99a'), blot = hex('#a07a4e')
    const bob = [0, 1, 2].map(i => Math.round(Math.sin(a + i * 2.1) * 1.3))
    // A wing like a dragonfly's: a long pane, its veins, and a stain or two.
    const wing = (root: Pt, tip: Pt, wide: number, rib: RGB, k = 1) => {
      const f = [0, -4, 0, 4][(step + (k < 1 ? 1 : 0)) % 4], t: Pt = [tip[0], tip[1] + f], l = Math.hypot(t[0] - root[0], t[1] - root[1]), u = (t[0] - root[0]) / l, v = (t[1] - root[1]) / l, g = (s: number, o: number): Pt => [root[0] + u * l * s - v * o * (u < 0 ? -1 : 1), root[1] + v * l * s + u * o * (u < 0 ? -1 : 1)]
      before(p, q => {
        q.poly([root, g(0.3, -wide * 0.25), g(0.75, -wide * 0.42), g(0.96, -wide * 0.25), t, g(0.97, wide * 0.35), g(0.8, wide * 0.62), g(0.45, wide * 0.45)], (x, y) => { const s = ((x - root[0]) * u + (y - root[1]) * v) / l; return lit(s < 0.3 || (s > 0.55 && s < 0.74 && (x * 3 + y * 5) % 11 < 5) || s > 0.93 ? blot : pane, k) })
        for (const o of [-0.3, 0.05, 0.4]) { const [x, y] = g(0.9, wide * o); q.line(root[0], root[1], x, y, lit(rib, k)) }
        const [x, y] = g(0.75, -wide * 0.42); q.line(root[0], root[1], x, y, lit(rib, k), 2)
      })
    }
    const head = (x: number, y: number, who: number, look: 'front' | 'right' | 'back') => {
      const skin = SKIN[who], hair = HAIR[who], lo = lit(skin, 0.68), hi = lit(skin, 1.28), flip = back ? -1 : 1
      const ears = (f: RGB) => before(p, q => { for (const u of look === 'right' ? [-1] : [-1, 1]) { const z = look === 'right' ? x - 2 : x + u * 5; q.poly([[z, y - 2], [z, y + 3], [z + u * 11, y - 5]], f); q.line(z + u, y + 1, z + u * 8, y - 3, lit(f, 0.65)) } })
      const feelers = (f: RGB, high: number) => before(p, q => { for (const u of [-1, 1]) { const z = look === 'right' ? x + 2 + u : x + u * 2, o = look === 'right' ? (u < 0 ? -7 : 9) : u * 8; rope(q, [[z, y - 6], [z + o * 0.4, y - high], [z + o, y - high - 1 + Math.sin(a + u)], [z + o * 1.25, y - high + 4]], 2.6, 1.4, (_t, i) => (i % 7 < 2 ? lit(f, 0.6) : f)) } })
      if (who === 0) before(p, q => { for (const [u, v] of [[-17, -4], [-16, -11], [-10, -15], [-3, -17], [4, -14], [8, -11]]) q.poly([[x - 5, y - 1], [x + 4, y - 6], [x + flip * u + (v % 2 ? Math.sin(a) : 0), y + v]], v % 2 ? hair : hex('#4a3a2a')) })
      if (who === 1) before(p, q => { rope(q, [[x - 4, y - 4], [x - 8, y + 4], [x - 7, y + 14 + Math.sin(a)]], 6, 2, hair); rope(q, [[x + (look === 'right' ? -2 : 4), y - 4], [x + (look === 'right' ? -6 : 8), y + 5], [x + (look === 'right' ? -8 : 9), y + 16 + Math.cos(a)]], 6, 2, lit(hair, 1.25)) })
      if (who === 2) before(p, q => q.poly([[x - 8, y - 3], [x, y - 10], [x + 8, y - 3], [x + (look === 'right' ? 4 : 10), y + 7], [x + 6, y + 3], [x - 6, y + 3], [x - 10, y + 7]], hair))
      ears(who === 1 ? lit(skin, 0.85) : ear); if (who === 1) feelers(hex('#b08a48'), 13); if (who === 2) feelers(ear, 12)
      before(p, q => {
        if (look === 'back') { q.ellipse(x, y, 7, 8, ball(hair, x, y, 7, 8)); for (const u of [-3, 0, 3]) q.line(x + u, y - 5, x + u * 1.3, y + 5, lit(hair, 1.25)); return }
        if (look === 'right') {
          q.poly([[x - 5, y - 6], [x + 2, y - 8], [x + 6, y - 5], [x + 6, y - 2], [x + 9, y + 1], [x + 6, y + 2], [x + 7, y + 4], [x + 5, y + 8], [x + 1, y + 7], [x - 5, y + 3]], u => (u > x + 3 ? hi : u < x - 1 ? lo : skin))
          q.line(x + 2, y - 4, x + 6, y - 3, INK); q.rect(x + 3, y - 2, 3, 2, WHITE); q.rect(x + 5, y - 2, 1, 2, INK); q.line(x + 3, y + 4, x + 6, y + 4, hex('#7a2a26'))
          q.poly([[x - 6, y - 5], [x - 1, y - 9], [x + 5, y - 7], [x + 1, y - 5], [x - 2, y + 1], [x - 6, y + 3]], hair)
        } else {
          q.poly([[x - 5, y - 7], [x + 5, y - 7], [x + 7, y - 2], [x + 5, y + 4], [x + 1, y + 9], [x - 1, y + 9], [x - 5, y + 4], [x - 7, y - 2]], u => (u > x + 2 ? lo : u < x - 3 ? hi : skin))
          q.poly([[x - 7, y - 2], [x - 6, y - 7], [x, y - 10], [x + 6, y - 7], [x + 7, y - 2], [x + 3, y - 6], [x, y - 3], [x - 3, y - 6]], hair)
          for (const u of [-1, 1]) { const l = u < 0 ? x - 5 : x + 2; q.rect(l, y - 1, 3, 2, WHITE); q.rect(l + 1, y - 1, 1, 2, INK); q.line(u < 0 ? l - 1 : l + 3, y - 3, u < 0 ? l + 2 : l, y - 2, INK) }
          q.rect(x - 1, y + 2, 2, 1, lo); q.rect(x - 3, y + 4, 5, 1, hex('#6a2024')); q.rect(x + 2, y + 3, 1, 1, hex('#6a2024')); if (who === 2) q.rect(x - 1, y + 4, 2, 1, WHITE)
        }
        if (who === 1) { q.line(x - 4, y - 7, x + 4, y - 7, hex('#b08a48')); q.rect(x, y - 6, 1, 2, hex('#7fd0e0')) }
      })
    }
    const paw = (q: Pixels, [x, y]: Pt, f: RGB, dx: number, dy: number) => { q.ellipse(x, y, 2.4, 2.4, f); for (const k of [-1, 0, 1]) q.line(x, y, x + dx - k * dy * 0.45, y + dy + k * dx * 0.45, lit(f, k ? 0.8 : 1.1)) }
    // A boot whose toe curls back on itself.
    const boot = (q: Pixels, knee: Pt, heel: Pt, u: number, v: number, f: RGB) => { limb(q, [knee, heel], 6, f, 5); rope(q, [heel, [heel[0] + u * 5, heel[1] + v * 2], [heel[0] + u * 7, heel[1] - v * 5], [heel[0] + u * 2, heel[1] - v * 7]], 5, 1.4, lit(f, 1.15)); q.ellipse(knee[0], knee[1], 3.6, 3.6, lit(f, 1.3)) }
    const lance = (x0: number, y0: number, x1: number, y1: number) => before(p, q => { const k = Math.sign(x1 - x0), z = (y1 - y0) / Math.abs(x1 - x0); q.line(x0, y0, x1 - k * 9, y1 - z * 9, hex('#8a5f38')); q.line(x0, y0 + 1, x1 - k * 9, y1 - z * 9 + 1, hex('#5a3b26')); for (const t of [0.2, 0.42, 0.68]) bar(q, [x0 + (x1 - x0) * t, y0 + 0.5 + (y1 - y0) * t], [x0 + (x1 - x0) * (t + 0.05), y0 + 0.5 + (y1 - y0) * (t + 0.05)], 4, hex('#d0a048')); q.poly([[x1 - k * 10, y1 - z * 10 - 2], [x1, y1 + 0.5], [x1 - k * 10, y1 - z * 10 + 3]], hex('#dfe6f0')) })
    if (side) {
      // All three on the wing, one behind another, off to do somebody a bad turn.
      const fly = (x: number, y: number, who: number, hang: number) => {
        const s = Math.sin(a + who), cloth = [brown, steel, ocher][who], body = [SKIN[0], steel, SKIN[2]][who], foot = [dark, steel, lit(SKIN[2], 0.55)][who]
        wing([x - 9, y + 10], [x - 22, y - 16], 13, [brown, blot, ear][who], 0.8)
        before(p, q => { limb(q, [[x - 14, y + 16], [x - 20, y + 18 + hang * 0.6 - s]], 7, lit(cloth, 0.7), 5); boot(q, [x - 20, y + 18 + hang * 0.6 - s], [x - 30, y + 19 + hang - s], -1, 1, lit(foot, 0.8)) })
        before(p, q => { limb(q, [[x - 1, y + 8], [x - 8, y + 12], [x - 15, y + 17]], 10, ball(body, x - 8, y + 11, 10, 8), 8); if (who === 1) { q.line(x - 6, y + 8, x - 4, y + 15, hex('#c3cad6')); q.line(x - 10, y + 10, x - 9, y + 18, hex('#c3cad6')) } if (who === 0) q.line(x - 8, y + 7, x - 3, y + 14, dark, 2) })
        before(p, q => { limb(q, [[x - 15, y + 17], [x - 13, y + 22 + hang * 0.5 + s]], 9, cloth, 6); boot(q, [x - 13, y + 23 + hang * 0.5 + s], [x - 22, y + 25 + hang + s], -1, 1, foot) })
        wing([x - 8, y + 9], [x - 34, y - 8], 15, [brown, blot, ear][who]); wing([x - 9, y + 11], [x - 35, y + 6], 10, [brown, blot, ear][who])
      }
      fly(77, 24 + bob[1], 1, 6); head(77, 24 + bob[1], 1, 'right'); lance(62, 41 + bob[1], 119, 31 + bob[1]); before(p, q => { limb(q, [[75, 34 + bob[1]], [84, 42 + bob[1]], [93, 36 + bob[1]]], 6, steel, 5); q.ellipse(75, 34 + bob[1], 4.6, 4, lit(steel, 1.3)); q.ellipse(94, 36 + bob[1], 3, 3, SKIN[1]) })
      fly(44, 50 + bob[0], 0, 4); head(44, 50 + bob[0], 0, 'right'); before(p, q => { limb(q, [[42, 60 + bob[0]], [49, 67 + bob[0]], [53, 58 + bob[0]]], 5, SKIN[0], 4); paw(q, [53, 57 + bob[0]], SKIN[0], 0, -4); q.ellipse(42, 60 + bob[0], 4, 3.6, dark) })
      fly(91, 61 + bob[2], 2, 8); before(p, q => { limb(q, [[90, 72 + bob[2]], [97, 78 + bob[2]], [105, 75 + bob[2] + Math.sin(a) * 2]], 5, SKIN[2], 4); paw(q, [106, 75 + bob[2] + Math.sin(a) * 2], SKIN[2], 5, 2); limb(q, [[86, 73 + bob[2]], [92, 83 + bob[2]], [99, 84 + bob[2] - Math.sin(a) * 2]], 5, SKIN[2], 4); paw(q, [100, 84 + bob[2] - Math.sin(a) * 2], SKIN[2], 5, 3) }); head(91, 61 + bob[2], 2, 'right'); return
    }
    // Laid out as they were painted; from behind, the other way about.
    const m = (x: number, y: number, who: number): Pt => { const u = 4 + x * 0.185; return [back ? 122 - u : u, 8 + y * 0.214 + bob[who]] }, e = back ? -1 : 1, s = Math.sin(a)
    const yellow = {
      wings: () => { wing(m(215, 175, 0), m(45, 25, 0), 16, brown); wing(m(210, 190, 0), m(60, 130, 0), 13, brown, 0.85) },
      rest: () => {
        before(p, q => { limb(q, [m(205, 240, 0), m(120, 265, 0)], 8, lit(brown, 0.7), 6); boot(q, m(120, 265, 0), m(45, 285 + s * 14, 0), -e, 1, lit(dark, 0.9)) })
        before(p, q => { limb(q, [m(210, 230, 0), m(125, 205, 0)], 10, brown, 7); boot(q, m(125, 208, 0), m(62, 225 - s * 14, 0), -e, 1, hex('#453a36')) })
        before(p, q => { const [x, y] = m(245, 180, 0); limb(q, [m(262, 140, 0), m(245, 180, 0), m(208, 232, 0)], 13, ball(SKIN[0], x, y, 9, 12), 9); if (back) { q.line(x, y - 7, x + 3, y + 7, lit(SKIN[0], 0.7)) } else { q.line(x - 1, y - 2, x + 4, y, lit(SKIN[0], 0.66)); q.line(x - 4, y + 5, x + 1, y + 7, lit(SKIN[0], 0.66)) } const [u, v] = m(208, 228, 0); q.ellipse(u, v, 4.6, 4, hex('#4a3a34')) })
        const [hx, hy] = m(258, 88, 0); head(hx, hy, 0, back ? 'back' : 'right')
        before(p, q => { limb(q, [m(225, 145, 0), m(222, 210, 0), m(back ? 262 : 285, 165, 0)], 6, SKIN[0], 4.5); limb(q, [m(224, 200, 0), m(265, 180, 0)], 6, dark, 5); if (!back) paw(q, m(290, 140 + s * 6, 0), lit(SKIN[0], 1.15), 1, -5); const [x, y] = m(226, 142, 0); q.ellipse(x, y, 5, 4.6, dark); q.line(x - 3, y - 2, x + 1, y - 4, steel) })
      } }
    const gray = {
      wings: () => { wing(m(415, 130, 1), m(470, -12, 1), 13, blot, 0.9); wing(m(430, 130, 1), m(575, 8, 1), 13, blot) },
      rest: () => {
        before(p, q => { limb(q, [m(345, 235, 1), m(400, 300, 1), m(385 + s * 10, 352, 1)], 7, lit(steel, 0.6), 4); rope(q, [m(385 + s * 10, 355, 1), m(376 + s * 10, 388, 1), m(352 + s * 10, 386, 1)], 5, 1.4, dark) })
        before(p, q => { limb(q, [m(330, 225, 1), m(288, 285, 1)], 9, lit(steel, 0.8), 7); const [x, y] = m(283, 290, 1); limb(q, [[x, y], m(276 - s * 8, 352, 1)], 8, slab(lit(steel, 1.1), x - 4, 9), 5); q.ellipse(x, y, 4.6, 4.2, lit(steel, 1.3)); rope(q, [m(276 - s * 8, 355, 1), m(262 - s * 8, 385, 1), m(235 - s * 8, 380, 1)], 5, 1.4, dark) })
        before(p, q => { const [x, y] = m(375, 165, 1); q.poly([m(325, 115, 1), m(430, 108, 1), m(425, 165, 1), m(385, 235, 1), m(325, 235, 1), m(330, 165, 1)], ball(steel, x, y, 11, 14)); if (!back) { for (const o of [-20, 22]) { const [u, v] = m(375 + o, 148, 1); q.ellipse(u, v, 3.6, 3, lit(steel, 1.25)) } q.line(x, y - 9, x - 3, y + 10, dark); q.line(x - 5, y + 5, x + 5, y + 4, hex('#b08a48')) } else q.line(x, y - 9, x - 1, y + 9, dark) })
        const [hx, hy] = m(352, 72, 1); head(hx, hy, 1, back ? 'back' : 'front')
        const A = m(372, 20 + s * 6, 1), B = m(624, 72 - s * 6, 1), h = m(545, 62 - s * 3, 1); lance(A[0], A[1], B[0], B[1])
        before(p, q => { limb(q, [m(425, 122, 1), m(480, 105, 1), h], 6, slab(steel, h[0] - 24, 30), 5); const [x, y] = m(425, 118, 1); q.ellipse(x, y, 5, 4.6, lit(steel, 1.3)); q.rect(x - 2, y, 4, 1, dark); q.ellipse(h[0], h[1], 3.2, 3.2, SKIN[1]); q.rect(h[0] - 2, h[1], 4, 1, lit(SKIN[1], 0.6)) })
      } }
    const red = {
      wings: () => { wing(m(430, 215, 2), m(612, 130, 2), 13, ear); wing(m(425, 220, 2), m(606, 200, 2), 12, ear, 0.9) },
      rest: () => {
        before(p, q => { limb(q, [m(515, 255, 2), m(490, 325, 2)], 8, lit(ocher, 0.65), 5); limb(q, [m(490, 325, 2), m(440, 385 - s * 8, 2)], 4.5, lit(SKIN[2], 0.55), 4); paw(q, m(435, 388 - s * 8, 2), lit(SKIN[2], 0.5), -4 * e, 4) })
        before(p, q => { const [x, y] = m(450, 225, 2); limb(q, [m(385, 232, 2), m(450, 232, 2), m(515, 250, 2)], 9, ball(SKIN[2], x, y, 15, 8), 9) })
        before(p, q => { limb(q, [m(512, 250, 2), m(572, 305, 2)], 11, (x, y) => ((Math.round(x + y * 2) + 90) % 6 < 1 ? lit(ocher, 0.6) : ocher), 8); limb(q, [m(572, 308, 2), m(530, 355, 2), m(560 + s * 10, 418, 2)], 5, lit(SKIN[2], 0.6), 4); paw(q, m(563 + s * 10, 425, 2), dark, 4 * e, 4); paw(q, m(555 + s * 10, 428, 2), dark, -5 * e, 2) })
        before(p, q => { limb(q, [m(455, 245, 2), m(500, 290, 2), m(478, 335 + s * 6, 2)], 5, lit(SKIN[2], 0.85), 4); paw(q, m(476, 340 + s * 6, 2), SKIN[2], -2 * e, 5) })
        const [hx, hy] = m(338, 212, 2); head(hx, hy, 2, back ? 'back' : 'front')
        before(p, q => { limb(q, [m(405, 240, 2), m(440, 285, 2), m(382, 306 - s * 6, 2)], 5.5, SKIN[2], 4); paw(q, m(376, 306 - s * 6, 2), lit(SKIN[2], 1.1), -5 * e, 2) })
      } }
    if (back) { red.rest(); gray.rest(); yellow.rest(); red.wings(); gray.wings(); yellow.wings() }
    else { yellow.wings(); gray.wings(); gray.rest(); yellow.rest(); red.wings(); red.rest() }
  } },

  /** The elf with the ram's horns, grand and grave beneath them: black hair to the waist, a bodice of dark leaves, a long mottled gown, a staff like a black root with an eye in its crook, and a finger raised at somebody. A red-winged faerie hovers about the staff. */
  maralen: { w: 104, h: 106, body: 60, paint(p, view, step) {
    const s = legs(step), d = sink(step), back = view === 'back', side = view === 'side', foot = 103, w = [0, 1, 0, -1][step % 4]
    const skin = hex('#c9975a'), pale = hex('#ecca8c'), shade = hex('#8c5c38'), horn = hex('#c8aa78'), ridge = hex('#7d6038'), hair = hex('#1d1a22'), gloss = hex('#3c3a4c'), leaf = hex('#2f4a34'), rim = hex('#7f9a58'), night = hex('#1b2a22'), tawny = hex('#b08a48'), rust = hex('#7a5230'), root = hex('#33272a')
    const flesh = (x: number): Fill => u => (u < x - 2 ? pale : u > x + 2 ? shade : skin)
    const ram = (at: Pt[], t = 1, wide = 9) => before(p, q => rope(q, at, wide, 1.8, (_u, i) => lit(i % 5 === 0 ? ridge : i % 5 === 1 ? lit(horn, 1.25) : horn, t)))
    const gown = (x: number, top: number, half: number, hem: number) => {
      for (const u of [-1, 1]) before(p, q => { const k = u * s > 0 ? 1 : 0; q.rect(x + u * 4 - 3 + (side ? 2 + u * s * 3 : 0), foot - 1 - k, 7, 3, hex('#4a3428')) })
      before(p, q => { q.poly([[x - half, top], [x + half, top], [x + half + 1, top + 10], [x + hem + w, foot - 3], [x + hem * 0.4 + w, foot - 1], [x - hem * 0.3 + w, foot - 2], [x - hem + w, foot - 1], [x - half - 1, top + 10]], (u, v) => { const k = speck((u + (v >> 2)) >> 1, v / 3, 7), t = (u - x) / half; return k === 0 ? rust : k === 1 ? hex('#d8b468') : t > 0.55 ? lit(tawny, 0.68) : t < -0.5 ? lit(tawny, 1.18) : tawny }) })
      // Dark leaves over it, ragged where they end.
      before(p, q => { q.poly([[x + half * 0.1, top - 1], [x + half + 1, top - 1], [x + half + 4, top + 14], [x + half + 5 + w, top + 28], [x + half + w, top + 23], [x + half * 0.7 + w, top + 32], [x + half * 0.3, top + 15]], (u, v) => ((Math.round(u * 2 - v * 0.5) + 90) % 8 < 1 ? rim : u > x + half ? night : leaf)); q.poly([[x - half - 1, top - 1], [x - half * 0.2, top - 1], [x - half * 0.6, top + 8], [x - half - 2 + w, top + 18], [x - half - 3, top + 8]], leaf); rope(q, [[x + half * 0.2, top + 4], [x + half * 0.8, top + 9], [x + half * 0.2, top + 13]], 3, 1.5, hex('#8a4a5c')) })
    }
    const staff = (x: number, y: number, u: number) => {
      before(p, q => { rope(q, [[x - u * 5, y + 1], [x - u * 1, y - 3], [x + u * 5, y + 1], [x + u * 5, y + 11], [x + u * 6, y + 25], [x + u * 10, y + 38], [x + u * 15, y + 50], [x + u * 16, foot]], 6, 3.4, (_t, i) => (i % 9 < 2 ? hex('#5a4844') : root)); rope(q, [[x + u * 6, y + 16], [x + u * 10, y + 13], [x + u * 9, y + 8]], 2.6, 1, root) })
      before(p, q => { q.ellipse(x - u * 4, y + 1, 4.2, 4, root); q.ellipse(x - u * 4, y + 1, 2.8, 2.8, hex('#3d6a68')); q.rect(x - u * 4 - 1, y - 1, 2, 1, hex('#b8e0d8')) })
    }
    const imp = (x: number, y: number, u: number) => {
      const f = [-3, 2, -3, 2][step], Y = y + w
      before(p, q => { for (const [i, j, c] of [[-15, -5, hex('#e8dcc0')], [-12, -11, hex('#b0482a')], [13, -5, hex('#e8dcc0')], [15, -13, hex('#c0512c')]] as [number, number, RGB][]) q.poly([[x, Y - 1], [x + u * i * 0.6, Y + j + f - 2], [x + u * i, Y + j + f], [x + u * i * 0.7, Y + j + f + 4]], (b) => (b % 3 ? c : lit(c, 0.75))) })
      before(p, q => { q.line(x, Y + 5, x - u * 3, Y + 11, hex('#5a3428'), 2); q.line(x + 1, Y + 5, x + u * 3, Y + 12 - f * 0.4, hex('#5a3428'), 2); q.rect(x - 2, Y - 1, 4, 5, hex('#c08a50')); q.rect(x - 2, Y + 3, 5, 4, hex('#a86a38')); q.line(x + u * 2, Y, x + u * 7, Y + 3, hex('#c08a50')) })
      before(p, q => { q.ellipse(x, Y - 4, 3.4, 3.2, hex('#2a2024')); if (!back) { q.rect(x + (u > 0 ? 0 : -4), Y - 5, 4, 4, hex('#d8a468')); q.rect(x + u * 2, Y - 4, 1, 2, INK) } q.line(x - 1, Y - 7, x - 3, Y - 9, INK); q.line(x + 1, Y - 7, x + 3, Y - 9, INK) })
    }
    const hand = (q: Pixels, x: number, y: number) => { q.ellipse(x, y, 3, 2.6, skin); for (const k of [-1, 1]) q.rect(x - 2, y + k, 5, 1, shade) }
    if (side) {
      const x = 40, hx = 44, hy = 27 + d
      before(p, q => { limb(q, [[x + 2, 47 + d], [x + 15, 55 + d], [x + 24, 46 + d]], 5, shade, 4); q.line(x + 24, 45 + d, x + 30 + w, 40 + d - w, skin, 2); q.ellipse(x + 24, 45 + d, 2.8, 2.6, skin) })
      before(p, q => { q.poly([[hx - 9, hy - 5], [hx, hy - 8], [hx - 1, hy + 10], [x - 1, 58], [x - 4 - w, 76], [x - 9 - w, 70], [x - 12 - w, 74], [x - 11, 50], [hx - 12, hy + 8]], u => ((Math.round(u) + 90) % 5 < 1 ? gloss : hair)) })
      gown(x, 61, 7, 11)
      before(p, q => { q.poly([[x - 6, 44 + d], [x + 2, 41 + d], [x + 7, 47 + d], [x + 6, 54 + d], [x + 6, 64], [x - 6, 64]], (u, v) => (u > x + 4 ? rim : (Math.round(u - v) + 90) % 7 < 1 ? night : leaf)) })
      before(p, q => q.poly([[hx - 3, hy + 5], [hx + 3, hy + 6], [x + 5, 44 + d], [x - 2, 44 + d]], skin))
      before(p, q => { q.poly([[x - 7, 46 + d], [x - 4, 40 + d], [x + 8, 43 + d], [x + 5, 47 + d]], leaf); q.line(x - 4, 40 + d, x + 7, 43 + d, rim); q.poly([[x - 5, 42 + d], [x - 1, 41 + d], [x - 5, 36 + d]], leaf) })
      ram([[hx + 4, hy - 8], [hx + 9, hy - 13], [hx + 14, hy - 7], [hx + 13, hy + 2]], 0.72, 6)
      before(p, q => { q.poly([[hx - 5, hy - 8], [hx + 4, hy - 10], [hx + 8, hy - 6], [hx + 8, hy - 2], [hx + 11, hy + 2], [hx + 8, hy + 3], [hx + 9, hy + 5], [hx + 7, hy + 9], [hx + 2, hy + 8], [hx - 5, hy + 2]], u => (u > hx + 5 ? pale : u < hx ? shade : skin)); q.line(hx + 4, hy - 5, hx + 8, hy - 4, INK); q.rect(hx + 5, hy - 3, 3, 2, INK); q.rect(hx + 7, hy - 3, 1, 1, hex('#e8d8a0')); q.rect(hx + 6, hy + 5, 3, 1, hex('#8a3a34')); q.poly([[hx - 7, hy - 7], [hx, hy - 12], [hx + 5, hy - 10], [hx, hy - 5], [hx - 1, hy + 4], [hx - 7, hy + 6]], hair) })
      before(p, q => { q.poly([[hx, hy], [hx - 1, hy + 4], [hx - 13, hy - 3]], skin) })
      ram([[hx + 1, hy - 10], [hx - 6, hy - 15], [hx - 14, hy - 8], [hx - 14, hy + 3], [hx - 6, hy + 9], [hx + 2, hy + 7]], 1, 10)
      staff(68, 34 + w * 0.5, -1); before(p, q => { limb(q, [[x, 48 + d], [x + 8, 62 + d], [x + 20, 66 + d]], 5.5, flesh(x + 8), 4); hand(q, x + 21, 66 + d) }); imp(79, 27, -1); return
    }
    const cx = back ? 46 : 58, e = back ? -1 : 1, X = (u: number) => cx + e * u, hy = 27 + d
    const arms = () => {
      staff(X(-34), 35 + w * 0.5, e)
      before(p, q => { limb(q, [[X(-9), 48 + d], [X(-16), 61 + d], [X(-26), 69 + d]], 5.5, back ? skin : flesh(X(-13)), 4); hand(q, X(-26.5), 70 + d) })
      // The finger, which has a good deal to say.
      const h: Pt = [X(25), 47 + d - w]
      before(p, q => { limb(q, [[X(9), 48 + d], [X(16), 62 + d], h], 5.5, back ? shade : flesh(X(15)), 4); q.ellipse(h[0], h[1], 3.4, 2.8, skin); q.line(h[0], h[1] - 2, h[0] + e * 8, h[1] - 5 - w, back ? skin : pale, 2); q.line(h[0] + e, h[1] + 1, h[0] + e * 5, h[1] + 1, shade); if (!back) q.rect(h[0] - 1, h[1], 4, 1, shade) })
      imp(X(-33), 25, e)
    }
    const horns = () => { for (const u of [-1, 1]) ram([[cx + u * 3, hy - 10], [cx + u * 10, hy - 15], [cx + u * 18, hy - 11], [cx + u * 21, hy], [cx + u * 18, hy + 9], [cx + u * 12, hy + 14]], u * e > 0 ? 0.88 : 1, 9.5) }
    const ears = () => { for (const u of [-1, 1]) before(p, q => q.poly([[cx + u * 5, hy - 2], [cx + u * 5, hy + 3], [cx + u * 14, hy - 5]], u > 0 ? shade : skin)) }
    if (back) {
      arms(); gown(cx, 61, 8, 12); before(p, q => q.poly([[cx - 10, 45 + d], [cx + 10, 45 + d], [cx + 7, 56 + d], [cx + 9, 64], [cx - 9, 64], [cx - 7, 56 + d]], slab(leaf, cx - 10, 20)))
      before(p, q => { q.poly([[cx - 11, 47 + d], [cx - 7, 41 + d], [cx + 7, 41 + d], [cx + 11, 47 + d]], leaf); q.line(cx - 7, 41 + d, cx + 7, 41 + d, rim) }); ears()
      before(p, q => { q.poly([[cx - 8, hy - 5], [cx - 4, hy - 11], [cx + 4, hy - 11], [cx + 8, hy - 5], [cx + 9, hy + 12], [cx + 8 + w, 62], [cx + 5 + w, 74], [cx + 2 + w, 67], [cx - 3 + w, 78], [cx - 6 + w, 68], [cx - 9 + w, 72], [cx - 9, hy + 12]], u => ((Math.round(u - cx) + 90) % 5 < 1 ? gloss : hair)) }); horns(); return
    }
    before(p, q => q.poly([[cx - 8, hy - 6], [cx + 9, hy - 6], [cx + 12, hy + 10], [cx + 13 + w, 60], [cx + 11 + w, 74], [cx + 8 + w, 66], [cx - 7, 50], [cx - 9, hy + 8]], u => ((Math.round(u) + 90) % 5 < 1 ? gloss : hair)))
    gown(cx, 61, 8, 12)
    before(p, q => q.poly([[cx - 3, hy + 6], [cx + 3, hy + 6], [cx + 5, 43 + d], [cx + 10, 46 + d], [cx + 9, 51 + d], [cx - 9, 51 + d], [cx - 10, 46 + d], [cx - 5, 43 + d]], flesh(cx - 1)))
    before(p, q => { q.poly([[cx - 9, 50 + d], [cx - 4, 47 + d], [cx, 48 + d], [cx + 4, 47 + d], [cx + 9, 50 + d], [cx + 6, 57 + d], [cx + 8, 65], [cx - 8, 65], [cx - 6, 57 + d]], (u, v) => (u < cx - 5 ? lit(rim, 0.8) : (Math.round(Math.abs(u - cx) + v) + 90) % 7 < 1 ? rim : u > cx + 4 ? night : leaf)); q.line(cx - 8, 50 + d, cx - 4, 47 + d, rim); q.line(cx + 4, 47 + d, cx + 8, 50 + d, rim); q.line(cx - 1, 52 + d, cx - 1, 63, night); q.rect(cx - 4, 47 + d, 8, 1, rim) })
    before(p, q => { for (const u of [-1, 1]) { q.poly([[cx + u * 2, 45 + d], [cx + u * 5, 40 + d], [cx + u * 13, 41 + d], [cx + u * 11, 47 + d]], leaf); q.line(cx + u * 5, 41 + d, cx + u * 12, 42 + d, rim) } })
    arms(); ears()
    before(p, q => { q.poly([[cx + 5, hy - 4], [cx + 9, hy], [cx + 9, hy + 14], [cx + 8 + w, 58], [cx + 4 + w, 64], [cx + 4, hy + 15]], u => ((Math.round(u) + 90) % 4 < 1 ? gloss : hair)) })
    before(p, q => {
      q.poly([[cx - 6, hy - 8], [cx + 6, hy - 8], [cx + 7, hy - 2], [cx + 5, hy + 5], [cx + 2, hy + 10], [cx - 2, hy + 10], [cx - 5, hy + 5], [cx - 7, hy - 2]], u => (u > cx + 2 ? shade : u < cx - 3 ? pale : skin)); q.poly([[cx - 8, hy - 1], [cx - 7, hy - 9], [cx, hy - 12], [cx + 7, hy - 9], [cx + 8, hy - 1], [cx + 5, hy - 5], [cx, hy - 8], [cx - 5, hy - 5]], hair)
      for (const u of [-1, 1]) { const l = u < 0 ? cx - 6 : cx + 2; q.line(u < 0 ? l - 1 : l + 4, hy - 4, u < 0 ? l + 3 : l, hy - 2, INK); q.rect(l, hy - 1, 4, 2, INK); q.rect(l + 1, hy, 1, 1, hex('#f0e0a8')) } q.rect(cx - 1, hy + 1, 2, 3, lit(skin, 1.15)); q.rect(cx - 2, hy + 6, 4, 1, hex('#8a3a34')); q.rect(cx - 1, hy + 7, 2, 1, hex('#a85248'))
    }); horns()
  } },

  /** A giant in a foul temper: a great red nose, a scowl, white hair streaming behind him, no shirt, patched green breeches with a torn-up tree through the belt, and a chain in his fist at whose other end a burning boulder flies, smoke and all. */
  countrysideCrusher: { w: 130, h: 106, body: 42, glow: 0.06, paint(p, view, step) {
    const s = legs(step), d = sink(step), back = view === 'back', side = view === 'side', w = [0, 2, 0, -2][step % 4], foot = 104, a = (step * Math.PI) / 2
    const skin = hex('#d99a78'), pink = hex('#c8694e'), lo = hex('#9a5a48'), hi = hex('#f6cfa8'), hair = hex('#e9dcc0'), ash = hex('#b39f80'), cloth = hex('#6b6a38'), patch = hex('#94854a'), dim = hex('#3f4024'), iron = hex('#59616b'), leather = hex('#6e4a30')
    const flesh = (x: number, y: number, rx: number, ry: number, t = 1): Fill => (u, v) => { const k = ((u - x) / rx) * 0.5 + ((v - y) / ry) * 0.8; return lit(k < -0.5 ? hi : k > 0.5 ? lo : skin, t) }
    // Links as long as a hand: one seen flat, the next on edge.
    const links = (q: Pixels, at: Pt[]) => { const c = curve(at, 20); let far = 9, n = 0, b = c[0]; c.forEach((m, i) => { far += i ? Math.hypot(m[0] - b[0], m[1] - b[1]) : 0; b = m; if (far < 4.2) return; far = 0; const z = c[Math.min(c.length - 1, i + 3)], y = c[Math.max(0, i - 3)], l = Math.hypot(z[0] - y[0], z[1] - y[1]) || 1, u = (z[0] - y[0]) / l, v = (z[1] - y[1]) / l; if (n++ % 2) bar(q, [m[0] - u * 3, m[1] - v * 3], [m[0] + u * 3, m[1] + v * 3], 2, lit(iron, 1.35)); else { bar(q, [m[0] - u * 3.2, m[1] - v * 3.2], [m[0] + u * 3.2, m[1] + v * 3.2], 5, iron); bar(q, [m[0] - u * 1.4, m[1] - v * 1.4], [m[0] + u * 1.4, m[1] + v * 1.4], 1.6, INK) } }) }
    const smoke = (at: Pt[], wide: number) => before(p, q => { const c = curve(at, 5), n = c.length - 1; c.forEach(([x, y], i) => { const t = i / n, r = 2.5 + wide * t, j = Math.sin(i * 2.3 + a) * 2; q.ellipse(x + j, y + Math.cos(i * 1.7 + a) * 2, r, r * 0.9, (u, v) => { const k = speck(u >> 1, v >> 1, 6), g = (v - y) / r; return speck(u + step, v, 40) === 0 ? hex('#ff9a34') : g < -0.3 ? (k < 2 ? hex('#8a7a6c') : hex('#6d5f56')) : k < 2 ? hex('#3a302e') : hex('#544840') }) }) })
    const boulder = (x: number, y: number, r: number) => before(p, q => {
      for (let i = 0; i < 13; i++) { const g = (i / 13) * 6.283 + step * 0.35, k = r * (0.2 + speck(i, 5, 4) * 0.035); q.ellipse(x + Math.cos(g) * r * 0.84, y + Math.sin(g) * r * 0.84, k, k, i % 2 ? hex('#a8621e') : hex('#7c4418')) }
      q.ellipse(x, y, r * 0.9, r * 0.9, (u, v) => { const k = ((u - x) * 0.5 + (v - y)) / r; return k < -0.35 ? hex('#ffc24a') : k > 0.5 ? hex('#a8501a') : hex('#ee8f2a') })
      for (let i = 0; i < 21; i++) { const g = i * 2.4 + step * 0.35, m = Math.sqrt((i + 0.4) / 21) * r * 0.9, u = x + Math.cos(g) * m, v = y + Math.sin(g) * m, k = r * (0.14 + speck(i, 9, 4) * 0.028) * (m > r * 0.75 ? 0.8 : 1); q.ellipse(u - 0.6, v - 0.6, k + 1.2, k + 1, (c, b) => { const g = ((c - x) * 0.5 + b - y) / r; return g < -0.45 ? hex('#ffd060') : g < 0.35 ? hex('#ee9a30') : hex('#b85c1e') }); q.ellipse(u, v, k, k * 0.9, hex('#6a3416')); q.ellipse(u + 0.6, v + 0.6, k * 0.72, k * 0.66, hex('#22130f')) }
    })
    const leg = (x: number, x1: number, lift: number, t: number, toe: number) => before(p, q => {
      const f = foot - lift; limb(q, [[x1, 92 - lift * 0.5], [x1, f - 4]], 9, flesh(x1, 94, 6, 10, t), 8); q.ellipse(x1 + toe * 4, f - 3, 8, 4, flesh(x1 + toe * 3, f - 3, 9, 5, t)); for (const u of toe ? [5, 8, 11] : [-5, -2, 1, 4]) q.rect(x1 + (toe || 1) * u, f - 2, 2, 2, lit(hi, t))
      limb(q, [[x, 70 + d], [(x + x1) / 2 + toe * 2, 81 + d * 0.5], [x1, 91 - lift * 0.5]], 17, (u, v) => lit((Math.round(u + v * 2) + 190) % 13 < 1 ? dim : u > (x + x1) / 2 + 4 ? lit(cloth, 0.72) : cloth, t), 13)
      const kx = (x + x1) / 2 + toe * 3 - 3; q.rect(kx, 79 + d, 7, 6, lit(patch, t)); for (let i = 0; i < 7; i += 2) { q.rect(kx + i, 78 + d, 1, 1, lit(dim, t)); q.rect(kx + i, 85 + d, 1, 1, lit(dim, t)) } for (let i = -6; i < 6; i += 3) q.poly([[x1 + i, 90 - lift * 0.5], [x1 + i + 3, 90 - lift * 0.5], [x1 + i + 1, 96 - lift * 0.5]], lit(cloth, t * 0.8))
    })
    const belt = (x: number, half: number) => before(p, q => { q.poly([[x - half, 64 + d], [x + half, 64 + d], [x + half + 1, 74 + d], [x - half - 1, 74 + d]], (u, v) => ((Math.round(u + v * 2) + 190) % 13 < 1 ? dim : u > x + half * 0.4 ? lit(cloth, 0.74) : cloth)); q.rect(x - half, 65 + d, half * 2, 3, leather); for (let u = -half; u < half; u += 4) q.rect(x + u, 66 + d, 2, 1, ash) })
    // A tree he met on the way, head down, with its roots in the air.
    const tree = (x: number, y: number, u: number) => before(p, q => { const r = hex('#cfc8b4'); rope(q, [[x - u * 5, y - 5], [x, y], [x + u * 3, y + 5]], 4.5, 3.4, hex('#9a8c74')); for (const [i, j] of [[-7, 12], [-2, 15], [4, 16], [9, 13], [13, 8]]) { rope(q, [[x + u * 2, y + 4], [x + u * i * 0.6, y + j * 0.6], [x + u * i + Math.sin(a + i) * 0.8, y + j]], 2.4, 1, r); q.line(x + u * i * 0.7, y + j * 0.7, x + u * (i + 3), y + j - 1, r) } })
    const mane = (x: number, y: number, u: number) => before(p, q => { for (let i = 0; i < 7; i++) { const k = Math.sin(a + i * 0.9) * 2; rope(q, [[x + u * 2, y - 8 + i * 2.2], [x + u * 14, y - 15 + i * 3 + k * 0.5], [x + u * 25, y - 14 + i * 4 + k], [x + u * (37 - Math.abs(i - 2) * 3), y - 20 + i * 5 + k * 1.5]], 7, 1, i % 3 === 1 ? ash : i % 3 === 2 ? hair : lit(hair, 1.3)) } })
    const fist = (q: Pixels, x: number, y: number, t = 1) => { q.ellipse(x, y, 7, 6, flesh(x, y, 7, 6, t)); if (!back) for (const k of [-3, 0, 3]) q.rect(x - 5, y + k, 7, 1, lit(lo, t)) }
    const cuff = (q: Pixels, [x0, y0]: Pt, [x1, y1]: Pt) => { const m = (t: number): Pt => [x0 + (x1 - x0) * t, y0 + (y1 - y0) * t]; bar(q, m(0.45), m(0.85), 12, leather, 11); for (const t of [0.52, 0.66, 0.8]) bar(q, m(t), m(t + 0.05), 12, ash, 11.5) }
    if (side) {
      const x = 62, hx = 78, hy = 27 + d, bx = 24 + w, by = 28 - w * 1.5
      leg(x + 2, x + 5 + s * 11, s > 0 ? 3 : 0, 0.72, 1)
      before(p, q => { limb(q, [[x + 8, 46 + d], [x + 24, 55 + d], [x + 33, 46 + d]], 10, flesh(x + 20, 52, 14, 9, 0.75), 9); fist(q, x + 34, 45 + d, 0.8) })
      smoke([[x + 4, 64], [x - 10, 56], [x - 24, 44], [bx + 6, by + 8]], 8); boulder(bx, by, 18); mane(hx - 7, hy, -1)
      before(p, q => q.poly([[x - 12, 48 + d], [x - 4, 38 + d], [x + 10, 36 + d], [x + 17, 44 + d], [x + 14, 56 + d], [x + 15, 67 + d], [x - 10, 67 + d]], flesh(x + 1, 52 + d, 17, 17)))
      leg(x, x - 3 - s * 11, s < 0 ? 3 : 0, 1, 1); belt(x + 2, 13); tree(x + 9, 69 + d, 1)
      before(p, q => {
        q.poly([[hx - 9, hy - 6], [hx - 5, hy - 14], [hx + 5, hy - 15], [hx + 10, hy - 9], [hx + 12, hy - 3], [hx + 17, hy + 3], [hx + 16, hy + 7], [hx + 11, hy + 7], [hx + 13, hy + 11], [hx + 9, hy + 17], [hx, hy + 15], [hx - 8, hy + 6]], flesh(hx, hy, 14, 17)); q.ellipse(hx + 14, hy + 4, 4.6, 4, ball(pink, hx + 14, hy + 4, 4.6, 4))
        q.poly([[hx + 4, hy - 6], [hx + 13, hy - 2], [hx + 12, hy], [hx + 4, hy - 3]], hair); q.rect(hx + 7, hy - 1, 4, 2, WHITE); q.rect(hx + 9, hy - 1, 2, 2, hex('#2a4a6a')); q.line(hx + 7, hy + 11, hx + 12, hy + 10, hex('#6a2a26')); q.rect(hx + 10, hy + 9, 2, 2, WHITE); q.line(hx + 3, hy - 10, hx + 8, hy - 10, lo)
        q.poly([[hx - 9, hy - 3], [hx - 6, hy - 14], [hx + 3, hy - 17], [hx + 7, hy - 14], [hx - 1, hy - 9], [hx - 4, hy + 2]], hair)
      }); before(p, q => { q.poly([[hx - 1, hy], [hx - 2, hy + 7], [hx - 13, hy - 6]], skin); q.line(hx - 3, hy + 3, hx - 9, hy - 3, pink, 2) })
      const h: Pt = [x + 21 + s * 2, 67 + d]; before(p, q => links(q, [[h[0] - 4, h[1] - 2], [x + 17, 46], [x + 2, 40 + w], [x - 8, 52], [x - 22, 45], [bx + 14, by + 9]])); before(p, q => links(q, [h, [h[0] + 4, h[1] + 8], [h[0] + 1 + w, h[1] + 19]]))
      before(p, q => { limb(q, [[x, 48 + d], [x + 4 + s, 61 + d], h], 13, flesh(x + 5, 54 + d, 12, 14), 9); cuff(q, [x + 4 + s, 61 + d], h); fist(q, h[0] + 2, h[1]) }); return
    }
    const cx = back ? 74 : 56, e = back ? -1 : 1, X = (u: number) => cx + e * u, hx = X(-3), hy = 27 + d, bx = X(49 + w * 0.7), by = 32 - w * 1.5, h: Pt = [X(-27), 69 + d - s]
    const ball2 = () => { smoke([[X(2), 66], [X(16), 60], [X(28), 48], [bx - e * 8, by + 8]], 9); boulder(bx, by, 18.5) }
    const limbs = () => { for (const u of [-1, 1]) leg(cx + u * 7, cx + u * 12, u * e * s > 0 ? 4 : 0, u > 0 ? 0.86 : 1, 0) }
    const chest = (q: Pixels) => q.poly([[cx - 20, 46 + d], [cx - 13, 39 + d], [cx + 13, 39 + d], [cx + 20, 46 + d], [cx + 16, 57 + d], [cx + 14, 67 + d], [cx - 14, 67 + d], [cx - 16, 57 + d]], flesh(cx, 52 + d, 20, 16))
    const ears = () => { for (const u of [-1, 1]) before(p, q => { q.poly([[hx + u * 7, hy - 2], [hx + u * 8, hy + 6], [hx + u * 20, hy - 5]], u > 0 ? lit(skin, 0.9) : skin); q.line(hx + u * 10, hy + 2, hx + u * 16, hy - 2, pink, 2) }) }
    const chainArm = () => {
      before(p, q => links(q, [h, [h[0] - e * 5, h[1] + 8], [h[0] - e * (9 + w), h[1] + 21]])); before(p, q => { limb(q, [[X(-18), 47 + d], [X(-28), 57 + d], h], 14, flesh(X(-23), 53 + d, 13, 14), 9); cuff(q, [X(-28), 57 + d], h); fist(q, h[0], h[1] + 2) })
      if (!back) before(p, q => links(q, [[h[0] + 5, h[1]], [X(-17), 58], [X(-15), 44 + w * 0.5], [X(-5), 43 + w * 0.5], [X(1), 55], [X(14), 63], [X(28), 50], [bx - 14, by + 10]])); else before(p, q => links(q, [[X(19), 60], [X(28), 50], [bx + 14, by + 10]]))
    }
    const farArm = () => before(p, q => { const g: Pt = [X(25), 70 + d + s]; limb(q, [[X(18), 47 + d], [X(27), 58 + d], g], 13, flesh(X(22), 54 + d, 13, 14, 0.9), 9); cuff(q, [X(27), 58 + d], g); fist(q, g[0], g[1] + 2, 0.9) })
    if (back) { ball2(); farArm(); chainArm(); limbs(); before(p, q => { chest(q); q.line(cx, 46 + d, cx, 62 + d, lo); for (const u of [-1, 1]) q.line(cx + u * 11, 47 + d, cx + u * 6, 53 + d, lo) }); belt(cx, 14); tree(X(4), 70 + d, e); ears(); before(p, q => q.ellipse(hx, hy, 11, 14, (x) => ((Math.round(x * 2) + 90) % 9 < 2 ? ash : hair))); mane(hx, hy, e); return }
    mane(hx + 4, hy, 1); farArm(); limbs(); before(p, q => { chest(q); for (const u of [-1, 1]) q.line(cx + u * 2, 52 + d, cx + u * 12, 50 + d, lo); for (const v of [57, 61]) q.line(cx - 7, v + d, cx + 7, v + d, lit(skin, 0.84)); q.line(cx, 47 + d, cx, 62 + d, lit(skin, 0.84)); q.rect(cx - 8, 49 + d, 2, 1, pink); q.rect(cx + 7, 49 + d, 2, 1, pink) }); belt(cx, 14); ball2(); tree(cx - 2, 70 + d, 1); ears()
    before(p, q => {
      q.poly([[hx - 10, hy - 6], [hx - 7, hy - 14], [hx, hy - 16], [hx + 7, hy - 14], [hx + 10, hy - 6], [hx + 10, hy + 6], [hx + 6, hy + 16], [hx - 6, hy + 16], [hx - 10, hy + 6]], flesh(hx, hy, 12, 18)); q.poly([[hx - 10, hy - 3], [hx - 10, hy - 12], [hx - 5, hy - 18], [hx + 6, hy - 18], [hx + 12, hy - 10], [hx + 10, hy - 2], [hx + 7, hy - 11], [hx - 1, hy - 14], [hx - 7, hy - 11]], (x, y) => ((Math.round(x + y) + 90) % 5 < 1 ? ash : hair))
      q.line(hx - 4, hy - 10, hx + 4, hy - 10, lo); q.line(hx - 3, hy - 8, hx + 3, hy - 8, lo)
      for (const u of [-1, 1]) { const z = hx - 0.5; q.line(z + u * 9, hy - 6, z + u * 2, hy - 2, hair, 1); q.line(z + u * 9, hy - 5, z + u * 2, hy - 1, lit(ash, 0.8), 1); const l = u < 0 ? hx - 7 : hx + 3; q.rect(l, hy, 4, 2, WHITE); q.rect(l + 1, hy, 2, 2, hex('#2a4a6a')); q.ellipse(hx + u * 7, hy + 5, 2.6, 2.4, pink) }
      q.ellipse(hx, hy + 5, 4.4, 4, ball(pink, hx, hy + 5, 4.4, 4)); q.rect(hx - 2, hy + 3, 2, 1, hi); q.line(hx - 5, hy + 13, hx, hy + 11, hex('#6a2a26')); q.line(hx, hy + 11, hx + 5, hy + 13, hex('#6a2a26')); q.rect(hx + 2, hy + 11, 2, 2, WHITE)
    }); chainArm()
  }, spark(p, view, step) {
    const w = [0, 2, 0, -2][step % 4], bx = view === 'side' ? 24 + w : view === 'back' ? 74 - 49 - w * 0.7 : 56 + 49 + w * 0.7, by = 32 - w * 1.5, u = view === 'front' ? 1 : -1
    for (let i = 0; i < 9; i++) { const t = ((i * 0.37 + step * 0.25) % 1) * 30; p.set(bx - u * (4 + t), by + 14 + t * 0.6 + Math.sin(i * 3) * 7, i % 2 ? hex('#ffd84a') : hex('#ff8a2c')) }
  } },

  /** A colossus of many changelings that stops at the neck: a stalk of scaled green with arms like ropes and little ones for hands, a curling tail, a leg that ends in a great crouching fellow with round eyes, and, where the head ought to be, one small one with a spear. */
  chameleonColossus: { w: 124, h: 112, body: 44, paint(p, view, step) {
    const d = sink(step), back = view === 'back', side = view === 'side', w = [0, 1, 0, -1][step % 4], foot = 109
    const green = hex('#4d8570'), sea = hex('#6fa98c'), deep = hex('#2f5a52'), eye = hex('#f4e88a')
    const belly = (x: number, y: number, rx: number, ry: number): Fill => { const b = ball(sea, x, y, rx, ry) as (u: number, v: number) => RGB; return (u, v) => lit(b(u, v), speck(u, v, 6) ? 1 : 0.85) }
    // One of the little ones: where it looks, and where its hands and feet are.
    const imp = (x: number, y: number, r: number, body: Pt[], ends: Pt[][], look: number, f = sea, t = 1) => {
      before(p, q => { for (const l of ends) { tube(q, l, r * 0.55, r * 0.42, lit(f, t)); const [u, v] = l[l.length - 1]; if (r > 4) for (const k of [-1, 0, 1]) q.line(u, v, u + k * r * 0.45, v + r * 0.4 - Math.abs(k) * 0.6, lit(f, t * 0.9)) } tube(q, body, r * 1.15, r * 0.9, lit(f, t)) })
      before(p, q => {
        for (const u of look && !back ? [-look] : [-1, 1]) q.poly([[x + u * r * 0.5, y - r * 0.5], [x + u * r * 0.6, y + r * 0.4], [x + u * r * 1.7, y - r * 0.5]], lit(f, t * 0.8))
        q.ellipse(x, y, r, r * 0.9, ball(lit(f, t), x, y, r, r * 0.9)); if (back) return
        if (r > 4) { for (const u of [-1, 1]) { const z = x + look * r * 0.3 + u * r * 0.42; q.ellipse(z, y - r * 0.1, r * 0.32, r * 0.34, eye); q.rect(z - 0.5 + look * 0.6, y - r * 0.15, 2, 2, INK) } q.line(x - r * 0.4 + look * r * 0.3, y + r * 0.5, x + r * 0.45 + look * r * 0.3, y + r * 0.5, deep); q.rect(x + look * r * 0.3 - 0.5, y + r * 0.25, 1, 1, deep) }
        else for (const u of look ? [0, 1] : [-1, 1]) q.rect(x + (look ? Math.sign(look) * (u ? 2 : 0) : u) - 0.5, y - 0.5, 1, 1, eye)
      })
    }
    // A hand that is somebody, who hangs there and wriggles.
    const hang = (x: number, y: number, u: number) => imp(x + u * 2, y + 1, 3.2, [[x, y], [x - u, y + 5]], [[[x, y + 2], [x + u * 6, y + 4], [x + u * 7 + w, y + 9]], [[x, y + 5], [x + u * 4, y + 8], [x + u * 2 - w, y + 12]], [[x - u, y + 5], [x - u * 4, y + 8], [x - u * 3 + w, y + 12]], [[x, y + 2], [x - u * 5, y + 1], [x - u * 5, y - 4 - w]]], u)
    // The one who stands where a head would.
    const chief = (x: number, y: number, u: number) => { before(p, q => { q.line(x + u * 7, y - 17, x + u * 5, y + 1, hex('#a88a58')); q.poly([[x + u * 7 - 2, y - 15], [x + u * 7 + 2, y - 15], [x + u * 7.5, y - 21]], hex('#dfe6e0')) }); imp(x, y - 14 + w * 0.5, 3.6, [[x, y - 10], [x, y - 5]], [[[x, y - 5], [x - 3, y - 2], [x - 2, y + 1]], [[x, y - 5], [x + 3, y - 2], [x + 3, y + 1]], [[x, y - 9], [x + u * 3, y - 7], [x + u * 6, y - 9]], [[x, y - 9], [x - u * 4, y - 7], [x - u * 3, y - 4]]], view === 'side' ? 1 : 0) }
    // The great one at the end of a leg, on all fours.
    const crouch = (x: number, y: number, u: number, r: number) => imp(x + u * 2, y - r * 2.1, r, [[x - u * r * 1.3, y - r * 1.8], [x, y - r * 1.5]], [[[x - u * r * 1.3, y - r * 1.5], [x - u * r * 2.3, y - r * 1.8], [x - u * r * 2, y - 1]], [[x - u * r * 0.4, y - r * 1.4], [x - u * r * 0.9, y - r * 0.6], [x - u * r * 0.3, y - 1]], [[x, y - r * 1.5], [x + u * r * 1.2, y - r * 0.9], [x + u * r * 1.5, y - 1]], [[x + u * r * 0.5, y - r * 1.6], [x + u * r * 2.2, y - r * 1.4], [x + u * r * 2.7, y - 2]]], u * 0.5, lit(green, 1.12))
    const cling = (x: number, y: number, u: number) => imp(x + u * 2, y - 5, 3.2, [[x, y - 2], [x - u, y + 3]], [[[x, y - 1], [x + u * 5, y], [x + u * 9, y - 2 - w]], [[x - u, y + 3], [x + u * 4, y + 4], [x + u * 3, y + 9 + w]], [[x, y - 1], [x - u * 4, y + 2]], [[x - u, y + 3], [x - u * 4, y + 6], [x - u * 2, y + 9]]], u)
    if (side) {
      // As it was painted: a long stride over the stones.
      const A = [88, 96, 88, 78][step], B = [36, 28, 38, 48][step], la = step === 0 ? 3 : 0, lb = step === 2 ? 3 : 0
      before(p, q => tube(q, [[46, 42 + d], [60, 30 + d + w], [74, 27 + d - w]], 7, 4, lit(green, 0.85), true)); hang(75, 27 + d - w, 1)
      before(p, q => tube(q, [[48, 62 + d], [36, 66 + d], [28, 59 + d], [29, 49 + w], [36, 48 + w], [36, 54 + w]], 9, 2, green, true))
      before(p, q => tube(q, [[48, 58 + d], [46, 78], [(B + 44) / 2 - 2, 90], [B, foot - 5 - lb]], 16, 7, lit(green, 0.82), true)); crouch(B, foot - lb, 1, 3.6)
      before(p, q => { tube(q, [[43, 34 + d], [46, 48 + d], [51, 57 + d]], 15, 23, green, true); q.ellipse(54, 52 + d, 8, 10, belly(54, 52 + d, 8, 10)); q.rect(37, 25 + d, 12, 3, lit(green, 1.3)) })
      before(p, q => tube(q, [[48, 58 + d], [62, 62 + d], [(A + 62) / 2 - 1, 74 + d], [A - 5, foot - 10 - la]], 21, 12, green, true)); crouch(A, foot - la, 1, 5.6)
      before(p, q => tube(q, [[40, 32 + d], [26, 40 + d - w], [15, 46 + d - w]], 8, 4, sea, true)); hang(12, 46 + d - w, -1)
      chief(43, 27 + d, 1); cling(72, 60 + d, 1); cling((A + 60) / 2 - 5, 80 + d, -1); return
    }
    const cx = back ? 58 : 66, e = back ? -1 : 1, X = (u: number) => cx + e * u, l1 = step === 1 ? 4 : 0, l2 = step === 3 ? 4 : 0
    const tail = () => before(p, q => tube(q, [[X(-2), 66 + d], [X(-16), 72 + d], [X(-30), 66], [X(-30 - w), 54], [X(-22), 53], [X(-23), 60]], 10, 2, lit(green, back ? 1 : 0.88), true))
    const arms = () => { before(p, q => { tube(q, [[X(-6), 32 + d], [X(-24), 38 + d + w], [X(-44), 44 + d + w * 2]], 9, 4.5, sea, true); tube(q, [[X(6), 32 + d], [X(24), 35 + d - w], [X(42), 30 + d - w * 2]], 9, 4.5, lit(green, 1.05), true) }); hang(X(-47), 44 + d + w * 2, -e); hang(X(44), 30 + d - w * 2, e) }
    const trunk = () => before(p, q => { tube(q, [[cx, 32 + d], [X(-2), 46 + d], [cx, 60 + d]], 17, 26, green, true); if (back) for (let v = 36; v < 66; v += 5) q.poly([[cx - 2, v + d], [cx + 2, v + d], [cx, v + 4 + d]], lit(sea, 1.15)); else { tube(q, [[cx - 1, 45 + d], [cx - 1, 51 + d], [cx - 1, 56 + d]], 9, 18, lit(green, 1.12), true) } q.ellipse(cx, 25 + d, 7, 2.5, lit(green, 1.4)) })
    const stems = () => {
      before(p, q => tube(q, [[X(-6), 62 + d], [X(-15), 78], [X(-16), 92], [X(-25), foot - 7 - l1]], 18, 9, lit(green, 0.9), true)); crouch(X(-28), foot - l1, -e, 4)
      before(p, q => tube(q, [[X(4), 62 + d], [X(18), 74 + d], [X(24), 88 + d], [X(26), foot - 11 - l2]], 21, 13, green, true)); crouch(X(30), foot - l2, e, 6)
    }
    if (back) { arms(); stems(); trunk(); tail() } else { tail(); arms(); stems(); trunk() }
    chief(cx, 27 + d, e); cling(X(24), 74 + d, e); cling(X(-16), 84, -e)
  } },
} satisfies Record<string, Beast>
