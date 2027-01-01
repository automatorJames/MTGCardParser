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
  out.push(at[at.length - 1]); return out
}
/** A rope, horn or tail along a curve, from one thickness to another; `f` may band it along its length. */
const rope = (p: Pixels, at: Pt[], wide: number, end: number, f: RGB | ((t: number, i: number) => RGB)) => { const c = curve(at); c.forEach(([x, y], i) => { const t = i / (c.length - 1), r = Math.max(0.6, (wide + (end - wide) * t) / 2); p.ellipse(x, y, r, r, typeof f === 'function' ? f(t, i) : f) }) }
/** Something round, lit from above and the left, in three tones, with a pattern over it if there is one. */
const round = (f: RGB, x: number, y: number, rx: number, ry: number, over?: (u: number, v: number) => RGB | null): Fill => {
  const hi = lit(f, 1.2), lo = lit(f, 0.7)
  return (u, v) => { const k = ((u - x) / rx) * 0.5 + ((v - y) / ry) * 0.8, o = over?.(u, v); return o ? (k > 0.45 ? lit(o, 0.75) : o) : k < -0.42 ? hi : k > 0.45 ? lo : f }
}
/** A bat's wing: skin hung between long fingers that spread from the wrist. */
const bat = (q: Pixels, root: Pt, wrist: Pt, tips: Pt[], heel: Pt, skin: RGB, rib: RGB) => {
  const rim: Pt[] = [root, wrist], all = [...tips, heel]
  all.forEach((e, i) => { rim.push(e); const n = all[i + 1]; if (n) rim.push([((e[0] + n[0]) / 2) * 0.84 + wrist[0] * 0.16, ((e[1] + n[1]) / 2) * 0.84 + wrist[1] * 0.16]) })
  q.poly(rim, (x, y) => { const a = Math.atan2(y - wrist[1], Math.abs(x - wrist[0])), r = Math.hypot(x - wrist[0], y - wrist[1]), k = Math.floor(a * 8); return lit(skin, (k % 2 ? 1 : 0.8) * (r < 14 ? 0.82 : r > 34 ? 1.12 : 1)) })
  for (const e of tips) { const c = curve([wrist, [(wrist[0] + e[0]) / 2 + (e[0] - wrist[0]) * 0.03, (wrist[1] + e[1]) / 2 - 1], e]); c.forEach(([x, y], i) => q.rect(x, y, i < c.length * 0.5 ? 2 : 1, 1, rib)) }
}

