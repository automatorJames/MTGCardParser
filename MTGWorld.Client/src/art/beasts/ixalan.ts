import { type Fill, hex, lit, Pixels, type RGB } from '../pixels.ts'
import { type Beast, FLAME, GOLD, INK, legs, orb, sink, slab, STEEL, WHITE } from './tools.ts'

type Pt = [number, number]
type Knot = [number, number, number]

/** A smooth line through the knots, a point for about every half pixel. */
const trail = (knots: Knot[]): Knot[] => {
  const out: Knot[] = []
  for (let i = 0; i + 1 < knots.length; i++) {
    const a = knots[i - 1] ?? knots[i], b = knots[i], c = knots[i + 1], d = knots[i + 2] ?? c, n = Math.max(2, Math.ceil(Math.hypot(c[0] - b[0], c[1] - b[1]) * 1.6))
    const at = (k: 0 | 1 | 2, t: number) => 0.5 * (2 * b[k] + (c[k] - a[k]) * t + (2 * a[k] - 5 * b[k] + 4 * c[k] - d[k]) * t * t + (3 * b[k] - a[k] - 3 * c[k] + d[k]) * t * t * t)
    for (let j = 0; j < n; j++) out.push([at(0, j / n), at(1, j / n), Math.max(0.5, at(2, j / n))])
  }
  out.push(knots[knots.length - 1])
  return out
}
type Ink = (u: number, l: number, t: number, x: number, y: number) => RGB
/** Something round and long along the knots. Its ink is told how far across it is from -1 to 1, how far from the light, and how far along from 0 to 1. */
const tube = (p: Pixels, knots: Knot[], ink: Ink) => {
  const path = trail(knots), near = new Map<number, [number, number, number, number]>()
  path.forEach(([cx, cy, r], i) => {
    const a = path[Math.max(0, i - 1)], b = path[Math.min(path.length - 1, i + 1)], long = Math.hypot(b[0] - a[0], b[1] - a[1]) || 1, tx = (b[0] - a[0]) / long, ty = (b[1] - a[1]) / long
    for (let y = Math.floor(cy - r); y <= cy + r; y++) for (let x = Math.floor(cx - r); x <= cx + r; x++) {
      const dx = x + 0.5 - cx, dy = y + 0.5 - cy, d = Math.hypot(dx, dy)
      if (d > Math.max(r, 0.75) || x < 0 || x >= p.w) continue
      const k = y * p.w + x, old = near.get(k)
      if (!old || d / r < old[0]) near.set(k, [d / r, (tx * dy - ty * dx) / r, (dx * 0.5 + dy * 0.85) / r, i / (path.length - 1)])
    }
  })
  for (const [k, [, u, l, t]] of near) { const x = k % p.w, y = Math.floor(k / p.w); p.set(x, y, ink(u, l, t, x, y)) }
}
const tone = (f: RGB, l: number) => (l < -0.42 ? lit(f, 1.2) : l > 0.45 ? lit(f, 0.7) : f)
const plain = (f: RGB): Ink => (_u, l) => tone(f, l)
/** Hide with scales showing here and there. */
const hide = (f: RGB): Ink => (_u, l, _t, x, y) => ((x + (y >> 1) * 3) % 6 === 0 && y % 2 === 0 ? lit(tone(f, l), 0.78) : tone(f, l))
/** Something in front of what is painted already, with a dark edge where the two meet to tell them apart. */
const before = (p: Pixels, draw: (q: Pixels) => void) => {
  const q = new Pixels(p.w, p.h), own = new Pixels(p.w, p.h)
  draw(q); own.data.set(q.data); q.outline()
  for (let y = 0; y < q.h; y++) for (let x = 0; x < q.w; x++) if (own.solid(x, y) || (q.solid(x, y) && p.solid(x, y))) { const k = (y * q.w + x) * 4; p.set(x, y, [q.data[k], q.data[k + 1], q.data[k + 2]]) }
}
/** One long feather or fin, its way in degrees with down at 90, in bands of color from the root to the tip. */
const quill = (p: Pixels, x: number, y: number, way: number, long: number, wide: number, bands: RGB[]) => {
  const a = way * Math.PI / 180, u = Math.cos(a) * long, v = Math.sin(a) * long
  tube(p, [[x, y, wide * 0.8], [x + u * 0.5, y + v * 0.5, wide], [x + u, y + v, 0.6]], (c, _l, t) => { const f = bands[Math.min(bands.length - 1, Math.floor(t * bands.length))]; return c > 0.35 ? lit(f, 0.74) : f })
}
/** What hangs or flies loose: to and fro with the steps. */
const sway = (step: number, i = 0) => Math.sin(step * 1.571 + i * 1.3)
const fan = (n: number, from: number, to: number, each: (way: number, i: number) => void) => { for (let i = 0; i < n; i++) each(from + ((to - from) * i) / (n - 1), i) }

