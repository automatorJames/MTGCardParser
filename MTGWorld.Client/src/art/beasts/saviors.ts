import { type Fill, hex, lit, mix, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, GOLD, INK, legs, sink, slab, WHITE } from './tools.ts'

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
/** A curved piece from one point to another, drawn toward a third, that tapers to its end. */
const curl = (p: Pixels, a: Pt, c: Pt, b: Pt, wide: number, f: Fill, end = 1) => {
  const n = 12
  for (let i = 0; i <= n * 2; i++) { const t = i / (n * 2), u = 1 - t, x = a[0] * u * u + 2 * c[0] * u * t + b[0] * t * t, y = a[1] * u * u + 2 * c[1] * u * t + b[1] * t * t, w = (wide + (end - wide) * t) / 2; if (w < 0.8) p.rect(Math.round(x), Math.round(y), 1, 1, f); else p.ellipse(x, y, w, w, f) }
}
/** Something in front of what is painted already, with a dark edge where the two meet to tell them apart. */
const before = (p: Pixels, draw: (q: Pixels) => void) => {
  const q = new Pixels(p.w, p.h), own = new Pixels(p.w, p.h)
  draw(q); own.data.set(q.data); q.outline()
  for (let y = 0; y < q.h; y++) for (let x = 0; x < q.w; x++) if (own.solid(x, y) || (q.solid(x, y) && p.solid(x, y))) { const k = (y * q.w + x) * 4; p.set(x, y, [q.data[k], q.data[k + 1], q.data[k + 2]]) }
}

