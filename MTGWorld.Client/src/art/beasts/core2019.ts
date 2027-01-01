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
/** Three tones on something round, lit from above and the left, in the colors given. */
const round = (x: number, y: number, rx: number, ry: number, hi: RGB, f: RGB, lo: RGB) => (u: number, v: number): RGB => { const k = ((u - x) / rx) * 0.5 + ((v - y) / ry) * 0.8; return k < -0.4 ? hi : k > 0.42 ? lo : f }
/** The same number for the same question, as good as chance. */
const chance = (i: number) => { const v = Math.sin(i * 127.1 + 3.7) * 43758.5453; return v - Math.floor(v) }
/** A thorn, or anything that runs to a point: dark below, light above. */
const thorn = (q: Pixels, [x, y]: Pt, dx: number, dy: number, wide: number, f: RGB) => { bar(q, [x, y], [x + dx, y + dy], wide, f, 0.5); q.line(x, y - wide * 0.3, x + dx * 0.75, y + dy * 0.75 - wide * 0.2, lit(f, 1.35)) }
/** A wing of quills: each from somewhere along the arm to its own tip, the first from the wrist and the last from the shoulder, a darker spine between each and the next. */
const quills = (q: Pixels, arm: Pt[], tips: Pt[], wide: number, f: (t: number, i: number) => RGB, far = 1, m = tips.length * 2 - 1) => {
  const a = curve(arm).reverse(), c = curve(tips, 8)
  for (let i = 0; i < m; i++) {
    const g = i / (m - 1), [x0, y0] = a[Math.round(g * (a.length - 1))], [x1, y1] = c[Math.round(g * (c.length - 1))], k = (i % 2 ? 0.9 : 1) * far, x2 = x0 + (x1 - x0) * k, y2 = y0 + (y1 - y0) * k, l = Math.hypot(x2 - x0, y2 - y0) || 1, nx = -(y2 - y0) / l, ny = (x2 - x0) / l
    for (let j = 0; j <= l; j += 0.5) { const t = j / l, r = (wide / 2) * (t < 0.72 ? 0.75 + t * 0.35 : Math.max(0.12, (1 - t) / 0.28)); for (let v = -r; v <= r; v += 0.5) q.set(x0 + ((x2 - x0) * j) / l + nx * v, y0 + ((y2 - y0) * j) / l + ny * v, v > r - 0.9 ? lit(f(t, i), 0.72) : f(t, i)) }
  }
}
/** A dragon's wing: skin hung between long fingers that spread from the wrist, `tone` coloring it by how far out. */
const bat = (q: Pixels, root: Pt, wrist: Pt, tips: Pt[], heel: Pt, tone: (r: number, k: number) => RGB, rib: RGB) => {
  const rim: Pt[] = [root, wrist], all = [...tips, heel]
  all.forEach((e, i) => { rim.push(e); const n = all[i + 1]; if (n) rim.push([((e[0] + n[0]) / 2) * 0.84 + wrist[0] * 0.16, ((e[1] + n[1]) / 2) * 0.84 + wrist[1] * 0.16]) })
  const far = Math.max(...tips.map(e => Math.hypot(e[0] - wrist[0], e[1] - wrist[1])))
  q.poly(rim, (x, y) => tone(Math.hypot(x - wrist[0], y - wrist[1]) / far, Math.floor(Math.atan2(y - wrist[1], Math.abs(x - wrist[0])) * 8)))
  for (const e of tips) curve([wrist, [(wrist[0] + e[0]) / 2 + (e[0] - wrist[0]) * 0.03, (wrist[1] + e[1]) / 2 - 1], e]).forEach(([x, y], i, c) => q.rect(x, y, i < c.length * 0.5 ? 2 : 1, 1, rib))
}

