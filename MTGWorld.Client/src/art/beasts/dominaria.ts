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
/** A rope, horn or tail along a curve, from one thickness to another; `f` may band it along its length. */
const rope = (p: Pixels, at: Pt[], wide: number, end: number, f: RGB | ((t: number, i: number) => RGB)) => { const c = curve(at); c.forEach(([x, y], i) => { const t = i / (c.length - 1), r = Math.max(0.6, (wide + (end - wide) * t) / 2); p.ellipse(x, y, r, r, typeof f === 'function' ? f(t, i) : f) }) }
/** Three tones on something round, lit from above and the left, in the colors given. */
const round = (x: number, y: number, rx: number, ry: number, hi: RGB, f: RGB, lo: RGB) => (u: number, v: number): RGB => { const k = ((u - x) / rx) * 0.5 + ((v - y) / ry) * 0.8; return k < -0.4 ? hi : k > 0.42 ? lo : f }
/** The same number for the same question, as good as chance. */
const chance = (i: number) => { const v = Math.sin(i * 127.1 + 3.7) * 43758.5453; return v - Math.floor(v) }
/** A thorn, or anything that runs to a point: dark below, light above. */
const thorn = (q: Pixels, [x, y]: Pt, dx: number, dy: number, wide: number, f: RGB) => { bar(q, [x, y], [x + dx, y + dy], wide, f, 0.5); q.line(x, y - wide * 0.3, x + dx * 0.75, y + dy * 0.75 - wide * 0.2, lit(f, 1.35)) }
/** A wing of quills with round ends: each from somewhere along the arm to its own tip, the first from the wrist and the last from the shoulder. */
const quills = (q: Pixels, arm: Pt[], tips: Pt[], wide: number, f: (t: number) => RGB, far = 1, m = tips.length * 2 - 1) => {
  const a = curve(arm).reverse(), c = curve(tips, 8)
  for (let i = 0; i < m; i++) {
    const g = i / (m - 1), [x0, y0] = a[Math.round(g * (a.length - 1))], [x1, y1] = c[Math.round(g * (c.length - 1))], k = (i % 2 ? 0.95 : 1) * far, x2 = x0 + (x1 - x0) * k, y2 = y0 + (y1 - y0) * k, l = Math.hypot(x2 - x0, y2 - y0) || 1, nx = -(y2 - y0) / l, ny = (x2 - x0) / l
    for (let j = 0; j <= l; j += 0.5) { const t = j / l, r = (wide / 2) * (t < 0.88 ? 0.7 + t * 0.35 : Math.sqrt(Math.max(0, 1 - ((t - 0.88) / 0.12) ** 2))); for (let v = -r; v <= r; v += 0.5) q.set(x0 + ((x2 - x0) * j) / l + nx * v, y0 + ((y2 - y0) * j) / l + ny * v, v > r - 0.9 ? lit(f(t), 0.74) : f(t)) }
  }
}
/** Stained glass set in dark lead, its panes counted from a corner that moves along with what it covers. */
const glass = (ox: number, oy: number, k = 1, size = 5): Fill => (x, y) => {
  let a = 99, b = 99, id = 0
  const u = (x - ox + 200) / size, v = (y - oy + 200) / size
  for (let j = -1; j < 2; j++) for (let i = -1; i < 2; i++) { const m = Math.floor(u) + i, n = Math.floor(v) + j, h = m * 13 + n * 57, l = Math.hypot(m + 0.15 + chance(h) * 0.7 - u, n + 0.15 + chance(h + 9) * 0.7 - v); if (l < a) { b = a; a = l; id = h } else if (l < b) b = l }
  return lit(b - a < 0.16 ? LEAD : PANES[Math.floor(chance(id + 31) * PANES.length)], k)
}
const LEAD = hex('#2c2540'), PANES = ['#3f8fe0', '#6fd6f0', '#8a4fd0', '#ff9a3c', '#3f8fe0', '#c05ad0', '#a8ecf8'].map(hex)
/** A rose window: orange panes around a middle. */
const rose = (q: Pixels, x: number, y: number, r: number, k = 1) => q.ellipse(x, y, r, r, (u, v) => { const a = u + 0.5 - x, b = v + 0.5 - y, l = Math.hypot(a, b); return lit(l > r - 1 ? LEAD : l < 1.4 ? hex('#fff0a8') : Math.abs(a) < 0.6 || Math.abs(b) < 0.6 ? hex('#a8481c') : a + b < 0 ? hex('#ffc25a') : hex('#ff8a34'), k) })
/** A chain along a curve: one link lies flat, the next stands on edge. */
const chain = (q: Pixels, at: Pt[], f: RGB) => {
  const c = curve(at); let run = 0, n = 0
  c.forEach(([x, y], i) => { if (i) run += Math.hypot(x - c[i - 1][0], y - c[i - 1][1]); if (i && run < n * 2.7) return; n++; if (n % 2) { q.rect(x - 1.5, y - 1.5, 4, 4, lit(f, 0.85)); q.rect(x - 0.5, y - 1.5, 2, 1, lit(f, 1.5)); q.rect(x - 0.5, y - 0.5, 2, 2, lit(f, 0.3)) } else q.rect(x - 0.5, y - 0.5, 2, 2, lit(f, 1.25)) })
}
/** Strings of moss that hang from something. */
const moss = (q: Pixels, x: number, y: number, long: number, sway: number, f: RGB) => { for (let i = 0; i < long; i++) q.set(x + Math.sin(i * 0.5 + sway) * (i / long), y + i, i % 3 ? f : lit(f, 1.25)) }

