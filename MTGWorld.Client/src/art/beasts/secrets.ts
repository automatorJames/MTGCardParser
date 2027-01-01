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
/** Something in front of what is painted already, with a dark edge where the two meet to tell them apart. */
const before = (p: Pixels, draw: (q: Pixels) => void) => {
  const q = new Pixels(p.w, p.h), own = new Pixels(p.w, p.h)
  draw(q); own.data.set(q.data); q.outline()
  for (let y = 0; y < q.h; y++) for (let x = 0; x < q.w; x++) if (own.solid(x, y) || (q.solid(x, y) && p.solid(x, y))) { const k = (y * q.w + x) * 4; p.set(x, y, [q.data[k], q.data[k + 1], q.data[k + 2]]) }
}
/** A smooth way through the points, in small steps. */
const curve = (at: Pt[], fine = 12): Pt[] => {
  const out: Pt[] = []
  for (let i = 0; i + 1 < at.length; i++) {
    const a = at[Math.max(0, i - 1)], b = at[i], c = at[i + 1], d = at[Math.min(at.length - 1, i + 2)]
    for (let k = 0; k < fine; k++) { const t = k / fine, f = (j: 0 | 1) => 0.5 * (2 * b[j] + (c[j] - a[j]) * t + (2 * a[j] - 5 * b[j] + 4 * c[j] - d[j]) * t * t + (3 * b[j] - a[j] - 3 * c[j] + d[j]) * t ** 3); out.push([f(0), f(1)]) }
  }
  out.push(at[at.length - 1]); return out
}
/** Which way is to the right of someone walking along a way, at one of its points. */
const beside = (t: Pt[], i: number): Pt => { const a = t[Math.max(0, i - 2)], b = t[Math.min(t.length - 1, i + 2)], r = Math.hypot(b[0] - a[0], b[1] - a[1]) || 1; return [-(b[1] - a[1]) / r, (b[0] - a[0]) / r] }
/** A spine, a horn or a claw: thick where it grows, a point at its end. */
const thorn = (q: Pixels, a: Pt, b: Pt, wide: number, f: Fill) => bar(q, a, b, wide, f, 0.6)
/** A neck, a trunk or a tail along a way: the color by how far along it is, and how far across, -1 on the left of the way to 1 on its right. */
const tube = (q: Pixels, at: Pt[], wide: (t: number) => number, f: (t: number, k: number, i: number) => RGB) => {
  const t = curve(at), n = t.length
  t.forEach(([x, y], i) => { const r = wide(i / (n - 1)), [u, v] = beside(t, i); q.ellipse(x, y, r, r, (a, b) => f(i / (n - 1), ((a + 0.5 - x) * u + (b + 0.5 - y) * v) / r, i)) })
}
/** Spines along one side of such a way. */
const ridge = (q: Pixels, at: Pt[], wide: (t: number) => number, side: number, every: number, tall: (t: number) => number, f: Fill) => {
  const t = curve(at), n = t.length
  for (let i = 2; i < n - 1; i += every) { const k = i / (n - 1), [u, v] = beside(t, i), r = wide(k), h = r + tall(k), b = t[Math.max(0, i - 3)]; thorn(q, [t[i][0] + u * side * r * 0.6, t[i][1] + v * side * r * 0.6], [b[0] + u * side * h, b[1] + v * side * h], 4, f) }
}
/** Places on a head: so far forward and so far down from its middle, the head turned up by so many degrees. */
const turned = (x: number, y: number, e: number, up: number) => { const c = Math.cos(up * 0.01745), s = Math.sin(up * 0.01745); return (u: number, v: number): Pt => [x + e * (u * c + v * s), y - u * s + v * c] }
/** Points given from the middle of the body, turned about for the back. */
const from = (cx: number, e: number, d: number) => (...pts: Pt[]): Pt[] => pts.map(([u, v]) => [cx + e * u, v + d])
/** Light that lies behind whatever is painted already. */
const behind = (p: Pixels, x: number, y: number, c: RGB) => { if (!p.solid(Math.floor(x), Math.floor(y))) p.set(x, y, c) }
/** Three or four claws spread about one way. */
const claws = (q: Pixels, [x, y]: Pt, way: number, r: number, f: Fill, fan = [-36, 0, 36]) => { for (const a of fan) { const g = (way + a) * 0.01745; thorn(q, [x, y], [x + Math.cos(g) * r, y - Math.sin(g) * r], 2.6, f) } }
/** A wing of skin: from the shoulder to the wrist, and ribs from there to its points, the skin hanging slack between them. The color is by how far out from the wrist a place is. */
interface Sail { root: Pt; wrist: Pt; ends: Pt[]; low: Pt }
const sail = (q: Pixels, { root, wrist, ends, low }: Sail, skin: (k: number, x: number, y: number) => RGB, bone: RGB, slack = 0.16) => {
  const rim: Pt[] = [root, wrist], far = Math.max(...ends.map(a => Math.hypot(a[0] - wrist[0], a[1] - wrist[1])))
  ends.forEach((a, i) => { const n = ends[i + 1] ?? low; rim.push(a, [(a[0] + n[0]) * (1 - slack) / 2 + wrist[0] * slack, (a[1] + n[1]) * (1 - slack) / 2 + wrist[1] * slack]) }); rim.push(low)
  q.poly(rim, (x, y) => skin(Math.hypot(x - wrist[0], y - wrist[1]) / far, x, y))
  for (const a of ends) bar(q, wrist, a, 2.6, bone, 1)
  bar(q, root, wrist, 5.6, bone, 3.4); q.line(root[0], root[1] - 2, wrist[0], wrist[1] - 1, lit(bone, 1.25))
}

// Lorehold's colors: scales of old blood and ember, skin nearly black, and parchment.
const SOOT = hex('#3a1a20'), SCALE = hex('#a82c28'), RUST = hex('#d8482e'), ASH = hex('#6e4a4c'), SCROLL = hex('#e8cfae'), SCRIPT = hex('#a8775c'), CLAWS = hex('#2c222c'), ROCK = hex('#a39ba0')
/** A strip of written parchment along a way, its script in short strokes. */
const scroll = (q: Pixels, at: Pt[], wide = 4) => { const t = curve(at), n = t.length; for (let i = 0; i + 1 < n; i++) bar(q, t[i], [t[i + 1][0] + (t[i + 1][0] - t[i][0]) * 0.4, t[i + 1][1] + (t[i + 1][1] - t[i][1]) * 0.4], wide, SCROLL); for (let i = 2; i + 2 < n; i++) if (i % 7 < 4) q.set(t[i][0], t[i][1], SCRIPT) }
const embers = (k: number, x: number, y: number): RGB => { const v = k + 0.05 * Math.sin(x * 1.1 + y * 0.7); return v < 0.5 ? hex('#2e161e') : v < 0.72 ? hex('#541a24') : v < 0.84 ? SCALE : v < 0.92 ? hex('#ff8a2c') : hex('#ffd84a') }
/** Lorehold's wings: the near or left one, and the other. */
const loreWings = (view: string, up: number): Sail[] => view === 'side'
  ? [{ root: [72, 50], wrist: [56, 16 - up * 0.5], ends: [[22, 9 - up], [12, 26 - up], [18, 40 - up * 0.5], [38, 50]], low: [58, 54] }, { root: [80, 50], wrist: [96, 20 - up * 0.5], ends: [[127, 14 - up], [124, 32 - up], [110, 42 - up * 0.5]], low: [88, 50] }]
  : [-1, 1].map(k => ({ root: [66 + k * 8, 42], wrist: [66 + k * 27, 14 - up * 0.5], ends: [[66 + k * 60, 10 - up], [66 + k * 62, 32 - up], [66 + k * 48, 46 - up * 0.6], [66 + k * 30, 52]], low: [66 + k * 10, 54] }) as Sail)
const loreHead = (p: Pixels, x: number, y: number, e: number, up: number, gape: number) => {
  const P = turned(x, y, e, up)
  before(p, q => { for (const [u, v, a, b] of [[-5, -5, -17, -11], [-1, -6, -10, -15], [-7, -1, -19, -3], [-6, 4, -16, 6]]) thorn(q, P(u, v), P(a, b), 5, v < -3 ? SCALE : SOOT) })
  before(p, q => { q.poly([P(-6, 3), P(5, 5), P(17, 4 + gape), P(15, 7 + gape), P(4, 10), P(-5, 9)], ASH); for (const u of [8, 12]) thorn(q, P(u, 6 + gape * 0.7), P(u, 2 + gape * 0.7), 2, SCROLL) })
  before(p, q => {
    thorn(q, P(16, -2), P(19, -9), 4, SCROLL)
    q.poly([P(-9, -5), P(-1, -8), P(6, -6), P(11, -3), P(18, -4), P(21, -1), P(20, 3), P(7, 4), P(-1, 7), P(-9, 6)], SCALE); q.poly([P(-9, -5), P(-1, -8), P(6, -6), P(11, -3), P(18, -4), P(19, -2), P(10, -1), P(2, -3), P(-8, -1)], RUST); q.poly([P(14, -3), P(21, -1), P(20, 3), P(14, 3)], SOOT)
    const [a, b] = P(4, -1); q.rect(Math.round(a) - 2, Math.round(b) - 2, 4, 1, SOOT); q.rect(Math.round(a) - 2, Math.round(b) - 1, 4, 2, hex('#ffd84a')); q.rect(Math.round(a) + (e > 0 ? 0 : -1), Math.round(b) - 1, 1, 2, INK)
  })
}

