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
/** Something long and round along a curve, from one thickness to another, lit along one edge and dark along the other. */
const tube = (p: Pixels, at: Pt[], wide: number, end: number, hi: RGB, f: RGB, lo: RGB, band = 0) => {
  const c = curve(at), m = c.length - 1, r = (i: number) => Math.max(0.7, (wide + ((end - wide) * i) / m) / 2)
  c.forEach(([x, y], i) => p.ellipse(x, y, r(i), r(i), lo))
  c.forEach(([x, y], i) => p.ellipse(x - r(i) * 0.14, y - r(i) * 0.2, r(i) * 0.76, r(i) * 0.76, band && Math.floor(i / band) % 2 ? mix(f, lo, 0.35) : f))
  c.forEach(([x, y], i) => { if (r(i) > 1.6) p.ellipse(x - r(i) * 0.32, y - r(i) * 0.42, r(i) * 0.3, r(i) * 0.3, hi) })
}
/** Three tones on something round, lit from above and the left, in the colors given. */
const round = (x: number, y: number, rx: number, ry: number, hi: RGB, f: RGB, lo: RGB) => (u: number, v: number): RGB => { const k = ((u - x) / rx) * 0.5 + ((v - y) / ry) * 0.8; return k < -0.4 ? hi : k > 0.42 ? lo : f }
/** Light that stands behind everything painted: only where nothing is yet. */
const behind = (p: Pixels, cx: number, cy: number, r: number, f: (k: number, x: number, y: number) => RGB | null) => {
  for (let y = Math.max(1, Math.floor(cy - r)); y <= Math.min(p.h - 2, cy + r); y++) for (let x = Math.max(1, Math.floor(cx - r)); x <= Math.min(p.w - 2, cx + r); x++) {
    const k = Math.hypot(x + 0.5 - cx, y + 0.5 - cy) / r; if (k > 1 || p.solid(x, y)) continue
    const c = f(k, x, y); if (c) p.set(x, y, c)
  }
}
/** The edge of everything painted that faces a light, made pale. */
const rim = (p: Pixels, dirs: Pt[], f: RGB, t: number) => {
  const on: Pt[] = []
  for (let y = 1; y < p.h - 1; y++) for (let x = 1; x < p.w - 1; x++) if (p.solid(x, y) && dirs.some(([u, v]) => !p.solid(x + u, y + v))) on.push([x, y])
  for (const [x, y] of on) { const k = (y * p.w + x) * 4; p.set(x, y, mix([p.data[k], p.data[k + 1], p.data[k + 2]], f, t)) }
}
/** A lotus wide open: pointed petals in two rows, cream with a blush at the tips, a little gold in the middle. */
const lotus = (p: Pixels, x: number, y: number, r: number) => before(p, q => {
  const cream = hex('#fdeed6'), blush = hex('#e7ab9c'), shade = hex('#e9cfae')
  const petal = (u: number, v: number, wide: number, f: RGB) => { const l = Math.hypot(u, v), nx = -v / l, ny = u / l, at = (k: number): Pt[] => [[x, y + 1], [x + u * 0.55 * r + nx * (wide + k), y + v * 0.55 * r + ny * (wide + k)], [x + u * r, y + v * r], [x + u * 0.55 * r - nx * (wide + k), y + v * 0.55 * r - ny * (wide + k)]]; q.poly(at(1), lit(blush, 0.82)); q.poly(at(0), f); q.set(x + u * r * 0.86, y + v * r * 0.86, blush) }
  const m = r * 0.26
  for (const [u, v] of [[-0.62, -1.05], [0.62, -1.05], [0, -1.3]]) petal(u, v, m, shade)
  for (const [u, v] of [[-1.15, -0.7], [1.15, -0.7]]) petal(u, v, m, cream)
  q.ellipse(x, y - r * 0.4, r * 0.34, r * 0.3, hex('#eeb83e')); q.set(x - 1, y - r * 0.5, hex('#ffe89a'))
  for (const [u, v] of [[-1.35, -0.12], [1.35, -0.12], [-0.6, 0.22], [0.6, 0.22]]) petal(u, v, m, cream)
})

