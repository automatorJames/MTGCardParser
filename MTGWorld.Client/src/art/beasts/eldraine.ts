import { type Fill, hex, lit, mix, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, INK, legs, orb, sink, slab, WHITE } from './tools.ts'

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
/** Where a smooth bend between four points has got to. */
const bend = ([a, b, c, d]: Pt[], t: number): Pt => { const u = 1 - t, k = [u * u * u, 3 * u * u * t, 3 * u * t * t, t * t * t]; return [a[0] * k[0] + b[0] * k[1] + c[0] * k[2] + d[0] * k[3], a[1] * k[0] + b[1] * k[1] + c[1] * k[2] + d[1] * k[3]] }
/** Something round and bendy along such a curve, lit from above and the left. */
const tube = (p: Pixels, at: Pt[], wide: number, f: RGB, end = wide) => {
  for (const [k, o, c] of [[1, 0, lit(f, 0.68)], [0.72, -0.14, f], [0.26, -0.24, lit(f, 1.28)]] as [number, number, RGB][])
    for (let i = 0; i <= 40; i++) { const [x, y] = bend(at, i / 40), w = wide + ((end - wide) * i) / 40; p.ellipse(x + w * o, y + w * o, Math.max(0.6, (w / 2) * k), Math.max(0.6, (w / 2) * k), c) }
}

// The goose.
const GILT = hex('#dc9a30'), GILT_HI = hex('#ffdc74'), GILT_LO = hex('#965c1e')
const gold = (t: number): RGB => (t > 1 ? mix(GILT, GILT_HI, (t - 1) * 1.8) : mix(GILT_LO, GILT, (t - 0.5) * 2))
/** A wing of gold held high: the arm up to the wrist, and three rows of feathers hanging from it. */
const gilded = (p: Pixels, x: number, y: number, dir: number, up: number, t = 1) => {
  const wrist: Pt = [x + dir * 11, y - 15 - up], arm = (k: number): Pt => [wrist[0] + (x - wrist[0]) * k, wrist[1] + (y - wrist[1]) * k]
  const quill = (a: Pt, turn: number, long: number, wide: number, f: RGB) => { const b: Pt = [a[0] + dir * Math.cos(turn) * long, a[1] + Math.sin(turn) * long]; bar(p, a, b, wide, lit(f, t), wide * 0.6); p.line(a[0], a[1], b[0], b[1], lit(f, t * 0.7)) }
  for (let i = 0; i < 7; i++) quill(wrist, 0.1 - up * 0.035 + i * 0.2, 20 - i * 0.6, 4.6, i % 2 ? gold(0.95) : gold(1.2))
  for (let i = 0; i < 6; i++) quill(arm(i / 6), 1.3 + i * 0.05, 18 - i * 1.4, 4.6, i % 2 ? gold(0.75) : gold(0.95))
  for (let i = 0; i < 5; i++) quill(wrist, 0.2 - up * 0.03 + i * 0.28, 9, 4, i % 2 ? gold(1.5) : gold(1.25))
  for (let i = 1; i < 6; i++) quill(arm(i / 6), 1.35, 8 - i * 0.5, 4, i % 2 ? gold(1.2) : gold(1.45))
  limb(p, [wrist, arm(0.5), [x, y]], 4.6, mix(GILT_LO, GILT_HI, t * t), 6); p.line(wrist[0] - 1, wrist[1] - 1, arm(0.6)[0] - 1, arm(0.6)[1] - 1, lit(hex('#fff4bc'), t))
}
/** A golden egg. */
const egg = (p: Pixels, x: number, y: number) => before(p, q => { q.ellipse(x, y, 3.6, 4.4, ball(hex('#f2b938'), x, y, 3.6, 4.4)); q.rect(x - 2, y - 2, 1, 2, WHITE) })

// The beast of many heads, and of many lines.
const FUR = hex('#d8ae48'), MOSS = hex('#5f7a30'), SCALE = hex('#23683f')
/** Tufts on a coat. */
const tufts = (p: Pixels, x: number, y: number, rx: number, ry: number, f: RGB) => { for (let i = 0; i < rx * ry * 0.16; i++) { const a = i * 2.4, r = Math.sqrt((i + 0.5) / (rx * ry * 0.16)) * 0.86, u = Math.floor(x + Math.cos(a) * r * rx), v = Math.floor(y + Math.sin(a) * r * ry); if (p.solid(u, v)) p.line(u, v, u - 1, v + 2, lit(f, i % 3 ? 0.78 : 1.3)) } }
/** One of its heads in its wild blond mane: cross, asleep or smug. */
const maned = (p: Pixels, x: number, y: number, r: number, view: string, mood: number, sway: number) => before(p, q => {
  const rim: Pt[] = []; for (let i = 0; i < 26; i++) { const a = (i / 26) * 6.283 + 0.1, k = i % 2 ? r * 0.96 : r * (1.24 + 0.16 * Math.sin(i * 2.7 + mood) + (Math.sin(a) < -0.5 ? 0.14 : 0)); rim.push([x + Math.cos(a) * k + (i % 2 ? 0 : sway), y + Math.sin(a) * k - (Math.sin(a) < 0 ? 1 : 0)]) }
  q.poly(rim, ball(FUR, x, y, r * 1.2, r * 1.2)); for (let i = 0; i < 13; i++) { const a = (i / 13) * 6.283 + 0.3; q.line(x + Math.cos(a) * r * 0.66, y + Math.sin(a) * r * 0.66, x + Math.cos(a) * r, y + Math.sin(a) * r, i % 3 ? lit(FUR, 0.66) : hex('#fbe9a2')) }
  if (view === 'back') { for (let i = 0; i < 9; i++) { const u = x - 4 + (i % 3) * 4, v = y - 4 + Math.floor(i / 3) * 3.5; q.line(u, v, u - 1, v + 2, i % 2 ? lit(FUR, 0.66) : hex('#fbe9a2')) } return }
  const side = view === 'side', fx = x + (side ? 3 : 0), pale = hex('#f0d68a'), dark = hex('#4a3216')
  q.ellipse(fx, y + 0.5, r * 0.7, r * 0.78, hex('#e0bb62'))
  if (side) {
    q.ellipse(fx + 4, y + 2.5, 4, 3, pale); q.rect(fx + 6, y, 2, 2, dark); q.rect(fx + 3, y + 4, 4, 1, dark)
    q.line(fx - 1, y - 3, fx + 3, y - 2, dark); if (mood === 1) q.rect(fx, y - 1, 3, 1, dark); else { q.rect(fx, y - 2, 2, 2, mood ? hex('#9fe05a') : hex('#9fe05a')); q.rect(fx + 1, y - 2, 1, 2, INK) }
  } else {
    q.ellipse(fx, y + 3, 3.6, 2.8, pale); q.rect(fx - 1, y + 1, 2, 2, dark); q.rect(fx - 2, y + 4, 4, 1, dark); if (mood === 2) q.set(fx + 2, y + 3, dark); if (mood === 0) { q.set(fx - 3, y + 5, dark); q.set(fx + 2, y + 5, dark) }
    for (const d of [-1, 1]) { const u = fx + (d < 0 ? -4 : 2); if (mood === 1) q.rect(u, y - 1, 2, 1, dark); else { q.rect(u, y - 2, 2, 2, hex('#b6ee6a')); q.rect(u + (d < 0 ? 1 : 0), y - 2, 1, 2, INK) } q.line(fx + d * 4 - (d > 0 ? 1 : 0), y - 4, fx + d - (d > 0 ? 1 : 0), y - 3, dark) }
  }
})

