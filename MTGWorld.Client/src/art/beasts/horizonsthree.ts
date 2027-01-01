import { type Fill, hex, lit, mix, Pixels, type RGB } from '../pixels.ts'
import { type Beast, INK, legs, sink, WHITE } from './tools.ts'

type Pt = [number, number]
/** Three tones of one thing: in the light, as it is, and in the shade. */
type Tones = [hi: RGB, f: RGB, lo: RGB]
const tones = (hi: string, f: string, lo: string): Tones => [hex(hi), hex(f), hex(lo)]
const dim = (t: Tones, k: number): Tones => [lit(t[0], k), lit(t[1], k), lit(t[2], k)]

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
/** A smooth way through the points, in steps of about a pixel. */
const curve = (at: Pt[], pace = 1): Pt[] => {
  const out: Pt[] = []
  for (let i = 0; i + 1 < at.length; i++) {
    const a = at[Math.max(0, i - 1)], b = at[i], c = at[i + 1], d = at[Math.min(at.length - 1, i + 2)], fine = Math.max(2, Math.ceil(Math.hypot(c[0] - b[0], c[1] - b[1]) / pace))
    for (let k = 0; k < fine; k++) { const t = k / fine, f = (j: 0 | 1) => 0.5 * (2 * b[j] + (c[j] - a[j]) * t + (2 * a[j] - 5 * b[j] + 4 * c[j] - d[j]) * t * t + (3 * b[j] - a[j] - 3 * c[j] + d[j]) * t * t * t); out.push([f(0), f(1)]) }
  }
  out.push(at[at.length - 1])
  return out
}
/** A ribbon along a curve, as wide at each place as `wide` says; `f` colors it by where across it (-1 to 1) and how far along (0 to 1). */
const band = (p: Pixels, at: Pt[], wide: (t: number) => number, f: (v: number, t: number) => RGB) => {
  const c = curve(at)
  for (let i = 0; i + 1 < c.length; i++) {
    const t = i / (c.length - 1), [x, y] = c[i], [x1, y1] = c[i + 1], l = Math.hypot(x1 - x, y1 - y) || 1, nx = -(y1 - y) / l, ny = (x1 - x) / l, r = Math.max(0.5, wide(t) / 2)
    for (let k = 0; k < l; k += 0.5) for (let v = -r; v <= r; v += 0.4) p.set(x + ((x1 - x) * k) / l + nx * v, y + ((y1 - y) * k) / l + ny * v, f(v / r, t))
  }
}
/** A lock of hair or a wisp that ends in a point, lit along its upper edge. */
const lock = (p: Pixels, at: Pt[], wide: number, [hi, f, lo]: Tones, end = 0.5) => { const turn = at[at.length - 1][0] < at[0][0] ? 1 : -1; band(p, at, t => wide + (end - wide) * t ** 1.4, v => (v * turn > 0.3 ? hi : v * turn < -0.45 ? lo : f)) }
/** A round tentacle along a curve, lit from above. It may cross itself: where it lies over anything, itself too, it has a dark edge. */
const coil = (p: Pixels, at: Pt[], w0: number, w1: number, [hi, f, lo]: Tones, ring = 0, swell = 0) => {
  const way = curve(at, 1.3), r = (i: number) => { const t = i / (way.length - 1); return (w0 + (w1 - w0) * t + swell * Math.sin(t * Math.PI)) / 2 }, edge = mix([18, 12, 28], lo, 0.35)
  way.forEach(([x, y], i) => {
    const k = r(i) + 1, back = Math.max(0, i - Math.ceil(k * 2))
    for (let v = Math.floor(y - k); v <= y + k; v++) for (let u = Math.floor(x - k); u <= x + k; u++) if ((u + 0.5 - x) ** 2 + (v + 0.5 - y) ** 2 <= k * k && p.solid(u, v)) p.set(u, v, edge)
    for (let j = back; j <= i; j++) { const q = r(j); p.ellipse(way[j][0], way[j][1], Math.max(0.8, q), Math.max(0.8, q), ring && j % ring === 0 ? lit(lo, 0.8) : lo) }
    for (let j = back; j <= i; j++) { const q = r(j); if (q > 0.9) p.ellipse(way[j][0] - q * 0.16, way[j][1] - q * 0.28, q * 0.8, q * 0.72, ring && j % ring === 0 ? mix(f, lo, 0.5) : f) }
    for (let j = back; j <= i; j++) { const q = r(j); if (q > 1.4) p.ellipse(way[j][0] - q * 0.3, way[j][1] - q * 0.52, q * 0.36, q * 0.3, hi) }
  })
}
/** Three tones on something round, lit from above and the left. */
const round = (x: number, y: number, rx: number, ry: number, [hi, f, lo]: Tones) => (u: number, v: number): RGB => { const k = ((u - x) / rx) * 0.5 + ((v - y) / ry) * 0.8; return k < -0.4 ? hi : k > 0.42 ? lo : f }
/** The same number for the same question, as good as chance. */
const chance = (i: number) => { const v = Math.sin(i * 127.1 + 3.7) * 43758.5453; return v - Math.floor(v) }
/** A chain: links by turns broad and narrow. */
const chain = (p: Pixels, at: Pt[], [hi, f, lo]: Tones) => { const c = curve(at, 0.5); let far = 9, n = 0; c.forEach(([x, y], i) => { if (i) far += Math.hypot(x - c[i - 1][0], y - c[i - 1][1]); if (far < 2.6) return; far = 0; if (n++ % 2) p.rect(x - 0.5, y - 0.5, 2, 2, lo); else { p.rect(x - 1, y - 1, 3, 3, f); p.rect(x - 1, y - 1, 2, 2, hi); p.set(x, y, lo) } }) }

/** A long feathered wing held up from the shoulder: short pale feathers over the bone, teal quills below it, and black at their ends. `up` turns it, in radians. */
const wing = (p: Pixels, [x, y]: Pt, dir: number, up: number, k: number, t = 1) => {
  const teal = lit(hex('#3f7f95'), t), deep = lit(hex('#28566e'), t), night = lit(hex('#1c2136'), t), pale = lit(hex('#9fc3cb'), t)
  const at = (u: number, v: number): Pt => { const c = Math.cos(up), s = Math.sin(up); return [x + dir * (u * c + v * s) * k, y - (u * s - v * c) * k] }
  const bone = curve([at(0, 0), at(8, -7), at(20, -8), at(30, -2)], 1), n = 12
  for (let i = 0; i <= n; i++) {
    const q = i / n, b = bone[Math.min(bone.length - 1, Math.round(q * (bone.length - 1)))], g = 1.45 - q * 1.25, long = (11 + 11 * Math.sin(q * 2.3)) * k, c = Math.cos(g - up), s = Math.sin(g - up)
    const end: Pt = [b[0] + dir * c * long, b[1] + s * long], mid: Pt = [b[0] + dir * c * long * 0.66, b[1] + s * long * 0.66]
    bar(p, b, mid, 4.4 * k, i % 2 ? teal : deep, 4.4 * k); bar(p, mid, end, 4.4 * k, night, 1.6)
    p.line(mid[0], mid[1], b[0], b[1], i % 2 ? pale : night)
  }
  bone.forEach(([u, v], i) => { const r = 2.6 - (1.4 * i) / bone.length; p.ellipse(u, v + 0.6, r, r, deep); p.ellipse(u, v, r * 0.8, r * 0.7, pale) })
}
/** Water on its way through the air from a hand: two strands that part and meet again, so that there are holes between them. */
const water = (p: Pixels, [x, y]: Pt, [x1, y1]: Pt, wide: number, step: number) => {
  const l = Math.hypot(x1 - x, y1 - y), u = (x1 - x) / l, v = (y1 - y) / l
  for (const e of [-1, 1]) {
    const way: Pt[] = []; for (let i = 0; i <= 12; i++) { const t = i / 12, k = Math.sin(t * Math.PI * 2.7 + step * 0.35) * wide * (0.45 + t * 0.7) * e; way.push([x + u * l * t - v * k, y + v * l * t + u * k]) }
    band(p, way, t => 2.9 - t * 1.5, w => (w * e < -0.25 ? WHITE : w * e > 0.45 ? hex('#6fb0da') : hex('#b4def2')))
  }
  p.ellipse(x, y, 2.6, 2.4, hex('#b9e2f2')); p.rect(x - 1, y - 1, 2, 1, WHITE)
}

