import { type Fill, hex, lit, Pixels, type RGB } from '../pixels.ts'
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
/** A rope, horn or tail along a curve, from one thickness to another; `f` may color it along its length. */
const rope = (p: Pixels, at: Pt[], wide: number, end: number, f: Fill | ((t: number, i: number) => RGB), along = false) => { const c = curve(at); c.forEach(([x, y], i) => { const t = i / (c.length - 1), r = Math.max(0.6, (wide + (end - wide) * t) / 2); p.ellipse(x, y, r, r, along ? (f as (t: number, i: number) => RGB)(t, i) : f as Fill) }) }
/** Three tones on something round, lit from above and the left, in the colors given. */
const round = (x: number, y: number, rx: number, ry: number, hi: RGB, f: RGB, lo: RGB) => (u: number, v: number): RGB => { const k = ((u - x) / rx) * 0.5 + ((v - y) / ry) * 0.8; return k < -0.4 ? hi : k > 0.42 ? lo : f }
/** The same number for the same question, as good as chance. */
const chance = (i: number) => { const v = Math.sin(i * 127.1 + 3.7) * 43758.5453; return v - Math.floor(v) }
/** A wing of quills: each from somewhere along the arm to its own tip, the first from the wrist and the last from the shoulder, darker along one edge. */
const quills = (q: Pixels, arm: Pt[], tips: Pt[], wide: number, f: (t: number, near: number, i: number) => RGB, far = 1, m = tips.length * 2 - 1) => {
  const a = curve(arm).reverse(), c = curve(tips, 8)
  for (let i = 0; i < m; i++) {
    const g = i / (m - 1), [x0, y0] = a[Math.round(g * (a.length - 1))], [x1, y1] = c[Math.round(g * (c.length - 1))], k = (i % 2 ? 0.9 : 1) * far, x2 = x0 + (x1 - x0) * k, y2 = y0 + (y1 - y0) * k, l = Math.hypot(x2 - x0, y2 - y0) || 1, nx = -(y2 - y0) / l, ny = (x2 - x0) / l
    for (let j = 0; j <= l; j += 0.5) { const t = j / l, r = (wide / 2) * (t < 0.72 ? 0.75 + t * 0.35 : Math.max(0.12, (1 - t) / 0.28)), s = f(t * far, g, i); for (let v = -r; v <= r; v += 0.5) q.set(x0 + ((x2 - x0) * j) / l + nx * v, y0 + ((y2 - y0) * j) / l + ny * v, v > r - 0.9 ? lit(s, 0.7) : s) }
  }
}
/** A wing of skin hung between long fingers that spread from the wrist, `tone` coloring it by how far out. */
const bat = (q: Pixels, root: Pt, wrist: Pt, tips: Pt[], heel: Pt, tone: (r: number, k: number) => RGB, rib: RGB, sag = 0.16) => {
  const rim: Pt[] = [root, wrist], all = [...tips, heel]
  all.forEach((e, i) => { rim.push(e); const n = all[i + 1]; if (n) rim.push([((e[0] + n[0]) / 2) * (1 - sag) + wrist[0] * sag, ((e[1] + n[1]) / 2) * (1 - sag) + wrist[1] * sag]) })
  const far = Math.max(...tips.map(e => Math.hypot(e[0] - wrist[0], e[1] - wrist[1])))
  q.poly(rim, (x, y) => tone(Math.hypot(x - wrist[0], y - wrist[1]) / far, Math.floor(Math.atan2(y - wrist[1], Math.abs(x - wrist[0])) * 9)))
  for (const e of tips) curve([wrist, [(wrist[0] + e[0]) / 2, (wrist[1] + e[1]) / 2 - 1], e]).forEach(([x, y], i, c) => q.rect(x, y, i < c.length * 0.5 ? 2 : 1, 1, rib))
}
/** A crooked stroke of lightning: a violet sheath about a white heart. */
const bolt = (p: Pixels, a: Pt, b: Pt, seed: number, wild = 4, wide = 3) => {
  const n = Math.max(3, Math.round(Math.hypot(b[0] - a[0], b[1] - a[1]) / 6)), at: Pt[] = []
  for (let i = 0; i <= n; i++) { const t = i / n, j = i && i < n ? wild : 0; at.push([a[0] + (b[0] - a[0]) * t + (chance(seed + i) - 0.5) * 2 * j, a[1] + (b[1] - a[1]) * t + (chance(seed + i + 50) - 0.5) * 2 * j]) }
  for (let i = 0; i < n; i++) bar(p, at[i], at[i + 1], wide, hex('#a93cf0'))
  for (let i = 0; i < n; i++) p.line(at[i][0], at[i][1], at[i + 1][0], at[i + 1][1], i < n * 0.6 ? WHITE : hex('#f6b8ff'))
}
/** A long hand: a palm, and fingers fanned about the way it points, in quarters of a turn from the right. */
const claw = (q: Pixels, [x, y]: Pt, way: number, f: RGB, long = 6, nail = INK, fan = 0.42) => { q.ellipse(x, y, 2, 2, f); for (let i = -1.5; i <= 1.5; i++) { const a = way * Math.PI / 2 + i * fan, k = Math.abs(i) > 1 ? 0.8 : 1, m: Pt = [x + Math.cos(a) * long * 0.6 * k, y + Math.sin(a) * long * 0.6 * k], e: Pt = [x + Math.cos(a * 0.9 + way * 0.157) * long * k, y + Math.sin(a * 0.9 + way * 0.157) * long * k + 0.6]; q.line(x, y, m[0], m[1], i > 0 ? lit(f, 0.8) : f, 2); q.line(m[0], m[1], e[0], e[1], i > 0 ? lit(f, 0.8) : f); q.set(e[0], e[1], nail) } }

