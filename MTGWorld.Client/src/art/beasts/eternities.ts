import { type Fill, hex, lit, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, INK, legs, orb, sink, slab, WHITE } from './tools.ts'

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
/** A smooth way through some points, in small steps. */
const curve = (at: Pt[], n = 12): Pt[] => {
  const out: Pt[] = []
  for (let i = 0; i + 1 < at.length; i++) {
    const a = at[Math.max(0, i - 1)], b = at[i], c = at[i + 1], d = at[Math.min(at.length - 1, i + 2)], f = (t: number, k: 0 | 1) => 0.5 * (2 * b[k] + (c[k] - a[k]) * t + (2 * a[k] - 5 * b[k] + 4 * c[k] - d[k]) * t * t + (3 * b[k] - a[k] - 3 * c[k] + d[k]) * t * t * t)
    for (let j = 0; j < n; j++) out.push([f(j / n, 0), f(j / n, 1)])
  }
  return [...out, at[at.length - 1]]
}
const flip = (at: Pt[], w: number): Pt[] => at.map(([x, y]) => [w - x, y])
/** Which way is out from a curve, at one of its points. */
const out = (c: Pt[], i: number): Pt => { const a = c[Math.max(0, i - 1)], b = c[Math.min(c.length - 1, i + 1)], n = Math.hypot(b[0] - a[0], b[1] - a[1]) || 1; return [-(b[1] - a[1]) / n, (b[0] - a[0]) / n] }

const OURO = 84
/** The vines of the Ouroboroid: the great one, and the small ones about it, as [points, thick at the root, thick at the tip]. */
const vines = (view: string, step: number) => {
  const w = [0, 1.6, 0, -1.6][step % 4], v = [1.2, 0, -1.2, 0][step % 4]
  const great: Pt[] = view === 'side'
    ? [[32, 76], [37, 64], [50, 54 + v * 0.3], [61 + w * 0.4, 46], [59 + w, 36 + v * 0.5], [48 + w, 35 + v], [36 + w, 42 + v], [22 + w, 43 + v], [12 + w * 1.2, 34 + v], [12 + w * 1.5, 19 + v], [23 + w * 2, 11.5 + v], [36 + w * 2, 12 + v], [45 + w * 2, 15 + v]]
    : [[42, 76], [54, 66], [66 + w * 0.4, 51], [67 + w, 32 + v * 0.5], [55 + w, 17 + v], [37 + w, 11.5 + v], [22 + w, 20 + v], [23 + w * 1.4, 32 + v], [37 + w * 1.4, 36 + v]]
  const small: [Pt[], number, number][] = [
    [[[27, 75], [23, 63 - v], [14, 56 - v], [7 + w * 0.5, 60 - v], [6 + w * 0.8, 69]], 7, 2], [[[59, 75], [64, 66 + v], [72, 61 + v], [78 - w * 0.4, 65], [78 - w * 0.8, 72]], 7, 2],
  ]
  const turn = (at: Pt[]) => (view === 'back' ? flip(at, OURO) : at)
  return { great: turn(great), small: small.map(([a, b, c]) => [turn(a), b, c] as [Pt[], number, number]) }
}

const BARK = hex('#23263c'), TRIM = hex('#b4c1d8')
const CLOUD = ['#5cf0c8', '#27b8a8', '#1a7f97', '#26588e', '#33356f', '#4a2a6a', '#7a2f6c'].map(hex)
/** A cloud among the stars: 0 is its bright edge, 1 is the dark red of its foot. */
const mist = (t: number): RGB => CLOUD[Math.max(0, Math.min(6, Math.floor(t * 7)))]
const grain = (x: number, y: number) => Math.sin(x * 0.42 + y * 0.23) * 0.5 + Math.sin(y * 0.51 - x * 0.19 + 2) * 0.5

