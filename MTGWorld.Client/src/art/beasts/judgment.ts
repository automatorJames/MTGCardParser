import { type Fill, hex, lit, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, INK, legs, orb, sink, slab, WHITE } from './tools.ts'

type Pt = [number, number]

/** A straight piece, so wide at the one end and so wide at the other. */
const bar = (p: Pixels, [x0, y0]: Pt, [x1, y1]: Pt, wide: number, f: Fill, end = wide) => {
  const n = Math.hypot(x1 - x0, y1 - y0) || 1, u = -(y1 - y0) / n / 2, v = (x1 - x0) / n / 2
  p.poly([[x0 + u * wide, y0 + v * wide], [x1 + u * end, y1 + v * end], [x1 - u * end, y1 - v * end], [x0 - u * wide, y0 - v * wide]], f)
}
/** A limb through several joints, round at each. */
const limb = (p: Pixels, at: Pt[], wide: number, f: Fill) => at.forEach((a, i) => { p.ellipse(a[0], a[1], wide / 2, wide / 2, f); if (i) bar(p, at[i - 1], a, wide, f) })
/** Something in front of what is painted already, with a dark edge where the two meet to tell them apart. */
const before = (p: Pixels, draw: (q: Pixels) => void) => {
  const q = new Pixels(p.w, p.h), own = new Pixels(p.w, p.h)
  draw(q); own.data.set(q.data); q.outline()
  for (let y = 0; y < q.h; y++) for (let x = 0; x < q.w; x++) if (own.solid(x, y) || (q.solid(x, y) && p.solid(x, y))) { const k = (y * q.w + x) * 4; p.set(x, y, [q.data[k], q.data[k + 1], q.data[k + 2]]) }
}
/** So far from a point, at an angle: 0 is to the right, a quarter is down. */
const away = ([x, y]: Pt, turn: number, far: number): Pt => [x + Math.cos(turn * Math.PI * 2) * far, y + Math.sin(turn * Math.PI * 2) * far]
/** A thing along the curve that leaves a for c by way of b, from so thick to so thick. */
const along = (p: Pixels, a: Pt, b: Pt, c: Pt, r0: number, r1: number, f: Fill, n = 24) => {
  for (let i = 0; i <= n; i++) { const t = i / n, u = 1 - t, r = r0 + (r1 - r0) * t; p.ellipse(u * u * a[0] + 2 * t * u * b[0] + t * t * c[0], u * u * a[1] + 2 * t * u * b[1] + t * t * c[1], r, r, f) }
}
const dots = (p: Pixels, at: Pt[], f: RGB) => { for (const [x, y] of at) p.rect(x, y, 1, 1, f) }

const FUR = hex('#dfe9f6'), FROST = hex('#a3bbdc'), VAPOR = hex('#7fa4cc'), PLATE = hex('#d2c9a4'), CLAW = hex('#4d6690'), GUM = hex('#c4566c'), MAW = hex('#4a1a34')
const TEAL = hex('#2f9a8e'), DEEP = hex('#2b3f9c'), QUILL = hex('#8a78b8'), FERN = hex('#4c8a5a'), DOWN = hex('#4aa392'), LACE = hex('#5fd0ff'), ROBE = hex('#b9b8d8'), BEAK = hex('#ecc95a'), BRAID = hex('#8a5648')
const IRON = hex('#5a5666'), BEARD = hex('#c23a34'), COAT = hex('#705434'), GLOVE = hex('#8c3f86'), BONE = hex('#b89c5e'), SKIN = hex('#b39a7e'), EDGE = hex('#e4dcc0')
const ROCK = hex('#d9402f'), HOT = hex('#ff8a5c'), SEAM = hex('#e6ee5c'), STAFF = hex('#f2c04a')
const BARK = hex('#c17c48'), RUMP = hex('#a9664c'), SHANK = hex('#7d4c56'), VEIN = hex('#5fe08c'), LEAF = hex('#9c4a34'), TUSK = hex('#eee3b4'), GAUZE = hex('#d8ecc0')

/** The mist it rises from, which never lies still. */
const mist = (p: Pixels, cx: number, y: number, wide: number, step: number) => {
  for (let i = 0; i < 6; i++) { const u = (i / 5 - 0.5) * 2, r = 5 - Math.abs(u) * 2.4; p.ellipse(cx + u * wide + [0, 1.6, 0, -1.6][(step + i) % 4], y + (i % 2), r, 2.4 - Math.abs(u) * 0.8, i % 2 ? VAPOR : FROST) }
  for (let i = 0; i < 4; i++) p.rect(cx - wide * 0.7 + i * wide * 0.42 + (i + step) % 4, y - 1 + (i % 2), 4, 1, FUR)
}
/** A paw with four claws as long as knives. */
const paw = (p: Pixels, x: number, y: number, lean: number, f = FUR) => {
  for (let i = 0; i < 4; i++) { const u = x - 4.5 + i * 3; along(p, [u, y + 1], [u + lean * 1.5 + 0.6, y + 5], [u + lean, y + 9.5 - Math.abs(i - 1.5)], 1.2, 0.5, i % 2 ? CLAW : lit(CLAW, 1.45), 12) }
  p.ellipse(x, y, 5.6, 3.6, ball(f, x, y, 6, 4)); for (let i = 0; i < 4; i++) p.rect(x - 5 + i * 3, y + 1, 2, 2, lit(f, 1.1))
}
/** Plates of old bone about the neck, each with two rivets, fanned from one angle to another. */
const collar = (p: Pixels, at: Pt, from: number, to: number, r0: number, r1: number, n: number) => {
  for (let i = 0; i < n; i++) { const t = from + ((to - from) * i) / (n - 1); before(p, q => bar(q, away(at, t, r0), away(at, t, r1), 5.4, i % 2 ? PLATE : lit(PLATE, 0.86), 7.4)); dots(p, [away(at, t - 0.012, r1 - 2.4), away(at, t + 0.02, r1 - 2.4)], hex('#6e6550')) }
}

/** One side of Wonder's wings: two tiers of green sail that curls at the tip, and long quills that fall from them like willow. */
const willow = (p: Pixels, x: number, y: number, dir: number, up: number, far: number, k = 1) => {
  for (const [w, h, long] of [[far * 0.92, 2 - up, 17], [far, -13 - up * 3, 25]] as [number, number, number][]) {
    const n = 7, tip: Pt = [x + dir * w, y + h]
    for (let i = n; i >= 1; i--) { const t = i / n, a: Pt = [x + dir * w * t, y + h * Math.sin(t * 1.57)]; along(p, a, [a[0] + dir * (2 + 3 * t), a[1] + long * 0.45], [a[0] + dir * (1 - 3 * t), a[1] + long * (0.62 + 0.38 * Math.sin(t * 2.4))], 1.5, 0.6, lit([QUILL, FERN, lit(QUILL, 0.62)][i % 3], k), 20) }
    along(p, [x, y], [x + dir * w * 0.4, y + h * 1.25], tip, 3.4, 2, lit(TEAL, k)); along(p, [x + dir * w * 0.2, y + h * 0.6], [x + dir * w * 0.45, y + h * 1.1], [x + dir * w * 0.7, y + h * 1.02], 1.5, 1, lit(DEEP, k))
    along(p, tip, [tip[0] + dir * 5, tip[1] - 1], [tip[0] + dir * 3, tip[1] - 5], 1.6, 0.7, lit(TEAL, k * 1.15)); p.rect(tip[0] + dir * 1.4, tip[1] - 5, 2, 1, lit(TEAL, k * 1.15))
  }
}
/** Its staff, black, with a loop of vine at the head that isn't quite closed. */
const crook = (p: Pixels, foot: Pt, hand: Pt, head: Pt) => {
  const c = hex('#3a3348'), [x, y] = head
  bar(p, foot, hand, 2, c); bar(p, hand, head, 2, c)
  for (let i = 0; i < 26; i++) { const [u, v] = away([x + 1, y - 6], 0.27 + (i / 26) * 0.86, 6.6); p.rect(u - 0.5, v - 0.5, 2, i < 20 ? 2 : 1, i % 7 === 3 ? BEAK : hex('#a08a48')) }
  p.line(x + 7, y - 10, x + 8, y - 13, BEAK)
}

