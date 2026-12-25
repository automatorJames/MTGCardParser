import { type Fill, hex, lit, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, EMBER, FLAME, GOLD, INK, legs, man, orb, sink, slab, STEEL, WHITE, WOOD } from './tools.ts'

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
/** A smooth way through all of the points. */
const through = (at: Pt[], n = 7): Pt[] => {
  const out: Pt[] = []
  for (let i = 0; i + 1 < at.length; i++) {
    const a = at[i - 1] ?? at[i], b = at[i], c = at[i + 1], d = at[i + 2] ?? c
    for (let j = 0; j < n; j++) { const t = j / n; out.push([0, 1].map(k => 0.5 * (2 * b[k] + (c[k] - a[k]) * t + (2 * a[k] - 5 * b[k] + 4 * c[k] - d[k]) * t * t + (3 * b[k] - a[k] - 3 * c[k] + d[k]) * t * t * t)) as Pt) }
  }
  return [...out, at[at.length - 1]]
}
/** A round thing along that way, from so thick to so thick. */
const along = (p: Pixels, at: Pt[], r0: number, r1: number, f: (i: number) => Fill, n = 7) => { const w = through(at, n); w.forEach(([x, y], i) => { const r = r0 + (r1 - r0) * (i / (w.length - 1)); p.ellipse(x, y, r, r, f(i)) }) }

const TAN = hex('#e0a878'), SCARF = hex('#b0432f'), PLATE = hex('#e6e2d2'), NAVY = hex('#34406e'), BEAM = hex('#80573a'), STONE = hex('#9a9aa0')
const COAT = hex('#3a3950'), LINING = hex('#232231'), SPIKE = hex('#1d1b2b'), BRASS = hex('#d8a63c'), CLAY = hex('#b9bb58'), GLINT = hex('#5dff8c')
const PALLOR = hex('#bcd8a2'), HORN = hex('#2b293b'), RING = hex('#77749a'), GOWN = hex('#26222f'), MAUVE = hex('#96638a'), RIBBON = hex('#b3a57a'), PINION = hex('#b0adc8')
const SMOKE = hex('#6d4d44'), SOOT = hex('#4a3532'), LAVA = hex('#f0701c'), HOT = hex('#fff0b4')
const SHAG = hex('#34372b'), MOSS = hex('#808a4c'), TUSK = hex('#dbe6c4'), HOOF = hex('#4c4a34')

/** A wooden wheel seen from its side, turned so far. */
const wheel = (p: Pixels, [x, y]: Pt, r: number, turn: number) => {
  p.ellipse(x, y, r, r, lit(BEAM, 0.55)); p.ellipse(x, y, r - 1.6, r - 1.6, lit(BEAM, 0.95))
  for (let i = 0; i < 4; i++) { const a = away([x, y], turn + i / 4, r - 1.8); p.line(x - 0.5, y - 0.5, a[0] - 0.5, a[1] - 0.5, lit(BEAM, 0.55)) }
  p.rect(x - 1, y - 1, 2, 2, STONE)
}
/** A clay fellow not finished yet, so tall just now. */
const lump = (p: Pixels, x: number, foot: number, tall: number, face: number) => {
  orb(p, x, foot - 3, 6, 4, CLAY); p.poly([[x - 5, foot - 3], [x - 2.5, foot - tall], [x + 2.5, foot - tall], [x + 5, foot - 3]], slab(CLAY, x - 5, 10)); orb(p, x, foot - tall, 3.6, 3.4, CLAY)
  p.rect(x - 6, foot - tall * 0.55, 2, 3, CLAY); p.rect(x + 5, foot - tall * 0.55 - 1, 2, 3, lit(CLAY, 0.75)); p.rect(x - 2, foot - 4, 3, 2, lit(CLAY, 0.72)); p.set(x + 2, foot - tall * 0.5, lit(CLAY, 0.7))
  if (face) for (const u of face === 2 ? [2] : [-2, 1]) p.rect(x + u, foot - tall - 1, 1, 2, INK)
}
/** One roll of smoke, with a dark edge below. */
const puff = (p: Pixels, x: number, y: number, r: number, f: RGB) => { p.ellipse(x, y, r, r, lit(f, 0.76)); p.ellipse(x - 0.7, y - 0.9, r - 0.8, r - 0.8, f); p.ellipse(x - r * 0.28, y - r * 0.36, r * 0.52, r * 0.46, lit(f, 1.16)) }