/** Modern Horizons 3. */
export const HORIZONSTHREE = {
  /** A brown man of the air with the head of an ibis, its long bill bent like a sickle, black hair under a gold band, white wraps and gold about the arms and hips, great teal wings with black ends, and water that leaps in loops from both open hands. */
  naduWingedWisdom: { w: 100, h: 90, body: 32, flies: true, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', cx = 50, s = legs(step), d = sink(step) + 18, up = [0.62, 0.3, 0.5, 0.82][step % 4]
    const skin = tones('#b9703f', '#8a4a28', '#5a2d1e'), dark = dim(skin, 0.72), cloth = tones('#fff6e0', '#e3d3ae', '#a8936c'), gold = hex('#e5b83f'), rust = hex('#c9482a'), hair = tones('#454a66', '#23263a', '#14162a')
    const arm = (q: Pixels, at: Pt[], t: Tones) => { lock(q, at, 5, t, 3.6); const a = at[at.length - 2], b = at[at.length - 1], w: Pt = [a[0] * 0.25 + b[0] * 0.75, a[1] * 0.25 + b[1] * 0.75], v: Pt = [a[0] * 0.6 + b[0] * 0.4, a[1] * 0.6 + b[1] * 0.4]; bar(q, v, w, 5, cloth[1]); bar(q, [(v[0] + w[0]) / 2, (v[1] + w[1]) / 2], w, 5, cloth[0]); q.ellipse(b[0], b[1], 2.4, 2.4, t[1]) }
    const leg = (q: Pixels, at: Pt[], t: Tones) => { limb(q, at, 6.4, t[1], 3.2); const a = at[1], b = at[2]; p.line(at[0][0] - 1, at[0][1], a[0] - 1, a[1], t[0]); bar(q, [a[0] * 0.5 + b[0] * 0.5, a[1] * 0.5 + b[1] * 0.5], [a[0] * 0.15 + b[0] * 0.85, a[1] * 0.15 + b[1] * 0.85], 4.6, cloth[1]) }
    if (side) {
      const o = d
      wing(p, [51, 31 + o], -1, up + 0.55, 0.95, 0.7)
      before(p, q => arm(q, [[58, 31 + o], [66, 35 + o], [74, 32 + o - s]], dark)); water(p, [75, 31 + o - s], [92, 10 + o], 4.2, step + 2)
      before(p, q => { leg(q, [[42, 46 + o], [33, 53 + o + s], [20, 77 + s * 2]], dark); q.poly([[21, 75 + s * 2], [15, 79 + s * 2], [20, 80 + s * 2]], dark[1]) })
      // The braided end of its belt, trailing.
      before(p, q => band(q, [[41, 42 + o], [32, 41 + o - s], [24, 44 + o + s], [16, 41 + o - s]], () => 2.6, (_, t) => (Math.floor(t * 9) % 2 ? cloth[0] : hex('#7a4a2a'))))
      before(p, q => { leg(q, [[45, 47 + o], [39, 57 + o - s], [27, 83 - s * 2]], skin); q.poly([[28, 80 - s * 2], [21, 85 - s * 2], [27, 87 - s * 2], [30, 84 - s * 2]], skin[1]) })
      before(p, q => { q.poly(curve([[50, 28 + o], [60, 27 + o], [63, 34 + o], [55, 42 + o], [48, 49 + o], [40, 46 + o], [43, 37 + o]], 2), round(51, 38 + o, 11, 10, skin)); q.poly([[41, 41 + o], [50, 46 + o], [47, 54 + o], [34, 52 + o]], cloth[1]); bar(q, [41, 41 + o], [51, 46 + o], 3, gold); q.line(38, 50 + o, 45, 53 + o, cloth[2]); q.line(47, 31 + o, 58, 40 + o, cloth[0], 2) })
      before(p, q => wing(q, [50, 32 + o], -1, up + 0.25, 1.05))
      before(p, q => { lock(q, [[58, 24 + o], [50, 25 + o], [44, 29 + o], [40, 28 + o]], 7, hair, 2); q.ellipse(61, 23 + o, 6.5, 6, round(61, 23 + o, 6.5, 6, hair)); band(q, [[65, 22 + o], [74, 21 + o], [82, 26 + o], [86, 34 + o]], t => 5 - t * 3.6, v => (v < 0.1 ? rust : hair[1])); bar(q, [56, 29 + o], [64, 30 + o], 3, gold); q.line(57, 20 + o, 66, 18 + o, gold, 1); q.rect(63, 21 + o, 2, 2, hex('#ffd84a')); q.set(64, 22 + o, INK) })
      before(p, q => arm(q, [[55, 33 + o], [63, 42 + o], [73, 46 + o + s]], skin)); water(p, [74, 46 + o + s], [95, 52 + o], 4.6, step)
      return
    }
    for (const e of [-1, 1]) before(p, q => wing(q, [cx + e * 5, 33 + d], e, up + 0.35, 1, back ? 1.05 : 0.95))
    const hands = [[-26, 30 + s], [26, 30 - s]] as Pt[]
    if (back) for (const [u, v] of hands) water(p, [cx + u, v + d], [cx + u * 1.62, v - 25 + d], 4.6, step)
    for (const e of [-1, 1]) before(p, q => { const k = e * s; leg(q, [[cx + e * 3, 50 + d], [cx + e * 5, 58 + d - k], [cx + e * 4, 84 - k]], e > 0 ? dark : skin); q.poly([[cx + e * 4 - 2, 83 - k], [cx + e * 4 + 2, 83 - k], [cx + e * 5 + 3, 88 - k], [cx + e * 5 - 3, 88 - k]], skin[1]) })
    for (const e of [-1, 1]) before(p, q => arm(q, [[cx + e * 6, 34 + d], [cx + e * 16, 36 + d], [cx + hands[(e + 1) / 2][0], hands[(e + 1) / 2][1] + d]], e > 0 ? dim(skin, 0.86) : skin))
    before(p, q => { q.poly([[cx - 8, 31 + d], [cx + 8, 31 + d], [cx + 6, 42 + d], [cx + 5, 48 + d], [cx - 5, 48 + d], [cx - 6, 42 + d]], round(cx, 38 + d, 9, 10, skin)); q.line(cx - 7, 32 + d, cx + 4, 44 + d, cloth[0], 2); q.line(cx + 6, 32 + d, cx - 5, 44 + d, cloth[1], 2) })
    before(p, q => { q.poly([[cx - 6, 45 + d], [cx + 6, 45 + d], [cx + 8, 54 + d], [cx, 58 + d], [cx - 8, 54 + d]], (x, y) => (x > cx + 3 ? cloth[2] : (Math.floor(x - cx) + 30) % 4 === 0 && y > 48 + d ? cloth[2] : cloth[1])); q.rect(cx - 6, 44 + d, 13, 3, gold); q.rect(cx - 1, 44 + d, 3, 3, rust) })
    if (back) { before(p, q => band(q, [[cx, 47 + d], [cx + 2 + s, 54 + d], [cx - 2, 60 + d], [cx + 3 - s, 66 + d]], () => 2.6, (_, t) => (Math.floor(t * 8) % 2 ? cloth[0] : hex('#7a4a2a')))) }
    before(p, q => {
      q.rect(cx - 5, 30 + d, 10, 3, gold); q.ellipse(cx, 23 + d, 7, 7.5, round(cx, 23 + d, 7, 7.5, hair)); q.rect(cx - 7, 19 + d, 14, 2, gold)
      if (back) { q.poly([[cx - 5, 22 + d], [cx + 5, 22 + d], [cx + 3, 37 + d], [cx, 40 + d], [cx - 3, 37 + d]], x => (Math.floor(x) % 3 ? hair[1] : hair[0])); return }
      for (const u of [-5, 3]) { q.rect(cx + u, 22 + d, 3, 3, hex('#ffd84a')); q.rect(cx + u + 1, 23 + d, 1, 2, INK) }
    })
    if (!back) { before(p, q => band(q, [[cx, 25 + d], [cx + 1, 30 + d], [cx - 1, 36 + d], [cx - 5, 40 + d]], t => 4.6 - t * 3.4, v => (v > 0.1 ? rust : hair[0]))); for (const [u, v] of hands) water(p, [cx + u, v + d], [cx + u * 1.62, v - 25 + d], 4.6, step) }
  }, spark(p, view, step) {
    const put = (x: number, y: number, i: number) => { const t = (step + i * 1.3) % 4; p.set(x + Math.sin(i * 5) * 5 + t, y - i * 2 + t * 1.5, t < 2 ? WHITE : hex('#b9e2f2')) }
    for (let i = 0; i < 5; i++) if (view === 'side') { put(91, 30, i); put(91, 70, i) } else { put(7, 30, i); put(91, 30, i) }
  } },

  /** The titan that burned its way home: a giant of living fire with a dark bronze skull of a face and two red eyes, mighty horns that curl up about a crown of flames, green bronze on its shoulders, hooked hands, broken chains, and a white mantle that will not catch. */
  phlageTitan: { w: 108, h: 106, body: 38, glow: 0.28, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = 54, foot = 104, s = legs(step), d = sink(step) + 3, X = (u: number) => cx + e * u
    const sun = hex('#ffe66a'), gold = hex('#ffb52e'), orange = hex('#f5801f'), red = hex('#cf4416'), ash = hex('#8e2b16')
    const horn = tones('#e8a04a', '#a35a26', '#5c2c1e'), bronze = tones('#9c9458', '#5f5d38', '#38332a'), linen = tones('#fff3dc', '#dccbb0', '#a3866c'), links = tones('#c9a07a', '#7a4f3a', '#47281f'), claw = tones('#ff9d3a', '#c9531c', '#7d2a18')
    // Fire that climbs: hottest low in the middle of what it fills.
    const blaze = (x0: number, r: number, hot = 0): Fill => (x, y) => { const v = Math.sin(x * 0.42 + Math.sin(y * 0.19 + step * 1.57) * 1.7) + Math.sin(y * 0.3 + x * 0.16 + step * 1.57) * 0.8 - Math.abs((x - x0) / r) * 1.5 + hot; return v > 1 ? sun : v > 0.1 ? gold : v > -1.1 ? orange : v > -2 ? red : ash }
    const tongue = (q: Pixels, x: number, y: number, wide: number, tall: number, lean: number, i: number) => {
      const k = tall * (0.88 + 0.12 * Math.sin(step * 1.57 + i * 2))
      for (const [m, f] of [[1, red], [0.76, orange], [0.5, gold], [0.26, sun]] as [number, RGB][]) for (let v = 0; v < k * m; v++) { const t = v / (k * m), h = wide * m ** 0.7 * (1 - t) ** 0.75 * (1 + 0.5 * Math.sin(t * 3)) * 0.8 * Math.min(1, 0.45 + v / 9), u = x + lean * t * m + Math.sin(t * m * 5 - step * 1.57 + i) * 2.6 * t; q.rect(Math.round(u - h), Math.round(y - v), Math.max(1, Math.round(u + h) - Math.round(u - h)), 1, f) }
    }
    const leg = (q: Pixels, x: number, x1: number, lift: number, t: number) => { const f = foot - lift; q.poly(curve([[x - 8, 60 + d], [x1 - 7.5, 78 - lift], [x1 - 8, f], [x1 + 8, f], [x1 + 7.5, 78 - lift], [x + 8, 60 + d]], 2), blaze(x1, 9, t)); q.line(x1 - 5, 80 - lift, x1 + 4, 78 - lift, red, 2); for (const [u, h, l, i] of [[-7, 20, -4, 1], [7, 18, 4, 3], [0, 15, 1, 5]]) tongue(q, x1 + u + (side ? 1 : 0), f, 5, h, l, i + x) }
    const hand = (q: Pixels, x: number, y: number, dir: number, t: number) => {
      const c = dim(claw, t); q.ellipse(x, y, 7, 6, round(x, y, 7, 6, c))
      for (const [u, v, a, b] of [[-5, 4, -7, 14], [-1, 5, -2, 17], [3, 5, 3, 16], [6, 2, 8, 11]]) { lock(q, [[x + u, y + v - 2], [x + a + (u < 0 ? -2 : 2), y + (v + b) / 2], [x + a - dir * -3, y + b]], 4, c, 1.2) }
    }
    const arm = (q: Pixels, a: Pt, m: Pt, b: Pt, dir: number, t: number) => { limb(q, [a, m, b], 12, blaze((a[0] + b[0]) / 2, 9, -0.9 + t), 9); q.line(a[0] - 2, a[1] + 3, m[0] - 1, m[1], gold, 2); hand(q, b[0], b[1] + 4, dir, 0.8 + t * 0.25); bar(q, [b[0] - 6, b[1] - 1], [b[0] + 6, b[1] - 1], 4, links[1]); q.rect(b[0] - 5, b[1] - 3, 10, 1, links[0]) }
    const pauldron = (q: Pixels, x: number, y: number, dir: number, t: number) => { const c = dim(bronze, t); for (const [u, v] of [[-1, -15], [6, -13], [11, -7]]) q.poly([[x + dir * (u - 4), y - 3], [x + dir * u * 1.15, y + v], [x + dir * (u + 2), y - 1]], c[2]); q.ellipse(x, y, 10, 8.5, round(x, y, 10, 8.5, c)); q.line(x - 8, y + 3, x + 8, y + 3, c[2]); q.rect(x - 3, y - 4, 3, 2, gold) }
    const crown = (x: number, y: number) => { tongue(p, x - 7, y, 5, 17, -1, 0); tongue(p, x + 7, y, 5, 16, 1, 2); tongue(p, x, y, 7, 23, 0, 4) }
    if (side) {
      tongue(p, 39, 62 + d, 11, 54, -12, 1); tongue(p, 34, 76 + d, 9, 40, -14, 3)
      before(p, q => arm(q, [60, 41 + d], [67 + s * 2, 54 + d], [75 + s * 4, 64 + d], 1, 0.3))
      before(p, q => leg(q, 51, 50 - s * 10, s < 0 ? 4 : 0, -0.5)); before(p, q => leg(q, 53, 53 + s * 10, s > 0 ? 4 : 0, 0.8))
      before(p, q => q.poly(curve([[40, 34 + d], [52, 29 + d], [64, 34 + d], [67, 46 + d], [62, 58 + d], [62, 70 + d], [43, 70 + d], [41, 57 + d], [36, 46 + d]], 2), blaze(53, 15, 0.4)))
      before(p, q => { q.poly(curve([[44, 31 + d], [62, 33 + d], [68, 43 + d], [64, 51 + d], [56, 46 + d], [44, 40 + d]], 2), (x, y) => (Math.floor(y * 0.8 - x * 0.35 + 90) % 4 === 0 ? linen[2] : linen[1])); q.poly([[62, 47 + d], [67, 46 + d], [69 - s, 62 + d], [66 - s, 74 + d], [62 - s, 68 + d]], x => [linen[2], linen[0], linen[1]][Math.floor(x) % 3]); q.ellipse(64, 47 + d, 3, 3, ash) })
      crown(60, 22 + d)
      before(p, q => band(q, [[62, 20 + d], [55, 19 + d], [49, 14 + d], [51, 6 + d], [57, 3 + d]], t => 6 - t * 4.6, (v, t) => (Math.floor(t * 11) % 3 === 0 ? dim(horn, 0.6)[2] : v > 0.35 ? horn[0] : horn[2])))
      before(p, q => { q.poly([[57, 19 + d], [63, 16 + d], [71, 18 + d], [73, 24 + d], [71, 28 + d], [74, 31 + d], [70, 37 + d], [64, 36 + d], [58, 31 + d]], round(65, 26 + d, 9, 10, bronze)); q.poly([[70, 29 + d], [74, 31 + d], [70, 35 + d], [68, 31 + d]], bronze[2]); q.rect(68, 23 + d, 4, 3, hex('#2a1418')); q.rect(69, 24 + d, 3, 2, hex('#ff3b1f')); q.line(60, 20 + d, 71, 21 + d, bronze[0]); q.line(60, 24 + d, 64, 34 + d, gold) })
      before(p, q => band(q, [[65, 20 + d], [66, 15 + d], [72, 15 + d], [78, 9 + d], [74, 3 + d]].map(([x, y]) => [x - 2, y] as Pt), t => 7 - t * 5.4, (v, t) => (Math.floor(t * 11) % 3 === 0 ? horn[2] : v < -0.1 ? horn[0] : horn[1])))
      before(p, q => arm(q, [46, 43 + d], [43 - s * 3, 57 + d], [48 - s * 6, 69 + d], 1, 0.9)); before(p, q => pauldron(q, 46, 38 + d, -1, 1))
      chain(p, [[40, 42 + d], [36 - s * 3, 56 + d], [44 - s * 6, 69 + d]], links); chain(p, [[52, 42 + d], [59, 55 + d], [51 - s * 6, 68 + d]], links); chain(p, [[44 - s * 6, 69 + d], [39 - s * 6, 77 + d], [41 - s * 8, 86 + d]], links)
      return
    }
    tongue(p, X(-34), 62 + d, 11, 54, -4 * e, 1); tongue(p, X(34), 62 + d, 11, 50, 4 * e, 3); tongue(p, X(-15), 44 + d, 9, 34, -3 * e, 5); tongue(p, X(15), 44 + d, 9, 32, 3 * e, 2)
    before(p, q => leg(q, X(-9), X(-13), s > 0 ? 4 : 0, back ? 0 : 0.8)); before(p, q => leg(q, X(9), X(13), s < 0 ? 4 : 0, back ? 0.8 : 0))
    for (const [u, t] of [[-32, 0.9], [32, 0.5]]) { const g = Math.sign(u), l = g * s * 3; before(p, q => arm(q, [X(g * 25), 40 + d], [X(g * 33), 53 + d + l * 0.5], [X(g * 35), 67 + d + l], -g * e, t)) }
    before(p, q => { q.poly(curve([[cx - 24, 34 + d], [cx, 30 + d], [cx + 24, 34 + d], [cx + 20, 50 + d], [cx + 13, 60 + d], [cx + 15, 72 + d], [cx, 76 + d], [cx - 15, 72 + d], [cx - 13, 60 + d], [cx - 20, 50 + d]], 2), blaze(cx, 21, 0.4)); if (back) { for (let v = 38; v < 70; v += 5) q.rect(cx - 2, v + d, 4, 3, red); for (const u of [-1, 1]) q.line(cx + u * 16, 42 + d, cx + u * 6, 54 + d, red, 2) } else { for (const v of [56, 62]) q.line(cx - 8, v + d, cx - 1, v + 1 + d, red); q.line(cx + 8, 57 + d, cx + 12, 54 + d, red) } })
    p.ellipse(cx, 69 + d, 16, 9, blaze(cx, 21, 0.4))
    // The mantle: over one shoulder, through a round clasp, and down.
    before(p, q => {
      if (back) { q.poly(curve([[cx + 22, 32 + d], [cx, 33 + d], [cx - 16, 40 + d], [cx - 12, 47 + d], [cx + 6, 43 + d], [cx + 18, 45 + d]], 2), (x, y) => (Math.floor(y + x * 0.3) % 4 === 0 ? linen[2] : linen[1])); return }
      q.poly(curve([[cx - 20, 30 + d], [cx - 8, 34 + d], [cx + 5, 41 + d], [cx + 4, 48 + d], [cx - 9, 46 + d], [cx - 20, 40 + d]], 2), (x, y) => { const k = Math.floor(y - x * 0.45 + 90) % 4; return k === 0 ? linen[2] : k === 1 ? linen[0] : linen[1] })
      q.poly(curve([[cx + 1, 46 + d], [cx + 8, 46 + d], [cx + 8 + s, 60 + d], [cx + 4 + s * 2, 74 + d], [cx - 4 + s * 2, 82 + d], [cx - 2 + s, 66 + d]], 2), x => { const k = Math.floor(x + 1) % 4; return k === 0 ? linen[2] : k === 1 ? linen[0] : linen[1] }); q.ellipse(cx + 4, 46 + d, 4, 4, ash); q.ellipse(cx + 3.4, 45 + d, 2, 2, red)
    })
    for (const g of [-1, 1]) before(p, q => pauldron(q, X(g * 25), 36 + d, g * e, g * e < 0 ? 1.05 : 0.85))
    crown(cx, 22 + d)
    for (const g of [-1, 1]) before(p, q => band(q, [[cx + g * 4, 21 + d], [cx + g * 12, 20 + d], [cx + g * 20, 14 + d], [cx + g * 20, 6 + d], [cx + g * 14, 2 + d]], t => 7.5 - t * 6, (v, t) => (Math.floor(t * 13) % 3 === 0 ? horn[2] : v * g < 0 ? horn[0] : horn[1])))
    before(p, q => {
      q.poly([[cx - 8, 20 + d], [cx - 4, 16 + d], [cx + 4, 16 + d], [cx + 8, 20 + d], [cx + 8, 28 + d], [cx + 4, 37 + d], [cx, 39 + d], [cx - 4, 37 + d], [cx - 8, 28 + d]], round(cx, 26 + d, 9, 11, bronze)); if (back) { q.rect(cx - 1, 17 + d, 2, 18, bronze[2]); return }
      q.line(cx, 16 + d, cx, 25 + d, bronze[0]); for (const g of [-1, 1]) { q.poly([[cx + g * 1.5, 26 + d], [cx + g * 7.5, 22 + d], [cx + g * 7, 28 + d]], hex('#2a1418')); q.rect(cx + (g > 0 ? 3 : -5), 24 + d, 2, 2, hex('#ff3b1f')); q.line(cx + g * 7, 29 + d, cx + g * 4, 36 + d, gold) }
      q.rect(cx - 1, 27 + d, 2, 3, hex('#2a1418')); for (const u of [-3, -1, 1]) q.rect(cx + u, 32 + d, 1, 3, hex('#2a1418'))
    })
    const l = s * 3
    chain(p, [[X(-29), 42 + d], [X(-22), 56 + d], [X(-33), 66 + d - l]], links); chain(p, [[X(-15), 46 + d], [X(-4), 60 + d], [X(12), 58 + d], [X(22), 44 + d]], links); chain(p, [[X(29), 42 + d], [X(24), 58 + d], [X(34), 66 + d + l]], links); chain(p, [[X(-38), 67 + d - l], [X(-43), 76 + d], [X(-42 + s), 86 + d]], links)
  }, spark(p, _view, step) {
    for (let i = 0; i < 12; i++) { const t = (step / 4 + chance(i)) % 1, x = 8 + chance(i + 20) * 92 + Math.sin(t * 6 + i) * 2, y = 74 - t * 68; p.rect(x, y, t < 0.4 ? 2 : 1, t < 0.4 ? 2 : 1, hex(t < 0.4 ? '#ffe66a' : t < 0.75 ? '#ffb52e' : '#f5601f')) }
  } },

  /** A lanky frog the magenta and blue of a bad dream: two enormous yellow eyes whose pupils are torn black rags, sticky blue fingers spread wide, and a tongue like a dark river that ends in a fork. */
  psychicFrog: { w: 84, h: 56, body: 31, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', cx = 42, s = legs(step), d = sink(step), a = (step * Math.PI) / 2
    const pink = tones('#e86bc0', '#b02f92', '#6a1f72'), blue = tones('#9be8ff', '#3ba9e0', '#2468b0'), ink = tones('#7a4a8c', '#3f1d55', '#241034')
    // Magenta with blue running through it, and a pink fleck here and there.
    const skin = (x: number, y: number, rx: number, ry: number, k = 0): Fill => { const r = round(x, y, rx, ry, pink), b = round(x, y, rx, ry, blue); return (u, v) => { const n = Math.sin((u - x) * 0.55 + Math.sin((v - y) * 0.5) * 1.4) + Math.sin((v - y) * 0.6 - (u - x) * 0.2) + k; return n > 1.05 ? b(u, v) : (Math.floor(u) * 7 + Math.floor(v) * 11) % 23 === 0 ? pink[0] : r(u, v) } }
    const reach = (q: Pixels, at: Pt[], t = 1) => { const c = dim(pink, t), b = dim(blue, t); limb(q, at, 5, c[1], 3.2); for (let i = 0; i + 1 < at.length; i++) { q.line(at[i][0] - 1, at[i][1] - 1, at[i + 1][0] - 1, at[i + 1][1] - 1, c[0]); const m: Pt = [(at[i][0] + at[i + 1][0]) / 2, (at[i][1] + at[i + 1][1]) / 2]; q.rect(m[0], m[1], 2, 2, b[1]) } const z = at[at.length - 1], y = at[at.length - 2]; bar(q, [y[0] * 0.4 + z[0] * 0.6, y[1] * 0.4 + z[1] * 0.6], z, 3.4, b[1], 4) }
    /** Fingers from a hand, each with its round pad. */
    const fingers = (q: Pixels, [x, y]: Pt, ends: Pt[], t = 1) => { const b = dim(blue, t); q.ellipse(x, y, 2.4, 2, b[1]); for (const [u, v] of ends) { bar(q, [x, y], [x + u, y + v], 2.2, b[1]); q.ellipse(x + u, y + v, 2, 1.7, b[1]); q.set(x + u - 1, y + v - 1, b[0]) } }
    const flat: Pt[] = [[-7, 1.5], [-2, 2], [3, 2], [8, 1.5]]
    const eye = (q: Pixels, x: number, y: number, r: number, squash = 1) => {
      q.ellipse(x, y, (r + 1.6) * squash, r + 1.4, round(x, y, r + 1.6, r + 1.6, pink)); q.ellipse(x, y, r * squash, r, (_, v) => (v < y - r * 0.35 ? hex('#ffe98a') : v > y + r * 0.5 ? hex('#d98a24') : hex('#f7c23c')))
      const k = r * squash * 0.78; q.poly([[x - k, y - 1], [x - k * 0.5, y - 2.2], [x - k * 0.2, y - 1], [x + k * 0.3, y - 2.4], [x + k, y - 0.6], [x + k * 0.6, y + 2], [x + k * 0.3, y + 1], [x, y + 2.8], [x - k * 0.35, y + 1.2], [x - k * 0.7, y + 2]], INK); q.rect(x - k * 0.7, y - r * 0.7, 2, 1, WHITE)
    }
    const tongue = (at: Pt[], end: Pt, side1: Pt, side2: Pt) => before(p, q => { band(q, at, t => 3.4 + t * 3.4, (v, t) => (v < -0.45 ? ink[0] : v > 0.5 ? ink[2] : Math.floor(t * 40) % 5 === 0 ? ink[2] : ink[1])); for (const z of [side1, side2]) bar(q, end, [end[0] + z[0], end[1] + z[1]], 5, ink[1], 0.8); q.ellipse(end[0], end[1], 3.4, 3.2, ink[1]) })
    if (side) {
      const w = Math.sin(a) * 1.6
      before(p, q => { reach(q, [[47, 38 + d], [55, 41 + d], [58 + s * 4, 50 - (s > 0 ? 2 : 0)]], 0.72); fingers(q, [58 + s * 4, 51 - (s > 0 ? 2 : 0)], flat, 0.72) })
      before(p, q => { reach(q, [[20, 40 + d], [27, 30 + d], [13, 44], [17 - s * 3, 51 - (s < 0 ? 2 : 0)]], 0.72); fingers(q, [18 - s * 3, 51 - (s < 0 ? 2 : 0)], flat, 0.72) })
      before(p, q => q.poly(curve([[12, 41 + d], [17, 34 + d], [27, 27 + d], [38, 23 + d], [49, 25 + d], [52, 34 + d], [44, 42 + d], [30, 45 + d], [17, 46 + d]], 2), skin(30, 35 + d, 20, 11, 0.5)))
      tongue([[58, 30 + d], [66, 27 + d + w], [75, 26 + d], [78, 33 + d + w], [71, 39 + d], [63, 42 + d - w]], [63, 42 + d - w], [-9, 0], [-5, 8])
      eye(p, 53, 13 + d, 4.5, 0.8)
      before(p, q => { q.poly(curve([[36, 24 + d], [41, 17 + d], [52, 16 + d], [61, 21 + d], [64, 26 + d], [60, 32 + d], [48, 35 + d], [39, 33 + d]], 2), skin(50, 25 + d, 14, 10)); q.line(46, 31 + d, 63, 28 + d, pink[2]); q.rect(62, 23 + d, 1, 1, INK) })
      before(p, q => eye(q, 46, 15 + d, 7.4))
      before(p, q => { reach(q, [[18, 42 + d], [32, 32 + d], [16 + s * 2, 45], [20 + s * 4, 51 - (s > 0 ? 2 : 0)]]); fingers(q, [22 + s * 4, 52 - (s > 0 ? 2 : 0)], flat) })
      before(p, q => { reach(q, [[42, 36 + d], [35, 44 + d], [43 - s * 4, 51 - (s < 0 ? 2 : 0)]]); fingers(q, [44 - s * 4, 52 - (s < 0 ? 2 : 0)], flat) }); return
    }
    const e = back ? -1 : 1, X = (u: number) => cx + e * u, l = s > 0 ? 2 : 0, r = s < 0 ? 2 : 0
    // The long hind legs, folded up at both sides.
    for (const g of [-1, 1]) before(p, q => { const k = g < 0 ? r : l; reach(q, [[X(g * 8), 43 + d], [X(g * 23), 31 + d], [X(g * 15), 45], [X(g * 21), 51 - k]], back ? 1 : 0.85); fingers(q, [X(g * 21), 52 - k], flat, back ? 1 : 0.85) })
    const wave = s * 2, up: Pt = [X(-30), 18 + d + wave]
    const arms = () => {
      before(p, q => { reach(q, [[X(-9), 34 + d], [X(-22), 33 + d], up]); fingers(q, up, [[-7, -2], [-4, -8], [2, -9], [7, -4]]) })
      before(p, q => { reach(q, [[X(9), 35 + d], [X(13), 43 + d], [X(8), 51 - l]]); fingers(q, [X(8), 52 - l], flat) })
    }
    if (back) arms()
    before(p, q => { q.ellipse(cx, 38 + d, 12, 11, skin(cx, 38 + d, 12, 11, back ? 0.9 : 0)); if (!back) q.ellipse(cx, 42 + d, 7, 6, pink[0]); else { q.line(cx - 4, 30 + d, cx - 3, 45 + d, pink[2]); q.line(cx + 4, 30 + d, cx + 3, 45 + d, pink[2]) } })
    if (back) { for (const g of [-1, 1]) { before(p, q => { q.ellipse(cx + g * 14.5, 14.5 + d, 8, 7.6, hex('#f7c23c')); q.ellipse(cx + g * 13, 15 + d, 8.4, 8, skin(cx + g * 13, 15 + d, 8.4, 8)) }) } before(p, q => q.ellipse(cx, 24 + d, 17, 9, skin(cx, 24 + d, 17, 9, 0.5))); return }
    arms()
    before(p, q => { q.ellipse(cx, 25 + d, 17, 9, skin(cx, 25 + d, 17, 9)); q.line(cx - 13, 28 + d, cx - 5, 31 + d, pink[2]); q.line(cx - 5, 31 + d, cx + 6, 31 + d, pink[2]); q.line(cx + 6, 31 + d, cx + 13, 28 + d, pink[2]); q.rect(cx - 3, 23 + d, 1, 1, INK); q.rect(cx + 2, 23 + d, 1, 1, INK) })
    for (const g of [-1, 1]) before(p, q => eye(q, cx + g * 13, 15 + d, 7.6))
    const w = Math.sin(a) * 1.6
    tongue([[cx + 1, 31 + d], [cx + 9, 36 + d], [cx + 20, 33 + d + w], [cx + 31, 27 + d], [cx + 36, 33 + d + w], [cx + 29, 40 + d]], [cx + 29, 40 + d], [-9, 2], [-3, 9])
  } },

  /** A small fierce cat, red as rust and streaked all over, its tail up in a crook and its mouth wide open at whoever comes near; and the rest of the pride behind it, gray as the shadow of their den, looking past you. */
  ocelotPride: { w: 88, h: 56, body: 33, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', foot = 54
    const fur = tones('#f3b184', '#d9774a', '#a34a30'), gray = tones('#b5a8a2', '#877a7a', '#5a4f58'), ash = tones('#9c8f92', '#716670', '#494150')
    interface Coat { c: Tones; streak: RGB; belly: RGB; snarl: boolean }
    const red: Coat = { c: fur, streak: hex('#7d2c20'), belly: hex('#ffe3c4'), snarl: true }, one: Coat = { c: gray, streak: hex('#443a46'), belly: hex('#cfc4ba'), snarl: false }, two: Coat = { c: ash, streak: hex('#383040'), belly: hex('#b5a9a6'), snarl: false }
    const pelt = (x: number, y: number, rx: number, ry: number, o: Coat): Fill => { const r = round(x, y, rx, ry, o.c); return (u, v) => { const a = u - x, b = v - y; return Math.sin(b * 1.25 + a * 0.42 + Math.sin(a * 0.45) * 1.3) > 0.35 && Math.sin(a * 0.5 + b * 0.3) > -0.8 ? o.streak : r(u, v) } }
    const rings = (o: Coat) => (v: number, t: number): RGB => (t > 0.9 || Math.floor(t * 13) % 3 === 0 ? o.streak : v < -0.2 ? o.c[0] : o.c[1])
    const shank = (q: Pixels, at: Pt[], o: Coat, t: number) => { const c = dim(o.c, t), k = lit(o.streak, t); limb(q, at, 7, c[1], 4); const [a, b] = at.slice(-2); for (const m of [0.1, 0.45, 0.8]) { const y = a[1] + (b[1] - a[1]) * m, x = a[0] + (b[0] - a[0]) * m; q.rect(x - 2, y, 4, 1, k) } q.rect(b[0] - 2, b[1] - 1, 7, 3, c[0]); q.set(b[0] + 2, b[1] + 1, k); q.set(b[0] + 4, b[1] + 1, k) }
    const profile = (x: number, y0: number, o: Coat, s: number, d: number, low = 0) => {
      const f = foot + y0, T = (u: number, v: number): Pt => [x + u, f + v + d]
      const leg = (u: number, k: number, lift: number, t: number) => before(p, q => shank(q, u < 0 ? [T(u, -18 + low), [x + u - 4 + k * 0.5, f - 9 + d], [x + u - 2 + k, f - 1 - lift]] : [T(u, -18 + low), [x + u + 1 + k * 0.5, f - 9], [x + u + 1 + k, f - 1 - lift]], o, t))
      before(p, q => band(q, [T(-14, -21 + low), T(-22, -24 + low), T(-25, -32 + low + s), T(-20, -39 + low + s), T(-16 + s, -37 + low)], t => 4.4 - t * 1, rings(o)))
      leg(-8, s * 4, s > 0 ? 2 : 0, 0.7); leg(10, -s * 4, s < 0 ? 2 : 0, 0.7)
      before(p, q => { q.poly(curve([T(-17, -20 + low), T(-10, -25 + low), T(0, -23 + low), T(9, -26 + low), T(16, -23 + low), T(15, -14 + low), T(8, -11 + low), T(-1, -14 + low), T(-9, -12 + low), T(-16, -13 + low)], 2), pelt(x, f - 18 + low + d, 17, 7, o)); q.ellipse(...T(-10, -18 + low), 7, 6.5, pelt(x - 10, f - 18 + low + d, 7, 6.5, o)) })
      leg(-11, -s * 4, s < 0 ? 2 : 0, 1); leg(12, s * 4, s > 0 ? 2 : 0, 1)
      before(p, q => {
        const h = T(19, -29 + low), [hx, hy] = h; q.poly([[hx - 7, hy - 1], [hx + 3, hy + 2], [hx - 2, hy + 11], [hx - 11, hy + 8]], pelt(hx, hy, 9, 8, o))
        for (const u of [1, -5]) { q.poly([[hx + u - 2, hy - 3], [hx + u, hy - 11], [hx + u + 5, hy - 4]], u > 0 ? o.c[2] : o.c[1]); q.set(hx + u + 1, hy - 7, hex('#4a2a30')) }
        q.ellipse(hx, hy, 7, 6.4, pelt(hx, hy, 7, 6.4, o)); q.poly([[hx + 4, hy - 1], [hx + 8, hy], [hx + 9, hy + 3], [hx + 3, hy + 5]], o.belly); q.rect(hx + 7, hy - 1, 2, 2, hex('#7a3038'))
        if (o.snarl) { q.poly([[hx + 1, hy + 3], [hx + 9, hy + 3], [hx + 7, hy + 9], [hx + 2, hy + 8]], hex('#5a1426')); q.poly([[hx, hy + 5], [hx + 3, hy + 8], [hx + 8, hy + 9], [hx + 6, hy + 11], [hx, hy + 9]], o.belly); q.rect(hx + 7, hy + 3, 1, 3, WHITE); q.rect(hx + 4, hy + 3, 1, 2, WHITE); q.rect(hx + 6, hy + 7, 1, 2, WHITE) } else q.line(hx + 5, hy + 3, hx + 8, hy + 3, o.streak)
        q.rect(hx + 2, hy - 3, 3, 3, hex(o.snarl ? '#e4f06a' : '#c8c98a')); q.rect(hx + 4, hy - 3, 1, 3, INK); q.line(hx + 1, hy - 4, hx + 5, hy - 3, o.streak)
      })
    }
    const facing = (x: number, y0: number, o: Coat, s: number, d: number, tail: number, turn = 0) => {
      const f = foot + y0, Y = (v: number) => f + v + d, tl = (q: Pixels) => band(q, [[x, Y(-13)], [x + tail * 4, Y(-17)], [x + tail * 11, Y(-20)], [x + tail * 15, Y(-28) + s], [x + tail * 12, Y(-36) + s], [x + tail * (8 + s), Y(-36)]], t => 4.4 - t, rings(o))
      if (!back) before(p, tl)
      for (const g of [-1, 1]) before(p, q => shank(q, [[x + g * 7, Y(-15)], [x + g * 8.5, f - 8], [x + g * 7 - 1, f - 1 - (g * s < 0 ? 2 : 0)]], o, 0.72))
      if (back) {
        before(p, q => { for (const g of [-1, 1]) q.poly([[x + g * 2, Y(-31)], [x + g * 6.5, Y(-38)], [x + g * 8, Y(-28)]], o.c[2]); q.ellipse(x, Y(-27), 8.5, 6.5, round(x, Y(-27), 8.5, 6.5, o.c)); for (const g of [-1, 0, 1]) q.line(x + g * 4, Y(-31), x + g * 3, Y(-25), o.streak) })
        before(p, q => q.ellipse(x, Y(-17), 9.5, 9, pelt(x, Y(-17), 9.5, 9, o))); for (const g of [-1, 1]) before(p, q => shank(q, [[x + g * 5, Y(-11)], [x + g * 6, f - 6], [x + g * 5 - 1, f - 1 - (g * s > 0 ? 2 : 0)]], o, 1)); before(p, tl); return
      }
      before(p, q => { q.ellipse(x, Y(-16), 8.5, 8.5, pelt(x, Y(-16), 8.5, 8.5, o)); q.ellipse(x, Y(-15), 3.6, 6, o.belly) })
      for (const g of [-1, 1]) before(p, q => shank(q, [[x + g * 5, Y(-15)], [x + g * 5.5, f - 8], [x + g * 5 - 1, f - 1 - (g * s > 0 ? 2 : 0)]], o, 1))
      before(p, q => {
        const y = Y(-27), m = x + turn
        for (const g of [-1, 1]) { q.poly([[x + g * 2.5, y - 5], [x + g * 10, y - 12], [x + g * 10, y - 1]], o.c[1]); q.poly([[x + g * 5, y - 5], [x + g * 9, y - 9], [x + g * 9, y - 3]], hex(o.snarl ? '#8a3c3a' : '#4a3a46')) }
        q.ellipse(x, y, 10.5, 8.5, round(x, y, 10.5, 8.5, o.c)); for (const g of [-1, 0, 1]) q.line(m + g * 3, y - 8, m + g * 2, y - 4, o.streak); for (const g of [-1, 1]) { q.line(x + g * 9, y - 1, x + g * 6, y + 1, o.streak); q.line(x + g * 9, y + 2, x + g * 6, y + 3, o.streak) }
        q.ellipse(m - 2.5, y + 3, 3.5, 3, o.belly); q.ellipse(m + 2.5, y + 3, 3.5, 3, o.belly); q.rect(m - 1, y, 3, 2, hex('#8a3440'))
        for (const g of [-1, 1]) { const u = m + g * 5; q.ellipse(u, y - 1.5, 2.6, 2.2, hex(o.snarl ? '#e4f06a' : '#c8c98a')); q.rect(u + turn * 0.3 - 0.5, y - 3, 1, 3, INK); if (o.snarl) q.line(m + g * 8, y - 5, m + g * 2, y - 2, o.streak) }
        if (o.snarl) { q.ellipse(m + 0.5, y + 7, 4.5, 4, hex('#5a1426')); q.ellipse(m + 0.5, y + 9, 2.5, 1.5, hex('#e0707a')); for (const u of [-3, 3]) q.rect(m + u, y + 4, 1, 3, WHITE); for (const u of [-2, 2]) q.rect(m + u, y + 9, 1, 2, WHITE); q.rect(m - 2, y + 11, 6, 1, o.belly) } else q.line(m - 2, y + 5, m + 3, y + 5, o.streak)
      })
    }
    const s = legs(step), d = sink(step)
    if (side) { profile(30, -7, one, -s, 1 - d); profile(56, -4, two, -s, d, 4); profile(44, 0, red, s, d) }
    else if (back) { facing(44, 0, red, s, d, 1); facing(20, 0, two, -s, 1 - d, -1); facing(68, 0, one, -s, 1 - d, 1) }
    else { facing(20, -5, one, -s, 1 - d, -1, 2); facing(68, -5, two, -s, 1 - d, 1, -2); facing(44, 0, red, s, d, 1) }
  }, spark(p, view) { if (view === 'front') for (const g of [-1, 1]) for (const v of [0, 2]) p.line(44 + g * 8, 30 + v, 44 + g * 13, 29 + v * 1.6, hex('#fff6e6')) } },

  /** Out of the moon at last: a dark blue cap like a toadstool knocked askew, split at the top where two black thorns stand, a burning pink lattice in the cleft, and under it a knot of wine-red arms that wind round one another and end in thin curls, before the pale moon that held it. */
  emrakulTheWorldAnew: { w: 128, h: 112, body: 43, flies: true, glow: 0.1, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', a = (step * Math.PI) / 2, d = sink(step), w = (i: number) => Math.sin(a + i * 1.7) * 1.8
    // Placed as in the painting, whose measures these are.
    const T = ([x, y]: Pt): Pt => { const u = (x - 25) * 0.232 + 3; return [back ? 128 - u : u, (y - 28) * 0.236 + 8 + d] }
    const wine = tones('#cf6f97', '#8f2f63', '#4c1a45'), plum = tones('#a0527f', '#67264f', '#37163a'), dusk = tones('#8c7fae', '#564a7c', '#2e2850')
    const rim = hex('#7f95d8'), navy = hex('#25337a'), night = hex('#161c48'), rib = hex('#3a4fa0')
    const arm = (at: Pt[], w0: number, w1: number, t: Tones, i: number, ring = 0) => coil(p, at.map((z, k) => { const [x, y] = T(z); return [x + (k ? w(i + k) * 0.6 : 0), Math.min(109 - w1 / 2, y + (k ? w(i + k + 2) * 0.6 : 0))] as Pt }), w0, w1, t, ring)
    // The moon.
    p.ellipse(64, 57, 48, 48, (x, y) => { const r = Math.hypot(x - 64, y - 57), n = Math.sin(x * 0.13 + Math.sin(y * 0.11) * 2) + Math.sin(y * 0.17 + x * 0.05); return r > 45.8 ? WHITE : n > 1 ? hex('#a9cbd8') : n < -1.1 ? hex('#eef8fa') : hex('#cfe4ea') })
    const cap = (pts: Pt[], [tx, ty]: Pt, n = 22) => before(p, q => {
      const m = new Pixels(q.w, q.h); m.poly(curve(pts.map(T), 2), INK); const [x0, y0] = T([tx, ty])
      for (let x = 0; x < q.w; x++) { let t = -1; for (let y = 0; y < q.h; y++) if (m.solid(x, y)) { if (t < 0 || !m.solid(x, y - 1)) t = y; const g = Math.sin(Math.atan2(x - x0, y - y0) * n); q.set(x, y, y < t + 2 ? rim : y < t + 4 ? navy : !m.solid(x, y + 1) ? rib : g > 0.7 ? rib : g < -0.35 ? night : navy) } }
    })
    const thorns = (x: number, y: number) => before(p, q => { for (const [u, v, l] of [[-22, 16, 14], [16, 14, -2], [30, 4, 8]]) { const b = T([x + u, y + 26]), e = T([x + u + l, y - v]); limb(q, [b, [b[0] + (e[0] - b[0]) * 0.25, (b[1] + e[1]) / 2], e], 5, night, 1.2); q.line(b[0] - 1, b[1] - 2, e[0], e[1] + 2, rib) } })
    const lattice = (pts: Pt[], hot: Pt) => before(p, q => { const [hx, hy] = T(hot); q.poly(pts.map(T), (x, y) => { const k = (Math.floor(x + y) + 200) % 5, l = (Math.floor(x - y * 0.8) + 200) % 5, r = Math.hypot(x - hx, y - hy); return r < 2.6 ? WHITE : k === 0 || l === 0 ? (r < 12 ? hex('#ffb3df') : hex('#dc6aa6')) : r < 9 ? hex('#a3407e') : hex('#5a1c50') }) })
    const fringe = (x: number, y: number, flip = 1) => { for (const [u, v, m] of [[-70, 20, -12], [-100, 42, 10], [-82, 64, -8], [58, 20, 10], [72, 52, -8], [84, 84, 10]]) arm([[x, y], [x + flip * u * 0.5, y + v * 0.4 + m], [x + flip * u * 0.8, y + v + m * 0.2], [x + flip * u, y + v - 12]], 3, 1, wine, u) }
    if (side) {
      arm([[330, 250], [450, 270], [520, 230], [500, 180], [528, 165]], 4.5, 1, dusk, 1); arm([[270, 260], [180, 270], [120, 220], [150, 190]], 4.5, 1, dusk, 4); arm([[300, 290], [210, 350], [190, 420], [130, 420], [140, 385]], 5, 1, dusk, 2)
      // From the side the cap leans back, and its hollow is turned the way it goes.
      cap([[120, 190], [128, 140], [180, 92], [270, 58], [350, 48], [405, 62], [440, 96], [428, 128], [400, 150], [330, 180], [250, 215], [180, 236], [135, 225]], [390, 70], 20)
      thorns(374, 42); lattice([[366, 62], [412, 66], [434, 96], [400, 130], [370, 210], [300, 210], [352, 120]], [404, 88]); fringe(360, 165)
      arm([[330, 200], [400, 260], [330, 320], [390, 400], [470, 430], [520, 390], [495, 360]], 10, 1.4, plum, 3, 6)
      arm([[310, 210], [260, 270], [330, 310], [270, 400], [180, 440], [90, 400], [80, 330], [115, 318]], 11, 1.4, wine, 1, 6)
      arm([[350, 200], [300, 260], [390, 300], [460, 290], [520, 320], [530, 290]], 9, 1.2, wine, 5, 6)
      arm([[330, 250], [370, 330], [330, 400], [350, 470], [390, 440]], 9, 1.2, wine, 7, 6); return
    }
    // Thin ones behind, out to all sides.
    arm([[240, 262], [180, 285], [188, 240], [140, 250], [128, 222], [165, 205], [188, 190]], 4.5, 1, dusk, 0); arm([[400, 280], [470, 290], [520, 245], [512, 200], [524, 180], [508, 172]], 4.5, 1, dusk, 2)
    arm([[280, 290], [190, 320], [110, 310], [68, 268], [85, 242], [112, 290]], 4, 1, dusk, 3); arm([[390, 320], [440, 370], [465, 350], [448, 335]], 4, 1, dusk, 5)
    const body = () => {
      arm([[330, 330], [360, 400], [330, 440], [280, 430], [270, 400]], 6, 1.2, plum, 4, 6); arm([[370, 300], [400, 370], [395, 430], [370, 480]], 6, 1.2, plum, 6, 6)
      arm([[290, 240], [220, 290], [150, 310], [124, 345], [150, 366], [156, 350]], 7, 1.2, plum, 8, 6)
      arm([[355, 210], [420, 300], [460, 390], [420, 445], [340, 450], [310, 475]], 9, 1.4, plum, 2, 6)
      arm([[300, 300], [240, 330], [190, 395], [120, 405], [105, 375]], 9, 1.3, plum, 9, 6)
      arm([[290, 200], [245, 240], [300, 275], [360, 310], [330, 370], [230, 415], [130, 440], [75, 395], [70, 330], [35, 338]], 12, 1.4, wine, 1, 6)
      arm([[350, 190], [305, 215], [350, 260], [430, 300], [490, 312], [532, 350], [522, 378], [494, 368]], 11, 1.3, wine, 3, 6)
    }
    if (back) { body(); thorns(366, 46); cap([[150, 150], [150, 105], [200, 70], [290, 48], [366, 44], [430, 70], [480, 130], [502, 200], [490, 250], [440, 268], [370, 240], [300, 225], [220, 212], [170, 190]], [366, 20], 24); return }
    cap([[158, 128], [160, 98], [205, 70], [290, 52], [362, 46], [420, 78], [468, 130], [492, 185], [486, 228], [450, 250], [400, 246], [340, 200], [260, 190], [200, 176]], [362, 62], 26)
    thorns(364, 46); lattice([[330, 58], [394, 62], [376, 110], [384, 175], [290, 180], [338, 118]], [362, 78]); fringe(335, 160); body()
  } },
} satisfies Record<string, Beast>