// Prismari's colors: blue night above, rose and ember below.
const NIGHT = hex('#2c2a66'), DUSK = hex('#4b489c'), HAZE = hex('#7f86d8'), MAUVE = hex('#a04a92'), ROSE = hex('#dc5a86'), CORAL = hex('#f58a72'), CRIMSON = hex('#b02848'), WAVE = hex('#48c8f4'), FOAM = hex('#c8f6ff')
const evening = (k: number): RGB => (k < 0.3 ? CORAL : k < 0.5 ? ROSE : k < 0.68 ? MAUVE : DUSK)

// Quandrix's colors: leaf greens, blue at the tips, and a mask of bronze.
const LEAF = hex('#4caf62'), PALE = hex('#9fdc92'), FERN = hex('#2a7a54'), DEEP = hex('#1a4a44'), TIP = hex('#4478c0'), BRONZE = hex('#c8752e'), CYAN = hex('#5ce4f4')
/** One fan of a wing: blades like oars spread from the wrist, blue and flecked at the ends. */
const fan = (q: Pixels, root: Pt, wrist: Pt, blades: [number, number][], f: number) => {
  for (const [way, long] of blades) {
    const g = way * 0.01745, c = Math.cos(g), s = -Math.sin(g), at = (l: number, o: number): Pt => [wrist[0] + c * l - s * o, wrist[1] + s * l + c * o]
    before(q, r => { r.poly([at(0, -1.2), at(long * 0.86, -4.8), at(long, -2.2), at(long + 1.5, 0), at(long, 2.2), at(long * 0.86, 4.8), at(0, 1.2)], (x, y) => { const l = ((x - wrist[0]) * c + (y - wrist[1]) * s) / long, o = (x - wrist[0]) * -s + (y - wrist[1]) * c; return lit(l > 0.84 + 0.05 * Math.sin(o * 2.3) ? TIP : l > 0.72 && (x * 3 + y * 5) % 7 === 0 ? BRONZE : Math.abs(o) < 0.7 ? FERN : o < 0 ? PALE : LEAF, f) }) })
  }
  before(q, r => { limb(r, [root, wrist], 5, lit(FERN, f), 3.5); thorn(r, wrist, [wrist[0] + Math.sign(wrist[0] - root[0]) * 1, wrist[1] - 6], 2.6, lit(PALE, f)) })
}
/** A ram's horn rolled up, an eye of light in its middle. */
const curl = (q: Pixels, x: number, y: number, r: number, e: number) => {
  q.ellipse(x, y, r, r, ball(BRONZE, x, y, r, r)); for (let i = 0; i < 46; i++) { const t = i / 46, a = t * 9.6 + 0.6, k = r * (1 - t * 0.72) - 0.6; q.set(x + e * Math.cos(a) * k, y + Math.sin(a) * k, hex('#5a2c1c')) }
  q.rect(Math.floor(x) - 1, Math.floor(y) - 1, 2, 2, CYAN)
}
/** The head held up, a pale blunt snout to the sky, both horns of the mask over its face, the far one peeping out past the cheek. */
const masked = (p: Pixels, x: number, y: number, e: number, up: number, rear: boolean) => {
  const P = turned(x, y, e, up), horn = (u: number, v: number, r: number, k: number) => before(p, q => { const [a, b] = P(u, v); curl(q, a, b, r, k) })
  horn(1, 6.5, 6, -e)
  before(p, q => { q.poly([P(-11, -3), P(-7, -9), P(2, -9), P(13, -5), P(19, 0), P(18, 4), P(9, 7), P(-2, 8), P(-10, 5)], LEAF); q.poly([P(4, -8), P(13, -5), P(19, 0), P(18, 4), P(12, 1), P(6, -2)], PALE); for (const u of [7, 11, 15]) q.line(...P(u, -7 + (u - 7) * 0.6), ...P(u - 1, 1), FERN); q.line(...P(18, 3), ...P(9, 4), DEEP); if (rear) for (const u of [-8, -4, 0, 4]) q.line(...P(u, -7), ...P(u - 2, 5), FERN) })
  if (!rear) { horn(-1, -0.5, 7.5, e); before(p, q => thorn(q, P(5, -5), P(11, -1), 3.4, BRONZE)) }
}

// Silverquill's colors: marble, sepia skin, ink.
const MARBLE = hex('#eef0f4'), CHALK = hex('#b9bccb'), SLATE = hex('#7c7f96'), SEPIA = hex('#8a6a4c'), UMBER = hex('#54402f'), INKY = hex('#1c1a26')
const marble = (k: number): RGB => (k < -0.62 ? CHALK : k < 0.38 ? MARBLE : k < 0.74 ? CHALK : SLATE)
const inkWings = (view: string, up: number): Sail[] => view === 'side'
  ? [{ root: [58, 46], wrist: [40, 20 - up * 0.6], ends: [[6, 18 - up], [4, 42 - up], [16, 60 - up * 0.5], [36, 64]], low: [54, 60] }, { root: [64, 46], wrist: [52, 14 - up * 0.6], ends: [[24, 7 - up], [20, 24 - up], [34, 40]], low: [60, 54] }]
  : [-1, 1].map(k => ({ root: [68 + k * 7, 45], wrist: [68 + k * 28, 25 - up * 0.6], ends: [[68 + k * 64, 33 - up], [68 + k * 62, 53 - up], [68 + k * 46, 64 - up * 0.5], [68 + k * 26, 66]], low: [68 + k * 8, 62] }) as Sail)
const sepia = (k: number, x: number, y: number): RGB => { const v = k + 0.07 * Math.sin(x * 0.9 + y * 0.5); return v < 0.36 ? SEPIA : v < 0.68 ? UMBER : INKY }
const quillHead = (p: Pixels, x: number, y: number, e: number, up: number, gape: number) => {
  const P = turned(x, y, e, up)
  before(p, q => { for (const [u, v, a, b] of [[-1, -6, -9, -13], [-3, -4, -15, -10], [-5, -1, -18, -5], [-5, 2, -18, 1], [-5, 4, -16, 7], [-3, 6, -12, 11]]) { thorn(q, P(u, v), P(a, b), 5, MARBLE); q.line(...P(u, v), ...P(a * 0.8, b * 0.8), CHALK) } })
  before(p, q => q.poly([P(-3, 4), P(6, 4), P(13, 4 + gape), P(11, 7 + gape), P(3, 8), P(-3, 7)], CHALK))
  before(p, q => {
    q.poly([P(-7, -3), P(-2, -7), P(5, -6), P(12, -3), P(17, 0), P(17, 5), P(14, 3), P(6, 4), P(0, 7), P(-6, 5)], MARBLE); q.poly([P(-6, 2), P(2, 2), P(14, 2), P(14, 3), P(6, 4), P(0, 7), P(-6, 5)], CHALK)
    const [a, b] = P(4, -2); q.rect(Math.round(a) - 2, Math.round(b) - 2, 5, 1, SLATE); q.rect(Math.round(a) - 1, Math.round(b) - 1, 3, 2, INKY); q.set(Math.round(a) + (e > 0 ? 1 : -1), Math.round(b) - 1, WHITE); q.set(...P(14, 0), SLATE)
  })
}
/** Little signs of light, each in its own shape. */
const SIGNS = [[2, 5, 2, 6, 1], [6, 5, 6, 1, 6], [2, 7, 0, 7, 5], [5, 5, 7, 2, 2], [3, 6, 2, 3, 6]]

// Witherbloom's colors: a pelt of blue black, green light in the chest, bone and root.
const PELT = hex('#3a3654'), GLOOM = hex('#232238'), PLUME = hex('#34487e'), SHEEN = hex('#5c78b4'), MOSS = hex('#2f8a5c'), GLOW = hex('#6af09a'), JAW = hex('#b8ae9c'), ROOT = hex('#7c5440'), TEAL = hex('#4ef0e0')
const pelt = (k: number): RGB => (k < -0.72 ? SHEEN : k < -0.45 ? hex('#4a4a78') : k < 0.1 ? PELT : k < 0.6 ? lit(PELT, 0.84) : GLOOM)
/** A folded wing: rows of long feathers from a shoulder, each lying over the next. */
const plumes = (q: Pixels, tips: [Pt, Pt][]) => tips.forEach(([a, b], i) => before(q, r => { bar(r, a, b, 6, i % 2 ? PLUME : lit(PLUME, 0.8), 2); r.line(a[0], a[1], (a[0] + b[0]) / 2, (a[1] + b[1]) / 2, SHEEN) }))
/** The white hart with blossom on its horns, small, looking one way. */
const hart = (p: Pixels, x: number, y: number, e: number, nod: number) => before(p, q => {
  const r = (u: number, v: number, w: number, h: number, f: RGB) => q.rect(e > 0 ? x + u : x - u - w, y + v, w, h, f), snow = hex('#dfe3ee'), dim = hex('#a9afc4'), pink = hex('#ff86b0')
  r(-5, -7, 9, 4, snow); r(-5, -4, 9, 1, dim); r(-5, -3, 1, 3, dim); r(-3, -3, 1, 3, snow); r(1, -3, 1, 3, dim); r(3, -3, 1, 3, snow); r(-6, -7, 1, 2, WHITE)
  r(2, -11 + nod, 3, 5, snow); r(3, -13 + nod, 5, 3, snow); r(6, -12 + nod, 1, 1, INK)
  r(3, -16 + nod, 1, 3, ROOT); r(6, -16 + nod, 1, 3, ROOT); r(1, -18 + nod, 3, 2, pink); r(5, -19 + nod, 3, 3, pink); r(2, -19 + nod, 1, 1, WHITE); r(8, -17 + nod, 1, 1, pink)
})
/** A book adrift, open or shut. */
const book = (p: Pixels, x: number, y: number, open: boolean) => { if (open) { p.poly([[x - 8, y - 2], [x, y + 2], [x + 8, y - 2], [x + 8, y + 3], [x, y + 7], [x - 8, y + 3]], hex('#204a58')); for (const k of [-1, 1]) { p.poly([[x, y - 1], [x + k * 7, y - 5], [x + k * 7, y + 1], [x, y + 5]], k < 0 ? FOAM : hex('#a8e4ea')); for (const v of [0, 2]) p.line(x + k * 2 - (k < 0 ? 1 : 0), y - 1 + v, x + k * 5, y - 3 + v, hex('#4a9aa8')) } p.line(x, y - 1, x, y + 5, hex('#3a8a94')) } else { p.rect(x - 4, y - 4, 8, 8, hex('#204a58')); p.rect(x - 3, y - 4, 1, 8, hex('#3a8a94')); p.rect(x - 1, y - 2, 3, 3, TEAL); p.rect(x - 4, y + 3, 8, 1, FOAM) } }

