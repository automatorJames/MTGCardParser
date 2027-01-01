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
/** A ribbon: widest in the middle, pointed at the end, and turning its darker side out now and then. */
const ribbon = (p: Pixels, at: Pt[], wide: number, f: RGB, turn: RGB) => before(p, q => { const c = curve(at); c.forEach(([x, y], i) => { const t = i / (c.length - 1), r = Math.max(0.7, (wide / 2) * Math.sin(0.5 + t * 2.5)); q.ellipse(x, y, r, r, Math.sin(t * 11) > 0.1 ? f : turn) }) })
/** A wing of quills: each from somewhere along the arm to its own tip, a darker spine between each and the next. */
const quills = (q: Pixels, arm: Pt[], tips: Pt[], wide: number, f: (t: number, i: number) => RGB, far: number, m: number) => {
  const a = curve(arm).reverse(), c = curve(tips, 8)
  for (let i = 0; i < m; i++) {
    const g = i / (m - 1), [x0, y0] = a[Math.round(g * (a.length - 1))], [x1, y1] = c[Math.round(g * (c.length - 1))], k = (i % 2 ? 0.88 : 1) * far, x2 = x0 + (x1 - x0) * k, y2 = y0 + (y1 - y0) * k, l = Math.hypot(x2 - x0, y2 - y0) || 1, nx = -(y2 - y0) / l, ny = (x2 - x0) / l
    for (let j = 0; j <= l; j += 0.5) { const t = j / l, r = (wide / 2) * (t < 0.72 ? 0.75 + t * 0.35 : Math.max(0.12, (1 - t) / 0.28)); for (let v = -r; v <= r; v += 0.5) q.set(x0 + ((x2 - x0) * j) / l + nx * v, y0 + ((y2 - y0) * j) / l + ny * v, v > r - 0.9 ? lit(f(t, i), 0.62) : f(t, i)) }
  }
}
/** A whole wing of feathers: long quills, two rows of shorter ones over them, and the round edge the arm makes. */
const wing = (p: Pixels, arm: Pt[], tips: Pt[], f: (t: number, i: number) => RGB, cover: RGB, edge: RGB, wide = 7) => before(p, q => {
  quills(q, arm, tips, wide, f, 1, 12); quills(q, arm, tips, wide * 0.9, t => mix(cover, f(0.5, 0), t * 0.5), 0.6, 11); quills(q, arm, tips, wide * 0.8, (_, i) => (i % 2 ? edge : lit(edge, 0.9)), 0.34, 10); rope(q, arm, 6, 4.5, edge)
})
/** Three tones on something round, lit from above and the left, in the colors given. */
const round = (x: number, y: number, rx: number, ry: number, hi: RGB, f: RGB, lo: RGB) => (u: number, v: number): RGB => { const k = ((u - x) / rx) * 0.5 + ((v - y) / ry) * 0.8; return k < -0.4 ? hi : k > 0.42 ? lo : f }
/** Folds that fan out from the point a cloth hangs by. */
const fan = (x: number, y: number, n: number, w: number, hi: RGB, f: RGB, lo: RGB) => (u: number, v: number): RGB => { const r = Math.hypot(u - x, v - y), k = Math.sin(Math.atan2(v - y, u - x) * n + Math.sin(r * 0.09 + w * 0.5) * 0.9); return k > 0.68 ? hi : k < -0.5 ? lo : f }
/** The same number for the same question, as good as chance. */
const chance = (i: number) => { const v = Math.sin(i * 127.1 + 3.7) * 43758.5453; return v - Math.floor(v) }
/** A face on an oval head: straight on, or in profile to the right. The eyes are as the card has them. */
const face = (q: Pixels, x: number, y: number, side: boolean, skin: RGB, lo: RGB, brow: RGB, white: RGB, iris: RGB, lip: RGB) => {
  if (side) {
    q.ellipse(x, y, 7, 8, skin); q.poly([[x + 4, y - 2], [x + 9, y + 2], [x + 7, y + 3], [x + 7, y + 6], [x + 3, y + 9], [x - 3, y + 7]], skin)
    q.rect(x + 1, y - 2, 5, 1, brow); q.rect(x + 2, y, 2, 2, white); q.rect(x + 4, y, 2, 2, iris); q.rect(x + 5, y + 6, 3, 1, lip); q.line(x - 2, y + 7, x + 2, y + 8, lo); return
  }
  q.ellipse(x, y, 7.5, 8, skin); q.poly([[x - 6, y + 3], [x + 6, y + 3], [x + 2, y + 10], [x - 2, y + 10]], skin); q.poly([[x + 5, y - 3], [x + 8, y - 1], [x + 6, y + 4], [x + 3, y + 8]], lo)
  for (const u of [-1, 1]) { const l = u < 0 ? x - 5 : x + 1; q.rect(l, y - 2, 4, 1, brow); q.rect(l, y, 4, 2, white); q.rect(l + 1, y, 2, 2, iris) }
  q.rect(x, y + 3, 1, 1, lo); q.rect(x - 2, y + 6, 4, 1, lip)
}

