import { type Fill, hex, lit, mix, Pixels, type RGB } from '../pixels.ts'
import { type Beast, INK, legs, sink, WHITE } from './tools.ts'

type Pt = [number, number]
type Hue = RGB | ((k: number, x: number, y: number) => RGB)

/** A round limb through several points, thinning as it goes and lit from above and the left; its color may change along it. */
const tube = (p: Pixels, at: Pt[], r0: number, r1: number, f: Hue, soft = 1) => {
  const run = at.map(() => 0); for (let i = 1; i < at.length; i++) run[i] = run[i - 1] + Math.hypot(at[i][0] - at[i - 1][0], at[i][1] - at[i - 1][1])
  const all = run[at.length - 1] || 1, r = Math.max(r0, r1) + 1, xs = at.map(a => a[0]), ys = at.map(a => a[1])
  for (let y = Math.floor(Math.min(...ys) - r); y <= Math.max(...ys) + r; y++) for (let x = Math.floor(Math.min(...xs) - r); x <= Math.max(...xs) + r; x++) {
    let best = 1, tone = 0, k = 0
    for (let i = 1; i < at.length; i++) {
      const [ax, ay] = at[i - 1], ux = at[i][0] - ax, uy = at[i][1] - ay, n = ux * ux + uy * uy || 1, t = Math.max(0, Math.min(1, ((x + 0.5 - ax) * ux + (y + 0.5 - ay) * uy) / n))
      const q = (run[i - 1] + t * Math.sqrt(n)) / all, w = r0 + (r1 - r0) * q, dx = (x + 0.5 - ax - ux * t) / w, dy = (y + 0.5 - ay - uy * t) / w, d = Math.hypot(dx, dy)
      if (d < best) { best = d; tone = dx * -0.55 + dy * -0.8; k = q }
    }
    if (best < 1) { const c = typeof f === 'function' ? f(k, x, y) : f; p.set(x, y, tone > 0.42 ? lit(c, 1 + 0.26 * soft) : tone < -0.38 ? lit(c, 1 - 0.32 * soft) : c) }
  }
}
/** Points along a bend from one place to another, pulled by two more. */
const bend = (a: Pt, b: Pt, c: Pt, d: Pt, n = 10): Pt[] => Array.from({ length: n + 1 }, (_, i) => { const t = i / n, u = 1 - t, f = (k: 0 | 1) => u * u * u * a[k] + 3 * u * u * t * b[k] + 3 * u * t * t * c[k] + t * t * t * d[k]; return [f(0), f(1)] })
/** Something in front of what is painted already, with a dark edge where the two meet to tell them apart. */
const before = (p: Pixels, draw: (q: Pixels) => void) => {
  const q = new Pixels(p.w, p.h), own = new Pixels(p.w, p.h)
  draw(q); own.data.set(q.data); q.outline()
  for (let y = 0; y < q.h; y++) for (let x = 0; x < q.w; x++) if (own.solid(x, y) || (q.solid(x, y) && p.solid(x, y))) { const k = (y * q.w + x) * 4; p.set(x, y, [q.data[k], q.data[k + 1], q.data[k + 2]]) }
}
/** Five tones on a great round body. */
const hump = (f: RGB, cx: number, cy: number, rx: number, ry: number, grain = 0): Fill => {
  const c = [lit(f, 1.32), lit(f, 1.15), f, lit(f, 0.78), lit(f, 0.58)], pit = c.map(u => lit(u, 0.84))
  return (x, y) => { const t = ((x - cx) / rx) * 0.5 + ((y - cy) / ry) * 0.8, i = t < -0.62 ? 0 : t < -0.24 ? 1 : t < 0.24 ? 2 : t < 0.6 ? 3 : 4; return grain && (x * 5 + Math.floor(y / 2) * 11 + 600) % 19 < grain ? pit[i] : c[i] }
}
/** A flat-sided crystal from a base to a point, light on one half and dark on the other. */
const shard = (p: Pixels, [x, y]: Pt, [u, v]: Pt, wide: number, f: RGB) => {
  const n = Math.hypot(u - x, v - y) || 1, a = (-(v - y) / n) * wide / 2, b = ((u - x) / n) * wide / 2, flip = a + b * 0.6 > 0 ? -1 : 1
  p.poly([[x + a, y + b], [u, v], [x - a, y - b]], lit(f, 0.66)); p.poly([[x + a * flip, y + b * flip], [u, v], [x, y]], lit(f, 1.15))
}

