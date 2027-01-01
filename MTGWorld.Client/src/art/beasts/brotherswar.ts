import { type Fill, hex, lit, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, INK, legs, sink, slab, WHITE } from './tools.ts'

type Pt = [number, number]

/** A limb through several joints, round at each, from one thickness to another. */
const limb = (p: Pixels, at: Pt[], wide: number, f: Fill, end = wide) => at.forEach((a, i) => {
  const w = (k: number) => wide + ((end - wide) * k) / Math.max(1, at.length - 1)
  p.ellipse(a[0], a[1], w(i) / 2, w(i) / 2, f)
  if (!i) return
  const [x0, y0] = at[i - 1], [x1, y1] = a, n = Math.hypot(x1 - x0, y1 - y0) || 1, u = -(y1 - y0) / n / 2, v = (x1 - x0) / n / 2, s = w(i - 1), t = w(i)
  p.poly([[x0 + u * s, y0 + v * s], [x1 + u * t, y1 + v * t], [x1 - u * t, y1 - v * t], [x0 - u * s, y0 - v * s]], f)
})
/** Something in front of what is painted already, with a dark edge where the two meet to tell them apart. */
const before = (p: Pixels, draw: (q: Pixels) => void) => {
  const q = new Pixels(p.w, p.h), own = new Pixels(p.w, p.h)
  draw(q); own.data.set(q.data); q.outline()
  for (let y = 0; y < q.h; y++) for (let x = 0; x < q.w; x++) if (own.solid(x, y) || (q.solid(x, y) && p.solid(x, y))) { const k = (y * q.w + x) * 4; p.set(x, y, [q.data[k], q.data[k + 1], q.data[k + 2]]) }
}
/** A smooth way through some points, as so many more of them. */
const curve = (at: Pt[], n = 6): Pt[] => {
  const out: Pt[] = []
  for (let i = 0; i + 1 < at.length; i++) {
    const a = at[Math.max(0, i - 1)], b = at[i], c = at[i + 1], e = at[Math.min(at.length - 1, i + 2)]
    for (let k = 0; k < n; k++) { const t = k / n, f = (j: 0 | 1) => 0.5 * (2 * b[j] + (c[j] - a[j]) * t + (2 * a[j] - 5 * b[j] + 4 * c[j] - e[j]) * t * t + (3 * b[j] - a[j] - 3 * c[j] + e[j]) * t ** 3); out.push([f(0), f(1)]) }
  }
  return [...out, at[at.length - 1]]
}
/** Points given from the middle of the body, turned about for the back, and sunk with the step. */
const from = (cx: number, e: number, d: number) => (...pts: Pt[]): Pt[] => pts.map(([u, v]) => [cx + e * u, v + d])

interface Look { skin: RGB; iris: RGB; brow: RGB; lips: RGB; glance?: number; stern?: number; lash?: boolean }
/** A face from the front, its crown at y and its middle at x: eyes that glance aside, brows that may frown. */
const face = (q: Pixels, x: number, y: number, o: Look) => {
  const dim = lit(o.skin, 0.8), g = o.glance ?? 0, f = o.stern ?? 0
  q.poly([[x - 7, y], [x + 7, y], [x + 7, y + 8], [x + 5, y + 13], [x + 2, y + 16], [x - 2, y + 16], [x - 5, y + 13], [x - 7, y + 8]], u => (u > x + 3 ? dim : o.skin))
  for (const k of [-1, 1]) {
    const l = k < 0 ? x - 5 : x + 2, i = g > 0 || (!g && k < 0) ? l + 1 : l
    q.rect(l, y + 7, 3, 3, WHITE); q.rect(i, y + 7, 2, 3, o.iris); q.rect(g > 0 ? i + 1 : i, y + 8, 1, 2, INK); q.rect(l, y + 6, 3, 1, o.lash ? INK : lit(o.brow, 0.8))
    if (o.lash) q.set(k < 0 ? l - 1 : l + 3, y + 7, INK)
    q.line(l - (k < 0 ? 1 : 0), y + 4 - (k < 0 ? 0 : -f), l + 2 + (k > 0 ? 1 : 0), y + 4 + (k < 0 ? f : 0), o.brow)
  }
  q.rect(x + (g < 0 ? -1 : 0), y + 10, 1, 2, lit(o.skin, 0.7)); q.rect(x - 2 + Math.sign(g), y + 13, 4, 1, o.lips)
}
/** The same one from the side, looking right. */
const profile = (q: Pixels, x: number, y: number, o: Look) => {
  const dim = lit(o.skin, 0.8)
  q.poly([[x - 4, y], [x + 6, y], [x + 6, y + 6], [x + 9, y + 10], [x + 7, y + 11], [x + 7, y + 14], [x + 4, y + 17], [x - 1, y + 16], [x - 5, y + 11]], u => (u < x ? dim : o.skin))
  q.rect(x + 3, y + 7, 3, 3, WHITE); q.rect(x + 4, y + 7, 2, 3, o.iris); q.rect(x + 5, y + 8, 1, 2, INK); q.rect(x + 3, y + 6, 3, 1, o.lash ? INK : lit(o.brow, 0.8)); q.line(x + 2, y + 4, x + 6, y + 4 + (o.stern ?? 0), o.brow); q.rect(x + 4, y + 13, 3, 1, o.lips)
}
const fist = (q: Pixels, [x, y]: Pt, f: RGB, r = 2.8) => { q.ellipse(x, y, r, r, f); q.rect(x - 1, y, 3, 1, lit(f, 0.72)) }

