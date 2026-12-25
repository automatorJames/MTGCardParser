import { type Fill, hex, lit, type Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, GOLD, INK, legs, orb, sink, slab, WHITE } from './tools.ts'

type Spot = [number, number]
/** A bent limb or a rope: through the points in straight runs, from one thickness to another. */
const rope = (p: Pixels, pts: Spot[], from: number, to: number, f: Fill) => {
  const n = 14 * (pts.length - 1)
  for (let i = 0; i <= n; i++) {
    const k = Math.min(pts.length - 2, Math.floor(i / 14)), t = i / 14 - k, [a, b] = [pts[k], pts[k + 1]], r = from + (to - from) * (i / n), x = a[0] + (b[0] - a[0]) * t, y = a[1] + (b[1] - a[1]) * t
    if (r < 1) p.rect(Math.floor(x), Math.floor(y), 1, 1, f); else p.ellipse(x, y, r, r, f)
  }
}
/** A spike with its foot at one point and its tip at another. */
const spike = (p: Pixels, [x, y]: Spot, [u, v]: Spot, wide: number, f: Fill) => { const n = Math.hypot(u - x, v - y), a = (-(v - y) / n) * wide / 2, b = ((u - x) / n) * wide / 2; p.poly([[x + a, y + b], [u, v], [x - a, y - b]], f) }

/** A limb of bare strands: one that catches the light along the top of it, and a dark one below. */
const cord = (p: Pixels, pts: Spot[], from: number, to: number, f: RGB, hi: RGB, lo: RGB) => {
  rope(p, pts, from, to, f)
  pts.slice(1).forEach(([u, v], k) => {
    const [x, y] = pts[k], n = Math.hypot(u - x, v - y), a = (v - y) / n, b = -(u - x) / n, m = b > 0 || (b === 0 && a > 0) ? -1 : 1, r0 = from + ((to - from) * k) / (pts.length - 1), r1 = from + ((to - from) * (k + 1)) / (pts.length - 1)
    for (const [o, c] of [[0.45, hi], [-0.2, lo], [-0.75, lo]] as [number, RGB][]) p.line(x + a * o * r0 * m, y + b * o * r0 * m, u + a * o * r1 * m, v + b * o * r1 * m, c)
  })
}

