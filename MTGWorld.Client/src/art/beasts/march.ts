import { type Fill, hex, lit, Pixels, type RGB } from '../pixels.ts'
import { type Beast, GOLD, INK, legs, sink, WHITE } from './tools.ts'

type Pt = [number, number]
/** Three tones of one thing: in the light, as it is, and in the shade. */
type Tones = [hi: RGB, f: RGB, lo: RGB]
const tones = (hi: string, f: string, lo: string): Tones => [hex(hi), hex(f), hex(lo)]
const dim = (t: Tones, k: number): Tones => [lit(t[0], k), lit(t[1], k), lit(t[2], k)]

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
/** A smooth way through the points, in steps of about a pixel. */
const curve = (at: Pt[], pace = 1): Pt[] => {
  const out: Pt[] = []
  for (let i = 0; i + 1 < at.length; i++) {
    const a = at[Math.max(0, i - 1)], b = at[i], c = at[i + 1], d = at[Math.min(at.length - 1, i + 2)], fine = Math.max(2, Math.ceil(Math.hypot(c[0] - b[0], c[1] - b[1]) / pace))
    for (let k = 0; k < fine; k++) { const t = k / fine, f = (j: 0 | 1) => 0.5 * (2 * b[j] + (c[j] - a[j]) * t + (2 * a[j] - 5 * b[j] + 4 * c[j] - d[j]) * t * t + (3 * b[j] - a[j] - 3 * c[j] + d[j]) * t * t * t); out.push([f(0), f(1)]) }
  }
  return [...out, at[at.length - 1]]
}
/** A ribbon along a curve, as wide at each place as `wide` says; `f` colors it by where across it (-1 to 1) and how far along (0 to 1). */
const band = (p: Pixels, at: Pt[], wide: (t: number) => number, f: (v: number, t: number) => RGB) => {
  const c = curve(at)
  for (let i = 0; i + 1 < c.length; i++) {
    const t = i / (c.length - 1), [x, y] = c[i], [x1, y1] = c[i + 1], l = Math.hypot(x1 - x, y1 - y) || 1, nx = -(y1 - y) / l, ny = (x1 - x) / l, r = Math.max(0.5, wide(t) / 2)
    for (let k = 0; k < l; k += 0.5) for (let v = -r; v <= r; v += 0.4) p.set(x + ((x1 - x) * k) / l + nx * v, y + ((y1 - y) * k) / l + ny * v, f(v / r, t))
  }
}
/** Something round in cross section along a curve, lit from above whichever way it runs. */
const rope = (p: Pixels, at: Pt[], wide: number, end: number, [hi, f, lo]: Tones) => { const turn = at[at.length - 1][0] < at[0][0] ? 1 : -1; band(p, at, t => wide + (end - wide) * t, v => (v * turn > 0.35 ? hi : v * turn < -0.4 ? lo : f)) }
/** Three tones on something round, lit from above and the left. */
const round = (x: number, y: number, rx: number, ry: number, [hi, f, lo]: Tones) => (u: number, v: number): RGB => { const k = ((u - x) / rx) * 0.5 + ((v - y) / ry) * 0.8; return k < -0.4 ? hi : k > 0.42 ? lo : f }
/** Teeth along a curve, a little uneven: down for `way` 1 and up for -1. */
const teeth = (p: Pixels, at: Pt[], way: number, long: number, gap: number, f: RGB) => { const c = curve(at, 0.5); let far = gap / 2, i = 0; for (let k = 1; k < c.length; k++) { far += Math.hypot(c[k][0] - c[k - 1][0], c[k][1] - c[k - 1][1]); if (far < gap) continue; far = 0; const [x, y] = c[k]; p.poly([[x - gap * 0.42, y], [x + gap * 0.42, y], [x, y + way * (long + (i++ % 3) - 1)]], f) } }
/** Places given from a middle, `e` the way they face and `d` how far they have sunk. */
const from = (cx: number, cy: number, e: number) => (...pts: Pt[]): Pt[] => pts.map(([u, v]) => [cx + e * u, cy + v])
/** Light that lies behind whatever is painted already. */
const behind = (p: Pixels, x: number, y: number, c: RGB) => { if (!p.solid(Math.floor(x), Math.floor(y))) p.set(x, y, c) }

interface Look { skin: RGB; iris: RGB; white: RGB; brow: RGB; lips: RGB; stern?: number }
/** A face from the front, its crown at y and its middle at x. */
const face = (q: Pixels, x: number, y: number, o: Look) => {
  const f = o.stern ?? 0, shade = lit(o.skin, 0.8)
  q.poly([[x - 7, y], [x + 7, y], [x + 7, y + 9], [x + 5, y + 13], [x + 2, y + 16], [x - 2, y + 16], [x - 5, y + 13], [x - 7, y + 9]], u => (u > x + 3 ? shade : o.skin))
  for (const k of [-1, 1]) {
    const l = k < 0 ? x - 5 : x + 2
    q.rect(l, y + 7, 3, 3, o.white); q.rect(k < 0 ? l + 1 : l, y + 7, 2, 3, o.iris); q.rect(k < 0 ? l + 1 : l + 1, y + 8, 1, 2, INK); q.rect(l, y + 6, 3, 1, INK)
    q.line(k < 0 ? l - 1 : l + 3, y + 4, k < 0 ? l + 2 : l, y + 4 + f, o.brow)
  }
  q.rect(x, y + 10, 1, 2, lit(o.skin, 0.68)); q.rect(x - 2, y + 13, 4, 1, o.lips)
}
/** The same one from the side, looking right. */
const profile = (q: Pixels, x: number, y: number, o: Look) => {
  const shade = lit(o.skin, 0.8)
  q.poly([[x - 5, y], [x + 6, y], [x + 6, y + 6], [x + 9, y + 10], [x + 7, y + 11], [x + 7, y + 14], [x + 4, y + 17], [x - 1, y + 16], [x - 5, y + 11]], u => (u < x ? shade : o.skin))
  q.rect(x + 3, y + 7, 3, 3, o.white); q.rect(x + 4, y + 7, 2, 3, o.iris); q.rect(x + 5, y + 8, 1, 2, INK); q.rect(x + 3, y + 6, 3, 1, INK); q.line(x + 2, y + 4, x + 6, y + 4 + (o.stern ?? 0), o.brow); q.rect(x + 4, y + 13, 3, 1, o.lips)
}

/** Thalia in the saddle at x and y: `e` is the way her rapier points, and her hair flies the other way. */
const thalia = (p: Pixels, x: number, y: number, e: number, view: string, step: number) => {
  const side = view === 'side', back = view === 'back', a = (step * Math.PI) / 2, s = legs(step), at = from(x, y, e), P = (u: number, v: number) => at([u, v])[0]
  const mane = tones('#fffbe8', '#e9dfc0', '#b3a482'), skin = tones('#ffe3cb', '#f1c9a8', '#c99078'), bronze = tones('#dcc068', '#94803a', '#544a22'), hide = tones('#7c604a', '#4b3a32', '#2b2226'), coat = tones('#fffdf6', '#e4dccf', '#a9a2ab')
  const locks = (list: [number, number, number, number, number][]) => before(p, q => list.forEach(([u0, v0, u1, v1, wide], i) => {
    const n = 7, pts: Pt[] = []
    for (let k = 0; k <= n; k++) { const t = k / n; pts.push(P(u0 + (u1 - u0) * t, v0 + (v1 - v0) * t + Math.sin(k * 1.5 + i * 2.1 - a) * (0.4 + t * 2.4))) }
    band(q, pts, t => wide * (1 - t ** 2) + 1.2, v => (v * e > 0.4 ? mane[0] : v * e < -0.5 ? mane[2] : mane[1]))
  }))
  const far = () => locks([[0, -31, -30, -37, 5], [-1, -22, -33, -12, 5], [-1, -29, -39, -29, 6], [-1, -25, -38, -20, 6]])
  const sword = () => {
    const hand = P(20, -17 + s), tip = P(48, -29 + s)
    before(p, q => { bar(q, hand, tip, 2.6, hex('#dfe6f0'), 1.2); q.line(...hand, ...tip, WHITE) })
    before(p, q => { limb(q, [P(4, -15), P(12, -13 + s * 0.5), hand], 5.4, round(x + e * 12, y - 15, 10, 4, hide), 4.4); q.ellipse(...hand, 3, 3, skin[1]); bar(q, P(23, -22 + s), P(25, -14 + s), 2.2, GOLD) })
  }
  const head = () => {
    before(p, q => {
      const hy = y - 26
      q.ellipse(x, hy, 7, 7.5, round(x, hy, 7, 8, skin)); if (back) return
      if (side) { q.rect(x + 6, hy, 3, 3, skin[1]); q.rect(x + 3, hy - 1, 2, 4, hex('#3d5a80')); q.rect(x + 2, hy - 2, 4, 1, INK); q.rect(x + 4, hy + 5, 3, 1, hex('#b0524c')); return }
      for (const k of [-1, 1]) { q.rect(x + k * 3 - 1, hy, 2, 3, hex('#3d5a80')); q.rect(x + k * 3 - (k < 0 ? 2 : 1), hy - 1, 3, 1, INK) } q.rect(x - 1, hy + 5, 3, 1, hex('#b0524c'))
    })
    before(p, q => q.poly(back ? at([-8, -20], [-9, -29], [-5, -35], [4, -35], [8, -29], [7, -20], [0, -15]) : side ? at([-7, -19], [-9, -29], [-4, -35], [4, -35], [8, -30], [3, -29], [0, -25], [-2, -19]) : at([-9, -20], [-9, -29], [-4, -35], [4, -35], [8, -29], [7, -23], [5, -29], [-3, -30], [-6, -25], [-6, -19]), round(x, y - 27, 9, 8, mane)))
  }
  if (!back) far()
  if (side) before(p, q => limb(q, [P(-1, -14), P(7, -8), P(13, -4)], 5, hide[2], 4))
  if (back) sword()
  before(p, q => q.poly(at([-6, -18], [6, -18], [7, -12], [5, 0], [-5, 0], [-7, -12]), round(x, y - 9, 8, 10, bronze)))
  before(p, q => { q.rect(x - 6, y - 5, 12, 2, hide[1]); if (!back) q.rect(x - 1, y - 6, 3, 3, GOLD) })
  // Her white coat lies over the saddle, and shows its orange lining.
  before(p, q => { const t = Math.sin(a) * 1; if (side) { q.poly(at([-6, -3], [5, -3], [8, 7], [2, 10], [-5, 8], [-15, 9 + t], [-17, 4 + t]), (u, v) => coat[Math.abs(u * 2 + v) % 7 < 2 ? 2 : Math.abs(u * 2 + v) % 7 < 4 ? 1 : 0]); q.poly(at([-15, 9 + t], [-5, 8], [-8, 12], [-14, 13 + t]), hex('#e07e30')) } else { q.poly(at([-6, -3], [6, -3], [14, 7 + t], [9, 10], [3, 6], [-3, 6], [-9, 10], [-14, 7 - t]), (u, v) => coat[Math.abs(u * 2 + v) % 7 < 2 ? 2 : Math.abs(u * 2 + v) % 7 < 4 ? 1 : 0]); if (!back) for (const k of [-1, 1]) q.poly(at([k * 3, 2], [k * 6, 2], [k * 9, 10], [k * 5, 8]), hex('#e07e30')) } })
  for (const k of side ? [1] : [-1, 1]) before(p, q => { limb(q, side ? at([2, -1], [8, 5], [5, 13]) : at([k * 6, 0], [k * 13, 5], [k * 13, 13]), 5.4, hide[1], 4.6); const [u, v] = side ? P(5, 14) : P(k * 13, 14); q.rect(u - 3, v - 2, side ? 8 : 6, 4, hex('#6b4a34')) })
  if (!side) before(p, q => limb(q, [P(-6, -15), P(-11, -9), P(-5, -3)], 5, hide[1], 4.4))
  before(p, q => { for (const k of side ? [0] : [-1, 1]) q.ellipse(x + k * 7, y - 16, 4.4, 3.6, round(x + k * 7, y - 16, 5, 4, bronze)) })
  before(p, q => q.rect(x - 4, y - 21, 8, 4, bronze[1])); head()
  if (back) { far(); locks([[2, -32, 0, -6, 6], [-3, -32, -12, -4, 6], [-3, -33, -24, -12, 6]]) } else { locks(side ? [[-4, -31, -20, -24, 5], [-4, -24, -17, -13, 5]] : [[-6, -31, -20, -25, 5], [-7, -24, -16, -12, 5]]); sword() }
}