/** Saviors of Kamigawa. */
export const SAVIORS = {
  /** An empty suit of samurai armor that hangs together by spite: a black war mask with burning eyes and a beard of splinters, black horns with white plumes, a fan of arrows behind it, loose plates of rust and lacquer with sickles for fringes, and little crescents that carry sparks about it. */
  kataki: { w: 100, h: 68, body: 43, flies: true, glow: 0.12, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = side ? 46 : 50, s = legs(step), d = sink(step), X = (u: number) => cx + e * u
    const black = hex('#2c2732'), sheen = hex('#5b5364'), rust = hex('#c2672c'), deep = hex('#8a421f'), pale = hex('#e39a4c'), plume = hex('#fbf3dc'), cream = hex('#d9c79c'), light = hex('#ffe98a')
    // A plate of bands laced together: its four corners, and how many bands.
    const plate = (q: Pixels, c: [Pt, Pt, Pt, Pt], n: number, f: RGB, rim: RGB) => {
      q.poly(c, f); const at = (a: Pt, b: Pt, t: number): Pt => [a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t]
      for (let i = 0; i < n; i++) { const t = i / n, a = at(c[0], c[3], t), b = at(c[1], c[2], t); q.line(a[0], a[1], b[0], b[1], i ? lit(f, 0.62) : rim); q.line(a[0], a[1] + 1, b[0], b[1] + 1, lit(f, 1.25)) }
      q.line(c[3][0], c[3][1] - 1, c[2][0], c[2][1] - 1, rim)
    }
    const arrows = (q: Pixels, x: number, y: number, list: [number, number][]) => list.forEach(([a, l]) => {
      const r = (a * Math.PI) / 180, u = Math.cos(r), v = -Math.sin(r), tip: Pt = [x + u * l, y + v * l]
      q.line(x, y, tip[0], tip[1], black); bar(q, [x + u * (l - 7), y + v * (l - 7)], tip, 3.4, black, 0.6); q.ellipse(x + u * (l - 10), y + v * (l - 10), 1.4, 1.4, black); q.ellipse(x + u * (l - 14), y + v * (l - 14), 1, 1, black)
    })
    const blades = (q: Pixels, x: number, y: number, list: [Pt, Pt][]) => list.forEach(([c, b], i) => { curl(q, [x + i * e * 3.2, y - i * 0.6], [X(c[0]), c[1]], [X(b[0]) + (i % 2 ? s : -s), b[1]], 4.4, i % 2 ? sheen : black); })
    // The light in the empty helmet, which leaks out all round the beard.
    const blaze = (q: Pixels, x: number, y: number) => { for (let i = 0; i < 14; i++) { const a = (i / 14) * Math.PI * 2, l = (i + step) % 2 ? 14 : 10; bar(q, [x, y], [x + Math.cos(a) * l, y + Math.sin(a) * l * 0.8], 5, light, 0.8) } q.ellipse(x, y, 9, 8, hex('#fff6c8')) }
    if (side) {
      arrows(p, cx - 1, 24 + d, [[102, 20], [116, 24], [129, 29], [142, 34], [154, 36], [166, 34]])
      before(p, q => plate(q, [[14, 12 - d], [25, 8 - d], [30, 27 - d], [18, 30 - d]], 4, lit(rust, 0.85), deep))
      for (const [c, b] of [[[6, 30], [4, 20 + s]], [[6, 38], [3, 33 + s]], [[10, 46], [4, 46 + s]]] as [Pt, Pt][]) before(p, q => curl(q, [20, 33], c, b, 4, deep))
      before(p, q => plate(q, [[16, 30 - d], [29, 28 - d], [32, 40 - d], [18, 44 - d]], 3, rust, pale))
      p.poly([[32, 30], [48, 30], [46, 40], [44, 58], [36, 62], [34, 48]], (x, y) => ((x + y + step) % 7 < 2 ? light : hex('#fff6c8')))
      before(p, q => { q.poly([[31, 34 + d], [50, 33 + d], [53, 40 + d], [50, 49 + d], [33, 50 + d]], slab(hex('#4a3530'), 31, 22)); for (let y = 37; y < 49; y += 4) for (let x = 35; x < 51; x += 4) q.rect(x, y + d, 2, 2, GOLD); q.line(31, 34 + d, 50, 33 + d, pale) })
      before(p, q => { plate(q, [[32, 51 + d], [41, 51 + d], [39 + s, 62], [28 + s, 61]], 3, rust, pale); plate(q, [[43, 51 + d], [51, 50 + d], [55 - s, 60], [45 - s, 62]], 3, deep, pale) })
      before(p, q => { for (const [i, c, b] of [[0, [30, 54], [20 + s, 58]], [1, [38, 56], [31 - s, 64]], [2, [46, 56], [44 + s, 65]], [3, [53, 52], [56 - s, 61]]] as [number, Pt, Pt][]) curl(q, [36 + i * 3, 42 + s], c, b, 4.4, i % 2 ? sheen : black) })
      before(p, q => plate(q, [[33, 32 + s], [46, 32 + s], [49, 43 + s], [32, 44 + s]], 3, rust, pale))
      const hx = 42, hy = 20 + d
      before(p, q => { curl(q, [hx - 4, hy - 4], [hx - 16, hy - 5], [hx - 15, hy + 7], 7, plume, 3); curl(q, [hx - 5, hy + 1], [hx - 13, hy + 4], [hx - 11, hy + 13], 5, cream, 2) })
      blaze(p, hx + 5, hy + 12)
      before(p, q => { for (const [i, l] of [[0, 9], [1, 13], [2, 11], [3, 12], [4, 8]]) bar(q, [hx + 1 + i * 2, hy + 8], [hx + i * 2.2 + (i % 2 ? s : 0) * 0.5, hy + 8 + l], 2.4, black, 0.9) })
      before(p, q => {
        q.poly([[hx - 9, hy - 2], [hx - 6, hy - 9], [hx, hy - 12], [hx + 7, hy - 10], [hx + 11, hy - 4], [hx + 12, hy], [hx + 15, hy + 4], [hx + 12, hy + 6], [hx + 12, hy + 10], [hx + 3, hy + 11], [hx - 1, hy + 6], [hx - 9, hy + 5]], ball(black, hx, hy - 2, 13, 12)); q.line(hx - 8, hy - 2, hx + 11, hy - 4, pale)
        q.line(hx - 4, hy - 9, hx - 6, hy - 3, sheen); q.line(hx + 1, hy - 11, hx, hy - 4, sheen); q.rect(hx + 5, hy + 7, 7, 1, sheen); for (const u of [6, 8, 10]) q.rect(hx + u, hy + 8, 1, 2, cream)
      })
      before(p, q => plate(q, [[hx - 11, hy - 2], [hx - 1, hy - 3], [hx - 2, hy + 7], [hx - 12, hy + 8]], 3, deep, pale))
      before(p, q => { curl(q, [hx + 6, hy - 7], [hx + 16, hy - 9], [hx + 13, hy - 17], 5, black); curl(q, [hx + 3, hy - 8], [hx + 8, hy - 12], [hx + 2, hy - 16], 5, plume, 2) })
      p.poly([[hx + 4, hy - 1], [hx + 12, hy + 1], [hx + 11, hy + 4], [hx + 6, hy + 3]], WHITE); return
    }
    const banner = (q: Pixels) => { plate(q, [[X(-41), 14 - d], [X(-27), 8 - d], [X(-18), 29 - d], [X(-32), 34 - d]], 1, lit(rust, 0.85), deep); if (!back) { q.ellipse(X(-29), 21 - d, 3.4, 3, deep); for (const [u, v] of [[-34, 18], [-31, 15], [-27, 15]]) q.rect(X(u), v - d, 2, 2, deep) } }
    const far = (q: Pixels) => { plate(q, [[X(21), 16 - d], [X(33), 9 - d], [X(39), 20 - d], [X(26), 29 - d]], 4, rust, pale) }
    const hooks = (q: Pixels) => { for (const [a, c, b] of [[[32, 11], [38, 2], [46, 5]], [[35, 14], [45, 10], [47, 19]], [[37, 18], [45, 20], [43, 30]]] as [Pt, Pt, Pt][]) curl(q, [X(a[0]), a[1] - d], [X(c[0]), c[1] - d], [X(b[0]), b[1] - d + s], 4, deep) }
    const fan = (q: Pixels) => arrows(q, cx, 24 + d, [[10, 30], [24, 32], [38, 31], [52, 27], [128, 27], [142, 31], [156, 32], [170, 30]])
    const low = (q: Pixels) => { for (let i = 0; i < 5; i++) q.rect(X(25 + i * 2.4), 45, 2, 10 + (i % 2) * 3 + (i % 2 ? s : -s), i % 2 ? deep : lit(deep, 1.4)); plate(q, [[X(20), 37 + d], [X(36), 34 + d], [X(38), 44 + d], [X(23), 48 + d]], 3, rust, pale) }
    const chest = (q: Pixels) => {
      plate(q, [[X(-5), 51 + d], [X(4), 52 + d], [X(3 + s), 64], [X(-9 + s), 62]], 3, deep, pale); plate(q, [[X(6), 52 + d], [X(15), 50 + d], [X(18 - s), 61], [X(7 - s), 64]], 3, deep, pale)
      q.poly([[X(-8), 33 + d], [X(13), 33 + d], [X(17), 39 + d], [X(15), 51 + d], [X(5), 54 + d], [X(-6), 51 + d]], slab(hex('#4a3530'), cx - 14, 30))
      for (let j = 0; j < 4; j++) for (let i = 0; i < 5; i++) q.rect(X(-3 + i * 3.8) - (back ? 1 : 0), 37 + j * 4 + d, 2, 2, back && j === 0 ? sheen : GOLD)
      q.line(X(-8), 33 + d, X(13), 33 + d, pale)
    }
    const near = (q: Pixels) => blades(q, X(-27), 45 + s, [[[-30, 55], [-43, 57]], [[-25, 57], [-35, 64]], [[-18, 58], [-25, 65]], [[-11, 56], [-15, 65]]])
    const guard = (q: Pixels) => plate(q, [[X(-28), 36 + s], [X(-13), 32 + s], [X(-11), 42 + s], [X(-31), 48 + s]], 3, rust, pale)
    const mist = (q: Pixels) => q.poly([[cx - 10, 28], [cx + 10, 28], [cx + 13, 40], [cx + 6, 62], [cx, 65], [cx - 6, 62], [cx - 13, 42]], (x, y) => ((x + y + step) % 7 < 2 ? light : hex('#fff6c8')))
    const hy = 20 + d
    if (back) {
      mist(p); before(p, near); before(p, guard); before(p, low); before(p, chest); fan(p); before(p, q => { curl(q, [cx - 6, hy - 10], [cx - 13, hy - 12], [cx - 10, hy - 19], 4.4, black); curl(q, [cx + 6, hy - 10], [cx + 13, hy - 12], [cx + 10, hy - 19], 4.4, black) })
      before(p, q => { q.ellipse(cx, hy - 2, 11, 11, ball(black, cx, hy - 2, 11, 11)); for (const u of [-5, 0, 5]) q.line(cx, hy - 12, cx + u, hy, sheen); plate(q, [[cx - 11, hy], [cx + 11, hy], [cx + 14, hy + 11], [cx - 14, hy + 11]], 4, deep, pale) })
      before(p, q => { curl(q, [cx - 1, hy - 12], [cx + 3, hy - 4], [cx - 1 + s, hy + 7], 6, plume, 2) }); before(p, banner); before(p, hooks); before(p, far); return
    }
    before(p, banner); before(p, hooks); before(p, far); fan(p); mist(p); before(p, low); before(p, chest); before(p, near); before(p, guard)
    before(p, q => { curl(q, [cx - 6, hy - 1], [cx - 17, hy - 9], [cx - 17, hy + 4], 7, plume, 3); curl(q, [cx + 6, hy + 3], [cx + 17, hy + 2], [cx + 15, hy + 12], 7, plume, 3) })
    blaze(p, cx, hy + 13)
    before(p, q => { for (const [u, l] of [[-5, 8], [-3, 12], [-1, 14], [1, 11], [3, 13], [5, 8]]) bar(q, [cx + u, hy + 8], [cx + u * 1.3 + (u % 4 === 1 ? s : 0) * 0.5, hy + 8 + l], 2.4, black, 0.9) })
    before(p, q => { for (const u of [-1, 1]) plate(q, [[cx + u * 8, hy - 3], [cx + u * 15, hy - 5], [cx + u * 16, hy + 6], [cx + u * 9, hy + 6]], 3, deep, pale) })
    before(p, q => { q.poly([[cx - 10, hy - 2], [cx - 7, hy - 9], [cx, hy - 12], [cx + 7, hy - 9], [cx + 10, hy - 2], [cx + 9, hy + 6], [cx + 5, hy + 11], [cx - 5, hy + 11], [cx - 9, hy + 6]], ball(black, cx, hy, 11, 12)); q.line(cx - 10, hy - 3, cx, hy - 1, pale); q.line(cx + 9, hy - 3, cx, hy - 1, pale); q.rect(cx - 1, hy + 3, 2, 3, sheen); q.rect(cx - 4, hy + 7, 8, 1, sheen); for (const u of [-4, -2, 1, 3]) q.rect(cx + u, hy + 8, 1, 2, cream) })
    before(p, q => { for (const u of [-1, 1]) curl(q, [cx + u * 4, hy - 5], [cx + u * 13, hy - 9], [cx + u * 9, hy - 18], 5.4, black, 1.2) }); before(p, q => curl(q, [cx, hy - 5], [cx + 3, hy - 10], [cx - 2, hy - 15], 5, plume, 2))
    for (const u of [-1, 1]) p.poly([[cx + u * 8, hy], [cx + u * 2, hy + 3], [cx + u * 3, hy + 5], [cx + u * 7, hy + 4]], WHITE)
  }, spark(p, view, step) {
    // Four crescents, each with a spark in its lap; they ride up and down by turns.
    const at: Pt[] = view === 'side' ? [[68, 12], [72, 32], [67, 53], [12, 59]] : view === 'back' ? [[93, 46], [64, 5], [8, 60], [7, 36]] : [[7, 46], [36, 5], [92, 60], [93, 36]]
    at.forEach(([x, y0], i) => {
      const y = y0 + [0, 1, 2, 1][(step + i) % 4]
      for (const u of [-1, 1]) { const a = u < 0 ? 0 : -1; p.rect(x + u * 4 + a + (u < 0 ? 0 : 1), y - 3, 1, 2, INK); p.rect(x + u * 4 + a + (u < 0 ? -1 : 1), y - 1, 2, 3, INK); p.rect(x + u * 3 + a + (u < 0 ? -1 : 1), y + 2, 2, 2, INK) }
      p.rect(x - 2, y + 3, 4, 1, INK); p.rect(x - 1, y + 1, 2, 5, hex('#ffe98a')); p.rect(x - 2, y + 2, 4, 2, hex('#ffe98a')); p.rect(x - 1, y + 2, 2, 2, WHITE); if ((step + i) % 2) p.rect(x - 1, y + 7, 1, 2, hex('#ffe98a'))
    })
  } },

  /** A lady of the moon out riding a cloud: long white ears with a curl drawn on each, white hair that the wind has got hold of, gold on her brow, and sleeves of gray silk lined with gold, one hand stretched out to call the breeze and the other raised before her. */
  oboroBreezecaller: { w: 84, h: 68, body: 43, flies: true, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = side ? 42 : back ? 39 : 45, s = legs(step), d = sink(step), X = (u: number) => cx + e * u, w = [0, 1.5, 0, -1.5][step % 4]
    const skin = hex('#f6e6d2'), blush = hex('#d9a99a'), white = hex('#fbf8ee'), shade = hex('#cfcabb'), silk = hex('#8d8fae'), dusk = hex('#666a8e'), mauve = hex('#b99dba'), night = hex('#433f5e'), gold = hex('#e8bb3c'), cloud = hex('#f4e89a'), foam = hex('#fffbe0'), teal = hex('#a8cfae')
    const pearls = (q: Pixels, a: Pt, b: Pt) => { const n = Math.hypot(b[0] - a[0], b[1] - a[1]) / 2.6; for (let i = 0; i <= n; i++) q.rect(Math.round(a[0] + ((b[0] - a[0]) * i) / n), Math.round(a[1] + ((b[1] - a[1]) * i) / n), 1, 1, foam) }
    const fold: Fill = (x, y) => { const t = Math.sin((x - cx) * e * 0.3 + Math.sin(y * 0.28 + step * 0.8) * 1.7 - y * 0.12); return t > 0.62 ? mauve : t < -0.72 ? dusk : silk }
    // Locks of hair that wave as they go: each so far along x and y, and how thick at the root.
    const locks = (q: Pixels, x: number, y: number, list: [number, number, number][]) => list.forEach(([u, v, k], i) => { const n = 22, l = Math.hypot(u, v); for (let j = 0; j <= n; j++) { const t = j / n, a = Math.sin(t * 6.5 + i * 1.9 + step * 1.57) * 2.2 * t, r = (k * (1 - t * 0.75)) / 2; q.ellipse(x + e * (u * t + (v / l) * a), Math.max(2.5, y + v * t - 5 * Math.sin(t * 3.1) - (u / l) * a), r, r, i % 3 === 1 ? shade : i % 3 === 2 ? hex('#ece6d4') : white) } })
    const blown: [number, number, number][] = [[-16, 17, 5], [-22, 14, 5], [-28, 11, 5], [-32, 6, 6], [-34, 1, 6], [-35, -4, 5], [-31, -7, 6], [-25, -7, 6], [-18, -8, 6], [-11, -7, 6]]
    const mane = (q: Pixels, x: number, y: number) => { q.ellipse(x - e * 12, y + 0.5, 13, 8.5, hex('#ece6d4')); locks(q, x, y, blown); for (let i = 0; i < 5; i++) for (let j = 4; j < 24; j++) q.rect(Math.round(x - e * j), Math.round(y - 5 + i * 2.6 + (j / 24) * (i - 2) * 2 + Math.sin(j * 0.45 + i * 1.3 + step * 1.57) * 1.3), 1, 1, i % 2 ? shade : hex('#b9b2a4')) }
    // A long ear, widest near its end, with the curl.
    const ear = (q: Pixels, a: Pt, b: Pt) => { const m: Pt = [a[0] + (b[0] - a[0]) * 0.65, a[1] + (b[1] - a[1]) * 0.65]; bar(q, a, m, 3, white, 6.4); bar(q, m, b, 6.4, white, 2); q.ellipse(m[0], m[1], 3.2, 3.2, white); q.rect(m[0] - 2, m[1] - 2, 3, 1, night); q.rect(m[0] + 1, m[1] - 1, 1, 3, night); q.rect(m[0] - 1, m[1] + 2, 2, 1, night); q.rect(m[0] - 1, m[1], 1, 1, night) }
    const puffs = (q: Pixels, list: [number, number, number][], f: RGB) => { for (const [x, y, r] of list) q.ellipse(x, y, r, r * 0.72, lit(f, 0.86)); for (const [x, y, r] of list) q.ellipse(x - 1, y - 1, r * 0.82, r * 0.55, f) }
    const wake = (q: Pixels) => { puffs(q, [[X(-22) + w, 59, 7], [X(-12), 60, 8], [X(14), 60, 8], [X(23) - w, 60, 6]], teal) }, seat = (q: Pixels) => { puffs(q, [[X(-16) - w, 61, 6], [X(-5), 61, 7], [X(7) + w, 61, 7], [X(17), 62, 5]], cloud); puffs(q, [[X(-9) + w, 63, 4.6], [X(3), 63, 5], [X(12) - w, 63.4, 4]], foam) }
    const gown = (q: Pixels, k: number) => { q.poly([[X(-5 * k), 28 + d], [X(5 * k), 28 + d], [X(8 * k), 34 + d], [X(6 * k), 41 + d], [X(12 * k) + w, 63], [X(-13 * k) + w, 63], [X(-6 * k), 41 + d], [X(-8 * k), 34 + d]], (x, y) => ((x * 3 + y * 5 + 300) % 13 < 1 ? mauve : (x + y * 2) % 9 < 1 ? dusk : night)) }
    const ribbon = (q: Pixels, x: number) => { q.poly([[x - 2, 40 + d], [x + 2, 40 + d], [x + 4 + w, 56], [x - 4 + w, 59]], gold); q.line(x, 41 + d, x + w, 57, lit(gold, 0.7)) }
    // The sleeve that is stretched out, its mouth wide open at the wrist; then the hand, palm down.
    const call = (q: Pixels, x: number) => {
      q.poly([[x + e * 18, 32 + d + s], [x + e * 24, 32 + d + s], [x + e * 22 + w, 46 + d], [x + e * 15, 49 + d + w], [x + e * 13, 42 + d]], gold)
      q.poly([[x, 28 + d], [x + e * 8, 30 + d], [x + e * 22, 30 + d + s], [x + e * 20, 37 + d], [x + e * 15 + w, 48 + d + w], [x + e * 6, 43 + d], [x - e, 37 + d]], fold); pearls(q, [x + e * 22, 31 + d + s], [x + e * 15 + w, 47 + d + w])
      bar(q, [x + e * 21, 32.5 + d + s], [x + e * 26, 32 + d + s], 3.4, skin, 3); q.line(x + e * 26, 31 + d + s, x + e * 31, 32 + d + s, skin); q.line(x + e * 26, 32 + d + s, x + e * 30, 33 + d + s, skin); q.rect(x + e * 25, 33 + d + s, 2, 2, blush)
    }
    const cape = (q: Pixels) => { q.poly([[X(-3), 29 + d], [X(-12), 25 + d], [X(-22), 27 + w], [X(-32), 23 - w], [X(-37), 27 - w], [X(-33), 33 - w], [X(-37), 40 + w], [X(-27), 41 + w], [X(-21), 46 + w], [X(-14), 43 + d], [X(-5), 41 + d]], fold); pearls(q, [X(-37), 40 + w], [X(-27), 41 + w]); pearls(q, [X(-27), 41 + w], [X(-21), 46 + w]); pearls(q, [X(-21), 46 + w], [X(-9), 42 + d]) }
    if (side) {
      wake(p); before(p, q => call(q, cx + 1)); before(p, q => gown(q, 0.8)); before(p, cape)
      before(p, q => mane(q, cx - 1, 14 + d)); before(p, q => ribbon(q, cx + 4))
      before(p, q => { q.poly([[cx - 4, 30 + d], [cx + 5, 33 + d], [cx + 9, 38 + d - s], [cx + 5, 51 + d + w], [cx - 4, 49 + d], [cx - 8, 38 + d]], fold); pearls(q, [cx + 9, 38 + d - s], [cx + 5, 50 + d + w]); q.rect(cx + 8, 38 + d - s, 2, 5, gold); bar(q, [cx + 8, 38 + d - s], [cx + 10, 32 + d - s], 3, skin, 2.4); q.rect(cx + 10, 29 + d - s, 1, 4, skin) })
      before(p, q => { const hx = cx + 1, hy = 18 + d; q.rect(hx - 2, hy + 6, 5, 6, blush); q.poly([[hx - 6, hy - 5], [hx - 1, hy - 8], [hx + 5, hy - 7], [hx + 7, hy - 2], [hx + 7, hy + 1], [hx + 9, hy + 3], [hx + 7, hy + 4], [hx + 6, hy + 8], [hx + 1, hy + 8], [hx - 5, hy + 4]], skin); q.rect(hx + 4, hy + 1, 3, 1, INK); q.set(hx + 3, hy, INK); q.rect(hx + 5, hy - 3, 2, 2, gold); q.rect(hx + 4, hy - 4, 1, 1, gold); q.rect(hx + 6, hy + 5, 1, 1, hex('#b8434c')); q.rect(hx + 3, hy + 3, 2, 1, blush) })
      before(p, q => { const hx = cx + 1, hy = 18 + d; locks(q, hx + 1, hy - 6, [[-17, -2, 6], [-16, 6, 6], [-10, 14, 6]]); q.ellipse(hx - 1, hy - 7, 5, 2.6, white) }); before(p, q => ear(q, [cx - 1, 18 + d], [cx + 1 - s, 37 + d])); before(p, seat); return
    }
    const hy = 18 + d
    if (back) {
      before(p, q => ear(q, [X(5), hy - 1], [X(14), hy + 15 + s])); before(p, q => call(q, X(4))); before(p, q => gown(q, 1)); before(p, q => { q.rect(cx - 6, 39 + d, 12, 4, gold); q.rect(cx - 6, 41 + d, 12, 1, lit(gold, 0.75)) }); before(p, cape); wake(p)
      before(p, q => { mane(q, cx, hy - 3); q.ellipse(cx, hy - 2, 8, 8.5, white); locks(q, cx, hy, [[4, 17, 6], [0, 22, 7], [-5, 24, 6], [-11, 19, 6]]); for (const u of [-4, 0, 4]) q.line(cx + u * 0.5, hy - 8, cx + u, hy + 4, shade) }); before(p, seat); return
    }
    wake(p); before(p, q => mane(q, cx, hy - 4)); before(p, cape); before(p, q => locks(q, cx + 2, hy - 5, [[13, -3, 5], [13, 4, 5], [8, -5, 6]])); before(p, q => gown(q, 1)); before(p, q => call(q, cx + 4)); before(p, q => ribbon(q, cx + 1))
    p.poly([[cx - 4, 27 + d], [cx + 4, 27 + d], [cx + 6, 29 + d], [cx, 36 + d], [cx - 6, 29 + d]], skin); p.line(cx - 7, 29 + d, cx, 37 + d, white, 2); p.line(cx + 6, 29 + d, cx, 37 + d, shade, 2)
    before(p, q => { q.poly([[cx - 8, 30 + d], [cx - 3, 35 + d], [cx + 1, 38 + d - s], [cx + 1, 44 + d], [cx - 5 + w, 52 + d], [cx - 14, 48 + d], [cx - 14, 36 + d]], fold); pearls(q, [cx + 1, 44 + d], [cx - 5 + w, 51 + d]); pearls(q, [cx - 5 + w, 52 + d], [cx - 14, 48 + d]); q.rect(cx - 1, 38 + d - s, 3, 4, gold); bar(q, [cx, 39 + d - s], [cx + 1, 34 + d - s], 3.4, skin, 3); q.rect(cx, 30 + d - s, 1, 4, skin); q.rect(cx + 2, 31 + d - s, 1, 3, skin) })
    before(p, q => { q.poly([[cx - 6, hy - 6], [cx - 3, hy - 9], [cx + 3, hy - 9], [cx + 6, hy - 6], [cx + 6, hy + 2], [cx + 3, hy + 7], [cx + 1, hy + 9], [cx - 1, hy + 9], [cx - 3, hy + 7], [cx - 6, hy + 2]], slab(skin, cx - 6, 12)) })
    p.rect(cx - 5, hy, 4, 1, INK); p.rect(cx + 1, hy, 4, 1, INK); p.set(cx - 6, hy - 1, INK); p.set(cx + 5, hy - 1, INK); p.rect(cx - 4, hy + 1, 2, 1, blush); p.rect(cx + 2, hy + 1, 2, 1, blush); p.rect(cx - 1, hy + 5, 2, 1, hex('#b8434c')); p.rect(cx - 1, hy + 2, 1, 2, blush)
    p.rect(cx - 1, hy - 4, 2, 3, gold); p.rect(cx - 3, hy - 5, 2, 1, gold); p.rect(cx + 1, hy - 5, 2, 1, gold); p.set(cx - 4, hy - 4, gold); p.set(cx + 3, hy - 4, gold)
    before(p, q => { q.ellipse(cx, hy - 10, 6, 2.6, white); curl(q, [cx - 1, hy - 10], [cx - 8, hy - 9], [cx - 8, hy + 3], 5, white, 2); curl(q, [cx + 1, hy - 10], [cx + 8, hy - 9], [cx + 8, hy + 1], 5, hex('#ece6d4'), 2); q.line(cx - 3, hy - 9, cx - 7, hy - 3, shade); q.line(cx + 3, hy - 9, cx + 7, hy - 3, shade) }); before(p, q => { ear(q, [cx - 7, hy], [cx - 4 - s, hy + 20]); ear(q, [cx + 7, hy], [cx + 17, hy + 14 + s]) }); before(p, seat)
  } },

  /** A demon who has sat still for too long: a white skull of a face in a black ruff, a violet pearl between its horns, a thin brown chest with six arms full of blades, too many feet, and a pale belly like a boulder behind it, all adrift on a round slab of stone among lanterns with faces. */
  kagemaro: { w: 92, h: 70, body: 42, flies: true, glow: 0.05, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = 46, s = legs(step), d = sink(step), X = (u: number) => cx + e * u
    const belly = hex('#dfa887'), fold = hex('#b67a62'), hide = hex('#b06a50'), dark = hex('#7a4238'), stone = hex('#8b8f74'), edge = hex('#585c4c'), steel = hex('#eef0f8'), horn = hex('#9a5f42'), pearl = hex('#8f7fd8'), bone = hex('#fbf8f4'), red = hex('#8a2430')
    const slabOf = (q: Pixels) => { q.ellipse(cx, 62, 43, 6, edge); q.ellipse(cx, 59.5, 43, 6, (x, y) => ((x * 7 + y * 11) % 23 < 2 ? edge : y < 57 ? lit(stone, 1.15) : stone)); for (const u of [-30, -12, 9, 27]) q.rect(cx + u, 65 + (u % 2), 3, 1, lit(edge, 0.7)) }
    const sack = (q: Pixels, x: number, rx: number, ry: number) => {
      const y = 57 - ry + d; q.ellipse(x, y, rx + d, ry, lit(belly, 0.72)); const inside = (f: RGB): Fill => (a, b) => (((a + 0.5 - x) / (rx + d)) ** 2 + ((b + 0.5 - y) / ry) ** 2 <= 1 ? f : null); q.ellipse(x - rx * 0.07, y - ry * 0.16, rx * 0.97, ry * 0.94, inside(belly)); q.ellipse(x - rx * 0.2, y - ry * 0.42, rx * 0.66, ry * 0.5, inside(lit(belly, 1.2))); for (const [u, v, r] of [[-0.55, -0.5, 4], [0.6, -0.35, 3], [-0.75, 0.15, 3], [0.72, 0.3, 4], [-0.2, -0.75, 3], [0.25, -0.78, 2]]) { q.ellipse(x + u * rx, y + v * ry, r, r * 0.8, lit(belly, 1.3)); q.line(x + u * rx - r + 1, y + v * ry + r * 0.8, x + u * rx + r - 2, y + v * ry + r * 0.8, fold) }
    }
    const leg = (q: Pixels, a: Pt, k: Pt, f: Pt, wide: number, t: number, dir = 0) => { limb(q, [a, k, f], wide, lit(hide, t), wide * 0.6); q.rect(f[0] - 2 + dir, f[1] + 0.5, 5, 2, lit(hide, t * 1.1)); for (const u of [0, 2, 4]) q.rect(f[0] - 2 + dir + u, f[1] + 2, 1, 1, dark) }
    const saber = (q: Pixels, a: Pt, c: Pt, b: Pt, w = 3.6) => { curl(q, a, c, b, w, steel, 1); q.rect(a[0] - 1, a[1] - 1, 3, 3, GOLD) }
    const arm = (q: Pixels, at: Pt[], t = 1) => { limb(q, at, 4, lit(hide, t), 2.8); const h = at[at.length - 1]; q.ellipse(h[0], h[1], 2, 2, lit(hide, t * 1.15)) }
    const lantern = (q: Pixels, x: number, y: number, face: boolean) => { q.poly([[x - 2, y - 6], [x + 2, y - 6], [x + 3, y - 3], [x + 3, y + 2], [x + 1, y + 6], [x - 1, y + 6], [x - 3, y + 2], [x - 3, y - 3]], slab(red, x - 3, 6)); q.rect(x - 2, y - 6, 4, 1, hex('#4a1018')); if (face) { q.rect(x - 2, y - 2, 2, 1, EMBERS); q.rect(x + 1, y - 2, 1, 1, EMBERS); q.rect(x - 1, y + 2, 2, 2, INK) } }
    const EMBERS = hex('#ffb04a'), bob = (i: number) => [0, 1, 2, 1][(step + i) % 4]
    const horns = (q: Pixels, x: number, y: number, n: number) => { for (const u of [-1, 1]) { curl(q, [x + u * 4 * n, y], [x + u * 11 * n, y - 4], [x + u * 7 * n, y - 10], 4.6, u < 0 ? horn : lit(horn, 0.8), 1.4); q.rect(x + u * 7 * n - 0.5, y - 5, 2, 1, dark); q.rect(x + u * 6.6 * n - 0.5, y - 8, 2, 1, dark) } }
    const gem = (q: Pixels, x: number, y: number) => { q.ellipse(x, y, 4.4, 4.4, ball(pearl, x, y, 4.4, 4.4)); q.rect(x - 2, y - 3, 2, 2, WHITE) }
    slabOf(p)
    if (side) {
      before(p, q => lantern(q, 12, 15 + bob(0), true)); before(p, q => lantern(q, 86, 22 + bob(2), true)); before(p, q => sack(q, 32, 25, 20))
      before(p, q => { leg(q, [40, 46 + d], [45 + s, 48], [43 - s * 2, 57 - (s < 0 ? 1 : 0)], 5, 0.72, 1); leg(q, [20, 48], [14, 50], [15 + s * 2, 58 - (s > 0 ? 1 : 0)], 5, 0.8) })
      before(p, q => { arm(q, [[58, 30 + d], [66, 36 + d], [73, 32 + d]], 0.75); saber(q, [73, 32 + d], [75, 20 + s], [80, 10 + d]) })
      before(p, q => { leg(q, [55, 46 + d], [61 - s, 50], [60 + s * 2, 59 - (s < 0 ? 1 : 0)], 5, 0.8, 1) })
      before(p, q => { q.poly([[50, 24 + d], [60, 23 + d], [64, 30 + d], [60, 37 + d], [62, 44 + d], [58, 51 + d], [49, 50 + d], [47, 38 + d]], slab(hide, 46, 18)); for (const v of [32, 35, 38]) q.line(57, v + d, 61, v + d, dark); q.line(49, 44 + d, 62, 44 + d, dark); q.ellipse(60, 46 + d, 2, 2.6, hex('#4f8a4a')) })
      before(p, q => { leg(q, [52, 48 + d], [57 + s, 53], [53 - s * 2, 60 - (s > 0 ? 1 : 0)], 5.4, 1, 1); leg(q, [44, 48 + d], [37 - s, 50], [38 + s * 2, 60 - (s < 0 ? 1 : 0)], 5, 0.95) })
      before(p, q => { arm(q, [[53, 32 + d], [58, 42 + d], [66, 41 + d]]); saber(q, [66, 41 + d], [76, 46 + d + s], [82, 38 + d + s]) }); before(p, q => { arm(q, [[50, 35 + d], [50, 46 + d], [58, 49 + d]], 0.95); bar(q, [54, 48 + d], [72, 53 + d - s], 2, dark, 1.2) })
      before(p, q => { q.ellipse(54, 21 + d, 11, 9, ball(belly, 54, 21 + d, 11, 9)); for (const [u, v] of [[-8, -3], [-9, 3], [-4, -7], [-3, 7]]) q.ellipse(54 + u, 21 + d + v, 2.6, 2.2, lit(belly, 1.2)); q.ellipse(58, 19 + d, 7.5, 8, INK) })
      before(p, q => horns(q, 58, 13 + d, 0.7)); before(p, q => gem(q, 58, 7 + d))
      before(p, q => { q.poly([[55, 12 + d], [62, 11 + d], [65, 16 + d], [68, 19 + d], [67, 21 + d], [65, 25 + d], [59, 24 + d], [56, 19 + d]], bone); q.rect(62, 16 + d, 3, 2, INK); q.rect(67, 19 + d, 1, 1, INK); for (const u of [61, 63, 65]) q.rect(u, 22 + d, 1, 2, INK) }); return
    }
    for (const [u, v, i] of [[-38, 27, 0], [-33, 9, 1], [40, 21, 2]]) before(p, q => lantern(q, X(u), v + bob(i), !back))
    const swords = (q: Pixels) => { arm(q, [[X(10), 29 + d], [X(19), 32 + d], [X(25), 30 + d]], 0.85); saber(q, [X(25), 30 + d], [X(28), 18 + s], [X(34), 7 + d]); bar(q, [X(25), 30 + d], [X(21), 44 + d], 1.8, dark) }
    const low = (q: Pixels) => { arm(q, [[X(9), 35 + d], [X(18), 40 + d], [X(28), 43 + d]], 0.85); saber(q, [X(28), 43 + d], [X(36), 51 + d], [X(42), 44 + d + s]) }
    const cross = (q: Pixels) => { arm(q, [[X(-10), 29 + d], [X(-19), 35 + d], [X(-22), 43 + d]]); saber(q, [X(-22), 43 + d], [X(-12), 47 + d], [X(-2), 37 + d + s], 4) }, hook = (q: Pixels) => { arm(q, [[X(-9), 31 + d], [X(-15), 38 + d], [X(-18), 37 + d]], 0.9); saber(q, [X(-18), 36 + d], [X(-16), 28 + d], [X(-4), 29 + d - s], 3.6) }, rod = (q: Pixels) => { arm(q, [[X(-8), 36 + d], [X(-16), 46 + d], [X(-25), 49 + d]], 0.95); bar(q, [X(-34), 50 + d - s], [X(-15), 48 + d + s], 2, dark) }
    const torso = (q: Pixels) => { q.poly([[cx - 11, 26 + d], [cx + 11, 26 + d], [cx + 10, 33 + d], [cx + 6, 39 + d], [cx + 10, 46 + d], [cx + 7, 52 + d], [cx - 7, 52 + d], [cx - 10, 46 + d], [cx - 6, 39 + d], [cx - 10, 33 + d]], slab(hide, cx - 10, 20)) }
    const tail = (q: Pixels) => { curl(q, [X(4), 54], [X(8), 65], [X(20), 62], 2.4, dark, 2); curl(q, [X(20), 62], [X(30), 60 + s], [X(27), 56 + s], 2, dark, 1.4) }
    const feet = (q: Pixels, t: number) => { leg(q, [cx - 5, 50 + d], [cx - 7, 54], [cx - 7 - s, 61 - (s > 0 ? 2 : 0)], 5, t); leg(q, [cx + 5, 50 + d], [cx + 7, 54], [cx + 7 - s, 61 - (s < 0 ? 2 : 0)], 5, t * 0.85) }
    const knees = (q: Pixels) => { for (const u of [-1, 1]) { leg(q, [cx + u * 10, 50 + d], [cx + u * 17, 48 + s * u], [cx + u * 18 + s, 60 - (s * u < 0 ? 2 : 0)], 6, u < 0 ? 0.95 : 0.8); leg(q, [cx + u * 24, 50], [cx + u * 30, 50 - s * u], [cx + u * 31 - s, 59 - (s * u > 0 ? 2 : 0)], 4.4, u < 0 ? 0.85 : 0.7) } }
    const ruff = (q: Pixels) => { q.ellipse(cx, 21 + d, 14, 10, ball(belly, cx, 21 + d, 14, 10)); for (const [u, v] of [[-12, -4], [-13, 2], [-9, 7], [-8, -8], [12, -4], [13, 2], [9, 7], [8, -8]]) q.ellipse(cx + u, 21 + d + v, 3, 2.6, lit(belly, u < 0 ? 1.22 : 0.95)) }
    if (back) {
      before(p, swords); before(p, low); before(p, cross); before(p, rod); before(p, knees); before(p, ruff); before(p, q => { q.ellipse(cx, 15 + d, 8, 6, INK) }); before(p, q => horns(q, cx, 13 + d, 1)); before(p, q => gem(q, cx, 7 + d))
      before(p, q => { sack(q, cx, 31, 19); for (const v of [-8, 0, 8]) q.ellipse(cx, 38 + v + d, 2, 1.6, lit(fold, 1.1)); q.line(cx, 24 + d, cx, 54 + d, fold) }); before(p, q => { curl(q, [cx, 54], [cx + 2, 63], [cx - 14, 62], 2.6, dark, 2); curl(q, [cx - 14, 62], [cx - 24, 60 + s], [cx - 20, 56 + s], 2, dark, 1.4) }); return
    }
    before(p, q => sack(q, cx, 33, 19)); before(p, knees); before(p, q => feet(q, 1)); before(p, rod); before(p, torso)
    for (const v of [33, 36, 39]) { p.rect(cx - 4, v + d, 3, 1, dark); p.rect(cx + 1, v + d, 3, 1, dark) } p.line(cx - 7, 30 + d, cx - 1, 31 + d, dark); p.line(cx + 1, 31 + d, cx + 6, 30 + d, dark)
    p.rect(cx - 9, 45 + d, 18, 1, dark); before(p, q => q.poly([[cx - 4, 46 + d], [cx + 4, 46 + d], [cx, 52 + d]], hex('#4f8a4a'))); p.rect(cx - 1, 47 + d, 2, 2, hex('#8fd08a')); before(p, tail)
    before(p, ruff); p.ellipse(cx, 19 + d, 9.5, 9, INK); before(p, low); before(p, swords); before(p, cross); before(p, hook); before(p, q => horns(q, cx, 13 + d, 1)); before(p, q => gem(q, cx, 7 + d))
    p.poly([[cx - 6, 13 + d], [cx + 6, 13 + d], [cx + 6, 18 + d], [cx + 4, 21 + d], [cx + 3, 26 + d], [cx - 3, 26 + d], [cx - 4, 21 + d], [cx - 6, 18 + d]], slab(bone, cx - 6, 12)); p.rect(cx - 5, 16 + d, 3, 2, INK); p.rect(cx + 2, 16 + d, 3, 2, INK); p.rect(cx - 2, 15 + d, 1, 1, INK); p.rect(cx + 1, 15 + d, 1, 1, INK); p.rect(cx - 1, 20 + d, 2, 1, INK); for (const u of [-3, -1, 1]) p.rect(cx + u, 23 + d, 1, 2, INK)
  } },

  /** A bone-white brute with more arms than anyone asked for: huge horns that sweep out and up, a long face all mouth and pink tongue, black spikes down its back that smoke like chimneys in pink, and a ring of sulky red heads, stitched like baseballs, that drift around it. */
  adamaro: { w: 98, h: 74, body: 44, glow: 0.06, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', cx = side ? 42 : 49, s = legs(step), d = sink(step), foot = 72
    const bone = hex('#d2c6ac'), shade = hex('#94866f'), dark = hex('#4a3d3a'), soot = hex('#2b2228'), red = hex('#b8352c'), pink = hex('#f0607c'), maw = hex('#5c1626')
    const hand = (q: Pixels, [x, y]: Pt, dx: number, dy: number, f: RGB) => { q.ellipse(x, y, 3.2, 3, f); for (const k of [-0.9, -0.3, 0.3, 0.9]) { const c = Math.cos(k), n = Math.sin(k), u = dx * c - dy * n, v = dx * n + dy * c; bar(q, [x + u * 2, y + v * 2], [x + u * 5, y + v * 5], 2, f, 1.6); q.rect(Math.round(x + u * 6), Math.round(y + v * 6), 1, 1, soot); q.rect(Math.round(x + u * 7), Math.round(y + v * 7), 1, 1, soot) } }
    const arm = (q: Pixels, at: Pt[], wide: number, t: number, dx: number, dy: number) => { const f = lit(bone, t), a = at[0], b = at[1]; limb(q, at, wide, f, wide * 0.62); q.ellipse((a[0] * 2 + b[0]) / 3, (a[1] * 2 + b[1]) / 3, wide * 0.62, wide * 0.62, ball(f, (a[0] * 2 + b[0]) / 3, (a[1] * 2 + b[1]) / 3, wide * 0.62, wide * 0.62)); q.line(b[0], b[1] + wide * 0.3, at[2][0], at[2][1] + 1, lit(shade, t)); hand(q, at[at.length - 1], dx, dy, f) }
    const spike = (q: Pixels, a: Pt, b: Pt) => { const m: Pt = [a[0] + (b[0] - a[0]) * 0.4, a[1] + (b[1] - a[1]) * 0.4]; bar(q, a, m, 6, bone, 4.6); bar(q, m, b, 4.6, soot, 2.4); q.line(m[0], m[1] - 1, b[0], b[1] - 1, dark) }
    const head = (q: Pixels, x: number, y: number, r: number, to: number) => { q.ellipse(x, y, r, r * 1.15, ball(red, x, y, r, r * 1.15)); for (const u of [-1, 1]) if (to !== u) q.rect(x + u * r - (u > 0 ? 1 : 0.5), y - 1, 2, 3, lit(red, 0.75)); q.line(x - r * 0.5, y - r * 0.8, x + r * 0.3, y - r * 0.7, maw); for (const u of [-2, 0, 2]) q.rect(x + u - 0.5, y - r * 0.8 - 1, 1, 3, maw); if (to > 1) return; const l = x + to * 1.5; q.rect(l - 3, y, 2, 1, soot); q.rect(l + 1, y, 2, 1, soot); q.rect(l - 1, y + 1, 2, 2, lit(red, 1.3)); q.rect(l - 2, y + 4, 4, 1, soot); q.rect(l - 3, y + 5, 1, 1, soot); q.rect(l + 2, y + 5, 1, 1, soot) }
    const bob = (i: number) => [0, 1, 2, 1][(step + i) % 4]
    const leg = (q: Pixels, a: Pt, k: Pt, x: number, lift: number, t: number, dir: number) => { const f = lit(bone, t); limb(q, [a, k, [x, foot - 4 - lift]], 9, f, 5.4); q.line(k[0] - 1, k[1] + 2, x - 1, foot - 5 - lift, lit(shade, t)); q.rect(x - 4 + dir, foot - 3 - lift, 9, 3, f); for (const u of [0, 3, 6]) q.rect(x - 4 + dir + u + (dir > 0 ? 1 : 0), foot - 1 - lift, 2, 1, soot) }
    if (side) {
      before(p, q => head(q, 11, 42 + bob(0), 5.4, 1)); before(p, q => head(q, 80, 12 + bob(2), 4.4, -1))
      before(p, q => leg(q, [cx - 4, 50 + d], [cx - 4 - s * 3, 58], cx - 6 - s * 6, s < 0 ? 2 : 0, 0.7, 2))
      before(p, q => { arm(q, [[cx + 8, 28 + d], [cx + 20, 30 + d], [cx + 28, 23 + d + s]], 7, 0.72, 0.6, -0.8) }); before(p, q => arm(q, [[cx + 2, 42 + d], [cx + 10, 50 + d], [cx + 20, 51 + d - s]], 6, 0.72, 0.9, 0.3))
      for (const [a, b] of [[[cx - 2, 24], [cx - 10, 6]], [[cx - 8, 28], [cx - 23, 12]], [[cx - 11, 35], [cx - 30, 25]], [[cx - 10, 43], [cx - 30, 42]]] as [Pt, Pt][]) before(p, q => spike(q, [a[0], a[1] + d], [b[0], b[1] + d]))
      before(p, q => { q.poly([[cx - 11, 26 + d], [cx, 20 + d], [cx + 11, 23 + d], [cx + 13, 32 + d], [cx + 5, 42 + d], [cx + 5, 53 + d], [cx - 8, 54 + d], [cx - 11, 44 + d], [cx - 14, 35 + d]], ball(bone, cx, 36 + d, 14, 18)); q.line(cx + 2, 38 + d, cx + 8, 35 + d, shade); for (const v of [43, 47]) q.line(cx - 1, v + d, cx + 4, v + d, shade); q.rect(cx - 8, 52 + d, 13, 5, soot) })
      before(p, q => leg(q, [cx - 2, 53 + d], [cx + 1 + s * 3, 60], cx - 2 + s * 6, s > 0 ? 2 : 0, 1, 2))
      before(p, q => arm(q, [[cx - 5, 44 + d], [cx - 8 - s, 54 + d], [cx + 2 - s * 2, 58 + d]], 6, 0.9, 0.7, 0.7)); before(p, q => arm(q, [[cx - 1, 36 + d], [cx + 7, 46 + d], [cx + 18, 42 + d + s]], 6.4, 1, 1, 0))
      const hx = cx + 16, hy = 21 + d
      before(p, q => { curl(q, [hx - 2, hy - 6], [hx - 15, hy - 5], [hx - 13, hy - 18], 7, (_x, y) => (y < hy - 13 ? soot : y < hy - 9 ? dark : bone), 1.6) })
      before(p, q => { q.poly([[hx - 7, hy - 8], [hx + 2, hy - 9], [hx + 6, hy - 4], [hx + 9, hy], [hx + 7, hy + 3], [hx + 5, hy + 14], [hx, hy + 16], [hx - 4, hy + 8], [hx - 8, hy + 2]], ball(bone, hx, hy, 9, 13)); q.poly([[hx + 3, hy + 3], [hx + 8, hy + 3], [hx + 6, hy + 13], [hx + 2, hy + 12]], maw); q.poly([[hx + 1, hy - 4], [hx + 7, hy - 1], [hx + 2, hy]], soot); q.rect(hx + 3, hy - 2, 3, 1, hex('#ff9ad0')); q.line(hx - 2, hy + 1, hx, hy + 9, shade) })
      before(p, q => { q.poly([[hx + 4, hy + 4], [hx + 8, hy + 5], [hx + 11 + d, hy + 13], [hx + 8 + d, hy + 16], [hx + 5, hy + 11]], pink) }); before(p, q => { bar(q, [hx, hy - 7], [hx - 1, hy - 18], 5, soot, 3) })
      before(p, q => curl(q, [hx, hy - 6], [hx + 15, hy - 8], [hx + 10, hy - 19], 6, (_x, y) => (y < hy - 14 ? soot : y < hy - 10 ? dark : lit(bone, 1.08)), 1.6))
      before(p, q => arm(q, [[cx - 2, 29 + d], [cx - 2 + s * 2, 41 + d], [cx + 12 + s * 3, 49 + d]], 10, 1.05, 0.95, 0.3)); before(p, q => head(q, 68, 60 + bob(1), 5.4, 1)); return
    }
    const e = back ? -1 : 1, X = (u: number) => cx + e * u
    for (const [u, v, r, i] of [[-41, 38, 5.2, 0], [-36, 8, 4.2, 1], [41, 13, 4.2, 2]]) before(p, q => head(q, X(u), v + bob(i), r, back ? 2 : 0))
    const spikes = (q: Pixels) => { for (const [a, b] of [[[7, 24], [14, 5]], [[11, 26], [26, 9]], [[13, 33], [33, 25]], [[11, 42], [33, 41]], [[-9, 24], [-13, 6]], [[-12, 30], [-29, 20]]] as [Pt, Pt][]) spike(q, [X(a[0]), a[1] + d], [X(b[0]), b[1] + d]) }
    const trunk = (q: Pixels) => { q.poly([[cx - 15, 27 + d], [cx - 7, 22 + d], [cx + 7, 22 + d], [cx + 15, 27 + d], [cx + 14, 36 + d], [cx + 8, 44 + d], [cx + 9, 54 + d], [cx - 9, 54 + d], [cx - 8, 44 + d], [cx - 14, 36 + d]], ball(bone, cx, 37 + d, 16, 18)) }
    const limbs = (q: Pixels) => { leg(q, [cx - 5, 53 + d], [cx - 9, 60], cx - 8, s > 0 ? 3 : 0, back ? 0.8 : 1, 0); leg(q, [cx + 5, 53 + d], [cx + 9, 60], cx + 8, s < 0 ? 3 : 0, back ? 1 : 0.8, 0) }
    const arms: ((q: Pixels) => void)[] = [
      q => arm(q, [[X(9), 43 + d], [X(20), 50 + d], [X(24), 59 + d - s]], 6, 0.78, e * 0.3, 0.95), q => arm(q, [[X(-9), 43 + d], [X(-19), 51 + d], [X(-24), 59 + d + s]], 6, 0.92, e * -0.3, 0.95),
      q => arm(q, [[X(11), 36 + d], [X(23), 36 + d], [X(33), 42 + d + s]], 6.6, 0.84, e * 0.8, 0.6), q => arm(q, [[X(-11), 36 + d], [X(-23), 41 + d], [X(-31), 49 + d - s]], 6.6, 0.95, e * -0.7, 0.7),
    ], big: ((q: Pixels) => void)[] = [q => arm(q, [[X(14), 29 + d], [X(20), 42 + d], [X(13) - e * s, 51 + d]], 10, 0.9, e * -0.4, 0.9), q => arm(q, [[X(-13), 30 + d], [X(-24), 36 + d], [X(-31), 26 + d + s]], 8.6, 1.05, e * -0.25, -1)]
    const hy = 22 + d
    const horns = (q: Pixels) => { for (const u of [-1, 1]) curl(q, [cx + u * 4, hy - 4], [cx + u * 34, hy - 3], [cx + u * 17, hy - 18], 8, (_x, y) => (y < hy - 14 ? soot : y < hy - 10 ? dark : u < 0 ? lit(bone, 1.08) : bone), 1.6); bar(q, [cx, hy - 6], [cx, hy - 19], 5, soot, 3) }
    if (back) {
      before(p, limbs); before(p, big[1]); before(p, horns); before(p, q => q.ellipse(cx, hy - 2, 7, 8, ball(bone, cx, hy - 2, 7, 8))); before(p, big[0]); for (const a of arms) before(p, a); before(p, trunk); p.rect(cx - 9, 53 + d, 18, 4, soot); p.line(cx - 1, 28 + d, cx - 1, 50 + d, shade); for (const u of [-1, 1]) { p.line(cx + u * 4, 32 + d, cx + u * 10, 36 + d, shade); p.line(cx + u * 3, 42 + d, cx + u * 7, 40 + d, shade) } before(p, spikes); return
    }
    before(p, spikes); before(p, limbs); for (const a of arms) before(p, a); before(p, trunk); p.rect(cx - 8, 53 + d, 16, 4, soot)
    for (const u of [-1, 1]) { p.line(cx + u * 2, 40 + d, cx + u * 9, 37 + d, shade); p.line(cx + u * 2 - 1, 44 + d, cx + u * 5 - 1, 44 + d, shade); p.line(cx + u * 2 - 1, 48 + d, cx + u * 5 - 1, 48 + d, shade) }
    for (const a of big) before(p, a); before(p, horns)
    before(p, q => { q.poly([[cx - 8, hy - 7], [cx - 3, hy - 10], [cx + 3, hy - 10], [cx + 8, hy - 7], [cx + 8, hy], [cx + 6, hy + 9], [cx + 4, hy + 16], [cx - 4, hy + 16], [cx - 6, hy + 9], [cx - 8, hy]], slab(bone, cx - 8, 16)); q.ellipse(cx, hy + 7, 4.4, 7.6, maw); for (const u of [-3, 2]) q.rect(cx + u, hy, 1, 2, WHITE); q.ellipse(cx, hy + 9 + (step === 1 ? 1 : 0), 2.8, 6, pink); q.rect(cx - 1, hy + 6, 1, 7, lit(pink, 0.75)) })
    for (const u of [-1, 1]) { p.poly([[cx + u * 8, hy - 6], [cx + u * 2, hy - 2], [cx + u * 3, hy], [cx + u * 7, hy - 1]], soot); p.rect(cx + (u < 0 ? -6 : 3), hy - 3, 3, 1, hex('#ff9ad0')) } before(p, q => head(q, 82, 60 + bob(3), 5.4, 0))
  }, spark(p, view, step) {
    // Pink smoke from every chimney.
    const d = sink(step), smoke: Pt[] = view === 'side' ? [[32, 4], [19, 10], [11, 22], [11, 40], [57, 2]] : ([[14, 4], [27, 7], [34, 23], [35, 39], [-14, 4], [-30, 18], [0, 2]] as Pt[]).map(([u, v]) => [49 + (view === 'back' ? -u : u), v])
    smoke.forEach(([x, y], i) => { const k = (step + i) % 4; for (let j = 0; j < 4; j++) { const u = x + Math.sin(k * 1.57 + j * 1.3) * 1.4 + (x < 49 ? -j : j) * 0.9, v = y + d - j * 1.8; if (v > 1.5) p.rect(Math.round(u), Math.round(v), j === 1 ? 2 : 1, 2, (j + k) % 2 ? hex('#ff8ad0') : hex('#d86ae0')) } })
  } },

  /** A thunderhead that has stood up to look around: a dark pile of cloud with a small round head, two pale green eyes, hands that are only three curled wisps, green lightning all down its front and stones that hang in the air; at its foot a crag with one bent tree. */
  arashi: { w: 96, h: 74, body: 43, flies: true, glow: 0.1, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = 48, d = sink(step), w = [0, 1, 0, -1][step % 4], X = (u: number) => cx + e * u
    const ash = hex('#8d8790'), slate = hex('#645d69'), coal = hex('#433c49'), pitch = hex('#2c2733'), gleam = hex('#d9d492'), rock = hex('#2a242c')
    const SMOKE = [pitch, coal, slate, ash, mix(ash, gleam, 0.5)]
    // Puffs that run together: the whole of them in the darkest shade, then less and less of each in lighter ones, up and toward the yellow of the sky. The last number of a puff is how much light it gets.
    const billow = (q: Pixels, at: [number, number, number, number][]) => { for (let k = 0; k < 5; k++) for (const [u, v, r, t] of at) { const n = r - Math.max(0, k - Math.floor(t)) * 2.1 - k * 0.5; if (n > 1.5 && k < t + 2.4) q.ellipse(X(u + k * 0.8), v - k * 1.1, n, n * 0.84, SMOKE[k]) } }
    // Rows of puffs from the top down, each row so far out to the one side and the other, its ends stirring; darker below and behind.
    const heap = (q: Pixels, rows: [number, number, number][]) => billow(q, rows.flatMap(([y, l, r], k) => { const n = Math.max(1, Math.round((l + r) / 10)); return Array.from({ length: n + 1 }, (_, i): [number, number, number, number] => { const t = i / n, end = Math.abs(t - 0.5) * 2; return [-l + (l + r) * t + w * end * (k % 2 ? 1.4 : -1.4), y + ((i * 3 + k) % 3) * 1.4 - 1, 8.4 - end * end * 3 + ((i * 7 + k * 5) % 3), 3 - (y - 28) * 0.085 + (t - 0.5) * 1.6] }) }))
    const wisps = (q: Pixels, list: [Pt, Pt, Pt, number, RGB][]) => { for (const [a, c, b, k, f] of list) curl(q, [X(a[0]), a[1]], [X(c[0]), c[1] + w], [X(b[0]), b[1] - w], k, f, 1) }
    const claw = (q: Pixels, x: number, y: number, dir: number, f: RGB) => { for (const [a, c, b] of [[[0, 2], [5, -9], [10, -3]], [[1, 4], [8, -3], [12, 4]], [[0, 6], [6, 4], [9, 10]]] as [Pt, Pt, Pt][]) curl(q, [x + dir * a[0], y + a[1]], [x + dir * c[0], y + c[1] + w], [x + dir * b[0], y + b[1] + w], 4.4, f, 1); q.ellipse(x, y + 4, 4, 4, f) }
    const shard = (q: Pixels, x: number, y: number, r: number) => { q.poly([[x - r * 0.5, y - r], [x + r * 0.7, y - r * 0.7], [x + r * 0.6, y + r * 0.3], [x - r * 0.1, y + r * 1.3], [x - r * 0.8, y + r * 0.2]], rock); q.rect(x - 1, y - r * 0.6, 2, 1, slate) }
    const bob = (i: number) => [0, 1, 2, 1][(step + i) % 4]
    const crag = (q: Pixels) => { const x = X(-30); q.poly([[x - 7, 72], [x - 4, 62], [x + 3, 61], [x + 7, 66], [x + 10, 72]], slab(pitch, x - 7, 16)); q.line(x, 61, x - 2, 56, hex('#6a4a34')); q.line(x - 2, 56, x + 2, 53, hex('#6a4a34')); q.ellipse(x + 3, 52, 4.4, 2.4, hex('#8a5a3c')); q.ellipse(x - 3, 54.5, 3, 1.8, hex('#8a5a3c')) }
    const peaks = (q: Pixels) => { for (const [u, h, r] of [[-38, 9, 8], [28, 12, 9], [39, 8, 7]]) { const x = X(u); q.poly([[x - r, 72], [x, 72 - h], [x + r, 72]], (a, b) => (b < 72 - h * 0.45 ? WHITE : a > x ? hex('#8d92a8') : hex('#b8bccb'))) } }
    const skull = (q: Pixels, at: [number, number, number, number][]) => billow(q, at.map(([u, v, r, t]) => [u, v + d, r, t]))
    peaks(p)
    if (side) {
      wisps(p, [[[-26, 48], [-36, 50], [-42, 43], 7, coal], [[-24, 54], [-34, 58], [-38, 53], 5, pitch], [[-16, 32], [-26, 30], [-30, 24], 6, slate]])
      heap(p, [[28 + d, 10, 8], [33 + d, 17, 12], [39 + d, 25, 15], [45, 33, 16], [51, 28, 14], [57, 11, 9], [63, 7, 8], [68, 11, 13]])
      before(p, q => skull(q, [[-6, 16, 6, 0.8], [0, 10, 8, 2], [6, 11, 7, 2.6], [-2, 15, 8, 1.4], [6, 16, 7, 1.6], [11, 17, 4, 1.6]])); before(p, q => claw(q, 72, 26 + d, 1, ash)); before(p, q => claw(q, 68, 42 - d, 1, slate))
      p.poly([[54, 11 + d], [62, 13 + d], [61, 16 + d], [56, 15 + d]], pitch); for (const [x, y, r, i] of [[20, 14, 3.4, 0], [33, 6, 2, 1], [76, 12, 3.6, 2], [86, 20, 2, 3], [88, 52, 2.6, 1]]) before(p, q => shard(q, x, y + bob(i), r)); before(p, crag); return
    }
    wisps(p, [[[-34, 48], [-44, 50], [-45, 41], 7, coal], [[-28, 55], [-38, 58], [-42, 52], 5, pitch], [[28, 47], [41, 50], [43, 43], 6, slate], [[20, 55], [33, 58], [37, 52], 5, coal]])
    heap(p, [[27 + d, 11, 12], [32 + d, 19, 19], [38 + d, 28, 25], [44, 33, 27], [50, 30, 23], [56, 15, 13], [62, 8, 8], [68, 13, 12]])
    before(p, q => skull(q, [[-7, 15, 6.5, 1.2], [7, 14, 6.5, 2.4], [-3, 9, 6.5, 1.6], [4, 9, 7, 2.6], [0, 15, 9, 1.4], [0, 18, 7, 1]]))
    before(p, q => claw(q, X(32), 24 + d, e, ash)); before(p, q => claw(q, X(-32), 24 - d, -e, slate))
    if (!back) { for (const u of [-1, 1]) p.poly([[cx + u * 9, 10 + d], [cx + u * 2, 14 + d], [cx + u * 2, 17 + d], [cx + u * 8, 16 + d]], pitch) }
    for (const [u, v, r, i] of [[-25, 14, 2.6, 0], [-16, 23, 3, 1], [24, 8, 3.6, 2], [19, 17, 2, 3], [40, 13, 2, 1], [15, 30, 3, 0]]) before(p, q => shard(q, X(u), v + bob(i), r)); before(p, crag)
  }, spark(p, view, step) {
    const d = sink(step), volt = hex('#c6f27c'), hot = hex('#f4ffd0'), e = view === 'back' ? -1 : 1
    const bolt = (at: Pt[], f = volt) => at.forEach((a, i) => { if (i) p.line(at[i - 1][0], at[i - 1][1], a[0], a[1], f) }), on = (a: Pt[], k: number) => { if (step % 4 !== k) bolt(view === 'side' ? a.map(([u, v]) => [48 + u * 0.55 + 4, v]) : a.map(([u, v]) => [48 + e * u, v])) }
    on([[9, 21], [12, 27], [9, 32], [13, 37], [7, 42], [2, 44], [0, 49]], 0); on([[13, 37], [17, 40], [16, 44]], 0); on([[-6, 47], [-9, 52], [-5, 55], [-8, 60], [-4, 63]], 1); on([[-5, 55], [0, 57], [2, 62]], 1); on([[20, 47], [17, 51], [20, 55], [18, 60]], 2); on([[8, 50], [11, 54], [8, 58], [10, 62]], 3); on([[-22, 32], [-25, 36], [-21, 40], [-23, 44]], 2); on([[4, 1], [8, 4], [14, 2], [17, 6]], 3)
    if (view === 'front') for (const u of [-1, 1]) { p.poly([[48 + u * 8, 11 + d], [48 + u * 3, 14 + d], [48 + u * 3, 16 + d], [48 + u * 7, 15 + d]], volt); p.rect(48 + (u < 0 ? -6 : 4), 13 + d, 2, 2, hot) } else if (view === 'side') { p.poly([[55, 12 + d], [62, 14 + d], [60, 16 + d], [56, 15 + d]], volt); p.rect(58, 13 + d, 2, 2, hot) }
  } },
} satisfies Record<string, Beast>
