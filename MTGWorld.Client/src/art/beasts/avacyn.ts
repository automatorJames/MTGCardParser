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
/** A wing of skin: from the shoulder to the wrist, and ribs from there to the tips, the skin hung slack between. */
const bat = (p: Pixels, root: Pt, wrist: Pt, tips: Pt[], skin: RGB, rib: RGB) => before(p, q => {
  const slack = (t: Pt, n: Pt): Pt => [(t[0] + n[0]) * 0.42 + wrist[0] * 0.16, (t[1] + n[1]) * 0.42 + wrist[1] * 0.16], rim: Pt[] = [root, wrist]
  tips.forEach((t, i) => rim.push(t, slack(t, tips[i + 1] ?? root)))
  q.poly(rim, skin); tips.forEach((t, i) => { const n = tips[i + 1]; if (n) q.poly([wrist, slack(t, n), n], lit(skin, 0.8)) })
  for (const t of tips) bar(q, wrist, t, 2.6, rib, 1)
  bar(q, root, wrist, 4, rib, 3.4); bar(q, wrist, [wrist[0], wrist[1] - 5], 3, lit(rib, 1.3), 0.8)
})
/** A woman's face on an oval head: straight on, or in profile to the right. */
const face = (q: Pixels, x: number, y: number, side: boolean, skin: RGB, lo: RGB, lid: RGB, eye: RGB, lip: RGB, soft = false) => {
  if (side) {
    q.ellipse(x, y, 7, 8, skin); q.poly([[x + 4, y - 2], [x + 9, y + 2], [x + 7, y + 3], [x + 7, y + 6], [x + 3, y + 9], [x - 3, y + 7]], skin)
    q.rect(x, y - 2, 6, 1, lid); q.rect(x + 1, y - 1, 2, 2, eye); q.rect(x + 3, y - 1, 2, 2, lid); q.rect(x + 5, y + 6, 3, 1, lip); if (soft) { q.set(x + 4, y + 5, lip); q.rect(x + 2, y + 3, 3, 1, mix(skin, lip, 0.4)) } return
  }
  q.ellipse(x, y, 7.5, 8, skin); q.poly([[x - 6, y + 3], [x + 6, y + 3], [x + 1.5, y + 10], [x - 1.5, y + 10]], skin); q.poly([[x + 5, y - 3], [x + 8, y - 1], [x + 6, y + 4], [x + 3, y + 8]], lo)
  if (soft) { for (const l of [x - 6, x + 2]) { q.rect(l, y, 4, 1, lid); q.rect(l, y + 1, 4, 2, eye); q.rect(l + 1, y + 1, 2, 2, hex('#2f7f86')); q.rect(l + 1, y + 1, 1, 1, lid); q.rect(l, y + 4, 3, 1, mix(skin, lip, 0.35)); q.rect(l, y - 3, 4, 1, lo) } q.rect(x - 2, y + 7, 4, 1, lip); q.set(x - 3, y + 6, lip); q.set(x + 2, y + 6, lip); q.rect(x - 1, y + 4, 1, 1, lo); return }
  for (const u of [-1, 1]) { const l = u < 0 ? x - 5 : x + 1; q.rect(l, y - 1, 4, 1, lid); q.rect(l, y, 4, 2, eye); q.rect(l + 1, y, 2, 2, lid); q.set(u < 0 ? l - 1 : l + 4, y - 2, lid) }
  q.rect(x, y + 3, 1, 1, lo); q.rect(x - 2, y + 6, 4, 1, lip)
}

