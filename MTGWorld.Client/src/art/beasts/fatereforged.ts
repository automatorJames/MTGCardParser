import { type Fill, hex, lit, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, INK, legs, sink, slab, WHITE } from './tools.ts'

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
/** Points along a bend from a to b, pulled toward c. */
const bend = (a: Pt, c: Pt, b: Pt, n = 8): Pt[] => Array.from({ length: n + 1 }, (_, i) => { const t = i / n, u = 1 - t; return [u * u * a[0] + 2 * u * t * c[0] + t * t * b[0], u * u * a[1] + 2 * u * t * c[1] + t * t * b[1]] })
/** A ragged white thread of lightning with blue around it, which jumps from step to step. */
const thread = (p: Pixels, at: Pt[], step: number) => {
  const pts = at.map(([x, y], i): Pt => i && i < at.length - 1 ? [x + Math.sin(i * 2.7 + step * 2.1) * 1.8, y + Math.cos(i * 3.3 + step * 1.7) * 1.8] : [x, y])
  pts.forEach((b, i) => { if (i) p.line(pts[i - 1][0], pts[i - 1][1] + 1, b[0], b[1] + 1, hex('#6fa8ff')) }); pts.forEach((b, i) => { if (i) p.line(pts[i - 1][0], pts[i - 1][1], b[0], b[1], WHITE) })
}