/** Exodus. */
export const EXODUS = {
  /** A temple guard of the Vec: a headdress of white beads under a gold crown, a white mask, a broad pleated collar with three gold plaques, pale blue skirts, and a spear whose head is all broken barbs. */
  paladinEnVec: { w: 56, h: 58, body: 38, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = side ? 25 : 28, foot = 55, s = legs(step), dip = sink(step), top = foot - 23 + dip, hy = top - 11
    const skin = hex('#8a5233'), white = hex('#f7f5ee'), shade = hex('#b9c2d8'), robe = hex('#c3d3f3'), fold = hex('#8fa6d6'), hide = hex('#7d4b2a'), strap = hex('#b98048'), olive = hex('#838a44'), haft = hex('#3e3d38'), silver = hex('#e4ebf4')
    const boot = (x: number, lift: number, f: number) => { p.rect(x, foot - 9 - lift, 5, 9, lit(hide, f)); p.rect(x, foot - 1 - lift, side ? 7 : 5, 2, lit(hide, f * 0.8)); for (const y of [7, 4]) { p.line(x, foot - y - lift, x + 4, foot - y + 2 - lift, lit(strap, f)); p.line(x + 4, foot - y - lift, x, foot - y + 2 - lift, lit(strap, f * 0.85)) } }
    const spear = (x: number, y: number) => {
      p.rect(x, y + 14, 2, foot - y - 13 - (s ? 1 : 0), haft); p.rect(x, y + 12, 2, 7, hex('#b5342c')); p.rect(x, y + 14, 2, 1, GOLD)
      p.poly([[x - 1, y + 12], [x - 2, y + 6], [x + 2, y - 2], [x + 4, y + 5], [x + 3, y + 12]], silver)
      p.poly([[x, y + 11], [x - 6, y + 7], [x - 5, y + 2], [x - 8, y + 6], [x - 6, y + 12], [x - 1, y + 14]], silver); p.poly([[x + 2, y + 11], [x + 7, y + 9], [x + 8, y + 4], [x + 10, y + 9], [x + 7, y + 13], [x + 3, y + 14]], lit(silver, 0.82))
      p.line(x + 1, y + 1, x + 1, y + 11, hex('#9aa6bb')); p.set(x + 3, y + 3, silver)
    }
    const shield = (x: number, y: number, rx: number) => { p.ellipse(x, y, rx, 8, lit(GOLD, 0.82)); p.ellipse(x, y, rx - 1.3, 6.7, ball(olive, x, y, rx, 7)); p.ellipse(x, y, rx * 0.4, 2.8, GOLD); p.ellipse(x - 0.5, y - 0.5, rx * 0.2, 1.4, lit(GOLD, 1.4)) }
    const arm = (a: Spot, b: Spot, c: Spot, f: number) => { rope(p, [a, b], 2.8, 2.4, lit(robe, f)); rope(p, [b, c], 2.2, 2, lit(hide, f)); p.rect((b[0] + c[0]) / 2 - 2, (b[1] + c[1]) / 2, 4, 1, lit(strap, f)); p.rect(c[0] - 1.5, c[1] - 1.5, 4, 4, lit(skin, f)) }
    if (side) { shield(cx + 8, top + 11 - s, 5); boot(cx - 3 - s * 4, s < 0 ? 1 : 0, 0.75); boot(cx - 2 + s * 4, s > 0 ? 1 : 0, 1) }
    else { boot(cx - 7, s > 0 ? 2 : 0, back ? 0.85 : 1); boot(cx + 2, s < 0 ? 2 : 0, back ? 1 : 0.85) }
    // Skirts that swing with the stride, and down the front a cloth of gold with dark squares.
    const w = side ? 6 : 8, hem = w + 3, sway = s * (side ? 1.5 : 1)
    p.poly([[cx - w, top + 3], [cx + w, top + 3], [cx + hem + sway, foot - 5], [cx - hem + sway, foot - 5]], slab(robe, cx - hem, hem * 2)); p.rect(cx - hem + sway + 0.5, foot - 5, hem * 2 - 1, 1, fold)
    for (const u of side ? [-5, -1, 3] : [-7, -4, 4, 7]) p.line(cx + u * 0.8, top + 12, cx + u * 1.25 + sway, foot - 6, fold)
    p.rect(cx - w, top + 10, w * 2, 2, hex('#e9e2cc')); if (!back) {
      const x = side ? cx + 4 : cx - 2; p.poly([[x, top + 11], [x + 5, top + 11], [x + 5 + sway, foot - 4], [x + 2 + sway, foot - 2], [x + sway, foot - 4]], hex('#f0dfa0')); for (let i = 0; i < 3; i++) p.rect(x + 1 + (sway * i) / 3, top + 13 + i * 3, 3, 2, hex('#5a5550')); p.rect(x - 1, top + 9, 7, 3, GOLD); p.rect(x + 1, top + 10, 3, 1, lit(GOLD, 0.6))
    }
    if (side) { spear(cx + 14, 3 + dip + s); arm([cx, top + 5], [cx + 4, top + 10], [cx + 14, top + 8 + s], 1) }
    else { const e = back ? 1 : -1; spear(cx + e * 16 - (e > 0 ? 0 : 1), 3 + dip + s); arm([cx + e * 9, top + 5], [cx + e * 13, top + 11], [cx + e * 16, top + 7 + s], e < 0 ? 1 : 0.85); arm([cx - e * 9, top + 5], [cx - e * 12, top + 10], [cx - e * 13, top + 13 - s], e < 0 ? 0.85 : 1); shield(cx - e * 15, top + 13 - s, 7.5) }
    // The collar: pleats out to a hem of fur.
    const cw = side ? 9 : 13
    p.poly([[cx - 4, top - 2], [cx + 4, top - 2], [cx + cw, top + 5], [cx + cw - 2, top + 8], [cx, top + 9.5], [cx - cw + 2, top + 8], [cx - cw, top + 5]], hide)
    p.poly([[cx - 4, top - 2], [cx + 4, top - 2], [cx + cw - 1, top + 4], [cx + cw - 3, top + 6.4], [cx, top + 7.6], [cx - cw + 3, top + 6.4], [cx - cw + 1, top + 4]], (x, y) => (Math.abs(Math.round(((x + 0.5 - cx) / (y - top + 7)) * 12)) % 3 === 1 ? shade : white))
    if (back) { p.rect(cx - 2, top + 3, 4, 3, GOLD) } else if (side) { p.rect(cx + 2, top + 2, 4, 4, GOLD); p.rect(cx + 3, top + 3, 2, 2, lit(GOLD, 0.65)); p.ellipse(cx - 4, top + 4, 1.8, 1.8, GOLD) }
    else { p.ellipse(cx - 7, top + 4, 2, 2, GOLD); p.ellipse(cx + 7, top + 4, 2, 2, lit(GOLD, 0.85)); p.rect(cx - 2, top + 3, 4, 4, GOLD); p.rect(cx - 1, top + 4, 2, 2, lit(GOLD, 0.62)) }
    // The head, its mask, and the strings of beads that swing about it.
    const strand = (x: number, y: number, long: number, dark = false) => { for (let i = 0; i < long; i++) p.rect(x + (i > long * 0.6 ? -s * 0.6 : 0), y + i, 2, 1, i % 3 === 2 ? hex('#98a3bd') : dark ? hex('#c6cedf') : white); p.rect(x + (long > 5 ? -s * 0.6 : 0), y + long, 2, 1, GOLD) }
    p.rect(cx - 5, hy, 10, 11, back ? shade : skin)
    if (back) for (let i = 0; i < 5; i++) strand(cx - 6 + i * 2.5, hy + 1, 10 - Math.abs(i - 2) * 0.5, i % 2 > 0)
    else if (side) { p.rect(cx + 5, hy + 5, 1, 3, skin); p.rect(cx + 1, hy + 2, 5, 4, WHITE); p.rect(cx + 3, hy + 3, 2, 2, INK); p.rect(cx + 3, hy + 9, 2, 1, lit(skin, 0.5)); for (let i = 0; i < 4; i++) strand(cx - 7 + i * 2, hy + 1, 10 - i, i % 2 > 0) }
    else {
      p.rect(cx - 4, hy + 2, 8, 4, WHITE); for (const x of [cx - 3, cx + 1]) p.rect(x, hy + 3, 2, 2, INK); p.rect(cx - 1, hy + 4, 2, 3, lit(skin, 1.12)); p.rect(cx - 2, hy + 9, 4, 1, lit(skin, 0.5))
      strand(cx - 8, hy + 1, 10); strand(cx - 6, hy + 1, 9, true); strand(cx + 4, hy + 1, 9, true); strand(cx + 6, hy + 1, 10)
    }
    p.poly([[cx - 7, hy + 1], [cx - 6, hy - 3], [cx - 3, hy - 5], [cx + 3, hy - 5], [cx + 6, hy - 3], [cx + 7, hy + 1]], slab(white, cx - 7, 14)); p.rect(cx - 7, hy - 0.5, 14, 3, GOLD); p.rect(cx + 2, hy - 0.5, 5, 3, lit(GOLD, 0.8)); for (let x = cx - 6; x < cx + 7; x += 3) p.rect(x, hy + 0.5, 1, 1, hex('#8a5b1c'))
    if (!back) p.poly([[cx - 2 + (side ? 4 : 0), hy], [cx + (side ? 4 : 0), hy - 6], [cx + 2 + (side ? 4 : 0), hy]], GOLD); else p.rect(cx - 1, hy - 6, 2, 2, GOLD)
  } },
  /** The cleverest boy at the academy, and he'll tell you so: hair like a dandelion, one eyebrow up, arms crossed over a red coat. His staff walks beside him without being held. */
  ertai: { w: 46, h: 50, body: 34, spark(p, view, step) {
    const x = view === 'back' ? 39 : 6, lift = [0, 1, 2, 1][step % 4], on = step % 2 ? hex('#ff9a7a') : hex('#ff4a3a')
    p.rect(x + (view === 'back' ? 0 : 1), 9 - lift, 2, 2, on); if (step % 2) p.set(x + (view === 'back' ? 0 : 1), 9 - lift, WHITE)
    // Where the staff would touch the ground there are rings, as on a pond.
    for (const r of [2 + (step % 4) * 0.8, 1 + ((step + 2) % 4) * 1.2]) for (let a = 0; a < 16; a++) p.set(x + 0.5 + Math.cos(a / 16 * 6.283) * r, 47.5 + Math.sin(a / 16 * 6.283) * r * 0.32, r > 3 ? hex('#5fa8e8') : hex('#c9ecff'))
  }, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = side ? 25 : back ? 21 : 25, foot = 47, s = legs(step), dip = sink(step), top = foot - 20 + dip, hx = cx + (side ? 1 : 0), hy = top - 10
    const skin = hex('#e0a274'), hair = hex('#f6d880'), root = hex('#cf8438'), coat = hex('#b02c36'), blue = hex('#6681cc'), dark = hex('#3a2434'), brass = hex('#cf9a4a'), iron = hex('#4c5a78')
    // The staff: a hook at the top with a red bead in it.
    { const x = back ? 39 : 6, y = 5 - [0, 1, 2, 1][step % 4], e = back ? -1 : 1; p.rect(x, y + 8, 2, 31, slab(iron, x, 2)); p.rect(x - 1, y + 11, 4, 2, lit(iron, 1.3)); p.rect(x, y + 24, 2, 1, brass); p.poly([[x - 2, y + 8], [x - 3, y + 2], [x, y - 1], [x + 5, y - 1], [x + 5, y + 1], [x + 1, y + 1], [x - 1, y + 3], [x, y + 9]].map(([a, b]) => [e > 0 ? a : x * 2 + 2 - a, b] as Spot), iron); p.rect(e > 0 ? x + 4 : x - 4, y, 2, 3, lit(iron, 1.2)) }
    for (const d of [-1, 1]) { const f = d * s, x = side ? cx - 3 + f * 3 : cx + (d < 0 ? -5 : 1), up = f > 0 ? 1 : 0; p.rect(x, foot - 2 - up, side ? 6 : 4, 2, dark) }
    // The coat hangs open over a blue tunic with a maze on it.
    const w = side ? 6 : 8, sway = s
    p.poly([[cx - w, top + 1], [cx + w, top + 1], [cx + w + 3 + sway, foot - 2], [cx - w - 3 + sway, foot - 2]], slab(coat, cx - w - 3, w * 2 + 6)); p.rect(cx - w - 2 + sway, foot - 3, w * 2 + 4, 1, brass)
    for (const u of side ? [-5, -2] : back ? [-6, -2, 2, 6] : [-8, 8]) p.line(cx + u * 0.9, top + 9, cx + u * 1.2 + sway, foot - 4, lit(coat, 0.62))
    if (!back) {
      const l = side ? cx + 1 : cx - 4, n = side ? 7 : 8
      p.poly([[l, top + 1], [l + n - 1, top + 1], [l + n + 1 + sway, foot - 3], [l - (side ? 0 : 1) + sway, foot - 3]], blue)
      for (const [x, y, a, b] of [[0, 12, 3, 1], [2, 12, 1, 4], [2, 15, 4, 1], [5, 12, 1, 2]] as [number, number, number, number][]) p.rect(l + 1 + x, top + y, a, b, hex('#7a2438'))
      p.rect(l, top + 1, 1, foot - top - 4, dark); if (!side) p.rect(l + n, top + 1, 1, foot - top - 4, dark)
      p.rect(side ? cx + 3 : cx - 2, top + 2, 4, 4, GOLD); p.rect(side ? cx + 4 : cx - 1, top + 3, 1, 2, hex('#3f9a56')); p.rect(side ? cx + 5 : cx, top + 3, 1, 1, hex('#c8323c'))
    } else { p.rect(cx - 1, top + 2, 2, foot - top - 5, lit(coat, 0.7)); p.poly([[cx - 5, top + 2], [cx + 5, top + 2], [cx, top + 8]], blue); p.rect(cx - 1, top + 3, 2, 2, GOLD) }
    // Arms crossed, and one finger drumming.
    const tap = step % 2
    if (back) for (const d of [-1, 1]) { rope(p, [[cx + d * 8, top + 3], [cx + d * 10, top + 9], [cx + d * 7, top + 10]], 2.8, 2.2, lit(coat, d < 0 ? 1.12 : 0.8)) }
    else if (side) { rope(p, [[cx - 1, top + 4], [cx - 2, top + 9]], 3, 2.8, lit(coat, 1.12)); p.rect(cx - 2, top + 8, 4, 4, WHITE); rope(p, [[cx + 2, top + 9], [cx + 8, top + 8]], 1.9, 1.7, skin); p.rect(cx + 8, top + 6 - tap, 2, 3, lit(skin, 1.15)) }
    else {
      for (const d of [-1, 1]) rope(p, [[cx + d * 8, top + 3], [cx + d * 10, top + 9]], 2.8, 2.6, lit(coat, d < 0 ? 1.12 : 0.8))
      p.rect(cx + 6, top + 8, 4, 4, lit(WHITE, 0.86)); rope(p, [[cx + 6, top + 10], [cx - 5, top + 8]], 1.9, 1.7, lit(skin, 0.8))
      p.rect(cx - 10, top + 8, 4, 4, WHITE); rope(p, [[cx - 6, top + 10], [cx + 6, top + 7]], 1.9, 1.7, skin); p.rect(cx + 6, top + 5 - tap, 1, 3, lit(skin, 1.15)); p.rect(cx + 7, top + 5, 2, 3, lit(skin, 1.15)); p.set(cx + 5, top + 7, GOLD)
    }
    for (const d of side ? [0] : [-1, 1]) { const x = side ? cx - 1 : cx + d * 8; p.ellipse(x, top + 2, 3.4, 2.2, brass); for (const u of [-2, 0, 2]) p.rect(x + u, top + 1, 1, 3, lit(brass, 0.6)) }
    // A stiff white ruff, and above it the face.
    p.rect(hx - 5, top - 2, 10, 4, (x: number) => (x % 2 ? WHITE : hex('#c9cbd6'))); p.rect(hx - 4, top - 2, 8, 1, hex('#4a8a55'))
    p.rect(hx - 4, hy, 8, 10, skin); p.rect(hx - 5, hy + 1, 10, 7, skin); p.rect(hx + 3, hy + 1, 2, 7, lit(skin, 0.84))
    if (!back) {
      const e = hex('#2d3f74'), beard = hex('#7a4a2a')
      if (side) { p.rect(hx + 5, hy + 4, 1, 2, skin); p.rect(hx + 2, hy + 3, 2, 1, WHITE); p.rect(hx + 3, hy + 3, 1, 2, e); p.line(hx + 1, hy + 1, hx + 4, hy, root); p.rect(hx + 2, hy + 7, 3, 1, hex('#8f3b34')); p.set(hx + 1, hy + 6, hex('#8f3b34')); p.rect(hx + 2, hy + 8, 3, 3, beard); p.rect(hx - 2, hy + 3, 2, 3, lit(skin, 0.8)) }
      else {
        for (const x of [hx - 3, hx + 1]) { p.rect(x, hy + 4, 2, 2, WHITE); p.rect(x + 1, hy + 4, 1, 2, e) } p.rect(hx - 4, hy + 3, 3, 1, root); p.rect(hx + 1, hy + 1, 3, 1, root); p.rect(hx - 1, hy + 5, 1, 2, lit(skin, 0.78))
        p.rect(hx - 2, hy + 7, 4, 1, beard); p.rect(hx - 1, hy + 8, 3, 1, WHITE); p.set(hx + 2, hy + 7, hex('#8f3b34')); p.rect(hx - 1, hy + 9, 2, 2, beard)
      }
    }
    // Hair standing up every way at once.
    const puff = step % 2 ? 1 : 0, tufts: [number, number][] = [[-9, -1], [-8, -5], [-5, -8], [-1, -9], [3, -8], [7, -6], [9, -2]]
    p.ellipse(hx, hy, 6, 3.4, root)
    if (back) p.poly([[hx - 5, hy - 2], [hx + 5, hy - 2], [hx + 5, hy + 7], [hx + 2, hy + 6], [hx, hy + 9], [hx - 2, hy + 6], [hx - 5, hy + 7]], root)
    if (side) p.poly([[hx - 6, hy - 1], [hx - 1, hy - 1], [hx - 2, hy + 4], [hx - 5, hy + 8]], root)
    tufts.forEach(([u, v], i) => spike(p, [hx + u * 0.42, hy + v * 0.25 + 1], [hx + u + (side ? -1 : 0) + ((i + step) % 2 ? 0.6 : -0.6), hy + v + puff * (i % 2 ? 1 : 0)], 5, i % 2 ? lit(hair, 0.86) : hair))
    if (back) for (const [u, v] of [[-4, 3], [0, 5], [4, 3]]) spike(p, [hx + u * 0.7, hy - 1], [hx + u, hy + v], 4, hair); else p.rect(hx - 4 + (side ? 3 : 0), hy - 1, side ? 4 : 8, 2, lit(hair, 1.2))
  } },
  /** A thing wound of red strands with nothing over them: a jaw that is most of it, black hollows for eyes, and claws like piano keys. It goes on all fours and is always mid-sentence. */
  carnophage: { w: 62, h: 44, body: 28, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', s = legs(step), d = sink(step), gape = [2, 6, 3, 7][step % 4]
    const red = hex('#cc2540'), deep = hex('#86142c'), pale = hex('#f0656c'), bone = hex('#f4ebf0'), dull = hex('#bcb0c6'), maw = hex('#3a0a18')
    /** Strands that run down to the spine from either side. */
    const ribbed = (x: number, y: number) => { const k = (((Math.floor(x) * (x < 31 ? 2 : -2) + Math.floor(y) * 3) % 5) + 5) % 5; return k === 0 ? deep : k === 2 ? pale : red }
    const flesh = (pts: Spot[], from: number, to: number, f = 1) => cord(p, pts, from, to, lit(red, f), lit(pale, f), lit(deep, f))
    const claws = (x: number, y: number, dirs: Spot[], f = 1) => { for (const [u, v] of dirs) spike(p, [x + u * 0.25, y + v * 0.1], [x + u, y + v], 3.2, lit(bone, f)) }
    if (side) {
      const leg = (o: number, f: number) => { flesh([[14 + o, 25 + d], [20 + o + s * f, 31], [11 + o + s * f * 3, 35], [14 + o + s * f * 3, 38]], 3.8, 1.8, f > 0 ? 1 : 0.7); claws(14 + o + s * f * 3, 38, [[5, 1], [4, 3]], f > 0 ? 1 : 0.75) }
      const arm = (o: number, f: number) => { const x = 36 + o + s * f * 4, up = s * f > 0 ? 2 : 0; flesh([[32 + o, 22 + d], [27 + o + s * f * 2, 30], [x, 34 - up]], 3.8, 2.2, f > 0 ? 1 : 0.7); claws(x, 34 - up, [[12, 2], [10, 6], [4, 7]], f > 0 ? 1 : 0.75) }
      leg(3, -1); arm(5, -1)
      flesh([[12, 24 + d], [19, 19 + d], [28, 18 + d], [35, 20 + d]], 5, 6.4); for (let i = 0; i < 3; i++) p.line(21 + i * 4, 18 + d, 19 + i * 4, 23 + d, bone); for (let i = 0; i < 4; i++) spike(p, [14 + i * 5, 17 + d - Math.min(i, 2)], [12 + i * 5, 12 + d - Math.min(i, 2)], 3, dull)
      flesh([[34, 20 + d], [41, 14 + d]], 5, 5); leg(-1, 1)
      const x = 43, y = 12 + d
      for (const [u, v] of [[-9, -5], [-11, -2], [-7, -8]]) p.line(x - 6, y - 2, x + u, y + v, dull)
      p.poly([[x - 5, y + 3], [x + 12, y + 3], [x + 10, y + 7 + gape], [x - 2, y + 7 + gape * 0.6]], maw)
      // The lower jaw hangs from its hinge and never quite shuts.
      flesh([[x - 5, y + 4], [x - 1, y + 8 + gape * 0.7], [x + 9, y + 9 + gape]], 2.8, 2); for (const [u, l] of [[10, 5], [6, 4], [3, 3]]) spike(p, [x + u, y + 8 + gape - (10 - u) * 0.12 * gape * 0.4], [x + u + 2, y + 8 + gape - l], 3, bone)
      orb(p, x, y - 1, 9, 7.6, red); p.poly([[x + 2, y - 7], [x + 11, y - 2], [x + 14, y + 2], [x + 12, y + 5], [x - 1, y + 5]], red); p.line(x + 6, y - 5, x + 12, y - 1, pale); p.line(x + 5, y + 2, x + 12, y + 3, deep); p.line(x - 7, y - 3, x + 1, y - 7, pale); p.line(x - 7, y + 2, x - 2, y + 5, deep); p.line(x - 5, y, x - 1, y + 3, deep)
      p.ellipse(x + 3, y - 2, 3, 2.6, INK); p.rect(x + 4, y - 3, 1, 1, hex('#ffe9a0')); p.rect(x + 11, y, 2, 1, INK)
      for (const [u, l] of [[12, 6], [9, 7], [6, 6], [3, 5], [0, 3]]) spike(p, [x + u, y + 4], [x + u + 2, y + 4 + l], 3.2, u % 2 ? dull : bone)
      arm(-1, 1); return
    }
    const cx = 31
    for (const e of [-1, 1]) { const f = e * s, up = f > 0 ? 2 : 0, dim = e < 0 === !back ? 1 : 0.8; if (back) { flesh([[cx + e * 6, 27 + d], [cx + e * 12, 31], [cx + e * 8, 37 - up]], 4, 2.4, dim); claws(cx + e * 8, 37 - up, [[-2, 4], [2, 4]], dim) } else flesh([[cx + e * 7, 28 + d], [cx + e * 11, 37]], 3, 2, 0.55) }
    const arm = (e: number) => { const f = -e * s, up = f > 0 ? 3 : 0, dim = e < 0 === !back ? 1 : 0.84; flesh([[cx + e * 9, 20 + d], [cx + e * 20, 19 + d], [cx + e * 19, 31 - up]], 3.8, 2.6, dim); claws(cx + e * 19, 31 - up, [[-7, 8], [-2.6, 10], [2.6, 10], [7, 8]], dim) }
    if (back) {
      arm(-1); arm(1)
      orb(p, cx, 9 + d, 9, 7, red); for (const [u, v] of [[-7, -8], [-2, -8], [4, -8], [8, -6]]) p.line(cx + u * 0.6, 4 + d, cx + u, 10 + d + v, dull); for (const u of [-5, 0, 5]) p.line(cx + u, 3 + d, cx + u * 0.6, 14 + d, u ? deep : pale)
      p.poly([[cx - 12, 17 + d], [cx + 12, 17 + d], [cx + 8, 32 + d], [cx - 8, 32 + d]], ribbed)
      p.ellipse(cx, 18 + d, 12, 5, ribbed); for (let i = 0; i < 5; i++) { p.rect(cx - 1, 15 + i * 4 + d, 3, 2, bone); if (i > 0 && i < 4) for (const e of [-1, 1]) p.line(cx + e * 4, 16 + i * 4 + d, cx + e * 8, 17 + i * 4 + d, dull) } return
    }
    arm(-1); arm(1); p.ellipse(cx, 19 + d, 13, 6, ribbed)
    const y = 12 + d, low = y + 13 + gape
    for (const [u, v] of [[-8, -10], [-3, -11], [4, -11], [9, -9]]) p.line(cx + u * 0.6, y - 6, cx + u, y + v, dull)
    p.ellipse(cx, y + 11 + gape / 2, 9.4, 7 + gape / 2, ball(red, cx, y + 12, 9, 9)); p.ellipse(cx, y + 10 + gape / 2, 6.8, 5.4 + gape / 2, maw)
    for (const u of [-5, -2, 1, 4]) spike(p, [cx + u + 0.5, low + 1], [cx + u + 0.5, low - 5], 2.4, bone)
    orb(p, cx, y, 11, 8, red); for (const e of [-1, 1]) { p.line(cx + e * 10, y - 1, cx + e * 6, y + 7, deep); p.line(cx + e * 2, y - 7, cx + e * 7, y - 5, pale); p.line(cx + e * 9, y + 1, cx + e * 9, y + 10, pale); p.ellipse(cx + e * 5, y, 3.4, 2.9, INK); p.rect(cx + e * 5 - (e > 0 ? 1 : 0), y - 1, 1, 1, hex('#ffe9a0')) }
    p.rect(cx - 2, y + 3, 1, 2, INK); p.rect(cx + 1, y + 3, 1, 2, INK)
    for (const [u, l] of [[-7, 5], [-4, 7], [-1.2, 8], [1.6, 8], [4.4, 7], [7, 5]]) spike(p, [cx + u, y + 6], [cx + u * 1.1, y + 6 + l], 2.4, bone)
  } },
  /** Weatherlight's cat, on the prowl: low on her haunches with one hand to the ground, black tufts on her ears, silver shoulders joined by a chain, blue beads, and a curved knife held point down. */
  mirri: { w: 60, h: 46, body: 30, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', foot = 43, s = legs(step), d = sink(step)
    const fur = hex('#e28b3e'), dim = hex('#b0612a'), cream = hex('#f8d9a8'), spot = hex('#8c421c'), blue = hex('#5a61cc'), silver = hex('#cfd4cc'), bead = hex('#a5e4ee')
    const spots = (at: Spot[]) => { for (const [x, y] of at) p.rect(x, y, 1, 1, spot) }
    const knife = (x: number, y: number, e: number) => { p.rect(x - 1, y - 4, 3, 2, silver); p.rect(x, y - 2, 2, 4, hex('#6a5a48')); p.rect(x - 2, y + 2, 6, 1, silver); p.poly([[x - 0.5, y + 3], [x + 2.5, y + 3], [x + 2.5 + e, y + 9], [x + 1 - e, y + 15], [x - 0.5 + e, y + 9]], hex('#f6eec2')); p.line(x + 0.5 + e, y + 4, x + 0.5, y + 12, hex('#c4a860')) }
    const guard = (x: number, y: number) => { orb(p, x, y, 4, 3.6, silver); p.rect(x - 1, y - 1, 2, 2, hex('#7f857d')); p.set(x, y, silver) }
    const bands = (x: number, y: number) => { for (const v of [0, 2]) p.rect(x - 2, y + v, 5, 1, silver) }
    const tail = (pts: Spot[]) => { rope(p, pts, 2.8, 2, dim); rope(p, pts, 2, 1.4, fur); const [x, y] = pts[pts.length - 1]; p.ellipse(x, y, 1.8, 1.8, spot) }
    const ear = (x: number, y: number, e: number) => { p.poly([[x - 3, y + 3], [x + e * 2, y - 5], [x + 3, y + 3]], fur); if (!back) p.poly([[x - 1, y + 3], [x + e, y - 1], [x + 2, y + 3]], hex('#f2b08a')); p.line(x + e * 2, y - 5, x + e * 1.5, y - 3, INK, 2) }
    if (side) {
      tail([[14, 32 + d], [8, 35], [5, 29 - s], [8, 22 - s * 2], [6, 17 - s * 2]])
      const hind = (o: number, f: number, c: RGB) => { const x = 18 + o + s * f * 3; rope(p, [[18 + o, 31 + d], [25 + o + s * f, 34], [x, 39 - (s * f > 0 ? 1 : 0)]], 4.6, 2.2, c); p.rect(x - 2, foot - 2 - (s * f > 0 ? 1 : 0), 8, 3, c); p.rect(x + 4, foot - (s * f > 0 ? 1 : 0), 2, 1, cream) }
      hind(3, -1, dim); rope(p, [[35, 24 + d], [42, 30 + d], [50, 26 + d - s]], 2.6, 2, dim); knife(50, 26 + d - s, 1); p.ellipse(50.5, 26 + d - s, 2.4, 2.2, dim)
      rope(p, [[17, 29 + d], [25, 25 + d], [34, 22 + d]], 5.4, 5.2, ball(blue, 26, 26, 14, 8)); hind(-1, 1, fur); spots([[15, 29 + d], [18, 31 + d], [16, 33 + d], [21, 33], [13, 32 + d]]); for (let i = 0; i < 5; i++) p.rect(14 + i * 2, 25.6 + d + (i % 2) - i * 0.4, 1, 2, bead)
      const h: Spot = [38 - s * 4, 40 - (s < 0 ? 1 : 0)]; rope(p, [[34, 25 + d], [34 - s * 2, 32], h], 3.8, 2.8, dim); rope(p, [[34, 24 + d], [34 - s * 2, 32], h], 3, 2, fur); p.rect(h[0] - 1, h[1], 6, 2, fur); for (const u of [1, 3]) p.rect(h[0] + u, h[1] + 1, 1, 1, cream); bands(h[0] - 1, h[1] - 5); spots([[34, 28 + d], [33, 31], [35, 33]]); guard(33, 22 + d); p.line(36, 24 + d, 40, 23 + d, silver)
      const x = 39, y = 14 + d
      ear(x - 5, y - 6, -1); orb(p, x, y, 7.6, 6.6, fur); ear(x, y - 6, -0.5); p.rect(x + 3, y, 7, 5, cream); p.rect(x + 9, y - 1, 2, 2, hex('#8a3a3a')); p.line(x + 5, y + 3, x + 9, y + 3, spot); p.rect(x + 8, y + 4, 1, 2, WHITE)
      p.rect(x + 3, y - 3, 3, 2, hex('#e8f59a')); p.rect(x + 5, y - 3, 1, 2, INK); p.line(x + 1, y - 4, x + 6, y - 3, spot); spots([[x - 1, y - 5], [x + 2, y - 6], [x - 4, y - 1], [x - 3, y + 2], [x - 1, y + 1], [x + 4, y - 5]]); return
    }
    // From the front the knife is in her left hand, out to the side.
    const cx = 29, e = back ? -1 : 1
    if (!back) tail([[cx - 6, 34 + d], [cx - 17, 37], [cx - 21, 31 + s], [cx - 18, 25 + s * 2], [cx - 21, 19 + s * 2]])
    const thigh = (g: number) => { const up = g * s > 0 ? 2 : 0, c = lit(fur, g < 0 ? 0.92 : 0.82); rope(p, [[cx + g * 5, 33 + d], [cx + g * 11, 31 + d], [cx + g * 9, 40 - up]], 4.4, 2.4, c); p.rect(cx + g * 9 - 3, foot - 2 - up, 7, 3, c); for (const u of [-2, 0, 2]) p.rect(cx + g * 9 + u, foot - up, 1, 1, back ? spot : cream); spots([[cx + g * 11, 29 + d], [cx + g * 9, 32 + d], [cx + g * 12, 32 + d], [cx + g * 7, 30 + d]]) }
    thigh(-1); thigh(1)
    p.poly([[cx - 8, 20 + d], [cx + 8, 20 + d], [cx + 6, 34 + d], [cx, 37 + d], [cx - 6, 34 + d]], slab(blue, cx - 8, 16)); p.rect(cx - 5, 28 + d, 10, 1, lit(blue, 0.66)); for (let i = 0; i < 6; i++) p.rect(cx - 6 + i * 2.2, 31 + d + (i % 3 === 1 ? 1 : 0), 1, 2, bead)
    const kx = cx + e * 19, ky = 22 + d + s; rope(p, [[cx + e * 9, 22 + d], [cx + e * 14, 27 + d], [kx, ky]], 3, 2, e > 0 ? dim : fur); knife(kx - 1, ky, e); p.ellipse(kx, ky + 0.5, 2.5, 2.3, e > 0 ? dim : fur); if (back) p.rect(kx - 1, ky - 1, 1, 3, dim)
    const gx = cx - e * 6, gy = 40 + (s * e > 0 ? -2 : 0), c = e > 0 ? fur : dim; rope(p, [[cx - e * 9, 24 + d], [cx - e * 9, 31], [gx, gy]], 4, 3, e > 0 ? dim : lit(dim, 0.8)); rope(p, [[cx - e * 9, 23 + d], [cx - e * 9, 31], [gx, gy]], 3, 2, c); p.rect(gx - 3, gy, 6, 3, c); for (const u of [-2, 0, 2]) p.rect(gx + u, gy + 2, 1, 1, cream); bands(gx - e * 0.5, gy - 5); spots([[cx - e * 9, 28 + d], [cx - e * 8, 31]])
    guard(cx - 9, 21 + d); guard(cx + 9, 21 + d)
    if (back) { tail([[cx, 35 + d], [cx + 8, 38], [cx + 15, 34 + s], [cx + 15, 27 + s * 2], [cx + 19, 22 + s * 2]]); p.line(cx - 6, 22 + d, cx + 6, 22 + d, silver) }
    else for (let i = -5; i <= 5; i++) if (i % 2) p.rect(cx + i, 25 + d - Math.abs(i) * 0.5, 1, 1, silver); else p.rect(cx + i, 24.6 + d - Math.abs(i) * 0.5, 1, 1, hex('#8d938b'))
    const y = 13 + d; ear(cx - 6, y - 6, -1); ear(cx + 6, y - 6, 1); orb(p, cx, y, 8.6, 7, fur)
    if (back) { spots([[cx - 3, y - 5], [cx, y - 3], [cx + 3, y - 5], [cx - 5, y - 1], [cx - 1, y], [cx + 2, y - 1], [cx + 5, y], [cx - 3, y + 2], [cx + 1, y + 3]]); return }
    p.poly([[cx - 4, y + 1], [cx + 4, y + 1], [cx + 5, y + 5], [cx, y + 7.4], [cx - 5, y + 5]], cream); p.rect(cx - 1, y + 1, 2, 2, hex('#8a3a3a')); p.rect(cx - 0.5, y + 3, 1, 1, spot); p.rect(cx - 3, y + 4, 6, 1, spot); p.rect(cx - 3, y + 5, 1, 1, WHITE); p.rect(cx + 2, y + 5, 1, 1, WHITE)
    for (const g of [-1, 1]) { const x = g < 0 ? cx - 6 : cx + 3; p.rect(x, y - 1, 3, 2, hex('#e8f59a')); p.rect(x + 1, y - 1, 1, 2, INK); p.line(g < 0 ? x : x + 2, y - 3, g < 0 ? x + 3 : x - 1, y - 2, spot) }
    spots([[cx - 2, y - 6], [cx + 1, y - 6], [cx - 1, y - 4], [cx + 3, y - 5], [cx - 4, y - 5], [cx - 7, y + 2], [cx + 6, y + 2]])
  } },
  /** A horse of bronze that stands up straight, all teeth and rivets, with spikes for a mane; the hatch in its belly is open, and in there three colored eggs jump about. */
  workhorse: { w: 56, h: 62, body: 36, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = side ? 25 : 28, foot = 59, s = legs(step), d = sink(step)
    const bronze = hex('#b8793f'), hi = hex('#eab878'), dark = hex('#6b4024'), hole = hex('#2a1a1c'), tin = hex('#8b8790')
    const rivets = (at: Spot[]) => { for (const [x, y] of at) p.rect(x, y, 1, 1, hi) }
    const egg = (x: number, y: number, f: RGB) => { orb(p, x, y, 2.9, 2.6, f); p.set(x - 1, y - 2, WHITE) }
    const eggs = (x: number, y: number) => { const j = [0, 1, 0, -1][step % 4]; egg(x + 2.6, y - 1.5 + j, hex('#3c78e6')); egg(x + 3, y + 3 - (j > 0 ? 1 : 0), hex('#3fb64e')); egg(x - 2.6, y + 1.8 - j, hex('#f2602c')) }
    const leg = (x: number, lift: number, f: number, step2 = 0) => { const k = x + step2; rope(p, [[x, 42 + d], [k, 50 - lift]], 4, 3, ball(lit(bronze, f), x, 46, 5, 8)); p.ellipse(k, 50 - lift, 2.4, 2.4, lit(tin, f)); p.rect(k - 0.5, 49.5 - lift, 1, 1, dark); p.poly([[k - 2.6, 51 - lift], [k + 2.6, 51 - lift], [k + 4, foot - 2 - lift], [k - 4, foot - 2 - lift]], lit(bronze, f)); p.rect(k - 4, foot - 2 - lift, side ? 9 : 8, 3, lit(dark, f)); p.rect(k - 3, foot - 3 - lift, 6, 1, lit(hi, f)) }
    const arm = (a: Spot, b: Spot, c: Spot, f: number) => { rope(p, [a, b], 2.8, 2.6, lit(bronze, f)); rope(p, [b, c], 2.6, 3, lit(bronze, f)); p.ellipse(b[0], b[1], 2.8, 2.8, lit(tin, f)); p.rect(b[0] - 0.5, b[1] - 0.5, 1, 1, dark); p.rect(c[0] - 3, c[1], 7, 3, lit(dark, f)); p.rect(c[0] - 3, c[1] - 1, 7, 1, lit(hi, f)) }
    const guard = (x: number, y: number, dir: number, f = 1) => { for (const [u, v] of [[-4, -7], [1, -8], [5, -5]]) spike(p, [x + u * 0.5 * (dir || 1), y - 2], [x + u * (dir || 1), y + v], 3.4, lit(hex('#f0dcae'), f)); orb(p, x, y, 6.2, 4.8, lit(bronze, f)); p.rect(x - 5, y + 3, 10, 1, lit(dark, f)); rivets([[x - 4, y + 1], [x, y + 2], [x + 3, y + 1]]) }
    if (side) {
      for (const [u, v] of [[-4, 6], [-2, 9], [-6, 3]]) p.line(cx - 9, 41 + d, cx - 9 + u - s, 41 + v + d, dark, 2)
      leg(cx, s < 0 ? 2 : 0, 0.72, -s * 5); arm([cx + 3, 29 + d], [cx + 8 - s * 2, 35 + d], [cx + 13 - s * 2, 31 + d], 0.72); leg(cx - 1, s > 0 ? 2 : 0, 1, s * 5)
      orb(p, cx, 35 + d, 10.5, 10, bronze); p.line(cx - 9, 32 + d, cx + 8, 28 + d, dark); rivets([[cx - 7, 29 + d], [cx - 3, 28 + d], [cx - 8, 38 + d], [cx - 5, 42 + d]])
      p.ellipse(cx + 4.5, 39 + d, 6.6, 6, dark); p.ellipse(cx + 4.8, 39 + d, 5.4, 5, hole); eggs(cx + 4.6, 38.6 + d)
      // The hatch hangs open in front and flaps as it goes.
      { const v = step % 2 ? 2 : 0; p.poly([[cx + 10, 41 + d], [cx + 12, 42 + d], [cx + 18, 39 + d - v], [cx + 17, 37 + d - v]], bronze); p.line(cx + 11, 41 + d, cx + 17, 37 + d - v, hi); p.rect(cx + 10, 40 + d, 2, 2, tin) }
      const nod = step % 2 ? 1 : 0, x = cx + 9, y = 13 + d + nod
      for (let i = 0; i < 6; i++) { const t = i / 5; spike(p, [cx - 4 + t * 9, 27 + d - t * 17], [cx - 11 + t * 9, 23 + d - t * 19 + ((i + step) % 2)], 3, hex('#f0dcae')) }
      p.poly([[cx - 7, 30 + d], [cx + 8, 31 + d], [cx + 7, 22 + d], [x + 2, y + 2], [x - 1, y - 7], [cx + 1, 12 + d], [cx - 3, 19 + d]], bronze); p.poly([[cx + 4, 31 + d], [cx + 8, 31 + d], [cx + 7, 22 + d], [x + 2, y + 2], [x, y + 1], [cx + 4, 22 + d]], dark); p.line(cx - 3, 27 + d, cx + 3, 13 + d, hi); p.line(cx - 1, 28 + d, cx + 5, 15 + d, dark)
      p.poly([[x - 4, y - 7], [x - 3, y - 12], [x, y - 7]], bronze)
      p.poly([[x - 4, y - 7], [x + 3, y - 7], [x + 14, y], [x + 14, y + 3], [x + 3, y + 4], [x - 4, y + 2]], ball(bronze, x + 3, y - 2, 10, 6)); p.poly([[x + 1, y + 4], [x + 12, y + 7 + nod], [x + 10, y + 9 + nod], [x, y + 6]], bronze); p.poly([[x + 3, y + 3], [x + 14, y + 3], [x + 12, y + 7 + nod], [x + 3, y + 5]], hole); for (let u = 6; u < 14; u += 2) { p.rect(x + u, y + 3, 1, 2, WHITE); if (u < 12) p.rect(x + u, y + 5 + nod, 1, 1, WHITE) }
      p.rect(x + 1, y - 4, 3, 2, INK); p.rect(x + 2, y - 4, 1, 1, hex('#ffd24a')); p.rect(x + 12, y + 1, 1, 1, INK); p.ellipse(x - 1, y - 1, 2, 2, tin); p.line(x + 4, y - 6, x + 12, y - 1, hi)
      guard(cx - 1, 29 + d, 1); arm([cx - 1, 33 + d], [cx - 3 + s * 2, 39 + d], [cx + 2 + s * 4, 45 + d], 1); return
    }
    const e = back ? 1 : -1
    leg(cx - 6, s > 0 ? 3 : 0, back ? 0.85 : 1); leg(cx + 6, s < 0 ? 3 : 0, back ? 1 : 0.85)
    if (!back) for (const [u, v] of [[-10, -10], [-4, -15], [4, -15], [10, -10], [11, -4], [-11, -4]]) spike(p, [cx + u * 0.4, 14 + d], [cx + u, 16 + d + v + ((u + 20 + step) % 2)], 3.6, hex('#f0dcae'))
    arm([cx - 13, 30 + d], [cx - 16, 36 + d], [cx - 14, 43 + d + s], back ? 0.85 : 1); arm([cx + 13, 30 + d], [cx + 16, 36 + d], [cx + 14, 43 + d - s], back ? 1 : 0.8)
    orb(p, cx, 35 + d, 11.5, 10, bronze); guard(cx - 12, 27 + d, -1, 1); guard(cx + 12, 27 + d, 1, 0.86)
    if (back) {
      p.line(cx - 10, 32 + d, cx + 10, 32 + d, dark); p.line(cx, 33 + d, cx, 44 + d, dark); rivets([[cx - 8, 35 + d], [cx - 3, 36 + d], [cx + 3, 36 + d], [cx + 7, 35 + d], [cx - 6, 40 + d], [cx + 6, 40 + d]])
      for (const u of [-3, 0, 3]) p.line(cx + u * 0.5, 40 + d, cx + u - s * 2, 52 + d, u ? dark : lit(dark, 1.3), 2)
      p.poly([[cx - 8, 28 + d], [cx + 8, 28 + d], [cx + 4, 13 + d], [cx - 4, 13 + d]], slab(bronze, cx - 7, 14)); for (const g of [-1, 1]) p.poly([[cx + g * 5.5, 8 + d], [cx + g * 6, 2 + d], [cx + g * 1, 7 + d]], bronze); orb(p, cx, 11 + d, 6.4, 5.4, bronze); p.rect(cx - 6, 14 + d, 12, 1, dark)
      for (let i = 0; i < 5; i++) spike(p, [cx, 11 + i * 5 + d], [cx + ((i + step) % 2 ? 1.5 : -1.5), 5 + i * 5 + d], 4, i % 2 ? hex('#cbb283') : hex('#f0dcae')); return
    }
    p.ellipse(cx, 38 + d, 7.6, 6.4, dark); p.ellipse(cx, 38 + d, 6.4, 5.4, hole); eggs(cx, 38 + d); rivets([[cx - 9, 33 + d], [cx + 8, 33 + d], [cx - 6, 30 + d], [cx + 5, 30 + d]])
    { const v = step % 2, x = cx + e * 12; p.ellipse(x, 40 + d - v, 3.6, 5.6, dark); p.ellipse(x - 0.4, 40 + d - v, 2.6, 4.6, ball(bronze, x, 40, 3, 5)); p.rect(x - 1, 39 + d - v, 2, 2, hi); p.rect(cx + e * 8.4, 37 + d, 2, 2, tin) }
    p.poly([[cx - 8, 30 + d], [cx + 8, 30 + d], [cx + 5, 14 + d], [cx - 5, 14 + d]], slab(dark, cx - 7, 14))
    // The long face, and a grin that was cast in one piece.
    const y = 7 + d + (step % 2); for (const g of [-1, 1]) p.poly([[cx + g * 5, y + 2], [cx + g * 6, y - 5], [cx + g * 1.5, y]], g < 0 ? bronze : lit(bronze, 0.8))
    p.poly([[cx - 6, y], [cx + 6, y], [cx + 6, y + 7], [cx + 4, y + 14], [cx - 4, y + 14], [cx - 6, y + 7]], slab(bronze, cx - 6, 12)); p.rect(cx - 1, y, 2, 11, hi); p.ellipse(cx, y + 14.5, 5.4, 3.6, ball(bronze, cx, y + 14, 5, 4))
    for (const g of [-1, 1]) { const x = g < 0 ? cx - 5 : cx + 2; p.rect(x, y + 4, 3, 3, INK); p.rect(x + 1, y + 4, 1, 1, hex('#ffd24a')); p.rect(g < 0 ? cx - 3 : cx + 2, y + 12, 1, 2, INK) }
    p.rect(cx - 4, y + 16, 8, 3 + (step % 2), hole); for (let u = -4; u < 4; u += 2) p.rect(cx + u, y + 16, 1, 1 + (step % 2), WHITE); p.rect(cx - 4, y + 18 + (step % 2), 8, 1, hi)
  } },
} satisfies Record<string, Beast>
