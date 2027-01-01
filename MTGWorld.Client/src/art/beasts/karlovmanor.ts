import { type Fill, hex, lit, mix, Pixels, type RGB } from '../pixels.ts'
import { type Beast, INK, legs, sink, WHITE } from './tools.ts'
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
  out.push(at[at.length - 1])
  return out
}
/** A rope, horn or tail along a curve, from one thickness to another; `f` may band it along its length. */
const rope = (p: Pixels, at: Pt[], wide: number, end: number, f: RGB | ((t: number, i: number) => RGB)) => { const c = curve(at); c.forEach(([x, y], i) => { const t = i / (c.length - 1), r = Math.max(0.6, (wide + (end - wide) * t) / 2); p.ellipse(x, y, r, r, typeof f === 'function' ? f(t, i) : f) }) }
/** A wing of quills: each from somewhere along the arm to its own tip, the first from the wrist and the last from the shoulder, a darker spine between each and the next. */
const quills = (q: Pixels, arm: Pt[], tips: Pt[], wide: number, f: (t: number, i: number) => RGB, far = 1, m = tips.length * 2 - 1) => {
  const a = curve(arm).reverse(), c = curve(tips, 8)
  for (let i = 0; i < m; i++) {
    const g = i / (m - 1), [x0, y0] = a[Math.round(g * (a.length - 1))], [x1, y1] = c[Math.round(g * (c.length - 1))], k = (i % 2 ? 0.88 : 1) * far, x2 = x0 + (x1 - x0) * k, y2 = y0 + (y1 - y0) * k, l = Math.hypot(x2 - x0, y2 - y0) || 1, nx = -(y2 - y0) / l, ny = (x2 - x0) / l
    for (let j = 0; j <= l; j += 0.5) { const t = j / l, r = (wide / 2) * (t < 0.72 ? 0.75 + t * 0.35 : Math.max(0.12, (1 - t) / 0.28)); for (let v = -r; v <= r; v += 0.5) q.set(x0 + ((x2 - x0) * j) / l + nx * v, y0 + ((y2 - y0) * j) / l + ny * v, v > r - 0.9 ? lit(f(t, i), 0.58) : f(t, i)) }
  }
}
/** Three tones on something round, lit from above and the left, in the colors given. */
const round = (x: number, y: number, rx: number, ry: number, hi: RGB, f: RGB, lo: RGB) => (u: number, v: number): RGB => { const k = ((u - x) / rx) * 0.5 + ((v - y) / ry) * 0.8; return k < -0.4 ? hi : k > 0.42 ? lo : f }
/** The same number for the same question, as good as chance. */
const chance = (i: number) => { const v = Math.sin(i * 127.1 + 3.7) * 43758.5453; return v - Math.floor(v) }
/** A whole wing of feathers: long quills, two rows of shorter ones over them, and the round edge the arm makes. */
const wing = (p: Pixels, arm: Pt[], tips: Pt[], f: (t: number, i: number) => RGB, cover: RGB, edge: RGB, wide = 7) => before(p, q => {
  quills(q, arm, tips, wide, f, 1, 12); quills(q, arm, tips, wide * 0.9, t => mix(cover, f(0.5, 0), t * 0.5), 0.6, 11); quills(q, arm, tips, wide * 0.8, (_, i) => (i % 2 ? edge : lit(edge, 0.93)), 0.34, 10); rope(q, arm, 6, 4.5, edge)
})
/** A thorn, or anything that runs to a point: dark below, light above. */
const thorn = (q: Pixels, [x, y]: Pt, dx: number, dy: number, wide: number, f: RGB) => { bar(q, [x, y], [x + dx, y + dy], wide, f, 0.5); q.line(x, y - wide * 0.3, x + dx * 0.75, y + dy * 0.75 - wide * 0.2, lit(f, 1.35)) }
/** Hair or cloth in long streaks, three tones of it. */
const streaks = (a: RGB, b: RGB, c: RGB, turn = 1.1, lean = 0.25) => (u: number, v: number): RGB => { const g = Math.sin(u * turn + v * lean) * 0.8 + chance(Math.floor(u + v * lean * 0.5)) * 1.1 - 0.5; return g > 0.5 ? a : g < -0.5 ? c : b }
/** A head from the front, with a chin. */
const face = (q: Pixels, x: number, y: number, skin: RGB, shade: RGB, neck = 7) => { q.rect(x - 3, y + 6, 6, neck, shade); q.ellipse(x, y, 8.4, 9, skin); q.poly([[x - 7.5, y + 3], [x + 7.5, y + 3], [x + 3, y + 11], [x - 3, y + 11]], skin); q.rect(x + 6, y, 2, 5, shade) }
/** A head from the side, looking right. */
const profile = (q: Pixels, x: number, y: number, skin: RGB, shade: RGB) => { q.rect(x - 4, y + 6, 6, 7, shade); q.ellipse(x, y, 8, 9, skin); q.poly([[x + 5, y - 2], [x + 10, y + 3], [x + 7.5, y + 4], [x + 7, y + 8], [x + 3, y + 10.5], [x - 4, y + 7]], skin) }
/** A hand with its fingers out, each so far from the palm. */
const hand = (p: Pixels, [x, y]: Pt, fingers: Pt[], f: RGB, big = 2.9, thick = 1.9) => before(p, q => { for (const [u, v] of fingers) bar(q, [x + u * 0.3, y + v * 0.3], [x + u, y + v], thick, f, thick * 0.8); q.ellipse(x, y, big, big, f); q.ellipse(x + 0.6, y + 0.8, big * 0.55, big * 0.5, lit(f, 0.82)) })

