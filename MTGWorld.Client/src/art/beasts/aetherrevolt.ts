import { type Fill, hex, lit, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, INK, legs, sink, slab, WHITE } from './tools.ts'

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
/** A smooth way through the points, in small steps. */
const curve = (at: Pt[], fine = 14): Pt[] => {
  const out: Pt[] = []
  for (let i = 0; i + 1 < at.length; i++) {
    const a = at[Math.max(0, i - 1)], b = at[i], c = at[i + 1], d = at[Math.min(at.length - 1, i + 2)]
    for (let k = 0; k < fine; k++) { const t = k / fine, f = (j: 0 | 1) => 0.5 * (2 * b[j] + (c[j] - a[j]) * t + (2 * a[j] - 5 * b[j] + 4 * c[j] - d[j]) * t * t + (3 * b[j] - a[j] - 3 * c[j] + d[j]) * t * t * t); out.push([f(0), f(1)]) }
  }
  out.push(at[at.length - 1]); return out
}
/** Something long that bends, from one thickness to another. */
const rope = (p: Pixels, at: Pt[], wide: number, f: Fill, end = wide) => { const c = curve(at); c.forEach(([x, y], i) => { const r = (wide + ((end - wide) * i) / c.length) / 2; p.ellipse(x, y, r, r, f) }) }

const BRONZE = hex('#b8863c'), UMBRA = hex('#5a3a1c'), SHEEN = hex('#f6d58e'), PIT = hex('#1e1620'), GLASS = hex('#2f8cbc')
/** Polished bronze on something round: four tones and a glint. */
const bronze = (cx: number, cy: number, rx: number, ry: number, k = 1): Fill => (x, y) => { const t = ((x + 0.5 - cx) / rx) * 0.55 + ((y + 0.5 - cy) / ry) * 0.8; return lit(t < -0.72 ? SHEEN : t < -0.3 ? hex('#dcae5c') : t < 0.28 ? BRONZE : t < 0.68 ? hex('#8a5f2a') : UMBRA, k) }

/** The skin of the constrictor, by how far across it one is (-1 its back, 1 its belly) and how far along. */
const scales = (u: number, s: number, belly: boolean): RGB => {
  if (u < -0.72) return hex('#ffa070')
  if (u < -0.12) return s % 11 < 1.6 ? hex('#a83a34') : u < -0.45 ? hex('#ea6244') : hex('#cc4638')
  if (u < 0.06) return hex('#7a62e0')
  if (belly) return s % 5 < 1.3 ? hex('#4c4524') : u > 0.7 ? hex('#5f5630') : hex('#8b8048')
  const q = Math.sin(s * 0.62) * 0.3 + 0.48 + Math.sin(s * 1.24) * 0.1
  return Math.abs(u - q) < 0.17 ? hex('#a044c4') : u > 0.8 ? hex('#221640') : hex('#38225e')
}
/** A length of snake. `turn` is the side its back is on: 1 to the left of the way it goes, -1 to the right, 0 always uppermost. */
const snake = (p: Pixels, at: Pt[], wide: number, end: number, turn: number, belly = false, slip = 0) => {
  const c = curve(at, 18), run = [0]; for (let i = 1; i < c.length; i++) run.push(run[i - 1] + Math.hypot(c[i][0] - c[i - 1][0], c[i][1] - c[i - 1][1]))
  for (let y = 0; y < p.h; y++) for (let x = 0; x < p.w; x++) {
    let best = 9, u = 0, s = 0
    for (let i = 0; i < c.length; i++) {
      const dx = x + 0.5 - c[i][0], dy = y + 0.5 - c[i][1], r = (wide + ((end - wide) * i) / c.length) / 2, d = Math.hypot(dx, dy) / r
      if (d > 1 || d >= best) continue
      const a = c[Math.max(0, i - 1)], b = c[Math.min(c.length - 1, i + 1)], n = Math.hypot(b[0] - a[0], b[1] - a[1]) || 1, side = ((b[0] - a[0]) * dy - (b[1] - a[1]) * dx) / n / r
      best = d; u = turn ? side * turn : b[0] >= a[0] ? side : -side; s = run[i]
    }
    if (best <= 1) p.set(x, y, scales(u, s + slip + 40, belly))
  }
}

const EMBERLESS = hex('#8494a4'), DIM = hex('#566474'), ETHER = hex('#35c8f4'), PALE = hex('#c8f6ff')
/** Gray skin like cooled ash, with cracks, and here and there the blue light beneath. */
const ash = (k = 1, blue = true) => (x: number, y: number): RGB => { const n = (Math.round(x) * 7 + Math.round(y) * 13 + (Math.round(x * 0.5) * Math.round(y * 0.34)) % 5) % 23; return blue && n === 3 ? hex('#4fb4d8') : n < (blue ? 3 : 1) ? lit(DIM, k) : lit(EMBERLESS, k * (n > 21 ? 1.14 : 1)) }

