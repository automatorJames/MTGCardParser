import { type Fill, hex, lit, Pixels, type RGB } from '../pixels.ts'
import { type Beast, GOLD, INK, legs, orb, sink, WHITE } from './tools.ts'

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

type Turned = (u: number, v: number) => Pt
const turned = (x: number, y: number, way: number, z = 1): Turned => { const a = way * Math.PI / 180, c = Math.cos(a) * z, s = Math.sin(a) * z; return (u, v) => [x + u * c - v * s, y + u * s + v * c] }
const IVORY = hex('#fff2d2'), MAW = hex('#4c1424'), TONGUE = hex('#d06a5c')

/** The head of a great flesh eater from the side, turned by so many degrees, with its jaw dropped by so many more. Gives the way from its own measures to the canvas. */
const jaws = (p: Pixels, x: number, y: number, way: number, gap: number, z: number, skin: RGB, chin: RGB, eye: RGB) => {
  const up = turned(x, y, way, z), low = turned(...up(-1, 3), way + gap, z), shape = (at: Turned, pts: Pt[], f: Fill) => p.poly(pts.map(([u, v]) => at(u, v)), f)
  p.poly([up(-3, 2), up(14, 1), low(13, 0), low(0, 3)], MAW); shape(low, [[1, 0], [5, -2.4], [11, -2], [12, 0.5], [3, 1.5]], TONGUE)
  for (const u of [5.5, 8.5, 11.5, 14]) shape(low, [[u - 1, 0], [u + 1, 0], [u + 0.2, -3.4]], IVORY)
  shape(low, [[-6, -3], [-1, -1], [14, -0.6], [15.4, 1], [13, 3.4], [5, 4.6], [-3, 5], [-7, 2]], chin)
  for (const u of [3.5, 6.5, 9.5, 12.5, 15.4]) shape(up, [[u - 1, 1.6], [u + 1, 1.6], [u, u === 6.5 || u === 12.5 ? 6 : 4.6]], IVORY)
  shape(up, [[-8, -3], [-3, -7], [5, -7], [13, -6.4], [17, -4], [17.8, 0], [16.4, 2.6], [9, 1.6], [3, 2.6], [-2, 5], [-8, 5]], skin); shape(up, [[3, 0.6], [9, 0], [16.6, 1], [16.4, 2.6], [9, 1.6], [3, 2.6]], lit(skin, 0.72))
  const [ex, ey] = up(2, -2.6); p.rect(Math.round(ex) - 2, Math.round(ey) - 1, 4, 3, eye); p.rect(Math.round(ex), Math.round(ey) - 1, 1, 3, INK); p.line(...up(-1, -5), ...up(6, -3.6), lit(skin, 0.45)); p.rect(...up(15, -2), 1, 1, INK)
  return up
}
/** The same head from the front, mouth open. */
const gape = (p: Pixels, cx: number, cy: number, z: number, skin: RGB, chin: RGB, eye: RGB) => {
  const shape = (pts: Pt[], f: Fill) => p.poly(pts.map(([u, v]) => [cx + u * z, cy + v * z]), f)
  shape([[-6.6, 1], [6.6, 1], [6, 10], [3.4, 15], [-3.4, 15], [-6, 10]], chin); shape([[-5.2, 1], [5.2, 1], [4.6, 9], [2.6, 13], [-2.6, 13], [-4.6, 9]], MAW); shape([[-2, 7], [2, 7], [2.6, 12.6], [-2.6, 12.6]], TONGUE)
  for (const k of [-1, 1]) for (const [u, v, n] of [[4.4, 3, 3.6], [2.6, 4.4, 4.6], [0.9, 4.6, 2.8], [4, 10.4, -3.4], [2.2, 13, -3]]) shape([[k * u - 0.9, v], [k * u + 0.9, v], [k * u, v + n]], IVORY)
  shape([[-8.6, -4], [-6, -8], [6, -8], [8.6, -4], [7.6, 0], [5.8, 1], [5.6, 3.6], [3.4, 5], [-3.4, 5], [-5.6, 3.6], [-5.8, 1], [-7.6, 0]], x => (x > cx + 3.4 * z ? lit(skin, 0.78) : x < cx - 4.4 * z ? lit(skin, 1.15) : skin))
  for (const k of [-1, 1]) {
    const x = Math.round(cx + k * 5.4 * z - 2), y = Math.round(cy - 3.6 * z); p.rect(x, y, 4, 4, eye); p.rect(x + (k > 0 ? 1 : 2), y, 1, 4, INK)
    p.line(cx + k * 8 * z, cy - 5.4 * z, cx + k * 2.6 * z, cy - 2.6 * z, lit(skin, 0.42), 2); p.rect(cx + k * 2 * z - (k > 0 ? 0 : 1), cy + 2.4 * z, 1, 2, INK)
  }
}
/** A leg with its heel high off the ground, and three toes. */
const haunch = (p: Pixels, x: number, y: number, k: number, foot: number, z: number, ink: Ink, toe: RGB, d = 1, out = 0) => {
  const up = k < 0 ? 3 * z : 0, fx = x + k * 5 * z, n = foot - y
  if (out) tube(p, [[x, y, 6 * z], [x + out * 1.5 * z, y + n * 0.3, 6.2 * z], [x + out * 2.5 * z, y + n * 0.62 - up, 2.8 * z], [fx, foot - 2 - up, 2.4 * z]], ink)
  else tube(p, [[x, y, 7 * z], [x + d * 4 * z + k * 2 * z, y + n * 0.4 - up * 0.4, 4.6 * z], [fx - d * 3 * z, y + n * 0.68 - up, 2.8 * z], [fx, foot - 2 - up, 2.4 * z]], ink)
  const w = Math.round(3 * z); p.rect(fx - w, foot - 2 - up, w * 2 + 1 + (d ? 2 : 0), 2, toe); for (const u of [-w, 0, w]) p.rect(fx + u + (d ? 1 : 0), foot - 1 - up, 2, 2, INK)
}

const SEA = hex('#2c6c80'), DEEP = hex('#1c4658'), SURF = hex('#7cc0cc'), FOAM = hex('#eef8fa')
const JADE = hex('#56a644'), MOSS = hex('#2f6a34'), SUIT = hex('#34465c'), SEAM = hex('#7f97ae'), FACE = hex('#6f9ad2'), FINS = hex('#dc4460'), GARNET = hex('#8e2444')
/** A breaker that stands up behind somebody and curls over their head, streaked with foam that runs up it. */
const breaker = (p: Pixels, X: (u: number) => number, e: number, step: number) => {
  const w = sway(step)
  tube(p, [[X(-22), 84, 15], [X(-33), 62, 13], [X(-33), 38, 11.5], [X(-20), 17 - w, 9.5], [X(2), 9 + w, 6.5], [X(20), 11 - w, 4.5], [X(31), 20 + w, 2.4]], (c, _l, t) => {
    const u = c * e, k = Math.round(u * 4.4) * 3.7 + t * 30 - step * 1.5
    return u < -0.72 || t > 0.95 ? FOAM : ((k % 6) + 6) % 6 < 1.5 ? (u < 0.2 ? FOAM : SURF) : u < -0.25 ? SURF : u < 0.4 ? SEA : DEEP
  })
  for (let i = 0; i < 11; i++) { const t = i / 10, a = (200 + t * 128) * Math.PI / 180, r = 2.6 + ((i * 7 + step * 2) % 4) * 0.7; p.ellipse(X(-4 + Math.cos(a) * 37), 42 + Math.sin(a) * 36 + w, r, r, (_x, y) => (y > 42 + Math.sin(a) * 36 + w + r * 0.35 ? SURF : FOAM)) }
  for (let i = 0; i < 8; i++) { const r = 2.5 + ((i * 5 + step) % 3); p.ellipse(X(-40 + i * 5.4), 82, r + 1, r, (_x, y) => (y > 83 + i % 2 ? SURF : FOAM)) }
}