/** Guilds of Ravnica. */
export const GUILDS = {
  /** A hawk with the storm in it: head and shoulders red hot, wings that go through magenta and violet to white-pink edges, the beak open in a scream, and between its feet a ball of lightning that it will not let go of. */
  arclightPhoenix: { w: 132, h: 92, body: 42, flies: true, glow: 0.5, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', x = 66, up = [0, 7, 2, -7][step % 4], w = [0, 1.5, 0, -1.5][step % 4]
    const fire = hex('#f8442a'), red = hex('#d81c34'), wine = hex('#a3143c'), rose = hex('#d22a8c'), violet = hex('#8a2cc4'), deep = hex('#4c1c94'), pink = hex('#ff9ce0'), pale = hex('#ffe2fa'), beak = hex('#3c2450'), eye = hex('#ffe24a')
    const plume = (k: number) => (t: number, near: number, i: number): RGB => { const h = near * 0.62 + (1 - t) * 0.62 + (i % 2 ? 0.05 : 0); return lit(t > 0.93 ? pale : t > 0.82 ? pink : h > 0.86 ? red : h > 0.66 ? rose : h > 0.38 ? violet : deep, k) }
    const wing = (arm: Pt[], tips: Pt[], k = 1) => before(p, q => { quills(q, arm, tips, 7.5, plume(k), 1, 17); quills(q, arm, tips, 6.5, (t, near, i) => lit(t > 0.52 ? pink : near + (1 - t) > 1.15 ? red : near > 0.3 ? rose : i % 2 ? rose : violet, k), 0.58, 13); quills(q, arm, tips, 6, (_, near, i) => lit(near > 0.6 ? (i % 2 ? hex('#ff6a30') : fire) : near > 0.25 ? red : rose, k), 0.3, 11); rope(q, arm, 5.5, 2.5, (t: number) => lit(t < 0.35 ? fire : t < 0.7 ? red : rose, k), true); rope(q, arm.map(([u, v]): Pt => [u, v - 2]), 1.6, 1, lit(pale, k)) })
    const tail = (root: Pt, to: Pt[]) => before(p, q => to.forEach((e, i) => { const m: Pt = [(root[0] + e[0]) / 2 + (i - to.length / 2) * 1.5, (root[1] + e[1]) / 2]; rope(q, [root, m, e], 6, 1.5, (t: number) => (t < 0.3 ? red : t < 0.55 ? rose : t < 0.8 ? violet : pink), true) }))
    const foot = (a: Pt, b: Pt) => before(p, q => { limb(q, [a, b], 5, wine, 3); for (const u of [-3, 0, 3]) q.line(b[0], b[1], b[0] + u, b[1] + 4, beak, 2) })
    // The head turned to one side as a hawk's is, `o` which way.
    const head = (u: number, v: number, o: number) => before(p, q => {
      const P = (at: Pt[]): Pt[] => at.map(([a, b]): Pt => [u + o * a, v + b])
      q.poly(curve(P([[-9, 13], [-10, 6], [-8, 0], [-3, -4], [3, -4.5], [7, -2], [7, 3], [4, 7], [6, 13]]), 5), round(u - 1, v + 4, 9, 11, hex('#ff7a38'), fire, red))
      for (const [a, c, l, k] of [[-5, -2, 9, -3], [-7, 2, 9, 0], [-8, 6, 8, 2]]) bar(q, [u + o * a, v + c], [u + o * (a - l), v + c + k], 3.6, c === 2 ? fire : red, 0.6)
      for (const [a, c, l] of (side ? [[-8, -6, 3], [-4, -6, 4], [0, -5, 4], [4, -4, 3]] : [[-8, -3, 6], [-4, -1, 8], [0, 1, 9], [4, 2, 6]])) bar(q, [u + o * a, v + 10], [u + o * (a + c), v + 12 + l], 5, a % 8 ? fire : red, 0.6)
      // A short hook of a beak, wide open.
      q.poly(P([[5, -3.5], [9, -3.5], [12, -1], [12.6, 3.4], [10.4, 1.4], [5, 1.4]]), pale); q.poly(P([[9, -3], [12, -1], [12.6, 3.4], [10.4, 1.4]]), pink); q.poly(P([[4, 4], [7, 4.5], [10, 7.4], [5, 7]]), pink); q.poly(P([[4, 1.4], [9.6, 1.4], [8, 5.4], [4, 4.4]]), hex('#5c0f3c'))
      q.line(u - o * 2, v - 3, u + o * 6, v - 1, wine, 2); q.rect(u + (o > 0 ? 1 : -4), v - 1, 4, 2, eye); q.rect(u + (o > 0 ? 3 : -4), v - 1, 1, 2, INK)
    })
    if (side) {
      const up = [1, 4, 2, -7][step % 4]
      wing([[70, 40], [72, 27 - up], [66, 14 - up], [57, 9 - up * 0.6]], [[40, 9 - up], [36, 15 - up], [40, 28 - up], [48, 40], [58, 48]], 0.72)
      tail([48, 52], [[18, 50 + w], [17, 58], [24, 67 - w], [34, 73], [42, 76]])
      foot([60, 54], [56 - w, 68])
      before(p, q => { q.poly(curve([[44, 50], [54, 40], [70, 34], [82, 30], [90, 36], [84, 48], [70, 57], [54, 58]], 6), round(68, 45, 24, 13, hex('#ff7a30'), fire, wine)); for (let i = 0; i < 16; i++) { const u = 54 + (i * 7) % 29, v = 40 + (i * 5) % 14; if (q.solid(u + 1, v + 2) && q.solid(u - 2, v)) { q.line(u - 1, v, u, v + 1, red); q.line(u, v + 1, u + 1, v, red) } } })
      head(88, 28, 1)
      wing([[74, 42], [62, 27 - up], [46, 16 - up], [30, 12 - up]], [[7, 12 - up * 1.1], [5, 24 - up], [12, 41 - up], [26, 54 - up * 0.5], [56, 58]])
      return
    }
    const wings = () => { for (const u of [1, -1]) wing([[x + u * 4, 38], [x + u * 17, 26 - up], [x + u * 33, 18 - up], [x + u * 46, 18 - up]], [[x + u * 62, 20 - up * 1.7], [x + u * 60, 35 - up * 1.4], [x + u * 48, 50 - up], [x + u * 30, 59 - up * 0.4], [x + u * 7, 60]], u > 0 ? 0.93 : 1) }
    const fan = () => tail([x, 52], [[x - 15, 73 + w], [x + 15, 73 - w], [x - 8, 79], [x + 8, 79], [x, 82 + w]])
    if (!back) { wings(); fan(); for (const u of [-1, 1]) foot([x + u * 5, 54], [x + u * 6, 68 + u * w * 0.5]) }
    before(p, q => { q.poly(curve([[x, 30], [x + 10, 35], [x + 11, 47], [x + 5, 58], [x, 61], [x - 5, 58], [x - 11, 47], [x - 10, 35], [x, 30]], 5), round(x, 45, 12, 16, hex('#ff7a38'), fire, red)); for (let r = 0; r < 5; r++) for (let i = -2; i <= 2; i++) { const u = x + i * 4 + (r % 2 ? 2 : 0), v = 38 + r * 4; if (q.solid(u - 2, v) && q.solid(u + 2, v + 1)) { q.line(u - 1, v, u, v + 1, back ? wine : red); q.line(u, v + 1, u + 1, v, back ? wine : red) } } })
    if (back) { for (const u of [-1, 1]) foot([x + u * 5, 56], [x + u * 6, 68 + u * w * 0.5]); wings(); fan(); before(p, q => { q.poly(curve([[x, 18], [x + 7, 22], [x + 8, 32], [x + 10, 42], [x, 50], [x - 10, 42], [x - 8, 32], [x - 7, 22], [x, 18]], 5), round(x, 30, 10, 14, hex('#ff7a38'), fire, red)); for (const [u, l] of [[-9, 50], [9, 50], [-5, 54], [5, 54], [0, 58]]) bar(q, [x + u * 0.8, 40], [x + u, l], 6, u % 2 ? red : fire, 0.6); for (let v = 27; v < 46; v += 5) for (const u of [-4, 0, 4]) { const k = x + u + (v % 2 ? 0 : 2); q.line(k - 1, v, k, v + 1, wine); q.line(k, v + 1, k + 1, v, wine) } for (const u of [-3, 0, 3]) bar(q, [x + u, 21], [x + u * 1.6 - 3, 15 - (u ? 0 : 2)], 3.4, u ? red : fire, 0.6) }) }
    else head(x - 1, 23, 1)
  }, spark(p, view, step) {
    const side = view === 'side', c: Pt = side ? [54, 75] : [66, 75], k = step * 17 + (side ? 400 : 0)
    // The star of the painting: rays out of the heart, and crooked arcs that find the ground.
    const ray = (a: number, l: number, f: RGB, wide: number) => { const e: Pt = [c[0] + Math.cos(a) * l, Math.min(91, c[1] + Math.sin(a) * l * 0.85)]; bar(p, c, e, wide, f, 0.6) }
    for (let i = 0; i < 9; i++) ray(i * 0.698 + 0.2 + step * 0.12, 15 + chance(i + step * 9) * 7, hex('#a93cf0'), 7)
    for (const [u, v] of [[-32, 8], [31, 5], [-12, 16], [13, 16], [-20, -6], [21, -7]]) bolt(p, c, [c[0] + u + (chance(k + u) - 0.5) * 5, Math.min(90, c[1] + v)], k + u * 3 + 90, 3.4, 2.4)
    if (side) bolt(p, [14, 44], [6, 62 + step], k + 7, 3, 2); else for (const u of [-1, 1]) bolt(p, [66 + u * 50, 42], [66 + u * (55 + (step % 2) * 3), 64], k + u * 9 + 20, 3, 2)
    p.ellipse(c[0], c[1], 9, 8, hex('#d868ff')); for (let i = 0; i < 9; i++) ray(i * 0.698 + 0.2 + step * 0.12, 11 + chance(i + step * 9) * 4, hex('#ffc4ff'), 5)
    p.ellipse(c[0] + (step % 2), c[1], 6, 5.4, WHITE)
  } },

  /** A demon of the moonlit alleys: a horned skull of a face with yellow eyes and a gaping jaw, black wings in tatters, two long arms flung wide, and out of its shaggy body far more arms than anyone needs, one of them raised beside its mouth to whisper. */
  doomWhisperer: { w: 138, h: 108, body: 43, flies: true, glow: 0.05, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', x = 69, up = [0, 5, 2, -5][step % 4], w = [0, 1.6, 0, -1.6][step % 4], v2 = [1.2, 0, -1.2, 0][step % 4]
    const night = hex('#1d1f33'), blue = hex('#2d3454'), moon = hex('#5a6a98'), pelt = hex('#49323f'), dark = hex('#2a1c2a'), sheen = hex('#755465'), flesh = hex('#8d6c78'), bare = hex('#c79a8c'), bone = hex('#a8838a'), yellow = hex('#e8f04a'), maw = hex('#5c1226'), tooth = hex('#efe2cf')
    const wing = (o: number, root: Pt, wrist: Pt, tips: Pt[], heel: Pt, k = 1) => before(p, q => { bat(q, root, wrist, tips, heel, (r, g) => lit(r > 0.9 ? moon : (g + 40) % 2 ? night : blue, k), lit(moon, k), 0.26); rope(q, [root, [(root[0] + wrist[0]) / 2, (root[1] + wrist[1]) / 2 - 2], wrist], 5, 3, lit(pelt, k)); q.line(root[0], root[1] - 2, wrist[0], wrist[1] - 1, lit(moon, k)); bar(q, wrist, [wrist[0] + o * 2, wrist[1] - 7], 3, lit(bone, k), 0.5) })
    const arm = (at: Pt[], way: number, f: RGB = flesh, wide = 5, long = 9) => before(p, q => { limb(q, at, wide, f, wide * 0.62); for (let i = 0; i + 1 < at.length; i++) q.line(at[i][0], at[i][1] - wide * 0.25, at[i + 1][0], at[i + 1][1] - wide * 0.2, lit(f, 1.25)); q.ellipse(at[1][0], at[1][1], wide * 0.52, wide * 0.52, lit(f, 0.86)); claw(q, at[at.length - 1], way, f, long) })
    const leg = (at: Pt[]) => before(p, q => { limb(q, at, 6.4, bare, 3.6); q.line(at[0][0] + 1, at[0][1], at[1][0] + 1, at[1][1], lit(bare, 0.75)); q.line(at[1][0] + 1, at[1][1], at[2][0] + 1, at[2][1], lit(bare, 0.75)); const [u, v] = at[2]; for (const d of [-3, 0, 3]) q.line(u, v, u + d + 1, v + 4, bare, 2) })
    const shag: Fill = (u, v) => { const g = Math.sin(u * 1.15 + Math.sin(v * 0.24) * 2.2); return g > 0.66 ? sheen : g < -0.45 ? dark : pelt }
    const strand = (at: Pt[], f = pelt) => before(p, q => rope(q, at, 3.4, 1, f))
    const horn = (q: Pixels, u: number, v: number, o: number) => { rope(q, [[u, v], [u + o * 4, v - 4], [u + o * 4, v - 10], [u + o * 1, v - 13]], 4.6, 1, (t: number) => (t > 0.6 ? moon : t > 0.3 ? sheen : pelt), true) }
    if (side) {
      wing(-1, [62, 44], [60, 14 - up], [[38, 4 - up * 0.5], [26, 18 - up], [24, 36 - up]], [54, 58], 0.75)
      arm([[72, 42], [87, 34 - w], [101, 23 - w]], -0.5, lit(flesh, 0.8))
      strand([[58, 66], [50, 78], [40, 84], [34, 92 + w]]); strand([[62, 68], [58, 82], [62, 94 - w]], dark)
      leg([[64, 66], [58, 82], [50 - w, 99]])
      arm([[72, 52], [86, 60], [99, 56 + w]], 0, lit(flesh, 0.8)); arm([[70, 60], [80, 72], [90, 82 - w]], 0.7, lit(flesh, 0.85))
      before(p, q => { q.poly(curve([[60, 40], [70, 33], [82, 36], [84, 48], [78, 62], [70, 74], [58, 72], [52, 58]], 6), shag); for (let i = 0; i < 6; i++) bar(q, [56 + i * 4, 66], [52 + i * 4.4, 78 + chance(i) * 8 + (i % 2 ? w : 0)], 4, i % 2 ? dark : pelt, 0.8) })
      leg([[68, 68], [72, 85], [66 + w, 102]])
      arm([[66, 58], [72, 72], [84, 76 + w]], 0.3, bare, 4.6, 6); arm([[64, 52], [62, 68], [70, 82 - w]], 0.6, flesh, 4.6, 6)
      wing(-1, [64, 46], [44, 17 - up], [[10, 14 - up * 1.4], [6, 36 - up], [14, 58 - up * 0.6], [30, 74]], [60, 66])
      before(p, q => {
        horn(q, 78, 20, -1); q.ellipse(80, 25, 9, 9, round(80, 25, 9, 9, lit(bone, 1.2), bone, flesh)); q.poly([[82, 17], [89, 22], [93, 28], [91, 31], [82, 31]], bone); q.poly([[78, 31], [90, 31], [88, 41 + v2], [80, 39 + v2]], flesh)
        q.poly([[82, 31], [92, 30], [89, 37 + v2], [83, 36 + v2]], maw); for (const u of [84, 87, 90]) { q.rect(u, 30, 1, 3, tooth); if (u < 90) q.rect(u - 0.4, 35 + v2, 1, 2, tooth) }
        q.ellipse(84.5, 24, 3.4, 3, INK); q.rect(84, 23, 3, 2, yellow); q.rect(86, 23, 1, 1, WHITE); q.rect(91, 27, 1, 2, INK); bar(q, [79, 19.5], [88, 21], 2, pelt)
        for (const [a, b] of [[81, 47], [85, 49], [88, 46]]) bar(q, [a, 38 + v2], [a - 1, b + v2], 2.4, pelt, 0.6)
      })
      before(p, q => horn(q, 83, 18, 1))
      arm([[68, 46], [84, 56], [97, 44 + v2]], -0.9, flesh, 4.6, 6); arm([[66, 42], [80, 47 + w], [104, 41 + w]], -0.15, lit(flesh, 1.08), 6, 8); return
    }
    const wings = () => { for (const u of [1, -1]) wing(u, [x + u * 7, 42], [x + u * 31, 17 - up], [[x + u * 62, 15 - up * 1.6], [x + u * 64, 37 - up * 1.3], [x + u * 54, 58 - up], [x + u * 37, 74 - up * 0.5]], [x + u * 8, 68], u > 0 ? 0.92 : 1) }
    const wide = () => { arm([[x - 8, 40], [x - 25, 37 - w], [x - 42, 27 - w]], back ? 2.35 : -1.7, flesh, 6.4, 11); arm([[x + 8, 40], [x + 25, 34 + w], [x + 44, 33 + w]], back ? -0.2 : 0.1, flesh, 6.4, 11) }
    const many = (k: number) => {
      arm([[x - 9, 50], [x - 23, 58], [x - 38, 62 + w]], 1.6, lit(flesh, k)); arm([[x + 9, 50], [x + 22, 54], [x + 35, 64 - w]], 0.6, lit(flesh, k))
      arm([[x - 7, 58], [x - 20, 72], [x - 29, 86 - w]], 1.2, lit(bare, k), 5.4); arm([[x + 7, 58], [x + 17, 72], [x + 29, 80 + w]], 0.5, lit(flesh, k))
    }
    if (!back) wings()
    strand([[x - 4, 68], [x - 14, 82], [x - 11, 92], [x - 17, 99 + w]]); strand([[x + 4, 68], [x + 15, 80], [x + 13, 90], [x + 19, 98 - w]], dark)
    if (back) { many(0.85); wide() }
    leg([[x - 4, 68], [x - 8, 85], [x - 5 - w, 102]]); leg([[x + 4, 68], [x + 8, 83], [x + 5 - w, 99]])
    before(p, q => { q.poly(curve([[x - 11, 36], [x, 32], [x + 11, 36], [x + 12, 50], [x + 9, 64], [x + 5, 74], [x - 5, 74], [x - 9, 64], [x - 12, 50]], 6), shag); for (let i = 0; i < 7; i++) bar(q, [x - 9 + i * 3, 66], [x - 12 + i * 4, 77 + chance(i + 3) * 9 + (i % 2 ? w : -w)], 4, i % 2 ? dark : pelt, 0.8); if (back) for (let i = 0; i < 6; i++) q.ellipse(x, 40 + i * 5, 1.8, 1.4, bone) })
    if (back) wings()
    else {
      many(1); wide()
      arm([[x + 5, 48], [x + 1, 61], [x - 9, 66 + w]], 1.8, bare, 4.8, 6); arm([[x - 5, 50], [x - 2, 64], [x + 7, 71 - w]], 0.5, flesh, 4.8, 6)
    }
    const hy = 25
    before(p, q => {
      horn(q, x - 6, hy - 6, -1); horn(q, x + 6, hy - 6, 1)
      if (back) { q.ellipse(x, hy, 9.6, 10, shag); for (const u of [-6, -2, 2, 6]) bar(q, [x + u, hy + 4], [x + u * 1.2, hy + 15], 4, u % 4 ? pelt : dark, 1); return }
      q.ellipse(x, hy, 9.6, 9.4, round(x, hy, 9.6, 9.4, lit(bone, 1.2), bone, flesh)); q.poly([[x - 7, hy + 5], [x + 7, hy + 5], [x + 5, hy + 16 + v2], [x - 5, hy + 16 + v2]], flesh)
      q.poly([[x - 5, hy + 7], [x + 5, hy + 7], [x + 3, hy + 14 + v2], [x - 3, hy + 14 + v2]], maw); for (const u of [-5, -2, 1, 4]) { q.rect(x + u, hy + 6, 1, 3, tooth); if (Math.abs(u) < 3) q.rect(x + u, hy + 12 + v2, 1, 2, tooth) }
      for (const u of [-1, 1]) { q.ellipse(x + u * 4.4, hy + 0.5, 3.5, 3.2, INK); q.rect(x + (u < 0 ? -6 : 3), hy, 3, 2, yellow); q.rect(x + (u < 0 ? -5 : 4), hy, 1, 1, WHITE); bar(q, [x + u * 1, hy - 2], [x + u * 9, hy - 5], 2, pelt) } q.rect(x - 1, hy + 3, 1, 2, INK); q.rect(x + 1, hy + 3, 1, 2, INK)
      for (const u of [-5, -1.5, 2, 5]) bar(q, [x + u, hy + 15 + v2], [x + u * 0.8, hy + 20 + (u % 2 ? 3 : 0) + v2], 2.6, pelt, 0.6)
    })
    if (!back) arm([[x + 9, 48], [x + 23, 49], [x + 15, 36 + v2]], -1.35, lit(bare, 1.05), 4.6, 8)
  } },

  /** The warleader at the head of her legion: a storm of red hair from under a crowned helm, silver plate with a gold sun on the breast, dark wings with the fire behind them burning along their edges, a skirt of pale gold, a sword of light held high and a dark wavy one held low. */
  aurelia: { w: 138, h: 106, body: 43, flies: true, glow: 0.12, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, x = side ? 72 : 69, M = (u: number, y: number): Pt => [x + e * u, y], up = [-1, 2, 0, -6][step % 4], w = [0, 1.8, 0, -1.8][step % 4], s = legs(step)
    const steel = hex('#b9bfd0'), dim = hex('#6c7088'), dark = hex('#3b3a4e'), gold = hex('#f0b93c'), brown = hex('#6a2a20'), umber = hex('#43191c'), rust = hex('#9a3c22'), ember = hex('#ff9a34'), sun = hex('#ffe08a'), red = hex('#c23a1c'), flame = hex('#f0702c'), wine = hex('#7c1e18'), skin = hex('#f0b890'), shade = hex('#c07c58'), cloth = hex('#ecd49a'), fold = hex('#b98c52')
    const wing = (arm: Pt[], tips: Pt[], k = 1) => before(p, q => { quills(q, arm, tips, 8, (t, _n, i) => lit(t > 0.93 ? ember : t > 0.8 ? rust : i % 2 ? umber : brown, k), 1, 15); quills(q, arm, tips, 7, (t, _n, i) => lit(t > 0.5 ? rust : i % 2 ? brown : umber, k), 0.6, 13); quills(q, arm, tips, 6, (t, _n, i) => lit(t > 0.27 ? flame : i % 2 ? rust : brown, k), 0.32, 11); rope(q, arm, 6, 3.5, lit(rust, k)); rope(q, arm.map(([u, v]): Pt => [u, v - 2]), 2.4, 1.6, ember); rope(q, arm.map(([u, v]): Pt => [u, v - 3]), 1, 1, sun) })
    const plate = (x0: number, y0: number, rx: number, ry: number, k = 1) => round(x0, y0, rx, ry, lit(WHITE, k), lit(steel, k), lit(dim, k))
    const arm = (at: Pt[], k = 1) => before(p, q => { limb(q, at, 6, lit(steel, k), 5); for (let i = 0; i < 2; i++) for (const t of [0.3, 0.55, 0.8]) { const [a, b] = [at[i], at[i + 1]], n = Math.hypot(b[0] - a[0], b[1] - a[1]), c: Pt = [a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t], u = ((b[1] - a[1]) / n) * 2, v = ((b[0] - a[0]) / n) * 2; q.line(c[0] - u, c[1] + v, c[0] + u, c[1] - v, lit(dim, k)) } q.line(at[0][0] - 1, at[0][1] - 2, at[1][0] - 1, at[1][1] - 2, lit(WHITE, k)); q.ellipse(at[1][0], at[1][1], 3, 3, lit(steel, k)); q.ellipse(at[1][0], at[1][1], 1.4, 1.4, gold); q.ellipse(at[2][0], at[2][1], 3, 2.8, lit(skin, k)); bar(q, [at[2][0] + (at[1][0] - at[2][0]) * 0.3, at[2][1] + (at[1][1] - at[2][1]) * 0.3], [at[2][0] + (at[1][0] - at[2][0]) * 0.45, at[2][1] + (at[1][1] - at[2][1]) * 0.45], 7, gold) })
    const hilt = (q: Pixels, [u, v]: Pt, a: number, b: number) => { bar(q, [u - a * 6, v - b * 6], [u + a * 3, v + b * 3], 2.6, umber); q.ellipse(u - a * 6, v - b * 6, 1.8, 1.8, gold); bar(q, [u + b * 6 + a * 3, v - a * 6 + b * 3], [u - b * 6 + a * 3, v + a * 6 + b * 3], 2.6, gold) }
    const bright = (at: Pt, to: Pt) => before(p, q => { const n = Math.hypot(to[0] - at[0], to[1] - at[1]), a = (to[0] - at[0]) / n, b = (to[1] - at[1]) / n, t: Pt = [to[0] - a * 7, to[1] - b * 7]; bar(q, at, t, 5, ember, 6); bar(q, t, to, 6, ember, 0.6); bar(q, at, t, 2.8, sun, 3.4); bar(q, t, to, 3.4, sun, 0.6); q.line(at[0], at[1], to[0] - a * 3, to[1] - b * 3, WHITE); hilt(q, at, a, b) })
    const wavy = (at: Pt, to: Pt) => before(p, q => { const n = Math.hypot(to[0] - at[0], to[1] - at[1]), a = (to[0] - at[0]) / n, b = (to[1] - at[1]) / n; for (let j = 0; j <= n; j += 0.5) { const k = Math.sin(j * 0.42) * 1.8, r = (j < n - 7 ? 2.5 : ((n - j) / 7) * 2.5) + 0.4; for (let v = -r; v <= r; v += 0.5) q.set(at[0] + a * j - b * (v + k), at[1] + b * j + a * (v + k), v < -r + 1 ? hex('#a08494') : v > r - 1 ? umber : hex('#5c4450')) } hilt(q, at, a, b) })
    const greave = (hip: Pt, knee: Pt, toe: Pt, k = 1) => before(p, q => { limb(q, [hip, knee], 8.4, plate(hip[0], (hip[1] + knee[1]) / 2, 5, 10, k), 7.4); limb(q, [knee, toe], 7, plate(knee[0], (knee[1] + toe[1]) / 2, 5, 14, k), 4); q.ellipse(knee[0], knee[1], 4, 3.6, lit(steel, k)); q.ellipse(knee[0], knee[1], 1.8, 1.8, gold); q.line(knee[0] - 1, knee[1] + 5, toe[0] - 1, toe[1] - 2, lit(WHITE, k)); for (const t of [0.4, 0.7]) q.rect(hip[0] + (knee[0] - hip[0]) * t - 3, hip[1] + (knee[1] - hip[1]) * t, 7, 1, lit(dim, k)); q.poly([[toe[0] - 2, toe[1] - 2], [toe[0] + 2, toe[1] - 2], [toe[0] + (side ? 6 : 2), toe[1] + 3], [toe[0] - 3, toe[1] + 3]], lit(dim, k)) })
    const silk = (x0: number, k = 1): Fill => (u, v) => { const g = Math.sin(Math.atan2(u - x0, Math.max(4, v - 46)) * 14 + w * 0.3); return lit(g > 0.5 ? hex('#fff0c4') : g < -0.5 ? fold : cloth, k) }
    const pauldron = (u: number, y: number, o: number, k = 1) => before(p, q => { q.ellipse(u + o * 2, y, 6.6, 5, plate(u + o * 2, y, 7, 5, k)); q.poly([[u - o * 4, y + 1], [u + o * 9, y + 1], [u + o * 7, y + 5], [u - o * 2, y + 4]], lit(dim, k)); rope(q, [[u - o * 4, y + 2], [u + o * 3, y + 3.5], [u + o * 9, y + 1]], 1.6, 1.6, gold) })
    // Hair in thick locks that all go the same way on the wind.
    const locks = (u: number, v: number, o: number, l: number) => before(p, q => { for (let i = 0; i < 9; i++) { const a = -0.55 + i * 0.16, k = l * (0.75 + chance(i + 11) * 0.3), sway = Math.sin(step * 1.57 + i) * 1.6; rope(q, [[u, v + i * 1.3 - 4], [u + o * k * 0.35, v + a * k * 0.3 - 2 + i], [u + o * k * 0.7, v + a * k * 0.55 + 3 + sway * 0.5], [u + o * k, v + a * k * 0.8 + sway]], 6.5, 1, [red, flame, wine, red, hex('#ff8a3a')][i % 5]) } })
    const hy = 31
    const helm = (q: Pixels, u: number) => { q.poly(curve([[u - 9, hy + 1], [u - 9, hy - 5], [u - 4, hy - 10], [u + 4, hy - 10], [u + 9, hy - 5], [u + 9, hy + 1]], 4), plate(u, hy - 4, 10, 8)) }
    const crown = (q: Pixels, at: Pt[], tall: number[]) => at.forEach(([u, v], i) => { bar(q, [u, v + 1], [u, v - tall[i]], 3.6, gold, 0.7); q.set(u, v - tall[i] * 0.4, sun) })
    if (side) {
      wing([[66, 47], [64, 32 - up], [57, 18 - up], [46, 11 - up]], [[32, 7 - up * 0.3], [24, 15 - up], [25, 31 - up], [33, 47], [54, 60]], 0.78)
      bright([95, 45 - w * 0.5], [113, 11 - w * 0.5]); arm([[73, 47], [84, 54], [95, 46 - w * 0.5]], 0.85)
      greave([70, 64], [83 + s, 72], [79 + s, 90], 0.82)
      before(p, q => q.poly(curve([[62, 58], [75, 59], [77, 72], [66, 88], [46, 102 + w], [52, 86], [56, 72]], 6), silk(69, 0.8)))
      greave([68, 64], [70 - s, 80], [64 - s * 2, 99])
      before(p, q => q.poly(curve([[61, 58], [73, 59], [70, 70], [60, 84], [48, 94], [32, 98 - w], [42, 86], [51, 74]], 6), silk(68)))
      before(p, q => { q.poly(curve([[63, 42], [74, 42], [79, 49], [75, 56], [75, 62], [61, 62], [64, 54], [60, 47]], 5), plate(69, 51, 11, 11)); q.rect(61, 58, 14, 3, dark); q.rect(71, 58, 3, 3, gold); for (const [a, b] of [[4, -3], [5, 0], [4, 3], [0, 4], [0, -4]]) q.line(75, 49, 75 + a * 0.8 - 1, 49 + b, gold); q.ellipse(75, 49, 1.6, 1.6, sun) })
      wing([[64, 47], [53, 31 - up], [40, 19 - up], [26, 13 - up]], [[7, 8 - up * 1.3], [4, 24 - up], [8, 41 - up], [19, 55 - up * 0.5], [52, 64]])
      locks(67, hy - 1, -1, 31)
      before(p, q => { q.rect(69, 37, 6, 7, shade); q.ellipse(74, hy, 7.4, 8.4, skin); q.poly([[78, hy - 1], [83, hy + 3], [80, hy + 4], [79, hy + 8], [74, hy + 9.5], [69, hy + 7]], skin); q.rect(77, hy, 3, 1, wine); q.rect(78, hy + 1, 2, 2, hex('#5a2a1c')); q.rect(78, hy + 6, 3, 1, hex('#a8403a')) })
      before(p, q => { helm(q, 73); q.poly([[66, hy - 2], [73, hy - 2], [74, hy + 6], [70, hy + 8], [66, hy + 3]], steel); q.line(73, hy - 1, 74, hy + 5, gold); q.rect(65, hy - 3, 18, 2, gold); crown(q, [[80, hy - 5], [75, hy - 9]], [6, 7]); q.poly([[68, hy - 8], [74, hy - 18], [79, hy - 20], [78, hy - 9]], round(74, hy - 14, 6, 8, WHITE, steel, dim)); rope(q, [[67, hy - 9], [74, hy - 18], [79, hy - 20]], 1.8, 1.2, gold); q.line(79, hy - 20, 78, hy - 10, gold) })
      arm([[66, 49], [63, 61], [56, 70 + w * 0.5]]); wavy([56, 70 + w * 0.5], [22, 79 + w]); before(p, q => q.ellipse(56, 70 + w * 0.5, 3, 2.8, skin)); pauldron(66, 47, -1); return
    }
    const wings = () => { for (const u of [1, -1]) wing([M(u * 6, 47), M(u * 17, 31 - up), M(u * 31, 18 - up), M(u * 46, 12 - up)], [M(u * 65, 9 - up * 1.4), M(u * 64, 26 - up * 1.2), M(u * 56, 43 - up), M(u * 41, 57 - up * 0.5), M(u * 10, 64)], u > 0 ? 0.94 : 1) }
    const right = () => { const h = M(27, 51 - w * 0.5); bright(h, M(47, 20 - w * 0.5)); arm([M(10, 49), M(18, 58), h]); pauldron(x + e * 10, 47, e) }
    const left = () => { const h = M(-25, 69 + w * 0.5); arm([M(-10, 49), M(-18, 59), h]); wavy(h, M(-57, 65 + w)); before(p, q => q.ellipse(h[0], h[1], 3, 2.8, skin)); pauldron(x - e * 10, 47, -e) }
    if (!back) wings()
    if (back) left()
    before(p, q => q.poly(curve([M(-7, 60), M(8, 60), M(17, 74), M(22, 92 - w), M(10, 86), M(0, 94), M(-12, 88), M(-22, 96 + w), M(-15, 74)], 6), silk(x, 0.72)))
    greave(M(4, 66), M(6 - s, 81), M(5 - s * 2, 99), 0.9)
    if (!back) before(p, q => q.poly(curve([M(6, 60), M(12, 70), M(16, 84 - w), M(9, 90), M(6, 76), M(1, 66)], 6), silk(x)))
    greave(M(-4, 66), M(-9 - s, 78), M(-6 - s, 95))
    before(p, q => q.poly(curve(back ? [M(9, 60), M(-9, 60), M(-15, 74), M(-19, 90 + w), M(-8, 84), M(0, 92 + w), M(8, 84), M(18, 90 - w), M(14, 74)] : [M(4, 60), M(-8, 60), M(-15, 72), M(-24, 88 + w), M(-29, 99 + w), M(-16, 92), M(-11, 80), M(-4, 72)], 6), silk(x)))
    before(p, q => {
      q.poly(curve([[x - 10, 43], [x + 10, 43], [x + 11, 50], [x + 7, 57], [x + 8, 63], [x, 65], [x - 8, 63], [x - 7, 57], [x - 11, 50]], 4), plate(x, 51, 13, 13)); q.rect(x - 7, 59, 15, 3, dark); for (const v of [56, 58]) q.rect(x - 6, v, 13, 1, dim); if (back) { q.rect(x, 45, 1, 13, dim); return }
      for (let i = 0; i < 8; i++) { const a = (i * Math.PI) / 4 + 0.2, r = i % 2 ? 4 : 6.4; q.line(x, 50, x + Math.cos(a) * r, 50 + Math.sin(a) * r * 0.8, gold) } q.ellipse(x + 0.5, 50.5, 2.4, 2.2, sun); q.rect(x - 1, 59, 3, 3, gold)
    })
    if (back) { wings(); right() }
    locks(x - e * 5, hy, -e, 33); if (!back) before(p, q => { for (let i = 0; i < 4; i++) rope(q, [[x + 7, hy - 2 + i * 2], [x + 12, hy + 3 + i * 2], [x + 13 - i, hy + 11 + i], [x + 16 - i * 2, hy + 15 + i * 2 + w * 0.5]], 4.4, 1, [red, flame, wine, red][i]) }); if (!back) { right(); left() }
    if (back) { before(p, q => { q.rect(x - 3, hy + 6, 6, 6, wine); helm(q, x); q.rect(x - 9, hy - 3, 18, 2, gold); crown(q, [[x - 7, hy - 5], [x + 7, hy - 5]], [6, 6]); q.poly([[x - 6, hy - 4], [x - 3, hy - 13], [x + 0.5, hy - 21], [x + 4, hy - 13], [x + 7, hy - 4]], gold); q.poly([[x - 4, hy - 4], [x - 2, hy - 12], [x + 0.5, hy - 18], [x + 3, hy - 12], [x + 5, hy - 4]], (u: number) => (u < x ? steel : dim)) }); before(p, q => { for (let i = 0; i < 6; i++) rope(q, [[x - 7 + i * 2.8, hy + 1], [x - 7 + i * 2.6 + 1, hy + 9], [x + 3 + i * 3, hy + 17 + Math.sin(step * 1.57 + i)]], 5, 1.2, [red, flame, wine][i % 3]) }); return }
    before(p, q => {
      q.rect(x - 3, hy + 6, 6, 7, shade); q.ellipse(x, hy, 8.4, 8.6, skin); q.poly([[x - 7, hy + 4], [x + 7, hy + 4], [x + 2.5, hy + 11], [x - 2.5, hy + 11]], skin); q.rect(x + 5, hy, 3, 6, shade)
      for (const l of [x - 5, x + 2]) { q.rect(l, hy, 4, 1, wine); q.rect(l, hy + 2, 3, 2, WHITE); q.rect(l + 1, hy + 2, 2, 2, hex('#6a3018')) } q.rect(x - 1, hy + 5, 2, 1, shade); q.rect(x - 2, hy + 8, 4, 1, hex('#a8403a'))
    })
    before(p, q => { helm(q, x); for (const u of [-1, 1]) q.poly([[x + u * 9, hy - 2], [x + u * 6.5, hy - 2], [x + u * 6, hy + 4], [x + u * 7, hy + 8], [x + u * 9.5, hy + 4]], u < 0 ? steel : dim); q.poly([[x - 8, hy - 2], [x + 8, hy - 2], [x + 3, hy], [x, hy + 2], [x - 3, hy]], steel); q.rect(x - 9, hy - 4, 18, 2, gold); crown(q, [[x - 7, hy - 5], [x + 7, hy - 5]], [7, 7]); q.poly([[x - 6, hy - 4], [x - 3, hy - 13], [x + 0.5, hy - 21], [x + 4, hy - 13], [x + 7, hy - 4]], gold); q.poly([[x - 4, hy - 4], [x - 2, hy - 12], [x + 0.5, hy - 18], [x + 3, hy - 12], [x + 5, hy - 4]], (u: number) => (u < x ? WHITE : u < x + 1 ? dim : steel)); q.rect(x - 1, hy - 4, 2, 3, red) })
  }, spark(p, view, step) { const x = view === 'side' ? 72 : 69; for (let i = 0; i < 14; i++) { const u = chance(i) * 116 - 58, v = (chance(i + 40) * 90 + step * 23) % 92; p.set(x + u, 99 - v, i % 3 ? hex('#ffb04a') : hex('#ffe9a0'), 220) } } },

  /** The elf who speaks for the Conclave: long ears, ash-blonde hair, a stern kind look, a teal bodice with a tree on it under a wide pale collar, dark green sleeves and a great skirt with pale ribbons, green scarves on the wind, a staff that branches at the top like a tree, and autumn leaves about her. */
  emmara: { w: 108, h: 92, body: 50, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, x = 54, M = (u: number, y: number): Pt => [x + e * u, y], s = legs(step), d = sink(step), w = [0, 1.8, 0, -1.8][step % 4], foot = 88
    const green = hex('#1f5c4c'), deep = hex('#123a36'), leaf = hex('#2a7a5e'), teal = hex('#5fa898'), mint = hex('#b4ded0'), pale = hex('#e2f2e8'), scarf = hex('#22a05a'), lime = hex('#4cc87c'), skin = hex('#f2c8a4'), shade = hex('#cc9270'), pink = hex('#e8946c'), hair = hex('#c8b088'), glow = hex('#ece0b8'), dull = hex('#8c7454'), boot = hex('#2e2428'), staff = hex('#2c5a3c'), knot = hex('#6fa070')
    const ribbon = (at: Pt[], wide: number, a: RGB, b: RGB) => before(p, q => { const c = curve(at.map(([u, v], i): Pt => [u, v + Math.sin(step * 1.57 + i * 1.3) * i * 0.7])); c.forEach(([u, v], i) => { const t = i / c.length, r = wide * (1 - t * 0.55), turn = Math.sin(t * 9); q.rect(u - 1, v - r / 2, 2, Math.max(1, r), turn > 0 ? a : b) }) })
    const skirt = (at: Pt[], x0: number, k = 1) => before(p, q => q.poly(curve(at, 6), (u, v) => { const g = Math.sin(Math.atan2(u - x0, Math.max(5, v - 42)) * 15 + w * 0.25); return lit(g > 0.62 ? leaf : g < -0.35 ? deep : green, k) }))
    const shoe = (u: number, lift: number, k = 1) => before(p, q => { q.rect(u - 3, foot - 6 - lift, 6, 5, lit(boot, k)); q.rect(u - 3, foot - 2 - lift, side ? 9 : 6, 3, lit(boot, k * 1.15)) })
    // Its head is a fan of boughs with the sky between them.
    const rod = (u: number) => before(p, q => {
      bar(q, [u, 26], [u, foot - 1], 2.6, staff); q.line(u - 1, 27, u - 1, foot - 3, knot); for (const v of [32, 44, 70]) q.rect(u - 2, v, 4, 2, knot)
      for (let i = -3; i <= 3; i++) { const a = i * 0.47, t: Pt = [u + Math.sin(a) * 15, 23 - Math.cos(a) * 15], m: Pt = [u + Math.sin(a * 0.8) * 7, 24 - Math.cos(a * 0.8) * 7]; q.line(u, 26, m[0], m[1], staff); q.line(m[0], m[1], t[0], t[1], staff); q.ellipse(t[0], t[1], 2.2, 2.2, i % 2 ? knot : staff); q.set(t[0], t[1] - 1, mint) } rope(q, [[u - 7, 23], [u, 28], [u + 7, 23]], 2, 2, knot)
    })
    const sleeve = (at: Pt[], k = 1) => before(p, q => { limb(q, [at[1], at[2]], 5, lit(boot, k), 4.4); for (const t of [0.35, 0.6, 0.85]) q.rect(at[1][0] + (at[2][0] - at[1][0]) * t - 2, at[1][1] + (at[2][1] - at[1][1]) * t, 4, 1, lit(hex('#6a5456'), k)); limb(q, [at[0], at[1]], 8.6, (u, v) => lit((Math.round(u * 1.2 + v * 0.5) + 200) % 5 < 2 ? deep : green, k), 8); q.ellipse(at[2][0], at[2][1], 2.8, 2.8, lit(skin, k)) })
    const tree = (q: Pixels, u: number, k = 1) => { q.line(u, 52 + d, u, 62 + d, mint); for (const o of [-1, 1]) { q.line(u, 57 + d, u + o * 3 * k, 53 + d, mint); q.line(u, 54 + d, u + o * 2 * k, 50 + d, mint); q.line(u, 61 + d, u + o * 2 * k, 64 + d, mint) } q.line(u, 52 + d, u, 49 + d, mint) }
    const ear = (q: Pixels, u: number, v: number, o: number) => { q.poly([[u, v - 2], [u + o * 11, v - 7], [u + o * 4, v + 3], [u, v + 3]], skin); q.poly([[u + o * 1, v], [u + o * 8, v - 5], [u + o * 3, v + 2]], pink) }
    const hy = 31 + d
    if (side) {
      ribbon([[50, 47], [38, 42], [28, 48], [18, 40], [6, 44]], 6, scarf, lime); ribbon([[50, 50], [40, 52], [30, 56], [20, 52], [12, 56]], 3.4, mint, pale)
      sleeve([[57, 50 + d], [62, 58 + d], [66 - s, 67 + d]], 0.78)
      shoe(50 + s * 5, s > 0 ? 0 : 1, 0.8); shoe(55 - s * 5, s < 0 ? 0 : 1)
      skirt([[49, 62 + d], [60, 62 + d], [65, 74], [67 + w * 0.5, 85], [56, 84], [46, 87], [32 - w * 0.5, 86], [39, 76]], 54)
      ribbon([[52, 64 + d], [45, 71], [41, 79], [31, 82]], 2.6, mint, teal); ribbon([[57, 64 + d], [56, 73], [51, 81], [44, 84]], 2.2, teal, mint)
      before(p, q => { q.poly(curve([[49, 46 + d], [59, 46 + d], [63, 52 + d], [60, 58 + d], [61, 64 + d], [49, 64 + d], [51, 57 + d]], 5), round(56, 54, 8, 11, mint, teal, leaf)); tree(q, 58, 0.7) })
      before(p, q => q.poly([[46, 47 + d], [48, 43 + d], [60, 43 + d], [64, 47 + d], [58, 50 + d], [51, 50 + d]], (_, v) => (v > 47 + d ? mint : pale)))
      before(p, q => { q.poly(curve([[53, hy - 11], [45, hy - 5], [42, hy + 6], [40, hy + 17], [44, hy + 23 + w * 0.5], [50, hy + 18], [54, hy + 8]], 5), (u, v) => (Math.sin(u * 1.3 - v * 0.2) > 0.3 ? glow : Math.sin(u * 1.3 - v * 0.2) < -0.7 ? dull : hair)) })
      before(p, q => { q.rect(53, hy + 6, 5, 7, shade); q.ellipse(57, hy, 8, 9, skin); q.poly([[62, hy - 1], [67, hy + 3], [64, hy + 4], [63, hy + 8], [57, hy + 10], [52, hy + 7]], skin); q.rect(61, hy - 2, 4, 1, dull); q.rect(62, hy, 2, 3, hex('#2c7a50')); q.rect(62, hy + 6, 3, 1, hex('#b8645a')) })
      before(p, q => { q.poly(curve([[65, hy - 5], [60, hy - 11], [52, hy - 11], [46, hy - 5], [45, hy + 4], [50, hy + 7], [53, hy], [57, hy - 4]], 4), (u, v) => (Math.sin(u * 0.5 + v) > 0.2 ? glow : hair)); bar(q, [49, hy - 8], [51, hy + 1], 2, dull) })
      before(p, q => ear(q, 54, hy + 1, -1))
      rod(78 + s); sleeve([[53, 51 + d], [61, 61 + d], [77 + s, 57 + d]]); return
    }
    const rodArm = () => { rod(x - e * 25); sleeve([M(-10, 51 + d), M(-18, 59 + d), M(-24, 54 + d)]) }, free = () => sleeve([M(10, 51 + d), M(17, 59 + d), M(20, 69 + d - s)], 0.92)
    const scarves = () => { ribbon([M(8, 50), M(20, 52), M(31, 44), M(35, 32), M(47, 33)], 6, scarf, lime); ribbon([M(8, 47), M(20, 42), M(28, 35), M(36, 25)], 3.4, pale, mint); ribbon([M(-8, 48), M(-16, 43), M(-24, 40)], 5, lime, scarf) }
    if (!back) scarves(); else { rodArm(); free() }
    shoe(x - 7, s > 0 ? 2 : 0); shoe(x + 7, s < 0 ? 2 : 0)
    skirt([M(-8, 61 + d), M(8, 61 + d), M(16, 72), M(25 + w * 0.5, 85), M(12, 84), M(1, 87), M(-10, 84), M(-19 + w * 0.5, 86), M(-14, 73)], x)
    for (const [a, b, c, f] of [[-5, -9, -13, 82], [1, 3, 9, 83], [6, 15, 26, 76]]) ribbon([M(a, 64 + d), M(b, 71), M((b + c) / 2, 77), M(c, f)], 2.6, mint, teal)
    before(p, q => { q.poly(curve([[x - 9, 46 + d], [x + 9, 46 + d], [x + 10, 52 + d], [x + 6, 59 + d], [x + 7, 64 + d], [x, 68 + d], [x - 7, 64 + d], [x - 6, 59 + d], [x - 10, 52 + d]], 4), round(x, 55, 12, 13, mint, teal, leaf)); if (back) for (let v = 50; v < 65; v += 3) { q.line(x - 2, v + d, x + 2, v + 2 + d, deep); q.line(x + 2, v + d, x - 2, v + 2 + d, deep) } else { q.rect(x - 2, 46 + d, 5, 3, skin); tree(q, x, 1.4) } })
    for (const u of [-1, 1]) before(p, q => { q.poly([[x + u * 3, 44 + d], [x + u * 13, 43 + d], [x + u * 16, 48 + d], [x + u * 9, 51 + d], [x + u * 4, 48 + d]], u < 0 ? pale : mint); q.line(x + u * 15, 47 + d, x + u * 9, 50 + d, teal) })
    if (back) { scarves(); before(p, q => { ear(q, x - 8, hy + 1, -1); ear(q, x + 8, hy + 1, 1); q.poly(curve([[x, hy - 11], [x + 9, hy - 6], [x + 10, hy + 6], [x + 8, hy + 20], [x + 2 + w * 0.5, hy + 25], [x - 7, hy + 20], [x - 10, hy + 6], [x - 9, hy - 6], [x, hy - 11]], 4), (u, v) => { const g = Math.sin(u * 1.2 + Math.sin(v * 0.3)); return g > 0.35 ? glow : g < -0.75 ? dull : hair }); rope(q, [[x - 8, hy - 2], [x, hy + 3], [x + 8, hy - 2]], 2.4, 2.4, dull) }); return }
    rodArm(); free()
    before(p, q => { for (const u of [-1, 1]) rope(q, [[x + u * 7, hy - 4], [x + u * 9, hy + 6], [x + u * 8, hy + 14], [x + u * 5, hy + 20 + u * w * 0.4]], 5.4, 2, (_: number, i: number) => (i % 9 < 3 ? glow : i % 9 < 6 ? hair : dull), true) })
    before(p, q => {
      ear(q, x - 7, hy + 1, -1); ear(q, x + 7, hy + 1, 1); q.rect(x - 2, hy + 7, 5, 7, shade); q.ellipse(x, hy, 8.4, 9, skin); q.poly([[x - 7, hy + 4], [x + 7, hy + 4], [x + 2.5, hy + 11], [x - 2.5, hy + 11]], skin); q.rect(x + 6, hy + 1, 2, 4, shade)
      q.poly([[x - 9, hy + 2], [x - 9, hy - 6], [x - 4, hy - 11], [x + 4, hy - 11], [x + 9, hy - 6], [x + 9, hy + 2], [x + 7, hy - 3], [x + 1, hy - 7], [x - 1, hy - 7], [x - 7, hy - 3]], (u, v) => (Math.sin(Math.abs(u - x) * 1.1 + v * 0.5) > 0.2 ? glow : hair)); q.rect(x, hy - 11, 1, 4, dull)
      for (const l of [x - 6, x + 2]) { q.rect(l, hy - 1, 4, 1, dull); q.rect(l, hy + 1, 4, 2, WHITE); q.rect(l + 1, hy + 1, 2, 2, hex('#2c7a50')); q.rect(l, hy, 4, 1, hex('#6a5040')) } q.rect(x - 1, hy + 5, 2, 1, shade); q.rect(x - 2, hy + 8, 4, 1, hex('#b8645a'))
    })
  }, spark(p, _view, step) {
    const c = [hex('#f08a2c'), hex('#d8501e'), hex('#f6b43c')]
    for (let i = 0; i < 9; i++) { const u = 8 + ((chance(i) * 92 + step * 3) % 92), v = 12 + ((chance(i + 30) * 70 + step * 17.5) % 70), f = c[i % 3], turn = (i + step) % 2; if (Math.abs(u - 54) < 17 && v < 58) continue; p.rect(u, v, turn ? 3 : 2, turn ? 2 : 3, f); p.set(u + (turn ? 3 : 2), v - 1, f); p.set(u - 1, v + 2, lit(f, 0.6)) }
  } },

  /** A rider over the roofs by night: a black hood with nothing in it but a cold blue gleam, a cloak all in rags, bone-white arms, on a great purple serpent of a beast with leather wings, whose long neck hangs down and ends in a bare skull with chattering teeth. */
  thiefOfSanity: { w: 136, h: 104, body: 43, flies: true, glow: 0.06, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', x = 68, up = [0, 6, 2, -6][step % 4], w = [0, 1.8, 0, -1.8][step % 4], jaw = step % 2 ? 3 : 0
    const hide = hex('#5a3a56'), plum = hex('#3c2440'), mauve = hex('#8a6080'), night = hex('#2a1a32'), black = hex('#191a24'), cloak = hex('#2b2e3c'), edge = hex('#4c5468'), arm = hex('#c4dcea'), dim = hex('#7f9fb8'), bone = hex('#e6dcb4'), old = hex('#b09c6c'), pit = hex('#2c1c1c'), blue = hex('#4ab4f0')
    const skin = (k = 1): Fill => (u, v) => { const g = Math.sin(u * 0.55 + Math.sin(v * 0.5) * 1.4) + Math.sin(v * 0.7 + u * 0.2) * 0.6; return lit(g > 1 ? mauve : g < -0.7 ? plum : hide, k) }
    const wing = (root: Pt, wrist: Pt, tips: Pt[], heel: Pt, k = 1) => before(p, q => { bat(q, root, wrist, tips, heel, (r, g) => lit(r > 0.92 ? mauve : (g + 40) % 2 ? plum : night, k), lit(hide, k)); rope(q, [root, [(root[0] + wrist[0]) / 2, (root[1] + wrist[1]) / 2 + 2], wrist, [(wrist[0] * 2 + tips[0][0]) / 3, (wrist[1] * 2 + tips[0][1]) / 3 - 1]], 10, 3.4, skin(k)); rope(q, [[root[0], root[1] - 4], [(root[0] + wrist[0]) / 2, (root[1] + wrist[1]) / 2 - 1.6], [wrist[0], wrist[1] - 2]], 1.4, 1, lit(mauve, k)) })
    const limbs = (at: Pt[], way: number, k = 1) => before(p, q => { limb(q, at, 4.8, lit(arm, k), 3.2); for (let i = 0; i < 2; i++) q.line(at[i][0] + 1, at[i][1] + 1, at[i + 1][0] + 1, at[i + 1][1] + 1, lit(dim, k)); claw(q, at[2], way, lit(arm, k), 7, lit(dim, 0.7), 0.36) })
    // The cloak streams up and back like a torn flag, every strip bowed by the wind: points and the rents between them by turns.
    const rags = (pts: Pt[], x0: number, y0: number, bow: number) => before(p, q => {
      const rim: Pt[] = []
      pts.forEach((a, i) => { const b = pts[(i + 1) % pts.length], sway = (k: number): number => (k % 2 ? Math.sin(step * 1.57 + k) * 1.8 : 0), t = Math.hypot(b[0] - a[0], b[1] - a[1]) || 1, a1: Pt = [a[0], a[1] + sway(i)], b1: Pt = [b[0], b[1] + sway(i + 1)]; for (let k = 0; k < 6; k++) { const g = k / 6, h = Math.sin(g * Math.PI) * bow; rim.push([a1[0] + (b1[0] - a1[0]) * g - ((b[1] - a[1]) / t) * h * (i % 2 ? -1 : 1), a1[1] + (b1[1] - a1[1]) * g + ((b[0] - a[0]) / t) * h * (i % 2 ? -1 : 1)]) } })
      q.poly(rim, (u, v) => { const l = Math.hypot(u - x0, v - y0), g = Math.sin(Math.atan2(v - y0, u - x0) * 11 + Math.sin(l * 0.13) * 1.3); return g > 0.82 ? edge : g > 0.1 ? cloak : black })
    })
    if (side) {
      wing([70, 52], [76, 22 - up], [[58, 4 - up * 0.3], [42, 10 - up], [36, 26 - up]], [56, 54], 0.74)
      before(p, q => { rope(q, [[7, 64 + w * 2], [20, 72 + w], [36, 66], [52, 58], [70, 56], [86, 53], [98, 62], [101, 78 + w * 0.5]], 2.5, 15, skin()); for (let i = 0; i < 9; i++) q.line(91 + i * 0.6, 54 + i * 2.6, 97 + i * 0.9, 52 + i * 2.4, plum) })
      limbs([[74, 41], [88, 47], [98, 55 + w * 0.5]], 0.9, 0.78)
      const u = 102, v = 87 + w * 0.5
      before(p, q => { q.poly([[u - 6, v + 4], [u + 4, v + 6], [u + 11, v + 8 + jaw], [u + 8, v + 13 + jaw], [u - 1, v + 12 + jaw], [u - 7, v + 8]], old); for (const a of [2, 5, 8]) q.rect(u + a, v + 6 + jaw, 2, 2, bone) })
      before(p, q => { q.ellipse(u - 1, v - 1, 10, 9, round(u - 1, v - 1, 10, 9, lit(bone, 1.25), bone, old)); q.poly([[u + 2, v - 8], [u + 10, v - 4], [u + 14, v + 2], [u + 13, v + 6], [u, v + 7]], bone); q.ellipse(u + 3, v - 0.5, 3.6, 3.4, pit); q.poly([[u + 11, v - 1], [u + 13, v + 1], [u + 11, v + 2]], pit); for (const a of [1, 4, 7, 10]) { q.rect(u + a, v + 5, 2, 3, WHITE); q.rect(u + a + 2, v + 5, 1, 3, pit) } q.line(u - 6, v - 6, u - 3, v - 3, old); q.line(u - 3, v - 3, u - 5, v - 1, old) })
      wing([68, 55], [50, 24 - up], [[14, 17 - up * 1.4], [7, 36 - up * 1.1], [14, 54 - up * 0.6], [30, 66]], [60, 62])
      rags([[80, 30], [39, 7], [54, 20], [24, 15], [43, 29], [14, 30], [37, 38], [12, 46], [38, 47], [22, 60], [45, 55], [38, 72], [58, 60], [60, 70], [84, 52], [86, 40]], 78, 40, 2)
      before(p, q => { q.poly(curve([[70, 50], [70, 38], [84, 38], [88, 48], [80, 58], [70, 58], [70, 50]], 5), round(78, 48, 10, 12, edge, cloak, black)) })
      before(p, q => { q.poly(curve([[72, 45], [70, 35], [67, 27], [60, 20 + w * 0.5], [72, 18], [84, 19], [93, 26], [93, 33], [90, 42], [82, 48]], 5), round(79, 32, 14, 14, edge, cloak, black)); q.poly(curve([[86, 23], [93, 27], [92, 34], [89, 42], [84, 43], [82, 34], [86, 23]], 4), hex('#0c0c14')); q.poly([[88, 28], [91, 31], [90, 37], [88, 35]], blue); q.rect(89, 31, 1, 2, WHITE) })
      limbs([[74, 46], [80, 57], [93, 59 + w * 0.5]], 0.35); return
    }
    const wings = () => { for (const u of [1, -1]) wing([x + u * 6, 58], [x + u * 33, 32 - up], [[x + u * 62, 26 - up * 1.5], [x + u * 63, 47 - up * 1.2], [x + u * 51, 64 - up * 0.7], [x + u * 34, 73]], [x + u * 9, 70], u > 0 ? 0.92 : 1) }
    const e = back ? -1 : 1, ragged = () => rags(([[12, 62], [17, 46], [15, 36], [29, 27], [16, 25], [22, 9], [8, 19], [5, 4], [-3, 17], [-16, 3], [-13, 19], [-33, 9], [-20, 27], [-42, 27], [-22, 38], [-33, 46], [-15, 50], [-12, 62]] as Pt[]).map(([u, v]): Pt => [x + e * u, v]), x, 42, back ? -2 : 2)
    if (back) {
      const u = x + w * 0.5
      wings(); before(p, q => { q.ellipse(x, 62, 13, 11, skin()); rope(q, [[x, 64], [x + 2, 74], [u - 3, 84], [u + 4 + w, 93], [u + 12 + w * 2, 99]], 15, 2.4, skin()); for (let i = 0; i < 7; i++) bar(q, [x + Math.sin(i) * 0.6, 68 + i * 3], [x + 1, 72 + i * 3], 3.4, mauve, 0.8) })
      for (const o of [-1, 1]) limbs([[x + o * 10, 42], [x + o * 19, 50], [x + o * 14, 61 + w * 0.5]], o > 0 ? 1.3 : 0.7)
      ragged(); before(p, q => { q.poly(curve([[x - 10, 42], [x - 11, 30], [x - 6, 21], [x + 1, 17], [x + 8, 22], [x + 11, 31], [x + 10, 42], [x, 47], [x - 10, 42]], 5), round(x, 32, 12, 15, edge, cloak, black)); for (const o of [-4, 1, 5]) q.line(x + o, 24, x + o * 1.4, 42, black) }); before(p, q => { for (const o of [-10, -5, 0, 5, 10]) bar(q, [x + o * 0.8, 46], [x + o * 1.3, 63 + chance(o + 20) * 7 + (o % 2 ? w : -w)], 7, o % 2 ? black : cloak, 1) }); return
    }
    ragged(); wings()
    before(p, q => { q.ellipse(x, 60, 13, 10, skin()); rope(q, [[x, 58], [x + w * 0.4, 68], [x + w * 0.8, 82]], 18, 14, skin()); for (let i = 0; i < 6; i++) q.line(x - 7 + w * 0.5, 62 + i * 3, x + 6 + w * 0.5, 63 + i * 3, i % 2 ? plum : mauve) })
    before(p, q => q.poly([[x - 11, 40], [x + 11, 40], [x + 13, 54], [x + 8, 60], [x + 4, 55], [x, 61], [x - 4, 55], [x - 9, 60], [x - 13, 54]], (u, v) => (Math.sin(u * 0.9 + v * 0.1) > 0.5 ? edge : Math.sin(u * 0.9 + v * 0.1) > -0.3 ? cloak : black)))
    for (const o of [-1, 1]) limbs([[x + o * 11, 44], [x + o * 20, 54], [x + o * 8, 63 + w * 0.5 * o]], o > 0 ? 1.3 : 0.7)
    before(p, q => { q.poly(curve([[x - 9, 44], [x - 11, 33], [x - 8, 23], [x - 3, 15], [x + 2, 16], [x + 8, 23], [x + 11, 33], [x + 9, 44], [x, 49], [x - 9, 44]], 5), round(x, 32, 12, 15, edge, cloak, black)); q.ellipse(x, 35, 7.4, 9.6, hex('#0c0c14')); q.poly([[x - 5, 29], [x - 2, 27], [x - 3, 33], [x - 5, 38]], blue); q.rect(x - 4, 30, 1, 3, WHITE); q.rect(x + 3, 33, 2, 3, hex('#2a6a98')) })
    const u = x + w, v = 86
    before(p, q => { q.poly([[u - 8, v + 5], [u + 8, v + 5], [u + 7, v + 12 + jaw], [u + 3, v + 14 + jaw], [u - 3, v + 14 + jaw], [u - 7, v + 12 + jaw]], old); q.rect(u - 5, v + 7, 11, 2 + jaw, pit); for (const a of [-5, -2, 1, 4]) q.rect(u + a, v + 8 + jaw, 2, 2, bone) })
    before(p, q => { q.ellipse(u, v - 2, 11.5, 9.6, round(u, v - 2, 12, 10, lit(bone, 1.25), bone, old)); q.poly([[u - 9, v + 3], [u + 9, v + 3], [u + 7, v + 8], [u - 7, v + 8]], bone); for (const o of [-1, 1]) { q.ellipse(u + o * 5, v - 1, 3.8, 3.6, pit); q.ellipse(u + o * 10, v + 3, 2, 2.4, old) } q.poly([[u, v + 1], [u + 2, v + 5], [u - 2, v + 5]], pit); for (const a of [-6, -3, 0, 3]) { q.rect(u + a, v + 6, 2, 3, WHITE); q.rect(u + a + 2, v + 6, 1, 3, pit) } q.line(u + 3, v - 11, u + 1, v - 7, old); q.line(u + 1, v - 7, u + 4, v - 5, old) })
  } },
} satisfies Record<string, Beast>
