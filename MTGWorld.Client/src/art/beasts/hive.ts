import { type Fill, hex, lit, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, GOLD, INK, legs, orb, sink, WHITE } from './tools.ts'

type Pt = [number, number]
const taper = (p: Pixels, at: [number, number, number][], f: Fill) => at.forEach(([x, y, r], i) => {
  const [u, v, q] = at[i - 1] ?? [x, y, r], n = Math.max(1, Math.ceil(Math.hypot(x - u, y - v)))
  for (let k = 0; k <= n; k++) { const t = k / n; p.ellipse(u + (x - u) * t, v + (y - v) * t, q + (r - q) * t, q + (r - q) * t, f) }
})
const before = (p: Pixels, draw: (q: Pixels) => void) => {
  const q = new Pixels(p.w, p.h), own = new Pixels(p.w, p.h)
  draw(q); own.data.set(q.data); q.outline()
  for (let y = 0; y < q.h; y++) for (let x = 0; x < q.w; x++) if (own.solid(x, y) || (q.solid(x, y) && p.solid(x, y))) { const k = (y * q.w + x) * 4; p.set(x, y, [q.data[k], q.data[k + 1], q.data[k + 2]]) }
}

const SHELL = hex('#8d4a86'), PLATE = hex('#c97a4a'), BONE = hex('#f4e6c4'), RUST = hex('#8a3230'), SAC = hex('#f0c080'), EYE = hex('#ffe04a')
/** A gem of each color, as whoever wants her has to pay all five. */
const FIVE: RGB[] = [hex('#fff6d8'), hex('#5ab4f0'), hex('#6a5a78'), hex('#f0583a'), hex('#62c25a')]