/** A great lizard's head from the side with its mouth wide open, turned down by so many degrees. */
const jaws = (p: Pixels, hx: number, hy: number, turn: number, z: number, skin: RGB, brow: RGB, eye: RGB) => {
  const a = turn * Math.PI / 180, at = (u: number, v: number): Pt => [hx + (u * Math.cos(a) - v * Math.sin(a)) * z, hy + (u * Math.sin(a) + v * Math.cos(a)) * z], shape = (pts: Pt[], f: Fill) => p.poly(pts.map(([u, v]) => at(u, v)), f)
  const gum = hex('#b8584e'), maw = hex('#4a1626'), tooth = (u: number, v: number, n: number) => shape([[u - 0.9, v], [u + 0.9, v], [u + 0.2, v + n]], hex('#fff4d8'))
  shape([[-3, 1], [14, 1], [13, 9], [4, 12], [-4, 7]], maw); shape([[1, 8], [5, 7], [11, 9], [6, 11]], gum)
  for (const u of [5, 8, 11, 13.4]) tooth(u, 11 + u * 0.06, -3.4)
  shape([[-6, 1], [-2, 2], [1, 8], [5, 10.5], [14.5, 11], [14, 14], [6, 15], [-1, 12], [-6, 7]], lit(skin, 0.82)); p.line(...at(6, 14), ...at(13, 13), lit(skin, 1.25))
  for (const u of [3, 6, 9, 12, 14.8]) tooth(u, 1.5, u === 9 || u === 3 ? 4.4 : 3.2)
  shape([[-6, -5], [2, -7], [9, -5], [15, -3.5], [17.5, 0], [16.5, 2.5], [8, 2], [2, 3], [-5, 4]], skin)
  shape([[-4, -5], [2, -7], [9, -5], [15, -3.5], [16, -2], [8, -3], [1, -4]], brow); p.line(...at(3, 1.5), ...at(15, 1.5), lit(skin, 0.68))
  const [ex, ey] = at(3, -2); p.rect(Math.round(ex) - 1, Math.round(ey) - 1, 3, 2 + (z > 1.3 ? 1 : 0), eye); p.rect(Math.round(ex), Math.round(ey) - 1, 1, 2 + (z > 1.3 ? 1 : 0), INK); p.line(...at(0, -4.5), ...at(6, -3.2), lit(skin, 0.5)); p.set(...at(15, -1.5), INK)
}
/** The same head from the front: a narrow snout that comes at you, with the eyes far out to its sides. */
const gape = (p: Pixels, cx: number, cy: number, z: number, skin: RGB, brow: RGB, eye: RGB) => {
  const shape = (pts: Pt[], f: Fill) => p.poly(pts.map(([u, v]) => [cx + u * z, cy + v * z]), f), ivory = hex('#fff4d8')
  shape([[-6, 1], [6, 1], [5.4, 9], [3, 13.4], [-3, 13.4], [-5.4, 9]], lit(skin, 0.78)); shape([[-4.8, 1], [4.8, 1], [4.2, 8], [2.4, 12], [-2.4, 12], [-4.2, 8]], hex('#4a1626')); shape([[-1.8, 7], [1.8, 7], [2.2, 12], [-2.2, 12]], hex('#b8584e'))
  for (const k of [-1, 1]) for (const [u, v, n] of [[4.2, 3.4, 3], [2.6, 4.4, 4], [0.9, 4.6, 2.4], [3.6, 9.6, -3], [2, 12, -2.6]]) shape([[k * u - 0.8, v], [k * u + 0.8, v], [k * u, v + n]], ivory)
  shape([[-8.5, -5], [-6, -8.5], [-2, -7.5], [2, -7.5], [6, -8.5], [8.5, -5], [7.4, -1.4], [5, 0], [5.2, 3], [3.4, 5], [-3.4, 5], [-5.2, 3], [-5, 0], [-7.4, -1.4]], (x, _y) => (x > cx + 3 * z ? lit(skin, 0.8) : x < cx - 4 * z ? lit(skin, 1.15) : skin))
  shape([[-2.4, -7.5], [2.4, -7.5], [1.6, -1], [2.6, 1.6], [-2.6, 1.6], [-1.6, -1]], brow)
  for (const k of [-1, 1]) {
    const wide = z > 1.2 ? 4 : 3, x = Math.round(cx + k * 5.4 * z - wide / 2), y = Math.round(cy - 4.4 * z); p.rect(x, y, wide, wide, eye); p.rect(x + (wide >> 1) - (k > 0 && wide > 3 ? 1 : 0), y, 1, wide, INK)
    p.line(cx + k * 8 * z, cy - 6.6 * z, cx + k * 2.6 * z, cy - 3.8 * z, lit(skin, 0.45), z > 1.2 ? 2 : 1); p.rect(cx + k * 2 * z - (k > 0 ? 0 : 1), cy + 2.8 * z, 1, z > 1.2 ? 2 : 1, INK)
  }
}
/** A leg with its heel high off the ground, and three toes. */
const haunch = (p: Pixels, x: number, y: number, k: number, foot: number, z: number, ink: Ink, toe: RGB, d = 1, out = 0) => {
  const up = k < 0 ? 3 * z : 0, fx = x + k * 5 * z, n = foot - y
  if (out) tube(p, [[x, y, 6 * z], [x + out * 1.5 * z, y + n * 0.3, 6.2 * z], [x + out * 2.5 * z, y + n * 0.62 - up, 2.8 * z], [fx, foot - 2 - up, 2.4 * z]], ink)
  else tube(p, [[x, y, 7 * z], [x + d * 4 * z + k * 2 * z, y + n * 0.4 - up * 0.4, 4.6 * z], [fx - d * 3 * z, y + n * 0.68 - up, 2.8 * z], [fx, foot - 2 - up, 2.4 * z]], ink)
  const w = Math.round(3 * z); p.rect(fx - w, foot - 2 - up, w * 2 + 1 + (d ? 2 : 0), 2, toe); for (const u of [-w, 0, w]) p.rect(fx + u + (d ? 1 : 0), foot - 1 - up, 2, 2, hex('#efe2c0'))
}
/** A little arm that ends in hooked claws. */
const paw = (p: Pixels, at: Knot[], d: number, ink: Ink) => { const [x, y] = at[at.length - 1]; for (const u of [-1.5, 0.5, 2.5]) { p.line(x + d * u, y, x + d * (u + 1.5), y + 3, INK, 2); p.line(x + d * (u + 1.5), y + 3, x + d * u, y + 5, INK) } tube(p, at, ink) }

const PLUM = hex('#64489a'), DUSK = hex('#402a66'), MAGENTA = hex('#a62860'), RED = hex('#d8383a'), ORANGE = hex('#f4873a'), YELLOW = hex('#ffd468')
const TEAL = hex('#3d9478'), SCARLET = hex('#d93a22'), ASH = hex('#a7a093'), SLATE = hex('#6c7270'), TUSK = hex('#cdb273')
const horn = (p: Pixels, x: number, y: number, u: number, v: number, wide: number, bend: number) => tube(p, [[x, y, wide], [x + u * 0.5 - bend * 0.5, y + v * 0.5, wide * 0.75], [x + u, y + v, 0.7]], (c, _l, t) => (c > 0.3 ? lit(TUSK, 0.66) : t > 0.6 ? lit(TUSK, 1.3) : TUSK))

const JADE = hex('#4f9a4a'), MOSS = hex('#2c5c34'), FIN = hex('#e8552a'), PINK = hex('#e060a8')
const LEATHER = hex('#3c4646'), CUFF = hex('#232a30'), MAHOGANY = hex('#a8502a'), TAN = hex('#c98a5a')
const BRONZE = hex('#b8863a'), SHINE = hex('#f2cf74'), UMBER = hex('#6e4a22'), CLOAK = hex('#3a4050'), LINEN = hex('#eee6d4'), PALE = hex('#eee2da')

/** A ship's wheel, turned by so much. */
const helm = (q: Pixels, x: number, y: number, turn: number) => {
  for (let i = 0; i < 8; i++) { const a = turn + (i * Math.PI) / 4, u = Math.cos(a), v = Math.sin(a); tube(q, [[x + u * 3, y + v * 3, 1], [x + u * 11, y + v * 11, 1]], plain(lit(MAHOGANY, 0.8))); tube(q, [[x + u * 12, y + v * 12, 1], [x + u * 14.5, y + v * 14.5, 1.7], [x + u * 16, y + v * 16, 1]], plain(TAN)) }
  for (let j = -13; j <= 13; j++) for (let i = -13; i <= 13; i++) { const r = Math.hypot(i, j); if (r <= 12.6 && r > 8.4) q.set(x + i, y + j, r > 11.6 || r < 9.3 ? lit(MAHOGANY, 0.66) : i + j < -6 ? lit(MAHOGANY, 1.3) : MAHOGANY) }
  orb(q, x, y, 3.6, 3.6, MAHOGANY); q.ellipse(x, y, 1.5, 1.5, GOLD)
}