// The lady of the loch.
const LILAC = hex('#9a86d6'), RED = hex('#b8242c')
const lily = (p: Pixels, x: number, y: number, r: number, bloom: boolean) => {
  before(p, q => { q.ellipse(x, y, r, r * 0.42, ball(hex('#6f9440'), x, y, r, r * 0.42)); q.line(x, y, x + r * 0.8, y + 1, hex('#3c5a2a')) })
  if (bloom) before(p, q => { const c = hex('#b44cc8'); for (const [u, v, k] of [[-5, -2, 0.8], [5, -2, 0.7], [-3, -5, 1], [3, -5, 0.85], [0, -6, 1.25]] as [number, number, number][]) bar(q, [x, y], [x + u, y + v], 4, lit(c, k), 1.4); q.rect(x - 1, y - 2, 3, 2, hex('#ffb13a')) })
}
/** The sword she was given to mind: hilt up, and its point in the water. */
const sword = (p: Pixels, [x0, y0]: Pt, [x1, y1]: Pt) => before(p, q => {
  const n = Math.hypot(x1 - x0, y1 - y0), u = (x1 - x0) / n, v = (y1 - y0) / n, at = (k: number, s = 0): Pt => [x0 + u * k - v * s, y0 + v * k + u * s], pale = hex('#eef3a4')
  bar(q, at(0), at(n * 0.4), 4, hex('#9fdde0')); bar(q, at(n * 0.38), at(n * 0.76), 4, pale); const a = at(0), b = at(n * 0.76); q.line(a[0], a[1], b[0], b[1], WHITE)
  bar(q, at(n * 0.76), at(n * 0.95), 2.6, hex('#dcd884')); bar(q, at(n * 0.77, -7), at(n * 0.77, 7), 3, pale); for (const e of [at(n * 0.77, -7), at(n * 0.77, 7), at(n * 0.96)]) q.ellipse(e[0], e[1], 2, 2, hex('#fbfbc8'))
})

// The grim knight.
const COAT = hex('#62627a'), CLOAK = hex('#5a2a86'), TRIM = hex('#d3a444'), PLATE = hex('#3a3d52'), CORN = hex('#4c6ce0')
const soul = (p: Pixels, x: number, y: number) => before(p, q => { q.ellipse(x, y, 5, 5, hex('#2f55d8')); q.ellipse(x, y, 4, 4, hex('#7fb4ff')); q.ellipse(x - 0.5, y - 0.5, 2.5, 2.5, WHITE); q.rect(x - 1, y - 8, 2, 3, TRIM); for (const d of [-5, 4]) q.rect(x + d, y - 2, 1, 4, hex('#242840')); q.rect(x - 2, y + 4, 4, 2, TRIM); q.rect(x, y + 6, 1, 3, TRIM) })
const grim = (p: Pixels, x: number, y: number, view: string) => before(p, q => {
  const skin = hex('#cdbcc2'), grey = hex('#8f8c96'), side = view === 'side'
  q.ellipse(x, y, 5.5, 6, (u) => (u > x + 2 && !side ? lit(skin, 0.78) : skin)); q.ellipse(x - (side ? 0.5 : 0), y - 4.6, 5.6, 2.8, ball(grey, x, y - 5, 5.4, 2.8)); if (!side && view !== 'back') q.rect(x - 1, y - 4, 4, 2, skin)
  if (view === 'back') { q.ellipse(x, y - 1, 5.8, 5, ball(grey, x, y - 1, 5.8, 5)); for (const u of [-3, 0, 3]) q.line(x + u, y - 4, x + u, y + 1, lit(grey, 0.75)); return }
  const dark = hex('#4a3a4c')
  if (side) { q.rect(x - 6, y - 5, 4, 7, grey); q.rect(x - 6, y - 1, 2, 4, lit(grey, 0.75)); q.rect(x - 1, y - 1, 2, 3, lit(skin, 0.85)); q.rect(x + 5, y, 2, 2, skin); q.rect(x + 2, y - 2, 4, 1, dark); q.rect(x + 3, y - 1, 1, 2, hex('#2c4ab0')); q.rect(x + 3, y + 3, 3, 1, dark) }
  else { q.rect(x - 6, y - 5, 2, 5, grey); q.rect(x + 4, y - 5, 2, 5, lit(grey, 0.8)); q.rect(x - 4, y - 2, 3, 1, dark); q.rect(x + 1, y - 2, 3, 1, dark); q.rect(x - 3, y - 1, 1, 2, hex('#2c4ab0')); q.rect(x + 2, y - 1, 1, 2, hex('#2c4ab0')); q.rect(x - 1, y, 1, 2, lit(skin, 0.75)); q.rect(x - 2, y + 3, 4, 1, dark) }
})

// The biscuit.
const BISCUIT = hex('#cf7c32'), ICING = hex('#f3f4fb')
const crumbs = (p: Pixels) => { for (let y = 0; y < p.h; y++) for (let x = 0; x < p.w; x++) if ((x * 13 + y * 29 + ((x * y) % 7)) % 37 === 0 && p.solid(x, y)) { const k = (y * p.w + x) * 4; p.set(x, y, lit([p.data[k], p.data[k + 1], p.data[k + 2]], 0.8)) } }
/** A zigzag of icing round a wrist or an ankle. */
const zig = (p: Pixels, x: number, y: number) => { for (let i = -3; i <= 3; i++) p.rect(x + i, y + (i % 2 ? 0 : 1), 1, 2, ICING) }
const pie = (p: Pixels, x: number, y: number, rx: number, ry: number) => before(p, q => { q.ellipse(x, y, rx, ry, ball(hex('#e0a558'), x, y, rx, ry)); for (let i = 0; i < 12; i++) { const a = i * 0.524; q.set(x + Math.cos(a) * (rx - 1), y + Math.sin(a) * (ry - 1), hex('#a86a2c')) } q.ellipse(x + 0.5, y + 0.5, rx * 0.52, ry * 0.52, hex('#7a1f22')); q.rect(x - 1, y - 1, 2, 1, hex('#d24a3a')); q.set(x + 1, y + 1, hex('#d24a3a')) })