/** Murders at Karlov Manor. */
export const KARLOVMANOR = {
  /** The detective: dark hair swept back with gray in it, a full beard and one raised eyebrow, a long blue coat with a tall flared collar and silver tracery, sand-colored lining, and above his open hand a turning globe of pale blue light with the pieces of the case in it. */
  alquistProft: { w: 92, h: 92, body: 52, glow: 0.05, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, x = 46, M = (u: number, y: number): Pt => [x + e * u, y], s = legs(step), d = sink(step), w = [0, 1.6, 0, -1.6][step % 4], foot = 88, hy = 25 + d
    const blue = hex('#2f63a4'), sky = hex('#5b93cf'), navy = hex('#1c3a6c'), ink = hex('#16223e'), silver = hex('#d4dae2'), sand = hex('#cdb58a'), dun = hex('#94794f'), skin = hex('#d9a277'), shade = hex('#a87050'), hair = hex('#3a302e'), gray = hex('#8d8682'), black = hex('#221b1e'), pants = hex('#343446'), boot = hex('#4a3226'), brass = hex('#c89a4a')
    const coat = (at: Pt[], x0: number, k = 1) => before(p, q => q.poly(curve(at, 5), (u, v) => { const g = Math.sin(Math.atan2(u - x0, Math.max(8, v - 30)) * 17); return lit(g > 0.6 ? sky : g < -0.5 ? navy : blue, k) }))
    const leg = (hip: Pt, knee: Pt, toe: Pt, k = 1) => before(p, q => { limb(q, [hip, knee, toe], 7.4, lit(pants, k), 6); bar(q, [knee[0], knee[1] + 3], [toe[0], toe[1] + 1], 7.4, lit(boot, k)); q.rect(toe[0] - 4, knee[1] + 3, 8, 2, lit(boot, k * 1.35)); q.poly([[toe[0] - 4, toe[1]], [toe[0] + 3, toe[1] - 2], [toe[0] + (side ? 8 : 4), toe[1] + 2], [toe[0] + (side ? 8 : 4), toe[1] + 4], [toe[0] - 4, toe[1] + 4]], lit(boot, k)) })
    // A sleeve with a silver arch at the shoulder and a thread of silver that wanders down to the cuff.
    const arm = (at: Pt[], k = 1) => before(p, q => { limb(q, at, 8.6, (u, v) => lit(round(at[1][0], at[1][1] - 5, 9, 11, sky, blue, navy)(u, v), k), 6.6); const [a, b, c] = at; rope(q, [[a[0] - 4, a[1] + 1], [a[0], a[1] - 3], [a[0] + 4, a[1] + 1]], 1.6, 1.6, lit(silver, k)); rope(q, [[a[0], a[1] + 1], [(a[0] + b[0]) / 2 + 2, (a[1] + b[1]) / 2], [b[0] - 1, b[1]], [(b[0] + c[0]) / 2 + 1, (b[1] + c[1]) / 2]], 1, 1, lit(silver, k)); const t = 0.16, m: Pt = [c[0] + (b[0] - c[0]) * t, c[1] + (b[1] - c[1]) * t], n: Pt = [c[0] + (b[0] - c[0]) * 0.34, c[1] + (b[1] - c[1]) * 0.34]; bar(q, m, n, 8, lit(silver, k)) })
    const swept = streaks(hex('#5c5050'), hair, black, 0.9, -0.5)
    if (side) {
      leg([44, 64 + d], [47 - s * 4, 73], [44 - s * 9, foot - 4 - (s > 0 ? 2 : 0)], 0.72)
      arm([[49, 44 + d], [55, 54 + d], [58, 60 + d - s]], 0.72)
      leg([45, 64 + d], [47 + s * 4, 73], [45 + s * 9, foot - 4 - (s < 0 ? 2 : 0)])
      before(p, q => { q.poly([[47, 42 + d], [54, 42 + d], [57, 50 + d], [55, 64 + d], [46, 64 + d]], sand); q.rect(50, 60 + d, 6, 3, boot); q.rect(54, 60 + d, 2, 3, brass) })
      coat([[38, 43 + d], [47, 40 + d], [53, 45 + d], [53, 62 + d], [52, 74], [47 + w, 82], [34 + w, 83], [30 + w, 80], [35, 64 + d]], 45)
      before(p, q => { q.line(53, 47 + d, 53, 63 + d, silver); q.line(53, 63 + d, 48 + w, 81, silver); q.line(47 + w, 81, 33 + w, 82, silver) })
      before(p, q => { profile(q, 48, hy, skin, shade); q.ellipse(45, hy + 1, 2, 2.6, shade); q.rect(52, hy - 1, 4, 1, black); q.rect(53, hy + 1, 2, 2, hex('#4a2c1c')) })
      before(p, q => { q.poly(curve([[44, hy + 3], [50, hy + 5], [56, hy + 4], [56, hy + 8], [53, hy + 12.5], [48, hy + 11], [43, hy + 7]], 4), swept); q.rect(54, hy + 6, 3, 1, hex('#a85c4c')) })
      before(p, q => { q.poly(curve([[56, hy - 6], [57, hy - 11], [48, hy - 12.5], [39, hy - 8], [37, hy - 1], [40, hy + 7], [43, hy + 6], [43, hy - 1], [50, hy - 4]], 4), swept); q.rect(43, hy - 3, 2, 4, gray); q.line(40, hy, 42, hy + 5, gray); q.line(43, hy - 4, 49, hy - 6, gray) })
      before(p, q => { q.poly([[36, 46 + d], [33, 34 + d], [35, 30 + d], [41, 36 + d], [47, 40 + d], [54, 44 + d], [52, 49 + d], [44, 46 + d]], round(43, 40 + d, 10, 9, sky, blue, navy)); q.line(34, 31 + d, 41, 37 + d, silver); q.line(41, 37 + d, 53, 44 + d, silver) })
      arm([[44, 47 + d], [54, 58 + d], [68, 50 + d - s]]); hand(p, [71, 48 + d - s], [[-3, -5], [0, -7], [3, -6], [5, -3]], skin); return
    }
    for (const u of [1, -1]) leg(M(u * 4.5, 64 + d), M(u * 6, 73), M(u * 6.5, foot - 4 - (u * s > 0 ? 3 : 0)), u > 0 ? 0.8 : 1)
    const reach = () => { arm([M(-11, 46 + d), M(-20, 56 + d), M(-25, 47 + d - s)]); const h = M(-26, 45 + d - s); hand(p, h, [[-e * 5, -3], [-e * 3, -6], [0, -7], [e * 3, -5]], skin) }
    const rest = () => { arm([M(11, 46 + d), M(17, 57 + d), M(11, 64 + d + s)], 0.9); before(p, q => { const [a, b] = M(10, 65 + d + s); q.ellipse(a, b, 2.9, 2.7, skin) }) }
    if (back) {
      reach(); rest()
      coat([M(-4, 40 + d), M(-12, 43 + d), M(-11, 60 + d), M(-18 - w, 80), M(-6, 83), M(0, 81), M(6, 83), M(17 - w, 80), M(11, 60 + d), M(12, 43 + d), M(4, 40 + d)], x)
      before(p, q => { q.line(x, 62 + d, x, 80, ink); q.rect(x - 9, 59 + d, 18, 2, navy); q.rect(x - 7, 59 + d, 1, 2, silver); q.rect(x + 6, 59 + d, 1, 2, silver); for (const u of [-1, 1]) { rope(q, [[x + u * 9, 44 + d], [x + u * 5, 49 + d], [x + u * 7, 55 + d], [x + u * 2, 57 + d]], 1, 1, silver); q.line(x + u * 2, 82, x + u * 15, 80, silver) } })
      before(p, q => { q.rect(x - 3, hy + 5, 6, 7, shade); q.ellipse(x - 8, hy + 2, 2, 2.6, shade); q.ellipse(x + 8, hy + 2, 2, 2.6, shade); q.poly(curve([[x - 8, hy + 3], [x - 9, hy - 6], [x - 4, hy - 12], [x + 5, hy - 12], [x + 9, hy - 6], [x + 8, hy + 3], [x + 4, hy + 9], [x - 4, hy + 9], [x - 8, hy + 3]], 4), swept); q.line(x - 7, hy + 1, x - 6, hy + 6, gray); q.line(x + 7, hy + 1, x + 6, hy + 6, gray) })
      before(p, q => { q.poly([[x - 13, 32 + d], [x - 5, 36 + d], [x + 5, 36 + d], [x + 13, 32 + d], [x + 11, 43 + d], [x, 46 + d], [x - 11, 43 + d]], round(x, 39 + d, 13, 8, sky, blue, navy)); q.line(x - 13, 32 + d, x - 5, 36 + d, silver); q.line(x - 5, 36 + d, x + 5, 36 + d, silver); q.line(x + 5, 36 + d, x + 13, 32 + d, silver) }); return
    }
    // The lining, seen between the two halves of the coat.
    p.poly([[x - 10, 58 + d], [x + 10, 58 + d], [x + 14, 79], [x + 7, 80], [x + 5, 68], [x - 5, 68], [x - 7, 80], [x - 15, 79]], dun)
    for (const u of [1, -1]) leg([x + u * 4, 64 + d], [x + u * 5, 73], [x + u * 6.5, foot - 4 - (u * s > 0 ? 3 : 0)], u > 0 ? 0.8 : 1)
    before(p, q => { q.poly([[x - 7, 40 + d], [x + 7, 40 + d], [x + 7, 66 + d], [x - 7, 66 + d]], ink); q.poly([[x - 5, 39 + d], [x + 5, 39 + d], [x + 2, 56 + d], [x - 2, 56 + d]], sand); q.line(x, 44 + d, x, 55 + d, dun); q.rect(x - 7, 61 + d, 14, 3, boot); q.rect(x - 2, 60 + d, 5, 5, brass); q.rect(x - 1, 62 + d, 2, 2, boot) })
    for (const u of [1, -1]) { const k = u > 0 ? 0.9 : 1; coat([[x + u * 5, 41 + d], [x + u * 12, 42 + d], [x + u * 13, 50 + d], [x + u * 11, 60 + d], [x + u * 18 + w, 80], [x + u * 9 + w, 82], [x + u * 8, 70], [x + u * 5, 60 + d], [x + u * 4, 50 + d]], x, k); p.line(x + u * 4.5, 48 + d, x + u * 5.5, 61 + d, silver); p.line(x + u * 5.5, 61 + d, x + u * 9 + w, 81, silver); p.line(x + u * 9 + w, 81, x + u * 17 + w, 79, silver) }
    for (const u of [1, -1]) before(p, q => { q.poly([[x + u * 4, 48 + d], [x + u * 6, 36 + d], [x + u * 14, 28 + d], [x + u * 15, 34 + d], [x + u * 13, 43 + d], [x + u * 8, 47 + d]], u > 0 ? navy : blue); q.poly([[x + u * 3, 50 + d], [x + u * 5, 35 + d], [x + u * 12, 30 + d], [x + u * 9, 42 + d]], u > 0 ? dun : sand); q.line(x + u * 14, 28 + d, x + u * 9, 41 + d, silver); q.line(x + u * 9, 41 + d, x + u * 4, 50 + d, silver) })
    rest(); reach()
    before(p, q => {
      q.ellipse(x - 9, hy + 1, 2, 2.8, skin); q.ellipse(x + 9, hy + 1, 2, 2.8, shade); face(q, x, hy, skin, shade)
      q.poly(curve([[x - 8.5, hy + 1], [x - 6, hy + 5], [x, hy + 4], [x + 6, hy + 5], [x + 8.5, hy + 1], [x + 7.5, hy + 8], [x + 3, hy + 12.5], [x - 3, hy + 12.5], [x - 7.5, hy + 8]], 4), swept); q.rect(x - 2, hy + 7, 5, 1, hex('#b8685a')); q.rect(x - 1, hy + 4, 2, 1, skin)
      for (const l of [x - 6, x + 2]) { q.rect(l, hy, 4, 2, WHITE); q.rect(l + (l < x ? 1 : 0), hy, 2, 2, hex('#4a2c1c')) } q.rect(x - 7, hy - 2, 5, 1, black); q.rect(x + 2, hy - 4, 4, 1, black); q.rect(x + 6, hy - 3, 1, 1, black); q.rect(x - 1, hy + 1, 2, 2, shade)
    })
    before(p, q => { q.poly(curve([[x - 9, hy + 1], [x - 10, hy - 5], [x - 7, hy - 11], [x - 1, hy - 12], [x + 5, hy - 13], [x + 11, hy - 9], [x + 9, hy + 1], [x + 7, hy - 4], [x + 2, hy - 7], [x - 4, hy - 6], [x - 7, hy - 4]], 4), swept); q.poly([[x - 6, hy - 7], [x - 2, hy - 7], [x - 5, hy - 2], [x - 6, hy - 3]], hair); q.line(x - 2, hy - 7, x - 3, hy - 3, hair); for (const u of [-1, 1]) q.rect(u < 0 ? x - 9 : x + 7, hy - 4, 2, 5, gray); q.line(x - 5, hy - 9, x + 1, hy - 11, gray); q.line(x + 2, hy - 9, x + 8, hy - 8, gray) })
  }, spark(p, view, step) {
    const s = legs(step), d = sink(step), [cx, cy]: Pt = view === 'side' ? [74, 27 + d - s] : [view === 'back' ? 74 : 18, 26 + d - s], dim = hex('#4c86c8'), pale = hex('#a8d8f8')
    const ring = (rx: number, ry: number, tilt: number, c: RGB) => { for (let i = 0; i < 64; i++) { if ((i + step * 5) % 22 > 17) continue; const a = (i * Math.PI) / 32, u = Math.cos(a) * rx, v = Math.sin(a) * ry; p.set(cx + u * Math.cos(tilt) - v * Math.sin(tilt), cy + u * Math.sin(tilt) + v * Math.cos(tilt), c) } }
    ring(12, 12, 0, dim); ring(12, 4 + step % 2, 0.9, pale); ring(12, 3.5, -0.7, dim)
    // The pieces: little blocks of a building, which never quite fit.
    for (const [i, u, v] of [[0, -5, -2], [1, 2, -6], [2, 4, 1], [3, -2, 4]]) { const t = Math.sin(step * 1.57 + i * 1.9) * 1.3; p.rect(cx + u, cy + v + t, 5, 3, pale); p.rect(cx + u, cy + v + t, 3, 1, WHITE); p.rect(cx + u + 1, cy + v + t + 3, 5, 1, dim) }
  } },

  /** The killer of the Rakdos carnival: black hair hacked short, a face painted red with a grin of bare teeth from ear to ear, a red collar of thorns, a striped leather vest under a long black coat with a red lining, a curved knife balanced on her fingertips, a notched one held low, and confetti coming down. */
  massacreGirl: { w: 92, h: 92, body: 52, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, x = 45, M = (u: number, y: number): Pt => [x + e * u, y], s = legs(step), d = sink(step), w = [0, 1.8, 0, -1.8][step % 4], foot = 88, hy = 28 + d
    const coal = hex('#3a3044'), black = hex('#1e1826'), soft = hex('#594a62'), red = hex('#c8302a'), wine = hex('#7c1c26'), rose = hex('#ec5a40'), skin = hex('#d99a78'), shade = hex('#a4604c'), tan = hex('#b8845a'), olive = hex('#7a6a42'), moss = hex('#54482e'), iron = hex('#aeb6c2'), gold = hex('#e0a83c'), bone = hex('#fff2d8'), strap = hex('#4a2c20')
    const lick = streaks(hex('#4e4458'), hex('#2a2230'), black, 1.2, 0.4)
    const coat = (at: Pt[], x0: number, k = 1, c: [RGB, RGB, RGB] = [soft, coal, black]) => before(p, q => q.poly(at, (u, v) => { const g = Math.sin(Math.atan2(u - x0, Math.max(8, v - 34)) * 16); return lit(g > 0.62 ? c[0] : g < -0.3 ? c[2] : c[1], k) }))
    const leg = (hip: Pt, knee: Pt, toe: Pt, k = 1, belt = false) => before(p, q => { limb(q, [hip, knee, toe], 7.2, round(knee[0], knee[1] - 4, 7, 12, lit(hex('#9a885a'), k), lit(olive, k), lit(moss, k)), 5.6); if (belt) { q.rect((hip[0] + knee[0]) / 2 - 4, (hip[1] + knee[1]) / 2, 8, 2, strap); q.rect((hip[0] + knee[0]) / 2 - 1, (hip[1] + knee[1]) / 2, 2, 2, iron) } bar(q, [knee[0], knee[1] + 2], [toe[0], toe[1] + 1], 6.4, lit(coal, k), 5); for (const t of [0.35, 0.7]) q.rect(knee[0] + (toe[0] - knee[0]) * t - 3, knee[1] + 1 + (toe[1] - knee[1]) * t, 7, 1, lit(wine, k)); q.poly([[toe[0] - 3, toe[1]], [toe[0] + 3, toe[1] - 1], [toe[0] + (side ? 8 : 3.5), toe[1] + 2], [toe[0] + (side ? 8 : 3.5), toe[1] + 4], [toe[0] - 3, toe[1] + 4]], lit(coal, k)) })
    // A sleeve puffed out in stripes as far as the elbow, tight and dark below it, bangles at the wrist.
    const arm = (at: Pt[], k = 1) => before(p, q => { const [a, b, c] = at; bar(q, b, c, 5.6, lit(coal, k), 4.6); q.ellipse(b[0], b[1], 3, 3, lit(coal, k)); const m: Pt = [(a[0] + b[0]) / 2, (a[1] + b[1]) / 2]; q.ellipse(m[0], m[1], 5.6, 6.2, (u, v) => lit((Math.round(u - (b[0] - a[0]) * (v - a[1]) * 0.06) + 200) % 4 < 2 ? wine : coal, k)); for (const t of [0.72, 0.88]) { const g: Pt = [b[0] + (c[0] - b[0]) * t, b[1] + (c[1] - b[1]) * t]; q.ellipse(g[0], g[1], 2.9, 1.5, gold) } })
    const spiked = (u: number, v: number, o: number) => before(p, q => { for (const [a, b] of [[-2, -7], [3, -6], [7, -2]]) thorn(q, [u + o * a * 0.5, v], o * a, b, 3, iron); q.ellipse(u, v, 5, 3.6, tan); q.rect(u - 3, v + 1, 7, 1, strap) })
    const curved = ([u, v]: Pt, o: number) => before(p, q => { const r = w * 0.7; rope(q, [[u - o * 2, v], [u - o * 7, v + 1 - r * 0.5], [u - o * 11, v + 4 - r]], 3.4, 3, strap); q.ellipse(u - o * 11, v + 4 - r, 2, 2, gold); rope(q, [[u - o * 1, v], [u + o * 6, v - 1 + r * 0.5], [u + o * 12, v - 5 + r], [u + o * 15, v - 10 + r]], 4.6, 0.8, (t: number) => (t > 0.65 ? WHITE : iron)); bar(q, [u - o * 1, v - 3], [u - o * 1, v + 3], 2, gold) })
    const notched = ([u, v]: Pt, a: number, b: number) => before(p, q => { const at = (f: number, o: number): Pt => [u + a * f - b * o, v + b * f + a * o]; bar(q, at(-5, 0), at(2, 0), 3, strap); q.poly([at(2, -3), at(12, -3.5), at(19, 0), at(13, 1), at(12, 3.5), at(10, 1.5), at(8, 3.5), at(6, 1.5), at(2, 3)], iron); q.line(...at(3, -2), ...at(16, -1), WHITE); bar(q, at(2, -4), at(2, 4), 2, gold) })
    const collar = (pts: Pt[][]) => { for (const t of pts) before(p, q => { q.poly(t, red); q.line(...t[0], ...t[1], rose) }) }
    if (side) {
      leg([45, 62 + d], [48 - s * 4, 73], [44 - s * 9, foot - 4 - (s > 0 ? 2 : 0)], 0.72)
      arm([[48, 45 + d], [53, 55 + d], [61, 63 + d - s]], 0.75); notched([62, 64 + d - s], 0.88, -0.47); hand(p, [62, 64 + d - s], [[2, 2]], lit(skin, 0.85), 2.7)
      coat([[38, 58 + d], [48, 58 + d], [46, 74], [34 + w, 84], [25 + w, 80], [33, 70]], 44, 0.95, [red, wine, wine])
      leg([45, 62 + d], [48 + s * 4, 73], [45 + s * 9, foot - 4 - (s < 0 ? 2 : 0)], 1, true)
      before(p, q => { q.poly(curve([[41, 42 + d], [50, 41 + d], [55, 48 + d], [51, 56 + d], [52, 64 + d], [40, 64 + d], [42, 55 + d]], 4), (u) => (Math.floor(u) % 5 < 2 ? red : tan)); q.rect(41, 60 + d, 11, 2, strap); q.rect(49, 60 + d, 2, 2, iron) })
      coat([[39, 43 + d], [46, 41 + d], [47, 52 + d], [46, 62 + d], [43, 74], [34 + w, 85], [30 + w, 80], [24 + w, 84], [22 + w, 76], [33, 65 + d], [38, 54 + d]], 44)
      p.line(46, 50 + d, 45, 62 + d, rose); p.line(45, 62 + d, 35 + w, 83, rose)
      before(p, q => { profile(q, 47, hy, skin, shade); q.poly([[44, hy + 1], [51, hy], [57, hy + 3], [54, hy + 4], [54, hy + 8], [49, hy + 10.5], [42, hy + 6]], red); q.rect(50, hy - 1, 5, 4, red); q.rect(52, hy, 2, 2, WHITE); q.rect(53, hy, 1, 2, INK); q.poly([[43, hy + 2], [47, hy + 5], [55, hy + 5], [54, hy + 9], [47, hy + 9], [43, hy + 6]], bone); for (let i = 0; i < 6; i++) q.rect(44 + i * 2, hy + 3 + Math.min(2, i), 1, 5, wine); q.line(44, hy + 5, 47, hy + 7, wine); q.line(47, hy + 7, 54, hy + 7, wine) })
      before(p, q => { q.poly([[56, hy - 4], [53, hy - 2], [51, hy - 5], [47, hy - 1], [45, hy + 1], [43, hy + 2], [42, hy + 8], [39, hy + 5], [36, hy + 8], [37, hy + 2], [34, hy], [37, hy - 5], [37, hy - 8], [41, hy - 9], [45, hy - 12], [48, hy - 10], [52, hy - 10], [55, hy - 7]], lick); q.ellipse(44, hy + 1, 1.4, 2, skin); q.set(44, hy + 4, gold) })
      collar([[[39, 44 + d], [32, 35 + d], [43, 39 + d]], [[46, 45 + d], [57, 38 + d], [50, 46 + d]], [[38, 46 + d], [37, 38 + d], [45, 41 + d], [52, 44 + d], [50, 48 + d]]])
      const h: Pt = [71, 45 + d - s]; arm([[43, 46 + d], [57, 56 + d], h]); spiked(43, 44 + d, -1); hand(p, h, [[1, -6], [4, -5], [5, -1]], skin, 2.6); curved([h[0] + 2, h[1] - 8], 1); return
    }
    const high = () => { const h = M(-24, 41 + d - s); arm([M(-10, 46 + d), M(-18, 55 + d), h]); hand(p, h, [[-e * 3, -5], [0, -6], [e * 3, -4]], skin, 2.6); curved([h[0] - e, h[1] - 8], back ? -1 : 1) }
    const low = () => { const h = M(17, 67 + d + s); notched(h, e * 0.8, -0.6); arm([M(10, 46 + d), M(17, 56 + d), h], 0.92); hand(p, h, [[e, 3]], skin, 2.7) }
    for (const u of [1, -1]) leg(M(u * 4, 63 + d), M(u * 6 - 1, 73), M(u * 7 - 1, foot - 4 - (u * s > 0 ? 3 : 0)), u > 0 ? 0.82 : 1, u < 0 && !back)
    if (back) {
      high(); low()
      coat([[x - 9, 43 + d], [x + 9, 43 + d], [x + 10, 50 + d], [x + 7, 58 + d], [x + 15, 76], [x + 18 + w, 84], [x + 12 + w, 80], [x + 7 + w, 85], [x + 2, 80], [x, 66 + d], [x - 2, 80], [x - 7 + w, 85], [x - 11 + w, 80], [x - 17 + w, 84], [x - 15, 76], [x - 7, 58 + d], [x - 10, 50 + d]], x)
      before(p, q => { q.line(x, 47 + d, x, 66 + d, wine); q.rect(x - 7, 58 + d, 14, 2, strap); q.rect(x - 1, 58 + d, 3, 2, iron) }); for (const u of [-1, 1]) spiked(x + u * 11, 45 + d, u)
      before(p, q => { q.rect(x - 3, hy + 5, 6, 8, shade); q.poly([[x - 9, hy + 6], [x - 11, hy], [x - 8, hy - 4], [x - 9, hy - 7], [x - 5, hy - 9], [x - 2, hy - 12], [x + 2, hy - 10], [x + 6, hy - 10], [x + 8, hy - 8], [x + 11, hy - 6], [x + 9, hy - 1], [x + 11, hy + 4], [x + 8, hy + 6], [x + 6, hy + 11], [x + 2, hy + 8], [x - 1, hy + 12], [x - 4, hy + 8], [x - 7, hy + 10]], lick) })
      collar([[[x - 10, 46 + d], [x - 16, 34 + d], [x - 3, 42 + d]], [[x + 3, 42 + d], [x + 16, 34 + d], [x + 10, 46 + d]], [[x - 10, 47 + d], [x - 6, 38 + d], [x - 2, 42 + d], [x, 38 + d], [x + 2, 42 + d], [x + 6, 38 + d], [x + 10, 47 + d]]]); return
    }
    p.poly([[x - 9, 56 + d], [x + 9, 56 + d], [x + 15 + w, 82], [x + 9, 80], [x + 5, 66], [x - 5, 66], [x - 9, 80], [x - 15 + w, 82]], wine)
    for (const u of [1, -1]) leg([x + u * 4, 63 + d], [x + u * 5 - 1, 73], [x + u * 7 - 1, foot - 4 - (u * s > 0 ? 3 : 0)], u > 0 ? 0.82 : 1, u < 0)
    before(p, q => { q.poly(curve([[x - 8, 42 + d], [x + 8, 42 + d], [x + 9, 49 + d], [x + 4.5, 55 + d], [x + 7.5, 64 + d], [x - 7.5, 64 + d], [x - 4.5, 55 + d], [x - 9, 49 + d]], 4), (u, v) => { const k = Math.abs(u - x + 0.5); return v > 60 + d ? olive : k < 1 ? strap : k > 2 && k < 4 ? red : k > 6 && k < 8 ? red : u > x + 4 ? lit(tan, 0.8) : tan }); q.rect(x - 7, 59 + d, 14, 3, strap); q.rect(x - 2, 59 + d, 4, 3, iron); for (const v of [46, 50, 54]) q.rect(x - 1, v + d, 2, 1, gold) })
    for (const u of [1, -1]) { coat([[x + u * 7, 43 + d], [x + u * 11, 45 + d], [x + u * 10, 54 + d], [x + u * 9, 60 + d], [x + u * 15, 74], [x + u * 19 + w, 84], [x + u * 13 + w, 81], [x + u * 10 + w, 85], [x + u * 9, 74], [x + u * 6, 60 + d], [x + u * 7, 52 + d]], x, u > 0 ? 0.9 : 1); p.line(x + u * 7, 50 + d, x + u * 7, 61 + d, rose); p.line(x + u * 7, 61 + d, x + u * 10 + w, 84, rose) }
    low(); high(); p.rect(x - 3, hy + 6, 6, 10, shade); p.rect(x + 1, hy + 6, 2, 10, hex('#8a4c3c')); for (const u of [-1, 1]) spiked(x + u * 11, 45 + d, u)
    collar([[[x - 3, 48 + d], [x - 16, 34 + d], [x - 11, 46 + d]], [[x + 3, 48 + d], [x + 16, 34 + d], [x + 11, 46 + d]], [[x - 2, 49 + d], [x - 9, 38 + d], [x - 8, 47 + d]], [[x + 2, 49 + d], [x + 9, 38 + d], [x + 8, 47 + d]]])
    before(p, q => {
      face(q, x, hy, skin, shade, 6); q.poly([[x - 8, hy - 1], [x + 8, hy - 1], [x + 8, hy + 4], [x + 3, hy + 11], [x - 3, hy + 11], [x - 8, hy + 4]], (u) => (u > x + 5 ? hex('#98222a') : red))
      for (const u of [-1, 1]) { const l = u < 0 ? x - 6 : x + 2; q.rect(l, hy, 4, 2, WHITE); q.rect(l + 1, hy, 2, 2, INK); q.rect(l, hy - 1, 4, 1, black); q.rect(u < 0 ? l - 1 : l + 4, hy - 2, 1, 2, black) } q.rect(x - 1, hy + 3, 2, 1, wine)
      q.poly([[x - 8, hy + 3], [x - 4, hy + 5], [x + 4, hy + 5], [x + 8, hy + 3], [x + 5, hy + 8.5], [x, hy + 9.5], [x - 5, hy + 8.5]], bone); for (let u = -6; u <= 6; u += 2) q.rect(x + u, hy + 4, 1, 5 - Math.abs(u) * 0.25, wine); q.line(x - 7, hy + 5, x - 4, hy + 7, wine); q.line(x - 4, hy + 7, x + 3, hy + 7, wine); q.line(x + 3, hy + 7, x + 6, hy + 5, wine)
    })
    before(p, q => q.poly([[x - 7, hy + 9], [x - 11, hy + 8], [x - 10, hy + 4], [x - 12, hy + 2], [x - 10, hy - 6], [x - 6, hy - 10], [x - 2, hy - 10], [x, hy - 13], [x + 2, hy - 10], [x + 7, hy - 10], [x + 10, hy - 6], [x + 12, hy + 1], [x + 10, hy + 4], [x + 12, hy + 8], [x + 7, hy + 9], [x + 8, hy + 4], [x + 7, hy - 2], [x + 4, hy - 4], [x + 2, hy - 2], [x, hy - 5], [x - 3, hy - 2], [x - 5, hy - 5], [x - 7, hy - 1]], lick))
  }, spark(p, _view, step) {
    const c = [hex('#e8483a'), hex('#4cc08a'), hex('#f6cc4a'), hex('#9a6cd8'), hex('#f4efe4'), hex('#5aa4e0')]
    for (let i = 0; i < 18; i++) { const u = 3 + ((chance(i) * 86 + Math.sin(step * 1.57 + i) * 2 + 86) % 86), v = 4 + ((chance(i + 50) * 80 + step * 20) % 80); if (Math.abs(u - 45) < 13 && v > 10) continue; if ((i + step) % 2) p.rect(u, v, 2, 1, c[i % 6]); else p.rect(u, v, 1, 2, c[i % 6]) }
  } },

  /** The boss of the goblins come up in the world: upright and pleased with himself, a crown of iron shards, a black beard round a great grin, a red waistcoat with embroidered lapels and thorns on its shoulders, torn white sleeves, a chain of fangs, and one clawed hand held out for you to kiss the ring while the other waves a handkerchief. */
  krenkoBaron: { w: 104, h: 92, body: 46, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, x = 52, M = (u: number, y: number): Pt => [x + e * u, y], s = legs(step), d = sink(step), w = [0, 1.8, 0, -1.8][step % 4], foot = 89, hy = 31 + d
    const skin = hex('#8a8f55'), hi = hex('#bcbd80'), lo = hex('#55593a'), line = hex('#33361f'), pink = hex('#a83c3c'), tooth = hex('#f6ecc8'), iron = hex('#8f98a4'), shine = hex('#dde4ec'), dark = hex('#4a515c'), red = hex('#b02430'), scarlet = hex('#d84440'), wine = hex('#701824'), lace = hex('#f0b08c'), white = hex('#f2ede0'), linen = hex('#b9b3a6'), black = hex('#2c2730'), coal = hex('#45404c'), khaki = hex('#b4a468'), buff = hex('#d8cc90'), mud = hex('#7c6c40'), gold = hex('#f0c040')
    const flesh = (a: number, b: number, rx: number, ry: number, k = 1): Fill => (u, v) => lit(round(a, b, rx, ry, hi, skin, lo)(u, v), k)
    const leg = (at: Pt[], k = 1, o = 1) => before(p, q => { limb(q, at, 9, lit(coal, k), 6.5); const [a, b] = at[2]; bar(q, [at[1][0], at[1][1] + 2], [a, b], 7, lit(iron, k), 6); q.poly([[a - 4, b - 1], [a + 4, b - 1], [a + 5 + o * 4, b + 4], [a - 5 + o * 2, b + 4]], lit(skin, k)); for (const u of [-1, 2, 5]) q.rect(a + o * u, b + 2, 1, 2, lit(tooth, k)) })
    // A sleeve that was white and whole once: full at the elbow, and rags from there on.
    const sleeve = (at: Pt[], k = 1) => before(p, q => { const [a, b, c] = at; limb(q, [b, c], 6, flesh(c[0], c[1], 8, 8, k), 5); limb(q, [a, b], 10, (u, v) => lit(Math.sin(u * 0.9 + v * 0.6) > 0.5 ? linen : white, k), 11); for (let i = 0; i < 4; i++) { const t = 0.15 + i * 0.16, m: Pt = [b[0] + (c[0] - b[0]) * t, b[1] + (c[1] - b[1]) * t]; bar(q, m, [m[0] + (i % 2), m[1] + 7 + chance(i) * 5 + w * 0.5], 3.4, lit(i % 2 ? linen : white, k), 0.8) } })
    const claws = (at: Pt, f: Pt[], k = 1) => { hand(p, at, f, lit(skin, k), 3.8, 2.6); for (const [u, v] of f) p.rect(at[0] + u - 0.5, at[1] + v - 0.5, 2, 2, lit(tooth, k * 0.95)) }
    const kiss = (at: Pt, o: number) => { const [a, b] = at; before(p, q => { bar(q, [a - o * 5, b - 1], [a - o * 1, b], 9, red, 8); q.line(a - o * 2, b - 4, a - o * 1, b + 4, scarlet) }); claws([a + o * 2, b + 1], [[o * 8, 2], [o * 7, 5], [o * 4, 7], [o * 1, 7]]); p.rect(a + o * 5 - 1, b + 2, 3, 3, gold); p.set(a + o * 5, b + 2, WHITE); p.set(a + o * 5, b + 3, scarlet) }
    const hanky = ([a, b]: Pt, o: number) => before(p, q => { q.poly([[a - 3, b], [a + 3, b], [a + o * 3 + 4 + w, b + 11], [a + o * 2 + w, b + 15], [a + w * 1.5 - 2, b + 11], [a - 5 + w, b + 13]], (u, v) => (Math.sin(u * 1.1 - v * 0.2) > 0.4 ? linen : white)) })
    const shoulder = (u: number, v: number, o: number, k = 1) => before(p, q => { for (const [a, b] of [[-3, -9], [2, -11], [7, -8], [10, -3]]) thorn(q, [u + o * a * 0.5, v], o * a, b, 4, lit(iron, k)); q.poly(curve([[u - o * 7, v + 2], [u - o * 3, v - 5], [u + o * 5, v - 4], [u + o * 8, v + 4], [u, v + 5]], 4), lit(red, k)); q.line(u - 5, v + 3, u + 6, v + 3, lit(lace, k)); for (const a of [-4, 0, 4]) { q.set(u + a, v - 1, lit(lace, k)); q.set(u + a - 1, v, lit(lace, k)); q.set(u + a + 1, v, lit(lace, k)) } })
    const crown = (q: Pixels, at: number[], y: number, wide: number, tall: number[]) => { at.forEach((u, i) => { const l = tall[i], lean = (u - x) * 0.2 + (i % 2 ? 1.2 : -0.8); q.poly([[u - 3.4, y], [u - 2.6 + lean, y - l * 0.55], [u + lean * 1.6, y - l], [u + 2 + lean, y - l * 0.5], [u + 3.4, y]], a => (a < u - 1 + lean * 0.6 ? shine : iron)); q.line(u + 2, y - 1, u + lean * 1.5 + 1, y - l * 0.6, dark) }); q.rect(x - wide, y - 1, wide * 2, 6, iron); q.rect(x - wide, y - 1, wide * 2, 1, shine); q.rect(x - wide, y + 4, wide * 2, 1, dark); for (let u = -wide + 2; u < wide - 1; u += 5) q.rect(x + u, y + 1, 2, 2, dark) }
    const beard = streaks(hex('#5a4a44'), hex('#382e30'), hex('#1e181c'), 1.3, 0.2), cloth = (k = 1) => (u: number, v: number): RGB => { const g = Math.sin(u * 0.42 + v * 0.07); return lit(g > 0.75 ? scarlet : g < -0.7 ? wine : red, k) }, wrap = (u: number, v: number): RGB => { const g = Math.sin(u * 0.55 - v * 0.35); return g > 0.5 ? buff : g < -0.55 ? mud : khaki }
    if (side) {
      const c = 49, hx = 52
      sleeve([[54, 50 + d], [60, 60 + d], [65, 55 + d + s]], 0.78); hanky([66, 58 + d + s], 1); claws([66, 55 + d + s], [[3, 2], [3, 5], [0, 5]], 0.8)
      leg([[c - 2, 68 + d], [c + 3 - s * 4, 75], [c - 1 - s * 9, foot - 5 - (s > 0 ? 2 : 0)]], 0.72); leg([[c - 1, 68 + d], [c + 3 + s * 4, 75], [c - 1 + s * 9, foot - 5 - (s < 0 ? 2 : 0)]])
      before(p, q => { q.poly(curve([[41, 46 + d], [54, 46 + d], [62, 56 + d], [61, 66 + d], [55, 71 + d], [41, 71 + d]], 4), round(54, 56 + d, 12, 14, coal, black, black)); q.poly([[40, 64 + d], [61, 62 + d], [61, 69 + d], [56, 78 + d], [44, 76 + d], [39, 80 + d]], wrap) })
      before(p, q => { q.poly([...curve([[38, 48 + d], [44, 44 + d], [53, 46 + d], [55, 54 + d], [54, 66 + d]], 4), [54 + w * 0.5, 78 + d], [49, 74 + d], [45 + w * 0.5, 80 + d], [41, 75 + d], [35 + w, 81 + d], [34, 74 + d], [37, 60 + d]], cloth()); rope(q, [[54, 48 + d], [56, 56 + d], [55, 72 + d]], 3, 2, lace); for (const v of [52, 58, 64]) q.rect(55, v + d, 1, 2, red) })
      before(p, q => q.poly([[39, 48 + d], [35, 37 + d], [44, 43 + d], [54, 46 + d], [52, 51 + d]], red))
      before(p, q => { q.ellipse(hx, hy - 1, 12, 12, flesh(hx, hy, 13, 13)); q.poly(curve([[hx + 4, hy - 7], [hx + 11, hy - 4], [hx + 18, hy + 3], [hx + 15, hy + 6], [hx + 14, hy + 11], [hx + 6, hy + 15], [hx - 4, hy + 10]], 4), flesh(hx + 6, hy + 2, 14, 13)) })
      before(p, q => { q.poly(curve([[hx - 7, hy + 1], [hx - 1, hy + 6], [hx + 5, hy + 12], [hx + 14, hy + 12], [hx + 14, hy + 17], [hx + 8, hy + 22], [hx, hy + 18], [hx - 6, hy + 11]], 4), beard) })
      before(p, q => { q.poly([[hx + 1, hy + 5], [hx + 14, hy + 6], [hx + 15, hy + 11], [hx + 7, hy + 13]], INK); for (let i = 0; i < 4; i++) { q.poly([[hx + 3 + i * 3, hy + 5], [hx + 6 + i * 3, hy + 5], [hx + 4.5 + i * 3, hy + 9.5]], tooth); if (i) q.poly([[hx + 2 + i * 3, hy + 13], [hx + 5 + i * 3, hy + 13], [hx + 3.5 + i * 3, hy + 9]], tooth) } })
      p.rect(hx + 6, hy - 3, 5, 3, gold); p.rect(hx + 9, hy - 3, 2, 3, INK); p.line(hx + 4, hy - 5, hx + 12, hy - 4, line, 1); p.rect(hx + 14, hy + 3, 2, 1, line)
      before(p, q => { q.poly(curve([[hx - 2, hy - 4], [hx - 14, hy - 9 + w], [hx - 30, hy - 12 + w * 1.5], [hx - 21, hy + 1 + w], [hx - 8, hy + 7], [hx - 1, hy + 5]], 4), flesh(hx - 14, hy - 2, 16, 10)); q.poly([[hx - 5, hy - 1], [hx - 24, hy - 9 + w], [hx - 17, hy + 1 + w], [hx - 7, hy + 4]], pink); q.ellipse(hx - 15, hy + 5 + w, 1.6, 2, gold) })
      before(p, q => crown(q, [hx - 9, hx - 3, hx + 3, hx + 9], hy - 9, 12, [11, 16, 19, 14]))
      sleeve([[46, 52 + d], [58, 60 + d], [72, 53 + d - s]]); shoulder(45, 50 + d, -1); kiss([78, 51 + d - s], 1); return
    }
    for (const u of [1, -1]) leg([[x + e * u * 6, 68 + d], [x + e * u * 9, 75], [x + e * u * 9, foot - 5 - (u * s > 0 ? 3 : 0)]], u > 0 ? 0.8 : 1, e * u)
    const offer = () => { sleeve([M(-15, 51 + d), M(-25, 59 + d), M(-34, 52 + d - s)]); kiss(M(-39, 50 + d - s), -e) }
    const wave = () => { const h = back ? M(21, 60 + d + s) : M(10, 58 + d + s); sleeve([M(15, 51 + d), M(23, 61 + d), h], 0.9); hanky([h[0], h[1] + 2], e); claws(h, back ? [[3, 3], [0, 4]] : [[-4, 2], [-4, 5], [-1, 6]], 0.95) }
    const ears = (q: Pixels) => { for (const u of [-1, 1]) { const k = u > 0 ? 0.88 : 1, f = w * u * 0.8; q.poly(curve([[x + u * 9, hy - 5], [x + u * 20, hy - 9 + f], [x + u * 34, hy - 13 + f], [x + u * 25, hy + 1 + f], [x + u * 11, hy + 7]], 4), flesh(x + u * 20, hy - 3, 15, 9, k)); if (!back) q.poly([[x + u * 11, hy - 2], [x + u * 29, hy - 11 + f], [x + u * 22, hy], [x + u * 12, hy + 4]], lit(pink, k)) } q.ellipse(x - e * 23, hy + 4, 1.6, 2, gold) }
    if (back) {
      offer(); wave(); before(p, q => q.poly([[x - 15, 64 + d], [x + 15, 64 + d], [x + 16, 78 + d], [x + 5, 75 + d], [x - 4, 80 + d], [x - 15, 76 + d]], wrap))
      before(p, q => { q.poly([...curve([[x - 15, 68 + d], [x - 16, 54 + d], [x - 12, 46 + d], [x, 43 + d], [x + 12, 46 + d], [x + 16, 54 + d], [x + 15, 68 + d]], 4), [x + 18 + w, 80 + d], [x + 11 + w, 75 + d], [x + 6 + w, 82 + d], [x, 70 + d], [x - 6 + w, 82 + d], [x - 11 + w, 75 + d], [x - 18 + w, 80 + d]], cloth()); rope(q, [[x - 13, 50 + d], [x, 54 + d], [x + 13, 50 + d]], 2, 2, lace); q.line(x, 55 + d, x, 69 + d, wine) })
      shoulder(x - 15, 50 + d, -1); shoulder(x + 15, 50 + d, 1, 0.9); before(p, ears); before(p, q => q.ellipse(x, hy, 12.5, 13, flesh(x, hy, 13, 13, 0.95)))
      before(p, q => q.poly([[x - 11, 48 + d], [x - 16, 36 + d], [x - 6, 42 + d], [x + 6, 42 + d], [x + 16, 36 + d], [x + 11, 48 + d]], red)); before(p, q => crown(q, [x - 11, x - 5, x + 1, x + 7, x + 12], hy - 8, 14, [12, 17, 19, 16, 11])); return
    }
    before(p, q => { q.poly(curve([[x - 11, 47 + d], [x + 11, 47 + d], [x + 13, 58 + d], [x + 11, 71 + d], [x - 11, 71 + d], [x - 13, 58 + d]], 4), round(x, 57 + d, 13, 14, coal, black, black)); q.poly([[x - 13, 62 + d], [x + 13, 67 + d], [x + 14, 75 + d], [x + 8, 80 + d], [x + 3, 76 + d], [x - 4, 81 + d], [x - 13, 74 + d]], wrap) })
    for (const u of [1, -1]) before(p, q => { q.poly([[x + u * 5, 46 + d], [x + u * 15, 47 + d], [x + u * 17, 56 + d], [x + u * 15, 68 + d], [x + u * 19 + w, 80 + d], [x + u * 13 + w, 76 + d], [x + u * 9 + w, 82 + d], [x + u * 8, 66 + d], [x + u * 9, 56 + d]], cloth(u > 0 ? 0.88 : 1)); q.poly([[x + u * 5, 46 + d], [x + u * 11, 47 + d], [x + u * 13, 57 + d], [x + u * 9, 62 + d], [x + u * 9, 55 + d]], lace); for (const [a, b] of [[7, 48], [9, 51], [10, 54], [10, 58]]) q.rect(x + u * a - 1, b + d, 2, 2, red) })
    before(p, q => { rope(q, [[x - 9, 49 + d], [x - 4, 56 + d], [x + 4, 56 + d], [x + 9, 49 + d]], 1.8, 1.8, (_, i) => (i % 5 < 3 ? shine : dark)); for (const [u, v] of [[-5, 55], [0, 57], [4, 55]]) q.poly([[x + u - 1, v + d], [x + u + 2, v + d], [x + u + 0.5, v + 5 + d]], tooth) })
    wave(); offer(); shoulder(x - 15, 50 + d, -1); shoulder(x + 15, 50 + d, 1, 0.9)
    before(p, ears)
    before(p, q => q.poly(curve([[x - 12, hy - 4], [x - 7, hy - 11], [x + 7, hy - 11], [x + 12, hy - 4], [x + 12, hy + 5], [x + 9, hy + 12], [x, hy + 15], [x - 9, hy + 12], [x - 12, hy + 5]], 4), flesh(x, hy + 1, 13, 14)))
    before(p, q => q.poly(curve([[x - 13, hy], [x - 9, hy + 6], [x - 6, hy + 12], [x, hy + 13], [x + 6, hy + 12], [x + 9, hy + 6], [x + 13, hy], [x + 12, hy + 11], [x + 6, hy + 19], [x, hy + 21], [x - 6, hy + 19], [x - 12, hy + 11]], 4), beard))
    before(p, q => { q.poly(curve([[x - 10, hy + 4], [x - 5, hy + 6], [x + 5, hy + 6], [x + 10, hy + 4], [x + 7, hy + 12], [x, hy + 14], [x - 7, hy + 12], [x - 10, hy + 4]], 4), INK); for (let u = -8; u < 8; u += 3) { q.poly([[x + u, hy + 5], [x + u + 3, hy + 5], [x + u + 1.5, hy + 10]], tooth); if (Math.abs(u) < 7) q.poly([[x + u + 1, hy + 14 - Math.abs(u) * 0.2], [x + u + 4, hy + 14 - Math.abs(u) * 0.2], [x + u + 2.5, hy + 9]], hex('#dccf9c')) } })
    for (const u of [-1, 1]) { const l = u < 0 ? x - 8 : x + 4; p.ellipse(l + 2, hy - 1, 3.6, 3, lo); p.rect(l, hy - 2, 4, 3, gold); p.rect(l + 1, hy - 2, 2, 3, INK); p.set(l + 1, hy - 2, WHITE); p.line(x + u * 10, hy - 4 - (u > 0 ? 1 : 0), x + u * 3, hy - 3, line, 1) }
    before(p, q => { q.poly([[x - 2, hy - 1], [x + 2, hy - 1], [x + 4, hy + 4], [x, hy + 5], [x - 4, hy + 4]], flesh(x, hy + 1, 5, 5)); q.rect(x - 2, hy + 4, 1, 1, line); q.rect(x + 2, hy + 4, 1, 1, line) })
    before(p, q => crown(q, [x - 12, x - 6, x, x + 6, x + 12], hy - 9, 14, [11, 16, 19, 17, 12]))
  } },

  /** The warleader at the charge, over the walls: mouth open in a shout, red curls gone wild about a plain steel helmet, gray steel from neck to toe, wings of a hawk's tan and brown, one sword up over her head, one thrust across her, and long white ribbons with scorched red ends flying all about. */
  aureliaLaw: { w: 142, h: 110, body: 43, flies: true, glow: 0.05, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, x = 71, M = (u: number, y: number): Pt => [x + e * u, y], up = [-1, 2, 0, -6][step % 4], w = [0, 1.8, 0, -1.8][step % 4], s = legs(step), hy = 35
    const steel = hex('#8f98aa'), shine = hex('#dfe5ee'), dim = hex('#565d72'), dark = hex('#343748'), tan = hex('#b08a5c'), sand = hex('#d8b886'), brown = hex('#7c5a3c'), umber = hex('#50382a'), red = hex('#c42a20'), flame = hex('#ee5030'), wine = hex('#741620'), skin = hex('#f0b894'), shade = hex('#bc7c60'), white = hex('#f6f1e4'), gray = hex('#b8b0a6'), gold = hex('#d8a848')
    const pinion = (arm: Pt[], tips: Pt[], k = 1) => wing(p, arm, tips, (t, i) => lit(t > 0.86 ? umber : i % 2 ? tan : brown, k), lit(tan, k), lit(sand, k), 8)
    const plate = (a: number, b: number, rx: number, ry: number, k = 1) => round(a, b, rx, ry, lit(shine, k), lit(steel, k), lit(dim, k))
    const ribbon = (at: Pt[], i0: number, wide = 4) => before(p, q => { const c = curve(at.map(([u, v], i): Pt => [u, v + Math.sin(step * 1.57 + i * 1.5 + i0) * i * 0.8]), 12); c.forEach(([u, v], i) => { const t = i / c.length, turn = Math.sin(t * 11 + i0), r = Math.max(1.4, wide * (0.5 + 0.5 * Math.abs(turn))); q.rect(u - 1, v - r / 2, 2, r, t > 0.9 ? red : turn > 0 ? white : gray) }) })
    const arm = (at: Pt[], k = 1) => before(p, q => { const [a, b, c] = at; limb(q, at, 6.6, plate(b[0], b[1], 7, 9, k), 5.4); for (let i = 0; i < 2; i++) for (const t of [0.35, 0.6, 0.85]) { const f = at[i], g = at[i + 1], n = Math.hypot(g[0] - f[0], g[1] - f[1]), u = ((g[1] - f[1]) / n) * 2.4, v = ((g[0] - f[0]) / n) * 2.4, m: Pt = [f[0] + (g[0] - f[0]) * t, f[1] + (g[1] - f[1]) * t]; q.line(m[0] - u, m[1] + v, m[0] + u, m[1] - v, lit(dark, k)) } q.ellipse(b[0], b[1], 2.6, 2.6, lit(shine, k)); q.ellipse(a[0], a[1], 3, 3, lit(steel, k)); q.ellipse(c[0], c[1], 3, 2.8, lit(skin, k)) })
    const sword = (at: Pt, to: Pt, hook = 0) => before(p, q => {
      const n = Math.hypot(to[0] - at[0], to[1] - at[1]), a = (to[0] - at[0]) / n, b = (to[1] - at[1]) / n
      for (let j = 0; j <= n; j += 0.4) { const t = j / n, r = (t < 0.8 ? 2.5 : ((1 - t) / 0.2) * 2.5) + 0.3, k = Math.sin(t * Math.PI * 1.7) * hook; for (let v = -r; v <= r; v += 0.4) q.set(at[0] + a * j - b * (v + k), at[1] + b * j + a * (v + k), Math.abs(v) < 0.5 ? dim : v < 0 ? WHITE : steel) }
      bar(q, [at[0] - a * 7, at[1] - b * 7], [at[0] + a * 3, at[1] + b * 3], 2.8, umber); q.ellipse(at[0] - a * 7, at[1] - b * 7, 2, 2, steel); bar(q, [at[0] + b * 6 + a * 3, at[1] - a * 6 + b * 3], [at[0] - b * 6 + a * 3, at[1] + a * 6 + b * 3], 2.6, steel)
    })
    const fist = ([a, b]: Pt) => before(p, q => { q.ellipse(a, b, 3.2, 3, skin); q.rect(a - 1, b, 3, 1, shade) })
    const greave = (at: Pt[], k = 1) => before(p, q => { const [h, n, t] = at; limb(q, [h, n], 9, plate(h[0], (h[1] + n[1]) / 2, 6, 10, k), 7.6); limb(q, [n, t], 7.4, plate(n[0], (n[1] + t[1]) / 2, 5, 12, k), 4.4); for (const f of [0.35, 0.65]) q.rect(h[0] + (n[0] - h[0]) * f - 4, h[1] + (n[1] - h[1]) * f, 8, 1, lit(dark, k)); for (const f of [0.45, 0.7]) q.rect(n[0] + (t[0] - n[0]) * f - 3, n[1] + (t[1] - n[1]) * f, 6, 1, lit(dark, k)); q.ellipse(n[0], n[1], 4.6, 4.2, plate(n[0], n[1], 5, 5, k)); q.poly([[t[0] - 2.5, t[1] - 2], [t[0] + 2.5, t[1] - 2], [t[0] + (side ? 5 : 2), t[1] + 4], [t[0] - 2, t[1] + 4]], lit(dim, k)) })
    const pauldron = (u: number, y: number, o: number, k = 1) => before(p, q => { q.ellipse(u + o, y + 3, 7.4, 5.4, plate(u, y + 3, 8, 5, k * 0.85)); q.ellipse(u + o, y, 7, 5, plate(u + o, y, 7, 5, k)); q.line(u - 4, y + 4, u + 7, y + 4, lit(dark, k)) })
    // Curls: each winds from side to side on its way out, the more so the nearer its end.
    const curls = (u: number, v: number, from: number, to: number, n: number, l: number) => before(p, q => { for (let i = 0; i < n; i++) { const a = from + ((to - from) * i) / (n - 1), k = l * (0.72 + chance(i + 5) * 0.4), at: Pt[] = []; for (let j = 0; j <= 5; j++) { const t = j / 5, o = Math.sin(j * 2.1 + i * 1.7 + step * 1.57) * (1 + t * 2.6); at.push([u + Math.cos(a) * k * t * (1 - 0.12 * t) - Math.sin(a) * o, v + Math.sin(a) * k * t + Math.cos(a) * o]) } rope(q, at, 6, 1.4, [red, flame, wine, red, hex('#d8382a')][i % 5]) } })
    const helm = (q: Pixels, u: number) => q.poly(curve([[u - 9, hy], [u - 9, hy - 6], [u - 4, hy - 11], [u + 4, hy - 11], [u + 9, hy - 6], [u + 9, hy]], 4), plate(u, hy - 4, 10, 9))
    const rags = (at: Pt[], x0: number, k = 1) => before(p, q => q.poly(at, (u, v) => lit(Math.sin(Math.atan2(u - x0, Math.max(6, v - 50)) * 15) > 0.1 ? white : gray, k)))
    if (side) {
      pinion([[66, 50], [66, 34 - up], [60, 20 - up], [50, 12 - up]], [[38, 7 - up * 0.3], [29, 16 - up], [28, 32 - up], [35, 48], [56, 62]], 0.78)
      ribbon([[62, 58], [48, 66], [36, 60], [22, 68], [9, 62]], 1); ribbon([[64, 70], [50, 78], [42, 72], [28, 82], [14, 78]], 2.4)
      greave([[67, 67], [65 - s, 85], [55 - s * 2, 102]], 0.78)
      rags([[61, 60], [75, 60], [78, 74], [71, 82], [69, 76], [60, 90 + w], [60, 80], [46, 92 + w], [54, 74]], 68)
      const f: Pt = [92, 62 + w * 0.5]
      before(p, q => { q.poly(curve([[63, 44], [74, 43], [81, 50], [77, 57], [76, 65], [61, 65], [64, 56], [60, 50]], 5), plate(70, 52, 11, 12)); q.rect(62, 60, 14, 3, umber); q.line(66, 56, 78, 55, dark); q.ellipse(79, 46, 2, 2, gold) })
      pinion([[64, 50], [53, 34 - up], [41, 21 - up], [27, 14 - up]], [[10, 9 - up], [8, 25 - up], [11, 42 - up], [20, 56 - up * 0.5], [53, 66]])
      before(p, q => q.ellipse(64, hy - 5, 11, 12, round(64, hy - 5, 11, 12, red, wine, wine))); curls(70, hy - 3, Math.PI * 0.8, Math.PI * 1.34, 18, 27)
      before(p, q => { profile(q, 77, hy, skin, shade); q.rect(82, hy - 1, 4, 1, wine); q.rect(82, hy + 1, 2, 2, hex('#4a5a30')); q.rect(82, hy + 5, 3, 3, hex('#8a2830')); q.rect(82, hy + 5, 3, 1, WHITE); q.rect(82, hy + 8, 2, 1, hex('#d86a60')) })
      before(p, q => { helm(q, 76); q.poly([[70, hy - 3], [78, hy - 3], [79, hy + 4], [75, hy + 9], [70, hy + 4]], steel); q.line(78, hy - 2, 79, hy + 4, shine); q.poly([[76, hy - 10], [87, hy - 5], [87, hy], [84, hy - 2], [76, hy - 3]], plate(81, hy - 6, 7, 6)); q.poly([[70, hy - 9], [66, hy - 17], [76, hy - 11]], shine) })
      curls(73, hy - 9, Math.PI * 1.05, Math.PI * 1.55, 6, 15)
      greave([[70, 68], [87 + s, 75], [82 + s, 98]])
      const g: Pt = [74, 16 + w * 0.5]; arm([[66, 50], [66, 35], g], 1); sword(g, [107, 8 + w * 0.5], 2); fist(g); arm([[70, 52], [80, 61], f]); sword(f, [128, 81 + w]); fist(f); pauldron(67, 48, -1)
      ribbon([[62, 52], [50, 44], [38, 50], [24, 42], [12, 46]], 0.5); ribbon([[68, 64], [72, 78], [58, 88], [50, 98], [34, 96]], 3.5); return
    }
    const wings = () => { for (const u of [1, -1]) pinion([M(u * 6, 50), M(u * 18, 34 - up), M(u * 32, 21 - up), M(u * 47, 15 - up)], [M(u * 67, 9 - up * 1.3), M(u * 66, 28 - up * 1.2), M(u * 58, 46 - up), M(u * 43, 60 - up * 0.5), M(u * 10, 68)], u > 0 ? 0.92 : 1) }
    const high = () => { const h = M(-25, 27 + w * 0.5); arm([M(-10, 51), M(-22, 44), h]); sword(h, M(-11, 4 + w * 0.5), 2); fist(h); pauldron(x - e * 11, 48, -e) }
    const low = () => { const h = back ? M(18, 68 + w * 0.5) : M(-5, 65 + w * 0.5); arm([M(11, 51), M(18, 61), h], 0.94); sword(h, M(back ? 44 : 33, 93 + w)); fist(h); pauldron(x + e * 11, 48, e, 0.94) }
    const fly = (k: number) => { const r: [number, Pt[]][] = k ? [[0, [M(-8, 48), M(-20, 54), M(-28, 48), M(-40, 54), M(-48, 48)]], [2, [M(8, 48), M(20, 44), M(29, 52), M(40, 46), M(52, 50)]], [1.2, [M(-7, 66), M(-20, 72), M(-28, 82), M(-42, 80)]]] : [[3, [M(7, 62), M(22, 66), M(32, 60), M(46, 68), M(56, 62)]], [4, [M(8, 66), M(20, 78), M(32, 74), M(42, 84)]], [5, [M(-6, 62), M(-22, 64), M(-32, 70), M(-50, 66)]], [0.7, [M(-4, 70), M(-14, 84), M(-24, 90), M(-30, 100)]]]; for (const [i, at] of r) ribbon(at, i) }
    if (!back) { wings(); fly(0) } else { high(); low() }
    greave([M(5, 68), M(9 + s, 83), M(13 + s * 2, 102)], 0.82)
    greave([M(-4, 68), M(-9 - s, 82), M(-5 - s, back ? 99 : 96)])
    rags(back ? [M(-9, 61), M(9, 61), M(13, 74), M(17, 88 + w), M(9, 82), M(5, 92 + w), M(0, 82), M(-6, 94 + w), M(-9, 82), M(-16, 86 + w), M(-13, 74)] : [M(-8, 61), M(8, 61), M(13, 72), M(19, 86 + w), M(11, 80), M(7, 88 + w), M(2, 72), M(-2, 78), M(-7, 70), M(-14, 76 + w)], x)
    before(p, q => { q.poly(curve([[x - 11, 45], [x + 11, 45], [x + 12, 52], [x + 7, 59], [x + 8, 65], [x, 67], [x - 8, 65], [x - 7, 59], [x - 12, 52]], 4), plate(x, 53, 13, 14)); q.rect(x - 8, 61, 16, 3, umber); q.rect(x - 1, 61, 3, 3, steel); q.line(x, 46, x, 60, dim); q.line(x - 8, 57, x, 59, dark); q.line(x, 59, x + 8, 57, dark) })
    if (back) {
      wings(); fly(1); pauldron(x + 11, 48, 1); pauldron(x - 11, 48, -1, 0.94); before(p, q => helm(q, x)); before(p, q => { for (const u of [-1, 1]) q.poly([[x + u * 7, hy - 8], [x + u * 12, hy - 17], [x + u * 9, hy - 4]], steel) })
      before(p, q => q.ellipse(x, hy - 2, 12, 14, round(x, hy - 2, 12, 14, red, red, wine))); curls(x, hy - 2, Math.PI * -0.05, Math.PI * 1.05, 10, 20); curls(x, hy - 5, Math.PI * 1.1, Math.PI * 1.9, 9, 19); curls(x, hy, Math.PI * 0.2, Math.PI * 0.8, 6, 12); return
    }
    curls(x, hy - 2, Math.PI * 0.85, Math.PI * 2.16, 17, 24)
    before(p, q => { q.poly([[x - 9, 46], [x, 42], [x + 9, 46], [x + 4, 51], [x - 4, 51]], white); q.ellipse(x - 1, 49, 2.6, 2.6, gold); q.set(x - 1, 48, WHITE) })
    low(); high(); fly(1)
    before(p, q => {
      face(q, x, hy, skin, shade, 6)
      for (const u of [-1, 1]) { const l = u < 0 ? x - 6 : x + 2; q.rect(l, hy + 1, 4, 2, WHITE); q.rect(l + 1, hy + 1, 2, 2, hex('#4a5a30')); q.line(x + u * 7, hy - 2, x + u * 2, hy, wine) }
      q.rect(x - 1, hy + 4, 2, 1, shade); q.ellipse(x, hy + 7.5, 3.4, 2.8, hex('#5a1a20')); q.rect(x - 2, hy + 5, 4, 1, WHITE); q.rect(x - 1, hy + 9, 3, 1, hex('#d86a60'))
    })
    before(p, q => { q.poly([[x - 9, hy + 1], [x - 9, hy - 6], [x - 4, hy - 11], [x + 4, hy - 11], [x + 9, hy - 6], [x + 9, hy + 1], [x + 5, hy - 3], [x + 1, hy + 2], [x - 1, hy + 2], [x - 5, hy - 3]], plate(x, hy - 4, 10, 9)); for (const u of [-1, 1]) { q.poly([[x + u * 10, hy - 2], [x + u * 7, hy - 1], [x + u * 6, hy + 6], [x + u * 8, hy + 10], [x + u * 10, hy + 5]], u < 0 ? steel : dim); q.poly([[x + u * 6, hy - 9], [x + u * 11, hy - 17], [x + u * 10, hy - 4]], u < 0 ? shine : steel) } q.line(x, hy - 11, x, hy + 1, shine); q.line(x + 1, hy - 11, x + 1, hy, dim) })
    before(p, q => { for (const [u, a, b, c, g] of [[-4, -9, -17, -13, -12], [3, 6, -19, 12, -18], [0, 0, -18, -5, -21], [6, 11, -14, 15, -8]]) rope(q, [[x + u, hy - 9], [x + a, hy + b], [x + c, hy + g + w * 0.4]], 4.6, 1.4, u > 2 ? flame : red) })
  } },

  /** The vampire over the rooftops: he hangs in the air with his arms spread and his palms up, a deep hood over a pale grin, moon-blue skin, a leather cape with long spikes on one shoulder, belts and dark breeches, boots that touch nothing, two brass daggers that circle him by themselves, and red mist below. */
  veinRipper: { w: 112, h: 108, body: 45, flies: true, glow: 0.06, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, x = 56, M = (u: number, y: number): Pt => [x + e * u, y + b], b = [0, 1, 0, -1][step % 4], w = [0, 2, 0, -2][step % 4], hy = 26 + b
    const moon = hex('#b9c6e2'), pale = hex('#e6eefb'), blue = hex('#7482b2'), dusk = hex('#4a5180'), plum = hex('#4a2630'), dark = hex('#2a1620'), rust = hex('#743a34'), hide = hex('#7c5844'), tan = hex('#a88060'), umber = hex('#46302a'), brass = hex('#e4b860'), glint = hex('#fff0c0'), bronze = hex('#94683a'), leather = hex('#5c3430')
    const flesh = (a: number, c: number, rx: number, ry: number, k = 1): Fill => (u, v) => lit(round(a, c, rx, ry, pale, moon, blue)(u, v), k)
    const cloak = (at: Pt[], x0: number, k = 1) => before(p, q => q.poly(at, (u, v) => { const g = Math.sin(Math.atan2(u - x0, Math.max(8, v - 30)) * 13 + w * 0.15); return lit(g > 0.55 ? rust : g < -0.35 ? dark : plum, k) }))
    const leg = (at: Pt[], k = 1) => before(p, q => { const [h, n, t] = at; limb(q, [h, n], 9, round(n[0], n[1] - 8, 8, 14, lit(rust, k), lit(leather, k), lit(plum, k)), 7.4); limb(q, [n, t], 7.6, lit(umber, k), 5); q.rect(n[0] - 4, n[1] + 1, 8, 3, lit(hide, k)); for (const f of [0.45, 0.72]) q.rect(n[0] + (t[0] - n[0]) * f - 3, n[1] + (t[1] - n[1]) * f, 7, 1, lit(tan, k)); q.poly([[t[0] - 2.6, t[1] - 2], [t[0] + 2.6, t[1] - 2], [t[0] + (side ? 5 : 2), t[1] + 6], [t[0] + (side ? 3 : 0), t[1] + 7], [t[0] - 2, t[1] + 3]], lit(umber, k)) })
    const arm = (at: Pt[], k = 1) => before(p, q => { const [a, c, h] = at; limb(q, [a, c], 7.4, flesh(c[0], c[1] - 3, 9, 9, k), 6); limb(q, [c, h], 6, flesh(c[0], c[1] - 2, 9, 8, k), 4.4); q.ellipse((a[0] + c[0]) / 2, (a[1] + c[1]) / 2 - 0.6, 4.4, 4.2, flesh((a[0] + c[0]) / 2, (a[1] + c[1]) / 2, 5, 5, k)); const g = (f: number): Pt => [c[0] + (h[0] - c[0]) * f, c[1] + (h[1] - c[1]) * f]; bar(q, g(0.55), g(0.85), 6.6, lit(umber, k)); bar(q, g(0.66), g(0.73), 6.6, lit(tan, k)); const m: Pt = [a[0] + (c[0] - a[0]) * 0.8, a[1] + (c[1] - a[1]) * 0.8], n: Pt = [a[0] + (c[0] - a[0]) * 0.96, a[1] + (c[1] - a[1]) * 0.96]; bar(q, m, n, 7.6, lit(umber, k)) })
    const palm = (at: Pt, o: number, k = 1) => hand(p, at, [[o * 7, -1], [o * 6, -4], [o * 3, -6], [-o * 2, -5]], lit(moon, k), 2.9)
    // A dagger that nobody holds: point first along (a, c).
    const dagger = ([u, v]: Pt, turn: number) => before(p, q => { const a = Math.cos(turn), c = Math.sin(turn), at = (f: number, o: number): Pt => [u + a * f - c * o, v + c * f + a * o]; q.poly([at(0, -2.4), at(9, -2), at(17, 0), at(9, 2), at(0, 2.4)], brass); q.line(...at(1, -0.6), ...at(14, -0.2), glint); bar(q, at(-6, 0), at(0, 0), 2.6, bronze); bar(q, at(0, -5), at(0, 5), 2.4, brass); q.ellipse(...at(-7, 0), 1.9, 1.9, brass) })
    const cape = (at: Pt[], spikes: [number, number, number, number][]) => before(p, q => { for (const [u, v, a, c] of spikes) thorn(q, [u, v], a, c, 3.6, hex('#8c8288')); q.poly(curve(at, 4), (u, v) => { const ax = at.reduce((n, a) => n + a[0], 0) / at.length, ay = at.reduce((n, a) => n + a[1], 0) / at.length, g = ((u - ax) / 11) * 0.5 + ((v - ay) / 8) * 0.8 + chance(Math.floor(u / 2) * 7 + Math.floor(v / 2) * 13) * 0.35 - 0.17; return g < -0.35 ? tan : g > 0.5 ? umber : hide }); rope(q, at.slice(-4).map(([u, v]): Pt => [u, v - 1]), 1, 1, tan) })
    const t = step * 0.12
    if (side) {
      dagger([86, 84 - w], -0.5 + t); dagger([24, 22 + w], -1.9 - t)
      arm([[60, 45 + b], [74, 46 + b], [84, 34 + b + w * 0.5]], 0.75); palm([86, 32 + b + w * 0.5], 1, 0.8)
      cloak([[50, 34 + b], [62, 40 + b], [60, 62 + b], [54, 82], [47 + w, 76], [42 + w, 92], [34 + w, 80], [24 + w, 88], [22 + w, 74], [12 + w, 76], [26, 62], [42, 46 + b]], 52)
      leg([[56, 66 + b], [57 - w * 0.5, 80 + b], [47 - w, 93 + b]], 0.74); leg([[56, 66 + b], [61 + w * 0.5, 81 + b], [56 + w, 97 + b]])
      before(p, q => { q.poly(curve([[50, 42 + b], [61, 41 + b], [67, 49 + b], [63, 58 + b], [63, 69 + b], [50, 69 + b], [51, 56 + b]], 4), flesh(58, 52 + b, 9, 15)); q.line(59, 53 + b, 65, 53 + b, blue); for (const v of [57, 61]) q.line(59, v + b, 62, v + b, blue) })
      before(p, q => { q.rect(50, 63 + b, 14, 3, umber); q.rect(50, 67 + b, 14, 3, leather); q.rect(60, 63 + b, 3, 3, brass); q.rect(59, 67 + b, 3, 3, brass) })
      before(p, q => { q.ellipse(60, hy + 2, 8, 9, dusk); q.poly([[64, hy + 1], [70, hy + 4], [67, hy + 6], [67, hy + 9], [62, hy + 12], [56, hy + 8]], moon); q.line(61, hy + 8, 67, hy + 7, dark); q.rect(64, hy + 8, 1, 2, WHITE); q.rect(64, hy + 2, 3, 1, hex('#ff5a40')) })
      before(p, q => { q.poly(curve([[70, hy - 1], [68, hy - 10], [59, hy - 16], [49, hy - 11], [45, hy], [46, hy + 12], [52, hy + 17], [57, hy + 13], [57, hy + 4], [62, hy - 2]], 4), round(55, hy - 2, 12, 15, rust, plum, dark)); q.line(69, hy - 2, 61, hy - 2, rust) })
      arm([[55, 46 + b], [67, 55 + b], [80, 52 + b - w * 0.5]]); palm([83, 51 + b - w * 0.5], 1)
      cape([[43, 43 + b], [51, 38 + b], [61, 41 + b], [64, 49 + b], [58, 52 + b], [54, 59 + b], [48, 54 + b], [42, 54 + b]], [[50, 43 + b, -11, -10], [54, 41 + b, -5, -14], [47, 47 + b, -13, -4]]); return
    }
    if (back) { dagger(M(-38, 76 - w * 1.5), Math.PI - 2.55 - t); dagger(M(27, 20 + w * 1.5), -1.25 + t) } else { dagger(M(-34, 73 - w * 1.5), 2.55 + t); dagger(M(30, 21 + w * 1.5), -1.85 - t) }
    const arms = () => { arm([M(-11, 44), M(-23, 52), M(-35, 47 + w * 0.5)]); palm(M(-38, 45 + w * 0.5), -e); arm([M(11, 44), M(25, 49), M(36, 39 - w * 0.5)], 0.92); palm(M(39, 37 - w * 0.5), e, 0.95) }
    const sheet: Pt[] = [[x - 9, 38 + b], [x + 9, 38 + b], [x + 16, 52], [x + 22 + w, 72], [x + 29 + w, 84], [x + 20 + w, 80], [x + 17 + w, 92], [x + 9 + w, 82], [x + w, 95], [x - 8 + w, 82], [x - 16 + w, 91], [x - 19 + w, 79], [x - 28 + w, 82], [x - 21 + w, 70], [x - 16, 52]]
    if (!back) cloak(sheet, x, 0.85)
    leg([M(5, 66), M(6, 81), M(3 + w * 0.5, 96)], 0.8); leg([M(-5, 66), M(-6, 80), M(-4 - w * 0.5, 92)])
    if (back) {
      arms(); cloak(sheet, x); before(p, q => q.poly(curve([[x - 10, hy + 2], [x - 8, hy - 9], [x, hy - 17], [x + 8, hy - 9], [x + 10, hy + 2], [x + 11, hy + 15], [x, hy + 20], [x - 11, hy + 15], [x - 10, hy + 2]], 4), (u, v) => (Math.abs(u - x) < 1 ? dark : round(x, hy, 12, 18, rust, plum, dark)(u, v))))
      cape([M(0, 42), M(-9, 40), M(-17, 44), M(-20, 54), M(-13, 57), M(-7, 62), M(0, 56), M(3, 48)], [[...M(-11, 44), 9, -14], [...M(-14, 46), 14, -8], [...M(-7, 42), 3, -14]].map(([u, v, a, c]): [number, number, number, number] => [u, v, a, c])); return
    }
    before(p, q => {
      q.poly(curve([[x - 12, 42 + b], [x, 40 + b], [x + 12, 42 + b], [x + 12, 50 + b], [x + 8, 60 + b], [x + 8, 65 + b], [x - 8, 65 + b], [x - 8, 60 + b], [x - 12, 50 + b]], 4), flesh(x, 53 + b, 13, 16))
      for (const u of [-1, 1]) rope(q, [[x + u * 9, 51 + b], [x + u * 5, 53.5 + b], [x + u * 1, 52 + b]], 1, 1, blue); q.line(x, 46 + b, x, 62 + b, blue); for (const v of [56, 59]) { q.line(x - 4, v + b, x - 2, v + b, blue); q.line(x + 2, v + b, x + 4, v + b, blue) }
      q.rect(x - 9, 62 + b, 18, 3, umber); q.rect(x - 9, 66 + b, 18, 4, leather); q.rect(x - 2, 61 + b, 5, 4, brass); q.rect(x - 1, 62 + b, 3, 2, umber); q.rect(x - 1, 66 + b, 5, 4, brass); q.rect(x, 67 + b, 3, 2, umber)
    })
    arms()
    before(p, q => q.poly(curve([[x - 11, hy + 3], [x - 9, hy - 9], [x, hy - 17], [x + 9, hy - 9], [x + 11, hy + 3], [x + 12, hy + 14], [x + 5, hy + 19], [x - 5, hy + 19], [x - 12, hy + 14], [x - 11, hy + 3]], 4), round(x, hy, 13, 17, rust, plum, dark)))
    before(p, q => {
      q.poly(curve([[x - 7, hy + 4], [x - 6, hy - 5], [x, hy - 10], [x + 6, hy - 5], [x + 7, hy + 4], [x + 3, hy + 12], [x - 3, hy + 12], [x - 7, hy + 4]], 4), (_, v) => (v < hy + 2 ? dark : v < hy + 4 ? dusk : moon)); q.rect(x + 3, hy + 5, 3, 4, blue)
      for (const u of [x - 5, x + 2]) { q.rect(u, hy - 1, 3, 2, hex('#ff4a38')); q.rect(u + 1, hy - 1, 1, 1, hex('#ffd0a0')) } q.rect(x - 1, hy + 4, 2, 1, blue); q.line(x - 4, hy + 6, x - 2, hy + 8, dark); q.line(x - 2, hy + 8, x + 3, hy + 8, dark); q.line(x + 3, hy + 8, x + 5, hy + 5, dark); q.rect(x - 2, hy + 8, 1, 2, WHITE); q.rect(x + 2, hy + 8, 1, 2, WHITE)
    })
    cape([M(3, 42), M(-8, 40), M(-17, 44), M(-20, 54), M(-13, 55), M(-7, 61), M(-2, 54), M(6, 48)], [[...M(-10, 44), -8, -14], [...M(-14, 46), -14, -9], [...M(-6, 42), -3, -12]].map(([u, v, a, c]): [number, number, number, number] => [u, v, a, c]))
    before(p, q => { q.ellipse(x + 2, 46 + b, 2.2, 2.2, brass); q.set(x + 2, 45 + b, glint) })
  }, spark(p, _view, step) {
    // The mist: a bank of it that rolls along under him and climbs to one side, behind his boots but for its lowest edge.
    const a = (step * Math.PI) / 4, tones = [hex('#d8787a'), hex('#b0404c'), hex('#8a2a3a'), hex('#64202f')]
    for (let u = 3; u < 109; u++) {
      const fade = Math.min(1, (u - 2) / 16, (110 - u) / 9), top = 103 - (2 + 4.5 * Math.abs(Math.sin(u * 0.075 + a)) + 2.5 * Math.abs(Math.sin(u * 0.19 - a)) + (u / 109) ** 3 * 7) * fade
      for (let y = Math.floor(top); y < 106; y++) {
        const deep = y - top, swirl = Math.sin(u * 0.16 + y * 0.75 + a * 2) + Math.sin(u * 0.07 - y * 0.4 - a * 2) * 0.7
        if ((y < 102 && p.solid(u, y)) || (y > 102 && (105 - y) < (1 - fade) * 4) || ((deep < 1 || y === 105) && (u + y) % 2)) continue
        p.set(u, y, tones[deep < 2 ? 0 : swirl > 0.75 ? 1 : swirl > -0.5 ? 2 : 3])
      }
    }
  } },
} satisfies Record<string, Beast>