export const IXALAN = {
  /** A purple raptor with its neck arched and its head held low, jaws open: a mane of feathers that burns from yellow at the cheeks to red and violet, fringes on its elbows and heels, a tuft at the end of its tail, and in one claw the bronze helmet of somebody who came ashore. */
  ripjawRaptor: { w: 100, h: 64, body: 39, paint(p, view, step) {
    const foot = 62, s = legs(step), dip = sink(step), w = sway(step), skin = hide(PLUM), far = hide(DUSK), ember = [RED, RED, MAGENTA, DUSK]
    const down: Ink = (u, l, _t, x, y) => (u < -0.1 && (x * 2 + y * 3) % 7 < 2 ? MAGENTA : hide(PLUM)(u, l, 0, x, y))
    const helmet = (q: Pixels, x: number, y: number) => { q.poly([[x - 4, y + 4], [x - 3, y], [x, y - 2], [x + 3, y], [x + 4, y + 4]], slab(BRONZE, x - 4, 8)); q.poly([[x - 7, y + 2], [x - 4, y + 4], [x + 4, y + 4], [x + 7, y + 2], [x + 4, y + 7], [x - 4, y + 7]], SHINE); q.line(x, y - 4, x, y + 2, SHINE) }
    if (view === 'side') {
      fan(4, 60, 140, (a, i) => quill(p, 11, 26 + w * 2, a + w * 6, 12, 2, i % 2 ? [DUSK, MAGENTA, DUSK] : [PLUM, DUSK, MAGENTA]))
      tube(p, [[44, 30 + dip, 8], [32, 20 + dip, 5.6], [20, 17 + w, 3.4], [11, 26 + w * 2, 1.8]], down)
      fan(9, 0, 1, (t, i) => quill(p, 26 + t * 34, 17 + dip + Math.sin(t * 3.1) * 3, 198 + i * 3, 9, 2, i % 2 ? [MAGENTA, DUSK] : [PLUM, MAGENTA]))
      before(p, q => { quill(q, 50, 50, 200, 9, 2, [MAGENTA, DUSK]); haunch(q, 50, 36, [0.3, 1, -0.1, -1][step % 4], foot, 0.95, far, lit(DUSK, 1.1)) })
      before(p, q => { paw(q, [[62, 36 + dip, 3], [68, 42 - s, 2.2], [75, 42 - s, 1.8]], 1, far) })
      tube(p, [[40, 31 + dip, 9], [50, 30 + dip, 10.4], [60, 29 + dip, 9]], down)
      before(p, q => { fan(3, 170, 215, a => quill(q, 38 - s * 4, 49, a, 9, 1.8, [RED, MAGENTA, DUSK])); haunch(q, 42, 36, [-0.1, -1, 0.3, 1][step % 4], foot, 1.1, skin, PLUM) })
      before(p, q => {
        fan(9, 205, 322, (a, i) => { const t = i / 8; quill(q, 56 + t * 22, 25 - Math.sin(t * 2.8) * 11 + dip, a + w * 3, 13 - t * 2, 2.4, i % 2 ? ember : [ORANGE, RED, MAGENTA, PLUM]) })
        tube(q, [[56, 32 + dip, 9], [64, 21 + dip, 8.6], [73, 18 + dip, 7.4], [78, 23 + dip, 6]], (u, _l, t, x, y) => { const k = u * 0.5 + 0.5 + ((x * 2 + y * 3) % 5) * 0.04; return t < 0.2 && u > 0.2 ? PLUM : k < 0.34 ? MAGENTA : k < 0.72 ? RED : ORANGE })
        for (let k = 0; k < 3; k++) fan(5, 0, 1, (t, i) => quill(q, 60 + t * 15 + k * 1.5, 27 - Math.sin(0.5 + t * 2) * 8 + k * 4 + dip, 205 - k * 18 + t * 40 + w * 2, 10, 2, (i + k) % 2 ? [ORANGE, RED, MAGENTA] : [RED, RED, MAGENTA]))
      })
      before(p, q => jaws(q, 78, 25 + dip + (step === 2 ? 1 : 0), 34, 0.95, PLUM, DUSK, FLAME))
      fan(5, 155, 245, (a, i) => quill(p, 74, 26 + dip, a + w * 4, 15 - (i % 2) * 4, 1.6, i % 2 ? [YELLOW, ORANGE, RED] : [YELLOW, YELLOW, ORANGE]))
      before(p, q => { fan(4, 150, 235, (a, i) => quill(q, 56, 41 + s, a, 12, 1.9, i % 2 ? [RED, MAGENTA, DUSK] : [ORANGE, RED, MAGENTA])); paw(q, [[59, 33 + dip, 3.6], [57, 42 + s, 2.8], [65, 43 + s, 2.2]], 1, skin); helmet(q, 68, 51 + s) })
      return
    }
    const back = view === 'back', e = back ? -1 : 1, cx = 50, X = (u: number) => cx + e * u, hy = 24 + dip
    const tail = (q: Pixels) => { fan(4, e > 0 ? -125 : -95, e > 0 ? -85 : -55, (a, i) => quill(q, X(-27) - w * e, 15, a + w * 8, 12, 2, i % 2 ? [DUSK, MAGENTA, DUSK] : [PLUM, RED, MAGENTA])); tube(q, [[X(0), 46, 6], [X(-14), 46, 4.8], [X(-25), 32, 3.4], [X(-27) - w * e, 15, 1.8]], down) }
    const arm = (q: Pixels, k: number, y: number) => { fan(4, k > 0 ? -25 : 205, k > 0 ? 55 : 125, (a, i) => quill(q, cx + k * 15, 40 + y, a, 12, 2, i % 2 ? [RED, MAGENTA, DUSK] : [ORANGE, RED, MAGENTA])); paw(q, [[cx + k * 9, 35 + dip, 3.6], [cx + k * 16, 39 + y, 2.6], [cx + k * 19, 43 + y, 2]], k, skin); if (k === e) helmet(q, cx + k * 21, 51 + y) }
    if (!back) tail(p)
    for (const k of [-1, 1]) before(p, q => { fan(2, k > 0 ? -5 : 185, k > 0 ? 25 : 155, a => quill(q, cx + k * 11, 52, a, 9, 1.8, [RED, MAGENTA, DUSK])); haunch(q, cx + k * 7, 40, 0, foot - (s * k > 0 ? 4 : 0), 1, k > 0 ? far : skin, PLUM, 0, k) })
    before(p, q => { tube(q, [[cx, 41 + dip, 8], [cx, 34 + dip, 10.5]], (u, l, t, x, y) => (back ? down(u - 0.4, l, t, x, y) : tone(PLUM, l))); if (!back) fan(7, 20, 160, (a, i) => quill(q, cx, 34 + dip, a, 13 - (i % 2) * 3, 2.4, i % 2 ? [ORANGE, RED, MAGENTA] : [RED, RED, MAGENTA])) })
    before(p, q => arm(q, -1, s)); before(p, q => arm(q, 1, -s))
    before(p, q => {
      fan(13, 145, 395, (a, i) => quill(q, cx, hy, a + w * 2, 21 - (i % 2) * 3, 3, i % 2 ? [RED, RED, MAGENTA, DUSK] : [RED, ORANGE, RED, MAGENTA]))
      fan(12, 155, 385, (a, i) => quill(q, cx, hy, a - w * 2, back ? 14 : 16, 2.4, back ? [MAGENTA, RED, i % 2 ? ORANGE : RED] : [YELLOW, YELLOW, ORANGE, RED]))
      if (back) fan(7, 60, 120, (a, i) => quill(q, cx, hy, a, 16 - (i % 2) * 3, 3, [MAGENTA, RED, i % 2 ? MAGENTA : DUSK]))
    })
    if (back) { orb(p, cx, hy - 2, 5, 5, MAGENTA); before(p, tail) } else before(p, q => gape(q, cx, hy + 2, 1.08, PLUM, DUSK, FLAME))
  } },

  /** The warden, arms thrown wide, with the sea rising all round in a ring: a crest of red fins and pink ones over a blue face, two long red locks down the chest, webbed pink hands, fins like torn sails at the arms, and a belt of carved jade with a face on it. */
  kopalaWardenOfWaves: { w: 90, h: 78, body: 50, paint(p, view, step) {
    const s = legs(step), d = sink(step), w = sway(step), side = view === 'side', back = view === 'back', cx = side ? 43 : 45, e = back ? -1 : 1, hy = 28 + d
    const skin = hex('#b98a68'), blue = hex('#5c76c0'), violet = hex('#6d5c9c'), olive = hex('#8f7c34'), cord = hex('#3c3222'), sail = [FIN, hex('#f08a3c'), FIN, hex('#8a2c2c')], deep = [hex('#b03a24'), FIN, hex('#8a2c2c')]
    const mesh: Ink = (_u, l, _t, x, y) => ((x + y) % 3 === 0 ? cord : tone(hex('#a07840'), l))
    const hand = (q: Pixels, x: number, y: number, k: number, lean: number) => { q.poly([[x - 2, y + 1], [x + k * lean - 4, y - 4], [x + k * lean + 4, y - 4], [x + 2, y + 1]], lit(PINK, 0.72)); for (const [u, v] of [[-5, -4], [-2, -8], [1, -8], [4, -5]]) q.line(x, y, x + k * (lean + u), y + v, PINK, 1); q.ellipse(x, y, 2.4, 2.4, PINK) }
    const reach = (q: Pixels, at: Pt[], k: number) => {
      const [a, b, c] = at; fan(3, k > 0 ? 62 : 118, k > 0 ? 96 : 84, (way, i) => quill(q, b[0] - k * 2 + k * i * -2, b[1] + 1, way - k * w * 5, 20 - i * 2, 2.8, i % 2 ? [FIN, hex('#f6b060'), hex('#5a6a9a')] : sail))
      tube(q, [[...a, 3.6], [...b, 2.8]], plain(skin)); tube(q, [[...b, 2.7], [...c, 2]], mesh); hand(q, c[0], c[1], k, 2)
    }
    const leg = (q: Pixels, x: number, k: number, up: number) => { tube(q, [[x, 58, 4], [x + k * 2, 66 - up, 3.2], [x + k, 72 - up, 2.4]], plain(k * e < 0 && !side ? violet : blue)); q.poly([[x + k - 3, 73 - up], [x + k + 2, 73 - up], [x + k + (side ? 7 : 3), 77 - up], [x + k - (side ? 2 : 4), 77 - up]], PINK); quill(q, x + k * 2, 64 - up, side ? 150 : k > 0 ? 40 : 140, 9, 1.8, sail) }
    const spool = (q: Pixels, x: number, y: number) => { q.ellipse(x, y, 3.2, 3.2, MOSS); q.ellipse(x, y, 2, 2, JADE); q.set(x, y, INK) }
    const belt = (q: Pixels, x: number, y: number, wide: number) => {
      q.rect(x - wide, y, wide * 2, 4, (u, v) => (v === y ? lit(JADE, 1.3) : Math.abs(u - x) % 4 === 2 ? MOSS : JADE))
      for (const k of side ? [-1] : [-1, 1]) { const u = x + k * (wide + 2); q.ellipse(u, y + 2, 3.6, 3.6, JADE); q.ellipse(u, y + 2, 1.8, 1.8, MOSS); q.ellipse(u + k, y + 8, 2.4, 2.4, JADE); q.set(u + k, y + 8, MOSS) }
    }
    const idol = (q: Pixels, x: number, y: number) => { q.poly([[x - 6, y], [x - 4, y - 4], [x + 4, y - 4], [x + 6, y], [x + 4, y + 6], [x, y + 8], [x - 4, y + 6]], JADE); q.line(x - 4, y - 4, x + 3, y - 4, lit(JADE, 1.4)); q.rect(x - 4, y, 3, 2, MOSS); q.rect(x + 1, y, 3, 2, MOSS); q.rect(x - 1, y + 1, 2, 3, lit(JADE, 1.4)); q.rect(x - 2, y + 5, 4, 1, MOSS) }
    const kilt: Fill = (x, y) => ((y + Math.round(Math.abs(x - cx) * 0.35)) % 5 === 0 ? cord : x > cx + 4 ? lit(olive, 0.76) : x < cx - 6 ? lit(olive, 1.15) : olive)
    if (side) {
      for (const [way, n, i] of [[150, 30, 0], [132, 32, 1], [115, 28, 2]]) quill(p, cx - 4, 40 + d, way + sway(step, i) * 4, n, 4, i % 2 ? sail : deep)
      before(p, q => reach(q, [[cx + 1, 39 + d], [cx + 11, 40 + d], [cx + 21, 33 + d - w]], 1))
      before(p, q => leg(q, cx + 1 - s * 5, 1, s > 0 ? 2 : 0)); before(p, q => leg(q, cx - 1 + s * 5, 1, s < 0 ? 2 : 0))
      before(p, q => q.poly([[cx - 6, 53 + d], [cx + 6, 53 + d], [cx + 9 + s, 65], [cx + 2, 67 + d], [cx - 10 - s, 65]], kilt))
      before(p, q => q.poly([[cx - 6, 36 + d], [cx + 4, 35 + d], [cx + 6, 41 + d], [cx + 4, 53 + d], [cx - 4, 53 + d], [cx - 6, 44 + d]], slab(skin, cx - 6, 12)))
      before(p, q => belt(q, cx, 51 + d, 6)); before(p, q => idol(q, cx + 4, 52 + d))
      before(p, q => { fan(7, 168, 292, (a, i) => quill(q, cx + 2, hy - 1, a + sway(step, i) * 4, 19 - Math.abs(i - 3) * 1.4, 3, i % 3 === 0 ? [PINK, hex('#f29ad0'), PINK] : i % 2 ? deep : sail)) })
      before(p, q => { q.ellipse(cx + 4, hy, 6.4, 7.2, blue); q.poly([[cx + 9, hy - 1], [cx + 12, hy + 3], [cx + 9, hy + 4]], blue); q.poly([[cx + 1, hy - 7], [cx + 8, hy - 7], [cx + 10, hy - 2], [cx + 5, hy - 3]], hex('#c8508c')) }); p.rect(cx + 7, hy - 1, 2, 2, FLAME); p.rect(cx + 8, hy - 1, 1, 2, INK); p.rect(cx + 7, hy + 4, 3, 1, INK)
      before(p, q => tube(q, [[cx + 3, hy + 5, 1.8], [cx + 6 + w * 0.5, hy + 12, 1.7], [cx + 4 + w, hy + 21, 0.9]], plain(FIN))); before(p, q => spool(q, cx, hy + 2))
      before(p, q => reach(q, [[cx - 2, 39 + d], [cx - 13, 41 + d], [cx - 23, 34 + d + w]], -1))
      return
    }
    for (const k of [-1, 1]) for (const [way, n, i] of [[52, 32, 0], [68, 34, 1]]) quill(p, cx + k * 5, 40 + d, k > 0 ? way + sway(step, i) * 3 : 180 - way + sway(step, i) * 3, n, 4, i % 2 ? sail : deep)
    const arms = () => { for (const k of [-1, 1]) before(p, q => reach(q, [[cx + k * 7, 39 + d], [cx + k * 18, 40 + d], [cx + k * 29, 32 + d + k * w * 1.5]], k)) }
    const crest = () => before(p, q => { fan(back ? 11 : 9, back ? 165 : 185, back ? 375 : 355, (a, i) => { const low = i < 2 || i > (back ? 8 : 6); quill(q, cx, hy - 2, a + sway(step, i) * 3, low ? 17 : 20 - (i % 2) * 3, 3, low ? [PINK, PINK, hex('#f2a0d4')] : i % 2 ? deep : sail) }); if (back) fan(6, 40, 140, (a, i) => quill(q, cx, hy, a, 11 - (i % 2) * 2, 2.8, i % 2 ? deep : sail)) })
    for (const k of [-1, 1]) before(p, q => leg(q, cx + k * 5, k, s * k > 0 ? 3 : 0))
    before(p, q => q.poly([[cx - 7, 53 + d], [cx + 7, 53 + d], [cx + 10, 63], [cx + (back ? 6 : 1) * 1, 67 + d], [cx - 5, 69 + d + w], [cx - 11, 66]], kilt))
    before(p, q => q.poly([[cx - 9, 36 + d], [cx + 9, 36 + d], [cx + 8, 43 + d], [cx + 6, 53 + d], [cx - 6, 53 + d], [cx - 8, 43 + d]], slab(skin, cx - 9, 18)))
    if (!back) { const line = lit(skin, 0.72); p.line(cx - 6, 43 + d, cx - 1, 43 + d, line); p.line(cx + 1, 43 + d, cx + 5, 43 + d, line); p.rect(cx - 1, 44 + d, 1, 7, line); p.rect(cx - 4, 47 + d, 8, 1, line) } else { p.rect(cx - 1, 38 + d, 2, 13, FIN); for (const y of [39, 43, 47]) p.rect(cx - 3, y + d, 6, 1, hex('#b03a24')) }
    before(p, q => belt(q, cx, 51 + d, 7)); if (!back) before(p, q => idol(q, cx, 52 + d))
    arms(); crest()
    if (back) { for (const k of [-1, 1]) before(p, q => spool(q, cx + k * 9, hy + 3)); return }
    before(p, q => { q.poly([[cx - 6, hy - 6], [cx + 6, hy - 6], [cx + 7, hy], [cx + 4, hy + 6], [cx, hy + 9], [cx - 4, hy + 6], [cx - 7, hy]], (x, y) => (x > cx + 3 && y > hy - 4 ? lit(blue, 0.8) : blue)); q.poly([[cx - 3, hy - 7], [cx + 3, hy - 7], [cx + 1, hy], [cx - 1, hy]], hex('#c8508c')) })
    for (const k of [-1, 1]) { const x = k < 0 ? cx - 5 : cx + 2; p.rect(x, hy, 3, 2, FLAME); p.rect(k < 0 ? x + 1 : x + 1, hy, 1, 2, INK); p.line(cx + k * 5.5, hy - 2, cx + k * 1.5, hy - 1, INK) } p.rect(cx - 2, hy + 5, 4, 1, INK)
    for (const k of [-1, 1]) { before(p, q => spool(q, cx + k * 10, hy + 3)); before(p, q => tube(q, [[cx + k * 6.5, hy + 4, 1.5], [cx + k * 7 + w * 0.5, hy + 12, 1.4], [cx + k * 5 + w, hy + 21, 0.8]], plain(FIN))) }
  }, spark(p, _view, step) {
    const foam = hex('#eefaff'), wave = hex('#8fd0e4'), sea = hex('#4a98bc')
    for (let j = 0; j < 400; j++) {
      const i = Math.floor(j * 0.375), t = j / 400, a = (125 + t * 300) * Math.PI / 180, r = 1 + Math.sin(t * 22 - step * 1.571) * 0.025, x = 45 + Math.cos(a) * 41 * r, y = 42 + Math.sin(a) * 37 * r, k = (i + step * 3) % 12
      if (k > 9 && t > 0.3) continue
      for (let n = 0; n < (t < 0.3 ? 5 : 2); n++) { const u = x - Math.cos(a) * n, v = y - Math.sin(a) * n; if (!p.solid(u, v) && v < 76) p.set(u, v, n === 0 ? foam : n === 1 ? wave : n === 3 && i % 3 ? foam : sea) }
      if (j % 35 === step * 8) { const u = x - Math.cos(a) * 6, v = y - Math.sin(a) * 6; if (!p.solid(u, v)) p.rect(u, v, 1, 1, foam) }
    }
  } },

  /** A captain who laughs out loud, one hand behind her great black tricorn with the red plume and the other on a ship's wheel, which she takes along wherever she goes and rolls beside her: a leather coat with gold edges, a red shirt, a pistol across her chest and more belts than she needs. */
  captainLanneryStorm: { w: 80, h: 70, body: 45, paint(p, view, step) {
    const foot = 68, s = legs(step), d = sink(step), w = sway(step), side = view === 'side', back = view === 'back', e = back ? -1 : 1, cx = side ? 30 : back ? 33 : 47, X = (u: number) => cx + e * u, hy = 27 + d, turn = (step * Math.PI) / 16 + 0.1
    const skin = hex('#d99a68'), blond = hex('#c08a44'), black = hex('#262a34'), shirt = hex('#a83230'), strap = hex('#7a4426'), coat = plain(LEATHER), hub: Pt = [side ? 57 : X(-26), 51]
    const boot = (q: Pixels, x: number, k: number, up: number) => { q.rect(x - 3, 52, 6, 8 - up, hex('#4a3a34')); q.poly([[x - 3, 58 - up], [x + 3, 58 - up], [x + 3, 64 - up], [x + 3 + (side ? 3 : k > 0 ? 2 : 0), foot + 1 - up], [x - 3 - (side ? 0 : k < 0 ? 2 : 0), foot + 1 - up]], slab(hex('#5a3626'), x - 3, 7)); q.rect(x - 4, 57 - up, 8, 2, strap) }
    const hat = (q: Pixels, x: number, y: number) => {
      for (let i = 0; i < 3; i++) quill(q, x + e * 7, y - 7, (e > 0 ? -28 : 208) + e * (i * 15 - 10) + sway(step, i) * 4, 13 - i * 2, 1.8, [hex('#d8452c'), hex('#f0703c'), hex('#b02a24')])
      if (side) { q.poly([[x - 10, y + 1], [x - 12, y - 7], [x - 5, y - 5], [x - 3, y - 12], [x + 3, y - 12], [x + 6, y - 5], [x + 14, y - 3], [x + 9, y + 2]], black); q.line(x - 12, y - 7, x - 5, y - 4, GOLD); q.line(x - 5, y - 4, x + 13, y - 3, GOLD); q.ellipse(x - 1, y, 2, 2, GOLD); return }
      q.poly([[x - 7, y - 3], [x - 5, y - 12], [x + 5, y - 12], [x + 7, y - 3]], lit(black, 1.15))
      q.poly([[x - 9, y + 2], [x - 15, y - 9], [x - 7, y - 6], [x, y - 14], [x + 7, y - 6], [x + 15, y - 9], [x + 9, y + 2], [x, y - 1]], black)
      q.line(x - 15, y - 9, x - 7, y - 6, GOLD); q.line(x - 7, y - 6, x - 1, y - 13, GOLD); q.line(x, y - 13, x + 7, y - 6, GOLD); q.line(x + 7, y - 6, x + 14, y - 9, GOLD)
      if (!back) { const bone = hex('#e9e2cc'); q.rect(x - 2, y - 9, 5, 1, bone); q.rect(x - 3, y - 8, 7, 3, bone); q.rect(x - 1, y - 5, 3, 2, bone); q.rect(x - 2, y - 7, 2, 2, INK); q.rect(x + 1, y - 7, 2, 2, INK); q.rect(x, y - 4, 1, 1, INK) }
    }
    const braid = (q: Pixels, x: number, y: number) => { for (let i = 0; i < 6; i++) q.ellipse(x + w * i * 0.15, y + i * 2.4, 1.9, 1.6, i === 5 ? shirt : i % 2 ? blond : lit(blond, 1.25)) }
    const wheel = (q: Pixels) => helm(q, hub[0], hub[1], turn)
    const grip = (q: Pixels, from: Pt) => { const h: Pt = [hub[0] + (side ? -1 : 1) * e * 2, hub[1] - 13 + w * 0.5]; tube(q, [[...from, 3.4], [(from[0] + h[0]) / 2, (from[1] + h[1]) / 2 + 4, 3], [h[0] - (side ? 4 : -4 * e), h[1] + 1, 2.8]], coat); q.rect(h[0] - (side ? 5 : e > 0 ? -2 : 5), h[1] - 2, 3, 6, GOLD); q.ellipse(h[0], h[1], 2.8, 2.6, skin) }
    const akimbo = (q: Pixels, k: number) => { tube(q, [[cx + k * 7, 40 + d, 3.6], [cx + k * 17, 36 + d + w, 3.2], [cx + k * 12, 26 + d, 2.6]], coat); q.ellipse(cx + k * 11, 24 + d, 2.6, 2.4, skin); q.poly([[cx + k * 10, 27 + d], [cx + k * 14, 27 + d], [cx + k * 15, 31 + d], [cx + k * 11, 31 + d]], CUFF) }
    const laugh = (x: number, y: number, wide: number) => { p.rect(x, y, wide, 5, INK); p.rect(x, y, wide, 2, WHITE); p.rect(x + 1, y + 4, wide - 2, 1, hex('#d8605a')) }
    const pistol = (q: Pixels, x: number, y: number, k: number) => { q.line(x + k * 6, y - 5, x - k * 2, y + 2, hex('#8a5230'), 2); q.line(x + k * 6, y - 6, x, y - 1, lit(STEEL, 0.8)); tube(q, [[x - k * 2, y + 2, 1.7], [x - k * 4, y + 6, 1.9]], plain(MAHOGANY)); q.rect(x - 1, y - 1, 2, 2, GOLD) }
    if (side) {
      before(p, q => akimbo(q, -0.6))
      before(p, q => boot(q, cx - s * 6, 1, s > 0 ? 2 : 0)); before(p, q => boot(q, cx + 1 + s * 6, 1, s < 0 ? 2 : 0))
      before(p, q => { q.poly([[cx - 5, 37 + d], [cx + 5, 37 + d], [cx + 7, 44 + d], [cx + 5, 54 + d], [cx - 5, 54 + d]], slab(shirt, cx - 5, 12)) })
      before(p, q => { q.poly([[cx - 6, 36 + d], [cx + 2, 36 + d], [cx + 3, 48 + d], [cx + 2, 60 + d], [cx - 11 - w, 61 + d], [cx - 7, 48 + d]], slab(LEATHER, cx - 10, 13)); q.line(cx + 2, 37 + d, cx + 2, 59 + d, GOLD); q.line(cx + 1, 60 + d, cx - 10 - w, 60 + d, GOLD) }); p.rect(cx - 7, 49 + d, 13, 2, strap); p.rect(cx + 3, 49 + d, 2, 2, GOLD)
      before(p, q => pistol(q, cx + 4, 43 + d, 1))
      before(p, q => { q.ellipse(cx + 1, hy + 1, 6.6, 7, blond); q.ellipse(cx + 3, hy + 1, 5.8, 6.6, skin); q.rect(cx + 8, hy, 2, 2, skin) }); p.rect(cx + 5, hy - 1, 2, 1, INK); p.set(cx + 4, hy, INK); p.set(cx + 7, hy, INK); laugh(cx + 4, hy + 3, 5)
      before(p, q => braid(q, cx - 3, hy + 4)); before(p, q => hat(q, cx + 1, hy - 4))
      before(p, wheel); before(p, q => grip(q, [cx, 40 + d])); before(p, q => orb(q, cx - 1, 39 + d, 4.2, 3.6, hex('#5c3424')))
      return
    }
    if (back) before(p, wheel)
    for (const k of [-1, 1]) before(p, q => boot(q, cx + k * 4, k, s * k > 0 ? 3 : 0))
    if (!back) before(p, q => akimbo(q, 1))
    before(p, q => { q.poly([[cx - 8, 37 + d], [cx + 8, 37 + d], [cx + 7, 48 + d], [cx + 11 + w, 62 + d], [cx - 11 + w, 62 + d], [cx - 7, 48 + d]], slab(LEATHER, cx - 10, 20)); q.rect(cx - 10 + w, 61 + d, 21, 1, GOLD) })
    if (back) { p.rect(cx - 1, 40 + d, 1, 21, CUFF); p.rect(cx - 7, 49 + d, 14, 2, strap); for (const k of [-1, 1]) p.rect(cx + k * 4 - 1, 46 + d, 2, 2, GOLD) } else {
      before(p, q => { q.poly([[cx - 4, 36 + d], [cx + 4, 36 + d], [cx + 4, 50 + d], [cx + 5, 58 + d], [cx - 5, 58 + d], [cx - 4, 50 + d]], shirt); q.rect(cx - 5, 55 + d, 10, 4, hex('#4a3a34')) }); for (const u of [-5, 4]) p.rect(cx + u, 38 + d, 1, 22, GOLD)
      p.rect(cx - 5, 49 + d, 10, 2, strap); p.rect(cx - 5, 52 + d, 10, 2, strap); p.rect(cx - 1, 49 + d, 3, 2, GOLD); p.rect(cx - 3, 52 + d, 3, 2, GOLD); p.rect(cx - 3, 37 + d, 6, 1, hex('#f2c8b0')); before(p, q => pistol(q, cx, 43 + d, 1)); p.rect(cx + 7, 42 + d, 2, 2, WHITE)
    }
    before(p, q => { q.ellipse(cx, hy + 1, 7.4, 7.4, blond); if (!back) q.ellipse(cx, hy + 1.5, 6.2, 6.8, skin) })
    if (back) { before(p, q => { q.poly([[cx - 6, hy], [cx + 6, hy], [cx + 5, hy + 9], [cx - 5, hy + 9]], (x, y) => ((x + (y >> 1)) % 4 ? blond : lit(blond, 0.7))) }); before(p, q => akimbo(q, -1)) } else {
      for (const x of [cx - 5, cx + 2]) { p.rect(x, hy, 3, 1, INK); p.set(x, hy + 1, INK); p.set(x + 2, hy + 1, INK) } p.rect(cx - 1, hy + 2, 1, 1, lit(skin, 0.7)); laugh(cx - 3, hy + 3, 6); before(p, q => wheel(q))
    }
    before(p, q => braid(q, X(7), hy + 4)); before(p, q => hat(q, cx, hy - 3)); before(p, q => grip(q, [X(-7), 41 + d])); before(p, q => orb(q, X(-8), 39 + d, 4, 3.4, hex('#5c3424')))
  } },

  /** The sun's own tyrant in the middle of a roar: a green head that is mostly teeth, a mane of red feathers down to the shoulders, great tan horns along its back and behind its jaw, a red sun drawn on its side, and a gray body on legs like towers. */
  gishathSunsAvatar: { w: 124, h: 88, body: 43, paint(p, view, step) {
    const foot = 86, s = legs(step), dip = sink(step), w = sway(step), roar = step === 2 ? 1 : 0, skin = hide(ASH), far = hide(SLATE), blaze = [SCARLET, SCARLET, hex('#a82820')], hot = [FLAME, ORANGE, SCARLET]
    const trunk: Ink = (u, l, _t, x, y) => ((x + y * 2) % 9 < 2 && u < 0 ? lit(ASH, 0.8) : tone(u > 0.5 ? lit(ASH, 1.12) : ASH, l))
    const sun = (x: number, y: number) => { for (let i = 0; i < 60; i++) { const a = i * 0.24, r = 0.6 + i * 0.085; p.set(x + Math.cos(a) * r, y + Math.sin(a) * r, i > 34 ? hex('#8e2018') : SCARLET) } }
    if (view === 'side') {
      fan(5, 62, 130, (a, i) => quill(p, 15, 46 + w * 2, a + w * 5, 15, 2.6, i % 2 ? blaze : [ORANGE, SCARLET, SCARLET]))
      tube(p, [[44, 42 + dip, 13], [29, 33 + dip, 8.5], [20, 35 + w, 5.4], [15, 46 + w * 2, 3]], (u, l, t, x, y) => (u < -0.35 && t > 0.3 ? SCARLET : trunk(u, l, t, x, y)))
      before(p, q => haunch(q, 64, 50, [0.3, 1, -0.1, -1][step % 4], foot, 1.4, far, SLATE))
      before(p, q => { fan(3, 190, 250, a => quill(q, 84, 57 - s, a, 10, 2, hot)); paw(q, [[82, 48 + dip, 4.4], [85, 57 - s, 3.4], [92, 59 - s, 2.8]], 1, far) })
      for (const [x, y, u, v, r] of [[52, 29, -6, -10, 3], [59, 27, -7, -15, 3.6], [67, 26, -4, -21, 4.4], [76, 23, 1, -20, 4]]) before(p, q => horn(q, x, y + dip, u, v, r, 3))
      tube(p, [[46, 44 + dip, 15], [60, 42 + dip, 16], [75, 41 + dip, 14]], trunk)
      before(p, q => haunch(q, 50, 50, [-0.1, -1, 0.3, 1][step % 4], foot, 1.65, skin, ASH))
      before(p, q => {
        fan(9, 120, 215, (a, i) => { const t = i / 8; quill(q, 78 - t * 6, 50 - t * 24 + dip, a + w * 3, 15 - (i % 2) * 3, 3.2, i % 2 ? blaze : [SCARLET, ORANGE, SCARLET, hex('#a82820')]) })
        tube(q, [[75, 41 + dip, 12], [84, 32 + dip, 11.6], [92, 25 + dip, 9]], (u, l, _t, x, y) => (u > 0.55 ? tone(hex('#7d8e6c'), l) : (x * 2 + y * 3) % 7 < 1 ? hex('#a82820') : tone(SCARLET, l)))
        for (let k = 0; k < 4; k++) fan(4, 0, 1, (t, i) => quill(q, 74 + t * 15 + k * 2, 32 - t * 13 + k * 5 + dip, 172 - k * 12 + w * 2, 11, 2.2, (i + k) % 2 ? [ORANGE, SCARLET, hex('#a82820')] : [SCARLET, SCARLET, hex('#a82820')]))
      })
      for (const [x, y, u, v] of [[82, 19, -8, -8], [88, 15, -6, -9]]) before(p, q => horn(q, x, y + dip, u, v, 2.4, 1))
      before(p, q => jaws(q, 94, 24 + dip, -7 - roar * 3, 1.5, TEAL, SCARLET, FLAME))
      fan(6, 95, 190, (a, i) => quill(p, 90, 35 + dip, a + w * 4, 12 - (i % 2) * 3, 1.9, hot)); before(p, q => horn(q, 92, 35 + dip, -9, -10, 3, -3)); p.ellipse(84, 47 + dip, 6.4, 6.4, hex('#e0b25e')); sun(84, 47 + dip)
      before(p, q => { fan(4, 150, 235, (a, i) => quill(q, 70, 61 + s, a, 12 - (i % 2) * 2, 2.2, hot)); paw(q, [[72, 52 + dip, 5], [71, 61 + s, 4], [79, 65 + s, 3]], 1, skin) })
      return
    }
    const back = view === 'back', e = back ? -1 : 1, cx = 62, X = (u: number) => cx + e * u, hy = 32 + dip
    const tail = (q: Pixels) => { fan(5, e > 0 ? -140 : -95, e > 0 ? -85 : -40, (a, i) => quill(q, X(-40) - w * e * 2, 30, a + w * 6, 17, 2.8, i % 2 ? blaze : [ORANGE, SCARLET, SCARLET])); tube(q, [[X(-4), 58, 11], [X(-21), 60, 8], [X(-35), 49, 5.4], [X(-40) - w * e * 2, 30, 3]], trunk) }
    const arm = (q: Pixels, k: number, y: number) => { fan(4, k > 0 ? -30 : 210, k > 0 ? 50 : 130, (a, i) => quill(q, cx + k * 22, 55 + y, a, 11 - (i % 2) * 2, 2.2, hot)); paw(q, [[cx + k * 14, 47 + dip, 5], [cx + k * 22, 55 + y, 4], [cx + k * 20, 63 + y, 3]], k, k > 0 ? far : skin) }
    const spikes = () => { for (const k of [-1, 1]) for (const [x, y, u, v, r] of [[8, 24, 6, -19, 3.6], [14, 30, 13, -14, 4]]) before(p, q => horn(q, cx + k * x, y + dip, k * u, v, r, -k * 4)) }
    if (!back) tail(p)
    for (const k of [-1, 1]) before(p, q => haunch(q, cx + k * 12, 57, 0, foot - (s * k > 0 ? 5 : 0), 1.65, k > 0 ? far : skin, k > 0 ? SLATE : ASH, 0, k))
    before(p, q => tube(q, [[cx, 60 + dip, 15], [cx, 44 + dip, 17.5]], (u, l, t, x, y) => (back ? trunk(-Math.abs(u), l, t, x, y) : Math.abs(x - cx) < 9 && y % 4 === 0 ? lit(ASH, 0.76) : tone(ASH, l))))
    before(p, q => arm(q, -1, s)); before(p, q => arm(q, 1, -s)); if (!back) spikes()
    before(p, q => {
      fan(15, 125, 415, (a, i) => quill(q, cx, hy + 3, a + w * 2, 27 - (i % 2) * 5, 3.8, i % 2 ? blaze : [SCARLET, ORANGE, SCARLET, hex('#a82820')]))
      if (back) fan(7, 50, 130, (a, i) => quill(q, cx, hy + 6, a, 24 - (i % 2) * 5, 4, i % 2 ? blaze : [SCARLET, ORANGE, SCARLET, hex('#a82820')]))
    })
    if (back) { orb(p, cx, hy - 6, 10, 8, TEAL); p.rect(cx - 3, hy - 13, 6, 12, SCARLET); spikes(); for (const [y, v, r] of [[40, -16, 4], [50, -14, 3.6], [59, -11, 3]]) before(p, q => horn(q, cx, y + dip, 0, v, r, 0)); before(p, tail); return }
    for (const k of [-1, 1]) { fan(4, k > 0 ? -5 : 185, k > 0 ? 60 : 120, a => quill(p, cx + k * 9, hy + 9, a + w * 3, 12, 2, hot)); before(p, q => horn(q, cx + k * 11, hy + 6, k * 9, -7, 2.8, -k * 3)); before(p, q => horn(q, cx + k * 7, hy - 11, k * 4, -9, 2.2, -k)) }
    before(p, q => gape(q, cx, hy + 2, 1.7, TEAL, SCARLET, FLAME))
  } },

  /** The Butcher as she steps ashore, sword already pointing at the land she means to have: a bronze helmet with two tall horns, a pale narrow face, ribbed bronze armor with spiked shoulders, red at the hips, white linen behind her legs and a dark cloak. */
  vonaButcherOfMagan: { w: 92, h: 74, body: 47, paint(p, view, step) {
    const s = legs(step), d = sink(step), w = sway(step), side = view === 'side', back = view === 'back', e = back ? -1 : 1, cx = side ? 32 : back ? 52 : 40, X = (u: number) => cx + e * u, hy = (side ? 26 : 27) + d
    const mail = (q: Pixels, at: Knot[]) => tube(q, at, (_u, l, t) => (Math.floor(t * 12) % 3 === 0 ? UMBER : l < -0.3 ? SHINE : tone(BRONZE, l)))
    const leg = (q: Pixels, x: number, k: number, up: number, f: RGB) => { mail(q, [[x, 55, 3.8], [x + k, 62 - up, 3.4]]); tube(q, [[x + k, 62 - up, 3.2], [x + k * 0.5, 69 - up, 2.6]], plain(f)); orb(q, x + k, 61 - up, 3.2, 2.8, SHINE); q.poly([[x - 3, 69 - up], [x + 3, 69 - up], [x + (side ? 8 : 3 + Math.max(0, k) * 2), 73 - up], [x - 3 - (side ? 0 : Math.max(0, -k) * 2), 73 - up]], f) }
    const sword = (q: Pixels, [x, y]: Pt, long: number, rise: number) => { const k = side ? 1 : e, n = Math.hypot(long, rise), u = (k * long) / n, v = -rise / n; for (let i = 0; i <= n; i++) { const a = x + u * i, b = y + v * i; q.rect(a, b, 1, i > n - 3 ? 1 : 2, i > n - 4 ? hex('#ffe6c4') : hex('#e89a68')); q.rect(a, b + 2, 1, i > n - 5 ? 0 : 1, hex('#96482e')) } tube(q, [[x + u * 3 - v * 6, y + v * 3 + u * 6 * k, 1], [x + u * 4, y + v * 4, 1.4], [x + u * 3 + v * 6, y + v * 3 - u * 6 * k, 1]], plain(GOLD)); tube(q, [[x, y, 2.4], [x + u * 2, y + v * 2, 2.4]], plain(PALE)) }
    const pauldron = (q: Pixels, x: number, k: number) => { for (const [u, v] of [[8, -7], [9, -2]]) tube(q, [[x, 39 + d, 2.4], [x + k * u, 39 + d + v, 0.7]], plain(BRONZE)); orb(q, x, 39 + d, 5, 4.2, BRONZE); q.line(x - 3, 37 + d, x + 2, 36 + d, SHINE); q.line(x - 4, 41 + d, x + 3, 41 + d, UMBER) }
    const helmet = (q: Pixels, x: number, y: number) => {
      if (side) { q.poly([[x - 7, y], [x - 9, y - 8], [x - 7, y - 17], [x - 3, y - 9], [x + 1, y - 7], [x + 4, y - 10], [x + 9, y - 19], [x + 10, y - 9], [x + 7, y]], (u, v) => (u > x + 6 && v < y - 8 ? SHINE : u < x - 4 ? lit(BRONZE, 0.76) : v < y - 5 ? lit(BRONZE, 1.2) : BRONZE)); q.line(x + 1, y - 7, x + 1, y - 2, SHINE); q.poly([[x - 11, y - 3], [x - 7, y - 2], [x + 7, y - 2], [x + 12, y - 4], [x + 8, y + 1], [x - 7, y + 1]], SHINE); q.line(x - 7, y + 1, x + 7, y + 1, UMBER); return }
      q.poly([[x - 7, y], [x - 10, y - 9], [x - 7, y - 19], [x - 4, y - 11], [x, y - 8], [x + 4, y - 11], [x + 7, y - 19], [x + 10, y - 9], [x + 7, y]], (u, v) => (v < y - 14 ? SHINE : u > x + 4 ? lit(BRONZE, 0.72) : u < x - 4 ? lit(BRONZE, 1.2) : BRONZE)); q.rect(x - 1, y - 9, 2, 7, SHINE); q.poly([[x - 12, y - 4], [x - 7, y - 2], [x + 7, y - 2], [x + 12, y - 4], [x + 8, y + 1], [x - 8, y + 1]], SHINE); q.rect(x - 7, y + 1, 14, 1, UMBER); if (!back) q.ellipse(x, y - 3, 1.6, 1.6, hex('#b02a34'))
    }
    const cloak = (q: Pixels, pts: Pt[]) => q.poly(pts, (x, y) => ((x + Math.round(Math.sin(y * 0.2 + step) * 1.5)) % 6 < 2 ? lit(CLOAK, 0.72) : CLOAK))
    const cloth: Fill = (x, y) => ((x + (y >> 3)) % 5 === 0 ? lit(LINEN, 0.76) : LINEN)
    if (side) {
      before(p, q => cloak(q, [[cx - 3, 37 + d], [cx + 3, 38 + d], [cx - 2, 56], [cx - 12 - w * 2, 68 + w], [cx - 20 - w * 2, 64], [cx - 12, 48]]))
      before(p, q => leg(q, cx - s * 7, 1, s > 0 ? 2 : 0, hex('#75808e')))
      before(p, q => q.poly([[cx - 6, 52 + d], [cx + 3, 52 + d], [cx + 4, 62], [cx - 1, 69], [cx - 9 - w, 67]], cloth))
      before(p, q => leg(q, cx + 1 + s * 7, 1, s < 0 ? 2 : 0, BRONZE))
      before(p, q => { q.poly([[cx - 5, 37 + d], [cx + 4, 36 + d], [cx + 8, 42 + d], [cx + 5, 50 + d], [cx + 6, 54 + d], [cx - 6, 54 + d]], (x, y) => (y % 3 === 0 ? UMBER : x > cx + 3 ? SHINE : BRONZE)); q.rect(cx - 6, 52 + d, 12, 4, (x) => (x % 3 ? hex('#a82c34') : SHINE)) })
      before(p, q => { q.ellipse(cx + 1, hy + 2, 6, 7, hex('#2c2430')); q.ellipse(cx + 3, hy + 2, 5.2, 6.6, PALE); q.rect(cx + 8, hy + 2, 2, 2, PALE) }); p.rect(cx + 5, hy + 1, 2, 2, hex('#a01828')); p.line(cx + 4, hy, cx + 7, hy + 1, INK); p.rect(cx + 5, hy + 6, 3, 1, hex('#8a2a38')); p.set(cx + 6, hy + 7, WHITE)
      before(p, q => helmet(q, cx + 1, hy - 1))
      const h: Pt = [cx + 21, 35 + d - w]
      before(p, q => sword(q, h, 32, 11)); before(p, q => mail(q, [[cx + 1, 40 + d, 3.4], [cx + 11, 40 + d, 3], [cx + 19, 36 + d - w, 2.6]])); before(p, q => pauldron(q, cx, -1))
      return
    }
    const h: Pt = [X(23), 35 + d - w], arms = () => { before(p, q => sword(q, h, 23, 13)); before(p, q => mail(q, [[X(8), 40 + d, 3.4], [X(15), 40 + d, 3], [X(21), 36 + d - w, 2.6]])); before(p, q => { mail(q, [[X(-9), 40 + d, 3.4], [X(-14), 47 + d, 3], [X(-13) + s, 54 + d, 2.4]]); q.ellipse(X(-13) + s, 56 + d, 2.3, 2.6, PALE) }); for (const k of [-1, 1]) before(p, q => pauldron(q, cx + k * 8, k)) }
    const drape = (q: Pixels) => cloak(q, [[X(-7), 37 + d], [X(8), 37 + d], [X(13), 48], [X(18) + w * e, 64 + w], [X(11), 69], [X(4), 66], [X(-4), 69 + w], [X(-11) + w * e, 66]])
    if (!back) before(p, drape)
    before(p, q => q.poly([[cx - 5, 53 + d], [cx + 5, 53 + d], [cx + 15 * e + w, 64], [cx + 10 * e + w, 69], [cx + 3 * e, 70], [cx - 6 * e + w, 67]], cloth))
    for (const k of [-1, 1]) before(p, q => leg(q, cx + k * 5, k, s * k > 0 ? 3 : 0, k === e ? hex('#75808e') : BRONZE))
    before(p, q => { q.poly([[cx - 8, 37 + d], [cx + 8, 37 + d], [cx + 6, 46 + d], [cx + 7, 53 + d], [cx - 7, 53 + d], [cx - 6, 46 + d]], (x, y) => (Math.abs(x + 0.5 - cx) < 1 ? SHINE : (y + Math.round(Math.abs(x + 0.5 - cx) * 0.5)) % 4 === 0 ? UMBER : x < cx - 3 ? lit(BRONZE, 1.2) : x > cx + 4 ? lit(BRONZE, 0.76) : BRONZE)); for (const k of [-1, 1]) q.ellipse(cx + k * 6, 55 + d, 4, 3.6, (x) => ((x + 40) % 3 ? hex('#a82c34') : SHINE)); q.rect(cx - 7, 51 + d, 14, 2, GOLD) })
    if (back) { arms(); before(p, drape); before(p, q => { q.ellipse(cx, hy + 2, 6.4, 7, hex('#2c2430')); q.rect(cx - 5, hy + 4, 10, 8, hex('#2c2430')) }); before(p, q => helmet(q, cx, hy - 1)); return }
    p.ellipse(X(-4), 43 + d, 2.4, 2.4, INK); p.ellipse(X(-4), 43 + d, 1.2, 1.2, GOLD); arms()
    before(p, q => { for (const k of [-1, 1]) tube(q, [[cx + k * 5, hy, 2], [cx + k * 6, hy + 6, 1.8], [cx + k * 7, hy + 11 + w * 0.5, 0.8]], plain(hex('#2c2430'))); q.poly([[cx - 5, hy - 2], [cx + 5, hy - 2], [cx + 5, hy + 4], [cx + 2, hy + 9], [cx - 2, hy + 9], [cx - 5, hy + 4]], (x) => (x > cx + 2 ? lit(PALE, 0.82) : PALE)) })
    for (const k of [-1, 1]) { p.rect(k < 0 ? cx - 4 : cx + 1, hy + 2, 3, 1, INK); p.rect(k < 0 ? cx - 3 : cx + 2, hy + 3, 1, 1, hex('#c01c30')) } p.rect(cx - 2, hy + 6, 4, 1, hex('#8a2a38')); p.set(cx - 2, hy + 7, WHITE); p.set(cx + 1, hy + 7, WHITE)
    before(p, q => helmet(q, cx, hy - 1))
  } },
} satisfies Record<string, Beast>