/** A straight piece, which may taper. */
const bar = (p: Pixels, [x0, y0]: Pt, [x1, y1]: Pt, wide: number, f: Fill, end = wide) => {
  const n = Math.hypot(x1 - x0, y1 - y0) || 1, u = -(y1 - y0) / n / 2, v = (x1 - x0) / n / 2
  p.poly([[x0 + u * wide, y0 + v * wide], [x1 + u * end, y1 + v * end], [x1 - u * end, y1 - v * end], [x0 - u * wide, y0 - v * wide]], f)
}
export const BROTHERSWAR = {
  /** The young prince, long before the white beard: sandy hair combed back, a black coat with violet panels and a blue scarf, bronze on one shoulder, a staff with a beaked head over a red stone; his free hand rests on a round machine that trots along, and sparks. */
  urzaPrinceOfKroog: { w: 92, h: 70, body: 45, paint(p, view, step) {
    const s = legs(step), d = sink(step), side = view === 'side', back = view === 'back', e = back ? -1 : 1, foot = 67, cx = side ? 54 : back ? 53 : 39, at = from(cx, e, d), P = (u: number, v: number) => at([u, v])[0]
    const skin = hex('#dcae8c'), coat = hex('#35313f'), night = hex('#211e2b'), edge = hex('#575165'), plum = hex('#8a5cae'), lilac = hex('#b58ad2'), blue = hex('#4f9cc8'), bronze = hex('#a98648'), dull = hex('#6f5532'), pale = hex('#e2c988'), sand = hex('#a08562'), straw = hex('#cfb68c'), ash = hex('#8b8179'), stub = hex('#8f7152'), wood = hex('#7d5b46'), grey = hex('#a9aebd')
    const look: Look = { skin, iris: hex('#3f78b8'), brow: hex('#5f4a34'), lips: hex('#8f5444'), stern: 1 }
    const staff = (q: Pixels, [x0, y0]: Pt, [x1, y1]: Pt, k: number) => {
      bar(q, [x0, y0], [x1, y1], 2.4, wood); q.line(x0, y0, x1, y1, lit(wood, 1.3))
      const u = x1, v = y1
      q.poly([[u - k * 2, v + 4], [u - k * 2, v - 3], [u + k * 2, v - 7], [u + k * 7, v - 9], [u + k * 11, v - 6], [u + k * 14, v - 1], [u + k * 9, v - 3], [u + k * 6, v - 2], [u + k * 9, v + 1], [u + k * 4, v + 1], [u + k * 3, v + 4]], bronze); q.line(u + k, v - 6, u + k * 9, v - 7, pale); q.poly([[u + k, v - 5], [u - k * 5, v - 9], [u - k * 2, v]], bronze)
    }
    const stone = (q: Pixels, [x, y]: Pt) => { q.ellipse(x, y, 3.2, 3.4, hex('#d81f3c')); q.rect(x - 2, y - 2, 2, 2, hex('#ffb0b4')) }
    // The machine under his hand: a silver ball with a band of bronze flames, one blue eye, and two quick little feet.
    const ward = (q: Pixels, x: number, y: number, look: number) => {
      for (const k of [-1, 1]) { const up = s * k > 0 ? 2 : 0; q.rect(x + k * 5 - 1 + (side ? s * k * 2 : 0), y + 8, 3, foot - y - 9 - up, dull); q.rect(x + k * 5 - 3 + (side ? s * k * 2 + 1 : 0), foot - 2 - up, 6, 3, bronze) }
      q.ellipse(x, y, 12, 11, ball(grey, x, y, 12, 11)); q.ellipse(x - 4, y - 6, 3, 1.6, WHITE)
      for (let i = -11; i < 11; i++) { const h = Math.sqrt(1 - (i / 12) ** 2), v = y + 3 * h; q.rect(x + i, v, 1, 3, bronze); q.rect(x + i, v, 1, 1, pale) }
      for (const u of [-7, -1, 5]) q.poly([[x + u - 2, y + 3], [x + u + 3, y - 4], [x + u + 3, y + 3]], bronze)
      if (look) { const u = x + (look - 1) * 8; q.ellipse(u, y - 2, look > 1 ? 2.6 : 3.6, 3.6, dull); q.ellipse(u, y - 2, look > 1 ? 1.8 : 2.6, 2.6, hex('#6fb4ff')); q.rect(u - 1, y - 3, 2, 2, WHITE) }
    }
    const pauldron = (q: Pixels, [x, y]: Pt, k: number) => {
      for (let i = 0; i < 4; i++) q.rect(x - 6 + i * 3, y + 3, 3, 5 - (i % 2), i % 2 ? plum : lilac)
      q.ellipse(x, y, 7, 5, ball(bronze, x, y, 7, 5)); q.line(x - 6, y + 2, x + 5, y + 2, dull); q.line(x - 3, y - 3, x + 2, y - 4, pale); q.ellipse(x - k, y - 0.5, 1.8, 1.8, pale)
    }
    const boot = (q: Pixels, x: number, up: number, f: number, toe = 0) => { q.rect(x - 3, 56, 6, foot - 57 - up, lit(night, f)); q.rect(x - 3 + Math.min(0, toe), foot - 3 - up, 7 + Math.abs(toe), 3, lit(hex('#4b3c3a'), f)) }
    if (side) {
      before(p, q => ward(q, cx - 32, 54 + d * 0.5, 2))
      before(p, q => boot(q, cx - 1 - s * 4, s > 0 ? 2 : 0, 1, 3)); before(p, q => boot(q, cx + 1 + s * 4, s < 0 ? 2 : 0, 1.5, 3))
      before(p, q => { limb(q, [P(-2, 30), P(-12, 36), P(-20, 39)], 6, lit(coat, 0.75), 5); q.rect(cx - 23, 37 + d, 2, 5, plum) }); before(p, q => { q.ellipse(cx - 26, 40.5 + d, 3, 2, skin) })
      before(p, q => { q.poly([...at([-6, 27], [6, 27], [7, 42]), [cx + 8 + s, 60], [cx - 9 - s, 62], ...at([-7, 42])], slab(coat, cx - 8, 16)); q.poly([...at([2, 28], [6, 28], [7, 42]), [cx + 8 + s, 56], [cx + 4 + s, 56], ...at([3, 42])], plum); q.rect(cx - 7, 42 + d, 14, 2, dull); q.line(cx - 2, 46 + d, cx - 4 - s, 60, edge) })
      before(p, q => { q.poly(at([-5, 21], [5, 23], [8, 29], [-6, 30]), plum); q.line(...P(-5, 22), ...P(-5, 29), lilac); q.line(...P(5, 25), ...P(7, 33), blue, 2) })
      before(p, q => { q.ellipse(cx - 1, 15 + d, 7, 8, sand); profile(q, cx, 7 + d, look); q.poly(at([0, 15], [3, 19], [7, 18], [8, 22], [5, 26], [0, 24]), stub); q.rect(cx + 5, 20 + d, 3, 1, look.lips) })
      before(p, q => { q.poly(at([5, 9], [6, 5], [2, 3], [-5, 4], [-9, 9], [-10, 16], [-12, 23], [-6, 24], [-3, 18], [1, 16], [0, 11], [3, 9]), sand); q.line(...P(4, 6), ...P(-5, 9), straw, 2); q.line(...P(-5, 9), ...P(-8, 16), straw); q.line(...P(-1, 14), ...P(-4, 20), ash, 2) })
      const h = P(13, 42 + s); before(p, q => { staff(q, [h[0] - 5, foot], [h[0] + 7, 18 + d + s], 1); stone(q, [h[0] + 7, 24 + d + s]) })
      before(p, q => { limb(q, [P(0, 32), P(2, 41), [h[0] - 3, h[1]]], 6.4, coat, 6.6); q.line(h[0] - 4, h[1] - 3, h[0] - 3, h[1] + 3, lilac, 2) }); before(p, q => fist(q, h, skin)); before(p, q => pauldron(q, P(-1, 30), 1))
      return
    }
    const arm = () => { const h = P(-18, 43 - s); before(p, q => { staff(q, [cx - e * 7, foot], [cx - e * 24, 17 + d - s], -e); stone(q, [cx - e * 22.4, 24 + d - s]) }); before(p, q => { limb(q, [P(-10, 32), P(-12, 42), [h[0] + e * 4, h[1] + 1]], 6.6, coat, 6.4); q.line(h[0] + e * 3, h[1] - 2, h[0] + e * 3, h[1] + 4, lilac, 2) }); before(p, q => fist(q, [h[0], h[1]], skin)) }
    const reach = () => { before(p, q => { limb(q, [P(10, 32), P(16, 38), P(21, 38)], 6.4, lit(coat, 0.85), 5.4); q.rect(cx + e * 23 - 1, 35.5 + d, 2, 6, plum) }); before(p, q => { q.ellipse(cx + e * 27, 40 + d, 3.6, 2.2, skin) }) }
    if (!back) { before(p, q => ward(q, cx + 31, 54 + d * 0.5, 1)); reach() } else arm()
    for (const k of [-1, 1]) before(p, q => boot(q, cx + k * 5, s * k > 0 ? 3 : 0, k < 0 ? 1.5 : 1.1))
    before(p, q => {
      q.poly([...at([-10, 28], [10, 28], [8, 42]), [cx + e * 11, 60 + (s > 0 ? 0 : 1)], [cx + e * 2, 62], [cx - e * 2, 62], [cx - e * 11, 60 + (s < 0 ? 0 : 1)], ...at([-8, 42])], slab(coat, cx - 10, 20))
      if (back) { q.line(cx, 44 + d, cx, 61, night, 2); q.poly(at([-4, 30], [4, 30], [3, 41], [-3, 41]), plum); q.line(...P(-3, 30), ...P(-2, 40), lilac); q.rect(cx - 8, 41 + d, 16, 2, dull); return }
      q.poly([...at([-3, 28], [3, 28], [3, 42]), [cx + 3, 61], [cx - 2, 61]], night); q.line(...P(1, 30), ...P(3, 40), blue, 2); q.line(...P(3, 40), ...P(0, 46), blue); q.line(...P(0, 46), cx + 2, 54, blue)
      q.poly([...at([-7, 28], [-3, 28], [-2, 42]), [cx - 2, 55], [cx - 7, 55]], plum); q.line(...P(-7, 30), cx - 7, 54, lilac); q.poly([...at([3, 28], [7, 28], [6, 42]), [cx + 7, 55], [cx + 4, 55]], lit(plum, 0.8))
      q.rect(cx - 8, 42 + d, 6, 2, dull); q.rect(cx + 4, 42 + d, 5, 2, dull)
    })
    if (!back) arm(); else { reach(); before(p, q => ward(q, cx - 31, 54 + d * 0.5, 0)); before(p, q => q.ellipse(cx - 27, 41 + d, 3.6, 2, skin)) }
    before(p, q => { if (back) { q.poly(at([-7, 21], [7, 21], [9, 30], [-9, 30]), plum); q.line(...P(-7, 22), ...P(7, 22), lilac) } else { q.poly(at([-9, 20], [-4, 25], [-1, 33], [-8, 31]), lilac); q.poly(at([9, 20], [4, 25], [1, 33], [8, 31]), plum); q.poly(at([-3, 24], [3, 24], [1, 32]), blue) } })
    before(p, q => pauldron(q, P(-11, 30), e))
    if (back) { before(p, q => { q.poly(at([-5, 3], [5, 3], [9, 8], [9, 19], [7, 26], [3, 23], [0, 27], [-3, 24], [-7, 26], [-9, 19], [-9, 8]), sand); for (const u of [-5, -1, 3]) q.line(cx + u * 0.6, 6 + d, cx + u, 22 + d, u === 3 ? ash : straw, 2) }); return }
    before(p, q => { q.poly(at([-5, 4], [4, 4], [9, 9], [9, 18], [-9, 18], [-9, 9]), sand); face(q, cx, 7 + d, look); q.poly(at([-7, 14], [-5, 18], [-3, 19], [3, 19], [5, 18], [7, 14], [7, 21], [3, 26], [-3, 26], [-7, 21]), stub); q.rect(cx - 2, 21 + d, 4, 1, look.lips); q.rect(cx - 3, 24 + d, 2, 1, ash); q.rect(cx + 1, 24 + d, 2, 1, ash) })
    before(p, q => { q.poly(at([-9, 20], [-10, 10], [-7, 4], [-2, 2], [4, 2], [8, 5], [10, 11], [9, 20], [7, 17], [7, 10], [4, 7], [-1, 8], [-3, 6], [-6, 10], [-7, 17]), sand); q.line(...P(-2, 3), ...P(-7, 8), straw, 2); q.line(...P(1, 3), ...P(7, 7), straw); q.line(...P(-1, 3), ...P(-3, 6), stub); q.rect(cx - 9, 13 + d, 1, 6, ash); q.rect(cx + 8, 13 + d, 1, 6, ash) })
  }, spark(p, view, step) {
    const d = sink(step), x = view === 'side' ? 26 : view === 'back' ? 25 : 67, y = 40 + d, k = step % 4, c = hex('#8ab8ff')
    for (let i = 0; i < 7; i++) { const a = -Math.PI * (0.04 + i * 0.155), n = 5 + ((i * 2 + k) % 4) * 2; for (let r = 4; r < n; r++) p.set(x + Math.cos(a) * r, y + Math.sin(a) * r, r < 6 ? WHITE : c) }
  } },

  /** The other brother, shouting, in a wrapped vest of old rose leather: a broad curved blade that glows red held low, a green stone burning in his raised fist, and over his shoulder the dragon engine with a furnace behind its ribs. */
  mishraTamerOfMakFawa: { w: 108, h: 86, body: 47, glow: 0.1, paint(p, view, step) {
    const s = legs(step), d = sink(step), side = view === 'side', back = view === 'back', e = back ? -1 : 1, foot = 83, cx = side ? 70 : back ? 40 : 68, at = from(cx, e, d), P = (u: number, v: number) => at([u, v])[0], w = [0, 1, 0, -1][step % 4]
    const skin = hex('#cf9670'), jet = hex('#2b2430'), gloss = hex('#5b4c66'), rose = hex('#925f68'), blush = hex('#c9938f'), wine = hex('#7c2438'), umber = hex('#3c2c30'), strap = hex('#8a5a3c'), steel = hex('#8e8a98')
    const hide = hex('#4b4858'), dusk = hex('#2e2b3a'), bone = hex('#8a869a'), hot = hex('#ff7a22'), heat = hex('#ffc64a'), ember = hex('#c93a1c')
    const look: Look = { skin, iris: hex('#7a4a2c'), brow: jet, lips: hex('#7c2a2c'), stern: 2 }
    const shout = (q: Pixels, x: number, y: number, n: number) => { q.rect(x + (n > 4 ? 1 : 0), y - 1, n - (n > 4 ? 2 : 0), 1, WHITE); q.rect(x, y, n, 4, hex('#5a1420')); q.rect(x + 1, y + 3, n - 2, 1, hex('#c8585c')) }
    const sabre = (q: Pixels, [x, y]: Pt, k: number) => {
      const at = (pts: Pt[]) => curve(pts.map(([u, v]): Pt => [x + k * u, y + v]), 6), out = at([[-2, 1], [-1, 9], [5, 17], [16, 21], [30, 12]]), inn = at([[3, 1], [4, 7], [9, 12], [17, 13], [30, 12]]), n = out.length - 1
      for (let i = 0; i < n; i++) q.poly([out[i], out[i + 1], inn[i + 1], inn[i]], i < 4 ? hex('#5c4a58') : i < 7 ? hex('#8e3446') : i % 7 === 3 ? hex('#ff7a62') : hex('#dc3a42'))
      for (let i = 4; i < n; i++) q.line(...out[i], ...out[i + 1], hex('#ffb08e')); for (let i = 1; i < n - 4; i++) q.line(...inn[i], ...inn[i + 1], hex('#7a2036'))
      q.line(x - k * 4, y + 1, x + k * 5, y - 1, steel, 2); q.line(x - k, y - 2, x - k * 3, y - 6, umber, 2)
    }
    const gem = (q: Pixels, [x, y]: Pt) => { q.poly([[x - 4, y], [x - 2, y - 5], [x + 2, y - 6], [x + 4, y - 1], [x + 2, y + 3], [x - 3, y + 3]], hex('#3ecb4a')); q.poly([[x - 2, y - 1], [x - 1, y - 4], [x + 2, y - 4], [x + 1, y]], hex('#d6ffb0')) }
    const leg = (q: Pixels, a: Pt, b: Pt, c: Pt, f: number, toe: number) => { limb(q, [a, b, c], 7.4, lit(umber, f), 5.6); q.rect(c[0] - 3 + Math.min(0, toe), c[1] + 1, 7 + Math.abs(toe), 3, lit(strap, f * 0.75)) }
    const guard = (q: Pixels, [x, y]: Pt, f: number) => { q.ellipse(x, y, 6.4, 5, ball(lit(steel, f), x, y, 7, 5)); q.line(x - 5, y + 2, x + 4, y + 2, umber); q.line(x - 4, y, x + 4, y, lit(steel, f * 0.7)) }
    // The engine: plates and blades over a hollow chest, and fire in the hollow.
    const claw = (q: Pixels, x0: number, y0: number, x1: number, up: number, f: RGB, k: number) => { limb(q, [[x0, y0], [x1 - k * 3, (y0 + foot) / 2 - 2], [x1, foot - 3 - up]], 7, f, 4); for (const u of [-3, 0, 3]) q.poly([[x1 + u - 1, foot - 4 - up], [x1 + u + 2, foot - 4 - up], [x1 + u + k * 2, foot + 1 - up]], bone) }
    const engineSide = () => {
      const y = 57 + d, t = curve([[22, y], [12, y + 4 + w], [6, y - 6 + w * 2], [10, y - 16 + w * 3]], 5)
      before(p, q => { limb(q, t, 7, dusk, 2); t.forEach(([a, b], i) => { if (i % 3 === 1) q.poly([[a - 1, b - 2], [a - 5, b - 5], [a + 2, b + 2]], bone) }) })
      for (const [x, k, f] of [[24, -s, 0.7], [44, s, 0.7], [20, s, 1], [40, -s, 1]] as [number, number, number][]) before(p, q => claw(q, x, y + 2, x + k * 4, k > 0 ? 2 : 0, lit(hide, f), 1))
      before(p, q => { q.poly([[14, y - 4], [26, y - 11], [44, y - 12], [52, y - 4], [50, y + 6], [34, y + 9], [18, y + 7]], ball(hide, 33, y, 20, 11)); for (let i = 0; i < 4; i++) q.line(20 + i * 6, y - 8, 18 + i * 6, y + 5, dusk) })
      for (let i = 0; i < 4; i++) before(p, q => q.poly([[18 + i * 7, y - 7 - i], [10 + i * 6, y - 24 - i * 3 - w * (i % 2 ? 1 : -1)], [26 + i * 7, y - 9 - i]], i % 2 ? bone : hide))
      const neck = curve([[44, y - 2], [53, y - 13], [47, y - 27], [53, 17 + d + w]], 6)
      before(p, q => { limb(q, neck, 14, hide, 9); neck.forEach(([a, b], i) => { q.ellipse(a + 2.5, b, 3.6 - i * 0.05, 2.6, i % 2 ? hot : dusk); if (i % 2) q.rect(a + 2, b, 3, 1, heat); if (i % 4 === 1) q.poly([[a - 5, b - 3], [a - 12, b - 6], [a - 4, b + 3]], bone) }) })
      const x = 54, v = 13 + d + w
      before(p, q => { q.poly([[x - 9, v - 3], [x - 20, v - 9], [x - 4, v - 7], [x + 1, v - 11], [x + 5, v - 6], [x + 20, v - 2], [x + 21, v + 1], [x + 4, v + 4], [x + 3, v + 9], [x - 8, v + 7]], ball(hide, x, v, 15, 8)); q.poly([[x + 2, v + 4], [x + 20, v + 2], [x + 15, v + 8 + d], [x + 3, v + 9]], hot); q.poly([[x + 4, v + 5], [x + 14, v + 4], [x + 11, v + 7], [x + 5, v + 7]], heat); q.poly([[x + 1, v + 9], [x + 16, v + 8 + d], [x + 13, v + 12 + d], [x, v + 12]], hide); for (const u of [7, 12, 17]) q.poly([[x + u, v + 1], [x + u + 3, v + 1], [x + u + 1, v + 5]], WHITE) })
      p.rect(x + 5, v - 3, 4, 2, heat); p.line(x - 16, v - 8, x - 5, v - 4, bone); p.line(x + 6, v - 5, x + 18, v - 1, bone)
    }
    const engine = () => {
      const X = (u: number) => cx - e * 34 + e * u, y = 54 + d
      for (const k of [-1, 1]) { before(p, q => { for (let i = 0; i < 4; i++) q.poly([[X(k * 8), y - 14 + i * 5], [X(k * (20 + (i === 1 ? 4 : 0) - i * 2)), y - 27 + i * 9 + w * k], [X(k * 10), y - 5 + i * 5]], i % 2 ? hide : dusk); q.line(X(k * 9), y - 12, X(k * 19), y - 25 + w * k, bone) }) }
      for (const k of [-1, 1]) before(p, q => claw(q, X(k * 9), y + 4, X(k * 13), s * k > 0 ? 3 : 0, k < 0 ? hide : lit(hide, 0.8), k * e))
      before(p, q => {
        q.poly([[X(-6), y - 30], [X(6), y - 30], [X(13), y - 10], [X(12), y + 6], [X(5), y + 14], [X(-5), y + 14], [X(-12), y + 6], [X(-13), y - 10]], ball(hide, X(0), y - 8, 14, 22))
        if (back) { for (let i = 0; i < 6; i++) q.poly([[X(0) - 4, y - 26 + i * 7], [X(0) + 4, y - 26 + i * 7], [X(0), y - 32 + i * 7]], bone); for (const k of [-1, 1]) q.line(X(k * 7), y - 14, X(k * 8), y + 6, dusk, 1); return }
        q.poly([[X(-4), y - 28], [X(4), y - 28], [X(9), y - 8], [X(7), y + 4], [X(0), y + 11], [X(-7), y + 4], [X(-9), y - 8]], dusk)
        for (let i = 0; i < 6; i++) { const r = [4, 5, 6.5, 7, 6, 3.5][i], v = y - 23 + i * 6; q.line(X(-r), v, X(0), v + 3, hot, 2); q.line(X(0), v + 3, X(r), v, i % 2 ? hot : ember, 2); q.rect(X(0) - 1, v + 2, 3, 2, heat) }
      })
      const x = X(0), v = 16 + d + w
      before(p, q => {
        q.poly([[x - 7, v - 5], [x - 21, v - 8], [x - 9, v + 2]], bone); q.poly([[x + 7, v - 5], [x + 21, v - 8], [x + 9, v + 2]], lit(bone, 0.8)); q.poly([[x - 6, v - 5], [x - 7, v - 13], [x - 1, v - 7], [x + 1, v - 7], [x + 8, v - 13], [x + 6, v - 5]], bone)
        q.poly([[x - 9, v - 3], [x - 4, v - 8], [x + 4, v - 8], [x + 9, v - 3], [x + 8, v + 5], [x + 5, v + 11 + d], [x - 5, v + 11 + d], [x - 8, v + 5]], ball(hide, x, v, 10, 10))
        if (back) { q.line(x, v - 7, x, v + 9, bone, 2); return }
        q.poly([[x - 6, v + 3], [x + 6, v + 3], [x + 4, v + 9 + d], [x - 4, v + 9 + d]], hot); q.rect(x - 3, v + 5, 6, 3 + d, heat); for (const u of [-5, -1, 3]) q.poly([[x + u, v + 3], [x + u + 3, v + 3], [x + u + 1, v + 6]], WHITE)
        q.poly([[x - 7, v - 3], [x - 2, v], [x - 6, v + 1]], heat); q.poly([[x + 7, v - 3], [x + 2, v], [x + 6, v + 1]], heat); q.rect(x - 2, v + 1, 1, 1, INK); q.rect(x + 1, v + 1, 1, 1, INK); q.poly([[x - 2, v - 7], [x + 2, v - 7], [x, v - 1]], bone)
      })
    }
    if (side) {
      engineSide()
      before(p, q => { limb(q, [P(2, 46), P(11, 51), P(18, 45 + s)], 6, wine, 5.4); limb(q, [P(13, 50), P(18, 44 + s)], 5.6, umber) }); before(p, q => gem(q, P(21, 38 + s))); before(p, q => fist(q, P(20, 42 + s), hex('#6e4a3c'), 3))
      before(p, q => leg(q, [cx - 1, 60 + d], [cx - s * 3, 69], [cx - 3 - s * 6, foot - 4 - (s > 0 ? 2 : 0)], 0.8, 3)); before(p, q => leg(q, [cx + 1, 60 + d], [cx + 2 + s * 3, 69], [cx + 2 + s * 5, foot - 4 - (s < 0 ? 2 : 0)], 1.25, 3))
      before(p, q => { q.poly([...at([-6, 42], [5, 42], [7, 50], [6, 57]), [cx + 8, 70], [cx + 2, 67], [cx - 2, 73], [cx - 9 - s, 69], ...at([-6, 57])], slab(rose, cx - 7, 15)); q.poly([...at([-6, 59], [6, 59]), [cx + 8, 70], [cx + 2, 67], [cx - 2, 73], [cx - 9 - s, 69]], slab(hex('#6d5560'), cx - 8, 16)); q.rect(cx - 7, 56 + d, 14, 3, strap); q.rect(cx, 56 + d, 5, 5, lit(strap, 1.2)); q.line(...P(6, 44), ...P(0, 55), blush, 2) })
      before(p, q => { profile(q, cx, 23 + d, look); shout(q, cx + 4, 35 + d, 4) })
      before(p, q => { q.poly(at([9, 29], [7, 21], [0, 18], [-6, 20], [-9, 26], [-10, 32], [-13, 36], [-8, 36], [-7, 39], [-3, 34], [0, 33], [0, 27], [5, 24]), jet); q.line(...P(3, 21), ...P(-5, 24), gloss, 2); q.line(...P(-5, 24), ...P(-7, 34), gloss) })
      const h = P(4 - s, 60)
      before(p, q => sabre(q, [h[0], h[1] + 2], 1)); before(p, q => fist(q, h, hex('#6e4a3c'), 3)); before(p, q => { limb(q, [P(-2, 46), P(-4, 54), [h[0] - 2, h[1] - 2]], 6.4, wine, 5.6); limb(q, [P(-3, 55), [h[0] - 2, h[1] - 2]], 5.8, umber) }); before(p, q => guard(q, P(-2, 45), 1))
      return
    }
    if (!back) engine()
    const gemArm = () => { before(p, q => { limb(q, [P(9, 47), P(17, 54), P(23, 47 + s)], 6.2, wine, 5.6); limb(q, [P(19, 52), P(23, 46 + s)], 5.8, umber) }); before(p, q => gem(q, P(24, 37 + s))); before(p, q => fist(q, P(24, 42 + s), hex('#6e4a3c'), 3)) }
    const bladeArm = () => { const h = P(-20, 57 - s); before(p, q => sabre(q, [h[0], h[1] + 2], e)); before(p, q => fist(q, h, hex('#6e4a3c'), 3)); before(p, q => { limb(q, [P(-9, 46), P(-15, 51), [h[0] + e * 2, h[1] - 3]], 6.6, wine, 5.6); limb(q, [P(-15, 52), [h[0] + e * 2, h[1] - 3]], 6, umber) }) }
    if (back) { gemArm(); bladeArm() }
    for (const k of [-1, 1]) before(p, q => leg(q, [cx + k * 4, 60 + d], [cx + k * 7, 69], [cx + k * 8, foot - 4 - (s * k > 0 ? 3 : 0)], k < 0 ? 1.25 : 1, k))
    before(p, q => {
      q.poly([...at([-9, 42], [9, 42], [8, 57]), [cx + e * 11 + w, 71], [cx + e * 6, 68], [cx + e * 3, 74], [cx - e * 2, 69], [cx - e * 7, 73], [cx - e * 11 + w, 69], ...at([-8, 57])], slab(hex('#6d5560'), cx - 10, 21)); q.poly(at([-9, 42], [9, 42], [8, 57], [-8, 57]), slab(rose, cx - 9, 18))
      if (back) q.line(cx, 44 + d, cx, 56 + d, lit(rose, 0.66)); else { q.poly(at([-4, 41], [4, 41], [1, 49]), skin); q.line(...P(-5, 42), ...P(4, 56), blush, 2); q.line(...P(5, 42), ...P(1, 49), blush, 2); q.line(...P(-7, 44), ...P(7, 56), strap) }
      q.rect(cx - 8, 56 + d, 17, 3, strap); if (!back) { q.rect(cx + 1, 55 + d, 7, 6, lit(strap, 1.15)); q.rect(cx + 1, 57 + d, 7, 1, umber) }
    })
    if (!back) { gemArm(); bladeArm() }
    before(p, q => { q.ellipse(...P(-10, 45), 5, 4, umber) }); before(p, q => guard(q, P(11, 45), 1))
    if (back) { before(p, q => q.poly(at([-5, 35], [5, 35], [7, 43], [-7, 43]), wine)); before(p, q => { q.poly(at([-5, 19], [5, 19], [9, 25], [9, 32], [12, 37], [6, 36], [3, 40], [0, 36], [-4, 39], [-7, 36], [-12, 37], [-9, 31], [-9, 25]), jet); for (const u of [-5, 0, 4]) q.line(cx + u * 0.7, 21 + d, cx + u * 1.3, 32 + d, gloss) }); engine(); return }
    before(p, q => q.poly(at([-8, 22], [8, 22], [11, 31], [12, 37], [7, 35], [-7, 35], [-12, 36], [-10, 30]), jet)); before(p, q => { face(q, cx, 23 + d, look); q.poly(at([-7, 33], [-4, 34], [4, 34], [7, 33], [4, 39], [-4, 39]), lit(skin, 0.74)); shout(q, cx - 2, 34 + d, 5) })
    before(p, q => { q.poly(at([-7, 36], [-9, 27], [-6, 21], [-1, 18], [6, 20], [10, 26], [9, 35], [7, 30], [5, 25], [1, 22], [-2, 26], [-6, 28]), jet); q.line(...P(-1, 19), ...P(-7, 25), gloss, 2); q.line(...P(4, 20), ...P(8, 27), gloss) })
  }, spark(p, view, step) {
    const d = sink(step), s = legs(step), [x, y] = view === 'side' ? [91, 36 + d + s] : [view === 'back' ? 16 : 92, 35 + d + s], k = step % 4
    for (const [u, v, n] of [[-6, -4, 0], [6, -5, 1], [-3, -9, 2], [7, 1, 3], [2, -9, 0]]) if (n === k || n === (k + 1) % 4) p.rect(x + u, y + v, n === k ? 2 : 1, n === k ? 2 : 1, hex('#9cff7a'))
  } },

  /** A wurm of black iron as thick as a tower, that rears in an arch and hangs its head: blue light in slits down all its rings, thorns along its sides, and a hood with a blue eye over a bundle of ribbed fangs. */
  phyrexianFleshgorger: { w: 116, h: 84, body: 41, glow: 0.12, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', wave = (i: number) => Math.sin(step * Math.PI / 2 - i), foot = 82
    const iron = hex('#3f4152'), dark = hex('#262734'), rim = hex('#6c6f86'), hood = hex('#4a4a78'), pale = hex('#8486bc'), fang = hex('#46435a'), ridge = hex('#8d8ab0'), blue = hex('#4fb0ff'), ice = hex('#d0f0ff')
    // Rings along a way, from the tail on: each over the last, a thorn to each side and a slit of light.
    const rings = (way: Pt[], from: number, to: number, gap: number, slit: -1 | 0 | 1, phase: number) => {
      let run = gap, k = 0
      for (let i = 1; i < way.length; i++) {
        const [a, b] = way[i], n = Math.hypot(a - way[i - 1][0], b - way[i - 1][1]) || 1, t = i / (way.length - 1), r = from + (to - from) * t, u = (a - way[i - 1][0]) / n, v = (b - way[i - 1][1]) / n
        run += n; if (run < gap) continue
        run = 0; k++
        before(p, q => {
          for (const m of [-1, 1]) { const o = -v * m, g = u * m; q.poly([[a + o * (r - 1) + u * 3, b + g * (r - 1) + v * 3], [a + o * (r + 5) - u * 3, b + g * (r + 5) - v * 3], [a + o * (r - 1) - u * 4, b + g * (r - 1) - v * 4]], rim) }
          const f = ball(iron, a, b, r, r); bar(q, [a - u * gap * 0.6, b - v * gap * 0.6], [a + u * gap * 0.55, b + v * gap * 0.55], r * 1.85, f, r * 2); bar(q, [a + u * gap * 0.3, b + v * gap * 0.3], [a + u * gap * 0.6, b + v * gap * 0.6], r * 2, dark)
        })
        const on = (k + step + phase) % 4 === 0
        for (const m of slit ? [slit * 0.35] : [-0.5, 0.5]) { const x = a - v * r * m, y = b + u * r * m; bar(p, [x - u * 3, y - v * 3], [x + u * 2, y + v * 2], 3.4, blue, 2); p.line(x - u * 2, y - v * 2, x + u, y + v, on ? WHITE : ice) }
      }
    }
    const tusk = (q: Pixels, at: Pt[], wide: number, f: number) => { const c = curve(at, 5); limb(q, c, wide, lit(fang, f), 1); c.forEach(([x, y], i) => { if (i % 2 && i < c.length - 3) { const r = (wide * (1 - i / c.length)) / 2 + 0.6; q.rect(x - r, y, r * 2, 1, lit(ridge, f)) } }) }
    const eye = (x: number, y: number, k: number) => { p.ellipse(x, y, 4.6, 3.8, hex('#1d2c5c')); p.ellipse(x, y, 3.4, 2.8, blue); p.ellipse(x + k, y, 1.6, 1.6, ice); p.rect(x + k - 1, y - 1, 2, 2, WHITE) }
    const sickle = (x: number, y: number, rx: number, ry: number, a: number, b: number) => { for (let i = 0; i <= 16; i++) { const t = Math.PI * (a + ((b - a) * i) / 16), n = i > 3 && i < 13; p.rect(x + Math.cos(t) * rx, y + Math.sin(t) * ry, n ? 2 : 1, n ? 2 : 1, n && i % 5 < 2 ? ice : blue) } }
    const earth = (x: number, w: number) => before(p, q => { for (let i = 0; i < 5; i++) { const u = x - w + (i * w) / 2, h = 4 + ((i * 5 + step) % 3); q.poly([[u - 6, foot + 1], [u - 2, foot - h], [u + 3, foot - h + 1], [u + 6, foot + 1]], i % 2 ? hex('#6b4a3a') : hex('#8a6248')) } })
    if (side) {
      const b = wave(0) * 1.4 + 3, c = wave(1.5) * 1.6
      rings(curve([[16, foot + 6], [16, 65 + c], [24, 55 + c], [33, 62 + c], [35, foot + 8]], 8), 5, 7.5, 6, -1, 2); earth(15, 6)
      rings(curve([[46, foot + 8], [40, 64], [39, 44 + b], [46, 26 + b], [60, 16 + b], [74, 19 + b]], 9), 11, 10.5, 7, -1, 0); earth(46, 15); earth(31, 7)
      const x = 80, y = 24 + b, j = wave(0.8) * 1.6
      for (const [u, v, l, f] of [[-4, 8, -2, 0.7], [8, 7, 3, 0.7], [16, 4, 8, 0.75]]) before(p, q => tusk(q, [[x + u, y + v], [x + u + l * 0.6, y + v + 12], [x + u + l + j, y + v + 23]], 7, f))
      before(p, q => { q.poly([[x - 12, y + 4], [x - 14 - j, y + 16], [x - 20 - j, y + 24], [x - 12 - j, y + 25], [x - 15 - j, y + 30], [x - 6, y + 24], [x - 3, y + 10]], hood); q.line(x - 12, y + 6, x - 14 - j, y + 17, pale) })
      for (const [u, v, l, m] of [[2, 10, -1, 28], [11, 8, 4, 25], [18, 4, 9, 22]]) before(p, q => tusk(q, [[x + u, y + v], [x + u + l * 0.6 - j * 0.5, y + v + m * 0.5], [x + u + l - j, y + v + m]], 8, 1.05))
      for (const [u, v, a, c2] of [[-12, -7, -19, -17], [-3, -11, -5, -22], [7, -9, 10, -19], [15, -3, 22, -9]]) before(p, q => q.poly([[x + u - 4, y + v + 4], [x + a, y + c2], [x + u + 5, y + v + 3]], rim))
      before(p, q => { q.poly([[x - 14, y - 6], [x - 4, y - 12], [x + 8, y - 11], [x + 18, y - 3], [x + 24, y + 9], [x + 15, y + 7], [x + 10, y + 13], [x + 2, y + 9], [x - 5, y + 15], [x - 13, y + 6]], ball(hood, x + 3, y, 18, 13)); q.line(x - 12, y - 5, x - 3, y - 10, pale, 2); q.line(x - 3, y - 10, x + 8, y - 9, pale) })
      sickle(x + 4, y + 2, 9.5, 8, 0.92, 1.62); sickle(x + 4, y + 2, 7, 6, 2.05, 2.55)
      eye(x + 5, y + 2, 1); return
    }
    const e = back ? -1 : 1, cx = back ? 68 : 48, b = wave(0) * 1.3, c = wave(1.5) * 1.6, hx = cx + e * 0, y = 27 + b, j = wave(0.8) * 1.4
    const hump = () => { rings(curve([[cx + e * 24, foot + 6], [cx + e * 25, 58 + c], [cx + e * 34, 48 + c], [cx + e * 43, 58 + c], [cx + e * 44, foot + 7]], 8), 7.5, 6, 6, e > 0 ? -1 : 1, 2); earth(cx + e * 25, 7); earth(cx + e * 43, 6) }
    hump()
    const fangs = (f: number) => { for (const [u, v, l, m] of [[-17, 6, -8, 23], [17, 6, 8, 23], [-10, 9, -4, 28], [10, 9, 4, 28], [-3.5, 10, -1, 24], [3.5, 10, 1, 24]]) before(p, q => tusk(q, [[hx + u, y + v], [hx + u + l * 1.2 + j * Math.sign(u), y + v + m * 0.5], [hx + u + l * 0.5 - j * Math.sign(u), y + v + m]], 7.6, f * (Math.abs(u) > 15 ? 0.8 : 1.05))) }
    if (back) fangs(0.75)
    rings(curve([[cx - e * 2, foot + 8], [cx - e * 5, 66], [cx + e * 2, 46 + b], [cx, 24 + b]], 9), 14, 12, 7, 0, 0); earth(cx - e * 2, 19)
    for (const [u, v, a, g] of [[-16, -2, -26, -10], [16, -2, 26, -10], [-10, -8, -16, -19], [10, -8, 16, -19], [0, -11, 0, -23]]) before(p, q => q.poly([[hx + u - 7, y + v + 6], [hx + a, y + g], [hx + u + 7, y + v + 6]], u > 5 ? lit(rim, 0.8) : rim))
    if (!back) { before(p, q => q.ellipse(hx, y + 10, 13, 7, hex('#3a1420'))); fangs(1) }
    before(p, q => { q.poly([[hx - 20, y + 9], [hx - 18, y - 4], [hx - 9, y - 12], [hx + 9, y - 12], [hx + 18, y - 4], [hx + 20, y + 9], [hx + 12, y + 7], [hx + 6, y + 12], [hx, back ? y + 17 : y + 8], [hx - 6, y + 12], [hx - 12, y + 7]], ball(hood, hx, y, 20, 13)); q.line(hx - 16, y - 4, hx - 8, y - 10, pale, 2); q.line(hx - 8, y - 10, hx + 7, y - 10, pale) })
    if (back) { for (const k of [-1, 1]) { p.line(hx + k * 9, y - 6, hx + k * 11, y + 2, blue, 2); p.rect(hx + k * 10, y - 3, 1, 3, ice) } p.line(hx, y - 10, hx, y + 11, dark, 2); return }
    for (const k of [-1, 1]) { const X = (u: number) => hx + k * u; p.poly([[X(3), y + 4], [X(6), y - 1], [X(13), y - 5], [X(16), y - 3], [X(13), y + 3], [X(7), y + 6]], hex('#1d2c5c')); p.poly([[X(4.5), y + 3.5], [X(7), y], [X(13), y - 3], [X(12), y + 1.5], [X(7.5), y + 4.5]], blue); p.poly([[X(6), y + 3], [X(8), y + 0.5], [X(11), y - 1], [X(10), y + 1.5]], WHITE) }
    p.line(hx, y - 10, hx, y + 3, pale)
  } },

  /** A thing the size of a cathedral: a stone-grey dome with a crest of great spikes, a furnace under its rim, and a hanging wedge of a face with one ring and one drop of light in it; it walks on four blades. */
  cityscapeLeveler: { w: 116, h: 92, body: 38, glow: 0.14, paint(p, view, step) {
    const s = legs(step), d = sink(step), side = view === 'side', back = view === 'back', foot = 90, cx = 58
    const stone = hex('#77747c'), dim = hex('#4c4a55'), ink = hex('#2d2b36'), light = hex('#aaa6a6'), hot = hex('#ff8424'), heat = hex('#ffd24a'), ember = hex('#c43a1a')
    // A leg: a long leaf of stone that hangs from a burning joint.
    const blade = (x: number, y: number, tip: number, up: number, k: number, f: number, r = 7) => before(p, q => {
      const end = foot - up; q.poly([[x - r * 0.3, y - 8], [x + r * 0.5, y - 7], [x + r, y + 14], [x + r * 0.6, end - 14], [tip, end + 1], [x - r * 0.8, end - 15], [x - r, y + 12]], u => (u < x - r * 0.25 ? lit(light, f) : u > x + r * 0.35 ? lit(dim, f) : lit(stone, f)))
      q.line(x, y - 4, x + (tip - x) * 0.5, end - 14, lit(ink, f)); q.ellipse(x + k * r * 0.4, y + 3, 3, 3.6, ember); q.ellipse(x + k * r * 0.4, y + 3, 2, 2.6, hot); q.rect(x + k * r * 0.4 - 1, y + 2, 2, 2, heat)
    })
    const arm = (x0: number, y0: number, x1: number, y1: number, f = 1) => before(p, q => { limb(q, [[x0, y0], [(x0 + x1) / 2, y0 - 3], [x1, y1]], 8, lit(dim, f), 6); q.line(x0, y0, (x0 + x1) / 2, y0 - 3, hot, 2); q.line((x0 + x1) / 2, y0 - 3, x1, y1, heat) })
    const spike = (x: number, y: number, tx: number, ty: number, r: number, f = 1) => before(p, q => { const n = Math.hypot(tx - x, ty - y), u = -(ty - y) / n * r, v = (tx - x) / n * r; q.poly([[x + u, y + v], [tx, ty], [x - u, y - v]], lit(stone, f)); q.poly([[x, y], [tx, ty], [x - u, y - v]], lit(dim, f)); q.line(x + u * 0.7, y + v * 0.7, tx, ty, lit(light, f)) })
    const Y = 36 + d
    const rim = (q: Pixels, x0: number, x1: number, y: number, sag: number) => { for (let x = x0; x < x1; x++) { const t = (x - x0) / (x1 - x0) * 2 - 1, v = y - sag * t * t; q.rect(x, v, 1, 8, (a, b) => { const k = b - Math.floor(v); return k < 2 ? light : k < 4 ? ((a + step * 2) % 11 < 2 ? ember : hot) : k < 5 ? heat : k < 7 ? ember : ink }) } }
    if (side) {
      for (const [x, k] of [[31, -s], [75, s]]) { arm(x + 2, Y + 6, x + 4, 48 + d, 0.7); blade(x + 4 + k * 3, 48 + d, x + k * 7, k > 0 ? 4 : 0, 1, 0.7, 6) }
      for (const [x, y, a, b] of [[30, Y - 6, 7, Y - 12], [33, Y - 11, 12, Y - 25], [42, Y - 16, 27, Y - 33], [53, Y - 18, 45, Y - 35], [64, Y - 17, 63, Y - 34], [74, Y - 13, 80, Y - 28], [82, Y - 7, 94, Y - 17]]) spike(x, y, a, b, 5)
      before(p, q => { q.poly([[18, Y + 4], [22, Y - 7], [36, Y - 17], [56, Y - 21], [74, Y - 17], [88, Y - 6], [92, Y + 4]], ball(stone, 55, Y - 4, 38, 20)); q.line(28, Y - 9, 42, Y - 16, light, 2); for (const u of [36, 52, 68, 80]) q.line(u, Y - 14 + Math.abs(u - 55) * 0.25, u - 2, Y + 2, dim) })
      before(p, q => rim(q, 16, 95, Y + 4, 4))
      before(p, q => { q.poly([[34, Y + 12], [62, Y + 12], [70, Y + 21], [52, Y + 24], [40, Y + 20]], ball(dim, 54, Y + 14, 20, 12)); q.line(42, Y + 15, 60, Y + 15, ember, 2) })
      before(p, q => { q.poly([[64, Y + 9], [94, Y + 8], [99, Y + 18], [95, Y + 30], [88, Y + 41], [83, Y + 36], [73, Y + 24]], ball(dim, 84, Y + 17, 17, 20)); q.line(68, Y + 11, 84, Y + 34, ink); q.line(75, Y + 10, 88, Y + 32, ink) })
      before(p, q => { q.poly([[85, Y + 13], [76, Y + 14], [66, Y + 24], [60, Y + 39], [72, Y + 31], [83, Y + 31]], stone); q.line(76, Y + 15, 62, Y + 35, light); q.line(80, Y + 18, 74, Y + 28, dim) })
      p.ellipse(94, Y + 16, 3.2, 5.6, hot); p.ellipse(94.6, Y + 16, 1.6, 3, ink); p.poly([[92, Y + 22], [96, Y + 22], [94, Y + 30], [90, Y + 36]], heat); p.line(94, Y + 23, 91, Y + 34, hot)
      for (const [x, k] of [[20, s], [51, -s]]) { arm(x + 2, Y + 7, x, 52 + d); blade(x + k * 4, 52 + d, x + k * 9 + 2, k > 0 ? 5 : 0, 1, 1.05) }
      return
    }
    for (const k of [-1, 1]) { const up = s * k > 0 ? 0 : s ? 4 : 0; arm(cx + k * 26, Y + 5, cx + k * 34, 46 + d, 0.7); blade(cx + k * 33, 46 + d, cx + k * 32, up, -k, 0.68, 5) }
    for (const [u, v, a, b] of [[30, -6, 53, -10], [26, -11, 45, -23], [19, -15, 31, -32], [10, -18, 16, -35]]) for (const k of [-1, 1]) spike(cx + k * u, Y + v, cx + k * a, Y + b, 5, k > 0 ? 0.88 : 1)
    spike(cx, Y - 18, cx, Y - 35, 5)
    before(p, q => { q.poly([[cx - 38, Y + 4], [cx - 34, Y - 6], [cx - 21, Y - 17], [cx, Y - 21], [cx + 21, Y - 17], [cx + 34, Y - 6], [cx + 38, Y + 4]], ball(stone, cx, Y - 4, 38, 20)); q.line(cx - 28, Y - 9, cx - 14, Y - 17, light, 2); for (const u of [-24, -12, 12, 24]) q.line(cx + u * 0.6, Y - 17 + Math.abs(u) * 0.1, cx + u, Y + 2, dim); if (back) q.line(cx, Y - 18, cx, Y + 3, dim, 2) })
    before(p, q => rim(q, cx - 40, cx + 40, Y + 3, 4))
    if (back) before(p, q => { q.poly([[cx - 19, Y + 11], [cx + 19, Y + 11], [cx + 10, Y + 26], [cx, Y + 33], [cx - 10, Y + 26]], ball(dim, cx, Y + 18, 19, 14)); q.line(cx - 9, Y + 14, cx - 4, Y + 26, ink); q.line(cx + 9, Y + 14, cx + 4, Y + 26, ink); q.rect(cx - 7, Y + 12, 14, 2, ember) })
    else {
      for (const k of [-1, 1]) before(p, q => { q.poly([[cx + k * 11, Y + 14], [cx + k * 20, Y + 12], [cx + k * 27, Y + 19], [cx + k * 32, Y + 35], [cx + k * 21, Y + 28], [cx + k * 9, Y + 31]], k < 0 ? stone : lit(stone, 0.8)); q.line(cx + k * 20, Y + 13, cx + k * 31, Y + 33, light); q.line(cx + k * 15, Y + 17, cx + k * 20, Y + 27, dim) })
      before(p, q => { q.poly([[cx - 19, Y + 9], [cx - 9, Y + 5], [cx + 9, Y + 5], [cx + 19, Y + 9], [cx + 15, Y + 24], [cx + 6, Y + 36], [cx, Y + 42], [cx - 6, Y + 36], [cx - 15, Y + 24]], ball(dim, cx, Y + 18, 19, 20)); for (const k of [-1, 1]) { q.line(cx + k * 14, Y + 11, cx + k * 9, Y + 29, ink); q.line(cx + k * 17, Y + 10, cx + k * 8, Y + 8, hot, 2) } })
      p.ellipse(cx, Y + 15, 7, 7, ember); p.ellipse(cx, Y + 15, 6, 6, step % 2 ? heat : hot); p.ellipse(cx, Y + 15, 3.4, 3.4, ink); p.poly([[cx - 2, Y + 21], [cx + 2, Y + 21], [cx + 4, Y + 27], [cx, Y + 38], [cx - 4, Y + 27]], hot); p.poly([[cx - 1, Y + 21], [cx + 1, Y + 21], [cx + 2, Y + 27], [cx, Y + 34], [cx - 2, Y + 27]], heat); p.rect(cx - 2, Y + 27, 4, 2, ink)
    }
    for (const k of [-1, 1]) { const up = s * k > 0 ? 5 : 0; arm(cx + k * 35, Y + 7, cx + k * 45, 50 + d); blade(cx + k * 47, 50 + d, cx + k * 45, up, -k, k < 0 ? 1.05 : 0.92) }
  } },

  /** The praetor at his portal: sinews of blue-black metal about a golden breastbone, a bronze skull under a dark crest, red cords hanging from it over his shoulders, one huge clawed hand held up to all the faithful, and a train of long grey-green feelers. */
  gixYawgmothPraetor: { w: 108, h: 90, body: 47, paint(p, view, step) {
    const s = legs(step), d = sink(step), side = view === 'side', back = view === 'back', e = back ? -1 : 1, foot = 87, cx = side ? 58 : back ? 54 : 54, at = from(cx, e, d), P = (u: number, v: number) => at([u, v])[0], w = (i: number) => Math.sin(step * Math.PI / 2 + i) * 1.8
    const teal = hex('#3f7480'), deep = hex('#1f3b4a'), glint = hex('#86bfc2'), gold = hex('#d0a13e'), bronze = hex('#b5763a'), red = hex('#d0283a'), blood = hex('#8a1a2c'), reed = hex('#7f9a84'), moss = hex('#50695c'), horn = hex('#27506a'), claw = hex('#1c2836')
    const sinew: Fill = (x, y) => { const k = (y * 1.1 + Math.sin(x * 0.7) * 2 + 60) % 7; return k < 1.2 ? deep : k > 6.2 ? glint : teal }, shade: Fill = (x, y) => { const c = (sinew as (x: number, y: number) => RGB)(x, y); return lit(c, 0.74) }
    const feeler = (q: Pixels, pts: Pt[], i: number, wide = 2.6) => limb(q, curve(pts, 7), wide, i % 2 ? moss : reed, 0.9)
    // An open hand: a palm, and long jointed fingers that end in hooks.
    const hand = (q: Pixels, [x, y]: Pt, turn: number, spread: number, k: number, n: number, f: Fill) => {
      q.ellipse(x, y, 4, 4, f)
      for (let i = 0; i < 5; i++) { const a = turn + (i - 2) * spread * k, l = i === 0 ? n * 0.85 : n * (i === 2 ? 1.1 : 1) + w(i) * 0.3, m = a + (i - 2) * 0.16 * k, b: Pt = [x + Math.cos(a) * l * 0.6, y + Math.sin(a) * l * 0.6], c: Pt = [b[0] + Math.cos(m) * l * 0.45, b[1] + Math.sin(m) * l * 0.45]; limb(q, [[x + Math.cos(a) * 2, y + Math.sin(a) * 2], b, c], 2.8, f, 2); q.set(b[0], b[1], glint); q.line(c[0], c[1], c[0] + Math.cos(m + 0.5 * k) * 3, c[1] + Math.sin(m + 0.5 * k) * 3, claw, 2) }
    }
    const leg = (q: Pixels, hip: Pt, x: number, up: number, f: Fill, k: number) => { limb(q, [hip, [x + k * 3, 68 - up], [x - k * 2, 77 - up], [x, foot - 3 - up]], 7, f, 3.6); for (const u of [-3, 0, 3]) q.poly([[x + u - 1 + k, foot - 4 - up], [x + u + 2 + k, foot - 4 - up], [x + u * 1.3 + k * 3, foot + 1 - up]], claw) }
    const cord = (q: Pixels, pts: Pt[], i: number) => limb(q, curve(pts, 6), 1.6, i % 2 ? blood : red)
    const crest = (q: Pixels, pts: Pt[], a: Pt, b: Pt) => { q.poly(pts, horn); q.line(...a, ...b, glint) }
    if (side) {
      for (let i = 0; i < 6; i++) before(p, q => feeler(q, [P(-3, 44 + i * 2), [cx - 15, 36 + i * 5 + d + w(i) * 0.5], [cx - 32, 34 + i * 6.5 + w(i)], [cx - 50 + i * 3, 42 + i * 7.5 + w(i + 1)]], i))
      before(p, q => { limb(q, [P(2, 41), P(11, 48), P(20, 49 - s)], 5.4, shade, 4); hand(q, P(23, 49 - s), 0.35, 0.36, 1, 11, shade) })
      before(p, q => leg(q, [cx - 1, 60 + d], cx - 2 - s * 6, s > 0 ? 3 : 0, shade, 1)); before(p, q => leg(q, [cx + 1, 60 + d], cx + 2 + s * 6, s < 0 ? 3 : 0, sinew, 1))
      before(p, q => { q.poly(at([-6, 37], [4, 36], [8, 43], [5, 52], [5, 62], [-4, 62], [-4, 52], [-8, 44]), sinew); q.line(...P(7, 41), ...P(4, 58), gold, 2) })
      for (let i = 0; i < 3; i++) before(p, q => feeler(q, [P(-3, 59), [cx - 8 - i * 3, 68], [cx - 12 - i * 5 + w(i), 82 - i * 3]], i))
      const hx = cx + 4, hy = 20 + d
      before(p, q => { q.rect(hx - 4, hy + 12, 6, 6, deep); q.poly([[hx - 5, hy], [hx + 5, hy], [hx + 7, hy + 5], [hx + 9, hy + 9], [hx + 6, hy + 11], [hx + 7, hy + 15], [hx + 2, hy + 17], [hx - 3, hy + 12], [hx - 6, hy + 7]], ball(bronze, hx, hy + 7, 8, 9)); q.rect(hx + 2, hy + 5, 4, 3, INK); q.rect(hx + 4, hy + 6, 2, 1, hex('#ff5a3a')); q.rect(hx + 3, hy + 12, 4, 1, INK); q.rect(hx + 4, hy + 13, 1, 1, hex('#f0deb0')); q.rect(hx + 6, hy + 13, 1, 1, hex('#f0deb0')) })
      before(p, q => crest(q, [[hx + 8, hy + 4], [hx + 6, hy - 2], [hx + 2, hy - 12], [hx - 2, hy - 4], [hx - 11, hy - 8], [hx - 8, hy + 1], [hx - 6, hy + 8], [hx - 2, hy + 2], [hx + 3, hy + 1]], [hx + 2, hy - 8], [hx + 4, hy]))
      before(p, q => { for (let i = 0; i < 4; i++) cord(q, [[hx - 6 + i * 1.5, hy + 5], [hx - 11 + i * 2, hy + 14 + w(i) * 0.4], [hx - 9 + i * 4, hy + 24], [hx - 10 + i * 4 + w(i) * 0.5, hy + 35 + (i % 2) * 5]], i) })
      before(p, q => limb(q, [P(-2, 42), P(-16, 39 + s), P(-18, 26 + s)], 6.4, sinew, 4.6)); before(p, q => hand(q, P(-19, 20 + s), -1.7, 0.44, 1, 13, sinew)); before(p, q => { q.ellipse(...P(-2, 41), 4.6, 4, sinew); q.line(...P(-5, 39), ...P(0, 38), glint) })
      return
    }
    const train = () => {
      for (let i = 0; i < 7; i++) before(p, q => feeler(q, [P(-4, 46 + i * 1.6), [cx - e * 17, 42 + i * 3.4 + d], [cx - e * 32, 37 + i * 5.6 + w(i)], [cx - e * (50 - i * 3), 44 + i * 6.4 + w(i + 1)]], i))
      for (let i = 0; i < 5; i++) before(p, q => feeler(q, [P(4, 50 + i), [cx + e * 14, 56 + i * 3 + d], [cx + e * (27 - i * 2), 64 + i * 3 + w(i)], [cx + e * (35 - i * 4), 77 + i * 2 + w(i + 1) * 0.6]], i))
    }
    const raised = () => { before(p, q => limb(q, [P(-9, 41), P(-22, 43 - s), P(-26, 28 - s)], 7, sinew, 4.8)); before(p, q => hand(q, P(-28, 21 - s), -Math.PI / 2 - e * 0.1, 0.44, e, 14, sinew)) }
    const lowered = () => { before(p, q => limb(q, [P(10, 41), P(18, 50), P(30, 54 + s)], 6.6, shade, 4.4)); before(p, q => hand(q, P(34, 55 + s), back ? Math.PI - 0.35 : 0.35, 0.44, e, 11, shade)) }
    const body = () => {
      for (const k of [-1, 1]) before(p, q => leg(q, [cx + k * 4, 61 + d], cx + k * 7, s * k > 0 ? 4 : 0, k < 0 ? sinew : shade, k))
      before(p, q => { q.poly(at([-11, 38], [-4, 35], [4, 35], [11, 38], [10, 46], [5, 53], [6, 63], [0, 66], [-6, 63], [-5, 53], [-10, 46]), (x, y) => (x > cx + 4 ? (shade as (x: number, y: number) => RGB)(x, y) : (sinew as (x: number, y: number) => RGB)(x, y))); q.line(cx, 38 + d, cx, 62 + d, back ? deep : gold, 2); for (let i = 0; i < 4; i++) { q.line(cx - 1, 41 + i * 4 + d, cx - 6 + i, 39 + i * 4 + d, back ? glint : gold); q.line(cx + 2, 41 + i * 4 + d, cx + 7 - i, 39 + i * 4 + d, back ? deep : lit(gold, 0.75)) } })
      for (const k of [-1, 1]) before(p, q => { q.ellipse(cx + k * 10, 40 + d, 5, 4.4, k < 0 ? sinew : shade); q.line(cx + k * 10 - 3, 37 + d, cx + k * 10 + 1, 36 + d, glint) })
    }
    const hx = cx, hy = 20 + d
    const cords = () => { for (const k of [-1, 1]) for (let i = 2; i >= 0; i--) before(p, q => cord(q, [[hx + k * 6, hy + 5 + i], [hx + k * (8 + i * 4), hy + 12 + i * 1.5 + w(i) * 0.3], [hx + k * (6 + i * 5), hy + 23 + i * 2], [hx + k * (4 + i * 3.5) + w(i + k) * 0.6, hy + 40 - i * 3 + k * 2]], i)) }
    if (back) {
      lowered(); raised(); body(); train(); before(p, q => q.poly([[hx - 6, hy + 2], [hx + 6, hy + 2], [hx + 7, hy + 9], [hx + 4, hy + 16], [hx - 4, hy + 16], [hx - 7, hy + 9]], ball(bronze, hx, hy + 8, 8, 9))); cords()
      before(p, q => { crest(q, [[hx - 8, hy + 9], [hx - 11, hy + 3], [hx - 9, hy - 7], [hx - 6, hy - 2], [hx - 3, hy - 3], [hx, hy - 13], [hx + 3, hy - 3], [hx + 6, hy - 2], [hx + 9, hy - 7], [hx + 11, hy + 3], [hx + 8, hy + 9], [hx, hy + 14]], [hx - 1, hy - 9], [hx - 1, hy + 10]); q.line(hx - 6, hy - 5, hx - 6, hy + 6, glint) }); return
    }
    train(); raised(); lowered(); body(); cords()
    before(p, q => {
      q.poly([[hx - 7, hy], [hx + 7, hy], [hx + 8, hy + 8], [hx + 5, hy + 11], [hx + 4, hy + 17], [hx - 4, hy + 17], [hx - 5, hy + 11], [hx - 8, hy + 8]], ball(bronze, hx, hy + 8, 9, 10))
      for (const k of [-1, 1]) { const x = k < 0 ? hx - 6 : hx + 2; q.rect(x, hy + 5, 4, 4, INK); q.rect(x + 1, hy + 6, 2, 2, hex('#ff5a3a')); q.set(x + (k < 0 ? 2 : 1), hy + 6, hex('#ffe0a0')) }
      q.rect(hx - 1, hy + 9, 2, 2, INK); q.rect(hx - 4, hy + 12, 8, 3, INK); for (let i = 0; i < 4; i++) q.rect(hx - 4 + i * 2, hy + 12 + (i % 2), 1, 2, hex('#f0deb0'))
    })
    before(p, q => { crest(q, [[hx - 8, hy + 9], [hx - 11, hy + 3], [hx - 9, hy - 7], [hx - 6, hy - 2], [hx - 3, hy - 3], [hx, hy - 13], [hx + 3, hy - 3], [hx + 6, hy - 2], [hx + 9, hy - 7], [hx + 11, hy + 3], [hx + 8, hy + 9], [hx + 7, hy + 2], [hx + 3, hy], [hx, hy + 5], [hx - 3, hy], [hx - 7, hy + 2]], [hx - 1, hy - 8], [hx - 1, hy + 1]); q.line(hx - 9, hy - 3, hx - 10, hy + 3, glint) })
  } },
} satisfies Record<string, Beast>
