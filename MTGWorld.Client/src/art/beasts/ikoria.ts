import { type Fill, hex, lit, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, INK, legs, sink, WHITE } from './tools.ts'

type Pt = [number, number]
/** A place on something long, and how thick it is there. */
type Knot = [x: number, y: number, wide: number]

/** A smooth way through all the knots. */
const way = (at: Knot[], n = 8): Knot[] => {
  const out: Knot[] = []
  for (let i = 0; i + 1 < at.length; i++) {
    const a = at[Math.max(0, i - 1)], b = at[i], c = at[i + 1], e = at[Math.min(at.length - 1, i + 2)]
    for (let k = 0; k < n; k++) { const t = k / n, f = (j: number) => 0.5 * (2 * b[j] + (c[j] - a[j]) * t + (2 * a[j] - 5 * b[j] + 4 * c[j] - e[j]) * t * t + (3 * b[j] - a[j] - 3 * c[j] + e[j]) * t * t * t); out.push([f(0), f(1), b[2] + (c[2] - b[2]) * t]) }
  }
  out.push(at[at.length - 1]); return out
}
/** Something long and round, a tail, a limb or a horn: lit along its upper left, dark along the other side. */
const tube = (p: Pixels, at: Knot[], f: RGB, hi = lit(f, 1.25), lo = lit(f, 0.68)) => {
  const w = way(at)
  for (const [x, y, r] of w) p.ellipse(x, y, Math.max(0.6, r / 2), Math.max(0.6, r / 2), lo)
  for (const [x, y, r] of w) if (r > 1.4) p.ellipse(x - r * 0.12, y - r * 0.12, r * 0.37, r * 0.37, f)
  for (const [x, y, r] of w) if (r > 3) p.ellipse(x - r * 0.24, y - r * 0.24, Math.max(0.6, r * 0.14), Math.max(0.6, r * 0.14), hi)
}
/** Something in front of what is painted already, with a dark edge where the two meet to tell them apart. */
const before = (p: Pixels, draw: (q: Pixels) => void) => {
  const q = new Pixels(p.w, p.h), own = new Pixels(p.w, p.h)
  draw(q); own.data.set(q.data); q.outline()
  for (let y = 0; y < q.h; y++) for (let x = 0; x < q.w; x++) if (own.solid(x, y) || (q.solid(x, y) && p.solid(x, y))) { const k = (y * q.w + x) * 4; p.set(x, y, [q.data[k], q.data[k + 1], q.data[k + 2]]) }
}
/** A thorn from its foot, so far along x and y. */
const thorn = (p: Pixels, x: number, y: number, u: number, v: number, wide: number, f: RGB, edge = lit(f, 1.5)) => {
  const n = Math.hypot(u, v) || 1, a = (-v / n) * wide / 2, b = (u / n) * wide / 2
  p.poly([[x + a, y + b], [x + u, y + v], [x - a, y - b]], f); p.line(x - a * 0.4, y - b * 0.4, x + u * 0.9, y + v * 0.9, edge)
}
/** Smoke: round puffs that melt into one another, white above and shaded below. */
const puffs = (p: Pixels, at: Knot[], f: RGB, lo: RGB) => { for (const [x, y, r] of at) p.ellipse(x, y, r, r, lo); for (const [x, y, r] of at) p.ellipse(x - r * 0.15, y - r * 0.24, r * 0.82, r * 0.78, f); for (const [x, y, r] of at) if (r > 2.5) p.ellipse(x - r * 0.3, y - r * 0.42, r * 0.45, r * 0.38, WHITE) }
const on = (p: Pixels, x: number, y: number) => p.solid(Math.floor(x), Math.floor(y))
/** Strokes of hair here and there on an oval, only where something is painted. */
const hairs = (p: Pixels, cx: number, cy: number, rx: number, ry: number, n: number, u: number, v: number, f: RGB) => { for (let i = 0; i < n; i++) { const a = i * 2.4, r = Math.sqrt((i + 0.5) / n), x = cx + Math.cos(a) * r * rx, y = cy + Math.sin(a) * r * ry; for (let k = 0; k <= 3; k++) if (on(p, x + (u * k) / 3, y + (v * k) / 3)) p.set(x + (u * k) / 3, y + (v * k) / 3, f) } }
/** A picture in letters, one to a pixel. */
const stamp = (p: Pixels, x: number, y: number, rows: string[], inks: Record<string, RGB>, flip = false) => rows.forEach((row, v) => [...row].forEach((c, u) => { if (inks[c]) p.set(x + (flip ? row.length - 1 - u : u), y + v, inks[c]) }))

