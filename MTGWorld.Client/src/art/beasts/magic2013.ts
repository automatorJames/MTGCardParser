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
/** A wing of quills: each from somewhere along the arm to its own tip, the first from the wrist and the last from the shoulder, a darker spine between each and the next. */
const quills = (q: Pixels, arm: Pt[], tips: Pt[], wide: number, f: (t: number, i: number) => RGB, far = 1, m = tips.length * 2 - 1) => {
  const a = curve(arm).reverse(), c = curve(tips, 8)
  for (let i = 0; i < m; i++) {
    const g = i / (m - 1), [x0, y0] = a[Math.round(g * (a.length - 1))], [x1, y1] = c[Math.round(g * (c.length - 1))], k = (i % 2 ? 0.88 : 1) * far, x2 = x0 + (x1 - x0) * k, y2 = y0 + (y1 - y0) * k, l = Math.hypot(x2 - x0, y2 - y0) || 1, nx = -(y2 - y0) / l, ny = (x2 - x0) / l
    for (let j = 0; j <= l; j += 0.5) { const t = j / l, r = (wide / 2) * (t < 0.72 ? 0.75 + t * 0.35 : Math.max(0.12, (1 - t) / 0.28)); for (let v = -r; v <= r; v += 0.5) q.set(x0 + ((x2 - x0) * j) / l + nx * v, y0 + ((y2 - y0) * j) / l + ny * v, v > r - 0.9 ? lit(f(t, i), 0.58) : f(t, i)) }
  }
}
/** Three tones on something round, lit from above and the left, in the colors given. */
const round = (x: number, y: number, rx: number, ry: number, hi: RGB, f: RGB, lo: RGB) => (u: number, v: number): RGB => { const k = ((u - x) / rx) * 0.5 + ((v - y) / ry) * 0.8; return k < -0.4 ? hi : k > 0.42 ? lo : f }
/** The same number for the same question, as good as chance. */
const chance = (i: number) => { const v = Math.sin(i * 127.1 + 3.7) * 43758.5453; return v - Math.floor(v) }
/** A whole wing of feathers: long quills, two rows of shorter ones over them, and the round edge the arm makes. */
const wing = (p: Pixels, arm: Pt[], tips: Pt[], f: (t: number, i: number) => RGB, cover: RGB, edge: RGB, wide = 7) => before(p, q => {
  quills(q, arm, tips, wide, f, 1, 12); quills(q, arm, tips, wide * 0.9, t => mix(cover, f(0.5, 0), t * 0.5), 0.6, 11); quills(q, arm, tips, wide * 0.8, (_, i) => (i % 2 ? edge : lit(edge, 0.93)), 0.34, 10); rope(q, arm, 6, 4.5, edge)
})
/** A thorn, or anything that runs to a point: dark below, light above. */
const thorn = (q: Pixels, [x, y]: Pt, dx: number, dy: number, wide: number, f: RGB) => { bar(q, [x, y], [x + dx, y + dy], wide, f, 0.5); q.line(x, y - wide * 0.3, x + dx * 0.75, y + dy * 0.75 - wide * 0.2, lit(f, 1.35)) }

