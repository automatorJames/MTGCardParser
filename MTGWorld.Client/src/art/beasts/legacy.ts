import { type Fill, hex, lit, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, type BeastView, FLAME, GOLD, INK, legs, orb, sink, slab, STEEL, WHITE } from './tools.ts'

type Pt = [number, number]

/** A tapering, bending thing through several points, round all along: as thick as asked at each. */
const taper = (p: Pixels, at: [number, number, number][], f: Fill) => at.forEach(([x, y, r], i) => {
  const [u, v, q] = at[i - 1] ?? [x, y, r], n = Math.max(1, Math.ceil(Math.hypot(x - u, y - v)))
  for (let k = 0; k <= n; k++) { const t = k / n; p.ellipse(u + (x - u) * t, v + (y - v) * t, q + (r - q) * t, q + (r - q) * t, f) }
})
/** Something in front of what is painted already, with a dark edge where the two meet to tell them apart. */
const over = (p: Pixels, draw: (q: Pixels) => void) => {
  const q = new Pixels(p.w, p.h), own = new Pixels(p.w, p.h)
  draw(q); own.data.set(q.data); q.outline()
  for (let y = 0; y < q.h; y++) for (let x = 0; x < q.w; x++) if (own.solid(x, y) || (q.solid(x, y) && p.solid(x, y))) { const k = (y * q.w + x) * 4; p.set(x, y, [q.data[k], q.data[k + 1], q.data[k + 2]]) }
}
/** A small square picture put down with its corner here, turned by so many quarters. */
const stamp = (p: Pixels, q: Pixels, x: number, y: number, turns: number) => over(p, o => {
  const n = q.w - 1
  for (let v = 0; v <= n; v++) for (let u = 0; u <= n; u++) {
    const [a, b] = turns === 1 ? [v, n - u] : turns === 2 ? [n - u, n - v] : turns === 3 ? [n - v, u] : [u, v], k = (b * q.w + a) * 4
    if (q.solid(a, b)) o.set(x + u, y + v, [q.data[k], q.data[k + 1], q.data[k + 2]])
  }
})

const PINK = hex('#ee9a84'), SOLE = hex('#ffcdbb'), ROSE = hex('#b85a5c')
/** One beeble in the middle of a square of 30: a furry pear with a cat's ears, all eyes and grin, on limbs like wire. */
const beeble = (view: BeastView, s: number, pose: 'stand' | 'hands' | 'air') => {
  const q = new Pixels(30, 30), c = 15, y = 13, dim = lit(PINK, 0.76), air = pose === 'air', hands = pose === 'hands'
  const limb = (a: Pt, b: Pt, d: Pt, f: RGB) => { q.line(a[0], a[1], b[0], b[1], f, 2); q.line(b[0], b[1], d[0], d[1], f, 2) }
  const shoe = (x: number, v: number, f: RGB, up = false) => q.ellipse(x, v, up ? 2.6 : 3.4, up ? 3 : 1.9, f)
  for (const e of [-1, 1]) {
    const f = e < 0 ? PINK : dim, l = e * s
    if (air) { limb([c + e * 3, y + 6], [c + e * 7, y + 9], [c + e * 9, y + 11], f); shoe(c + e * 10, y + 13, SOLE, true) }
    else if (hands) { limb([c + e * 3, y + 6], [c + e * 5 + l, y + 9], [c + e * 5 + l * 2, y + 12], f); shoe(c + e * 5 + l * 2 + 0.5, y + 14.4, SOLE) }
    else if (view === 'side') { limb([c + e - 1, y + 6], [c + 1 + l * 3, y + 10], [c - 1 + l * 4, y + 13 - (l > 0 ? 1 : 0)], f); shoe(c + 1 + l * 4, y + 14.6 - (l > 0 ? 1 : 0), e < 0 ? SOLE : lit(SOLE, 0.8)) }
    else { limb([c + e * 3 - 1, y + 6], [c + e * 5 - 1, y + 10], [c + e * 4 - 1, y + 13 - (l > 0 ? 2 : 0)], f); shoe(c + e * 5, y + 14.6 - (l > 0 ? 2 : 0), e < 0 ? SOLE : lit(SOLE, 0.8)) }
  }
  // On its hands they reach past its ears; otherwise they wave.
  const arm = (e: number, f: RGB) => { if (hands) { limb([c + e * 6 - 1, y - 1], [c + e * 9 - 1, y - 6], [c + e * 7 - 1, y - 11 + (e * s > 0 ? 2 : 0)], f); q.rect(c + e * 8 - 2, 1 + (e * s > 0 ? 2 : 0), 4, 2, SOLE) } else { const up = air ? -4 : -e * s * 3; limb([c + e * 6 - 1, y + 1], [c + e * 9 - 1, y + 2 + up * 0.3], [c + e * 11 - 1, y - 1 + up], f); q.rect(c + e * 11 - 1, y - 3 + up, 3, 3, SOLE) } }
  arm(1, dim)
  for (const e of [-1, 1]) { const x = c + e * 5 + (view === 'side' ? -1 : 0), f = e < 0 ? PINK : dim; q.poly([[x - 3, y - 5], [x + e * 1.5 - 0.5, y - 11], [x + e * 1.5 + 1, y - 11], [x + 3, y - 5]], f); if (view !== 'back') q.rect(x + e * 0.5 - 0.5, y - 8, 2, 3, ROSE) }
  const pear = (x: number, v: number) => { const w = 6.6 + Math.max(0, v - y) * 0.16, a = (x + 0.5 - c) / w, b = (v + 0.5 - y) / 8.2; return a * a + b * b <= 1 }
  const tone = ball(PINK, c, y, 8.4, 8.4) as (x: number, v: number) => RGB
  for (let v = 0; v < 30; v++) for (let x = 0; x < 30; x++) if (pear(x, v)) q.set(x, v, (x * 5 + v * 3) % 11 === 0 && v > y ? lit(tone(x, v), 1.2) : tone(x, v))
  arm(-1, lit(PINK, 1.08))
  if (view === 'back') { q.rect(c - 1, y + 4, 3, 3, SOLE); q.rect(c - 1, y + 5, 1, 1, dim); return q }
  if (view === 'side') {
    q.ellipse(c + 4, y - 2, 2.8, 3.6, WHITE); q.rect(c + 5, y - 3, 1, 3, INK); q.rect(c + 7, y - 1, 2, 2, SOLE); q.rect(c + 1, y + 2, 1, 1, INK); q.rect(c + 2, y + 3, 5, 1, INK); q.rect(c + 3, y + 4, 3, 1, hex('#8c2a3a')); q.rect(c + 4, y + 3, 1, 1, WHITE); q.rect(c + 1, y - 7, 3, 1, ROSE)
    return q
  }
  for (const e of [-1, 1]) q.ellipse(c + e * 3, y - 2, 2.7, 3.5, WHITE)
  q.rect(c - 2, y - 2, 1, 3, INK); q.rect(c + 1, y - 2, 1, 3, INK); q.rect(c - 1, y + 1, 2, 1, SOLE)
  q.rect(c - 4, y + 2, 1, 1, INK); q.rect(c + 3, y + 2, 1, 1, INK); q.rect(c - 3, y + 3, 6, 1, INK); q.rect(c - 2, y + 4, 4, 1, hex('#8c2a3a')); q.rect(c - 1, y + 3, 1, 1, WHITE)
  return q
}

