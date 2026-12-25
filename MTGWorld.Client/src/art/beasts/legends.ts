import { type Fill, hex, lit, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, GOLD, INK, legs, orb, sink, slab, STEEL, WHITE } from './tools.ts'

type Pt = [number, number]
const FLINT = hex('#f4e7a2')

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

/** Legends. */
export const LEGENDS = {
  /** A sage-green dragon who walks upright with his wings about him like a mantle, and won't look up from his book. */
  nicolBolas: { w: 68, h: 66, body: 42, paint(p, view, step) {
    const cx = 34, foot = 64, s = legs(step), d = sink(step), back = view === 'back', side = view === 'side'
    const green = hex('#8aa86c'), dim = lit(green, 0.68), pale = hex('#c3cf98'), skin = hex('#dcb873'), fold = hex('#bd9250'), rib = hex('#96602f'), horn = hex('#b06f5c'), claw = hex('#d0402f'), page = hex('#f6ecc8'), cover = hex('#3e62ac')
    const wing = (dir: number, x: number, y: number, k: number, up: number, tone = 1) => {
      const at = (u: number, v: number): Pt => [x + dir * u * k, y + v], wrist = at(13, -13 - up), rim = [at(26, -4 - up), at(27, 16 - up), at(21, 27), at(12, 29), at(3, 22)]
      p.poly([[x, y], wrist, rim[0], at(24, 6 - up), rim[1], at(21, 20), rim[2], at(15, 24), rim[3], at(8, 21), rim[4]], (a, b) => lit(((a - x) * dir * 0.55 + b) % 6 < 2 ? fold : skin, tone))
      for (const e of rim.slice(0, 4)) p.line(wrist[0], wrist[1], e[0], e[1], lit(rib, tone))
      bar(p, [x, y], wrist, 3, lit(rib, tone * 1.15)); bar(p, wrist, rim[0], 2, lit(rib, tone * 1.15)); p.line(wrist[0], wrist[1] - 1, wrist[0] + dir * 2, wrist[1] - 5, claw, 2)
    }
    const shin = (x: number, lift: number, f: RGB, dir: number) => {
      limb(p, [[x, foot - 16], [x + dir * 1.5, foot - 9 - lift], [x, foot - 3 - lift]], 7, f); p.rect(x - 4 + (side ? 1 : 0), foot - 3 - lift, 9, 3, f)
      for (let i = 0; i < 3; i++) p.rect(x - 3 + i * 3 + (side ? 2 : 0), foot - 1 - lift, 1, 2, claw)
    }
    if (side) {
      const x = cx - 3, top = 27 + d
      wing(-1, x - 1, top + 3, 0.66, step === 1 ? 4 : step === 3 ? -1 : 1, 0.72)
      limb(p, [[x - 3, 50], [x - 11, 57 + d], [x - 19, 59 - s], [x - 26, 55 - s * 2]], 4, green); p.poly([[x - 25, 57 - s * 2], [x - 31, 51 - s * 2], [x - 24, 53 - s * 2]], horn)
      shin(x - s * 4, s > 0 ? 0 : s < 0 ? 2 : 0, dim, 1); shin(x + 1 + s * 4, s > 0 ? 2 : 0, green, 1)
      p.poly([[x - 7, top + 3], [x - 3, top - 1], [x + 6, top], [x + 10, top + 8], [x + 8, top + 18], [x + 5, top + 24], [x - 6, top + 24], [x - 8, top + 14]], ball(green, x, top + 11, 9, 13))
      p.poly([[x + 6, top + 1], [x + 10, top + 8], [x + 8, top + 18], [x + 5, top + 23], [x + 3, top + 17], [x + 5, top + 8]], pale); for (let i = 0; i < 6; i++) p.rect(x + 4, top + 5 + i * 3, 6, 1, lit(pale, 0.76))
      // The neck and the long face, bent to the page.
      limb(p, [[x + 1, top + 2], [x + 3, top - 5], [x + 5, top - 10]], 9, green)
      const hx = x + 7, hy = 15 + d
      p.line(hx - 2, hy - 5, hx - 7, hy - 7, lit(horn, 0.7), 3); p.line(hx - 7, hy - 7, hx - 8, hy - 12, lit(horn, 0.7), 2)
      p.poly([[hx - 6, hy - 3], [hx - 1, hy - 6], [hx + 5, hy - 4], [hx + 14, hy + 4], [hx + 15, hy + 7], [hx + 12, hy + 9], [hx + 3, hy + 6], [hx - 5, hy + 5]], ball(green, hx + 3, hy + 2, 11, 8))
      p.poly([[hx, hy + 6], [hx + 3, hy + 6], [hx + 11, hy + 9], [hx + 9, hy + 11], [hx + 2, hy + 9]], dim); p.line(hx + 2, hy + 6, hx + 11, hy + 9, INK); p.rect(hx + 9, hy + 8, 1, 2, WHITE); p.rect(hx + 5, hy + 7, 1, 1, WHITE); p.set(hx + 13, hy + 5, INK)
      p.line(hx + 1, hy - 2, hx + 6, hy, dim, 2); p.rect(hx + 3, hy + 1, 3, 1, GOLD); p.rect(hx + 5, hy + 1, 1, 1, INK)
      p.line(hx + 1, hy - 5, hx - 3, hy - 8, horn, 3); p.line(hx - 3, hy - 8, hx - 2, hy - 13, lit(horn, 1.25), 2); p.poly([[hx - 3, hy], [hx - 11, hy - 2], [hx - 4, hy + 4]], lit(green, 1.15)); p.line(hx - 4, hy + 1, hx - 8, hy - 1, dim)
      wing(-1, x - 2, top + 4, 0.92, step === 1 ? 3 : step === 3 ? -2 : 0)
      // The book lies open on his hand.
      const bx = x + 15, by = top + 12
      p.poly([[bx - 5, by + 1], [bx + 1, by + 4], [bx + 10, by - 4], [bx + 10, by - 2], [bx + 1, by + 7], [bx - 5, by + 4]], cover); p.poly([[bx - 5, by - 1], [bx, by + 1], [bx + 1, by + 4], [bx - 5, by + 1]], page); p.poly([[bx, by + 1], [bx + 9, by - 7], [bx + 10, by - 4], [bx + 1, by + 4]], page)
      if (d) p.line(bx + 1, by + 2, bx + (s > 0 ? 4 : -1), by - 6, WHITE, 1)
      before(p, q => limb(q, [[x + 1, top + 5], [x + 2, top + 16], [bx - 2, by + 7]], 5, lit(green, 1.12))); p.rect(bx - 2, by + 5, 5, 3, green); for (let i = 0; i < 3; i++) p.rect(bx + i * 2, by + 4, 1, 2, claw)
      return
    }
    const top = 27 + d, up = step === 1 ? 3 : step === 3 ? -2 : 0
    const tail = () => before(p, q => {
      const e = back ? -1 : 1
      limb(q, [[cx, 50], [cx + e * 7, 56], [cx + e * (14 + s), 58], [cx + e * (21 + s * 2), 55 - s]], 4, back ? green : lit(green, 0.85)); q.poly([[cx + e * (20 + s * 2), 58 - s], [cx + e * (27 + s * 2), 52 - s], [cx + e * (19 + s * 2), 53 - s]], horn)
    })
    const wings = () => { wing(-1, cx - 6, top + 3, 0.98, up); wing(1, cx + 6, top + 3, 0.98, up, 0.86) }
    if (!back) { wings(); tail() }
    shin(cx - 6, s > 0 ? 2 : 0, green, -1); shin(cx + 6, s < 0 ? 2 : 0, dim, 1)
    p.poly([[cx - 11, top + 3], [cx - 7, top - 1], [cx + 7, top - 1], [cx + 11, top + 3], [cx + 9, top + 13], [cx + 9, top + 24], [cx - 9, top + 24], [cx - 9, top + 13]], ball(green, cx, top + 11, 12, 14))
    if (!back) { p.poly([[cx - 6, top + 1], [cx + 6, top + 1], [cx + 5, top + 23], [cx - 5, top + 23]], pale); for (let i = 0; i < 7; i++) p.rect(cx - 6, top + 3 + i * 3, 12, 1, lit(pale, 0.76)) }
    if (back) { wings(); p.poly([[cx - 6, top - 1], [cx + 6, top - 1], [cx + 4, top + 24], [cx - 4, top + 24]], ball(green, cx, top + 11, 9, 14)); tail(); for (let i = 0; i < 6; i++) p.poly([[cx - 2, top + 4 + i * 4], [cx, top + i * 4], [cx + 2, top + 4 + i * 4]], horn) }
    const hy = 15 + d
    p.rect(cx - 4, hy + 3, 8, 11, back ? green : dim)
    before(p, q => {
      for (const e of [-1, 1]) { const f = e < 0 ? horn : lit(horn, 0.84); q.line(cx + e * 4 - 1, hy - 4, cx + e * 9 - 1, hy - 7, f, 3); q.line(cx + e * 9 - 1, hy - 7, cx + e * 9 - 1, hy - 10, f, 2); q.line(cx + e * 9 - 1, hy - 10, cx + e * 7 - 1, hy - 13, lit(f, 1.3), 2); q.poly([[cx + e * 5, hy - 2], [cx + e * 13, hy - 1], [cx + e * 5, hy + 4]], lit(green, e < 0 ? 1.15 : 0.8)); q.line(cx + e * 6, hy + 1, cx + e * 10, hy, dim) }
      orb(q, cx, hy, 6.4, 6, green)
      if (back) { q.poly([[cx - 2, hy + 3], [cx, hy - 3], [cx + 2, hy + 3]], horn); return }
      q.poly([[cx - 4, hy], [cx + 4, hy], [cx + 5, hy + 9], [cx + 3, hy + 12], [cx - 3, hy + 12], [cx - 5, hy + 9]], slab(green, cx - 5, 10)); q.rect(cx - 1, hy, 2, 7, lit(green, 1.25))
      q.rect(cx - 5, hy - 1, 4, 1, dim); q.rect(cx + 1, hy - 1, 4, 1, dim); q.rect(cx - 5, hy, 3, 1, GOLD); q.rect(cx + 2, hy, 3, 1, GOLD); q.set(cx - 3, hy, INK); q.set(cx + 2, hy, INK)
      q.set(cx - 3, hy + 8, INK); q.set(cx + 2, hy + 8, INK); q.rect(cx - 4, hy + 10, 8, 1, INK); q.rect(cx - 4, hy + 10, 1, 2, WHITE); q.rect(cx + 3, hy + 10, 1, 2, WHITE)
    })
    if (back) return
    // The book, held up between his claws; a leaf turns as he goes.
    const by = top + 13
    for (const e of [-1, 1]) before(p, q => limb(q, [[cx + e * 11, top + 5], [cx + e * 15, top + 13], [cx + e * 11, top + 19]], 5, e < 0 ? lit(green, 1.12) : lit(green, 0.82)))
    if (d) before(p, q => q.poly([[cx - 1, by + 2], [cx - 1 + s * 6, by - 6], [cx + s * 7, by - 1]], WHITE))
    before(p, q => {
      q.poly([[cx - 10, by - 2], [cx, by + 1], [cx + 10, by - 2], [cx + 10, by], [cx, by + 3], [cx - 10, by]], page)
      q.poly([[cx - 10, by], [cx, by + 3], [cx, by + 11], [cx - 10, by + 8]], cover); q.poly([[cx + 10, by], [cx, by + 3], [cx, by + 11], [cx + 10, by + 8]], lit(cover, 0.8)); q.rect(cx - 1, by + 2, 2, 9, hex('#8a4a34')); q.rect(cx - 6, by + 4, 3, 3, GOLD); q.rect(cx + 3, by + 4, 3, 3, lit(GOLD, 0.8))
    })
    for (const e of [-1, 1]) for (let i = 0; i < 3; i++) { p.rect(cx + e * 10 - (e < 0 ? 2 : 1), by + 2 + i * 2, 3, 1, e < 0 ? green : dim); p.set(cx + e * 8 - (e < 0 ? 0 : 1), by + 2 + i * 2, claw) }
  } },

  /** A swordsmith in a spiked helm and a muscled cuirass, the great black blade over his shoulder and a wrought shield. */
  dakkonBlackblade: { w: 48, h: 44, body: 32, paint(p, view, step) {
    const cx = 25, foot = 42, s = legs(step), d = sink(step), back = view === 'back', side = view === 'side'
    const iron = hex('#9a9a94'), helmet = hex('#86847c'), bronze = hex('#b0935a'), shade = hex('#5f4f34'), cloth = hex('#4d4a5c'), black = hex('#262230'), edge = hex('#8f88b0'), top = 22 + d, hip = foot - 11
    const sword = (p: Pixels, tip: Pt, over: Pt) => {
            const n = Math.hypot(tip[0] - over[0], tip[1] - over[1]), u = (tip[0] - over[0]) / n, v = (tip[1] - over[1]) / n
      bar(p, [over[0] - u * 14, over[1] - v * 14], over, 2.6, hex('#6a5030')); p.ellipse(over[0] - u * 14, over[1] - v * 14, 2, 2, bronze)
      bar(p, over, tip, 5, black); bar(p, [over[0] + v * 2, over[1] - u * 2], [tip[0] + v * 2, tip[1] - u * 2], 1, edge); p.poly([[tip[0] + v * 2.5, tip[1] - u * 2.5], [tip[0] - v * 2.5, tip[1] + u * 2.5], [tip[0] + u * 5 - v * 2, tip[1] + v * 5 + u * 2]], black)
      for (let i = 3; i < n; i += 4) p.rect(over[0] + u * i, over[1] + v * i, 2, 1, edge)
      bar(p, [over[0] - v * 4, over[1] + u * 4], [over[0] + v * 4, over[1] - u * 4], 2, bronze)
    }
    const shield = (p: Pixels, x: number, y: number, rx: number) => {
      for (const [u, v] of [[-1, 0], [1, 0], [0, 1], [-0.7, 0.75], [0.7, 0.75]]) p.rect(x + u * rx - 0.5, y + v * 7.4 - 0.5, 2, 2, shade)
      p.ellipse(x, y, rx, 7.2, shade); p.ellipse(x, y, rx - 1, 6.2, ball(bronze, x, y, rx, 7)); if (rx < 5) return
      p.ellipse(x, y, 4, 4.6, shade); p.ellipse(x, y, 3, 3.6, bronze); p.ellipse(x, y, 1.6, 1.6, shade); p.set(x, y, lit(bronze, 1.5)); p.line(x - 4, y - 4, x - 1, y - 2, lit(bronze, 1.3)); p.line(x, y + 1, x + 3, y + 4, lit(bronze, 0.8)); p.line(x + 3, y - 4, x + 1, y - 1, shade); p.line(x - 4, y + 3, x - 2, y + 1, shade)
    }
    const rags = (l: number, w: number, blow: number, f: RGB) => { const n = Math.round(w / 3); for (let i = 0; i < n; i++) { const x = l + (i * w) / n, k = foot - 1 - ((i * 5) % 4) * 1.2; p.poly([[x, hip - 2], [x + w / n + 0.6, hip - 2], [x + w / n + blow * (0.7 + (i % 3) * 0.2), k - 2], [x + 1 + blow, k]], lit(f, i % 2 ? 0.76 : 1)) } }
    const helm = (hx: number, hy: number) => {
      for (const [u, v] of side ? [[-7, -4], [-5, -7], [-1, -8], [3, -7], [-8, 0]] : [[-7, -4], [-4, -8], [0, -9], [4, -8], [7, -4]]) p.poly([[hx + u * 0.6 - 2, hy + v * 0.4], [hx + u, hy + v], [hx + u * 0.6 + 2, hy + v * 0.4]], u % 2 ? iron : helmet)
      orb(p, hx, hy, 5.6, 5.4, helmet); p.rect(hx - 1, hy - 5, 2, 5, bronze)
      if (back) { p.rect(hx - 5, hy + 1, 10, 1, bronze); p.rect(hx - 1, hy - 1, 2, 5, bronze); return }
      const x = side ? hx : hx - 4, w = side ? 6 : 8
      p.rect(x, hy, w, 5, INK); p.rect(x, hy - 1, w, 1, lit(bronze, 1.3)); if (side) { p.rect(hx + 3, hy + 1, 2, 1, FLINT); p.rect(hx + 1, hy + 3, 3, 3, iron) } else { p.rect(hx - 3, hy + 1, 2, 1, FLINT); p.rect(hx + 1, hy + 1, 2, 1, FLINT); p.rect(hx - 1, hy - 1, 2, 4, bronze); p.rect(hx - 2, hy + 4, 4, 2, iron) }
    }
    const boot = hex('#3a3340'), stride = (x: number, lift: number, f: RGB) => { p.rect(x, hip, 5, 11 - lift, f); p.rect(x, foot - 2 - lift, side ? 6 : 5, 3, INK) }
    if (side) {
      sword(p, [cx - 17, top - 10], [cx + 3, top - 1])
      stride(cx - 3 - s * 3, s < 0 ? 1 : 0, lit(boot, 0.8)); stride(cx - 2 + s * 3, s > 0 ? 1 : 0, boot)
      rags(cx - 6, 11, -5 - d * 2, cloth)
      p.poly([[cx - 5, top], [cx + 4, top], [cx + 6, top + 4], [cx + 4, hip], [cx - 4, hip]], ball(iron, cx, top + 5, 7, 7)); p.rect(cx - 5, hip - 2, 10, 2, shade); p.rect(cx + 3, hip - 2, 2, 2, bronze)
      limb(p, [[cx + 3, top + 2], [cx + 9, top + 6], [cx + 11, top + 3]], 3.4, lit(iron, 0.75)); p.rect(cx + 9, top + 1, 4, 3, lit(iron, 1.3))
      helm(cx + 2, top - 5); orb(p, cx - 2, top + 2, 4, 3.4, iron); p.set(cx - 2, top + 2, INK); p.set(cx, top + 2, INK)
      before(p, q => shield(q, cx - 2 + s * 2, top + 10, 6.4))
      return
    }
    const e = back ? 1 : -1
    if (!back) sword(p, [cx - 18, top - 12], [cx + 3, top - 3])
    stride(cx - 5, s > 0 ? 2 : 0, boot); stride(cx + 1, s < 0 ? 2 : 0, lit(boot, 0.8))
    rags(cx - 7, 14, s * 2, cloth)
    p.poly([[cx - 7, top], [cx + 7, top], [cx + 6, hip], [cx - 6, hip]], slab(iron, cx - 7, 14))
    if (!back) { p.rect(cx - 5, top + 4, 4, 1, lit(iron, 0.6)); p.rect(cx + 1, top + 4, 4, 1, lit(iron, 0.6)); p.rect(cx - 0.5, top + 2, 1, 6, lit(iron, 0.6)); p.rect(cx - 3, top + 6, 6, 1, lit(iron, 0.75)) } else p.rect(cx - 0.5, top + 1, 1, 8, lit(iron, 0.6))
    p.rect(cx - 6, hip - 2, 13, 2, shade); if (!back) { p.rect(cx - 2, hip - 3, 4, 4, bronze); p.set(cx - 1, hip - 2, shade); p.set(cx, hip - 1, shade) }
    // One arm up to the hilt and one through the shield.
    limb(p, [[cx - e * 7, top + 2], [cx - e * 13, top + 7], [cx - e * 13, top + 3]], 3.8, lit(iron, e < 0 ? 0.8 : 1)); p.rect(cx - e * 12 - 2, top + 1, 4, 3, lit(iron, 1.3))
    helm(cx, top - 5); if (back) { before(p, q => sword(q, [cx + 16, top - 9], [cx - 4, top - 1])); p.rect(cx - 14, top + 2, 4, 3, lit(iron, 1.3)) }
    orb(p, cx + e * 8, top + 2, 4, 3.4, iron); if (!back) { p.set(cx - 10, top + 2, INK); p.set(cx - 8, top + 2, INK); p.rect(cx - 10, top + 4, 3, 1, WHITE) }
    if (back) { limb(p, [[cx + 9, top + 4], [cx + 11, top + 10]], 3.4, lit(iron, 0.8)); before(p, q => shield(q, cx + 13, top + 10 + s, 3.6)) } else before(p, q => shield(q, cx - 11, top + 11 - s, 6.6))
  } },

  /** A tiger who walks as a man does and roars at everyone, with a mane in the wind and a kilt with white teeth to it. */
  jeditOjanen: { w: 46, h: 42, body: 31, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', cx = back ? 22 : 25, foot = 40, s = legs(step), d = sink(step)
    const fur = hex('#ee8526'), dim = lit(fur, 0.76), cream = hex('#fff0d4'), kilt = hex('#2f9250'), hip = foot - 11, top = hip - 9 + d, hx = cx + (side ? 3 : 0), hy = top - 5
    const stripes = (at: [number, number, number][]) => { for (const [x, y, w] of at) p.rect(x, y, w, 1, INK) }
    const mane = (e = -1) => {
      const w = step === 1 ? 1 : step === 3 ? -1 : 0, x = hx + e * 2
      for (const [y, long, sag, f] of [[-6, 13, -1, INK], [-3, 18, 0, fur], [0, 16, 2, INK], [3, 12, 4, INK], [-5, 9, 1, hex('#b2541c')]] as [number, number, number, RGB][]) {
        const mid: Pt = [x + e * long * 0.55, hy + y + sag * 0.4 - w * (y % 2 ? 1 : -1)], tip: Pt = [x + e * long, hy + y + sag + w * 2]
        p.poly([[x - e * 2, hy + y - 2], [mid[0], mid[1] - 2], tip, [mid[0], mid[1] + 2], [x - e * 2, hy + y + 4]], f); p.line(mid[0], mid[1], tip[0], tip[1], INK)
      }
    }
    const tail = (p: Pixels, x: number, dir: number) => { const y = foot - 10; for (const [i, a] of ([[x, y], [x + dir * 5, y + 4], [x + dir * 9, y + 2 - s], [x + dir * 11, y - 3 - s]] as Pt[]).entries()) if (i) { const b = ([[x, y], [x + dir * 5, y + 4], [x + dir * 9, y + 2 - s]] as Pt[])[i - 1]; bar(p, b, a, 3, i % 2 ? fur : dim); p.ellipse(a[0], a[1], 1.5, 1.5, i === 3 ? cream : INK) } }
    const leg = (x: number, lift: number, f: RGB) => { p.rect(x, hip, 5, 11 - lift, f); stripes([[x, hip + 5, 3], [x + 2, hip + 7, 3]]); p.rect(x - (side ? 0 : 1), foot - 2 - lift, side ? 7 : 6, 3, f); p.rect(x + (side ? 5 : 0), foot - lift, 2, 1, cream); if (!side) p.rect(x + 3, foot - lift, 1, 1, cream) }
    const arm = (p: Pixels, a: Pt, b: Pt, c: Pt, f: RGB) => { limb(p, [a, b, c], 4, f); p.rect((a[0] + b[0]) / 2 - 1, (a[1] + b[1]) / 2, 3, 1, INK); bar(p, [(b[0] + c[0]) / 2, (b[1] + c[1]) / 2], c, 5, hex('#33303c')); p.ellipse(c[0], c[1] + 1, 2, 2, f) }
    const sword = (p: Pixels, h: Pt, tip: Pt) => { bar(p, h, tip, 2.2, STEEL); p.line(h[0], h[1], tip[0], tip[1], lit(STEEL, 0.76)); const n = Math.hypot(tip[0] - h[0], tip[1] - h[1]), u = (tip[0] - h[0]) / n, v = (tip[1] - h[1]) / n; bar(p, [h[0] + u * 2 - v * 3, h[1] + v * 2 + u * 3], [h[0] + u * 2 + v * 3, h[1] + v * 2 - u * 3], 2, GOLD) }
    const skirt = (l: number, w: number) => { p.poly([[l, hip - 1], [l + w, hip - 1], [l + w + 1, hip + 5], [l - 1, hip + 5]], slab(kilt, l, w)); for (let i = 0; i < w + 1; i += 3) p.poly([[l - 1 + i, hip + 6], [l + 0.5 + i, hip + 3], [l + 2 + i, hip + 6]], WHITE); p.rect(l, hip - 2, w, 2, INK); for (let i = 1; i < w; i += 3) p.rect(l + i, hip - 1, 1, 2, cream) }
    if (side) {
      tail(p, cx - 4, -1); mane()
      arm(p, [cx + 3, top + 2], [cx + 5 - s * 2, top + 7], [cx + 8 - s * 2, top + 9], dim)
      leg(cx - 3 - s * 3, s < 0 ? 1 : 0, dim); leg(cx - 2 + s * 3, s > 0 ? 1 : 0, fur)
      p.poly([[cx - 5, top], [cx + 4, top - 1], [cx + 6, top + 4], [cx + 4, hip], [cx - 4, hip]], ball(fur, cx, top + 4, 7, 7)); p.poly([[cx + 3, top], [cx + 6, top + 4], [cx + 4, hip], [cx + 2, hip]], cream); stripes([[cx - 5, top + 3, 4], [cx - 4, top + 6, 5], [cx + 3, top + 4, 2]])
      skirt(cx - 5, 10)
      before(p, q => { const h: Pt = [cx + 3 + s * 3, top + 11]; sword(q, h, [h[0] + 12, h[1] + 3 + s]); arm(q, [cx - 2, top + 2], [cx - 3 + s * 2, top + 7], h, fur) })
    } else {
      if (!back) { tail(p, cx + 4, 1); mane() }
      leg(cx - 6, s > 0 ? 2 : 0, fur); leg(cx + 1, s < 0 ? 2 : 0, dim)
      p.poly([[cx - 8, top], [cx + 8, top], [cx + 6, hip], [cx - 6, hip]], slab(fur, cx - 8, 16))
      if (!back) { p.poly([[cx - 5, top], [cx + 5, top], [cx + 4, hip], [cx - 4, hip]], cream); p.rect(cx - 0.5, top + 4, 1, 6, lit(cream, 0.8)); stripes([[cx - 7, top + 2, 4], [cx + 3, top + 2, 4], [cx - 6, top + 5, 3], [cx + 3, top + 5, 3]]) } else stripes([[cx - 7, top + 3, 5], [cx + 2, top + 3, 5], [cx - 5, top + 6, 4], [cx + 1, top + 6, 4]])
      skirt(cx - 7, 13)
      // The sword is in his right hand, low.
      const e = back ? 1 : -1, h: Pt = [cx + e * 12, top + 9 + s]; sword(p, h, [h[0] + e * 6, foot - 1 + s * 0.5])
      arm(p, [cx + e * 8, top + 1], [cx + e * 11, top + 5], h, e < 0 ? fur : dim); arm(p, [cx - e * 8, top + 1], [cx - e * 11, top + 5], [cx - e * 11, top + 10 - s], e < 0 ? dim : fur)
      if (back) { before(p, q => tail(q, cx - 2, -1)); mane(1) }
    }
    for (const u of side ? [-2] : [-5, 5]) { p.ellipse(hx + u, hy - 5, 2, 2, fur); p.set(hx + u - 0.5, hy - 5, INK) }
    orb(p, hx, hy, 6.4, 5.8, fur)
    if (back) { p.ellipse(hx, hy, 6, 5.6, INK); for (const [u, v] of [[-4, -3], [-1, -5], [2, -3], [-2, 0], [1, 2], [4, 0]]) p.line(hx + u, hy + v, hx + u - 1, hy + v + 3, u % 2 ? fur : dim); return }
    p.rect(hx - 2, hy - 6, 1, 3, INK); p.rect(hx, hy - 6, 1, 2, INK); p.rect(hx + 2, hy - 6, 1, 3, INK)
    const roar = d ? 4 : 3
    if (side) {
      p.line(hx - 4, hy - 2, hx - 2, hy - 1, INK); p.line(hx - 4, hy + 2, hx - 2, hy + 2, INK)
      p.rect(hx + 2, hy - 1, 7, 3, cream); p.rect(hx + 8, hy - 1, 2, 1, hex('#c0504a')); p.rect(hx + 3, hy + 2, 5, roar - 1, hex('#b3202c')); p.rect(hx + 7, hy + 2, 1, 2, WHITE); p.rect(hx + 1, hy + 1 + roar, 6, 2, cream); p.rect(hx + 6, hy + roar, 1, 1, WHITE)
      p.rect(hx, hy - 3, 3, 2, hex('#f6ffc0')); p.rect(hx + 1, hy - 3, 1, 2, INK); p.line(hx - 1, hy - 5, hx + 3, hy - 4, INK); return
    }
    p.rect(hx - 6, hy - 1, 2, 1, INK); p.rect(hx + 4, hy - 1, 2, 1, INK); p.rect(hx - 6, hy + 1, 2, 1, INK); p.rect(hx + 4, hy + 1, 2, 1, INK)
    p.rect(hx - 5, hy, 10, 4, cream); p.rect(hx - 4, hy + 4, 8, roar, cream); p.rect(hx - 1, hy - 1, 2, 2, hex('#c0504a'))
    p.rect(hx - 3, hy + 2, 6, roar, hex('#a81c2a')); p.rect(hx - 1, hy + 1 + roar, 2, 1, hex('#ee7f86')); for (const e of [-3, 2]) { p.rect(hx + e, hy + 2, 1, 2, WHITE); p.set(hx + e, hy + 1 + roar, WHITE) }
    for (const e of [-1, 1]) { const x = hx + (e < 0 ? -4 : 2); p.rect(x, hy - 2, 2, 2, hex('#f6ffc0')); p.set(hx + (e < 0 ? -3 : 2), hy - 1, INK); p.line(hx + e * 4.5 - 0.5, hy - 4, hx + e * 1.5 - 0.5, hy - 2.6, INK) }
  } },

  /** A hulk out of the bog with curled horns, black hair to the chest and a wide grin, leaning on a totem of toothed heads. */
  solkanar: { w: 70, h: 58, body: 38, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', cx = side ? 29 : 35, foot = 56, s = legs(step), d = sink(step)
    const hide = hex('#7b9585'), dim = lit(hide, 0.7), locks = hex('#2b2a35'), horn = hex('#cbb383'), bronze = hex('#6d6a45'), bone = hex('#ece2c0'), moss = hex('#6d8f3a'), top = 24 + d, hip = foot - 13
    const totem = (p: Pixels, x: number, y: number) => {
      const t = Math.round(y) - 38, dark = lit(bronze, 0.6), hi = lit(bronze, 1.25)
      p.rect(x - 2, t + 12, 5, 36, slab(bronze, x - 2, 5))
      for (const [v, r] of [[4, 5], [13, 4], [30, 3.4], [41, 4.4]]) {
        orb(p, x + 0.5, t + v, r + 0.6, 4.4, bronze); for (const e of [-1, 1]) p.poly([[x + 0.5 + e * (r - 1), t + v - 1], [x + 0.5 + e * (r + 4), t + v - 5], [x + 0.5 + e * (r - 1), t + v + 3]], e < 0 ? hi : dark)
        p.rect(x - 2, t + v - 1, 2, 1, INK); p.rect(x + 1, t + v - 1, 2, 1, INK); p.rect(x - 2, t + v + 1, 5, 2, INK); for (let i = 0; i < 3; i++) p.rect(x - 2 + i * 2, t + v + 1, 1, 1, bone)
      }
      p.poly([[x - 2, t + 1], [x + 0.5, t - 4], [x + 3, t + 1]], hi)
    }
    const leg = (x: number, lift: number, f: number) => { limb(p, [[x, hip], [x, foot - 4 - lift]], 8, lit(locks, f * 1.2)); p.rect(x - 4, foot - 2 - lift, side ? 10 : 9, 3, lit(hide, f)); for (let i = 0; i < 3; i++) p.rect(x - 3 + i * 3 + (side ? 1 : 0), foot - lift, 1, 1, bone); for (let i = 0; i < 4; i++) p.rect(x - 4 + i * 2, foot - 4 - lift - (i % 2), 1, 3, lit(locks, f * 1.5)) }
    const curl = (hx: number, hy: number, e: number, f: RGB) => before(p, q => {
      for (let i = 0; i <= 22; i++) { const t = i / 22, a = -2.7 + t * 5.6, r = 5.2 - t * 1.6, k = 2.3 - t * 1.3; q.ellipse(hx + e * (9.5 + Math.cos(a) * r), hy - 2 + Math.sin(a) * r, k, k, i % 5 === 4 ? lit(f, 0.62) : i < 11 ? lit(f, 1.1) : f) }
    })
    const face = (hx: number, hy: number) => {
      orb(p, hx, hy, 6.6, 6.6, hide)
      if (back) return
      const x = side ? hx + 3 : hx
      p.rect(x - 5, hy - 2, side ? 8 : 10, 1, lit(hide, 0.5)); p.rect(x - (side ? 0 : 4), hy - 1, 2, 1, GOLD); if (!side) p.rect(x + 2, hy - 1, 2, 1, GOLD); else p.rect(hx + 6, hy, 2, 2, hide)
      p.rect(x - 1 + (side ? 2 : 0), hy, 2, 2, lit(hide, 1.2)); const w = side ? 5 : 8, l = side ? hx + 2 : hx - 4
      p.rect(l, hy + 3, w, 3, INK); for (let i = 0; i < w; i += 2) { p.rect(l + i, hy + 3, 1, 1, bone); p.rect(l + i, hy + 5, 1, 1, bone) } p.rect(l, hy + 2, 1, 2, bone); if (!side) p.rect(l + w - 1, hy + 2, 1, 2, bone)
    }
    const tress = (x: number, y: number, long: number, lean: number) => { p.poly([[x - 2, y], [x + 2, y], [x + 2 + lean, y + long - 2], [x + lean, y + long], [x - 1 + lean, y + long - 3]], locks); p.line(x, y + 2, x + lean * 0.7, y + long - 4, lit(locks, 1.35)) }
    const mossy = (x: number, y: number) => { p.rect(x - 3, y - 2, 7, 2, moss); p.rect(x - 2, y - 3, 4, 1, lit(moss, 1.25)); p.rect(x - 3, y, 1, 2, moss); p.rect(x, y, 1, 3, lit(moss, 0.8)); p.rect(x + 2, y, 1, 1, moss) }
    if (side) {
      limb(p, [[cx + 1, top + 3], [cx + 5 - s, top + 11], [cx + 5 - s, top + 18]], 6, dim)
      leg(cx - 4 - s * 4, s < 0 ? 2 : 0, 0.8); leg(cx - 2 + s * 4, s > 0 ? 2 : 0, 1)
      p.poly([[cx - 11, top + 4], [cx - 6, top - 3], [cx + 4, top - 3], [cx + 8, top + 5], [cx + 5, hip + 2], [cx - 7, hip + 2]], ball(hide, cx - 1, top + 7, 11, 11))
      p.poly([[cx - 8, hip - 3], [cx + 6, hip - 3], [cx + 6, hip + 6], [cx + 1, hip + 4], [cx - 4, hip + 7], [cx - 9, hip + 4]], locks); p.rect(cx - 8, hip - 3, 14, 2, bronze)
      const hx = cx + 7, hy = top - 5; tress(hx - 6, hy, 17, -3 - d); tress(hx - 3, hy, 15, -2)
      face(hx, hy); p.poly([[hx - 7, hy + 4], [hx - 6, hy - 5], [hx, hy - 7], [hx + 5, hy - 4], [hx - 1, hy - 2], [hx - 3, hy + 6]], locks); curl(hx + 5, hy, -1, horn)
      mossy(cx - 5, top)
      const gx = cx + 25 + s, gy = top + 10; before(p, q => totem(q, gx, 46 - (s > 0 ? 2 : 0))); before(p, q => limb(q, [[cx - 3, top + 5], [cx + 7, top + 15], [gx - 2, gy]], 6.4, lit(hide, 1.12))); p.rect(gx - 3, gy - 2, 7, 5, hide); for (let i = 0; i < 2; i++) p.rect(gx - 3, gy - 1 + i * 2, 7, 1, dim)
      return
    }
    const e = back ? 1 : -1, gx = cx + e * 25, lift = s > 0 ? 2 : 0
    leg(cx - 6, s > 0 ? 2 : 0, 1); leg(cx + 6, s < 0 ? 2 : 0, 0.8)
    // The free arm hangs to the knee.
    limb(p, [[cx - e * 13, top + 3], [cx - e * 17, top + 12], [cx - e * 15, top + 20 - s]], 6.4, back ? hide : dim); for (let i = 0; i < 3; i++) p.rect(cx - e * 15 - 3 + i * 2, top + 22 - s, 1, 2, bone)
    p.poly([[cx - 15, top + 4], [cx - 9, top - 3], [cx + 9, top - 3], [cx + 15, top + 4], [cx + 9, top + 12], [cx + 8, hip + 2], [cx - 8, hip + 2], [cx - 9, top + 12]], ball(hide, cx, top + 7, 15, 12))
    if (!back) { p.rect(cx - 7, top + 8, 5, 1, dim); p.rect(cx + 2, top + 8, 5, 1, dim); p.rect(cx - 5, top + 12, 10, 1, dim) }
    p.poly([[cx - 9, hip - 3], [cx + 9, hip - 3], [cx + 10, hip + 5], [cx + 5, hip + 4], [cx + s, hip + 8], [cx - 5, hip + 4], [cx - 10, hip + 5]], locks); p.rect(cx - 9, hip - 3, 18, 2, bronze); if (!back) { p.rect(cx - 2, hip - 4, 5, 3, bone); p.rect(cx - 1, hip - 1, 3, 1, bone); p.set(cx - 1, hip - 3, INK); p.set(cx + 1, hip - 3, INK) }
    totem(p, gx, 46 - lift)
    limb(p, [[cx + e * 13, top + 3], [cx + e * 19, top + 10], [gx - e * 2, top + 12 - lift]], 6.4, back ? dim : lit(hide, 1.12)); p.rect(gx - 3, top + 10 - lift, 7, 5, back ? dim : hide); for (let i = 0; i < 2; i++) p.rect(gx - 3, top + 11 - lift + i * 2, 7, 1, lit(hide, 0.55))
    const hy = top - 5
    if (!back) { tress(cx - 7, hy, 17, -1 - s); tress(cx + 6, hy, 18, 1 - s) }
    face(cx, hy); curl(cx, hy, -1, horn); curl(cx, hy, 1, lit(horn, 0.84))
    if (back) { p.poly([[cx - 7, hy - 3], [cx, hy - 8], [cx + 7, hy - 3], [cx + 8 - s, top + 11], [cx + 4 - s, top + 8], [cx - s, top + 13], [cx - 4 - s, top + 8], [cx - 8 - s, top + 11]], locks); for (const u of [-5, -1, 3]) p.line(cx + u, hy - 3, cx + u - s, top + 6, lit(locks, 1.35)) }
    else { p.poly([[cx - 7, hy + 2], [cx - 6, hy - 5], [cx, hy - 8], [cx + 6, hy - 5], [cx + 7, hy + 2], [cx + 4, hy - 4], [cx, hy - 3], [cx - 4, hy - 4]], locks) }
    mossy(cx - 13, top + 1); mossy(cx + 12, top + 1)
  } },

  /** A great fuzzy bee with a rapier and an emerald for a shield, and her three small guards with their spears. */
  killerBees: { w: 62, h: 54, body: 37, flies: true, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = side ? 30 : 31, beat = step % 2
    const fuzz = hex('#dc9f3c'), pale = hex('#f3c96a'), band = hex('#3a2620'), wing = hex('#eef0dc'), vein = hex('#aeb0a4'), gem = hex('#1f7f68'), bob = [0, -1, 0, 1][step % 4]
    const pane = (p: Pixels, x: number, y: number, dir: number, long: number, high: number) => {
      const at = (u: number, v: number): Pt => [x + dir * u * long, y - v * high]
      p.poly([at(0, 0), at(0.35, 0.85), at(0.8, 1), at(1, 0.75), at(0.85, 0.35), at(0.4, -0.1)], wing); for (const [u, v] of [[0.95, 0.8], [0.7, 0.45]]) { const e = at(u, v); p.line(x, y, e[0], e[1], vein) }
    }
    const small = (x: number, y: number, dir: number, flap: number) => before(p, q => {
      q.poly([[x, y - 2], [x - dir * 5, y - (flap ? 9 : 5)], [x - dir * 2, y - (flap ? 10 : 7)]], wing); q.poly([[x + dir, y - 2], [x + dir, y - (flap ? 8 : 6)], [x + dir * 4, y - (flap ? 9 : 5)]], wing)
      q.ellipse(x - dir * 2.5, y + 2, 4, 3.4, a => (((a - x) * dir + 40) % 3 < 1 ? band : pale)); q.ellipse(x + dir * 3, y, 3.2, 3.2, fuzz)
      if (!back) { q.rect(x + dir * 4 - 1, y - 1, 2, 2, INK); q.set(x + dir * 4 - 1, y - 1, WHITE) }
      q.line(x - dir * 4, y + 6, x + dir * 9, y + 2, hex('#9aa4c0')); q.line(x + dir * 7, y + 3, x + dir * 9, y + 2, WHITE); q.set(x + dir * 2, y + 4, INK)
    })
    // Each of the guards has a way of its own about her.
    const way = (i: number): Pt => [[[0, 0], [1, -2], [2, 0], [1, 1]], [[0, 0], [-1, 1], [-2, 0], [0, -2]], [[0, 0], [2, 0], [0, -1], [-2, 0]]][i][step % 4] as Pt
    const guard = (i: number, x: number, y: number, dir: number) => { const [u, v] = way(i); small(x + u, y + v, dir, (step + i) % 2) }
    const y = 22 + bob, hex6 = (x: number, v: number, rx: number, ry: number): Pt[] => [[x, v - ry], [x + rx, v - ry / 2], [x + rx, v + ry / 2], [x, v + ry], [x - rx, v + ry / 2], [x - rx, v - ry / 2]]
    const shield = (p: Pixels, x: number, v: number, rx: number) => { p.poly(hex6(x, v, rx, 7), lit(gem, 0.7)); p.poly(hex6(x, v, rx - 1.6, 5), (a, b) => ((a - x) + (b - v) < -2 ? lit(gem, 1.35) : gem)); p.rect(x - rx * 0.45, v - 3, 1, 2, WHITE); for (const [u, k] of hex6(x, v, rx - 1, 6)) p.set(u - (u > x ? 1 : 0), k - (k > v ? 1 : 0), hex('#bff0dc')) }
    const rapier = (h: Pt, tip: Pt) => { p.line(h[0], h[1], tip[0], tip[1], STEEL, 1); p.line(h[0], h[1] + 1, (h[0] + tip[0]) / 2, (h[1] + tip[1]) / 2 + 1, lit(STEEL, 0.7), 1); p.ellipse(h[0] + 0.5, h[1] + 0.5, 2.2, 2.2, hex('#59607a')) }
    const tummy = (x: number, v: number, rx: number, ry: number, lean: number) => { p.poly([[x + lean - 1, v + ry - 1], [x + lean * 1.4, v + ry + 4], [x + lean + 1.5, v + ry - 1]], INK); p.ellipse(x, v, rx, ry, (a, b) => { const k = (b - v) - (a - x) * (lean / 9); return ((k + 40) % 5) < 2 ? band : k < 0 ? pale : fuzz }) }
    const shag = (x: number, v: number, r: number) => { for (let i = 0; i < 12; i++) { const a = i * 0.524; p.rect(x + Math.cos(a) * r - 0.5, v + Math.sin(a) * r * 0.9 - 0.5, 1, 1, pale) } }
    if (side) {
      pane(p, cx - 3, y - 3, -1, 17, beat ? 15 : 7); if (!beat) pane(p, cx - 1, y - 4, -1, 10, 15)
      tummy(cx - 7, y + 8, 6.5, 7.5, -4)
      for (const [u, k] of [[-3, 1], [1, -1]]) { p.line(cx + u, y + 6, cx + u + 2, y + 11, pale, 2); p.line(cx + u + 2, y + 11, cx + u + 1 + k * beat, y + 16, INK, 2) }
      orb(p, cx - 1, y + 2, 7, 6.6, fuzz); shag(cx - 1, y + 2, 7.4)
      const hx = cx + 8, hy = y - 2; orb(p, hx, hy, 5.6, 5.8, fuzz); p.ellipse(hx + 2, hy - 0.5, 2.8, 3.6, INK); p.rect(hx + 2, hy - 3, 2, 2, WHITE); p.rect(hx + 3, hy + 4, 3, 2, band)
      p.line(hx + 1, hy - 5, hx + 4, hy - 9, INK); p.line(hx + 4, hy - 9, hx + 8, hy - 8 + beat, INK)
      p.line(cx + 5, y + 5, cx + 11, y + 6, pale, 2); rapier([cx + 12, y + 6], [cx + 21, y - 4 - beat]); before(p, q => shield(q, cx + 2, y + 9, 5.6))
    } else {
      const wings = (p: Pixels) => { for (const e of [-1, 1]) { pane(p, cx + e * 4, y - 3, e, 18, beat ? 14 : 8); if (beat) pane(p, cx + e * 4, y + 2, e, 12, 5) } }
      if (!back) wings(p)
      const legsOut = () => { for (const e of [-1, 1]) for (const v of [2, 6]) { p.line(cx + e * 6, y + v, cx + e * 11, y + v + 3, pale, 2); p.line(cx + e * 11, y + v + 3, cx + e * 10 + (beat ? e : 0), y + v + 8, INK) } }
      legsOut(); tummy(cx, y + 13, 6.6, 8.6, 0)
      orb(p, cx, y + 4, 8, 6.6, fuzz); shag(cx, y + 4, 8.4)
      const hy = y - 4
      for (const e of [-1, 1]) { p.line(cx + e * 2, hy - 5, cx + e * 4, hy - 9, INK); p.line(cx + e * 4, hy - 9, cx + e * 8, hy - 8 + (beat ? e : 0), INK) }
      orb(p, cx, hy, 7.4, 6.4, fuzz)
      if (back) { shag(cx, hy, 7.6); before(p, wings) } else {
        for (const e of [-1, 1]) { p.ellipse(cx + e * 4, hy, 2.8, 3.8, INK); p.rect(cx + e * 4 - 1, hy - 3, 2, 2, WHITE) }
        p.rect(cx - 2, hy + 4, 4, 2, band); p.set(cx - 2, hy + 6, band); p.set(cx + 1, hy + 6, band)
      }
      const e = back ? 1 : -1; p.line(cx + e * 6, y + 3, cx + e * 12, y - 1, pale, 2); rapier([cx + e * 13, y - 3], [cx + e * (beat ? 8 : 4), y - 17]); before(p, q => (back ? shield(q, cx - 11, y + 7, 3) : shield(q, cx + 6, y + 9, 6)))
    }
    if (side) { guard(0, 9, 34, 1); guard(1, 51, 36, 1); guard(2, 29, 46, 1) } else { guard(0, 10, 32, 1); guard(1, 52, 30, -1); guard(2, 20, 46, 1) }
  } },
} satisfies Record<string, Beast>
