import { type Fill, hex, lit, mix, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, GOLD, INK, legs, sink, WHITE } from './tools.ts'

type Pt = [number, number]

/** A straight piece as thick one way as another, which may taper. */
const bar = (p: Pixels, [x0, y0]: Pt, [x1, y1]: Pt, wide: number, f: Fill, end = wide) => {
  const n = Math.hypot(x1 - x0, y1 - y0) || 1, u = -(y1 - y0) / n / 2, v = (x1 - x0) / n / 2
  p.poly([[x0 + u * wide, y0 + v * wide], [x1 + u * end, y1 + v * end], [x1 - u * end, y1 - v * end], [x0 - u * wide, y0 - v * wide]], f)
}
/** A limb through several joints, round at each, from one thickness to another. */
const limb = (p: Pixels, at: Pt[], wide: number, f: Fill, end = wide) => at.forEach((a, i) => {
  const w = (k: number) => wide + ((end - wide) * k) / Math.max(1, at.length - 1)
  p.ellipse(a[0], a[1], w(i) / 2, w(i) / 2, f); if (i) bar(p, at[i - 1], a, w(i - 1), f, w(i))
})
/** The same, lit from above and the left. */
const tube = (p: Pixels, at: Pt[], wide: number, f: RGB, end = wide) => {
  limb(p, at, wide, lit(f, 0.66), end)
  limb(p, at.map(([x, y]): Pt => [x - wide * 0.1, y - wide * 0.13]), wide * 0.72, f, end * 0.72)
  if (wide > 5) limb(p, at.map(([x, y]): Pt => [x - wide * 0.18, y - wide * 0.22]), wide * 0.26, lit(f, 1.22), end * 0.2)
}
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
/** What is drawn from the front, turned over left to right for the back. */
const turned = (p: Pixels, back: boolean, draw: (q: Pixels) => void) => {
  if (!back) return draw(p)
  const q = new Pixels(p.w, p.h); draw(q); p.data.set(q.mirror().data)
}
/** Places drawn about a point, looking right, moved to where they belong: turned by so much, and looking left if asked. */
const placed = (x: number, y: number, turn: number, left = false, size = 1) => (u: number, v: number): Pt => {
  const c = Math.cos(turn), s = Math.sin(turn), a = (u * c - v * s) * size
  return [x + (left ? -a : a), y + (u * s + v * c) * size]
}
/** All of it some rows further down, for what wants more room above. */
const lowered = (p: Pixels, by: number, draw: (q: Pixels) => void) => { const q = new Pixels(p.w, p.h - by); draw(q); p.data.set(q.data, by * p.w * 4) }
const wave = (step: number, i = 0) => Math.sin((step * Math.PI) / 2 + i)

// ---- Sire of Seven Deaths
const BONE = hex('#d9cfc0'), MEAT = hex('#842a38'), VEIN = hex('#3d8ecb'), DUSK = hex('#372a68')
/** One of its skulls: a bald dome that runs down into a beak. */
const skull = (p: Pixels, x: number, y: number, r: number, lean: number, blank = false) => before(p, q => {
  if (!blank) q.poly([[x - r * 0.8, y], [x + r * 0.8, y], [x + lean * r + 1, y + r * 2.5], [x + lean * r - 0.5, y + r * 2.5]], lit(BONE, 0.86))
  q.ellipse(x, y, r, r, ball(BONE, x, y, r, r))
  if (blank) return
  const socket = hex('#4a1a26'); q.rect(x - r * 0.62 + lean, y + r * 0.45, 2, 1, socket); q.rect(x - r * 0.4 + lean, y + r * 0.45 + 1, 1, 1, socket); q.rect(x + r * 0.28 + lean, y + r * 0.45, 2, 1, socket); q.rect(x + r * 0.3 + lean, y + r * 0.45 + 1, 1, 1, socket)
  q.line(x + lean, y + r, x + lean * r, y + r * 2, lit(BONE, 0.58))
})
/** One of its arms: red to the elbow, plates of bone, a blue wrist, and a hand that is all dark fingers. */
const reach = (p: Pixels, a: Pt, b: Pt, c: Pt, way: number, wide = 5, far = false) => before(p, q => {
  const d = far ? 0.72 : 1, mid = (t: number): Pt => [b[0] + (c[0] - b[0]) * t, b[1] + (c[1] - b[1]) * t], n = Math.hypot(c[0] - b[0], c[1] - b[1]) || 1, u = (c[0] - b[0]) / n, v = (c[1] - b[1]) / n
  tube(q, [a, b], wide, lit(MEAT, d)); q.line(a[0], a[1], b[0], b[1], lit(VEIN, d))
  tube(q, [mid(0.5), c], wide, lit(VEIN, d))
  tube(q, [b, mid(0.52)], wide + 1, lit(BONE, d), wide - 1)
  q.poly([[b[0] - u * 4 + v * 2, b[1] - v * 4 - u * 2], [b[0] + v * wide * 0.6, b[1] - u * wide * 0.6], [b[0] - v * wide * 0.6, b[1] + u * wide * 0.6]], lit(BONE, d))
  q.line(...mid(0.3), ...mid(0.6), lit(BONE, 0.62 * d))
  const at = placed(c[0], c[1], way), ink = lit(DUSK, d)
  limb(q, [at(0, 0), at(3, 0)], 4, ink, 4.6)
  for (const [f, g, h] of [[-0.85, 6, 10], [-0.1, 7.5, 12], [0.6, 6.5, 10.5], [1.6, 4, 7]]) { const k = at(2.5 + Math.cos(f) * g, Math.sin(f) * g), t = at(2.5 + Math.cos(f * 0.35) * h, Math.sin(f) * h * 0.72 + 1.5); limb(q, [at(3, f * 1.6), k, t], 1.9, f < 0.3 ? lit(ink, 1.2) : ink, 0.9) }
})
const coil = (p: Pixels, at: Pt[], wide: number, f: RGB, end: number) => before(p, q => {
  const c = curve(at, 7); tube(q, c, wide, f, end)
  for (let i = 2; i < c.length - 2; i += 2) { const w = wide + ((end - wide) * i) / c.length, [x, y] = c[i], [u, v] = c[i + 1], n = Math.hypot(u - x, v - y) || 1; q.line(x, y, x - ((v - y) / n) * w * 0.34, y + ((u - x) / n) * w * 0.34, lit(f, 0.55)) }
})

// ---- Kiora
const SEA = hex('#58b4e6'), SHELL = hex('#b02c48'), MANE = hex('#8ad8f2'), ARM = hex('#7a3058')
/** An arm of the thing that follows her, rising out of the ground. */
const sucker = (p: Pixels, at: Pt[], wide: number, end: number) => {
  const c = curve(at, 7); tube(p, c, wide, ARM, end)
  for (let i = 1; i < c.length - 1; i += 3) { const w = wide + ((end - wide) * i) / c.length; if (w > 3) p.rect(c[i][0] + w * 0.18, c[i][1], 1.5, 1.5, hex('#d08aa4')) }
}
/** Her bident, from the butt to the fork, and its two long points. */
const bident = (p: Pixels, butt: Pt, fork: Pt, a: Pt[], b: Pt[]) => before(p, q => {
  bar(q, butt, fork, 2, lit(SHELL, 0.72), 3.4)
  for (const t of [b, a]) { limb(q, curve([fork, ...t], 5), 5, t === a ? SHELL : lit(SHELL, 0.8), 1.2); const c = curve([fork, ...t], 5); c.forEach(([x, y], i) => { if (i % 2 && i < c.length - 3) q.rect(x, y - 1, 1, 1, hex('#f08a9c')) }) }
})
/** A row of red scales that overlap, each a little point. */
const scales = (p: Pixels, x: number, y: number, w: number, rows: number, narrow = 0) => {
  for (let r = rows - 1; r >= 0; r--) { const a = x + r * narrow, b = w - r * narrow * 2, n = Math.max(2, Math.round(b / 5)); for (let i = 0; i < n; i++) { const u = a + (i * b) / n, z = b / n; p.poly([[u, y + r * 3], [u + z, y + r * 3], [u + z, y + r * 3 + 2.5], [u + z / 2, y + r * 3 + 5], [u, y + r * 3 + 2.5]], (i + r) % 2 ? SHELL : lit(SHELL, 0.8)); p.rect(u, y + r * 3, z - 1, 1, lit(SHELL, 1.25)) } }
}

