import { type Fill, hex, lit, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, GOLD, INK, legs, orb, sink, slab, STEEL, WHITE } from './tools.ts'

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
/** A shoot that grows out one way and ends in a curl. */
const curl = (p: Pixels, [x, y]: Pt, angle: number, long: number, turn: number, f: RGB, wide = 2) => {
  for (let i = 0; i < long; i++) { const t = i / long; p.rect(Math.round(x), Math.round(y), t < 0.6 ? wide : 1, t < 0.6 ? wide : 1, t < 0.35 ? lit(f, 0.8) : f); x += Math.cos(angle); y += Math.sin(angle); angle += turn * t * t }
}

const LIGHT = ['#fffef4', '#fff3c4', '#ffdf8e', '#f0b45c', '#c9803c'].map(hex)
/** A streamer of light, whitest at its root, that waves as the steps go round. */
const wisp = (p: Pixels, [x0, y0]: Pt, [x1, y1]: Pt, bend: number, wide: number, step: number, from = 0) => {
  const n = Math.ceil(Math.hypot(x1 - x0, y1 - y0)), u = -(y1 - y0) / n, v = (x1 - x0) / n
  for (let i = 0; i <= n; i++) { const t = i / n, off = Math.sin(t * Math.PI) * bend + Math.sin(t * 5 - (step * Math.PI) / 2) * t * 1.8, w = Math.max(1, Math.round(wide * (1 - t))); p.rect(Math.round(x0 + (x1 - x0) * t + u * off - w / 2), Math.round(y0 + (y1 - y0) * t + v * off - w / 2), w, w, LIGHT[Math.min(4, from + Math.floor(t * 4.2))]) }
}

