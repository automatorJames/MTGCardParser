import { type Fill, hex, lit, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, INK, legs, sink, WHITE } from './tools.ts'

type Pt = [number, number]

/** Something in front of what is painted already, with a dark edge where the two meet to tell them apart. */
const before = (p: Pixels, draw: (q: Pixels) => void) => {
  const q = new Pixels(p.w, p.h), own = new Pixels(p.w, p.h)
  draw(q); own.data.set(q.data); q.outline()
  for (let y = 0; y < q.h; y++) for (let x = 0; x < q.w; x++) if (own.solid(x, y) || (q.solid(x, y) && p.solid(x, y))) { const k = (y * q.w + x) * 4; p.set(x, y, [q.data[k], q.data[k + 1], q.data[k + 2]]) }
}
/** A limb through several joints, as thick at each as it is told. */
const limb = (p: Pixels, at: Pt[], wide: number[], f: Fill, k = 1, du = 0, dv = 0) => at.forEach(([x, y], i) => {
  const r = Math.max(0.6, (wide[i] * k) / 2), cx = x + du * wide[i], cy = y + dv * wide[i]
  p.ellipse(cx, cy, r, r, f); if (!i) return
  const o = Math.max(0.6, (wide[i - 1] * k) / 2), ox = at[i - 1][0] + du * wide[i - 1], oy = at[i - 1][1] + dv * wide[i - 1], n = Math.hypot(cx - ox, cy - oy) || 1, u = -(cy - oy) / n, v = (cx - ox) / n
  p.poly([[ox + u * o, oy + v * o], [cx + u * r, cy + v * r], [cx - u * r, cy - v * r], [ox - u * o, oy - v * o]], f)
})
/** The same in three tones, lit from above and the left: an arm or a leg with flesh on it. */
const flesh = (p: Pixels, at: Pt[], wide: number[], [hi, f, lo]: Tones) => { limb(p, at, wide, lo); limb(p, at, wide, f, 0.76, -0.1, -0.08); limb(p, at, wide, hi, 0.26, -0.22, -0.16) }
type Tones = [RGB, RGB, RGB]
const tones = (f: RGB, t = 1): Tones => [lit(f, 1.3 * t), lit(f, t), lit(f, 0.66 * t)]
const dimmer = (c: Tones, t: number): Tones => [lit(c[0], t), lit(c[1], t), lit(c[2], t)]
/** Bright at the left, dark at the right, between two columns. */
const shade = ([hi, f, lo]: Tones, x0: number, w: number): Fill => x => { const t = (x + 0.5 - x0) / w; return t < 0.22 ? hi : t > 0.7 ? lo : f }
/** Painting about a middle, which may be turned round: what is so far to the right of it is as far to the left from behind. */
const about = (cx: number, e: number, d: number) => {
  const at = ([u, v]: Pt): Pt => [cx + e * u, v + d]
  return {
    at, poly: (q: Pixels, pts: Pt[], f: Fill) => q.poly(pts.map(at), f),
    flesh: (q: Pixels, pts: Pt[], wide: number[], c: Tones) => flesh(q, pts.map(at), wide, c),
    limb: (q: Pixels, pts: Pt[], wide: number[], f: Fill) => limb(q, pts.map(at), wide, f),
    line: (q: Pixels, pts: Pt[], f: Fill, wide = 1) => pts.forEach((b, i) => { if (i) { const a = at(pts[i - 1]), c = at(b); q.line(a[0], a[1], c[0], c[1], f, wide) } }),
    rect: (q: Pixels, u: number, v: number, w: number, h: number, f: Fill) => q.rect(e > 0 ? cx + u : cx - u - w, v + d, w, h, f),
    orb: (q: Pixels, u: number, v: number, rx: number, ry: number, f: RGB) => q.ellipse(cx + e * u, v + d, rx, ry, ball(f, cx + e * u, v + d, rx, ry)),
    oval: (q: Pixels, u: number, v: number, rx: number, ry: number, f: Fill) => q.ellipse(cx + e * u, v + d, rx, ry, f),
  }
}
/** Places by how far along from one point toward another, and how far to the side of that. */
const along = ([ax, ay]: Pt, [bx, by]: Pt) => { const n = Math.hypot(bx - ax, by - ay), c = (bx - ax) / n, s = (by - ay) / n; return (t: number, o: number): Pt => [ax + c * t - s * o, ay + s * t + c * o] }

