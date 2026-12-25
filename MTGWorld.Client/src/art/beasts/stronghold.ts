import { type Fill, hex, lit, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, GOLD, INK, legs, man, orb, sink, slab, STEEL, WHITE, WOOD } from './tools.ts'

type Pt = [number, number]

/** A straight piece as thick one way as another, which a line is not. */
const bar = (p: Pixels, [x0, y0]: Pt, [x1, y1]: Pt, wide: number, f: Fill) => {
  const n = Math.hypot(x1 - x0, y1 - y0) || 1, u = (-(y1 - y0) / n) * wide / 2, v = ((x1 - x0) / n) * wide / 2
  p.poly([[x0 + u, y0 + v], [x1 + u, y1 + v], [x1 - u, y1 - v], [x0 - u, y0 - v]], f)
}
/** A limb through several joints, round at each. */
const limb = (p: Pixels, at: Pt[], wide: number, f: Fill) => at.forEach((a, i) => { p.ellipse(a[0], a[1], wide / 2, wide / 2, f); if (i) bar(p, at[i - 1], a, wide, f) })

/** Something in front of what is painted already, with a dark edge where the two meet to tell them apart. */
const before = (p: Pixels, draw: (q: Pixels) => void) => {
  const q = new Pixels(p.w, p.h), own = new Pixels(p.w, p.h)
  draw(q); own.data.set(q.data); q.outline()
  for (let y = 0; y < q.h; y++) for (let x = 0; x < q.w; x++) if (own.solid(x, y) || (q.solid(x, y) && p.solid(x, y))) { const k = (y * q.w + x) * 4; p.set(x, y, [q.data[k], q.data[k + 1], q.data[k + 2]]) }
}
/** A point of the curve that leaves a for c by way of b. */
const curve = (a: Pt, b: Pt, c: Pt, t: number): Pt => [(1 - t) * (1 - t) * a[0] + 2 * t * (1 - t) * b[0] + t * t * c[0], (1 - t) * (1 - t) * a[1] + 2 * t * (1 - t) * b[1] + t * t * c[1]]
/** A ringed body along a curve, from so thick to so thick. */
const worm = (p: Pixels, a: Pt, b: Pt, c: Pt, r0: number, r1: number, f: RGB, ring: RGB, n = 24) => {
  for (let i = 0; i <= n; i++) { const t = i / n, [x, y] = curve(a, b, c, t), r = r0 + (r1 - r0) * t; p.ellipse(x, y, r, r * 0.92, i % 3 === 0 ? ring : ball(f, x, y, r, r)) }
}

