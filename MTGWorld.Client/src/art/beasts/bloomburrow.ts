import { type Fill, hex, lit, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, INK, legs, sink, WHITE } from './tools.ts'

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
/** A leaf from its stalk to its point, lighter on one side of the rib. */
const leaf = (p: Pixels, [x0, y0]: Pt, [x1, y1]: Pt, wide: number, f: RGB) => {
  const n = Math.hypot(x1 - x0, y1 - y0) || 1, u = (-(y1 - y0) / n) * wide * 0.5, v = ((x1 - x0) / n) * wide * 0.5, mx = x0 + (x1 - x0) * 0.42, my = y0 + (y1 - y0) * 0.42
  p.poly([[x0, y0], [mx + u, my + v], [x1, y1], [mx - u, my - v]], f); p.poly([[x0, y0], [mx + u, my + v], [x1, y1]], lit(f, 0.76))
}
/** Tongues of flame licking up from a line, kept off what is solid already. */
const flames = (p: Pixels, [x0, y0]: Pt, [x1, y1]: Pt, tall: number, lean: number, step: number, hues: RGB[]) => {
  const n = Math.max(3, Math.round(Math.hypot(x1 - x0, y1 - y0) / 3.2)), was = new Pixels(p.w, p.h)
  was.data.set(p.data)
  hues.forEach((c, k) => {
    for (let i = 0; i <= n; i++) {
      const t = i / n, x = x0 + (x1 - x0) * t, y = y0 + (y1 - y0) * t, h = tall * (0.72 + 0.28 * Math.sin(i * 2.3 + step * 1.57)) * (1 - k * 0.3) * (0.65 + 0.5 * Math.sin(t * 3)), w = (tall > 15 ? 4.6 : 3.4) - k * 0.9
      for (let v = 0; v <= h; v++) { const g = v / h, a = x + lean * v + Math.sin(g * 4 + step * 1.57 + i) * 0.9, r = w * (1 - g) * 0.8 + 0.3; for (let u = Math.round(a - r); u <= Math.max(a + r, Math.round(a - r)); u++) if (!was.solid(u, Math.floor(y - v))) p.set(u, y - v, c) }
    }
  })
}