const GILL = hex('#dfe3a8'), FERN = hex('#4f9a62'), SHELL = hex('#2f7054'), TOAD = hex('#7fa552'), RUIN = hex('#8a6a4c'), SPORE = hex('#e6f45a')
/** A round cap seen from below, with gills from its middle to its rim. */
const gills = (p: Pixels, cx: number, cy: number, rx: number, ry: number, n: number, f: RGB) => p.ellipse(cx, cy, rx, ry, (x, y) => {
  const u = (x + 0.5 - cx) / rx, v = (y + 0.5 - cy) / ry, r = Math.hypot(u, v), a = Math.atan2(v, u) / Math.PI * n
  return r > 0.93 ? lit(f, 1.25) : Math.abs(a - Math.round(a)) < 0.2 ? lit(f, 0.62) : u * 0.5 + v * 0.8 > 0.5 ? lit(f, 0.82) : f
})
/** A frond of fungus that stands on a bent stalk and droops in a fan of ribs. */
const frond = (p: Pixels, x0: number, y0: number, x: number, y: number, k: number, z: number, w: number) => {
  tube(p, [[x0, y0, 5 * z], [x0 + k * 5 * z, (y0 + y) / 2, 4.4 * z], [x + k * 2, y + 1, 4.6 * z]], plain(SHELL))
  before(p, q => { for (let i = 0; i < 9; i++) { const a = (k > 0 ? -95 + i * 24 : 275 - i * 24) + w * 3; quill(q, x, y, a, (11.5 + i * 0.75) * z, 2.7 * z, i % 2 ? [FERN, lit(FERN, 1.25), hex('#b4dc8c')] : [SHELL, FERN, lit(FERN, 1.2)]) } q.ellipse(x, y, 4 * z, 3.4 * z, FERN) })
}
const shell = (p: Pixels, x: number, y: number, r: number) => before(p, q => q.ellipse(x, y, r, r * 0.9, (u, v) => { const d = Math.hypot(u + 0.5 - x, (v + 0.5 - y) / 0.9) / r, n = Math.hypot(u + 0.5 - x, v + 0.5 - y - r * 0.7); return d > 0.84 && v < y ? hex('#8cc07c') : Math.floor(n / 2) % 3 === 0 ? SHELL : lit(SHELL, 1.3) }))
/** A broken tower of an old city, as wide as a hand is large. */
const tower = (p: Pixels, x: number, y: number, foot: number, seed: number) => before(p, q => {
  q.rect(x - 8, y + 4, 16, foot - y - 4, (u, v) => { const row = Math.floor((v - y) / 5); return Math.floor(v - y) % 5 === 4 || (Math.floor(u - x) + row * 4 + 80) % 8 === 0 ? lit(RUIN, 0.6) : u > x + 3 ? lit(RUIN, 0.76) : u < x - 5 ? lit(RUIN, 1.22) : RUIN })
  q.rect(x - 10, y, 20, 4, (u, v) => (v < y + 1 ? lit(RUIN, 1.35) : u > x + 4 ? lit(RUIN, 0.8) : RUIN)); q.rect(x - 2, y + 9, 4, 6, hex('#2c2420')); q.rect(x - 1, y + 11, 2, 4, SPORE)
  q.rect(x - 8, y + 4, 3 + seed, 3, JADE); q.rect(x - 7, y + 7, 2, 2 + seed, MOSS); q.rect(x + 4, foot - 4, 5, 4, MOSS)
})
/** A hand of three thick fingers that holds on to what is under it. */
const grip = (p: Pixels, x: number, y: number) => { for (const u of [-5, 0, 5]) before(p, q => { tube(q, [[x + u * 0.5, y - 4, 2.8], [x + u, y, 2.5], [x + u * 1.2, y + 4, 1.9]], plain(TOAD)); q.rect(x + u * 1.2 - 1, y + 5, 2, 3, IVORY) }) }

const HIDE = hex('#a8622e'), OLIVE = hex('#c0a238'), SOOT = hex('#3a3442'), BONE = hex('#efe4c8'), DUST = hex('#8d7a72')
/** Hide with dark bars over the back. */
const barred = (f: RGB): Ink => (u, l, t) => (Math.abs(u) > 0.1 && Math.floor(t * 26) % 4 === 0 && u < 0 ? lit(f, 0.66) : tone(f, l))
const skull = (p: Pixels, x: number, y: number, drop: number) => before(p, q => { q.ellipse(x, y, 4, 3.8, BONE); q.rect(x - 2, y + 3 + drop, 5, 2, lit(BONE, 0.82)); q.rect(x - 2, y - 1, 2, 2, INK); q.rect(x + 1, y - 1, 2, 2, INK) })
const ribs = (p: Pixels, x: number, y: number, k: number) => before(p, q => { q.line(x, y, x + k * 12, y + 1, BONE, 1); for (let i = 1; i < 5; i++) { q.line(x + k * i * 2.7, y, x + k * (i * 2.7 + 1), y - 4, BONE, 1); q.line(x + k * i * 2.7, y, x + k * (i * 2.7 + 1), y + 3, lit(BONE, 0.8), 1) } })
const heap = (p: Pixels, cx: number, wide: number, foot: number, step: number) => {
  before(p, q => q.poly([[cx - wide, foot], [cx - wide * 0.8, foot - 4], [cx - wide * 0.35, foot - 8], [cx + wide * 0.3, foot - 7], [cx + wide * 0.82, foot - 4], [cx + wide, foot]], (x, y) => ((x * 5 + y * 7) % 13 < 2 ? lit(DUST, 0.68) : (x * 3 + y * 11) % 17 < 2 ? lit(DUST, 1.3) : DUST)))
  ribs(p, cx - 8, foot - 4, 1); ribs(p, cx + wide * 0.9, foot - 2, -1); skull(p, cx - 28, foot - 6, step % 2); skull(p, cx + 28, foot - 6, (step + 1) % 2); before(p, q => q.line(cx - wide * 0.86, foot - 1, cx - wide * 0.74, foot - 4, BONE, 2))
}

const WIRE = hex('#a06a1c'), STEELY = hex('#a9aebd'), GILT = hex('#d6a43c'), SASH = hex('#cc4a2c'), LINEN = hex('#f2ecdf'), PALE = hex('#ecc6a6'), LOCKS = hex('#34283a'), LEGGING = hex('#6b4a3e'), BOOT = hex('#2e2630')
const RUST = hex('#9c3626'), PLUME = hex('#d2452c'), SLATE = hex('#857b96'), ROCK = hex('#3a2a34')