export const HIVE = {
  /** A great armored thing that goes on her own coils, under a crest like a crown, with scythes folded as a lady folds her hands, and rather a lot of eggs. */
  sliverQueen: { w: 104, h: 92, body: 40, glow: 0.1, paint(p, view, step) {
    const s = legs(step), d = sink(step), cx = 52, back = view === 'back', side = view === 'side', e = side ? 1 : 0
    const ringed = (q: Pixels, at: [number, number, number][], f: RGB) => { taper(q, at, f); at.slice(1).forEach(([x, y, r], i) => { const [u, v, o] = at[i], n = Math.max(1, Math.round(Math.hypot(x - u, y - v) / 5)); for (let k = 0; k < n; k++) { const t = k / n, a = u + (x - u) * t, b = v + (y - v) * t, m = o + (r - o) * t; q.ellipse(a, b, m, m, ball(lit(f, 0.94 + (k % 2) * 0.14), a, b, m, m)) } }) }
    const egg = (q: Pixels, x: number, y: number, n: number) => { orb(q, x, y, 4.6, 5.6, SAC); q.ellipse(x - 1, y - 2, 1.6, 2, lit(SAC, 1.3)); q.ellipse(x + 0.6, y + 1.4 + (step === n % 4 ? 0.6 : 0), 1.6, 1.8, lit(RUST, 1.2)) }
    const scythe = (q: Pixels, g: number, high: number, tone: number) => {
      const x = cx + g * (side ? 10 : 15), y = 44 + d + high, up = g * s
      orb(q, x, y, 6.4, 6, lit(PLATE, tone)); taper(q, [[x, y, 4.2], [x + g * 13, y - 9 - up, 3.2]], lit(PLATE, tone)); orb(q, x + g * 13, y - 9 - up, 4, 4, lit(PLATE, tone * 1.1))
      q.poly([[x + g * 10, y - 11 - up], [x + g * 17, y - 10 - up], [x + g * 18, y + 6 - up], [x + g * 9, y + 21 - up], [x + g * 11, y + 5 - up]], lit(BONE, tone)); q.line(x + g * 16, y - 6 - up, x + g * 16, y + 6 - up, lit(BONE, tone * 0.78), 2)
    }
    // Her coils, and the eggs among them.
    if (side) { ringed(p, [[8, 74, 2], [18, 80, 4], [32, 82, 7], [50, 80, 10], [62, 73, 10], [58, 62 + d, 10]], SHELL); for (const [x, y] of [[8, 74], [6, 70]]) p.poly([[x, y - 3], [x - 5, y - 12 - s], [x + 4, y - 1]], BONE) }
    else { ringed(p, [[cx - 40, 72 - s, 2], [cx - 32, 79, 4.4], [cx - 14, 83, 8], [cx + 12, 83, 9], [cx + 28, 78, 8], [cx + 20, 70, 9], [cx, 66 + d, 11]], SHELL); p.poly([[cx - 40, 74 - s], [cx - 45, 60 - s], [cx - 36, 71 - s]], BONE); p.poly([[cx - 38, 73 - s], [cx - 36, 61 - s], [cx - 33, 74 - s]], lit(BONE, 0.84)) }
    if (!back) for (const [i, [x, y]] of ([[-26, 83], [-18, 85], [22, 86], [31, 84], [27, 78]] as Pt[]).entries()) if (!side || x < 0) egg(p, cx + x, y, i)
    if (!back || side) scythe(p, side ? 1 : -1, side ? -3 : 0, side ? 0.72 : 1)
    // Ribs, like a high collar.
    for (const g of side ? [-1] : [-1, 1]) for (const [v, k] of [[60, 15], [52, 20], [43, 24]]) p.poly([[cx + g * 5, v - 4 + d], [cx + g * k, v - 9 + d - s * g], [cx + g * 5, v + 4 + d]], lit(BONE, g < 0 ? 0.98 : 0.8))
    ringed(p, [[cx + e * 6, 66 + d, 11], [cx, 56 + d, 10], [cx, 46 + d, 11], [cx + e * 4, 36 + d, 10]], SHELL)
    if (!back) {
      const u = cx + e * 7; p.poly([[u - 6, 40 + d], [u + 6, 40 + d], [u + 7, 54 + d], [u + 4, 70 + d], [u - 4, 70 + d], [u - 7, 54 + d]], PLATE); for (let i = 0; i < 7; i++) p.rect(u - 6, 43 + i * 4 + d, 12, 1, lit(PLATE, 0.6))
      // Her five stones.
      FIVE.forEach((c, i) => { const y = 42 + i * 5.4 + d; p.ellipse(u, y, 2.6, 2.4, INK); p.ellipse(u, y, 1.8, 1.7, c); p.set(u - 1, y - 1, WHITE) })
    } else for (let i = 0; i < 6; i++) p.poly([[cx - 4, 38 + i * 6 + d], [cx, 32 + i * 6 + d], [cx + 4, 38 + i * 6 + d]], BONE)
    before(p, q => {
      const x = cx + e * 9, y = 26 + d
      // The crest: a fan of horns, the middle ones the tallest.
      const horns: [number, number, number][] = side ? [[-2, -16, 0.9], [-12, -17, 1], [-22, -13, 0.86], [-28, -5, 0.76]] : [[-25, -9, 0.95], [-17, -18, 1], [-6, -24, 1.04], [6, -24, 0.95], [17, -18, 0.86], [25, -9, 0.76]]
      for (const [u, v, t] of horns) { const w = 3.4, a = Math.atan2(v, u), nx = -Math.sin(a) * w, ny = Math.cos(a) * w; q.poly([[x + nx, y + ny], [x - nx, y - ny], [x + u + (s ? Math.sign(u) : 0), y + v]], lit(BONE, t)); q.ellipse(x + u * 0.55, y + v * 0.55, 2, 2, GOLD) }
      if (side) {
        q.poly([[x - 9, y - 1], [x - 4, y - 9], [x + 6, y - 9], [x + 17, y - 3], [x + 29, y + 5], [x + 27, y + 9], [x + 14, y + 7], [x + 3, y + 10], [x - 7, y + 8]], ball(SHELL, x + 4, y - 1, 20, 10))
        q.poly([[x + 6, y + 8], [x + 26, y + 9], [x + 18, y + 13 + s], [x + 6, y + 12]], lit(SHELL, 0.66)); for (let i = 0; i < 6; i++) q.rect(x + 9 + i * 3, y + 7, 1, 3, BONE)
        q.poly([[x + 4, y - 3], [x + 13, y - 1], [x + 11, y + 3], [x + 5, y + 2]], INK); q.rect(x + 7, y - 1, 4, 2, EYE)
      } else {
        q.poly([[x - 11, y - 5], [x, y - 11], [x + 11, y - 5], [x + 12, y + 3], [x + 6, y + 11], [x + 3, y + 19], [x - 3, y + 19], [x - 6, y + 11], [x - 12, y + 3]], ball(SHELL, x, y, 14, 14))
        if (back) { q.line(x, y - 9, x, y + 14, lit(SHELL, 0.7), 2); return }
        for (const g of [-1, 1]) { q.poly([[x + g * 2, y + 1], [x + g * 10, y - 4], [x + g * 9, y + 3], [x + g * 4, y + 5]], INK); q.rect(x + g * 6 - 1, y - 1, 3, 2 + (step === 2 ? -1 : 0), EYE); q.line(x + g * 2, y - 2, x + g * 11, y - 7, lit(SHELL, 0.55), 2) }
        q.rect(x - 4, y + 11, 8, 1, INK); for (const g of [-3, -1, 1, 3]) q.rect(x + g, y + 12, 1, 3, BONE)
      }
    })
    if (side) before(p, q => scythe(q, 1, 3, 1)); else before(p, q => { if (back) scythe(q, -1, 0, 0.9); scythe(q, 1, 0, 0.88) })
  } },
} satisfies Record<string, Beast>