/** Shards of Alara. */
export const ALARA = {
  /** The leopard warrior caught in mid leap: orange with black spots and a white belly, snarling, a curved knife held over the head and a black notched one out to the side, silver beads and feathers everywhere, and long crimson cloths with gold hems flying behind beside a ringed tail. */
  wildNacatl: { w: 96, h: 88, body: 48, paint(p, view, step) {
    const s = legs(step), d = sink(step), w = [0, 2, 0, -2][step % 4], back = view === 'back', side = view === 'side'
    const fur = hex('#e88a2e'), cream = hex('#f6ead0'), spot = hex('#2c1a18'), red = hex('#a82822'), deep = hex('#6a1620'), gilt = hex('#d9a24a'), silver = hex('#cdd3dc'), iron = hex('#3c3a44')
    // Spots in staggered rows, no two quite alike.
    const spots = (ox: number, oy: number) => (x: number, y: number): RGB | null => { const v = Math.floor(y - oy) + 200, r = Math.floor(v / 4), u = Math.floor(x - ox) + 200 + (r % 2) * 3, c = Math.floor(u / 5), k = (r * 7 + c * 5) % 5, i = u % 5, j = v % 4; return k === 3 ? null : i < (k === 1 ? 3 : 2) && j < 2 && !(k === 2 && i === 1 && j === 1) ? spot : null }
    const pelt = (x: number, y: number, rx: number, ry: number, t = 1) => round(lit(fur, t), x, y, rx, ry, spots(x, y))
    const cloth = (q: Pixels, at: Pt[], hem: [number, number], t = 1) => { q.poly(at, (x, y) => lit((Math.round(x + y * 0.35) + 90) % 6 < 2 ? deep : red, t)); for (let i = hem[0]; i < hem[1]; i++) { bar(q, at[i], at[i + 1], 2, lit(gilt, t)) } }
    const beads = (q: Pixels, a: Pt, b: Pt, sag = 0) => { const n = Math.max(2, Math.round(Math.hypot(b[0] - a[0], b[1] - a[1]) / 2.5)); for (let i = 0; i <= n; i++) { const t = i / n; q.rect(a[0] + (b[0] - a[0]) * t - 1, a[1] + (b[1] - a[1]) * t + Math.sin(t * Math.PI) * sag - 1, 2, 2, i % 2 ? lit(silver, 0.62) : silver) } }
    const tail = (q: Pixels, at: Pt[]) => rope(q, at, 5, 4, (t, i) => (t > 0.9 || (t > 0.3 && i % 8 < 3) ? spot : fur))
    const plume = (q: Pixels, x: number, y: number, u: number) => { bar(q, [x, y], [x + u + w * 0.5, y + 8], 2.6, hex('#7c2c22'), 1.6); q.rect(x + u + w * 0.5 - 0.5, y + 7, 2, 2, spot); q.rect(x - 1, y - 1, 2, 2, silver) }
    const paw = (q: Pixels, x: number, y: number, dir: number, t = 1) => { q.ellipse(x + dir, y - 2, 6, 3.4, lit(fur, t)); for (const u of [-3, 0, 3]) q.rect(x + u + dir * 2, y, 1, 1, cream) }
    // The steel knife has a belly to its blade; the other is black, square at the end and notched.
    const knife = (q: Pixels, h: Pt, dir: number) => { const [x, y] = h; q.rect(x + (dir > 0 ? -7 : 2), y - 1, 6, 3, spot); q.poly([[x + dir * 3, y - 2], [x + dir * 12, y - 3], [x + dir * 24, y + 1], [x + dir * 15, y + 3], [x + dir * 3, y + 2]], silver); q.line(x + dir * 4, y - 2, x + dir * 14, y - 2, WHITE); q.line(x + dir * 5, y + 1, x + dir * 20, y + 1, hex('#8b93a5')); q.rect(x + dir * 3 - 1, y - 3, 2, 6, gilt) }
    const chopper = (q: Pixels, [x, y]: Pt, dir: number) => { q.poly([[x - 2, y - 7], [x + 2, y - 7], [x + 2, y + 1], [x - 2, y + 1]], hex('#6a4630')); q.poly([[x - 2, y + 2], [x + 2, y + 2], [x + dir * 5 + 2, y + 21], [x + dir * 5 - 4, y + 18]], iron); q.line(x + dir, y + 3, x + dir * 4, y + 17, lit(iron, 1.7)); q.rect(x - 3, y + 2, 6, 2, silver) }
    const cuff = (q: Pixels, a: Pt, b: Pt, wide: number) => { bar(q, a, b, wide, silver); bar(q, [a[0] * 0.5 + b[0] * 0.5, a[1] * 0.5 + b[1] * 0.5], b, wide, lit(silver, 0.66)); q.rect((a[0] + b[0]) / 2 - 1, (a[1] + b[1]) / 2 - 1, 3, 3, hex('#d23a2e')); q.rect((a[0] + b[0]) / 2 - 1, (a[1] + b[1]) / 2 - 1, 1, 1, hex('#ff9a80')) }
    const ear = (q: Pixels, x: number, y: number, seen: boolean) => { q.ellipse(x, y, 4.6, 4.6, seen ? fur : spot); q.ellipse(x, y + 1, 2.6, 2.8, seen ? hex('#7a4030') : cream) }
    if (side) {
      const sx = 54, sy = 43 + d, hx = 66, hy = 31 + d
      before(p, q => cloth(q, [[36, 55 + d], [26, 48 + w], [13, 51 - w], [5, 46 + w], [8, 58 + w], [17, 64 - w], [30, 62 + d]], [3, 4]))
      before(p, q => tail(q, [[36, 58 + d], [24, 56 + d], [17, 42 + w], [23, 28 + w], [18, 18 + w]]))
      before(p, q => { limb(q, [[sx + 4, sy + 2], [sx + 14, sy + 10], [sx + 22 + s, sy + 9]], 7, pelt(sx + 14, sy + 8, 9, 8, 0.75), 5); chopper(q, [sx + 25 + s, sy + 9], 1); q.ellipse(sx + 25 + s, sy + 8, 3.6, 3.4, lit(fur, 0.8)); beads(q, [sx + 20 + s, sy + 5], [sx + 20 + s, sy + 12]) })
      before(p, q => { const x = 46 + s * 12; limb(q, [[43, 60 + d], [50 + s * 7, 69 + d], [x - 2, 79 - (s < 0 ? 3 : 0)]], 11, pelt(46, 68, 9, 10, 0.72), 6); paw(q, x, 84 - (s < 0 ? 3 : 0), 2, 0.72) })
      before(p, q => { q.poly([[36, 55 + d], [48, 38 + d], [58, 37 + d], [62, 44 + d], [56, 53 + d], [50, 64 + d], [39, 66 + d]], pelt(48, 50 + d, 14, 15)); q.poly([[61, 45 + d], [57, 53 + d], [50, 64 + d], [48, 60 + d], [53, 50 + d]], cream); q.poly([[49, 40 + d], [56, 46 + d], [61, 47 + d], [57, 54 + d], [46, 45 + d]], (x, y) => ((Math.round(x + y) + 90) % 5 < 1 ? deep : red)) })
      before(p, q => { const x = 42 - s * 12; limb(q, [[42, 62 + d], [48 - s * 5, 71 + d], [x - 1, 79 - (s > 0 ? 3 : 0)]], 13, pelt(44, 68, 10, 10), 7); paw(q, x, 85 - (s > 0 ? 3 : 0), 2); beads(q, [x - 5, 78 - (s > 0 ? 3 : 0)], [x + 4, 79 - (s > 0 ? 3 : 0)]) })
      before(p, q => { cloth(q, [[37, 57 + d], [48, 61 + d], [45 - w, 70], [38 - w * 2, 77], [30 - w * 2, 73], [34, 64]], [3, 4]) }); before(p, q => beads(q, [36, 56 + d], [51, 62 + d], 1))
      before(p, q => { ear(q, hx - 1, hy - 11, false); q.ellipse(hx - 1, hy, 11, 10.5, round(fur, hx - 1, hy, 12, 12, (x, y) => (x < hx + 2 ? spots(hx, hy)(x, y) : null)))
        q.poly([[hx + 2, hy - 7], [hx + 8, hy - 5], [hx + 15, hy], [hx + 16, hy + 4], [hx + 4, hy + 4]], fur); q.poly([[hx + 5, hy], [hx + 15, hy + 1], [hx + 16, hy + 5], [hx + 6, hy + 5]], cream); q.rect(hx + 14, hy - 1, 3, 3, hex('#b4443c'))
        q.poly([[hx + 4, hy + 4], [hx + 15, hy + 5], [hx + 13, hy + 9 + d], [hx + 5, hy + 9]], hex('#5c1418')); q.poly([[hx, hy + 6], [hx + 5, hy + 9], [hx + 14, hy + 9 + d], [hx + 11, hy + 12 + d], [hx, hy + 11]], cream); q.rect(hx + 13, hy + 5, 1, 3, WHITE); q.rect(hx + 11, hy + 7 + d, 1, 2, WHITE); q.rect(hx + 7, hy + 5, 1, 2, WHITE)
        q.rect(hx + 5, hy - 4, 4, 3, hex('#ffe23c')); q.rect(hx + 7, hy - 4, 1, 3, INK); q.line(hx + 2, hy - 6, hx + 9, hy - 4, spot, 1); q.line(hx + 1, hy - 5, hx + 9, hy - 5, spot); q.rect(hx + 11, hy + 2, 1, 1, spot); q.rect(hx + 9, hy + 3, 1, 1, spot); q.poly([[hx - 6, hy + 2], [hx + 2, hy + 4], [hx - 1, hy + 11], [hx - 6, hy + 9]], cream); q.rect(hx - 3, hy + 5, 3, 1, spot) })
      before(p, q => { ear(q, hx - 7, hy - 9, true) }); before(p, q => { plume(q, hx - 11, hy - 4, -4); plume(q, hx - 9, hy, -3) }); before(p, q => { beads(q, [hx - 12, hy + 8], [hx + 2, hy + 13], 2); beads(q, [hx - 11, hy + 11], [hx - 1, hy + 16], 2) })
      const h: Pt = [57 - s * 2, 14 + d]
      before(p, q => { knife(q, h, 1); limb(q, [[sx - 3, sy + 1], [sx - 9, sy - 13], h], 8, pelt(sx - 6, sy - 10, 9, 16), 6); q.ellipse(h[0], h[1], 4, 3.6, fur); for (const u of [-2, 0, 2]) q.rect(h[0] + u, h[1] + 1, 1, 2, lit(fur, 0.6)) }); before(p, q => cuff(q, [sx - 7 - s * 0.7, sy - 17], [sx - 2 - s * 1.3, sy - 23], 9)); before(p, q => beads(q, [sx - 12, sy - 6], [sx - 3, sy - 7])); return
    }
    const e = back ? -1 : 1, cx = 48, X = (u: number) => cx + e * u, at = (...a: Pt[]): Pt[] => a.map(([x, y]) => [X(x), y]), hx = X(1), hy = 32 + d
    const cloths = () => { before(p, q => cloth(q, at([-3, 56 + d], [-16, 50 + w], [-31, 54 - w], [-42, 48 + w], [-39, 61 + w], [-29, 68 - w], [-21, 64], [-8, 66]), [3, 5])); before(p, q => cloth(q, at([5, 58 + d], [17, 60 - w], [25, 68 + w], [33, 69 - w], [30, 78 - w], [20, 79 + w], [8, 70]), [3, 5], 0.85)) }
    const brush = () => before(p, q => tail(q, at([2, 60 + d], [17, 58 + d], [27, 46], [23, 31 + w], [31, 17 + w])))
    const shanks = () => { for (const u of [-1, 1]) before(p, q => { const up = u * s > 0 ? 4 : 0, x = cx + u * (15 - up * 0.5), t = u * e > 0 ? 0.86 : 1; limb(q, [[cx + u * 6, 60 + d], [cx + u * 15, 68 + d - up], [x - u, 79 - up]], 12, pelt(cx + u * 12, 68, 8, 10, t), 7); paw(q, x, 85 - up, u, t); beads(q, [x - 5, 78 - up], [x + 4, 78 - up], 1) }) }
    const arms = () => {
      const h: Pt = [X(-20), 15 + d - s], k: Pt = [X(28), 50 + d + s]
      before(p, q => { chopper(q, k, e); limb(q, [[X(9), 45 + d], [X(19), 52 + d], k], 8, pelt(X(19), 48 + d, 10, 7, 0.9), 6); q.ellipse(k[0], k[1], 3.8, 3.6, lit(fur, 0.95)); beads(q, [X(22), 47 + d + s], [X(23), 54 + d + s]) })
      before(p, q => { knife(q, h, -e); limb(q, [[X(-9), 44 + d], [X(-20), 36 + d], h], 9, pelt(X(-17), 32 + d, 8, 16), 6); q.ellipse(h[0], h[1], 4.2, 3.8, fur); if (!back) for (const u of [-2, 0, 2]) q.rect(h[0] + u, h[1] - 1, 1, 2, lit(fur, 0.6)) }); before(p, q => cuff(q, [X(-20), 28 + d], [X(-20), 21 + d - s], 10)); before(p, q => beads(q, [X(-21), 40 + d], [X(-13), 36 + d]))
    }
    const trunk = () => before(p, q => { q.poly([[cx - 12, 42 + d], [cx + 12, 42 + d], [cx + 8, 54 + d], [cx + 10, 64 + d], [cx - 10, 64 + d], [cx - 8, 54 + d]], pelt(cx, 53 + d, 12, 13)); if (!back) q.poly([[cx - 5, 42 + d], [cx + 5, 42 + d], [cx + 4, 53 + d], [cx + 6, 64 + d], [cx - 6, 64 + d], [cx - 4, 53 + d]], cream); q.poly(at([-12, 43 + d], [12, 47 + d], [9, 55 + d], [-10, 50 + d]), (x, y) => ((Math.round(x + y * 2) + 90) % 7 < 2 ? deep : red)) })
    const apron = () => { before(p, q => cloth(q, at([-7, 61 + d], [7, 61 + d], [6 + w * 0.5, 73], [w, 78], [-6 + w * 0.5, 73]), [2, 4])); before(p, q => { beads(q, [cx - 10, 61 + d], [cx + 10, 61 + d], 2) }) }
    if (back) { arms(); shanks(); trunk(); apron(); cloths(); brush(); before(p, q => { for (const u of [-1, 1]) ear(q, hx + u * 9, hy - 9, true) }); before(p, q => { q.ellipse(hx, hy, 12, 11.5, pelt(hx, hy, 13, 13)); q.poly([[hx - 9, hy + 5], [hx + 9, hy + 5], [hx, hy + 14]], pelt(hx, hy, 13, 13)) }); before(p, q => { plume(q, hx - 12, hy - 1, -2); plume(q, hx + 12, hy - 1, 2) }); before(p, q => beads(q, [hx - 10, hy + 8], [hx + 10, hy + 8], 4)); return }
    brush(); cloths(); shanks(); trunk(); apron(); arms(); before(p, q => { beads(q, [cx - 9, 42 + d], [cx + 9, 42 + d], 4) })
    before(p, q => { for (const u of [-1, 1]) ear(q, hx + u * 9, hy - 9, false) }); before(p, q => { plume(q, hx - 12, hy, -2); plume(q, hx + 12, hy, 2); plume(q, hx + 12, hy - 4, 5) })
    before(p, q => {
      q.poly([[hx - 12, hy + 1], [hx - 14, hy + 8], [hx - 7, hy + 10], [hx + 7, hy + 10], [hx + 14, hy + 8], [hx + 12, hy + 1]], cream); q.ellipse(hx, hy, 12, 11, round(fur, hx, hy, 13, 13, (x, y) => (y < hy - 4 || Math.abs(x - hx) > 9 ? spots(hx, hy)(x, y) : null)))
      for (const u of [-1, 1]) { q.ellipse(hx + u * 3.5, hy + 4, 4.5, 3.4, cream); const l = hx + (u < 0 ? -7 : 3); q.rect(l, hy - 2, 4, 3, hex('#ffe23c')); q.rect(l + (u < 0 ? 2 : 1), hy - 2, 1, 3, INK); q.line(hx + u * 8, hy - 5, hx + u * 2, hy - 2.4, spot, 1); q.line(hx + u * 8, hy - 4, hx + u * 2, hy - 1.4, spot, 1); q.rect(hx + u * 6, hy + 3, 1, 1, spot); q.rect(hx + u * 9, hy + 5, 2, 1, spot); q.rect(hx + u * 8 - (u < 0 ? 1 : 0), hy + 1, 2, 1, spot); q.rect(hx + u * 10, hy - 2, 1, 2, spot) }
      q.poly([[hx - 5, hy + 5], [hx + 5, hy + 5], [hx + 4, hy + 11 + d], [hx - 4, hy + 11 + d]], hex('#5c1418')); q.rect(hx - 2, hy + 8, 4, 2, hex('#d8645c')); q.rect(hx - 4, hy + 5, 2, 3, WHITE); q.rect(hx + 2, hy + 5, 2, 3, WHITE); q.rect(hx - 3, hy + 9 + d, 1, 2, WHITE); q.rect(hx + 2, hy + 9 + d, 1, 2, WHITE); q.rect(hx - 4, hy + 11 + d, 8, 2, cream); q.poly([[hx - 2.5, hy + 1], [hx + 2.5, hy + 1], [hx, hy + 4]], hex('#b4443c'))
    })
  } },

  /** The cleric of the etherium order as she turns to look at you: a pale face with dark plum lips and a cool eye, a helmet that comes to a dark point on her brow and streams off behind her in great curls of metal, orange tassels, one shoulder all silver scrollwork, two fingers raised just so, and the sea-green spire with a hole in it adrift by her side. */
  etherswornCanonist: { w: 104, h: 96, body: 64, glow: 0.08, paint(p, view, step) {
    const s = legs(step), d = sink(step), w = [0, 1.5, 0, -1.5][step % 4], back = view === 'back', side = view === 'side'
    const metal = hex('#9a90a8'), shine = hex('#e6dfea'), dusk = hex('#4c4258'), skin = hex('#f3cdb8'), blush = hex('#dc8a78'), plum = hex('#5a2450'), robe = hex('#ece6ee'), fold = hex('#b9b0c6'), tassel = hex('#d4583a'), teal = hex('#3fa9a6'), foot = 94
    // A lock of her helmet: a band of metal with a dark edge below and light along the top.
    const lock = (at: Pt[], wide: number, end: number, t = 1) => before(p, q => {
      const c = curve(at), n = c.length - 1
      c.forEach(([x, y], i) => { const k = i / n, r = (k < 0.55 ? wide : wide + (end - wide) * ((k - 0.55) / 0.45)) / 2, [a, b] = c[Math.max(0, i - 1)], [f, g] = c[Math.min(n, i + 1)], l = Math.hypot(f - a, g - b) || 1; let u = -(g - b) / l, v = (f - a) / l; if (v < 0 || (v === 0 && u < 0)) { u = -u; v = -v } for (let j = -r; j <= r; j += 0.4) { const m = j / r; q.set(x + u * j, y + v * j, lit(m < -0.62 ? shine : m < -0.3 ? metal : m < -0.1 ? shine : m < 0.45 ? metal : dusk, t)) } })
    })
    const fringe = (x: number, y: number, u: number, long = 13) => before(p, q => { q.rect(x - 1, y - 2, 3, 3, hex('#3a2a38')); for (const k of [-1, 0, 1]) rope(q, [[x, y], [x + k * 0.8 + u * 0.4, y + long * 0.5], [x + k * 1.9 + u, y + long - Math.abs(k) * 3]], 2, 1, k > 0 ? lit(tassel, 0.66) : k < 0 ? lit(tassel, 1.2) : tassel); q.rect(x - 1, y + 1, 3, 1, hex('#e8b070')) })
    const spire = (x: number, y: number, k: number, dir: number, t: number) => before(p, q => {
      const c = lit(teal, t), o = Math.round
      q.poly([[x + dir * 1 * k, y - 27 * k], [x + dir * 4 * k, y - 29 * k], [x + dir * 7 * k, y + 2 * k], [x + dir * 9 * k, y + 15 * k], [x - dir * 9 * k, y + 15 * k], [x - dir * 13 * k, y + 13 * k], [x - dir * 5 * k, y + 9 * k]], (a, b) => (dir * (a - x) < ((b - y) / k) * -0.16 - 1 * k ? lit(c, 1.35) : (o(a) * 7 + o(b) * 5) % 23 < 2 ? lit(c, 1.25) : c))
      if (k > 0.6) { q.ellipse(x + dir, y - 1, 3.4, 5, lit(c, 0.55)); q.ellipse(x + dir * 1.4, y - 0.4, 2.2, 3.7, hex('#d8d2e4')) }
      q.poly([[x - dir * 4 * k, y + 15 * k], [x + dir * 6 * k, y + 15 * k], [x + dir * 3 * k, y + 21 * k]], lit(c, 0.6))
    })
    // All of it streams one way: the far locks first, then the near ones over them, each ending in a hook.
    const sweep = (U: (u: number) => number, near: boolean) => {
      const y = 28 + d, l = (wide: number, end: number, t: number, ...a: Pt[]) => lock(a.map(([u, v]): Pt => [U(u), y + v]), wide, end, t)
      if (!near) { l(9, 1.5, 0.78, [0, -11], [14, -18], [30, -18 + w], [43, -11 + w], [47, -3 + w], [40, 2 + w]); l(8, 1.5, 0.78, [6, 2], [18, 5], [28, 15 + w], [39, 17 + w], [45, 11 + w]); return }
      l(8, 1.5, 1, [5, 3], [14, 8], [21, 20 - w], [31, 25 - w], [36, 20 - w]); l(10, 1.6, 1, [4, -5], [17, -9], [29, -3 - w], [39, 5 - w], [47, 2 - w], [46, -5 - w]); l(10, 1.6, 1, [1, -10], [13, -16], [26, -14 + w], [35, -7 + w], [43, -11 + w], [39, -17 + w])
    }
    const scroll = (x: number, y: number, r: number, u: number) => before(p, q => { q.ellipse(x, y, r, r, dusk); for (let i = 0; i < 46; i++) { const a = i * 0.24, k = r * (1 - i / 50); q.rect(x + Math.cos(a) * k * u - 0.5, y + Math.sin(a) * k - 0.5, 1.6, 1.6, Math.sin(a) < -0.2 ? shine : metal) } })
    const gown = (l: number, r: number, y: number, bl: number, br: number) => before(p, q => { q.poly([[l, y], [r, y], [br + w, foot - 2], [bl + w, foot - 2]], (x, v) => { const t = (v - y) / (foot - y), u = (x - (l + (bl + w - l) * t)) / Math.max(1, r - l + (br - bl - r + l) * t); return Math.abs(u - (side ? 0.72 : 0.5)) < 0.13 && v > y + 1 && v < foot - 5 && !back ? (((Math.round(v) + 90) % 9 < 5 ? 1 : -1) * (x - (l + (bl + w - l) * t) - (side ? 0.72 : 0.5) * Math.max(1, r - l + (br - bl - r + l) * t)) > 0.6 ? shine : (Math.round(v) + 90) % 9 === 4 ? dusk : metal) : v > foot - 5 ? (v > foot - 4 && (Math.round(x) + 90) % 5 < 2 ? shine : metal) : u > 0.8 ? fold : Math.floor(u * 7 + t) % 3 === 1 && v > y + 8 ? lit(fold, 1.1) : robe }) })
    const shoe = (x: number, up: number) => before(p, q => { q.ellipse(x, foot - 2 - up, 4, 2.4, metal); q.rect(x - 2, foot - 4 - up, 3, 1, shine) })
    // The hand with thumb and finger together, long and with blue-green nails, out of a cuff of rings.
    const hand = (x: number, y: number, u: number) => { before(p, q => { bar(q, [x - u, y + 8], [x - u * 0.5, y + 1], 5, skin, 5); q.ellipse(x, y, 3.6, 4, skin); bar(q, [x + u * 2, y], [x + u * 5, y - 9], 2.6, lit(skin, 0.88), 2); q.rect(x + u * 5 - 1, y - 12, 2, 4, hex('#2a6f80')); bar(q, [x - u * 2, y], [x + u * 1, y - 8], 2.6, skin, 2); q.rect(x + u * 2 - 1, y - 11, 2, 4, hex('#3c8fa0')); bar(q, [x - u * 3, y + 1], [x - u * 5, y - 4], 2.6, skin, 2); q.rect(x - u * 5 - 0.5, y - 6, 2, 2, hex('#3c8fa0')); q.rect(x - 1, y + 1, 3, 1, blush) }); before(p, q => { bar(q, [x - u * 0.5, y + 6], [x - u * 2, y + 14], 7, metal, 9); q.rect(x - u - 2, y + 8, 5, 1, shine); q.ellipse(x - u * 1.5, y + 11, 2, 2, shine); q.rect(x - u * 1.5 - 1, y + 10.5, 2, 1, hex('#4f8fb0')) }) }
    if (side) {
      const cx = 54, hx = 60, hy = 27 + d
      spire(91, 44 + w, 0.95, 1, 1)
      sweep(u => hx - u, false)
      shoe(cx + 4 + s * 6, s < 0 ? 2 : 0); shoe(cx + 2 - s * 6, s > 0 ? 2 : 0); gown(cx - 7, cx + 7, 58 + d, cx - 13 - Math.abs(s) * 2, cx + 12 + Math.abs(s) * 2)
      before(p, q => { q.poly([[cx - 6, 46 + d], [cx, 42 + d], [cx + 7, 44 + d], [cx + 10, 51 + d], [cx + 7, 60 + d], [cx - 6, 60 + d]], (x, y) => (x < cx - 2 ? fold : y > 57 + d ? metal : robe)); bar(q, [hx - 4, hy + 10], [cx + 2, 47 + d], 6, lit(skin, 0.88)) })
      before(p, q => { q.poly([[hx - 7, hy - 6], [hx + 6, hy - 9], [hx + 8, hy - 2], [hx + 11, hy + 2], [hx + 9, hy + 4], [hx + 10, hy + 7], [hx + 8, hy + 10], [hx + 5, hy + 13], [hx - 3, hy + 9]], (x, y) => (y > hy + 9 || x < hx - 1 ? lit(skin, 0.84) : skin)); q.rect(hx + 7, hy + 6, 3, 2, plum); q.rect(hx + 4, hy, 4, 1, INK); q.rect(hx + 6, hy + 1, 1, 1, hex('#8a4a4a')); q.line(hx + 3, hy - 3, hx + 8, hy - 2, hex('#a8482e')); q.rect(hx + 3, hy + 4, 2, 1, blush) })
      // Helmet and the nearer locks of it.
      sweep(u => hx - u, true)
      before(p, q => { q.poly([[hx + 9, hy - 6], [hx + 6, hy - 13], [hx - 2, hy - 15], [hx - 10, hy - 10], [hx - 11, hy], [hx - 5, hy + 2], [hx - 2, hy - 5]], round(metal, hx - 2, hy - 7, 11, 10)); q.poly([[hx + 1, hy - 9], [hx + 8, hy - 11], [hx + 10, hy - 3], [hx + 6, hy - 6]], dusk); q.line(hx - 4, hy - 14, hx + 7, hy - 12, shine) }); scroll(hx - 4, hy + 1, 4, 1); before(p, q => bar(q, [hx - 4, hy + 4], [hx - 1, hy + 12], 3, metal, 1.5))
      fringe(hx - 36, hy + 9 - w, w, 15); fringe(cx - 3, 44 + d, -4 - w, 14); scroll(cx - 2, 49 + d, 6, 1)
      const h: Pt = [cx + 23 + s, 47 + d]; before(p, q => limb(q, [[cx - 1, 51 + d], [cx + 6, 62 + d], [h[0] - 3, h[1] + 14]], 6, robe, 6)); hand(h[0], h[1], 1); return
    }
    const e = back ? -1 : 1, cx = 46 + (back ? 12 : 0), X = (u: number) => cx + e * u, hx = cx, hy = 28 + d
    const locks = () => {
      sweep(X, false); sweep(X, true)
    }
    const feet = () => { shoe(cx - 6, s > 0 ? 3 : 0); shoe(cx + 6, s < 0 ? 3 : 0) }
    const bust = () => before(p, q => { q.poly([[cx - 12, 47 + d], [cx - 4, 43 + d], [cx + 4, 43 + d], [cx + 12, 47 + d], [cx + 8, 61 + d], [cx - 8, 61 + d]], (x, y) => (x > cx + 5 ? fold : y > 58 + d ? metal : robe)); if (back) { q.rect(cx - 1, 44 + d, 2, 16, metal); for (let i = 0; i < 4; i++) q.rect(cx - 3, 46 + i * 4 + d, 6, 1, shine) } else { bar(q, [cx, hy + 12], [cx, 49 + d], 6, lit(skin, 0.86), 8); q.poly([[cx - 4, 48 + d], [cx + 4, 48 + d], [cx, 53 + d]], skin); q.line(cx - 7, 46 + d, cx - 2, 58 + d, metal, 1); q.line(cx + 7, 46 + d, cx + 2, 58 + d, metal, 1); q.rect(cx - 1, 55 + d, 2, 2, hex('#4f8fb0')) } })
    const arms = () => {
      before(p, q => limb(q, [[X(11), 50 + d], [X(15), 62 + d], [X(12), 71 + d - s]], 6, lit(metal, 0.9), 5)); before(p, q => { q.ellipse(X(11), 73 + d - s, 3, 3.4, skin); q.rect(X(11) - 1, 75 + d - s, 2, 2, hex('#2a6f80')) })
      scroll(X(15), 60 + d, 5, e); scroll(X(20), 50 + d, 4, e); scroll(X(12), 50 + d, 7.5, e)
      const h: Pt = [X(-19), 45 + d + s]; before(p, q => limb(q, [[X(-10), 50 + d], [X(-15), 64 + d], [X(-17), h[1] + 14]], 6, robe, 6)); hand(h[0], h[1], e * -1)
    }
    if (back) { spire(X(-32), 44 + w, 1, -1, 0.94); arms(); feet(); gown(cx - 8, cx + 8, 59 + d, cx - 15, cx + 15); bust(); locks(); before(p, q => { q.rect(hx - 4, hy + 8, 8, 9, dusk); q.ellipse(hx, hy - 2, 11, 12.5, round(metal, hx, hy - 2, 12, 13)); for (const u of [-6, -2, 3]) q.line(hx + u * 0.4, hy - 13, hx + u, hy + 8, dusk); q.line(hx - 6, hy - 9, hx - 7, hy + 2, shine) }); scroll(hx, hy + 4, 5, e); fringe(X(36), hy + 12 - w, w, 15); fringe(X(9), 42 + d, e * 2 + w, 14); return }
    spire(X(-34), 32 - w, 0.45, 1, 0.8); spire(X(-27), 44 + w, 1, 1, 1); locks(); feet(); gown(cx - 8, cx + 8, 59 + d, cx - 15, cx + 15); bust(); fringe(X(7), 42 + d, -2 + w, 15); arms(); fringe(X(36), hy + 12 - w, w, 15)
    before(p, q => {
      q.poly([[hx - 9, hy - 8], [hx + 9, hy - 8], [hx + 9, hy + 3], [hx + 5, hy + 10], [hx + 1, hy + 13], [hx - 2, hy + 13], [hx - 6, hy + 10], [hx - 9, hy + 3]], (x) => (x > hx + 5 ? lit(skin, 0.84) : skin))
      for (const u of [-1, 1]) { const l = u < 0 ? hx - 7 : hx + 2; q.rect(l, hy, 5, 1, INK); q.rect(l + 1, hy + 1, 3, 1, WHITE); q.rect(l + 2, hy + 1, 1, 1, hex('#7a3038')); q.rect(l, hy + 1, 1, 1, lit(blush, 0.8)); q.rect(u < 0 ? hx - 8 : hx + 2, hy - 3 - (u > 0 ? 1 : 0), 5, 1, hex('#a8482e')); q.rect(u < 0 ? hx - 7 : hx + 5, hy + 4, 3, 2, mix(skin, blush, 0.55)) }
      q.rect(hx - 1, hy + 3, 2, 1, lit(blush, 0.9)); q.rect(hx - 3, hy + 7, 6, 1, plum); q.rect(hx - 2, hy + 8, 4, 1, lit(plum, 1.2)); q.rect(hx - 3, hy + 7, 1, 1, lit(blush, 0.8)); q.rect(hx - 1, hy + 9, 2, 1, blush)
    })
    before(p, q => { q.poly([[hx - 11, hy + 1], [hx - 12, hy - 8], [hx - 7, hy - 15], [hx, hy - 17], [hx + 7, hy - 15], [hx + 12, hy - 8], [hx + 11, hy + 1], [hx + 8, hy - 5], [hx, hy - 1], [hx - 8, hy - 5]], round(metal, hx, hy - 8, 13, 10)); q.poly([[hx - 6, hy - 9], [hx, hy - 12], [hx + 6, hy - 9], [hx, hy - 2]], hex('#2a1e30')); q.line(hx - 9, hy - 8, hx, hy - 14, shine); q.line(hx, hy - 14, hx + 9, hy - 8, shine); q.line(hx - 7, hy - 8, hx, hy - 1, shine); q.line(hx, hy - 1, hx + 7, hy - 8, lit(metal, 0.8)) })
    scroll(hx + 11, hy + 2, 4, 1); before(p, q => bar(q, [hx - 11, hy - 2], [hx - 10, hy + 6], 3, metal, 1.5))
  } },

  /** The shaggy lizard of the swamp, low on bent arms with long fingers: bark-brown all over, a mane of mossy yellow-green spikes round its crown and down its back, a whip of a tail curled over it, and a great hanging mouth full of needles that drips. */
  sproutingThrinax: { w: 116, h: 80, body: 40, paint(p, view, step) {
    const s = legs(step), d = sink(step), w = [0, 1.5, 0, -1.5][step % 4], back = view === 'back', side = view === 'side', foot = 78
    const hide = hex('#6e4a34'), dark = hex('#3a2622'), pale = hex('#a87c56'), moss = hex('#98953a'), bright = hex('#c9c056'), shade = hex('#5a6228'), bone = hex('#efe2b4'), maw = hex('#3a0c12')
    // Hair in clumps that all hang one way.
    const shag = (x: number, y: number, rx: number, ry: number, t = 1, lean = 0.3): Fill => (u, v) => { const k = ((u - x) / rx) * 0.4 + ((v - y) / ry) * 0.85, c = Math.round(u + (v - y) * lean) + 300, r = Math.round(v) + 300 + (c % 4) * 3; return lit(c % 4 === 0 && r % 9 < 6 ? dark : c % 4 === 1 && r % 9 < 4 && k < 0.5 ? pale : k > 0.5 ? lit(hide, 0.68) : k < -0.45 ? lit(hide, 1.14) : hide, t) }
    const spike = (q: Pixels, x: number, y: number, a: number, long: number, wide = 6, t = 1) => { const u = Math.cos(a), v = Math.sin(a), tip: Pt = [x + u * long, y + v * long]; q.poly([[x - v * wide / 2, y + u * wide / 2], [x + u * long * 0.55 - v * wide * 0.42, y + v * long * 0.55 + u * wide * 0.42], [tip[0] - v * 0.8, tip[1] + u * 0.8], [tip[0] + v * 0.8, tip[1] - u * 0.8], [x + u * long * 0.55 + v * wide * 0.42, y + v * long * 0.55 - u * wide * 0.42], [x + v * wide / 2, y - u * wide / 2]], (m, n) => { const g = ((m - x) * u + (n - y) * v) / long, c = (m - x) * v - (n - y) * u; return lit(g < 0.2 ? shade : c > wide * 0.12 ? lit(moss, 0.8) : g > 0.55 || (Math.round(m) * 3 + Math.round(n) * 5) % 7 < 2 ? bright : moss, t) }) }
    const claws = (q: Pixels, x: number, y: number, us: number[], t = 1) => { for (const u of us) { limb(q, [[x, y - 5], [x + u * 0.7, y - 5], [x + u, y - 1]], 3, lit(hide, t), 2); q.rect(x + u - 0.5, y - 2, 2, 2, lit(bone, t)) } }
    const arm = (at: Pt[], us: number[], t: number, wide = 13) => before(p, q => { const f = at[at.length - 1]; claws(q, f[0], f[1], us, t); limb(q, at.map(([x, y], i): Pt => [x, i === at.length - 1 ? y - 5 : y]), wide, shag(at[1][0], at[1][1], 9, 13, t), 6); for (let i = 0; i < 3; i++) q.line(at[1][0] - 4 + i * 3, at[1][1], at[1][0] - 3 + i * 3, at[1][1] + 5, lit(dark, t)) })
    const drip = (q: Pixels, x: number, y: number) => { q.rect(x, y, 1, 4 + step % 4, hex('#dbe6a8')); q.rect(x - 0.5, y + 4 + step % 4, 2, 2, hex('#f2f6d0')) }
    if (side) {
      const hx = 90, hy = 44 + d
      arm([[72, 46 + d], [82 + s * 3, 60], [83 + s * 9, foot - (s < 0 ? 3 : 0)]], [-3, 2, 7], 0.66); arm([[32, 50 + d], [38 - s * 3, 63], [32 - s * 9, foot - (s > 0 ? 3 : 0)]], [-2, 3, 7], 0.66)
      before(p, q => rope(q, [[26, 46 + d], [9, 46 + d], [5, 32 + w], [14, 22 + w], [26, 21 + w], [32, 15 + w * 2]], 9, 1.4, (_t, i) => (i % 6 < 2 ? dark : hide)))
      before(p, q => { for (let i = 0; i < 5; i++) spike(q, 14 + i * 9, 45 - i * 4 + d, -2.1 + i * 0.05, 10 + (i % 2) * 3, 6, 0.75) })
      before(p, q => { q.poly(curve([[20, 50 + d], [26, 40 + d], [42, 32 + d], [60, 25 + d], [76, 24 + d], [90, 32 + d], [92, 48 + d], [80, 60 + d], [60, 60 + d], [42, 58 + d], [26, 60 + d]]), shag(56, 42 + d, 38, 18)) })
      before(p, q => { for (let i = 0; i < 11; i++) { const t = i / 10, x = 21 + t * 62, y = 47 - 24 * Math.sin(t * 1.75) + d; spike(q, x, y + 3, -2.2 + t * 0.75 + Math.sin(i * 2 + w) * 0.05, 9 + t * 7 + (i % 2) * 3, 7) } })
      // The head is half mouth, and hangs.
      before(p, q => { for (const [x, y, a, l] of [[-6, -13, -1.7, 14], [1, -12, -1.25, 13], [-12, -9, -2.2, 12], [-13, -2, -2.8, 9]]) spike(q, hx + x, hy + y, a, l, 7) })
      before(p, q => {
        q.poly([[hx - 13, hy - 8], [hx - 4, hy - 14], [hx + 6, hy - 11], [hx + 16, hy - 3], [hx + 20, hy + 2], [hx + 19, hy + 6], [hx + 5, hy + 6], [hx + 3, hy + 14], [hx + 15, hy + 20 + d], [hx + 13, hy + 25 + d], [hx + 9, hy + 24 + d], [hx + 7, hy + 28 + d], [hx + 3, hy + 23 + d], [hx - 8, hy + 16], [hx - 14, hy + 4]], shag(hx, hy, 17, 19, 1, -0.5))
        q.poly([[hx + 1, hy + 5], [hx + 18, hy + 5], [hx + 15, hy + 19 + d], [hx + 2, hy + 13]], maw); bar(q, [hx + 3, hy + 13], [hx + 11, hy + 15 + d], 3, hex('#9c3c3c'))
        for (let i = 0; i < 5; i++) { q.poly([[hx + 3 + i * 3.2, hy + 5], [hx + 6 + i * 3.2, hy + 5], [hx + 5 + i * 3.2, hy + 10 - (i % 2)]], bone); q.poly([[hx + 4 + i * 2.4, hy + 14 + i + d], [hx + 7 + i * 2.4, hy + 15 + i + d], [hx + 6 + i * 2.4, hy + 10 + i + d]], bone) }
        q.line(hx + 1, hy - 8, hx + 11, hy - 4, dark, 1); q.line(hx + 1, hy - 7, hx + 11, hy - 3, dark, 1); q.rect(hx + 5, hy - 3, 4, 2, hex('#ffcf4a')); q.rect(hx + 7, hy - 3, 1, 2, INK); q.rect(hx + 17, hy, 2, 1, INK)
      }); before(p, q => drip(q, hx + 7, hy + 27 + d))
      arm([[24 + 6, 50 + d], [25 + s * 2, 63], [22 + s * 9, foot - (s < 0 ? 3 : 0)]], [-2, 3, 7], 1, 15); arm([[66, 44 + d], [60 - s * 2, 60 + d], [65 - s * 9, foot - (s > 0 ? 3 : 0)]], [-3, 3, 8], 1, 16); return
    }
    const cx = 58, e = back ? -1 : 1, X = (u: number) => cx + e * u
    const mane = (y: number, r: number, n: number, far: number) => { for (let i = 0; i < n; i++) { const a = -Math.PI + 0.1 + ((Math.PI - 0.2) * i) / (n - 1); spike(p, cx + Math.cos(a) * r * 1.5, y + Math.sin(a) * r * 0.9, a + Math.sin(i * 3 + w) * 0.05, far + Math.sin(a) * -4 + (i % 2) * 4, 7) } }
    const whip = () => before(p, q => rope(q, back ? [[cx, 56 + d], [cx + 20, 60 + d], [cx + 44, 50 + w], [cx + 46, 30 + w], [cx + 32, 20 + w], [cx + 24, 10 + w * 2]] : [[X(-12), 46 + d], [X(-36), 48 + d], [X(-48), 34 + w], [X(-38), 18 + w], [X(-24), 14 + w], [X(-16), 8 + w * 2]], back ? 11 : 8, 1.4, (_t, i) => (i % 6 < 2 ? dark : hide)))
    const fore = (t = 1) => { for (const u of [-1, 1]) { const up = u * s > 0 ? 4 : 0; arm([[cx + u * 22, 42 + d], [cx + u * 40, 52 + d - up], [cx + u * 42, foot - up]], [-7, 0, 7], t * (u * e > 0 ? 0.88 : 1), 17) } }
    const hind = (t: number) => { for (const u of [-1, 1]) { const up = u * s < 0 ? 3 : 0; arm([[cx + u * 13, 52 + d], [cx + u * 20, 62 - up], [cx + u * 20, foot - 2 - up]], [-5, 0, 5], t, 14) } }
    const trunk = (y: number, rx: number, ry: number) => before(p, q => { q.ellipse(cx, y, rx, ry, shag(cx, y, rx, ry)) })
    if (back) {
      fore(0.8); before(p, () => mane(34 + d, 17, 9, 10)); trunk(40 + d, 29, 18); before(p, q => { for (const u of [-1, 1]) for (let i = 0; i < 3; i++) spike(q, cx + u * (13 + i * 6), 31 + i * 5 + d, -Math.PI / 2 + u * (0.4 + i * 0.25), 11, 7) })
      hind(1); trunk(54 + d, 20, 14); before(p, q => { for (let i = 0; i < 5; i++) for (const u of i % 2 ? [-5, 5] : [0]) spike(q, cx + u, 30 + i * 7 + d, -Math.PI / 2 + u * 0.06, 13, 8) }); whip(); return
    }
    whip(); hind(0.6); before(p, () => mane(35 + d, 19, 13, 8)); trunk(40 + d, 30, 18); fore()
    const hy = 39 + d
    before(p, q => { for (let i = 0; i < 9; i++) { const a = -Math.PI + 0.12 + ((Math.PI - 0.24) * i) / 8; spike(q, cx + Math.cos(a) * 15, hy - 5 + Math.sin(a) * 12, a, 10 + (i % 2) * 3 - Math.sin(a) * 1, 7) } })
    before(p, q => {
      q.poly([[cx - 18, hy - 5], [cx - 14, hy - 12], [cx - 6, hy - 17], [cx + 6, hy - 17], [cx + 14, hy - 12], [cx + 18, hy - 5], [cx + 16, hy + 4], [cx + 13, hy + 20 + d], [cx + 7, hy + 27 + d], [cx + 4, hy + 24 + d], [cx, hy + 32 + d], [cx - 4, hy + 25 + d], [cx - 7, hy + 27 + d], [cx - 13, hy + 20 + d], [cx - 16, hy + 4]], shag(cx, hy, 18, 24, 1, 0))
      q.poly([[cx - 11, hy + 3], [cx - 4, hy + 1], [cx + 4, hy + 1], [cx + 11, hy + 3], [cx + 9, hy + 19 + d], [cx + 4, hy + 23 + d], [cx - 4, hy + 23 + d], [cx - 9, hy + 19 + d]], maw); q.ellipse(cx, hy + 18 + d, 4, 3.4, hex('#9c3c3c'))
      for (let i = 0; i < 6; i++) { const x = cx - 10.5 + i * 3.6; q.poly([[x, hy + 2], [x + 3, hy + 2], [x + 1.5, hy + 9 - (i === 2 || i === 3 ? 2 : 0)]], bone); if (i && i < 6) q.poly([[x - 1.2, hy + 23 + d - (i === 1 || i === 5 ? 3 : 0)], [x + 1.6, hy + 23 + d - (i === 1 || i === 5 ? 3 : 0)], [x + 0.2, hy + 16 + d - (i === 1 || i === 5 ? 3 : 0)]], bone) }
      for (const u of [-1, 1]) { const l = u < 0 ? cx - 11 : cx + 6; q.rect(l, hy - 5, 5, 3, hex('#ffcf4a')); q.rect(l + (u < 0 ? 3 : 1), hy - 5, 1, 3, INK); for (const k of [0, 1, 2]) q.line(cx + u * 13, hy - 10 + k, cx + u * 3, hy - 6 + k, dark); q.rect(cx + u * 2 - (u > 0 ? 0 : 1), hy - 1, 2, 1, INK) }
      q.rect(cx - 2, hy - 8, 4, 2, dark); q.rect(cx - 1, hy - 5, 2, 3, pale)
    }); before(p, q => drip(q, cx, hy + 30 + d - 1))
  } },

  /** The blind seer of Naya as her painting has her: a stern face with shining white eyes and curls drawn at the temples, a black fringe under one broad leaf, a red spider-flower on one side of her head and a hibiscus on the other, and white lilies all round, which here go on down as her mantle. */
  mayael: { w: 84, h: 96, body: 64, glow: 0.06, paint(p, view, step) {
    const s = legs(step), d = sink(step), w = [0, 1, 0, -1][step % 4], back = view === 'back', side = view === 'side', foot = 94
    const skin = hex('#d99a6c'), brown = hex('#a86444'), hair = hex('#2a1620'), red = hex('#d22a22'), wine = hex('#8c1822'), cream = hex('#f6f0dc'), grey = hex('#c2c4a4'), green = hex('#4c7c3a'), dark = hex('#1f4434'), mid = hex('#2f6044'), yolk = hex('#e8b83c')
    const petals = (q: Pixels, x: number, y: number, r: number, n: number, turn: number, wide: number, f: RGB, g: RGB) => { for (let i = 0; i < n; i++) { const a = turn + (i * Math.PI * 2) / n, u = Math.cos(a), v = Math.sin(a) * 0.92, k = wide * r, t: Pt = [x + u * r, y + v * r]; q.poly([[x, y], [x + u * r * 0.55 - v * k, y + v * r * 0.55 + u * k], t, [x + u * r * 0.55 + v * k, y + v * r * 0.55 - u * k]], (m, o) => ((m - x) * v - (o - y) * u > k * 0.1 ? g : f)) } }
    const lily = (x: number, y: number, r: number, turn = 0, t = 1) => before(p, q => { petals(q, x, y, r, 6, turn, 0.3, lit(cream, t), lit(grey, t)); q.ellipse(x, y, r * 0.2 + 0.4, r * 0.2 + 0.4, yolk) })
    // One that hasn't opened wide: three petals hanging.
    const bell = (x: number, y: number, r: number, u: number) => before(p, q => { q.ellipse(x, y, r * 0.7, r * 0.6, cream); for (const k of [-0.7, 0, 0.7]) q.poly([[x + k * r - r * 0.35, y], [x + k * r + r * 0.4, y], [x + (k * 1.2 + u * 0.3) * r, y + r]], k > 0.3 ? grey : cream); q.line(x - r * 0.3, y + 1, x - r * 0.2, y + r * 0.6, grey) })
    const hibiscus = (x: number, y: number, u: number) => before(p, q => { petals(q, x, y, 11.5, 5, -1.1 + w * 0.03, 0.46, red, lit(red, 0.78)); q.ellipse(x, y, 2.5, 2.5, wine); q.line(x, y, x + u * 8, y - 3, hex('#ffb43c'), 2); q.rect(x + u * 7, y - 5, 3, 4, hex('#ffd76a')) })
    const spider = (x: number, y: number) => before(p, q => { q.ellipse(x, y, 7, 7, wine); for (let i = 0; i < 16; i++) { const a = i * 0.3927 + (i % 2) * 0.12, r = 10 - (i % 3) + Math.sin(i + step * 1.57) * 0.5; rope(q, [[x + Math.cos(a) * 2, y + Math.sin(a) * 2], [x + Math.cos(a + 0.2) * r * 0.6, y + Math.sin(a + 0.2) * r * 0.6], [x + Math.cos(a + 0.5) * r, y + Math.sin(a + 0.5) * r]], 2, 1.3, i % 2 ? red : wine) } })
    const leaf = (q: Pixels, a: Pt, b: Pt, wide: number, f: RGB) => { const nx = -(b[1] - a[1]), ny = b[0] - a[0], n = Math.hypot(nx, ny), u = (nx / n) * wide, v = (ny / n) * wide, m: Pt = [a[0] * 0.55 + b[0] * 0.45, a[1] * 0.55 + b[1] * 0.45]; q.poly(curve([a, [m[0] + u, m[1] + v], b, [m[0] - u, m[1] - v], a], 5), (x, y) => ((x - a[0]) * nx + (y - a[1]) * ny > 0 ? lit(f, 1.15) : lit(f, 0.85))); q.line(a[0], a[1], b[0], b[1], lit(f, 1.5)) }
    const leaves = (x: number, y: number, rx: number, ry: number, n: number, off = 0) => { for (let i = 0; i < n; i++) { const a = off + (i * Math.PI * 2) / n; before(p, q => leaf(q, [x + Math.cos(a) * rx * 0.45, y + Math.sin(a) * ry * 0.45], [x + Math.cos(a) * rx + w * 0.5, y + Math.sin(a) * ry], 4.5, i % 3 ? dark : mid)) } }
    const shoe = (x: number, up: number, dir = 0) => before(p, q => { bar(q, [x, foot - 14], [x, foot - 3 - up], 4.5, brown); q.ellipse(x + dir, foot - 2 - up, 4, 2.4, skin); q.rect(x - 2, foot - 6 - up, 5, 1, cream) })
    // Her skirt is leaves laid like shingles.
    const skirt = (l: number, r: number, y: number, bl: number, br: number) => before(p, q => { q.poly([[l, y], [r, y], [br + w, foot - 9], [bl + w, foot - 9]], dark); for (let j = 0; j < 3; j++) { const t = (j + 0.6) / 3, n = 5 + (j > 0 ? 1 : 0), yy = y + (foot - 15 - y) * t, a = l + (bl - l) * t, b = r + (br - r) * t; for (let i = 0; i < n; i++) { const x = a + ((b - a) * (i + 0.5)) / n + w * t; leaf(q, [x, yy - 9], [x + (i - n / 2) * 0.5, yy + (j === 2 ? 10 + (i % 2) * 2 : 7)], 3.4, (i + j) % 3 ? mid : green) } } })
    const arm = (at: Pt[], t = 1) => { before(p, q => { limb(q, at, 5, lit(skin, t), 4); const h = at[at.length - 1]; q.ellipse(h[0], h[1] + 1, 2.8, 3, lit(skin, t)) }); before(p, q => { const [m, h] = at.slice(-2); bar(q, [m[0] * 0.5 + h[0] * 0.5, m[1] * 0.5 + h[1] * 0.5], [m[0] * 0.2 + h[0] * 0.8, m[1] * 0.2 + h[1] * 0.8], 6.5, lit(red, t)) }) }
    const plait = (at: Pt[]) => before(p, q => rope(q, at, 4, 3, (_t, i) => (i % 6 < 2 ? red : i % 6 === 2 ? wine : hair)))
    if (side) {
      const cx = 42, hx = 44, hy = 36 + d
      shoe(cx + 1 + s * 7, s < 0 ? 3 : 0, 2); shoe(cx - 1 - s * 7, s > 0 ? 3 : 0, 2); skirt(cx - 7, cx + 7, 62 + d, cx - 14 - Math.abs(s), cx + 13 + Math.abs(s)); leaves(hx - 6, hy, 23, 26, 6, 1.9)
      before(p, q => q.ellipse(hx - 4, hy, 15, 19, round(hair, hx - 4, hy, 16, 20)))
      lily(hx - 4, hy - 21 + w * 0.5, 9, 0.3, 0.92); lily(hx - 20, hy - 10, 9, 0.1); hibiscus(hx + 7, hy - 20, 1)
      before(p, q => {
        q.poly([[hx - 6, hy - 14], [hx + 9, hy - 14], [hx + 11, hy - 5], [hx + 11, hy - 1], [hx + 15, hy + 5], [hx + 12, hy + 7], [hx + 13, hy + 11], [hx + 10, hy + 16], [hx + 5, hy + 18], [hx - 4, hy + 12]], (x, y) => (x < hx || y > hy + 15 ? brown : skin))
        q.rect(hx + 6, hy - 1, 6, 3, WHITE); q.line(hx + 4, hy - 5, hx + 12, hy - 2, hair, 1); q.line(hx + 4, hy - 4, hx + 12, hy - 1, hair, 1); q.rect(hx + 6, hy + 2, 5, 1, brown); q.rect(hx + 9, hy + 10, 4, 2, hex('#8c3430'))
        for (const [x, y] of [[2, 1], [1, 2], [1, 4], [2, 5], [4, 5], [5, 4], [3, 7], [2, 9]]) q.rect(hx + x, hy + y, 1, 1, hex('#4a2a34'))
      })
      before(p, q => { q.poly([[hx - 8, hy - 16], [hx + 6, hy - 18], [hx + 12, hy - 12], [hx + 12, hy - 6], [hx + 2, hy - 6], [hx, hy + 6], [hx - 8, hy + 12]], hair); for (let i = 0; i < 4; i++) q.line(hx + 2 + i * 3, hy - 14, hx + 3 + i * 3, hy - 7, hex('#5a3440')) }); before(p, q => leaf(q, [hx - 2, hy - 21], [hx + 13, hy - 9], 6, green)); plait([[hx - 1, hy + 2], [hx, hy + 14], [hx - 2 + w, hy + 28]])
      spider(hx - 5, hy - 13); bell(hx - 15, hy + 1, 8, -0.5)
      arm([[cx + 1, 62 + d], [cx + 3 - s * 4, 70 + d], [cx + 7 - s * 7, 76 + d]])
      lily(hx - 17, hy + 14 + w * 0.5, 9.5, 0.5); bell(hx - 7, hy + 17, 8, 0); lily(hx + 9, hy + 23 - w * 0.5, 9, 0.2); lily(hx - 5, hy + 29, 10, 0.1); lily(hx - 17, hy + 27, 8, 0.7, 0.9); return
    }
    const cx = 42, e = back ? -1 : 1, X = (u: number) => cx + e * u, hy = 35 + d
    shoe(cx - 6, s > 0 ? 4 : 0); shoe(cx + 6, s < 0 ? 4 : 0); skirt(cx - 9, cx + 9, 62 + d, cx - 17, cx + 17); leaves(cx, hy + 2, 32, 30, 14, 0.2)
    if (back) {
      arm([[cx - 13, 62 + d], [cx - 20, 70 + d], [cx - 20, 78 + d + s]]); arm([[cx + 13, 62 + d], [cx + 20, 70 + d], [cx + 20, 78 + d - s]], 0.85)
      lily(cx - 23, hy - 15, 9, 0.2); lily(cx + 23, hy - 14, 9, 0.6, 0.92); lily(cx, hy - 24 + w * 0.5, 9, 0.3, 0.92)
      before(p, q => { q.ellipse(cx, hy, 15, 19, round(hair, cx, hy, 16, 20)); q.rect(cx - 12, hy, 24, 24, hair); for (let i = 0; i < 6; i++) q.line(cx - 10 + i * 4, hy - 12 + Math.abs(i - 2.5) * 2, cx - 11 + i * 4.4, hy + 22, hex('#5a3440')) }); before(p, q => leaf(q, [cx, hy - 23], [cx, hy - 9], 9, green)); hibiscus(X(14), hy - 15, e); spider(X(-14), hy - 13)
      for (const [x, y, r, t] of [[-25, 2, 9, 0.4], [25, 3, 9, 0.1], [-22, 17, 9, 0.2], [22, 18, 10, 0.5], [-12, 28, 9, 0.1], [12, 29, 9, 0.6], [0, 24, 10, 0.3], [-1, 36, 8, 0.1]]) lily(cx + x, hy + y + w * 0.4 * (x > 0 ? 1 : -1), r, t); return
    }
    arm([[cx - 13, 62 + d], [cx - 21, 70 + d], [cx - 20, 78 + d + s]]); arm([[cx + 13, 62 + d], [cx + 21, 70 + d], [cx + 20, 78 + d - s]], 0.88)
    lily(cx - 26, hy - 17, 10, 0.3); lily(cx - 4, hy - 26 + w * 0.5, 9, 0.5, 0.88); lily(cx + 25, hy - 6, 9, 0.1, 0.92); lily(cx - 28, hy - 2, 9, 0.6, 0.92)
    before(p, q => q.ellipse(cx, hy - 2, 15, 18, hair))
    before(p, q => {
      q.poly([[cx - 12, hy - 12], [cx + 12, hy - 12], [cx + 12, hy + 3], [cx + 8, hy + 11], [cx + 3, hy + 17], [cx - 3, hy + 17], [cx - 8, hy + 11], [cx - 12, hy + 3]], (x, y) => (x > cx + 7 || y > hy + 15 || (x < cx - 9 && y > hy + 4) ? brown : x < cx - 2 && y > hy + 3 && y < hy + 8 ? lit(skin, 1.12) : skin))
      for (const u of [-1, 1]) {
        const l = u < 0 ? cx - 10 : cx + 3; q.rect(l, hy - 1, 7, 2, WHITE); q.rect(l + 1, hy + 1, 5, 1, WHITE); q.rect(l + 1, hy + 2, 5, 1, hair); q.rect(l + 1, hy - 2, 5, 1, hair); q.line(cx + u * 11, hy - 6, cx + u * 2, hy - 2.5, hair); q.line(cx + u * 10, hy - 5, cx + u * 2, hy - 1.5, hair)
        for (const [x, y] of [[11, 2], [10, 3], [9, 3], [8, 4], [7, 5], [7, 6], [8, 7], [9, 6], [9, 5]]) q.rect(u < 0 ? cx - x - 1 : cx + x, hy + y, 1, 1, hex('#6a3430')); q.rect(u < 0 ? cx - 12 : cx + 11, hy - 3, 1, 1, hair)
      }
      q.rect(cx, hy + 3, 1, 3, lit(skin, 0.82)); q.rect(cx - 2, hy + 7, 4, 1, brown); q.rect(cx - 2, hy + 10, 4, 1, hex('#b04844')); q.rect(cx - 3, hy + 11, 6, 1, hex('#7c2428')); q.rect(cx - 2, hy + 12, 4, 1, hex('#d0605a'))
    })
    before(p, q => { q.poly([[cx - 13, hy - 6], [cx - 12, hy - 16], [cx, hy - 20], [cx + 12, hy - 16], [cx + 13, hy - 6], [cx + 9, hy - 7], [cx - 9, hy - 7]], hair); for (let i = 0; i < 7; i++) q.line(cx - 9 + i * 3, hy - 14, cx - 10 + i * 3.3, hy - 8, hex('#5a3440')) })
    plait([[cx - 13, hy - 3], [cx - 14, hy + 9], [cx - 13, hy + 23]]); plait([[cx + 13, hy - 3], [cx + 14, hy + 9], [cx + 13, hy + 23]])
    before(p, q => leaf(q, [cx, hy - 28], [cx, hy - 10], 10, green)); spider(cx - 15, hy - 15); hibiscus(cx + 15, hy - 17, 1)
    bell(cx - 22, hy + 6, 8, -0.4); bell(cx + 21, hy + 4, 8, 0.4); before(p, q => leaf(q, [cx + 20, hy], [cx + 25, hy - 7], 2.4, red))
    for (const [x, y, r, t] of [[-26, 18, 9, 0.2], [26, 17, 9, 0.5], [-16, 23, 10, 0.1], [16, 23, 10, 0.4], [-6, 31, 9, 0.3], [7, 32, 9, 0], [0, 27, 8, 0.5]]) lily(cx + x, hy + y + w * 0.4 * (x > 0 ? 1 : -1), r, t)
  }, spark(p, view, step) {
    // Her eyes, which see nothing here.
    const y = 35 + sink(step); if (view === 'front') for (const x of [32, 45]) { p.rect(x, y - 1, 7, 2, WHITE); p.rect(x + 2, y + 1, 3, 1, hex('#dff4ff')) } else if (view === 'side') p.rect(51, y, 5, 2, WHITE)
  } },

  /** The dragon of Jund coming down on you with its head slung low: a heavy bent neck the color of raw earth, a red skull with a crown of crooked spikes, a horn on the nose and a beak of a jaw, claws that hang from spiked elbows, brown wings beyond the picture's edge, and its mate, small in the sky behind, always a wingbeat out of step. */
  broodmateDragon: { w: 136, h: 114, body: 42, flies: true, paint(all, view, step) {
    const p = new Pixels(136, 104), lay = () => before(all, q => q.data.set(p.data, 136 * 10 * 4))
    const d = sink(step), w = [0, 3, 0, -3][step % 4], back = view === 'back', side = view === 'side'
    const red = hex('#b8402c'), hot = hex('#dd6a42'), hide = hex('#6b3a32'), dark = hex('#3a2024'), rust = hex('#8e4a38'), skin = hex('#84463a'), rib = hex('#4c2a2a'), horn = hex('#8a5a44'), bone = hex('#ecdcb4')
    const rough = (x: number, y: number, rx: number, ry: number, f: RGB = hide, t = 1): Fill => (u, v) => { const k = ((u - x) / rx) * 0.45 + ((v - y) / ry) * 0.85, c = (Math.round(u + Math.sin(v * 0.5) * 1.5) + 300) % 5; return lit(k < -0.5 ? (c < 2 ? hot : red) : k < -0.15 ? (c < 1 ? red : rust) : k > 0.45 ? (c < 1 ? f : dark) : c < 1 ? dark : f, t) }
    const thorn = (q: Pixels, a: Pt, b: Pt, wide: number, f: RGB = horn) => { const n = Math.hypot(b[0] - a[0], b[1] - a[1]), u = (-(b[1] - a[1]) / n) * wide * 0.5, v = ((b[0] - a[0]) / n) * wide * 0.5; q.poly([[a[0] + u, a[1] + v], [b[0] + u * 0.35, b[1] + v * 0.35], [b[0] - u * 0.35, b[1] - v * 0.35], [a[0] - u, a[1] - v]], (x, y) => (((x - a[0]) * u + (y - a[1]) * v) > 0 ? lit(f, 1.25) : lit(f, 0.75))) }
    const arms = (x: number, y: number, u: number, t: number) => { const k: Pt = [x + u * 9, y + 6], h: Pt = [x + u * 5, y + 20 - d]; before(p, q => { thorn(q, [k[0], k[1]], [k[0] + u * 9, k[1] - 8], 6, lit(red, t)); limb(q, [[x, y], k, h], 8, rough(x + u * 5, y + 9, 8, 12, hide, t), 5); for (const c of [-4, 0, 4]) { rope(q, [h, [h[0] + c, h[1] + 3], [h[0] + c * 1.3 + u, h[1] + 7]], 2.4, 1, lit(rust, t)); q.rect(h[0] + c * 1.3 + u - 0.5, h[1] + 7, 1, 2, lit(bone, t)) } }) }
    // The other one of the two, far off.
    const mate = (x: number, y: number, u: number) => { const l = -w * 0.9; before(all, q => { for (const k of [-1, 1]) { q.poly([[x + k, y], [x + k * 7, y - 7 + l], [x + k * 18, y - 4 + l * 1.6], [x + k * 13, y - 1 + l], [x + k * 11, y + 3 + l * 0.6], [x + k * 6, y + 1], [x + k * 4, y + 4]], k > 0 ? hex('#8c5a4c') : hex('#9c6858')); q.line(x + k, y, x + k * 7, y - 7 + l, hex('#6a3c36')); q.line(x + k * 7, y - 7 + l, x + k * 18, y - 4 + l * 1.6, hex('#6a3c36')) } q.ellipse(x, y + 1, 3, 5, hex('#a85844')); rope(q, [[x, y + 4], [x - u * 3, y + 9], [x - u * 7, y + 11]], 2.5, 1, hex('#8c4a3c')); q.ellipse(x + u * 4, y + 4, 3, 2.2, hex('#b8543c')); q.rect(x + u * 6, y + 5, 2, 1, hex('#b8543c')); q.rect(x + u * 3, y, 1, 2, hex('#6a3c36')); q.rect(x + u * 5, y + 1, 1, 2, hex('#6a3c36')) }) }
    const wing = (root: Pt, wrist: Pt, tips: Pt[], heel: Pt, t: number) => { before(p, q => bat(q, root, wrist, tips, heel, lit(skin, t), lit(rib, t))); before(p, q => { bar(q, root, wrist, 8, (x, y) => lit((Math.round(x * 2 + y) + 300) % 7 < 2 ? dark : y < root[1] + ((wrist[1] - root[1]) * (x - root[0])) / ((wrist[0] - root[0]) || 1) ? red : hide, t), 4); q.ellipse(wrist[0], wrist[1], 2.6, 2.6, lit(red, t)); thorn(q, wrist, [wrist[0], wrist[1] - 6], 4, lit(horn, t)) }) }
    // The head from its side, nose down and out, as the painting has it even where the rest of the dragon faces you.
    const head = (hx: number, hy: number) => {
      before(p, q => { for (const [a, b, c, g] of [[-6, -8, -10, -27], [0, -8, 0, -24], [6, -5, 9, -24], [11, -1, 18, -17], [-10, -3, -20, -17]]) thorn(q, [hx + a, hy + b], [hx + c, hy + g], 6, lit(red, 0.85)) })
      before(p, q => { q.poly([[hx - 10, hy + 2], [hx + 2, hy + 6], [hx + 18, hy + 20 + d], [hx + 21, hy + 27 + d], [hx + 15, hy + 28 + d], [hx + 9, hy + 25 + d], [hx - 4, hy + 17], [hx - 12, hy + 9]], rough(hx, hy + 14, 20, 16, hide, 0.9)); thorn(q, [hx + 2, hy + 20], [hx - 3, hy + 27], 4); thorn(q, [hx + 9, hy + 24 + d], [hx + 7, hy + 31 + d], 4) })
      before(p, q => { q.poly([[hx - 4, hy + 5], [hx + 20, hy + 10], [hx + 17, hy + 20 + d], [hx + 2, hy + 10]], hex('#3a0c10')); for (let i = 0; i < 6; i++) q.poly([[hx + 4 + i * 2.6, hy + 9 + i * 1.9 + d], [hx + 7 + i * 2.6, hy + 11 + i * 1.9 + d], [hx + 7 + i * 2.6, hy + 7 + i * 1.5 + d]], bone) })
      before(p, q => {
        q.poly([[hx - 13, hy], [hx - 9, hy - 9], [hx, hy - 11], [hx + 9, hy - 8], [hx + 17, hy - 1], [hx + 25, hy + 4], [hx + 28, hy + 11], [hx + 27, hy + 17], [hx + 23, hy + 12], [hx + 10, hy + 9], [hx - 2, hy + 7], [hx - 11, hy + 7]], rough(hx + 6, hy, 20, 12, red))
        for (let i = 0; i < 6; i++) q.poly([[hx + 4 + i * 3.4, hy + 7 + i * 0.7], [hx + 7 + i * 3.4, hy + 8 + i * 0.7], [hx + 5.5 + i * 3.4, hy + 13 + i * 0.6]], bone); thorn(q, [hx + 22, hy + 4], [hx + 30, hy - 9], 7, red)
        q.line(hx + 1, hy - 5, hx + 12, hy - 1, dark, 2); q.rect(hx + 5, hy - 2, 4, 3, hex('#ffe9a0')); q.rect(hx + 7, hy - 2, 1, 3, INK); q.rect(hx + 23, hy + 7, 2, 2, INK)
      }); before(p, q => { thorn(q, [hx - 9, hy + 1], [hx - 19, hy - 3], 7, red); thorn(q, [hx - 4, hy - 8], [hx - 5, hy - 20], 6, red); thorn(q, [hx + 4, hy - 8], [hx + 5, hy - 17], 5, red) })
    }
    if (side) {
      const hx = 99, hy = 66 + d
      mate(112, 16, 1)
      wing([62, 42 + d], [78, 16 - w], [[90, 3 - w * 0.4 + 4], [102, 20 - w * 2], [100, 36 - w]], [70, 50], 0.72)
      before(p, q => rope(q, [[36, 50 + d], [22, 56 + d], [13, 70 + w], [20, 82 + w], [10, 90 + w]], 13, 1.6, (t, i) => (i % 6 < 2 ? dark : t < 0.5 ? hide : rust)))
      before(p, q => { for (let i = 0; i < 4; i++) thorn(q, [31 - i * 5, 48 + i * 6 + d], [24 - i * 6, 43 + i * 7 + d], 5, red) })
      const leg = (x: number, t: number, k: number) => before(p, q => { limb(q, [[x, 58 + d], [x + 4, 72 + d], [x - 8, 82 + k], [x - 4, 92 + k]], 14, rough(x, 70, 11, 16, hide, t), 5); for (const u of [-1, 4, 8]) { rope(q, [[x - 4, 92 + k], [x - 3 + u, 94 + k], [x - 2 + u * 1.2, 98 + k]], 2.6, 1.2, lit(rust, t)); q.rect(x - 2 + u * 1.2 - 0.5, 98 + k, 1, 2, lit(bone, t)) } })
      leg(46, 0.68, 1 - d); arms(76, 60 + d, 1, 0.68)
      before(p, q => { q.poly(curve([[28, 52 + d], [38, 42 + d], [56, 35 + d], [74, 38 + d], [86, 50 + d], [82, 66 + d], [64, 70 + d], [44, 66 + d], [30, 60 + d]]), rough(58, 53 + d, 31, 18)); for (let i = 0; i < 4; i++) q.line(58 + i * 5, 62 + d, 60 + i * 5, 68 + d, rust) })
      before(p, q => limb(q, curve([[66, 50 + d], [82, 45 + d], [93, 51 + d], [96, 62 + d]], 6), 24, (x, y) => { const a = Math.round(Math.atan2(y - 66 - d, x - 74) * 14) + 90, r = Math.hypot(x - 74, y - 66 - d); return r > 29 ? red : r > 25 ? rust : a % 4 < 1 ? dark : r < 15 ? lit(hide, 0.72) : hide }, 15)); before(p, q => { const c = curve([[62, 37 + d], [76, 36 + d], [89, 40 + d], [96, 48 + d]]); c.forEach(([x, y], i) => q.ellipse(x, y, 3, 2.5, i % 5 < 2 ? hot : red)); for (let i = 4; i < c.length; i += 9) thorn(q, [c[i][0], c[i][1]], [c[i][0] - 1 + i * 0.1, c[i][1] - 8], 5, red) })
      leg(40, 1, d - 1)
      head(hx, hy)
      arms(66, 62 + d, -0.6, 1); wing([60, 42 + d], [44, 14 - w], [[24, 5 - w * 0.5 + 2], [7, 24 - w * 2], [6, 44 - w * 1.4], [22, 54 - w]], [44, 52 + d], 1); lay(); return
    }
    const cx = 68, e = back ? -1 : 1, X = (u: number) => cx + e * u
    mate(X(42), 13, e)
    const wings = () => { for (const u of [-1, 1]) wing([cx + u * 10, 42 + d], [cx + u * 30, 22 - w], [[cx + u * 52, 24 - w * 1.6], [cx + u * 64, 42 - w * 2], [cx + u * 56, 60 - w * 1.4], [cx + u * 38, 64 - w * 0.7]], [cx + u * 12, 62 + d], u * e > 0 ? 0.88 : 1) }
    const shins = () => { for (const u of [-1, 1]) before(p, q => { const k = u > 0 ? d : 1 - d; limb(q, [[cx + u * 9, 62 + d], [cx + u * 17, 74 + d], [cx + u * 14, 89 + k]], 13, rough(cx + u * 13, 74, 9, 15, hide, u * e > 0 ? 0.8 : 0.92), 6); for (const c of [-5, 0, 5]) { rope(q, [[cx + u * 14, 90 + k], [cx + u * 14 + c, 92 + k], [cx + u * 14 + c * 1.2, 97 + k]], 2.6, 1.2, rust); q.rect(cx + u * 14 + c * 1.2 - 0.5, 97 + k, 1, 2, bone) } }) }
    const trail = (f = 1) => before(p, q => rope(q, [[cx, 62 + d], [cx + 3, 78 + d], [X(-10 - w), 90], [X(-25 - w), 95 - d], [X(-36 - w), 88]], 13, 1.5, (t, i) => lit(i % 6 < 2 ? dark : t < 0.5 ? hide : rust, f)))
    const trunk = () => before(p, q => { q.poly(curve([[cx - 15, 42 + d], [cx, 34 + d], [cx + 15, 42 + d], [cx + 16, 56 + d], [cx + 9, 69 + d], [cx - 9, 69 + d], [cx - 16, 56 + d], [cx - 15, 42 + d]]), rough(cx, 52 + d, 17, 18)) })
    if (back) {
      // From behind there is a spiked back, and the crown beyond the shoulders.
      before(p, q => { for (const [a, b, c, g] of [[-9, 33, -17, 17], [-3, 32, -4, 13], [4, 32, 6, 15], [9, 34, 18, 20]]) thorn(q, [cx + a, b + d], [cx + c, g + d], 6, red); q.ellipse(cx, 36 + d, 12, 8, rough(cx, 36 + d, 13, 9, red)) })
      arms(cx + 15, 52 + d, 1, 0.8); arms(cx - 15, 52 + d, -1, 0.8); wings(); shins(); trunk(); before(p, q => rope(q, [[cx, 64 + d], [cx + 1, 78 + d], [X(-10 - w), 90], [X(-25 - w), 95 - d], [X(-36 - w), 88]], 14, 1.5, (t, i) => (i % 6 < 2 ? dark : t < 0.5 ? hide : rust))); for (let i = 0; i < 5; i++) before(p, q => thorn(q, [cx, 47 + i * 8 + d], [cx, 37 + i * 8 + d], 8, red)); lay(); return
    }
    trail(0.85); wings(); shins(); trunk(); arms(cx - 16, 52 + d, -1, 1); arms(cx + 16, 52 + d, 1, 0.85)
    // The neck comes up, over and down, so the head hangs before the chest.
    const hy = 56 + d; before(p, q => { q.ellipse(cx, 43 + d, 13, 12, rough(cx, 43 + d, 14, 13)); q.ellipse(cx, 36 + d, 8, 5, rough(cx, 36 + d, 9, 6, red)) })
    before(p, q => limb(q, curve([[cx - 1, 42 + d], [cx - 5, 52 + d], [cx - 6, 60 + d]], 6), 23, (x, y) => (Math.abs(x - cx + 4) < 4 && y < 50 + d ? red : (Math.round(y + Math.abs(x - cx + 4) * 0.3) + 90) % 5 < 1 ? dark : x > cx + 2 ? lit(hide, 0.75) : hide), 18))
    head(cx - 7, hy + 2); lay()
  } },
} satisfies Record<string, Beast>