/** Scourge. */
export const SCOURGE = {
  /** A dragon made of light: a slender gilded head going before a blaze of white, which streams away behind it like the tail of a comet. */
  eternalDragon: { w: 90, h: 66, body: 42, flies: true, glow: 0.4, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', cx = 45, d = sink(step), up = [0, 5, 1, -4][step % 4]
    const gilt = hex('#e9b660'), dim = hex('#a86a34'), pale = hex('#ffe9b0')
    const blaze = (x0: number, y0: number, far = 0): Fill => (x, y) => { const r = Math.hypot(x - x0, (y - y0) * 1.1), a = Math.atan2(y - y0, x - x0); return LIGHT[Math.min(4, Math.max(0, Math.floor(r / 9.5 - 0.7 + far + (Math.sin(a * 17) > 0.35 ? 0.7 : 0))))] }
    const claw = (q: Pixels, x: number, y: number, dir: number) => { limb(q, [[x, y], [x + dir * 2, y + 5], [x + dir * 4, y + 7]], 3.4, dim, 2.2); for (const u of [0, 2]) q.line(x + dir * (3 + u), y + 7, x + dir * (4 + u), y + 10 - u, LIGHT[1]) }
    if (side) {
      // The far wing, straight up; then what trails; then the near wing, whose tip hangs lowest of all.
      wisp(p, [48, 15], [17, 9 + up * 0.4], -3, 7, step, 1); wisp(p, [52, 12], [35, 6 + up * 0.3], -2, 5, step, 1)
      p.poly([[56, 26 + d], [62, 17 - up * 0.5], [63, 10 - up * 0.4], [59, 5 - up * 0.3], [52, 6 - up * 0.3 + 2], [42, 14], [40, 28]], blaze(58, 28, 0.9))
      for (const [a, b, k, w] of [[[34, 24], [3, 14 + up * 0.5], -3, 8], [[32, 32], [2, 29], 2, 9], [[34, 38], [6, 45 - up * 0.4], 3, 8], [[38, 44], [18, 58 - up * 0.5], 3, 7]] as [Pt, Pt, number, number][]) wisp(p, a, b, k, w, step)
      p.poly([[60, 25 + d], [63, 36 + d], [62, 47 - up * 0.4], [59, 57 - up * 0.3], [57, 64 - Math.abs(up) * 0.2], [51, 55 - up * 0.4], [43, 50], [34, 44], [28, 36], [28, 28], [35, 19], [46, 15], [54, 19 + d]], blaze(52, 31))
      for (const [a, b] of [[[59, 30], [55, 56]], [[56, 30], [44, 47]], [[53, 28], [34, 38]]] as [Pt, Pt][]) p.line(a[0], a[1], b[0], b[1], LIGHT[2])
      claw(p, 62, 34 + d, 1); claw(p, 57, 36 + d, 1)
      before(p, q => {
        limb(q, [[53, 31 + d], [59, 28 + d], [64, 23 + d], [70, 20 + d], [75, 21 + d]], 11, (x, y) => (x < 54 ? null : x < 58 ? LIGHT[1] : (x + (y >> 1)) % 4 < 1 ? dim : y > 27 + d - (x - 58) * 0.35 ? pale : gilt), 5); for (let i = 1; i < 4; i++) q.poly([[58 + i * 4, 25 - i * 2 + d], [56 + i * 4, 20 - i * 2 + d], [61 + i * 4, 23 - i * 2 + d]], LIGHT[1])
        const hx = 76, hy = 22 + d
        for (const [u, v] of [[-10, -13], [-15, -8]]) { q.line(hx - 2, hy - 4, hx + u * 0.5, hy + v * 0.85, gilt, 3); q.line(hx + u * 0.5, hy + v * 0.85, hx + u, hy + v, LIGHT[0], 2) }
        q.poly([[hx - 5, hy - 3], [hx, hy - 4], [hx + 5, hy - 1], [hx + 12, hy + 2], [hx + 12, hy + 4], [hx + 3, hy + 5], [hx - 4, hy + 4]], ball(gilt, hx + 2, hy, 10, 6)); q.poly([[hx - 3, hy + 4], [hx + 4, hy + 5], [hx + 10, hy + 7], [hx + 2, hy + 7], [hx - 3, hy + 6]], dim); q.line(hx + 1, hy - 4, hx + 9, hy + 2, LIGHT[1])
        q.rect(hx + 1, hy - 2, 4, 2, INK); q.rect(hx + 2, hy - 1, 2, 1, WHITE); q.set(hx + 10, hy + 2, INK); q.line(hx + 4, hy + 7, hx + 2 - d, hy + 12, pale)
      })
      // The neck comes out of the light with no seam.
      p.ellipse(53.5, 31 + d, 5, 7, LIGHT[0])
      return
    }
    const wing = (e: number) => {
      const X = (u: number) => cx + e * u
      for (const [a, b, k, w] of [[[26, 14], [41, 4 - up * 0.8], 2, 6], [[28, 24], [43, 18 - up], 2, 7], [[25, 33], [42, 34 - up * 0.8], -2, 7], [[18, 42], [33, 51 - up * 0.5], -2, 6]] as [Pt, Pt, number, number][]) wisp(p, [X(a[0]), a[1]], [X(b[0]), b[1] + 3], k * e, w, step + (e > 0 ? 1 : 0), 1)
      p.poly([[X(0), 26 + d], [X(9), 18 + d], [X(15), 7 - up * 0.5], [X(24), 5 - up * 0.7], [X(32), 12 - up], [X(28), 19 - up * 0.6], [X(33), 27 - up * 0.8], [X(25), 32 - up * 0.4], [X(25), 40 - up * 0.4], [X(16), 42], [X(9), 50], [X(0), 48]], blaze(cx, 32))
      for (const [u, v] of [[20, 9 - up * 0.6], [27, 22 - up * 0.6], [20, 36]] as Pt[]) p.line(X(8) - 0.5, 28 + d, X(u) - 0.5, v, LIGHT[2])
    }
    wing(-1); wing(1)
    for (const [u, w] of [[-9, 6], [9, 6], [0, 10]]) wisp(p, [cx + u * 0.5, 44], [cx + u * 1.3, u ? 57 : 64], u ? 0 : 3, w, step + u)
    if (back) {
      const hy = 20 + d
      before(p, q => { limb(q, [[cx, 32 + d], [cx, 24 + d]], 9, gilt, 6); for (const e of [-1, 1]) { q.line(cx + e * 3 - 1, hy, cx + e * 8 - 1, hy - 9, gilt, 3); q.line(cx + e * 8 - 1, hy - 9, cx + e * 7 - 1, hy - 14, LIGHT[1], 2) } orb(q, cx, hy, 5.4, 5, gilt) })
      before(p, q => limb(q, [[cx, 30 + d], [cx, 38 + d], [cx + legs(step) * 2, 48], [cx - legs(step) * 2, 57]], 13, (_, y) => (y % 4 < 1 ? LIGHT[2] : y % 4 < 2 ? LIGHT[0] : LIGHT[1]), 2.6))
      for (let i = 0; i < 5; i++) p.poly([[cx - 2, 33 + i * 5 + d], [cx, 28 + i * 5 + d], [cx + 2, 33 + i * 5 + d]], gilt)
      return
    }
    p.ellipse(cx, 37 + d, 8, 10, blaze(cx, 34)); for (let i = 0; i < 4; i++) p.rect(cx - 5 + i * 0.6, 39 + i * 3 + d, 10 - i, 1, LIGHT[2])
    before(p, q => { claw(q, cx - 6, 41 + d, -1); claw(q, cx + 6, 41 + d, 1) })
    const hy = 25 + d
    before(p, q => {
      for (const e of [-1, 1]) { const t = e < 0 ? 1 : 0.84; q.line(cx + e * 5 - 1, hy - 4, cx + e * 11 - 1, hy - 10, lit(gilt, t), 4); q.line(cx + e * 11 - 1, hy - 10, cx + e * 11 - 1, hy - 17, lit(pale, t), 3); q.line(cx + e * 11 - 1, hy - 17, cx + e * 9 - 1, hy - 21, LIGHT[0], 2); q.poly([[cx + e * 5, hy - 3], [cx + e * 14, hy - 7], [cx + e * 6, hy + 2]], lit(gilt, t * 0.85)); q.poly([[cx + e * 5, hy + 1], [cx + e * 11, hy], [cx + e * 5, hy + 5]], lit(dim, t * 1.1)) }
      q.poly([[cx - 7, hy - 3], [cx - 4, hy - 7], [cx, hy - 10], [cx + 4, hy - 7], [cx + 7, hy - 3], [cx + 6, hy + 3], [cx + 3, hy + 7], [cx + 4, hy + 12], [cx, hy + 17], [cx - 4, hy + 12], [cx - 3, hy + 7], [cx - 6, hy + 3]], ball(gilt, cx, hy + 3, 8, 11)); q.rect(cx - 1, hy - 8, 2, 17, LIGHT[1])
      for (const e of [-1, 1]) { const x = e < 0 ? cx - 6 : cx + 2; q.rect(x, hy - 1, 4, 3, INK); q.rect(x, hy + 1, 4, 1, WHITE); q.rect(e < 0 ? x + 2 : x + 1, hy + 1, 1, 1, INK); q.rect(x, hy - 2, 4, 1, dim) }
      q.set(cx - 3, hy + 11, INK); q.set(cx + 2, hy + 11, INK); q.line(cx - 3, hy + 13, cx, hy + 15, dim); q.line(cx + 2, hy + 13, cx, hy + 15, dim); q.line(cx - 4, hy + 13, cx - 7, hy + 18 + d, pale); q.line(cx + 3, hy + 13, cx + 6, hy + 18 + d, pale)
    })
  }, spark(p, view, step) {
    const cx = view === 'side' ? 34 : 45
    for (let i = 0; i < 7; i++) { const x = cx + Math.round(Math.sin(i * 2.7) * 34), y = 8 + ((i * 17 + step * 4) % 50); if (!p.solid(x, y) && x > 1 && x < 88) p.set(x, y, LIGHT[(i + step) % 2]) }
  } },

  /** A wizard turned to blue glass and too proud to mind: wound about with violet ribbons, hair blown out into branches, fingers like icicles, nose in the air. */
  scornfulEgotist: { w: 72, h: 64, body: 40, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', cx = side ? 37 : back ? 31 : 41, foot = 62, s = legs(step), d = sink(step), w = [0, 2, 0, -2][step % 4]
    const blue = hex('#38b8e6'), deep = hex('#1c74b8'), shine = hex('#c4f6ff'), violet = hex('#8c5cae'), dark = hex('#573472'), pale = hex('#c39ad6'), top = 29 + d
    const glass = (q: Pixels, at: Pt[], wide: number, end = 1.6) => { limb(q, at, wide, deep, end); limb(q, at.map(([x, y]): Pt => [x - 0.5, y - 0.5]), wide * 0.72, blue, end * 0.8); at.forEach((a, i) => { if (i) q.line(at[i - 1][0] - wide * 0.25, at[i - 1][1] - wide * 0.25, a[0] - 0.7, a[1] - 0.7, i % 2 ? shine : lit(blue, 1.25)) }) }
    const cloth: Fill = (x, y) => { const k = (x * 1.3 + Math.sin(y * 0.24) * 5 + 80) % 7; return k < 1.6 ? dark : k > 5.4 ? pale : violet }
    const hand = (q: Pixels, [x, y]: Pt, tips: Pt[]) => { q.ellipse(x, y, 2.6, 2.6, blue); for (const [u, v] of tips) glass(q, [[x, y], [x + u * 0.55 + (v > 0 ? Math.sign(u) : 0), y + v * 0.5], [x + u, y + v]], 2.4, 1.2) }
    const wound = (q: Pixels, [x0, y0]: Pt, [x1, y1]: Pt, n: number) => { for (let i = 0; i < n; i++) { const t = (i + 0.7) / n, x = x0 + (x1 - x0) * t, y = y0 + (y1 - y0) * t; q.line(x - 3, y + 1, x + 3, y - 1, violet, 1); q.line(x - 3, y + 2, x + 3, y, dark, 1) } }
    // Hair: two boughs of glass, each with twigs, all blown one way.
    const mane = (q: Pixels, x: number, y: number, e: number) => {
      const flow = (from: Pt, to: Pt, bend: number, wide: number, tail: number) => {
        const n = Math.ceil(Math.hypot(to[0] - from[0], to[1] - from[1]) * 1.3), at: [number, number, number][] = []
        for (let i = 0; i <= n; i++) { const t = i / n, v = Math.sin(t * Math.PI) * bend + Math.sin(t * 6 - (step * Math.PI) / 2) * t * 1.6 - t ** 5 * tail; at.push([x + from[0] * e + (to[0] - from[0]) * e * t, y + from[1] + (to[1] - from[1]) * t + v, Math.max(1, wide * (1 - t * 0.85))]) }
        for (const [u, v, r] of at) q.ellipse(u, v + 0.6, r / 2 + 0.3, r / 2 + 0.3, deep); for (const [u, v, r] of at) q.ellipse(u, v, r / 2, r / 2 - 0.2, blue); for (const [u, v, r] of at.slice(2)) q.set(u, v - r * 0.3, shine)
      }
      flow([0, -1], [-20, 9], -2, 3.4, 5); flow([-8, -7], [-22, -14], 3, 3, 3); flow([-6, -6], [-27, 3], -1, 4, -4); flow([4, -2], [-31, -3], -9, 6.6, 7)
    }
    const robe = (q: Pixels, e: number) => {
      q.poly([[cx - 6, top + 3], [cx + 6, top + 3], [cx + 5, top + 13], [cx + 9, foot - 9], [cx + e * 13 + 1, foot - 1], [cx + e * 6 + s, foot - 5], [cx + e * 2, foot], [cx - e * 3 + s, foot - 4], [cx - e * 8, foot], [cx - 8, foot - 9], [cx - 5, top + 13]], cloth)
      // Tatters that trail along the floor, and one that curls.
      for (const [u, l, v] of [[8, 14, -2], [5, 10, 0], [-6, 8, 0]]) { const x = cx - e * u; q.line(x, foot - 4, x - e * l * 0.6, foot - 1 + v * 0.5, violet, 2); q.line(x - e * l * 0.6, foot - 1 + v * 0.5, x - e * (l + s), foot - 2 + v - d, dark, 1) }
    }
    const scarf = (q: Pixels, x: number, y: number, r: number, e: number) => { for (let i = 0; i < 4; i++) q.ellipse(x + e * (i % 2), y + 6 - i * 2.4, r - i * 0.9, 2.6, i % 2 ? pale : violet); for (let i = 0; i < 3; i++) q.line(x - r + 1 + i, y + 7 - i * 2.5, x + r - 2 - i, y + 7.4 - i * 2.5, dark) }
    if (side) {
      mane(p, cx, top - 9, 1)
      before(p, q => { glass(q, [[cx, top + 4], [cx + 9, top + 9], [cx + 14, top + 4 + s]], 4, 3); hand(q, [cx + 14, top + 3 + s], [[2, -8], [6, -6], [8, -2], [6, 3]]) })
      robe(p, 1); for (let i = 0; i < 3; i++) p.rect(cx + 3, top + 7 + i * 3, 1, 1, GOLD)
      const hx = cx + 2, hy = top - 6
      // The chin well up, and the nose above everything.
      before(p, q => { q.poly([[hx - 5, hy + 5], [hx - 5, hy - 5], [hx + 1, hy - 8], [hx + 5, hy - 6], [hx + 9, hy - 5], [hx + 9, hy - 3], [hx + 6, hy], [hx + 5, hy + 6]], blue); q.poly([[hx - 5, hy + 5], [hx - 5, hy - 4], [hx - 2, hy - 4], [hx - 1, hy + 5]], deep); q.line(hx, hy - 7, hx + 8, hy - 5, shine); q.rect(hx + 2, hy - 3, 3, 1, INK); q.rect(hx + 3, hy - 2, 2, 1, WHITE); q.line(hx + 1, hy - 5, hx + 4, hy - 6, deep) })
      p.line(hx - 6, hy - 4, hx + 4, hy - 8, violet, 2); p.line(hx - 6, hy - 2, hx + 4, hy - 6, dark); p.line(hx - 6, hy - 3, hx - 12, hy - 1 + w, violet, 2); p.line(hx - 12, hy - 1 + w, hx - 16, hy - 3 + w, pale)
      before(p, q => scarf(q, hx, hy + 5, 7, 1))
      before(p, q => { glass(q, [[cx - 1, top + 5], [cx - 9, top + 10], [cx - 11 - s, top + 18]], 4.6, 3); wound(q, [cx - 8, top + 9], [cx - 11 - s, top + 18], 3); hand(q, [cx - 11 - s, top + 19], [[-5, 5], [-2, 8], [2, 8], [5, 4]]) })
      return
    }
    const e = back ? -1 : 1
    if (!back) mane(p, cx, top - 9, 1)
    // One hand hangs, bored; the other waves you off.
    const low = (q: Pixels) => { const x = cx - e * 18; glass(q, [[cx - e * 6, top + 5], [cx - e * 15, top + 8], [x - e * s, top + 17]], 4.6, 3); wound(q, [cx - e * 15, top + 8], [x - e * s, top + 17], 3); hand(q, [x - e * s, top + 18], [[-6, 5], [-3, 10], [1, 10], [5, 6]]) }
    const high = (q: Pixels) => { const x = cx + e * 17, y = top + 5 - s; glass(q, [[cx + e * 6, top + 5], [cx + e * 11, top + 13], [x, y + 1]], 4.6, 3); wound(q, [cx + e * 11, top + 13], [x, y + 2], 2); hand(q, [x, y], [[e * -2, -8], [e * 3, -9], [e * 8, -5 + s], [e * 8, 1 + s]]) }
    if (back) { before(p, low); before(p, high) }
    robe(p, e)
    if (!back) { p.poly([[cx - 1, top + 6], [cx + 4, top + 6], [cx + 2, top + 16]], dark); for (let i = 0; i < 4; i++) p.rect(cx + 2 - i * 0.5, top + 7 + i * 2.5, 1, 1, GOLD) }
    const hy = top - 6
    if (back) {
      before(p, q => orb(q, cx, hy - 1, 6, 7.4, blue)); before(p, q => mane(q, cx, top - 9, -1)); for (let i = 0; i < 2; i++) { p.line(cx - 6, hy - 1 + i * 3, cx + 5, hy - 3 + i * 3, violet, 2); p.line(cx - 6, hy + 1 + i * 3, cx + 5, hy - 1 + i * 3, dark) }
      p.line(cx - 5, hy, cx - 13, hy + 2 + w, violet, 2); p.line(cx - 13, hy + 2 + w, cx - 17, hy + w, pale); before(p, q => scarf(q, cx, hy + 6, 9, -1)); return
    }
    before(p, q => { q.poly([[cx - 6, hy + 6], [cx - 6, hy - 5], [cx - 3, hy - 8], [cx + 3, hy - 8], [cx + 6, hy - 5], [cx + 5, hy + 6]], slab(blue, cx - 6, 12)); q.line(cx - 4, hy - 6, cx - 5, hy + 1, shine) })
    p.poly([[cx - 1, hy - 3], [cx + 1, hy - 3], [cx + 2, hy + 3], [cx - 2, hy + 3]], shine); p.rect(cx + 1, hy - 1, 1, 4, deep)
    // Eyes half shut, and one brow well up.
    for (const u of [-5, 2]) { p.rect(cx + u, hy - 2, 4, 1, INK); p.rect(cx + u, hy - 1, 4, 2, WHITE); p.rect(cx + u + 2, hy - 1, 1, 2, INK) } p.line(cx + 2, hy - 5, cx + 5, hy - 4, deep); p.line(cx - 5, hy - 3, cx - 2, hy - 3, deep)
    p.line(cx - 7, hy - 5, cx + 6, hy - 7, violet, 2); p.line(cx - 7, hy - 6, cx + 6, hy - 8, pale); p.line(cx + 6, hy - 6, cx + 12, hy - 8 + w, violet, 2); p.line(cx + 12, hy - 8 + w, cx + 16, hy - 6 + w, pale)
    before(p, q => scarf(q, cx, hy + 5, 8, 1)); before(p, low); before(p, high)
  } },

  /** A dragon long dead and called back: hide in rags on a cage of ribs, wings in tatters, one red eye awake, and a tongue it can no longer keep in. */
  bladewingTheRisen: { w: 92, h: 70, body: 42, flies: true, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', cx = 46, foot = 68, s = legs(step), d = sink(step), up = [0, 5, 1, -5][step % 4]
    const hide = hex('#7787a4'), dim = hex('#4a5878'), night = hex('#262c48'), bone = hex('#dcdcc4'), old = hex('#a5a690'), sail = hex('#5a70a6'), lick = hex('#b85a8a'), red = hex('#ff4a2c')
    // The holes let the daylight through.
    const wing = (q: Pixels, x: number, y: number, dir: number, k: number, tone: number) => {
      const at = (u: number, v: number): Pt => [x + dir * u * k, y + v * k - (up * u) / 26], elbow = at(9, -9), wrist = at(13, -25), tips = [at(36, -20), at(37, -2), at(27, 11), at(14, 12)], holes = [at(27, -13), at(21, -3), at(29, -2), at(15, 4)]
      q.poly([[x, y], elbow, wrist, tips[0], at(32, -13), at(34, -9), at(30, -6), tips[1], at(29, 0), at(30, 4), at(24, 3), tips[2], at(20, 5), at(18, 9), at(15, 5), tips[3], at(8, 5), at(6, 8), at(4, 3)], (a, b) => (holes.some(([u, v], i) => ((a - u) / (3.6 - (i % 3) * 0.9)) ** 2 + ((b - v) / (2.4 + (i % 2))) ** 2 < 1) ? null : lit((a * dir + b * 2 + 200) % 11 < 2 ? lit(sail, 0.8) : sail, tone)))
      for (const t of tips.slice(1)) bar(q, wrist, t, 1.8, lit(old, tone * 0.85), 1)
      bar(q, wrist, tips[0], 3, lit(bone, tone), 1); bar(q, elbow, wrist, 3, lit(bone, tone), 3); bar(q, [x, y], elbow, 4.4, lit(hide, tone), 3.2); q.ellipse(elbow[0], elbow[1], 2.4, 2.4, lit(bone, tone)); q.poly([[wrist[0] - 2, wrist[1] + 1], [wrist[0] + dir, wrist[1] - 6], [wrist[0] + 2, wrist[1] + 1]], lit(bone, tone))
      for (const [u, v] of [[24, 3], [15, 5], [30, -6]]) { const [a, b] = at(u, v); q.line(a, b, a + (step % 2), b + 4, lit(sail, tone * 0.8)) }
    }
    const shank = (q: Pixels, a: Pt, b: Pt, c: Pt, f: RGB, dir: number) => { bar(q, a, b, 5, f, 3); bar(q, b, c, 2.6, f, 2.6); q.ellipse(b[0], b[1], 2.4, 2.4, lit(f, 1.12)); q.rect(c[0] - 3, c[1], 7, 2, f); for (const u of dir ? [-2, 1, 4] : [-4, 0, 3]) q.line(c[0] + u, c[1] + 1, c[0] + u + dir, c[1] + 3, night, 2) }
    const spine = (q: Pixels, at: Pt[], from: number, to: number) => at.forEach(([x, y], i) => { const r = from + ((to - from) * i) / (at.length - 1); q.ellipse(x, y, r, r, ball(bone, x, y, r, r)); q.rect(x - 0.5, y - r - 1, 1.5, 2, old) })
    const teeth = (q: Pixels, list: number[][]) => { for (const [x, y, v] of list) { q.poly([[x - 1.4, y], [x + 1.6, y], [x + 0.2, y + v]], v > 0 ? bone : lit(bone, 0.9)) } }
    if (side) {
      wing(p, 48, 34 + d, 1, 0.8, 0.66)
      shank(p, [30, 46 + d], [25 - s * 2, 53], [28 - s * 4, foot - 5 - (s < 0 ? 2 : 0)], old, 1); shank(p, [52, 44 + d], [57 + s * 2, 52], [54 + s * 3, foot - 5 - (s > 0 ? 2 : 0)], old, 1)
      spine(p, [[28, 40 + d], [23, 43 + d], [18, 45], [13, 45 + s], [8, 42 + s], [5, 37 + s], [5, 32 + s]], 3.6, 1.4); p.poly([[2, 32 + s], [5, 23 + s], [9, 32 + s]], hide)
      // What is left of the hide lies over the back; below it are the ribs, with nothing in them.
      p.poly([[27, 38 + d], [35, 33 + d], [54, 32 + d], [59, 38 + d], [55, 49 + d], [44, 52 + d], [32, 48 + d]], night); for (let i = 0; i < 6; i++) { const x = 34 + i * 4; p.line(x, 38 + d, x - 1, 44 + d, bone, 2); p.line(x - 1, 44 + d, x + 2, 49 + d - Math.abs(i - 3) * 0.6, old, 2) }
      p.poly([[24, 40 + d], [29, 33 + d], [40, 30 + d], [54, 30 + d], [60, 35 + d], [58, 41 + d], [54, 38 + d], [50, 42 + d], [46, 38 + d], [40, 41 + d], [36, 38 + d], [31, 44 + d]], ball(hide, 42, 35, 18, 7)); for (let i = 0; i < 6; i++) p.poly([[31 + i * 4.6, 32 + d], [32 + i * 4.6, 26 + d + (i % 2)], [35 + i * 4.6, 32 + d]], i % 2 ? old : bone)
      before(p, q => shank(q, [31, 43 + d], [25 + s * 2, 52], [28 + s * 4, foot - 4 - (s > 0 ? 2 : 0)], bone, 1)); before(p, q => shank(q, [53, 42 + d], [58 - s * 2, 51], [55 - s * 3, foot - 4 - (s < 0 ? 2 : 0)], bone, 1))
      before(p, q => { spine(q, [[57, 36 + d], [60, 32 + d], [62, 27 + d], [63, 22 + d]], 4, 3.4) }); p.poly([[56, 30 + d], [58, 20 + d], [61, 22 + d], [60, 33 + d]], hide)
      const hx = 66, hy = 16 + d, gape = d * 2
      before(p, q => {
        // The lower jaw hangs a good way down.
        q.poly([[hx - 5, hy + 2], [hx + 1, hy + 4], [hx + 3, hy + 11 + gape], [hx + 14, hy + 16 + gape], [hx + 13, hy + 19 + gape], [hx + 2, hy + 18 + gape], [hx - 4, hy + 10]], ball(lit(hide, 0.9), hx + 2, hy + 12, 10, 9)); teeth(q, [[hx + 6, hy + 14 + gape, -4], [hx + 9, hy + 15 + gape, -4], [hx + 12, hy + 16 + gape, -5]])
        q.poly([[hx - 1, hy + 4], [hx + 9, hy + 6], [hx + 5, hy + 12 + gape], [hx + 2, hy + 10 + gape]], hex('#5a1f38'))
        q.poly([[hx - 7, hy + 4], [hx - 7, hy - 4], [hx - 2, hy - 9], [hx + 5, hy - 9], [hx + 13, hy - 7], [hx + 20, hy - 3], [hx + 21, hy + 3], [hx + 17, hy + 6], [hx + 7, hy + 7], [hx, hy + 6]], ball(hide, hx + 5, hy - 1, 15, 9))
        teeth(q, [[hx + 5, hy + 6, 4], [hx + 9, hy + 6, 5], [hx + 13, hy + 6, 5], [hx + 17, hy + 5, 5], [hx + 20, hy + 3, 4]])
      })
      p.ellipse(hx + 17, hy - 2, 2.6, 2.4, night); p.line(hx + 14, hy - 5, hx + 19, hy - 5, lit(hide, 1.3)); p.ellipse(hx + 3, hy - 3, 3.2, 2.8, night); p.rect(hx + 3, hy - 4, 2, 2, red); p.line(hx, hy - 7, hx + 6, hy - 5, lit(hide, 1.3), 2); for (const u of [8, 11]) p.line(hx + u, hy - 2, hx + u + 1, hy + 2, dim); p.poly([[hx - 6, hy - 4], [hx - 14, hy - 8], [hx - 4, hy - 8]], bone); p.poly([[hx - 7, hy + 1], [hx - 13, hy - 1], [hx - 6, hy - 3]], old)
      before(p, q => limb(q, [[hx + 5, hy + 11 + gape * 0.6], [hx + 11, hy + 13 + gape], [hx + 15, hy + 19 + gape], [hx + 14 + s * 2, hy + 27], [hx + 18 + s * 3, hy + 31]], 4.4, (a, b) => ((a + b) % 6 < 1 ? lit(lick, 0.75) : lick), 2))
      before(p, q => wing(q, 42, 34 + d, -1, 0.98, 1))
      return
    }
    const wings = () => { wing(p, cx + 8, 36 + d, 1, 0.98, 0.84); wing(p, cx - 8, 36 + d, -1, 0.98, 1) }
    if (!back) { spine(p, [[cx + 7, 53], [cx + 11, 56], [cx + 16, 58], [cx + 21, 58], [cx + 25, 56 + s], [cx + 28, 53 + s], [cx + 30, 49 + s]], 3, 1.8); p.poly([[cx + 27, 48 + s], [cx + 31, 40 + s], [cx + 34, 48 + s]], hide); wings() }
    for (const u of [-1, 1]) { const m = u * s; shank(p, [cx + u * 7, 50], [cx + u * 14, 54], [cx + u * 12, foot - 4 - (m > 0 ? 3 : 0)], u < 0 ? bone : old, 0) }
    if (back) {
      const hy = 25 + d
      before(p, q => { for (const u of [-1, 1]) q.poly([[cx + u * 4, hy - 3], [cx + u * 13, hy - 10], [cx + u * 8, hy + 2]], u < 0 ? bone : old); orb(q, cx, hy, 9, 8, hide); for (const v of [-5, -1, 3]) q.poly([[cx - 2, hy + v + 2], [cx, hy + v - 4], [cx + 2, hy + v + 2]], bone) })
      wings()
      before(p, q => { q.ellipse(cx, 44 + d, 12, 12, night); for (let i = 0; i < 5; i++) for (const u of [-1, 1]) q.line(cx - 0.5, 36 + i * 4 + d, cx + u * (11 - Math.abs(i - 2) * 1.4), 40 + i * 4 + d, i % 2 ? old : bone, 2); q.poly([[cx - 12, 42 + d], [cx - 8, 34 + d], [cx, 32 + d], [cx + 8, 34 + d], [cx + 12, 42 + d], [cx + 7, 40 + d], [cx + 5, 45 + d], [cx + 1, 40 + d], [cx - 5, 47 + d], [cx - 7, 41 + d]], slab(hide, cx - 12, 24)) })
      before(p, q => { spine(q, [[cx, 33 + d], [cx, 38 + d], [cx, 43 + d], [cx, 48 + d], [cx + s, 53], [cx + s * 2 + 3, 57], [cx + s * 2 + 8, 59], [cx + 13, 57 + s], [cx + 16, 53 + s]], 3, 1.6); q.poly([[cx + 13, 53 + s], [cx + 18, 45 + s], [cx + 20, 53 + s]], hide) }); return
    }
    p.ellipse(cx, 47 + d, 11, 11, night); for (let i = 0; i < 4; i++) for (const u of [-1, 1]) { p.line(cx + u * 10 - 1, 44 + i * 4 + d, cx + u * 2 - 1, 47 + i * 4 + d, u < 0 ? bone : old, 2) } p.rect(cx - 1, 44 + d, 3, 13, bone)
    before(p, q => { for (const u of [-1, 1]) { const y = 47 + d + u * s; limb(q, [[cx + u * 10, 41 + d], [cx + u * 17, 46 + d], [cx + u * 15, y - 7]], 3.4, u < 0 ? bone : old, 2.6); for (const v of [-2, 1, 4]) curl(q, [cx + u * 15 + v * u * 0.8, y - 8], u < 0 ? -2.2 : -0.9, 7, u * -1.4, u < 0 ? lit(hide, 1.1) : hide, 2) } })
    const hy = 26 + d, gape = d * 2
    before(p, q => {
      for (const u of [-1, 1]) { const t = u < 0 ? 1 : 0.82; q.poly([[cx + u * 5, hy - 9], [cx + u * 16, hy - 17], [cx + u * 10, hy - 4]], lit(bone, t)); q.poly([[cx + u * 9, hy - 3], [cx + u * 17, hy - 3], [cx + u * 9, hy + 2]], lit(old, t)) }
      q.poly([[cx - 8, hy + 4], [cx + 8, hy + 4], [cx + 8, hy + 18 + gape], [cx + 4, hy + 22 + gape], [cx - 4, hy + 22 + gape], [cx - 8, hy + 18 + gape]], slab(dim, cx - 8, 16)); q.rect(cx - 6, hy + 5, 12, 13 + gape, hex('#5a1f38')); teeth(q, [[cx - 5, hy + 18 + gape, -5], [cx + 5, hy + 18 + gape, -5]])
      q.poly([[cx - 10, hy - 4], [cx - 6, hy - 10], [cx + 6, hy - 10], [cx + 10, hy - 4], [cx + 9, hy + 6], [cx + 6, hy + 9], [cx - 6, hy + 9], [cx - 9, hy + 6]], ball(hide, cx, hy, 11, 10)); teeth(q, [[cx - 7, hy + 8, 6], [cx - 3, hy + 9, 4], [cx + 3, hy + 9, 4], [cx + 7, hy + 8, 6]])
      for (const u of [-1, 1]) { q.ellipse(cx + u * 5, hy - 2, 3.2, 2.8, night); q.rect(cx + u * 5 - 1, hy - 3, 2, 2, red); q.ellipse(cx + u * 3, hy + 5, 1.8, 1.8, night); q.line(cx + u * 8 - 1, hy - 6, cx + u * 3 - 1, hy - 4, lit(hide, 1.3), 2) } q.rect(cx - 1, hy - 9, 2, 10, lit(hide, 1.2))
    })
    before(p, q => limb(q, [[cx, hy + 14 + gape], [cx + s, hy + 20 + gape], [cx + s * 3, hy + 27 + gape], [cx + s * 6 + 1, hy + 32]], 5.4, (a, _) => (a === cx + s ? lit(lick, 0.72) : lick), 3))
  }, spark(p, view, step) {
    // Grave mist about its feet, never the same shape twice.
    const d = sink(step), side = view === 'side'
    for (let y = 56; y < 69; y++) for (let x = 6; x < 86; x++) { const a = Math.sin(x * 0.13 + step * 1.57) * 2.6 + Math.sin(x * 0.29 - step * 1.57) * 1.2, deep = (y - 61 - a) / 6 - Math.abs(x - 44) / (side ? 60 : 46) + 0.35; if (deep > 0 && (x + y) % 2 === 0 && (deep > 0.42 || y % 2 === 0)) p.set(x, y, hex(deep > 0.6 ? '#7fdcb8' : '#b8f0da')) }
    if (view === 'side') { p.set(70, 12 + d, hex('#ffd0a0')) } else if (view === 'front') for (const u of [-5, 5]) p.set(46 + u - 1, 23 + d, hex('#ffd0a0'))
  } },

  /** She sits on nothing, on two crossed glaives, before a ring of light set with the five colors: a horned hat hung with bells, a veil, and no doubts at all. */
  karonaFalseGod: { w: 94, h: 90, body: 42, flies: true, glow: 0.12, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', cx = 47, s = legs(step), y = sink(step)
    const bronze = hex('#a37a42'), dim = hex('#5f442a'), shine = hex('#e8c070'), violet = hex('#8d739f'), deep = hex('#5b466e'), skin = hex('#cf9562'), haft = hex('#4c382c'), light = hex('#f0eda0'), rim = hex('#c3b95a')
    const drape: Fill = a => ((a + 60) % 4 < 1 ? deep : (a + 60) % 4 > 2.5 ? lit(violet, 1.15) : violet), veil: Fill = (a, b) => ((b + Math.abs(a - cx) * 0.4) % 4 < 1 ? deep : violet)
    // From the spearhead at the top down to the horned guard and the long cleaver.
    const glaive = (q: Pixels, a: Pt, b: Pt, flip: number, tone = 1) => {
      const n = Math.hypot(b[0] - a[0], b[1] - a[1]), ux = (b[0] - a[0]) / n, uy = (b[1] - a[1]) / n, at = (l: number, o: number): Pt => [b[0] + ux * l - uy * o * flip, b[1] + uy * l + ux * o * flip]
      bar(q, a, b, 3, lit(haft, tone)); bar(q, [a[0] - 0.4, a[1] - 0.8], [b[0] - 0.4, b[1] - 0.8], 1, lit(haft, tone * 1.5))
      q.poly([[a[0] + uy * 3, a[1] - ux * 3], [a[0] - ux * 9, a[1] - uy * 9], [a[0] - uy * 3, a[1] + ux * 3]], lit(shine, tone))
      q.poly([at(4, -3), at(18, -4.6), at(25, 2), at(23, 4), at(4, 3.6)], lit(STEEL, tone * 0.72)); q.poly([at(4, 0.4), at(24, 1.4), at(25, 2), at(23, 4), at(4, 3.6)], lit(STEEL, tone))
      q.poly([at(-5, -1.6), at(-1, -3), at(-3, -8), at(3, -5), at(8, -8), at(7, -2), at(9, 0), at(7, 3), at(6, 8), at(2, 4), at(-3, 6), at(-2, 2.6), at(-5, 1.6)], lit(bronze, tone)); bar(q, at(-3, 0), at(6, 0), 1.6, lit(shine, tone))
    }
    const ring = (q: Pixels, x: number, rx: number) => { for (let i = 0; i < 260; i++) { const a = (i / 260) * Math.PI * 2; for (const [r, f] of [[22, rim], [23, light], [24, light], [25, rim]] as [number, RGB][]) q.set(x + Math.cos(a) * r * rx, 46 + y + Math.sin(a) * r, f) } }
    const bell = (q: Pixels, x: number, v: number, far: number) => { const w = Math.round(s * far); q.line(x, v, x + w * 0.5, v + 4, dim); q.rect(x + w - 1, v + 4, 3, 3, GOLD); q.set(x + w - 1, v + 4, WHITE); q.set(x + w + 1, v + 6, dim) }
    const horn = (q: Pixels, x: number, v: number, u: number, k: number, t: number) => { const X = (a: number) => x + u * a * k; q.poly([[X(2), v - 6], [X(8), v - 5], [X(13), v - 7], [X(17), v - 12], [X(20), v - 5], [X(20), v + 3], [X(16), v - 1], [X(12), v + 2], [X(9), v - 1], [X(5), v + 2], [X(2), v]], lit(bronze, t)); q.line(X(5) - 0.5, v - 4, X(16) - 0.5, v - 8, lit(shine, t)); q.line(X(9) - 0.5, v - 3, X(18) - 0.5, v - 3, lit(dim, t * 1.2)) }
    const leg = (_: number, b: number): RGB => (b > 61 + y ? lit(skin, 0.74) : b < 55 + y ? lit(skin, 1.16) : skin)
    if (side) {
      const x = 44; ring(p, x - 6, 0.3)
      p.poly([[x - 9, 38 + y], [x - 3, 38 + y], [x - 2, 60 + y], [x - 3 - s, 85], [x - 6 - s, 80], [x - 9 - s, 89], [x - 12 - s, 82], [x - 12, 60 + y]], drape)
      glaive(p, [x + 23, 24 + y], [x - 18, 70 + y], 1, 0.72)
      before(p, q => glaive(q, [x - 22, 24 + y], [x + 18, 69 + y], -1))
      before(p, q => { q.poly([[x - 5, 38 + y], [x + 4, 38 + y], [x + 6, 45 + y], [x + 3, 51 + y], [x + 5, 60 + y], [x - 6, 60 + y], [x - 3, 51 + y]], slab(bronze, x - 5, 10)); q.line(x - 3, 52 + y, x + 3, 52 + y, dim); q.line(x + 1, 47 + y, x + 5, 45 + y, shine) })
      before(p, q => { limb(q, [[x - 2, 58 + y], [x + 16, 56 + y]], 8.6, leg, 8); limb(q, [[x + 16, 57 + y], [x + 2, 64 + y]], 6.4, leg, 5); q.rect(x - 2, 64 + y, 6, 3, bronze); q.ellipse(x + 17, 57 + y, 4.4, 5, ball(bronze, x + 17, 57 + y, 4, 5)); q.poly([[x + 18, 53 + y], [x + 24, 50 + y], [x + 21, 58 + y]], shine); bar(q, [x + 11, 60 + y], [x + 5, 63 + y], 6, bronze) })
      before(p, q => { q.poly([[x + 1, 54 + y], [x + 8, 55 + y], [x + 8 + s, 78], [x + 6 + s, 84], [x + 4 + s, 79], [x + 1 + s, 86], [x + s, 78]], drape); q.line(x + 1, 53 + y, x + 7, 54 + y, shine, 2) })
      before(p, q => { limb(q, [[x - 1, 42 + y], [x - 3, 51 + y], [x + 6, 56 + y]], 3.6, skin, 3); q.rect(x - 5, 48 + y, 4, 4, bronze) })
      before(p, q => { q.poly([[x - 6, 44 + y], [x - 14, 43 + y], [x - 8, 39 + y], [x - 13, 32 + y], [x - 4, 35 + y], [x + 1, 32 + y], [x + 4, 37 + y], [x + 5, 43 + y], [x - 1, 46 + y]], ball(bronze, x - 2, 40 + y, 9, 7)); q.line(x - 7, 40 + y, x + 2, 38 + y, shine); q.line(x - 6, 43 + y, x + 3, 42 + y, dim) })
      const hx = x + 2, hy = 21 + y
      before(p, q => { q.rect(hx - 4, hy, 9, 7, skin); q.rect(hx - 4, hy, 3, 7, lit(skin, 0.76)); q.rect(hx + 5, hy + 3, 1, 2, skin); q.rect(hx + 1, hy + 2, 4, 3, INK); q.rect(hx + 2, hy + 3, 3, 1, light); q.poly([[hx - 4, hy + 6], [hx + 6, hy + 6], [hx + 6, hy + 13], [hx + 3, hy + 17], [hx - 4, hy + 13]], (_, b) => (b % 4 < 1 ? deep : violet)); q.rect(hx - 4, hy + 6, 10, 1, shine) })
      before(p, q => { horn(q, hx + 2, hy, 1, 0.55, 0.8); q.poly([[hx - 5, hy + 2], [hx - 5, hy - 6], [hx - 2, hy - 10], [hx + 2, hy - 10], [hx + 6, hy - 6], [hx + 6, hy + 2]], slab(bronze, hx - 5, 11)); q.rect(hx - 5, hy, 11, 1, dim); q.rect(hx + 4, hy - 7, 2, 4, shine) }); before(p, q => horn(q, hx - 1, hy, -1, 0.72, 1))
      bell(p, hx - 14, hy + 3, 2); bell(p, hx - 9, hy + 2, 1); bell(p, hx + 12, hy + 3, 2)
      return
    }
    if (!back) ring(p, cx, 1)
    for (const u of [-1, 1]) { const x0 = cx + u * 7, x1 = cx + u * 14; before(p, q => { q.poly([[x0, 41 + y], [x1, 40 + y], [x1 + s + u, 84], [cx + u * 11 + s, 81], [x0 + s, 88]], drape); q.ellipse(x1 - u, 40 + y, 2, 2, GOLD) }) }
    const poles = (q: Pixels) => { glaive(q, [cx - 36, 22 + y + s], [cx + 24, 70 + y - s], -1, back ? 1 : 0.82); glaive(q, [cx + 36, 22 + y - s], [cx - 24, 70 + y + s], 1, back ? 0.82 : 1) }
    if (!back) before(p, poles)
    before(p, q => { q.poly([[cx - 6, 40 + y], [cx + 6, 40 + y], [cx + 7, 46 + y], [cx + 4, 51 + y], [cx + 6, 59 + y], [cx - 6, 59 + y], [cx - 4, 51 + y], [cx - 7, 46 + y]], slab(bronze, cx - 7, 14)); if (!back) { q.line(cx - 6, 46 + y, cx - 1, 49 + y, shine); q.line(cx + 5, 46 + y, cx, 49 + y, shine); q.rect(cx - 4, 52 + y, 8, 1, dim); q.poly([[cx - 2, 51 + y], [cx, 48 + y], [cx + 2, 51 + y], [cx, 54 + y]], hex('#e2483a')) } else for (let i = 0; i < 5; i++) q.rect(cx - 2, 43 + i * 3 + y, 4, 1, dim) })
    for (const u of [-1, 1]) before(p, q => { const t = u < 0 ? 1 : 0.82; limb(q, [[cx + u * 10, 43 + y], [cx + u * 13, 50 + y], [cx + u * 9, 57 + y]], 4, lit(skin, t), 3.2); bar(q, [cx + u * 12.6, 48 + y], [cx + u * 11.6, 53 + y], 4.6, lit(bronze, t)) })
    // Knees to either side, one shin over the other.
    for (const u of [1, -1]) before(p, q => { const f: Fill = (a, b) => lit(leg(a, b), u < 0 ? 1 : 0.86); limb(q, [[cx + u * 5, 56 + y], [cx + u * 18, 60 + y]], 8.4, f, 7.6) }); for (const u of [1, -1]) before(p, q => { const t = u < 0 ? 1 : 0.84; limb(q, [[cx + u * 18, 62 + y], [cx - u * 5, 68 + y]], 5.6, lit(skin, t * 0.94), 4.4); bar(q, [cx + u * 12, 63.6 + y], [cx + u * 2, 66.4 + y], 6, lit(bronze, t)); limb(q, [[cx - u * 6, 68 + y], [cx - u * 11, 69 + y]], 4, lit(bronze, t * 0.85), 2.6); q.ellipse(cx + u * 19, 60 + y, 4.4, 4.8, ball(lit(bronze, t), cx + u * 19, 60 + y, 4, 5)); q.poly([[cx + u * 21, 57 + y], [cx + u * 27, 55 + y], [cx + u * 22, 62 + y]], lit(shine, t)); q.rect(cx + u * 19 - 1, 58 + y, 2, 2, shine) })
    before(p, q => { q.poly([[cx - 4, 55 + y], [cx + 4, 55 + y], [cx + 5 + s, 80], [cx + 3 + s, 86], [cx + 1 + s, 81], [cx + s - 1, 89], [cx - 3 + s, 81], [cx - 5 + s, 85]], drape); q.rect(cx - 6, 54 + y, 12, 2, shine); q.rect(cx - 4, 56 + y, 8, 1, dim) })
    if (back) before(p, poles)
    before(p, q => {
      for (const u of [-1, 1]) { const t = u < 0 ? 1 : 0.82; q.poly([[cx + u * 2, 38 + y], [cx + u * 7, 37 + y], [cx + u * 12, 31 + y], [cx + u * 13, 36 + y], [cx + u * 20, 34 + y], [cx + u * 17, 39 + y], [cx + u * 21, 43 + y], [cx + u * 14, 44 + y], [cx + u * 12, 48 + y], [cx + u * 7, 44 + y]], lit(bronze, t)); q.line(cx + u * 8 - 0.5, 38 + y, cx + u * 16 - 0.5, 37 + y, lit(shine, t)); q.line(cx + u * 8 - 0.5, 41 + y, cx + u * 16 - 0.5, 41 + y, lit(dim, t)) }
      q.poly([[cx - 7, 38 + y], [cx + 7, 38 + y], [cx + 3, 43 + y], [cx - 3, 43 + y]], dim); if (!back) for (const u of [-5, -2, 1, 4]) q.rect(cx + u, 40 + y + (Math.abs(u + 0.5) < 3 ? 1 : 0), 2, 2, GOLD)
    })
    const hy = 21 + y
    before(p, q => {
      if (back) { q.poly([[cx - 5, hy], [cx + 5, hy], [cx + 6, hy + 18], [cx - 6, hy + 18]], drape); return }
      q.rect(cx - 5, hy + 1, 10, 7, skin); q.rect(cx + 3, hy + 1, 2, 7, lit(skin, 0.78)); q.poly([[cx - 5, hy + 7], [cx + 5, hy + 7], [cx + 5, hy + 13], [cx, hy + 20], [cx - 5, hy + 13]], veil); q.rect(cx - 5, hy + 7, 10, 1, shine)
      q.rect(cx - 5, hy + 3, 4, 3, INK); q.rect(cx + 1, hy + 3, 4, 3, INK); q.rect(cx - 4, hy + 4, 3, 1, light); q.rect(cx + 1, hy + 4, 3, 1, light)
    })
    before(p, q => {
      horn(q, cx, hy, -1, 1, 1); horn(q, cx, hy, 1, 1, 0.8); q.poly([[cx - 6, hy + 2], [cx - 6, hy - 6], [cx - 2, hy - 11], [cx + 2, hy - 11], [cx + 6, hy - 6], [cx + 6, hy + 2]], slab(bronze, cx - 6, 12)); q.rect(cx - 6, hy, 12, 1, dim)
      if (!back) { q.poly([[cx - 2, hy - 5], [cx, hy - 9], [cx + 2, hy - 5], [cx, hy - 2]], shine); q.rect(cx - 1, hy - 6, 2, 2, hex('#e2483a')) } else q.rect(cx - 1, hy - 9, 2, 9, dim)
    })
    for (const [u, f] of [[-19, 2], [-13, 1], [12, 1], [18, 2]]) bell(p, cx + u, hy + 3, f)
    if (back) before(p, q => ring(q, cx, 1))
  }, spark(p, view, step) {
    // The five colors go with her, each in its place; one after another they brighten.
    const y = sink(step), side = view === 'side', five = ['#fffbe0', '#4aa8ff', '#7a4aa0', '#ff5a36', '#58cf5a'].map(hex), at: Pt[] = side ? [[14, 60], [12, 40], [20, 14], [44, 4], [71, 36]] : [[14, 45], [20, 15], [47, 5], [74, 15], [80, 45]]
    five.forEach((f, i) => { const on = (i + step) % 5 === 0, x = at[i][0], v = at[i][1] + (((i + step) % 4) < 2 ? 0 : 1) + (i === 2 && !side ? 0 : y); p.rect(x - 1, v - 2, 3, 5, f); p.rect(x - 2, v - 1, 5, 3, f); p.rect(x - 1, v - 1, 1, 1, WHITE); p.rect(x + 1, v + 1, 1, 1, lit(f, 0.6)); if (on) for (const [a, b] of [[0, -4], [0, 4], [-4, 0], [4, 0]]) p.set(x + a, v + b, f) })
  } },

  /** Something green that the forest had mislaid: a man of twisted vine with a head like a stump, moss on the shoulders, long fingers, and shoots that never stop growing. */
  forgottenAncient: { w: 80, h: 72, body: 40, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', cx = side ? 38 : 40, foot = 70, s = legs(step), d = sink(step), w = [0, 0.18, 0, -0.18][step % 4]
    const green = hex('#4f7f38'), dark = hex('#2a5030'), pale = hex('#93bd50'), moss = hex('#7fb03a'), vine = hex('#74cc48'), wood = hex('#c9b07a'), eye = hex('#f2ffd8')
    const bark = (tone = 1, lean = 0): ((x: number, y: number) => RGB) => { const a = lit(green, tone), b = lit(dark, tone), c = lit(pale, tone); return (x, y) => { const k = (x + lean * y + Math.sin(y * 0.32) * 2.2 + 200) % 4.6; return k < 1.1 ? b : k > 3.5 ? c : a } }
    const tuft = (q: Pixels, x: number, y: number, r: number) => { q.ellipse(x, y, r, r * 0.62, ball(moss, x, y, r, r * 0.7)); for (let i = 0; i < 9; i++) { const u = x + ((i * 5) % 9 - 4) * r * 0.24, v = y - r * 0.55 + (i % 3) * r * 0.5; q.poly([[u - 1.6, v], [u + 0.4, v - 3.4], [u + 1.8, v]], i % 3 === 1 ? lit(moss, 0.72) : i % 3 ? pale : lit(moss, 1.12)) } }
    const leg = (q: Pixels, a: Pt, b: Pt, c: Pt, tone: number, dir: number) => { limb(q, [a, b], 9, bark(tone, 0.3), 7); limb(q, [b, c], 7, bark(tone), 6); for (const u of dir ? [-3, 1, 5, 8] : [-6, -2, 2, 6]) q.line(c[0], c[1], c[0] + u, c[1] + 3, lit(green, tone * (u % 2 ? 0.8 : 1)), 3) }
    const fingers = (q: Pixels, [x, y]: Pt, list: Pt[], tone = 1) => { for (const [u, v] of list) { limb(q, [[x + u * 0.3, y], [x + u * 1.15, y + v * 0.55], [x + u * 0.85, y + v]], 2.8, lit(green, tone * (u % 2 ? 0.9 : 1.06)), 1.8); q.rect(x + u * 0.9 - 0.5, y + v - 1, 2, 2, lit(pale, tone)) } }
    const head = (q: Pixels, x: number, y: number) => {
      q.poly([[x - 6, y + 19], [x - 2, y + 14], [x - 3, y + 11], [x - 5, y + 8], [x - 5, y + 1], [x + 5, y + 1], [x + 5, y + 8], [x + 3, y + 11], [x + 2, y + 14], [x + 6, y + 19]], bark()); q.poly([[x - 4, y + 2], [x + 4, y + 2], [x + 4, y + 8], [x + 1, y + 12], [x - 2, y + 12], [x - 4, y + 8]], lit(green, 1.18)); q.rect(x + 3, y + 2, 2, 7, dark)
      q.ellipse(x, y + 1, 5.6, 2.6, dark); q.ellipse(x, y + 0.6, 4.6, 1.9, wood); q.rect(x - 1, y, 3, 1, lit(wood, 0.7))
    }
    // On the flat of the head, one small flower that thinks it is spring.
    const flower = (x: number, y: number) => { const u = s; p.line(x, y, x + u, y - 4, vine); p.rect(x + u - 1, y - 7, 3, 3, hex('#ff9ac8')); p.set(x + u, y - 6, GOLD); p.set(x + 1, y - 2, vine); p.set(x + 2, y - 3, vine) }
    if (side) {
      const y = d
      for (const [a, b, ang, n, t] of [[-9, 26, -2.6, 22, 0.5], [-10, 33, 3.0, 18, 0.55], [-8, 41, 2.6, 15, -0.6], [-5, 23, -1.9, 17, -0.6]]) curl(p, [cx + a, b + y], ang + w, n, t, vine)
      leg(p, [cx - 1, 46 + y], [cx + 5 - s * 5, 55], [cx - 1 - s * 7, foot - 4 - (s < 0 ? 2 : 0)], 0.7, 1)
      before(p, q => { limb(q, [[cx + 3, 28 + y], [cx + 12, 35 + y + s], [cx + 20, 31 + y + s]], 6.5, bark(0.72), 6); fingers(q, [cx + 21, 30 + y + s], [[1, -10], [6, -9], [10, -3]], 0.75) })
      before(p, q => { q.poly([[cx - 9, 27 + y], [cx - 3, 21 + y], [cx + 5, 22 + y], [cx + 9, 30 + y], [cx + 5, 38 + y], [cx + 4, 48 + y], [cx - 5, 49 + y], [cx - 5, 40 + y], [cx - 9, 34 + y]], bark(1, 0.4)) })
      before(p, q => leg(q, [cx - 1, 46 + y], [cx + 5 + s * 5, 55], [cx - 1 + s * 7, foot - 3 - (s > 0 ? 2 : 0)], 1, 1))
      const hx = cx + 6, hy = 9 + y
      before(p, q => { head(q, hx, hy); q.poly([[hx + 3, hy + 4], [hx + 7, hy + 7], [hx + 4, hy + 9]], lit(green, 1.1)) }); p.rect(hx + 1, hy + 4, 3, 3, INK); p.rect(hx + 2, hy + 5, 2, 1, eye); p.line(hx + 1, hy + 11, hx + 4, hy + 10, dark); flower(hx - 1, hy)
      tuft(p, cx - 5, 26 + y, 5); 
      before(p, q => { limb(q, [[cx - 2, 29 + y], [cx - 4 - s * 2, 38 + y], [cx + 3 - s * 5, 46 + y]], 7, bark(1, -0.4), 7.5); fingers(q, [cx + 4 - s * 5, 48 + y], [[-3, 7], [1, 9], [5, 6]]) }); before(p, q => tuft(q, cx - 3, 27 + y, 5.4)); curl(p, [cx - 4 - s * 2, 38 + y], 2.2 - w, 13, 0.7, vine)
      return
    }
    const y = d, e = back ? -1 : 1
    for (const [u, b, ang, n, t] of [[12, 27, -1.0, 24, 0.5], [14, 32, -0.2, 17, 0.6], [8, 24, -1.5, 16, 0.65], [-12, 26, -1.9, 17, -0.55], [9, 42, 0.5, 14, -0.6]]) curl(p, [cx + e * u, b + y], e > 0 ? ang + w : Math.PI - ang + w, n, t * e, vine)
    for (const u of [1, -1]) { const m = u * s; before(p, q => leg(q, [cx + u * 4, 47 + y], [cx + u * 9, 55 - (m > 0 ? 2 : 0)], [cx + u * 8, foot - 3 - (m > 0 ? 4 : 0)], u < 0 ? 1 : 0.84, 0)) }
    if (back) before(p, q => { head(q, cx, 8 + y); q.poly([[cx - 4, 10 + y], [cx + 5, 10 + y], [cx + 4, 25 + y], [cx - 4, 25 + y]], bark(0.95)) })
    before(p, q => { q.poly([[cx - 13, 27 + y], [cx - 7, 22 + y], [cx + 7, 22 + y], [cx + 13, 27 + y], [cx + 11, 33 + y], [cx + 5, 40 + y], [cx + 8, 48 + y], [cx + 3, 51 + y], [cx - 3, 51 + y], [cx - 8, 48 + y], [cx - 5, 40 + y], [cx - 11, 33 + y]], (a, b) => bark(1, b < 35 + y ? 0 : a < cx ? 0.7 : -0.7)(a, b)); if (!back) { q.line(cx - 9, 32 + y, cx - 1, 35 + y, dark, 2); q.line(cx + 8, 32 + y, cx + 1, 35 + y, dark, 2); q.line(cx, 24 + y, cx, 47 + y, dark); q.line(cx - 8, 30 + y, cx - 2, 26 + y, pale) } else { q.line(cx, 24 + y, cx + 1, 47 + y, dark, 2); curl(q, [cx - 4, 28 + y], 0.8, 14, 0.7, vine); curl(q, [cx + 3, 44 + y], -1.9, 13, 0.6, vine) } })
    // One hand held out to be told what it has forgotten; the other hangs with the weight of its own fingers.
    const out = (q: Pixels) => { const x = cx - e * 25, v = 34 + y - s * 2; limb(q, [[cx - e * 12, 29 + y], [cx - e * 17, 40 + y], [x, v + 2]], 6.4, bark(1, 0.5), 7.4); fingers(q, [x - e, v - 1], [[-e * 9, -5], [-e * 5, -12], [e * 1, -13], [e * 7, -8]]) }
    const hang = (q: Pixels) => { limb(q, [[cx + e * 12, 29 + y], [cx + e * 18, 37 + y], [cx + e * (18 + s), 47 + y]], 7, bark(0.86, -0.3), 8.5); fingers(q, [cx + e * (18 + s), 49 + y], [[-e * 6, 8], [-e, 12], [e * 4, 9]], 0.9) }
    before(p, out); before(p, hang); for (const u of [1, -1]) before(p, q => tuft(q, cx + u * 12, 26 + y, 5.8))
    curl(p, [cx + e * 19, 38 + y], e > 0 ? 0.3 + w : Math.PI - 0.3 + w, 13, 0.75 * e, vine)
    if (back) { flower(cx + 1, 8 + y); return }
    const hy = 8 + y
    before(p, q => head(q, cx, hy)); p.rect(cx - 4, hy + 5, 3, 3, INK); p.rect(cx + 1, hy + 5, 3, 3, INK); p.rect(cx - 3, hy + 6, 2, 1, eye); p.rect(cx + 1, hy + 6, 2, 1, eye); p.rect(cx - 1, hy + 7, 2, 3, pale); p.rect(cx - 2, hy + 11, 4, 1, dark); flower(cx + 1, hy)
  }, spark(p, view, step) {
    const d = sink(step), e = hex('#f2ffd8'); if (view === 'side') p.rect(46, 14 + d, 2, 2, e); else if (view === 'front') for (const x of [37, 41]) p.rect(x, 14 + d, 2, 2, e)
  } },
} satisfies Record<string, Beast>