/** Onslaught. */
export const ONSLAUGHT = {
  // A bald man in white plates and a red scarf, sword over his head and shouting at the top of his voice; his catapult rolls along behind him like a dog.
  catapultMaster: {
    w: 72, h: 62, body: 31,
    paint(p, view, step) {
      const s = legs(step), side = view === 'side', back = view === 'back', foot = 58, cx = side ? 52 : 36, dark = lit(BEAM, 0.72), rock = [0, 2, 0, -2][step]
      const engine = (q: Pixels) => {
        if (side) {
          bar(q, [14, 46], [23, 16], 4, dark)
          bar(q, [33, 35 - rock], [8, 13 + rock], 4, lit(BEAM, 1.15), 3); q.rect(29, 31 - rock, 8, 8, STONE); q.rect(29, 31 - rock, 8, 2, lit(STONE, 1.25)); q.rect(35, 33 - rock, 2, 6, lit(STONE, 0.7))
          orb(q, 8, 8 + rock, 4, 3.6, STONE); q.poly([[2, 9 + rock], [13, 9 + rock], [10, 14 + rock], [5, 14 + rock]], dark)
          bar(q, [32, 46], [23, 16], 4, BEAM); q.rect(21, 14, 5, 4, STONE); q.set(23, 15, lit(STONE, 0.5))
          q.rect(4, 45, 37, 4, slab(BEAM, 4, 37)); q.rect(4, 48, 37, 1, dark); wheel(q, [11, 52], 6.4, step / 16); wheel(q, [33, 52], 6.4, step / 16 + 0.06)
          return
        }
        for (const d of [-1, 1]) { q.ellipse(cx + d * 25, 51, 3, 7.4, lit(BEAM, 0.55)); q.ellipse(cx + d * 25 - 0.5, 51, 1.6, 5.6, BEAM) }
        q.rect(cx - 24, 48, 48, 4, slab(BEAM, cx - 24, 48))
        const y = 11 + rock; bar(q, [cx, back ? 20 : 48], [cx, y + 4], 4, dark); orb(q, cx, y - 3, 5, 4.6, STONE); q.poly([[cx - 7, y - 2], [cx + 7, y - 2], [cx + 4, y + 4], [cx - 4, y + 4]], slab(BEAM, cx - 7, 14))
        bar(q, [cx - 21, 49], [cx - 10, 17], 4, BEAM); bar(q, [cx + 21, 49], [cx + 10, 17], 4, dark); q.rect(cx - 13, 16, 26, 4, slab(BEAM, cx - 13, 26)); q.rect(cx - 11, 17, 2, 2, STONE); q.rect(cx + 9, 17, 2, 2, STONE)
      }
      const him = (q: Pixels) => {
        const up = side ? [cx + 9, 26 - s] as Pt : [cx + (back ? -13 : 13), 28 - s * 2] as Pt, d = back ? -1 : 1
        const arm = () => { const sh: Pt = [side ? cx + 1 : cx + d * 5, 42]; limb(q, [sh, side ? [cx + 9, 38] : [cx + d * 13, 38], up], 4, lit(TAN, side ? 0.8 : 0.92)); bar(q, side ? [cx + 9, 36] : [cx + d * 13, 36], [up[0], up[1] + 4], 4.6, WOOD) }
        const sword = () => { const tip: Pt = side ? [up[0] + 7, up[1] - 15] : [up[0] - d * 23, up[1] - 4]; bar(q, up, tip, 3.4, STEEL, 1.4); q.line(up[0], up[1] + (side ? 1 : 1), (up[0] + tip[0] * 3) / 4, (up[1] + tip[1] * 3) / 4 + 1, lit(STEEL, 0.76)); if (side) bar(q, [up[0] - 2, up[1] - 3], [up[0] + 3, up[1]], 1.6, GOLD); else q.rect(up[0] - d * 3 - 1, up[1] - 3, 2, 6, GOLD); q.rect(up[0] - 1, up[1] - 1, 4, 4, TAN) }
        if (side) { arm(); sword() }
        const m = man(q, { cx, foot, view, step, skin: TAN, body: PLATE, legs: hex('#5d4638'), trim: hex('#7a4a2e'), bw: 12, torso: 10, leg: 9, bare: 'both' }), { hx, hy } = m
        q.rect(m.l, m.top + 6, m.r - m.l, 4, slab(hex('#6b5548'), m.l, m.r - m.l)); q.rect(m.l + 1, m.top + 9, m.r - m.l - 2, 1, GOLD); if (!side) q.rect(cx - 1, m.top + 3, 1, 3, lit(PLATE, 0.65)); q.set(m.l + 2, m.top + 4, lit(PLATE, 0.6)); q.set(m.r - 3, m.top + 4, lit(PLATE, 0.55))
        for (const [x, dy] of side ? [[cx - 1 + s * 2, 0]] : [[cx - 4, s > 0 ? -2 : 0], [cx + 1, s < 0 ? -2 : 0]]) q.rect(x, foot - 5 + dy, 3, 2, PLATE)
        q.rect(m.l - 1, m.top - 1, m.r - m.l + 2, 3, slab(SCARF, m.l, m.r - m.l)); q.poly(side ? [[cx - 5, m.top], [cx - 10 - (step % 2), m.top + 5], [cx - 5, m.top + 4]] : [[cx - 1, m.top + 1], [cx + 3, m.top + 1], [cx + 2 - s, m.top + 7]], SCARF)
        q.rect(hx + 1, hy, 4, 1, lit(TAN, 1.5)); q.rect(hx + 1, hy + 1, 2, 1, lit(TAN, 1.5))
        const wide = step % 2 ? 3 : 2
        if (side) { q.rect(hx + 5, hy + 5, 3, wide, hex('#5a1c1c')); q.rect(hx + 5, hy + 5, 3, 1, WHITE); q.rect(hx + 5, hy + 2, 3, 1, hex('#7a4a2e')); q.rect(hx + 2, hy + 4, 1, 2, lit(TAN, 0.72)) }
        else if (!back) { q.rect(hx + 1, hy + 3, 2, 1, hex('#7a4a2e')); q.rect(hx + 5, hy + 3, 2, 1, hex('#7a4a2e')); q.rect(hx + 2, hy + 6, 4, wide, hex('#5a1c1c')); q.rect(hx + 2, hy + 6, 4, 1, WHITE) }
        else { q.rect(hx + 2, hy + 6, 4, 1, lit(TAN, 0.8)); q.rect(hx - 1, hy + 4, 1, 2, TAN); q.rect(hx + 8, hy + 4, 1, 2, lit(TAN, 0.8)) }
        if (!side) { arm(); before(q, q2 => { const t = q; q = q2; sword(); q = t }) }
        const [sx, sw] = side ? [cx - 9 - s, 8] : back ? [cx + 5, 8] : [cx - 14, 9], sy = m.top + 5 + (side ? 0 : s)
        before(q, k => { k.poly([[sx, sy], [sx + sw / 2, sy - 2], [sx + sw, sy], [sx + sw, sy + 8], [sx + sw / 2, sy + 13], [sx, sy + 8]], slab(NAVY, sx, sw)); if (!back) { k.rect(sx + sw / 2 - 1, sy, 2, 10, STEEL); k.rect(sx + 1, sy + 3, sw - 2, 2, STEEL) } else k.rect(sx + 2, sy + 4, 4, 1, WOOD) })
      }
      if (back) { him(p); before(p, engine); return }
      engine(p)
      if (side) p.line(41, 46, 49, 42, hex('#d8c08c'))
      before(p, him)
    },
  },
  // Hair like a burst inkpot over a long black coat, a brass gadget with green lights in the one hand, and the other drawing a lump of clay up into somebody.
  ixidor: {
    w: 58, h: 50, body: 30,
    paint(p, view, step) {
      const s = legs(step), side = view === 'side', back = view === 'back', cx = side ? 20 : 29, foot = 46, d = back ? 1 : -1, tall = [11, 15, 12, 9][step]
      const far: Pt = side ? [cx + 11, 18] : [cx - d * 13, 24 + s], near: Pt = side ? [cx + 15, 29 - (tall - 11) * 0.5] : [cx + d * 14, 25 - (tall - 11) * 0.5]
      const gadget = (q: Pixels) => {
        const [x, y] = far, o = side || !back ? 1 : -1
        bar(q, [x, y - 10], [x, y + 9], 2.6, BRASS, 1.6); q.rect(x - 2, y - 12, 4, 3, lit(BRASS, 1.2)); q.rect(x - 1, y + 6, 3, 1, lit(BRASS, 0.7))
        for (let i = 0; i <= 10; i++) { const a = away([x, y - 1], (i / 10 - 0.5) * 0.42, 7); q.rect(x + (a[0] - x) * o, a[1], 1, 2, lit(BRASS, 0.85)) }
        for (let i = 0; i < 5; i++) { const a = away([x, y - 1], (i / 4 - 0.5) * 0.4, 7), b = away([x, y - 1], (i / 4 - 0.5) * 0.4, 9.5); q.line(x + (a[0] - x) * o, a[1], x + (b[0] - x) * o, b[1], BRASS) }
      }
      const reach = (q: Pixels, sh: Pt, h: Pt, f: RGB) => { const e: Pt = [(sh[0] + h[0]) / 2, (sh[1] + h[1]) / 2 + 2]; limb(q, [sh, e, h], 4, f); bar(q, e, h, 5, lit(COAT, 1.15)); q.rect(e[0], e[1] - 2, 1, 4, BRASS) }
      if (side) { reach(p, [cx + 1, 28], far, lit(COAT, 0.8)); gadget(p); p.rect(far[0] - 1, far[1] - 1, 4, 3, lit(TAN, 0.85)) }
      const m = man(p, { cx, foot, view, step, skin: TAN, body: COAT, legs: LINING, robe: COAT, trim: COAT, bw: 10, torso: 8, leg: 10, bare: 'both' }), { hx, hy } = m
      // The coat's tails, which come open as he goes.
      if (side) p.poly([[cx - 4, 34], [cx + 1, 34], [cx - 4 - s, foot + 1], [cx - 11 - s, foot]], lit(COAT, 0.85))
      else { p.poly([[cx - 5, 34], [cx - 1, 34], [cx - 4 - s, foot + 1], [cx - 9, foot]], back ? COAT : lit(COAT, 1.12)); p.poly([[cx + 1, 34], [cx + 5, 34], [cx + 9, foot], [cx + 4 - s, foot + 1]], lit(COAT, 0.85)) }
      if (!back) {
        const x = side ? cx + 2 : cx - 2; p.rect(x, m.top + 1, side ? 3 : 4, 6, TAN); p.rect(x + (side ? 2 : 3), m.top + 1, 1, 6, lit(TAN, 0.8)); p.rect(x, m.top + 3, 1, 1, lit(TAN, 0.8))
        p.rect(x - 1, m.top + 7, side ? 4 : 6, 2, BRASS); p.rect(x + 1, m.top + 7, 2, 2, lit(BRASS, 0.6)); p.rect(x - 1, m.top + 9, side ? 4 : 6, foot - m.top - 8, LINING)
        for (const y of [12, 16]) p.rect(side ? cx - 3 : cx - 6, m.top + y, 2, 1, BRASS)
      } else { p.rect(cx - 1, m.top + 2, 1, foot - m.top - 2, lit(COAT, 0.62)); p.rect(cx - 4, m.top + 6, 8, 1, BRASS) }
      p.poly([[hx - 1, m.top + 2], [hx + 1, hy + 5], [hx + 7, hy + 5], [hx + 9, m.top + 2]], (x, y) => (!back && y < hy + 9 && x > hx + (side ? 2 : 0) && x < hx + 8 ? null : COAT))
      // His hair, every which way but down.
      const c: Pt = [hx + (side ? 3 : 4), hy + 3], a0 = side ? 0.42 : 0.48, a1 = side ? 0.86 : 1.02
      for (let i = 0; i < 9; i++) bar(p, c, away(c, a0 + (a1 - a0) * i / 8, 9.5 + (i % 2) * 2.5 + ((i + step) % 3 === 0 ? 1 : 0)), 4.6, i % 2 ? SPIKE : hex('#33304a'), 0.8)
      if (back) p.ellipse(hx + 4, hy + 4, 5, 4.6, ball(hex('#28253a'), hx + 4, hy + 4, 5, 4.6))
      else if (side) { p.rect(hx + 2, hy + 2, 6, 6, TAN); p.rect(hx + 5, hy + 3, 3, 1, SPIKE); p.rect(hx + 6, hy + 4, 1, 1, INK); p.set(hx + 8, hy + 5, TAN); p.rect(hx + 5, hy + 6, 3, 1, SPIKE); p.rect(hx + 5, hy + 8, 2, 2, SPIKE); p.rect(hx + 2, hy + 4, 1, 2, lit(TAN, 0.7)) }
      else { p.rect(hx + 1, hy + 2, 6, 6, TAN); p.rect(hx, hy + 3, 8, 4, TAN); p.rect(hx + 6, hy + 3, 2, 4, lit(TAN, 0.8)); p.rect(hx + 1, hy + 3, 2, 1, SPIKE); p.rect(hx + 5, hy + 3, 2, 1, SPIKE); p.rect(hx + 2, hy + 4, 1, 1, INK); p.rect(hx + 4, hy + 3, 3, 3, BRASS); p.set(hx + 5, hy + 4, GLINT); p.rect(hx + 2, hy + 6, 4, 1, SPIKE); p.rect(hx + 3, hy + 8, 2, 2, SPIKE) }
      if (!side) { reach(p, [cx - d * 5, 30], far, d > 0 ? COAT : lit(COAT, 0.85)); before(p, q => { gadget(q); q.rect(far[0] - 2, far[1] - 1, 4, 3, TAN) }) }
      before(p, q => {
        reach(q, side ? [cx - 1, 32] : [cx + d * 5, 30], near, COAT); const [x, y] = near, o = side ? 1 : d
        q.rect(x - 1 + o, y - 1, 3, 3, TAN); q.rect(x + (o > 0 ? 3 : -2), y - 2, 1, 2, TAN); q.rect(x + (o > 0 ? 4 : -3), y, 1, 3, TAN); q.rect(x + (o > 0 ? 2 : -1), y + 2, 1, 3, TAN); q.rect(x + (o > 0 ? 0 : 1), y + 2, 1, 2, lit(TAN, 0.8))
      })
      before(p, q => lump(q, side ? 44 : cx + d * 19, foot, tall, back ? 0 : side ? 2 : 1))
    },
    spark(p, view, step) {
      const s = legs(step), o = view === 'back' ? -1 : 1, [x, y] = view === 'side' ? [31, 18] : [29 + 13 * o, 24 + s]
      for (let i = 0; i < 5; i++) { const a = away([x, y - 1], (i / 4 - 0.5) * 0.4, 10); p.rect(x + (a[0] - x) * o, a[1], 1, 1, (i + step) % 4 ? GLINT : WHITE); if ((i + step) % 4 === 0) { p.set(x + (a[0] - x) * o + o, a[1], GLINT); p.set(x + (a[0] - x) * o, a[1] - 1, GLINT) } }
    },
  },
  // A pale green lady in a black gown, borne up by nothing, with five great ringed horns for hair that turn their points to whatever she looks at.
  visara: {
    w: 84, h: 62, body: 33, flies: true,
    paint(p, view, step) {
      const s = legs(step), side = view === 'side', back = view === 'back', cx = side ? 46 : 42, y = 22 + sink(step), w = [0, 2, 0.5, -2][step]
      const horn = (q: Pixels, at: Pt[], r0: number, f = 1) => along(q, at, r0, 0.7, i => (i % 4 ? lit(HORN, f) : lit(RING, f)), 9)
      const pinions = (d: number, from: Pt, f: number) => { for (let i = 5; i >= 0; i--) bar(p, from, [from[0] + d * (30 - i * 3.2), from[1] - 3 + i * 3.8 - w * 1.4 * (1 - i / 6)], 5, lit(PINION, (i % 2 ? 0.92 : 0.74) * f), 1.4) }
      const claws = (q: Pixels, [x, yy]: Pt, d: number) => { q.rect(x - 2, yy - 2, 4, 4, PALLOR); for (const [u, v] of [[2, -4], [4, -2], [4, 1]]) { q.line(x + d, yy - 1, x + d * u, yy + v + 1, PALLOR); q.set(x + d * (u + 1) - (d < 0 ? 0 : 0), yy + v, INK); q.set(x + d * u, yy + v, INK) } }
      const skirt = () => {
        const hem = 57, l = side ? cx - 17 : cx - 13, r = side ? cx + 5 : cx + 13
        for (let i = 0; i < 7; i++) { const x = l + ((r - l) * i) / 6, k = Math.sin(i * 2 + step * 1.6) * 2, o = side ? -4 : (i - 3) * 1.6; along(p, [[cx + (x - cx) * 0.6, 46], [x + o * 0.5, 50 + k], [x + o, 52 - k], [x + o * 1.7 + k, 55 + (i % 3)]], 1.2, 0.6, () => (i % 2 ? RIBBON : lit(RIBBON, 0.75))) }
        const pts: Pt[] = [[cx - 4, 38], [cx + 4, 38], [r, 50]]; for (let i = 0; i <= 6; i++) pts.push([r + ((l - r) * i) / 6, (i % 2 ? hem - 4 : hem) - Math.abs(i - 3) + ((i + step) % 2)]); pts.push([l, 49])
        p.poly(pts, slab(MAUVE, l, r - l)); const a = side ? cx + 1 : cx
        p.poly([[a - 3, 38], [a + 3, 38], [a + 5, 48], [a + 3 - s, 57], [a - 1 - s, 58], [a - 5, 49]], back ? lit(MAUVE, 0.8) : (x, yy) => (Math.abs(x - a + 2 + s * (yy - 48) * 0.06) < 0.8 ? lit(GOWN, 1.14) : GOWN))
        for (const u of side ? [-9, -5] : [-9, -6, 7, 10]) p.line(cx + u * 0.5, 42, cx + u, 51, lit(MAUVE, 0.72))
      }
      if (side) {
        pinions(-1, [cx - 2, y + 13], 0.9)
        horn(p, [[cx - 1, y + 2], [cx - 12, y + 1 + w], [cx - 25, y + 6 - w], [cx - 35, y + 3 + w]], 3)
        horn(p, [[cx + 1, y], [cx + 5, y - 6], [cx + 3, y - 13], [cx + 9, y - 17 + w * 0.5], [cx + 15, y - 13 + w]], 2.7, 0.85)
        horn(p, [[cx - 1, y + 1], [cx - 8, y - 4], [cx - 9, y - 11], [cx - 16, y - 16 + w * 0.5], [cx - 22, y - 11 + w]], 3)
        skirt(); limb(p, [[cx + 1, y + 11], [cx + 8, y + 15], [cx + 15, y + 8 + s]], 2.8, lit(PALLOR, 0.75)); claws(p, [cx + 16, y + 7 + s], 1)
        p.rect(cx - 3, y + 8, 7, 10, slab(GOWN, cx - 3, 7)); p.rect(cx - 2, y + 7, 5, 3, PALLOR); p.rect(cx, y + 5, 3, 4, lit(PALLOR, 0.8))
        p.rect(cx - 2, y - 2, 7, 8, PALLOR); p.rect(cx - 1, y - 3, 5, 1, lit(PALLOR, 1.3)); p.rect(cx + 5, y + 2, 1, 2, PALLOR); p.rect(cx - 2, y - 2, 3, 6, HORN); p.rect(cx + 3, y + 1, 2, 1, HORN); p.rect(cx + 3, y + 5, 2, 1, hex('#4e3a4c')); p.rect(cx + 1, y + 6, 4, 1, PALLOR)
        before(p, q => { limb(q, [[cx - 1, y + 11], [cx + 4, y + 18], [cx + 12, y + 17 - s * 2]], 3, PALLOR); claws(q, [cx + 13, y + 16 - s * 2], 1) })
        return
      }
      for (const d of [-1, 1]) { pinions(d, [cx + d * 3, y + 13], d > 0 ? 0.85 : 1); horn(p, [[cx + d * 2, y + 3], [cx + d * 13, y - 1 - w * d], [cx + d * 26, y + 3 + w * d], [cx + d * 38, y - 1 - w * d]], 3, d > 0 ? 0.85 : 1) }
      const upper = (q: Pixels) => { for (const d of [-1, 1]) horn(q, [[cx + d * 2, y + 1], [cx + d * 9, y - 3], [cx + d * 9, y - 11], [cx + d * 15, y - 17 + w * d * 0.4], [cx + d * 22, y - 13 + w * d * 0.6], [cx + d * 23, y - 7 + w * d]], 3, d > 0 ? 0.85 : 1); horn(q, [[cx, y], [cx - 1, y - 8], [cx + 2 + w * 0.5, y - 14], [cx + 6 + w * 0.5, y - 10]], 2.8) }
      if (!back) upper(p)
      skirt()
      for (const d of [-1, 1]) { const h: Pt = [cx + d * 19, y + (d > 0 ? 9 : 17) + s * d * 2]; limb(p, [[cx + d * 5, y + 10], [cx + d * 11, y + 15], h], 3, d > 0 ? lit(PALLOR, 0.85) : PALLOR); claws(p, h, d) }
      p.rect(cx - 5, y + 8, 10, 4, slab(PALLOR, cx - 5, 10)); p.rect(cx - 4, y + 10, 8, 8, slab(GOWN, cx - 4, 8)); if (!back) { p.set(cx - 1, y + 10, PALLOR); p.set(cx, y + 10, PALLOR) } else { p.rect(cx - 2, y + 10, 4, 4, lit(PALLOR, 0.9)); p.rect(cx, y + 9, 1, 5, lit(PALLOR, 0.7)) }
      p.rect(cx - 1, y + 5, 3, 4, lit(PALLOR, 0.78))
      if (back) { p.ellipse(cx, y + 2, 5, 5, ball(HORN, cx, y + 2, 5, 5)); upper(p); return }
      p.rect(cx - 3, y - 2, 6, 9, PALLOR); p.rect(cx - 4, y - 1, 8, 6, PALLOR); p.rect(cx + 2, y - 1, 2, 6, lit(PALLOR, 0.8)); p.rect(cx - 2, y - 3, 4, 1, lit(PALLOR, 1.3)); p.rect(cx - 1, y - 2, 1, 2, lit(PALLOR, 0.8))
      p.rect(cx - 4, y + 1, 3, 3, HORN); p.rect(cx + 1, y + 1, 3, 3, HORN); p.rect(cx - 1, y + 6, 2, 1, hex('#4e3a4c'))
    },
    spark(p, view, step) {
      if (view === 'back') return
      const y = 22 + sink(step); if (view === 'side') { p.rect(49, y + 2, 2, 1, WHITE); return }
      p.rect(39, y + 2, 2, 1, WHITE); p.rect(43, y + 2, 2, 1, WHITE)
    },
  },
  // A thunderhead of brown smoke with a molten cat somewhere inside: here a paw, there a tail, and in the middle a white-hot yowl.
  blisteringFirecat: {
    w: 70, h: 54, body: 30, glow: 0.4,
    paint(p, view, step) {
      const s = legs(step), side = view === 'side', back = view === 'back', cx = side ? 30 : 35, foot = 50, y = 27 + sink(step)
      const paw = (q: Pixels, x: number, top: number, d: number, f: number) => {
        const lift = d > 0 ? 2 : 0, x1 = side ? x + d * 4 : x; limb(q, [[x, top], [x1, foot - 3 - lift]], 6, lit(LAVA, f)); q.rect(x1 - 3, foot - 4 - lift, side ? 8 : 7, 4, lit(LAVA, f * 1.05))
        q.line(x - 1, top, x1, foot - 6 - lift, f < 1 ? EMBER : FLAME); q.line(x + 1, top + 3, x1 + 1, foot - 7 - lift, lit(LAVA, f * 0.65))
        for (const u of side ? [1, 3, 5] : [-3, 0, 3]) q.rect(x1 + u - (side ? 0 : 0), foot - 2 - lift, 1, 2, HOT)
      }
      const tail = (q: Pixels, at: Pt[]) => { along(q, at, 2.6, 1.2, i => (i % 5 === 0 ? lit(LAVA, 0.7) : i % 5 < 3 ? LAVA : EMBER), 8); const e = at[at.length - 1]; q.rect(e[0] - 1, e[1] - 1, 2, 2, FLAME) }
      const cloud = (q: Pixels, list: number[][]) => list.forEach(([u, v, r, k], i) => puff(q, cx + u, y + v, r + Math.sin(i * 1.7 + step * Math.PI / 2) * 0.7, k === 2 ? hex('#c65a24') : k ? SOOT : SMOKE))
      const w = [0, 2, 0, -2][step]
      if (side) {
        tail(p, [[cx - 17, y - 2], [cx - 23, y - 9], [cx - 19 + w * 0.5, y - 16], [cx - 23 + w * 0.6, y - 21], [cx - 26 + w * 0.6, y - 17], [cx - 23 + w * 0.6, y - 15]])
        paw(p, cx - 9, y + 8, -s, 0.72); paw(p, cx + 13, y + 8, s, 0.72)
        cloud(p, [[-17, 2, 7, 1], [-10, -8, 8, 1], [2, -12, 9, 1], [13, -9, 8, 1], [-13, 8, 7, 0], [-1, 9, 8, 1], [10, 9, 7, 2], [-8, 1, 9, 0], [-15, -4, 6, 0], [3, -5, 9, 0], [-3, -13, 6, 0], [9, -14, 6, 0], [5, 5, 8, 0], [15, 5, 7, 2], [14, -4, 7, 2]])
        paw(p, cx - 14, y + 9, s, 1); paw(p, cx + 8, y + 10, -s, 1); cloud(p, [[-15, 7, 5, 0], [7, 9, 5, 0], [-6, 9, 4.6, 0]])
        const x = cx + 17, h = y - 2, j = (step % 2) * 2 // The jaw drops a little further at each stride.
        before(p, q => {
          q.poly([[x - 7, h - 8], [x - 10, h - 17], [x - 1, h - 11]], EMBER); q.poly([[x - 6, h - 9], [x - 8, h - 14], [x - 3, h - 11]], lit(LAVA, 0.6))
          q.ellipse(x - 3, h + 1, 7, 10, LAVA) // The skull and the cheek.
          q.poly([[x, h], [x + 11, h], [x + 7, h + 6], [x + 9, h + 14 + j], [x, h + 12]], FLAME); q.poly([[x + 3, h], [x + 9, h], [x + 5, h + 6], [x + 6, h + 12 + j], [x + 3, h + 11]], HOT)
          q.poly([[x - 6, h - 9], [x + 2, h - 11], [x + 8, h - 7], [x + 12, h - 6], [x + 14, h - 3], [x + 13, h + 1], [x + 3, h + 2], [x - 5, h + 3]], (_, b) => (b < h - 7 ? lit(EMBER, 1.3) : LAVA)) // The upper jaw,
          q.poly([[x - 7, h + 6], [x + 1, h + 10], [x + 10, h + 11 + j], [x + 11, h + 14 + j], [x + 6, h + 16 + j], [x - 3, h + 13]], lit(LAVA, 0.88)) // and the lower.
          q.rect(x + 10, h + 1, 2, 5, WHITE); q.set(x + 10, h + 6, WHITE); q.rect(x + 7, h + 1, 1, 2, WHITE); q.rect(x + 8, h + 8 + j, 2, 4, WHITE); q.set(x + 9, h + 7 + j, WHITE); q.rect(x + 5, h + 10 + j, 1, 2, WHITE)
          q.rect(x + 4, h - 6, 4, 3, INK); q.rect(x + 6, h - 6, 1, 3, FLAME); q.line(x + 2, h - 8, x + 8, h - 6, lit(LAVA, 0.55)); q.rect(x + 12, h - 6, 2, 2, lit(LAVA, 0.4))
          q.line(x - 7, h - 3, x - 1, h - 1, FLAME); q.line(x - 7, h + 1, x - 2, h + 2, FLAME); q.line(x - 6, h + 5, x - 2, h + 5, EMBER); q.line(x + 10, h - 2, x + 1, h - 1 + (step % 2), HOT)
        })
        return
      }
      const t: Pt[] = [[cx + 9, y - 6], [cx + 18, y - 8], [cx + 21 + w * 0.4, y - 15], [cx + 27 + w, y - 18], [cx + 28 + w, y - 23], [cx + 23 + w, y - 23]]
      if (!back) tail(p, t)
      for (const d of [-1, 1]) paw(p, cx + d * 12, y + 8, d * s, d > 0 ? 0.8 : 0.9)
      cloud(p, [[-15, 1, 7, 1], [15, 1, 7, 1], [-11, -9, 8, 1], [11, -9, 8, 1], [0, -14, 8, 1], [-9, 9, 7, 0], [9, 9, 7, 1], [-14, -3, 6, 0], [14, -4, 6, 0], [-6, -15, 5, 0], [6, -14, 5, 0], [0, 6, 9, back ? 0 : 2], [-7, -4, 8, back ? 0 : 2], [7, -4, 8, back ? 1 : 2]])
      if (back) { cloud(p, [[0, -7, 7, 0], [-3, 3, 7, 0], [8, 3, 6, 0], [-9, 5, 5, 1], [3, 10, 5, 2]]); before(p, q => tail(q, [[cx + 1, y + 6], [cx + 7, y + 1], [cx + 5 + w * 0.5, y - 7], [cx - 1 + w, y - 13], [cx + 3 + w, y - 20], [cx + 8 + w, y - 17]])); cloud(p, [[-2, 8, 4.5, 0]]); return }
      const j = step % 2
      before(p, q => {
        for (const d of [-1, 1]) { q.poly([[cx + d * 9, y - 6], [cx + d * 10, y - 16], [cx + d * 2, y - 11]], d > 0 ? LAVA : EMBER); q.poly([[cx + d * 8, y - 8], [cx + d * 8.5, y - 13], [cx + d * 4, y - 10]], lit(LAVA, 0.6)) }
        q.ellipse(cx, y - 4, 10, 8, ball(LAVA, cx, y - 4, 10, 8)); q.ellipse(cx, y + 4 + j / 2, 7.5, 9 + j / 2, LAVA); for (const u of [-1, 0]) q.rect(cx + u, y - 12, 1, 5, FLAME)
        q.ellipse(cx, y + 5 + j / 2, 6, 7 + j / 2, (_, b) => (b < y ? FLAME : HOT)); q.ellipse(cx, y + 7, 2.6, 3.6, WHITE)
        q.rect(cx - 4, y - 1, 8, 1, LAVA); q.rect(cx - 5, y - 1, 2, 5, WHITE); q.rect(cx + 3, y - 1, 2, 5, WHITE); q.rect(cx - 3, y + 9 + j, 1, 3, WHITE); q.rect(cx + 2, y + 9 + j, 1, 3, WHITE)
        for (const d of [-1, 1]) { const x = d < 0 ? cx - 7 : cx + 3; q.rect(x, y - 7, 4, 3, INK); q.rect(x + 1 + (d < 0 ? 1 : 0), y - 7, 1, 3, FLAME); q.line(cx + d * 2, y - 7, cx + d * 7, y - 9, lit(LAVA, 0.55)); q.line(cx + d * 5, y - 2, cx + d * 11, y - 3 + d * w * 0.3, HOT) }
        q.rect(cx - 2, y - 4, 4, 2, lit(LAVA, 0.45))
      })
    },
    spark(p, view, step) {
      const cx = view === 'side' ? 30 : 35
      for (const [i, [u, v]] of ([[-14, 20], [-6, 9], [5, 7], [13, 14], [20, 10], [-20, 28], [0, 17], [22, 36], [-10, 40]] as Pt[]).entries()) if ((i + step) % 3) p.rect(cx + u + (i % 2 ? step : -step) * 0.7, Math.max(2, v - step * 1.5), 1, 1, i % 2 ? FLAME : EMBER)
    },
  },
  // A black haystack of bristles with a mossy, spiny pig's head at the front of it, one green eye alight, and tusks that go up past its own ears.
  krosanTusker: {
    w: 76, h: 54, body: 30,
    paint(p, view, step) {
      const s = legs(step), side = view === 'side', back = view === 'back', cx = side ? 29 : 38, foot = 50, y = 28 + sink(step), dim = lit(SHAG, 0.75), sheen = lit(SHAG, 1.35), nod = sink(step)
      const tusk = (q: Pixels, at: Pt[], f: number) => { along(q, at, 2.7, 0.7, () => lit(TUSK, f), 10); along(q, at.map(([a, b]) => [a - 0.8, b - 0.2] as Pt), 1, 0.4, () => lit(TUSK, f * 1.3), 10) }
      const leg = (x: number, d: number, f: RGB) => { const lift = d > 0 ? 2 : 0, u = side ? d * 4 : 0; limb(p, [[x, y + 6], [x + u * 0.4, y + 13], [x + u, foot - 3 - lift]], 6, f); p.rect(x + u - 3, foot - 2 - lift, 7, 3, HOOF); p.rect(x + u, foot - 2 - lift, 1, 3, INK) }
      /** Bristles hanging along an edge. */
      const fringe = (q: Pixels, x0: number, x1: number, at: number, long: number) => { for (let i = 0; x0 + i * 3 < x1; i++) bar(q, [x0 + i * 3, at], [x0 + i * 3 - 1.5 + ((i + step) % 2), at + long + (i % 3)], 4, i % 2 ? SHAG : dim, 1) }
      const coat = (q: Pixels, rx: number, ry: number, mx: number) => { for (let v = -ry + 1, k = 0; v < ry - 2; v += 4, k++) { const half = mx * Math.sqrt(Math.max(0, 1 - (v / ry) ** 2)) - 1; for (let u = -half + (k % 2) * 2, i = k; u < half; u += 4, i++) bar(q, [cx + u, y + v], [cx + u - (side ? 3 : u / rx * -2), y + v + 6 + (i % 2)], 4, v < -ry * 0.45 ? (i % 2 ? sheen : lit(SHAG, 1.18)) : i % 3 === 0 ? dim : i % 3 === 1 ? SHAG : lit(SHAG, 1.14), 1) } }
      if (side) {
        along(p, [[cx - 20, y - 4], [cx - 25, y - 7 - s], [cx - 24, y - 12], [cx - 21, y - 10]], 1.4, 0.8, () => MOSS)
        leg(cx - 10, -s, dim); leg(cx + 13, s, dim)
        for (const [u, v, k] of [[-19, -5, 6], [-13, -9, 8], [-6, -12, 9], [2, -13, 11], [9, -13, 12]]) bar(p, [cx + u, y + v + 4], [cx + u - k * 0.6, y + v - k], 6, u % 2 ? MOSS : lit(MOSS, 0.8), 0.8)
        p.ellipse(cx, y, 21, 12, ball(SHAG, cx, y, 21, 12)); p.ellipse(cx + 8, y - 3, 14, 13, ball(SHAG, cx + 8, y - 3, 14, 13)); fringe(p, cx - 17, cx + 20, y + 8, 6)
        leg(cx - 15, s, SHAG); leg(cx + 7, -s, SHAG); fringe(p, cx - 19, cx - 8, y + 6, 6); fringe(p, cx + 1, cx + 14, y + 7, 6)
        coat(p, 21, 13, 20)
        const x = cx + 23, h = y + nod
        tusk(p, [[x + 8, h + 7], [x + 17, h + 5], [x + 18, h - 5], [x + 14, h - 15]], 0.78)
        before(p, q => {
          for (const [u, v] of [[-4, -8], [1, -8]]) bar(q, [x + u, h + v + 4], [x + u - 4, h + v - 8], 5, lit(MOSS, 0.85), 0.8)
          fringe(q, x - 8, x + 6, h + 6, 5)
          q.poly([[x - 8, h - 4], [x - 2, h - 10], [x + 4, h - 9], [x + 13, h - 4], [x + 16, h - 4], [x + 17, h + 2], [x + 5, h + 4], [x + 13, h + 6], [x + 11, h + 9], [x + 2, h + 11], [x - 7, h + 7]], (a, b) => (b < h - 5 ? lit(MOSS, 1.2) : (a * 5 + b * 7) % 23 < 2 ? lit(MOSS, 0.78) : b > h + 5 ? lit(MOSS, 0.72) : MOSS))
          q.poly([[x + 4, h + 3], [x + 16, h + 2], [x + 12, h + 6], [x + 5, h + 6]], hex('#5a2430')); for (let i = 0; i < 5; i++) { q.rect(x + 5 + i * 2, h + 2, 1, 2, WHITE); if (i < 4) q.rect(x + 6 + i * 2, h + 5, 1, 2, WHITE) }
          q.rect(x + 14, h - 5, 4, 7, lit(MOSS, 0.82)); q.rect(x + 15, h - 3, 2, 2, INK)
          q.line(x + 2, h - 6, x + 8, h - 3, lit(MOSS, 0.5), 2); q.rect(x + 4, h - 4, 3, 2, INK)
          q.poly([[x - 5, h - 5], [x - 1, h - 6], [x - 6 - s, h - 14], [x - 10 - s, h - 11]], lit(MOSS, 0.9)); q.line(x - 4, h - 6, x - 7 - s, h - 11, lit(MOSS, 0.5))
        })
        before(p, q => tusk(q, [[x + 5, h + 8], [x + 13, h + 8], [x + 15, h - 2], [x + 10, h - 14]], 1))
        return
      }
      for (const [u, v, k] of [[-11, -9, 7], [11, -9, 7], [-6, -12, 10], [6, -12, 10], [0, -13, 11]]) bar(p, [cx + u, y + v + 4], [cx + u * 1.25, y + v - k + (back ? 0 : 2)], 6, u > 0 ? lit(MOSS, 0.75) : MOSS, 0.8)
      for (const d of [-1, 1]) leg(cx + d * 10, d * s, d > 0 ? dim : SHAG)
      p.ellipse(cx, y - 1, 18, 14, ball(SHAG, cx, y - 1, 18, 14)); fringe(p, cx - 15, cx + 16, y + 8, 6)
      coat(p, 18, 14, 17)
      if (back) {
        for (const [u, v, k] of [[-5, -4, 7], [5, -4, 7], [0, -3, 8], [0, 4, 6]]) bar(p, [cx + u, y + v + 3], [cx + u * 1.3, y + v - k], 5, u > 0 ? lit(MOSS, 0.75) : lit(MOSS, 0.95), 0.8)
        before(p, q => along(q, [[cx, y + 4], [cx + 3 + s * 2, y + 7], [cx + 5 + s * 2, y + 11], [cx + 1 + s * 2, y + 12], [cx + 2 + s * 2, y + 9]], 1.4, 0.8, () => MOSS)); return
      }
      const h = y + 2 + nod
      before(p, q => {
        for (const d of [-1, 1]) { q.poly([[cx + d * 7, h - 8], [cx + d * 9, h - 3], [cx + d * 17, h - 9 - d * s], [cx + d * 14, h - 13 - d * s]], lit(MOSS, d > 0 ? 0.72 : 0.95)); q.line(cx + d * 9, h - 6, cx + d * 14, h - 10 - d * s, lit(MOSS, 0.5)); bar(q, [cx + d * 4, h - 7], [cx + d * 5, h - 16], 4, lit(MOSS, 0.85), 0.8) }
        q.poly([[cx - 6, h - 11], [cx + 6, h - 11], [cx + 10, h - 4], [cx + 9, h + 8], [cx + 5, h + 13], [cx - 5, h + 13], [cx - 9, h + 8], [cx - 10, h - 4]], (a, b) => (b < h - 8 ? lit(MOSS, 1.2) : a > cx + 5 ? lit(MOSS, 0.74) : (a * 5 + b * 7) % 23 < 2 ? lit(MOSS, 0.8) : MOSS))
        q.rect(cx - 6, h + 7, 12, 4, hex('#5a2430')); for (let i = 0; i < 6; i++) { q.rect(cx - 6 + i * 2, h + 7, 1, 2, WHITE); q.rect(cx - 5 + i * 2, h + 9, 1, 2, WHITE) }
        q.rect(cx - 5, h, 10, 6, lit(MOSS, 1.12)); q.rect(cx - 5, h + 5, 10, 1, lit(MOSS, 0.7)); q.rect(cx - 3, h + 1, 2, 3, INK); q.rect(cx + 1, h + 1, 2, 3, INK)
        for (const d of [-1, 1]) { q.line(cx - (d < 0 ? 1 : 0) + d * 2, h - 4, cx - (d < 0 ? 1 : 0) + d * 7, h - 6, lit(MOSS, 0.45)); q.line(cx - (d < 0 ? 1 : 0) + d * 2, h - 5, cx - (d < 0 ? 1 : 0) + d * 7, h - 7, lit(MOSS, 0.45)); q.rect(d < 0 ? cx - 7 : cx + 4, h - 4, 3, 2, INK) }
      })
      before(p, q => { for (const d of [-1, 1]) tusk(q, [[cx + d * 6, h + 10], [cx + d * 13, h + 9], [cx + d * 17, h], [cx + d * 13, h - 11]], d > 0 ? 0.85 : 1) })
    },
    spark(p, view, step) {
      const y = 28 + sink(step) * 2, green = hex('#7dff5a')
      if (view === 'side') { p.rect(57, y - 4, 2, 2, green); p.set(57, y - 4, WHITE) }
      else if (view === 'front') { p.rect(32, y - 2, 2, 2, green); p.rect(42, y - 2, 2, 2, green) }
    },
  },
} satisfies Record<string, Beast>