/** A squirrel sitting up with something in its paws, its feet here. */
const squirrel = (p: Pixels, x: number, y: number, dir: number, flick: number, f = hex('#c9602c')) => over(p, q => {
  const hi = lit(f, 1.3), lo = lit(f, 0.7)
  taper(q, [[x - dir * 2, y - 1, 1.2], [x - dir * 4.5, y - 3, 1.8], [x - dir * 4.5, y - 7, 2.3], [x - dir * (5.5 + flick), y - 10 + flick, 1.6]], (u, v) => (v < y - 7 ? hi : (u - x) * dir < -5 ? lo : f))
  q.ellipse(x, y - 2.4, 2.4, 2.9, f); q.rect(x + (dir > 0 ? 1 : -2), y - 3, 1, 3, hex('#f3cf9f')); q.rect(x - 1, y - 1, 3, 1, lo)
  q.ellipse(x + dir * 1.4, y - 6.4, 2.1, 1.9, hi); q.rect(x + (dir > 0 ? 3 : -4), y - 6, 1, 1, f); q.rect(x + (dir > 0 ? 0 : -1), y - 10, 1, 2, f); q.set(x + (dir > 0 ? 2 : -3), y - 7, INK)
  q.rect(x + (dir > 0 ? 2 : -3), y - 4, 1, 1, lo)
})
/** A squirrel running, stretched out along the ground. */
const runner = (p: Pixels, x: number, y: number, dir: number, s: number) => over(p, q => {
  const f = hex('#c9602c'), hi = lit(f, 1.3), lo = lit(f, 0.7)
  taper(q, [[x - dir * 3, y - 3, 1.2], [x - dir * 7, y - 5 - s, 2], [x - dir * 10, y - 7 + s, 1.6]], hi)
  q.line(x - dir * 2, y - 2, x - dir * (3 + s * 2), y - 1, lo, 2); q.line(x + dir * 2, y - 2, x + dir * (3 + s * 2), y - 1, lo, 2)
  q.ellipse(x, y - 3.4, 3.8, 2.1, f); q.ellipse(x + dir * 4, y - 5, 2.1, 1.9, hi); q.rect(x + dir * 3.4, y - 8, 1, 2, f); q.set(x + dir * 4.6, y - 6, INK); q.set(x + dir * 6, y - 5, lo)
})

/** Where the torch meets the metal, by view and step. */
const seam = (view: BeastView, step: number): Pt => (view === 'side' ? [38, 25 + sink(step)] : view === 'back' ? [8, 24 + sink(step)] : [30, 27 + sink(step)])