/** Magic 2011. */
export const MAGIC2011 = {
  /** A knight as tall as a tower: violet armor edged with gold, a collar like two rising suns, fair hair blowing to one side, eyes of plain light, and a greatsword across his chest, with doves about him. */
  sunTitan: { w: 108, h: 100, body: 38, glow: 0.12, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = side ? 50 : 54 - e * 4, foot = 98, s = legs(step), d = sink(step), k = about(cx, e, d)
    const violet = tones(hex('#8480ae')), deep = hex('#454064'), gold = hex('#cda637'), shine = hex('#f6e08a'), bronze = hex('#8d6236'), brown = tones(hex('#75503a')), hair = hex('#dca845'), fair = hex('#f9df94'), skin = hex('#f2b878')
    const fan = (q: Pixels, root: Pt, rim: Pt[], f: RGB) => { k.poly(q, [root, ...rim], f); for (const r of rim) k.line(q, [root, r], gold); k.line(q, rim, shine) }
    const wave = (i: number) => Math.sin(step * 1.57 + i * 1.3) * 1.6
    const mane = (q: Pixels, x: number, y: number, long: number) => { for (let i = 0; i < 6; i++) k.limb(q, [[x, y + i * 2.2], [x - long * 0.45, y - 2 + i * 2.6 + wave(i)], [x - long * (1 - (i % 3) * 0.16), y - 3 + i * 3.6 + wave(i + 1)]], [5, 4, 1], i % 2 ? hair : i === 2 ? fair : lit(hair, 0.82)) }
    const dove = (x: number, y: number, n: number) => before(p, q => { const o = n % 2 ? 1 : -1, up = (step + n) % 2 ? 1 : -0.5, W = (a: number, l: number): Pt[] => [[x - 2 * o, y], [x + 2 * o, y], [x + a, y - up * l], [x + a - o * 3, y - up * l + 1]]; q.poly(W(2 * o, 7), hex('#cfc9e2')); q.ellipse(x, y, 3.6, 2, WHITE); q.poly([[x - o * 2, y - 1], [x - o * 2, y + 1], [x - o * 7, y + 2], [x - o * 7, y - 1]], hex('#e9e4f4')); q.poly(W(-3 * o, 7), WHITE); q.rect(x + o * 3, y - 2, 2, 2, WHITE); q.rect(x + o * 5, y - 1, 1, 1, hex('#ff9f4a')) })
    const sword = (q: Pixels, a: Pt, b: Pt) => {
      const A = k.at(a), B = k.at(b), g = along(A, B), n = Math.hypot(B[0] - A[0], B[1] - A[1]), o = e
      q.poly([g(-9, -3.5), g(-9, 3.5), g(-1, 1.8), g(-1, -1.8)], violet[1]); q.poly([g(-10, -3.5), g(-10, 3.5), g(-8, 3), g(-8, -3)], gold); q.poly([g(-5, -2.5), g(-5, 2.5), g(-3, 2), g(-3, -2)], gold)
      q.poly([g(-1, -1.7), g(-1, 1.7), g(22, 1.7), g(22, -1.7)], hex('#3a2c33'))
      q.poly([g(26, -3.2 * o), g(n - 7, -2.6 * o), g(n, 0), g(26, 0)], hex('#fffdf0')); q.poly([g(26, 0), g(n, 0), g(n - 7, 2.6 * o), g(26, 3.2 * o)], hex('#cfc3ae'))
      q.poly([g(20, -2), g(24, -8), g(25, -4), g(33, -6.5), g(29, 0), g(33, 6.5), g(25, 4), g(24, 8), g(20, 2)], shine); q.poly([g(22, -2), g(31, 0), g(22, 2)], gold)
    }
    const fist = (q: Pixels, u: number, v: number) => { k.orb(q, u, v, 4.6, 4.2, violet[1]); k.line(q, [[u - 2, v - 3], [u - 1, v + 3]], deep); k.line(q, [[u + 1, v - 3], [u + 2, v + 3]], deep) }
    const boot = (q: Pixels, x: number, lift: number, t: number) => { const f = foot - lift, c = dimmer(violet, t); flesh(q, [[x, 76], [x, f - 6]], [11, 9], c); q.rect(x - 5, f - 13, 10, 2, lit(gold, t)); const l = side ? x - 5 : x - 6; q.poly([[l + 1, f - 6], [l + 10, f - 6], [l + (side ? 16 : 13), f], [l, f]], shade(c, l, 14)); q.line(l + 1, f - 3, l + 11, f - 3, lit(gold, t)) }
    const disc = (q: Pixels, u: number, v: number, rx: number, ry: number) => { k.orb(q, u, v, rx, ry, gold); k.oval(q, u, v, rx * 0.55, ry * 0.55, lit(gold, 0.72)); k.oval(q, u - e * 0.6, v - 0.6, rx * 0.4, ry * 0.4, shine) }
    const plume = (q: Pixels, u: number, v: number, w: number, h: number, c: Tones) => { k.orb(q, u, v, w, h, c[1]); k.line(q, [[u - w * 0.8, v + h * 0.35], [u, v + h * 0.62], [u + w * 0.8, v + h * 0.35]], gold); k.line(q, [[u - w * 0.5, v - h * 0.3], [u + w * 0.5, v - h * 0.5]], shine) }
    const skirt = (q: Pixels, l: number, r: number) => { const sway = s * 1.5; k.poly(q, [[l + 4, 60], [r - 4, 60], [r + sway, 86], [l + sway, 86]], shade(brown, cx + (e > 0 ? l : -r), r - l)); for (let i = 1; i < 7; i++) k.line(q, [[l + 4 + ((r - l - 8) * i) / 7, 62], [l + sway + ((r - l) * i) / 7, 85]], i % 2 ? brown[2] : hex('#a07a4a')); k.line(q, [[l + sway, 86], [r + sway, 86]], gold) }
    const face = (q: Pixels) => {
      if (side) { k.poly(q, [[0, 9], [11, 9], [12, 14], [14, 18], [12, 19], [12, 24], [9, 26], [1, 25]], x => (x > cx + 9 ? lit(skin, 1.2) : skin)); k.rect(q, 7, 15, 5, 3, WHITE); k.rect(q, 6, 14, 6, 1, shine); k.rect(q, 10, 22, 2, 1, hex('#a8533a')) }
      else { k.poly(q, [[-7, 9], [7, 9], [7, 21], [4, 26], [-4, 26], [-7, 21]], (x, y) => (x > cx + 3 ? lit(skin, 0.82) : y > cx + 20 ? lit(skin, 0.9) : skin)); for (const u of [-6, 2]) { k.rect(q, u, 14, 4, 3, WHITE); k.rect(q, u, 13, 4, 1, shine); k.rect(q, u, 17, 4, 1, shine) } k.rect(q, -1, 16, 2, 4, lit(skin, 0.8)); k.rect(q, -3, 22, 6, 1, hex('#a8533a')) }
    }
    if (side) {
      dove(12, 62, 0); dove(95, 62, 1); dove(14, 42, 1)
      before(p, q => boot(q, cx - 1 - s * 8, s < 0 ? 2 : 0, 0.7)); before(p, q => boot(q, cx + 1 + s * 8, s > 0 ? 2 : 0, 1))
      before(p, q => mane(q, 2, 9, 32)); before(p, q => fan(q, [-2, 34], [[-16, 28], [-19, 16], [-15, 5], [-8, 3], [-4, 14]], violet[1]))
      before(p, q => flesh(q, [k.at([8, 34]), k.at([20, 46]), k.at([24, 50])], [13, 11, 8], dimmer(violet, 0.75)))
      before(p, q => skirt(q, -13, 14)); before(p, q => { k.poly(q, [[-12, 30], [12, 28], [14, 40], [10, 62], [-9, 62], [-13, 42]], shade(violet, cx - 13, 27)); k.poly(q, [[-11, 46], [12, 44], [11, 50], [-10, 52]], bronze); k.line(q, [[-11, 46], [12, 44]], gold); k.rect(q, -10, 58, 21, 4, deep) }); before(p, q => disc(q, 9, 60, 4, 5))
      before(p, q => { face(q); k.poly(q, [[-4, 24], [-4, 9], [1, 5], [9, 6], [11, 10], [6, 11], [4, 17], [3, 25]], hair); k.line(q, [[0, 7], [8, 7]], fair); k.line(q, [[-1, 10], [-2, 22]], fair) })
      before(p, q => fan(q, [2, 38], [[-4, 28], [6, 23], [18, 21], [14, 32]], bronze))
      before(p, q => sword(q, [9, 62], [51, 14])); before(p, q => fist(q, 24, 47))
      before(p, q => { flesh(q, [k.at([-4, 40]), k.at([-4, 54 + s]), k.at([12, 58])], [12, 12, 8], violet); k.poly(q, [[-10, 50], [-2, 48], [9, 53], [10, 62], [-4, 62]], violet[1]); k.line(q, [[-10, 50], [-2, 48], [9, 53]], gold); k.line(q, [[-3, 55], [8, 57]], gold) }); before(p, q => fist(q, 14, 57)); before(p, q => plume(q, -4, 37, 10.5, 9, violet)); before(p, q => disc(q, -3, 35, 4, 4))
      return
    }
    const l = s > 0 ? 3 : 0, r = s < 0 ? 3 : 0
    const arms = () => {
      const low = () => { before(p, q => { k.flesh(q, [[-22, 38], [-29, 52], [-24, 62]], [12, 12, 8], violet); k.poly(q, [[-36, 48], [-24, 46], [-18, 58], [-28, 64]], violet[1]); k.line(q, [[-36, 48], [-24, 46]], gold); k.line(q, [[-31, 52], [-23, 60]], gold) }); before(p, q => plume(q, -23, 36, 9.5, 9, violet)) }
      const high = () => { before(p, q => { k.flesh(q, [[22, 38], [28, 50], [0, 57]], [13, 12, 8], violet); k.poly(q, [[2, 52], [24, 46], [37, 49], [33, 57], [16, 62], [3, 61]], violet[1]); k.line(q, [[2, 52], [24, 46], [37, 49]], gold); k.line(q, [[5, 58], [30, 53]], bronze, 2); k.line(q, [[16, 62], [33, 57], [37, 49]], shine) }); before(p, q => { plume(q, 24, 35, 12, 10.5, violet); k.line(q, [[14, 31], [25, 28], [34, 32]], gold) }); before(p, q => disc(q, 30, 41, 5, 5.5)) }
      if (back) { before(p, q => sword(q, [-29, 69], [50, 15])); high(); low(); return }
      high(); before(p, q => sword(q, [-29, 69], [50, 15])); low(); before(p, q => fist(q, -22, 64)); before(p, q => fist(q, -13, 58))
    }
    dove(cx - e * 41, 16, 0); dove(cx + e * 44, 62, 1); dove(cx + e * 39, 78, 0); dove(cx - e * 38, 84, 1)
    if (back) arms()
    before(p, q => fan(q, [14, 36], [[8, 22], [12, 3], [23, 7], [31, 17], [33, 30]], violet[1])); if (!back) before(p, q => mane(q, -2, 8, 36))
    before(p, q => boot(q, cx - e * 9, l, back ? 0.8 : 1)); before(p, q => boot(q, cx + e * 9, r, back ? 1 : 0.8)); before(p, q => skirt(q, -19, 19))
    before(p, q => { k.poly(q, [[-22, 30], [22, 30], [23, 42], [14, 62], [-14, 62], [-23, 42]], shade(violet, cx - 23, 46)); if (back) { k.line(q, [[0, 32], [0, 60]], deep); k.line(q, [[-18, 44], [0, 52], [18, 44]], gold); k.line(q, [[-16, 48], [0, 56], [16, 48]], gold) } else { k.poly(q, [[-21, 40], [0, 36], [21, 40], [18, 50], [-18, 50]], bronze); k.line(q, [[-21, 40], [0, 36], [21, 40]], gold) } k.rect(q, -14, 57, 28, 5, deep); k.line(q, [[-14, 57], [13, 57]], gold) })
    if (back) {
      before(p, q => { k.poly(q, [[-7, 8], [7, 8], [8, 26], [-8, 26]], hair) }); before(p, q => fan(q, [-10, 40], [[-25, 32], [-22, 17], [-12, 24], [-3, 34]], bronze)); before(p, q => { mane(q, -2, 9, 36); k.orb(q, 0, 14, 8.5, 9.5, hair); for (const u of [-5, -1, 3]) k.line(q, [[u, 8], [u - 2, 26 + wave(u)]], u === -1 ? fair : lit(hair, 0.8)); for (let i = 0; i < 4; i++) k.limb(q, [[-5 + i * 4, 20], [-8 + i * 4 + wave(i), 32], [-12 + i * 4 + wave(i + 1), 40 - i]], [6, 5, 1], i % 2 ? hair : lit(hair, 0.82)) }); return
    }
    before(p, q => { k.poly(q, [[-4, 59], [4, 59], [6, 74 + wave(1)], [0, 78], [-4, 72]], hex('#6b5aa0')) }); before(p, q => disc(q, -3, 61, 6, 5.5))
    before(p, q => { face(q); k.poly(q, [[-8, 24], [-9, 10], [-5, 5], [2, 4], [8, 7], [9, 20], [7, 23], [6, 11], [1, 9], [-5, 12], [-6, 22]], hair); k.line(q, [[-6, 7], [2, 5], [7, 8]], fair) })
    before(p, q => fan(q, [-4, 42], [[-20, 36], [-22, 18], [-10, 25], [0, 33]], bronze)); before(p, q => k.orb(q, 9, 34, 6, 5, gold)); before(p, q => k.orb(q, -19, 32, 4, 5, gold)); k.line(p, [[6, 33], [9, 31], [12, 34], [9, 37], [6, 34]], lit(gold, 0.65))
    arms()
  }, spark(p, view, step) {
    if (view === 'back') return
    const d = sink(step), side = view === 'side', cx = 50; for (const [u, v, w] of side ? [[10, 15, 5]] : [[-7, 15, 5], [2, 15, 5]]) { p.rect(cx + u, v + d, w, 1, WHITE); p.rect(cx + u + (side ? 3 : 1), v - 1 + d, 2, 3, WHITE) }
  } },

  /** A giant like polished metal, silver and violet, with a bull's horns and long hair: a rope round his waist, jagged greaves on bare legs, and an axe of ice on a twisted shaft, held across him. */
  frostTitan: { w: 112, h: 100, body: 38, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = side ? 50 : 56 - e * 6, foot = 98, s = legs(step), d = sink(step), k = about(cx, e, d)
    const skin: Tones = [hex('#e4ebff'), hex('#8f9bd0'), hex('#51508c')], line = hex('#39366a'), horn = hex('#59505a'), hair = hex('#8b6a5c'), strand = hex('#b8988a'), cloth = hex('#6e5350'), rope = hex('#c9ab86'), knot = hex('#8a6b50'), mail = hex('#3f3c66'), ice = hex('#a9c9f4'), cold = hex('#f2f9ff')
    const wave = (i: number) => Math.sin(step * 1.57 + i * 1.4) * 1.4
    const leg = (q: Pixels, x: number, x1: number, lift: number, t: number) => {
      const f = foot - lift, m = (x + x1) / 2 + (side ? 3 : 0), kn = 77 - lift * 0.6, c = dimmer(skin, t), o = side ? 1 : x1 < cx ? -1 : 1
      flesh(q, [[x, 58 + d], [m, kn - 7], [m, kn]], [15, 13, 9], c); flesh(q, [[m, kn], [x1 - (side ? 1 : 0), kn + 8], [x1, f - 4]], [9, 10, 6.5], c)
      q.poly([[m - 5, kn + 3], [m - 6, kn - 5], [m - 2, kn - 1], [m + 1, kn - 6], [m + 3, kn - 1], [m + 7, kn - 4], [m + 5, kn + 4], [x1 + 7 * o, kn + 7], [x1 + 4 * o, kn + 10], [x1 + 1, f - 5], [x1 - 3, kn + 9]], lit(mail, t)); q.line(m - 3, kn + 1, x1, kn + 9, lit(hex('#8d88c4'), t))
      const l = side ? x1 - 4 : x1 - 5; q.poly([[l + 1, f - 5], [l + 8, f - 5], [l + (side ? 15 : 11), f - 1], [l + (side ? 15 : 11), f], [l, f]], shade(c, l, 12)); for (const u of side ? [11, 13] : [3, 5, 8]) q.rect(l + u, f - 2, 1, 2, lit(line, t))
    }
    const horns = (q: Pixels, t: number) => { for (const o of side ? [1] : [-1, 1]) { const pts: Pt[] = side ? [[1, 8], [5, 11], [12, 10], [15, 5], [13, 2]] : [[o * 6, 9], [o * 13, 14], [o * 20, 13], [o * 23, 7], [o * 20, 3]]; k.flesh(q, pts, side ? [5, 5, 4.4, 3, 1.4] : [6.5, 6, 5, 3.4, 1.4], tones(horn, t)); for (let i = 1; i < 4; i++) { const [u, v] = pts[i]; k.line(q, [[u, v - 2], [u, v + 1]], lit(horn, 0.5)) } } }
    const axe = (q: Pixels, a: Pt, b: Pt) => {
      const A = k.at(a), B = k.at(b), g = along(A, B), n = Math.hypot(B[0] - A[0], B[1] - A[1]), o = e
      limb(q, [A, B], [3.6, 3.6], hex('#6a668f')); for (let t = 14; t < n - 2; t += 3) { const x = g(t, -2), y = g(t + 2, 2); q.line(x[0], x[1], y[0], y[1], t % 2 ? hex('#3b3859') : hex('#a9a6cf')) }
      q.poly([g(-2, -3.2), g(-2, 3.2), g(13, 2.6), g(13, -2.6)], hex('#3a3148')); for (const t of [2, 6, 10]) { const x = g(t, -2), y = g(t + 1, 2); q.line(x[0], x[1], y[0], y[1], hex('#75688a')) }
      // A wide blade with its edge below, and a crest of icicles on top.
      q.poly([g(n - 9, -2), g(n - 7, -7), g(n - 4, -5), g(n + 1, -14 * o), g(n + 3, -7), g(n + 9, -13 * o), g(n + 9, -5), g(n + 17, -6 * o), g(n + 12, 1), g(n - 4, 4)], hex('#6f74b8'))
      q.poly([g(n - 10, 1 * o), g(n - 2, -3 * o), g(n + 8, -5 * o), g(n + 20, -3 * o), g(n + 16, 7 * o), g(n + 7, 13 * o), g(n - 5, 13 * o), g(n - 12, 9 * o), g(n - 7, 6 * o)], ice)
      q.poly([g(n + 20, -3 * o), g(n + 16, 7 * o), g(n + 7, 13 * o), g(n - 5, 13 * o), g(n - 12, 9 * o), g(n - 4, 9 * o), g(n + 6, 8.5 * o), g(n + 13, 4 * o)], cold); const x = g(n - 5, 1 * o), y = g(n + 9, 0); q.line(x[0], x[1], y[0], y[1], hex('#7f9ad8'))
    }
    const fist = (q: Pixels, u: number, v: number, t = 1) => { k.orb(q, u, v, 4.6, 4.4, lit(skin[1], t)); for (const i of [-2, 0, 2]) k.rect(q, u - 3, v + i, 6, 1, lit(line, t * 1.15)) }
    const girdle = (q: Pixels, w: number) => { for (const [v, t] of [[53, 1], [56, 0.9], [59, 0.78]]) { k.line(q, [[-w, v - 1], [0, v + 1], [w - 1, v - 1]], lit(rope, t), 2); k.line(q, [[-w, v], [0, v + 2], [w - 1, v]], lit(rope, t * 0.85)); for (let u = -w + 1; u < w; u += 4) k.rect(q, u, v, 1, 2, knot) } }
    const tassel = (q: Pixels, u: number, v: number) => { for (const [a, l] of [[0, 16], [4, 12]]) { k.line(q, [[u + a, v], [u + a + 2, v + l * 0.5], [u + a + wave(a) + 1, v + l]], rope, 2); k.rect(q, u + a + wave(a), v + l - 1, 3, 3, knot); k.rect(q, u + a + 1, v + l * 0.5, 3, 2, knot) } }
    const mane = (q: Pixels, u: number, v: number, long: number, n: number) => { for (let i = 0; i < n; i++) k.limb(q, [[u + i * 3, v], [u + i * 3.6 + 1, v + long * 0.5 + wave(i) * 0.5], [u + i * 4 + wave(i) + 2, v + long - (i % 2) * 4]], [5, 5, 1.5], i % 2 ? hair : i % 4 ? strand : lit(hair, 0.75)) }
    if (side) {
      before(p, q => { k.flesh(q, [[4, 32], [15, 42], [25, 34]], [11, 9, 7], dimmer(skin, 0.72)) })
      before(p, q => leg(q, cx, cx - 2 - s * 9, s < 0 ? 3 : 0, 0.72)); before(p, q => leg(q, cx, cx + 1 + s * 9, s > 0 ? 3 : 0, 1))
      before(p, q => { k.poly(q, [[-10, 55], [9, 55], [11 + s, 67], [6, 64], [2 + s, 69], [-4, 64], [-10 + s, 68]], shade(tones(cloth), cx - 10, 20)) })
      before(p, q => { k.poly(q, [[-12, 27], [-4, 23], [8, 25], [14, 33], [13, 41], [9, 47], [9, 57], [-8, 57], [-9, 47], [-14, 37]], shade(skin, cx - 14, 36)); k.line(q, [[13, 41], [5, 43], [2, 38]], line); for (const v of [47, 51]) k.line(q, [[4, v], [9, v]], line) }); before(p, q => girdle(q, 10)); before(p, q => tassel(q, -6, 59))
      before(p, q => mane(q, -12, 12, 26, 4)); before(p, q => { k.poly(q, [[-6, 6], [0, 3], [8, 5], [10, 10], [11, 14], [13, 18], [11, 19], [11, 23], [8, 26], [-2, 26], [-6, 18]], shade(skin, cx - 9, 24)); k.rect(q, 6, 14, 5, 1, line); k.rect(q, 7, 15, 4, 2, cold); k.rect(q, 9, 15, 1, 2, line); k.rect(q, 8, 22, 3, 1, line); k.line(q, [[2, 20], [5, 24]], skin[2]); k.poly(q, [[-8, 22], [-7, 7], [0, 2], [6, 3], [2, 8], [0, 18], [-2, 24]], hair); k.line(q, [[-5, 8], [-5, 20]], strand) }); before(p, q => horns(q, 1))
      before(p, q => axe(q, [-2, 68], [39, 21])); before(p, q => fist(q, 26, 36, 0.8)); before(p, q => { k.flesh(q, [[-4, 34], [-7, 46 + s], [5, 58]], [13, 10, 7], skin) }); before(p, q => fist(q, 7, 58)); return
    }
    const l = s > 0 ? 3 : 0, r = s < 0 ? 3 : 0
    const arm = (o: number) => before(p, q => (o < 0 ? k.flesh(q, [[-20, 32], [-27, 45], [-28, 57]], [14, 11, 7], back ? dimmer(skin, 0.9) : skin) : k.flesh(q, [[20, 32], [31, 44], [27, 33]], [14, 11, 8], back ? skin : dimmer(skin, 0.92))))
    if (back) { before(p, q => axe(q, [-40, 67], [36, 24])); fist(p, -28, 60); fist(p, 26, 31); arm(-1); arm(1) } else before(p, q => mane(q, -13, 12, 27, 8))
    before(p, q => leg(q, k.at([-8, 0])[0], k.at([-13, 0])[0], l, back ? 0.84 : 1)); before(p, q => leg(q, k.at([8, 0])[0], k.at([13, 0])[0], r, back ? 1 : 0.84))
    before(p, q => { k.poly(q, [[-16, 55], [16, 55], [18 + s, 64], [12, 62], [9 + s, 66], [4, 64], [0 + s, 75], [-4, 65], [-10 + s, 66], [-13, 62], [-18 + s, 65]], shade(tones(cloth), cx - 17, 34)); k.line(q, [[-3, 60], [0, 72]], lit(cloth, 0.6)) })
    before(p, q => {
      k.poly(q, [[-25, 31], [-17, 25], [17, 25], [25, 31], [21, 42], [15, 50], [15, 58], [-15, 58], [-15, 50], [-21, 42]], shade(skin, cx - 23, 46))
      if (back) { k.line(q, [[0, 27], [0, 54]], line); for (const o of [-1, 1]) { k.line(q, [[o * 17, 31], [o * 8, 42], [o * 15, 46]], line); k.line(q, [[o * 2, 44], [o * 3, 53]], skin[0]) } return }
      for (const o of [-1, 1]) { k.orb(q, o * 9, 35, 9, 6, skin[1]); k.oval(q, o * 9 - 3, 32, 3.5, 1.4, skin[0]); k.line(q, [[o * 17, 39], [o * 9, 42], [o * 1, 40]], line); for (const v of [44, 48, 52]) { k.rect(q, o > 0 ? 1 : -6, v, 5, 3, v === 44 ? skin[0] : skin[1]); k.line(q, [[o * 1, v + 3], [o * 6, v + 3]], line) } k.line(q, [[o * 9, 44], [o * 11, 52]], skin[2]) } k.line(q, [[0, 30], [0, 54]], line)
    })
    before(p, q => girdle(q, 16)); before(p, q => tassel(q, 13, 59))
    if (back) { before(p, q => horns(q, 0.85)); before(p, q => { k.orb(q, 0, 13, 9, 10, hair); mane(q, -14, 11, 30, 8); k.line(q, [[-3, 5], [-4, 20]], strand); k.line(q, [[3, 5], [4, 20]], lit(hair, 0.7)) }); return }
    arm(1); before(p, q => horns(q, 1)); before(p, q => {
      k.poly(q, [[-7, 6], [-4, 3], [4, 3], [7, 6], [8, 16], [5, 24], [2, 27], [-2, 27], [-5, 24], [-8, 16]], shade(skin, cx - 9, 18)); k.line(q, [[-6, 12], [-1, 14]], line); k.line(q, [[6, 12], [1, 14]], line); k.rect(q, -6, 14, 4, 2, cold); k.rect(q, 2, 14, 4, 2, cold); k.rect(q, -4, 14, 1, 2, line); k.rect(q, 3, 14, 1, 2, line)
      k.rect(q, -1, 14, 2, 6, skin[0]); k.rect(q, -2, 19, 4, 1, line); k.rect(q, -3, 22, 6, 1, line); k.poly(q, [[-8, 12], [-8, 6], [-4, 2], [4, 2], [8, 6], [8, 12], [5, 7], [0, 5], [-5, 7]], hair); k.line(q, [[-4, 3], [3, 3]], strand); k.line(q, [[-6, 18], [-4, 23]], skin[0])
    }); before(p, q => axe(q, [-40, 67], [36, 24])); arm(-1); before(p, q => fist(q, -27, 59)); before(p, q => { k.flesh(q, [[31, 44], [27, 33]], [10, 8], dimmer(skin, 0.95)) }); before(p, q => fist(q, 26, 30))
  }, spark(p, view, step) {
    // Light running over the metal of him.
    if (view === 'side') { const [x, y] = [[92, 20], [44, 30], [98, 28], [58, 90]][step]; p.rect(x - 1, y, 3, 1, WHITE); p.rect(x, y - 1, 1, 3, WHITE); return }
    const e = view === 'back' ? -1 : 1, cx = 56 - e * 6, [x, y] = [[46, 22], [-13, 31], [43, 30], [-11, 66]][step]; p.rect(cx + e * x - 2, y, 5, 1, WHITE); p.rect(cx + e * x, y - 2, 1, 5, WHITE)
  } },

  /** A dead giant in a dented helm with one green eye: scraps of black hide over his shoulders, a great notched cleaver, and his own belly full of small corpses climbing out. */
  graveTitan: { w: 108, h: 100, body: 38, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = side ? 48 : 54 + e * 4, foot = 98, s = legs(step), d = sink(step), k = about(cx, e, d)
    const skin = tones(hex('#929b7c')), line = hex('#40453a'), hide = tones(hex('#5a574b')), black = hex('#2b2b28'), iron = tones(hex('#6d6c62')), dead = hex('#c9d0ae'), rust = hex('#75715f')
    const swing = (i: number) => Math.sin(step * 1.57 + i * 1.7) * 1.5
    // A small corpse: a skull of a head, a thin body, and arms that want out.
    const corpse = (q: Pixels, u: number, v: number, arms: Pt[][], t = 1) => { const c = lit(dead, t); for (const a of arms) k.line(q, [[u, v + 3], ...a.map(([x, y]) => [u + x, v + y] as Pt)], lit(c, 0.88), 2); k.oval(q, u, v, 3.1, 3.3, c); k.rect(q, u - 2, v - 1, 1, 2, INK); k.rect(q, u + 1, v - 1, 1, 2, INK); k.rect(q, u - 1, v + 2, 2, 1, line) }
    const climber = (q: Pixels, u: number, v: number, i: number, long = 9) => { const w = swing(i); k.limb(q, [[u, v], [u + w * 0.5 + 1, v + 6]], [3.6, 3], lit(dead, 0.84)); for (const a of [-1, 1]) { k.line(q, [[u, v], [u + a * 2, v - 4], [u + a, v - 7]], dead, 2); k.line(q, [[u + w * 0.5 + 1, v + 6], [u + a * 2 + w, v + 9], [u + a * 2 + w * 1.5 + 2, v + long + 3]], lit(dead, 0.75), 2) } k.oval(q, u + 1, v - 2, 2.8, 2.8, dead); k.rect(q, u, v - 3, 1, 2, INK); k.rect(q, u + 2, v - 3, 1, 2, INK) }
    const cleaver = (q: Pixels, a: Pt, b: Pt) => {
      const A = k.at(a), B = k.at(b), g = along(A, B), n = Math.hypot(B[0] - A[0], B[1] - A[1]), o = e
      limb(q, [g(-7, 0), g(4, 0)], [3.4, 3.4], black); q.poly([g(4, -5), g(7, -5), g(7, 6), g(4, 6)], rust)
      const rim: Pt[] = [g(7, 3 * o), g(16, 4 * o), g(28, 3 * o), g(40, 4 * o), g(n, 9 * o), g(n - 6, -2 * o), g(40, -7 * o), g(36, -5 * o), g(34, -9 * o), g(28, -7 * o), g(25, -9.5 * o), g(20, -6 * o), g(17, -7 * o), g(7, -3 * o)]
      q.poly(rim, rust); q.poly([g(8, 2.4 * o), g(28, 2 * o), g(40, 3 * o), g(n - 2, 7.5 * o), g(40, -1 * o), g(26, -2 * o), g(8, -0.5 * o)], lit(rust, 0.66))
      const E: Pt[] = [g(n - 6, -2 * o), g(40, -7 * o), g(36, -5 * o), g(34, -9 * o), g(28, -7 * o), g(25, -9.5 * o), g(20, -6 * o), g(17, -7 * o)]; E.forEach((x, i) => { if (i) q.line(E[i - 1][0], E[i - 1][1], x[0], x[1], hex('#c8c6b0')) })
    }
    const leg = (q: Pixels, x: number, x1: number, lift: number, bare: boolean, t: number) => {
      const f = foot - lift, m = (x + x1) / 2 + (side ? 3 : 0), kn = 78 - lift * 0.6, c = dimmer(bare ? skin : hide, t)
      flesh(q, [[x, 60 + d], [m, kn - 6], [m, kn]], [17, 16, 11], c); flesh(q, [[m, kn], [x1, kn + 8], [x1, f - 3]], [11, 11, 9], dimmer(hide, t * 0.9)); if (bare) { q.ellipse(m, kn - 1, 6, 5.5, ball(lit(skin[1], t), m, kn - 1, 6, 5.5)); q.line(m - 3, kn + 1, m + 2, kn + 2, lit(line, t)) } for (const v of [7, 12]) { q.line(x1 - 5, kn + v, x1 + 5, kn + v - 2, lit(black, t)) }
      const l = side ? x1 - 6 : x1 - 7; q.poly([[l + 2, f - 5], [l + 12, f - 5], [l + (side ? 18 : 14), f], [l, f]], shade(dimmer(hide, t), l, 16)); if (!bare) for (const u of [-5, 0, 5]) q.poly([[m + u - 2, kn - 8], [m + u + 2, kn - 8], [m + u, kn + 1]], lit(hide[2], t))
    }
    // Layer over layer of torn hide, ragged at the hem.
    const rags = (q: Pixels, u: number, v: number, w: number, dir: number, t = 1) => { for (let i = 3; i >= 0; i--) { const a = w * (0.5 + i * 0.18), y = v + i * 4.6, pts: Pt[] = [[u - a * 0.9, y - 5], [u, y - 7], [u + a * 0.9, y - 5]]; for (let j = 0; j <= 6; j++) pts.push([u + dir * i * 0.9 + a * (1 - j / 3), y + (j % 2 ? 1 : 6) + (j + i) % 2]); k.poly(q, pts, lit(hide[1], t * [1.16, 0.84, 1.05, 0.72][i])); k.line(q, [[u - a * 0.7, y - 4], [u, y - 6], [u + a * 0.5, y - 5]], lit(hide[0], t)) } }
    const helm = (q: Pixels) => {
      if (side) { k.poly(q, [[-7, 24], [-8, 10], [-3, 3], [5, 3], [11, 8], [13, 15], [13, 22], [9, 28], [2, 30], [-5, 28]], shade(iron, cx - 8, 24)); k.line(q, [[-7, 12], [3, 9], [12, 11]], black); k.line(q, [[3, 9], [1, 3]], black); k.line(q, [[2, 12], [4, 20], [1, 27]], black); k.rect(q, 7, 13, 5, 3, INK); for (const v of [20, 23, 26]) k.line(q, [[7, v], [12, v - 1]], black); k.line(q, [[-4, 7], [0, 5]], iron[0]); return }
      k.poly(q, [[-9, 24], [-10, 11], [-6, 4], [0, 2], [6, 4], [10, 11], [9, 24], [4, 30], [-4, 30]], shade(iron, cx - 10, 20)); k.line(q, [[-9, 11], [0, 9], [9, 11]], black); k.line(q, [[0, 2], [0, 9]], black); k.line(q, [[-5, 7], [-3, 5]], iron[0])
      if (back) { k.line(q, [[-4, 11], [-5, 26]], black); k.line(q, [[5, 11], [5, 26]], black); k.line(q, [[-8, 19], [8, 19]], black); return }
      k.rect(q, -7, 12, 5, 4, INK); k.rect(q, 2, 13, 5, 2, INK); k.poly(q, [[-2, 11], [2, 11], [1, 20], [-1, 20]], iron[0]); k.line(q, [[-9, 18], [-3, 20], [-4, 28]], black); k.line(q, [[9, 18], [3, 20], [4, 28]], black); for (const u of [-2, 0, 2]) k.rect(q, u, 22, 1, 5, black); k.line(q, [[5, 5], [8, 10]], black)
    }
    const spiky = (q: Pixels, a: Pt, b: Pt, t = 1) => { const g = along(k.at(a), k.at(b)), n = Math.hypot(a[0] - b[0], a[1] - b[1]), o = e; for (let i = 0; i < 4; i++) q.poly([g(i * n / 4, -3 * o), g(i * n / 4 + 5, -3 * o), g(i * n / 4 - 2, -9.5 * o)], lit(hide[0], t)); limb(q, [k.at(a), k.at(b)], [11, 9], shade(dimmer(hide, t), Math.min(k.at(a)[0], k.at(b)[0]) - 5, 12)); for (const i of [3, 7, 11]) { const x = g(i, -4), y = g(i + 2, 4); q.line(x[0], x[1], y[0], y[1], black) } }
    const claw = (q: Pixels, u: number, v: number, t = 1) => { k.orb(q, u, v, 4.6, 4.4, lit(hide[1], t)); for (const i of [-4, -1, 2, 5]) k.line(q, [[u + i * 0.8, v + 2], [u + i, v + 7], [u + i * 0.8 - 1, v + 11]], lit(i % 2 ? hide[1] : hide[0], t), 2) }
    const fist = (q: Pixels, u: number, v: number) => { k.orb(q, u, v, 4.8, 4.5, skin[1]); for (const i of [-2, 0, 2]) k.rect(q, u - 3, v + i, 6, 1, line) }
    const belt = (q: Pixels, l: number, r: number) => { k.rect(q, l, 55, r - l, 7, black); k.rect(q, l, 55, r - l, 1, iron[1]); for (let u = l + 2; u < r - 1; u += 4) { k.rect(q, u, 57, 2, 1, iron[0]); k.rect(q, u + 1, 59, 1, 1, iron[1]) } for (let u = l, i = 0; u < r - 2; u += 5, i++) if (side || u < 2 || u > 15) k.poly(q, [[u, 62], [u + 5, 62], [u + 2 + swing(i) * 0.6, 69 + (i % 3) * 3]], i % 2 ? hide[1] : hide[2]) }
    if (side) {
      before(p, q => { k.flesh(q, [[2, 34], [10 - s * 3, 46]], [13, 10], dimmer(hide, 0.75)); spiky(q, [11 - s * 3, 46], [20 - s * 5, 56], 0.75) }); before(p, q => claw(q, 21 - s * 5, 59, 0.75))
      before(p, q => leg(q, cx, cx - 2 - s * 9, s < 0 ? 3 : 0, true, 0.75)); before(p, q => leg(q, cx, cx + 1 + s * 9, s > 0 ? 3 : 0, false, 1))
      before(p, q => { k.poly(q, [[-15, 32], [-6, 24], [8, 26], [15, 33], [17, 46], [13, 58], [-11, 58], [-15, 44]], shade(skin, cx - 15, 32)); k.line(q, [[14, 39], [6, 40], [3, 36]], line) }); before(p, q => { corpse(q, 16, 42, [[[6, 1 + swing(1)], [8, -2 + swing(1)]]]); corpse(q, 11, 48, [[[7, 3], [11, 1 + swing(2)]]], 0.88); corpse(q, 16, 52, [[[5, 4], [7, 7 + swing(3)]]]) })
      before(p, q => belt(q, -12, 15)); before(p, q => climber(q, 9, 72, 1)); before(p, q => helm(q)); before(p, q => rags(q, -5, 30, 15, -1))
      before(p, q => cleaver(q, [15 + s * 3, 66], [50 + s * 2, 25])); before(p, q => { k.flesh(q, [[-5, 40], [-5 + s, 50], [12 + s * 3, 64]], [12, 11, 8], skin) }); before(p, q => fist(q, 15 + s * 3, 64)); before(p, q => rags(q, -5, 30, 13, -1)); return
    }
    const l = s > 0 ? 3 : 0, r = s < 0 ? 3 : 0
    const sword = () => before(p, q => cleaver(q, [-28, 66 - s * 2], [-45, 12 - s * 2]))
    if (back) sword()
    before(p, q => leg(q, k.at([-10, 0])[0], k.at([-12, 0])[0], l, false, back ? 0.9 : 1)); before(p, q => leg(q, k.at([9, 0])[0], k.at([11, 0])[0], r, true, back ? 1 : 0.95))
    before(p, q => { k.poly(q, [[-24, 32], [-14, 25], [14, 25], [24, 32], [22, 44], [17, 58], [-17, 58], [-22, 44]], shade(skin, cx - 24, 48)); if (back) { k.line(q, [[0, 28], [0, 54]], line); return } k.line(q, [[-18, 36], [-9, 39], [0, 35], [9, 39], [18, 36]], line); k.oval(q, -10, 33, 5, 2, skin[0]); k.oval(q, 0, 47, 14, 9.5, hex('#2c3027')) })
    before(p, q => belt(q, -18, 18))
    before(p, q => { k.flesh(q, [[22, 36], [28, 47 + s]], [13, 10], hide); spiky(q, [29, 46 + s], [32, 59 + s * 2], back ? 1 : 0.95) }); before(p, q => claw(q, 32, 62 + s * 2)); before(p, q => climber(q, 32, 79 + s * 2, 2, 8)); before(p, q => climber(q, 15, 73, 0))
    if (!back) sword(); before(p, q => k.flesh(q, [[-22, 36], [-28, 48 - s], [-29, 62 - s * 2]], [13, 12, 8], skin)); before(p, q => fist(q, -29, 64 - s * 2))
    if (back) before(p, q => rags(q, 0, 32, 26, 0, 0.9)); before(p, q => rags(q, -24, 30, 10.5, -1)); before(p, q => rags(q, 24, 29, 13, 1, 0.94)); before(p, q => helm(q))
    if (!back) {
      for (const [u, v, a, t] of [[-3, 38, [[[-4, 3], [-9, 0 + swing(0)]], [[4, 3], [6, 6]]], 0.86], [6, 39, [[[5, 1], [9, -3 + swing(1)]], [[-3, 5]]], 1], [-10, 44, [[[-5, 3], [-8, 8 + swing(3)]], [[5, 5]]], 1.05], [12, 46, [[[5, 3], [8, 8 + swing(5)]]], 0.9], [1, 46, [[[6, 4], [10, 8 + swing(2)]], [[-6, 4], [-9, 8]]], 1.1], [-5, 53, [[[-7, 2], [-12, 6 + swing(4)]], [[6, 3], [8, 8 + swing(6)]]], 1]] as [number, number, Pt[][], number][]) before(p, q => corpse(q, u, v, a, t))
    }
  }, spark(p, view, step) {
    const d = sink(step), side = view === 'side', e = view === 'back' ? -1 : 1, cx = side ? 48 : 54 + e * 4, green = hex('#45f79a'), pale = hex('#c6ffdf')
    if (view === 'front') { p.rect(cx - 6, 12 + d, 3, 3, green); p.rect(cx - 7, 13 + d, 5, 1, green); p.rect(cx - 5, 13 + d, 1, 1, WHITE); p.rect(cx - 10 + step % 2, 13 + d, 2, 1, hex('#2fae6c')) }
    if (side) { p.rect(cx + 8, 13 + d, 4, 3, green); p.rect(cx + 9, 14 + d, 2, 1, WHITE); p.rect(cx + 14, 14 + d, 2, 1, hex('#2fae6c')) }
    // Thin green lightning that strikes down into him.
    for (const [u, v, n] of side ? [[-14, 26, 0], [-4, 22, 1]] : [[-20, 24, 0], [15, 22, 1], [26, 26, 2]]) { if ((step + n) % 4 === 3) continue; let x = cx + e * u + 4; for (let y = 2; y < v + d; y++) { if ((y * 7 + step * 5 + n * 3) % 5 === 0) x += (y + step + n) % 2 ? 1 : -1; if ((y * 3 + step) % 11 === 0) x -= 1; p.set(x, y, y % 4 ? green : pale) } }
  } },

  /** Up to the waist in lava between black rocks: a bald dark head with burning eyes and a beard that is a waterfall of fire, one fist on the stone, and a flail of red-hot chains swung over the other shoulder. */
  infernoTitan: { w: 120, h: 100, body: 38, glow: 0.3, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = side ? 56 : 60 - e * 4, s = legs(step), d = sink(step) * 2 + 4, k = about(cx, e, d), g = about(cx, e, 4)
    const skin: Tones = [hex('#f08a3c'), hex('#a8482c'), hex('#5a2733')], ash: Tones = [hex('#a98a98'), hex('#7c5058'), hex('#4b2936')], line = hex('#4a1a20'), rock = hex('#37262b'), face = hex('#5c2a24'), red = hex('#e8481c'), orange = hex('#ff8a1e'), yellow = hex('#ffd52e'), hot = hex('#fff6a0'), wood = hex('#7a5348')
    const lick = (i: number) => Math.sin(step * 1.57 + i * 2.1) * 2
    const lava = (q: Pixels, l: number, r: number, top: number) => { const pts: Pt[] = [[l, 94]]; for (let i = 0; i <= 10; i++) pts.push([l + ((r - l) * i) / 10, top + (i % 2 ? 0 : 3) + lick(i) * 0.7]); pts.push([r, 94]); g.poly(q, pts, (x, y) => { const w = (x * 5 + y * 3 + step * 7) % 23; return y < top + 7 ? orange : w < 2 ? hot : w < 15 ? yellow : orange }) }
    const stone = (q: Pixels, pts: Pt[]) => { g.poly(q, pts, (x, y) => ((x * 11 + y * y * 7) % 61 < 2 ? lit(rock, 1.5) : (x - y * 0.6 + 90) % 17 < 5 ? lit(rock, 0.72) : rock)); for (let i = 1; i < pts.length - 2; i++) g.line(q, [pts[i], pts[i + 1]], lit(hex('#8a4a38'), 0.9)) }
    const fist = (q: Pixels, u: number, v: number, c: Tones) => { k.orb(q, u, v, 6.4, 5, c[1]); for (const i of [-3, 0, 3]) k.line(q, [[u + i, v - 1], [u + i, v + 4]], line); k.line(q, [[u - 4, v - 3], [u + 3, v - 4]], c[0]) }
    const chain = (q: Pixels, a: Pt, b: Pt, i: number) => { const m: Pt = [(a[0] + b[0]) / 2 + 5, (a[1] + b[1]) / 2 + 3]; for (let j = 0; j <= 10; j++) { const t = j / 10, u = (1 - t) ** 2 * a[0] + 2 * t * (1 - t) * m[0] + t * t * b[0] + lick(i) * t * 1.2, v = (1 - t) ** 2 * a[1] + 2 * t * (1 - t) * m[1] + t * t * b[1]; if (j % 2) k.rect(q, u, v - 1, 2, 4, orange); else { k.oval(q, u + 1, v + 0.5, 2.3, 2.3, red); k.rect(q, u, v, 2, 1, hex('#5c1a14')) } } }
    const flail = (q: Pixels, a: Pt, b: Pt, ends: Pt[]) => { ends.forEach((x, i) => chain(q, b, x, i)); k.limb(q, [a, b], [5, 5], wood); k.line(q, [[a[0] + 1, a[1] - 1], [b[0], b[1] - 2]], lit(wood, 1.35)); k.orb(q, b[0], b[1], 4.6, 4.6, hex('#8a2f22')) }
    // Two curtains of fire that run together under the chin.
    const beard = (q: Pixels, t: number, rim: Pt[], f: RGB) => { const c = rim.reduce((a, b) => [a[0] + b[0] / rim.length, a[1] + b[1] / rim.length], [0, 0]); k.poly(q, rim.map(([u, v], i) => [c[0] + (u - c[0]) * t, c[1] + (v - c[1]) * t + (i % 2 ? lick(i) : 0)] as Pt), f) }
    const eyes = (q: Pixels, at: number[]) => { for (const u of at) { k.rect(q, u, 20, 4, 2, yellow); k.rect(q, u + 1, 20, 2, 1, hot) } }
    if (side) {
      before(p, q => lava(q, -36, 44, 76))
      before(p, q => flail(q, [-10, 8], [36, 16], [[28, 62], [36, 66], [44, 60]])); before(p, q => { k.flesh(q, [[2, 30], [14, 22], [27, 15]], [15, 12, 9], dimmer(skin, 0.8)) }); before(p, q => fist(q, 28, 14, dimmer(skin, 0.85)))
      before(p, q => { k.poly(q, [[-27, 88], [-29, 62], [-25, 42], [-14, 28], [2, 24], [14, 32], [16, 46], [10, 62], [8, 88]], (x, y) => { const t = x - cx + (y - 50) * 0.15; return t < -18 ? ash[0] : t < -6 ? ash[1] : t < 4 ? skin[1] : t < 9 ? orange : yellow }); k.line(q, [[-22, 48], [-12, 52], [-6, 64]], line); k.line(q, [[-24, 62], [-12, 66]], line) })
      before(p, q => { const r: Pt[] = [[3, 12], [8, 8], [20, 20], [30, 32], [30, 44], [27, 54], [24, 66], [21, 56], [15, 50], [12, 40], [6, 32], [2, 22]]; beard(q, 1, r, orange); beard(q, 0.78, r, yellow); beard(q, 0.42, r, hot) })
      before(p, q => { k.poly(q, [[6, 24], [5, 13], [10, 7], [19, 6], [26, 10], [28, 17], [31, 24], [28, 26], [28, 32], [24, 35], [15, 32]], (x, y) => (y < d + 11 && x < cx + 20 ? hex('#8f4a38') : x < cx + 12 ? hex('#7a3424') : face)); k.rect(q, 21, 18, 8, 1, INK); eyes(q, [23]); k.line(q, [[23, 29], [28, 29]], INK); k.rect(q, 25, 30, 3, 1, orange); k.line(q, [[11, 9], [17, 7]], hex('#c07a5c')) }); k.limb(p, [[5, 6 + lick(1) * 0.5], [6, 12], [9, 22], [15, 33], [22, 40]], [1.5, 4, 7, 9, 7], orange); k.limb(p, [[6, 13], [9, 23], [15, 34], [22, 42]], [1.5, 4, 6, 5], yellow)
      before(p, q => stone(q, [[22, 94], [24, 82], [32, 76], [42, 78], [48, 86], [50, 94]])); before(p, q => stone(q, [[-46, 94], [-42, 80], [-30, 78], [-20, 84], [-8, 82], [0, 74], [14, 72], [22, 80], [26, 94]])); before(p, q => k.flesh(q, [[-12, 38], [-16 - s, 54], [6, 68]], [19, 15, 10], ash)); k.limb(p, [[-10, 62], [3, 70]], [2, 2], skin[0]); before(p, q => fist(q, 9, 70, ash)); return
    }
    before(p, q => lava(q, -50, 50, 74))
    const arms = () => {
      const planted = () => { before(p, q => k.flesh(q, [[-27, 34], [-41 - s, 48], [-34, 66]], [19, 15, 11], ash)); if (!back) k.limb(p, [[-36 - s, 52], [-31, 64]], [2, 2], skin[0]); before(p, q => fist(q, -32, 69, ash)) }
      const swung = () => { before(p, q => flail(q, [14, 8], [50, 30 + s], [[26, 64], [36, 71], [46, 70]])); before(p, q => { k.flesh(q, [[25, 32], [39, 30], [42, 20]], [17, 12, 9], back ? ash : skin) }); before(p, q => fist(q, 40, 18, back ? ash : skin)) }
      swung(); planted()
    }
    if (back) arms()
    before(p, q => {
      k.poly(q, [[-22, 88], [-24, 60], [-33, 42], [-30, 30], [-14, 22], [14, 22], [30, 28], [33, 40], [24, 60], [22, 88]], (x, y) => { const t = (x - cx) / 32; return back ? (t < -0.5 ? ash[0] : t > 0.5 ? ash[2] : ash[1]) : Math.abs(t) < 0.35 && y > 40 ? orange : Math.abs(t) < 0.55 && y > 34 ? skin[0] : t < -0.6 ? ash[1] : skin[1] })
      if (back) { k.line(q, [[0, 28], [0, 80]], line, 2); for (const o of [-1, 1]) { k.line(q, [[o * 26, 34], [o * 10, 46], [o * 18, 56]], line); k.line(q, [[o * 4, 52], [o * 6, 72]], ash[0]); k.line(q, [[o * 22, 60], [o * 12, 66]], line) } } else for (const o of [-1, 1]) { k.line(q, [[o * 28, 46], [o * 18, 50], [o * 10, 47]], line); for (const v of [57, 64]) k.line(q, [[o * 20, v], [o * 11, v + 2]], red) }
    })
    const rim: Pt[] = [[0, 8], [-4, -1], [-7, 8], [-10, 0], [-13, 14], [-18, 20], [-15, 27], [-17, 36], [-13, 46], [-10, 56], [-5, 58], [0, 76], [5, 60], [10, 54], [14, 44], [16, 34], [15, 26], [18, 17], [13, 13], [11, -1], [7, 7], [4, -2]]
    if (back) { before(p, q => { beard(q, 1, [[-7, 9], [-9, 0], [-13, 10], [-17, 8], [-16, 18], [-20, 22], [-15, 28], [-16, 38], [-8, 32], [0, 36], [8, 32], [16, 38], [15, 28], [20, 21], [16, 17], [17, 6], [12, 9], [8, -1], [4, 8], [0, 1]], orange); beard(q, 0.82, [[-7, 9], [-9, 2], [-13, 11], [-16, 10], [-15, 20], [-15, 30], [0, 34], [15, 30], [15, 20], [16, 9], [12, 10], [8, 1], [0, 3]], yellow) }); before(p, q => { k.orb(q, 0, 18, 11, 12.5, hex('#70382c')); k.oval(q, -3, 10, 4, 2, hex('#b0694e')); k.line(q, [[-5, 26], [5, 26]], line); k.line(q, [[-4, 29], [4, 29]], line) }); before(p, q => stone(q, [[-53, 94], [-50, 78], [-40, 73], [-26, 74], [-16, 84], [-8, 94]])); before(p, q => stone(q, [[2, 94], [14, 82], [28, 76], [44, 78], [53, 94]])); before(p, q => fist(q, -32, 70, ash)); return }
    swungBeard(p); arms(); before(p, q => stone(q, [[-53, 94], [-52, 80], [-42, 74], [-27, 73], [-16, 79], [-9, 94]])); before(p, q => stone(q, [[10, 94], [18, 83], [30, 77], [42, 78], [51, 85], [53, 94]])); before(p, q => stone(q, [[-5, 94], [-3, 89], [3, 88], [7, 94]])); before(p, q => fist(q, -32, 71, ash))
    function swungBeard(p: Pixels) {
      before(p, q => { beard(q, 1, rim, orange); beard(q, 0.8, rim, yellow) }); k.poly(p, [[-8, 36], [8, 36], [5, 50], [0, 64 + lick(1)], [-5, 50]], hot)
      before(p, q => { k.poly(q, [[-9, 22], [-10, 13], [-6, 6], [0, 4], [6, 6], [10, 13], [9, 22], [7, 32], [3, 36], [-3, 36], [-7, 32]], (x, y) => (x > cx + 5 ? lit(face, 0.75) : y < d + 10 || (y < d + 15 && x < cx - 3) ? hex('#7c3d30') : face)); k.oval(q, -3, 9, 3.5, 2, hex('#c07a5c')); k.line(q, [[-8, 17], [-2, 20]], INK, 1); k.line(q, [[8, 17], [2, 20]], INK, 1); eyes(q, [-7, 3]); k.rect(q, -1, 20, 2, 6, hex('#8a4632')); k.rect(q, -3, 26, 6, 2, INK); k.rect(q, -4, 30, 8, 3, INK); k.rect(q, -2, 31, 4, 1, orange) })
      for (const o of [-1, 1]) { k.limb(p, [[o * 8, 25], [o * 7, 32], [o * 4, 37]], [2, 4, 4], yellow) }
    }
  }, spark(p, view, step) {
    const side = view === 'side', e = view === 'back' ? -1 : 1, cx = side ? 56 : 60 - e * 4
    for (let i = 0; i < 12; i++) { const a = (step / 4 + i * 0.29) % 1, x = cx + e * (-44 + ((i * 37) % 88)) + Math.sin(a * 6 + i) * 2, y = 88 - a * (34 + (i % 4) * 11); if (y > 3) p.rect(x, y, a < 0.5 ? 2 : 1, a < 0.5 ? 2 : 1, a < 0.4 ? hex('#ffe96a') : a < 0.7 ? hex('#ff9a2a') : hex('#e2501e')) }
    if (side) return
    for (const o of [-1, 1]) for (let i = 0; i < 3; i++) { const t = (step + i) % 3; p.rect(cx + o * (11 + i), 13 + i * 7 - t * 2 + sink(step) * 2, 1, 3, hex('#fff6a0')) }
  } },

  /** The forest got up: a brown hulk overgrown with moss and leaves, wide horns like boughs, embers on its brow over dark eyes, a blue shelf of fungus at its throat, and one hand round a mossy tree. */
  primevalTitan: { w: 120, h: 100, body: 38, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = side ? 48 : 60, foot = 98, s = legs(step), d = sink(step), k = about(cx, e, d), g = about(cx, e, step === 1 ? -2 : 0)
    const bark = tones(hex('#8a6238')), dark = hex('#3d2b1c'), knee = tones(hex('#b0713f')), moss = hex('#6f8a35'), leaf = hex('#a3bf4e'), shadow = hex('#3f5526'), trunk = tones(hex('#57492f'))
    const sway = (i: number) => Math.sin(step * 1.57 + i * 1.9) * 1.3
    const leaves = (q: Pixels, u: number, v: number, w: number, h: number, n: number, seed = 0) => { for (let i = 0; i < n; i++) { const a = i * 2.4 + seed, r = Math.sqrt((i + 0.5) / n), x = u + Math.cos(a) * r * w, y = v + Math.sin(a) * r * h; k.oval(q, x, y, 3, 2.3, [moss, leaf, shadow, moss][i % 4]); if (i % 4 === 1) k.rect(q, x - 1, y - 1, 2, 1, hex('#d3e27c')) } }
    const fringe = (q: Pixels, pts: Pt[], long: number, seed = 0) => { for (let i = 1; i < pts.length; i++) for (let j = 0; j < 3; j++) { const t = j / 3, u = pts[i - 1][0] + (pts[i][0] - pts[i - 1][0]) * t, v = pts[i - 1][1] + (pts[i][1] - pts[i - 1][1]) * t, n = i * 3 + j + seed, l = long * (0.55 + ((n * 7) % 5) * 0.12); k.limb(q, [[u, v], [u + sway(n) * 0.7, v + l]], [3.6, 1.2], [moss, shadow, leaf][n % 3]) } }
    const knots = (q: Pixels, pts: Pt[]) => { for (const [u, v] of pts) { k.oval(q, u, v, 1.8, 1.5, dark); k.rect(q, u - 1, v - 2, 2, 1, bark[0]) } }
    const leg = (q: Pixels, x: number, kx: number, x1: number, lift: number, t: number) => {
      const f = foot - lift, ky = 74 - lift, c = dimmer(bark, t)
      flesh(q, [[x, 58 + d], [kx, ky]], [20, 17], c); flesh(q, [[kx, ky], [x1, f - 5]], [14, 11], c); q.ellipse(kx, ky, 7, 7, ball(lit(knee[1], t), kx, ky, 7, 7)); q.line(kx - 3, ky + 3, kx + 3, ky + 3, lit(dark, 1.3)); const l = side ? x1 - 6 : x1 - 8; q.poly([[l + 2, f - 5], [l + 13, f - 5], [l + (side ? 20 : 17), f], [l, f]], shade(c, l, 17)); for (const u of [4, 8, 12]) q.rect(l + u, f - 2, 1, 3, lit(dark, t)); q.ellipse(x1 - 3, f - 11, 2.6, 4, lit(moss, t)); q.ellipse(x1 - 4, f - 13, 1.5, 2, lit(leaf, t)); q.ellipse(x1 + 3, f - 17, 2, 3, lit(shadow, t))
    }
    const tree = (q: Pixels, u: number, t: number) => {
      const c = dimmer(trunk, t); g.flesh(q, [[u + 3, 92], [u - 1, 66], [u + 1, 40], [u - 2, 14]], [11, 8.5, 8, 7], c); g.poly(q, [[u - 7, 98], [u - 1, 88], [u + 7, 88], [u + 13, 98], [u + 5, 96], [u + 1, 98]], c[1]); g.flesh(q, [[u, 34], [u + 8, 24], [u + 10, 17]], [5, 3, 2], c)
      for (const v of [26, 48, 60, 74, 86]) { g.oval(q, u - 2 + (v % 3), v, 3.4, 4.6, lit(moss, t)); g.oval(q, u - 3 + (v % 3), v - 2, 1.6, 2, lit(leaf, t)) }
      const top = about(cx, e, sway(u)); for (let i = 0; i < 20; i++) { const a = i * 2.4, r = Math.sqrt((i + 0.5) / 20); top.oval(q, u + Math.cos(a) * r * 10, 12 + Math.sin(a) * r * 6.5, 3.4, 2.5, lit([moss, leaf, shadow, moss][i % 4], t)) }
    }
    const horn = (q: Pixels, pts: Pt[], t = 1) => { k.flesh(q, pts, pts.map((_, i) => 8 - (i * 6) / (pts.length - 1)), tones(hex('#9a7c4e'), t)); pts.slice(1, -1).forEach(([u, v]) => k.oval(q, u, v - 2, 2.6, 1.5, moss)) }
    const hand = (q: Pixels, u: number, v: number, t = 1) => { k.orb(q, u, v, 6.5, 5.5, lit(bark[1], t)); for (const i of [-3, 0, 3]) k.rect(q, u - 4, v + i, 8, 1, dark) }
    const fungus = (q: Pixels, u: number, v: number) => { k.oval(q, u, v, 6, 5, hex('#7d9cc4')); k.oval(q, u - 0.5, v + 0.5, 4, 3.2, hex('#4d6c9c')); k.line(q, [[u - 4, v - 2], [u, v - 4], [u + 4, v - 2]], hex('#cfe0f0')); k.oval(q, u, v + 1, 1.6, 1.2, hex('#2c4268')) }
    if (side) {
      before(p, q => { k.flesh(q, [[10, 36], [20, 48 + s], [25, 59 + s]], [16, 14, 11], dimmer(bark, 0.72)) }); before(p, q => hand(q, 26, 63 + s, 0.75))
      before(p, q => leg(q, cx - 2, cx + 3 - s * 8, cx - 4 - s * 10, s < 0 ? 3 : 0, 0.72)); before(p, q => leg(q, cx - 2, cx + 6 + s * 8, cx + s * 10, s > 0 ? 3 : 0, 1))
      before(p, q => horn(q, [[20, 20], [26, 14], [34, 13], [40, 8], [39, 3]], 0.75))
      before(p, q => { k.poly(q, [[-18, 62], [-22, 46], [-17, 30], [-4, 20], [12, 22], [22, 34], [18, 50], [12, 64]], shade(bark, cx - 22, 44)); knots(q, [[6, 46], [12, 52]]); k.line(q, [[-8, 52], [4, 56], [14, 52]], dark) }); before(p, q => { leaves(q, -9, 29, 14, 8, 26); fringe(q, [[-20, 34], [-10, 38], [2, 36]], 11) }); before(p, q => fringe(q, [[-18, 58], [-6, 62], [6, 62], [14, 58]], 13, 2))
      before(p, q => { k.poly(q, [[8, 32], [8, 20], [15, 14], [25, 15], [30, 21], [37, 29], [37, 35], [32, 38], [20, 38]], (x, y) => (y < 18 ? lit(bark[1], 1.1) : x < cx + 19 ? bark[2] : y > 31 + d ? lit(bark[1], 0.72) : lit(bark[1], 0.88))); k.line(q, [[22, 22], [29, 25]], INK, 2); k.oval(q, 26, 26.5, 3, 2.2, INK); k.rect(q, 26, 26, 2, 2, hex('#ffc35a')); k.rect(q, 34, 29, 2, 2, dark); k.line(q, [[27, 35], [36, 34]], dark) }); before(p, q => { fringe(q, [[12, 32], [18, 36], [24, 38], [31, 38]], 9, 1); leaves(q, 12, 26, 6, 9, 16, 1); leaves(q, 18, 14, 7, 2.5, 7, 1) }); before(p, q => horn(q, [[15, 17], [8, 10], [-2, 9], [-9, 5], [-8, 2]])); before(p, q => fungus(q, 22, 43))
      before(p, q => tree(q, 50, 1)); before(p, q => { k.flesh(q, [[-6, 38], [14, 52 + s], [42, 46]], [18, 15, 11], bark); k.line(q, [[24, 44 + s], [26, 55 + s]], hex('#c9b27a'), 2) }); before(p, q => hand(q, 49, 45)); before(p, q => leaves(q, -6, 35, 9, 6, 14, 2)); return
    }
    const l = s > 0 ? 3 : 0, r = s < 0 ? 3 : 0, X = (u: number) => cx + e * u
    const reach = () => {
      before(p, q => tree(q, -44, 1)); before(p, q => k.flesh(q, [[-20, 36], [-36, 40 - s], [-42, 28]], [19, 15, 10], back ? dimmer(bark, 0.95) : bark)); before(p, q => { hand(q, -43, 26) }); before(p, q => { leaves(q, -27, 33, 9, 5.5, 13, 1); fringe(q, [[-35, 36], [-24, 38], [-18, 37]], 9, 1) })
      before(p, q => { k.flesh(q, [[20, 36], [36, 43 + s], [48, 54 + s]], [19, 16, 12], back ? bark : dimmer(bark, 0.92)); k.line(q, [[40, 39 + s], [37, 53 + s]], hex('#c9b27a'), 2) }); before(p, q => { k.orb(q, 50, 58 + s, 6, 5.5, bark[1]); for (const i of [-5, -1, 3]) k.limb(q, [[50 + i, 60 + s], [50 + i * 1.2, 68 + s]], [4, 2], i === -1 ? bark[0] : bark[1]) }); before(p, q => { leaves(q, 28, 34, 10, 5.5, 14); fringe(q, [[18, 37], [28, 40], [36, 42], [43, 46 + s]], 10, 2) })
    }
    if (back) reach()
    before(p, q => leg(q, X(-10), X(-20), X(-18), l, back ? 0.85 : 1)); before(p, q => leg(q, X(10), X(19), X(20), r, back ? 1 : 0.85))
    before(p, q => { k.poly(q, [[-26, 34], [-14, 24], [16, 24], [27, 34], [22, 48], [17, 64], [-17, 64], [-23, 48]], shade(bark, cx - 26, 52)); if (back) { k.line(q, [[0, 30], [0, 60]], dark, 2); knots(q, [[-11, 52], [9, 56]]) } else { k.line(q, [[-20, 42], [-8, 46], [-1, 43]], dark); k.line(q, [[-14, 54], [-4, 56]], dark); knots(q, [[-12, 50], [-7, 60], [12, 56]]) } })
    before(p, q => fringe(q, [[-19, 59], [-8, 63], [4, 63], [18, 59]], 15))
    if (back) { before(p, q => { leaves(q, 0, 36, 21, 11, 46); fringe(q, [[-20, 40], [-8, 46], [8, 46], [20, 40]], 13, 1) }) }
    const hx = 3, big = (q: Pixels) => { horn(q, [[hx - 8, 18], [hx - 18, 15], [hx - 26, 9], [hx - 34, 8], [hx - 36, 3]]); horn(q, [[hx + 8, 18], [hx + 17, 16], [hx + 25, 10], [hx + 33, 10], [hx + 37, 5]], 0.9) }
    if (back) { before(p, big); before(p, q => { k.orb(q, hx, 22, 11, 12, bark[2]); leaves(q, hx, 21, 9, 11, 26, 2) }); return }
    reach(); before(p, big); before(p, q => { leaves(q, hx, 29, 13, 13, 34, 1); fringe(q, [[hx - 13, 34], [hx, 42], [hx + 13, 34]], 11) })
    before(p, q => {
      k.poly(q, [[hx - 10, 24], [hx - 9, 14], [hx - 4, 10], [hx + 4, 10], [hx + 9, 14], [hx + 10, 24], [hx + 6, 31], [hx + 6, 38], [hx - 6, 38], [hx - 6, 31]], shade([lit(bark[1], 0.9), lit(bark[1], 0.72), lit(bark[2], 0.85)], cx + hx - 10, 20)); leaves(q, hx, 11, 10, 3, 9, 1)
      for (const o of [-6, 5]) { k.oval(q, hx + o, 25, 3.4, 3, INK); k.rect(q, hx + o - 1, 25, 2, 2, hex('#ffc35a')) } k.poly(q, [[hx - 2, 20], [hx + 2, 20], [hx + 4, 34], [hx - 4, 34]], lit(bark[1], 0.9)); k.rect(q, hx - 4, 32, 2, 2, dark); k.rect(q, hx + 2, 32, 2, 2, dark); k.line(q, [[hx - 5, 36], [hx + 4, 36]], dark)
    })
    before(p, q => fungus(q, hx + 7, 46))
  }, spark(p, view, step) {
    const side = view === 'side', e = view === 'back' ? -1 : 1, cx = side ? 48 : 60, d = sink(step), a = hex(step % 2 ? '#ff8a2c' : '#ff6a1c'), b = hex('#ffd05a')
    if (view === 'front') for (const [u, v, h] of [[-7, 19, 4], [-5, 17, 6], [-2, 18, 4], [1, 15, 6], [4, 17, 5], [7, 18, 5]]) { p.rect(cx + 3 + u, v + d - (step + u + 8) % 2, u === -5 || u === 4 ? 2 : 1, h + 1, a); p.rect(cx + 3 + u, v + d + 2, 1, 2, b) }
    if (side) for (const [u, v, h] of [[20, 18, 4], [23, 16, 6], [26, 17, 5], [29, 19, 4]]) { p.rect(cx + u, v + d - (step + u) % 2, 1, h, a); p.rect(cx + u, v + d + 2, 1, 2, b) }
    // Motes in the light between the trees.
    for (let i = 0; i < 6; i++) { const t = (step / 4 + i * 0.37) % 1; p.set(cx + e * (-50 + ((i * 41) % 100)) + Math.sin(t * 6 + i) * 2, 90 - ((i * 29) % 60) - t * 10, hex('#e6f2a0')) }
  } },
} satisfies Record<string, Beast>