/** The Lost Caverns of Ixalan. */
export const CAVERNS = {
  /** A merfolk witch with one hand high and the other held out, and the great wave that does as she says curling up behind her: a blue face between crimson fins, a collar and belt of carved jade, a dark suit with pale seams, and long streamers with crimson ends. */
  tishanasTidebinder: { w: 100, h: 90, body: 51, paint(p, view, step) {
    const s = legs(step), d = sink(step), w = sway(step), side = view === 'side', back = view === 'back', e = back ? -1 : 1, cx = 54 + (back ? -8 : 0), X = (u: number) => cx + e * u, hy = 39 + d, foot = 87
    const suit: Ink = (u, l, t) => (Math.abs(((t * 5 + u * 0.8) % 1 + 1) % 1 - 0.5) < 0.09 ? SEAM : tone(SUIT, l)), ribbon = [SUIT, SUIT, GARNET, FINS]
    const hand = (q: Pixels, x: number, y: number, way: number) => { for (const a of [-42, -12, 18]) { const r = (way + a) * Math.PI / 180; q.line(x, y, x + Math.cos(r) * 6, y + Math.sin(r) * 6, FACE, 2) } q.ellipse(x + 0.5, y + 0.5, 2.5, 2.5, FACE) }
    const leg = (q: Pixels, x: number, k: number, up: number) => { tube(q, [[x, 65, 4.4], [x + k, 74 - up, 3.3], [x + k, 83 - up, 2.4]], suit); q.ellipse(x + k, 74 - up, 2.6, 2.8, JADE); q.rect(x + k - 2, 77 - up, 4, 6, (u, v) => ((u + v) % 3 === 0 ? MOSS : JADE)); q.poly([[x + k - 3, 83 - up], [x + k + 3, 83 - up], [x + k + (side ? 7 : 4), foot - up], [x + k - 4, foot - up]], SUIT) }
    breaker(p, X, e, step)
    for (const [way, n, i] of side ? [[163, 34, 0], [143, 34, 1], [122, 28, 2]] : [[166, 33, 0], [146, 35, 1], [124, 28, 2], [60, 24, 3]]) before(p, q => quill(q, X(i === 3 ? 4 : -4), 62 + d, (e > 0 ? way : 180 - way) + sway(step, i) * 5, n, 3.8, ribbon))
    const raised = (q: Pixels) => { const hx = X(side ? 20 : -21), ex = X(side ? 18 : -19); quill(q, ex, 35 + d, (e > 0 ? 112 : 68) + w * 8, 22, 3, ribbon); hand(q, hx, 18 + d - w, -90 + e * 8); tube(q, [[X(side ? 1 : -8), (side ? 54 : 52) + d, 3.6], [X(side ? 13 : -14), (side ? 52 : 50) + d, 3.2], [ex, 40 + d, 2.8], [hx, 22 + d - w, 2.4]], suit); for (const y of [25, 29]) q.rect(hx - 3, y + d, 6, 1, SEAM) }
    const held = (q: Pixels) => { const hx = X(side ? 24 : 25), hh = (side ? 58 : 55) + d + w; hand(q, hx, hh, e > 0 ? -18 : 198); tube(q, [[X(side ? 1 : 8), 51 + d, 3.5], [X(side ? 10 : 15), 61 + d, 3], [X(side ? 21 : 22), 59 + d + w, 2.3]], suit) }
    if (side) before(p, held); else if (back) { before(p, raised); before(p, held) }
    if (side) { before(p, q => leg(q, cx + 1 - s * 5, 1, s > 0 ? 2 : 0)); before(p, q => leg(q, cx - 1 + s * 5, 1, s < 0 ? 2 : 0)) } else for (const k of [-1, 1]) before(p, q => leg(q, cx + k * 5, k, s * k > 0 ? 3 : 0))
    const b = side ? 5 : 8
    before(p, q => q.poly([[cx - b, 47 + d], [cx + b, 47 + d], [cx + b - 2, 57 + d], [cx + b + 1, 67 + d], [cx, 70 + d], [cx - b - 1, 67 + d], [cx - b + 2, 57 + d]], (x, y) => (Math.abs(Math.abs(x + 0.5 - cx) * 1.2 - (y - 50 - d) * 0.5) < 0.7 ? SEAM : x > cx + b * 0.4 ? lit(SUIT, 0.76) : SUIT)))
    before(p, q => { q.rect(cx - b - 1, 61 + d, b * 2 + 2, 4, (u, v) => (v < 62 + d ? lit(JADE, 1.35) : Math.floor(u - cx + 40) % 4 === 0 ? MOSS : JADE)); if (!back) { const x = side ? cx + 4 : cx; q.ellipse(x, 64 + d, 3.4, 3.4, JADE); q.ellipse(x, 64 + d, 1.4, 1.4, MOSS) } })
    before(p, q => { q.poly(side ? [[cx - 7, 47 + d], [cx + 5, 46 + d], [cx + 8, 52 + d], [cx + 3, 56 + d], [cx - 7, 52 + d]] : [[cx - 11, 48 + d], [cx - 6, 45 + d], [cx + 6, 45 + d], [cx + 11, 48 + d], [cx + 10, 52 + d], [cx, 58 + d], [cx - 10, 52 + d]], (x, y) => ((x + y * 2 + 2) % 7 === 0 ? MOSS : x > cx + 5 ? lit(JADE, 0.78) : y < 48 + d ? lit(JADE, 1.35) : JADE)) })
    const fin = (k: number, each: number[][]) => { for (const [a, n, z] of each) quill(p, cx + (side ? -1 : k * 5), hy, (k > 0 ? a : 180 - a) + k * sway(step, a) * 4, n, z, [GARNET, FINS, FINS, hex('#f58aa0')]) }
    if (side) before(p, q => { for (const [a, n, z] of [[212, 15, 3], [186, 17, 3.2], [158, 17, 3], [130, 15, 2.6]]) quill(q, cx, hy, a + sway(step, a) * 4, n, z, [GARNET, FINS, FINS, hex('#f58aa0')]) })
    else for (const k of [-1, 1]) fin(k, [[62, 16, 2.6], [36, 15, 2.8], [8, 14, 3], [-22, 13, 2.8]])
    before(p, q => { q.ellipse(cx + (side ? 2 : 0), hy, side ? 6.6 : 7, 7.8, back ? GARNET : (x, _y) => (x > cx + 4 && !side ? lit(FACE, 0.78) : FACE)); if (side) q.poly([[cx + 7, hy - 1], [cx + 10.5, hy + 3], [cx + 7, hy + 4]], FACE); if (!back) q.poly(side ? [[cx - 4, hy - 7], [cx + 4, hy - 8], [cx + 8, hy - 4], [cx + 1, hy - 3], [cx - 2, hy + 3], [cx - 5, hy + 3]] : [[cx - 7, hy - 2], [cx - 5, hy - 7], [cx + 5, hy - 7], [cx + 7, hy - 2], [cx + 2, hy - 4], [cx, hy - 1], [cx - 2, hy - 4]], FINS); else for (const k of [-4, 0, 4]) q.line(cx + k, hy - 5, cx + k * 1.2, hy + 7, FINS, 2) })
    if (side) { p.rect(cx + 5, hy - 1, 3, 3, WHITE); p.rect(cx + 7, hy - 1, 1, 3, INK); p.rect(cx + 6, hy + 5, 3, 1, GARNET); p.rect(cx - 1, hy, 2, 3, JADE) }
    else if (!back) { for (const k of [-1, 1]) { const x = k < 0 ? cx - 5 : cx + 2; p.rect(x, hy, 3, 2, WHITE); p.rect(x + (k < 0 ? 1 : 1), hy, 1, 2, INK); p.rect(x, hy - 1, 3, 1, lit(FACE, 0.5)) } p.rect(cx - 2, hy + 5, 4, 1, GARNET); p.rect(cx - 1, hy - 7, 2, 4, JADE) }
    if (!back) before(p, raised); if (!side && !back) before(p, held)
  } },

  /** A toad of a fungus with a sour old face in the middle of a wide pale cap, gills and all: fronds that droop over it, green brackets behind its head, a beard of ribs, and two hands on the towers of a drowned city, on which it goes about as if on stilts. */
  theMycotyrant: { w: 124, h: 100, body: 42, glow: 0.12, paint(p, view, step) {
    const foot = 97, s = legs(step), d = sink(step), w = sway(step), back = view === 'back', e = back ? -1 : 1
    const beard = (q: Pixels, cx: number, y: number, rx: number, ry: number) => { for (let i = 0; i < 9; i++) { const t = (i - 4) / 4; quill(q, cx + t * rx * 0.5, y, 90 - t * 34 + sway(step, i) * 2, ry - Math.abs(t) * 4, 3.4, i % 2 ? [lit(FERN, 1.2), FERN, hex('#a9d080')] : [FERN, SHELL, FERN]) } }
    if (view === 'side') {
      const cx = 56, cy = 47 + d
      before(p, q => tower(q, 100, 69 - (s < 0 ? 4 : 0), foot - (s < 0 ? 4 : 0), 1))
      before(p, q => tube(q, [[62, 62 + d, 7], [82, 56 + d, 6], [98, 62 - (s < 0 ? 4 : 0), 4.4]], plain(lit(TOAD, 0.8)))); grip(p, 101, 67 - (s < 0 ? 4 : 0))
      before(p, q => frond(q, 40, 50 + d, 46, 15 + d, 1, 0.9, w)); before(p, q => frond(q, 32, 56 + d, 20, 24 + d, -1, 1.1, -w))
      before(p, q => { tube(q, [[38, 64 + d, 16], [50, 58 + d, 20]], (_u, l, _t, x, y) => ((x * 7 + y * 13) % 47 < 2 ? SPORE : tone(SHELL, l))); beard(q, 44, 66 + d, 34, 31) })
      for (const [x, y, r] of [[22, 66, 8], [28, 54, 9], [35, 42, 9], [44, 32, 9]]) shell(p, x, y + d, r)
      before(p, q => beard(q, 66, 58 + d, 22, 30)); before(p, q => gills(q, cx, cy, 12, 25, 15, GILL))
      before(p, q => { q.poly([[58, cy - 14], [68, cy - 15], [76, cy - 10], [84, cy - 2], [87, cy + 4], [84, cy + 9], [74, cy + 14], [60, cy + 14]], (x, y) => (y > cy + 7 ? lit(TOAD, 0.74) : y < cy - 9 ? lit(TOAD, 1.25) : (x * 3 + y * 5) % 17 < 2 ? lit(TOAD, 0.8) : TOAD)); q.poly([[64, cy - 15], [74, cy - 14], [80, cy - 6], [70, cy - 8]], lit(TOAD, 1.2)) })
      p.line(65, cy + 9, 70, cy + 9, INK, 1); p.line(70, cy + 8, 78, cy + 5, INK, 1); p.line(78, cy + 5, 86, cy + 5, INK, 1); p.rect(72, cy - 5, 6, 4, SPORE); p.rect(75, cy - 5, 2, 4, INK); p.line(69, cy - 8, 79, cy - 4, lit(TOAD, 0.4), 2); p.rect(83, cy - 1, 1, 2, INK); p.line(63, cy - 2, 67, cy + 6, lit(TOAD, 0.6)); p.rect(76, cy + 5, 1, 2, IVORY)
      before(p, q => tower(q, 82, 74 - (s > 0 ? 4 : 0), foot - (s > 0 ? 4 : 0), 3)); before(p, q => tube(q, [[46, 64 + d, 8], [60, 76, 6.4], [78, 67 - (s > 0 ? 4 : 0), 4.6]], plain(TOAD))); grip(p, 82, 72 - (s > 0 ? 4 : 0))
      return
    }
    const cx = 62, cy = 47 + d, X = (u: number) => cx + e * u
    frond(p, X(-20), 52 + d, X(-34), 17 + d + w, -e, 1.25, w); frond(p, X(22), 54 + d, X(35), 25 + d - w, e, 0.95, -w)
    const arm = (k: number) => { const up = s * k > 0 ? 4 : 0, x = cx + k * 46, y = (k * e < 0 ? 70 : 73) - up; tower(p, x, y, foot - up, k * e < 0 ? 3 : 1); before(p, q => tube(q, [[cx + k * 18, 62 + d, 8], [cx + k * 34, 60 + d, 7], [x, y - 5, 5]], plain(k > 0 ? lit(TOAD, 0.84) : TOAD))); grip(p, x, y - 2) }
    const brackets = () => { for (const [u, v, r] of [[-25, -14, 8], [25, -14, 8], [-15, -23, 9], [15, -23, 9], [0, -27, 9.5]]) shell(p, cx + u, cy + v, r) }
    if (back) {
      arm(-1); arm(1); before(p, q => beard(q, cx, 62 + d, 46, 33)); before(p, q => gills(q, cx, cy, 29, 25, 26, lit(GILL, 0.8)))
      before(p, q => q.ellipse(cx, cy + 6, 23, 24, (x, y) => ((x * 7 + y * 13) % 47 < 2 ? SPORE : tone(SHELL, ((x - cx) * 0.5 + (y - cy) * 0.85) / 22)))); brackets()
      for (const [u, v, r] of [[-12, -9, 9], [12, -9, 9], [0, -3, 10], [-13, 7, 8], [13, 7, 8], [0, 14, 9]]) shell(p, cx + u, cy + v, r)
      return
    }
    brackets(); before(p, q => { q.ellipse(cx, 76 + d, 22, 20, SHELL); beard(q, cx, 66 + d, 48, 30) }); arm(-1); arm(1)
    before(p, q => gills(q, cx, cy, 30, 25, 28, GILL)); before(p, q => beard(q, cx, cy + 13, 26, 24))
    before(p, q => {
      q.poly([[cx - 11, cy - 13], [cx - 4, cy - 11], [cx + 4, cy - 11], [cx + 11, cy - 13], [cx + 15, cy - 7], [cx + 17, cy + 3], [cx + 12, cy + 12], [cx, cy + 15], [cx - 12, cy + 12], [cx - 17, cy + 3], [cx - 15, cy - 7]], (x, y) => (y > cy + 8 ? lit(TOAD, 0.72) : x > cx + 10 ? lit(TOAD, 0.8) : y < cy - 8 ? lit(TOAD, 1.25) : (x * 3 + y * 5) % 17 < 2 ? lit(TOAD, 0.8) : TOAD))
      q.poly([[cx - 5, cy - 4], [cx + 5, cy - 4], [cx + 7, cy + 4], [cx - 7, cy + 4]], lit(TOAD, 1.15))
    })
    for (const k of [-1, 1]) { const x = k < 0 ? cx - 12 : cx + 7; p.rect(x, cy - 4, 5, 4, SPORE); p.rect(x + (k < 0 ? 3 : 1), cy - 4, 1, 4, INK); p.line(cx + k * 14, cy - 9, cx + k * 4, cy - 4, lit(TOAD, 0.4), 2); p.rect(cx + k * 3 - (k > 0 ? 1 : 0), cy + 1, 1, 2, INK); p.line(cx + k * 6, cy + 6, cx + k * 14, cy + 9, INK, 1); p.rect(cx + k * 8 - (k > 0 ? 1 : 0), cy + 7, 1, 3, IVORY); p.line(cx + k * 9, cy + 1, cx + k * 14, cy + 4, lit(TOAD, 0.62)) }
    p.rect(cx - 6, cy + 6, 13, 1, INK); p.line(cx - 5, cy + 10, cx + 5, cy + 10, lit(TOAD, 0.52))
  }, spark(p, view, step) {
    for (let i = 0; i < 12; i++) { const x = 6 + ((i * 37 + 11) % 112), y = 92 - ((i * 23 + step * 4 + (view === 'back' ? 9 : 0)) % 88); if (!p.solid(x, y)) { p.rect(x, y, i % 3 ? 1 : 2, i % 3 ? 1 : 2, SPORE) } }
  } },

  /** Half tyrant, half dragon, roaring over its heap of bones: an olive head with a black crest like a hat blown flat, red eyes, a rusty hide with bars, and black wings that it walks on, folded so that they stand up behind it like two spires. */
  bonehoardDracosaur: { w: 124, h: 102, body: 41, paint(p, view, step) {
    const foot = 99, ground = 93, s = legs(step), d = sink(step), w = sway(step), hide = barred(HIDE), dim = plain(lit(HIDE, 0.72)), roar = step === 2 ? 1 : 0
    const spire = (q: Pixels, pts: Pt[], f: RGB, rib: Pt[]) => { q.poly(pts, (x, y) => ((x * 2 + y) % 11 < 2 ? lit(f, 0.7) : f)); q.line(...rib[0], ...rib[1], lit(f, 1.35), 2); q.line(...rib[0], ...rib[2], lit(f, 0.55), 1) }
    const claw = (q: Pixels, x: number, y: number, k: number) => { for (const u of [-4, 0, 4]) { q.line(x + u * 0.6, y - 3, x + u + k * 2, y, lit(HIDE, 0.8), 3); q.rect(x + u + k * 3, y, 2, 3, INK) } }
    if (view === 'side') {
      heap(p, 62, 54, foot, step)
      const wing = (q: Pixels, x: number, k: number, far: boolean) => {
        const fx = x + 12 + k * 6, fy = ground - (k < 0 ? 4 : 0), f = far ? lit(SOOT, 0.72) : SOOT
        spire(q, [[fx + 1, fy - 5], [x + 11, 62 + d], [x + 1, 30 + d], [x - 22, 3 + d + w], [x - 20, 22 + d], [x - 10, 52 + d], [fx - 5, fy - 7]], f, [[fx - 2, fy - 8], [x - 21, 5 + d + w], [x - 10, 52 + d]])
        tube(q, [[x, 50 + d, 7], [x + 9, 60 + d, 5.4], [fx - 1, fy - 12, 3.6], [fx, fy - 4, 3]], far ? dim : hide); claw(q, fx, fy, 1)
      }
      before(p, q => wing(q, 74, [0.3, -1, 0.1, 1][step], true)); before(p, q => haunch(q, 40, 62, [0.2, 1, -0.1, -1][step], ground, 1.1, dim, lit(HIDE, 0.6)))
      before(p, q => tube(q, [[40, 58 + d, 10], [24, 58 + d, 6], [12, 50 + w, 3.6], [6, 38 + w * 2, 2], [11, 32 + w * 2, 1]], hide))
      before(p, q => tube(q, [[38, 58 + d, 12], [54, 50 + d, 15], [70, 44 + d, 12.5], [82, 38 + d, 10]], (u, l, t, x, y) => (u > 0.5 ? tone(hex('#d8a06a'), l) : hide(u, l, t, x, y))))
      before(p, q => haunch(q, 36, 63, [-0.1, -1, 0.2, 1][step], ground, 1.2, hide, HIDE)); before(p, q => wing(q, 54, [-0.1, 1, 0.3, -1][step], false))
      before(p, q => {
        const up = jaws(q, 88, 34 + d, 8 - roar * 4, 30 + roar * 6, 1.5, OLIVE, lit(OLIVE, 0.84), hex('#f03a24'))
        for (const [a, b] of [[10, -5], [13, -4], [-5, 0]]) q.line(...up(a, b), ...up(a + 0.5, b + 3), lit(OLIVE, 0.66), 2)
        q.poly([up(-3, -4.5), up(3, -5.5), up(9, -5), up(12, -7.5), up(12.5, -14), up(9.5, -14), up(7, -9.5), up(0, -10), up(-9, -14.5), up(-13, -14), up(-9, -7)], SOOT); q.line(...up(-11, -13), ...up(0, -9), lit(SOOT, 1.4)); q.line(...up(0, -9), ...up(7, -8.5), lit(SOOT, 1.4)); q.line(...up(7, -8.5), ...up(10.5, -13), lit(SOOT, 1.4))
      })
      return
    }
    const back = view === 'back', cx = 62
    heap(p, cx, 56, foot, step)
    const wing = (q: Pixels, k: number) => {
      const up = s * k > 0 ? 4 : 0, x = (u: number) => cx + k * u, fy = ground - up, f = k > 0 ? lit(SOOT, 0.84) : SOOT
      spire(q, [[x(42), fy - 4], [x(47), 62], [x(45), 36 + d], [x(33), 3 + d + w * k], [x(28), 22 + d], [x(21), 46 + d], [x(26), 64], [x(35), fy - 8]], f, [[x(40), fy - 8], [x(33), 5 + d + w * k], [x(22), 46 + d]])
      tube(q, [[x(13), 50 + d, 9], [x(28), 52 + d, 6.4], [x(39), 66 + d * 0.5, 4.4], [x(41), fy - 4, 3.4]], k > 0 ? plain(lit(HIDE, 0.86)) : plain(HIDE)); claw(q, x(41), fy, 0)
    }
    if (!back) before(p, q => tube(q, [[cx + 10, 62, 7], [cx + 24, 70, 4.4], [cx + 30 + w, 80, 2.4], [cx + 26 + w, 85, 1.2]], dim))
    for (const k of [-1, 1]) before(p, q => haunch(q, cx + k * 11, 64, 0, ground - (s * k < 0 ? 4 : 0), 1.15, k > 0 ? dim : plain(lit(HIDE, 0.85)), lit(HIDE, 0.7), 0, k))
    for (const k of [-1, 1]) before(p, q => wing(q, k))
    before(p, q => tube(q, [[cx, 66 + d, 13], [cx, 48 + d, 17]], (u, l, _t, x, y) => (back ? (Math.abs(x - cx) > 2 && y % 5 === 0 ? lit(HIDE, 0.66) : tone(HIDE, l)) : Math.abs(u) < 0.5 && y % 4 === 0 ? hex('#b88050') : Math.abs(u) < 0.5 ? hex('#d8a06a') : tone(HIDE, l))))
    const hy = 35 + d
    const crest = (q: Pixels) => { q.poly([[cx - 8, hy - 9], [cx - 15, hy - 15], [cx - 17, hy - 24], [cx - 9, hy - 19], [cx, hy - 21], [cx + 9, hy - 19], [cx + 17, hy - 24], [cx + 15, hy - 15], [cx + 8, hy - 9], [cx + 3, hy - 3], [cx - 3, hy - 3]], x => (x > cx + 6 ? lit(SOOT, 0.78) : SOOT)); q.line(cx - 16, hy - 22, cx - 9, hy - 18, lit(SOOT, 1.45)); q.line(cx - 9, hy - 18, cx + 8, hy - 18, lit(SOOT, 1.45)) }
    if (back) { before(p, q => q.ellipse(cx, hy + 2, 13, 12, (x, y) => (y % 6 === 0 && Math.abs(x - cx) > 3 ? lit(OLIVE, 0.66) : x > cx + 5 ? lit(OLIVE, 0.78) : OLIVE))); before(p, crest); before(p, q => tube(q, [[cx, 54 + d, 4], [cx + 1, 65 + d, 8], [cx + 3 + w, 76, 5.4], [cx - 5 + w * 2, 87, 3], [cx - 14 + w * 2, 86, 1.4]], hide)); return }
    before(p, q => gape(q, cx, hy + 2 + roar, 1.75, OLIVE, lit(OLIVE, 0.82), hex('#f03a24'))); for (const k of [-1, 1]) for (const v of [0, 4]) p.line(cx + k * 5, hy + v, cx + k * 9, hy + v - 2, lit(OLIVE, 0.66)); before(p, crest)
  } },

  /** A vampire who would rather draw maps than bite: round spectacles, black hair in a knot, a ruff and wide white sleeves under a gilded cuirass with a red sash, and in her hand the orange quill with which she has just drawn a door of golden light in the air. */
  amaliaBenavidesAguirre: { w: 100, h: 80, body: 49, glow: 0.05, paint(p, view, step) {
    const s = legs(step), d = sink(step), w = sway(step), side = view === 'side', back = view === 'back', e = back ? -1 : 1, cx = side ? 42 : back ? 46 : 54, X = (u: number) => cx + e * u, hy = 24 + d, foot = 77
    const sleeve: Ink = (u, l, t) => (Math.abs(((t * 4) % 1) - 0.5) < 0.12 && u > -0.3 ? lit(LINEN, 0.78) : tone(LINEN, l))
    const leg = (q: Pixels, x: number, up: number) => { tube(q, [[x, 58, 3.8], [x, 69 - up, 3]], plain(LEGGING)); q.rect(x - 3, 69 - up, 6, 7, (u, v) => (v < 71 - up ? lit(BOOT, 1.5) : u > x ? lit(BOOT, 0.8) : BOOT)); q.rect(x - 3, foot - 2 - up, side ? 9 : 7, 2, BOOT) }
    const plume = (q: Pixels, x: number, y: number) => {
      const k = side ? 1 : e, at = trail([[x - k, y - 5, 1], [x - k * 2, y - 10, 1], [x - k, y - 15, 1], [x + k * 3 + w, y - 19, 1], [x + k * 8 + w * 1.5, y - 19, 1]])
      q.line(x, y + 3, x - k, y - 5, IVORY, 1)
      for (let i = 2; i < at.length - 2; i += 3) { const [a, b] = at[i], way = Math.atan2(at[i + 2][1] - b, at[i + 2][0] - a) * 180 / Math.PI, n = 3.6 + Math.sin((i / at.length) * Math.PI) * 2.6; for (const u of [-1, 1]) quill(q, a, b, way + u * 62, n, 1.5, u * k < 0 ? [hex('#f0803c'), hex('#f0803c'), hex('#ffb060')] : [PLUME, PLUME, hex('#a83424')]) }
      for (const [a, b] of at) q.rect(Math.round(a), Math.round(b), 1, 1, hex('#ffd08a'))
    }
    const writing = (q: Pixels) => { const hx = X(side ? 20 : -20), hh = 34 + d + w; plume(q, hx, hh - 2); tube(q, [[X(side ? 0 : -9), 41 + d, 3.6], [X(side ? 9 : -18), 46 + d, 4.3], [X(side ? 17 : -20), 41 + d + w, 3]], sleeve); q.ellipse(hx, hh + 1, 2.8, 3, PALE); q.rect(hx - 2, hh + 3, 5, 2, lit(LINEN, 0.82)) }
    const vial = (q: Pixels) => { const hx = X(side ? 16 : 21), hh = 39 + d - w; tube(q, [[X(side ? 1 : 10), 42 + d, 3.6], [X(side ? 8 : 18), 50 + d, 4.3], [X(side ? 14 : 20), 45 + d - w, 3]], sleeve); q.ellipse(hx, hh + 1, 2.7, 2.8, PALE); q.rect(hx - 1, hh - 6, 3, 4, hex('#5a4a8c')); q.rect(hx, hh - 8, 1, 2, STEELY) }
    if (side) before(p, vial); if (back) { before(p, writing); before(p, vial) }
    if (side) { before(p, q => leg(q, cx + 1 - s * 5, s > 0 ? 2 : 0)); before(p, q => leg(q, cx - 1 + s * 5, s < 0 ? 2 : 0)) } else for (const k of [-1, 1]) before(p, q => leg(q, cx + k * 4, s * k > 0 ? 3 : 0))
    const b = side ? 6 : 9
    for (const [u, f] of side ? [[-5, lit(GILT, 0.7)], [5, GILT], [0, GILT]] as [number, RGB][] : [[-9, GILT], [9, lit(GILT, 0.7)], [-3, BOOT], [4, BOOT], [0, GILT]] as [number, RGB][]) before(p, q => q.poly([[cx + u * 0.7 - 4, 54 + d], [cx + u * 0.7 + 4, 54 + d], [cx + u * 1.05 + 4, 61 + d], [cx + u * 1.1, 66 + d + sway(step, u) * 0.8], [cx + u * 1.05 - 4, 61 + d]], (x, y) => (y > 60 + d && (x + y) % 4 === 0 ? lit(f, 1.35) : f)))
    before(p, q => q.poly([[cx - b, 38 + d], [cx + b, 38 + d], [cx + b, 46 + d], [cx + b - 2, 55 + d], [cx - b + 2, 55 + d], [cx - b, 46 + d]], x => { const t = (x + 0.5 - cx) / b * e; return t < -0.55 ? lit(GILT, 1.3) : t < 0.05 ? GILT : t < 0.55 ? STEELY : lit(STEELY, 0.68) }))
    const sash = (q: Pixels) => q.poly(side ? [[cx - 3, 37 + d], [cx + 2, 37 + d], [cx + 6, 54 + d], [cx + 1, 54 + d]] : [[X(-7), 37 + d], [X(-2), 37 + d], [X(8), 54 + d], [X(3), 54 + d]], (x, y) => ((x * e + y + 200) % 4 === 0 ? hex('#f0a040') : SASH))
    before(p, sash); before(p, q => { q.rect(cx - b + 1, 53 + d, b * 2 - 2, 3, BOOT); const x = side ? cx + 3 : cx; if (!back) { q.rect(x - 2, 52 + d, 5, 5, GOLD); q.rect(x, 54 + d, 1, 1, BOOT) } })
    const shoulder = () => before(p, q => { const x = X(11); q.ellipse(x, 41 + d, 5, 4, (u, v) => (v < 39 + d ? WHITE : v === 42 + d ? GILT : u > x + 1 ? lit(STEELY, 0.75) : STEELY)) })
    if (back) shoulder()
    before(p, q => { const r = side ? 7 : 9; q.rect(cx - r + (side ? 1 : 0), 33 + d, r * 2, 4, (x, y) => ((x + (y - 33 - d)) % 3 === 0 ? lit(LINEN, 0.7) : LINEN)) })
    before(p, q => { const x = X(side ? -8 : 7), y = hy - (side ? 3 : 8); orb(q, x, y, 4.8, 4.6, LOCKS); q.line(x - 3, y - 1, x + 1, y - 3, lit(LOCKS, 1.3)) })
    before(p, q => q.ellipse(cx, hy - 1, side ? 8 : 9, 8.6, LOCKS))
    if (back) { before(p, q => { for (const k of [-1, 1]) q.poly([[cx + k * 7, hy], [cx + k * 14, hy - 4], [cx + k * 8, hy + 4]], lit(PALE, 0.85)); q.ellipse(cx, hy, 8.6, 9, (x, y) => ((x - cx + Math.round((y - hy) * 0.3) + 60) % 5 === 0 ? lit(LOCKS, 1.25) : LOCKS)) }); return }
    if (side) {
      before(p, q => { q.ellipse(cx + 2, hy + 1, 6.6, 7.6, PALE); q.poly([[cx + 7, hy], [cx + 11, hy + 4], [cx + 7, hy + 5]], PALE); q.poly([[cx - 7, hy - 4], [cx - 2, hy - 9], [cx + 5, hy - 8], [cx + 8, hy - 4], [cx + 2, hy - 4], [cx - 1, hy + 1], [cx - 3, hy + 7], [cx - 7, hy + 4]], LOCKS) })
      before(p, q => q.poly([[cx - 2, hy + 3], [cx - 7, hy - 4], [cx + 1, hy]], PALE)); p.rect(cx + 4, hy - 1, 5, 5, WIRE); p.rect(cx + 5, hy, 3, 3, WHITE); p.rect(cx + 7, hy, 1, 3, INK); p.line(cx, hy, cx + 4, hy, WIRE); p.rect(cx + 5, hy + 6, 4, 1, hex('#8c2a38')); p.rect(cx + 7, hy + 7, 1, 1, WHITE)
      before(p, writing); return
    }
    for (const k of [-1, 1]) before(p, q => q.poly([[cx + k * 6, hy - 1], [cx + k * 14, hy - 5], [cx + k * 7, hy + 5]], k > 0 ? lit(PALE, 0.82) : PALE))
    before(p, q => { q.ellipse(cx, hy + 1, 7.4, 8, x => (x > cx + 4 ? lit(PALE, 0.82) : PALE)); q.poly([[cx - 8, hy + 2], [cx - 8, hy - 5], [cx - 3, hy - 9], [cx + 4, hy - 9], [cx + 8, hy - 5], [cx + 8, hy + 3], [cx + 6, hy - 3], [cx - 1, hy - 6], [cx - 6, hy - 3]], LOCKS) })
    for (const k of [-1, 1]) { const x = k < 0 ? cx - 6 : cx + 1; p.rect(x, hy - 2, 5, 5, WIRE); p.rect(x + 1, hy - 1, 3, 3, WHITE); p.rect(x + 1, hy - 1, 1, 3, INK); p.set(x, hy - 2, PALE); p.set(x + 4, hy - 2, PALE); p.set(x, hy + 2, PALE); p.set(x + 4, hy + 2, PALE) } p.set(cx, hy, WIRE)
    p.rect(cx - 3, hy + 5, 6, 1, hex('#8c2a38')); p.rect(cx - 2, hy + 6, 1, 1, WHITE); p.rect(cx + 1, hy + 6, 1, 1, WHITE); p.rect(cx - 1, hy + 6, 2, 1, hex('#8c2a38'))
    before(p, writing); before(p, vial); shoulder()
  }, spark(p, view, step) {
    const x0 = view === 'front' ? 17 : 83, y0 = 33, hot = hex('#fff6c8'), gold = hex('#ffce4a'), low = hex('#d8902c'), put = (x: number, y: number, f: RGB) => { if (!p.solid(x, y) && x >= 2 && x < 98 && y >= 2 && y < 78) p.set(x, y, f) }
    for (let i = 0; i < 24; i++) { const a = i * Math.PI / 12 + (step % 2) * 0.13, n = i % 2 ? 13 : 15; for (let r = 12; r < n; r++) put(x0 + Math.cos(a) * r, y0 + Math.sin(a) * r, gold) }
    for (let y = -12; y <= 12; y++) for (let x = -12; x <= 12; x++) { const r = Math.hypot(x, y); if (r < 12 && r > 9.8) put(x0 + x, y0 + y, r > 11 ? gold : hot); else if (r <= 9.8 && Math.abs(x) < 7 && y > -7 && y < 8) put(x0 + x, y0 + y, y < -4 ? (x % 2 ? gold : low) : Math.abs(x) > 4 ? gold : Math.abs(x) < 3 && y > -2 ? hot : low) }
    for (let j = 0; j < 4; j++) { const a = [-112, -62, 68, 116][j] * Math.PI / 180; for (let i = 0; i < 40; i++) { const r = 15 + i, bend = Math.sin(i * 0.22 + j * 2 + step * 1.571) * (1 + i * 0.08); put(x0 + Math.cos(a) * r - Math.sin(a) * bend, y0 + Math.sin(a) * r + Math.cos(a) * bend, (i + step * 3) % 12 < 3 ? hot : gold) } }
  } },

  /** A red brute with its head thrown back, trumpeting so that the stones leap off the ground before it: shaggy feathers on its head and neck, a plate of carved stone over its snout, and a row of them with fins all the way down its back. */
  trumpetingCarnosaur: { w: 132, h: 102, body: 42, paint(p, view, step) {
    const foot = 99, s = legs(step), d = sink(step), w = sway(step), roar = step % 2 ? 0 : 1, hide = (f: RGB): Ink => (_u, l, _t, x, y) => ((x + (y >> 1) * 3) % 7 === 0 && y % 2 === 0 ? lit(tone(f, l), 0.76) : tone(f, l)), skin = hide(RUST), far = hide(lit(RUST, 0.7)), shag = [RUST, PLUME, hex('#f07c3a')], dark = [hex('#6c2030'), RUST, PLUME]
    const stone = (x: number, y: number, r: number, i: number) => { const v = y - Math.abs(sway(step, i)) * 4; before(p, q => { q.poly([[x - r, v], [x - r * 0.4, v - r], [x + r * 0.8, v - r * 0.7], [x + r, v + r * 0.4], [x, v + r]], (_a, b) => (b < v - r * 0.3 ? lit(ROCK, 1.35) : ROCK)); q.line(x - r * 0.5, v + r * 0.6, x + r * 0.6, v + r * 0.5, hex('#ff8a3a')) }) }
    const plate = (x: number, y: number, way: number, z: number) => before(p, q => {
      const at = turned(x, y, way, z); q.poly([at(-2.4, 0), at(-4, -7), at(-1, -9.5), at(5, -9), at(3, -5), at(2.6, 0)], lit(SLATE, 0.8)); q.line(...at(-3.4, -7), ...at(4, -9), lit(SLATE, 1.3))
      q.poly([at(-5.5, -1.5), at(0, -2.6), at(5.5, -1.5), at(6, 7), at(0, 9.4), at(-6, 7)], SLATE); q.line(...at(-5, -1), ...at(5, -1), lit(SLATE, 1.35), 1); q.line(...at(-3, 5), ...at(0, 3), lit(SLATE, 0.62)); q.line(...at(0, 3), ...at(3, 5), lit(SLATE, 0.62))
    })
    const paw = (q: Pixels, at: Knot[], k: number, ink: Ink) => { const [x, y] = at[at.length - 1]; for (const u of [-3, 1, 5]) { q.line(x + k * u * 0.5, y, x + k * u, y + 4, INK, 2); q.line(x + k * u, y + 4, x + k * (u - 1), y + 6, lit(ROCK, 1.35)) } tube(q, at, ink) }
    if (view === 'side') {
      tube(p, [[46, 56 + d, 14], [30, 51 + d, 9.5], [16, 43 + w, 6], [4, 37 + w * 2, 2.4]], skin)
      before(p, q => haunch(q, 64, 62, [0.3, 1, -0.1, -1][step], foot, 1.4, far, lit(RUST, 0.6))); before(p, q => paw(q, [[84, 54 + d, 5], [90, 63 - s, 3.6], [98, 66 - s, 2.6]], 1, far))
      before(p, q => tube(q, [[44, 57 + d, 15], [62, 53 + d, 17], [78, 48 + d, 15]], (u, l, t, x, y) => (u > 0.55 ? tone(hex('#c8763e'), l) : skin(u, l, t, x, y))))
      before(p, q => haunch(q, 50, 62, [-0.1, -1, 0.3, 1][step], foot, 1.7, skin, RUST))
      before(p, q => { tube(q, [[78, 47 + d, 14], [87, 38 + d, 13], [93, 32 + d, 11]], plain(PLUME)); for (let k = 0; k < 5; k++) fan(6, 0, 1, (t, i) => quill(q, 74 + t * 22 + k * 1.5, 44 - t * 20 + k * 6 + d, 168 - k * 17 + w * 3, 12, 2.5, (i + k) % 2 ? shag : dark)) })
      for (const [x, y, a, z] of [[12, 40, 36, 0.62], [20, 42, 26, 0.78], [30, 44, 14, 0.95], [41, 43, 2, 1.1], [53, 38, -6, 1.25], [66, 35, -12, 1.3]]) plate(x, y + d + (x < 25 ? w : 0), a, z)
      before(p, q => { const up = jaws(q, 97, 30 + d, -33 - roar * 3, 50 + roar * 5, 1.55, PLUME, RUST, hex('#ffc43a')); q.poly([up(4, -8), up(13, -7.6), up(18, -4.6), up(18.6, -1), up(13, -2.6), up(6, -3.8)], SLATE); q.line(...up(5, -7.4), ...up(16, -5), lit(SLATE, 1.4)); q.line(...up(8, -4.4), ...up(11, -6.4), lit(SLATE, 0.6)); for (const a of [150, 175, 200]) quill(q, ...up(-4, -3), a + w * 4, 13, 2.4, shag) })
      fan(5, 80, 165, (a, i) => quill(p, 92, 43 + d, a + w * 4, 12, 2.4, i % 2 ? shag : dark))
      before(p, q => { q.poly([[66, 47 + d], [80, 48 + d], [83, 58 + d], [76, 66 + d], [65, 62 + d]], SLATE); q.line(67, 48 + d, 79, 49 + d, lit(SLATE, 1.4)); q.line(70, 59 + d, 74, 55 + d, lit(SLATE, 0.6), 2); q.line(74, 55 + d, 78, 59 + d, lit(SLATE, 0.6), 2) })
      before(p, q => { fan(4, 120, 200, a => quill(q, 72, 66 + s, a, 9, 2.2, dark)); paw(q, [[74, 59 + d, 5.4], [73, 68 + s, 4], [81, 73 + s, 3]], 1, skin) })
      stone(106, 84, 5, 0); stone(118, 76, 4, 1); stone(112, 66, 3, 2); stone(125, 88, 4, 3); stone(95, 92, 3, 4); return
    }
    const back = view === 'back', e = back ? -1 : 1, cx = 66, X = (u: number) => cx + e * u, hy = 37 + d
    if (!back) { tube(p, [[X(4), 62, 11], [X(24), 60, 7.5], [X(38), 50, 5], [X(46), 36 + w * 2, 2.2]], skin); for (const [u, v, a, z] of [[43, 42, 66, 0.6], [36, 48, 48, 0.75], [27, 54, 28, 0.9]]) plate(X(u), v + w, e * a, z) }
    for (const k of [-1, 1]) before(p, q => haunch(q, cx + k * 13, 66, 0, foot - (s * k > 0 ? 5 : 0), 1.7, k > 0 ? far : skin, k > 0 ? lit(RUST, 0.7) : RUST, 0, k))
    before(p, q => tube(q, [[cx, 69 + d, 16], [cx, 54 + d, 18.5]], (u, l, t, x, y) => (!back && Math.abs(u) < 0.55 ? (y % 4 === 0 ? hex('#a85e34') : hex('#c8763e')) : skin(u, l, t, x, y))))
    for (const k of [-1, 1]) { before(p, q => { fan(4, k > 0 ? 0 : 180, k > 0 ? 70 : 110, a => quill(q, cx + k * 22, 62 + k * s, a, 9, 2.2, dark)); paw(q, [[cx + k * 15, 54 + d, 5.4], [cx + k * 24, 62 + k * s, 4.2], [cx + k * 20, 71 + k * s, 3]], k, k > 0 ? far : skin) }); before(p, q => { q.ellipse(cx + k * 17, 51 + d, 7.4, 7, x => (x > cx + k * 17 + 2 ? lit(SLATE, 0.78) : SLATE)); q.line(cx + k * 17 - 4, 47 + d, cx + k * 17 + 2, 46 + d, lit(SLATE, 1.4)) }) }
    before(p, q => { for (const r of [0, 1]) fan(13, back ? 130 : 150, back ? 410 : 390, (a, i) => quill(q, cx, hy + 4, a + w * 2, (r ? 19 : 25) - (i % 2) * 3, 3.8, (i + r) % 2 ? shag : dark)); fan(7, 45, 135, (a, i) => quill(q, cx, hy + 9, a + w * 2, 21 - (i % 2) * 3, 3.8, i % 2 ? shag : dark)) })
    if (back) { before(p, q => q.ellipse(cx, hy - 5, 11, 9, x => (x > cx + 4 ? RUST : PLUME))); before(p, q => tube(q, [[cx, 66 + d, 12], [cx + 4 + w, 80, 7.5], [cx - 5 + w * 2, 91, 4.4], [cx - 18 + w * 2, 93, 2]], skin)); for (const [u, v, z] of [[0, 46, 1.3], [0, 57, 1.35], [1, 68, 1.25], [4 + w, 78, 1], [0 + w * 2, 87, 0.75]]) plate(cx + u, v + d, 0, z) }
    else { before(p, q => gape(q, cx, hy - 2, 1.85, PLUME, RUST, hex('#ffc43a'))); before(p, q => { q.poly([[cx - 8, hy - 18], [cx, hy - 20], [cx + 8, hy - 18], [cx + 6, hy - 6], [cx + 7, hy + 1], [cx, hy + 4], [cx - 7, hy + 1], [cx - 6, hy - 6]], x => (x > cx + 3 ? lit(SLATE, 0.78) : SLATE)); q.line(cx - 6, hy - 17, cx + 2, hy - 18, lit(SLATE, 1.4)); q.line(cx - 3, hy - 8, cx, hy - 11, lit(SLATE, 0.6), 2); q.line(cx, hy - 11, cx + 3, hy - 8, lit(SLATE, 0.6), 2) }) }
    stone(X(-46), 84, 5, 0); stone(X(-54), 72, 4, 1); stone(X(48), 86, 4, 2); stone(X(54), 74, 3, 3); stone(X(-38), 93, 3, 4)
  } },
} satisfies Record<string, Beast>