/** Stronghold. */
export const STRONGHOLD = {
  /** A family of the Kor on their way: he with a spear, she with a spear, black hair in the wind, and the little one with a cat that isn't sure about any of this. */
  nomadsEnKor: { w: 64, h: 46, body: 30, paint(p, view, step) {
    const foot = 44, side = view === 'side', back = view === 'back', skin = hex('#93a9cf'), tan = hex('#b98a3e'), hide = hex('#8f6330'), locks = hex('#262338'), strap = hex('#5a3a26'), gleam = hex('#454268')
    const spear = (q: Pixels, x: number, lift: number) => {
      q.rect(x, 12 - lift, 1, foot - 12, lit(WOOD, 1.15))
      q.rect(x, 3 - lift, 1, 9, STEEL); q.rect(x - 1, 6 - lift, 3, 4, STEEL); q.rect(x - 2, 8 - lift, 1, 2, STEEL); q.rect(x + 2, 8 - lift, 1, 2, lit(STEEL, 0.72)); q.rect(x + 1, 6 - lift, 1, 5, lit(STEEL, 0.72)); q.rect(x - 1, 12 - lift, 3, 1, GOLD)
    }
    // The wind blows one way for all three of them.
    const mane = (q: Pixels, hx: number, hy: number, long: number, st: number, dir: number) => {
      const w = legs(st), x = dir > 0 ? hx + 6 : hx + 2
      for (const [y, k, sag] of [[0, 1, 0], [2, 0.86, 2], [4, 0.62, 4]]) q.poly([[x, hy + y - 1], [x + dir * long * k * 0.5, hy + y - 1 - w], [x + dir * long * k, hy + y + sag + w * (y === 2 ? -1 : 1)], [x + dir * long * k * 0.45, hy + y + 2], [x, hy + y + 3]], y === 2 ? gleam : locks)
    }
    const crown = (q: Pixels, hx: number, hy: number) => {
      if (back) { q.rect(hx + 1, hy - 2, 6, 2, locks); q.rect(hx, hy - 1, 8, 8, locks); q.rect(hx + 2, hy, 1, 6, gleam); q.rect(hx + 5, hy + 1, 1, 6, gleam) }
      else if (side) { q.rect(hx, hy - 2, 6, 2, locks); q.rect(hx - 1, hy - 1, 6, 3, locks); q.rect(hx - 1, hy + 1, 3, 6, locks); q.rect(hx + 3, hy + 3, 2, 2, skin); q.rect(hx + 1, hy + 2, 2, 2, lit(skin, 0.8)) }
      else { q.rect(hx + 1, hy - 2, 6, 2, locks); q.rect(hx, hy - 1, 8, 2, locks); q.rect(hx + 3, hy + 1, 2, 1, locks); q.rect(hx - 2, hy + 2, 2, 2, skin); q.rect(hx + 8, hy + 2, 2, 2, lit(skin, 0.8)); q.set(hx - 2, hy + 1, skin); q.set(hx + 9, hy + 1, lit(skin, 0.8)) }
    }
    const grown = (q: Pixels, cx: number, st: number, her: boolean, hold: number) => {
      const m = man(q, { cx, foot, view, step: st, skin, body: her ? lit(tan, 1.14) : tan, legs: hide, trim: strap, sleeve: skin, bw: her ? 8 : 9, torso: her ? 9 : 10, leg: her ? 7 : 8, bare: side ? 'both' : hold > 0 ? 'far' : 'near' }), { hx, hy, top, hip } = m
      if (her) q.poly([[m.l, hip - 1], [m.r, hip - 1], [m.r + 1 + (side ? 1 : 0), hip + 4], [m.l - 1, hip + 4]], slab(lit(tan, 1.14), m.l, 9))
      if (!back) { q.line(her ? m.r - 1 : m.l, top, her ? m.l : m.r - 1, hip - 3, strap); if (!side) { q.poly([[cx - 2, top], [cx + 2, top], [cx, top + 3]], skin) } } else q.line(m.l, top, m.r - 1, hip - 3, strap)
      const wind = side || back ? -1 : 1
      mane(q, hx, hy, her ? 12 : 10, st, wind); crown(q, hx, hy)
      if (!back && !her) { q.rect(hx + (side ? 5 : 3), hy + 7, 2, 2, hex('#d6dcec')); q.rect(hx + (side ? 6 : 3), hy + 9, 1, 2, hex('#d6dcec')) }
      if (!back) { if (side) q.rect(hx + 5, hy + 3, 3, 1, locks); else { q.rect(hx + 1, hy + 3, 2, 1, locks); q.rect(hx + 5, hy + 3, 2, 1, locks) } }
      if (side) { const x = cx + 7; spear(q, x, sink(st)); limb(q, [[cx, top + 2], [cx + 3, top + 6], [x, top + 4]], 2.6, lit(skin, 1.08)); q.rect(x - 1, top + 3, 4, 2, skin) }
      else { const x = cx + hold * 8; spear(q, x, sink(st)); limb(q, [[cx + hold * (her ? 4 : 5), top + 2], [x + 0.5, top + 5]], 2.6, hold < 0 ? lit(skin, 1.08) : lit(skin, 0.84)); q.rect(x - 1, top + 4, 4, 2, skin) }
    }
    const cat = (q: Pixels, x: number, y: number) => {
      const fur = hex('#c9713c')
      if (side) { q.ellipse(x + 3, y, 4, 2.6, fur); q.ellipse(x + 7, y - 2, 2.6, 2.4, fur); q.poly([[x + 5, y - 3], [x + 5, y - 7], [x + 7, y - 4]], fur); q.poly([[x + 7, y - 4], [x + 9, y - 7], [x + 9, y - 3]], lit(fur, 0.8)); q.rect(x + 8, y - 3, 1, 2, hex('#e8ff70')) }
      else { q.ellipse(x, y + 1, 5, 2.6, fur); q.line(x - 5, y + 2, x - 6, y + 5 + sink(step), fur, 2); const h = x + 3; q.ellipse(h, y - 1, 3.4, 2.8, fur); q.poly([[h - 3, y - 2], [h - 4, y - 6], [h - 1, y - 3]], fur); q.poly([[h + 1, y - 3], [h + 4, y - 6], [h + 3, y - 2]], lit(fur, 0.8)); q.rect(h - 2, y - 2, 2, 2, hex('#e8ff70')); q.rect(h + 1, y - 2, 2, 2, hex('#e8ff70')); q.set(h - 1, y - 1, INK); q.set(h + 1, y - 1, INK) }
    }
    const child = (q: Pixels, cx: number, st: number) => {
      const m = man(q, { cx, foot, view, step: st, skin, body: lit(tan, 1.3), legs: hide, trim: strap, sleeve: skin, bw: 7, torso: 6, leg: 4, bare: 'both' }), { hx, hy, top } = m
      mane(q, hx, hy, 6, st, side || back ? -1 : 1); crown(q, hx, hy)
      if (back) { q.rect(cx - 5, top + 2, 2, 3, skin); q.rect(cx + 4, top + 2, 2, 3, lit(skin, 0.8)); q.line(cx + 5, top + 4, cx + 7, top + 7 + sink(st), hex('#c9713c'), 2); return }
      cat(q, side ? cx + 1 : cx, top + 3); if (side) q.rect(cx, top + 3, 5, 2, lit(skin, 1.08)); else { q.rect(cx - 5, top + 2, 2, 3, skin); q.rect(cx - 4, top + 4, 3, 2, skin); q.rect(cx + 4, top + 3, 2, 2, lit(skin, 0.8)) }
    }
    const other = (step + 2) % 4
    if (side) { grown(p, 15, other, true, 1); before(p, q => grown(q, 45, step, false, 1)); before(p, q => child(q, 30, (step + 1) % 4)) }
    else if (back) { before(p, q => child(q, 31, (step + 1) % 4)); before(p, q => grown(q, 42, step, false, 1)); before(p, q => grown(q, 20, other, true, -1)) }
    else { grown(p, 19, step, false, -1); before(p, q => grown(q, 42, other, true, 1)); before(p, q => child(q, 31, (step + 1) % 4)) }
  } },

  /** Four red serpents that share one body and don't agree on where it is going; each spits when it has a mind to. */
  spittingHydra: { w: 86, h: 64, body: 42, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = side ? 36 : 43, foot = 62, s = legs(step), d = sink(step)
    const red = hex('#c23b3e'), wine = hex('#7f2134'), belly = hex('#e8946a'), hide = hex('#8f3138'), claw = hex('#d9cdb8'), fang = hex('#f4ead6'), eye = hex('#ffd84a'), spit = hex('#b8f0c0'), gum = hex('#4a1226')
    /** What each head is up to, a step behind the one beside it. */
    const way = (i: number) => (step + i) % 4
    const neck = (q: Pixels, a: Pt, b: Pt, c: Pt, r0: number, r1: number, out: number, tone = 1) => {
      const f = lit(red, tone), n = 30
      for (let i = 1; i < 10; i++) { const t = i / 10, [x, y] = curve(a, b, c, t), [u, v] = curve(a, b, c, t + 0.02), l = Math.hypot(u - x, v - y) || 1, nx = ((v - y) / l) * out, ny = (-(u - x) / l) * out, r = r0 + (r1 - r0) * t; q.poly([[x + nx * r * 0.7 - ny * 2, y + ny * r * 0.7 + nx * 2], [x + nx * (r + 4), y + ny * (r + 4)], [x + nx * r * 0.7 + ny * 2, y + ny * r * 0.7 - nx * 2]], lit(wine, tone * 0.9)) }
      for (let i = 0; i <= n; i++) { const t = i / n, [x, y] = curve(a, b, c, t), r = r0 + (r1 - r0) * t; q.ellipse(x, y, r, r, i % 4 === 0 ? lit(red, tone * 0.72) : ball(f, x, y, r, r)) }
    }
    /** A head seen from its side, with its jaw so far down. */
    const jaws = (q: Pixels, x: number, y: number, e: number, open: number, tone = 1) => {
      const f = lit(red, tone), at = (u: number, v: number): Pt => [x + e * u, y + v]
      for (const [u, v] of [[-5, -4], [-2, -6], [1, -6]]) q.poly([at(u + 1, v + 4), at(u - 3, v - 2), at(u + 4, v + 3)], lit(wine, tone))
      q.poly([at(-3, 2), at(7, 2 + open * 0.4), at(8, 3 + open), at(5, 5 + open), at(-3, 5)], lit(red, tone * 0.76)); if (open > 1) q.poly([at(-1, 1), at(9, 1), at(7, 2 + open), at(0, 3)], gum)
      q.poly([at(-5, -3), at(-1, -5), at(4, -4), at(7, -2), at(11, -2), at(12, 0), at(11, 2), at(-4, 3)], ball(f, x + e * 3, y - 1, 8, 5)); q.poly([at(9, -2), at(11, -5), at(11.5, -1)], lit(wine, tone))
      for (const [u, l] of [[10, 4], [7, 2], [4, 2]]) q.rect(x + e * u - 0.5, y + 1, 1, open > 1 ? l : 2, fang); if (open > 1) { q.rect(x + e * 7 - 0.5, y + 1 + open, 1, 2, fang) }
      q.rect(x + (e > 0 ? 2 : -4), y - 2, 3, 2, eye); q.rect(x + e * 4 - 0.5, y - 2, 1, 2, INK); q.line(x + e * 1, y - 3, x + e * 6, y - 2, lit(wine, tone))
      if (open > 4) for (const [u, v] of [[12, 5], [15, 7], [16, 4]]) q.rect(x + e * u - 0.5, y + v, u === 15 ? 2 : 1, u === 15 ? 2 : 1, spit)
    }
    /** And one that looks straight at you. */
    const stare = (q: Pixels, x: number, y: number, open: number) => {
      for (const e of [-1, 1]) for (const [u, v] of [[3, -5], [6, -2]]) q.poly([[x + e * (u - 2), y + v + 3], [x + e * (u + 3), y + v - 3], [x + e * (u + 1), y + v + 4]], wine)
      q.poly([[x - 5, y + 2], [x + 5, y + 2], [x + 4, y + 6 + open], [x - 4, y + 6 + open]], lit(red, 0.76)); q.poly([[x - 4, y + 3], [x + 4, y + 3], [x + 3, y + 5 + open], [x - 3, y + 5 + open]], gum)
      orb(q, x, y - 0.5, 6.4, 5.4, red); q.poly([[x - 4, y], [x + 4, y], [x + 5, y + 4], [x - 5, y + 4]], slab(red, x - 5, 10)); q.set(x - 2, y + 2, INK); q.set(x + 1, y + 2, INK)
      for (const e of [-1, 1]) { q.rect(x + (e < 0 ? -5 : 2), y - 2, 3, 2, eye); q.rect(x + (e < 0 ? -3 : 2), y - 2, 1, 2, INK); q.line(x + e * 5.5 - 0.5, y - 4, x + e * 1.5 - 0.5, y - 2.6, wine); q.rect(x + (e < 0 ? -4 : 3), y + 4, 1, 3, fang) }
      q.rect(x - 1.5, y + 4, 1, 1, fang); q.rect(x + 1, y + 4, 1, 1, fang)
      if (open > 3) for (const [u, v] of [[-2, 9], [2, 11], [0, 14]]) q.rect(x + u, y + v, 2, 2, spit)
    }
    /** A long thin leg with a hand full of claws. */
    const leg = (q: Pixels, a: Pt, k: Pt, f: Pt, tone: number, e: number) => { limb(q, [a, k, f], 5, lit(hide, tone * 1.15)); for (const u of [-3, 0, 3]) { limb(q, [f, [f[0] + u + e * 2, foot - 1 - (foot - 2 - f[1]) * 0.8]], 2.4, lit(hide, tone * 1.3)); q.rect(f[0] + u + e * 3.4, foot - 1 - (foot - 2 - f[1]) * 0.8, 1, 2, claw) } }
    const gape = (i: number) => [3, 6, 4, 1][way(i)], nod = (i: number) => [0, 1, 0, -1][way(i)]
    if (side) {
      const x = cx - 12, y = 42 + d
      worm(p, [x - 6, y + 2], [x - 22, y + 14], [x - 18, y - 6 + s * 2], 6, 1.4, red, wine, 27)
      leg(p, [x - 5, y + 4], [x - 9 - s * 2, y + 11], [x - 7 - s * 5, foot - 3 - (s < 0 ? 3 : 0)], 0.72, 1); leg(p, [x + 14, y + 4], [x + 17 + s * 2, y + 11], [x + 15 + s * 5, foot - 3 - (s > 0 ? 3 : 0)], 0.72, 1)
      const o: Pt = [cx + 2, y - 2]
      before(p, q => { neck(q, [o[0] - 2, o[1]], [cx - 26, 26 + nod(0)], [cx - 6, 14 + nod(0)], 6, 4, -1, 0.8); jaws(q, cx - 4, 13 + nod(0), 1, gape(0), 0.86) })
      before(p, q => { neck(q, o, [cx + 0, 18], [cx + 15, 11 + nod(1)], 6, 4, -1, 0.92); jaws(q, cx + 18, 11 + nod(1), 1, gape(1)) })
      before(p, q => { orb(q, x, y, 14, 9.5, red); for (let i = 0; i < 5; i++) for (let j = 0; j < 2; j++) q.rect(x - 9 + i * 4 + j * 2, y - 5 + j * 4, 2, 1, lit(red, 0.72)); for (let i = 0; i < 5; i++) q.poly([[x - 10 + i * 4, y - 7 - (i % 4 ? 1 : 0)], [x - 11 + i * 4, y - 12], [x - 7 + i * 4, y - 7 - (i % 4 ? 1 : 0)]], wine) })
      before(p, q => { neck(q, [o[0], o[1] + 3], [cx + 18, 50], [cx + 20, 32 + nod(2)], 6, 4, 1); jaws(q, cx + 24, 30 + nod(2), 1, gape(2)) })
      before(p, q => { neck(q, [o[0] - 2, o[1] + 6], [cx + 12, 58], [cx + 24, 51 + nod(3)], 5.6, 3.6, -1); jaws(q, cx + 28, 50 + nod(3), 1, gape(3)) })
      before(p, q => { leg(q, [x - 7, y + 4], [x - 11 + s * 2, y + 11], [x - 9 + s * 5, foot - 3 - (s > 0 ? 3 : 0)], 1, 1); leg(q, [x + 9, y + 4], [x + 13 - s * 2, y + 11], [x + 10 - s * 5, foot - 3 - (s < 0 ? 3 : 0)], 1, 1) })
      return
    }
    const y = 44 + d, e = back ? -1 : 1
    const trunk = (q: Pixels) => {
      orb(q, cx, y, 12.5, 10.5, red); if (!back) { q.ellipse(cx, y + 3, 7, 7.4, belly); for (let i = 0; i < 5; i++) q.rect(cx - 6, y - 2 + i * 3, 12, 1, lit(belly, 0.76)) } else { for (let i = 0; i < 12; i++) q.rect(cx - 9 + (i * 5) % 18, y - 6 + i * 1.2, 2, 1, lit(red, 0.72)); for (let i = 0; i < 4; i++) q.poly([[cx - 2.5, y - 3 + i * 4], [cx, y - 9 + i * 4], [cx + 2.5, y - 3 + i * 4]], wine) }
    }
    const feet = (q: Pixels) => { leg(q, [cx - 9, y + 3], [cx - 15, y + 9], [cx - 13, foot - 3 - (s > 0 ? 3 : 0)], 1, -0.6); leg(q, [cx + 9, y + 3], [cx + 15, y + 9], [cx + 13, foot - 3 - (s < 0 ? 3 : 0)], 0.8, 0.6) }
    // From the back the same four are seen the other way about, and no eyes.
    const nape = (q: Pixels, x: number, v: number) => { for (const k of [-1, 1]) for (const [u, w] of [[3, -4], [6, -1]]) q.poly([[x + k * (u - 2), v + w + 3], [x + k * (u + 3), v + w - 3], [x + k * (u + 1), v + w + 4]], wine); orb(q, x, v, 6.4, 5.6, red); for (let i = 0; i < 3; i++) q.poly([[x - 2, v + i * 3], [x, v - 5 + i * 3], [x + 2, v + i * 3]], wine) }
    const left = (q: Pixels) => { neck(q, [cx - e * 5, y - 4], [cx - e * 30, 44], [cx - e * 22, 25 + nod(0)], 6, 4, back ? -1 : 1, 0.92); jaws(q, cx - e * 25, 23 + nod(0), -e, gape(0)) }
    const right = (q: Pixels) => { neck(q, [cx + e * 6, y - 4], [cx + e * 28, 46], [cx + e * 22, 31 + nod(2)], 6, 4, back ? 1 : -1, 0.84); jaws(q, cx + e * 25, 29 + nod(2), e, gape(2), 0.9) }
    const high = (q: Pixels) => { neck(q, [cx + e * 2, y - 5], [cx + e * 16, 28], [cx + e * 9, 14 + nod(1)], 6, 4.4, back ? 1 : -1, 0.9); if (back) nape(q, cx + e * 9, 11 + nod(1)); else stare(q, cx + e * 9, 11 + nod(1), gape(1) - 1) }
    const low = (q: Pixels) => { neck(q, [cx - e * 2, y - 4], [cx - e * 14, 32], [cx - e * 7, 24 + nod(3)], 6, 4.4, back ? -1 : 1); if (back) nape(q, cx - e * 7, 22 + nod(3)); else stare(q, cx - e * 7, 22 + nod(3), gape(3) - 1) }
    if (back) { for (const f of [low, high, left, right]) before(p, f); feet(p); before(p, trunk); before(p, q => worm(q, [cx, y + 8], [cx + 6, foot + 2], [cx + 20, 52 - s * 2], 5, 1.4, red, wine, 24)) }
    else { worm(p, [cx + 6, y + 8], [cx + 22, foot + 2], [cx + 31, 48 + s * 2], 4.6, 1.4, lit(red, 0.62), lit(wine, 0.7), 24); feet(p); before(p, trunk); for (const f of [left, right, high, low]) before(p, f) }
  } },

  /** A shark who has brought along the bit of sea it needs, rides on it over dry land, and is very pleased with the arrangement. */
  hammerheadShark: { w: 72, h: 52, body: 37, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = 36, foot = 50, s = legs(step), y = 25 + [0, 1, 0, -1][step % 4]
    const teal = hex('#5fa39b'), dark = hex('#3d766f'), ripple = hex('#8fcabd'), pale = hex('#e6f2e2'), gum = hex('#8a3a5e'), sea = hex('#3f8fc4'), deep = hex('#2b6399'), foam = hex('#eefaff')
    /** The wave under it: a running swell, foam along its crest and little curls where it breaks. */
    const wave = (q: Pixels, half: number) => {
      for (let x = cx - half; x < cx + half; x++) { const u = (x - cx) / half, ends = u * u * u * u, top = foot - 11 + 9 * ends + Math.sin(x * 0.55 - step * 1.571) * 1.6 * (1 - ends); for (let v = Math.round(top); v <= foot - (Math.abs(u) > 0.95 ? 2 : Math.abs(u) > 0.88 ? 1 : 0); v++) { const k = v - Math.round(top); q.set(x, v, k < 2 ? foam : (Math.round(x * 0.8 + step * 2) + v * 3) % 11 < 2 ? lit(sea, 1.35) : v > foot - 3 ? deep : sea) } }
      for (const [u, k] of [[-0.84, 0], [0.84, 2], [-0.5, 1], [0.45, 3]]) { const x = cx + u * half, up = [0, 2, 3, 1][(step + k) % 4]; q.ellipse(x, foot - (Math.abs(u) > 0.8 ? 4 : 7) - up * 0.6, 2.2, 2, foam); q.set(x + 2, foot - 11 - up, foam) }
    }
    const bubbles = () => { for (const [x, v, k] of side ? [[cx - 6, 7, 0], [cx + 26, 9, 2], [cx - 20, 12, 1]] : [[cx - 16, 9, 0], [cx + 18, 8, 2], [cx + 13, 14, 3]]) { const up = (step + k) % 4; p.rect(x, v - up, 2, 2, hex('#bfeaf2')); p.set(x, v - up, WHITE) } }
    bubbles()
    if (side) {
      // Tail, trunk and fins; it swims from the tail forward.
      const tx = cx - 26, ty = y + 1 + s
      p.poly([[tx + 6, ty - 2], [tx - 4 - s, ty - 13], [tx - 1, ty - 13], [tx + 7, ty - 5], [tx + 9, ty], [tx + 4, ty + 3], [tx - 2 + s, ty + 9], [tx + 1, ty + 2]], (_, b) => (b < ty - 2 ? teal : dark))
      p.poly([[cx - 6, y - 7], [cx - 9, y - 20], [cx - 6, y - 21], [cx + 5, y - 8]], (a, b) => ((a + b) % 6 < 1 ? ripple : teal)); p.line(cx - 8, y - 19, cx - 5, y - 9, dark)
      p.poly([[tx + 4, ty - 2], [cx - 12, y - 7], [cx, y - 9], [cx + 13, y - 7], [cx + 22, y - 3], [cx + 24, y + 1], [cx + 18, y + 6], [cx + 6, y + 9], [cx - 8, y + 8], [tx + 4, ty + 2]], (_, b) => (b < y - 5 ? lit(teal, 1.2) : b < y + 2 ? teal : pale))
      for (let i = 0; i < 7; i++) p.line(cx - 18 + i * 4, y - 6 + (i < 2 ? 2 : 0), cx - 20 + i * 4, y - 1, i % 2 ? ripple : dark)
      for (let i = 0; i < 3; i++) p.line(cx + 4 + i * 3, y - 1, cx + 3 + i * 3, y + 4, dark)
      // The mouth, underneath, and the near end of the hammer with its eye.
      p.poly([[cx + 11, y + 3], [cx + 21, y + 2], [cx + 19, y + 7 + (step % 2)], [cx + 13, y + 8 + (step % 2)]], gum); for (let i = 0; i < 4; i++) { p.set(cx + 12 + i * 2, y + 3, WHITE); p.set(cx + 13 + i * 2, y + 7, WHITE) }
      before(p, q => { q.poly([[cx + 13, y - 8], [cx + 21, y - 9], [cx + 28, y - 4], [cx + 29, y + 1], [cx + 25, y + 4], [cx + 16, y + 3], [cx + 12, y - 2]], (_, b) => (b < y - 5 ? lit(teal, 1.25) : b < y + 1 ? teal : pale)); q.ellipse(cx + 21.5, y - 2, 3.6, 3.6, pale); q.ellipse(cx + 21.5, y - 2, 2.8, 2.9, INK); q.rect(cx + 20, y - 4, 2, 2, WHITE); q.set(cx + 27, y - 1, INK) })
      before(p, q => q.poly([[cx - 2, y + 4], [cx + 7, y + 5], [cx + 1 - s, y + 15 - Math.abs(s) * 2], [cx - 6 - s * 2, y + 17 - Math.abs(s) * 3]], (_, b) => (b < y + 7 ? teal : dark)))
      before(p, q => wave(q, 27)); return
    }
    const fin = (q: Pixels) => { q.poly([[cx - 4, y - 6], [cx - 2.6, y - 14], [cx - 0.8 + s, y - 22], [cx + 0.8 + s, y - 22], [cx + 2.6, y - 14], [cx + 4, y - 6]], slab(teal, cx - 4, 8)); if (back) q.line(cx - 1, y - 18, cx - 1, y - 8, ripple) }
    const tail = (q: Pixels) => { const x = cx + s * (back ? 5 : 13), top = y - (back ? 15 : 14); q.poly([[x - 2.6, y + 3], [x - 2.2, y - 6], [x - 0.6 + s * 2, top], [x + 0.8 + s * 2, top], [x + 2.2, y - 6], [x + 2.8, y + 3], [x + 2, y + 7], [x + 0.8 + s, y + 11], [x - 0.6 + s, y + 11], [x - 2, y + 7]], back ? slab(lit(teal, 1.12), x - 3, 6) : dark) }
    const fins = () => { for (const e of [-1, 1]) p.poly([[cx + e * 6, y + 3], [cx + e * 11, y + 4], [cx + e * (22 + s * e), y + 14 - s * e], [cx + e * 12, y + 11], [cx + e * 7, y + 10]], e < 0 ? teal : dark) }
    /** The hammer, right across: it dips a little to one end and the other as it goes. */
    const hammer = (q: Pixels) => {
      const h = (u: number) => y - 3 + u * u * 5 - s * u * 1.6
      for (let x = -28; x <= 28; x++) { const u = x / 28, thick = 5.2 - Math.abs(u) * 1.2 - (Math.abs(x) > 26 ? 1.6 : 0), m = h(u); for (let v = Math.round(m - thick); v <= m + thick; v++) q.set(cx + x, v, v < m - thick * 0.45 ? lit(teal, 1.22) : back || v < m + thick * 0.1 ? teal : pale) }
      if (back) return
      for (const e of [-1, 1]) { const m = h(e * 0.8); q.ellipse(cx + e * 22.5, m, 4.2, 4, pale); q.ellipse(cx + e * 22.5, m, 3.4, 3.4, INK); q.rect(cx + e * 22.5 - 2, m - 2.4, 2, 2, WHITE); q.set(cx + e * 22.5 + 1, m + 1, ripple) }
      q.set(cx - 9, y - 1, INK); q.set(cx + 8, y - 1, INK)
    }
    if (!back) {
      tail(p); fin(p); fins(); before(p, q => { orb(q, cx, y + 3, 11, 9.5, teal); q.ellipse(cx, y + 7, 9.4, 6.4, pale) }); before(p, hammer)
      const k = step % 2 ? 6 : 5; p.poly([[cx - 8, y + 4], [cx + 8, y + 4], [cx + 6, y + 5 + k], [cx + 3, y + 7 + k], [cx - 3, y + 7 + k], [cx - 6, y + 5 + k]], gum); p.ellipse(cx, y + 5 + k, 3, 1.5, hex('#d9789a')); for (let i = 0; i < 6; i++) { const x = cx - 7 + i * 2.6; p.rect(x, y + 4, 1, 2, WHITE); if (i > 0 && i < 5) p.set(x, y + 5 + k, WHITE) }
    } else { hammer(p); fins(); before(p, q => { orb(q, cx, y + 3, 11, 9.5, teal); for (const e of [-1, 1]) for (let i = 0; i < 3; i++) q.line(cx + e * (4 + i * 2), y - 3 + i, cx + e * (3 + i * 2), y + 3 + i, ripple) }); before(p, fin); before(p, tail) }
    before(p, q => wave(q, 26))
  } },

  /** A nobleman in the moment of his curse: fangs, yellow eyes, a gold collar with a red stone, hands turned to claws, and an angel's feathers coming down about him. */
  crovaxTheCursed: { w: 50, h: 46, body: 32, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = 25, foot = 44, s = legs(step), d = sink(step), hip = foot - 12, top = hip - 10 + d, hx = cx + (side ? 3 : 0), hy = top - 6
    const skin = hex('#8a5a40'), coat = hex('#3f56b4'), quilt = hex('#93a6d2'), trim = hex('#d23b34'), dark = hex('#2c2a44'), claw = hex('#e9e2cf'), hand = hex('#7d6f78'), hairs = hex('#2a1c1e'), gold = hex('#eaa73a')
    const plume = (x: number, y: number, dir: number) => { p.line(x - dir * 3, y - 1, x + dir * 2, y + 1, hex('#aab6d6'), 1); p.line(x - dir * 2, y, x + dir * 1, y + 1, hex('#5f6a92'), 1); p.set(x + dir * 3, y + 2, WHITE) }
    // Down they come, each a little lower from step to step.
    for (const [x, y, i] of [[7, 9, 0], [42, 6, 1], [43, 27, 2], [6, 28, 3], [15, 4, 2]]) { const k = (step + i) % 4; plume(x + [0, 1, 0, -1][k] * 1.5, y + k * 1.5, k < 2 ? 1 : -1) }
    const claws = (q: Pixels, [x, y]: Pt, dx: number, dy: number, f = hand) => {
      q.ellipse(x, y, 2.6, 2.6, f)
      for (const k of [-3, -1, 1, 3]) { const u = x + dx * 3 - dy * k, v = y + dy * 3 + dx * k; q.line(x - dy * k * 0.6, y + dx * k * 0.6, u, v, f); q.line(u, v, u + dx * 2 - dy * k * -0.3, v + dy * 2 + dx * k * -0.3, claw) }
    }
    const arm = (q: Pixels, a: Pt, b: Pt, c: Pt, dx: number, dy: number, tone = 1) => { limb(q, [a, b, c], 4, lit(dark, tone * 1.25)); bar(q, [b[0] + (c[0] - b[0]) * 0.3, b[1] + (c[1] - b[1]) * 0.3], c, 4.6, lit(quilt, tone * 0.7)); claws(q, c, dx, dy, lit(hand, tone * 1.1)) }
    const pad = (q: Pixels, x: number, y: number, dir: number, tone = 1) => { for (const [u, v, r] of [[dir * 1.6, 5, 2.8], [dir * 1, 2.6, 3.2], [0, 0, 3.4]]) { q.ellipse(x + u, y + v + 1, r + 0.4, 2.4, lit(quilt, tone * 0.5)); q.ellipse(x + u, y + v, r + 0.4, 2.3, lit(quilt, tone * (v ? 1 : 1.15))) } }
    const leg = (x: number, lift: number, tone: number) => { p.rect(x, hip, 4, 12 - lift, lit(dark, tone * 1.2)); p.rect(x, foot - 6 - lift, 4, 5, lit(hex('#6b4a34'), tone)); p.rect(x, foot - 6 - lift, 4, 1, lit(gold, tone)); p.rect(x, foot - 1 - lift, side ? 6 : 4, 2, INK) }
    const face = (q: Pixels) => {
      orb(q, hx, hy, 5.4, 6.4, skin)
      if (back) { q.ellipse(hx, hy - 1, 5.4, 5.6, hairs); for (const u of [-3, 0, 3]) q.line(hx + u, hy - 5, hx + u, hy + 2, hex('#5a4448')); q.line(hx, hy + 3, hx + s, hy + 10, hairs, 2); q.rect(hx + s, hy + 10, 2, 1, gold); return }
      q.poly([[hx - 5, hy], [hx - 5, hy - 5], [hx - 1, hy - 7], [hx + 3, hy - 7], [hx + 5, hy - 4], [hx + (side ? 4 : 5), hy - 3], [hx - 3, hy - 4], [hx - 4, hy]], hairs)
      if (side) {
        q.line(hx - 5, hy + 1, hx - 6 - d, hy + 8, hairs, 2); q.set(hx - 6 - d, hy + 9, gold); q.rect(hx - 2, hy, 2, 2, lit(skin, 0.75)); q.set(hx - 2, hy + 2, gold)
        q.rect(hx + 2, hy - 2, 3, 1, hairs); q.rect(hx + 3, hy - 1, 2, 2, hex('#f6ee6a')); q.set(hx + 4, hy, INK); q.rect(hx + 5, hy, 1, 2, lit(skin, 1.15)); const k = d ? 5 : 4
        q.rect(hx + 1, hy + 2, 5, k, hex('#701a26')); q.rect(hx + 4, hy + 2, 1, 2, WHITE); q.rect(hx + 5, hy + 2, 1, 1, WHITE); q.rect(hx + 4, hy + 1 + k, 1, 1, WHITE); q.rect(hx, hy + 2 + k, 5, 1, skin); return
      }
      q.rect(hx - 6, hy - 1, 1, 3, skin); q.rect(hx + 5, hy - 1, 1, 3, lit(skin, 0.75)); q.set(hx - 6, hy + 2, gold); q.line(hx + 6, hy + 2, hx + 7 + (s > 0 ? 1 : 0), hy + 8, hairs, 1)
      q.line(hx - 4, hy - 3, hx - 2, hy - 2, hairs); q.line(hx + 1, hy - 2, hx + 3, hy - 3, hairs); q.rect(hx - 4, hy - 1, 2, 2, hex('#f6ee6a')); q.rect(hx + 2, hy - 1, 2, 2, hex('#f6ee6a')); q.set(hx - 3, hy, INK); q.set(hx + 2, hy, INK); q.rect(hx - 1, hy, 2, 2, lit(skin, 1.15))
      const k = d ? 5 : 4; q.rect(hx - 3, hy + 2, 6, k, hex('#701a26')); q.rect(hx - 1, hy + 4, 2, k - 3, hex('#c8505c')); q.rect(hx - 3, hy + 2, 1, 2, WHITE); q.rect(hx + 2, hy + 2, 1, 2, WHITE); q.set(hx - 2, hy + 1 + k, WHITE); q.set(hx + 1, hy + 1 + k, WHITE); q.rect(hx - 3, hy + 2 + k, 6, 1, skin)
    }
    const skirt = (l: number, r: number, blow: number) => { p.poly([[l, hip - 1], [r, hip - 1], [r + 1 + blow, foot - 4], [l - 1 + blow, foot - 4]], slab(coat, l, r - l)); p.rect(l - 1 + blow, foot - 5, r - l + 2, 1, trim) }
    if (side) {
      arm(p, [cx + 2, top + 3], [cx + 8, top + 5], [cx + 12, top - s], 0.5, -0.86, 0.75)
      leg(cx - 2 - s * 3, s < 0 ? 1 : 0, 0.75); skirt(cx - 7, cx + 1, -2 - d); leg(cx - 1 + s * 3, s > 0 ? 1 : 0, 1)
      p.poly([[cx - 6, top], [cx + 4, top], [cx + 6, top + 4], [cx + 4, hip], [cx - 5, hip]], ball(coat, cx, top + 5, 7, 7)); p.poly([[cx + 3, top], [cx + 6, top + 4], [cx + 5, top + 7], [cx + 3, top + 6]], WHITE); p.line(cx + 2, top + 1, cx + 2, hip - 2, trim); p.rect(cx - 5, hip - 2, 10, 2, gold)
      face(p); p.poly([[cx - 4, top - 1], [cx + 6, top - 1], [cx + 7, top + 2], [cx - 5, top + 2]], gold); p.rect(cx + 5, top, 2, 2, trim)
      before(p, q => { arm(q, [cx - 2, top + 4], [cx - 1 + s, top + 10], [cx + 7 + s, top + 10], 0.9, -0.4); pad(q, cx - 2, top + 2, 0) })
      return
    }
    const e = back ? 1 : -1
    leg(cx - 5, s > 0 ? 2 : 0, 1); leg(cx + 1, s < 0 ? 2 : 0, 0.76)
    if (back) skirt(cx - 7, cx + 7, s * 0.6); else { p.poly([[cx - 7, hip - 1], [cx - 3, hip - 1], [cx - 5 - d, foot - 4], [cx - 9 - d, foot - 4]], coat); p.poly([[cx + 3, hip - 1], [cx + 7, hip - 1], [cx + 9 + d, foot - 4], [cx + 5 + d, foot - 4]], lit(coat, 0.76)); p.line(cx - 4, hip, cx - 6 - d, foot - 5, trim); p.line(cx + 3, hip, cx + 5 + d, foot - 5, trim) }
    p.poly([[cx - 8, top], [cx + 8, top], [cx + 6, hip], [cx - 6, hip]], slab(coat, cx - 8, 16))
    if (!back) { p.poly([[cx - 4, top], [cx + 4, top], [cx + 3, hip], [cx - 3, hip]], dark); p.poly([[cx - 3, top], [cx + 3, top], [cx, top + 7]], WHITE); p.rect(cx - 3, top + 7, 6, 1, quilt); p.line(cx - 5, top + 1, cx - 4, hip - 2, trim); p.line(cx + 4, top + 1, cx + 3, hip - 2, trim) } else { p.rect(cx - 0.5, top, 1, 10, trim); p.rect(cx - 6, top + 5, 12, 1, lit(coat, 0.7)) }
    p.rect(cx - 6, hip - 2, 12, 2, gold); p.rect(cx - 6, hip - 1, 12, 1, lit(gold, 0.72))
    before(p, q => arm(q, [cx - e * 8, top + 3], [cx - e * 14, top + 8], [cx - e * 13, top + 1 - s], e * 0.3, -0.95, e < 0 ? 0.85 : 1))
    if (back) arm(p, [cx + e * 8, top + 3], [cx + e * 13, top + 8], [cx + e * 12, top + 12 + s], e * 0.5, 0.86, 0.85); else before(p, q => arm(q, [cx + e * 8, top + 3], [cx + e * 13, top + 8], [cx + e * 8, top + 11 + s], -e * 0.95, -0.3))
    before(p, q => { pad(q, cx - 9, top + 2, -1); pad(q, cx + 9, top + 2, 1, 0.8) })
    if (!back) { p.poly([[cx - 6, top - 1], [cx + 6, top - 1], [cx + 5, top + 2], [cx + 2, top + 4], [cx - 2, top + 4], [cx - 5, top + 2]], (x, y) => ((x - cx + 40) % 4 < 1 && y < top + 3 ? lit(gold, 0.66) : gold)); p.rect(cx - 1, top + 1, 2, 3, trim); p.set(cx - 1, top + 1, WHITE) } else p.rect(cx - 6, top - 1, 12, 2, gold)
    face(p)
  } },

  /** A hedge in full flower that gets about on its roots. Someone looks out from the leaves and offers you a bud. */
  wallOfBlossoms: { w: 64, h: 50, body: 35, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = 32, foot = 48, s = legs(step), d = sink(step)
    const leaf = hex('#4a7a45'), deep = hex('#274a34'), light = hex('#83ad62'), petal = hex('#fbf7ee'), fold = hex('#c9cfe0'), pollen = hex('#f3c13c'), stamen = hex('#e0552c'), flesh = hex('#b9795a'), root = hex('#7a5638')
    const half = side ? 11 : 21, body = (u: number) => (side ? 12 : 11) + [0, 2, -1, 1, 3, 0, 2][Math.abs(Math.round(u * 5)) % 7] * 0.8 + d
    /** A leaf with its rib, from its stem on. */
    const blade = (q: Pixels, x: number, y: number, a: number, k: number, f: RGB) => { const u = Math.cos(a), v = Math.sin(a); q.poly([[x, y], [x + u * k * 0.45 - v * k * 0.32, y + v * k * 0.45 + u * k * 0.32], [x + u * k, y + v * k], [x + u * k * 0.45 + v * k * 0.32, y + v * k * 0.45 - u * k * 0.32]], f); q.line(x, y, x + u * k * 0.75, y + v * k * 0.75, lit(f, 0.7)) }
    const flower = (q: Pixels, x: number, y: number, r: number, turn: number) => {
      for (let i = 0; i < 5; i++) { const a = turn + i * 1.257, u = Math.cos(a), v = Math.sin(a); q.ellipse(x + u * r * 0.6, y + v * r * 0.56, r * 0.52, r * 0.5, v > 0.3 ? lit(petal, 0.93) : petal) }
      for (let i = 0; i < 5; i++) { const a = turn + 0.63 + i * 1.257; q.line(x + Math.cos(a) * r * 0.45, y + Math.sin(a) * r * 0.42, x + Math.cos(a) * r * 0.85, y + Math.sin(a) * r * 0.8, fold) }
      q.rect(x - 1, y - 1, 2, 2, pollen); q.line(x + 1, y, x + r * 0.55, y + r * 0.35, stamen, 1); q.rect(x + r * 0.55, y + r * 0.35, 2, 2, stamen); q.set(x + r * 0.55, y + r * 0.35 + 2, pollen)
    }
    const hand = (q: Pixels, x: number, y: number, dir: number, tone = 1) => { const f = lit(flesh, tone); q.ellipse(x, y, 3.4, 3, f); for (const [i, l] of [[0, 5], [1, 6], [2, 5]]) limb(q, [[x - dir * 1.5 + dir * i * 2, y - 1], [x - dir * 1.5 + dir * i * 2.2, y - l]], 1.9, lit(f, 1 - i * 0.07)); limb(q, [[x - dir * 2, y], [x - dir * 4.6, y - 2.4]], 1.9, lit(f, 1.1)) }
    // Roots for feet, half of them down at a time.
    const n = side ? 4 : 7; for (let i = 0; i < n; i++) { const x = cx - half + 3 + (i * (half * 2 - 6)) / (n - 1), up = (i % 2 ? s : -s) > 0 ? 2 : 0, out = (side ? s * (i % 2 ? 2 : -2) : (x - cx) * 0.1); limb(p, [[x, foot - 7], [x + out, foot - 2 - up], [x + out + (x < cx && !side ? -3 : 3), foot - up - 0.5]], 2.8, i % 2 ? root : lit(root, 0.76)) }
    // The hedge: a dark heart with leaves all over it.
    const edge: Pt[] = []; for (let i = 0; i <= 12; i++) { const u = -1 + i / 6; edge.push([cx + u * half, body(u) + (Math.abs(u) > 0.9 ? 5 : 0)]) } p.poly([...edge, [cx + half + 1, foot - 8], [cx + half - 2, foot - 4], [cx - half + 2, foot - 4], [cx - half - 1, foot - 8]], deep)
    for (let r = 0; r < 6; r++) for (let i = 0; i <= (side ? 4 : 8); i++) { const m = side ? 4 : 8, u = -1 + ((i + (r % 2) * 0.5) * 2) / m; if (u > 1.02) continue; const x = cx + u * half * 0.94, y = body(0) + 1 + r * 5.4 + (Math.abs(u) > 0.9 && !r ? 4 : 0), a = -1.57 + u * 1.1 + (((i * 5 + r * 3) % 7) - 3) * 0.3 + (d && (i + r) % 3 === 0 ? s * 0.25 : 0); blade(p, x, y + 3, a, 7, (i * 3 + r * 2) % 5 === 0 ? light : (i + r * 2) % 3 ? leaf : lit(leaf, 0.78)) }
    const reach = step === 1 ? 2 : step === 3 ? -1 : 0
    const bud = (q: Pixels, x: number, y: number) => { q.line(x, y + 5, x, y - 5, light); q.poly([[x + 0.5, y - 14], [x + 3, y - 8], [x + 1.5, y - 4], [x - 1, y - 4], [x - 2, y - 8]], petal); q.poly([[x + 3, y - 7], [x + 1.5, y - 3], [x - 1, y - 3], [x - 2, y - 7], [x + 0.5, y - 5]], light); q.line(x + 1, y - 12, x + 1, y - 7, fold); blade(q, x, y + 1, -0.4, 5, light) }
    if (side) {
      for (const [x, y, r, t] of [[-6, 18, 6, 0.2], [-5, 33, 6, 0.9], [4, 41, 5, 0.4], [3, 14, 5, 1.2]]) before(p, q => flower(q, cx + x, y + d, r, t + s * 0.12))
      p.ellipse(cx + 6.5, 25 + d, 4.6, 4.6, hex('#14221c')); if (step !== 2) { p.rect(cx + 6, 23 + d, 4, 5, hex('#fff3b0')); p.rect(cx + 8, 25 + d, 2, 2, INK) } else p.rect(cx + 6, 26 + d, 4, 1, hex('#fff3b0'))
      before(p, q => { const h: Pt = [cx + 19, 31 + d - reach]; limb(q, [[cx + 7, 35 + d], [cx + 13, 36 + d], h], 3.4, flesh); bud(q, h[0], h[1] - 1); hand(q, h[0], h[1], -1) })
      return
    }
    const spots: [number, number, number, number][] = back ? [[-14, 17, 7, 0.2], [0, 14, 6, 0.8], [13, 19, 7, 0.4], [-6, 29, 7, 1], [9, 33, 6.6, 0], [-15, 37, 6, 0.6], [17, 40, 5, 0.3]] : [[-14, 17, 7.4, 0.2], [13, 16, 7, 0.7], [-16, 34, 6.6, 1], [-3, 39, 6.6, 0.4], [13, 38, 6.6, 0.1], [0, 11, 4.6, 0.9]]
    if (!back) {
      // Whoever it is, between the leaves; it blinks.
      p.ellipse(cx - 1, 25 + d, 8.4, 5.4, hex('#14221c')); for (const x of [-7, 1]) if (step !== 2) { p.ellipse(cx + x + 2.5, 25 + d, 2.6, 3, hex('#fff3b0')); p.rect(cx + x + (x < 0 ? 3 : 1), 25 + d, 2, 2, INK) } else p.rect(cx + x, 26 + d, 5, 1, hex('#fff3b0'))
      for (const [x, y, a] of [[-12, 21, 0.4], [10, 21, 2.7], [-9, 32, -0.4], [7, 32, 3.5]]) blade(p, cx + x, y + d, a, 6, light)
    }
    for (const [x, y, r, t] of spots) before(p, q => flower(q, cx + x, y + d, r, t + s * 0.12))
    if (!back) { before(p, q => { const h: Pt = [cx + 23, 27 + d - reach]; limb(q, [[cx + 15, 30 + d], [cx + 20, 31 + d], h], 3.2, lit(flesh, 0.85)); bud(q, h[0], h[1] - 1); hand(q, h[0], h[1], -1, 0.9) }); before(p, q => { const h: Pt = [cx - 23, 26 + d + reach]; limb(q, [[cx - 16, 29 + d], h], 3.2, flesh); hand(q, h[0], h[1], 1) }) }
    else before(p, q => { hand(q, cx + 24, 27 + d + reach, -1, 0.9); const h: Pt = [cx - 24, 28 + d - reach]; bud(q, h[0], h[1] - 1); hand(q, h[0], h[1], 1) })
  } },
} satisfies Record<string, Beast>