// ---- Bloodthirsty Conqueror
const PLATE = hex('#4d6a80'), COPPER = hex('#c4844a'), ROSSO = hex('#e8501c'), SASH = hex('#a02434'), CAPE = hex('#333a4e'), PALE = hex('#cdc6c8')
/** His axe: a thorned haft, the broad blade one way and a spike on top. */
const axe = (p: Pixels, hand: Pt, turn: number, left: boolean) => before(p, q => {
  const at = placed(hand[0], hand[1], turn, left), steel = hex('#a9b8c6')
  bar(q, at(-10, 0), at(22, 0), 2.6, hex('#5a4a4c')); q.poly([at(-10, -2), at(-13, 1), at(-9, 3)], steel)
  q.poly([at(21, -2), at(30, 0), at(21, 2)], steel)
  q.poly([at(14, 1), at(21, 1), at(25, 11), at(18, 13.5), at(10, 11)], steel); q.poly([at(10, 11), at(18, 14.5), at(25, 11), at(18, 11.5)], WHITE)
  q.poly([at(15, -1), at(20, -1), at(16, -7)], lit(steel, 0.8)); q.line(...at(3, 0), ...at(13, 0), COPPER)
})
const greave = (p: Pixels, a: Pt, b: Pt, c: Pt, d = 1) => before(p, q => {
  tube(q, [a, b], 7, lit(PLATE, d), 6); tube(q, [b, c], 6, lit(PLATE, d), 4)
  q.poly([[c[0] - 2.5, c[1] - 2], [c[0] + 2.5, c[1] - 2], [c[0] + 1, c[1] + 6]], lit(PLATE, d * 0.85)); q.rect(c[0] - 2, c[1] - 2, 4, 1, lit(COPPER, d))
  q.ellipse(b[0], b[1], 3.4, 2.8, lit(PLATE, d * 1.2)); q.rect(b[0] - 3, b[1] + 2, 6, 1, lit(COPPER, d)); q.rect(b[0] - 0.5, b[1] - 3, 1, 5, lit(COPPER, d))
})

// ---- Twinflame Tyrant
const LAVA = hex('#c8401e'), SCALE = hex('#4e3a46'), HOT = hex('#ffb02e'), BLAZE = hex('#fff08a'), SAIL = hex('#d9482a')
/** One of its two heads, roaring: looking right and turned by so much, or the same to the left. */
const roar = (p: Pixels, x: number, y: number, turn: number, left: boolean, gape: number) => before(p, q => {
  const at = placed(x, y, turn, left, 1.16), g = gape
  for (const [a, b, c, d] of [[-1, 0, -9, -1], [-2, 4, -9, 6], [1, -4, -7, -8]]) q.poly([at(a, b - 2), at(c, d), at(a + 2, b + 2.5)], SCALE)
  q.poly([at(4, 0), at(20, -1), at(15, 8 + g), at(5, 6)], HOT); q.poly([at(4, 1), at(13, 1), at(10, 5 + g * 0.5), at(5, 5)], BLAZE)
  for (const [a, b] of [[2, 6], [6, 7], [10, 8]]) q.poly([at(a, b + g * 0.3), at(a - 3, b + 6 + g * 0.5), at(a + 4, b + 1 + g * 0.5)], SCALE)
  q.poly([at(-3, 2), at(5, 3), at(9, 6 + g * 0.6), at(17, 6 + g), at(18, 8 + g), at(16, 10 + g), at(8, 9.5 + g * 0.7), at(0, 7)], LAVA); q.poly([at(0, 6), at(8, 8.5 + g * 0.7), at(17, 8.5 + g), at(16, 10.5 + g), at(8, 10.5 + g * 0.7), at(0, 8)], SCALE)
  q.poly([at(-3, -4), at(3, -7), at(9, -6), at(13, -4), at(19, -5.5), at(22, -3), at(21, 0.5), at(10, 1.5), at(4, 3), at(-3, 4)], LAVA)
  q.poly([at(-4, -4), at(3, -7.5), at(9, -6.5), at(13, -4.5), at(19, -6), at(22, -3.5), at(21, -2), at(13, -2), at(10, -0.5), at(6, -1), at(4, 2), at(1, 0), at(-1, 4), at(-4, 1)], SCALE); q.line(...at(3, -6), ...at(10, -5), lit(SCALE, 1.4))
  for (const t of [11, 14.5, 18.5]) q.poly([at(t, 0), at(t + 2, 0), at(t + 1, 3.4)], WHITE)
  for (const t of [11, 15]) q.poly([at(t, 8 + g), at(t + 2, 8 + g), at(t + 1, 4.5 + g)], WHITE)
  q.poly([at(4, -6), at(0, -12), at(-8, -14), at(-2, -8), at(0, -4)], hex('#e88a3a')); q.poly([at(4, -6), at(0, -12), at(-8, -14), at(-1, -10)], hex('#ffce7a'))
  const e = at(8, -2.5); q.rect(e[0] - 1, e[1] - 1, 3, 2, BLAZE); q.rect(e[0], e[1] - 1, 1, 2, INK)
})
/** A neck, scaled dark above and glowing between the scales below. */
const neck = (p: Pixels, at: Pt[], left: boolean) => before(p, q => {
  const c = curve(at, 7), s = left ? 1 : -1
  limb(q, c, 13, SCALE, 9); limb(q, c.map(([x, y]): Pt => [x - s * 2.2, y + 1.2]), 8.5, LAVA, 6); limb(q, c.map(([x, y]): Pt => [x - s * 3.6, y + 2]), 3.4, HOT, 2.4)
  c.forEach(([x, y], i) => { if (i % 2 && i < c.length - 2) { q.line(x - s * 5, y + 3, x - s, y + 1, lit(LAVA, 0.6)); q.poly([[x + s * 3, y - 3], [x + s * 9, y - 4], [x + s * 4, y + 2]], lit(SCALE, 1.25)) } })
})
/** A wing: a dark arm with a hooked hand at its bend, and a burning sail hung from long ribs. */
const sail = (p: Pixels, root: Pt, elbow: Pt, wrist: Pt, tips: Pt[], foot: Pt, d = 1) => before(p, q => {
  const rim: Pt[] = [root, elbow, wrist]
  tips.forEach((t, i) => { rim.push(t); const n = tips[i + 1] ?? foot; rim.push([(t[0] + n[0]) * 0.42 + wrist[0] * 0.16, (t[1] + n[1]) * 0.42 + wrist[1] * 0.16]) }); rim.push(foot)
  const base = lit(SAIL, d), lo = lit(hex('#8f2a26'), d), hi = lit(hex('#f07a3a'), d)
  q.poly(rim, (x, y) => { const t = (y - wrist[1]) / 46 + ((x * 3 + y * 5) % 7) * 0.015; return t < 0.26 ? lo : t > 0.72 ? hi : base })
  for (const t of tips) limb(q, [wrist, t], 2.6, lit(SCALE, d * 1.05), 1)
  tube(q, [root, elbow, wrist], 6, lit(SCALE, d * 1.25), 5)
  const s = wrist[0] < root[0] ? -1 : 1
  for (const [u, v] of [[-8, 1], [-7, 6], [-3, 8]]) limb(q, [wrist, [wrist[0] - s * u * -1, wrist[1] + v * 0.3 - 2], [wrist[0] - s * u * -1.25, wrist[1] + v]], 2.6, lit(hex('#8b7f8e'), d), 1)
})
const talon = (p: Pixels, a: Pt, b: Pt, c: Pt, dir: number, d = 1) => before(p, q => {
  tube(q, [a, b], 10, lit(LAVA, d), 8); tube(q, [b, c], 7, lit(LAVA, d), 6); for (let i = 0; i < 3; i++) q.rect(b[0] - 3 + i * 2, b[1] - 3 + i, 2, 1, lit(SCALE, d))
  for (const u of [-3, 0, 3]) { limb(q, [[c[0] + u, c[1]], [c[0] + u * 1.4 + dir * 3, c[1] + 2]], 3, lit(LAVA, d * 1.1), 2.4); q.rect(c[0] + u * 1.4 + dir * 3 - 0.5, c[1] + 2, 2, 3, lit(hex('#4a4048'), d)) }
})