/** Core Set 2019. */
export const CORE2019 = {
  /** The angel come down out of the light, arms at her sides: great lilac wings swept up in a V with gold at their edges, short auburn hair, silver plate with copper at the joints, a long sword pointed at the ground, one dark greave out of a pale gown that ends in a single long point, and a rose ribbon that winds away behind. */
  resplendentAngel: { w: 132, h: 108, body: 43, flies: true, glow: 0.16, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, x = side ? 70 : 66, M = (u: number, y: number): Pt => [x + e * u, y], up = [-3, 0, -2, -7][step % 4], w = [0, 1.6, 0, -1.6][step % 4], s = legs(step)
    const white = hex('#fdf8f4'), lilac = hex('#dccfe2'), fold = hex('#a894b8'), rose = hex('#d58e96'), blush = hex('#f2dccb'), steel = hex('#c9cbdc'), dim = hex('#7d7c98'), dark = hex('#4b4560'), copper = hex('#b8683c'), skin = hex('#f3c6a0'), shade = hex('#c98a68'), hair = hex('#8a4226'), ember = hex('#d9803c'), gilt = hex('#f6cf62')
    const plume = (k: number) => (t: number, i: number): RGB => lit(t < 0.45 ? hex('#cfc0de') : t < 0.72 ? hex('#e6daea') : t < 0.88 ? hex('#fbeec2') : gilt, k * (i % 2 ? 1 : 0.94))
    const wing = (arm: Pt[], tips: Pt[], k = 1) => before(p, q => { quills(q, arm, tips, 8, plume(k), 1, 15); quills(q, arm, tips, 7, t => lit(mix(hex('#b6a4cc'), hex('#dccfe8'), t), k), 0.58, 13); quills(q, arm, tips, 6, (_, i) => lit(i % 2 ? white : hex('#e9dfee'), k), 0.3, 11); rope(q, arm, 6, 3.5, lit(white, k)); rope(q, arm.map(([u, v]): Pt => [u, v - 2]), 2, 1, lit(gilt, k)) })
    const silk = (x0: number, k = 1): Fill => (u, v) => { const g = Math.sin(Math.atan2(u - x0, Math.max(4, v - 44)) * 15 + v * 0.02 + w * 0.3); return lit(g > 0.25 ? white : g < -0.8 ? fold : g < -0.3 ? lilac : blush, k) }
    const plate = (k = 1): Fill => (u, v) => lit((Math.round(u * 0.7 + v) + 300) % 6 < 1 ? dim : (Math.round(u - v * 0.6) + 300) % 7 < 3 ? WHITE : steel, k)
    const ribbon = (at: Pt[]) => before(p, q => rope(q, at.map(([u, v], i): Pt => [u + Math.sin(step * 1.57 + i) * i * 0.5, v]), 3, 1, (_, i) => (i % 9 < 3 ? lit(rose, 0.75) : rose)))
    const sword = (at: Pt, to: Pt) => before(p, q => {
      const n = Math.hypot(to[0] - at[0], to[1] - at[1]), a = (to[0] - at[0]) / n, b = (to[1] - at[1]) / n
      bar(q, at, to, 4.6, hex('#a9adc4'), 1.4); q.line(at[0] + a * 4, at[1] + b * 4, to[0] - a * 2, to[1] - b * 2, WHITE); bar(q, [at[0] - a * 7, at[1] - b * 7], [at[0] + a * 2, at[1] + b * 2], 2.6, copper); q.ellipse(at[0] - a * 7, at[1] - b * 7, 1.8, 1.8, gilt); bar(q, [at[0] + b * 6 + a * 2, at[1] - a * 6 + b * 2], [at[0] - b * 6 + a * 2, at[1] + a * 6 + b * 2], 2.6, copper)
    })
    const arm = (at: Pt[], k = 1) => before(p, q => { limb(q, at.slice(0, 2), 5, plate(k), 4.6); limb(q, at.slice(1), 5.6, plate(k), 4); q.ellipse(at[1][0], at[1][1], 2.6, 2.4, lit(copper, k)); q.ellipse(at[2][0], at[2][1] + 1, 2.8, 2.8, lit(dim, k)); q.rect(at[2][0] - 2, at[2][1] - 2, 4, 1, lit(copper, k)) })
    const greave = (hip: Pt, knee: Pt, toe: Pt, k = 1) => before(p, q => { limb(q, [hip, knee], 8, lit(dark, k), 7); limb(q, [knee, toe], 7.4, round(knee[0], knee[1] + 8, 5, 20, lit(steel, k), lit(dim, k), lit(dark, k)), 3); q.ellipse(knee[0], knee[1], 3.6, 3.6, lit(steel, k)); q.ellipse(knee[0], knee[1], 1.6, 1.6, lit(copper, k)); q.line(knee[0], knee[1] + 5, toe[0], toe[1] - 2, lit(WHITE, k)) })
    const pauldron = (u: number, y: number, o: number, k = 1) => before(p, q => { q.poly([[u - o * 4, y - 3], [u + o * 4, y - 5], [u + o * 9, y - 1], [u + o * 7, y + 5], [u - o * 3, y + 3]], lit(steel, k)); q.line(u - o * 4, y - 3, u + o * 4, y - 5, lit(copper, k), 1); q.line(u + o * 4, y - 5, u + o * 8, y - 1, lit(copper, k), 1); q.line(u - o * 2, y, u + o * 6, y + 1, lit(dim, k)) })
    const hy = 31, curls: Fill = (u, v) => { const g = Math.sin(u * 0.9 + Math.sin(v * 0.7) * 1.5 + v * 0.35); return g > 0.72 ? ember : g < -0.85 ? hex('#642c1a') : hair }
    if (side) {
      wing([[64, 46], [60, 32 - up], [52, 18 - up], [40, 10 - up]], [[27, 4 - up], [20, 16 - up], [22, 32 - up], [30, 46], [52, 58]], 0.74)
      ribbon([[62, 58], [50, 64], [54, 75], [40, 82], [42, 93], [30, 98]])
      arm([[72, 48], [78, 57], [83, 66]], 0.75)
      before(p, q => q.poly(curve([[62, 56], [74, 58], [76, 70], [66, 88], [44, 105 + w], [50, 88], [54, 72]], 6), silk(68, 0.78)))
      greave([70, 62], [75 + s, 72], [71 + s * 2, 92], 1)
      before(p, q => q.poly(curve([[62, 56], [73, 57], [72, 68], [62, 84], [50, 97], [36, 104 - w], [43, 92], [50, 76], [57, 66]], 6), silk(68)))
      before(p, q => { q.poly(curve([[62, 42], [73, 42], [77, 49], [73, 55], [74, 61], [61, 61], [63, 53], [60, 47]], 5), plate()); q.rect(62, 58, 12, 2, copper) })
      wing([[64, 47], [54, 32 - up], [42, 19 - up], [28, 13 - up]], [[10, 5 - up], [5, 20 - up], [8, 37 - up], [18, 52 - up * 0.5], [50, 62]])
      before(p, q => { q.rect(68, 36, 6, 8, skin); q.ellipse(73, hy, 7.4, 8.4, skin); q.poly([[77, hy - 1], [82, hy + 2.5], [79, hy + 4], [78, hy + 7], [73, hy + 9], [69, hy + 7]], skin); q.rect(76, hy - 2, 4, 1, hair); q.rect(77, hy, 2, 3, INK); q.rect(77, hy + 5, 3, 1, hex('#b8564a')) })
      before(p, q => { q.ellipse(69, hy - 3, 7.6, 7.6, curls); q.poly([[69, hy - 11], [78, hy - 10], [82, hy - 6], [76, hy - 4.5], [73, hy - 3], [71, hy + 3], [63, hy + 6]], curls); q.ellipse(71, hy + 1.5, 1.6, 2.2, shade); thorn(q, [64, hy - 2], -5, 3, 3, hair); thorn(q, [66, hy - 7], -5, -2, 3, ember) })
      sword([84, 69], [99, 101 + w * 0.5]); arm([[66, 48], [73, 59], [84, 68]]); pauldron(67, 46, -1); return
    }
    const wings = () => { for (const u of [1, -1]) wing([M(u * 6, 46), M(u * 17, 33 - up), M(u * 30, 20 - up), M(u * 44, 13 - up)], [M(u * 63, 5 - up), M(u * 60, 19 - up), M(u * 51, 35 - up), M(u * 36, 49 - up * 0.5), M(u * 10, 60)], u > 0 ? 0.94 : 1) }
    const arms = () => { sword(M(-20, 70), M(-31, 103 + w * 0.5)); arm([M(-9, 48), M(-16, 58), M(-20, 69)]); arm([M(9, 48), M(17, 57), M(20, 67 - w * 0.5)], 0.9) }
    if (!back) wings()
    ribbon([M(8, 58), M(21, 63), M(25, 72), M(16, 80), M(22, 90), M(13, 98)])
    if (back) arms()
    before(p, q => q.poly(curve([M(-8, 57), M(9, 57), M(15, 72), M(17, 86 + w), M(9, 82), M(0, 90), M(-12, 86), M(-20, 88 - w), M(-15, 72)], 6), silk(x, 0.8)))
    if (!back) { greave(M(3, 62), M(5 + s, 73), M(3 + s * 2, 92)); before(p, q => q.poly(curve([M(8, 57), M(13, 68), M(15, 84 + w), M(9, 78), M(6, 68)], 6), silk(x))) }
    before(p, q => q.poly(curve([M(back ? 8 : 2, 58), M(-8, 57), M(-15, 72), M(-18, 84), M(-11, 95 - w), M(-3, 105 + w * 0.6), M(1, 92), M(back ? 9 : 2, 76)], 6), silk(x)))
    before(p, q => {
      q.poly(curve([[x - 9, 43], [x + 9, 43], [x + 10, 49], [x + 6, 55], [x + 8, 62], [x, 65], [x - 8, 62], [x - 6, 55], [x - 10, 49]], 4), back ? round(x, 50, 9, 12, WHITE, steel, dim) : plate()); q.poly([[x - 7, 59], [x + 7, 59], [x + 6, 62], [x, 66], [x - 6, 62]], copper); if (back) { q.rect(x, 45, 1, 14, dim); return }
      for (const u of [-1, 1]) q.ellipse(x + u * 4, 50, 3.8, 3.4, round(x + u * 4, 50, 4, 4, WHITE, steel, dim)); q.poly([[x - 4, 43], [x + 4, 43], [x, 48]], copper); q.rect(x - 1, 54, 2, 5, dim); q.set(x, 61, gilt)
    })
    if (back) wings(); else arms()
    for (const u of [-1, 1]) pauldron(x + u * 9, 46, u, u > 0 ? 0.9 : 1)
    
    if (back) { before(p, q => { q.rect(x - 3, hy + 6, 6, 7, shade); q.ellipse(x, hy - 1, 9, 9.4, curls); q.poly([[x - 7, hy + 4], [x + 7, hy + 4], [x + 4, hy + 11], [x, hy + 9], [x - 4, hy + 11]], curls); thorn(q, [x + 6, hy - 7], 5, -3, 3, ember) }); return }
    before(p, q => {
      q.rect(x - 3, hy + 6, 6, 7, shade); q.ellipse(x, hy - 2, 9.4, 9, curls); q.ellipse(x, hy + 1, 7.4, 8, skin); q.poly([[x - 6, hy + 4], [x + 6, hy + 4], [x + 2, hy + 10.5], [x - 2, hy + 10.5]], skin)
      q.poly([[x - 9, hy - 1], [x - 7, hy - 9], [x + 2, hy - 11], [x + 9, hy - 7], [x + 9, hy + 1], [x + 7, hy - 3], [x + 1, hy - 6], [x - 4, hy - 4], [x - 7, hy - 1]], curls); thorn(q, [x + 3, hy - 9], 6, -4, 4, ember)
      for (const l of [x - 5, x + 2]) { q.rect(l, hy - 1, 4, 1, hair); q.rect(l, hy + 1, 3, 2, WHITE); q.rect(l + 1, hy + 1, 2, 2, hex('#4a5a84')) } q.rect(x - 1, hy + 4, 2, 1, shade); q.rect(x - 2, hy + 7, 4, 1, hex('#b8564a'))
    })
  }, spark(p, view, step) { const x = view === 'side' ? 70 : 66; for (let i = 0; i < 12; i++) { const u = chance(i) * 112 - 56, v = (chance(i + 40) * 84 + step * 21 * (i % 2 ? 1 : 0)) % 92; p.set(x + u, 100 - v, i % 3 ? hex('#ffe694') : WHITE, 210) } } },
  /** The thopter maker at his work: dark, lean and intent, straight brown hair down over his collar, a pinch of gold spectacles on his nose, mustache and pointed beard, a robe that turns from violet to teal with two gold-hemmed capes at the shoulder, a jeweler's tool in one hand and on the fingers of the other a little gold filigree thopter with blue dragonfly wings; one that is finished flies about him. */
  saiMasterThopterist: { w: 100, h: 80, body: 52, paint(all, view, step) {
    const p = view === 'side' ? new Pixels(92, 80) : all, lay = () => { for (let y = 0; y < 80; y++) all.data.set(p.data.subarray(y * 368, (y + 1) * 368), y * 400 + 16) }
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, x = 50, M = (u: number, y: number): Pt => [x + e * u, y], s = legs(step), d = sink(step), w = [0, 1.2, 0, -1.2][step % 4], foot = 77
    const skin = hex('#9a6242'), glow = hex('#c98a5c'), shade = hex('#633a2c'), hair = hex('#3a2822'), sheen = hex('#6e5040'), violet = hex('#54508c'), teal = hex('#3f7f8e'), plum = hex('#3a2f5c'), pearl = hex('#8c90c0'), gold = hex('#d8a03c'), glint = hex('#ffe08c'), bronze = hex('#8a5a24'), blue = hex('#58b4e8'), ice = hex('#c4ecff')
    const shimmer = (k = 1): Fill => (u, v) => { const g = Math.sin(u * 0.32 + v * 0.2 + Math.sin(v * 0.28) * 1.6); return lit(g > 0.82 ? pearl : g > 0.1 ? violet : g > -0.55 ? teal : plum, k) }
    // A gold body curled like a brooch, a tail that turns up, and wings that are never still.
    const thopter = (u: number, v: number, o: number, beat: number) => {
      before(p, q => { for (const [a, l] of [[-0.95, 12], [-0.35, 15], [0.3, 15], [0.9, 11]] as const) { const t = a * (1 + beat * 0.3), c: Pt = [u + Math.sin(t) * l * o * -1, v - Math.cos(t) * l]; const m: Pt = [u + (c[0] - u) * 0.6, v + (c[1] - v) * 0.6]; bar(q, [u, v], m, 1.4, blue, 3.4); bar(q, m, c, 3.4, blue, 1); q.line(u, v, c[0], c[1], ice) } })
      before(p, q => { rope(q, [[u + o * 5, v], [u, v], [u - o * 7, v + 2], [u - o * 13, v + 1], [u - o * 15, v - 4], [u - o * 11, v - 6], [u - o * 9, v - 3]], 3, 1, (_, i) => (i % 7 < 2 ? bronze : i % 7 < 4 ? glint : gold)); rope(q, [[u + o * 2, v], [u - o, v + 4], [u - o * 5, v + 5], [u - o * 6, v + 3]], 1, 1, gold); q.ellipse(u + o * 5.5, v, 2, 1.8, gold); q.set(u + o * 6, v - 1, WHITE); q.line(u + o * 7, v, u + o * 11, v - 2, glint); q.line(u + o * 7, v + 1, u + o * 10, v + 2, gold) })
    }
    const fist = (u: number, v: number, o: number, k = 1) => before(p, q => { q.ellipse(u, v, 3.6, 3.2, lit(skin, k)); bar(q, [u, v - 1], [u + o * 5, v - 4], 2.4, lit(glow, k)); q.rect(u + o * 2, v - 3, 2, 2, gold); q.rect(u - 1, v + 1, 4, 1, lit(shade, k)) })
    const sleeve = (at: Pt[], k = 1) => before(p, q => { limb(q, at, 8.6, shimmer(k), 8); const [a, b] = [at[1], at[2]], n = Math.hypot(b[0] - a[0], b[1] - a[1]), c = (b[0] - a[0]) / n, f = (b[1] - a[1]) / n; bar(q, [b[0] - c * 1, b[1] - f * 1], [b[0] + c * 3, b[1] + f * 3], 9.6, lit(gold, k)); bar(q, b, [b[0] + c * 1, b[1] + f * 1], 9.6, lit(glint, k)); q.line(b[0] - c * 4 - f * 3, b[1] - f * 4 + c * 3, b[0] - c * 4 + f * 3, b[1] - f * 4 - c * 3, lit(gold, k)) })
    const tool = (a: Pt, b: Pt) => before(p, q => { const t = (k: number): Pt => [a[0] + (b[0] - a[0]) * k, a[1] + (b[1] - a[1]) * k]; bar(q, a, t(0.55), 2.6, gold); bar(q, t(0.5), b, 1.8, bronze, 0.8); thorn(q, a, (a[0] - b[0]) * 0.4, (a[1] - b[1]) * 0.4 - 2, 2.6, bronze); const m = t(0.2); q.ellipse(m[0], m[1], 2.2, 2.2, glint); q.ellipse(m[0], m[1], 1.1, 1.1, blue) })
    const gown = (l: number, r: number, k: number) => {
      for (const [u, f] of [[side ? -3 : -5, s], [side ? 3 : 5, -s]]) before(p, q => { const a = side ? 46 + u * 0.4 + f * 5 : x + u; q.rect(a - 3, foot - 4 - (f > 0 && !side ? 1 : 0), side ? 9 : 7, 4, bronze); q.rect(a - 3, foot - 4 - (f > 0 && !side ? 1 : 0), side ? 9 : 7, 1, gold) })
      before(p, q => { q.poly([[l + 3, 52 + d], [r - 3, 52 + d], [r + (side ? 1 : 2) + w, foot - 3], [l - 2 + w, foot - 3]], shimmer(k)); for (let i = l - 2; i < r + 2; i++) q.rect(i + w, foot - 5, 1, 2, i % 4 ? gold : glint); q.line((l + r) / 2 - 4, 56 + d, (l + r) / 2 - 6 + w, foot - 6, plum); q.line((l + r) / 2 + 4, 58 + d, (l + r) / 2 + 6 + w, foot - 6, plum) })
    }
    // The capes lie over one another, each with its wavy gold hem.
    const cape = (at: (i: number) => [Pt, Pt, Pt, Pt], k = 1) => { for (let i = 1; i >= 0; i--) { const [a, b, c, f] = at(i); before(p, q => { const hem = curve([b, [(b[0] + c[0]) / 2, (b[1] + c[1]) / 2 + 2], c], 10); q.poly([a, ...hem, f], shimmer(k * (1 + i * 0.05))); hem.forEach(([u, v], j) => q.rect(u, v - 0.5, 1, 1.5, lit(j % 9 < 3 ? glint : gold, k))) }) } }
    const hy = 25 + d, strands = (q: Pixels, pts: Pt[]) => q.poly(curve(pts, 5), (u, v) => ((Math.round(u + Math.sin(v * 0.15) * 1.4) + 300) % 5 < 1 ? sheen : (Math.round(u) + 300) % 7 < 1 ? INK : hair))
    const fly: [Pt, number] = side ? [[18, 17 + w * 1.5], 1] : [M(30, 17 + w * 1.5), -e]
    thopter(fly[0][0], fly[0][1], fly[1], step % 2 ? 1 : -1)
    if (side) {
      sleeve([[50, 45 + d], [60, 56 + d], [68, 52 + d]], 0.72)
      gown(37, 55, 1)
      before(p, q => q.poly(curve([[39, 41 + d], [53, 40 + d], [57, 48 + d], [54, 58 + d], [39, 58 + d], [36, 49 + d]], 5), shimmer())); p.rect(39, 56 + d, 16, 2, gold)
      thopter(76, 44 + d, 1, step % 2 ? -0.6 : 0.4); fist(72, 51 + d, 1, 0.9)
      before(p, q => q.poly([[43, 42 + d], [55, 41 + d], [56, 36 + d], [44, 35 + d]], round(50, 38 + d, 7, 4, glint, gold, bronze)))
      before(p, q => {
        q.ellipse(50, hy, 9.4, 11, skin); q.poly([[54, hy - 4], [59, hy - 3], [64, hy + 4], [59, hy + 5], [60, hy + 8], [57, hy + 11], [50, hy + 11]], skin); q.poly([[56, hy - 8], [60, hy - 4], [61, hy - 1], [57, hy - 1]], glow)
        q.poly([[52, hy + 10], [60, hy + 9], [60, hy + 14], [57, hy + 18], [52, hy + 15]], hair); q.poly([[56, hy + 5], [62, hy + 6], [62, hy + 9], [55, hy + 8]], hair); q.rect(58, hy + 9, 3, 1, hex('#b06a58')); q.line(54, hy - 4, 60, hy - 3, hair, 2); q.rect(56, hy - 1, 3, 2, WHITE); q.rect(58, hy - 1, 1, 2, INK)
      })
      for (let i = 0; i < 12; i++) { const t = (i / 12) * 6.3; p.set(60 + Math.cos(t) * 2.6, hy + 1 + Math.sin(t) * 2.6, glint) } p.set(61, hy, WHITE); p.line(53, hy, 57, hy + 1, gold)
      before(p, q => strands(q, [[57, hy - 8], [50, hy - 13], [43, hy - 10], [39, hy - 3], [38, hy + 8], [36 - w, hy + 20], [45 - w, hy + 20], [49, hy + 8], [50, hy - 2], [54, hy - 6]]))
      tool([64, 46 + d], [76, 43 + d]); sleeve([[46, 48 + d], [51, 58 + d], [60, 50 + d]]); fist(62, 46 + d, 1)
      cape(i => [[45, 41 + d], [36 - i, 45 + i * 7 + d], [51 + i, 47 + i * 7 + d], [51, 41 + d]]); before(p, q => strands(q, [[46, hy - 2], [40, hy + 2], [36 - w, hy + 12], [36 - w, hy + 21], [44 - w, hy + 20], [48, hy + 8]])); lay(); return
    }
    const thop = (): void => { thopter(M(-26, 0)[0], 45 + d, -e, step % 2 ? -0.6 : 0.4); fist(M(-23, 0)[0], 52 + d, -e) }
    const arms = () => { thop(); sleeve([M(-10, 46 + d), M(-15, 57 + d), M(-21, 54 + d)]); sleeve([M(11, 46 + d), M(19, 58 + d), M(13, 55 + d)], 0.88) }
    const work = () => { tool(M(8, 53 + d), M(-14, 46 + d)); fist(M(9, 0)[0], 53 + d, -e) }
    if (back) { work(); arms() }
    gown(x - 10, x + 10, 1)
    before(p, q => q.poly(curve([[x - 11, 42 + d], [x, 39 + d], [x + 11, 42 + d], [x + 11, 58 + d], [x - 11, 58 + d]], 5), shimmer())); p.rect(x - 10, 56 + d, 20, 2, gold)
    if (!back) { p.rect(x - 1, 46 + d, 2, 27, gold); p.rect(x - 1, 46 + d, 1, 27, glint) }
    const capes = () => { for (const o of [-1, 1]) cape(i => [[x + o * 4, 40 + d], [x + o * (14 + i * 2), 45 + i * 7 + d], [x + o * (6 - i), 48 + i * 7 + d], [x + o * 2, 41 + d]], o > 0 ? 0.9 : 1) }
    if (back) { capes(); before(p, q => strands(q, [[x - 9, hy - 7], [x, hy - 13], [x + 9, hy - 7], [x + 10, hy + 5], [x + 12 + w, hy + 18], [x + 5 + w, hy + 21], [x - 4 + w, hy + 20], [x - 12 + w, hy + 18], [x - 10, hy + 5]])); p.line(x, hy - 11, x, hy, INK); return }
    before(p, q => strands(q, [[x - 9, hy - 7], [x, hy - 13], [x + 9, hy - 7], [x + 11, hy + 6], [x + 13 + w, hy + 19], [x + 7, hy + 20], [x - 7, hy + 20], [x - 13 + w, hy + 19], [x - 11, hy + 6]]))
    arms(); capes(); work(); before(p, q => { q.poly([[x - 7, 37 + d], [x - 3, 41 + d], [x + 3, 41 + d], [x + 7, 37 + d], [x + 8, 43 + d], [x, 47 + d], [x - 8, 43 + d]], round(x, 41 + d, 9, 5, glint, gold, bronze)) })
    before(p, q => {
      q.ellipse(x, hy - 1, 8.6, 10, skin); q.poly([[x - 7, hy + 2], [x + 7, hy + 2], [x + 5, hy + 11], [x - 5, hy + 11]], skin); q.poly([[x - 5, hy - 9], [x + 4, hy - 9], [x + 6, hy - 5], [x - 7, hy - 5]], glow); q.poly([[x + 5, hy - 5], [x + 9, hy - 3], [x + 6, hy + 8], [x + 4, hy + 6]], shade)
      for (const u of [-1, 1]) { q.line(x + u * 7, hy - 4, x + u * 2, hy - 3, hair, 2); q.rect(u < 0 ? x - 5 : x + 2, hy, 3, 2, WHITE); q.rect(u < 0 ? x - 4 : x + 2, hy, 2, 2, INK) }
      q.rect(x - 1, hy - 1, 2, 6, glow); q.rect(x, hy + 4, 2, 1, shade); q.poly([[x - 6, hy + 9], [x - 4, hy + 5.5], [x + 4, hy + 5.5], [x + 6, hy + 9], [x + 3, hy + 8], [x - 3, hy + 8]], hair); q.rect(x - 2, hy + 8, 4, 1, hex('#b06a58')); q.poly([[x - 4, hy + 10], [x + 4, hy + 10], [x + 3, hy + 14], [x, hy + 18], [x - 3, hy + 14]], hair)
    })
    for (const u of [-1, 1]) for (let i = 0; i < 14; i++) { const t = (i / 14) * 6.3; p.set(x - 0.5 + u * 4 + Math.cos(t) * 3.1, hy + 1.5 + Math.sin(t) * 2.9, i < 9 ? gold : glint) }
    before(p, q => { for (const u of [-1, 1]) strands(q, [[x + u, hy - 12], [x + u * 9, hy - 9], [x + u * 12, hy + 4], [x + u * 12 + w * 0.5, hy + 19], [x + u * 8, hy + 18], [x + u * 8, hy + 2], [x + u * 6, hy - 7]]) })
  } },
  /** The elder dragon as he comes down on a world: two great horns that sweep out, curl back in and point at the sky, gold spikes flung out level from his brow, blue light spilling from an open mouth over a beard of hooks, maroon quills down the neck, long lean arms with black claws, one of them lit blue, broad wings of olive and rust, and a whip of a tail looped high behind him. */
  nicolBolasTheRavager: { w: 152, h: 126, body: 42, flies: true, glow: 0.12, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, x = 76, M = (u: number, y: number): Pt => [x + e * u, y], up = [0, 7, 2, -6][step % 4], w = [0, 2, 0, -2][step % 4], d = sink(step)
    const hide = hex('#3d5f58'), moss = hex('#6a7a4c'), deep = hex('#22343c'), tan = hex('#a8875a'), sand = hex('#cfae78'), umber = hex('#6e5238'), gold = hex('#c98a34'), glint = hex('#f2c46a'), horn = hex('#33242a'), lick = hex('#2f8fe0'), ice = hex('#a8ecff'), blue = hex('#1f6f9c'), quill = hex('#8a3c3e'), claw = hex('#1c1820'), rib = hex('#3c3a30')
    const scales = (u0: number, v0: number, rx: number, ry: number, k = 1): Fill => (u, v) => { const g = ((u - u0) / rx) * 0.45 + ((v - v0) / ry) * 0.85, c = (Math.round(u + Math.sin(v * 0.6) * 1.6) + 300) % 6 < 1; return lit(g < -0.45 ? (c ? hide : moss) : g > 0.4 ? (c ? hide : deep) : c ? deep : hide, k) }
    const wing = (root: Pt, wrist: Pt, tips: Pt[], heel: Pt, k = 1) => {
      before(p, q => bat(q, root, wrist, tips, heel, (r, n) => lit(r > 0.86 ? hex('#a87858') : r > 0.55 ? (n % 2 ? hex('#8c6a4e') : hex('#7a5c46')) : n % 2 ? hex('#66653f') : hex('#565838'), k), lit(rib, k)))
      before(p, q => { const mid: Pt = [(root[0] + wrist[0]) / 2, (root[1] + wrist[1]) / 2 + 5]; limb(q, [root, mid, wrist], 9, (u, v) => lit((Math.round(u * 2 + v) + 300) % 8 < 2 ? deep : v < mid[1] - 2 ? moss : hide, k), 5); thorn(q, wrist, wrist[0] > root[0] ? 3 : -3, -8, 5, lit(umber, k)) })
    }
    // A bony hand of long fingers, each with its hook.
    const hand = (u: number, v: number, a: number, k: number, f: RGB) => before(p, q => { q.ellipse(u, v, 3.6, 3.6, lit(f, k)); for (const t of [-0.85, -0.25, 0.35, 0.95]) { const g = a + t, m: Pt = [u + Math.cos(g) * 7, v + Math.sin(g) * 7], h: Pt = [m[0] + Math.cos(a + t * 0.3) * 4, m[1] + Math.sin(a + t * 0.3) * 4]; limb(q, [[u, v], m], 3.6, lit(f, k), 3.2); rope(q, [m, [(m[0] + h[0]) / 2 + Math.cos(g), (m[1] + h[1]) / 2 + Math.sin(g)], h], 3.2, 0.8, claw) } })
    const arm = (at: Pt[], a: number, k = 1, lamp = false) => { const f: Fill = (u, v) => { const c = (Math.round(u * 0.6 + v) + 300) % 6; return lit(lamp ? (c < 1 ? deep : c < 3 ? lick : blue) : c < 1 ? deep : c < 3 ? umber : hide, k) }; before(p, q => { limb(q, [at[0], at[1]], 9, f, 6.5); limb(q, [at[1], at[2]], 7.5, f, 4.6); thorn(q, at[1], at[1][0] < at[0][0] ? -5 : 5, -3, 4, lit(umber, k)) }); hand(at[2][0], at[2][1], a, k, lamp ? blue : umber) }
    const leg = (at: Pt[], k = 1) => { before(p, q => { limb(q, at, 12, scales(at[1][0], at[1][1], 9, 18, k), 4.6) }); hand(at[3][0], at[3][1], Math.PI / 2 - 0.2, k, umber) }
    const tail = (at: Pt[], k = 1) => before(p, q => { const c = curve(at); for (let i = 8; i < c.length * 0.55; i += 7) { const n = c[i + 1], o = c[i - 1], l = Math.hypot(n[0] - o[0], n[1] - o[1]) || 1; thorn(q, c[i], ((n[1] - o[1]) / l) * 7, (-(n[0] - o[0]) / l) * 7, 4, lit(umber, k)) } rope(q, at, 11, 1.4, (t, i) => lit(i % 7 < 2 ? deep : t < 0.4 ? moss : t < 0.75 ? hide : umber, k)) })
    const quills = (at: Pt[], to: (i: number) => Pt) => before(p, q => at.forEach((a, i) => { const [u, v] = to(i); thorn(q, a, u, v, 4.4, i % 2 ? quill : lit(quill, 0.75)) }))
    const horned = (at: Pt[], k = 1) => before(p, q => { rope(q, at, 11, 1, (t, i) => lit(i % 6 < 1 ? INK : t > 0.72 ? umber : horn, k)); rope(q, at.slice(0, 5).map(([u, v], i): Pt => [u + (i > 2 ? 0 : 0.5), v + (i < 3 ? 2.4 : 1.6)]), 3.4, 1, (t, i) => lit(i % 6 < 1 ? horn : t < 0.75 ? lick : blue, k)); rope(q, at.map(([u, v]): Pt => [u - 1, v - 3]).slice(0, 5), 2, 1, lit(gold, k * 0.85)) })
    if (side) {
      const hx = 112, hy = 62 + d
      wing([78, 52 + d], [94, 24 - up], [[108, 8 - up * 0.5 + 4], [122, 24 - up], [114, 40 - up]], [86, 58], 0.66)
      tail([[44, 72 + d], [28, 84 + d], [14, 82 + w], [9, 64 + w], [18, 46 + w], [34, 42], [42, 52 - w], [34, 60 - w], [26, 54 - w]])
      leg([[44, 76 + d], [48, 90], [38 - w, 101], [40 - w, 110]], 0.66); arm([[84, 70 + d], [94, 84 + d], [106 + w, 92]], 0.9, 0.66)
      before(p, q => { q.poly(curve([[32, 74 + d], [42, 60 + d], [60, 51 + d], [80, 50 + d], [94, 58 + d], [94, 74 + d], [80, 84 + d], [58, 85 + d], [42, 85 + d]]), scales(62, 66 + d, 34, 19)); q.poly(curve([[46, 84 + d], [62, 78 + d], [82, 76 + d], [93, 68 + d], [92, 78 + d], [78, 86 + d], [58, 87 + d]]), (_, v) => (Math.round(v) % 4 < 1 ? umber : tan)) })
      leg([[40, 74 + d], [46, 90], [33 + w, 102], [35 + w, 113]])
      quills([[60, 53], [66, 51], [72, 49], [78, 47], [84, 45], [90, 43], [96, 42]].map(([a, b]): Pt => [a, b + d]), i => [-9 + i * 0.6 - w * 0.5, -12 - (i % 2) * 4])
      before(p, q => { limb(q, curve([[76, 64 + d], [90, 56 + d], [102, 56 + d], [110, 60 + d]], 6), 24, scales(94, 58 + d, 20, 14), 15) })
      const far: Pt[] = [[hx - 2, hy - 7], [hx - 12, hy - 14], [hx - 14, hy - 27], [hx - 4, hy - 35], [hx + 7, hy - 33], [hx + 12, hy - 43], [hx + 9, hy - 52]]
      horned(far.map(([u, v]): Pt => [u + 8, v + 1]), 0.62)
      before(p, q => { q.poly(curve([[hx - 7, hy + 4], [hx + 3, hy + 9], [hx + 12, hy + 20 + d], [hx + 16, hy + 25 + d], [hx + 8, hy + 26 + d], [hx - 3, hy + 19], [hx - 10, hy + 11]], 5), (u, v) => ((Math.round(u + v) + 300) % 5 < 1 ? deep : u > hx + 4 ? lick : blue)); for (const [a, b] of [[1, 19], [6, 23], [11, 25]]) rope(q, [[hx + a, hy + b + d], [hx + a - 1, hy + b + 7 + d], [hx + a + 3, hy + b + 11 + d + w * 0.4]], 3.2, 0.8, horn) })
      before(p, q => { q.poly([[hx - 2, hy + 4], [hx + 22, hy + 7], [hx + 14, hy + 22 + d], [hx + 4, hy + 13]], lick); q.poly([[hx + 4, hy + 6], [hx + 19, hy + 8], [hx + 13, hy + 18 + d]], ice); for (let i = 0; i < 4; i++) { thorn(q, [hx + 7 + i * 4, hy + 6], 0, 5, 3, hex('#f2ead0')); thorn(q, [hx + 4 + i * 3.4, hy + 13 + i * 3.2 + d], 2, -4, 2.6, hex('#dff4f4')) } })
      before(p, q => { thorn(q, [hx - 4, hy - 2], -24, -3, 7, gold); thorn(q, [hx - 5, hy + 5], -15, 4, 5, umber) })
      before(p, q => { q.poly(curve([[hx - 9, hy + 3], [hx - 6, hy - 6], [hx + 3, hy - 9], [hx + 11, hy - 5], [hx + 21, hy], [hx + 27, hy + 5], [hx + 24, hy + 9], [hx + 10, hy + 7], [hx - 2, hy + 7]], 5), (u, v) => ((Math.round(u - v * 0.7) + 300) % 6 < 1 ? umber : v < hy - 1 ? glint : gold)); for (const u of [3, 9, 15]) thorn(q, [hx + u, hy - 8 + u * 0.35], 2, -6, 4, umber); thorn(q, [hx + 22, hy + 2], 7, -5, 4, gold); q.line(hx + 3, hy - 3, hx + 12, hy, horn, 2); q.rect(hx + 5, hy, 5, 2, ice); q.rect(hx + 8, hy, 1, 2, INK); q.rect(hx + 23, hy + 4, 2, 2, INK) })
      horned(far); arm([[76, 70 + d], [82, 88 + d], [98, 98 - w]], 0.7, 1, true)
      wing([66, 54 + d], [48, 22 - up], [[26, 10 - up * 0.8], [7, 24 - up * 1.3], [4, 42 - up], [20, 58 - up * 0.5]], [46, 62 + d]); return
    }
    const wings = () => { for (const u of [1, -1]) wing(M(u * 13, 56 + d), M(u * 36, 26 - up), [M(u * 56, 19 - up), M(u * 72, 36 - up * 1.3), M(u * 70, 56 - up), M(u * 54, 68 - up * 0.5)], M(u * 15, 72 + d), u > 0 ? 0.88 : 1) }
    const whip = () => tail([M(4, 92 + d), M(18, 108 + d), M(38, 108), M(50, 94 + w), M(47, 76 + w), M(54, 64), M(66, 70 - w), M(67, 84 - w), M(59, 90 - w)])
    const limbs = () => { arm([M(15, 62 + d), M(30, 72 + d), M(44 + w * 0.6, 80 + d)], e > 0 ? 1.1 : Math.PI - 1.1, 0.92); arm([M(-14, 66 + d), M(-24, 80 + d), M(-19, 96 + w)], Math.PI / 2, 1, true) }
    const feet = () => { leg([M(9, 86 + d), M(17, 94), M(11 + w, 104), M(13 + w, 111)], 0.72); leg([M(-7, 86 + d), M(-12, 96), M(-5 - w, 107), M(-7 - w, 114)], 0.9) }
    const fan = () => quills([0, 1, 2, 3, 4, 5, 6, 7, 8].map((i): Pt => M(-16 + i * 4, 50 + Math.abs(i - 4) + d)), i => [e * (-15 + i * 4) * 0.8 + w * 0.3, -17 - (i % 2) * 5 + Math.abs(i - 4)])
    const trunk = () => before(p, q => { q.poly(curve([[x - 16, 50 + d], [x, 44 + d], [x + 16, 50 + d], [x + 18, 66 + d], [x + 13, 84 + d], [x + 4, 93 + d], [x - 4, 93 + d], [x - 13, 84 + d], [x - 18, 66 + d]]), scales(x, 66 + d, 19, 24)); if (!back) q.poly(curve([[x - 9, 54 + d], [x + 9, 54 + d], [x + 11, 72 + d], [x + 5, 91 + d], [x - 5, 91 + d], [x - 11, 72 + d]]), (u, v) => ((Math.round(v + Math.abs(u - x) * 0.3) + 300) % 5 < 1 ? umber : u < x - 2 ? sand : tan)) })
    const hx = back ? x : x - 3, hy = 62 + d
    const horns = () => { for (const u of [1, -1]) horned([[hx + u * 7, hy - 7], [hx + u * 21, hy - 8], [hx + u * 31, hy - 17], [hx + u * 27, hy - 29], [hx + u * 15, hy - 31], [hx + u * 11, hy - 40], [hx + u * 14, hy - 51]], u > 0 ? 0.9 : 1) }
    if (back) {
      limbs(); before(p, q => { for (const u of [-1, 1]) thorn(q, [hx + u * 8, hy - 12], u * 24, 0, 7, gold) }); horns(); before(p, q => q.ellipse(hx, hy - 12, 11, 9, scales(hx, hy - 12, 11, 9)))
      wings(); feet(); trunk(); fan(); quills([0, 1, 2, 3, 4].map((i): Pt => [x, 58 + i * 7 + d]), i => [w * 0.3, -12 + i]); whip(); return
    }
    whip(); wings(); feet(); trunk(); before(p, q => q.ellipse(x, 52 + d, 15, 12, scales(x, 52 + d, 15, 12))); fan(); limbs(); horns()
    before(p, q => { for (const u of [-1, 1]) { thorn(q, [hx + u * 8, hy - 2], u * 24, u > 0 ? -2 : 1, 7, gold); thorn(q, [hx + u * 8, hy + 4], u * 15, 5, 5, umber) } })
    // The jaw hangs wide, all light within, hooks along the chin.
    before(p, q => { q.poly(curve([[hx - 11, hy + 3], [hx + 11, hy + 3], [hx + 11, hy + 17 + d], [hx + 6, hy + 25 + d], [hx - 6, hy + 25 + d], [hx - 11, hy + 17 + d]], 5), (u, v) => ((Math.round(u + v) + 300) % 5 < 1 ? deep : lick)); for (const a of [-8, -3, 3, 8]) rope(q, [[hx + a, hy + 23 - Math.abs(a) * 0.4 + d], [hx + a * 1.2, hy + 30 + d], [hx + a * 0.8 - 2, hy + 35 - Math.abs(a) * 0.5 + d + w * 0.4]], 3.4, 0.8, horn) })
    before(p, q => { q.poly(curve([[hx - 8, hy + 5], [hx + 8, hy + 5], [hx + 7, hy + 16 + d], [hx, hy + 20 + d], [hx - 7, hy + 16 + d]], 5), (u, v) => (Math.hypot(u - hx, (v - hy - 11) * 0.8) < 4.5 ? WHITE : ice)); for (const u of [-6, 6]) { thorn(q, [hx + u, hy + 17 + d], 0, -6, 3, hex('#f2ead0')); thorn(q, [hx + u * 0.9, hy + 6], 0, 7, 3.4, hex('#f2ead0')) } })
    before(p, q => {
      q.poly(curve([[hx - 11, hy - 3], [hx - 6, hy - 10], [hx + 6, hy - 10], [hx + 11, hy - 3], [hx + 9, hy + 4], [hx + 5, hy + 8], [hx - 5, hy + 8], [hx - 9, hy + 4]], 5), (u, v) => ((Math.round(Math.abs(u - hx) + v * 0.8) + 300) % 6 < 1 ? umber : v < hy - 3 ? glint : gold)); for (const u of [-5, 0, 5]) thorn(q, [hx + u, hy - 8], u * 0.4, -7 + Math.abs(u) * 0.4, 4, gold)
      for (const u of [-1, 1]) { q.line(hx + u * 10, hy - 4, hx + u * 3, hy, horn, 2); q.rect(u < 0 ? hx - 9 : hx + 5, hy, 4, 2, ice); q.rect(u < 0 ? hx - 7 : hx + 6, hy, 1, 2, INK); q.rect(hx + u * 3 - 1, hy + 5, 2, 2, INK) }
    })
  }, spark(p, view, step) {
    if (view === 'back') return
    const side = view === 'side', x = side ? 126 : 70, y = (side ? 74 : 75) + sink(step), dx = side ? 0.42 : -1
    for (let i = 0; i < 40; i++) { const t = i / 39, r = 2 + t * 3.4, c = t < 0.35 ? hex('#d6f8ff') : t < 0.72 ? hex('#4cbcff') : t < 0.86 ? hex('#ff9ab0') : hex('#ffb648'); for (let j = -r; j <= r; j++) { if ((i * 3 + Math.round(j) * 5 + step * 4) % 9 < t * 4.4) continue; const sway = Math.sin(t * 7 + step * 1.57) * 1.6 * t; p.set(x + dx * t * 31 + (side ? j : j * 0.5) + sway, y + t * 31 + (side ? 0 : j * 0.7), Math.abs(j) < r * 0.35 && t < 0.8 ? WHITE : c) } }
  } },
  /** The dragon queen on her rock, bolt upright and looking down on everybody: a horn that runs in a ring all about her head like a crown, a pink face in tufts of teal, a long neck plated in pale green, a mottled purple body, one pink hand held to her breast, crimson wings on purple arms with a black hook at each wrist, a spiny tail, and her brood flying round her. */
  lathlissDragonQueen: { w: 152, h: 126, body: 42, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, x = 76, M = (u: number, y: number): Pt => [x + e * u, y], up = [0, 3, 1, -3][step % 4], w = [0, 1.6, 0, -1.6][step % 4], d = sink(step), s = legs(step), foot = 121
    const plum = hex('#6a3a74'), rose = hex('#b03a68'), dusk = hex('#3e2450'), lilac = hex('#8d6fb0'), pink = hex('#e0527c'), blush = hex('#f58aa0'), jade = hex('#a9bd92'), pale = hex('#d3ddb4'), moss = hex('#6a8068'), teal = hex('#3fb4b8'), aqua = hex('#8ae4de'), red = hex('#e0455a'), crimson = hex('#b02c4a'), wine = hex('#7c2044'), hook = hex('#1e1a26'), claw = hex('#2a2030')
    const mottle = (u0: number, v0: number, rx: number, ry: number, k = 1) => (u: number, v: number): RGB => { const g = ((u - u0) / rx) * 0.45 + ((v - v0) / ry) * 0.85, m = Math.sin(u * 0.8 + Math.sin(v * 0.55) * 1.8) + Math.sin(v * 0.75 + u * 0.3); return lit(g > 0.45 ? (m > 0.9 ? plum : dusk) : m > 1.05 ? dusk : m > 0.2 && g < 0.1 ? rose : g < -0.5 ? lilac : plum, k) }
    const wing = (root: Pt, wrist: Pt, tips: Pt[], heel: Pt, k = 1) => {
      before(p, q => bat(q, root, wrist, tips, heel, (r, n) => lit(r > 0.9 ? red : r > 0.5 ? (n % 2 ? crimson : hex('#c23850')) : n % 2 ? wine : hex('#962642'), k), lit(dusk, k)))
      before(p, q => { const mid: Pt = [(root[0] + wrist[0]) / 2, (root[1] + wrist[1]) / 2 + 6], o = wrist[0] > root[0] ? 1 : -1; limb(q, [root, mid, wrist], 10, (u, v) => lit((Math.round(u + v * 2) + 300) % 9 < 2 ? dusk : v < mid[1] ? lilac : plum, k), 6); rope(q, [[wrist[0], wrist[1] + 2], [wrist[0], wrist[1] - 7], [wrist[0] + o * 5, wrist[1] - 11], [wrist[0] + o * 9, wrist[1] - 7]], 5, 1, lit(hook, k)) })
    }
    const paw = (u: number, v: number, o: number, k = 1) => before(p, q => { q.ellipse(u, v, 5.6, 3.8, lit(pink, k)); for (const a of [-5, -1.6, 1.8, 5.2]) { q.ellipse(u + a + o, v + 2, 2, 2.2, lit(a < 0 ? blush : pink, k)); thorn(q, [u + a + o, v + 3], o * 1.4, 4, 2.4, lit(claw, k)) } })
    const banded = (k = 1): Fill => (u, v) => { const c = (Math.round(v + Math.sin(u * 0.9) * 1.4) + 300) % 6; return lit(c < 2 ? dusk : c < 3 ? plum : rose, k) }
    const fore = (at: Pt[], k = 1) => { before(p, q => limb(q, at, 11, banded(k), 7)); paw(at[2][0], at[2][1] + 2, 0, k) }
    const haunch = (at: Pt[], k = 1) => { before(p, q => { limb(q, [at[0], at[1]], 15, (u, v) => lit(v < at[1][1] - 3 ? lilac : (Math.round(u + v) + 300) % 7 < 2 ? dusk : plum, k), 12); limb(q, [at[1], at[2]], 11, (u, v) => lit((Math.round(v * 1.4 + u * 0.3) + 300) % 7 < 2 ? dusk : plum, k), 7) }); paw(at[2][0], at[2][1] + 2, 0, k) }
    const raised = (at: Pt[], o: number, k = 1) => { before(p, q => limb(q, at, 9.5, (u, v) => lit((Math.round(v + u * 0.4) + 300) % 6 < 1 ? dusk : u * o > at[1][0] * o ? lilac : plum, k), 6.5)); before(p, q => { const [u, v] = at[2]; q.ellipse(u, v - 2, 4.8, 5, lit(pink, k)); for (const [a, b] of [[-5, -5], [-1.5, -7.5], [2.5, -6.5]]) { limb(q, [[u + a * 0.5, v - 3], [u + a, v + b]], 3.4, lit(blush, k), 3); thorn(q, [u + a, v + b], -o * 3, 4, 2.6, lit(claw, k)) } }) }
    const tail = (at: Pt[], k = 1) => before(p, q => { const c = curve(at); for (let i = 10; i < c.length - 3; i += 6) { const n = c[i + 1], o = c[i - 1], l = Math.hypot(n[0] - o[0], n[1] - o[1]) || 1, t = i / c.length, z = (9 - t * 3) * (at[0][0] < at[at.length - 1][0] ? 1 : -1); thorn(q, c[i], ((n[1] - o[1]) / l) * z, (-(n[0] - o[0]) / l) * z, 5, lit(i % 4 ? red : pink, k)) } rope(q, at, 13, 2, (t, i) => lit(i % 8 < 2 ? dusk : t < 0.5 ? plum : lilac, k)) })
    const neck = (at: Pt[], wide: number, end: number, o: number) => before(p, q => { const c = curve(at); c.forEach(([u, v], i) => { const t = i / (c.length - 1), r = (wide + (end - wide) * t) / 2; q.ellipse(u, v, r, r, (a, b) => { const k = (a - u) * o; return k < -r * 0.3 ? mottle(u, v, r * 1.4, 30)(a, b) : k > r * 0.72 ? jade : pale }) }); for (let i = 4; i < c.length; i += 7) { const [u, v] = c[i], t = i / (c.length - 1), r = (wide + (end - wide) * t) / 2, a = u - o * r * 0.28; for (let j = 0; j < r * 1.2; j++) { const z = j / (r * 1.2); q.set(a + o * j, v + Math.sin(z * 3.14) * 3, moss); q.set(a + o * j, v + 1 + Math.sin(z * 3.14) * 3, jade) } } })
    // One of the brood, far off.
    const whelp = (u: number, v: number, o: number, beat: number) => before(p, q => { const l = beat * 3; for (const k of [-1, 1]) { const g = k > 0 ? hex('#c04468') : hex('#e0607c'); q.poly([[u, v], [u + k * 5, v - 5 - l], [u + k * 13, v - 3 - l * 1.6], [u + k * 9, v + 1 - l], [u + k * 3, v + 3]], g) } bar(q, [u - o * 6, v + 3], [u + o * 5, v - 1], 2.4, plum); thorn(q, [u - o * 5, v + 3], -o * 6, 2, 2, plum); q.ellipse(u + o * 6, v - 1.5, 2.2, 1.6, pink) })
    const crown = (at: Pt[], spikes: [number, number, number][]) => before(p, q => { for (const [i, a, b] of spikes) thorn(q, curve(at)[i], a, b, 4, plum); rope(q, at, 4.6, 4.6, (_, i) => (i % 9 < 2 ? dusk : plum)); rope(q, at.map(([u, v]): Pt => [u, v - 1.4]), 1.6, 1.6, lilac) })
    const tufts = (at: [Pt, number, number][], k = 1) => before(p, q => at.forEach(([a, u, v], i) => thorn(q, a, u, v + w * 0.4, 5, lit(i % 3 === 2 ? red : i % 2 ? aqua : teal, k))))
    whelp(back ? 132 : 20, 13 + w, back ? -1 : 1, step % 2 ? 1 : -0.6); whelp(back ? 18 : side ? 137 : 134, (side ? 62 : 20) - w, back ? 1 : -1, step % 2 ? -0.6 : 1)
    if (side) {
      const hx = 104, hy = 26 + d
      wing([78, 66 + d], [72, 26 - up], [[52, 16 - up], [36, 24 - up], [30, 44 - up]], [60, 74], 0.68)
      tail([[44, 106 + d], [32, 115], [19, 113], [9, 104 + w], [5, 92 + w * 1.5]])
      haunch([[52, 92 + d], [64, 96 + d], [58 - s * 4, foot - 5 - (s > 0 ? 3 : 0)]], 0.62); fore([[86, 78 + d], [89, 96], [90 + s * 4, foot - 5 - (s < 0 ? 3 : 0)]], 0.64)
      before(p, q => { q.poly(curve([[34, 104 + d], [36, 90 + d], [50, 74 + d], [68, 62 + d], [84, 60 + d], [95, 68 + d], [93, 82 + d], [80, 93 + d], [64, 103 + d], [46, 109 + d]]), mottle(66, 82 + d, 32, 26)); q.poly(curve([[62, 102 + d], [78, 92 + d], [92, 80 + d], [95, 70 + d], [90, 70 + d], [82, 84 + d], [66, 94 + d]]), (u, v) => ((Math.round(u + v) + 300) % 6 < 1 ? moss : jade)) })
      before(p, q => { for (let i = 0; i < 5; i++) thorn(q, [44 + i * 8, 80 - i * 4.6 + d], -6, -9, 7, i % 2 ? pink : red) })
      haunch([[46, 92 + d], [58, 98 + d], [50 + s * 4, foot - 4 - (s < 0 ? 3 : 0)]])
      neck([[78, 74 + d], [90, 64 + d], [93, 50 + d], [92, 38 + d], [98, 29 + d]], 23, 11, 1)
      raised([[84, 76 + d], [98, 84 + d], [105, 72 + d + w]], 1)
      const ring: Pt[] = [[hx + 11, hy - 6], [hx + 18, hy - 13], [hx + 9, hy - 19], [hx - 6, hy - 20], [hx - 19, hy - 17], [hx - 26, hy - 11]]
      crown(ring, [[70, -4, -5], [56, -1, -5], [42, 0, -5], [28, 2, -5], [14, 7, -2]])
      tufts([[[hx - 3, hy + 2], -19, -3], [[hx - 4, hy + 5], -15, 6], [[hx - 4, hy + 2], -16, 2], [[hx - 1, hy + 7], -9, 13], [[hx + 3, hy + 8], -3, 12]])
      before(p, q => { q.poly(curve([[hx - 7, hy - 3], [hx, hy - 9], [hx + 9, hy - 7], [hx + 19, hy - 1], [hx + 23, hy + 4], [hx + 20, hy + 8], [hx + 8, hy + 9], [hx - 3, hy + 9]], 5), (u, v) => ((Math.round(u - v) + 300) % 6 < 1 ? rose : v < hy ? blush : pink)); q.line(hx + 8, hy + 5, hx + 21, hy + 5, wine); q.rect(hx + 19, hy + 1, 2, 2, wine); q.line(hx + 3, hy - 4, hx + 11, hy - 2, dusk, 2); q.rect(hx + 6, hy - 1, 4, 2, hex('#ffe9a0')); q.rect(hx + 8, hy - 1, 1, 2, INK); thorn(q, [hx + 9, hy + 9], -2, 6, 3, red) })
      crown([[hx - 26, hy - 11], [hx - 16, hy - 8], [hx - 5, hy - 5], [hx + 4, hy - 7], [hx + 12, hy - 7]], [[1, -6, -2], [14, -3, 6]])
      wing([68, 68 + d], [48, 30 - up], [[28, 22 - up], [9, 38 - up], [6, 62 - up], [16, 82 - up * 0.6]], [44, 90 + d]); fore([[76, 80 + d], [79, 98], [78 - s * 4, foot - 4 - (s > 0 ? 3 : 0)]]); return
    }
    const wings = () => { for (const u of [1, -1]) wing(M(u * 12, 64 + d), M(u * 37, 30 - up), [M(u * 60, 30 - up), M(u * 72, 50 - up), M(u * 69, 74 - up), M(u * 54, 92 - up * 0.6)], M(u * 15, 88 + d), u > 0 ? 1 : 0.9) }
    const curl = () => tail([M(8, 104 + d), M(26, 115), M(44, 113), M(57, 103 + w), M(69, 99 + w * 1.5)])
    const hips = () => { for (const u of [-1, 1]) haunch([M(u * 12, 94 + d), M(u * 24, 92 + d), M(u * 22, foot - 5 - (u * s > 0 ? 3 : 0))], u > 0 ? 0.85 : 0.95) }
    const trunk = () => before(p, q => { q.poly(curve([[x - 15, 64 + d], [x, 56 + d], [x + 15, 64 + d], [x + 15, 80 + d], [x + 19, 98 + d], [x + 10, 110 + d], [x - 10, 110 + d], [x - 19, 98 + d], [x - 15, 80 + d]]), mottle(x, 82 + d, 19, 28)); if (!back) q.poly(curve([[x - 6, 66 + d], [x + 8, 66 + d], [x + 9, 82 + d], [x + 8, 106 + d], [x - 7, 106 + d], [x - 8, 84 + d]]), (u, v) => ((Math.round(v + Math.abs(u - x) * 0.4) + 300) % 6 < 1 ? moss : u < x - 2 ? pale : jade)) })
    const hx = x, hy = 27 + d
    const band: Pt[] = [[hx - 25, hy - 11], [hx - 18, hy - 16], [hx - 8, hy - 19], [hx + 8, hy - 19], [hx + 18, hy - 16], [hx + 25, hy - 11]], front: Pt[] = [[hx - 25, hy - 11], [hx - 16, hy - 8], [hx - 7, hy - 5], [hx, hy - 7], [hx + 7, hy - 5], [hx + 16, hy - 8], [hx + 25, hy - 11]]
    const points: [number, number, number][] = [[1, -6, -2], [69, 6, -2], [16, -4, -5], [28, -1, -5], [42, 1, -5], [54, 4, -5]]
    const frill = (k = 1) => tufts([-1, 1].flatMap((u): [Pt, number, number][] => [[[hx + u * 6, hy], u * 19, -2], [[hx + u * 6, hy + 4], u * 16, 5], [[hx + u * 6, hy + 2], u * 15, 2], [[hx + u * 5, hy + 7], u * 9, 11], [[hx + u * 3, hy + 8], u * 4, 13]]), k)
    if (back) {
      raised([M(12, 72 + d), M(24, 82 + d), M(17, 70 + d + w)], e, 0.8); crown(front, []); hips(); trunk(); wings()
      neck([[x, 78 + d], [x, 62 + d], [x - 1, 46 + d], [x, 32 + d]], 25, 13, 1); before(p, q => { const at = curve([[x, 78 + d], [x, 62 + d], [x - 1, 46 + d], [x, 32 + d]]); at.forEach(([u, v], i) => { const t = i / (at.length - 1), r = (25 - 12 * t) / 2; q.ellipse(u, v, r, r, mottle(x, 54, 14, 40)) }) })
      frill(0.9); before(p, q => q.ellipse(hx, hy, 9, 9, mottle(hx, hy, 9, 9))); crown(band, points); before(p, q => { for (let i = 0; i < 7; i++) thorn(q, [x, 46 + i * 9 + d], 0, -10, 8, i % 2 ? pink : red) }); curl(); return
    }
    crown(band, points); curl(); wings(); hips(); trunk()
    fore([M(-13, 70 + d), M(-15, 92), M(-9, foot - 4 - (s > 0 ? 3 : 0))])
    neck([[x, 76 + d], [x - 1, 62 + d], [x + 1, 48 + d], [x - 1, 34 + d]], 25, 14, 1)
    raised([M(13, 72 + d), M(25, 84 + d), M(17, 74 + d + w)], e); frill()
    before(p, q => {
      q.poly(curve([[hx - 9, hy - 5], [hx, hy - 9], [hx + 9, hy - 5], [hx + 9, hy + 2], [hx + 6, hy + 10], [hx, hy + 13], [hx - 6, hy + 10], [hx - 9, hy + 2]], 5), (u, v) => ((Math.round(Math.abs(u - hx) + v) + 300) % 6 < 1 ? rose : u < hx + 1 ? blush : pink)); for (const u of [-1, 1]) { q.line(hx + u * 8, hy - 4, hx + u * 2, hy - 1, dusk, 2); q.rect(u < 0 ? hx - 7 : hx + 4, hy, 4, 2, hex('#ffe9a0')); q.rect(u < 0 ? hx - 5 : hx + 5, hy, 1, 2, INK); q.rect(hx + u * 2 - (u < 0 ? 1 : 0), hy + 6, 1, 2, wine) } q.line(hx - 5, hy + 10, hx + 4, hy + 10, wine)
    })
    crown(front, [[14, -3, 5], [70, 3, 5]])
  } },
  /** The terror of Qal Sisma: a bear as big as a barn, blue-black with moonlit patches of slate, head low, scars over the nose, small pink eyes, quills at the cheek, a mouth wide open and all yellow teeth, and one forepaw in mid swing with four black claws as long as a man's arm. */
  goreclawTerrorOfQalSisma: { w: 140, h: 105, body: 38, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', s = legs(step), d = sink(step), w = [0, 1.4, 0, -1.4][step % 4], foot = 101
    const ink = hex('#161522'), dark = hex('#24243a'), fur = hex('#34365a'), slate = hex('#56628e'), moon = hex('#8796c2'), violet = hex('#6a5a90'), snout = hex('#7f74a8'), maw = hex('#2a0e1a'), gum = hex('#8a4458'), tooth = hex('#e6cf92'), claw = hex('#15131a'), shine = hex('#6c6a7c'), scar = hex('#c0607c')
    const stroke = (u: number, v: number) => { const a = Math.round(u + v * 0.25), c = chance(a * 13 + Math.floor((v + ((a * 5) % 9)) / 7) * 71); return c < 0.24 ? slate : c > 0.84 ? hex('#a3b0d4') : moon }
    // Patches of pale over dark, in strokes that lie the way the hair does.
    const coat = (u0: number, v0: number, rx: number, ry: number, k = 1, lean = 0.4): Fill => (u, v) => { const g = ((u - u0) / rx) * 0.45 + ((v - v0) / ry) * 0.8, r = Math.sin(u * 1.1 + Math.sin(v * 0.33 + u * 0.1) * 2), m = Math.sin((u - u0 + v * lean) * 0.13 + 0.6) + Math.sin((v - v0) * 0.1 - u * 0.05) * 0.7 + r * 0.22 - g * 0.5; return lit(m > 1 ? stroke(u, v) : m > 0.45 ? slate : m > -0.2 ? fur : g > 0.35 || m < -0.9 ? ink : dark, k) }
    // A shape with hair standing off its edge.
    const shaggy = (at: Pt[], f: Fill, long = 5, sag = 2) => before(p, q => { const c = curve(at, 6); c.forEach(([u, v], i) => { if (i % 3) return; const a = c[Math.max(0, i - 1)], b = c[Math.min(c.length - 1, i + 1)], l = Math.hypot(b[0] - a[0], b[1] - a[1]) || 1, n = long * (0.6 + chance(i) * 0.7); bar(q, [u - ((b[1] - a[1]) / l) * -1, v], [u + ((b[1] - a[1]) / l) * n + sag * 0.5, v - ((b[0] - a[0]) / l) * n + sag], 6, f, 0.8) }); q.poly(c, f) })
    const hooks = (u: number, v: number, o: number, long: number, k = 1, lift = 0) => before(p, q => { for (let i = 0; i < 4; i++) { const a = u + (i - 1.5) * 5, b = v - Math.abs(i - 1.5) * 1.2; rope(q, [[a, b], [a + o * long * 0.5, b + long * 0.35 - lift], [a + o * long * 0.85, b + long]], 4.6, 0.9, lit(claw, k)); rope(q, [[a - 1, b - 1], [a + o * long * 0.5 - 1, b + long * 0.35 - lift - 1]], 1.4, 0.8, lit(shine, k)) } })
    const leg = (at: Pt[], k = 1, wide = 21, o = 1) => { const [u, v] = at[2]; hooks(u + o * 4, v + 2, o * 0.7, 6, k); before(p, q => { limb(q, at, wide, coat(at[1][0], at[1][1] - 6, 14, 24, k), wide * 0.72); q.poly(curve([[u - 9, v - 4], [u + 7, v - 5], [u + 10 + o * 2, v + 3], [u - 9 + o * 2, v + 4], [u - 9, v - 4]], 4), coat(u, v, 12, 9, k)); for (let i = 0; i < 5; i++) spike(q, [u - 9 + i * 4, v - 8 - (i % 2) * 3], -1, 6, 4, lit(i % 2 ? slate : fur, k)) }) }
    const spike = (q: Pixels, [u, v]: Pt, a: number, b: number, wide: number, f: RGB) => bar(q, [u, v], [u + a, v + b], wide, f, 0.8)
    const tufts = (at: [number, number][], dx: number, k = 1) => at.forEach(([u, v], i) => { for (const o of [-3, 0, 3]) spike(p, [u + o, v + Math.abs(o)], dx + w * 0.3, 10 - Math.abs(o), 3, lit(i % 3 === 1 ? slate : i % 2 ? fur : dark, k)) })
    const ear = (u: number, v: number, k = 1, inner = true) => before(p, q => { q.ellipse(u, v, 6.8, 7.2, lit(fur, k)); if (inner) { q.ellipse(u, v + 1, 3.8, 4.6, lit(violet, k)); q.ellipse(u + 0.5, v + 2.5, 2.4, 3, lit(dark, k)) } spike(q, [u - 2, v - 5], -2, -4, 4, lit(fur, k)) })
    const fang = (q: Pixels, u: number, v: number, l: number, wide: number, lean = 0) => { q.poly([[u - wide / 2, v], [u + wide / 2, v], [u + lean, v + l]], tooth); q.line(u - wide / 2 + 0.5, v, u + lean * 0.7, v + l * 0.7, hex('#fbf0c8')) }
    if (side) {
      const hx = 104, hy = 41 + d
      leg([[88, 62 + d], [94 + s * 4, 78], [94 + s * 9, foot - 5 - (s < 0 ? 4 : 0)]], 0.6); leg([[34, 62 + d], [38 - s * 4, 78], [32 - s * 9, foot - 5 - (s > 0 ? 3 : 0)]], 0.6)
      shaggy([[10, 58 + d], [12, 42 + d], [24, 30 + d], [42, 25 + d], [56, 17 + d], [72, 10 + d], [88, 15 + d], [100, 30 + d], [104, 50 + d], [94, 68 + d], [74, 74 + d], [48, 72 + d], [24, 74 + d], [10, 58 + d]], coat(54, 42 + d, 48, 32))
      tufts([[28, 34], [38, 46], [50, 30], [58, 44], [68, 24], [76, 40], [46, 56], [32, 54], [84, 28]].map(([a, b]) => [a, b + d]), -6); before(p, q => spike(q, [12, 46 + d], -7, 8, 9, dark))
      leg([[24, 62 + d], [30 + s * 4, 78], [24 + s * 9, foot - 4 - (s < 0 ? 3 : 0)]], 1, 24)
      ear(hx - 1, hy - 18, 0.7)
      shaggy([[hx - 18, hy + 8], [hx - 19, hy - 8], [hx - 8, hy - 18], [hx + 6, hy - 16], [hx + 12, hy - 4], [hx + 8, hy + 14], [hx - 6, hy + 20], [hx - 18, hy + 8]], coat(hx - 2, hy, 20, 20), 5, 2)
      // Jaws: the lower hangs down, the upper is wrinkled back.
      before(p, q => q.poly(curve([[hx - 7, hy + 9], [hx + 4, hy + 14], [hx + 13, hy + 24 + d], [hx + 23, hy + 27 + d], [hx + 22, hy + 33 + d], [hx + 8, hy + 33 + d], [hx - 5, hy + 24], [hx - 11, hy + 14]], 5), coat(hx, hy + 18, 20, 16)))
      before(p, q => { q.poly([[hx - 2, hy + 6], [hx + 26, hy + 7], [hx + 21, hy + 27 + d], [hx + 11, hy + 25 + d], [hx + 2, hy + 14]], maw); q.poly([[hx + 5, hy + 15], [hx + 12, hy + 18 + d], [hx + 20, hy + 23 + d], [hx + 19, hy + 27 + d], [hx + 10, hy + 24 + d]], gum); for (const [a, l, z] of [[3, 6, 4], [8, 7, 4], [13, 7, 4], [19, 13, 5], [24, 6, 3]]) fang(q, hx + a, hy + 7, l, z); for (const [a, b, l] of [[8, 21, 6], [13, 25, 7], [19, 27, 11]]) fang(q, hx + a, hy + b + d, -l, 4, 1) })
      before(p, q => { q.poly(curve([[hx - 6, hy - 14], [hx + 4, hy - 17], [hx + 11, hy - 13], [hx + 15, hy - 6], [hx + 25, hy - 4], [hx + 29, hy + 1], [hx + 27, hy + 9], [hx + 12, hy + 8], [hx - 3, hy + 9], [hx - 9, hy]], 5), (u, v) => { const g = Math.sin(u * 1.1 - v * 0.7 + Math.sin(v * 0.5)); return u < hx + 9 - (v - hy) * 0.3 ? (u < hx + 1 - (v - hy) * 0.5 ? stroke(u, v) : chance(Math.round(u + v * 0.6) * 7 + Math.floor(v / 5) * 31) < 0.3 ? fur : slate) : g > 0.6 ? violet : v < hy + 1 ? snout : slate }); q.ellipse(hx + 27, hy - 1, 3.8, 3.6, ink); q.set(hx + 26, hy - 3, shine); q.line(hx + 14, hy - 5, hx + 18, hy + 3, scar); q.line(hx + 18, hy - 4, hx + 21, hy + 2, scar); q.line(hx - 1, hy - 10, hx + 11, hy - 6, ink, 3); q.rect(hx + 4, hy - 5, 6, 4, ink); q.rect(hx + 5, hy - 5, 4, 2, hex('#ff8aa8')); q.rect(hx + 8, hy - 5, 1, 2, WHITE); for (const a of [14, 18, 22]) q.line(hx + a, hy + 4, hx + a + 3, hy + 7, dark) })
      before(p, q => { for (let i = 0; i < 4; i++) thorn(q, [hx - 5 + i * 1.5, hy + 8 + i * 3.6], -11 + i * 1.5, -3 + i * 3, 4, moon) }); ear(hx - 9, hy - 16)
      const up = [4, 9, 4, 0][step % 4]; hooks(110, 88 - up, 1, 13, 1, 3); before(p, q => { limb(q, [[76, 56 + d], [86, 72 + d], [106, 84 - up]], 25, coat(90, 62, 18, 24), 17); for (let i = 0; i < 6; i++) spike(q, [78 + i * 5, 74 + i * 2.4 - up * i * 0.16], -3, 11, 6, i % 2 ? slate : dark) }); return
    }
    const x = 70, hy = 46 + d
    if (back) {
      for (const u of [-1, 1]) ear(x + u * 17, 14 + d, 0.9, false)
      for (const u of [-1, 1]) leg([[x + u * 26, 60 + d], [x + u * 34, 76], [x + u * 35, foot - 7 - (u * s < 0 ? 4 : 0)]], 0.64, 20, u)
      shaggy([[x - 38, 62 + d], [x - 40, 42 + d], [x - 30, 22 + d], [x - 12, 11 + d], [x + 12, 11 + d], [x + 30, 22 + d], [x + 40, 42 + d], [x + 38, 62 + d], [x + 20, 78 + d], [x - 20, 78 + d], [x - 38, 62 + d]], coat(x, 42 + d, 42, 34))
      for (const u of [-1, 1]) leg([[x + u * 18, 66 + d], [x + u * 21, 80], [x + u * 20, foot - 4 - (u * s > 0 ? 3 : 0)]], u > 0 ? 0.85 : 1, 25, u)
      tufts([[-24, 26], [-10, 20], [6, 24], [20, 22], [-30, 42], [-16, 38], [0, 40], [15, 38], [28, 42], [-20, 54], [-7, 56], [9, 54], [22, 56]].map(([a, b]) => [x + a, b + d]), w * 0.5); before(p, q => { q.ellipse(x, 66 + d, 7, 7, dark); for (const u of [-4, 0, 4]) spike(q, [x + u, 69 + d], u * 0.4 + w * 0.5, 9, 5, u ? slate : fur) }); return
    }
    for (const u of [-1, 1]) leg([[x + u * 20, 66 + d], [x + u * 24, 80], [x + u * 26, foot - 9 - (u * s < 0 ? 3 : 0)]], 0.55, 20, u)
    shaggy([[x - 38, 62 + d], [x - 41, 42 + d], [x - 31, 20 + d], [x - 12, 8 + d], [x + 12, 8 + d], [x + 31, 20 + d], [x + 41, 42 + d], [x + 38, 62 + d], [x + 18, 74 + d], [x - 18, 74 + d], [x - 38, 62 + d]], coat(x, 40 + d, 42, 34))
    tufts([[-30, 30], [-22, 20], [24, 20], [32, 32], [-34, 46], [36, 48]].map(([a, b]) => [x + a, b + d]), 0)
    leg([[x - 30, 56 + d], [x - 38, 74], [x - 36, foot - 5 - (s > 0 ? 4 : 0)]], 1, 23, -1)
    for (const u of [-1, 1]) ear(x + u * 18 - 1, hy - 23, u > 0 ? 0.85 : 1)
    shaggy([[x - 22, hy + 4], [x - 22, hy - 12], [x - 12, hy - 23], [x + 10, hy - 23], [x + 20, hy - 12], [x + 21, hy + 6], [x + 14, hy + 22], [x - 14, hy + 22], [x - 22, hy + 4]], coat(x - 1, hy - 2, 23, 24, 1, 0), 5, 2)
    before(p, q => { for (let i = 0; i < 4; i++) for (const u of [-1, 1]) thorn(q, [x + u * (17 - i), hy + 9 + i * 4], u * (11 - i), -4 + i * 3, 4, u < 0 ? moon : slate) })
    before(p, q => q.poly(curve([[x - 16, hy + 6], [x + 15, hy + 6], [x + 16, hy + 22], [x + 9, hy + 34 + d], [x - 10, hy + 34 + d], [x - 17, hy + 22]], 5), coat(x, hy + 20, 18, 16)))
    before(p, q => { q.poly(curve([[x - 13, hy + 7], [x + 12, hy + 7], [x + 13, hy + 20], [x + 7, hy + 30 + d], [x - 8, hy + 30 + d], [x - 14, hy + 20]], 5), maw); q.ellipse(x - 0.5, hy + 25 + d, 6, 4, gum); for (const [a, l, z] of [[-11, 6, 4], [-7.5, 12, 5], [-3, 5, 3], [1, 5, 3], [5.5, 12, 5], [10, 6, 4]]) fang(q, x + a, hy + 8, l, z); for (const [a, l] of [[-9, 6], [-6, 9], [-2, 4], [2, 4], [5, 9], [8, 6]]) fang(q, x + a, hy + 30 - Math.abs(a) * 0.4 + d, -l, 4) })
    before(p, q => {
      q.poly(curve([[x - 7, hy - 9], [x + 6, hy - 9], [x + 9, hy], [x + 13, hy + 7], [x + 8, hy + 10], [x - 9, hy + 10], [x - 14, hy + 7], [x - 10, hy]], 5), (u, v) => ((Math.round(Math.abs(u - x) * 1.3 - v) + 300) % 7 < 2 ? violet : u < x + 2 ? snout : slate)); q.poly([[x - 6, hy + 1], [x + 5, hy + 1], [x + 3, hy + 6], [x - 4, hy + 6]], ink); q.rect(x - 4, hy + 1, 3, 1, shine); q.line(x + 2, hy - 9, x + 7, hy - 1, scar); q.line(x - 3, hy - 8, x + 1, hy - 2, scar)
    })
    for (const u of [-1, 1]) { p.line(x + u * 16, hy - 12, x + u * 7, hy - 7, ink, 3); const l = u < 0 ? x - 14 : x + 8; p.rect(l, hy - 8, 6, 4, ink); p.rect(l + 1, hy - 7, 4, 2, hex('#ff8aa8')); p.rect(l + (u < 0 ? 3 : 1), hy - 7, 1, 2, WHITE) }
    // The blow on its way.
    const up = [3, 9, 3, -1][step % 4]; hooks(x + 50, 82 - up, 0.9, 13, 1, 2); before(p, q => { limb(q, [[x + 30, 50 + d], [x + 38, 64 + d], [x + 46, 78 - up]], 25, coat(x + 38, 58, 15, 24, 1, 0), 19); for (let i = 0; i < 5; i++) spike(q, [x + 27 + i * 4, 62 + i * 4 - up * i * 0.2], -5, 9, 6, i % 2 ? slate : dark) })
  } },
} satisfies Record<string, Beast>
