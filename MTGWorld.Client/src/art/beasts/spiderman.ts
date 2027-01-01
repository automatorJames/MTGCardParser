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
/** A light that goes on and off four steps long, each thing in its own time. */
const wave = (step: number, i = 0) => Math.sin((step * Math.PI) / 2 + i)

/** Marvel's Spider-Man. */
export const SPIDERMAN = {
  /** Hangs head down from a shining thread, as in its painting: a glossy black abdomen, a blue head, plum-red legs bent round it, and green fire streaming through the globe of light it hangs in. */
  radioactiveSpider: { w: 72, h: 72, body: 43, flies: true, glow: 0.3, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = side ? 32 : 36, b = step === 1 ? 1 : 0
    const leg = hex('#7c3350'), pale = hex('#d0708e'), black = hex('#35323f'), blue = hex('#4a5cb4'), deep = hex('#2b336e')
    const one = (at: Pt[], t: number) => before(p, q => {
      limb(q, at, 3.4, lit(leg, t), 2)
      for (let i = 1; i < at.length; i++) { q.line(at[i - 1][0] - 0.5, at[i - 1][1] - 1, at[i][0] - 0.5, at[i][1] - 1, lit(pale, t * 0.82)); q.rect(at[i][0] - 1, at[i][1] - 1, 2, 2, lit(i === at.length - 1 ? blue : pale, t)) }
    })
    // Four legs up round the abdomen, four down past the head; they pluck at the air by turns.
    const up = (d: number, k: number, t: number, o = 0) => { const m = wave(step, k) * 1.5; one([[cx + d * 3, 41 + b], [cx + d * (17 + o), 37 + m], [cx + d * (15 + o + m), 21], [cx + d * (3 + o * 2), 10 + m]], t) }
    const inner = (d: number, k: number, t: number, o = 0) => { const m = wave(step, k) * 1.4; one([[cx + d * 3, 40 + b], [cx + d * (11 + o), 34 + m], [cx + d * (10.5 + o), 23], [cx + d * (6 + o + m), 15]], t) }
    const low = (d: number, k: number, t: number, o = 0) => { const m = wave(step, k) * 1.8; one([[cx + d * 3, 43 + b], [cx + d * (13 + o), 42 + m], [cx + d * (18 + o), 54 + m], [cx + d * (11 + o + m), 61]], t) }
    const last = (d: number, k: number, t: number, o = 0) => { const m = wave(step, k) * 1.8; one([[cx + d * 2, 45 + b], [cx + d * (8 + o), 49 + m], [cx + d * (10 + o), 60 + m], [cx + d * (3 + o + m), 68]], t) }
    const belly = () => before(p, q => {
      const x = side ? cx - 1 : cx; q.ellipse(x, 26 + b, side ? 8 : 8.6, 11.5, ball(black, x, 26 + b, 8.6, 11.5)); q.rect(x - 1, 14 + b, 2, 2, hex('#9a8fa8'))
      q.ellipse(x - 2.5, 22 + b, 2.2, 5, hex('#7d7b8f')); q.rect(x - 4, 18 + b, 2, 4, hex('#d6dbe6'))
      for (const v of [25, 29, 33]) for (const u of [-1, 1]) q.line(x + u * 2, v + b, x + u * 5, v - 2 + b, hex('#7c3350'))
    })
    const head = () => before(p, q => {
      q.ellipse(cx, 43 + b, 7.4, 8, ball(blue, cx, 43 + b, 7.4, 8)); for (const [u, v] of [[-3, -4], [2, -5], [0, -2], [4, -1], [-5, 0]]) q.rect(cx + u, 43 + v + b, 2, 1, deep)
      if (back) return
      const green = hex('#c8ff4a'), fang = hex('#f2c070')
      if (side) { q.rect(cx + 2, 43 + b, 5, 4, green); q.rect(cx + 4, 44 + b, 2, 2, INK); q.set(cx, 44 + b, green); q.set(cx + 2, 41 + b, green); q.set(cx + 4, 40 + b, green); q.line(cx + 2, 50 + b, cx + 4, 54 + b, fang, 2); q.set(cx + 3, 55 + b, WHITE); return }
      for (const d of [-1, 1]) { const x = d < 0 ? cx - 5 : cx + 1; q.rect(x, 43 + b, 4, 4, green); q.rect(d < 0 ? cx - 3 : cx + 1, 44 + b, 2, 2, INK); q.set(d < 0 ? cx - 6 : cx + 5, 41 + b, green); q.set(d < 0 ? cx - 3 : cx + 2, 40 + b, green); q.line(cx + (d < 0 ? -3 : 1), 50 + b, cx + (d < 0 ? -3 : 1), 53 + b, fang, 2); q.set(cx + (d < 0 ? -2 : 1), 54 + b, WHITE) }
    })
    if (side) {
      up(1, 2, 0.62, 5); low(1, 3, 0.62, 5); inner(1, 0.5, 0.62, 4); last(1, 1, 0.62, 5)
      belly(); up(1, 0, 1, 1); low(1, 1, 1, 2); inner(1, 3.5, 1); last(1, 2.5, 1, 1); head(); return
    }
    for (const d of [-1, 1]) { const k = d > 0 ? 0 : Math.PI; if (back) { low(d, k + 1, 0.8); last(d, k + 2.5, 0.8) } up(d, k, back ? 0.8 : 1); inner(d, k + 1.5, back ? 0.8 : 1) }
    if (back) { head(); belly(); return }
    belly(); for (const d of [-1, 1]) { const k = d > 0 ? 0 : Math.PI; low(d, k + 1, 1); last(d, k + 2.5, 1) } head()
  }, spark(p, view, step) {
    const cx = 36, cy = 40, tx = view === 'side' ? 31 : 36, lime = hex('#c6ff3e'), green = hex('#5fe04e'), cyan = hex('#48d8e8'), pink = hex('#ff5ab8'), near: [number, number, RGB][] = []
    for (let y = 2; y < 71; y++) for (let x = 2; x < 70; x++) {
      if (p.solid(x, y)) continue
      // Its aura, broken and restless, and the swirl of the globe.
      const by = [[2, 0], [-2, 0], [0, 2], [0, -2], [1, 0], [-1, 0], [0, 1], [0, -1]].some(([u, v]) => p.solid(x + u, y + v)), n = Math.floor((x - y + 90 + step * 4) / 6) % 4
      if (by) { if (n < 3) near.push([x, y, [pink, cyan, lime][n]]) }
      else { const u = x + 0.5 - cx, v = y + 0.5 - cy, r = Math.hypot(u, v), a = (Math.atan2(v, u) / Math.PI / 2 + 1 + step / 12) % 1, band = Math.floor(a * 12), out = [30, 27.5, 29, 25][band % 4]; if (Math.abs(r - out) < 0.9 && (a * 12) % 1 < 0.72) near.push([x, y, [green, cyan, pink, lime][(band + 1) % 4]]) }
    }
    // The beam from either side that runs right through it.
    for (const d of [-1, 1]) for (let i = 4; i < 34; i++) { const y = Math.round(cy + 2 + Math.sin(i * 0.55 + step * 1.57 + d) * (i > 24 ? 3 : 1.8)), w = i > 25 ? 3 : 2; for (let k = -w; k <= w; k++) { const x = cx + d * i; if (!p.solid(x, y + k) && !(Math.abs(k) === w && (i + step) % 3 === 0)) near.push([x, y + k, k === 0 ? WHITE : Math.abs(k) < w ? lime : green]) } }
    for (const [x, y, c] of near) p.set(x, y, c)
    for (let y = 1; y < 15; y++) if (!p.solid(tx, y)) p.set(tx, y, (y + step) % 4 ? hex('#dffcff') : cyan)
  } },

  /** A stout pigeon that stares straight at you with orange eyes: green neck, slate-purple feathers, sunlit cream quills spread wide, and somebody's hot dog, mustard and all, in its pink feet. */
  cityPigeon: { w: 100, h: 72, body: 45, flies: true, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = 50, b = [2, 3, 2, 1][step], lift = [3, 9, 3, -7][step]
    const slate = hex('#6f739c'), violet = hex('#655490'), deep = hex('#463e6c'), cream = hex('#ffe3b4'), sand = hex('#d9a878'), teal = hex('#23857c'), pink = hex('#f0727e')
    const wing = (q: Pixels, x: number, y: number, dir: number, t: number, k = 1) => {
      const W: Pt = [x + dir * 13 * k, y - 8 - lift * 0.7], H: Pt = [W[0] + dir * 10 * k, W[1] - 1 - lift * 0.5], on = (u: number): Pt => (u < 0.5 ? [x + (W[0] - x) * u * 2, y + (W[1] - y) * u * 2] : [W[0] + (H[0] - W[0]) * (u - 0.5) * 2, W[1] + (H[1] - W[1]) * (u - 0.5) * 2])
      const quill = (u: number, long: number): [Pt, Pt] => { const a = on(u), g = 1.75 - u * (1.75 + lift * 0.035); return [a, [a[0] + dir * Math.cos(g) * long * k, a[1] + Math.sin(g) * long]] }
      for (let i = 0; i <= 10; i++) { const [a, e] = quill(i / 10, 18 + 4 * Math.sin(i * 0.26)); bar(q, a, e, 4.6, lit(i % 2 ? cream : mix(cream, sand, 0.35), t), 4); bar(q, [(a[0] * 2 + e[0]) / 3, (a[1] * 2 + e[1]) / 3], e, 1, lit(sand, t * 0.9)); q.ellipse(e[0], e[1], 1.6, 1.6, lit(violet, t)) }
      for (let i = 0; i <= 8; i++) { const [a, e] = quill(i / 8, 8.5); bar(q, a, e, 4.6, lit(i % 2 ? violet : deep, t)); q.ellipse(e[0], e[1], 2.2, 2.2, lit(i % 2 ? violet : deep, t)) }
      for (let i = 0; i <= 8; i++) { const [a, e] = quill(i / 8, 4.5); bar(q, a, e, 4, lit(i % 2 ? slate : violet, t * 1.05)) }
      limb(q, [[x, y], W, H], 4, lit(slate, t * 1.12), 3)
    }
    const dog = () => before(p, q => {
      const y = 62 + b, bun = hex('#e2a052'), x = side ? cx - 1 : cx
      q.ellipse(x, y - 3, 18, 5, lit(bun, 0.8)); limb(q, [[x - 18, y - 2], [x, y - 4], [x + 18, y - 2]], 7, hex('#c8452e')); q.rect(x - 20, y - 4, 2, 2, hex('#f08a66')); q.rect(x + 16, y - 4, 2, 2, hex('#f08a66'))
      for (let i = -14; i < 14; i += 2) q.rect(x + i, y - 9 + ((i * 5 + 70) % 3), 3, 4, (i + 14) % 4 ? hex('#fbf3cf') : hex('#ddd09a')); for (let i = -14; i < 15; i++) q.rect(x + i, y - 5 + Math.round(Math.sin(i * 0.9) * 1.6), 1, 2, hex('#ffc81e'))
      q.ellipse(x, y + 2, 17, 5, ball(bun, x, y + 2, 17, 5)); for (const u of [-10, -2, 6]) q.rect(x + u, y, 4, 1, lit(bun, 1.5))
    })
    const foot = (x: number) => before(p, q => { q.rect(x - 1, 46 + b, 3, 9, pink); q.rect(x - 1, 49 + b, 3, 1, lit(pink, 0.75)) })
    const tail = (x: number, y: number, a0: number, a1: number, long: number) => before(p, q => { for (let i = 0; i < 6; i++) { const a = a0 + ((a1 - a0) * i) / 5, e: Pt = [x + Math.cos(a) * long, y + Math.sin(a) * long]; bar(q, [x, y], e, 4, i % 2 ? cream : sand, 5); bar(q, [x, y], [(x + e[0]) / 2, (y + e[1]) / 2], 4, violet, 4) } })
    const scales = (q: Pixels, x: number, y: number, rx: number, ry: number) => { for (let v = -ry + 3; v < ry - 2; v += 3) for (let u = -rx + 2; u < rx - 2; u += 4) { const X = x + u + ((Math.round(v) / 3) % 2 ? 2 : 0), Y = y + v; if ((u / rx) ** 2 + (v / ry) ** 2 < 0.72) { q.rect(X, Y, 2, 1, deep); q.set(X + 2, Y - 1, deep) } } }
    const plump: Fill = (x, y) => { const v = y - b; return v > 42 ? hex('#b9a9ae') : v > 38 ? ((x + v) % 2 ? hex('#b9a9ae') : slate) : x < cx - 5 ? lit(slate, 1.16) : x > cx + 7 ? deep : slate }
    if (side) {
      before(p, q => wing(q, 53, 26 + b, -1, 0.72, 0.72)); tail(27, 39 + b, Math.PI * 0.86, Math.PI * 1.1, 17); foot(46); foot(53); dog()
      before(p, q => {
        q.poly([[24, 38 + b], [36, 28 + b], [52, 25 + b], [63, 32 + b], [61, 43 + b], [48, 49 + b], [33, 46 + b]], (_x, y) => (y - b > 44 ? hex('#b9a9ae') : y - b < 32 ? lit(slate, 1.16) : slate)); scales(q, 47, 39 + b, 13, 9)
        q.poly([[45, 30 + b], [51, 23 + b], [54, 12 + b], [65, 14 + b], [64, 24 + b], [62, 33 + b], [57, 37 + b], [55, 33 + b], [50, 35 + b]], (x, y) => (x < 54 ? lit(teal, 1.25) : y - b > 30 ? hex('#6b4a8c') : teal)); for (const v of [20, 24, 28]) q.line(52, v + b, 56, v + 2 + b, hex('#4fc29a'))
        orb(q, 60, 11 + b, 7.4, 7, hex('#3f7288'))
      })
      before(p, q => { q.poly([[66, 11 + b], [74, 14 + b], [72, 17 + b], [66, 16 + b]], hex('#5b5568')); q.rect(66, 10 + b, 4, 3, WHITE) }); p.rect(60, 8 + b, 4, 5, hex('#ff9a1e')); p.rect(61, 7 + b, 2, 7, hex('#ff9a1e')); p.rect(61, 9 + b, 2, 3, INK); before(p, q => wing(q, 45, 30 + b, -1, 1, 0.85)); return
    }
    const wings = () => { for (const d of [-1, 1]) before(p, q => wing(q, cx + d * 9, 30 + b, d, back ? 0.88 : 1, 0.88)) }
    if (!back) wings()
    if (!back) tail(cx, 42 + b, Math.PI * 0.12, Math.PI * 0.88, 15)
    foot(cx - 6); foot(cx + 5)
    before(p, q => { q.ellipse(cx, 36 + b, 13, 14, plump); scales(q, cx, 35 + b, 13, 14) })
    if (!back) dog()
    if (back) { wings(); before(p, q => { q.ellipse(cx, 31 + b, 9, 9, ball(slate, cx, 31 + b, 9, 9)); scales(q, cx, 31 + b, 9, 10) }); tail(cx, 39 + b, Math.PI * 0.25, Math.PI * 0.75, 15); dog() }
    before(p, q => {
      q.poly([[cx - 6, 12 + b], [cx + 6, 12 + b], [cx + 8, 20 + b], [cx + 12, 27 + b], [cx + 8, 31 + b], [cx + 5, 29 + b], [cx, 33 + b], [cx - 5, 29 + b], [cx - 8, 31 + b], [cx - 12, 27 + b], [cx - 8, 20 + b]], (x, y) => (y - b > 27 ? hex('#6b4a8c') : x < cx - 3 ? lit(teal, 1.25) : x > cx + 3 ? lit(teal, 0.72) : teal)); for (const [u, v] of [[-5, 20], [0, 19], [4, 21], [-2, 23], [-6, 25], [3, 25]]) q.rect(cx + u, v + b, 2, 1, hex('#4fc29a'))
      orb(q, cx, 11 + b, 8, 7.4, hex('#3f7288'))
      if (back) return
      for (const d of [-1, 1]) { const x = d < 0 ? cx - 8 : cx + 4; q.rect(x, 8 + b, 4, 5, hex('#ff9a1e')); q.rect(x + 1, 7 + b, 2, 7, hex('#ff9a1e')); q.rect(x + 1, 9 + b, 2, 3, INK) }
      q.rect(cx - 3, 11 + b, 6, 2, WHITE); q.rect(cx - 2, 10 + b, 4, 1, WHITE); q.rect(cx - 2, 13 + b, 4, 2, hex('#4a4558')); q.rect(cx - 1, 15 + b, 2, 2, hex('#2f2b3a'))
    })
  } },

  /** A yellow New York cab at full tilt, with its driver half out of the window: black curls, a mustache, a green shirt, mouth wide open, shaking a hand at whatever is on the roof now. A startled fare in the back. */
  taxiDriver: { w: 92, h: 58, body: 36, glow: 0.05, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', d = sink(step), s = legs(step), foot = 56, yellow = hex('#f5b728'), dark = hex('#b8741c'), glass = hex('#2f4a66'), sheen = hex('#63c4d0'), neon = hex('#d879c4'), tire = hex('#2b2a34'), chrome = hex('#cfd6e2')
    const skin = hex('#d99a6c'), shirt = hex('#7fa386'), curls = hex('#2c2430')
    const pane = (f = 0): Fill => (x, y) => { const k = (x + y + f) % 17; return k < 3 ? sheen : k === 8 ? neon : glass }
    const sign = (x: number, w: number) => before(p, q => { q.poly([[x - w, 9 + d], [x - w + 2, 2 + d], [x + w - 2, 2 + d], [x + w, 9 + d]], hex('#e9fbf4')); q.rect(x - w + 1, 7 + d, w * 2 - 2, 2, hex('#6fc2bd')); for (let u = -w + 3; u < w - 3; u += 3) q.rect(x + u, 4 + d, 2, 2, hex('#37506a')) })
    const checks = (x: number, y: number, n: number) => { for (let i = 0; i < n; i++) { p.rect(x + i * 2, y + (i % 2) * 2, 2, 2, INK); p.rect(x + i * 2, y + 2 - (i % 2) * 2, 2, 2, WHITE) } }
    // The driver from the chest up, at his window: where his head is, and which way he faces.
    const arm = (q: Pixels, a: Pt, m: Pt, h: Pt, dir: number) => { limb(q, [a, m], 6, (_x, y) => (y > m[1] + 1 ? lit(shirt, 0.75) : shirt)); limb(q, [m, h], 4, skin, 3.4); q.ellipse(h[0], h[1], 2.8, 2.6, skin); for (const u of [-2, 0, 2]) q.line(h[0] + u, h[1], h[0] + u * 1.6 + dir * 2, h[1] + 4, u > 0 ? lit(skin, 0.82) : skin); bar(q, [m[0] * 0.3 + h[0] * 0.7 - 2, m[1] * 0.3 + h[1] * 0.7 - 1], [m[0] * 0.3 + h[0] * 0.7 + 2, m[1] * 0.3 + h[1] * 0.7 + 1], 1.6, hex('#4a3026')) }
    const face = (x: number, y: number) => before(p, q => {
      if (back) { orb(q, x, y - 1, 7, 7, curls); for (const [u, v] of [[-4, -4], [0, -5], [3, -2], [-3, 0], [1, 2], [-5, 3], [4, 3]]) q.rect(x + u, y + v, 2, 1, hex('#64586a')); q.rect(x - 3, y + 5, 6, 3, skin); return }
      q.ellipse(x, y, 6.2, 7, ball(skin, x, y, 7.5, 9))
      for (const [u, v, r] of side ? [[-5, -3, 3], [-5, 1, 2], [-3, -6, 3.2], [1, -7, 3], [5, -6, 2.2]] : [[-6, -3, 2.6], [-4, -6, 3], [0, -7, 3], [4, -6, 3], [6, -3, 2.6]]) q.ellipse(x + u, y + v, r, r, curls); for (const [u, v] of [[-4, -7], [0, -8], [3, -7], [-6, -3]]) q.rect(x + u, y + v, 2, 1, hex('#64586a'))
      const e = side ? 3 : 0
      for (const u of side ? [0, 4] : [-4, 2]) { q.rect(x + u, y - 2, 3, 2, WHITE); q.set(x + u + 1, y - 2, INK); q.rect(x + u, y - 4, 3, 1, curls) }
      q.rect(x - 1 + e, y - 1, 2, 2, lit(skin, 0.78)); q.rect(x - 3 + e, y + 1, 6, 1, curls); q.rect(x - 4 + e, y + 2, 2, 2, curls); q.rect(x + 2 + e, y + 2, 2, 2, curls); q.rect(x - 2 + e, y + 2, 4, d ? 6 : 5, hex('#5a1c24')); q.rect(x - 1 + e, y + 2, 2, 1, WHITE); q.rect(x - 1 + e, y + 5 + d, 2, 1, hex('#d8606a'))
    })
    if (side) {
      const wheel = (x: number) => before(p, q => { q.ellipse(x, 48, 8, 8, tire); q.ellipse(x, 48, 4.8, 4.8, chrome); q.ellipse(x, 48, 1.6, 1.6, tire); for (let i = 0; i < 2; i++) { const a = i * 1.571 + step * 0.39, u = Math.cos(a) * 3.6, v = Math.sin(a) * 3.6; q.line(x - 0.5 - u, 47.5 - v, x - 0.5 + u, 47.5 + v, hex('#8089a0')) } q.rect(x - 1, 47, 2, 2, tire) })
      p.poly([[20, 9 + d], [48, 9 + d], [63, 27 + d], [8, 27 + d]], yellow); p.rect(21, 9 + d, 26, 2, hex('#ffe07a'))
      p.poly([[21, 13 + d], [31, 13 + d], [31, 26 + d], [13, 26 + d]], pane()); p.poly([[35, 13 + d], [47, 13 + d], [58, 26 + d], [35, 26 + d]], hex('#26344a'))
      // The fare, all eyes.
      p.ellipse(25, 21 + d, 4, 5, hex('#b98268')); p.rect(23, 19 + d, 2, 2, WHITE); p.rect(27, 19 + d, 2, 2, WHITE); p.set(24, 20 + d, INK); p.set(28, 20 + d, INK); p.rect(25, 23 + d, 2, 2, hex('#5a1c24'))
      p.poly([[3, 30 + d], [7, 26 + d], [62, 26 + d], [84, 30 + d], [88, 35 + d], [88, 47 + d], [3, 47 + d]], (_x, y) => (y - d < 28 ? hex('#ffe07a') : y - d > 41 ? dark : yellow)); p.rect(2, 44 + d, 87, 3, chrome); p.rect(2, 46 + d, 87, 1, hex('#8089a0'))
      p.rect(83, 32 + d, 5, 5, hex('#fff6c8')); p.rect(3, 31 + d, 4, 6, hex('#d8342c')); checks(9, 37 + d, 37); p.line(33, 27 + d, 33, 43 + d, dark); p.line(60, 28 + d, 58, 43 + d, dark); p.line(11, 27 + d, 13, 36 + d, dark); p.rect(28, 32 + d, 3, 1, chrome); p.rect(37, 32 + d, 3, 1, chrome)
      for (const x of [19, 71]) { p.ellipse(x, 47 + d, 10, 9, INK); wheel(x) }
      sign(32, 9)
      before(p, q => { q.poly([[40, 30 + d], [40, 23 + d], [45, 20 + d], [54, 20 + d], [58, 25 + d], [57, 31 + d]], slab(shirt, 40, 18)); q.poly([[47, 20 + d], [53, 20 + d], [50, 26 + d]], skin); q.rect(50, 26 + d, 1, 4, hex('#dfeee0')) })
      before(p, q => arm(q, [43, 26 + d], [47, 33 + d], [56 + s * 2, 34 + d - (s > 0 ? 4 : 0)], 1)); face(50, 15 + d); return
    }
    // Head on, or from behind: the driver hangs out on the same side of the cab in all three views.
    const cx = back ? 41 : 51, e = back ? 1 : -1, hx = cx + e * 27
    for (const u of [-1, 1]) { p.rect(cx + u * 19 - 4, 42, 8, foot - 42, tire); for (let v = 43; v < foot - 2; v += 3) p.rect(cx + u * 19 - 4, v + (step % 3), 8, 1, hex('#4d4b5a')) }
    p.poly([[cx - 16, 9 + d], [cx + 16, 9 + d], [cx + 22, 27 + d], [cx - 22, 27 + d]], slab(yellow, cx - 22, 44)); p.rect(cx - 15, 9 + d, 30, 2, hex('#ffe07a')); p.poly([[cx - 14, 13 + d], [cx + 14, 13 + d], [cx + 18, 26 + d], [cx - 18, 26 + d]], pane(back ? 5 : 0))
    if (back) { p.ellipse(cx - 5, 22 + d, 4, 4.5, hex('#6d5648')); p.rect(cx - 8, 25 + d, 7, 1, glass) } else { p.ellipse(cx + 7, 26 + d, 5, 4, INK); p.ellipse(cx + 7, 27 + d, 3.5, 3, glass); p.rect(cx - 2, 13 + d, 5, 2, INK) }
    p.poly([[cx - 22, 26 + d], [cx + 22, 26 + d], [cx + 25, 31 + d], [cx + 25, 46 + d], [cx - 25, 46 + d], [cx - 25, 31 + d]], slab(yellow, cx - 25, 50)); p.rect(cx - 21, 26 + d, 42, 2, hex('#ffe07a')); p.line(cx - 15, 28 + d, cx - 18, 33 + d, dark); p.line(cx + 15, 28 + d, cx + 18, 33 + d, dark); p.rect(cx - 24, 34 + d, 48, 1, dark)
    if (back) { for (const u of [-24, 15]) { p.rect(cx + u, 35 + d, 9, 5, hex('#d8342c')); p.rect(cx + u + 1, 36 + d, 4, 1, hex('#ff9a86')) } checks(cx - 14, 30 + d, 14); p.rect(cx - 6, 36 + d, 12, 5, hex('#f7f1dc')); for (const u of [-4, -1, 2]) p.rect(cx + u, 38 + d, 2, 1, hex('#37506a')) }
    else { p.rect(cx - 14, 35 + d, 28, 6, tire); for (let u = -13; u < 14; u += 3) p.rect(cx + u, 36 + d, 1, 4, chrome); for (const u of [-20, 20]) { p.ellipse(cx + u, 38 + d, 4.4, 4, chrome); p.ellipse(cx + u, 38 + d, 3.2, 2.9, hex('#fff6c8')) } }
    p.rect(cx - 27, 42 + d, 54, 4, chrome); p.rect(cx - 27, 45 + d, 54, 2, hex('#8089a0')); if (!back) { p.rect(cx - 5, 42 + d, 10, 4, hex('#f7f1dc')); p.rect(cx - 3, 44 + d, 6, 1, hex('#37506a')) }
    sign(cx, 10)
    before(p, q => { q.poly([[cx - e * 27, 24 + d], [cx - e * 22, 24 + d], [cx - e * 22, 29 + d], [cx - e * 27, 29 + d]], yellow) })
    before(p, q => { q.poly([[hx - e * 9, 24 + d], [hx - e * 4, 20 + d], [hx + e * 4, 21 + d], [hx + e * 7, 26 + d], [hx + e * 4, 34 + d], [hx - e * 7, 34 + d]], slab(shirt, hx - 8, 16)); if (!back) { q.poly([[hx - 3, 20 + d], [hx + 3, 20 + d], [hx, 27 + d]], skin); q.rect(hx, 27 + d, 1, 6, hex('#dfeee0')) } })
    before(p, q => arm(q, [hx + e * 4, 26 + d], [hx + e * 9, 32 + d], [hx + e * (11 + s), 39 + d - (s > 0 ? 7 : 0)], e)); face(hx, 14 + d)
  }, spark(p, view, step) { if (view === 'side') { for (let i = 0; i < 3; i++) p.rect(1, 34 + i * 6 + (step % 2), 1, 1, hex('#8a8698')) } } },

  /** Doctor Octopus's flying eye: a green ball banded in gold, a red light behind an iris, and eight silver hoses waving about it, each with an eye and a pincer of its own. */
  flyingOctobot: { w: 108, h: 86, body: 44, flies: true, glow: 0.1, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', e = back ? -1 : 1, cx = 54, cy = 42 + [0, 1, 0, -1][step], green = hex('#3f9a3c'), gold = hex('#e8b52e'), silver = hex('#b6bfd0')
    // A hose from the body: where it bends, where it ends, and which way the eye there looks.
    const hose = (i: number, a: Pt, m: Pt, n: Pt, z: Pt, t: number, r = 4.6) => before(p, q => {
      const w = wave(step, i * 1.7) * 2.2, c = Math.cos((step * Math.PI) / 2 + i * 1.7) * 2.2, M: Pt = [m[0] + c, m[1] + w], N: Pt = [n[0] - w, n[1] + c], Z: Pt = [z[0] + w * 0.8, z[1] + c * 0.8], f = lit(silver, t)
      const on = (k: number): Pt => { const u = 1 - k; return [0, 1].map(j => u * u * u * a[j] + 3 * u * u * k * M[j] + 3 * u * k * k * N[j] + k * k * k * Z[j]) as Pt }
      for (let j = 0; j <= 60; j++) { const [x, y] = on(j / 60); q.ellipse(x, y, 2.6, 2.6, lit(f, 0.68)) }
      for (let j = 0; j <= 60; j++) { const [x, y] = on(j / 60); q.ellipse(x - 0.5, y - 0.6, 1.7, 1.7, f); }
      for (let j = 0; j <= 60; j++) { const [x, y] = on(j / 60); q.set(x - 1, y - 1.5, lit(f, 1.55)) }
      for (let j = 5; j < 58; j += 6) { const [x, y] = on(j / 60), [u, v] = on((j + 1) / 60), l = Math.hypot(u - x, v - y) || 1; q.line(x - ((v - y) / l) * 2, y + ((u - x) / l) * 2, x + ((v - y) / l) * 2, y - ((u - x) / l) * 2, lit(f, 0.66)) }
      const [x, y] = Z, [px, py] = on(0.93), l = Math.hypot(x - px, y - py) || 1, dx = (x - px) / l, dy = (y - py) / l, open = wave(step, i) > 0.3 ? 0.9 : 0.55
      for (const g of [-open, open]) { const u = dx * Math.cos(g) - dy * Math.sin(g), v = dx * Math.sin(g) + dy * Math.cos(g); bar(q, [x + u * 3, y + v * 3], [x + u * (r + 3.5), y + v * (r + 3.5)], 2.6, lit(f, 0.85)); bar(q, [x + u * (r + 3), y + v * (r + 3)], [x + u * (r + 3) + dx * 2.5, y + v * (r + 3) + dy * 2.5], 2.2, lit(f, 1.3)) }
      q.ellipse(x, y, r, r, ball(lit(silver, t * 1.15), x, y, r, r)); if (back) return
      const ex = x + dx * 0.8, ey = y + dy * 0.8; q.ellipse(ex, ey, 2.6, 2.6, INK); q.set(ex - 1, ey - 1, WHITE)
    })
    const eye = (q: Pixels, x: number, y: number, rx: number, ry: number) => { q.ellipse(x, y, rx, ry, ball(gold, x, y, rx, ry)); q.ellipse(x, y, rx * 0.7, ry * 0.7, hex('#3a2f33')); for (let i = 0; i < 6; i++) { const a = i * 1.05 + step * 0.26; q.line(x + Math.cos(a) * rx * 0.3, y + Math.sin(a) * ry * 0.3, x + Math.cos(a + 0.7) * rx * 0.62, y + Math.sin(a + 0.7) * ry * 0.62, hex('#6d5a52')) } q.ellipse(x, y, Math.max(1.6, rx * 0.34), ry * 0.34, hex('#ff3030')); q.rect(x - 1, y - 1, 2, 2, hex('#ffd0c0')) }
    const X = (u: number) => cx + e * u
    if (side) {
      const bx = cx - 11, lx = cx + 4, H = (i: number, m: Pt, n: Pt, z: Pt, t: number) => hose(i, [lx, cy + (z[1] > 0 ? 3 : -3)], [lx + m[0], cy + m[1]], [lx + n[0], cy + n[1]], [lx + z[0], cy + z[1]], t)
      H(1, [6, -16], [-22, -30], [-36, -18], 0.68); H(3, [12, 20], [-8, 34], [-32, 27], 0.68); H(5, [16, -10], [18, -30], [5, -29], 0.68); H(7, [18, 8], [28, 20], [32, 11], 0.68)
      before(p, q => { q.ellipse(bx, cy, 17, 16, ball(green, bx, cy, 17, 16)); for (const u of [-8, 3]) for (let v = -16; v < 17; v++) { const k = Math.sqrt(Math.max(0, 1 - (v / 16) ** 2)); if (k > 0.1) q.rect(bx + u * k - 1, cy + v, 3, 1, v < -5 ? lit(gold, 1.35) : v > 6 ? lit(gold, 0.7) : gold) } q.ellipse(bx - 2, cy + 1, 3, 3, gold); q.ellipse(bx - 2, cy + 1, 1.6, 1.6, lit(gold, 0.6)) })
      before(p, q => { q.poly([[lx - 1, cy - 9], [lx + 5, cy - 7], [lx + 5, cy + 7], [lx - 1, cy + 9]], (_x, y) => (y < cy - 3 ? lit(gold, 1.3) : y > cy + 4 ? lit(gold, 0.72) : gold)) })
      H(0, [14, -12], [4, -34], [-13, -28], 1); H(2, [16, 18], [0, 24], [-3, 34], 1); H(4, [18, -8], [14, -26], [30, -18], 1); H(6, [14, 14], [12, 34], [22, 31], 1)
      before(p, q => eye(q, lx + 6, cy, 5, 9)); return
    }
    const all: [Pt, Pt, Pt][] = [[[-8, -14], [-20, -14], [-13, -29]], [[8, -16], [5, -28], [20, -29]], [[-16, -14], [-24, 6], [-36, -14]], [[18, -6], [26, -18], [37, -11]], [[-18, 4], [-20, 22], [-37, 13]], [[16, 6], [26, 18], [37, 10]], [[-8, 18], [-28, 30], [-16, 34]], [[4, 16], [4, 34], [17, 33]]]
    const hoses = (t: number) => all.forEach(([m, n, z], i) => hose(i, [X(Math.sign(z[0]) * 4), cy + Math.sign(z[1]) * 4], [X(m[0]), cy + m[1]], [X(n[0]), cy + n[1]], [X(z[0]), cy + z[1]], t))
    const globe = () => before(p, q => { q.ellipse(cx, cy, 18, 18, ball(green, cx, cy, 18, 18)); for (const v of [-11, 10]) for (let u = -17; u < 18; u++) { const k = Math.sqrt(Math.max(0, 1 - (u / 18) ** 2)); if (k > 0.15) q.rect(cx + u, cy + v * (0.55 + 0.45 * k) - 1, 1, 3, u < -6 ? lit(gold, 1.3) : u > 7 ? lit(gold, 0.7) : gold) } if (back) { q.ellipse(cx, cy, 4, 4, ball(gold, cx, cy, 4, 4)); q.ellipse(cx, cy, 2, 2, lit(gold, 0.55)); q.line(cx, cy - 17, cx, cy - 13, lit(green, 0.6)); q.line(cx, cy + 13, cx, cy + 17, lit(green, 0.6)) } })
    if (back) { hoses(0.85); globe(); return }
    globe(); hoses(1); before(p, q => eye(q, cx, cy, 8.6, 8.6))
  } },

  /** A gangster in a black suit and a silver devil's mask, low in a lunge: one hand flung up behind him with a spare hilt, in the other a sword of blue-white lightning, and his tie flying. */
  innerDemonsGangsters: { w: 72, h: 62, body: 41, glow: 0.08, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', e = back ? -1 : 1, cx = 36, foot = 60, s = legs(step), d = sink(step), X = (u: number) => cx + e * u, Y = (v: number) => v + d
    const suit = hex('#343950'), rim = hex('#5d7f94'), night = hex('#1f2130'), skin = hex('#c98f68'), iron = hex('#98a2b2'), pale = hex('#e4edf4'), pit = hex('#3b4252'), ice = hex('#8ff2ff'), jade = hex('#2c6a66')
    const P = (q: Pixels, pts: Pt[], f: Fill) => q.poly(pts.map(([u, v]) => [X(u), Y(v)] as Pt), f)
    const leg = (a: number, k: Pt, f: number, lift: number, t: number) => before(p, q => { limb(q, [[X(a), Y(42)], [X(k[0]), k[1] - lift + d * 0.5], [X(f), foot - 4 - lift]], 8, x => (x < X((k[0] + f) / 2) - 2 ? lit(suit, t * 1.18) : lit(suit, t)), 5.4); const x = X(f) - (side ? 3 : 4) + (side ? 0 : e * Math.sign(f)); q.rect(x, foot - 3 - lift, side ? 10 : 8, 3, lit(night, t)); q.rect(x + 1, foot - 3 - lift, 3, 1, lit(rim, t)) })
    const sleeve = (q: Pixels, at: Pt[], t: number) => { limb(q, at, 7.4, lit(suit, t), 5.4); q.line(at[0][0] - 1, at[0][1] - 3, at[1][0] - 1, at[1][1] - 3, lit(rim, t)); const h = at[2], m = at[1], n = Math.hypot(h[0] - m[0], h[1] - m[1]), u = (h[0] - m[0]) / n, v = (h[1] - m[1]) / n; bar(q, [h[0], h[1]], [h[0] + u * 2, h[1] + v * 2], 5, WHITE); q.ellipse(h[0] + u * 4, h[1] + v * 4, 3, 3, ball(skin, h[0] + u * 4, h[1] + v * 4, 3, 3)) }
    // The lightning sword: hilt, a square dark guard, and a blade a little curved.
    const sword = (x: number, y: number, dir: number) => before(p, q => { bar(q, [x - dir, y + 6], [x, y - 2], 3, night); bar(q, [x - 3, y - 3], [x + 4, y - 3], 4, jade); q.rect(x - 2, y - 5, 5, 1, pale); const on: Pt[] = [[x + 0.5, y - 5], [x + 0.5, y - 14], [x + 0.5 + dir * 2, y - 24], [x + 0.5 + dir * 6, y - 34]]; for (let i = 0; i < 3; i++) bar(q, on[i], on[i + 1], [6.4, 6.2, 5.2][i], ice, [6.2, 5.2, 1][i]); for (let i = 0; i < 3; i++) bar(q, on[i], on[i + 1], [3.2, 3, 2.4][i], WHITE, [3, 2.4, 0.6][i]) })
    const spare = (x: number, y: number, dir: number) => before(p, q => { bar(q, [x - dir * 3, y + 1], [x + dir * 5, y - 1], 3, night); q.rect(x + dir * 6 - 1, y - 4, 3, 6, jade); q.rect(x + dir * 6, y - 3, 1, 4, ice) })
    const mask = (x: number, y: number) => before(p, q => {
      const horn = (at: Pt[]) => { limb(q, at.slice(0, 2), 4.6, iron, 4); bar(q, at[1], at[2], 4, pale, 2.4); bar(q, at[2], at[3], 2.4, WHITE, 0.8) }
      if (side) {
        horn([[x, y - 6], [x + 5, y - 9], [x + 9, y - 12], [x + 8, y - 16]]); q.poly([[x - 5, y - 2], [x - 13, y - 7], [x - 10, y], [x - 12, y + 4], [x - 5, y + 5]], lit(iron, 0.8))
        q.ellipse(x, y, 8, 8.4, ball(iron, x, y, 8, 8.4)); q.poly([[x + 4, y - 4], [x + 8, y - 3], [x + 7, y - 1], [x + 11, y + 2], [x + 8, y + 3], [x + 9, y + 8], [x + 3, y + 9], [x, y + 3]], iron); q.ellipse(x - 3, y - 5, 2.4, 1.6, pale)
        q.line(x + 1, y - 4, x + 7, y - 2, pit, 2); q.rect(x + 3, y - 1, 4, 2, ice); q.rect(x + 5, y - 1, 2, 1, WHITE); q.rect(x + 8, y + 1, 2, 1, pale); q.rect(x + 2, y + 4, 7, 3, night); for (const u of [3, 5, 7]) q.rect(x + u, y + 4, 1, 2, WHITE); q.rect(x + 8, y + 3, 1, 3, WHITE); q.line(x - 4, y - 1, x - 1, y + 4, pit); q.line(x - 6, y + 2, x - 3, y + 6, pit); q.line(x - 11, y - 5, x - 6, y, pit); return
      }
      for (const u of [-1, 1]) {
        horn([[x + u * 5, y - 5], [x + u * 9, y - 7], [x + u * 12, y - 11], [x + u * 9, y - 16]]); const c = u < 0 ? iron : lit(iron, 0.72)
        q.poly([[x + u * 6, y - 2], [x + u * 14, y - 4], [x + u * 11, y], [x + u * 13, y + 4], [x + u * 9, y + 4], [x + u * 9, y + 8], [x + u * 4, y + 7]], c); q.line(x + u * 12, y - 3, x + u * 8, y, pit)
      }
      q.ellipse(x, y, 8.4, 8.4, ball(iron, x, y, 8.4, 8.4)); q.ellipse(x - 3, y - 5, 2.4, 1.6, pale)
      if (back) { q.rect(x - 7, y, 14, 2, night); q.rect(x - 1, y - 7, 2, 14, pit); q.rect(x - 2, y - 1, 4, 4, night); q.rect(x - 1, y, 2, 2, pale); return }
      q.line(x - 1, y - 8, x - 1, y - 4, pit, 2); q.line(x - 7, y - 5, x - 2, y - 2, pit, 2); q.line(x + 6, y - 5, x + 1, y - 2, pit, 2); for (const u of [-1, 1]) { const l = u < 0 ? x - 6 : x + 2; q.rect(l, y - 1, 4, 2, ice); q.rect(u < 0 ? l + 2 : l, y - 1, 2, 1, WHITE) }
      q.rect(x - 2, y + 1, 4, 2, pale); q.set(x - 2, y + 2, night); q.set(x + 1, y + 2, night); q.poly([[x - 7, y + 3], [x + 7, y + 3], [x + 5, y + 8], [x - 5, y + 8]], night); for (let u = -5; u < 6; u += 2) q.rect(x + u, y + 4, 1, 1, pale); for (let u = -4; u < 5; u += 2) q.rect(x + u, y + 6, 1, 1, pale); for (const u of [-6, 5]) q.rect(x + u, y + 2, 1, 4, WHITE)
    })
    const tie = (a: Pt, m: Pt, z: Pt) => before(p, q => { limb(q, [a, m, z], 2.6, night, 4); q.line(a[0], a[1] - 1, m[0], m[1] - 1, rim) })
    if (side) {
      spare(cx - 12, Y(8), -1); before(p, q => sleeve(q, [[cx - 3, Y(30)], [cx - 13, Y(22)], [cx - 11, Y(12)]], 0.7))
      leg(-2, [-9 - s * 2, 49], -17 - s * 5, s < 0 ? 2 : 0, 0.7); leg(2, [10 + s * 2, 47], 9 + s * 5, s > 0 ? 2 : 0, 1)
      before(p, q => { q.poly([[cx - 8, Y(40)], [cx - 17 - s, Y(45)], [cx - 15 - s, Y(49)], [cx - 3, Y(46)]], lit(suit, 0.8)); q.poly([[cx - 6, Y(27)], [cx + 4, Y(26)], [cx + 9, Y(31)], [cx + 6, Y(45)], [cx - 7, Y(45)], [cx - 9, Y(36)]], x => (x < cx - 5 ? rim : x > cx + 3 ? night : suit)); q.poly([[cx + 2, Y(26)], [cx + 9, Y(28)], [cx + 8, Y(37)]], WHITE) })
      tie([cx + 8, Y(29)], [cx + 15, Y(30 + s)], [cx + 20, Y(26 - s)]); mask(cx + 4, Y(18)); sword(cx + 23 + s, Y(37), 1); before(p, q => sleeve(q, [[cx - 3, Y(33)], [cx + 6, Y(41)], [cx + 18 + s, Y(38)]], 1.05)); return
    }
    const behind = () => { spare(X(-18), Y(8 + s), -e); before(p, q => sleeve(q, [[X(-8), Y(30)], [X(-19), Y(24 + s)], [X(-17), Y(13 + s)]], back ? 0.85 : 1)) }
    const fore = () => { sword(X(25), Y(36 - s), e); before(p, q => sleeve(q, [[X(8), Y(31)], [X(15), Y(40)], [X(22), Y(38 - s)]], back ? 1 : 0.9)) }
    if (back) fore(); else behind()
    leg(-4, [-11, 50], -14, s > 0 ? 3 : 0, back ? 0.85 : 1); leg(4, [12, 49], 13, s < 0 ? 3 : 0, back ? 1 : 0.85)
    before(p, q => {
      P(q, [[-8, 38], [-14, 48], [-8, 50], [0, 45], [8, 50], [13, 47], [8, 38]], lit(suit, 0.82)); P(q, [[-9, 27], [9, 27], [11, 32], [8, 46], [-8, 46], [-11, 32]], x => (x < cx - 8 ? rim : x > cx + 6 ? night : suit))
      if (back) { q.line(cx, Y(36), cx, Y(48), night); return }
      P(q, [[-7, 27], [7, 27], [0, 43]], WHITE); q.line(X(-8), Y(27), X(-1), Y(42), rim); q.line(X(8), Y(27), X(1), Y(42), rim)
    })
    if (!back) tie([X(0), Y(28)], [X(0), Y(34)], [X(-3 - s * 2), Y(41)])
    if (back) behind(); mask(X(1), Y(18)); if (!back) fore()
  }, spark(p, view, step) {
    const s = legs(step), d = sink(step), e = view === 'back' ? -1 : 1, x = view === 'side' ? 59 + s : 36 + e * 25, y = (view === 'side' ? 37 : 36 - s) + d, ice = hex('#58dcf0'), far = hex('#2fa6c4')
    for (let v = 7; v < 35; v++) for (const u of [-1, 1]) { const mid = x + 1 + (v > 18 ? (e * (v - 18)) / 4 : 0), k = 5 + ((v * 7 + step * 5 + u) % 4) * 0.8, X = mid + u * k; if (!p.solid(X, y - v) && (v + step) % 4 < 3) p.set(X, y - v, (v + step) % 3 ? ice : far) }
    // Little forks that jump off the blade.
    for (let i = 0; i < 3; i++) { const v = 10 + ((i * 9 + step * 7) % 24), u = (i + step) % 2 ? 1 : -1; for (const [a, b] of [[6, 0], [7, -1], [8, -1], [8, -2], [9, -3]]) { const X = x + u * a + (v > 18 ? e * 2 : 0); if (!p.solid(X, y - v + b) && X > 1 && X < 70) p.set(X, y - v + b, a > 7 ? ice : WHITE) } }
  } },
} satisfies Record<string, Beast>