/** Fate Reforged. */
export const FATEREFORGED = {
  /** A stern bald teacher, arms crossed over a midnight-blue robe with white hems that blows out to one side, and two small bald pupils who cross their arms just as he does. */
  monasteryMentor: { w: 60, h: 50, body: 31, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = 30, foot = 48, s = legs(step), d = sink(step), X = (u: number) => cx + e * u
    const robe = hex('#3d4170'), deep = hex('#262847'), hem = hex('#e6e4ee'), sash = hex('#b79a6c'), skin = hex('#d9a079'), wrap = hex('#c9a86a')
    const P = (q: Pixels, pts: Pt[], f: Fill) => q.poly(pts.map(([u, v]) => [X(u), v + d] as Pt), f)
    const skull = (q: Pixels, x: number, y: number, rx: number, ry: number, f: RGB) => {
      const dim = lit(f, 0.74)
      if (!side) { q.rect(x - rx - 0.5, y, 2, 3, f); q.rect(x + rx - 1, y, 2, 3, dim) }
      q.ellipse(x, y, rx, ry, ball(f, x, y, rx, ry)); q.rect(x - rx * 0.45, y - ry * 0.72, 2, 1, lit(f, 1.75)); q.rect(x - rx * 0.45 - 1, y - ry * 0.72 + 1, 1, 1, lit(f, 1.6))
      if (side) q.rect(x - 1, y, 2, 3, dim)
      if (back) q.rect(x - 2, y + ry - 2, 4, 1, dim)
    }
    const pupil = (x: number, f: RGB, k: number) => before(p, q => {
      const b = k > 0 ? 1 : 0, y = foot - 11 - b, l = k > 0 ? 1 : 0, r = k < 0 ? 1 : 0
      q.rect(x - 3, foot - 2 - l, 3, 2, INK); q.rect(x + 1, foot - 2 - r, 3, 2, INK)
      q.poly([[x - 4, y + 1], [x + 4, y + 1], [x + 5, foot - 2], [x - 5, foot - 2]], slab(robe, x - 5, 10)); q.rect(x - 4, foot - 3, 9, 1, hem)
      if (!back) { q.rect(x - 4, y + 3, side ? 8 : 9, 2, deep); q.rect(side ? x + 2 : x - 2, y + 3, 2, 2, f); if (!side) q.rect(x + 1, y + 3, 2, 2, lit(f, 0.85)) } else q.rect(x - 4, y + 4, 9, 1, sash)
      skull(q, x + 0.5, y - 4, 4.6, 5, f)
      if (side) { q.rect(x + 3, y - 4, 1, 2, INK); q.rect(x + 5, y - 2, 1, 1, f) } else if (!back) { q.rect(x - 2, y - 4, 1, 2, INK); q.rect(x + 2, y - 4, 1, 2, INK); q.rect(x, y - 1, 1, 1, lit(f, 0.55)) }
    })
    // Legs and boots.
    if (side) for (const [k, t] of [[-s, 0.7], [s, 1]]) { bar(p, [cx, 34 + d], [cx + k * 4, foot - 3 - (k > 0 ? 1 : 0)], 5, lit(deep, t * 1.2)); p.rect(cx + k * 4 - 2, foot - 3 - (k > 0 ? 1 : 0), 6, 3, INK) }
    else for (const [u, k] of [[-4, s], [4, -s]]) { const f = foot - (k > 0 ? 2 : 0); p.rect(X(u) - 2, 36, 5, f - 38, lit(deep, 1.2)); p.rect(X(u) - 3, f - 3, 6, 3, INK) }
    // The skirts of the robe, blown to one side.
    const blow = s * 1.5, skirt: Pt[] = side ? [[-5, 26], [4, 26], [7 + s, 41], [-3, 43], [-15, 40 + blow], [-19, 31 + blow], [-10, 31]] : [[-7, 26], [7, 26], [9, 41], [3, 37], [-4, 43], [-16, 40 + blow], [-20, 31 + blow], [-12, 31]]
    before(p, q => {
      P(q, skirt, (x, y) => ((x * e - y * 0.5 + 200) % 7 < 2 ? deep : robe)); const edge: Pt[] = side ? [[7 + s, 40], [-3, 42], [-15, 39 + blow], [-19, 31 + blow]] : [[9, 40], [3, 36], [-4, 42], [-16, 39 + blow], [-20, 31 + blow]]
      edge.forEach((b, i) => { if (i) { const a = edge[i - 1]; q.line(X(a[0]), a[1] + d, X(b[0]), b[1] + d, hem, 1); q.line(X(a[0]), a[1] - 1 + d, X(b[0]), b[1] - 1 + d, hem, 1) } })
      if (!back) { q.line(X(side ? 3 : 1), 27 + d, X(side ? 4 : 3), 37 + d, hem) }
    })
    before(p, q => {
      if (side) P(q, [[-5, 17], [2, 15], [6, 19], [5, 28], [-5, 28]], slab(robe, cx - 5, 11))
      else P(q, [[-9, 18], [-4, 15], [4, 15], [9, 18], [7, 28], [-7, 28]], slab(robe, cx - 9, 18))
      q.rect(side ? cx - 5 : cx - 7, 26 + d, side ? 10 : 14, 2, sash)
      if (back) { q.rect(cx - 4, 16 + d, 8, 1, hem); q.line(cx, 18 + d, cx, 25 + d, deep) } else if (!side) { P(q, [[-3, 15], [3, 15], [0, 21]], skin); q.line(cx - 4, 15 + d, cx, 21 + d, hem); q.line(cx + 3, 15 + d, cx, 21 + d, hem) } else q.line(cx + 2, 15 + d, cx + 5, 20 + d, hem)
    })
    // Sash ends, fluttering.
    before(p, q => { const u = side ? -3 : 7; q.line(X(u), 28 + d, X(u + 1 - s), 35 + d, sash, 2); q.line(X(u), 28 + d, X(u + 3 - s), 33 + d, lit(sash, 0.8), 2) })
    // Arms, folded for good.
    if (side) before(p, q => { limb(q, [[cx - 1, 19 + d], [cx, 25 + d], [cx + 7, 23 + d]], 5, slab(lit(robe, 1.15), cx - 3, 12), 4); q.rect(cx + 6, 21 + d, 2, 4, wrap); q.rect(cx + 8, 20 + d, 2, 3, skin) })
    else if (back) for (const u of [-1, 1]) before(p, q => limb(q, [[cx + u * 8, 20 + d], [cx + u * 11, 26 + d], [cx + u * 7, 26 + d]], 4.6, lit(robe, u < 0 ? 1.12 : 0.8)))
    else {
      before(p, q => { limb(q, [[cx + 8, 20 + d], [cx + 11, 26 + d], [cx - 4, 22 + d]], 4.8, lit(robe, 0.85), 4); q.rect(cx - 7, 20 + d, 3, 3, skin) })
      before(p, q => { limb(q, [[cx - 8, 20 + d], [cx - 11, 26 + d], [cx + 2, 25 + d]], 4.8, lit(robe, 1.18), 4); q.rect(cx + 2, 23 + d, 3, 4, wrap); q.rect(cx + 3, 24 + d, 1, 3, lit(wrap, 0.7)); q.rect(cx + 5, 22 + d, 3, 4, skin) })
    }
    before(p, q => {
      const x = side ? cx + 2 : cx, y = 9 + d; if (!back) q.rect(x - 2, y + 5, 4, 3, lit(skin, 0.7)); skull(q, x, y, side ? 6 : 5.6, 6.8, skin)
      if (side) { q.rect(x + 2, y - 1, 4, 1, lit(skin, 0.4)); q.rect(x + 3, y + 1, 2, 1, INK); q.rect(x + 6, y + 1, 1, 2, skin); q.rect(x + 3, y + 4, 2, 1, lit(skin, 0.5)) }
      else if (!back) { q.rect(x - 4, y - 2, 2, 1, lit(skin, 0.4)); q.rect(x - 2, y - 1, 2, 1, lit(skin, 0.4)); q.rect(x + 2, y - 2, 2, 1, lit(skin, 0.4)); q.rect(x, y - 1, 2, 1, lit(skin, 0.4)); q.rect(x - 3, y + 1, 2, 1, INK); q.rect(x + 1, y + 1, 2, 1, INK); q.rect(x - 1, y + 1, 1, 2, lit(skin, 0.82)); q.rect(x - 2, y + 4, 4, 1, lit(skin, 0.5)) }
    })
    pupil(X(-19), hex('#b87c56'), s); pupil(X(19), hex('#e6b48f'), -s)
  }, spark(p, view, step) {
    for (const [x, y, k] of [[8, 6, 0], [47, 3, 1], [52, 17, 2], [12, 21, 3]]) { const a = (step + k) % 4; p.rect((view === 'back' ? 58 - x : x) + a, y + a * 2, 2, 1, hex('#e0707c')) }
  } },

  /** A mouth with a swamp fish around it: a mossy dome of a head, blind white eyes at its corners, crooked teeth above and below a fat pink tongue, and a pink root of a lure dangling where you would like to look. */
  gurmagAngler: { w: 92, h: 64, body: 34, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', cx = 46, foot = 62, s = legs(step), d = sink(step), e = back ? -1 : 1, X = (u: number) => cx + e * u
    const hide = hex('#6f7048'), dark = hex('#3b3d2a'), pale = hex('#a3a072'), moss = hex('#5c7a38'), gum = hex('#a8657a'), tongue = hex('#d98a9e'), maw = hex('#1b1218'), ivory = hex('#e9e3c6'), lure = hex('#d08a92')
    const mud = (cy: number, rx: number, ry: number, mx = cx) => (x: number, y: number): RGB => { const t = ((x - mx) / rx) * 0.45 + ((y - cy) / ry) * 0.85, u = x >> 1, w = (y + (u % 2)) >> 1, n = (u * 7 + w * 13 + ((u * w) % 5) * 3) % 23; return t < -0.5 ? (n < 4 ? moss : pale) : t > 0.35 ? (n < 4 ? hide : dark) : n < 2 ? dark : n < 5 ? moss : hide }
    const tooth = (q: Pixels, x: number, y: number, h: number, lean = 0) => { q.poly([[x - 1.6, y], [x + 1.6, y], [x + lean, y + h]], ivory); q.set(x + 0.6, y + Math.sign(h), lit(ivory, 0.72)) }
    const fin = (q: Pixels, x: number, lift: number, dir: number, t: number) => { const f = foot - lift; q.poly([[x - dir * 3, f - 13], [x + dir * 5, f - 10], [x + dir * 10, f - 1], [x + dir * 7, f], [x + dir * 5, f - 2], [x + dir * 3, f], [x, f - 2], [x - dir * 2, f], [x - dir * 5, f - 3]], lit(hide, t)); for (const u of [0, 3, 6]) q.line(x + dir * u * 0.4, f - 9, x + dir * u, f - 3, lit(dark, t)) }
    const bait = (q: Pixels, at: Pt[]) => {
      at.forEach((b, i) => { if (i) q.line(at[i - 1][0], at[i - 1][1], b[0], b[1], i % 2 ? lure : lit(lure, 0.84), 2) }); const [x, y] = at[at.length - 1]
      q.ellipse(x + 1, y + 2, 2.6, 3.4, ball(lit(lure, 1.15), x + 1, y + 2, 2.6, 3.4)); for (const [u, v, w] of [[-6, 5, 1], [6, 2, 1], [-2, 12, 1], [0, 7, 2], [5, 14, 1]]) q.line(x + 1, y + 3, x + 1 + u + s * (v / 8), y + 3 + v, lure, w); q.rect(x, y + 2, 2, 1, lit(lure, 0.7))
    }
    if (side) {
      // Tail and far fins first.
      p.poly([[17, 36 + d], [9, 33 + d], [3, 22 + s * 2], [2, 33 + s], [5, 40 + s], [2, 52 + s * 2], [12, 47 + d], [20, 46 + d]], x => (x % 3 === 0 ? dark : hide))
      fin(p, 50, s > 0 ? 3 : 0, 1, 0.65); fin(p, 21, s < 0 ? 3 : 0, 1, 0.65)
      p.poly([[24, 24 + d], [26, 11 + d], [30, 18 + d], [33, 7 + d], [37, 15 + d], [41, 6 + d], [45, 15 + d]], x => (x % 4 === 0 ? dark : lit(hide, 0.85)))
      before(p, q => q.ellipse(36, 38 + d, 25, 21, mud(38 + d, 25, 21, 36)))
      // The mouth, a cave that takes half of it.
      before(p, q => { q.poly([[44, 20 + d], [72, 23 + d], [76, 54], [48, 56], [37, 44 + d]], maw); q.poly([[40, 40 + d], [45, 30 + d], [47, 40 + d], [52, 54], [44, 53]], (x, y) => ((x + y) % 5 === 0 ? lit(gum, 0.7) : gum)); q.poly([[47, 53], [51, 46], [62, 45], [72, 48], [75, 54]], (x, y) => (y < 48 ? lit(tongue, 1.15) : (x + y) % 9 === 0 ? gum : tongue)) })
      before(p, q => { q.poly([[36, 48], [45, 52], [60, 53], [76, 50], [79, 54], [75, 60], [56, 61], [40, 59]], mud(54, 22, 7, 58)) })
      for (const [x, h] of [[50, 5], [55, 7], [60, 4], [65, 8], [70, 5], [75, 7]]) tooth(p, x, 53, -h, 0.5)
      before(p, q => { q.poly([[32, 32 + d], [34, 18 + d], [44, 11 + d], [58, 11 + d], [70, 17 + d], [77, 25 + d], [77, 30 + d], [64, 27 + d], [50, 27 + d], [42, 34 + d]], mud(20 + d, 24, 11, 54)) })
      for (const [x, h] of [[48, 7], [53, 5], [58, 8], [63, 6], [68, 9], [72, 5], [76, 7]]) tooth(p, x, (x < 64 ? 27 : 28) + d, h)
      p.ellipse(52, 20 + d, 4.4, 4, dark); p.ellipse(52, 20 + d, 3.2, 2.9, hex('#dfe6e2')); p.ellipse(51, 19 + d, 1.4, 1.1, WHITE); p.rect(49, 16 + d, 6, 1, pale)
      before(p, q => fin(q, 41, s < 0 ? 3 : 0, 1, 1)); before(p, q => fin(q, 15, s > 0 ? 3 : 0, 1, 1))
      before(p, q => bait(q, bend([59, 11 + d], [79, -6 + d], [78 - s, 28 + d], 12).concat([[78 - s, 32 + d]]))); return
    }
    for (const [u, k] of [[-33, s], [33, -s]]) before(p, q => fin(q, X(u), k > 0 ? 3 : 0, Math.sign(u) * e, 0.85))
    if (back) {
      before(p, q => q.ellipse(cx, 36 + d, 34, 25, mud(36 + d, 34, 25)));
      for (const [u, v] of [[-22, 30], [-15, 44], [16, 26], [23, 42], [-10, 22]]) { p.ellipse(cx + u, v + d, 3, 2, pale); p.rect(cx + u - 2, v + 2 + d, 4, 1, dark) }
      before(p, q => { for (let i = 0; i < 5; i++) { const y = 9 + i * 7 + d; q.poly([[cx - 3, y + 7], [cx, y - 3], [cx + 3, y + 7]], i % 2 ? hide : pale) } })
      before(p, q => q.poly([[cx - 4, 40 + d], [cx + 4, 40 + d], [cx + 6 + s, 50], [cx + 14 + s * 3, 60], [cx + 4 + s * 3, 57], [cx + s * 3, 61], [cx - 4 + s * 3, 57], [cx - 14 + s * 3, 60], [cx - 6 + s, 50]], x => (Math.abs(x - cx) % 4 === 1 ? dark : hide)))
      before(p, q => bend([cx, 12 + d], [cx - 4, 2], [cx - 9 + s, 4 + d], 8).forEach(a => q.rect(a[0], a[1], 2, 2, lure))); return
    }
    before(p, q => q.ellipse(cx, 40 + d, 36, 32, (x, y) => (y > 60 ? null : mud(38 + d, 36, 30)(x, y))))
    before(p, q => { q.poly([[17, 57], [18, 40 + d], [25, 28 + d], [36, 22 + d], [46, 21 + d], [56, 22 + d], [67, 28 + d], [74, 40 + d], [75, 57]], maw); for (const u of [-1, 1]) q.poly([[cx + u * 29, 56], [cx + u * 28, 41 + d], [cx + u * 25, 34 + d], [cx + u * 24, 44], [cx + u * 21, 56]], (x, y) => ((x + y) % 5 === 0 ? lit(gum, 0.7) : lit(gum, u < 0 ? 1 : 0.82))) })
    for (let y = 30; y < 46; y += 4) for (let x = 28; x < 64; x++) if (Math.abs(x - cx) < 16 - (38 - y) * 0.4 && x % 2) p.set(x, y + d + Math.round(Math.abs(x - cx) * 0.25), hex('#33222b'))
    before(p, q => { q.ellipse(cx - 9, 53 + s * 0.5, 12, 6, ball(tongue, cx - 9, 53, 12, 6)); q.ellipse(cx + 9, 53 - s * 0.5, 12, 6, ball(lit(tongue, 0.95), cx + 9, 53, 12, 6)) })
    before(p, q => { q.poly([[10, 52], [17, 55], [30, 58], [46, 57], [62, 58], [75, 55], [82, 52], [80, 59], [70, 62], [22, 62], [12, 59]], mud(56, 36, 6)) })
    for (const [x, h] of [[13, 7], [18, 9], [23, 5], [28, 8], [34, 4], [45, 6], [51, 9], [57, 5], [62, 8], [67, 6], [71, 8]]) tooth(p, x + 4, 58, -h, x < 42 ? -0.6 : 0.6)
    for (const [x, y, h] of [[16, 36, 6], [20, 30, 8], [25, 26, 7], [30, 23, 9], [35, 22, 5], [48, 22, 6], [53, 23, 9], [58, 26, 6], [63, 29, 8], [67, 35, 6]]) tooth(p, x + 4, y + d, h)
    for (const u of [-1, 1]) { const x = cx + u * 26, y = 21 + d; p.ellipse(x, y, 5.4, 5, dark); p.ellipse(x, y, 4, 3.6, hex('#dfe6e2')); p.ellipse(x - 1, y - 1, 1.6, 1.3, WHITE); p.ellipse(x + 1, y + 1, 1.2, 1, hex('#a9bcc0')); p.line(x - u * 5, y - 2, x + u * 4, y - 5, pale, 1); p.line(x - u * 5, y - 3, x + u * 4, y - 6, hide) }
    for (const [x, h] of [[28, 4], [38, 3], [57, 5]]) p.rect(x + 4, 11 + d, 1, h, moss)
    before(p, q => bait(q, bend([cx - 6, 9 + d], [cx - 5, 1 + d], [cx - 1, 9 + d], 6).concat(bend([cx - 1, 9 + d], [cx + 2, 20 + d], [cx + 3 + s, 29 + d], 8))))
  } },

  /** A bored young khan who won't get up: pale, gold-crowned, slumped in a green scallop of a throne with a finger at his temple, a coiled whip in his gilded hand and bananas and grapes within reach. It is the throne that walks, on four gold paws. */
  tasigurTheGoldenFang: { w: 76, h: 68, body: 35, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', cx = 36, foot = 66, s = legs(step), d = sink(step), e = back ? -1 : 1, X = (u: number) => (back ? 75 - cx - u : cx + u)
    const teal = hex('#2e7f78'), deep = hex('#1a4a4b'), pale = hex('#5db3a2'), gold = hex('#dba93a'), rust = hex('#c26a34'), skin = hex('#d3c3cc'), hair = hex('#241d2b'), stone = hex('#5a5860'), whip = hex('#2a1c1c')
    const paw = (q: Pixels, x: number, lift: number, t: number, toes = 0) => { const f = foot - lift; q.rect(x - 3, f - 9, 6, 5, lit(gold, t * 0.8)); q.ellipse(x + toes, f - 3, 5, 3.4, ball(lit(gold, t), x + toes, f - 3, 5, 3.4)); for (const u of [-2, 1]) q.rect(x + toes + u, f - 3, 1, 3, lit(gold, t * 0.5)) }
    const fruit = (q: Pixels, x: number, y: number, m: number) => {
      for (const [u, v, c] of [[6, -6, '#d9a526'], [3, -10, '#f2cf3a']] as [number, number, string][]) { const at = bend([x + m, y - 2], [x + m * (5 + u), y], [x + m * (4 + u), y + v], 8); limb(q, at, 3.8, hex(c), 2.4); q.line(at[2][0], at[2][1] - 1, at[6][0] - 1, at[6][1], hex('#ffe98a')); q.rect(at[8][0] - 0.5, at[8][1] - 1.5, 1, 2, hex('#5a4020')) }
      q.ellipse(x + m * 1, y - 2, 2.6, 2.6, hex('#e0702c')); q.ellipse(x - m * 1, y - 4, 2.4, 2.6, hex('#d9b04a'))
      for (const [u, v] of [[-3, -3], [-5, -1], [-2, 0], [-5, 2], [-3, 3], [-6, 5], [-4, 6], [-5, 8]]) { q.ellipse(x + m * u, y + v, 1.7, 1.7, hex('#8fb844')); q.set(x + m * u - 1, y + v - 1, hex('#d2ea8e')) }
    }
    const coil = (q: Pixels, x: number, y: number) => { for (const [rx, ry, u] of [[6.5, 11, 0], [3.5, 7, 1], [7, 7.5, 0]]) for (let k = 0; k < 90; k++) { const a = (k / 90) * Math.PI * 2; q.set(x + u + s + Math.cos(a) * rx, y + ry + Math.sin(a) * ry, k > 50 && k < 72 ? hex('#8a6256') : whip); if (rx > 6.6) q.set(x + u + s + Math.cos(a) * rx, y + ry + 1 + Math.sin(a) * ry, whip) } }
    const crown = (q: Pixels, x: number, y: number) => { q.ellipse(x, y - 3, 6, 4, hair); for (const u of side ? [-4, 2] : [-5, 5]) q.ellipse(x + u, y - 4, 2.4, 3, hair); q.poly([[x - 2, y - 2], [x, y - 8], [x + 2, y - 2]], gold); q.rect(x - 5, y - 1, 10, 2, gold); q.rect(x - 1, y - 1, 2, 2, hex('#3fb5a4')); if (!back) { q.rect(x - 4, y + 1, 1, 1, gold); q.rect(x + 3, y + 1, 1, 1, gold); q.rect(x - 1, y + 1, 2, 1, gold) } }
    const shell = (q: Pixels, x: number, y: number, r: number) => q.ellipse(x, y, r, r * 1.02, (u, v) => {
      if (v > y + 7) return null
      const a = Math.atan2(y + 4 - v, u + 0.5 - x), h = Math.hypot(u + 0.5 - x, v - y) / r, k = ((a / Math.PI) * 9 + 18) % 1
      return h > 0.93 ? pale : h > 0.86 ? deep : k < 0.16 ? deep : k < 0.42 ? pale : h < 0.62 && h > 0.54 ? (back ? deep : rust) : teal
    })
    if (side) {
      before(p, q => paw(q, 23, s < 0 ? 3 : 0, 0.65, 1)); before(p, q => paw(q, 47, s > 0 ? 3 : 0, 0.65, 1))
      // The far stand with the fruit, and the back of the throne, a shell seen on edge.
      before(p, q => { q.rect(51, 37 + d, 10, 21, slab(lit(stone, 0.8), 51, 10)); q.rect(50, 35 + d, 12, 3, stone); q.rect(51, 44 + d, 10, 1, INK) }); before(p, q => fruit(q, 55, 35 + d, 1)); before(p, q => paw(q, 57, s > 0 ? 3 : 0, 0.65, 1))
      before(p, q => { q.poly([[15, 58 + d], [11, 30 + d], [12, 12 + d], [17, 5 + d], [22, 9 + d], [23, 28 + d], [25, 58 + d]], x => (x < 14 ? pale : x % 4 === 0 ? deep : teal)); q.line(17, 6 + d, 22, 10 + d, pale, 2); q.rect(13, 30 + d, 10, 2, rust) })
      before(p, q => { q.rect(19, 46 + d, 31, 12, slab(teal, 19, 31)); q.rect(18, 46 + d, 33, 2, pale); q.rect(18, 56 + d, 33, 2, gold); for (let x = 23; x < 49; x += 5) q.rect(x, 49 + d, 2, 6, deep) })
      // Him.
      before(p, q => q.poly([[25, 14 + d], [34, 12 + d], [33, 24 + d], [30, 36 + d], [23, 35 + d]], hair))
      before(p, q => limb(q, [[46, 47 + d], [52, 56 + d + s], [54, 62 + s]], 5, lit(skin, 0.75), 4))
      before(p, q => { q.poly([[27, 26 + d], [36, 25 + d], [37, 32 + d], [35, 40 + d], [27, 40 + d]], slab(skin, 27, 10)); q.line(33, 26 + d, 37, 30 + d, gold) })
      before(p, q => { limb(q, [[32, 44 + d], [46, 43 + d], [47, 54 + d], [47, 60 - s]], 7, skin, 4.4); q.rect(45, 61 - s, 7, 3, gold) })
      before(p, q => { q.poly([[25, 39 + d], [37, 40 + d], [43, 41 + d], [41, 48 + d], [34, 53 + d + s], [27, 49 + d]], x => (x % 5 === 1 ? gold : x % 5 === 3 ? teal : deep)); q.poly([[26, 37 + d], [36, 37 + d], [39, 43 + d], [26, 43 + d]], slab(gold, 26, 12)) })
      before(p, q => { limb(q, [[36, 30 + d], [46, 33 + d], [43, 21 + d]], 3, lit(skin, 0.78)); q.rect(42, 17 + d, 3, 3, lit(skin, 0.85)); q.line(41, 17 + d, 40, 15 + d + (step === 1 ? 1 : 0), lit(skin, 0.85)) })
      before(p, q => { q.ellipse(34, 18 + d, 5.4, 6, ball(skin, 34, 18 + d, 5.4, 6)); q.poly([[27, 12 + d], [33, 11 + d], [33, 17 + d], [31, 25 + d], [26, 26 + d]], hair); q.rect(39, 19 + d, 1, 2, skin); q.rect(36, 17 + d, 3, 1, hair); q.rect(37, 18 + d, 1, 1, INK); q.rect(37, 22 + d, 2, 1, hex('#8c5a66')); crown(q, 33, 14 + d) })
      before(p, q => coil(q, 42, 39 + d)); before(p, q => { limb(q, [[30, 29 + d], [31, 37 + d]], 5, gold, 4.6); limb(q, [[31, 37 + d], [40, 38 + d]], 4.6, lit(gold, 0.85), 4); q.rect(31, 32 + d, 2, 1, lit(gold, 1.5)); q.line(37, 40 + d, 48, 36 + d, whip, 2); q.rect(47, 35 + d, 3, 3, gold); q.rect(41, 36 + d, 4, 4, skin) })
      before(p, q => paw(q, 20, s > 0 ? 3 : 0, 1, 1)); before(p, q => paw(q, 45, s < 0 ? 3 : 0, 1, 1)); return
    }
    const l = s > 0 ? 3 : 0, r = s < 0 ? 3 : 0
    const stand = () => { before(p, q => { const x = X(26); q.poly([[x - 7, 39 + d], [x + 7, 39 + d], [x + 5, 44 + d], [x + 6, 58 + d], [x - 6, 58 + d], [x - 5, 44 + d]], slab(stone, x - 6, 13)); q.rect(x - 7, 38 + d, 14, 3, lit(stone, 1.25)); q.rect(x - 5, 46 + d, 10, 1, INK); q.rect(x - 2, 49 + d, 4, 4, lit(stone, 0.55)) }); before(p, q => fruit(q, X(26), 38 + d, e)) }
    const claws = () => { before(p, q => paw(q, X(-17), l, 1)); before(p, q => paw(q, X(10), r, 0.9)); before(p, q => paw(q, X(27), l, 0.9)) }
    if (back) {
      before(p, q => crown(q, X(1), 12 + d)); before(p, q => coil(q, X(-25), 42 + d)); stand()
      before(p, q => { q.rect(X(0) - 20, 36 + d, 40, 22, slab(deep, X(0) - 20, 40)); q.rect(X(0) - 20, 56 + d, 40, 2, gold) }); before(p, q => shell(q, X(0), 32 + d, 23)); before(p, q => { q.rect(X(0) - 3, 32 + d, 6, 24, teal); q.ellipse(X(0), 34 + d, 6, 5, ball(gold, X(0), 34 + d, 6, 5)) })
      claws(); return
    }
    before(p, q => shell(q, cx, 30 + d, 25)); before(p, q => { q.rect(15, 35 + d, 42, 23, slab(deep, 15, 42)); q.rect(15, 44 + d, 42, 2, pale); q.rect(15, 56 + d, 42, 2, gold); for (let x = 20; x < 55; x += 6) q.rect(x, 48 + d, 2, 7, teal) })
    before(p, q => { q.rect(11, 40 + d, 9, 18, slab(teal, 11, 9)); q.rect(10, 38 + d, 11, 3, gold); q.rect(14, 43 + d, 2, 13, deep) }); stand(); claws()
    before(p, q => q.poly([[28, 17 + d], [32, 10 + d], [41, 10 + d], [45, 18 + d], [46, 36 + d], [40, 40 + d], [29, 32 + d]], hair))
    before(p, q => { q.poly([[26, 28 + d], [33, 25 + d], [41, 25 + d], [48, 28 + d], [46, 35 + d], [45, 42 + d], [29, 42 + d], [28, 35 + d]], slab(skin, 26, 22)); q.rect(36, 24 + d, 3, 3, lit(skin, 0.78)); q.line(32, 26 + d, 37, 28 + d, gold); q.line(37, 28 + d, 42, 26 + d, gold); q.rect(36, 29 + d, 2, 2, gold); q.rect(30, 33 + d, 5, 1, lit(skin, 0.76)); q.rect(39, 33 + d, 5, 1, lit(skin, 0.7)); q.rect(37, 38 + d, 1, 1, lit(skin, 0.6)) })
    before(p, q => { limb(q, [[41, 46 + d], [49, 48 + d], [47, 58 + d + s]], 6.4, lit(skin, 0.86), 4.4); q.rect(44, 61 + d + s, 7, 2, gold) })
    before(p, q => { limb(q, [[32, 46 + d], [23, 46 + d], [27, 58 + d - s]], 6.4, skin, 4.4); q.rect(23, 61 + d - s, 7, 2, gold) })
    before(p, q => { q.poly([[30, 42 + d], [44, 42 + d], [48, 46 + d], [45, 51 + d], [41, 50 + d], [37, 58 + d], [33, 51 + d], [27, 50 + d], [26, 45 + d]], (x, y) => ((x * 2 + y + 60) % 11 < 2 ? gold : x % 4 === 0 ? teal : deep)); q.poly([[30, 39 + d], [37, 41 + d], [44, 39 + d], [45, 44 + d], [37, 47 + d], [29, 44 + d]], slab(gold, 29, 16)); q.line(31, 43 + d, 37, 45 + d, lit(gold, 0.55)); q.line(37, 45 + d, 43, 43 + d, lit(gold, 0.55)) })
    // One finger at the temple, which taps.
    before(p, q => { limb(q, [[45, 29 + d], [54, 36 + d], [48, 22 + d]], 3.8, lit(skin, 0.92), 3.4); q.rect(49, 27 + d, 4, 1, gold); q.rect(50, 29 + d, 4, 1, gold); q.rect(46, 18 + d, 4, 4, skin); q.line(45, 18 + d, 43, 16 + d + (step === 1 ? 1 : 0), skin) })
    before(p, q => { const x = 37, y = 18 + d; q.ellipse(x, y, 5.6, 6.4, ball(skin, x, y, 5.6, 6.4)); q.rect(x - 3, y + 4, 7, 3, lit(skin, 0.9)); q.rect(x - 6, y - 4, 2, 12, hair); q.rect(x + 4, y - 4, 2, 4, hair); q.rect(x - 4, y - 1, 3, 1, hair); q.rect(x + 1, y - 1, 3, 1, hair); q.rect(x - 3, y, 2, 1, hex('#8a7a88')); q.rect(x + 1, y, 2, 1, hex('#8a7a88')); q.rect(x - 2, y + 1, 1, 1, INK); q.rect(x + 2, y + 1, 1, 1, INK); q.rect(x - 2, y + 4, 4, 1, hex('#7c5563')); crown(q, x, y - 4) })
    before(p, q => coil(q, 12, 37 + d))
    before(p, q => { limb(q, [[29, 29 + d], [24, 34 + d]], 5.4, gold, 5); limb(q, [[24, 34 + d], [14, 36 + d]], 5, lit(gold, 0.86), 4); q.rect(25, 29 + d, 3, 1, lit(gold, 1.6)); q.rect(18, 34 + d, 1, 4, lit(gold, 0.55)); q.line(4, 35 + d, 17, 38 + d, whip, 2); q.rect(3, 34 + d, 3, 3, gold); q.rect(10, 34 + d, 4, 5, skin) })
  } },

  /** An orc as broad as a door, stooped under a black bearskin, slate-blue war paint over a scowl, a string of teeth at the neck, and across the whole of it a pole with a crescent of a blade that glows like a hearth. */
  shamanOfTheGreatHunt: { w: 92, h: 62, body: 33, glow: 0.04, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', cx = 48, foot = 60, s = legs(step), d = sink(step), X = (u: number) => (back ? 91 - cx - u : cx + u)
    const fur = hex('#3d332f'), tuft = hex('#665347'), black = hex('#221c1e'), skin = hex('#a86a52'), paint = hex('#7f93b0'), cloth = hex('#5c6270'), hide = hex('#7d5a3c'), bone = hex('#e8dcc0'), wood = hex('#5b3a30')
    const shag = (x0: number): Fill => (x, y) => { const k = (x * 7 + ((y + x * 3) >> 2) * 5 + 300) % 13; return k < 3 ? tuft : k > 10 || x > x0 ? black : fur }
    const fringe = (q: Pixels, at: Pt[], h: number) => at.forEach(([x, y], i) => q.poly([[x - 3, y - 2], [x + 3, y - 2], [x + (i % 2 ? 1 : -1), y + h + (i % 3)]], i % 2 ? fur : tuft))
    const leg = (q: Pixels, a: Pt, k: Pt, b: Pt, t: number) => { limb(q, [a, k, b], 11, slab(lit(cloth, t), k[0] - 6, 12), 9); q.rect(k[0] - 4, k[1] + 1, 7, 1, lit(cloth, t * 0.6)); q.rect(b[0] - 5, b[1] - 3, 10, 2, lit(tuft, t)); q.rect(b[0] - 5, b[1], side ? 13 : 11, foot - (foot - b[1] > 4 ? foot - b[1] - 4 : 0) - b[1], lit(black, 1.3)) }
    /** The great blade, from the head of its pole; the way it bows is out and down. */
    const axe = (q: Pixels, a: Pt, b: Pt, m: number) => {
      const n = Math.hypot(b[0] - a[0], b[1] - a[1]), t: Pt = [(b[0] - a[0]) / n, (b[1] - a[1]) / n], o: Pt = [-t[1] * m, t[0] * m], at = (along: number, out: number): Pt => [a[0] + t[0] * along + o[0] * out, a[1] + t[1] * along + o[1] * out]
      bar(q, a, b, 3.4, (x, y) => ((x + y) % 6 === 0 ? lit(wood, 1.4) : wood)); limb(q, [at(n - 5, 0), b], 4.4, black, 5)
      const rim: Pt[] = [], inner: Pt[] = []; for (let i = 0; i <= 12; i++) { const u = i / 12 * 2 - 1; rim.push(at(1 + u * 18, 2 + 15 * (1 - u * u))); inner.push(at(1 - u * 18, 2 + 5 * (1 - u * u))) }
      const mid = at(1, -3), edge = (x: number, y: number) => Math.hypot(x - mid[0], y - mid[1])
      q.poly([...rim, ...inner], (x, y) => { const k = edge(x, y); return k > 18 ? hex('#fff0b8') : (x * 3 + y * 5) % 17 < 2 ? hex('#b5622c') : k > 13 ? hex('#f5b65a') : hex('#d98638') })
      bar(q, at(1, 0), at(0, 8), 3, black); bar(q, at(8, 0), at(6, 7), 3, black); q.poly([at(4, -1), at(8, -5), at(10, -1)], wood)
    }
    const fist = (q: Pixels, x: number, y: number, t: number) => { q.ellipse(x, y, 4, 3.8, ball(lit(skin, t), x, y, 4, 3.8)); for (const u of [-2, 0, 2]) q.rect(x + u, y, 1, 3, lit(skin, t * 0.62)) }
    const arm = (q: Pixels, at: Pt[], t: number) => { limb(q, at, 10, shag(200), 7); const [a, b] = [at[at.length - 2], at[at.length - 1]]; for (const k of [0.45, 0.75]) q.ellipse(a[0] + (b[0] - a[0]) * k, a[1] + (b[1] - a[1]) * k, 3.2, 1, lit(hide, t)) }
    if (side) {
      const c = 38; before(p, q => leg(q, [c - 4, 42 + d], [c + 2 - s * 4, 49], [c - 3 - s * 8, foot - 4 - (s < 0 ? 3 : 0)], 0.68))
      before(p, q => arm(q, [[c + 8, 27 + d], [c + 15, 37 + d], [c + 7, 42 + d + s]], 0.7))
      before(p, q => leg(q, [c - 2, 42 + d], [c + 6 + s * 4, 49], [c + s * 8, foot - 4 - (s > 0 ? 3 : 0)], 1))
      before(p, q => { q.poly([[c - 13, 22 + d], [c + 8, 20 + d], [c + 12, 32 + d], [c + 7, 44 + d], [c - 10, 45 + d]], slab(hide, c - 12, 24)); q.rect(c - 10, 40 + d, 18, 3, black); q.rect(c + 4, 40 + d, 3, 3, bone); fringe(q, [[c - 8, 46 + d], [c - 3, 47 + d], [c + 2, 46 + d], [c + 6, 45 + d]], 5) })
      before(p, q => { q.ellipse(c - 3, 22 + d, 17, 13, shag(c + 30)); fringe(q, [[c - 17, 27 + d], [c - 13, 32 + d], [c - 8, 34 + d], [c - 2, 35 + d]], 6); for (let i = 0; i < 6; i++) q.poly([[c - 17 + i * 4, 17 - i + d], [c - 20 + i * 4, 9 - i * 0.8 + d], [c - 12 + i * 4, 13 - i + d]], i % 2 ? tuft : fur) })
      // The head hangs low in front.
      before(p, q => { const x = c + 14, y = 21 + d; q.ellipse(x, y, 7.4, 8, ball(skin, x, y, 7.4, 8)); q.rect(x + 5, y - 1, 4, 4, skin); q.rect(x + 2, y + 4, 7, 4, lit(skin, 0.85)); q.poly([[x - 6, y - 8], [x + 4, y - 9], [x + 8, y - 3], [x + 7, y - 1], [x - 2, y - 2]], (u, v) => ((u + v) % 5 === 0 ? lit(paint, 0.7) : paint)); q.rect(x + 2, y - 2, 6, 1, black); q.rect(x + 4, y - 1, 2, 2, hex('#ffd76a')); q.rect(x + 3, y + 4, 6, 1, black); q.rect(x + 6, y + 2, 1, 3, bone); q.poly([[x - 1, y - 8], [x, y - 14], [x + 3, y - 8]], bone); q.poly([[x - 9, y - 8], [x - 1, y - 8], [x - 3, y], [x - 4, y + 9], [x - 10, y + 8]], shag(99)) })
      before(p, q => { for (let i = 0; i < 4; i++) q.poly([[c + 5 + i * 3, 31 - i * 0.6 + d], [c + 8 + i * 3, 31 - i * 0.6 + d], [c + 6.5 + i * 3, 36 - i * 0.6 + d]], bone) })
      before(p, q => axe(q, [74, 27 + d + s], [19, 55 + d - s], -1)); before(p, q => arm(q, [[c - 5, 27 + d], [c - 1, 40 + d], [c + 10, 43 + d + s * 0.4]], 1)); before(p, q => fist(q, c + 13, 42 + d + s * 0.4, 1.1)); return
    }
    before(p, q => leg(q, [X(-7), 42 + d], [X(-11), 48], [X(-11), foot - 4 - (s > 0 ? 3 : 0)], back ? 0.85 : 1)); before(p, q => leg(q, [X(7), 42 + d], [X(11), 48], [X(12), foot - 4 - (s < 0 ? 3 : 0)], back ? 1 : 0.82))
    const haft: [Pt, Pt] = [[X(-28), 15 + d + s], [X(33), 52 + d - s]]
    if (back) { before(p, q => axe(q, haft[0], haft[1], -1)); before(p, q => arm(q, [[X(-16), 24 + d], [X(-23), 31 + d], [X(-19), 24 + d + s * 0.6]], 1)) }
    before(p, q => { q.poly([[X(-14), 22 + d], [X(14), 22 + d], [X(12), 45 + d], [X(-12), 45 + d]], slab(hide, X(0) - 14, 28)); q.rect(X(0) - 13, 40 + d, 26, 3, black); if (!back) { q.rect(X(0) - 3, 39 + d, 6, 5, bone); q.rect(X(0) - 1, 41 + d, 2, 2, black) } fringe(q, [-10, -5, 0, 5, 10].map(u => [X(u), 46 + d] as Pt), 6) })
    const pelt = (q: Pixels) => { q.poly([[X(-21), 29 + d], [X(-22), 20 + d], [X(-15), 12 + d], [X(-7), 8 + d], [X(7), 8 + d], [X(15), 12 + d], [X(22), 20 + d], [X(21), 29 + d], [X(10), 32 + d], [X(0), 33 + d], [X(-10), 32 + d]], shag(X(0) + 19)); for (const [u, v] of [[-19, 16], [-14, 12], [-9, 9], [9, 9], [14, 12], [19, 16]]) q.poly([[X(u - 3), v + 3 + d], [X(u + Math.sign(u) * 3), v - 5 + d], [X(u + 3), v + 3 + d]], u % 2 ? tuft : fur); fringe(q, [-19, -14, -9, 9, 14, 19].map(u => [X(u), 31 + d] as Pt), 5) }
    if (back) {
      before(p, q => arm(q, [[X(17), 25 + d], [X(23), 35 + d], [X(22), 41 + d - s * 0.6]], 0.8)); before(p, pelt); before(p, q => { q.ellipse(X(0), 15 + d, 8.5, 9.5, shag(X(0) + 5)); for (const u of [-4, 4]) q.poly([[X(u - 1.5), 8 + d], [X(u), 2 + d], [X(u + 1.5), 8 + d]], bone); fringe(q, [-6, -2, 2, 6].map(u => [X(u), 24 + d] as Pt), 6) })
      before(p, q => { for (const [u, v] of [[-10, 24], [11, 22], [0, 35]]) q.rect(X(u) - 1, v + d, 3, 2, tuft) }); return
    }
    before(p, pelt)
    // Teeth on a string, and the face over them.
    before(p, q => { for (let i = -3; i <= 3; i++) { const y = 33 - Math.abs(i) * 1.6 + d; q.poly([[cx + i * 3.4 - 1.6, y], [cx + i * 3.4 + 1.6, y], [cx + i * 3.4, y + 6]], i % 2 ? bone : lit(bone, 0.84)) } })
    before(p, q => {
      const x = cx, y = 20 + d; q.ellipse(x, y, 8.4, 9, shag(x + 6)); q.poly([[x - 6, y - 4], [x + 6, y - 4], [x + 7, y + 3], [x + 4, y + 9], [x - 4, y + 9], [x - 7, y + 3]], ball(skin, x, y + 2, 8, 8)); q.poly([[x - 7, y - 2], [x - 5, y - 8], [x, y - 10], [x + 5, y - 8], [x + 7, y - 2], [x + 1, y - 1], [x, y + 3], [x - 1, y - 1]], (u, v) => ((u * 2 + v) % 7 === 0 ? lit(paint, 0.72) : u > x + 2 ? lit(paint, 0.85) : paint))
      for (const u of [-4, 4]) q.poly([[x + u - 1.5, y - 7], [x + u + Math.sign(u), y - 14], [x + u + 1.5, y - 7]], bone)
      q.line(x - 6, y - 2, x - 1, y, black); q.line(x + 5, y - 2, x + 1, y, black); q.rect(x - 5, y, 3, 2, hex('#ffd76a')); q.rect(x + 2, y, 3, 2, hex('#ffd76a')); q.rect(x - 3, y, 1, 2, black); q.rect(x + 2, y, 1, 2, black); q.rect(x - 2, y + 2, 4, 2, lit(skin, 0.75)); q.rect(x - 4, y + 5, 8, 2, black); q.rect(x - 3, y + 4, 1, 3, bone); q.rect(x + 2, y + 4, 1, 3, bone)
    })
    before(p, q => arm(q, [[X(17), 25 + d], [X(25), 34 + d], [X(21), 41 + d - s * 0.6]], 0.8)); before(p, q => axe(q, haft[0], haft[1], 1))
    before(p, q => fist(q, X(20), 44 + d - s * 0.6, 0.85)); before(p, q => arm(q, [[X(-16), 25 + d], [X(-22), 34 + d], [X(-15), 24 + d + s * 0.6]], 1)); before(p, q => fist(q, X(-13), 24 + d + s * 0.6, 1.1))
  }, spark(p, view, step) {
    for (const [x, y] of [[4, 40], [28, 4], [62, 6], [78, 26], [70, 50], [10, 52]]) { const a = (step * 3 + x) % 12, u = (view === 'back' ? 89 - x : x) - Math.floor(a / 3), v = y + a * 0.6; if (!p.solid(u, v)) p.rect(u, v, x % 4 ? 1 : 2, 1, hex('#e6eeff')) }
  } },

  /** A storm wound up in dark green water: a great curling pipe of it with lightning shut in the middle, two streams flung out like arms, and long wet strands trailing to the ground. */
  torrentElemental: { w: 92, h: 76, body: 36, flies: true, glow: 0.1, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', s = legs(step), d = sink(step), e = back ? -1 : 1, cx = 46, cy = 31 + d, X = (u: number) => cx + e * u
    const sea = hex('#465448'), dark = hex('#242e2c'), moss = hex('#6d7a3e'), foam = hex('#a9bdb4'), blue = hex('#2f5fc4'), sky = hex('#79b4ff')
    const wet = (k: number, t = 1): RGB => lit(k < 0.16 ? foam : k < 0.34 ? moss : k < 0.7 ? sea : dark, t)
    /** A stream through a bend, its own threads running along it. */
    const stream = (q: Pixels, at: Pt[], wide: number, end: number, t = 1) => at.forEach((a, i) => { if (!i) return; const b = at[i - 1], n = at.length - 1, w = wide + ((end - wide) * i) / n, l = Math.hypot(a[0] - b[0], a[1] - b[1]) || 1, ox = -(a[1] - b[1]) / l, oy = (a[0] - b[0]) / l; for (let j = -w / 2; j <= w / 2; j += 0.5) { const k = ((j / w + 0.5) * 2.3 + i * 0.03 + (wide > 9 ? (Math.floor(i / 2 + step) % 4) * 0.05 : 0)) % 1; q.line(b[0] + ox * j, b[1] + oy * j, a[0] + ox * j, a[1] + oy * j, wet(k, t)) } })
    const roots = (at: [number, number, number, number][], x0: number, y0: number, t: number) => at.forEach(([u, m, y, w], i) => before(p, q => stream(q, bend([x0 + e * u * 0.14, y0], [x0 + e * m, y + 1], [x0 + e * u + (i % 2 ? s : -s) * 2, y], 12), w, 1.2, t)))
    if (side) {
      roots([[-36, -12, 69, 9], [30, 10, 71, 8]], 46, 44 + d, 0.72); roots([[-20, -6, 74, 8], [14, 3, 74, 7]], 46, 44 + d, 1)
      before(p, q => stream(q, bend([50, 18 + d], [64, 2], [84, 9 + s * 2], 12), 8, 1.4, 0.75))
      for (const [x, y, u, v] of [[30, 17, 16, 5], [42, 10, 28, 1.5], [26, 42, 10, 48]]) before(p, q => stream(q, bend([x, y + d], [(x + u) / 2 - 1, y + d], [u, v + d + s], 10), 6, 1))
      // The pipe lies along its way: a mouth in front, a tail that twists off behind.
      before(p, q => { stream(q, bend([38, 30 + d], [14, 40 + s], [8, 20 + s * 2], 14).concat(bend([8, 20 + s * 2], [6, 10 + s], [16, 9 + s * 2], 6)), 20, 2) })
      before(p, q => q.poly([[22, 30 + d], [30, 15 + d], [46, 8 + d], [60, 9 + d], [64, 31 + d], [58, 53 + d], [44, 52 + d], [28, 45 + d]], (x, y) => { const c = (x - 20) / 44, k = (x * 0.17 + Math.pow((y - cy) / 24, 2) * 1.1 - step * 0.25 + 9) % 1; return wet(k, c > 0.5 && y < cy ? 1.12 : y > cy + 10 ? 0.78 : 1) }))
      before(p, q => { q.ellipse(61, cy, 12, 24, (x, y) => wet((Math.atan2(y - cy, (x - 61) * 2) / Math.PI * 3 + Math.hypot((x - 61) * 2, y - cy) * 0.13 - step * 0.25 + 9) % 1)); q.ellipse(64, cy, 8, 17, (x, y) => { const k = Math.hypot((x - 64) * 2.1, y - cy); return k > 14 ? dark : k > 11 ? hex('#1c3f8c') : k > 6 ? blue : hex('#4f8cf0') }) })
      for (const [x, y, v] of [[60, 16, 7], [66, 15, 8], [61, 47, -8], [67, 46, -6]]) p.poly([[x - 1.5, y + d], [x + 1.5, y + d], [x, y + v + d]], dark)
      before(p, q => stream(q, bend([40, 42 + d], [52, 58], [80, 50 - s * 3], 14), 8, 1.4)); return
    }
    roots([[-40, -12, 68, 9], [40, 13, 68, 9]], cx, 46 + d, 0.74); roots([[-27, -9, 73, 8], [29, 9, 73, 8], [-13, -3, 74, 7], [13, 5, 74, 7]], cx, 47 + d, 1)
    // The arms: a thick one that bends up and over, a longer one thrown wide.
    before(p, q => stream(q, bend([X(-14), 34 + d], [X(-36), 44 + s * 2], [X(-38), 20 + s * 3], 14).concat(bend([X(-38), 20 + s * 3], [X(-38), 7 + s * 2], [X(-27), 8 + s * 3], 6)), 15, 2, back ? 0.85 : 1))
    before(p, q => stream(q, bend([X(12), 22 + d], [X(30), 26 - s * 2], [X(36), 8 - s * 2], 14).concat(bend([X(36), 8 - s * 2], [X(38), 3 - s], [X(42), 5 - s * 2], 4)), 14, 1.6, back ? 1 : 0.85))
    // Wisps that come loose where it turns fastest.
    for (const [a0, r, w] of [[-1.9, 32, 6], [-0.9, 30, 5], [0.3, 31, 5], [2.7, 31, 5]]) before(p, q => { const a = a0 + step * 0.06, g = (k: number, v: number): Pt => [cx + e * Math.cos(a + k) * v, cy + Math.sin(a + k) * v]; stream(q, bend(g(0, 19), g(0.35, 27), g(0.85, r - 3), 10), w, 1) })
    const whirl = (x: number, y: number) => { const a = Math.atan2(y + 0.5 - cy, x + 0.5 - cx), r = Math.hypot(x + 0.5 - cx, y + 0.5 - cy); return [a, r, (((a * e) / (Math.PI * 2)) * 3 + r * 0.16 - step * 0.25 + 9) % 1] }
    before(p, q => { q.ellipse(cx, cy, 23, 23, (x, y) => { const [a, r, k] = whirl(x, y); return r > 21.4 + Math.sin(a * 7 + step * 1.57) * 1.4 ? null : wet(k, y < cy - 8 ? 1.15 : y > cy + 9 ? 0.78 : 1) }) })
    if (back) { p.ellipse(cx, cy, 5, 5, (x, y) => (whirl(x, y)[2] < 0.45 ? sky : blue)); return }
    before(p, q => q.ellipse(cx + 1, cy, 14, 15, (x, y) => { const r = Math.hypot(x + 0.5 - cx - 1, (y + 0.5 - cy) * 0.94); return r > 12.6 ? dark : r > 10 ? hex('#1c3f8c') : (Math.atan2(y - cy, x - cx) * 3 + r * 0.7 + step + 20) % 3 < 0.5 ? hex('#1c3f8c') : r > 6 ? blue : hex('#4f8cf0') }))
    for (const [x, y, v] of [[-9, -14, 8], [-3, -16, 6], [6, -15, 9], [-7, 14, -7], [3, 16, -10], [10, 12, -7]]) p.poly([[cx + x - 1.6, cy + y], [cx + x + 1.6, cy + y], [cx + x * 0.85, cy + y + v]], dark)
  }, spark(p, view, step) {
    const d = sink(step), cy = 31 + d, e = view === 'back' ? -1 : 1
    if (view === 'front') { thread(p, [[34, cy - 1], [39, cy - 3], [44, cy], [49, cy - 2], [54, cy + 1], [59, cy - 1]], step); thread(p, [[43, cy - 11], [45, cy - 6], [44, cy]], step + 1); thread(p, [[49, cy - 1], [53, cy + 5], [62, cy + 8], [72, cy + 7], [84, cy + 11]], step) }
    else if (view === 'side') { thread(p, [[58, cy + 2], [63, cy - 3], [69, cy + 1], [77, cy - 1], [87, cy + 3]], step); thread(p, [[63, cy - 12], [65, cy - 7], [63, cy - 2], [66, cy + 6], [64, cy + 11]], step + 1) }
    else thread(p, [[46, cy], [38, cy + 5], [29, cy + 4], [20, cy + 9]], step)
    // What it has torn up goes round with it.
    for (const [r, a0, w] of [[31, 0.4, 2], [35, 1.9, 1], [29, 3.3, 2], [37, 4.1, 1], [33, 5.4, 2]]) { const a = a0 + e * step * 0.35, x = 46 + Math.cos(a) * r, y = cy + Math.sin(a) * r * 0.72; if (!p.solid(x, y) && y > 1) p.rect(x, y, w + 1, 1, hex('#39433a')) }
  } },
} satisfies Record<string, Beast>
