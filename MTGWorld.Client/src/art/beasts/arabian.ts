import { hex, lit, type Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, GOLD, INK, legs, man, orb, sink, slab, WHITE } from './tools.ts'

type Pt = [number, number]
/** A round limb, horn or tail that bends once and tapers, darker along its lower side. */
function limb(p: Pixels, [a, b, c]: [Pt, Pt, Pt], r0: number, r1: number, f: RGB) {
  const n = 22, at = (t: number): Pt => [(1 - t) * (1 - t) * a[0] + 2 * t * (1 - t) * b[0] + t * t * c[0], (1 - t) * (1 - t) * a[1] + 2 * t * (1 - t) * b[1] + t * t * c[1]]
  for (const [off, grow, tone] of [[0, 0, 0.72], [-0.6, -0.5, 1]]) for (let i = 0; i <= n; i++) { const t = i / n, r = Math.max(0.6, r0 + (r1 - r0) * t + grow), [x, y] = at(t); p.ellipse(x + off, y + off, r, r, tone === 1 ? f : lit(f, tone)) }
  return at
}

/** Arabian Nights. */
export const ARABIAN = {
  /** A great sea-green brute with horns out to either side, a ring in his nose, a grin, and somebody small between finger and thumb. */
  juzamDjinn: { w: 66, h: 54, body: 39, paint(p, view, step) {
    const cx = view === 'side' ? 28 : 33, foot = 52, skin = hex('#2f8f72'), pale = hex('#6fc7a4'), dim = lit(skin, 0.66), vest = hex('#3b3f58'), pants = hex('#5b4a63'), side = view === 'side', back = view === 'back', s = legs(step), hip = foot - 9, top = hip - 16 + sink(step), w = side ? 18 : 27, l = cx - w / 2, dark = hex('#174a44')
    const m = back ? 1 : -1 // The side of the picture his right hand is on.
    if (side) { p.rect(cx - 6 - s * 3, hip, 8, 9 - (s > 0 ? 1 : 0), lit(pants, 0.7)); p.rect(cx - 4 - s * 4, foot - 1 - (s > 0 ? 1 : 0), 10, 2, dim); p.rect(cx - 5 + s * 3, hip, 9, 9 - (s < 0 ? 1 : 0), pants); p.rect(cx - 5 + s * 3, foot - 1 - (s < 0 ? 1 : 0), 11, 2, skin) }
    else for (const d of [-1, 1]) { const up = d === s ? 2 : 0; p.rect(cx + (d < 0 ? -11 : 1), hip, 10, 8 - up, d < 0 ? pants : lit(pants, 0.78)); p.rect(cx + (d < 0 ? -12 : 1), foot - 1 - up, 11, 2, d < 0 ? skin : dim) }
    if (side) limb(p, [[cx + 5, top + 4], [cx + 9, top + 9], [cx + 8 - s * 2, top + 15]], 3, 2.8, dim)
    p.poly([[l, top + 3], [l + 4, top], [l + w - 4, top], [l + w, top + 3], [l + w - 3, hip + 1], [l + 3, hip + 1]], slab(back ? vest : skin, l, w))
    if (!back) {
      p.poly([[l, top + 3], [l + 4, top], [l + (side ? 10 : 9), top], [l + (side ? 9 : 6), hip + 1], [l + 3, hip + 1]], vest)
      if (!side) { p.poly([[l + w, top + 3], [l + w - 4, top], [l + w - 9, top], [l + w - 6, hip + 1], [l + w - 3, hip + 1]], lit(vest, 0.74)); p.rect(cx - 5, top + 8, 4, 1, pale); p.rect(cx + 2, top + 8, 3, 1, dim); p.rect(cx, top + 10, 1, 4, dim) }
    } else p.rect(cx, top + 3, 1, 12, lit(vest, 0.7))
    p.rect(l + 3, hip - 1, w - 6, 2, hex('#8a6a3c'))
    // The hand he has free.
    if (!side) { const a = limb(p, [[cx - m * 12, top + 4], [cx - m * 20, top + 8], [cx - m * 17, top + 15 - s]], 4, 3, back ? skin : dim)(1); orb(p, a[0], a[1] + 1, 4, 3.6, back ? skin : lit(skin, 0.84)) }
    // Horns, and the band on one of them.
    const hx = cx + (side ? 5 : 0), hy = top - 7, horn = hex('#46597f'), band = hex('#b08a4a')
    const horns = () => {
      for (const d of side ? [1, -1] : [-1, 1]) {
        const far = side && d > 0, q: [Pt, Pt, Pt] = side ? far ? [[hx + 3, hy - 7], [hx + 10, hy - 9], [hx + 11, hy - 16]] : [[hx - 5, hy - 5], [hx - 19, hy - 6], [hx - 17, hy - 17]] : [[cx + d * 7, hy - 3], [cx + d * 21, hy - 1], [cx + d * 26, hy - 15]]
        const at = limb(p, q, far ? 2.6 : side ? 4.2 : 4.4, 0.8, far ? lit(horn, 0.7) : horn)
        for (const t of [0.12, 0.62]) { const [x, y] = at(t); if (!far) p.rect(x - 1, y - 3 + t * 2, 2, 1, hex('#a9bcd8')) }
        if (side ? !far : d === m) { const [x, y] = at(0.42); p.rect(x - 1.5, y - 3.4, 3, 7, band); p.rect(x - 1.5, y - 3.4, 1, 6, lit(band, 1.4)) }
      }
    }
    if (!side) horns()
    if (!side) for (const d of [-1, 1]) p.poly([[cx + d * 7, hy - 1], [cx + d * 14, hy + 3], [cx + d * 7, hy + 5]], d < 0 ? skin : dim)
    orb(p, hx, hy, side ? 8.5 : 9.5, 9.4, skin); if (!back) p.rect(hx - (side ? 3 : 7), hy + 2, side ? 12 : 14, 6, ball(skin, hx, hy, 9, 9))
    if (back) { p.rect(cx - 4, hy - 5, 7, 1, pale); p.rect(cx - 5, hy + 6, 10, 1, dim); p.rect(cx - 4, hy + 3, 8, 1, dim); p.rect(cx - 7, hy - 2, 1, 4, dim); p.rect(cx + 6, hy - 2, 1, 4, dim) }
    else {
      const eye = hex('#ffd9c4'), pink = hex('#e8604a'), ivory = hex('#efe3bd'), ring = hex('#c07a26'), g = side ? hx + 4 : cx
      if (side) horns()
      p.rect(g - 4, hy - 7, 6, 1, pale)
      if (side) { p.line(g - 1, hy - 4, g + 4, hy - 2, dark, 2); p.rect(g + 1, hy - 1, 3, 1, eye); p.rect(g + 3, hy - 1, 1, 1, pink); p.rect(g + 4, hy - 1, 3, 4, skin); p.rect(g + 5, hy - 1, 2, 1, pale); p.rect(g - 3, hy + 3, 9, 4, dark); p.rect(g - 2, hy + 3, 8, 1, ivory); p.rect(g - 1, hy + 5, 7, 1, ivory); p.set(g - 4, hy + 2, dark); for (const u of [0, 2, 4]) p.rect(g + u, hy + 3, 1, 3, dark); p.rect(g + 6, hy + 2, 2, 1, ring); p.rect(g + 7, hy + 3, 1, 2, ring); p.rect(g + 5, hy + 5, 2, 1, ring); p.rect(g + 1, hy + 8, 2, 3, dark); p.poly([[hx - 6, hy], [hx - 10, hy + 5], [hx - 3, hy + 4]], lit(skin, 1.15)) }
      else {
        for (const d of [-1, 1]) { p.line(cx + (d < 0 ? -7 : 6), hy - 4, cx + (d < 0 ? -2 : 1), hy - 2, dark, 1); p.line(cx + (d < 0 ? -7 : 6), hy - 3, cx + (d < 0 ? -2 : 1), hy - 1, dark, 1); p.rect(cx + (d < 0 ? -6 : 3), hy - 1, 3, 1, eye); p.rect(cx + (d < 0 ? -4 : 3), hy - 1, 1, 1, pink) }
        p.rect(cx - 3, hy + 1, 6, 1, lit(skin, 1.2)); p.rect(cx - 2, hy - 1, 4, 2, lit(skin, 1.2)); p.rect(cx - 7, hy + 3, 14, 4, dark); p.set(cx - 8, hy + 2, dark); p.set(cx + 7, hy + 2, dark); p.rect(cx - 6, hy + 3, 12, 1, ivory); p.rect(cx - 5, hy + 4, 10, 2, ivory); for (let u = -5; u < 6; u += 2) p.rect(cx + u, hy + 3, 1, 3, lit(ivory, 0.62))
        p.rect(cx - 1, hy + 2, 2, 1, dark); p.rect(cx - 2, hy + 1, 1, 3, GOLD); p.rect(cx + 1, hy + 1, 1, 3, ring); p.rect(cx - 1, hy + 4, 2, 1, GOLD); p.rect(cx - 1, hy + 3, 2, 1, dark); p.rect(cx - 1, hy + 8, 2, 3, dark)
      }
    }
    // Finger and thumb, and whom they have by the collar.
    const kick = step % 4, gx = side ? cx + 23 : cx + m * 24, gy = top + (side ? 5 : 1) + (step % 2)
    limb(p, [[side ? cx : cx + m * 11, top + 4], [side ? cx + 9 : cx + m * 18, top + 7], [gx - (side ? 3 : m * 3), gy - 2]], 4.2, 3, lit(skin, 1.06)); orb(p, gx - (side ? 2 : m * 2), gy - 2, 4, 3.4, lit(skin, 1.1)); p.rect(gx - 2, gy + 1, 1, 3, pale); p.rect(gx + 1, gy + 1, 1, 3, skin)
    const flesh = hex('#e8b48e'), sway = [0, 1, 0, -1][kick], y = gy + 4
    p.rect(gx - 1 + sway, y - 1, 3, 3, flesh); p.rect(gx - 1 + sway, y - 2, 3, 2, hex('#2b4a8a')); p.rect(gx - 1 + sway, y + 2, 3, 4, hex('#3b6fc4')); p.rect(gx + (kick === 1 ? 2 : 1) + sway, y + (kick % 2 ? 1 : 3), 3, 1, flesh); p.rect(gx - 4 + sway, y + (kick % 2 ? 3 : 1), 3, 1, flesh)
    p.line(gx - 1 + sway, y + 6, gx - 2 + sway - (kick % 2), y + 10 - (kick === 1 ? 2 : 0), hex('#c9a8e0'), 2); p.line(gx + 1 + sway, y + 6, gx + 2 + sway + (kick % 2), y + 10 - (kick === 3 ? 2 : 0), hex('#a888c8'), 2)
  } },

  /** Lean and pale green, all elbows and knees: a black tail of hair, a yellow tunic with a red hem and sash, beads, and a vine to swing on. */
  erhnamDjinn: { w: 56, h: 46, body: 32, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = side ? 25 : 28, foot = 44, skin = hex('#93c4a8'), dim = lit(skin, 0.68), cloth = hex('#f0b63c'), red = hex('#d23c34'), black = hex('#251f38'), s = legs(step), dip = sink(step), hip = foot - 13 + dip, top = hip - 11, f = [0, 1, 2, 1][step % 4]
    const vine = (x: number, y: number) => { const g = hex('#4f7a38'), leaf = hex('#8cc04a'); p.line(x, y - 5, x, y + 3, g); for (let i = 0; i < 12; i++) { const u = x + Math.sin(i * 0.5 + f * 0.5) * 1.6; p.set(u, y + 3 + i, g); if (i % 3 === 1) p.rect(u + (i % 2 ? 1 : -2), y + 3 + i, 2, 2, i % 2 ? leaf : lit(leaf, 0.8)) } p.rect(x - 2, y - 5, 2, 2, leaf); p.rect(x + 1, y - 4, 2, 2, lit(leaf, 0.8)) }
    const claw = (x: number, y: number, d: number, c: RGB) => { orb(p, x, y, 2.4, 2.2, c); for (let i = -1; i < 2; i++) p.line(x + i * 1.6 + d, y + 1, x + i * 2.2 + d * 2, y + 4 + (i + step) % 2, c) }
    const beads = (x: number, y: number, n: number) => { for (let i = 0; i < n; i++) p.set(x + i, y, i % 2 ? GOLD : red) }
    const zig = (x: number, y: number, n: number) => { for (let i = 0; i < n; i++) p.set(x + i, y + (i % 2), red) }
    if (side) {
      const hx = cx + 10, hy = top - 1
      vine(cx - 13, top - 5); limb(p, [[cx + 1, top + 2], [cx - 9, top + 4], [cx - 13, top - 4]], 2, 1.6, dim); orb(p, cx - 12.5, top - 5, 2.4, 2.4, lit(skin, 0.86)); beads(cx - 14, top - 1, 4)
      limb(p, [[cx - 2, hip], [cx + 3 - s * 7, hip + 4], [cx - 3 - s * 8, foot - 1 - (s > 0 ? 3 : 0)]], 3, 1.6, dim); p.rect(cx - 3 - s * 8, foot - (s > 0 ? 3 : 0), 5, 2, dim)
      limb(p, [[cx - 1, hip], [cx + 6 + s * 7, hip + 3], [cx - 1 + s * 8, foot - 1 - (s < 0 ? 3 : 0)]], 3.4, 1.8, skin); p.rect(cx - 1 + s * 8, foot - (s < 0 ? 3 : 0), 5, 2, skin); beads(cx - 3 + s * 8, foot - 3 - (s < 0 ? 3 : 0), 5)
      for (const [v, c] of [[5, lit(red, 0.78)], [0, red]] as [number, RGB][]) for (let i = 0; i < 14 - v; i++) p.rect(cx - 6 - i, hip - 3 + i * v * 0.12 + Math.sin(i * 0.55 - step * 1.57) * i * 0.13, 1, i > 11 - v ? 1 : 2, c)
      p.poly([[cx - 6, hip - 3], [cx + 3, hip - 5], [cx + 6, hip + 3], [cx - 6, hip + 4]], slab(cloth, cx - 6, 12)); zig(cx - 6, hip + 2, 12)
      p.poly([[cx - 5, hip - 2], [cx - 2, top + 1], [cx + 5, top - 1], [cx + 9, top + 5], [cx + 4, hip - 2]], skin); p.poly([[cx - 5, hip - 2], [cx - 2, top + 1], [cx + 4, top - 1], [cx + 2, hip - 2]], cloth); p.line(cx + 4, top, cx + 2, hip - 2, red, 1); p.line(cx - 5, hip - 3, cx + 4, hip - 3, red); p.line(cx - 5, hip - 2, cx + 4, hip - 2, red)
      for (let i = 0; i < 16; i++) p.set(cx + 10.5 + Math.cos(i / 16 * 6.28) * 4.6, top + 7.5 + dip + Math.sin(i / 16 * 6.28) * 3.4, i % 2 ? hex('#fff0c4') : red)
      limb(p, [[cx + 4, top + 3], [cx + 9, top + 12], [cx + 16, top + 8 - s]], 2.6, 1.6, skin); beads(cx + 12, top + 8 - s, 3); claw(cx + 18, top + 7 - s, 0, skin)
      orb(p, hx, hy, 5, 5.2, skin); limb(p, [[hx - 2, hy - 6], [hx - 8, hy - 11], [hx - 12, hy - 4 + f * 1.5]], 2, 0.7, black)
      p.rect(hx - 5, hy - 4, 7, 3, black); p.rect(hx - 4, hy - 6, 6, 2, black); p.rect(hx - 5, hy - 2, 3, 3, black); p.rect(hx - 3, hy - 7, 3, 1, GOLD); p.rect(hx - 2, hy + 1, 1, 2, red); p.rect(hx - 2, hy + 3, 1, 1, GOLD)
      p.line(hx + 1, hy - 2, hx + 4, hy - 1, INK); p.rect(hx + 3, hy, 1, 1, WHITE); p.rect(hx + 4, hy, 1, 1, INK); p.rect(hx + 5, hy, 2, 2, skin); p.set(hx + 6, hy + 2, skin); p.rect(hx + 1, hy + 3, 4, 1, hex('#5a1f2c')); p.set(hx + 1, hy + 2, hex('#5a1f2c'))
      return
    }
    const m = back ? -1 : 1 // The arm overhead is his left.
    for (const d of [-1, 1]) { const up = d === s ? 3 : 0, c = d < 0 ? skin : dim; limb(p, [[cx + d * 3, hip + 1], [cx + d * 13, hip + 3 - up], [cx + d * 7, foot - 1 - up]], 3.2, 1.7, c); p.rect(cx + d * 7 - (d < 0 ? 4 : 1), foot - up, 5, 2, c); beads(cx + d * 7 - 2, foot - 3 - up, 4) }
    vine(cx + m * 15, top - 9 + dip)
    p.poly([[cx - 7, top], [cx + 7, top], [cx + 5, hip], [cx - 5, hip]], slab(skin, cx - 7, 14))
    p.poly([[cx + m * 7, top], [cx + m, top], [cx - m * 5, hip - 3], [cx - m * 5, hip], [cx + m * 5, hip]], slab(cloth, cx - 7, 14)); p.line(cx + m, top, cx - m * 5, hip - 4, red, 1)
    p.poly([[cx - 6, hip - 1], [cx + 6, hip - 1], [cx + 8, hip + 5], [cx - 8, hip + 5]], slab(cloth, cx - 8, 16)); zig(cx - 7, hip + 3, 14); p.rect(cx - 6, hip - 3, 12, 2, red)
    for (const u of [0, 2]) p.line(cx - m * (3 - u), hip - 1, cx - m * (4 - u) - (f - 1), hip + 7 - u, u ? lit(red, 0.76) : red, 2)
    limb(p, [[cx + m * 7, top + 2], [cx + m * 14, top + 1], [cx + m * 15, top - 7 + dip]], 2.4, 1.7, back ? skin : dim); orb(p, cx + m * 15 + 0.5, top - 8 + dip, 2.4, 2.4, back ? skin : lit(skin, 0.86)); beads(cx + m * 15 - 2, top - 4 + dip, 4)
    limb(p, [[cx - m * 7, top + 2], [cx - m * 14, top + 2], [cx - m * 17, top + 9 - s]], 2.6, 1.7, back ? dim : skin); beads(cx - m * 17 - 2, top + 8 - s, 4); claw(cx - m * 17, top + 11 - s, 0, back ? dim : skin)
    const hx = cx, hy = top - 5
    limb(p, [[hx, hy - 6], [hx + m * 6, hy - 10], [hx + m * 10, hy - 3 + f]], 1.9, 0.8, black)
    for (const d of [-1, 1]) p.poly([[hx + d * 4, hy - 1], [hx + d * 8, hy - 3], [hx + d * 4, hy + 2]], d < 0 ? skin : dim)
    orb(p, hx, hy, 5.2, 5.8, skin); p.rect(hx - 4, hy - 5, 8, 2, black); p.rect(hx - 2, hy - 6, 4, 1, black); p.rect(hx - 2, hy - 7, 4, 1, GOLD)
    if (back) { p.rect(hx - 5, hy - 4, 10, 6, black); p.rect(hx - 4, hy + 2, 8, 1, black); beads(hx - 4, hy + 6, 8); return }
    p.rect(hx - 5, hy - 3, 2, 3, black); p.rect(hx + 3, hy - 3, 2, 3, black); p.rect(hx - 1, hy - 3, 2, 1, black)
    p.line(hx - 4, hy - 2, hx - 2, hy - 1, INK); p.line(hx + 3, hy - 2, hx + 1, hy - 1, INK); p.rect(hx - 4, hy, 2, 1, WHITE); p.rect(hx + 2, hy, 2, 1, WHITE); p.set(hx - 3, hy, INK); p.set(hx + 2, hy, INK); p.rect(hx - 1, hy, 2, 3, lit(skin, 1.3)); p.rect(hx - 3, hy + 3, 6, 1, hex('#5a1f2c')); p.set(hx - 4, hy + 2, hex('#5a1f2c')); p.set(hx + 3, hy + 2, hex('#5a1f2c'))
    for (const d of [-6, 5]) { p.rect(hx + d, hy + 2, 1, 2, red); p.set(hx + d, hy + 4, GOLD) }
    for (let i = 0; i < 11; i++) p.set(hx - 5 + i, top + Math.round(Math.sin(i / 10 * Math.PI) * (4 + dip)), i % 2 ? hex('#fff0c4') : hex('#a02434'))
  } },

  /** Poured out of a silver jug: a whirl of water for a waist, long claws, wild white hair, and a mouth for each side of his face. */
  serendibEfreet: { w: 56, h: 54, body: 40, flies: true, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = 28, foot = 52, skin = hex('#dd9060'), dim = lit(skin, 0.7), pale = hex('#f0d79a'), wrap = hex('#c8302c'), water = hex('#5f9fe0'), foam = hex('#e4f3ff'), t = step % 4, a = t * 1.57, top = 19 + (t % 2), waist = top + 14, w = side ? 13 : 23, m = back ? 1 : -1
    const silver = hex('#c3d0e4'), jy = foot - 3
    // The jug on its side, and what comes out of it.
    const mouth = cx - (side ? 6 : 5)
    orb(p, cx + 2, jy, 6.5, 3.8, silver); p.rect(cx - 5, jy - 2, 4, 4, silver); p.rect(cx - 7, jy - 3, 2, 6, lit(silver, 0.78)); p.line(cx + 5, jy - 4, cx + 9, jy - 7, silver, 2); p.line(cx + 9, jy - 7, cx + 13, jy - 5, silver, 2); p.line(cx + 12, jy - 5, cx + 11, jy + 1, lit(silver, 0.75), 2); p.line(cx + 11, jy + 1, cx + 7, jy + 1, lit(silver, 0.75), 2); p.rect(cx, jy - 3, 4, 1, WHITE); p.rect(cx - 1, jy, 6, 1, water)
    for (let i = 0; i <= 14; i++) { const k = i / 14, x = mouth - 2 + Math.sin(k * 3.1) * -3 + k * (cx - mouth + 2) + Math.sin(a + k * 6) * 0.9; p.ellipse(x, jy - 1 - k * (jy - 2 - waist), 1.2 + k * k * 2.6, 1.2, (i + t) % 4 < 2 ? water : foam) }
    const hx = cx + (side ? 3 : 0), hy = top - 7, white = hex('#dff3f5'), shade = hex('#a5cfd8')
    const mane = () => {
      orb(p, hx - (side ? 4 : 0), hy + 1, side ? 7 : 11, 8.5, white)
      for (const d of side ? [-1] : [-1, 1]) for (let i = 0; i < 4; i++) { const y = hy - 5 + i * 4, q = Math.sin(a + i * 1.7) * 2; limb(p, [[hx + d * 5, y], [hx + d * (13 + i % 2 * 2), y - 4 + q], [hx + d * (18 - i % 2 * 3), y + 2 - q]], 2.2, 0.6, i % 2 ? shade : white) }
    }
    if (!back) mane()
    const arm = (d: number, right: boolean, c: RGB) => {
      // His right hand hangs open with its long nails; his left ends in a silver hook.
      const sx = side ? cx + (right ? 0 : 2) : cx + d * 10, wag = Math.sin(a + (right ? 0 : 2)), ex = side ? cx + (right ? 2 : 9) : cx + d * 19, hx2 = side ? cx + (right ? 12 : 15) : cx + d * (right ? 18 : 17), hy2 = right ? top + (side ? 11 : 14) + wag : top + 12 + wag
      limb(p, [[sx, top + 3], [ex, top + 5], [hx2, hy2]], side ? 3.4 : 4, 2.4, c); p.rect(hx2 - 3, hy2 - 4, 6, 4, slab(wrap, hx2 - 3, 6)); p.rect(hx2 - 3, hy2 - 3, 6, 1, lit(wrap, 0.65)); orb(p, hx2, hy2 + 1.5, 3, 2.6, c)
      const nail = hex('#7a3b34')
      if (right) for (let i = -1; i < 3; i++) { const u = hx2 - 1 + i * 2, long = 6 - Math.abs(i) + (i + t) % 2; p.rect(u, hy2 + 2, 1, long, i % 2 ? c : lit(c, 1.15)); p.rect(u, hy2 + 2 + long, 1, 2, nail) }
      else { const e = side ? 1 : -d; const q: [Pt, Pt, Pt] = [[hx2 + e, hy2 + 2], [hx2 + e * 5, hy2 - 3], [hx2 + e * (side ? 10 : 12), hy2 - (side ? 3 : 4)]]; const at = limb(p, q, 2.4, 0.7, hex('#eef4ff')); for (let i = 2; i < 11; i++) { const [x, y] = at(i / 12); p.rect(x - 0.5, y + 1.6 - i * 0.14, 1, 1, hex('#4a7fc8')) } }
    }
    if (side) arm(1, false, dim); else if (back) arm(-1, false, skin)
    p.poly([[cx - w / 2, top + 1], [cx - w / 2 + 3, top - 1], [cx + w / 2 - 3, top - 1], [cx + w / 2, top + 1], [cx + w / 2 - 3, waist], [cx - w / 2 + 3, waist]], slab(skin, cx - w / 2, w))
    if (!back) { const c = cx + (side ? 3 : 0); p.rect(c, top + 1, 1, waist - top - 1, dim); p.rect(c - (side ? 3 : 7), top + 6, side ? 7 : 15, 1, dim); p.rect(c - 3, top + 9, 7, 1, dim); if (!side) p.rect(cx - 7, top + 2, 4, 1, lit(skin, 1.35)) } else p.rect(cx, top + 3, 1, 9, dim)
    // The whirlpool he ends in.
    const rx = side ? 7.5 : 10.5
    for (const [k, c] of [[1, foam], [0.82, water], [0.6, foam], [0.4, water]] as [number, RGB][]) p.ellipse(cx + (k < 1 ? Math.cos(a) * 0.8 : 0), waist + 1, rx * k, 3.4 * k + 0.3, c)
    for (const q of [0, 2.1, 4.2]) p.rect(cx + Math.cos(a + q) * rx * 0.7 - 1, waist + 1 + Math.sin(a + q) * 2, 3, 1, foam)
    if (!side) { if (!back) arm(-1, true, skin); arm(1, m > 0, dim) } else arm(1, true, lit(skin, 1.08))
    // A long bald head with an eye to spare.
    if (!side) for (const d of [-1, 1]) p.poly([[hx + d * 4, hy + 1], [hx + d * 8, hy - 5], [hx + d * 4, hy - 2]], hex(d < 0 ? '#dca765' : '#b98048'))
    orb(p, hx, hy - 1, 5.2, 7, pale); p.rect(hx - 4, hy + 2, 8, 5, ball(pale, hx, hy, 5, 7))
    if (back) { mane(); orb(p, hx, hy - 4, 4.6, 4, pale); return }
    const blood = hex('#a02430')
    if (side) { p.poly([[hx - 2, hy + 1], [hx - 5, hy - 6], [hx, hy - 1]], lit(pale, 0.8)); p.rect(hx + 3, hy - 5, 2, 2, hex('#d070a0')); p.rect(hx + 1, hy - 2, 4, 1, INK); p.rect(hx + 3, hy - 1, 2, 1, hex('#ff5a4a')); orb(p, hx + 2.5, hy + 3.5, 3, 3, pale); p.rect(hx + 1, hy + 2, 3, 4, blood); p.rect(hx + 1, hy + 2, 3, 1, WHITE); p.rect(hx + 2, hy + 4, 1, 1, INK) }
    else {
      p.rect(hx - 1, hy - 6, 2, 2, hex('#d070a0')); p.set(hx - 1, hy - 6, WHITE); p.line(hx - 4, hy - 3, hx - 2, hy - 2, INK); p.line(hx + 3, hy - 3, hx + 1, hy - 2, INK); p.rect(hx - 4, hy - 1, 2, 1, hex('#ff5a4a')); p.rect(hx + 2, hy - 1, 2, 1, hex('#ff5a4a'))
      for (const d of [-4, 1]) { p.rect(hx + d, hy + 2, 3, 4, blood); p.rect(hx + d, hy + 2, 3, 1, WHITE); p.rect(hx + d + 1, hy + 4, 1, 1, INK) }
    }
  } },

  /** A black gorilla on his knuckles: a tall brow, ember eyes, a silver back, and a bit of the forest still on him. */
  kirdApe: { w: 50, h: 46, body: 32, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = side ? 23 : 25, foot = 44, fur = hex('#34344a'), sheen = hex('#66708c'), deep = hex('#1d1b2a'), grey = hex('#7b7f92'), silver = hex('#dcdde2'), s = legs(step), dip = sink(step), leaf = hex('#7dbb45')
    const arm = (x: number, y: number, x1: number, up: number, c: RGB, out = 0) => { limb(p, [[x, y], [x + (x1 - x) * 0.5 + out, y + 7], [x1, foot - 3 - up]], 5, 3.6, c); p.rect(x1 - 4, foot - 2 - up, 8, 3, deep); p.rect(x1 - 3, foot - 2 - up, 5, 1, grey) }
    const sprig = (x: number, y: number) => { p.line(x, y, x + 2, y - 3, hex('#6b4a2c')); p.rect(x + 1, y - 5, 2, 2, leaf); p.rect(x + 3, y - 4, 3, 2, lit(leaf, 0.8)); p.rect(x - 2, y - 3, 3, 2, lit(leaf, 1.2)) }
    if (side) {
      const y = foot - 19 + dip
      arm(cx + 8, y + 1, cx + 10 - s * 4, s > 0 ? 2 : 0, deep); limb(p, [[cx - 9, y + 9], [cx - 4 - s * 2, y + 12], [cx - 8 - s * 3, foot - 2]], 4.4, 3, deep); p.rect(cx - 11 - s * 3, foot - 1, 8, 2, deep)
      orb(p, cx - 7, y + 6, 9, 8, fur); orb(p, cx + 3, y, 11.5, 9.5, fur); p.poly([[cx - 15, y + 3], [cx - 3, y - 7], [cx + 5, y + 6], [cx - 8, y + 12]], fur)
      for (let i = 0; i < 15; i++) { const u = cx - 16 + i, long = 5 + (i * 5) % 4 + Math.min(i, 14 - i) * 0.4, v = y + 5 - i * 0.85; p.rect(u, v, 1, long, silver); p.rect(u, v + long - 2, 1, 3, hex('#9fa4b8')) }
      limb(p, [[cx - 10, y + 9], [cx - 6 + s * 2, y + 13], [cx - 10 + s * 3, foot - 2]], 5, 3.4, fur); p.rect(cx - 13 + s * 3, foot - 1, 9, 2, deep)
      arm(cx + 6, y + 1, cx + 6 + s * 4, s < 0 ? 2 : 0, lit(fur, 1.1))
    } else {
      const y = foot - 18 + dip
      for (const d of [-1, 1]) { p.rect(cx + d * 6 - 4, y + 10, 8, foot - y - 10, d < 0 ? fur : deep); p.rect(cx + d * 6 - 4, foot - 1, 8, 2, deep) }
      orb(p, cx, y + 5, 11, 10, back ? fur : deep); orb(p, cx, y, 15, 8.5, fur)
      if (back) for (let i = -10; i < 10; i++) { const u = Math.abs(i + 0.5), a = Math.round(y - 3 + u * u * 0.04), b = Math.round(y + 11 - u * u * 0.05 - [0, 1, 2, 1][(i + 12) % 4]); p.rect(cx + i, a, 1, b - a, i > 5 ? hex('#bfc3d0') : silver); p.rect(cx + i, b - 2, 1, 2, hex('#a3a8bb')); if (i === -1) p.rect(cx + i, a + 2, 1, 7, hex('#bfc3d0')) }
      arm(cx - 13, y + 1, cx - 14, s > 0 ? 2 : 0, lit(fur, 1.1), -4); arm(cx + 13, y + 1, cx + 14, s < 0 ? 2 : 0, lit(fur, 0.8), 4)
    }
    const hx = cx + (side ? 14 : 0), hy = foot - (back ? 27 : 23) + dip
    // The crest of the skull, then the bare face.
    orb(p, hx - (side ? 2 : 0), hy - 4, side ? 7 : 7.6, 7.4, fur); orb(p, hx, hy + 1, side ? 7 : 8.4, 7, fur); p.rect(hx - (side ? 6 : 4), hy - 10, 6, 1, sheen)
    sprig(hx + (side ? -3 : back ? -4 : 3), hy - 10)
    if (back) return
    const eye = hex('#ff6a2a')
    if (side) { p.rect(hx + 1, hy - 3, 6, 5, deep); p.rect(hx + 1, hy - 4, 7, 1, sheen); p.rect(hx + 4, hy - 2, 2, 2, eye); p.rect(hx + 3, hy + 2, 7, 5, grey); p.rect(hx + 8, hy + 2, 1, 1, INK); p.rect(hx + 5, hy + 5, 5, 1, INK); p.rect(hx + 5, hy + 1, 4, 1, grey); p.rect(hx - 3, hy - 1, 2, 3, grey) }
    else { p.rect(hx - 6, hy - 3, 12, 5, deep); p.rect(hx - 6, hy - 4, 12, 1, sheen); p.rect(hx - 4, hy - 1, 2, 2, eye); p.rect(hx + 2, hy - 1, 2, 2, eye); p.rect(hx - 4, hy + 2, 8, 6, grey); p.rect(hx - 5, hy + 4, 10, 3, grey); p.rect(hx - 2, hy + 1, 4, 1, grey); p.rect(hx - 2, hy + 3, 1, 1, INK); p.rect(hx + 1, hy + 3, 1, 1, INK); p.rect(hx - 3, hy + 6, 6, 1, INK) }
  } },

  /** An ordinary man in a splendid turban, swinging an emerald, who has not noticed the arrow. */
  aliFromCairo: { w: 36, h: 44, body: 32, paint(p, view, step) {
    const cx = 18, foot = 42, coat = hex('#3a3d66'), rose = hex('#b8443f'), skin = hex('#c98a5c'), navy = hex('#3a3566'), m = man(p, { cx, foot, view, step, skin, body: coat, legs: hex('#d8c49a'), trim: hex('#c99a35'), bw: 12, torso: 9, leg: 6, eye: null, bare: 'near' }), { side, back, top, hip, s } = m, hx = m.hx, hy = m.hy - 3
    // Speckled coat, open over the waistcoat, and a high white collar.
    p.rect(m.l, hip, m.r - m.l, 3, slab(coat, m.l, m.r - m.l))
    if (!back) { const x = side ? cx + 1 : cx - 2; p.rect(x, top + 1, side ? 3 : 4, 8, rose); p.rect(x + (side ? 1 : 2), top + 3, 1, 1, INK); p.rect(x + (side ? 1 : 2), top + 5, 1, 1, INK); if (!side) p.rect(x, hip, 4, 3, hex('#d8c49a')) }
    for (const [u, v] of [[1, 2], [2, 6], [8, 3], [7, 7], [1, 9], ...(back ? [[4, 4], [5, 8]] : [])]) if (u < m.r - m.l) p.set(m.l + u, top + v, hex('#8f9ad0'))
    p.rect(hx + (side ? 0 : -1), hy + 1, side ? 9 : 10, 8, skin); p.rect(hx + (side ? 1 : 0), hy + 9, 8 - (side ? 1 : 0), 1, lit(skin, 0.8)); if (!side) p.rect(hx + 7, hy + 1, 2, 8, lit(skin, 0.82))
    if (back) p.rect(hx - 1, hy + 3, 10, 5, slab(hex('#2a1c22'), hx - 1, 10))
    p.rect(hx + (side ? 1 : 0), top - 1, side ? 6 : 8, 2, WHITE)
    const shoe = hex('#8a3a34'); if (side) { p.rect(cx - 2 - s * 2, foot - 1 - (s > 0 ? 1 : 0), 4, 1, lit(shoe, 0.7)); p.rect(cx - 1 + s * 2, foot - 1 - (s < 0 ? 1 : 0), 4, 1, shoe); p.set(cx + 3 + s * 2, foot - 2 - (s < 0 ? 1 : 0), shoe) } else { p.rect(cx - 5, foot - 2 - (s > 0 ? 2 : 0), 5, 2, shoe); p.rect(cx, foot - 2 - (s < 0 ? 2 : 0), 5, 2, lit(shoe, 0.75)) }
    if (!back) {
      const hairy = hex('#2a1c22'), lid = lit(skin, 0.72)
      if (side) { p.rect(hx + 5, hy + 2, 3, 1, hairy); p.rect(hx + 5, hy + 3, 3, 1, lid); p.rect(hx + 5, hy + 4, 2, 1, WHITE); p.set(hx + 6, hy + 4, INK); p.rect(hx + 9, hy + 4, 1, 2, lit(skin, 1.15)); p.rect(hx + 5, hy + 6, 4, 1, hairy); p.rect(hx + 4, hy + 5, 1, 1, hairy); p.rect(hx + 7, hy + 8, 1, 2, hairy); p.rect(hx + 2, hy + 4, 1, 2, lid) }
      else { p.rect(hx, hy + 2, 3, 1, hairy); p.rect(hx + 5, hy + 1, 3, 1, hairy); for (const u of [0, 5]) { p.rect(hx + u, hy + 3, 3, 1, lid); p.rect(hx + u, hy + 4, 3, 1, WHITE); p.set(hx + u + 1, hy + 4, INK) } p.rect(hx + 3, hy + 4, 2, 2, lit(skin, 1.18)); p.rect(hx + 1, hy + 6, 6, 1, hairy); p.set(hx, hy + 5, hairy); p.set(hx + 7, hy + 5, hairy); p.rect(hx + 3, hy + 7, 2, 1, lid); p.rect(hx + 3, hy + 8, 2, 2, hairy) }
    }
    // The turban, wound in white and navy about a red cap.
    const tx = hx + 4, ty = hy - 4
    p.rect(tx - 3, ty - 8, 6, 4, slab(hex('#c23a34'), tx - 3, 6))
    p.ellipse(tx, ty, 8.4, 5.6, (x, y) => { const k = ((x - tx) * (back ? -1 : 1) + (y - ty) * 1.7 + 40) % 6; return k < 2.6 ? navy : y > ty + 2 ? hex('#c4c6d8') : hex('#f4f2ee') })
    if (!back) { const jx = side ? tx + 5 : tx - 1; p.line(jx, ty - 3, jx - 1, ty - 8, GOLD); p.line(jx + 1, ty - 3, jx + 2, ty - 7, lit(GOLD, 0.8)); p.rect(jx - 1, ty - 3, 3, 4, GOLD); p.rect(jx, ty - 2, 1, 2, hex('#e02838')) }
    // The arrow.
    const d = side || back ? -1 : 1; for (let i = 5; i < 14; i++) { const x = tx + d * i - (d < 0 ? 1 : 0), y = ty - Math.round(i * 0.4); p.set(x, y, hex('#a87a48')); if (i > 8) { const c = i % 2 ? hex('#e0503c') : WHITE; p.set(x, y - 1, c); p.set(x, y + 1, c) } }
    // The emerald on its string of beads.
    const hand: Pt = side ? [cx + 9, top + 1] : back ? [m.r + 2, top + 1] : [m.l - 4, top + 1], x0 = side ? cx : back ? m.r - 1 : m.l
    p.line(x0, top + 2, hand[0] - (side ? 1 : 0), hand[1] + 1, lit(coat, 1.12), 3); p.line(x0, top + 3, hand[0] - (side ? 1 : 0), hand[1] + 2, coat, 3); p.rect(hand[0], hand[1] - 1, 3, 3, skin)
    const gx = hand[0] + 1 + s; p.line(hand[0] + 1, hand[1] + 2, gx, hand[1] + 6, hex('#e8c9a0')); p.rect(gx - 2, hand[1] + 6, 5, 5, GOLD); p.rect(gx - 1, hand[1] + 5, 3, 7, GOLD); p.rect(gx - 1, hand[1] + 6, 3, 5, hex('#1f8a50')); p.set(gx - 1, hand[1] + 7, hex('#9ff5c4'))
  } },
} satisfies Record<string, Beast>