/** Magic 2013. */
export const MAGIC2013 = {
  /** The angel all in silver and white, a hand at her brow to see far over the burning city: platinum hair blown to one side, pale wings raised, a gown open in front whose two tails reach to the ground, and a tall white halberd with a star, a spike and a great hooked crescent at its head. */
  sublimeArchangel: { w: 120, h: 102, body: 43, flies: true, glow: 0.14, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, M = (u: number, y: number): Pt => [60 + e * u, y], a = (step * Math.PI) / 2, up = [-2, 1, -1, -5][step % 4], w = [0, 1.5, 0, -1.5][step % 4], s = legs(step)
    const white = hex('#fbf8f0'), silk = hex('#d9d6da'), fold = hex('#a49fac'), lining = hex('#6d6570'), steel = hex('#b4b2bd'), skin = hex('#f6d3b6'), shade = hex('#d09a7a'), hair = hex('#f9eecb'), dusk = hex('#cdb58a'), ivory = hex('#fff9e6'), bone = hex('#c8b68f'), gold = hex('#d9a050')
    const plume = (k: number) => (t: number, i: number): RGB => lit(t < 0.5 ? hex('#ece2cb') : t < 0.85 ? hex('#dccdae') : hex('#b9a37e'), k * (i % 2 ? 1 : 0.93))
    const wings = () => {
      wing(p, [M(5, 42), M(18, 26 - up), M(30, 10 - up)], [M(44, 6 - up), M(53, 20 - up), M(52, 37 - up), M(41, 53 - up * 0.5), M(14, 58)], plume(0.95), hex('#e6dcc5'), hex('#f2e9d5'))
      wing(p, [M(-5, 42), M(-18, 26 - up), M(-32, 10 - up)], [M(-48, 6 - up), M(-56, 20 - up), M(-55, 38 - up), M(-43, 54 - up * 0.5), M(-14, 58)], plume(1), hex('#efe6d2'), hex('#fbf4e4'))
    }
    // The halberd: a star on a pole, a spike one way, the crescent the other (o).
    const halberd = (top: Pt, foot: Pt, o: number) => before(p, q => {
      const [x, y] = top
      bar(q, top, foot, 3.2, ivory, 2.4); q.line(x + 1, y + 4, foot[0] + 1, foot[1], bone)
      const out = curve([[x, y - 1], [x + o * 10, y + 1], [x + o * 18, y + 8], [x + o * 20, y + 19], [x + o * 15, y + 32]], 8), inn = curve([[x + o * 15, y + 32], [x + o * 14, y + 21], [x + o * 10, y + 12], [x, y + 5]], 8)
      q.poly([...out, ...inn], ivory); inn.forEach(([u, v]) => q.rect(u, v - 1, 2, 2, gold)); out.slice(0, 26).forEach(([u, v]) => q.rect(u - (o > 0 ? 1 : 0), v, 1, 1, WHITE))
      rope(q, [[x, y + 1], [x - o * 8, y + 1], [x - o * 16, y + 4]], 4.5, 0.8, ivory); q.poly([[x - 3, y + 2], [x, y - 10], [x + 3, y + 2]], ivory); q.rect(x - 2, y + 8, 4, 2, gold)
      const m = [0.36, 0.5]; for (const t of m) q.rect(x + (foot[0] - x) * t - 2, y + (foot[1] - y) * t, 5, 2, bone)
    })
    const arm = (at: Pt[], k = 1) => before(p, q => { limb(q, at, 5.4, (x, y) => lit(round(at[1][0], at[1][1], 8, 8, hex('#ffe9d2'), skin, shade)(x, y), k), 4) })
    const fist = (x: number, y: number) => before(p, q => { q.ellipse(x, y, 3.2, 3, skin); q.rect(x - 2, y, 5, 1, shade) })
    const leg = (at: Pt[], k = 1) => before(p, q => { limb(q, at, 7, (x, y) => lit(round(at[1][0], at[1][1], 5, 22, hex('#e9e8ee'), steel, hex('#7f7b8a'))(x, y), k), 3.6); const [x, y] = at[2]; q.poly([[x - 2, y - 2], [x + 2, y - 2], [x + 3 + (side ? 2 : 0), y + 5], [x - 1, y + 5]], lit(hex('#e8d6c6'), k)) })
    const satin = (x0: number, n: number): Fill => (x, y) => { const k = Math.sin(Math.atan2(x - x0, Math.max(3, y - 46)) * n * 30 + w * 0.3); return k > 0.1 ? white : k < -0.86 ? fold : silk }
    const tail = (pts: Pt[], f: Fill) => before(p, q => q.poly(curve(pts, 6), f))
    const locks = (at: Pt[][]) => before(p, q => at.forEach((c, i) => { const way = c.map(([x, y], j): Pt => [x, y + Math.sin(a + i * 1.3 + j) * j * 0.7]); rope(q, way.map(([x, y]): Pt => [x, y + 1.5]), 5.5, 1, dusk); rope(q, way, 4.4, 0.8, i % 2 ? hair : hex('#fffbe8')) }))
    const look = (q: Pixels, x: number, y: number) => {
      if (side) { q.ellipse(x, y, 7, 8, skin); q.poly([[x + 4, y - 2], [x + 9, y + 2], [x + 7, y + 3], [x + 7, y + 6], [x + 3, y + 9], [x - 3, y + 7]], skin); q.rect(x + 2, y - 1, 4, 1, hex('#8a6a50')); q.rect(x + 3, y, 2, 2, hex('#4a4f66')); q.rect(x + 5, y + 5, 3, 1, hex('#c8614e')); return }
      q.ellipse(x, y, 7.5, 8, skin); q.poly([[x - 6, y + 3], [x + 6, y + 3], [x + 1.5, y + 10], [x - 1.5, y + 10]], skin); q.poly([[x + 5, y - 3], [x + 8, y - 1], [x + 6, y + 4], [x + 3, y + 8]], shade)
      for (const l of [x - 6, x + 2]) { q.rect(l, y, 4, 1, hex('#8a6a50')); q.rect(l, y + 1, 4, 2, WHITE); q.rect(l + 1, y + 1, 2, 2, hex('#4a4f66')) } q.rect(x - 1, y + 4, 1, 1, shade); q.rect(x - 2, y + 6, 4, 1, hex('#c8614e')); q.rect(x - 1, y + 7, 2, 1, hex('#dd8a74'))
    }
    if (side) {
      wing(p, [[56, 42], [48, 24 - up], [40, 10 - up]], [[29, 6 - up], [20, 18 - up], [20, 34 - up], [29, 48], [48, 56]], plume(0.72), hex('#a99d86'), hex('#bdb199'))
      tail([[60, 58], [40, 74], [18, 92 + w], [5, 96 - w], [22, 99], [42, 95], [62, 84]], (x, y) => lit((satin(60, 0.3) as (x: number, y: number) => RGB)(x, y), 0.66))
      arm([[65, 46], [78, 41], [72, 24]], 0.84)
      leg([[62, 60], [66 - s * 2, 76], [58 - s * 3, 93]], 0.72); leg([[60, 60], [68 + s * 2, 75], [64 + s * 3, 94]])
      tail([[54, 56], [66, 57], [62, 68], [50, 82], [36, 95 + w], [14, 99 - w], [34, 84], [46, 70]], satin(60, 0.42))
      before(p, q => { q.poly([[55, 41], [66, 41], [69, 47], [66, 53], [67, 60], [54, 60], [56, 53], [53, 47]], round(61, 50, 8, 11, WHITE, white, silk)); q.line(56, 57, 66, 59, gold) })
      wing(p, [[58, 43], [44, 24 - up], [32, 9 - up]], [[17, 6 - up], [7, 20 - up], [8, 38 - up], [20, 54 - up * 0.5], [50, 59]], plume(1), hex('#efe6d2'), hex('#fbf4e4'))
      const hy = 27 + w * 0.3
      locks([[[62, 33], [50, 37], [38, 35], [28, 41]], [[61, 30], [48, 32], [36, 29], [22, 33]], [[61, 26], [48, 26], [34, 22], [18, 25]], [[62, 22], [50, 19], [38, 16], [25, 17]]])
      before(p, q => { q.rect(61, 34, 6, 8, skin); look(q, 67, hy); q.ellipse(64, hy - 4, 8.5, 6, hair); q.poly([[56, hy - 4], [66, hy - 4], [64, hy + 7], [57, hy + 9]], hair); q.line(58, hy - 6, 68, hy - 8, WHITE); q.line(63, hy - 1, 62, hy + 7, dusk) })
      before(p, q => { q.poly([[69, hy - 6], [80, hy - 7], [80, hy - 5], [70, hy - 3]], skin); q.rect(70, hy - 4, 7, 1, shade) })
      before(p, q => q.poly([[55, 44], [50, 34], [60, 38], [68, 43], [62, 46]], white))
      halberd([85, 12], [75 + w * 0.4, 99], 1); arm([[61, 46], [69, 56], [80, 50]]); fist(81, 49); return
    }
    if (!back) wings()
    const x = 60, hy = 27 + w * 0.3, staff = () => halberd(M(-27, 13), M(-17 - w * 0.4, 99), -e), saber = () => { arm([M(-8, 46), M(-16, 54), M(-23, 45)]); fist(M(-23, 44)[0], 44) }, brow = (k: number) => arm([M(8, 45), M(20, 40), M(11, 25)], k)
    if (back) { staff(); saber(); brow(0.9) }
    before(p, q => q.poly([[x - 8, 58], [x + 8, 58], [x + 20, 84], [x + 15, 94 + w], [x, 90], [x - 16, 94 - w], [x - 20, 84]], (u, v) => (Math.sin(u * 0.7 + v * 0.06) > 0.3 ? lining : hex('#544c58'))))
    if (!back) { leg([M(-3, 62), M(-4 - s, 77), M(-8 - s * 2, 92 - (s > 0 ? 2 : 0))], 0.8); leg([M(3, 62), M(7 + s, 76), M(3 + s * 2, 94 - (s < 0 ? 2 : 0))]) }
    tail([M(9, 57), M(18, 68), M(23, 82), M(37, 98 + w), M(25, 95), M(15, 84), M(6, 70), M(-2, 61)], satin(x, 0.5))
    tail([M(-9, 57), M(-18, 70), M(-27, 84), M(-42, 98 - w), M(-27, 97), M(-13, 86), M(-3, 72), M(5, 60)], satin(x, 0.5))
    if (back) tail([[x - 9, 57], [x + 9, 57], [x + 14, 78], [x + 8, 95 + w], [x, 90], [x - 8, 95 - w], [x - 14, 78]], satin(x, 0.62))
    before(p, q => { q.poly([[x - 9, 41], [x + 9, 41], [x + 9, 47], [x + 6, 53], [x + 9, 61], [x, 65], [x - 9, 61], [x - 6, 53], [x - 9, 47]], round(x, 51, 9, 12, WHITE, white, silk)); if (back) { q.rect(x - 1, 43, 1, 18, fold); return } q.poly([[x - 3, 40], [x + 3, 40], [x, 47]], skin); q.line(x - 4, 41, x, 48, gold); q.line(x + 4, 41, x, 48, gold); q.line(x - 6, 54, x - 2, 62, silk); q.line(x - 7, 57, x, 61, fold); q.line(x + 7, 57, x, 61, fold) })
    const mane: Pt[][] = [[M(-3, 33), M(-12, 37), M(-22, 35), M(-31, 41)], [M(-4, 30), M(-15, 31), M(-26, 28), M(-38, 32)], [M(-4, 26), M(-15, 25), M(-27, 21), M(-41, 23)], [M(-3, 22), M(-13, 18), M(-24, 15), M(-36, 16)]]
    const collar = () => before(p, q => { for (const u of [-1, 1]) q.poly([M(u * 3, 44), M(u * 9, 46), M(u * 17, 35), M(u * 8, 39)], u < 0 ? white : silk) })
    if (back) { wings(); collar(); before(p, q => { q.ellipse(x, hy, 8.5, 9, hair); q.poly([[x - 8, hy], [x + 8, hy], [x + 5, 44], [x - 5, 44]], hair); for (const u of [-4, 0, 4]) q.line(x + u, hy - 6, x + u * 0.7, 42, u ? dusk : WHITE) }); locks(mane); return }
    locks(mane); collar()
    before(p, q => { q.rect(x - 3, 34, 6, 7, skin); look(q, x, hy); q.ellipse(x, hy - 6, 8.5, 4.6, hair); q.poly([[x - 9, hy - 6], [x - 2, hy - 6], [x - 7, hy + 1], [x - 7, hy + 9], [x - 11, hy + 4]], hair); q.poly([[x + 2, hy - 7], [x + 9, hy - 6], [x + 9.5, hy + 6], [x + 6.5, hy]], dusk); q.line(x - 5, hy - 9, x + 3, hy - 9, WHITE) })
    brow(1); before(p, q => { q.poly([[x + 12, hy - 4], [x + 10, hy], [x - 2, hy - 2], [x - 2, hy - 4]], skin); q.rect(x - 1, hy - 2, 9, 1, shade) })
    staff(); saber()
  }, spark(p, view, step) {
    // Embers of the city below.
    for (let i = 0; i < 6; i++) { const x = 12 + chance(i * 5) * 96, y = 66 + ((chance(i * 3) * 30 - step * 4 + 32) % 32); if (view === 'back' && i % 2) continue; p.set(x, y, hex('#ffb35a')); p.set(x, y + 1, hex('#e8642a')) }
  } },

  /** The merfolk on his rock: a bare blue swimmer's body, a drake's head for a helmet with its beak over his eyes and its pink fins down his back, spines on his shoulders, arms and hips, a shell and weeds at his belt, a lump of glowing coral in his raised hand, and two of his little drakes about him. */
  talrandSkySummoner: { w: 124, h: 96, body: 46, glow: 0.05, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, s = legs(step), d = sink(step) + 4, w = [0, 1.5, 0, -1.5][step % 4], foot = 94, M = (u: number, y: number): Pt => [62 + e * u, y + d]
    const skin = hex('#5a70c4'), hi = hex('#8fa6e6'), lo = hex('#3a4488'), teal = hex('#3f6f9c'), deep = hex('#28486e'), coral = hex('#ee6a52'), red = hex('#d8323e'), sky = hex('#3f9fd8'), pink = hex('#e0468e'), plum = hex('#8c3aa8'), husk = hex('#7d5230'), thornf = hex('#b98544'), dark = hex('#40291e'), weed = hex('#3f8f68'), shell = hex('#d8c19a')
    const flesh = (x: number, y: number, rx: number, ry: number, k = 1): Fill => (u, v) => lit(round(x, y, rx, ry, hi, skin, lo)(u, v), k)
    const drake = (x: number, y: number, o: number, beat: number, k = 1) => before(p, q => {
      const v = [7, 2, -6, 1][(step + beat) % 4]
      q.poly([[x + o * 2, y], [x - o * 2, y - v * 1.1 - 2], [x - o * 12, y - v * 1.6 - 1], [x - o * 5, y + 1]], lit(hex('#4d78a8'), k * 0.8))
      rope(q, [[x + o * 8, y + 1], [x, y + 1], [x - o * 8, y + 3], [x - o * 13, y + 1]], 5, 1, lit(sky, k)); rope(q, [[x + o * 7, y - 0.5], [x, y - 0.5], [x - o * 8, y + 1.5]], 2, 1, lit(red, k))
      q.poly([[x + o * 6, y - 2], [x + o * 14, y + 2], [x + o * 6, y + 4]], lit(red, k)); q.rect(x + o * 8 - 0.5, y, 1, 1, INK)
      q.poly([[x + o * 4, y], [x + o * 2, y - v - 1], [x - o * 5, y - v * 1.9 - 1], [x - o * 3, y + 1]], lit(coral, k)); q.line(x + o * 3, y, x - o * 4, y - v * 1.8, lit(hex('#ffc09a'), k))
    })
    const leg = (at: Pt[], o: number, k = 1) => before(p, q => {
      const [x, y] = at[2], [u, v] = at[1]
      q.poly([[u + o * 2, v - 4], [u + o * 8, v + 3], [(u + x) / 2 + o * 6, v + 12], [x + o * 1, y - 4]], lit(coral, k)); q.line(u + o * 3, v, (u + x) / 2 + o * 5, v + 9, lit(hex('#ffb28e'), k))
      limb(q, at, 11, (a, b) => lit(b < v - 4 ? round(u, v - 8, 7, 12, hi, skin, lo)(a, b) : round((u + x) / 2, v + 8, 6, 14, skin, teal, deep)(a, b), k), 5.5)
      const t = side ? 1 : o; q.poly([[x - 3, y - 2], [x + 3, y - 2], [x + t * 4 + 4, y + 2], [x + t * 4 - 4, y + 2]], lit(teal, k)); for (const j of [-2, 1]) q.rect(x + t * 4 + j, y + 1, 1, 1, lit(deep, k))
    })
    // A pad of spines: many short thorns standing out from a husk.
    const spines = (q: Pixels, x: number, y: number, r: number, from: number, to: number, n: number, long: number, tint = husk) => { for (let i = 0; i < n; i++) { const g = from + ((to - from) * i) / (n - 1), c = Math.cos(g), z = Math.sin(g); thorn(q, [x + c * r * 0.6, y + z * r * 0.5], c * (r * 0.5 + long), z * (r * 0.4 + long * 0.8), 3.4, i % 2 ? tint : thornf) } q.ellipse(x, y, r, r * 0.75, (a, b) => (((a - x) * 2 + Math.round(Math.sin(b * 1.3) * 2) + 60) % 7 < 2 ? dark : ((a - x) * 2 + b + 60) % 9 < 2 ? thornf : tint)) }
    const crest = (x: number, y: number, o: number) => before(p, q => {
      const tips: Pt[] = [[12, -13], [20, -11], [26, -5], [28, 2], [26, 10], [20, 16]]
      tips.forEach(([u, v], i) => { const n = tips[i + 1]; if (n) q.poly([[x, y - 5], [x + o * u, y + v + w * 0.6], [x + o * (u + n[0]) * 0.41, y + (v + n[1]) * 0.41 + w * 0.3], [x + o * n[0], y + n[1] + w * 0.6], [x + o * 2, y + 6]], i % 2 ? pink : hex('#c93a86')) })
      tips.forEach(([u, v], i) => q.line(x + o * 2, y - 3, x + o * u, y + v + w * 0.6, i % 2 ? plum : red))
    })
    const streamers = (x: number, y: number, o: number) => before(p, q => { for (const [u, v, f] of [[9, 24, plum], [14, 20, pink], [18, 15, hex('#c93a86')]] as [number, number, RGB][]) rope(q, [[x, y], [x + o * u * 0.5, y + v * 0.5], [x + o * u + w, y + v]], 5, 1, f) })
    // The drake's head on his own: o is the way the beak points.
    const head = (x: number, y: number, o: number) => {
      const h = y; y += 1
      crest(x - o * 3, y - 6, -o)
      before(p, q => { if (!back) { q.ellipse(x + o * 1, y + 1, 7.5, 8, flesh(x, y, 8, 9)); q.poly([[x + o * 7, y + 1], [x + o * 10, y + 4], [x + o * 7, y + 5], [x + o * 7, y + 9], [x + o * 1, y + 10], [x - o * 3, y + 6]], skin); q.rect(x + (o > 0 ? 3 : -5), y + 1, 3, 2, hex('#dff4ff')); q.rect(x + (o > 0 ? 5 : -6), y + 1, 1, 2, INK); q.rect(x + (o > 0 ? 2 : -7), y, 5, 1, lo); q.rect(x + (o > 0 ? 5 : -8), y + 7, 3, 1, lo) } else q.ellipse(x, y + 1, 7.5, 8, flesh(x, y, 8, 9, 0.9)) })
      before(p, q => { q.poly([[x - o * 7, y + 1], [x - o * 8, y + 9], [x - o * 3, y + 7], [x - o * 2, y]], plum); if (!back) rope(q, [[x - o * 3, y + 5], [x - o * 2, y + 14], [x - o * 3 + w * 0.5, y + 25]], 3.6, 1, plum) })
      before(p, q => {
        q.poly(curve([[x - o * 8, h], [x - o * 9, h - 1 - 7], [x - o * 2, h - 1 - 13], [x + o * 6, h - 1 - 11], [x + o * 14, h - 1 - 4], [x + o * 18, h - 1 + 4], [x + o * 11, h], [x + o * 4, h - 1 - 1]], 5), red)
        q.poly(curve([[x - o * 7, h - 1 - 8], [x - o * 1, h - 1 - 13], [x + o * 7, h - 1 - 11], [x + o * 14, h - 1 - 4], [x + o * 17, h - 1 + 2], [x + o * 9, h - 1 - 5], [x + o * 2, h - 1 - 7]], 5), sky); q.line(x - o * 2, h - 1 - 12, x + o * 6, h - 1 - 10, hex('#9fdcf6'))
        q.ellipse(x + o * 3.5, h - 1 - 6, 2.6, 2.4, INK); q.ellipse(x + o * 3.5, h - 1 - 6, 1.7, 1.6, hex('#e8fbff')); q.line(x + o * 8, h - 1 - 2, x + o * 16, h - 1 + 3, hex('#8e1c2e'))
      })
    }
    const arm = (at: Pt[], k = 1, spiny = 0) => before(p, q => { if (spiny) for (const t of [0.1, 0.35, 0.6, 0.85]) thorn(q, [at[1][0] + (at[2][0] - at[1][0]) * t, at[1][1] + (at[2][1] - at[1][1]) * t], spiny * 7, 2, 4, t > 0.5 ? thornf : husk); limb(q, at, 8.5, flesh(at[1][0], at[1][1] - 3, 8, 10, k), 5.6); if (spiny) bar(q, [at[1][0] + spiny, at[1][1]], [at[2][0] + spiny, at[2][1] - 3], 4, husk, 3); const [x, y] = at[2]; q.ellipse(x, y, 3.6, 3.4, lit(skin, k * 1.06)); if (spiny) for (const u of [-2, 0, 2]) q.line(x + u, y + 2, x + u * 1.4, y + 7, lit(skin, k)) })
    const gem = (x: number, y: number) => before(p, q => { for (const [u, v] of [[-4, -12], [3, -13], [10, -6], [-11, 0], [10, 5]]) thorn(q, [x, y - 1], u, v, 6, v < -10 ? hex('#4a5aa8') : plum); const lump: [number, number, number, RGB][] = [[-5, 3, 4, hex('#5a3a9a')], [5, 3, 4, plum], [6, -3, 4, hex('#5a3a9a')], [-6, -3, 3.4, plum], [0, -8, 3.6, hex('#4a5aa8')], [-3, -6, 3.4, plum], [4, -7, 3, red], [0, 4, 4.4, red], [-3, -1, 4, hex('#c8324e')], [3, -2, 4, hex('#e0503c')]]; for (const [u, v, k, c] of lump) q.ellipse(x + u, y + v, k, k, (a, b) => (a + b < x + u + y + v - k ? lit(c, 1.4) : a + b > x + u + y + v + k ? lit(c, 0.7) : c)); q.ellipse(x - 0.5, y, 2.8, 2.6, hex('#ff8a4a')) })
    const weeds = (x0: number, x1: number, y: number) => before(p, q => { for (let i = 0; i <= 6; i++) { const u = x0 + ((x1 - x0) * i) / 6; bar(q, [u, y], [u + (i - 3) * 0.7 + w * (0.5 + (i % 2) * 0.4), y + 12 + (i % 3) * 3], 4.4, i % 2 ? weed : hex('#2d6c58'), 0.8) } })
    const scallop = (x: number, y: number) => before(p, q => { q.ellipse(x, y, 5, 4.2, shell); for (const u of [-3, 0, 3]) q.line(x, y + 3, x + u, y - 3, hex('#a08560')) })
    if (side) {
      drake(18, 54 + w, 1, 0, 0.9); drake(103, 18 - w, 1, 2)
      streamers(56, 34 + d, -1)
      arm([[66, 39 + d], [70 - s * 2, 51 + d], [76 - s * 4, 60 + d]], 0.7)
      leg([[63, 58 + d], [67 - s * 5, 76], [63 - s * 11, foot - 2 - (s > 0 ? 2 : 0)]], -1, 0.7); leg([[61, 58 + d], [65 + s * 5, 76], [61 + s * 11, foot - 2 - (s < 0 ? 2 : 0)]], -1)
      before(p, q => { q.poly(curve([[55, 36 + d], [66, 33 + d], [73, 40 + d], [71, 49 + d], [68, 59 + d], [56, 59 + d], [55, 48 + d]], 5), flesh(64, 46 + d, 10, 15)); q.line(66, 46 + d, 71, 45 + d, lo); q.line(56, 54 + d, 69, 38 + d, dark, 2) })
      weeds(60, 69, 58 + d); before(p, q => spines(q, 58, 60 + d, 5, 1.2, 3.6, 5, 3)); scallop(69, 58 + d)
      head(68, 22 + d, 1)
      before(p, q => spines(q, 61, 37 + d, 7, 2.2, 5.6, 7, 5)); arm([[63, 42 + d], [72, 52 + d], [85, 47 + d + w * 0.5]]); gem(87, 39 + d + w * 0.5); return
    }
    const f = -e, x = 62
    drake(M(-42, 0)[0], 18 + w, f, 0); drake(M(44, 0)[0], 48 - w, f, 2, 0.9)
    if (!back) streamers(M(7, 0)[0], 32 + d, 1)
    for (const u of [1, -1]) leg([M(u * 6, 59), [x + e * u * 12, 73 + d * 0.5], [x + e * u * 15, foot - 2 - (u * s > 0 ? 3 : 0)]], e * u, u > 0 ? 0.85 : 1)
    const near = () => { arm([M(-14, 40), M(-22, 52), M(-32, 46 + w * 0.5)]); gem(M(-33, 0)[0], 38 + d + w * 0.5) }, far = () => arm([M(14, 40), M(22, 52 - s), M(24, 64 - s * 2)], 0.88, e)
    if (back) { near(); far() }
    before(p, q => {
      q.poly(curve([[x - 15, 36 + d], [x - 5, 33 + d], [x + 5, 33 + d], [x + 15, 36 + d], [x + 14, 44 + d], [x + 9, 52 + d], [x + 10, 60 + d], [x - 10, 60 + d], [x - 9, 52 + d], [x - 14, 44 + d]], 4), flesh(x, 46 + d, 16, 16))
      if (back) { q.rect(x - 1, 38 + d, 2, 20, lo); q.line(x - 11, 38 + d, x + 9, 56 + d, dark, 2); return }
      q.line(x - 11, 45 + d, x - 2, 46 + d, lo); q.line(x + 2, 46 + d, x + 11, 45 + d, lo); q.rect(x - 1, 38 + d, 1, 20, lo); for (const y of [50, 54]) q.line(x - 5, y + d, x + 5, y + d, lo); q.line(x - 9, 56 + d, x + 12, 38 + d, dark, 2); q.line(x - 9, 55 + d, x + 12, 37 + d, weed)
    })
    weeds(x - 7, x + 7, 59 + d); before(p, q => { spines(q, x - 10, 61 + d, 4.6, 1.6, 4, 5, 3); spines(q, x + 10, 61 + d, 4.6, -0.9, 1.5, 5, 3) }); if (!back) scallop(x, 59 + d)
    if (!back) far()
    before(p, q => { const [l, y] = M(-14, 37), [r] = M(15, 37); spines(q, l, y, 5, e > 0 ? 2.4 : -1.3, e > 0 ? 4.5 : 0.8, 6, 3, hex('#b04434')); spines(q, r, y - 1, 7.5, e > 0 ? -1.9 : 2.3, e > 0 ? 0.8 : 5, 8, 5) })
    if (back) streamers(M(3, 0)[0], 32 + d, e)
    head(M(-1, 0)[0], 23 + d, f)
    if (!back) near()
  }, spark(p, view, step) {
    const x = view === 'side' ? 87 : view === 'back' ? 95 : 29, y = (view === 'side' ? 43 : 42) + sink(step) + [0, 0.75, 0, -0.75][step % 4]
    p.ellipse(x, y, 1.4, 1.4, hex('#fff0a0')); for (let i = 0; i < 4; i++) { const g = i * 1.6 + step * 0.8; p.set(x + Math.cos(g) * 6, y + Math.sin(g) * 5, hex('#ffb060')) }
  } },

  /** A demon out of the smoke of Grixis, bent forward under wide tattered wings: a crown of horns, two more like pincers about his face, coals in the cracks of his chest, a tail, legs that hang, and in both hands a spear longer than he is, white-hot at one end and a black thorned fork with a red eye at the other. */
  nefaroxOverlordOfGrixis: { w: 132, h: 108, body: 41, flies: true, glow: 0.07, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, M = (u: number, y: number): Pt => [66 + e * u, y], up = [0, 4, 1, -4][step % 4], w = [0, 1.2, 0, -1.2][step % 4], s = legs(step), d = sink(step)
    const skin = hex('#77604c'), hi = hex('#b99a66'), lo = hex('#40332f'), line = hex('#2c2224'), horn = hex('#4a3c38'), pale = hex('#c9ab76'), black = hex('#2a1f26'), sheen = hex('#6b5058'), web = hex('#85502c'), rib = hex('#4b3026'), ember = hex('#ff7a28')
    const flesh = (x: number, y: number, rx: number, ry: number, k = 1): Fill => (u, v) => { const c = round(x, y, rx, ry, hi, skin, lo)(u, v); return lit(chance(Math.floor(u / 2) * 17 + v * 5) > 0.93 ? lit(c, 0.84) : c, k) }
    // A wing of old skin, in rags along its lower edge.
    const rag = (root: Pt, wrist: Pt, tips: Pt[], k = 1) => before(p, q => {
      const tint: Fill = (x, y) => { const m = Math.sin((x + y * 0.5) * 0.22); return lit(m > 0.5 ? hex('#a46634') : web, k) }, slack = (t: Pt, n: Pt): Pt => [(t[0] + n[0]) * 0.43 + wrist[0] * 0.14, (t[1] + n[1]) * 0.43 + wrist[1] * 0.14], rim: Pt[] = [root, wrist]
      tips.forEach((t, i) => rim.push(t, slack(t, tips[i + 1] ?? root))); q.poly(rim, tint)
      tips.forEach((t, i) => { const n = tips[i + 1]; if (n) q.poly([wrist, slack(t, n), n], lit(web, 0.74 * k)) })
      for (let i = 2; i + 1 < rim.length; i++) for (const t of [0.25, 0.55, 0.85]) { const x = rim[i][0] + (rim[i + 1][0] - rim[i][0]) * t, y = rim[i][1] + (rim[i + 1][1] - rim[i][1]) * t; bar(q, [x, y - 2], [x + (x < wrist[0] ? -1 : 1), y + 4 + chance(i * 3 + t * 9) * 6], 4, lit(web, 0.8 * k), 0.6) }
      for (const t of tips) bar(q, wrist, t, 2.6, lit(rib, k), 1); bar(q, root, wrist, 5, lit(rib, k), 3.6); thorn(q, wrist, 0, -7, 3.4, lit(pale, k * 0.9))
    })
    const wings = () => { rag(M(12, 42), M(36, 17 - up), [M(60, 26 - up), M(61, 46 - up), M(53, 61 - up * 0.5), M(34, 62)], 0.84); rag(M(-12, 42), M(-36, 17 - up), [M(-60, 26 - up), M(-61, 46 - up), M(-53, 61 - up * 0.5), M(-34, 62)]) }
    const spear = (butt: Pt, tip: Pt) => before(p, q => {
      const l = Math.hypot(tip[0] - butt[0], tip[1] - butt[1]), dx = (tip[0] - butt[0]) / l, dy = (tip[1] - butt[1]) / l, n = dx < 0 ? -1 : 1, at = (f: number, v: number): Pt => [butt[0] + dx * f - dy * v * n, butt[1] + dy * f + dx * v * n], h = l - 38
      bar(q, butt, at(h + 4, 0), 4, (x, y) => { const t = ((x - butt[0]) * dx + (y - butt[1]) * dy) / h; return t < 0.12 ? hex('#fff2b8') : t < 0.3 ? hex('#ffbe5a') : t < 0.6 ? hex('#e2713a') : t < 0.85 ? hex('#a84a32') : hex('#6e3430') }, 5)
      for (const [f, v] of [[-16, -6], [-12, 6], [-8, -7], [-3, 7], [1, -9], [6, -10], [6, 9], [12, -11]] as Pt[]) bar(q, at(h + f, 0), at(h + f - 5, v), 4, black, 0.6)
      q.poly([at(h - 3, -3), at(h + 8, -7), at(h + 18, -8), at(h + 38, -3), at(h + 20, -2), at(h + 17, 1), at(h + 21, 3), at(h + 35, 8), at(h + 17, 9), at(h + 10, 8), at(h + 2, 13), at(h + 3, 5), at(h - 3, 3)], black)
      q.line(...at(h + 6, -5), ...at(h + 32, -4), sheen); q.line(...at(h + 8, 7), ...at(h + 28, 7), sheen); q.ellipse(...at(h + 6, 0), 2.6, 2.2, hex('#c98a4a')); q.ellipse(...at(h + 14, -1), 3, 2.6, hex('#e0302e'))
    })
    const arm = (at: Pt[], o: number, k = 1) => before(p, q => { for (const t of [0.05, 0.35, 0.65]) thorn(q, [at[1][0] + (at[2][0] - at[1][0]) * t, at[1][1] + (at[2][1] - at[1][1]) * t], o * 8, -5, 4, lit(horn, k)); limb(q, at, 13, flesh(at[1][0], at[1][1], 12, 14, k), 8.5) })
    const grip = ([x, y]: Pt, k = 1) => before(p, q => { q.ellipse(x, y, 5.4, 5, flesh(x, y, 6, 6, k)); for (const u of [-3, 0, 3]) q.rect(x + u, y - 1, 1, 5, lit(line, k)) })
    const leg = (at: Pt[], k = 1) => before(p, q => { limb(q, at, 12, flesh(at[1][0], at[1][1], 8, 20, k), 6); const [x, y] = at[2]; for (const u of [-4, 0, 4]) bar(q, [x + u * 0.5, y], [x + u + (side ? 2 : 0), y + 7], 3.4, lit(u ? horn : sheen, k), 1) })
    const tusk = (q: Pixels, at: Pt[], wide: number, k = 1) => { rope(q, at, wide, 1, (t, i) => lit(i % 7 < 1 ? line : mix(hex('#40302e'), pale, t * t * 0.8), k)); rope(q, at.map(([x, y]): Pt => [x - 1, y - 1]), 1.4, 0.8, (_, i) => lit(i % 7 < 1 ? horn : pale, k)) }
    const coals = (q: Pixels, x: number, y: number) => { for (const [u, v, a, b] of [[-9, 0, -6, 2], [-4, 5, -2, 4], [-7, 8, -4, 9], [2, 1, 4, 3], [4, 8, 7, 7]]) { q.line(x + u, y + v, x + a, y + b, hex('#c23a1c'), 2); q.line(x + u, y + v, x + a, y + b, step % 2 ? ember : hex('#ffae4a')) } }
    const tail = (at: Pt[]) => before(p, q => rope(q, at, 9, 1, (t, i) => (i % 8 < 1 ? lo : mix(skin, hi, t))))
    if (side) {
      rag([56, 44], [46, 14 - up], [[28, 9 - up], [14, 24 - up], [18, 42], [38, 54]], 0.66)
      tail([[52, 68], [36, 80], [20, 82 + w], [5, 74 - w * 2]])
      const butt: Pt = [30, 41 + d], tip: Pt = [126, 91 + d]
      spear(butt, tip)
      arm([[76, 46 + d], [84, 60 + d], [89, 71 + d]], 1, 0.66); grip([88, 71 + d], 0.75)
      leg([[60, 68 + d], [66 + s * 2, 82], [56 + s * 3, 98]], 0.66); leg([[56, 68 + d], [60 - s * 2, 83], [48 - s * 3, 99]])
      before(p, q => { q.poly(curve([[50, 50 + d], [58, 36 + d], [72, 32 + d], [83, 41 + d], [80, 54 + d], [68, 62 + d], [64, 73 + d], [50, 73 + d]], 5), flesh(66, 52 + d, 18, 22)); coals(q, 73, 50 + d); for (const [x, y] of [[50, 46], [55, 38], [62, 33]]) thorn(q, [x, y + d], -5, -7, 4.5, horn) })
      const hx = 86, hy = 36 + d
      before(p, q => { tusk(q, [[hx - 2, hy - 6], [hx + 3, hy - 16], [hx + 5, hy - 26]], 7.5, 0.8); tusk(q, [[hx + 3, hy + 2], [hx + 14, hy + 8], [hx + 17, hy + 18], [hx + 12, hy + 24]], 5, 0.75) })
      before(p, q => { q.poly(curve([[hx - 9, hy - 2], [hx - 4, hy - 9], [hx + 5, hy - 7], [hx + 9, hy], [hx + 12, hy + 9], [hx + 8, hy + 15], [hx + 1, hy + 11], [hx - 7, hy + 7]], 4), flesh(hx, hy + 2, 10, 12)); q.poly([[hx + 1, hy - 3], [hx + 9, hy], [hx + 9, hy + 2], [hx + 2, hy]], line); q.rect(hx + 4, hy + 1, 4, 2, hex('#ffc04a')); q.line(hx + 4, hy + 9, hx + 11, hy + 10, line); for (const u of [6, 9]) q.rect(hx + u, hy + 10, 1, 2, pale) })
      before(p, q => { tusk(q, [[hx - 3, hy - 5], [hx - 8, hy - 15], [hx - 18, hy - 19], [hx - 28, hy - 13]], 9); tusk(q, [[hx, hy - 6], [hx - 2, hy - 17], [hx - 9, hy - 28]], 8); tusk(q, [[hx - 4, hy + 3], [hx - 6, hy + 13], [hx + 1, hy + 23], [hx + 9, hy + 26]], 7.5) })
      rag([57, 46], [38, 13 - up], [[14, 13 - up], [4, 34 - up], [11, 54 - up * 0.5], [36, 62]])
      spear(butt, [butt[0] + (tip[0] - butt[0]) * 0.999, butt[1] + (tip[1] - butt[1]) * 0.999]); grip([88, 71 + d], 0.75)
      arm([[64, 46 + d], [52, 58 + d], [48, 51 + d]], -1); grip([47, 50 + d]); return
    }
    if (!back) wings()
    const x = 66, hy = 34 + d, butt = M(-61, 42 + d), tip = M(61, 92 + d), hands = () => {
      spear(butt, tip)
      arm([M(22, 42 + d), M(36, 55 + d), M(20, 73 + d)], e, back ? 1 : 0.85); arm([M(-22, 42 + d), M(-40, 36 + d), M(-47, 48 + d)], -e); grip(M(17, 74 + d), back ? 1 : 0.9); grip(M(-48, 47 + d))
    }
    tail([M(-5, 68), M(-16, 84), M(-32, 88 + w), M(-50, 80 - w * 2)])
    if (back) hands()
    for (const u of [1, -1]) leg([M(u * 8, 68 + d), M(u * 15, 82), M(u * (9 + s), 99 - (u * s > 0 ? 3 : 0))], u > 0 ? 0.8 : 1)
    before(p, q => {
      q.poly(curve([[x - 26, 40 + d], [x - 14, 32 + d], [x + 14, 32 + d], [x + 26, 40 + d], [x + 22, 53 + d], [x + 12, 62 + d], [x + 13, 74 + d], [x - 13, 74 + d], [x - 12, 62 + d], [x - 22, 53 + d]], 4), flesh(x, 50 + d, 26, 22))
      if (back) { for (const y of [36, 43, 50, 57, 64]) thorn(q, [x, y + d + 3], 0, -7, 6, horn); for (const u of [-1, 1]) { q.line(x + u * 6, 44 + d, x + u * 17, 50 + d, line); q.line(x + u * 17, 50 + d, x + u * 7, 60 + d, line) } return }
      q.line(x - 11, 70 + d, x - 4, 66 + d, line); q.line(x + 11, 70 + d, x + 4, 66 + d, line); coals(q, x - 9, 45 + d); coals(q, x + 10, 46 + d); coals(q, x + 1, 58 + d)
    })
    before(p, q => { for (const u of [-1, 1]) for (const k of [0, 1, 2]) thorn(q, M(u * (15 + k * 5), 37 + d + k * 2), e * u * (3 + k * 2), -8, 4.5, horn) })
    const crown = (q: Pixels) => { for (const u of [-1, 1]) { const k = u > 0 ? 0.85 : 1; tusk(q, [[x + u * 6, hy - 4], [x + u * 16, hy - 13], [x + u * 27, hy - 12], [x + u * 35, hy - 2]], 9, k); tusk(q, [[x + u * 5, hy - 6], [x + u * 8, hy - 17], [x + u * 18, hy - 25]], 8, k) } tusk(q, [[x, hy - 6], [x - 1, hy - 18], [x + 2, hy - 30]], 8) }
    if (back) { wings(); before(p, crown); before(p, q => { q.ellipse(x, hy - 2, 9, 8, flesh(x, hy - 2, 9, 9, 0.85)); q.rect(x - 1, hy - 9, 2, 12, horn) }); return }
    hands()
    before(p, crown)
    before(p, q => {
      q.poly(curve([[x - 10, hy - 4], [x - 4, hy - 9], [x + 4, hy - 9], [x + 10, hy - 4], [x + 9, hy + 5], [x + 5, hy + 15], [x, hy + 18], [x - 5, hy + 15], [x - 9, hy + 5]], 4), (u, v) => lit(round(x, hy + 3, 10, 16, hi, skin, hex('#5a473c'))(u, v), 1.12))
      q.poly([[x - 9, hy - 2], [x, hy + 4], [x + 9, hy - 2], [x + 8, hy + 3], [x, hy + 7], [x - 8, hy + 3]], line); for (const u of [-1, 1]) { q.rect(u < 0 ? x - 7 : x + 3, hy + 1, 4, 3, hex('#ffc04a')); q.rect(u < 0 ? x - 5 : x + 4, hy + 2, 1, 2, hex('#a82a18')); q.set(x + u * 2 - (u < 0 ? 1 : 0), hy + 9, line) }
      q.poly([[x - 1, hy + 1], [x + 1, hy + 1], [x + 2, hy + 8], [x - 2, hy + 8]], skin); q.line(x - 5, hy - 5, x - 2, hy - 1, line); q.line(x + 4, hy - 5, x + 1, hy - 1, line); q.rect(x - 5, hy + 12, 10, 2, line); for (const u of [-4, -1, 2]) q.rect(x + u, hy + 12, 1, 2, pale)
    })
    before(p, q => { for (const u of [-1, 1]) tusk(q, [[x + u * 11, hy + 2], [x + u * 20, hy + 9], [x + u * 19, hy + 21], [x + u * 6, hy + 29]], 8, u > 0 ? 0.88 : 1) })
  }, spark(p, view, step) {
    const d = sink(step), e = view === 'back' ? -1 : 1, butt: Pt = view === 'side' ? [30, 41 + d] : [66 - e * 61, 42 + d], tip: Pt = view === 'side' ? [126, 91 + d] : [66 + e * 61, 92 + d], l = Math.hypot(tip[0] - butt[0], tip[1] - butt[1]), t = (l - 24) / l
    const x = butt[0] + (tip[0] - butt[0]) * t, y = butt[1] + (tip[1] - butt[1]) * t - 1; p.ellipse(x, y, 1.6, 1.4, hex('#fff0e0')); p.line(x - 4 - (step % 2), y, x + 4 + (step % 2), y, hex('#ff9a80')); p.line(x, y - 3, x, y + 3, hex('#ff9a80'))
    for (let i = 0; i < 5; i++) p.set(butt[0] + e * (3 + i * 5), butt[1] - 2 - ((i * 5 + step * 3) % 9), i % 2 ? hex('#ffd25a') : hex('#ff8a2c'))
  } },

  /** The boss of the goblins: bent over, all nose and teeth, red lips in a yellow-green face, a helmet of bent blades riveted to a band, iron on his long ears, a torn red coat belted at the shoulder, big bare arms, and a chipped cleaver he would like you to look at. */
  krenkoMobBoss: { w: 92, h: 84, body: 45, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, M = (u: number, y: number): Pt => [46 + e * u, y + d], s = legs(step), d = sink(step), foot = 82, w = [0, 1, 0, -1][step % 4]
    const skin = hex('#a3a33f'), hi = hex('#d6d06c'), lo = hex('#62692c'), line = hex('#3e431f'), nose = hex('#d0553a'), lip = hex('#c4362c'), tooth = hex('#f2d96a'), iron = hex('#9aa3ae'), shine = hex('#e3e9f0'), dark = hex('#4c535e'), red = hex('#c62a22'), blood = hex('#7f1a1c'), strap = hex('#6b4a2c'), navy = hex('#2c3650'), rust = hex('#a0603c'), ear = hex('#c9703f')
    const flesh = (x: number, y: number, rx: number, ry: number, k = 1): Fill => (u, v) => lit(round(x, y, rx, ry, hi, skin, lo)(u, v), k)
    const spike = (q: Pixels, at: Pt[], wide: number, k = 1) => { const c = curve(at, 8), n = c.length - 1; c.forEach(([x, y], i) => { const t = i / n, r = (wide / 2) * (t < 0.3 ? 0.8 + t * 0.7 : Math.max(0.15, 1.3 * (1 - t) + 0.1)); q.ellipse(x, y, r, r, lit(iron, k)); q.rect(x - r, y, 1, 1, lit(shine, k)); if (r > 1) q.rect(x + r - 1, y, 1, 1, lit(dark, k)) }) }
    const leg = (at: Pt[], k = 1, o = 1) => before(p, q => { limb(q, at, 11, round(at[1][0], at[1][1], 8, 14, lit(hex('#4c5b80'), k), lit(navy, k), lit(hex('#1b2236'), k)), 7); const [x, y] = at[2]; q.poly([[x - 4, y - 2], [x + 4, y - 2], [x + 5 + o * 4, y + 4], [x - 5 + o * 2, y + 4]], lit(skin, k)); for (const u of [-1, 2, 5]) q.rect(x + o * u, y + 3, 1, 1, lit(line, k)) })
    const arm = (at: Pt[], k = 1) => before(p, q => { limb(q, at, 11, flesh(at[1][0], at[1][1] - 3, 9, 11, k), 7.5); q.ellipse((at[0][0] + at[1][0]) / 2, (at[0][1] + at[1][1]) / 2, 6.5, 6, flesh((at[0][0] + at[1][0]) / 2, (at[0][1] + at[1][1]) / 2, 7, 7, k)) })
    // The cleaver: a wrapped handle, a broad blade with a hooked back and a bite out of its edge.
    const cleaver = ([x, y]: Pt, dx: number, dy: number) => before(p, q => {
      const l = Math.hypot(dx, dy), a = dx / l, b = dy / l, o = dx < 0 ? -1 : 1, at = (f: number, v: number): Pt => [x + a * f - b * v * o, y + b * f + a * v * o]
      bar(q, at(-7, 0), at(5, 0), 4, strap); q.ellipse(...at(-7, 0), 2.4, 2.4, dark)
      q.poly([at(4, -4), at(15, -5), at(18, -10), at(20, -5), at(l, -3), at(l + 1, 1), at(l - 8, 5), at(14, 5), at(12, 3), at(10, 5), at(4, 4)], (u, v) => (Math.sin(u * 0.7 + v * 0.45) + chance(u * 3 + v * 7) * 0.7 > 1.05 ? rust : iron)); q.line(...at(14, 4), ...at(l - 7, 4), shine, 1); q.line(...at(5, -3), ...at(l - 2, -2), dark); q.ellipse(...at(8, -1), 1.3, 1.3, INK)
    })
    const fist = ([x, y]: Pt, k = 1) => before(p, q => { q.ellipse(x, y, 5, 4.6, flesh(x, y, 5, 5, k)); for (const u of [-3, 0, 2]) q.rect(x + u, y, 1, 3, lit(lo, k)) })
    const claw = ([x, y]: Pt, o: number, k = 1) => before(p, q => { q.ellipse(x, y, 4.4, 4.2, lit(ear, k)); for (const [u, v, a, b] of [[5, -1, 7, 4], [4, 4, 5, 9], [0, 5, 0, 10], [-3, 3, -6, 7]]) { q.line(x + o * u * 0.5, y + v * 0.5, x + o * u, y + v, lit(ear, k), 2); q.line(x + o * u, y + v, x + o * a, y + b, lit(tooth, k * 0.9), 2) } })
    const coat = (pts: Pt[], x0: number, x1: number, y: number) => before(p, q => { const n = 9, hem: Pt[] = []; for (let i = 0; i <= n; i++) hem.push([x1 + ((x0 - x1) * i) / n + w * 0.6, y + (i % 2 ? -5 : 1 + chance(i) * 4)]); q.poly([...curve(pts, 5), ...hem], (u, v) => { const k = Math.sin(u * 0.55 + v * 0.16); return k > 0.85 ? hex('#e2463a') : k < -0.75 ? hex('#96201f') : red }) })
    const studs = (q: Pixels, a: Pt, b: Pt) => { bar(q, a, b, 6, strap); for (const t of [0.12, 0.38, 0.64, 0.9]) q.rect(a[0] + (b[0] - a[0]) * t - 1, a[1] + (b[1] - a[1]) * t - 1, 2, 2, shine) }
    const teeth = (q: Pixels, x0: number, x1: number, y: number) => { for (let x = x0; x < x1; x += 3) { q.rect(x, y, 2, 3, tooth); q.rect(x + 1, y + 4, 2, 2, hex('#dcb84c')) } }
    if (side) {
      const hx = 56, hy = 31 + d
      arm([[50, 48 + d], [58, 58 + d + s], [66, 64 + d + s]], 0.7); claw([68, 66 + d + s], 1, 0.78)
      leg([[40, 62 + d], [48 - s * 4, 70], [42 - s * 10, foot - 4 - (s > 0 ? 2 : 0)]], 0.7); leg([[38, 62 + d], [46 + s * 4, 70], [40 + s * 10, foot - 4 - (s < 0 ? 2 : 0)]])
      coat([[24, 66 + d], [23, 50 + d], [30, 37 + d], [43, 31 + d], [53, 36 + d], [54, 50 + d], [48, 66 + d]], 19, 50, 70 + d)
      // The far blades and the far cheek first, then the head, thrust out before him.
      before(p, q => { spike(q, [[hx + 6, hy - 9], [hx + 9, hy - 16], [hx + 6, hy - 22]], 5, 0.75); spike(q, [[hx + 11, hy - 7], [hx + 16, hy - 12], [hx + 15, hy - 18]], 5, 0.75) })
      before(p, q => { q.ellipse(hx - 1, hy, 11, 11, flesh(hx, hy, 12, 12)); q.poly(curve([[hx - 6, hy + 6], [hx + 3, hy + 10], [hx + 13, hy + 18], [hx + 20, hy + 19], [hx + 21, hy + 12], [hx + 14, hy + 2], [hx + 6, hy - 6]], 5), flesh(hx + 6, hy + 8, 14, 12)) })
      before(p, q => { q.poly([[hx + 3, hy + 7], [hx + 14, hy + 9], [hx + 21, hy + 9], [hx + 22, hy + 14], [hx + 19, hy + 19], [hx + 11, hy + 17]], lip); q.poly([[hx + 5, hy + 9], [hx + 20, hy + 11], [hx + 19, hy + 16], [hx + 11, hy + 15]], INK); for (let i = 0; i < 5; i++) { q.rect(hx + 6 + i * 3, hy + 9 + Math.floor(i / 2), 2, 3, tooth); if (i) q.rect(hx + 7 + i * 3 - 1, hy + 13 + Math.floor(i / 3), 2, 2, hex('#dcb84c')) } })
      before(p, q => { q.poly(curve([[hx + 4, hy - 4], [hx + 14, hy - 3], [hx + 25, hy + 1], [hx + 28, hy + 6], [hx + 24, hy + 9], [hx + 14, hy + 6], [hx + 7, hy + 3]], 5), round(hx + 20, hy + 2, 11, 7, hex('#f08a62'), nose, hex('#93342a'))); q.rect(hx + 22, hy + 7, 3, 1, blood) })
      p.rect(hx + 5, hy - 2, 5, 3, hex('#fff0a8')); p.rect(hx + 8, hy - 2, 2, 3, INK); p.line(hx + 3, hy - 4, hx + 11, hy - 2, line, 2)
      before(p, q => { q.poly(curve([[hx - 3, hy + 2], [hx - 12, hy - 6], [hx - 29, hy - 13 + w], [hx - 20, hy - 1 + w], [hx - 8, hy + 7]], 5), ear); q.line(hx - 7, hy, hx - 22, hy - 8 + w, blood, 2); bar(q, [hx - 14, hy - 8], [hx - 12, hy + 5], 5, iron); q.line(hx - 16, hy - 8, hx - 14, hy + 4, shine) })
      before(p, q => { for (const [u, v, a, b, c, g] of [[-8, -6, -15, -13, -24, -17], [-5, -9, -10, -18, -19, -24], [0, -10, -2, -20, -9, -28], [5, -9, 5, -18, -1, -27]]) spike(q, [[hx + u, hy + v], [hx + a, hy + b], [hx + c, hy + g]], 6.5) })
      before(p, q => { spike(q, [[hx - 2, hy - 4], [hx - 1, hy + 8], [hx + 2, hy + 21]], 7); bar(q, [hx - 11, hy - 3], [hx + 10, hy - 7], 5.5, iron); q.line(hx - 10, hy - 5, hx + 9, hy - 9, shine); for (const u of [-8, -2, 4, 9]) q.rect(hx + u, hy - 4 - Math.round((u + 8) * 0.18), 2, 2, dark) })
      before(p, q => studs(q, [26, 42 + d], [46, 45 + d]))
      cleaver([69, 54 + d - s], 16, 27); arm([[38, 50 + d], [47, 62 + d], [66, 54 + d - s]]); fist([69, 54 + d - s]); return
    }
    const x = 46, hy = 32 + d
    for (const u of [1, -1]) leg([M(u * 6, 62), [x + e * u * 10, 71], [x + e * u * 10, foot - 4 - (u * s > 0 ? 3 : 0)]], u > 0 ? 0.82 : 1, e * u)
    const hands = () => { const h = M(-26, 57 - s), c = M(25, 62 + s); cleaver(h, -e * 9, 24); arm([M(-16, 46), M(-24, 54), h]); fist(h); arm([M(16, 46), M(26, 54), c], 0.86); claw([c[0], c[1] + 2], e, 0.95) }
    if (back) hands()
    coat([[x - 19, 64 + d], [x - 20, 48 + d], [x - 15, 38 + d], [x, 33 + d], [x + 15, 38 + d], [x + 20, 48 + d], [x + 19, 64 + d]], x - 18, x + 18, 70 + d)
    if (back) before(p, q => studs(q, [x - 18, 47 + d], [x + 18, 47 + d])); else { before(p, q => { studs(q, [x - 19, 44 + d], [x - 8, 50 + d]); studs(q, [x + 8, 50 + d], [x + 19, 44 + d]) }); hands() }
    before(p, q => { for (const u of [-1, 1]) { const k = u > 0 ? 0.86 : 1; q.poly(curve([[x + u * 8, hy - 5], [x + u * 19, hy - 9], [x + u * 34, hy - 14 + w * u], [x + u * 24, hy + 1], [x + u * 9, hy + 6]], 5), lit(back ? skin : ear, k)); if (!back) q.line(x + u * 12, hy - 1, x + u * 27, hy - 9 + w * u, lit(blood, k), 2); bar(q, [x + u * 19, hy - 10], [x + u * 20, hy + 3], 5, lit(iron, k)); q.line(x + u * 18, hy - 9, x + u * 19, hy + 2, lit(shine, k)) } })
    before(p, q => { for (const [u, v, a, b, c, g] of [[-10, -6, -16, -12, -20, -20], [10, -6, 16, -12, 20, -20], [-6, -8, -9, -18, -15, -27], [6, -8, 9, -18, 15, -27], [-2, -9, -3, -20, -6, -29], [3, -9, 4, -19, 5, -26]]) spike(q, [[x + u, hy + v], [x + a, hy + b], [x + c, hy + g]], 6.5, u > 0 ? 0.88 : 1) })
    before(p, q => q.poly(curve([[x - 12, hy - 4], [x - 7, hy - 11], [x + 7, hy - 11], [x + 12, hy - 4], [x + 12, hy + 8], [x + 8, hy + 17], [x, hy + 20], [x - 8, hy + 17], [x - 12, hy + 8]], 4), flesh(x, hy + 3, 13, 15, back ? 0.9 : 1)))
    const band = () => before(p, q => { bar(q, [x - 13, hy - 6], [x + 13, hy - 6], 6, iron); q.line(x - 12, hy - 8, x + 11, hy - 8, shine); for (const u of [-10, -4, 3, 9]) q.rect(x + u, hy - 6, 2, 2, dark) })
    if (back) { before(p, q => q.ellipse(x, hy - 2, 12, 9, round(x, hy - 2, 12, 9, shine, iron, dark))); band(); return }
    before(p, q => { q.poly(curve([[x - 11, hy + 6], [x, hy + 10], [x + 11, hy + 6], [x + 9, hy + 16], [x, hy + 20], [x - 9, hy + 16]], 4), lip); q.poly(curve([[x - 9, hy + 8], [x, hy + 11], [x + 9, hy + 8], [x + 7, hy + 15], [x, hy + 18], [x - 7, hy + 15]], 4), INK); teeth(q, x - 8, x + 8, hy + 10) })
    for (const u of [-1, 1]) { const l = u < 0 ? x - 9 : x + 4; p.rect(l, hy - 1, 5, 3, hex('#fff0a8')); p.rect(u < 0 ? l + 2 : l + 1, hy - 1, 2, 3, INK); p.line(x + u * 10, hy - 4, x + u * 3, hy - 1, line, 2) }
    before(p, q => { q.poly(curve([[x - 2, hy - 3], [x + 2, hy - 3], [x + 5, hy + 4], [x + 6, hy + 9], [x, hy + 12], [x - 6, hy + 9], [x - 5, hy + 4]], 4), round(x, hy + 5, 7, 8, hex('#f08a62'), nose, hex('#93342a'))); q.rect(x - 3, hy + 9, 2, 1, blood); q.rect(x + 2, hy + 9, 2, 1, blood) })
    p.poly(curve([[x - 11, hy - 5], [x - 7, hy - 11], [x + 7, hy - 11], [x + 11, hy - 5]], 4), iron); band(); before(p, q => { spike(q, [[x - 13, hy - 4], [x - 14, hy + 6], [x - 12, hy + 17]], 5); spike(q, [[x + 13, hy - 4], [x + 14, hy + 6], [x + 12, hy + 17]], 5, 0.85) })
  } },

  /** The great shaggy beast with its head down: a hump of red-brown wool as big as a hill, a long white face stained with violet, horns that go out and round and in again, curling tusks at both sides of the nose, and pale legs planted wide. */
  thragtusk: { w: 132, h: 96, body: 38, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', s = legs(step), d = sink(step), w = [0, 1.4, 0, -1.4][step % 4], foot = 94
    const wool = hex('#7a3f32'), warm = hex('#a65c45'), deep = hex('#4c2624'), pit = hex('#321a1c'), hide = hex('#c3b3ac'), pale = hex('#ece4de'), gray = hex('#8a7b7c'), violet = hex('#a566b0'), pinkish = hex('#cf9cc4'), horn = hex('#6e5548'), glint = hex('#d4bd98'), ear = hex('#c9705c'), hoof = hex('#3c3032')
    const fur = (x: number, y: number, rx: number, ry: number, k = 1): Fill => (u, v) => { const m = ((u - x) / rx) * 0.5 + ((v - y) / ry) * 0.8 + Math.sin(u * 0.75 + Math.sin(v * 0.21 + u * 0.05) * 2.2) * 0.3; return lit(m < -0.52 ? warm : m > 0.72 ? pit : m > 0.34 ? deep : wool, k) }
    // Locks of wool that hang from a line and swing.
    const fringe = (at: Pt[], long: number, k = 1, lean = 0) => before(p, q => { const c = curve(at, 5); for (const r of [0, 1]) c.forEach(([x, y], i) => { if (i % 2 !== r) return; const l = long * (0.7 + chance(i * 7) * 0.5); rope(q, [[x, y - 3], [x + lean * 0.4, y + l * 0.5], [x + lean + w * (0.6 + chance(i) * 0.6), y + l]], 7, 1.4, lit(r ? (i % 3 ? wool : warm) : deep, k)) }) })
    const leg = (at: Pt[], k = 1, wide = 13) => before(p, q => { limb(q, [at[0], at[1], [at[2][0], at[2][1] - 3]], wide, (x, y) => lit(round(at[1][0], at[1][1], 8, 20, pale, hide, gray)(x, y), k * ((x * 5 + y * 3) % 19 < 2 ? 0.85 : 1)), wide * 0.68); const [x, y] = at[2]; q.poly([[x - 6, y - 3], [x + 6, y - 3], [x + 8, y + 4], [x - 7, y + 4]], lit(hoof, k)); q.rect(x, y - 2, 1, 6, lit(INK, k)); q.rect(x - 5, y - 3, 4, 1, lit(gray, k)) })
    /** One lock lying on the coat, thin at both ends. */
    const lock = (x: number, y: number, dx: number, c: RGB) => before(p, q => { rope(q, [[x, y], [x + dx * 0.2, y + 6]], 1, 5, c); rope(q, [[x + dx * 0.2, y + 6], [x + dx, y + 16 + w * 0.3]], 5, 0.8, c) })
    const curl = (at: Pt[], wide: number, k = 1, band = 6) => before(p, q => { rope(q, at, wide, 1.2, (_, i) => lit(i % band < 1 ? lit(horn, 0.6) : horn, k)); rope(q, at.map(([x, y]): Pt => [x - wide * 0.14, y - wide * 0.2]), wide * 0.34, 0.8, (_, i) => lit(i % band < 1 ? horn : glint, k)) })
    const mottle = (x0: number, y0: number, x: number, y: number): RGB | null => { const u = x - x0, v = y - y0, m = Math.sin(u * 0.42 + v * 0.3 + 1.2) + Math.sin(v * 0.34 - u * 0.5 + 1.4) + (chance(Math.floor(u / 2) * 7 + Math.floor(v / 2) * 31) - 0.5) * 1.5; return m > 0.95 ? violet : m > 0.2 ? pinkish : null }
    if (side) {
      const hx = 99, hy = 54 + d
      before(p, q => rope(q, [[18, 46 + d], [10, 54 + d], [9 + w, 68 + d]], 4, 3, deep)); before(p, q => rope(q, [[9 + w, 64 + d], [9 + w * 1.6, 72 + d], [9 + w * 2, 78 + d]], 7, 1.5, wool))
      leg([[32, 60 + d], [36 - s * 4, 76], [31 - s * 9, foot - 4 - (s > 0 ? 3 : 0)]], 0.62); leg([[82, 62 + d], [86 + s * 4, 77], [84 + s * 9, foot - 4 - (s < 0 ? 3 : 0)]], 0.62)
      leg([[25, 60 + d], [28 + s * 4, 76], [23 + s * 9, foot - 4 - (s < 0 ? 3 : 0)]], 1, 15); leg([[73, 62 + d], [76 - s * 4, 77], [73 - s * 9, foot - 4 - (s > 0 ? 3 : 0)]], 1, 15)
      curl([[hx + 9, hy - 8], [hx + 6, hy - 16], [hx - 4, hy - 26], [hx + 1, hy - 40], [hx + 14, hy - 42], [hx + 22, hy - 34]], 8, 0.72)
      fringe([[18, 60 + d], [36, 66 + d], [54, 66 + d], [72, 66 + d], [90, 62 + d]], 15)
      before(p, q => q.poly(curve([[14, 54 + d], [15, 40 + d], [28, 31 + d], [44, 24 + d], [58, 9 + d], [72, 5 + d], [85, 13 + d], [95, 30 + d], [101, 48 + d], [92, 63 + d], [72, 69 + d], [46, 67 + d], [24, 66 + d]], 6), fur(58, 42 + d, 46, 32)))
      for (let i = 0; i < 8; i++) { const x = 24 + i * 9, y = [44, 40, 42, 36, 32, 30, 36, 44][i] + d; lock(x, y, -5 + w * 0.5, i % 2 ? warm : wool) }
      fringe([[84, 30 + d], [88, 44 + d], [86, 58 + d]], 15, 0.95, -5)
      // The head hangs low, nose to the ground.
      before(p, q => { q.poly(curve([[hx - 8, hy - 10], [hx + 3, hy - 14], [hx + 13, hy - 6], [hx + 20, hy + 9], [hx + 25, hy + 22], [hx + 21, hy + 30], [hx + 12, hy + 29], [hx + 5, hy + 18], [hx - 6, hy + 10]], 5), (x, y) => { const m = mottle(hx, hy, x, y); return y < hy + 16 && x > hx + (y - hy) * 0.55 && m ? m : round(hx + 6, hy + 6, 16, 24, pale, hide, gray)(x, y) }); q.ellipse(hx + 20, hy + 22, 2.2, 2.6, INK); q.line(hx + 11, hy + 24, hx + 21, hy + 27, pit); q.rect(hx + 5, hy, 5, 3, pit); q.rect(hx + 7, hy, 2, 2, hex('#ffc34a')); q.line(hx + 3, hy - 2, hx + 11, hy, deep, 2) })
      fringe([[hx + 3, hy + 21], [hx + 9, hy + 27], [hx + 14, hy + 28]], 6)
      curl([[hx + 9, hy + 22], [hx + 1, hy + 26], [hx - 5, hy + 18], [hx + 1, hy + 11], [hx + 6, hy + 15]], 5.5, 1, 4)
      before(p, q => { q.poly(curve([[hx - 1, hy - 3], [hx - 9, hy - 5], [hx - 20, hy + 1 + w], [hx - 11, hy + 5], [hx - 1, hy + 3]], 5), ear); q.line(hx - 4, hy, hx - 15, hy + 1 + w, deep, 2) })
      curl([[hx + 2, hy - 7], [hx - 10, hy - 10], [hx - 19, hy - 21], [hx - 14, hy - 35], [hx + 0, hy - 37], [hx + 9, hy - 28]], 11); return
    }
    const x = 66, hy = 54 + d
    if (back) {
      const horns = () => { for (const u of [-1, 1]) curl([[x + u * 20, hy - 4], [x + u * 38, hy - 9], [x + u * 47, hy - 24], [x + u * 39, hy - 38], [x + u * 27, hy - 36]], 10, u > 0 ? 0.88 : 1) }
      horns()
      for (const u of [-1, 1]) leg([[x + u * 20, 62 + d], [x + u * 25, 76], [x + u * 27, foot - 4 - (u * s < 0 ? 3 : 0)]], 0.66)
      before(p, q => q.ellipse(x, 36 + d, 33, 31, fur(x, 36 + d, 33, 31)))
      for (const u of [-1, 1]) leg([[x + u * 13, 64 + d], [x + u * 16, 78], [x + u * 16, foot - 4 - (u * s > 0 ? 3 : 0)]], u > 0 ? 0.86 : 1, 15)
      fringe([[x - 35, 50 + d], [x - 22, 66 + d], [x, 69 + d], [x + 22, 66 + d], [x + 35, 50 + d]], 14)
      before(p, q => q.ellipse(x, 52 + d, 27, 20, fur(x, 50 + d, 27, 20)))
      for (let i = 0; i < 7; i++) { const u = x - 24 + i * 8, y = [30, 22, 30, 20, 28, 22, 30][i] + d; lock(u, y, i - 3 + w * 0.4, i % 2 ? warm : wool) }
      before(p, q => rope(q, [[x, 42 + d], [x + 2, 54 + d], [x + w * 2, 66 + d]], 4.5, 3, deep)); before(p, q => rope(q, [[x + w * 2, 64 + d], [x + w * 2.6, 72 + d], [x + w * 3, 80 + d]], 8, 1.5, warm)); return
    }
    for (const u of [-1, 1]) leg([[x + u * 19, 64 + d], [x + u * 20, 78], [x + u * 20, foot - 6 - (u * s < 0 ? 2 : 0)]], 0.55, 11)
    before(p, q => q.poly(curve([[x - 36, 60 + d], [x - 39, 42 + d], [x - 31, 20 + d], [x - 12, 5 + d], [x + 10, 5 + d], [x + 29, 18 + d], [x + 38, 40 + d], [x + 36, 60 + d], [x + 18, 70 + d], [x - 18, 70 + d]], 6), fur(x, 38 + d, 39, 34)))
    for (const u of [-1, 1]) leg([[x + u * 27, 66 + d], [x + u * 33, 77], [x + u * 36, foot - 4 - (u * s > 0 ? 4 : 0)]], u > 0 ? 0.85 : 1, 15)
    for (const u of [-1, 1]) fringe([[x + u * 40, 46 + d], [x + u * 35, 58 + d], [x + u * 24, 64 + d], [x + u * 12, 66 + d]], 15, u > 0 ? 0.88 : 1, u * 2)
    for (let i = 0; i < 9; i++) { const u = (i - 4) * 7, y = [34, 24, 18, 12, 18, 12, 18, 24, 34][i] + d; lock(x + u, y, u * 0.16 + w * 0.4, i % 2 ? warm : wool) }
    for (const u of [-1, 1]) { before(p, q => { q.poly(curve([[x + u * 10, hy - 2], [x + u * 19, hy - 3], [x + u * 31, hy + 4 + w * u], [x + u * 20, hy + 8], [x + u * 10, hy + 5]], 5), lit(ear, u > 0 ? 0.85 : 1)); q.line(x + u * 14, hy + 2, x + u * 25, hy + 4 + w * u, deep, 2) }); curl([[x + u * 8, hy - 7], [x + u * 23, hy - 5], [x + u * 39, hy - 13], [x + u * 44, hy - 30], [x + u * 33, hy - 39], [x + u * 22, hy - 32]], 11, u > 0 ? 0.9 : 1) }
    fringe([[x - 9, hy + 24], [x, hy + 28], [x + 9, hy + 24]], 9)
    before(p, q => {
      q.poly(curve([[x - 13, hy - 7], [x - 6, hy - 13], [x + 6, hy - 13], [x + 13, hy - 7], [x + 12, hy + 6], [x + 9, hy + 16], [x + 11, hy + 25], [x + 6, hy + 31], [x - 6, hy + 31], [x - 11, hy + 25], [x - 9, hy + 16], [x - 12, hy + 6]], 4), (u, v) => { const m = mottle(x, hy, u, v); return Math.abs(u - x) < 7 && v < hy + 15 && m ? m : round(x, hy + 8, 13, 24, pale, hide, gray)(u, v) })
      for (const u of [-1, 1]) { const l = u < 0 ? x - 12 : x + 7; q.rect(l, hy + 1, 5, 4, pit); q.rect(u < 0 ? l + 2 : l + 1, hy + 2, 2, 2, hex('#ffc34a')); q.line(x + u * 12, hy - 2, x + u * 6, hy + 1, deep, 2); q.ellipse(x + u * 5, hy + 22, 2.6, 2.8, INK) } q.line(x - 7, hy + 28, x + 7, hy + 28, pit)
    })
    for (const u of [-1, 1]) curl([[x + u * 9, hy + 27], [x + u * 18, hy + 27], [x + u * 22, hy + 17], [x + u * 16, hy + 11], [x + u * 12, hy + 16]], 5.5, u > 0 ? 0.9 : 1, 4)
  } },
} satisfies Record<string, Beast>
