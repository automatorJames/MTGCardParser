import { type Fill, hex, lit, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, INK, legs, orb, sink, slab, STEEL, WHITE } from './tools.ts'

type Pt = [number, number]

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
/** Something long and round through some points: its color by how far to the right of its way (-1 to 1), how far along in pixels, and as a part of the whole. */
const tube = (p: Pixels, at: Pt[], wide: (t: number) => number, skin: (u: number, s: number, t: number) => RGB) => {
  const c = curve(at, 8), far = [0]
  for (let i = 1; i < c.length; i++) far.push(far[i - 1] + Math.hypot(c[i][0] - c[i - 1][0], c[i][1] - c[i - 1][1]))
  const all = far[far.length - 1] || 1
  for (let y = 0; y < p.h; y++) for (let x = 0; x < p.w; x++) {
    let k = -1, best = 1
    for (let i = 0; i < c.length; i++) { const d = Math.hypot(x + 0.5 - c[i][0], y + 0.5 - c[i][1]) / wide(far[i] / all); if (d < best) { best = d; k = i } }
    if (k < 0) continue
    const a = c[Math.max(0, k - 1)], b = c[Math.min(c.length - 1, k + 1)], n = Math.hypot(b[0] - a[0], b[1] - a[1]) || 1
    p.set(x, y, skin(((y + 0.5 - c[k][1]) * (b[0] - a[0]) - (x + 0.5 - c[k][0]) * (b[1] - a[1])) / n / wide(far[k] / all), far[k], far[k] / all))
  }
}
const taper = (a: number, b: number) => (t: number) => a + (b - a) * t
/** A limb of one color, round, lit from the left and above. */
const limb = (p: Pixels, at: Pt[], a: number, b: number, f: RGB) => tube(p, at, taper(a, b), u => (u < -0.35 ? lit(f, 1.2) : u > 0.4 ? lit(f, 0.7) : f))
/** A fin like a paper fan: ribs from one point, and webs between them cut in at the edge. */
const fan = (p: Pixels, [x, y]: Pt, turn: number, long: number, spread: number, n: number, web: RGB, rib: RGB) => {
  const tip = (i: number, k: number): Pt => { const a = turn + spread * (i / n - 0.5), r = long * k * (1 - 0.35 * Math.abs(i / n - 0.5)); return [x + Math.cos(a) * r, y + Math.sin(a) * r] }
  const rim: Pt[] = [[x, y]]
  for (let i = 0; i <= n; i++) { rim.push(tip(i, 1)); if (i < n) rim.push(tip(i + 0.5, 0.74)) }
  p.poly(rim, (u, v) => (Math.hypot(u - x, v - y) < long * 0.4 ? lit(web, 1.3) : web))
  for (let i = 0; i <= n; i++) p.line(x - 0.5, y - 0.5, tip(i, 1)[0] - 0.5, tip(i, 1)[1] - 0.5, rib)
}

