import { type Fill, hex, lit, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, INK, legs, sink, slab, WHITE } from './tools.ts'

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
/** Points given from a middle line, which the back view turns over. */
const turned = (x: number, y: number, e: number) => (pts: Pt[]): Pt[] => pts.map(([u, v]) => [x + e * u, y + v])

/** Teenage Mutant Ninja Turtles. */
export const TURTLES = {
  /** A red three-horned dinosaur as broad as a door, in a navy uniform with a gold collar and belt: ribbed gold-edged blocks on the shoulders, silver boxes for cuffs and boots, a blaster with a blue muzzle in each fist, and a finned jet pack that holds it up. */
  triceratonCommander: { w: 66, h: 66, body: 36, flies: true, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = side ? 30 : 33, foot = 64, s = legs(step), d = sink(step), T = turned(cx, d, e), X = (u: number) => cx + e * u
    const red = hex('#d9574a'), rose = hex('#f39a80'), deep = hex('#96303a'), navy = hex('#343a5e'), night = hex('#1f2340'), gold = hex('#e2a93c'), steel = hex('#b9bdd6'), dim = hex('#777c9f'), horn = hex('#e9e6f2'), rust = hex('#9a4038'), blue = hex('#5ad4ff')
    const leg = (q: Pixels, x: number, x1: number, lift: number, t: number) => {
      const f = foot - lift, k = 52 - lift * 0.6 + d * 0.5
      limb(q, [[x, 43 + d], [(x + x1) / 2 + (side ? 2 : 0), k]], 11, lit(navy, t), 9); q.line(x - 3, 44 + d, x - 3, k - 1, lit(navy, t * 1.2))
      bar(q, [(x + x1) / 2 + (side ? 1 : 0), k - 1], [x1, f - 4], 9, slab(lit(rust, t), x1 - 5, 10), 10); q.rect(x1 - 5, k, 10, 1, lit(gold, t))
      const l = x1 - 6, w = side ? 16 : 13; q.poly([[l, f - 7], [l + 3, f - 5], [l + 9, f - 5], [l + 12, f - 7], [l + w, f], [l, f]], slab(lit(steel, t), l, w)); q.rect(l, f - 1, w, 1, lit(dim, t)); q.rect(l + 4, f - 3, 5, 1, lit(dim, t))
    }
    const gun = (q: Pixels, [x, y]: Pt, [u, v]: Pt) => { bar(q, [x - u * 0.25, y - v * 0.25], [x + u * 0.75, y + v * 0.75], 4.5, night, 3.5); q.line(x, y - 1, x + u * 0.6, y + v * 0.6 - 1, dim); bar(q, [x + u * 0.7, y + v * 0.7], [x + u, y + v], 3, blue, 2) }
    const arm = (q: Pixels, a: Pt, b: Pt, c: Pt, t: number) => {
      limb(q, [a, b], 9, lit(navy, t), 8); const m: Pt = [(b[0] + c[0]) / 2, (b[1] + c[1]) / 2]
      q.ellipse(c[0], c[1] + 2, 4, 3.4, lit(red, t)); for (const k of [-2, 0, 2]) q.rect(c[0] + k, c[1] + 3, 1, 2, lit(deep, t))
      bar(q, [b[0], b[1]], [c[0], c[1] - 1], 11, slab(lit(steel, t), m[0] - 6, 12), 12); q.line(b[0] - 3, b[1] + 1, c[0] - 3, c[1] - 2, lit(WHITE, t)); q.rect(c[0] - 4, c[1] - 1, 8, 1, lit(rust, t))
    }
    const pad = (q: Pixels, u: number, dir: number, t: number) => { const P = turned(X(u), 20 + d, dir); q.poly(P([[-6, 0], [2, -3], [8, 2], [9, 13], [-5, 13]]), lit(gold, t)); q.poly(P([[-4, 1.5], [2, -1], [6, 3], [7, 11], [-3, 11]]), night); for (const k of [4, 7, 10]) q.line(X(u) - dir * 2, 20 + d + k - 1, X(u) + dir * 6, 20 + d + k, lit(gold, t * 0.8)) }
    const pack = (q: Pixels) => { q.rect(cx - 8, 21 + d, 16, 19, slab(dim, cx - 8, 16)); q.rect(cx - 7, 22 + d, 14, 2, steel); for (const u of [-9, 3]) { q.rect(cx + u, 25 + d, 6, 18, slab(steel, cx + u, 6)); q.rect(cx + u, 31 + d, 6, 1, gold); q.rect(cx + u, 42 + d, 6, 3, night) } q.rect(cx - 2, 27 + d, 4, 4, gold); q.rect(cx - 1, 28 + d, 2, 2, blue) }
    const fins = (q: Pixels) => { for (const k of [-1, 1]) { q.poly([[cx + k * 8, 30 + d], [cx + k * 19, 38 + d], [cx + k * 8, 37 + d]], steel); q.poly([[cx + k * 8, 37 + d], [cx + k * 16, 46 + d], [cx + k * 7, 43 + d]], rose) } }
    if (side) {
      before(p, q => { const g: Pt = [cx + 15 + s * 2, 42 + d]; gun(q, g, [10, 9]); arm(q, [cx + 2, 27 + d], [cx + 9 + s, 34 + d], g, 0.7) })
      before(p, q => leg(q, cx - 1, cx - 2 - s * 6, s < 0 ? 4 : 1, 0.7)); before(p, q => leg(q, cx, cx + s * 6, s > 0 ? 4 : 0, 1))
      before(p, q => { q.poly([[cx - 11, 24 + d], [cx - 21, 19 + d], [cx - 12, 31 + d]], steel); q.poly([[cx - 11, 32 + d], [cx - 23, 34 + d], [cx - 11, 39 + d]], rose); q.rect(cx - 15, 22 + d, 8, 19, slab(steel, cx - 15, 8)); q.rect(cx - 15, 28 + d, 8, 1, gold); q.rect(cx - 14, 41 + d, 6, 3, night) })
      before(p, q => { q.poly(T([[-9, 21], [4, 20], [11, 26], [9, 36], [7, 45], [-7, 45], [-9, 34]]), slab(navy, cx - 9, 20)); q.rect(cx - 8, 39 + d, 16, 3, gold); q.rect(cx + 5, 38 + d, 4, 5, lit(gold, 1.3)); q.poly(T([[0, 20], [10, 20], [11, 25], [5, 24]]), gold) })
      before(p, q => { // the frill, and the beak before it
        for (const [u, v] of [[-7, 20], [-10, 16], [-11, 11], [-9, 6.5], [-5, 4]]) q.ellipse(X(u), v + d, 2.3, 2.3, rose); q.poly(T([[-4, 23], [-10, 15], [-10, 8], [-4, 3.5], [1, 5], [9, 9], [8, 20]]), rose); q.poly(T([[-2, 21], [-7, 14], [-7, 9], [-3, 6], [9, 9], [8, 20]]), red); for (const [u, v] of [[-6, 10], [-6, 14], [-3, 18]]) q.line(X(u), v + d, X(2), 13 + d, deep)
      })
      before(p, q => { q.poly(T([[2, 8], [9, 6], [16, 10], [22, 14], [23, 19], [20, 21], [19, 18], [12, 19], [16, 23], [9, 24], [3, 20]]), ball(red, cx + 11, 14 + d, 12, 9)); q.poly(T([[18, 13], [22, 14], [23, 19], [20, 21], [19, 17]]), rose); q.poly(T([[11, 19], [18, 18], [15, 22]]), hex('#4a1626')); q.rect(X(12), 11 + d, 4, 2, hex('#fff0a8')); q.line(X(10), 9 + d, X(15), 10 + d, deep); q.rect(X(18), 15 + d, 1, 1, deep) })
      before(p, q => limb(q, T([[8, 9], [11, 5.5], [17, 3.5]]), 4, horn, 1.2)); before(p, q => limb(q, T([[18, 12], [19, 9], [22, 7]]), 3, horn, 1))
      before(p, q => { const g: Pt = [cx + 8 - s * 3, 44 + d]; gun(q, [g[0], g[1] + 2], [13, 9]); arm(q, [cx - 2, 28 + d], [cx + 1 - s * 2, 36 + d], g, 1) }); before(p, q => pad(q, -3, 1, 1)); return
    }
    const lf = s > 0 ? 5 : 0, rf = s < 0 ? 5 : 0
    if (!back) { before(p, fins) }
    before(p, q => leg(q, X(-8), X(-10), lf, back ? 0.85 : 1)); before(p, q => leg(q, X(8), X(10), rf, back ? 1 : 0.85))
    const guns = () => { for (const k of [-1, 1]) before(p, q => { const c: Pt = [X(k * 22), 43 + d + s * k * 2]; gun(q, [c[0], c[1] + 2], [e * k * 5, 14]); arm(q, [X(k * 17), 28 + d], [X(k * 20), 35 + d + s * k], c, k * e < 0 ? 1 : 0.86) }) }
    if (back) guns()
    before(p, q => {
      q.poly(T([[-18, 24], [-9, 19], [9, 19], [18, 24], [13, 36], [10, 46], [-10, 46], [-13, 36]]), slab(navy, cx - 17, 34)); q.rect(cx - 11, 39 + d, 22, 3, gold); if (back) return
      q.line(cx, 28 + d, cx, 38 + d, night); q.line(cx - 10, 33 + d, cx - 1, 35 + d, night); q.line(cx + 1, 35 + d, cx + 10, 33 + d, night); q.ellipse(cx, 41 + d, 3.6, 3.4, lit(gold, 1.25)); q.ellipse(cx, 41 + d, 1.8, 1.8, rust)
    })
    if (!back) { before(p, q => { q.poly(T([[-13, 20], [13, 20], [9, 27], [3, 31], [-3, 31], [-9, 27]]), gold); q.poly(T([[-9, 20], [9, 20], [4, 27], [-4, 27]]), night) }); guns(); }
    before(p, q => pad(q, -17, -e, 1)); before(p, q => pad(q, 17, e, 0.9))
    if (back) { before(p, fins); before(p, pack) }
    const hy = 12 + d
    before(p, q => { // the frill, scalloped
      for (let i = 0; i < 9; i++) { const a = Math.PI * (1 + (i - 0.5) / 8 * 1.12 - 0.02); q.ellipse(cx + Math.cos(a) * 12.5, hy + 1 + Math.sin(a) * 9.5, 2, 2, rose) }
      q.ellipse(cx, hy + 1, 13, 10, (x, y) => { const a = Math.atan2(y - hy - 6, x - cx), r = Math.hypot((x - cx) / 13, (y - hy - 1) / 10); return r > 0.86 ? rose : Math.abs(((a * 3.2 + 20) % 1) - 0.5) < 0.13 && r > 0.45 ? deep : x > cx + 7 ? lit(red, 0.8) : red })
    })
    if (back) { for (const k of [-1, 1]) before(p, q => limb(q, [[cx + k * 6, hy - 7], [cx + k * 9, hy - 10]], 3, horn, 1.4)); before(p, q => { q.poly(T([[-10, 20], [10, 20], [8, 24], [-8, 24]]), gold) }); return }
    before(p, q => {
      q.poly(T([[-7, 9], [7, 9], [8, 16], [5, 22], [2, 27], [-2, 27], [-5, 22], [-8, 16]]), ball(red, cx, 16 + d, 9, 9)); q.poly(T([[-4, 20], [4, 20], [2, 25], [-2, 25]]), hex('#4a1626')); q.poly(T([[-3.5, 16], [3.5, 16], [3, 20], [0, 23.5], [-3, 20]]), rose); q.poly(T([[-2, 25], [2, 25], [1, 28], [-1, 28]]), rose)
      for (const k of [-1, 1]) { q.rect(cx + (k < 0 ? -6 : 3), 14 + d, 3, 2, hex('#fff0a8')); q.line(cx + k * 7 - (k > 0 ? 1 : 0), 12 + d, cx + k * 2 - (k > 0 ? 1 : 0), 14 + d, deep) }
    })
    for (const k of [-1, 1]) before(p, q => { limb(q, [[cx + k * 5, 10 + d], [cx + k * 8, 6 + d], [cx + k * 8.5, 1.8 + d]], 4, horn, 1.4); q.line(cx + k * 5, 10 + d, cx + k * 7, 8 + d, dim) })
    before(p, q => q.poly(T([[-2, 18], [2, 18], [0.6, 11.5], [-0.6, 11.5]]), horn))
  }, spark(p, view, step) {
    const cx = view === 'side' ? 30 : 33, d = sink(step), blue = hex('#5ad4ff'), foam = hex('#dcf8ff')
    const jet = (x: number, y: number, long: number) => { p.poly([[x - 2.6, y], [x + 2.6, y], [x + 0.5, y + long], [x - 0.5, y + long]], blue); p.poly([[x - 1.5, y], [x + 1.5, y], [x, y + long * 0.6]], foam) }
    if (view === 'side') jet(cx - 11, 44 + d, 11 + (step % 2) * 4); else if (view === 'back') { jet(cx - 6, 45 + d, 11 + (step % 2) * 4); jet(cx + 6, 45 + d, 15 - (step % 2) * 4) }
  } },

  /** The head of a cow and no more of it, big as a barn door, adrift on a collar of steel with blue lamps: a mop of black curls, dark horns, brown patches round eyes shut in bliss, and a pink muzzle over a mouth that is always open. */
  transdimensionalBovine: { w: 66, h: 58, body: 36, flies: true, glow: 0.04, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', cx = 33, s = legs(step), d = sink(step), g = [9, 5, 10, 3][step & 3], T = turned(cx, d, 1)
    const coat = hex('#efe6dc'), grey = hex('#b9aba4'), patch = hex('#6e4636'), pink = hex('#dd9484'), rosy = hex('#f3bcab'), flesh = hex('#a85d54'), maw = hex('#42121f'), tongue = hex('#d14a55'), hairy = hex('#29222f'), curl = hex('#5a4d66'), horn = hex('#4a3a3c'), steel = hex('#a9b0ba'), iron = hex('#656c7a')
    const ear = (q: Pixels, x: number, y: number, dir: number, drop: number) => { q.poly([[x, y - 3], [x + dir * 8, y - 4 + drop * 0.5], [x + dir * 16, y + 1 + drop], [x + dir * 9, y + 5 + drop * 0.6], [x, y + 4]], dir < 0 ? coat : grey); q.poly([[x + dir * 3, y], [x + dir * 8, y - 1 + drop * 0.5], [x + dir * 13, y + 1 + drop], [x + dir * 8, y + 3 + drop * 0.5]], patch) }
    const horns = (q: Pixels, x: number, y: number, dir: number, t = 1) => { limb(q, [[x, y], [x + dir * 5, y - 3], [x + dir * 6, y - 10]], 6, lit(horn, t), 2); q.line(x + dir * 4, y - 4, x + dir * 5, y - 9, lit(horn, t * 1.35)) }
    const mop = (q: Pixels, at: [number, number, number][]) => { for (const [x, y, r] of at) q.ellipse(x, y, r, r, hairy); for (const [x, y, r] of at) { q.line(x - r * 0.6, y, x - r * 0.1, y - r * 0.6, curl); q.line(x - r * 0.1, y - r * 0.6, x + r * 0.5, y - r * 0.3, curl) } }
    if (side) {
      before(p, q => horns(q, cx + 6, 13 + d, 1, 0.8))
      before(p, q => { // the collar, on the slant as it hangs
        q.poly(T([[-23, 25], [-16, 23], [-6, 45], [4, 48], [3, 55], [-10, 53], [-19, 42]]), steel); q.poly(T([[-23, 25], [-21, 24.5], [-17, 41], [-9, 50], [3, 53], [3, 55], [-10, 53], [-19, 42]]), iron)
        for (const [a, b] of [[[-21, 33], [-13, 30]], [[-17, 43], [-9, 39]], [[-8, 52], [-5, 45]]] as [Pt, Pt][]) q.line(cx + a[0], a[1] + d, cx + b[0], b[1] + d, iron)
      })
      before(p, q => { // the jaw, let down
        q.poly(T([[-10, 32], [6, 30], [12, 36 + g * 0.6], [22, 37 + g], [23, 41 + g], [18, 44 + g], [2, 47], [-7, 43]]), ball(grey, cx + 4, 38 + d, 20, 11)); q.poly(T([[10, 38 + g * 0.6], [22, 37 + g], [23, 41 + g], [18, 44 + g], [8, 44 + g * 0.5]]), pink); q.poly(T([[0, 30], [24, 30], [21, 38 + g], [10, 40 + g * 0.6], [1, 37]]), maw)
        limb(q, T([[6, 36 + g * 0.2], [13, 36 + g * 0.7], [18, 35 + g * 0.8]]), 4, tongue); for (const [u, v] of [[14, 36.5], [17, 36.5], [20, 36]]) q.rect(cx + u, v + g * 0.85 + d, 2, 3, WHITE)
      })
      before(p, q => {
        q.poly(T([[-17, 26], [-16, 15], [-8, 9], [3, 8], [12, 13], [22, 17], [28, 22], [28, 29], [24, 32], [10, 32], [3, 35], [-6, 41], [-14, 36]]), ball(coat, cx + 3, 22 + d, 24, 15)); q.poly(T([[-16, 27], [-9, 28], [-6, 34], [-8, 39], [-14, 35]]), patch)
        q.poly(T([[0, 11], [9, 12], [12, 18], [7, 22], [0, 20]]), patch); q.line(cx + 3, 17 + d, cx + 6, 15 + d, INK); q.line(cx + 6, 15 + d, cx + 10, 17 + d, INK); q.line(cx + 4, 12 + d, cx + 10, 13 + d, lit(patch, 0.6))
        q.poly(T([[14, 17], [22, 16], [28, 21], [29, 28], [25, 33], [12, 33], [10, 26]]), ball(pink, cx + 20, 24 + d, 10, 9)); q.ellipse(cx + 24, 22 + d, 2.4, 1.8, maw); q.line(cx + 15, 19 + d, cx + 20, 18 + d, rosy); q.line(cx + 12, 32 + d, cx + 25, 32 + d, flesh)
      })
      for (const u of [14, 17, 20, 23]) p.rect(cx + u, 33 + d, 2, 3, WHITE)
      before(p, q => horns(q, cx - 9, 14 + d, -1)); before(p, q => mop(q, [[cx - 10, 11 + d, 4], [cx - 5, 8 + d, 5], [cx + 2, 7 + d, 5], [cx + 8, 9 + d - s * 0.5, 4], [cx - 1, 12 + d, 4], [cx + 11, 12 + d, 2.6]])); before(p, q => ear(q, cx - 9, 20 + d, -1, 3 + s * 3)); return
    }
    for (const k of [-1, 1]) { before(p, q => ear(q, cx + k * 13, 19 + d, k, 2 + s * 2 * k)); before(p, q => horns(q, cx + k * 10, 13 + d, k, k < 0 ? 1 : 0.8)) }
    const collar = (q: Pixels) => { q.poly(T([[-20, 33], [20, 33], [18, 47], [11, 54], [-11, 54], [-18, 47]]), slab(steel, cx - 20, 40)); q.poly(T([[-18, 46], [-11, 52], [11, 52], [18, 46], [18, 48], [11, 55], [-11, 55], [-18, 48]]), iron); for (const u of [-14, -5, 5, 14]) q.line(cx + u, 40 + d, cx + u * 0.9, 53 + d, iron) }
    if (back) {
      before(p, q => { q.ellipse(cx, 25 + d, 17, 17, ball(coat, cx, 25 + d, 17, 17)); q.poly(T([[-16, 22], [-8, 20], [-5, 28], [-9, 36], [-15, 33]]), patch); q.poly(T([[6, 26], [14, 24], [16, 31], [9, 37]]), patch) })
      before(p, q => { q.poly(T([[-19, 35], [-10, 39], [10, 39], [19, 35], [18, 47], [11, 54], [-11, 54], [-18, 47]]), slab(steel, cx - 20, 40)); q.poly(T([[-18, 47], [-11, 52], [11, 52], [18, 47], [11, 55], [-11, 55]]), iron); for (const u of [-13, -5, 5, 13]) q.line(cx + u, 39 + d, cx + u * 0.9, 53 + d, iron) })
      before(p, q => mop(q, [[cx - 9, 11 + d, 4], [cx - 4, 7 + d, 5], [cx + 4, 7 + d, 5], [cx + 9, 11 + d, 4], [cx - 6, 16 + d, 4.5], [cx + 5, 16 + d, 4.5], [cx, 21 + d, 4], [cx, 13 + d, 5]])); return
    }
    before(p, collar)
    before(p, q => { q.poly(T([[-12, 30], [12, 30], [13, 38 + g * 0.5], [9, 43 + g], [-9, 43 + g], [-13, 38 + g * 0.5]]), pink); q.line(cx - 7, 42 + g + d, cx + 7, 42 + g + d, flesh); q.poly(T([[-10, 30], [10, 30], [10, 37 + g * 0.6], [7, 40 + g], [-7, 40 + g], [-10, 37 + g * 0.6]]), maw); q.ellipse(cx, 38 + g + d, 5.5, 3.6, tongue); q.rect(cx, 36 + g + d, 1, 4, flesh); for (const u of [-7, -4, 2, 5]) q.rect(cx + u, 38.5 + g + d, 2, 2, WHITE) })
    before(p, q => {
      q.poly(T([[-14, 14], [-8, 8], [8, 8], [14, 14], [14, 22], [10, 31], [-10, 31], [-14, 22]]), ball(coat, cx, 20 + d, 15, 14))
      for (const k of [-1, 1]) { q.poly(T([[k * 4, 15], [k * 12, 14], [k * 14, 20], [k * 10, 25], [k * 5, 22]]), k < 0 ? patch : lit(patch, 0.85)); const x = cx + k * 8.5 - 0.5; q.line(x - 3, 20 + d, x, 18 + d, INK); q.line(x, 18 + d, x + 3, 20 + d, INK); q.line(x - 3, 15 + d, x + 3, 15 + d, lit(patch, 0.6)) }
      q.poly(T([[-9, 24], [9, 24], [14, 29], [13, 35], [8, 37], [-8, 37], [-13, 35], [-14, 29]]), ball(pink, cx, 30 + d, 14, 8)); for (const k of [-1, 1]) { q.ellipse(cx + k * 6, 29 + d, 2.6, 2, maw); q.rect(cx + k * 6 - 2, 26 + d, 4, 1, rosy) } q.line(cx - 9, 36 + d, cx + 8, 36 + d, flesh)
    })
    for (const u of [-8, -5, -2, 1, 4, 7]) p.rect(cx + u - 0.5, 37 + d, 2, 3, WHITE)
    before(p, q => mop(q, [[cx - 9, 11 + d, 4], [cx - 4, 7 + d, 5], [cx + 4, 7 + d, 5], [cx + 9, 11 + d, 4], [cx - 4, 13 + d, 3.6], [cx + 2 + s * 0.5, 14 + d, 3.4]]))
  }, spark(p, view, step) {
    const cx = 33, d = sink(step), lamp = hex('#8eeaff')
    const at: Pt[] = view === 'side' ? [[-18, 29], [-14.5, 37], [-9, 45], [-1, 50]] : view === 'back' ? [[-15, 42], [-8, 46], [0, 47], [8, 46], [15, 42]] : [[-16, 41], [-13, 48], [13, 48], [16, 41]]
    at.forEach(([u, v], i) => { p.ellipse(cx + u + 0.5, v + d, 2.5, 2.9, lamp); p.ellipse(cx + u + 0.5, v + d, 1.4, 1.8, (i + step) % 4 ? WHITE : lamp) })
  } },

  /** A nightmare that is a beaver: shaggy, purple and black, with coals for eyes, two curled feelers, orange teeth, a pale spiral on its breast and claws as long as its arms, in a swirl of blue mist; two small ones drift beside it. */
  dreamBeavers: { w: 104, h: 66, body: 38, flies: true, glow: 0.05, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = side ? 48 : 52, foot = 63, s = legs(step), d = sink(step) + 2, T = turned(cx, d, e), X = (u: number) => cx + e * u
    const fur = hex('#4b2b5e'), plum = hex('#87406f'), night = hex('#2a2144'), sheen = hex('#6c62a8'), swirl = hex('#eba98f'), claw = hex('#e3bd7c'), grey = hex('#a9a2b8'), eye = hex('#ff4326'), tooth = hex('#ffb13c'), tail = hex('#5f4c93')
    const shag: Fill = (x, y) => { const k = (x * 7 + Math.floor((y + x % 3) / 4) * 11 + 600) % 17; return k < 1 ? sheen : k < 4 ? lit(fur, 0.72) : k < 6 ? lit(plum, 0.8) : fur }
    const tuft = (q: Pixels, pts: Pt[], f: RGB = night) => { for (let i = 0; i + 2 < pts.length; i += 3) q.poly([pts[i], pts[i + 1], pts[i + 2]], f) }
    const spiral = (q: Pixels, x: number, y: number, r: number, dir: number) => { for (let i = 0; i <= 70; i++) { const k = i / 70, a = k * 12.2 + 0.6; q.rect(x + Math.cos(a) * r * k * dir, y + Math.sin(a) * r * k * 1.05, r > 5 ? 2 : 1, r > 5 ? 2 : 1, swirl) } }
    // A black paw and four hooked claws as long as the fingers they end.
    const hand = (q: Pixels, [x, y]: Pt, dir: number, flat: number) => { for (const [a, r] of [[-2.35, 9], [-1.75, 11], [-1.15, 11], [-0.45, 9]]) { const A = a + flat, K: Pt = [x + dir * Math.cos(A) * 5.5, y + Math.sin(A) * 5.5], M: Pt = [x + dir * Math.cos(A - 0.05) * r * 0.9, y + Math.sin(A - 0.05) * r * 0.9], E: Pt = [x + dir * Math.cos(A + 0.38) * r * 1.3, y + Math.sin(A + 0.38) * r * 1.3]; limb(q, [K, M, E], 3.2, claw, 1); q.line(K[0], K[1], M[0], M[1], lit(claw, 1.4)); limb(q, [[x, y], K], 3.6, night) } q.ellipse(x, y, 4.6, 4.2, night); q.rect(x - 2, y - 2, 3, 1, sheen) }
    const foot1 = (q: Pixels, x: number, x1: number, lift: number, t: number) => { const f = foot - lift; limb(q, [[x, 47 + d], [x1, f - 5]], 11, lit(fur, t), 8); q.ellipse(x1 + (side ? 3 : 0), f - 2.4, side ? 7 : 6, 2.8, lit(night, t * 1.2)); for (const k of side ? [3, 6, 9] : [-5, -1, 3]) q.rect(x1 + k, f - 2, 2, 3, lit(claw, t)) }
    const paddle = (q: Pixels, pts: Pt[]) => { limb(q, pts, 7, (x, y) => ((x + y) % 4 === 0 || (x - y + 200) % 4 === 0 ? lit(tail, 0.72) : tail), 12) }
    const small = (q: Pixels, x: number, y: number, dir: number, w: number) => {
      const P = turned(x, y, dir); limb(q, P([[-3, 8], [-8, 9 + w]]), 3, tail, 6); q.ellipse(x - dir, y + 5, 5, 6.5, fur); q.ellipse(x, y - 2, 5, 4.6, lit(night, 1.3)); q.poly(P([[2, -5], [8, -2], [8, 1], [2, 2]]), lit(night, 1.3)); q.ellipse(x - dir * 3, y - 6, 1.6, 1.6, fur); q.rect(x + dir, y - 8, 1, 2, night); q.rect(x + dir * 2, y - 9, 1, 1, night); tuft(q, P([[-4, -5], [-8, -5], [-4, -1], [-4, -1], [-8, 1], [-4, 3]]))
      if (!back) { q.rect(x + dir * 2 - (dir < 0 ? 1 : 0), y - 4, 2, 2, eye); q.poly(P([[4, -2], [8, -1], [8, 1], [4, 1]]), grey); q.rect(x + dir * 7 - 0.5, y - 2, 1, 1, INK); q.rect(x + dir * 6 - 0.5, y + 1, 1, 2, tooth); q.ellipse(x + dir, y + 6, 3, 4, plum); for (const [u, v] of [[0, 4], [1, 4], [2, 5], [2, 6], [1, 7], [0, 7]]) q.set(x + dir * u, y + v, swirl) }
      limb(q, P([[2, 4], [6, 5 + w]]), 2.4, night); for (const k of [-1, 1]) q.line(x + dir * 7, y + 5 + w + k, x + dir * 9, y + 5 + w + k * 2, claw); q.rect(x - 4, y + 11, 3, 2, night); q.rect(x + 1, y + 11 - w * 0.5, 3, 2, night)
    }
    const bob = [0, 1, 2, 1][step & 3]
    if (side) {
      before(p, q => small(q, 14, 13 + bob, 1, s)); before(p, q => small(q, 89, 47 - bob, 1, -s))
      before(p, q => { limb(q, [[cx + 4, 29 + d], [cx + 15, 33 + d - s], [cx + 24, 28 + d - s * 2]], 7, lit(fur, 0.7)); hand(q, [cx + 26, 26 + d - s * 2], 1, 0.35) })
      before(p, q => paddle(q, [[cx - 9, 47 + d], [cx - 18, 51 + d + s], [cx - 29, 48 + d + s * 2]]))
      before(p, q => foot1(q, cx, cx - 1 - s * 5, s < 0 ? 4 : 1, 0.7)); before(p, q => foot1(q, cx - 1, cx - 1 + s * 5, s > 0 ? 4 : 0, 1))
      before(p, q => { q.poly(T([[-6, 20], [6, 20], [12, 30], [13, 42], [8, 52], [-8, 52], [-14, 44], [-13, 30]]), shag); q.poly(T([[5, 25], [11, 30], [12, 42], [7, 50], [4, 40]]), plum); tuft(q, T([[-10, 23], [-16, 22], [-12, 28], [-13, 31], [-18, 33], [-13, 37], [-13, 39], [-18, 42], [-12, 45]])); for (const [u, v] of [[8, 31], [10, 36], [8, 41], [6, 36]]) q.rect(X(u), v + d, 2, 2, swirl) })
      before(p, q => {
        tuft(q, T([[-5, 6], [-13, 5], [-7, 12], [-7, 11], [-15, 13], [-7, 18], [-6, 17], [-13, 21], [-3, 23]]))
        q.poly(T([[-7, 8], [0, 4], [9, 6], [14, 11], [20, 14], [20, 18], [14, 22], [4, 24], [-6, 22]]), ball(lit(night, 1.15), cx + 4, 14 + d, 13, 10)); q.poly(T([[11, 11], [17, 12], [21, 15], [20, 19], [13, 20], [10, 16]]), grey); q.rect(X(18), 13 + d, 3, 3, INK); q.rect(X(8), 10 + d, 4, 3, eye); q.rect(X(10), 11 + d, 1, 1, hex('#ffe07a')); q.line(X(6), 8 + d, X(12), 10 + d, INK)
        q.rect(X(15), 20 + d, 3, 4, tooth); q.line(X(9), 20 + d, X(17), 20 + d, INK); q.line(X(12), 17 + d, X(7), 18 + d, WHITE); q.ellipse(X(-2), 9 + d, 2.5, 2.5, fur)
      }); before(p, q => limb(q, T([[1, 5], [0, 1], [4, 0.5]]), 2, night, 1.4))
      before(p, q => { limb(q, [[cx - 4, 29 + d], [cx + 3, 38 + d + s], [cx + 15, 37 + d + s * 2]], 8, shag, 7); tuft(q, [[cx - 2, 36 + d], [cx, 43 + d], [cx + 4, 39 + d], [cx + 5, 40 + d + s], [cx + 8, 45 + d + s], [cx + 11, 40 + d + s]]); hand(q, [cx + 17, 38 + d + s * 2], 1, 0.7) }); return
    }
    before(p, q => small(q, X(-38), 11 + bob, e, s)); before(p, q => small(q, X(38), 45 - bob, -e, -s))
    const tails = () => before(p, q => paddle(q, [[X(back ? -2 : -8), 47 + d], [X(-17), 52 + d + s], [X(-28), 48 + d + s * 2]])); if (!back) tails()
    before(p, q => foot1(q, X(-7), X(-9), s > 0 ? 4 : 0, back ? 0.85 : 1)); before(p, q => foot1(q, X(7), X(9), s < 0 ? 4 : 0, back ? 1 : 0.85))
    for (const k of [-1, 1]) before(p, q => { const y = (k < 0 ? 31 : 21) + d + s * k * 1.5; limb(q, [[X(k * 9), 28 + d], [X(k * 17), (k < 0 ? 36 : 33) + d], [X(k * 24), y]], 9, shag, 6); tuft(q, T([[k * 11, 31], [k * 13, 40], [k * 16, 34], [k * 17, 34], [k * 20, 40], [k * 21, 31]])); hand(q, [X(k * 25), y - 1], e * k, k < 0 ? 0.25 : 0) })
    before(p, q => { q.poly(T([[-8, 20], [8, 20], [14, 29], [15, 42], [10, 53], [-10, 53], [-15, 42], [-14, 29]]), shag); tuft(q, T([[-13, 33], [-18, 40], [-13, 40], [-14, 42], [-18, 48], [-11, 48], [13, 33], [18, 40], [13, 40], [14, 42], [18, 48], [11, 48]])); if (!back) { q.ellipse(cx, 37 + d, 10.5, 13, (x, y) => ((x * 3 + y * 5) % 11 < 2 ? lit(plum, 0.82) : plum)); spiral(q, cx - 0.5, 36.5 + d, 8.6, 1) } else for (let v = 26; v < 50; v += 5) q.poly(T([[-3, v], [3, v], [0, v + 5]]), night) })
    if (back) tails()
    before(p, q => {
      tuft(q, T([[-7, 5], [-15, 5], [-10, 12], [-9, 11], [-18, 14], [-10, 18], [-8, 17], [-16, 23], [-5, 24], [7, 5], [15, 5], [10, 12], [9, 11], [18, 14], [10, 18], [8, 17], [16, 23], [5, 24]]))
      q.poly(T([[-7, 5], [0, 3], [7, 5], [11, 12], [9, 20], [4, 25], [-4, 25], [-9, 20], [-11, 12]]), ball(lit(night, 1.15), cx, 13 + d, 11, 11)); for (const k of [-1, 1]) q.ellipse(cx + k * 9, 8 + d, 2.4, 2.4, fur); if (back) { q.line(cx - 3, 8 + d, cx - 4, 18 + d, sheen); q.line(cx + 3, 8 + d, cx + 4, 18 + d, sheen); return }
      for (const k of [-1, 1]) { const x = cx + (k < 0 ? -7 : 3); q.rect(x, 10 + d, 4, 3, eye); q.rect(x + 1, 11 + d, 2, 1, hex('#ffe07a')); q.line(cx + k * 8 - (k > 0 ? 1 : 0), 8 + d, cx + k * 3 - (k > 0 ? 1 : 0), 10 + d, INK) }
      q.ellipse(cx, 18 + d, 6.5, 4.4, grey); q.rect(cx - 2, 14 + d, 4, 3, INK); q.rect(cx - 4, 20 + d, 8, 3, hex('#3a1020')); q.rect(cx - 2, 20 + d, 4, 4, tooth); q.rect(cx, 20 + d, 1, 4, lit(tooth, 0.7)); for (const k of [-1, 1]) q.line(cx + k * 5, 18 + d, cx + k * 10, 17 + d, WHITE)
    })
    for (const k of [-1, 1]) before(p, q => limb(q, [[cx + k * 5, 6 + d], [cx + k * 7, 2.5 + d], [cx + k * 4, 1.5 + d]], 2, night, 1.4))
  }, spark(p, view, step) {
    // A bowl of blue mist: streams that run out from its feet and curl up on both sides, behind everything.
    const cx = view === 'side' ? 48 : 52, pale = hex('#d4f8ff'), blue = hex('#63bfe0'), deep = hex('#3f86b8')
    for (const k of [-1, 1]) for (const [out, tall, y0, thick] of [[42, 32, 60, 4], [32, 19, 57, 3]]) for (let i = 0; i <= 90; i++) {
      const t = i / 90, curl = t > 0.7 ? (t - 0.7) / 0.3 : 0, x = cx + k * (3 + out * Math.sin(Math.min(1, t / 0.7) * 1.57) - curl * curl * 12), y = y0 - tall * t * t * 1.15 + Math.sin(t * 9 + step * 1.57) * 0.9, w = Math.max(1, Math.round(thick * (1 - t * 0.6)))
      for (let j = 0; j < w; j++) if (!p.solid(Math.floor(x), Math.floor(y + j))) p.set(x, y + j, (i - step * 6 + 96) % 24 < 9 ? pale : j ? deep : blue)
    }
    for (const [u, v] of [[-22, 6], [25, 7], [-39, 38], [38, 28], [20, 3]]) if ((u + v + step + 80) % 3) { p.set(cx + u, v, WHITE); if ((u + step + 80) % 2) for (const [a, b] of [[1, 0], [-1, 0], [0, 1], [0, -1]]) p.set(cx + u + a, v + b, blue) }
  } },

  /** Two colleagues who are not what they wear: a robot with a skull of blue steel and a grey man in a green cloak, each with a hatch in the belly where a pink, grinning, many-armed brain sits and drives. The robot has a humming canister, the man a flask. */
  utromScientists: { w: 72, h: 52, body: 34, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, foot = 50, s = legs(step), d = sink(step)
    const steel = hex('#6f86b4'), pale = hex('#b4cbe8'), dark = hex('#2c3350'), flesh = hex('#e0718c'), vein = hex('#a53c64'), blush = hex('#f6a8b4'), yolk = hex('#ffe04a'), skin = hex('#9c98a8'), hair = hex('#565a72'), cloak = hex('#3f8a72'), suit = hex('#56668c'), teal = hex('#74f0dc')
    const leg = (q: Pixels, x: number, x1: number, lift: number, f: RGB) => { const y = foot - lift; limb(q, [[x, 35 + d], [(x + x1) / 2 + (side ? 1 : 0), 41 + d * 0.5], [x1, y - 3]], 6, f, 5); q.rect(x1 - 3, 41 + d * 0.5, 5, 1, lit(f, 1.3)); q.rect(x1 - 3, y - 2, side ? 8 : 6, 3, dark); q.rect(x1 - 3, y - 2, side ? 8 : 6, 1, lit(f, 1.2)) }
    const utrom = (q: Pixels, x: number, y: number, w: number) => {
      const arms: [number, number, number][] = side ? [[0, 3, 1], [3, 4, 2], [6, 2, 4]] : [[-5, 2, -4], [-3, 4, -2], [0, 4, 0], [3, 4, 2], [5, 2, 4]]
      arms.forEach(([u, v, o], i) => limb(q, [[x + u * 0.8, y + 1], [x + u, y + v - 1], [x + u + o * 0.6 + ((i + step) % 2 ? w : -w) * 0.7, y + v + 1]], 2.6, i % 2 ? flesh : lit(flesh, 0.86), 1.8))
      q.ellipse(x + (side ? 1.5 : 0), y - 0.5, side ? 5 : 6.5, 4.8, ball(flesh, x, y, 6.5, 5)); q.line(x - 3, y - 4, x - 1, y - 3, blush); q.line(x + 1, y - 4, x + 3, y - 3, vein); q.set(x, y - 5, vein)
      if (side) { q.rect(x + 2, y - 3, 3, 3, yolk); q.rect(x + 4, y - 2, 1, 1, INK); q.rect(x + 1, y + 1, 6, 2, INK); for (const k of [2, 4, 6]) q.set(x + k, y + 1, WHITE); q.poly([[x - 4, y - 3], [x - 1, y - 7], [x + 5, y - 7], [x + 8, y - 4], [x + 4, y - 5], [x, y - 5], [x - 3, y + 1]], pale); q.poly([[x - 6, y + 6], [x - 1, y + 7], [x + 1, y + 9], [x - 6, y + 9]], pale) }
      else { for (const k of [-4, 1]) { q.rect(x + k, y - 3, 3, 3, yolk); q.set(x + k + 1, y - 2, INK) } q.rect(x - 4, y + 1, 8, 2, INK); for (const k of [-3, -1, 1, 3]) q.set(x + k, y + 1, WHITE) }
    }
    const canister = (q: Pixels, x: number, y: number) => { q.rect(x - 3, y - 8, 6, 12, teal); q.rect(x - 2, y - 8, 2, 12, WHITE); q.rect(x - 4, y - 12, 8, 4, slab(dark, x - 4, 8)); q.rect(x - 4, y - 11, 8, 1, steel); q.rect(x - 4, y + 4, 8, 4, dark); q.rect(x - 4, y + 5, 8, 1, steel); q.rect(x - 2, y - 13, 4, 1, steel) }
    const flask = (q: Pixels, x: number, y: number) => { q.rect(x - 1, y - 5, 3, 5, pale); q.rect(x - 2, y - 6, 5, 1, WHITE); q.poly([[x - 1, y - 1], [x + 2, y - 1], [x + 5, y + 5], [x - 4, y + 5]], pale); q.poly([[x - 2, y + 1], [x + 3, y + 1], [x + 5, y + 5], [x - 4, y + 5]], teal); q.rect(x, y + 2, 1, 1, WHITE) }
    const robotHead = (q: Pixels, x: number) => {
      const y = 3 + d; q.rect(x - 2, y + 11, 5, 4, dark); q.poly([[x - 5, y + 3], [x - 3, y], [x + 3, y], [x + 5, y + 3], [x + 5, y + 7], [x + 3, y + 12], [x - 3, y + 12], [x - 5, y + 7]], ball(steel, x, y + 5, 6, 7)); q.rect(x - 2, y + 1, 3, 1, WHITE); if (back) { q.rect(x - 1, y + 3, 2, 8, dark); q.rect(x - 6, y + 5, 2, 3, pale); q.rect(x + 4, y + 5, 2, 3, steel); return }
      if (side) { q.rect(x + 1, y + 4, 4, 3, dark); q.rect(x + 2, y + 5, 2, 2, yolk); q.rect(x - 3, y + 5, 3, 3, pale); q.rect(x - 2, y + 6, 1, 1, dark); q.rect(x + 1, y + 9, 4, 1, dark); q.rect(x + 2, y + 9, 1, 3, dark); return }
      for (const k of [-4, 1]) { q.rect(x + k, y + 4, 3, 3, dark); q.rect(x + k + 1, y + 5, 2, 2, yolk) } q.rect(x, y + 7, 1, 1, dark); q.rect(x - 3, y + 9, 6, 1, dark); for (const k of [-2, 0, 2]) q.rect(x + k, y + 9, 1, 3, dark); q.rect(x - 6, y + 5, 1, 3, pale); q.rect(x + 5, y + 5, 1, 3, steel)
    }
    const manHead = (q: Pixels, x: number) => {
      const y = 4 + d; q.rect(x - 2, y + 10, 4, 4, lit(skin, 0.7)); q.poly([[x - 4, y + 1], [x + 4, y + 1], [x + 4, y + 8], [x + 2, y + 12], [x - 2, y + 12], [x - 4, y + 8]], slab(skin, x - 4, 8)); q.poly([[x - 5, y + 5], [x - 5, y], [x - 2, y - 2], [x + 3, y - 2], [x + 5, y], [x + 5, y + 5], [x + 4, y + 2], [x - 3, y + 2]], hair); for (const k of [-3, 0, 3]) q.line(x + k - 1, y + 1, x + k + 1, y - 2, pale)
      if (back) { q.rect(x - 5, y, 10, 7, hair); q.rect(x - 4, y + 7, 8, 2, lit(hair, 0.8)); for (const k of [-4, -1, 2]) q.line(x + k, y + 5, x + k + 1, y - 1, lit(hair, 1.45)); q.rect(x - 6, y + 4, 1, 3, skin); q.rect(x + 5, y + 4, 1, 3, lit(skin, 0.8)); return }
      if (side) { q.rect(x - 5, y + 1, 4, 6, hair); q.line(x - 4, y + 5, x - 3, y, pale); q.rect(x - 1, y + 4, 2, 3, lit(skin, 1.2)); q.rect(x + 1, y + 4, 4, 1, dark); q.rect(x + 2, y + 5, 1, 1, INK); q.rect(x + 4, y + 5, 2, 3, skin); q.rect(x + 2, y + 9, 3, 1, dark); return }
      for (const k of [-3, 1]) { q.rect(x + k, y + 4, 3, 1, dark); q.rect(x + k + 1, y + 5, 1, 1, INK) } q.rect(x, y + 5, 1, 3, lit(skin, 0.7)); q.rect(x - 2, y + 9, 4, 1, dark)
    }
    const hatch = (q: Pixels, x: number, y: number) => { q.ellipse(x, y, 8, 5.6, lit(pale, 0.9)); q.ellipse(x, y + 0.5, 7, 4.8, INK) }
    const robot = (x: number) => {
      const X = (u: number) => x + e * u
      if (side) {
        before(p, q => leg(q, x, x - 1 - s * 4, s < 0 ? 2 : 0, lit(steel, 0.65))); before(p, q => leg(q, x, x + s * 4, s > 0 ? 2 : 0, steel))
        before(p, q => { q.poly([[x - 6, 18 + d], [x + 3, 17 + d], [x + 7, 21 + d], [x + 5, 27 + d], [x + 5, 37 + d], [x - 5, 37 + d]], ball(steel, x, 25 + d, 7, 11)); q.ellipse(x + 4, 31 + d, 4, 5.5, pale); q.ellipse(x + 5, 31.5 + d, 3.6, 4.8, INK); q.line(x - 4, 27 + d, x + 4, 27 + d, dark) }); before(p, q => utrom(q, x + 6, 31 + d, 1)); before(p, q => robotHead(q, x + 1))
        before(p, q => canister(q, x + 17, 18 + d)); before(p, q => { limb(q, [[x, 21 + d], [x + 6, 23 + d], [x + 14, 19 + d]], 5, steel, 4); q.rect(x - 4, 18 + d, 7, 7, slab(pale, x - 5, 9)); q.rect(x - 4, 22 + d, 7, 1, dark); q.rect(x + 13, 17 + d, 5, 4, dark); for (const k of [0, 2]) q.rect(x + 15, 17 + k + d, 4, 1, pale) }); return
      }
      before(p, q => leg(q, X(-4), X(-5), s > 0 ? 3 : 0, steel)); before(p, q => leg(q, X(4), X(5), s < 0 ? 3 : 0, lit(steel, 0.8)))
      const reach = () => { before(p, q => canister(q, X(15), 22 + d)); before(p, q => { limb(q, [[X(8), 21 + d], [X(10), 29 + d], [X(13), 25 + d]], 5, lit(steel, 0.85), 4); q.rect(X(14) - 3, 22 + d, 6, 4, dark); q.rect(X(14) - 2, 22 + d, 5, 1, pale); q.rect(X(14) - 2, 24 + d, 5, 1, pale) }) }
      if (back) reach()
      before(p, q => { limb(q, [[X(-9), 21 + d], [X(-11), 28 + d + s], [X(-10), 34 + d + s]], 5, steel, 4); q.rect(X(-10) - 3, 33 + d + s, 5, 4, dark) })
      before(p, q => { q.poly([[x - 9, 18 + d], [x - 4, 16 + d], [x + 4, 16 + d], [x + 9, 18 + d], [x + 7, 27 + d], [x + 6, 38 + d], [x - 6, 38 + d], [x - 7, 27 + d]], slab(steel, x - 9, 18)); if (back) { q.rect(x - 1, 17 + d, 2, 20, dark); for (const v of [20, 25, 30]) q.line(x - 6, v + d, x + 5, v + d, dark) } else { q.poly([[x - 7, 18 + d], [x - 1, 18 + d], [x - 1, 24 + d], [x - 6, 25 + d]], pale); q.poly([[x + 1, 18 + d], [x + 7, 18 + d], [x + 6, 25 + d], [x + 1, 24 + d]], lit(steel, 1.25)) } })
      for (const k of [-1, 1]) before(p, q => q.rect(X(k * 10) - 3.5, 17 + d, 7, 6, slab(k * e < 0 ? pale : steel, X(k * 10) - 4, 8)))
      if (!back) { before(p, q => hatch(q, x, 28 + d)); before(p, q => utrom(q, x, 29 + d, 1)) } before(p, q => robotHead(q, x)); if (!back) reach()
    }
    const fellow = (x: number) => {
      const X = (u: number) => x + e * u, low = 44 - d
      if (side) {
        before(p, q => leg(q, x, x - 1 + s * 4, s > 0 ? 2 : 0, lit(suit, 0.65))); before(p, q => leg(q, x, x - s * 4, s < 0 ? 2 : 0, suit))
        before(p, q => { q.poly([[x - 4, 18 + d], [x + 4, 17 + d], [x + 6, 22 + d], [x + 5, 37 + d], [x - 4, 37 + d]], suit); q.ellipse(x + 4, 31 + d, 4, 5.5, dark) }); before(p, q => utrom(q, x + 6, 31 + d, -1)); before(p, q => flask(q, x + 14, 18 + d)); before(p, q => { limb(q, [[x, 21 + d], [x + 5, 24 + d], [x + 11, 21 + d]], 5, cloak, 4); q.ellipse(x + 13, 20 + d, 2.4, 2, skin) })
        before(p, q => { q.poly([[x - 3, 16 + d], [x + 4, 17 + d], [x + 2, 23 + d], [x + 1, 32 + d], [x + 1 - s, low], [x - 9 - s * 2, low], [x - 7, 26 + d]], slab(cloak, x - 9, 12)); q.line(x - 4, 22 + d, x - 6 - s, low - 1, lit(cloak, 0.65)) }); before(p, q => manHead(q, x + 1)); return
      }
      const cape = (q: Pixels, a: number, b: number) => q.poly([[X(a * 4), 16 + d], [X(a * 10), 20 + d], [X(a * 12), 32 + d], [X(a * 12) + s, low], [X(a * b), low], [X(a * (b - 1)), 30 + d], [X(a * 3), 20 + d]], slab(cloak, x - 12, 24))
      before(p, q => leg(q, X(-4), X(-4), s < 0 ? 3 : 0, suit)); before(p, q => leg(q, X(4), X(4), s > 0 ? 3 : 0, lit(suit, 0.8)))
      if (back) { before(p, q => { q.ellipse(X(-13), 27 + d, 2.4, 2, skin); flask(q, X(13), 27 + d) }); before(p, q => { q.poly([[x - 5, 16 + d], [x + 5, 16 + d], [x + 10, 20 + d], [x + 12 + s, low], [x - 12 + s, low], [x - 10, 20 + d]], slab(cloak, x - 12, 24)); for (const k of [-6, 0, 6]) q.line(x + k * 0.6, 22 + d, x + k + s, low - 1, lit(cloak, 0.65)) }); before(p, q => manHead(q, x)); return }
      before(p, q => { q.poly([[x - 8, 18 + d], [x + 8, 18 + d], [x + 6, 38 + d], [x - 6, 38 + d]], slab(suit, x - 8, 16)); q.line(x, 18 + d, x, 26 + d, dark); q.line(x - 5, 23 + d, x - 1, 24 + d, dark); q.line(x + 1, 24 + d, x + 5, 23 + d, dark) })
      before(p, q => { cape(q, -1, 7); cape(q, 1, 7); q.line(X(-9), 23 + d, X(-10), low - 1, lit(cloak, 0.65)); q.line(X(10), 23 + d, X(10), low - 1, lit(cloak, 0.55)); q.poly([[x - 7, 16 + d], [x + 7, 16 + d], [x + 2, 20 + d], [x - 2, 20 + d]], lit(cloak, 1.2)) }); before(p, q => hatch(q, x, 28 + d)); before(p, q => utrom(q, x, 29 + d, -1))
      before(p, q => { flask(q, X(13), 27 + d); q.ellipse(X(12), 30 + d, 2.4, 2, skin) }); before(p, q => manHead(q, x))
    }
    if (side) { fellow(17); robot(43) } else if (back) { fellow(22); robot(54) } else { fellow(50); robot(18) }
  }, spark(p, view, step) {
    const d = sink(step), x = view === 'side' ? 60 : view === 'back' ? 39 : 33, y = (view === 'side' ? 14 : 22) + d, teal = hex('#74f0dc'), a = step * 1.57
    for (let k = 0; k < 4; k++) { const u = Math.round(Math.cos(a + k * 1.57) * 6), v = Math.round(Math.sin(a + k * 1.57) * 5); if (!p.solid(x + u, y + v)) p.set(x + u, y + v, k % 2 ? teal : WHITE) }
  } },

  /** Two bald men of brown rock, back to back in a fight: pitted, cracked and lit yellow by their own guns, which are as long as they are and never stop. */
  rockSoldiers: { w: 92, h: 54, body: 34, glow: 0.03, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', s = legs(step), d = sink(step)
    const rock = hex('#9a6c3c'), sun = hex('#ecc766'), dark = hex('#4b2f22'), gun = hex('#3c3a40'), shine = hex('#85808a'), ember = hex('#ff9a3a'), pants = hex('#6b5a48')
    // Hewn, not grown: flat facets, each of one tone, and brighter toward the gun.
    const stone = (x0: number, y0: number, r: number, dir: number, t = 1): Fill => (x, y) => { const a = Math.floor((x + y * 0.5 + 60) / 4.5), b = Math.floor((y - x * 0.45 + 90) / 4.5), k = ((x - x0) * dir) / r - (y - y0) / r / 1.4 + ((a * 7 + b * 5) % 5) * 0.28 - 0.56; return k > 0.75 ? lit(sun, t) : k > 0.25 ? lit(rock, 1.25 * t) : k < -0.6 ? lit(rock, 0.58 * t) : lit(rock, t * 0.9) }
    const soldier = (x: number, dir: number, t: number, k: number, lit0: boolean, up = 0) => {
      const foot = 52 - up, X = (u: number) => x + dir * u, c = lit(rock, t), D = lit(dark, t), y = d - up + 3, kick = lit0 ? -2 : 0
      const leg = (q: Pixels, a: number, b: number, lift: number, f: number) => { const g = foot - lift; limb(q, [[X(a), 32 + y], [X((a + b) / 2 + 2), 42 - up + d * 0.5], [X(b), g - 4]], 8, slab(lit(pants, t * f), X((a + b) / 2) - 4, 9), 6.6); q.line(X(a - 2), 33 + y, X(a + 2), 35 + y, lit(D, f)); const l = Math.min(X(b - 4), X(b + 6)); q.rect(l, g - 3, 10, 4, lit(D, f * 1.15)); q.rect(l + 1, g - 4, 7, 2, lit(D, f * 1.5)) }
      before(p, q => leg(q, -2, -6 - s * k * 3, s * k < 0 ? 2 : 0, 0.75)); before(p, q => leg(q, 3, 5 + s * k * 3, s * k > 0 ? 2 : 0, 1))
      const weapon = () => before(p, q => {
        const Y = 27 + y, K = (u: number) => X(u + kick); q.poly([[K(-5), Y - 1], [K(4), Y - 3], [K(22), Y - 3], [K(22), Y + 4], [K(6), Y + 4], [K(-5), Y + 5]], lit(gun, t)); q.line(K(0), Y - 3, K(21), Y - 3, lit(shine, t)); q.poly([[K(17), Y - 4], [K(24), Y - 4], [K(24), Y + 5], [K(17), Y + 5]], lit(gun, t * 1.35)); for (const u of [18, 20, 22]) q.line(K(u), Y - 2, K(u), Y + 3, INK); q.line(K(24), Y - 2, K(24), Y + 3, ember); q.poly([[K(7), Y + 4], [K(11), Y + 4], [K(9), Y + 10], [K(6), Y + 9]], lit(gun, t * 0.8))
      })
      const arms = () => { const knob = (q: Pixels, u: number) => { q.poly([[x + u - 4, 20 + y], [x + u - 3, 16 + y], [x + u, 14 + y], [x + u + 3, 15 + y], [x + u + 4, 19 + y], [x + u + 2, 23 + y], [x + u - 3, 23 + y]], stone(x + u, 19 + y, 5, dir, t * 1.05)); q.line(x + u - 2, 20 + y, x + u + 1, 18 + y, D) }; before(p, q => { limb(q, [[X(9), 19 + y], [X(13 + kick * 0.5), 29 + y], [X(15 + kick), 31 + y]], 5.4, stone(X(12), 25 + y, 6, dir, t), 4.6) }); before(p, q => { limb(q, [[X(-9), 19 + y], [X(-10 + kick * 0.5), 29 + y], [X(0 + kick), 31 + y]], 6.4, stone(X(-5), 23 + y, 7, dir, t * 0.95), 5); q.line(X(-9), 24 + y, X(-6), 27 + y, D); q.rect(X(kick) - 1, 31 + y, 3, 1, D) }); for (const u of side ? [-5] : [-9, 9]) before(p, q => knob(q, u * dir)) }
      if (back) { weapon(); before(p, q => limb(q, [[X(7), 19 + y], [X(12), 28 + y], [X(15 + kick), 30 + y]], 5.4, stone(X(12), 25 + y, 6, dir, t), 4.6)) }
      before(p, q => {
        const hw = side ? 7 : 9; q.poly([[x - hw, 17 + y], [x - 4, 14 + y], [x + 4, 14 + y], [x + hw, 17 + y], [x + hw - 1, 25 + y], [x + 6, 34 + y], [x - 6, 34 + y], [x - hw + 1, 25 + y]], stone(x, 23 + y, 10, dir, t))
        if (back) { for (const m of [-1, 1]) { q.poly([[x + m * 2, 18 + y], [x + m * 7, 17 + y], [x + m * 8, 21 + y], [x + m * 3, 25 + y]], m * dir > 0 ? lit(sun, t) : lit(c, 1.25)); q.line(x + m * 2, 25 + y, x + m * 6, 23 + y, D) } for (const v of [19, 22, 25, 28]) q.rect(x - 1, v + y, 2, 2, D) } else { // a chest like two paving stones, and a cracked belly
          const u = side ? 2 * dir : 0, o = lit(c, 0.55); for (const m of side ? [dir] : [-1, 1]) { const L = x + u + (m < 0 ? -7 : 1); q.rect(L, 17 + y, 6, 6, m * dir > 0 ? lit(sun, t) : lit(sun, 0.84 * t)); q.rect(L, 23 + y, 6, 1, o); q.rect(L + 1, 24 + y, 5, 2, lit(c, 1.2)); q.rect(L + 2, 19 + y, 1, 1, c); q.rect(L + 4, 21 + y, 1, 1, c) } q.rect(x + u, 17 + y, 1, 14, o); q.rect(x - 5, 26 + y, 10, 1, o); q.rect(x - 4, 29 + y, 9, 1, o)
        } q.rect(x - 6, 32 + y, 12, 2, D)
        q.poly([[x - 7, 17 + y], [x - 3, 14 + y], [x + 3, 14 + y], [x + 7, 17 + y]], lit(c, 1.1))
      })
      before(p, q => {
        const h = X(side ? 3 : 2), v = 3 + y; q.poly([[h - 4, v + 1], [h - 2, v - 1], [h + 3, v - 1], [h + 5, v + 2], [h + 5, v + 8], [h + 3, v + 12], [h - 3, v + 12], [h - 5, v + 8], [h - 5, v + 2]], stone(h, v + 5, 6, dir, t)); q.rect(h - dir * 3, v + 6, 2, 2, lit(c, 0.7)); q.rect(h + dir, v + 1, 2, 1, lit(c, 0.8)); q.line(h - dir * 2, v, h - dir * 3, v + 3, D); q.line(h - dir * 3, v + 3, h - dir, v + 4, D); if (back) { q.rect(h - 3, v + 9, 6, 1, D); return }
        const R = (u: number, w: number) => (dir > 0 ? h + u : h - u - w + 1); q.rect(R(side ? 1 : -2, side ? 5 : 7), v + 4, side ? 5 : 7, 1, D); q.rect(R(side ? 2 : 3, 2), v + 5, 2, 2, INK); q.rect(R(side ? 3 : 3, 1), v + 5, 1, 1, ember); if (!side) { q.rect(R(-2, 2), v + 5, 2, 2, INK); q.rect(R(-2, 1), v + 5, 1, 1, ember) } q.rect(R(side ? 5 : 1, 2), v + 5, side ? 2 : 1, 3, side ? lit(sun, t) : lit(c, 0.7)); q.rect(R(side ? 2 : -1, 4), v + 10, 4, 1, D)
      })
      if (!back) { weapon(); arms() } else before(p, q => limb(q, [[X(-8), 19 + y], [X(-9), 27 + y], [X(-4), 29 + y]], 6.4, stone(X(-8), 23 + y, 7, dir, t * 0.95), 5))
    }
    if (side) { soldier(48, 1, 0.72, -1, step % 2 === 1, 3); soldier(33, 1, 1, 1, step % 2 === 0) } else { const m = back ? 1 : 0; soldier(57, 1, m ? 1 : 0.88, -1, (step + m) % 2 === 1); soldier(35, -1, m ? 0.88 : 1, 1, (step + m) % 2 === 0) }
  }, spark(p, view, step) {
    const d = sink(step), hot = hex('#fff6c0'), gold = hex('#ffc93c'), red = hex('#f0702a')
    const flash = (x: number, y: number, dir: number, big: boolean) => { const F = turned(x, y, dir); if (!big) { p.rect(x + dir * 2, y - 1, 2, 2, red); p.set(x + dir * 5, y - 3, gold); return } p.poly(F([[0, -3], [3, -7], [4, -3], [10, -4], [7, 0], [12, 1], [6, 2], [7, 6], [3, 4], [0, 3]]), red); p.poly(F([[0, -2], [3, -4], [4, -2], [8, -1], [6, 1], [3, 3], [0, 2]]), gold); p.poly(F([[0, -1], [5, -1], [5, 1], [0, 2]]), hot) }
    if (view === 'side') { flash(57, 30 + d, 1, step % 2 === 0); flash(72, 27 + d, 1, step % 2 === 1) } else { const m = view === 'back' ? 1 : 0; flash(80, 30 + d, 1, (step + m) % 2 === 1); flash(11, 30 + d, -1, (step + m) % 2 === 0) }
  } },
} satisfies Record<string, Beast>
