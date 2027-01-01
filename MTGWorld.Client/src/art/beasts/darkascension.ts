import { type Fill, hex, lit, mix, Pixels, type RGB } from '../pixels.ts'
import { type Beast, INK, legs, sink, WHITE } from './tools.ts'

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
const curve = (at: Pt[], fine = 20): Pt[] => {
  const out: Pt[] = []
  for (let i = 0; i + 1 < at.length; i++) {
    const a = at[Math.max(0, i - 1)], b = at[i], c = at[i + 1], d = at[Math.min(at.length - 1, i + 2)]
    for (let k = 0; k < fine; k++) { const t = k / fine, f = (j: 0 | 1) => 0.5 * (2 * b[j] + (c[j] - a[j]) * t + (2 * a[j] - 5 * b[j] + 4 * c[j] - d[j]) * t * t + (3 * b[j] - a[j] - 3 * c[j] + d[j]) * t * t * t); out.push([f(0), f(1)]) }
  }
  out.push(at[at.length - 1])
  return out
}
/** A ribbon along a curve, as wide at each place as `wide` says; `f` colors it by where across it (-1 to 1) and how far along (0 to 1). */
const band = (p: Pixels, at: Pt[], wide: (t: number) => number, f: (v: number, t: number) => RGB) => {
  const c = curve(at)
  for (let i = 0; i + 1 < c.length; i++) {
    const t = i / (c.length - 1), [x, y] = c[i], [x1, y1] = c[i + 1], l = Math.hypot(x1 - x, y1 - y) || 1, nx = -(y1 - y) / l, ny = (x1 - x) / l, r = Math.max(0.5, wide(t) / 2)
    for (let k = 0; k < l; k += 0.5) for (let v = -r; v <= r; v += 0.4) p.set(x + ((x1 - x) * k) / l + nx * v, y + ((y1 - y) * k) / l + ny * v, f(v / r, t))
  }
}
/** A lock, horn or tail that ends in a point, lit along one edge. */
const lock = (p: Pixels, at: Pt[], wide: number, hi: RGB, f: RGB, lo: RGB, end = 0.5) => { const turn = at[at.length - 1][0] < at[0][0] ? 1 : -1; band(p, at, t => wide + (end - wide) * t, v => (v * turn > 0.3 ? hi : v * turn < -0.45 ? lo : f)) }
/** Three tones on something round, lit from above and the left, in the colors given. */
const round = (x: number, y: number, rx: number, ry: number, hi: RGB, f: RGB, lo: RGB) => (u: number, v: number): RGB => { const k = ((u - x) / rx) * 0.5 + ((v - y) / ry) * 0.8; return k < -0.4 ? hi : k > 0.42 ? lo : f }
/** The same number for the same question, as good as chance. */
const chance = (i: number) => { const v = Math.sin(i * 127.1 + 3.7) * 43758.5453; return v - Math.floor(v) }
/** A fire that stands on the ground or about a foot: tongues side by side, each pale at its heart. */
const blaze = (p: Pixels, x: number, y: number, half: number, tall: number, step: number, seed = 0) => {
  for (const [f, k] of [[hex('#b8340f'), 1], [hex('#f0701c'), 0.74], [hex('#ffc23c'), 0.48], [hex('#fff0a0'), 0.24]] as [RGB, number][])
    for (let i = -2; i <= 2; i++) {
      const t = tall * (1 - Math.abs(i) * 0.2) * (0.72 + 0.28 * Math.sin(step * Math.PI / 2 + i * 2.1 + seed)) * k, u = x + i * half * 0.42 * (0.5 + k / 2), r = half * 0.42 * k + 0.5, sway = Math.sin(step * Math.PI / 2 + i + seed) * 2
      p.poly([[u - r, y - t * 0.3], [u - r * 0.6, y], [u + r * 0.6, y], [u + r, y - t * 0.3], [u + r * 0.4 + sway * 0.5, y - t * 0.65], [u + sway, y - t], [u - r * 0.5, y - t * 0.6]], f)
    }
}
/** A chain: links by turns broad and narrow. */
const chain = (p: Pixels, at: Pt[]) => { const c = curve(at, 30); let far = 9, n = 0; c.forEach(([x, y], i) => { if (i) far += Math.hypot(x - c[i - 1][0], y - c[i - 1][1]); if (far < 3) return; far = 0; if (n++ % 2) p.rect(x - 0.5, y - 1, 2, 3, hex('#5d5660')); else { p.rect(x - 1.5, y - 1.5, 4, 4, hex('#a39a9c')); p.rect(x, y, 1, 1, hex('#2c262c')); p.rect(x + 1.5, y + 1.5, 1, 1, hex('#5d5660')) } }) }

/** Avacyn's sign, which Mikaeus wears everywhere: a ring open at the top, one of its ends an arrowhead, on a stem. */
const sign = (p: Pixels, x: number, y: number, r: number, e: number, f: RGB, hi: RGB, wide = 2.4) => {
  for (let a = -0.95; a <= Math.PI + 0.95; a += 0.04) for (let k = 0; k < wide; k += 0.5) p.set(x + Math.cos(a) * (r - k), y + Math.sin(a) * (r - k), a > 2 ? hi : f)
  p.poly([[x + e * (r - 4.5), y - r * 0.7], [x + e * (r + 3.5), y - r - 3.5], [x + e * (r + 2.5), y - r * 0.1]], e > 0 ? f : hi)
  p.poly([[x - e * (r + 0.5), y - r * 0.5], [x - e * (r - 1), y - r - 1.5], [x - e * (r - 3), y - r * 0.5]], e > 0 ? hi : f)
}