/** Ikoria: Lair of Behemoths. */
export const IKORIA = {
  /** A great prowling cat, black with a purple sheen, under a mane of white smoke that pours off its shoulders: four burning eyes, long pale claws, and a barbed whip of a tail curled about a kitten just like it. */
  lurrus: { w: 90, h: 60, body: 41, glow: 0.05, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', foot = 58, s = legs(step), d = sink(step), coat = hex('#3b2c5c'), sheen = hex('#6b4f9c'), dark = hex('#1f1733'), whip = hex('#6a2f4c'), mist = hex('#e4e0f2'), shade = hex('#a9a2c9'), claw = hex('#e9e2d2')
    const fur = (x: number, y: number, rx: number, ry: number): Fill => { const f = ball(coat, x, y, rx, ry) as (x: number, y: number) => RGB; return (u, v) => { const c = f(u, v); return c[0] > coat[0] + 3 ? sheen : c } }
    const tail = (q: Pixels, at: Knot[]) => { const w = way(at); w.forEach(([x, y, r], i) => { const n = w[i + 1]; if (n && i > 3 && i % 5 === 0) { const u = n[0] - x, v = n[1] - y, l = Math.hypot(u, v) || 1; thorn(q, x, y, (v / l) * (r / 2 + 2.6), (-u / l) * (r / 2 + 2.6), 3, dark, whip) } }); tube(q, at, whip, hex('#a2566f'), hex('#3d1c38')) }
    const paw = (q: Pixels, x: number, lift: number, t: number, big = 1) => { const f = foot - lift; q.ellipse(x, f - 3, 5 * big, 3.4, lit(coat, t)); for (const u of side ? [0, 2.6, 5.2] : [-4, -1.3, 1.4, 4]) { q.line(x + u, f - 3, x + u + (side ? 2 : 0), f - 1, lit(claw, t), 1); q.set(x + u + (side ? 2 : 0), f, WHITE); q.set(x + u, f - 3, WHITE) } }
    const ear = (q: Pixels, x: number, y: number, dir: number, t: number) => { q.poly([[x - dir * 4, y + 3], [x + dir * 4, y - 10], [x + dir * 4, y + 5]], lit(coat, t)); q.poly([[x - dir * 1, y + 2], [x + dir * 3, y - 6], [x + dir * 3, y + 4]], hex('#8a4a6a')) }
    // The mane: tongues of smoke that run to a point, one over another.
    const plume = (q: Pixels, at: Knot[]) => tube(q, at, mist, WHITE, shade)
    const kit = (q: Pixels, x: number, flip: boolean) => stamp(q, x, foot - 12 - (step % 2), ['..wk...kw..', '.wwkkkkkww.', 'wwwkkkkkwww', 'wwkokkkokww', 'wwkkkpkkkww', '.wwkkkkkww.', '..wwkkkww..', '..kkkwkkk..', '..kkk.kkk..', step % 2 ? '..kk..kkk..' : '..kkk.kk...', step % 2 ? '..k....kk..' : '..kk....k..'], back ? { w: mist, k: coat, o: coat, p: coat } : { w: mist, k: coat, o: hex('#ffb43a'), p: hex('#d98aa0') }, flip)
    if (side) {
      tail(p, [[25, 28 + d, 7], [16, 22 + d, 5], [7, 24, 4], [3.5, 34 + s, 3.4], [7, 43 + s, 2.6], [12, 41 + s, 1.6]]); before(p, q => kit(q, 7, false))
      before(p, q => { tube(q, [[32, 36 + d, 10], [34 - s * 3, 46, 6], [30 - s * 4, 54 - (s < 0 ? 2 : 0), 5]], lit(coat, 0.7)); paw(q, 32 - s * 4, s < 0 ? 2 : 0, 0.75) })
      before(p, q => { tube(q, [[58, 36 + d, 10], [62 + s * 3, 46, 7], [62 + s * 5, 54 - (s > 0 ? 2 : 0), 6]], lit(coat, 0.7)); paw(q, 64 + s * 5, s > 0 ? 2 : 0, 0.75) })
      before(p, q => { q.ellipse(41, 32 + d, 18, 9, fur(41, 32 + d, 18, 9)); q.ellipse(28, 32 + d, 9.5, 10, fur(28, 32 + d, 9.5, 10)); for (let i = 0; i < 4; i++) thorn(q, 22 + i * 5, 23.5 + d, -2.5, -4, 3, dark) ; hairs(q, 32, 33 + d, 12, 7, 12, -3, 2, sheen) })
      before(p, q => { tube(q, [[27, 36 + d, 11], [22 + s * 3, 46, 6.5], [25 + s * 4, 54 - (s > 0 ? 2 : 0), 5.5]], coat, sheen); paw(q, 27 + s * 4, s > 0 ? 2 : 0, 1) })
      const r = [0, 1, 2, 1][step % 4]
      before(p, q => { plume(q, [[56, 24 + d, 16], [45, 17 + d, 13], [34, 14 - r * 0.5, 8], [25, 13 + r * 0.5, 5.5], [19, 8 - r * 0.5, 3.4], [22, 4 - r * 0.5, 1.4]]); plume(q, [[60, 22 + d, 14], [52, 12, 11], [44, 9 + r * 0.5, 6.5], [37, 7 - r * 0.5, 4], [34, 2.5 + r * 0.4, 1.4]]); plume(q, [[54, 34 + d, 15], [45, 28 + d, 11], [36, 25 + r * 0.5, 7], [28, 27 - r * 0.5, 1.4]])
        plume(q, [[58, 26 + d, 18], [55, 35 + d, 14], [50, 44 + d, 8], [44, 49 + d - r * 0.5, 1.6]]); plume(q, [[61, 30 + d, 14], [60, 40 + d, 9], [57, 48 + d, 2]]); hairs(q, 52, 27 + d, 15, 15, 30, -4, -2, coat) })
      before(p, q => { tube(q, [[53, 38 + d, 10], [55 - s * 3, 47, 7.5], [56 - s * 5, 54 - (s < 0 ? 2 : 0), 7]], coat, sheen); plume(q, [[49, 38 + d, 7], [48 - s * 2, 44, 5], [47 - s * 4, 51, 1.4]]); paw(q, 58 - s * 5, s < 0 ? 2 : 0, 1, 1.15) })
      const hx = 68, hy = 32 + d
      before(p, q => ear(q, hx + 1, hy - 8, 1, 0.75))
      before(p, q => { q.ellipse(hx, hy, 10.5, 9.5, fur(hx, hy, 10.5, 9.5)); q.poly([[hx + 4, hy - 4], [hx + 15, hy + 1], [hx + 16, hy + 5], [hx + 4, hy + 7]], coat); q.line(hx + 6, hy - 3, hx + 14, hy + 1, sheen); q.rect(hx + 14, hy + 1, 3, 2, hex('#b0607e')); q.poly([[hx + 4, hy + 6], [hx + 15, hy + 5], [hx + 12, hy + 11], [hx + 4, hy + 11]], hex('#b3263a')); q.poly([[hx, hy + 6], [hx + 5, hy + 9], [hx + 12, hy + 10], [hx + 10, hy + 13], [hx + 1, hy + 11]], lit(coat, 0.8)); for (const [u, v, l] of [[13, 5, 3], [9, 5, 2], [11, 9, -2], [7, 8, -2]]) q.line(hx + u, hy + v, hx + u, hy + v + l, WHITE) })
      before(p, q => ear(q, hx - 5, hy - 6, -1, 1)); before(p, q => { plume(q, [[hx - 7, hy - 5, 7], [hx - 9, hy + 4, 8], [hx - 8, hy + 12, 5], [hx - 11, hy + 19, 1.4]]); plume(q, [[hx - 6, hy - 5, 6], [hx - 10, hy - 8, 5], [hx - 15, hy - 7, 1.4]]); hairs(q, hx - 8, hy + 4, 4, 9, 7, -1, 4, coat) }); return
    }
    const cx = 41, e = back ? -1 : 1, X = (u: number) => (back ? 89 - (cx + u) : cx + u), r = [0, 1, 2, 1][step % 4]
    if (!back) { tail(p, [[X(8), 24 + d, 7], [X(24), 21 + d, 5], [X(38), 24, 4], [X(43), 35 + s, 3.6], [X(39), 45 + s, 3], [X(33), 46 + s, 1.6]]); before(p, q => kit(q, X(28), false)) }
    const smoke = (q: Pixels) => { for (const k of [-1, 1]) { const g = k < 0 ? r : 2 - r
      plume(q, [[X(k * 9), 22 + d, 15], [X(k * 15), 13, 10], [X(k * 19), 7 + g * 0.5, 6], [X(k * 27), 3 + g, 1.4]]); plume(q, [[X(k * 12), 24 + d, 16], [X(k * 21), 20 + d, 11], [X(k * 27), 15 + g * 0.5, 6], [X(k * 31), 9 + g, 1.4]])
      plume(q, [[X(k * 13), 24 + d, 17], [X(k * 21), 32 + d, 13], [X(k * 23), (k < 0 ? 42 : 37) + d, 8], [X(k * 27), (k < 0 ? 50 : 42) + d - g * 0.5, 1.6]]) } plume(q, [[X(-9), 22 + d, 14], [X(-5), 12 + d, 9], [X(-8), 6 + r * 0.5, 5], [X(-3), 2 + r * 0.5, 1.4]]) }
    const hump = (q: Pixels) => { q.ellipse(X(1), 19 + d, 15, 12, fur(X(1), 19 + d, 15, 12)); for (const v of [9, 14, 19]) thorn(q, X(3), v + d, e * 2, -5, 4, dark) }
    const fore = (q: Pixels, u: number, a: number, t: number) => { const l = a > 0 ? 3 : 0; tube(q, [[X(u), 32 + d, 12], [X(u * 1.08), 44, 9], [X(u), 54 - l, 8]], lit(coat, t)); paw(q, X(u), l, t, 1.25) }
    if (back) {
      before(p, q => { fore(q, -14, s, 0.75); fore(q, 14, -s, 0.7) }); before(p, q => { plume(q, [[X(-12), 24 + d, 22], [X(0), 20 + d, 24], [X(12), 24 + d, 22]]); smoke(q); hairs(q, X(0), 22 + d, 25, 15, 44, 1, 4, coat) })
      before(p, q => { q.ellipse(X(0), 36 + d, 14, 13, fur(X(0), 36 + d, 14, 13)); for (let i = 0; i < 3; i++) thorn(q, X(0), 27 + i * 5 + d, 0, -6, 4, dark); hairs(q, X(0), 38 + d, 11, 9, 14, 0, 3, sheen) })
      before(p, q => { for (const [u, a] of [[-9, -s], [9, s]]) { const l = a > 0 ? 3 : 0; tube(q, [[X(u), 40 + d, 11], [X(u * 1.15), 48, 7], [X(u * 1.1), 54 - l, 6.5]], coat, sheen); q.ellipse(X(u * 1.1), foot - 2 - l, 5, 2.6, lit(coat, 0.85)) } })
      before(p, q => kit(q, X(33), true)); before(p, q => tail(q, [[X(0), 34 + d, 7], [X(8), 41 + d, 5.5], [X(18), 30, 4.6], [X(32), 24, 4], [X(42), 33 + s, 3.6], [X(39), 44 + s, 3], [X(33), 46 + s, 1.6]])); return
    }
    before(p, hump); before(p, q => { smoke(q); hairs(q, cx, 23 + d, 27, 18, 54, 1, 4, coat) })
    before(p, q => { fore(q, 14, -s, 0.85) }); before(p, q => { fore(q, -14, s, 1) })
    before(p, q => { for (const k of [-1, 1]) { plume(q, [[cx + k * 13, 27 + d, 11], [cx + k * 19, 34 + d, 10], [cx + k * 18, (k < 0 ? 43 : 40) + d, 5], [cx + k * 21, (k < 0 ? 50 : 45) + d, 1.4]]); hairs(q, cx + k * 17, 35 + d, 5, 9, 10, k, 4, coat) } })
    const hy = 33 + d
    before(p, q => { ear(q, cx - 9, hy - 8, -1, 1); ear(q, cx + 9, hy - 8, 1, 0.85) })
    before(p, q => { q.ellipse(cx, hy, 13, 10.5, fur(cx, hy, 13, 10.5)); q.poly([[cx - 7, hy + 5], [cx + 7, hy + 5], [cx + 5, hy + 15], [cx - 5, hy + 15]], lit(coat, 0.8)); q.poly([[cx - 6, hy + 8], [cx + 6, hy + 8], [cx + 4, hy + 14], [cx - 4, hy + 14]], hex('#b3263a')); q.ellipse(cx, hy + 6, 6.5, 3.6, lit(coat, 1.12)); q.rect(cx - 2, hy + 3, 4, 2, hex('#b0607e')); q.rect(cx, hy + 5, 1, 3, dark); for (const u of [-5, 4]) { q.rect(cx + u, hy + 9, 1, 3, WHITE); q.rect(cx + u * 0.6, hy + 12, 1, 2, WHITE) } q.poly([[cx - 5, hy - 11], [cx + 5, hy - 11], [cx + 1, hy - 5]], mist) })
  }, spark(p, view, step) {
    if (view === 'back') return
    const d = sink(step), red = hex('#ff5a2a'), hot = hex('#ffb43a'), eye = (x: number, y: number, n: number) => { p.rect(x, y, n, 2, red); p.rect(x + (n > 2 ? 1 : 0), y, n > 2 ? 2 : 1, n > 2 ? 2 : 1, hot); p.set(x + 1, y, WHITE) }
    if (view === 'side') { eye(73, 30 + d, 4); eye(71, 26 + d, 3); return }
    eye(33, 33 + d, 4); eye(45, 33 + d, 4); eye(36, 28 + d, 3); eye(43, 28 + d, 3)
  } },

  /** A serpent of the upper air, long and thin and blue, rising nose first: a golden spike as long as its head, trailing whiskers, and pale wings like blades, a great pair and two small ones, over a curl of cloud. */
  yorion: { w: 100, h: 74, body: 46, flies: true, paint(p, view, step) {
    const blue = hex('#4a68b4'), pale = hex('#9dbbe6'), deep = hex('#2b3f80'), quill = hex('#f2f0d2'), tip = hex('#e2cf7a'), gold = hex('#e0a63a'), cloud = hex('#dfe9f7'), dusk = hex('#a3bcdf'), up = [0, 9, 3, -7][step % 4], b = [0, 1, 1, 0][step % 4], w = Math.sin(step * 1.57)
    // A wing is a long blade: a stiff front edge, ribs all along, and quills that end in steps.
    const wing = (q: Pixels, [x, y]: Pt, [u, v]: Pt, wide: number, dir: number, t = 1) => {
      const l = Math.hypot(u - x, v - y), a = (u - x) / l, c = (v - y) / l, at = (k: number, m: number): Pt => [x + a * l * k - c * dir * m + 0, y + c * l * k + a * dir * m], n = 6
      for (let i = n; i >= 0; i--) { const m = (i / n) * wide, end = 1 - (i / n) ** 1.5 * 0.42; q.poly([at(0, m * 0.35), at(0.35, m + 0.4), at(end - 0.08, m + 0.9), at(end, m * 0.75), at(end - 0.1, m - wide / n - 0.6), at(0.3, m - wide / n - 0.6), at(0, 0)], (g, h) => { const k = ((g - x) * a + (h - y) * c) / l; return lit(k > end - 0.13 ? tip : i % 2 ? quill : lit(quill, 0.84), t) }) }
      const e0 = at(0, -0.5), e1 = at(0.5, -1.2), e2 = at(1, 0); q.line(e0[0], e0[1], e1[0], e1[1], lit(WHITE, t), 2); q.line(e1[0], e1[1], e2[0], e2[1], lit(WHITE, t))
    }
    const puff = (q: Pixels, x: number, dir: number) => { const g = (u: number, v: number, r: number): Knot => [x + dir * u, v, r]; puffs(q, [g(-11, 69, 2.5), g(-7, 68 - b, 3.5), g(-1, 67, 4.6), g(6, 68 + b * 0.5, 3.6), g(11, 69.5, 2.2)], cloud, dusk) }
    const body = (q: Pixels, at: Knot[], belly = false) => { tube(q, at, blue, hex('#7f9ddb'), deep); if (belly) for (const [x, y, r] of way(at)) q.ellipse(x, y + r * 0.12, r * 0.26, r * 0.3, pale) }
    if (view === 'side') {
      const hx = 79, hy = 21 + b
      before(p, q => wing(q, [55, 36 + b], [45 + up * 0.5, 8 - up * 0.6 + 5], 9, -1, 0.82))
      before(p, q => { wing(q, [23, 46 + b], [10 - up * 0.3, 21 + up * 0.5], 6, 1, 0.95) })
      before(p, q => { q.poly([[12, 54], [3, 49 + w * 2], [5, 54 + w * 2], [13, 58]], quill); body(q, [[13 + w * 2, 70, 1.6], [9, 61, 3.4], [15, 51 + b, 5], [27, 46 + b, 6.4], [42, 43 + b, 8.5], [56, 37 + b, 9], [67, 29 + b, 7], [hx - 1, hy, 6.4]]) ; for (const [x, y, r] of way([[20, 50 + b, 1], [30, 48 + b, 2], [44, 45.5 + b, 3], [57, 39.5 + b, 3], [68, 31 + b, 2], [76, 24 + b, 1]])) q.ellipse(x, y + 1, r * 0.55, r * 0.55, pale) })
      before(p, q => wing(q, [31, 45 + b], [28 - up * 0.4, 14 + up * 0.5], 8, 1))
      before(p, q => { q.poly([[hx - 3, hy - 4], [hx - 13, hy - 6 + w], [hx - 9, hy + 1], [hx - 3, hy + 3]], quill); q.line(hx - 4, hy - 1, hx - 11, hy - 4 + w, tip) })
      before(p, q => tube(q, [[hx + 5, hy - 5, 3.4], [hx + 11, hy - 12, 2.6], [hx + 15, hy - 19 - b, 1]], gold, hex('#ffe59a'), hex('#a86a22')))
      before(p, q => { q.poly([[hx - 4, hy - 3], [hx + 1, hy - 7], [hx + 8, hy - 7], [hx + 10, hy - 4], [hx + 6, hy + 1], [hx + 1, hy + 5], [hx - 4, hy + 4]], (x, y) => (y - hy > 4 - (x - hx) * 0.55 - 2.5 ? pale : y - hy < -4 ? hex('#7f9ddb') : blue)); q.rect(hx + 2, hy - 4, 3, 3, WHITE); q.rect(hx + 3, hy - 4, 2, 2, INK) })
      before(p, q => wing(q, [56, 40 + b], [29 + Math.max(0, up) * 0.4, 66 - Math.max(0, up) * 0.9 + Math.min(0, up) * 0.3], 10.5, -1)); before(p, q => puff(q, 15, 1)); return
    }
    const back = view === 'back', cx = 50, e = back ? -1 : 1, hx = cx + e * 2, hy = 21 + b
    const wings = (q: Pixels) => { for (const k of [-1, 1]) { const t = k < 0 ? 1 : 0.9; before(q, z => wing(z, [cx + k * 2, 50 + b], [cx + k * 27, 57 - up * 0.5], 7, k, t)); before(q, z => wing(z, [cx + k * 3, 36 + b], [cx + k * 46, 20 - up], 14, k, t)) } }
    const trunk = (q: Pixels) => body(q, [[cx + e * (6 + w * 2), 71, 1.8], [cx - e * 4, 64, 4], [cx - e * 3, 54, 6], [cx + e * 2, 46 + b, 8], [cx, 36 + b, 10], [cx, 28 + b, 7.5], [hx, hy, 7]], !back)
    const spike = (q: Pixels) => tube(q, [[hx, hy - 5, 4], [hx + e, hy - 12, 3], [hx + e * 3, hy - 19, 1]], gold, hex('#ffe59a'), hex('#a86a22'))
    const fins = (q: Pixels) => { for (const k of [-1, 1]) { q.poly([[hx + k * 3, hy - 4], [hx + k * 14, hy - 5 + w], [hx + k * 10, hy + 1], [hx + k * 3, hy + 3]], quill); q.line(hx + k * 4, hy - 1, hx + k * 12, hy - 4 + w, tip) } }
    if (back) { spike(p); before(p, fins); wings(p); before(p, q => { trunk(q); q.ellipse(hx, hy, 5.5, 6, ball(blue, hx, hy, 5.5, 6)) }); before(p, q => puff(q, cx, -1)); return }
    wings(p); before(p, trunk); before(p, fins)
    before(p, q => { q.poly([[hx - 5, hy - 5], [hx, hy - 7], [hx + 5, hy - 5], [hx + 6, hy], [hx + 3, hy + 7], [hx - 3, hy + 7], [hx - 6, hy]], ball(blue, hx, hy, 6, 7)); q.poly([[hx - 3, hy + 2], [hx + 3, hy + 2], [hx + 2, hy + 7], [hx - 2, hy + 7]], pale); for (const k of [-1, 1]) { q.rect(hx + (k < 0 ? -5 : 3), hy - 2, 3, 3, WHITE); q.rect(hx + (k < 0 ? -4 : 3), hy - 2, 2, 2, INK) } q.set(hx - 1, hy + 4, deep); q.set(hx + 1, hy + 4, deep) })
    before(p, spike); before(p, q => puff(q, cx, 1))
  }, spark(p, view, step) {
    if (view === 'back') return
    const b = [0, 1, 1, 0][step % 4], w = Math.sin(step * 1.57), f = hex('#dfe9f7')
    const hang = (at: Knot[]) => { for (const [x, y] of way(at, 10)) p.set(x, y, f) }
    if (view === 'side') { hang([[82, 24 + b, 1], [81, 33, 1], [75 - w, 42, 1], [72 - w * 2, 48, 1]]); hang([[85, 22 + b, 1], [86, 33, 1], [83 - w, 42, 1], [79 - w * 3, 52, 1]]); return }
    for (const k of [-1, 1]) { hang([[52 + k * 3, 27 + b, 1], [52 + k * 8, 34, 1], [52 + k * 7 + w, 43, 1], [52 + k * 10 + w * 2, 51, 1]]) }
  } },

  /** A tall fox of living flame, eyes closed and chin up: a cream face, long ears laid back, a shaggy ruff with lit diamonds in it, burning curls on shoulder and flank, a tail like a torch, and smoke curling off its neck. */
  zirda: { w: 70, h: 66, body: 40, glow: 0.18, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', foot = 64, s = legs(step), d = sink(step), w = Math.sin(step * 1.57), r = [0, 1, 2, 1][step % 4]
    const coat = hex('#e8742a'), pale = hex('#ffb45e'), deep = hex('#b8431c'), cream = hex('#ffe9cc'), lamp = hex('#ffe884'), fume = hex('#efe3bd'), grey = hex('#c0ad8e')
    const shag = (q: Pixels, x: number, y: number, u: number, v: number, wide: number, i: number) => q.poly([[x - wide / 2, y], [x + wide / 2, y], [x + u, y + v]], [coat, pale, deep, coat, hex('#f58f3c')][i % 5])
    const leg = (q: Pixels, at: Knot[], t: number, lift: number) => { tube(q, at, lit(coat, t), lit(pale, t), lit(deep, t)); const [x] = at[at.length - 1]; q.ellipse(x + (side ? 1 : 0), foot - 1 - lift, side ? 4 : 3.4, 2.2, lit(coat, t)); q.rect(x - 2, foot - lift, side ? 6 : 5, 1, lit(hex('#8a2f1a'), t)); q.set(x + 1, foot - 1 - lift, lit(deep, t)); q.set(x + (side ? 3 : -1), foot - 1 - lift, lit(deep, t)) }
    const curl = (q: Pixels, x: number, y: number, k: number, size = 1) => { for (let i = 0; i < 26; i++) { const a = i * 0.27 + 0.4, g = (1 + i * 0.19) * size, u = x + k * Math.cos(a) * g, v = y + Math.sin(a) * g; if (on(q, u, v)) q.set(u, v, (i + step * 4) % 13 < 4 ? WHITE : lamp) } }
    const gem = (q: Pixels, x: number, y: number) => { q.poly([[x, y - 3], [x + 2, y], [x, y + 3], [x - 2, y]], lamp); q.rect(x - 1, y - 1, 1, 2, WHITE) }
    // The tail: a plume that ends in three licks of flame.
    const torch = (q: Pixels, at: Knot[], k: number) => { const n = at[at.length - 1], m = at[at.length - 2]; for (const [u, v, c] of [[k * 5, 1, deep], [-k * 3, 4, coat], [k * 1.5, 7, pale]] as [number, number, RGB][]) tube(q, [[m[0], m[1], m[2] * 0.7], [n[0] + u * 0.5, n[1], m[2] * 0.55], [n[0] + u, n[1] + v, 1]], c, lamp, deep); tube(q, [...at.slice(0, -1), [n[0], n[1], n[2] * 0.5]], coat, pale, deep); way(at).forEach(([x, y, g], i) => { if (i % 4 === 1 && g > 4) { q.line(x - g * 0.15, y - 2, x + g * 0.05, y + 2, lamp); q.line(x + g * 0.28, y - 1, x + g * 0.3, y + 3, pale) } }) }
    if (side) {
      before(p, q => puffs(q, [[22 - r * 0.5, 7 + r * 0.5, 2.6], [27, 9 - r * 0.4, 4], [32, 13, 5], [22, 23 - r, 2.6], [26, 27 - r * 0.5, 3.4]], fume, grey))
      before(p, q => torch(q, [[19, 36 + d, 5], [11, 38 + d, 7.5], [8, 46 + w, 9.5], [9, 55 + w, 6]], -1))
      before(p, q => leg(q, [[25, 40 + d, 8], [22 - s * 2, 50, 4], [25 - s * 4, 61 - (s < 0 ? 2 : 0), 3.4]], 0.7, s < 0 ? 2 : 0)); before(p, q => leg(q, [[44, 40 + d, 7], [45 + s * 2, 50, 4], [45 + s * 4, 61 - (s > 0 ? 2 : 0), 3.4]], 0.7, s > 0 ? 2 : 0))
      before(p, q => { q.ellipse(31, 37 + d, 15, 7.5, ball(coat, 31, 37 + d, 15, 7.5)); q.ellipse(23, 37 + d, 8.5, 8.5, ball(coat, 23, 37 + d, 8.5, 8.5)) })
      before(p, q => leg(q, [[21, 40 + d, 11], [16 + s * 2, 50, 4.6], [19 + s * 4, 61 - (s > 0 ? 2 : 0), 3.8]], 1, s > 0 ? 2 : 0)); curl(p, 22, 40 + d, 1, 0.85); curl(p, 34, 36 + d, 1, 0.5)
      before(p, q => leg(q, [[40, 41 + d, 9], [41 - s * 2, 50, 4.6], [41 - s * 4, 61 - (s < 0 ? 2 : 0), 3.8]], 1, s < 0 ? 2 : 0))
      // The ruff: rows of locks from under the jaw down over the chest.
      before(p, q => { tube(q, [[41, 38 + d, 17], [44, 28 + d, 15], [46, 18 + d, 10]], coat, pale, deep); for (let k = 0; k < 6; k++) for (let i = 0; i < 6; i++) { const x = 37 + i * 2.8 + k * -0.3 + (k % 2), y = 19 + k * 4 + d; if (on(q, x, y)) shag(q, x, y, (i - 3) * 1.1 - 1 + w * 0.6, 8, 3.6, i + k) } })
      for (const [x, y] of [[49, 27], [46, 33], [50, 35], [46, 41]]) gem(p, x, y + d)
      const hx = 48, hy = 14 + d
      before(p, q => { q.poly([[hx + 1, hy - 4], [hx - 11, hy - 11 - w * 0.5], [hx - 5, hy]], lit(coat, 0.8)) })
      before(p, q => { q.ellipse(hx, hy, 6.8, 6, ball(cream, hx, hy, 9, 8)); q.poly([[hx + 2, hy - 4], [hx + 9, hy - 1], [hx + 15, hy], [hx + 15, hy + 2], [hx + 9, hy + 4], [hx + 1, hy + 6]], (_, y) => (y > hy + 2 ? lit(cream, 0.84) : cream)); q.poly([[hx - 7, hy - 1], [hx - 2, hy - 7], [hx + 5, hy - 5], [hx, hy - 2]], coat); q.rect(hx + 14, hy - 1, 2, 2, INK); q.line(hx + 8, hy + 3, hx + 11, hy + 3, deep); q.line(hx + 3, hy, hx + 7, hy + 1, INK); q.set(hx + 2, hy - 1, INK); q.line(hx + 4, hy - 2, hx + 7, hy - 1, coat) })
      before(p, q => { q.poly([[hx, hy - 5], [hx - 17, hy - 7 + w * 0.5], [hx - 6, hy + 1]], coat); q.poly([[hx - 3, hy - 3], [hx - 13, hy - 6 + w * 0.5], [hx - 6, hy - 1]], hex('#8a2f1a')) }); return
    }
    const cx = 35, hy = 15 + d, e = back ? -1 : 1
    before(p, q => puffs(q, [[cx - e * 20, 9 - r * 0.5, 2.5], [cx - e * 15, 12 + r * 0.4, 4], [cx - e * 11, 17, 5], [cx + e * 13, 22 - r, 3.6], [cx + e * 18, 18 - r * 0.5, 2.4]], fume, grey))
    if (!back) before(p, q => torch(q, [[cx + 6, 40 + d, 5], [cx + 15, 39 + d, 7], [cx + 21, 46 + w, 9.5], [cx + 21, 55 + w, 6]], 1))
    const pair = (q: Pixels, u: number, t: number, a: number, top: number) => { for (const k of [-1, 1]) { const l = k * a > 0 ? 2 : 0; leg(q, [[cx + k * u, 42 + d, top], [cx + k * u * 1.05, 52, 4.4], [cx + k * u * 0.95, 61 - l, 4]], k < 0 ? t : t * 0.88, l) } }
    const ears = (q: Pixels) => { for (const k of [-1, 1]) { q.poly([[cx + k * 1, hy - 5], [cx + k * 15, hy - 11 - w * 0.5], [cx + k * 7, hy + 2]], k < 0 ? coat : lit(coat, 0.85)); if (!back) q.poly([[cx + k * 5, hy - 4], [cx + k * 13, hy - 9 - w * 0.5], [cx + k * 7, hy - 1]], hex('#8a2f1a')) } }
    const ruff = (q: Pixels) => { tube(q, [[cx, 38 + d, 21], [cx, 29 + d, 18], [cx, 20 + d, 12]], coat, pale, deep); for (let k = 0; k < 6; k++) for (let i = -4; i <= 4; i++) { const x = cx + i * 2.6 + (k % 2), y = 20 + k * 4 + d; if (on(q, x, y)) shag(q, x, y, i * 0.9 + w * 0.6, 8, 3.6, i + k + 8) } }
    if (back) {
      before(p, q => pair(q, 5, 0.7, s, 7)); before(p, ruff); before(p, ears); before(p, q => { q.ellipse(cx, hy, 7.4, 7, ball(coat, cx, hy, 7.4, 7)); hairs(q, cx, hy, 6, 5, 9, 0, 3, pale) })
      before(p, q => { pair(q, 8, 1, -s, 11); q.ellipse(cx, 41 + d, 13, 9.5, ball(coat, cx, 41 + d, 13, 9.5)) }); curl(p, cx - 8, 41 + d, 1, 0.9); curl(p, cx + 8, 41 + d, -1, 0.9); before(p, q => torch(q, [[cx, 38 + d, 6], [cx + 1, 43 + d, 9], [cx + w * 1.5, 50, 10], [cx - w * 2, 56, 5]], 1)); return
    }
    before(p, q => pair(q, 9, 0.7, -s, 8)); before(p, q => pair(q, 5.5, 1, s, 9)); before(p, ruff); for (const [x, y] of [[-5, 31], [5, 31], [0, 35], [-5, 41], [5, 41]]) gem(p, cx + x, y + d)
    before(p, ears)
    before(p, q => { q.ellipse(cx, hy, 7.6, 7, ball(cream, cx, hy, 11, 10)); q.poly([[cx - 7, hy - 3], [cx - 3, hy - 7], [cx + 3, hy - 7], [cx + 7, hy - 3], [cx + 2, hy - 3], [cx, hy + 1], [cx - 2, hy - 3]], coat); q.poly([[cx - 4, hy + 2], [cx + 4, hy + 2], [cx + 1.5, hy + 9], [cx - 1.5, hy + 9]], cream); q.rect(cx - 1.5, hy + 6, 3, 2, INK); q.rect(cx - 1, hy + 9, 2, 1, deep); for (const k of [-1, 1]) { const x = cx + (k < 0 ? -6 : 2); q.rect(x + 1, hy + 2, 3, 1, INK); q.set(x + (k < 0 ? 0 : 4), hy + 1, INK); q.set(x + (k < 0 ? 4 : 0), hy + 1, INK) } })
  } },

  /** A tiger the size of a house with too much on its head: four long pale horns, black hooked tusks at the cheeks, four violet eyes, a roaring mouth, a spike at each elbow, and claws like sickles. */
  snapdax: { w: 104, h: 86, body: 42, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', foot = 84, s = legs(step), d = sink(step), cx = 52
    const coat = hex('#d9601f'), dark = hex('#6b2a1c'), deep = hex('#a33f18'), bone = hex('#cbb693'), pit = hex('#8a7458'), cream = hex('#f2dcc4'), horn = hex('#3a4240'), maw = hex('#4a1018')
    const hide = (x: number, y: number, rx: number, ry: number, t = 1): Fill => { const f = ball(lit(coat, t), x, y, rx, ry) as (x: number, y: number) => RGB; return (u, v) => ((v * 2 + Math.round(Math.sin(u * 0.45) * 3)) % 13 < 2 && Math.abs(u - x) > rx * 0.35 ? lit(dark, t) : f(u, v)) }
    const spear = (q: Pixels, at: Knot[], t = 1) => { tube(q, at, lit(bone, t), lit(hex('#efe2c4'), t), lit(pit, t)) }
    const tusk = (q: Pixels, at: Knot[]) => { tube(q, at, horn, hex('#9fb0a8'), hex('#1d2322')); const [x, y, w] = at[0]; q.ellipse(x, y, w * 0.6, w * 0.6, ball(bone, x, y, w * 0.6, w * 0.6)) }
    const sickle = (q: Pixels, x: number, y: number, u: number, v: number, k: number) => { tube(q, [[x, y, 4.4], [x + u * 0.55 - v * 0.22 * k, y + v * 0.55 + u * 0.22 * k, 3.6], [x + u, y + v, 1]], hex('#565a62'), hex('#d5dae2'), hex('#2a2c34')) }
    const hind = (q: Pixels, x: number, a: number, t: number, hip: number) => { const l = a > 0 ? 3 : 0; if (side) tube(q, [[x, hip, 17], [x - 5 + a * 3, 66 + d, 10], [x + a * 5, 79 - l, 8]], lit(coat, t), lit(coat, t * 1.15), lit(deep, t)); else tube(q, [[x, hip, 14], [x, 79 - l, 11]], lit(coat, t), lit(coat, t * 1.1), lit(deep, t)); const f = side ? x + a * 5 + 2 : x; q.ellipse(f, foot - 3 - l, 7.5, 3.6, lit(coat, t * 0.9)); for (const u of side ? [2, 5, 8] : [-5, -1, 3]) q.poly([[f + u - 1, foot - 4 - l], [f + u + 2, foot - 4 - l], [f + u + 1.4, foot + 1 - l]], lit(hex('#c9cdd6'), t)); for (let i = 0; i < 3; i++) q.line(x - 5, hip + 5 + i * 5, x - 1, hip + 6 + i * 5, lit(dark, t)) }
    if (side) {
      before(p, q => { const at: Knot[] = [[24, 48 + d, 12], [13, 50 + d, 8], [6, 42 + s, 5.5], [6, 31 + s * 2, 3]]; way(at).forEach(([x, y], i) => { if (i % 5 === 2) thorn(q, x, y, -5, i < 10 ? -7 : -3, 4, bone) }); tube(q, at, coat, lit(coat, 1.2), deep) })
      before(p, q => hind(q, 38, -s, 0.7, 56)); const arm = (q: Pixels, x: number, y: number, a: number, t: number) => { tube(q, [[x, y, 17], [x + 6 + a * 2, y + 14, 12], [x + 15 + a * 3, y + 19 - a * 2, 12]], lit(coat, t), lit(coat, t * 1.2), lit(deep, t)); for (let i = 0; i < 4; i++) q.line(x + 2 + i * 3 + a * 2, y + 9 + i * 2.6, x + 6 + i * 3 + a * 2, y + 7 + i * 2.4, lit(dark, t)); const hx = x + 19 + a * 3, hy = y + 20 - a * 2; sickle(q, hx - 1, hy - 3, 13, -1, -1); sickle(q, hx, hy, 13, 6, -1); sickle(q, hx - 2, hy + 2, 8, 11, -1); spear(q, [[x + 2 + a * 2, y + 16, 5], [x - 8 + a * 2, y + 12, 3.4], [x - 15 + a * 2, y + 4, 1]], t) }
      before(p, q => arm(q, 65, 42 + d, -s, 0.7))
      before(p, q => { for (const [x, y] of [[32, 34], [40, 29], [48, 25]]) thorn(q, x, y + d, -7, -8, 6, pit, bone); q.ellipse(46, 44 + d, 24, 15, hide(46, 44 + d, 24, 15)); q.ellipse(59, 39 + d, 16, 16, hide(59, 39 + d, 16, 16)); q.ellipse(56, 54 + d, 15, 5, cream) })
      before(p, q => hind(q, 31, s, 1, 54))
      const hx = 74, hy = 29 + d
      before(p, q => { spear(q, [[hx + 3, hy - 9, 6], [hx + 5, hy - 18, 4], [hx + 2, hy - 26, 1]], 0.75); spear(q, [[hx + 6, hy - 4, 6], [hx + 18, hy - 8, 4], [hx + 26, hy - 16, 1]], 0.75) })
      before(p, q => { q.poly([[hx + 1, hy + 4], [hx + 15, hy + 5], [hx + 13, hy + 17 + d], [hx + 4, hy + 19 + d], [hx - 6, hy + 12]], maw); q.poly([[hx - 9, hy + 4], [hx - 1, hy + 8], [hx + 4, hy + 15 + d], [hx + 14, hy + 15 + d], [hx + 11, hy + 20 + d], [hx + 1, hy + 20 + d], [hx - 10, hy + 13]], cream); q.ellipse(hx + 6, hy + 12 + d, 4, 2, hex('#d0506a')); thorn(q, hx + 12, hy + 16 + d, 1, -6, 3, WHITE); thorn(q, hx + 7, hy + 16 + d, 0, -4, 2.6, WHITE) })
      before(p, q => { q.ellipse(hx, hy, 12, 11, hide(hx, hy, 12, 11)); q.poly([[hx + 4, hy - 6], [hx + 15, hy - 1], [hx + 17, hy + 5], [hx + 4, hy + 7]], coat); q.poly([[hx + 7, hy + 2], [hx + 17, hy + 2], [hx + 16, hy + 7], [hx + 6, hy + 7]], cream); q.rect(hx + 14, hy - 1, 4, 3, dark); thorn(q, hx + 14, hy + 6, 0, 7, 3.4, WHITE); thorn(q, hx + 9, hy + 6, 0, 4, 3, WHITE); q.line(hx + 1, hy - 8, hx + 6, hy - 6, cream); q.line(hx + 4, hy - 7, hx + 12, hy - 3, cream); q.rect(hx + 5, hy - 2, 5, 3, INK); q.rect(hx + 1, hy - 6, 4, 2, INK) })
      before(p, q => { q.poly([[hx - 4, hy - 7], [hx - 11, hy - 16], [hx - 10, hy - 2]], deep); q.poly([[hx - 6, hy - 7], [hx - 10, hy - 13], [hx - 9, hy - 4]], cream) }); before(p, q => spear(q, [[hx - 3, hy - 9, 7], [hx - 7, hy - 18, 5], [hx - 15, hy - 26, 1]])); before(p, q => spear(q, [[hx - 5, hy - 2, 7], [hx - 15, hy - 4, 5], [hx - 27, hy - 12, 1]]))
      before(p, q => tusk(q, [[hx + 2, hy + 7, 5], [hx - 3, hy + 13, 5], [hx - 8, hy + 10, 4], [hx - 9, hy + 1, 1]])); before(p, q => arm(q, 57, 44 + d, s, 1)); return
    }
    // The near shoulders, the head and the horns from the front; from the back the hump hides the face.
    const e = back ? -1 : 1, X = (u: number) => cx + e * u, K = (q: Pixels, at: Knot[], t = 1) => spear(q, at.map(([u, v, w]) => [X(u), v + d, w]), t)
    const arm = (q: Pixels, k: number, a: number, t: number) => {
      const y = d - a * 2; K(q, [[k * 32, 55 - a * 2, 6], [k * 39, 44 - a * 2, 4.4], [k * 46, 32 - a * 2, 1]], t); K(q, [[k * 32, 61 - a * 2, 4.4], [k * 40, 56 - a * 2, 3], [k * 46, 49 - a * 2, 1]], t)
      tube(q, [[X(k * 20), 39 + d, 20], [X(k * 29), 50 + y, 15], [X(k * 27), 62 + y, 14]], lit(coat, t), lit(coat, t * 1.18), lit(deep, t)); for (let i = 0; i < 4; i++) { q.line(X(k * 33), 47 + i * 5 + y, X(k * 27), 49 + i * 5 + y, lit(dark, t)); q.line(X(k * 32), 48 + i * 5 + y, X(k * 29), 49 + i * 5 + y, lit(dark, t)) } if (!back) q.line(X(k * 22), 44 + y, X(k * 24), 54 + y, cream)
      for (const [u, v, h] of back ? [[5, 9, 62], [-1, 12, 64]] : [[-13, 3, 62], [-10, 9, 65], [-2, 13, 66]]) sickle(q, X(k * 26 + k * (u < -4 ? -3 : 1)), h + y, e * k * u, v, e * k)
    }
    const head = { y: 33 + d }
    if (back) {
      before(p, q => { K(q, [[7, 25, 7], [12, 14, 5], [20, 5, 1]], 0.9); K(q, [[-7, 25, 7], [-12, 14, 5], [-20, 5, 1]], 0.9); K(q, [[10, 30, 7], [24, 25, 5], [38, 16, 1]], 0.9); K(q, [[-10, 30, 7], [-24, 25, 5], [-38, 16, 1]], 0.9) })
      before(p, q => { q.poly([[cx - 12, 26 + d], [cx - 17, 13 + d], [cx - 5, 21 + d]], deep); q.poly([[cx + 12, 26 + d], [cx + 17, 13 + d], [cx + 5, 21 + d]], deep); q.ellipse(cx, 29 + d, 13, 11, hide(cx, 29 + d, 13, 11)) })
      before(p, q => { arm(q, -1, s, 0.9); arm(q, 1, -s, 1) })
      before(p, q => { hind(q, cx - 11, -s, 1, 62 + d); hind(q, cx + 11, s, 0.88, 62 + d) })
      before(p, q => { q.ellipse(cx, 47 + d, 22, 20, hide(cx, 47 + d, 22, 20)); for (let i = 0; i < 4; i++) thorn(q, cx, 38 + i * 8 + d, 0, -10, 6, pit, bone) })
      before(p, q => tube(q, [[cx, 62 + d, 10], [cx + 3 + s * 2, 71 + d, 8], [cx + 12 + s * 3, 75, 6], [cx + 21 + s * 3, 69, 2.5]], coat, lit(coat, 1.2), deep)); return
    }
    before(p, q => tube(q, [[cx + 8, 62, 9], [cx + 22 - s, 70, 7], [cx + 33 - s * 2, 74, 5], [cx + 41 - s * 3, 67, 2]], lit(coat, 0.75)))
    before(p, q => { hind(q, cx - 12, -s, 0.78, 58 + d); hind(q, cx + 12, s, 0.68, 58 + d) })
    before(p, q => { q.ellipse(cx, 26 + d, 16, 15, hide(cx, 26 + d, 16, 15, 0.8)); q.ellipse(cx, 48 + d, 20, 19, hide(cx, 48 + d, 20, 19)); q.ellipse(cx, 54 + d, 10, 13, (x, y) => ((y + Math.round(Math.abs(x - cx) * 0.5)) % 6 < 1 ? lit(cream, 0.78) : cream)) })
    before(p, q => arm(q, 1, -s, 0.88)); before(p, q => arm(q, -1, s, 1))
    const hy = head.y
    before(p, q => { for (const k of [-1, 1]) { K(q, [[k * 9, 29, 7.4], [k * 24, 25, 5.4], [k * 40, 15, 1]], k < 0 ? 1 : 0.88); K(q, [[k * 6, 24, 7], [k * 11, 13, 5], [k * 19, 4, 1]], k < 0 ? 1 : 0.88) } })
    before(p, q => { for (const k of [-1, 1]) { q.poly([[cx + k * 8, hy - 6], [cx + k * 17, hy - 15], [cx + k * 14, hy + 1]], deep); q.poly([[cx + k * 11, hy - 6], [cx + k * 16, hy - 12], [cx + k * 13, hy - 1]], cream) } })
    before(p, q => { q.poly([[cx - 11, hy + 2], [cx + 11, hy + 2], [cx + 8, hy + 20 + d], [cx + 4, hy + 23 + d], [cx - 4, hy + 23 + d], [cx - 8, hy + 20 + d]], cream); q.poly([[cx - 8, hy + 5], [cx + 8, hy + 5], [cx + 6, hy + 17 + d], [cx + 3, hy + 20 + d], [cx - 3, hy + 20 + d], [cx - 6, hy + 17 + d]], maw); q.ellipse(cx, hy + 17 + d, 3, 3, hex('#d0506a')) })
    before(p, q => { q.ellipse(cx, hy - 1, 13, 10, hide(cx, hy - 1, 13, 10)); q.ellipse(cx - 4, hy + 5, 5, 4, cream); q.ellipse(cx + 4, hy + 5, 5, 4, lit(cream, 0.9)); q.poly([[cx - 4, hy + 1], [cx + 4, hy + 1], [cx, hy + 5]], dark); for (const k of [-1, 1]) { const x = (u: number) => cx + k * u - (k > 0 ? 1 : 0); q.line(x(1), hy - 10, x(3), hy - 6, cream); q.line(x(5), hy - 9, x(8), hy - 7, cream); q.line(x(12), hy + 1, x(9), hy + 3, dark); q.poly([[x(3), hy - 1], [x(9), hy - 4], [x(9), hy], [x(5), hy + 1]], INK); q.poly([[x(4), hy - 4], [x(9), hy - 7], [x(8), hy - 4]], INK) } })
    for (const k of [-1, 1]) { thorn(p, cx + k * 5, hy + 8, k * 0.5, 9, 4, WHITE); thorn(p, cx + k * 3, hy + 21 + d, k * 0.5, -6, 3, WHITE) }
    before(p, q => { for (const k of [-1, 1]) tusk(q, [[cx + k * 11, hy + 5, 5], [cx + k * 16, hy + 10, 5], [cx + k * 20, hy + 5, 4], [cx + k * 19, hy - 5, 1]]) })
  }, spark(p, view, step) {
    if (view === 'back') return
    const d = sink(step), v = hex('#c06aff'), w = hex('#f3dcff')
    if (view === 'side') { p.rect(80, 28 + d, 3, 2, v); p.set(82, 28 + d, w); p.rect(76, 23 + d, 2, 2, v); return }
    for (const k of [-1, 1]) { const x = 52 + k * 7 - (k > 0 ? 1 : 2); p.rect(x, 31 + d, 3, 2, v); p.set(x + 1, 31 + d, w); p.rect(52 + k * 7 - 1, 28 + d, 2, 1, v) }
  } },

  /** A humpbacked golden beast all over dark spines, with a fan of blue horn about its face and a tail like a whip: one long arm is up to smash, and the violet crystals it has just been at fly in all directions. */
  gemrazer: { w: 108, h: 80, body: 44, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', foot = 78, s = legs(step), d = sink(step), hit = [0, 3, 1, -2][step % 4]
    const coat = hex('#c07a2c'), pale = hex('#e8ac50'), deep = hex('#7c4720'), bristle = hex('#3b221c'), brown = hex('#8a4a26'), fin = hex('#5f66b0'), ice = hex('#aab6ea'), gem = hex('#5a3fd0')
    const pelt = (x: number, y: number, rx: number, ry: number, t = 1): Fill => { const f = ball(lit(coat, t), x, y, rx, ry) as (x: number, y: number) => RGB; return (u, v) => ((u * 5 + v * 9) % 23 < 2 ? lit(pale, t) : (u * 7 + v * 4) % 29 < 2 ? lit(deep, t) : f(u, v)) }
    const shard = (q: Pixels, x: number, y: number, u: number, v: number, wide: number) => { const n = Math.hypot(u, v), a = -v / n * wide / 2, b = u / n * wide / 2, mx = x + u * 0.62, my = y + v * 0.62; q.poly([[x + a * 0.6, y + b * 0.6], [mx + a, my + b], [x + u, y + v], [mx - a, my - b], [x - a * 0.6, y - b * 0.6]], gem); q.poly([[x + a * 0.6, y + b * 0.6], [mx + a, my + b], [x + u, y + v], [x, y]], hex('#3a2798')); q.line(mx - a * 0.5, my - b * 0.5, x + u * 0.9, y + v * 0.9, hex('#a99bff')); q.set(mx, my, WHITE) }
    const ruff = (q: Pixels, x: number, y: number, u: number, v: number, k: number) => { tube(q, [[x, y, 6], [x + u * 0.55 - v * 0.2 * k, y + v * 0.55 + u * 0.2 * k, 5], [x + u, y + v, 1]], fin, ice, hex('#343a78')) }
    // An arm is long and heavy and darkest at the wrist, with bristles down its outer edge.
    const arm = (q: Pixels, at: Knot[], t: number, k: number) => { const w = way(at); w.forEach(([x, y, r], i) => { const n = w[Math.min(i + 1, w.length - 1)], m = w[Math.max(0, i - 1)], u = n[0] - m[0], v = n[1] - m[1], l = Math.hypot(u, v) || 1; if (i > 3 && i % 3 === 0) thorn(q, x, y, (v / l * k + u / l * 0.5) * (r / 2 + 5), (-u / l * k + v / l * 0.5) * (r / 2 + 5), 4, lit(bristle, t), lit(brown, t)) }); tube(q, at, lit(coat, t), lit(pale, t), lit(deep, t)); w.forEach(([x, y, r], i) => { if (i > w.length * 0.62) q.ellipse(x, y, r * 0.5, r * 0.5, lit(i % 3 ? brown : bristle, t)) }) }
    const claws = (q: Pixels, x: number, y: number, ways: Pt[], t: number) => { q.ellipse(x, y, 5.6, 4.4, lit(brown, t)); for (const [u, v] of ways) { tube(q, [[x + u * 0.35, y + v * 0.35, 3.4], [x + u * 0.8, y + v * 0.8, 2.4], [x + u, y + v, 1]], lit(bristle, t), lit(hex('#8a7466'), t)) } }
    const rear = (q: Pixels, x: number, a: number, t: number) => { const l = a > 0 ? 3 : 0; if (side) { tube(q, [[x, 52 + d, 15], [x - 4 + a * 3, 63, 8], [x - 1 + a * 5, 73 - l, 6]], lit(coat, t), lit(pale, t), lit(deep, t)); q.ellipse(x + 2 + a * 5, foot - 2 - l, 6, 2.8, lit(deep, t)) } else { tube(q, [[x, 56 + d, 12], [x, 73 - l, 8]], lit(coat, t), lit(pale, t), lit(deep, t)); q.ellipse(x, foot - 2 - l, 6, 2.8, lit(deep, t)) } }
    const lash = (q: Pixels, at: Knot[], k: number) => { way(at).forEach(([x, y, r], i, w) => { const n = w[i + 1]; if (n && i % 4 === 1) { const u = n[0] - x, v = n[1] - y, l = Math.hypot(u, v) || 1; thorn(q, x, y, k * v / l * (r / 2 + 3), -k * u / l * (r / 2 + 3), 3, bristle, brown) } }); tube(q, at, coat, pale, deep) }
    if (side) {
      before(p, q => lash(q, [[24, 46 + d, 11], [14, 46 + d, 7.5], [6, 37 + s, 5.5], [8, 25 + s, 4], [17, 20 + s * 2, 3], [22, 13 + s * 2, 1.4]], 1))
      for (const [x, y, u, v, g] of [[96, foot + 1, 7, -20, 8], [92, foot + 1, -4, -13, 6], [100, foot + 1, 6, -9, 5]]) before(p, q => shard(q, x, y, u, v, g))
      before(p, q => rear(q, 38, -s, 0.7))
      before(p, q => { arm(q, [[66, 34 + d, 13], [77, 29 + d, 11], [84 + hit * 0.5, 20 + hit, 9], [85 + hit, 14 + hit, 8]], 0.82, -1); claws(q, 87 + hit, 12 + hit, [[11, -5], [12, 0], [9, 6], [3, -8]], 0.9) })
      before(p, q => { for (let i = 0; i < 9; i++) { const a = 3.25 + i * 0.235; thorn(q, 51 + Math.cos(a) * 21, 42 + d + Math.sin(a) * 15, Math.cos(a + 0.1) * 8 - 4, Math.sin(a) * 9, 6, bristle, brown) } q.ellipse(36, 47 + d, 16, 11, pelt(36, 47 + d, 16, 11)); q.ellipse(54, 42 + d, 20, 15.5, pelt(54, 42 + d, 20, 15.5)); for (const [x, y] of [[40, 38], [47, 34], [55, 33], [63, 36], [44, 45], [52, 41], [60, 43], [36, 45]]) thorn(q, x, y + d, -4, -6, 4.4, bristle, brown) })
      before(p, q => rear(q, 32, s, 1))
      before(p, q => { arm(q, [[58, 46 + d, 14], [62 - s * 2, 57 + d, 11], [61 - s * 5, 72 - (s < 0 ? 2 : 0), 10]], 1, -1); claws(q, 62 - s * 5, foot - 4 - (s < 0 ? 2 : 0), [[10, 1], [8, 4], [3, 4]], 1) })
      const hx = 76, hy = 45 + d
      before(p, q => { ruff(q, hx + 1, hy - 7, -6, -14, 1); ruff(q, hx - 4, hy - 5, -15, -10, 1); ruff(q, hx - 4, hy + 5, -11, 12, -1) })
      before(p, q => { q.poly([[hx, hy + 4], [hx + 12, hy + 5], [hx + 9, hy + 13], [hx, hy + 13]], hex('#4a141c')); q.poly([[hx - 6, hy + 3], [hx + 1, hy + 9], [hx + 10, hy + 11], [hx + 8, hy + 15], [hx - 2, hy + 14], [hx - 8, hy + 8]], deep); thorn(q, hx + 8, hy + 12, 0, -5, 2.4, WHITE); thorn(q, hx + 4, hy + 11, 0, -3, 2.4, WHITE) })
      before(p, q => { q.ellipse(hx - 1, hy, 9.5, 8.6, pelt(hx - 1, hy, 9.5, 8.6)); q.poly([[hx + 3, hy - 5], [hx + 12, hy], [hx + 14, hy + 5], [hx + 2, hy + 6]], coat); q.line(hx + 4, hy - 5, hx + 12, hy, pale); q.rect(hx + 11, hy, 4, 3, INK); thorn(q, hx + 11, hy + 5, 0, 5, 3, WHITE); thorn(q, hx + 7, hy + 5, 0, 3, 2.6, WHITE); q.rect(hx + 2, hy - 2, 4, 3, INK); q.rect(hx + 3, hy - 2, 2, 2, hex('#cfe0ff')); q.line(hx, hy - 4, hx + 6, hy - 2, bristle); q.poly([[hx - 7, hy - 1], [hx - 4, hy - 9], [hx - 1, hy - 2]], hex('#d98a7a')) })
      return
    }
    const cx = 54, e = back ? -1 : 1, X = (u: number) => cx + e * u, T = (at: Knot[]): Knot[] => at.map(([u, v, w]) => [X(u), v, w])
    const up = (q: Pixels) => { arm(q, T([[16, 37 + d, 15], [29, 36 + d, 12], [37, 25 + hit, 10], [34, 15 + hit, 9]]), 0.9, e); claws(q, X(33), 13 + hit, [[-e * 11, -2], [-e * 8, -7], [-e * 1, -9], [-e * 9, 4]], 0.95) }
    const down = (q: Pixels) => { const l = s > 0 ? 3 : 0; arm(q, T([[-17, 40 + d, 16], [-26, 53 + d, 12], [-23, 71 - l, 11]]), 1, -e); claws(q, X(-23), foot - 5 - l, [[-6, 4], [-2, 5], [2, 5], [6, 4]], 1) }
    const hump = (q: Pixels) => { for (let i = 0; i < 11; i++) { const a = Math.PI * (1.04 + i * 0.092); thorn(q, cx + Math.cos(a) * 20, 38 + d + Math.sin(a) * 16, Math.cos(a) * 11, Math.sin(a) * 11, 6.5, bristle, brown) } q.ellipse(cx, 40 + d, 22, 19, pelt(cx, 40 + d, 22, 19)) }
    if (!back) before(p, q => lash(q, [[X(-10), 56, 9], [X(-26), 50, 6.5], [X(-38), 42 + s, 5], [X(-41), 29 + s, 4], [X(-33), 22 + s * 2, 3], [X(-34), 14 + s * 2, 1.4]], -1))
    for (const [u, y, a, v, g] of [[41, foot + 1, 6, -19, 8], [37, foot + 1, -5, -12, 6], [45, foot + 1, 6, -9, 5]]) before(p, q => shard(q, X(u), y, e * a, v, g))
    before(p, q => { rear(q, cx - 10, back ? s : -s, back ? 1 : 0.78); rear(q, cx + 10, back ? -s : s, back ? 0.88 : 0.7) })
    if (back) {
      before(p, q => { for (const k of [-1, 1]) { ruff(q, cx + k * 6, 25 + d, k * 14, -13, k) } }); before(p, up); before(p, down)
      before(p, q => { hump(q); for (let r = 0; r < 4; r++) for (let i = -2; i <= 2; i++) if (r || Math.abs(i) < 2) thorn(q, cx + i * 7.5 + (r % 2 ? 3 : 0) - 1, 32 + r * 7 + d, i * 1.5, -8, 5, bristle, brown) })
      before(p, q => lash(q, [[cx, 54 + d, 10], [cx + 6, 63 + d, 8], [cx + 20, 64, 6], [cx + 36, 56 + s, 5], [cx + 42, 42 + s, 4], [cx + 37, 32 + s * 2, 3], [cx + 41, 24 + s * 2, 1.4]], 1)); return
    }
    before(p, hump); for (const [u, v] of [[-13, 33], [-5, 28], [5, 28], [13, 33]]) thorn(p, cx + u, v + d, u * 0.3, -8, 5, bristle, brown)
    before(p, up); before(p, down)
    const hy = 46 + d
    before(p, q => { for (const k of [-1, 1]) { ruff(q, cx + k * 5, hy - 7, k * 9, -14, -k); ruff(q, cx + k * 8, hy - 2, k * 17, -7, -k); ruff(q, cx + k * 7, hy + 6, k * 12, 9, k) } })
    before(p, q => { q.poly([[cx - 7, hy + 4], [cx + 7, hy + 4], [cx + 5, hy + 16], [cx - 5, hy + 16]], deep); q.poly([[cx - 5, hy + 6], [cx + 5, hy + 6], [cx + 4, hy + 14], [cx - 4, hy + 14]], hex('#4a141c')); for (const k of [-1, 1]) q.poly([[cx + k * 6, hy - 5], [cx + k * 10, hy - 10], [cx + k * 10, hy - 2]], hex('#d98a7a')) })
    before(p, q => { q.ellipse(cx, hy, 10, 8.6, pelt(cx, hy, 10, 8.6)); q.ellipse(cx, hy + 4, 6, 4, pale); q.rect(cx - 2, hy + 1, 4, 3, INK); for (const k of [-1, 1]) { const x = cx + (k < 0 ? -8 : 4); q.rect(x, hy - 2, 4, 3, INK); q.rect(x + 1, hy - 2, 2, 2, hex('#cfe0ff')); q.line(cx + k * 3, hy - 2, cx + k * 8, hy - 5, bristle) } })
    for (const k of [-1, 1]) { thorn(p, cx + k * 4, hy + 7, 0, 5, 3, WHITE); thorn(p, cx + k * 3, hy + 15, 0, -4, 2.4, WHITE) }
  }, spark(p, view, step) {
    // Splinters in the air about the raised fist.
    const t = [0, 1, 2, 1][step % 4], chip = (x: number, y: number, n: number) => { for (let i = 0; i < n * 2 + 1; i++) { const g = Math.min(i, n * 2 - i) * 0.6; for (let u = -g; u <= g; u++) p.set(x + u + i * 0.4, y - i, u < 0 ? hex('#a99bff') : hex('#5a3fd0')) } p.set(x, y - n, WHITE) }
    const at: Pt[] = view === 'side' ? [[101, 30 - t], [95, 40 + t], [103, 50 - t], [75, 8 + t], [93, 51]] : [[98, 42 - t], [101, 54 + t], [93, 49], [72, 9 + t], [101, 31 - t]]
    at.forEach(([x, y], i) => chip(view === 'back' ? 107 - x : x, y, 2 + (i % 2)))
  } },
} satisfies Record<string, Beast>