// ---- Loot
const FUR = hex('#e2662c'), CREAM = hex('#fbeedb'), SLATE = hex('#5a7890'), NAVY = hex('#28405e')
/** His scarf's loose end, blown out behind him. */
const streamer = (p: Pixels, x: number, y: number, dir: number, step: number) => before(p, q => {
  const c = curve([[x, y], [x + dir * 6, y - 2 + wave(step)], [x + dir * 12, y + 1 + wave(step, 1)], [x + dir * 19, y - 4 + wave(step, 2) * 1.5]], 6)
  const [u, v] = c[c.length - 1]; limb(q, c, 4.5, NAVY, 6.5); q.poly([[u - dir * 2, v - 3.5], [u + dir * 7, v - 6], [u + dir * 3, v - 1], [u + dir * 6, v + 3], [u - dir * 2, v + 3.5]], NAVY)
  limb(q, c.map(([a, b]): Pt => [a, b + 2.2]), 1.2, GOLD); q.line(u, v + 2, u + dir * 4, v + 2, GOLD); limb(q, c.slice(0, -3).map(([a, b]): Pt => [a, b - 2]), 1, lit(NAVY, 1.35))
})
/** His tail, with its woven cuff that shines blue at the tip. */
const brush = (p: Pixels, at: Pt[]) => before(p, q => {
  const c = curve(at, 7), n = c.length; tube(q, c, 5, FUR, 4.5)
  limb(q, c.slice(n - 7), 7, hex('#4f7f86'), 6); c.slice(n - 7).forEach(([x, y], i) => { q.rect(x - 2 + (i % 2) * 2, y - 2, 1, 4, hex('#b9d6c8')); q.rect(x - 2, y - 1 + (i % 2), 4, 1, hex('#274a58')) })
  const t = c[n - 1]; q.ellipse(t[0], t[1], 2.2, 2.2, hex('#6fe4ff')); q.rect(t[0] - 1, t[1] - 1, 1, 1, WHITE)
})