/** The golden fortress the Legion has built on Ghalta's back: a curled deck, a hall with dark windows, and two roofs with turned-up corners. */
const fortress = (p: Pixels, x: number, y: number, wide: number, back: boolean) => {
  const gold = tones('#f6d478', '#c8943a', '#7c5222'), wall = tones('#d09c52', '#9c6a34', '#64401f'), dark = hex('#3a1c20')
  const roof = (cy: number, r: number, tall: number) => before(p, q => { q.poly([[x - r * 0.45, cy - tall], [x + r * 0.45, cy - tall], [x + r * 0.7, cy - tall * 0.4], [x + r + 3, cy - 5], [x + r, cy + 2], [x - r, cy + 2], [x - r - 3, cy - 5], [x - r * 0.7, cy - tall * 0.4]], (u, v) => (v >= cy ? gold[0] : Math.floor(u - x + 60) % 4 === 0 ? gold[2] : v < cy - tall * 0.6 ? gold[0] : u > x + r * 0.4 ? gold[2] : gold[1])) })
  const hall = (top: number, low: number, r: number, n: number) => before(p, q => { q.rect(x - r, top, r * 2, low - top, u => (u > x + r * 0.5 ? wall[2] : u < x - r * 0.6 ? wall[0] : wall[1])); for (let i = 0; i < n; i++) { const u = Math.round(x - r + ((i + 0.5) * r * 2) / n); q.rect(u - 2, top + 3, 4, low - top - 4, dark); q.rect(u - 1, top + 2, 2, 1, dark); if (i % 2 === (back ? 1 : 0)) q.rect(u - 1, top + 5, 2, 2, hex('#ffd070')) } })
  for (const k of [-1, 1]) before(p, q => { bar(q, [x + k * wide * 0.85, y - 4], [x + k * wide * 1.02, y - 19], 2.4, gold[1], 1.6); q.poly([[x + k * wide * 1.02, y - 19], [x + k * (wide * 1.02 - 7), y - 16], [x + k * wide * 0.97, y - 12]], hex('#f3ead2')) })
  hall(y - 17, y - 3, wide * 0.7, 3); roof(y - 17, wide * 0.84, 8); hall(y - 33, y - 24, wide * 0.42, 2); roof(y - 33, wide * 0.55, 9)
  before(p, q => { q.rect(x - 1, y - 47, 2, 6, gold[0]) })
  before(p, q => { q.poly([[x - wide, y - 6], [x + wide, y - 6], [x + wide - 2, y + 2], [x + wide * 0.6, y + 5], [x - wide * 0.6, y + 5], [x - wide + 2, y + 2]], round(x, y, wide, 7, gold)); for (let u = -wide + 5; u < wide - 3; u += 7) { q.ellipse(x + u, y - 1, 2.6, 2.6, gold[2]); q.ellipse(x + u - 0.5, y - 1.5, 1.4, 1.4, gold[0]) } })
}
/** Mavren Fein, small at this distance: a black cloak on the wind, pale armor, and a long red-bladed spear. */
const mavren = (p: Pixels, x: number, y: number, e: number, view: string, step: number) => {
  const w = [0, 1, 0, -1][step % 4], at = from(x, y, e), cloak = tones('#5a5468', '#34303e', '#1e1a26'), mail = tones('#ffffff', '#ded6cc', '#9c94a0')
  const spear = () => before(p, q => { q.line(...at([-15, -14 - w])[0], ...at([13, -23 + w])[0], hex('#8a5f38'), 1); q.poly(at([11, -25 + w], [19, -26 + w], [13, -20 + w]), hex('#d8433a')) })
  before(p, q => q.poly(at([-2, -15], [3, -14], [0, -7], [-7, -4 + w], [-9, -7 + w], [-14, -7 - w], [-12, -12 - w]), round(x - e * 6, y - 11, 7, 6, cloak)))
  for (const [u, k] of [[-3, 1], [3, 0]]) before(p, q => limb(q, at([0, -7], [u, -1]), 3, k ? cloak[1] : hex('#6a3430'), 2.6))
  before(p, q => { q.poly(at([-3, -15], [3, -15], [3, -6], [-3, -6]), view === 'back' ? cloak[1] : mail[1]); if (view !== 'back') { q.rect(x - 1, y - 14, 1, 7, hex('#c8943a')); q.rect(x - 3, y - 8, 6, 1, hex('#b0343a')) } })
  spear(); before(p, q => limb(q, at([2, -13], [6, -19 + w]), 2.6, mail[1]))
  before(p, q => { q.ellipse(x, y - 18, 3.6, 3.6, view === 'back' ? cloak[1] : hex('#f0dfd2')); q.poly(at([-4, -17], [-4, -21], [0, -23], [4, -21], [3, -19], [-2, -19]), cloak[2]); if (view !== 'back') { q.set(x + (view === 'side' ? 2 : 1), y - 18, hex('#c0282c')); if (view !== 'side') q.set(x - 2, y - 18, hex('#c0282c')) } })
}

