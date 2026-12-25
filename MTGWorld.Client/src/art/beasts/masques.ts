import { type Fill, hex, lit, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, GOLD, INK, legs, orb, sink, STEEL, WHITE } from './tools.ts'

type Pt = [number, number]

/** A straight piece as thick one way as another. */
const bar = (p: Pixels, [x0, y0]: Pt, [x1, y1]: Pt, wide: number, f: Fill) => {
  const n = Math.hypot(x1 - x0, y1 - y0) || 1, u = (-(y1 - y0) / n) * wide / 2, v = ((x1 - x0) / n) * wide / 2
  p.poly([[x0 + u, y0 + v], [x1 + u, y1 + v], [x1 - u, y1 - v], [x0 - u, y0 - v]], f)
}
/** A limb through several joints, round at each. */
const limb = (p: Pixels, at: Pt[], wide: number, f: Fill) => at.forEach((a, i) => { p.ellipse(a[0], a[1], wide / 2, wide / 2, f); if (i) bar(p, at[i - 1], a, wide, f) })
/** Something in front of what is painted already, with a dark edge where the two meet. */
const before = (p: Pixels, draw: (q: Pixels) => void) => {
  const q = new Pixels(p.w, p.h), own = new Pixels(p.w, p.h)
  draw(q); own.data.set(q.data); q.outline()
  for (let y = 0; y < q.h; y++) for (let x = 0; x < q.w; x++) if (own.solid(x, y) || (q.solid(x, y) && p.solid(x, y))) { const k = (y * q.w + x) * 4; p.set(x, y, [q.data[k], q.data[k + 1], q.data[k + 2]]) }
}
/** Points along a smooth curve with two handles. */
const curve = (a: Pt, b: Pt, c: Pt, d: Pt, n: number): Pt[] => Array.from({ length: n + 1 }, (_, i) => { const t = i / n, u = 1 - t; return [0, 1].map(k => u * u * u * a[k] + 3 * u * u * t * b[k] + 3 * u * t * t * c[k] + t * t * t * d[k]) as Pt })
/** A soft thing along a curve, from one thickness to another, lit along its upper side. */
const tube = (p: Pixels, at: Pt[], from: number, to: number, f: RGB) => {
  const r = (i: number) => (from + ((to - from) * i) / (at.length - 1)) / 2
  at.forEach(([x, y], i) => p.ellipse(x, y, Math.max(0.6, r(i)), Math.max(0.6, r(i)), lit(f, 0.76)))
  at.forEach(([x, y], i) => { if (r(i) > 0.9) p.ellipse(x - r(i) * 0.15, y - r(i) * 0.25, r(i) * 0.72, r(i) * 0.7, f) })
  at.forEach(([x, y], i) => { if (r(i) > 1.6) p.set(x - r(i) * 0.3, y - r(i) * 0.55, lit(f, 1.3)) })
}

const LINEN = hex('#f6f1f8'), LILAC = hex('#b9a3d6'), FOLD = hex('#d9cde8'), BROWN = hex('#9a6238')
/** Cloth hung in folds that spread from a point above. */
const folds = (cx: number, y0: number, a: RGB, b: RGB, c: RGB, sway = 0): Fill => (x, y) => { const u = Math.floor((x - cx - sway * (y - y0) * 0.05) / (1 + (y - y0) * 0.028) + 60) % 7; return u === 0 ? c : u === 1 || u === 6 ? b : a }
/** A chalice in the colors of evening, held at the foot. */
const chalice = (q: Pixels, x: number, y: number) => {
  const cup = hex('#8f86b4'), hi = hex('#cfc8ea'), lo = hex('#5b5282')
  q.rect(x - 4, y - 8, 8, 1, hi); q.rect(x - 3, y - 8, 6, 1, hex('#7fd0f0')); q.rect(x - 4, y - 7, 8, 3, cup); q.rect(x - 3, y - 4, 6, 1, cup); q.rect(x - 2, y - 3, 4, 1, lo)
  q.rect(x - 3, y - 7, 1, 3, hi); q.rect(x + 2, y - 7, 2, 3, lo); q.rect(x - 1, y - 6, 2, 1, lo); q.rect(x - 1, y - 2, 2, 2, cup); q.rect(x - 3, y, 6, 1, hi)
}

const SHELL = hex('#f1ecf6'), STRIPE = hex('#5f6cc4'), PINK = hex('#e58bb0'), SEA = hex('#a9dce8'), KELP = hex('#4d9a4c'), LOCKS = hex('#3a2250'), COPPER = hex('#c0683a')

const HIDE = hex('#9b98ad'), STRAW = hex('#e3bd62')
/** Shaggy fur: streaks that hang the way it lies. */
const shag = (cx: number, cy: number, rx: number, ry: number): Fill => { const f = ball(STRAW, cx, cy, rx, ry) as (x: number, y: number) => RGB; return (x, y) => { const h = (x * 5 + Math.floor(y / 3) * 7 + 90) % 9; return h === 0 ? lit(f(x, y), 0.78) : h === 4 ? lit(f(x, y), 1.18) : f(x, y) } }
/** A round of fur with tufts standing out all about. */
const tuft = (p: Pixels, cx: number, cy: number, rx: number, ry: number, n: number, long: number, wag = 0) => {
  const rim: Pt[] = []
  for (let i = 0; i < n * 2; i++) { const a = (i / n) * Math.PI, k = i % 2 ? 0 : long * (0.7 + 0.3 * Math.sin(i * 2.7)); rim.push([cx + Math.cos(a) * (rx + k), cy + Math.sin(a) * (ry + k) + (i % 2 ? 0 : 1.2 + wag * (i % 4 ? 0.6 : 0))]) }
  p.poly(rim, shag(cx, cy, rx, ry))
}

const LEATHER = hex('#7a4a34'), ORANGE = hex('#d8773a'), PALLID = hex('#dfe3ee'), SKINB = hex('#a9b3d0'), PELT = hex('#352c3c'), VERD = hex('#6c8a80'), GUM = hex('#c2607c')