/** Zendikar Rising. */
export const ZENDIKARRISING = {
  /** A hill of lime-green light with no neck and a blazing face, and four arms, each another mana: one flame orange and one ice blue held high, one yellow and trailing vines, and one bursting red in front of its chest. */
  omnathLocusOfCreation: { w: 102, h: 92, body: 38, glow: 0.25, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = 51, foot = 90, s = legs(step), d = sink(step), X = (u: number) => cx + e * u, Y = (v: number) => v + d
    const green = hex('#86c83e'), deep = hex('#4f9238'), lime = hex('#c0ec5a'), pale = hex('#f2ff9c'), hot = hex('#fffbe0')
    const orange = hex('#ff9a2e'), blue = hex('#58b4f0'), yellow = hex('#eef062'), red = hex('#f2521e')
    const arm = (q: Pixels, at: Pt[], to: RGB, t = 1, r0 = 7, r1 = 4.4) => tube(q, at, r0, r1, (k, x, y) => { const g = k + ((x * 3 + y * 5) % 4) * 0.03; return lit(g < 0.45 ? green : g < 0.62 ? mix(green, to, 0.45) : g < 0.85 ? to : mix(to, hot, 0.4), t) }, 0.9)
    // Three great talons round a palm, white at the heart.
    const hand = (q: Pixels, [x, y]: Pt, a: number, f: RGB, long = 11) => {
      const at = (w: number, n: number): Pt => [x + Math.cos(w) * n, y + Math.sin(w) * n]
      for (const k of [-1, 0, 1]) tube(q, [at(a + k * 1.2, 2), at(a + k * 1.05, long * 0.6), at(a + k * 0.86, long * 0.85), at(a + k * 0.5, long + (k ? 1 : 2))], 3, 0.9, g => (g > 0.3 ? hot : mix(f, hot, 0.5)), 0.5)
      q.ellipse(x, y, 4.6, 4.4, f); q.ellipse(x, y, 2.8, 2.6, mix(f, hot, 0.65))
    }
    const leg = (q: Pixels, a: number, b: number, lift: number, t: number) => {
      const f = foot - lift, c = lit(green, t); tube(q, [[a, Y(56)], [(a + b) / 2 + (side ? 3 : Math.sign(b - cx) * 3), 70 - lift * 0.6], [b, f - 5]], 10, 7, c)
      q.poly([[b - 7, f - 7], [b + 7, f - 7], [b + (side ? 12 : 9), f], [b - 9, f]], (x, y) => lit(y < f - 4 ? green : deep, x < b - 3 ? t * 1.12 : t)); q.line(b - 3, 66 - lift, b - 2, f - 8, lit(lime, t)); q.line(b + 3, 72 - lift, b + 2, f - 5, lit(deep, t))
    }
    const vines = (q: Pixels, [x, y]: Pt, dir: number) => { for (let i = 0; i < 5; i++) { const w = Math.sin(step * 1.57 + i * 1.9) * 2, u = dir * (i * 4 - 11); tube(q, bend([x, y + 2], [x + u * 0.8, y + 5], [x + u * 1.2 + w, y + 9], [x + u * 1.1 - w, y + 15 + (i % 2) * 4], 7), 1.5, 0.7, i % 2 ? lime : yellow, 0.6) } }
    const burst = (q: Pixels, [x, y]: Pt, r: number) => { const n = 11, pts: Pt[] = []; for (let i = 0; i < n * 2; i++) { const a = (i / n) * Math.PI, l = i % 2 ? r * 0.62 : r * (0.9 + 0.22 * Math.sin(i * 2.1 + step * 1.6)); pts.push([x + Math.cos(a) * l, y + Math.sin(a) * l]) } q.poly(pts, (u, v) => { const g = Math.hypot(u - x, v - y) / r; return g < 0.42 ? hex('#ffc23c') : g < 0.66 ? orange : red }) }
    const mound = (q: Pixels, pts: Pt[], fx: number, fy: number) => q.poly(pts, (x, y) => {
      const a = Math.atan2(y - fy, x - fx), g = Math.hypot(x - fx, (y - fy) * 0.85) * (1 + 0.16 * Math.sin(a * 7 + step * 1.57)), low = (x - cx) * 0.4 + (y - 36)
      if (!back && g < 9) return pale
      if (!back && g < 15) return lime
      const vein = Math.abs(((x - fx) * 1.1 + Math.sin(y * 0.28) * 3 + 200) % 13 - 6); if (!back && y > fy + 8 && vein < 0.6 && y % 17 < 11) return low > 8 ? lit(green, 1.05) : lime
      return low > 24 ? deep : low > 12 ? lit(green, 0.88) : low < -16 ? lit(green, 1.2) : green
    })
    if (side) {
      const A: Pt = [cx + 36, Y(17) + s], B: Pt = [cx + 27, Y(45) - s]
      before(p, q => { arm(q, [[cx + 6, Y(26)], [cx + 25, Y(34)], A], blue, 0.85); hand(q, A, -1.35, blue) })
      before(p, q => leg(q, cx - 1, cx - 2 - s * 9, s < 0 ? 3 : 0, 0.76)); before(p, q => leg(q, cx - 1, cx + s * 9, s > 0 ? 3 : 0, 1))
      before(p, q => { arm(q, [[cx + 8, Y(40)], [cx + 15, Y(50)], B], orange, 0.95, 6, 5); burst(q, B, 11); hand(q, [B[0] + 2, B[1]], -0.8, orange) })
      before(p, q => mound(q, [[-17, 34], [-15, 20], [-7, 10], [3, 7], [12, 11], [17, 20], [18, 30], [15, 44], [12, 60], [-11, 61], [-16, 48]].map(([u, v]) => [cx + u, Y(v)] as Pt), cx + 12, Y(19)))
      for (const [u, v, h] of [[7, 16, 7], [11, 13, 11], [15, 17, 8]]) p.rect(cx + u, Y(v), 2, h, hot)
      p.poly([[cx + 9, Y(17)], [cx + 15, Y(19)], [cx + 14, Y(21)], [cx + 10, Y(20)]], deep); 
      before(p, q => { const H: Pt = [cx + 9 + s * 4, Y(63)]; vines(q, H, 1); arm(q, [[cx - 7, Y(41)], [cx - 6 + s, Y(53)], H], yellow, 1, 6.5, 4); hand(q, H, 0.9, yellow, 8) })
      before(p, q => { const H: Pt = [cx - 26, Y(15) - s]; arm(q, [[cx - 4, Y(27)], [cx - 17, Y(33)], H], orange); hand(q, H, -1.7, orange) }); return
    }
    const O: Pt = [X(-38), Y(18) + s * 1.5], U: Pt = [X(38), Y(17) - s * 1.5], V: Pt = [X(-32), Y(60) - s], R: Pt = [X(10), Y(46) + s]
    const high = (q: Pixels) => { arm(q, [[X(-17), Y(28)], [X(-34), Y(36)], O], orange); hand(q, O, back ? -1.45 : -1.7, orange); arm(q, [[X(17), Y(27)], [X(34), Y(33)], U], blue); hand(q, U, back ? -1.7 : -1.45, blue) }
    const low = (q: Pixels) => { vines(q, V, -e); arm(q, [[X(-15), Y(40)], [X(-26), Y(47)], V], yellow, 1, 7, 4.4); hand(q, V, Math.PI / 2 + e * 0.35, yellow, 9) }
    const fist = (q: Pixels) => { arm(q, [[X(17), Y(36)], [X(27), Y(47)], [X(19), Y(53)], [X(12), Y(48)]], orange, 1, 7, 5); if (!back) { burst(q, [R[0] + 1, R[1]], 14); hand(q, R, -1.55, orange, 12) } }
    before(p, high); if (back) { before(p, low); before(p, fist) }
    before(p, q => leg(q, X(-9), X(-15), s > 0 ? 3 : 0, back ? 0.88 : 1)); before(p, q => leg(q, X(9), X(15), s < 0 ? 3 : 0, back ? 1 : 0.88))
    before(p, q => mound(q, [[-24, 34], [-19, 23], [-11, 13], [-5, 8], [1, 6], [8, 9], [15, 17], [22, 25], [25, 35], [19, 48], [15, 62], [4, 64], [-4, 64], [-15, 62], [-19, 48]].map(([u, v]) => [X(u), Y(v)] as Pt), X(-1), Y(20)))
    if (back) { for (const k of [-1, 1]) { for (const [u, v, w] of [[4, 17, 14], [7, 25, 18], [9, 34, 17]]) { const at = bend([cx + k * 2, Y(v)], [cx + k * u, Y(v)], [cx + k * w, Y(v + 3)], [cx + k * w, Y(v + 9)], 8); for (let i = 1; i < at.length; i++) p.line(...at[i - 1], ...at[i], i < 4 ? lime : deep) } } return }
    // The face: light that runs down like wax, and two slits that look rather cross.
    for (const [u, v, h] of [[-8, 18, 6], [-5, 14, 16], [-2, 12, 21], [1, 13, 14], [4, 16, 19]]) p.rect(cx + u, Y(v) + (u + step + 8) % 2, 3, h, hot)
    p.poly([[cx - 8, Y(17)], [cx - 2, Y(20)], [cx - 3, Y(22)], [cx - 7, Y(20)]], deep); p.poly([[cx + 6, Y(17)], [cx + 1, Y(20)], [cx + 2, Y(22)], [cx + 6, Y(20)]], deep); 
    p.line(cx - 14, Y(36), cx - 4, Y(40), deep); p.line(cx - 8, Y(50), cx - 3, Y(56), deep)
    before(p, low); before(p, fist)
  }, spark(p, view, step) {
    const side = view === 'side', e = view === 'back' ? -1 : 1, d = sink(step), X = (u: number) => 51 + e * u, put = (x: number, y: number, c: RGB, w = 1) => { if (x > 1 && x < 99 && y > 1) p.rect(x, y, w, w, c) }
    const o: Pt = side ? [25, 15] : [X(-39), 17], b: Pt = side ? [87, 15] : [X(40), 15]
    for (let i = 0; i < 7; i++) { const t = (i * 0.37 + step * 0.25) % 1, a = i * 2.3; put(o[0] + Math.cos(a) * 9, o[1] + 4 - t * 17, hex(i % 2 ? '#ffb347' : '#ff7a1e'), t < 0.5 ? 2 : 1) }
    // Blue smoke that curls off the ice.
    for (let k = 0; k < 3; k++) for (let i = 0; i < 16; i++) { const t = i / 15, x = b[0] + (k - 1) * 5 + Math.sin(t * 5 + step * 1.57 + k * 2) * (1 + t * 3), y = b[1] + 2 - t * 15; if (x < 99 && y > 1 && !p.solid(x, y) && (i + k + step) % 4) p.set(x, y, hex(t < 0.5 ? '#b4e4ff' : '#6fb2e4')) }
    if (view === 'back') return
    for (let i = 0; i < 8; i++) { const t = (i * 0.29 + step * 0.25) % 1, x = (side ? 80 : 64) + Math.cos(i * 1.9) * (6 + t * 8), y = 50 + d + t * 26; put(x, y, hex(i % 3 ? '#ff5a22' : '#ffb03a'), i % 3 === 1 ? 2 : 1) }
  } },

  /** A beetle the size of a cart, blue-black shell with a saw of thorns along it and one enormous lime horn that curls up over everything; and round its feet, more of it, in small. */
  scuteSwarm: { w: 98, h: 70, body: 36, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', cx = side ? 42 : 49, foot = 68, s = legs(step), d = sink(step), Y = (v: number) => v + d
    const shell = hex('#385482'), teal = hex('#38756f'), dark = hex('#1e2a42'), thorn = hex('#8fa8b4'), lime = hex('#a8dc3c'), pale = hex('#e6f88a'), bone = hex('#c8b878'), maw = hex('#a04a6c'), rim = hex('#a88a52')
    const coat = (x0: number, y0: number, rx: number, ry: number): Fill => { const h = hump(shell, x0, y0, rx, ry), g = hump(teal, x0, y0, rx, ry); return (x, y) => { const f = (y - y0) / ry > 0.3 ? g : h; return typeof f === 'function' ? f(x, y) : f } }
    const leg = (q: Pixels, a: Pt, k: Pt, f: Pt, t: number) => { tube(q, [a, k], 3.4, 2.8, lit(teal, t)); tube(q, [k, [(k[0] + f[0]) / 2 + Math.sign(f[0] - a[0]), (k[1] + f[1]) / 2], f], 3, 1, lit(bone, t)); q.ellipse(k[0], k[1], 2.4, 2.4, lit(bone, t * 1.15)) }
    const eyes = (q: Pixels, at: Pt[]) => { for (const [x, y] of at) { q.ellipse(x, y, 1.9, 1.9, lime); q.set(x - 0.5, y - 0.5, WHITE) } }
    const horn = (q: Pixels, at: Pt[], r: number, out: number) => {
      for (let i = 2; i < at.length - 1; i += 2) { const [x, y] = at[i], ux = at[i + 1][0] - at[i - 1][0], uy = at[i + 1][1] - at[i - 1][1], n = Math.hypot(ux, uy), w = r * (1 - i / at.length) + 4.5; q.poly([[x - ux / n * 1.8, y - uy / n * 1.8], [x + (-uy / n) * out * w, y + (ux / n) * out * w], [x + ux / n * 1.8, y + uy / n * 1.8]], hex('#7fb52c')) }
      tube(q, at, r, 0.9, k => (k < 0.16 ? mix(teal, lime, 0.5) : k > 0.75 ? pale : lime))
    }
    // One of the many, no bigger than a loaf: shell, horn, four lights for eyes.
    const small = (q: Pixels, x: number, f: number, dir: number, i: number) => {
      const w = (step + i) % 2; for (const k of [-5, -1, 3]) q.line(x + k, f - 4, x + k + (k + 5 + w * 4) % 3 - 1, f, bone); q.ellipse(x, f - 5, 8, 6, (a, b) => (b > f - 4 ? null : coat(x, f - 5, 8, 6) instanceof Function ? (coat(x, f - 5, 8, 6) as (a: number, b: number) => RGB | null)(a, b) : shell)); q.rect(x - 7, f - 4, 14, 1, rim)
      if (dir) { tube(q, bend([x + dir * 6, f - 5], [x + dir * 11, f - 5], [x + dir * 12, f - 9], [x + dir * 9, f - 13 - w], 6), 1.5, 0.7, lime, 0.6); q.rect(x + dir * 5 - 1, f - 7, 2, 2, lime); q.rect(x + dir * 2 - 1, f - 6, 1, 1, pale) } else { q.line(x, f - 10, x + 1, f - 3, dark); for (const k of [-5, 4]) q.rect(x + k, f - 12, 1, 3, thorn) }
    }
    if (side) {
      for (const [a, b, w] of [[-20, -30, s], [-4, -5, -s], [12, 21, s]]) leg(p, [cx + a, Y(40)], [cx + (a + b) / 2, Y(30)], [cx + b + 5 + w * 4, foot - 3 - (w > 0 ? 2 : 0)], 0.62)
      before(p, q => { for (let i = 0; i < 7; i++) { const u = -32 + i * 7, v = 30 - Math.sin((i + 0.8) * 0.42) * 15; shard(q, [cx + u, Y(v + 3)], [cx + u - 5, Y(v - 7)], 7, thorn) } q.poly([[-36, 42], [-33, 30], [-24, 20], [-10, 14], [4, 15], [14, 22], [18, 34], [14, 44], [-10, 48], [-28, 47]].map(([u, v]) => [cx + u, Y(v)] as Pt), coat(cx - 10, Y(30), 26, 17)) })
      for (let i = 0; i < 4; i++) p.line(cx - 28 + i * 9, Y(23 - Math.sin(i * 0.9) * 6), cx - 33 + i * 10, Y(44), dark); p.line(cx - 33, Y(44), cx + 12, Y(44), rim)
      // The shield behind its head, the head, and the mouth nobody asked to see.
      before(p, q => { q.poly([[2, 42], [1, 26], [6, 17], [15, 16], [24, 22], [28, 31], [25, 36], [14, 40]].map(([u, v]) => [cx + u, Y(v)] as Pt), coat(cx + 14, Y(27), 14, 12)); q.line(cx + 5, Y(20), cx + 4, Y(39), rim); q.line(cx + 12, Y(18), cx + 11, Y(38), dark) })
      before(p, q => { q.poly([[13, 34], [20, 28], [30, 29], [34, 34], [32, 40], [26, 47], [17, 48], [12, 43]].map(([u, v]) => [cx + u, Y(v)] as Pt), hump(teal, cx + 23, Y(37), 11, 10)); q.ellipse(cx + 26, Y(43), 5.6, 4.6, maw); q.ellipse(cx + 27, Y(43), 3.4, 2.8, hex('#481c34')); for (const k of [22, 26, 30]) q.rect(cx + k, Y(39), 1, 3, pale) })
      before(p, q => tube(q, bend([cx + 21, Y(41)], [cx + 21, Y(49)], [cx + 27, Y(51)], [cx + 31, Y(47) + (s ? 1 : 0)], 6), 2, 0.8, bone)); before(p, q => horn(q, bend([cx + 27, Y(32)], [cx + 48, Y(32)], [cx + 59, Y(17)], [cx + 36, Y(3)], 14), 5.2, 1))
      eyes(p, [[cx + 18, Y(36)], [cx + 21, Y(33)], [cx + 22, Y(37)], [cx + 25, Y(34)]])
      for (const [a, b, w] of [[-24, -34, -s], [-8, -12, s], [8, 17, -s]]) before(p, q => leg(q, [cx + a, Y(44)], [cx + (a + b) / 2, Y(33)], [cx + b + w * 5, foot - (w > 0 ? 3 : 0)], 1))
      before(p, q => small(q, 15, foot, 1, 0)); before(p, q => small(q, 47, foot + 0.5, 1, 1)); before(p, q => small(q, 78, foot, 1, 2)); return
    }
    for (const k of [-1, 1]) for (const [a, b, h, i] of [[16, 33, 24, 0], [19, 41, 31, 1], [17, 32, 40, 2]]) { const w = s * k * (i % 2 ? -1 : 1); before(p, q => leg(q, [cx + k * a, Y(38 + i * 2)], [cx + k * (b - 4), Y(h) - (w > 0 ? 2 : 0)], [cx + k * (b + 2 - i), foot - 4 + i * 2 - (w > 0 ? 3 : 0)], k > 0 ? 0.85 : 1)) }
    if (back) before(p, q => horn(q, bend([cx, Y(20)], [cx - 2, Y(6)], [cx - 14, Y(5)], [cx - 22, Y(12)], 12), 3.8, 1))
    before(p, q => {
      for (const [u, v, a, b] of [[-22, 30, -31, 22], [-18, 23, -25, 14], [-11, 18, -15, 8], [22, 30, 31, 22], [18, 23, 25, 14], [11, 18, 15, 8]]) shard(q, [cx + u, Y(v)], [cx + a, Y(b)], 7, thorn)
      q.poly([[-25, 44], [-25, 32], [-19, 21], [-9, 15], [0, 13], [9, 15], [19, 21], [25, 32], [25, 44], [14, 51], [-14, 51]].map(([u, v]) => [cx + u, Y(v)] as Pt), coat(cx, Y(32), 25, 19))
    })
    if (back) {
      p.line(cx, Y(14), cx, Y(50), dark, 2); for (const k of [-1, 1]) for (let i = 0; i < 3; i++) p.line(cx + k * 2, Y(23 + i * 9), cx + k * (20 - i), Y(27 + i * 8), dark); for (let i = 0; i < 4; i++) before(p, q => shard(q, [cx + 1, Y(25 + i * 8)], [cx + 1, Y(16 + i * 8)], 6, thorn)); p.line(cx - 14, Y(50), cx + 14, Y(50), rim)
      before(p, q => small(q, 15, foot, 0, 0)); before(p, q => small(q, 82, foot, 0, 1)); before(p, q => small(q, 51, foot + 0.5, 0, 2)); return
    }
    before(p, q => { q.poly([[-21, 42], [-20, 30], [-11, 22], [0, 19], [11, 22], [20, 30], [21, 42], [11, 37], [-11, 37]].map(([u, v]) => [cx + u, Y(v)] as Pt), coat(cx, Y(30), 21, 12)); q.line(cx - 20, Y(40), cx - 11, Y(35), rim); q.line(cx - 11, Y(35), cx + 11, Y(35), rim); q.line(cx + 11, Y(35), cx + 20, Y(40), rim) })
    before(p, q => { q.poly([[-13, 36], [-7, 30], [7, 30], [13, 36], [13, 45], [7, 54], [-7, 54], [-13, 45]].map(([u, v]) => [cx + u, Y(v)] as Pt), hump(teal, cx, Y(41), 13, 12)); q.ellipse(cx, Y(48), 7, 5, maw); q.ellipse(cx, Y(48.5), 4.6, 3, hex('#481c34')); for (const k of [-4, -1, 2]) q.rect(cx + k, Y(44), 2, 2, pale) })
    for (const k of [-1, 1]) before(p, q => tube(q, bend([cx + k * 9, Y(46)], [cx + k * 13, Y(53)], [cx + k * 8, Y(59)], [cx + k * 2, Y(56) + (s ? 1 : 0)], 6), 2, 0.8, bone))
    before(p, q => horn(q, bend([cx, Y(37)], [cx + 1, Y(14)], [cx + 11, Y(1)], [cx + 27, Y(7)], 14), 5.2, -1)); for (const k of [-1, 1]) eyes(p, [[cx + k * 8, Y(36)], [cx + k * 6, Y(40)], [cx + k * 10, Y(40)], [cx + k * 8, Y(43)]])
    before(p, q => small(q, 15, foot, 1, 0)); before(p, q => small(q, 82, foot, -1, 1)); before(p, q => small(q, 37, foot + 0.5, 1, 2))
  } },

  /** A crab that is an island: a mossy dome with white ruins on top, long crystal spikes fanning out at both sides, a grim little face in the shade under it, two claws like rusty cliffs, and the surf it brings along. */
  charixTheRagingIsle: { w: 116, h: 82, body: 36, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', cx = 58, foot = 80, s = legs(step), d = sink(step), Y = (v: number) => v + d
    const rock = hex('#9db09a'), moss = hex('#8fae4c'), teal = hex('#4d7f80'), dark = hex('#24404a'), rust = hex('#c4663a'), brown = hex('#7a4a3a'), spike = hex('#9a93ac'), ruin = hex('#e6ecee'), foam = hex('#eaf8fa'), sea = hex('#4aa0c4')
    const pillar = (q: Pixels, x: number, y: number, h: number, w: number) => { q.poly([[x - w, y], [x - w, y - h + 2], [x, y - h - 1], [x, y]], ruin); q.poly([[x, y], [x, y - h - 1], [x + w, y - h + 3], [x + w, y]], lit(ruin, 0.72)); if (h > 7) q.rect(x - w + 1, y - h + 5, w, 1, lit(ruin, 0.6)) }
    const dome: (x0: number, y0: number, rx: number, ry: number) => Fill = (x0, y0, rx, ry) => { const a = hump(rock, x0, y0, rx, ry), b = hump(moss, x0, y0, rx, ry); return (x, y) => { const m = Math.sin(x * 0.55) * 2 + Math.sin(x * 1.3 + 1) * 1.5 + (y - y0) / ry * 10, f = m < -1 && m > -7 || (x * 3 + y * 7) % 29 < 3 ? b : a; return typeof f === 'function' ? f(x, y) : f } }
    const fan = (q: Pixels, k: number, at: Pt[], root: Pt, t = 1) => { at.forEach(([u, v], i) => shard(q, [cx + k * (root[0] + (i % 3) * 2), Y(root[1] + i * 4 - 4)], [cx + k * u, Y(v)], 11, lit(i % 2 ? spike : mix(spike, teal, 0.5), t))) }
    // A claw: the upper jaw a great hooked cliff with grass on it, the lower a thinner one that works up and down.
    const claw = (q: Pixels, x: number, y: number, k: number, open: number, t: number) => {
      const P = (pts: Pt[], f: Fill) => q.poly(pts.map(([u, v]) => [x + k * u, y + v] as Pt), f), skin: Fill = (a, b) => { const u = (a - x) * k, v = b - y, top = v + 13 - Math.abs(u - 14) * 0.55; return lit(top < 3 + Math.sin(u * 0.9) * 1.6 && u < 24 ? moss : top < 9 || u > 30 ? rust : (a * 3 + b * 2 + 300) % 17 < 3 ? lit(brown, 1.25) : brown, t * (top < 1 ? 1.2 : 1)) }
      P([[2, 8 + open], [14, 9 + open], [28, 14 + open], [39, 16 + open], [28, 20 + open], [12, 18 + open], [3, 14 + open]], (a, b) => lit((a - x) * k > 26 ? rust : b > y + 14 + open ? brown : lit(rust, 0.85), t)); q.line(x + k * 6, y + 9 + open, x + k * 28, y + 14 + open, lit(hex('#f0a070'), t))
      P([[-2, 6], [-1, -6], [6, -12], [16, -13], [27, -7], [36, 3], [42, 16], [33, 9], [24, 6], [14, 8], [6, 12]], skin); q.line(x + k * 14, y + 7, x + k * 33, y + 9, lit(hex('#f0a070'), t))
    }
    const leg = (q: Pixels, a: Pt, k: Pt, f: Pt, t: number) => { tube(q, [a, k], 5, 4, lit(teal, t)); tube(q, [k, f], 4.4, 1.6, lit(mix(teal, rock, 0.35), t)); shard(q, [k[0], k[1] - 2], [k[0] + Math.sign(f[0] - cx) * 3, k[1] - 9], 5, lit(spike, t)) }
    const surf = (q: Pixels, a: number, b: number) => { for (let x = a; x < b; x++) { const h = 4 + Math.sin(x * 0.42 + step * 1.57) * 1.7 + Math.sin(x * 0.19 - step * 1.57) * 1.6, z = Math.min(1, (x - a) / 7, (b - x) / 7), top = Math.round(foot - h * z); q.rect(x, top, 1, foot - top + 1, (_, y) => (y < top + 2 ? foam : y < top + 3 ? hex('#a4dcec') : (x + y * 3 + step * 2) % 9 < 2 ? hex('#a4dcec') : sea)) } }
    const ruins = (q: Pixels, x: number, y: number) => { for (const [u, v, h, w] of [[-15, 4, 7, 2], [-9, 1, 6, 2], [13, 3, 9, 2], [-3, 0, 13, 3], [6, 1, 9, 2]]) pillar(q, x + u, y + v, h + (w < 3 ? 2 : 0), w) }
    const face = (q: Pixels, x: number, y: number, one: boolean) => {
      for (const k of one ? [1] : [-1, 1]) { const u = (v: number) => x + k * v; q.ellipse(u(8), y + 1, 4, 3.2, INK); q.ellipse(u(8), y + 1.5, 2.6, 1.9, hex('#d8f26a')); q.rect(u(8) - 0.5, y, 1, 3, INK); q.poly([[u(1), y + 1], [u(3), y - 3], [u(14), y - 6], [u(13), y - 2]], lit(rock, 0.9)) }
    }
    const jaw = (q: Pixels, x: number, y: number, k: number, t: number) => tube(q, bend([x, y], [x + k * 9, y - 2], [x + k * 11, y + 9], [x + k * 4, y + 17 + (s ? 1 : 0)], 8), 3.8, 0.9, lit(teal, t))
    if (side) {
      for (const [a, b, w] of [[-18, -22, s], [0, 4, -s], [14, 20, s]]) leg(p, [cx + a - 8, Y(48)], [cx + b - 8, Y(50) - 5], [cx + b - 6 + w * 4, foot - 3], 0.65)
      before(p, q => claw(q, cx + 13, Y(41) + s, 1, s ? 1 : 3, 0.72))
      before(p, q => { fan(q, -1, [[16, 9], [34, 8], [48, 16], [55, 29]], [22, 30], 0.95); ruins(q, cx - 7, Y(18)) }); before(p, q => fan(q, 1, [[22, 8], [33, 17]], [4, 29], 0.9))
      before(p, q => { q.poly([[-38, 48], [-38, 36], [-32, 25], [-20, 17], [-6, 14], [8, 18], [18, 27], [21, 38], [14, 48], [-10, 54], [-30, 54]].map(([u, v]) => [cx + u, Y(v)] as Pt), dome(cx - 9, Y(33), 30, 20)); q.poly([[3, 42], [8, 33], [19, 29], [23, 38], [20, 50], [8, 56], [-4, 54]].map(([u, v]) => [cx + u, Y(v)] as Pt), (x, y) => ((x + y) % 7 < 2 ? lit(dark, 1.3) : dark)) })
      p.line(cx - 36, Y(47), cx - 6, Y(52), lit(rock, 0.5)); for (let i = 0; i < 5; i++) before(p, q => shard(q, [cx - 30 + i * 10, Y(41 - Math.abs(i - 2))], [cx - 34 + i * 12, Y(31)], 7, rock))
      face(p, cx + 8, Y(36), true); before(p, q => jaw(q, cx + 16, Y(44), 1, 1.1))
      for (const [a, b, w] of [[-26, -34, -s], [-12, -16, s], [0, 2, -s]]) before(p, q => leg(q, [cx + a, Y(52)], [cx + b, Y(53)], [cx + b - 2 + w * 5, foot - 2], 1))
      before(p, q => { tube(q, [[cx - 4, Y(49)], [cx + 4, Y(56)], [cx + 11, Y(55)]], 5, 6, brown); claw(q, cx + 7, Y(54) - s, 1, s ? 1 : 3, 1) }); before(p, q => surf(q, 12, 106)); return
    }
    for (const k of [-1, 1]) for (const [a, b, w] of [[18, 42, s * k], [14, 27, -s * k]]) before(p, q => leg(q, [cx + k * a, Y(48)], [cx + k * b, Y(back ? 46 : 50) - (w > 0 ? 2 : 0)], [cx + k * (b + 3), foot - 3 - (w > 0 ? 2 : 0)], back ? 0.95 : 0.75))
    if (back) for (const k of [-1, 1]) before(p, q => claw(q, cx + k * 52, Y(45) + s * k, -k, s === k ? 0 : 2, 0.85))
    before(p, q => { for (const k of [-1, 1]) fan(q, k, [[24, 8], [38, 3], [50, 9], [55, 21]], [17, 28], k > 0 ? 0.88 : 1); ruins(q, cx, Y(17)) })
    before(p, q => q.poly([[-32, 46], [-31, 34], [-24, 23], [-12, 16], [0, 14], [12, 16], [24, 23], [31, 34], [32, 46], [22, 56], [-22, 56]].map(([u, v]) => [cx + u, Y(v)] as Pt), dome(cx, Y(33), 32, 21)))
    if (back) {
      for (let j = 0; j < 3; j++) { p.line(cx - 24 - j * 3, Y(30 + j * 8), cx, Y(27 + j * 9), lit(rock, 0.55)); p.line(cx, Y(27 + j * 9), cx + 24 + j * 3, Y(30 + j * 8), lit(rock, 0.55)) }
      for (const [u, v] of [[-18, 32], [0, 30], [18, 32], [-22, 43], [-8, 44], [8, 44], [22, 43]]) before(p, q => shard(q, [cx + u, Y(v)], [cx + u * 1.15, Y(v - 10)], 7, rock)); before(p, q => surf(q, 12, 104)); return
    }
    p.poly([[-24, 44], [-17, 36], [0, 33], [17, 36], [24, 44], [21, 56], [10, 62], [-10, 62], [-21, 56]].map(([u, v]) => [cx + u, Y(v)] as Pt), (x, y) => ((x + y * 2) % 9 < 2 ? lit(dark, 1.3) : dark))
    for (const [u, v, a, b] of [[-26, 40, -32, 31], [-18, 36, -21, 25], [-9, 34, -10, 22], [0, 33, 0, 20], [9, 34, 10, 22], [18, 36, 21, 25], [26, 40, 32, 31]]) before(p, q => shard(q, [cx + u, Y(v)], [cx + a, Y(b)], 8, rock))
    face(p, cx, Y(42), false); before(p, q => jaw(q, cx - 12, Y(51), 1, 1.1)); before(p, q => jaw(q, cx + 12, Y(51), -1, 0.95))
    for (const k of [-1, 1]) before(p, q => { tube(q, [[cx + k * 28, Y(47)], [cx + k * 42, Y(44)], [cx + k * 49, Y(51)]], 5, 6, lit(brown, k > 0 ? 0.85 : 1)); claw(q, cx + k * 53, Y(50) + s * k * 1.5, -k, s === k ? 0 : 3, k > 0 ? 0.9 : 1) })
    before(p, q => surf(q, 12, 104))
  } },

  /** A vampire who has leapt off a cliff for fun: a red mask of paint and a grin, a tail of brown hair flying, spiked wine-red shoulders, a skirt all of horns, a hooked knife at arm's length, and the eclipse burning gold behind. */
  nighthawkScavenger: { w: 88, h: 84, body: 40, flies: true, glow: 0.05, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = side ? 42 : back ? 41 : 47, s = legs(step), d = sink(step), X = (u: number) => cx + e * u, Y = (v: number) => v + d + 1
    const skin = hex('#a9adc4'), wine = hex('#962f48'), paint = hex('#cc3438'), hide = hex('#46404e'), strap = hex('#2c2833'), bone = hex('#d6c298'), hair = hex('#8a5a38'), leaf = hex('#6a5850')
    const ring: Pt = side ? [25, 27] : [X(-22), 27]
    p.ellipse(ring[0], ring[1], 22, 22, (x, y) => { const g = Math.hypot(x + 0.5 - ring[0], y + 0.5 - ring[1]) + Math.sin(Math.atan2(y - ring[1], x - ring[0]) * 9 + step * 1.57) * 0.7; return g < 16 ? (x - ring[0]) * 0.5 + y - ring[1] > 5 ? hex('#33456e') : hex('#3d5484') : g < 18 ? hex('#fffbe0') : g < 20 ? hex('#ffe07a') : hex('#e8a83a') })
    const thorn = (q: Pixels, a: Pt, b: Pt, w = 3) => shard(q, a, b, w, bone)
    const arm = (q: Pixels, [a, b, c]: Pt[], t: number, up: number) => {
      tube(q, [a, b], 3, 2.6, lit(skin, t)); tube(q, [b, c], 3.2, 2.5, lit(wine, t)); for (const k of [0.25, 0.55, 0.85]) { const x = b[0] + (c[0] - b[0]) * k, y = b[1] + (c[1] - b[1]) * k, n = Math.hypot(c[0] - b[0], c[1] - b[1]); thorn(q, [x, y], [x + ((c[1] - b[1]) / n) * 6 * up, y - ((c[0] - b[0]) / n) * 6 * up], 2.6) }
      q.ellipse(c[0], c[1], 2.9, 2.9, lit(skin, t * 1.1))
    }
    const pad = (q: Pixels, x: number, y: number, k: number, t: number) => { for (const [u, v] of [[-3, -8], [3, -8], [8, -4]]) thorn(q, [x + k * u * 0.4, y - 1], [x + k * u, y + v], 3.4); q.ellipse(x, y, 5.6, 5, hump(lit(wine, t), x, y, 5.6, 5)); q.line(x - 4, y + 2, x + 4, y + 2, lit(strap, t)) }
    // The knife: a long hook below the fist and a barbed one above it.
    const knife = (q: Pixels, x: number, y: number, k: number) => {
      const iron = hex('#8d8796'); tube(q, bend([x, y + 1], [x - k * 6, y + 8], [x - k * 7, y + 16], [x + k * 1, y + 27], 10), 3.2, 0.7, iron); tube(q, bend([x, y - 1], [x - k * 1, y - 7], [x + k * 4, y - 11], [x + k * 11, y - 12], 8), 2.6, 0.7, iron)
      for (const [u, v, a, b] of [[-3, 7, -10, 5], [-5, 13, -11, 13], [1, -7, -4, -12]]) q.poly([[x + k * u, y + v - 2], [x + k * a, y + b], [x + k * u, y + v + 2]], lit(iron, 0.75)); q.line(x - k * 2, y + 8, x - k * 1, y + 18, hex('#e4e0ea')); q.rect(x - 1.5, y - 3, 3, 7, strap)
    }
    const leg = (q: Pixels, [a, b, c]: Pt[], t: number, dir: number) => {
      tube(q, [a, b], 4.8, 3.8, lit(hide, t)); tube(q, [b, c], 3.6, 2.4, lit(hide, t * 1.12)); q.ellipse(b[0], b[1], 4, 3.8, hump(lit(wine, t), b[0], b[1], 4, 3.8)); thorn(q, [b[0], b[1]], [b[0] + dir * 6, b[1] - 5], 3.4)
      q.line(b[0] - 3, b[1] + 6, b[0] + 2, b[1] + 7, lit(strap, t)); q.ellipse(c[0] + dir, c[1] + 1.5, 3.6, 2.6, lit(skin, t * 0.85)); for (const k of [-2, 0.5, 3]) thorn(q, [c[0] + dir * k, c[1] + 2], [c[0] + dir * (k + 1.5), c[1] + 7], 2.4)
    }
    const skirt = (q: Pixels, x: number, y: number, w: number) => { for (let i = 0; i < 9; i++) { const u = (i - 4) / 4, k = s * 1.2; tube(q, bend([x + u * w * 0.55, y], [x + u * w * 1.1, y + 3], [x + u * w * 1.7 - k, y + 9], [x + u * w * 1.7 + Math.sign(u) * 2 - k, y + 14 - Math.abs(u) * 7], 6), 2.1, 0.7, i % 2 ? bone : leaf) } q.rect(x - w * 0.6, y - 2, w * 1.2, 3, strap); q.rect(x - 1, y - 2, 3, 3, bone) }
    const tail = (q: Pixels, x: number, y: number, k: number) => { const w = s * 2; tube(q, bend([x, y], [x + k * 8, y - 6], [x + k * 15, y + w], [x + k * 25, y - 5 - w], 12), 5, 1.2, g => (g > 0.7 ? hex('#d08a50') : g > 0.3 ? hex('#a8683c') : hair)); tube(q, bend([x, y + 2], [x + k * 8, y - 2], [x + k * 13, y + 5 + w], [x + k * 20, y + 1 - w], 9), 2.6, 0.8, lit(hair, 0.75)) }
    const chest = (q: Pixels, l: number, r: number) => { q.poly([[l, Y(29)], [r, Y(29)], [r - 1, Y(37)], [r - 3, Y(48)], [l + 3, Y(48)], [l + 1, Y(37)]], (x, y) => (y > Y(39) ? (y % 3 ? strap : lit(strap, 1.7)) : x < l + 3 ? lit(hide, 1.3) : hide)) }
    if (side) {
      tail(p, cx - 3, Y(12), -1)
      before(p, q => { arm(q, [[cx, Y(31)], [cx - 9, Y(22)], [cx - 13, Y(9) + s]], 0.75, -1) }); before(p, q => leg(q, [[cx - 1, Y(50)], [cx - 6 - s * 2, Y(61)], [cx - 14 - s * 3, 74]], 0.72, 1))
      before(p, q => chest(q, cx - 6, cx + 6)); before(p, q => skirt(q, cx, Y(49), 6)); before(p, q => leg(q, [[cx + 1, Y(51)], [cx + 13 + s, Y(55) - s], [cx + 10 + s * 4, 72]], 1, 1)); before(p, q => { for (const [u, v] of [[-6, 61], [-2, 63], [2, 61]]) tube(q, bend([cx + u * 0.5, Y(49)], [cx + u, Y(52)], [cx + u - s, Y(56)], [cx + u - 1 - s, Y(v)], 5), 2, 0.7, u === -2 ? leaf : bone) }); p.rect(cx - 5, Y(47), 10, 3, strap)
      for (let i = 0; i < 3; i++) p.line(cx - 3, Y(30 + i * 2), cx + 5, Y(33 + i * 2), bone)
      before(p, q => { q.poly([[-7, 10], [-3, 5], [4, 5], [8, 10], [8, 15], [10, 19], [8, 20], [7, 25], [2, 27], [-4, 22]].map(([u, v]) => [cx + u + 1, Y(v)] as Pt), skin); q.rect(cx + 2, Y(14), 7, 5, paint); q.rect(cx + 6, Y(15), 3, 2, hex('#ffd84a')); q.rect(cx + 8, Y(15), 1, 2, INK); q.line(cx + 5, Y(23), cx + 9, Y(22), INK); q.rect(cx + 7, Y(23), 1, 2, WHITE); q.poly([[cx, Y(17)], [cx - 6, Y(12)], [cx + 1, Y(21)]], lit(skin, 1.15)) })
      before(p, q => { q.poly([[cx - 8, Y(18)], [cx - 9, Y(9)], [cx - 4, Y(3)], [cx + 4, Y(2)], [cx + 10, Y(6)], [cx + 9, Y(11)], [cx + 3, Y(12)], [cx, Y(15)], [cx - 3, Y(13)], [cx - 4, Y(22)]], hump(hair, cx, Y(9), 9, 9)); q.line(cx - 6, Y(8), cx + 6, Y(5), lit(hair, 0.65)) })
      before(p, q => { knife(q, cx + 29, Y(33) - s, -1); arm(q, [[cx + 1, Y(32)], [cx + 14, Y(37)], [cx + 29, Y(33) - s]], 1, 1) }); before(p, q => pad(q, cx, Y(31), -1, 1)); return
    }
    const reach = (q: Pixels) => { const h: Pt = [X(-31), Y(32) + s]; knife(q, h[0], h[1], e); arm(q, [[X(-9), Y(31)], [X(-19), Y(35)], h], 1, -e) }, hang = (q: Pixels) => arm(q, [[X(9), Y(30)], [X(18), Y(21)], [X(24), Y(7) - s]], 0.88, -e)
    if (!back) before(p, q => tail(q, cx - 4, Y(10), -1))
    before(p, hang); for (const k of [-2, 0, 2]) p.rect(X(24) + k, Y(3) - s - (k ? 0 : 1), 1, 3, skin); if (back) before(p, reach)
    before(p, q => leg(q, [[X(4), Y(50)], [X(12), Y(60)], [X(12 + s * 3), 75]], 0.85, e))
    const raised = (q: Pixels) => leg(q, [[X(-4), Y(50)], [X(-14), Y(55) + s], [X(-11 - s * 3), 70]], 1, -e)
    if (back) before(p, raised)
    before(p, q => chest(q, cx - 9, cx + 9)); before(p, q => skirt(q, cx, Y(49), 10)); if (!back) { before(p, raised); before(p, q => { for (const [u, v] of [[-7, 60], [-3, 63], [1, 64]]) tube(q, bend([cx + u * 0.5, Y(49)], [cx + u, Y(52)], [cx + u - s, Y(56)], [cx + u - 1 - s, Y(v)], 5), 2, 0.7, u === -3 ? leaf : bone) }); p.rect(cx - 6, Y(47), 12, 3, strap); p.rect(cx - 1, Y(47), 3, 3, bone) }
    if (back) { p.line(cx - 6, Y(32), cx + 5, Y(42), strap, 2); p.line(cx + 5, Y(32), cx - 6, Y(42), strap, 2); before(p, q => pad(q, X(10), Y(30), e, 0.9)); before(p, q => pad(q, X(-10), Y(31), -e, 1)) } else {
      // String upon string of little bones.
      for (let i = 0; i < 3; i++) for (let u = -6 + i; u <= 6 - i; u++) if ((u + i + 20) % 3) p.rect(cx + u, Y(31 + i * 2 + Math.round((1 - (u * u) / 36) * 3)), 1, 2, i % 2 ? lit(bone, 0.8) : bone)
      before(p, reach); before(p, q => pad(q, cx + 10, Y(30), 1, 0.9)); before(p, q => pad(q, cx - 10, Y(31), -1, 1))
    }
    p.rect(cx - 3, Y(23), 6, 7, lit(skin, 0.7))
    before(p, q => {
      for (const k of [-1, 1]) q.poly([[cx + k * 6, Y(14)], [cx + k * 13, Y(10)], [cx + k * 7, Y(20)]], lit(skin, k > 0 ? 0.85 : 1.1)); q.poly([[cx - 8, Y(8)], [cx + 8, Y(8)], [cx + 8, Y(19)], [cx + 4, Y(25)], [cx, Y(27)], [cx - 4, Y(25)], [cx - 8, Y(19)]], x => (x > cx + 4 ? lit(skin, 0.8) : skin)); if (back) return
      q.poly([[cx - 8, Y(13)], [cx + 8, Y(13)], [cx + 8, Y(18)], [cx + 3, Y(19)], [cx, Y(17)], [cx - 3, Y(19)], [cx - 8, Y(18)]], paint); for (const k of [-1, 1]) { q.poly([[cx + k * 7, Y(13)], [cx + k * 2, Y(15)], [cx + k * 2, Y(18)], [cx + k * 7, Y(17)]], INK); q.rect(k > 0 ? cx + 3 : cx - 5, Y(15), 2, 2, hex('#ffd84a')) } q.rect(cx - 4, Y(21), 1, 1, INK); q.rect(cx + 3, Y(21), 1, 1, INK); q.rect(cx - 3, Y(22), 6, 1, INK); q.rect(cx - 3, Y(23), 1, 2, WHITE); q.rect(cx + 2, Y(23), 1, 2, WHITE); q.line(cx - 6, Y(20), cx - 5, Y(22), paint); q.line(cx + 6, Y(20), cx + 5, Y(22), paint)
    })
    before(p, q => {
      if (back) { q.poly([[cx - 9, Y(18)], [cx - 9, Y(8)], [cx - 4, Y(2)], [cx + 4, Y(2)], [cx + 9, Y(8)], [cx + 9, Y(18)], [cx + 4, Y(25)], [cx - 4, Y(25)]], hump(hair, cx, Y(11), 9, 11)); for (const u of [-5, -1, 4]) q.line(cx + u, Y(7), cx + u * 0.7, Y(23), lit(hair, 0.65)); return }
      q.poly([[cx - 9, Y(21)], [cx - 11, Y(14)], [cx - 9, Y(7)], [cx - 4, Y(2)], [cx + 4, Y(1)], [cx + 9, Y(6)], [cx + 11, Y(14)], [cx + 9, Y(21)], [cx + 8, Y(11)], [cx + 4, Y(8)], [cx, Y(11)], [cx - 4, Y(8)], [cx - 8, Y(11)]], hump(hair, cx, Y(7), 10, 9)); q.line(cx - 4, Y(4), cx - 6, Y(10), lit(hair, 0.65)); q.line(cx + 3, Y(4), cx + 5, Y(10), lit(hair, 0.65))
    })
    if (back) before(p, q => tail(q, cx + 2, Y(9), 1))
  } },

  /** A minotaur stooped like a landslide: a black bull's head carried low between horns wider than he is, with thorns on them, a rust-red pelt, stumps of bone down his back, and one forearm wound in bandages that he leans on. */
  moraugFuryOfAkoum: { w: 120, h: 86, body: 37, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = side ? 52 : 60, foot = 84, s = legs(step), d = sink(step), X = (u: number) => cx + e * u, Y = (v: number) => v + d
    const fur = hex('#a8512e'), deep = hex('#6c3022'), black = hex('#40363e'), snout = hex('#77646a'), horn = hex('#59606a'), bone = hex('#d8c8a0'), cloth = hex('#9c2a2a'), wrap = hex('#e2d8c2'), hoof = hex('#34282c')
    const tuft = (q: Pixels, x: number, y: number, w: number, t: number) => { for (let i = 0; i < w; i += 3) q.poly([[x + i, y - 2], [x + i + 4, y - 2], [x + i + 1, y + 4 + (i % 2) * 2]], lit(i % 2 ? deep : fur, t)) }
    const leg = (q: Pixels, a: Pt, b: number, lift: number, t: number) => { const f = foot - lift; tube(q, [a, [(a[0] + b) / 2 + (side ? 4 : Math.sign(b - cx) * 3), 66 - lift], [b, f - 7]], 11, 6.5, (_, x, y) => lit((x * 5 + Math.floor(y / 2) * 11) % 19 < 4 ? lit(fur, 0.82) : fur, t)); tuft(q, b - 7, f - 7, 13, t); q.poly([[b - 7, f - 4], [b + 7, f - 4], [b + (side ? 11 : 9), f], [b - 8, f]], lit(hoof, t * 1.1)); q.rect(b + 1, f - 3, 1, 4, INK) }
    const spikes = (q: Pixels, at: Pt[], r0: number, out: number, t: number) => { for (let i = 3; i < at.length - 1; i += 3) { const [x, y] = at[i], ux = at[i + 1][0] - at[i - 1][0], uy = at[i + 1][1] - at[i - 1][1], n = Math.hypot(ux, uy), w = r0 * (1 - i / at.length) + 8; q.poly([[x - ux / n * 3, y - uy / n * 3], [x + (-uy / n) * out * w - ux / n, y + (ux / n) * out * w - uy / n], [x + ux / n * 3, y + uy / n * 3]], lit(horn, 0.72 * t)) } }
    // Grey at the root and black at the tip, ringed, with a pale shine along the upper side.
    const great = (q: Pixels, at: Pt[], r: number, out: number, t: number) => { if (out) spikes(q, at, r, out, t); tube(q, at, r, 1.1, k => lit(k > 0.82 ? lit(horn, 0.6) : Math.floor(k * 30) % 3 === 0 ? lit(horn, 0.8) : k < 0.55 ? lit(horn, 1.22) : horn, t)) }
    const fist = (q: Pixels, x: number, y: number, t: number, dir: number) => { q.poly([[x - 9, y - 6], [x + 9, y - 6], [x + 10, y + 1], [x + 8, y + 5], [x - 8, y + 5], [x - 10, y + 1]], hump(lit(fur, t * 1.05), x, y, 10, 6)); for (const k of [-5, 0, 5]) q.rect(x + k, y, 1, 5, lit(deep, t)); for (const k of [-8, -3, 2, 7]) q.rect(x + k, y + 4, 2, 2, lit(hoof, t)); if (dir) q.ellipse(x - dir * 9, y - 2, 3, 3.6, lit(fur, t * 0.9)) }
    const bound = (q: Pixels, a: Pt, b: Pt, c: Pt, t: number, dir: number) => {
      tube(q, [a, b], 10, 9, (_, x, y) => lit((x * 5 + Math.floor(y / 2) * 11) % 19 < 4 ? lit(fur, 0.82) : fur, t)); tube(q, [b, c], 9.5, 7.5, (k, x, y) => lit(k > 0.08 && k < 0.66 ? ((y * 2 + x + 200) % 7 < 2 ? lit(wrap, 0.66) : wrap) : fur, t)); shard(q, [b[0] + dir * 7, b[1] + 3], [b[0] + dir * 16, b[1] - 2], 6, bone); fist(q, c[0], c[1], t, -dir)
    }
    const stumps = (q: Pixels, at: number[][]) => { for (const [x, y, h, w, l] of at) { q.poly([[x - w, y], [x - w + l, y - h], [x + w + l, y - h - 2], [x + w, y]], u => (u < x + l * 0.5 ? bone : lit(bone, 0.68))); q.rect(x - w + l + 1, y - h, w * 2 - 1, 1, lit(bone, 0.5)) } }
    if (side) {
      before(p, q => leg(q, [cx - 16, Y(54)], cx - 19 - s * 8, s < 0 ? 3 : 0, 0.66)); before(p, q => { const h: Pt = [cx + 21 - s * 8, foot - 5 - (s < 0 ? 3 : 0)]; tube(q, [[cx + 10, Y(40)], [cx + 21 - s * 3, Y(55)], h], 9, 7, lit(fur, 0.64)); fist(q, h[0], h[1], 0.64, 0) })
      before(p, q => { stumps(q, [[-26, 28, 8, 2, -4], [-16, 20, 10, 3, -3], [-5, 15, 11, 3, -2], [5, 17, 7, 2, 1]].map(([x, y, h, w, l]) => [cx + x, Y(y), h, w, l])); q.poly([[-37, 52], [-36, 38], [-28, 25], [-16, 16], [0, 12], [14, 17], [20, 28], [18, 42], [8, 52], [-8, 58], [-26, 62]].map(([u, v]) => [cx + u, Y(v)] as Pt), hump(fur, cx - 8, Y(35), 30, 24, 4)) })
      before(p, q => { q.poly([[cx - 28, Y(53)], [cx - 4, Y(53)], [cx - 5, Y(65)], [cx - 12, Y(69) + s], [cx - 18, Y(63)], [cx - 24, Y(68) - s], [cx - 29, Y(62)]], x => ((x + 60) % 6 < 2 ? lit(cloth, 0.72) : cloth)); q.rect(cx - 29, Y(52), 26, 3, hoof) }); before(p, q => leg(q, [cx - 22, Y(56)], cx - 23 + s * 8, s > 0 ? 3 : 0, 1))
      const hx = cx + 24, hy = Y(36), up: Pt[] = bend([hx - 1, hy - 10], [hx + 10, hy - 4], [hx + 36, hy - 4], [hx + 26, hy - 34], 15)
      before(p, q => great(q, up.map(([x, y]) => [x + 6, y + 1] as Pt), 6, 0, 0.62))
      before(p, q => {
        for (let i = 0; i < 6; i++) q.line(hx - 8 + i * 4, hy + 13, hx - 9 + i * 4, hy + 23 - i % 2 * 3, lit(black, 0.8), 2)
        q.poly([[-12, -7], [-3, -13], [6, -10], [13, -1], [19, 7], [26, 10], [28, 15], [26, 21], [12, 21], [0, 17], [-10, 12]].map(([u, v]) => [hx + u, hy + v] as Pt), hump(black, hx + 4, hy + 3, 17, 15, 5)); q.poly([[17, 7], [25, 8], [28, 12], [27, 18], [15, 18], [14, 12]].map(([u, v]) => [hx + u, hy + v] as Pt), (_, y) => (y < hy + 10 ? lit(snout, 1.15) : snout)); q.ellipse(hx + 25, hy + 11, 1.9, 1.6, INK); q.rect(hx + 13, hy + 18, 13, 2, INK); for (const k of [15, 18, 21, 24]) q.rect(hx + k, hy + 18, 2, k === 24 ? 1 : 2, WHITE); q.rect(hx + 23, hy + 16, 2, 4, WHITE)
      })
      p.poly([[hx + 5, hy - 1], [hx + 15, hy + 4], [hx + 14, hy + 8], [hx + 6, hy + 6]], INK); p.rect(hx + 8, hy + 3, 4, 3, hex('#ffb52e')); p.rect(hx + 10, hy + 3, 1, 3, INK)
      before(p, q => q.poly([[hx + 1, hy], [hx - 8, hy + 1], [hx - 14, hy + 7], [hx - 5, hy + 8], [hx + 1, hy + 5]], lit(black, 1.25))); before(p, q => great(q, up, 6.4, 1, 1)); before(p, q => bound(q, [cx + 2, Y(37)], [cx + 2 + s * 4, Y(56)], [cx + 6 + s * 9, foot - 5 - (s > 0 ? 3 : 0)], 1, -1)); return
    }
    const lean = (q: Pixels) => bound(q, [X(24), Y(36)], [X(33), Y(55)], [X(29), foot - 5 - (s < 0 ? 3 : 0)], back ? 1 : 0.95, e)
    const paw = (q: Pixels) => { const h: Pt = [X(-35), Y(64) + s]; tube(q, [[X(-23), Y(35)], [X(-34), Y(49)], h], 10, 6.5, (_, x, y) => ((x * 5 + Math.floor(y / 2) * 11) % 19 < 4 ? lit(fur, 0.82) : fur)); for (const k of [-6, -2, 2, 6]) tube(q, [[h[0] + k * 0.8, h[1] + 3], [h[0] + k * 1.2, h[1] + 8], [h[0] + k, h[1] + 12 - Math.abs(k) * 0.3]], 2.4, 1.7, lit(fur, 0.95)) }
    const horns = (q: Pixels) => { for (const k of [-1, 1]) great(q, bend([cx + k * 6, Y(34)], [cx + k * 25, Y(46)], [cx + k * 62, Y(47)], [cx + k * 48, Y(4)], 16), 7.6, -k, k > 0 ? 0.88 : 1) }
    if (back) before(p, horns)
    before(p, q => leg(q, [X(-12), Y(54)], X(-17), s > 0 ? 3 : 0, back ? 0.85 : 0.9)); before(p, q => leg(q, [X(12), Y(54)], X(14), s < 0 ? 3 : 0, back ? 0.9 : 0.8))
    before(p, q => { q.poly([[cx - 13, Y(54)], [cx + 13, Y(54)], [cx + 11, Y(68)], [cx + 5, Y(73) + s], [cx, Y(69)], [cx - 6, Y(74) - s], [cx - 11, Y(67)]], x => ((x + 60) % 6 < 2 ? lit(cloth, 0.72) : cloth)) })
    if (back) { before(p, paw); before(p, lean) }
    before(p, q => { if (!back) stumps(q, [[-9, 19, 9, 2, -3], [1, 15, 11, 3, -1], [10, 16, 12, 3, 2], [19, 22, 8, 2, 4]].map(([x, y, h, w, l]) => [cx + x, Y(y), h, w, l])); q.poly([[-32, 40], [-30, 27], [-21, 17], [-8, 12], [8, 12], [21, 17], [30, 27], [32, 40], [22, 52], [14, 61], [-14, 61], [-22, 52]].map(([u, v]) => [cx + u, Y(v)] as Pt), hump(fur, cx, Y(35), 31, 24, 4)) })
    if (back) { for (let i = 0; i < 4; i++) before(p, q => stumps(q, [[cx, Y(24 + i * 9), 9, 3, i % 2 ? 2 : -2]])); for (const k of [-1, 1]) { before(p, q => stumps(q, [[cx + k * 15, Y(27), 8, 2, k * 3]])); p.line(cx + k * 9, Y(30), cx + k * 20, Y(40), deep); p.line(cx + k * 20, Y(40), cx + k * 10, Y(50), deep) } p.rect(cx - 14, Y(57), 28, 3, hoof); return }
    before(p, paw); before(p, lean); before(p, q => { q.poly([[cx - 4, Y(64)], [cx + 4, Y(64)], [cx + 5, Y(68)], [cx, Y(77)], [cx - 5, Y(68)]], x => (x < cx ? hex('#b4a8a0') : hex('#6e6468'))) })
    before(p, horns); before(p, q => { for (const k of [-1, 1]) { q.poly([[cx + k * 9, Y(42)], [cx + k * 19, Y(44)], [cx + k * 24, Y(50)], [cx + k * 15, Y(51)], [cx + k * 9, Y(48)]], lit(black, 1.3)); q.line(cx + k * 12, Y(46), cx + k * 20, Y(48), hex('#8a5a58')) } })
    before(p, q => {
      // A long bull's face, narrow under the eyes and wide at the nose, with a mop between the horns and a beard.
      for (let i = 0; i < 6; i++) q.line(cx - 8 + i * 3, Y(65), cx - 7 + i * 2.6, Y(71 + (i % 2) * 2), lit(black, 0.8), 2)
      q.poly([[-13, 31], [13, 31], [13, 41], [8, 48], [8, 54], [11, 58], [9, 66], [-9, 66], [-11, 58], [-8, 54], [-8, 48], [-13, 41]].map(([u, v]) => [cx + u, Y(v)] as Pt), hump(black, cx, Y(46), 15, 24, 5)); q.rect(cx - 2, Y(40), 3, 13, lit(black, 1.22))
      for (let i = 0; i < 7; i++) q.poly([[cx - 14 + i * 4, Y(27 - Math.sin(i * 0.52) * 3)], [cx - 10 + i * 4, Y(27 - Math.sin((i + 1) * 0.52) * 3)], [cx - 9 + i * 3.4, Y(33)], [cx - 11 + i * 3.6, Y(38 + (i % 2) * 3)], [cx - 14 + i * 4, Y(33)]], i % 2 ? lit(black, 0.72) : lit(black, 0.95))
      q.poly([[-8, 53], [-4, 51], [4, 51], [8, 53], [11, 57], [9, 62], [-9, 62], [-11, 57]].map(([u, v]) => [cx + u, Y(v)] as Pt), x => (x > cx + 5 ? lit(snout, 0.78) : x < cx - 6 ? lit(snout, 1.15) : snout)); for (const k of [-1, 1]) { q.ellipse(cx + k * 5, Y(56), 2.3, 1.8, INK) } q.rect(cx - 7, Y(61), 14, 4, INK); for (const k of [-6, -3, -1, 2, 5]) q.rect(cx + k, Y(Math.abs(k + 0.5) > 5 ? 61 : 63), 2, Math.abs(k + 0.5) > 5 ? 4 : 2, WHITE)
      for (const k of [-1, 1]) { q.poly([[cx + k * 13, Y(39)], [cx + k * 3, Y(43)], [cx + k * 4, Y(46)], [cx + k * 12, Y(44)]], INK); q.rect(k > 0 ? cx + 6 : cx - 9, Y(42), 3, 3, hex('#ffb52e')); q.rect(k > 0 ? cx + 6 : cx - 7, Y(42), 1, 3, INK) }
    })
  } },
} satisfies Record<string, Beast>