/** Balthor's cleaver, held upright by its foot: as tall as he is, with a belly to the blade and a hook to the tip. */
const cleaver = (p: Pixels, x: number, y: number, dir: number) => {
  p.rect(x - 1, y - 3, 3, 9, hex('#4a3a2c')); p.rect(x - 1, y - 1, 3, 1, BONE); p.rect(x - 1, y + 4, 3, 2, BONE); p.rect(x - 3, y - 5, 8, 2, IRON)
  const e = (u: number, v: number): Pt => [x + 0.5 + dir * u, y + v]
  p.poly([e(-3, -5), e(5, -5), e(9, -12), e(9, -19), e(7, -24), e(12, -33), e(4, -29), e(-3, -29)], hex('#a8a28e')); p.poly([e(4, -6), e(5, -5), e(9, -12), e(9, -19), e(7, -24), e(12, -33), e(5, -26), e(6, -14)], EDGE)
  p.line(...e(-2, -7), ...e(-2, -27), hex('#c9c3ac')); p.line(...e(1, -18), ...e(3, -22), hex('#7d7768')); p.line(...e(2, -10), ...e(0, -13), hex('#7d7768')); p.rect(...e(0, -26), 2, 2, INK)
}
/** The helmet: horns like the ends of trumpets, and a ball held up between two prongs. */
const helm = (p: Pixels, cx: number, y: number, side: boolean) => {
  const hi = lit(IRON, 1.35)
  for (const e of side ? [0.55] : [-1, 1]) { along(p, [cx + e * 6, y + 1], [cx + e * 17, y + 1], [cx + e * 14, y - 7], 2.2, 1.4, side ? lit(IRON, 0.8) : IRON); p.rect(cx + e * 14 - 2.5, y - 9, 5, 2, hi) }
  if (side) { along(p, [cx - 5, y + 1], [cx - 14, y + 2], [cx - 12, y - 8], 2.2, 1.4, IRON); p.rect(cx - 14.5, y - 10, 5, 2, hi) }
  for (const e of [-1, 1]) along(p, [cx + e * 3, y - 2], [cx + e * 11, y - 8], [cx + e * 4, y - 12], 1.3, 0.9, IRON)
  orb(p, cx, y - 9, 2.6, 2.6, hex('#9a4a92')); p.rect(cx - 2, y - 11, 1, 1, WHITE)
  p.poly([[cx - 8, y + 3], [cx - 7, y - 1], [cx - 3, y - 4], [cx + 3, y - 4], [cx + 7, y - 1], [cx + 8, y + 3]], slab(IRON, cx - 8, 16)); p.rect(cx - 9, y + 2, 18, 2, hi); dots(p, [[cx - 6, y + 2], [cx - 2, y + 2], [cx + 2, y + 2], [cx + 6, y + 2]], INK); p.rect(cx - 1, y - 6, 2, 8, lit(IRON, 0.75))
}

/** The dragonfly that sits on Genesis's hand, and shivers its wings. */
const dragonfly = (p: Pixels, x: number, y: number, dir: number, step: number) => {
  const f = step % 2 ? 2 : 0
  for (const [u, v] of [[9, -9 - f], [11, -4 - f]]) { bar(p, [x + dir, y - 4], [x + dir * u, y + v], 2, GAUZE, 4.4); p.ellipse(x + dir * u, y + v, 2.2, 2.2, GAUZE); p.line(x + dir * 2, y - 4, x + dir * (u - 1), y + v, hex('#8fae74')) }
  along(p, [x, y - 5], [x + dir * 1, y], [x + dir * 6, y + 6], 1.7, 0.8, hex('#7ea23e')); p.ellipse(x - dir * 0.5, y - 7, 2.3, 2, hex('#a9c850')); p.rect(x - dir * 1.5, y - 8, 1, 2, INK)
}
const hoof = (p: Pixels, hip: Pt, d: number, foot: number, k: number, bend: number) => {
  const up = d > 0 ? 2 : 0, knee: Pt = [hip[0] + d * 3 + bend, hip[1] + 9 - up], end: Pt = [hip[0] + d * 5, foot - 2 - up]
  bar(p, hip, knee, 6, lit(RUMP, k), 4); p.ellipse(knee[0], knee[1], 2.2, 2.2, lit(SHANK, k)); bar(p, knee, end, 3.4, lit(SHANK, k), 3); p.rect(end[0] - 2, end[1], 5, 3, lit(SHANK, k * 0.55)); p.line(knee[0], knee[1] + 1, knee[0] + d * 0.5, knee[1] + 4, lit(VEIN, k))
}
/** A shoulder of dead leaves, all points. */
const leaves = (p: Pixels, x: number, y: number, dir: number) => { for (let i = 0; i < 5; i++) bar(p, [x, y], away([x, y], dir > 0 ? 0.62 + i * 0.11 : 0.88 - i * 0.11, 7.5 - (i % 2)), 5, i % 2 ? LEAF : lit(LEAF, 1.22), 0.8); p.ellipse(x, y, 4.4, 3.6, ball(LEAF, x, y, 4, 4)) }
const twigs = (p: Pixels, x: number, y: number, dir: number, sway: number) => {
  along(p, [x, y], [x + dir * 7, y - 1], [x + dir * 5 + sway, y - 11], 2.4, 1.6, SHANK)
  for (const [u, v] of [[-3, -8], [2, -9], [6, -6], [8, -1], [-5, -4]]) { const a: Pt = [x + dir * 5 + sway, y - 11], b: Pt = [a[0] + dir * u * 0.6, a[1] + v * 0.6]; p.line(...a, ...b, SHANK, 2); p.line(...b, a[0] + dir * u + sway, a[1] + v, lit(SHANK, 1.3)) }
}