/** Mercadian Masques. */
export const MASQUES = {
  /** A dark, stern man in a white shawl down to the ground, with beads about his brow, who carries a full cup and has never spilled it on purpose. */
  choManno: { w: 46, h: 52, body: 36, paint(p, view, step) {
    const cx = 23, foot = 50, s = legs(step), d = sink(step), back = view === 'back', side = view === 'side', dim = lit(BROWN, 0.7), hi = lit(BROWN, 1.25), net = hex('#5a3f8c')
    const sandal = (x: number, lift: number, wide = 5) => { p.rect(x, foot - 2 - lift, wide, 2, BROWN); p.rect(x, foot - lift, wide, 1, hex('#5b3a28')); p.rect(x + Math.floor(wide / 2), foot - 2 - lift, 1, 2, hex('#5b3a28')) }
    const beads = (q: Pixels, at: Pt[]) => at.forEach(([x, y], i) => q.rect(x, y, 2, i % 3 === 2 ? 1 : 2, i % 2 ? net : WHITE))
    if (side) {
      sandal(cx - 5 - s * 4, s < 0 ? 2 : 0, 6); sandal(cx - 1 + s * 4, s > 0 ? 2 : 0, 6)
      p.poly([[cx - 4, 22 + d], [cx + 4, 21 + d], [cx + 7, 32 + d], [cx + 8 + s, foot - 3], [cx - 8, foot - 3]], folds(cx, 14, FOLD, LILAC, lit(LILAC, 0.8), s))
      p.rect(cx - 2, 33 + d, 9, 3, LILAC); p.rect(cx - 2, 33 + d, 9, 1, LINEN)
      p.rect(cx, 18 + d, 5, 5, dim)
      before(p, q => {
        q.ellipse(cx + 2, 13 + d, 5.4, 6.4, BROWN); q.rect(cx + 7, 13 + d, 2, 2, BROWN); q.set(cx + 9, 14 + d, hi); q.rect(cx + 4, 17 + d, 3, 2, hi); q.rect(cx + 6, 17 + d, 2, 1, dim)
        q.rect(cx + 4, 12 + d, 4, 1, INK); q.rect(cx + 5, 13 + d, 2, 2, WHITE); q.rect(cx + 6, 13 + d, 1, 2, INK)
        q.poly([[cx - 2, 7 + d], [cx + 5, 7 + d], [cx + 8, 11 + d], [cx, 11 + d]], (x, y) => ((x + y) % 3 === 0 ? WHITE : net))
      })
      // The shawl, off the crown and out behind him.
      before(p, q => q.poly([[cx + 5, 6 + d], [cx + 1, 3 + d], [cx - 4, 4 + d], [cx - 7, 9 + d], [cx - 8, 18 + d], [cx - 11, 28 + d], [cx - 15 - d - s, foot - 5], [cx - 13 - s, foot - 1], [cx - 7 - s, foot - 2], [cx - 2, foot - 4], [cx - 1, 34 + d], [cx + 1, 24 + d], [cx, 16 + d], [cx + 1, 10 + d]], folds(cx + 4, 2, LINEN, FOLD, LILAC, s)))
      beads(p, [[cx, 13 + d], [cx, 15 + d], [cx + 1, 17 + d], [cx + 1, 19 + d]])
      before(p, q => { q.poly([[cx - 4, 20 + d], [cx + 2, 20 + d], [cx + 9, 27 + d], [cx + 8, 34 + d], [cx + 2, 38 + d + s], [cx - 4, 36 + d]], folds(cx + 2, 6, LINEN, FOLD, LILAC)); limb(q, [[cx + 7, 29 + d], [cx + 12, 28 + d]], 3.4, BROWN) })
      before(p, q => chalice(q, cx + 14, 28 + d + (s > 0 ? -1 : 0))); p.rect(cx + 12, 26 + d + (s > 0 ? -1 : 0), 4, 2, hi); p.rect(cx + 12, 28 + d + (s > 0 ? -1 : 0), 3, 1, dim)
      return
    }
    sandal(cx - 7, s > 0 ? 3 : 0); sandal(cx + 2, s < 0 ? 3 : 0)
    const shawl: Pt[] = [[cx, 3 + d], [cx + 4, 4 + d], [cx + 8, 9 + d], [cx + 9, 17 + d], [cx + 13, 25 + d], [cx + 14, 36], [cx + 16 + s, foot - 4], [cx + 11 + s, foot - 1], [cx + 6, foot - 3], [cx, foot - 2], [cx - 6, foot - 3], [cx - 11 + s, foot - 1], [cx - 16 + s, foot - 4], [cx - 14, 36], [cx - 13, 25 + d], [cx - 9, 17 + d], [cx - 8, 9 + d], [cx - 4, 4 + d]]
    p.poly(shawl, folds(cx, 2, LINEN, FOLD, LILAC, s))
    if (back) { p.poly([[cx - 8, 10 + d], [cx - 5, 5 + d], [cx, 3 + d], [cx, 18 + d], [cx - 8, 19 + d]], (x, y) => (x + y) % 9 === 0 ? FOLD : LINEN); p.poly([[cx + 3, 5 + d], [cx + 8, 10 + d], [cx + 9, 18 + d], [cx + 4, 19 + d]], FOLD); for (const u of [-1, 1]) p.line(cx + u * 8, 18 + d, cx + u * 2, 21 + d, LILAC); for (const [y, f] of [[22, FOLD], [23, LILAC], [28, FOLD]] as [number, RGB][]) curve([cx - 10, y - 1 + d], [cx - 5, y + 5 + d], [cx + 5, y + 5 + d], [cx + 10, y - 1 + d], 20).forEach(([u, v]) => p.set(u, v, f)); for (const [u, v, l] of [[-9, 30, 12], [-3, 27, 17], [3, 31, 13], [9, 29, 14]]) p.line(cx + u, v + d, cx + u * 1.25 + s, v + l + d, u === 3 ? LILAC : FOLD, 2); return }
    p.poly([[cx - 6, 19 + d], [cx + 6, 19 + d], [cx + 7, 34 + d], [cx + 8 + s, foot - 3], [cx - 8 + s, foot - 3], [cx - 7, 34 + d]], folds(cx, 10, FOLD, LILAC, lit(LILAC, 0.78), s))
    p.poly([[cx - 4, 19 + d], [cx + 4, 19 + d], [cx, 26 + d]], BROWN); p.rect(cx - 7, 36 + d, 14, 3, LILAC); p.rect(cx - 7, 36 + d, 14, 1, LINEN); p.poly([[cx - 2, 36 + d], [cx + 2, 36 + d], [cx + 3 + s, foot - 5], [cx - 1 + s, foot - 5]], LINEN); p.rect(cx - 2, 35 + d, 4, 4, FOLD)
    before(p, q => {
      q.ellipse(cx, 13 + d, 5.6, 6.6, BROWN); q.rect(cx + 3, 11 + d, 2, 6, dim); q.rect(cx - 2, 18 + d, 4, 2, BROWN)
      q.poly([[cx - 5, 11 + d], [cx - 4, 7 + d], [cx + 4, 7 + d], [cx + 5, 11 + d], [cx, 9 + d]], (x, y) => ((x + y + 40) % 3 === 0 ? WHITE : net))
    })
    // One brow is up: he has heard this before.
    p.rect(cx - 5, 12 + d, 4, 1, INK); p.set(cx - 2, 13 + d, INK); p.rect(cx + 1, 11 + d, 4, 1, INK); p.set(cx + 1, 12 + d, INK); for (const x of [cx - 4, cx + 1]) { p.rect(x, 13 + d, 3, 2, x < cx ? WHITE : FOLD); p.rect(x + 1, 13 + d, 1, 2, INK) } p.rect(cx - 1, 13 + d, 1, 3, hi); p.rect(cx - 1, 16 + d, 2, 1, dim); p.rect(cx - 2, 18 + d, 4, 1, hex('#4e2a20')); p.set(cx - 4, 16 + d, dim); p.set(cx + 3, 16 + d, lit(dim, 0.8))
    for (const x of [-7, 5]) beads(p, [0, 1, 2, 3, 4, 5].map(i => [cx + x + (i > 3 ? (x < 0 ? 1 : -1) : 0), 13 + d + i * 2] as Pt))
    for (const e of [-1, 1]) before(p, q => { q.poly([[cx + e * 9, 20 + d], [cx + e * 13, 26 + d], [cx + e * 13, 36 + d], [cx + e * 8, 40 + d], [cx + e * 6, 34 + d], [cx + e * 7, 28 + d]], folds(cx, 4, LINEN, FOLD, LILAC)); limb(q, [[cx + e * 7, 32 + d], [cx + e * 3, 31 + d]], 3.4, e < 0 ? BROWN : dim) })
    before(p, q => chalice(q, cx + Math.round(s * 0.6), 32 + d)); p.rect(cx - 3 + Math.round(s * 0.6), 30 + d, 3, 2, hi); p.rect(cx + Math.round(s * 0.6), 31 + d, 3, 2, BROWN)
  }, spark(p, view, step) {
    if (view === 'back') return
    const x = view === 'side' ? 37 : 23, drop = hex('#8fe0ff'), at: Pt[] = [[[0, 21]], [[-2, 19], [2, 21]], [[1, 20]], [[2, 18], [-1, 21]]][step % 4] as Pt[]
    for (const [u, y] of at) { p.set(x + u, y, drop); p.set(x + u, y + 1, WHITE) }
  } },

  /** A lady of the sea who lives in a striped shell far too large for her, bundled in its pink arms and carried on a green tail. */
  chamberedNautilus: { w: 72, h: 56, body: 36, paint(p, view, step) {
    const foot = 54, s = legs(step), d = sink(step), t = step * Math.PI / 2, back = view === 'back', wig = (i: number) => Math.sin(t + i * 1.9) * 1.6
    const face = (q: Pixels, x: number, y: number, profile: boolean) => {
      q.ellipse(x, y, 5, 5.6, SEA)
      if (profile) { q.rect(x + 4, y, 2, 2, SEA); q.rect(x + 2, y + 4, 3, 2, SEA); q.rect(x + 2, y - 1, 2, 3, INK); q.set(x + 3, y - 1, WHITE); q.rect(x + 1, y - 3, 3, 1, LOCKS); q.rect(x + 3, y + 3, 2, 1, hex('#b0527c')); q.set(x + 1, y + 2, PINK) }
      else { q.rect(x + 3, y - 2, 2, 6, lit(SEA, 0.82)); for (const u of [-4, 1]) { q.rect(x + u, y - 1, 2, 3, INK); q.set(x + u, y - 1, WHITE); q.rect(x + u, y - 3, 3, 1, LOCKS) } q.rect(x - 1, y + 3, 2, 1, hex('#b0527c')); q.set(x - 4, y + 2, PINK); q.set(x + 3, y + 2, PINK) }
    }
    if (view === 'side') {
      const ox = 27, oy = 19 + d, a0 = -0.95
      // The green tail she goes about on, like a snail that has thought better of it.
      tube(p, curve([33, 40], [34, 54], [18, 54], [10, 48 + s], 16), 11, 5, KELP); tube(p, curve([10, 48 + s], [3, 45 + s], [2, 37], [8 - s, 36], 10), 5, 2, KELP); tube(p, curve([33, 42], [38, 50], [42, 53], [49 + s, foot - 2], 10), 10, 4, KELP)
      const R = (a: number) => { const u = (((a0 - a) % (2 * Math.PI)) + 4 * Math.PI) % (2 * Math.PI) / (2 * Math.PI); return u > 0.76 ? 0 : 10.4 * Math.exp(1.2 * u) }
      // The arms that hold her come out of the mouth of the shell.
      for (let i = 0; i < 5; i++) tube(p, curve([31, 18 + i * 3 + d], [40, 14 + i * 4 + d], [44, 18 + i * 3 + d], [50, 22 + i * 2.4 + d], 10), 7, 5, i % 2 ? PINK : lit(PINK, 0.88))
      for (let i = 0; i < 4; i++) tube(p, curve([44, 31 + d], [48 + i * 2, 36 + d], [44 + i * 4, 40 + d + wig(i)], [47 + i * 4 + wig(i + 1), 38 + i % 2 * 5 + d + wig(i)], 9), 3.4, 1.2, i % 2 ? PINK : lit(PINK, 1.15))
      before(p, q => {
        for (let y = 0; y < q.h; y++) for (let x = 0; x < q.w; x++) {
          const u = x + 0.5 - ox, v = y + 0.5 - oy, r = Math.hypot(u, v), a = Math.atan2(v, u), e = R(a); if (r > e || !e) continue
          const wave = Math.sin(a * 12 + Math.log(r + 1) * 4.6), k = u * 0.02 + v * 0.03, f = r < 2.4 ? STRIPE : wave > -0.05 ? SHELL : STRIPE
          q.set(x, y, k > 0.38 ? lit(f, 0.8) : k < -0.3 ? lit(f, 1.12) : f)
        }
      })
      before(p, q => { q.poly([[31, 7 + d], [38, 6 + d], [45, 10 + d], [47, 15 + d], [40, 15 + d], [33, 17 + d], [28, 17 + d]], (x, y) => ((x * 2 + y * 3) % 7 < 2 ? hex('#efe4fb') : hex('#a88fce'))) })
      const hx = 54, hy = 16 + d
      before(p, q => { for (let i = 0; i < 5; i++) tube(q, curve([hx - 1, hy - 5 + i], [hx - 6, hy - 9 + i * 2.4], [hx - 9, hy - 5 + i * 2 + wig(i)], [hx - 13 - i % 2 * 3, hy - 13 + i * 4 + wig(i + 1)], 11), 4.8, 1, i % 2 ? LOCKS : lit(LOCKS, 1.25)) })
      before(p, q => { q.poly([[50, 23 + d], [56, 23 + d], [58, 29 + d], [54, 34 + d], [48, 33 + d]], SEA); tube(q, curve([46, 27 + d], [50, 24 + d], [54, 28 + d], [59, 25 + d], 10), 4.4, 3.4, PINK); tube(q, curve([45, 32 + d], [50, 30 + d], [54, 34 + d], [58, 30 + d], 10), 4.6, 3, lit(PINK, 0.88)) })
      before(p, q => { q.rect(hx - 1, hy + 4, 3, 4, lit(SEA, 0.82)); face(q, hx, hy, true); q.poly([[hx - 6, hy + 2], [hx - 6, hy - 4], [hx - 2, hy - 7], [hx + 3, hy - 6], [hx + 5, hy - 3], [hx, hy - 3], [hx - 2, hy + 1], [hx - 3, hy + 4]], LOCKS); q.line(hx - 3, hy - 6, hx + 1, hy - 6, lit(LOCKS, 1.6)) })
      before(p, q => { limb(q, [[52, 26 + d], [48, 33 + d + s * 0.5], [39, 31 + d + s * 0.5]], 3.2, SEA); q.rect(45, 30 + d + s * 0.5, 3, 5, COPPER); q.rect(36, 29 + d + s * 0.5, 3, 1, SEA); q.rect(36, 32 + d + s * 0.5, 3, 1, SEA) })
      before(p, q => { limb(q, [[56, 26 + d], [61, 30 + d - s], [66, 27 + d - s * 2]], 3, SEA); q.rect(61, 27 + d - s, 2, 4, COPPER) })
      return
    }
    const cx = 36, e = back ? -1 : 1
    const tail = () => { tube(p, curve([cx, 38], [cx, 56], [cx + e * 16, 54], [cx + e * 24, 49 + s], 16), 12, 5, KELP); tube(p, curve([cx + e * 24, 49 + s], [cx + e * 31, 45 + s], [cx + e * 30, 37], [cx + e * (25 + s), 37], 10), 5, 2, KELP); tube(p, curve([cx, 44], [cx - e * 4, 53], [cx - e * 8, 53], [cx - e * (14 + s), foot - 2], 10), 9, 3.6, KELP) }
    // Head on, the shell is a tall ridge with its stripes meeting along the middle.
    const shell = (q: Pixels) => q.ellipse(cx, 22.5 + d, 14.5, 18.8, (x, y) => { const u = Math.abs(x + 0.5 - cx), g = Math.sin((y - d) * 1.05 + u * (back ? -0.55 : 0.55)); const f = u < 1 && back ? STRIPE : g > 0 ? SHELL : STRIPE, k = (x - cx) * 0.03 + (y - 22) * 0.02; return k > 0.38 ? lit(f, 0.8) : k < -0.38 ? lit(f, 1.12) : f })
    const hair = (q: Pixels, y: number) => { for (let i = 0; i < 9; i++) { const u = (i - 4) / 4; tube(q, curve([cx + u * 3, y - 3], [cx + u * 6, y - 10 + Math.abs(u) * 3], [cx + u * 14, y - 7 + Math.abs(u) * 3], [cx + u * 14 + wig(i), y - 17 + Math.abs(u) * 8 + wig(i + 1)], 11), 5, 1, i % 2 ? LOCKS : lit(LOCKS, 1.25)) } }
    const curls = () => { for (let i = 0; i < 6; i++) { const u = i - 2.5; tube(p, curve([cx + u * 3, 33 + d], [cx + u * 6, 37 + d], [cx + u * 7.5, 45 + d - Math.abs(u)], [cx + u * 7 + wig(i) + Math.sign(u) * 3, 40 + d + (i % 2) * 3 + wig(i)], 10), 4.6, 1.3, i % 2 ? PINK : lit(PINK, 0.88)) } }
    const arm = (q: Pixels, u: number) => { limb(q, [[cx + u * 5, 28 + d], [cx + u * 13, 32 + d], [cx + u * 19, 27 + d + s * u]], 3.2, u < 0 ? SEA : lit(SEA, 0.86)); q.rect(cx + u * 14 - 1, 29 + d, 3, 5, COPPER); q.rect(cx + u * 21 - (u < 0 ? 1 : 0), 25 + d + s * u, 1, 2, SEA) }
    if (back) { arm(p, -1); arm(p, 1); hair(p, 19 + d); curls(); tail(); before(p, shell); return }
    tail(); before(p, shell); curls()
    before(p, q => hair(q, 21 + d))
    before(p, q => { q.poly([[cx - 6, 26 + d], [cx + 6, 26 + d], [cx + 5, 36 + d], [cx - 5, 36 + d]], SEA); for (const i of [-2, 2, -1, 1, 0]) tube(q, curve([cx + i * 2.4, 29 + d], [cx + i * 3, 33 + d], [cx + i * 4.4, 36 + d], [cx + i * 5 + wig(i + 2) * 0.6, 42 + d - Math.abs(i)], 10), 5, 3.4, i % 2 ? lit(PINK, 0.86) : PINK); tube(q, curve([cx - 7, 28 + d], [cx - 3, 31 + d], [cx + 3, 28 + d], [cx + 7, 30 + d], 10), 3.6, 3.6, lit(PINK, 1.12)) })
    before(p, q => arm(q, -1)); before(p, q => arm(q, 1))
    const hy = 20 + d
    before(p, q => { q.rect(cx - 1, hy + 4, 3, 4, lit(SEA, 0.82)); face(q, cx, hy, false); q.poly([[cx - 6, hy + 3], [cx - 6, hy - 4], [cx - 2, hy - 7], [cx + 3, hy - 7], [cx + 6, hy - 4], [cx + 6, hy + 3], [cx + 4, hy - 3], [cx, hy - 4], [cx - 4, hy - 3]], LOCKS); q.line(cx - 3, hy - 6, cx, hy - 6, lit(LOCKS, 1.6)) })
  } },

  /** The master of the guild: a hunched mountain of leather and hooks under a white snarl, its spined crest curling over its back, and a blade it leans on like a walking stick. */
  cateranOverlord: { w: 88, h: 76, body: 44, paint(p, view, step) {
    const cx = 44, foot = 74, s = legs(step), d = sink(step) + 6, back = view === 'back', side = view === 'side', dark = lit(PELT, 0.7)
    const crest = (q: Pixels, at: Pt[], from: number, to: number, out: number) => {
      at.forEach(([x, y], i) => { const n = at[Math.min(i + 1, at.length - 1)], b = at[Math.max(i - 1, 0)], l = Math.hypot(n[0] - b[0], n[1] - b[1]) || 1, r = from + ((to - from) * i) / at.length, o = out || (i % 6 === 1 ? 1 : -1), u = ((n[1] - b[1]) / l) * o, v = (-(n[0] - b[0]) / l) * o; if (i % 3 === 1 && i < at.length - 3) q.line(x + u * r, y + v * r, x + u * (r + 4.5) - (n[0] - b[0]) / l * -2, y + v * (r + 4.5) + (n[1] - b[1]) / l * 2, STEEL) })
      at.forEach(([x, y], i) => { const r = from + ((to - from) * i) / at.length; q.ellipse(x, y, r, r, ORANGE) }); at.forEach(([x, y], i) => { const r = from + ((to - from) * i) / at.length - 1; if (r > 0.6) q.ellipse(x, y, r, r, i % 3 === 0 ? hex('#8d90a4') : hex('#4b4a5e')) })
    }
    // The blade: a staff with a ring for a pommel, and at its foot a wheel with crescents of steel.
    const cleaver = (q: Pixels, x: number, dir: number) => {
      const y = 63
      q.rect(x - 1, 9, 3, 52, hex('#9a6a4c')); q.rect(x + 1, 9, 1, 52, hex('#6d4636')); for (const v of [20, 28, 49]) q.rect(x - 2, v, 5, 2, ORANGE); q.rect(x - 2, 6, 5, 4, ORANGE); q.rect(x - 1, 3, 3, 1, ORANGE); q.set(x - 2, 4, ORANGE); q.set(x + 2, 4, ORANGE); q.set(x - 2, 5, ORANGE); q.set(x + 2, 5, ORANGE)
      const big = [...curve([x - dir * 3, y - 6], [x + dir * 6, y - 7], [x + dir * 11, y], [x + dir * 13, y + 8], 9), ...curve([x + dir * 13, y + 8], [x + dir * 8, y + 4], [x + dir * 3, y + 4], [x, y + 3], 6)], small = [...curve([x, y + 5], [x - dir * 6, y + 5], [x - dir * 9, y], [x - dir * 10, y - 7], 7), ...curve([x - dir * 10, y - 7], [x - dir * 6, y - 2], [x - dir * 4, y - 3], [x, y - 4], 6)]
      q.poly(big, STEEL); q.poly(small, lit(STEEL, 0.82)); for (let i = 0; i < 3; i++) q.set(x + dir * (6 + i * 2), y - 1 + i * 2, INK); q.poly([[x - 2, y + 4], [x + 3, y + 4], [x + 1, foot]], STEEL)
      q.ellipse(x + 0.5, y, 4, 4, hex('#8d90a4')); q.ellipse(x + 0.5, y, 2, 2, ORANGE)
    }
    const boot = (x: number, lift: number, f: number, dir: number) => { p.poly([[x - 7, 49], [x + 7, 49], [x + 6, foot - 5 - lift], [x - 6, foot - 5 - lift]], (u, v) => ((u * 3 + v * 2) % 7 < 2 ? dark : lit(PELT, f))); p.rect(x - 6, foot - 9 - lift, 12, 2, lit(ORANGE, f)); p.rect(x - 6 + dir, foot - 5 - lift, 12, 4, lit(SKINB, f * 0.9)); for (const u of [-5, -1, 3]) p.rect(x + u + dir * 2, foot - 2 - lift, 2, 3, lit(PALLID, f)) }
    // Its right hand, or its left: bandaged to the elbow and then a cuff of hooks.
    const cuff = (q: Pixels, a: Pt, b: Pt, f = 1) => { const u = (b[0] - a[0]), v = (b[1] - a[1]), l = Math.hypot(u, v) || 1; for (const k of [0.2, 0.55, 0.9]) q.poly([[a[0] + u * k - u / l * 2, a[1] + v * k - v / l * 2], [a[0] + u * k + u / l * 2, a[1] + v * k + v / l * 2], [a[0] + u * k + v / l * -7, a[1] + v * k + Math.abs(u) / l * 7]], lit(ORANGE, f * 0.85)); limb(q, [a, b], 7, lit(ORANGE, f)); limb(q, [[a[0] - 1, a[1] - 1], [b[0] - 1, b[1] - 1]], 3, lit(hex('#f0c49a'), f)); for (const k of [0.3, 0.7]) q.rect(a[0] + u * k, a[1] + v * k, 2, 2, hex('#a02c2c')) }
    const pauldron = (q: Pixels, x: number, y: number, r: number, f = 1) => { for (let i = 0; i < 9; i++) { const a = i * 0.698 + 0.2; q.poly([[x + Math.cos(a - 0.25) * r, y + Math.sin(a - 0.25) * r], [x + Math.cos(a) * (r + 3.5), y + Math.sin(a) * (r + 3.5)], [x + Math.cos(a + 0.25) * r, y + Math.sin(a + 0.25) * r]], lit(ORANGE, f)) } q.ellipse(x, y, r, r, lit(ORANGE, f)); orb(q, x, y, r - 2, r - 2, lit(VERD, f)); q.ellipse(x, y - 1, 2.4, 2.4, lit(ORANGE, f)); q.rect(x - 1, y - 2, 2, 2, lit(ORANGE, f * 0.6)) }
    const teeth = (q: Pixels, x: number, y: number, w: number, open: number) => { q.rect(x, y, w, open + 4, hex('#4a1c30')); q.rect(x, y, w, 1, GUM); q.rect(x, y + open + 3, w, 1, GUM); for (let i = 0; i < w; i += 2) { q.rect(x + i, y + 1, 1, i % 4 ? 2 : 1 + Math.ceil(open / 2), WHITE); q.rect(x + i + (w > 7 ? 1 : 0), y + open + 1, 1, 2, hex('#eef0dc')) } }
    if (side) {
      boot(cx - 9 - s * 4, s < 0 ? 2 : 0, 0.75, 1)
      before(p, q => { limb(q, [[50, 32 + d], [58, 38 + d]], 6, lit(SKINB, 0.72)); cuff(q, [59, 38 + d], [69, 33 + d], 0.75) })
      boot(cx - 5 + s * 4, s > 0 ? 2 : 0, 1.1, 1)
      crest(p, curve([54, 13 + d], [40, -1 + d], [10, 2 + d], [8, 27 + d + s], 26), 4.4, 2, -1); crest(p, curve([8, 27 + d + s], [7, 36 + s + d], [16, 38 + d + s], [16, 31 + d + s], 12), 2, 1, -1)
      // The body, all in straps.
      p.poly([[24, 24 + d], [32, 14 + d], [46, 13 + d], [56, 24 + d], [57, 38 + d], [51, 54], [28, 54], [22, 38 + d]], ball(LEATHER, 38, 30 + d, 19, 19)); for (const y of [20, 27, 34]) p.line(24, y + 2 + d, 48, y - 2 + d, lit(LEATHER, 0.62)); for (const x of [30, 36]) for (const y of [22, 29, 36]) p.rect(x, y + d, 2, 2, GOLD)
      p.poly([[46, 32 + d], [57, 30 + d], [57, 40 + d], [48, 42 + d]], hex('#6d6788')); teeth(p, 48, 33 + d, 9, 2)
      p.rect(26, 50, 27, 4, INK); for (let i = 0; i < 4; i++) p.rect(29 + i * 6, 51, 3, 2, ORANGE)
      const hx = 57, hy = 21 + d
      before(p, q => {
        q.poly([[hx - 8, hy - 3], [hx - 3, hy - 8], [hx + 4, hy - 7], [hx + 9, hy - 1], [hx + 10, hy + 2], [hx + 6, hy + 4], [hx + 9, hy + 7], [hx + 7, hy + 11], [hx - 2, hy + 11], [hx - 8, hy + 4]], ball(PALLID, hx, hy, 11, 11)); q.poly([[hx - 5, hy - 3], [hx - 11, hy - 11], [hx - 1, hy - 6]], GUM); q.line(hx - 11, hy - 11, hx - 6, hy - 2, PALLID)
        q.poly([[hx - 1, hy + 3], [hx + 10, hy + 2], [hx + 8, hy + 7], [hx, hy + 8]], hex('#4a1c30')); q.line(hx - 1, hy + 2, hx + 9, hy + 2, GUM); for (let i = 0; i < 5; i++) { q.rect(hx + i * 2, hy + 3, 1, i % 2 ? 3 : 2, WHITE); q.rect(hx + 1 + i * 1.7, hy + 6, 1, 2, WHITE) }
        q.rect(hx + 2, hy - 3, 4, 3, INK); q.rect(hx + 3, hy - 2, 2, 1, hex('#ffd84a')); q.line(hx + 1, hy - 4, hx + 6, hy - 3, lit(SKINB, 0.8)); q.rect(hx + 8, hy - 1, 1, 1, INK)
      })
      before(p, q => pauldron(q, 38, 26 + d, 9))
      before(p, q => cleaver(q, 75, -1))
      p.rect(72, 30 + d, 6, 5, lit(SKINB, 0.85)); p.rect(72, 32 + d, 6, 1, lit(SKINB, 0.6))
      before(p, q => { limb(q, [[39, 35 + d], [43, 43 + d]], 6, SKINB); q.rect(39, 38 + d, 6, 1, PALLID); cuff(q, [46, 45 + d], [59, 43 + d + s]); q.rect(62, 41 + d + s, 5, 5, SKINB); for (const v of [0, 2, 4]) { q.rect(66, 41 + v + d + s, 4, 1, SKINB); q.rect(70, 42 + v + d + s, 2, 1, WHITE) } })
      return
    }
    const e = back ? -1 : 1
    boot(cx - 9, s > 0 ? 3 : 0, back ? 0.8 : 1.1, 0); boot(cx + 9, s < 0 ? 3 : 0, back ? 1.1 : 0.8, 0)
    if (!back) { crest(p, curve([cx, 20 + d], [cx + 2, -2 + d], [cx + 30, -1 + d], [cx + 31, 20 + d + s], 24), 4.6, 2, 1); crest(p, curve([cx + 31, 20 + d + s], [cx + 31, 28 + d + s], [cx + 23, 28 + d + s], [cx + 24, 22 + d + s], 9), 2, 1, 1) }
    p.poly([[cx - 18, 26 + d], [cx - 10, 15 + d], [cx + 10, 15 + d], [cx + 18, 26 + d], [cx + 16, 40 + d], [cx + 13, 54], [cx - 13, 54], [cx - 16, 40 + d]], ball(LEATHER, cx, 30 + d, 20, 19))
    p.rect(cx - 14, 50, 28, 4, INK); for (let i = 0; i < 5; i++) if (back || i !== 2) p.rect(cx - 12 + i * 5.4, 51, 3, 2, ORANGE)
    if (back) { for (const y of [22, 29, 36]) { p.rect(cx - 15, y + d, 30, 1, lit(LEATHER, 0.62)); for (const x of [-12, -6, 5, 11]) p.rect(cx + x, y + 2 + d, 2, 2, GOLD) } } else { p.poly([[cx - 11, 32 + d], [cx + 11, 32 + d], [cx + 9, 43 + d], [cx - 9, 43 + d]], hex('#6d6788')); teeth(p, cx - 8, 35 + d, 16, 2); p.rect(cx - 3, 49, 6, 6, ORANGE); p.rect(cx - 1, 51, 2, 2, INK) }
    // The arm that hangs, with all its hooks and claws.
    before(p, q => { limb(q, [[cx + e * 20, 32 + d], [cx + e * 25, 40 + d]], 6, lit(SKINB, 0.86)); cuff(q, [cx + e * 25, 42 + d], [cx + e * 25, 51 + d + s * e], 0.92); q.rect(cx + e * 25 - 3, 54 + d + s * e, 6, 5, lit(SKINB, 0.9)); for (const u of [-4, -1, 2]) { q.rect(cx + e * 25 + u, 58 + d + s * e, 2, 3, lit(SKINB, 0.9)); q.rect(cx + e * 25 + u, 61 + d + s * e, 1, 2, WHITE) } })
    before(p, q => pauldron(q, cx + e * 18, 25 + d, 8, 0.88)); before(p, q => pauldron(q, cx - e * 18, 25 + d, 8))
    before(p, q => cleaver(q, cx - e * 31, e))
    before(p, q => { limb(q, [[cx - e * 20, 32 + d], [cx - e * 22, 41 + d]], 6, SKINB); cuff(q, [cx - e * 24, 41 + d], [cx - e * 29, 35 + d]); q.rect(cx - e * 31 - 3, 30 + d, 7, 5, SKINB); q.rect(cx - e * 31 - 3, 32 + d, 7, 1, lit(SKINB, 0.75)) })
    if (back) { p.ellipse(cx, 18 + d, 9, 7, ball(PALLID, cx, 18 + d, 9, 7)); before(p, q => { crest(q, curve([cx, 11 + d], [cx - 3, 20 + d], [cx + 5, 30 + d], [cx, 42 + d], 20), 4.6, 2.4, 0); crest(q, curve([cx, 42 + d], [cx - 4, 50 + d], [cx - 12 - s, 48 + d], [cx - 10 - s, 41 + d], 10), 2.4, 1, 0) }); return }
    const hy = 21 + d
    before(p, q => {
      for (const u of [-1, 1]) { q.poly([[cx + u * 6, hy - 3], [cx + u * 16, hy - 11], [cx + u * 8, hy + 3]], PALLID); q.poly([[cx + u * 8, hy - 3], [cx + u * 13, hy - 8], [cx + u * 8, hy]], GUM) }
      q.poly([[cx - 6, hy - 8], [cx + 6, hy - 8], [cx + 10, hy - 2], [cx + 9, hy + 8], [cx + 6, hy + 13], [cx - 6, hy + 13], [cx - 9, hy + 8], [cx - 10, hy - 2]], ball(PALLID, cx, hy, 11, 12)); teeth(q, cx - 7, hy + 4, 14, 3); q.rect(cx - 2, hy + 1, 1, 2, INK); q.rect(cx + 1, hy + 1, 1, 2, INK)
      for (const x of [cx - 8, cx + 3]) { q.rect(x, hy - 3, 5, 3, INK); q.rect(x + (x < cx ? 2 : 1), hy - 2, 2, 1, hex('#ffd84a')) } q.line(cx - 9, hy - 5, cx - 3, hy - 3, lit(SKINB, 0.8)); q.line(cx + 8, hy - 5, cx + 2, hy - 3, lit(SKINB, 0.8)); q.rect(cx - 3, hy - 9, 6, 4, ORANGE); q.rect(cx - 2, hy - 8, 4, 2, hex('#4b4a5e'))
    })
  } },

  /** Himself, in state: a very small green goblin inside a very large red robe, with a train of fur and a cane, and a smile about all of it. */
  squee: { w: 68, h: 48, body: 31, paint(p, view, step) {
    const foot = 46, s = legs(step), d = sink(step), back = view === 'back', side = view === 'side', green = hex('#64b45a'), dim = lit(green, 0.7), hi = lit(green, 1.28), red = hex('#a82a30'), deep = hex('#6f1a28'), rose = hex('#cf4540'), plum = hex('#7a4aa6'), furC = hex('#f0ddb8'), cane = hex('#5f8f86')
    const hem = (q: Pixels, at: Pt[]) => at.forEach(([x, y], i) => { q.ellipse(x, y, 2.2, 1.9, i % 3 === 1 ? lit(furC, 0.84) : furC) })
    const cloth = (cx: number): Fill => (x, y) => { const u = Math.floor((x - cx - s * (y - 20) * 0.04) / (1 + (y - 18) * 0.03) + 60) % 8; return u === 0 ? deep : u === 1 ? lit(red, 0.82) : u === 5 ? rose : red }
    const stick = (q: Pixels, a: Pt, b: Pt) => { limb(q, [a, b], 2, cane); const n = 7; for (let i = 0; i < n; i += 2) q.rect(a[0] + (b[0] - a[0]) * i / n, a[1] + (b[1] - a[1]) * i / n, 2, 1, lit(cane, 1.5)) }
    const horn = (q: Pixels, x: number, y: number, dir: number, f: RGB) => { const at = curve([x, y], [x + dir * 4, y - 1], [x + dir * 5, y - 6], [x + dir * 2, y - 10], 9); at.forEach(([u, v], i) => q.ellipse(u, v, 1.9 - i * 0.14, 1.9 - i * 0.14, f)); q.line(at[1][0], at[1][1], at[5][0], at[5][1], hex('#d98a7a')) }
    if (side) {
      const cx = 42, hy = 15 + d
      // The train comes after him, and takes its time.
      const r = (i: number) => Math.sin(step * Math.PI / 2 + i * 1.2) * 1.4
      p.poly([[cx - 6, 24 + d], [cx - 12, 33], [cx - 22, 38 + r(1)], [cx - 34, 42 + r(2)], [cx - 38, foot - 1], [cx, foot - 1]], (x, y) => ((x + y * 3) % 13 < 2 ? deep : (x + y * 3) % 13 < 4 ? rose : red)); hem(p, [[4, foot - 3], [5, foot - 1.5], [9, foot - 1], [13, foot - 1], [17, foot - 1], [21, foot - 1], [25, foot - 1], [29, foot - 1], [33, foot - 1]])
      p.poly([[cx - 6, 21 + d], [cx + 4, 21 + d], [cx + 8, 32], [cx + 9 + s, foot - 1], [cx - 10, foot - 1], [cx - 9, 32]], cloth(cx)); hem(p, [[cx - 7, foot - 1], [cx - 3, foot - 1], [cx + 1, foot - 1], [cx + 5, foot - 1], [cx + 9 + s, foot - 1]]); p.rect(cx + 7 + s * 2, foot - 1, 5, 2, dim)
      // The coat over it, with gold down every seam.
      before(p, q => { q.poly([[cx - 6, 20 + d], [cx + 4, 20 + d], [cx + 7, 27 + d], [cx + 8, 36 + d], [cx - 10, 36 + d], [cx - 9, 26 + d]], cloth(cx)); q.rect(cx - 10, 35 + d, 18, 1, GOLD) }); for (let i = 0; i < 6; i++) p.rect(cx - 9 + i * 3, 36 + d, 2, 2 + (i + step) % 2, plum)
      before(p, q => { q.poly([[cx - 6, 18 + d], [cx + 5, 18 + d], [cx + 7, 22 + d], [cx - 8, 22 + d]], plum); q.rect(cx - 7, 22 + d, 14, 1, GOLD) })
      before(p, q => { horn(q, cx - 1, hy - 3, -1, dim); q.poly([[cx - 5, hy - 5], [cx, hy - 8], [cx + 4, hy - 6], [cx + 6, hy - 2], [cx + 13, hy + 1], [cx + 11, hy + 3], [cx + 7, hy + 3], [cx + 9, hy + 6], [cx + 6, hy + 7], [cx - 1, hy + 5], [cx - 5, hy + 1]], ball(green, cx + 1, hy - 1, 8, 7)) })
      before(p, q => horn(q, cx - 2, hy - 1, -1, green)); p.rect(cx + 2, hy - 4, 5, 1, dim); p.rect(cx + 3, hy - 3, 3, 3, hex('#ffe46a')); p.rect(cx + 3, hy - 3, 3, 1, hi); p.rect(cx + 5, hy - 2, 1, 2, INK); p.line(cx + 2, hy + 3, cx + 7, hy + 4, INK); p.set(cx + 1, hy + 2, INK); p.set(cx + 5, hy + 4, WHITE); p.set(cx + 11, hy + 2, dim)
      const c: Pt = [cx + 13 + s, 32 + d]
      before(p, q => stick(q, [c[0], c[1] - 3], [c[0] + 3 + s * 2, foot]))
      before(p, q => { q.poly([[cx - 4, 22 + d], [cx + 3, 22 + d], [cx + 10 + s, 28 + d], [cx + 9 + s, 34 + d], [cx + 3, 33 + d], [cx - 3, 28 + d]], rose); q.line(cx + 10 + s, 28 + d, cx + 9 + s, 34 + d, GOLD, 2); q.line(cx - 1, 23 + d, cx + 7 + s, 30 + d, GOLD) }); p.rect(c[0] - 2, c[1] - 2, 4, 3, green); p.rect(c[0] - 2, c[1], 4, 1, dim)
      return
    }
    const cx = 34, e = back ? -1 : 1, hy = 15 + d, r = Math.sin(step * Math.PI / 2) * 1.4
    if (!back) { p.poly([[cx + 6, 28], [cx + 16, 36], [cx + 25, 40 + r], [cx + 29, foot - 2], [cx + 8, foot - 1]], (x, y) => ((x * 2 + y * 3) % 13 < 3 ? deep : lit(red, 0.85))); hem(p, [[cx + 28, foot - 5 + r * 0.6], [cx + 30, foot - 3], [cx + 28, foot - 1.5], [cx + 24, foot - 1], [cx + 20, foot - 1], [cx + 16, foot - 1]]) }
    p.poly([[cx - 7, 21 + d], [cx + 7, 21 + d], [cx + 12, 33], [cx + 14 + s, foot - 1], [cx - 14 + s, foot - 1], [cx - 12, 33]], cloth(cx)); if (!back) for (let i = 0; i < 8; i++) hem(p, [[cx - 14 + s + i * 4, foot - 1]])
    if (!back) { p.rect(cx - 7, foot - 1 - (s > 0 ? 1 : 0), 5, 2, green); p.rect(cx + 2, foot - 1 - (s < 0 ? 1 : 0), 5, 2, dim) }
    const coat = (q: Pixels) => { q.poly([[cx - 7, 20 + d], [cx + 7, 20 + d], [cx + 11, 27 + d], [cx + 12, 36 + d], [cx, 39 + d], [cx - 12, 36 + d], [cx - 11, 27 + d]], cloth(cx)); q.line(cx - 12, 36 + d, cx, 39 + d, GOLD); q.line(cx + 12, 36 + d, cx, 39 + d, GOLD) }
    before(p, coat); for (let i = 0; i < 7; i++) { const u = -10 + i * 3; p.rect(cx + u, 38 + d - Math.abs(u) * 0.2, 2, 2 + (i + step) % 2, plum) }
    if (!back) { for (const u of [-2, 1]) p.line(cx + u, 23 + d, cx + u, 37 + d, GOLD); p.line(cx - 5, 24 + d, cx - 7, 33 + d, GOLD); p.line(cx + 5, 24 + d, cx + 7, 33 + d, GOLD); for (const y of [27, 31, 35]) p.set(cx, y + d, GOLD) }
    for (const u of [e, -e]) before(p, q => { q.poly([[cx + u * 6, 21 + d], [cx + u * 11, 22 + d], [cx + u * 16, 32 + d + s * u], [cx + u * 14, 36 + d + s * u], [cx + u * 9, 34 + d + s * u], [cx + u * 7, 28 + d]], u * e < 0 ? rose : lit(red, 0.86)); q.line(cx + u * 16, 32 + d + s * u, cx + u * 9, 35 + d + s * u, GOLD, 1); q.line(cx + u * 9, 23 + d, cx + u * 12, 31 + d + s * u, GOLD) })
    before(p, q => { q.poly([[cx - 6, 18 + d], [cx + 6, 18 + d], [cx + 12, 23 + d], [cx + 6, 25 + d], [cx, 23 + d], [cx - 6, 25 + d], [cx - 12, 23 + d]], plum); q.line(cx - 12, 23 + d, cx - 6, 25 + d, GOLD); q.line(cx + 12, 23 + d, cx + 6, 25 + d, GOLD); q.line(cx - 6, 25 + d, cx, 23 + d, GOLD); q.line(cx + 6, 25 + d, cx, 23 + d, GOLD) })
    const hx = cx - e * 14, hand = 36 + d - s * e
    before(p, q => { stick(q, [hx - e, hand - 3], [hx - e * ((back ? 6 : 4) + s), back ? foot - 5 : foot]); q.rect(hx - e - 1, hand - 2, 4, 4, green) }); p.rect(cx + e * 13 - 1, 36 + d + s * e, 3, 3, dim)
    if (back) {
      // From behind he is mostly train.
      before(p, q => { q.poly([[cx - 8, 31 + d], [cx + 8, 31 + d], [cx + 15, 38], [cx + 21 + r, foot - 5], [cx + 10 + r, foot - 1], [cx - 10 + r, foot - 1], [cx - 21 + r, foot - 5], [cx - 15, 38]], (x, y) => { const u = Math.floor((x - cx - r * (y - 30) * 0.06) / (1 + (y - 30) * 0.09) + 60) % 7; return u === 0 ? deep : u === 4 ? rose : red }); hem(q, Array.from({ length: 15 }, (_, i) => [cx - 21 + r + i * 3, foot - 1 - Math.abs((i - 7) / 7) ** 2.4 * 4] as Pt)) })
      before(p, q => { horn(q, cx - 5, hy - 1, -1, green); horn(q, cx + 4, hy - 1, 1, dim); q.ellipse(cx, hy - 1, 6, 6, ball(green, cx, hy - 1, 6, 6)) }); return
    }
    before(p, q => {
      horn(q, cx - 5, hy - 1, -1, green); horn(q, cx + 4, hy - 1, 1, dim)
      q.poly([[cx - 4, hy - 7], [cx + 4, hy - 7], [cx + 7, hy - 3], [cx + 6, hy + 2], [cx + 2, hy + 7], [cx - 2, hy + 7], [cx - 6, hy + 2], [cx - 7, hy - 3]], ball(green, cx, hy - 1, 8, 8))
    })
    p.line(cx - 6, hy - 5, cx - 2, hy - 4, dim); p.line(cx + 5, hy - 5, cx + 1, hy - 4, dim); for (const x of [cx - 5, cx + 1]) { p.rect(x, hy - 3, 4, 3, hex('#ffe46a')); p.rect(x, hy - 3, 4, 1, hi); p.rect(x + (x < cx ? 2 : 1), hy - 2, 1, 2, INK) } p.rect(cx - 1, hy - 1, 2, 4, hi); p.rect(cx - 1, hy + 2, 2, 1, dim)
    p.line(cx - 4, hy + 2, cx - 2, hy + 4, INK); p.line(cx - 2, hy + 4, cx + 2, hy + 4, INK); p.line(cx + 2, hy + 4, cx + 4, hy + 1, INK); p.set(cx - 1, hy + 4, WHITE); p.set(cx + 2, hy + 4, WHITE)
  } },

  /** An elephant from the neck down and a haystack from the neck up, its nose behind a fistful of black claws, with somebody's arrow still in it. It is more hurt than angry. */
  huntedWumpus: { w: 84, h: 60, body: 39, paint(p, view, step) {
    const foot = 58, s = legs(step), d = sink(step), back = view === 'back', side = view === 'side', dim = lit(HIDE, 0.72), hi = lit(HIDE, 1.2), bone = hex('#cbbfb0'), black = hex('#231d2a')
    const leg = (q: Pixels, x: number, y: number, lift: number, f: RGB, wide = 10) => { q.rect(x - wide / 2, y, wide, foot - y - lift, slabbed(f, x, wide)); q.rect(x - wide / 2 - 1, foot - 3 - lift, wide + 2, 4, f); for (let i = 0; i < 3; i++) q.rect(x - wide / 2 + i * 4 - 0.5, foot - 1 - lift, 2, 2, bone); for (const v of [y + 6, y + 10]) if (v < foot - 5 - lift) q.rect(x - wide / 2 + 1, v, wide - 4, 1, lit(f, 0.8)) }
    const slabbed = (f: RGB, x: number, w: number): Fill => u => (u < x - w * 0.2 ? lit(f, 1.14) : u > x + w * 0.24 ? lit(f, 0.82) : f)
    const wrinkle = (q: Pixels, at: Pt[]) => at.slice(1).forEach((b, i) => q.line(at[i][0], at[i][1], b[0], b[1], dim))
    const arrow = (q: Pixels, x: number, y: number, u: number, v: number) => { q.line(x, y, x + u * 11, y + v * 11, hex('#a87a48')); q.line(x, y + 1, x + u * 11, y + v * 11 + 1, hex('#7a5230')); for (const k of [8, 10, 12]) { q.line(x + u * k, y + v * k, x + u * (k + 2) - v * 3, y + v * (k + 2) + u * 3, WHITE); q.line(x + u * k, y + v * k, x + u * (k + 2) + v * 3, y + v * (k + 2) - u * 3, hex('#e06a5a')) } }
    // One of the black claws that close over its nose.
    const claw = (q: Pixels, a: Pt, b: Pt, c: Pt, e: Pt) => { const at = curve(a, b, c, e, 12); at.forEach(([x, y], i) => q.ellipse(x, y, 2 - i * 0.09, 2 - i * 0.09, i > 7 ? black : i % 3 === 2 ? lit(bone, 0.85) : lit(bone, 1.1))); q.line(at[7][0] - 1, at[7][1] - 1, at[9][0] - 1, at[9][1] - 1, hex('#6a6076')) }
    if (side) {
      const wag = [1, 3, 1, 0][step % 4]
      const tail = curve([13, 34 + d], [5, 32 + d], [7 + wag, 44], [6 + wag, 50], 12); limb(p, tail, 1.8, dim); p.poly([[4 + wag, 48], [9 + wag, 48], [9 + wag * 1.2, 55], [6 + wag * 1.2, 57], [3 + wag, 54]], black)
      leg(p, 22 - s * 3, 40, s < 0 ? 2 : 0, dim); leg(p, 51 + s * 3, 38, s > 0 ? 2 : 0, dim)
      p.poly([[11, 38 + d], [14, 28 + d], [24, 21 + d], [38, 18 + d], [54, 22 + d], [58, 36 + d], [52, 46 + d], [34, 45 + d], [18, 48 + d], [12, 45 + d]], ball(HIDE, 34, 33 + d, 25, 17))
      leg(p, 18 + s * 3, 38 + d, s > 0 ? 2 : 0, HIDE, 11); leg(p, 45 - s * 3, 36 + d, s < 0 ? 2 : 0, HIDE, 11); p.ellipse(18, 38 + d, 8.5, 10, ball(HIDE, 19, 38 + d, 11, 13)); p.ellipse(46, 36 + d, 8, 9, ball(HIDE, 47, 37 + d, 11, 14))
      wrinkle(p, [[18, 27 + d], [21, 34 + d], [26, 41 + d]]); wrinkle(p, [[24, 24 + d], [27, 32 + d], [31, 38 + d]]); wrinkle(p, [[30, 22 + d], [32, 28 + d], [36, 34 + d]]); wrinkle(p, [[12, 38 + d], [17, 41 + d], [23, 41 + d]]); p.line(19, 25 + d, 27, 21 + d, hi)
      before(p, q => arrow(q, 26, 25 + d, -0.9, -0.42 + s * 0.06))
      // The haystack.
      const hx = 54, hy = 23 + d
      before(p, q => { tuft(q, hx - 3, hy, 15, 13, 15, 3, s); q.poly([[hx + 4, hy - 9], [hx + 14, hy - 5], [hx + 18, hy + 1], [hx + 21, hy + 7], [hx + 18, hy + 11], [hx + 8, hy + 13], [hx, hy + 10]], shag(hx + 6, hy + 1, 18, 14)); for (let i = 0; i < 5; i++) q.poly([[hx + 5 + i * 3, hy + 10], [hx + 9 + i * 3, hy + 9], [hx + 6 + i * 3, hy + 15 - i]], i % 2 ? STRAW : lit(STRAW, 0.8)) })
      p.line(hx + 6, hy + 8, hx + 19, hy + 7, lit(STRAW, 0.45)); p.ellipse(hx + 14, hy + 3.5, 2.8, 2.4, black); p.rect(hx + 13, hy + 2, 2, 1, hex('#6a6076'))
      // A small wet eye, and the brow of the misunderstood.
      p.rect(hx + 3, hy - 4, 5, 4, black); p.rect(hx + 4, hy - 4, 2, 2, WHITE); p.set(hx + 6, hy - 1, hex('#7fc4ff')); p.line(hx + 1, hy - 4, hx + 8, hy - 8, lit(STRAW, 0.5), 2); p.rect(hx + 2, hy + 1, 1, 2 + d, hex('#9fdcff'))
      for (const i of [2, 1, 0]) before(p, q => claw(q, [hx + 7 + i * 4, hy - 7 + i * 2.6], [hx + 6 + i * 5, hy - 15 + i * 2.4 - d], [hx + 14 + i * 5, hy - 14 + i * 3 - d], [hx + 13 + i * 5, hy - 5 + i * 3.2]))
      return
    }
    const cx = 42
    for (const [u, a] of [[-1, s], [1, -s]]) leg(p, cx + u * 14, 34, a > 0 ? 3 : 0, a > 0 ? dim : HIDE, 11)
    if (back) {
      tuft(p, cx, 16 + d, 17, 11, 15, 3, s)
      before(p, q => { q.poly([[cx - 20, 38 + d], [cx - 17, 25 + d], [cx - 8, 18 + d], [cx + 8, 18 + d], [cx + 17, 25 + d], [cx + 20, 38 + d], [cx + 16, 48 + d], [cx, 46 + d], [cx - 16, 48 + d]], ball(HIDE, cx, 32 + d, 22, 17)); for (const u of [-1, 1]) { wrinkle(q, [[cx + u * 4, 40 + d], [cx + u * 10, 44 + d], [cx + u * 17, 42 + d]]); wrinkle(q, [[cx + u * 6, 24 + d], [cx + u * 11, 29 + d], [cx + u * 15, 36 + d]]); wrinkle(q, [[cx + u * 4, 28 + d], [cx + u * 8, 33 + d], [cx + u * 11, 39 + d]]) } q.rect(cx, 34 + d, 1, 12, dim) })
      before(p, q => { const tail = curve([cx, 27 + d], [cx + 2, 34 + d], [cx - 4 + s * 3, 40], [cx + s * 5, 46], 12); limb(q, tail, 2, dim); q.poly([[cx - 2 + s * 5, 45], [cx + 2 + s * 5, 45], [cx + 4 + s * 6, 54], [cx + s * 6, 56], [cx - 3 + s * 6, 53]], black) })
      before(p, q => arrow(q, cx + 10, 24 + d, 0.8, -0.6 + s * 0.05)); return
    }
    p.poly([[cx - 20, 38 + d], [cx - 16, 24 + d], [cx + 16, 24 + d], [cx + 20, 38 + d], [cx + 15, 47 + d], [cx - 15, 47 + d]], ball(HIDE, cx, 34 + d, 22, 15)); for (const u of [-1, 1]) wrinkle(p, [[cx + u * 18, 34 + d], [cx + u * 14, 40 + d], [cx + u * 9, 44 + d]])
    arrow(p, cx + 14, 20 + d, 0.8, -0.6 + s * 0.05)
    const hy = 24 + d
    before(p, q => { tuft(q, cx, hy, 18, 15, 17, 3.4, s); q.ellipse(cx, hy + 9, 11, 8, shag(cx, hy + 7, 12, 10)); for (let i = 0; i < 5; i++) q.poly([[cx - 9 + i * 4, hy + 14], [cx - 5 + i * 4, hy + 14], [cx - 7 + i * 4, hy + 20 - Math.abs(i - 2)]], i % 2 ? STRAW : lit(STRAW, 0.82)) })
    for (const u of [-3.5, 3.5]) p.ellipse(cx + u, hy + 8.5, 2.4, 2, black)
    for (const u of [-1, 1]) { const x = cx + u * 13 - 2; p.rect(x, hy - 4, 5, 4, black); p.rect(x + 1, hy - 4, 2, 2, WHITE); p.set(x + 3, hy - 1, hex('#7fc4ff')); p.line(cx + u * 17 - 1, hy - 4, cx + u * 10 - 1, hy - 8, lit(STRAW, 0.5), 2) } p.rect(cx - 15, hy + 1, 1, 2 + d, hex('#9fdcff'))
    p.line(cx - 7, hy + 13, cx + 7, hy + 13, lit(STRAW, 0.45)); p.set(cx - 8, hy + 14, lit(STRAW, 0.45)); p.set(cx + 7, hy + 14, lit(STRAW, 0.45))
    for (const i of [-1.5, 1.5, -0.5, 0.5]) before(p, q => claw(q, [cx + i * 4, hy - 8 + Math.abs(i)], [cx + i * 6.4, hy - 13 + Math.abs(i) * 2 - d], [cx + i * 6.4, hy - 2], [cx + i * 5, hy + 3 - Math.abs(i) * 1.4]))
  } },
} satisfies Record<string, Beast>