/** Zendikar. */
export const ZENDIKAR = {
  /** A cobra reared up against a full moon, its hood spread and shining gold, green and violet like oil on water, the green coils slung over a dead branch, and pale lotuses open all about below. */
  lotusCobra: { w: 84, h: 82, body: 44, glow: 0.14, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', a = (step * Math.PI) / 2, w = Math.sin(a) * 1.5, d = sink(step), e = back ? -1 : 1, cx = 42, X = (u: number) => cx + e * u
    const green = hex('#7d9a45'), leaf = hex('#c3d77e'), deep = hex('#41552c'), dusk = hex('#263420'), bark = hex('#4a382e'), gold = hex('#f2b84a'), amber = hex('#c9772c'), violet = hex('#b9a0d6'), lime = hex('#cfd85e')
    const branch = () => { bar(p, [X(-39), 47], [X(38), 59], 5, slab(bark, 0, 120), 4); bar(p, [X(-39), 46], [X(38), 58], 1.4, hex('#7c6250')); limb(p, [[X(-33), 47], [X(-38), 41], [X(-37), 36]], 2.6, bark, 1.2); limb(p, [[X(31), 57], [X(37), 50], [X(36), 45]], 2.6, bark, 1.2) }
    // One turn of the body over the branch.
    const loop = (x: number, y: number, rx: number, ry: number, t = 1) => before(p, q => { q.ellipse(x, y, rx, ry, (u, v) => { const k = (u - x) / rx * 0.75 * 1 + (v - y) / ry * 0.55, m = (Math.round(u) + Math.round(v * 1.5)) % 5 === 0; const f = k < -0.5 ? leaf : k > 0.35 ? deep : k > 0.62 ? dusk : green; return lit(m ? lit(f, 0.86) : f, t) }) })
    const pond = () => { lotus(p, X(-29), 76, 8); lotus(p, X(23), 76, 8.5); lotus(p, X(-12), 78, 6); lotus(p, X(6), 78, 5.5); if (!back) before(p, q => { q.poly([[36 + cx, 65], [39 + cx, 71], [36.5 + cx, 75], [34 + cx, 71]], hex('#d99a92')); q.line(36 + cx, 67, 35 + cx, 72, hex('#fbe0cc')); q.rect(36 + cx, 75, 1, 4, deep) }) }
    const sheen = (u: number, t: number): RGB => t < 0.1 ? green : Math.abs(u) > 0.78 ? (t > 0.72 ? amber : green) : t > 0.66 ? (Math.abs(u) > 0.5 ? amber : gold) : Math.abs(u) > 0.48 ? violet : t < 0.42 ? lime : mix(lime, hex('#ffe27e'), 0.75)
    if (side) {
      branch(); loop(20, 54 + w * 0.4, 6, 13); loop(27, 56 - w * 0.4, 6.5, 14); loop(35, 58 + w * 0.4, 6.5, 14)
      const hx = 56 + w, hy = 15 + d
      // The neck comes up out of the coils in one long bow; the hood is a blade seen from its edge.
      before(p, q => { tube(q, [[36, 66], [45, 69], [51, 61], [49, 46], [48, 30 + d], [hx - 6, hy + 3]], 11, 8, leaf, green, deep, 5) })
      before(p, q => { const sp: Pt[] = curve([[hx - 7, hy - 3], [hx - 15, hy + 10], [hx - 13, hy + 22], [hx - 8, hy + 35]]), bl: Pt[] = curve([[hx - 3, hy + 42], [hx + 1, hy + 24], [hx + 3, hy + 11], [hx + 1, hy + 2]]); q.poly([...sp, ...bl], (x, y) => { const t = (y - hy + 3) / 44, l = hx - 14 + Math.abs(t - 0.35) * 14, k = (x - l) / 17; return k < 0.3 ? (Math.round(x + y) % 4 === 0 ? deep : green) : k < 0.42 ? leaf : k < 0.56 ? violet : Math.round(y) % 4 === 0 ? amber : t < 0.45 ? lime : gold }) })
      before(p, q => { q.poly([[hx - 8, hy + 2], [hx - 7, hy - 4], [hx - 1, hy - 7], [hx + 5, hy - 5], [hx + 12, hy - 1], [hx + 12, hy + 2], [hx + 6, hy + 5], [hx - 2, hy + 6]], (_, y) => y < hy - 3 ? leaf : y > hy + 2 ? gold : green); q.line(hx + 3, hy + 2, hx + 11, hy + 2, dusk); q.rect(hx + 10, hy - 1, 1, 1, dusk); q.line(hx + 1, hy - 5, hx + 7, hy - 3, deep) })
      p.rect(hx + 2, hy - 3, 4, 3, hex('#fff6a8')); p.rect(hx + 4, hy - 3, 1, 3, INK)
      if (step !== 2) { p.line(hx + 13, hy + 2, hx + 16, hy + 3 + d, hex('#d0455a')); p.set(hx + 17, hy + 2 + d, hex('#d0455a')); p.set(hx + 17, hy + 4 + d, hex('#d0455a')) }
      pond(); return
    }
    const hx = cx + w, hy = 15 + d
    branch()
    loop(X(-26), 52 + w * 0.5, 6.5, 13); loop(X(22), 56 - w * 0.5, 6, 12, 0.85); loop(X(15), 57 + w * 0.5, 6.5, 13, 0.92);
    const hood = (q: Pixels) => {
      const half = (t: number) => t < 0.34 ? 9 + 8.5 * Math.sin((t / 0.34) * 1.5708) : 17.5 - 10.5 * Math.sin(((t - 0.34) / 0.66) * 1.5708)
      for (let i = 0; i <= 52; i++) { const t = i / 52, y = hy - 6 + i, m = hx + (cx - hx) * t, h = half(t); for (let x = Math.floor(m - h); x < m + h; x++) { const u = (x + 0.5 - m) / h; let f: RGB
        if (back) { f = u < -0.6 ? leaf : u > 0.55 ? deep : green; if ((x + Math.floor(y / 2) * 2) % 4 === 0 && y % 2 === 0) f = lit(f, 0.82); if (Math.abs(u) > 0.88) f = i % 3 === 0 ? hex('#eef0b8') : deep }
        else { f = sheen(u, t); if (t > 0.3 && Math.abs(u) < 0.62 && i % 4 === 0) f = lit(f, 0.8); if (Math.abs(u) > 0.88) f = i % 3 === 0 ? hex('#eef0b8') : deep }
        q.set(x, y, f) } }
      if (back) { for (const k of [-1, 1]) { q.ellipse(hx + k * 6, hy + 11, 4, 4.6, hex('#f0dcae')); q.ellipse(hx + k * 6, hy + 11, 2, 2.6, dusk) } q.line(hx - 4, hy + 15, hx, hy + 19, hex('#f0dcae'), 2); q.line(hx + 3, hy + 15, hx, hy + 19, hex('#f0dcae'), 2) }
    }
    before(p, q => { if (back) tube(q, [[cx, 54], [X(0), 65], [X(-10), 70], [X(-22), 65]], 14, 10, leaf, green, deep, 5); else { tube(q, [[cx, 54], [cx, 65], [cx - 10, 70], [cx - 22, 65]], 14, 10, leaf, green, deep, 5); tube(q, [[cx + 1, 54], [cx + 1, 63], [cx - 6, 68]], 10, 6, gold, amber, amber, 4) } hood(q) })
    loop(X(-17), 56 - w * 0.5, 6.5, 13)
    before(p, q => {
      q.poly([[hx - 8, hy + 1], [hx - 8, hy - 4], [hx - 4, hy - 9], [hx + 4, hy - 9], [hx + 8, hy - 4], [hx + 8, hy + 1], [hx + 4, hy + 6], [hx - 4, hy + 6]], (x, y) => y < hy - 5 ? leaf : x > hx + 4 ? deep : green)
      if (back) { q.rect(hx - 1, hy - 8, 2, 12, deep); return }
      q.ellipse(hx, hy + 2, 4.6, 3.4, leaf); q.rect(hx - 2, hy, 1, 1, dusk); q.rect(hx + 1, hy, 1, 1, dusk); q.rect(hx - 4, hy + 3, 8, 1, dusk); q.set(hx - 5, hy + 2, dusk); q.set(hx + 4, hy + 2, dusk)
    })
    if (!back) { for (const k of [-1, 1]) { const x = k < 0 ? hx - 7 : hx + 3; p.rect(x, hy - 4, 4, 3, hex('#fff6a8')); p.rect(x + (k < 0 ? 2 : 1), hy - 4, 1, 3, INK); p.line(k < 0 ? hx - 8 : hx + 7, hy - 6, k < 0 ? hx - 3 : hx + 2, hy - 4, dusk) } if (step !== 2) { const t = hex('#d0455a'); p.rect(hx, hy + 4, 1, 4 + d, t); p.set(hx - 1, hy + 8 + d, t); p.set(hx + 1, hy + 8 + d, t) } }
    pond()
  }, spark(p, view, step) {
    const cx = view === 'side' ? 50 : 42
    behind(p, cx, 25, 23.5, (k, x, y) => { const m = Math.sin(x * 0.31 + 1) + Math.sin(y * 0.27 + x * 0.12); return k > 0.95 ? hex('#cdbf94') : m > 1.1 ? hex('#e9dfba') : hex('#fbf4d6') })
    for (const [u, v] of step % 2 ? [[10, 62], [72, 64]] : [[13, 60], [70, 66]]) p.set(u, v, hex('#fff2b0'))
  } },

  /** All bones and elbows, down on his haunches: an orange goblin with a nose to his chin and ears to his ribs, one arm slung over his head to hold out a thorny lantern, the other pointing the way, and a great horn of a pack full of maps. */
  goblinGuide: { w: 88, h: 68, body: 46, glow: 0.1, paint(p, view, step) {
    const s = legs(step), d = sink(step), back = view === 'back', side = view === 'side', foot = 66, w = [0, 1.5, 0, -1.5][step % 4], e = back ? -1 : 1, cx = 44, X = (u: number) => cx + e * u
    const skin = hex('#c67a3a'), warm = hex('#f0b060'), dusk = hex('#7c4327'), cool = hex('#4f8fa5'), cap = hex('#dca267'), horn = hex('#70431f'), tip = hex('#3a251b'), paper = hex('#ecd394'), iron = hex('#3b2c22'), pants = hex('#54382c')
    const flesh = (x: number, y: number, rx: number, ry: number): Fill => round(x, y, rx, ry, warm, skin, dusk)
    // The cage is all thorns, and narrow-waisted like a wasp.
    const lantern = (x: number, y: number, lean: number) => before(p, q => {
      const P = (u: number, v: number): Pt => [x + u * 1 - v * lean, y + v]
      q.line(...P(0, -6), ...P(2, -2), iron); q.line(...P(1, -7), ...P(3, -2), iron)
      const at = [P(-4, 0), P(4, 0), P(6, 4), P(4, 9), P(7, 13), P(5, 18), P(-5, 18), P(-7, 13), P(-4, 9), P(-6, 4)]
      for (const [u, v, m, n] of [[-5, 2, -9, -1], [5, 2, 9, -1], [-5, 8, -9, 7], [5, 8, 9, 7], [-6, 14, -10, 12], [6, 14, 10, 12], [-3, 0, -4, -4], [5, 17, 8, 20], [-5, 17, -8, 20]]) q.poly([P(u, v - 1.6), P(u, v + 1.6), P(m, n)], iron)
      q.poly(at, hex('#ffc23a')); q.ellipse(...P(0, 5), 3, 3, hex('#fffbd0')); q.ellipse(...P(0, 13), 4, 3, hex('#fffbd0'))
      for (let i = 0; i < 10; i++) q.line(...at[i], ...at[(i + 1) % 10], iron, 1)
      q.line(...P(-2, 0), ...P(1, 9), iron); q.line(...P(3, 1), ...P(-1, 9), iron); q.line(...P(-6, 11), ...P(4, 18), iron); q.line(...P(4, 10), ...P(-3, 18), iron); bar(q, P(-5, 9), P(5, 9), 2, iron)
    })
    const hand = (q: Pixels, x: number, y: number, dx: number) => { q.ellipse(x, y, 4, 3.4, flesh(x, y, 4, 4)); for (let i = 0; i < 3; i++) q.line(x + dx * 2, y - 2 + i * 2, x + dx * 4, y - 1 + i * 2, i ? skin : warm); q.line(x + dx, y, x + dx * 3, y, dusk) }
    const point = (x0: number, y0: number, x: number, y: number, dx: number) => before(p, q => { limb(q, [[x0, y0], [x, y]], 5, flesh(x, y, 9, 6), 4); q.ellipse(x + dx * 2, y - 1, 4, 3.6, flesh(x, y - 1, 4, 4)); q.line(x + dx * 4, y - 4, x + dx * 9, y - 3 + w * 0.4, warm, 1); q.line(x + dx * 4, y - 3, x + dx * 10, y - 2 + w * 0.4, skin, 1); q.rect(x + dx * 10, y - 2 + w * 0.4, 1, 2, dusk); q.line(x + dx, y, x + dx * 4, y + 1, dusk) })
    const splay = (q: Pixels, x: number, y: number, dx: number) => { for (const u of [-4, 0, 5]) { limb(q, [[x, y - 3], [x + u * 1.3 + dx, y]], 3, flesh(x, y - 2, 8, 4), 2.4); q.rect(x + u * 1.3 + dx + (u > 0 ? 1 : u < 0 ? -2 : 0), y, 1, 1, tip) } }
    const wrap = (q: Pixels, [x0, y0]: Pt, [x1, y1]: Pt, wide: number) => { bar(q, [x0, y0], [x1, y1], wide, (x, y) => (Math.round(y + x * 0.3) % 3 === 0 ? hex('#5f3520') : x < (x0 + x1) / 2 - 1 ? warm : skin), wide - 1.4) }
    const leg = (at: Pt[], dx: number, t = 1) => before(p, q => { limb(q, [at[0], at[1]], 8, (x, y) => lit((flesh(at[1][0], at[1][1], 9, 9) as (x: number, y: number) => RGB)(x, y), t), 6.4); wrap(q, at[1], at[2], 6); q.ellipse(at[1][0], at[1][1], 3.6, 3.6, flesh(at[1][0], at[1][1] + 1, 4, 4)); splay(q, at[2][0], at[2][1] + 3, dx) })
    const pack = (x: number, y: number, dx: number) => before(p, q => {
      for (const [u, v, k] of [[2, -9, 0.35], [7, -6, 0.9]]) { bar(q, [x + dx * u, y], [x + dx * (u + k * 5), y + v], 4.4, paper); q.ellipse(x + dx * (u + k * 5), y + v, 2.2, 1.5, hex('#b58d4c')) }
      q.ellipse(x + dx, y - 1, 9, 4, paper); for (const u of [-5, -1, 3]) { q.ellipse(x + dx + u, y - 2, 1.8, 1.2, hex('#c79c55')); q.ellipse(x + dx + u, y - 2, 0.9, 0.7, paper) }
      q.poly(curve([[x + dx * 12, y - 1], [x, y + 1], [x - dx * 11, y - 3], [x - dx * 18, y - 10], [x - dx * 15, y - 2], [x - dx * 6, y + 6], [x + dx * 5, y + 7], [x + dx * 12, y - 1]]), (u, v) => (u - x) * dx < -13 ? tip : v < y + 2 ? lit(horn, 1.25) : horn)
    })
    const ear = (x: number, y: number, dx: number, f: RGB, inn: RGB) => before(p, q => { const sw = w * 0.9; q.poly([[x, y - 3], [x + dx * 6, y + 2], [x + dx * 10 + sw, y + 11], [x + dx * 10 + sw, y + 19], [x + dx * 5 + sw * 0.5, y + 12], [x, y + 5]], f); q.line(x + dx * 3, y + 2, x + dx * 8 + sw, y + 13, inn) })
    if (side) {
      const x = 36, hx = 51, hy = 27 + d
      point(x + 2, 32 + d, x - 14, 25 + d + s, -1)
      leg([[x + 2, 50 + d], [x + 13 - s * 3, 45 + d], [x + 8 - s * 7, foot - 4 - (s < 0 ? 2 : 0)]], 1, 0.75)
      before(p, q => { q.poly(curve([[x - 8, 52 + d], [x - 9, 42 + d], [x - 3, 31 + d], [x + 8, 28 + d], [x + 13, 34 + d], [x + 7, 44 + d], [x + 5, 54 + d], [x - 8, 52 + d]]), flesh(x + 2, 41 + d, 12, 15)); for (let i = 0; i < 4; i++) q.line(x - 6 + i, 42 - i * 3 + d, x - 2 + i, 43 - i * 3 + d, dusk) })
      before(p, q => q.poly([[x - 9, 47 + d], [x + 7, 47 + d], [x + 8, 54 + d], [x - 1, 57 + d], [x - 9, 54 + d]], slab(pants, x - 9, 18)))
      pack(x - 7, 50 + d, -1)
      leg([[x, 51 + d], [x + 12 + s * 3, 46 + d], [x + 4 + s * 7, foot - 4 - (s > 0 ? 2 : 0)]], 1)
      before(p, q => { q.ellipse(hx, hy, 9, 9, flesh(hx, hy, 9, 9)); q.poly([[hx - 2, hy + 4], [hx + 9, hy + 5], [hx + 9, hy + 10 + d], [hx + 4, hy + 13 + d], [hx - 3, hy + 9]], skin); q.ellipse(hx - 1, hy - 4, 8.4, 5.4, (u, v) => v > hy - 1 ? dusk : u < hx - 2 ? cap : lit(cap, 0.85)) })
      p.rect(hx + 2, hy + 6, 7, 2 + d, INK); p.rect(hx + 7, hy + 6, 1, 2, WHITE); p.rect(hx + 3, hy + 7 + d, 2, 1, WHITE)
      before(p, q => { q.poly(curve([[hx + 4, hy - 3], [hx + 11, hy], [hx + 15, hy + 6], [hx + 14, hy + 11], [hx + 11, hy + 9], [hx + 8, hy + 4], [hx + 4, hy + 3]]), flesh(hx + 10, hy + 3, 7, 9)) })
      p.rect(hx + 2, hy - 2, 4, 3, hex('#fff3c0')); p.rect(hx + 4, hy - 1, 2, 2, INK); p.line(hx + 1, hy - 4, hx + 6, hy - 3, dusk, 2)
      lantern(75, 25 + d + s, w * 0.04 - 0.1)
      before(p, q => { limb(q, [[x + 2, 35 + d], [x + 4, 10 + d], [73, 13 + d + s]], 5.6, flesh(x + 18, 13 + d, 24, 9), 4.4); q.ellipse(x + 4, 10 + d, 3.4, 3.2, warm); hand(q, 75, 16 + d + s, 1) })
      ear(hx - 4, hy, -1, warm, skin)
      rim(p, [[-1, 0]], cool, 0.6); return
    }
    const hx = X(-2), hy = 29 + d
    const reach = () => { lantern(X(-29), 25 + d + s, w * 0.05 + e * 0.14); before(p, q => { limb(q, [[X(-9), 37 + d], [X(7), 11 + d], [X(-24), 13 + d + s]], 5.6, flesh(X(-8), 13 + d, 20, 8), 4.4); q.ellipse(X(7), 11 + d, 3.4, 3.2, skin); hand(q, X(-28), 15 + d + s, -e) }) }
    const body = () => { before(p, q => { q.poly(curve([[cx - 11, 38 + d], [cx, 34 + d], [cx + 11, 38 + d], [cx + 9, 50 + d], [cx, 54 + d], [cx - 9, 50 + d], [cx - 11, 38 + d]]), flesh(cx, 44 + d, 12, 11)); if (back) { for (let i = 0; i < 4; i++) q.rect(cx - 1, 37 + i * 3 + d, 2, 2, dusk); for (const k of [-1, 1]) for (let i = 0; i < 2; i++) q.line(cx + k * 3, 41 + i * 3 + d, cx + k * 8, 43 + i * 3 + d, dusk) } else for (let i = 0; i < 2; i++) q.line(cx - 5, 43 + i * 3 + d, cx + 5, 43 + i * 3 + d, dusk) }); before(p, q => q.poly([[cx - 10, 48 + d], [cx + 10, 48 + d], [cx + 9, 55 + d], [cx, 58 + d], [cx - 9, 55 + d]], slab(pants, cx - 10, 20))) }
    const haunches = (only = 0) => { for (const k of [-1, 1]) { if (only && k !== only) continue; const up = s * k > 0 ? 3 : 0; leg([[cx + k * 6, 52 + d], [cx + k * 15, 46 + d - up], [cx + k * 13, foot - 4 - up]], k, k * e > 0 ? 1 : 0.86) } }
    const skull = (q: Pixels) => { q.ellipse(hx, hy, 10, 10, flesh(hx, hy, 10, 10)); q.ellipse(hx, hy - 4.5, 9.4, 6, (u, v) => v > hy - 1 || u > hx + 6 ? lit(cap, 0.72) : cap) }
    if (back) { haunches(); point(X(10), 40 + d, X(20), 31 + d - s, e); body(); reach(); ear(hx + 7, hy, 1, skin, dusk); ear(hx - 7, hy, -1, skin, dusk); before(p, skull); p.line(hx - 6, hy - 2, hx + 6, hy - 2, dusk); pack(X(2), 52 + d, -e); rim(p, [[1, 0]], cool, 0.6); return }
    point(X(10), 40 + d, X(20), 31 + d - s, 1); reach(); body(); haunches(-1); pack(X(-5), 56 + d, 1); haunches(1)
    ear(hx - 7, hy, -1, warm, skin); ear(hx + 7, hy, 1, dusk, cool)
    before(p, q => { skull(q); q.poly([[hx - 6, hy + 5], [hx + 7, hy + 5], [hx + 5, hy + 13 + d], [hx + 1, hy + 15 + d], [hx - 4, hy + 12 + d]], skin) })
    for (let i = 0; i < 2; i++) p.line(hx - 5, hy - 7 + i * 2, hx + 4, hy - 7 + i * 2, lit(cap, 0.8))
    p.rect(hx - 3, hy + 8, 9, 3 + d, INK); p.rect(hx + 2, hy + 8, 1, 2, WHITE); p.rect(hx + 5, hy + 8, 1, 1, WHITE); p.rect(hx, hy + 10 + d, 2, 1, WHITE); p.rect(hx + 4, hy + 10 + d, 1, 1, WHITE)
    p.rect(hx - 7, hy - 1, 4, 3, hex('#fff3c0')); p.rect(hx - 7, hy, 2, 2, INK); p.ellipse(hx + 5, hy + 0.5, 3, 2.8, dusk); p.ellipse(hx + 5, hy + 0.5, 2.4, 2.2, hex('#fff3c0')); p.rect(hx + 3, hy, 2, 2, INK)
    p.line(hx - 8, hy - 3, hx - 3, hy - 2, dusk, 2); p.line(hx + 2, hy - 3, hx + 7, hy - 4, dusk, 2)
    before(p, q => q.poly(curve([[hx - 2, hy - 2], [hx + 2, hy - 1], [hx + 2, hy + 5], [hx, hy + 12], [hx - 4, hy + 13], [hx - 5, hy + 10], [hx - 4, hy + 4], [hx - 2, hy - 2]]), flesh(hx - 1, hy + 6, 4, 8)))
    rim(p, [[1, 0]], cool, 0.6)
  }, spark(p, view, step) {
    const x = view === 'side' ? 76 : view === 'back' ? 73 : 15, f = hex('#ffe67a')
    for (const [u, v] of ([[[-7, 50], [5, 53]], [[-4, 48], [7, 50]], [[-8, 53], [3, 49]], [[-5, 51], [6, 54]]] as Pt[][])[step % 4]) p.set(x + u, v, f)
  } },

  /** Crouched at the end of a beam of stone with the night pouring off it, before an eclipse: a pale vampire with a dark red mask and a white stroke across it, a topknot, a ragged coat edged with moonlight, and a bundle of black feathers in one hand. */
  vampireNighthawk: { w: 84, h: 86, body: 42, flies: true, glow: 0.1, paint(p, view, step) {
    const s = legs(step), d = sink(step), back = view === 'back', side = view === 'side', a = (step * Math.PI) / 2, w = Math.sin(a) * 1.6, e = back ? -1 : 1, cx = 42, X = (u: number) => cx + e * u
    const coat = hex('#2b2c38'), fold = hex('#3f4354'), pit = hex('#171720'), skin = hex('#a99bb0'), glow = hex('#d6cadb'), dim = hex('#6c6078'), mask = hex('#5a2a33'), hairy = hex('#241d26'), stone = hex('#39404f'), moon = hex('#b9dcec')
    const cloth = (x: number, y: number, rx: number, ry: number): Fill => (u, v) => { const n = (Math.round(u) * 5 + Math.round(v) * 7 + 300) % 17; return n === 0 ? hex('#62687e') : round(x, y, rx, ry, fold, coat, pit)(u, v) }
    const rags = (q: Pixels, x: number, y: number, n: number, wide: number, long: number) => { for (let i = 0; i < n; i++) { const u = x + ((i + 0.5) / n - 0.5) * wide; q.poly([[u - wide / n * 0.8, y], [u + wide / n * 0.8, y], [u + Math.sin(a + i * 1.9) * 1.6 - 0.5, y + long * (i % 2 ? 1 : 0.7)]], i % 2 ? coat : pit) } }
    const edge = (q: Pixels) => rim(q, [side ? [1, 0] : [-e, 0], [0, -1]], moon, 0.3)
    const beam = (x: number, y: number, wide: number, tall: number) => before(p, q => { q.rect(x, y, wide, tall, (u, v) => v < y + 2 ? hex('#7f93a6') : v > y + tall - 2 ? pit : (Math.floor(u / 7) + Math.floor((v - y) / 4)) % 3 === 0 ? lit(stone, 0.82) : stone) })
    const plume = (x: number, y: number) => before(p, q => { q.ellipse(x, y, 7.6, 5, cloth(x, y, 8, 5)); for (let i = 0; i < 11; i++) { const t = (i / 10) * Math.PI * 2 + 0.3; q.poly([[x + Math.cos(t - 0.3) * 6, y + Math.sin(t - 0.3) * 4], [x + Math.cos(t + 0.3) * 6, y + Math.sin(t + 0.3) * 4], [x + Math.cos(t) * 9.6, y + Math.sin(t) * 6 + 1 + Math.sin(a + i) * 0.8]], i % 2 ? coat : pit) } for (const u of [-3, 1, 4]) q.line(x + u, y - 2, x + u - 2, y + 2, hex('#62687e')) })
    const knot = (q: Pixels, x: number, y: number, dx: number) => { q.ellipse(x, y, 3.4, 3.2, hairy); for (let i = 0; i < 4; i++) limb(q, curve([[x, y], [x + dx * (4 + i), y - 1 + i * 2], [x + dx * (5 + i * 0.8) + w * 0.7, y + 6 + i * 2.5]], 6), 2.6, i % 2 ? hex('#453a48') : hairy, 1) }
    const boot = (q: Pixels, x: number, y: number, top: number, dx: number) => { limb(q, [[x - dx, top], [x, y - 2]], 9, cloth(x, (top + y) / 2, 7, 10), 7); for (let i = 0; i < 3; i++) q.poly([[x - 5, top + 3 + i * 4], [x + 4, top + 3 + i * 4], [x - 5 + i, top + 8 + i * 4]], i % 2 ? coat : fold); q.poly([[x - 4, y], [x - 4, y - 4], [x + 3, y - 4], [x + 4 + dx * 3, y], [x - 4 + Math.min(0, dx * 3), y]], pit) }
    if (side) {
      const x = 36, top = 62, hx = 47, hy = 20 + d
      beam(3, top, 47, 8); before(p, q => q.poly([[2, 44], [7, 42], [11, 47], [10, 53], [14, 58], [13, 72], [9, 76], [8, 82], [2, 83]], (u, v) => u < 5 ? pit : (u + v) % 9 < 2 ? hex('#4c5567') : stone))
      before(p, q => rags(q, x - 6, 42 + d, 5, 15, 21))
      before(p, q => limb(q, [[x + 8, 34 + d], [x + 15, 43 + d], [x + 17, 51 + d + s]], 5, round(x + 15, 44 + d, 6, 9, skin, dim, dim), 4)); plume(x + 21, 54 + d + s)
      before(p, q => { limb(q, [[x - 4, 52 + d], [x + 9, 46 + d]], 10, cloth(x + 3, 49, 10, 8)); boot(q, x + 9, top, 50 + d, 1); edge(q) })
      before(p, q => q.poly(curve([[x - 10, 54 + d], [x - 10, 42 + d], [x - 4, 32 + d], [x + 6, 28 + d], [x + 13, 33 + d], [x + 11, 42 + d], [x + 4, 52 + d], [x - 10, 54 + d]]), cloth(x, 42 + d, 13, 14)))
      before(p, q => { limb(q, [[x - 6, 54 + d], [x + 5, 45 + d]], 11, cloth(x, 50 + d, 10, 8)); boot(q, x + 1, top, 50 + d, 1); edge(q) })
      before(p, q => knot(q, hx - 8, hy - 6, -1))
      before(p, q => { q.poly([[hx - 7, hy + 6], [hx + 2, hy + 6], [hx, hy + 14], [hx - 8, hy + 13]], dim); q.ellipse(hx, hy, 9, 9, round(hx, hy, 9, 9, glow, skin, dim)); q.poly([[hx + 6, hy - 1], [hx + 11, hy + 3], [hx + 9, hy + 5], [hx + 9, hy + 8], [hx + 5, hy + 10], [hx, hy + 9]], skin); q.ellipse(hx - 1, hy - 3, 9, 7, (u, v) => v > hy + 2 && u < hx - 2 ? null : u < hx - 5 ? lit(mask, 0.7) : v < hy - 6 ? lit(mask, 1.2) : mask); q.ellipse(hx - 5, hy + 3, 2, 3, skin); q.poly([[hx - 5, hy + 1], [hx - 6, hy - 4], [hx - 3, hy + 1]], glow) })
      p.line(hx - 4, hy - 3, hx + 8, hy + 1, WHITE, 1); p.line(hx - 3, hy - 4, hx + 4, hy - 2, glow, 1); p.rect(hx + 4, hy + 1, 4, 2, INK); p.rect(hx + 6, hy + 1, 1, 2, hex('#ff6a5c')); p.rect(hx + 5, hy + 6, 4, 1, hex('#4d2c3a')); p.rect(hx + 7, hy + 7, 1, 1, WHITE)
      before(p, q => { limb(q, [[x + 3, 36 + d], [x + 8, 45 + d], [x + 13, 52 + d]], 5, round(x + 8, 44 + d, 6, 9, glow, skin, dim), 4); q.ellipse(x + 2, 35 + d, 6, 5.6, cloth(x + 2, 35 + d, 6, 6)); rags(q, x + 3, 37 + d, 3, 10, 7); edge(q) })
      rim(p, [[1, 0], [0, -1]], moon, 0.42); return
    }
    const top = 64, hx = cx, hy = 21 + d
    if (!back) before(p, q => rags(q, cx, 44 + d, 7, 28, 19))
    beam(cx - 20, top, 40, 8)
    const shins = () => { for (const k of [-1, 1]) before(p, q => { const up = s * k > 0 ? 1 : 0; limb(q, [[cx + k * 5, 54 + d], [cx + k * 13, 46 + d - up]], 10, cloth(cx + k * 9, 50 + d, 9, 8)); boot(q, cx + k * 11, top, 50 + d - up, k); edge(q) }) }
    const trunk = () => before(p, q => { q.poly(curve([[cx - 13, 36 + d], [cx, 30 + d], [cx + 13, 36 + d], [cx + 11, 50 + d], [cx, 56 + d], [cx - 11, 50 + d], [cx - 13, 36 + d]]), cloth(cx, 42 + d, 14, 13)); if (!back) { q.poly([[cx - 4, 31 + d], [cx + 4, 31 + d], [cx, 38 + d]], dim); q.line(cx, 38 + d, cx, 52 + d, pit) } })
    const arms = () => { for (const k of [-1, 1]) before(p, q => { const r = k * e < 0, h = r ? 52 + d + s : 55 + d - s * 0.5; limb(q, [[cx + k * 13, 38 + d], [cx + k * (r ? 15 : 10), 46 + d], [cx + k * (r ? 9 : 4), h]], 5, round(cx + k * 12, 45 + d, 6, 9, glow, skin, dim), 4); q.ellipse(cx + k * 13, 37 + d, 6, 5.4, cloth(cx + k * 13, 37 + d, 6, 6)); rags(q, cx + k * 14, 39 + d, 3, 10, 7); edge(q) }) }
    if (back) {
      plume(X(-20), 53 + d + s); shins(); trunk(); before(p, q => rags(q, cx, 46 + d, 7, 26, 17)); arms()
      before(p, q => { q.ellipse(hx, hy, 9.6, 9.6, round(hx, hy, 10, 10, lit(mask, 1.2), mask, lit(mask, 0.65))); q.rect(hx - 9, hy + 2, 2, 4, skin); q.rect(hx + 7, hy + 2, 2, 4, dim); q.line(hx - 9, hy - 1, hx + 8, hy - 1, lit(mask, 0.6)) })
      before(p, q => { q.ellipse(hx, hy - 6, 4, 3.6, hairy); for (let i = 0; i < 5; i++) limb(q, curve([[hx, hy - 5], [hx + (i - 2) * 2.4, hy + 2], [hx + (i - 2) * 3 + w, hy + 11 + (i % 2) * 3]], 6), 3, i % 2 ? hex('#453a48') : hairy, 1) })
      rim(p, [[-1, 0], [1, 0], [0, -1]], moon, 0.42); return
    }
    trunk(); shins(); arms(); plume(X(-11), 56 + d + s)
    before(p, q => knot(q, hx + 2, hy - 11, 1))
    before(p, q => { q.ellipse(hx, hy, 9.6, 9.8, round(hx, hy, 10, 10, glow, skin, dim)); q.poly([[hx - 7, hy + 5], [hx + 7, hy + 5], [hx + 2, hy + 12], [hx - 2, hy + 12]], skin); for (const k of [-1, 1]) q.poly([[hx + k * 8, hy + 4], [hx + k * 13, hy - 3], [hx + k * 8, hy - 1]], k < 0 ? glow : dim); q.ellipse(hx, hy - 3, 9.8, 7, (u, v) => v > hy + 2 && Math.abs(u - hx) < 3 ? null : v < hy - 6 && u < hx + 3 ? lit(mask, 1.2) : u > hx + 5 ? lit(mask, 0.7) : mask) })
    p.line(hx - 9, hy + 1, hx + 5, hy - 5, WHITE, 1); p.line(hx - 8, hy, hx + 7, hy - 6, glow, 1); p.line(hx + 3, hy + 3, hx + 8, hy + 5, glow, 1)
    for (const k of [-1, 1]) { const x = k < 0 ? hx - 6 : hx + 3; p.rect(x, hy + 1, 4, 2, INK); p.rect(x + (k < 0 ? 2 : 1), hy + 1, 1, 2, hex('#ff6a5c')) } p.rect(hx - 1, hy + 4, 2, 1, dim); p.rect(hx - 3, hy + 7, 6, 1, hex('#4d2c3a')); p.rect(hx - 2, hy + 8, 1, 1, WHITE); p.rect(hx + 1, hy + 8, 1, 1, WHITE)
    rim(p, [[-1, 0], [0, -1]], moon, 0.42)
  }, spark(p, view, step) {
    const [cx, cy] = view === 'side' ? [64, 23] : [view === 'back' ? 48 : 36, 24], t = step % 2 ? 0.02 : 0
    behind(p, cx, cy, view === 'side' ? 18 : 22.5, (k, x, y) => { const b = (x - cx) * 0.6 + (y - cy) * 0.5; return k < 0.8 ? hex('#3b5069') : k < 0.87 + (b > 0 ? 0.05 : 0) + t ? hex('#f4fcff') : k < 0.94 ? hex('#a5d2e4') : (x + y) % 2 && k < 0.99 ? hex('#6d97b0') : null })
    const [x, wide] = view === 'side' ? [13, 32] : [27, 30], y = view === 'side' ? 71 : 72, a = (step * Math.PI) / 2
    for (let i = 0; i < wide; i++) { const l = 15 * (0.55 + 0.45 * Math.sin(i * 1.7 + 1) * Math.sin(i * 0.6 + 1)), o = Math.sin(a + i * 0.5) * 1.2; for (let j = i === 14 ? 9 : 0; j < l; j++) { const u = x + i + (o * j) / l; if (!p.solid(u, y + j) && (i * 3 + j + step * 2) % 7 > (j / l) * 6 - 1.5) p.set(u, y + j, mix(hex('#d8eef5'), hex('#6c8ba3'), j / l)) } }
  } },

  /** An angel in a flock of eagles: a pale blue hood and a golden crown, blue cloth streaming away behind, gold on her shins and wrists, one hand up among the birds and the other on a long staff with a hook of steel at one end and a ring at the other. */
  emeriaAngel: { w: 108, h: 92, body: 44, flies: true, glow: 0.08, paint(p, view, step) {
    const s = legs(step), d = sink(step), back = view === 'back', side = view === 'side', a = (step * Math.PI) / 2, up = Math.sin(a) * 3, w = Math.sin(a) * 2, e = back ? -1 : 1, cx = 54, X = (u: number) => cx + e * u
    const blue = hex('#5a9fd8'), sky = hex('#a9d6f0'), navy = hex('#2f62a3'), snow = hex('#f2f6fa'), ice = hex('#b3c7de'), brown = hex('#7a4a28'), umber = hex('#452a20'), tan = hex('#b87c40'), gold = hex('#e6b440'), rust = hex('#96651f'), shine = hex('#ffe89a'), skin = hex('#efb994'), blush = hex('#c98362'), pole = hex('#a8703a'), steel = hex('#dce8f2')
    // White along the arm, brown in the quills, as on the birds.
    const wing = (q: Pixels, x: number, y: number, k: number, size: number, lift: number, t = 1) => {
      const arm = curve([[x, y], [x + k * 14 * size, y - 15 * size - lift], [x + k * 30 * size, y - 20 * size - lift * 1.5]], 10), n = 11
      for (let i = 0; i < n; i++) { const g = i / (n - 1), b = arm[Math.round((1 - g * 0.9) * (arm.length - 1))], an = -0.25 + g * 1.5, l = (20 - Math.abs(g - 0.35) * 7) * size, end: Pt = [b[0] + k * Math.cos(an) * l, b[1] + Math.sin(an) * l + 3]; bar(q, [b[0], b[1] + 1], [end[0], end[1] + 1], 5 * size, lit(umber, t), 2.4); bar(q, b, end, 4 * size, lit(i % 2 ? brown : tan, t), 1.8); const m: Pt = [b[0] + (end[0] - b[0]) * 0.5, b[1] + (end[1] - b[1]) * 0.5]; bar(q, b, m, 5 * size, lit(i % 2 ? snow : ice, t), 3 * size) }
      limb(q, arm, 5.4 * size, lit(snow, t), 3.4 * size); arm.forEach(([u, v], i) => { if (i % 2) q.set(u, v + 1.5 * size, lit(ice, t)) })
    }
    const bird = (x: number, y: number, k: number, n: number) => before(p, q => {
      const f = Math.sin(a + n) * 4
      for (const m of [-1, 1]) { const tip: Pt = [x + m * 11 - k * 2, y - 7 - f]; q.poly([[x - 2, y - 1], [x + m * 5 - k, y - 6 - f * 0.6], tip, [tip[0] - m * 2, tip[1] + 5], [x + m * 6 - k, y + 1 - f * 0.3], [x + 2, y + 2]], m < 0 ? brown : umber); q.line(x, y - 1, x + m * 5 - k, y - 5 - f * 0.6, snow, 2); q.line(tip[0], tip[1], tip[0] - m * 2, tip[1] + 4, tan) }
      q.poly([[x - k * 3, y - 1], [x - k * 9, y], [x - k * 8, y + 4], [x - k * 3, y + 3]], snow); q.ellipse(x, y + 1, 5, 2.8, round(x, y + 1, 5, 3, WHITE, snow, ice)); q.ellipse(x + k * 5, y + 0.5, 2.8, 2.4, WHITE); q.rect(k > 0 ? x + 7 : x - 9, y + 1, 2, 1, gold); q.rect(x + k * 5, y, 1, 1, INK)
    })
    // Cloth on the wind: it widens as it goes, and ends in two tails.
    const ribbon = (q: Pixels, at: Pt[], wide: number, f: RGB, start = 5) => { const c = curve(at.map(([x, y], i) => [x, y + Math.sin(a + i * 1.4) * i * 0.8] as Pt), 20), m = c.length; c.forEach(([x, y], i) => { const g = i / m, [u, v] = c[Math.min(m - 1, i + 3)], [u0, v0] = c[Math.max(0, i - 3)], l = Math.hypot(u - u0, v - v0) || 1, nx = -(v - v0) / l, ny = (u - u0) / l, h = (start + (wide - start) * Math.min(1, g * 1.6)) / 2 * (1 + 0.14 * Math.sin(i * 0.35)); for (let j = -h; j <= h; j += 0.5) { const t = j / h; if (g > 0.78 && Math.abs(t) < (g - 0.78) * 3.4) continue; const z = Math.sin(t * 4 + i * 0.11 + a * 0.4); q.set(x + nx * j, y + ny * j, z > 0.6 ? lit(f, 1.3) : z < -0.55 ? lit(f, 0.72) : f) } }) }
    const staff = (x0: number, y0: number, x1: number, y1: number) => before(p, q => {
      const n = Math.hypot(x1 - x0, y1 - y0), u = (x1 - x0) / n, v = (y1 - y0) / n, P = (i: number, j: number): Pt => [x0 + u * i - v * j, y0 + v * i + u * j]
      bar(q, P(7, 0), P(n - 6, 0), 2.6, pole); bar(q, P(7, -0.7), P(n - 6, -0.7), 1, hex('#e0a860')); q.poly([P(8, -2.4), P(8, 2.4), P(2, 3.4), P(-6, -1), P(-9, -6), P(-1, -4.4)], steel); q.line(...P(7, 1.4), ...P(-5, -2), hex('#7f9db8')); bar(q, P(8, 0), P(12, 0), 4, gold)
      for (let i = 0; i < 24; i++) { const t = (i / 24) * 5.8 - 2.9 + Math.PI; const c = P(n - 1 + Math.cos(t) * 5, Math.sin(t) * 5); q.rect(c[0], c[1], 2, 2, i % 5 === 0 ? shine : gold) }
    })
    const greave = (q: Pixels, at: Pt[], t = 1) => { limb(q, [at[0], at[1]], 7, lit(hex('#4273ad'), t), 6); limb(q, [at[1], at[2]], 6.4, (x, y) => ((Math.round(y + x * 0.5)) % 4 === 0 ? lit(rust, t) : lit(gold, t)), 4.4); q.ellipse(at[1][0], at[1][1], 3.4, 3.4, lit(shine, t)); q.ellipse(at[1][0], at[1][1], 1.6, 1.6, lit(rust, t)); q.poly([[at[2][0] - 2, at[2][1]], [at[2][0] + 2, at[2][1]], [at[3][0] + 2, at[3][1]], [at[3][0] - 2, at[3][1]]], lit(skin, t)) }
    const arm = (at: Pt[], t = 1) => before(p, q => { limb(q, at, 5, lit(skin, t), 4); const [m, h] = [at[1], at[2]]; bar(q, [m[0] + (h[0] - m[0]) * 0.3, m[1] + (h[1] - m[1]) * 0.3], [m[0] + (h[0] - m[0]) * 0.75, m[1] + (h[1] - m[1]) * 0.75], 6.4, lit(gold, t)); q.ellipse(at[0][0] + (m[0] - at[0][0]) * 0.55, at[0][1] + (m[1] - at[0][1]) * 0.55, 3.2, 2, lit(gold, t)); q.ellipse(h[0], h[1], 2.8, 2.6, lit(skin, t)) })
    const crown = (q: Pixels, x: number, y: number, half: number) => { q.rect(x - half, y, half * 2, 3, gold); for (let i = 0; i < 5; i++) { const u = x - half + 1.5 + (i * (half * 2 - 3)) / 4, t = i === 2 ? 6 : 4; q.poly([[u - 2, y + 1], [u, y - t], [u + 2, y + 1]], i > 2 ? gold : shine) } q.rect(x - half, y + 2, half * 2, 1, rust); q.rect(x - 1, y, 2, 2, hex('#4f9fe0')) }
    const plate = (q: Pixels, l: number, r: number, y: number) => { q.poly([[l, y], [r, y], [r + 1, y + 7], [r - 2, y + 17], [l + 2, y + 17], [l - 1, y + 7]], (u, v) => v > y + 13 ? navy : u < l + 3 ? WHITE : u > r - 4 ? ice : snow) }
    if (side) {
      const x = 50, hx = 62, hy = 27 + d
      before(p, q => wing(q, x + 5, 41 + d, -1, 0.8, up + 7, 0.72)); bird(88, 20 - d * 2, 1, 2)
      for (const [i, at] of ([[[x - 2, 56], [x - 14, 66], [x - 28, 68], [x - 40, 76]], [[x - 2, 60], [x - 10, 74], [x - 22, 80], [x - 34, 87]], [[x - 4, 48], [x - 18, 54], [x - 32, 53], [x - 42, 58]]] as Pt[][]).entries()) before(p, q => ribbon(q, at, 11 - i, [blue, navy, sky][i]))
      before(p, q => greave(q, [[x + 2, 58 + d], [x + 9 - s * 3, 68], [x - 2 - s * 4, 77], [x - 7 - s * 4, 82]], 0.78)); before(p, q => greave(q, [[x, 59 + d], [x + 5 + s * 3, 71], [x - 7 + s * 4, 79], [x - 12 + s * 4, 85]]))
      before(p, q => wing(q, x - 2, 42 + d, -1, 1, up)); before(p, q => wing(q, x - 3, 46 + d, -1, 0.72, -up - 12, 0.92))
      bird(16, 46 + d, -1, 0)
      before(p, q => { plate(q, x - 4, x + 9, 38 + d); q.poly([[x - 6, 53 + d], [x + 8, 53 + d], [x + 11, 60 + d], [x + 6 + w, 68], [x - 1, 65], [x - 10 + w, 70]], slab(blue, x - 8, 18)) }); p.rect(x - 4, 53 + d, 12, 2, gold); p.line(x + 1, 42 + d, x + 7, 46 + d, rust); p.line(x + 7, 42 + d, x + 2, 48 + d, rust)
      arm([[x + 6, 42 + d], [x + 16, 34 + d], [x + 18, 22 + d + s]], 0.85)
      staff(18, 76 + w, 98, 40 + w)
      before(p, q => { q.ellipse(hx - 2, hy, 9.6, 10, round(hx - 2, hy, 10, 10, sky, blue, navy)); q.poly([[hx - 11, hy + 2], [hx + 2, hy + 8], [hx, hy + 15], [hx - 10, hy + 16], [hx - 17, hy + 12 + w]], slab(blue, hx - 16, 18)) })
      before(p, q => { q.poly([[hx, hy - 6], [hx + 6, hy - 5], [hx + 7, hy - 1], [hx + 10, hy + 2], [hx + 7, hy + 3], [hx + 7, hy + 6], [hx + 3, hy + 9], [hx - 1, hy + 5]], skin) }); p.rect(hx + 4, hy - 1, 2, 3, INK); p.rect(hx + 3, hy - 3, 4, 1, blush); p.rect(hx + 5, hy + 5, 3, 1, hex('#b23a3a')); p.rect(hx + 2, hy + 3, 2, 1, blush)
      before(p, q => crown(q, hx - 1, hy - 9, 8))
      arm([[x + 1, 42 + d], [x + 7, 52 + d], [x + 18, 57 + w]]); return
    }
    const hx = X(1), hy = 28 + d
    const wings = () => { for (const k of [-1, 1]) { before(p, q => wing(q, cx + k * 4, 46 + d, k, 0.76, -up - 10, 0.9)); before(p, q => wing(q, cx + k * 4, 41 + d, k, 1, up)) } }
    const train = () => { for (const [i, at] of ([[[X(-4), 50], [X(-18), 58], [X(-32), 58], [X(-48), 66]], [[X(-4), 56], [X(-14), 68], [X(-28), 72], [X(-42), 82]], [[X(3), 58], [X(10), 72], [X(20), 78], [X(26), 88]], [[X(-2), 58], [X(-8), 74], [X(-18), 82], [X(-26), 89]]] as Pt[][]).entries()) before(p, q => ribbon(q, at, 12 - i, [sky, blue, navy, blue][i])) }
    const shins = () => { before(p, q => greave(q, [[X(4), 60 + d], [X(8), 69 - s], [X(5), 78 - s], [X(3), 84 - s]], 0.84)); before(p, q => greave(q, [[X(-3), 60 + d], [X(-4), 70 + s], [X(-10), 78 + s], [X(-14), 83 + s]])) }
    const gown = () => { before(p, q => { plate(q, cx - 8, cx + 8, 39 + d); q.poly([[cx - 9, 54 + d], [cx + 9, 54 + d], [cx + 13, 64 + d], [cx + 8 + w, 71], [cx + 3, 66], [cx + w, 70], [cx - 5, 66], [cx - 12 + w, 72], [cx - 13, 63 + d]], slab(blue, cx - 12, 25)) }); p.rect(cx - 8, 54 + d, 16, 2, gold) }
    const raise = () => arm([[X(-9), 42 + d], [X(-15), 32 + d], [X(-14), 18 + d + s]])
    const hold = () => arm([[X(9), 42 + d], [X(18), 50 + d], [X(24), 54 + w]])
    const pike = () => staff(X(-38), 80 + w, X(46), 43 + w)
    if (back) {
      pike(); raise(); hold(); shins(); gown(); train(); wings()
      before(p, q => { q.ellipse(hx, hy, 10, 10.4, round(hx, hy, 10, 10, sky, blue, navy)); q.poly([[hx - 9, hy + 3], [hx + 9, hy + 3], [hx + 11, hy + 15], [hx + 4 + w, hy + 24], [hx - 5 + w, hy + 22], [hx - 11, hy + 15]], slab(blue, hx - 11, 22)) }); before(p, q => crown(q, hx, hy - 9, 8))
      bird(X(-34), 15 + d * 2, -e, 0); bird(X(36), 20 - d * 2, e, 2); bird(X(33), 66 + d, e, 4); return
    }
    wings(); train(); shins(); gown()
    for (const k of [-1, 1]) { p.line(cx + k * 2, 44 + d, cx + k * 5, 42 + d, rust); p.line(cx + k * 5, 42 + d, cx + k * 6, 46 + d, rust); p.line(cx + k * 6, 46 + d, cx + k * 2, 50 + d, rust) } p.rect(cx - 1, 49 + d, 2, 3, gold)
    raise(); pike(); hold()
    before(p, q => { q.ellipse(hx, hy, 10.4, 11, round(hx, hy, 10, 11, sky, blue, navy)); q.poly([[hx - 10, hy + 4], [hx + 10, hy + 4], [hx + 9, hy + 13], [hx, hy + 16], [hx - 11, hy + 13]], slab(blue, hx - 10, 20)); q.line(hx - 6, hy + 11, hx + 5, hy + 13, sky) })
    before(p, q => { q.ellipse(hx, hy + 1, 7.8, 8.8, snow); q.ellipse(hx, hy + 1.6, 6.6, 7.6, (u) => u > hx + 4 ? blush : skin) })
    for (const k of [-1, 1]) { const x = k < 0 ? hx - 4 : hx + 2; p.rect(x, hy, 2, 3, INK); p.rect(x, hy, 1, 1, sky); p.rect(x - (k < 0 ? 1 : 0), hy - 2, 3, 1, blush) } p.rect(hx - 1, hy + 5, 3, 1, hex('#b23a3a')); p.rect(hx - 5, hy + 4, 2, 1, hex('#f59a84')); p.rect(hx + 4, hy + 4, 1, 1, hex('#f59a84'))
    before(p, q => crown(q, hx, hy - 9, 8))
    bird(X(-34), 15 + d * 2, 1, 0); bird(X(36), 20 - d * 2, 1, 2); bird(X(33), 66 + d, 1, 4)
  } },

  /** An octopus as large as a harbor: a pale green dome ringed with thorns, one huge shining eye with a slit in it, a dark cloak of a body under it, and arms like dark green arches that come up out of the foam and go down in it again, among black spires of rock. */
  lorthosTheTidemaker: { w: 120, h: 100, body: 39, glow: 0.1, paint(p, view, step) {
    const d = sink(step), back = view === 'back', side = view === 'side', a = (step * Math.PI) / 2, e = back ? -1 : 1, cx = 60, X = (u: number) => cx + e * u, foot = 98
    const pale = hex('#c9dcc4'), sage = hex('#86a791'), moss = hex('#4b6c60'), kelp = hex('#3f6c45'), sun = hex('#93b764'), dark = hex('#1f3a2c'), pit = hex('#16241f'), cloak = hex('#2a3c38'), rock = hex('#2c3745'), foam = hex('#eefaff'), sea = hex('#8fc4d4'), deep = hex('#3f7387')
    const arm = (at: Pt[], wide: number, n: number, t = 1, end = 3) => before(p, q => {
      const pts = at.map(([x, y], i) => [x + (i && i < at.length - 1 ? Math.sin(a + n + i) * 2.2 : 0), y + (i && i < at.length - 1 ? Math.cos(a + n * 1.7 + i) * 1.8 : 0)] as Pt), c = curve(pts)
      // Thorns along the outer edge.
      for (let i = 8; i < c.length - 4; i += 7) { const [x, y] = c[i], [u, v] = c[i + 2], l = Math.hypot(u - x, v - y) || 1, r = (wide + ((end - wide) * i) / c.length) / 2, side0 = (v - y) * (x - cx) - (u - x) * (y - 75) > 0 ? 1 : -1, nx = (side0 * (v - y)) / l, ny = (-side0 * (u - x)) / l; q.poly([[x + nx * r * 0.6 - (u - x) / l * 2, y + ny * r * 0.6 - (v - y) / l * 2], [x + nx * r * 0.6 + (u - x) / l * 2, y + ny * r * 0.6 + (v - y) / l * 2], [x + nx * (r + 3.2), y + ny * (r + 3.2)]], lit(pale, t * 0.8)) }
      tube(q, pts, wide, end, lit(sun, t), lit(kelp, t), lit(dark, t), 4)
    })
    const spire = (x: number, h: number, half: number, lean: number) => before(p, q => { const base = foot - 2 - ((x - 60) / 51) ** 2 * 7; q.poly([[x - half, base], [x + lean, foot - h], [x + half, base]], (u, v) => u < x + lean * ((foot - v) / h) - half * 0.15 * ((v - foot + h) / h) ? hex('#566577') : rock) })
    const surf = (n: number) => before(p, q => { for (let i = 0; i < 19; i++) { const x = 9 + i * 5.7, h = 3 + 5 * Math.abs(Math.sin(i * 2.3 + n)) + 2.5 * Math.sin(a + i * 1.3), c = ((i - 9) / 9) ** 2, y = n ? foot - 1 - c * 6 : foot - 13 + c * 6; q.poly([[x - 4, y + 1], [x - 1 + Math.sin(i * 1.9) * 3, y - h], [x + 4, y + 1]], foam); q.ellipse(x, y - 1, 4.6, 2.8, (u, v) => v > y ? deep : Math.sin(u * 0.45 + step * 1.57) + Math.sin(v * 1.3 - u * 0.17) > (v > y - 2 ? 0.1 : 1.1) ? sea : foam) } })
    const water = () => { p.ellipse(cx, foot - 8, 50, 6, (x, y) => { const k = (x + y * 3 + step * 3) % 13; return k < 3 ? foam : k < 6 ? sea : deep }) }
    const cape = (l: number, r: number) => before(p, q => { q.poly([[l + 8, 42 + d], [r - 8, 42 + d], [r - 3, 54 + d], [r + 1, 72], [r + 5, 91], [r - 6, 91], [r - 10, 76], [r - 15, 91], [cx + 3, 91], [cx, 78], [cx - 4, 91], [l + 14, 91], [l + 10, 76], [l + 6, 91], [l - 5, 91], [l - 1, 72], [l + 3, 54 + d]], (x, y) => { const k = (x * 1.1 + Math.sin(y * 0.15) * 4 + 100) % 11; return y > 82 && k < 5 ? moss : k < 2.6 ? moss : k > 7.6 ? pit : cloak }) })
    const dome = (x: number, y: number, rx: number, ry: number) => before(p, q => {
      for (let i = 0; i < 11; i++) { const t = Math.PI * (1.04 + (i / 10) * 0.92) + (i % 2 ? 0.03 : -0.03), l = i % 2 ? 4 : 6.5; q.poly([[x + Math.cos(t - 0.13) * (rx - 1), y + Math.sin(t - 0.13) * (ry - 1)], [x + Math.cos(t + 0.13) * (rx - 1), y + Math.sin(t + 0.13) * (ry - 1)], [x + Math.cos(t) * (rx + l), y + Math.sin(t) * (ry + l)]], sage) }
      q.ellipse(x, y, rx, ry, round(x, y, rx, ry, pale, sage, moss)); q.poly([[x - rx * 0.97, y + 4], [x + rx * 0.97, y + 4], [x + rx * 0.9, y + ry - 4], [x + rx * 0.6, y + ry + 3], [x - rx * 0.6, y + ry + 3], [x - rx * 0.9, y + ry - 4]], round(x, y, rx, ry, pale, sage, moss))
      for (let i = 0; i < 9; i++) { const u = x + Math.sin(i * 2.7) * rx * 0.7, v = y - ry * 0.5 + Math.cos(i * 1.9) * ry * 0.35; q.ellipse(u, v, 1.5, 1.1, i % 2 ? pale : moss) }
    })
    const eye = (x: number, y: number, r: number, look: number, rx = r) => before(p, q => {
      q.ellipse(x, y, rx + 2.6, r + 2.6, moss); q.ellipse(x - 0.5, y - 0.6, rx + 1.8, r + 1.8, pale); q.ellipse(x, y, rx + 0.4, r + 0.4, pit); q.ellipse(x, y, rx - 0.6, r - 0.6, hex('#58c98a')); q.ellipse(x - 0.4, y - 0.6, rx * 0.68, r * 0.68, hex('#c4ffd0'))
      q.ellipse(x + look, y, Math.max(1.5, rx * 0.17), r * 0.72, pit); q.rect(x - rx * 0.4, y - r * 0.5, 2, 2, WHITE)
    })
    const collar = (l: number, r: number, y: number) => before(p, q => { q.poly(curve([[l, y + 2], [cx, y + 7], [r, y + 2], [r - 2, y - 3], [cx, y + 1], [l + 2, y - 3], [l, y + 2]], 8), (u) => u < cx - 4 ? sage : moss) })
    const look = [0, 1.5, 0, -1.5][step % 4]
    water()
    if (side) {
      const hx = 64, hy = 26 + d
      arm([[50, 46 + d], [32, 40], [20, 52], [22, 72], [16, 90]], 8, 1, 0.68); arm([[74, 46 + d], [92, 34], [106, 46], [104, 70], [108, 90]], 8, 3, 0.68)
      cape(40, 80); surf(0)
      arm([[48, 44 + d], [30, 24], [13, 32], [13, 62], [19, 92]], 11, 0, 1, 6); dome(hx, hy, 19, 18); eye(hx + 11, hy + 1, 8, look, 6)
      before(p, q => q.poly([[hx + 15, hy + 9], [hx + 21, hy + 13], [hx + 17, hy + 19], [hx + 9, hy + 18]], sage)); p.line(hx + 10, hy + 15, hx + 19, hy + 14, pit)
      collar(45, 80, 45 + d)
      arm([[58, 48 + d], [44, 56], [38, 74], [44, 92]], 10, 2, 0.92, 6); arm([[74, 47 + d], [92, 48], [97, 66], [88, 92]], 10.5, 4, 1, 6)
    } else {
      const hx = X(0), hy = 27 + d
      arm([[X(-16), 46 + d], [X(-36), 50], [X(-46), 66], [X(-40), 80], [X(-47), 91]], 8, 1, 0.68); arm([[X(14), 48 + d], [X(34), 56], [X(44), 46], [X(51), 52], [X(50), 72], [X(48), 90]], 8, 3, 0.68)
      cape(38, 82); surf(0)
      if (back) { arm([[X(-14), 44 + d], [X(-30), 24], [X(-43), 20], [X(-48), 40], [X(-40), 64], [X(-37), 92]], 12, 0, 1, 7); arm([[X(14), 45 + d], [X(34), 34], [X(45), 48], [X(42), 70], [X(30), 92]], 12, 4, 1, 7); dome(hx, hy, 20, 19); before(p, q => { for (let i = 0; i < 4; i++) q.poly([[hx - 2.5, hy - 8 + i * 8], [hx + 2.5, hy - 8 + i * 8], [hx, hy - 14 + i * 8]], pale) }); collar(40, 80, 47 + d); arm([[X(-4), 50 + d], [X(-14), 60], [X(-12), 78], [X(-18), 92]], 9, 2, 0.95, 6); arm([[X(6), 50 + d], [X(14), 62], [X(10), 78], [X(14), 92]], 9, 5, 0.95, 6) }
      else {
        dome(hx, hy, 20, 19); eye(hx - 11, hy + 2, 5, look * 0.5, 4); eye(hx + 7, hy + 1, 9, look, 8.4)
        p.line(hx - 17, hy - 6, hx - 7, hy - 3, pit, 2); p.line(hx - 1, hy - 10, hx + 15, hy - 11, moss, 2); p.line(hx - 8, hy + 14, hx + 4, hy + 15, pit); p.line(hx + 4, hy + 15, hx + 9, hy + 13, pit)
        collar(40, 80, 47 + d)
        arm([[X(-14), 46 + d], [X(-30), 26], [X(-43), 20], [X(-48), 40], [X(-40), 64], [X(-37), 92]], 12, 0, 1, 7); arm([[X(14), 47 + d], [X(34), 34], [X(45), 48], [X(42), 70], [X(30), 92]], 12, 4, 1, 7)
        arm([[X(-10), 50 + d], [X(-22), 58], [X(-20), 76], [X(-26), 92]], 9, 2, 0.95, 6)
      }
    }
    spire(X(-47), 34, 7, 4 * e); spire(X(-33), 20, 6, -2 * e); spire(X(21), 19, 6, 2 * e); spire(X(37), 29, 7, -4 * e); spire(X(-7), 14, 5, e); surf(1)
  }, spark(p, view, step) {
    for (const [x, y] of ([[[12, 80], [70, 76], [104, 82]], [[16, 76], [66, 80], [100, 78]], [[10, 77], [74, 79], [108, 79]], [[18, 79], [62, 77], [96, 81]]] as Pt[][])[step % 4]) p.set(x, y, WHITE)
    if (view === 'side') return
    for (const [u, v] of [[-38, 8], [-32, 12], [34, 10], [41, 7]]) { const x = (view === 'back' ? 60 - u : 60 + u), f = (step + u) % 2 ? 1 : 0; p.set(x, v, hex('#33424a')); p.set(x - 1, v - f, hex('#33424a')); p.set(x + 1, v - f, hex('#33424a')) }
  } },
} satisfies Record<string, Beast>
