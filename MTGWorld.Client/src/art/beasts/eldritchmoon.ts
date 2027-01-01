import { type Fill, hex, lit, mix, Pixels, type RGB } from '../pixels.ts'
import { type Beast, INK, legs, sink, WHITE } from './tools.ts'

type Pt = [number, number]
/** Three tones of one thing: in the light, as it is, and in the shade. */
type Tones = [hi: RGB, f: RGB, lo: RGB]
const tones = (hi: string, f: string, lo: string): Tones => [hex(hi), hex(f), hex(lo)]
const dim = (t: Tones, k: number): Tones => [lit(t[0], k), lit(t[1], k), lit(t[2], k)]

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
/** A smooth way through the points, in steps of about a pixel. */
const curve = (at: Pt[], pace = 1): Pt[] => {
  const out: Pt[] = []
  for (let i = 0; i + 1 < at.length; i++) {
    const a = at[Math.max(0, i - 1)], b = at[i], c = at[i + 1], d = at[Math.min(at.length - 1, i + 2)], fine = Math.max(2, Math.ceil(Math.hypot(c[0] - b[0], c[1] - b[1]) / pace))
    for (let k = 0; k < fine; k++) { const t = k / fine, f = (j: 0 | 1) => 0.5 * (2 * b[j] + (c[j] - a[j]) * t + (2 * a[j] - 5 * b[j] + 4 * c[j] - d[j]) * t * t + (3 * b[j] - a[j] - 3 * c[j] + d[j]) * t * t * t); out.push([f(0), f(1)]) }
  }
  out.push(at[at.length - 1])
  return out
}
/** A ribbon along a curve, as wide at each place as `wide` says; `f` colors it by where across it (-1 to 1) and how far along (0 to 1). */
const band = (p: Pixels, at: Pt[], wide: (t: number) => number, f: (v: number, t: number) => RGB) => {
  const c = curve(at)
  for (let i = 0; i + 1 < c.length; i++) {
    const t = i / (c.length - 1), [x, y] = c[i], [x1, y1] = c[i + 1], l = Math.hypot(x1 - x, y1 - y) || 1, nx = -(y1 - y) / l, ny = (x1 - x) / l, r = Math.max(0.5, wide(t) / 2)
    for (let k = 0; k < l; k += 0.5) for (let v = -r; v <= r; v += 0.4) p.set(x + ((x1 - x) * k) / l + nx * v, y + ((y1 - y) * k) / l + ny * v, f(v / r, t))
  }
}
/** A lock of hair or a wisp that ends in a point, lit along its upper edge. */
const lock = (p: Pixels, at: Pt[], wide: number, [hi, f, lo]: Tones, end = 0.5) => { const turn = at[at.length - 1][0] < at[0][0] ? 1 : -1; band(p, at, t => wide + (end - wide) * t ** 1.4, v => (v * turn > 0.3 ? hi : v * turn < -0.45 ? lo : f)) }
/** A round tentacle along a curve, lit from above. It may cross itself: where it lies over anything, itself too, it has a dark edge. */
const coil = (p: Pixels, at: Pt[], w0: number, w1: number, [hi, f, lo]: Tones, ring = 0, swell = 0) => {
  const way = curve(at, 1.3), r = (i: number) => { const t = i / (way.length - 1); return (w0 + (w1 - w0) * t + swell * Math.sin(t * Math.PI)) / 2 }, edge = mix([18, 12, 28], lo, 0.35)
  way.forEach(([x, y], i) => {
    const k = r(i) + 1, back = Math.max(0, i - Math.ceil(k * 2))
    for (let v = Math.floor(y - k); v <= y + k; v++) for (let u = Math.floor(x - k); u <= x + k; u++) if ((u + 0.5 - x) ** 2 + (v + 0.5 - y) ** 2 <= k * k && p.solid(u, v)) p.set(u, v, edge)
    for (let j = back; j <= i; j++) { const q = r(j); p.ellipse(way[j][0], way[j][1], Math.max(0.8, q), Math.max(0.8, q), ring && j % ring === 0 ? lit(lo, 0.8) : lo) }
    for (let j = back; j <= i; j++) { const q = r(j); if (q > 0.9) p.ellipse(way[j][0] - q * 0.16, way[j][1] - q * 0.28, q * 0.8, q * 0.72, ring && j % ring === 0 ? mix(f, lo, 0.5) : f) }
    for (let j = back; j <= i; j++) { const q = r(j); if (q > 1.4) p.ellipse(way[j][0] - q * 0.3, way[j][1] - q * 0.52, q * 0.36, q * 0.3, hi) }
  })
}
/** Three tones on something round, lit from above and the left. */
const round = (x: number, y: number, rx: number, ry: number, [hi, f, lo]: Tones) => (u: number, v: number): RGB => { const k = ((u - x) / rx) * 0.5 + ((v - y) / ry) * 0.8; return k < -0.4 ? hi : k > 0.42 ? lo : f }
/** The same number for the same question, as good as chance. */
const chance = (i: number) => { const v = Math.sin(i * 127.1 + 3.7) * 43758.5453; return v - Math.floor(v) }
/** A chain: links by turns broad and narrow. */
const chain = (p: Pixels, at: Pt[], [hi, f, lo]: Tones) => { const c = curve(at, 0.5); let far = 9, n = 0; c.forEach(([x, y], i) => { if (i) far += Math.hypot(x - c[i - 1][0], y - c[i - 1][1]); if (far < 2.6) return; far = 0; if (n++ % 2) p.rect(x - 0.5, y - 0.5, 2, 2, lo); else { p.rect(x - 1, y - 1, 3, 3, f); p.rect(x - 1, y - 1, 2, 2, hi); p.set(x, y, lo) } }) }