/** Secrets of Strixhaven: the five founders, grown old and great. */
export const SECRETS = {
  /** A dragon of dark red scales stooping through the sky, its long neck stretched low before it, strips of old writing wound about its neck and streaming from its wings, whose edges burn away in gold; the stones of some ruin drift along beneath. */
  loreholdTheHistorian: { w: 132, h: 98, body: 46, flies: true, glow: 0.1, paint(p, view, step) {
    const s = legs(step), d = sink(step), up = [0, 6, 1, -7][step % 4], back = view === 'back', bob = [0, 1, 2, 1][step % 4], wings = loreWings(view, up), gape = d * 2
    const scales = (_: number, k: number, i: number): RGB => (k > 0.35 ? (i % 6 < 2 ? SOOT : ASH) : k < -0.45 ? RUST : i % 5 === 0 ? SOOT : SCALE)
    const stone = (x: number, y: number, r: number, t: number) => before(p, q => { q.poly([[x - r + t * 3, y - r], [x + r * 0.5 + t * 3, y - r * 1.2], [x + r * 0.5 - t * 3, y + r * 1.1], [x - r - t * 3, y + r * 0.8]], ROCK); q.poly([[x + r * 0.4 + t * 3, y - r * 1.2], [x + r + t * 3, y - r * 0.6], [x + r - t * 3, y + r * 0.7], [x + r * 0.4 - t * 3, y + r * 1.1]], lit(ROCK, 0.66)); q.line(x - r + t * 3, y - r, x + r * 0.4 + t * 3, y - r * 1.2, lit(ROCK, 1.5)) })
    const wing = (w: Sail, e: number, f: number) => before(p, q => { sail(q, w, (k, x, y) => lit(embers(k, x, y), f), lit(SCALE, f * 0.8)); thorn(q, w.wrist, [w.wrist[0] + e * 3, w.wrist[1] - 7], 3.4, CLAWS); thorn(q, w.ends[0], [w.ends[0][0] + e * 2, w.ends[0][1] + 5], 3, CLAWS) })
    const streamer = (w: Sail, e: number, o: number) => before(p, q => scroll(q, [[w.wrist[0], w.wrist[1] + 2], [w.wrist[0] + e * 11, w.wrist[1] + 11 + s], [w.wrist[0] + e * 18, w.wrist[1] + 10 - s * 2 + o], [w.wrist[0] + e * 27, w.wrist[1] + 20 + s * 2 + o]], 3.4))
    if (view === 'side') {
      stone(38, 87 + bob * 0.5, 5, 1); stone(50, 91 - bob * 0.5, 4, -0.5); stone(27, 77 - bob, 4, 0.6); stone(63, 89 + bob, 3, 0.9)
      wing(wings[1], 1, 0.86)
      const tail: Pt[] = [[48, 58 + d], [32, 56], [17, 62 + s], [11, 74 + s], [20, 83], [33, 80 - s * 2], [42, 73 - s * 3]], thin = (t: number) => 6.5 * (1 - t * 0.74)
      before(p, q => { ridge(q, tail, thin, 1, 7, () => 4, RUST); tube(q, tail, thin, (t, k, i) => (t > 0.55 ? (k > 0.2 ? RUST : SCALE) : scales(t, -k, i))) })
      for (const [x, k, f] of [[52, -s, 0.74], [76, s, 0.74]]) before(p, q => { const foot: Pt = x < 60 ? [x - 14 + k * 3, 80 - k] : [x + 4 + k * 4, 79 - k]; claws(q, foot, x < 60 ? 215 : 300, 7, SCROLL); limb(q, [[x, 62 + d], [x - 3 + k * 2, 72 + d], foot], 9, lit(SCALE, f), 4.5) })
      const trunk: Pt[] = [[44, 58 + d], [60, 57 + d], [74, 54 + d], [88, 54 + d], [98, 61 + d]], thick = (t: number) => (t < 0.55 ? 7 + 4.5 * Math.sin(t * 3.4) : 11 - (t - 0.55) * 12)
      before(p, q => { ridge(q, trunk, thick, -1, 6, () => 4, SOOT); tube(q, trunk, thick, scales) })
      loreHead(p, 102, 62 + d, 1, -22, gape)
      before(p, q => { scroll(q, [[84, 46 + d], [88, 53 + d], [86, 63 + d]], 4); scroll(q, [[92, 50 + d], [95, 57 + d], [92, 65 + d]], 4) })
      before(p, q => scroll(q, [[85, 63 + d], [76, 70 + d + s], [66, 68 - s], [56, 75 + s * 2]], 3.6))
      for (const [x, k] of [[48, s], [71, -s]]) before(p, q => { const foot: Pt = x < 60 ? [x - 14 + k * 3, 82 - k] : [x + 4 + k * 4, 82 - k]; claws(q, foot, x < 60 ? 215 : 300, 7, SCROLL); limb(q, [[x, 61 + d], [x - 4 + k * 2, 72 + d], foot], 11, SCALE, 5); q.line(x - 2, 58 + d, x - 5, 69 + d, RUST, 2) })
      wing(wings[0], -1, 1); streamer(wings[0], -1, 4)
      return
    }
    const cx = 66, at = from(cx, back ? -1 : 1, d)
    stone(cx - 29, 86 + bob * 0.5, 5, 1); stone(cx - 3, 91 - bob * 0.5, 4, -0.5); stone(cx - 39, 75 - bob, 4, 0.6); stone(cx + 30, 88 + bob * 0.5, 4, 0.9)
    const tail = (w: number) => { const a = at([2, 64], [15, 73], [29, 74 + s], [39, 66 + s], [39, 56 + s * 2]), thin = (t: number) => w * (1 - t * 0.74); before(p, q => { ridge(q, a, thin, back ? -1 : 1, 7, () => 4, RUST); tube(q, a, thin, (t, k, i) => (t > 0.6 ? RUST : scales(t, back ? k : -k, i))) }) }
    const streamers = () => { streamer(wings[0], -1, 4); streamer(wings[1], 1, 0) }
    if (!back) { wing(wings[0], -1, 1); wing(wings[1], 1, 0.9); streamers(); tail(6) }
    for (const k of [-1, 1]) before(p, q => { const g = k * s, foot: Pt = [cx + k * 15, 82 + g * 2]; claws(q, foot, 270, 7, SCROLL); limb(q, [[cx + k * 7, 62 + d], [cx + k * 15, 71 + d], foot], 10, lit(SCALE, back ? (k > 0 ? 0.86 : 1) : 0.74), 5) })
    before(p, q => {
      q.ellipse(cx, 52 + d, 13, 16, (x, y) => { const u = Math.abs(x + 0.5 - cx); return back ? ((x + (y % 6 < 3 ? 0 : 2)) % 5 === 0 && y % 3 === 0 ? SOOT : x > cx + 6 ? lit(SCALE, 0.74) : x < cx - 7 ? RUST : SCALE) : u < 8 ? (y % 4 === 0 ? SOOT : ASH) : x > cx ? lit(SCALE, 0.8) : SCALE })
      if (back) for (let y = 38; y < 66; y += 6) q.poly([[cx - 3, y + 6 + d], [cx, y - 2 + d], [cx + 3, y + 6 + d]], SOOT)
    })
    if (back) {
      before(p, q => { for (const [u, v] of [[-10, 24], [-5, 19], [0, 17], [5, 19], [10, 24]]) thorn(q, [cx + u * 0.5, 33 + d], [cx + u, v + d], 5, u % 10 ? SOOT : RUST); q.ellipse(cx, 34 + d, 7, 8, ball(SCALE, cx, 34 + d, 7, 8)); q.rect(cx - 1, 29 + d, 2, 10, SOOT) })
      before(p, q => scroll(q, [[cx - 9, 41 + d], [cx, 44 + d], [cx + 9, 41 + d]], 4)); before(p, q => scroll(q, [[cx + 5, 43 + d], [cx + 9, 54 + s], [cx + 5, 62 - s], [cx + 11, 72 + s]], 3.6))
      tail(7.5); wing(wings[0], -1, 1); wing(wings[1], 1, 0.9); streamers()
    } else {
      before(p, q => scroll(q, [[cx - 11, 42 + d], [cx, 47 + d], [cx + 11, 42 + d]], 4)); before(p, q => scroll(q, [[cx - 9, 48 + d], [cx - 15, 58 + s], [cx - 11, 67 - s], [cx - 17, 76 + s]], 3.6))
      for (const k of [-1, 1]) before(p, q => { const g = k * s, hand: Pt = [cx + k * (17 - g), 70 - g * 3]; claws(q, hand, 270 + k * 8, 7, SCROLL); limb(q, [[cx + k * 11, 48 + d], [cx + k * 20, 58 - g], hand], 7.5, k > 0 ? lit(SCALE, 0.86) : SCALE, 4.5) })
      const y = 47 + d
      before(p, q => { for (const [u, v, a, b] of [[-7, 9, -15, 8], [7, 9, 15, 8], [-7, 5, -17, 1], [7, 5, 17, 1], [-6, 2, -14, -6], [6, 2, 14, -6], [-3, 0, -8, -11], [3, 0, 8, -11], [0, 0, 0, -14]]) thorn(q, [cx + u, y + v], [cx + a, y + b], 5, Math.abs(a) % 2 || !a ? RUST : SCALE) })
      before(p, q => { q.poly([[cx - 6, y + 20], [cx + 6, y + 20], [cx + 4, y + 27 + gape], [cx - 4, y + 27 + gape]], hex('#6a2030')); for (const u of [-4, 3]) q.rect(cx + u, y + 21, 1, 3, WHITE) })
      before(p, q => {
        q.poly([[cx - 5, y - 1], [cx + 5, y - 1], [cx + 10, y + 7], [cx + 6, y + 13], [cx + 5, y + 21], [cx + 2, y + 24], [cx - 2, y + 24], [cx - 5, y + 21], [cx - 6, y + 13], [cx - 10, y + 7]], x => (x < cx - 3 ? RUST : x > cx + 4 ? lit(SCALE, 0.78) : SCALE)); q.poly([[cx - 5, y + 18], [cx + 5, y + 18], [cx + 5, y + 21], [cx + 2, y + 24], [cx - 2, y + 24], [cx - 5, y + 21]], SOOT); q.rect(cx - 1, y + 2, 2, 11, SOOT)
        thorn(q, [cx, y + 19], [cx, y + 14], 3.6, SCROLL)
        for (const k of [-1, 1]) { const l = k < 0 ? cx - 8 : cx + 4; q.rect(l, y + 7, 4, 3, hex('#ffd84a')); q.rect(k < 0 ? l + 2 : l + 1, y + 7, 1, 3, INK); q.line(cx + k * 9 - (k > 0 ? 1 : 0), y + 4, cx + k * 3, y + 7, SOOT, 2); q.rect(cx + (k < 0 ? -4 : 3), y + 20, 1, 1, hex('#ff8a2c')) }
      })
    }
  }, spark(p, view, step) {
    const up = [0, 6, 1, -7][step % 4], fire = [hex('#ff8a2c'), hex('#ffd84a'), hex('#fff6c8')]
    for (const w of loreWings(view, up)) w.ends.slice(0, -1).forEach((a, i) => {
      const b = w.ends[i + 1]
      for (let k = 0; k < 5; k++) { const t = (k + 0.5) / 5, sag = 0.16 * (1 - Math.abs(t - 0.5) * 2), x = (a[0] + (b[0] - a[0]) * t) * (1 - sag) + w.wrist[0] * sag, y = (a[1] + (b[1] - a[1]) * t) * (1 - sag) + w.wrist[1] * sag, n = Math.hypot(x - w.wrist[0], y - w.wrist[1]), u = (x - w.wrist[0]) / n, v = (y - w.wrist[1]) / n, long = 6 + ((k * 5 + i * 3 + step * 4) % 7); for (let l = 1; l < long; l += 0.5) { const wide = 2.6 * (1 - l / long); for (let o = -wide; o <= wide; o += 0.5) { const X = x + u * l - v * o, Y = y + v * l + u * o - l * l * 0.03; if (X > 1 && X < p.w - 2 && Y > 1) behind(p, X, Y, fire[l < long * 0.35 ? 2 : l < long * 0.65 ? 1 : 0]) } } }
    })
    for (let i = 0; i < 9; i++) { const x = 8 + ((i * 41 + step * 5) % 116), y = 20 + ((i * 23 + step * 7) % 58); behind(p, x, y, fire[i % 2]); if (i % 3 === 0) behind(p, x + 1, y, fire[1]) }
  } },

  /** A great soft-bellied dragon sitting up in the coil of its own tail, blue as night above and rose as embers below, eyes shut and smiling at its own music, blue quills blown back from its head; its wings hang about it like a cloak lined with crimson, and it conducts a whirl of water and a ball of fire with its long black claws. */
  prismariTheInspiration: { w: 112, h: 103, body: 42, flies: true, glow: 0.14, paint(p, view, step) {
    const s = legs(step), d = sink(step), back = view === 'back', side = view === 'side', cx = side ? 50 : 56, wave = [0, 2, 1, -2][step % 4], lean = [0, 1, 0, -1][step % 4]
    const cloak = (k: number, f: number, o: number) => before(p, q => {
      const r: Pt = [cx + k * 10 + o, 54 + d], w: Pt = [cx + k * 33 + o, 37 + d - s * k], tip: Pt = [cx + k * (46 + s * k), 64 + s * 2], low: Pt = [cx + k * 36, 88 + d]
      q.poly([r, w, [w[0] + k * 8, w[1] + 7], tip, [cx + k * 43, 76], low, [cx + k * 29, 80], [cx + k * 22, 86], [cx + k * 12, 78]], (x, y) => lit(!back && Math.abs(x - cx - o) < 37 - Math.abs(y - 62) * 0.24 ? ((Math.abs(x - cx) + Math.floor(y * 0.35)) % 8 < 2 ? lit(CRIMSON, 0.72) : CRIMSON) : (Math.abs(x - cx) + Math.floor(y * 0.35)) % 9 < 2 ? NIGHT : lit(DUSK, 0.82), f))
      for (const a of [tip, low, [cx + k * 22, 86] as Pt]) bar(q, w, a, 3, lit(NIGHT, f), 1.4)
      bar(q, r, w, 6, lit(DUSK, f), 4); thorn(q, w, [w[0] - k * 6, w[1] - 8], 4, lit(HAZE, f)); thorn(q, [w[0] - k * 5, w[1] - 7], [w[0] - k * 9, w[1] - 4], 2.6, lit(HAZE, f))
    })
    const skin = (x: number, y: number, mid: number): RGB => { const k = (92 - y) / 62 + 0.03 * Math.sin(x * 1.7 + y); return Math.abs(x - mid) > 8.5 || back ? (k < 0.24 ? MAUVE : x < mid - 9 ? HAZE : x > mid + 8 ? NIGHT : DUSK) : (y - d + Math.floor(Math.abs(x - mid) * 0.5)) % 6 === 0 ? lit(evening(k), 0.74) : evening(k) }
    const coil = (a: Pt[], wide: number, near: boolean) => before(p, q => { const thin = (t: number) => wide * (1 - Math.max(0, t - 0.35) * 1.15); ridge(q, a, thin, near ? 1 : -1, 6, () => 4, near ? CRIMSON : MAUVE); tube(q, a, thin, (t, k, i) => { const v = near ? k : -k; return v > 0.35 ? (i % 5 === 0 ? CRIMSON : ROSE) : v < -0.4 ? NIGHT : (i + step * 2) % 8 < 2 ? DUSK : t > 0.8 ? ROSE : MAUVE }) })
    const arm = (a: Pt[], way: number, f: number) => before(p, q => { const n = a[a.length - 1]; claws(q, n, way, 9, lit(NIGHT, f), [-44, -14, 16, 48]); limb(q, a, 9, lit(DUSK, f), 5); q.line(a[0][0] - 2, a[0][1] - 2, a[1][0] - 2, a[1][1] - 2, HAZE, 2); q.ellipse(n[0], n[1], 3.4, 3, lit(NIGHT, f)) })
    const head = (x: number, y: number, e: number, rear: boolean) => {
      const P = turned(x, y, e, 24 + lean * 4)
      before(p, q => { for (const [u, v, a, b] of [[-3, -5, -14, -13], [-5, -2, -20, -8], [-6, 1, -22, 0], [-5, 4, -20, 8], [-3, 6, -14, 14], [0, -6, -6, -16]]) { thorn(q, P(u, v), P(a, b + wave * (a < -18 ? 1.3 : 0.5)), 5, DUSK); q.line(...P(u * 1.5, v * 1.3), ...P(a * 0.72, b * 0.74), HAZE) } })
      before(p, q => {
        q.poly([P(-8, -3), P(-3, -7), P(4, -6), P(9, -4), P(17, -4), P(19, -1), P(18, 4), P(14, 7), P(4, 9), P(-5, 8)], HAZE); q.poly([P(-7, 2), P(3, 4), P(10, 2), P(18, 1), P(18, 4), P(14, 7), P(4, 9), P(-5, 8)], ROSE); q.poly([P(-8, -3), P(-3, -7), P(4, -6), P(5, -4), P(-3, -3), P(-6, 2)], DUSK)
        if (rear) return
        q.line(...P(1, 5), ...P(8, 4), INK); q.line(...P(8, 4), ...P(17, 2), INK); q.line(...P(1, 5), ...P(-1, 2), INK)
        const [a, b] = P(4, -1); q.rect(Math.round(a) - 2, Math.round(b), 5, 1, INK); q.set(Math.round(a) - 3, Math.round(b) - 1, INK); q.set(Math.round(a) + 3, Math.round(b) - 1, INK); q.set(...P(16, -2), NIGHT)
      })
    }
    if (side) {
      cloak(-1, 0.72, 12)
      coil([[44, 88], [30, 84], [20, 88], [28, 94]], 7, false)
      arm([[cx + 7, 52 + d], [cx + 20, 52 - s * 2], [cx + 27, 40 - s * 3]], 70, 0.8)
      before(p, q => tube(q, [[cx - 2, 88], [cx - 3, 72 + d], [cx + 3, 56 + d], [cx + 3, 42 + d], [cx + 8 + lean, 32 + d]], t => 14 - 8.5 * Math.max(0, t - 0.18) * 1.1, (t, k, i) => (k > 0.12 ? (i % 6 === 0 ? lit(evening(t * 0.84), 0.74) : evening(t * 0.84)) : k < -0.55 ? HAZE : t < 0.16 ? MAUVE : DUSK)))
      head(cx + 12 + lean, 26 + d, 1, false)
      coil([[cx - 12, 84], [cx - 4, 91], [cx + 14, 92], [cx + 32, 89], [cx + 44, 82 + s], [cx + 47, 72 + s * 2]], 7.5, true)
      cloak(-1, 1, 2)
      arm([[cx + 1, 54 + d], [cx + 9, 66 + s], [cx + 23, 62 + s * 3]], 30, 1)
      return
    }
    const e = back ? -1 : 1, at = from(cx, e, 0)
    const arms = () => { arm(at([-12, 52 + d], [-22, 62 - s], [-31, 52 - s * 3]), back ? 60 : 120, back ? 0.84 : 1); arm(at([12, 52 + d], [20, 62 + s], [back ? 25 : 10, back ? 50 : 50 + s * 3]), back ? 110 : 115, back ? 1 : 0.9) }
    if (!back) { cloak(-1, 1, 0); cloak(1, 0.86, 0) } else arms()
    before(p, q => {
      q.poly(at([-5, 32 + d], [5, 32 + d], [8, 44 + d], [15, 52 + d], [13, 66 + d], [17, 80], [17, 92], [-17, 92], [-17, 80], [-13, 66 + d], [-15, 52 + d], [-8, 44 + d]), (x, y) => skin(x, y, cx))
      if (back) for (let y = 42; y < 84; y += 7) q.poly([[cx - 3, y + 6 + d], [cx, y - 2 + d], [cx + 3, y + 6 + d]], HAZE)
    })
    for (const k of [-1, 1]) if (!back) before(p, q => q.ellipse(cx + k * 15, 82 + (k * s > 0 ? -1 : 0), 8, 8, ball(k < 0 ? DUSK : lit(DUSK, 0.84), cx + k * 15, 82, 8, 8)))
    head(cx - e * (1 + lean), 26 + d, -e, back)
    coil(back ? [[cx, 80], [cx + 14, 90], [cx + 2, 93], [cx - 18, 92], [cx - 34, 86], [cx - 44, 78 + s]] : [[cx - 20, 86], [cx - 12, 93], [cx + 8, 92], [cx + 28, 91], [cx + 42, 84 + s], [cx + 47, 74 + s * 2]], 7.5, true)
    if (back) { cloak(-1, 1, 0); cloak(1, 0.86, 0) } else arms()
  }, spark(p, view, step) {
    const s = legs(step), back = view === 'back', e = back ? -1 : 1, side = view === 'side', fx = side ? 84 : 56 - e * 34, fy = side ? 52 + s * 3 : back ? 25 - s * 2 : 38 - s * 3
    // A ball of fire over one palm, and two arms of water wound about it and the dragon.
    for (let y = -7; y <= 5; y++) for (let x = -5; x <= 5; x++) { const r = Math.hypot(x, y > 0 ? y : y * 0.7) + ((x * 3 + y * 5 + step * 2) % 3) * 0.3; if (r < 4.8) (back ? behind : (q: Pixels, a: number, b: number, c: RGB) => q.set(a, b, c))(p, fx + x, fy + y, r < 2 ? hex('#fff6c8') : r < 3.4 ? hex('#ffc04a') : hex('#ff6a6a')) }
    const sweep = (x: number, y: number, rx: number, ry: number, a0: number, a1: number, c: RGB, w: number) => { for (let i = 0; i < 70; i++) { const t = i / 69, a = a0 + (a1 - a0) * t + step * 0.22, r = 1 - t * 0.22; if ((i + step * 6) % 23 < 19) for (let j = 0; j < Math.ceil(w * Math.sin(t * 3.1 + 0.05)); j++) { const X = x + Math.cos(a) * (rx * r - j), Y = y + Math.sin(a) * (ry * r - j); if (X > 1 && X < p.w - 2 && Y > 1) behind(p, X, Y, j ? c : FOAM) } } }
    sweep(fx, fy, 15, 13, 0.4, 5, WAVE, 3); sweep(fx, fy, 10, 9, 3.4, 7.4, hex('#ff8ab4'), 2)
    sweep(56, 26, 46, 22, side ? 3.3 : back ? 4.9 : 4.2, side ? 5.2 : back ? 6.3 : 6.1, WAVE, 5); sweep(56, 62, 54, 34, back ? 2.2 : -0.5, back ? 3.6 : 1, hex('#ff8ab4'), 4); sweep(56, 58, 53, 36, back ? -0.6 : 2.2, back ? 0.8 : 3.5, WAVE, 4)
    for (let i = 0; i < 8; i++) { const a = i * 0.8 + step * 0.35, x = 56 + Math.cos(a) * (40 + (i % 3) * 5), y = 40 + Math.sin(a) * (28 + (i % 2) * 6); behind(p, x, y, i % 3 ? FOAM : hex('#ff8ab4')); behind(p, x + 1, y, i % 3 ? WAVE : hex('#ffc04a')) }
  } },

  /** A slender green dragon with its face held up behind a mask of two rolled bronze horns, four wings that are fans of oar-shaped blades with blue ends, a seam of light down its front, and a star held in both hands, out of which a coil of measured light sweeps round it. */
  quandrixTheProof: { w: 124, h: 108, body: 46, flies: true, glow: 0.16, paint(p, view, step) {
    const s = legs(step), d = sink(step), back = view === 'back', up = [0, 7, 2, -6][step % 4], cx = view === 'side' ? 58 : 62
    const stripes = (t: number, k: number, i: number): RGB => (k > 0.1 ? (i % 6 < 2 ? DEEP : t > 0.7 ? LEAF : FERN) : k < -0.5 ? PALE : i % 6 === 0 ? DEEP : LEAF)
    const foot = (q: Pixels, x: number, y: number, e: number) => { for (const u of [-2, 1, 4]) thorn(q, [x + e * u, y], [x + e * (u + 2), y + 4], 2.6, DEEP) }
    if (view === 'side') {
      before(p, q => fan(q, [cx - 2, 52 + d], [cx - 8, 30 + d], [[150 + up, 28], [128 + up, 27], [106 + up, 26], [84 + up, 24]], 0.7))
      before(p, q => tube(q, [[cx - 4, 82 + d], [cx - 15, 92], [cx - 29, 95 + s], [cx - 42, 90 + s * 2], [cx - 50, 81 + s * 3]], t => 6 * (1 - t * 0.78), (t, k, i) => stripes(t, -k, i)))
      before(p, q => { const k = s; foot(q, cx + k * 5 + 3, 101 - (k > 0 ? 2 : 0), 1); limb(q, [[cx, 80 + d], [cx + 6 + k * 3, 89], [cx + 2 + k * 5, 100 - (k > 0 ? 2 : 0)]], 10, FERN, 5) })
      before(p, q => tube(q, [[cx - 3, 82 + d], [cx - 2, 70 + d], [cx + 2, 57 + d], [cx + 1, 46 + d], [cx + 4, 34 + d]], t => (t < 0.3 ? 9 - t * 5 : t < 0.62 ? 7.5 + Math.sin((t - 0.3) * 9) * 1.8 : 7.4 - (t - 0.62) * 5), stripes))
      before(p, q => { const k = -s; foot(q, cx - 4 + k * 5 + 3, 102 - (k > 0 ? 2 : 0), 1); limb(q, [[cx - 4, 80 + d], [cx + 3 + k * 3, 89], [cx - 3 + k * 5, 101 - (k > 0 ? 2 : 0)]], 12, LEAF, 5); q.line(cx - 5, 76 + d, cx + 1 + k * 2, 87, PALE, 2) })
      masked(p, cx + 8, 26 + d, 1, 52 + d * 4, false)
      before(p, q => fan(q, [cx - 5, 66 + d], [cx - 20, 64 + d], [[258 - up, 27], [236 - up, 30], [214 - up, 31], [192 - up, 29]], 0.9))
      before(p, q => fan(q, [cx - 4, 53 + d], [cx - 18, 36 + d], [[204 + up, 31], [182 + up, 34], [160 + up, 34], [138 + up, 32], [116 + up, 28]], 1))
      before(p, q => { claws(q, [cx + 18, 44 + d - s], 50, 6, TIP); limb(q, [[cx + 3, 54 + d], [cx + 11, 62 + d], [cx + 18, 45 + d - s]], 6.5, FERN, 4); q.line(cx + 12, 59 + d, cx + 17, 48 + d - s, PALE) })
      return
    }
    const wings = () => { for (const k of [-1, 1]) { const f = k > 0 ? 0.9 : 1, a = (v: number) => (k > 0 ? v : 180 - v); before(p, q => fan(q, [cx + k * 6, 66 + d], [cx + k * 20, 70 + d], [[a(-82 + up * 0.7), 22], [a(-58 + up * 0.7), 26], [a(-34 + up * 0.7), 29], [a(-10 + up * 0.7), 29]], f * 0.86)); before(p, q => fan(q, [cx + k * 7, 52 + d], [cx + k * 22, 38 + d], [[a(-20 + up), 31], [a(2 + up), 35], [a(24 + up), 36], [a(46 + up), 34], [a(68 + up), 29]], f)) } }
    const tail = () => before(p, q => { const e = back ? -1 : 1; tube(q, from(cx, e, 0)([0, 80 + d], [10, 92], [22, 98 + s], [35, 97 + s], [45, 89 + s * 2]), t => 5.5 * (1 - t * 0.76), (t, k, i) => stripes(t, back ? k : -k, i)) })
    if (!back) { wings(); tail() }
    for (const k of [-1, 1]) before(p, q => { const g = k * s > 0 ? 3 : 0, x = cx + k * 7; foot(q, x - k, 102 - g, k); limb(q, [[cx + k * 5, 80 + d], [cx + k * 9, 89 - g], [x, 101 - g]], 11, k > 0 ? FERN : LEAF, 5); for (const y of [84, 88]) q.line(cx + k * 5 - 3, y + d, cx + k * 5 + 3, y + d, DEEP) })
    before(p, q => {
      q.poly([[cx - 6, 32 + d], [cx + 6, 32 + d], [cx + 7, 45 + d], [cx + 11, 53 + d], [cx + 7, 66 + d], [cx + 10, 79 + d], [cx, 86 + d], [cx - 10, 79 + d], [cx - 7, 66 + d], [cx - 11, 53 + d], [cx - 7, 45 + d]], (x, y) => { const u = x + 0.5 - cx, v = y - d + Math.floor(Math.abs(u) * 0.6); return !back && Math.abs(u) < 1 && y > 50 + d ? CYAN : v % 6 < 2 ? (back ? FERN : DEEP) : u < -5 ? PALE : u > 5 ? FERN : back ? LEAF : y < 46 + d ? PALE : LEAF })
      if (back) for (let y = 40; y < 82; y += 6) q.poly([[cx - 2, y + 5 + d], [cx, y - 1 + d], [cx + 2, y + 5 + d]], DEEP)
    })
    if (back) tail()
    masked(p, back ? cx + 4 : cx - 4, 25 + d, back ? 1 : -1, 64 + d * 4, back)
    if (back) wings()
    else {
      for (const k of [-1, 1]) before(p, q => { const hand: Pt = [cx + k * 5, 51 + d + k * s]; claws(q, hand, 90 + k * 24, 6, TIP); limb(q, [[cx + k * 10, 54 + d], [cx + k * 15, 65 + d], hand], 6.5, k > 0 ? FERN : LEAF, 4); q.line(cx + k * 13, 61 + d, cx + k * 7, 53 + d + k * s, PALE) })
    }
  }, spark(p, view, step) {
    const back = view === 'back', side = view === 'side', d = sink(step), x0 = side ? 78 : 62, y0 = (side ? 38 : 45) + d, e = back ? -1 : 1
    // The ribbon: two rails and the zigzag of its proof between them, over the dragon in front and behind it at the back.
    const way = curve(side ? [[x0 + 2, y0], [102, 42], [116, 56], [106, 72], [78, 82], [40, 88], [10, 98]] : ([[62 + e * 3, y0], [62 + e * 30, 40], [62 + e * 56, 52], [62 + e * 50, 70], [62 + e * 14, 80], [62 - e * 24, 86], [62 - e * 55, 99]] as Pt[]), 16), n = way.length
    for (let y = 2; y < p.h - 1; y++) for (let x = 2; x < p.w - 2; x++) {
      let near = 99, i = 0; way.forEach(([a, b], k) => { const q = Math.hypot(a - x - 0.5, b - y - 0.5); if (q < near) { near = q; i = k } })
      const w = 1.4 + Math.min(1, i / 30) * 2.8; if (near > w || i >= n - 1) continue
      const [u, v] = beside(way, i), o = (x + 0.5 - way[i][0]) * u + (y + 0.5 - way[i][1]) * v, z = (Math.abs(((i * 0.8 + step * 3) % 12) - 6) / 3 - 1) * (w - 1.4), c = near > w - 1.1 ? CYAN : Math.min(Math.abs(o - z), Math.abs(o + z)) < 0.75 ? WHITE : hex('#1f88b4')
      if (back) behind(p, x, y, c); else p.set(x, y, c)
    }
    if (back) return
    const r = 3.5 + d; for (let y = -8; y <= 8; y++) for (let x = -8; x <= 8; x++) { const q = Math.hypot(x, y); if (q < r) p.set(x0 + x, y0 + y, q < r - 1.2 ? WHITE : FOAM); else if ((!x || !y) && q < r + 4) p.set(x0 + x, y0 + y, q < r + 2 ? WHITE : CYAN) }
  } },

  /** A dragon as white as a statue, standing up to speak with one hand on its heart and the other held out to the crowd, quills swept back from its proud beaked head; its wide sepia wings run to black ink at their edges and drip, a line of shining script written across them both, and its long tail ends in the nib of a pen. */
  silverquillTheDisputant: { w: 136, h: 104, body: 46, flies: true, glow: 0.1, paint(p, view, step) {
    const s = legs(step), d = sink(step), back = view === 'back', up = [0, 5, 1, -5][step % 4], gape = [1, 3, 0, 3][step % 4], wings = inkWings(view, up)
    const wing = (w: Sail, f: number, k: number) => before(p, q => { sail(q, w, (a, x, y) => lit(sepia(a, x, y), f), lit(CHALK, f), 0.1); thorn(q, w.wrist, [w.wrist[0] + k * 2, w.wrist[1] - 6], 3, lit(MARBLE, f)); for (const [i, a] of [...w.ends, w.low].entries()) for (let j = 0; j < 3; j++) { const b = w.ends[i + 1] ?? a, x = a[0] + (b[0] - a[0]) * j * 0.3, y = a[1] + (b[1] - a[1]) * j * 0.3, l = 3 + ((i * 5 + j * 4 + step * 2) % 6); if (i && i < w.ends.length) thorn(q, [x - Math.sign(x - w.wrist[0]) * 1.5, y - 2], [x, y + l], 4, INKY) } })
    const tail = (a: Pt[]) => before(p, q => { const t = curve(a), n = t.length, [u, v] = beside(t, n - 1), [x, y] = t[n - 1], X = v, Y = -u; tube(q, a, k => 6 * (1 - k * 0.72), (k, o) => (k > 0.9 ? INKY : marble(o * (back ? 1 : -1)))); q.poly([[x - u * 4, y - v * 4], [x + X * 11, y + Y * 11], [x + u * 4, y + v * 4], [x - X * 3, y - Y * 3]], INKY); q.line(x, y, x + X * 8, y + Y * 8, CHALK) })
    const leg = (a: Pt[], f: number, e: number) => before(p, q => { const [x, y] = a[2]; limb(q, a, 13, (u, v) => lit(marble((u - a[1][0] - (v - a[1][1]) * 0.1) / 7), f), 5.5); bar(q, [x - e * 2, y + 1], [x + e * 6, y + 2], 4, lit(MARBLE, f)); for (const u of [1, 4, 7]) thorn(q, [x + e * (u - 1), y + 1], [x + e * (u + 1), y + 5], 2.4, SLATE) })
    const arm = (a: Pt[], f: number, way: number) => before(p, q => { const h = a[a.length - 1]; claws(q, h, way, 7, lit(CHALK, f), [-40, -13, 13, 40]); limb(q, a, 7.5, lit(MARBLE, f), 4.5); q.line(a[1][0], a[1][1] + 2, h[0], h[1] + 1, lit(CHALK, f), 2) })
    const plates = (x: number, y: number, cx: number): RGB => { const u = x + 0.5 - cx, v = y - d; return Math.abs(u) < 6 && (v + Math.floor(Math.abs(u) * 0.5)) % 5 === 0 ? CHALK : (v === 57 && Math.abs(u) > 2 && Math.abs(u) < 9) || (Math.floor(u) === 0 && v > 48 && v < 76) ? CHALK : marble(u / 12) }
    if (view === 'side') {
      const cx = 62
      wing(wings[1], 0.74, -1)
      tail([[cx - 3, 78 + d], [cx - 14, 88], [cx - 30, 92 + s], [cx - 44, 88 + s * 2], [cx - 50, 78 + s * 2]])
      leg([[cx + 1, 76 + d], [cx + 8 - s * 3, 86], [cx + 2 - s * 6, 97 - (s < 0 ? 2 : 0)]], 0.8, 1)
      arm([[cx + 5, 50 + d], [cx + 18, 52 - s], [cx + 30, 42 - s * 2]], 0.84, 30)
      before(p, q => tube(q, [[cx - 2, 79 + d], [cx, 66 + d], [cx + 2, 53 + d], [cx + 1, 41 + d], [cx + 5, 30 + d], [cx + 11, 23 + d]], t => (t < 0.5 ? 10 : 10 - (t - 0.5) * 10), (t, k, i) => (k > 0.15 && i % 5 === 0 && t < 0.9 ? SLATE : marble(-k))))
      quillHead(p, cx + 15, 20 + d, 1, 6 - d * 4, gape)
      leg([[cx - 3, 77 + d], [cx + 4 + s * 3, 87], [cx - 3 + s * 6, 98 - (s > 0 ? 2 : 0)]], 1, 1)
      wing(wings[0], 1, -1)
      arm([[cx, 52 + d], [cx + 2, 63 + d], [cx + 12, 55 + d + s]], 1, 60)
      return
    }
    const cx = 68, e = back ? -1 : 1, at = from(cx, e, 0)
    const fly = () => { wing(wings[0], 1, -1); wing(wings[1], 0.9, 1) }
    const train = () => tail(at([3, 78 + d], [15, 88], [30, 93 + s], [45, 91 + s], [56, 83 + s * 2]))
    const open = () => arm(at([11, 49 + d], [24, 53 - s], [37, 43 - s * 3]), back ? 1 : 0.94, back ? 145 : 35)
    if (!back) { fly(); train(); open() } else open()
    for (const k of [-1, 1]) { const r = k * s > 0 ? 3 : 0; leg([[cx + k * 7, 77 + d], [cx + k * 15, 86 - r], [cx + k * 13, 98 - r]], k > 0 ? 0.9 : 1, k) }
    before(p, q => {
      q.poly([[cx - 6, 36 + d], [cx + 6, 36 + d], [cx + 14, 46 + d], [cx + 13, 57 + d], [cx + 8, 67 + d], [cx + 11, 78 + d], [cx, 85 + d], [cx - 11, 78 + d], [cx - 8, 67 + d], [cx - 13, 57 + d], [cx - 14, 46 + d]], (x, y) => (back ? marble((x + 0.5 - cx) / 12) : plates(x, y, cx)))
      if (back) for (let y = 40; y < 80; y += 6) q.poly([[cx - 3, y + 5 + d], [cx, y - 2 + d], [cx + 3, y + 5 + d]], SLATE)
    })
    const neck = at([0, 46 + d], [-3, 36 + d], [-2, 27 + d], [3, 21 + d])
    before(p, q => tube(q, neck, t => 8 - t * 2, (_, k, i) => (!back && Math.abs(k) < 0.5 && i % 5 === 0 ? CHALK : marble(k))))
    quillHead(p, cx + e * 5, 18 + d, e, 8 - d * 4, gape)
    if (back) { train(); fly() } else arm(at([-11, 49 + d], [-20, 60 + d], [-4, 57 + d + s]), 1, 20)
  }, spark(p, view, step) {
    const up = [0, 5, 1, -5][step % 4], wings = inkWings(view, up), shine = [hex('#fff6d8'), hex('#ffe08a')]
    const sign = (x: number, y: number, i: number) => SIGNS[i % SIGNS.length].forEach((row, v) => { for (let u = 0; u < 3; u++) if (row >> u & 1) p.set(x + u, y + v, shine[(i + step) % 5 === 0 ? 1 : 0]) })
    for (const [k, w] of wings.slice(0, view === 'side' ? 1 : 2).entries()) for (let i = 0; i < 7; i++) { const t = i / 6, a: Pt = [w.low[0] * 0.5 + w.root[0] * 0.5, 54 - up * 0.1], b: Pt = [w.ends[0][0] * 0.94 + w.wrist[0] * 0.06, w.ends[0][1] + 7]; const e = Math.sign(b[0] - a[0]), x = a[0] + e * 6 + (b[0] - a[0] - e * 12) * t, y = a[1] + (b[1] - a[1]) * t * t + Math.sin(t * 3.1) * 3; sign(x - 1, y - 2, i + k * 3) }
    for (let i = 0; i < 9; i++) { const k = view === 'side' || i % 2 ? -1 : 1, x = (view === 'side' ? 40 : 68) + k * (18 + ((i * 13) % 36) * (view === 'side' ? 0.5 : 1)), y = 68 + ((i * 11 + step * 4) % 20); for (const [u, v] of i % 2 ? [[0, 0], [0, 1]] : [[0, 0], [1, 0], [0, 1], [1, 1], [0, -1]]) behind(p, x + u, y + v, INKY) }
  } },

  /** An old dragon like a hill at night, low on four clawed feet, feathered wings folded down its flanks, crystals along its back and green light in its chest; a face of jagged bone under horns of root, with long dark locks down its neck. Books burning blue drift about it, and a white hart with blossom on its horns rides along. */
  witherbloomTheBalancer: { w: 132, h: 94, body: 42, flies: true, glow: 0.12, paint(p, view, step) {
    const s = legs(step), d = sink(step), back = view === 'back', bob = [0, 1, 2, 1][step % 4], sway = [0, 2, 0, -2][step % 4]
    const paw = (q: Pixels, x: number, y: number, f: number, wide = 6) => { q.ellipse(x, y, wide, 4, lit(PELT, f)); q.ellipse(x - 1, y - 1, wide * 0.6, 2, lit(SHEEN, f * 0.8)); for (const u of [-0.8, -0.25, 0.3, 0.85]) thorn(q, [x + u * wide, y + 1], [x + u * wide * 1.15, y + 5], 2.8, lit(JAW, f)) }
    const crystal = (q: Pixels, x: number, y: number, u: number, v: number) => { bar(q, [x, y], [x + u, y - v], 6, MOSS, 1); bar(q, [x - 1, y], [x + u - 0.5, y - v], 2, GLOW, 0.6) }
    const horn = (q: Pixels, x: number, y: number, k: number) => { const t = curve([[x, y + 2], [x + k * 4, y - 4], [x + k * 11, y - 3], [x + k * 18, y - 6], [x + k * 19, y - 12], [x + k * 13, y - 13], [x + k * 12, y - 9]], 8); t.forEach(([a, b], i) => { const w = 2.5 - (1.5 * i) / t.length; q.ellipse(a, b, w, w, i % 7 < 2 ? lit(ROOT, 0.66) : i % 7 < 4 ? lit(ROOT, 1.25) : ROOT) }); thorn(q, [x + k * 5, y - 4], [x + k * 2, y - 12], 3.4, lit(ROOT, 1.2)); thorn(q, [x + k * 4, y - 9], [x + k * 8, y - 12], 2.6, ROOT); thorn(q, [x + k * 13, y - 3], [x + k * 16, y + 2], 2.8, ROOT) }
    const locks = (q: Pixels, a: [Pt, Pt][]) => a.forEach(([u, v], i) => { const t = curve([u, [(u[0] + v[0]) / 2 + sway * 0.4, (u[1] + v[1]) / 2], [v[0] + sway, v[1]]]); t.forEach(([x, y], j) => q.rect(x, y, j > t.length * 0.75 ? 1 : 3, 1, i % 3 === 1 ? hex('#4a3a58') : GLOOM)) })
    if (view === 'side') {
      before(p, q => tube(q, [[32, 62 + d], [18, 62], [9, 54 + s], [8, 42 + s * 2], [17, 33 + s * 2]], t => 5.5 * (1 - t * 0.78), (_, k) => pelt(-k)))
      for (const [x, k] of [[40, -s], [84, s]]) before(p, q => { const y = 84 - (k > 0 ? 2 : 0); paw(q, x + 4 + k * 5, y, 0.7); limb(q, [[x, 62 + d], [x + 3 + k * 2, 72 + d], [x + 2 + k * 5, y - 1]], 13, lit(PELT, 0.7), 8) })
      before(p, q => { for (const [x, y, u, v] of [[36, 45, -5, 11], [45, 41, -4, 14], [54, 40, -2, 13], [63, 39, 1, 15], [72, 39, 3, 11]]) crystal(q, x, y + d, u, v) })
      before(p, q => { tube(q, [[36, 60 + d], [54, 56 + d], [72, 56 + d], [88, 56 + d]], t => 15 + Math.sin(t * 3.1) * 2, (_, k) => pelt(k * 1.1)) })
      before(p, q => { tube(q, [[86, 60 + d], [92, 48 + d], [95, 36 + d], [99, 26 + d]], t => 14 - t * 6, (_, k) => (k < -0.4 ? GLOOM : PELT)); q.poly([[94, 33 + d], [103, 33 + d], [105, 46 + d], [100, 62 + d], [91, 66 + d], [90, 50 + d]], (x, y) => ((y - d + Math.floor(Math.abs(x - 97) * 0.9)) % 7 < 3 ? GLOW : MOSS)) })
      before(p, q => horn(q, 102, 19 + d, -1)); before(p, q => horn(q, 106, 18 + d, 1))
      const hy = 24 + d
      before(p, q => { q.poly([[101, hy + 5], [121, hy + 6 + d * 2], [118, hy + 11 + d * 2], [104, hy + 11]], lit(JAW, 0.72)); for (const x of [107, 111, 115, 119]) thorn(q, [x, hy + 8 + d * 2], [x + 1, hy + 2 + d * 2], 3.4, JAW) })
      before(p, q => { q.poly([[95, hy - 4], [101, hy - 8], [109, hy - 7], [117, hy - 2], [123, hy], [124, hy + 5], [110, hy + 6], [102, hy + 9], [96, hy + 6]], (x, y) => (x > 109 + (y - hy) * 0.4 ? (y > hy + 3 ? lit(JAW, 0.84) : JAW) : x < 100 ? GLOOM : y < hy - 4 ? SHEEN : PELT)); for (const x of [110, 114, 118, 122]) thorn(q, [x, hy + 4], [x + 0.5, hy + 11], 3.6, JAW); q.line(111, hy - 5, 119, hy - 1, lit(JAW, 1.4)); q.rect(105, hy - 3, 5, 1, GLOOM); q.rect(105, hy - 2, 4, 2, TEAL); q.rect(107, hy - 2, 1, 2, INK); q.rect(120, hy + 1, 2, 1, GLOOM) })
      before(p, q => locks(q, [[[100, 17 + d], [80, 44 + d]], [[98, 19 + d], [75, 36 + d]], [[97, 21 + d], [84, 54 + d]], [[98, 23 + d], [90, 56 + d]], [[101, 18 + d], [87, 49 + d]], [[99, 24 + d], [95, 50 + d]]]))
      for (const [x, k] of [[34, s], [80, -s]]) before(p, q => { const y = 85 - (k > 0 ? 2 : 0); paw(q, x + 5 + k * 5, y, 1, 7); limb(q, [[x, 62 + d], [x + 4 + k * 2, 73 + d], [x + 3 + k * 5, y - 1]], 15, (u, v) => pelt((u - x - 2 - (v - 62) * 0.1) / 8), 9) })
      before(p, q => { plumes(q, Array.from({ length: 9 }, (_, i): [Pt, Pt] => [[76 - i * 1.6, 50 + i * 1.4 + d], [12 + i * 7, 58 + i * 2.6 - (i < 4 ? s : 0) * (4 - i) * 0.6 + d]])); plumes(q, Array.from({ length: 6 }, (_, i): [Pt, Pt] => [[79 - i, 47 + i * 2.6 + d], [42 + i * 6, 52 + i * 3.4 + d]])); limb(q, [[82, 52 + d], [72, 46 + d], [60, 47 + d]], 8, lit(SHEEN, 0.86), 4) })
      hart(p, 57, 42 + d, 1, d); book(p, 24, 22 - bob, true); book(p, 78, 12 + bob, false); book(p, 122, 52 - bob, false)
      return
    }
    const cx = 66
    const wing = (k: number) => before(p, q => { const f = (a: number, b: number): Pt => [cx + k * a, b + d]; plumes(q, Array.from({ length: 8 }, (_, i): [Pt, Pt] => [f(20 + i * 0.4, 42 + i), f(54 - i * 4.6 + (k * s > 0 ? 2 : 0), 60 + i * 2.6 - (i < 3 ? k * s * 2 : 0))])); plumes(q, Array.from({ length: 5 }, (_, i): [Pt, Pt] => [f(18 + i, 42 + i), f(42 - i * 4.4, 56 + i * 3)])); limb(q, [f(13, 46), f(22, 38), f(31, 44)], 8, lit(SHEEN, k > 0 ? 0.74 : 0.9), 4) })
    const tail = () => { const e = back ? -1 : 1; before(p, q => tube(q, from(cx, e, 0)([6, 58 + d], back ? [14, 74] : [24, 50], back ? [30, 80 + s] : [44, 44 + s], back ? [46, 74 + s] : [55, 33 + s * 2], back ? [54, 60 + s * 2] : [52, 22 + s * 2]), t => 5.5 * (1 - t * 0.76), (_, k) => pelt(k))) }
    const stones = () => before(p, q => { for (const [u, y, a, v] of [[-13, 40, -6, 13], [-6, 37, -3, 16], [6, 37, 3, 16], [13, 40, 6, 13]]) crystal(q, cx + u, y + d, a, v) })
    if (!back) tail()
    for (const k of [-1, 1]) before(p, q => { const r = -k * s > 0 ? 2 : 0; paw(q, cx + k * 20, (back ? 85 : 82) - r, back ? 1 : 0.7); limb(q, [[cx + k * 14, 62 + d], [cx + k * 19, 72 + d], [cx + k * 19, (back ? 84 : 81) - r]], 13, lit(PELT, back ? 0.94 : 0.7), 9) })
    before(p, q => q.ellipse(cx, 56 + d, 22, 20, ball(PELT, cx, 56, 22, 20)))
    if (back) {
      before(p, q => { q.ellipse(cx, 30 + d, 10, 12, ball(PELT, cx, 30, 10, 12)) }); for (const k of [-1, 1]) before(p, q => horn(q, cx + k * 4, 21 + d, k))
      before(p, q => { q.ellipse(cx, 23 + d, 9, 7, GLOOM); locks(q, [-9, -6, -3, 0, 3, 6, 9].map((u): [Pt, Pt] => [[cx + u * 0.8 - 1, 21 + d], [cx + u * 1.9, 50 + d - Math.abs(u) * 0.9]])) })
      stones(); before(p, q => { for (const y of [48, 56, 64]) crystal(q, cx, y + d, 0, 10) }); wing(-1); wing(1); tail()
      hart(p, cx + 27, 38 + d, -1, d); book(p, 106, 16 - bob, true); book(p, 20, 20 + bob, false); book(p, 10, 44 - bob, false)
      return
    }
    wing(-1); wing(1)
    before(p, q => { q.poly([[cx - 10, 32 + d], [cx + 10, 32 + d], [cx + 15, 54 + d], [cx + 9, 74 + d], [cx - 9, 74 + d], [cx - 15, 54 + d]], x => pelt((x - cx) / 14)); q.poly([[cx - 6, 38 + d], [cx + 6, 38 + d], [cx + 10, 52 + d], [cx, 76 + d], [cx - 10, 52 + d]], (x, y) => ((y - d + Math.floor(Math.abs(x + 0.5 - cx) * 0.9) + 70) % 7 < 3 ? GLOW : MOSS)) })
    for (const k of [-1, 1]) before(p, q => { const r = k * s > 0 ? 3 : 0; paw(q, cx + k * 11, 84 - r, 1, 8); limb(q, [[cx + k * 15, 58 + d], [cx + k * 16, 70 + d], [cx + k * 11, 82 - r]], 13, (x, y) => pelt((x - cx - k * 14 - (y - 70) * 0.05) / 7), 9) })
    const hy = 21 + d
    for (const k of [-1, 1]) before(p, q => horn(q, cx + k * 4, hy - 4, k))
    before(p, q => locks(q, [[-8, -17, 42], [-7, -21, 34], [-8, -13, 48], [6, 16, 42], [5, 20, 34], [6, 11, 48], [-9, -19, 27], [7, 18, 27]].map(([u, a, y]): [Pt, Pt] => [[cx + u, hy], [cx + a, y + d]])))
    before(p, q => { q.poly([[cx - 8, hy + 12], [cx + 8, hy + 12], [cx + 7, hy + 22 + d * 2], [cx + 3, hy + 25 + d * 2], [cx - 3, hy + 25 + d * 2], [cx - 7, hy + 22 + d * 2]], hex('#4a3a44')); q.poly([[cx - 7, hy + 20 + d * 2], [cx + 7, hy + 20 + d * 2], [cx + 3, hy + 25 + d * 2], [cx - 3, hy + 25 + d * 2]], lit(JAW, 0.7)); for (const u of [-5.8, -2.9, 0, 2.9, 5.8]) thorn(q, [cx + u, hy + 21 + d * 2], [cx + u, hy + 15 + d * 2], 3, JAW) })
    before(p, q => {
      q.poly([[cx - 5, hy - 7], [cx + 5, hy - 7], [cx + 11, hy], [cx + 11, hy + 5], [cx + 9, hy + 9], [cx + 8, hy + 14], [cx + 4, hy + 16], [cx - 4, hy + 16], [cx - 8, hy + 14], [cx - 9, hy + 9], [cx - 11, hy + 5], [cx - 11, hy]], (x, y) => { const u = Math.abs(x + 0.5 - cx); return y > hy - 3 + u * 0.4 && (y > hy + 6 + (u > 7 ? 1 : 0) || u < 2.5) ? (u < 1 ? lit(JAW, 1.3) : x > cx + 3 ? lit(JAW, 0.8) : JAW) : x < cx - 7 ? SHEEN : x > cx + 6 ? GLOOM : y < hy - 4 ? hex('#4a4a78') : PELT })
      for (const [u, l] of [[-7.5, 9], [-4.4, 7], [-1.5, 5], [1.5, 5], [4.4, 7], [7.5, 9]]) thorn(q, [cx + u, hy + 13], [cx + u * 1.12, hy + 13 + l], 4, u > 3 ? lit(JAW, 0.84) : JAW)
      for (const k of [-1, 1]) { const l = k < 0 ? cx - 8 : cx + 4; q.rect(l, hy + 3, 4, 3, TEAL); q.rect(k < 0 ? l + 2 : l + 1, hy + 3, 1, 3, INK); q.line(cx + k * 10 - (k > 0 ? 1 : 0), hy - 1, cx + k * 3 - (k > 0 ? 1 : 0), hy + 3, GLOOM, 2); q.rect(cx + (k < 0 ? -3 : 2), hy + 10, 1, 2, GLOOM) }
    })
    hart(p, cx - 27, 38 + d, 1, d); book(p, 26, 16 - bob, true); book(p, 112, 20 + bob, false); book(p, 122, 44 - bob, false)
  }, spark(p, view, step) {
    const bob = [0, 1, 2, 1][step % 4], at: Pt[] = view === 'side' ? [[24, 22 - bob], [78, 12 + bob], [122, 52 - bob]] : view === 'back' ? [[106, 16 - bob], [20, 20 + bob], [10, 44 - bob]] : [[26, 16 - bob], [112, 20 + bob], [122, 44 - bob]]
    for (const [i, [x, y]] of at.entries()) for (let u = -6; u <= 6; u++) { const h = 3 + ((u * 5 + step * 3 + i * 4 + 60) % 6) - Math.abs(u) * 0.3; for (let v = 0; v < h; v++) if (x + u > 1 && x + u < p.w - 2 && y - 5 - v > 1) behind(p, x + u, y - 3 - v, v < h * 0.5 ? TEAL : hex('#2a9ab0')) }
  } },
} satisfies Record<string, Beast>
