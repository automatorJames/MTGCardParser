import { type Fill, hex, lit, Pixels } from '../pixels.ts'
import { ball, type Beast, type BeastView, INK, legs, orb, sink, slab, WHITE } from './tools.ts'

type Pt = [number, number]
type Round = [x: number, y: number, r: number]

/** A tapering, bending thing through several points, round all along: as thick as asked at each. */
const taper = (p: Pixels, at: Round[], f: Fill) => at.forEach(([x, y, r], i) => {
  const [u, v, q] = at[i - 1] ?? [x, y, r], n = Math.max(1, Math.ceil(Math.hypot(x - u, y - v)))
  for (let k = 0; k <= n; k++) { const t = k / n; p.ellipse(u + (x - u) * t, v + (y - v) * t, q + (r - q) * t, q + (r - q) * t, f) }
})
/** The points of a bent stroke from one place to another, drawn toward a third, thinning as it goes. */
const curve = (a: Pt, by: Pt, b: Pt, from: number, to: number, n = 12): Round[] => Array.from({ length: n + 1 }, (_, i) => { const t = i / n; return [(1 - t) ** 2 * a[0] + 2 * t * (1 - t) * by[0] + t * t * b[0], (1 - t) ** 2 * a[1] + 2 * t * (1 - t) * by[1] + t * t * b[1], from + (to - from) * t] })
/** Something in front of what is painted already, with a dark edge where the two meet to tell them apart. */
const before = (p: Pixels, draw: (q: Pixels) => void) => {
  const q = new Pixels(p.w, p.h), own = new Pixels(p.w, p.h)
  draw(q); own.data.set(q.data); q.outline()
  for (let y = 0; y < q.h; y++) for (let x = 0; x < q.w; x++) if (own.solid(x, y) || (q.solid(x, y) && p.solid(x, y))) { const k = (y * q.w + x) * 4; p.set(x, y, [q.data[k], q.data[k + 1], q.data[k + 2]]) }
}

/** Where Volrath's own eyes are, by view and step. */
const glare = (view: BeastView, step: number): Pt[] => { const d = sink(step); return view === 'side' ? [[33, 14 + d]] : view === 'back' ? [] : [[25, 14 + d], [30, 14 + d]] }

const RED = hex('#c4452c'), BONE = hex('#ead9b0'), CREAM = hex('#eec08e'), GUM = hex('#5a1420')
/** A head of the Hydra's in profile, its snout one way and its long ringed horns the other; or what is left of one. */
const snake = (q: Pixels, x: number, y: number, dir: number, tone: number, open: number, dead = false) => {
  const f = lit(dead ? hex('#e6dcd4') : RED, tone), horn = lit(BONE, tone), X = (u: number) => (dir > 0 ? x + u : x - u)
  const at = (u: number, v: number, w: number, h: number, c: Fill) => q.rect(dir > 0 ? x + u : x - u - w + 1, y + v, w, h, c)
  for (const [v, l] of [[-3, 0], [-1, 1]]) for (let i = 0; i < 10 - l * 2; i++) at(-3 - i, v - Math.floor(i * 0.7), 1, i < 3 ? 3 : i < 8 - l * 2 ? 2 : 1, i % 3 === 2 ? lit(horn, 0.7) : horn)
  if (!dead) q.poly([[X(-2), y - 3], [X(-7), y + 1], [X(-4), y + 1], [X(-6), y + 5], [X(-1), y + 4]], lit(f, 0.72))
  if (open) { q.poly([[X(0), y + 2], [X(9), y + 3 + open], [X(8), y + 5 + open], [X(0), y + 5]], lit(f, 0.8)); q.poly([[X(1), y + 1], [X(9), y + 2], [X(8), y + 3 + open], [X(1), y + 4]], dead ? INK : GUM) }
  q.ellipse(x + 0.5, y, 4.5, 4.2, f)
  q.poly([[X(1), y - 4], [X(6), y - 2], [X(10), y], [X(10), y + 2], [X(1), y + 3]], (_, b) => (b < y - 1 ? lit(f, 1.2) : f))
  if (!open) q.poly([[X(0), y + 2], [X(9), y + 3], [X(7), y + 5], [X(0), y + 5]], lit(f, 0.8))
  for (const u of [3, 5, 7, 9]) at(u, 2, 1, u === 9 ? 2 : 1, WHITE)
  if (open) for (const u of [4, 7]) at(u, 2 + open + (u > 5 ? 1 : 0), 1, 1, WHITE)
  at(1, -2, 3, 3, dead ? INK : lit(f, 0.45)); if (!dead) { at(1, -1, 2, 1, WHITE); at(2, -2, 1, 1, WHITE) }
  at(8, 0, 1, 1, lit(f, 0.4))
}
/** One of its necks, bent from the shoulders to a head, ringed and pale below; bare bones where that head is gone. */
const neck = (q: Pixels, a: Pt, by: Pt, b: Pt, tone: number, dead = false, plain = false) => {
  const at = curve(a, by, b, 4.2, 2.8, 16)
  if (dead) { const half = at.slice(0, 7); taper(q, half, lit(RED, tone * 0.8)); q.line(...(at[6].slice(0, 2) as Pt), ...(at[11].slice(0, 2) as Pt), lit(BONE, tone * 0.8), 2); at.slice(7).forEach(([x, y], i) => { q.rect(x, y, 2, 2, lit(BONE, tone)); if (i % 2 === 0) q.rect(x - 2, y, 6, 1, lit(BONE, tone * 0.85)) }); return }
  taper(q, at, lit(RED, tone)); taper(q, at.map(([x, y, r]) => [x - 0.7, y - 0.7, r * 0.6]), lit(RED, tone * 1.14))
  if (!plain) { const low = at.map(([x, y, r]) => [x + (b[0] > a[0] + 4 ? 0.4 : b[0] < a[0] - 4 ? -0.4 : 0) * r, y + r * 0.45, r * 0.55] as Round); taper(q, low, lit(CREAM, tone)) }
  at.forEach(([x, y, r], i) => { if (i % 3 === 1) q.rect(x - r * 0.6, y + (plain ? 0 : r * 0.3), r * 1.2, 1, lit(plain ? RED : CREAM, tone * 0.72)) })
}

const BUBBLE = hex('#2f9a6c')
/** A wet green blister with the light in it. */
const blister = (q: Pixels, x: number, y: number, r: number) => { q.ellipse(x, y, r, r, ball(BUBBLE, x, y, r, r)); q.rect(x - r * 0.45, y - r * 0.5, r > 2.6 ? 2 : 1, 1, hex('#d6ffe6')) }