/** Throne of Eldraine. */
export const ELDRAINE = {
  /** A goose all of gold that comes down with both wings high, its neck bent to look down its beak at you, two golden eggs in its feet. */
  gildedGoose: { w: 84, h: 60, body: 41, flies: true, glow: 0.18, paint(p, view, step) {
    const up = [0, 5, 1, -5][step % 4], s = legs(step), foot = hex('#e88a2a'), b = up > 3 ? 1 : up < -3 ? -1 : 0
    const web = (x: number, y: number, t: number) => { p.poly([[x - 1, y - 2], [x + 2, y - 2], [x + 5, y + 4], [x + 1, y + 3], [x - 4, y + 4]], lit(foot, t)); p.line(x, y - 1, x, y + 3, lit(foot, t * 0.7)) }
    if (view === 'side') {
      before(p, q => gilded(q, 46, 31 + b, -1, up * 0.6 + 4, 0.66))
      limb(p, [[40, 44 + b], [38 - s, 50]], 2.6, lit(foot, 0.75)); limb(p, [[34, 44 + b], [31 + s, 50]], 2.6, foot); web(40 - s, 51, 0.75); web(30 + s, 51, 1); egg(p, 35, 54)
      p.poly([[26, 32 + b], [13, 30 + b + s], [11, 34 + b + s], [15, 37 + b + s], [13, 40 + b + s], [27, 43 + b]], (_x, y) => (y % 4 < 1 ? GILT_LO : GILT))
      orb(p, 35, 38 + b, 14, 7.6, GILT); orb(p, 45, 35 + b, 8, 8, gold(1.15)); for (const [u, v] of [[24, 41], [29, 43], [34, 41], [39, 43], [44, 40], [48, 37]]) p.line(u, v + b, u + 3, v + 1 + b, GILT_LO)
      tube(p, [[49, 34 + b], [63, 27 + b], [44, 17 + b], [56, 11 + b]], 8, GILT, 5.4); p.ellipse(50, 34 + b, 3, 4, GILT_HI)
      before(p, q => { q.ellipse(58, 11 + b, 5, 4.2, ball(gold(1.3), 58, 11 + b, 5, 4.2)); q.poly([[61, 8 + b], [71, 14 + b], [68, 16 + b], [60, 14 + b]], foot); q.line(62, 13 + b, 68, 15 + b, lit(foot, 0.6)); q.rect(59, 9 + b, 2, 2, INK); q.set(59, 9 + b, WHITE); q.line(57, 7 + b, 61, 8 + b, GILT_LO) })
      before(p, q => gilded(q, 42, 33 + b, -1, up)); return
    }
    const cx = 42, back = view === 'back'
    const wings = () => { before(p, q => gilded(q, cx - 7, 30 + b, -1, up)); before(p, q => gilded(q, cx + 7, 30 + b, 1, up, 0.95)) }
    if (!back) wings()
    for (const d of [-1, 1]) limb(p, [[cx + d * 4, 45 + b], [cx + d * 6, 50 - d * s]], 2.6, foot)
    web(cx - 9, 51 + s, 1); web(cx + 8, 51 - s, 0.8); egg(p, cx - 4, 54); egg(p, cx + 4, 54)
    before(p, q => { orb(q, cx, 37 + b, 9.5, 11, GILT); if (!back) q.ellipse(cx - 1, 32 + b, 5.5, 5, GILT_HI); for (let i = 0; i < 9; i++) { const u = cx - 6 + (i % 3) * 5 + (Math.floor(i / 3) % 2), v = 36 + Math.floor(i / 3) * 4 + b; q.line(u, v, u + 1, v + 1, GILT_LO); q.line(u + 1, v + 1, u + 2, v, GILT_LO) } })
    if (back) { wings(); before(p, q => { for (const d of [-2, 2, -1, 1, 0]) bar(q, [cx, 38 + b], [cx + d * 3.4 + s, 50 + b - Math.abs(d)], 4, d % 2 ? GILT : gold(1.3), 3) }) }
    before(p, q => tube(q, back ? [[cx, 33 + b], [cx - 9, 25 + b], [cx + 3, 20 + b], [cx - 1, 11 + b]] : [[cx, 32 + b], [cx + 9, 25 + b], [cx - 5, 20 + b], [cx + 1, 11 + b]], 8, gold(1.15), 6))
    before(p, q => { const x = back ? cx - 1 : cx + 1, y = 11 + b; q.ellipse(x, y, 5, 4.6, ball(gold(1.3), x, y, 5, 4.6)); if (back) return; q.poly([[x - 3, y + 1], [x + 3, y + 1], [x + 2, y + 7], [x, y + 9], [x - 2, y + 7]], foot); q.rect(x - 1, y + 3, 1, 1, GILT_LO); q.rect(x + 1, y + 3, 1, 1, GILT_LO); q.rect(x - 4, y - 1, 2, 2, INK); q.rect(x + 2, y - 1, 2, 2, INK); q.set(x - 4, y - 1, WHITE); q.set(x + 2, y - 1, WHITE) })
  }, spark(p, view, step) {
    const at: Pt[] = view === 'side' ? [[28, 8], [64, 5], [20, 20], [50, 4], [72, 24], [44, 55]] : [[24, 9], [60, 8], [34, 6], [50, 4], [12, 40], [72, 42]]
    at.forEach(([x, y], i) => { const k = (i + step) % 4; if (k < 3) { p.set(x, y - k, hex('#fff6c0')); if (!k) for (const [u, v] of [[1, 0], [-1, 0], [0, 1], [0, -1]]) p.set(x + u, y + v, hex('#ffcf4a')) } })
  } },

  /** Three shaggy blond heads on three long necks, a furry chest gone green with moss, green haunches, and a snake of a tail in a great loop. */
  questingBeast: { w: 92, h: 70, body: 37, paint(p, view, step) {
    const s = legs(step), d = sink(step), foot = 67, neck = (q: Pixels, a: Pt[], t = 1) => tube(q, a, 11, lit(FUR, t * 0.92), 9)
    const paw = (q: Pixels, a: Pt, k: Pt, e: Pt, w: number, f: RGB, side: boolean) => { limb(q, [a, k, [e[0], e[1] - 3]], w, slab(f, k[0] - w / 2, w), w * 0.8); tufts(q, (a[0] + k[0]) / 2, (a[1] + k[1]) / 2 + 1, w * 0.6, 7, f); q.ellipse(e[0] + (side ? 2 : 0), e[1] - 2, 6, 3.4, ball(f, e[0], e[1] - 2, 6, 3.4)); for (const u of [-2, 1, 4]) q.rect(e[0] + u + (side ? 1 : -1), e[1], 1, 2, hex('#3a2c16')) }
    if (view === 'side') {
      before(p, q => tube(q, [[26, 54 + d], [-3, 62 + d], [3, 22 - s], [26, 33 + s * 2]], 8, SCALE, 1.6))
      before(p, q => paw(q, [34, 50 + d], [30 - s * 4, 57], [33 - s * 6, foot - (s < 0 ? 2 : 0)], 8, lit(MOSS, 0.66), true)); before(p, q => paw(q, [60, 46 + d], [62 + s * 4, 56], [62 + s * 7, foot - (s > 0 ? 2 : 0)], 8, lit(FUR, 0.66), true))
      before(p, q => { neck(q, [[58, 38 + d], [62, 30 + d], [57, 24 + d], [60, 16 + d]], 0.8) }); maned(p, 61, 12 + d, 7.4, view, 2, -s)
      before(p, q => neck(q, [[56, 40 + d], [51, 36 + d], [46, 32 + d], [45, 24 + d]])); before(p, q => neck(q, [[60, 40 + d], [68, 39 + d], [75, 36 + d], [76, 28 + d]]))
      before(p, q => { orb(q, 47, 44 + d, 18, 10, mix(FUR, MOSS, 0.35)); orb(q, 59, 41 + d, 10.5, 12, FUR); tufts(q, 54, 42 + d, 16, 11, FUR); q.ellipse(64.5, 42 + d, 4.5, 7.5, hex('#b7c264')); tufts(q, 64.5, 42 + d, 4, 7, hex('#b7c264')) })
      before(p, q => { orb(q, 32, 49 + d, 12, 11, MOSS); tufts(q, 32, 48 + d, 12, 11, MOSS) })
      maned(p, 44, 22 + d, 7.4, view, 1, -s); maned(p, 76, 27 + d, 7.4, view, 0, -s)
      before(p, q => paw(q, [31, 52 + d], [27 + s * 4, 58], [28 + s * 7, foot - (s > 0 ? 2 : 0)], 9, MOSS, true)); before(p, q => paw(q, [57, 48 + d], [58 - s * 4, 57], [58 - s * 7, foot - (s < 0 ? 2 : 0)], 9, FUR, true)); return
    }
    const back = view === 'back', e = back ? -1 : 1, cx = 46, X = (u: number) => cx + e * u, f1 = s > 0 ? 2 : 0, f2 = s < 0 ? 2 : 0
    const tail = () => before(p, q => tube(q, back ? [[cx, 54 + d], [84, 70 + d], [96, 26 - s], [70, 37 + s * 2]] : [[cx - 12, 56 + d], [0, 66 + d], [-6, 24 - s], [23, 36 + s * 2]], 8, SCALE, 1.6))
    const heads = () => {
      before(p, q => neck(q, [[X(1), 36 + d], [X(5), 30 + d], [X(0), 24 + d], [X(3), 16 + d]], 0.85)); maned(p, X(3), 13 + d, 7.8, view, 2, s)
      before(p, q => neck(q, [[X(-4), 38 + d], [X(-15), 38 + d], [X(-12), 32 + d], [X(-14), 26 + d]])); before(p, q => neck(q, [[X(5), 40 + d], [X(16), 42 + d], [X(15), 36 + d], [X(17), 32 + d]]))
      maned(p, X(-14), 23 + d, 7.8, view, 1, s); maned(p, X(18), 29 + d, 7.8, view, 0, s)
    }
    if (back) {
      heads(); for (const [u, l] of [[-9, f2], [9, f1]]) before(p, q => paw(q, [X(u), 48], [X(u), 56], [X(u), foot - 2 - l], 8, lit(FUR, 0.7), false))
      before(p, q => { orb(q, cx, 44 + d, 13, 12, mix(FUR, MOSS, 0.4)); tufts(q, cx, 42 + d, 12, 11, FUR) }); before(p, q => { orb(q, cx, 51 + d, 15, 11, MOSS); tufts(q, cx, 51 + d, 15, 11, MOSS) })
      for (const [u, l] of [[-10, f1], [10, f2]]) before(p, q => paw(q, [X(u), 52 + d], [X(u * 1.15), 58], [X(u * 1.1), foot - l], 9, MOSS, false)); tail(); return
    }
    tail(); before(p, q => { orb(q, cx, 52 + d, 17, 11, MOSS); tufts(q, cx, 52 + d, 17, 11, MOSS) }); for (const [u, l] of [[-14, f2], [14, f1]]) before(p, q => paw(q, [X(u), 54 + d], [X(u), 58], [X(u), foot - 2 - l], 8, lit(MOSS, 0.8), false))
    heads(); before(p, q => { orb(q, cx, 46 + d, 11, 13, FUR); tufts(q, cx, 46 + d, 11, 13, FUR); q.ellipse(cx, 45 + d, 6, 9, hex('#b7c264')); tufts(q, cx, 45 + d, 5, 8, hex('#b7c264')) })
    for (const [u, l] of [[-7, f1], [7, f2]]) before(p, q => paw(q, [X(u), 50 + d], [X(u), 57], [X(u), foot - l], 9, FUR, false))
  } },

  /** A violet lady up to her chest in her own piece of loch, eyes alight, red hair adrift on the water all about her, with water lilies, and a shining sword held by the blade. */
  emryLurkerOfTheLoch: { w: 88, h: 56, body: 36, glow: 0.12, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = 44, X = (u: number) => cx + e * u, w = [0, 1, 0, -1][step % 4], wy = 46, b = sink(step), green = hex('#1f5560'), hy = 19 + b
    p.ellipse(cx, wy, 41, 8, (x, y) => { const r = Math.hypot((x - cx) / 41, (y - wy) / 8); return (r * 9 - step * 0.75 + 30) % 3 < 0.55 ? hex('#3f8f98') : (x * 3 + y * 11 + step * 4) % 53 < 2 ? hex('#8fd6d2') : r > 0.9 ? lit(green, 1.15) : green })
    const lock = (q: Pixels, a: Pt[], k: number, t = 1) => tube(q, a.map(([u, v], i) => [X(u), v + (i === 2 ? w * k : i === 3 ? -w * k : 0)] as Pt), 3.6, lit(RED, t), 1.4)
    lily(p, X(-29), wy - 4, 7, false); lily(p, X(27), wy - 5, 6, true)
    if (side) { for (const [a, k] of [[[[-3, 16], [-16, 18], [-20, 34], [-40, 36]], 2], [[[-4, 20], [-14, 28], [-22, 38], [-39, 43]], -2], [[[-3, 14], [-14, 12], [-18, 26], [-35, 30]], -2]] as [Pt[], number][]) before(p, q => lock(q, a, k, k > 0 ? 1 : 0.8)) }
    else for (const [a, k] of [[[[-5, 15], [-20, 12], [-20, 32], [-41, 30]], 2], [[[5, 15], [20, 12], [20, 32], [41, 34]], -2], [[[-5, 19], [-16, 24], [-22, 38], [-40, 40]], -2], [[[5, 19], [16, 24], [24, 40], [40, 42]], 2]] as [Pt[], number][]) before(p, q => lock(q, a, k, k > 0 ? 1 : 0.8))
    const arm = (q: Pixels, a: Pt[], t = 1) => limb(q, a, 4.4, lit(LILAC, t), 3.4)
    const hand = (x: number, y: number) => before(p, q => { q.ellipse(x, y, 2.8, 2.5, lit(LILAC, 1.1)); for (const u of [-2, 0, 2]) q.rect(x + u, y - 1, 1, 4, lit(LILAC, 1.3)) })
    const blade = () => sword(p, [X(side ? 2 : -14), 48], [X(side ? 31 : 27), 9 + b])
    if (back) { blade(); arm(p, [[X(8), 35 + b], [X(15), 35 + b], [X(13), 24 + b]]) }
    if (side) before(p, q => arm(q, [[X(3), 35 + b], [X(13), 36 + b], [X(18), 27 + b]], 0.75))
    // Her shoulders, and the dark green of the loch she wears.
    before(p, q => { const r = side ? 6 : 10; q.poly([[cx - r, 35 + b], [cx - r + 3, 31 + b], [cx + r - 3, 31 + b], [cx + r, 35 + b], [cx + r - 2, wy], [cx - r + 2, wy]], slab(LILAC, cx - r, r * 2)); q.rect(cx - 2, 27 + b, 4, 5, lit(LILAC, 0.8)); q.poly([[cx - r + 1, 36 + b], [cx + r - 1, 36 + b], [cx + r - 2, wy], [cx - r + 2, wy]], slab(hex('#2f7468'), cx - r, r * 2)); for (let u = -r + 2; u < r - 1; u += 3) q.rect(cx + u, 37 + b, 1, 2, hex('#57a88c')) })
    p.rect(cx - 11, wy - 1, 22, 2, hex('#8fd6d2')); p.rect(cx - 9, wy, 18, 1, green)
    // The head: fins for ears, red hair close about the face.
    before(p, q => {
      const x = cx + (side ? 1 : 0), fin = lit(LILAC, 1.1)
      if (side) q.poly([[x - 2, hy], [x - 7, hy - 4], [x - 4, hy + 3]], fin); else for (const d of [-1, 1]) q.poly([[x + d * 6, hy - 2], [x + d * 11, hy - 6], [x + d * 7, hy + 3]], fin)
      q.ellipse(x, hy, 7, 8, ball(LILAC, x, hy, 7, 8)); q.ellipse(x, hy - 4, 7.8, 5.6, ball(RED, x, hy - 4, 7.8, 5.6))
      if (back) { q.ellipse(x, hy, 8, 9, ball(RED, x, hy, 8, 9)); q.poly([[x - 8, hy], [x + 8, hy], [x + 9 + w, wy], [x - 9 + w, wy]], slab(RED, x - 8, 16)); for (const u of [-5, -1, 3]) q.line(x + u, hy - 5, x + u + w, wy - 1, lit(RED, 0.66)); for (const [u, v, k] of [[-8, 5, -1], [-3, 7, -0.4], [3, 6, 0.5], [8, 5, 1]]) q.poly([[x + u - 3 + w, wy - 3], [x + u + 3 + w, wy - 3], [x + u + k * 8 - w, wy + v]], k > 0 ? lit(RED, 0.78) : RED); q.rect(x + 2, hy - 7, 3, 2, hex('#9cc05a')); return }
      if (side) { q.rect(x - 8, hy - 3, 5, 9, RED); q.poly([[x - 7, hy - 6], [x - 1, hy - 4], [x - 4, hy + 9], [x - 8, hy + 9]], slab(RED, x - 8, 7)); q.poly([[x - 4, hy - 1], [x - 8, hy - 5], [x - 5, hy + 3]], fin); q.rect(x + 6, hy + 1, 2, 2, LILAC); q.rect(x + 2, hy, 3, 2, hex('#3c2450')); q.rect(x + 3, hy + 5, 4, 1, hex('#4c3478')); q.line(x + 2, hy - 4, x + 5, hy - 2, RED) }
      else { q.rect(x - 8, hy - 4, 2, 8, RED); q.rect(x + 6, hy - 4, 2, 8, lit(RED, 0.75)); q.poly([[x - 1, hy - 4], [x + 3, hy - 4], [x + 1, hy + 1]], RED); for (const u of [-5, 2]) q.rect(x + u, hy, 3, 2, hex('#3c2450')); q.set(x, hy + 3, lit(LILAC, 0.7)); q.rect(x - 2, hy + 5, 4, 1, hex('#4c3478')) }
      q.rect(x + 1, hy - 8, 3, 2, hex('#9cc05a')); q.rect(x + 4, hy - 6, 2, 2, WHITE)
    })
    if (back) { hand(X(13), 23 + b); lily(p, X(-22), wy + 3, 8, true); lily(p, X(18), wy + 4, 6, false); return }
    // One lock lies right across her, as she lurks.
    if (!side) before(p, q => lock(q, [[-24, 38], [-6, 35], [8, 42], [26, 38]], 1.5))
    blade()
    if (side) { before(p, q => arm(q, [[cx - 1, 36 + b], [cx + 4, 42 + b], [cx + 8, 40 + b]])); hand(cx + 9, 39 + b); hand(cx + 19, 26 + b) }
    else { before(p, q => arm(q, [[cx + 9, 35 + b], [cx + 16, 34 + b], [cx + 14, 24 + b]])); before(p, q => arm(q, [[cx - 9, 35 + b], [cx - 12, 41 + b], [cx - 5, 40 + b]])); hand(cx + 13, 23 + b); hand(cx - 5, 39 + b) }
    lily(p, X(-22), wy + 3, 8, true); lily(p, X(20), wy + 4, 6, false)
  }, spark(p, view, step) {
    const hy = 19 + sink(step), eye = (x: number) => { p.rect(x, hy, 2, 2, hex('#fff27a')); p.set(x, hy, WHITE) }
    if (view === 'front') { eye(40); eye(47) } else if (view === 'side') eye(48)
    const x = view === 'back' ? 20 : 68; if (step % 2) { p.set(x, 7, WHITE); p.set(x + 6, 14, hex('#fbfbc8')) } else p.set(x + 4, 6, WHITE)
  } },

  /** An old gray knight with no smile in a great purple cloak, on a tall gray horse hung with gold and purple tassels, holding up a lantern of blue souls. */
  syrKonradTheGrim: { w: 92, h: 82, body: 47, paint(p, view, step) {
    const s = legs(step), d = sink(step), foot = 79, dim = lit(COAT, 0.66), mane = hex('#34304a'), hoof = hex('#26222e')
    const tassel = (q: Pixels, x: number, y: number) => { q.rect(x - 1, y, 3, 2, TRIM); q.poly([[x - 1, y + 2], [x + 2, y + 2], [x + 4 - s * 0.5, y + 6], [x + 0.5 - s * 0.5, y + 9], [x - 2 - s * 0.5, y + 6]], hex('#93358c')) }
    if (view === 'side') {
      const leg = (q: Pixels, x: number, hind: boolean, k: number, f: RGB) => { const up = k > 0 ? 2 : 0, kx = x + k * 4 + (hind ? -2 : 1), ex = x + k * 8; limb(q, [[x, 54 + d], [kx, 64], [ex, 73 - up]], 8, f, 4); q.ellipse(ex, 73 - up, 3, 2.4, lit(f, 1.15)); q.poly([[ex - 2, 74 - up], [ex + 3, 74 - up], [ex + 5, foot - up], [ex - 3, foot - up]], hoof) }
      before(p, q => tube(q, [[20, 47 + d], [10, 46 + d], [10, 58], [7 - s * 2, 68]], 6, mane, 3))
      before(p, q => leg(q, 29, true, -s, dim)); before(p, q => leg(q, 55, false, s, dim)); before(p, q => leg(q, 24, true, s, COAT))
      before(p, q => { orb(q, 38, 51 + d, 20, 9.5, COAT); orb(q, 26, 50 + d, 9, 9.5, COAT); orb(q, 55, 49 + d, 9, 10.5, COAT) })
      before(p, q => { q.poly([[46, 47 + d], [60, 53 + d], [66, 40 + d], [70, 30 + d], [60, 22 + d], [53, 32 + d]], (x, y) => (x + y * 0.45 > 79 + d ? lit(COAT, 1.15) : COAT)); q.line(60, 51 + d, 68, 33 + d, dim) })
      before(p, q => leg(q, 53, false, -s, lit(COAT, 1.05)))
      for (let i = 0; i < 7; i++) { const t = i / 6; p.line(62 - t * 14, 21 + t * 22 + d, 56 - t * 13 - s, 24 + t * 22 + d, i % 2 ? mane : lit(mane, 1.3), 3) }
      // The head is thrown up, in a bridle of gold.
      before(p, q => { q.poly([[60, 22 + d], [66, 18 + d], [81, 22 + d], [84, 26 + d], [82, 30 + d], [74, 31 + d], [66, 33 + d]], (_x, y) => (y > 28 + d ? dim : COAT)); q.poly([[62, 21 + d], [62, 13 + d], [66, 18 + d]], lit(COAT, 1.2)); q.rect(69, 21 + d, 3, 3, INK); q.set(70, 21 + d, hex('#9fc4ff')); q.set(82, 25 + d, INK); q.line(78, 29 + d, 82, 28 + d, INK) })
      p.line(66, 19 + d, 67, 31 + d, TRIM); p.line(77, 21 + d, 76, 30 + d, TRIM); p.line(66, 20 + d, 77, 23 + d, TRIM); tassel(p, 71, 32 + d)
      p.line(47, 44 + d, 61, 52 + d, TRIM, 2); for (const [x, y] of [[54, 48], [61, 52]]) tassel(p, x, y + d);
      // The rider; the lantern is in the hand beyond.
      before(p, q => limb(q, [[44, 31 + d], [51, 35 + d], [55, 32 + d]], 5, lit(PLATE, 0.75))); p.line(50, 41 + d, 74, 31 + d, TRIM); soul(p, 56, 36 + d); before(p, q => q.ellipse(56, 29 + d, 2.4, 2.2, hex('#262838')))
      before(p, q => { limb(q, [[39, 45 + d], [46, 49 + d], [44, 60 + d]], 7, PLATE, 5); q.poly([[41, 60 + d], [47, 60 + d], [50, 64 + d], [41, 64 + d]], hoof); q.rect(42, 50 + d, 7, 1, TRIM) })
      before(p, q => { q.poly([[33, 27 + d], [44, 27 + d], [46, 35 + d], [44, 46 + d], [34, 46 + d]], slab(CORN, 33, 12)); q.rect(34, 40 + d, 11, 3, TRIM); q.rect(37, 41 + d, 2, 1, lit(TRIM, 0.6)) })
      before(p, q => { q.poly([[34, 25 + d], [44, 26 + d], [43, 32 + d], [36, 36 + d], [32, 48 + d], [27, 57 + d + s], [18, 54 + d], [11 - s, 59 + d], [8 - s * 2, 53 + d], [20, 40 + d]], (x, y) => ((x * 2 + y + s) % 11 < 3 ? lit(CLOAK, 0.66) : x * 0.8 + y < 62 ? lit(CLOAK, 1.25) : CLOAK)) })
      before(p, q => { limb(q, [[39, 31 + d], [41, 39 + d], [49, 39 + d]], 5, PLATE); q.rect(44, 37 + d, 1, 4, TRIM) }); p.rect(36, 24 + d, 8, 3, TRIM); p.rect(40, 27 + d, 3, 3, hex('#9fc4ff')); grim(p, 40, 17 + d, view); return
    }
    const cx = 46, back = view === 'back', e = back ? -1 : 1, X = (u: number) => cx + e * u
    const leg = (x: number, k: number, f: RGB, short = 0) => before(p, q => { const up = (k > 0 ? 4 : 0) + short; limb(q, [[x, 56], [x, 66 - up / 2], [x, 73 - up]], 7.5, slab(f, x - 4, 8), 4.6); q.poly([[x - 3, 74 - up], [x + 3, 74 - up], [x + 4, foot - up], [x - 4, foot - up]], hoof) })
    const cloak = () => before(p, q => q.poly([[cx - 6, 24 + d], [cx + 6, 24 + d], [cx + 12, 30 + d], [cx + 19 + s, 58 + d], [cx + 13, 55 + d], [cx + 8 + s, 60 + d], [cx, 56 + d], [cx - 8 + s, 60 + d], [cx - 13, 55 + d], [cx - 19 + s, 58 + d], [cx - 12, 30 + d]], (x, y) => { const t = (x - cx) / (8 + (y - 24) * 0.35); return Math.abs(Math.sin(t * 7)) < 0.3 ? lit(CLOAK, 0.62) : t < -0.35 ? lit(CLOAK, 1.28) : t > 0.55 ? lit(CLOAK, 0.8) : CLOAK }))
    leg(cx - 7, -s, dim, 2); leg(cx + 7, s, dim, 2)
    if (back) {
      before(p, q => { q.poly([[cx - 5, 30 + d], [cx - 4, 17 + d], [cx + 4, 17 + d], [cx + 5, 30 + d]], COAT) })
      leg(cx - 8, s, COAT); leg(cx + 8, -s, COAT); before(p, q => orb(q, cx, 53 + d, 13.5, 11, COAT)); before(p, q => limb(q, [[X(9), 32 + d], [X(18), 36 + d], [X(19), 30 + d]], 5, PLATE)); soul(p, X(20), 35 + d); before(p, q => q.ellipse(X(20), 28 + d, 2.4, 2.2, hex('#262838')))
      before(p, q => limb(q, [[X(-9), 32 + d], [X(-15), 40 + d], [X(-10), 43 + d]], 5, PLATE)); for (const u of [-14, 14]) before(p, q => limb(q, [[cx + u * 0.8, 48 + d], [cx + u, 60 + d]], 6, PLATE, 5))
      cloak(); before(p, q => tube(q, [[cx, 57 + d], [cx - 1, 60 + d], [cx + s, 66], [cx + s * 4, 74]], 7, mane, 3)); p.rect(cx - 5, 23 + d, 10, 2, TRIM); grim(p, cx, 16 + d, view); return
    }
    cloak(); leg(cx - 7, s, COAT); leg(cx + 7, -s, lit(COAT, 0.85))
    for (const u of [-14, 14]) before(p, q => { limb(q, [[cx + u * 0.6, 46 + d], [cx + u, 52 + d], [cx + u, 61 + d]], 6.5, PLATE, 5); q.rect(cx + u - 3, 61 + d, 6, 3, hoof); q.rect(cx + u - 3, 53 + d, 6, 1, TRIM) })
    before(p, q => orb(q, cx, 52 + d, 11.5, 12, COAT))
    before(p, q => { q.poly([[cx - 8, 26 + d], [cx + 8, 26 + d], [cx + 8, 44 + d], [cx - 8, 44 + d]], slab(CORN, cx - 8, 16)); q.rect(cx - 8, 38 + d, 16, 3, TRIM) })
    before(p, q => { for (const g of [-1, 1]) q.poly([[cx + g * 4, 24 + d], [cx + g * 13, 29 + d], [cx + g * 12, 36 + d], [cx + g * 7, 32 + d]], lit(CLOAK, g < 0 ? 1.25 : 0.9)) })
    before(p, q => { limb(q, [[cx - 11, 33 + d], [cx - 14, 41 + d], [cx - 7, 44 + d]], 5, PLATE); q.rect(cx - 15, 38 + d, 4, 1, TRIM) }); before(p, q => limb(q, [[cx + 11, 33 + d], [cx + 18, 37 + d], [cx + 20, 30 + d]], 5, lit(PLATE, 0.85))); soul(p, cx + 20, 36 + d); before(p, q => q.ellipse(cx + 20, 28 + d, 2.4, 2.2, hex('#262838')))
    p.rect(cx - 5, 23 + d, 10, 3, TRIM); p.rect(cx - 8, 27 + d, 3, 3, hex('#9fc4ff')); grim(p, cx, 16 + d, view)
    before(p, q => {
      q.poly([[cx - 5, 36 + d], [cx - 6, 29 + d], [cx - 2, 34 + d]], lit(COAT, 1.2)); q.poly([[cx + 5, 36 + d], [cx + 6, 29 + d], [cx + 2, 34 + d]], dim)
      q.poly([[cx - 5, 35 + d], [cx + 5, 35 + d], [cx + 6, 42 + d], [cx + 4, 56 + d], [cx - 4, 56 + d], [cx - 6, 42 + d]], slab(COAT, cx - 6, 12)); q.ellipse(cx, 56 + d, 4.6, 3.6, lit(COAT, 1.15)); q.rect(cx - 3, 56 + d, 1, 2, INK); q.rect(cx + 2, 56 + d, 1, 2, INK)
      q.rect(cx - 6, 41 + d, 2, 3, INK); q.rect(cx + 4, 41 + d, 2, 3, INK); q.set(cx - 6, 41 + d, hex('#9fc4ff')); q.set(cx + 5, 41 + d, hex('#9fc4ff')); q.poly([[cx - 2, 33 + d], [cx + 2, 33 + d], [cx + 1, 42 + d]], mane); q.rect(cx - 5, 38 + d, 10, 1, TRIM); q.rect(cx - 5, 51 + d, 10, 1, TRIM)
    })
    for (const u of [-9, 8]) tassel(p, cx + u, 55 + d); tassel(p, cx, 61 + d)
  }, spark(p, view, step) {
    const d = sink(step), x = view === 'side' ? 56 : view === 'back' ? 26 : 66, y = (view === 'back' ? 35 : 36) + d
    ;[[-7, -4], [7, -2], [-6, 5], [6, 6]].forEach(([u, v], i) => { if ((i + step) % 2) { p.set(x + u, y + v - 1, hex('#8fbcff')); p.set(x + u, y + v, hex('#dcebff')) } })
  } },

  /** A brute of a gingerbread man on the run: limbs like warm dough, a dripping grin of icing, and somebody's pie still on one foot. */
  gingerbrute: { w: 68, h: 66, body: 43, paint(p, view, step) {
    const s = legs(step), d = sink(step), back = view === 'back', side = view === 'side', B = BISCUIT
    if (side) {
      const far = lit(B, 0.72), cx = 34
      const leg = (k: number, f: RGB, pied: boolean) => before(p, q => {
        // Forward, under it, or kicked up behind.
        const e: Pt = k > 0 ? [cx + 15, 59] : k < 0 ? [cx - 18, 50] : pied ? [cx - 7, 59] : [cx + 3, 61]
        tube(q, [[cx, 40 + d], k > 0 ? [cx + 15, 40 + d] : [cx + 9, 50], k > 0 ? [cx + 4, 56] : [cx - 4, 58], e], 9, f, 7.5)
        if (pied) { if (k < 0) pie(q, e[0] - 2, e[1] + 1, 5, 7); else pie(q, e[0] + 1, e[1] + 1, 7.5, 3.6) } else { q.ellipse(e[0] + 2, e[1], 6, 3.4, ball(f, e[0] + 2, e[1], 6, 3.4)); if (k >= 0) zig(q, e[0], e[1] - 6) }
      })
      before(p, q => tube(q, [[cx + 1, 27 + d], [cx + 6 - s * 8, 36 + d], [cx + 15 - s * 10, 36 + d], [cx + 15 - s * (s < 0 ? 9 : 20), 25 + d]], 7, far, 7.5)); leg(s, far, false)
      before(p, q => { q.poly([[cx - 5, 22 + d], [cx + 6, 22 + d], [cx + 8, 32 + d], [cx + 6, 44 + d], [cx - 6, 44 + d], [cx - 7, 32 + d]], slab(B, cx - 7, 15)); crumbs(q); for (const v of [26, 31, 36]) q.rect(cx + 5, v + d, 3, 2, hex('#4a2414')) })
      leg(-s, B, true)
      before(p, q => { const x = cx + 4, y = 14 + d; q.ellipse(x, y, 9.5, 10, ball(B, x, y, 9.5, 10)); q.rect(x - 4, y + 7, 8, 4, B); crumbs(q); q.ellipse(x + 4, y - 4, 2, 1.6, hex('#4a2414')); q.rect(x + 3, y - 7, 4, 1, lit(B, 0.6)) ; q.poly([[x + 1, y + 1], [x + 9, y], [x + 9, y + 5], [x + 3, y + 6]], hex('#5a2c18')); q.line(x, y, x + 9, y - 1, ICING, 1); q.line(x + 1, y + 1, x + 3, y + 6, ICING, 1); q.line(x + 3, y + 6, x + 8, y + 5, ICING, 1); for (const u of [4, 7]) q.rect(x + u, y, 1, 3, ICING); q.rect(x + 3, y + 6, 1, 5 - s, ICING); q.rect(x + 6, y + 6, 1, 3 + s, ICING) })
      before(p, q => { tube(q, [[cx - 2, 27 + d], [cx - 8 + s * 6, 37 + d], [cx - 3 + s * 12, 41 + d], [cx + 2 + s * 15, 33 + d]], 7.5, B, 8); crumbs(q); zig(q, cx + s * 14, 36 + d) }); for (let i = 0; i < 3; i++) { p.rect(cx - 4 + i * 4, 41 + d, 2, 1, ICING); p.rect(cx - 5 + i * 4, 42 + d, 1, 2, ICING); p.set(cx - 3 + i * 4, 43 + d, ICING) }
      return
    }
    const cx = 34, e = back ? -1 : 1, X = (u: number) => cx + e * u
    const leg = (u: number, k: number, pied: boolean) => before(p, q => {
      const x = X(u), y = k > 0 ? 53 : 61; tube(q, k > 0 ? [[X(u * 0.6), 41 + d], [X(u * 2.6), 44 + d], [X(u * 2.4), 50], [x, y]] : [[X(u * 0.6), 41 + d], [X(u * 1.9), 46], [X(u * 0.5), 52], [x, y]], 9.5, B, 8); crumbs(q)
      if (pied) { if (k > 0 && !back) pie(q, x, y + 1, 7, 6.5); else pie(q, x, y, 7.5, 3.6) } else { q.ellipse(x + e, y, 6, 3.4, ball(B, x + e, y, 6, 3.4)); zig(q, x, y - 6) }
    })
    const arm = (u: number, lift: number) => before(p, q => { tube(q, [[X(u * 0.8), 27 + d], [X(u * 2.1), 27 + d], [X(u * 1.9), 40 + d - lift * 1.2], [X(u * 2.9), 37 + d - lift]], 8, B, 8.5); crumbs(q); zig(q, X(u * 2.5), 36 + d - lift) })
    leg(-7, s, true); leg(7, -s, false); arm(-8, 2 + s * 5)
    before(p, q => { const v = 19 + d + s * 3; tube(q, [[X(6), 27 + d], [X(15), 28 + d], [X(28), 42 + d], [X(24), v]], 8, B, 8.5); crumbs(q); zig(q, X(24), v + 6) })
    before(p, q => {
      q.poly([[cx - 8, 22 + d], [cx + 8, 22 + d], [cx + 9, 28 + d], [cx + 6, 34 + d], [cx + 8, 45 + d], [cx - 8, 45 + d], [cx - 6, 34 + d], [cx - 9, 28 + d]], slab(B, cx - 9, 18)); crumbs(q); if (back) return
      for (const v of [26, 31, 36]) { q.rect(cx - 1, v + d, 3, 2, hex('#4a2414')); q.set(cx - 1, v + d, hex('#8a5230')) }
      for (let i = 0; i < 4; i++) { const u = cx - 7 + i * 4; q.rect(u, 40 + d, 2, 1, ICING); q.rect(u - 1 + (i ? 0 : 1), 41 + d, 1, 2, ICING); q.rect(u + 2, 41 + d, 1, 2, ICING) }
    })
    before(p, q => {
      const x = cx + e * (1 + s), y = 13 + d; q.ellipse(x, y, 10.5, 10.5, ball(B, x, y, 10.5, 10.5)); q.rect(x - 5, y + 8, 10, 3, B); crumbs(q); if (back) return
      for (const g of [-5, 4]) { q.rect(x + g - 1, y - 5, 3, 4, hex('#4a2414')); q.rect(x + g - 2, y - 4, 5, 2, hex('#4a2414')); q.rect(x + g - 1, y - 1, 3, 1, lit(B, 1.3)); q.line(x + g - 2, y - 6 + (g > 0 ? 0 : -1), x + g + 2, y - 6 + (g > 0 ? -1 : 0), lit(B, 0.6)) }
      q.poly([[x - 7, y + 1], [x + 7, y], [x + 5, y + 6], [x - 4, y + 7]], hex('#5a2c18')); q.line(x - 7, y + 1, x + 6, y, ICING); q.line(x - 7, y + 1, x - 4, y + 7, ICING); q.line(x - 4, y + 7, x + 4, y + 6, ICING); q.line(x + 4, y + 6, x + 6, y, ICING); for (const u of [-4, -1, 2]) { q.rect(x + u, y + 1, 2, 2, ICING); q.rect(x + u + 1, y + 5, 1, 2, ICING) }
      q.rect(x - 5, y + 6, 1, 5 + s, ICING); q.rect(x - 1, y + 7, 1, 3, ICING); q.rect(x + 3, y + 7, 1, 5 - s, ICING)
    })
  } },
} satisfies Record<string, Beast>