/** Dominaria. */
export const DOMINARIA = {
  /** Serra's heir before the sunset: a dark face held high, black-brown hair longer than she is and all of it blown to one side, gray wings with the evening in their round tips, plate of stained glass with a rose window on each shoulder, a gray gown over it, a spear with a glass point, and a tall glass-paned shield. */
  lyraDawnbringer: { w: 136, h: 110, body: 43, flies: true, glow: 0.14, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, x = side ? 73 : 68, M = (u: number, y: number): Pt => [x + e * u, y], up = [0, 4, 1, -4][step % 4], w = [0, 2, 0, -2][step % 4], s = legs(step), hy = 25
    const skin = hex('#8f5636'), shade = hex('#643620'), cloth = hex('#a9afc4'), pale = hex('#d5d9e6'), fold = hex('#6c7290'), slate = hex('#4a4c66'), rim = hex('#8f94b0'), wood = hex('#6a4630'), dark = hex('#2e1a1e'), strand = hex('#5c3026'), warm = hex('#a85a30')
    const plume = (k: number) => (t: number): RGB => lit(hex(t < 0.42 ? '#8a8aa2' : t < 0.58 ? '#b99a9e' : t < 0.74 ? '#e8a67c' : t < 0.9 ? '#ffc98c' : '#fff3d6'), k)
    const wing = (arm: Pt[], tips: Pt[], k = 1) => before(p, q => { quills(q, arm, tips, 9, plume(k), 1, 13); quills(q, arm, tips, 8, t => lit(hex(t < 0.6 ? '#73758f' : '#a3a3b8'), k), 0.52, 11); quills(q, arm, tips, 7, () => lit(hex('#c3c3d2'), k), 0.24, 11); rope(q, arm, 6, 4, lit(hex('#dcdce6'), k)) })
    const silk = (x0: number, k = 1): Fill => (u, v) => { const g = Math.sin(Math.atan2(u - x0, Math.max(4, v - 40)) * 16 + w * 0.3); return lit(g > 0.45 ? pale : g < -0.5 ? fold : cloth, k) }
    const locks: Fill = (u, v) => { const g = Math.sin(v * 0.95 + e * (side ? 0.45 : 0.55) * u + Math.sin(u * 0.13) * 1.8), h = Math.sin(u * 0.21 + v * 0.13); return g > 0.7 && h > 0.2 ? warm : g > 0.35 ? strand : dark }
    const spear = (at: Pt, to: Pt) => before(p, q => {
      const n = Math.hypot(to[0] - at[0], to[1] - at[1]), a = (to[0] - at[0]) / n, b = (to[1] - at[1]) / n, P = (f: number, r: number): Pt => [to[0] - a * f - b * r, to[1] - b * f + a * r]
      bar(q, at, P(16, 0), 2.6, wood); q.poly([P(0, 0), P(10, 4.6), P(18, 2), P(18, -2), P(10, -4.6)], LEAD); q.poly([P(3, 0), P(10, 3.2), P(16, 1), P(16, 0), P(3, 0)], hex('#ff9a3c')); q.poly([P(3, 0), P(10, -3.2), P(16, -1), P(16, 0)], hex('#6fd6f0')); bar(q, P(19, 6), P(19, -6), 2.4, slate, 2.4); thorn(q, P(19, 5), a * 5 - b * 2, b * 5 + a * 2, 2, rim); thorn(q, P(19, -5), a * 5 + b * 2, b * 5 - a * 2, 2, rim)
    })
    const greave = (hip: Pt, knee: Pt, toe: Pt, k = 1) => before(p, q => { limb(q, [hip, knee], 8, glass(knee[0], knee[1], k), 7); limb(q, [knee, [toe[0], toe[1] - 3]], 7.4, glass(knee[0] + 2, knee[1] + 1, k), 4.4); q.poly([[toe[0] - 3, toe[1] - 4], [toe[0] + 2, toe[1] - 4], [toe[0] + (side ? 7 : 3), toe[1]], [toe[0] - 3, toe[1]]], lit(slate, k)); rose(q, knee[0], knee[1], 3.4, k) })
    const sleeve = (at: Pt[], drop: number, k = 1) => before(p, q => { const [a, b, c] = at, o = b[0] < a[0] ? -1 : 1; limb(q, at, 6, glass(b[0], b[1], k), 4); q.poly(curve([[a[0] - 2 * o, a[1] - 1], [b[0] + 3 * o, b[1] - 3], [c[0] + o, c[1] - 2], [c[0] - 2 * o, c[1] + drop + w * 0.5], [b[0] - 4 * o, b[1] + drop * 0.5]], 5), silk(a[0], k)); q.ellipse(c[0], c[1], 3, 3, lit(slate, k)) })
    const gown = (pts: Pt[], x0: number, k = 1) => before(p, q => q.poly(curve(pts, 6), silk(x0, k)))
    if (side) {
      wing([[64, 42], [60, 28 - up], [52, 16 - up], [40, 10 - up]], [[24, 16 - up], [20, 34 - up], [28, 54 - up], [44, 66], [56, 64]], 0.72)
      // The shield goes ahead of her, on the far arm, seen nearly from its edge.
      before(p, q => { limb(q, [[74, 46], [82, 52], [90, 54]], 5, glass(80, 50, 0.7)); q.poly([[88, 34], [95, 29], [102, 38], [103, 60], [96, 86], [89, 72], [86, 50]], slate); q.poly([[95, 33], [99, 39], [100, 60], [96, 79], [94, 62]], glass(95, 50)); rose(q, 97, 46, 4); q.line(88, 34, 95, 29, rim); q.line(88, 35, 86, 50, rim); q.line(86, 50, 89, 72, rim) })
      gown([[62, 56], [75, 58], [76, 72], [64, 88], [44, 98 + w], [50, 84], [55, 70]], 68, 0.78)
      greave([70, 62], [71 - s * 2, 78], [67 - s * 5, 104], 0.74); greave([71, 62], [76 + s * 2, 78], [74 + s * 5, 106])
      gown([[62, 54], [73, 56], [73, 68], [62, 84], [48, 92 - w], [32, 102 - w], [40, 86], [50, 72], [57, 62]], 68)
      before(p, q => { q.poly(curve([[63, 40], [75, 40], [79, 48], [75, 54], [75, 61], [62, 61], [64, 52], [61, 46]], 5), glass(64, 40)); q.rect(62, 57, 13, 2, slate) })
      wing([[64, 44], [54, 28 - up], [40, 15 - up], [24, 14 - up]], [[7, 21 - up], [4, 42 - up], [10, 62 - up], [26, 76 - up * 0.5], [50, 72]])
      before(p, q => { q.rect(69, 32, 6, 9, shade); q.ellipse(75, hy, 7, 8, skin); q.poly([[79, hy - 2], [83.5, hy + 2], [81, hy + 3.5], [80, hy + 7], [75, hy + 9], [70, hy + 6]], skin); q.rect(78, hy - 3, 4, 1, dark); q.rect(79, hy - 1, 2, 3, INK); q.rect(79, hy + 5, 3, 1, hex('#5a2420')) })
      before(p, q => { q.poly(curve([[80, hy - 6], [74, hy - 10], [66, hy - 9], [56, hy - 2], [44, hy + 4 + w], [30, hy + 7 - w], [14, hy + 16 + w], [26, hy + 16], [20, hy + 25 + w], [34, hy + 21], [30, hy + 32 - w], [46, hy + 24], [56, hy + 24], [66, hy + 16], [72, hy + 7], [74, hy - 2]], 6), locks); q.line(72, hy - 4, 81, hy - 5, hex('#f0c050')) })
      spear([78, 104], [92, 6]); sleeve([[67, 45], [73, 55], [84, 60]], 22); before(p, q => { rose(q, 67, 44, 5.4) }); return
    }
    const wings = () => { for (const u of [1, -1]) wing([M(u * 6, 44), M(u * 17, 27 - up), M(u * 33, 13 - up), M(u * 50, 13 - up)], [M(u * 63, 26 - up), M(u * 64, 48 - up), M(u * 55, 69 - up), M(u * 36, 82 - up * 0.5), M(u * 10, 72)], u > 0 ? 0.95 : 1) }
    const mane = () => before(p, q => q.poly(curve([M(4, hy - 9), M(-6, hy - 9), M(-14, hy - 1), M(-24, hy + 9 + w), M(-36, hy + 14 - w), M(-52, hy + 27 + w), M(-40, hy + 27), M(-48, hy + 37 - w), M(-33, hy + 33), M(-34, hy + 43 + w), M(-22, hy + 33), M(-12, hy + 30), M(-4, hy + 20), M(5, hy + 8)], 6), locks))
    const shield = () => before(p, q => {
      limb(q, [M(10, 46), M(17, 54), M(20, 58)], 5, glass(x, 50)); const R = (k: number): Pt[] => ([[0, -25], [10, -17], [13, 2], [4, 33], [-7, 14], [-11, -12]] as Pt[]).map(([u, v]) => M(24 + u * k, 59 + v * k + s * 0.6))
      q.poly(R(1), back ? lit(slate, 0.8) : slate); if (back) { for (const v of [50, 66]) q.line(M(16, v)[0], v, M(33, v)[0], v, wood, 2); return }
      q.poly([M(24, 37), M(32, 44), M(34.5, 61), M(28, 86), M(26, 66), M(29, 52)], glass(24, 40)); q.poly([M(24, 37), M(29, 52), M(24, 62), M(20, 52)], glass(26, 45)); rose(q, M(27, 0)[0], 55, 5); const r = R(1); q.line(...r[5], ...r[0], rim); q.line(...r[5], ...r[4], rim); q.line(...r[4], ...r[3], rim)
    })
    const arm = () => { spear(M(-16, 104), M(-33, 8)); sleeve([M(-9, 45), M(-18, 53), M(-24, 60 - s * 0.5)], 26) }
    if (back) { shield(); arm() } else { wings(); mane() }
    gown([M(-7, 56), M(8, 56), M(10, 72), M(4, 90 + w), M(-14, 98), M(-32, 104 - w), M(-22, 88), M(-13, 70)], x, 0.76)
    greave(M(-3, 62), M(-5 - s, 78), M(-6 - s, 105 - (s > 0 ? 3 : 0)), back ? 1 : 0.85); greave(M(4, 62), M(8 + s, 78), M(11 + s, 106 - (s < 0 ? 3 : 0)))
    gown(back ? [M(8, 56), M(-8, 56), M(-16, 72), M(-28, 92 + w), M(-36, 103 - w), M(-12, 98 + w), M(4, 92), M(11, 76)] : [M(1, 56), M(-8, 55), M(-14, 68), M(-25, 86), M(-38, 101 + w), M(-20, 97 - w), M(-7, 86), M(-1, 70)], x)
    before(p, q => {
      q.poly(curve([[x - 8, 41], [x + 8, 41], [x + 10, 47], [x + 6, 53], [x + 8, 61], [x, 64], [x - 8, 61], [x - 6, 53], [x - 10, 47]], 4), glass(x - 9, 40)); q.poly([[x - 7, 57], [x + 7, 57], [x + 8, 60], [x, 64], [x - 8, 60]], slate); q.rect(x - 1, 59, 2, 2, hex('#f0c050'))
      if (!back) for (const u of [-1, 1]) q.ellipse(x + u * 4, 49, 3.6, 3, hex(u < 0 ? '#ff9a3c' : '#e07a3a')); q.rect(x, 42, 1, 14, LEAD)
    })
    if (back) { wings(); mane() } else arm()
    for (const u of [-1, 1]) before(p, q => rose(q, x + u * 10, 44, 5.4, u > 0 ? 0.92 : 1))
    if (back) { before(p, q => { q.ellipse(x, hy - 1, 9, 9.4, locks); q.poly(curve([M(8, hy), M(7, hy + 14), M(-4, hy + 20), M(-20, hy + 20), M(-12, hy + 4)], 5), locks) }); return }
    before(p, q => {
      q.rect(x - 3, hy + 6, 6, 9, shade); q.ellipse(x, hy - 2, 9, 9, locks); q.ellipse(x + 0.5, hy + 1, 7, 8, (u, v) => (u > x + 4 || v > hy + 7 ? shade : skin)); q.poly([[x - 9, hy + 3], [x - 7, hy - 9], [x + 2, hy - 11], [x + 9, hy - 6], [x + 9, hy + 2], [x + 6, hy - 4], [x, hy - 7], [x - 5, hy - 2], [x - 7, hy + 7]], locks)
      q.line(x - 4, hy - 4, x + 6, hy - 4, hex('#f0c050')); q.set(x + 1, hy - 5, hex('#8ef0ff')); q.set(x + 1, hy - 4, hex('#8ef0ff'))
      for (const l of [x - 4, x + 3]) { q.rect(l, hy - 1, 3, 1, dark); q.rect(l, hy + 1, 3, 2, WHITE); q.rect(l + 1, hy + 1, 2, 2, hex('#3a2018')) } q.rect(x, hy + 4, 2, 1, shade); q.rect(x - 1, hy + 6, 4, 1, hex('#5a2420'))
    })
    shield()
  }, spark(p, view, step) { const x = view === 'side' ? 73 : 68; for (let i = 0; i < 9; i++) p.set(x + chance(i) * 110 - 55, 104 - ((chance(i + 40) * 90 + step * 22 * (i % 2)) % 92), hex(i % 3 ? '#ffd28a' : '#fff6da'), 210) } },

  /** A scout of Llanowar who has never once stood up straight: down on her haunches in olive and brown leather, ginger hair cropped and swept over, a sprig at her brow, one hand out behind her for balance, and low in the other a long green blade with a hook in its back. */
  llanowarEnvoy: { w: 106, h: 62, body: 39, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = side ? 44 : back ? 45 : 61, s = legs(step), d = sink(step), X = (u: number) => cx + e * u, Y = (v: number) => v + d
    const skin = hex('#f0b48c'), shade = hex('#c07f5c'), hair = hex('#d9702a'), glow = hex('#f6a04a'), deep = hex('#96431c'), cloth = hex('#6b7638'), dim = hex('#454f28'), leather = hex('#6a4a32'), strap = hex('#3f2d24'), plate = hex('#8d9c8c'), leaf = hex('#8fc23c'), steel = hex('#7f9a86'), edge = hex('#dcecd8')
    const blade = (q: Pixels, x: number, y: number, o: number, k = 1) => {
      const P = (u: number, v: number): Pt => [x + o * u * k, y + v]
      bar(q, P(-7, -4), P(2, 1), 3, strap); q.poly([P(2, -2), P(11, 1), P(19, 3.5), P(23, 2.5), P(22, -3.5), P(28, 2), P(34, 1), P(41, -4), P(37, 3), P(30, 7.5), P(20, 8.5), P(12, 6), P(9, 11), P(6.5, 5), P(2, 2.5)], steel)
      q.line(...P(12, 5), ...P(19, 7.5), edge, 1); q.line(...P(19, 7.5), ...P(29, 6.5), edge, 1); q.line(...P(29, 6.5), ...P(38, 0), edge, 1); q.line(...P(4, 1), ...P(17, 4), lit(steel, 0.65))
    }
    const leg = (hip: Pt, knee: Pt, ankle: Pt, toe: number, t: number) => before(p, q => {
      limb(q, [hip, knee], 7.4, lit(cloth, t), 6.6); const m: Pt = [hip[0] * 0.45 + knee[0] * 0.55, hip[1] * 0.45 + knee[1] * 0.55]; q.ellipse(m[0], m[1], 2.2, 1.8, lit(skin, t)); limb(q, [knee, ankle], 5.8, lit(plate, t * 0.72), 4.6); q.line(knee[0] - 1, knee[1] + 3, ankle[0] - 1, ankle[1] - 1, lit(plate, t * 1.15)); q.ellipse(knee[0], knee[1], 3.2, 3.2, lit(plate, t)); q.set(knee[0] - 1, knee[1] - 1, WHITE)
      const l = Math.min(ankle[0] - 2.5, ankle[0] + toe - 2.5), r = Math.max(ankle[0] + 2.5, ankle[0] + toe + 2.5); q.rect(Math.round(l), ankle[1] + 1, Math.round(r - l), 3, lit(strap, t * 1.2)); q.rect(Math.round(l), ankle[1] + 3, Math.round(r - l), 1, lit(strap, t * 0.8))
    })
    const arm = (at: Pt[], t: number, open: boolean, o: number) => before(p, q => {
      limb(q, at, 4.8, lit(skin, t), 3.8); bar(q, at[1], at[2], 5, lit(cloth, t), 4.6); q.ellipse(at[1][0], at[1][1], 2.9, 2.9, lit(cloth, t)); const c = at[2]; bar(q, [at[1][0] * 0.25 + c[0] * 0.75, at[1][1] * 0.25 + c[1] * 0.75], c, 5.4, lit(strap, t)); q.ellipse(c[0] + o, c[1], 2.8, 2.8, lit(skin, t)); if (open) { for (const [u, v] of [[6, -3], [7, 0], [6, 3]] as Pt[]) bar(q, [c[0] + o, c[1]], [c[0] + o * u, c[1] + v], 1.7, lit(skin, t)); bar(q, c, [c[0] + o * 2, c[1] - 5], 1.7, lit(skin, t)) }
    })
    const ear = (q: Pixels, x: number, y: number, o: number, k = 1) => { q.poly([[x, y - 2], [x + o * 9, y - 6], [x + o * 4, y + 2], [x, y + 3]], lit(skin, k)); q.line(x + o, y, x + o * 5, y - 3, lit(shade, k)) }
    const sprig = (q: Pixels, x: number, y: number, o: number) => { for (const [u, v] of [[-3, -2], [0, -4], [3, -2]] as Pt[]) bar(q, [x, y], [x + o * u * 1.4, y + v * 1.3], 2, leaf, 1); q.set(x, y, hex('#3f6a24')) }
    const mop: Fill = (u, v) => { const g = Math.sin(u * 0.9 + v * 0.35 + Math.sin(v * 0.8) * 1.2); return g > 0.72 ? glow : g < -0.88 ? deep : hair }
    if (side) {
      arm([[cx - 1, Y(27)], [cx - 10, Y(23)], [cx - 20, Y(27) + s]], 0.78, true, -1)
      leg([cx - 7, Y(42)], [cx + 4 - s, Y(46)], [cx - 4 - s * 5, 55 - (s < 0 ? 2 : 0)], 4, 0.74)
      before(p, q => { q.poly(curve([[cx - 13, Y(41)], [cx - 9, Y(31)], [cx - 2, Y(24)], [cx + 6, Y(25)], [cx + 6, Y(32)], [cx, Y(41)], [cx - 5, Y(46)]], 5), (u, v) => ((Math.round(u - v) + 300) % 8 < 1 ? strap : u < cx - 6 ? lit(leather, 0.8) : leather)); q.poly([[cx - 2, Y(24)], [cx + 4, Y(23)], [cx + 7, Y(27)], [cx, Y(28)]], cloth); q.line(cx - 12, Y(39), cx - 3, Y(44), dim, 2) })
      leg([cx - 7, Y(43)], [cx + 9 + s, Y(38)], [cx + 3 + s * 5, 55 - (s > 0 ? 2 : 0)], 5, 1)
      const hx = cx + 8, hy = Y(15)
      before(p, q => { q.ellipse(hx, hy, 7.4, 8, skin); q.poly([[hx + 4, hy - 3], [hx + 7, hy - 1], [hx + 10, hy + 2], [hx + 7, hy + 4], [hx + 6, hy + 8], [hx, hy + 9], [hx - 4, hy + 6]], skin); q.rect(hx + 4, hy - 3, 4, 1, deep); q.rect(hx + 5, hy - 1, 2, 3, INK); q.rect(hx + 4, hy + 5, 3, 1, hex('#a04a3a')); q.set(hx + 3, hy + 3, shade) })
      before(p, q => { q.poly([[hx + 9, hy - 6], [hx + 5, hy - 10], [hx - 2, hy - 11], [hx - 8, hy - 7], [hx - 9, hy], [hx - 7, hy + 5], [hx - 4, hy + 4], [hx - 3, hy - 2], [hx + 4, hy - 4]], mop); ear(q, hx - 2, hy + 1, -1); sprig(q, hx + 2, hy - 5, 1) })
      before(p, q => blade(q, cx + 15 + s, Y(43), 1)); arm([[cx, Y(28)], [cx + 4, Y(37)], [cx + 14 + s, Y(43)]], 1, false, 1); return
    }
    const sword = () => { before(p, q => blade(q, X(-16), Y(45) - s, -e)); arm([[X(-6), Y(27)], [X(-13), Y(35)], [X(-16), Y(45) - s]], 1, false, -e) }
    const off = () => arm([[X(6), Y(27)], [X(15), Y(24)], [X(23), Y(28) + s]], 0.92, true, e)
    if (back) { sword(); off() }
    const shins = () => { leg([X(4), Y(43)], [X(15), Y(38)], [X(10), 55 - (s < 0 ? 3 : 0)], e * 2, 0.9); leg([X(-4), Y(43)], [X(-14), Y(38)], [X(-9), 55 - (s > 0 ? 3 : 0)], -e * 2, 1) }
    if (back) shins()
    before(p, q => { q.poly([[cx - 7, Y(25)], [cx + 7, Y(25)], [cx + 6, Y(34)], [cx + 7, Y(45)], [cx, Y(47)], [cx - 7, Y(45)], [cx - 6, Y(34)]], (u, v) => ((Math.round(u * e + v) + 300) % 9 < 1 ? strap : u > cx + 3 ? lit(leather, 0.78) : leather)); q.rect(cx - 7, Y(40), 14, 2, dim); q.poly([[cx - 7, Y(24)], [cx + 7, Y(24)], [cx + 4, Y(28)], [cx, Y(30)], [cx - 4, Y(28)]], cloth) })
    if (!back) { shins(); off(); sword() }
    const hy = Y(15)
    before(p, q => { ear(q, cx - 6, hy + 1, -1); ear(q, cx + 6, hy + 1, 1, 0.88) })
    if (back) { before(p, q => { q.ellipse(cx, hy - 1, 8.4, 9, mop); q.rect(cx - 3, hy + 6, 6, 3, skin); q.poly([[X(2), hy - 9], [X(11), hy - 7], [X(8), hy]], mop) }); return }
    before(p, q => {
      q.ellipse(cx, hy, 8, 8.4, (u, v) => (u > cx + 4 || v > hy + 7 ? lit(skin, 0.86) : skin)); q.poly([[cx - 9, hy + 3], [cx - 11, hy - 3], [cx - 8, hy - 9], [cx, hy - 12], [cx + 7, hy - 9], [cx + 8.5, hy - 1], [cx + 5, hy - 5], [cx - 1, hy - 6], [cx - 5, hy - 2], [cx - 8, hy + 4]], mop); sprig(q, cx + 5, hy - 5, 1)
      for (const l of [cx - 5, cx + 2]) { q.rect(l, hy - 1, 4, 1, deep); q.rect(l, hy + 1, 3, 3, WHITE); q.rect(l + 1, hy + 1, 2, 3, hex('#3f7a34')) } q.set(cx - 5, hy + 5, shade); q.set(cx + 5, hy + 5, shade); q.rect(cx, hy + 4, 1, 1, shade); q.rect(cx - 1, hy + 6, 4, 1, hex('#a04a3a')); q.set(cx + 3, hy + 5, hex('#a04a3a'))
    })
  } },

  /** Everything Urborg ever drowned, standing up: a slow green wave with logs and stones in it that rises into a glowing glass body and a smooth pale egg of a head between curling antlers, moss hanging off all of it; one enormous hand of black roots held up, the other long, blue and dripping. */
  muldrothaTheGravetide: { w: 152, h: 129, body: 46, glow: 0.16, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = side ? 68 : back ? 74 : 78, foot = 126, s = legs(step), d = sink(step), w = step * Math.PI / 2, M = (u: number, y: number): Pt => [cx + e * u, y + d]
    const green = hex('#2f9a5c'), deep = hex('#17603f'), night = hex('#0f4236'), jade = hex('#5cc888'), foam = hex('#c8f5d0'), egg = hex('#b8e6a0'), bark = hex('#4d4234'), black = hex('#2c2620'), twig = hex('#7d6c4c'), lichen = hex('#8b9a4a'), blue = hex('#5d8088'), bone = hex('#e8e0c0')
    const bob = (i: number, n = 1.6) => Math.sin(w + i * 1.9) * n
    // Water that slides down and outward: streaks along the slope, bright at the crest.
    const wave = (pts: Pt[], x0: number, k: number) => before(p, q => {
      const c = curve(pts, 8); q.poly(c, (u, v) => { const a = Math.atan2(u - x0, v - 34), r = Math.hypot(u - x0, v - 34), g = Math.sin(a * 21 + Math.sin(r * 0.11 - w) * 1.5) + 0.6 * Math.sin(a * 47 + r * 0.05); return lit(g > 1.15 ? jade : g > -0.25 ? green : g > -1.1 ? deep : night, k) })
      c.forEach(([u, v], i) => { const n = c[i + 1]; if (n && v < foot - 2 && n[0] !== u) { q.rect(u, v, 2, 2, (a, b) => (q.solid(Math.floor(a), Math.floor(b)) ? lit((i + step * 2) % 9 < 5 ? foam : jade, k) : null)) } })
    })
    const coil = (at: Pt[], wide: number, end: number, k = 1) => before(p, q => { rope(q, at, wide, end, (_, i) => lit((i + step * 3) % 23 < 2 ? jade : green, k)); rope(q, at.map(([u, v]): Pt => [u - wide * 0.2, v - wide * 0.3]), 2.4, 1.4, (_, i) => lit((i + step * 3) % 17 < 9 ? foam : jade, k)); rope(q, at.map(([u, v]): Pt => [u + wide * 0.22, v + wide * 0.25]), 2.4, end * 0.3, lit(deep, k)) })
    const antler = (at: Pt[], k = 1) => before(p, q => { rope(q, at, 4.6, 1.2, (_, i) => lit(i % 8 < 2 ? twig : bark, k)); const c = curve(at); for (const t of [0.35, 0.55, 0.75]) { const [u, v] = c[Math.floor(c.length * t)]; thorn(q, [u, v], (u - cx) * 0.18, -5 + t * 4, 2, lit(bark, k)) } })
    const root = (k: number) => (_: number, i: number): RGB => lit(i % 13 < 2 ? twig : i % 13 < 4 ? black : bark, k)
    const great = (x: number, y: number, o: number, from: Pt[]) => {
      before(p, q => { rope(q, [...from, [x, y + 8]], 7, 9, root(1)); for (const k of [0.3, 0.6]) { const a = from[0]; thorn(q, [a[0] + (x - a[0]) * k, a[1] + (y + 8 - a[1]) * k + 3], -o * 2, 7, 3, bark) } })
      const f = s * 1.5, finger = (at: Pt[], wide: number, k: number) => before(p, q => { const c = at.map(([u, v]): Pt => [x + o * u, y + v]), [u, v] = c[c.length - 1], n = c[c.length - 2]; rope(q, c, wide, 4, root(k)); thorn(q, [u, v], (u - n[0]) * 0.55, (v - n[1]) * 0.55 + 2, 3.6, black); q.ellipse(n[0], n[1], wide * 0.5, wide * 0.42, lit(twig, k)) })
      const fingers = () => { finger([[7, 0], [17, -8], [25 + f, -4 + f]], 6, 0.85); finger([[5, -5], [12, -18], [22 + f, -15 + f]], 6.4, 0.92); finger([[0, -7], [2, -23], [13 + f, -24 + f]], 6.6, 1); finger([[-6, -5], [-10, -19], [-3 + f, -26 + f]], 6.4, 1.08) }, thumb = () => finger([[-7, 5], [-17, 1], [-17 + f, -10]], 6.4, 1.1)
      if (!back) fingers()
      before(p, q => { q.ellipse(x, y + 1, 11, 9.4, round(x, y, 11, 10, lit(bark, 1.25), bark, black)); if (back) for (const u of [-5, 0, 5]) q.line(x + u, y - 6, x + u * 0.6, y + 6, black); else { for (let i = 0; i < 5; i++) q.rect(x - 8 + i * 3.5, y + 2 + (i % 2), 2, 3, bone); q.ellipse(x, y - 2, 5, 2, black) } for (const [u, l] of [[-13, 9], [-6, 15], [3, 11], [9, 14]] as Pt[]) moss(q, x + o * u, y + 7, l, w + u, lichen) })
      if (back) fingers(); thumb()
    }
    const claw = (at: Pt[], o: number, k = 1) => before(p, q => { rope(q, at, 6, 5, (_, i) => lit(i % 10 < 3 ? bark : blue, k)); const [x, y] = at[at.length - 1]; q.ellipse(x, y, 5, 4, lit(blue, k)); for (const [u, v] of [[16, 1], [15, 6], [11, 11], [5, 13], [-2, 11]] as Pt[]) rope(q, [[x, y], [x + o * u * 0.5, y + v * 0.35 + 1], [x + o * (u + bob(u, 0.8)), y + v]], 3.2, 1, lit(u % 2 ? blue : lit(blue, 1.25), k)); thorn(q, [x - o * 2, y - 2], o * 4, -7, 3, lit(bark, k)); moss(q, x - o * 5, y + 2, 12, w, lichen) })
    const head = (x: number, y: number) => before(p, q => {
      q.poly([[x - 3, y + 7], [x + 3, y + 7], [x + 5, y + 18], [x - 5, y + 18]], green); q.ellipse(x, y, 7.6, 10.4, round(x, y, 7.6, 10.4, hex('#e9fbd0'), egg, hex('#7cbf7c'))); if (back) return
      const g = side ? x + 3 : x; for (const u of side ? [1] : [-4, 2]) { q.rect(g + u, y, 3, 1, deep); q.rect(g + u, y + 1, 3, 2, hex('#f6ffd8')) } q.rect(side ? x + 4 : x - 1, y + 6, side ? 3 : 3, 1, hex('#4d9a62'))
    })
    const spikes = (x: number, y: number, o: number, k = 1) => before(p, q => { for (const [u, v, r] of [[9, -8, 5], [13, -2, 5], [11, 5, 4], [3, -10, 4], [-4, -8, 3]]) thorn(q, [x, y], o * u, v, r, lit(bark, k)); q.ellipse(x, y, 5.4, 4.8, lit(bark, k)); q.ellipse(x - 1, y - 1.5, 2.4, 1.6, lit(twig, k)); moss(q, x + o * 4, y + 4, 12, w, lichen) })
    // A breaker at the edge of it, its lip curled over and dripping.
    const breaker = (x: number, y: number, o: number, big: number, k = 1) => before(p, q => {
      const P = (u: number, v: number): Pt => [x + o * u * big, y + v * big + bob(x, 1)], c = curve([P(-16, 20), P(-12, 4), P(-3, -6), P(8, -5), P(13, 3), P(9, 8), P(7, 3), P(2, 2), P(1, 10), P(8, 20), P(-16, 20)], 7)
      q.poly(c, (u, v) => { const r = Math.hypot(u - P(7, 5)[0], v - P(7, 5)[1]) / big; return v > foot ? null : lit(Math.sin(r * 1.15 + w) > 0.55 ? jade : r < 6 ? deep : green, k) }); c.slice(10, 34).forEach(([u, v], i) => q.rect(u - 0.5, v, 2, 2, (i + step) % 6 < 5 ? foam : WHITE)); for (const [u, v] of [[11, 10], [14, 7]] as Pt[]) q.rect(...P(u, v + (step % 2) * 2), 2, 2, foam)
    })
    const wreck = () => { before(p, q => { bar(q, [cx - 27, 115 + bob(2)], [cx - 14, 107 + bob(2)], 4, bark); q.ellipse(cx - 14, 107 + bob(2), 2, 2, twig) }); before(p, q => q.ellipse(cx + 24, 104 + bob(4), 6, 4.6, round(cx + 24, 104, 6, 5, hex('#b6c4b4'), hex('#7f9488'), hex('#50655f')))); before(p, q => { rope(q, [[cx + 4, 118], [cx + 7, 108 + bob(1)], [cx + 3, 101 + bob(1)]], 3, 1, bark); thorn(q, [cx + 7, 109 + bob(1)], 6, -4, 2, bark) }) }
    const torso = (c: Pt[], x: number) => before(p, q => { const k = curve(c, 6); q.poly(k, (u, v) => { const l = Math.hypot((u - x) / 9, (v - 50 - d) / 13); return l < 0.45 ? hex('#8dffa0') : l < 0.85 ? hex('#3fdc7c') : (u + v * 2) % 11 < 2 ? deep : green }); for (const v of [47, 53, 59]) q.line(x - 7, v + d, x + 6, v + d + (side ? 2 : 0), deep) })
    if (side) {
      wave([[cx - 8, 62], [cx - 22, 78], [cx - 38, 92 + bob(1)], [cx - 53, 106 + bob(2)], [cx - 58, foot], [cx + 30, foot], [cx + 24, 96], [cx + 8, 62]], cx, 0.78)
      claw([[cx + 4, 43 + d], [cx + 20, 56 + d], [cx + 34, 66 + d + bob(1)]], 1, 0.85)
      antler([[cx + 9, 17 + d], [cx + 20, 18 + d], [cx + 28, 10 + d], [cx + 22, 5 + d]], 0.72)
      torso([[cx - 9, 40 + d], [cx + 8, 38 + d], [cx + 13, 46 + d], [cx + 7, 58 + d], [cx + 9, 72], [cx - 12, 72], [cx - 6, 58 + d], [cx - 12, 48 + d]], cx + 2)
      head(cx + 7, 23 + d); antler([[cx + 2, 17 + d], [cx - 11, 20 + d], [cx - 22, 13 + d], [cx - 15, 5 + d], [cx - 10, 10 + d]])
      coil([[cx - 6, 60], [cx - 20, 62 + bob(1)], [cx - 25, 80], [cx - 38, 98], [cx - 46, 116]], 8, 19, 0.9)
      wave([[cx - 2, 70], [cx - 18, 88 + bob(0)], [cx - 40, 102 + bob(1)], [cx - 50, foot], [cx + 46, foot], [cx + 40, 110 + bob(2)], [cx + 24, 98], [cx + 12, 74]], cx, 0.95)
      coil([[cx + 5, 64], [cx + 13, 76 + bob(3)], [cx + 17, 92], [cx + 27, 104], [cx + 35, 117]], 7, 16)
      wave([[cx - 30, 114 + bob(1)], [cx - 10, 106 + bob(2)], [cx + 14, 112 + bob(3)], [cx + 36, 109 + bob(4)], [cx + 54, 118 + bob(5)], [cx + 58, foot], [cx - 38, foot]], cx, 1.06)
      breaker(cx - 36, 107, -1, 1); breaker(cx + 46, 112, 1, 0.75, 1.05); wreck(); spikes(cx - 4, 42 + d, -1); great(cx + 46, 38 + d - s * 2, 1, [[cx - 2, 43 + d], [cx + 16, 56 + d], [cx + 34, 56 + d]]); return
    }
    wave([[cx - 9, 62], [cx - 20, 80], [cx - 34, 94 + bob(1)], [cx - 50, 108 + bob(2)], [cx - 59, foot], [cx + 59, foot], [cx + 52, 108 + bob(3)], [cx + 32, 94 + bob(4)], [cx + 18, 78], [cx + 9, 62]], cx, 0.78)
    const arms = () => { claw([M(15, 43), M(24, 56), M(35, 68 + bob(1))], e); great(M(-49, 0)[0], 38 + d - s * 2, e, [M(-14, 43), M(-28, 54), M(-41, 53)]) }
    const horns = () => { antler([M(-5, 16), M(-16, 20), M(-28, 13), M(-22, 5), M(-16, 9)]); antler([M(5, 16), M(16, 20), M(29, 14), M(25, 5), M(18, 8)], 0.88) }
    if (back) { arms(); head(cx, 23 + d); horns() } else horns()
    torso([M(-13, 39), M(13, 39), M(15, 47), M(7, 58), [cx + e * 10, 73], [cx - e * 10, 73], M(-7, 58), M(-15, 47)], cx)
    if (!back) head(cx, 23 + d)
    coil([[cx - e * 7, 60], [cx - e * 20, 59 + bob(1)], [cx - e * 24, 78], [cx - e * 34, 97], [cx - e * 42, 116]], 8, 20, 0.95)
    wave([[cx - 7, 72], [cx - 20, 88 + bob(1)], [cx - 40, 104 + bob(2)], [cx - 48, foot], [cx + 50, foot], [cx + 42, 102 + bob(0)], [cx + 20, 90 + bob(3)], [cx + 8, 72]], cx, 0.95)
    coil([[cx + e * 6, 64], [cx + e * 14, 74 + bob(2)], [cx + e * 18, 90], [cx + e * 28, 103], [cx + e * 37, 117]], 7, 17)
    wave([[cx - 40, 113 + bob(1)], [cx - 20, 106 + bob(2)], [cx, 111 + bob(3)], [cx + 20, 107 + bob(4)], [cx + 46, 115 + bob(5)], [cx + 52, foot], [cx - 50, foot]], cx, 1.06)
    breaker(cx - e * 47, 106, -e, 1); breaker(cx + e * 51, 112, e, 0.75, 1.05); wreck(); spikes(M(-14, 0)[0], 42 + d, -e); spikes(M(14, 0)[0], 42 + d, e, 0.88); if (!back) arms()
  }, spark(p, view, step) { const cx = view === 'side' ? 68 : 76; for (let i = 0; i < 8; i++) p.set(cx + chance(i) * 80 - 40, 120 - ((chance(i + 20) * 50 + step * 12) % 50), hex(i % 2 ? '#b8ffc0' : '#6cf09a'), 200) } },

  /** A goblin in the middle of his favorite thing: all grin and ears, charging with one knee up, wound in chain from the neck to the belt, two spiked balls whirling from one great fist and two sickles from the other. */
  goblinChainwhirler: { w: 140, h: 92, body: 42, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = side ? 64 : 70, s = legs(step), d = sink(step), X = (u: number) => cx + e * u, Y = (v: number) => v + d
    const skin = hex('#7f9a40'), dim = hex('#526a30'), lime = hex('#b4c55c'), moss = hex('#3f5a30'), ochre = hex('#c9a548'), rag = hex('#54303a'), ragged = hex('#37202a'), steel = hex('#8c8a98'), iron = hex('#4f4c5c'), red = hex('#5a1420'), tooth = hex('#f4e6b0'), ember = hex('#ffb03a')
    const ball = (q: Pixels, x: number, y: number) => { for (let i = 0; i < 8; i++) { const a = (i * Math.PI) / 4 + step * 0.5; bar(q, [x, y], [x + Math.cos(a) * 9.5, y + Math.sin(a) * 9.5], 4.4, i % 2 ? steel : iron, 0.6) } q.ellipse(x, y, 5.6, 5.6, round(x, y, 5.6, 5.6, hex('#a9a7b6'), iron, hex('#2f2c3a'))) }
    const sickle = (q: Pixels, x: number, y: number, a: number, o: number) => { const c = Math.cos(a), n = Math.sin(a), P = (u: number, v: number): Pt => [x + c * u - n * v * o, y + n * u + c * v * o]; bar(q, P(-3, 0), P(4, 0), 3.6, iron); q.poly([P(1, -3), P(7, -3), P(10, 2), P(9, 9), P(4, 15), P(5.5, 8), P(4, 3), P(1, 2)], steel); q.line(...P(7, -2), ...P(9, 3), WHITE); q.line(...P(9, 3), ...P(8, 9), WHITE) }
    // Two to a fist, opposite one another, so an eighth of the way round at each step brings them full circle; the chain trails after.
    const whirl = ([x, y]: Pt, a0: number, rx: number, ry: number, o: number, hook: boolean) => { const a = a0 + o * step * Math.PI / 4, u = x + Math.cos(a) * rx, v = y + Math.sin(a) * ry, b = a - o * 0.75; before(p, q => { chain(q, [[x, y], [x + Math.cos(b) * rx * 0.55, y + Math.sin(b) * ry * 0.55], [u, v]], steel); if (hook) sickle(q, u, v, a, o); else ball(q, u, v) }) }
    const leg = (hip: Pt, knee: Pt, ankle: Pt, t: number, o: number) => before(p, q => { limb(q, [hip, knee], 9, lit(skin, t), 8); limb(q, [knee, ankle], 7.4, lit(skin, t), 5); q.ellipse(knee[0] - 1, knee[1] - 1, 2.6, 2.2, lit(ochre, t)); const l = o ? ankle[0] - 3 : ankle[0] - 5; q.rect(l, ankle[1] + 1, o ? 11 : 10, 4, lit(skin, t)); for (const u of o ? [5, 8] : [2, 5, 8]) q.rect(l + u, ankle[1] + 3, 1, 2, lit(dim, t)); q.rect(ankle[0] - 3, ankle[1] - 3, 6, 2, lit(iron, t)) })
    const arm = (at: Pt[], t: number) => before(p, q => {
      limb(q, at, 7.4, lit(skin, t), 6.4); const [a, b, c] = at, m = (k: number): Pt => [b[0] + (c[0] - b[0]) * k, b[1] + (c[1] - b[1]) * k]; bar(q, [a[0] * 0.45 + b[0] * 0.55, a[1] * 0.45 + b[1] * 0.55], [a[0] * 0.25 + b[0] * 0.75, a[1] * 0.25 + b[1] * 0.75], 8, lit(iron, t)); bar(q, m(0.2), m(0.75), 9, lit(iron, t))
      for (const k of [0.25, 0.5, 0.75]) { const [u, v] = m(k); q.ellipse(u, v - 2, 1.6, 1.6, lit(steel, t * 1.2)); q.ellipse(u, v + 2, 1.6, 1.6, lit(steel, t)); thorn(q, [u, v - 3], -1, -5, 2, lit(steel, t)) }
      q.ellipse(c[0], c[1], 6.2, 5.8, round(c[0], c[1], 6, 6, lit(lime, t), lit(ochre, t * 0.92), lit(dim, t))); for (const k of [-3, 0, 3]) q.rect(c[0] + k, c[1] - 1, 1, 4, lit(dim, t))
    })
    const ear = (q: Pixels, x: number, y: number, o: number, t: number) => { const f = s * 1.2; q.poly([[x, y - 5], [x + o * 8, y - 11 + f], [x + o * 19, y - 15 + f], [x + o * 13, y - 4 + f], [x + o * 7, y + 3], [x, y + 4]], lit(skin, t)); if (!back) q.poly([[x + o * 3, y - 3], [x + o * 15, y - 11 + f], [x + o * 10, y - 3 + f], [x + o * 4, y + 1]], hex('#b0784a')); q.rect(x + o * 11 - 1, y - 4 + f, 3, 4, hex('#d8b04a')); q.set(x + o * 11, y - 3 + f, INK) }
    const crest = (q: Pixels, x: number, y: number, r: number) => { for (let i = 0; i < 7; i++) q.ellipse(x - r + (i * r) / 3, y - 2 - Math.sin((i / 6) * Math.PI) * 5, 3, 3.4, i % 2 ? moss : dim) }
    const vest = (q: Pixels, l: number, r: number, y0: number, y1: number) => {
      q.poly([[l + 2, y0], [r - 2, y0], [r, y0 + 8], [r - 1, y1], [l + 1, y1], [l, y0 + 8]], (u, v) => (u > r - 5 ? ragged : (Math.round(u + v * 0.5) + 200) % 7 < 1 ? ragged : rag))
      const m = (l + r) / 2, j = s * 1.3; q.poly([[l, y1 - 1], [r, y1 - 1], [r + 2, y1 + 8 + j], [r - 4, y1 + 5], [m + 3, y1 + 11 - j], [m, y1 + 6], [m - 5, y1 + 12 + j], [l + 3, y1 + 6], [l - 3, y1 + 9 - j]], (u, v) => ((Math.round(u) + 200) % 5 < 1 || v > y1 + 7 ? ragged : rag))
      chain(q, [[l + 1, y0 + 3], [m, y0 + 9], [r - 1, y0 + 2]], steel); chain(q, [[l + 1, y0 + 9], [m, y0 + 14], [r - 1, y0 + 9]], iron); chain(q, [[r - 2, y0 + 4], [m + 1, y0 + 13], [l + 2, y1 - 2]], steel); chain(q, [[l, y1], [m - 3, y1 + 4], [m + 3, y1 + 1], [r, y1 + 3]], steel)
    }
    if (side) {
      const near: Pt = [cx + 24, Y(48) - s], far: Pt = [cx - 20, Y(44) + s]
      whirl(far, -2.3, 24, 22, 1, true); whirl(far, 0.9, 20, 20, 1, true); arm([[cx - 4, Y(48)], [cx - 13, Y(51)], far], 0.74)
      leg([cx - 2, Y(68)], [cx - 6 - s * 4, 76], [cx - 15 - s * 3, 82 - (s < 0 ? 2 : 0)], 0.74, 1); leg([cx + 1, Y(68)], [cx + 13 + s * 2, 70 + (s < 0 ? 3 : 0)], [cx + 9 + s * 5, 84 - (s > 0 ? 3 : 0)], 1, 1)
      before(p, q => vest(q, cx - 9, cx + 9, Y(44), Y(66))); whirl(near, 2.4, 20, 22, 1, false); whirl(near, -0.9, 27, 24, 1, false)
      const hx = cx + 9, hy = Y(32)
      before(p, q => {
        crest(q, hx - 2, hy - 8, 8); q.ellipse(hx, hy, 12, 11.4, round(hx, hy, 12, 11.4, lime, skin, dim)); q.poly([[hx + 6, hy - 5], [hx + 11, hy - 4], [hx + 15, hy - 1], [hx + 15, hy + 3], [hx + 12, hy + 4], [hx + 9, hy + 2]], ochre); q.rect(hx + 12, hy + 2, 2, 1, dim); q.poly([[hx + 2, hy + 3], [hx + 14, hy + 4], [hx + 15, hy + 9], [hx + 10, hy + 15], [hx + 1, hy + 13], [hx - 5, hy + 6]], skin)
        q.poly([[hx - 4, hy + 2], [hx + 2, hy + 4], [hx + 14, hy + 5], [hx + 11, hy + 11], [hx + 4, hy + 11]], red); for (const u of [0, 4, 8, 11]) { q.poly([[hx + u - 1, hy + 4], [hx + u + 2, hy + 4], [hx + u + 0.5, hy + 8]], tooth); if (u < 10) q.poly([[hx + u + 2, hy + 11.5], [hx + u + 4, hy + 11.5], [hx + u + 3, hy + 8]], tooth) }
        q.poly([[hx + 3, hy - 6], [hx + 11, hy - 2], [hx + 4, hy - 1]], dim); q.rect(hx + 6, hy - 3, 4, 3, ember); q.rect(hx + 8, hy - 3, 2, 2, INK)
      }); before(p, q => ear(q, hx - 5, hy + 1, -1, 1)); arm([[cx + 1, Y(49)], [cx + 11, Y(56)], near], 1); return
    }
    const A: Pt = [X(-28), Y(42) - s], B: Pt = [X(28), Y(54) + s]
    const chains = () => { whirl(A, back ? -0.9 : -2.2, 26, 25, e, false); whirl(A, back ? 2.2 : 0.95, 22, 23, e, false); whirl(B, back ? -2.3 : -0.85, 26, 24, -e, true); whirl(B, back ? 0.8 : 2.3, 24, 22, -e, true) }
    const arms = () => { arm([[X(-8), Y(49)], [X(-18), Y(49)], A], back ? 0.9 : 1); arm([[X(8), Y(49)], [X(18), Y(54)], B], back ? 1 : 0.9) }
    chains(); if (back) arms()
    // One knee up and the other foot far behind; the next stride changes them over.
    const k = s < 0 ? 1 : -1, high = s ? 6 : 3
    leg([X(-k * 5), Y(68)], [X(-k * 8), 77], [X(-k * 9), 84], back ? 1 : 0.84, 0); leg([X(k * 5), Y(68)], [X(k * 10), 73 - high * 0.5], [X(k * 8), 84 - high], back ? 0.84 : 1, 0)
    before(p, q => vest(q, cx - 11, cx + 11, Y(44), Y(66))); if (!back) arms()
    const hy = Y(31)
    before(p, q => { ear(q, cx - 10, hy, -1, 1); ear(q, cx + 10, hy, 1, 0.85) })
    before(p, q => {
      crest(q, cx, hy - 8, 9); q.poly(curve([[cx - 13, hy - 2], [cx - 9, hy - 10], [cx, hy - 12], [cx + 9, hy - 10], [cx + 13, hy - 2], [cx + 11, hy + 8], [cx + 5, hy + 15], [cx - 5, hy + 15], [cx - 11, hy + 8], [cx - 13, hy - 2]], 5), round(cx, hy, 13, 13, lime, skin, dim)); if (back) { for (let i = 0; i < 6; i++) q.ellipse(cx, hy - 9 + i * 3.4, 6 - i * 0.8, 2.6, i % 2 ? dim : moss); for (const u of [-9, 7]) q.rect(cx + u, hy - 1, 2, 1, dim); q.line(cx - 7, hy + 10, cx + 6, hy + 10, dim); chain(q, [[cx - 9, hy + 13], [cx, hy + 15], [cx + 9, hy + 13]], steel); return }
      q.poly(curve([[cx - 10, hy + 1], [cx - 5, hy + 4], [cx, hy + 5], [cx + 5, hy + 4], [cx + 10, hy + 1], [cx + 7, hy + 10], [cx, hy + 13], [cx - 7, hy + 10], [cx - 10, hy + 1]], 4), red)
      for (const [u, v] of [[-7, 3], [-4, 4.5], [-1, 5], [2, 5], [5, 4], [8, 3]]) q.poly([[cx + u - 2, hy + v - 1], [cx + u + 1, hy + v - 1], [cx + u - 0.5, hy + v + 3.5]], tooth); for (const u of [-5, -2, 1, 4]) q.poly([[cx + u - 1, hy + 12], [cx + u + 2, hy + 12], [cx + u + 0.5, hy + 8.5]], tooth)
      for (const u of [-1, 1]) { q.poly([[cx + u * 2, hy - 2], [cx + u * 10, hy - 6], [cx + u * 10, hy - 3], [cx + u * 3, hy]], moss); const l = u < 0 ? cx - 7 : cx + 4; q.rect(l, hy - 3, 4, 3, ember); q.rect(u < 0 ? l + 2 : l, hy - 3, 2, 2, INK) }
      q.ellipse(cx, hy + 1, 4, 3, ochre); q.set(cx - 2, hy + 2, INK); q.set(cx + 1, hy + 2, INK)
    })
  } },

  /** The fungus that lives in the Weatherlight's hold: a violet rosette of a cap as wide as a table, a pale beard of gills where a face would be, tiers of bracket mushroom down the chest, shaggy sea-green shoulders, a long violet hand on a round belly, a crook with a ribbon, fat bare feet, and the children toddling along. */
  slimefootTheStowaway: { w: 112, h: 104, body: 50, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = side ? 54 : 58, foot = 101, s = legs(step), d = sink(step), X = (u: number) => cx + e * u, Y = (v: number) => v + d, M = (u: number, v: number): Pt => [X(u), Y(v)]
    const violet = hex('#7a3fb0'), plum = hex('#4c2478'), lilac = hex('#b47fe0'), flesh = hex('#d6c8a6'), pale = hex('#f0e6c8'), tan = hex('#9c8662'), brown = hex('#6e5840'), dark = hex('#463626'), gill = hex('#f6eebc'), teal = hex('#2f7f86'), sea = hex('#58b09c'), ink = hex('#1f4a62'), heart = hex('#8d9068'), wood = hex('#5a3a34'), pink = hex('#c85aa8')
    const skin = (x: number, y: number, rx: number, ry: number, k = 1): Fill => (u, v) => { const t = ((u - x) / rx) * 0.5 + ((v - y) / ry) * 0.7; return lit((u * 7 + v * 13 + 900) % 37 < 2 ? tan : t < -0.35 ? pale : t > 0.45 ? lit(flesh, 0.76) : flesh, k) }
    const frill = (q: Pixels, x: number, y: number, rx: number, ry: number, n: number, f: RGB, rim: RGB, turn: number) => { for (let i = 0; i < n; i++) { const a = ((i + turn) / n) * Math.PI * 2; q.ellipse(x + Math.cos(a) * rx * 0.84, y + Math.sin(a) * ry * 0.84, rx * 0.3 + 1, ry * 0.3 + 1.4, rim) } for (let i = 0; i < n; i++) { const a = ((i + turn) / n) * Math.PI * 2; q.ellipse(x + Math.cos(a) * rx * 0.8, y + Math.sin(a) * ry * 0.8 + 0.6, rx * 0.28 + 0.4, ry * 0.28 + 0.8, f) } q.ellipse(x, y, rx * 0.86, ry * 0.86, f) }
    const cap = (x: number, y: number) => before(p, q => { q.ellipse(x, y + 4, 27, 9, plum); frill(q, x, y + 1, 31, 13, 11, violet, lilac, 0); frill(q, x, y - 1, 23, 9.6, 9, lit(violet, 0.84), lilac, 0.5); frill(q, x, y - 2.5, 15.5, 6.6, 8, hex('#6a5a7c'), hex('#a99ab0'), 0.2); frill(q, x, y - 3.5, 9, 4, 6, heart, hex('#c2c498'), 0.6); q.ellipse(x, y - 4, 2.6, 1.6, dark) })
    const shag = (x: number, y: number, o: number, k = 1) => before(p, q => { for (let r = 0; r < 5; r++) for (let i = 0; i < 7; i++) { const g = [0.6, 0.95, 1, 0.85, 0.5][r], u = x + ((i - 3) * 3.4 + (r % 2) * 1.2) * g + o * r * 0.8, v = y - 10 + r * 4.6 + Math.abs(i - 3) * 0.9; bar(q, [u, v], [u + o * 2.4 + Math.sin(step * 1.57 + i) * 0.7, v + 7.5], 4, lit([teal, sea, ink, teal][(i + r * 2) % 4], k), 1) } for (const [u, v] of [[-5, -13], [0, -15], [5, -11]] as Pt[]) { rope(q, [[x + u * 0.6, y - 5], [x + u * 0.8, y - 9], [x + u + o * 2, y + v]], 2.4, 1.6, lit(sea, k)); q.set(x + u + o * 2, y + v, gill) } })
    const stump = (x: number, x1: number, lift: number, k: number) => before(p, q => { const f = foot - lift; q.poly(curve([[x - 7, Y(74)], [x + 7, Y(74)], [x1 + 8, f - 9], [x1 + 8, f - 1], [x1 - 7, f - 1], [x1 - 8, f - 9]], 5), skin(x1, f - 12, 9, 16, k)); for (const [u, v] of [[-5, -13], [2, -16], [4, -8]] as Pt[]) q.ellipse(x1 + u, f + v, 2, 1.3, lit(brown, k)); const l = side ? x1 - 4 : x1 - 9; for (let i = 0; i < 4; i++) q.ellipse(l + 2 + i * 4.4, f - 2, 2.8, 2.6, lit(i % 2 ? flesh : pale, k)) })
    const crook = (x: number, lean: number) => before(p, q => {
      bar(q, [x - lean * 0.5, foot - 1], [x + lean * 0.5, 30], 3.4, (_, v) => (v % 9 < 2 ? lit(wood, 1.35) : wood)); const t = x + lean * 0.5; rope(q, [[t, 32], [t - e * 2, 18], [t + e * 1, 7], [t + e * 9, 5], [t + e * 12, 12], [t + e * 6, 15]], 6, 3, (_, i) => (i % 9 < 2 ? lilac : i % 5 < 2 ? plum : violet))
      q.poly([[t - 5, 28], [t + 5, 26], [t + 6, 32], [t - 4, 35]], lilac); q.poly([[t + e * 1, 30], [t + e * 8, 36 + s], [t + e * 7, 44 + s], [t + e * 1, 38]], violet); for (const v of [54, 58, 62]) q.rect(t - 2, v, 4, 1, pale)
    })
    const fist = (x: number, y: number, k = 1) => before(p, q => { q.ellipse(x, y, 5.6, 5, lit(flesh, k)); for (const v of [-3, 0, 3]) q.rect(x - 4, y + v, 8, 2, lit(v ? violet : lilac, k)) })
    const grasp = (at: Pt[], tips: Pt[], k = 1) => before(p, q => { rope(q, at, 9, 7, lit(flesh, k)); const [x, y] = at[at.length - 1]; q.ellipse(x, y, 5, 4.4, lit(violet, k)); tips.forEach((t, i) => rope(q, [[x, y], [(x + t[0]) / 2, (y + t[1]) / 2 - 2], t], 4, 1.4, lit(i % 2 ? lilac : pink, k))) })
    const shelves = (x: number, y: number, half: number, rows: number, o = 0) => before(p, q => { for (let r = rows - 1; r >= 0; r--) { const w = half * (1 - Math.abs(r - 1) * 0.1), v = y + r * 5; const m = r % 2 ? [-1.5, -0.5, 0.5, 1.5] : [-1, 1, 0]; for (const i of m) { const u = x + i * w * (r % 2 ? 0.5 : 0.66) + o * r, z = w * (r % 2 ? 0.31 : 0.42), y1 = v + (i ? 0 : 1); q.ellipse(u, y1 + 2.5, z, 4.4, dark); q.ellipse(u, y1 + 1.2, z, 3.9, hex('#d6bf90')); q.ellipse(u, y1 + 0.2, z * 0.84, 3, i < 0 ? tan : brown); q.ellipse(u, y1 - 0.4, z * 0.5, 1.4, lit(tan, 1.15)) } } })
    const beard = (x: number, y: number, half: number, lean = 0) => before(p, q => { for (let i = -half; i <= half; i += 1.5) { const long = 21 - (Math.abs(i) / half) * 9 + (Math.round(i * 2 + 40) % 3); q.line(x + i, y, x + i * 0.9 + lean + Math.sin(step * 1.57 + i) * 0.8, y + long, Math.round(i * 2 + 40) % 4 < 2 ? gill : hex('#cfc07e'), 2) } })
    // A child: a stack of little caps on two feet, with eyes.
    const child = (x: number, hop: number, f: RGB, o: number) => before(p, q => { const y = foot - hop; q.rect(x - 3, y - 2, 2, 2, pale); q.rect(x + 1, y - 2, 2, 2, pale); q.ellipse(x, y - 5, 4, 3.8, flesh); q.ellipse(x, y - 9, 6, 3, lit(f, 0.75)); q.ellipse(x, y - 10.5, 5, 2.6, f); q.ellipse(x, y - 13, 3, 2, lit(f, 1.3)); if (!back) for (const u of side ? [o * 2] : [-2, 1]) q.rect(x + u, y - 6, 1, 2, INK) })
    const hops = [0, 2, 0, 1]
    if (side) {
      child(cx - 27, hops[step % 4], pink, 1); stump(cx - 2, cx - 3 - s * 5, s < 0 ? 2 : 0, 0.76)
      shag(cx + 4, Y(43), 1, 0.7); stump(cx + 1, cx + 3 + s * 5, s > 0 ? 2 : 0, 1); before(p, q => q.ellipse(cx - 1, Y(58), 19, 26, skin(cx - 1, Y(60), 19, 24))); shelves(cx + 13, Y(52), 9, 4, 0.6)
      grasp([[cx + 8, Y(62)], [cx + 15, Y(67)], [cx + 19, Y(71)]], [[cx + 29, Y(68)], [cx + 30, Y(73)], [cx + 27, Y(78)]], 0.9)
      before(p, q => { for (const [u, v] of [[-16, 54], [-18, 62], [-15, 70]] as Pt[]) { q.ellipse(cx + u, Y(v), 5, 3, brown); q.ellipse(cx + u, Y(v) - 1, 4.4, 2, tan) } })
      beard(cx + 13, Y(26), 8, 2); cap(cx + 2, Y(18)); crook(cx + 33 + s, 2); before(p, q => rope(q, [[cx - 2, Y(50)], [cx + 8, Y(60)], [cx + 30 + s, Y(54)]], 10, 7, (_, i) => (i % 11 < 2 ? tan : flesh))); shag(cx - 3, Y(43), -1); fist(cx + 33 + s, Y(54)); child(cx + 24, hops[(step + 2) % 4], sea, 1); return
    }
    const staff = () => { crook(X(-41) + s * 0.5, -e * 2); before(p, q => rope(q, [M(-20, 48), M(-32, 58), M(-39, 56)], 10, 7, (_, i) => (i % 11 < 2 ? tan : flesh))); if (!back) shag(X(-25), Y(42), -e); fist(X(-41), Y(55)) }
    const other = () => { if (!back) grasp([M(23, 50), M(28, 62), M(14, 68)], [M(-10, 66 + s), M(-9, 71 + s), M(-5, 76), M(4, 77)]); else before(p, q => rope(q, [M(23, 50), M(28, 60), M(22, 68)], 9, 7, flesh)); if (!back) shag(X(25), Y(42), e, 0.88) }
    if (back) { child(X(-27), hops[step % 4], pink, 1); child(X(31), hops[(step + 2) % 4], sea, 1); staff(); other() }
    stump(X(-10), X(-11), s > 0 ? 3 : 0, back ? 0.9 : 1); stump(X(10), X(11), s < 0 ? 3 : 0, back ? 1 : 0.9)
    before(p, q => q.poly(curve([[cx - 15, Y(28)], [cx + 15, Y(28)], [cx + 23, Y(54)], [cx + 22, Y(74)], [cx + 12, Y(84)], [cx - 12, Y(84)], [cx - 22, Y(74)], [cx - 23, Y(54)], [cx - 15, Y(28)]], 5), skin(cx, Y(60), 24, 26)))
    if (back) { shelves(cx, Y(34), 14, 3); shelves(cx - 3, Y(52), 12, 2); shelves(cx + 4, Y(66), 9, 2); shag(X(-25), Y(42), -e, 0.9); shag(X(25), Y(42), e) } else { shelves(cx, Y(50), 17, 4); beard(cx, Y(25), 13); other(); staff() }
    cap(cx, Y(17)); if (!back) { child(X(-27), hops[step % 4], pink, 1); child(X(31), hops[(step + 2) % 4], sea, 1) }
  }, spark(p, view, step) { const cx = view === 'side' ? 54 : 58; for (let i = 0; i < 8; i++) p.set(cx + chance(i + 3) * 84 - 42, 88 - ((chance(i + 50) * 70 + step * 9) % 72), hex(i % 2 ? '#d8b4ff' : '#f6eebc'), 200) } },
} satisfies Record<string, Beast>