/** Bloomburrow. */
export const BLOOMBURROW = {
  /** A small cream mouse in a big red scarf that streams out behind, with a mantle of brown leaves, two daisies pinned to it and autumn at the belt, a leaf of silver on one arm, and Cragflame: a red leaf of a sword with a fire on it bigger than its owner. */
  mabelHeirToCragflame: { w: 80, h: 52, body: 33, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = side ? 38 : 40, foot = 50, s = legs(step), d = sink(step), X = (u: number) => cx + e * u, Y = (v: number) => v + d, P = (q: Pixels, pts: Pt[], f: Fill) => q.poly(pts.map(([u, v]) => [X(u), v + d] as Pt), f)
    const fur = hex('#dcb884'), pale = hex('#f8ecd4'), pink = hex('#ee9c8c'), red = hex('#c4262f'), deep = hex('#821a28'), brown = hex('#8a5430'), dark = hex('#54321f'), steel = hex('#cdd6e0')
    const paw = (q: Pixels, x: number, x1: number, lift: number, t: number) => { limb(q, [[x, 41], [x1, 46 - lift]], 5, lit(fur, t), 4); const l = side ? x1 - 2 : x1 - 3.5; q.rect(l, foot - 2 - lift, 7, 2, lit(pink, t)); q.rect(l + 2, foot - 1 - lift, 1, 1, lit(pink, t * 0.65)); q.rect(l + 4, foot - 1 - lift, 1, 1, lit(pink, t * 0.65)) }
    const tail = (q: Pixels, pts: Pt[]) => { limb(q, pts, 2.6, pink, 1.8); const [x, y] = pts[pts.length - 1], k = Math.sign(x - pts[0][0]); leaf(q, [x, y + 1], [x + k * 5, y - 6], 5, red); leaf(q, [x, y], [x + k * 7, y], 4, deep) }
    const sword = (q: Pixels, [x, y]: Pt, k: number, dy: number) => {
      bar(q, [x - k * 4, y - dy * 0.2], [x + k * 2, y + dy * 0.1], 2.4, dark); q.rect(x + k * 2 - 1, y - 3, 2, 7, hex('#3c2430'))
      q.poly([[x + k * 3, y - 2], [x + k * 9, y - 4 + dy * 0.3], [x + k * 21, y + dy], [x + k * 10, y + 4 + dy * 0.5], [x + k * 3, y + 3]], (u, v) => ((u * 3 + v * 7) % 17 < 2 ? hex('#ff7a3a') : v > y + 1 + Math.abs(u - x) * dy * 0.045 ? hex('#6e1420') : hex('#b8202a')))
    }
    const hem = (q: Pixels, a: number, b: number) => { const w = b - a; for (let i = 0; i < 5; i++) leaf(q, [a + w * (0.1 + i * 0.2), Y(33)], [a + w * (-0.06 + i * 0.28), Y(42 + (i % 2) * 2) + (i % 2 ? s : -s) * 0.6], 7, i % 2 ? brown : lit(brown, 0.8)) }
    const ear = (q: Pixels, x: number, y: number, r: number, t: number, open = true) => { q.ellipse(x, y, r, r + 0.4, lit(fur, t)); if (open) q.ellipse(x + 0.3, y + 0.8, r - 1.7, r - 1.4, lit(pink, t)) }
    const FLOWER = ['.ww.ww.', 'wwwwwww', 'wwyyyww', '.wyyyw.', 'wwyyyww', 'wwwwwww', '.ww.ww.']
    const daisy = (q: Pixels, x: number, y: number) => before(q, o => FLOWER.forEach((row, v) => [...row].forEach((c, u) => { if (c !== '.') o.set(x - 3 + u, y - 3 + v, c === 'w' ? WHITE : hex('#f2b92c')) })))
    const cape = (q: Pixels, k: number, x: number) => q.poly([[x, Y(22)], [x + k * 9, Y(19) - s], [x + k * 19, Y(21) + s], [x + k * 28, Y(15) + s * 1.5], [x + k * 26, Y(21) + s], [x + k * 30, Y(23) + s], [x + k * 24, Y(26)], [x + k * 27, Y(31) - s], [x + k * 17, Y(31)], [x + k * 8, Y(33)], [x, Y(31)]], (u, v) => { const t = (u - x) * k; return (v - Y(20) + Math.sin(t * 0.35) * 2) % 7 > 4.5 ? deep : v < Y(22) + s ? lit(red, 1.16) : red })
    if (side) {
      tail(p, [[cx - 7, 41], [cx - 14, 45], [cx - 21, 43 + s], [cx - 26, 38 + s * 2]])
      before(p, q => cape(q, -1, cx + 1)); before(p, q => paw(q, cx + 1, cx + 1 - s * 5, s < 0 ? 2 : 0, 0.75)); before(p, q => { leaf(q, [cx + 5, Y(28)], [cx + 15, Y(40)], 9, steel) })
      before(p, q => paw(q, cx - 1, cx - 1 + s * 5, s > 0 ? 2 : 0, 1))
      before(p, q => { q.ellipse(cx, Y(34), 8, 9, pale); q.poly([[cx - 8, Y(25)], [cx + 4, Y(24)], [cx + 6, Y(31)], [cx + 4, Y(35)], [cx - 8, Y(37)]], (u, v) => ((u + v * 2) % 7 < 1 ? dark : brown)); hem(q, cx - 9, cx + 7); leaf(q, [cx + 3, Y(33)], [cx + 6, Y(41)], 5, hex('#e9b02f')); leaf(q, [cx + 6, Y(33)], [cx + 10, Y(40)], 5, hex('#dd6a24')) }); daisy(p, cx + 6, Y(29))
      const hx = cx + 4, hy = Y(15)
      before(p, q => ear(q, hx + 3, hy - 8, 4.6, 0.8))
      before(p, q => { q.poly([[hx - 9, hy], [hx - 7, hy - 6], [hx - 1, hy - 9], [hx + 5, hy - 7], [hx + 12, hy - 1], [hx + 14, hy + 2], [hx + 12, hy + 5], [hx + 4, hy + 8], [hx - 5, hy + 7]], (u, v) => (v > hy + 1 + (hx + 6 - u) * 0.12 ? pale : u < hx - 4 && v > hy - 4 ? lit(fur, 0.84) : v < hy - 6 ? lit(fur, 1.25) : fur)); q.rect(hx + 12, hy, 3, 3, pink); q.rect(hx + 3, hy - 4, 4, 5, INK); q.rect(hx + 3, hy - 4, 2, 2, WHITE); q.line(hx + 8, hy + 5, hx + 11, hy + 4, lit(fur, 0.6)) })
      before(p, q => ear(q, hx - 6, hy - 7, 5.8, 1))
      before(p, q => { q.poly([[cx - 8, Y(22)], [cx + 8, Y(22)], [cx + 9, Y(25)], [cx + 5, Y(28)], [cx - 7, Y(28)], [cx - 9, Y(25)]], (_, v) => (v > Y(26) ? deep : v < Y(23.5) ? lit(red, 1.2) : red)) })
      before(p, q => sword(q, [cx + 16, Y(33) + s], 1, 4)); before(p, q => { limb(q, [[cx - 1, Y(28)], [cx + 6, Y(34)], [cx + 15, Y(33) + s]], 5, fur, 4); leaf(q, [cx - 4, Y(25)], [cx + 6, Y(34)], 8, brown) }); return
    }
    tail(p, [[X(5), 41], [X(13), 45], [X(21), 44 + s], [X(27), 38 + s * 2]])
    if (!back) before(p, q => cape(q, e, X(1)))
    before(p, q => { paw(q, cx - 4, cx - 8, s > 0 ? 2 : 0, 1); paw(q, cx + 4, cx + 8, s < 0 ? 2 : 0, 0.9) })
    const arms = () => {
      before(p, q => sword(q, [X(-17), Y(32) - s], -e, 4)); before(p, q => { limb(q, [[X(-7), Y(27)], [X(-12), Y(33)], [X(-17), Y(32) - s]], 5, fur, 4); leaf(q, [X(-5), Y(25)], [X(-14), Y(34)], 8, brown) })
      before(p, q => { limb(q, [[X(7), Y(27)], [X(13), Y(32)], [X(13), Y(37) + s]], 5, lit(fur, 0.9), 4); leaf(q, [X(7), Y(25)], [X(18), Y(40) + s], 11, steel); q.line(X(9), Y(28), X(16), Y(37) + s, WHITE) })
    }
    if (back) arms()
    before(p, q => { q.ellipse(cx, Y(34), 9.5, 9, back ? fur : pale); if (!back) { P(q, [[-9, 25], [-2, 25], [-4, 31], [-5, 36], [-11, 37]], (u, v) => ((u + v * 2) % 7 < 1 ? dark : brown)); P(q, [[9, 25], [2, 25], [4, 31], [5, 36], [11, 37]], (u, v) => ((u * 2 + v) % 7 < 1 ? dark : lit(brown, 0.86))) } else P(q, [[-9, 25], [9, 25], [11, 37], [-11, 37]], brown); hem(q, cx - 11, cx + 11) })
    if (!back) {
      leaf(p, [X(-3), Y(35)], [X(-7), Y(43)], 6, hex('#eeb530')); leaf(p, [X(4), Y(35)], [X(8), Y(42)], 6, hex('#b8342a')); leaf(p, [X(1), Y(35)], [X(1) + s * 0.6, Y(45)], 7, hex('#e27026')); arms(); daisy(p, X(-3), Y(34)); daisy(p, X(3), Y(30))
    }
    const hy = Y(14)
    before(p, q => { ear(q, cx - 10, hy - 6, 6, 1, !back); ear(q, cx + 10, hy - 6, 6, 0.9, !back) })
    before(p, q => q.ellipse(cx, hy, 11, 9, (u, v) => (!back && v > hy + 2 - Math.abs(u + 0.5 - cx) * 0.1 ? pale : v < hy - 5 ? lit(fur, 1.25) : u > cx + 7 ? lit(fur, 0.84) : fur)))
    // The scarf goes on over chin and shoulders; from behind it is most of what there is to see.
    if (back) { before(p, q => cape(q, -1, cx + 8)); before(p, q => q.poly([[cx - 9, Y(21)], [cx + 9, Y(21)], [cx + 11, Y(30)], [cx + 7, Y(36)], [cx + 3, Y(33)], [cx - 2, Y(38) + s], [cx - 6, Y(33)], [cx - 11, Y(35)]], (u, v) => (v < Y(23) ? lit(red, 1.2) : (u - cx + 30) % 6 < 2 ? deep : red))); return }
    before(p, q => q.poly([[cx - 9, Y(21)], [cx - 4, Y(23)], [cx + 4, Y(23)], [cx + 9, Y(21)], [cx + 11, Y(25)], [cx + 4, Y(28)], [cx - 4, Y(28)], [cx - 11, Y(25)]], (_, v) => (v > Y(25.5) ? deep : v < Y(23.5) ? lit(red, 1.2) : red))); p.rect(cx - 2, Y(25), 3, 3, hex('#3c2430')); p.set(cx - 2, Y(25), steel)
    for (const u of [-7, 4]) { p.rect(cx + u, hy - 3, 4, 5, INK); p.rect(cx + u, hy - 3, 2, 2, WHITE); p.rect(u < 0 ? cx - 8 : cx + 4, hy - 5, 4, 1, dark); p.rect(u < 0 ? cx - 5 : cx + 3, hy - 4, 2, 1, dark) }
    p.poly([[cx - 2, hy + 1], [cx + 2, hy + 1], [cx, hy + 4]], pink); p.rect(cx - 1, hy + 1, 2, 2, pink); p.rect(cx - 1, hy + 3, 2, 2, dark); p.rect(cx - 3, hy + 4, 1, 1, dark); p.rect(cx + 2, hy + 4, 1, 1, dark); p.rect(cx - 2, hy + 5, 4, 1, dark)
  }, spark(p, view, step) {
    const s = legs(step), d = sink(step), y = 32 + d, hues = [hex('#e2442a'), hex('#ff7f3a'), hex('#ffc45a')]
    if (view === 'side') { flames(p, [57, y - 1 + s], [73, y + 3 + s], 20, -0.1, step, hues); for (const [u, v] of [[7, -2], [8, 1], [6, 3]]) p.line(53, 18 + d, 53 + u, 18 + d + v, WHITE, 1); return }
    const e = view === 'back' ? -1 : 1, x = (u: number) => 40 + e * u
    flames(p, [x(-20), y - 2 - s], [x(-35), y + 2 - s], 25, 0.22 * e, step, hues)
    if (view === 'front') for (const u of [-1, 1]) for (const v of [-2, 0, 3]) p.line(40 + u * 7 - (u < 0 ? 1 : 0), 17 + d, 40 + u * 15 - (u < 0 ? 1 : 0), 17 + d + v, WHITE)
  } },

  /** A long-legged white hare with brown spots, ears blown back from a crested helmet of blue steel, a collar of steel feathers, a coat of red leaves, and across it all a scythe with a blade of red light. */
  baylenTheHaymaker: { w: 88, h: 68, body: 38, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = side ? 46 : 46, foot = 66, s = legs(step), d = sink(step), X = (u: number) => cx + e * u, Y = (v: number) => v + d
    const fur = hex('#dfe0ee'), shade = hex('#a3a5c4'), spot = hex('#a8765e'), red = hex('#c93a44'), deep = hex('#7c2338'), steel = hex('#7d9cd0'), dim = hex('#42578c'), pale = hex('#d2e6ff'), pink = hex('#d98a90'), glow = hex('#ff5a5a')
    const coat = (x: number, y: number, t = 1): Fill => (u, v) => (Math.hypot(((u - x + 60) % 9) - 4, ((v - y + 63) % 8) - 3.5 + ((u - x + 60) % 18 > 8 ? 2 : 0)) < 1.7 ? lit(spot, t) : u < x + 1 ? lit(fur, t) : lit(shade, t * 1.1))
    const ear = (q: Pixels, a: Pt, b: Pt, t: number) => { const m: Pt = [(a[0] + b[0]) / 2, (a[1] + b[1]) / 2 - 1]; limb(q, [a, m, b], 5, lit(fur, t), 3); q.ellipse(m[0], m[1], 3.6, 3, lit(fur, t)); if (!back) bar(q, [a[0] + (b[0] - a[0]) * 0.25, a[1] + (b[1] - a[1]) * 0.25 + 0.5], [b[0] - (b[0] - a[0]) * 0.1, b[1] - (b[1] - a[1]) * 0.1], 2.4, lit(pink, t), 1); q.ellipse(b[0], b[1], 2, 1.8, lit(spot, t)) }
    const hind = (q: Pixels, hip: Pt, knee: Pt, heel: Pt, lift: number, t: number) => { limb(q, [hip, knee], 10, coat(hip[0], hip[1], t), 7.5); limb(q, [knee, heel], 5, lit(fur, t), 4); if (side) { limb(q, [[heel[0], heel[1]], [heel[0] + 7, foot - 2 - lift]], 4, lit(fur, t)); q.rect(heel[0] + 5, foot - 2 - lift, 6, 2, lit(shade, t)) } else { q.ellipse(heel[0], foot - 2.5 - lift, 4.4, 3, lit(fur, t)); q.rect(heel[0] - 2, foot - 2 - lift, 1, 2, lit(shade, t)); q.rect(heel[0] + 1, foot - 2 - lift, 1, 2, lit(shade, t)) } }
    const tunic = (q: Pixels, a: number, b: number) => {
      const w = b - a; for (const [y, n, l] of [[42, 5, 10], [36, 4, 9], [29, 3, 10]]) before(q, o => { for (let i = 0; i < n; i++) { const t = (i + 0.5) / n; leaf(o, [a + w * (0.18 + t * 0.64), Y(y) - 2], [a + w * (t * 1.24 - 0.12), Y(y + l) + (i % 2 ? s : -s) * (y > 40 ? 1 : 0)], 9, i % 2 ? red : lit(red, 1.14)) } })
    }
    const ruff = (q: Pixels, a: number, b: number) => { const w = b - a; for (let i = 0; i < 6; i++) { const t = i / 5; leaf(q, [a + w * (0.2 + t * 0.6), Y(24)], [a + w * (t * 1.5 - 0.25), Y(32 - Math.abs(t - 0.5) * 9)], 5.5, i % 2 ? steel : lit(steel, 1.2)) } q.rect(a + w * 0.15, Y(24), w * 0.7, 2, pale) }
    const scythe = (q: Pixels, a: Pt, b: Pt) => {
      bar(q, a, b, 2.6, steel); bar(q, [a[0], a[1] - 1], [b[0], b[1] - 1], 1, pale); leaf(q, [b[0] - (b[0] - a[0]) * 0.12, b[1] - (b[1] - a[1]) * 0.12], b, 5, red)
      // A claw of light, standing up from the low end.
      const k = Math.sign(b[0] - a[0]), pt = (u: number, v: number): Pt => [a[0] - k * u, a[1] + v]
      q.poly([pt(-5, -3), pt(-2, 3), pt(5, 2), pt(10, -6), pt(11, -18), pt(7, -36), pt(6, -18), pt(3, -9)], (u, v) => { const t = (a[0] - u) * k; return v < a[1] - 24 || t > 9 ? hex('#ffd0c0') : (v + Math.floor(t)) % 6 < 1 ? hex('#c42c48') : t > 7 ? hex('#ff9484') : glow }); q.rect(a[0] - 1, a[1] + 3, 2, 2, steel)
    }
    if (side) {
      before(p, q => hind(q, [cx, 47 + d], [cx + 3 - s * 4, 54], [cx - 5 - s * 7, 60 - (s < 0 ? 3 : 0)], s < 0 ? 3 : 0, 0.72))
      before(p, q => hind(q, [cx - 3, 46 + d], [cx + 1 + s * 4, 53], [cx - 6 + s * 7, 60 - (s > 0 ? 3 : 0)], s > 0 ? 3 : 0, 1)); before(p, q => q.ellipse(cx - 10, 45 + d, 3.6, 3.4, WHITE))
      before(p, q => limb(q, [[cx + 2, Y(30)], [cx + 11, Y(34)], [cx + 11, Y(29)]], 5, lit(shade, 0.95)))
      before(p, q => { q.ellipse(cx, Y(36), 8, 11, red); tunic(q, cx - 9, cx + 9); q.rect(cx - 7, Y(39), 14, 2, deep); q.ellipse(cx + 4, Y(40), 2.4, 2.2, pale) })
      const hx = cx + 5, hy = Y(13)
      before(p, q => limb(q, [[cx + 1, Y(25)], [hx - 1, hy + 4]], 8, coat(cx, 20)))
      before(p, q => ear(q, [hx - 4, hy - 4], [hx - 22, hy - 7 + s], 0.78))
      before(p, q => { q.poly([[hx - 7, hy + 1], [hx - 5, hy - 5], [hx + 2, hy - 7], [hx + 8, hy - 3], [hx + 12, hy + 1], [hx + 11, hy + 5], [hx + 3, hy + 7], [hx - 4, hy + 6]], (_, v) => (v > hy + 4 ? shade : fur)); q.rect(hx + 10, hy, 2, 2, pink); q.line(hx + 7, hy + 4, hx + 10, hy + 4, lit(shade, 0.6)); q.rect(hx + 3, hy - 2, 3, 4, INK); q.rect(hx + 3, hy - 2, 1, 2, WHITE) })
      before(p, q => { q.poly([[hx - 7, hy - 2], [hx - 4, hy - 7], [hx - 3, hy - 11], [hx + 4, hy - 7], [hx + 9, hy - 3], [hx + 3, hy - 3], [hx + 1, hy + 1], [hx + 1, hy + 6], [hx - 3, hy + 2]], (u, v) => (v < hy - 6 ? pale : (u - v + 60) % 5 < 1 ? dim : steel)) })
      before(p, q => ear(q, [hx - 5, hy - 2], [hx - 23, hy + 1 - s], 1))
      before(p, q => ruff(q, cx - 8, cx + 9)); before(p, q => scythe(q, [cx - 27, Y(44) + s], [cx + 31, Y(21) - s]))
      before(p, q => { limb(q, [[cx - 2, Y(29)], [cx - 9, Y(36)], [cx - 17, Y(40) + s * 0.5]], 5.5, coat(cx - 9, 30), 4.5); q.ellipse(cx - 17, Y(40) + s * 0.5, 3, 2.8, fur) }); before(p, q => q.ellipse(cx + 11, Y(29), 3, 2.8, fur)); return
    }
    before(p, q => { hind(q, [cx - 4, 47 + d], [cx - 8, 54 - (s > 0 ? 2 : 0)], [cx - 7, 60 - (s > 0 ? 3 : 0)], s > 0 ? 3 : 0, back ? 0.9 : 1); hind(q, [cx + 4, 47 + d], [cx + 8, 54 - (s < 0 ? 2 : 0)], [cx + 7, 60 - (s < 0 ? 3 : 0)], s < 0 ? 3 : 0, back ? 1 : 0.9) })
    const arms = () => {
      before(p, q => scythe(q, [X(-25), Y(45) + s], [X(29), Y(22) - s]))
      before(p, q => { limb(q, [[X(-7), Y(29)], [X(-12), Y(36)], [X(-16), Y(41) + s * 0.5]], 5.5, coat(X(-9), 30), 4.5); q.ellipse(X(-16), Y(41) + s * 0.5, 3, 2.8, fur) }); before(p, q => { limb(q, [[X(8), Y(29)], [X(14), Y(35)], [X(8), Y(31)]], 5, lit(fur, 0.86), 4.5); q.ellipse(X(8), Y(31), 3, 2.8, fur) })
    }
    if (back) arms()
    before(p, q => { q.ellipse(cx, Y(36), 9, 11, red); tunic(q, cx - 11, cx + 11); q.rect(cx - 8, Y(39), 16, 2, deep); if (!back) { q.ellipse(cx, Y(40), 2.6, 2.4, pale); q.rect(cx - 1, Y(39), 2, 2, steel) } })
    if (back) before(p, q => q.ellipse(cx, 49 + d, 4.4, 4.2, ball(WHITE, cx, 49 + d, 4.4, 4.2)))
    if (!back) arms()
    before(p, q => q.rect(cx - 4, Y(19), 8, 8, coat(cx, 20))); before(p, q => ruff(q, cx - 10, cx + 10))
    const hy = Y(14)
    const ears = () => { before(p, q => ear(q, [X(2), hy - 4], [X(-13), hy - 11 - s * 0.7], 0.85)); before(p, q => ear(q, [X(-5), hy - 2], [X(-24), hy - 5 + s], 1)) }
    if (!back) ears()
    before(p, q => q.poly([[cx - 7, hy - 4], [cx - 4, hy - 7], [cx + 4, hy - 7], [cx + 7, hy - 4], [cx + 8, hy + 2], [cx + 5, hy + 7], [cx + 2, hy + 9], [cx - 2, hy + 9], [cx - 5, hy + 7], [cx - 8, hy + 2]], (u, v) => (u > cx + 5 || v > hy + 7 ? shade : fur)))
    before(p, q => { q.poly([[cx - 8, hy + 3], [cx - 9, hy - 4], [cx - 5, hy - 8], [cx, hy - 13], [cx + 5, hy - 8], [cx + 9, hy - 4], [cx + 8, hy + 3], ...(back ? [[cx + 5, hy + 6], [cx - 5, hy + 6]] as Pt[] : [[cx + 6, hy - 2], [cx + 2, hy - 3], [cx, hy + 2], [cx - 2, hy - 3], [cx - 6, hy - 2]] as Pt[])], (u, v) => (Math.abs(u + 0.5 - cx) < 1 ? pale : (Math.floor(Math.abs(u + 0.5 - cx)) + v) % 5 < 1 ? dim : u < cx ? lit(steel, 1.15) : steel)) })
    if (back) { ears(); return }
    for (const u of [-6, 3]) { p.rect(cx + u, hy - 1, 3, 4, INK); p.rect(cx + u, hy - 1, 1, 2, WHITE) }
    p.rect(cx - 1, hy + 4, 2, 2, pink); p.rect(cx - 2, hy + 6, 4, 1, lit(shade, 0.6)); p.rect(cx - 1, hy + 7, 2, 1, WHITE); p.rect(cx + 5, hy + 3, 2, 2, spot); p.rect(cx - 6, hy + 4, 2, 1, spot); p.rect(cx + 3, hy + 6, 1, 1, spot)
  }, spark(p, view, step) {
    // The blade throws off a haze and a spark or two.
    const e = view === 'back' ? -1 : 1, x = view === 'side' ? 19 : 46 - e * 25, y = 45 + legs(step), c = hex('#ff8a7a')
    for (let i = 0; i < 9; i++) { const v = (i * 7 + step * 5) % 40, u = 13 + ((i * 5) % 3) - (v > 20 ? (v - 20) * 0.25 : 0); const a = Math.floor(x - e * u), b = y - v; if (!p.solid(a, b) && a > 0 && a < p.w - 1) p.set(a, b, i % 3 ? c : WHITE) }
  } },

  /** Calamity as a cat: a panther as big as a hill, smoke brown, its hump higher than its head, with green fire in every crack of its hide, in its eyes and all down its throat. */
  ygraEaterOfAll: { w: 112, h: 72, body: 34, glow: 0.12, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', cx = 56, foot = 70, s = legs(step), d = sink(step)
    const hide = hex('#6b5c56'), dark = hex('#3b3236'), pale = hex('#9c8672'), green = hex('#8fd42e'), hot = hex('#d8ff6a'), core = hex('#fbffd8')
    const crack = (q: Pixels, pts: Pt[], wide = 2) => pts.forEach((a, i) => { const b = pts[i + 1]; if (b) { q.line(a[0], a[1], b[0], b[1], (x, y) => (q.solid(x, y) ? green : null), wide); q.line(a[0], a[1], (a[0] + b[0]) / 2, (a[1] + b[1]) / 2, (x, y) => (q.solid(x, y) && (Math.floor(x + y) + step) % 3 ? hot : null)) } })
    const paw = (q: Pixels, x: number, lift: number, t: number) => { const f = foot - lift, l = side ? x - 5 : x - 8, w = side ? 15 : 16; q.ellipse(l + w / 2, f - 3, w / 2, 4, lit(hide, t * 1.1)); q.rect(l + 1, f - 2, w - 2, 2, lit(hide, t)); for (let i = 1; i < 4; i++) q.rect(l + (w * i) / 4, f - 4, 1, 4, lit(dark, t)); for (let i = 0; i < 4; i++) q.rect(l + 1.5 + (w * i) / 4, f - 1, 1, 1, pale) }
    const ear = (q: Pixels, x: number, y: number, t: number, k = 0) => { q.poly([[x - 5, y + 5], [x - 4 + k, y - 2], [x + k * 2, y - 6], [x + 4 + k, y - 2], [x + 5, y + 5]], lit(hide, t)); if (!back) q.poly([[x - 2, y + 5], [x - 2 + k, y], [x + k * 1.5, y - 3], [x + 2 + k, y], [x + 3, y + 5]], lit(dark, t)) }
    const tail = (q: Pixels, pts: Pt[]) => { limb(q, pts, 7, hide, 6); for (let i = 1; i < pts.length; i++) { const a = pts[i - 1], b = pts[i], n = Math.hypot(b[0] - a[0], b[1] - a[1]), u = -(b[1] - a[1]) / n, v = (b[0] - a[0]) / n, x = (a[0] + b[0]) / 2, y = (a[1] + b[1]) / 2; crack(q, [[x + u * 4, y + v * 4], [x - u * 4, y - v * 4]]) } const z = pts[pts.length - 1]; q.ellipse(z[0], z[1], 4, 4, dark) }
    if (side) {
      tail(p, [[cx - 30, 34 + d], [cx - 40, 38 + d], [cx - 47, 33 + s], [cx - 49, 24 + s * 2], [cx - 43, 17 + s * 2]])
      const fore = (q: Pixels, x: number, k: number, t: number) => { const l = k > 0 ? 3 : 0; limb(q, [[x, 34 + d], [x + 1 + k * 3, 51], [x + k * 8, 65 - l]], 14, lit(hide, t), 9); paw(q, x + k * 8, l, t); crack(q, [[x - 6, 44], [x + 2 + k * 3, 47], [x + 6 + k * 3, 44]]); crack(q, [[x - 4 + k * 4, 55], [x + 1 + k * 5, 58], [x + 6 + k * 5, 55]]) }
      const hind = (q: Pixels, x: number, k: number, t: number) => { const l = k > 0 ? 3 : 0; limb(q, [[x, 38 + d], [x + 4 + k * 3, 49], [x - 5 + k * 6, 57 - l], [x - 1 + k * 8, 66 - l]], 19, lit(hide, t), 8); paw(q, x - 1 + k * 8, l, t); crack(q, [[x - 8, 36 + d], [x - 1, 41 + d], [x + 1, 48]]); crack(q, [[x + 1, 33 + d], [x + 7, 40 + d], [x + 7, 47]]) }
      before(p, q => hind(q, cx - 15, -s, 0.62)); before(p, q => fore(q, cx + 24, s, 0.62))
      before(p, q => { const f = (x: number, y: number): RGB => (y < 21 + d + Math.abs(x - cx - 8) * 0.16 ? pale : y > 43 + d ? dark : hide); q.poly([[cx - 34, 36 + d], [cx - 31, 27 + d], [cx - 20, 22 + d], [cx - 6, 20 + d], [cx + 4, 13 + d], [cx + 13, 10 + d], [cx + 22, 14 + d], [cx + 30, 24 + d], [cx + 29, 40 + d], [cx + 16, 49 + d], [cx - 4, 46 + d], [cx - 20, 44 + d], [cx - 32, 46 + d]], f); for (const u of [-17, -8, 1, 9]) crack(q, [[cx + u, 17 + d], [cx + u - 3, 26 + d], [cx + u + 1, 32 + d], [cx + u - 2, 39 + d]]) })
      before(p, q => hind(q, cx - 23, s, 1)); before(p, q => fore(q, cx + 15, -s, 1)); crack(p, [[cx + 9, 14 + d], [cx + 13, 23 + d], [cx + 10, 30 + d]]); crack(p, [[cx + 17, 14 + d], [cx + 20, 22 + d], [cx + 17, 31 + d]])
      const hx = cx + 34, hy = 27 + d, o = step % 2
      before(p, q => ear(q, hx + 2, hy - 13, 0.75, -1))
      before(p, q => {
        q.poly([[hx - 13, hy - 1], [hx - 9, hy - 9], [hx, hy - 12], [hx + 6, hy - 9], [hx + 10, hy - 4], [hx + 14, hy - 3], [hx + 15, hy + 2], [hx + 13, hy + 5], [hx + 4, hy + 6], [hx + 3, hy + 13 + o], [hx + 11, hy + 13 + o], [hx + 10, hy + 18 + o], [hx, hy + 19 + o], [hx - 9, hy + 12]], (x, y) => (y < hy - 8 || (x > hx + 7 && y > hy - 1 && y < hy + 6) ? pale : y > hy + 10 || x < hx - 7 ? lit(hide, 0.8) : hide))
        q.poly([[hx + 1, hy + 4], [hx + 13, hy + 4], [hx + 11, hy + 14 + o], [hx + 3, hy + 15 + o]], (x, y) => (Math.hypot(x - hx - 5, y - hy - 9) < 4 ? core : x > hx + 9 ? green : hot)); for (const [u, k] of [[11, 1], [7, 0.5], [4, 0.5]]) q.poly([[hx + u - 1.5, hy + 4], [hx + u + 1.5, hy + 4], [hx + u, hy + 4 + 6 * k]], WHITE); for (const u of [9, 5]) q.poly([[hx + u - 1.5, hy + 15 + o], [hx + u + 1.5, hy + 15 + o], [hx + u, hy + 10 + o]], WHITE)
        q.rect(hx + 12, hy - 3, 4, 3, dark); q.poly([[hx + 1, hy - 7], [hx + 10, hy - 3], [hx + 7, hy], [hx + 2, hy - 2]], hot); q.rect(hx + 5, hy - 4, 3, 2, core); q.line(hx + 1, hy - 8, hx + 10, hy - 4, dark)
      })
      before(p, q => ear(q, hx - 6, hy - 11, 1, -2)); crack(p, [[hx - 2, hy - 10], [hx + 1, hy - 6], [hx, hy - 2]]); crack(p, [[hx - 9, hy], [hx - 4, hy + 4], [hx - 5, hy + 10]]); return
    }
    if (!back) tail(p, [[cx - 20, 42 + d], [cx - 34, 44 + d], [cx - 44, 38 + s], [cx - 48, 28 + s * 2], [cx - 41, 21 + s * 2]])
    const leg = (q: Pixels, u: number, k: number, t: number) => { const l = k > 0 ? 3 : 0, x = cx + u * 20; limb(q, [[cx + u * 15, 32 + d], [x, 48], [cx + u * 19, 64 - l]], 17, (a, y) => ((a - x) * u > 4 ? lit(hide, t * 0.72) : y < 36 ? lit(hide, t * 1.15) : lit(hide, t)), 12); paw(q, cx + u * 19, l, t); for (const v of [34, 43, 52]) crack(q, [[x + u * 9, v + 2], [x + u * 2, v + 4 + d], [x - u * 4, v + 1], [x - u * 7, v + 4]]) }
    if (!back) { before(p, q => { for (const u of [-1, 1]) { limb(q, [[cx + u * 9, 46], [cx + u * 9, 62]], 10, lit(hide, 0.5), 8) } }) }
    if (back) { ear(p, cx - 12, 11 + d, 0.9, -2); ear(p, cx + 12, 11 + d, 0.8, 2) }
    before(p, q => q.ellipse(cx, 30 + d, 23, 22, (x, y) => (y < 15 + d && x < cx + 10 ? pale : y > 38 + d ? dark : x > cx + 13 ? lit(hide, 0.75) : hide)))
    for (const u of [-1, 1]) for (const [a, b] of [[4, 9], [10, 11], [16, 15]]) crack(p, [[cx + u * a * 0.8, b + d], [cx + u * (a + 2), b + 7 + d], [cx + u * (a + 1), b + 12 + d], [cx + u * (a + 4), b + 18 + d]])
    before(p, q => leg(q, -1, s, 1)); before(p, q => leg(q, 1, -s, 0.86))
    if (back) {
      before(p, q => q.ellipse(cx, 36 + d, 19, 17, (x, y) => (y < 26 + d && x < cx + 6 ? lit(hide, 1.2) : x > cx + 10 ? lit(hide, 0.75) : hide)))
      for (const u of [-1, 1]) for (const v of [24, 31, 38]) crack(p, [[cx + u * 2, v + d], [cx + u * 8, v + 4 + d], [cx + u * 16, v + 2 + d]])
      before(p, q => tail(q, [[cx, 34 + d], [cx + 8, 46 + d], [cx + 22, 50 + d], [cx + 36, 45 + s], [cx + 45, 36 + s * 2], [cx + 42, 26 + s * 2]])); return
    }
    const hy = 32 + d, o = step % 2
    before(p, q => { ear(q, cx - 13, hy - 12, 1, -2); ear(q, cx + 13, hy - 12, 0.85, 2) })
    before(p, q => q.poly([[cx - 15, hy - 7], [cx - 8, hy - 13], [cx + 8, hy - 13], [cx + 15, hy - 7], [cx + 17, hy + 2], [cx + 12, hy + 10], [cx + 9, hy + 20 + o], [cx + 4, hy + 23 + o], [cx - 4, hy + 23 + o], [cx - 9, hy + 20 + o], [cx - 12, hy + 10], [cx - 17, hy + 2]], (x, y) => (y < hy - 9 ? pale : x > cx + 9 || y > hy + 15 ? lit(hide, 0.75) : hide)))
    p.poly([[cx - 8, hy + 5], [cx + 8, hy + 5], [cx + 9, hy + 11], [cx + 6, hy + 19 + o], [cx - 6, hy + 19 + o], [cx - 9, hy + 11]], (x, y) => { const r = Math.hypot((x + 0.5 - cx) * 1.1, y - hy - 12); return r < 4.5 ? core : r < 8 ? hot : green })
    for (const u of [-1, 1]) { const x = cx + u * 6; p.poly([[x - 2, hy + 5], [x + 2, hy + 5], [x, hy + 13]], WHITE); p.poly([[x - u * 1 - 2, hy + 20 + o], [x - u * 1 + 2, hy + 20 + o], [x - u, hy + 14 + o]], WHITE) } for (const u of [-3, 0, 3]) p.poly([[cx + u - 1, hy + 5], [cx + u + 1, hy + 5], [cx + u, hy + 8]], WHITE)
    p.ellipse(cx - 5, hy + 3, 5, 3.4, pale); p.ellipse(cx + 5, hy + 3, 5, 3.4, lit(pale, 0.85)); p.poly([[cx - 4, hy - 2], [cx + 4, hy - 2], [cx + 1, hy + 3], [cx - 1, hy + 3]], dark)
    for (const u of [-1, 1]) { p.poly([[cx + u * 13, hy - 7], [cx + u * 3, hy - 2], [cx + u * 6, hy], [cx + u * 12, hy - 2]], hot); p.rect(cx + u * 8 - 1, hy - 4, 2, 2, core); p.line(cx + u * 13, hy - 8, cx + u * 3, hy - 3, dark); crack(p, [[cx + u * 3, hy - 12], [cx + u * 4, hy - 8], [cx + u * 2, hy - 5]]); crack(p, [[cx + u * 16, hy + 1], [cx + u * 12, hy + 4], [cx + u * 12, hy + 9]]) }
  }, spark(p, view, step) {
    // Green breath, and smoke where it has trodden.
    const d = sink(step), puff = hex('#8d868c')
    if (view !== 'back') for (let i = 0; i < 12; i++) { const a = i * 1.1 + 0.2, r = 9 + ((i * 3 + step * 2) % 8), x = view === 'side' ? 96 + Math.abs(Math.cos(a)) * r : 56 + Math.cos(a) * r * 1.3, y = view === 'side' ? 38 + d + Math.sin(a) * r * 0.5 : 46 + d + Math.abs(Math.sin(a)) * r * 1.1; if (!p.solid(Math.floor(x), Math.floor(y))) p.set(x, y, i % 2 ? hex('#a8e63c') : hex('#d8ff6a')) }
    for (let i = 0; i < 5; i++) { const x = 20 + i * 18 + ((step * 2 + i) % 3), r = 2 + ((i + step) % 3); p.ellipse(x, 70, r * 2.2, r, (a, b) => (p.solid(a, b) ? null : (a + b) % 2 ? puff : null)) }
  } },

  /** The night as an owl: blue-black wings held up in a great V, barred with pale blue, moons upon them, a crescent shining on its breast over bright talons, and no legs or tail below but dark sky with the stars in it. */
  mahaItsFeathersNight: { w: 144, h: 96, body: 34, flies: true, glow: 0.12, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', cx = 72, b = [0, -5, 0, 5][step % 4], d = 12 + [0, 1, 0, -1][step % 4]
    const night = hex('#1c2f58'), dark = hex('#131c3c'), blue = hex('#4478b8'), pale = hex('#9ccdf0'), dusk = hex('#4b3672'), moon = hex('#e8f8ff'), high = hex('#284a80')
    const quill = (q: Pixels, a: Pt, z: Pt, bend: number, t: number, bars = true) => {
      const n = Math.hypot(z[0] - a[0], z[1] - a[1]), N = Math.ceil(n); for (let i = 0; i <= N; i++) { const k = i / N, c = Math.sin(k * 3.1) * bend, x = a[0] + (z[0] - a[0]) * k + c, y = a[1] + (z[1] - a[1]) * k - Math.abs(c) * 0.4, w = 3.8 * (k > 0.72 ? 1 - (k - 0.72) * 2.6 : 1); q.ellipse(x, y, Math.max(0.8, w / 1.5), Math.max(0.8, w / 1.5), lit(bars && (k > 0.24 && k < 0.34 || k > 0.46 && k < 0.55) ? blue : k > 0.72 ? (bars ? dusk : blue) : night, t)) }
    }
    // From the shoulder up to the wrist and out: the quills turn from hanging to reaching as they go.
    const wing = (q: Pixels, sx: number, sy: number, dir: number, t: number, k = 1) => {
      const W = (u: number): Pt => [sx + dir * u * 34 * k, sy - (Math.sin(Math.min(1, u * 1.25) * 1.57) * 35 - (u > 0.8 ? (u - 0.8) * 18 : 0)) * k + b * u]
      for (let i = 10; i >= 0; i--) { const u = i / 10, a = W(u), g = 1.72 - u * u * 1.4, l = (23 + Math.sin(u * 2.4) * 10) * k; quill(q, a, [a[0] + dir * Math.cos(g) * l, a[1] + Math.sin(g) * l - b * u * 0.3], dir * 3 * u, t * (i % 2 ? 1 : 0.8)) }
      for (let i = 8; i >= 0; i--) { const u = i / 8, a = W(u), g = 1.6 - u * 1; quill(q, a, [a[0] + dir * Math.cos(g) * 10 * k, a[1] + Math.sin(g) * 10 * k], 0, t * (i % 2 ? 1 : 0.8), false) }
      limb(q, [0, 0.2, 0.4, 0.6, 0.8, 1].map(W), 6 * k, lit(high, t), 3); for (const u of [0.1, 0.25, 0.4, 0.55, 0.7, 0.85]) { const a = W(u); q.rect(a[0], a[1] - 2, 3, 1, lit(pale, t)) }
      const m = W(0.3); crescent(q, m[0], m[1] + 5, 3, t)
    }
    const crescent = (q: Pixels, x: number, y: number, r: number, t = 1) => q.ellipse(x, y, r, r, (u, v) => (Math.hypot(u + 0.5 - x, v + 1 - y + r * 0.5) < r * 0.82 ? null : lit(moon, t)))
    // Below the breast it is only weather.
    const sky = (q: Pixels, x: number, lean: number) => {
      for (const [u, l, w] of [[-15, 24, 8], [15, 23, 8], [-8, 31, 10], [9, 30, 10], [0, 33, 13]]) { const sway = Math.sin(step * 1.57 + u) * 2; limb(q, [[x + u * 0.5, 44 + d], [x + u * 0.9 + lean * 0.4, 56 + l * 0.5], [x + u + sway + lean, 58 + l]], w, (a, y) => ((a * 2 + y * 3 + step * 2) % 23 < 3 ? dusk : y > 78 ? lit(dusk, 0.8) : dark), 3) }
    }
    const foot = (q: Pixels, x: number, y: number) => { q.ellipse(x, y, 3, 2.6, blue); for (const u of [-3, 0, 3]) { q.line(x + u * 0.7, y, x + u, y + 4, pale, 2); q.rect(x + u, y + 5, 1, 2, WHITE) } }
    const breast = (x: number, y: number): Fill => (u, v) => ((Math.floor(v - y) % 4 + 4) % 4 === 0 && (Math.floor(u - x) + 60) % 4 < 2 ? blue : u < x - 5 ? high : u > x + 5 ? dark : night)
    if (side) {
      const x = cx + 2, y = 42 + d
      const sail = (q: Pixels, sx: number, t: number, lean: number) => {
        const W = (u: number): Pt => [sx - u * 22 + lean * u + Math.sin(u * 3) * 7, y - 6 - Math.sin(u * 1.4) * 32 + b * u]
        for (let i = 10; i >= 0; i--) { const u = i / 10, a = W(u), g = 2 + u * 0.72, l = 24 + Math.sin(u * 2.6) * 10; quill(q, a, [a[0] + Math.cos(g) * l, a[1] + Math.sin(g) * l], -3 * u, t * (i % 2 ? 1 : 0.8)) }
        for (let i = 8; i >= 0; i--) { const u = i / 8, a = W(u), g = 1.9 + u * 0.6; quill(q, a, [a[0] + Math.cos(g) * 10, a[1] + Math.sin(g) * 10], 0, t * (i % 2 ? 1 : 0.8), false) }
        limb(q, [0, 0.25, 0.5, 0.75, 1].map(W), 6, lit(high, t), 3); const m = W(0.35); crescent(q, m[0] - 4, m[1] + 5, 3, t)
      }
      before(p, q => sail(q, x + 7, 0.7, 14)); sky(p, x - 12, -14)
      before(p, q => limb(q, [[x + 9, y - 2], [x + 2, y + 5], [x - 10, y + 10]], 22, breast(x, y), 13)); before(p, q => { foot(q, x + 8, y + 11); foot(q, x + 14, y + 9) })
      before(p, q => sail(q, x + 1, 1, 0))
      const hx = x + 17, hy = y - 13
      before(p, q => { q.ellipse(hx, hy, 9.5, 9, (u, v) => (u < hx - 2 && v < hy - 3 ? high : v > hy + 4 ? dark : night)); q.poly([[hx - 2, hy - 7], [hx + 1, hy - 14], [hx + 5, hy - 6]], high); q.ellipse(hx + 5, hy, 4.6, 5.4, blue); q.poly([[hx + 8, hy + 1], [hx + 11, hy + 2], [hx + 12, hy + 7], [hx + 8, hy + 4]], hex('#b4c4d6')); q.ellipse(hx + 5, hy - 1, 2.6, 2.6, moon); q.rect(hx + 5, hy - 2, 2, 2, INK); q.line(hx, hy - 6, hx + 8, hy - 3, dark, 2) })
      crescent(p, x + 15, y + 2, 4); return
    }
    before(p, q => wing(q, cx - 7, 36 + d, -1, 1)); before(p, q => wing(q, cx + 7, 36 + d, 1, back ? 1 : 0.9)); sky(p, cx, 0)
    before(p, q => q.ellipse(cx, 39 + d, 11.5, 15, breast(cx, 39 + d)))
    if (!back) before(p, q => { foot(q, cx - 5, 51 + d); foot(q, cx + 5, 51 + d) })
    const hy = 22 + d
    before(p, q => { q.poly([[cx - 11, hy], [cx - 10, hy - 10], [cx - 4, hy - 7], [cx + 4, hy - 7], [cx + 10, hy - 10], [cx + 11, hy]], high); q.ellipse(cx, hy, 11, 8.5, (x, y) => (back && (x * 3 + y * 5) % 9 < 1 ? blue : x < cx - 4 && y < hy - 2 ? high : x > cx + 6 ? dark : night)) })
    if (back) { crescent(p, cx, 37 + d, 5); return }
    for (const u of [-1, 1]) { const x = cx + u * 4.6; p.ellipse(x, hy + 0.5, 4.6, 5, blue); p.ellipse(x, hy, 3.1, 3.1, moon); p.rect(x - 1, hy - 1, 2, 2, INK); p.line(cx + u * 10, hy - 6, cx + u * 1, hy - 2, dark, 2) } p.poly([[cx - 2, hy + 1], [cx + 2, hy + 1], [cx, hy + 7]], hex('#b4c4d6'))
    p.ellipse(cx, 38 + d, 5.6, 5.6, blue); p.ellipse(cx, 38 + d, 4.6, 4.6, dark); crescent(p, cx, 38 + d, 4.6)
  }, spark(p, view, step) {
    const star = (x: number, y: number, big: boolean) => { const c = hex('#fff2b8'); if (!p.solid(x, y)) return; p.set(x, y, c); if (big) for (const [u, v] of [[1, 0], [-1, 0], [0, 1], [0, -1]]) p.set(x + u, y + v, hex('#a8c8f0')) }
    const at: Pt[] = [[-10, 60], [-3, 63], [5, 59], [11, 62], [0, 70], [-7, 70], [7, 69], [2, 76], [-14, 66], [14, 67]], x = view === 'side' ? 56 : 72
    at.forEach(([u, v], i) => star(x + u, v + 12, (i + step) % 4 === 0))
  } },

  /** A brown mouse with its chin up and a burning briar held over its head like a sword, a hooded cloak the color of old coals flying behind, and a stick with one red ember in the other hand. */
  emberheartChallenger: { w: 72, h: 74, body: 33, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, f = side ? -1 : 1, cx = side ? 37 : 35, foot = 72, s = legs(step), d = sink(step), X = (u: number) => cx + e * u, Y = (v: number) => v + d + 8
    const fur = hex('#b98a62'), pale = hex('#ecc79a'), pink = hex('#d98a72'), cloak = hex('#8c3428'), deep = hex('#4e1e20'), rim = hex('#c45a34'), leafy = hex('#6a2c26'), wood = hex('#5a3a26')
    const paw = (q: Pixels, x: number, x1: number, lift: number, t: number) => { limb(q, [[x, 61], [x1, 67 - lift]], 6, lit(fur, t), 4); const l = side ? x1 - 2 : x1 - 3.5; q.rect(l, foot - 2 - lift, 7, 2, lit(pink, t)); q.rect(l + 2, foot - 1 - lift, 1, 1, lit(pink, t * 0.6)); q.rect(l + 4, foot - 1 - lift, 1, 1, lit(pink, t * 0.6)) }
    // k is the way the cloak flies.
    const cape = (q: Pixels, x: number, k: number) => q.poly([[x - k * 4, Y(34)], [x + k * 6, Y(33)], [x + k * 15, Y(36) - s], [x + k * 27, Y(31) + s * 1.5], [x + k * 24, Y(37) + s], [x + k * 28, Y(41) + s], [x + k * 19, Y(43)], [x + k * 20, Y(49) - s], [x + k * 11, Y(47)], [x + k * 9, Y(53)], [x, Y(50)]], (u, v) => { const t = (u - x) * k; return (v + Math.sin(t * 0.3) * 2 + 200) % 7 < 2 ? deep : v < Y(36) ? rim : cloak })
    const briar = (q: Pixels, [x, y]: Pt, k: number) => { bar(q, [x - k * 6, y + 3], [x + k * 25, y - 13], 2.6, wood, 1.6); bar(q, [x + k * 5, y - 2.6], [x + k * 25, y - 13], 2.4, (u, v) => ((u + v * 2) % 7 < 2 ? hex('#ff9a2e') : hex('#ffe27a')), 1.6); for (const [u, v] of [[8, 1], [14, -1], [19, 1]]) q.line(x + k * u, y - u * 0.52, x + k * (u + 1), y - u * 0.52 - v * 3, wood); q.line(x - k * 1, y - 4, x + k * 3, y + 3, hex('#d99a3a'), 2) }
    const stick = (q: Pixels, [x, y]: Pt, k: number) => { bar(q, [x - k * 4, y - 3], [x + k * 9, y + 5], 2.2, wood); leaf(q, [x + k * 8, y + 4], [x + k * 16, y + 7], 7, hex('#f0432c')); leaf(q, [x + k * 8, y + 4], [x + k * 14, y + 2], 4, hex('#ff8a4a')) }
    const skirt = (q: Pixels, a: number, b: number) => { const w = b - a; for (let i = 0; i < 5; i++) leaf(q, [a + w * (0.1 + i * 0.2), Y(44)], [a + w * (i * 0.29 - 0.08), Y(54 - (i % 2) * 2) + (i % 2 ? s : -s) * 0.6], 8, i % 2 ? leafy : cloak) }
    const ear = (q: Pixels, x: number, y: number, r: number, t: number, open = true) => { q.ellipse(x, y, r, r, lit(fur, t)); if (open) q.ellipse(x + 0.3, y + 0.5, r - 1.6, r - 1.4, lit(pink, t)) }
    const tail = (q: Pixels, x: number, k: number) => limb(q, [[x, 60], [x + k * 8, 62], [x + k * 16, 59 + s], [x + k * 22, 53 + s * 2], [x + k * 27, 48 + s * 2]], 3, pink, 1.6)
    // The head turned up after the flame, its nose toward k.
    const head = (q: Pixels, x: number, y: number, k: number) => {
      q.poly(([[-8, 4], [-9, -2], [-5, -7], [1, -8], [6, -8], [11, -8.5], [13, -7], [12, -3], [8, 2], [4, 7], [-3, 8]] as Pt[]).map(([u, v]) => [x + k * u, y + v] as Pt), (u, v) => { const t = (u + 0.5 - x) * k; return v - y > 1 - t * 0.62 ? pale : v - y < -6 || t > 9 ? lit(fur, 1.3) : t < -4 ? lit(fur, 0.82) : fur })
      q.rect(k > 0 ? x + 11 : x - 14, y - 9, 3, 3, pink); q.rect(k > 0 ? x + 3 : x - 6, y - 5, 3, 4, INK); q.rect(k > 0 ? x + 4 : x - 5, y - 5, 2, 1, hex('#ffd890')); q.line(x + k * 7, y, x + k * 10, y - 3, lit(fur, 0.5))
    }
    if (side) {
      tail(p, cx - 5, -1); before(p, q => stick(q, [cx - 16, Y(47) - s], -1)); before(p, q => limb(q, [[cx - 2, Y(40)], [cx - 9, Y(45)], [cx - 15, Y(46) - s]], 4.5, lit(fur, 0.8), 4)); before(p, q => cape(q, cx, -1))
      before(p, q => paw(q, cx + 1, cx + 2 - s * 5, s < 0 ? 2 : 0, 0.75)); before(p, q => paw(q, cx - 1, cx - 1 + s * 5, s > 0 ? 2 : 0, 1))
      before(p, q => { q.ellipse(cx, Y(45), 8, 10, (_, v) => (v > Y(49) ? fur : cloak)); skirt(q, cx - 9, cx + 8) })
      const hx = cx + 3, hy = Y(29); before(p, q => ear(q, hx + 1, hy - 9, 4.4, 0.8)); before(p, q => head(q, hx, hy, 1)); before(p, q => ear(q, hx - 7, hy - 6, 5.4, 1))
      before(p, q => { q.poly([[cx - 10, Y(33)], [cx + 1, Y(36)], [cx + 8, Y(34)], [cx + 9, Y(38)], [cx + 3, Y(42)], [cx - 8, Y(42)], [cx - 12, Y(38)]], (_, v) => (v > Y(39) ? deep : v < Y(36) ? rim : cloak)); q.ellipse(cx + 5, Y(39), 2.2, 2.2, hex('#e0b070')) })
      before(p, q => briar(q, [cx + 22, Y(18) - s * 0.6], f)); before(p, q => { limb(q, [[cx + 3, Y(40)], [cx + 13, Y(36)], [cx + 22, Y(19) - s * 0.6]], 5, lit(fur, 1.1), 4); q.ellipse(cx + 22, Y(18) - s * 0.6, 2.8, 2.8, pale); q.ellipse(cx + 3, Y(40), 3.6, 3.6, leafy); leaf(q, [cx, Y(38)], [cx + 15, Y(36)], 10, leafy) }); return
    }
    if (!back) { tail(p, X(-4), -e); before(p, q => stick(q, [X(16), Y(47) + s], e)); before(p, q => cape(q, X(3), e)) }
    before(p, q => { paw(q, cx - 4, cx - 7, s > 0 ? 2 : 0, 1); paw(q, cx + 4, cx + 7, s < 0 ? 2 : 0, 0.88) })
    const arm = (q: Pixels) => { limb(q, [[X(-6), Y(40)], [X(-15), Y(35)], [X(-22), Y(18) - s * 0.6]], 5, lit(fur, 1.1), 4); q.ellipse(X(-22), Y(18) - s * 0.6, 2.8, 2.8, pale); q.ellipse(X(-6), Y(40), 3.6, 3.6, leafy); leaf(q, [X(-4), Y(38)], [X(-17), Y(37)], 10, leafy) }, low = (q: Pixels) => limb(q, [[X(7), Y(40)], [X(13), Y(43)], [X(16), Y(47) + s]], 4.5, lit(fur, 0.9), 4)
    if (back) { before(p, q => stick(q, [X(16), Y(47) + s], e)); before(p, low); before(p, q => briar(q, [X(-22), Y(18) - s * 0.6], e)); before(p, arm) }
    before(p, q => { q.ellipse(cx, Y(45), 9, 10, (_, v) => (v > Y(49) ? fur : cloak)); skirt(q, cx - 11, cx + 11) })
    if (!back) { before(p, low); leaf(p, [cx - 3, Y(38)], [cx - 4, Y(49)], 7, hex('#a8482e')); leaf(p, [cx + 3, Y(38)], [cx + 4, Y(48)], 7, leafy) }
    const hy = Y(29)
    if (back) {
      before(p, q => { ear(q, cx - 9, hy - 6, 5.4, 0.9, false); ear(q, cx + 9, hy - 6, 5.4, 1, false) }); before(p, q => q.ellipse(cx, hy, 10, 9, ball(fur, cx, hy, 10, 9)))
      before(p, q => tail(q, cx + 3, 1)); before(p, q => cape(q, cx + 4, -1)); before(p, q => q.poly([[cx - 10, Y(33)], [cx, Y(36)], [cx + 10, Y(33)], [cx + 11, Y(42)], [cx + 8, Y(50)], [cx + 3, Y(47)], [cx - 2, Y(53) + s], [cx - 8, Y(48)], [cx - 11, Y(42)]], (u, v) => (v < Y(36) ? rim : Math.hypot(u - cx, v - Y(34)) < 7 ? deep : (u - cx + 40) % 7 < 2 ? deep : cloak))); return
    }
    before(p, q => ear(q, cx - 2, hy - 9, 4.6, 0.85)); before(p, q => head(q, cx, hy, -1)); before(p, q => ear(q, cx + 8, hy - 6, 5.6, 1))
    before(p, q => { q.poly([[cx - 10, Y(34)], [cx, Y(36)], [cx + 9, Y(33)], [cx + 12, Y(38)], [cx + 6, Y(42)], [cx - 6, Y(42)], [cx - 12, Y(38)]], (_, v) => (v > Y(39) ? deep : v < Y(36) ? rim : cloak)); q.ellipse(cx + 3, Y(39), 2.4, 2.4, hex('#e0b070')) })
    before(p, q => briar(q, [X(-22), Y(18) - s * 0.6], e)); before(p, arm)
  }, spark(p, view, step) {
    const s = legs(step), d = sink(step), hues = [hex('#f0842a'), hex('#ffc23e'), hex('#fff0a0')], k = view === 'front' ? 1 : -1, x = view === 'front' ? 13 : view === 'side' ? 59 : 57, y = 24 + d - s * 0.6
    flames(p, [x + k * 5, y - 2], [x + k * 25, y - 12], 13, k * 0.3, step, hues)
    for (let i = 0; i < 3; i++) { const t = (i * 5 + step * 3) % 12; const a = x + k * (8 + i * 8), b = Math.floor(y - 14 - t * 0.5); if (b > 0 && !p.solid(a, b)) p.set(a, b, hues[1]) }
  } },
} satisfies Record<string, Beast>