/** Dark Ascension. */
export const DARKASCENSION = {
  /** The guardian of Thraben in mid-charge: a thin rapier with a silver basket thrust up over her head, pale gold hair and long white skirts streaming in the wind, a white tabard with a red curl, black gauntlets and trousers, a broken blade in the other hand. */
  thalia: { w: 112, h: 96, body: 46, paint(p, view, step) {
    const s = legs(step), d = sink(step), back = view === 'back', side = view === 'side', a = (step * Math.PI) / 2, e = back ? -1 : 1, cx = side ? 58 : 56, X = (u: number) => cx + e * u
    const skin = hex('#f0cba6'), blush = hex('#cf9a7c'), gold = hex('#e6cd82'), sun = hex('#fdf3c4'), straw = hex('#a98a4c'), cloth = hex('#ece2dc'), lily = hex('#fffaf4'), mauve = hex('#b79fae'), rust = hex('#a8402f'), black = hex('#37313a'), night = hex('#211c26'), sheen = hex('#5d5462'), belt = hex('#54382a'), brass = hex('#c99a48'), silver = hex('#e9eef4'), grey = hex('#8f95a6')
    const wind = (i: number) => Math.sin(a + i * 1.3) * 2.2
    const silk = (q: Pixels, at: Pt[], w0: number, w1: number) => band(q, at, t => w0 + (w1 - w0) * Math.sin(t * 2.2), (v, t) => { const k = v + Math.sin(t * 7 + a) * 0.35; return k > 0.62 ? mauve : k > 0.3 ? hex('#dcc6cc') : k < -0.55 ? lily : Math.abs(k) < 0.1 ? hex('#dcc6cc') : cloth })
    const hipY = 69 + d, hx = side ? cx + 4 : X(3), hy = 41 + d
    const leg = (at: Pt[], far: number) => before(p, q => { limb(q, at, 9, (u, v) => (u < at[0][0] - 1 + ((at[2][0] - at[0][0]) * (v - at[0][1])) / 24 ? lit(sheen, far) : lit(black, far)), 6.5); const [x, y] = at[2]; q.poly([[x - 4, y - 4], [x + 4, y - 4], [x + (side ? 8 : 5), y + 1], [x + (side ? 8 : 5), y + 3], [x - 4, y + 3]], lit(hex('#4a3a3c'), far)); q.rect(x - 4, y - 5, 8, 1, lit(sheen, far)) })
    const arm = (at: Pt[], far = 1) => before(p, q => { limb(q, [at[0], at[1]], 7, round(at[0][0], (at[0][1] + at[1][1]) / 2, 6, 10, lit(lily, far), lit(cloth, far), lit(mauve, far)), 6); limb(q, [at[1], at[2]], 6.6, round((at[1][0] + at[2][0]) / 2, (at[1][1] + at[2][1]) / 2, 5, 9, sheen, black, night), 5.6); q.ellipse(at[2][0], at[2][1], 3.6, 3.6, black); q.rect(at[2][0] - 2, at[2][1] - 2, 2, 1, sheen) })
    // The rapier, in a basket of curling silver wire.
    const rapier = (x: number, y: number, tx: number, ty: number) => { before(p, q => { bar(q, [x, y], [tx, ty], 2.4, silver, 1); q.line(x, y + 1, x + (tx - x) * 0.6, y + (ty - y) * 0.6 + 1, grey) }); before(p, q => { const o = Math.sign(tx - x); q.ellipse(x + o * 2, y, 5, 5.4, silver); q.ellipse(x + o * 1.5, y + 0.5, 3.4, 3.6, black); q.line(x - 3, y - 4, x + 5, y + 4, silver); q.line(x - 4, y + 3, x + 3, y - 4, grey); q.line(x + o * 4, y - 5, x + o * 7, y - 8, silver, 2); q.line(x + o * 4, y + 5, x + o * 6, y + 8, grey, 2); q.ellipse(x - o * 5, y + 1, 1.8, 1.8, brass) }) }
    const stub = (x: number, y: number, o: number) => before(p, q => { bar(q, [x - o * 4, y + 4], [x + o * 15, y - 9], 4, hex('#4a3a36'), 4.4); q.line(x - o * 3, y + 2, x + o * 14, y - 10, hex('#8a7064')); q.poly([[x + o * 13, y - 11], [x + o * 19, y - 14], [x + o * 16, y - 6]], hex('#4a3a36')) })
    // Each lock runs out on the wind and curls at its end.
    const mane = (q: Pixels, list: Pt[][], wide = 5) => list.forEach((at, i) => { const [m, n] = [at[at.length - 2], at[at.length - 1]], u = n[0] - m[0], v = n[1] - m[1], o = i % 2 ? 1 : -1; lock(q, [...at, [n[0] + u * 0.35 - v * 0.3 * o, n[1] + v * 0.35 + u * 0.3 * o] as Pt].map(([x, y], k) => [X(x) + (k ? wind(i + k) * 0.5 * k : 0), y + d + (k ? wind(i + k + 2) * 0.5 * k : 0)] as Pt), wide, sun, i % 3 === 1 ? hex('#d3b66a') : gold, straw) })
    const face = () => before(p, q => {
      if (side) { q.ellipse(hx, hy, 9, 10, round(hx, hy, 9, 10, lit(skin, 1.3), skin, blush)); q.poly([[hx + 7, hy - 1], [hx + 11, hy + 3], [hx + 7, hy + 5]], skin); q.rect(hx + 4, hy - 1, 2, 4, INK); q.set(hx + 5, hy - 1, WHITE); q.line(hx + 3, hy - 4, hx + 7, hy - 3, straw); q.rect(hx + 5, hy + 6, 3, 1, hex('#a0584c')); return }
      q.ellipse(hx, hy, 9.6, 10, round(hx, hy, 10, 10, lit(skin, 1.3), skin, blush)); if (back) return
      for (const u of [-1, 1]) { const x = hx + u * 4 - 1; q.rect(x, hy, 2, 4, INK); q.set(x, hy, WHITE); q.line(hx + u * 6, hy - 4, hx + u * 2, hy - 2, straw) } q.rect(hx - 1, hy + 4, 1, 1, blush); q.rect(hx - 2, hy + 7, 4, 1, hex('#a0584c'))
    })
    const tabard = () => before(p, q => {
      const w = side ? 7 : 9, sk = side ? 9 : 13
      q.poly([[cx - w + 1, 50 + d], [cx + w - 1, 50 + d], [cx + w, 56 + d], [cx + w - 2, 67 + d], [cx - w + 2, 67 + d], [cx - w, 56 + d]], round(cx, 58 + d, w, 12, lily, cloth, mauve))
      q.poly([[cx - w + 1, 69 + d], [cx + w - 1, 69 + d], [cx + sk - 2 + s, 81 + d], [cx + sk - 6, 79 + d], [cx + 2, 83 + d + s], [cx, 74 + d], [cx - 3, 82 + d - s], [cx - sk + 4, 79 + d], [cx - sk + s, 82 + d]], (u, v) => ((u + Math.floor(v / 5)) % 6 === 0 ? hex('#dcc6cc') : u > cx + sk * 0.5 ? mauve : v > 78 + d ? hex('#dcc6cc') : cloth))
      if (!back) { const m = side ? cx + 3 : cx; q.line(m, 57 + d, m, 78 + d, rust, side ? 1 : 2); for (let t = 0.2; t < 5; t += 0.1) q.set(m - 0.5 + Math.cos(t) * (side ? 2.4 : 4), 56 + d - Math.sin(t) * 3, rust); if (!side) for (let t = 0.2; t < 5; t += 0.1) q.set(m + Math.cos(t) * 3.2, 56.5 + d - Math.sin(t) * 2.3, rust) }
      q.rect(cx - w, 65 + d, w * 2, 5, belt); q.rect(cx - w, 65 + d, w * 2, 1, lit(belt, 1.35)); if (!back) { const m = side ? cx + 4 : cx; q.rect(m - 3, 65 + d, 6, 5, brass); q.rect(m - 1, 67 + d, 2, 1, belt) } for (const u of [-6, 6]) q.rect(cx + u, 66 + d, 1, 3, brass)
    })
    const collar = () => before(p, q => { const o = side ? 3 : 0; q.poly([[cx - 5 + o, 49 + d], [cx + 5 + o, 49 + d], [cx + 2 + o, 55 + d], [cx + o, 52 + d], [cx - 3 + o, 55 + d]], lily) })
    const train = () => { before(p, q => silk(q, [[X(-4), hipY + 3], [X(-20), hipY + 1 + wind(1)], [X(-34), hipY + 7 + wind(2)], [X(-46), hipY + 2 + wind(3) * 1.5]], 7, 11)); before(p, q => silk(q, [[X(-4), hipY], [X(-18), hipY - 7 - wind(0)], [X(-32), hipY - 11 + wind(1)], [X(-50), hipY - 28 + wind(2) * 1.5]], 8, 14)) }
    if (side) {
      const hand: Pt = [cx + 11, 21 - s + d]; rapier(hand[0], hand[1], 108, 8 - s + d); arm([[cx + 1, 56 + d], [cx + 8, 38 + d], hand])
      train(); arm([[cx + 4, 55 + d], [cx + 12, 62 + d + s], [cx + 19, 66 + d + s]], 0.85); stub(cx + 20, 65 + d + s, 1)
      leg([[cx + 1, hipY + 1], [cx + 5 - s * 6, 79 + d], [cx - s * 11, 91 - (s > 0 ? 3 : 0)]], 0.72); leg([[cx - 1, hipY + 1], [cx + 3 + s * 6, 79 + d], [cx + s * 11, 91 - (s < 0 ? 3 : 0)]], 1)
      before(p, q => mane(q, [[[0, 33], [-12, 26], [-22, 24]], [[0, 36], [-14, 37], [-26, 30]], [[0, 38], [-14, 42], [-28, 38]], [[0, 42], [-12, 50], [-25, 48]], [[2, 32], [-8, 22], [-16, 18]], [[0, 44], [-9, 55], [-20, 57]]], 6.5)); tabard(); collar(); face()
      before(p, q => { q.poly([[hx - 9, hy - 2], [hx - 7, hy - 9], [hx, hy - 12], [hx + 7, hy - 9], [hx + 8, hy - 5], [hx + 2, hy - 6], [hx - 1, hy + 1], [hx - 3, hy + 9], [hx - 9, hy + 6]], round(hx, hy, 10, 12, sun, gold, straw)); mane(q, [[[-2, 36], [-12, 42], [-22, 36]], [[-3, 42], [-9, 50], [-20, 50]]], 5) })
      return
    }
    const hand: Pt = [X(-9), 20 - s + d], low: Pt = [X(17), 72 + d + s], up = () => { arm([[X(-8), 54 + d], [X(-14), 38 + d], hand]); rapier(hand[0], hand[1], X(43), 6 - s + d) }, down = () => { stub(low[0], low[1], e); arm([[X(8), 54 + d], [X(15), 62 + d], low]) }
    if (back) { down(); up() } else train()
    before(p, q => mane(q, [[[0, 33], [-16, 24], [-29, 19]], [[0, 36], [-18, 33], [-31, 24]], [[0, 38], [-18, 36], [-33, 35]], [[0, 42], [-17, 43], [-29, 38]], [[0, 44], [-14, 50], [-27, 49]], [[0, 46], [-11, 56], [-22, 60]], [[4, 36], [16, 27], [23, 31]], [[4, 39], [17, 36], [23, 43]], [[4, 42], [15, 46], [18, 56]], [[4, 32], [13, 21], [20, 22]]], 6))
    leg([[X(-4), hipY + 1], [X(-9), 80 + d], [X(-12), 91 - (s > 0 ? 4 : 0)]], 1); leg([[X(4), hipY + 1], [X(7), 80 + d], [X(8), 91 - (s < 0 ? 4 : 0)]], 0.8)
    tabard(); if (!back) { collar(); down() }
    face()
    before(p, q => { if (back) { q.ellipse(hx, hy, 11, 11.5, round(hx, hy, 11, 12, sun, gold, straw)); mane(q, [[[-4, 40], [-9, 54], [-20, 62]], [[0, 38], [-2, 54], [-10, 66]], [[5, 38], [5, 54], [0, 64]], [[9, 40], [13, 52], [10, 62]], [[2, 32], [-4, 46], [-16, 50]]], 7); return }
      q.poly([[hx - 11, hy + 3], [hx - 10, hy - 7], [hx - 4, hy - 12], [hx + 4, hy - 12], [hx + 10, hy - 7], [hx + 11, hy + 3], [hx + 9, hy + 10], [hx + 8, hy - 2], [hx + 3, hy - 7], [hx, hy - 9], [hx - 4, hy - 6], [hx - 8, hy - 1], [hx - 9, hy + 9]], round(hx, hy, 11, 12, sun, gold, straw)); mane(q, [[[11, 42], [14, 52], [10, 62]], [[-6, 42], [-9, 50], [-16, 52]]], 4) })
    if (back) train(); else up()
  } },

  /** The lunarch risen from his tomb: a tall golden miter flaring like a bell with Avacyn's ring at its tip, a gray dead face, a golden collar, white robes with her sign on the great sleeves, one hand raised in blessing and the other on his dark staff. */
  mikaeus: { w: 108, h: 112, body: 47, paint(p, view, step) {
    const s = legs(step), d = sink(step), foot = 110, back = view === 'back', side = view === 'side', a = (step * Math.PI) / 2, e = back ? -1 : 1, cx = side ? 48 : 54 - e * 3, X = (u: number) => cx + e * u, sway = Math.sin(a) * 1.5
    const robe = hex('#c9cfdb'), snow = hex('#f1f4f8'), dusk = hex('#858da6'), deep = hex('#525a74'), gold = hex('#c8953a'), glint = hex('#f6d680'), rust = hex('#7c5426'), flesh = hex('#8795ad'), cold = hex('#b4c1d0'), dead = hex('#4c566e'), iron = hex('#3d3540'), steel = hex('#7c7280'), tan = hex('#8f6f42')
    const hy = 46 + d, hx = side ? cx + 3 : cx
    const folds = (x: number, half: number, y0: number, y1: number) => (u: number, v: number): RGB => { const k = (u - x) / (half * (0.55 + (0.45 * (v - y0)) / (y1 - y0))), m = Math.sin(k * 11 + sway * 0.4); return v > y1 - 3 ? dusk : m > 0.72 ? dusk : k < -0.45 && m < -0.1 ? snow : k > 0.7 ? dusk : robe }
    const hem = (x: number, half: number, top: number, w0: number): Pt[] => [[x - w0, top], [x + w0, top], [x + half + sway, foot - 2], [x + half * 0.6, foot], [x + half * 0.3, foot - 1], [x, foot], [x - half * 0.4, foot - 1], [x - half * 0.7, foot], [x - half + sway, foot - 2]]
    const staff = (x: number, tilt: number, o: number) => before(p, q => { const tx = x + tilt * 0.9, ty = 27 + d; bar(q, [x - tilt * 0.9, foot - 2], [tx, ty], 3, iron); q.line(x - tilt * 0.9 - 1, foot - 3, tx - 1, ty, steel); q.ellipse(x - tilt * 0.9, foot - 3, 2, 2, steel); q.rect(tx - 3, ty - 2, 6, 3, steel); sign(q, tx + o, ty - 11, 9.5, o, iron, steel, 4) })
    const hand = (x: number, y: number, open: boolean, o: number) => before(p, q => { q.ellipse(x, y, 4, 4, round(x, y, 4, 4, cold, flesh, dead)); if (open) for (let i = 0; i < 4; i++) bar(q, [x - 2.5 + i * 1.9, y - 2], [x - 4.5 + i * 3 + o, y - 10 + Math.abs(i - 1.5) * 1.4 - (i + step) % 2], 2, i < 2 ? cold : flesh); if (open) bar(q, [x - o * 2, y], [x - o * 7, y - 4], 2.2, flesh); else for (const v of [-2, 0, 2]) q.rect(x - 3, y + v, 6, 1, dead) })
    // A sleeve so wide that it hangs to his knees, with the sign worked into it.
    const sleeve = (sh: Pt, wr: Pt, o: number, drop: number) => before(p, q => {
      const b = sway * o; q.poly([[sh[0] - o * 2, sh[1] - 3], [sh[0] + o * 6, sh[1] - 2], [wr[0], wr[1] - 5], [wr[0] + o * 2, wr[1] + 4], [wr[0] + b, drop - 4], [wr[0] - o * 6 + b, drop], [wr[0] - o * 14 + b, drop - 3], [sh[0] - o * 2, sh[1] + 20]], (u, v) => { const k = Math.abs(u - wr[0]) / 24, m = Math.sin(k * 13 + v * 0.04); return v > drop - 4 ? dusk : m > 0.75 ? dusk : k > 0.9 ? dusk : v < wr[1] + 2 && m < 0.5 ? snow : robe })
      bar(q, [wr[0] + o, wr[1] - 5], [wr[0] + o * 1.5, wr[1] + 9], 3, gold); q.line(wr[0] + o * 2, wr[1] - 4, wr[0] + o * 2, wr[1] + 7, glint)
      const m = wr[0] - o * 7 + b * 0.6, n = drop - 19; sign(q, m, n, 5.5, e, rust, tan, 2.5); q.rect(m - 1, n + 5, 3, drop - n - 7, rust)
    })
    const plates = (q: Pixels, x: number, y0: number, y1: number) => { q.rect(x - 2, y0, 5, y1 - y0, rust); for (let y = y0; y < y1 - 3; y += 6) { q.rect(x - 2, y, 5, 5, gold); q.rect(x - 2, y, 5, 1, glint) } }
    // The miter: a golden panel up to an open ring, over a stiff hood that flares past his ears.
    const miter = () => {
      if (side) {
        before(p, q => { q.poly([[hx - 4, 11 + d], [hx + 3, 9 + d], [hx + 8, 26 + d], [hx + 10, hy - 7], [hx - 2, hy - 5], [hx - 6, hy + 5], [hx - 17, hy + 9], [hx - 12, hy - 8], [hx - 8, 24 + d]], (u, v) => { const k = u - hx + (v - hy) * 0.1; return k < -12 ? tan : k < -3 ? lit(tan, 1.25) : gold }); q.poly([[hx + 1, 9 + d], [hx + 4, 9 + d], [hx + 9, 26 + d], [hx + 11, hy - 6], [hx + 5, hy - 5], [hx + 3, 24 + d]], gold); q.line(hx + 4, 11 + d, hx + 9, hy - 9, glint); q.rect(hx - 3, hy - 9, 14, 3, glint); q.rect(hx - 3, hy - 7, 14, 1, rust) }); before(p, q => sign(q, hx + 1, 10 + d, 4, e, gold, glint, 2.5)); return
      }
      before(p, q => { q.poly([[hx - 6, 12 + d], [hx + 6, 12 + d], [hx + 10, 30 + d], [hx + 14, hy - 4], [hx + 22, hy + 7], [hx + 12, hy + 8], [hx + 9, hy - 5], [hx - 9, hy - 5], [hx - 12, hy + 8], [hx - 22, hy + 7], [hx - 14, hy - 4], [hx - 10, 30 + d]], (u, v) => (Math.abs(u - hx) > 17 ? lit(tan, 0.8) : u < hx - 2 ? lit(tan, 1.3) : v > hy ? lit(tan, 0.8) : tan)) })
      before(p, q => { q.poly([[hx - 4, 9 + d], [hx + 4, 9 + d], [hx + 7, 27 + d], [hx + 9, hy - 6], [hx - 9, hy - 6], [hx - 7, 27 + d]], (u, v) => { const k = (u - hx) / (4 + (v - 9 - d) * 0.15); return k < -0.45 ? glint : k > 0.5 ? rust : gold }); q.rect(hx - 9, hy - 10, 18, 3, glint); q.rect(hx - 9, hy - 7, 18, 1, rust); q.line(hx, 20 + d, hx, hy - 12, glint, 1); for (const v of [24, 29]) q.rect(hx - 3, v + d, 7, 1, rust) })
      before(p, q => sign(q, hx, 9 + d, 5, e, gold, glint, 3))
    }
    const head = () => before(p, q => {
      q.ellipse(hx, hy + 1, side ? 9 : 9.5, 11, round(hx, hy, 9.5, 11, cold, flesh, dead)); if (back) return
      if (side) { q.poly([[hx + 7, hy - 1], [hx + 12, hy + 4], [hx + 7, hy + 5]], flesh); q.ellipse(hx + 5, hy, 2.8, 2.8, hex('#232a3e')); q.rect(hx + 5, hy - 1, 2, 2, hex('#e8fbff')); q.rect(hx + 4, hy + 7, 5, 1, hex('#232a3e')); q.line(hx, hy + 3, hx + 3, hy + 9, dead); return }
      for (const u of [-1, 1]) { q.ellipse(hx + u * 4, hy, 3.1, 2.9, hex('#232a3e')); q.rect(hx + u * 4 - 1, hy - 1, 2, 2, hex('#e8fbff')); q.line(hx + u * 7, hy + 3, hx + u * 4, hy + 8, dead) } q.rect(hx - 1, hy + 2, 2, 3, cold); q.rect(hx + 1, hy + 3, 1, 2, dead); q.rect(hx - 3, hy + 7, 6, 1, hex('#232a3e'))
    })
    const shoe = (x: number, lift: number) => p.rect(x - 4, foot - 3 - lift, side ? 10 : 8, 4, hex('#3a3444'))
    if (side) {
      const w = cx + 30
      sleeve([cx + 3, 60 + d], [cx + 27, 60 + d - s], 1, 88 + d); hand(cx + 31, 54 + d - s, true, 1)
      shoe(cx + s * 5 + 2, s < 0 ? 1 : 0); shoe(cx - s * 5 + 1, s > 0 ? 1 : 0)
      before(p, q => { q.poly([[cx - 8, 56 + d], [cx + 8, 56 + d], [cx + 12 + s, foot - 3], [cx + 2, foot - 2], [cx - 8, foot - 3], [cx - 20 + sway, foot - 2], [cx - 14, 76 + d]], folds(cx - 3, 17, 56, foot)); plates(q, cx + 8, 64 + d, foot - 6) })
      head(); before(p, q => { q.poly([[hx - 3, hy + 4], [hx + 1, hy + 4], [hx + 3, 78 + d], [hx - 1, 80 + d]], snow); q.line(hx + 1, hy + 6, hx + 3, 78 + d, dusk) })
      before(p, q => { q.poly([[cx - 15, 64 + d], [cx - 9, 52 + d], [cx, 56 + d], [cx + 12, 55 + d], [cx + 11, 66 + d], [cx, 64 + d]], round(cx, 58 + d, 12, 8, glint, gold, rust)) }); miter()
      staff(w - 9, 3, 1); sleeve([cx - 2, 61 + d], [cx + 14, 69 + d + s], 1, 97 + d); hand(w - 9, 69 + d + s, false, 1); return
    }
    const L: Pt = [X(-30), 60 + d + s], R: Pt = [X(31), 69 + d - s]
    const arms = () => { sleeve([X(-9), 60 + d], L, -e, 97 + d); hand(X(-34), 57 + d + s, true, -e); staff(X(36), e * 5, e); sleeve([X(9), 60 + d], R, e, 98 + d); hand(X(36), 69 + d - s, false, e) }
    shoe(cx - 6, s > 0 ? 1 : 0); shoe(cx + 6, s < 0 ? 1 : 0); if (back) arms()
    before(p, q => { q.poly(hem(cx, 19, 56 + d, 10), folds(cx, 19, 56, foot)) })
    if (!back) {
      before(p, q => { q.poly([[cx - 5, 58 + d], [cx + 5, 58 + d], [cx + 7, foot - 4], [cx - 7, foot - 4]], (u, v) => (Math.abs(u - cx) < 1 ? hex('#5e4c3a') : (v + Math.abs(u - cx)) % 9 < 1 ? rust : Math.abs(u - cx) > 5 ? deep : hex('#a8927a'))) })
      before(p, q => { for (const u of [-1, 1]) { const x = cx + u * 9; q.poly([[x - 3, 62 + d], [x + 3, 62 + d], [x + 3 + u * 2, 98], [x + u * 2, 103 + sway], [x - 3 + u * 2, 97]], u < 0 ? snow : robe); q.line(x + u * 3, 63 + d, x + u * 5, 97, dusk) } plates(q, cx + 15, 72 + d, 101) })
      arms()
    } else before(p, q => { sign(q, cx, 82 + d, 8, e, rust, tan, 3); q.rect(cx - 1, 90 + d, 3, 16 - d, rust) })
    head(); if (!back) before(p, q => { for (const u of [-1, 1]) { q.poly([[hx + u * 9 - 2, hy + 2], [hx + u * 9 + 2, hy + 2], [hx + u * 7 + 2, 74 + d], [hx + u * 7 - 2, 76 + d]], u < 0 ? snow : robe); q.line(hx + u * 9, hy + 5, hx + u * 7, 73 + d, dusk) } })
    before(p, q => {
      if (back) { q.poly([[cx - 21, 65 + d], [cx - 11, 53 + d], [cx + 11, 53 + d], [cx + 21, 65 + d], [cx + 8, 66 + d], [cx, 73 + d], [cx - 8, 66 + d]], round(cx, 61 + d, 20, 11, glint, gold, rust)); return }
      for (const u of [-1, 1]) q.poly([[cx + u * 9, 52 + d], [cx + u * 22, 65 + d], [cx + u * 11, 65 + d], [cx + u * 7, 77 + d], [cx + u * 2, 77 + d], [cx + u * 6, 62 + d]], (x, y) => (u < 0 ? ((x + y) % 7 < 2 ? gold : glint) : (x - y + 200) % 7 < 2 ? rust : gold))
      q.rect(cx - 9, 73 + d, 8, 7, gold); q.rect(cx + 1, 73 + d, 8, 7, gold); q.rect(cx - 9, 73 + d, 18, 1, glint); q.rect(cx - 9, 79 + d, 18, 1, rust); q.rect(cx - 1, 74 + d, 2, 6, rust)
    }); miter()
  } },

  /** It claws its way along on its belly: a screaming rotten head with strings of wet hair, a torn coat of dark wine red with black cuffs, one elbow up by its ear, and long yellow fingers that feel for the next cobble. One has come loose. */
  gravecrawler: { w: 108, h: 58, body: 42, paint(p, view, step) {
    const s = legs(step), back = view === 'back', side = view === 'side', a = (step * Math.PI) / 2, e = back ? -1 : 1, cx = 54 - e * 2, X = (u: number) => cx + e * u, d = sink(step), roll = Math.sin(a) * 1.5
    const wine = hex('#6a2c38'), rose = hex('#964850'), dark = hex('#3a1a26'), cuff = hex('#2c282e'), cuffHi = hex('#4f4a50'), rot = hex('#cf9a58'), pus = hex('#f0cd88'), sore = hex('#84502e'), hair = hex('#7a6240'), wet = hex('#b39a62'), muck = hex('#44351f'), blue = hex('#323850'), slate = hex('#4c5674'), navy = hex('#1f2236')
    const coat = (x: number, y: number, rx: number, ry: number) => round(x, y, rx, ry, rose, wine, dark)
    const hand = (x: number, y: number, o: number, reach: number, along = false) => before(p, q => {
      q.ellipse(x, y, 5.6, 4, round(x, y, 6, 4, pus, rot, sore))
      for (let i = 0; i < 4; i++) { const k: Pt = along ? [x + 7 + i * 0.6, y - 2 + i * 1.4] : [x - 5 + i * 3.4 + o, y + 3 - (i % 3 ? 0 : 1)], t: Pt = along ? [x + 11 + reach - Math.abs(i - 1), y + 0.5 + i * 1.3] : [x - 7 + i * 4.4 + o * 2, y + 6 + reach * 0.6 - (i % 3 ? 0 : 1.5)]; limb(q, [[x + (along ? 3 : -3 + i * 2), y + (along ? -1 + i : 1)], k, t], 2.4, i % 2 ? rot : pus, 1.8); q.rect(t[0] - 0.5, t[1], 1, 1, hex('#5a1e1c')) }
    })
    const upper = (at: Pt[], torn: boolean) => before(p, q => { const [S, E, H] = at; limb(q, [S, E], 13, coat((S[0] + E[0]) / 2, (S[1] + E[1]) / 2, 11, 9), 11); if (torn) { q.ellipse(E[0] - 0.5, E[1] - 3, 6, 4.4, round(E[0], E[1] - 3, 6, 4, pus, rot, sore)) } else { q.ellipse(S[0] + (E[0] - S[0]) * 0.6, S[1] + (E[1] - S[1]) * 0.6 - 2, 3, 2, dark); q.ellipse(S[0] + (E[0] - S[0]) * 0.6, S[1] + (E[1] - S[1]) * 0.6 - 2, 2, 1.2, rot) }
      const c: Pt = [E[0] + (H[0] - E[0]) * 0.22, E[1] + (H[1] - E[1]) * 0.22 + 1], m: Pt = [E[0] + (H[0] - E[0]) * 0.72, E[1] + (H[1] - E[1]) * 0.72]; limb(q, [m, H], 7, rot, 6); limb(q, [c, m], 12, round((c[0] + m[0]) / 2, (c[1] + m[1]) / 2, 8, 8, cuffHi, cuff, hex('#1a171c')), 10); for (const u of [-3, 0, 3]) q.poly([[m[0] + u - 2, m[1] + 2], [m[0] + u + 2, m[1] + 2], [m[0] + u, m[1] + 7]], cuff) })
    const brick = (x: number, y: number) => before(p, q => { q.poly([[x - 7, y - 6], [x + 5, y - 8], [x + 9, y - 3], [x + 8, y + 3], [x - 4, y + 4], [x - 8, y]], hex('#8a6038')); q.poly([[x - 7, y - 6], [x + 5, y - 8], [x + 9, y - 3], [x - 3, y - 2]], hex('#bd8c54')); q.line(x - 3, y - 2, x - 4, y + 3, hex('#5f4026')); q.rect(x - 1, y - 6, 2, 1, hex('#8a6038')) })
    const strings = (q: Pixels, at: [number, number, number][], y: number) => at.forEach(([x, long, lean], i) => lock(q, [[x, y], [x + lean * 0.5 + roll * 0.4, y + long * 0.5], [x + lean + roll * (i % 2 ? 1 : -0.6), y + long]], 3.6, wet, hair, muck, 1))
    if (side) {
      const hx = 74, hy = 20 + d, drag = s * 2
      before(p, q => { limb(q, [[36, 42], [24, 50 - s], [11 - drag, 52]], 9, blue, 6); q.poly([[8 - drag, 47], [14 - drag, 46], [15 - drag, 55], [9 - drag, 55]], muck) })
      upper([[62, 30 + d], [72, 40], [80 - s * 5, 48]], false); hand(83 - s * 5, 51, 0, 2 - s, true)
      before(p, q => { q.poly([[66, 17 + d], [72, 26 + d], [70, 40 + d], [54, 48], [36, 53], [28, 50], [30, 40], [40, 28 + d], [54, 18 + d]], coat(52, 34, 24, 18)); for (const [x, l] of [[34, 5], [41, 3], [49, 5], [57, 2]]) q.poly([[x - 4, 48], [x + 4, 46], [x + roll, 50 + l]], dark); q.poly([[42, 27 + d], [48, 23 + d], [49, 28 + d], [44, 32 + d]], dark); q.line(44, 28 + d, 47, 26 + d, rot, 1); q.line(56, 20 + d, 48, 44, dark); q.line(40, 32, 36, 48, dark) })
      before(p, q => { limb(q, [[34, 47], [20 + s, 51], [12 + drag, 53]], 9, round(24, 49, 14, 5, slate, blue, navy), 7); q.poly([[9 + drag, 46], [15 + drag, 47], [15 + drag, 56], [10 + drag, 56]], hex('#5c4630')) })
      before(p, q => {
        q.ellipse(hx, hy, 10.5, 10, round(hx, hy, 11, 11, pus, rot, sore)); q.poly([[hx - 4, hy + 4], [hx + 2, hy + 3], [hx + 10, hy + 17 + d], [hx + 6, hy + 20 + d], [hx - 1, hy + 13]], sore); q.poly([[hx + 1, hy + 4], [hx + 11, hy + 4], [hx + 9, hy + 16 + d], [hx + 3, hy + 12]], hex('#2a0f12'))
        for (const u of [4, 7, 10]) q.rect(hx + u, hy + 4, 2, 2, hex('#efe2b8')); q.ellipse(hx + 5, hy + 12 + d, 2, 1.6, hex('#8a3234')); for (const u of [5, 8]) q.rect(hx + u, hy + 14 + d, 2, 2, hex('#efe2b8')); q.ellipse(hx + 5, hy - 2, 3.4, 3.2, hex('#2a1512')); q.rect(hx + 5, hy - 3, 2, 2, WHITE); q.line(hx + 1, hy - 6, hx + 9, hy - 4, sore); q.rect(hx + 10, hy + 1, 1, 2, hex('#2a1512'))
      })
      before(p, q => { q.poly([[hx - 11, hy + 3], [hx - 10, hy - 6], [hx - 3, hy - 12], [hx + 4, hy - 11], [hx + 8, hy - 7], [hx + 1, hy - 7], [hx - 3, hy + 1]], round(hx, hy, 12, 12, wet, hair, muck)); strings(q, [[hx - 9, 18, -4], [hx - 6, 20, -1], [hx - 3, 17, 1]], hy - 3) })
      brick(96, 52); upper([[55, 28 + d], [50 + s * 4, 42], [63 + s * 7, 48]], true); hand(67 + s * 7, 51, 0, 2 + s, true); return
    }
    const hx = X(-1), hy = 24 + d + (back ? -7 : 0)
    const legsAway = () => { for (const u of [-1, 1]) before(p, q => { const x = X(u * 8 + (back ? 0 : -8)), k = back ? 1 : 0; limb(q, k ? [[x, 36], [x + e * u * 5, 46], [x + e * u * 7 + roll, 50 + u * s]] : [[x, 16], [x - 4, 9 + u * s], [x - 7, 7 + u * s]], k ? 11 : 8, round(x, k ? 42 : 9, 10, 10, slate, blue, navy), k ? 10 : 6); if (k) { q.ellipse(x + e * u * 7 + roll, 50 + u * s, 5.6, 5.4, hex('#5c4630')); q.ellipse(x + e * u * 7 + roll, 51 + u * s, 3.6, 3.6, hex('#826443')); q.rect(x + e * u * 7 + roll - 2, 50 + u * s, 4, 1, muck) } }) }
    const armL = () => { upper([[X(-13), 27 + d], [X(-31), 35 + d], [X(-25 + s), 46 + s * 2]], false); hand(X(-24 + s), 47 + s * 2, e, 2 + s) }, armR = () => { brick(X(40), 52); upper([[X(13), 24 + d], [X(33), 17 + d], [X(28), 43 - s * 2]], true); hand(X(26), 46 - s * 2, -e, 2 - s) }
    const trunk = () => before(p, q => { const x = X(-5); q.ellipse(x, 23 + d, 23, 15, coat(x, 23 + d, 23, 15)); q.poly([[x - 21, 26], [x + 23, 26], [x + 20, 42], [x + 8, 39], [x - 2, 44], [x - 12, 38], [x - 20, 43]], dark); q.poly([[x - e * 15, 16 + d], [x - e * 10, 12 + d], [x - e * 8, 17 + d], [x - e * 13, 20 + d]], dark); q.line(x - e * 13, 17 + d, x - e * 10, 15 + d, rot, 2); if (back) { q.line(x, 9 + d, x + roll, 38, dark, 2); q.line(x - 12, 18, x - 15, 34, dark); q.line(x + 12, 18, x + 15, 34, dark) } })
    if (back) {
      before(p, q => { q.ellipse(hx, hy, 10.5, 10, round(hx, hy, 11, 11, wet, hair, muck)) }); armL(); armR(); trunk(); legsAway()
      before(p, q => { q.ellipse(hx, hy - 2, 10.5, 9, round(hx, hy, 11, 11, wet, hair, muck)); strings(q, [[hx - 8, 16, -3], [hx - 4, 18, -1], [hx, 17, 0], [hx + 4, 19, 1], [hx + 7, 15, 3]], hy - 2) }); return
    }
    legsAway(); trunk(); armR(); armL()
    before(p, q => {
      const t = roll; q.ellipse(hx, hy, 11, 12, round(hx, hy, 11, 13, pus, rot, sore)); q.poly([[hx - 9, hy + 4], [hx + 9, hy + 4], [hx + 7 + t * 0.4, hy + 18 + d], [hx + 3, hy + 21 + d], [hx - 4, hy + 21 + d], [hx - 7 + t * 0.4, hy + 18 + d]], (u, v) => (v > hy + 17 + d ? sore : u < hx - 4 ? rot : sore))
      q.poly([[hx - 6, hy + 7], [hx - 2, hy + 5], [hx + 2, hy + 5], [hx + 6, hy + 7], [hx + 5, hy + 16 + d], [hx + 2, hy + 18 + d], [hx - 3, hy + 18 + d], [hx - 5, hy + 16 + d]], hex('#2a0f12')); q.ellipse(hx, hy + 15 + d, 2.6, 2, hex('#8a3234'))
      for (const u of [-5, -2, 1, 4]) q.rect(hx + u - (u > 0 ? 1 : 0), hy + 7 - (Math.abs(u) < 3 ? 1 : 0), 2, 3, hex('#efe2b8')); for (const u of [-4, -1, 2]) q.rect(hx + u, hy + 15 + d, 2, 2, hex('#efe2b8'))
      for (const u of [-1, 1]) { q.ellipse(hx + u * 4.6, hy - 1, 3.6, 3.6, hex('#2a1512')); q.rect(hx + u * 4.6 - 1, hy - 1, 2, 2, WHITE); q.line(hx + u * 9, hy - 6, hx + u * 2, hy - 3, sore) } q.rect(hx - 1, hy + 2, 1, 2, hex('#2a1512')); q.rect(hx + 1, hy + 2, 1, 2, hex('#2a1512')); q.line(hx - 7, hy + 4, hx - 5, hy + 8, sore)
    })
    before(p, q => { q.poly([[hx - 12, hy + 2], [hx - 10, hy - 8], [hx - 3, hy - 13], [hx + 5, hy - 12], [hx + 11, hy - 6], [hx + 12, hy + 2], [hx + 8, hy - 5], [hx + 2, hy - 9], [hx - 3, hy - 8], [hx - 8, hy - 4]], round(hx, hy - 2, 12, 12, wet, hair, muck)); strings(q, [[hx - 11, 19, -2], [hx - 8, 11, -1], [hx + 8, 14, 1], [hx + 11, 21, 1]], hy - 2); strings(q, [[hx - 3, 6, -2], [hx + 3, 7, 1]], hy - 10) })
  } },

  /** A horned devil the color of old embers, all claws and elbows, on a lean hound of hell: it rides with one arm flung back and the chains of the bridle in the other, and the hound runs head down with a skull's pale brow, a furnace in its jaws and its feet on fire. */
  hellrider: { w: 124, h: 108, body: 43, glow: 0.14, paint(p, view, step) {
    const s = legs(step), d = sink(step), foot = 106, back = view === 'back', side = view === 'side', a = (step * Math.PI) / 2, e = back ? -1 : 1, cx = 62, X = (u: number) => cx + e * u, w = Math.sin(a)
    const hide = hex('#6e4238'), warm = hex('#a86c50'), soot = hex('#38212a'), red = hex('#7a3026'), flush = hex('#b45a3a'), ash = hex('#3c181e'), horn = hex('#54403e'), tip = hex('#a08878'), bone = hex('#d8cfc2'), chalk = hex('#f7f0e0'), stone = hex('#8b7f7c'), heat = hex('#ff9a2e'), white = hex('#fff2a0'), claw = hex('#241a20')
    const beast = (x: number, y: number, rx: number, ry: number) => round(x, y, rx, ry, warm, hide, soot), devil = (x: number, y: number, rx: number, ry: number) => round(x, y, rx, ry, flush, red, ash)
    const paw = (at: Pt[], far: number, seed: number) => { before(p, q => { const [u, v] = at[0]; limb(q, at, 12, (x, y) => lit(beast(u, v + 10, 7, 20)(x, y), far), 5); const t = at[at.length - 1]; q.ellipse(t[0] + (side ? 2 : 0), t[1] - 2, 5, 3, lit(soot, far)) }); const t = at[at.length - 1]; before(p, q => blaze(q, t[0], foot - 1 - Math.max(0, (foot - 3 - t[1]) * 0.6), 10, far < 1 ? 20 : 25, step, seed)) }
    const claws = (x: number, y: number, dx: number, dy: number) => before(p, q => { q.ellipse(x, y, 4.4, 4.4, devil(x, y, 5, 5)); for (let i = 0; i < 4; i++) { const f = -0.9 + i * 0.6 + w * 0.1, c = Math.cos(f), n = Math.sin(f), u = dx * c - dy * n, v = dx * n + dy * c; limb(q, [[x + u * 3, y + v * 3], [x + u * 8, y + v * 8], [x + u * 10 - v * 3 * (i < 2 ? -1 : 1) * 0.6, y + v * 10 + 3]], 2.6, i % 2 ? red : ash, 1.5); q.rect(x + u * 10 - v * 2 * (i < 2 ? -1 : 1) * 0.6, y + v * 10 + 2, 2, 2, claw) } })
    const arm = (at: Pt[], far = 1) => before(p, q => { limb(q, at, 10, (x, y) => lit(devil((at[0][0] + at[1][0]) / 2, (at[0][1] + at[1][1]) / 2, 9, 10)(x, y), far), 6.5); q.poly([[at[1][0] - 3, at[1][1] - 3], [at[1][0] + 2, at[1][1] - 9], [at[1][0] + 3, at[1][1]]], horn) })
    const horns = (q: Pixels, x: number, y: number) => { for (const u of [-1, 1]) band(q, [[x + u * 6, y - 5], [x + u * 13, y - 11], [x + u * 12, y - 20], [x + u * 7, y - 26]], t => 7.5 - t * 6, (v, t) => (t > 0.75 ? tip : Math.sin(t * 24) > 0.55 ? soot : v * u < -0.2 ? horn : lit(horn, 1.35))) }
    const head = (x: number, y: number) => { before(p, q => { if (side) { band(q, [[x - 5, y - 6], [x - 13, y - 13], [x - 12, y - 22], [x - 5, y - 27]], t => 7.5 - t * 6, (v, t) => (t > 0.75 ? tip : Math.sin(t * 24) > 0.55 ? soot : v > 0.2 ? horn : lit(horn, 1.35))); band(q, [[x + 3, y - 8], [x + 1, y - 16], [x + 5, y - 23], [x + 11, y - 26]], t => 6.5 - t * 5, (v, t) => (t > 0.75 ? tip : Math.sin(t * 24) > 0.55 ? soot : v > 0.2 ? soot : horn)) } else horns(q, x, y) })
      before(p, q => {
        if (side) { q.poly([[x - 5, y - 1], [x - 17, y - 7], [x - 7, y + 5]], red); q.poly([[x - 7, y - 1], [x - 14, y - 5], [x - 7, y + 3]], ash); q.ellipse(x, y, 10, 10, devil(x, y, 10, 10)); q.poly([[x + 4, y - 2], [x + 13, y + 5], [x + 11, y + 10], [x + 4, y + 14], [x - 3, y + 9]], red); q.poly([[x + 2, y - 4], [x + 10, y - 2], [x + 9, y + 2], [x + 3, y + 1]], ash); q.rect(x + 5, y - 2, 4, 3, heat); q.rect(x + 7, y - 2, 1, 2, white); q.line(x + 4, y + 9, x + 11, y + 7, claw); for (const u of [6, 9]) q.rect(x + u, y + 8, 1, 2, chalk); q.line(x - 2, y - 8, x + 5, y - 6, flush); return }
        for (const u of [-1, 1]) q.poly([[x + u * 8, y - 3], [x + u * 19, y - 8], [x + u * 9, y + 5]], u < 0 ? flush : red)
        q.ellipse(x, y - 1, 10, 10, devil(x, y, 10, 11)); q.poly([[x - 8, y + 2], [x + 8, y + 2], [x + 3, y + 14], [x - 3, y + 14]], (u) => (u > x + 3 ? ash : red)); if (back) { q.line(x, y - 9, x, y + 8, ash, 2); return }
        for (const u of [-1, 1]) { q.poly([[x + u * 9, y - 4], [x + u, y], [x + u * 2, y + 3], [x + u * 8, y + 2]], ash); q.rect(x + u * 5 - 2, y - 1, 4, 3, heat); q.rect(x + u * 5 - 1, y - 1, 2, 2, white); q.line(x + u * 8, y - 5, x + u * 2, y - 2, flush); q.line(x + u * 6, y + 5, x + u * 3, y + 9, ash) } q.rect(x - 1, y + 2, 2, 4, flush); q.rect(x - 4, y + 8, 8, 1, claw); for (const u of [-4, -1, 2]) q.rect(x + u, y + 9, 1, 2, chalk)
      }) }
    const spine = (q: Pixels, at: Pt[]) => lock(q, at, 5, warm, hide, soot, 1.4)
    if (side) {
      const hx = 97, hy = 73 + d * 2 + w
      paw([[33, 66 + d], [26 + s * 5, 82], [33 + s * 9, 90], [26 + s * 11, foot - 4 - (s > 0 ? 4 : 0)]], 0.66, 1); paw([[75, 70 + d], [80 - s * 7, 84], [76 - s * 12, foot - 4 - (s < 0 ? 4 : 0)]], 0.66, 3)
      before(p, q => spine(q, [[22, 62 + d], [9, 54 + w], [7, 40], [13, 28 - w * 2], [9, 15 - w * 2]]))
      before(p, q => { q.poly([[20, 58 + d], [34, 50 + d], [56, 55 + d], [76, 48 + d], [88, 56 + d], [86, 74 + d], [72, 83 + d], [52, 72 + d], [34, 78 + d], [20, 72 + d]], beast(54, 64 + d, 36, 17)); for (let i = 0; i < 5; i++) q.line(62 + i * 4, 62 + d, 59 + i * 4, 76 + d - i % 2 * 2, soot); for (let i = 0; i < 4; i++) q.poly([[24 + i * 6, 55 + d - i], [29 + i * 6, 54 + d - i], [24 + i * 6, 49 + d - i]], horn) })
      // Its head: a pale ridged brow, and the jaws open on the fire inside.
      before(p, q => limb(q, [[80, 60 + d], [89, 64 + d], [hx - 2, hy]], 19, beast(86, 64 + d, 12, 14), 15))
      before(p, q => {
        q.poly([[hx - 9, hy + 2], [hx + 2, hy + 8], [hx + 8, hy + 17], [hx + 1, hy + 23], [hx - 6, hy + 15]], hide); q.poly([[hx - 2, hy + 5], [hx + 18, hy + 7], [hx + 9, hy + 18], [hx + 3, hy + 14]], heat); q.poly([[hx + 2, hy + 7], [hx + 14, hy + 8], [hx + 7, hy + 14]], white)
        q.poly([[hx - 12, hy - 6], [hx, hy - 10], [hx + 12, hy - 3], [hx + 21, hy + 6], [hx + 19, hy + 11], [hx + 8, hy + 7], [hx - 8, hy + 6]], beast(hx, hy, 14, 10)); q.poly([[hx - 6, hy - 9], [hx + 2, hy - 13], [hx + 13, hy - 4], [hx + 22, hy + 6], [hx + 18, hy + 7], [hx + 8, hy]], (u, v) => ((u + v) % 5 === 0 ? stone : v < hy - 5 + (u - hx) * 0.55 ? chalk : bone)); q.poly([[hx - 7, hy - 8], [hx - 13, hy - 17], [hx + 1, hy - 11]], bone); q.poly([[hx + 1, hy - 11], [hx - 1, hy - 19], [hx + 7, hy - 8]], stone)
        q.ellipse(hx + 3, hy, 3.4, 2.6, soot); q.rect(hx + 2, hy - 1, 4, 2, heat); q.rect(hx + 4, hy - 1, 1, 1, white); for (const [u, v] of [[9, 8], [13, 9], [17, 10]]) q.poly([[hx + u - 1, hy + v - 1], [hx + u + 2, hy + v - 1], [hx + u, hy + v + 4]], chalk); for (const [u, v] of [[6, 15], [9, 16]]) q.poly([[hx + u - 1, hy + v + 2], [hx + u + 2, hy + v + 2], [hx + u + 1, hy + v - 2]], chalk)
      })
      const grip: Pt = [102, 43 + d + w * 2], back0: Pt = [31, 25 - w * 2]
      arm([[69, 43 + d], [86, 33 + d], grip], 0.85); before(p, q => { chain(q, [[grip[0], grip[1]], [106, 56], [hx + 4, hy - 8]]); chain(q, [[80, 50 + d], [85, 66 + d], [82, 81 + d]]); chain(q, [grip, [94, 55], [82, 56 + d]]) }); claws(grip[0], grip[1], 0.5, 0.86)
      paw([[30, 66 + d], [36 - s * 6, 80], [27 - s * 9, 90], [33 - s * 12, foot - 4 - (s < 0 ? 4 : 0)]], 1, 0); paw([[74, 74 + d], [82 + s * 7, 86], [78 + s * 13, foot - 4 - (s > 0 ? 4 : 0)]], 1, 2)
      before(p, q => { q.poly([[46, 57 + d], [44, 43 + d], [54, 32 + d], [68, 32 + d], [76, 41 + d], [72, 51 + d], [62, 60 + d]], devil(60, 45 + d, 17, 16)); for (let i = 0; i < 3; i++) q.line(60 + i, 46 + d + i * 4, 70 - i * 2, 44 + d + i * 4, ash) })
      before(p, q => { limb(q, [[54, 57 + d], [72, 63 + d], [62, 78 + d], [68, 82 + d]], 12, devil(64, 64 + d, 12, 16), 6); for (const u of [0, 3]) q.rect(68 + u, 83 + d, 2, 3, claw) })
      head(77, 34 + d); arm([[52, 39 + d], [39, 30 + d], back0]); claws(back0[0], back0[1], -0.96, 0.1); return
    }
    const L: Pt = [X(-39), 25 - w * 2], R: Pt = [X(37), 52 + d + w * 2], ry = 36 + d
    const arms = () => { arm([[X(-12), 46 + d], [X(-27), 35 + d], L]); claws(L[0], L[1], -e * 0.9, -0.3); arm([[X(12), 46 + d], [X(30), 38 + d], R], 0.85) }
    const rider = () => { before(p, q => { q.poly([[cx - 16, 42 + d], [cx - 7, 38 + d], [cx + 7, 38 + d], [cx + 16, 42 + d], [cx + 13, 56 + d], [cx + 8, 68 + d], [cx - 8, 68 + d], [cx - 13, 56 + d]], devil(cx, 52 + d, 16, 16)); if (back) { for (let i = 0; i < 4; i++) q.rect(cx - 1, 46 + d + i * 5, 3, 3, flush) } else { q.line(cx, 46 + d, cx, 66 + d, ash); q.line(cx - 9, 52 + d, cx + 9, 52 + d, ash); q.line(cx - 6, 58 + d, cx + 6, 58 + d, ash) } }); for (const u of [-1, 1]) before(p, q => { limb(q, [[cx + u * 8, 64 + d], [cx + u * 21, 69 + d], [cx + u * 18, 84 + d]], 12, devil(cx + u * 16, 72 + d, 11, 14), 6); q.rect(cx + u * 18 - 3, 86 + d, 2, 3, claw); q.rect(cx + u * 18 + 1, 86 + d, 2, 3, claw) }) }
    if (back) {
      arms(); before(p, q => chain(q, [R, [X(32), 66], [X(14), 70 + d]])); claws(R[0], R[1], e * 0.4, 0.9)
      head(cx, ry); before(p, q => q.ellipse(cx, 76 + d, 17, 16, beast(cx, 76 + d, 17, 16))); rider()
      for (const u of [-1, 1]) paw([[cx + u * 9, 74 + d], [cx + u * 15, 86], [cx + u * 12, foot - 4 - (u * s > 0 ? 5 : 0)]], u > 0 ? 0.85 : 1, u + 1)
      before(p, q => { q.ellipse(cx, 76 + d, 9, 9, beast(cx, 76 + d, 10, 10)); spine(q, [[cx, 72 + d], [cx + 9, 84 + w], [cx + 24, 80], [cx + 32, 66 - w * 2], [cx + 28 + w, 56]]) }); return
    }
    before(p, q => spine(q, [[X(-10), 70], [X(-28), 72 + w], [X(-36), 60], [X(-32), 48 - w * 2], [X(-36), 42]]))
    before(p, q => q.ellipse(cx, 72 + d, 17, 16, beast(cx, 72 + d, 17, 16))); arms(); rider()
    for (const u of [-1, 1]) paw([[cx + u * 11, 76 + d], [cx + u * 17, 88], [cx + u * 15, foot - 4 - (u * s > 0 ? 5 : 0)]], u > 0 ? 0.85 : 1, u + 1)
    head(cx, ry)
    const hx = cx + w, hy = 76 + d * 2
    before(p, q => { chain(q, [[R[0], R[1]], [X(33), 68], [hx + 10, hy + 4]]); chain(q, [[R[0] - 3, R[1]], [X(22), 62], [hx - 8, hy - 2]]) }); claws(R[0], R[1], e * 0.4, 0.9)
    before(p, q => {
      q.poly([[hx - 9, hy + 6], [hx + 9, hy + 6], [hx + 6, hy + 23 + d], [hx - 6, hy + 23 + d]], hide); q.poly([[hx - 7, hy + 9], [hx + 7, hy + 9], [hx + 5, hy + 20 + d], [hx - 5, hy + 20 + d]], heat); q.ellipse(hx, hy + 14, 3.6, 4, white); for (const u of [-5, 3]) q.poly([[hx + u, hy + 21 + d], [hx + u + 3, hy + 21 + d], [hx + u + 1, hy + 16 + d]], chalk)
      for (const u of [-1, 1]) q.poly([[hx + u * 5, hy - 7], [hx + u * 15, hy - 17], [hx + u * 11, hy - 1]], u < 0 ? bone : stone)
      q.poly([[hx - 12, hy - 4], [hx - 6, hy - 11], [hx + 6, hy - 11], [hx + 12, hy - 4], [hx + 10, hy + 4], [hx + 7, hy + 11], [hx - 7, hy + 11], [hx - 10, hy + 4]], beast(hx, hy, 12, 12)); q.poly([[hx - 7, hy - 10], [hx, hy - 14], [hx + 7, hy - 10], [hx + 4, hy], [hx + 6, hy + 9], [hx - 6, hy + 9], [hx - 4, hy]], (u, v) => (v % 4 === 0 && Math.abs(u - hx) < 4 ? stone : u > hx + 2 ? bone : chalk))
      for (const u of [-1, 1]) { q.ellipse(hx + u * 7.5, hy - 1, 3.2, 2.8, soot); q.rect(hx + u * 7.5 - 2, hy - 1, 3, 2, heat); q.set(hx + u * 7.5 - 1, hy - 1, white); q.rect(hx + u * 3 - 1, hy + 6, 2, 2, soot); q.poly([[hx + u * 5 - 2, hy + 9], [hx + u * 5 + 2, hy + 9], [hx + u * 5, hy + 15]], chalk) }
    })
  }, spark(p, view, step) { for (let i = 0; i < 12; i++) { const t = (chance(i) + step / 4) % 1, x = view === 'side' ? 16 + chance(i + 20) * 84 : 34 + chance(i + 20) * 56; p.set(x + Math.sin(step + i) * 1.5, 96 - t * 42, t > 0.6 ? hex('#e2501e') : hex('#ffc23c')) } } },

  /** A drowned-looking ghost of pale green light that lopes on its long arms: its head lolls quite sideways with the mouth agape and two round dark eyes one over the other, its fingers are as thick as roots, and leaves and tendrils grow where the rest of it should be. */
  stranglerootGeist: { w: 112, h: 88, body: 45, glow: 0.42, paint(p, view, step) {
    const s = legs(step), d = sink(step), back = view === 'back', side = view === 'side', a = (step * Math.PI) / 2, e = back ? -1 : 1, cx = 56 - e * 3, X = (u: number) => cx + e * u, w = Math.sin(a), foot = 86
    const mint = hex('#a4e8c6'), pale = hex('#e6fff2'), sea = hex('#62b595'), deep = hex('#2f7563'), leaf = hex('#4c9a7c'), dark = hex('#183f3a')
    const ghost = (x: number, y: number, rx: number, ry: number) => round(x, y, rx, ry, pale, mint, sea)
    const spike = (q: Pixels, x: number, y: number, dx: number, dy: number, half: number, f: RGB) => { const n = Math.hypot(dx, dy) || 1, u = -dy / n * half, v = dx / n * half; q.poly([[x, y], [x + dx * 0.4 + u, y + dy * 0.4 + v], [x + dx, y + dy], [x + dx * 0.4 - u, y + dy * 0.4 - v]], f); q.line(x, y, x + dx * 0.8, y + dy * 0.8, lit(f, 1.2)) }
    const tendril = (at: Pt[], f: RGB = leaf) => before(p, q => { lock(q, at, 4.6, mint, f, deep, 1.2); const c = curve(at); for (let i = 8; i < c.length - 6; i += 9) spike(q, c[i][0], c[i][1], (i % 2 ? 5 : -5), -4 + (i % 3), 1.6, i % 2 ? sea : leaf) })
    // What is left of it behind: a skirt of leaves, thinning out to roots.
    const leaves = (x: number, y: number, half: number, tall: number, lean: number) => before(p, q => { for (let r = 3; r >= 0; r--) for (let i = 0; i < 6; i++) { const u = (i - 2.5 + (r % 2) * 0.5) / 3, x0 = x + u * half * (0.6 + r * 0.15) + lean * r * 0.3, y0 = y + r * tall * 0.2; spike(q, x0, y0, u * 7 + lean + w * (r % 2 ? 1.5 : -1), tall * 0.42, 4, [mint, sea, leaf, deep][(r + (i % 2)) % 4]) } })
    // An arm in a ragged cuff of leaves, on a hand with fingers like roots.
    const arm = (at: Pt[], dir: number, far = 1) => { const [S, E, H] = at, tone = (c: RGB) => mix(c, leaf, 1 - far), shade = (x: number, y: number) => tone(ghost((S[0] + E[0]) / 2, (S[1] + H[1]) / 2, 13, 24)(x, y))
      before(p, q => { q.ellipse(S[0], S[1], 6.6, 6.6, tone(mint)); q.ellipse(S[0] - 1, S[1] - 2, 5, 4.4, tone(pale)); band(q, [S, E, [H[0], H[1] - 2]], t => 13 - 5 * Math.sin(Math.min(1, t * 1.3) * 1.57), v => { const k = v * (E[0] < S[0] ? 1 : -1); return tone(k > 0.35 ? pale : k < -0.45 ? sea : mint) }) })
      before(p, q => { for (let i = 0; i < 10; i++) { const t = 0.12 + (i / 10) * 0.72, x = E[0] + (H[0] - E[0]) * t, y = E[1] + (H[1] - E[1]) * t, o = i % 2 ? 1 : -1; spike(q, x, y, o * (11 - t * 3), -7 + (i % 3) * 2 + w * 0.8, 2.8, tone([mint, sea, leaf][i % 3])) } })
      const f = side ? [[3, 9], [8, 11], [14, 8], [13, 3]] : [[-12, 7], [-5, 11], [3, 11], [10, 7]]
      before(p, q => { q.ellipse(H[0], H[1], 6, 5, shade); f.forEach(([u, v], i) => { const m = side ? dir : 1, t: Pt = [H[0] + u * m, Math.min(foot - 2, H[1] + v)], k: Pt = [H[0] + u * m * 0.72, H[1] + v * 0.3]; limb(q, [[H[0] + u * m * 0.3, H[1]], k, t], 4.4, tone(i % 2 ? mint : pale), 3.2); q.rect(k[0], k[1] + 1, 2, 1, tone(sea)); q.rect(t[0] - 1, t[1], 2, 1, tone(leaf)) }) }) }
    /** The head in its own frame, mouth down, and then turned: a long face that is mostly mouth. */
    const head = (x: number, y: number, turn: number, squeeze: number) => before(p, q => {
      const c = Math.cos(turn), n = Math.sin(turn)
      for (let v = Math.floor(y - 30); v < y + 30; v++) for (let u = Math.floor(x - 30); u < x + 30; u++) {
        const dx = u + 0.5 - x, dy = v + 0.5 - y, m = (dx * c + dy * n) / squeeze / 1.16, k = (-dx * n + dy * c) / 1.16, wide = k < -2 ? 11 * Math.sqrt(Math.max(0, 1 - ((k + 2) / 12) ** 2)) : 11 - Math.max(0, k + 2) * 0.16 - (k > 15 ? (k - 15) * 2 : 0)
        if (k > 18 || Math.abs(m) > wide) continue
        const g = (dx * 0.5 + dy * 0.8) / 14; let f = g < -0.3 ? pale : g > 0.55 ? sea : mint
        if (!back) {
          const mu = side ? m - 3 : m, E = Math.hypot((Math.abs(mu) - 5) / 3, (k + 4) / 3.2)
          if (E < 1) f = E < 0.35 && mu < 0 === (Math.abs(mu) > 5) ? pale : dark; else if (E < 1.35) f = sea
          if (Math.abs(Math.abs(mu) - 1.4) < 0.8 && Math.abs(k - 1) < 1.1) f = deep
          const M = Math.hypot(mu / 7.4, (k - 9.5) / 6.8); if (M < 1) f = k < 6 && Math.floor(mu + 20) % 3 ? pale : k > 13.6 && Math.floor(mu + 20) % 3 ? pale : M < 0.62 && k > 9 ? sea : dark; else if (M < 1.16) f = sea
        } else if (Math.floor(m + 30) % 4 === 0) f = sea
        q.set(u, v, f)
      }
    })
    const hair = (at: Pt[][], f = mint) => before(p, q => at.forEach((l, i) => lock(q, l, 5, pale, i % 2 ? sea : f, deep, 1.4)))
    const tilt = 1.25 + w * 0.16
    if (side) {
      tendril([[34, 66], [20, 62 + w * 2], [10, 70], [15, 79], [21, 74 - w]]); leaves(40, 48 + d, 14, 36, -6); tendril([[38, 74], [24, 81], [11, 80 + w]])
      arm([[70, 46 + d], [80 - s * 3, 58 + d], [78 - s * 9, 74 - (s < 0 ? 3 : 0)]], 1, 0.74)
      before(p, q => { q.poly([[28, 56 + d], [36, 40 + d], [54, 29 + d], [72, 33 + d], [78, 44 + d], [68, 58 + d], [50, 60 + d], [34, 66 + d]], ghost(54, 46 + d, 26, 18)); for (let i = 0; i < 4; i++) q.line(52 + i * 5, 46 + d, 48 + i * 5, 57 + d, sea); for (let i = 0; i < 4; i++) q.rect(36 + i * 6, 42 + d - i * 3, 3, 2, pale) })
      hair([[[66, 24 + d], [54, 32], [46, 46 + w]], [[68, 22 + d], [58, 36], [54, 50 - w]]]); head(75, 23 + d, -0.95 + w * 0.14, 0.92); hair([[[66, 15 + d], [56, 24], [54, 42 + w]], [[70, 12 + d], [60, 18], [58, 34 - w]], [[67, 20 + d], [61, 28], [62, 38 + w]]])
      arm([[62, 45 + d], [51 + s * 4, 59 + d], [60 + s * 10, 74 - (s > 0 ? 3 : 0)]], 1); return
    }
    const L: Pt[] = [[X(-10), 45 + d], [X(-25), 56 + d], [X(-23), 73 - (s > 0 ? 4 : 0)]], R: Pt[] = [[X(22), 42 + d], [X(38), 54 + d], [X(25), 73 - (s < 0 ? 4 : 0)]]
    const rear = () => { tendril([[X(14), 62], [X(36), 66 + w], [X(46), 72], [X(42), 80], [X(36), 76 - w]]); tendril([[X(-4), 64], [X(-28), 62 - w], [X(-38), 70], [X(-34), 78], [X(-28), 73]]); leaves(X(6), 48 + d, 16, 36, 0) }
    const chest = () => before(p, q => { q.poly([[X(-15), 43 + d], [X(-4), 35 + d], [X(16), 33 + d], [X(28), 39 + d], [X(24), 53 + d], [X(12), 61 + d], [X(-4), 59 + d], [X(-13), 52 + d]], ghost(X(6), 46 + d, 22, 16)); if (back) { q.line(X(7), 38 + d, X(5), 59 + d, sea, 2); q.line(X(-6), 44 + d, X(0), 54 + d, sea); q.line(X(18), 43 + d, X(12), 54 + d, sea) } else { q.line(X(5), 44 + d, X(5), 58 + d, sea); q.line(X(-8), 46 + d, X(3), 49 + d, sea); q.line(X(20), 45 + d, X(8), 49 + d, sea); for (const v of [52, 55]) q.line(X(-4), v + d, X(14), v + d, sea) } })
    const skull = () => head(X(5), 22 + d, e * tilt, 1), fall = () => hair([[[X(14), 14 + d], [X(22), 24], [X(20), 38 + w]], [[X(10), 12 + d], [X(20), 18], [X(25), 34 - w]], [[X(13), 20 + d], [X(18), 30], [X(14), 40 + w]]])
    if (back) { arm(L, 1); arm(R, 1); skull(); chest(); fall(); hair([[[X(4), 14 + d], [X(8), 28], [X(6), 42 + w]], [[X(9), 14 + d], [X(13), 30], [X(12), 46 - w]]]); rear() } else { rear(); chest(); arm(L, 1, 0.88); arm(R, 1); skull(); fall() }
  }, spark(p, _view, step) { for (let i = 0; i < 9; i++) { const t = (chance(i) + step / 4) % 1; p.set(14 + chance(i + 9) * 72 + Math.sin(step + i), 80 - t * 46, t > 0.5 ? hex('#8fe0bb') : hex('#dffff0')) } } },
} satisfies Record<string, Beast>