export const FOUNDATIONS = {
  // A horror with no head but seven bald beaked skulls on its chest, seven arms of bone ending in blue wrists and long dark fingers, and red coils to stand on.
  sireOfSevenDeaths: { w: 120, h: 106, body: 42, paint(whole, view, step) { lowered(whole, 9, p => {
    const d = sink(step), o = (i: number): Pt => [wave(step, i) * 1.6, wave(step, i + 1.3) * 2], j = (a: Pt, i: number, k = 1): Pt => [a[0] + o(i)[0] * k, a[1] + o(i)[1] * k + d]
    if (view === 'side') {
      coil(p, [[52, 66], [36, 64], [20, 74], [22, 89], [40, 91], [54, 88]], 14, MEAT, 9)
      coil(p, [[40, 86], [24, 92], [12, 90], [4 + wave(step) * 2, 84]], 8, lit(MEAT, 0.85), 2)
      reach(p, [64, 30 + d], j([78, 22], 0, 0.5), j([88, 12], 0), -0.9, 5, true); reach(p, [66, 38 + d], j([82, 40], 1, 0.5), j([95, 34], 1), -0.3, 5, true)
      reach(p, [50, 26 + d], j([48, 18], 5, 0.5), j([44, 11], 5), -2.2, 4, true)
      coil(p, [[56, 54 + d], [54, 68], [64, 80], [64, 92], [80, 92], [99, 85 + wave(step, 1)]], 15, hex('#8c2c3a'), 0.5)
      for (let i = 0; i < 6; i++) p.line(57 + i * 0.9 + (i > 2 ? 2 : 0), 64 + i * 4, 65 + i, 65 + i * 4, lit(VEIN, 0.9), 2)
      for (const [x, k] of [[44, 0], [49, 2]]) coil(p, [[x + 4, 48 + d], [x - 4, 56], [x - 2 + wave(step, k), 66], [x - 8 + wave(step, k) * 2, 72]], 4, DUSK, 1.5)
      before(p, q => { q.poly([[46, 24 + d], [66, 22 + d], [73, 36 + d], [68, 50 + d], [62, 62 + d], [50, 62 + d], [44, 42 + d]], (x, y) => ((x + y * 2) % 9 < 2 ? lit(MEAT, 0.6) : x < 52 ? lit(MEAT, 1.15) : MEAT)); for (let i = 0; i < 6; i++) { q.line(45 + i, 32 + i * 5 + d, 55 + i, 30 + i * 5 + d, BONE, 2); q.poly([[46 + i * 0.6, 30 + i * 5 + d], [46 + i * 0.6, 34 + i * 5 + d], [40 + i * 0.8, 29 + i * 5 + d]], BONE) } })
      before(p, q => { q.poly([[62, 46 + d], [72, 46 + d], [74, 58 + d], [69, 72 + d], [66, 60 + d], [61, 66 + d]], ball(BONE, 67, 56, 8, 16)) })
      reach(p, [60, 21 + d], j([63, 14], 2, 0.5), j([66, 9], 2), -1.2, 4)
      skull(p, 50, 21 + d, 4.5, 0.5); skull(p, 69, 24 + d, 4.5, 0.7); skull(p, 60, 19 + d, 5.5, 0.6); skull(p, 57, 33 + d, 4.5, 0.5); skull(p, 73, 36 + d, 4.5, 0.7); skull(p, 64, 31 + d, 5.5, 0.6); skull(p, 66, 43 + d, 4.5, 0.6)
      reach(p, [52, 42 + d], j([42, 54], 3, 0.5), j([36, 67], 3), 1.7); reach(p, [58, 44 + d], j([74, 56], 4, 0.5), j([88, 52], 4), 0.15); reach(p, [50, 32 + d], j([34, 36], 6, 0.5), j([24, 25], 6), -1.9)
      return
    }
    const back = view === 'back'
    turned(p, back, q => {
      const arms = () => {
        reach(q, [71, 31 + d], j([83, 27], 0, 0.5), j([92, 18], 0), -0.55); reach(q, [72, 38 + d], j([84, 38], 1, 0.5), j([96, 33], 1), -0.2); reach(q, [71, 45 + d], j([83, 50], 2, 0.5), j([96, 52], 2), 0.25)
        reach(q, [38, 34 + d], j([24, 47], 3, 0.5), j([17, 32], 3), -1.75); reach(q, [39, 42 + d], j([30, 56], 4, 0.5), j([22, 68], 4), 1.6)
      }
      const high = () => { reach(q, [48, 26 + d], j([43, 18], 5, 0.5), j([34, 12], 5), -2.85, 4); reach(q, [58, 24 + d], j([60, 17], 6, 0.5), j([58, 11], 6), -1.6, 4) }
      coil(q, [[58, 64], [74, 62], [90, 72], [93, 86], [78, 92], [62, 90]], 15, MEAT, 9)
      for (const [x, k] of [[40, 0], [46, 2]]) coil(q, [[x + 4, 48 + d], [x - 5, 56], [x - 1 + wave(step, k), 67], [x - 6 + wave(step, k) * 2, 76]], 4.5, DUSK, 1.5)
      coil(q, [[56, 56 + d], [52, 70], [58, 82], [46, 91], [30, 92], [16, 88 + wave(step, 1) * 1.5]], 17, hex('#8c2c3a'), 3)
      if (!back) { q.poly([[48, 62 + d], [54, 60 + d], [53, 72], [58, 82], [52, 86], [46, 74]], VEIN); q.poly([[48, 62 + d], [50, 62 + d], [48, 74], [54, 84], [51, 85], [45, 74]], lit(VEIN, 0.7)) }
      if (back) { high(); arms() }
      before(q, r => {
        r.poly([[38, 30 + d], [50, 22 + d], [62, 22 + d], [73, 30 + d], [73, 48 + d], [65, 64 + d], [48, 64 + d], [37, 46 + d]], (x, y) => ((x * 2 + y * 3) % 11 < 3 ? lit(MEAT, 0.6) : x < 47 ? lit(MEAT, 1.18) : x > 66 ? lit(MEAT, 0.8) : MEAT))
        for (let i = 0; i < 4; i++) { r.line(66, 50 + i * 3 + d, 71 - i, 48 + i * 3 + d, BONE, 2); r.line(40 + i * 1.5, 50 + i * 3 + d, 46, 52 + i * 3 + d, BONE, 2) }
      })
      for (const [x, y, u, v] of [[38, 29, 31, 21], [73, 30, 80, 20], [66, 25, 74, 17]]) before(q, r => r.poly([[x - 3, y + d], [x + 3, y + 2 + d], [u, v + d]], BONE))
      if (back) {
        for (const [x, y, r] of [[43, 26, 5], [68, 26, 5], [74, 34, 4.5], [37, 35, 4.5], [55, 22, 6.5]]) skull(q, x, y + d, r, 0, true)
        for (let i = 0; i < 7; i++) before(q, r => { const y = 32 + i * 5 + d, w = 9 - i * 0.6; r.poly([[56 - w, y - 2], [56, y], [56 + w, y - 2], [56 + 2, y + 4], [56 - 2, y + 4]], i % 2 ? BONE : lit(BONE, 0.88)) })
        return
      }
      high()
      before(q, r => { r.poly([[56, 46 + d], [70, 46 + d], [72, 56 + d], [66, 60 + d], [67, 68 + d], [61, 64 + d], [55, 80 + d], [54, 66 + d], [50, 60 + d]], ball(BONE, 61, 58, 11, 18)); r.line(64, 50 + d, 57, 72 + d, lit(BONE, 0.62)) })
      arms()
      for (const [x, y] of [[59, 48], [65, 50], [62, 56]]) q.line(x, y + d, x - 2, y + 7 + d, lit(BONE, 0.66))
      skull(q, 39, 38 + d, 4.5, -0.3); skull(q, 43, 24 + d, 4.5, -0.5); skull(q, 70, 31 + d, 4.5, 0.4); skull(q, 72, 43 + d, 4, 0.4); skull(q, 61, 34 + d, 5, 0.3); skull(q, 53, 25 + d, 6, 0.1); skull(q, 51, 41 + d, 6, 0.2)
    })
  }) } },

  // A tall blue merfolk with hair that stands up like a flame, a red shell for a crown and armor, and a long crimson bident held across her, with the arms of her octopus about her.
  kioraTheRisingTide: { w: 92, h: 80, body: 44, spark(p, _view, step) {
    for (const [x, y, k] of [[12, 40, 0], [80, 30, 1], [70, 20, 2], [22, 16, 3], [84, 52, 2], [30, 60, 1]]) { const v = y - ((step + k) % 4) * 3; p.rect(x, v, 2, 2, hex('#c9f1ff')); p.set(x, v, WHITE) }
  }, paint(p, view, step) {
    const s = legs(step), d = sink(step), foot = 77
    const web = (q: Pixels, a: Pt, b: Pt, out: number) => { for (let i = 0; i < 3; i++) { const t = i / 2.5, x = a[0] + (b[0] - a[0]) * t, y = a[1] + (b[1] - a[1]) * t; q.poly([[x, y - 2], [x + out * (7 - i), y + 3], [x, y + 4]], i % 2 ? hex('#3f97cc') : MANE) } }
    const arm = (q: Pixels, a: Pt, b: Pt, c: Pt, out: number, f = 1) => before(q, r => { web(r, b, c, out); tube(r, [a, b, c], 4.6, lit(SEA, f), 3.8); r.ellipse(c[0], c[1], 2.8, 2.6, lit(SEA, 1.15 * f)) })
    const flame = (q: Pixels, cx: number, base: number, lean: number, wide: number) => {
      const spikes: [number, number, number][] = [[-10, 13, 0], [10, 14, 1], [-7.5, 20, 2], [7.5, 21, 3], [-4, 25, 1], [4, 25.5, 0], [0, 27, 2]]
      spikes.forEach(([u, h, k], i) => { const x = cx + (u * wide) / 10, t = x + (u * 0.45 * wide) / 10 - lean + wave(step, k) * 1.3, f = [hex('#3f97cc'), hex('#3f97cc'), SEA, SEA, MANE, MANE, lit(MANE, 1.3)][i]; q.poly([[cx + (u * 0.55 * wide) / 10 - 4, base + 3], [x - 3.6, base - h * 0.4], [t, base - h + 2], [x + 3.6, base - h * 0.4], [cx + (u * 0.55 * wide) / 10 + 4, base + 3]], f) })
      for (const u of [-6, -2, 3, 7]) q.line(cx + u * 0.7, base, cx + u - lean * 0.7, base - 14, hex('#2f7fb8'))
    }
    const leg = (x: number, k: number, f: number) => { const y = foot - 15 + d; tube(p, [[x, y], [x + 0.5, y + 7], [x, foot - 2 - k]], 5, lit(SEA, f), 3.6); p.poly([[x - 4, foot + 1 - k], [x + 3.5, foot + 1 - k], [x + 1.5, foot - 3 - k], [x - 1.5, foot - 3 - k]], lit(SEA, f * 0.9)); p.poly([[x - 2.6, y + 6], [x + 3, y + 6], [x + 0.5, y + 11]], lit(SHELL, f)) }
    if (view === 'side') {
      const cx = 42
      sucker(p, [[12, 79], [18, 66], [10, 54], [12, 42 + wave(step)], [20, 38], [23 + wave(step), 44], [18, 46]], 8, 2.5)
      arm(p, [cx + 3, 44 + d], [cx + 9, 52 + d], [cx + 18, 46 + d], -0.3, 0.75)
      for (const [k, f] of [[-s, 0.7], [s, 1]]) { const y = foot - 15 + d, x = cx + k * 4; tube(p, [[cx, y], [cx + k * 2.5 + 1, y + 7], [x, foot - 2]], 5, lit(SEA, f), 3.6); p.poly([[x - 2, foot + 1], [x + 6, foot + 1], [x + 2, foot - 3], [x - 1, foot - 3]], lit(SEA, f * 0.9)); p.poly([[cx + k * 2.5 - 1.5, y + 5], [cx + k * 2.5 + 4, y + 5], [cx + k * 2.5 + 1, y + 11]], lit(SHELL, f)) }
      tube(p, [[cx + 0.5, 42 + d], [cx, 52 + d], [cx, 61 + d]], 10, SEA, 9)
      scales(p, cx - 5, 58 + d, 11, 2); scales(p, cx - 3, 42 + d, 9, 3, 0.4)
      p.rect(cx - 1, 36 + d, 4, 5, lit(SEA, 0.8))
      before(p, q => { flame(q, cx - 1, 27 + d, 5, 8.5); q.ellipse(cx, 30 + d, 7.5, 7.5, ball(SEA, cx, 30 + d, 9, 9)); q.rect(cx + 2, 27 + d, 6, 9, SEA); q.rect(cx + 8, 31 + d, 1, 2, SEA); q.poly([[cx - 1, 31 + d], [cx - 9, 27 + d], [cx - 7, 32 + d], [cx - 10, 35 + d], [cx - 1, 35 + d]], MANE); q.line(cx - 9, 28 + d, cx - 2, 32 + d, SHELL) })
      p.rect(cx + 5, 29 + d, 3, 2, WHITE); p.rect(cx + 6, 29 + d, 1, 2, INK); p.rect(cx + 4, 28 + d, 4, 1, hex('#1f5f96')); p.rect(cx + 6, 34 + d, 2, 1, hex('#2c5a90'))
      before(p, q => { q.poly([[cx - 1, 28 + d], [cx - 3, 21 + d], [cx - 1, 14 + d], [cx + 2, 19 + d], [cx + 5, 7 + d], [cx + 7, 17 + d], [cx + 10, 21 + d], [cx + 9, 28 + d], [cx + 5, 23 + d]], SHELL); q.ellipse(cx + 7.5, 21 + d, 1.8, 3.4, MANE); q.line(cx - 1, 20 + d, cx, 17 + d, lit(SHELL, 1.35)) })
      bident(p, [18, 68 + d], [57, 46 + d], [[65, 38 + d], [72, 34 + d], [87, 21 + d]], [[65, 45 + d], [73, 43 + d], [88, 35 + d]])
      arm(p, [cx - 1, 44 + d], [cx - 2, 54 + d], [cx + 8, 52 + d], -1)
      before(p, q => scales(q, cx - 5, 40 + d, 9, 2, 0.5))
      return
    }
    const back = view === 'back', cx = 46
    turned(p, back, q => {
      const tent = () => { sucker(q, [[82, 79], [74, 66], [82, 54], [82, 42 + wave(step)], [75, 37], [71 + wave(step), 43], [76, 46]], 8, 2.5); sucker(q, [[12, 79], [16, 71], [9, 63], [9, 56 + wave(step, 1)], [15, 53 + wave(step, 1)], [18, 57 + wave(step, 1)], [14, 60]], 6, 2) }
      const spear = () => bident(q, [78, 66 + d], [32, 49 + d], [[25, 40 + d], [18, 35 + d], [6, 21 + d]], [[24, 48 + d], [16, 44 + d], [5, 34 + d]])
      if (!back) tent(); else spear()
      const keep = p; p = q; leg(cx - 4, s > 0 ? 2 : 0, 1); leg(cx + 4, s < 0 ? 2 : 0, 0.85); p = keep
      const t = 41 + d
      q.poly([[cx - 9, t], [cx + 9, t], [cx + 6, t + 12], [cx + 8, t + 23], [cx - 8, t + 23], [cx - 6, t + 12]], ball(SEA, cx, t + 11, 11, 14))
      scales(q, cx - 8.5, t + 18, 17, 2, 1)
      if (back) { scales(q, cx - 7, t + 1, 14, 4, 1); q.line(cx, t + 13, cx, t + 17, lit(SEA, 0.7)) } else { scales(q, cx - 8, t + 2, 16, 3, 0.9); q.poly([[cx - 4, t + 11], [cx + 4, t + 11], [cx + 2, t + 18], [cx - 2, t + 18]], SHELL); q.rect(cx - 3, t + 13, 6, 1, lit(SHELL, 0.6)); q.rect(cx - 2, t + 16, 4, 1, lit(SHELL, 0.6)); q.poly([[cx - 3, t - 1], [cx + 3, t - 1], [cx, t + 4]], SHELL) }
      arm(q, [cx - 9, t + 3], [cx - 13, t + 12], [cx - 13 - s, t + 21], -1)
      if (back) arm(q, [cx + 9, t + 3], [cx + 15, t + 12], [cx + 11, t + 15], 1, 0.85)
      q.rect(cx - 2, t - 5, 4, 5, lit(SEA, 0.8))
      before(q, r => {
        flame(r, cx, 27 + d, 0, 10)
        for (const k of [-1, 1]) for (const [u, v] of [[14, 24], [14, 30], [12, 35]]) r.poly([[cx + k * 5, v + 1 + d], [cx + k * u, v - 1 + d], [cx + k * 6, v + 5 + d]], v === 30 ? SHELL : MANE)
        if (back) { r.ellipse(cx, 29 + d, 8.5, 9, SEA); for (let i = -3; i < 4; i++) r.line(cx + i * 2, 20 + d, cx + i * 1.7, 37 + d - Math.abs(i), i % 2 ? MANE : hex('#3f97cc'), 2); return }
        r.rect(cx - 7, 24 + d, 14, 10, SEA); r.poly([[cx - 7, 34 + d], [cx + 7, 34 + d], [cx + 3, 39 + d], [cx - 3, 39 + d]], SEA); r.rect(cx + 4, 27 + d, 3, 8, lit(SEA, 0.82)); r.rect(cx - 6, 31 + d, 2, 3, lit(SEA, 1.25))
      })
      if (!back) {
        for (const k of [-5, 2]) { q.rect(cx + k, 30 + d, 4, 2, WHITE); q.rect(cx + k + 1, 30 + d, 2, 2, hex('#14406e')) }
        q.line(cx - 6, 28 + d, cx - 2, 29 + d, hex('#1f5f96')); q.line(cx + 5, 28 + d, cx + 1, 29 + d, hex('#1f5f96')); q.rect(cx - 1, 33 + d, 2, 1, lit(SEA, 0.75)); q.rect(cx - 2, 36 + d, 4, 1, hex('#2c5a90'))
        before(q, r => { r.poly([[cx - 8, 28 + d], [cx - 9, 20 + d], [cx - 6, 14 + d], [cx - 4, 18 + d], [cx - 2, 16 + d], [cx, 7 + d], [cx + 2, 16 + d], [cx + 4, 18 + d], [cx + 6, 14 + d], [cx + 9, 20 + d], [cx + 8, 28 + d], [cx + 5, 23 + d], [cx, 28 + d], [cx - 5, 23 + d]], SHELL); r.line(cx - 7, 20 + d, cx - 6, 16 + d, lit(SHELL, 1.35)); r.rect(cx + 5, 19 + d, 3, 4, lit(SHELL, 0.75)); r.ellipse(cx, 21 + d, 3, 4, hex('#3f97cc')); r.ellipse(cx - 0.5, 20.5 + d, 1.8, 2.5, MANE) })
      }
      for (const k of [-1, 1]) before(q, r => scales(r, cx + k * 10 - 4.5, t - 2, 9, 3, 0.5))
      if (!back) { spear(); arm(q, [cx + 10, t + 6], [cx + 15, t + 15], [cx + 5, t + 12], 1, 0.95) } else tent()
    })
  } },

  // A vampire in blue plate aloft in the dusk: red hair and a black cloak streaming one way, an axe held out, and a tall shield with a weeping bronze face.
  bloodthirstyConqueror: { w: 104, h: 82, body: 43, flies: true, paint(p, view, step) {
    const d = sink(step), w = (i: number) => wave(step, i) * 2
    const locks = (q: Pixels, x: number, y: number, far = 1) => { for (const [u, v, k, f] of [[-26, 3, 0, 0.76], [-22, 11, 2, 0.85], [-30, -4, 1, 1], [-15, 8, 1, 1.12], [-23, -9, 3, 1.15]]) limb(q, curve([[x, y + 1], [x + u * 0.35, y + v * 0.45 - 1 + w(k) * 0.3], [x + u * 0.7 * far, y + v * 0.8 + 2.5 + w(k) * 0.6], [x + u * far, y + v - 1 + w(k)]], 5), 6.5, lit(ROSSO, f), 1) }
    const cloak = (q: Pixels, a: Pt, b: Pt, inside: boolean) => before(q, r => {
      const rim: Pt[] = [b, a, ...curve([[a[0] - 10, a[1] + 14], [20, 48], [9, 38 + w(0)], [5, 22 + w(0)]], 4), ...curve([[5, 22 + w(0)], [3, 42 + w(0)], [14, 55]], 4), [26, 56 + w(1)], [20, 64 + w(1)], [17, 73 + w(1)], [32, 64], [36, 66 + w(2)], [37, 77 + w(2)], [47, 66], [b[0] + 2, 62], [b[0] + 4, 74 + w(3)], [b[0] + 7, 54]]
      r.poly(rim, (x, y) => { if (x < 22 && y < 55) return CAPE; const t = (x - b[0]) / (y - 18 || 1), k = Math.floor((t + 9) * 5) % 3; return k === 0 ? lit(CAPE, 0.68) : k === 1 ? CAPE : lit(CAPE, 1.14) })
      if (inside) r.line(5, 24 + w(0), 9, 40 + w(0), lit(CAPE, 1.4))
    })
    const sash = (q: Pixels, x: number, y: number, dir: number) => before(q, r => { const c = curve([[x, y], [x + dir * 12, y - 12 + w(1)], [x + dir * 20, y - 8 + w(2)], [x + dir * 17, y + 2 + w(2)], [x + dir * 7, y + 8 + w(3)]], 6); limb(r, c, 4, SASH, 1.4); limb(r, c.map(([a, b]): Pt => [a + 1, b + 1]), 1, lit(SASH, 0.68)) })
    const shield = (q: Pixels, x: number, y: number, back: boolean) => before(q, r => {
      const out: Pt[] = [[x - 11, y - 12], [x - 7, y - 25], [x - 3, y - 18], [x + 3, y - 19], [x + 9, y - 27], [x + 12, y - 12], [x + 13, y + 5], [x + 9, y + 16], [x + 5, y + 20], [x + 3, y + 28], [x, y + 22], [x - 5, y + 21], [x - 7, y + 12], [x - 12, y + 4]]
      r.poly(out, back ? lit(COPPER, 0.62) : (a, b) => (a < x - 6 || b < y - 20 ? lit(COPPER, 1.18) : a > x + 7 ? lit(COPPER, 0.74) : COPPER))
      r.poly(out.map(([a, b]): Pt => [x + (a - x) * 0.66, y + (b - y) * 0.8]), back ? hex('#3a3038') : lit(PLATE, 0.72))
      if (back) { r.rect(x - 7, y - 3, 14, 2, SASH); return }
      r.line(x - 8, y + 4, x, y + 16, SASH); r.line(x + 8, y + 4, x + 1, y + 16, SASH); r.line(x, y + 12, x, y + 22, COPPER, 1)
      r.ellipse(x, y - 4, 7.5, 9.5, ball(hex('#d2904e'), x, y - 4, 8, 11)); r.poly([[x - 5, y + 2], [x + 5, y + 2], [x + 2, y + 9], [x - 2, y + 9]], hex('#b87640'))
      r.line(x - 6, y - 6, x - 2, y - 8, hex('#6a3a22'), 1); r.line(x + 5, y - 6, x + 1, y - 8, hex('#6a3a22'), 1)
      for (const k of [-5, 2]) { r.rect(x + k, y - 5, 3, 2, hex('#ff3524')); r.rect(x + k + 1, y - 3, 1, 4, hex('#7e4526')) }
      r.rect(x - 1, y - 6, 2, 6, hex('#eeb878')); r.rect(x - 2, y, 4, 1, hex('#7e4526')); r.poly([[x - 4, y + 6], [x - 2, y + 2.5], [x + 2, y + 2.5], [x + 4, y + 6]], hex('#4a2418')); r.rect(x - 1, y + 3, 2, 1, hex('#f0d8b0'))
    })
    if (view === 'side') {
      const x = 56, y = 24 + d
      cloak(p, [x - 7, y + 6], [x + 1, y + 6], true)
      before(p, q => { tube(q, [[x + 2, y + 12], [x + 12, y + 16], [x + 19, y + 14]], 5, lit(PLATE, 0.75)) })
      greave(p, [x + 1, y + 27], [x + 10, y + 33 + w(1) * 0.5], [x + 7 + w(1) * 0.5, y + 43], 0.72); greave(p, [x - 2, y + 27], [x + 2, y + 37 - w(1) * 0.5], [x - 4 - w(1) * 0.5, y + 49])
      before(p, q => { tube(q, [[x, y + 10], [x - 1, y + 18], [x - 1, y + 26]], 12, PLATE, 10); q.rect(x - 7, y + 22, 12, 2, SASH); for (let i = 0; i < 3; i++) q.line(x - 4, y + 11 + i * 4, x + 6, y + 9 + i * 4, COPPER) })
      sash(p, x - 6, y + 24, -1)
      before(p, q => { locks(q, x - 2, y - 7, 0.84); q.rect(x - 4, y - 7, 9, 10, PALE); q.rect(x + 5, y - 2, 1, 2, PALE); q.rect(x - 1, y + 2, 6, 2, lit(PALE, 0.85)); q.ellipse(x - 1, y - 8, 6.5, 3.8, ROSSO); q.rect(x - 6, y - 7, 5, 11, ROSSO); q.rect(x - 3, y - 5, 2, 7, lit(ROSSO, 0.8)) })
      p.rect(x + 1, y - 4, 4, 1, hex('#8a3018')); p.rect(x + 3, y - 3, 1, 2, INK); p.rect(x + 2, y + 1, 3, 1, hex('#5a2a34')); p.rect(x + 3, y + 2, 1, 1, WHITE)
      before(p, q => q.poly([[x - 7, y + 4], [x + 5, y + 4], [x + 3, y + 9], [x - 8, y + 9]], hex('#232838')))
      before(p, q => {
        const u = x + 22, v = y + 15
        q.poly([[u - 2, v - 24], [u + 3, v - 16], [u + 4, v + 2], [u + 2, v + 14], [u - 2, v + 27], [u - 3, v + 10], [u - 3, v - 12]], (a) => (a < u ? lit(PLATE, 0.72) : COPPER))
        q.poly([[u + 2, v - 12], [u + 7, v - 9], [u + 8, v - 5], [u + 11, v - 2], [u + 8, v], [u + 9, v + 4], [u + 5, v + 8], [u + 2, v + 7]], ball(hex('#d2904e'), u + 5, v - 2, 6, 10)); q.rect(u + 5, v - 6, 3, 2, hex('#ff3524')); q.rect(u + 5, v - 4, 1, 4, hex('#7e4526')); q.rect(u + 6, v + 2, 3, 2, hex('#4a2418'))
      })
      axe(p, [x - 19, y + 11 + w(2) * 0.4], -1.15, true)
      before(p, q => { tube(q, [[x - 2, y + 10], [x - 11, y + 14], [x - 19, y + 11 + w(2) * 0.4]], 6, PLATE, 5); q.ellipse(x - 2, y + 10, 5, 4.5, ball(PLATE, x - 2, y + 10, 5, 5)); q.rect(x - 6, y + 13, 8, 1, COPPER); q.ellipse(x - 19, y + 11 + w(2) * 0.4, 3, 3, lit(PLATE, 0.8)) })
      return
    }
    const back = view === 'back', x = 58, y = 24 + d
    turned(p, back, q => {
      const hand: Pt = [x - 24, y + 13 + w(2) * 0.4]
      const arm = () => { axe(q, hand, -1.05, true); before(q, r => { tube(r, [[x - 7, y + 11], [x - 15, y + 15], hand], 6, PLATE, 5); r.ellipse(x - 8, y + 11, 5.5, 4.5, ball(PLATE, x - 8, y + 11, 6, 5)); r.rect(x - 12, y + 14, 8, 1, COPPER); r.rect(x - 18, y + 12, 1, 5, COPPER); r.ellipse(hand[0], hand[1], 3, 3, lit(PLATE, 0.8)) }) }
      if (back) { sash(q, x + 8, y + 25, 1); shield(q, x + 21, y + 17, true); arm() }
      if (!back) { cloak(q, [x - 9, y + 6], [x + 9, y + 6], true); sash(q, x + 20, y + 23, 1) }
      greave(q, [x - 4, y + 27], [x - 9, y + 36 - w(1) * 0.5], [x - 6 + w(1) * 0.4, y + 45]); greave(q, [x + 4, y + 27], [x + 4, y + 38 + w(1) * 0.5], [x + 1 - w(1) * 0.4, y + 49], 0.85)
      if (back) {
        cloak(q, [x - 9, y + 5], [x + 9, y + 5], false)
      } else {
        before(q, r => {
          r.poly([[x - 9, y + 7], [x + 9, y + 7], [x + 6, y + 21], [x + 8, y + 30], [x, y + 34], [x - 8, y + 30], [x - 6, y + 21]], ball(PLATE, x, y + 18, 12, 15))
          r.line(x - 7, y + 12, x, y + 16, COPPER); r.line(x + 7, y + 12, x, y + 16, COPPER); r.rect(x - 0.5, y + 15, 1, 6, COPPER); r.rect(x - 7, y + 21, 14, 3, SASH); r.line(x - 2, y + 23, x - 6, y + 32, SASH, 2); for (let i = 0; i < 5; i++) r.rect(x - 5 + i * 2 + (i % 2), y + 27 + (i % 2), 1, 1, lit(PLATE, 1.5))
        })
      }
      if (!back) arm()
      before(q, r => {
        locks(r, x - 3, y - 8)
        if (back) { r.ellipse(x, y - 5, 8, 8, ROSSO); for (let i = -3; i < 4; i++) r.line(x + i * 2, y - 11 + Math.abs(i), x + i * 2 - 4, y + 5, lit(ROSSO, i % 2 ? 0.78 : 1.15), 1); return }
        r.rect(x - 5, y - 9, 11, 11, PALE); r.rect(x - 3, y + 2, 7, 2, PALE); r.rect(x + 3, y - 6, 3, 8, lit(PALE, 0.8))
        r.ellipse(x, y - 11, 7, 3.6, ROSSO); r.poly([[x - 8, y - 11], [x - 4, y - 9], [x - 4, y - 2], [x - 6, y + 6], [x - 8, y + 1]], ROSSO); r.poly([[x + 4, y - 10], [x + 7, y - 10], [x + 7, y - 3], [x + 5.5, y + 1]], lit(ROSSO, 0.85)); r.line(x - 5, y - 12, x + 2, y - 13, lit(ROSSO, 1.3)); r.poly([[x - 4, y - 9], [x + 1, y - 9], [x - 3, y - 5]], ROSSO); r.poly([[x + 2, y - 9], [x + 6, y - 9], [x + 5, y - 6]], lit(ROSSO, 0.85))
      })
      if (back) return
      q.line(x - 4, y - 5, x - 1, y - 4, hex('#7a2812')); q.line(x + 4, y - 5, x + 1, y - 4, hex('#7a2812')); for (const k of [-3, 2]) { q.rect(x + k, y - 3, 2, 2, hex('#f6ead2')); q.rect(x + k + (k < 0 ? 1 : 0), y - 3, 1, 2, INK) }
      q.rect(x, y - 2, 1, 2, lit(PALE, 0.72)); q.rect(x - 2, y + 1, 5, 1, hex('#5a2a34')); q.rect(x - 2, y + 2, 1, 1, WHITE); q.rect(x + 2, y + 2, 1, 1, WHITE)
      before(q, r => { r.poly([[x - 10, y + 6], [x - 4, y + 4], [x + 5, y + 4], [x + 10, y + 6], [x + 4, y + 10], [x - 4, y + 10]], hex('#232838')); r.rect(x - 5, y + 7, 3, 3, GOLD) })
      shield(q, x + 21, y + 17, false)
    })
  } },

  // A dragon like a burning coal with two roaring heads, one reared up and looking back and one thrust out low, under wings of fire.
  twinflameTyrant: { w: 128, h: 96, body: 42, flies: true, glow: 0.18, spark(p, _view, step) {
    for (let i = 0; i < 14; i++) { const x = (i * 37 + 11) % 120 + 4, y = 92 - ((i * 23 + step * 7) % 34); p.rect(x, y, i % 3 ? 1 : 2, i % 3 ? 1 : 2, i % 2 ? HOT : hex('#ff6a24')) }
  }, paint(p, view, step) {
    const d = sink(step), f = [0, -5, -1, 4][step], r = wave(step)
    const bolt = (q: Pixels, at: Pt[]) => at.forEach((a, i) => { if (i) { q.line(...at[i - 1], ...a, hex('#c9a2ff'), 3); q.line(at[i - 1][0] + 1, at[i - 1][1], a[0] + 1, a[1], WHITE) } })
    if (view === 'side') {
      sail(p, [62, 46 + d], [60, 28 + f], [50, 11 + f], [[26, 9 + f], [20, 26 + f], [30, 44 + f * 0.6]], [52, 54], 0.62)
      if (step % 2) bolt(p, [[60, 4], [56, 12], [64, 16], [60, 30]])
      before(p, q => { const c = curve([[36, 58 + d], [22, 62], [12, 74 + r], [3, 68 + r * 2]], 7); tube(q, c, 12, LAVA, 2); c.forEach(([x, y], i) => { if (i % 3 === 0 && i < 18) q.poly([[x - 3, y - 3], [x - 2, y - 9], [x + 3, y - 3]], SCALE) }); q.poly([[6, 70 + r * 2], [2, 62 + r * 2], [9, 66 + r * 2]], SCALE) })
      talon(p, [46, 64 + d], [54, 76 - r], [49, 86 - r], 1, 0.66); talon(p, [68, 60 + d], [80, 66 + r], [88, 74 + r], 1, 0.66)
      before(p, q => { q.ellipse(53, 56 + d, 23, 13, ball(LAVA, 53, 56 + d, 23, 13)); q.ellipse(58, 62 + d, 15, 6, hex('#e8742a')); q.ellipse(58, 62 + d, 13, 3, HOT); for (let i = 0; i < 7; i++) q.line(46 + i * 4, 57 + d, 44 + i * 4, 68 + d, lit(LAVA, 0.66)); for (let i = 0; i < 9; i++) q.poly([[32 + i * 4.6, 50 + d - Math.sin((i + 1) / 3.2) * 5], [33 + i * 4.6, 42 + d - Math.sin((i + 1) / 3.2) * 5], [39 + i * 4.6, 50 + d - Math.sin((i + 1) / 3.2) * 4], [36 + i * 4.6, 56 + d]], SCALE) })
      neck(p, [[68, 52 + d], [82, 48 + d], [92, 46 + d + r]], false); roar(p, 95, 46 + d + r, 0.45, false, step % 2 ? 3 : 1)
      neck(p, [[66, 50 + d], [75, 40 + d], [74, 28 + d], [78, 19 + d - r]], false); roar(p, 82, 19 + d - r, -0.2, false, step % 2 ? 1 : 3)
      talon(p, [38, 64 + d], [44, 77 + r], [37, 87 + r], 1); talon(p, [62, 62 + d], [72, 72 - r], [80, 80 - r], 1)
      sail(p, [56, 48 + d], [46, 30 + f], [28, 15 + f], [[6, 20 + f * 1.3], [4, 38 + f], [18, 54 + f * 0.6]], [42, 58], 1)
      return
    }
    const back = view === 'back', x = 62
    turned(p, back, q => {
      const wings = () => {
        sail(q, [x - 8, 46 + d], [x - 22, 36 + f * 0.5], [x - 32, 17 + f], [[5, 11 + f * 1.3], [3, 36 + f], [10, 60 + f * 0.6]], [x - 12, 66], 1)
        sail(q, [x + 8, 46 + d], [x + 22, 32 + f * 0.5], [x + 36, 16 + f], [[123, 11 + f * 1.3], [125, 34 + f], [116, 58 + f * 0.6]], [x + 12, 66], 0.84)
      }
      const tail = () => before(q, z => { const c = curve([[x + 2, 68 + d], [x + 18, 80], [x + 34, 84 + r], [x + 48, 76 + r * 2]], 7); tube(z, c, 11, LAVA, 2); c.forEach(([a, b], i) => { if (i % 3 === 1) z.poly([[a - 3, b - 2], [a + 1, b - 8], [a + 3, b - 2]], SCALE) }) })
      const heads = () => {
        neck(q, [[x + 5, 50 + d], [x + 16, 44 + d], [x + 27, 47 + d + r]], false); roar(q, x + 30, 48 + d + r, 0.5, false, step % 2 ? 3 : 1)
        neck(q, [[x - 1, 50 + d], [x + 5, 39 + d], [x + 4, 28 + d], [x - 2, 21 + d - r]], true); roar(q, x - 5, 20 + d - r, -0.12, true, step % 2 ? 1 : 3)
      }
      bolt(q, step % 2 ? [[84, 3], [79, 11], [87, 15], [81, 28]] : [[18, 66], [12, 74], [20, 78], [14, 90]])
      wings(); if (back) heads(); else tail()
      talon(q, [x - 9, 68 + d], [x - 15, 77 + r], [x - 13, 87 + r], -0.4, back ? 0.8 : 0.85); talon(q, [x + 9, 68 + d], [x + 15, 77 - r], [x + 12, 87 - r], 0.4, 0.75)
      before(q, z => {
        z.ellipse(x, 58 + d, 15, 18, ball(back ? SCALE : LAVA, x, 58 + d, 15, 18))
        if (back) { for (let i = 0; i < 5; i++) for (let k = -2; k < 3; k++) { const a = x + k * 5 + (i % 2) * 2, b = 46 + i * 6 + d; if (Math.abs(a - x) < 12) z.poly([[a - 2.5, b], [a + 2.5, b], [a, b + 5]], k % 2 ? lit(SCALE, 1.3) : lit(LAVA, 0.8)) } return }
        for (let i = 0; i < 6; i++) { const b = 47 + i * 4.6 + d, c = 8 - Math.abs(i - 2.5) * 1.1; z.poly([[x - c, b], [x + c, b], [x + c * 0.8, b + 3], [x, b + 5], [x - c * 0.8, b + 3]], hex('#e8742a')); z.poly([[x - c * 0.5, b + 0.5], [x + c * 0.5, b + 0.5], [x, b + 4]], HOT); z.line(x - c, b + 2, x, b + 5, lit(LAVA, 0.7)); z.line(x + c, b + 2, x, b + 5, lit(LAVA, 0.7)) }; for (const k of [-1, 1]) for (let i = 0; i < 5; i++) z.poly([[x + k * 10, 46 + i * 5 + d], [x + k * 14, 48 + i * 5 + d], [x + k * 10, 50 + i * 5 + d]], SCALE)
      })
      if (back) { tail(); return }
      heads()
      talon(q, [x - 11, 54 + d], [x - 22, 60 - r], [x - 24, 69 - r], -0.6); talon(q, [x + 11, 58 + d], [x + 19, 67 + r], [x + 23, 74 + r], 0.6, 0.85)
    })
  } },

  // A small orange fox of a beast, nearly all head: great green eyes, a white tuft and white cheeks, arms folded, a navy scarf blown out behind and a shining cuff on his tail.
  lootExuberantExplorer: { w: 74, h: 62, body: 54, paint(p, view, step) {
    const s = legs(step), d = sink(step), foot = 59
    const ear = (q: Pixels, at: (u: number, v: number) => Pt, ring: boolean, back: boolean) => before(q, r => {
      r.poly([at(-7, 2), at(-6, -8), at(0, -17), at(6, -8), at(7, 2)], back ? lit(FUR, 0.86) : FUR); if (!back) r.poly([at(-4, 1), at(-3.5, -7), at(0, -13), at(4, -7), at(5, 1)], hex('#f0c9b4')); if (!back) r.poly([at(-4, 1), at(-3.5, -7), at(0, -4), at(1, 1)], CREAM)
      if (ring) { const e = at(5.5, -8); r.rect(e[0] - 2, e[1] - 1, 4, 4, GOLD); r.rect(e[0] - 1, e[1], 1, 2, hex('#8a5a20')) }
    })
    const nub = (q: Pixels, x: number, y: number, k: number) => before(q, r => r.poly([[x - 2.5, y + 4], [x + k * 2, y - 4], [x + 3, y + 4]], hex('#3a3444')))
    const tuft = (q: Pixels, x: number, y: number, k: number) => before(q, r => { for (const [u, v, a] of [[-5, -2, 0], [7, -3, 1], [-1, -6, 2], [4, -7, 1]]) r.poly([[x - 3, y + 6], [x + k * u + wave(step, a) * 0.7, y + v], [x + 4, y + 5]], a === 0 ? lit(CREAM, 0.86) : a === 1 ? WHITE : CREAM) })
    const shoe = (x: number, k: number, f: number, dir: number) => { p.rect(x - 3, foot - 8, 6, 8 - k, lit(FUR, f)); p.ellipse(x + dir, foot - 1 - k, 4.5, 2.6, lit(FUR, f * 1.08)); p.rect(x + dir - 2, foot - k, 1, 1, lit(FUR, 0.5)); p.rect(x + dir + 1, foot - k, 1, 1, lit(FUR, 0.5)); p.rect(x - 3, foot - 6, 6, 1, SLATE) }
    if (view === 'side') {
      const x = 42, y = 24 + d
      brush(p, [[x - 6, 52 + d], [x - 14, 56], [x - 23, 56], [x - 32 + wave(step), 54 + wave(step)], [x - 32 + wave(step), 47 + wave(step)], [x - 25, 47 + wave(step)]])
      streamer(p, x - 5, 39 + d, -1, step)
      shoe(x + 1 - s * 4, 0, 0.72, 2); shoe(x - 1 + s * 4, 0, 1, 2)
      before(p, q => { q.ellipse(x, 47 + d, 8.5, 9.5, ball(FUR, x, 47 + d, 9, 10)); q.ellipse(x + 4.5, 48 + d, 4.5, 7.5, CREAM); q.line(x + 5, 45 + d, x + 7, 49 + d, SLATE, 2); q.rect(x - 7, 46 + d, 4, 1, SLATE); q.rect(x - 7, 49 + d, 5, 1, SLATE) })
      before(p, q => { q.ellipse(x, 24 + d, 17, 13.5, ball(FUR, x, y, 18, 15)); q.poly([[x - 9, y + 2], [x - 18, y + 7], [x - 10, y + 10]], FUR); q.ellipse(x + 15, y + 4, 6, 5.5, FUR); q.ellipse(x + 11, y + 7.5, 9.5, 5.5, CREAM); q.poly([[x - 7, y + 9], [x - 2, y + 3], [x + 12, y + 2], [x + 12, y + 12], [x + 1, y + 13]], CREAM); q.rect(x + 20, y + 2, 2, 2, hex('#7a3424')); q.line(x + 20, y + 8, x + 12, y + 8, hex('#8a5640')); q.rect(x + 11, y + 7, 1, 1, hex('#8a5640')); q.rect(x + 9, y - 8, 3, 1, SLATE); q.rect(x - 8, y, 4, 1, SLATE) })
      before(p, q => { q.ellipse(x + 9, y, 4.5, 5.5, hex('#3a2a2c')); q.ellipse(x + 9.5, y, 3.6, 4.6, hex('#7fae3c')); q.rect(x + 9, y - 2, 3, 5, INK); q.rect(x + 8, y - 3, 2, 2, WHITE) })
      tuft(p, x + 5, y - 13, -1); nub(p, x + 13, y - 11, 1); nub(p, x - 1, y - 14, -0.6)
      ear(p, placed(x - 7, y - 7, -0.42 + wave(step) * 0.05), true, false)
      before(p, q => { q.poly([[x - 9, 37 + d], [x + 11, 38 + d], [x + 15, 36 + d], [x + 9, 43 + d], [x - 7, 42 + d]], NAVY); q.line(x - 9, 37 + d, x + 11, 38 + d, GOLD) })
      before(p, q => { limb(q, [[x - 3, 44 + d], [x + 1, 49 + d], [x + 9, 46 + d]], 5, FUR); q.ellipse(x + 10, 46 + d, 3, 2.6, lit(FUR, 1.15)); q.rect(x - 2, 46 + d, 4, 1, NAVY); q.rect(x + 3, 46 + d, 1, 4, NAVY) })
      return
    }
    const back = view === 'back', x = 34, y = 24 + d
    turned(p, back, q => {
      const tail = () => brush(q, [[x + 5, 53 + d], [x + 14, 56], [x + 23, 56], [x + 32 + wave(step), 54 + wave(step)], [x + 32 + wave(step), 47 + wave(step)], [x + 25, 47 + wave(step)]])
      if (!back) { tail(); streamer(q, x + 7, 39 + d, 1, step) }
      const keep = p; p = q; shoe(x - 5, s > 0 ? 2 : 0, 1, -0.5); shoe(x + 5, s < 0 ? 2 : 0, 0.84, 0.5); p = keep
      before(q, r => {
        r.ellipse(x, 47 + d, 10, 9.5, ball(FUR, x, 47 + d, 10, 10))
        if (back) { r.rect(x - 4, 47 + d, 8, 1, SLATE); r.rect(x - 5, 50 + d, 10, 1, SLATE); return }
        r.ellipse(x, 49 + d, 6.8, 7, CREAM); r.line(x - 4, 52 + d, x - 1, 54 + d, SLATE, 2); r.line(x + 4, 51 + d, x + 2, 54 + d, SLATE, 1)
      })
      ear(q, placed(x - 14, y - 6, -0.72 - wave(step) * 0.05, false), false, back); ear(q, placed(x + 14, y - 6, 0.72 + wave(step) * 0.05), true, back)
      before(q, r => {
        r.ellipse(x, y, 20, 13.5, ball(FUR, x, y, 21, 15)); for (const k of [-1, 1]) r.poly([[x + k * 15, y + 1], [x + k * 22, y + 7], [x + k * 13, y + 10]], k < 0 ? FUR : lit(FUR, 0.72))
        if (back) { r.poly([[x - 5, y - 13], [x + 5, y - 13], [x + 2, y + 1], [x, y + 8], [x - 2, y + 1]], CREAM); return }
        r.ellipse(x - 8, y + 7.5, 10, 5.5, CREAM); r.ellipse(x + 8, y + 7.5, 10, 5.5, mix(CREAM, FUR, 0.12)); r.rect(x - 7, y + 7, 14, 6, CREAM); r.poly([[x - 4, y - 6], [x + 4, y - 6], [x + 3, y + 5], [x - 3, y + 5]], FUR); r.rect(x - 2, y + 4, 4, 2, hex('#7a3424'))
        for (const k of [-1, 1]) { r.line(x, y + 9, x + k * 3, y + 9, hex('#8a5640')); r.line(x + k * 4, y + 8, x + k * 6, y + 7, hex('#8a5640')) }; r.rect(x - 2, y - 5, 1, 4, SLATE); r.rect(x + 2, y - 5, 1, 4, SLATE); r.rect(x - 13, y - 8, 4, 1, SLATE); r.rect(x + 10, y - 8, 4, 1, SLATE)
      })
      if (!back) for (const k of [-1, 1]) before(q, r => { const u = x + k * 9.5; r.ellipse(u, y, 5.2, 5.8, hex('#3a2a2c')); r.ellipse(u, y + 0.3, 4.3, 4.9, hex('#7fae3c')); r.ellipse(u, y + 2.5, 3, 2, hex('#b4d65a')); r.ellipse(u, y, 2.4, 3.2, INK); r.rect(u - 3, y - 3, 2, 2, WHITE) })
      nub(q, x - 8, y - 13, -0.7); nub(q, x + 9, y - 13, 0.7); tuft(q, x, y - 14, 1)
      before(q, r => { r.poly([[x - 12, 35 + d], [x - 6, 38 + d], [x + 6, 38 + d], [x + 12, 35 + d], [x + 9, 42 + d], [x, 44 + d], [x - 9, 42 + d]], NAVY); r.line(x - 11, 36 + d, x - 6, 38 + d, GOLD); r.rect(x - 6, 38 + d, 12, 1, GOLD); r.line(x + 6, 38 + d, x + 11, 36 + d, GOLD) })
      if (back) { streamer(q, x + 4, 41 + d, 1, step); for (const k of [-1, 1]) before(q, r => limb(r, [[x + k * 8, 43 + d], [x + k * 11, 48 + d]], 4.5, FUR)); tail(); return }
      before(q, r => { limb(r, [[x + 9, 43 + d], [x + 10, 48 + d], [x - 3, 48 + d]], 5, lit(FUR, 0.86)) })
      before(q, r => { limb(r, [[x - 9, 43 + d], [x - 10, 48 + d], [x + 4, 46 + d]], 5, FUR); r.ellipse(x + 5, 46 + d, 3, 2.6, lit(FUR, 1.15)); r.rect(x - 12, 45 + d, 4, 1, NAVY); r.rect(x - 6, 45 + d, 1, 4, NAVY); r.rect(x - 2, 44 + d, 1, 4, NAVY) })
    })
  } },
} satisfies Record<string, Beast>