/** Avacyn Restored. */
export const AVACYN = {
  /** The archangel of Innistrad: white hair streaming behind her, black leather and a long black skirt torn by the wind, silver chevrons at her hip, great ash-gray wings with the sun in their tips, and her spear of two shining points thrust up before her. */
  avacyn: { w: 120, h: 96, body: 43, flies: true, glow: 0.14, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, M = (u: number, y: number): Pt => [60 + e * u, y], a = (step * Math.PI) / 2, up = [0, 4, 1, -5][step % 4], w = [0, 1.5, 0, -1.5][step % 4], s = legs(step)
    const black = hex('#2b2b36'), sheen = hex('#626779'), pit = hex('#15151c'), cloth = hex('#22242c'), fold = hex('#3d4250'), silver = hex('#c3c8d2'), skin = hex('#f0d6c2'), shade = hex('#c39f8e'), hair = hex('#f6f0e2'), dusk = hex('#c2b49c'), gray = hex('#77705f'), sun = hex('#f3d587'), light = hex('#fffbe4')
    const plume = (k: number) => (t: number, i: number): RGB => lit(t < 0.45 ? gray : t < 0.72 ? mix(gray, sun, (t - 0.45) * 2.4) : sun, k * (i % 2 ? 1 : 0.9))
    const wings = (near: boolean, far: boolean) => {
      if (far) wing(p, [M(4, 38), M(17, 24 - up), M(34, 18 - up)], [M(55, 22 - up), M(56, 43 - up), M(47, 59 - up * 0.5), M(32, 64), M(12, 54)], plume(0.95), hex('#6a6456'), hex('#948b76'))
      if (near) wing(p, [M(-5, 36), M(-18, 17 - up), M(-35, 11 - up)], [M(-56, 14 - up), M(-55, 36 - up), M(-48, 53 - up * 0.5), M(-32, 58), M(-12, 52)], plume(1.05), hex('#6f6959'), hex('#a0967f'))
    }
    const mane = (at: Pt[][], wide = 5) => before(p, q => at.forEach((c, i) => { const way = c.map(([x, y], j): Pt => [x + Math.cos(a + i * 2) * j * 0.5, y + Math.sin(a + i * 1.7 + j) * j * 0.9]); rope(q, way.map(([x, y]): Pt => [x, y + 1.6]), wide, 1, dusk); rope(q, way, wide - 1, 0.8, i % 2 ? hair : lit(hair, 0.94)) }))
    // Two long points side by side on a hooked ring: light made into a spear.
    const spear = (butt: Pt, neck: Pt) => before(p, q => {
      const l = Math.hypot(neck[0] - butt[0], neck[1] - butt[1]), dx = (neck[0] - butt[0]) / l, dy = (neck[1] - butt[1]) / l, at = (f: number, v: number): Pt => [neck[0] + dx * f - dy * v, neck[1] + dy * f + dx * v]
      bar(q, butt, neck, 2.8, silver); bar(q, [butt[0], butt[1] - 0.6], [neck[0], neck[1] - 0.6], 1.2, WHITE)
      for (const u of [-1, 1]) { q.poly([at(3, u * 1), at(5, u * 7.5), at(27, u * 3.4), at(9, u * 1)], light); q.poly([at(5, u * 4), at(6, u * 7.5), at(27, u * 3.4)], u > 0 ? hex('#e6d9a4') : light); rope(q, [at(1, u * 2), at(0, u * 6), at(4, u * 9)], 3.4, 1, light) }
      q.ellipse(...at(2, 0), 4, 4, light); q.ellipse(...at(2, 0), 1.6, 1.6, hex('#8d7f56'))
    })
    const leather = (x: number, y: number, rx: number, ry: number) => round(x, y, rx, ry, sheen, black, pit)
    const boot = (at: Pt[], k = 1) => before(p, q => { limb(q, at, 8.6, (x, y) => lit(leather(at[1][0] + 1, at[1][1] + 2, 8, 13)(x, y), k), 5); const [x, y] = at[2]; q.poly([[x - 2.5, y - 2], [x + 2.5, y - 2], [x + e * 4 + 1, y + 4], [x - 1, y + 4]], lit(black, k)); q.ellipse(at[1][0], at[1][1], 2.6, 2.6, lit(sheen, k)) })
    // The skirt, cut in long tails that fly out behind.
    const tail = (rim: Pt[]) => before(p, q => { q.poly(rim, (x, y) => (Math.sin((x * 0.9 + y * 0.35 + w) * 0.55) > 0.72 ? fold : cloth)) })
    const sleeve = (at: Pt[], open: boolean, k = 1) => { before(p, q => { const [m, h] = [at[1], at[2]]; limb(q, at, 7, (x, y) => lit(leather(m[0], m[1], 9, 8)(x, y), k), 6); if (open) q.poly([[m[0] - 4, m[1] - 2], [m[0] + 4, m[1]], [h[0] + 6, h[1] + 1], [h[0], h[1] + 5], [h[0] - 7, h[1] + 2]], lit(fold, k)); q.ellipse(at[0][0], at[0][1], 5.5, 5, (x, y) => lit(leather(at[0][0], at[0][1], 5, 5)(x, y), k)); q.rect(at[0][0] - 4, at[0][1] + 2, 8, 1, lit(silver, 0.55 * k)) }) }
    const fist = (x: number, y: number) => before(p, q => { q.ellipse(x, y, 3.8, 3.4, leather(x, y, 4, 4)); q.rect(x - 2, y - 1, 4, 1, sheen) })
    if (side) {
      wing(p, [[58, 37], [54, 18 - up], [44, 11 - up]], [[32, 7 - up * 0.3], [21, 19 - up], [18, 34 - up], [28, 46], [46, 50]], plume(0.72), hex('#5a5549'), hex('#7d7564'))
      const hx = 66, hy = 24 + w * 0.5
      tail([[56, 56], [64, 58], [58, 70], [44, 84 + w], [28, 90 - w], [32, 80], [18, 82 + w], [30, 70], [44, 62]])
      boot([[60, 58], [54 + s * 2, 70], [42 + s * 2, 82]], 0.72)
      boot([[63, 58], [63 - s * 2, 73], [53 - s * 2, 89]])
      tail([[56, 55], [66, 56], [61, 66], [54, 78 - w], [40, 92], [44, 80], [32, 78 + w], [46, 66]])
      sleeve([[66, 41], [75, 47], [85, 41 + w * 0.5]], false, 0.75)
      before(p, q => { q.poly([[57, 37], [69, 37], [71, 45], [67, 52], [68, 58], [55, 58], [57, 50]], leather(63, 46, 9, 13)); q.ellipse(67, 43, 4.5, 4.5, leather(67, 43, 5, 5)); for (const y of [50, 53]) q.line(58, y - 2, 67, y, sheen); q.poly([[56, 55], [62, 59], [69, 56], [69, 59], [62, 62], [55, 58]], silver) })
      before(p, q => { q.rect(hx - 4, 31, 6, 7, black); face(q, hx, hy, true, skin, shade, hex('#35242c'), hex('#dfe6ec'), hex('#8e4f54')); q.ellipse(hx - 3, hy - 5, 8, 5.5, hair); q.poly([[hx - 10, hy - 4], [hx, hy - 4], [hx - 2, hy + 4], [hx - 5, hy + 9], [hx - 9, hy + 8]], hair) })
      spear([64, 62 + w], [90, 33 + w])
      wing(p, [[60, 39], [48, 20 - up], [34, 12 - up]], [[11, 13 - up], [7, 33 - up], [12, 50 - up * 0.5], [28, 60], [50, 54]], plume(1.05), hex('#6f6959'), hex('#a0967f'))
      mane([[[60, 30], [50, 39], [40, 43], [31, 52]], [[59, 26], [47, 33], [35, 36], [20, 44]], [[59, 22], [46, 26], [32, 31], [14, 31]], [[60, 19], [46, 18], [32, 23], [15, 19]], [[62, 17], [50, 12], [38, 15], [24, 10]]], 8)
      sleeve([[61, 41], [69, 51], [80, 45 + w]], false); fist(81, 44 + w); return
    }
    if (!back) wings(true, true)
    const hx = M(-1, 0)[0], hy = 24 + w * 0.5
    const strands: Pt[][] = [[M(-2, 29), M(-10, 37), M(-20, 42), M(-29, 52)], [M(-4, 25), M(-14, 32), M(-27, 36), M(-40, 45)], [M(-4, 22), M(-16, 26), M(-29, 31), M(-46, 33)], [M(-4, 19), M(-16, 19), M(-30, 24), M(-47, 21)], [M(-3, 17), M(-14, 13), M(-26, 16), M(-38, 11)]]
    const bodice = () => before(p, q => { q.poly([M(-10, 37), M(9, 37), M(9, 46), M(6, 52), M(8, 59), M(-9, 59), M(-7, 52), M(-11, 46)], leather(M(-1, 0)[0], 46, 11, 13)); if (back) { q.rect(hx - 1, 39, 2, 18, sheen); return }
      for (const u of [-5, 4]) q.ellipse(...M(u, 43), 5, 4.5, leather(M(u, 0)[0], 43, 5, 5)); q.line(...M(-1, 40), ...M(-1, 52), sheen); for (const y of [49, 52]) { q.line(...M(-7, y - 1), ...M(-1, y + 1), sheen); q.line(...M(5, y - 1), ...M(-1, y + 1), sheen) } })
    const belt = () => before(p, q => { for (const y of [55, 59]) { bar(q, M(-10, y), M(-1, y + 5), 2.4, silver); bar(q, M(-1, y + 5), M(8, y), 2.4, lit(silver, 0.75)) } })
    tail([M(-8, 57), M(2, 60), M(-2, 70), M(-12, 82), M(-24, 90 + w), M(-23, 83), M(-38, 86 - w), M(-33, 79), M(-50, 75 + w), M(-37, 70), M(-22, 64)])
    boot([M(4, 58), M(5 + s, 72), M(-3 + s, 88)], 0.78); boot([M(-5, 58), M(-8 - s, 71), M(-18 - s, 84)])
    tail([M(0, 58), M(9, 57), M(12, 68), M(16, 78), M(23 + w, 90), M(15, 88), M(11 + w, 94), M(6, 88), M(0, 93), M(2, 78)])
    if (back) tail([M(-9, 57), M(9, 57), M(7, 72), M(0 + w, 90), M(-10, 84), M(-20 + w, 88), M(-14, 72)])
    if (back) { spear(M(6, 60 + w), M(30, 31 + w)); sleeve([M(9, 41), M(16, 48), M(23, 40 + w)], false); fist(...M(24, 39 + w)) }
    sleeve([M(-10, 41), M(-16, 50), M(-20, 58 - w)], true, 0.9); before(p, q => q.ellipse(...M(-20, 61 - w), 3, 3, black))
    bodice(); if (!back) belt()
    if (back) { wings(true, true); before(p, q => { q.ellipse(hx, hy, 8.5, 9, hair); q.rect(hx - 4, hy - 4, 1, 9, dusk); q.rect(hx + 2, hy - 5, 1, 11, dusk) }); mane([[M(3, 20), M(0, 34), M(-7, 44), M(-12, 56)], [M(0, 20), M(-5, 34), M(-14, 42), M(-22, 54)], ...strands], 8); return }
    mane(strands, 8)
    before(p, q => { q.rect(hx - 3, 31, 6, 7, black); q.rect(hx - 4, 36, 8, 2, sheen); face(q, hx, hy, false, skin, shade, hex('#35242c'), hex('#dfe6ec'), hex('#8e4f54')); q.ellipse(hx, hy - 6, 8.5, 4.6, hair); q.poly([[hx - 9, hy - 6], [hx - 3, hy - 6], [hx - 7, hy + 3], [hx - 8, hy + 12], [hx - 11, hy + 4]], hair); q.poly([[hx + 1, hy - 6], [hx + 9, hy - 6], [hx + 9, hy + 3], [hx + 7, hy + 6], [hx + 6.5, hy - 1]], dusk); q.rect(hx, hy - 10, 1, 5, dusk) })
    spear(M(4, 64 + w), M(31, 31 + w)); sleeve([M(9, 41), M(15, 49), M(23, 42 + w)], false); fist(...M(24, 39 + w))
  }, spark(p, view, step) {
    if (view === 'back') return
    const w = [0, 1.5, 0, -1.5][step % 4], x0 = view === 'side' ? 97 : 98, y0 = (view === 'side' ? 24 : 22) + w
    for (let i = 0; i < 6; i++) { const x = x0 + (chance(i + step * 7) * 22 - 6), y = y0 - chance(i * 3 + step * 5) * 18 + 4; p.set(x, y, WHITE); if (i < 2) for (const [u, v] of [[1, 0], [-1, 0], [0, 1], [0, -1]]) p.set(x + u, y + v, hex('#fff0b0')) }
  } },
  /** The demon of the Helvault: a giant of bare muscle the color of old ivory, horns like two great black crescents about his scowl, red fire on his brow and black smoke behind it, arms that end in black spiked hooks, a belt of thorns over black rags, and wings of skin, one pale and one dark. */
  griselbrand: { w: 128, h: 106, body: 42, flies: true, glow: 0.08, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, M = (u: number, y: number): Pt => [64 + e * u, y], up = [0, 4, 1, -4][step % 4], w = [0, 1, 0, -1][step % 4], s = legs(step), d = sink(step), foot = 104
    const skin = hex('#bd9a70'), hi = hex('#e6cfa4'), lo = hex('#7c5a42'), line = hex('#694a38'), dark = hex('#372a2c'), gleam = hex('#7a5f58'), pit = hex('#1c1517'), rag = hex('#241e22'), hem = hex('#3e3338'), horn = hex('#46292b'), shine = hex('#a06f60'), pale = hex('#b3a384'), dim = hex('#5b4b43')
    const flesh = (x: number, y: number, rx: number, ry: number, k = 1): Fill => (u, v) => lit(round(x, y, rx, ry, hi, skin, lo)(u, v), k), shell = (x: number, y: number, rx: number, ry: number, k = 1): Fill => (u, v) => lit(round(x, y, rx, ry, gleam, dark, pit)(u, v), k)
    const wings = () => {
      bat(p, M(12, 40), M(36, 11 - up), [M(60, 19 - up), M(60, 40 - up), M(52, 58 - up * 0.5), M(32, 60)], dim, hex('#3b2e2b'))
      bat(p, M(-12, 40), M(-36, 11 - up), [M(-60, 19 - up), M(-60, 40 - up), M(-52, 58 - up * 0.5), M(-32, 60)], pale, hex('#5a4a3e'))
    }
    const thorn = (q: Pixels, [x, y]: Pt, dx: number, dy: number, k = 1) => { bar(q, [x, y], [x + dx, y + dy], 4, lit(dark, k), 0.6); q.line(x, y - 1, x + dx * 0.7, y + dy * 0.7 - 1, lit(gleam, k)) }
    // A horn: out from the cheek, round and up, and in again over the brow.
    const crescent = (at: Pt[], wide = 10) => before(p, q => { rope(q, at, wide, 2, (_, i) => (i % 6 < 1 ? lit(horn, 0.62) : horn)); rope(q, at.map(([x, y]): Pt => [x - 1.5, y - 1.5]), wide * 0.28, 0.8, (_, i) => (i % 6 < 1 ? horn : shine)) })
    // An arm: flesh to the elbow, and from there a black hooked thing.
    const arm = (at: Pt[], o: number, k = 1, scythe = false) => {
      before(p, q => { if (scythe) { rope(q, [[at[1][0] - o * 2, at[1][1] - 4], [at[1][0] + o * 9, at[1][1] - 9], [at[1][0] + o * 9, at[1][1] - 17]], 5, 0.8, lit(dark, k)); rope(q, [[at[1][0] + o * 4, at[1][1] + 4], [at[1][0] + o * 12, at[1][1] + 8], [at[2][0] + o * 11, at[2][1] - 4], [at[2][0] + o * 6, at[2][1] + 6]], 7, 1, lit(gleam, k * 0.8)) } for (const t of [0.15, 0.5, 0.85]) thorn(q, [at[1][0] + (at[2][0] - at[1][0]) * t, at[1][1] + (at[2][1] - at[1][1]) * t], o * 9, -5, k)
        limb(q, [at[1], at[2]], 11, shell((at[1][0] + at[2][0]) / 2, (at[1][1] + at[2][1]) / 2, 9, 16, k), 14) })
      before(p, q => { limb(q, [at[0], at[1]], 14, flesh(at[0][0], at[0][1] + 5, 10, 14, k), 10.5); const [x, y] = at[1]; q.poly([[x - 6, y + 4], [x - 3, y - 5], [x, y + 1], [x + 3, y - 4], [x + 6, y + 4]], lit(dark, k)) })
      const [x, y] = at[2]; before(p, q => { rope(q, [[x + o * 4, y + 2], [x + o * 3, y + 10], [x - o * 6, y + 13]], 8, 1, lit(dark, k)); rope(q, [[x - o * 1, y + 2], [x - o * 4, y + 7], [x - o * 10, y + 5]], 6, 1, lit(gleam, k)); q.ellipse(x, y + 1, 7, 6, shell(x, y + 1, 7, 6, k)); for (const v of [-3, 1]) q.rect(x - 3, y + v, 6, 1, lit(gleam, k)) })
    }
    const leg = (at: Pt[], dir: number, k = 1) => before(p, q => { limb(q, at, 15, flesh(at[1][0], at[1][1], 9, 18, k), 9); const [x, y] = at[2]; q.poly([[x - 5, y - 3], [x + 5, y - 3], [x + 6 + dir * 3, y + 5], [x - 6 + dir * 3, y + 5]], lit(dark, k)); for (const u of [-3, 1, 5]) q.rect(x + u + dir * 3 - 1, y + 3, 2, 2, lit(gleam, k)) })
    const rags = (x0: number, x1: number, y: number, long: number, lean = 0) => before(p, q => { const at: Pt[] = [[x0, y], [x1, y]], n = 10; for (let i = 0; i <= n; i++) at.push([x1 + 7 - ((x1 - x0 + 14) * i) / n + lean + w, y + long + (i % 2 ? -7 : chance(i) * 5)]); q.poly(at, (x, v) => (Math.sin(x * 0.9 + v * 0.08) > 0.55 ? hem : rag)) })
    const belt = (x0: number, x1: number, y: number) => before(p, q => { for (const r of [0, 5]) { q.rect(x0, y + r, x1 - x0, 4, (x, v) => ((x + r) % 5 < 1 ? pit : v === y + r ? gleam : dark)); for (const [x, o] of [[x0, -1], [x1, 1]]) thorn(q, [x, y + r + 2], o * 5, -4) } })
    if (side) {
      bat(p, [56, 42], [46, 11 - up], [[25, 13 - up], [15, 29 - up], [22, 46], [42, 56]], lit(dim, 0.85), hex('#332825'))
      const hx = 80, hy = 28 + d
      arm([[72, 46 + d], [85, 55 + d - s], [96, 69 + d - s * 2]], 1, 0.68)
      leg([[62, 72 + d], [70 + s * 6, 84], [64 + s * 10, foot - 5 - (s < 0 ? 2 : 0)]], 1, 0.68)
      leg([[60, 72 + d], [64 - s * 6, 84], [56 - s * 10, foot - 5 - (s > 0 ? 2 : 0)]], 1)
      rags(49, 72, 70 + d, 24, -6)
      before(p, q => { q.poly([[54, 37 + d], [68, 32 + d], [80, 40 + d], [82, 51 + d], [74, 60 + d], [73, 70 + d], [51, 70 + d], [50, 52 + d]], flesh(66, 50 + d, 16, 20)); q.line(69, 56 + d, 80, 53 + d, line); for (const y of [61, 66]) q.line(65, y + d, 73, y + d, line) })
      belt(50, 74, 66 + d)
      crescent([[hx + 1, hy + 6], [hx + 5, hy + 7], [hx + 10, hy - 4], [hx + 6, hy - 16], [hx - 1, hy - 19]].map(([x, y]): Pt => [x + 1, y - 1]), 6)
      before(p, q => { limb(q, [[72, 40 + d], [hx - 2, hy + 4]], 12, flesh(74, 36 + d, 8, 10)); q.ellipse(hx, hy, 9, 10, flesh(hx, hy, 9, 10)); q.poly([[hx + 5, hy - 4], [hx + 12, hy + 2], [hx + 9, hy + 4], [hx + 10, hy + 8], [hx + 5, hy + 12], [hx - 1, hy + 9]], skin); q.poly([[hx + 1, hy - 4], [hx + 10, hy - 2], [hx + 10, hy], [hx + 2, hy - 1]], line); q.rect(hx + 5, hy, 3, 2, hex('#ffb13a')); q.rect(hx + 5, hy + 7, 5, 1, pit); q.ellipse(hx - 2, hy - 6, 8, 5, dark) })
      crescent([[hx - 3, hy + 3], [hx - 7, hy + 12], [hx - 18, hy + 9], [hx - 21, hy - 6], [hx - 11, hy - 18]], 12)
      bat(p, [58, 43], [38, 12 - up], [[13, 19 - up], [5, 38 - up], [12, 56 - up * 0.5], [34, 62]], pale, hex('#5a4a3e'))
      arm([[64, 45 + d], [72, 60 + d + s], [82, 78 + d + s * 2]], -1); return
    }
    if (!back) wings()
    const x = M(0, 0)[0], hy = 28 + d
    for (const u of [-1, 1]) leg([M(u * 8, 70 + d), M(u * 11, 84), M(u * 12, foot - 5 - (u * s > 0 ? 3 : 0))], e * u * 0.6, u > 0 ? 0.8 : 1)
    rags(x - 14, x + 14, 70 + d, 23)
    if (back) for (const u of [-1, 1]) arm([M(u * 23, 46 + d), M(u * 32, 61 + d), M(u * 38, 78 + d - u * s * 2)], e * u, u > 0 ? 0.78 : 1, u > 0)
    before(p, q => { const at: Pt[] = [[-8, 34], [8, 34], [24, 39], [27, 49], [18, 59], [14, 70], [-14, 70], [-18, 59], [-27, 49], [-24, 39]].map(([u, y]) => [x + u, y + d]); q.poly(at, flesh(x, 50 + d, 27, 22))
      if (back) { q.rect(x - 1, 40 + d, 2, 28, line); for (const u of [-1, 1]) { q.line(x + u * 5, 42 + d, x + u * 15, 47 + d, line); q.line(x + u * 15, 47 + d, x + u * 6, 57 + d, line) } return }
      for (const u of [-1, 1]) { q.ellipse(x + u * 10, 48 + d, 10, 6.5, flesh(x + u * 10, 48 + d, 10, 7, u > 0 ? 0.9 : 1)); q.line(x + u * 2, 55 + d, x + u * 15, 54 + d, line); q.line(x + u * 15, 54 + d, x + u * 19, 50 + d, line); q.line(x + u * 10, 58 + d, x + u * 8, 66 + d, line) } q.rect(x - 1, 44 + d, 1, 22, line); for (const y of [60, 64]) q.rect(x - 6, y + d, 12, 1, line) })
    before(p, q => { for (const u of [-1, 1]) for (const k of [0, 1]) thorn(q, M(u * (17 + k * 7), 40 + d + k * 2), e * u * (3 + k * 2), -8) })
    belt(x - 15, x + 15, 66 + d)
    if (!back) for (const u of [-1, 1]) arm([M(u * 24, 46 + d), M(u * 33, 61 + d), M(u * 39, 79 + d - u * s * 2)], u, u > 0 ? 0.84 : 1, u > 0)
    if (back) wings()
    const horns = () => { for (const u of [-1, 1]) crescent([[8, 4], [14, 12], [24, 9], [27, -6], [17, -18]].map(([m, n]): Pt => [x + u * m, hy + n]), 12) }
    horns()
    before(p, q => { q.ellipse(x, hy, 10, 11.5, flesh(x, hy, 10, 11)); if (back) { q.ellipse(x, hy - 2, 9.5, 10, dark); q.rect(x - 1, hy - 10, 2, 14, gleam); return }
      q.ellipse(x, hy - 8, 9, 4.5, dark); q.poly([[x - 8, hy - 4], [x, hy], [x + 8, hy - 4], [x + 8, hy - 1], [x, hy + 2], [x - 8, hy - 1]], line); for (const u of [-1, 1]) { q.rect(u < 0 ? x - 6 : x + 3, hy, 3, 2, hex('#ffb13a')); q.line(x + u * 4, hy + 4, x + u * 6, hy + 8, line) } q.poly([[x - 1.5, hy], [x + 1.5, hy], [x + 2.5, hy + 5], [x - 2.5, hy + 5]], hi); q.rect(x - 4, hy + 7, 8, 1, pit); q.rect(x - 5, hy + 8, 1, 1, pit); q.rect(x + 4, hy + 8, 1, 1, pit) })
  }, spark(p, view, step) {
    // Black smoke, torn to shreds.
    const sx = view === 'side' ? 74 : 64
    for (let i = 0; i < 9; i++) { const o = view === 'side' ? -1 : i % 2 ? 1 : -1, far = ((i * 5 + step * 3) % 14) + 2, u = sx + o * (far * 0.9 + 2), v = 18 - far * 0.9 - chance(i) * 5; p.line(u, v, u + o * 3, v - 1 - (i % 3), hex('#1f1722'), far < 9 ? 2 : 1); if (i % 3 === 0) p.set(u + o * 5, v - 4, hex('#1f1722')) }
    if (view === 'back') return
    const x = view === 'side' ? 86 : 64, y = 22 + sink(step), h = [10, 13, 11, 14][step % 4], lean = [-2, 1, 2, -1][step % 4]
    p.poly([[x - 4, y], [x, y + 4], [x + 4, y], [x + 3, y - h * 0.5], [x + lean, y - h], [x - 3, y - h * 0.4]], hex('#e0311f')); p.poly([[x - 2, y], [x, y + 3], [x + 2, y], [x + lean * 0.5, y - h * 0.6]], hex('#ff8a4a')); p.ellipse(x, y + 0.5, 1.5, 2, hex('#ffe6b8'))
    p.set(x + lean * 2, y - h - 2, hex('#ff8a4a')); p.set(x - lean * 2, y - h + 1, hex('#e0311f'))
  } },
  /** A kind angel with copper-gold hair blown far out above her, a pale blue gown of ruffles and lace with a train like a cloud, teal ribbons at her throat and wrists, hands held open, and wide wings of cream going to brown. */
  restorationAngel: { w: 120, h: 96, body: 43, flies: true, glow: 0.1, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, M = (u: number, y: number): Pt => [60 + e * u, y], a = (step * Math.PI) / 2, up = [0, 5, 1, -5][step % 4], w = [0, 1.5, 0, -1.5][step % 4], s = legs(step)
    const blue = hex('#a5c8e6'), pale = hex('#e2f1fa'), deep = hex('#6b90ba'), skin = hex('#f3cdaa'), shade = hex('#c98f70'), gold = hex('#dc9440'), glint = hex('#ffd98c'), rust = hex('#a3592a'), teal = hex('#3fb0a8'), cream = hex('#efe4cc'), tan = hex('#bb9c70'), brown = hex('#5f462f')
    const plume = (k: number) => (t: number, i: number): RGB => lit(t < 0.55 ? mix(cream, tan, t) : t < 0.84 ? mix(tan, brown, (t - 0.55) * 1.6) : brown, k * (i % 2 ? 1 : 0.92))
    const wings = () => {
      wing(p, [M(4, 38), M(18, 24 - up), M(36, 19 - up)], [M(55, 23 - up), M(55, 38 - up), M(46, 50 - up * 0.5), M(30, 58), M(12, 54)], plume(0.95), lit(cream, 0.88), cream)
      wing(p, [M(-5, 38), M(-16, 16 - up), M(-32, 10 - up)], [M(-54, 12 - up), M(-56, 32 - up), M(-50, 52 - up * 0.5), M(-34, 64), M(-12, 56)], plume(1.03), lit(cream, 0.9), hex('#fff6e2'))
    }
    // The hair: one great banner of it, in long locks.
    const banner = (at: Pt[][]) => before(p, q => at.forEach((c, i) => { const way = c.map(([x, y], j): Pt => [x, y + Math.sin(a + i * 0.9 + j) * j * 0.8]); const fine = curve(way, 8), m = fine.length; rope(q, way, 9, 1, i % 3 === 0 ? gold : i % 3 === 1 ? lit(gold, 1.16) : lit(gold, 0.86)); fine.forEach(([x, y], j) => { const t = j / m; if (t > 0.08 && t < 0.72) { q.rect(x, y - 3 + t * 3, 2, 1, i % 2 ? glint : lit(gold, 1.3)); q.rect(x, y + 3 - t * 3, 2, 1, rust) } }) }))
    const silk = (x: number, wide: number): Fill => (u, v) => { const t = (u - x) / wide, k = Math.sin(u * 0.62 + v * 0.07 * (t > 0 ? -1 : 1) + w * 0.4); return k > 0.62 ? pale : k < -0.72 || t > 0.85 ? deep : blue }
    const frill = (q: Pixels, at: Pt[], r: number) => { curve(at, 3).forEach(([x, y], i) => q.ellipse(x, y + (i % 2), r, r * 0.9, i % 2 ? pale : hex('#c6def0'))) }
    // The train, thin as cloud, with a hem of lace.
    const train = (rim: Pt[], hem: Pt[]) => before(p, q => { q.poly([...curve(rim, 8), ...curve(hem, 8)], (x, y) => { const k = Math.sin(Math.atan2(y - rim[0][1] + 6, Math.abs(x - rim[0][0]) + 4) * 17 + Math.abs(x - rim[0][0]) * 0.05 + w * 0.4); return k > 0.35 ? hex('#f6fbff') : k < -0.75 ? hex('#b4cfe4') : hex('#dcebf5') }); curve(hem, 4).forEach(([x, y], i) => q.ellipse(x, y, 1.8, 1.8, i % 2 ? blue : pale)) })
    const gown = (x: number, y: number, l: number, r: number) => before(p, q => { q.poly(curve([[x - 8, y], [x + 8, y], [x + 13, y + 14], [r, 88], [x + 4, 93], [x - 6, 91], [l, 93], [x - 13, y + 14]], 5), silk(x, r - x)); frill(q, [[l + 1, 91], [x - 6, 89], [x + 4, 91], [r - 1, 87]], 2.4) })
    const arm = (at: Pt[], o: number, k = 1) => before(p, q => { limb(q, at, 5.6, (x, y) => lit(round(at[1][0], at[1][1], 8, 8, hex('#ffe6cc'), skin, shade)(x, y), k), 4); const [x, y] = at[2]; q.ellipse(x + o, y, 3.4, 2.4, lit(skin, k)); for (const [u, v] of [[4, -3], [6, -1], [5, 1]]) q.line(x + o, y, x + o * u, y + v, lit(skin, k)); q.rect(x - o * 2 - 1, y - 3, 3, 6, teal); q.line(x - o * 2, y + 3, x - o * 3 + w, y + 9, teal, 2) })
    const bodice = (x: number, half: number) => before(p, q => { q.poly([[x - half + 1, 41], [x + half - 1, 41], [x + half, 47], [x + half - 2, 54], [x + half - 1, 59], [x - half + 1, 59], [x - half + 2, 54], [x - half, 47]], round(x, 49, half, 11, pale, blue, deep)) })
    const choker = (q: Pixels, x: number) => { q.rect(x - 3, 33, 6, 8, skin); q.rect(x - 4, 36, 8, 2, teal); q.line(x + 3, 37, x + 9, 40 + w, teal, 2); q.line(x - 3, 37, x - 8, 41 - w, hex('#7fd6cc'), 1) }
    const lid = hex('#5a3328'), iris = hex('#e9f3f4'), lip = hex('#c0605a')
    if (side) {
      wing(p, [[56, 40], [50, 21 - up], [38, 14 - up]], [[22, 12 - up], [15, 24 - up], [17, 40 - up], [28, 52], [46, 54]], plume(0.72), lit(cream, 0.66), lit(cream, 0.74))
      const x = 62, hx = 66, hy = 27 + w * 0.5
      train([[56, 58], [40, 60], [22, 68 + w], [6, 69 - w]], [[6, 71 - w], [12, 78], [6, 87 + w], [20, 85], [26, 92 + w], [40, 89], [56, 91]])
      arm([[66, 45], [74, 53], [83, 51 - w]], 1, 0.82); gown(x, 57, 43 + s, 82 + s); bodice(x, 7); before(p, q => { q.ellipse(67, 46, 4, 4, pale); frill(q, [[54, 62], [62, 59], [71, 61]], 3); frill(q, [[51, 67], [61, 65], [74, 67]], 3); q.rect(56, 41, 12, 2, pale) })
      wing(p, [[59, 41], [46, 23 - up], [32, 16 - up]], [[8, 15 - up], [5, 35 - up], [12, 52 - up * 0.5], [28, 62], [50, 56]], plume(1.03), lit(cream, 0.9), hex('#fff6e2'))
      banner([[[61, 31], [48, 34], [36, 31], [22, 36]], [[60, 28], [46, 28], [32, 25], [14, 29]], [[60, 25], [46, 22], [30, 19], [9, 23]], [[61, 22], [47, 16], [30, 14], [8, 15]], [[62, 20], [50, 11], [34, 9], [14, 8]], [[64, 19], [54, 9], [42, 6], [26, 5]]])
      before(p, q => { choker(q, hx - 2); face(q, hx, hy, true, skin, shade, lid, iris, lip, true); q.ellipse(hx - 3, hy - 5, 8, 5.5, gold); q.poly([[hx - 10, hy - 4], [hx, hy - 4], [hx - 3, hy + 6], [hx - 9, hy + 7]], gold); q.line(hx - 9, hy - 6, hx + 2, hy - 8, glint, 1); q.line(hx - 2, hy - 3, hx - 4, hy + 4, rust) })
      arm([[61, 45], [68, 55], [79, 57 + w]], 1); return
    }
    if (!back) wings()
    const x = M(-2, 0)[0], hy = 27 + w * 0.5
    train([M(4, 58), M(20, 57), M(36, 63 + w), M(55, 58 - w)], [M(55, 60 - w), M(50, 68), M(55, 79 + w), M(42, 79), M(37, 89 + w), M(25, 86), M(14, 91)])
    if (back) { arm([M(6, 45), M(15, 54), M(24, 58 + w)], e, 0.9); arm([M(-10, 45), M(-18, 53), M(-27, 55 - w)], -e) }
    gown(x, 57, x - 23 + s, x + 20 + s); bodice(x, 9)
    before(p, q => { frill(q, [[x - 10, 63], [x, 59], [x + 10, 62]], 3); frill(q, [[x - 13, 69], [x, 65], [x + 13, 68]], 3); if (back) { q.line(x, 43, x, 57, deep); for (const y of [45, 49, 53]) q.line(x - 3, y, x + 3, y, pale) } else { q.rect(x - 8, 41, 16, 2, pale); q.rect(x - 1, 44, 2, 13, deep); for (const y of [45, 49, 53]) { q.line(x - 3, y, x + 2, y + 2, hex('#43618c')); q.line(x + 2, y, x - 3, y + 2, pale) } } })
    const locks: Pt[][] = [[M(2, 31), M(13, 32), M(25, 28), M(38, 32)], [M(3, 28), M(16, 26), M(30, 22), M(46, 25)], [M(3, 25), M(17, 20), M(33, 17), M(53, 19)], [M(2, 22), M(15, 14), M(32, 12), M(54, 12)], [M(0, 20), M(12, 10), M(28, 8), M(48, 7)], [M(-3, 19), M(7, 8), M(20, 5), M(36, 5)]]
    if (back) { wings(); before(p, q => { q.rect(x - 3, 33, 6, 8, skin); q.rect(x - 4, 36, 8, 2, teal); q.ellipse(x, hy, 8.5, 9, gold); for (const u of [-5, 0, 4]) q.line(x + u, hy - 6, x + u + e * 2, hy + 6, u ? rust : glint) }); banner(locks); return }
    banner(locks)
    before(p, q => { choker(q, x); face(q, x, hy, false, skin, shade, lid, iris, lip, true); q.ellipse(x, hy - 6, 8.5, 4.6, gold); q.poly([[x - 9, hy - 6], [x - 3, hy - 6], [x - 7, hy + 1], [x - 8, hy + 8], [x - 10, hy + 2]], gold); q.poly([[x + 1, hy - 7], [x + 9, hy - 6], [x + 9, hy + 4], [x + 6.5, hy - 1]], rust); q.line(x - 5, hy - 9, x + 3, hy - 9, glint) })
    arm([M(6, 45), M(15, 55), M(26, 58 + w)], 1, 0.94); arm([M(-10, 45), M(-18, 54), M(-29, 55 - w)], -1)
  }, spark(p, view, step) {
    for (let i = 0; i < 5; i++) { const x = 14 + chance(i * 5) * 92, y = 62 + ((chance(i * 3) * 30 - step * 4 + 32) % 32); if (view === 'back' && i % 2) continue; p.set(x, y, hex('#fff6d0')); p.set(x + 1, y, hex('#ffe9a8')) }
  } },
  /** The hill that walks: an ash-gray hulk with its head thrown up and a mouth like a cave, a brown horn hooked back from its nose, long quills along its back and under its jaws, craters in its shoulders, and pine trees no higher than its shins. */
  craterhoofBehemoth: { w: 132, h: 104, body: 34, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', s = legs(step), d = sink(step), foot = 102, w = [0, 1, 0, -1][step % 4]
    const hide = hex('#a09a88'), hi = hex('#d2cab0'), lo = hex('#625d54'), crease = hex('#504a44'), quill = hex('#a5775a'), bone = hex('#8a5a34'), maw = hex('#8c3f3c'), throat = hex('#43201f'), hoof = hex('#4b443e'), pine = hex('#20302a')
    // Hide in folds, as of old bark or wet clay.
    const skin = (x: number, y: number, rx: number, ry: number, k = 1): Fill => (u, v) => { const r = Math.sin(u * 0.5 + Math.sin(v * 0.33) * 1.8) * Math.sin(v * 0.42 + u * 0.21), c = round(x, y, rx, ry, hi, hide, lo)(u, v); return lit(r > 0.74 ? lit(c, 0.76) : r < -0.84 ? lit(c, 1.12) : c, k) }
    const spine = (q: Pixels, x: number, y: number, dx: number, dy: number, k = 1, i = 0) => rope(q, [[x, y], [x + dx * 0.55, y + dy * 0.45], [x + dx + w * (i % 2 ? 1 : -1), y + dy]], 2.9, 0.6, t => lit(t < 0.2 ? lo : t < 0.7 ? quill : hex('#d8b294'), k))
    const crater = (q: Pixels, x: number, y: number, r: number) => { q.ellipse(x, y, r, r * 0.86, lit(hi, 0.95)); q.ellipse(x + 0.3, y - 0.4, r - 1, r * 0.86 - 1, lo); q.ellipse(x + 0.8, y + 0.8, Math.max(0.6, r - 2), Math.max(0.6, r - 2.4), lit(hide, 0.84)) }
    const leg = (at: Pt[], wide: number, lift: number, k = 1) => before(p, q => { limb(q, at.map(([x, y], i): Pt => [x, i === 2 ? y - lift : y]), wide, skin(at[0][0], at[1][1], wide * 0.8, 24, k), wide * 0.78); const [x, y] = [at[2][0], foot - lift]; q.poly([[x - wide * 0.45, y - 10], [x + wide * 0.45, y - 10], [x + wide * 0.62, y], [x - wide * 0.62, y]], lit(hoof, k)); q.rect(x - wide * 0.42, y - 10, wide * 0.84, 2, lit(hi, k * 0.85)); q.rect(x - 1, y - 6, 2, 6, lit(INK, 1)); q.rect(x - wide * 0.4, y - 7, 3, 4, lit(lo, k * 1.25)) })
    const tree = (x: number, tall: number) => before(p, q => { const t = d * (x % 2 ? 1 : -1); q.rect(x - 1, foot - 3, 2, 4, hex('#3a2a20')); for (let i = 0; i < 4; i++) { const y = foot - 2 - (i * tall) / 5, r = (tall * 0.36) * (1 - i * 0.2); q.poly([[x - r, y], [x + r, y], [x + t * (i + 1) * 0.4, y - tall * 0.4]], i % 2 ? hex('#2f463a') : pine) } })
    const horn = (at: Pt[], wide = 9) => before(p, q => { rope(q, at, wide, 1, (t, i) => (i % 8 < 2 ? lit(bone, 0.76) : t > 0.6 ? hex('#c99a62') : bone)); rope(q, at.map(([x, y]): Pt => [x - 1, y - 1.5]), 2, 0.7, hex('#d9b079')) })
    if (side) {
      const n = d
      before(p, q => { for (let i = 0; i < 9; i++) spine(q, 84 - i * 8, 24 + n + i * i * 0.28, -13 - i * 0.5, -19 + (i % 3) * 4 + i * 1.1, 0.9, i) })
      leg([[82, 62 + n], [89 + s * 3, 80], [90 + s * 7, 93]], 20, s < 0 ? 4 : 0, 0.66); leg([[34, 62 + n], [39 - s * 3, 80], [40 - s * 7, 93]], 20, s > 0 ? 4 : 0, 0.66)
      before(p, q => { rope(q, [[20, 50 + n], [12, 58 + n + w], [9, 70 + n + w * 2]], 11, 2, lo); spine(q, 13, 57 + n, -7, -8); spine(q, 10, 64 + n, -6, -5) })
      before(p, q => { q.ellipse(42, 52 + n, 31, 25, skin(42, 52 + n, 31, 25)); q.ellipse(66, 47 + n, 27, 28, skin(64, 50 + n, 30, 30)) })
      leg([[26, 62 + n], [20 + s * 3, 80], [25 + s * 7, 93]], 24, s < 0 ? 4 : 0)
      // The head, thrown up: a shallow lid of a skull over a jaw as deep as a valley.
      before(p, q => { for (const [x, y, u, v] of [[117, 42, 11, 3], [114, 50, 13, 5], [109, 58, 13, 8], [102, 66, 11, 10]]) spine(q, x - 2, y + n, u, v, 1, y); for (const [x, y] of [[96, 18], [88, 20], [80, 23]]) spine(q, x, y + n, -10, -13, 1, x) })
      before(p, q => { q.poly([[86, 26 + n], [122, 16 + n], [122, 32 + n], [88, 40 + n]], throat); q.poly([[95, 30 + n], [121, 24 + n], [121, 32 + n], [92, 38 + n]], maw)
        q.poly(curve([[72, 30 + n], [84, 32 + n], [92, 37 + n], [106, 34 + n], [122, 27 + n], [124, 33 + n], [119, 46 + n], [110, 58 + n], [96, 70 + n], [76, 72 + n], [62, 54 + n]], 6), skin(96, 48 + n, 30, 26))
        q.poly(curve([[68, 34 + n], [74, 22 + n], [90, 13 + n], [108, 9 + n], [121, 12 + n], [124, 18 + n], [116, 20 + n], [100, 24 + n], [90, 30 + n], [88, 36 + n]], 6), skin(98, 18 + n, 30, 14))
        for (let i = 0; i < 7; i++) { const x = 98 + i * 3.6; q.rect(x, 24 + n - i * 0.8, 2, 2, hex('#e9dcc0')); q.rect(x, 33 + n - i * 1.1, 2, 2, hex('#e9dcc0')) }
        q.ellipse(119, 14 + n, 1.6, 1.2, crease); q.ellipse(94, 20 + n, 3.4, 2.6, crease); q.ellipse(94.5, 20.5 + n, 2, 1.5, hex('#f4c04a')); q.rect(94, 20 + n, 1, 2, INK); q.line(90, 17 + n, 98, 17 + n, hi, 1) })
      horn([[111, 12 + n], [108, 6 + n], [97, 4 + n]], 9)
      leg([[70, 62 + n], [70 - s * 3, 80], [74 - s * 7, 93]], 25, s > 0 ? 4 : 0)
      for (const [x, y, r] of [[60, 42, 5], [70, 46, 6], [62, 53, 5.5], [72, 57, 4], [52, 48, 3.5], [66, 35, 3.5], [67, 65, 4]]) crater(p, x, y + n, r)
      tree(48, 20); tree(106, 24); tree(117, 15); return
    }
    const x = 66, n = d
    if (back) {
      before(p, q => { for (let i = 0; i < 11; i++) { const g = -1 + i * 0.2; spine(q, x + g * 30, 22 + n + g * g * 16, g * 27, -19 + Math.abs(g) * 9, 0.9, i) } })
      horn([[66, 14 + n], [64, 8 + n], [71, 5 + n]], 8)
      before(p, q => { q.ellipse(x, 26 + n, 22, 17, skin(x, 26 + n, 22, 17, 0.84)) })
      for (const u of [-1, 1]) leg([[x + u * 34, 56 + n], [x + u * 41, 78], [x + u * 41, 91]], 20, u * s > 0 ? 0 : 4, 0.7)
      before(p, q => q.ellipse(x, 54 + n, 42, 33, skin(x, 54 + n, 42, 33)))
      before(p, q => { for (let r = 0; r < 3; r++) for (let i = 0; i < 6 - r; i++) { const g = (i - (5 - r) / 2) / 3; spine(q, x + g * 30, 36 + n + r * 9 + g * g * 9, g * 12, -15 + r * 2, 1, i + r) } })
      for (const u of [-1, 1]) { leg([[x + u * 22, 66 + n], [x + u * 25, 82], [x + u * 24, 93]], 25, u * s > 0 ? 4 : 0); for (const [m, y, r] of [[25, 60, 5], [33, 53, 4], [17, 64, 3.5], [30, 69, 4]]) crater(p, x + u * m, y + n, r) }
      before(p, q => { rope(q, [[x, 60 + n], [x + w * 2, 72 + n], [x + 4 + w * 5, 84 + n]], 11, 2, (t, i) => (i % 6 < 2 ? lo : t > 0.7 ? quill : hide)); for (const u of [-1, 1]) spine(q, x + w * 2, 72 + n, u * 8, 3) })
      tree(66, 14); tree(13, 22); tree(121, 17); return
    }
    before(p, q => { for (let i = 0; i < 13; i++) { const g = -1 + i / 6; spine(q, x + g * 32, 26 + n + g * g * 18, g * 29, -24 + Math.abs(g) * 15, 0.9, i) } })
    for (const u of [-1, 1]) leg([[x + u * 30, 60 + n], [x + u * 30, 78], [x + u * 27, 89]], 20, 2, 0.6)
    before(p, q => q.ellipse(x, 52 + n, 44, 32, skin(x, 52 + n, 44, 32, 0.9)))
    for (const u of [-1, 1]) { leg([[x + u * 37, 56 + n], [x + u * 42, 76], [x + u * 39, 93]], 26, u * s > 0 ? 5 : 0, u > 0 ? 0.88 : 1); for (const [m, y, r] of [[40, 50, 6], [33, 58, 4.5], [47, 60, 5], [40, 68, 4], [33, 46, 3.5]]) crater(p, x + u * m, y + n, r) }
    // From before, the jaw is a great bag of folds, and over it the mouth stands open.
    before(p, q => { for (const u of [-1, 1]) for (const [m, y, a, b] of [[24, 40, 15, -3], [23, 48, 15, 3], [20, 57, 14, 8], [14, 66, 10, 12]]) spine(q, x + u * m, y + n, u * a, b, 1, y) })
    before(p, q => { q.ellipse(x, 30 + n, 26, 15, throat); q.ellipse(x, 34 + n, 20, 9, maw); q.ellipse(x, 36 + n, 10, 6, hex('#b8605a'))
      q.poly(curve([[x - 28, 29 + n], [x - 20, 37 + n], [x, 41 + n], [x + 20, 37 + n], [x + 28, 29 + n], [x + 29, 46 + n], [x + 20, 64 + n], [x, 76 + n], [x - 20, 64 + n], [x - 29, 46 + n]], 6), skin(x, 52 + n, 29, 26))
      q.poly(curve([[x - 27, 27 + n], [x - 22, 14 + n], [x - 9, 8 + n], [x + 9, 8 + n], [x + 22, 14 + n], [x + 27, 27 + n], [x + 14, 22 + n], [x, 21 + n], [x - 14, 22 + n]], 6), skin(x, 16 + n, 28, 12))
      for (let i = -4; i <= 4; i++) { q.rect(x + i * 4.6 - 1, 21 + n + Math.abs(i) * 0.5, 2, 3, hex('#e9dcc0')); q.rect(x + i * 5 - 1, 38 + n - i * i * 0.28, 2, 3, hex('#e9dcc0')) }
      for (const u of [-1, 1]) { q.ellipse(x + u * 18, 17 + n, 4, 3, crease); q.ellipse(x + u * 18, 17.5 + n, 2.6, 2, hex('#f4c04a')); q.rect(x + u * 17 - (u > 0 ? 0 : 1), 17 + n, 1, 2, INK); q.line(x + u * 23, 13 + n, x + u * 14, 15 + n, hi); q.ellipse(x + u * 7, 17 + n, 1.8, 1.2, crease) }
      for (const [m, y, r] of [[-12, 50, 9], [-4, 58, 8], [6, 52, 10], [-16, 58, 6], [2, 66, 7]]) q.line(x + m, y + n, x + m + r, y + n + 2, lo) })
    horn([[x, 15 + n], [x + 1, 8 + n], [x + 11, 5 + n]], 10)
    tree(66, 17); tree(10, 20); tree(121, 24)
  }, spark(p, view, step) {
    for (let i = 0; i < 4; i++) { const x = (view === 'side' ? [14, 28, 36, 124] : [8, 20, 114, 124])[i] + step, y = [12, 5, 15, 9][i] + (step % 2), v = (step + i) % 2 ? -1 : 1; p.set(x, y, INK); for (const u of [-1, 1]) { p.set(x + u, y - v, INK); p.set(x + u * 2, y - v, INK) } }
  } },
  /** A scarlet devil in a crouch, all elbows and claws: a wedge of a face with a wicked grin of needles, two long black horns in waves, a ridge of spikes over its skull and down its back, hands gone dark as if burnt, and a hooked tail held up behind. */
  vexingDevil: { w: 120, h: 88, body: 43, glow: 0.05, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, M = (u: number, y: number): Pt => [60 + e * u, y], s = legs(step), d = sink(step), w = [0, 1.5, 0, -1.5][step % 4], foot = 86
    const red = hex('#d2402a'), hi = hex('#f5824e'), lo = hex('#8a2320'), line = hex('#6e1a1c'), char = hex('#4a1a1e'), nail = hex('#241419'), black = hex('#25222a'), gleam = hex('#7c7986'), eye = hex('#ffe9a0'), tooth = hex('#f2e4c4')
    const flesh = (x: number, y: number, rx: number, ry: number, k = 1): Fill => (u, v) => lit(round(x, y, rx, ry, hi, red, lo)(u, v), k)
    const spike = (q: Pixels, x: number, y: number, dx: number, dy: number, f: RGB = char) => q.poly([[x - 2.2, y + 1], [x + 2.2, y + 1], [x + dx, y + dy]], f)
    const horn = (at: Pt[], k = 1) => before(p, q => { rope(q, at, 8.5, 1, (_, i) => lit(i % 9 < 2 ? hex('#141218') : black, k)); rope(q, at.map(([x, y]): Pt => [x - 1.6, y - 0.5]), 2.4, 0.7, lit(gleam, k)) })
    const tail = (at: Pt[], o: number, k = 1) => before(p, q => { rope(q, at, 7, 3, (t, i) => lit(i % 8 < 2 ? lo : t > 0.7 ? lit(red, 0.8) : red, k)); const [x, y] = at[at.length - 1]; rope(q, [[x, y], [x + o * 3, y - 5], [x + o * 10, y - 6]], 4.5, 0.8, lit(char, k)); rope(q, [[x, y + 1], [x - o * 5, y - 2], [x - o * 8, y - 7]], 4, 0.8, lit(char, k)) })
    // A long arm, thin at the joint, spiked at the elbow, burnt to the color of coal at the hand.
    const arm = (at: Pt[], o: number, k = 1) => {
      before(p, q => { const [m, h] = [at[1], at[2]]; for (const [u, v] of [[-2, -10], [5, -7], [8, -1]]) bar(q, m, [m[0] + o * u, m[1] + v], 4.5, lit(char, k), 0.6); limb(q, [at[0], m], 11, flesh(at[0][0], at[0][1] + 2, 12, 9, k), 7.5); limb(q, [m, h], 8, (x, y) => { const t = Math.hypot(x - m[0], y - m[1]) / (Math.hypot(h[0] - m[0], h[1] - m[1]) || 1); return lit(t > 0.72 ? char : t > 0.42 ? lo : red, k) }, 5.5); q.line(m[0] - 2, m[1], h[0] - 2, h[1], lit(hi, k * (k < 1 ? 1 : 0.96))) })
      const [x, y] = at[2]; before(p, q => { for (const [u, v] of [[8, 9], [3, 13], [-3, 13], [-8, 9]]) rope(q, [[x, y], [x + u * 1.15, y + v * 0.4], [x + u * 0.85 - o * 1.5, y + v]], 3.2, 0.7, t => lit(t > 0.62 ? nail : lit(char, 1.25), k)); q.ellipse(x, y, 4.6, 4, lit(char, k)); q.rect(x - 2, y - 2, 3, 1, lit(lo, k)) })
    }
    const leg = (at: Pt[], dir: number, k = 1) => before(p, q => { limb(q, at, 12, flesh(at[1][0], at[1][1], 9, 11, k), 6); const [x, y] = at[at.length - 1]; for (const u of [-3, 1, 5]) { q.ellipse(x + dir * 2 + u, y + 2, 2.6, 2.2, lit(lo, k)); q.rect(x + dir * 3 + u, y + 3, 2, 1, nail) } })
    if (side) {
      tail([[28, 52 + d], [14, 50], [10, 34 + w], [18, 22 + w]], 1)
      const hx = 84, hy = 41 + d + w * 0.5
      arm([[68, 48 + d], [82, 58 + d - s * 2], [98 - s * 5, 70 - (s > 0 ? 4 : 0)]], 1, 0.66); leg([[36, 58 + d], [50 - s * 4, 65 + d], [36 - s * 7, 74], [42 - s * 8, foot - 4 - (s < 0 ? 3 : 0)]], 1, 0.66)
      before(p, q => { for (let i = 0; i < 9; i++) spike(q, 28 + i * 5.4, 44 + d - Math.sin(i * 0.36) * 11, -6, -9 - (i % 2) * 2); q.poly(curve([[26, 52 + d], [36, 38 + d], [54, 31 + d], [70, 34 + d], [78, 44 + d], [72, 56 + d], [56, 58 + d], [42, 64 + d], [30, 63 + d]], 6), flesh(54, 47 + d, 28, 17)); for (const u of [0, 1, 2]) q.line(50 + u * 6, 46 + d, 47 + u * 6, 56 + d, line) })
      leg([[36, 57 + d], [52 + s * 4, 64 + d], [33 + s * 7, 74], [40 + s * 8, foot - 4 - (s > 0 ? 3 : 0)]], 1)
      horn([[hx + 6, hy - 7], [hx + 8, hy - 17], [hx + 1, hy - 26], [hx + 4, hy - 35]], 0.7)
      before(p, q => { for (let i = 0; i < 5; i++) spike(q, hx + 5 - i * 4, hy - 10 + i * i * 0.5, -5, -6); limb(q, [[70, 43 + d], [hx - 4, hy]], 15, flesh(74, 40 + d, 12, 9)); q.ellipse(hx - 1, hy - 1, 12, 10, flesh(hx, hy, 12, 11))
        q.poly([[hx + 4, hy - 8], [hx + 11, hy - 5], [hx + 12, hy], [hx + 16, hy + 4], [hx + 15, hy + 9], [hx + 12, hy + 23], [hx + 7, hy + 22], [hx - 5, hy + 9]], flesh(hx + 5, hy + 6, 13, 15)); q.poly([[hx - 3, hy + 5], [hx + 4, hy + 8], [hx + 15, hy + 8], [hx + 13, hy + 18], [hx + 8, hy + 17], [hx + 2, hy + 12]], INK); for (let i = 0; i < 5; i++) { const x = hx + 1 + i * 2.9; q.poly([[x, hy + 7 + i * 0.3], [x + 2.4, hy + 7 + i * 0.3], [x + 1.2, hy + 12]], tooth); if (i > 1) q.poly([[x - 1, hy + 13 + i], [x + 1.4, hy + 13 + i], [x + 0.2, hy + 10 + i]], tooth) }
        q.line(hx + 1, hy - 4, hx + 11, hy, line, 1); q.line(hx + 1, hy - 3, hx + 11, hy + 1, line, 1); q.rect(hx + 3, hy, 7, 3, eye); q.rect(hx + 7, hy, 2, 3, INK); q.rect(hx + 13, hy + 4, 2, 1, line) })
      before(p, q => { q.poly([[hx - 7, hy - 4], [hx - 1, hy + 2], [hx - 6, hy + 8], [hx - 15, hy + 5], [hx - 25, hy - 8 - w]], flesh(hx - 12, hy, 12, 8)); q.poly([[hx - 7, hy - 1], [hx - 4, hy + 3], [hx - 7, hy + 5], [hx - 13, hy + 3], [hx - 20, hy - 5 - w]], line) })
      horn([[hx - 1, hy - 7], [hx, hy - 18], [hx - 9, hy - 26], [hx - 7, hy - 37]])
      arm([[66, 47 + d], [60 + s * 2, 62 + d], [76 + s * 6, 73 - (s < 0 ? 4 : 0)]], -1); return
    }
    const x = 60, hy = 42 + d
    if (!back) tail([M(8, 50), M(24, 42), M(34, 24 + w), M(46, 14 + w)], e, 0.85)
    for (const u of [-1, 1]) leg([M(u * 8, 58 + d), M(u * 21, 62 + d), M(u * 13, 73), M(u * 18, foot - 4 - (u * s > 0 ? 4 : 0))], e * u * 0.5, u > 0 ? 0.82 : 1)
    before(p, q => { for (let i = -3; i <= 3; i++) spike(q, x + i * 5, 32 + d + Math.abs(i) * 2, i * 2, -9); q.poly(curve([[x - 20, 42 + d], [x - 10, 32 + d], [x + 10, 32 + d], [x + 20, 42 + d], [x + 14, 54 + d], [x + 10, 66 + d], [x - 10, 66 + d], [x - 14, 54 + d]], 5), flesh(x, 48 + d, 20, 18, back ? 1 : 0.74)) })
    const arms = () => { for (const u of [-1, 1]) arm([M(u * 17, 42 + d), M(u * 36, 32 + d - u * s * 2), M(u * 45, 55 - u * s * 4)], e * u, u > 0 ? 0.86 : 1) }
    const horns = () => { for (const u of [-1, 1]) horn([[7, -7], [13, -17], [8, -27], [14, -38]].map(([m, n]): Pt => [x + u * m, hy + n])) }
    const ears = () => before(p, q => { for (const u of [-1, 1]) { q.poly([[x + u * 9, hy - 6], [x + u * 10, hy + 6], [x + u * 20, hy + 1], [x + u * 29, hy - 13 - w * u]], u < 0 ? hi : red); q.poly([[x + u * 12, hy - 3], [x + u * 12, hy + 3], [x + u * 18, hy], [x + u * 25, hy - 10 - w * u]], line) } })
    arms()
    if (back) { horns(); ears(); before(p, q => { q.ellipse(x, hy - 1, 12, 11, flesh(x, hy, 12, 11)) }); before(p, q => { for (let i = 0; i < 8; i++) { const y = hy - 10 + i * 5; q.poly([[x - 3, y + 4], [x + 3, y + 4], [x, y - 4]], char); q.rect(x, y, 1, 3, lo) } for (const u of [-1, 1]) q.line(x + u * 6, 53 + d, x + u * 13, 49 + d, line) }); tail([M(0, 64 + d), M(18, 60), M(30, 40 + w), M(28, 22 + w)], e); return }
    horns(); ears()
    before(p, q => {
      q.ellipse(x, hy - 1, 13, 11, flesh(x, hy, 13, 11)); q.poly([[x - 13, hy], [x + 13, hy], [x + 11, hy + 11], [x + 4, hy + 24], [x - 4, hy + 24], [x - 11, hy + 11]], flesh(x, hy + 8, 13, 15))
      q.poly([[x - 11, hy + 8], [x - 5, hy + 11], [x + 5, hy + 11], [x + 11, hy + 8], [x + 7, hy + 17], [x + 3, hy + 21], [x - 3, hy + 21], [x - 7, hy + 17]], INK)
      for (let i = -3; i <= 3; i++) { const y = hy + 11 - (Math.abs(i) > 2 ? 2 : 0); q.poly([[x + i * 2.8 - 1.4, y], [x + i * 2.8 + 1.4, y], [x + i * 2.8, y + 4.5]], tooth); if (Math.abs(i) < 3) q.poly([[x + i * 2.4 - 1.2, hy + 21 - Math.abs(i) * 1.4], [x + i * 2.4 + 1.2, hy + 21 - Math.abs(i) * 1.4], [x + i * 2.4, hy + 17 - Math.abs(i)]], tooth) }
      for (const u of [-1, 1]) { q.poly([[x + u * 2, hy + 2], [x + u * 11, hy - 4], [x + u * 11, hy + 1], [x + u * 3, hy + 5]], line); q.poly([[x + u * 3, hy + 3], [x + u * 10, hy - 1], [x + u * 9, hy + 3], [x + u * 4, hy + 5]], eye); q.rect(x + u * 5 - (u < 0 ? 1 : 0), hy + 2, 2, 2, INK); q.line(x + u * 4, hy - 4, x + u * 10, hy - 7, lo); q.rect(x + u * 2 - (u < 0 ? 1 : 0), hy + 7, 1, 2, line) }
      for (let i = 0; i < 4; i++) q.poly([[x - 2.5, hy - 7 + i * 3], [x + 2.5, hy - 7 + i * 3], [x, hy - 12 + i * 3]], char)
    })
  } },
} satisfies Record<string, Beast>
