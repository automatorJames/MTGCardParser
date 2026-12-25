import { type Fill, hex, lit, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, GOLD, INK, legs, orb, sink, slab, WHITE } from './tools.ts'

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

/** Invasion. */
export const INVASION = {
  /** A bird-headed wizard in a white robe hemmed with gold: a long hooked bill, orange talons, a knotty staff, and two small birds who follow him everywhere. */
  kangee: { w: 68, h: 54, body: 34, flies: true, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', cx = 34, foot = 52, s = legs(step), d = sink(step), up = [2, 6, 1, -4][step % 4]
    const horn = hex('#e9a544'), dim = lit(horn, 0.72), mask = hex('#f4d08a'), robe = hex('#f3eefa'), fold = hex('#c5b6dc'), vest = hex('#46345c'), wood = hex('#7a5236'), quill = hex('#e6dcf4'), crest = hex('#a85a2c'), top = 24 + d, hip = 36
    // Three rows of white plumes under a rounded edge, the longest at the tip.
    const pinion = (q: Pixels, x: number, y: number, dir: number, len: number, lift: number, tone: number) => {
      const at = (k: number): Pt => [x + dir * len * k, y - Math.sin(k * 1.9) * len * 0.42 - lift * k]
      for (const [n, long, a, b] of [[9, 0.62, fold, quill], [7, 0.4, lit(fold, 1.1), robe], [5, 0.2, quill, WHITE]] as [number, number, RGB, RGB][]) for (let i = n; i >= 0; i--) { const k = i / n, [u, v] = at(k * 0.94), l = len * long * (0.5 + 0.5 * k); bar(q, [u, v], [u + dir * l * 0.5 * k, v + l], len * 0.17, lit(i % 2 ? a : b, tone), 2) }
      for (let i = 0; i < 12; i++) bar(q, at(i / 12), at((i + 1) / 12), 2.6, lit(WHITE, tone))
    }
    const bird = (x: number, y: number, f: RGB, flap: boolean, dir: number) => { p.rect(x - 1, y, 3, 2, f); p.set(x + dir * 2, y, f); p.set(x + dir * 3, y + 1, GOLD); if (flap) { p.line(x, y - 1, x - dir * 2, y - 3, lit(f, 1.3)); p.set(x - dir, y - 1, f) } else { p.line(x, y + 1, x - dir * 2, y + 3, lit(f, 0.7)) } }
    const talon = (x: number, y: number, dir: number, f: RGB) => { p.rect(x - 1, y - 5, 3, 4, f); for (const u of dir ? [-1, 1, 3] : [-3, 0, 3]) { p.line(x, y - 2, x + u, y - 1, f, 2); p.set(x + u + (u > 0 ? 1 : 0), y, INK) } }
    const staff = (q: Pixels, x: number, y: number, h = 13) => { q.line(x, y - h + 2, x - 1, y + 2, wood, 2); q.line(x - 1, y + 2, x + 1, y + 16 - (13 - h) * 0.7, lit(wood, 0.84), 2); q.line(x, y - h + 9, x + 3, y - h + 6, wood); q.rect(x - 1, y - h, 4, 3, lit(wood, 1.25)); q.rect(x, y - h, 2, 2, hex('#e2483a')) }
    const fist = (q: Pixels, x: number, y: number) => { q.rect(x - 1, y - 1, 4, 3, horn); q.set(x - 2, y, INK); q.set(x - 2, y + 1, dim) }
    if (side) {
      const x = cx + 4
      pinion(p, x - 1, top + 3, 1, 15, up + 8, 0.76)
      // The robe streams out behind him, down to a curl.
      talon(x - 13 - s, foot - 1, 1, dim); talon(x - 4 + s, foot, 1, horn)
      p.poly([[x - 5, hip - 3], [x + 5, hip - 3], [x + 5, hip + 5], [x + 1, foot - 5], [x - 9, foot - 4], [x - 19, foot - 8 - s], [x - 24, foot - 14 - s], [x - 17, foot - 12], [x - 9, hip + 3]], (a, b) => ((a * 0.9 + b * 1.6) % 9 < 3 ? fold : robe))
      p.line(x + 1, foot - 5, x - 9, foot - 4, GOLD); p.line(x - 9, foot - 4, x - 19, foot - 8 - s, GOLD); p.line(x - 19, foot - 8 - s, x - 24, foot - 14 - s, GOLD, 2); p.line(x - 24, foot - 15 - s, x - 21, foot - 17 - s, GOLD, 2)
      p.poly([[x - 5, top + 1], [x + 4, top], [x + 6, top + 5], [x + 5, hip - 1], [x - 5, hip - 1]], slab(vest, x - 5, 11)); p.line(x - 5, hip - 3, x + 5, hip - 2, crest, 2); p.line(x - 6, hip - 1, x - 11, hip + 1 + s, hex('#e2483a'), 2)
      p.rect(x + 3, top + 6, 3, 4, GOLD)
      const hx = x + 4, hy = top - 6
      limb(p, [[x + 1, top + 2], [hx, hy + 2]], 6, crest, 7)
      for (const [u, v] of [[-8, -2], [-8, 2], [-6, 5]]) p.poly([[hx - 1, hy - 3], [hx + u, hy + v - 1 - (d ? 1 : 0)], [hx - 1, hy + 4]], u + v < -8 ? crest : lit(crest, 0.8))
      orb(p, hx, hy, 5.4, 5, mask); p.poly([[hx + 2, hy - 3], [hx + 10, hy + 1], [hx + 15, hy + 6], [hx + 15, hy + 10], [hx + 12, hy + 11], [hx + 12, hy + 8], [hx + 7, hy + 5], [hx + 2, hy + 4]], horn); p.line(hx + 4, hy + 4, hx + 12, hy + 8, dim); p.set(hx + 11, hy + 11, horn)
      p.rect(hx + 1, hy - 2, 3, 3, INK); p.set(hx + 2, hy - 1, WHITE); for (const [u, v] of [[-3, 0], [-2, 2], [0, 3], [-2, -3]]) p.set(hx + u, hy + v, crest)
      before(p, q => pinion(q, x - 4, top + 3, -1, 24, up + 5, 1))
      before(p, q => { staff(q, x + 13 + s, top + 14, 7); limb(q, [[x + 1, top + 4], [x + 5, top + 11], [x + 11 + s, top + 14]], 3.6, lit(vest, 1.18)); fist(q, x + 12 + s, top + 14) })
      bird(27 + s * 2, 6 + d * 2, hex('#5f86d8'), !!d, 1); bird(59 - s * 2, 7 + (step > 1 ? 2 : 0), hex('#c8463c'), !d, -1)
      return
    }
    const e = back ? 1 : -1, wings = () => { pinion(p, cx + 4, top + 3, 1, 22, up + 5, 0.88); pinion(p, cx - 4, top + 3, -1, 22, up + 5, 1) }
    if (!back) wings()
    talon(cx - 5, foot - (s > 0 ? 2 : 0), 0, horn); talon(cx + 5, foot - (s < 0 ? 2 : 0), 0, dim)
    p.poly([[cx - 5, hip - 4], [cx + 5, hip - 4], [cx + 9, foot - 5], [cx + 3, foot - 3], [cx - 3 + s, foot - 5], [cx - 9, foot - 4]], (a, b) => ((a - cx + s * (b - hip) * 0.12 + 40) % 5 < 2 ? fold : robe)); p.line(cx - 9, foot - 5, cx - 3 + s, foot - 6, GOLD); p.line(cx - 3 + s, foot - 6, cx + 3, foot - 4, GOLD); p.line(cx + 3, foot - 4, cx + 8, foot - 6, GOLD)
    p.poly([[cx - 6, top], [cx + 6, top], [cx + 5, hip], [cx - 5, hip]], slab(vest, cx - 6, 12)); p.rect(cx - 5, hip - 3, 10, 2, crest)
    if (back) { wings(); before(p, q => q.poly([[cx - 4, top], [cx + 4, top], [cx + 2, hip - 1], [cx - 2, hip - 1]], slab(vest, cx - 4, 8))) }
    else { p.line(cx - 5, top + 1, cx, top + 7, GOLD); p.line(cx + 4, top + 1, cx, top + 7, GOLD); p.poly([[cx - 3, top + 8], [cx, top + 5], [cx + 3, top + 8], [cx, top + 12]], GOLD); p.rect(cx - 1, top + 8, 2, 1, vest); p.line(cx + 4, hip - 2, cx + 6 + s, hip + 4, hex('#e2483a'), 2) }
    // One hand for the staff; the other bids you wait.
    before(p, q => { limb(q, [[cx + e * 6, top + 3], [cx + e * 11, top + 8], [cx + e * 13, top + 7 - s]], 3.6, back ? vest : lit(vest, 1.18)); staff(q, cx + e * 14 - 1, top + 7 - s); fist(q, cx + e * 14 - 1, top + 7 - s) })
    before(p, q => { const x = cx - e * 13, y = top - 2 + s; limb(q, [[cx - e * 6, top + 3], [cx - e * 11, top + 6], [x, y + 3]], 3.6, lit(vest, back ? 1.1 : 0.9)); q.rect(x - 2, y - 1, 4, 4, horn); for (const u of [-4, -1, 2]) { q.line(x + (u + 1) * 0.6, y, x + u + 0.5, y - 4, horn, 1); q.set(x + u + 0.5, y - 5, INK) } q.line(x - e * -2, y + 1, x + e * 4, y, horn) })
    const hy = top - 6
    before(p, q => {
      for (const [u, v] of [[-7, -5], [-3, -9], [2, -9], [6, -5]]) q.poly([[cx - 4, hy], [cx + u, hy + v - d], [cx + 4, hy]], u < 0 ? crest : lit(crest, 0.8))
      orb(q, cx, hy, 6, 5.4, back ? crest : mask); q.rect(cx - 3, hy + 4, 6, 3, crest)
      if (back) { for (const v of [-3, 0, 3]) for (const u of [-1, 1]) q.line(cx - 0.5, hy + v + 1, cx - 0.5 + u * 4, hy + v - 1, lit(crest, 0.72)); return }
      q.poly([[cx - 3, hy - 2], [cx + 3, hy - 2], [cx + 2, hy + 7], [cx + 3, hy + 11], [cx, hy + 12], [cx - 2, hy + 8]], slab(horn, cx - 3, 6)); q.rect(cx + 1, hy + 11, 3, 1, dim)
      q.rect(cx - 5, hy - 2, 2, 3, INK); q.rect(cx + 3, hy - 2, 2, 3, INK); q.set(cx - 5, hy - 2, WHITE); q.set(cx + 3, hy - 2, WHITE); for (const u of [-4, 4, -2, 2]) q.set(cx + u, hy + (u % 4 ? -4 : 3), crest)
    })
    bird(21 + s * 2, 5 + d * 2, hex('#5f86d8'), !!d, 1); bird(47 - s * 2, 4 + (step > 1 ? 2 : 0), hex('#c8463c'), !d, -1)
  } },

  /** A traveler with a cloth over the eyes, under a straw hat as wide as a cartwheel, who finds the way by a staff with a bead swinging in its ring. */
  blindSeer: { w: 50, h: 50, body: 34, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', cx = back ? 23 : side ? 22 : 27, foot = 48, s = legs(step), d = sink(step)
    const straw = hex('#d9ae62'), dark = lit(straw, 0.62), inner = hex('#f0dcae'), violet = hex('#8f62bd'), deep = lit(violet, 0.66), grey = hex('#cfcad6'), mantle = hex('#8d8172'), glove = hex('#3b3440'), skin = hex('#c68a5c'), wood = hex('#5c3c2c'), teal = hex('#3fb8b4'), top = 24 + d
    const staff = (q: Pixels, x: number, low: number) => {
      q.line(x, 17, x, low, wood, 2); q.rect(x, 17, 1, low - 17, lit(wood, 1.35)); q.rect(x - 1, 16, 4, 3, GOLD)
      for (let i = 0; i < 28; i++) { const a = (i / 28) * Math.PI * 2; q.rect(Math.round(x + 0.5 + Math.cos(a) * 5.4), Math.round(9.5 + Math.sin(a) * 5.4), 1.5, 1.5, a > Math.PI ? lit(wood, 1.5) : wood) }
    }
    const bead = (x: number) => { p.line(x + 1, 6, x + 1 + s * 2, 9, GOLD); p.rect(x + s * 2, 10, 2, 2, teal); p.set(x + s * 2, 10, WHITE) }
    const amulet = (q: Pixels, x: number, y: number) => { q.poly([[x - 6, y + 2], [x - 1, y + 2], [x - 3.5, y + 7]], GOLD); q.poly([[x + 1, y + 2], [x + 6, y + 2], [x + 3.5, y + 7]], lit(GOLD, 0.82)); q.ellipse(x, y + 1, 3.4, 3.4, GOLD); q.ellipse(x, y + 1, 2.2, 2.2, teal); q.set(x - 1, y, WHITE) }
    const boot = (x: number, up: number) => p.rect(x, foot - 2 - up, side ? 6 : 5, 3, hex('#4a3428'))
    if (side) {
      boot(cx - 4 - s * 3, s < 0 ? 1 : 0); boot(cx - 2 + s * 3, s > 0 ? 1 : 0)
      p.poly([[cx - 4, top + 3], [cx + 4, top + 3], [cx + 7, foot - 3], [cx - 3, foot - 3]], grey)
      p.poly([[cx - 6, top + 2], [cx + 2, top + 2], [cx + 3 + s, foot - 2], [cx - 11 - s, foot - 1]], (a, b) => ((a + (b - top) * 0.3 + 60) % 6 < 2 ? deep : violet))
      p.poly([[cx - 7, top + 5], [cx - 4, top - 1], [cx + 3, top - 1], [cx + 6, top + 4], [cx + 2, top + 7]], slab(mantle, cx - 7, 13))
      const hx = cx + 2, hy = top - 5
      p.rect(hx - 4, hy - 3, 7, 8, skin); p.rect(hx + 3, hy + 1, 2, 2, skin); p.rect(hx - 5, hy - 2, 4, 9, glove); p.rect(hx - 1, hy - 1, 5, 2, INK); p.line(hx - 3, hy, hx - 9 - d, hy + 3 + s, INK, 2); p.rect(hx + 1, hy + 4, 2, 1, lit(skin, 0.6))
      // The hat, tipped back.
      before(p, q => { const hy = top - 7; q.poly([[hx - 14, hy + 3], [hx - 13, hy + 0], [hx - 5, hy - 5], [hx + 3, hy - 9], [hx + 10, hy - 9], [hx + 11, hy - 7], [hx + 5, hy - 3], [hx - 4, hy + 1]], (a, b) => ((a * 2 + b) % 5 < 1 ? dark : straw)); q.poly([[hx - 10, hy - 2], [hx - 9, hy - 8], [hx - 4, hy - 11], [hx + 1, hy - 10], [hx + 4, hy - 8]], ball(straw, hx - 3, hy - 6, 8, 5)); q.line(hx - 13, hy + 3, hx + 10, hy - 7, dark) })
      amulet(p, cx + 6, top + 6)
      const x = cx + 14 + s * 2
      before(p, q => { staff(q, x, foot - (d ? 2 : 0)); limb(q, [[cx + 1, top + 4], [cx + 6, top + 11], [x, top + 8]], 4.4, glove); q.line(cx + 8, top + 8, cx + 9, top + 12, lit(glove, 1.5)); q.rect(x - 1, top + 6, 4, 4, lit(glove, 1.3)); q.rect(x + 1, top + 6, 2, 1, skin) }); bead(x)
      return
    }
    const e = back ? 1 : -1, sx = cx + e * 17, hy = top - 5
    const cloak = (q: Pixels) => q.poly([[cx - 8, top + 2], [cx + 8, top + 2], [cx + 12 + s, foot - 1], [cx + 6, foot - 3], [cx, foot - 2], [cx - 6, foot - 3], [cx - 12 + s, foot - 1]], (a, b) => ((a - ((a - cx) * (b - top)) / 60 + 60) % 5 < 2 ? deep : violet))
    if (!back) {
      // The underside of the hat stands about the head.
      p.ellipse(cx, hy - 3, 16, 9.5, (a, b) => ((a * 3 + b * 5) % 7 < 2 ? dark : straw)); p.ellipse(cx, hy - 1.5, 13, 7, inner); for (let i = 0; i < 11; i++) { const a = (i / 10) * Math.PI; p.line(cx, hy, cx - Math.cos(a) * 12.4, hy - 1 - Math.sin(a) * 6.4, dark) } p.ellipse(cx, hy - 11, 7, 3, straw)
    }
    boot(cx - 6, s > 0 ? 1 : 0); boot(cx + 1, s < 0 ? 1 : 0); cloak(p)
    if (!back) { p.poly([[cx - 3, top + 2], [cx + 3, top + 2], [cx + 5, foot - 3], [cx - 5, foot - 3]], slab(grey, cx - 5, 10)); p.rect(cx - 5, foot - 4, 10, 1, GOLD) }
    p.poly([[cx - 11, top + 6], [cx - 8, top], [cx + 8, top], [cx + 11, top + 6], [cx + 5, top + 5], [cx, top + 7], [cx - 5, top + 5]], slab(mantle, cx - 11, 22)); p.rect(cx - 4, top + 1, 1, 4, lit(mantle, 0.7)); p.rect(cx + 4, top + 1, 1, 4, lit(mantle, 0.7))
    if (back) {
      before(p, q => limb(q, [[cx + 8, top + 5], [cx + 12, top + 10], [sx, top + 7]], 4, glove)); before(p, q => { staff(q, sx, foot - (s > 0 ? 2 : 0)); q.rect(sx - 1, top + 5, 4, 3, lit(glove, 1.3)) }); bead(sx)
      p.rect(cx - 4, hy, 8, 6, glove); p.line(cx - 1, hy + 4, cx - 3 + s, top + 5, INK, 2); p.line(cx + 1, hy + 4, cx + 3 + s, top + 4, INK)
      before(p, q => { q.ellipse(cx, hy - 2, 16, 6.5, (a, b) => ((a * 3 + b * 5) % 7 < 2 ? dark : straw)); q.ellipse(cx, hy - 5, 9, 5.4, ball(straw, cx, hy - 5, 9, 5)); for (const u of [-5, 0, 5]) q.line(cx + u * 0.3, hy - 10, cx + u, hy - 2, dark) })
      return
    }
    p.rect(cx - 5, hy - 3, 10, 9, glove); p.rect(cx - 4, hy - 4, 8, 10, skin); p.rect(cx + 2, hy - 4, 2, 10, lit(skin, 0.8)); p.rect(cx - 4, hy - 5, 8, 2, lit(straw, 0.8)); p.rect(cx - 5, hy - 1, 10, 3, INK); p.rect(cx - 4, hy - 1, 5, 1, hex('#5a4d66')); p.rect(cx - 1, hy + 2, 2, 1, lit(skin, 1.25)); p.rect(cx - 2, hy + 4, 4, 1, lit(skin, 0.55)); p.line(cx + 5, hy + 1, cx + 8, hy + 4 + s, INK)
    amulet(p, cx, top + 9)
    before(p, q => limb(q, [[cx + 9, top + 5], [cx + 11, top + 11], [cx + 6, top + 11 + s]], 4, glove)); p.rect(cx + 4, top + 10 + s, 3, 3, skin); p.line(cx + 9, top + 9, cx + 12, top + 9, lit(glove, 1.6))
    before(p, q => { staff(q, sx, foot - (s > 0 ? 2 : 0)); limb(q, [[cx - 9, top + 5], [cx - 11, top + 10], [sx + 2, top + 8]], 4, glove); q.rect(sx - 1, top + 6, 4, 4, lit(glove, 1.3)); q.rect(sx - 1, top + 6, 2, 1, skin) }); bead(sx)
  } },

  /** The witch-general: a smiling lady of silver, bald, in a high ribbed collar, who from the waist down is a great steel spider. */
  tsaboTavoc: { w: 70, h: 62, body: 40, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', cx = 35, foot = 60, s = legs(step), d = sink(step)
    const steel = hex('#a4adc6'), dim = lit(steel, 0.6), pale = hex('#e4e6f4'), rust = hex('#a8562a'), band = hex('#e08a3c'), teal = hex('#2fc0b4'), red = hex('#d8324a')
    const leg = (q: Pixels, hip: Pt, knee: Pt, toe: Pt, f: RGB) => { bar(q, hip, knee, 3, f, 3.6); bar(q, knee, toe, 3.6, f, 1); q.ellipse(knee[0], knee[1], 2.6, 2.6, lit(f, 1.25)); q.set(knee[0], knee[1], INK); q.line(knee[0], knee[1] + 3, (knee[0] + toe[0] * 2) / 3, (knee[1] + toe[1] * 2) / 3, lit(f, 1.3)) }
    const spear = (q: Pixels, x: number, y: number, low: number) => { q.line(x, y + 6, x, low, hex('#7c4a34'), 2); for (let k = y + 12; k < low - 1; k += 8) q.rect(x, k, 2, 2, teal); q.rect(x - 2, y + 6, 6, 2, teal); q.line(x - 3, y + 6, x - 3, y + 1, teal, 2); q.line(x + 3, y + 6, x + 3, y + 1, lit(teal, 0.75), 2); q.poly([[x - 1, y + 6], [x + 1, y - 2], [x + 3, y + 6]], lit(teal, 1.4)) }
    const eye = (q: Pixels, x: number, y: number) => { q.ellipse(x, y, 2.6, 2.6, INK); q.ellipse(x, y, 1.7, 1.7, teal); q.set(x - 1, y - 1, WHITE) }
    if (side) {
      const x = cx + 11, top = 25 + d
      for (const [k, h] of [[-13, 0], [-4, 1], [6, 0], [14, 1]] as [number, number][]) { const m = h ? s : -s; leg(p, [cx - 2 + k * 0.6, 44], [cx + 1 + k * 1.5, 32 + d], [cx + 3 + k * 1.8 + m * 2.4, foot - (m > 0 ? 3 : 0)], dim) }
      // The spider behind her, scaled below and crusted above.
      p.ellipse(cx - 10, 40 + d, 14, 9.5, ball(steel, cx - 10, 40, 14, 9)); for (let v = 0; v < 4; v++) for (let u = 0; u < 7; u++) { const a = cx - 21 + u * 4 + (v % 2) * 2, b = 37 + v * 3 + d; if (p.solid(a, b) && p.solid(a + 2, b + 1)) { p.set(a, b, dim); p.set(a + 1, b + 1, dim); p.set(a + 2, b, dim) } }
      p.poly([[cx - 25, 41 + d], [cx - 24, 32 + d], [cx - 17, 26 + d], [cx - 8, 27 + d], [cx - 1, 33 + d], [cx - 6, 34 + d], [cx - 13, 33 + d], [cx - 20, 37 + d]], ball(rust, cx - 14, 32, 12, 7)); for (const [u, v] of [[-19, 28], [-14, 25], [-9, 26]]) p.rect(cx + u, v + d, 3, 3, lit(rust, 1.2)); eye(p, cx - 17, 32 + d)
      p.poly([[x - 9, 43], [x - 5, 36 + d], [x + 4, 36 + d], [x + 6, 43], [x + 2, 50], [x - 7, 49]], ball(steel, x - 1, 43, 8, 8)); p.ellipse(x, 44, 2.6, 3.4, dim); p.ellipse(x - 0.5, 43.5, 1.6, 2.4, lit(steel, 1.3))
      // Collar, waist and head.
      const hx = x + 1, hy = top - 8
      for (let i = 0; i < 7; i++) { const t = i / 6; orb(p, hx - 6 - Math.sin(t * 2.4) * 3 + t * 3, top + 9 - t * 25, 4.4 - t * 1.4, 2.6, i % 2 ? rust : lit(rust, 0.8)); p.rect(hx - 10 - Math.sin(t * 2.4) * 2 + t * 4, top + 9 - t * 25, 3, 1, band) }
      p.poly([[x - 4, top], [x + 3, top], [x + 6, top + 4], [x + 3, top + 8], [x + 3, top + 12], [x - 4, top + 12], [x - 3, top + 7]], slab(steel, x - 4, 9)); p.rect(x - 3, top + 9, 6, 1, dim); p.rect(hx - 2, top - 3, 4, 4, lit(pale, 0.8)); p.rect(hx - 3, top, 6, 1, band)
      p.rect(hx - 3, hy - 4, 6, 9, pale); p.rect(hx - 4, hy - 3, 8, 6, pale); p.rect(hx - 4, hy - 1, 2, 4, lit(pale, 0.72)); p.rect(hx - 1, hy - 4, 3, 1, WHITE); p.set(hx + 4, hy + 1, pale); p.rect(hx + 1, hy - 1, 3, 1, red); p.rect(hx + 2, hy, 1, 1, INK); p.rect(hx + 1, hy + 3, 3, 1, red)
      before(p, q => { spear(q, x + 11 + s, 11 - s, 51 - s); limb(q, [[x - 1, top + 3], [x + 3, top + 10], [x + 11 + s, top + 7]], 3.4, pale, 2.8); q.rect(x + 10 + s, top + 5, 4, 3, WHITE) }); orb(p, x - 1, top + 2, 3, 2.6, steel)
      for (const [k, h] of [[-15, 1], [-6, 0], [3, 1], [12, 0]] as [number, number][]) { const m = h ? s : -s; before(p, q => leg(q, [cx - 1 + k * 0.7, 46], [cx + k * 1.55 - 1, 35 + d], [cx + k * 1.95 + m * 2.4 - 1, foot - (m > 0 ? 3 : 0)], steel)) }
      return
    }
    const top = 25 + d, e = back ? 1 : -1
    const legsAll = (far: boolean) => { for (const u of [-1, 1]) for (const [k, i] of (far ? [[0, 0], [1, 1]] : [[2, 2], [3, 3]]) as [number, number][]) { const m = ((i % 2) ^ (u > 0 ? 1 : 0)) ? s : -s, kx = [29, 25, 20, 14][k], ky = [27, 32, 37, 42][k], tx = [32, 28, 22, 14][k]; before(p, q => leg(q, [cx + u * 6, 43], [cx + u * (kx - 4), ky + d], [cx + u * tx, foot - (far ? 3 - k : 0) - (m > 0 ? 4 : 0)], far ? (u < 0 ? lit(steel, 0.8) : dim) : u < 0 ? steel : lit(steel, 0.82))) } }
    // It climbs one shoulder and bends over the bare crown, as a scorpion's tail does.
    const collar = (q: Pixels) => { if (!back) q.poly([[cx - 9, top + 1], [cx - 8, top - 5], [cx - 4, top - 2], [cx + 4, top - 2], [cx + 9, top - 5], [cx + 9, top + 2]], rust); for (let i = 0; i < 8; i++) { const t = i / 7, x = cx - e * (6 + Math.sin(t * 2.9) * 5 - t * 7), y = top + 5 - i * 3.6 + (i > 5 ? (i - 5) * 1.6 : 0), w = 5 - t * 2.4; q.ellipse(x, y, w, 2.9, i % 2 ? rust : lit(rust, 1.15)); q.rect(x - w + 1, y + 1, w * 2 - 2, 1, i % 2 ? band : lit(rust, 0.6)) } }
    const head = (q: Pixels) => {
      const hy = top - 9; q.rect(cx - 2, top - 3, 4, 4, lit(pale, 0.75)); q.rect(cx - 3, hy - 5, 6, 11, pale); q.rect(cx - 4, hy - 4, 8, 8, pale); q.rect(cx + 2, hy - 4, 2, 8, lit(pale, 0.76)); q.rect(cx - 2, hy - 4, 3, 1, WHITE)
      q.line(cx - 4, hy - 2, cx - 2, hy - 1, red); q.line(cx + 3, hy - 2, cx + 1, hy - 1, red); q.rect(cx - 3, hy, 2, 1, INK); q.rect(cx + 1, hy, 2, 1, INK); q.rect(cx - 1, hy + 4, 3, 1, red); q.set(cx + 2, hy + 3, red); q.set(cx + 3, hy - 4, red)
    }
    const torso = (q: Pixels) => { q.poly([[cx - 6, top], [cx + 6, top], [cx + 5, top + 6], [cx + 3, top + 9], [cx + 4, top + 14], [cx - 4, top + 14], [cx - 3, top + 9], [cx - 5, top + 6]], slab(steel, cx - 6, 12)); if (!back) { q.rect(cx - 4, top, 8, 1, band); q.rect(cx - 2, top + 1, 4, 1, band); q.line(cx - 4, top + 5, cx - 1, top + 6, dim); q.line(cx + 1, top + 6, cx + 3, top + 5, dim); q.rect(cx - 1, top + 8, 2, 4, lit(steel, 1.35)) } }
    const arms = (q: Pixels) => {
      const hy = top + 7 - s, x = cx + e * 14 - 1; spear(q, x, 10 - s, 50 - s); limb(q, [[cx + e * 7, top + 2], [cx + e * 10, top + 9], [x + 1, hy]], 3.4, pale, 2.8); q.rect(x - 1, hy - 1, 4, 3, WHITE)
      limb(q, [[cx - e * 7, top + 2], [cx - e * 12, top + 7], [cx - e * 13, top + 1 + s]], 3.4, lit(pale, 0.82), 2.8); for (const u of [-1, 0, 1]) q.line(cx - e * 13, top + s, cx - e * 13 + u * 2, top - 4 + s, lit(pale, 0.9)); orb(q, cx - 7, top + 1, 3, 2.6, steel); orb(q, cx + 7, top + 1, 3, 2.6, lit(steel, 0.8))
    }
    if (back) {
      legsAll(true); before(p, arms); torso(p); p.rect(cx - 2, top - 3, 4, 4, lit(pale, 0.75)); p.rect(cx - 3, top - 14, 6, 11, pale); p.rect(cx - 4, top - 13, 8, 8, pale); p.rect(cx + 2, top - 13, 2, 8, lit(pale, 0.76)); p.rect(cx - 2, top - 13, 3, 1, WHITE); before(p, collar)
      legsAll(false)
      before(p, q => { q.ellipse(cx, 44 + d, 13, 11, ball(steel, cx, 44, 13, 11)); for (let v = 0; v < 5; v++) for (let u = 0; u < 6; u++) { const a = cx - 12 + u * 4 + (v % 2) * 2, b = 41 + v * 3 + d; if (q.solid(a, b) && q.solid(a + 2, b + 1)) { q.set(a, b, dim); q.set(a + 1, b + 1, dim); q.set(a + 2, b, dim) } } q.poly([[cx - 11, 40 + d], [cx - 8, 34 + d], [cx, 32 + d], [cx + 8, 34 + d], [cx + 11, 40 + d], [cx + 4, 43 + d], [cx, 49 + d], [cx - 4, 43 + d]], ball(rust, cx, 39, 11, 8)); eye(q, cx - 5, 38 + d); eye(q, cx + 5, 38 + d) })
      return
    }
    p.ellipse(cx, 38 + d, 14, 9, ball(rust, cx, 38, 14, 9)); eye(p, cx - 11, 36 + d); eye(p, cx + 11, 36 + d)
    legsAll(true); before(p, collar); before(p, torso); head(p)
    before(p, q => { q.ellipse(cx, 45 + d, 9.5, 8, ball(steel, cx, 45, 9, 8)); q.ellipse(cx, 45 + d, 4, 5.4, dim); q.ellipse(cx - 0.5, 44.5 + d, 2.8, 4.2, lit(steel, 1.25)); q.rect(cx - 7, 41 + d, 3, 1, dim); q.rect(cx + 4, 41 + d, 3, 1, dim); q.poly([[cx - 4, 51 + d], [cx - 1, 51 + d], [cx - 3, 55 + d]], band); q.poly([[cx + 1, 51 + d], [cx + 4, 51 + d], [cx + 3, 55 + d]], band) })
    legsAll(false); before(p, arms)
  } },

  /** The dragon of root and fur: the color of clay, wings of violet leaf on boughs of bone, thorns for horns, and a blue beard. */
  rith: { w: 84, h: 66, body: 44, flies: true, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', cx = 42, foot = 64, s = legs(step), d = sink(step), up = [0, 5, 1, -5][step % 4]
    const clay = hex('#bd6a3a'), dim = lit(clay, 0.66), bone = hex('#dd9a5a'), web = hex('#8f86d6'), vein = hex('#5f55a4'), fur = hex('#5d64c8'), claw = hex('#2c2230'), thorn = hex('#f2cf98')
    const wing = (q: Pixels, x: number, y: number, dir: number, k: number, tone: number) => {
      const at = (u: number, v: number): Pt => [x + dir * u * k, y + v * k - (up * u) / 26], elbow = at(9, -10), wrist = at(13, -24), tips = [at(35, -21), at(37, -4), at(28, 7), at(14, 9)], f = lit(web, tone)
      q.poly([[x, y], elbow, wrist, tips[0], at(33, -11), tips[1], at(30, -1), tips[2], at(20, 4), tips[3], at(5, 5)], f)
      for (const [a, b] of [[at(17, -18), at(33, -11)], [at(14, -12), at(30, -1)], [at(11, -7), at(20, 4)], [at(22, -19), at(25, -12)], [at(24, -9), at(20, -5)], [at(28, -8), at(29, -14)]] as [Pt, Pt][]) q.line(a[0], a[1], b[0], b[1], lit(vein, tone))
      for (const t of tips.slice(1)) bar(q, wrist, t, 1.8, lit(bone, tone * 0.86), 1)
      bar(q, wrist, tips[0], 3, lit(bone, tone), 1.2); bar(q, elbow, wrist, 3.4, lit(bone, tone), 3); bar(q, [x, y], elbow, 4.6, lit(bone, tone), 3.6); q.poly([[wrist[0] - 2, wrist[1]], [wrist[0] - dir * 2, wrist[1] - 6], [wrist[0] + 2, wrist[1] + 1]], thorn)
    }
    const paw = (q: Pixels, at: Pt[], f: RGB, dir: number) => { limb(q, at, 7, f, 4.4); const [x, y] = at[at.length - 1]; q.rect(x - 3 + dir, y, 7, 3, f); for (const u of [-3, 0, 3]) q.rect(x + u + dir, y + 2, 2, 2, claw) }
    const tuft = (q: Pixels, pts: Pt[], f: RGB, dx: number, dy: number) => pts.forEach(([x, y], i) => q.poly([[x - 2.6, y], [x + dx + (i % 2 ? s * 0.6 : 0), y + dy - (i % 2)], [x + 2.6, y]], i % 2 ? lit(f, 0.78) : f))
    if (side) {
      wing(p, 47, 31 + d, 1, 0.84, 0.68)
      paw(p, [[29, 44 + d], [23 - s * 2, 51], [26 - s * 4, foot - 4 - (s < 0 ? 2 : 0)]], dim, 1); paw(p, [[51, 43 + d], [55 + s * 2, 50], [52 + s * 3, foot - 4 - (s > 0 ? 2 : 0)]], dim, 1)
      limb(p, [[27, 40 + d], [18, 42 + s], [10, 38 + s], [6, 30], [7, 22 - s], [11, 18 - s]], 10, (a, b) => (a < 24 && (a + b) % 5 < 1 ? dim : clay), 2.4)
      tuft(p, [[36, 31], [41, 29], [46, 29], [51, 30], [55, 32]].map(([a, b]) => [a, b + d]), fur, -3, -6)
      p.poly([[21, 40 + d], [26, 31 + d], [35, 29 + d], [44, 31 + d], [54, 30 + d], [60, 37 + d], [55, 47 + d], [44, 49 + d], [34, 47 + d], [25, 48 + d]], ball(clay, 40, 39, 18, 10))
      for (let i = 0; i < 5; i++) p.line(38 + i * 4, 37 + d + i * 0.4, 36 + i * 4, 45 + d - i * 0.3, dim); tuft(p, [[45, 47], [49, 47], [53, 46], [57, 43]].map(([a, b]) => [a, b + d]), fur, -1, 6)
      before(p, q => paw(q, [[29, 41 + d], [22 + s * 2, 50], [25 + s * 4, foot - 3 - (s > 0 ? 2 : 0)]], clay, 1)); p.poly([[21 + s * 2, 49], [15 + s * 2, 47], [21 + s * 2, 53]], thorn)
      before(p, q => paw(q, [[51, 42 + d], [55 - s * 2, 50], [51 - s * 3, foot - 3 - (s < 0 ? 2 : 0)]], clay, 1))
      // The head, low and forward: thorns before, beard below.
      const hx = 65, hy = 36 + d
      before(p, q => {
        limb(q, [[55, 36 + d], [61, 34 + d]], 12, clay, 10); tuft(q, [[56, 31 + d], [60, 30 + d]], fur, -3, -6)
        q.line(hx - 1, hy - 4, hx + 1, hy - 10, dim, 3); q.line(hx + 1, hy - 10, hx + 7, hy - 14, lit(thorn, 0.75), 2)
        q.poly([[hx - 6, hy - 5], [hx + 2, hy - 7], [hx + 9, hy - 1], [hx + 14, hy + 4], [hx + 13, hy + 8], [hx + 4, hy + 8], [hx - 4, hy + 7]], ball(clay, hx + 2, hy, 11, 8)); q.poly([[hx + 4, hy + 2], [hx + 9, hy - 1], [hx + 14, hy + 4], [hx + 13, hy + 8], [hx + 4, hy + 8], [hx, hy + 6]], fur); q.poly([[hx - 2, hy + 8], [hx + 11, hy + 9], [hx + 9, hy + 12], [hx, hy + 12]], lit(fur, 0.7))
        q.line(hx + 2, hy + 8, hx + 12, hy + 8, INK); for (const u of [5, 8, 11]) q.rect(hx + u, hy + 8, 1, 2, WHITE); q.set(hx + 12, hy + 4, INK); q.rect(hx + 3, hy - 2, 4, 3, INK); q.rect(hx + 4, hy - 2, 3, 2, GOLD); q.rect(hx + 5, hy - 2, 1, 2, INK)
        q.line(hx - 4, hy - 4, hx - 2, hy - 10, clay, 3); q.line(hx - 2, hy - 10, hx + 2, hy - 15, thorn, 2); q.line(hx - 3, hy + 4, hx - 8, hy + 10, bone, 3); q.line(hx - 8, hy + 10, hx - 6, hy + 14, thorn, 2); tuft(q, [[hx + 2, hy + 11], [hx + 6, hy + 11]], fur, -2, 6)
      })
      before(p, q => wing(q, 42, 32 + d, -1, 0.95, 1))
      return
    }
    const wings = () => { wing(p, cx + 7, 34 + d, 1, 0.88, 0.84); wing(p, cx - 7, 34 + d, -1, 0.88, 1) }
    const tail = (q: Pixels) => limb(q, back ? [[cx, 49], [cx + 4, 43], [cx + 12, 41 + s], [cx + 19 + s, 35 + s], [cx + 19 + s * 2, 27 + s], [cx + 14 + s * 2, 24]] : [[cx + 5, 50], [cx + 15, 55], [cx + 22, 50 + s], [cx + 22, 42 + s], [cx + 17, 40]], back ? 8 : 6, back ? (a, b) => ((a - b + 60) % 5 < 1 ? dim : clay) : dim, 2.2)
    if (!back) { tail(p); wings() }
    for (const u of [-1, 1]) { const m = u * s; paw(p, [[cx + u * 9, 48], [cx + u * 14, 52], [cx + u * 12, foot - 3 - (m > 0 ? 3 : 0)]], u < 0 ? lit(clay, 0.9) : dim, 0); p.poly([[cx + u * 16, 49], [cx + u * 21, 47], [cx + u * 16, 54]], thorn) }
    if (back) {
      const hy = 29 + d
      for (const u of [-1, 1]) { p.line(cx + u * 5 - 1, hy, cx + u * 10 - 1, hy - 6, clay, 3); p.line(cx + u * 10 - 1, hy - 6, cx + u * 9 - 1, hy - 13, thorn, 2) } orb(p, cx, hy, 7, 6, clay); tuft(p, [[cx - 4, hy + 2], [cx, hy + 1], [cx + 4, hy + 2]], fur, 0, -8)
      wings(); before(p, q => { q.ellipse(cx, 43 + d, 13, 12, ball(clay, cx, 43, 13, 12)); tuft(q, [[cx - 5, 33 + d], [cx, 32 + d], [cx + 5, 33 + d], [cx - 2, 37 + d], [cx + 2, 37 + d]], fur, 0, -7) }); before(p, tail); return
    }
    orb(p, cx, 42 + d, 12, 12, clay); for (let i = 0; i < 2; i++) p.rect(cx - 5 + i, 48 + i * 3 + d, 10 - i * 2, 1, dim)
    before(p, q => { for (const [u, v] of [[-11, 1], [-9, 7], [-5, 12], [0, 14], [5, 12], [9, 7], [11, 1]]) q.poly([[cx + u * 0.4 - 3, 36 + d], [cx + u * 1.15 + s * 0.6, 37 + v + d], [cx + u * 0.4 + 3, 36 + d]], u % 2 ? fur : lit(fur, 0.8)) })
    const hy = 31 + d
    before(p, q => {
      for (const u of [-1, 1]) { const t = u < 0 ? 1 : 0.8; q.line(cx + u * 5 - 1, hy - 5, cx + u * 10 - 1, hy - 9, lit(clay, t), 4); q.line(cx + u * 10 - 1, hy - 9, cx + u * 11 - 1, hy - 14, lit(bone, t), 3); q.line(cx + u * 11 - 1, hy - 14, cx + u * 8 - 1, hy - 18, lit(thorn, t), 2); q.line(cx + u * 6 - 1, hy + 3, cx + u * 11 - 1, hy + 6, lit(bone, t), 3); q.line(cx + u * 11 - 1, hy + 6, cx + u * 11 - 1, hy + 10, lit(thorn, t), 2) }
      orb(q, cx, hy - 1, 8, 7, clay); q.poly([[cx - 6, hy + 1], [cx, hy - 3], [cx + 6, hy + 1], [cx + 6, hy + 9], [cx + 3, hy + 12], [cx - 3, hy + 12], [cx - 6, hy + 9]], slab(fur, cx - 6, 12)); q.rect(cx - 1, hy - 7, 2, 7, lit(clay, 1.25))
      for (const u of [-1, 1]) { const x = u < 0 ? cx - 7 : cx + 3; q.rect(x, hy - 2, 4, 3, INK); q.rect(x, hy - 1, 4, 2, GOLD); q.rect(u < 0 ? x + 2 : x + 1, hy - 1, 1, 2, INK) }
      q.set(cx - 3, hy + 5, INK); q.set(cx + 2, hy + 5, INK); q.rect(cx - 5, hy + 8, 10, 1, INK); for (const u of [-5, -2, 1, 4]) q.rect(cx + u, hy + 8, 1, 2, WHITE); tuft(q, [[cx - 2, hy + 12], [cx + 2, hy + 12]], fur, 0, 5)
    })
  } },

  /** Quicker than the eye: a striped mongoose all bristle and streak, very pleased with the blue snake it has caught, which isn't. */
  blurredMongoose: { w: 78, h: 42, body: 31, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', cx = 39, foot = 40, s = legs(step), d = sink(step)
    const fur = hex('#c9712c'), dark = hex('#74381a'), dim = lit(fur, 0.7), tan = hex('#f0b568'), blue = hex('#6f7be0'), pink = hex('#c9a4ec'), claw = hex('#3a2420')
    const coat = (cy: number): Fill => (x, y) => ((x + Math.round(Math.sin(y * 1.1)) + 60) % 5 < 2 && y < cy ? dark : y > cy + 4 ? tan : fur)
    const snake = (q: Pixels, at: Pt[], end = 3.4) => { limb(q, at, 4.4, (x, y) => ((x + y) % 4 < 1 ? lit(blue, 0.7) : blue), end) }
    const brush = (q: Pixels, x: number, y: number, ang: number, long: number) => { for (let i = 0; i < 9; i++) { const a = ang + (i - 4) * 0.085, l = long * (0.72 + 0.28 * Math.sin(i * 2.3 + step * 1.7)), ex = x + Math.cos(a) * l, ey = y + Math.sin(a) * l; bar(q, [x, y + (i - 4) * 0.5], [ex, ey], 4.6, [fur, dark, lit(fur, 1.2), fur, tan, dark, fur, lit(fur, 1.2), dark][i], 1.2) } }
    if (side) {
      const y = 25 + d, gallop: [number, number, RGB][] = [[32, -s, dim], [51, s, dim], [28, s, fur], [48, -s, fur]]
      const w = [0, -0.16, -0.05, 0.14][step % 4]
      brush(p, 28, y - 1, Math.PI + 0.32 + w, 25)
      for (const [x, m, f] of gallop) { limb(p, [[x, y + 4], [x + m * 4 - 1, y + 9], [x + m * 6 + 1, foot - 2 - (m > 0 ? 2 : 0)]], 4.6, f, 3); p.rect(x + m * 6, foot - 2 - (m > 0 ? 2 : 0), 5, 2, f); for (const u of [1, 3, 5]) p.set(x + m * 6 + u, foot - (m > 0 ? 2 : 0), claw) }
      limb(p, [[28, y + 1], [35, y - 2 - d], [43, y - 1 - d], [51, y], [56, y - 4]], 12, coat(y + 2), 10)
      for (let i = 0; i < 7; i++) p.line(26 + i * 4, y - 6 + Math.abs(i - 2) * 0.6 - d, 23 + i * 4, y - 9 + Math.abs(i - 2) * 0.6 - d, i % 2 ? dark : fur)
      const hx = 59, hy = y - 7
      before(p, q => { q.poly([[hx - 7, hy - 3], [hx - 2, hy - 6], [hx + 4, hy - 4], [hx + 11, hy + 1], [hx + 11, hy + 3], [hx + 3, hy + 5], [hx - 6, hy + 6]], ball(fur, hx, hy, 10, 7)); q.poly([[hx - 3, hy + 5], [hx + 4, hy + 5], [hx + 9, hy + 6], [hx + 5, hy + 9], [hx - 2, hy + 9]], tan); q.rect(hx + 10, hy + 1, 2, 2, claw); q.ellipse(hx - 4, hy - 3, 2.6, 2.6, dark); q.rect(hx - 5, hy - 4, 2, 2, pink); q.rect(hx + 2, hy - 2, 3, 3, INK); q.rect(hx + 2, hy - 2, 2, 2, hex('#ffd84a')); q.rect(hx + 3, hy - 2, 1, 2, INK); q.line(hx - 2, hy + 2, hx + 1, hy + 3, dark) })
      // The snake, held across the jaws, looks out with some concern.
      before(p, q => { const k = s * 1.4; snake(q, [[hx + 6, hy + 5], [hx + 4 - k, hy + 11], [hx + 6 - k, hy + 16], [hx + 10 - k, hy + 16]]); q.poly([[hx + 8 - k, hy + 13], [hx + 13 - k, hy + 13], [hx + 14 - k, hy + 16], [hx + 13 - k, hy + 19], [hx + 8 - k, hy + 19]], pink); q.rect(hx + 10 - k, hy + 14, 2, 2, WHITE); q.set(hx + 11 - k, hy + 15, INK); if (d) q.line(hx + 13 - k, hy + 18, hx + 14 - k, hy + 20, hex('#e2483a')) })
      p.rect(hx + 5, hy + 4, 1, 2, WHITE); p.rect(hx + 8, hy + 3, 1, 2, WHITE)
      return
    }
    const wag = [0, 0.34, 0, -0.34][step % 4]
    // It lies across the jaws like a stick, and hangs at both ends.
    const drape = (q: Pixels, u: number, head: boolean) => { const k = u * s, hy = 15 + d; snake(q, [[cx, hy + 8], [cx + u * 9, hy + 8 - k * 0.6], [cx + u * 13, hy + 11 - k], [cx + u * 13, hy + (head ? 14 : 18) - k]], head ? 4 : 1.4); if (!head) return; const x = cx + u * 13, y = hy + 17 - k; q.ellipse(x, y, 4, 3.4, back ? blue : pink); if (!back) { q.rect(x - 3, y - 2, 2, 3, WHITE); q.rect(x + 1, y - 2, 2, 3, WHITE); q.set(x - 2, y, INK); q.set(x + 1, y, INK); if (d) q.line(x, y + 3, x, y + 5, hex('#e2483a')) } }
    if (back) {
      drape(p, 1, true); drape(p, -1, false); for (const u of [-1, 1]) p.ellipse(cx + u * 6, 13 + d, 2.8, 2.8, dark); orb(p, cx, 17 + d, 7, 6, fur)
      for (const u of [-1, 1]) { const m = u * s, x = cx + u * 6 - 2; p.rect(x, 30, 5, 9 - (m > 0 ? 2 : 0), u < 0 ? fur : dim); p.rect(x - 1, foot - 2 - (m > 0 ? 2 : 0), 6, 2, dim); for (const k of [0, 2, 4]) p.set(x + k, foot - (m > 0 ? 2 : 0), claw) }
      before(p, q => q.ellipse(cx, 26 + d, 9, 8.4, (x, y) => ((y + Math.abs(x - cx) * 0.5) % 4 < 1.6 ? dark : x > cx + 5 ? dim : fur))); before(p, q => brush(q, cx, 27 + d, -Math.PI / 2 + 0.1 + wag, 22)); return
    }
    brush(p, cx + 5, 26 + d, -0.95 + wag, 23)
    for (const u of [-1, 1]) { const m = u * s, x = cx + u * 6 - 2; p.rect(x, 28, 5, 11 - (m > 0 ? 3 : 0), u < 0 ? fur : dim); p.rect(x - 1, foot - 2 - (m > 0 ? 3 : 0), 6, 2, u < 0 ? tan : dim); for (const k of [0, 2, 4]) p.set(x + k, foot - (m > 0 ? 3 : 0), claw) }
    p.ellipse(cx, 27 + d, 8, 8, (x, y) => (Math.abs(x - cx) < 4 ? tan : (x + y) % 4 < 1 ? dark : x > cx ? dim : fur))
    const hy = 15 + d
    before(p, q => { q.ellipse(cx, hy + 8, 4, 3.4, hex('#a83a44')); drape(q, -1, true); drape(q, 1, false) })
    before(p, q => {
      for (const u of [-1, 1]) { q.ellipse(cx + u * 6.5, hy - 3, 2.6, 2.8, u < 0 ? dark : lit(dark, 0.8)); q.rect(cx + u * 7 - 1, hy - 4, 2, 2, pink); for (const k of [0, 3]) bar(q, [cx + u * 4, hy + 1 + k], [cx + u * (10 - k * 0.6), hy + 3 + k * 1.2], 3, k ? dark : fur, 1) }
      q.poly([[cx - 4, hy - 7], [cx + 4, hy - 7], [cx + 7, hy - 2], [cx + 6, hy + 3], [cx + 3, hy + 7], [cx - 3, hy + 7], [cx - 6, hy + 3], [cx - 7, hy - 2]], ball(fur, cx, hy, 8, 8)); for (const u of [-3, 0, 3]) q.line(cx + u * 0.6 - 0.5, hy - 7, cx + u - 0.5, hy - 4, dark)
      q.poly([[cx - 1, hy - 3], [cx + 1, hy - 3], [cx + 4, hy + 7], [cx - 4, hy + 7]], tan); q.rect(cx - 2, hy + 4, 4, 2, claw); q.rect(cx - 0.5, hy + 6, 1, 1, claw)
      for (const x of [cx - 6, cx + 2]) { q.line(x, x < cx ? hy - 3 : hy - 2, x + 3, x < cx ? hy - 2 : hy - 3, dark); q.rect(x + (x < cx ? 0 : 1), hy - 1, 3, 3, hex('#ffd84a')); q.rect(x + (x < cx ? 1 : 2), hy - 1, 1, 3, INK) }
    })
    for (const u of [-3, 2]) p.rect(cx + u, hy + 7, 1, 2, WHITE)
  }, spark(p, view, step) {
    // What the eye still sees of where it was.
    if (view !== 'side' || step % 2 === 0) return
    for (const [x, y, l] of [[2, 14, 5], [9, 30, 7], [4, 25, 4], [16, 12, 4]]) p.rect(x + step, y + step, l, 1, hex(y % 2 ? '#e0a060' : '#c9712c'))
  } },
} satisfies Record<string, Beast>