/** Urza's Legacy. */
export const LEGACY = {
  /** A kind woman in plum and gold with a mug of something hot. She doesn't get up: the chair does the walking, and an imp on the back of it takes notes. */
  motherOfRunes: { w: 52, h: 58, body: 31, glow: 0.08, paint(p, view, step) {
    const cx = 26, foot = 56, s = legs(step), d = sink(step), side = view === 'side', back = view === 'back'
    const plum = hex('#74486f'), deep = hex('#4c2f50'), black = hex('#2c2433'), wood = hex('#9a6436'), wick = hex('#c99a58'), skin = hex('#f0c4a0'), brown = hex('#a9743f'), mug = hex('#8b86a8'), red = hex('#b0453a'), boot = hex('#3c2c3c')
    const leg = (x: number, l: number, f: number, y = 43) => { const up = l > 0 ? 2 : 0; p.line(x, y, x + (side ? l * 3 : l), foot - 3 - up, lit(wood, f), 3); p.rect(x - 1 + (side ? l * 3 : l), foot - 2 - up, side ? 6 : 5, 3, lit(GOLD, f * 0.85)); p.rect(x - 1 + (side ? l * 3 : l), foot - 2 - up, side ? 6 : 5, 1, lit(GOLD, f * 1.1)) }
    const post = (x: number, y0: number, y1: number, f: number) => { p.rect(x, y0, 3, y1 - y0, slab(lit(wood, f), x, 3)); p.rect(x - 1, y0 + 3, 5, 1, lit(wood, f * 1.3)); orb(p, x + 1.5, y0 - 1, 2.4, 2.4, lit(wood, f * 1.1)) }
    const weave: Fill = (x, y) => ((x >> 1) + (y >> 1)) % 2 ? wick : lit(wick, 0.72)
    // The imp: striped stockings, a cap with a bell, and a quill as long as itself.
    const imp = (x: number, y: number, dir: number) => over(p, q => {
      const kick = s, cap = hex('#4f8a62')
      for (const [i, k] of [[0, kick], [3, -kick]]) for (let j = 0; j < 5; j++) q.rect(x - 2 + i + (j > 2 ? k * 0.7 : 0), y + j, 2, 1, j % 2 ? black : FLAME)
      q.rect(x - 3, y - 5, 7, 5, slab(red, x - 3, 7)); q.rect(x - 3, y - 11, 7, 6, back ? cap : hex('#d99a62')); q.rect(x - 4, y - 12, 9, 2, cap); q.poly([[x - 3, y - 12], [x + 4, y - 12], [x - dir * 5, y - 16 - s]], cap); q.rect(x - dir * 5 - 0.5, y - 17 - s, 2, 2, GOLD)
      if (!back) { q.rect(x - 2 + (dir > 0 ? 1 : 0), y - 9, 1, 2, INK); q.rect(x + 1 + (dir > 0 ? 1 : 0), y - 9, 1, 2, INK); q.rect(x - 1 + (dir > 0 ? 1 : 0), y - 6, 2, 1, INK) }
      q.line(x + dir * 5, y - 3 + d, x + dir * 6, y - 11 + d, WHITE, 2); q.set(x + dir * 5, y - 2 + d, INK); q.line(x + dir * 3, y - 4, x + dir * 5, y - 4 + d, red)
    })
    const steam = (x: number, y: number) => { for (let i = 0; i < 4; i++) p.set(x + ((i + step) >> 1) % 2, y - i - 1, WHITE) }
    if (side) {
      const x = 23
      leg(x - 9, -s, 0.65); leg(x + 9, s, 0.65)
      p.rect(x - 9, 12, 3, 32, wick); post(x - 10, 11, 44, 1)
      over(p, q => { q.poly([[x - 6, 28], [x + 2, 28], [x + 4, 34], [x + 13, 36], [x + 15, 40], [x + 14, 51], [x + 7, 51], [x + 6, 43], [x - 7, 43]], (u, v) => (v < 31 ? lit(plum, 1.15) : u < x - 2 || v > 41 ? deep : plum)); q.rect(x + 7, 50, 8, 1, GOLD) })
      p.rect(x + 9 - s, 51, 6, 3, boot); p.rect(x + 11 - s, 52, 5, 2, boot)
      p.rect(x - 9, 43, 20, 3, wood); p.rect(x - 9, 43, 20, 1, lit(wood, 1.3)); leg(x - 10, s, 1, 45); leg(x + 8, -s, 1, 45)
      over(p, q => {
        q.rect(x - 4, 25, 7, 4, black); q.rect(x - 4, 25, 7, 1, GOLD)
        q.rect(x - 4, 15, 9, 10, skin); q.rect(x + 5, 19, 1, 2, skin); q.rect(x - 5, 12, 9, 4, brown); q.rect(x - 6, 14, 6, 14, brown); q.rect(x - 4, 11, 7, 1, lit(brown, 1.3)); q.rect(x - 6, 24, 3, 5, lit(brown, 0.78)); q.line(x - 3, 13, x - 4, 24, lit(brown, 1.25)); q.rect(x + 3, 15, 2, 2, brown)
      })
      p.rect(x + 3, 18, 1, 2, INK); p.set(x + 3, 17, brown); p.rect(x + 3, 23, 2, 1, hex('#c0504e')); p.set(x + 1, 21, hex('#e89a86')); p.set(x, 21, GOLD)
      const m = 27 + (step === 2 ? -2 : 0)
      over(p, q => { taper(q, [[x - 1, 31, 3], [x + 2, 36, 3], [x + 7, m + 6, 2.4]], plum); q.poly([[x + 3, m + 5], [x + 8, m + 2], [x + 10, m + 6], [x + 5, m + 10]], black); q.line(x + 8, m + 2, x + 10, m + 6, GOLD) })
      over(p, q => { q.rect(x + 9, m - 1, 5, 6, slab(mug, x + 9, 5)); q.rect(x + 9, m - 1, 5, 1, hex('#5a3524')); q.rect(x + 8, m + 1, 3, 3, skin) }); steam(x + 11, m - 2)
      imp(x - 9, 19, -1)
      return
    }
    leg(cx - 11, -s, 0.65); leg(cx + 9, s, 0.65)
    if (back) {
      over(p, q => { q.rect(cx - 5, 11, 10, 10, brown); q.rect(cx - 4, 10, 8, 1, lit(brown, 1.3)); q.rect(cx + 2, 12, 3, 9, lit(brown, 0.8)) })
      for (const e of [-1, 1]) over(p, q => taper(q, [[cx + e * 9, 30, 3], [cx + e * 12, 36, 3], [cx + e * 9, 39, 2.6]], e < 0 ? plum : deep))
      over(p, q => q.rect(cx - 8, 17, 16, 27, weave)); p.rect(cx - 8, 17, 16, 2, wood); p.rect(cx - 8, 29, 16, 2, wood); p.rect(cx - 9, 42, 18, 4, slab(wood, cx - 9, 18))
      post(cx - 11, 14, 46, 1); post(cx + 8, 14, 46, 0.8); leg(cx - 12, s, 1, 45); leg(cx + 9, -s, 0.85, 45); imp(cx - 10, 19, -1)
      return
    }
    p.rect(cx - 9, 16, 18, 26, weave); p.rect(cx - 9, 16, 18, 2, wood); post(cx - 12, 14, 44, 1); post(cx + 9, 14, 44, 0.8); p.rect(cx - 11, 42, 22, 4, slab(wood, cx - 11, 22)); leg(cx - 13, s, 1, 45); leg(cx + 10, -s, 0.85, 45)
    over(p, q => {
      q.poly([[cx - 6, 27], [cx + 6, 27], [cx + 8, 38], [cx + 9, 51], [cx - 9, 51], [cx - 8, 38]], (u, v) => (v > 38 && Math.abs(u + 0.5 - cx) < 1 ? deep : v === 38 ? lit(plum, 1.3) : u > cx + 4 ? deep : u < cx - 5 ? lit(plum, 1.2) : plum)); q.rect(cx - 9, 50, 18, 1, GOLD)
      q.rect(cx - 1, 29, 2, 9, black); for (let i = 0; i < 3; i++) q.rect(cx - 3, 30 + i * 3, 6, 1, GOLD)
    })
    p.rect(cx - 6, 51, 5, 3 - (s > 0 ? 1 : 0), boot); p.rect(cx + 1, 51, 5, 3 - (s < 0 ? 1 : 0), boot)
    over(p, q => {
      q.rect(cx - 6, 12, 12, 14, brown); q.rect(cx - 6, 24, 3, 4, lit(brown, 0.85)); q.rect(cx + 3, 24, 3, 4, lit(brown, 0.75)); q.rect(cx - 4, 11, 8, 1, lit(brown, 1.3))
      q.rect(cx - 4, 14, 8, 11, skin); q.rect(cx + 2, 14, 2, 11, lit(skin, 0.86)); q.rect(cx - 4, 14, 6, 2, brown); q.rect(cx - 4, 13, 3, 4, lit(brown, 1.2)); q.rect(cx - 4, 25, 8, 3, black); q.rect(cx - 4, 25, 8, 1, GOLD)
    })
    p.rect(cx - 3, 18, 1, 2, INK); p.rect(cx + 2, 18, 1, 2, INK); p.set(cx - 3, 17, brown); p.set(cx + 2, 17, brown); p.set(cx - 4, 21, hex('#e89a86')); p.set(cx + 3, 21, hex('#e89a86')); p.rect(cx - 1, 23, 2, 1, hex('#c0504e')); p.set(cx - 2, 22, hex('#c0504e')); p.set(cx + 1, 22, hex('#c0504e'))
    const m = 31 + (step === 2 ? -1 : 0)
    for (const e of [-1, 1]) over(p, q => { taper(q, [[cx + e * 8, 30, 3], [cx + e * 10, 36, 3], [cx + e * 6, m + 5, 2.6]], e < 0 ? lit(plum, 1.1) : deep); q.poly([[cx + e * 9, m + 1], [cx + e * 4, m], [cx + e * 4, m + 6], [cx + e * 8, m + 8]], black); q.line(cx + e * 4 - (e < 0 ? 0 : 1), m, cx + e * 4 - (e < 0 ? 0 : 1), m + 5, GOLD) })
    over(p, q => { q.rect(cx - 3, m - 1, 6, 7, slab(mug, cx - 3, 6)); q.rect(cx - 3, m - 1, 6, 1, hex('#5a3524')); q.rect(cx - 4, m + 1, 3, 3, skin); q.rect(cx + 1, m + 2, 3, 3, lit(skin, 0.9)) }); steam(cx, m - 1)
    imp(cx + 11, 19, 1)
  }, spark(p, _view, step) {
    // Five runes about her, one to a color, each as if written on the air, passing behind.
    const ink = [hex('#fff3c0'), hex('#7cc8ff'), hex('#c79cff'), hex('#ff8a6a'), hex('#8ff08a')], runes = [[0b010, 0b111, 0b010, 0b101], [0b110, 0b011, 0b110, 0b010], [0b101, 0b010, 0b111, 0b010], [0b011, 0b110, 0b010, 0b110], [0b111, 0b101, 0b010, 0b010]]
    runes.forEach((r, i) => { const a = i * 1.2566 + step * 0.314 - 1.2, x = Math.round(26 + Math.cos(a) * 21.5) - 1, y = Math.round(30 + Math.sin(a) * 17); r.forEach((b, j) => { for (let k = 0; k < 3; k++) if (b >> (2 - k) & 1 && !p.solid(x + k, y + j)) p.set(x + k, y + j, ink[i]) }) })
  } },

  /** Three beebles and an act: one stands, one walks on its hands, and the third goes over and over between them. */
  bouncingBeebles: { w: 62, h: 70, body: 36, paint(p, view, step) {
    const s = legs(step), side = view === 'side', a = side ? 41 : 18, b = side ? 19 : 44, foot = 68
    const act = step === 0 ? { x: a, y: 26, t: 0 } : step === 2 ? { x: b, y: 24, t: 0 } : { x: (a + b) / 2, y: 16, t: step === 1 ? (b > a ? 1 : 3) : b > a ? 3 : 1 }
    stamp(p, beeble(view, s, 'hands'), b - 15, foot - 29, 2)
    stamp(p, beeble(view, s, 'stand'), a - 15, foot - 29, 0)
    stamp(p, beeble(view, 0, 'air'), Math.round(act.x) - 15, act.y - 14, act.t)
  } },

  /** Tall and bent back under its own head, with rows of teeth where they have no business, a hose from its snout to its chest and a black staff with a moon on it. */
  phyrexianPlaguelord: { w: 74, h: 72, body: 32, paint(p, view, step) {
    const cx = 36, foot = 70, s = legs(step), d = sink(step), side = view === 'side', back = view === 'back'
    const hide = hex('#b99a80'), pale = hex('#e6cbb0'), dim = lit(hide, 0.66), plate = hex('#5f6f68'), seamed = hex('#39443f'), belt = hex('#8f9468'), hose = hex('#9aa583'), iron = hex('#3b3346'), rim = hex('#c9a24a'), gum = hex('#3a1f2c')
    const teeth = (q: Pixels, x: number, y: number, u: number, v: number) => { q.line(x, y, u, v, gum, 3); const n = Math.max(Math.abs(u - x), Math.abs(v - y)); for (let i = 0; i <= n; i++) if (i % 2 === 0) q.rect(Math.round(x + (u - x) * i / n) + 1, Math.round(y + (v - y) * i / n) + 1, 1, 2, hex('#e8f0ee')) }
    const pipe = (q: Pixels, at: [number, number, number][]) => { taper(q, at, hose); at.forEach(([x, y, r], i) => { const [u, v] = at[i + 1] ?? [x, y], n = Math.floor(Math.hypot(u - x, v - y) / 3); for (let k = 0; k < n; k++) { const t = (k + 0.5) / n, h = Math.abs(u - x) > Math.abs(v - y); if (h) q.rect(x + (u - x) * t, y + (v - y) * t - r, 1, r * 2 + 1, lit(hose, 0.6)); else q.rect(x + (u - x) * t - r, y + (v - y) * t, r * 2 + 1, 1, lit(hose, 0.6)) } }) }
    const plates = (l: Pt, r: Pt, br: Pt, bl: Pt) => p.poly([l, r, br, bl], (x, y) => { const t = (y - l[1]) / (bl[1] - l[1]), a = l[0] + (bl[0] - l[0]) * t, w = r[0] + (br[0] - r[0]) * t - a, u = (x - a) / w * 5; return Math.floor(y - l[1]) % 7 === 6 || (u % 1) * w / 5 < 1 ? seamed : u < 1 ? lit(plate, 1.25) : u > 3.4 ? lit(plate, 0.75) : plate })
    const staff = (x: number, y: number) => over(p, q => {
      q.line(x, y - 4, x, foot, iron, 2); q.rect(x - 1, y + 14, 4, 2, rim); q.rect(x - 1, y - 2, 4, 2, rim)
      for (let i = 0; i < 30; i++) { const a = -0.5 + i * 0.158; q.rect(x + Math.cos(a) * 5, y - 9 + Math.sin(a) * 5, 2, 2, i < 4 || i > 26 ? lit(rim, 1.25) : i % 9 < 6 ? rim : iron) }
      q.poly([[x - 1, y - 14], [x + 3, y - 14], [x + 4, y - 17], [x + 1, y - 19], [x + 2, y - 23], [x - 2, y - 18]], iron); q.set(x + 1, y - 17, rim); q.rect(x, y - 10, 2, 7, iron)
    })
    const claw = (q: Pixels, x: number, y: number, dir: number, f: RGB) => { q.ellipse(x, y, 2.2, 2.2, f); for (let i = 0; i < 3; i++) q.line(x + dir * i, y + 1, x + dir * (1 + i * 2), y + 6 - i, f) }
    const toe = (x: number, up: number) => { p.rect(x, foot - 2 - up, 6, 3, dim); for (let i = 0; i < 3; i++) p.rect(x + 1 + i * 2, foot - up, 1, 1, pale) }
    if (side) {
      over(p, q => { taper(q, [[34, 32 + d, 2.6], [46, 41 + d, 2], [59, 38 + d, 1.8]], lit(iron, 1.15)) }); staff(60, 26 + d); over(p, q => q.rect(58, 36 + d, 6, 5, lit(iron, 1.3)))
      toe(24 - s * 3, s > 0 ? 0 : 1); toe(33 + s * 3, s > 0 ? 1 : 0)
      plates([25, 42], [37, 42], [42 + s, foot - 2], [11 - s, foot - 2])
      for (let i = 0; i < 6; i++) { const x = 13 + i * 2, y = 7 + d + (i % 2); p.line(x + 3, y + 5, x - 5 - (i % 3) - (step + i) % 2, y - 2 + (5 - i), dim) }
      over(p, q => {
        q.poly([[25, 43], [37, 43], [39, 34 + d], [38, 24 + d], [35, 14 + d], [30, 5 + d], [24, 3 + d], [15, 9 + d], [11, 17 + d], [15, 23 + d], [22, 29 + d], [26, 36 + d]], (x, y) => { const t = (x - 24) * 0.6 + (y - 24 - d) * -0.35; return t > 6.6 ? pale : t < -3 ? dim : hide })
        q.line(24, 27 + d, 33, 34 + d, dim); q.line(31, 24 + d, 36, 32 + d, dim); q.line(28, 6 + d, 32, 14 + d, dim); q.line(16, 11 + d, 20, 9 + d, pale); q.line(33, 37 + d, 36, 40, dim)
      })
      teeth(p, 18, 14 + d, 27, 21 + d); teeth(p, 25, 5 + d, 30, 11 + d)
      p.rect(24, 40, 14, 2, belt); p.rect(24, 42, 14, 1, seamed); p.rect(24, 43, 14, 2, belt); p.rect(33, 40, 4, 10, belt); for (let i = 0; i < 3; i++) p.rect(33, 42 + i * 3, 4, 1, seamed)
      over(p, q => pipe(q, [[51, 23 + d, 1.6], [53, 29 + d, 2], [50, 36 + d + s * 0.5, 2.4], [44, 37 + d, 2.4], [39, 32 + d, 2.6]]))
      over(p, q => { taper(q, [[35, 17 + d, 4.4], [41, 15 + d, 4.4], [47, 17 + d, 3.8], [51, 21 + d, 2.4]], (_x, y) => (y < 14 + d ? pale : y > 18 + d ? dim : hide)); q.poly([[38, 19 + d], [47, 20 + d], [44, 24 + d + (step % 2)], [38, 22 + d]], gum) })
      for (let i = 0; i < 5; i++) p.rect(38 + i * 2, 20 + d, 1, 2, WHITE); teeth(p, 38, 14 + d, 45, 15 + d); p.rect(48, 17 + d, 2, 2, INK); p.set(49, 17 + d, hex('#ff5a3c'))
      over(p, q => { taper(q, [[20, 24 + d, 3], [13, 28 + d, 2], [9, 33 + d, 3], [18, 40 + d, 2.4], [27 + s, 45, 1.8]], (x, y) => (y < 32 + d && x > 14 ? hide : (x + y) % 9 < 2 ? dim : hide)); claw(q, 29 + s, 46, 1, pale) }); teeth(p, 9, 32 + d, 14, 36 + d)
      return
    }
    const e = back ? -1 : 1
    over(p, q => taper(q, [[cx + e * 9, 28 + d, 2.6], [cx + e * 16, 38 + d, 2], [cx + e * 22, 39 + d - s, 1.8]], lit(iron, 1.15))); staff(cx + e * 23 - 1, 26 + d - s); over(p, q => q.rect(cx + e * 23 - 3, 37 + d - s, 6, 5, lit(iron, 1.3)))
    toe(cx - 9, s > 0 ? 1 : 0); toe(cx + 3, s < 0 ? 1 : 0)
    plates([cx - 6, 42], [cx + 6, 42], [cx + 14 + s, foot - 2], [cx - 14 + s, foot - 2])
    for (let i = 0; i < 8; i++) { const a = -2.9 + i * 0.36; p.line(cx + Math.cos(a) * 8, 14 + d + Math.sin(a) * 8, cx + Math.cos(a) * (15 + (step + i) % 2), 15 + d + Math.sin(a) * (12 + (i % 2)), dim) }
    over(p, q => {
      q.poly([[cx - 6, 43], [cx + 6, 43], [cx + 8, 33 + d], [cx + 12, 26 + d], [cx + 12, 15 + d], [cx + 7, 5 + d], [cx, 3 + d], [cx - 7, 5 + d], [cx - 12, 15 + d], [cx - 12, 26 + d], [cx - 8, 33 + d]], (x, y) => { const t = (x - cx) / 12 * 0.7 + (y - 22) / 40; return t < -0.62 ? pale : t > 0.42 ? dim : hide })
      if (back) { for (let i = 0; i < 9; i++) { q.rect(cx - 1, 7 + d + i * 4, 3, 2, pale); q.rect(cx - 1, 9 + d + i * 4, 3, 1, dim) } for (const k of [-1, 1]) for (let i = 0; i < 3; i++) q.line(cx + k * 3, 24 + d + i * 5, cx + k * (9 - i), 22 + d + i * 5, dim) }
      else { q.line(cx - 8, 27 + d, cx - 3, 34 + d, dim); q.line(cx + 8, 27 + d, cx + 3, 34 + d, dim); q.line(cx - 4, 5 + d, cx - 2, 11 + d, dim); q.line(cx + 4, 5 + d, cx + 2, 11 + d, dim) }
    })
    if (back) { teeth(p, cx - 8, 11 + d, cx - 4, 17 + d); teeth(p, cx + 6, 11 + d, cx + 3, 17 + d) } else { teeth(p, cx - 11, 14 + d, cx - 9, 23 + d); teeth(p, cx + 8, 14 + d, cx + 7, 23 + d); teeth(p, cx - 4, 7 + d, cx + 3, 7 + d) }
    p.rect(cx - 7, 40, 14, 2, belt); p.rect(cx - 7, 42, 14, 1, seamed); p.rect(cx - 7, 43, 14, 2, belt); if (!back) { p.rect(cx - 2, 40, 5, 12, belt); for (let i = 0; i < 4; i++) p.rect(cx - 2, 42 + i * 3, 5, 1, seamed) }
    if (!back) {
      over(p, q => { pipe(q, [[cx, 27 + d, 1.8], [cx + 1 + s, 33 + d, 2], [cx + s, 38 + d, 2.2], [cx, 43, 2.4]]); q.rect(cx - 4, 44, 8, 3, rim); q.rect(cx - 4, 46, 8, 1, lit(rim, 0.7)) })
      over(p, q => { q.poly([[cx - 6, 14 + d], [cx + 6, 14 + d], [cx + 6, 22 + d], [cx + 3, 30 + d], [cx - 3, 30 + d], [cx - 6, 22 + d]], (x, y) => (y < 17 + d ? pale : x > cx + 2 ? dim : hide)) })
      p.rect(cx - 5, 17 + d, 3, 2, INK); p.rect(cx + 2, 17 + d, 3, 2, INK); p.rect(cx - 4, 17 + d, 2, 1, hex('#ff5a3c')); p.rect(cx + 2, 17 + d, 2, 1, hex('#ff5a3c'))
      p.rect(cx - 4, 23 + d, 8, 3 + (step % 2), gum); for (let i = 0; i < 4; i++) p.rect(cx - 4 + i * 2, 23 + d, 1, 2, WHITE)
    }
    over(p, q => { taper(q, [[cx - e * 10, 27 + d, 3], [cx - e * 15, 32 + d, 2], [cx - e * 19, 37 + d, 3], [cx - e * 13, 43 + d, 2.2], [cx - e * 8, 46 + s, 1.8]], (x, y) => ((x * 2 + y) % 11 < 2 ? dim : hide)); claw(q, cx - e * 8, 47 + s, e, pale) }); teeth(p, cx - e * 19 - 1, 34 + d, cx - e * 18 - 1, 39 + d)
  } },

  /** A goblin in goggles, tongue out for the fine work, welding as it walks: a tank on its back, a red hose, and under its arm the head of somebody made of iron. */
  goblinWelder: { w: 52, h: 46, body: 29, paint(p, view, step) {
    const cx = 24, foot = 44, s = legs(step), d = sink(step), side = view === 'side', back = view === 'back'
    const green = hex('#9db542'), dk = hex('#6f8a33'), cap = hex('#3f3438'), vest = hex('#5a4238'), purple = hex('#7b4a86'), glove = hex('#a06ab0'), tan = hex('#d3a55c'), boot = hex('#2e2830'), grey = hex('#8b929c'), tube = hex('#d23c30'), ear = hex('#c9583e')
    const leg = (x: number, l: number, f: number) => { const up = l > 0 ? 2 : 0, k = side ? l * 3 : 0; p.line(x, 34, x + k * 0.6, foot - 6, lit(purple, f), 4); p.rect(x + k * 0.6, foot - 9 - up * 0.5, side ? 5 : 4, 3, lit(tan, f)); p.rect(x + k * 0.6, foot - 8 - up * 0.5, side ? 5 : 4, 1, lit(tan, f * 0.7)); p.rect(x + k, foot - 4 - up, 4, 3, lit(boot, f * 1.2)); p.rect(x + k - (side ? 0 : 1), foot - 2 - up, 6, 3, lit(boot, f * 1.4)) }
    // Somebody's head: a dome, one round eye, a grille for a mouth.
    const head = (x: number, y: number) => over(p, q => {
      q.ellipse(x, y - 3, 7.5, 6.5, ball(grey, x, y - 2, 7.5, 9)); q.rect(x - 7, y - 3, 14, 9, slab(grey, x - 7, 14)); q.poly([[x - 7, y + 6], [x + 7, y + 6], [x + 4, y + 10], [x - 4, y + 10]], lit(grey, 0.72)); q.rect(x - 8, y - 4, 16, 1, lit(grey, 0.55)); q.rect(x - 1, y - 9, 3, 3, GOLD); q.set(x, y - 8, tube)
      if (back) { q.rect(x - 4, y, 8, 1, lit(grey, 0.55)); q.rect(x - 4, y + 3, 8, 1, lit(grey, 0.55)); return }
      const e = side ? 1 : -1; q.ellipse(x + e * 3, y - 0.5, 2.6, 2.6, INK); q.rect(x + e * 3 - 1, y - 1, 2, 2, step % 2 ? hex('#ffd84a') : hex('#8a4a2a')); for (let i = 0; i < 3; i++) q.rect(x - e * 5 + e * i * 2 - (e < 0 ? 1 : 0), y + 3, 1, 5, tube); q.rect(x - 6, y - 7, 1, 1, STEEL); q.rect(x + 5, y - 6, 1, 1, STEEL)
    })
    const torch = (a: Pt, b: Pt) => { const n = Math.hypot(b[0] - a[0], b[1] - a[1]); p.line(a[0], a[1], b[0], b[1], tan, 2); p.line(a[0] + (b[0] - a[0]) * (n - 3) / n, a[1] + (b[1] - a[1]) * (n - 3) / n, b[0], b[1], STEEL, 1) }
    const tank = (x: number, y: number, w: number) => over(p, q => { q.rect(x, y, w, 12, slab(tan, x, w)); q.rect(x + 1, y - 1, w - 2, 1, lit(tan, 1.3)); q.rect(x + 1, y + 12, w - 2, 1, lit(tan, 0.6)); q.rect(x, y + 3, w, 1, vest); q.rect(x, y + 8, w, 1, vest); q.rect(x + w / 2 - 1, y - 3, 2, 2, grey) })
    const hoseTo = (a: Pt, by: Pt, b: Pt) => { for (let i = 0; i <= 24; i++) { const t = i / 24; p.rect(Math.round((1 - t) ** 2 * a[0] + 2 * t * (1 - t) * by[0] + t * t * b[0]), Math.round((1 - t) ** 2 * a[1] + 2 * t * (1 - t) * by[1] + t * t * b[1]), 2, 2, i % 4 === 0 ? lit(tube, 1.3) : tube) } }
    const bigEar = (q: Pixels, x: number, y: number, dir: number, len: number, f: number) => { q.poly([[x, y - 2], [x + dir * len, y - 6 - s], [x + dir * len * 0.6, y + 1], [x, y + 3]], lit(green, f)); if (!back) q.poly([[x + dir, y - 0.5], [x + dir * len * 0.8, y - 4 - s], [x + dir * len * 0.5, y + 0.5], [x + dir, y + 1.5]], lit(ear, f)) }
    const [sx, sy] = seam(view, step)
    if (side) {
      const x = cx - 3
      leg(x - 1, -s, 0.66); head(sx + 4, sy - 1); taper(p, [[x + 5, 28 + d, 2], [sx - 1, sy + 6, 1.8]], dk); p.rect(sx - 2, sy + 5, 5, 4, lit(glove, 0.8))
      leg(x - 2, s, 1)
      over(p, q => { q.poly([[x - 5, 34], [x + 4, 34], [x + 8, 24 + d], [x + 4, 20 + d], [x - 4, 23 + d]], ball(vest, x, 28, 8, 8)); q.rect(x - 5, 33, 9, 2, tan) })
      tank(x - 11, 20 + d, 6)
      over(p, q => {
        bigEar(q, x + 5, 15 + d, -1, 12, 1)
        q.rect(x + 3, 11 + d, 11, 10, green); q.rect(x + 4, 21 + d, 8, 1, dk); q.poly([[x + 13, 13 + d], [x + 20, 18 + d], [x + 17, 20 + d], [x + 13, 18 + d]], lit(green, 1.15)); q.ellipse(x + 7.5, 12 + d, 6, 5.5, (_u, v) => (v < 13 + d ? v < 8 + d ? lit(cap, 1.5) : cap : null)); q.line(x + 7, 7 + d, x + 7, 12 + d, tan); q.rect(x + 2, 13 + d, 3, 3, cap)
      })
      p.rect(x + 3, 13 + d, 9, 1, cap); p.ellipse(x + 12, 14 + d, 2.8, 2.8, GOLD); p.rect(x + 11, 13 + d, 3, 2, WHITE); p.rect(x + 13, 13 + d, 1, 2, INK)
      p.rect(x + 8, 19 + d, 7, 1, INK); p.set(x + 7, 18 + d, INK); p.rect(x + 13, 18 + d, 1, 1, WHITE); p.rect(x + 12, 20 + d, 2, 3 + (step % 2), hex('#c94a7a')); bigEar(p, x + 5, 15 + d, -1, 12, 1)
      hoseTo([x - 9, 32 + d], [x + 2, 43], [sx - 9, sy + 2])
      over(p, q => { taper(q, [[x + 1, 25 + d, 3], [x + 4, 30 + d, 2.2], [sx - 8, sy + 1, 2]], (_u, v) => (v < 27 + d ? tan : green)); q.rect(sx - 10, sy - 1, 5, 5, glove) }); torch([sx - 6, sy], [sx - 1, sy])
      return
    }
    const x = back ? cx + 2 : cx - 2
    leg(x - 5, s, 1); leg(x + 1, -s, 0.8)
    if (back) { head(sx + 4, sy + 1); taper(p, [[x - 6, 25 + d, 2.4], [x - 10, 29 + d, 2]], green) }
    over(p, q => { q.rect(x - 6, 22 + d, 12, 12 - d, slab(vest, x - 6, 12)); q.rect(x - 6, 32, 12, 2, tan); if (!back) { q.rect(x - 1, 24 + d, 2, 8 - d, INK); q.line(x - 5, 23 + d, x - 2, 31, tube) } })
    if (back) { over(p, q => { taper(q, [[x + 6, 25 + d, 2.8], [x + 9, 30 + d, 2.2], [x + 6, 34 + d, 2]], (_u, v) => (v < 27 + d ? tan : dk)); q.rect(x + 5, 33 + d, 5, 4, glove) }); tank(x - 4, 21 + d, 8); hoseTo([x + 3, 32 + d], [x + 6, 40], [x + 7, 36 + d]) }
    over(p, q => {
      bigEar(q, x - 6, 15 + d, -1, 11, 1); bigEar(q, x + 5, 15 + d, 1, 11, 0.8)
      q.rect(x - 6, 10 + d, 12, 11, (u: number) => (u > x + 2 ? dk : green)); q.rect(x - 4, 21 + d, 8, 1, dk); q.ellipse(x, 12 + d, 6.6, 5.6, (u, v) => (v < 13 + d ? v < 9 + d && u < x + 1 ? lit(cap, 1.5) : cap : null)); if (back) q.rect(x - 6, 12 + d, 12, 5, cap); q.rect(x - 1, 7 + d, 2, 5, tan)
    })
    if (back) { p.rect(x - 6, 13 + d, 12, 1, tan); p.rect(x - 1, 12 + d, 3, 3, GOLD); return }
    p.rect(x - 6, 13 + d, 12, 1, cap); for (const k of [-1, 1]) { p.ellipse(x + k * 3, 14 + d, 2.9, 2.9, GOLD); p.rect(x + k * 3 - 1, 13 + d, 3, 3, WHITE); p.rect(x + k * 3, 14 + d, 1, 2, INK) }
    p.poly([[x - 1, 15 + d], [x + 1, 15 + d], [x + 2, 19 + d], [x - 2, 19 + d]], lit(green, 1.2)); p.rect(x - 4, 19 + d, 8, 1, INK); p.rect(x - 3, 18 + d, 1, 1, WHITE); p.rect(x + 1, 20 + d, 2, 3 + (step % 2), hex('#c94a7a'))
    over(p, q => taper(q, [[x + 7, 25 + d, 2.8], [x + 11, 28 + d, 2.2]], dk)); head(sx + 7, sy); over(p, q => q.rect(sx + 6, sy + 8, 6, 4, lit(glove, 0.85)))
    hoseTo([x - 7, 26 + d], [x - 14, 42], [x - 3, sy + 4])
    over(p, q => { taper(q, [[x - 7, 25 + d, 2.8], [x - 10, 30 + d, 2.2], [x - 3, sy + 2, 2]], (_u, v) => (v < 27 + d ? tan : green)); q.rect(x - 4, sy, 5, 5, glove) }); torch([x + 1, sy + 1], [sx - 1, sy + 1])
  }, spark(p, view, step) {
    const [x, y] = seam(view, step), hot = hex('#bfeaff')
    if (view === 'back') { for (let i = 0; i < 4; i++) { const a = i * 1.9 + step * 1.3; p.set(x + Math.cos(a) * (3 + i) + 1, y - 10 + Math.sin(a) * 3, i % 2 ? FLAME : WHITE) } return }
    p.rect(x - 2, y - 1, 4, 4, hot); p.rect(x - 1, y, 2, 2, WHITE)
    for (let i = 0; i < 8; i++) { const a = i * 0.785 + step * 0.9, r = 4 + ((i * 3 + step * 2) % 4) * 1.5; p.set(x + Math.cos(a) * r, y + 0.5 + Math.sin(a) * r, i % 3 === 0 ? WHITE : i % 3 === 1 ? FLAME : hex('#ff9a3c')) }
  } },

  /** A wild elf gone grey in the woods, squatting on bony knees with the arms held out: a perch for squirrels, hung with little gold bells. */
  derangedHermit: { w: 70, h: 54, body: 30, paint(p, view, step) {
    const cx = 35, foot = 52, s = legs(step), d = sink(step), side = view === 'side', back = view === 'back'
    const skin = hex('#d9b894'), dim = lit(skin, 0.72), grey = hex('#a9a4b4'), dusk = hex('#6f6880'), light = hex('#d8d5de'), rag = hex('#5a4a38'), dark = hex('#251f2b'), moss = hex('#6f8040')
    const strand = (q: Pixels, a: Pt, b: Pt, i: number) => { q.line(a[0], a[1], (a[0] + b[0]) / 2 + (i % 2), (a[1] + b[1]) / 2, i % 3 === 0 ? light : i % 3 === 1 ? grey : dusk, 2); q.line((a[0] + b[0]) / 2 + (i % 2), (a[1] + b[1]) / 2, b[0], b[1], i % 3 === 0 ? grey : i % 3 === 1 ? grey : dusk, i % 2 ? 1 : 2) }
    const bells = (x: number, y: number, u: number, v: number) => { for (let i = 0; i < 5; i++) { const t = i / 4, w = (i + step) % 2; p.line(x + (u - x) * t, y + (v - y) * t, x + (u - x) * t, y + (v - y) * t + 2 + w, dark); p.rect(x + (u - x) * t - 0.5, y + (v - y) * t + 3 + w, 2, 2, i % 2 ? GOLD : lit(GOLD, 1.3)) } }
    const hand = (q: Pixels, x: number, y: number, dir: number, f: RGB) => { q.rect(x - 2, y - 1, 5, 3, f); q.line(x + dir * 2, y, x + dir * 5, y - 2, f); q.line(x + dir * 2, y + 1, x + dir * 5, y, f) }
    if (side) {
      const x = 32, reach = s
      over(p, q => { taper(q, [[x - 4, 27 + d, 2], [x - 12, 26 + d, 1.6], [x - 19, 25 + d + reach, 1.4]], dim); hand(q, x - 20, 25 + d + reach, -1, dim) }); squirrel(p, x - 20, 23 + d + reach, -1, s > 0 ? 1 : 0)
      const leg = (l: number, f: number) => over(p, q => { taper(q, [[x - 3, 40, 3.6], [x + 6 + l, 36 + d, 3.4], [x + 3 + l * 2, 44, 2.2], [x + 2 + l * 4, foot - 2 - (l > 0 ? 1 : 0), 1.6]], ball(lit(skin, f), x + 4, 40, 8, 9)); q.rect(x + 1 + l * 4, foot - 1 - (l > 0 ? 1 : 0), 8, 2, lit(skin, f)); q.rect(x + 8 + l * 4, foot - 1 - (l > 0 ? 1 : 0), 1, 1, lit(skin, f * 0.7)) })
      leg(-s, 0.7)
      over(p, q => { q.poly([[x - 7, 22 + d], [x + 4, 22 + d], [x + 5, 34 + d], [x + 3, 45], [x + 1, 43], [x - 2, 46], [x - 5, 43], [x - 9, 45]], (u, v) => ((u + v * 2) % 9 < 2 ? moss : u < x - 4 ? lit(rag, 0.7) : rag)) })
      leg(s, 1)
      over(p, q => { q.rect(x + 1, 13 + d, 9, 10, dark); q.rect(x + 4, 13 + d, 6, 9, skin); q.poly([[x + 9, 15 + d], [x + 14, 19 + d], [x + 9, 20 + d]], skin); q.poly([[x + 5, 21 + d], [x + 10, 21 + d], [x + 11, 24 + d], [x + 7, 23 + d]], skin) })
      over(p, q => { for (let i = 0; i < 13; i++) strand(q, [x + 6 - i, 11 + d + i * 0.6], [x - 3 - i * 0.9 - (i % 3), 24 + d + i * 1.3 + ((i + step) % 2)], i); q.ellipse(x + 1, 14 + d, 7.5, 6.5, (u, v) => ((u * 2 + v) % 5 < 2 ? light : (u + v) % 4 === 0 ? dusk : grey)); for (let i = 0; i < 9; i++) { const a = -3.5 + i * 0.36; q.line(x + 1 + Math.cos(a) * 6, 14 + d + Math.sin(a) * 6, x + 1 + Math.cos(a) * (11 + (i + step) % 2), 14 + d + Math.sin(a) * (10 + (i % 2)), i % 2 ? grey : light, i % 2 ? 1 : 2) } q.rect(x + 5, 12 + d, 4, 2, grey); q.rect(x + 8, 12 + d, 1, 4, dusk) })
      over(p, q => { q.poly([[x + 3, 20 + d], [x - 6, 15 + d], [x + 1, 15 + d], [x + 5, 17 + d]], skin); q.line(x + 1, 17 + d, x - 3, 16 + d, dim) })
      p.rect(x + 7, 16 + d, 3, 3, WHITE); p.rect(x + 9, 17 + d, 1, 1, INK); p.rect(x + 6, 15 + d, 4, 1, dusk); p.rect(x + 7, 21 + d, 4, 1, dark); p.set(x + 8, 21 + d, WHITE)
      over(p, q => { taper(q, [[x - 1, 27 + d, 2.4], [x + 9, 29 + d, 1.8], [x + 20, 26 + d - reach, 1.5]], skin); hand(q, x + 21, 26 + d - reach, 1, skin) }); bells(x + 7, 29 + d, x + 18, 27 + d - reach); squirrel(p, x + 21, 24 + d - reach, step === 2 ? -1 : 1, s < 0 ? 1 : 0)
      squirrel(p, x - 3, 12 + d, 1, d); runner(p, 16 + s * 2, foot, 1, s); runner(p, 57 - s * 2, foot, 1, -s)
      return
    }
    const arm = (e: number, f: number) => { const lift = e * s; over(p, q => { taper(q, [[cx + e * 7, 26 + d, 2.4], [cx + e * 15, 30 + d, 1.8], [cx + e * 24, 26 + d + lift, 1.5]], lit(skin, f)); hand(q, cx + e * 25, 26 + d + lift, e, lit(skin, f)) }); bells(cx + e * 12, 30 + d, cx + e * 22, 28 + d + lift) }
    arm(-1, 1); arm(1, 0.82)
    for (const e of [-1, 1]) over(p, q => { const l = e * s > 0 ? 2 : 0, f = lit(skin, e < 0 ? 1 : 0.82); if (back) { taper(q, [[cx + e * 5, 42, 3.4], [cx + e * 13, 38 + d, 4], [cx + e * 10, 46 - l, 2]], f) } else taper(q, [[cx + e * 4, 42, 3.4], [cx + e * 13, 37 + d, 4.4], [cx + e * 11, 44 - l, 2.4], [cx + e * 9, foot - 2 - l, 1.8]], ball(f, cx + e * 12, 39, 6, 7)); q.rect(cx + e * 9 - 4, foot - 2 - l, 7, 3, f); for (let i = 0; i < 3; i++) q.rect(cx + e * 9 - 3 + i * 2, foot - l, 1, 1, dim) })
    over(p, q => q.poly([[cx - 7, 23 + d], [cx + 7, 23 + d], [cx + 6, 36], [cx + 7, 46], [cx + 3, 44], [cx, 48], [cx - 3, 44], [cx - 7, 46], [cx - 6, 36]], (u, v) => ((u * 2 + v) % 11 < 2 ? moss : u > cx + 3 ? lit(rag, 0.7) : rag)))
    if (back) {
      over(p, q => { for (const i of [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12]) strand(q, [cx - 7 + i * 1.15, 14 + d], [cx - 11 + i * 1.8, 38 + d + (i * 5) % 6 + (i + step) % 2], i); q.ellipse(cx, 15 + d, 8.5, 8, (u, v) => ((u * 2 + v) % 5 < 2 ? light : (u + v) % 4 === 0 ? dusk : grey)); for (let i = 0; i < 12; i++) { const a = -3.4 + i * 0.33; q.line(cx + Math.cos(a) * 6, 14 + d + Math.sin(a) * 6, cx + Math.cos(a) * (12 + (i + step) % 2), 14 + d + Math.sin(a) * (11 + (i % 2)), i % 2 ? grey : light, i % 2 ? 1 : 2) } })
    } else {
      over(p, q => {
        for (const e of [-1, 1]) for (let i = 0; i < 6; i++) strand(q, [cx + e * (3 + i), 12 + d], [cx + e * (4 + i * 1.05) - 1, 30 + d + (i * 5) % 7 + (i + step) % 2], i + (e > 0 ? 1 : 0))
        q.rect(cx - 5, 13 + d, 10, 16, dark); q.rect(cx - 4, 14 + d, 8, 13, (u: number) => (u > cx + 1 ? dim : skin)); q.poly([[cx - 1, 17 + d], [cx + 1, 17 + d], [cx + 2, 21 + d], [cx - 2, 21 + d]], lit(skin, 1.2))
        for (const e of [-1, 1]) q.poly([[cx + e * 7, 15 + d], [cx + e * 14, 11 + d - (step === 2 ? 1 : 0)], [cx + e * 8, 19 + d]], e < 0 ? skin : dim)
        q.ellipse(cx, 10 + d, 8, 4.6, (u, v) => ((u * 2 + v) % 5 < 2 ? light : (u + v) % 4 === 0 ? dusk : grey)); for (let i = 0; i < 11; i++) { const a = -3.2 + i * 0.33; q.line(cx + Math.cos(a) * 6, 11 + d + Math.sin(a) * 4, cx + Math.cos(a) * (12 + (i + step) % 2), 12 + d + Math.sin(a) * (9 + (i % 2)), i % 2 ? grey : light, i % 2 ? 1 : 2) }
        q.line(cx - 1, 12 + d, cx - 2, 16 + d, grey, 1); q.line(cx + 3, 12 + d, cx + 4, 18 + d, grey, 1)
      })
      p.rect(cx - 4, 16 + d, 3, 3, WHITE); p.set(cx - 3, 17 + d, INK); p.rect(cx + 1, 17 + d, 3, 2, WHITE); p.set(cx + 1 + (step >> 1), 17 + d, INK); p.rect(cx - 4, 22 + d, 8, 3, dark); for (const i of [-3, -1, 2]) p.rect(cx + i, 22 + d, 1, 1, WHITE); for (const i of [-2, 1]) p.rect(cx + i, 24 + d, 1, 1, WHITE)
    }
    squirrel(p, cx - 25, 24 + d - s, 1, s > 0 ? 1 : 0); squirrel(p, cx + 25, 24 + d + s, step === 2 ? 1 : -1, s < 0 ? 1 : 0); squirrel(p, cx + 6, 15 + d, -1, d)
    runner(p, cx - 19 + s * 2, foot, back ? -1 : 1, s); squirrel(p, cx + 19, foot, back ? 1 : -1, d)
  } },
} satisfies Record<string, Beast>