/** Eldritch Moon. */
export const ELDRITCHMOON = {
  /** The thing that came out of the moon, over the roofs of Thraben: one vast dark cap like a cloak spread wide, blue along its edge, with a horned ring and a violet gem at its peak; rosy cords of flesh rooted up into the dark under it, and huge pink tentacles in loops, one of them off with a steeple whose lights still burn. */
  emrakulThePromisedEnd: { w: 128, h: 120, body: 46, flies: true, glow: 0.1, paint(p, view, step) {
    const d = sink(step), back = view === 'back', side = view === 'side', a = (step * Math.PI) / 2, e = back ? -1 : 1, cx = 64, X = (u: number) => cx + e * u, w = (i: number) => Math.sin(a + i * 1.7) * 2
    const ice = hex('#93a9ee'), blue = hex('#3f4a92'), dusk = hex('#272a5c'), violet = hex('#63488f'), sheen = hex('#6b7fd0'), lilac = hex('#b79ae0'), pit = hex('#15132f'), vault = hex('#272150'), strut = hex('#8f7cc4')
    const rose = tones('#f3a3b6', '#c25f90', '#76386f'), mauve = tones('#c58cc8', '#8a4f94', '#50305f'), slate = tones('#8f92c8', '#565a94', '#33345f')
    const tip = side ? 72 : cx
    // The cap: ribs fan out from its peak, its upper edge catches the last light, its lower edge glows.
    const cap = (pts: Pt[]) => before(p, q => {
      const m = new Pixels(q.w, q.h); m.poly(curve(pts.map(([x, y]) => [x, y + d] as Pt), 2), INK)
      for (let x = 0; x < q.w; x++) { let t = -1, b = 0; for (let y = 0; y < q.h; y++) if (m.solid(x, y)) { if (t < 0) t = y; b = y } if (t < 0) continue
        for (let y = t; y <= b; y++) if (m.solid(x, y)) { const g = Math.atan2(x - tip, y - 2), n = Math.sin(g * 26), k = (y - t) / Math.max(8, b - t); q.set(x, y, y < t + 2 ? ice : y > b - 2 ? lilac : n > 0.72 ? (k < 0.5 ? sheen : hex('#8a68b8')) : n < -0.5 ? dusk : k > 0.72 ? violet : blue) } }
    })
    const dark = (pts: Pt[]) => p.poly(pts.map(([x, y]) => [x, y + d] as Pt), (x, y) => (Math.sin(Math.atan2(x - tip, y - 2) * 30) > 0.8 ? vault : pit))
    // What holds the cap together at the top: a ring with two horns, and a gem below it.
    const crown = (x: number) => before(p, q => { for (const u of [-1, 1]) { bar(q, [x + u * 2, 13 + d], [x + u * 6, 8 + d], 3, strut, 2.6); bar(q, [x + u * 6, 8 + d], [x + u * 4.5, 2.5 + d], 2.6, lilac, 1) } q.ellipse(x, 14 + d, 3.5, 3.5, strut); q.ellipse(x, 9 + d, 1.6, 1.6, hex('#e79cf6')) })
    const gem = (x: number, y: number) => before(p, q => { q.poly([[x - 5, y + d], [x, y - 5 + d], [x + 5, y + d], [x, y + 7 + d]], (u, v) => (u + v - y - d < x - 2 ? WHITE : u < x + 1 ? hex('#e79cf6') : hex('#a04fd0'))) })
    const cords = (list: [number, number, number, number][], t = 1) => list.forEach(([x0, y0, x1, y1], i) => coil(p, [[x0, y0 + d], [(x0 * 2 + x1) / 3 + w(i) * 0.4, (y0 + y1) / 2 + d], [x1 + w(i), y1 - 9 + d], [x1 + (x1 < 64 ? -5 : 5) + w(i) * 1.5, y1 + d]], 3.5, 2.5, dim(rose, t * (i % 2 ? 0.84 : 1)), 0, 7))
    const roots = (x: number) => { for (const [u, v, k] of [[-15, 37, 3], [15, 36, 3], [-8, 30, 2.6], [8, 29, 2.6], [-21, 47, 3], [21, 46, 3], [-18, 54, 3], [18, 53, 3]]) coil(p, [[x + u * 0.3, 54 + d], [x + u * 0.5, 46 + d], [x + u * 0.55 + (u > 0 ? 3 : -3), (v + 46) / 2 + d], [x + u, v + d]], 2, 1, rose, 0, k) }
    const arm = (at: Pt[], w0: number, w1: number, t: Tones, i: number, ring = 0) => coil(p, at.map(([x, y], k) => [X(x - cx) + (k ? w(i + k) * 0.7 : 0), y + d + (k ? w(i + k + 2) * 0.7 : 0)] as Pt), w0, w1, t, ring)
    // A steeple of the cathedral, lifted off its church.
    const steeple = (x: number, y: number) => before(p, q => { q.rect(x - 6, y, 12, 20, (u, v) => (u > x + 2 ? hex('#6d6472') : (Math.floor(v) % 5 === 0 || (Math.floor(u) + Math.floor(v / 5) * 3) % 6 === 0) ? hex('#8c8088') : hex('#b3a5a2'))); q.poly([[x - 8, y], [x, y - 17], [x + 8, y]], u => (u < x - 1 ? hex('#6f7fa8') : hex('#3f4a70'))); q.rect(x - 8, y, 16, 2, hex('#55496a')); for (const u of [-3, 2]) { q.rect(x + u, y + 3, 2, 4, hex('#ffd76a')) } q.poly([[x - 6, y + 20], [x - 3, y + 24], [x, y + 20], [x + 3, y + 23], [x + 6, y + 20]], hex('#6d6472')) })
    const held: Pt = [X(-46) + w(1) * 0.7, 80 + d + w(3) * 0.7]
    // Thin ones far behind, as pale as the fog.
    arm([[50, 62], [34, 62], [20, 72], [12, 64], [18, 58]], 4, 1.4, slate, 0); arm([[78, 62], [96, 60], [108, 72], [118, 66], [113, 58]], 4, 1.4, slate, 2)
    arm([[56, 70], [44, 92], [50, 108], [42, 115], [36, 108]], 5, 1.5, mauve, 3); arm([[74, 70], [86, 94], [80, 108], [88, 116], [94, 110]], 5, 1.5, mauve, 5)
    if (side) {
      dark([[74, 14], [98, 32], [108, 54], [74, 62], [60, 56]])
      roots(81); cords([[70, 42, 50, 106], [88, 42, 90, 104], [75, 40, 62, 114], [84, 38, 76, 115]])
      cap([[72, 10], [56, 17], [34, 24], [15, 36], [6, 54], [8, 68], [20, 65], [36, 66], [52, 60], [62, 61], [70, 54], [80, 40], [84, 26], [80, 16]])
      for (const [u, v] of [[108, 54]] as Pt[]) { bar(p, [76, 15 + d], [98, 31 + d], 3, blue, 4); bar(p, [98, 31 + d], [u, v + d], 4, blue, 3); bar(p, [76, 14 + d], [98, 29 + d], 1.4, ice); bar(p, [98, 29 + d], [u + 1, v + d], 1.4, ice) }
      gem(83, 25); crown(74)
      arm([[62, 80], [40, 72], [18, 78], [12, 96], [26, 106], [38, 98], [32, 90]], 12, 3, rose, 1, 5)
      const at: Pt = [108 + w(1) * 0.7, 77 + d + w(3) * 0.7]
      arm([[80, 84], [92, 100], [106, 106], [119, 99]], 11, 8, rose, 4, 5); steeple(at[0], at[1]); arm([[119, 99], [120, 90], [110, 87], [98, 91], [100, 97]], 8, 3, rose, 7, 5)
      return
    }
    if (!back) { dark([[64, 12], [100, 46], [96, 60], [32, 60], [28, 46]]); roots(cx); cords([[56, 42, 44, 106], [72, 42, 84, 106], [60, 39, 54, 114], [68, 39, 75, 114], [64, 37, 64, 116]]) }
    else cords([[56, 42, 44, 106], [72, 42, 84, 106], [60, 39, 54, 114], [68, 39, 75, 114], [64, 37, 64, 116]], 0.85)
    if (back) cap([[64, 9], [78, 16], [100, 26], [115, 39], [123, 55], [121, 68], [108, 63], [92, 66], [78, 62], [64, 67], [50, 62], [36, 66], [20, 63], [7, 68], [5, 55], [13, 39], [28, 26], [50, 16]])
    else for (const u of [-1, 1]) cap(([[0, 9], [14, 15], [36, 25], [51, 38], [59, 54], [57, 68], [46, 62], [34, 63], [27, 57], [21, 40], [11, 24], [3, 16]] as Pt[]).map(([x, y]) => [cx + u * x, y + (x > 50 ? w(0) * 0.5 : 0)]))
    if (!back) { for (const u of [-1, 1]) { bar(p, [cx + u * 4, 17 + d], [cx + u * 22, 41 + d], 1.6, strut) } gem(cx, 24) }
    crown(cx)
    // The great loops.
    arm([[74, 76], [92, 88], [110, 80], [112, 62], [98, 56], [90, 68], [102, 80], [118, 82], [121, 72]], 11, 2.5, rose, 2, 5)
    arm([[54, 82], [44, 98], [26, 108], [9, 102]], 12, 9, rose, 1, 5); steeple(held[0], held[1]); arm([[9, 102], [8, 92], [18, 89], [30, 93], [27, 100]], 9, 3, rose, 4, 5)
    arm([[70, 88], [88, 96], [106, 98], [112, 110], [98, 115], [92, 107]], 11, 3, rose, 5, 5)
  }, spark(p, view, step) {
    const d = sink(step)
    for (let i = 0; i < 6; i++) { const t = (chance(i + 2) + step / 4) % 1, x = 64 + (chance(i + 20) - 0.5) * (view === 'side' ? 50 : 62), y = 112 - t * 52; p.rect(x, y + d, 1, 2, i % 2 ? hex('#f6d6ff') : hex('#c9a4ff')) }
    if (view !== 'back') { const x = view === 'side' ? 83 : 64; p.set(x - 1, (view === 'side' ? 22 : 21) + d + (step % 2), WHITE); if (step % 2) { p.rect(x - 7, 25 + d, 2, 1, hex('#e79cf6')); p.rect(x + 6, 25 + d, 2, 1, hex('#e79cf6')) } }
  } },

  /** The widow of the graveyard: a huge black spider with shards of shell standing like folded wings on her back, a small horned head full of yellow-green eyes, hooked feelers under it, and long thorny legs of pale green bone that rise far above her; threads of web between them, and three of her young about her feet. */
  ishkanahGrafwidow: { w: 132, h: 98, body: 44, glow: 0.06, paint(p, view, step) {
    const s = legs(step), d = sink(step), back = view === 'back', side = view === 'side', a = (step * Math.PI) / 2, cx = 66, foot = 95
    const coal = tones('#4c6a58', '#22302c', '#121a1c'), shard = tones('#7fa67e', '#35564a', '#1b2d2b'), bone = tones('#b9cc7a', '#4a5f3c', '#1f2b26'), eye = hex('#d8ff4a'), lime = hex('#8fd03c')
    // One leg: up to a knee, out to the next, and down to a point; every joint pale and with a thorn on it.
    const leg = (at: Pt[], far = 1) => before(p, q => {
      const b = dim(bone, far), o = Math.sign(at[2][0] - at[0][0]) || 1, tone = (i: number): Fill => (x, y) => { const [x0, y0] = at[i], [x1, y1] = at[i + 1], l = Math.hypot(x1 - x0, y1 - y0) || 1, v = (((x + 0.5 - x0) * (y1 - y0) - (y + 0.5 - y0) * (x1 - x0)) / l) * (i ? o : 1), t = ((x - x0) * (x1 - x0) + (y - y0) * (y1 - y0)) / l; return v > 1.3 ? b[0] : v < -0.9 || t % 9 < 1 ? b[2] : b[1] }
      bar(q, at[0], at[1], 5, tone(0), 6); bar(q, at[1], at[2], 7, tone(1), 5); bar(q, at[2], at[3], 6, tone(2), 1.6)
      for (const i of [1, 2]) { const [x, y] = at[i], r = i === 1 ? 4 : 3.6; q.ellipse(x, y, r, r, round(x, y, r, r, b)); q.poly([[x - 2, y - 2], [x + o * (i === 1 ? 1 : 5), y - 8], [x + 2, y - 1]], b[0]) }
      for (const t of [0.35, 0.65]) { const x = at[2][0] + (at[3][0] - at[2][0]) * t, y = at[2][1] + (at[3][1] - at[2][1]) * t; q.poly([[x, y - 2], [x + o * 5, y - 2], [x, y + 2]], b[1]) }
    })
    const plate = (pts: Pt[], t = 1) => before(p, q => { const [x0, y0] = pts[0], [x1, y1] = pts[1], l = Math.hypot(x1 - x0, y1 - y0); q.poly(pts.map(([x, y]) => [x, y + d] as Pt), (x, y) => { const v = ((x - x0) * (y1 - y0) - (y - y0 - d) * (x1 - x0)) / l; return lit(Math.abs(v) < 1 ? shard[0] : Math.sin(v * 1.1 + y * 0.14) > 0.5 ? shard[2] : shard[1], t) }); q.line(pts[1][0], pts[1][1] + d, pts[2][0], pts[2][1] + d, shard[0]) })
    const hook = (x: number, y: number, o: number, long: number, i: number) => coil(p, [[x, y], [x + o * 3, y + long * 0.4], [x + o * 2 + Math.sin(a + i) * 1.4, y + long * 0.75], [x - o * 2 + Math.sin(a + i) * 1.6, y + long]], 4, 1, [bone[1], coal[1], coal[2]])
    // One of her young.
    const young = (x: number, y: number, o: number, i: number) => before(p, q => { const k = (step + i) % 2, b = y - (i === 1 && step === 2 ? 3 : 0); for (const u of [-1, 1]) for (const v of [0, 1, 2]) { const t = (v + k) % 2; q.line(x + u * 2, b, x + u * (4 + v), b - 4 + v, bone[1]); q.line(x + u * (4 + v), b - 4 + v, x + u * (5 + v) - t * u, b + 3, bone[1]) } q.ellipse(x - o * 2, b - 1.5, 3.6, 3.2, round(x - o * 2, b - 1.5, 3.6, 3.2, coal)); q.ellipse(x + o * 2, b, 2.6, 2.3, coal[1]); if (!back) { q.rect(x + o * 2 - 1, b - 1, 1, 1, eye); q.rect(x + o * 2 + 1, b - 1, 1, 1, eye) } })
    const lift = (i: number) => ((i % 2 ? s : -s) > 0 ? 4 : 0), go = (i: number) => (i % 2 ? s : -s)
    if (side) {
      const L = (x: number, kx: number, ky: number, ex: number, ey: number, fx: number, i: number, far = 1) => leg([[x, 52 + d], [kx + go(i), ky + d], [ex + go(i) * 2, ey + d - lift(i) * 0.5], [fx + go(i) * 4, foot - lift(i) - (far < 1 ? 3 : 0)]], far)
      L(58, 44, 24, 24, 48, 17, 1, 0.66); L(64, 58, 20, 42, 46, 40, 2, 0.66); L(74, 82, 18, 98, 44, 100, 3, 0.66); L(78, 94, 22, 110, 46, 115, 4, 0.66)
      plate([[52, 46], [64, 8], [72, 30], [64, 50]], 0.8)
      before(p, q => { q.ellipse(42, 46 + d, 22, 16, round(42, 46 + d, 22, 16, coal)); for (const [x, y] of [[30, 42], [38, 37], [36, 50], [48, 53]]) q.ellipse(x, y + d, 1.6, 1.4, lime) })
      plate([[32, 46], [14, 18], [30, 24], [44, 44]]); plate([[42, 46], [34, 8], [48, 20], [54, 46]]); plate([[54, 48], [56, 12], [66, 28], [66, 50]])
      before(p, q => q.ellipse(69, 52 + d, 12, 9, round(69, 52 + d, 12, 9, coal)))
      for (const [i, o] of [[0, 1], [1, -1]]) hook(90 + i * 6, 60 + d, o, 17 - i * 2, i * 2)
      before(p, q => { const x = 87, y = 53 + d; q.poly([[x - 6, y - 7], [x - 7, y - 16], [x, y - 9]], bone[1]); q.poly([[x + 1, y - 8], [x + 4, y - 15], [x + 7, y - 6]], bone[0]); q.ellipse(x, y, 11, 10, round(x, y, 11, 10, coal)); q.ellipse(x + 5, y - 1, 3, 3, lime); q.ellipse(x + 5.5, y - 1, 2.2, 2.2, eye); for (const [u, v] of [[-1, -4], [-2, 1], [8, 4], [2, 4]]) q.rect(x + u, y + v, 2, 2, eye) })
      L(56, 36, 18, 17, 46, 11, 2); L(62, 52, 14, 34, 44, 29, 3); L(74, 86, 14, 104, 42, 108, 4); L(78, 98, 18, 116, 44, 121, 1)
      young(50 + s * 2, 91, 1, 0); young(72 - s * 2, 89, 1, 1); young(90 + s, 91, 1, 2)
      return
    }
    const L = (u: number, x: number, y: number, kx: number, ky: number, ex: number, ey: number, fx: number, fy: number, i: number, far = 1) => leg([[cx + u * x, y + d], [cx + u * (kx + go(i)), ky + d], [cx + u * (ex + go(i)), ey + d - lift(i) * 0.5], [cx + u * (fx + go(i) * 2), fy - lift(i)]], far)
    const rear = (far: number) => { for (const u of [-1, 1]) { const j = u > 0 ? 0 : 1; L(u, 12, 46, 30, 22, 46, 42, 53, 84, 1 + j, far); L(u, 10, 48, 20, 26, 33, 50, 36, 82, 2 + j, far) } }
    const fore = (far: number) => { for (const u of [-1, 1]) { const j = u > 0 ? 0 : 1; L(u, 9, 52, 30, 10, 52, 36, 61, foot - 2, 3 + j, far); L(u, 8, 54, 21, 15, 37, 45, 42, foot, 4 + j, far) } }
    const shards = (t: number) => { for (const u of [-1, 1]) { plate([[cx + u * 8, 48], [cx + u * 28, 20], [cx + u * 27, 42], [cx + u * 16, 56]], t); plate([[cx + u * 4, 44], [cx + u * 15, 6], [cx + u * 21, 28], [cx + u * 12, 50]], t) } }
    if (back) {
      fore(0.66); hook(cx - 4, 64 + d, -1, 14, 0); hook(cx + 4, 64 + d, 1, 14, 2); rear(1); shards(0.85)
      before(p, q => { q.ellipse(cx, 50 + d, 20, 18, round(cx, 50 + d, 20, 18, coal)); for (const [x, y] of [[0, 46], [0, 54], [-7, 50], [7, 50], [0, 61]]) q.poly([[cx + x - 2, y + d], [cx + x, y - 3 + d], [cx + x + 2, y + d], [cx + x, y + 3 + d]], lime) })
      plate([[cx - 12, 54], [cx - 19, 24], [cx - 6, 34], [cx - 4, 52]]); plate([[cx + 12, 54], [cx + 19, 24], [cx + 6, 34], [cx + 4, 52]]); plate([[cx, 48], [cx, 18], [cx + 6, 34], [cx, 50], [cx - 6, 34]])
    } else {
      rear(0.66); shards(1); plate([[cx, 44], [cx, 12], [cx + 7, 30], [cx, 46], [cx - 7, 30]], 0.8)
      before(p, q => q.ellipse(cx, 50 + d, 16, 12, round(cx, 50 + d, 16, 12, coal)))
      fore(1)
      for (const u of [-1, 1]) { hook(cx + u * 9, 64 + d, u, 18, u); hook(cx + u * 4, 67 + d, u, 13, u * 2) }
      before(p, q => { const y = 56 + d; for (const u of [-1, 1]) q.poly([[cx + u * 2, y - 9], [cx + u * 8, y - 18], [cx + u * 11, y - 6]], u < 0 ? bone[0] : bone[1]); q.ellipse(cx, y, 13.5, 12, round(cx, y, 13.5, 12, coal)); for (const u of [-1, 1]) { q.ellipse(cx + u * 5.5, y + 1, 3.8, 3.8, lime); q.ellipse(cx + u * 5.5, y + 1, 2.9, 2.9, eye); q.rect(cx + u * 4.5 - 1, y + 1, 2, 2, INK); q.rect(cx + u * 4 - 1, y - 7, 2, 2, eye); q.rect(cx + u * 9 - 1, y - 5, 2, 2, eye); q.poly([[cx + u * 1, y + 8], [cx + u * 5, y + 8], [cx + u * 2, y + 13]], bone[0]) } })
    }
    const f = back ? -1 : 1
    young(cx - f * 17 + s * 2, 90, 1, 0); young(cx + f * 5 - s, 92, -1, 1); young(cx + f * 22 - s * 2, 89, -1, 2)
  }, spark(p, view, step) {
    const d = sink(step), web = hex('#dbe8df'), thread = (x0: number, y0: number, x1: number, y1: number, sag: number) => { for (let i = 0; i <= 40; i++) { const t = i / 40, x = x0 + (x1 - x0) * t, y = y0 + (y1 - y0) * t + Math.sin(t * Math.PI) * sag + d; if (!p.solid(x, y)) p.set(x, y, web) } }
    if (view === 'side') { thread(17, 44, 36, 18, 8); thread(14, 62, 32, 46, 6); thread(98, 18, 116, 42, 9); thread(105, 46, 118, 62, 6); return }
    for (const u of [-1, 1]) { thread(66 + u * 31, 10, 66 + u * 53, 36, 12); thread(66 + u * 29, 24, 66 + u * 54, 48, 9); thread(66 + u * 40, 60, 66 + u * 57, 58, 5); thread(66 + u * 20, 14, 66 + u * 30, 11, 4) }
  } },

  /** A hooded ghost with nothing in its hood: a black cloak bound with chains, its peak torn by the wind into blue wisps, its skirts turning to violet light that streams into an open lantern of old bronze, where it keeps the spells it has caught. */
  spellQueller: { w: 116, h: 106, body: 44, flies: true, glow: 0.22, paint(p, view, step) {
    const d = sink(step), back = view === 'back', side = view === 'side', a = (step * Math.PI) / 2, e = back ? -1 : 1, cx = side ? 42 : back ? 74 : 42, X = (u: number) => cx + e * u, w = (i: number) => Math.sin(a + i * 1.5) * 1.8
    const night = hex('#1a1730'), cloak = hex('#332a56'), fold = hex('#54418a'), violet = hex('#8648d8'), orchid = hex('#bd84ff'), pale = hex('#f0dcff'), wisp = tones('#a8e4ff', '#4f8fd0', '#2a3f78'), iron = tones('#a9a2bc', '#686078', '#1f1a2c'), bronze = tones('#e0aa5c', '#96642f', '#4f331f')
    const lx = X(48) + w(0) * 0.6, ly = 42 + d
    const wind = (list: Pt[][], wide: number) => before(p, q => list.forEach((at, i) => lock(q, at.map(([x, y], k) => [X(x) + w(i + k) * k * 0.5, y + d + w(i + k + 2) * k * 0.5] as Pt), wide, wisp)))
    // The cloak, black above and brighter the lower it hangs.
    const cloth = (pts: Pt[], x0: number, half: number) => before(p, q => q.poly(pts.map(([x, y]) => [X(x), y + d] as Pt), (x, y) => { const k = (x - x0) / (half * (0.5 + (y - 48) / 70)), n = Math.sin(k * 8 + Math.sin(y * 0.12 + a) * 0.7), t = (y - d - 60) / 40; return n > 0.55 ? (t > 0.72 ? pale : t > 0.35 ? orchid : t > 0 ? violet : fold) : n < -0.45 ? (t > 0.6 ? fold : night) : t > 0.7 ? violet : t > 0.3 ? fold : cloak }))
    const stream = () => before(p, q => band(q, [[X(-8), 91 + d], [X(10), 96 + d + w(1)], [X(28), 90 + d + w(2)], [X(38), 78 + d], [lx, 68 + d]], t => 3 + 10 * Math.min(1, t * 3.5) - t * 3 + Math.sin(t * 9 + a) * 2, (v, t) => { const n = Math.sin(v * 5 + t * 9 - a); return n > 0.6 ? pale : n > -0.1 ? orchid : n > -0.75 ? violet : fold }))
    const lantern = () => {
      chain(p, [[X(30), 43 + d], [X(38), 30 + d], [lx, ly - 4]], iron)
      before(p, q => { const o = e; q.poly([[lx + o * 10, ly + 15], [lx + o * 18, ly + 19], [lx + o * 18, ly + 48], [lx + o * 10, ly + 44]], (x, y) => ((x + y) % 11 < 3 ? WHITE : hex('#c9a8f0'))); q.line(lx + o * 18, ly + 19, lx + o * 18, ly + 47, bronze[1]); q.line(lx + o * 10, ly + 15, lx + o * 18, ly + 19, bronze[0]); q.line(lx + o * 10, ly + 44, lx + o * 18, ly + 48, bronze[1]) })
      before(p, q => {
        q.rect(lx - 10, ly + 14, 20, 32, (x, y) => { const r = Math.hypot(x - lx, (y - ly - 27) * 0.8), g = Math.sin(r * 0.9 - a + Math.atan2(y - ly - 27, x - lx)); return r < 3 ? WHITE : g > 0.5 ? pale : g > -0.3 ? orchid : g > -0.8 ? violet : hex('#4c2a9a') })
        for (const u of [-10, 8]) q.rect(lx + u, ly + 14, 2, 32, u < 0 ? bronze[0] : bronze[2]); q.rect(lx - 12, ly + 45, 24, 3, x => (x < lx - 2 ? bronze[0] : bronze[1])); q.rect(lx - 10, ly + 48, 20, 2, bronze[2])
      })
      before(p, q => { q.poly([[lx - 14, ly + 14], [lx - 11, ly + 8], [lx - 5, ly + 5], [lx - 4, ly + 1], [lx + 4, ly + 1], [lx + 5, ly + 5], [lx + 11, ly + 8], [lx + 14, ly + 14]], (x, y) => (y > ly + 12 ? bronze[2] : x < lx - 3 ? bronze[0] : x > lx + 6 ? bronze[2] : bronze[1])); for (const u of [-1, 1]) { q.line(lx + u * 13, ly + 12, lx + u * 15, ly + 7, bronze[0], 2) } })
      before(p, q => { q.ellipse(lx, ly - 2, 4, 4, bronze[1]); q.ellipse(lx - 0.5, ly - 2.5, 3.4, 3.4, bronze[0]) }); p.ellipse(lx, ly - 2, 2, 2, night)
    }
    const sleeve = (pts: Pt[]) => before(p, q => q.poly(pts.map(([x, y]) => [X(x), y + d] as Pt), (x, y) => { const n = Math.sin((x - y) * 0.55); return n > 0.6 ? fold : n < -0.5 ? night : cloak }))
    const bonds = () => before(p, q => { chain(q, [[X(-15), 57 + d], [X(-4), 63 + d], [X(12), 58 + d]], iron); chain(q, [[X(-13), 66 + d], [X(0), 66 + d], [X(13), 64 + d]], iron); chain(q, [[X(4), 66 + d], [X(7) + w(0), 75 + d], [X(5) + w(1) * 1.5, 84 + d]], iron) })
    const loose = () => before(p, q => chain(q, [[X(-14), 57 + d], [X(-24), 62 + d + w(0)], [X(-35), 58 + d + w(1) * 1.4]], iron))
    const arm = () => sleeve([[8, 48], [20, 44], [31, 39 + w(0) * 0.4], [33, 45], [30, 54], [33, 60], [24, 60], [14, 62]])
    const skirts: Pt[] = [[-13, 50], [12, 50], [13, 62], [17, 78], [23, 94 + w(0)], [15, 91], [11, 100 + w(1)], [4, 93], [-3, 101 + w(2)], [-9, 93], [-16, 100 + w(3)], [-18, 90], [-27, 94 + w(4)], [-19, 76], [-14, 62]]
    wind([[[-2, 15], [-12, 11], [-20, 15], [-30, 11]], [[-4, 20], [-14, 19], [-23, 24], [-35, 21]], [[-6, 27], [-16, 27], [-23, 33], [-36, 32]], [[-8, 33], [-16, 36], [-23, 42], [-34, 43]], [[-8, 40], [-15, 45], [-20, 53], [-29, 56]], [[-10, 47], [-16, 54], [-18, 64], [-25, 72]]], 7)
    loose()
    if (back) { arm(); lantern(); stream() }
    cloth(side ? skirts.map(([x, y]) => [x > 0 ? x * 0.8 : x * 0.9, y] as Pt) : skirts, cx, 24)
    if (side) {
      before(p, q => q.poly(([[-14, 54], [-15, 46], [-8, 40], [6, 42], [13, 50], [11, 58], [-4, 61]] as Pt[]).map(([x, y]) => [X(x), y + d] as Pt), (x, y) => ((x * 2 + y) % 13 < 3 ? fold : cloak)))
      before(p, q => { const pt = (l: Pt[]) => l.map(([x, y]) => [X(x), y + d] as Pt); q.poly(pt([[-12, 46], [-13, 32], [-7, 21], [4, 14], [15, 8], [14, 20], [13, 30], [12, 42], [4, 49]]), (x, y) => (x < X(-8) ? wisp[2] : (x + y) % 9 < 2 ? fold : cloak)); q.poly(pt([[13, 13], [14, 22], [13, 32], [11, 43], [4, 44], [2, 34], [5, 22]]), hex('#08070f')); q.line(X(-7), 21 + d, X(14), 8 + d, wisp[0], 2); q.line(X(5), 22 + d, X(2), 34 + d, fold); q.line(X(2), 34 + d, X(4), 44 + d, fold) })
    } else {
      before(p, q => q.poly(([[-17, 56], [-15, 46], [-6, 41], [7, 41], [15, 47], [17, 56], [6, 62], [-6, 62]] as Pt[]).map(([x, y]) => [X(x), y + d] as Pt), (x, y) => ((x * 2 + y) % 13 < 3 ? fold : cloak)))
      before(p, q => { const pt = (l: Pt[]) => l.map(([x, y]) => [X(x), y + d] as Pt); q.poly(pt([[-12, 46], [-14, 34], [-10, 22], [-3, 14], [8, 6], [9, 16], [13, 26], [14, 36], [11, 46], [0, 51]]), (x, y) => ((x - cx) * e < -9 ? wisp[2] : (x + y) % 9 < 2 ? fold : cloak)); q.line(X(-10), 22 + d, X(-3), 13 + d, wisp[0], 2); q.line(X(-3), 13 + d, X(7), 6 + d, wisp[0], 2); if (back) { q.line(X(7), 8 + d, X(0), 26 + d, night); q.line(X(0), 26 + d, X(-1), 48 + d, night) } else q.poly(pt([[3, 15], [9, 25], [10, 36], [7, 44], [1, 47], [-5, 44], [-8, 35], [-6, 24]]), hex('#08070f')) })
    }
    bonds(); wind([[[-6, 19], [-12, 22], [-18, 20], [-27, 25]], [[-9, 30], [-15, 33], [-20, 40], [-28, 41]]], 5)
    if (!back) { stream(); arm(); lantern() }
  }, spark(p, view, step) {
    const d = sink(step), back = view === 'back', lx = (view === 'side' ? 90 : back ? 26 : 90) + [0, 1, 0, -1][step]
    for (let i = 0; i < 5; i++) { const t = (chance(i + 5) + step / 4) % 1; p.rect(lx - (back ? -1 : 1) * (40 - t * 36), 99 + d - t * t * 30 - chance(i) * 7, t > 0.5 ? 2 : 1, 1, WHITE) }
    // Two sparks far back in the hood, which now and then go out.
    if (!back && step !== 2) { const g = hex('#c58cff'); if (view === 'side') p.rect(51, 30 + d, 2, 2, g); else { p.rect(38, 32 + d, 2, 2, g); p.rect(44, 32 + d, 2, 2, g) } }
  } },

  /** The heretic on guard in the streets of Thraben: a great mane of pale curls blown out to one side as far as her knees, a heavy collar and shoulder of old bronze over dark leather and belts, a long white coat lined with orange, and her rapier held low in a golden basket, its point up at whoever comes. */
  thaliaHereticCathar: { w: 116, h: 92, body: 46, paint(p, view, step) {
    const s = legs(step), d = sink(step), foot = 89, back = view === 'back', side = view === 'side', a = (step * Math.PI) / 2, e = back ? -1 : 1, cx = side ? 56 : 58 + e * 6, X = (u: number) => cx + e * u, w = (i: number) => Math.sin(a + i * 1.3) * 1.6
    const skin = tones('#ffe3cb', '#f1c9a8', '#c99078'), mane = tones('#fffbe8', '#e9dfc0', '#b3a482'), ash = tones('#f1e7c8', '#d0c29a', '#94855f'), bronze = tones('#f2da80', '#b0923e', '#64501f'), hide = tones('#7c604a', '#4b3a32', '#2b2226'), coat = tones('#fffdf6', '#e4dccf', '#a9a2ab'), orange = tones('#ffb45c', '#e07e30', '#9c4a24'), steel = tones('#ffffff', '#cfd8e4', '#7f8a9c')
    const hx = side ? cx + 5 : X(-1), hy = 32 + d, hip = 64 + d
    const leg = (at: Pt[], far: number) => before(p, q => { const h = dim(hide, far); limb(q, at, 9, (u, v) => ((u + (Math.floor(v / 3) % 2) * 2) % 4 === 0 ? h[0] : h[1]), 7); const [x, y] = at[2]; q.rect(x - 4, y - 9, 8, 9, u => (u < x - 2 ? lit(hex('#9a7048'), far) : lit(hex('#6b4a34'), far))); q.poly([[x - 4, y - 2], [x + 4, y - 2], [x + (side ? 8 : 5), y + 1], [x + (side ? 8 : 5), y + 3], [x - 4, y + 3]], lit(hex('#5a3e30'), far)); q.rect(x - 4, y - 6, 8, 1, lit(bronze[0], far)); q.rect(x - 5, y - 10, 10, 2, lit(bronze[1], far)) })
    // Sleeves of dark leather, a bracer with studs, and bare fingers.
    const arm = (at: Pt[], far = 1) => before(p, q => { const h = dim(hide, far); limb(q, [at[0], at[1]], 7.5, round(at[0][0], (at[0][1] + at[1][1]) / 2, 6, 10, h), 6.5); limb(q, [at[1], at[2]], 7.5, round((at[1][0] + at[2][0]) / 2, (at[1][1] + at[2][1]) / 2, 6, 9, dim(tones('#a07a56', '#6d4f38', '#3f2d27'), far)), 6.5); const [x, y] = at[2]; for (const t of [0.3, 0.75]) q.rect(at[1][0] + (x - at[1][0]) * t - 1, at[1][1] + (y - at[1][1]) * t - 1, 2, 2, lit(bronze[0], far)); q.ellipse(x, y + 2, 3.6, 3.4, lit(skin[1], far)); q.ellipse(x, y, 3.8, 3, h[1]) })
    const rapier = (x: number, y: number, tx: number, ty: number) => {
      const l = Math.hypot(tx - x, ty - y), u = (tx - x) / l, v = (ty - y) / l
      before(p, q => { bar(q, [x, y], [tx, ty], 3.2, steel[1], 1.2); const o = v < 0 ? 1 : -1; q.line(x + v * o * 0.8, y - u * o * 0.8, tx, ty, steel[0]) })
      before(p, q => { q.ellipse(x + u * 2, y + v * 2, 5.4, 5.4, bronze[1]); q.ellipse(x + u * 2 - 0.6, y + v * 2 - 0.6, 4.4, 4.4, bronze[0]); q.ellipse(x + u, y + v, 3, 3, hide[1]); q.line(x - v * 4 + u * 4, y + u * 4 + v * 4, x + v * 4 - u, y - u * 4 - v, bronze[0]); bar(q, [x + u * 5 - v * 8, y + v * 5 + u * 8], [x + u * 5 + v * 8, y + v * 5 - u * 8], 2.4, bronze[0]); q.ellipse(x - u * 6, y - v * 6, 2.2, 2.2, bronze[0]) })
    }
    // Her hair: lock upon lock, each in waves that grow toward its end, and only the whole of it with a dark edge.
    const curls = (list: [number, number, number, number, number][]) => before(p, q => list.forEach(([x0, y0, x1, y1, wide], i) => {
      const n = 9, l = Math.hypot(x1 - x0, y1 - y0) || 1, nx = -(y1 - y0) / l, ny = (x1 - x0) / l, at: Pt[] = []
      for (let k = 0; k <= n; k++) { const f = k / n, z = Math.sin(k * 1.55 + i * 2.3 - a) * (0.5 + f * 2.4) + w(i) * f; at.push([X(x0 + (x1 - x0) * f + nx * z), y0 + (y1 - y0) * f + ny * z + d]) }
      const t = i % 3 === 1 ? ash : mane; band(q, at, k => wide * (1 - k ** 2.2) + 1.2, v => (e * v > 0.5 ? t[0] : e * v < -0.6 ? t[2] : Math.abs(v + 0.1) < 0.14 ? ash[1] : t[1]))
    }))
    const far = () => curls([[0, 23, -28, 13, 7], [0, 46, -26, 72, 8], [-1, 25, -38, 21, 8], [-2, 44, -36, 66, 8], [-2, 28, -43, 30, 8], [-2, 41, -41, 58, 9], [-2, 33, -44, 40, 9], [-2, 37, -42, 50, 9], [-3, 26, -32, 27, 7], [-3, 42, -30, 59, 7], [-3, 31, -36, 36, 7], [-3, 37, -34, 47, 7]])
    // One half of her coat stands out on the wind behind her, and shows its lining below.
    const skirt = () => before(p, q => {
      const pt = (l: Pt[]) => l.map(([x, y], i) => [X(x) + w(i) * 0.5, y + d + (x < -20 ? w(i + 1) * 0.8 : 0)] as Pt), folds = (t: Tones, k: number) => (x: number, y: number): RGB => { const n = Math.sin(Math.atan2(y - 54 - d, Math.abs(x - X(4))) * k); return n > 0.6 ? t[2] : n < -0.3 ? t[0] : t[1] }
      q.poly(pt([[-3, 64], [-24, 68], [-37, 72], [-34, 77], [-37, 83], [-27, 80], [-20, 84], [-13, 78], [-4, 77]]), folds(orange, 15))
      q.poly(pt([[-3, 61], [-16, 64], [-30, 61], [-43, 65], [-39, 69], [-42, 75], [-31, 72], [-23, 76], [-14, 70], [-4, 70]]), folds(coat, 19))
    })
    const tails = () => before(p, q => {
      const k = side ? 6 : 11, pt = (l: Pt[], u = 1) => l.map(([x, y]) => [X(x * u), y + d] as Pt), fold = (x: number, y: number) => { const n = Math.sin((x - cx) * 0.8 - y * 0.1); return n > 0.7 ? coat[2] : n < -0.4 ? coat[0] : coat[1] }
      if (back) { q.poly(pt([[-9, 62], [9, 62], [k + 7, 80 + s], [k, 82], [4, 79], [0, 83], [-5, 79], [-k, 82], [-k - 7, 80 - s]]), fold); return }
      for (const u of [-1, 1]) { q.poly(pt([[1, 65], [6, 65], [k + 3, 80 + s * u], [k - 2, 78]], u), orange[u > 0 ? 1 : 0]); q.poly(pt([[3, 63], [9, 62], [k + 8, 77 + s * u], [k + 2, 81 + s * u]], u), fold) }
    })
    const body = () => {
      before(p, q => { const k = side ? 7.5 : 9.5; q.poly([[cx - k, 46 + d], [cx + k, 46 + d], [cx + k, 54 + d], [cx + k - 2, 66 + d], [cx - k + 2, 66 + d], [cx - k, 54 + d]], round(cx, 56 + d, k, 12, hide)); if (!back) { const m = side ? cx + 3 : cx; q.poly([[m - 5, 46 + d], [m + 5, 46 + d], [m + 5, 55 + d], [m, 59 + d], [m - 5, 55 + d]], round(m, 52 + d, 6, 8, bronze)); q.line(m, 47 + d, m, 57 + d, bronze[2]) } else q.rect(cx - 1, 48 + d, 2, 14, hide[0]) })
      before(p, q => { const k = side ? 7 : 9; q.rect(cx - k, 60 + d, k * 2, 2, hex('#8f6a42')); q.rect(cx - k - 1, 63 + d, k * 2 + 2, 3, hex('#6b4a34')); q.line(X(-k + 1), 50 + d, X(k - 2), 61 + d, hex('#8f6a42'), 2); q.rect(X(k - 3) - 2, 62 + d, 5, 6, hex('#8f6a42')); q.rect(X(k - 3) - 2, 62 + d, 5, 2, hex('#b98d5c')); if (!back) { q.rect(cx - 2 + (side ? 3 : 0), 62 + d, 5, 5, bronze[0]); q.rect(cx - 1 + (side ? 3 : 0), 64 + d, 3, 1, hide[1]) } })
    }
    // The bronze shoulder, three plates one over another.
    const pauldron = (x: number, o: number, t = 1, k = 1) => { for (const [v, r] of [[8, 6.4], [4, 7.6], [0, 8.4]]) before(p, q => { const y = 49 + v + d; q.ellipse(x + o * v * 0.35, y, r * k, 4.6 * k, round(x + o * v * 0.35, y, r * k, 4.6 * k, dim(bronze, t))) }); p.ellipse(x - 1, 48 + d, 1.8, 1.8, lit(bronze[2], t)); p.set(x - 1.5, 47 + d, lit(bronze[0], t)) }
    const gorget = () => before(p, q => { const k = side ? 7 : 9; q.poly([[cx - k, 41 + d], [cx + k, 41 + d], [cx + k + 1, 48 + d], [cx, 51 + d], [cx - k - 1, 48 + d]], round(cx, 45 + d, k, 6, bronze)); q.line(cx - k + 1, 45 + d, cx + k - 2, 45 + d, bronze[2]) })
    const head = () => {
      before(p, q => {
        if (side) { q.ellipse(hx, hy, 9, 10, round(hx, hy, 9, 10, skin)); q.poly([[hx + 7, hy - 1], [hx + 11, hy + 3], [hx + 7, hy + 5]], skin[1]); q.rect(hx + 4, hy - 1, 2, 4, hex('#3d5a80')); q.rect(hx + 4, hy - 1, 3, 1, INK); q.line(hx + 2, hy - 5, hx + 7, hy - 3, hex('#8a7654')); q.rect(hx + 5, hy + 6, 3, 1, hex('#b0524c')); return }
        q.ellipse(hx, hy, 9.6, 10, round(hx, hy, 10, 10, skin)); if (back) return
        // A level look from under her brows.
        for (const u of [-1, 1]) { const x = hx + u * 4 - 1; q.rect(x, hy, 2, 4, hex('#3d5a80')); q.rect(x + (u < 0 ? -1 : 0), hy, 3, 1, INK); q.set(x, hy + 1, WHITE); q.line(hx + u * 7, hy - 4, hx + u * 2, hy - 2, hex('#8a7654')) } q.set(hx, hy + 4, skin[2]); q.rect(hx - 2, hy + 7, 4, 1, hex('#b0524c'))
      })
    }
    const sway = s * 1.5
    if (side) {
      far(); skirt(); arm([[cx - 1, 51 + d], [cx - 8, 58 + d], [cx - 12 - sway, 67 + d]], 0.75)
      leg([[cx + 1, hip], [cx + 3 - s * 6, 76 + d], [cx - 3 - s * 10, foot - 3 - (s > 0 ? 3 : 0)]], 0.72); leg([[cx - 1, hip], [cx + 6 + s * 5, 75 + d], [cx + 4 + s * 10, foot - 3 - (s < 0 ? 3 : 0)]], 1)
      tails(); body(); gorget(); head()
      before(p, q => q.poly([[hx - 10, hy + 9], [hx - 11, hy - 2], [hx - 7, hy - 10], [hx, hy - 13], [hx + 7, hy - 10], [hx + 9, hy - 5], [hx + 3, hy - 6], [hx, hy], [hx - 2, hy + 11]], round(hx, hy, 11, 13, mane))); curls([[-1, 24, -20, 28, 7], [-2, 42, -15, 56, 6], [-1, 31, -22, 37, 7], [-2, 37, -20, 47, 7]])
      const hand: Pt = [cx + 20 + sway, 63 + d]; pauldron(cx, -1); rapier(hand[0], hand[1], 111, 30 + d + s); arm([[cx + 3, 55 + d], [cx + 9, 63 + d], hand])
      return
    }
    const hand: Pt = [X(-20) - e * sway, 66 + d], sword = () => { rapier(hand[0], hand[1], X(-58), 30 + d + s); arm([[X(-8), 51 + d], [X(-13), 60 + d], hand]) }, guard = () => arm([[X(11), 53 + d], [X(18), 60 + d], [X(20), 69 + d + sway]])
    if (!back) { far(); skirt() } else { sword(); guard() }
    leg([[X(-4), hip], [X(-9), 76 + d], [X(-11), foot - 3 - (s > 0 ? 4 : 0)]], 1); leg([[X(4), hip], [X(9), 75 + d], [X(11), foot - 3 - (s < 0 ? 4 : 0)]], 0.82)
    tails(); body()
    if (!back) { pauldron(X(-10), -e, 1, 0.8); guard(); pauldron(X(11), e); gorget(); head() } else { pauldron(X(-10), -e, 1, 0.8); pauldron(X(11), e); gorget(); head(); skirt(); far() }
    before(p, q => q.poly(back ? [[hx - 11, hy + 12], [hx - 11, hy - 3], [hx - 6, hy - 12], [hx + 5, hy - 12], [hx + 11, hy - 3], [hx + 11, hy + 12], [hx, hy + 16]] : [[hx - 12, hy + 8], [hx - 11, hy - 6], [hx - 5, hy - 12], [hx + 4, hy - 13], [hx + 10, hy - 7], [hx + 11, hy + 2], [hx + 9, hy + 7], [hx + 8, hy - 2], [hx + 4, hy - 8], [hx - 3, hy - 6], [hx - 7, hy - 1], [hx - 8, hy + 10]], round(hx, hy, 11, 13, mane)))
    if (back) curls([[8, 28, 8, 58, 7], [-5, 23, -32, 30, 8], [4, 24, 0, 66, 8], [-5, 24, -30, 44, 8], [0, 23, -9, 68, 8], [-4, 24, -24, 56, 8], [-2, 23, -17, 64, 7]])
    else { curls([[-7, 24, -22, 30, 7], [-9, 40, -15, 58, 6], [-8, 29, -23, 38, 7], [-9, 35, -20, 49, 7]]); sword() }
  } },

  /** A dead woman up again with a hatchet, and her own ghost out of her in one leap: she is gray blue and grim, with long red hair, a laced jerkin of rust leather, orange gauntlets and tall buckled boots; it is the same woman all in yellow light, hands thrown up, and can't believe what it sees. */
  hauntedDead: { w: 120, h: 96, body: 46, glow: 0.2, paint(p, view, step) {
    const s = legs(step), d = sink(step), back = view === 'back', side = view === 'side', a = (step * Math.PI) / 2, e = back ? -1 : 1, foot = 93, cx = side ? 78 : back ? 80 : 40, gx = side ? 34 : back ? 36 : 84, gy = [-1, 0, 1, 0][step]
    interface Cloth { skin: Tones; hair: Tones; vest: Tones; glove: Tones; hose: Tones; boot: Tones; brass: RGB; lace: RGB }
    const gold = tones('#fffbd2', '#fff08a', '#e8bd3c'), amber = tones('#fff6a8', '#f6d552', '#c98f2a')
    const dead: Cloth = { skin: tones('#c3d2e4', '#8ba0bc', '#56678a'), hair: tones('#f08a4a', '#bb4a24', '#712a20'), vest: tones('#c97a48', '#8f4b2e', '#552b26'), glove: tones('#f08050', '#c14e30', '#7a2d26'), hose: tones('#85694a', '#5b4636', '#382b2a'), boot: tones('#a06a44', '#6c4430', '#402a28'), brass: hex('#e0b860'), lace: hex('#e8c49a') }
    const soul: Cloth = { skin: gold, hair: tones('#ffffff', '#fff6b4', '#f0cc50'), vest: amber, glove: gold, hose: amber, boot: gold, brass: hex('#b87a20'), lace: hex('#b87a20') }
    const leg = (c: Cloth, at: Pt[], far: number, turn = 0) => before(p, q => {
      limb(q, [at[0], at[1]], 10, round((at[0][0] + at[1][0]) / 2, (at[0][1] + at[1][1]) / 2, 8, 12, dim(c.hose, far)), 8.5); const [x, y] = at[2]
      limb(q, [at[1], at[2]], 9, round((at[1][0] + x) / 2, (at[1][1] + y) / 2, 7, 12, dim(c.boot, far)), 7)
      if (turn) q.poly([[x - 3, y - 2], [x + 3, y], [x + turn * 5, y + 8], [x + turn * 1, y + 7]], lit(c.boot[1], far)); else q.poly([[x - 4, y - 2], [x + 4, y - 2], [x + (side ? 8 : 5), y + 1], [x + (side ? 8 : 5), y + 3], [x - 4, y + 3]], lit(c.boot[2], far))
      const k = at[1]; q.rect(k[0] - 5, k[1], 10, 2, lit(c.boot[2], far)); q.rect(k[0] - 1, k[1] - 1, 4, 4, lit(c.brass, far)); q.rect(k[0], k[1], 2, 2, lit(c.boot[2], far))
    })
    const arm = (c: Cloth, at: Pt[], far: number, open: number) => before(p, q => {
      limb(q, [at[0], at[1]], 6.5, round(at[0][0], (at[0][1] + at[1][1]) / 2, 5, 9, dim(c.skin, far)), 6); q.ellipse(at[0][0], at[0][1], 4.6, 4, lit(c.vest[1], far))
      const [x, y] = at[2]; limb(q, [at[1], at[2]], 6.5, round((at[1][0] + x) / 2, (at[1][1] + y) / 2, 5, 8, dim(c.glove, far)), 7); q.ellipse(x, y, 4, 4, lit(c.glove[1], far))
      // Fingers: spread upward in fright, hanging like claws, or closed.
      if (open) for (let i = 0; i < 4; i++) bar(q, [x - 2.6 + i * 1.8, y + open * 2], [x - 5 + i * 3.4, y + open * (8 - Math.abs(i - 1.5))], 2, lit(i % 2 ? c.glove[1] : c.glove[0], far), 1.4); else for (const v of [-2, 0, 2]) q.rect(x - 3, y + v, 6, 1, lit(c.glove[2], far))
    })
    const trunk = (c: Cloth, x: number, top: number, lean: number, kick: number) => before(p, q => {
      const k = side ? 7 : 9, h = top + 20
      q.poly([[x - k + lean, top], [x + k + lean, top], [x + k - 1, top + 9], [x + k - 2, h - 3], [x + k + 3, h + 7 + kick], [x + 3, h + 5], [x, h + 8], [x - 4, h + 5], [x - k - 3, h + 7 - kick], [x - k + 2, h - 3], [x - k + 1, top + 9]], round(x, top + 11, k + 1, 15, c.vest))
      if (!back) { const m = side ? x + 4 : x; q.rect(m - 1 + lean * 0.6, top + 1, 3, 6, c.skin[0]); for (let i = 0; i < 4; i++) { q.line(m - 3, top + 7 + i * 3, m + 2, top + 9 + i * 3, c.lace); q.set(m + 2, top + 7 + i * 3, c.lace) } }
      q.line(x - e * (k - 2) + lean, top + 2, x + e * (k - 3), h - 3, c.hose[2], 2); q.rect(x - k + 1, h - 3, k * 2 - 2, 3, c.glove[1]); q.rect(x - k + 1, h - 1, k * 2 - 2, 1, c.glove[2]); q.rect(x + e * (k - 4) - 2, h - 3, 5, 5, c.hose[1])
    })
    const strands = (c: Cloth, hx: number, hy: number, list: Pt[][], wide: number) => before(p, q => list.forEach((at, i) => lock(q, at.map(([x, y], k) => [hx + (side ? x : e * x) + Math.sin(a + i + k) * k * 0.8, hy + y + Math.cos(a + i * 1.4 + k) * k * 0.6] as Pt), wide, c.hair, 1)))
    const head = (c: Cloth, hx: number, hy: number, ghost: boolean) => {
      before(p, q => {
        q.ellipse(hx, hy, side ? 9 : 9.6, 10, round(hx, hy, 10, 10, c.skin)); if (back) return
        const dark = ghost ? hex('#8a5410') : INK, n = side ? [1] : [-1, 1]
        if (side) q.poly([[hx + 7, hy - 1], [hx + 11, hy + 3], [hx + 7, hy + 5]], c.skin[1])
        for (const u of n) { const x = side ? hx + 4 : hx + u * 4 - 1
          if (ghost) { q.ellipse(x + 1, hy + 0.5, 2.4, 3, dark); q.rect(x, hy - 1, 1, 2, WHITE) } else { q.rect(x - 1, hy - 1, 4, 4, c.skin[2]); q.rect(x, hy, 2, 3, WHITE); q.rect(x + (u < 0 ? 1 : 0), hy + 1, 1, 1, dark); q.line(x + 1 + u * 2.5, hy - 4, x + 1 - u * 2, hy - 1, c.hair[2], 1) } }
        const m = side ? hx + 6 : hx; if (ghost) q.ellipse(m, hy + 6.5, side ? 1.6 : 2.2, 2.6, dark); else { q.rect(m - 3, hy + 5, side ? 4 : 6, 3, dark); for (let i = 0; i < (side ? 2 : 3); i++) q.rect(m - 3 + i * 2, hy + 5, 1, 1, WHITE) }
      })
      // Hair parted in the middle and hanging past the shoulders.
      before(p, q => q.poly(back ? [[hx - 11, hy + 12], [hx - 11, hy - 3], [hx - 6, hy - 11], [hx + 6, hy - 11], [hx + 11, hy - 3], [hx + 11, hy + 12], [hx + 4, hy + 16], [hx - 5, hy + 15]] : side ? [[hx - 11, hy + 13], [hx - 11, hy - 3], [hx - 6, hy - 11], [hx + 3, hy - 12], [hx + 9, hy - 7], [hx + 8, hy - 4], [hx + 3, hy - 6], [hx + 1, hy + 2], [hx - 1, hy + 14]] : [[hx - 12, hy + 12], [hx - 11, hy - 4], [hx - 5, hy - 12], [hx + 5, hy - 12], [hx + 11, hy - 4], [hx + 12, hy + 12], [hx + 7, hy + 8], [hx + 8, hy - 2], [hx + 1, hy - 8], [hx - 7, hy - 2], [hx - 7, hy + 9]], (x, y) => { const k = (x - hx) / 11; return Math.sin(x * 1.1 + y * 0.12) > 0.55 ? c.hair[0] : k > 0.45 || y > hy + 9 ? c.hair[2] : c.hair[1] }))
    }
    const hatchet = (x: number, y: number, o: number) => before(p, q => { bar(q, [x + o * 3, y + 9], [x - o * 5, y - 14], 3, hex('#a87848')); q.line(x + o * 2, y + 8, x - o * 5, y - 13, hex('#d8a870')); q.poly([[x - o * 2, y - 17], [x - o * 6, y - 18], [x - o * 15, y - 15], [x - o * 14, y - 6], [x - o * 5, y - 10], [x - o * 2, y - 11]], u => ((u - x) * o < -12 ? WHITE : (u - x) * o < -8 ? hex('#c3ccda') : hex('#78839a'))) })
    // The light that it tears loose with it: thin flames side by side, from her back to its feet and round behind them both.
    const light = (at: Pt[], wide: number, i: number) => before(p, q => { for (let n = 0; n < 5; n++) { const o = (n - 2) * wide, turn = (t: number) => Math.sin(t * 7 + n * 2.1 + i - a) * 2.4; band(q, curve(at, 6).map(([x, y], k, l) => { const t = k / (l.length - 1), far = Math.sin(Math.min(1, t * 1.4) * Math.PI * 0.5) * (0.4 + t); return [x + turn(t) * 0.4, y + o * far + turn(t)] as Pt }), t => 0.8 + 4.6 * Math.sin((0.12 + t * 0.88) * Math.PI), v => (n % 2 ? (v < 0 ? hex('#fbe27a') : hex('#eeb23e')) : v < 0 ? hex('#e08f34') : hex('#a85a30'))) } })
    const G = (u: number) => gx + e * u, Z = (u: number) => cx + e * u, gt = 32 + gy
    // The ghost, in the air.
    const ghost = () => {
      const hx = side ? gx + 5 : G(2), hy = gt - 9, c = soul
      if (side) { strands(c, hx, hy, [[[-3, -7], [-11, -10], [-18, -6], [-27, -9]], [[-5, -2], [-13, -2], [-19, 3], [-28, 2]], [[-5, 4], [-12, 6], [-17, 12], [-25, 13]], [[-6, 9], [-11, 14], [-14, 21], [-20, 24]]], 7); arm(c, [[gx + 2, gt + 4], [gx + 14, gt + 2], [gx + 20, gt - 7]], 0.9, -1); leg(c, [[gx + 2, gt + 21], [gx + 12, gt + 29], [gx + 2, gt + 37 + s]], 0.88, -1); leg(c, [[gx - 1, gt + 21], [gx - 8, gt + 32], [gx - 20, gt + 39 - s]], 1, -1); trunk(c, gx, gt, 1, 0); head(c, hx, hy, true); arm(c, [[gx - 2, gt + 4], [gx + 1, gt + 14], [gx + 13, gt + 8]], 1, -1); return }
      const limbs = () => { arm(c, [[G(-8), gt + 4], [G(-18), gt + 3], [G(-21), gt - 7 - s]], 1, -1); arm(c, [[G(8), gt + 4], [G(19), gt + 6], [G(25), gt - 4 + s]], 0.94, -1) }
      if (back) limbs(); else strands(c, hx, hy, [[[3, -8], [-3, -13], [-10, -12], [-17, -16]], [[-2, -7], [-9, -10], [-15, -7], [-23, -10]], [[-6, -2], [-12, -4], [-18, 0], [-24, -2]], [[-7, 3], [-12, 4], [-16, 8], [-21, 7]]], 6.5)
      leg(c, [[G(4), gt + 21], [G(17), gt + 28], [G(8), gt + 40 + s]], 0.9, -e); leg(c, [[G(-3), gt + 21], [G(-4), gt + 35], [G(-11), gt + 47 - s]], 1, -e)
      trunk(c, gx, gt, e, s); head(c, hx, hy, true); if (back) strands(c, hx, hy, [[[3, -8], [-3, -13], [-10, -12], [-17, -16]], [[-2, -7], [-9, -10], [-15, -7], [-23, -10]], [[-6, -2], [-12, -4], [-18, 0], [-24, -2]], [[-7, 3], [-12, 4], [-16, 8], [-21, 7]]], 6.5); else limbs()
    }
    // And she, on her feet, stooped.
    const corpse = () => {
      const c = dead, top = 47 + d, hx = side ? cx + 8 : Z(3), hy = 37 + d, hip = top + 19
      if (side) { arm(c, [[cx + 4, top + 4], [cx + 13, top + 9], [cx + 24, top + 5 + s * 2]], 0.8, 1); leg(c, [[cx + 1, hip], [cx + 5 - s * 6, 77 + d], [cx - s * 11, foot - 3 - (s > 0 ? 3 : 0)]], 0.72); leg(c, [[cx - 1, hip], [cx + 5 + s * 6, 77 + d], [cx + 2 + s * 11, foot - 3 - (s < 0 ? 3 : 0)]], 1); trunk(c, cx, top, 3, 0); head(c, hx, hy, false); strands(c, hx, hy, [[[-6, 4], [-10, 12], [-9, 21 + s]]], 7); hatchet(cx + 14 + s * 2, top + 19, -1); arm(c, [[cx, top + 4], [cx + 3, top + 13], [cx + 14 + s * 2, top + 18]], 1, 0); return }
      const axe = () => { hatchet(Z(-17), top + 20 + s, e); arm(c, [[Z(-8), top + 4], [Z(-15), top + 11], [Z(-17), top + 19 + s]], 1, 0) }, claw = () => arm(c, [[Z(9), top + 4], [Z(17), top + 10], [Z(19), top + 20 - s]], 0.88, 1)
      if (back) { axe(); claw() }
      leg(c, [[Z(-4), hip], [Z(-9), 77 + d], [Z(-11), foot - 3 - (s > 0 ? 4 : 0)]], 1); leg(c, [[Z(4), hip], [Z(8), 77 + d], [Z(8), foot - 3 - (s < 0 ? 4 : 0)]], 0.85)
      trunk(c, cx, top, e * 1.5, 0); if (!back) { claw(); axe() } head(c, hx, hy, false)
      strands(c, hx, hy, back ? [[[-7, 8], [-8, 16], [-10, 24]], [[0, 10], [0, 18], [-2, 27]], [[7, 8], [8, 16], [7, 24]]] : [[[-10, 4], [-12, 13], [-9, 22]], [[10, 4], [11, 12], [9, 20]]], 6)
    }
    const trail = () => { if (side) { light([[74, 62], [56, 74], [36, 78], [18, 74], [6, 76]], 2.6, 0); light([[76, 54], [60, 44], [52, 30], [62, 18], [76, 21], [90, 15]], 1, 2) } else { light([[Z(2), 60], [Z(18), 74], [Z(38), 80], [Z(56), 76], [Z(70), 78]], 2.6, 0); light([[Z(6), 52], [Z(22), 38], [Z(14), 21], [Z(-4), 20], [Z(-18), 25], [Z(-34), 17]], 1, 2) } }
    if (back) { corpse(); trail(); ghost() } else { trail(); ghost(); corpse() }
  }, spark(p, view, step) {
    const x0 = view === 'side' ? 34 : view === 'back' ? 36 : 84
    for (let i = 0; i < 7; i++) { const t = (chance(i + 3) + step / 4) % 1, x = x0 + (chance(i + 30) - 0.5) * 56, y = 84 - t * 50; if (!p.solid(x, y)) p.rect(x, y, 1, 2, i % 2 ? hex('#fff6b4') : hex('#f6c33c')) }
  } },
} satisfies Record<string, Beast>
