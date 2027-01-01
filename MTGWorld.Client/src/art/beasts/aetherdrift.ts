import { type Fill, hex, lit, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, GOLD, INK, legs, orb, sink, WHITE } from './tools.ts'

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
/** The same with flesh on it: dark below, and lit along the top and left. */
const tube = (p: Pixels, at: Pt[], wide: number, f: RGB, end = wide) => {
  const off = (d: number) => at.map(([x, y]): Pt => [x - d, y - d])
  limb(p, at, wide, lit(f, 0.66), end); limb(p, off(wide * 0.1), wide * 0.72, f, end * 0.72); limb(p, off(wide * 0.2), wide * 0.28, lit(f, 1.28), end * 0.28)
}
/** Something in front of what is painted already, with a dark edge where the two meet to tell them apart. */
const before = (p: Pixels, draw: (q: Pixels) => void) => {
  const q = new Pixels(p.w, p.h), own = new Pixels(p.w, p.h)
  draw(q); own.data.set(q.data); q.outline()
  for (let y = 0; y < q.h; y++) for (let x = 0; x < q.w; x++) if (own.solid(x, y) || (q.solid(x, y) && p.solid(x, y))) { const k = (y * q.w + x) * 4; p.set(x, y, [q.data[k], q.data[k + 1], q.data[k + 2]]) }
}
const at = ([ax, ay]: Pt, [bx, by]: Pt, t: number): Pt => [ax + (bx - ax) * t, ay + (by - ay) * t]
/** A smooth way through some points, as so many more of them. */
const curve = (c: Pt[], n = 6): Pt[] => {
  const out: Pt[] = []
  for (let i = 0; i + 1 < c.length; i++) {
    const a = c[Math.max(0, i - 1)], b = c[i], d = c[i + 1], e = c[Math.min(c.length - 1, i + 2)]
    for (let k = 0; k < n; k++) { const t = k / n, f = (j: 0 | 1) => 0.5 * (2 * b[j] + (d[j] - a[j]) * t + (2 * a[j] - 5 * b[j] + 4 * d[j] - e[j]) * t * t + (3 * b[j] - a[j] - 3 * d[j] + e[j]) * t ** 3); out.push([f(0), f(1)]) }
  }
  out.push(c[c.length - 1]); return out
}

const BRASS = hex('#c07f34'), BRONZE = hex('#a8683a'), AETHER = hex('#35c8ee'), PALE = hex('#c4f8ff')