/** March of the Machine. */
export const MARCH = {
  /** The cathar on the frog, riding at the invaders: the horror of Gitrog deep green and gold under the chin, its mouth thrown open wide enough for a cart, little crooked teeth all around and a purple tongue lashing out of it; and on its neck Thalia with her rapier leveled and that great pale mane streaming behind her. */
  thaliaAndTheGitrogMonster: { w: 144, h: 116, body: 42, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', cx = 72, foot = 113, s = legs(step), d = sink(step) * 2, w = [0, 2, 0, -2][step % 4], gape = [0, 2, 1, 3][step % 4]
    const green = tones('#8a9a48', '#56702e', '#2f4426'), moss = tones('#5f7c40', '#3c582e', '#223622'), gold = tones('#dcc462', '#a89038', '#685c2a'), rust = hex('#c9602c'), maw = hex('#3c1420'), flesh = hex('#8c3444'), tooth = hex('#f5e6b0'), tongue = tones('#c088cc', '#8c4f9c', '#5a2c6a')
    const L = (draw: (q: Pixels) => void) => before(p, draw)
    const skin = (x: number, y: number, rx: number, ry: number, t = green): Fill => { const f = round(x, y, rx, ry, t); return (u, v) => { const i = Math.round(u - x) + 300, j = Math.round(v - y) + 300; return Math.sin(i * 0.23 + 1) + Math.sin(j * 0.31 + i * 0.11) + Math.sin((i - j) * 0.17) > 2.35 ? rust : (i * 7 + j * 13) % 47 === 0 ? t[0] : (i * 5 + j * 11) % 53 === 0 ? t[2] : f(u, v) } }
    const toes = (q: Pixels, x: number, y: number, t: number) => { for (const u of side ? [0, 5, 10] : [-9, -3, 3, 9]) { limb(q, [[x, y - 4], [x + u + (side ? 2 : 0), y - 2]], 5, lit(green[1], t), 4.6); q.rect(x + u + (side ? 3 : -1), y - 2, 3, 2, lit(gold[0], t)) } }
    const eye = (x: number, y: number, r: number, look: number) => L(q => { q.ellipse(x, y, r + 3, r + 3, skin(x, y, r + 3, r + 3)); q.ellipse(x + look, y, r, r, INK); q.ellipse(x + look, y, r - 1, r - 1, round(x, y, r, r, tones('#ffe27a', '#e8a838', '#a8641e'))); q.ellipse(x + look * 2, y, r * 0.42, r * 0.5, INK); q.rect(x + look - 3, y - 4, 2, 2, WHITE); for (const u of [-6, 0, 6]) q.poly([[x + u - 3, y - r + 1], [x + u * 1.3, y - r - 6 + Math.abs(u) * 0.3], [x + u + 3, y - r + 1]], u ? moss[1] : moss[0]); q.poly([[x - r - 2, y - 3], [x - r * 0.6, y - r], [x + r * 0.6, y - r], [x + r + 2, y - 3], [x + r * 0.5, y - r - 3], [x - r * 0.5, y - r - 3]], green[1]) })
    const lash = (at: Pt[]) => L(q => { q.ellipse(...at[0], 4.4, 3.6, tongue[1]); rope(q, at, 6.5, 2, tongue) })
    if (side) {
      const x = 50, y = 66 + d, hx = 84, hy = 64 + d
      L(q => { limb(q, [[x + 32, y + 12], [x + 44 - s * 3, 97], [x + 40 - s * 7, 108]], 15, lit(green[1], 0.62), 9); toes(q, x + 40 - s * 7, foot - (s < 0 ? 3 : 0), 0.64) })
      L(q => { limb(q, [[x - 14, 90], [x - 4 + s * 3, 99], [x - 12 + s * 6, 108]], 14, lit(green[1], 0.6), 8); toes(q, x - 10 + s * 6, foot - (s > 0 ? 3 : 0), 0.64) })
      L(q => { q.poly([[x - 38, y + 24], [x - 42, y + 8], [x - 32, y - 12], [x - 12, y - 24], [x + 14, y - 27], [x + 38, y - 24], [x + 52, y + 4], [x + 40, y + 26], [x + 10, y + 34], [x - 20, y + 33]], (u, v) => (skin(x + 5, y + 4, 46, 34, v - y - 14 + Math.sin(u * 0.3) * 3 > 0 ? gold : moss) as (a: number, b: number) => RGB)(u, v)); for (const [u, v] of [[-39, -2], [-33, -12], [-24, -19], [-14, -24], [-3, -26]] as Pt[]) q.poly([[x + u - 3, y + v + 3], [x + u - 3, y + v - 5], [x + u + 4, y + v + 1]], moss[0]) })
      L(q => { limb(q, [[x - 17 + s * 2, 108], [x - 30 - s, 97]], 9, green[2], 11); toes(q, x - 18 - s * 4, foot - (s < 0 ? 3 : 0), 0.95); q.ellipse(x - 18, 90 + d * 0.5, 20, 15, skin(x - 18, 90, 21, 16)); q.line(x - 32, 98 + d * 0.5, x - 5, 99 + d * 0.5, green[2], 2) })
      // The cave of a mouth: the lower jaw hanging, the dark between, the tongue, and the head thrown back over it.
      L(q => { q.poly([[hx - 10, hy + 2], [hx + 46, hy - 12], [hx + 40, hy + 14], [hx + 32, hy + 26 + gape], [hx - 4, hy + 22]], maw); q.ellipse(hx + 8, hy + 12, 12, 9, flesh); q.ellipse(hx + 6, hy + 11, 7, 6, maw) })
      L(q => { teeth(q, [[hx + 10, hy + 24 + gape * 0.4], [hx + 24, hy + 25 + gape * 0.8], [hx + 38, hy + 20 + gape]], -1, 5, 4, tooth); q.poly([[hx - 20, hy + 4], [hx - 8, hy + 10], [hx + 4, hy + 21], [hx + 20, hy + 25 + gape], [hx + 38, hy + 19 + gape], [hx + 42, hy + 23 + gape], [hx + 34, hy + 33 + gape], [hx + 16, hy + 38 + gape * 0.6], [hx - 6, hy + 35], [hx - 22, hy + 22]], skin(hx + 8, hy + 22, 32, 18, gold)) })
      lash([[hx + 12, hy + 18], [hx + 28, hy + 12 + w], [hx + 40, hy + 20 + w], [hx + 48, hy + 31 - w], [hx + 55, hy + 22 - w]])
      L(q => { teeth(q, [[hx + 2, hy + 4], [hx + 20, hy - 5], [hx + 38, hy - 9], [hx + 47, hy - 10]], 1, 6, 4, tooth); q.poly([[hx - 24, hy + 14], [hx - 24, hy - 12], [hx - 12, hy - 28], [hx + 8, hy - 32], [hx + 26, hy - 28], [hx + 46, hy - 23], [hx + 51, hy - 16], [hx + 49, hy - 8], [hx + 36, hy - 8], [hx + 18, hy - 3], [hx + 3, hy + 6], [hx - 6, hy + 15]], skin(hx + 10, hy - 10, 38, 22)) })
      p.ellipse(hx + 44, hy - 18, 2, 1.6, INK); p.line(hx - 2, hy + 4, hx + 18, hy - 6, gold[1], 2); eye(hx + 12, hy - 26, 8.5, 1)
      L(q => { q.poly([[46, 42 + d], [74, 42 + d], [78, 54 + d], [70, 60 + d], [48, 58 + d]], hex('#6b4a34')); q.line(49, 56 + d, 70, 58 + d, GOLD, 2) }); thalia(p, 62, 46 + d, 1, view, step)
      L(q => { limb(q, [[x + 22, y + 14], [x + 32 + s * 3, 96], [x + 22 + s * 7, 107]], 18, skin(x + 26, 88, 15, 18), 10); toes(q, x + 22 + s * 7, foot - (s > 0 ? 3 : 0), 1) }); return
    }
    const fore = (u: number) => L(q => { const up = s * u > 0 ? 4 : 0; limb(q, [[cx + u * 34, 80 + d], [cx + u * 45, 94 - up], [cx + u * 40, 107 - up]], 17, skin(cx + u * 42, 92, 13, 17), 10); toes(q, cx + u * 42, foot - up, u < 0 ? 1 : 0.86) })
    const haunch = (u: number) => L(q => { const up = s * u < 0 ? 2 : 0; q.ellipse(cx + u * 50, 90 + d * 0.5, 16, 18, skin(cx + u * 50, 90, 16, 18, back ? green : moss)); toes(q, cx + u * 54, foot - up, back ? 0.95 : 0.72) })
    if (back) {
      fore(-1); fore(1); for (const u of [-1, 1]) L(q => { q.ellipse(cx + u * 30, 43 + d, 11, 11, skin(cx + u * 30, 43, 11, 11)); for (const o of [-6, 0, 6]) q.poly([[cx + u * 30 + o - 3, 35 + d], [cx + u * 30 + o * 1.3, 28 + d], [cx + u * 30 + o + 3, 35 + d]], moss[1]) })
    } else for (const u of [-1, 1]) haunch(u)
    L(q => { q.ellipse(cx, 74 + d, 48, 36, skin(cx, 72 + d, 48, 36, moss)); if (back) for (let i = 0; i < 6; i++) q.poly([[cx - 5, 62 + d + i * 8], [cx, 55 + d + i * 8], [cx + 5, 62 + d + i * 8]], i % 2 ? moss[0] : gold[1]) })
    if (back) { thalia(p, cx, 50 + d, 1, view, step); for (const u of [-1, 1]) haunch(u); return }
    fore(-1); fore(1)
    const hy = 72 + d
    L(q => { q.poly([[cx - 40, hy - 4], [cx + 40, hy - 4], [cx + 38, hy + 14], [cx + 27, hy + 29 + gape], [cx + 10, hy + 35 + gape], [cx - 10, hy + 35 + gape], [cx - 27, hy + 29 + gape], [cx - 38, hy + 14]], skin(cx, hy + 14, 40, 24, gold)) })
    L(q => { q.poly([[cx - 35, hy - 2], [cx - 18, hy - 11], [cx, hy - 14], [cx + 18, hy - 11], [cx + 35, hy - 2], [cx + 32, hy + 13], [cx + 20, hy + 24 + gape], [cx, hy + 27 + gape], [cx - 20, hy + 24 + gape], [cx - 32, hy + 13]], maw); q.ellipse(cx, hy + 14 + gape * 0.5, 21, 10, flesh); q.ellipse(cx, hy + 7, 17, 9, maw) })
    teeth(p, [[cx - 32, hy + 11], [cx - 20, hy + 23 + gape], [cx, hy + 27 + gape], [cx + 20, hy + 23 + gape], [cx + 32, hy + 11]], -1, 6, 5, tooth)
    L(q => { teeth(q, [[cx - 35, hy - 1], [cx - 18, hy - 10], [cx, hy - 13], [cx + 18, hy - 10], [cx + 35, hy - 1]], 1, 7, 5, tooth); q.poly([[cx - 43, hy + 4], [cx - 44, hy - 14], [cx - 34, hy - 30], [cx, hy - 32], [cx + 34, hy - 30], [cx + 44, hy - 14], [cx + 43, hy + 4], [cx + 36, hy + 1], [cx + 18, hy - 9], [cx, hy - 12], [cx - 18, hy - 9], [cx - 36, hy + 1]], skin(cx, hy - 14, 44, 20)) })
    for (const u of [-1, 1]) p.ellipse(cx + u * 6, hy - 18, 2.4, 1.7, INK)
    lash([[cx + 2, hy + 18 + gape * 0.5], [cx - 12, hy + 15], [cx - 26, hy + 24 + w], [cx - 40, hy + 30 - w], [cx - 52, hy + 20 + w], [cx - 60, hy + 25 - w]])
    L(q => { q.poly([[cx - 11, 46 + d], [cx + 17, 46 + d], [cx + 20, 56 + d], [cx + 14, 60 + d], [cx - 8, 60 + d], [cx - 14, 56 + d]], hex('#6b4a34')); q.rect(cx - 10, 57 + d, 26, 2, GOLD) }); thalia(p, cx + 3, 47 + d, -1, view, step)
    for (const u of [-1, 1]) eye(cx + u * 31, hy - 27, 8.5, u * -0.8)
  } },

  /** The sharpest player in all Eldraine, out through the portals: blue of skin with a crop of black hair, thin gold spectacles over eyes that shine, a grin with teeth in it, a worn tan coat in tatters that catch the sun, four long wings like splinters of ice, and a great leather gauntlet, wound about with cable, thrust out in front. */
  faerieMastermind: { w: 128, h: 98, body: 46, flies: true, glow: 0.12, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', e = back ? -1 : 1, cx = side ? 62 : 64, s = legs(step), d = sink(step), w = [0, 1.5, 0, -1.5][step % 4], flap = [0, -7, 1, 8][step % 4], at = from(cx, d, e), P = (u: number, v: number) => at([u, v])[0]
    const skin = tones('#9cb8f0', '#6a86cc', '#44589c'), hair = tones('#4a4a72', '#23233c', '#14142a'), tan = tones('#dab684', '#a47c54', '#684a3a'), sun = tones('#ffd27a', '#e09238', '#a05a28'), hide = tones('#86604e', '#533a36', '#30222a'), cord = tones('#8c8494', '#544c5c', '#2e2836'), shine = hex('#c8f6ff')
    // A wing: one long splinter, milk-white along its leading edge and streaked with light.
    const wing = (q: Pixels, x: number, y: number, tx: number, ty: number, wide: number, t: number) => {
      const l = Math.hypot(tx - x, ty - y), u = (tx - x) / l, v = (ty - y) / l, o = u > 0 ? 1 : -1, N = (k: number, j: number): Pt => [x + u * l * k - v * o * j, y + v * l * k + u * o * j]
      q.poly([[x, y], N(0.3, -wide * 0.28), N(0.72, -wide * 0.26), [tx, ty], N(0.8, wide * 0.42), N(0.62, wide * 0.42), N(0.5, wide * 0.62), N(0.2, wide * 0.4)], (a, b) => { const k = ((a - x) * u + (b - y) * v) / l, j = (-(a - x) * v + (b - y) * u) * o, r = Math.abs(j / wide - 0.3 * k); return lit(j < -wide * 0.12 ? hex('#f4fdff') : r < 0.05 ? WHITE : (Math.floor(j * 0.7 + k * 9) + 40) % 4 === 0 ? hex('#7cb4ee') : k > 0.7 ? hex('#d2f0ff') : hex('#a4d4fa'), t) })
    }
    const wings = () => { for (const k of side ? [0] : [-1, 1]) { if (side) { before(p, q => wing(q, cx - 3, 46 + d, 20, 5 + flap * 0.5, 15, 0.78)); before(p, q => wing(q, cx - 4, 50 + d, 4, 68 - flap * 0.5, 15, 0.9)); before(p, q => wing(q, cx - 4, 47 + d, 4, 30 + flap, 20, 1)) } else { before(p, q => wing(q, cx + k * 5, 50 + d, cx + k * 54, 74 - flap * 0.6, 17, 0.9)); before(p, q => wing(q, cx + k * 5, 46 + d, cx + k * 60, 15 + flap, 22, 1)) } } }
    const leg = (a: Pt[], t: number) => before(p, q => { limb(q, a, 8, round(a[1][0], a[1][1], 7, 12, dim(tones('#6c6478', '#484256', '#2c2838'), t)), 6); const [x, y] = a[a.length - 1]; limb(q, [a[1], a[2]], 7, round(x, y - 4, 5, 8, dim(hide, t)), 6); q.poly([[x - 3, y - 2], [x + 4, y - 2], [x + (side ? 7 : 4), y + 5], [x - 3, y + 4]], lit(hide[2], t)) })
    // The coat's skirts, torn by many a narrow escape, with the low sun in their edges.
    const tatters = () => before(p, q => { const pts = side ? at([-3, 58], [5, 62], [0, 70], [-7, 69], [-10, 76 + w], [-15, 70], [-23, 77 - w], [-23, 69], [-34, 70 + w], [-27, 62], [-33, 57 - w], [-20, 54]) : at([-8, 59], [9, 56], [17, 60], [27, 58 + w], [24, 64], [33, 69 - w], [22, 70], [24, 79 + w], [14, 74], [10, 82 - w], [5, 73], [-2, 77 + w], [-5, 72], [-12, 76], [-12, 66]); q.poly(pts, (x, y) => { const k = Math.abs(x - cx) + (y - 58) * 0.7, n = (Math.floor(x * 0.5 + y * 0.35) + 90) % 4; return k > 22 ? sun[n === 0 ? 2 : k > 27 ? 0 : 1] : tan[n === 0 ? 2 : 1] }) })
    const torso = () => {
      before(p, q => { const k = side ? 7 : 10; q.poly(at([-k, 43], [k, 43], [k + 1, 50], [k - 3, 62], [-k + 3, 62], [-k - 1, 50]), round(cx, 52 + d, k + 1, 12, tan)); if (back) { q.rect(cx - 1, 45 + d, 1, 16, tan[2]); for (const u of [-1, 1]) q.line(cx + u * 7, 47 + d, cx + u * 3, 52 + d, tan[2]) } else { const m = side ? cx + 4 : cx; q.poly([[m - 4, 43 + d], [m + 4, 43 + d], [m + 2, 60 + d], [m - 2, 60 + d]], hex('#39466e')); q.poly([[m - 3, 43 + d], [m + 3, 43 + d], [m, 49 + d]], skin[2]) } })
      before(p, q => { q.rect(cx - (side ? 6 : 8), 59 + d, side ? 12 : 16, 3, hide[1]); if (!back) q.rect(cx - 1 + (side ? 3 : 0), 59 + d, 3, 3, GOLD); q.line(...P(7, 45), ...P(-6, 59), hide[1], 2) })
    }
    const gauntlet = (elbow: Pt, fist: Pt) => {
      const shoulder = P(side ? 1 : -9, 47), l = Math.hypot(fist[0] - elbow[0], fist[1] - elbow[1]), u = (fist[0] - elbow[0]) / l, v = (fist[1] - elbow[1]) / l, N = (k: number, j: number): Pt => [elbow[0] + u * k - v * j, elbow[1] + v * k + u * j]
      before(p, q => limb(q, [shoulder, elbow], 8, round((shoulder[0] + elbow[0]) / 2, (shoulder[1] + elbow[1]) / 2, 7, 8, tan), 8))
      // The cable hangs from it in a loop, and its end is lit.
      before(p, q => rope(q, [N(l * 0.55, 5), [N(l * 0.5, 0)[0] + 5, 78 + w], [N(l * 0.5, 0)[0] + 15, 83 - w], [N(l * 0.5, 0)[0] + 20, 76 + w]], 3, 2.4, cord))
      before(p, q => { bar(q, N(-3, 0), N(l, 0), 9, (x, y) => { const j = -(x - elbow[0]) * v + (y - elbow[1]) * u; return j * (u > 0 ? 1 : -1) < -2 ? hide[0] : j * (u > 0 ? 1 : -1) > 2 ? hide[2] : hide[1] }, 14); for (const k of [0.05, 0.28]) bar(q, N(l * k, -5.5), N(l * k, 5.5), 1.8, tan[1]) })
      for (const k of [0.5, 0.68, 0.86]) before(p, q => rope(q, [N(l * k - 2, -7.5), N(l * k + 1, 0), N(l * k + 3, 7.5)], 3.4, 3.4, cord))
      before(p, q => { bar(q, N(l, 0), N(l + 5, 0), 12, hide[2], 11); bar(q, N(l + 4, 0), N(l + 6, 0), 8, skin[1], 7) })
    }
    const look: Look = { skin: skin[1], iris: hex('#8ceaff'), white: WHITE, brow: hair[1], lips: hex('#2c3468'), stern: 2 }
    const ear = (k: number) => before(p, q => { q.poly([[cx + k * 6, 31 + d], [cx + k * 14, 23 + d], [cx + k * 7, 37 + d]], skin[1]); q.line(cx + k * 12, 25 + d, cx + k * 8, 32 + d, hex('#d0707c')) })
    const crop = (pts: Pt[]) => before(p, q => q.poly(at(...pts), round(cx, 22 + d, 10, 8, hair)))
    const free = (a: Pt[], t = 1) => before(p, q => { limb(q, a, 7, round(a[1][0], a[1][1], 6, 9, dim(tan, t)), 6); const [x, y] = a[2]; q.ellipse(x, y + 1, 3.2, 3.2, lit(skin[1], t)); bar(q, [x - 4, y + 4], [x + 4, y + 4], 2.4, lit(tan[2], t)) })
    if (side) {
      wings(); free([P(2, 48), P(9, 56), P(15, 50 - w)], 0.72); leg([P(-1, 61), P(-4 - s, 73), P(-14 - s * 2, 84)], 0.72); tatters(); leg([P(1, 61), P(4 + s, 74), P(-4 + s * 3, 90)], 1); torso()
      before(p, q => { q.rect(cx - 1, 39 + d, 7, 6, skin[2]); q.poly(at([-7, 41], [3, 42], [8, 47], [-6, 47]), tan[0]) })
      before(p, q => { profile(q, cx + 2, 24 + d, look); q.rect(cx + 6, 37 + d, 4, 2, WHITE) }); before(p, q => { q.poly([[cx - 3, 31 + d], [cx - 12, 24 + d], [cx - 3, 37 + d]], skin[1]); q.line(cx - 9, 27 + d, cx - 4, 33 + d, hex('#d0707c')) })
      crop([[-4, 32], [-7, 27], [-9, 20], [-6, 20], [-4, 15], [-1, 18], [3, 13], [5, 17], [11, 15], [10, 19], [11, 23], [5, 25], [2, 26], [0, 31]])
      p.line(cx - 2, 31 + d, cx + 4, 31 + d, GOLD); for (const [u, v, a, b] of [[4, 30, 9, 30], [4, 35, 9, 35], [4, 30, 4, 35], [9, 30, 9, 35]]) p.line(cx + u, v + d, cx + a, b + d, GOLD)
      gauntlet(P(11, 56), P(30, 53 + w)); return
    }
    if (!back) wings()
    if (back) gauntlet(P(-15, 54), P(-27, 65 + w))
    tatters(); leg([P(-4, 61), P(-6, 74 - s), P(-3, 88 - (s > 0 ? 4 : 0))], 1); leg([P(4, 61), P(7, 74 + s), P(8, 90 - (s < 0 ? 4 : 0))], 0.84); torso()
    free([P(10, 47), P(17, 55), P(21, 48 - w)], 0.9)
    if (back) wings()
    before(p, q => { q.rect(cx - 3, 39 + d, 6, 5, skin[2]); q.poly(back ? at([-8, 41], [8, 41], [9, 47], [0, 49], [-9, 47]) : at([-8, 40], [-3, 43], [0, 48], [3, 43], [8, 40], [9, 47], [3, 50], [0, 48], [-3, 50], [-9, 47]), tan[0]) })
    ear(-1); ear(1)
    if (back) { before(p, q => q.ellipse(cx, 31 + d, 8, 10, skin[1])); crop([[-8, 33], [-10, 27], [-8, 19], [-3, 15], [1, 17], [5, 14], [9, 20], [10, 27], [8, 33], [4, 36], [-4, 36]]); return }
    before(p, q => { face(q, cx, 25 + d, look); q.rect(cx - 3, 38 + d, 6, 2, look.lips); q.rect(cx - 2, 38 + d, 4, 1, WHITE); q.set(cx + 3, 37 + d, look.lips) })
    crop([[-8, 32], [-10, 25], [-8, 18], [-5, 19], [-3, 14], [0, 17], [4, 13], [6, 17], [9, 18], [10, 25], [8, 32], [7, 27], [3, 25], [-3, 26], [-7, 27]])
    for (const k of [-1, 1]) { const x = k < 0 ? cx - 7 : cx + 1; p.rect(x, 30 + d, 6, 1, GOLD); p.rect(x, 36 + d, 6, 1, GOLD); p.rect(x, 30 + d, 1, 7, GOLD); p.rect(x + 5, 30 + d, 1, 7, GOLD); p.rect(x + 1, 32 + d, 4, 4, skin[0]); p.rect(x + 1, 31 + d, 4, 1, hair[1]); p.rect(x + 1, 32 + d, 4, 2, shine); p.rect(k < 0 ? x + 3 : x + 2, 32 + d, 1, 2, hex('#2c3c8c')) } p.rect(cx - 1, 32 + d, 2, 1, GOLD)
    gauntlet(P(-15, 54), P(-27, 65 + w))
  }, spark(p, view, step) {
    const d = sink(step), c = hex('#c8f6ff'); if (view === 'side') { p.rect(69, 32 + d, 3, 2, c); p.set(72, 31 + d, WHITE) }
  } },

  /** A shark that swims the air: chrome plates ring behind ring down its back and poison green beneath, blunt nose up and jaws agape, stalks with blue lights behind the gills, scythes for fins, and along its belly two rows of black ribbed seeds, ready to let go. */
  chromeHostSeedshark: { w: 144, h: 90, body: 43, flies: true, glow: 0.06, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = 72, d = sink(step), w = [0, 3, 0, -3][step % 4], flap = [0, -4, 0, 5][step % 4], gape = [0, 1, 3, 1][step % 4]
    const chrome = tones('#f0f4ff', '#9aa4c4', '#585e82'), plum = hex('#4c4568'), green = tones('#58a070', '#2f6a58', '#1c403e'), seed = tones('#6a7482', '#333a48', '#181c28'), gum = hex('#7c1e34'), maw = hex('#2c0e1e')
    // Ring behind ring: each bright in front and dark where the next one covers it.
    const plates = (k: number, v: number): RGB => (v > 0.42 ? (k % 5 < 1 ? green[2] : v > 0.75 ? green[1] : green[0]) : k % 5 < 1 ? plum : v < -0.62 ? chrome[1] : v < -0.15 ? chrome[0] : v < 0.15 ? chrome[1] : chrome[2])
    const fin = (pts: Pt[], t = 1) => before(p, q => { const [a, b] = [pts[0], pts[2]], n = Math.hypot(b[0] - a[0], b[1] - a[1]); q.poly(pts, (x, y) => { const k = Math.hypot(x - a[0], y - a[1]) / n; return lit(Math.floor(k * 14) % 3 === 0 ? plum : k > 0.72 ? green[0] : k > 0.45 ? chrome[2] : chrome[1], t) }); q.line(...pts[0], ...pts[1], lit(chrome[0], t)); q.line(...pts[1], ...pts[2], lit(chrome[0], t)) })
    const pod = (x: number, y: number, a: number, r: number) => before(p, q => { const u = Math.sin(a), v = Math.cos(a); for (let i = 0; i <= r * 2; i++) { const t = i / (r * 2), k = Math.sin(0.5 + t * 2.5) * r * 0.42; q.ellipse(x + u * i, y + v * i, k + 0.6, k * 0.7 + 0.6, i % 3 === 0 ? seed[0] : i % 3 === 1 ? seed[1] : seed[2]) } q.rect(x + u * r * 2 - 1, y + v * r * 2, 2, 1, green[0]) })
    const stalks = (x: number, y: number, k: number, up: number) => before(p, q => { for (const [a, b] of [[10, 9], [13, 4], [8, 13]]) { const t: Pt = [x + k * a, y - up * b + w * 0.4]; rope(q, [[x, y], [x + k * a * 0.8, y - up * b * 0.2], t], 2.4, 1.6, [plum, plum, INK]); q.ellipse(...t, 2, 2, hex('#4cc4f4')); q.set(t[0] - 1, t[1] - 1, WHITE) } })
    if (side) {
      const spine: Pt[] = [[20, 48 - w * 0.5], [36, 48], [62, 43 + d], [88, 36 + d], [110, 26 + d]]
      fin([[86, 44 + d], [104, 64 + d - flap], [110, 78 + d - flap], [96, 70 + d - flap], [78, 52 + d]], 0.66)
      for (const [i, x] of [44, 56, 68, 80].entries()) pod(x + 4, 58 + d - i, -0.5, 8)
      // The tail: a tall crescent that swings.
      before(p, q => { const x = 22 + w * 0.3, f = (u: number, v: number): RGB => (Math.hypot(u - x, v - 48) % 5 < 1.4 ? plum : v > 52 ? green[1] : chrome[2]); q.poly([[x + 4, 45 - w * 0.5], [x - 6, 32], [x - 14 + w * 0.7, 12], [x - 15 + w * 0.7, 30], [x - 9, 48 - w * 0.5], [x - 13 + w, 64], [x - 8 + w, 82], [x - 2, 64], [x + 5, 52 - w * 0.5]], f); q.line(x + 2, 44, x - 6, 32, chrome[0]); q.line(x - 6, 32, x - 14 + w * 0.7, 12, chrome[0]) })
      fin([[40, 42], [33, 32], [28, 30], [30, 38], [32, 45]]); fin([[43, 53], [36, 61], [31, 62], [33, 54]], 0.8)
      fin([[78, 30 + d], [66, 12 + d], [56, 6 + d], [58, 20 + d], [55, 36 + d]])
      before(p, q => band(q, spine, t => 7 + 27 * Math.sin(Math.min(1, t * 1.15) * 1.6), (v, t) => plates(Math.floor(t * 96), v)))
      // The head, thrown back; what is between the jaws is best not looked into.
      before(p, q => { q.poly([[96, 42 + d], [106, 26 + d], [126, 18 + d], [129, 30 + d + gape], [120, 42 + d + gape], [106, 48 + d]], gum); q.poly([[101, 41 + d], [108, 29 + d], [122, 24 + d], [122, 34 + d + gape], [112, 42 + d + gape]], maw) })
      before(p, q => { teeth(q, [[109, 47 + d + gape], [119, 42 + d + gape], [127, 32 + d + gape]], -1, 5, 3.4, WHITE); q.poly([[88, 46 + d], [102, 47 + d], [114, 44 + d + gape], [122, 36 + d + gape], [127, 30 + d + gape], [131, 32 + d + gape], [127, 43 + d + gape], [117, 53 + d + gape], [103, 57 + d], [90, 55 + d]], (x, y) => (x * 0.4 + y > 96 + d ? green[1] : x * 0.5 + y > 97 + d ? green[0] : chrome[2])) })
      before(p, q => { teeth(q, [[107, 32 + d], [113, 26 + d], [122, 21 + d], [131, 18 + d]], 1, 5, 3.4, WHITE); q.poly([[90, 20 + d], [102, 13 + d], [118, 8 + d], [132, 7 + d], [138, 10 + d], [138, 15 + d], [130, 20 + d], [118, 24 + d], [110, 30 + d], [105, 42 + d], [96, 47 + d], [88, 40 + d]], (x, y) => { const k = y + (x - 90) * 0.34 - d; return k < 24 ? chrome[1] : k < 30 ? chrome[0] : k < 35 ? chrome[1] : chrome[2] }) })
      for (const x of [92, 96, 100]) p.line(x, 33 + d, x - 2, 43 + d, plum); p.ellipse(117, 17 + d, 2.6, 2.4, INK); p.set(116, 15 + d, WHITE); p.rect(133, 12 + d, 2, 1, plum)
      stalks(97, 23 + d, -1, 1); stalks(103, 52 + d, -1, -0.9)
      for (const [i, x] of [40, 51, 62, 73].entries()) pod(x + 8, 61 + d - i * 1.2, -0.55, 8 + (i === 1 ? 1 : 0)); pod(86, 66, -0.4, 10)
      fin([[90, 48 + d], [76, 62 + d + flap], [58, 76 + d + flap], [62, 62 + d + flap], [72, 48 + d]]); return
    }
    const wings = () => { for (const k of [-1, 1]) fin([[cx + k * 15, 40 + d], [cx + k * 42, 45 + d + flap], [cx + k * 66, 66 + d + flap * 1.6], [cx + k * 44, 61 + d + flap], [cx + k * 15, 57 + d]], k < 0 ? 1 : 0.86) }
    const seeds = (t: number) => { for (const [u, r] of t ? [[-15, 9], [15, 9], [-5, 10], [5, 10]] : [[-20, 8], [20, 8], [-10, 9], [10, 9]]) pod(cx + u, (t ? 68 : 63), u * 0.012 + w * 0.03, r) }
    const dorsal = () => fin([[cx - 5, 24 + d], [cx - 2, 8 + d], [cx, 3 + d], [cx + 2, 8 + d], [cx + 5, 24 + d]])
    const tail = (x: number) => before(p, q => { const f = (_: number, v: number): RGB => (Math.floor(Math.abs(v - 46)) % 5 === 0 ? plum : v > 56 ? green[1] : v < 30 ? chrome[0] : chrome[1]); q.poly([[x - 4, 46], [x - 3 + w * 0.5, 28], [x + w, 12], [x + 3 + w * 0.5, 28], [x + 4, 46], [x + 3 + w * 0.4, 64], [x + w * 0.7, 80], [x - 3 + w * 0.4, 64]], f) })
    if (!back) {
      dorsal(); wings(); seeds(0)
      before(p, q => q.ellipse(cx, 44 + d, 22, 23, (x, y) => plates(Math.floor(Math.hypot(x - cx, y - 44 - d)), (y - 46 - d) / 23)))
      seeds(1); stalks(cx - 18, 42 + d, -1, 1); stalks(cx + 18, 42 + d, 1, 1); stalks(cx - 16, 56 + d, -1, -0.5); stalks(cx + 16, 56 + d, 1, -0.5)
      before(p, q => q.poly([[cx - 19, 42 + d], [cx + 19, 42 + d], [cx + 18, 56 + d + gape], [cx + 10, 66 + d + gape], [cx - 10, 66 + d + gape], [cx - 18, 56 + d + gape]], (_, y) => (y > 61 + d + gape ? green[1] : green[0])))
      before(p, q => { q.ellipse(cx, 48 + d + gape * 0.5, 15, 14 + gape * 0.5, gum); q.ellipse(cx, 47 + d + gape * 0.5, 10, 10, maw) })
      teeth(p, [[cx - 13, 54 + d + gape], [cx - 7, 60 + d + gape], [cx, 62 + d + gape], [cx + 7, 60 + d + gape], [cx + 13, 54 + d + gape]], -1, 6, 4, WHITE)
      before(p, q => { teeth(q, [[cx - 14, 42 + d], [cx - 7, 36 + d], [cx, 35 + d], [cx + 7, 36 + d], [cx + 14, 42 + d]], 1, 6, 4, WHITE); q.poly([[cx - 20, 46 + d], [cx - 19, 30 + d], [cx - 12, 18 + d], [cx - 5, 12 + d], [cx + 5, 12 + d], [cx + 12, 18 + d], [cx + 19, 30 + d], [cx + 20, 46 + d], [cx + 14, 42 + d], [cx + 7, 36 + d], [cx, 34 + d], [cx - 7, 36 + d], [cx - 14, 42 + d]], (x, y) => { const k = (x - cx) * 0.6 + (y - 24 - d); return k < -9 ? chrome[0] : k < 3 ? chrome[1] : chrome[2] }) })
      p.poly([[cx - 4, 14 + d], [cx + 3, 14 + d], [cx, 33 + d], [cx - 2, 33 + d]], chrome[0]); for (const k of [-1, 1]) { p.ellipse(cx + k * 13, 29 + d, 2.8, 2.6, INK); p.set(cx + k * 13 - 1, 28 + d, WHITE); p.rect(cx + k * 5 - 0.5, 18 + d, 1, 2, plum); p.line(cx + k * 16 - 0.5, 25 + d, cx + k * 10 - 0.5, 25 + d + 1, plum) }
      return
    }
    for (const k of [-1, 1]) stalks(cx + k * 17, 36 + d, k, 1)
    wings(); seeds(0); before(p, q => q.ellipse(cx, 42 + d, 21, 22, (x, y) => plates(Math.floor(Math.hypot((x - cx) * 1.05, y - 42 - d)), (y - 42 - d) / 22))); seeds(1)
    dorsal(); before(p, q => q.ellipse(cx, 46 + d, 11, 11, (x, y) => plates(Math.floor(Math.hypot(x - cx, y - 46 - d)) + 2, (y - 46 - d) / 11))); tail(cx)
  } },

  /** The mathematician and the dryad, one sum between them: Zimone with her puff of curls, gold band and round spectacles, in a dress of white and blue points seamed with gold; Dina a head taller behind her, green, all leaves and berries; and between their hands a globe of blue lines, out of which vine and light go braided all around the two. */
  zimoneAndDina: { w: 128, h: 106, body: 45, glow: 0.12, paint(p, view, step) {
    const s = legs(step), d = sink(step), d2 = sink(step + 1), side = view === 'side', back = view === 'back', e = back ? -1 : 1, foot = 102, w = [0, 1.5, 0, -1.5][step % 4]
    const zx = side ? 75 : 64 - e * 19, dx = side ? 43 : 64 + e * 17, Z = from(zx, d, e), D = from(dx, d2, e), one = (f: (...a: Pt[]) => Pt[], u: number, v: number) => f([u, v])[0]
    const brown = tones('#b57c54', '#93603f', '#6c4230'), curl = tones('#8a5c48', '#4c3030', '#2c1c22'), blue = tones('#6fb4ec', '#3a7cc4', '#244e8c'), snow = tones('#ffffff', '#dfe8f2', '#a8b4cc')
    const moss = tones('#9cc468', '#6c9648', '#466a38'), leafs = tones('#7cb04c', '#3c7038', '#1e3c26'), robe = tones('#5c7a52', '#38563e', '#22362c'), berry = hex('#f0502a')
    const zl: Look = { skin: brown[1], iris: hex('#3a2a24'), white: WHITE, brow: curl[2], lips: hex('#b0584e') }, dl: Look = { skin: moss[1], iris: hex('#ff8a2c'), white: hex('#ffd84a'), brow: leafs[2], lips: hex('#7c3438') }
    const leaf = (q: Pixels, [x, y]: Pt, a: number, r: number, f: RGB) => { const u = Math.cos(a * 0.01745), v = -Math.sin(a * 0.01745); q.poly([[x, y], [x + u * r * 0.5 - v * r * 0.34, y + v * r * 0.5 + u * r * 0.34], [x + u * r, y + v * r], [x + u * r * 0.5 + v * r * 0.34, y + v * r * 0.5 - u * r * 0.34]], f); q.line(x + u, y + v, x + u * r * 0.7, y + v * r * 0.7, lit(f, 1.2)) }
    const leaves = (list: [number, number, number, number][]) => list.forEach(([u, v, a, r], i) => before(p, q => leaf(q, one(D, u, v), e < 0 ? 180 - a : a, r, leafs[[1, 0, 1][i % 3]])))
    const berries = (...a: Pt[]) => a.forEach(([u, v]) => before(p, q => { const [x, y] = one(D, u, v); q.rect(Math.round(x) - 1, Math.round(y) - 1, 3, 3, berry); q.set(Math.round(x) - 1, Math.round(y) - 1, hex('#ffc08a')) }))
    const arm = (a: Pt[], t: Tones, hand: RGB) => before(p, q => { limb(q, a, 6, round(a[1][0], a[1][1], 6, 8, t), 4.6); const [x, y] = a[a.length - 1]; q.ellipse(x, y, 2.8, 2.8, hand); for (const k of [-1, 1]) q.line(x + k, y, x + k * 2, y - 4, hand) })
    const shoe = (x: number, lift: number, f: RGB) => before(p, q => { q.rect(x - 3, foot - 6 - lift, side ? 9 : 6, 7, f); q.rect(x - 3, foot - 6 - lift, side ? 7 : 6, 1, lit(f, 1.3)) })
    const curlsAt = (x: number, y: number, rx: number, ry: number) => before(p, q => { for (let i = 0; i < 15; i++) { const a = (i / 15) * 6.283; q.ellipse(x + Math.cos(a) * (rx - 2), y + Math.sin(a) * (ry - 2) + (i % 2), 3.2, 3.2, Math.sin(a) < -0.3 ? curl[1] : curl[2]) } q.ellipse(x, y, rx - 1, ry - 1, curl[1]); for (let v = -ry + 2; v < ry - 1; v += 4) for (let u = -rx + 2; u < rx - 2; u += 5) { const a = x + u + ((v + 40) % 8 < 4 ? 2 : 0), b = y + v; if ((u / rx) ** 2 + (v / ry) ** 2 < 0.85) { q.rect(a, b, 2, 1, v < ry * 0.2 ? curl[0] : curl[2]); q.set(a + 2, b + 1, curl[2]) } } })

    const dina = () => {
      const k = side ? 9 : 12
      if (!back) before(p, q => { for (const [u, v, a, b] of side ? [[-5, 24, -13, 62], [-7, 22, -18, 48]] : [[-6, 24, -13, 56], [7, 24, 15, 64], [8, 20, 21, 48]]) { const c = curve(D([u, v], [(u * 2 + a) / 3 + Math.sign(a) * 3, (v + b) / 2], [a + w, b])); limb(q, c, 5, leafs[2], 2); c.forEach((m, i) => { if (i % 5 === 0) leaf(q, m, i % 10 ? 235 : 305, 6, i % 3 ? leafs[1] : leafs[0]) }) } })
      for (const u of [-1, 1]) shoe(dx + (side ? u * s * 4 : u * 5), u * s > 0 ? 3 : 0, hex('#4c4434'))
      before(p, q => { q.poly([...D([-6, 55], [6, 55], [k, 80]), [dx + e * (k + 2) + w, foot - 4], [dx + e * k * 0.3 + w, foot - 1], [dx - e * k * 0.3 + w, foot - 5], [dx - e * (k + 2) + w, foot - 2], ...D([-k, 80])], (x, y) => ((x * 1.2 + Math.sin(y * 0.14) * 2 + 200) % 8 < 2 ? robe[2] : x < dx - k * 0.4 ? robe[0] : robe[1])); for (let i = 0; i < 4; i++) leaf(q, one(D, -6 + i * 4, 56), 262 + i * 6, 10, i % 2 ? leafs[1] : leafs[0]) })
      before(p, q => { const r = side ? 6 : 8; q.poly(D([-r, 40], [r, 40], [r + 1, 46], [r - 2, 58], [-r + 2, 58], [-r - 1, 46]), round(dx, 48, 9, 12, robe)); if (!back) { q.poly(D([-3, 40], [3, 40], [0, 46]), moss[1]); q.line(...one(D, 0, 46), ...one(D, 0, 56), leafs[0]) } })
      before(p, q => q.rect(dx - 2, 35 + d2, 5, 7, moss[2]))
      if (side) before(p, q => profile(q, dx + 1, 20 + d2, dl)); else if (!back) before(p, q => { face(q, dx, 20 + d2, dl); for (const k of [-3, 2]) q.set(dx + k, 32 + d2, dl.lips) })
      if (back) before(p, q => { q.poly(D([-9, 18], [9, 18], [12, 34], [10, 50], [5, 60 + w], [0, 64], [-7, 58 - w], [-11, 46], [-11, 32]), leafs[2]); for (let r = 0; r < 7; r++) for (let u = -2; u <= 2; u++) leaf(q, one(D, u * 4.4 + (r % 2 ? 2 : 0), 20 + r * 6), 270 + u * 14, 8, (r * 2 + u + 9) % 3 ? leafs[1] : leafs[0]) })
      before(p, q => q.poly(D(...(side ? [[-8, 34], [-9, 20], [-4, 11], [4, 11], [9, 17], [9, 22], [3, 24], [0, 32]] : back ? [[-9, 26], [-10, 17], [-5, 10], [5, 10], [10, 17], [9, 26]] : [[-9, 32], [-10, 20], [-6, 11], [0, 9], [6, 11], [10, 20], [9, 32], [7, 24], [2, 22], [-7, 25]]) as Pt[]), leafs[2]))
      leaves(side ? [[-6, 30, 255, 9], [-3, 26, 265, 9], [2, 21, 285, 7], [7, 19, 310, 7], [-8, 23, 215, 9], [-8, 17, 170, 8], [-5, 13, 130, 8], [0, 11, 80, 8], [4, 13, 35, 9], [-1, 17, 330, 9], [-6, 19, 235, 8]] : [[-8, 24, 255, 10], [8, 24, 285, 10], [-5, 20, 240, 8], [5, 20, 300, 8], [-1, 19, 262, 6], [-8, 16, 195, 9], [8, 16, 345, 9], [-6, 13, 150, 8], [6, 13, 30, 8], [-3, 12, 110, 8], [2, 12, 75, 8], [0, 15, 320, 8], [-3, 16, 215, 7]])
      berries(...(side ? [[-5, 14], [3, 15], [-9, 27], [-12, 42]] : back ? [[-5, 14], [5, 16], [-4, 30], [5, 38], [-2, 48]] : [[-5, 14], [5, 13], [11, 28], [14, 46], [-10, 30]]) as Pt[])
    }
    const zimone = () => {
      const k = side ? 15 : 19
      for (const u of [-1, 1]) shoe(zx + (side ? u * s * 4 : u * 5), u * s > 0 ? 3 : 0, hex('#34466e'))
      // White points over blue pleats, with a gold seam along each.
      before(p, q => {
        const top = 64 + d, low = foot - 5, X = (t: number, y: number) => { const r = (y - top) / (low - top); return zx - 7 + 14 * t + (2 * t - 1) * (k - 7) * (0.25 * r + 0.75 * Math.sqrt(r)) + w * r }
        for (let y = top; y < low + 2; y++) for (let x = Math.floor(X(0, y)); x < X(1, y); x++) { const t = (x - X(0, y)) / (X(1, y) - X(0, y)), n = t * 6, i = Math.floor(n), m = Math.abs(n - i - 0.5) * 2, r = (y - top) / (low - top), tip = 0.62 - m * 0.34; if (y >= low && m < 0.4) continue; q.set(x, y, r < tip - 0.05 ? snow[t > 0.72 ? 2 : i % 2 ? 1 : 0] : r < tip + 0.04 ? GOLD : m > 0.86 ? blue[2] : blue[i % 2 ? 1 : t < 0.5 ? 0 : 1]) }
      })
      before(p, q => { const r = side ? 6 : 8; q.poly(Z([-r, 49], [r, 49], [r + 1, 54], [r - 2, 65], [-r + 2, 65], [-r - 1, 54]), round(zx, 56, 9, 10, blue)); if (!back) { const m = side ? zx + 3 : zx; q.poly([[m - 4, 52 + d], [m + 3, 52 + d], [m + 3, 64 + d], [m - 3, 64 + d]], snow[0]); q.rect(m - 1, 53 + d, 2, 4, GOLD) } q.rect(zx - (side ? 5 : 7), 63 + d, side ? 10 : 14, 2, GOLD) })
      before(p, q => { q.rect(zx - 2, 45 + d, 5, 5, brown[2]); q.poly(Z([-7, 48], [7, 48], [9, 54], [0, 52], [-9, 54]), blue[0]) })
      if (side) curlsAt(zx - 7, 28 + d, 14, 13); else if (!back) { curlsAt(...one(Z, -2, 25), 17, 13) }
      if (back) { arm([one(Z, 7, 52), one(Z, 11, 59), one(Z, 9, 62)], blue, brown[1]); curlsAt(zx, 30 + d, 16, 16); before(p, q => q.line(zx - 8, 18 + d, zx + 8, 18 + d, GOLD)); return }
      if (side) {
        before(p, q => profile(q, zx + 1, 30 + d, zl))
        before(p, q => { q.poly(Z([-5, 44], [-7, 32], [-3, 26], [6, 25], [9, 30], [7, 33], [1, 34], [0, 42]), curl[1]); q.line(...one(Z, -2, 27), ...one(Z, 7, 31), GOLD, 2) })
        before(p, q => { q.ellipse(zx + 6, 38.5 + d, 3.8, 4, GOLD); q.ellipse(zx + 6, 38.5 + d, 2.6, 2.8, hex('#c4ecfa')); q.line(zx - 1, 37 + d, zx + 3, 37 + d, GOLD) }); p.rect(zx + 5, 37 + d, 3, 1, brown[2]); p.rect(zx + 6, 38 + d, 2, 3, hex('#3a2a24')); return
      }
      before(p, q => face(q, zx, 30 + d, zl))
      before(p, q => { q.poly(Z([-8, 40], [-10, 31], [-6, 25], [5, 25], [10, 31], [8, 40], [7, 35], [3, 32], [-3, 32], [-7, 35]), curl[1]); for (const u of [-6, -2, 2, 6]) q.line(zx + u, 32 + d, zx + u * 0.6, 25 + d, GOLD); q.line(zx - 7, 32 + d, zx, 28 + d, GOLD); q.line(zx, 28 + d, zx + 7, 32 + d, GOLD) })
      for (const u of [-1, 1]) { const x = zx + u * 4 - 0.5, y = 38.5 + d; before(p, q => { q.ellipse(x, y, 4, 4, GOLD); q.ellipse(x, y, 3, 3, hex('#c4ecfa')) }); p.rect(x - 2, y - 2, 4, 1, brown[2]); p.rect(x - 1, y - 1, 3, 3, hex('#3a2a24')); p.set(x - 1, y - 1, WHITE) } p.rect(zx - 1, 37 + d, 2, 1, GOLD)
    }
    const near = back ? 0.9 : 1, sleeve = dim(blue, near), bark = dim(robe, near)
    if (side) {
      arm([one(D, 3, 45), one(D, 24, 50), [96, 46 + w]], dim(robe, 0.75), moss[1]); dina(); arm([one(Z, 3, 53), one(Z, 12, 60), [98, 68 - w]], dim(blue, 0.75), brown[2]); zimone(); arm([one(Z, -1, 54), one(Z, 6, 64), [95, 71 - w]], sleeve, brown[1]); return
    }
    const reach = () => { arm([one(Z, 8, 53), one(Z, 9, 64), [64 - e * 9, 72 - w]], sleeve, brown[1]); arm([one(D, -8, 45), one(D, -9, 51), [64 + e * 8, 45 + w]], bark, moss[1]) }
    if (back) { reach(); zimone(); dina(); arm([one(D, 8, 45), one(D, 17, 54), one(D, 23, 50 - w)], bark, moss[1]); return }
    dina(); arm([one(D, 8, 45), one(D, 17, 54), one(D, 23, 50 - w)], bark, moss[1]); zimone(); arm([one(Z, -8, 53), one(Z, -15, 58), one(Z, -9, 49 + w)], sleeve, brown[1]); reach()
  }, spark(p, view, step) {
    const side = view === 'side', back = view === 'back', x = side ? 106 : 64, y = side ? 57 : 58, r = 12, put = (a: number, b: number, c: RGB) => (back ? behind(p, a, b, c) : p.set(a, b, c)), line = hex('#8cecff'), mid = hex('#3fa8e8'), deep = hex('#2466b4'), vine = hex('#9cd83c'), shade = hex('#5c9a2c')
    const a0 = step * 0.39
    for (let v = -r; v <= r; v++) for (let u = -r; u <= r; u++) { const k = Math.hypot(u, v) / r; if (k > 1) continue; if (k > 0.9) put(x + u, y + v, line); else if (k < 0.3) put(x + u, y + v, k < 0.17 ? WHITE : hex('#c8f8ff')); else put(x + u, y + v, (u + v * 2 + 90) % 5 === 0 ? mid : deep) }
    const seg = (a: Pt, b: Pt, c: RGB) => { const n = Math.ceil(Math.hypot(b[0] - a[0], b[1] - a[1])) + 1; for (let i = 0; i <= n; i++) put(Math.round(a[0] + ((b[0] - a[0]) * i) / n), Math.round(a[1] + ((b[1] - a[1]) * i) / n), c) }
    const o = Array.from({ length: 6 }, (_, i) => [x + Math.cos(a0 + i * 1.047) * (r - 1), y + Math.sin(a0 + i * 1.047) * (r - 1)] as Pt); o.forEach((a, i) => { seg(a, o[(i + 2) % 6], line) }); put(x, y, WHITE); put(x - 1, y, WHITE); put(x, y - 1, WHITE)
    // The braid: a ring with corners, green and blue about each other, behind the two and turning as they go.
    const n = 560, rx = 55, ry = 44
    for (const which of [0, 1, 2]) for (let i = 0; i < n; i++) {
      const t = (i / n) * Math.PI * 2, six = ((t - a0 * 0.35) * 6) / (Math.PI * 2), c = 1 - 0.07 * (1 - Math.abs((((six % 1) + 1) % 1) - 0.5) * 2), q = Math.sin(t * 13 + step * 1.57 + (which === 0 ? 0 : Math.PI)) * 2.6, u = 64 + Math.cos(t) * (rx * c + q), v = 55 + Math.sin(t) * (ry * c + q), over = Math.cos(t * 13 + step * 1.57) > 0
      if (which === 0) { behind(p, u, v, hex('#4cb8f0')); behind(p, u + 1, v, line) } else if (which === 1 ? over : !over && Math.abs(q) > 1.2) { const a = Math.floor(u), b = Math.floor(v); if (!p.solid(a, b) || p.data[(b * p.w + a) * 4 + 2] > 200) { behind(p, a, b, vine); behind(p, a + 1, b, vine); behind(p, a, b + 1, shade); behind(p, a + 1, b + 1, shade) } }
    }
  } },

  /** The greatest of dinosaurs gone to war: dark green with rose on cheek, flank and back, a rose horn on the nose, a mouth one could drive a wagon into, and a whole golden fortress of the Legion of Dusk strapped to its back; Mavren Fein stands on its snout, cloak flying, and points the way with a spear. */
  ghaltaAndMavren: { w: 160, h: 128, body: 40, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = 80, s = legs(step), d = sink(step), w = [0, 2, 0, -2][step % 4], foot = 125, jaw = [0, 3, 1, 4][step % 4]
    const green = tones('#5a9470', '#356a4c', '#1e4234'), deep = dim(green, 0.7), rose = tones('#ee7488', '#c03c58', '#84243e'), cream = hex('#ece0b0'), belly = tones('#d8c0a0', '#ac9078', '#786052'), gold = tones('#f6d478', '#c8943a', '#7c5222'), spike = tones('#4c7c5c', '#24483a', '#142c26'), maw = hex('#8c2032'), dark = hex('#4a1020'), tongue = tones('#f09098', '#cc5c70', '#943848'), tooth = hex('#f4d88c'), claw = hex('#e4d8b4')
    const hide = (x: number, y: number, rx: number, ry: number, t = green): Fill => { const b = round(x, y, rx, ry, t); return (u, v) => { const c = b(u, v), i = Math.round(u - x) + 300, j = Math.round(v - y) + 300; return (i * 7 + j * 5) % 23 === 0 ? lit(c, 0.82) : c } }
    const spikes = (q: Pixels, list: [number, number, number, number, number][]) => list.forEach(([x, y, u, v, r]) => { bar(q, [x, y], [x + u, y + v], r, spike[1], 1); q.line(x, y, x + u, y + v, spike[0]) })
    const toes = (q: Pixels, x: number, y: number, t: Tones) => { const r = side ? 4 : 0; q.poly([[x - 9 + r, y], [x - 7 + r, y - 7], [x + 7 + r, y - 7], [x + 10 + r * 1.6, y - 3], [x + 10 + r * 1.6, y]], t[1]); for (const u of [-7, -1, 5]) q.poly([[x + u + r * 1.6, y], [x + u + r * 1.6 + 1, y - 4], [x + u + r * 1.6 + 4, y]], claw) }
    if (side) {
      const hx = 104, hy = 50 + d
      const leg = (k: number, t: Tones) => { const up = k > 0 && step % 2 ? 3 : 0, x = 52 + k * 12; before(p, q => { limb(q, [[50, 79 + d], [56 + k * 7, 96 + d - up], [x - 7, 107 - up], [x - 3, 119 - up]], 27, hide(54, 90, 17, 24, t), 10); toes(q, x - 3, foot - up, t) }); before(p, q => { q.ellipse(47 + k, 76 + d, 8, 9, round(47, 76 + d, 9, 10, dim(rose, t === green ? 1 : 0.7))) }) }
      leg(s === 0 ? -0.8 : -s, deep)
      before(p, q => { limb(q, [[98, 76 + d], [106, 86 + d + s], [103, 94 + d + s]], 7, deep[1], 4); for (const u of [0, 3]) q.line(102 + u, 94 + d + s, 104 + u, 98 + d + s, claw) })
      // Tail, trunk and neck in one, pale and ribbed below.
      before(p, q => { limb(q, curve([[50, 68 + d], [34, 66 + d], [20, 58 - w * 0.5], [10, 50 - w], [4, 44 - w * 1.4]], 3), 34, hide(30, 62, 28, 20), 3); limb(q, curve([[50, 72 + d], [70, 72 + d], [88, 64 + d], [102, 52 + d]], 3), 42, hide(76, 66 + d, 36, 24), 30) })
      for (let y = 74; y < 96; y++) for (let x = 54; x < 100; x++) { const k = ((x - 74) / 25) ** 2 + ((y - 85) / 11) ** 2; if (k < 1 && p.solid(x, y + d)) p.set(x, y + d, (x + Math.floor(y * 0.5)) % 7 === 0 ? belly[2] : y > 88 ? belly[2] : y < 80 ? belly[0] : belly[1]) }
      // Rose bars with pale edges over the ribs.
      for (const x of [58, 66, 74, 82, 90]) { const y = (x > 80 ? 46 : 52) + d; p.line(x - 2, y, x - 5, y + 17, cream, 5); p.line(x - 1, y, x - 4, y + 15, rose[1], 3) }
      rope(p, [[6, 43 - w * 1.3], [20, 51 - w * 0.5], [34, 54 + d]], 2, 6, [rose[0], rose[1], rose[1]])
      leg(s === 0 ? 0.8 : s, green)
      before(p, q => { q.line(66, 48 + d, 70, 89 + d, hex('#5a3a2c'), 3); q.line(66, 48 + d, 70, 89 + d, hex('#8a5f38')); q.rect(67, 68 + d, 6, 4, GOLD) })
      fortress(p, 62, 52 + d, 25, false)
      before(p, q => { limb(q, [[90, 80 + d], [95, 91 + d - s], [102, 97 + d - s]], 9, green[1], 5); for (const u of [0, 3, 6]) q.line(100 + u, 98 + d - s, 102 + u, 102 + d - s, claw, 1) })
      before(p, q => spikes(q, [[90, 40 + d, -9, -12, 6], [95, 37 + d, -6, -15, 6], [101, 35 + d, -4, -14, 6], [107, 34 + d, -1, -11, 5], [89, 48 + d, -11, -5, 6], [90, 56 + d, -10, 2, 6]]))
      // The mouth, from the hinge to the far teeth.
      before(p, q => { q.poly([[hx - 8, hy + 4], [hx + 46, hy + 4], [hx + 36, hy + 24], [hx + 26, hy + 42 + jaw], [hx + 4, hy + 30]], maw); q.poly([[hx - 2, hy + 8], [hx + 24, hy + 8], [hx + 16, hy + 22], [hx + 6, hy + 24]], dark) })
      before(p, q => rope(q, [[hx + 6, hy + 20], [hx + 15, hy + 22 + jaw * 0.5], [hx + 23, hy + 32 + jaw], [hx + 29, hy + 32 + jaw]], 9, 4, tongue))
      before(p, q => { teeth(q, [[hx + 9, hy + 28 + jaw * 0.3], [hx + 19, hy + 38 + jaw * 0.8], [hx + 34, hy + 43 + jaw]], -1, 7, 5, tooth); q.poly([[hx - 15, hy + 4], [hx - 3, hy + 8], [hx + 4, hy + 22], [hx + 14, hy + 34 + jaw * 0.6], [hx + 33, hy + 41 + jaw], [hx + 35, hy + 46 + jaw], [hx + 27, hy + 51 + jaw], [hx + 12, hy + 48 + jaw * 0.8], [hx - 3, hy + 36], [hx - 14, hy + 20]], hide(hx + 8, hy + 28, 24, 22)); q.poly([[hx - 6, hy + 17], [hx + 1, hy + 18], [hx + 8, hy + 30], [hx + 4, hy + 37]], rose[1]) })
      before(p, q => { q.poly([[hx + 37, hy - 12], [hx + 40, hy - 24], [hx + 47, hy - 31], [hx + 48, hy - 20], [hx + 51, hy - 9]], round(hx + 44, hy - 18, 6, 12, rose)) })
      before(p, q => { teeth(q, [[hx + 9, hy + 7], [hx + 24, hy + 5], [hx + 40, hy + 6], [hx + 51, hy + 1]], 1, 8, 5, tooth); q.poly([[hx - 15, hy + 14], [hx - 16, hy - 6], [hx - 8, hy - 16], [hx + 6, hy - 18], [hx + 18, hy - 14], [hx + 32, hy - 14], [hx + 44, hy - 14], [hx + 52, hy - 8], [hx + 53, hy], [hx + 48, hy + 5], [hx + 38, hy + 7], [hx + 24, hy + 6], [hx + 8, hy + 9], [hx, hy + 18]], hide(hx + 16, hy - 4, 36, 15)) })
      p.poly([[hx + 42, hy - 13], [hx + 46, hy - 13], [hx + 52, hy - 8], [hx + 53, hy], [hx + 48, hy + 5], [hx + 41, hy + 5]], rose[1]); p.poly([[hx + 14, hy - 14], [hx + 21, hy - 13], [hx + 22, hy + 5], [hx + 13, hy + 7]], cream); p.poly([[hx + 15, hy - 14], [hx + 20, hy - 13], [hx + 20, hy + 5], [hx + 15, hy + 6]], rose[1]); p.line(hx + 11, hy + 8, hx + 40, hy + 5, rose[0], 1); p.rect(hx + 47, hy - 7, 3, 2, INK)
      before(p, q => { q.ellipse(hx + 7, hy - 8, 5, 4.4, green[2]); q.ellipse(hx + 7, hy - 7, 3.4, 2.8, hex('#ffc23c')); q.rect(hx + 8, hy - 9, 1, 4, INK); q.poly([[hx, hy - 11], [hx + 14, hy - 10], [hx + 13, hy - 7], [hx + 1, hy - 9]], green[0]) })
      before(p, q => rope(q, [[hx - 15, hy - 8], [hx - 13, hy + 6], [hx - 15, hy + 20], [hx - 20, hy + 30]], 5, 4, gold))
      mavren(p, hx + 30, hy - 14, 1, view, step); return
    }
    const feet = () => { for (const k of [-1, 1]) { const up = s * k > 0 ? 4 : 0, t = k < 0 ? green : dim(green, 0.86); before(p, q => { limb(q, [[cx + k * 22, 82 + d], [cx + k * 31, 97 + d - up], [cx + k * 27, 118 - up]], 28, hide(cx + k * 27, 92, 18, 24, t), 12); toes(q, cx + k * 27, foot - up, t) }); before(p, q => q.ellipse(cx + k * 33, 82 + d - up * 0.5, 7, 9, round(cx + k * 33, 82, 8, 10, rose))) } }
    if (back) {
      // Its head is beyond the fortress; the spikes of the crown show, and the spear over the roof.
      mavren(p, cx - 22, 34 + d, -1, view, step); before(p, q => { spikes(q, [[cx - 24, 46 + d, -14, -10, 8], [cx + 24, 46 + d, 14, -10, 8], [cx - 26, 54 + d, -16, -2, 8], [cx + 26, 54 + d, 16, -2, 8], [cx - 20, 40 + d, -9, -14, 7], [cx + 20, 40 + d, 9, -14, 7]]); q.ellipse(cx, 52 + d, 29, 20, hide(cx, 52, 29, 20)) })
      before(p, q => limb(q, [[cx, 62 + d], [cx, 84 + d]], 52, hide(cx, 74, 30, 28), 54)); for (const k of [-1, 1]) for (const y of [62, 71]) { p.line(cx + k * 12, y + d, cx + k * 24, y + 5 + d, cream, 4); p.line(cx + k * 12, y + 1 + d, cx + k * 23, y + 5 + d, rose[1], 2) }
      feet(); fortress(p, cx, 54 + d, 31, true)
      before(p, q => limb(q, curve([[cx, 76 + d], [cx - 4, 94 + d], [cx - 20 + w, 108], [cx - 44 + w, 110], [cx - 62 + w * 2, 98]], 3), 32, hide(cx - 20, 92, 38, 22), 3))
      rope(p, [[cx, 66 + d], [cx - 3, 88 + d], [cx - 20 + w, 102], [cx - 43 + w, 107], [cx - 60 + w * 2, 98]], 9, 2, [cream, rose[1], cream]); return
    }
    before(p, q => limb(q, curve([[cx + 14, 76 + d], [cx + 42, 72 + d], [cx + 60 + w, 58], [cx + 70 + w, 40]], 3), 26, hide(cx + 42, 66, 32, 20, dim(green, 0.84)), 3)); rope(p, [[cx + 40, 63 + d], [cx + 58 + w, 53], [cx + 69 + w, 41]], 5, 2, [rose[0], rose[1], rose[1]])
    fortress(p, cx, 52 + d, 33, false); feet()
    before(p, q => { q.ellipse(cx, 80 + d, 28, 27, hide(cx, 78, 28, 28)); q.ellipse(cx, 90 + d, 19, 18, (x, y) => (Math.floor(y - d) % 5 === 0 ? belly[2] : x > cx + 9 ? belly[2] : belly[1])) })
    for (const k of [-1, 1]) before(p, q => { limb(q, [[cx + k * 24, 80 + d], [cx + k * 27, 91 + d - s * k], [cx + k * 19, 98 + d - s * k]], 8, green[k < 0 ? 1 : 2], 5); for (const u of [0, 3, 6]) q.line(cx + k * (20 - u), 98 + d - s * k, cx + k * (19 - u), 103 + d - s * k, claw) })
    const hy = 56 + d
    before(p, q => spikes(q, ([[14, -8, 9, -12, 7], [20, -4, 13, -10, 7], [23, 3, 16, -4, 7], [23, 11, 15, 2, 7]] as const).flatMap(([x, y, u, v, r]) => [[cx - x, hy + y, -u, v, r], [cx + x, hy + y, u, v, r]] as [number, number, number, number, number][])))
    before(p, q => { q.poly([[cx - 22, hy + 6], [cx + 22, hy + 6], [cx + 22, hy + 28], [cx + 15, hy + 44 + jaw], [cx - 15, hy + 44 + jaw], [cx - 22, hy + 28]], hide(cx, hy + 26, 24, 22)); for (const k of [-1, 1]) q.poly([[cx + k * 22, hy + 16], [cx + k * 22, hy + 27], [cx + k * 17, hy + 37], [cx + k * 15, hy + 20]], rose[1]) })
    before(p, q => { q.poly([[cx - 18, hy + 8], [cx + 18, hy + 8], [cx + 17, hy + 28], [cx + 11, hy + 38 + jaw], [cx - 11, hy + 38 + jaw], [cx - 17, hy + 28]], maw); q.ellipse(cx, hy + 17, 12, 8, dark); q.poly([[cx - 6, hy + 22], [cx - 3, hy + 18], [cx + 3, hy + 18], [cx + 6, hy + 22], [cx + 7, hy + 33 + jaw], [cx, hy + 36 + jaw], [cx - 7, hy + 33 + jaw]], round(cx, hy + 28, 8, 9, tongue)); q.rect(cx, hy + 22, 1, 10 + jaw, tongue[2]) })
    teeth(p, [[cx - 17, hy + 29], [cx - 11, hy + 38 + jaw], [cx, hy + 40 + jaw], [cx + 11, hy + 38 + jaw], [cx + 17, hy + 29]], -1, 7, 5, tooth)
    before(p, q => { teeth(q, [[cx - 19, hy + 13], [cx - 9, hy + 10], [cx, hy + 9], [cx + 9, hy + 10], [cx + 19, hy + 13]], 1, 8, 5, tooth); q.poly([[cx - 22, hy + 14], [cx - 23, hy - 4], [cx - 15, hy - 14], [cx + 15, hy - 14], [cx + 23, hy - 4], [cx + 22, hy + 14], [cx + 12, hy + 12], [cx, hy + 11], [cx - 12, hy + 12]], hide(cx, hy, 24, 15)) })
    p.poly([[cx - 8, hy - 14], [cx + 8, hy - 14], [cx + 6, hy - 2], [cx + 12, hy + 11], [cx - 12, hy + 11], [cx - 6, hy - 2]], cream); p.poly([[cx - 6, hy - 14], [cx + 6, hy - 14], [cx + 4, hy - 2], [cx + 10, hy + 11], [cx - 10, hy + 11], [cx - 4, hy - 2]], rose[1]); for (const k of [-1, 1]) p.rect(cx + k * 6 - 1, hy + 6, 3, 2, INK)
    for (const k of [-1, 1]) { const x = cx + k * 14; before(p, q => { q.ellipse(x, hy - 3, 4.6, 4, hex('#ffc23c')); q.rect(x - 1, hy - 6, 2, 6, INK) }); before(p, q => q.poly([[cx + k * 22, hy - 9], [cx + k * 8, hy - 5], [cx + k * 9, hy - 2], [cx + k * 21, hy - 6]], green[0])) }
    before(p, q => q.poly([[cx - 5, hy + 5], [cx - 3, hy - 6], [cx + 1, hy - 14], [cx + 3, hy - 6], [cx + 5, hy + 5]], round(cx, hy - 3, 6, 10, rose)))
    mavren(p, cx - 9, hy - 13, -1, view, step)
  } },
} satisfies Record<string, Beast>