/** Innistrad: Midnight Hunt. */
export const MIDNIGHTHUNT = {
  /** The captain of the cathars on her brown warhorse: dark steel edged with gold, a gray cape flung out behind her, black hair in the wind, her sword up for the charge, and the horse with a plate of steel over its face, one hoof lifted. */
  adeline: { w: 116, h: 106, body: 60, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = 58, M = (u: number, y: number): Pt => [cx + e * u, y], w = [0, 1.5, 0, -1.5][step % 4], s = legs(step), d = sink(step)
    const coat = hex('#7a4c31'), sheen = hex('#a8704a'), bay = hex('#4a2b20'), mane = hex('#2a1b1c'), lock = hex('#543a35'), hoof = hex('#2b2224'), steel = hex('#6f778b'), bright = hex('#b9c2d2'), iron = hex('#414657'), gold = hex('#d9ad4f'), cape = hex('#8b8490'), fold = hex('#5f5967'), lining = hex('#b3abb4'), skin = hex('#b87f5a'), shade = hex('#8a5840'), hair = hex('#271c20'), wisp = hex('#55403f')
    const hide = (x: number, y: number, rx: number, ry: number, k = 1): Fill => (u, v) => lit(round(x, y, rx, ry, sheen, coat, bay)(u, v), k), plate = (x: number, y: number, rx: number, ry: number, k = 1): Fill => (u, v) => lit(round(x, y, rx, ry, bright, steel, iron)(u, v), k)
    const leg = (at: Pt[], k: number, wide = 9) => before(p, q => { limb(q, at, wide, hide(at[1][0], at[1][1] - 4, 7, 16, k), 5); const [x, y] = at[at.length - 1]; q.poly([[x - 3, y - 1], [x + 3, y - 1], [x + 5, y + 4], [x - 4, y + 4]], lit(hoof, k < 1 ? 0.8 : 1.15)) })
    const sword = (h: Pt, t: Pt) => before(p, q => { const l = Math.hypot(t[0] - h[0], t[1] - h[1]), dx = (t[0] - h[0]) / l, dy = (t[1] - h[1]) / l, g: Pt = [h[0] + dx * 4, h[1] + dy * 4]; bar(q, [h[0] - dx * 4, h[1] - dy * 4], g, 2.4, hex('#5c4030')); q.ellipse(h[0] - dx * 5, h[1] - dy * 5, 1.8, 1.8, gold); bar(q, g, t, 5, bright, 1.6); bar(q, [g[0] + dy * 1, g[1] - dx * 1], [t[0], t[1]], 1.8, hex('#8f98aa'), 0.8); bar(q, [g[0] - dy * 6, g[1] + dx * 6], [g[0] + dy * 6, g[1] - dx * 6], 2.6, gold) })
    const arm = (at: Pt[], k = 1) => { before(p, q => { limb(q, at, 7.5, plate(at[1][0], at[1][1], 8, 8, k), 6); q.ellipse(at[1][0], at[1][1], 2.4, 2.4, lit(gold, k)) }); before(p, q => q.ellipse(at[2][0], at[2][1], 4, 3.8, hex('#5a4138'))) }
    const pauldron = (x: number, y: number, o: number) => before(p, q => { q.ellipse(x, y, 7, 5.5, plate(x, y, 7, 6)); q.rect(x - 5, y + 3, 10, 1, gold); bar(q, [x + o * 3, y - 3], [x + o * 7, y - 9], 4, steel, 1); q.line(x + o * 3, y - 4, x + o * 6, y - 9, gold) })
    const greave = (at: Pt[], dir: number) => before(p, q => { limb(q, at, 10, plate(at[1][0], at[1][1], 8, 12), 7); q.ellipse(at[1][0], at[1][1], 4.4, 4.4, gold); q.ellipse(at[1][0] - 0.5, at[1][1] - 0.5, 2.4, 2.4, bright); const [x, y] = at[2]; q.poly([[x - 3, y - 1], [x + 4, y - 1], [x + 4 + dir * 5, y + 4], [x - 3 + dir * 2, y + 4]], iron) })
    const blown = (at: Pt[][]) => before(p, q => at.forEach((c, i) => rope(q, c.map(([x, y], j): Pt => [x, y + Math.sin(step * 1.57 + i + j) * j * 0.7]), 5, 1, i % 2 ? hair : wisp)))
    const cloak = (rim: Pt[], x: number, y: number, n = 15) => before(p, q => q.poly(rim, fan(x, y, n, w, lining, cape, fold)))
    if (side) {
      const y = 64 + d, lift = step === 0 ? 1 : 0, far = step === 2 ? 1 : 0
      before(p, q => { for (const o of [0, 1, 2]) rope(q, [[28, y - 6], [18, y - 2 + o * 2], [12 - o + w, y + 14], [7 + o * 4 - w, y + 29]], 7, 1.5, o === 1 ? lock : mane) })
      leg([[36, y + 6], [34 + s * 5, 82], [30 + s * 9, 97 - (s > 0 ? 3 : 0)]], 0.62)
      leg(far ? [[68, y + 6], [80, 78], [74, 89]] : [[68, y + 6], [70 - s * 5, 83], [70 - s * 10, 97 - (s < 0 ? 3 : 0)]], 0.62)
      leg([[32, y + 4], [25 - s * 5, 82], [24 - s * 10, 97 - (s < 0 ? 3 : 0)]], 1, 12)
      leg(lift ? [[66, y + 6], [79, 75], [75, 88]] : [[66, y + 6], [67 + s * 6, 82], [65 + s * 11, 97 - (s > 0 ? 3 : 0)]], 1, 10)
      const hx = 84, hy = 38 + d
      before(p, q => { q.ellipse(48, y, 25, 13, hide(48, y, 25, 13)); q.ellipse(32, y - 1, 12, 12, hide(32, y, 13, 13)); q.poly([[56, y - 9], [72, y + 9], [80, y - 2], [90, hy + 4], [80, hy - 8], [68, hy + 2]], hide(72, y - 8, 15, 20)) })
      before(p, q => { q.poly([[62, y - 7], [78, y - 7], [78, y + 5], [70, y + 14], [63, y + 9]], plate(70, y + 2, 9, 12)); q.line(63, y - 6, 78, y - 6, gold); q.line(63, y + 9, 70, y + 13, gold); q.line(70, y + 13, 78, y + 5, gold); q.ellipse(70, y + 2, 2, 2, gold) })
      // The head, and the plate over it.
      before(p, q => { q.poly([[hx - 7, hy - 7], [hx + 3, hy - 8], [hx + 16, hy + 9], [hx + 15, hy + 16], [hx + 9, hy + 17], [hx + 1, hy + 9], [hx - 6, hy + 7]], hide(hx + 3, hy + 4, 12, 14)); q.ellipse(hx + 13, hy + 14, 4, 4, bay); q.set(hx + 15, hy + 12, INK); q.line(hx + 8, hy + 15, hx + 13, hy + 17, INK) })
      before(p, q => { q.poly([[hx - 3, hy - 8], [hx + 4, hy - 8], [hx + 15, hy + 7], [hx + 12, hy + 11], [hx + 4, hy + 4], [hx - 3, hy + 2]], plate(hx + 3, hy, 11, 10)); q.line(hx + 4, hy - 7, hx + 14, hy + 7, bright); q.line(hx - 3, hy + 2, hx + 11, hy + 10, gold); q.ellipse(hx + 2, hy - 1, 2.2, 2, INK); q.set(hx + 2, hy - 2, WHITE); q.poly([[hx - 5, hy - 6], [hx - 5, hy - 15], [hx, hy - 8]], coat) })
      blown([[[82, hy - 9], [74, hy - 9], [66, hy - 5]], [[79, hy - 5], [70, hy - 3], [63, hy + 3]], [[76, hy], [67, hy + 3], [60, hy + 9]], [[73, hy + 6], [64, hy + 8], [57, hy + 13]], [[84, hy - 7], [79, hy - 11], [72, hy - 12]]])
      cloak([[41, 32 + d], [48, 38 + d], [43, 56 + d], [34, 62 + w], [24, 58 - w], [14, 65 + w], [3, 57 - w], [9, 48 + w], [3, 40 - w], [18, 39], [29, 33 + d]], 54, 30)
      // The saddle, and who is in it.
      before(p, q => { q.poly([[34, y - 15], [39, y - 12], [57, y - 12], [60, y - 16], [60, y - 7], [57, y + 4], [41, y + 4], [34, y - 8]], hex('#4d302c')); q.line(41, y + 3, 57, y + 3, gold) })
      before(p, q => { q.poly([[41, 33 + d], [55, 33 + d], [57, 42 + d], [54, 53 + d], [41, 53 + d], [43, 43 + d]], plate(48, 42 + d, 9, 12)); q.line(50, 34 + d, 54, 44 + d, gold); q.rect(42, 49 + d, 12, 2, gold) })
      cloak([[38, 50 + d], [47, 50 + d], [44, 62 + d], [30, 68 + w], [33, 60]], 46, 44, 9)
      greave([[48, 54 + d], [60, 60 + d], [57, 75 + d]], 1)
      before(p, q => { rope(q, [[61, 46 + d], [72, 48 + d], [hx + 7, hy + 12]], 1.6, 1.4, hex('#c9a24d')) })
      const fx = 50, fy = 21 + d
      blown([[[48, fy - 4], [38, fy - 5], [30, fy - 10]], [[46, fy], [36, fy + 1], [26, fy - 2]], [[46, fy + 4], [37, fy + 7], [29, fy + 6]]])
      before(p, q => { q.rect(fx - 4, fy + 6, 7, 6, iron); q.rect(fx - 5, fy + 10, 9, 2, gold); face(q, fx, fy, true, skin, shade, hair, WHITE, INK, hex('#8c4a40')); q.poly([[fx - 8, fy - 4], [fx - 2, fy - 9], [fx + 6, fy - 7], [fx + 2, fy - 3], [fx - 1, fy + 2], [fx - 5, fy + 7], [fx - 8, fy + 3]], hair); q.line(fx - 5, fy - 6, fx + 2, fy - 7, wisp) })
      arm([[48, 37 + d], [60, 41 + d], [68, 31 + d + w * 0.5]]); pauldron(47, 36 + d, -1); sword([68, 31 + d + w * 0.5], [82, 4 + w]); return
    }
    const ly = (k: number) => 98 - (k > 0 ? 4 : 0), y = 70 + d
    if (!back) cloak([M(-4, 30 + d), M(-14, 34 + d), M(-26, 32 - w), M(-38, 40 + w), M(-52, 38 - w), M(-47, 50), M(-53, 62 + w), M(-38, 60 - w), M(-28, 68 + w), M(-8, 60)], ...M(2, 26))
    const rider = () => {
      before(p, q => { q.poly([M(-9, 33 + d), M(9, 33 + d), M(10, 42 + d), M(7, 54 + d), M(-7, 54 + d), M(-10, 42 + d)], plate(cx, 42 + d, 11, 13)); if (!back) { q.poly([[cx - 1, 34 + d], [cx + 1, 34 + d], [cx + 1, 50 + d], [cx - 1, 50 + d]], gold); q.line(cx - 8, 41 + d, cx, 45 + d, iron); q.line(cx + 7, 41 + d, cx, 45 + d, iron) } })
    }
    const head = () => {
      const x = cx, fy = 20 + d
      blown([[M(4, fy - 4), M(12, fy - 6), M(20, fy - 11)], [M(5, fy), M(14, fy + 1), M(23, fy - 3)], [M(5, fy + 4), M(13, fy + 8), M(20, fy + 7)], [M(-5, fy), M(-10, fy + 6), M(-9, fy + 12)]])
      before(p, q => { q.rect(x - 4, fy + 6, 8, 7, iron); q.rect(x - 5, fy + 10, 10, 2, gold); if (back) { q.ellipse(x, fy, 8, 9, hair); q.line(x - 4, fy - 5, x - 5, fy + 5, wisp); q.line(x + 2, fy - 6, x + 3, fy + 6, wisp); return }
        face(q, x, fy, false, skin, shade, hair, WHITE, INK, hex('#8c4a40')); q.poly([[x - 9, fy + 5], [x - 8, fy - 5], [x - 3, fy - 10], [x + 4, fy - 10], [x + 9, fy - 4], [x + 9, fy + 4], [x + 6, fy - 2], [x + 2, fy - 5], [x - 4, fy - 4], [x - 7, fy]], hair); q.line(x - 4, fy - 8, x + 3, fy - 8, wisp) })
    }
    if (back) {
      const h = (k: number): Pt[] => [M(k * 7, y + 6), M(k * 9, 86), M(k * 8, ly(k * s))]
      for (const k of [-1, 1]) leg([M(k * 6, y), M(k * 6, 86), M(k * 6, 95)], 0.6)
      // Its head looks out past her.
      before(p, q => { const hx = cx - 3, hy = 32 + d; for (const u of [-12, 10]) q.poly([[hx + u, hy + 10], [hx + u + 2, hy], [hx + u + 7, hy + 10]], coat); q.ellipse(cx, 50 + d, 11, 14, hide(cx, 50, 11, 14)) })
      for (const k of [-1, 1]) leg(h(k), k < 0 ? 0.85 : 1, 13)
      before(p, q => q.ellipse(cx, y - 2, 17, 15, hide(cx, y - 2, 17, 15)))
      for (const k of [-1, 1]) greave([M(k * 9, 56 + d), M(k * 20, 62 + d), M(k * 19, 77 + d)], e * k * 0.4)
      before(p, q => { for (const o of [-1, 1, 0]) rope(q, [[cx, y - 8], [cx + o * 2, y + 4], [cx + o * 4 + w, y + 16], [cx + o * 3 + w * 2, y + 26]], 8, 2, o ? mane : lock) })
      const h0: Pt = M(-25, 28 + d + w * 0.5)
      sword(h0, M(-15, 3 + w)); arm([M(-10, 38 + d), M(-20, 42 + d), h0]); arm([M(10, 38 + d), M(17, 46 + d), M(14, 54 + d)])
      rider()
      cloak([M(-9, 33 + d), M(9, 33 + d), M(11, 48 + d), M(6, 62 + d), M(-8, 65 + w), M(-20, 62 - w), M(-30, 70 + w), M(-44, 62 - w), M(-51, 65 + w), M(-46, 52), M(-52, 41 + w), M(-36, 44 - w), M(-22, 38 + w)], ...M(10, 28))
      pauldron(...M(-11, 36 + d), -e); pauldron(...M(11, 36 + d), e); head(); return
    }
    before(p, q => rope(q, [M(-10, y), M(-18, y + 8), M(-20 - w, y + 22)], 6, 1.5, mane))
    for (const k of [-1, 1]) leg([M(k * 11, y), M(k * 13, 86), M(k * 12, ly(-k * s) - 3)], 0.58)
    rider(); arm([M(10, 38 + d), M(17, 47 + d), M(8, 54 + d)])
    before(p, q => q.ellipse(cx, y - 3, 16, 15, hide(cx, y - 3, 16, 15)))
    for (const k of [-1, 1]) greave([M(k * 9, 54 + d), M(k * 20, 60 + d), M(k * 19, 76 + d)], k * 0.4)
    const raised = step === 0 ? 1 : step === 2 ? -1 : 0
    for (const k of [-1, 1]) leg(raised === k ? [M(k * 7, y + 6), M(k * 9, 82), M(k * 7, 90)] : [M(k * 7, y + 6), M(k * 7, 86), M(k * 7, ly(k * s))], k > 0 ? 0.9 : 1, 11)
    before(p, q => { q.poly([[cx - 13, y - 9], [cx + 13, y - 9], [cx + 11, y + 6], [cx, y + 13], [cx - 11, y + 6]], plate(cx, y, 14, 13)); q.line(cx - 11, y + 5, cx, y + 12, gold); q.line(cx, y + 12, cx + 11, y + 5, gold) })
    const hy = 46 + d, hx = cx + s
    before(p, q => q.poly([[hx - 8, hy], [hx + 8, hy], [cx + 11, y + 2], [cx - 11, y + 2]], hide(cx, hy + 14, 10, 16, 0.62)))
    pauldron(...M(11, 36 + d), 1); head(); pauldron(...M(-11, 36 + d), -1)
    blown([[[hx - 3, hy - 9], [hx - 12, hy - 6], [hx - 17, hy + 3]], [[hx - 6, hy - 3], [hx - 13, hy + 3], [hx - 15, hy + 12]], [[hx - 7, hy + 5], [hx - 12, hy + 11], [hx - 12, hy + 18]]])
    before(p, q => { for (const u of [-1, 1]) q.poly([[hx + u * 3, hy - 7], [hx + u * 6, hy - 14], [hx + u * 8, hy - 5]], u > 0 ? lit(coat, 0.9) : sheen); q.poly([[hx - 7, hy - 8], [hx + 7, hy - 8], [hx + 8, hy + 2], [hx + 5, hy + 16], [hx + 6, hy + 22], [hx + 3, hy + 25], [hx - 3, hy + 25], [hx - 6, hy + 22], [hx - 5, hy + 16], [hx - 8, hy + 2]], hide(hx, hy + 8, 9, 18)); q.rect(hx - 5, hy + 17, 10, 6, hex('#8f6350')); q.rect(hx - 4, hy + 19, 2, 2, INK); q.rect(hx + 2, hy + 19, 2, 2, INK); q.rect(hx - 2, hy + 23, 4, 1, bay) })
    before(p, q => { q.poly([[hx - 6, hy - 9], [hx + 6, hy - 9], [hx + 8, hy + 1], [hx + 4, hy + 16], [hx - 4, hy + 16], [hx - 8, hy + 1]], plate(hx, hy + 3, 9, 14)); q.rect(hx - 1, hy - 8, 1, 23, bright); q.line(hx - 7, hy + 2, hx - 4, hy + 15, gold); q.line(hx + 7, hy + 2, hx + 3, hy + 15, gold); for (const u of [-6, 3]) { q.rect(hx + u, hy - 1, 3, 3, INK); q.set(hx + u, hy - 1, WHITE) } q.ellipse(hx, hy - 5, 2, 2, gold) })
    const h1: Pt = M(-25, 30 + d + w * 0.5)
    arm([M(-15, 39 + d), M(-21, 43 + d), h1]); sword(h1, M(-14, 3 + w))
  } },

  /** A wizard with black hair on end and a face all teeth and eyes, in a brown leather coat with glowing orange bulbs under it, holding a hand up at what is strapped behind: a great drum of pale hide, stitched and stapled, with other people's hands at work on it. */
  triskaidekaphile: { w: 104, h: 100, body: 52, glow: 0.06, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = 52, M = (u: number, y: number): Pt => [cx + e * u, y], w = [0, 1.5, 0, -1.5][step % 4], s = legs(step), d = sink(step)
    const leather = hex('#7b4630'), sheen = hex('#ab6b47'), dark = hex('#492721'), black = hex('#29242e'), gleam = hex('#5d5a6c'), skin = hex('#eec3a0'), shade = hex('#c08a6c'), hair = hex('#241d26'), wisp = hex('#51465a'), hide = hex('#d3d8de'), pale = hex('#f4f4ee'), dim = hex('#9aa5b8'), seam = hex('#54424a'), wood = hex('#6e4a34'), fire = hex('#ff9a32'), hot = hex('#ffe08a'), rust = hex('#c2521e')
    const coat = (x: number, y: number, rx: number, ry: number, k = 1): Fill => (u, v) => lit(round(x, y, rx, ry, sheen, leather, dark)(u, v), k)
    const stitch = (q: Pixels, at: Pt[]) => { const c = curve(at, 16); c.forEach(([x, y], i) => { q.set(x, y, seam); if (i % 6 === 3) { const n = c[Math.min(c.length - 1, i + 1)], l = Math.hypot(n[0] - x, n[1] - y) || 1, dx = -(n[1] - y) / l, dy = (n[0] - x) / l; for (const r of [-2, -1, 1, 2]) q.set(x + dx * r, y + dy * r, seam) } }) }
    // A hand that is nobody's any more, buckled on at the wrist and still busy.
    const spare = (x: number, y: number, o: number, n: number) => before(p, q => { const f = (i: number) => ((step + i + n) % 2 ? 1 : 0); q.ellipse(x, y, 4.2, 4, skin); q.rect(x + 2, y - 1, 2, 4, shade); for (let i = 0; i < 4; i++) bar(q, [x - 3 + i * 2.2, y - 2], [x - 4.5 + i * 3, y - 8 + f(i) * 2 + Math.abs(i - 1.5)], 2.2, i === 3 ? shade : skin, 1.8); bar(q, [x - o * 3, y + 1], [x - o * 7, y - 2 + f(1)], 2.2, skin, 1.6); q.rect(x - 4, y + 3, 9, 3, hex('#5b3a34')); q.set(x, y + 4, hex('#e2e6ee')) })
    const ry = 35, dy = 40 + d
    const drum = () => {
      const x = cx + e * 3
      before(p, q => { q.ellipse(x, dy, 37, ry, wood); q.ellipse(x, dy, 34.5, ry - 2.5, (u, v) => { const k = Math.hypot((u - x + 9) / 34, (v - dy + 10) / 34); return k < 0.55 ? pale : k < 1.02 ? hide : dim })
        for (let i = 0; i < 18; i++) { const a = (i / 18) * 6.283; q.rect(x + Math.cos(a) * 34.5 - 0.5, dy + Math.sin(a) * (ry - 2.5) - 0.5, 2, 2, seam) }
        stitch(q, [M(-30, 27 + d), M(-14, 22 + d), M(2, 14 + d), M(10, 6 + d)]); stitch(q, [M(12, 8 + d), M(18, 24 + d), M(36, 32 + d)]); stitch(q, [M(20, 27 + d), M(24, 44 + d), M(18, 58 + d), M(22, 70 + d)]); stitch(q, [M(-30, 52 + d), M(-16, 46 + d), M(-10, 62 + d)])
        for (const [u, v] of [[22, 17], [29, 40], [-24, 38], [8, 24]] as Pt[]) { const [a, b] = M(u, v + d); bar(q, [a - 2, b + 3], [a + 2, b - 3], 2.4, hex('#3c3a46')); q.set(a, b - 2, gleam) } })
    }
    const boots = () => { if (side) { const shoe = (x: number, k: number, up: number) => before(p, q => { limb(q, [[x - 1, 78], [x, 93 - up]], 7, lit(black, k)); q.poly([[x - 4, 91 - up], [x + 4, 91 - up], [x + 9, 97 - up], [x - 4, 97 - up]], lit(black, k * 1.2)) }); shoe(54 - s * 7, 0.8, s > 0 ? 2 : 0); shoe(55 + s * 7, 1.1, s < 0 ? 2 : 0) } else for (const k of [-1, 1]) { const up = k * s > 0 ? 3 : 0, [x] = M(k * 6, 0); before(p, q => { q.rect(x - 4, 76, 7, 18 - up, k > 0 ? black : lit(black, 1.2)); q.ellipse(x - 0.5 + k * e, 94 - up, 5, 3, back ? black : gleam) }) } }
    const sleeve = (at: Pt[], k = 1) => before(p, q => { limb(q, at, 12, coat(at[1][0], at[1][1] - 2, 9, 11, k), 8); q.line(at[1][0] - 4, at[1][1] - 2, at[1][0] + 3, at[1][1] + 1, lit(dark, k)); const [x, y] = at[2]; q.ellipse(x, y, 4.6, 4.2, lit(dark, k * 1.15)) })
    const palm = (x: number, y: number, up: number) => before(p, q => { q.ellipse(x, y, 4.6, 4.6, skin); q.poly([[x + 1, y - 2], [x + 5, y - 1], [x + 3, y + 4]], shade); for (let i = 0; i < 4; i++) bar(q, [x - 3 + i * 2.2, y - 2], [x - 8 + i * 5.2, y - 11 + Math.abs(i - 1.4) * 1.8 + (i % 2 ? w * 0.6 : -w * 0.6)], 2.6, i % 2 ? lit(skin, 0.93) : skin, 2.2); bar(q, [x + up * 3, y + 1], [x + up * 10, y - 1], 2.8, skin, 2.2) })
    const bulb = (q: Pixels, x: number, y: number, r: number) => { q.ellipse(x, y, r, r * 1.25, rust); q.ellipse(x - 0.4, y - 0.4, r * 0.75, r * 0.95, fire); q.ellipse(x - 0.8, y - 1, r * 0.4, r * 0.5, hot) }
    const locks = (at: Pt[][]) => before(p, q => at.forEach((c, i) => { const way = c.map(([x, y], j): Pt => [x + Math.cos(step * 1.57 + i) * j * 0.5, y + Math.sin(step * 1.57 + i * 1.7) * j]); for (const o of [-1, 0, 1]) rope(q, way.map(([x, y], j): Pt => [x - o * j * 0.8, y + o * (1.5 + j * 1.3)]), o ? 3.6 : 5, 0.6, t => (o < 0 && t > 0.15 && t < 0.5 ? wisp : hair)) }))
    const tails = (rim: Pt[], k = 1) => before(p, q => q.poly(rim, (x, y) => { const t = Math.sin(x * 0.55 + y * 0.06); return lit(t > 0.75 ? sheen : t < -0.6 ? dark : leather, k) }))
    const pad = (x: number, y: number) => before(p, q => { q.ellipse(x, y, 7.5, 5, round(x, y, 8, 6, gleam, black, hex('#17141c'))); for (const u of [-4, 0, 4]) q.set(x + u, y + 2, hex('#e2e6ee')) })
    if (side) {
      const x = 30
      before(p, q => { q.ellipse(x - 2, dy + 1, 9, ry, wood); q.ellipse(x + 2, dy, 8.5, ry - 1, (u, v) => (v < dy - 12 ? pale : v > dy + 16 ? dim : u < x ? dim : hide)); stitch(q, [[x + 2, 7 + d], [x + 4, 28 + d], [x + 1, 48 + d], [x + 3, 71 + d]]); for (const v of [16, 34, 56, 66]) bar(q, [x - 3, v + d], [x - 8, v + 2 + d], 2, hex('#3c3a46')) })
      spare(x + 8, 20 + d, 1, 0); spare(x + 9, 60 + d, 1, 1)
      for (const v of [44, 56]) before(p, q => bar(q, [x + 6, v + d], [47, v - 1 + d], 3, hex('#5b3a34')))
      boots()
      sleeve([[58, 46 + d], [66, 55 + d], [72, 48 + d]], 0.72)
      tails([[46, 58 + d], [62, 58 + d], [65 + s, 74], [69 + s * 3, 86], [60, 84], [54 - s * 2, 89], [46, 85], [38 - s * 3, 89 + w], [43, 74]])
      before(p, q => { q.poly([[46, 42 + d], [61, 42 + d], [64, 52 + d], [62, 63 + d], [46, 63 + d]], coat(54, 51 + d, 10, 13)); q.rect(46, 60 + d, 17, 3, black); bulb(q, 61, 53 + d, 4); bulb(q, 62, 67 + d, 3); bulb(q, 54, 67 + d, 3) })
      const hx = 56, hy = 28 + d
      locks([[[53, hy - 5], [43, hy - 10], [36, hy - 8]], [[51, hy], [41, hy - 1], [34, hy + 5]], [[51, hy + 5], [43, hy + 8], [38, hy + 15]], [[54, hy - 7], [47, hy - 15], [39, hy - 18]]])
      before(p, q => { face(q, hx, hy, true, skin, shade, hair, WHITE, INK, INK); q.rect(hx + 3, hy - 1, 4, 4, WHITE); q.rect(hx + 5, hy, 1, 2, INK); q.rect(hx + 2, hy - 4, 5, 1, hair); q.rect(hx + 3, hy + 4, 5, 4, hex('#9c4a44')); q.rect(hx + 4, hy + 5, 4, 2, WHITE); q.rect(hx + 5, hy + 5, 1, 2, dim); q.poly([[hx - 8, hy - 3], [hx - 2, hy - 10], [hx + 6, hy - 8], [hx + 7, hy - 4], [hx + 1, hy - 4], [hx - 1, hy + 3], [hx - 3, hy + 8], [hx - 8, hy + 6]], hair); q.line(hx - 5, hy - 6, hx + 2, hy - 8, wisp) })
      before(p, q => q.poly([[46, 33 + d], [51, 36 + d], [63, 38 + d], [62, 44 + d], [46, 45 + d]], coat(54, 39 + d, 9, 6, 0.85)))
      sleeve([[52, 47 + d], [60, 60 + d], [72, 55 + d + w * 0.4]]); pad(51, 45 + d); palm(76, 50 + d + w * 0.4, -1); return
    }
    if (!back) { drum(); spare(...M(33, 17 + d), 1, 0); spare(...M(33, 46 + d), 1, 1); spare(...M(-27, 24 + d), -1, 2) }
    boots()
    tails([M(-10, 58 + d), M(10, 58 + d), M(15, 74), M(20 + s * 2, 87), M(12, 84), M(6, 90 + w), M(1, 80), M(-5, 89 - w), M(-11, 84), M(-20 + s * 2, 88), M(-15, 74)])
    if (!back) { // What the wind has got hold of: one long tail of the coat.
      tails([M(10, 62 + d), M(22, 69 + w), M(33, 66 - w), M(46, 62 + w), M(40, 69 + w), M(45, 73 + w), M(34, 75), M(35, 82 - w), M(23, 79 + w), M(13, 80)], 0.86); before(p, q => { q.poly([M(-3, 60 + d), M(4, 60 + d), M(7, 84), M(-7, 84)], hex('#352029')); bulb(q, ...M(-3, 69 + d), 3.6); bulb(q, ...M(4, 74 + d), 3.6); bulb(q, ...M(-4, 80 + d), 3) }) }
    const hx = cx, hy = 28 + d
    if (back) {
      sleeve([M(-11, 47 + d), M(-22, 56 + d), M(-30, 60 + d)], 0.8); sleeve([M(11, 47 + d), M(22, 58 + d), M(32, 62 + d)], 0.8)
      drum(); before(p, q => { const a = M(-22, 14 + d), b = M(28, 66 + d), c = M(28, 14 + d), f = M(-22, 66 + d); bar(q, a, b, 5, wood); bar(q, [a[0], a[1] - 1], [b[0], b[1] - 1], 1.2, hex('#a0704c')); bar(q, c, f, 5, wood); bar(q, [c[0], c[1] - 1], [f[0], f[1] - 1], 1.2, hex('#a0704c')); q.ellipse(cx + e * 3, 40 + d, 5, 5, hex('#3c3a46')); q.ellipse(cx + e * 3 - 1, 39 + d, 2, 2, gleam) })
      // Fingers, come round the rim from the other side.
      for (const [u, v, o] of [[39, 36, 1], [-33, 32, -1]]) before(p, q => { for (let i = 0; i < 4; i++) { const [x, y] = M(u, v + i * 3 + d); bar(q, [x, y], [x - e * o * (7 - ((step + i) % 2) * 2), y], 2.4, i === 3 ? shade : skin, 2) } }); return
    }
    sleeve([M(11, 47 + d), M(23, 56 + d), M(31, 58 + d - w * 0.5)], 0.84); before(p, q => { const [x, y] = M(35, 58 + d - w * 0.5); q.ellipse(x, y, 3.8, 3.4, skin); for (const v of [-4, -1, 2]) bar(q, [x + 1, y], [x + 7, y + v], 2.2, skin, 1.8) })
    before(p, q => { q.poly([M(-12, 42 + d), M(12, 42 + d), M(12, 52 + d), M(10, 63 + d), M(-10, 63 + d), M(-13, 52 + d)], coat(hx, 51 + d, 13, 13)); q.line(hx + 2, 44 + d, hx - 2, 60 + d, dark); q.rect(hx - 10, 60 + d, 20, 3, black); q.rect(hx - 2, 60 + d, 4, 3, hex('#b98d4a')); bar(q, [hx + 9, 43 + d], [hx + 7, 60 + d], 2.4, hex('#4d302c')); rope(q, [[hx - 5, 57 + d], [hx + 2, 57 + d], [hx + 5, 51 + d], [hx + 1, 47 + d]], 6, 4, rust); rope(q, [[hx - 5, 57 + d], [hx + 2, 56.5 + d], [hx + 5, 51 + d], [hx + 1, 47 + d]], 3.6, 2, fire); rope(q, [[hx - 4, 56 + d], [hx + 2, 55.5 + d], [hx + 4, 51 + d]], 1.6, 1, hot) })
    before(p, q => q.ellipse(hx, hy + 2, 12, 10, hair))
    locks([[M(4, hy - 5), M(14, hy - 7), M(22, hy - 2), M(27, hy + 4)], [M(5, hy), M(14, hy + 3), M(20, hy + 11)], [M(5, hy + 4), M(12, hy + 10), M(15, hy + 18)], [M(-5, hy), M(-11, hy + 5), M(-13, hy + 14)], [M(-5, hy - 4), M(-13, hy), M(-18, hy + 9)], [M(3, hy - 7), M(12, hy - 11), M(21, hy - 9), M(28, hy - 3)], [M(-4, hy - 7), M(-12, hy - 8), M(-17, hy - 3)]])
    before(p, q => q.poly([[hx - 11, 34 + d], [hx - 5, 38 + d], [hx + 5, 38 + d], [hx + 11, 33 + d], [hx + 11, 44 + d], [hx + 1, 47 + d], [hx - 11, 45 + d]], coat(hx, 40 + d, 11, 7, 0.9)))
    before(p, q => { face(q, hx, hy, false, skin, shade, skin, WHITE, INK, skin); for (const u of [-6, 1]) { q.rect(hx + u, hy - 2, 5, 5, WHITE); q.rect(hx + u + 2, hy, 2, 2, INK); q.rect(hx + u, hy + 3, 4, 1, shade) } q.line(hx - 6, hy - 4, hx - 2, hy - 6, hair); q.line(hx + 1, hy - 6, hx + 5, hy - 4, hair); q.rect(hx - 3, hy + 4, 6, 1, hex('#9c4a44')); q.rect(hx - 3, hy + 5, 6, 2, WHITE); q.rect(hx - 4, hy + 5, 1, 3, hex('#9c4a44')); q.rect(hx + 3, hy + 5, 1, 3, hex('#9c4a44')); q.rect(hx - 3, hy + 7, 6, 1, hex('#9c4a44')); for (const u of [-2, 0, 2]) q.rect(hx + u, hy + 5, 1, 2, dim)
      q.poly([[hx - 9, hy + 7], [hx - 9, hy - 5], [hx - 4, hy - 11], [hx + 4, hy - 11], [hx + 9, hy - 5], [hx + 10, hy + 7], [hx + 8, hy + 2], [hx + 7, hy - 4], [hx - 1, hy - 8], [hx - 6, hy - 4], [hx - 8, hy + 1]], hair); q.line(hx - 5, hy - 8, hx + 2, hy - 9, wisp) })
    sleeve([M(-12, 47 + d), M(-19, 64 + d), M(-21, 60 + d + w * 0.4)]); pad(...M(-13, 44 + d)); palm(...M(-21, 56 + d + w * 0.4), 1)
  }, spark(p, view, step) {
    const bolt = (x: number, y: number, o: number, n: number) => { let a = x, b = y; for (let i = 0; i < 6; i++) { const c = a + (i % 2 ? -1 : 1) * (2 + chance(n + i) * 4) + o, f = b + 2 + chance(n * 3 + i) * 5; p.line(a, b, c, f, hex('#7db6ff'), 2); p.line(a, b, c, f, hex('#eaf6ff')); if (i === 1 || i === 3) p.line(c, f, c + (i === 1 ? 4 : -4), f + 5, hex('#9fcaff')); a = c; b = f } }
    if (step % 2) bolt(view === 'side' ? 14 : 8, 4 + step, view === 'side' ? -0.7 : -0.5, step * 7); if (step !== 1) bolt(view === 'side' ? 84 : 94, 6, 0.5, step * 5 + 2)
  } },

  /** The heron angel: gold hair to her waist and a ring of light about her head, eyes that shine, armor of dark green leather with long green ribbons flying off it, one knee drawn up, gray wings with candlelight in the lower feathers, and a scythe that ends in a spear. */
  sigarda: { w: 124, h: 104, body: 47, flies: true, glow: 0.14, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = 62, M = (u: number, y: number): Pt => [cx + e * u, y], up = [0, 4, 1, -4][step % 4], w = [0, 1.5, 0, -1.5][step % 4], s = legs(step), a = step * 1.57
    const green = hex('#3f5b2f'), sheen = hex('#86a052'), pit = hex('#22361f'), silk = hex('#4f7440'), turn = hex('#2a4527'), stock = hex('#2b4a42'), skin = hex('#f3cda4'), shade = hex('#cb9468'), gold = hex('#e9b748'), glint = hex('#ffe694'), amber = hex('#b87a2c'), gray = hex('#6d6a78'), cream = hex('#f3deae'), light = hex('#fff4c0'), shaft = hex('#6b4830'), iron = hex('#4b4a5c'), edge = hex('#b9bccb')
    const plume = (k: number) => (t: number, i: number): RGB => lit(t < 0.35 ? gray : t < 0.75 ? mix(gray, cream, (t - 0.35) * 2.5) : cream, k * (i % 2 ? 1 : 0.92))
    const suit = (x: number, y: number, rx: number, ry: number, k = 1): Fill => (u, v) => lit(round(x, y, rx, ry, sheen, green, pit)(u, v), k)
    const halo = (x: number, y: number) => before(p, q => { for (let i = 0; i < 16; i++) { const t = (i / 16) * 6.283 + 0.1, r = i % 2 ? 14 : 17; bar(q, [x + Math.cos(t) * 10, y + Math.sin(t) * 10], [x + Math.cos(t) * r, y + Math.sin(t) * r], 3, gold, 0.8) } q.ellipse(x, y, 12.5, 12.5, gold); q.ellipse(x, y, 11, 11, light) })
    const scythe = (top: Pt, butt: Pt, o: number) => before(p, q => { const l = Math.hypot(butt[0] - top[0], butt[1] - top[1]), dx = (butt[0] - top[0]) / l, dy = (butt[1] - top[1]) / l; bar(q, top, butt, 3, shaft); bar(q, [top[0] + 0.7, top[1] - 0.7], [butt[0] + 0.7, butt[1] - 0.7], 1, hex('#a5754a')); q.poly([[butt[0] - dy * 3.5, butt[1] + dx * 3.5], [butt[0] + dx * 11, butt[1] + dy * 11], [butt[0] + dy * 3.5, butt[1] - dx * 3.5]], iron)
      const at: Pt[] = [[top[0] + o * 3, top[1] + 1], [top[0] - o * 8, top[1] - 1], [top[0] - o * 17, top[1] + 7], [top[0] - o * 21, top[1] + 21]]; rope(q, at, 7, 1, iron); rope(q, at.map(([x, y]): Pt => [x + o * 1, y + 1.8]), 2.2, 0.8, edge); q.ellipse(top[0], top[1], 3, 3, gold) })
    const leg = (at: Pt[], k = 1) => before(p, q => { limb(q, at, 9, (x, y) => lit(round(at[1][0], at[1][1], 8, 16, hex('#4f7a68'), stock, hex('#182d2b'))(x, y), k), 5); const [x, y] = at[at.length - 1]; q.poly([[x - 2.5, y - 2], [x + 2.5, y - 2], [x + 4, y + 5], [x, y + 6]], lit(pit, k)) })
    const arm = (at: Pt[], k = 1) => before(p, q => { limb(q, at, 7, suit(at[1][0], at[1][1], 8, 8, k), 5.5); const [[x0, y0], [x1, y1]] = [at[1], at[2]]; for (const t of [0.35, 0.7]) q.set(x0 + (x1 - x0) * t, y0 + (y1 - y0) * t, gold) })
    const cap = (x: number, y: number, o: number) => before(p, q => { q.ellipse(x, y, 6, 4.5, suit(x, y, 6, 5)); q.poly([[x - o * 1, y - 3], [x + o * 9, y - 6], [x + o * 4, y + 2]], sheen); q.line(x - 4, y + 3, x + 4, y + 3, gold) })
    const mane = (at: Pt[][], wide = 7) => before(p, q => at.forEach((c, i) => { const way = c.map(([x, y], j): Pt => [x + Math.cos(a + i * 2) * j * 0.8, y + Math.sin(a + i) * j * 0.5]); rope(q, way, wide, 1.2, i % 2 ? gold : lit(gold, 0.86)); rope(q, way.map(([x, y]): Pt => [x - 1, y - 1]), 1.8, 0.7, glint) }))
    const flap = (rim: Pt[]) => before(p, q => q.poly(rim, (x, y) => { const k = Math.sin(x * 0.55 + y * 0.18 + w * 0.5); return k > 0.7 ? sheen : k < -0.4 ? turn : silk }))
    if (side) {
      wing(p, [[60, 42], [54, 22 - up], [44, 14 - up]], [[32, 9 - up], [21, 22 - up], [20, 38 - up], [30, 50], [48, 54]], plume(0.72), lit(gray, 0.7), lit(gray, 0.8))
      const hx = 68, hy = 27 + w * 0.4
      halo(hx - 3, hy - 3)
      ribbon(p, [[60, 60], [46, 66 + w], [36, 60 - w], [24, 68 + w], [14, 64 - w]], 7, silk, turn)
      arm([[69, 45], [77, 53], [86, 46 + w * 0.5]], 0.75)
      scythe([92, 14 + w * 0.5], [76, 88 + w * 0.5], -1); before(p, q => q.ellipse(87, 45 + w * 0.5, 3.4, 3.4, skin))
      leg([[64, 61], [76, 66 - s], [70, 80 - s]], 0.8); leg([[62, 61], [62 - s, 78], [57 - s, 94]])
      flap([[56, 57], [68, 57], [70, 64], [62, 72], [56, 84 + w], [45, 90 - w], [49, 78], [38, 80 + w], [50, 66]])
      ribbon(p, [[58, 66], [46, 76 - w], [52, 86 + w], [40, 94 - w]], 6, silk, turn)
      before(p, q => { q.poly([[60, 40], [71, 40], [74, 47], [70, 54], [70, 61], [58, 61], [60, 53]], suit(66, 49, 9, 13)); q.line(66, 42, 69, 53, gold); q.line(59, 59, 70, 59, gold) })
      wing(p, [[62, 42], [50, 23 - up], [36, 15 - up]], [[13, 12 - up], [6, 30 - up], [11, 50 - up * 0.5], [28, 62], [52, 58]], plume(1.03), gray, hex('#8d8994'))
      mane([[[64, 20], [54, 28], [52, 42], [46, 54]], [[62, 24], [50, 34], [46, 46], [37, 54]], [[63, 28], [57, 40], [58, 50], [52, 62]], [[66, 18], [54, 20], [46, 30], [36, 36]]])
      before(p, q => { q.rect(hx - 4, hy + 7, 6, 7, skin); q.rect(hx - 5, hy + 11, 8, 2, green); face(q, hx, hy, true, skin, shade, amber, light, light, hex('#b5573f')); q.poly([[hx - 9, hy - 3], [hx - 2, hy - 10], [hx + 6, hy - 7], [hx, hy - 3], [hx - 2, hy + 6], [hx - 8, hy + 9]], gold); q.line(hx - 6, hy - 5, hx + 3, hy - 8, glint) })
      arm([[65, 45], [71, 56], [80, 62 + w]]); before(p, q => { q.ellipse(83, 63 + w, 3, 2.8, skin); for (const v of [-2, 1, 3]) q.line(84, 63 + w, 89, 63 + v + w, skin) }); cap(64, 43, -1); return
    }
    const hx = cx, hy = 26 + w * 0.4
    const wings = () => { for (const k of [1, -1]) wing(p, [M(k * 5, 41), M(k * 18, 21 - up), M(k * 35, 13 - up)], [M(k * 56, 10 - up), M(k * 58, 31 - up), M(k * 51, 50 - up * 0.5), M(k * 35, 62), M(k * 13, 57)], plume(k > 0 ? 0.95 : 1.05), gray, hex('#8d8994')) }
    if (!back) { wings(); halo(hx, hy - 3) }
    mane([[M(5, 24), M(13, 34), M(12, 46), M(20, 58)], [M(6, 28), M(17, 38), M(18, 50), M(28, 58)], [M(-5, 26), M(-13, 36), M(-11, 47), M(-17, 56)], [M(4, 30), M(9, 44), M(15, 56), M(13, 68)]])
    ribbon(p, [M(-6, 58), M(-20, 55 + w), M(-33, 60 - w), M(-40, 67), M(-33, 72 + w), M(-24, 74), M(-26, 83), M(-38, 87 + w)], 5.5, silk, turn)
    ribbon(p, [M(6, 60), M(18, 64 - w), M(26, 58 + w), M(35, 63), M(36, 71 - w), M(28, 76), M(34, 85 + w), M(44, 86 - w)], 5, silk, turn)
    scythe(M(-34, 15 + w * 0.5), M(27, 88 + w * 0.5), e)
    leg([M(-4, 60), M(-16, 68 - s), M(-6, 82 - s)], 0.82); leg([M(4, 60), M(3 + s, 78), M(-2 + s, 95)])
    flap([M(-9, 57), M(9, 57), M(13, 66), M(12, 80 + w), M(18, 92 - w), M(9, 86), M(7, 72), M(0, 66), M(-10, 65)])
    ribbon(p, [M(8, 76), M(-4, 84 + w), M(-16, 82 - w), M(-14, 92 + w)], 5, silk, turn)
    if (back) arm([M(10, 44), M(18, 54), M(28, 59 + w)])
    before(p, q => { q.poly([M(-10, 40), M(10, 40), M(11, 47), M(7, 54), M(9, 61), M(0, 65), M(-9, 61), M(-7, 54), M(-11, 47)], suit(hx, 49, 12, 14)); if (back) { q.rect(hx - 1, 42, 2, 20, pit); return }
      q.poly([[hx - 6, 39], [hx + 6, 39], [hx, 43]], skin); q.line(hx - 9, 45, hx, 50, gold); q.line(hx + 8, 45, hx, 50, gold); q.rect(hx - 1, 50, 2, 13, sheen); q.line(hx - 7, 57, hx, 61, pit); q.line(hx + 6, 57, hx, 61, pit) })
    if (!back) { arm([M(10, 44), M(19, 54), M(30, 59 + w)]); before(p, q => { const [x, y] = M(33, 60 + w); q.ellipse(x, y, 3, 2.8, skin); for (const v of [-3, 0, 3]) q.line(x + 1, y, x + 6, y + v, skin); q.line(x, y, x + 1, y + 6, skin) }) }
    const hand: Pt = M(-24, 27 + w * 0.5)
    arm([M(-10, 44), M(-20, 43), hand]); before(p, q => { q.ellipse(hand[0], hand[1] - 1, 3.6, 3.4, skin); q.rect(hand[0] - 2, hand[1], 4, 1, shade) })
    cap(...M(-11, 42), -e); cap(...M(11, 42), e)
    if (back) { wings(); halo(hx, hy - 3); mane([[M(-5, 24), M(-9, 38), M(-6, 50), M(-12, 62)], [M(5, 24), M(10, 38), M(8, 52), M(15, 62)], [M(-2, 24), M(-3, 40), M(1, 54), M(-3, 68)], [M(2, 24), M(4, 40), M(3, 52), M(7, 66)]], 9); p.ellipse(hx, hy, 9, 9.5, gold); p.rect(hx - 9, hy, 18, 9, gold); for (const u of [-6, -2, 4]) p.line(hx + u * 0.6, hy - 7, hx + u * 1.2, hy + 10, glint); for (const u of [-4, 1, 6]) p.line(hx + u * 0.6, hy - 7, hx + u * 1.2, hy + 11, amber); return }
    before(p, q => { q.rect(hx - 3, hy + 8, 6, 6, skin); q.rect(hx - 5, hy + 12, 10, 2, green); face(q, hx, hy, false, skin, shade, amber, light, WHITE, hex('#b5573f')); q.poly([[hx - 10, hy + 9], [hx - 9, hy - 5], [hx - 4, hy - 10], [hx + 4, hy - 10], [hx + 9, hy - 5], [hx + 10, hy + 9], [hx + 7, hy + 3], [hx + 6, hy - 3], [hx + 1, hy - 7], [hx - 5, hy - 4], [hx - 7, hy + 2]], gold); q.line(hx - 6, hy - 6, hx - 1, hy - 9, glint); q.line(hx - 9, hy, hx - 9, hy + 6, glint) })
  }, spark(p, view, step) {
    for (let i = 0; i < 9; i++) { const x = 6 + chance(i * 5 + (view === 'side' ? 3 : 0)) * 112, y = 20 + ((chance(i * 9) * 76 - step * 4 + 80) % 76); p.set(x, y, hex('#ffe694')); if (i % 3 === 0) p.set(x, y - 1, hex('#ffb347')) }
  } },

  /** A vampire on her way to war as others go to a ball: a great ring of gold thorns behind her head, a red bodice under a gold breastplate, one shoulder in a spiked red and white shield of a plate, a skirt of black and red laced with gold, and a crossbow in each hand. */
  bloodthirstyAdversary: { w: 112, h: 98, body: 52, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = 56, M = (u: number, y: number): Pt => [cx + e * u, y], w = [0, 1.5, 0, -1.5][step % 4], s = legs(step), d = sink(step), foot = 95
    const red = hex('#b8202c'), blaze = hex('#ec4a42'), wine = hex('#6c1422'), black = hex('#2b2430'), gleam = hex('#5a5068'), gold = hex('#d8a441'), glint = hex('#ffe08c'), brass = hex('#8c5f28'), skin = hex('#eadcd8'), shade = hex('#b89aa2'), hair = hex('#33232e'), linen = hex('#d6ccc6'), wood = hex('#64402e'), iron = hex('#8b8796')
    const halo = (x: number, y: number, rx: number) => before(p, q => { for (let i = 0; i < 13; i++) { const t = -1.571 + (i - 6) * 0.4, r = i === 6 ? 20 : i % 2 ? 17 : 19; bar(q, [x + Math.cos(t) * rx, y + Math.sin(t) * 14], [x + (Math.cos(t) * r * rx) / 14, y + Math.sin(t) * r], 3.6, i % 2 ? gold : glint, 0.8) } const n = 60; for (let i = 0; i < n; i++) { const t = (i / n) * 6.283; q.ellipse(x + Math.cos(t) * rx, y + Math.sin(t) * 14, 2.1, 2.1, Math.sin(t) < -0.3 ? glint : Math.cos(t) > 0.5 ? brass : gold) } })
    // A crossbow, held by the grip: the stock, the bow across it, the string and the bolt.
    const bow = (g: Pt, tip: Pt, half = 11) => before(p, q => { const l = Math.hypot(tip[0] - g[0], tip[1] - g[1]), dx = (tip[0] - g[0]) / l, dy = (tip[1] - g[1]) / l, at = (f: number, v: number): Pt => [g[0] + dx * f - dy * v, g[1] + dy * f + dx * v]
      q.line(...at(l * 0.74, half), ...at(l * 0.34, 0), linen); q.line(...at(l * 0.74, -half), ...at(l * 0.34, 0), linen)
      bar(q, at(-7, 0), at(l * 0.95, 0), 5, wood, 4); bar(q, at(-6, -0.8), at(l * 0.9, -0.8), 1.4, hex('#9a6a48')); bar(q, at(l * 0.3, 0), at(l + 5, 0), 1.6, iron); q.poly([at(l + 2, 2.6), at(l + 8, 0), at(l + 2, -2.6)], hex('#d5d7e0'))
      for (const k of [-1, 1]) rope(q, [at(l * 0.86, 0), at(l * 0.98, k * half * 0.45), at(l * 0.84, k * half * 0.85), at(l * 0.9, k * (half + 2))], 4, 1.4, k > 0 ? iron : hex('#6a6675')); q.ellipse(...at(l * 0.86, 0), 2.6, 2.6, gold) })
    const fist = (x: number, y: number) => before(p, q => { q.ellipse(x, y, 3.8, 3.6, skin); q.rect(x - 2, y, 4, 1, shade); q.rect(x - 2, y + 2, 4, 1, shade) })
    const arm = (at: Pt[], k = 1) => { before(p, q => { limb(q, [at[0], at[1]], 8, (x, y) => lit(round(at[0][0], at[0][1] + 4, 7, 9, WHITE, linen, hex('#9f8f93'))(x, y), k), 7) }); before(p, q => { limb(q, [at[1], at[2]], 7, (x, y) => lit(round(at[1][0], at[1][1], 9, 9, blaze, red, wine)(x, y), k), 6); const t = 0.45; q.ellipse(at[1][0] + (at[2][0] - at[1][0]) * t, at[1][1] + (at[2][1] - at[1][1]) * t, 1.4, 1.4, gold) }) }
    const plate = (x: number, y: number, o: number) => before(p, q => { for (const [u, v] of [[3, -11], [8, -11], [12, -7]]) bar(q, [x + o * u * 0.5, y - 1], [x + o * (u + 3), y + v - 2], 4, gold, 0.8); q.poly([[x - o * 5, y - 6], [x + o * 9, y - 4], [x + o * 15, y + 9], [x + o * 2, y + 7], [x - o * 5, y + 3]], linen); q.poly([[x - o * 4, y - 4], [x + o * 7, y - 3], [x + o * 11, y + 5], [x + o * 2, y + 4], [x - o * 4, y + 1]], red); q.line(x - o * 3, y - 3, x + o * 5, y - 2, blaze) })
    const spiked = (x: number, y: number, o: number) => before(p, q => { for (const [u, v] of [[-2, -7], [3, -6], [7, -2]]) bar(q, [x, y], [x + o * u, y + v - 1], 3, gleam, 0.8); q.ellipse(x, y, 6, 5, round(x, y, 6, 5, gleam, black, hex('#18131c'))) })
    const skirt = (x: number, l: number, r: number, top: number) => before(p, q => { q.poly(curve([[x - 8, top], [x + 8, top], [x + 15, top + 14], [r, foot - 3], [x + 8, foot], [x - 8, foot], [l, foot - 3], [x - 15, top + 14]], 5), (u, v) => { const k = Math.sin((u - x) / (5 + (v - top) * 0.2) * 2.6 + w * 0.3); return k > 0.55 ? blaze : k < -0.5 ? wine : red }) })
    const drape = (rim: Pt[], a: RGB, b: RGB, hem: Pt[]) => before(p, q => { q.poly(rim, (x, y) => (Math.sin(x * 0.7 + y * 0.12) > 0.55 ? b : a)); for (let i = 0; i + 1 < hem.length; i++) q.line(...hem[i], ...hem[i + 1], gold, 2) })
    // The black panel, laced across with gold.
    const lace = (rim: Pt[], x: number, top: number, lean: number) => before(p, q => q.poly(rim, (u, v) => { const t = (u - x - lean * (v - top)), g = 11, m = (n: number) => ((n % g) + g) % g; return m(t + (v - top) * 0.7) < 1.3 || m(t - (v - top) * 0.7) < 1.3 ? gold : black }))
    const toe = (x: number, up: number) => before(p, q => q.ellipse(x, foot - up, 5, 2.4, black))
    if (side) {
      const hx = 57, hy = 25 + d
      halo(hx - 7, hy - 3, 6)
      arm([[61, 42 + d], [70, 48 + d], [78, 40 + d + w * 0.5]], 0.75); bow([80, 40 + d + w * 0.5], [95, 21 + w * 0.5], 10); fist(79, 39 + d + w * 0.5)
      skirt(55, 30 - s * 2, 77 + s * 2, 56 + d); toe(s ? 74 + s * 3 : 67, 0)
      lace([[56, 57 + d], [62, 57 + d], [75 + s, 91], [58 + s, 94]], 58, 57 + d, 0.2)
      drape([[49, 56 + d], [58, 56 + d], [58, 72], [50, 88 + w], [30, 94 - w], [20, 90 + w], [38, 76]], red, blaze, [[58, 58 + d], [58, 72], [50, 88 + w], [32, 94 - w]])
      drape([[48, 55 + d], [54, 56 + d], [48, 70], [36, 82 + w], [28, 76 - w], [42, 66]], black, gleam, [[53, 57 + d], [48, 70], [37, 81 + w]])
      before(p, q => { q.poly([[49, 38 + d], [61, 38 + d], [65, 45 + d], [60, 52 + d], [61, 59 + d], [48, 59 + d], [50, 51 + d]], round(55, 48 + d, 9, 13, blaze, red, wine)); q.poly([[51, 37 + d], [62, 38 + d], [66, 45 + d], [60, 48 + d], [52, 44 + d]], round(59, 42 + d, 8, 7, glint, gold, brass)); q.line(48, 57 + d, 61, 58 + d, gold, 1); q.line(48, 56 + d, 61, 57 + d, glint) })
      before(p, q => { q.rect(hx - 4, hy + 7, 6, 7, skin); q.poly([[hx - 8, hy + 16], [hx - 8, hy + 7], [hx - 3, hy + 11], [hx + 4, hy + 11], [hx + 3, hy + 16]], black); face(q, hx, hy, true, skin, shade, hair, hex('#ffcf5a'), INK, red); q.poly([[hx - 9, hy - 3], [hx - 3, hy - 10], [hx + 5, hy - 8], [hx + 1, hy - 4], [hx - 1, hy + 2], [hx - 4, hy + 7], [hx - 8, hy + 4]], hair); q.line(hx - 6, hy - 6, hx + 2, hy - 8, gleam); q.poly([[hx - 2, hy + 1], [hx - 7, hy - 3], [hx - 1, hy + 4]], skin); for (const u of [-6, -2, 2]) bar(q, [hx + u, hy - 7], [hx + u * 1.3, hy - 13], 2.4, hair, 0.7); q.rect(hx + 5, hy + 7, 1, 2, WHITE) })
      arm([[56, 43 + d], [60, 55 + d], [71, 60 + d - w * 0.5]]); bow([73, 61 + d - w * 0.5], [91, 72 - w * 0.5], 10); fist(73, 61 + d - w * 0.5); plate(54, 41 + d, -1); return
    }
    const hx = cx, hy = 25 + d
    if (!back) halo(hx, hy - 3, 14)
    const x = cx
    skirt(x, x - 27 - s * 2, x + 27 - s * 2, 56 + d); for (const k of [-1, 1]) if (k * s >= 0) toe(cx + k * 7, 0)
    const near = () => { arm([M(-12, 42 + d), M(-22, 50 + d), M(-28, 41 + d + w * 0.5)]); bow(M(-29, 41 + d + w * 0.5), M(-38, 19 + w * 0.5)); fist(...M(-29, 40 + d + w * 0.5)) }
    const other = () => { arm([M(12, 42 + d), M(22, 50 + d), M(29, 58 + d - w * 0.5)], 0.9); bow(M(31, 59 + d - w * 0.5), M(44, 72 - w * 0.5)); fist(...M(30, 59 + d - w * 0.5)) }
    if (back) {
      near(); other()
      drape([M(-7, 56 + d), M(7, 56 + d), M(10, 72), M(20, 90 + w), M(8, 94), M(-2, 90 + w), M(-12, 94 - w), M(-22, 89), M(-10, 72)], black, gleam, [M(7, 58 + d), M(10, 72), M(19, 89 + w)]); before(p, q => { q.line(...M(-7, 58 + d), ...M(-10, 72), gold, 2); q.line(...M(-10, 72), ...M(-21, 88), gold, 2) })
      before(p, q => { q.poly([M(-11, 38 + d), M(11, 38 + d), M(11, 45 + d), M(7, 52 + d), M(8, 59 + d), M(-8, 59 + d), M(-7, 52 + d), M(-11, 45 + d)], round(x, 48 + d, 11, 13, blaze, red, wine)); for (const v of [43, 47, 51]) { q.line(x - 3, v + d, x + 2, v + 2 + d, gold); q.line(x + 2, v + d, x - 3, v + 2 + d, gold) } q.rect(x - 8, 56 + d, 16, 2, gold) })
      spiked(...M(-12, 41 + d), -e); plate(...M(11, 41 + d), e)
      before(p, q => { q.rect(hx - 3, hy + 7, 6, 7, skin); q.poly([[hx - 10, hy + 7], [hx - 4, hy + 12], [hx + 4, hy + 12], [hx + 10, hy + 7], [hx + 8, hy + 17], [hx - 8, hy + 17]], black); q.ellipse(hx, hy, 8, 9, hair); q.ellipse(hx, hy + 2, 4, 4, gleam); q.ellipse(hx, hy + 2, 2.6, 2.6, hair); for (const u of [-6, -2, 2, 6]) bar(q, [hx + u * 0.8, hy - 6], [hx + u * 1.3, hy - 13 + Math.abs(u) * 0.4], 2.4, hair, 0.7) })
      // The ring stands on a stem from her collar, this side of her head.
      halo(hx, hy - 3, 14); before(p, q => bar(q, [hx, hy + 11], [hx, hy + 18], 3, gold)); return
    }
    lace([M(-8, 57 + d), M(3, 57 + d), M(6, 76), M(4 - s, 94), M(-16 - s, 94), M(-13, 76)], x, 57 + d, -0.12)
    drape([M(0, 57 + d), M(8, 57 + d), M(14, 68), M(22, 82), M(30 - s, 92 + w), M(20, 94), M(12, 84), M(5, 72)], red, blaze, [M(1, 58 + d), M(6, 72), M(13, 84), M(20, 93)])
    drape([M(-2, 56 + d), M(6, 56 + d), M(9, 68), M(13, 80 + w), M(5, 76), M(1, 68)], hex('#6f6a7c'), hex('#9a95a6'), [M(6, 58 + d), M(9, 68), M(13, 79 + w)])
    drape([M(-9, 57 + d), M(-6, 57 + d), M(-12, 74), M(-19 - s, 94), M(-28 - s, 91), M(-18, 72)], wine, red, [M(-7, 58 + d), M(-13, 74), M(-19 - s, 92)])
    near(); other()
    before(p, q => { q.poly([M(-10, 39 + d), M(10, 39 + d), M(11, 45 + d), M(7, 52 + d), M(8, 59 + d), M(-8, 59 + d), M(-7, 52 + d), M(-11, 45 + d)], round(x, 48 + d, 11, 13, blaze, red, wine)); q.rect(x - 1, 48 + d, 1, 9, wine); q.line(x - 8, 56 + d, x, 58 + d, gold, 1); q.line(x, 58 + d, x + 7, 56 + d, gold, 1); q.line(x - 8, 55 + d, x, 57 + d, glint); q.line(x, 57 + d, x + 7, 55 + d, glint) })
    before(p, q => { q.poly([[x - 9, 37 + d], [x + 9, 37 + d], [x + 10, 44 + d], [x + 5, 49 + d], [x, 46 + d], [x - 5, 49 + d], [x - 10, 44 + d]], round(x, 42 + d, 10, 7, glint, gold, brass)); q.rect(x - 1, 39 + d, 2, 3, red) })
    spiked(...M(-12, 41 + d), -1); plate(...M(11, 41 + d), 1)
    before(p, q => { q.rect(hx - 3, hy + 7, 6, 6, lit(shade, 0.8)); q.poly([[hx - 10, hy + 7], [hx - 4, hy + 13], [hx + 4, hy + 13], [hx + 10, hy + 7], [hx + 7, hy + 15], [hx - 7, hy + 15]], black); for (const u of [-1, 1]) q.poly([[hx + u * 6, hy - 1], [hx + u * 12, hy - 5], [hx + u * 7, hy + 4]], u > 0 ? shade : skin); for (const u of [-6, -2, 2, 6]) bar(q, [hx + u * 0.8, hy - 6], [hx + u * 1.3, hy - 14 + Math.abs(u) * 0.4], 2.4, hair, 0.7)
      face(q, hx, hy, false, skin, shade, hair, hex('#ffcf5a'), INK, red); q.poly([[hx - 5, hy + 5], [hx + 5, hy + 5], [hx + 2, hy + 11], [hx - 2, hy + 11]], skin); q.rect(hx - 3, hy + 5, 6, 1, red); q.rect(hx - 3, hy + 6, 6, 2, wine); q.rect(hx - 2, hy + 6, 1, 2, WHITE); q.rect(hx + 1, hy + 6, 1, 2, WHITE); q.poly([[hx - 8, hy + 2], [hx - 8, hy - 5], [hx - 4, hy - 9], [hx + 4, hy - 9], [hx + 8, hy - 5], [hx + 8, hy + 2], [hx + 6, hy - 4], [hx, hy - 6], [hx - 6, hy - 4]], hair); q.line(hx - 4, hy - 8, hx + 2, hy - 8, gleam) })
  } },

  /** The thing in the wood that children are told of: a gaunt gray-green body in a torn robe the color of a bruise, a shaggy pelt for a head with four green eyes in it, antlers hung with stars of tied twigs, and fingers as long as branches, one of them always beckoning. */
  oldStickfingers: { w: 128, h: 108, body: 42, glow: 0.04, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = 64, M = (u: number, y: number): Pt => [cx + e * u, y], w = [0, 1.5, 0, -1.5][step % 4], s = legs(step), d = sink(step), foot = 104, a = step * 1.57
    const moss = hex('#6d7551'), pale = hex('#a4a878'), bark = hex('#414a35'), line = hex('#353b2c'), robe = hex('#3d3046'), fold = hex('#5f4d6b'), pit = hex('#291f31'), fur = hex('#694430'), tuft = hex('#98694a'), deep = hex('#3c2721'), horn = hex('#cfbd92'), hornlo = hex('#8c7650'), twig = hex('#7b5638'), twine = hex('#b58a5a')
    const flesh = (x: number, y: number, rx: number, ry: number, k = 1): Fill => (u, v) => lit(round(x, y, rx, ry, pale, moss, bark)(u, v), k)
    const rags = (rim: Pt[], k = 1, n = 17) => before(p, q => { const x = (rim[0][0] + rim[1][0]) / 2, f = fan(x, Math.min(rim[0][1], rim[1][1]) - 22, n, w, fold, robe, pit); q.poly(rim, (u, v) => lit(f(u, v), k)) })
    /** A hand: a knot of a palm, and fingers of three joints each, out from it at the angles given. */
    const hand = (x: number, y: number, ways: number[], bend: number, long: number, k = 1) => before(p, q => { ways.forEach((t, i) => { const r = long * (i === ways.length - 1 ? 0.7 : 1 - Math.abs(i - 1) * 0.07), t1 = t + Math.sin(a + i * 1.3) * 0.12, t2 = t1 + bend + Math.sin(a + i) * 0.1, t3 = t2 + bend * 1.1, j1: Pt = [x + Math.cos(t1) * r * 0.45, y + Math.sin(t1) * r * 0.45], j2: Pt = [j1[0] + Math.cos(t2) * r * 0.35, j1[1] + Math.sin(t2) * r * 0.35], j3: Pt = [j2[0] + Math.cos(t3) * r * 0.3, j2[1] + Math.sin(t3) * r * 0.3], f = lit(i % 2 ? moss : mix(moss, pale, 0.55), k); bar(q, [x, y], j1, 4, f, 3); q.ellipse(j1[0], j1[1], 2.2, 2.2, lit(pale, k)); bar(q, j1, j2, 3, f, 2.4); q.ellipse(j2[0], j2[1], 1.7, 1.7, f); bar(q, j2, j3, 2.4, lit(horn, k), 0.8) }); q.ellipse(x, y, 5, 4.6, flesh(x, y, 5, 5, k)) })
    const arm = (at: Pt[], k = 1) => before(p, q => { limb(q, at, 8, flesh(at[1][0], at[1][1] - 2, 9, 9, k), 5.5); q.ellipse(at[1][0], at[1][1], 4.4, 4.4, flesh(at[1][0], at[1][1], 4, 4, k)) })
    const antler = (x: number, y: number, o: number, k = 1, slim = 1) => before(p, q => { const at = (u: number, v: number): Pt => [x + o * u * slim * 1.12, y + v], f = (t: number): RGB => lit(t < 0.25 ? hornlo : horn, k); rope(q, [at(2, 0), at(10, -3), at(20, -4), at(27, -13)], 6, 1.6, f); rope(q, [at(7, -2), at(10, -9), at(8, -17)], 3.6, 1, f); rope(q, [at(15, -4), at(19, -10), at(18, -18)], 3.4, 1, f); rope(q, [at(18, -3), at(28, -2), at(34, -8)], 3.4, 1, f) })
    // Twigs tied into a star, and hung by a thread.
    const star = (x: number, y: number, r: number, n: number, drop: number) => before(p, q => { const sw = Math.sin(a + n * 2) * 2, u = x + sw, v = y + drop; q.line(x, y, u, v - r * 0.4, twine); for (let i = 0; i < 3; i++) { const t = n + (i * Math.PI * 2) / 3 + sw * 0.05, a0 = Math.cos(t), b0 = Math.sin(t), m: Pt = [u + a0 * r * 0.4, v + b0 * r * 0.4]; bar(q, [m[0] - b0 * r, m[1] + a0 * r], [m[0] + b0 * r, m[1] - a0 * r], 1.6, i % 2 ? twig : lit(twig, 1.3)) } })
    const pelt = (q: Pixels, x: number, y: number, at: [number, number, number, number][]) => at.forEach(([u, v, du, dv], i) => bar(q, [x + u, y + v], [x + u + du, y + v + dv + Math.sin(a + i) * 0.8], 6, i % 3 === 0 ? tuft : i % 3 === 1 ? fur : deep, 0.8))
    const eye = (q: Pixels, x: number, y: number, r: number) => { q.ellipse(x, y, r + 0.9, r + 0.9, hex('#1d5a2a')); q.ellipse(x, y, r, r, hex('#7dff6a')); q.set(x - 0.5, y - 0.5, hex('#efffd8')) }
    const ribs = (q: Pixels, x: number, y: number, half: number) => { for (let i = 0; i < 4; i++) for (const u of [-1, 1]) q.line(x + u * 2, y + i * 4, x + u * (half - i), y + i * 4 - 2, line) }
    if (side) {
      const hx = 72, hy = 31 + d
      hand(99, 45 + d + w * 0.5, [-0.7, -0.15, 0.3, 1.2], 0.42, 24, 0.72); arm([[70, 48 + d], [84, 56 + d], [97, 46 + d + w * 0.5]], 0.72)
      rags([[68, 44 + d], [80, 48 + d], [84, 58 + d], [80, 66 + w], [76, 60], [72, 68 - w], [66, 58 + d]], 0.75)
      rags([[48, 64 + d], [72, 64 + d], [79, 78], [88 + s * 2, 94], [94 + s * 3, 103], [80, 101 + w * 0.5], [70, 104], [58, 101], [44, 104], [34, 100 - w], [18, 104], [6, 99 + w], [20, 94], [14, 86 - w], [34, 82]])
      before(p, q => { q.poly([[48, 42 + d], [62, 36 + d], [74, 44 + d], [75, 54 + d], [68, 62 + d], [70, 70 + d], [50, 70 + d], [47, 56 + d]], flesh(62, 50 + d, 14, 18)); for (let i = 0; i < 4; i++) q.line(64, 51 + i * 4 + d, 73 - i, 48 + i * 4 + d, line) })
      rags([[46, 62 + d], [60, 66 + d], [73, 62 + d], [76, 72], [64, 80 + w], [52, 76], [44, 84 - w], [38, 74]])
      antler(hx - 1, hy - 9, 1, 0.72, 0.62); antler(hx - 5, hy - 8, -1)
      before(p, q => { limb(q, [[62, 42 + d], [hx - 2, hy + 6]], 9, flesh(66, 36 + d, 8, 8)) })
      before(p, q => { q.poly([[hx - 4, hy - 7], [hx + 8, hy - 6], [hx + 15, hy + 5], [hx + 14, hy + 12], [hx + 8, hy + 13], [hx - 1, hy + 9]], flesh(hx + 6, hy + 2, 11, 12)); q.line(hx + 6, hy + 10, hx + 14, hy + 10, line); q.set(hx + 13, hy + 7, INK); for (const u of [8, 11]) q.rect(hx + u, hy + 11, 1, 2, horn) })
      before(p, q => { q.ellipse(hx - 4, hy - 2, 9, 9, fur); pelt(q, hx, hy, [[-8, -7, -6, -7], [-3, -9, -2, -8], [2, -8, 5, -7], [-10, -2, -9, -3], [-10, 3, -9, 3], [-8, 6, -6, 8], [-3, 5, -3, 9], [2, -6, 8, 0], [-5, -4, -6, 2], [-2, 0, -3, 7]]) })
      before(p, q => { eye(q, hx + 7, hy, 2); eye(q, hx + 4, hy + 5, 1.3) })
      star(hx - 25, hy - 12, 7, 0.3, 15); star(hx - 42, hy - 15, 6, 1, 20); star(hx + 22, hy - 17, 5.5, 2, 13)
      const g: Pt = [86, 64 + d - w * 0.5]
      arm([[58, 48 + d], [70, 64 + d], g]); rags([[50, 41 + d], [61, 42 + d], [70, 54 + d], [73, 64 + w], [67, 62], [63, 74 - w], [57, 66], [50, 72 + w], [48, 56 + d]]); hand(g[0] + 3, g[1], [-0.5, 0, 0.5, 1.5], 0.3, 25); return
    }
    const hx = cx, hy = 32 + d
    const train = () => { const n = 14, rim: Pt[] = [M(-12, 64 + d), M(12, 64 + d), M(20, 76), M(30, 88)]; for (let i = 0; i <= n; i++) rim.push(M(46 + s - (92 * i) / n, foot - (i % 2 ? 6 : chance(i) * 2) + (i % 4 === 0 ? w * 0.4 : 0) - (i === 0 || i === n ? 2 : 0))); rim.push(M(-30, 88), M(-20, 76)); rags(rim) }
    const lh: Pt = M(-39, 48 + d + w * 0.5), rh: Pt = M(38, 58 + d - w * 0.5), flip = (t: number) => (back ? Math.PI - t : t)
    const arms = () => {
      arm([M(-15, 48 + d), M(-31, 64 + d), lh]); hand(...lh, [-1.9, -1.45, -1.0, -0.35].map(flip), e * 0.24, 25)
      arm([M(15, 48 + d), M(28, 58 + d), rh], 0.88); hand(...rh, [-0.35, 0.15, 0.65, 1.8].map(flip), e * 0.34, 24, 0.94)
      rags([M(-10, 42 + d), M(-18, 43 + d), M(-27, 52 + d), M(-35, 62 + w), M(-30, 64), M(-31, 76 - w), M(-24, 69), M(-21, 79 + w), M(-16, 68), M(-11, 60 + d)])
      rags([M(10, 42 + d), M(18, 43 + d), M(26, 50 + d), M(34, 58 - w), M(29, 62), M(33, 74 + w), M(24, 68), M(22, 77 - w), M(16, 68), M(11, 60 + d)], 0.88)
    }
    train()
    before(p, q => { q.poly([M(-8, 40 + d), M(8, 40 + d), M(18, 45 + d), M(15, 56 + d), M(9, 63 + d), M(10, 72 + d), M(-10, 72 + d), M(-9, 63 + d), M(-15, 56 + d), M(-18, 45 + d)], flesh(hx, 53 + d, 18, 18)); if (back) { for (let i = 0; i < 7; i++) q.rect(hx - 1, 44 + i * 4 + d, 2, 2, pale); ribs(q, hx, 51 + d, 11) } else { q.line(hx, 45 + d, hx, 62 + d, line); q.line(hx - 12, 46 + d, hx - 2, 48 + d, line); q.line(hx + 11, 46 + d, hx + 1, 48 + d, line); ribs(q, hx, 53 + d, 10) } })
    rags([M(-12, 64 + d), M(0, 69 + d), M(12, 63 + d), M(18, 74), M(10, 84 + w), M(2, 78), M(-6, 88 - w), M(-12, 79), M(-20, 80 + w)])
    arms()
    for (const k of [-1, 1]) antler(...M(k * 4, hy - 8), e * k, k > 0 ? 0.88 : 1)
    before(p, q => q.rect(hx - 4, hy + 6, 8, 9, flesh(hx, hy + 8, 5, 8)))
    if (!back) before(p, q => { q.poly([[hx - 8, hy - 7], [hx + 8, hy - 7], [hx + 8, hy + 2], [hx + 5, hy + 13], [hx, hy + 17], [hx - 5, hy + 13], [hx - 8, hy + 2]], flesh(hx, hy + 4, 9, 13)); q.line(hx - 1, hy + 3, hx - 1, hy + 9, line); q.line(hx - 4, hy + 11, hx + 3, hy + 11, line); for (const u of [-3, 0, 2]) q.rect(hx + u, hy + 12, 1, 2, horn) })
    before(p, q => { if (back) q.ellipse(hx, hy - 4, 11, 11, fur); else { q.ellipse(hx, hy - 7, 10, 4.5, fur); for (const u of [-9, 9]) q.ellipse(hx + u, hy - 1, 4, 8, u < 0 ? tuft : deep) }; pelt(q, hx, hy, [[-7, -8, -7, -7], [-3, -9, -3, -9], [3, -9, 2, -10], [7, -8, 7, -6], [-9, -5, -10, -1], [-9, -1, -9, 5], [-8, 2, -5, 10], [9, -5, 10, -1], [9, -1, 9, 5], [8, 2, 5, 10], ...(back ? [[-4, -4, -3, 5], [3, -4, 3, 5], [-4, 3, -3, 9], [0, 2, 0, 12], [4, 3, 3, 9]] as [number, number, number, number][] : [])]) })
    if (!back) before(p, q => { eye(q, hx - 4, hy + 1, 2.2); eye(q, hx + 4, hy + 1, 2.2); eye(q, hx - 4, hy + 7, 1.3); eye(q, hx + 3, hy - 4, 1.3) })
    star(...M(30, hy - 12), 8, 0.4, 15); star(...M(42, hy - 15), 6.5, 1.3, 27); star(...M(-21, hy - 11), 5.5, 2.1, 12)
  } },
} satisfies Record<string, Beast>