/** Nemesis. */
export const NEMESIS = {
  /** A stern woman in a pale headcloth and an orange coat hemmed with green, a fork-headed pole in one hand and a sickle on a long chain in the other. */
  linSivvi: { w: 60, h: 58, body: 33, paint(p, view, step) {
    const cx = 30, foot = 56, s = legs(step), d = sink(step), back = view === 'back', side = view === 'side'
    const skin = hex('#e2ac86'), cloth = hex('#f0e8d6'), dim = lit(cloth, 0.76), band = hex('#b49a72'), black = hex('#2b2230'), coat = hex('#d07a2c'), green = hex('#3f7a44'), brown = hex('#6b3d2a'), leather = hex('#4a2f2c'), iron = hex('#6c6a78'), bright = hex('#aeb4c2'), sash = hex('#2e3f63'), bronze = hex('#c09048')
    const top = 25 + d, pole = (x: number) => {
      p.rect(x, 9, 2, foot - 9, slab(brown, x, 2)); for (const y of [18, 38]) p.rect(x - 1, y, 4, 1, iron)
      p.poly([[x - 1, 2], [x + 3, 2], [x + 2, 10], [x, 10]], iron); p.set(x, 1, bright); p.set(x, 2, bright); p.set(x, 3, bright)
      for (const e of [-1, 1]) { const u = x + (e > 0 ? 1 : 0); taper(p, curve([u, 9], [u + e * 6, 9], [u + e * 7, 2], 1.6, 0.6), iron); taper(p, curve([u + e * 2, 8], [u + e * 6, 8], [u + e * 7, 3], 0.6, 0.5), bright) }
      p.poly([[x - 2, foot - 4], [x + 4, foot - 4], [x + 1, foot + 1]], iron)
    }
    const sickle = (x: number, y: number, e: number, hip: Pt) => {
      const sway = s * 3
      curve([x + 1, y + 3], [x + e * 7 + sway, y + 24], hip, 1, 1, 26).forEach(([u, v], i) => p.set(u, v, i % 2 ? bright : iron))
      p.rect(x, y - 4, 2, 9, leather); p.rect(x, y - 4, 2, 1, bronze)
      const moon = curve([x + 1, y - 4], [x + e * 13, y - 9], [x + e * 2, y - 18], 0, 0, 20); moon.forEach((m, i) => { m[2] = 0.7 + 1.5 * Math.sin(i * Math.PI / 20) }); taper(p, moon, iron); taper(p, moon.slice(3, 18).map(([u, v]) => [u + e * 0.8, v + 0.4, 0.6] as Round), bright)
    }
    const arm = (at: Round[], tone: number) => { taper(p, at, lit(skin, tone)); const [a, b] = [at[1], at[2]]; taper(p, [[a[0] + (b[0] - a[0]) * 0.35, a[1] + (b[1] - a[1]) * 0.35, 2], [a[0] + (b[0] - a[0]) * 0.75, a[1] + (b[1] - a[1]) * 0.75, 1.9]], lit(leather, tone)) }
    const fist = (x: number, y: number, tone: number) => p.rect(x - 1, y - 1, 4, 3, lit(skin, tone))
    const boot = (x: number, up: number, tone: number, toe = 0) => { p.rect(x, 40, 4, foot - 46 + 1 - up, lit(coat, tone * 0.86)); p.rect(x, foot - 6 - up, 4, 6, lit(brown, tone)); p.rect(x, foot - 6 - up, 4, 1, lit(leather, tone)); if (toe) p.rect(x + 4, foot - 2 - up, toe, 2, lit(brown, tone)) }
    if (side) {
      const x = cx - 1, px = cx + 13 - s
      pole(px)
      arm([[x + 2, top + 3, 2.2], [x + 7, top + 8, 1.9], [px, top + 7, 1.6]], 0.78); fist(px, top + 6, 0.85)
      for (const [e, tone] of [[-1, 0.74], [1, 1]]) { const k = s * e; p.poly([[x - 3, 39], [x + 3, 39], [x + 2 + k * 4, foot - 5], [x - 2 + k * 4, foot - 5]], lit(coat, tone * 0.86)); p.rect(x - 2 + k * 5, foot - 6 - (k < 0 ? 1 : 0), 4, 6, lit(brown, tone)); p.rect(x + 2 + k * 5, foot - 2 - (k < 0 ? 1 : 0), 2, 2, lit(brown, tone)) }
      p.poly([[x - 4, top + 9], [x + 4, top + 9], [x + 7 + s, 45], [x - 7 + s, 46]], slab(coat, x - 7, 14)); p.line(x - 7 + s, 45, x + 6 + s, 44, green, 1); p.line(x + 3, top + 11, x + 6 + s, 44, green); for (let i = 0; i < 4; i++) p.rect(x - 5 + i * 2 + s, 41, 1, 3, brown)
      p.poly([[x - 4, top], [x + 3, top], [x + 5, top + 5], [x + 3, top + 10], [x - 4, top + 10]], slab(coat, x - 4, 9)); p.line(x + 3, top, x + 3, top + 9, green); p.rect(x - 4, top + 9, 8, 2, leather); p.rect(x + 2, top + 9, 2, 2, bronze); p.rect(x - 3, top + 11, 4, 4, brown)
      p.rect(x - 2, top - 3, 4, 4, lit(skin, 0.8))
      p.poly([[x - 4, 13 + d], [x - 8 - s, 24 + d], [x - 9 - s, 30 + d], [x - 4, 29 + d], [x + 1, 22 + d]], slab(dim, x - 9, 9)); p.poly([[x - 3, 20 + d], [x + 2, 18 + d], [x, 28 + d], [x - 4, 29 + d]], black)
      p.rect(x - 4, 13 + d, 9, 11, skin); p.rect(x + 5, 19 + d, 1, 2, skin); p.rect(x - 4, 17 + d, 5, 7, black); p.rect(x + 1, 17 + d, 1, 3, black)
      p.poly([[x - 6, 17 + d], [x - 5, 11 + d], [x - 1, 8 + d], [x + 3, 9 + d], [x + 6, 13 + d], [x + 6, 16 + d]], ball(cloth, x, 13 + d, 6, 5)); p.rect(x - 5, 14 + d, 11, 2, band); for (let i = 0; i < 5; i++) p.set(x - 4 + i * 2, 14 + d, cloth)
      p.rect(x + 2, 17 + d, 3, 1, black); p.rect(x + 3, 18 + d, 1, 2, INK); p.rect(x + 3, 22 + d, 2, 1, hex('#9c3f3c'))
      const hx = x - 13 - s, hy = top + 4 - s
      before(p, q => { taper(q, [[x - 1, top + 3, 2.6], [x - 7, top + 8, 2.1], [hx + 1, hy, 1.8]], skin); taper(q, [[x - 9, top + 7, 2.1], [hx + 3, hy + 1, 2]], leather); q.ellipse(x - 1, top + 2, 3.6, 3, ball(brown, x - 1, top + 2, 4, 3)) })
      sickle(hx, hy, -1, [x - 2, top + 12]); fist(hx, hy, 1.05)
      return
    }
    const e = back ? -1 : 1, px = cx + e * 14 - (back ? 1 : 0), hx = cx - e * 15 - (back ? 1 : 0), hy = top + 1 - s
    pole(px)
    if (!back) p.poly([[cx - 7, 14 + d], [cx + 7, 14 + d], [cx + 10, 28 + d], [cx - 10, 28 + d]], dim)
    boot(cx - 5, s > 0 ? 2 : 0, 1); boot(cx + 1, s < 0 ? 2 : 0, 0.8)
    p.poly([[cx - 5, top + 9], [cx + 5, top + 9], [cx + 9, 45], [cx - 9, 45]], slab(coat, cx - 9, 18)); p.rect(cx - 8, 44, 17, 1, green); for (let i = 0; i < 3; i++) { p.rect(cx - 7 + i * 2, 40, 1, 3, brown); p.rect(cx + 3 + i * 2, 40, 1, 3, brown) }
    p.poly([[cx - 7, top], [cx + 7, top], [cx + 5, top + 10], [cx - 5, top + 10]], slab(coat, cx - 7, 14))
    if (back) p.rect(cx - 1, top + 2, 1, 42 - top, green)
    else { p.poly([[cx - 2, top], [cx + 2, top], [cx + 1, top + 5], [cx - 1, top + 5]], lit(skin, 0.86)); p.poly([[cx - 1, top + 12], [cx + 1, top + 12], [cx + 4, 45], [cx - 4, 45]], sash); p.line(cx - 3, top, cx - 1, top + 9, green); p.line(cx + 2, top, cx, top + 9, green); p.line(cx - 1, top + 11, cx - 4, 44, green); p.line(cx + 1, top + 11, cx + 4, 44, green) }
    p.rect(cx - 5, top + 9, 10, 2, leather); if (!back) p.rect(cx - 2, top + 9, 4, 3, bronze); p.rect(cx - 7, top + 11, 4, 4, brown); p.rect(cx + 4, top + 11, 3, 4, lit(brown, 0.8))
    arm([[cx + e * 7, top + 3, 2.2], [cx + e * 10, top + 9, 1.9], [px, top + 7, 1.6]], back ? 1 : 0.84); fist(px, top + 6, back ? 1 : 0.9)
    arm([[cx - e * 7, top + 3, 2.2], [cx - e * 12, top + 8, 2], [hx + 1, hy + 1, 1.7]], back ? 0.84 : 1)
    sickle(hx, hy, -e, [cx - e * 5, top + 12]); fist(hx, hy, back ? 0.9 : 1.05)
    for (const u of [-1, 1]) p.ellipse(cx + u * 7, top + 2, 3.4, 2.8, ball(lit(brown, u < 0 ? 1 : 0.84), cx + u * 7, top + 2, 4, 3))
    if (back) { p.poly([[cx - 5, 14 + d], [cx + 5, 14 + d], [cx + 8 + s, 31 + d], [cx + 1, 29 + d], [cx - 7 + s, 32 + d]], (a, b) => ((a - cx) * 14 / b % 4 > 2.4 ? dim : lit(cloth, a > cx + 3 ? 0.82 : 0.96))); p.poly([[cx - 6, 18 + d], [cx - 6, 11 + d], [cx - 3, 9 + d], [cx + 3, 9 + d], [cx + 6, 11 + d], [cx + 6, 18 + d]], ball(cloth, cx, 13 + d, 6, 6)); p.rect(cx - 6, 14 + d, 12, 2, band); for (let i = 0; i < 6; i++) p.set(cx - 5 + i * 2, 14 + d, cloth); return }
    p.rect(cx - 5, 14 + d, 10, 9, skin); p.rect(cx - 3, 23 + d, 6, 2, skin); p.rect(cx - 2, 25 + d, 4, 1, lit(skin, 0.75)); p.rect(cx + 3, 16 + d, 2, 7, lit(skin, 0.84))
    p.rect(cx - 5, 16 + d, 10, 1, black); p.rect(cx - 6, 16 + d, 2, 5, black); p.rect(cx + 4, 16 + d, 3, 12, black); p.rect(cx + 3, 16 + d, 1, 3, black); p.rect(cx + 6, 20 + d, 1, 8, lit(black, 1.3))
    p.poly([[cx - 7, 16 + d], [cx - 6, 11 + d], [cx - 3, 9 + d], [cx + 3, 9 + d], [cx + 6, 11 + d], [cx + 7, 16 + d]], ball(cloth, cx, 13 + d, 7, 5)); p.rect(cx - 6, 14 + d, 12, 2, band); for (let i = 0; i < 6; i++) p.set(cx - 5 + i * 2, 14 + d, cloth)
    p.line(cx - 4, 17 + d, cx - 2, 18 + d, black); p.line(cx + 2, 17 + d, cx, 18 + d, black); p.rect(cx - 3, 19 + d, 1, 2, INK); p.rect(cx + 1, 19 + d, 1, 2, INK); p.set(cx - 4, 19 + d, WHITE); p.set(cx, 19 + d, WHITE); p.rect(cx - 2, 23 + d, 3, 1, hex('#9c3f3c'))
  } },

  /** A pink imp that is mostly one great eye, on tiptoe in shorts too big for it, its hair of white light standing on end. */
  sneakyHomunculus: { w: 60, h: 50, body: 33, glow: 0.2, paint(p, view, step) {
    const cx = 30, foot = 46, s = legs(step), d = sink(step), back = view === 'back', side = view === 'side'
    const pink = hex('#e59a98'), dim = lit(pink, 0.72), claw = hex('#c8545c'), pants = hex('#3f4a34'), dark = lit(pants, 0.66), fluff = hex('#6b7850'), cuff = hex('#2f2a34'), star = hex('#e8d48a'), iris = hex('#6d7fd0'), hy = 17 + d
    const hand = (q: Pixels, x: number, y: number, dir: number, tone: number, down = 5) => { q.ellipse(x, y, 2.2, 2, lit(pink, tone)); for (const [u, v] of [[-2, down - 1], [0, down], [2, down - 1]]) q.line(x + u * 0.6 - 0.5, y + 1, x + u + dir - 0.5, y + v, lit(claw, tone)) }
    const reach = (q: Pixels, at: Round[], tone: number) => { taper(q, at, lit(pink, tone)); const [[a, b], [u, v]] = [at[1], at[2]]; taper(q, [[a + (u - a) * 0.5, b + (v - b) * 0.5, 2.1], [a + (u - a) * 0.8, b + (v - b) * 0.8, 2.1]], lit(cuff, tone)) }
    const tail = (q: Pixels, x: number, y: number, dir: number) => taper(q, [...curve([x, y], [x + dir * 7, y + 9], [x + dir * 13, y + 5 - s], 2.4, 1.6), ...curve([x + dir * 13, y + 5 - s], [x + dir * 17, y + 1 - s], [x + dir * 12.5, y - s], 1.6, 0.8, 8)], (_, b) => (b > y + 5 ? dim : pink))
    const feeler = (x: number, y: number, dx: number) => { taper(p, curve([x, y], [x + dx * 0.2, y - 4], [x + dx, y - 5 + (step === 2 ? 1 : 0)], 1, 0.6), claw) }
    const badge = (q: Pixels, x: number, y: number) => { q.set(x, y - 1, star); q.rect(x - 2, y, 5, 1, star); q.rect(x - 1, y + 1, 3, 1, star); q.set(x - 2, y + 2, star); q.set(x + 2, y + 2, star) }
    if (side) {
      const x = cx - 2
      tail(p, x - 4, 36, -1)
      reach(p, [[x + 3, 28 + d, 2], [x + 11, 33 + d - s, 1.7], [x + 18, 30 + d - s, 1.5]], 0.78); hand(p, x + 19, 30 + d - s, 1, 0.8)
      for (const [e, tone] of [[-1, 0.72], [1, 1]]) {
        const k = s * e, up = k < 0 ? 2 : 0, fx = x - 2 + k * 6
        before(p, q => { q.line(x - 2 + k * 3, 38, fx, foot - 2 - up, lit(pink, tone), 3); q.rect(fx, foot - 2 - up, 5, 2, lit(pink, tone)); q.rect(fx + 5, foot - 1 - up, 2, 1, lit(claw, tone)); q.poly([[x - 5, 31], [x + 4, 31], [x + 3 + k * 3, 40 - up], [x - 5 + k * 3, 40 - up]], lit(pants, tone)); for (let i = 0; i < 4; i++) q.rect(x - 5 + k * 3 + i * 2, 40 - up, 1, 1, lit(fluff, tone)) })
      }
      p.poly([[x - 2, 23 + d], [x + 6, 22 + d], [x + 5, 32], [x - 5, 32]], ball(pink, x, 27, 7, 7)); p.rect(x - 5, 31, 10, 2, cuff); p.rect(x + 3, 31, 2, 2, star); for (let i = 0; i < 5; i++) p.rect(x - 5 + i * 2, 30, 1, 1, fluff); badge(p, x - 2, 35)
      feeler(x + 1, hy - 7, -5)
      p.ellipse(x + 5, hy, 10, 8.8, ball(pink, x + 5, hy, 10, 9)); p.poly([[x + 5, hy + 4], [x + 14, hy + 4], [x + 12, hy + 9], [x + 3, hy + 9]], dim)
      p.poly([[x + 5, hy + 6], [x + 15, hy + 5], [x + 13, hy + 9], [x + 6, hy + 8]], GUM); for (const u of [6, 8, 10, 12]) { p.rect(x + u, hy + 5, 1, 2, WHITE); p.set(x + u + 1, hy + 8, WHITE) }
      p.ellipse(x + 9.5, hy - 0.5, 6.4, 6, claw); p.ellipse(x + 10, hy, 5.8, 5.2, WHITE); p.ellipse(x + 13, hy + 0.5, 2.8, 3.2, iris); p.rect(x + 13, hy - 1, 2, 3, INK); p.set(x + 12, hy - 1, WHITE)
      p.poly([[x + 4, hy - 4], [x + 9, hy - 7], [x + 15, hy - 4], [x + 15, hy - 2], [x + 4, hy - 2]], (_, b) => (b === hy - 3 ? claw : pink)); feeler(x + 8, hy - 8, 4)
      before(p, q => { reach(q, [[x + 1, 26 + d, 2.4], [x - 8, 24 + d, 2], [x - 15, 28 + d + s, 1.6]], 1); hand(q, x - 16, 29 + d + s, -1, 1) })
      return
    }
    tail(p, cx + (back ? -6 : 6), 36, back ? -1 : 1)
    for (const [e, tone] of [[-1, 1], [1, 0.82]]) {
      const up = s * e < 0 ? 3 : 0, x = cx + e * 5
      p.rect(x - 1.5, 38, 3, foot - 39 - up, lit(pink, tone)); p.rect(x - 2, foot - 2 - up, 5, 2, lit(pink, tone)); if (!back) for (const u of [-2, 0, 2]) p.rect(x + u, foot - 1 - up, 1, 1, lit(claw, tone))
      p.poly([[cx, 31], [cx + e * 7, 31], [cx + e * 9, 40 - up], [cx + e * 1, 40 - up]], lit(pants, tone)); for (let i = 0; i < 4; i++) p.rect(cx + e * (2 + i * 2) - (e > 0 ? 0 : 1), 40 - up, 1, 1, lit(fluff, tone))
    }
    p.line(cx - 1, 34, cx - 1, 39, dark, 2); badge(p, cx - 5, 35)
    p.poly([[cx - 6, 23 + d], [cx + 6, 23 + d], [cx + 6, 32], [cx - 6, 32]], ball(pink, cx, 27, 7, 7)); if (back) for (let i = 0; i < 4; i++) p.rect(cx - 1, 24 + d + i * 2, 2, 1, dim); else { p.line(cx - 3, 28 + d, cx - 1, 29 + d, dim); p.line(cx + 2, 28 + d, cx, 29 + d, dim) }
    p.rect(cx - 7, 31, 14, 2, cuff); if (!back) { p.rect(cx - 2, 30, 4, 4, star); p.rect(cx - 1, 31, 2, 2, cuff) } for (let i = 0; i < 7; i++) if (back || i < 2 || i > 4) p.rect(cx - 7 + i * 2, 30, 1, 1, fluff)
    feeler(cx - 5, hy - 7, -5); feeler(cx + 4, hy - 7, 5)
    p.ellipse(cx, hy, 11.5, 9, ball(pink, cx, hy, 11.5, 9))
    if (back) { for (const [x, y] of [[-5, -3], [2, -5], [5, 1], [-2, 3], [-7, 2]]) p.rect(cx + x, hy + y, 2, 1, dim) }
    else {
      p.poly([[cx - 9, hy + 4], [cx + 9, hy + 4], [cx + 6, hy + 10], [cx - 6, hy + 10]], dim); p.poly([[cx - 8, hy + 5], [cx + 8, hy + 5], [cx + 5, hy + 9], [cx - 5, hy + 9]], GUM); for (let i = 0; i < 6; i++) { p.rect(cx - 6 + i * 2 + (i > 2 ? 1 : 0), hy + 5, 1, 2, WHITE); if (i && i < 5) p.set(cx - 5 + i * 2, hy + 8, WHITE) }
      const look = [0, 2.5, 0, -2.5][step]
      p.ellipse(cx, hy - 1, 8.6, 6.6, claw); p.ellipse(cx, hy - 0.5, 7.8, 5.8, WHITE); p.ellipse(cx + look, hy, 3.4, 3.4, iris); p.rect(cx + look - 1, hy - 1, 2, 3, INK); p.set(cx + look - 2, hy - 1, WHITE)
      p.poly([[cx - 8, hy - 3], [cx - 5, hy - 7], [cx + 5, hy - 7], [cx + 8, hy - 3]], pink); p.rect(cx - 7, hy - 3, 14, 1, claw)
    }
    for (const e of [-1, 1]) { const v = e * s * 1.5; before(p, q => { reach(q, [[cx + e * 7, 29 + d, 2], [cx + e * 15, 26 + d - v, 1.9], [cx + e * 19, 31 + d - v, 1.6]], e < 0 ? 1 : 0.86); hand(q, cx + e * 19, 32 + d - v, 0, e < 0 ? 1 : 0.86) }) }
  }, spark(p, _view, step) {
    // Three rings, each growing only from the last, so that it stands out in tufts.
    const pale = hex('#e6f6ff'), blue = hex('#8fc4ee')
    for (const ring of [0, 1, 2]) {
      const was = new Pixels(p.w, p.h); was.data.set(p.data)
      for (let y = 1; y < p.h - 1; y++) for (let x = 1; x < p.w - 1; x++) {
        if (was.solid(x, y) || !(was.solid(x + 1, y) || was.solid(x - 1, y) || was.solid(x, y + 1) || was.solid(x, y - 1))) continue
        const tuft = (x * 7 + y * 11 + step * 4) % 9
        if (ring === 0 || tuft < 5 - ring * 2) p.set(x, y, ring === 2 || (ring === 0 && tuft > 6) ? blue : pale)
      }
    }
  } },

  /** The shapeshifter: blue and sinewed, arms crossed, with green eyes in a high collar, and out of one shoulder another of his faces screaming to be let go. */
  volrath: { w: 66, h: 60, body: 34, paint(p, view, step) {
    const cx = view === 'side' ? 29 : 28, foot = 58, s = legs(step), d = sink(step), back = view === 'back', side = view === 'side'
    const blue = hex('#6d97dc'), hi = hex('#a8caf6'), violet = hex('#6c5e9c'), deep = hex('#443b70'), plate = hex('#4d5590'), edge = hex('#8fb4ee'), top = 24 + d, bite = step === 1 ? 4 : step === 3 ? 1 : 2
    const flesh = (q: Pixels, at: Round[], tone = 1) => { taper(q, at, lit(violet, tone)); taper(q, at.map(([x, y, r]) => [x - r * 0.15, y - r * 0.3, r * 0.75] as Round), lit(blue, tone)); taper(q, at.map(([x, y, r]) => [x - r * 0.3, y - r * 0.55, r * 0.3] as Round), lit(hi, tone)) }
    const feeler = (x: number, y: number, dir: number, len: number, n: number, tone: number) => { const w = Math.sin(step * 1.57 + n * 2) * 3; flesh(p, [...curve([x, y], [x + dir * len * 0.7, y + 5 + w], [x + dir * len, y - 1 - w], 2, 1.2), ...curve([x + dir * len, y - 1 - w], [x + dir * (len + 2), y - 5 - w], [x + dir * (len - 2), y - 5 - w], 1.2, 0.7, 5)], tone) }
    const other = (x: number, y: number, dir: number) => before(p, q => {
      const X = (u: number) => x + dir * u
      taper(q, curve([X(-2), y - 3], [X(-6), y - 11], [X(-13), y - 9], 3.4, 0.8), blue); taper(q, curve([X(-2), y - 5], [X(-6), y - 12], [X(-12), y - 9.6], 1.2, 0.5), hi)
      q.poly([[X(0), y + 2], [X(8), y + 4 + bite], [X(6), y + 7 + bite], [X(-2), y + 6]], violet); q.poly([[X(1), y], [X(8), y + 2], [X(7), y + 5 + bite], [X(0), y + 4]], hex('#2a1838'))
      q.ellipse(x, y - 1, 5, 4.8, ball(blue, x, y - 1, 5, 5)); q.poly([[X(1), y - 5], [X(6), y - 3], [X(9), y + 1], [X(8), y + 3], [X(1), y + 3]], (_, b) => (b < y - 2 ? hi : blue))
      for (const u of [3, 5, 7]) { q.rect(X(u), y + 3, 1, 2, WHITE); q.rect(X(u - 1), y + 3 + bite, 1, 1, WHITE) }
      q.ellipse(X(2.5), y - 1, 2.6, 2.2, deep); q.rect(X(3) - 1, y - 2, 3, 2, INK); q.set(X(3), y - 1, hex('#d8ecff')); q.line(X(-3), y - 1, X(-1), y + 4, violet); q.line(X(-1), y + 2, X(2), y + 5 + bite, blue); q.line(X(7), y - 1, X(8), y + 1, deep)
      curve([X(4), y + 4 + bite * 0.5], [X(9), y + 5 + bite], [X(10), y + 9 + bite - s], 1, 1, 10).forEach(([u, v]) => q.set(u, v, hex('#c98ad8')))
    })
    const horn = (q: Pixels, x: number, y: number, dir: number, tone: number) => { for (const [u, v, w] of [[0, 0, 9], [-3, -2, 7]]) taper(q, curve([x + dir * u, y + v], [x + dir * (u + 6), y + v], [x + dir * (u + 6), y + v - w], 2, 0.5), lit(plate, tone)); q.line(x + dir * 2, y - 2, x + dir * 5, y - 5, lit(edge, tone)) }
    const leg = (x: number, k: number, tone: number, toe: number) => {
      const up = k < 0 ? 2 : 0, u = side ? k * 5 : 0
      p.poly([[x - 4, 41], [x + 4, 41], [x + 3 + u * 0.7, 50 - up], [x - 3 + u * 0.7, 50 - up]], slab(lit(deep, tone), x - 4, 8))
      p.poly([[x - 3 + u * 0.7, 47 - up], [x + 4 + u * 0.7, 47 - up], [x + 3 + u, foot - up], [x - 3 + u, foot - up]], slab(lit(plate, tone), x - 3 + u, 7)); p.rect(x - 3 + u * 0.7, 47 - up, 7, 1, lit(edge, tone)); p.rect(x - 1 + u * 0.8, 51 - up, 1, 5, lit(edge, tone * 0.8)); p.poly([[x - 3 + u * 0.7, 49 - up], [x + 0.5 + u * 0.7, 43 - up], [x + 4 + u * 0.7, 49 - up]], lit(plate, tone * 1.12)); p.rect(x + u * 0.7, 45 - up, 1, 3, lit(edge, tone)); if (toe) p.rect(x + 3 + u, foot - 3 - up, toe, 3, lit(plate, tone)); else p.rect(x - 4, foot - 2 - up, 8, 2, lit(plate, tone * 0.85))
    }
    if (side) {
      feeler(cx - 4, 38, -1, 14, 0, 0.8); leg(cx, -s, 0.72, 3); leg(cx, s, 1, 3); feeler(cx - 5, 41, -1, 10, 1, 1)
      const nx = cx + 22, ny = 21 + d - s
      flesh(p, curve([cx + 2, top + 7], [cx + 16, top + 13], [nx - 2, ny + 4], 5.5, 3)); for (const t of [0.35, 0.55, 0.75]) { const [x, y] = curve([cx + 2, top + 7], [cx + 16, top + 13], [nx - 2, ny + 4], 5, 3, 20)[Math.round(t * 20)]; p.line(x, y - 2, x + 2, y + 2, violet) }
      feeler(cx + 5, 39, 1, 15, 2, 1)
      p.poly([[cx - 7, top], [cx + 4, top], [cx + 6, top + 6], [cx + 4, 42], [cx - 4, 42], [cx - 7, top + 8]], ball(blue, cx, top + 7, 8, 10)); p.poly([[cx - 5, 39], [cx + 5, 39], [cx + 6, 45], [cx, 48], [cx - 6, 45]], plate); p.rect(cx - 5, 39, 10, 1, edge)
      horn(p, cx - 5, top + 3, -1, 0.9); for (let i = 0; i < 3; i++) p.poly([[cx - 6, top + 5 + i * 4], [cx - 10, top + 5 + i * 4], [cx - 6, top + 8 + i * 4]], plate)
      p.rect(cx - 3, top - 4, 6, 5, violet)
      p.ellipse(cx + 0.5, 13 + d, 6.5, 6.8, ball(blue, cx, 13 + d, 7, 7)); p.poly([[cx - 1, 13 + d], [cx + 7, 13 + d], [cx + 6, 21 + d], [cx + 3, 23 + d], [cx - 1, 20 + d]], blue); p.rect(cx + 6, 15 + d, 2, 3, blue); p.line(cx - 4, 8 + d, cx + 3, 7 + d, hi); p.line(cx - 1, 7 + d, cx + 5, 11 + d, violet); p.line(cx + 2, 13 + d, cx + 6, 14 + d, deep); p.rect(cx + 4, 20 + d, 3, 1, deep); p.line(cx + 1, 17 + d, cx + 3, 21 + d, violet)
      before(p, q => { q.poly([[cx - 7, top + 5], [cx - 9, 13 + d], [cx - 5, 17 + d], [cx, 20 + d], [cx + 5, 22 + d], [cx + 4, top + 5]], plate); q.line(cx - 8, 14 + d, cx - 4, 18 + d, edge); q.line(cx - 4, 18 + d, cx + 4, 22 + d, edge) })
      other(nx, ny, 1)
      before(p, q => { flesh(q, [[cx - 2, top + 5, 3.8], [cx - 1, top + 12, 3], [cx + 7, top + 12, 2.4]]); q.rect(cx + 6, top + 10, 4, 4, blue) }); before(p, q => q.ellipse(cx - 2, top + 3, 4.6, 3.6, ball(plate, cx - 2, top + 3, 5, 4))); p.line(cx - 5, top + 2, cx, top + 1, edge)
      return
    }
    const e = back ? -1 : 1, body = back ? 66 - cx : cx, nx = body + e * 20, ny = 17 + d - s
    const at = (u: number) => body + u
    feeler(at(-5), 40, -1, 15, 0, 1); feeler(at(5), 40, 1, 15, 1, 0.86)
    leg(at(-5), -s, 1, 0); leg(at(5), s, 0.78, 0)
    const root: [Pt, Pt, Pt] = [[at(e * 5), top + 6], [at(e * 17), top + 10], [nx - e * 2, ny + 4]]
    flesh(p, curve(...root, 5.5, 3)); for (const i of [9, 12, 15]) { const [x, y] = curve(...root, 5, 3, 20)[i]; p.line(x, y - 2, x + e * 2, y + 2, violet) }
    if (back) other(nx, ny, e)
    p.poly([[at(-11), top + 2], [at(-7), top - 1], [at(7), top - 1], [at(11), top + 2], [at(7), 41], [at(-7), 41]], ball(blue, body, top + 6, 12, 10)); p.poly([[at(-7), 39], [at(7), 39], [at(9), 45], [at(3), 45], [at(0), 49], [at(-3), 45], [at(-9), 45]], slab(plate, at(-9), 18)); p.rect(at(-7), 39, 14, 1, edge); p.line(at(-3), 45, at(0), 48, edge)
    for (const u of [-1, 1]) { horn(p, at(u * 9), top + 2, u, u < 0 ? 1 : 0.85); before(p, q => q.ellipse(at(u * 10), top + 3, 4, 3.6, ball(plate, at(u * 10), top + 3, 4, 4))) }
    if (back) {
      for (const u of [-1, 1]) { before(p, q => flesh(q, [[at(u * 11), top + 5, 3], [at(u * 12), top + 11, 2.6], [at(u * 9), top + 15, 2]], u < 0 ? 1 : 0.85)); p.line(at(u * 5), top + 4, at(u * 3), top + 10, violet) }
      for (let i = 0; i < 4; i++) p.poly([[at(-2), top + 3 + i * 4], [at(2), top + 3 + i * 4], [at(0), top + 6 + i * 4]], edge)
      p.ellipse(body, 13 + d, 6.5, 7, ball(blue, body, 13 + d, 7, 7)); p.line(at(-1), 6 + d, at(-1), 16 + d, violet, 2); p.line(at(-4), 8 + d, at(-5), 13 + d, hi)
      before(p, q => { q.poly([[at(-8), top + 2], [at(-10), 13 + d], [at(-5), 18 + d], [at(0), 20 + d], [at(5), 18 + d], [at(10), 13 + d], [at(8), top + 2]], slab(plate, at(-9), 18)) }); p.line(at(-9), 14 + d, at(-5), 18 + d, edge); p.line(at(8), 14 + d, at(5), 18 + d, edge); p.rect(at(-5), 19 + d, 10, 1, edge)
      return
    }
    p.rect(at(-3), top - 4, 6, 5, violet)
    p.ellipse(body, 12 + d, 6.6, 6.8, ball(blue, body, 12 + d, 7, 7)); p.poly([[at(-6), 12 + d], [at(6), 12 + d], [at(4), 20 + d], [at(2), 23 + d], [at(-2), 23 + d], [at(-4), 20 + d]], slab(blue, at(-6), 12))
    p.line(at(-1), 5 + d, at(-1), 11 + d, hi, 2); p.line(at(-4), 7 + d, at(-3), 11 + d, violet); p.line(at(3), 7 + d, at(2), 11 + d, violet); p.line(at(-5), 13 + d, at(-2), 14 + d, deep); p.line(at(4), 13 + d, at(1), 14 + d, deep); p.rect(at(-1), 15 + d, 2, 3, hi); p.rect(at(-2), 20 + d, 4, 1, deep); p.line(at(-4), 17 + d, at(-3), 20 + d, violet); p.line(at(3), 17 + d, at(2), 20 + d, violet)
    for (const u of [-1, 1]) { before(p, q => q.poly([[at(u * 9), top + 5], [at(u * 10), 11 + d], [at(u * 6), 17 + d], [at(u * 2), top + 1], [at(u * 1), top + 7]], lit(plate, u < 0 ? 1 : 0.82))); p.line(at(u * 9) - (u > 0 ? 1 : 0), 13 + d, at(u * 6), 18 + d, edge); p.line(at(u * 6), 18 + d, at(u * 2), top + 2, edge) }
    before(p, q => { flesh(q, [[at(11), top + 6, 3], [at(12), top + 12, 2.7], [at(3), top + 11, 2.4], [at(-4), top + 10, 2]], 0.88) })
    before(p, q => { flesh(q, [[at(-11), top + 6, 3.1], [at(-12), top + 13, 2.8], [at(-2), top + 14, 2.5], [at(5), top + 12, 2]]); q.rect(at(5), top + 10, 4, 4, blue); for (const v of [0, 2]) q.rect(at(8), top + 10 + v, 2, 1, hi) })
    other(nx, ny, e)
  }, spark(p, view, step) { for (const [x, y] of glare(view, step)) { p.rect(x, y, 3, 1, hex('#7dff8a')); p.rect(x + (view === 'side' || x < 28 ? 1 : 0), y + 1, 2, 1, hex('#2fd05a')) } } },

  /** An old red hydra, pale of belly, every head with an opinion and one of them already a skull. */
  ancientHydra: { w: 74, h: 64, body: 36, paint(p, view, step) {
    const cx = 37, foot = 62, s = legs(step), d = sink(step), back = view === 'back', side = view === 'side', claw = hex('#f2e4c4')
    const nod = (n: number, k = 1.6) => Math.round(Math.sin(step * 1.57 + n * 1.9) * k), gape = (n: number) => ((step + n) % 4 === 0 ? 3 : (step + n) % 4 === 2 ? 0 : 2)
    const one = (a: Pt, by: Pt, x: number, y: number, dir: number, tone: number, n: number, dead = false) => before(p, q => { const u = x + nod(n + 1, 1), v = y + nod(n); neck(q, a, by, [u - dir * 2, v + 2], tone, dead, back); snake(q, u, v, dir, tone, gape(n), dead) })
    const foreleg = (q: Pixels, at: Round[], tone: number, dir: number) => { taper(q, at, lit(RED, tone)); const [x, y] = at[at.length - 1]; for (const u of [-2, 0, 2]) q.line(x + u + dir, y + 1, x + u * 1.4 + dir * 2, y + 4, lit(claw, tone)) }
    const tail = (at: Round[], pale: boolean) => { taper(p, at, RED); taper(p, at.map(([x, y, r]) => [x - r * 0.2, y - r * 0.4, r * 0.55] as Round), lit(RED, 1.15)); at.forEach(([x, y, r], i) => { if (i % 2) p.rect(x - r * 0.5, y - r + 1, 1, r * 1.6, lit(RED, 0.72)) }); if (pale) { const [x, y] = at[Math.floor(at.length * 0.6)]; p.rect(x - 2, y - 2, 4, 4, BONE); p.rect(x - 3, y - 1, 6, 1, lit(BONE, 0.7)) } }
    const pad = (x: number, up: number, tone: number, wide = 9) => { p.rect(x, foot - 4 - up, wide, 4, lit(RED, tone)); for (let i = 0; i < 3; i++) p.rect(x + 1 + i * Math.floor(wide / 3), foot - 1 - up, 2, 2, lit(claw, tone)) }
    if (side) {
      const y = 45 + d
      tail(curve([20, 50 + d], [8, 60], [4, 46 + s * 2], 5, 1.4, 14), true)
      for (const [x, k, tone] of [[20, -s, 0.68], [42, s, 0.68]] as [number, number, number][]) { taper(p, [[x, y + 3, 5], [x + k * 2, foot - 7, 3.6], [x + k * 4, foot - 4, 3]], lit(RED, tone)); pad(x - 3 + k * 4, k > 0 ? 1 : 0, tone) }
      one([36, 38 + d], [22, 32], 24, 20, -1, 0.74, 1, true)
      one([38, 38 + d], [30, 22], 34, 13, 1, 0.8, 2)
      one([42, 40 + d], [48, 32], 60, 25, 1, 0.84, 3)
      p.ellipse(30, y, 17, 11, ball(RED, 30, y, 17, 11)); p.ellipse(38, y + 4, 10, 7, CREAM); for (let i = 0; i < 4; i++) p.line(31 + i * 4, y + 2 - i, 34 + i * 4, y + 9 - i, lit(CREAM, 0.76))
      for (let i = 0; i < 6; i++) p.poly([[14 + i * 4, y - 6 - Math.sin(i * 0.6) * 5], [13 + i * 4, y - 11 - Math.sin(i * 0.6) * 5], [18 + i * 4, y - 7 - Math.sin(i * 0.6) * 5]], lit(RED, 0.7))
      for (const u of [[23, y - 3], [27, y + 2]] as Pt[]) p.rect(u[0], u[1], 3, 1, lit(RED, 0.7))
      one([41, 40 + d], [42, 24], 47, 15, 1, 0.93, 0)
      for (const [x, k] of [[16, s], [38, -s]]) before(p, q => { taper(q, [[x, y + 3, 5.6], [x + k * 2, foot - 7, 4], [x + k * 4, foot - 4, 3.2]], ball(RED, x, y + 6, 6, 12)); q.rect(x - 4 + k * 4, foot - 4 - (k > 0 ? 1 : 0), 10, 4, RED); for (let i = 0; i < 3; i++) q.rect(x - 1 + i * 3 + k * 4, foot - 2 - (k > 0 ? 1 : 0), 2, 2, claw) })
      one([43, 43 + d], [50, 48], 58, 41, 1, 1.05, 4)
      return
    }
    const m = back ? -1 : 1, X = (u: number) => cx + m * u, y = 46 + d
    if (!back) tail(curve([X(8), 54], [X(30), 62], [X(27), 46 + s * 2], 4.6, 1.4, 14), true)
    one([X(-3), 40 + d], [X(-10), 30], X(-14), 15, -m, 0.84, 1)
    one([X(3), 40 + d], [X(16), 34], X(22), 18, m, 0.86, 2, true)
    one([X(2), 38 + d], [X(3), 22], X(6), 11, m, 0.94, 3)
    for (const [u, k] of [[-10, s], [10, -s]]) { taper(p, [[cx + u, y + 5, 6], [cx + u * 1.15, foot - 5, 4.4]], lit(RED, u < 0 ? 0.95 : 0.76)); pad(cx + u * 1.15 - 5, k > 0 ? 2 : 0, u < 0 ? 1 : 0.8, 10) }
    p.ellipse(cx, y, 13, 12, ball(RED, cx, y, 13, 12))
    if (!back) { p.ellipse(cx, y + 2, 8.5, 11, CREAM); for (let i = 0; i < 6; i++) p.rect(cx - 7 + Math.abs(i - 2), y - 5 + i * 3, 14 - Math.abs(i - 2) * 2, 1, lit(CREAM, 0.78)); p.rect(cx + 4, y + 2, 3, 6, GUM); for (let i = 0; i < 3; i++) p.rect(cx + 4, y + 2 + i * 2, 3, 1, BONE) }
    one([X(-6), 42 + d], [X(-16), 42], X(-23), 32, -m, 0.95, 4)
    one([X(6), 42 + d], [X(16), 44], X(23), 35, m, 0.92, 5)
    if (back) {
      p.ellipse(cx, y, 12, 11.5, ball(RED, cx, y, 12, 11)); for (const [u, v] of [[-7, -4], [6, -5], [-6, 3], [7, 2], [-3, 8]]) p.rect(cx + u, y + v, 3, 1, lit(RED, 0.72))
      before(p, q => { const h = 24 + nod(0); neck(q, [cx, 40 + d], [cx - 3, 32], [cx, h + 3], 1.05, false, true); for (const e of [-1, 1]) for (let i = 0; i < 9; i++) q.rect(cx + e * (3 + i * 0.4) - 1, h - 3 - i, i < 7 ? 2 : 1, 1, i % 3 === 2 ? lit(BONE, 0.7) : BONE); for (const e of [-1, 1]) q.poly([[cx + e * 3, h - 2], [cx + e * 8, h + 2], [cx + e * 4, h + 5]], lit(RED, 0.72)); orb(q, cx, h, 5, 4.6, RED); q.rect(cx - 1, h - 3, 2, 6, lit(RED, 0.75)) })
      for (let i = 0; i < 5; i++) p.poly([[cx - 2, y - 7 + i * 4], [cx + 2, y - 7 + i * 4], [cx, y - 11 + i * 4]], lit(BONE, 0.9))
      before(p, q => { const at = curve([cx, 52 + d], [cx - 2, 64], [cx + 18 + s * 2, 58], 5, 1.4, 14); taper(q, at, RED); taper(q, at.map(([x, v, r]) => [x, v - r * 0.4, r * 0.5] as Round), lit(RED, 1.15)); at.forEach(([x, v, r], i) => { if (i % 2) q.rect(x, v - r + 1, 1, r * 1.6, lit(RED, 0.72)) }) })
      return
    }
    before(p, q => foreleg(q, [[cx - 10, y - 6, 3.6], [cx - 17, y - 2 + s, 2.8], [cx - 18, y + 2 + s, 2.4]], 1, 0)); before(p, q => foreleg(q, [[cx + 10, y - 6, 3.6], [cx + 17, y - 2 - s, 2.8], [cx + 18, y + 2 - s, 2.4]], 0.84, 0))
    before(p, q => {
      const h = 27 + nod(0), o = gape(0)
      neck(q, [cx, 42 + d], [cx - 2, 36], [cx, h + 3], 1.05)
      for (const e of [-1, 1]) { for (let i = 0; i < 10; i++) q.rect(cx + e * (3 + i * 0.4) - 1, h - 4 - i, i < 8 ? 2 : 1, 1, i % 3 === 2 ? lit(BONE, 0.7) : BONE); q.poly([[cx + e * 3, h - 4], [cx + e * 9, h], [cx + e * 5, h + 1], [cx + e * 7, h + 5], [cx + e * 2, h + 5]], lit(RED, 0.72)) }
      if (o) q.poly([[cx - 4, h + 5], [cx + 4, h + 5], [cx + 3, h + 9 + o], [cx - 3, h + 9 + o]], lit(RED, 0.78)); if (o) q.rect(cx - 3, h + 6, 6, o + 1, GUM)
      q.ellipse(cx, h, 6, 5, ball(RED, cx, h, 6, 6)); q.poly([[cx - 4, h + 1], [cx + 4, h + 1], [cx + 4, h + 7], [cx - 4, h + 7]], slab(lit(RED, 1.1), cx - 4, 8)); for (const u of [-4, -2, 1, 3]) q.rect(cx + u, h + 7, 1, u === -4 || u === 3 ? 2 : 1, WHITE)
      q.set(cx - 2, h + 4, GUM); q.set(cx + 1, h + 4, GUM); for (const e of [-1, 1]) { const x = e < 0 ? cx - 5 : cx + 2; q.rect(x, h - 2, 3, 3, lit(RED, 0.42)); q.rect(x + (e < 0 ? 1 : 0), h - 1, 2, 2, WHITE) }
    })
  } },

  /** A mustard beast on slick purple legs, tusked and grinning, its whole back bubbling over with green blisters. */
  blastoderm: { w: 70, h: 54, body: 35, paint(p, view, step) {
    const cx = 35, foot = 52, s = legs(step), d = sink(step), back = view === 'back', side = view === 'side'
    const gold = hex('#d8ab3c'), purple = hex('#5a4bb0'), wet = hex('#a49af0'), dark = hex('#33285e'), pale = hex('#e4e0ee'), fin = hex('#8f7fd0'), red = hex('#ff4a24'), tusk = hex('#f4e2b4')
    const slime = (q: Pixels, at: Round[], tone = 1) => { taper(q, at, lit(purple, tone)); taper(q, at.map(([x, y, r]) => [x - r * 0.4, y - r * 0.3, r * 0.3] as Round), lit(wet, tone * 0.9)) }
    const foothold = (q: Pixels, x: number, up: number, tone: number, dir: number) => { q.ellipse(x + dir * 2, foot - 2 - up, 5, 2.6, lit(purple, tone)); for (const u of dir ? [1, 4, 7] : [-4, 0, 4]) q.poly([[x + u - 1, foot - 3 - up], [x + u + 2, foot - 3 - up], [x + u + (dir || Math.sign(u)) * 1.5, foot + 0.6 - up]], lit(dark, tone)) }
    const frill = (q: Pixels, x: number, y: number, dir: number, tone: number) => { for (const [u, v] of [[-6, -4], [-8, 0], [-6, 4]]) q.poly([[x, y - 3 + v * 0.4], [x + dir * u, y + v], [x, y + 2 + v * 0.4]], lit(purple, tone * 0.85)) }
    const boil = (n: number, r: number) => r + ((step + n) % 4 === 0 ? 0.7 : (step + n) % 4 === 2 ? -0.4 : 0)
    if (side) {
      const y = 24 + d
      slime(p, [[20, y + 6, 6], [24 - s * 2, 40, 4], [22 - s * 4, foot - 4, 3]], 0.66); foothold(p, 22 - s * 4, s < 0 ? 1 : 0, 0.66, 1)
      slime(p, [[45, y + 6, 5], [47 + s * 2, 40, 3.6], [48 + s * 5, foot - 4, 3]], 0.66); foothold(p, 48 + s * 5, s > 0 ? 1 : 0, 0.66, 1)
      const tail = curve([16, y], [4, 22], [6, 7 - s], 6, 1.8, 14); taper(p, tail, gold); taper(p, tail.map(([x, v, r]) => [x + r * 0.45, v + r * 0.3, r * 0.4] as Round), lit(purple, 1.1))
      taper(p, [[18, y, 9], [31, y - 1, 8.6], [44, y + 1, 9.4]], ball(gold, 31, y, 24, 10)); for (const u of [25, 29, 33]) p.line(u, y + 1, u - 2, y + 6, lit(gold, 0.7)); p.rect(22, y + 7, 18, 1, lit(purple, 0.9))
      before(p, q => { slime(q, [[16, y + 4, 7], [21 + s * 2, 38, 4.6], [15 + s * 4, foot - 5, 3.2]]); q.ellipse(16, y + 1, 7.4, 6.4, ball(gold, 16, y + 1, 7, 7)); foothold(q, 15 + s * 4, s > 0 ? 1 : 0, 1, 1); for (const [u, v, r] of [[9, 9, 1.8], [8, 14, 1.4], [11, 18, 1.2]]) q.ellipse(u + s, y + v, r, r, wet) })
      before(p, q => { const k = -s; slime(q, [[43, y + 6, 6], [41 + k * 2, 40, 4.4], [43 + k * 5, foot - 5, 3.4]]); frill(q, 41 + k * 2, 39, 1, 1); q.ellipse(43, y + 3, 7.2, 6.6, ball(gold, 43, y + 3, 7, 7)); foothold(q, 43 + k * 5, k > 0 ? 1 : 0, 1, 1) })
      const hx = 54, hy = 24 + d + (step === 1 ? 1 : 0), open = step % 2 ? 3 : 1
      before(p, q => {
        for (const [u, v] of [[-7, -9], [-2, -12], [3, -10]]) q.poly([[hx - 5, hy - 3], [hx + u, hy + v], [hx + 3, hy - 3]], u === -2 ? fin : lit(fin, 0.78)); q.line(hx - 1, hy - 4, hx - 2, hy - 10, lit(fin, 1.4))
        q.poly([[hx - 4, hy + 2], [hx + 10, hy + 5 + open], [hx + 10, hy + 7 + open], [hx + 7, hy + 9 + open], [hx - 1, hy + 8 + open], [hx - 6, hy + 5]], lit(pale, 0.76)); q.poly([[hx, hy + 1], [hx + 10, hy + 2], [hx + 8, hy + 7 + open], [hx, hy + 6]], GUM)
        q.ellipse(hx - 1, hy, 6.4, 5.6, ball(pale, hx - 1, hy, 7, 6)); q.poly([[hx - 1, hy - 5], [hx + 7, hy - 3], [hx + 12, hy], [hx + 12, hy + 3], [hx + 1, hy + 4]], (_, b) => (b > hy + 1 ? lit(pale, 0.86) : pale)); q.rect(hx + 10, hy - 1, 3, 2, purple)
        for (const u of [2, 4, 6, 8]) q.rect(hx + u, hy + 3, 1, 2, WHITE); for (const u of [3, 6]) q.rect(hx + u, hy + 6 + open, 1, 1, WHITE)
        q.rect(hx, hy - 2, 4, 3, dark); q.rect(hx + 1, hy - 2, 2, 2, red); q.set(hx + 2, hy - 2, hex('#ffd23e')); q.line(hx - 1, hy - 3, hx + 4, hy - 2, dark); q.line(hx - 5, hy + 1, hx - 4, hy + 4, lit(pale, 0.7))
      })
      before(p, q => taper(q, curve([hx + 5, hy + 7 + open], [hx + 10, hy + 7 + open], [hx + 9, hy + open], 1.4, 0.5), tusk))
      const top: Round[] = [[7, 9, 2], [8, 14, 2.4], [11, 18, 2.8], [15, 15, 2.6], [19, 17, 3.4], [24, 13, 3.6], [24, 19, 2.4], [30, 14, 4], [31, 20, 2.2], [36, 12, 3.6], [38, 18, 3], [42, 14, 3.4], [46, 18, 3], [34, 9, 2.2], [28, 9, 2]]
      top.forEach(([x, v, r], i) => before(p, q => blister(q, x, v + (x < 12 ? 0 : d), boil(i, r))))
      return
    }
    if (back) {
      const y = 25 + d
      for (const [e, k, tone] of [[-1, s, 1], [1, -s, 0.8]]) { const up = k > 0 ? 2 : 0; slime(p, [[cx + e * 9, y + 6, 6.6], [cx + e * 13, 40 - up, 4.4], [cx + e * 11, foot - 5 - up, 3.4]], tone); foothold(p, cx + e * 11, up, tone, 0); for (const [u, v, r] of [[16, 12, 1.8], [17, 17, 1.3]]) p.ellipse(cx + e * u, y + v - up, r, r, lit(wet, tone)) }
      p.ellipse(cx, y, 14, 11.5, ball(gold, cx, y, 14, 12)); for (const e of [-1, 1]) p.line(cx + e * 9, y + 1, cx + e * 6, y + 7, lit(gold, 0.72))
      ;([[-9, 17, 3], [9, 17, 3], [-5, 13, 3.6], [4, 12, 3.8], [-10, 23, 2.2], [10, 23, 2.4], [0, 16, 3.2]] as Round[]).forEach(([u, v, r], i) => before(p, q => blister(q, cx + u, v + d, boil(i, r))))
      before(p, q => { const at = curve([cx, y + 6], [cx - 3, 18], [cx + 5 + s * 2, 6], 5, 1.8, 14); taper(q, at, gold); taper(q, at.map(([x, v, r]) => [x + r * 0.45, v + r * 0.2, r * 0.4] as Round), lit(gold, 0.74)) })
      ;([[0, 28, 2.6], [-1, 23, 2.6], [0, 18, 2.4], [2, 13, 2.2], [4, 9, 1.9]] as Round[]).forEach(([u, v, r], i) => before(p, q => blister(q, cx + u + (v < 15 ? s : 0), v, boil(i + 1, r))))
      return
    }
    const y = 23 + d
    before(p, q => { const at = curve([cx + 8, 20], [cx + 24, 20], [cx + 21 - s, 6], 5, 1.8, 14); taper(q, at, gold); at.forEach(([x, v, r], i) => { if (i % 4 === 3) blister(q, x + r * 0.6, v, boil(i, 2.2)) }) })
    for (const e of [-1, 1]) { slime(p, [[cx + e * 11, y + 8, 4.4], [cx + e * 14, foot - 4, 2.8]], 0.6); p.rect(cx + e * 14 - 3, foot - 2, 6, 2, lit(dark, 0.8)) }
    p.ellipse(cx, y, 15, 12, ball(gold, cx, y, 15, 12))
    ;([[-11, 16, 3], [11, 16, 3], [-7, 11, 3.6], [7, 11, 3.4], [0, 8, 3.8], [-3, 13, 3.4], [4, 14, 3.2], [-13, 21, 2.2], [13, 21, 2.4]] as Round[]).forEach(([u, v, r], i) => before(p, q => blister(q, cx + u, v + d, boil(i, r))))
    for (const [e, k, tone] of [[-1, s, 1], [1, -s, 0.82]]) before(p, q => { const up = k > 0 ? 3 : 0; slime(q, [[cx + e * 11, y + 6, 6], [cx + e * 13, 39 - up, 4.2], [cx + e * 11, foot - 5 - up, 3.4]], tone); frill(q, cx + e * 13, 38 - up, -e, tone); q.ellipse(cx + e * 11, y + 4, 6.4, 5.6, ball(lit(gold, tone), cx + e * 11, y + 4, 6, 6)); foothold(q, cx + e * 11, up, tone, 0) })
    const hy = 27 + d + (step === 1 ? 1 : 0), open = step % 2 ? 3 : 1
    before(p, q => {
      for (const [u, v] of [[-9, -10], [9, -10], [-4, -13], [4, -13]]) q.poly([[cx - 5 + (u > 0 ? 3 : 0), hy - 3], [cx + u, hy + v], [cx + 5 - (u < 0 ? 3 : 0), hy - 3]], Math.abs(u) < 5 ? fin : lit(fin, 0.78)); q.poly([[cx - 3, hy - 4], [cx, hy - 14], [cx + 3, hy - 4]], lit(fin, 1.2))
      q.poly([[cx - 7, hy + 6], [cx + 7, hy + 6], [cx + 6, hy + 11 + open], [cx + 3, hy + 13 + open], [cx - 3, hy + 13 + open], [cx - 6, hy + 11 + open]], lit(pale, 0.74)); q.rect(cx - 6, hy + 7, 12, open + 3, GUM); q.rect(cx - 2, hy + 9 + open, 4, 1, hex('#c0475a'))
      q.ellipse(cx, hy - 1, 7.4, 5.6, ball(pale, cx, hy - 1, 8, 7)); q.poly([[cx - 4, hy - 4], [cx + 4, hy - 4], [cx + 8, hy + 4], [cx + 7, hy + 8], [cx - 7, hy + 8], [cx - 8, hy + 4]], slab(pale, cx - 8, 16)); q.line(cx - 2, hy - 3, cx - 3, hy + 2, lit(pale, 0.8)); q.line(cx + 1, hy - 3, cx + 2, hy + 2, lit(pale, 0.72))
      q.poly([[cx - 4, hy + 3], [cx + 4, hy + 3], [cx + 2, hy + 6], [cx - 2, hy + 6]], purple); q.rect(cx - 3, hy + 3, 5, 1, wet); q.rect(cx - 2, hy + 4, 1, 1, INK); q.rect(cx + 1, hy + 4, 1, 1, INK)
      for (const u of [-6, -4, -2, 1, 3, 5]) q.rect(cx + u, hy + 8, 1, Math.abs(u + 0.5) > 5 ? 3 : 2, WHITE); for (const u of [-4, 3]) q.rect(cx + u, hy + 9 + open, 1, 1, WHITE)
      for (const e of [-1, 1]) { const x = e < 0 ? cx - 7 : cx + 3; q.poly([[cx + e * 9, hy - 5], [cx + e * 2, hy - 1], [cx + e * 3, hy + 2], [cx + e * 7, hy + 1]], dark); q.rect(x + 1, hy - 2, 3, 2, red); q.set(x + 2, hy - 2, hex('#ffd23e')) }
    })
    for (const e of [-1, 1]) before(p, q => taper(q, curve([cx + e * 5, hy + 11 + open], [cx + e * 12, hy + 11 + open], [cx + e * 12, hy + 2 + open], 1.5, 0.5), tusk))
  } },
} satisfies Record<string, Beast>