/** Judgment. */
export const JUDGMENT = {
  /** A great white cat with sabers for teeth and knives for claws, a collar of bone plates about its neck; behind the arms there is no more of it, only mist. */
  phantomNishoba: { w: 66, h: 56, body: 31, glow: 0.2, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', s = legs(step), d = sink(step), foot = 52
    const vapor = (a: Pt, b: Pt, c: Pt, r0: number, r1: number) => { along(p, a, b, c, r0, r1, VAPOR); along(p, [a[0] - 1, a[1] - 1], [b[0] - 1, b[1] - 1], [c[0] - 1, c[1]], r0 * 0.72, r1 * 0.66, FROST) }
    const arm = (a: Pt, b: Pt, c: Pt, k: number, lean: number) => before(p, q => { limb(q, [a, b], 7.4, ball(lit(FUR, k), (a[0] + b[0]) / 2, (a[1] + b[1]) / 2, 6, 8)); limb(q, [b, c], 6, lit(FUR, k)); q.line(a[0] - 1, a[1] + 3, b[0] - 1, b[1] - 1, lit(FROST, k)); paw(q, c[0], c[1], lean, lit(FUR, k)) })
    const tuft = (q: Pixels, at: Pt, from: number, to: number, r: number, n: number, k = 1) => { for (let i = 0; i <= n; i++) bar(q, at, away(at, from + ((to - from) * i) / n, r + (i % 2) * 2.5), r * 0.7, i % 2 ? lit(FUR, k) : lit(WHITE, k), 0.6) }
    if (side) {
      vapor([25, 25 + d], [15, 32], [9 - s, foot - 1], 9.5, 4); for (const [u, v, r] of [[8, 36, 2], [4, 42, 1.6], [16, 46, 2]]) p.ellipse(u + s, v, r, r, FROST)
      mist(p, 21, foot, 14, step)
      arm([42, 28 + d], [43, 36 + d], [49 - s * 3, 36 + d + (s < 0 ? -2 : 0)], 0.82, 1.5)
      p.ellipse(27, 22 + d, 12, 11.5, (x, y) => (y < 14 + d + Math.abs(x - 25) * 0.3 ? WHITE : y > 27 + d ? FROST : FUR)); p.line(18, 24 + d, 22, 28 + d, FROST); p.line(20, 20 + d, 24, 24 + d, FROST)
      collar(p, [45, 21 + d], 0.42, 0.73, 10, 18, 5)
      before(p, q => {
        const x = 46, y = 19 + d
        q.poly([[x - 7, y - 6], [x - 7, y - 15], [x, y - 8]], FROST)
        tuft(q, [x - 3, y + 2], 0.2, 0.56, 12, 8)
        q.poly([[x + 1, y + 4], [x + 14, y + 3], [x + 11, y + 16], [x + 3, y + 15]], MAW)
        tuft(q, [x + 6, y + 14], 0.12, 0.44, 7, 5); q.poly([[x - 1, y + 9], [x + 3, y + 13], [x + 12, y + 13], [x + 12, y + 17], [x + 3, y + 19], [x - 2, y + 15]], FUR); q.rect(x + 4, y + 11, 6, 2, GUM)
        q.poly([[x - 9, y + 5], [x - 7, y - 6], [x + 1, y - 9], [x + 8, y - 7], [x + 14, y - 4], [x + 15, y + 3], [x + 6, y + 4], [x, y + 9]], (_, v) => (v < y - 4 ? WHITE : v > y + 4 ? FROST : FUR))
        q.rect(x + 12, y - 4, 4, 3, hex('#8d84a8')); q.rect(x + 15, y - 3, 1, 1, INK); q.line(x + 5, y - 2, x + 10, y - 4, FROST); q.line(x + 6, y, x + 11, y, FROST)
        q.rect(x + 4, y - 5, 3, 2, hex('#e8343c')); q.rect(x + 6, y - 5, 1, 1, INK); q.line(x + 2, y - 7, x + 7, y - 6, hex('#66759a'))
        for (const [u, l] of [[12, 9], [7, 7]]) q.poly([[x + u - 1, y + 3], [x + u + 2, y + 3], [x + u + 0.5, y + 3 + l]], WHITE); for (const u of [5, 9.5]) q.rect(x + u, y + 3, 1, 2, WHITE); q.rect(x + 10, y + 9, 2, 5, WHITE); q.rect(x + 6, y + 11, 1, 2, WHITE)
      })
      arm([29, 27 + d], [27 + s, 36 + d], [34 + s * 3, 38 + d + (s > 0 ? -2 : 0)], 1, 1.5); return
    }
    const cx = 33, e = back ? -1 : 1
    if (!back) { vapor([cx, 34 + d], [cx + 2, 42], [cx - 1 + s, foot - 1], 9, 7); mist(p, cx, foot, 15, step) }
    for (const g of [-1, 1]) { p.ellipse(cx + g * 14, 25 + d, 9, 8.5, ball(g < 0 ? FUR : lit(FUR, 0.88), cx + g * 14, 25, 9, 9)) }
    if (back) {
      const y = 12 + d; for (const g of [-1, 1]) p.poly([[cx + g * 10, y + 1], [cx + g * 11, y - 10], [cx + g * 3, y - 5]], g < 0 ? FUR : FROST); tuft(p, [cx, y + 3], -0.04, 0.54, 11, 9); p.ellipse(cx, y, 9.5, 7.5, ball(FUR, cx, y, 9, 8)); for (const g of [-3, 0, 3]) p.line(cx + g, y - 4, cx + g * 1.3, y, FROST)
      collar(p, [cx, 24 + d], 0.54, 0.96, 5, 14, 6)
    } else collar(p, [cx, 21 + d], 0.52, 0.98, 11, 19, 7)
    for (const g of [-1, 1]) arm([cx + g * 19, 27 + d], [cx + g * 23, 35 + d], [cx + g * 19, 39 + d + g * s * 1.5], g * e < 0 ? 1 : 0.88, -g * 1)
    if (back) {
      before(p, q => { q.poly([[cx - 14, 24 + d], [cx + 14, 24 + d], [cx + 9, 38 + d], [cx - 9, 38 + d]], ball(FUR, cx, 28 + d, 14, 11)) }); vapor([cx, 36 + d], [cx + 2, 42], [cx - 1 + s, foot - 1], 9, 7); mist(p, cx, foot, 15, step)
      p.line(cx, 25 + d, cx, 35 + d, FROST, 2); for (const g of [-1, 1]) { p.line(cx + g * 5, 26 + d, cx + g * 9, 30 + d, FROST); p.line(cx + g * 4, 31 + d, cx + g * 6, 35 + d, FROST) } return
    }
    before(p, q => {
      const y = 16 + d; for (const g of [-1, 1]) q.poly([[cx + g * 10, y], [cx + g * 11, y - 12], [cx + g * 3, y - 6]], g < 0 ? FUR : FROST); for (const g of [-1, 1]) q.poly([[cx + g * 9, y - 3], [cx + g * 10, y - 9], [cx + g * 6, y - 5]], hex('#d8a8c0'))
      tuft(q, [cx, y + 5], -0.06, 0.56, 13, 12); q.ellipse(cx, y - 1, 10.5, 8, ball(FUR, cx, y - 1, 11, 8)); q.rect(cx - 3, y - 8, 6, 2, WHITE)
      q.poly([[cx - 7, y + 4], [cx + 7, y + 4], [cx + 6, y + 17], [cx - 6, y + 17]], MAW); q.rect(cx - 3, y + 13, 6, 3, GUM); q.poly([[cx - 7, y + 14], [cx - 5, y + 16], [cx + 5, y + 16], [cx + 7, y + 14], [cx + 6, y + 20], [cx, y + 23], [cx - 6, y + 20]], FUR); for (const u of [-4, 0, 3]) q.line(cx + u, y + 18, cx + u, y + 20, FROST)
      q.ellipse(cx - 4, y + 3, 4.6, 3.2, WHITE); q.ellipse(cx + 4, y + 3, 4.6, 3.2, FUR); q.rect(cx - 2, y - 1, 4, 3, hex('#8d84a8')); q.rect(cx - 1, y + 2, 2, 2, hex('#66759a'))
      for (const g of [-1, 1]) { const x = g < 0 ? cx - 6 : cx + 4; q.poly([[x, y + 5], [x + 2.6, y + 5], [x + 1, y + 14]], WHITE); q.rect(g < 0 ? cx - 7 : cx + 6, y + 12, 1, 4, WHITE); q.rect(g < 0 ? cx - 3 : cx + 2, y + 5, 1, 2, WHITE); q.rect(g < 0 ? cx - 7 : cx + 4, y - 3, 3, 2, hex('#e8343c')); q.rect(g < 0 ? cx - 5 : cx + 4, y - 3, 1, 1, INK); q.line(cx + g * 8 - (g > 0 ? 1 : 0), y - 5, cx + g * 3 - (g > 0 ? 1 : 0), y - 3, hex('#66759a')); q.line(cx + g * 7, y + 2, cx + g * 10, y + 1, FROST) }
    })
  } },
  /** Half a bird and half a vestment, in every green and blue: wings like willows, braids, a long yellow beak, light running in its arms, and a black staff with a loop of vine. */
  wonder: { w: 70, h: 62, body: 36, flies: true, glow: 0.12, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', s = legs(step), d = s, up = [0, 1.3, 0.3, -1.1][step], cx = side ? 33 : 35
    const gown = (q: Pixels, w: number) => { q.poly([[cx - w, 34 + d], [cx + w, 34 + d], [cx + w + 3 + s, 58], [cx - w - 3 + s, 58]], ROBE); for (let i = -2; i <= 2; i++) q.line(cx + i * w * 0.45, 37 + d, cx + i * (w + 2) * 0.5 + s, 57, i % 2 ? lit(ROBE, 0.74) : lit(ROBE, 1.3)); for (let i = -2; i <= 2; i++) q.rect(cx + i * 3.6 + s - 1, 57 + ((i + step) & 1), 3, 2, lit(ROBE, i % 2 ? 0.8 : 1)) }
    const arm = (q: Pixels, a: Pt, b: Pt, c: Pt, k: number) => { limb(q, [a, b, c], 4, lit(DOWN, k)); q.line(a[0], a[1] + 1, b[0], b[1], LACE); q.line(b[0], b[1], (b[0] + c[0]) / 2, (b[1] + c[1]) / 2, LACE); q.ellipse(c[0], c[1], 2.4, 2.2, lit(BEAK, 0.86 * k)) }
    const braid = (q: Pixels, a: Pt, b: Pt, c: Pt, i: number) => { along(q, a, b, c, 1.3, 0.9, i % 2 ? BRAID : lit(BRAID, 1.35), 16); q.rect(c[0] - 1, c[1], 2, 1, BEAK) }
    if (side) {
      willow(p, cx + 1, 24 + d, -1, up * 0.6, 17, 0.72)
      before(p, q => { gown(q, 5); q.poly([[cx - 5, 20 + d], [cx + 4, 20 + d], [cx + 6, 27 + d], [cx + 5, 35 + d], [cx - 5, 35 + d]], slab(DOWN, cx - 5, 11)); for (let i = 0; i < 4; i++) q.line(cx - 1, 25 + i * 3 + d, cx + 5, 24 + i * 3 + d, i % 2 ? DEEP : lit(DOWN, 1.4)); q.rect(cx - 6, 34 + d, 12, 2, BEAK) })
      const hand: Pt = [cx + 16, 28 + d]
      before(p, q => arm(q, [cx + 2, 23 + d], [cx + 9, 29 + d], hand, 0.85))
      before(p, q => crook(q, [cx + 5, 56 + d], hand, [cx + 21, 18 + d])); p.ellipse(hand[0], hand[1], 2, 2, BEAK)
      before(p, q => {
        const y = 13 + d; q.poly([[cx - 4, 22 + d], [cx + 6, 22 + d], [cx + 5, y], [cx - 4, y]], DOWN); q.ellipse(cx + 1, y, 6.4, 6, ball(DOWN, cx + 1, y, 6, 6)); q.poly([[cx + 5, y - 4], [cx + 11, y - 1], [cx + 15, y + 6], [cx + 15, y + 9], [cx + 10, y + 4], [cx + 5, y + 3]], BEAK); q.line(cx + 6, y + 2, cx + 13, y + 5, lit(BEAK, 0.62))
        for (let i = 0; i < 5; i++) braid(q, [cx + 2 - i * 1.6, y - 5 + i * 0.7], [cx - 4 - i * 1.4, y - 2], [cx - 5 + i * 1.1 - s * (0.6 + i * 0.2), y + 11 + (i * 5) % 7], i); q.rect(cx - 2, y - 6, 6, 1, lit(BRAID, 1.35))
        q.rect(cx + 3, y - 2, 3, 3, hex('#ffe89a')); q.rect(cx + 4, y - 1, 2, 2, INK); dots(q, [[cx, y + 4], [cx + 3, y + 5], [cx + 1, y + 7], [cx + 4, y + 8]], lit(DOWN, 1.5)); q.line(cx + 1, y + 3, cx + 2, y + 9, LACE)
      })
      before(p, q => willow(q, cx - 3, 24 + d, -1, up, 21))
      before(p, q => { arm(q, [cx - 2, 24 + d], [cx + 1, 33 + d], [cx + 9, 41 + d], 1) }); return
    }
    const e = back ? -1 : 1, wings = () => { for (const g of [-1, 1]) before(p, q => willow(q, cx + g * 4, 25 + d, g, up, 24, g < 0 ? 1 : 0.86)) }
    if (!back) wings()
    before(p, q => { gown(q, 6); q.poly([[cx - 7, 21 + d], [cx + 7, 21 + d], [cx + 6, 35 + d], [cx - 6, 35 + d]], slab(DOWN, cx - 7, 14)); if (!back) for (let i = 0; i < 4; i++) { q.line(cx - 5, 24 + i * 3 + d, cx, 26 + i * 3 + d, i % 2 ? DEEP : lit(DOWN, 1.4)); q.line(cx + 5, 24 + i * 3 + d, cx, 26 + i * 3 + d, i % 2 ? DEEP : lit(DOWN, 1.2)) } q.rect(cx - 6, 34 + d, 12, 2, BEAK) })
    // The staff is in its left hand, held across.
    const hi: Pt = [cx + e * 14, 26 + d], lo: Pt = [cx + e * 3, 40 + d]
    const held = () => { before(p, q => crook(q, [cx - e * 7, 54 + d], hi, [cx + e * 18, 19 + d])); before(p, q => arm(q, [cx + e * 7, 23 + d], [cx + e * 13, 31 + d], hi, 0.9)); before(p, q => arm(q, [cx - e * 7, 23 + d], [cx - e * 10, 32 + d], lo, 1)) }
    if (!back) held(); else { before(p, q => { arm(q, [cx + 7, 23 + d], [cx + 10, 31 + d], [cx + 6, 35 + d], 0.9) }); before(p, q => crook(q, [cx - 13, 40 + d], hi, [cx - 18, 19 + d])); wings(); before(p, q => arm(q, [cx - 7, 23 + d], [cx - 13, 31 + d], hi, 1)) }
    before(p, q => {
      const y = 14 + d; q.rect(cx - 3, y + 4, 6, 6, DOWN)
      if (back) { q.ellipse(cx, y, 7, 6.6, BRAID); for (let i = -4; i <= 4; i++) braid(q, [cx + i, y - 5], [cx + i * 1.9, y], [cx + i * 2 - s * 0.6, y + 8 + ((i * i + 3) % 5) * 1.6], i & 1); return }
      q.ellipse(cx, y, 7, 6.6, ball(DOWN, cx, y, 7, 7))
      for (const g of [-1, 1]) for (let i = 0; i < 2; i++) braid(q, [cx + g * (1 + i * 2), y - 6], [cx + g * (9 + i * 2), y - 5], [cx + g * (8 + i * 3.4) - s * 0.8, y + 12 - i * 5], i)
      for (const g of [-1, 1]) { const x = g < 0 ? cx - 6 : cx + 3; q.rect(x, y - 3, 3, 4, WHITE); q.rect(g < 0 ? x + 1 : x, y - 2, 2, 3, INK); q.rect(g < 0 ? x + 1 : x, y - 2, 1, 1, LACE); q.line(cx + g * 7 - (g > 0 ? 1 : 0), y - 5, cx + g * 2 - (g > 0 ? 1 : 0), y - 4, lit(DOWN, 0.5)) }
      q.poly([[cx - 1.5, y - 1], [cx + 1.5, y - 1], [cx + 3, y + 2], [cx + 2.4, y + 6], [cx + 1, y + 12], [cx - 1, y + 12], [cx - 2.4, y + 6], [cx - 3, y + 2]], BEAK); q.rect(cx + 1, y + 1, 1, 7, lit(BEAK, 0.74)); q.rect(cx - 2, y + 2, 1, 3, lit(BEAK, 1.4)); dots(q, [[cx - 1, y + 2], [cx + 1, y + 2]], lit(BEAK, 0.45))
    })
  }, spark(p, view, step) { if (view === 'side') return; const g = view === 'back' ? -1 : 1, x = 35 + g * 18, y = 13 + legs(step); for (let i = 0; i < 3; i++) { const [u, v] = away([x + 1, y], (i + step * 0.25) / 3, 2); p.rect(u, v, 1, 1, i ? LACE : WHITE) } } },
  /** A dwarf who died and was not let off: blank eyes, a red beard to his boots, purple gauntlets, a helmet with more horns than a head needs, and a cleaver of his own height. */
  balthorTheDefiled: { w: 70, h: 58, body: 39, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', s = legs(step), d = sink(step), foot = 55, cx = side ? 30 : 35
    const boot = (x: number, up: number, k: number) => { p.rect(x - 3, foot - 8 - up, 7, 6, lit(COAT, k * 0.6)); p.rect(x - 4, foot - 3 - up, side ? 10 : 9, 4, lit(hex('#3e3234'), k)); p.rect(x - 4, foot - 5 - up, 8, 2, lit(BONE, k)) }
    const arm = (q: Pixels, a: Pt, c: Pt, k: number) => { limb(q, [a, c], 5, lit(SKIN, k * 0.9)); const m: Pt = [a[0] + (c[0] - a[0]) * 0.55, a[1] + (c[1] - a[1]) * 0.55]; limb(q, [m, c], 6, lit(GLOVE, k)); q.ellipse(m[0], m[1], 4, 2.6, lit(GLOVE, k * 1.3)); q.ellipse(c[0], c[1], 4, 3.6, ball(lit(GLOVE, k), c[0], c[1], 4, 4)) }
    const pad = (q: Pixels, x: number, y: number, dir: number) => { for (const [u, v] of [[-2, -6], [3, -5]]) { bar(q, [x + dir * u * 0.5, y - 2], [x + dir * u, y + v], 3, BONE, 2); q.rect(x + dir * u - 1.5, y + v - 1, 3, 2, lit(BONE, 1.35)) } q.ellipse(x, y, 6, 4.6, ball(BONE, x, y, 6, 5)); q.rect(x - 5, y + 3, 10, 1, lit(BONE, 0.55)); dots(q, [[x - 3, y + 1], [x, y + 2], [x + 3, y + 1]], INK) }
    /** The beard, in locks, which swings a little behind the rest of him. */
    const beard = (q: Pixels, x: number, y: number, w: number, long: number, sway: number) => { for (const i of [-3, 3, -2, 2, -1, 1, 0]) along(q, [x + i * w * 0.3, y], [x + i * w * 0.42, y + long * 0.5], [x + i * w * 0.2 + sway, y + long - Math.abs(i) * 2.4], w * 0.24, 0.9, i % 2 ? BEARD : lit(BEARD, i === 0 ? 1.22 : 0.74), 26) }
    if (side) {
      boot(cx + 2 - s * 4, s < 0 ? 2 : 0, 0.7)
      before(p, q => arm(q, [cx + 5, 32 + d], [cx + 13 - s, 40 + d], 0.75))
      boot(cx - 1 + s * 4, s > 0 ? 2 : 0, 1)
      before(p, q => { q.poly([[cx - 8, 27 + d], [cx + 6, 27 + d], [cx + 9, 38 + d], [cx + 8, 48 + d], [cx - 11, 48 + d], [cx - 10, 36 + d]], slab(COAT, cx - 11, 20)); q.rect(cx - 10, 40 + d, 19, 2, INK); for (let i = 0; i < 5; i++) q.rect(cx - 11 + i * 4 + ((i + step) & 1), 47 + d, 2, 3, lit(COAT, 0.7)) })
      before(p, q => { q.rect(cx - 6, 18 + d, 13, 10, SKIN); q.rect(cx + 7, 22 + d, 4, 4, lit(SKIN, 1.2)); q.rect(cx + 3, 21 + d, 4, 3, WHITE); q.line(cx + 2, 19 + d, cx + 8, 21 + d, lit(SKIN, 0.4)); q.rect(cx - 3, 22 + d, 3, 3, lit(SKIN, 0.75)) })
      before(p, q => { beard(q, cx + 5, 28 + d, 8, 20, -s * 1.5); q.rect(cx + 1, 26 + d, 9, 3, BEARD); q.line(cx + 2, 26 + d, cx + 8, 26 + d, lit(BEARD, 1.3)); q.rect(cx - 5, 22 + d, 3, 7, lit(BEARD, 0.74)) })
      before(p, q => helm(q, cx, 15 + d, true))
      before(p, q => cleaver(q, cx + 20 + s, 40 + d, 1)); before(p, q => { arm(q, [cx - 2, 32 + d], [cx + 20 + s, 41 + d], 1); pad(q, cx - 3, 29 + d, -1) }); return
    }
    const e = back ? -1 : 1
    boot(cx - 6, s > 0 ? 2 : 0, back ? 0.8 : 1); boot(cx + 6, s < 0 ? 2 : 0, back ? 1 : 0.8)
    before(p, q => cleaver(q, cx - e * 18, 40 + d + s, -e))
    before(p, q => { q.poly([[cx - 11, 27 + d], [cx + 11, 27 + d], [cx + 12, 48 + d], [cx - 12, 48 + d]], slab(COAT, cx - 12, 24)); q.rect(cx - 12, 40 + d, 24, 2, INK); for (let i = 0; i < 6; i++) q.rect(cx - 11 + i * 4 + ((i + step) & 1), 47 + d, 2, 3, lit(COAT, 0.7)); if (back) { q.line(cx - 9, 28 + d, cx + 8, 39 + d, lit(COAT, 0.5), 2); q.line(cx, 42 + d, cx, 48 + d, lit(COAT, 0.5)); for (const u of [-7, 5]) { q.ellipse(cx + u, 44 + d, 2.6, 2.4, EDGE); dots(q, [[cx + u - 1, 44 + d], [cx + u + 1, 44 + d]], INK) } } })
    before(p, q => { arm(q, [cx - e * 13, 32 + d], [cx - e * 18, 41 + d + s], 1); pad(q, cx - e * 12, 29 + d, -e) }); before(p, q => { arm(q, [cx + e * 13, 32 + d], [cx + e * 16, 42 + d - s], 0.86); pad(q, cx + e * 12, 29 + d, e) })
    if (back) { before(p, q => { q.rect(cx - 7, 18 + d, 14, 9, lit(BEARD, 0.8)); for (let i = -3; i <= 3; i++) q.line(cx + i * 2, 20 + d, cx + i * 2, 26 + d + (i & 1), i & 1 ? BEARD : lit(BEARD, 0.6)) }); before(p, q => helm(q, cx, 15 + d, false)); return }
    before(p, q => { q.rect(cx - 8, 18 + d, 16, 9, slab(SKIN, cx - 8, 16)); for (const g of [-1, 1]) { q.rect(g < 0 ? cx - 6 : cx + 3, 21 + d, 3, 3, WHITE); q.line(cx + g * 7 - (g > 0 ? 1 : 0), 19 + d, cx + g * 2 - (g > 0 ? 1 : 0), 21 + d, lit(SKIN, 0.35), 1) } })
    before(p, q => { beard(q, cx, 29 + d, 9, 20, -s * 1.6); for (const g of [-1, 1]) { along(q, [cx + g, 27 + d], [cx + g * 7, 26 + d], [cx + g * 9, 33 + d], 2, 1, g < 0 ? lit(BEARD, 1.2) : BEARD); q.rect(g < 0 ? cx - 9 : cx + 7, 21 + d, 2, 6, lit(BEARD, 0.74)) } })
    p.rect(cx - 2, 22 + d, 4, 5, lit(SKIN, 1.2)); p.rect(cx + 1, 23 + d, 1, 4, lit(SKIN, 0.7))
    before(p, q => helm(q, cx, 15 + d, false))
  } },
  /** A small, thick man of red-hot stone with a very large head, who has had enough: he grips a yellow staff that burns at the tip, and steam comes out of his ears. */
  anger: { w: 58, h: 50, body: 31, glow: 0.5, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', s = legs(step), d = sink(step), foot = 47, cx = 29
    const stone = (x: number, y: number, rx: number, ry: number, k = 1): Fill => { const hi = lit(HOT, k), mid = lit(ROCK, k), lo = lit(ROCK, k * 0.62); return (u, v) => { const t = ((u - x) / rx) * 0.55 + ((v - y) / ry) * 0.8 + (((u * 7 + v * 5) % 9) < 2 ? 0.3 : 0); return t < -0.42 ? hi : t > 0.46 ? lo : mid } }
    const leg = (x: number, up: number, k: number, out: number) => { limb(p, [[x, 34 + d], [x + out, 40 - up]], 7.4, stone(x, 37, 5, 6, k)); p.rect(x + out - 4, 41 - up, side ? 10 : 8, 6, stone(x + out, 43, 5, 4, k)); p.line(x + out - 3, 40 - up, x + out + 2, 41 - up, lit(SEAM, k)); p.rect(x + out - 4, foot - 1 - up, side ? 10 : 8, 1, lit(ROCK, 0.45)) }
    const arm = (q: Pixels, a: Pt, b: Pt, c: Pt, k: number) => { limb(q, [a, b, c], 6, stone(b[0], b[1], 7, 7, k)); q.line(b[0] - 2, b[1], b[0] + 1, b[1] + 1, lit(SEAM, k)); q.ellipse(c[0], c[1], 4.4, 4, stone(c[0], c[1], 4, 4, k * 1.1)) }
    const staff = (q: Pixels, a: Pt, b: Pt) => { bar(q, a, b, 3, STAFF); q.line(a[0], a[1] + 1, b[0], b[1] + 1, lit(STAFF, 0.66)); q.ellipse(a[0], a[1], 3.2, 3.2, hex('#fff0a0')) }
    const knuckles = (x: number, y: number) => { for (let i = 0; i < 3; i++) p.rect(x - 3 + i * 2, y - 1, 1, 3, lit(ROCK, 0.55)) }
    if (side) {
      leg(cx, s < 0 ? 3 : 0, 0.72, -s * 5); before(p, q => arm(q, [cx + 4, 25 + d], [cx + 10, 28 + d], [cx + 15, 22 + d - s], 0.75))
      leg(cx - 1, s > 0 ? 3 : 0, 1, s * 5); before(p, q => { q.ellipse(cx, 29 + d, 9.4, 9, stone(cx, 29, 10, 9)); q.line(cx - 6, 27 + d, cx - 3, 31 + d, SEAM); q.line(cx - 3, 31 + d, cx - 4, 35 + d, SEAM); q.line(cx + 4, 32 + d, cx + 7, 34 + d, SEAM) })
      before(p, q => { const x = cx + 2, y = 13 + d; q.ellipse(x, y, 9.4, 10.4, stone(x, y, 10, 11)); q.poly([[x + 4, y - 4], [x + 11, y - 3], [x + 10, y], [x + 4, y]], stone(x + 6, y - 2, 6, 3)); q.poly([[x + 7, y], [x + 13, y + 4], [x + 8, y + 5]], HOT); q.poly([[x + 2, y + 5], [x + 10, y + 5], [x + 11, y + 12], [x + 7, y + 9], [x + 3, y + 11]], lit(ROCK, 0.6)); q.rect(x + 6, y + 1, 3, 2, hex('#fff6b0')); q.line(x + 4, y - 1, x + 10, y + 1, lit(ROCK, 0.3)); q.ellipse(x - 3, y + 2, 2.4, 2.8, lit(ROCK, 0.7)); q.rect(x - 4, y + 1, 2, 2, lit(ROCK, 0.35)); q.line(x - 5, y - 6, x - 1, y - 4, SEAM); q.line(x - 1, y - 4, x, y - 8, SEAM) })
      before(p, q => staff(q, [cx + 21, 13 + d - s], [cx + 3, 37 + d - s])); const h: Pt = [cx + 9, 30 + d - s]; before(p, q => arm(q, [cx - 3, 25 + d], [cx, 32 + d], h, 1)); knuckles(...h); p.ellipse(cx + 16, 21 + d - s, 3, 3, stone(cx + 16, 21, 4, 4, 0.8)); return
    }
    // The staff lies across him, its burning end by his right hand.
    const e = back ? 1 : -1, hi: Pt = [cx + e * 14, 20 + d - s], lo: Pt = [cx - e * 13, 33 + d + s], tip: Pt = [cx + e * 21, 15.5 + d - s * 1.6], end: Pt = [cx - e * 21, 38 + d + s * 1.6]
    leg(cx - 5, s > 0 ? 3 : 0, back ? 0.8 : 1, -2); leg(cx + 5, s < 0 ? 3 : 0, back ? 1 : 0.8, 2)
    const held = () => { before(p, q => staff(q, tip, end)); before(p, q => arm(q, [cx + e * 9, 26 + d], [cx + e * 16, 28 + d], hi, back ? 0.85 : 1)); before(p, q => arm(q, [cx - e * 9, 25 + d], [cx - e * 17, 27 + d], lo, back ? 1 : 0.82)); if (!back) { knuckles(...hi); knuckles(...lo) } }
    if (back) held()
    before(p, q => { q.ellipse(cx, 29 + d, 11, 9, stone(cx, 29, 11, 9)); if (back) { q.line(cx, 24 + d, cx - 2, 29 + d, SEAM); q.line(cx - 2, 29 + d, cx + 1, 35 + d, SEAM); q.line(cx - 2, 29 + d, cx - 7, 30 + d, SEAM); q.line(cx + 4, 27 + d, cx + 7, 30 + d, SEAM) } else { q.line(cx - 7, 32 + d, cx - 3, 34 + d, SEAM); q.line(cx - 3, 34 + d, cx + 1, 33 + d, SEAM); q.line(cx + 5, 31 + d, cx + 7, 35 + d, SEAM) } })
    if (!back) held()
    before(p, q => {
      const y = 13 + d; for (const g of [-1, 1]) { q.ellipse(cx + g * 10, y + 2, 2.4, 3, stone(cx + g * 10, y + 2, 3, 3)); q.rect(cx + g * 10 - 1, y + 1, 2, 2, lit(ROCK, 0.35)) }
      q.ellipse(cx, y, 10, 10.6, stone(cx, y, 10, 11))
      if (back) { q.line(cx - 3, y - 8, cx - 1, y - 3, SEAM); q.line(cx - 1, y - 3, cx - 5, y + 2, SEAM); q.line(cx - 1, y - 3, cx + 5, y, SEAM); q.line(cx - 6, y + 6, cx + 6, y + 6, lit(ROCK, 0.5)); return }
      q.line(cx - 4, y - 8, cx - 2, y - 5, SEAM); q.line(cx - 2, y - 5, cx - 5, y - 4, SEAM)
      for (const g of [-1, 1]) { const x = (u: number) => cx + g * u - (g > 0 ? 1 : 0); q.rect(g < 0 ? cx - 6 : cx + 3, y + 1, 3, 2, hex('#fff6b0')); q.rect(x(3), y + 1, 1, 1, lit(ROCK, 0.3)); q.line(x(8), y - 3, x(2), y + 0, lit(ROCK, 0.3), 1); q.line(x(8), y - 4, x(2), y - 1, HOT); along(q, [cx + g, y + 6], [cx + g * 6, y + 5], [cx + g * 7, y + 11], 2, 1, lit(ROCK, 0.55)) }
      q.rect(cx - 2, y, 4, 5, HOT); q.rect(cx + 1, y + 1, 1, 4, ROCK); q.rect(cx - 2, y + 9, 4, 2, hex('#fff6b0')); q.rect(cx, y + 9, 1, 2, lit(ROCK, 0.4))
    })
  }, spark(p, view, step) {
    const s = legs(step), d = sink(step), side = view === 'side', cx = 29, x = side ? cx + 21 : cx + (view === 'back' ? 21 : -21), y = side ? 13 + d - s : 15 + d - s * 1.6
    p.ellipse(x, y, 2.4, 2.4, hex('#fffbe0')); for (let i = 0; i < 7; i++) { const [u, v] = away([x, y], step * 0.25 + i * 0.1, 3.4 + i * 0.35); if (u > 1 && u < 56 && v > 1) p.rect(u, v, i < 3 ? 2 : 1, 1, i % 2 ? hex('#ffd84a') : WHITE) }
    for (const g of side ? [-1] : [-1, 1]) { const a = cx + g * (side ? 7 : 13), k = step % 4; for (let i = 0; i < 2; i++) { const n = (k + i * 2) % 4; p.ellipse(a + g * n * 1.2, 12 - n * 2.4, 1 + n * 0.35, 1 + n * 0.3, hex(n > 2 ? '#d8c4c4' : '#fff4ee')) } }
  } },
  /** A centaur grown and not born: bark for skin with green light in the cracks, shoulders of dead leaves, a beard of roots, a dry branch for a tail; on the hand it holds up, a dragonfly. */
  genesis: { w: 76, h: 68, body: 40, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', s = legs(step), d = sink(step), foot = 64
    const vein = (q: Pixels, at: Pt[]) => at.forEach((a, i) => { if (i) q.line(...at[i - 1], ...a, i % 2 ? VEIN : lit(VEIN, 0.7)) })
    const arm = (q: Pixels, a: Pt, b: Pt, c: Pt, k: number) => { limb(q, [a, b], 5, lit(BARK, k)); limb(q, [b, c], 3.8, lit(BARK, k * 0.94)); q.poly([[b[0] - 2, b[1]], [b[0] - 1, b[1] + 5], [b[0] + 2, b[1] + 1]], lit(LEAF, k)); vein(q, [[a[0], a[1] + 1], [(a[0] + b[0]) / 2 + 1, (a[1] + b[1]) / 2], [b[0], b[1] - 1]]); q.ellipse(c[0], c[1], 2.8, 2.6, lit(BARK, k * 1.15)) }
    const tusk = (q: Pixels, x: number, y: number, dir: number) => { along(q, [x, y - 2], [x + dir * 8, y + 8], [x - dir * 2, y + 13], 2.2, 0.7, TUSK); along(q, [x + dir * 1, y], [x + dir * 6, y + 7], [x, y + 11], 0.8, 0.5, lit(TUSK, 0.72)); q.rect(x - 2, y - 4, 5, 2, SHANK) }
    const crown = (q: Pixels, x: number, y: number) => { for (let i = 0; i < 5; i++) bar(q, [x + (i - 2) * 2, y], [x + (i - 2) * 3, y - 4.4 - (i % 2 ? 0 : 1.5)], 3.2, i % 2 ? LEAF : lit(LEAF, 1.2), 0.8) }
    if (side) {
      const y = 41 + d
      twigs(p, 15, y - 3, -1, -s * 1.2)
      hoof(p, [20, y + 3], -s, foot, 0.7, -2); hoof(p, [42, y + 3], s, foot, 0.7, 2); hoof(p, [17, y + 3], s, foot, 1, -2); hoof(p, [39, y + 3], -s, foot, 1, 2)
      before(p, q => arm(q, [45, 23 + d], [55, 27 + d], [58, 18 + d], 0.8)); before(p, q => dragonfly(q, 59, 15 + d, 1, step))
      before(p, q => { q.ellipse(28, y, 15, 8, ball(RUMP, 28, y, 15, 8)); q.ellipse(18, y - 0.5, 7, 8, ball(RUMP, 18, y, 8, 8)); q.poly([[34, y - 6], [36, 26 + d], [35, 19 + d], [48, 19 + d], [49, 28 + d], [46, 36 + d], [45, y + 5], [36, y + 6]], slab(BARK, 34, 15)); for (const [u, v] of [[28, -8], [22, -9]]) q.poly([[u, y - 6], [u + 2, y + v - 2], [u + 4, y - 6]], LEAF) })
      vein(p, [[13, y - 4], [17, y], [15, y + 5]]); vein(p, [[17, y], [23, y + 1], [27, y + 5]]); vein(p, [[31, y - 5], [34, y], [40, y + 3], [44, y]]); vein(p, [[43, 28 + d], [46, 32 + d], [44, 36 + d]]); p.line(23, y - 5, 27, y - 3, lit(BARK, 0.7)); p.line(41, 24 + d, 42, 30 + d, lit(BARK, 0.7))
      before(p, q => { const x = 44, v = 12 + d; crown(q, x, v - 4); q.rect(x - 4, v + 4, 6, 5, lit(BARK, 0.8)); q.ellipse(x, v, 6, 6, ball(BARK, x, v, 6, 6)); q.poly([[x + 4, v - 1], [x + 9, v + 3], [x + 4, v + 4]], lit(BARK, 1.15)); q.rect(x + 2, v - 1, 3, 2, VEIN); q.rect(x + 3, v - 1, 1, 1, INK); q.line(x + 1, v - 3, x + 6, v - 2, lit(BARK, 0.45)); q.poly([[x - 4, v], [x - 9, v - 3], [x - 3, v + 3]], BARK); for (let i = 0; i < 4; i++) along(q, [x + 1 + i * 1.7, v + 4], [x + 3 + i * 1.5, v + 9], [x + 1 + i * 2 - s * 0.7, v + 15 - Math.abs(i - 1) * 2], 1.4, 0.7, i % 2 ? lit(BARK, 0.66) : lit(BARK, 1.25), 14) })
      before(p, q => tusk(q, 32 + s, 38 + d, 1)); before(p, q => arm(q, [37, 24 + d], [29, 30 + d], [32 + s, 36 + d], 1)); before(p, q => leaves(q, 37, 22 + d, -1)); return
    }
    const cx = 36, e = back ? -1 : 1, y = 42 + d
    if (!back) twigs(p, cx - 7, y - 4, -1, -s)
    hoof(p, [cx - 6, y], back ? s : -s, foot, 0.65, -1); hoof(p, [cx + 6, y], back ? -s : s, foot, 0.6, 1)
    if (back) {
      before(p, q => arm(q, [cx - 9, 23 + d], [cx - 17, 28 + d], [cx - 19, 18 + d], 1)); before(p, q => dragonfly(q, cx - 19, 15 + d, -1, step))
      before(p, q => { q.poly([[cx - 10, 20 + d], [cx + 10, 20 + d], [cx + 6, 38 + d], [cx - 6, 38 + d]], slab(BARK, cx - 10, 20)); q.line(cx, 22 + d, cx, 34 + d, lit(BARK, 0.66), 2) }); vein(p, [[cx - 7, 24 + d], [cx - 3, 28 + d], [cx - 5, 33 + d]]); vein(p, [[cx + 6, 23 + d], [cx + 4, 30 + d]])
      before(p, q => tusk(q, cx + 14, 39 + d + s, 1)); before(p, q => arm(q, [cx + 9, 23 + d], [cx + 15, 31 + d], [cx + 13, 37 + d + s], 0.88))
      before(p, q => { leaves(q, cx - 10, 21 + d, -1); leaves(q, cx + 10, 21 + d, 1) }); before(p, q => { crown(q, cx, 9 + d); for (const g of [-1, 1]) q.poly([[cx + g * 5, 11 + d], [cx + g * 11, 8 + d], [cx + g * 5, 15 + d]], BARK); q.ellipse(cx, 13 + d, 6.4, 6.4, ball(BARK, cx, 13, 6, 6)) }); vein(p, [[cx - 3, 10 + d], [cx, 13 + d], [cx - 1, 17 + d]])
      before(p, q => { q.ellipse(cx, y + 1, 10.5, 9.5, ball(RUMP, cx, y, 11, 10)) }); hoof(p, [cx - 6, y + 4], s, foot, 1, -1); hoof(p, [cx + 6, y + 4], -s, foot, 0.88, 1); vein(p, [[cx - 8, y - 2], [cx - 5, y + 2], [cx - 7, y + 7]]); vein(p, [[cx + 4, y - 5], [cx + 7, y], [cx + 5, y + 4]])
      before(p, q => twigs(q, cx - 1, y - 1, 1, s * 1.2)); return
    }
    before(p, q => { q.ellipse(cx, y, 10, 9, ball(RUMP, cx, y, 10, 9)) }); hoof(p, [cx - 6, y + 4], s, foot, 1, -1); hoof(p, [cx + 6, y + 4], -s, foot, 0.88, 1)
    before(p, q => { q.poly([[cx - 10, 20 + d], [cx + 10, 20 + d], [cx + 7, 32 + d], [cx + 6, 44 + d], [cx, 48 + d], [cx - 6, 44 + d], [cx - 7, 32 + d]], slab(BARK, cx - 10, 20)); for (const [u, v] of [[-3, 35], [2, 36], [-2, 40], [2, 41]]) q.rect(cx + u, v + d, 3, 1, lit(BARK, 0.68)) }); vein(p, [[cx - 7, 26 + d], [cx - 4, 31 + d], [cx - 6, 37 + d], [cx - 2, 43 + d]]); vein(p, [[cx + 6, 28 + d], [cx + 4, 33 + d], [cx + 6, 40 + d]]); vein(p, [[cx + 7, y], [cx + 9, y + 4]]); vein(p, [[cx - 9, y], [cx - 7, y + 5]])
    before(p, q => tusk(q, cx - 14, 39 + d + s, -1)); before(p, q => arm(q, [cx - 9, 23 + d], [cx - 15, 31 + d], [cx - 13, 37 + d + s], 1))
    before(p, q => arm(q, [cx + 9, 23 + d], [cx + 17, 28 + d], [cx + 19, 18 + d], 0.88)); before(p, q => dragonfly(q, cx + 19, 15 + d, e, step))
    before(p, q => { leaves(q, cx - 10, 21 + d, -1); leaves(q, cx + 10, 21 + d, 1) })
    before(p, q => {
      const v = 13 + d; crown(q, cx, v - 4); for (const g of [-1, 1]) q.poly([[cx + g * 5, v - 2], [cx + g * 11, v - 5], [cx + g * 5, v + 2]], g < 0 ? BARK : lit(BARK, 0.8)); q.ellipse(cx, v, 6.4, 6.4, ball(BARK, cx, v, 6, 6))
      for (const i of [-2, 2, -1, 1, 0]) along(q, [cx + i * 1.7, v + 4], [cx + i * 2.8, v + 9], [cx + i * 1.9 - s * 0.7, v + 17 - Math.abs(i) * 2.5], 1.5, 0.7, i % 2 ? lit(BARK, 0.66) : lit(BARK, 1.25), 16)
      for (const g of [-1, 1]) { q.rect(g < 0 ? cx - 4 : cx + 2, v - 1, 2, 2, VEIN); q.line(cx + g * 5 - (g > 0 ? 1 : 0), v - 3, cx + g * 1 - (g > 0 ? 1 : 0), v - 2, lit(BARK, 0.45)) } q.rect(cx - 1, v, 2, 4, lit(BARK, 1.2))
    })
  } },
} satisfies Record<string, Beast>