/** Edge of Eternities. */
export const ETERNITIES = {
  /** A sundew the size of a tower, looping up out of a drift of snow: green, flecked with yellow, beaded with sticky hairs, and at its tip a red bloom like a shrimp with feelers. */
  ouroboroid: { w: OURO, h: 84, body: 42, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', green = hex('#6fae3a'), deep = hex('#3c7434'), lime = hex('#b9d94e'), cream = hex('#f0f2a4'), red = hex('#dc4a34'), dark = hex('#96282c'), coral = hex('#ff8a62'), snow = hex('#f2f6ff'), shade = hex('#b9cbe8'), d = sink(step)
    const { great, small } = vines(view, step)
    const vine = (q: Pixels, at: Pt[], w0: number, w1: number) => {
      const c = curve(at), r = (i: number) => (w0 + (w1 - w0) * (i / c.length)) / 2, e = back ? -1 : 1
      c.forEach(([x, y], i) => { const [u, v] = out(c, i); q.ellipse(x, y, r(i), r(i), deep); if (w0 > 8 && i % 6 === 0) for (const k of [-1, 1]) q.rect(x + u * k * (r(i) + 0.5), y + v * k * (r(i) + 0.5), 1, 1, green) })
      c.forEach(([x, y], i) => { const [u, v] = out(c, i), k = r(i) * 0.3 * e; q.ellipse(x - u * k, y - v * k, r(i) * 0.74, r(i) * 0.74, green) })
      c.forEach(([x, y], i) => { const [u, v] = out(c, i), k = r(i) * 0.55 * e; q.ellipse(x - u * k, y - v * k, Math.max(0.8, r(i) * 0.36), Math.max(0.8, r(i) * 0.36), lime) })
      // Yellow flecks, thick at the root and fewer above.
      if (w0 > 6) c.forEach(([x, y], i) => { if (i % 4 || i > c.length * 0.75) return; const [u, v] = out(c, i), k = r(i) * ((i / 4) % 2 ? 0.35 : -0.15) * e; q.rect(x + u * k, y + v * k, i < c.length * 0.35 ? 2 : 1, i < c.length * 0.35 ? 2 : 1, cream) })
    }
    const bloom = (q: Pixels) => {
      const [x, y] = great[great.length - 1], wag = [0, 1, 0, -1][step % 4]
      if (side) {
        for (const [a, b, c] of [[[x - 2, y - 3], [x - 7, y - 9], [x - 13 + wag, y - 6]], [[x - 3, y + 4], [x - 8, y + 10], [x - 4 + wag, y + 14]]] as Pt[][]) for (const t of curve([a, b, c], 8)) q.rect(t[0], t[1], 1, 1, red)
        for (const [u, v] of [[20, -6 + d], [22, 0], [19, 6 - d], [12, 10]]) bar(q, [x + 2, y + v * 0.3], [x + u, y + v], 5, v < 0 ? red : dark, 1.2)
        for (const [u, v] of [[-3, -7], [3, -8], [9, -7]]) bar(q, [x + u + 2, y], [x + u - 1, y + v], 4, dark, 1)
        q.ellipse(x + 4, y, 8, 5.6, ball(red, x + 4, y, 8, 5.6)); for (const u of [0, 4]) q.line(x + u - 1, y - 4, x + u + 1, y + 3, dark); q.line(x, y - 4, x + 9, y - 3, coral)
        q.ellipse(x + 8, y - 1, 2.4, 2.4, WHITE); q.rect(x + 8, y - 2, 2, 2, INK); q.rect(x + 8, y + 3, 4, 1, hex('#5a1620'))
        return
      }
      const cy = y + 2
      // Feelers that curl up over it, and spikes that hang and spread like a shrimp's legs.
      for (const e of [-1, 1]) for (const t of curve([[x + e * 3, cy - 4], [x + e * 7, cy - 12], [x + e * (13 + wag), cy - 13], [x + e * 14, cy - 8], [x + e * 11, cy - 8]], 8)) q.rect(t[0], t[1], 1, 1, coral)
      ;[[-15, 1], [15, 1], [-14, 9], [14, 9], [-9, 16], [9, 16], [-3, 20], [4, 19]].forEach(([u, v], i) => bar(q, [x + u * 0.25, cy + v * 0.2], [x + u + ((i + step) % 2), cy + v + ((i + step) % 3)], 6, i % 4 < 2 ? red : dark, 1.2))
      for (const u of [-5, 0, 5]) bar(q, [x + u, cy - 3], [x + u * 1.4, cy - 10], 4, dark, 1)
      orb(q, x, cy, 7.5, 7, red); if (back) { q.ellipse(x, cy, 3, 3, green); return }
      q.rect(x - 2, cy - 6, 4, 1, coral); for (const e of [-1, 1]) { const u = e < 0 ? x - 5 : x + 2; q.rect(u, cy - 3, 3, 4, WHITE); q.rect(e < 0 ? u + 1 : u, cy - 2, 2, 3, INK) }
      q.rect(x - 2, cy + 3, 4, 2, hex('#5a1620')); q.rect(x - 1, cy + 3, 1, 1, WHITE)
    }
    small.forEach(([a, b, c]) => before(p, q => vine(q, a, b, c)))
    if (back) before(p, bloom)
    before(p, q => vine(q, great, 12, 5)); if (!back) before(p, bloom)
    // The drift it comes up through, which goes along with it.
    before(p, q => { q.poly([[3, 82], [7, 77], [15, 75 + d], [22, 75], [30, 71 + d], [41, 70], [50, 73 + d], [57, 74], [66, 74 + d], [75, 77], [81, 82]], (x, y) => (y > 80 ? hex('#93aad2') : y > 77 + Math.sin(x * 0.45) * 1.6 ? shade : snow)); for (const [x, y, l] of [[16, 77, 7], [36, 74, 9], [60, 76, 8]]) q.line(x, y, x + l, y + 1, shade) })
  }, spark(p, view, step) {
    const { great, small } = vines(view, step), hairs = (at: Pt[], w0: number, w1: number, every: number, from: number, to: number) => { const c = curve(at); for (let i = from; i < c.length - to; i += every) { const [u, v] = out(c, i), e = (i / every) % 2 < 1 ? 1 : -1, r = (w0 + (w1 - w0) * (i / c.length)) / 2 + 1, a: Pt = [c[i][0] + u * e * r, c[i][1] + v * e * r], b: Pt = [c[i][0] + u * e * (r + 4), c[i][1] + v * e * (r + 4)]; p.line(a[0], a[1], b[0], b[1], hex('#a8cf52')); p.rect(b[0], b[1], 1.5, 1.5, hex('#fffbd0')) } }
    hairs(great, 12, 5, 7, 20, 16); small.slice(0, 2).forEach(([a, b, c]) => hairs(a, b, c, 9, 14, 4))
  } },

  /** A violet-gray sphinx adrift in space: a bald blue face in a hood of bands, chips of light about its head, too many dark wings edged in rust, a long thin tail, and a small silver fish it is asking something. */
  quantumRiddler: { w: 104, h: 82, body: 46, flies: true, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', s = legs(step), d = sink(step), flap = [0, 4, 1, -4][step % 4], cx = 52
    const hide = hex('#8d84a6'), dim = hex('#5f5780'), pale = hex('#b9b1cb'), wing = hex('#4d4668'), fold = hex('#383350'), rust = hex('#c4553c'), blood = hex('#8a3434'), face = hex('#a9c6e4'), claw = hex('#2c2740')
    // A wing: dark skin in long blades under an arm of rust with thorns on it.
    const fan = (q: Pixels, a: Pt, wrist: Pt, tip: Pt, low: Pt, t: number) => {
      const m: Pt = [(tip[0] + low[0]) / 2 * 0.8 + wrist[0] * 0.2, (tip[1] + low[1]) / 2 * 0.8 + wrist[1] * 0.2], m2: Pt = [(low[0] + a[0]) / 2, (low[1] + a[1]) / 2 - 3], wide = Math.hypot(tip[0] - a[0], tip[1] - a[1])
      q.poly([a, wrist, tip, m, low, m2], (x, y) => lit(Math.hypot(x - wrist[0], y - wrist[1]) > wide * 0.45 ? wing : fold, t))
      q.line(wrist[0], wrist[1], m[0], m[1], lit(fold, t * 0.8)); q.line(wrist[0], wrist[1], low[0], low[1], lit(fold, t * 0.8)); q.line(wrist[0] + 1, wrist[1], low[0] + 1, low[1], lit(hide, t * 0.8))
      bar(q, a, wrist, 7, lit(rust, t), 5); bar(q, wrist, tip, 5, lit(rust, t), 1.5); bar(q, a, wrist, 3, lit(blood, t), 2); q.ellipse(wrist[0], wrist[1], 2.5, 2.5, lit(rust, t))
      for (const k of [0.25, 0.5, 0.75]) { const x = wrist[0] + (tip[0] - wrist[0]) * k, y = wrist[1] + (tip[1] - wrist[1]) * k; q.rect(x, y - 3, 1, 2, lit(claw, t)) } bar(q, wrist, [wrist[0] + Math.sign(wrist[0] - tip[0]) * 3, wrist[1] - 4], 2.4, claw, 1)
    }
    const paw = (q: Pixels, at: Pt[], t: number, dir = 1) => { limb(q, at, 7.5, lit(hide, t), 5); const [x, y] = at[at.length - 1]; q.ellipse(x, y, 3.6, 3, lit(pale, t)); for (const u of [-3, 0, 3]) { bar(q, [x + u * 0.8, y + 1], [x + u + dir, y + 5], 2.2, lit(pale, t), 1.6); q.rect(x + u + dir - 0.5, y + 5, 1, 2, claw) } }
    const tail = (q: Pixels, at: Pt[]) => { const c = curve(at); c.forEach(([x, y], i) => q.ellipse(x, y, 2 - i / c.length, 2 - i / c.length, i % 8 < 4 ? dim : hide)); const [x, y] = at[at.length - 1]; for (const a of [-1, -0.4, 0.2, 0.8]) bar(q, [x, y], [x + Math.sin(a) * 7, y - Math.cos(a) * 7], 2, rust, 1) }
    const fish = (x: number, y: number, e: number) => { const b = y + d; p.ellipse(x, b, 3.4, 2.2, hex('#c9dcf0')); p.poly([[x + e * 2, b], [x + e * 6, b - 3], [x + e * 6, b + 3]], hex('#7fa0cc')); p.rect(x - e * 2, b - 1, 1, 1, INK) }
    if (side) {
      tail(p, [[26, 50 + d], [17, 58], [13, 69 + s], [5, 71 + s], [4, 60 + s], [9, 53 + s]])
      // The far wings, then the near ones.
      before(p, q => fan(q, [60, 40 + d], [72, 18 - flap * 0.6], [91, 7 - flap], [80, 32 - flap * 0.5], 0.78)); before(p, q => fan(q, [36, 44 + d], [30, 30 + flap * 0.5], [8, 15 + flap], [18, 38 + flap * 0.5], 0.8))
      before(p, q => paw(q, [[64, 50 + d], [68, 60], [70 + s * 2, 67]], 0.78)); before(p, q => paw(q, [[30, 50 + d], [25, 60], [17 - s * 2, 64]], 0.78, -1))
      p.poly([[22, 48 + d], [28, 41 + d], [42, 42 + d], [56, 36 + d], [68, 39 + d], [71, 50 + d], [62, 58 + d], [46, 55 + d], [32, 57 + d], [24, 54 + d]], ball(hide, 46, 48 + d, 25, 12)); p.line(36, 54 + d, 46, 52 + d, dim); for (const u of [52, 56, 60]) p.line(u, 51 + d, u + 2, 55 + d, dim)
      before(p, q => paw(q, [[32, 51 + d], [31, 62], [23 + s * 2, 70]], 1, -1)); before(p, q => paw(q, [[58, 50 + d], [60, 63], [59 - s * 2, 72]], 1))
      // The hood comes down over the back of the head.
      before(p, q => { q.poly([[59, 36 + d], [70, 31 + d], [82, 34 + d], [87, 40 + d], [82, 54 + d], [70, 54 + d], [62, 49 + d]], hide); for (let i = 0; i < 5; i++) { q.line(63 + i * 4, 34 + d + (i > 2 ? 1 : 0), 62 + i * 4, 52 + d, dim, 2); q.line(62 + i * 4, 35 + d, 61 + i * 4, 50 + d, pale) } })
      before(p, q => { q.ellipse(84, 46 + d, 7.5, 8, ball(face, 84, 46 + d, 7.5, 8)); q.rect(90, 46 + d, 3, 3, face); q.rect(86, 44 + d, 3, 3, INK); q.rect(87, 44 + d, 1, 1, WHITE); q.rect(87, 51 + d, 4, 1, dim); q.line(85, 41 + d, 89, 42 + d, dim) })
      before(p, q => fan(q, [56, 42 + d], [50, 20 - flap * 0.6], [17, 4 - flap * 0.7 + 2], [32, 34 - flap * 0.4], 1)); fish(96, 62, 1); return
    }
    const e = back ? -1 : 1, X = (u: number) => cx + e * u
    tail(p, [[X(4), 58], [X(20), 72], [X(34), 75 + s], [X(41), 67 + s]])
    for (const k of [-1, 1]) { const t = k < 0 ? 1 : 0.86; before(p, q => fan(q, [cx + k * 6, 48 + d], [cx + k * 21, 41 + flap * 0.5], [cx + k * 45, 50 + flap], [cx + k * 24, 58 + flap * 0.4], t * 0.85)); before(p, q => fan(q, [cx + k * 7, 42 + d], [cx + k * 20, 15 - flap * 0.6], [cx + k * 48, 9 - flap], [cx + k * 29, 38 - flap * 0.5], t)) }
    for (const k of [-1, 1]) before(p, q => paw(q, [[cx + k * 7, 58 + d], [cx + k * 12, 64], [cx + k * 11, 70 - k * s * 1.5]], 0.78, k))
    before(p, q => { q.ellipse(cx, 50 + d, 12, 14, ball(hide, cx, 50 + d, 12, 14)); if (!back) for (const v of [0, 4, 8]) q.rect(cx - 5 + v / 4, 53 + d + v, 10 - v / 2, 1, dim); else for (const v of [0, 5, 10]) { q.rect(cx - 1, 47 + d + v, 2, 3, dim) } })
    if (!back) for (const k of [-1, 1]) before(p, q => paw(q, [[cx + k * 9, 50 + d], [cx + k * 10, 61], [cx + k * 6, 71 + k * s * 1.5]], k < 0 ? 1 : 0.9, 0))
    const hy = 34 + d
    before(p, q => { q.poly([[cx - 4, hy - 13], [cx + 4, hy - 13], [cx + 9, hy - 10], [cx + 12, hy - 4], [cx + 13, hy + 5], [cx + 11, hy + 12], [cx + 5, hy + 16], [cx - 5, hy + 16], [cx - 11, hy + 12], [cx - 13, hy + 5], [cx - 12, hy - 4], [cx - 9, hy - 10]], slab(hide, cx - 13, 26)); for (let x = cx - 13; x < cx + 13; x++) for (let i = 0; i < 6; i++) { const y = Math.round(hy - 9 + i * 4 + ((x + 0.5 - cx) / 13) ** 2 * (back ? -3 : 3)); if (q.solid(x, y)) q.set(x, y, pale); if (q.solid(x, y + 1)) q.set(x, y + 1, dim) } })
    if (back) return
    before(p, q => { const f = ball(face, cx, hy, 8, 9); q.ellipse(cx, hy, 8, 9, f); for (const k of [-1, 1]) { const u = k < 0 ? cx - 6 : cx + 2; q.rect(u, hy - 1, 4, 3, INK); q.rect(u + 1, hy - 1, 1, 1, WHITE); q.line(cx + k * 6 - 0.5, hy - 3 - (k > 0 ? 2 : 0), cx + k * 2 - 0.5, hy - 3, dim) } q.rect(cx - 1, hy + 1, 2, 3, lit(face, 0.82)); q.rect(cx - 2, hy + 5, 5, 1, dim); q.set(cx + 3, hy + 4, dim) })
    fish(cx - 24, 72, -1)
  }, spark(p, view, step) {
    const d = sink(step), side = view === 'side', c: Pt = side ? [84, 44 + d] : [52, 32 + d]
    for (let i = 0; i < 9; i++) { const a = side ? -1.5 + i * 0.32 : Math.PI + (i / 8) * Math.PI, r = (side ? 11 : 15) + ((i + step) % 3) * 1.6, x = c[0] + Math.cos(a) * r, y = c[1] + Math.sin(a) * r; p.rect(x, y, i % 2 ? 2 : 1, 2, i % 3 ? hex('#ffd9e0') : hex('#ff8f86')) }
  } },

  /** A Lhurgoyf made of a nebula: a crown of teal spikes round a pit of a mouth, a row of eyes that are stars, and two great glowing claws, with violet cloud for the rest of it. */
  cosmogoyf: { w: 96, h: 78, body: 44, glow: 0.42, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', s = legs(step), d = sink(step), w = [0, 1.5, 0, -1.5][step % 4], cx = side ? 42 : 48
    const mint = hex('#8dffdc'), teal = hex('#2fc4ae'), sea = hex('#1a8a98'), pit = hex('#2b0f3c'), plum = hex('#571f58')
    const cloud: Fill = (x, y) => mist((y - 18) / 62 + grain(x + step * 1.5, y) * 0.17 + 0.12)
    // The cloud below, in rags which trail and stir.
    const body = (q: Pixels) => {
      const l = side ? 20 : 25, r = side ? 15 : 25
      q.poly([[cx - 13, 26 + d], [cx + 12, 26 + d], [cx + r, 40], [cx + r - 4, 56], [cx + r - 1 + w, 69], [cx + r - 7, 65], [cx + 9 + w, 75], [cx + 3, 67], [cx - 3 - w, 75], [cx - 9, 66], [cx - 14 + w, 73], [cx - l + 6, 63], [cx - l - 2 - w, 69], [cx - l + 2, 54], [cx - l, 40]], cloud)
      for (const [x, y, k] of [[-l + 2, 36, 8], [r - 2, 37, 8], [-l + 6, 52, 8], [r - 6, 53, 8]]) q.ellipse(cx + x, y + d, k, k * 0.9, cloud)
    }
    // A hand: knuckles and four hooked claws, bright at the rim.
    const hand = (q: Pixels, arm: Pt, [x, y]: Pt, e: number, t: number) => {
      limb(q, [arm, [(arm[0] + x) / 2, (arm[1] + y) / 2 - 3], [x, y]], 11, (u, v) => lit(grain(u, v) > 0 ? sea : hex('#21679a'), t), 9); q.ellipse(x, y, 8, 5, lit(teal, t))
      for (const [u, l, k] of [[-8, 9, -2], [-3, 13, -1], [3, 13, 0], [8, 10, 2]]) { const h = y - 4 + u * u * 0.09, a: Pt = [x + u, h], b: Pt = [x + u * 1.3 + k, h + l * 0.6], c: Pt = [x + u * 0.95 - e * 2, h + l + 6]; q.ellipse(a[0], a[1] - 1, 3, 3, lit(mint, t)); bar(q, a, b, 5, lit(teal, t), 4); bar(q, b, c, 4, lit(mint, t), 1); q.line(a[0] + 1, a[1] + 1, b[0] + 1, b[1], lit(sea, t)) }
    }
    const spikes = (q: Pixels, x: number, y: number, from: number, to: number, n: number, long: number, root: number) => { for (let i = 0; i < n; i++) { const a = from + ((to - from) * i) / (n - 1), l = long * (i % 2 ? 0.76 : 1) + ((i + step) % 3) * 1.2, c = Math.cos(a), z = Math.sin(a); bar(q, [x + c * root, y + z * root], [x + c * l, y + z * l], 7.5, i % 2 ? sea : teal, 1); q.line(x + c * (root + 5), y + z * (root + 5), x + c * (l - 1), y + z * (l - 1), mint) } }
    if (side) {
      before(p, q => hand(q, [50, 40 + d], [72, 47 - s * 3], 1, 0.75)); body(p)
      const x = 50, y = 28 + d
      before(p, q => {
        spikes(q, x - 2, y, Math.PI * 0.62, Math.PI * 1.78, 13, 26, 9)
        // The jaws gape to the right.
        q.poly([[x - 12, y - 6], [x - 4, y - 13], [x + 8, y - 13], [x + 20, y - 7], [x + 22, y - 1], [x + 8, y - 3], [x + 2, y + 3], [x + 8, y + 10], [x + 19, y + 11], [x + 16, y + 16], [x + 4, y + 17], [x - 8, y + 12], [x - 13, y + 3]], (u, v) => (grain(u, v) > 0.15 ? sea : teal))
        q.poly([[x + 21, y - 1], [x + 8, y - 3], [x + 1, y + 3], [x + 8, y + 10], [x + 18, y + 11], [x + 13, y + 5]], (u) => (u < x + 7 ? pit : plum))
        for (let i = 0; i < 4; i++) { q.poly([[x + 6 + i * 4, y - 4], [x + 10 + i * 4, y - 3], [x + 8 + i * 4, y + 3]], mint); q.poly([[x + 5 + i * 3.6, y + 11], [x + 9 + i * 3.6, y + 11], [x + 7 + i * 3.6, y + 6]], mint) }
        q.line(x - 4, y - 12, x + 8, y - 12, mint); q.line(x + 8, y - 12, x + 20, y - 7, mint)
      })
      before(p, q => hand(q, [38, 44 + d], [30, 54 + s * 3], -1, 1)); return
    }
    body(p)
    const y = 31 + d
    for (const e of [-1, 1]) before(p, q => hand(q, [cx + e * 17, 45 + d], [cx + e * 31, (e < 0) !== back ? 38 - s * 2 : 50 + s * 2], e, e < 0 ? 1 : 0.9))
    before(p, q => { spikes(q, cx, y, Math.PI * 0.8, Math.PI * 2.2, 17, 26, 9); spikes(q, cx, y + 1, Math.PI * 0.12, Math.PI * 0.88, 8, 20, 9); q.ellipse(cx, y, 14, 15, (u, v) => (grain(u * 1.4, v * 1.4) > 0.2 ? sea : teal)) })
    if (back) { before(p, q => spikes(q, cx, y + 4, Math.PI * 1.1, Math.PI * 1.9, 7, 15, 2)); before(p, q => spikes(q, cx, y + 12, Math.PI * 1.1, Math.PI * 1.9, 7, 13, 2)); return }
    p.ellipse(cx, y + 4, 9, 10, plum); p.ellipse(cx, y + 5, 6.5, 8, pit)
    for (let i = 0; i < 5; i++) { const u = cx - 8 + i * 4; p.poly([[u - 2, y - 6 + Math.abs(i - 2) * 1.6], [u + 2, y - 6 + Math.abs(i - 2) * 1.6], [u, y + (i === 2 ? 2 : 1)]], mint); p.poly([[u - 2, y + 15 - Math.abs(i - 2) * 1.8], [u + 2, y + 15 - Math.abs(i - 2) * 1.8], [u, y + 8 - d]], mint) }
  }, spark(p, view, step) {
    const d = sink(step), star = (x: number, y: number, c: RGB, big = false) => { p.set(x, y, WHITE); if (big) for (const [u, v] of [[1, 0], [-1, 0], [0, 1], [0, -1]]) p.set(x + u, y + v, c) }
    const pink = hex('#ffc4e0'), gold = hex('#ffc27a'), ice = hex('#b8fff0')
    if (view === 'front') for (const [u, v] of [[-10, -7], [-5, -10], [5, -10], [10, -7]]) { p.rect(48 + u - 1, 31 + d + v - 1, 3, 3, pink); p.rect(48 + u, 31 + d + v, 1, 1, WHITE) }
    if (view === 'side') for (const [u, v] of [[8, -8], [13, -6], [2, -8]]) { p.rect(50 + u - 1, 28 + d + v - 1, 3, 3, pink); p.rect(50 + u, 28 + d + v, 1, 1, WHITE) }
    const x = view === 'side' ? -4 : 2
    ;[[30, 47], [58, 60], [36, 63], [62, 46], [48, 66], [27, 58], [53, 53]].forEach(([u, v], i) => { if ((i + step) % 4) star(u + x, v, i % 3 ? ice : gold, (i + step) % 4 === 1) })
  } },

  /** A man singing with his eyes shut and his whole heart: black hair swept up, a black coat with flaring silver-edged shoulders, one hand on his breast and the other flung out to the gallery. */
  starfieldVocalist: { w: 68, h: 64, body: 42, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = side ? 30 : back ? 38 : 30, foot = 61, s = legs(step), d = sink(step), hip = foot - 16, top = foot - 31 + d, hy = top - 8, X = (u: number) => cx + e * u
    const skin = hex('#f2bb96'), blush = hex('#dd9274'), coat = hex('#343a58'), light = hex('#56608a'), hair = hex('#1f1d2c'), gleam = hex('#4c5378')
    const leg = (q: Pixels, x: number, x1: number, lift: number, t: number) => { const f = foot - lift; limb(q, [[x, hip], [(x + x1) / 2 + (side ? 1 : 0), hip + 7], [x1, f - 3]], 6, lit(hex('#2c3048'), t), 4.4); q.rect(x1 - 3, f - 3, side ? 8 : 6, 3, lit(BARK, t)); q.rect(x1 - 3, f - 1, side ? 8 : 6, 1, lit(TRIM, t * 0.7)) }
    const palm = (q: Pixels, [x, y]: Pt, k: number) => { q.ellipse(x, y, 2.8, 2.8, skin); for (const [u, v] of [[4, -4], [6, -2], [6, 1]]) bar(q, [x, y], [x + k * u, y + v], 2, skin, 1.5); bar(q, [x, y], [x - k, y - 5], 2, skin, 1.5) }
    const sleeve = (q: Pixels, at: Pt[], t: number) => { limb(q, at, 6.4, lit(coat, t), 4.6); const [, b, c] = at; q.line(at[0][0], at[0][1] - 2, b[0], b[1] - 2, lit(light, t)); const m: Pt = [b[0] + (c[0] - b[0]) * 0.72, b[1] + (c[1] - b[1]) * 0.72]; bar(q, m, [b[0] + (c[0] - b[0]) * 0.86, b[1] + (c[1] - b[1]) * 0.86], 5, TRIM) }
    // A panel that stands out past the shoulder and comes to a point, and its silver edge.
    const flare = (q: Pixels, x: number, k: number, t: number) => { q.poly([[x - k * 7, top + 1], [x + k * 2, top - 3], [x + k * 5, top - 4], [x + k * 4, top + 4], [x - k * 2, top + 12], [x - k * 5, top + 11]], lit(coat, t)); bar(q, [x - k * 6, top + 1], [x + k * 5, top - 4], 1.8, TRIM); bar(q, [x + k * 4, top - 3], [x - k * 3, top + 12], 1.8, lit(TRIM, t)) }
    const raise: Pt[] = [[X(9), top + 4], [X(17), top + 7 - d], [X(25), top + 1 - s * 2]]
    const quiff = (q: Pixels) => { q.poly([[cx - 8, hy + 1], [cx - 9, hy - 5], [cx - 5, hy - 10], [cx + 3, hy - 12], [cx + 9, hy - 9], [cx + 9, hy + 1], [cx + 6, hy - 4], [cx - 3, hy - 4], [cx - 6, hy - 2]], hair); q.line(cx - 4, hy - 9, cx + 5, hy - 10, gleam); q.line(cx - 6, hy - 6, cx + 2, hy - 8, gleam) }
    if (side) {
      before(p, q => { q.poly([[cx - 5, hip - 3], [cx + 4, hip - 3], [cx + 2 - s, foot - 5], [cx - 7 - d * 2, foot - 3], [cx - 11 - d * 3, foot - 8]], x => ((x + 90) % 5 < 1 ? BARK : lit(coat, 0.72))) })
      before(p, q => leg(q, cx - 1, cx - 1 - s * 5, s < 0 ? 1 : 0, 0.75)); before(p, q => { const at: Pt[] = [[cx + 3, top + 4], [cx + 11, top + 6 - d], [cx + 18, top - s * 2]]; sleeve(q, at, 0.85); palm(q, at[2], 1) }); before(p, q => leg(q, cx, cx + s * 5, s > 0 ? 1 : 0, 1))
      p.poly([[cx - 6, top], [cx + 5, top], [cx + 7, top + 6], [cx + 5, hip + 1], [cx - 5, hip + 1]], slab(coat, cx - 6, 13)); p.line(cx + 5, top + 1, cx + 6, top + 8, TRIM); p.rect(cx - 5, hip - 2, 11, 2, BARK)
      before(p, q => { q.poly([[cx - 7, top + 8], [cx + 1, top + 9], [cx + 3, hip + 1], [cx - 1 + s, foot - 8], [cx - 13 - d * 2, foot - 6 - d], [cx - 8, hip - 2]], x => ((x + 90) % 6 < 1 ? BARK : coat)); q.line(cx + 2, hip + 1, cx - 1 + s, foot - 9, TRIM) }); p.ellipse(cx - 1, hip, 2.5, 2.5, TRIM); p.ellipse(cx - 1, hip, 1.4, 1.4, BARK)
      before(p, q => { q.ellipse(cx + 1, hy, 8, 8.5, skin); q.rect(cx + 8, hy, 3, 3, skin); q.ellipse(cx + 3, hy + 3, 2, 1.4, blush); q.rect(cx + 5, hy + 3, 5, 4 + d, hex('#6a1f2c')); q.rect(cx + 5, hy + 3, 5, 1, WHITE); q.rect(cx + 6, hy + 6 + d, 3, 1, hex('#e46a72')); q.rect(cx + 5, hy, 1, 1, INK); q.rect(cx + 6, hy - 1, 2, 1, INK); q.line(cx + 4, hy - 4, cx + 8, hy - 4, hair) })
      before(p, q => { q.poly([[cx - 7, hy + 5], [cx - 9, hy - 3], [cx - 5, hy - 10], [cx + 4, hy - 12], [cx + 11, hy - 9], [cx + 8, hy - 5], [cx + 2, hy - 4], [cx + 1, hy + 2], [cx - 3, hy + 6]], hair); q.line(cx - 4, hy - 8, cx + 6, hy - 10, gleam) }); p.rect(cx - 1, hy - 1, 3, 4, skin); p.rect(cx, hy, 1, 2, blush)
      before(p, q => { const at: Pt[] = [[cx - 2, top + 5], [cx - 4, top + 12], [cx + 5, top + 9]]; sleeve(q, at, 1); q.ellipse(at[2][0] + 1, at[2][1] - 1, 2.8, 2.4, skin); q.rect(at[2][0] + 2, at[2][1] - 3, 3, 1, skin) })
      before(p, q => { q.poly([[cx - 6, top + 5], [cx - 10, top - 4], [cx + 2, top], [cx + 4, top + 5], [cx - 2, top + 8]], coat); bar(q, [cx - 10, top - 4], [cx + 3, top + 1], 1.8, TRIM); bar(q, [cx - 10, top - 3], [cx - 3, top + 8], 1.6, TRIM) }); return
    }
    // The tails of the coat, behind the legs.
    const tails = (q: Pixels, t: number) => q.poly([[cx - 7, hip - 4], [cx + 7, hip - 4], [cx + 11 + d, foot - 9], [cx + 13 + d, foot - 4], [cx + 5, foot - 6], [cx + 1, foot - 12], [cx - 1, foot - 12], [cx - 5, foot - 6], [cx - 13 - d, foot - 4], [cx - 11 - d, foot - 9]], x => lit((x + 90 + s) % 5 < 1 ? BARK : coat, t))
    if (!back) tails(p, 0.72)
    before(p, q => { leg(q, cx - 3.5, cx - 4, s > 0 ? 3 : 0, back ? 0.85 : 1); leg(q, cx + 3.5, cx + 4, s < 0 ? 3 : 0, back ? 1 : 0.85) })
    if (back) { before(p, q => { sleeve(q, raise, 1); palm(q, raise[2], e) }); before(p, q => sleeve(q, [[X(-9), top + 4], [X(-13), top + 11], [X(-4), top + 10]], 0.85)) }
    before(p, q => { q.poly([[cx - 9, top], [cx + 9, top], [cx + 6, hip], [cx - 6, hip]], slab(coat, cx - 8, 16)); if (!back) { q.poly([[cx - 4, top], [cx + 4, top], [cx, top + 7]], BARK); q.line(cx - 5, top, cx - 1, top + 9, TRIM); q.line(cx + 4, top, cx, top + 9, TRIM); q.poly([[cx, top + 9], [cx + 2, top + 12], [cx, top + 15], [cx - 2, top + 12]], TRIM); q.rect(cx - 6, hip - 1, 12, 2, BARK) } })
    if (back) { before(p, q => tails(q, 1)); p.rect(cx - 6, hip - 3, 12, 1, TRIM); p.rect(cx - 1, top + 3, 1, 9, BARK) } else { before(p, q => { for (const k of [-1, 1]) q.poly([[cx + k * 7, hip - 4], [cx + k * 4, hip - 1], [cx + k * 7, foot - 8], [cx + k * (12 + d), foot - 5], [cx + k * 9, hip + 3]], lit(coat, k < 0 ? 1.1 : 0.9)) }); p.ellipse(cx + 7, hip - 1, 2.6, 2.6, TRIM); p.ellipse(cx + 7, hip - 1, 1.4, 1.4, BARK) }
    before(p, q => { q.rect(cx - 4, top - 2, 8, 3, BARK); q.rect(cx - 4, top - 2, 8, 1, TRIM) })
    if (!back) before(p, q => { sleeve(q, raise, 0.92); palm(q, raise[2], 1) })
    before(p, q => { flare(q, cx - 9, -1, 1); flare(q, cx + 9, 1, 0.9) })
    if (!back) before(p, q => { const at: Pt[] = [[cx - 10, top + 5], [cx - 14, top + 12 + d * 0.5], [cx - 2, top + 9]]; sleeve(q, at, 1); q.ellipse(at[2][0], at[2][1], 2.8, 2.6, skin); for (const v of [-2, 0, 2]) q.rect(at[2][0] + 1, at[2][1] + v - 1, 4 - Math.abs(v) / 2, 1, v ? skin : lit(skin, 1.2)) })
    before(p, q => { for (const k of [-1, 1]) q.ellipse(cx + k * 8, hy + 1, 2, 2.6, back ? skin : blush); q.ellipse(cx, hy, 8, 8.5, back ? hair : slab(skin, cx - 8, 16)); if (!back) { quiff(q); return } q.poly([[cx - 8, hy - 3], [cx - 5, hy - 10], [cx + 2, hy - 12], [cx + 8, hy - 9], [cx + 8, hy + 1]], hair); for (const u of [-4, 0, 4]) q.line(cx + u, hy - 9, cx + u * 1.2, hy - 2, gleam); q.rect(cx - 3, hy + 7, 6, 2, skin) })
    if (back) return
    // Shut eyes, smiling, and a mouth with a high note in it.
    for (const k of [-1, 1]) { const u = k < 0 ? cx - 6 : cx + 2; p.rect(u, hy, 1, 1, INK); p.rect(u + 1, hy - 1, 2, 1, INK); p.rect(u + 3, hy, 1, 1, INK); p.rect(u, hy - 3, 4, 1, hair); p.rect(u + (k < 0 ? 0 : 2), hy + 2, 2, 1, blush) }
    p.rect(cx - 3, hy + 3, 6, 3 + d, hex('#6a1f2c')); p.rect(cx - 2, hy + 6 + d, 4, 1, hex('#6a1f2c')); p.rect(cx - 2, hy + 3, 4, 1, WHITE); p.rect(cx - 1, hy + 5 + d, 2, 1, hex('#e46a72'))
  }, spark(p, view, step) {
    const blue = hex('#62c8ff'), ice = hex('#c6f2ff'), at: Pt[] = view === 'side' ? [[50, 12], [58, 20]] : view === 'back' ? [[17, 9], [8, 17]] : [[47, 9], [56, 17]]
    at.forEach(([x, y], i) => { const v = y + [0, -1, -2, -1][(step + i * 2) % 4], c = i ? blue : ice; p.rect(x, v + 4, 3, 2, c); p.rect(x + 2, v, 1, 5, c); if (i) { p.rect(x + 3, v, 2, 1, c); p.rect(x + 4, v + 1, 1, 2, c) } else { p.rect(x + 2, v, 5, 1, c); p.rect(x + 6, v, 1, 5, c); p.rect(x + 4, v + 4, 3, 2, c) } })
  } },

  /** A soldier in white armor up to the chin, with a mane of lit brown hair that streams out behind like a banner, and a broad curved blade of pale gold light held low across the body. */
  cosmograndZenith: { w: 98, h: 66, body: 42, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = side ? 51 : back ? 42 : 56, foot = 63, s = legs(step), d = sink(step), hip = foot - 16, top = foot - 31 + d, hy = top - 8, X = (u: number) => cx + e * u, w = [0, 2, 0, -2][step % 4]
    const armor = hex('#dfe3ea'), gray = hex('#9aa3b8'), dim = hex('#6d7690'), skin = hex('#e9b48e'), hair = hex('#6e4225'), bronze = hex('#a8692f'), gold = hex('#e0a64c'), shine = hex('#ffe09a'), beam = hex('#fff3a8'), edge = hex('#e9cf5a'), grip = hex('#5a3624')
    const mane = (q: Pixels) => {
      // Locks, the farthest first, each with its own wave and a bright upper edge.
      const lock = (at: Pt[], wide: number, f: RGB, rim: RGB) => { const c = curve(at, 12), r = (i: number) => { const t = i / c.length; return wide * (0.75 + Math.sin(t * 2.6) * 0.45) * (t > 0.6 ? 1 - ((t - 0.6) / 0.4) ** 1.5 * 0.9 : 1) / 2 }; c.forEach(([x, y], i) => q.ellipse(x, y, r(i), r(i), f)); c.forEach(([x, y], i) => { q.rect(x, y - r(i) * 0.55, 1, Math.max(1, r(i) * 0.4), rim); if (r(i) > 2.5) q.rect(x, y + r(i) * 0.5, 1, 1, lit(f, 0.7)) }) }
      lock([[X(-3), hy - 1], [X(-14), hy + 3 + d], [X(-25), hy + 8 + w * 0.5], [X(-35), hy + 7 - w * 0.5], [X(-42), hy + 12 + w]], 8, hair, bronze)
      lock([[X(-2), hy - 5], [X(-12), hy - 9 + d], [X(-23), hy - 7 + w * 0.6], [X(-34), hy - 11 - w * 0.5], [X(-46), hy - 9 + w]], 9, bronze, shine)
      lock([[X(-3), hy - 1], [X(-14), hy - 2 + d], [X(-25), hy + 3 + w * 0.7], [X(-37), hy - w * 0.6], [X(-48), hy + 4 + w]], 9, bronze, gold)
      lock([[X(-2), hy - 4], [X(-12), hy - 6 + d], [X(-23), hy - 2 + w * 0.7], [X(-33), hy - 5 - w * 0.6], [X(-43), hy - 2 + w]], 8, gold, shine)
    }
    const leg = (q: Pixels, x: number, x1: number, lift: number, t: number) => { const f = foot - lift; limb(q, [[x, hip], [(x + x1) / 2 + (side ? 1.5 : 0), hip + 7], [x1, f - 3]], 7, lit(armor, t), 5); q.ellipse((x + x1) / 2 + (side ? 2 : 0), hip + 7, 2.6, 2.4, lit(armor, t * 1.15)); q.rect((x + x1) / 2 - 2, hip + 9, 5, 1, lit(gray, t)); q.rect(x1 - 3, f - 3, side ? 8 : 6, 3, lit(armor, t)); q.rect(x1 - 3, f - 1, side ? 8 : 6, 1, lit(dim, t)) }
    const sleeve = (q: Pixels, at: Pt[], t: number) => { limb(q, at, 6, lit(armor, t), 4.6); const [, b, c] = at; q.ellipse(b[0], b[1], 2.8, 2.8, lit(armor, t * 1.12)); q.rect(b[0] - 2, b[1] + 2, 4, 1, lit(gray, t)); q.ellipse(c[0], c[1], 2.7, 2.7, lit(gray, t * 1.1)) }
    const pad = (q: Pixels, x: number, t: number) => { q.ellipse(x, top + 3, 5, 4.4, ball(lit(armor, t), x, top + 3, 5, 4.4)); q.rect(x - 3, top + 5, 6, 1, lit(bronze, t)) }
    // The blade: from the hand out one way, broad in the middle, with notches in its back and a hooked hilt behind the hand.
    const sword = (q: Pixels, [x, y]: Pt, k: number) => {
      for (const t of curve([[x - k * 1, y], [x - k * 6, y - 1], [x - k * 11, y - 4]], 10)) q.ellipse(t[0], t[1], 1.7, 1.7, grip)
      q.rect(x - k * 11 - 1, y - 6, 2, 2, gold); q.poly([[x + k * 2, y - 3], [x + k * 12, y - 4], [x + k * 15, y - 2], [x + k * 21, y - 2], [x + k * 24, y], [x + k * 34, y + 6], [x + k * 22, y + 6], [x + k * 9, y + 4], [x + k * 2, y + 2]], (_, v) => (v < y - 1 ? edge : v < y + 3 ? beam : hex('#fffce0'))); q.line(x + k * 4, y, x + k * 24, y + 3, edge)
    }
    if (side) {
      before(p, q => { sleeve(q, [[cx + 3, top + 4], [cx + 8, top + 10], [cx + 14, top + 9 + s]], 0.78) }); before(p, q => leg(q, cx - 1, cx - 2 - s * 5, s < 0 ? 1 : 0, 0.75)); before(p, q => leg(q, cx, cx + 1 + s * 5, s > 0 ? 1 : 0, 1))
      before(p, q => { q.poly([[cx - 6, top], [cx + 5, top], [cx + 8, top + 6], [cx + 5, hip + 1], [cx - 5, hip + 1]], slab(armor, cx - 6, 14)); q.line(cx + 1, top + 9, cx + 7, top + 8, gray); q.line(cx - 4, hip - 4, cx + 5, hip - 4, gray); q.rect(cx - 5, hip - 1, 11, 2, bronze) })
      before(p, mane)
      before(p, q => { q.ellipse(cx + 1, hy, 8, 8.5, skin); q.rect(cx + 8, hy + 1, 2, 3, skin); q.rect(cx + 5, hy - 1, 2, 3, INK); q.rect(cx + 5, hy - 1, 1, 1, WHITE); q.line(cx + 3, hy - 4, cx + 8, hy - 2.6, hair); q.rect(cx + 6, hy + 5, 3, 1, hex('#b0524a')) })
      before(p, q => { q.poly([[cx - 6, hy + 4], [cx - 5, hy - 7], [cx + 1, hy - 10], [cx + 7, hy - 8], [cx + 8, hy - 4], [cx + 3, hy - 5], [cx - 1, hy + 2]], hair); q.line(cx - 2, hy - 8, cx + 5, hy - 8, bronze); q.line(cx - 4, hy - 5, cx, hy - 6, gold) })
      before(p, q => q.poly([[cx - 6, hy + 2], [cx - 1, hy + 2], [cx + 3, hy + 6], [cx + 8, hy + 7], [cx + 6, top + 2], [cx - 6, top + 2]], armor)); p.line(cx - 4, hy + 6, cx + 3, hy + 9, gray)
      const h: Pt = [cx + 6, top + 15 - s]; before(p, q => { sleeve(q, [[cx - 2, top + 4], [cx - 4, top + 11], h], 1); pad(q, cx - 2, 1) }); before(p, q => sword(q, h, 1)); before(p, q => q.ellipse(h[0], h[1], 2.8, 2.8, gray)); return
    }
    const h: Pt = [X(12), top + 15 - s]
    if (back) { before(p, q => sword(q, h, -e)); before(p, q => sleeve(q, [[X(9), top + 4], [X(15), top + 9], h], 1)); before(p, q => sleeve(q, [[X(-9), top + 4], [X(-16), top + 9], [X(-16), top + 15 + s]], 0.85)) } else before(p, mane)
    before(p, q => { leg(q, cx - 4, cx - 6, s > 0 ? 3 : 0, back ? 0.85 : 1); leg(q, cx + 4, cx + 6, s < 0 ? 3 : 0, back ? 1 : 0.85) })
    before(p, q => { q.poly([[cx - 9, top], [cx + 9, top], [cx + 6, top + 10], [cx + 7, hip + 1], [cx - 7, hip + 1], [cx - 6, top + 10]], slab(armor, cx - 9, 18)); if (back) q.rect(cx - 1, top + 2, 2, 12, gray); else { q.line(cx - 6, top + 7, cx - 1, top + 9, gray); q.line(cx + 5, top + 7, cx, top + 9, gray); q.rect(cx - 1, top + 9, 2, 4, gray); q.rect(cx - 5, top + 12, 10, 1, gray) } q.rect(cx - 7, hip - 1, 14, 2, bronze) })
    before(p, q => { pad(q, cx - 9, 1); pad(q, cx + 9, 0.88) })
    if (!back) { before(p, q => sleeve(q, [[cx - 10, top + 5], [cx - 16, top + 10], [cx - 17, top + 15 + s]], 1)); before(p, q => sword(q, h, -1)); before(p, q => sleeve(q, [[cx + 10, top + 5], [cx + 16, top + 10], h], 0.9)) }
    before(p, q => { q.ellipse(cx, hy, 8, 8.5, back ? hair : slab(skin, cx - 8, 16)); if (!back) { q.poly([[cx - 8, hy + 2], [cx - 9, hy - 4], [cx - 5, hy - 9], [cx, hy - 10], [cx + 5, hy - 9], [cx + 9, hy - 4], [cx + 8, hy + 2], [cx + 5, hy - 4], [cx + 1, hy - 7], [cx - 1, hy - 7], [cx - 5, hy - 4]], hair); q.line(cx - 7, hy - 5, cx - 2, hy - 9, bronze); q.line(cx + 2, hy - 9, cx + 6, hy - 6, bronze) } })
    if (back) { before(p, q => { q.poly([[cx - 6, hy + 5], [cx + 6, hy + 5], [cx + 7, top + 2], [cx - 7, top + 2]], armor) }); before(p, q => { mane(q); q.ellipse(cx, hy - 3, 8, 6.4, hair); for (const u of [-4, 0, 4]) q.line(cx + u, hy - 8, cx + u * 0.4 + 3, hy, bronze) }); return }
    before(p, q => q.poly([[cx - 9, hy + 1], [cx - 6, hy + 4], [cx - 3, hy + 7], [cx + 3, hy + 7], [cx + 6, hy + 4], [cx + 9, hy + 1], [cx + 7, top + 2], [cx - 7, top + 2]], slab(armor, cx - 8, 16))); p.rect(cx - 4, top, 8, 1, gray)
    for (const k of [-1, 1]) { const u = k < 0 ? cx - 5 : cx + 2; p.rect(u, hy - 1, 3, 3, WHITE); p.rect(u + 1, hy - 1, 2, 3, INK); p.rect(u, hy - 2, 3, 1, hex('#3a2418')); p.line(cx + k * 6 - 0.5, hy - 5, cx + k * 2 - 0.5, hy - 3.6, hair) } p.rect(cx - 1, hy + 5, 3, 1, hex('#b0524a'))
  }, spark(p, view, step) {
    if (view === 'back') return
    // Threads of light which curl up off the blade.
    const y = 47 + sink(step) - legs(step), light = hex('#fff6b0'), [x, k] = view === 'side' ? [57, 1] : [68, -1], a = [0, 2, 3, 1][step % 4]
    for (const [from, to, up] of [[16, 35, 5 + a], [20, 32, 8 - a]]) curve([[x + k * from, y - 1], [x + k * (from + 6), y - up], [x + k * (to - 2), y - up + 3], [x + k * to, y + 4]], 6).forEach(([u, v], i) => { if ((i + step) % 4) p.set(u, v, light) })
  } },
} satisfies Record<string, Beast>