export const NEONDYNASTY = {
  /** A long dragon of the evening sky in coils, midnight blue with a burning line along each flank, a great golden frill about his face like a sun coming up, and fans of gold for fins. */
  aoTheDawnSky: { w: 94, h: 87, body: 42, flies: true, glow: 0.18, paint(p, view, step) {
    const back = view === 'back', w = [0, 1.5, 0, -1.5][step % 4], v = [1.3, 0, -1.3, 0][step % 4]
    const night = hex('#2c3a8c'), deep = hex('#3a3558'), dusk = hex('#2a2644'), sea = hex('#2f7fa6'), burn = hex('#ff9440'), gold = hex('#e0a03a'), rust = hex('#a5651f'), cream = hex('#ffe9a0')
    // Blue on the back, gray rings on the belly, the burning line between; which side is the back is for the caller to say.
    const hide = (k: number) => (u: number, s: number) => { const a = u * k; return a < -0.62 ? sea : a < -0.05 ? ((s * 0.9 + a * 2) % 4 < 1 ? lit(night, 0.75) : night) : a < 0.24 ? burn : s % 3.4 < 1 ? dusk : deep }
    const X = (x: number) => (back ? 87 - x : x + 7), turn = (a: number) => (back ? Math.PI - a : a), M = (at: Pt[]): Pt[] => at.map(([x, y]) => [X(x), y + 11]), k = back ? -1 : 1
    const fin = (q: Pixels, x: number, y: number, a: number, long: number, wide = 1.1, n = 3) => fan(q, [X(x), y + 11], turn(a + v * 0.07), long + 5, wide + 0.25, n, gold, rust)
    const claw = (q: Pixels, at: Pt[], f = night) => { const c = M(at), [x, y] = c[c.length - 1], e = Math.sign(x - c[0][0]) || 1; limb(q, c, 2.6, 1.5, f); for (const [a, b] of [[4.5, -1], [4.5, 2], [2, 4]]) { q.line(x - 0.5, y - 0.5, x + e * a - 0.5, y + b - 0.5, f, 2); q.set(x + e * (a + 1) - 0.5, y + b + 0.5, cream) } }
    // The plume at the end of the tail, like a feather and a fan at once.
    const plume = (q: Pixels, x: number, y: number, a: number) => { fan(q, [X(x), y + 11], turn(a + w * 0.08), 25, 1, 5, gold, rust); fan(q, [X(x), y + 11], turn(a + w * 0.08), 11, 1.7, 4, lit(gold, 1.15), rust) }
    if (view === 'side') {
      before(p, q => plume(q, 13, 24 + w, -1.45))
      before(p, q => { fin(q, 38, 9 + w, -1.9, 9); fin(q, 24, 22, -2.9, 9); fin(q, 48, 54 - w, 0.2, 9); fin(q, 22, 62 + w, 2.2, 8); fin(q, 8, 42, 3.2, 7) })
      before(p, q => claw(q, [[32, 36], [44, 33 + w], [50, 38 + w * 2]], lit(night, 0.75)))
      before(p, q => claw(q, [[24, 58], [34, 54 - w], [40, 49 - w * 2]], lit(night, 0.75)))
      before(p, q => tube(q, M([[61, 27 + v * 0.5], [50, 14 + v], [37, 14 + w], [30, 24 + v], [34, 36], [44, 44 - w], [43, 56 - w], [30, 61 + w * 0.6], [17, 54 + w], [10, 40 - v], [13, 24 + w]]), t => (t < 0.55 ? 5.9 : 5.9 - (t - 0.55) * 9.6), hide(-1)))
      before(p, q => claw(q, [[33, 32], [41, 41 + w], [52, 46 - w * 2]])); before(p, q => claw(q, [[33, 59], [41, 64 + w * 0.5], [48, 66 - w * 0.5]]))
      const x = 67, y = Math.round(37 + v * 0.5)
      // The frill from its edge, and the long face out of it.
      before(p, q => { fan(q, [x + 2, y + 1], -2.3, 18, 2.3, 7, gold, rust); fan(q, [x + 2, y + 1], 2.35, 15, 1.6, 5, gold, rust); fan(q, [x + 2, y + 1], 3.1, 11, 3.8, 9, cream, gold) })
      before(p, q => { q.poly([[x - 2, y - 5], [x + 5, y - 5], [x + 9, y - 1], [x + 16, y], [x + 17, y + 3], [x + 15, y + 5], [x + 5, y + 6], [x - 1, y + 6]], (_, b) => (b < y - 2 ? sea : night)); q.poly([[x + 3, y + 6], [x + 13, y + 6], [x + 11, y + 9], [x + 2, y + 9]], night) })
      p.rect(x + 6, y + 5, 9, 1, INK); for (let i = 0; i < 4; i++) p.set(x + 8 + i * 2, y + 5, WHITE)
      before(p, q => { q.poly([[x + 1, y - 4], [x - 7, y - 13], [x + 5, y - 5]], dusk); q.poly([[x + 4, y - 4], [x + 1, y - 14], [x + 7, y - 4]], dusk) })
      p.rect(x + 5, y - 2, 4, 2, burn); p.rect(x + 6, y - 2, 1, 1, cream); p.line(x + 4, y - 4, x + 9, y - 3, INK); p.rect(x + 15, y + 1, 1, 1, INK)
      for (const [a, b] of [[-6, 16], [1, 17]]) curve([[x + 14, y + 6], [x + 9 + a * 0.3, y + 11 + w], [x + 7 + a, y + b - w]], 9).forEach(([c, d]) => p.set(c, d, lit(sea, 1.1)))
      return
    }
    const hx = X(39), hy = Math.round(42 + v * 0.6)
    const loop = (q: Pixels) => tube(q, M([[41, 27], [43, 12 + w * 0.5], [52, 8 + v * 0.7], [62, 15 + w], [62, 28 + v], [52, 38]]), taper(6.6, 5.4), hide(k))
    const long = (q: Pixels) => tube(q, M([[36, 27], [28, 14 + v], [16, 15 + w], [14, 27 + v], [17, 37], [9, 48 - w], [13, 61 + v * 0.6], [26, 62 + w * 0.6], [38, 54 - v], [52, 56 + w], [64, 62 - w * 0.5], [73, 54], [72, 40 + w], [67, 30 - v]]), t => (t < 0.45 ? 6 : 6 - (t - 0.45) * 6.4), hide(-k))
    before(p, q => plume(q, 67, 30 - v, -1.95))
    before(p, q => { fin(q, 51, 5 + v * 0.7, -1.7, 9, 1.2); fin(q, 65, 16 + w, -0.3, 10); fin(q, 20, 12 + w, -2, 10, 1.2); fin(q, 11, 24 + v, -2.9, 9); fin(q, 13, 38, 3, 9); fin(q, 30, 64, 0.9, 6); fin(q, 54, 52 + w, -1.2, 9) })
    const arms = () => { before(p, q => claw(q, [[60, 30], [67, 36 + w], [68, 43 + w]])); before(p, q => claw(q, [[47, 38], [51, 46 - w], [59, 47 - w]])); before(p, q => claw(q, [[24, 60], [31, 66 + w * 0.4], [37, 66 + w * 0.4]])); before(p, q => claw(q, [[17, 50], [24, 48 + w], [28, 52 + w]])) }
    const frill = (q: Pixels) => {
      for (let i = 0; i < 9; i++) { const a = -Math.PI / 2 + (i - 4) * 0.68; fan(q, [hx, hy], a, 19 + (i % 2) * 3 + w * 0.5, 0.78, 2, gold, rust) }
      q.ellipse(hx, hy, 13.5, 13.5, (x, y) => (Math.floor(((Math.atan2(y - hy, x - hx) + 4) * 16) / Math.PI) % 3 === 0 ? gold : back ? lit(gold, 1.15) : hex('#f6c75c')))
    }
    if (back) { before(p, frill); before(p, q => { q.poly([[hx - 6, hy - 3], [hx - 9, hy - 16], [hx - 2, hy - 7], [hx + 2, hy - 7], [hx + 9, hy - 16], [hx + 6, hy - 3]], dusk); orb(q, hx, hy - 1, 6, 7, night) }); arms(); before(p, long); before(p, loop); return }
    before(p, loop); before(p, long); arms(); before(p, frill); p.ellipse(hx, hy, 9.6, 10, cream)
    before(p, q => {
      for (const e of [-1, 1]) { q.poly([[hx + e * 2, hy - 5], [hx + e * 9, hy - 16], [hx + e * 6, hy - 2]], dusk); q.poly([[hx + e * 4, hy - 1], [hx + e * 13, hy - 5], [hx + e * 5, hy + 3]], night); q.poly([[hx + e * 3, hy + 3], [hx + e * 9, hy + 5], [hx + e * 3, hy + 7]], night) }
      q.poly([[hx - 5, hy - 5], [hx, hy - 8], [hx + 5, hy - 5], [hx + 6, hy], [hx + 4, hy + 4], [hx + 4, hy + 9], [hx, hy + 12], [hx - 4, hy + 9], [hx - 4, hy + 4], [hx - 6, hy]], (x, y) => (Math.abs(x + 0.5 - hx) < 1.2 ? sea : y < hy - 3 ? lit(night, 1.1) : x > hx + 2 ? lit(night, 0.8) : night))
    })
    for (const e of [-1, 1]) { const x = e < 0 ? hx - 5 : hx + 2; p.rect(x, hy - 1, 3, 2, burn); p.set(x + (e < 0 ? 2 : 0), hy - 1, cream); p.line(e < 0 ? hx - 6 : hx + 5, hy - 3, e < 0 ? hx - 2 : hx + 1, hy - 2, INK); p.set(hx + e * 2 - 0.5, hy + 6, INK); p.set(hx + e * 3 - 0.5, hy + 9, WHITE); curve([[hx + e * 4, hy + 7], [hx + e * 10, hy + 12 + w * e], [hx + e * 17, hy + 11 - w]], 12).forEach(([c, d]) => p.set(c, d, lit(sea, 1.2))) }
    p.rect(hx - 2, hy + 9, 5, 1, INK)
  }, spark(p, view, step) {
    // Paper lanterns that drift about him.
    const at: Pt[] = view === 'side' ? [[76, 64], [80, 10], [8, 72]] : view === 'front' ? [[7, 10], [58, 76], [88, 18]] : [[87, 10], [36, 76], [6, 18]]
    at.forEach(([x, y], i) => { const d = [0, 1, 2, 1][(step + i) % 4]; p.poly([[x - 2, y - 2 - d], [x + 2, y - 1 - d], [x + 2, y + 3 - d], [x - 1, y + 2 - d]], hex('#ffc860')); p.rect(x - 1, y - d, 2, 2, hex('#fff6c8')) })
  } },

  /** All spines and shears: a beak like two scythes under a hunched back of bare vertebrae, black-green metal hung with strips of pink skin, a violet robe, and at the end of one long arm somebody's horned head, which he is studying. */
  jinGitaxiasProgressTyrant: { w: 88, h: 76, body: 42, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = side ? 32 : back ? 42 : 46, foot = 74, s = legs(step), d = sink(step), e = back ? -1 : 1, w = [0, 1, 0, -1][step % 4], X = (u: number) => cx + u * e
    const iron = hex('#1b4b41'), dark = hex('#102e2b'), shine = hex('#5fb596'), raw = hex('#c58578'), pale = hex('#eec2ae'), robe = hex('#70417f'), plum = hex('#48295a'), lace = hex('#b184bd'), bone = hex('#b98c7c')
    const metal = (u: number, a: number): RGB => (u < -0.55 ? shine : a % 5 < 1 ? dark : u > 0.4 ? dark : iron)
    // An arm in spines: thorns all along its upper side.
    const arm = (q: Pixels, at: Pt[], k: number, r = 2.9) => { const c = curve(at, 5); c.forEach(([x, y], i) => { if (i % 2 && i < c.length - 2) { const n = c[i + 1], l = Math.hypot(n[0] - x, n[1] - y) || 1, a = (n[0] - x) / l, b = (n[1] - y) / l; q.poly([[x - a * 2, y - b * 2], [x - a * 2 + b * 5.5 * k, y - b * 2 - a * 5.5 * k], [x + a * 2, y + b * 2]], iron) } }); tube(q, at, taper(r, r * 0.72), metal) }
    const finger = (q: Pixels, at: Pt[]) => at.forEach((a, i) => { if (i) q.line(at[i - 1][0], at[i - 1][1], a[0], a[1], i === at.length - 1 ? shine : iron, i === at.length - 1 ? 1 : 2) })
    // What he has in his hand: a mask of a man, horns on it, and its eyes still on.
    const head = (q: Pixels, x: number, y: number) => { q.poly([[x - 4, y - 3], [x - 7, y - 6], [x - 5, y - 10], [x - 4, y - 6], [x, y - 5], [x + 4, y - 6], [x + 5, y - 10], [x + 7, y - 6], [x + 4, y - 3]], hex('#a5553f')); orb(q, x, y, 5, 5, hex('#7a3a38')); q.rect(x - 4, y - 3, 8, 1, hex('#d99a4a')); if (back) return; q.rect(x - 3, y - 1, 2, 2, hex('#9dffd8')); q.rect(x + 1, y - 1, 2, 2, hex('#9dffd8')); q.rect(x - 2, y + 3, 4, 1, pale) }
    const grip = (q: Pixels, x: number, y: number, k: number, f: 'far' | 'near') => { if (f === 'far') { finger(q, [[x, y + 7], [x + k * 7, y + 3], [x + k * 8, y - 5]]); finger(q, [[x, y + 7], [x - k * 7, y + 4], [x - k * 9, y - 3]]) } else { finger(q, [[x, y + 8], [x + k * 5, y + 7], [x + k * 5, y + 1]]); finger(q, [[x, y + 8], [x - k * 4, y + 7], [x - k * 5, y + 2]]) } }
    const hang = (q: Pixels, x: number, y: number, k: number) => { for (const [a, b, c] of [[-4, 6, 13], [0, 7, 15], [4, 5, 12]]) finger(q, [[x, y], [x + a * 0.9 + k, y + b], [x + a * 0.8 - k * 0.5, y + c]]) }
    const cloth: Fill = (x, y) => { const k = (x * 1.1 + Math.sin(y * 0.16) * 3 + 90) % 8; return y > foot - 7 && (x + y) % 4 === 0 ? lace : k < 2 ? plum : k > 6.4 ? lit(robe, 1.3) : robe }
    const toes = (q: Pixels, x: number, y: number, k: number) => { for (const a of [-3, 0, 3]) { q.line(x, y - 3, x + a + k * 2, y, iron, 2); q.set(x + a + k * 3, y, shine) } }
    if (side) {
      before(p, q => { arm(q, [[38, 32 + d], [44, 46 + d], [56, 51 - s + d]], -1, 2.6); hang(q, 56, 51 - s + d, 1 + w) })
      before(p, q => { toes(q, cx - 4 - s * 5, foot - (s > 0 ? 1 : 0), 1); toes(q, cx + 2 + s * 5, foot - (s < 0 ? 1 : 0), 1) })
      // The back: bare vertebrae from the hips up and over, a thorn on each.
      before(p, q => { const at: Pt[] = [[24, 56 + d], [13, 46 + d], [12, 31 + d], [21, 19 + d], [34, 16 + d]], c = curve(at, 4); c.forEach(([x, y], i) => { if (!i || i > 15) return; const a = Math.atan2(y - 36, x - 32), l = 9 + (i % 2) * 3; if (i % 2 === 0 && i > 1 && i < 14) return; q.poly([[x - Math.sin(a) * 3.4, y + Math.cos(a) * 3.4], [x + Math.cos(a - 0.3) * l, y + Math.sin(a - 0.3) * l], [x + Math.sin(a) * 3.4, y - Math.cos(a) * 3.4]], iron) }); tube(q, at, () => 4.2, (u, a) => (u < -0.3 ? (a % 4 < 1 ? dark : iron) : a % 4 < 1.2 ? hex('#6b463f') : u > 0.3 ? bone : pale)) })
      before(p, q => { q.poly([[cx - 11, 51 + d], [cx + 6, 49 + d], [cx + 12 + s, foot - 3], [cx + 4, foot - 1], [cx - 15 - s, foot - 1]], cloth); q.poly([[cx + 1, 50 + d], [cx + 7, 49 + d], [cx + 13 + w, foot - 8], [cx + 7 + w, foot - 7]], slab(lace, cx, 13)) })
      before(p, q => { q.poly([[24, 24 + d], [38, 20 + d], [42, 32 + d], [39, 44 + d], [35, 52 + d], [23, 54 + d], [15, 44 + d], [15, 32 + d]], (x, y) => ((x * 2 + y) % 11 < 2 ? dark : x > 36 ? shine : iron)); for (let i = 0; i < 4; i++) q.line(30, 35 + i * 4 + d, 37 - i, 36 + i * 4 + d, raw, 2) })
      // Strips of skin from jaw to chest.
      before(p, q => { q.poly([[34, 16 + d], [48, 20 + d], [46, 27 + d], [47 + w, 38 + d], [43, 31 + d], [41 + w, 42 + d], [37, 30 + d], [33, 34 + d]], (x, y) => ((x + (y >> 2)) % 4 === 0 ? hex('#8a4f50') : (x + 1) % 4 === 0 ? pale : raw)) })
      before(p, q => { const o = d * 1.5
        q.poly([[47, 21 + d], [56, 24 + d + o], [61, 31 + d + o], [61, 44 + d + o], [55, 34 + d + o], [45, 28 + d]], (x, y) => (x - y * 0.3 > 47 ? shine : iron))
        q.poly([[33, 13 + d], [39, 8 + d], [48, 8 + d], [55, 3 + d], [54, 11 + d], [66, 17 + d], [81, 27 + d], [64, 23 + d], [54, 22 + d], [41, 24 + d], [34, 21 + d]], (x, y) => (y < 11 + d + Math.max(0, x - 52) * 0.5 ? shine : y > 19 + d + Math.max(0, x - 58) * 0.3 ? dark : iron)) })
      p.rect(51, 15 + d, 4, 1, hex('#b8ffe2')); p.rect(52, 16 + d, 2, 1, hex('#b8ffe2')); for (let i = 0; i < 4; i++) p.poly([[56 + i * 4, 22 + d + i * 0.5], [58 + i * 4, 22 + d + i * 0.5], [56 + i * 4, 25 + d + i * 0.5]], shine)
      const mx = 75, my = 41 + w
      before(p, q => grip(q, mx, my, 1, 'far')); before(p, q => head(q, mx, my)); before(p, q => { arm(q, [[31, 30 + d], [40, 45 + d], [54, 52 + d], [mx - 1, my + 8]], -1, 3.4); grip(q, mx, my, 1, 'near') })
      before(p, q => { q.poly([[21, 27 + d], [29, 18 + d], [39, 22 + d], [41, 31 + d], [33, 38 + d], [31, 32 + d]], (x, y) => (x + y < 52 + d ? shine : x + y > 64 + d ? dark : iron)) })
      return
    }
    const hump = (q: Pixels) => { for (let i = -3; i <= 3; i++) { const l = 21 - Math.abs(i) * 2.2; q.poly([[cx + i * 5 - 3, 21 + d + Math.abs(i)], [cx + i * 7, 20 + d - l + Math.abs(i) * 2], [cx + i * 5 + 3, 21 + d + Math.abs(i)]], i < 0 ? iron : dark) } }
    const mx = X(-35), my = 24 + w
    const holds = () => { before(p, q => grip(q, mx, my, -e, 'far')); before(p, q => head(q, mx, my)); before(p, q => { arm(q, [[X(-12), 27 + d], [X(-23), 42 + d], [mx + e * 2, my + 8]], e, 3.2); grip(q, mx, my, -e, 'near') }) }
    const other = () => before(p, q => { arm(q, [[X(12), 27 + d], [X(24), 38 + d], [X(28), 51 + s + d]], -e, 3.2); hang(q, X(28), 51 + s + d, w) })
    before(p, hump); if (back) { holds(); other() }
    before(p, q => { toes(q, cx - 7, foot - (s > 0 ? 2 : 0), -0.5); toes(q, cx + 7, foot - (s < 0 ? 2 : 0), 0.5) })
    before(p, q => q.poly([[cx - 8, 44 + d], [cx + 8, 44 + d], [cx + 11, 56 + d], [cx + 15 + w, foot - 2], [cx + 7, foot - 4], [cx + 1, foot - 2], [cx - 7, foot - 4], [cx - 15 + w, foot - 2], [cx - 11, 56 + d]], cloth))
    before(p, q => q.poly([[cx - 13, 21 + d], [cx + 13, 21 + d], [cx + 11, 34 + d], [cx + 8, 47 + d], [cx - 8, 47 + d], [cx - 11, 34 + d]], (x, y) => ((y - d) % 5 === 0 ? dark : x < cx - 7 ? shine : x > cx + 6 ? dark : iron)))
    if (back) {
      before(p, q => tube(q, [[cx, 14 + d], [cx, 30 + d], [cx + w * 0.5, 52 + d]], taper(4.4, 3), (u, a) => (a % 4 < 1.2 ? hex('#6b463f') : u < -0.2 ? pale : bone)))
      for (let i = 0; i < 6; i++) before(p, q => q.poly([[cx - 2, 20 + i * 5 + d], [cx, 13 + i * 5 + d], [cx + 2, 20 + i * 5 + d]], i % 2 ? iron : shine))
    } else {
      for (let i = 0; i < 4; i++) { p.rect(cx - 7 + i * 0.7, 32 + i * 4 + d, 14 - i * 1.4, 2, raw) }
      before(p, q => q.poly([[cx - 4, 42 + d], [cx + 4, 42 + d], [cx + 5 + w, 65], [cx + w, 69], [cx - 4 + w, 65]], slab(lace, cx - 4, 9)))
      holds(); other()
    }
    for (const k of [-1, 1]) before(p, q => q.poly([[cx + k * 6, 21 + d], [cx + k * 11, 16 + d], [cx + k * 20, 20 + d], [cx + k * 25, 28 + d], [cx + k * 16, 29 + d], [cx + k * 10, 33 + d]], (x, y) => (y < 21 + d ? shine : k > 0 && x > cx + 14 ? dark : iron)))
    if (back) { before(p, q => q.poly([[cx - 7, 18 + d], [cx - 5, 8 + d], [cx, 4 + d], [cx + 5, 8 + d], [cx + 7, 18 + d], [cx, 22 + d]], ball(iron, cx, 13 + d, 8, 9))); return }
    before(p, q => q.poly([[cx - 9, 20 + d], [cx + 9, 20 + d], [cx + 10, 30 + d], [cx + 7 + w, 41 + d], [cx + 5, 34 + d], [cx, 38 + d], [cx - 5, 34 + d], [cx - 7 + w, 41 + d], [cx - 10, 30 + d]], (x, y) => ((x + (y >> 2)) % 4 === 0 ? hex('#8a4f50') : (x + 1) % 4 === 0 ? pale : raw)))
    // The lower shears, one to either side, and the long upper beak over them.
    for (const k of [-1, 1]) before(p, q => q.poly([[cx + k * 3, 21 + d], [cx + k * 8, 24 + d], [cx + k * (8 + d), 35 + d], [cx + k * 2, 46 + d * 2], [cx + k * 4, 34 + d]], k < 0 ? shine : iron))
    before(p, q => { q.poly([[cx - 8, 17 + d], [cx - 10, 6 + d], [cx - 4, 10 + d], [cx, 5 + d], [cx + 4, 10 + d], [cx + 10, 6 + d], [cx + 8, 17 + d], [cx + 5, 25 + d], [cx, 42 + d], [cx - 5, 25 + d]], (x, y) => (x === cx - 1 ? shine : x < cx - 4 && y < 20 + d ? shine : x > cx + 2 ? dark : iron)) })
    for (const k of [-1, 1]) { p.line(cx + k * 6 - 0.5, 17 + d, cx + k * 2.5 - 0.5, 20 + d, hex('#b8ffe2'), 1); p.line(cx + k * 5 - 0.5, 18 + d, cx + k * 3 - 0.5, 20 + d, hex('#b8ffe2'), 1) }
  } },

  /** The boss of the night shift: a topknot, a scowl, a grinning neon jaw for a collar and hands of steel laid fingertip to fingertip, his coat pink with one street's light and green with the other's. Two of his tattoos have got up and follow him about. */
  satoruUmezawa: { w: 72, h: 62, body: 42, glow: 0.12, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = side ? 35 : 36, foot = 60, s = legs(step), d = sink(step), e = back ? -1 : 1, w = [0, 1.4, 0, -1.4][step % 4], v = [1.2, 0, -1.2, 0][step % 4], X = (u: number) => cx + u * e
    const skin = hex('#b97352'), pink = hex('#e86aa6'), coatP = hex('#a8387e'), coatG = hex('#2f8f76'), green = hex('#7ce0a8'), hair = hex('#1d1a2c'), pants = hex('#262744'), steel = hex('#a7afc4'), red = hex('#f0443c'), blue = hex('#4a62f0'), cyan = hex('#63e6ff'), black = hex('#232030')
    const coat: Fill = (x, y) => { const l = (x < cx) !== back, k = (x * 1.3 + y * 0.3 + 60) % 7; const f = l ? coatP : coatG; return k < 1.4 ? lit(f, 0.66) : k > 5.8 ? (l ? pink : green) : f }
    // The tattoos: one of one eye and all teeth, in red; one horned and blue, with two hot eyes.
    const worm = (at: Pt[], f: RGB, rim: RGB) => (q: Pixels) => tube(q, at, taper(1.2, 3.3), (u, a) => (Math.abs(u) > 0.62 ? rim : a % 6 < 1.6 ? hex('#ffb13c') : f))
    const grin = (q: Pixels, x: number, y: number, k: number) => {
      q.poly([[x - k * 4, y - 4], [x - k * 7, y - 9], [x - k * 1, y - 6], [x + k * 2, y - 10], [x + k * 3, y - 5]], hex('#ffb13c')); q.ellipse(x, y, 6.4, 6, red); q.ellipse(x, y + 3, 5.6, 3.6, blue)
      q.ellipse(x + k, y - 1.5, 3.6, 3.4, hex('#ffe27a')); q.ellipse(x + k, y - 1.5, 2.4, 2.4, hex('#35c985')); q.rect(x + k * 1.6 - 0.5, y - 3, 1, 3, INK); q.rect(x - 4, y + 3, 9, 3, WHITE); for (let i = 0; i < 4; i++) q.rect(x - 3 + i * 2, y + 3, 1, 3, hex('#b8452e')); q.rect(x - 4, y + 4, 9, 1, hex('#fff2b0'))
    }
    const oni = (q: Pixels, x: number, y: number, k: number) => { q.poly([[x - 5, y - 2], [x - 6, y - 8], [x - 1, y - 4], [x + 1, y - 4], [x + 6, y - 8], [x + 5, y - 2]], cyan); q.ellipse(x, y, 5.6, 5.2, blue); q.ellipse(x - 1, y - 1.5, 3.5, 2, lit(blue, 1.35)); q.rect(x - 3 + k, y - 1, 2, 2, red); q.rect(x + 1 + k, y - 1, 2, 2, red); q.rect(x - 3 + k, y + 2, 6, 2, WHITE); q.set(x - 1 + k, y + 2, blue); q.set(x + 1 + k, y + 2, blue) }
    const shoe = (q: Pixels, x: number, y: number, k = 0) => { q.poly([[x - 3, y - 2], [x + 2 + k, y - 2], [x + 3 + k, y + 1], [x - 3, y + 1]], black); q.rect(x - 3, y, 6 + k, 1, steel) }
    const knot = (q: Pixels, x: number, y: number) => { q.ellipse(x, y, 3.2, 2.8, hair); q.rect(x - 1, y - 1, 2, 1, hex('#57527a')); q.rect(x - 2, y + 2, 4, 1, red) }
    if (side) {
      const hx = cx + 1, hy = 18 + d
      before(p, worm([[cx - 2, 42 + d], [cx - 14, 44 + w], [cx - 24, 36 - v], [cx - 20, 25 + w], [cx - 22, 17 + v]], hex('#8a4af0'), cyan)); before(p, q => oni(q, cx - 21, 12 + v, 1))
      const leg = (q: Pixels, k: number, f: RGB) => { const up = k > 0 && step % 2 ? 1 : 0; limb(q, [[cx, 43 + d], [cx + k * 3 + 1, 50 + d], [cx + k * 5, 57 - up]], 3.8, 2.8, f); shoe(q, cx + k * 5, foot - 1 - up, 2) }
      before(p, q => leg(q, -s, lit(pants, 0.8))); before(p, q => leg(q, s, pants))
      before(p, q => q.poly([[cx - 5, 27 + d], [cx + 6, 28 + d], [cx + 6, 44 + d], [cx - 5, 44 + d]], (_, y) => (y > 36 + d ? black : skin)))
      before(p, q => q.poly([[cx - 6, 24 + d], [cx + 1, 27 + d], [cx + 2, 38 + d], [cx + 2 - s, 53], [cx - 5, 55], [cx - 12 - s, 52 + w], [cx - 8, 38 + d]], (x, y) => { const k = (x * 1.3 + y * 0.3 + 60) % 7; return k < 1.6 ? lit(coatP, 0.66) : k > 5.6 ? pink : coatP }))
      before(p, q => { limb(q, [[cx, 30 + d], [cx, 39 + d], [cx + 5, 40 + d]], 3.3, 2.8, skin); q.ellipse(cx, 33 + d, 1.8, 1.8, red); q.rect(cx - 1, 32 + d, 1, 1, cyan) }); before(p, q => { tube(q, [[cx + 3, 40 + d], [cx + 9, 39 + d]], () => 2.9, (u, a) => (a % 3 < 1 ? hex('#5d6480') : u < 0 ? STEEL : steel)); q.ellipse(cx + 10, 38.5 + d, 2.8, 2.8, STEEL); q.line(cx + 11, 37 + d, cx + 14, 33 + d, STEEL, 2); q.line(cx + 11, 40 + d, cx + 15, 38 + d, steel, 2) })
      before(p, q => { orb(q, hx, hy, 6.6, 7, skin); q.rect(hx + 6, hy, 2, 2, skin); q.poly([[hx - 7, hy + 3], [hx - 7, hy - 5], [hx - 2, hy - 8], [hx + 5, hy - 7], [hx + 5, hy - 4], [hx, hy - 3], [hx - 1, hy + 2], [hx - 3, hy + 4]], hair); knot(q, hx - 5, hy - 9) })
      p.rect(hx - 1, hy, 2, 3, lit(skin, 0.75)); p.rect(hx + 3, hy - 2, 4, 1, hair); p.rect(hx + 5, hy - 1, 1, 2, INK); p.rect(hx + 4, hy - 1, 1, 2, WHITE); p.rect(hx + 4, hy + 4, 3, 1, hex('#6e3a35'))
      before(p, q => { q.poly([[hx - 7, hy + 2], [hx - 2, hy + 7], [hx + 7, hy + 6], [hx + 9, hy + 9], [hx + 6, hy + 12], [hx - 3, hy + 12], [hx - 9, hy + 8]], blue); q.rect(hx, hy + 8, 8, 2, WHITE); for (let i = 0; i < 3; i++) q.rect(hx + 1 + i * 2, hy + 8, 1, 2, blue); q.rect(hx - 1, hy + 10, 8, 1, cyan); q.ellipse(hx - 3, hy + 8, 2, 2, pink) })
      before(p, worm([[cx + 2, 46 + d], [cx + 12, 51 - w], [cx + 24, 46 + v], [cx + 27, 35 + w], [cx + 25, 29 - v]], red, blue)); before(p, q => grin(q, cx + 25, 24 - v, 1))
      return
    }
    const hx = cx, hy = 18 + d, L: Pt[] = [[X(-6), 42 + d], [X(-16), 47 + w], [X(-26), 42 - v], [X(-28), 31 + w], [X(-22), 25 - v], [X(-24), 18 + v]], R: Pt[] = [[X(8), 41 + d], [X(17), 48 - w], [X(27), 45 + v], [X(29), 35 + w], [X(25), 29 - v]]
    const pets = () => { before(p, worm(L, hex('#8a4af0'), cyan)); before(p, worm(R, red, blue)) }
    const faces = () => { const a = (q: Pixels) => oni(q, X(-24), 13 + v, e), b = (q: Pixels) => grin(q, X(25), 24 - v, -e); if (!back) { before(p, a); before(p, b); return } before(p, q => { q.poly([[X(-29), 11 + v], [X(-30), 5 + v], [X(-25), 9 + v], [X(-23), 9 + v], [X(-18), 5 + v], [X(-19), 11 + v]], cyan); orb(q, X(-24), 13 + v, 5.6, 5.2, blue) }); before(p, q => { q.poly([[X(21), 20 - v], [X(19), 14 - v], [X(25), 18 - v], [X(28), 14 - v], [X(29), 20 - v]], hex('#ffb13c')); orb(q, X(25), 24 - v, 6.4, 6, red) }) }
    if (!back) { pets(); faces() }
    for (const k of [-1, 1]) { const up = s * k > 0 ? 2 : 0; before(p, q => { limb(q, [[cx + k * 4, 43 + d], [cx + k * 5, 50 + d - up], [cx + k * 5, 57 - up]], 4, 3, pants); shoe(q, cx + k * 5, foot - 1 - up) }) }
    const tail: Pt[] = [[cx + 12, 27 + d], [cx + 14, 40 + d], [cx + 15 + w, 53], [cx + 8 + w, 55]]
    if (back) {
      for (const k of [-1, 1]) before(p, q => limb(q, [[cx + k * 11, 30 + d], [cx + k * 14, 37 + d], [cx + k * 10, 42 + d]], 3.3, 3, skin))
      before(p, q => q.poly([[cx - 10, 25 + d], [cx + 10, 25 + d], [cx + 13, 30 + d], [cx + 13, 42 + d], [cx + 13 + w, 53], [cx + w, 55], [cx - 13 + w, 53], [cx - 13, 42 + d], [cx - 13, 30 + d]], coat)); p.rect(cx, 33 + d, 1, 21 - d, lit(coatP, 0.5))
      before(p, q => { q.ellipse(cx, 38 + d, 4.5, 4.5, black); q.ellipse(cx, 38 + d, 3, 3, red); q.ellipse(cx, 38 + d, 1.6, 1.6, hex('#ffb13c')) })
      before(p, q => { orb(q, hx, hy, 7, 7.4, hair); for (let i = -2; i < 3; i++) q.line(hx + i * 2.4, hy - 6, hx + i * 2, hy + 4, hex('#3f3a5a')); q.rect(hx - 8, hy, 2, 3, skin); q.rect(hx + 6, hy, 2, 3, skin) }); before(p, q => knot(q, hx, hy - 9))
      before(p, q => q.poly([[cx - 12, 19 + d], [cx - 5, 23 + d], [cx + 5, 23 + d], [cx + 12, 19 + d], [cx + 10, 28 + d], [cx - 10, 28 + d]], coat))
      pets(); faces(); return
    }
    for (const k of [-1, 1]) before(p, q => q.poly([...tail.map(([x, y]): Pt => [k > 0 ? x : 2 * cx - x + (y > 50 ? 2 * w : 0), y]), [cx + k * 4, 27 + d]], coat))
    before(p, q => { q.poly([[cx - 9, 26 + d], [cx + 9, 26 + d], [cx + 7, 44 + d], [cx - 7, 44 + d]], slab(skin, cx - 9, 18)); q.rect(cx - 7, 36 + d, 14, 8, black); q.rect(cx - 7, 42 + d, 14, 1, red) })
    for (const k of [-1, 1]) {
      before(p, q => { limb(q, [[cx + k * 10, 30 + d], [cx + k * 13, 37 + d], [cx + k * 9, 41 + d]], 3.5, 3, skin); q.ellipse(cx + k * 11, 32.5 + d, 2, 2, red); q.rect(cx + k * 11 - 1, 32 + d, 1, 1, k < 0 ? cyan : hex('#ffb13c')) })
      before(p, q => tube(q, [[cx + k * 12, 41 + d], [cx + k * 4, 42 + d]], taper(2.9, 2.3), (_, a) => (a % 4 < 1 ? hex('#5d6480') : k < 0 ? hex('#dcb4d4') : hex('#a8dcc8'))))
    }
    before(p, q => { q.poly([[cx - 6, 44 + d], [cx - 5, 39 + d], [cx - 1, 34 + d], [cx + 1, 34 + d], [cx + 5, 39 + d], [cx + 6, 44 + d]], x => (x < cx ? hex('#ecd0e6') : hex('#c8ecdc'))); q.poly([[cx - 3, 43 + d], [cx, 37 + d], [cx + 3, 43 + d]], black); q.rect(cx - 4, 41 + d, 1, 2, steel); q.rect(cx + 3, 41 + d, 1, 2, steel) })
    for (const k of [-1, 1]) before(p, q => q.poly([[cx + k * 7, 26 + d], [cx + k * 9, 16 + d], [cx + k * 14, 19 + d], [cx + k * 14, 30 + d], [cx + k * 9, 33 + d]], k < 0 ? (x => (x < cx - 11 ? pink : coatP)) : (x => (x > cx + 11 ? lit(coatG, 0.8) : green))))
    before(p, q => {
      q.rect(hx - 8, hy, 2, 3, skin); q.rect(hx + 6, hy, 2, 3, skin); q.ellipse(hx, hy, 6.8, 7.4, x => (x < hx - 4 ? hex('#e07f86') : x > hx + 4 ? hex('#7fae7c') : skin))
      q.poly([[hx - 7, hy + 1], [hx - 7, hy - 5], [hx - 3, hy - 8], [hx + 3, hy - 8], [hx + 7, hy - 5], [hx + 7, hy + 1], [hx + 5, hy - 3], [hx + 2, hy - 5], [hx - 2, hy - 5], [hx - 5, hy - 3]], hair); q.line(hx - 4, hy - 6, hx - 1, hy - 8, hex('#57527a')); q.line(hx + 3, hy - 6, hx + 1, hy - 8, hex('#57527a'))
    })
    before(p, q => knot(q, hx, hy - 10))
    for (const k of [-1, 1]) { p.line(hx + k * 5 - 0.5, hy - 2, hx + k * 1.5 - 0.5, hy - 0.5, hair); p.rect(k < 0 ? hx - 4 : hx + 2, hy, 2, 2, INK); p.set(k < 0 ? hx - 4 : hx + 3, hy, WHITE) }
    p.rect(hx - 1, hy + 1, 2, 2, lit(skin, 0.78)); p.rect(hx - 2, hy + 4, 4, 1, hex('#6e3a35'))
    before(p, q => { q.poly([[hx - 7, hy + 3], [hx - 4, hy + 7], [hx + 4, hy + 7], [hx + 7, hy + 3], [hx + 9, hy + 8], [hx + 5, hy + 13], [hx - 5, hy + 13], [hx - 9, hy + 8]], blue); q.poly([[hx - 6, hy + 7], [hx, hy + 9], [hx + 6, hy + 7], [hx + 4, hy + 12], [hx - 4, hy + 12]], (x, y) => (y === hy + 10 ? hex('#8fa6ff') : Math.abs(x + 0.5 - hx) % 3 > 2 ? blue : WHITE)); q.ellipse(hx - 7, hy + 7, 2, 2, pink); q.ellipse(hx + 7, hy + 7, 2, 2, cyan); q.rect(hx - 3, hy + 12, 6, 1, cyan) })
  } },

  /** A goblin in more armor than goblin: a blue helm with a golden crest, two red lenses and all his teeth, his house on his back, a long sword high over his head, and a little dragon of red ink at his other hand, mouth round its pearl. */
  goroGoroDiscipleOfRyusei: { w: 82, h: 64, body: 43, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = side ? 34 : back ? 33 : 49, foot = 62, s = legs(step), d = sink(step), e = back ? -1 : 1, w = [0, 1.4, 0, -1.4][step % 4], v = [1.2, 0, -1.2, 0][step % 4], X = (u: number) => cx + u * e
    const helm = hex('#2f5796'), gold = hex('#c9a552'), brass = hex('#8a6d33'), plate = hex('#3f6678'), cloth = hex('#4a3048'), dark = hex('#2f2136'), shell = hex('#c0603a'), skin = hex('#a5523f'), wood = hex('#9a6b42'), red = hex('#ff3f2e'), blood = hex('#c11f26'), ink = hex('#ff8a6a'), pearl = hex('#ff3f8e'), lens = hex('#ff4a5e')
    const sword = (q: Pixels, [x, y]: Pt, k: number) => { const c = curve([[x, y], [x + k * 20, y - 5], [x + k * 38, y + 1]], 40), n = c.length; q.line(x - k * 7, y + 3, x, y, dark, 2); q.line(x - k * 6, y + 3, x - k * 5, y + 2, gold, 2); c.forEach(([a, b], i) => { const yy = Math.round(b); q.set(a, yy, WHITE); if (i < n - 4) q.set(a, yy - 1, STEEL); if (i < n - 8) q.set(a, yy + 1, hex('#a9b6cf')); if (i < n - 16) q.set(a, yy + 2, hex('#7f8fae')) }); q.rect(x - 1, y - 2, 2, 6, gold) }
    const geta = (q: Pixels, x: number, y: number, k = 0) => { q.poly([[x - 4, y - 3], [x - 2, y - 6], [x + 3 + k, y - 5], [x + 5 + k, y - 3]], skin); q.rect(x - 5, y - 3, 11 + k, 2, wood); q.rect(x - 4, y - 1, 2, 2, lit(wood, 0.7)); q.rect(x + 3, y - 1, 2, 2, lit(wood, 0.7)); q.rect(x, y - 5, 1, 2, WHITE) }
    const gauntlet = (q: Pixels, at: Pt[]) => tube(q, at, taper(3.2, 3.4), (u, a) => (a % 5 < 1 ? gold : u < -0.3 ? lit(plate, 1.3) : u > 0.4 ? lit(plate, 0.7) : plate))
    // The dragon of ink: out of the hand, round, and up to its pearl.
    const drake = (q: Pixels, at: Pt[], k: number) => {
      const c = curve(at, 5); c.forEach(([x, y], i) => { if (i > 3 && i % 3 === 0) { const a = c[Math.min(c.length - 1, i + 1)], n = Math.hypot(a[0] - x, a[1] - y) || 1; q.poly([[x - 1.5, y - 1.5], [x - ((a[1] - y) / n) * 5.5 * k, y + ((a[0] - x) / n) * 5.5 * k], [x + 1.5, y + 1.5]], blood) } })
      tube(q, at, taper(1.4, 3.2), (u, a) => (u * k > 0.35 ? blood : u * k < -0.45 ? ink : a % 4 < 1 ? blood : red))
    }
    // Its head, looking the one way or the other: horns laid back, and jaws wide round the pearl.
    const maw = (q: Pixels, x: number, y: number, k: number) => {
      const P = (at: Pt[]): Pt[] => at.map(([a, b]) => [x + a * k, y + b])
      q.poly(P([[-1, -5], [-10, -10], [-4, -2]]), ink); q.poly(P([[2, -5], [-4, -12], [-1, -4]]), blood); q.poly(P([[-4, 0], [-3, -5], [2, -7], [7, -6], [11, -9], [13, -6], [9, -2], [3, -2], [1, 1], [6, 4], [11, 4], [12, 6], [8, 8], [2, 7], [-4, 4]]), (_, b) => (b < y - 4 ? ink : b > y + 4 ? blood : red))
      q.rect(x + (k > 0 ? 2 : -4), y - 5, 2, 2, hex('#ffe27a')); for (const a of [4, 7]) { q.set(x + a * k, y - 2, WHITE); q.set(x + (a + 1) * k, y + 3, WHITE) }
      q.line(x + 3 * k, y + 7, x - k, y + 12 + w, ink); q.ellipse(x + 11 * k, y - 0.5, 3, 3, pearl); q.rect(x + 11 * k - 1, y - 2, 1, 1, WHITE)
    }
    // A drop of a shell on his pack, buttoned.
    const pod = (q: Pixels, x: number, y: number, rx: number, ry: number) => { q.ellipse(x, y, rx + 1, ry + 1, gold); q.ellipse(x, y, rx, ry, ball(shell, x, y, rx, ry)); q.line(x - 0.5, y - ry + 1, x - 0.5, y + ry - 2, lit(shell, 0.55)) }
    const mouth = hex('#5c1f2a')
    if (side) {
      const hx = cx + 9, hy = 25 + d
      before(p, q => { const c: Pt[] = [[cx - 2, 36 + d], [cx + 9, 44 + d], [cx + 16, 43 + d]]; gauntlet(q, c) })
      before(p, q => drake(q, [[cx + 17, 44 + d], [cx + 26, 51 + w], [cx + 36, 47 - v], [cx + 35, 38 + w], [cx + 28, 34 + v], [cx + 28, 27 - v * 0.5]], -1)); before(p, q => maw(q, cx + 29, 25 - v * 0.5, 1))
      const leg = (q: Pixels, k: number, f: number) => { const up = k > 0 && step % 2 ? 1 : 0, x = cx - 1 + k * 7; limb(q, [[cx - 1, 46 + d], [x + 3, 50 + d], [x, 55 - up]], 4.4, 2.8, lit(cloth, f)); q.rect(x - 2, 52 - up, 5, 2, gold); geta(q, x, foot - 1 - up, 1) }
      before(p, q => leg(q, s === 0 ? -0.6 : -s, 0.8)); before(p, q => leg(q, s === 0 ? 0.6 : s, 1.15))
      before(p, q => { q.line(cx - 16, 7 + d, cx - 9, 24 + d, dark, 4); for (let i = 0; i < 4; i++) q.line(cx - 15 + i * 1.7, 10 + i * 4 + d, cx - 12 + i * 1.7, 9 + i * 4 + d, hex('#9a5a4a')); q.rect(cx - 17, 6 + d, 5, 2, wood) })
      before(p, q => { orb(q, cx - 11, 33 + d, 11, 12, cloth); for (const [a, b] of [[-17, 24], [-11, 21], [-20, 31]]) orb(q, cx + a, b + d, 3.4, 3.2, dark) }); before(p, q => pod(q, cx - 13, 34 + d, 5, 7.5))
      before(p, q => { orb(q, cx - 1, 37 + d, 9, 10, cloth); q.poly([[cx - 8, 41 + d], [cx + 7, 41 + d], [cx + 8 + w * 0.5, 50 + d], [cx - 9 + w * 0.5, 50 + d]], x => ((x - cx + 30) % 4 === 0 ? gold : plate)); q.rect(cx - 8, 41 + d, 15, 2, red) })
      before(p, q => { q.poly([[hx - 7, hy - 5], [hx + 6, hy - 5], [hx + 9, hy + 3], [hx + 9, hy + 6], [hx + 7, hy + 12 + d], [hx - 2, hy + 12], [hx - 7, hy + 5]], ball(skin, hx, hy, 11, 12)); q.poly([[hx + 1, hy + 6], [hx + 10, hy + 6], [hx + 8, hy + 10 + d], [hx + 2, hy + 9]], mouth); for (let i = 0; i < 4; i++) { q.rect(hx + 2 + i * 2, hy + 6, 1, 2, WHITE); q.rect(hx + 3 + i * 1.6, hy + 8 + d, 1, 2, WHITE) } })
      before(p, q => { q.poly([[hx - 9, hy + 1], [hx - 8, hy - 7], [hx - 2, hy - 11], [hx + 5, hy - 9], [hx + 9, hy - 2], [hx + 10, hy + 2], [hx - 3, hy + 2], [hx - 5, hy + 7], [hx - 11, hy + 6]], ball(helm, hx - 1, hy - 3, 10, 9)); q.poly([[hx - 3, hy + 1], [hx + 1, hy + 1], [hx - 1, hy + 9], [hx - 5, hy + 11], [hx - 7, hy + 5]], gold); q.poly([[hx - 5, hy - 10], [hx - 9, hy - 15], [hx - 1, hy - 14], [hx + 6, hy - 12], [hx + 8, hy - 7], [hx + 4, hy - 9], [hx - 1, hy - 11]], gold); q.poly([[hx + 7, hy + 2], [hx + 6, hy], [hx + 12, hy - 4], [hx + 11, hy + 3]], gold) })
      before(p, q => { q.ellipse(hx + 4, hy + 1, 3.2, 3.2, gold); q.ellipse(hx + 4.5, hy + 1, 2, 2, lens); q.set(hx + 4, hy, WHITE) })
      const h: Pt = [cx - 3, 13 + d + s]
      before(p, q => sword(q, h, 1)); before(p, q => gauntlet(q, [[cx - 4, 32 + d], [cx - 12, 24 + d], h])); before(p, q => q.ellipse(h[0], h[1], 2.6, 2.6, skin)); before(p, q => { q.poly([[cx - 11, 27 + d], [cx - 3, 26 + d], [cx + 1, 31 + d], [cx, 37 + d], [cx - 10, 37 + d]], (_, y) => ((y - d) % 4 === 0 ? gold : plate)) })
      return
    }
    const hx = cx, hy = 27 + d, h: Pt = [X(14), 12 + d + s], o: Pt = [X(-17), 44 + d - s]
    const pack = () => { before(p, q => { q.line(X(11), 8 + d, X(7), 26 + d, dark, 4); for (let i = 0; i < 4; i++) q.rect(X(10.5 - i) - 1, 10 + i * 4 + d, 3, 1, hex('#9a5a4a')); q.rect(X(11) - 1, 6 + d, 6, 2, wood) }); before(p, q => { orb(q, cx, 31 + d, 16, 12, cloth); for (const k of [-1, 1]) { orb(q, cx + k * 10, 20 + d, 4, 3.6, dark) } orb(q, cx, 19 + d, 5, 4, dark) }) }
    const raise = () => { before(p, q => sword(q, h, -e)); before(p, q => gauntlet(q, [[X(10), 32 + d], [X(18), 25 + d], h])); before(p, q => q.ellipse(h[0], h[1], 2.6, 2.6, skin)) }
    const cast = () => { before(p, q => drake(q, [[o[0], o[1]], [X(-24), 53 + w], [X(-36), 52 - v], [X(-40), 42 + w], [X(-32), 35 + v], [X(-28), 27 - v * 0.5]], e)); before(p, q => maw(q, X(-29), 25 - v * 0.5, -e)); before(p, q => gauntlet(q, [[X(-10), 33 + d], [X(-16), 38 + d], o])); before(p, q => { q.ellipse(o[0], o[1], 2.6, 2.6, skin) }) }
    if (back) { raise(); cast() } else pack()
    for (const k of [-1, 1]) { const up = s * k > 0 ? 2 : 0; before(p, q => { limb(q, [[cx + k * 5, 46 + d], [cx + k * 9, 50 + d - up], [cx + k * 8, 55 - up]], 4.6, 3, cloth); q.rect(cx + k * 8 - 3, 52 - up, 6, 2, gold); geta(q, cx + k * 8, foot - 1 - up) }) }
    before(p, q => { orb(q, cx, 37 + d, 11, 10, cloth); q.poly([[cx - 9, 42 + d], [cx + 9, 42 + d], [cx + 11 + w * 0.5, 51 + d], [cx - 11 + w * 0.5, 51 + d]], (x, y) => ((x - cx + 30) % 5 === 0 ? gold : y > 48 + d ? lit(plate, 0.75) : plate)); q.rect(cx - 9, 41 + d, 18, 2, red) })
    if (back) {
      pack(); for (const k of [-1, 1]) before(p, q => pod(q, cx + k * 7, 32 + d, 5, 7.5)); before(p, q => { q.rect(cx - 1, 22 + d, 3, 19, wood); q.rect(cx - 2, 29 + d, 5, 2, gold) })
      before(p, q => { q.poly([[hx - 6, 17 + d], [hx - 11, 9 + d], [hx - 4, 11 + d], [hx, 7 + d], [hx + 4, 11 + d], [hx + 11, 9 + d], [hx + 6, 17 + d]], gold); orb(q, hx, 17 + d, 9, 5.5, helm) })
      return
    }
    cast(); 
    for (const k of [-1, 1]) before(p, q => q.poly([[cx + k * 8, 30 + d], [cx + k * 13, 28 + d], [cx + k * 17, 33 + d], [cx + k * 16, 40 + d], [cx + k * 9, 38 + d]], (_, y) => ((y - d) % 4 === 0 ? gold : plate)))
    raise()
    before(p, q => {
      q.poly([[hx - 9, hy], [hx + 9, hy], [hx + 8, hy + 9], [hx + 5, hy + 14 + d], [hx - 5, hy + 14 + d], [hx - 8, hy + 9]], ball(skin, hx, hy + 5, 10, 10)); q.poly([[hx - 6, hy + 7], [hx + 6, hy + 7], [hx + 4, hy + 12 + d], [hx - 4, hy + 12 + d]], mouth)
      for (let i = 0; i < 6; i++) { q.rect(hx - 5 + i * 2, hy + 7, 1, i % 5 ? 1 : 3, WHITE) } for (let i = 0; i < 4; i++) q.rect(hx - 4 + i * 2.4, hy + 10 + d, 1, 2, WHITE)
    })
    before(p, q => {
      for (const k of [-1, 1]) { q.poly([[hx + k * 7, hy + 1], [hx + k * 11, hy - 1], [hx + k * 16, hy - 8], [hx + k * 15, hy + 4], [hx + k * 9, hy + 12], [hx + k * 7, hy + 7]], k < 0 ? lit(gold, 1.12) : gold); q.line(hx + k * 14, hy - 3, hx + k * 9, hy + 8, brass) }
      q.poly([[hx - 10, hy + 2], [hx - 9, hy - 6], [hx - 4, hy - 10], [hx + 4, hy - 10], [hx + 9, hy - 6], [hx + 10, hy + 2], [hx + 3, hy + 2], [hx, hy + 5], [hx - 3, hy + 2]], ball(helm, hx, hy - 4, 10, 8))
    })
    before(p, q => { q.poly([[hx - 9, hy - 9], [hx - 11, hy - 15], [hx - 5, hy - 13], [hx, hy - 17], [hx + 5, hy - 13], [hx + 11, hy - 15], [hx + 9, hy - 9], [hx + 4, hy - 7], [hx, hy - 9], [hx - 4, hy - 7]], (x, y) => ((x - hx + 30) % 4 === 0 ? brass : y < hy - 12 ? lit(gold, 1.3) : gold)) })
    for (const k of [-1, 1]) before(p, q => { q.ellipse(hx + k * 5, hy + 2, 3.4, 3.4, gold); q.ellipse(hx + k * 5, hy + 2, 2.2, 2.2, lens); q.set(hx + k * 5 - 1, hy + 1, WHITE) })
  } },

  /** A walking piece of old forest: two hollow boulders on stilts of root and moss, and hung between them a small bearded sage at prayer, with a white light where his thoughts are. Stone lanterns float after him. */
  kodamaOfTheWestTree: { w: 96, h: 86, body: 36, glow: 0.14, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = 48, foot = 84, s = legs(step), d = sink(step), e = back ? -1 : 1, w = [0, 1, 0, -1][step % 4], X = (u: number) => cx + u * e
    const bark = hex('#8a6a50'), grain = hex('#5f4638'), pale = hex('#b8967a'), stone = hex('#77706e'), slate = hex('#4b4749'), moss = hex('#7ba23a'), fern = hex('#547a2c'), cyan = hex('#5cc8ff'), ice = hex('#d8f6ff'), sky = hex('#3a86d8')
    const root = (dim = 1, green = 1) => (u: number, a: number): RGB => lit(u < -0.25 && Math.sin(a * 0.34 + green * 2.1) > 0.15 ? (a % 3 < 1 ? fern : moss) : u > 0.45 ? grain : Math.sin(u * 5 + a * 0.22) > 0.72 ? grain : u < -0.4 ? pale : bark, dim)
    const trunk = (q: Pixels, at: Pt[], a: number, b: number, dim = 1, g = 1) => tube(q, at, t => a + (b - a) * Math.sin(Math.min(1, t * 1.25) * 1.57), root(dim, g))
    const toes = (q: Pixels, x: number, y: number, dim = 1) => { for (const [a, b] of [[-7, 0], [-3, 1], [3, 1], [8, 0]]) tube(q, [[x, y - 5], [x + a * 0.6, y - 2.5], [x + a, y - 1 + b]], taper(2, 1), root(dim, a)) }
    // A boulder, hollow toward the middle, where the light comes out of it.
    const boulder = (q: Pixels, x: number, y: number, k: number, dim = 1) => {
      q.poly([[x - 12, y + 3], [x - 11, y - 6], [x - 4, y - 10], [x + 6, y - 9], [x + 12, y - 4], [x + 12, y + 5], [x + 6, y + 10], [x - 5, y + 10]], (a, b) => { const t = (a - x) * 0.5 + (b - y) * 0.9 + Math.sin(a * 0.9) * 1.2; return lit(t < -5 ? lit(stone, 1.25) : t > 5 ? slate : stone, dim) })
      for (let i = -2; i <= 2; i++) q.rect(x + i * 4 - 1, y - 12 + Math.abs(i), 2, 3, lit(slate, dim))
      q.poly([[x - 11, y - 5], [x - 5, y - 10], [x + 7, y - 9], [x + 10, y - 5], [x + 5, y - 6], [x + 3, y - 3], [x, y - 6], [x - 4, y - 5], [x - 6, y - 1], [x - 8, y - 4]], (a, b) => lit((a + b) % 3 ? moss : fern, dim))
      if (k) { const c = curve([[x + k * 8, y - 8], [x + k * 5, y - 2], [x + k * 6, y + 4], [x + k * 9, y + 8]], 6); for (const [a, b] of c) { q.rect(a, b, 2, 1, cyan); q.set(a + (k > 0 ? 2 : -1), b, sky) } q.poly([[x - k * 11, y - 3], [x - k * 7, y - 4], [x - k * 5, y], [x - k * 7, y + 5], [x - k * 10, y + 5]], (a, b) => ((a * 2 + b) % 5 === 0 ? ice : (a + b) % 3 ? cyan : sky)) }
    }
    const lamp = (q: Pixels, x: number, y: number) => { q.poly([[x - 6, y], [x - 2, y - 4], [x + 2, y - 4], [x + 6, y]], stone); q.poly([[x - 5, y - 1], [x - 2, y - 5], [x + 2, y - 5], [x + 4, y - 2], [x, y - 2]], moss); q.rect(x - 2, y, 4, 4, ice); q.rect(x - 3, y + 1, 1, 2, cyan); q.rect(x + 2, y + 1, 1, 2, cyan); q.poly([[x - 3, y + 4], [x + 3, y + 4], [x + 1, y + 8], [x - 1, y + 8]], slate) }
    // A claw of roots, curled under.
    const claw = (q: Pixels, x: number, y: number, k: number) => { for (const [a, b] of [[-5, 1], [0, 2], [5, 0]]) tube(q, [[x, y - 2], [x + a, y + 4 + b + w * 0.6], [x + a * 0.7 + k * 3, y + 11 + b]], taper(2.1, 0.9), root(1, a)) }
    if (side) {
      const up = (k: number) => (k > 0 && step % 2 ? 2 : 0), hx = 60, hy = 30 + d
      before(p, q => lamp(q, 18, 10 + w)); before(p, q => lamp(q, 86, 50 - w * 1.5))
      const far = -s, near = s
      before(p, q => { trunk(q, [[46, 24 + d], [39, 44 + d], [37 + far * 8, 78 - up(far)]], 4.6, 2.6, 0.72, 2); toes(q, 37 + far * 8, foot - 1 - up(far), 0.72) }); before(p, q => { trunk(q, [[52, 24 + d], [66, 40 + d], [70 + far * 3, 56 + d]], 4, 2.6, 0.72, 3); claw(q, 70 + far * 3, 56 + d, -1) }); before(p, q => boulder(q, 50, 15 + d, 0, 0.72))
      // The sage between, hanging forward.
      before(p, q => q.poly([[40, 50 + d], [62, 49 + d], [74, 46 + d], [72, 54 + d], [62, 62 + d], [44, 62 + d], [32, 56 + d], [30, 49 + d]], (x, y) => (y < 51 + d ? moss : x % 7 === 0 ? slate : stone))); p.line(66, 50 + d, 62, 60 + d, cyan, 2); p.line(37, 51 + d, 40, 59 + d, cyan, 2)
      before(p, q => tube(q, [[55, 34 + d], [52, 42 + d], [53, 52 + d]], taper(4.5, 6), root(1, 1)))
      before(p, q => { q.poly([[hx - 5, hy], [hx + 6, hy], [hx + 8, hy + 5], [hx + 6, hy + 8], [hx + 5, hy + 16], [hx, hy + 12], [hx - 4, hy + 7]], (x, y) => ((x + (y > hy + 6 ? 0 : 1)) % 3 === 0 ? grain : pale)) }); p.rect(hx + 3, hy + 4, 3, 1, INK); p.rect(hx + 7, hy + 5, 1, 1, pale)
      before(p, q => { tube(q, [[54, 41 + d], [58, 49 + d], [68, 42 + d]], taper(2.4, 2), root(1, 2)); q.poly([[66, 44 + d], [69, 34 + d], [71, 35 + d], [70, 44 + d]], pale) })
      before(p, q => { trunk(q, [[34, 26 + d], [30, 46 + d], [32 + near * 8, 78 - up(near)]], 5.4, 3, 1, 1); toes(q, 32 + near * 8, foot - 1 - up(near)) })
      before(p, q => { trunk(q, [[42, 26 + d], [53, 48 + d], [56 + near * 3, 62 + d]], 4.6, 3, 1, 0); claw(q, 56 + near * 3, 62 + d, -1) })
      before(p, q => { boulder(q, 37, 17 + d, 0); q.ellipse(38, 19 + d, 5, 5.5, sky); q.ellipse(38, 19 + d, 3.6, 4, cyan); q.ellipse(38, 18.5 + d, 2, 2.4, ice) })
      return
    }
    before(p, q => lamp(q, X(-41), 12 + w)); before(p, q => lamp(q, X(40), 34 - w * 1.5))
    const bx = 25, by = 16 + d
    // To the one side a hand, to the other a root he leans on, and two legs within.
    const outer = () => {
      before(p, q => { trunk(q, [[X(-28), 24 + d], [X(-31), 36 + d], [X(-39), 46 + d], [X(-40), 56 + d + s]], 4.4, 3, 1, 2); claw(q, X(-40), 57 + d + s, e) })
      before(p, q => { const u = s > 0 ? 2 : 0; trunk(q, [[X(28), 24 + d], [X(34), 38 + d], [X(39), 56 + d], [X(37), 79 - u]], 4.6, 2.8, 1, 0); toes(q, X(37), foot - 1 - u) })
    }
    const inner = () => { for (const k of [-1, 1]) { const u = s * k > 0 ? 3 : 0; before(p, q => { trunk(q, [[cx + k * 23, 25 + d], [cx + k * 24, 42 + d], [cx + k * 19, 58 + d - u], [cx + k * 21, 79 - u]], 5, 3, 1, k + 1); toes(q, cx + k * 21, foot - 1 - u) }) } }
    const skirt = () => {
      for (const k of [-1, 1]) { before(p, q => q.poly([[cx + k * 2, 48 + d], [cx + k * 14, 50 + d], [cx + k * 33, 48 + d], [cx + k * 26, 57 + d], [cx + k * 13, 62 + d], [cx + k * 5, 60 + d]], (x, y) => (y < 51 + d + (x % 3 ? 0 : 1) ? (x % 4 ? moss : fern) : (x + 2) % 7 === 0 ? slate : k > 0 ? lit(stone, 0.9) : stone))); p.line(cx + k * 15 - 1, 52 + d, cx + k * 13 - 1, 60 + d, cyan, 2); p.line(cx + k * 27 - 1, 52 + d, cx + k * 24 - 1, 56 + d, cyan, 2) }
    }
    const hx = cx, hy = 30 + d
    if (back) {
      outer(); inner(); skirt()
      before(p, q => { q.poly([[cx - 7, 36 + d], [cx + 7, 36 + d], [cx + 9, 50 + d], [cx + 5, 62 + d], [cx - 5, 62 + d], [cx - 9, 50 + d]], (x, y) => (Math.sin(x * 1.4 + Math.sin(y * 0.3)) > 0.6 ? grain : y < 42 + d && (x + y) % 5 ? moss : bark)) }); before(p, q => orb(q, hx, hy + 1, 6.5, 7, hex('#a8dcf4')))
    } else {
      outer(); skirt(); before(p, q => q.poly([[cx - 6, 38 + d], [cx + 6, 38 + d], [cx + 9, 50 + d], [cx + 8, 64 + d], [cx + 3, 58 + d], [cx - 3, 58 + d], [cx - 8, 64 + d], [cx - 9, 50 + d]], (x, y) => (Math.abs(x + 0.5 - cx) < 2.5 && y > 50 + d ? hex('#4a2c2a') : Math.sin(x * 1.4 + Math.sin(y * 0.3)) > 0.6 ? grain : bark)))
      inner()
      for (const k of [-1, 1]) before(p, q => tube(q, [[cx + k * 7, 40 + d], [cx + k * 12, 47 + d], [cx + k * 2, 48 + d]], taper(2.6, 2), root(1, k + 2)))
      // Two hands laid together, and over them the old face and its beard.
      before(p, q => { q.poly([[hx - 5, hy], [hx + 5, hy], [hx + 6, hy + 7], [hx + 3, hy + 12], [hx, hy + 17], [hx - 3, hy + 12], [hx - 6, hy + 7]], (x, y) => (y > hy + 7 && (x - hx + 30) % 2 === 0 ? bark : x > hx + 2 ? bark : pale)) })
      p.rect(hx - 4, hy + 5, 3, 1, INK); p.rect(hx + 1, hy + 5, 3, 1, INK); p.rect(hx - 1, hy + 6, 2, 2, grain)
      before(p, q => { q.poly([[cx - 2, 52 + d], [cx - 2, 46 + d], [cx, 43 + d - Math.abs(w) * 0], [cx + 2, 46 + d], [cx + 2, 52 + d]], x => (x === cx ? grain : pale)) })
    }
    for (const k of [-1, 1]) before(p, q => boulder(q, cx + k * bx, by, back ? 0 : -k))
  }, spark(p, view, step) {
    const d = sink(step), w = [0, 1, 0, -1][step % 4], white = hex('#ffffff'), ice = hex('#c4f0ff'), cyan = hex('#5cc8ff'), side = view === 'side', hx = side ? 59 : 48, hy = 29 + d
    if (view === 'back') { for (let i = 0; i < 7; i++) { const a = Math.PI * (1 + i / 6); p.line(hx + Math.cos(a) * 7, hy + Math.sin(a) * 7, hx + Math.cos(a) * (10 + ((i + step) % 2)), hy + Math.sin(a) * (10 + ((i + step) % 2)), ice) } return }
    // The light: a white cap with arms that curl down around it like an octopus's.
    for (let i = 0; i < 6; i++) { const t = (i - 2.5) / 2.5, a = Math.abs(t), c = curve([[hx + t * 3, hy - 4], [hx + t * 9, hy - 8 + a * 4], [hx + t * 13 + w * 0.5, hy - 1 + a * 3], [hx + t * 11 + w, hy + 5 + a * 3 + ((i + step) % 2)]], 10); c.forEach(([x, y], k) => { if (k > (a < 0.5 ? 9 : a < 0.9 && side ? 17 : 99)) return; p.set(x, y + 1, k > 18 ? cyan : ice); p.set(x, y, k > 22 ? ice : white); if (k < 16) p.set(x + 1, y, white) }) }
    p.rect(hx - 1, hy - 9, 2, 3, white)
    p.ellipse(hx, hy - 3, 5, 4.4, white)
    if (!side) for (const k of [-1, 1]) for (let i = 0; i < 2; i++) curve([[hx + k * 15, hy - 12 + i * 3], [hx + k * (14 - i * 2), hy + 6 + i * 3 + w], [hx + k * 9, hy + 2]], 30).forEach(([x, y]) => p.set(x, y, i ? cyan : ice))
  } },
} satisfies Record<string, Beast>