/** Aether Revolt. */
export const AETHERREVOLT = {
  /** A siege engine the color of an old coin that goes on spears for arms: a round hull with two slanting black eyes, a scrolled bronze beard with bolts sticking out of it, great discs for shoulders with a moon cut from each, and blue glass in the joints. */
  walkingBallista: { w: 96, h: 82, body: 42, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', s = legs(step), d = sink(step), cx = side ? 44 : 48, foot = 80, shot = [0, 2, 0, 1][step % 4]
    const disc = (q: Pixels, x: number, y: number, rx: number, ry: number, dir: number, k = 1) => {
      q.ellipse(x, y, rx, ry, bronze(x, y, rx, ry, k)); q.ellipse(x, y, rx - 2, ry - 2, (u, v) => lit((u - x) * 0.5 + (v - y) * 0.8 < 0 ? hex('#8a5f2a') : hex('#dcae5c'), k)); q.ellipse(x, y, rx - 3, ry - 3, bronze(x, y, rx, ry, k))
      // The moon that is cut out of it.
      q.ellipse(x - dir * rx * 0.1, y - ry * 0.34, rx * 0.5, ry * 0.36, PIT); q.ellipse(x + dir * rx * 0.18, y - ry * 0.16, rx * 0.44, ry * 0.32, bronze(x, y, rx, ry, k))
      q.ellipse(x + dir * 1, y + ry * 0.42, 3.4, 3.4, lit(SHEEN, k * 0.9)); q.ellipse(x + dir * 1, y + ry * 0.42, 2, 2, GLASS)
    }
    const arm = (q: Pixels, a: Pt, b: Pt, t: Pt, dir: number, k = 1) => {
      limb(q, [a, b], 5, lit(hex('#8a5f2a'), k)); q.ellipse(b[0], b[1], 4.2, 4.2, bronze(b[0], b[1], 4.2, 4.2, k)); q.ellipse(b[0], b[1], 1.9, 1.9, lit(GLASS, k))
      const at = (v: number): Pt => [b[0] + (t[0] - b[0]) * v, b[1] + (t[1] - b[1]) * v]
      bar(q, at(0.08), at(0.42), 7, lit(BRONZE, k), 7.6); bar(q, at(0.42), t, 6, lit(BRONZE, k), 1.6)
      const h = at(0.42); q.poly([[h[0], h[1] - 3], [h[0] - dir * 7, h[1] - 1], [h[0] - dir * 8, h[1] - 6], [h[0] - dir * 5, h[1] - 4]], lit(hex('#dcae5c'), k))
      const l = at(0.1), m = at(0.88); q.line(l[0] - 2, l[1], m[0] - 0.5, m[1], lit(SHEEN, k)); q.line(l[0] + 2, l[1] + 1, at(0.5)[0] + 2, at(0.5)[1], lit(UMBRA, k)); bar(q, [h[0] - 4, h[1]], [h[0] + 4, h[1]], 2, lit(hex('#8a5f2a'), k))
    }
    const leg = (q: Pixels, x: number, lift: number, dir: number, k = 1, go = 0) => {
      const f = foot - lift, n = x + dir * 2 + go * 0.5
      bar(q, [n, 64], [n + go * 0.5, f - 3], 6, lit(BRONZE, k), 4); q.line(n - 2, 66, n + go * 0.5 - 1, f - 4, lit(SHEEN, k)); q.poly([[n + go * 0.5 - 4, f], [n + go * 0.5 - 2, f - 5], [n + go * 0.5 + 2, f - 5], [n + go * 0.5 + (side ? 8 : 4), f]], bronze(n, f - 2, 6, 4, k))
      // A thigh like a wave about to break.
      q.ellipse(x, 58 + d, 8.5, 8.5, bronze(x, 58 + d, 8.5, 8.5, k)); q.ellipse(x - dir * 2, 60 + d, 5, 5, PIT); for (const u of [-3, 0, 3]) q.line(x - dir * 5 + u, 56 + d, x + dir * 1 + u, 64 + d, lit(hex('#dcae5c'), k)); q.ellipse(x + dir * 1, 65 + d, 2.4, 2.4, lit(GLASS, k))
    }
    const waist = (q: Pixels) => { q.rect(cx - 7, 40 + d, 14, 14, (x, y) => ((y - d + Math.floor((x - cx) / 3) * 0) % 3 === 0 ? UMBRA : x < cx - 3 ? hex('#dcae5c') : x > cx + 3 ? hex('#8a5f2a') : BRONZE)); q.poly([[cx - 10, 49 + d], [cx + 10, 49 + d], [cx + 8, 56 + d], [cx - 8, 56 + d]], bronze(cx, 52 + d, 10, 5)); q.rect(cx - 9, 50 + d, 18, 2, GLASS) }
    const bolt = (q: Pixels, [x, y]: Pt, [u, v]: Pt) => { const n = Math.hypot(u, v), a: Pt = [x + u, y + v]; bar(q, [x, y], a, 2.8, hex('#9a6c30')); q.poly([[a[0] + (u / n) * 7, a[1] + (v / n) * 7], [a[0] - (v / n) * 3.4, a[1] + (u / n) * 3.4], [a[0] + (v / n) * 3.4, a[1] - (u / n) * 3.4]], (m, w) => (Math.abs((w + 0.5 - a[1]) * u - (m + 0.5 - a[0]) * v) / n < 0.8 ? WHITE : SHEEN)) }
    const y = 25 + d
    if (side) {
      arm(p, [cx + 2, y - 2], [cx + 15, y + 1], [cx + 27 - s * 7, foot - (s < 0 ? 2 : 0)], 1, 0.66)
      before(p, q => leg(q, cx - 1, s < 0 ? 3 : 0, 1, 0.66, -s * 9)); before(p, waist); before(p, q => leg(q, cx - 3, s > 0 ? 3 : 0, 1, 1, s * 9))
      before(p, q => { q.ellipse(cx, y, 17, 17, bronze(cx, y, 17, 17)); q.poly([[cx + 4, y - 3], [cx + 12, y - 9], [cx + 19, y + 2], [cx + 17, y + 7], [cx + 7, y + 4]], PIT); q.ellipse(cx + 12, y - 1, 2.8, 2.5, hex('#ffb43c')); q.rect(cx + 12, y - 2, 2, 2, hex('#fff0b0')); q.line(cx + 2, y - 4, cx + 11, y - 11, SHEEN, 2); for (const v of [0, 4, 8]) q.line(cx - 15, y + v, cx - 9, y + v + 3, GLASS, 2) })
      for (const [u, v] of [[11, 8], [9, 14], [7, 20]] as Pt[]) before(p, q => bolt(q, [cx + u, y + v], [10 + shot, 4 + shot * 0.4]))
      before(p, q => { q.poly([[cx + 8, y + 5], [cx + 19, y + 3], [cx + 18, y + 11], [cx + 14, y + 23], [cx + 8, y + 19]], slab(BRONZE, cx + 8, 12)); q.ellipse(cx + 14, y + 8, 2.8, 2.8, SHEEN); q.ellipse(cx + 14, y + 8, 1.5, 1.5, UMBRA); q.line(cx + 12, y + 12, cx + 12, y + 18, UMBRA) })
      before(p, q => { q.poly([[cx - 16, y - 9], [cx - 10, y - 18], [cx + 3, y - 21], [cx + 12, y - 15], [cx + 15, y - 10], [cx, y - 14]], bronze(cx, y - 14, 16, 7)); rope(q, [[cx - 14, y - 12], [cx - 20, y - 17], [cx - 16, y - 22], [cx - 11, y - 18]], 4.4, hex('#dcae5c'), 2.4) })
      before(p, q => arm(q, [cx - 2, y + 2], [cx + 2 + s * 2, y + 15], [cx + 10 + s * 10, foot - (s > 0 ? 2 : 0)], 1)); before(p, q => disc(q, cx - 6, y + 1, 12, 14, 1)); return
    }
    const e = back ? -1 : 1
    for (const u of [-1, 1]) before(p, q => leg(q, cx + u * 11, u * s > 0 ? 4 : 0, u, u > 0 ? 0.86 : 1, 0)); before(p, waist)
    const arms = () => { for (const u of [-1, 1]) before(p, q => arm(q, [cx + u * 21, y + 2], [cx + u * 32, y + 9], [cx + u * (37 + u * s * 2), foot - (u * s < 0 ? 4 : 0)], u, u > 0 ? 0.88 : 1)) }
    arms(); for (const u of [-1, 1]) before(p, q => disc(q, cx + u * 23, y + 1, 11.5, 15, u, u > 0 ? 0.88 : 1))
    before(p, q => {
      q.ellipse(cx, y, 18, 17, bronze(cx, y, 18, 17))
      if (back) { for (const v of [-4, 2, 8]) { q.line(cx - 14, y + v, cx, y + v + 4, UMBRA); q.line(cx, y + v + 4, cx + 14, y + v, UMBRA) } q.rect(cx - 2, y - 10, 4, 24, hex('#8a5f2a')); for (const v of [-7, 0, 7]) q.ellipse(cx, y + v, 2.4, 2.4, GLASS); return }
      for (const u of [-1, 1]) { q.poly([[cx + u * 2, y + 6], [cx + u * 3, y - 8], [cx + u * 8, y - 6], [cx + u * 15, y + 3], [cx + u * 13, y + 7]], PIT); q.ellipse(cx + u * 7.5, y + 1.5, 3, 2.7, hex('#ffb43c')); q.rect(cx + u * 7.5 - 1, y, 2, 2, hex('#fff0b0')); q.line(cx + u * 3, y - 10, cx + u * 15, y + 1, u < 0 ? SHEEN : hex('#dcae5c'), 2); for (const v of [6, 9]) q.line(cx + u * 14, y + v, cx + u * 11, y + v + 3, GLASS, 2) }
      q.rect(cx - 2, y - 11, 4, 17, x => (x < cx ? SHEEN : BRONZE))
    })
    // The cap, with a curl to it that leans to one side.
    before(p, q => { q.poly([[cx - 15, y - 9], [cx - 12, y - 16], [cx - 4, y - 20], [cx + 5, y - 20], [cx + 12, y - 16], [cx + 15, y - 9], [cx, y - 14]], bronze(cx, y - 14, 15, 7)) })
    before(p, q => rope(q, [[cx - e * 3, y - 18], [cx - e * 10, y - 21], [cx - e * 17, y - 18], [cx - e * 15, y - 13]], 4.6, hex('#dcae5c'), 2.6))
    if (back) return
    for (const u of [1, -1]) before(p, q => { const l = Math.min(cx, cx + u * 8); q.poly([[cx, y + 5], [cx + u * 9, y + 4], [cx + u * 9, y + 12], [cx + u * 6, y + 21], [cx, y + 18]], slab(u < 0 ? hex('#dcae5c') : BRONZE, l, 8)); q.ellipse(cx + u * 5, y + 9, 2.8, 2.8, UMBRA); q.ellipse(cx + u * 5.3, y + 9.3, 1.5, 1.5, SHEEN); q.line(cx + u * 3, y + 13, cx + u * 4, y + 17, UMBRA) })
    for (const [u, v] of [[-5, 13], [-1, 17], [4, 20]] as Pt[]) before(p, q => bolt(q, [cx + u, y + v], [-7 - shot, 5 + shot * 0.6]))
  } },

  /** More snake than the eye can follow: back like a hot coal, flanks of dark violet written all over in purple, one great loop of it standing like a gate, and in front of that a flat red head with curls carved in the plates, blue eyes, and a long blue tongue. */
  windingConstrictor: { w: 92, h: 62, body: 42, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', w = [0, 1.5, 0, -1.5][step % 4], b = [0, 1, 2, 1][step % 4], slip = step * 2.75
    const tongue = (q: Pixels, x: number, y: number, dir: number) => { const c = hex('#6f8cff'), k = b * 0.8; rope(q, [[x, y], [x + dir * 3, y + 4], [x + dir * (1 - k), y + 9], [x + dir * (3 + k), y + 14]], 2.2, c, 1.6); q.line(x + dir * (3 + k), y + 14, x + dir * (7 + k), y + 14, c); q.line(x + dir * (2 + k), y + 14, x + dir * k, y + 17, c) }
    const curl = (q: Pixels, x: number, y: number, dir: number, c: RGB) => { for (const [u, v] of [[0, 0], [1, 0], [2, -1], [2, -2], [1, -3], [0, -3], [-1, -3], [-2, -2], [-2, -1], [-2, 0], [-2, 1], [-1, 2], [0, 2], [1, 2]]) q.set(x + u * dir, y + v, c) }
    if (side) {
      const cx = 46
      before(p, q => snake(q, [[cx - 14, 52], [cx - 28, 53], [cx - 37, 47 + w], [cx - 41, 39], [cx - 36, 33 - w], [cx - 32, 37]], 9, 2.4, 0, false, slip))
      before(p, q => snake(q, [[cx - 26, 53], [cx - 22, 38], [cx - 13 + w, 18 - w * 0.6], [cx + 1 + w, 14 - w * 0.6], [cx + 13, 25], [cx + 13, 44], [cx + 4, 52]], 13, 14, 1, true, slip))
      before(p, q => snake(q, [[cx - 29, 53], [cx - 12, 54 - w * 0.4], [cx + 6, 53 + w * 0.4], [cx + 22, 53]], 12, 12, 0, false, slip))
      before(p, q => snake(q, [[cx + 24, 53], [cx + 33, 50], [cx + 31, 41], [cx + 21, 36 - b * 0.5], [cx + 19, 27 - b * 0.5], [cx + 25, 21 - b * 0.5]], 12, 9, 1, false, slip))
      const x = cx + 27, y = 20 - b * 0.5
      before(p, q => tongue(q, x + 12, y + 5, 1))
      before(p, q => { q.poly([[x - 9, y - 2], [x - 5, y - 1], [x + 6, y + 1], [x + 15, y + 4], [x + 11, y + 8], [x, y + 9], [x - 8, y + 5]], (u, v) => (u % 4 < 1 && v > y + 3 ? hex('#a044c4') : hex('#38225e'))); q.poly([[x - 10, y - 1], [x - 7, y - 8], [x, y - 8], [x + 8, y - 4], [x + 15, y + 1], [x + 15, y + 4], [x + 6, y + 2], [x - 4, y + 1]], (_, v) => (v < y - 5 ? hex('#ffa070') : v > y ? hex('#cc4638') : hex('#ea6244'))); curl(q, x - 5, y - 3, 1, hex('#9a3030')); q.line(x + 2, y - 6, x + 11, y - 1, hex('#ffc49c')); q.ellipse(x + 4, y + 2, 2.9, 2.6, hex('#2a8cff')); q.rect(x + 4, y + 1, 1, 3, INK); q.set(x + 3, y + 1, WHITE); q.set(x + 13, y + 2, INK); q.line(x + 2, y + 6, x + 12, y + 5, PIT) })
      return
    }
    const e = back ? -1 : 1, cx = 46, X = (u: number) => cx + e * u
    // What goes off behind and comes up again as a tail.
    before(p, q => snake(q, [[X(8), 50], [X(26), 46], [X(36), 36 + w], [X(37), 24], [X(31), 17 - w], [X(27), 21], [X(30), 24]], 11, 2.4, e, false, slip))
    const loop = () => before(p, q => snake(q, [[X(22), 53], [X(26), 38], [X(22 + w * 0.5), 20], [X(8 + w), 9], [X(-8 + w), 12], [X(-17), 24], [X(-16), 38]], 14, 13, -e, !back, slip))
    const ring = () => before(p, q => { snake(q, [[X(-20), 40], [X(-33), 44], [X(-32), 53], [X(-14), 54 + w * 0.3], [X(6), 54 - w * 0.3], [X(28), 53]], 12, 12, 0, false, slip); q.ellipse(X(28), 53, 6, 6, (u, v) => scales((v - 53) / 6, u + slip + 40, false)) })
    const x = X(back ? -3 : -7), y = 33 + b * 0.6
    const neck = () => before(p, q => snake(q, [[X(-16 + w * 0.5), 20], [X(-18), 30], [x, y - 1]], 13, 12, -e, false, slip))
    if (back) {
      before(p, q => { q.poly([[x - 13, y - 2], [x + 13, y - 2], [x + 9, y + 7], [x + 3, y + 10], [x - 3, y + 10], [x - 9, y + 7]], hex('#38225e')); q.poly([[x - 13, y - 2], [x - 6, y - 8], [x + 6, y - 8], [x + 13, y - 2], [x + 6, y + 5], [x, y + 8], [x - 6, y + 5]], (u, v) => (v < y - 4 ? hex('#ffa070') : u > x + 4 ? hex('#cc4638') : hex('#ea6244'))) }); curl(p, x - 5, y - 2, -1, hex('#9a3030')); curl(p, x + 4, y - 2, 1, hex('#9a3030')); p.line(x, y - 6, x, y + 5, hex('#9a3030'))
      loop(); ring(); return
    }
    loop(); ring(); neck(); before(p, q => tongue(q, x + 1, y + 10, 1))
    before(p, q => {
      q.poly([[x - 14, y - 2], [x + 14, y - 2], [x + 13, y + 5], [x + 6, y + 12], [x - 6, y + 12], [x - 13, y + 5]], (u, v) => ((Math.round(u) + Math.round(v) * 2 + 80) % 5 < 1 ? hex('#a044c4') : hex('#38225e')))
      q.poly([[x - 14, y - 3], [x - 8, y - 9], [x, y - 7], [x + 8, y - 9], [x + 14, y - 3], [x + 7, y + 2], [x + 5, y + 9], [x - 5, y + 9], [x - 7, y + 2]], (u, v) => (v < y - 5 || (u < x - 2 && v < y) ? hex('#ff8c60') : u > x + 4 ? hex('#cc4638') : hex('#ea6244')))
      curl(q, x - 7, y - 3, -1, hex('#9a3030')); curl(q, x + 6, y - 3, 1, hex('#9a3030')); q.line(x, y - 5, x, y + 3, hex('#9a3030')); q.line(x - 3, y + 5, x + 2, y + 5, hex('#ffc49c')); q.set(x - 3, y + 8, INK); q.set(x + 2, y + 8, INK)
      for (const u of [-1, 1]) { const k = x + u * 9.5; q.ellipse(k, y + 3, 3.4, 3, hex('#2a8cff')); q.ellipse(k, y + 2.5, 2, 1.8, hex('#7cd0ff')); q.rect(k - 0.5, y + 1, 1, 4, INK); q.line(k - u * 3, y + 1, k + u * 4, y - 1, hex('#38225e')) }
      q.line(x - 5, y + 10, x + 4, y + 10, PIT)
    })
  } },

  /** The host of the last party of their life: a smooth ash-gray head with no hair and no mouth to speak of, lit blue from the collar, worked bronze on shoulders, wrists and shins, a violet wrap, a black cape with a rust-red lining flung up behind, and one low hand full of cold blue fire. */
  yahenniUndyingPartisan: { w: 94, h: 78, body: 52, glow: 0.05, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', s = legs(step), d = sink(step), w = [0, 2, 0, -2][step % 4], foot = 76, e = back ? -1 : 1, cx = 47, X = (u: number) => cx + e * u, top = 31 + d
    const cloak = hex('#2b2233'), rust = hex('#a8412a'), plum = hex('#4b3672'), teal = hex('#1f4a48'), sash = hex('#3c7a50')
    const claw = (q: Pixels, x: number, y: number, u: number, v: number, k = 1) => { q.ellipse(x, y, 3, 2.8, ash(k, false)); for (const t of [-1.5, -0.5, 0.5, 1.5]) { const fx = u - v * t * 0.62, fy = v + u * t * 0.62; q.line(x + fx * 2, y + fy * 2, x + fx * 5, y + fy * 5, lit(hex('#b0c0cc'), k)); q.line(x + fx * 5, y + fy * 5, x + fx * 7, y + fy * 7, lit(hex('#3a4658'), k)) } }
    const cuff = (q: Pixels, a: Pt, b: Pt, wide: number, k = 1) => { bar(q, a, b, wide, lit(BRONZE, k), wide * 0.8); const n = Math.hypot(b[0] - a[0], b[1] - a[1]), u = -(b[1] - a[1]) / n, v = (b[0] - a[0]) / n; q.line(a[0] + u * wide / 2, a[1] + v * wide / 2, a[0] - u * wide / 2, a[1] - v * wide / 2, lit(SHEEN, k)); q.ellipse((a[0] + b[0]) / 2, (a[1] + b[1]) / 2, 1.5, 1.5, lit(UMBRA, k)) }
    const arm = (q: Pixels, a: Pt, b: Pt, c: Pt, k = 1) => { limb(q, [a, b, c], 6, ash(k), 4.6); cuff(q, [b[0] + (c[0] - b[0]) * 0.2, b[1] + (c[1] - b[1]) * 0.2], [b[0] + (c[0] - b[0]) * 0.95, b[1] + (c[1] - b[1]) * 0.95], 7.6, k) }
    const leg = (q: Pixels, h: Pt, n: Pt, f: Pt, dir: number, k = 1) => { limb(q, [h, n], 10, lit(teal, k), 8); bar(q, n, [f[0], f[1] - 3], 7.6, lit(teal, k), 5); cuff(q, [n[0] + (f[0] - n[0]) * 0.34, n[1] + (f[1] - n[1]) * 0.34], [f[0], f[1] - 3], 7.6, k); q.line(n[0] - 3, n[1] - 1, n[0] + 1, n[1] + 1, lit(hex('#3c7a70'), k)); q.poly([[f[0] - 4, f[1]], [f[0] - 3, f[1] - 4], [f[0] + 3, f[1] - 4], [f[0] + 4 + (dir > 0 ? 3 : 0), f[1]], [f[0] - 4 - (dir < 0 ? 3 : 0), f[1]]], lit(hex('#4a3a34'), k)) }
    const pad = (q: Pixels, x: number, y: number, dir: number, k = 1) => { q.ellipse(x, y, 7, 6, bronze(x, y, 7, 6, k)); q.ellipse(x + dir, y + 1, 4, 3.4, lit(UMBRA, k)); q.ellipse(x + dir * 1.6, y + 1.6, 2.8, 2.2, lit(hex('#dcae5c'), k)); q.line(x + dir * 5, y - 4, x + dir * 8, y - 7, lit(SHEEN, k), 2) }
    if (side) {
      const c = 46
      p.poly([[c, top - 1], [c - 10, top - 7 + w], [c - 22, top - 5 - w], [c - 36, top - 13 + w], [c - 40, top - 8 + w], [c - 33, top + 2], [c - 37, top + 11 - w], [c - 25, top + 13 + w], [c - 27, top + 25 - w], [c - 14, top + 24], [c - 3, top + 15]], (x, y) => (x < c - 23 - (y - top + 8) * 0.8 && y < top + 2 ? ((x + y) % 7 < 2 ? lit(rust, 0.75) : rust) : (x * 0.35 + y + w) % 11 < 3 ? lit(cloak, 1.25) : cloak))
      before(p, q => arm(q, [c + 3, top + 5], [c + 12, top + 4 - s], [c + 21, top - 1 - s], 0.72)); before(p, q => claw(q, c + 23, top - 2 - s, 0.9, -0.2, 0.75))
      before(p, q => leg(q, [c - 2, 55 + d], [c - 2 - s * 6, 64 + d], [c - 7 - s * 9, foot - (s < 0 ? 2 : 0)], 1, 0.7)); before(p, q => leg(q, [c, 55 + d], [c + 8 + s * 4, 62 + d], [c + 4 + s * 9, foot - (s > 0 ? 2 : 0)], 1))
      before(p, q => { q.poly([[c - 6, top], [c + 6, top], [c + 9, top + 9], [c + 5, top + 26], [c - 7, top + 26], [c - 8, top + 10]], slab(plum, c - 8, 17)); q.line(c + 6, top + 3, c - 7, top + 15, sash, 3); q.rect(c - 8, top + 17, 14, 3, UMBRA); q.rect(c + 1, top + 16, 5, 5, hex('#dcae5c')); q.poly([[c - 7, top + 21], [c + 6, top + 21], [c + 8, top + 30], [c - 2, top + 28], [c - 9, top + 31]], teal); q.line(c - 8, top + 29, c + 7, top + 29, BRONZE) })
      const hx = c + 6, hy = 22 + d
      before(p, q => { q.poly([[c - 4, top - 4], [c + 7, top - 5], [c + 10, top + 1], [c + 3, top + 5], [c - 6, top + 2]], plum); q.line(c, top - 4, c + 9, top - 3, ETHER, 2) })
      before(p, q => { q.ellipse(hx - 1, hy - 2, 8.6, 8.8, (x, y) => (y < hy - 7 ? hex('#b0c0cc') : x < hx - 6 ? DIM : ash(1, false)(x, y))); q.poly([[hx - 4, hy + 2], [hx + 7, hy - 2], [hx + 10, hy + 4], [hx + 7, hy + 10], [hx, hy + 8]], EMBERLESS); q.line(hx + 1, hy + 8, hx + 6, hy + 9, DIM); q.poly([[hx + 2, hy], [hx + 8, hy + 1], [hx + 7, hy + 4], [hx + 3, hy + 3]], hex('#1c2634')); q.rect(hx + 4, hy + 1, 3, 2, ETHER); q.line(hx - 4, hy - 8, hx - 1, hy - 3, DIM); q.line(hx - 1, hy - 3, hx - 4, hy + 1, DIM) }); before(p, q => q.poly([[c - 3, top - 2], [c + 4, top + 1], [c + 10, top + 1], [c + 9, top + 4], [c + 1, top + 4]], ETHER))
      const a: Pt = [c + 13 + s * 2, top + 24]
      before(p, q => arm(q, [c - 1, top + 6], [c + 3 + s, top + 17], a)); before(p, q => claw(q, a[0] + 2, a[1] + 2, 0.6, 0.8)); before(p, q => pad(q, c - 2, top + 3, -1)); return
    }
    const cape = (q: Pixels) => {
      q.poly([[X(7), top], [X(16), top - 8], [X(20), top - 16 + w], [X(6), top - 22 - w], [X(-12), top - 20 + w], [X(-26), top - 14 - w], [X(-43), top - 15 + w], [X(-40), top - 8 + w], [X(-26), top - 4], [X(-36), top + 9 - w], [X(-33), top + 21 + w], [X(-21), top + 18], [X(-16), top + 30 - w], [X(0), top + 22], [X(15), top + 31 + w], [X(17), top + 10]], (x, y) => { const u = (x - cx) * e; return u < -22 - (y - top + 12) * 0.8 && y < top - 4 ? ((x + y) % 7 < 2 ? lit(rust, 0.75) : rust) : (u * 0.4 + y + 90) % 12 < 3 ? lit(cloak, 1.25) : cloak })
      q.line(X(-36), top + 9 - w, X(-33), top + 21 + w, rust, 2); q.line(X(6), top - 21 - w, X(19), top - 15 + w, rust, 2)
    }
    const near: [Pt, Pt, Pt] = [[X(-10), top + 5], [X(-19), top + 13], [X(-25), top + 25 - s]], far: [Pt, Pt, Pt] = [[X(10), top + 4], [X(21), top + 7], [X(30), top - 1 + s]]
    const arms = () => { before(p, q => arm(q, ...far, back ? 1 : 0.88)); before(p, q => claw(q, far[2][0] + e * 2, far[2][1] - 1, e * 0.9, 0.35, back ? 1 : 0.9)); before(p, q => arm(q, ...near)); before(p, q => claw(q, near[2][0] - e, near[2][1] + 3, -e * 0.25, 1)) }
    if (!back) before(p, cape); else arms()
    before(p, q => leg(q, [X(-4), 56 + d], [X(-13), 61 + d - (s > 0 ? 2 : 0)], [X(-13), foot - (s > 0 ? 4 : 0)], -e, back ? 0.85 : 1)); before(p, q => leg(q, [X(4), 56 + d], [X(13), 60 + d - (s < 0 ? 2 : 0)], [X(17), foot - (s < 0 ? 4 : 0)], e, back ? 1 : 0.88))
    before(p, q => {
      q.poly([[cx - 11, top], [cx + 11, top], [cx + 10, top + 10], [cx + 7, top + 19], [cx + 9, top + 26], [cx - 9, top + 26], [cx - 7, top + 19], [cx - 10, top + 10]], (x, y) => ((Math.round(x - cx) * 2 + Math.round(y)) % 9 === 0 ? lit(plum, 0.7) : x < cx - 5 ? lit(plum, 1.12) : x > cx + 3 ? lit(plum, 0.76) : plum))
      q.line(X(9), top + 2, X(-8), top + 15, sash, 3); q.ellipse(X(0), top + 9, 2, 2, SHEEN)
      q.rect(cx - 8, top + 17, 16, 3, UMBRA); q.poly([[cx - 4, top + 16], [cx + 4, top + 16], [cx + 3, top + 21], [cx, top + 23], [cx - 3, top + 21]], bronze(cx, top + 19, 4, 4)); q.poly([[cx - 8, top + 21], [cx - 3, top + 21], [cx, top + 24], [cx + 3, top + 21], [cx + 8, top + 21], [cx + 10, top + 25], [cx, top + 29], [cx - 10, top + 25]], lit(teal, 1.2)); q.line(cx - 10, top + 25, cx, top + 28, BRONZE); q.line(cx, top + 28, cx + 9, top + 25, BRONZE)
    })
    if (!back) { before(p, q => { bar(q, [X(6), top + 22], [X(12), top + 12], 2.4, hex('#c9ccd4')); q.line(X(7), top + 15, X(13), top + 18, SHEEN); q.ellipse(X(13), top + 10, 1.7, 1.7, SHEEN) }); arms() } else before(p, cape)
    for (const u of [-1, 1]) before(p, q => pad(q, cx + u * 12, top + 2, u, u > 0 ? 0.88 : 1))
    const hy = 20 + d
    before(p, q => { q.poly([[cx - 9, top - 3], [cx + 9, top - 3], [cx + 10, top + 2], [cx, top + 7], [cx - 10, top + 2]], plum); if (!back) { q.poly([[cx - 8, top - 4], [cx + 8, top - 4], [cx + 5, top + 1], [cx, top + 3], [cx - 5, top + 1]], ETHER); q.line(cx - 5, top - 1, cx + 4, top - 1, PALE) } })
    before(p, q => {
      q.poly([[cx - 8, hy - 4], [cx - 6, hy - 10], [cx - 2, hy - 13], [cx + 2, hy - 13], [cx + 6, hy - 10], [cx + 8, hy - 4], [cx + 7, hy + 3], [cx + 3, hy + 10], [cx - 3, hy + 10], [cx - 7, hy + 3]], (x, y) => (y < hy - 9 && x < cx + 2 ? hex('#b0c0cc') : x > cx + 4 ? DIM : ash(1, false)(x, y)))
      if (back) { q.line(cx, hy - 10, cx - 2, hy - 3, DIM); q.line(cx - 2, hy - 3, cx + 2, hy + 4, DIM); return }
      q.line(cx, hy - 12, cx, hy - 5, DIM); q.line(cx, hy - 5, cx - 3, hy - 8, DIM)
      for (const u of [-1, 1]) { q.poly([[cx + u * 1, hy + 1], [cx + u * 7, hy - 3], [cx + u * 7, hy + 1], [cx + u * 3, hy + 3]], hex('#1c2634')); q.rect(cx + u * 4 - 1, hy - 1, 3, 2, ETHER); q.set(cx + u * 4, hy - 1, PALE) }
      q.rect(cx - 1, hy + 2, 2, 3, hex('#b0c0cc')); q.line(cx - 2, hy + 7, cx + 1, hy + 7, DIM)
    })
  }, spark(p, view, step) {
    const s = legs(step), d = sink(step), side = view === 'side', x = side ? 62 + s * 2 : view === 'back' ? 73 : 21, y = side ? 59 + d : 59 + d - s
    for (let i = 0; i < 9; i++) {
      const u = x + (i - 4) * 2.6, t = 7 + 9 * Math.abs(Math.sin(i * 2.1 + step * 1.7)), v = y + 7 - Math.abs(i - 4)
      for (let k = 0; k < t; k++) { const q = u + Math.sin(k * 0.6 + i + step) * 1.6; if ((k + i) % 4 !== 3 && (i % 2 === 0 || k < 4)) p.rect(q, v - k, k > 2 && k < t * 0.6 && (i < 3 || i > 5) ? 2 : 1, 1, k < 2 ? PALE : ETHER) }
    }
    for (const [u, v] of [[-9, -12], [8, -15], [3, -19]]) p.rect(x + u, y + v - ((step * 2 + u + 20) % 5), 1, 2, ETHER)
  } },

  /** A dwarf as wide as a door with his whole city in his arms, cast in gold: brass goggles pushed up on his brow, a frown that has seen your plans and has notes, a curled pipe, a violet scarf, a dark red coat hemmed in gold, and a tiny thopter that circles the tallest tower. */
  sramSeniorEdificer: { w: 80, h: 66, body: 52, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', s = legs(step), d = sink(step), b = [0, 1, 2, 1][step % 4], foot = 64, e = back ? -1 : 1, cx = side ? 32 : 40, X = (u: number) => cx + e * u
    const coat = hex('#8c2a24'), deep = hex('#5e1c1e'), hem = hex('#dca23c'), scarf = hex('#5a44a4'), skin = hex('#a8643c'), hair = hex('#4a2618'), cast = hex('#e8a83c'), lamp = hex('#ffe49a'), umber = hex('#9a5c20'), boots = hex('#3c2a26')
    const gold = (x0: number, wide: number): Fill => x => { const t = (x + 0.5 - x0) / wide; return t < 0.34 ? lamp : t > 0.7 ? umber : cast }
    const tower = (q: Pixels, x: number, base: number, tall: number, wide: number, dome: number) => {
      q.rect(x - wide / 2, base - tall, wide, tall, gold(x - wide / 2, wide)); q.rect(x - wide / 2 - 1, base - tall, wide + 2, 1, lamp); q.rect(x - 1, base - tall + 3, 2, 3, umber)
      q.ellipse(x, base - tall - dome * 0.7, dome, dome * 0.9, ball(cast, x, base - tall - dome * 0.7, dome, dome)); q.rect(x - 0.5, base - tall - dome * 1.6 - 3, 1, 4, lamp)
    }
    const city = (q: Pixels, x: number, y: number, dir: number, half: number) => {
      const at = (u: number) => x + dir * u * half
      tower(q, at(-0.7), y, 18, 5, 2.8); q.rect(at(-0.7) - 5, y - 12, 10, 2, cast); tower(q, at(-0.2), y, 5, 5, 2.4); tower(q, at(0.66), y, 6, 9, 5); tower(q, at(0.2), y, 8, 4, 2)
      q.rect(x - half - 1, y, half * 2 + 2, 4, (u, v) => (v < y + 1 ? lamp : (Math.round(u) + 90) % 5 < 2 && v > y + 1 ? umber : cast))
    }
    const thopter = (q: Pixels, x: number, y: number) => { const f = step % 2 ? 2 : -2; for (const u of [-1, 1]) { q.line(x, y, x + u * 5, y - 2 + f, lamp); q.line(x, y + 1, x + u * 4, y + 2 - f * 0.5, cast) } q.rect(x - 1, y - 1, 2, 5, umber); q.rect(x - 1, y - 1, 2, 2, lamp) }
    const boot = (q: Pixels, x: number, lift: number, k = 1) => { const f = foot - lift; q.rect(x - 4, f - 9, 8, 7, lit(hex('#57443c'), k)); q.rect(x - 4, f - 3, side ? 10 : 8, 3, lit(boots, k)); q.rect(x - 4, f - 5, 8, 1, lit(hem, k)) }
    const fist = (q: Pixels, x: number, y: number, k = 1) => { q.ellipse(x, y, 3.2, 2.8, lit(skin, k)); q.rect(x - 2, y - 2, 4, 1, lit(skin, k * 1.2)) }
    const pipe = (q: Pixels, x: number, y: number, dir: number) => { rope(q, [[x, y], [x + dir * 5, y - 1], [x + dir * 9, y - 4], [x + dir * 13, y - 4]], 2, hex('#7a4826'), 2); q.rect(x + dir * 13 - 1, y - 8, 3, 4, hex('#9a6434')); q.rect(x + dir * 13 - 1, y - 8, 3, 1, hex('#ff9a3c')) }
    const glass = (q: Pixels, x: number, y: number, r: number) => { q.ellipse(x, y, r, r, BRONZE); q.ellipse(x, y, r - 1.2, r - 1.2, hex('#a8c8d0')); q.rect(x - 1, y - 2, 2, 1, WHITE) }
    if (side) {
      const y = 46 + d, hy = 20 + d
      before(p, q => boot(q, cx - 1 - s * 6, s < 0 ? 2 : 0, 0.7)); before(p, q => { limb(q, [[cx + 4, 33 + d], [cx + 10, 43 + d], [cx + 17, 46 + d]], 7, lit(hex('#7a5030'), 0.7), 5.4) })
      before(p, q => boot(q, cx - 1 + s * 6, s > 0 ? 2 : 0))
      before(p, q => { q.poly([[cx - 10, 31 + d], [cx - 5, 27 + d], [cx + 6, 27 + d], [cx + 11, 34 + d], [cx + 11, 46 + d], [cx + 9 + s, 57], [cx - 11, 57], [cx - 12, 42 + d]], slab(coat, cx - 12, 23)); q.rect(cx - 11, 55, 20, 2, hem); q.rect(cx - 12, 46 + d, 23, 3, boots); q.rect(cx + 7, 45 + d, 4, 5, hem) })
      before(p, q => { q.poly([[cx + 1, 26 + d], [cx + 9, 26 + d], [cx + 14, 32 + d], [cx + 12, 39 + d], [cx + 6, 35 + d]], (_, v) => ((v - d) % 4 === 0 ? lit(scarf, 0.68) : scarf)) })
      before(p, q => { q.ellipse(cx + 2, hy - 1, 9.4, 9.6, skin); q.poly([[cx + 4, hy - 4], [cx + 11, hy - 4], [cx + 11, hy - 1], [cx + 15, hy + 2], [cx + 14, hy + 4], [cx + 11, hy + 4], [cx + 11, hy + 9], [cx + 3, hy + 10]], skin); q.poly([[cx - 8, hy - 2], [cx - 5, hy - 10], [cx + 5, hy - 11], [cx + 6, hy - 7], [cx - 1, hy - 4], [cx + 2, hy + 3], [cx + 6, hy + 7], [cx + 10, hy + 7], [cx + 9, hy + 11], [cx, hy + 9], [cx - 6, hy + 6]], (u, v) => ((Math.round(u) * 3 + Math.round(v) * 5) % 11 < 2 ? lit(hair, 1.12) : hair)); q.ellipse(cx, hy + 1, 2, 2.6, lit(skin, 0.85)); q.rect(cx + 6, hy - 3, 5, 2, hair); q.rect(cx + 7, hy - 1, 3, 2, WHITE); q.rect(cx + 9, hy - 1, 1, 2, INK); q.line(cx + 8, hy + 6, cx + 11, hy + 6, INK) })
      before(p, q => pipe(q, cx + 11, hy + 6, 1)); before(p, q => { q.rect(cx - 7, hy - 7, 14, 2, hex('#6a4424')); q.rect(cx + 5, hy - 10, 4, 7, BRONZE); q.rect(cx + 8, hy - 9, 2, 5, hex('#a8c8d0')); q.rect(cx + 8, hy - 9, 2, 1, WHITE) })
      before(p, q => city(q, cx + 27, y, -1, 12)); before(p, q => thopter(q, cx + 36 + [0, 2, 1, -2][step % 4], y - 33 + b))
      before(p, q => { limb(q, [[cx - 2, 35 + d], [cx + 2, 46 + d], [cx + 14, 49 + d]], 8, hex('#7a5030'), 6); bar(q, [cx + 5, 47 + d], [cx + 13, 49 + d], 7, BRONZE); for (const u of [6, 9, 12]) q.line(cx + u, 44 + d, cx + u - 1, 51 + d, UMBRA); fist(q, cx + 17, 49 + d) })
      before(p, q => { q.ellipse(cx - 3, 33 + d, 8, 7, ball(coat, cx - 3, 33 + d, 8, 7)); q.line(cx - 10, 37 + d, cx + 4, 38 + d, hem, 2); q.line(cx - 4, 27 + d, cx - 4, 36 + d, hem) }); return
    }
    const y = 48 + d, hy = 18 + d
    const load = () => { before(p, q => city(q, cx, y, e, 21)); before(p, q => thopter(q, X(-27 + [0, 2, 3, 1][step % 4]), y - 35 + b)) }
    const arms = () => { for (const u of [-1, 1]) before(p, q => { const k = u > 0 ? 0.85 : 1; limb(q, [[cx + u * 15, 35 + d], [cx + u * 23, 43 + d], [cx + u * 21, 51 + d]], 7.4, lit(hex('#7a5030'), k), 6); bar(q, [cx + u * 23, 44 + d], [cx + u * 21, 51 + d], 7.4, lit(BRONZE, k)); q.line(cx + u * 22 - 3, 46 + d, cx + u * 22 + 2, 48 + d, UMBRA) }) }
    for (const u of [-1, 1]) before(p, q => boot(q, cx + u * 7, u * s > 0 ? 3 : 0, u > 0 ? 0.82 : 1))
    if (back) { load(); arms() }
    before(p, q => { q.poly([[cx - 15, 31 + d], [cx - 8, 27 + d], [cx + 8, 27 + d], [cx + 15, 31 + d], [cx + 15, 46 + d], [cx + 14, 58], [cx - 14, 58], [cx - 15, 46 + d]], slab(coat, cx - 15, 30)); q.rect(cx - 14, 56, 28, 2, hem); q.rect(cx - 15, 46 + d, 30, 3, boots); if (back) { q.rect(cx - 1, 30 + d, 2, 15, deep); q.rect(cx - 1, 49 + d, 2, 7, deep); q.poly([[cx - 10, 27 + d], [cx + 10, 27 + d], [cx + 7, 34 + d], [cx, 37 + d], [cx - 7, 34 + d]], coat); q.line(cx - 7, 34 + d, cx, 37 + d, hem); q.line(cx, 37 + d, cx + 7, 34 + d, hem) } else { q.rect(cx - 1, 30 + d, 3, 26, hex('#c8a070')); q.rect(cx - 3, 45 + d, 6, 5, hem) } })
    for (const u of [-1, 1]) before(p, q => { const k = lit(coat, u > 0 ? 0.85 : 1.1); q.ellipse(cx + u * 15, 33 + d, 7.4, 6.6, ball(k, cx + u * 15, 33 + d, 7.4, 6.6)); q.line(cx + u * 21, 36 + d, cx + u * 10, 39 + d, hem, 2); q.line(cx + u * 10, 27 + d, cx + u * 12, 37 + d, hem) })
    if (!back) before(p, q => { q.poly([[cx - 8, 27 + d], [cx + 8, 27 + d], [cx + 9, 32 + d], [cx + 5, 40 + d], [cx, 43 + d], [cx - 5, 40 + d], [cx - 9, 32 + d]], (u, v) => ((Math.round(Math.abs(u - cx) * 0.5) + v - d) % 4 === 0 ? lit(scarf, 0.66) : u > cx + 3 ? lit(scarf, 0.85) : scarf)) })
    before(p, q => {
      q.ellipse(cx, hy, 10, 10, (u, v) => ((Math.round(u) * 3 + Math.round(v) * 5) % 11 < 2 ? lit(hair, 1.12) : hair)); q.ellipse(cx, hy - 6, 9, 5.5, hair)
      if (back) { for (const u of [-1, 1]) q.ellipse(cx + u * 10, hy + 1, 1.8, 2.6, skin); return }
      q.poly([[cx - 8, hy - 7], [cx + 8, hy - 7], [cx + 8, hy + 2], [cx + 5, hy + 8], [cx - 5, hy + 8], [cx - 8, hy + 2]], (u, v) => (u > cx + 4 ? lit(skin, 0.78) : v < hy - 4 ? lit(skin, 1.15) : skin)); for (const u of [-1, 1]) q.ellipse(cx + u * 10, hy + 1, 1.8, 2.6, lit(skin, 0.9))
      q.poly([[cx - 8, hy + 3], [cx - 5, hy + 5], [cx + 5, hy + 5], [cx + 8, hy + 3], [cx + 6, hy + 10], [cx, hy + 12], [cx - 6, hy + 10]], (u, v) => ((Math.round(u) * 3 + Math.round(v) * 5) % 11 < 2 ? lit(hair, 1.12) : hair))
      for (const u of [-1, 1]) { const x = u < 0 ? cx - 6 : cx + 2; q.rect(x, hy - 3, 4, 2, hair); q.rect(u < 0 ? x + 3 : x, hy - 2, 1, 2, hair); q.rect(x, hy - 1, 4, 2, WHITE); q.rect(x + 1, hy - 1, 2, 2, INK) }
      q.ellipse(cx, hy + 2.5, 2.8, 2.6, lit(skin, 1.15)); q.rect(cx - 3, hy + 7, 6, 1, INK); q.set(cx - 4, hy + 8, INK); q.set(cx + 3, hy + 8, INK); q.rect(cx - 2, hy + 8, 4, 1, hex('#b87058'))
    })
    before(p, q => { q.rect(cx - 10, hy - 7, 20, 2, hex('#6a4424')); if (!back) { q.rect(cx - 1, hy - 7, 2, 2, BRONZE); glass(q, cx - 4.5, hy - 7, 4.4); glass(q, cx + 4.5, hy - 7, 4.4) } })
    if (!back) { before(p, q => pipe(q, cx - 3, hy + 8, -1)); arms(); load(); for (const u of [-1, 1]) before(p, q => fist(q, cx + u * 20, 52 + d, u > 0 ? 0.85 : 1)) }
  }, spark(p, view, step) {
    if (view === 'back') return
    const side = view === 'side', x = side ? 56 : 24, y = (side ? 17 : 16) + sink(step)
    for (let i = 0; i < 3; i++) { const t = (step + i * 1.4) % 4; p.rect(x + Math.sin(t * 2 + i) * 1.6, y - t * 2.6, 2, 1, hex('#d8d4cc')) }
  } },

  /** Nineteen, a captain, and sure of both: black hair over one eye, bare brown shoulders over violet sleeves, a dark green coat with flowers on the hem and a sash of other people's medals, a sword nearly as tall as she is used for leaning on, and a white monkey on her shoulder who is counting your coins. */
  kariZevSkyshipRaider: { w: 76, h: 80, body: 54, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', s = legs(step), d = sink(step), w = [0, 1.5, 0, -1.5][step % 4], foot = 78, e = back ? -1 : 1, cx = 36, X = (u: number) => cx + e * u, top = 35 + d, hy = 23 + d
    const skin = hex('#a86a44'), black = hex('#241e2c'), sheen = hex('#4a4660'), violet = hex('#7c3088'), coat = hex('#1d4640'), night = hex('#1e2a30'), pink = hex('#e878a0'), strap = hex('#6a3424'), red = hex('#9c3830'), silver = hex('#d4d8e0'), fur = hex('#d8d4d0'), old = hex('#a88a58')
    const petals = (q: Pixels, a: Pt, b: Pt) => { const n = Math.round(Math.hypot(b[0] - a[0], b[1] - a[1]) / 2.5); for (let i = 0; i <= n; i++) { const x = a[0] + ((b[0] - a[0]) * i) / n, y = a[1] + ((b[1] - a[1]) * i) / n; q.rect(x, y, i % 2 ? 1 : 2, i % 2 ? 1 : 2, i % 2 ? hex('#f4d8a0') : pink) } }
    const boot = (q: Pixels, x: number, lift: number, k = 1, h = x) => { const f = foot - lift; q.poly([[h - 5, f - 22], [h + 5, f - 22], [x + 4, f - 8], [x - 4, f - 8]], (u, v) => lit((Math.round(u) + Math.round(v * 0.5)) % 5 === 0 ? lit(violet, 0.7) : violet, k)); q.rect(x - 3, f - 9, 6, 7, lit(strap, k)); q.rect(x - 4, f - 9, 8, 2, lit(hex('#8a4a30'), k)); q.rect(x - 3, f - 3, side ? 8 : 6, 3, lit(black, k)) }
    // Held by the grip with its point to the ground: a pommel above the fist, and below it a guard like a pair of horns.
    const sword = (q: Pixels, x: number, y: number, tx: number, ty: number) => { bar(q, [x, y + 4], [tx, ty], 3.6, u => (u < (x + tx) / 2 - 0.5 ? WHITE : hex('#a8b0bc')), 2); bar(q, [x, y - 6], [x, y + 3], 2.2, strap); q.ellipse(x, y - 7, 2, 2, old); rope(q, [[x - 6, y + 1], [x - 4, y + 5], [x, y + 4], [x + 4, y + 5], [x + 6, y + 1]], 2.4, old, 2.4); q.rect(x - 1, y + 4, 2, 2, SHEEN) }
    const fist = (q: Pixels, x: number, y: number) => { q.ellipse(x, y, 2.8, 2.5, skin); q.rect(x - 1, y - 2, 3, 1, lit(skin, 1.25)) }
    const sleeve = (q: Pixels, a: Pt, b: Pt, c: Pt, k = 1) => { limb(q, [a, b], 4.6, lit(skin, k)); const m: Pt = [a[0] + (b[0] - a[0]) * 0.45, a[1] + (b[1] - a[1]) * 0.45]; limb(q, [m, b, c], 6, lit(violet, k), 5.6); petals(q, [m[0] - 3, m[1]], [m[0] + 2, m[1] + 0.5]); const t: Pt = [b[0] + (c[0] - b[0]) * 0.6, b[1] + (c[1] - b[1]) * 0.6]; bar(q, t, c, 6, lit(night, k), 5) }
    const monkey = (q: Pixels, x: number, y: number, dir: number, face: boolean, look = dir) => {
      rope(q, [[x + dir * 3, y + 5], [x + dir * 8, y + 10 + w], [x + dir * 7, y + 18], [x + dir * 11 + w, y + 22]], 2.6, lit(fur, 0.8), 2); q.ellipse(x, y + 2, 5, 6, ball(fur, x, y + 2, 5, 6)); limb(q, [[x + dir * 2, y + 1], [x + dir * 4, y + 5], [x + dir * 1, y + 8]], 2.6, lit(fur, 0.86)); q.rect(x - 3, y + 7, 3, 2, hex('#4a4044'))
      const k = x + dir * 2, v = y - 7 + (step === 1 ? -1 : 0); q.ellipse(k, v, 5, 4.6, ball(fur, k, v, 5, 4.6)); for (const u of [-5, 5]) q.ellipse(k + u, v + 0.5, 1.8, 1.9, hex('#8a7470')); q.rect(k - 1, v - 6, 2, 2, fur)
      if (face) { q.ellipse(k + look, v + 1, 3.3, 3, hex('#5c4a50')); for (const u of [-1, 1]) { q.rect(k + look + u * 1.5 - 0.5, v, 1, 1, hex('#ffd860')) } q.rect(k + look - 1, v + 3, 2, 1, hex('#c89a8c')); q.rect(k + look - 3, v - 2, 6, 1, WHITE) }
    }
    if (side) {
      before(p, q => boot(q, cx - 1 - s * 7, s < 0 ? 2 : 0, 0.7, cx)); before(p, q => sleeve(q, [cx + 2, top + 2], [cx + 9, top + 9], [cx + 15 + s, top + 11], 0.8)); before(p, q => boot(q, cx - 1 + s * 7, s > 0 ? 2 : 0, 1, cx))
      before(p, q => { q.poly([[cx - 6, top + 15], [cx + 5, top + 15], [cx + 6 + s, top + 22], [cx + 1, top + 31], [cx - 10 - Math.abs(s) * 3, top + 34 + w * 0.5]], (x) => (x < cx - 5 ? lit(coat, 1.25) : coat)); petals(q, [cx - 9 - Math.abs(s) * 3, top + 32 + w * 0.5], [cx, top + 29]) })
      before(p, q => { q.poly([[cx - 6, top], [cx + 4, top], [cx + 7, top + 7], [cx + 5, top + 17], [cx - 6, top + 17]], slab(night, cx - 6, 12)); q.poly([[cx - 1, top + 1], [cx + 4, top + 1], [cx + 5, top + 13], [cx, top + 14]], red); for (const v of [3, 6, 9, 12]) q.rect(cx + 1, top + v, 3, 1, hex('#f0c460')); q.rect(cx - 6, top + 14, 12, 3, strap); q.rect(cx + 2, top + 13, 4, 5, silver); q.rect(cx + 3, top + 14, 2, 3, strap) })
      before(p, q => { q.rect(cx - 2, hy + 7, 5, 6, lit(skin, 0.78)); q.ellipse(cx + 1, hy, 8, 8.6, skin); q.poly([[cx + 2, hy - 4], [cx + 9, hy - 3], [cx + 9, hy + 1], [cx + 11, hy + 3], [cx + 9, hy + 4], [cx + 9, hy + 7], [cx + 5, hy + 9], [cx, hy + 7]], skin); q.rect(cx + 5, hy - 1, 3, 1, black); q.rect(cx + 6, hy, 2, 3, WHITE); q.rect(cx + 7, hy, 1, 3, INK); q.line(cx + 6, hy + 6, cx + 8, hy + 5, hex('#8a3430')) })
      before(p, q => { q.poly([[cx + 8, hy - 3], [cx + 9, hy - 8], [cx + 2, hy - 12], [cx - 5, hy - 10], [cx - 9, hy - 3], [cx - 8, hy + 6], [cx - 5 + w * 0.5, hy + 11], [cx - 1, hy + 6], [cx + 1, hy - 1]], (x, y) => ((x * 2 + y + 90) % 9 < 1.5 && y < hy ? sheen : black)); q.ellipse(cx + 1, hy + 3, 1.3, 1.6, lit(skin, 0.85)); q.rect(cx, hy + 5, 1, 3, SHEEN) }); before(p, q => monkey(q, cx - 9, top - 5, -1, true, 1))
      const hx = cx + 13 + s * 2, y = top + 13
      before(p, q => sword(q, hx, y, hx + 2 + s * 3, foot - (s > 0 ? 3 : 0))); before(p, q => sleeve(q, [cx, top + 3], [cx + 4 + s, top + 11], [hx - 2, y])); before(p, q => fist(q, hx, y)); return
    }
    const hx = X(18), y = top + 13 - s, armed = () => { before(p, q => sword(q, hx, y, hx + e * (1 + s), foot - (s > 0 ? 3 : 0))); before(p, q => sleeve(q, [X(8), top + 3], [X(15), top + 9], [X(18), y], back ? 1 : 0.88)); before(p, q => fist(q, hx, y)) }, free = () => { before(p, q => sleeve(q, [X(-8), top + 3], [X(-15), top + 11 + s * 0.5], [X(-9), top + 17])); if (!back) before(p, q => fist(q, X(-8), top + 17)) }
    if (back) { free(); armed() }
    before(p, q => boot(q, cx - 5, s > 0 ? 3 : 0)); before(p, q => boot(q, cx + 5, s < 0 ? 3 : 0, 0.85))
    for (const u of back ? [1] : [1, -1]) before(p, q => { const k = s * 0.8; if (back) { q.poly([[cx - 8, top + 15], [cx + 8, top + 15], [cx + 12 + k, top + 33], [cx, top + 35], [cx - 12 + k, top + 33]], slab(coat, cx - 12, 24)); petals(q, [cx - 10 + k, top + 31], [cx + 9 + k, top + 31]); q.line(cx, top + 18, cx, top + 30, night); return } q.poly([[cx + u * 1, top + 15], [cx + u * 8, top + 15], [cx + u * 13 + k, top + 33], [cx + u * 7 + k, top + 34]], lit(coat, u > 0 ? 0.85 : 1.15)); petals(q, [cx + u * 7 + k - 1, top + 31], [cx + u * 11 + k - 1, top + 31]) })
    before(p, q => {
      q.poly([[cx - 8, top + 1], [cx + 8, top + 1], [cx + 8, top + 8], [cx + 6, top + 13], [cx + 8, top + 18], [cx - 8, top + 18], [cx - 6, top + 13], [cx - 8, top + 8]], slab(night, cx - 8, 16)); q.rect(cx - 8, top + 14, 16, 3, strap)
      if (back) { q.line(cx - 7, top + 3, cx + 6, top + 13, strap, 2); return }
      q.poly([[cx - 5, top], [cx, top], [cx - 2, top + 12], [cx - 6, top + 12]], coat); q.poly([[cx + 2, top + 1], [cx + 7, top + 1], [cx + 7, top + 12], [cx + 3, top + 13]], red); for (const v of [3, 6, 9]) { q.rect(cx + 3, top + v, 4, 1, hex('#f0c460')); q.rect(cx + 4, top + v + 1, 1, 1, SHEEN) }
      q.line(cx - 6, top + 12, cx + 5, top + 8, hex('#8a4a30'), 2); q.rect(cx - 3, top + 13, 6, 5, silver); q.rect(cx - 1, top + 14, 3, 3, strap)
    })
    if (!back) { free(); armed() }
    const pet = () => before(p, q => monkey(q, X(15), top - 6, e, !back))
    before(p, q => { q.poly([[cx - 9, top + 3], [cx - 4, top - 1], [cx + 4, top - 1], [cx + 9, top + 3], [cx + 6, top + 3], [cx - 6, top + 3]], skin); q.rect(cx - 3, top - 4, 6, 5, lit(skin, 0.76)); if (!back) q.line(cx - 5, top + 2, cx + 4, top + 2, old) }); pet()
    before(p, q => {
      if (back) { q.ellipse(cx, hy - 1, 9.4, 10, (x, v) => ((Math.round(x) * 2 + Math.round(v) + 90) % 9 < 2 && v < hy ? sheen : black)); q.poly([[cx - 8, hy + 2], [cx + 8, hy + 2], [cx + 7, hy + 9], [cx + 2, hy + 11], [cx - 6 + w * 0.4, hy + 13]], black); return }
      q.ellipse(cx, hy, 8, 8.6, skin); q.poly([[cx - 8, hy + 1], [cx + 8, hy + 1], [cx + 4, hy + 9], [cx, hy + 10], [cx - 4, hy + 9]], x => (x > cx + 4 ? lit(skin, 0.8) : skin))
      for (const u of [-1, 1]) { const x = u < 0 ? cx - 6 : cx + 2; q.rect(x, hy - 2, 4, 1, black); q.rect(x, hy, 4, 1, black); q.rect(x, hy + 1, 4, 2, WHITE); q.rect(x + 1, hy + 1, 2, 2, hex('#4a2a1c')) }
      q.rect(cx - 1, hy + 4, 2, 1, lit(skin, 0.7)); q.line(cx - 2, hy + 7, cx + 1, hy + 7, hex('#8a3430')); q.set(cx + 2, hy + 6, hex('#8a3430'))
    })
    if (back) return
    // Hair swept across from the parting to fall over one side, and a loose lock down the other.
    before(p, q => { q.poly([[cx - 4, hy - 7], [cx - 7, hy - 3], [cx - 7, hy + 5], [cx - 9 + w * 0.4, hy + 15], [cx - 6 + w * 0.4, hy + 21], [cx - 11, hy + 12], [cx - 11, hy - 2], [cx - 8, hy - 9], [cx - 1, hy - 12], [cx + 6, hy - 11], [cx + 11, hy - 5], [cx + 12, hy + 4], [cx + 9 + w * 0.3, hy + 9], [cx + 7, hy + 3], [cx + 7, hy - 1], [cx + 1, hy - 4]], (x, v) => ((Math.round(x) * 2 - Math.round(v) * 2 + 120) % 11 < 2 && v < hy + 2 ? sheen : black)); q.rect(cx - 8, hy + 5, 1, 3, SHEEN) })
  } },
} satisfies Record<string, Beast>
