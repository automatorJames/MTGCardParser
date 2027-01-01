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
/** A smooth way through the points, in small steps. */
const curve = (at: Pt[], fine = 14): Pt[] => {
  const out: Pt[] = []
  for (let i = 0; i + 1 < at.length; i++) {
    const a = at[Math.max(0, i - 1)], b = at[i], c = at[i + 1], d = at[Math.min(at.length - 1, i + 2)]
    for (let k = 0; k < fine; k++) { const t = k / fine, f = (j: 0 | 1) => 0.5 * (2 * b[j] + (c[j] - a[j]) * t + (2 * a[j] - 5 * b[j] + 4 * c[j] - d[j]) * t * t + (3 * b[j] - a[j] - 3 * c[j] + d[j]) * t * t * t); out.push([f(0), f(1)]) }
  }
  out.push(at[at.length - 1]); return out
}

/** A spine or claw: thick where it grows, a point at its end. */
const thorn = (q: Pixels, a: Pt, b: Pt, wide: number, f: Fill) => bar(q, a, b, wide, f, 0.6)
const RUST = hex('#c4401f'), BLOOD = hex('#8f2a1c'), AMBER = hex('#f08a34'), VIOLET = hex('#5a3f9c'), DUSK = hex('#39286e'), AZURE = hex('#4f62c8')
/** The Firemind's skin between its bones: red by the bone, violet and blue toward the edge. */
const sail = (x0: number, y0: number, r: number, red = 0): Fill => (x, y) => { const t = Math.hypot(x - x0, y - y0) / r + 0.05 * Math.sin(x * 1.3 + y * 0.9) - red; return t < 0.36 ? RUST : t < 0.5 ? BLOOD : t < 0.66 ? DUSK : t < 0.86 ? VIOLET : AZURE }
/** A fan of skin on spines that stand out past it. Angles in degrees, up being 90. */
const fan = (q: Pixels, x: number, y: number, at: [number, number][]) => {
  const tip = (a: number, r: number): Pt => [x + Math.cos(a * 0.01745) * r, y - Math.sin(a * 0.01745) * r], rim: Pt[] = [[x, y]]
  at.forEach(([a, r], i) => { rim.push(tip(a, r * 0.9)); const n = at[i + 1]; if (n) rim.push(tip((a + n[0]) / 2, (r + n[1]) * 0.36)) })
  q.poly(rim, sail(x, y, Math.max(...at.map(a => a[1])) * 0.95)); for (const [a, r] of at) { thorn(q, tip(a, 3), tip(a, r), 3.4, RUST); q.line(...tip(a, 4), ...tip(a, r * 0.6), AMBER) }
}
/** One of its wings, from the shoulder: an arm, a hooked thumb, and four long fingers. */
const wing = (q: Pixels, x: number, y: number, e: number, long: number, lift: number, t = 1) => {
  const w: Pt = [x + e * long * 0.42, y - long * 0.5 - lift], ends: Pt[] = [[x + e * long, y - long * 0.52 - lift * 1.5], [x + e * long * 1.02, y - long * 0.08 - lift], [x + e * long * 0.78, y + long * 0.3 - lift * 0.5], [x + e * long * 0.4, y + long * 0.44]], rim: Pt[] = [[x, y], w]
  ends.forEach((a, i) => { rim.push(a); const n = ends[i + 1] ?? [x, y + 6]; rim.push([(a[0] + n[0]) * 0.42 + w[0] * 0.16, (a[1] + n[1]) * 0.42 + w[1] * 0.16]) })
  const f = sail(w[0], w[1], long * 0.8, 0.22), dim = (c: RGB) => lit(c, t)
  q.poly(rim, (a, b) => dim((f as (x: number, y: number) => RGB)(a, b))); for (const a of ends) { bar(q, w, a, 2.6, dim(RUST), 1) }
  bar(q, [x, y], w, 5, dim(RUST), 3.4); q.line(x, y - 2, w[0], w[1] - 1, dim(AMBER)); thorn(q, w, [w[0] - e * 1, w[1] - 7], 3, dim(hex('#e8c48a')))
}
/** Plates down something that bends: orange where the light falls, red beneath. */
const plated = (q: Pixels, at: Pt[], wide: number, end: number, e: number) => at.forEach(([x, y], i) => { const r = wide + ((end - wide) * i) / at.length; q.ellipse(x, y, r, r, (a, b) => { const t = ((a - x) * e - (b - y) * 0.25) / r; return t > 0.25 ? (i % 6 < 1 ? BLOOD : AMBER) : t < -0.45 ? BLOOD : (Math.floor(a) + Math.floor(b) * 2 + 400) % 7 === 0 ? BLOOD : RUST }) })
const BONE = hex('#e9ddb4'), GOLDFIRE = hex('#ffd35a')