/** Aetherdrift. */
export const AETHERDRIFT = {
  /** A small round orange beast, all head and eyes, with green racing goggles pushed up between its ears, a black neckerchief with a copper button, and a paw of blue aether light that waves when it waves. */
  lootThePathfinder: { w: 74, h: 50, body: 37, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', cx = side ? 34 : 37, foot = 47, s = legs(step), d = sink(step), e = back ? -1 : 1, hy = 20 + d, by = 37 + d
    const fur = hex('#ee7a2c'), deep = hex('#b94d1c'), cream = hex('#ffe2b4'), dark = hex('#2c2f38'), grey = hex('#565d6b'), lens = hex('#3fae3a'), iris = hex('#a8a83a')
    const ear = (q: Pixels, x: number, y: number, tip: number, inner: boolean) => { q.poly([[x - 4, y], [x + tip - 1, y - 12], [x + tip + 1, y - 12], [x + 4, y]], inner ? fur : deep); if (inner) q.poly([[x - 2, y], [x + tip, y - 10], [x + 3, y]], cream) }
    const foots = (q: Pixels, x: number, up: number, f: RGB) => { q.ellipse(x, foot - 1 - up, 4, 2.6, f); for (const u of [-3, 0, 2]) q.set(x + u, foot + 1 - up, cream) }
    // An arm thrown up, with small claws.
    const paw = (q: Pixels, a: Pt, h: Pt, f: RGB) => { limb(q, [a, at(a, h, 0.5), h], 5, f, 4.4); for (const u of [-2.5, 0, 2.5]) { q.rect(h[0] + u - 1, h[1] - 4, 2, 3, f); q.set(h[0] + u, h[1] - 5, INK) } }
    const glass = (q: Pixels, x: number, y: number, rx: number) => { q.ellipse(x, y, rx + 1.3, 5.2, dark); q.ellipse(x, y, rx, 3.9, lens); q.line(x - rx * 0.3, y - 2, x + rx * 0.3, y + 2, hex('#8ff06a'), 1); q.set(x - 1, y - 2, hex('#d8ffc0')) }
    const eye = (q: Pixels, x: number, y: number, rx: number) => { q.ellipse(x, y, rx + 1, 5, cream); q.ellipse(x, y, rx, 4, iris); q.ellipse(x, y, rx - 1, 3, INK); q.rect(x - 1.5, y - 2, 2, 2, WHITE); q.set(x + 1, y + 1, hex('#5a86d8')) }
    const tail = (q: Pixels, x: number, dir: number) => limb(q, curve([[x, by + 5], [x + dir * 9, by + 6 + s], [x + dir * 13, by - 1], [x + dir * 11, by - 8 - s]], 4), 3, deep, 2)
    if (side) {
      before(p, q => tail(q, cx - 5, -1))
      before(p, q => { ear(q, cx + 2, hy - 7, 1, false); foots(q, cx + 1 + s * 3, s > 0 ? 0 : 1, deep) })
      before(p, q => paw(q, [cx + 3, by - 4], [cx + 13, by - 8 + s * 2], deep))
      before(p, q => { q.ellipse(cx - 1, by, 7.5, 8, ball(fur, cx - 1, by, 7.5, 8)); q.ellipse(cx + 3, by + 1, 3.5, 6, cream); for (const v of [-2, 2]) q.rect(cx - 8, by + v, 4, 1, deep) })
      before(p, q => foots(q, cx - s * 3, s < 0 ? 0 : s > 0 ? 1 : 0, fur))
      before(p, q => {
        q.ellipse(cx, hy, 11, 10, ball(fur, cx, hy, 11, 10)); q.ellipse(cx + 8, hy + 4, 7.5, 4.8, fur); q.ellipse(cx + 6, hy + 6, 7, 3.4, cream); q.rect(cx + 7, hy + 3, 8, 2, fur); q.rect(cx + 14, hy + 1, 2, 1, deep)
        q.line(cx + 4, hy + 7, cx + 9, hy + 6, INK); q.line(cx + 9, hy + 6, cx + 14, hy + 5, INK); q.set(cx + 7, hy + 7, WHITE); q.set(cx + 11, hy + 6, WHITE); q.rect(cx - 9, hy + 1, 5, 1, deep); q.rect(cx - 8, hy + 4, 4, 1, deep)
      })
      eye(p, cx + 5, hy, 3)
      before(p, q => { q.poly([[cx - 8, by - 9], [cx + 6, by - 8], [cx + 8, by - 2], [cx + 1, by - 5], [cx - 8, by - 6]], (x, y) => ((x + y) % 7 < 2 ? grey : dark)); q.poly([[cx - 8, by - 8], [cx - 14, by - 6 + d * 2], [cx - 9, by - 5]], dark) })
      before(p, q => { q.poly([[cx - 11, hy - 5], [cx + 7, hy - 9], [cx + 7, hy - 6], [cx - 11, hy - 1]], dark); ear(q, cx - 5, hy - 6, -3, true) })
      before(p, q => { q.poly([[cx, hy - 9], [cx - 1, hy - 14], [cx + 3, hy - 12], [cx + 6, hy - 15], [cx + 6, hy - 9]], cream); glass(q, cx + 8, hy - 7, 3) })
      before(p, q => paw(q, [cx - 3, by - 2], [cx + 10, by + 2 - s * 3], fur)); return
    }
    const X = (u: number) => cx + e * u
    if (!back) before(p, q => tail(q, cx + 5, 1))
    before(p, q => { foots(q, cx - 5, s > 0 ? 2 : 0, fur); foots(q, cx + 5, s < 0 ? 2 : 0, lit(fur, 0.86)) })
    before(p, q => { paw(q, [X(-6), by - 3], [X(-16), by - 10 - s * 2], back ? lit(fur, 0.9) : fur); paw(q, [X(6), by - 3], [X(16), by - 8 + s * 2], back ? fur : lit(fur, 0.88)) })
    before(p, q => { q.ellipse(cx, by, 9, 8.5, ball(fur, cx, by, 9, 8.5)); if (!back) { q.ellipse(cx, by + 1, 6, 7, cream); q.line(cx + 2, by + 3, cx - 1, by + 6, hex('#8d93a0')) } else for (const v of [-1, 2, 5]) q.rect(cx - 4 + (v > 4 ? 1 : 0), by + v, v > 4 ? 6 : 8, 1, deep) })
    before(p, q => { ear(q, cx - 9, hy - 6, -4, !back); ear(q, cx + 9, hy - 6, 4, !back) })
    if (back) {
      before(p, q => tail(q, cx - 2, -1))
      before(p, q => { q.poly([[cx - 8, by - 9], [cx + 8, by - 9], [cx + 6, by - 4], [cx, by - 1], [cx - 6, by - 4]], dark); q.poly([[cx, by - 5], [cx + 5, by + 1 + d], [cx + 1, by + 1]], grey) })
      before(p, q => { q.ellipse(cx, hy, 13, 10.5, ball(fur, cx, hy, 13, 10.5)); q.poly([[cx - 4, hy - 9], [cx - 3, hy - 14], [cx, hy - 11], [cx + 2, hy - 15], [cx + 4, hy - 9]], cream); for (const [u, v, w] of [[-4, 1, 8], [-3, 4, 6]]) q.rect(cx + u, hy + v, w, 1, deep) })
      p.poly([[cx - 13, hy - 4], [cx - 11, hy - 7], [cx + 11, hy - 7], [cx + 13, hy - 4], [cx + 12, hy - 3], [cx - 12, hy - 3]], (_, y) => (y < hy - 6 ? grey : dark)); p.rect(cx - 2, hy - 7, 4, 4, hex('#8d93a0')); return
    }
    before(p, q => {
      q.ellipse(cx, hy, 13.5, 10, ball(fur, cx, hy, 13.5, 10)); q.ellipse(cx + 9, hy + 5, 4.5, 4, cream); q.ellipse(cx - 9, hy + 5, 4, 4, cream); q.poly([[cx - 1, hy - 7], [cx + 2, hy - 7], [cx + 1, hy - 2], [cx, hy - 2]], cream)
      q.ellipse(cx, hy + 4, 8.5, 5.5, ball(fur, cx, hy + 3, 8.5, 6)); q.ellipse(cx, hy + 8, 6, 2.2, cream)
    })
    eye(p, cx - 7.5, hy, 3.4); eye(p, cx + 7.5, hy, 3.4)
    p.set(cx - 2, hy + 2, deep); p.set(cx + 1, hy + 2, deep); p.rect(cx - 1, hy - 3, 2, 3, grey)
    p.line(cx - 8, hy + 5, cx - 5, hy + 7, INK); p.rect(cx - 5, hy + 7, 10, 1, INK); p.line(cx + 4, hy + 7, cx + 7, hy + 5, INK); for (const u of [-4, 3]) p.rect(cx + u, hy + 8, 1, 1, WHITE)
    before(p, q => { q.poly([[cx - 9, by - 7], [cx + 9, by - 7], [cx + 6, by - 2], [cx - 1, by + 3], [cx - 6, by - 2]], (x, y) => ((x - y + 90) % 7 < 2 ? grey : dark)); q.ellipse(cx + 7, by - 5, 2.4, 2.4, BRASS); q.set(cx + 6, by - 6, hex('#ffd89a')) })
    before(p, q => { q.poly([[cx - 5, hy - 9], [cx - 5, hy - 16], [cx - 1, hy - 14], [cx + 3, hy - 18], [cx + 5, hy - 9]], (x, y) => (x + y) % 5 < 1 ? fur : cream) })
    before(p, q => { q.poly([[cx - 12, hy - 6], [cx - 7, hy - 9], [cx + 7, hy - 9], [cx + 12, hy - 6], [cx + 13, hy - 4], [cx, hy - 6], [cx - 13, hy - 4]], dark); glass(q, cx - 5.5, hy - 9, 4); glass(q, cx + 5.5, hy - 9, 4) })
  }, spark(p, view, step) {
    // The paw of light: bright at its edge, with the world showing through between.
    const q = new Pixels(p.w, p.h), side = view === 'side', x = side ? 64 : view === 'back' ? 64 : 9, y = side ? 27 : 21 - legs(step) * 2, tilt = side ? 1 : view === 'back' ? 1 : -1
    q.ellipse(x, y + 4, 4.8, 4.6, AETHER); for (const [u, v] of [[-4, -3], [0, -6], [4, -4]]) limb(q, [[x + u * 0.7, y + 2], [x + u + tilt * 0.5, y + v]], 3.4, AETHER, 3); limb(q, [[x - tilt * 3, y + 5], [x - tilt * 6, y + 2]], 3, AETHER)
    for (let j = 0; j < p.h; j++) for (let i = 0; i < p.w; i++) {
      if (!q.solid(i, j)) { if (q.solid(i - 1, j) && (i + j + step) % 3) p.set(i, j, hex('#f59ac0')); continue }
      if (!q.solid(i - 1, j) || !q.solid(i + 1, j) || !q.solid(i, j - 1) || !q.solid(i, j + 1)) p.set(i, j, PALE); else if ((i + j + step) % 2) p.set(i, j, AETHER)
    }
  } },

  /** A god of sunlit bronze as big as a gatehouse: a snarling head with light for eyes inside a striped headcloth, a pointed collar out past the shoulders, dark fur at the elbows, a torn cape, and two swords, one held low and the other up across the chest. */
  ketramoseTheNewDawn: { w: 86, h: 94, body: 43, glow: 0.12, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = side ? 42 : 43, X = (u: number) => cx + e * u, foot = 91, s = legs(step), d = sink(step), top = 33 + d, hip = 57 + d, hy = 20 + d, wind = [0, 2, 3, 1][step % 4]
    const skin = hex('#bd8340'), pale = hex('#f6d690'), gold = hex('#e0ab52'), dim = hex('#7d4d20'), dark = hex('#4a2c15'), cloth = hex('#6a4526'), fur = hex('#35200f')
    const cape = (q: Pixels, pts: Pt[]) => q.poly(pts, (x, y) => ((x + Math.floor(y / 7) + 90 + wind) % 8 < 3 ? dark : cloth))
    const leg = (q: Pixels, x: number, k: number, u: number, up: number, t: number) => {
      const f = lit(skin, t); tube(q, [[x, hip + 2], [x + k, hip + 16 - up]], 10, f, 8); tube(q, [[x + k, hip + 16 - up], [x + u, foot - 4 - up]], 8, f, 5)
      q.poly([[x + k - 3, hip + 15 - up], [x + k + 3, hip + 15 - up], [x + u + 2, foot - 6 - up], [x + u - 2, foot - 6 - up]], (a) => (a < x + (k + u) / 2 ? lit(gold, t) : lit(dim, t * 1.2)))
      if (side) { q.rect(x + u - 3, foot - 3 - up, 9, 3, f); q.rect(x + u - 3, foot - 1 - up, 10, 1, lit(dim, t)) } else { q.rect(x + u - 4, foot - 3 - up, 8, 3, f); for (const a of [-3, -1, 1]) q.rect(x + u + a, foot - 1 - up, 1, 1, lit(dim, t)) }
    }
    const sword = (q: Pixels, h: Pt, b: Pt) => { const g = at(h, b, 0.16), a = at(h, b, -0.14); bar(q, a, g, 2.4, dark); bar(q, g, at(h, b, 0.72), 3.4, dim, 4.6); bar(q, at(h, b, 0.72), b, 4.6, dim, 0.5); bar(q, [g[0] - 1, g[1]], [at(h, b, 0.72)[0] - 1, at(h, b, 0.72)[1]], 1.8, pale, 2.2); bar(q, [at(h, b, 0.72)[0] - 1, at(h, b, 0.72)[1]], b, 2.2, pale, 0.4); const n = Math.hypot(b[0] - h[0], b[1] - h[1]), u = -(b[1] - h[1]) / n * 4, v = (b[0] - h[0]) / n * 4; bar(q, [g[0] - u, g[1] - v], [g[0] + u, g[1] + v], 2.2, GOLD) }
    const arm = (q: Pixels, j: Pt[], t: number) => {
      tube(q, [j[0], j[1]], 9, lit(skin, t), 7); const a = at(j[0], j[1], 0.45), b = at(j[0], j[1], 0.62); bar(q, a, b, 8.6, lit(gold, t))
      tube(q, [j[1], j[2]], 7, lit(skin, t), 5)
      // Dark fur bound round the forearm, all on end.
      for (let i = 0; i < 9; i++) { const c = at(j[1], j[2], 0.02 + i * 0.075), k = i % 2 ? 5 : 4; q.line(c[0] - k, c[1] - 1, c[0] + k, c[1] + 1, i % 3 ? fur : dark, 1); q.rect(c[0] - 2, c[1], 4, 1, i % 3 ? fur : dim) }
      q.ellipse(j[2][0], j[2][1], 3, 3, lit(skin, t)); q.rect(j[2][0] - 2, j[2][1], 4, 1, lit(dim, t))
    }
    const stripes = (x: number, y: number) => ((y + 90 + Math.floor(Math.abs(x - cx) / 3)) % 4 < 2 ? dim : gold)
    if (side) {
      before(p, q => cape(q, [[cx + 1, top - 2], [cx - 8, top + 1], [cx - 14, hip - 6], [cx - 25 - wind, hip + 7], [cx - 33 - wind, hip + 21], [cx - 26 - wind, hip + 17], [cx - 23, hip + 25], [cx - 17, hip + 18], [cx - 13, hip + 27], [cx - 7, hip + 16], [cx - 3, hip + 20], [cx + 2, hip]]))
      before(p, q => { const h: Pt = [cx + 21, top + 21 + s]; sword(q, h, [cx + 35, top - 11 + s]); arm(q, [[cx + 3, top + 4], [cx + 9, top + 15], h], 0.78) })
      before(p, q => leg(q, cx + 1, 2 + s * 4, s * 9, s < 0 ? 2 : 0, 0.74))
      before(p, q => leg(q, cx - 1, 2 - s * 4, -s * 9, s > 0 ? 2 : 0, 1))
      before(p, q => { q.poly([[cx - 7, hip - 3], [cx + 7, hip - 3], [cx + 10, hip + 12], [cx - 9, hip + 13]], x => ((x + 90 + step) % 4 < 2 ? dim : gold)); q.poly([[cx + 4, hip - 2], [cx + 8, hip - 2], [cx + 13 + s, hip + 20], [cx + 7 + s, hip + 21]], (_, y) => (y % 5 < 1 ? dim : pale)) })
      before(p, q => { q.poly([[cx - 7, top], [cx + 6, top], [cx + 10, top + 7], [cx + 7, top + 14], [cx + 6, hip], [cx - 6, hip], [cx - 6, top + 12]], (x, y) => (x > cx + 4 ? pale : x < cx - 3 ? dim : y > top + 13 && y % 4 < 1 ? dim : skin)); q.line(cx + 2, top + 12, cx + 8, top + 11, dim); q.rect(cx - 7, hip - 4, 14, 2, gold); q.rect(cx - 7, hip - 2, 14, 1, dark); q.rect(cx - 7, hip - 1, 14, 2, pale) })
      before(p, q => { const h: Pt = [cx - 11, hip - 2 - s * 2]; sword(q, h, [cx - 31, hip + 22 - s]); arm(q, [[cx - 2, top + 4], [cx - 8, top + 14], h], 1) })
      before(p, q => q.poly([[cx - 15, top - 2], [cx - 4, top - 5], [cx + 5, top - 4], [cx + 11, top + 2], [cx + 3, top + 4], [cx - 8, top + 4]], (_, y) => (y < top - 1 ? pale : y > top + 2 ? dim : gold)))
      before(p, q => {
        q.poly([[cx + 3, hy - 11], [cx - 3, hy - 10], [cx - 8, hy - 4], [cx - 9, top + 4], [cx - 3, top + 9], [cx + 3, top + 6], [cx + 3, hy]], (x, y) => ((y + 90 + Math.floor((cx - x) / 2)) % 4 < 2 ? dim : gold)); q.poly([[cx - 2, hy - 10], [cx + 3, hy - 12], [cx + 7, hy - 9], [cx + 7, hy - 6], [cx - 3, hy - 6]], pale)
        q.poly([[cx, hy - 7], [cx + 7, hy - 7], [cx + 14, hy - 4], [cx + 15, hy], [cx + 7, hy + 2], [cx + 10, hy + 5], [cx + 11, hy + 9], [cx + 3, hy + 9], [cx, hy + 3]], (x, y) => (y < hy - 4 ? pale : x < cx + 3 ? dim : skin)); q.poly([[cx + 6, hy + 2], [cx + 15, hy], [cx + 11, hy + 6], [cx + 6, hy + 5]], dark)
        q.rect(cx + 13, hy - 4, 2, 2, dark); q.line(cx + 5, hy - 4, cx + 10, hy - 2, dark); q.rect(cx + 5, hy - 1, 3, 1, dim); q.rect(cx + 4, hy + 6, 3, 1, dim)
      }); return
    }
    before(p, q => cape(q, [[X(-11), top], [X(11), top], [X(15), hip + 4], [X(17), hip + 20], [X(11), hip + 15], [X(8), hip + 24], [X(0), hip + 18], [X(-6), hip + 27], [X(-13), hip + 18], [X(-20) - e * wind, hip + 23], [X(-23) - e * wind, hip + 12], [X(-36) - e * wind, hip + 9], [X(-26) - e * wind, hip - 2], [X(-17), top + 12]]))
    const low = (q: Pixels) => { const h: Pt = [X(-21), hip - 1 + s]; sword(q, h, [X(-34), hip + 29 + s]); arm(q, [[X(-13), top + 4], [X(-19), top + 14], h], back ? 0.84 : 1) }
    const high = (q: Pixels) => { const h: Pt = [X(25), hip - 5 - s]; arm(q, [[X(13), top + 4], [X(20), top + 13], h], back ? 1 : 0.86) }
    if (back) before(p, high)
    before(p, q => { leg(q, cx - 6, -2, -4, s > 0 ? 3 : 0, back ? 0.9 : 1); leg(q, cx + 6, 2, 4, s < 0 ? 3 : 0, back ? 1 : 0.84) })
    before(p, q => {
      q.poly([[cx - 9, hip - 2], [cx + 9, hip - 2], [cx + 12, hip + 12], [cx + 6, hip + 15], [cx - 6, hip + 15], [cx - 12, hip + 12]], x => ((x + 90) % 4 < 2 ? dim : gold))
      if (!back) { q.poly([[cx - 4, hip - 2], [cx + 4, hip - 2], [cx + 5 - s, hip + 24], [cx - s, hip + 27], [cx - 5 - s, hip + 24]], (x, y) => (x < cx - 3 ? pale : y % 6 < 1 ? dim : x > cx + 2 ? dim : gold)) }
    })
    before(p, q => {
      q.poly([[cx - 14, top + 1], [cx + 14, top + 1], [cx + 11, top + 12], [cx + 8, hip], [cx - 8, hip], [cx - 11, top + 12]], x => (x < cx - 7 ? pale : x > cx + 6 ? dim : skin))
      if (!back) { q.line(cx - 9, top + 11, cx - 2, top + 12, dim); q.line(cx + 2, top + 12, cx + 9, top + 11, dark); q.rect(cx - 1, top + 6, 1, 15, dim); for (const v of [15, 18]) { q.rect(cx - 5, top + v, 4, 1, dim); q.rect(cx + 1, top + v, 4, 1, dim) } }
      q.rect(cx - 9, hip - 5, 18, 2, gold); q.rect(cx - 9, hip - 3, 18, 1, dark); q.rect(cx - 9, hip - 2, 18, 3, pale); q.rect(cx + 4, hip - 2, 5, 3, gold); if (!back) q.poly([[cx - 4, hip - 4], [cx + 4, hip - 4], [cx, hip + 4]], (x, y) => (y < hip - 2 || Math.abs(x + 0.5 - cx) > 2 - (y - hip) / 2 ? dim : pale))
    })
    if (back) before(p, q => cape(q, [[X(-13), top], [X(13), top], [X(13), hip + 4], [X(17), hip + 18], [X(9), hip + 14], [X(5), hip + 23], [X(-2), hip + 17], [X(-8), hip + 26], [X(-15), hip + 17], [X(-25) - e * wind, hip + 18], [X(-34) - e * wind, hip + 9], [X(-21), hip]]))
    before(p, low); if (!back) before(p, high)
    before(p, q => q.poly([[cx - 21, top - 1], [cx - 9, top - 5], [cx + 9, top - 5], [cx + 21, top - 1], [cx + 10, top + 5], [cx, top + 8], [cx - 10, top + 5]], (x, y) => (y < top - 2 ? pale : y > top + 2 ? dim : Math.abs(x + 0.5 - cx) % 5 < 1 ? dim : gold)))
    before(p, q => {
      if (back) { q.poly([[cx - 7, hy - 8], [cx - 4, hy - 12], [cx + 4, hy - 12], [cx + 7, hy - 8], [cx + 10, hy - 2], [cx + 11, top + 4], [cx + 4, top + 7], [cx + 2, top + 16], [cx - 2, top + 16], [cx - 4, top + 7], [cx - 11, top + 4], [cx - 10, hy - 2]], stripes); q.rect(cx - 1, top + 9, 2, 2, pale); q.rect(cx - 7, hy - 9, 14, 2, pale); return }
      q.poly([[cx - 6, hy - 11], [cx + 6, hy - 11], [cx + 10, hy - 2], [cx + 12, top + 10], [cx + 5, top + 10], [cx + 4, hy], [cx - 4, hy], [cx - 5, top + 10], [cx - 12, top + 10], [cx - 10, hy - 2]], stripes); q.poly([[cx - 6, hy - 12], [cx + 6, hy - 12], [cx + 8, hy - 7], [cx - 8, hy - 7]], pale); q.rect(cx - 1, hy - 13, 2, 4, gold)
    })
    if (back) return
    before(p, q => { const h: Pt = [X(25), hip - 5 - s]; sword(q, h, [cx - 5, top + 2 - s]); q.ellipse(h[0], h[1], 3, 3, skin); q.rect(h[0] - 2, h[1], 4, 1, dim) })
    before(p, q => q.poly([[cx - 6, hy - 7], [cx + 6, hy - 7], [cx + 8, hy], [cx + 7, hy + 5], [cx + 5, hy + 10], [cx + 2, hy + 12], [cx - 2, hy + 12], [cx - 5, hy + 10], [cx - 7, hy + 5], [cx - 8, hy]], x => (x < cx - 3 ? pale : x > cx + 2 ? dim : skin)))
    // A lion's broad nose over a roar.
    p.rect(cx - 2, hy - 6, 4, 8, gold); p.rect(cx - 2, hy - 6, 1, 7, pale); p.rect(cx - 2, hy + 1, 4, 2, dark); for (const u of [-6, 2]) p.rect(cx + u, hy, 4, 2, u < 0 ? pale : gold); p.line(cx - 6, hy - 5, cx - 2, hy - 3, dark); p.line(cx + 5, hy - 5, cx + 1, hy - 3, dark); p.rect(cx - 5, hy + 3, 10, 7, dark)
  }, spark(p, view, step) {
    const s = sink(step), hy = 20 + s, hot = hex('#fff8dc'), warm = hex('#ffd880'), cx = view === 'side' ? 42 : 43
    if (view === 'front') {
      p.rect(cx - 5, hy - 3, 3, 2, hot); p.rect(cx + 2, hy - 3, 3, 2, hot); p.rect(cx - 4, hy + 4, 8, 5, hex('#f0a840')); p.rect(cx - 2, hy + 5, 4, 3, hot)
      for (const u of [-4, 3]) { p.rect(cx + u, hy + 4, 1, 3, WHITE); p.set(cx + u, hy + 3, WHITE) } for (const u of [-3, 2]) p.rect(cx + u, hy + 7, 1, 2, WHITE)
    } else if (view === 'side') { p.rect(cx + 7, hy - 3, 3, 2, hot); p.poly([[cx + 8, hy + 3], [cx + 14, hy + 2], [cx + 11, hy + 5], [cx + 8, hy + 5]], hot); p.rect(cx + 13, hy + 1, 1, 3, WHITE) }
    // Sand that is still running off him.
    for (let i = 0; i < 9; i++) p.set(18 + ((i * 23) % 52), 60 + ((i * 11 + step * 7) % 31), i % 3 ? warm : hex('#d9a860'))
  } },

  /** The goddess on the road: the same jackal, now in the middle of a wide dish of brown brass with long pale ears, one blue-gloved hand up to shade her eyes as she looks for the others, in a purple tunic and a brass corset, a red cape and blue scarf blowing, with a long silver fork of a spear. */
  hazoretGodseeker: { w: 84, h: 90, body: 47, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = side ? 40 : 42, X = (u: number) => cx + e * u, foot = 87, s = legs(step), d = sink(step), top = 39 + d, hip = top + 17, hy = 25 + d, wind = [0, 2, 3, 1][step % 4]
    const plum = hex('#7c2c5c'), red = hex('#c02b48'), wine = hex('#7e1b3c'), blue = hex('#2f5cb8'), navy = hex('#1f3670'), coal = hex('#343b44'), ash = hex('#5b666e'), pale = hex('#f2c27a'), deep = hex('#7a4418'), bone = hex('#ead2a8'), silver = hex('#d4dde6'), steel = hex('#7f8b9a')
    const spear = (q: Pixels, h: Pt, lean: number) => {
      const a: Pt = [h[0] - lean * 2, h[1] - 24], b: Pt = [h[0] + lean * 2.4, foot - 1 - (s > 0 ? 1 : 0)]; bar(q, a, b, 2.6, steel); bar(q, [a[0] - 0.6, a[1]], [b[0] - 0.6, b[1]], 1.3, silver)
      q.poly([[a[0] - 4, a[1] - 5], [a[0] + 4, a[1] - 5], [a[0] + 2, a[1] + 3], [a[0] - 2, a[1] + 3]], x => (x < a[0] ? silver : steel)); for (const u of [-1, 1]) { q.line(a[0] + u * 3 - (u > 0 ? 0 : 1), a[1] - 5, a[0] + u * 4 - lean - (u > 0 ? 0 : 1), a[1] - 21, u > 0 ? steel : silver, 2); q.set(a[0] + u * 4 - lean - (u > 0 ? 0 : 1), a[1] - 22, WHITE) }
    }
    const ear = (q: Pixels, a: Pt, b: Pt, t: number) => { const n = Math.hypot(b[0] - a[0], b[1] - a[1]), u = -(b[1] - a[1]) / n * 2.7, v = (b[0] - a[0]) / n * 2.7, m = at(a, b, 0.55); q.poly([[a[0] + u * 0.7, a[1] + v * 0.7], [m[0] + u, m[1] + v], b, [m[0] - u, m[1] - v], [a[0] - u * 0.7, a[1] - v * 0.7]], lit(bone, t)); bar(q, at(a, b, 0.1), at(a, b, 0.75), 1.5, lit(hex('#b98a58'), t)) }
    // The dish: a toothed rim, a groove, a smooth ring and a hollow.
    const dish = (q: Pixels, x: number, y: number, rx: number, ry: number) => q.ellipse(x, y, rx, ry, (a, b) => {
      const u = (a + 0.5 - x) / rx, v = (b + 0.5 - y) / ry, r = Math.hypot(u, v), w = Math.floor((Math.atan2(v, u) + Math.PI) * 5.4) % 2, lights = u + v < -0.15
      return r > 0.93 ? (lights ? pale : BRASS) : r > 0.74 ? (w ? lit(BRASS, 1.12) : deep) : r > 0.68 ? deep : r > 0.5 ? (lights ? pale : lit(BRASS, 1.1)) : hex('#8f5822')
    })
    const streamer = (q: Pixels, at0: Pt[], wide: number) => { limb(q, curve(at0, 5), wide, blue, wide * 0.5); limb(q, curve(at0.map(([x, y]): Pt => [x + 1, y + 1]), 5), 1.4, navy) }
    // The arm that shades her eyes: blue to the elbow, brass above it, and a blue glove.
    const look = (q: Pixels, j: Pt[], t: number) => { tube(q, [j[0], j[1]], 6, lit(blue, t), 6); for (const k of [0.35, 0.65]) { const a = at(j[0], j[1], k); q.rect(a[0] - 2, a[1] - 1, 4, 1, lit(hex('#6f9cec'), t)) } bar(q, j[1], at(j[1], j[2], 0.82), 6.5, (x, y) => lit((x + y + 90) % 5 < 1 ? deep : BRASS, t * 1.1), 5); q.ellipse(j[1][0], j[1][1], 3, 3, lit(pale, t)); q.ellipse(j[2][0], j[2][1], 2.8, 2.8, lit(navy, t * 1.2)) }
    const fingers = (q: Pixels, [x, y]: Pt, dir: number, long: number) => { q.poly([[x, y - 2.5], [x + dir * long, y - 1], [x + dir * long, y + 1], [x, y + 2.5]], (_, v) => (v < y ? blue : navy)) }
    const hold = (q: Pixels, a: Pt, j: Pt, h: Pt, lean: number, t: number) => { spear(q, h, lean); tube(q, [a, j, h], 6, lit(plum, t), 4.6); q.ellipse(h[0], h[1], 2.6, 2.6, lit(hex('#8a5138'), t)) }
    const plates = (x: number, y: number) => { const v = y - top; return v > 12 ? (v % 4 < 1 ? deep : x < cx - 4 ? pale : BRASS) : v % 4 < 1 ? deep : v % 4 === 2 && (x + 90) % 3 < 1 ? pale : x < cx - 4 ? lit(BRASS, 1.25) : x > cx + 4 ? lit(BRASS, 0.78) : BRASS }
    if (side) {
      before(p, q => streamer(q, [[cx - 4, hy + 8], [cx - 15, hy + 11 - wind], [cx - 23, hy + 16 + wind], [cx - 33, hy + 14 - wind]], 5))
      before(p, q => q.poly([[cx - 2, top], [cx - 9, top + 3], [cx - 17, top + 15], [cx - 30 - wind, hip + 8], [cx - 35 - wind, hip + 18], [cx - 25 - wind, hip + 14], [cx - 18, hip + 21], [cx - 8, hip + 12], [cx, hip]], x => ((x + 90 + wind) % 7 < 3 ? wine : red)))
      before(p, q => { q.rect(cx + 4 + s * 4, foot - 2, 6, 3, BRASS); q.rect(cx - 6 - s * 4, foot - 2, 6, 3, deep) })
      before(p, q => q.poly([[cx - 6, hip - 3], [cx + 6, hip - 3], [cx + 9 + s, foot - 18], [cx + 11 + s * 3, foot - 2], [cx - 11 - Math.abs(s) * 4 - wind, foot - 1], [cx - 9, foot - 14]], (x, y) => ((x + 90 - Math.floor((x - cx) * (y - hip) / 62) + s) % 6 < 2 ? ash : coal)))
      before(p, q => q.poly([[cx - 5, top - 1], [cx + 4, top - 1], [cx + 8, top + 6], [cx + 5, top + 12], [cx + 7, hip], [cx - 6, hip], [cx - 4, top + 11], [cx - 6, top + 4]], plates))
      before(p, q => { ear(q, [cx - 1, hy - 8], [cx - 15, hy - 20], 0.86); ear(q, [cx + 1, hy - 7], [cx - 4, hy - 23], 1) })
      before(p, q => { q.poly([[cx - 3, hy - 7], [cx - 7, hy], [cx - 6, top + 3], [cx + 4, top + 3], [cx + 3, hy + 4]], navy); dish(q, cx, hy, 4.6, 13) })
      const brow: Pt = [cx + 11, hy - 5 + d]
      before(p, q => look(q, [[cx + 2, top + 3], [cx + 17, top - 1 - s], brow], 0.94))
      before(p, q => { q.poly([[cx, hy - 5], [cx + 5, hy - 5], [cx + 8, hy - 1], [cx + 14, hy + 1], [cx + 14, hy + 4], [cx + 8, hy + 6], [cx + 1, hy + 6]], (_, y) => (y < hy - 2 ? pale : y > hy + 3 ? deep : BRASS)); q.rect(cx + 12, hy, 3, 2, INK); q.line(cx + 7, hy + 4, cx + 13, hy + 3, INK); q.rect(cx + 5, hy - 2, 3, 2, INK); q.set(cx + 7, hy - 2, hex('#ffc24a')) })
      before(p, q => fingers(q, brow, -1, 6))
      before(p, q => hold(q, [cx - 2, top + 4], [cx + 4, top + 14], [cx + 20, top + 15 + s], -1, 1.1)); return
    }
    const cape = (q: Pixels) => q.poly([[X(-8), top], [X(9), top], [X(14), hip + 4], [X(17), hip + 16], [X(6), hip + 20], [X(-9), hip + 15], [X(-20) - e * wind, hip + 21], [X(-29) - e * wind, hip + 26], [X(-27) - e * wind, hip + 12], [X(-17), top + 12]], x => ((x + 90 + wind) % 8 < 3 ? wine : red))
    const scarf = (q: Pixels) => { streamer(q, [[X(-7), hy + 8], [X(-15), hy + 17 - wind], [X(-22), hy + 21 + wind], [X(-29), hy + 32]], 5); streamer(q, [[X(8), hy + 9], [X(17), hy + 21], [X(18) + e * wind, hy + 30], [X(25) + e * wind, hy + 37]], 5) }
    const grip = (q: Pixels) => hold(q, [X(-7), top + 4], [X(-13), top + 13], [X(-22), top + 16 + s], e, back ? 0.9 : 1.1)
    const brow: Pt = [X(11), hy - 6 + d]
    const shade = (q: Pixels) => look(q, [[X(7), top + 4], [X(23), top - 5 - s], brow], back ? 1 : 0.95)
    const skirt = (q: Pixels) => { q.rect(cx - 7, foot - (s > 0 ? 4 : 2), 5, 3, BRASS); q.rect(cx + 3, foot - (s < 0 ? 4 : 2), 5, 3, deep); q.poly([[cx - 7, hip - 3], [cx + 7, hip - 3], [cx + (back ? 13 : 10), foot - 18], [X(14) + e * wind, foot - 3], [X(3), foot - 2], [X(-11) - s, foot - 2], [cx - (back ? 13 : 9), foot - 18]], (x, y) => ((Math.floor(x + 90 - (x - cx) * ((y - hip) / 58)) + s) % 6 < 2 ? ash : coal)) }
    const ears = (q: Pixels) => { ear(q, [cx - 6, hy - 6], [cx - 19, hy - 20], 1); ear(q, [cx + 6, hy - 6], [cx + 15, hy - 22], 0.9) }
    before(p, scarf)
    if (back) {
      before(p, grip); before(p, shade); before(p, skirt); before(p, ears); before(p, cape)
      before(p, q => dish(q, cx, hy, 15, 13.5)); before(p, q => { q.ellipse(cx, hy, 8, 8.5, navy); q.poly([[cx - 8, hy], [cx + 8, hy], [cx + 10, top + 4], [cx, top + 8], [cx - 10, top + 4]], x => ((x + 90) % 5 < 2 ? navy : blue)); q.rect(cx - 7, hy - 3, 14, 2, BRASS) }); return
    }
    before(p, cape); before(p, skirt)
    before(p, q => { q.poly([[cx - 10, top + 2], [cx - 4, top - 2], [cx + 4, top - 2], [cx + 10, top + 2], [cx + 8, top + 8], [cx - 8, top + 8]], plum); q.poly([[cx - 7, top + 1], [cx + 7, top + 1], [cx + 8, top + 8], [cx + 5, top + 12], [cx + 8, hip], [cx - 8, hip], [cx - 5, top + 12], [cx - 8, top + 8]], plates) })
    before(p, q => q.poly([[cx - 8, hip - 1], [cx - 5, hip - 1], [cx - 10, hip + 15], [cx - 14, hip + 13]], red))
    before(p, grip); before(p, q => look(q, [[X(7), top + 4], [X(23), top - 5 - s], brow], 1))
    before(p, q => dish(q, cx, hy, 15, 13.5)); before(p, ears)
    // The jackal's face, and it is looking past you.
    before(p, q => q.poly([[cx - 6, hy - 5], [cx - 3, hy - 7], [cx + 3, hy - 7], [cx + 6, hy - 5], [cx + 5, hy + 1], [cx + 2, hy + 4], [cx + 1, hy + 8], [cx - 4, hy + 8], [cx - 5, hy + 4], [cx - 6, hy + 1]], x => (x < cx - 3 ? pale : x > cx + 2 ? hex('#8f5822') : lit(BRASS, 1.12))))
    p.rect(cx - 4, hy + 5, 4, 2, INK); p.rect(cx - 3, hy + 8, 3, 1, deep); for (const u of [-6, 1]) { p.rect(cx + u, hy - 2, 4, 2, INK); p.rect(cx + u, hy - 2, 2, 1, hex('#ffc24a')) }
    before(p, q => { q.ellipse(brow[0], brow[1], 2.8, 2.8, navy); fingers(q, brow, -1, 11) })
  } },

  /** A demon made of blue lightning: four white eyes up a long beak of a face, ribbed horns that curl down past its jaws, a bolt standing up out of its skull, one enormous open claw, and somebody's car in the other. */
  theSpeedDemon: { w: 96, h: 84, body: 43, flies: true, glow: 0.35, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = side ? 46 : 48, X = (u: number) => cx + e * u, foot = 81, s = legs(step), d = sink(step), beat = [0, -4, 1, 5][step % 4]
    const night = hex('#0e1740'), hide = hex('#1f5cb8'), sky = hex('#35b4ec'), coil = hex('#3a8fd0'), violet = hex('#3c2470'), haze = hex('#2a1a52')
    const wing = (q: Pixels, x: number, y: number, dir: number, len: number, t: number) => {
      const w: Pt = [x + dir * len * 0.45, y - 17 + beat], ends: Pt[] = [[x + dir * len, y - 7 + beat * 1.5], [x + dir * len * 0.98, y + 10 + beat], [x + dir * len * 0.68, y + 20], [x + dir * len * 0.3, y + 24]], rim: Pt[] = [[x, y], w]
      ends.forEach((a, i) => { rim.push(a); const n = ends[i + 1]; if (n) rim.push(at(at(a, n, 0.5), w, 0.28)) }); q.poly(rim, (a, b) => lit((a * dir * 2 + b + 400) % 11 < 4 ? haze : violet, t))
      bar(q, [x, y], w, 3.4, lit(hide, t), 2.4); for (const a of ends) bar(q, w, a, 2, lit(hide, t), 1); q.line(w[0], w[1], w[0] + dir, w[1] - 4, sky)
    }
    const arm = (q: Pixels, j: Pt[], t: number, dir: number) => {
      for (let i = 0; i < 2; i++) for (const k of [0.25, 0.6, 0.95]) { const a = at(j[i], j[i + 1], k); q.poly([[a[0] - 2, a[1]], [a[0] + dir * 5, a[1] - 7 + i * 2], [a[0] + 2, a[1] + 1]], lit(sky, t * 0.8)) }
      tube(q, [j[0], j[1]], 10, lit(hide, t), 7.5); tube(q, [j[1], j[2]], 8, lit(hide, t), 7); for (let i = 0; i < 2; i++) for (const k of [0.3, 0.5, 0.7]) { const a = at(j[i], j[i + 1], k); q.rect(a[0] - 2, a[1], 4, 1, lit(sky, t)) }
    }
    // The open hand, every finger as long as a man's arm.
    const claw = (q: Pixels, [x, y]: Pt, dir: number, t: number) => {
      for (const [u, v, a, b] of [[-7, -9, -5, -18], [1, -12, 4, -20], [8, -9, 14, -14], [10, -1, 17, 1], [-8, 3, -13, -2]]) { limb(q, [[x + dir * u * 0.3, y + v * 0.3], [x + dir * u, y + v]], 5, lit(hide, t), 4.4); bar(q, [x + dir * u, y + v], [x + dir * a, y + b], 4, lit(sky, t), 0.6); q.rect(x + dir * u - 1, y + v - 1, 2, 2, back ? sky : PALE) }
      q.ellipse(x, y, 6.5, 6, ball(lit(hide, t), x, y, 6.5, 6)); if (!back) { q.ellipse(x, y, 3.4, 3, sky); q.rect(x - 1, y - 1, 2, 2, PALE) }
    }
    // A car nose down, as a child holds a toy.
    const car = (q: Pixels, x: number, y: number) => {
      const paint = hex('#4aa8dc'), dull = hex('#2a6ca8'); for (const [u, v] of [[-7, -7], [5, -7], [-7, 5], [5, 5]]) q.rect(x + u, y + v, 3, 5, INK)
      q.rect(x - 5, y - 10, 10, 20, paint); q.rect(x + 2, y - 10, 3, 20, dull); q.rect(x - 4, y - 7, 8, 9, night); q.rect(x - 3, y - 4, 6, 4, paint); q.rect(x - 3, y + 4, 5, 1, dull); q.rect(x - 4, y + 9, 2, 2, WHITE); q.rect(x + 2, y + 9, 2, 2, WHITE)
    }
    const grab = (q: Pixels, [x, y]: Pt, t: number) => { q.ellipse(x, y, 7, 4.5, ball(lit(hide, t), x, y, 7, 4.5)); for (const u of [-5, -1, 3]) { limb(q, [[x + u, y + 1], [x + u + 1, y + 5]], 3.6, lit(hide, t), 3); bar(q, [x + u + 1, y + 5], [x + u - 1, y + 10], 3, sky, 0.5) } }
    const horn = (q: Pixels, pts: Pt[], t: number) => { const c = curve(pts, 7); limb(q, c, 7.5, lit(coil, t), 1.4); c.forEach((a, i) => { const w = 3.4 * (1 - i / c.length); if (i % 2) q.rect(a[0] - w, a[1], w * 2, 1, lit(i % 4 === 1 ? PALE : night, t)) }) }
    const leg = (q: Pixels, x: number, k: number, u: number, up: number, t: number) => { tube(q, [[x, 56 + d], [x + k, 64 - up], [x + u, foot - 4 - up]], 10, lit(hide, t), 5); for (const a of [-5, -1, 3]) bar(q, [x + u + (side ? 2 : 0), foot - 4 - up], [x + u + a + (side ? 3 : 0), foot - up], 3, lit(sky, t), 0.8); q.rect(x + k - 2, 62 - up, 4, 1, sky) }
    if (side) {
      before(p, q => { const t = curve([[cx - 8, 54 + d], [cx - 20, 60 + s], [cx - 31, 55], [cx - 39, 61 - s * 3]], 7); limb(q, t, 7, hide, 1.5); t.forEach((a, i) => { if (i % 3 === 1) q.poly([[a[0] - 2, a[1] - 2], [a[0] - 3, a[1] - 7], [a[0] + 2, a[1] - 2]], sky) }) })
      before(p, q => wing(q, cx - 5, 31 + d, -1, 30, 0.72))
      before(p, q => { const h: Pt = [cx + 30, 27 - s * 2]; arm(q, [[cx + 2, 34 + d], [cx + 17, 40], h], 0.78, -1); claw(q, h, 1, 0.84) })
      before(p, q => leg(q, cx - 3, 8 + s * 2, s * 7 + 2, s < 0 ? 2 : 0, 0.72))
      before(p, q => { q.poly([[cx - 12, 36 + d], [cx - 5, 27 + d], [cx + 6, 28 + d], [cx + 11, 37 + d], [cx + 6, 49 + d], [cx, 60 + d], [cx - 11, 59 + d]], ball(hide, cx - 1, 42, 13, 18)); for (const v of [0, 4, 8, 12]) q.line(cx + 1, 41 + v + d, cx + 8 - v * 0.5, 39 + v + d, sky, 1); for (const [a, b] of [[-8, 31], [-12, 38], [-12, 46]]) q.poly([[cx + a - 1, b + d + 3], [cx + a - 6, b + d - 4], [cx + a + 2, b + d - 1]], sky) })
      before(p, q => leg(q, cx - 5, 7 - s * 2, -s * 7, s > 0 ? 2 : 0, 1))
      before(p, q => wing(q, cx - 4, 30 + d, -1, 38, 1))
      before(p, q => { q.ellipse(cx + 13, 30 + d, 9, 8.5, ball(hide, cx + 13, 30 + d, 9, 8.5)); q.poly([[cx + 14, 23 + d], [cx + 21, 26 + d], [cx + 32, 38 + d], [cx + 31, 41 + d], [cx + 20, 37 + d], [cx + 12, 36 + d]], (x, y) => (y - 23 - d < (x - cx - 12) * 0.72 ? sky : hide)); q.poly([[cx + 12, 36 + d], [cx + 20, 39 + d], [cx + 26, 45 + d], [cx + 22, 46 + d], [cx + 11, 41 + d]], night); for (const a of [17, 20, 23]) q.rect(cx + a, 37 + d + (a - 17) * 0.7, 1, 3, PALE) })
      before(p, q => horn(q, [[cx + 9, 24 + d], [cx, 22 + d], [cx - 5, 31 + d], [cx + 1, 42 + d], [cx + 11, 44 + d], [cx + 16, 48 + d]], 1))
      before(p, q => { const h: Pt = [cx + 13, 58 + s * 2]; car(q, h[0] + 1, h[1] + 10); arm(q, [[cx - 4, 38 + d], [cx - 5, 51], h], 1, -1); grab(q, h, 1) }); return
    }
    before(p, q => { wing(q, cx - 7, 32 + d, -1, 37, 1); wing(q, cx + 7, 32 + d, 1, 37, 0.84) })
    const up = (q: Pixels) => { const h: Pt = [X(30), 25 - s * 2]; arm(q, [[X(14), 35 + d], [X(28), 42], h], back ? 1 : 0.92, e); claw(q, h, e, back ? 1 : 0.95) }
    const down = (q: Pixels) => { const h: Pt = [X(-29), 53 + s * 2]; car(q, h[0], h[1] + 11); arm(q, [[X(-14), 35 + d], [X(-30), 41], h], back ? 0.9 : 1, -e); grab(q, h, back ? 0.9 : 1) }
    if (back) { before(p, up); before(p, down) }
    before(p, q => { leg(q, cx - 7, -5, -6, s > 0 ? 3 : 0, 1); leg(q, cx + 7, 5, 6, s < 0 ? 3 : 0, 0.84) })
    before(p, q => { q.poly([[cx - 17, 33 + d], [cx - 9, 27 + d], [cx + 9, 27 + d], [cx + 17, 33 + d], [cx + 12, 48 + d], [cx + 9, 62 + d], [cx - 9, 62 + d], [cx - 12, 48 + d]], ball(hide, cx, 42, 17, 20)); if (!back) for (const v of [51, 54, 57, 60]) q.rect(cx - 6, v + d, 12, 1, sky) })
    if (back) {
      before(p, q => { const t = curve([[cx, 56 + d], [cx + 2, 66], [cx - 4 + s * 3, 73], [cx + 5 + s * 4, 79]], 6); limb(q, t, 7, hide, 1.6); t.forEach((a, i) => { if (i % 4 === 1) q.rect(a[0] - 2, a[1], 4, 1, sky) }) })
      before(p, q => { horn(q, [[cx - 5, 23 + d], [cx - 14, 20 + d], [cx - 18, 30 + d], [cx - 13, 40 + d]], 1); horn(q, [[cx + 5, 23 + d], [cx + 14, 20 + d], [cx + 18, 30 + d], [cx + 13, 40 + d]], 0.86) })
      before(p, q => orb(q, cx, 28 + d, 8.5, 9, hide)); for (let i = 0; i < 6; i++) before(p, q => q.poly([[cx - 3, 30 + i * 5 + d], [cx, 24 + i * 5 + d], [cx + 3, 30 + i * 5 + d]], x => (x < cx ? PALE : sky))); return
    }
    before(p, up); before(p, down)
    before(p, q => { horn(q, [[cx - 5, 26 + d], [cx - 14, 22 + d], [cx - 19, 32 + d], [cx - 16, 44 + d], [cx - 8, 51 + d]], 1.05); horn(q, [[cx + 5, 26 + d], [cx + 14, 22 + d], [cx + 19, 32 + d], [cx + 16, 44 + d], [cx + 8, 51 + d]], 0.9) })
    before(p, q => q.poly([[cx - 7, 42 + d], [cx + 7, 42 + d], [cx + 5, 53 + d], [cx, 56 + d], [cx - 5, 53 + d]], night))
    before(p, q => { q.poly([[cx - 6, 24 + d], [cx + 6, 24 + d], [cx + 10, 31 + d], [cx + 9, 40 + d], [cx + 4, 45 + d], [cx, 53 + d], [cx - 4, 45 + d], [cx - 9, 40 + d], [cx - 10, 31 + d]], x => (x > cx + 4 ? lit(hide, 0.7) : hide)); q.poly([[cx - 3, 26 + d], [cx + 3, 26 + d], [cx + 2, 42 + d], [cx, 52 + d], [cx - 2, 42 + d]], x => (x < cx ? PALE : sky)) })
    for (const u of [-1, 1]) { p.rect(cx + (u < 0 ? -9 : 3), 29 + d, 6, 5, night); p.rect(cx + (u < 0 ? -9 : 3), 35 + d, 6, 5, night); p.rect(cx + (u < 0 ? -6 : 4), 46 + d, 2, 4, PALE) }
  }, spark(p, view, step) {
    const d = sink(step), side = view === 'side', cx = side ? 46 : 48, back = view === 'back'
    const bolt = (x: number, y: number, dx: number, dy: number, n: number, seed: number, wide = 1) => { let a = x, b = y; for (let i = 1; i <= n; i++) { const t = i / n, j = Math.sin(seed * 7.3 + i * 4.1 + step * 2.6) * 2.6, u = x + dx * t + (Math.abs(dx) < Math.abs(dy) ? j : 0), v = y + dy * t + (Math.abs(dx) < Math.abs(dy) ? 0 : j); p.line(a, b, u, v, i % 2 ? WHITE : PALE, i < n - 1 ? wide : 1); a = u; b = v } }
    // What stands up out of its head.
    const hx = side ? cx + 11 : cx, lean = side ? -12 : 0
    bolt(hx - 1, 26 + d, lean, -22, 5, 1, 2); bolt(hx - 2, 25 + d, lean * 1.2 - 8, -17, 4, 2); bolt(hx + 2, 25 + d, lean * 0.4 + 8, -17, 4, 3); bolt(hx, 24 + d, lean - 3, -12, 3, 5)
    if (!back) {
      if (side) { for (const [a, b] of [[16, 27], [19, 31]]) { p.rect(cx + a, b + d, 3, 2, WHITE); p.rect(cx + a - 1, b + 2 + d, 3, 1, PALE) } bolt(cx + 24, 44 + d, 16, 11, 4, 4, 2) }
      else { for (const u of [-8, 4]) { p.rect(cx + u, 30 + d, 4, 3, WHITE); p.rect(cx + u + (u < 0 ? 1 : 0), 36 + d, 3, 3, WHITE) } bolt(cx - 2, 54 + d, -9, 13, 4, 6, 2); bolt(cx + 2, 54 + d, 10, 13, 4, 7, 2); bolt(cx, 55 + d, 1, 14, 4, 8, 2) }
    }
    // The smoke of burned tires.
    for (let i = 0; i < 22; i++) { const x = cx - 28 + ((i * 17 + step * 5) % 56), y = 82 - ((i * 7 + step) % 6); p.rect(x, y, i % 3 ? 2 : 4, 1, i % 2 ? AETHER : hex('#2c77c4')) }
  } },

  /** A dead lion as broad as a door, grey and wrapped in linen, in a gold crown, a purple hood and a great gold collar, roaring from a bronze racing chariot with the reins in one fist and a two-bladed axe swung up in the other. */
  zahurGlorysPast: { w: 92, h: 82, body: 42, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = side ? 42 : 46, X = (u: number) => cx + e * u, s = legs(step), d = sink(step)
    const skin = hex('#8c8a9c'), linen = hex('#b9b3ae'), seam = hex('#555266'), purple = hex('#5a2f8c'), plum = hex('#37195c'), gold = hex('#e2a840'), pale = hex('#ffe09a'), deep = hex('#8a5620'), umber = hex('#5a3320'), maw = hex('#4a1626')
    const wrap = (cx0: number, cy0: number, rx: number, ry: number): Fill => { const b = ball(skin, cx0, cy0, rx, ry) as (x: number, y: number) => RGB; return (x, y) => { const a = Math.floor(x * 0.5 + y + 200) % 7, c = Math.floor(y - x * 0.4 + 200) % 13; return a === 0 || c === 0 ? seam : a < 3 ? lit(b(x, y), 1.16) : b(x, y) } }
    // An axe with a blade to either side of its point, and a feathered guard above them.
    const axe = (q: Pixels, a: Pt, b: Pt) => {
      const n = Math.hypot(b[0] - a[0], b[1] - a[1]), dx = (b[0] - a[0]) / n, dy = (b[1] - a[1]) / n, P = (along: number, out: number): Pt => [b[0] + dx * along - dy * out, b[1] + dy * along + dx * out]
      bar(q, a, P(6, 0), 2.2, umber); for (const u of [-1, 1]) { q.poly([P(-3, u), P(-5, u * 7), P(1, u * 9), P(9, u * 7), P(18, u * 1), P(10, u * 3), P(3, u * 3.5)], u < 0 ? BRONZE : deep); q.poly([P(-4, u * 7), P(1, u * 9), P(9, u * 7), P(18, u * 1), P(8, u * 5.5), P(1, u * 7)], u < 0 ? pale : gold); bar(q, P(-7, 0), P(-11, u * 6), 2.4, gold, 0.8) } bar(q, P(-8, 0), P(4, 0), 3.4, gold, 1)
    }
    const arm = (q: Pixels, j: Pt[], t: number) => { tube(q, j, 12, lit(skin, t), 8); for (const k of [0.3, 0.7]) for (let i = 0; i < 2; i++) { const a = at(j[i], j[i + 1], k); q.line(a[0] - 4, a[1] - 1, a[0] + 3, a[1] + 2, lit(linen, t)); q.line(a[0] - 4, a[1], a[0] + 3, a[1] + 3, lit(seam, t)) } const h = j[2]; q.ellipse(h[0], h[1], 4.6, 4.2, lit(linen, t)); for (const u of [-3, -1, 1]) q.rect(h[0] + u, h[1] + 1, 1, 2, lit(seam, t)) }
    const crown = (q: Pixels, x: number, y: number, w: number) => { q.rect(x - w, y, w * 2, 3, gold); q.rect(x - w, y + 2, w * 2, 1, deep); for (let i = 0; i < 5; i++) { const u = x - w + 1 + (i * (w * 2 - 2)) / 4; q.poly([[u - 1.5, y + 1], [u + (i - 2) * 0.6, y - (i === 2 ? 6 : 4)], [u + 1.5, y + 1]], i < 3 ? pale : gold) } }
    const rim = (q: Pixels, x: number, y: number) => { q.ellipse(x, y, 4.5, 16, (a, b) => (a < x - 2 ? pale : (b + step * 2 + 40) % 8 < 2 ? deep : a > x + 1 ? deep : gold)); q.rect(x - 2, y - 2, 4, 4, umber) }
    if (side) {
      const wx = cx - 5, wy = 64
      const wheel = (q: Pixels, x: number, y: number, t: number) => {
        for (let i = 0; i < 6; i++) { const a = (i * Math.PI) / 3 + step * 0.26, c: Pt = [x + Math.cos(a) * 12, y + Math.sin(a) * 12]; bar(q, [x, y], c, 2.6, lit(BRONZE, t)) }
        q.ellipse(x, y, 15, 15, (a, b) => { const u = (a + 0.5 - x) / 15, v = (b + 0.5 - y) / 15, r = Math.hypot(u, v); return r < 0.76 ? null : lit(r > 0.94 ? deep : u + v < -0.3 ? pale : r < 0.82 ? deep : gold, t) }); q.ellipse(x, y, 4, 4, lit(gold, t)); q.ellipse(x, y, 2, 2, lit(umber, t))
      }
      before(p, q => { q.poly([[cx - 2, 32 + d], [cx - 12, 30 + d], [cx - 21, 37 + d + s], [cx - 29, 34 + d - s], [cx - 23, 43 + d], [cx - 12, 44 + d], [cx, 46 + d]], x => ((x + 90 + step) % 6 < 2 ? plum : purple)) })
      before(p, q => wheel(q, wx + 5, wy - 1, 0.6))
      // The pole, and what it ends in.
      before(p, q => { bar(q, [cx + 12, 66], [cx + 38, 61], 3.4, BRONZE, 2.6); limb(q, curve([[cx + 37, 61], [cx + 43, 57], [cx + 41, 51], [cx + 36, 54]], 4), 2.6, gold, 1.8) })
      before(p, q => { q.poly([[cx - 8, 50 + d], [cx + 9, 50 + d], [cx + 11, 66], [cx - 9, 66]], x => ((x + 90) % 6 < 2 ? plum : purple)); tube(q, [[cx + 3, 52 + d], [cx + 10, 58], [cx + 7, 67]], 10, skin, 7) })
      before(p, q => q.ellipse(cx + 2, 42 + d, 13, 12.5, wrap(cx + 2, 42 + d, 13, 12.5)))
      before(p, q => { q.poly([[cx - 9, 50 + d], [cx + 12, 48 + d], [cx + 12, 52 + d], [cx - 9, 54 + d]], (x, y) => (y > 51 + d ? deep : (x + 90) % 4 < 1 ? deep : pale)) })
      const fist: Pt = [cx + 23, 43 + d - s]
      before(p, q => arm(q, [[cx + 3, 36 + d], [cx + 11, 46 + d], fist], 0.9))
      before(p, q => { const h: Pt = [cx - 19, 15 + d + s * 2]; axe(q, [h[0] + 7, h[1] - 10], [h[0] - 7, h[1] + 11]); arm(q, [[cx - 5, 34 + d], [cx - 16, 29 + d], h], 1.06) })
      before(p, q => { q.poly([[cx - 12, 28 + d], [cx + 1, 25 + d], [cx + 17, 34 + d], [cx + 15, 42 + d], [cx + 5, 41 + d], [cx - 10, 35 + d]], (x, y) => ((x + y * 2 + 90) % 9 < 1 ? deep : y < 29 + d + (x - cx + 12) * 0.25 ? pale : gold)) })
      before(p, q => q.poly([[cx + 4, 12 + d], [cx - 4, 15 + d], [cx - 9, 26 + d], [cx - 2, 33 + d], [cx + 9, 36 + d], [cx + 10, 22 + d]], (x, y) => ((x - y + 180) % 7 < 2 ? plum : purple)))
      before(p, q => {
        q.poly([[cx + 3, 15 + d], [cx + 13, 14 + d], [cx + 22, 18 + d], [cx + 24, 21 + d], [cx + 23, 24 + d], [cx + 14, 25 + d], [cx + 19, 31 + d], [cx + 18, 35 + d], [cx + 8, 33 + d], [cx + 3, 26 + d]], (x, y) => (y < 17 + d ? linen : x < cx + 7 ? seam : skin)); q.poly([[cx + 12, 25 + d], [cx + 23, 24 + d], [cx + 19, 31 + d], [cx + 13, 30 + d]], maw)
        q.rect(cx + 22, 18 + d, 3, 3, INK); q.rect(cx + 20, 24 + d, 2, 4, WHITE); q.rect(cx + 16, 25 + d, 1, 2, WHITE); q.rect(cx + 17, 29 + d, 2, 3, WHITE); q.line(cx + 12, 18 + d, cx + 17, 20 + d, INK); q.rect(cx + 14, 20 + d, 3, 2, hex('#ffd257')); q.rect(cx + 8, 24 + d, 3, 1, seam); q.ellipse(cx + 5, 18 + d, 2.4, 3, linen); q.poly([[cx + 9, 32 + d], [cx + 17, 35 + d], [cx + 12, 39 + d]], linen)
      })
      before(p, q => crown(q, cx + 9, 12 + d, 7))
      // The car: a rail that sweeps up before him, and bronze leaves.
      before(p, q => { q.poly([[cx - 21, 67], [cx - 19, 61], [cx + 9, 60], [cx + 17, 48], [cx + 22, 47], [cx + 20, 60], [cx + 14, 69], [cx - 18, 70]], (x, y) => ((x + y + 90) % 9 < 2 ? umber : (x - y + 180) % 11 < 2 ? pale : BRONZE)); limb(q, curve([[cx - 21, 62], [cx - 4, 61], [cx + 10, 59], [cx + 17, 49], [cx + 23, 47]], 4), 2.6, gold) })
      before(p, q => wheel(q, wx, wy, 1))
      for (const v of [0, 3]) { const c = curve([[fist[0], fist[1] + v], [cx + 33, 48 + v + s], [cx + 38, 60]], 5); c.forEach((a, i) => { if (i) p.line(c[i - 1][0], c[i - 1][1], a[0], a[1], umber, 2) }) }
      return
    }
    const swing = (q: Pixels) => { const h: Pt = [X(-25), 15 + d + s * 2]; axe(q, [X(-18), h[1] - 11], [X(-32), h[1] + 12]); arm(q, [[X(-14), 34 + d], [X(-24), 29 + d], h], back ? 0.9 : 1.05) }
    const hood = (q: Pixels) => { q.poly([[cx - 8, 13 + d], [cx + 8, 13 + d], [cx + 13, 23 + d], [cx + 14, 33 + d], [cx - 14, 33 + d], [cx - 13, 23 + d]], (x, y) => ((x + (x < cx ? y : -y) + 180) % 7 < 2 ? plum : purple)) }
    before(p, q => q.poly([[X(6), 27 + d], [X(18), 25 + d], [X(25), 31 + d - s], [X(33), 29 + d + s], [X(27), 38 + d], [X(12), 42 + d]], x => ((x + 90 + step) % 6 < 2 ? plum : purple)))
    if (back) before(p, swing)
    before(p, q => { rim(q, cx - 27, 63); rim(q, cx + 27, 63); q.rect(cx - 24, 64, 48, 4, umber) })
    const torso = (q: Pixels) => { q.ellipse(cx, 42 + d, 17.5, 14, wrap(cx, 42 + d, 17.5, 14)); q.rect(cx - 12, 49 + d, 24, 7, wrap(cx, 42 + d, 17, 16)) }
    const belt = (q: Pixels) => { q.rect(cx - 13, 52 + d, 26, 4, (x, y) => (y > 54 + d ? deep : (x + 90) % 4 < 1 ? deep : pale)) }
    if (back) {
      before(p, q => arm(q, [[X(13), 36 + d], [X(21), 44 + d], [X(16), 48 + d - s]], 0.95))
      before(p, q => { tube(q, [[cx - 6, 58], [cx - 8, 72]], 10, skin, 8); tube(q, [[cx + 6, 58], [cx + 8, 72]], 10, lit(skin, 0.85), 8) })
      before(p, torso); before(p, q => { q.poly([[cx - 13, 54 + d], [cx + 13, 54 + d], [cx + 11, 64 + d], [cx + 4, 70 + d], [cx, 65 + d], [cx - 5, 71 + d], [cx - 11, 64 + d]], x => ((x + 90) % 6 < 2 ? plum : purple)) }); before(p, belt)
      // No back wall to a chariot: only the floor and the two rails.
      before(p, q => { q.rect(cx - 21, 71, 42, 5, (x, y) => (y > 74 ? umber : (x + 90) % 7 < 1 ? umber : y < 72 ? pale : BRONZE)); for (const u of [-1, 1]) limb(q, curve([[cx + u * 20, 72], [cx + u * 21, 60], [cx + u * 17, 52], [cx + u * 21, 47]], 4), 3.4, u < 0 ? gold : BRONZE) })
      before(p, q => limb(q, curve([[cx + 2, 60 + d], [cx + 5, 68], [cx - 2 + s * 3, 73], [cx - 6 + s * 4, 68]], 5), 3, skin, 4))
      before(p, q => { q.poly([[cx - 16, 27 + d], [cx + 16, 27 + d], [cx + 14, 35 + d], [cx, 39 + d], [cx - 14, 35 + d]], (x, y) => ((x + 90) % 8 < 1 ? deep : y < 30 + d ? pale : gold)) }); before(p, hood); before(p, q => crown(q, cx, 13 + d, 8)); return
    }
    before(p, torso)
    p.line(cx - 6, 46 + d, cx + 5, 47 + d, seam); p.rect(cx, 46 + d, 1, 6, seam)
    before(p, belt); before(p, swing)
    before(p, q => q.poly([[cx - 19, 30 + d], [cx - 13, 27 + d], [cx + 13, 27 + d], [cx + 19, 30 + d], [cx + 14, 39 + d], [cx, 44 + d], [cx - 14, 39 + d]], (x, y) => { const v = Math.hypot((x - cx) / 19, (y - 27 - d) / 17); return v > 0.9 ? pale : v > 0.8 ? deep : Math.floor(Math.atan2(y - 20 - d, x + 0.5 - cx) * 9) % 3 === 0 ? deep : gold }))
    before(p, hood)
    before(p, q => {
      q.ellipse(cx, 23 + d, 9.5, 9.5, ball(skin, cx, 23 + d, 9.5, 9.5)); q.ellipse(cx - 4.5, 24 + d, 4.5, 3.5, linen); q.ellipse(cx + 4.5, 24 + d, 4.5, 3.5, linen); q.poly([[cx - 7, 28 + d], [cx + 7, 28 + d], [cx + 5, 37 + d], [cx, 39 + d], [cx - 5, 37 + d]], skin)
      q.poly([[cx - 6, 26 + d], [cx, 25 + d], [cx + 6, 26 + d], [cx + 5, 34 + d], [cx + 3, 36 + d], [cx - 3, 36 + d], [cx - 5, 34 + d]], maw); q.rect(cx - 2, 32 + d, 4, 3, hex('#8c3a4c')); for (const u of [-5, 3]) { q.rect(cx + u, 26 + d, 2, 4, WHITE); q.rect(cx + u + (u < 0 ? 1 : 0), 33 + d, 1, 2, WHITE) } for (const u of [-2, 0, 1]) q.set(cx + u, 26 + d, WHITE)
      q.poly([[cx - 3, 20 + d], [cx + 3, 20 + d], [cx + 1, 24 + d], [cx - 1, 24 + d]], INK); q.rect(cx - 1, 15 + d, 2, 5, linen)
      for (const u of [-1, 1]) { q.line(cx + u * 2 - (u < 0 ? 1 : 0), 20 + d, cx + u * 7 - (u < 0 ? 1 : 0), 17 + d, INK); q.rect(cx + (u < 0 ? -6 : 3), 19 + d, 3, 2, hex('#ffd257')) }
    })
    before(p, q => crown(q, cx, 12 + d, 9))
    // The breast of the car, all openwork, with a roaring sun in the middle.
    before(p, q => {
      q.poly([[cx - 22, 54], [cx - 15, 58], [cx, 60], [cx + 15, 58], [cx + 22, 54], [cx + 20, 68], [cx + 11, 76], [cx - 11, 76], [cx - 20, 68]], (x, y) => { const u = Math.abs(x + 0.5 - cx); return (u + y) % 9 < 2 ? umber : (u - y + 180) % 11 < 1.6 ? pale : x > cx + 8 ? deep : BRONZE })
      limb(q, curve([[cx - 24, 53], [cx - 15, 57], [cx, 59], [cx + 15, 57], [cx + 24, 53]], 5), 3, gold); q.ellipse(cx, 67, 5.5, 5.5, gold); q.ellipse(cx, 67, 3.2, 3.2, pale); q.rect(cx - 2, 72, 4, 8, umber); q.rect(cx - 2, 77, 4, 3, gold)
    })
    for (const u of [0, 4]) p.line(cx + 12 + u * 0.5, 50 + d, cx - 1 + u * 0.5, 76, umber, 2)
    before(p, q => arm(q, [[X(14), 36 + d], [X(23), 46 + d], [X(13), 49 + d - s]], 0.95))
  }, spark(p, view, step) {
    // Embers off the track.
    const side = view === 'side'; for (let i = 0; i < 9; i++) { const x = side ? 20 - ((i * 7 + step * 5) % 18) : (i % 2 ? 8 : 74) + ((i * 5 + step * 3) % 9), y = 78 - ((i * 11 + step * 4) % (side ? 26 : 18)); p.rect(x, y, i % 3 ? 1 : 2, 1, i % 2 ? hex('#ffb84a') : hex('#ff7a2c')) }
  } },
} satisfies Record<string, Beast>