/** Guildpact. */
export const GUILDPACT = {
  /** The Firemind, as vain as he is clever: a red dragon whose head stands in a great fan of blue and violet skin on red spines, a neck plated in orange, a fire lit in his mouth, and wings that go from red to violet. */
  nivMizzet: { w: 108, h: 92, body: 42, flies: true, glow: 0.1, paint(p, view, step) {
    const s = legs(step), d = sink(step), up = [1, 7, 2, -5][step % 4], foot = 89, f = [0, 2, 1, -2][step % 4]
    const claws = (q: Pixels, x: number, y: number, e: number) => { for (const u of [0, 3, 6]) thorn(q, [x + e * u, y], [x + e * (u + 1.5), y + 4], 2, BONE) }
    const leg = (q: Pixels, x: number, y: number, e: number, k: number, t: number) => { limb(q, [[x, y], [x + e * 7, y + 7 + k], [x + e * 2, y + 14 + k]], 11, lit(RUST, t), 5); bar(q, [x + e * 1, y + 15 + k], [x + e * 8, y + 17 + k], 4, lit(RUST, t)); claws(q, x + e * 2, y + 17 + k, e) }
    if (view === 'side') {
      const hx = 78, hy = 30 + d
      before(p, q => wing(q, 54, 50 + d, -1, 42, up + 10, 0.72))
      before(p, q => { const t = curve([[46, 70 + d], [34, 79], [20, 80 + s], [10, 72 + s * 2], [12, 62 + s * 2]]); plated(q, t, 6.5, 1.5, -0.4); fan(q, 12, 65 + s * 2, [[150, 12], [115, 15], [80, 15], [45, 12]]) })
      before(p, q => leg(q, 54, 66 + d, 1, -s * 2, 0.74))
      before(p, q => limb(q, [[62, 52 + d], [70, 58 + s], [77, 55 + s]], 6, lit(RUST, 0.74), 3.5))
      before(p, q => fan(q, hx - 4, hy + 2, [[238, 26], [220, 31 + f], [201, 35], [182, 38 + f], [163, 39], [144, 38 + f], [126, 35], [108, 30 + f], [90, 26]]))
      before(p, q => { plated(q, curve([[47, 69 + d], [54, 57 + d], [64, 46 + d], [68, 38 + d], [hx - 4, hy + 3]]), 11.5, 6, 1); q.ellipse(50, 66 + d, 10, 10, ball(RUST, 50, 66, 10, 10)) })
      before(p, q => leg(q, 47, 69 + d, 1, s * 2, 1))
      before(p, q => wing(q, 50, 52 + d, -1, 44, up))
      before(p, q => { limb(q, [[56, 54 + d], [63, 63 - s], [72, 61 - s]], 6.5, RUST, 4); for (const u of [-3, 0, 3]) thorn(q, [72, 61 - s + u * 0.6], [77, 62 - s + u], 2, BONE) })
      // The head: a long brow, a hooked snout, and the fire in his throat.
      const g = 3 + d * 2
      before(p, q => { q.poly([[hx - 3, hy + 3], [hx + 18, hy + 1], [hx + 13, hy + 10 + g], [hx + 2, hy + 11 + g]], (x, y) => (Math.hypot(x - hx - 4, (y - hy - 7) * 1.2) < 3 ? WHITE : Math.hypot(x - hx - 4, y - hy - 7) < 8 ? GOLDFIRE : AMBER)); q.poly([[hx - 7, hy + 4], [hx - 1, hy + 5], [hx + 2, hy + 9 + g], [hx + 15, hy + 8 + g], [hx + 14, hy + 12 + g], [hx + 3, hy + 15 + g], [hx - 5, hy + 11]], RUST); for (const u of [5, 9, 13]) thorn(q, [hx + u, hy + 9 + g], [hx + u, hy + 4 + g], 2.4, WHITE); thorn(q, [hx + 4, hy + 13 + g], [hx + 1, hy + 21 + g], 3, RUST); thorn(q, [hx + 10, hy + 12 + g], [hx + 9, hy + 18 + g], 2.6, RUST) })
      before(p, q => {
        q.poly([[hx - 8, hy - 3], [hx - 3, hy - 9], [hx + 5, hy - 9], [hx + 10, hy - 6], [hx + 18, hy - 6], [hx + 21, hy - 2], [hx + 20, hy + 4], [hx + 17, hy + 1], [hx + 6, hy + 2], [hx - 1, hy + 7], [hx - 8, hy + 5]], (x, y) => (y < hy - 5 ? AMBER : (Math.floor(x) + Math.floor(y) * 2 + 400) % 9 === 0 ? BLOOD : RUST))
        q.poly([[hx + 1, hy - 6], [hx + 11, hy - 3], [hx + 9, hy], [hx + 2, hy - 1]], INK); q.rect(hx + 5, hy - 4, 3, 2, GOLDFIRE); q.rect(hx + 18, hy - 4, 1, 1, INK); for (const u of [7, 11, 15]) thorn(q, [hx + u, hy + 1], [hx + u, hy + 6], 2.4, WHITE)
        q.line(hx, hy - 7, hx + 11, hy - 4, AMBER, 1)
      })
      before(p, q => { thorn(q, [hx + 8, hy - 5], [hx + 12, hy - 13], 3, GOLDFIRE); thorn(q, [hx + 1, hy - 7], [hx, hy - 20 - f], 3.6, RUST); fan(q, hx - 4, hy + 4, [[242, 17], [216, 20], [190, 19]]) })
      return
    }
    const cx = 54, back = view === 'back', hy = 36 + d
    const wings = () => { for (const e of [-1, 1]) before(p, q => wing(q, cx + e * 9, 58 + d, e, 42, up + 4, e > 0 ? 0.9 : 1)) }
    const crest = () => before(p, q => fan(q, cx, hy + 1, [[-38, 22], [-16, 27 + f], [6, 31], [28, 33], [50, 33 + f], [70, 33], [90, 34 + f], [110, 33], [130, 33 + f], [152, 33], [174, 31], [196, 27 + f], [218, 22]]))
    const tail = () => before(p, q => { const t = curve([[cx, 72], [cx + 12, 80], [cx + 22, 82 - s], [cx + 30, 76 - s * 2], [cx + 28, 69 - s * 2]].map(([x, y]) => [back ? 2 * cx - x : x, y] as Pt)); plated(q, t, 6, 1.5, 0); const [x, y] = t[t.length - 1]; fan(q, x, y + 2, [[140, 10], [105, 13], [70, 13], [35, 10]]) })
    if (!back) { wings(); tail() }
    for (const e of [-1, 1]) before(p, q => { const k = e * s > 0 ? -2 : 0; limb(q, [[cx + e * 7, 72 + d], [cx + e * 13, 77 + k], [cx + e * 9, 83 + k]], 11, lit(RUST, e > 0 ? 0.85 : 1), 6); q.rect(cx + e * 9 - 5, foot - 6 + k, 10, 4, lit(RUST, e > 0 ? 0.85 : 1)); for (const u of [-4, 0, 4]) thorn(q, [cx + e * 9 + u, foot - 3 + k], [cx + e * 9 + u, foot + 1 + k], 2.4, BONE) })
    if (!back) crest()
    before(p, q => {
      q.poly([[cx - 7, 46 + d], [cx + 7, 46 + d], [cx + 14, 60 + d], [cx + 12, 76 + d], [cx, 81 + d], [cx - 12, 76 + d], [cx - 14, 60 + d]], (x, y) => { const u = Math.abs(x + 0.5 - cx); return !back && u < 7.5 - Math.max(0, 52 - y) * 0.2 ? (Math.floor(y - d + u * 0.35) % 5 === 0 ? BLOOD : AMBER) : (Math.floor(x) + Math.floor(y) * 2) % 7 === 0 || x > cx + 8 ? BLOOD : RUST })
      if (back) for (let y = 50; y < 78; y += 6) q.poly([[cx - 3, y + 5 + d], [cx, y - 2 + d], [cx + 3, y + 5 + d]], VIOLET)
    })
    if (back) {
      tail(); wings(); before(p, q => { plated(q, curve([[cx, 60 + d], [cx, 50 + d], [cx, hy + 3]]), 7, 6, 0); for (let y = 44; y < 60; y += 5) q.poly([[cx - 3, y + 4 + d], [cx, y - 1 + d], [cx + 3, y + 4 + d]], VIOLET) }); crest()
      before(p, q => { q.ellipse(cx, hy, 8, 8, ball(RUST, cx, hy, 8, 8)); for (const u of [-4, 0, 4]) q.line(cx + u, hy - 4, cx + u * 0.5, hy + 5, BLOOD) }); return
    }
    for (const e of [-1, 1]) before(p, q => { const k = e * s * 1.5; limb(q, [[cx + e * 12, 58 + d], [cx + e * 17, 66 + k], [cx + e * 9, 69 + k]], 6, RUST, 4); for (const u of [-2, 1, 4]) thorn(q, [cx + e * (9 - u * 0.4), 69 + k + u * 0.5], [cx + e * (4 - u * 0.3), 70 + k + u], 2, BONE) })
    before(p, q => { q.poly([[cx - 7, hy + 6], [cx + 7, hy + 6], [cx + 5, hy + 18 + d * 2], [cx - 5, hy + 18 + d * 2]], BLOOD); q.ellipse(cx, hy + 11 + d, 4.6, 5 + d, GOLDFIRE); q.ellipse(cx, hy + 12 + d, 2.4, 3, WHITE); for (const e of [-1, 1]) { thorn(q, [cx + e * 3.5, hy + 16 + d * 2], [cx + e * 3.5, hy + 12 + d * 2], 2, BONE); thorn(q, [cx + e * 4, hy + 17 + d * 2], [cx + e * 7, hy + 23 + d * 2], 3, BLOOD) } })
    before(p, q => {
      q.poly([[cx - 11, hy - 4], [cx - 6, hy - 10], [cx + 6, hy - 10], [cx + 11, hy - 4], [cx + 8, hy + 3], [cx + 6, hy + 9], [cx - 6, hy + 9], [cx - 8, hy + 3]], (x, y) => (Math.abs(x + 0.5 - cx) < 3 && y > hy - 9 ? AMBER : x > cx + 6 ? BLOOD : RUST))
      for (const e of [-1, 1]) { const x = cx - 0.5; q.poly([[cx + e * 10, hy - 6], [cx + e * 3, hy - 1], [cx + e * 4, hy + 2], [cx + e * 9, hy]], INK); q.rect(cx + (e > 0 ? 5 : -7), hy - 2, 2, 2, GOLDFIRE); q.line(x + e * 10, hy - 6, x + e * 3, hy - 2, AMBER); q.rect(cx + (e > 0 ? 2 : -3), hy + 5, 1, 2, INK); thorn(q, [cx + e * 5, hy + 8], [cx + e * 5, hy + 13], 2.4, WHITE) }
    })
    for (const e of [-1, 1]) before(p, q => { thorn(q, [cx + e * 9, hy - 5], [cx + e * 17, hy - 12 - f], 3.6, GOLDFIRE); thorn(q, [cx + e * 9, hy + 2], [cx + e * 17, hy + 5], 3, GOLDFIRE) })
  }, spark(p, view, step) {
    if (view === 'back') return
    const at: Pt = view === 'side' ? [100, 38] : [54, 61], k = step % 4
    for (const [x, y] of [[0, 0], [3, -2 - k], [5, 3 - k], [-3, 2 + k]]) p.rect(at[0] + x * (view === 'side' ? 1 : 1.6), at[1] + y, (x + k) % 2 ? 1 : 2, (x + k) % 2 ? 1 : 2, k % 2 ? GOLDFIRE : AMBER)
  } },

  /** The scion and her keeper: a pale young woman with dark hair parted down the middle and a look out of the corner of her eye, in a collar like two black petals, broad round shoulder plates and a sun of silver spikes on her breast; behind her, in a coat buttoned to the chin, a great grim man with stitches across his brow. */
  teysa: { w: 82, h: 74, body: 46, paint(p, view, step) {
    const s = legs(step), d = sink(step), foot = 71, side = view === 'side', back = view === 'back'
    const plum = hex('#4a3050'), night = hex('#2a1c33'), sheen = hex('#8a6496'), mauve = hex('#8f6f78'), rim = hex('#c6a4a6'), pale = hex('#f2dfe0'), blush = hex('#c9a3b0'), dark = hex('#2b1a22'), brown = hex('#5a3a38'), silver = hex('#efe4d2'), tan = hex('#b08a7c'), shade = hex('#7c5a58'), lip = hex('#a04a58')
    const folds = (x0: number, t = 1): Fill => (x, y) => { const k = (Math.round(x - (x - x0) * (y - 40) * 0.008) + 90) % 8; return lit(k < 2 ? night : k === 5 ? sheen : plum, t) }
    const coat = (x0: number): Fill => (x, y) => { const k = (Math.round(x - (x - x0) * (y - 30) * 0.006) + 91) % 9; return k < 2 ? hex('#1c1424') : k === 6 ? hex('#5d4a72') : hex('#37284a') }
    const swirl = (q: Pixels, x: number, y: number, e: number) => { for (const [u, v] of [[0, 0], [1, 1], [2, 1], [3, 0], [3, -1], [1, 3], [2, 4], [4, 3], [0, 5]]) q.rect(x + e * u, y + v, 1, 1, sheen) }
    /** The man: where his middle is, and which way he looks (0 to us, 1 to the right, -1 away). */
    const keeper = (x: number, look: number) => {
      const y = 24 + d, n = look > 0
      for (const e of [-1, 1]) before(p, q => q.rect(x + e * (n ? 3 : 7) + (n ? e * s * 2 : 0) - 4, foot - 5 - (e * s > 0 ? 2 : 0), n ? 10 : 8, 5, night))
      before(p, q => q.poly([[x - (n ? 9 : 14), y + 3], [x + (n ? 8 : 14), y + 3], [x + (n ? 10 : 18), y + 14], [x + (n ? 11 : 16) + s, foot - 3], [x + 2, foot - 2], [x - (n ? 12 : 16) + s, foot - 3], [x - (n ? 11 : 18), y + 14]], coat(x)))
      if (!look) { before(p, q => { q.poly([[x - 1, y + 5], [x + 4, y + 11], [x - 1, y + 17], [x - 6, y + 11]], sheen); q.poly([[x - 1, y + 8], [x + 1.5, y + 11], [x - 1, y + 14], [x - 3.5, y + 11]], night) }); p.line(x - 1, y + 18, x - 1 + s, foot - 4, night) }
      for (const e of n ? [1] : [-1, 1]) before(p, q => { const a = n ? x - 1 + s * 2 : x + e * 15; q.poly([[a - 4, y + 7], [a + 4, y + 7], [a + 5, y + 26 - e * s], [a - 5, y + 26 - e * s]], slab(hex('#3f2e55'), a - 5, 10)); q.rect(a - 5, y + 24 - e * s, 10, 3, sheen); q.rect(a - 3, y + 27 - e * s, 6, 5, tan); q.rect(a + 1, y + 27 - e * s, 2, 5, shade); if (n || e > 0) swirl(q, a - 2, y + 11, 1) })
      before(p, q => { if (look >= 0) q.ellipse(x + (n ? 1 : 0), y - 1, 9, 6, hex('#120c18')); q.ellipse(x + (n ? 1 : 0), y - 9, n ? 7.5 : 7, 9.5, look < 0 ? dark : (u) => (u > x + 3 && !n ? shade : n && u < x - 2 ? shade : tan))
        q.poly([[x - 4, y - 15], [x - 5, y - 20], [x - 2, y - 18], [x - 1, y - 22], [x + 1, y - 18], [x + 4, y - 21], [x + 4, y - 15]], dark); if (n) { q.rect(x - 6, y - 16, 5, 7, dark); q.rect(x - 2, y - 9, 3, 4, shade); q.rect(x + 7, y - 8, 3, 3, tan); q.rect(x + 4, y - 10, 3, 1, INK); q.rect(x + 3, y - 12, 6, 2, shade); q.rect(x + 6, y - 9, 1, 1, WHITE); q.rect(x + 5, y - 3, 4, 1, hex('#4a2a30')); for (const u of [2, 5]) q.rect(x + u, y - 16, 1, 3, INK) }
        if (!look) { q.rect(x - 8, y - 10, 2, 5, tan); q.rect(x + 6, y - 10, 2, 5, shade); q.rect(x - 6, y - 11, 5, 2, shade); q.rect(x + 1, y - 11, 5, 2, hex('#5f4244')); for (const u of [-5, 2]) { q.rect(x + u, y - 9, 3, 1, INK); if (step !== 2) { q.rect(x + u, y - 8, 3, 1, hex('#e8dcd8')); q.rect(x + u + (step === 3 ? 0 : 1), y - 8, 1, 1, INK) } } q.rect(x - 1, y - 9, 2, 5, lit(tan, 1.15)); q.rect(x - 1, y - 5, 3, 1, shade); q.rect(x - 3, y - 3, 6, 1, hex('#4a2a30')); q.rect(x - 4, y - 2, 1, 1, hex('#4a2a30')); q.rect(x + 3, y - 2, 1, 1, hex('#4a2a30')); for (const u of [-5, -2, 1, 4]) q.rect(x + u, y - 15, 1, 3, INK); q.rect(x - 5, y - 14, 10, 1, hex('#8a4a48')) }
      })
      before(p, q => q.poly(n ? [[x - 8, y - 8], [x - 4, y - 2], [x + 5, y], [x + 10, y - 2], [x + 9, y + 7], [x - 9, y + 7]] : look < 0 ? [[x - 11, y - 9], [x, y - 12], [x + 11, y - 9], [x + 10, y + 6], [x - 10, y + 6]] : [[x - 11, y - 9], [x - 7, y - 3], [x, y + 1], [x + 7, y - 3], [x + 11, y - 9], [x + 10, y + 6], [x - 10, y + 6]], (u, v) => ((Math.round(v) + Math.round(Math.abs(u - x) * 0.5)) % 5 === 0 ? night : hex('#4a3a5e'))))
    }
    const teysa = (x: number, look: number) => {
      const y = 39 + d, n = look > 0, glance = step === 3 ? 0 : 1
      for (const e of [-1, 1]) before(p, q => q.rect(x + e * 3 + (n ? e * s * 2 : 0) - 2, foot - 2 - (e * s > 0 ? 1 : 0), 5, 3, night))
      // The collar stands up behind her head, and the cloak falls from it.
      if (look >= 0) before(p, q => q.poly(n ? [[x + 2, y + 4], [x - 2, y - 6], [x - 12, y - 23], [x - 15, y - 16], [x - 11, y - 3], [x - 7, y + 5]] : [[x - 5, y + 4], [x - 12, y - 4], [x - 15, y - 14], [x - 14, y - 26], [x - 7, y - 16], [x + 7, y - 16], [x + 14, y - 26], [x + 15, y - 14], [x + 12, y - 4], [x + 5, y + 4]], (u, v) => ((Math.round(u) + Math.round(v * 0.4) + 90) % 4 === 0 ? night : Math.abs(u + 0.5 - x) > 11 + (v < y - 4 ? 2 : 0) - (v > y - 8 ? 2 : 0) && !n ? mauve : hex('#6b3f55'))))
      before(p, q => q.poly([[x - (n ? 6 : 7), y + 3], [x + (n ? 5 : 7), y + 3], [x + (n ? 5 : 6), y + 13], [x + (n ? 9 : 13) + s, foot], [x, foot + 1], [x - (n ? 12 : 13) + s, foot], [x - (n ? 7 : 6), y + 13]], folds(x)))
      if (n) before(p, q => q.poly([[x - 6, y + 4], [x - 1, y + 6], [x - 5 + s, foot - 2], [x - 14 + s * 2, foot - 1]], slab(hex('#2f2038'), x - 14, 14)))
      const arm = (q: Pixels, a: number, b: number) => { q.poly([[a - 3, y + 5], [a + 3, y + 5], [b + 3, y + 19], [b - 3, y + 19]], ball(hex('#5b3a64'), a, y + 11, 5, 9)); q.line(a - 1, y + 8, b - 1, y + 16, sheen); q.rect(b - 2, y + 19, 4, 4, pale); q.rect(b + 1, y + 19, 1, 4, blush) }
      if (!n) { for (const e of [-1, 1]) before(p, q => arm(q, x + e * 9, x + e * (10 + (e * s > 0 ? 1 : 0)))) } else before(p, q => arm(q, x - 1, x + 1 + s * 2))
      if (look >= 0) before(p, q => { const m = n ? x + 5 : x, my = y + 10, r = n ? 2 : 4; for (let i = 0; i < 12; i++) { const a = (i / 12) * 6.283; if (!n || Math.cos(a) > -0.3) thorn(q, [m + Math.cos(a) * r, my + Math.sin(a) * 4], [m + Math.cos(a) * (r + (n ? 2 : 3.6)), my + Math.sin(a) * 7.6], 2, silver) } q.ellipse(m, my, r + 0.6, 4.6, night); q.ellipse(m, my, n ? 1.3 : 3.2, 3.2, pale) })
      if (look < 0) before(p, q => { q.poly([[x - 9, y + 5], [x + 9, y + 5], [x + 14 + s, foot - 1], [x + s, foot + 1], [x - 14 + s, foot - 1]], folds(x, 0.85)) })
      const plate = (q: Pixels, a: number, e: number, w: number) => q.poly([[a - e * 4, y + 1], [a + e * w * 0.5, y + 1], [a + e * w, y + 6], [a + e * w * 0.9, y + 9], [a + e * 1, y + 8], [a - e * 4, y + 5]], (u, v) => (v > y + 6 || (u - a) * e > w - 2.5 ? rim : (Math.round(u) + Math.round(v)) % 4 === 0 ? brown : mauve))
      if (n) before(p, q => { q.ellipse(x - 1, y + 5, 7, 5, (u, v) => (v > y + 7 ? rim : (Math.round(u) + Math.round(v)) % 4 === 0 ? brown : mauve)) }); else for (const e of [-1, 1]) before(p, q => plate(q, x + e * 6, e, 10))
      if (look < 0) { before(p, q => { q.ellipse(x, y - 9, 8, 9, (u, v) => ((Math.round(u) + 90) % 5 === 0 && v < y - 5 ? brown : dark)) }); before(p, q => q.poly([[x - 6, y + 5], [x - 12, y - 4], [x - 15, y - 14], [x - 14, y - 26], [x - 6, y - 11], [x + 6, y - 11], [x + 14, y - 26], [x + 15, y - 14], [x + 12, y - 4], [x + 6, y + 5]], (u, v) => ((Math.round(u) + Math.round(v * 0.4) + 90) % 4 === 0 ? night : hex('#4f3040')))); return }
      before(p, q => { q.rect(x - 3, y - 2, 6, 5, night) })
      before(p, q => {
        if (n) {
          q.ellipse(x, y - 9, 8, 9, dark); q.poly([[x + 1, y - 15], [x + 6, y - 15], [x + 8, y - 10], [x + 8, y - 8], [x + 10, y - 6], [x + 8, y - 5], [x + 7, y - 1], [x + 3, y + 1], [x, y - 3]], pale); q.rect(x + 4, y - 9, 3, 2, INK); q.rect(x + 5, y - 9, 1, 1, WHITE); q.line(x + 3, y - 11, x + 7, y - 11, dark); q.rect(x + 7, y - 4, 2, 1, lip); q.poly([[x - 2, y - 17], [x + 4, y - 17], [x + 1, y - 9], [x, y - 2], [x - 4, y - 2]], dark); q.line(x - 4, y - 14, x - 3, y - 7, brown)
        } else {
          q.ellipse(x, y - 9, 8.4, 9, dark); q.poly([[x - 1, y - 16], [x + 1, y - 16], [x + 6, y - 11], [x + 6, y - 5], [x + 2, y + 1], [x - 2, y + 1], [x - 6, y - 5], [x - 6, y - 11]], (u, v) => (u >= x + 4 || v > y - 1 ? blush : pale))
          for (const e of [-1, 1]) { const a = e > 0 ? x + 2 : x - 5; q.rect(a, y - 9, 3, 1, INK); q.rect(a, y - 8, 3, 2, WHITE); q.rect(a + 1 + glance, y - 8, 1, 2, INK); q.rect(a + (e > 0 ? 3 : -1), y - 10, 1, 1, INK); q.rect(a + (e > 0 ? 0 : 1), y - 11, 2, 1, dark); q.rect(a + (e > 0 ? 2 : -1), y - 12, 2, 1, dark) }
          q.rect(x, y - 6, 1, 2, blush); q.rect(x - 2, y - 2, 4, 1, lip); q.line(x - 3, y - 17, x - 6, y - 13, brown); q.line(x + 2, y - 17, x + 5, y - 13, brown); q.rect(x - 1, y - 18, 1, 3, brown); q.rect(x - 7, y - 6, 1, 6, dark); q.rect(x + 6, y - 6, 1, 6, dark)
        }
      })
    }
    if (side) { keeper(26, 1); teysa(54, 1) } else if (back) { teysa(56, -1); keeper(28, -1) } else { keeper(53, 0); teysa(27, 0) }
  } },

  /** The cyclops who leads the Gruul, in the middle of a roar: one eye over a mouth full of teeth, all else of his head an orange mane, horns like a bull's, a slab of stone lashed with vines for a club, a horned skull on one shoulder, and a clawed hand held out at you. */
  borborygmos: { w: 100, h: 88, body: 42, paint(p, view, step) {
    const s = legs(step), d = sink(step), foot = 85, side = view === 'side', back = view === 'back', g = d * 2
    const skin = hex('#c99a68'), olive = hex('#8f7a48'), flush = hex('#dc9a78'), mane = hex('#d8662a'), fox = hex('#9c3c18'), flare = hex('#f2a04c'), horn = hex('#e6d7a4'), ridge = hex('#a88f5e'), rock = hex('#d3d1c9'), slate = hex('#9a988f'), vine = hex('#5a4a2c'), pelt = hex('#4a3322'), soot = hex('#2c1d16'), strap = hex('#5d3b22'), mask = hex('#a08a92'), claw = hex('#4a3226'), iron = hex('#8d9080'), moss = hex('#5d6252')
    const flesh = (x0: number, y0: number, rx: number, ry: number, t = 1): Fill => (x, y) => { const k = ((x - x0) / rx) * 0.5 + ((y - y0) / ry) * 0.8; return lit(k < -0.4 ? hex('#e4bc86') : k > 0.38 ? olive : skin, t) }
    /** Hair in locks, each lighter at its edge, all falling away from a point. */
    const locks = (q: Pixels, x: number, y: number, at: [number, number][]) => { at.forEach(([a, r], i) => { const c = Math.cos(a * 0.01745), v = -Math.sin(a * 0.01745), w = (i + step) % 2 ? 1 : -1; q.poly([[x + v * 7, y - c * 7], [x - v * 7, y + c * 7], [x + c * r * 0.8 - v * 2, y + v * r * 0.8 + c * 2], [x + c * r - v * w, y + v * r + c * w], [x + c * r * 0.75 + v * 4, y + v * r * 0.75 - c * 4]], i % 3 === 0 ? fox : mane); q.line(x + c * 6, y + v * 6, x + c * (r - 4), y + v * (r - 4), i % 2 ? flare : fox) }) }
    const tusk = (q: Pixels, at: Pt[], wide: number, t = 1) => curve(at, 10).forEach(([x, y], i, all) => { const r = wide * (1 - (i / all.length) * 0.82); q.ellipse(x, y, r, r, (_, b) => lit(i % 5 === 0 ? ridge : b > y + r * 0.3 ? hex('#c2ad78') : horn, t)) })
    const leg = (q: Pixels, x: number, x1: number, lift: number, t: number, e: number) => { const f = foot - lift; limb(q, [[x, 62 + d], [(x + x1) / 2 + e, 71 + d * 0.5], [x1, f - 5]], 15, flesh(x, 66, 9, 14, t), 9); q.poly([[x1 - 6, f], [x1 - 5, f - 6], [x1 + 4, f - 6], [x1 + 8, f]], lit(skin, t)); for (const u of [-3, 1, 5]) q.rect(x1 + u, f - 2, 2, 2, lit(claw, t)) }
    const kilt = (q: Pixels, x: number, wide: number) => { const at: Pt[] = [[x - wide, 54 + d], [x + wide, 54 + d]]; for (let i = 0; i <= 8; i++) at.push([x + wide + 2 - (i * (wide * 2 + 4)) / 8 + s * (i % 2), (i % 2 ? 74 : 68) + d]); q.poly(at, (a, b) => ((Math.round(a) * 2 + Math.round(b) + 300) % 7 < 2 ? soot : pelt)) }
    const skull = (q: Pixels, x: number, y: number) => { q.ellipse(x, y, 2.6, 2.6, horn); q.rect(x - 1.5, y + 2, 3, 2, horn); q.rect(x - 2, y, 1, 1, INK); q.rect(x + 1, y, 1, 1, INK) }
    const club = (q: Pixels, [hx, hy]: Pt, [tx, ty]: Pt) => {
      const n = Math.hypot(tx - hx, ty - hy), u = (tx - hx) / n, v = (ty - hy) / n, at = (k: number, w: number): Pt => [hx + u * k - v * w, hy + v * k + u * w]
      bar(q, at(-10, 0), at(8, 0), 6, vine); q.poly([at(5, -7), at(4, 5), at(9, 9), at(n - 3, 10), at(n, 6), at(n + 1, -5), at(n - 4, -9), at(9, -9)], (x, y) => { const w = -(x - hx) * v + (y - hy) * u; return (Math.round(x) * 5 + Math.round(y) * 3 + 300) % 17 === 0 ? slate : w * (u > 0 ? 1 : -1) > 4 ? slate : rock })
      for (const k of [12, 19, 26]) if (k < n) { bar(q, at(k, -9.5), at(k + 4, 9.5), 2.4, vine); q.line(...at(k, -8), ...at(k + 2, 2), hex('#86754a')) } bar(q, at(10, 8), at(n - 5, -8), 2, vine)
    }
    const fist = (q: Pixels, x: number, y: number) => { q.ellipse(x, y, 6, 5.5, flesh(x, y, 6, 6)); for (const u of [-3, 0, 3]) q.line(x - 4, y + u, x + 3, y + u + 1, olive) }
    const bracer = (q: Pixels, a: Pt, b: Pt, wide: number) => { bar(q, a, b, wide, (x, y) => ((Math.round(x) + Math.round(y)) % 4 === 0 ? moss : (Math.round(x) - Math.round(y) + 200) % 7 === 0 ? hex('#8a5a78') : iron)) }
    /** The helm of a skull upon his shoulder, its one great horn curling over. */
    const pauldron = (q: Pixels, x: number, y: number, e: number) => { q.ellipse(x, y, 10, 7.5, ball(iron, x, y, 10, 7)); q.rect(x - e * 5 - 1.5, y - 3, 4, 4, INK); q.rect(x + e * 1 - 1.5, y - 3, 4, 4, INK); q.rect(x - 6, y + 3, 11, 2, moss); tusk(q, [[x + e * 7, y - 5], [x + e * 12, y - 10], [x + e * 17, y - 4], [x + e * 14, y + 4]], 3.4, 0.82) }
    if (side) {
      const cx = 44, hx = 62, hy = 27 + d
      // The arm with the bracer, beyond, held out; then the legs.
      before(p, q => { const k = s * 2; limb(q, [[cx + 8, 42 + d], [cx + 20, 54 + k], [cx + 34, 50 + k]], 12, flesh(cx + 20, 46, 20, 12, 0.82), 8); bracer(q, [cx + 22, 53.5 + k], [cx + 30, 51 + k], 11); q.ellipse(cx + 38, 50 + k, 6, 5, flesh(cx + 38, 49, 6, 5, 0.95)); for (const [u, v] of [[0, -3], [1, 0], [0, 3]]) { bar(q, [cx + 41, 50 + k + v], [cx + 48 + u, 50 + k + v * 1.3], 3, skin); thorn(q, [cx + 48 + u, 50 + k + v * 1.3], [cx + 52 + u, 52 + k + v * 1.3], 2.4, claw) } })
      before(p, q => pauldron(q, cx + 7, 35 + d, 1))
      before(p, q => leg(q, cx + 4, cx + 5 - s * 7, s < 0 ? 3 : 0, 0.74, 2)); before(p, q => leg(q, cx - 2, cx - 2 + s * 7, s > 0 ? 3 : 0, 1, 2))
      before(p, q => { q.poly([[cx - 12, 36 + d], [cx, 29 + d], [cx + 13, 34 + d], [cx + 17, 46 + d], [cx + 12, 60 + d], [cx - 9, 60 + d], [cx - 15, 48 + d]], flesh(cx, 44 + d, 15, 16)); q.poly([[cx - 15, 49 + d], [cx + 16, 48 + d], [cx + 15, 52 + d], [cx - 14, 53 + d]], strap); q.rect(cx + 8, 49 + d, 4, 3, horn) })
      before(p, q => kilt(q, cx, 14)); before(p, q => { for (const u of [-6, 0, 6]) skull(q, cx + u, 60 + d + (u ? 0 : 1)) })
      before(p, q => tusk(q, [[hx - 2, hy - 9], [hx + 2, hy - 17], [hx + 9, hy - 20], [hx + 15, hy - 19]], 4.4, 0.78))
      before(p, q => locks(q, hx - 3, hy, [[300, 21], [275, 26], [252, 29], [230, 28], [210, 26], [190, 24], [170, 22], [150, 21], [130, 19], [110, 18], [90, 16], [70, 14]]))
      before(p, q => { q.poly([[hx + 2, hy + 2], [hx + 16, hy - 1], [hx + 15, hy + 12 + g], [hx + 4, hy + 12 + g]], hex('#571a1e')); q.ellipse(hx + 9, hy + 10 + g, 4.5, 2.5, hex('#b8484c')); q.poly([[hx, hy + 7], [hx + 4, hy + 11 + g], [hx + 15, hy + 9 + g], [hx + 16, hy + 13 + g], [hx + 9, hy + 17 + g], [hx, hy + 14 + g]], mask); for (const [u, l] of [[6, 3], [10, 3], [14, 6]]) thorn(q, [hx + u, hy + 11 + g], [hx + u, hy + 11 + g - l], 2.6, WHITE) })
      before(p, q => { q.poly([[hx - 1, hy - 10], [hx + 7, hy - 13], [hx + 13, hy - 9], [hx + 14, hy - 5], [hx + 19, hy - 3], [hx + 19, hy + 2], [hx + 14, hy + 4], [hx + 4, hy + 4], [hx - 1, hy + 6]], (x, y) => (y < hy - 8 ? flush : x < hx + 3 ? hex('#7c6872') : mask)); q.ellipse(hx + 10.5, hy - 5.5, 3.6, 3, WHITE); q.rect(hx + 11, hy - 7, 2, 3, hex('#3f7f9c')); q.rect(hx + 12, hy - 6, 1, 1, INK); q.line(hx + 5, hy - 9, hx + 14, hy - 8, INK); q.rect(hx + 17, hy - 1, 2, 2, INK); for (const [u, l] of [[7, 4], [11, 3], [16, 6]]) thorn(q, [hx + u, hy + 3], [hx + u, hy + 3 + l], 2.6, WHITE) })
      before(p, q => locks(q, hx + 2, hy + 17 + g, [[340, 11], [312, 15], [286, 18], [260, 18], [235, 17], [210, 15]])); before(p, q => tusk(q, [[hx - 2, hy - 7], [hx - 9, hy - 13], [hx - 9, hy - 20], [hx - 3, hy - 24]], 5))
      // The near arm, and the club upright beside it, over his shoulder.
      const hand: Pt = [cx - 10 - s * 3, 62 + s]
      before(p, q => club(q, hand, [cx - 22 - s * 3, 29 + s * 2])); before(p, q => { limb(q, [[cx - 4, 41 + d], [cx - 7 - s * 2, 53], hand], 14, flesh(cx - 6, 48, 9, 14), 9); fist(q, ...hand) }); return
    }
    const cx = 50, e = back ? -1 : 1, X = (u: number) => cx + e * u, hy = 30 + d
    for (const u of [-1, 1]) before(p, q => leg(q, X(u * 9), X(u * 12), u * s > 0 ? 3 : 0, u * e > 0 ? 0.84 : 1, 0))
    const clubArm = () => { const h: Pt = [X(-27), 64 - s * 2]; if (back) before(p, q => club(q, h, [X(-32), 30 - s * 2])); else before(p, q => limb(q, [[X(-17), 42 + d], [X(-29), 53 - s], h], 15, flesh(X(-24), 48, 12, 14), 9)); if (back) before(p, q => limb(q, [[X(-17), 42 + d], [X(-29), 53 - s], h], 15, flesh(X(-24), 48, 12, 14), 9)); else before(p, q => club(q, h, [X(-21), 30 - s * 2])); before(p, q => fist(q, ...h)) }
    const openArm = () => { const k = s * 2, h: Pt = [X(35), 63 + k]; before(p, q => { limb(q, [[X(17), 43 + d], [X(31), 50 + k * 0.5], h], 15, flesh(X(24), 46, 12, 14, 0.96), 9); bracer(q, [X(31.5), 52 + k * 0.7], [X(34), 59 + k], 13) }); before(p, q => { q.ellipse(h[0], h[1] + 1, 7, 6, flesh(h[0], h[1], 7, 6)); for (const [u, v] of [[-7, 5], [-2, 8], [3, 8], [8, 4]]) { const a: Pt = [h[0] + e * u, h[1] + v + 1]; bar(q, [h[0] + e * u * 0.5, h[1] + 2], a, 3.6, skin); thorn(q, a, [a[0] + e * (u > 4 ? 1 : 0), a[1] + 5], 2.8, claw) } }) }
    if (back) { openArm() }
    before(p, q => { q.poly([[cx - 19, 40 + d], [cx - 10, 33 + d], [cx + 10, 33 + d], [cx + 19, 40 + d], [cx + 17, 51 + d], [cx + 15, 62 + d], [cx - 15, 62 + d], [cx - 17, 51 + d]], flesh(cx, 46 + d, 19, 17)); if (!back) { q.line(cx - 1, 46 + d, cx - 1, 61 + d, olive); for (const v of [57, 61]) q.line(cx - 7, v + d, cx + 6, v + d, olive) } else q.line(cx, 42 + d, cx, 60 + d, olive); q.poly([[cx - 17, 51 + d], [cx + 17, 51 + d], [cx + 17, 54 + d], [cx - 17, 54 + d]], strap); if (!back) { q.rect(cx - 3, 50 + d, 6, 5, horn); q.rect(cx - 1, 51 + d, 2, 3, strap) } })
    before(p, q => { q.poly([[cx - 16, 61 + d], [cx + 16, 61 + d], [cx + 16, 64 + d], [cx - 16, 64 + d]], strap); const at: Pt[] = [[cx - 16, 63 + d], [cx + 16, 63 + d]]; for (let i = 0; i <= 10; i++) at.push([cx + 18 - i * 3.6 + s * (i % 2), (i % 2 ? 79 : 74) + d * 0.5 - Math.abs(i - 5) * 0.6]); q.poly(at, (a, b) => ((Math.round(a) * 2 + Math.round(b) + 300) % 7 < 2 ? soot : pelt)) })
    if (!back) before(p, q => { for (const [u, v] of [[-13, 67], [-7, 69], [-1, 67]]) skull(q, cx + u, v + d) })
    if (!back) openArm(); else clubArm()
    before(p, q => pauldron(q, X(25), 39 + d, e))
    for (const u of [-1, 1]) before(p, q => tusk(q, u * e < 0 ? [[cx + u * 8, hy - 8], [cx + u * 19, hy - 11], [cx + u * 25, hy - 18], [cx + u * 23, hy - 26]] : [[cx + u * 8, hy - 8], [cx + u * 18, hy - 9], [cx + u * 26, hy - 14], [cx + u * 27, hy - 23]], 5.4))
    before(p, q => locks(q, cx, hy, [[270, 27], [248, 27], [292, 27], [228, 26], [312, 26], [208, 24], [332, 24], [190, 23], [350, 23], [172, 22], [8, 22], [152, 20], [28, 20], [132, 19], [48, 19], [112, 18], [68, 18], [90, 18]]))
    if (back) { locks(p, cx, hy - 3, [[250, 24], [290, 24], [225, 20], [315, 20], [200, 17], [340, 17], [270, 22], [160, 14], [20, 14], [90, 10]]); return }
    before(p, q => {
      q.poly([[cx - 8, hy - 11], [cx + 8, hy - 11], [cx + 12, hy - 4], [cx + 11, hy + 4], [cx + 10, hy + 13 + g], [cx + 5, hy + 17 + g], [cx - 5, hy + 17 + g], [cx - 10, hy + 13 + g], [cx - 11, hy + 4], [cx - 12, hy - 4]], (x, y) => (y < hy - 8 ? flush : x > cx + 7 ? hex('#7c6872') : mask))
      q.ellipse(cx, hy + 8.5 + g / 2, 8.5, 6.5 + g / 2, hex('#571a1e')); q.ellipse(cx, hy + 12 + g, 5, 2.6, hex('#b8484c'))
      for (const [u, l] of [[-6.5, 7], [-3, 3], [0, 3], [3, 3], [6.5, 7]]) thorn(q, [cx + u, hy + 2], [cx + u, hy + 3 + l], 3, WHITE); for (const [u, l] of [[-5.5, 6], [-2, 3], [2, 3], [5.5, 6]]) thorn(q, [cx + u, hy + 15 + g], [cx + u, hy + 15 + g - l], 2.8, WHITE)
      q.poly([[cx - 2, hy - 3], [cx + 2, hy - 3], [cx + 7, hy + 1], [cx + 5, hy + 4], [cx - 5, hy + 4], [cx - 7, hy + 1]], lit(mask, 1.16)); q.rect(cx - 4, hy + 2, 2, 2, INK); q.rect(cx + 2, hy + 2, 2, 2, INK)
      // The one eye.
      q.ellipse(cx, hy - 6, 6, 4, INK); q.ellipse(cx, hy - 5.5, 5, 3.2, WHITE); q.rect(cx - 2, hy - 8, 4, 5, hex('#3f7f9c')); q.rect(cx - 1, hy - 7, 2, 3, INK); q.rect(cx - 2, hy - 8, 1, 1, WHITE); q.line(cx - 8, hy - 11, cx - 1, hy - 9, fox, 1); q.line(cx + 7, hy - 11, cx, hy - 9, fox, 1)
    })
    before(p, q => { for (const [u, l] of [[-9, 10], [8, 9], [-5, 14], [4, 13], [-1, 17]]) { const y = hy + 17 + g - Math.abs(u) * 0.45, w = (u + 9 + step) % 2 ? 1 : -1; q.poly([[cx + u - 3, y], [cx + u + 4, y], [cx + u + 3, y + l * 0.6], [cx + u + w * 2, y + l], [cx + u - 2, y + l * 0.6]], u % 4 === 0 ? fox : mane); q.line(cx + u, y + 1, cx + u + w, y + l - 4, flare) } })
    clubArm()
  } },

  /** Two things that should never have been mixed: a wave of blue and violet gel that has curled itself into a head, with one cold bright eye in profile, blobs for hands, tails that stream away in drops, and lightning that runs all over it and finds the ground. */
  gelectrode: { w: 92, h: 72, body: 42, flies: true, glow: 0.35, paint(p, view, step) {
    const t = step * 1.5708, back = view === 'back', wave = (k: number) => Math.sin(t + k) * 2
    const deep = hex('#26246e'), blue = hex('#3f4fc4'), lilac = hex('#b7a0f6'), purple = hex('#6d4bd0'), teal = hex('#3fb6d6'), ice = hex('#a6f2f4'), night = hex('#171440'), sea = hex('#2f8fc0')
    /** Gel: a pale rim of light above, blue within, and a dark belly. */
    const gel = (q: Pixels, at: Pt[], wide: number, end: number, cold = false) => {
      const c = curve(at, 9), r = (i: number) => wide + ((end - wide) * i) / c.length
      c.forEach(([x, y], i) => q.ellipse(x, y, r(i), r(i), lilac)); c.forEach(([x, y], i) => q.ellipse(x + 0.5, y + 0.9, r(i) - 0.9, r(i) - 0.9, cold ? hex('#3c6fd0') : purple)); c.forEach(([x, y], i) => { const k = r(i); if (k > 2) q.ellipse(x + 0.2, y + 0.4, k - 1.7, k - 1.7, cold ? sea : blue) }); c.forEach(([x, y], i) => { const k = r(i); if (k > 3) q.ellipse(x + k * 0.16, y + k * 0.42, k * 0.5, k * 0.36, cold ? hex('#1d4a8a') : deep) })
      c.forEach(([x, y], i) => { const k = r(i); if (k > 2.4 && i % 9 < 6) q.rect(x - k * 0.35, y - k * 0.45, k > 4 ? 2 : 1, 1, i % 9 < 3 ? ice : teal) })
    }
    const drop = (q: Pixels, x: number, y: number, r: number) => { q.ellipse(x, y, r, r * 0.9, lilac); q.ellipse(x + 0.4, y + 0.5, r - 0.8, r * 0.9 - 0.8, blue); q.rect(x - r * 0.4, y - r * 0.4, 1, 1, ice) }
    const eye = (q: Pixels, x: number, y: number, rx: number, ry: number) => { q.ellipse(x, y, rx + 1.4, ry + 1.4, night); q.ellipse(x, y, rx, ry, teal); q.ellipse(x + 0.3, y, rx * 0.7, ry * 0.7, ice); q.ellipse(x + 0.5, y, rx * 0.35, ry * 0.4, WHITE) }
    if (view === 'side') {
      for (const [a, k] of [[[[40, 24], [26, 12 + wave(0)], [14, 14 + wave(1)], [5, 8 + wave(2)]], 5.5], [[[38, 32], [24, 26 + wave(2)], [14, 30 + wave(3)], [6, 25 + wave(4)]], 6], [[[38, 40], [24, 42 + wave(4)], [13, 39 + wave(5)], [7, 44 + wave(6)]], 6], [[[40, 46], [30, 56 + wave(1)], [18, 56 + wave(2)], [12, 62 + wave(3)]], 5.5], [[[46, 48], [42, 58 + wave(3)], [34, 64 + wave(4) * 0.6], [30, 67]], 5], [[[52, 48], [54, 58 + wave(5)], [48, 64], [50, 68]], 4.6]] as [Pt[], number][]) before(p, q => gel(q, a, k, 1.6, k === 6 || k < 5))
      before(p, q => gel(q, [[40, 24], [42, 34], [46, 44], [50, 48]], 10, 9))
      // The head: a wave about to break.
      const n = wave(0) * 0.5
      before(p, q => {
        q.ellipse(55, 29 + n, 15, 13, purple); q.ellipse(56, 30 + n, 13, 11, blue); gel(q, [[44, 42], [40, 30], [43, 18 + n], [54, 11 + n], [67, 15 + n], [74, 25 + n], [72, 34 + n], [66, 39 + n], [68, 44 + n]], 9, 2.6)
        // The curl of its cheek, which winds in upon itself.
        gel(q, [[62, 41 + n], [52, 42 + n], [46, 35 + n], [47, 26 + n], [54, 23 + n], [59, 28 + n], [56, 33 + n], [53, 31 + n]], 3.4, 1.5, true)
      })
      before(p, q => gel(q, [[36, 24], [42, 10 + n], [53, 6 + n], [64, 7 + n], [70, 11 + n]], 4.2, 1.4, true)); before(p, q => gel(q, [[38, 30], [30, 20 + n], [24, 12 + n], [27, 6 + n], [33, 7 + n]], 4, 1.4))
      eye(p, 69, 23 + n, 5, 4.4); p.poly([[61, 15 + n], [76, 20 + n], [76, 22 + n], [62, 19 + n]], deep); p.line(62, 15 + n, 75, 20 + n, lilac, 1); p.rect(70, 35 + n, 4, 1, night); p.rect(71, 36 + n, 2, 1, teal)
      const k = wave(3); before(p, q => { gel(q, [[46, 44], [56, 51 + k], [66, 51 + k], [72, 50 + k]], 6.5, 7.5, true); for (const [u, v] of [[9, -5], [11, 1], [7, 7]]) gel(q, [[70, 49 + k], [70 + u * 0.6, 49 + k + v], [70 + u, 49 + k + v * 1.4 + 2]], 4.4, 3.2, true) })
      for (const [x, y, r] of [[6, 18, 2.4], [14, 48, 2], [22, 20, 1.8], [58, 60, 2.6], [82, 34, 2], [24, 64, 2]]) before(p, q => drop(q, x + wave(x) * 0.5, y + wave(y) * 0.8, r)); return
    }
    const cx = 46, n = wave(0) * 0.5, e = back ? -1 : 1, X = (u: number) => cx + e * u
    const tails = () => { for (const [a, k] of [[[[X(-8), 42], [X(-22), 34 + wave(1)], [X(-29), 24 + wave(2)], [X(-39), 21 + wave(3)]], 5.5], [[[X(8), 42], [X(22), 32 + wave(3)], [X(30), 28 + wave(4)], [X(38), 17 + wave(5)]], 5]] as [Pt[], number][]) before(p, q => gel(q, a, k, 1.5, k === 5)) }
    const foot = () => { for (const u of [-16, 16, -6, 6]) before(p, q => gel(q, [[cx + u * 0.5, 47], [cx + u * 0.9, 56 + wave(u) * 0.5], [cx + u * 1.2 + wave(u + 1), 63], [cx + u * 1.5 - wave(u), 68]], 6, 1.8, u % 16 === 0)) }
    // One hand hangs back and the other is thrust out, as if at a switch.
    const hands = () => { for (const u of [1, -1]) before(p, q => { const k = wave(u * 2), y = u > 0 ? 50 : 45, x = u > 0 ? 24 : 27, w = u > 0 ? 5.5 : 7.5; gel(q, [[X(u * 13), 44], [X(u * 20), y + 2 + k], [X(u * x), y + k]], w - 1, w, true); for (const [a, b] of [[8, -5], [10, 1], [4, 7]]) gel(q, [[X(u * x), y + k], [X(u * (x + a * 0.6)), y + k + b], [X(u * (x + a)), y + 1 + k + b * 1.4]], w * 0.58, w * 0.4, true) }) }
    if (back) { hands(); foot() } else { tails(); foot() }
    before(p, q => gel(q, [[cx, 30], [cx + wave(1) * 0.5, 40], [cx, 48]], 12, 10))
    if (back) tails()
    // The same wave, come straight at you: it breaks over one eye.
    before(p, q => { q.ellipse(cx, 27 + n, 18, 15, lilac); q.ellipse(cx + 0.5, 28 + n, 16.5, 13.8, purple); q.ellipse(cx, 27.6 + n, 15, 12.6, blue); q.ellipse(cx + 1, 34 + n, 11, 6, deep); q.poly([[cx - 6, 36 + n], [cx + 8, 36 + n], [cx + 5, 46 + n], [cx, 49 + n], [cx - 3, 44 + n]], blue); q.line(cx - 4, 40 + n, cx, 48 + n, lilac); q.line(cx, 48 + n, cx + 5, 46 + n, purple) })
    if (back) { before(p, q => { gel(q, [[cx - 8, 34 + n], [cx - 10, 24 + n], [cx, 18 + n], [cx + 8, 24 + n], [cx + 4, 31 + n], [cx - 2, 28 + n]], 4, 2, true) }) } else {
      eye(p, cx - 7.5, 27 + n, 4.4, 3.8); eye(p, cx + 8, 28 + n, 3.4, 2.8); for (const u of [-1, 1]) p.line(cx + u * 2 - 0.5, 27 + n, cx + u * 13 - 0.5, 22 + n, night, 1); p.ellipse(cx + 1, 37 + n, 2.6, 1.6 + (step % 2), night); p.ellipse(cx + 1, 37.4 + n, 1.4, 0.8 + (step % 2) * 0.6, ice)
    }
    before(p, q => gel(q, [[X(17), 29 + n], [X(17), 17 + n], [X(7), 11 + n], [X(-7), 12 + n], [X(-17), 18 + n], [X(-21), 27 + n], [X(-25), 27 + n]], 7.5, 1.6)); before(p, q => gel(q, [[X(17), 24 + n], [X(20), 12 + n], [X(13), 6 + n], [X(4), 7 + n]], 4, 1.4, true)); before(p, q => gel(q, [[X(-5), 12 + n], [X(-12), 6 + n], [X(-19), 7 + n], [X(-22), 11 + n]], 3.4, 1.4, true))
    if (!back) hands()
    for (const [x, y, r] of [[-34, 34, 2.4], [-26, 14, 2], [30, 12, 2.4], [36, 38, 2], [-20, 64, 2.2], [22, 66, 1.8]]) before(p, q => drop(q, X(x) + wave(x) * 0.5, y + wave(y) * 0.8, r))
  }, spark(p, view, step) {
    const k = step % 4, bolt = (at: Pt[]) => at.forEach((b, i) => { if (!i) return; const a = at[i - 1]; p.line(a[0], a[1], b[0], b[1], hex('#c9b4ff'), 2); p.line(a[0], a[1], b[0], b[1], WHITE) })
    const j = (x: number, y: number, i: number): Pt => [x + [0, 2, -2, 1][(k + i) % 4], y + [1, -1, 0, 2][(k + i * 3) % 4]], e = view === 'back' ? -1 : 1, X = (u: number) => 46 + e * u
    for (const [u, y, l] of [[-10, 8, 4], [-2, 5, 4], [6, 4, 3], [12, 6, 4]]) { const x = (view === 'side' ? 56 + u : X(u)) + (k + u) % 2, h = l + (k + u + 12) % 3 - 1; p.line(x, y, x - 2, y - h, hex('#a48cf0')) }
    if (view === 'side') { bolt([j(64, 41, 0), j(68, 45, 1), j(74, 42, 2), j(80, 50, 3), j(84, 48, 1)]); if (k % 2) bolt([j(46, 46, 0), j(42, 52, 1), j(47, 57, 2), j(41, 62, 3), [44, 69]]); else bolt([j(66, 54, 0), j(63, 59, 1), j(69, 62, 2), [66, 69]]); bolt(k < 2 ? [j(30, 26, 1), j(24, 31, 2), j(20, 28, 3), j(14, 34, 0)] : [j(32, 16, 1), j(26, 13, 2), j(22, 17, 3), j(13, 10, 0)]); return }
    bolt([j(X(-26), 44, 0), j(X(-32), 39, 1), j(X(-35), 45, 2), j(X(-40), 42, 3)]); bolt(k % 2 ? [j(X(26), 46, 0), j(X(31), 52, 1), j(X(27), 57, 2), [X(31), 69]] : [j(X(-24), 48, 1), j(X(-27), 55, 2), j(X(-22), 60, 0), [X(-26), 69]]); bolt(k < 2 ? [j(X(16), 12, 0), j(X(22), 8, 1), j(X(25), 13, 2), j(X(33), 8, 3)] : [j(X(12), 32, 0), j(X(17), 27, 1), j(X(14), 21, 2), j(X(20), 16, 3)])
  } },

  /** A camel spider as big as a market stall: dust-green, all arched legs with their knees over its back, two small red eyes close together, and under them a pair of swollen jaws like fists with white fangs; one of its feelers is always up, feeling for you. */
  giantSolifuge: { w: 112, h: 68, body: 42, paint(p, view, step) {
    const s = legs(step), d = sink(step), foot = 66, back = view === 'back'
    const shell = hex('#a99c60'), pale = hex('#ded09a'), moss = hex('#6d6339'), dark = hex('#38331f'), black = hex('#1e1c16'), fang = hex('#f4f0dc'), red = hex('#ff3b30')
    const tone = (t: number) => (x0: number, y0: number, rx: number, ry: number): Fill => (x, y) => { const k = ((x - x0) / rx) * 0.4 + ((y - y0) / ry) * 0.85; return lit(k < -0.5 ? pale : k > 0.3 ? moss : shell, t) }
    /** A leg: hip, knee, ankle, foot; lit along its top, with hairs beneath. */
    const leg = (q: Pixels, at: Pt[], wide: number, t: number) => { at.forEach((b, i) => { if (!i) return; const a = at[i - 1], w = (k: number) => wide * (1 - (k / at.length) * 0.75); q.ellipse(a[0], a[1], w(i - 1) / 2 + 0.6, w(i - 1) / 2 + 0.6, lit(shell, t)); bar(q, a, b, w(i - 1), lit(moss, t), w(i)); bar(q, [a[0], a[1] - w(i - 1) * 0.22], [b[0], b[1] - w(i) * 0.22], w(i - 1) * 0.55, lit(i % 2 ? shell : pale, t), w(i) * 0.5); for (const k of [0.3, 0.6]) { const x = a[0] + (b[0] - a[0]) * k, y = a[1] + (b[1] - a[1]) * k; q.line(x, y, x + (b[0] > a[0] ? -2 : 2), y + w(i) * 0.6 + 2, lit(dark, t)) } }); const f = at[at.length - 1]; q.rect(f[0] - 1, f[1] - 2, 2, 3, lit(dark, t)) }
    /** A feeler, which ends in a pad and not in a claw. */
    const feeler = (q: Pixels, at: Pt[], t: number) => { limb(q, at, 6.5, tone(t)(at[1][0], at[1][1], 7, 9), 5); const [x, y] = at[at.length - 1]; q.ellipse(x, y, 4.6, 5.6, tone(t)(x, y, 4.6, 5.6)) }
    const jaw = (q: Pixels, x: number, y: number, rx: number, ry: number, t: number) => { q.ellipse(x, y, rx, ry, tone(t)(x, y, rx, ry)); for (const u of [-0.45, 0, 0.45]) q.line(x + rx * u, y - ry * 0.5, x + rx * u * 1.2, y + ry * 0.5, lit(moss, t)) }
    if (view === 'side') {
      const cx = 50, y = 42 + d, lift = (k: number) => (k > 0 ? 4 : 0)
      const walk = (t: number, o: number, far: number, which: number[]) => { for (const i of which) { const [a, k, f, c, top] = [[-10, -27, -42, 1, 8], [-3, -11, -19, -1, 15], [6, 10, 15, 1, 17], [13, 28, 49, -1, 10]][i], m = c * s * o, z = m * 3; before(p, q => leg(q, [[cx + a, y - 2], [cx + k + z * 0.6, top + d + far], [cx + (k + f) * 0.52 + z, 38 - lift(m)], [cx + f + z, foot - lift(m)]], i % 3 ? 6.5 : 8, t)) } }
      walk(0.66, -1, 5, [0, 1, 2, 3])
      before(p, q => { const t = tone(0.9); q.ellipse(cx - 15, y - 1, 18, 10.5, t(cx - 15, y - 1, 18, 10.5)); for (let i = 0; i < 6; i++) { const x = cx - 30 + i * 6; q.line(x, y - 8 + Math.abs(i - 3), x - 1, y + 7 - Math.abs(i - 3), moss) } for (let i = 0; i < 9; i++) q.poly([[cx - 30 + i * 4, y + 6], [cx - 27 + i * 4, y + 6], [cx - 29 + i * 4 + s, y + 13 + (i % 2) * 2]], black) })
      before(p, q => { q.ellipse(cx + 8, y - 4, 13, 10, tone(1)(cx + 8, y - 4, 13, 10)); for (const u of [0, 6]) q.line(cx + u, y - 12, cx + u - 1, y + 3, moss); for (let i = 0; i < 6; i++) q.poly([[cx - 2 + i * 4, y + 4], [cx + 1 + i * 4, y + 4], [cx - 1 + i * 4 + s, y + 12 + (i % 2) * 2]], black) })
      const g = d * 2
      walk(1, 1, 0, [0, 1, 2, 3]); before(p, q => feeler(q, [[cx + 18, y - 6], [cx + 24, y - 18 + s], [cx + 20, y - 29 - s]], 0.8))
      before(p, q => jaw(q, cx + 29, y + 1, 9, 9, 0.72)); before(p, q => { q.poly([[cx + 24, y + 5], [cx + 36, y + 4], [cx + 41, y + 8 + g], [cx + 36, y + 11 + g], [cx + 24, y + 11 + g]], moss); thorn(q, [cx + 38, y + 9 + g], [cx + 40, y + 2 + g], 3.4, fang); thorn(q, [cx + 31, y + 7 + g], [cx + 32, y + 3 + g], 2.4, fang) })
      before(p, q => { jaw(q, cx + 27, y - 3, 11.5, 9.5, 1); q.poly([[cx + 32, y - 9], [cx + 39, y - 4], [cx + 40, y + 2], [cx + 34, y + 3]], shell); thorn(q, [cx + 38, y], [cx + 41, y + 9], 4, fang); thorn(q, [cx + 32, y + 4], [cx + 33, y + 9], 3, fang); q.ellipse(cx + 19, y - 9, 6.5, 5, tone(1)(cx + 19, y - 9, 6, 5)); q.ellipse(cx + 21, y - 11, 2.6, 2.4, black); q.rect(cx + 20, y - 12, 3, 2, red); q.rect(cx + 20, y - 12, 1, 1, hex('#ffc0a8')) })
      before(p, q => feeler(q, [[cx + 15, y + 2], [cx + 19, y + 13], [cx + 28, y + 17 + s]], 1)); return
    }
    const cx = 56, y = 42 + d, e = back ? -1 : 1, X = (u: number) => cx + e * u
    for (const u of [-1, 1]) {
      const t = u * e > 0 ? 0.9 : 1, L = (k: number, c: number) => (u * c * s > 0 ? 4 : 0) * k
      before(p, q => leg(q, [[X(u * 10), y - 4], [X(u * 22), 14 + d + L(0.5, 1)], [X(u * 31), 32 - L(1, 1)], [X(u * 33), foot - 10 - L(1, 1)]], 6, t * 0.66)); before(p, q => leg(q, [[X(u * 12), y - 2], [X(u * 31), 9 + d - L(0.5, -1)], [X(u * 44), 34 - L(1, -1)], [X(u * 51), foot - 4 - L(1, -1)]], 9, t))
      before(p, q => leg(q, [[X(u * 11), y + 2], [X(u * 23), 27 + d], [X(u * 31), 46 - L(1, 1)], [X(u * 36), foot - L(1, 1)]], 7.5, t * 0.9))
    }
    const body = () => before(p, q => { q.ellipse(cx, y - (back ? 1 : 3), back ? 17 : 15, back ? 13 : 12, tone(1)(cx, y - 2, 17, 13)); if (back) for (const v of [-9, -4, 1, 6]) { q.line(cx - 14 + Math.abs(v + 2) * 0.5, y + v + 2, cx, y + v, moss); q.line(cx, y + v, cx + 14 - Math.abs(v + 2) * 0.5, y + v + 2, moss) } for (let i = 0; i < 9; i++) q.poly([[cx - 15 + i * 3.4, y + 6], [cx - 11 + i * 3.4, y + 6], [cx - 13 + i * 3.4 + s, y + 15 + (i % 2) * 3]], black) })
    // One feeler up, as it always is, and one down.
    const up = () => before(p, q => feeler(q, [[X(-10), y - 4], [X(-17), y - 16], [X(-14 - s), 12 + d - s]], back ? 0.8 : 1)), down = () => before(p, q => feeler(q, [[X(11), y + 4], [X(19), y + 10], [X(20), y + 17 + s]], back ? 0.8 : 0.95))
    if (back) { up(); down(); body(); return }
    body(); up(); down()
    const g = d * 1.5
    for (const u of [-1, 1]) before(p, q => { jaw(q, cx + u * (7 + g * 0.6), y + 5, 7.6, 11.5, u > 0 ? 0.92 : 1); thorn(q, [cx + u * (4.5 + g), y + 9], [cx + u * (1.5 + g), y + 20], 4.4, fang); thorn(q, [cx + u * (10 + g), y + 12], [cx + u * (8 + g), y + 20], 3.4, fang) })
    before(p, q => { q.ellipse(cx, y - 8, 10, 6.5, tone(1)(cx, y - 8, 10, 7)); q.ellipse(cx, y - 9, 5.5, 3.4, black); for (const u of [-4, 1]) { q.rect(cx + u, y - 11, 3, 3, red); q.rect(cx + u, y - 11, 1, 1, hex('#ffc0a8')) } })
  } },
} satisfies Record<string, Beast>
