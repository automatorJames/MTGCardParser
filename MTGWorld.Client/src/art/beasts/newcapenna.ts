import { type Fill, hex, lit, Pixels, type RGB } from '../pixels.ts'
import { type Beast, EMBER, FLAME, GOLD, INK, legs, sink, WHITE } from './tools.ts'

type Pt = [number, number]

/** A straight piece as thick one way as another, which may taper. */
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
/** A horn, tail or strap along a curve, from one thickness to another. */
const rope = (p: Pixels, at: Pt[], wide: number, end: number, f: RGB | ((t: number) => RGB)) => { const c = curve(at); c.forEach(([x, y], i) => { const t = i / (c.length - 1), r = Math.max(0.6, (wide + (end - wide) * t) / 2); p.ellipse(x, y, r, r, typeof f === 'function' ? f(t) : f) }) }
/** Three tones across something round, lit from above and the left. */
const round = (f: RGB, cx: number, cy: number, rx: number, ry: number): Fill => { const hi = lit(f, 1.25), lo = lit(f, 0.7); return (x, y) => { const t = ((x - cx) / rx) * 0.55 + ((y - cy) / ry) * 0.8; return t < -0.42 ? hi : t > 0.42 ? lo : f } }
const lump = (p: Pixels, cx: number, cy: number, rx: number, ry: number, f: RGB) => p.ellipse(cx, cy, rx, ry, round(f, cx, cy, rx, ry))

/** One row of feathers hung from an arm: they turn from one heading to another along it, and `f` colors each by how far down it is. */
const row = (q: Pixels, arm: Pt[], n: number, from: number, to: number, long: (k: number) => number, wide: number, f: (t: number, i: number) => RGB) => {
  const c = curve(arm)
  for (let i = 0; i < n; i++) {
    const k = i / (n - 1), [x, y] = c[Math.round((1 - k) * (c.length - 1))], a = from + (to - from) * k, l = long(k), u = Math.cos(a), v = Math.sin(a), at = (t: number, o: number): Pt => [x + u * l * t - v * o, y + v * l * t + u * o]
    q.poly([at(0, -wide / 2), at(0.7, -wide / 2), at(1, 0), at(0.75, wide / 2), at(0, wide / 2)], (a1, b1) => {
      const t = ((a1 - x) * u + (b1 - y) * v) / l, o = (a1 - x) * -v + (b1 - y) * u
      return lit(f(t, i), (v >= 0 ? o * Math.sign(u || 1) : -o) > wide * 0.2 ? 0.72 : 1)
    })
  }
}
/** A wing of skin: an arm, long fingers from its wrist, and a sheet between them that is redder toward the middle. */
const sail = (q: Pixels, arm: Pt[], tips: Pt[], k: number) => {
  const wrist = arm[arm.length - 1], root = arm[0], rim: Pt[] = [...arm], bone = hex('#6a4c5c'), dark = hex('#42202e'), red = hex('#7c2230'), hot = hex('#a83238')
  tips.forEach((t, i) => { rim.push(t); const n = tips[i + 1]; if (n) rim.push([(t[0] + n[0]) / 2 * 0.8 + wrist[0] * 0.2, (t[1] + n[1]) / 2 * 0.8 + wrist[1] * 0.2]) })
  const mx = (root[0] * 2 + wrist[0]) / 3, my = (root[1] * 2 + wrist[1]) / 3 + 10
  q.poly(rim, (x, y) => { const d = Math.hypot(x - mx, (y - my) * 0.9) + Math.sin(x * 0.7 + y * 0.4) * 1.6; return lit(d < 11 ? hot : d < 23 ? red : dark, k) })
  for (const t of tips) bar(q, wrist, t, 2.2, lit(bone, k * 0.9), 1)
  rope(q, arm, 5, 3.4, t => lit(bone, k * (t > 0.5 ? 1.15 : 1)))
  q.poly([[wrist[0] - 2, wrist[1]], [wrist[0] + Math.sign(wrist[0] - root[0]) * 2, wrist[1] - 6], [wrist[0] + 2, wrist[1]]], lit(hex('#c8c0d0'), k))
}

export const NEWCAPENNA = {
  /** A sphinx of dark bronze with the horns of a demon and a little crown between them, a great pale wing behind, blue eyes, and one arm stretched out, with slivers of blue glass wheeling about the hand. */
  raffine: { w: 112, h: 80, body: 44, glow: 0.05, paint(p, view, step) {
    const s = legs(step), d = sink(step), foot = 77, side = view === 'side', back = view === 'back', w = [0, 3, 0, -3][step % 4]
    const hide = hex('#5a4526'), dim = hex('#3d2e1c'), shine = hex('#a98745'), gold = hex('#e3c56c'), pale = hex('#cdb987'), grey = hex('#96855a'), tip = hex('#5f5033'), eye = hex('#6fb4ff')
    const leg = (q: Pixels, at: Pt[], f: RGB) => { limb(q, at, 7, f, 4.4); const [x, y] = at[at.length - 1]; if (f === hide) at.forEach(([a, b], i) => { if (i) q.line(at[i - 1][0] - 2, at[i - 1][1], a - 1.5, b - 2, lit(shine, 0.8)) }); q.rect(x - 2.5, y - 1, side ? 8 : 6, 3, f); for (let i = 0; i < 3; i++) q.set(x - (side ? -1 : 2) + i * 2, y + 1, gold) }
    const wing = (q: Pixels, arm: Pt[], from: number, to: number, far: number) => {
      row(q, arm, 11, from, to, k => 30 - k * 11, 5.2, t => lit(t > 0.84 ? tip : t > 0.5 ? grey : pale, far))
      row(q, arm, 8, from, to, k => 17 - k * 5, 5, t => lit(t > 0.75 ? grey : hex('#e2d3a4'), far)); rope(q, arm, 5.5, 4, t => lit(t > 0.55 ? gold : shine, far))
    }
    const tuft = (q: Pixels, x: number, y: number, a: number) => { for (const o of [-0.5, 0.5, 0]) bar(q, [x, y], [x + Math.cos(a + o) * 9, y + Math.sin(a + o) * 9], 4, o ? dim : shine, 0.8) }
    const horns = (q: Pixels, x: number, y: number, u: number, k: number) => { rope(q, [[x + u * 3, y - 3], [x + u * 9, y - 7], [x + u * 11, y - 13], [x + u * 9, y - 18]], 4, 1, t => lit(t > 0.6 ? shine : hide, k)); rope(q, [[x + u * 2, y - 4], [x + u * 5, y - 8], [x + u * 5.5, y - 13]], 2.6, 1, lit(hide, k)) }
    const crown = (q: Pixels, x: number, y: number) => { q.rect(x - 4, y - 7, 8, 3, gold); q.poly([[x - 3, y - 7], [x, y - 13], [x + 3, y - 7]], gold); q.rect(x - 0.5, y - 10, 1, 2, eye) }
    if (side) {
      const y = 50 + d, hx = 68, hy = 25 + d
      before(p, q => rope(q, [[30, y - 2], [16, y], [8, y + 12], [18, y + 21], [34, y + 20], [46, y + 15 + s]], 2.6, 2, hide)); before(p, q => tuft(q, 45, y + 15 + s, -0.2))
      before(p, q => leg(q, [[34, y + 2], [32 - s * 3, y + 13], [30 - s * 4, foot - 2 - (s < 0 ? 2 : 0)]], dim)); before(p, q => leg(q, [[62, y], [65 + s * 3, y + 12], [64 + s * 4, foot - 2 - (s > 0 ? 2 : 0)]], dim))
      before(p, q => wing(q, [[62, y - 16], [54, y - 32 - w * 0.5], [45, y - 41 - w]], Math.PI * 1, Math.PI * 0.8, 0.68))
      before(p, q => { lump(q, 36, y, 10, 9, hide); lump(q, 48, y - 1, 17, 7.5, hide); q.poly([[52, y + 6], [54, y - 12], [60, y - 20], [69, y - 18], [70, y - 6], [67, y + 6]], round(hide, 61, y - 6, 9, 14)) })
      // The breastplate, and the light on it.
      p.poly([[64, y - 17], [70, y - 15], [71, y - 7], [67, y - 2], [64, y - 8]], shine); p.rect(68, y - 14, 2, 4, gold)
      before(p, q => leg(q, [[32, y + 2], [37 + s * 3, y + 12], [31 + s * 4, y + 19], [31 + s * 5, foot - 2 - (s > 0 ? 2 : 0)]], hide)); before(p, q => leg(q, [[60, y + 1], [63 - s * 3, y + 13], [61 - s * 5, foot - 2 - (s < 0 ? 2 : 0)]], hide))
      before(p, q => wing(q, [[57, y - 14], [46, y - 30 - w * 0.5], [34, y - 38 - w]], Math.PI * 0.98, Math.PI * 0.72, 1))
      before(p, q => horns(q, hx + 2, hy - 1, 0.75, 0.75)); before(p, q => { q.rect(hx - 4, hy + 4, 7, 8, hide); lump(q, hx, hy, 6.5, 7, hide); q.poly([[hx + 4, hy - 2], [hx + 9, hy + 3], [hx + 7, hy + 7], [hx, hy + 7]], hide) }); before(p, q => crown(q, hx, hy)); before(p, q => horns(q, hx - 1, hy - 1, -0.9, 1))
      p.poly([[hx - 3, hy], [hx - 12, hy - 3], [hx - 3, hy + 4]], shine); p.rect(hx + 3, hy, 3, 2, eye); p.rect(hx + 2, hy - 2, 5, 1, INK); p.rect(hx + 4, hy + 5, 4, 1, INK); p.line(hx + 1, hy + 3, hx + 3, hy + 6, shine)
      const g = hy + 12 + s
      before(p, q => { limb(q, [[62, y - 13], [73, g + 1], [84, g - 1]], 6, hide, 4); bar(q, [73, g + 1], [84, g - 1], 6, shine); q.rect(74, g - 2, 1, 6, gold); q.rect(82, g - 3, 2, 5, gold); q.rect(85, g - 3, 4, 4, hide); q.rect(88, g - 3, 5, 1.5, hide); q.rect(87, g, 3, 1, dim) })
      return
    }
    const cx = 56, e = back ? -1 : 1, X = (u: number) => cx + e * u, y = 52 + d, hy = 28 + d
    const wings = () => { for (const u of [-1, 1]) before(p, q => wing(q, [[cx + u * 8, y - 11], [cx + u * 16, y - 29 - w * 0.5], [cx + u * 27, y - 39 - w]], u > 0 ? 0.3 : Math.PI - 0.3, u > 0 ? 1.25 : Math.PI - 1.25, u < 0 ? 1 : 0.85)) }
    const tail = () => { before(p, q => rope(q, [[X(3), y + 4], [X(-12), y + 6], [X(-26), y + 14], [X(-30), y + 4 + s]], 2.8, 2, hide)); before(p, q => tuft(q, X(-30), y + 5 + s, -Math.PI / 2)) }
    if (!back) { wings(); tail() }
    for (const u of [-1, 1]) before(p, q => leg(q, [[cx + u * 9, y + 6], [cx + u * 13, foot - 8], [cx + u * 12, foot - 3 - (u * s > 0 ? 2 : 0)]], back ? hide : dim))
    before(p, q => { lump(q, cx, y + 4, 12, 11, hide) })
    if (!back) for (const u of [-1, 1]) before(p, q => leg(q, [[cx + u * 5, y + 4], [cx + u * 5.5, y + 14], [cx + u * 5, foot - 1 - (u * s < 0 ? 3 : 0)]], hide))
    before(p, q => q.poly([[cx - 11, y - 13], [cx + 11, y - 13], [cx + 8, y + 1], [cx, y + 7], [cx - 8, y + 1]], round(hide, cx, y - 5, 11, 11)))
    if (!back) { p.poly([[cx - 8, y - 12], [cx + 8, y - 12], [cx + 6, y - 3], [cx, y + 3], [cx - 6, y - 3]], (x, v) => (x < cx - 3 && v < y - 7 ? gold : x > cx + 3 ? hide : shine)); p.rect(cx - 0.5, y - 11, 1, 12, dim); p.rect(cx - 5, y - 4, 10, 1, dim) }
    // One hand on the hip; the other says where.
    const g = y - 11 + s
    before(p, q => { limb(q, [[X(-10), y - 10], [X(-16), y - 3 - s], [X(-9), y + 2 - s]], 5, hide, 4); bar(q, [X(-16), y - 3 - s], [X(-10), y + 1 - s], 5, shine) })
    before(p, q => { limb(q, [[X(10), y - 11], [X(19), g], [X(30), g - 2]], 5.5, hide, 4); bar(q, [X(19), g], [X(29), g - 2], 6, shine); q.rect(X(20), g - 3, 1, 6, gold); q.rect(X(28), g - 5, 1, 6, gold); q.rect(X(32) - 2, g - 4, 4, 4, hide); q.line(X(33), g - 4, X(37), g - 5, hide, 1); q.line(X(33), g - 1, X(36), g - 1, hide, 1) })
    for (const u of [-1, 1]) before(p, q => horns(q, cx, hy, u, u < 0 ? 1.1 : 0.9))
    before(p, q => { for (const u of [-1, 1]) q.poly([[cx + u * 4, hy - 1], [cx + u * 13, hy - 4], [cx + u * 5, hy + 4]], u < 0 ? shine : hide); q.rect(cx - 3, hy + 4, 6, 7, dim); lump(q, cx, hy, 7, 7, hide); q.poly([[cx - 6, hy + 2], [cx + 6, hy + 2], [cx + 2, hy + 9], [cx - 2, hy + 9]], hide) }); before(p, q => crown(q, cx, hy))
    if (back) { for (let i = 0; i < 4; i++) p.rect(cx - 1, y - 10 + i * 4, 2, 2, shine); wings(); tail(); return }
    for (const u of [-1, 1]) { p.rect(cx + u * 3.5 - 1.5, hy, 3, 2, eye); p.line(cx + u * 1.5 - 0.5, hy - 1, cx + u * 5.5 - 0.5, hy - 2, INK) }
    p.rect(cx - 1, hy + 2, 2, 2, shine); p.rect(cx - 2, hy + 6, 4, 1, INK); p.set(cx + 2, hy + 5, INK); p.line(cx - 5, hy + 3, cx - 4, hy + 5, shine)
  }, spark(p, view, step) {
    const side = view === 'side', cx = side ? 91 : view === 'back' ? 20 : 92, cy = (side ? 38 : 41) + sink(step), blue = hex('#4f74f0'), ice = hex('#a9c6ff')
    for (let i = 0; i < 6; i++) {
      const a = (i / 6) * 6.28 + step * 0.26; if (Math.cos(a) * (view === 'back' ? -1 : 1) < -0.6) continue
      const x = cx + Math.cos(a) * 12, y = cy + Math.sin(a) * 19, r = i % 2 ? 3 : 4.5, u = -Math.sin(a), v = Math.cos(a)
      p.poly([[x + u * r * 1.5, y + v * r * 1.5], [x + v * r * 0.6, y - u * r * 0.6], [x - u * r, y - v * r], [x - v * r * 0.6, y + u * r * 0.6]], (m, n) => ((m - x) * v - (n - y) * u > 0 ? ice : blue))
    }
  } },

  /** A black dragon in a helm with a sunburst of spikes, eyes and throat full of fire, half in silver plate, hanging on wide wings that are red where the furnace shines through. */
  ziatora: { w: 124, h: 92, body: 46, flies: true, glow: 0.05, paint(p, view, step) {
    const w = [0, 5, 0, -5][step % 4], b = [0, 1, 2, 1][step % 4], s = legs(step), back = view === 'back', hide = hex('#4b3a48'), light = hex('#7d6878'), dim = hex('#2f2430'), silver = hex('#c3bfd2'), iron = hex('#8580a0'), claw = hex('#d9cfd6')
    const burst = (q: Pixels, x: number, y: number, from: number, to: number, n: number, r: number) => { for (let i = 0; i < n; i++) { const a = from + ((to - from) * i) / (n - 1); bar(q, [x + Math.cos(a) * 5, y + Math.sin(a) * 5], [x + Math.cos(a) * r, y + Math.sin(a) * r], 3.4, i % 2 ? light : hide, 0.8) } }
    const hand = (q: Pixels, x: number, y: number, u: number) => { q.ellipse(x, y, 2.6, 2.6, hide); for (const o of [-2.5, 0, 2.5]) q.line(x + o * 0.6, y + 1, x + o + u, y + 5, claw) }
    const scales = (x: number, y: number): RGB => ((x + (Math.floor(y / 3) % 2) * 2) % 4 === 0 || y % 3 === 0 ? dim : hide)
    if (view === 'side') {
      const y = 36 + b, hx = 84, hy = 24 + b
      before(p, q => sail(q, [[68, y - 2], [72, 17 - w * 0.4], [82, 11 - w * 0.4]], [[112, 9 - w * 0.5], [108, 22 - w], [96, 32 - w], [78, 36]], 0.66))
      before(p, q => limb(q, [[52, y + 20], [58, y + 30 - s], [52, y + 36 - s]], 6, dim, 4)); before(p, q => limb(q, [[72, y + 4], [80, y + 14 + s], [88, y + 15 + s]], 5, dim, 4)); before(p, q => hand(q, 89, y + 15 + s, 2))
      before(p, q => { rope(q, [[52, y + 18], [42, y + 32], [28, y + 44], [14, y + 41 + w * 0.6], [7, y + 30 + w]], 11, 1.5, t => (Math.floor(t * 22) % 3 === 0 ? dim : hide)) })
      before(p, q => { rope(q, [[48, y + 24], [58, y + 12], [70, y + 2], [78, y - 8]], 15, 9, hide); for (let i = 0; i < 6; i++) q.line(52 + i * 4, y + 22 - i * 4.2, 55 + i * 4, y + 24 - i * 4.2, light) })
      before(p, q => { limb(q, [[49, y + 21], [57, y + 34 + s], [49, y + 44 + s]], 8, hide, 4.5); hand(q, 49, y + 45 + s, 1) })
      before(p, q => burst(q, hx - 2, hy - 2, Math.PI * 0.82, Math.PI * 1.72, 7, 18))
      before(p, q => { q.poly([[hx - 7, hy + 6], [hx - 6, hy - 6], [hx + 2, hy - 8], [hx + 8, hy - 3], [hx + 15, hy + 2], [hx + 14, hy + 5], [hx + 3, hy + 6]], silver); q.poly([[hx - 7, hy + 6], [hx - 6, hy - 1], [hx + 3, hy + 2], [hx + 14, hy + 4], [hx + 12, hy + 6], [hx, hy + 8]], hide); q.poly([[hx - 4, hy + 7], [hx + 4, hy + 8], [hx + 11, hy + 12], [hx + 3, hy + 14], [hx - 5, hy + 11]], hide) })
      p.poly([[hx + 1, hy + 6], [hx + 13, hy + 5], [hx + 10, hy + 11], [hx + 3, hy + 9]], EMBER); p.poly([[hx + 3, hy + 7], [hx + 12, hy + 6], [hx + 8, hy + 9]], FLAME); for (const u of [5, 8, 11]) p.rect(hx + u, hy + 5, 1, 2, claw)
      p.rect(hx + 3, hy - 1, 3, 2, EMBER); p.set(hx + 4, hy - 1, FLAME); p.line(hx - 3, hy - 5, hx + 6, hy - 2, iron)
      before(p, q => { limb(q, [[67, y + 3], [68, y + 16 - s], [78, y + 21 - s]], 6.5, hide, 4.5); hand(q, 79, y + 21 - s, 2); bar(q, [69, y + 15 - s], [77, y + 20 - s], 7, silver); q.ellipse(67, y + 2, 7, 5.5, round(silver, 67, y + 2, 7, 5.5)); q.rect(61, y + 5, 12, 1, iron); q.rect(62, y + 8, 10, 1, iron) })
      before(p, q => sail(q, [[62, y], [50, 17 - w * 0.5], [36, 8 - w * 0.6]], [[4, 14 - w * 0.4], [6, 29 - w], [17, 42 - w], [36, 47 - w * 0.5], [55, 46]], 1))
      return
    }
    const cx = 62, e = back ? -1 : 1, X = (u: number) => cx + e * u, y = 38 + b, hy = 25 + b
    const wings = () => { for (const u of [-1, 1]) before(p, q => sail(q, [[cx + u * 8, y + 1], [cx + u * 19, 20 - w * 0.5], [cx + u * 32, 10 - w * 0.7]], [[cx + u * 57, 17 - w * 0.3], [cx + u * 58, 33 - w], [cx + u * 47, 48 - w], [cx + u * 30, 54 - w * 0.6], [cx + u * 11, 51]], u * e < 0 ? 1 : 0.84)) }
    const tail = () => before(p, q => rope(q, [[cx, y + 24], [X(4), y + 36], [X(14), y + 46], [X(30), y + 46 + s], [X(38), y + 36 - w * 0.5]], 11, 1.5, t => (Math.floor(t * 24) % 3 === 0 ? dim : hide)))
    if (!back) { wings(); tail() }
    for (const u of [-1, 1]) before(p, q => { const k = s * u; limb(q, [[cx + u * 6, y + 22], [cx + u * 12, y + 32 + k], [cx + u * 8, y + 41 + k]], 8, hide, 4.5); hand(q, cx + u * 8, y + 42 + k, 0) })
    before(p, q => q.poly([[cx - 12, y], [cx - 4, y - 5], [cx + 4, y - 5], [cx + 12, y], [cx + 9, y + 15], [cx + 8, y + 27], [cx - 8, y + 27], [cx - 9, y + 15]], (x, v) => (back ? scales(x, v) : x < cx - 5 ? light : x > cx + 5 ? dim : hide)))
    if (!back) for (let i = 0; i < 6; i++) p.line(cx - 5, y + 6 + i * 3.4, cx + 5, y + 6 + i * 3.4, i % 2 ? light : dim)
    for (const u of [-1, 1]) before(p, q => {
      const k = s * u, plate = u < 0; limb(q, [[X(u * 12), y + 3], [X(u * 18), y + 13 - k], [X(u * 16), y + 23 - k]], 6.5, hide, 4); hand(q, X(u * 16), y + 24 - k, 0)
      if (plate) { bar(q, [X(-18), y + 13 - k], [X(-16), y + 21 - k], 7, silver); q.ellipse(X(-12), y + 1, 8, 6, round(silver, X(-12), y + 1, 8, 6)); q.rect(X(-12) - 7, y + 3, 14, 1, iron); if (!back) q.poly([[X(-5), y - 3], [X(5), y + 1], [X(3), y + 6], [X(-7), y + 8]], iron) } else { q.ellipse(X(12), y + 2, 5.5, 5, round(hide, X(12), y + 2, 5.5, 5)); q.poly([[X(12), y], [X(19), y - 6], [X(16), y + 3]], light) }
    })
    if (back) { wings(); tail(); for (let i = 0; i < 6; i++) before(p, q => q.poly([[cx - 2, y + 2 + i * 4], [cx, y - 3 + i * 4], [cx + 2, y + 2 + i * 4]], light)) }
    before(p, q => burst(q, cx, hy - 2, Math.PI * 0.95, Math.PI * 2.05, 10, 20))
    before(p, q => { q.ellipse(cx, hy, 8.5, 8.5, back ? (x, v) => (v > hy + 1 ? scales(x, v) : x < cx ? silver : iron) : hide); if (!back) q.poly([[cx - 7, hy + 3], [cx + 7, hy + 3], [cx + 4, hy + 13], [cx - 4, hy + 13]], hide) })
    if (back) { p.rect(cx - 0.5, hy - 8, 1, 9, hex('#efecf8')); return }
    // The helm comes down between the eyes; the jaw has dropped.
    p.poly([[cx - 8, hy - 3], [cx - 4, hy - 9], [cx + 4, hy - 9], [cx + 8, hy - 3], [cx + 3, hy - 1], [cx, hy + 5], [cx - 3, hy - 1]], (x) => (x < cx ? silver : iron)); p.rect(cx - 0.5, hy - 8, 1, 11, hex('#efecf8'))
    for (const u of [-1, 1]) { p.rect(cx + u * 5 - 1.5, hy, 3, 2, EMBER); p.set(cx + u * 4.5 - 0.5, hy, FLAME) }
    p.poly([[cx - 5, hy + 5], [cx + 5, hy + 5], [cx + 3, hy + 12], [cx - 3, hy + 12]], EMBER); p.rect(cx - 2, hy + 7, 4, 4, FLAME); for (const u of [-4, -1, 3]) p.rect(cx + u, hy + 5, 1, 2, claw)
  }, spark(p, view, step) {
    if (view === 'back') return
    const b = [0, 1, 2, 1][step % 4], side = view === 'side'
    for (let i = 0; i < 5; i++) { const k = (i * 0.37 + step * 0.25) % 1; if (side) p.rect(98 + k * 15, 32 + b + Math.sin(i * 2.3 + step) * 3 - k * 3, k < 0.5 ? 2 : 1, k < 0.5 ? 2 : 1, k < 0.4 ? FLAME : EMBER); else p.rect(61 + Math.sin(i * 2.1 + step) * 5, 37 + b - k * 2 + i, 1, 1, i % 2 ? FLAME : EMBER) }
  } },

  /** An enormous cat of a host, chin up and arms flung wide: blue brocade, a red scarf down to the knees, a sash with a gold buckle, a collar of rubies, little white horns, and a cane with a golden fan. */
  jetmir: { w: 86, h: 66, body: 36, paint(p, view, step) {
    const s = legs(step), d = sink(step), foot = 63, side = view === 'side', back = view === 'back', e = back ? -1 : 1, cx = side ? 38 : 43, X = (u: number) => cx + e * u
    const fur = hex('#9a5240'), muzzle = hex('#d09a78'), blue = hex('#3e50b4'), deep = hex('#2a2f70'), trim = hex('#7f95e6'), red = hex('#b62a44'), wine = hex('#7c1a34'), dark = hex('#2b2744'), ivory = hex('#f3ecdf')
    const cloth = (x0: number, x1: number): Fill => (x, y) => { const k = (x - x0) / (x1 - x0), c = k < 0.22 ? lit(blue, 1.15) : k > 0.74 ? deep : blue; return (x + y) % 6 === 0 && (x - y + 600) % 6 === 0 ? trim : c }
    const boot = (q: Pixels, x: number, up: number) => { q.poly([[x - 5, 47], [x + 5, 47], [x + 5, foot - 6 - up], [x - 5, foot - 6 - up]], (a) => (a > x + 2 ? hex('#1d1a31') : dark)); q.rect(x - 4, foot - 7 - up, side ? 9 : 8, 7, red); q.rect(x - 4, foot - 7 - up, 8, 1, GOLD); if (side) { q.rect(x + 4, foot - 3 - up, 4, 3, red); q.rect(x + 7, foot - 5 - up, 1, 2, GOLD) } q.rect(x - 4, foot - up, side ? 11 : 8, 1, wine) }
    const cane = (q: Pixels, x0: number, y0: number, x1: number, y1: number) => { bar(q, [x0, y0], [x1, y1], 2, hex('#b9b4cc')); q.rect(x1 - 1, y1 - 1, 2, 3, GOLD); for (let i = 0; i < 5; i++) { const a = -Math.PI / 2 + (i - 2) * 0.42; bar(q, [x0, y0 - 1], [x0 + Math.cos(a) * 11, y0 - 1 + Math.sin(a) * 11], 2, i % 2 ? GOLD : hex('#ffe08a'), 4) } q.ellipse(x0, y0 + 1, 3.5, 3, ivory); q.set(x0 - 2, y0 + 1, INK); q.set(x0 + 1, y0 + 1, INK) }
    const scarf = (q: Pixels, at: Pt[]) => { rope(q, at, 5.5, 7, t => (t > 0.97 || (t > 0.45 && t < 0.5) ? wine : red)); const [x, y] = at[at.length - 1]; for (let i = -3; i < 4; i += 2) q.rect(x + i, y + 2, 1, 5, i % 4 === 1 ? wine : red) }
    const paw = (q: Pixels, x: number, y: number) => { lump(q, x, y, 3.4, 3.2, fur) }
    if (side) {
      const hx = cx + 4, hy = 17 + d
      before(p, q => boot(q, cx - 2 - s * 5, s > 0 ? 2 : 0)); before(p, q => boot(q, cx + 3 + s * 5, s < 0 ? 2 : 0))
      // The arm on the far side holds the cane out before him.
      before(p, q => { q.poly([[cx + 4, 27 + d], [cx + 17, 27 + d - s], [cx + 18, 38 + d - s], [cx + 5, 36 + d]], deep); q.rect(cx + 16, 27 + d - s, 2, 11, GOLD) })
      before(p, q => cane(q, cx + 24, 17 + d - s, cx + 21 - s, foot - 2)); before(p, q => paw(q, cx + 21, 32 + d - s))
      before(p, q => { q.poly([[cx - 9, 27 + d], [cx + 7, 25 + d], [cx + 14, 34 + d], [cx + 14, 43 + d], [cx + 11, 51 + d], [cx - 11, 51 + d], [cx - 11, 38 + d]], cloth(cx - 12, cx + 15)); q.rect(cx - 11, 50 + d, 23, 1, trim) })
      p.poly([[cx - 11, 38 + d], [cx + 14, 38 + d], [cx + 14, 42 + d], [cx - 11, 42 + d]], red); before(p, q => { q.rect(cx + 9, 36 + d, 5, 8, GOLD); q.rect(cx + 11, 38 + d, 2, 3, wine) })
      before(p, q => scarf(q, [[cx + 6, 27 + d], [cx + 8, 36 + d], [cx + 6 - s, 51 + d]])); before(p, q => scarf(q, [[cx - 5, 26 + d], [cx - 11, 36 + d], [cx - 12 - s, 49 + d]]))
      before(p, q => { q.ellipse(cx + 3, 27 + d, 9, 4, GOLD) }); for (const u of [3, 6, 9]) p.rect(cx + u, 27 + d, 2, 2, red)
      before(p, q => { q.poly([[cx - 6, 28 + d], [cx + 2, 28 + d], [cx - 2 - s * 2, 41 + d], [cx - 16 - s * 2, 38 + d]], cloth(cx - 15, cx + 2)); q.line(cx - 15 - s * 2, 38 + d, cx - 3 - s * 2, 41 + d, GOLD, 2) }); before(p, q => paw(q, cx - 11 - s * 2, 42 + d))
      before(p, q => rope(q, [[hx + 1, hy - 7], [hx + 4, hy - 11], [hx + 2, hy - 15]], 3.4, 1, lit(ivory, 0.8)))
      before(p, q => { lump(q, hx, hy, 9, 8.5, fur); q.poly([[hx + 5, hy - 1], [hx + 10, hy - 2], [hx + 12, hy + 1], [hx + 11, hy + 6], [hx + 7, hy + 8], [hx + 2, hy + 6]], muzzle); q.ellipse(hx - 4, hy + 4, 5, 5, lit(fur, 0.75)) })
      p.rect(hx + 9, hy - 2, 3, 2, wine); p.line(hx + 6, hy + 3, hx + 11, hy + 4, INK); p.set(hx + 5, hy + 2, INK); p.rect(hx + 9, hy + 4, 1, 2, WHITE); p.rect(hx + 4, hy - 3, 3, 2, FLAME); p.rect(hx + 5, hy - 3, 1, 2, INK); p.rect(hx + 3, hy - 4, 5, 1, lit(fur, 0.5)); p.line(hx + 5, hy + 1, hx - 3, hy, ivory); p.line(hx + 5, hy + 2, hx - 2, hy + 4, ivory)
      before(p, q => { q.ellipse(hx - 4, hy - 8, 4, 3.4, INK); q.rect(hx - 6, hy - 9, 2, 1, hex('#4a4a6a')) }); before(p, q => q.poly([[hx - 7, hy - 2], [hx - 8, hy - 9], [hx - 1, hy - 5]], fur)); before(p, q => rope(q, [[hx - 1, hy - 6], [hx + 1, hy - 11], [hx - 2, hy - 15]], 3.8, 1, ivory))
      return
    }
    const hy = 17 + d
    for (const u of [-1, 1]) before(p, q => boot(q, cx + u * 7, u * s > 0 ? 3 : 0))
    if (back) before(p, q => cane(q, X(32), 17 + d - s, X(28), foot - 2))
    for (const u of [-1, 1]) before(p, q => { const k = u * s; q.poly([[X(u * 8), 26 + d], [X(u * 24), 24 + d - k], [X(u * 26), 37 + d - k], [X(u * 10), 37 + d]], cloth(Math.min(X(u * 8), X(u * 26)), Math.max(X(u * 8), X(u * 26)))); bar(q, [X(u * 24), 24 + d - k], [X(u * 26), 37 + d - k], 2, GOLD) })
    before(p, q => { q.poly([[cx - 11, 26 + d], [cx + 11, 26 + d], [cx + 16, 38 + d], [cx + 15, 51 + d], [cx - 15, 51 + d], [cx - 16, 38 + d]], cloth(cx - 16, cx + 16)); q.rect(cx - 15, 50 + d, 30, 1, trim); if (!back) q.poly([[cx, 43 + d], [cx + 5, 52 + d], [cx - 5, 52 + d]], dark) })
    p.rect(cx - 16, 38 + d, 32, 4, red); p.rect(cx - 16, 41 + d, 32, 1, wine)
    if (!back) {
      p.poly([[cx - 6, 27 + d], [cx + 6, 27 + d], [cx, 37 + d]], ivory); p.line(cx - 7, 27 + d, cx, 37 + d, trim); p.line(cx + 6, 27 + d, cx, 37 + d, trim)
      before(p, q => { q.rect(cx - 8, 36 + d, 7, 8, GOLD); q.rect(cx - 6, 38 + d, 3, 4, wine) })
      for (const u of [-1, 1]) before(p, q => scarf(q, [[cx + u * 8, 25 + d], [cx + u * 11, 36 + d], [cx + u * 13 - s, 52 + d + (u > 0 ? 2 : 0)]]))
      before(p, q => q.ellipse(cx, 26 + d, 8.5, 4.5, (x, y) => (y > 28 + d ? lit(GOLD, 0.8) : x < cx - 3 ? hex('#ffe08a') : GOLD))); for (const u of [-5, -1, 3]) p.rect(cx + u, 27 + d - (u === -1 ? 0 : 1), 2, 2, red)
    } else before(p, q => { rope(q, [[cx - 11, 29 + d], [cx, 32 + d], [cx + 11, 29 + d]], 6, 6, red); for (let i = -9; i < 10; i += 4) q.line(cx + i, 29 + d, cx + i + 1, 32 + d, wine) })
    // The left hand greets the house; the right one rules it.
    before(p, q => { const x = X(-29), y = 29 + d + s; paw(q, x, y); for (const u of [-3, 0, 3]) q.rect(x + u - 1, y - 6 + Math.abs(u) * 0.5, 2, 5, fur) })
    if (!back) before(p, q => cane(q, 75, 17 + d - s, 71, foot - 2)); before(p, q => paw(q, X(30), 31 + d - s))
    for (const u of [-1, 1]) before(p, q => q.poly([[cx + u * 5, hy - 5], [cx + u * 12, hy - 7], [cx + u * 9, hy + 2]], u < 0 ? fur : lit(fur, 0.75)))
    for (const u of [-1, 1]) before(p, q => rope(q, [[cx + u * 5, hy - 6], [cx + u * 8.5, hy - 10], [cx + u * 5.5, hy - 14.5]], 4.2, 1, u < 0 ? ivory : lit(ivory, 0.82)))
    before(p, q => { lump(q, cx, hy, 10, 8.5, fur); for (const u of [-1, 1]) q.poly([[cx + u * 8, hy + 1], [cx + u * 12, hy + 6], [cx + u * 5, hy + 8]], u < 0 ? fur : lit(fur, 0.75)) }); before(p, q => { q.ellipse(cx, hy - 9, 3.6, 3, INK); q.rect(cx - 2, hy - 11, 2, 1, hex('#4a4a6a')) })
    if (back) { for (let i = 0; i < 3; i++) p.rect(cx - 6 + i * 5, hy - 2, 1, 5, lit(fur, 0.7)); return }
    p.ellipse(cx - 2.5, hy + 3, 4, 3.5, muzzle); p.ellipse(cx + 2.5, hy + 3, 4, 3.5, muzzle); p.rect(cx - 2, hy - 1, 4, 2, wine); p.rect(cx - 0.5, hy + 1, 1, 2, INK); p.rect(cx - 4, hy + 4, 8, 1, INK); p.set(cx - 5, hy + 3, INK); p.set(cx + 4, hy + 3, INK); p.rect(cx - 3, hy + 5, 1, 2, WHITE); p.rect(cx + 2, hy + 5, 1, 2, WHITE)
    for (const u of [-1, 1]) { p.rect(cx + u * 5 - 1.5, hy - 3, 3, 2, FLAME); p.set(cx + u * 5 - 0.5, hy - 2, INK); p.rect(cx + u * 5 - 2, hy - 4, 4, 1, lit(fur, 0.5)); p.line(cx + u * 7, hy + 3, cx + u * 12, hy + 2, ivory) }
    for (const u of [-3, 0, 3]) p.rect(cx + u - 0.5, hy - 6, 1, 2, lit(fur, 0.65))
  } },

  /** A hawk of a man in violet steel, his crest all silver blades and two black horns bent back over it, blue silk down the front, dark wings that are gold beneath, and small birds who carry his messages. */
  falcoSpara: { w: 120, h: 76, body: 40, paint(p, view, step) {
    const s = legs(step), d = sink(step), foot = 73, side = view === 'side', back = view === 'back', w = [0, 3, 0, -3][step % 4]
    const steel = hex('#77708e'), shine = hex('#c9c6dc'), dim = hex('#4a4560'), silk = hex('#2f4fae'), rust = hex('#b0632c'), dusk = hex('#4c3b46'), brown = hex('#75594f'), amber = hex('#eaa63a'), sun = hex('#ffe08a'), horn = hex('#3a3040')
    const wing = (q: Pixels, arm: Pt[], from: number, to: number, far: number) => {
      row(q, arm, 12, from, to, k => 30 - k * 10, 5.2, t => lit(t > 0.82 ? sun : t > 0.56 ? amber : brown, far)); row(q, arm, 9, from, to, k => 19 - k * 5, 5, t => lit(t > 0.7 ? brown : dusk, far)); rope(q, arm, 6, 4, t => lit(Math.floor(t * 12) % 3 ? dusk : brown, far))
    }
    const leg = (q: Pixels, x: number, up: number) => { q.poly([[x - 4, 52], [x + 4, 52], [x + 3, foot - 6 - up], [x - 3, foot - 6 - up]], (a) => (a < x - 1 ? shine : a > x + 1 ? dim : steel)); q.poly([[x - 4, foot - 13 - up], [x, foot - 17 - up], [x + 4, foot - 13 - up], [x, foot - 10 - up]], shine); q.rect(x - 1.5, foot - 6 - up, 3, 4, amber); for (const u of side ? [-3, 2, 5] : [-4, 0, 4]) q.line(x, foot - 3 - up, x + u, foot - up, amber, 2) }
    const plate = (q: Pixels, x: number, y: number, u: number) => { q.poly([[x - u * 6, y - 1], [x - u * 1, y - 7], [x + u * 7, y - 9], [x + u * 9, y + 1], [x + u * 5, y + 8], [x - u * 3, y + 6]], (a, b) => ((a - x) * 0.5 + (b - y) < -3.5 ? shine : (a - x) * 0.5 + (b - y) > 3 ? dim : steel)); q.line(x - u * 3, y + 5, x + u * 7, y - 7, amber) }
    const arm = (q: Pixels, at: Pt[], k: number) => { limb(q, at, 6, lit(steel, k), 4.5); bar(q, at[1], at[2], 6.5, lit(shine, k)); const [x, y] = at[2]; q.ellipse(x, y + 1, 2.8, 2.8, amber); for (const u of [-2, 0, 2]) q.line(x + u, y + 2, x + u, y + 5, horn) }
    /** The crest: blades of silver laid back over the head. */
    const bird = (q: Pixels, x: number, y: number, u: number, up: number) => { q.ellipse(x, y, 4, 2, dusk); q.poly([[x - u * 3, y - 1], [x - u * 8, y + 1], [x - u * 3, y + 1]], brown); q.rect(x + u * 4 - 0.5, y - 1, 2, 1, amber); q.poly([[x - u * 3, y], [x - u * 5, y - 8 * up], [x + u, y - 5 * up], [x + u * 3, y]], (_x, b) => (Math.abs(b - y) > 4 ? amber : brown)) }
    const beat = step % 2 ? -0.8 : 1
    if (side) {
      const cx = 62, hx = 69, hy = 24 + d
      before(p, q => wing(q, [[cx + 2, 36 + d], [cx + 14, 19 - w * 0.5], [cx + 25, 12 - w]], 0.25, 1.3, 0.72))
      before(p, q => leg(q, cx - 1 - s * 6, s > 0 ? 2 : 0)); before(p, q => arm(q, [[cx + 5, 36 + d], [cx + 11, 45 + d + s], [cx + 18, 46 + d + s]], 0.7))
      before(p, q => { q.poly([[cx - 8, 32 + d], [cx + 6, 30 + d], [cx + 12, 38 + d], [cx + 9, 50 + d], [cx + 8, 58 + d], [cx - 8, 58 + d], [cx - 6, 47 + d]], (x, y) => (x > cx + 5 ? (y % 4 === 0 ? dim : rust) : y % 5 === 0 ? amber : x < cx - 3 ? shine : steel)) })
      before(p, q => leg(q, cx + 2 + s * 6, s < 0 ? 2 : 0))
      before(p, q => { q.poly([[cx + 2, 32 + d], [cx + 7, 32 + d], [cx + 7, 50 + d], [cx + 8 - s * 2, 65 + d], [cx + 1 - s * 2, 63 + d], [cx + 1, 48 + d]], silk); q.line(cx + 2, 33 + d, cx + 1 - s * 2, 62 + d, lit(silk, 1.3)) })
      before(p, q => wing(q, [[cx - 4, 36 + d], [cx - 15, 20 - w * 0.5], [cx - 30, 14 - w]], Math.PI * 0.98, Math.PI * 0.64, 1))
      before(p, q => arm(q, [[cx, 36 + d], [cx - 1 - s, 46 + d], [cx + 7 - s * 2, 50 + d]], 1)); before(p, q => plate(q, cx - 1, 35 + d, -1))
      before(p, q => rope(q, [[hx + 2, hy - 6], [hx - 3, hy - 13], [hx - 11, hy - 15], [hx - 18, hy - 11]], 3.6, 1, lit(horn, 0.8)))
      before(p, q => { for (const [u, v, l] of [[-4, 4, 12], [-4, 1, 15], [-3, -3, 15], [-1, -5, 11]]) q.poly([[hx + u + 3, hy + v - 2], [hx + u - l, hy + v - (v < 0 ? 2 : -3)], [hx + u + 3, hy + v + 3]], v % 2 ? shine : steel) })
      before(p, q => { q.poly([[hx - 5, hy + 10], [hx - 6, hy - 3], [hx - 1, hy - 7], [hx + 5, hy - 5], [hx + 8, hy], [hx + 6, hy + 8], [hx, hy + 12]], (_x, y) => (y < hy - 1 ? shine : y < hy + 5 ? steel : dusk)) })
      before(p, q => q.poly([[hx + 5, hy - 2], [hx + 11, hy], [hx + 14, hy + 4], [hx + 13, hy + 8], [hx + 10, hy + 5], [hx + 5, hy + 5]], (_x, y) => (y < hy + 2 ? shine : horn)))
      p.rect(hx + 2, hy, 3, 2, amber); p.set(hx + 4, hy, INK); p.line(hx - 1, hy - 3, hx + 7, hy - 1, INK)
      before(p, q => rope(q, [[hx, hy - 5], [hx - 5, hy - 11], [hx - 13, hy - 11], [hx - 19, hy - 6]], 4, 1, horn))
      before(p, q => bird(q, 104, 54 + d * 2, 1, beat)); before(p, q => bird(q, 92, 65 - d, 1, -beat))
      return
    }
    const cx = 60, e = back ? -1 : 1, X = (u: number) => cx + e * u, hy = 24 + d
    const wings = () => { for (const u of [-1, 1]) before(p, q => wing(q, [[cx + u * 8, 37 + d], [cx + u * 17, 19 - w * 0.5], [cx + u * 30, 11 - w]], u > 0 ? 0.3 : Math.PI - 0.3, u > 0 ? 1.35 : Math.PI - 1.35, u < 0 ? 1 : 0.9)) }
    if (!back) wings()
    for (const u of [-1, 1]) before(p, q => leg(q, cx + u * 5, u * s > 0 ? 3 : 0))
    before(p, q => q.poly([[cx - 11, 32 + d], [cx + 11, 32 + d], [cx + 8, 48 + d], [cx + 10, 58 + d], [cx, 62 + d], [cx - 10, 58 + d], [cx - 8, 48 + d]], (x, y) => ((y + Math.abs(x - cx)) % 6 === 0 ? dim : back ? (x < cx - 3 ? shine : x > cx + 4 ? dim : steel) : Math.abs(x - cx + 0.5) < 4 && y > 41 + d ? (x < cx ? rust : lit(rust, 0.75)) : x < cx - 4 ? shine : steel)))
    if (!back) for (const u of [-1, 1]) before(p, q => q.poly([[cx + u * 3, 35 + d], [cx + u * 8, 33 + d], [cx + u * 8, 48 + d], [cx + u * 9 - s, 66 + d], [cx + u * 4 - s, 64 + d], [cx + u * 4, 48 + d]], (x) => (x < cx + u * 6 ? lit(silk, u < 0 ? 1.25 : 1) : silk)))
    for (const u of [-1, 1]) before(p, q => arm(q, [[X(u * 12), 37 + d], [X(u * 17), 46 + d - u * s], [X(u * 15), 54 + d - u * s]], 1)); if (back) wings()
    for (const u of [-1, 1]) before(p, q => plate(q, cx + u * 11, 36 + d, u))
    for (const u of [-1, 1]) before(p, q => rope(q, [[cx + u * 4, hy - 5], [cx + u * 10, hy - 11], [cx + u * 11, hy - 17], [cx + u * 7, hy - 21]], 4, 1, t => (t < 0.5 ? horn : lit(horn, 1.25))))
    before(p, q => { for (const [u, v, a, b] of [[4, -3, 13, -11], [5, 1, 15, -2], [4, 6, 13, 9], [1, -4, 6, -14]]) for (const m of [-1, 1]) q.poly([[cx + m * u, hy + v - 3], [cx + m * a, hy + b], [cx + m * u, hy + v + 3]], (a + (m < 0 ? 0 : 1)) % 2 ? shine : steel); q.poly([[cx - 3, hy - 4], [cx, hy - 15], [cx + 3, hy - 4]], shine) })
    before(p, q => q.poly([[cx - 7, hy - 2], [cx - 3, hy - 7], [cx + 3, hy - 7], [cx + 7, hy - 2], [cx + 6, hy + 7], [cx + 2, hy + 12], [cx - 2, hy + 12], [cx - 6, hy + 7]], (x, y) => (back ? ((y - hy + 20) % 4 === Math.abs(x - cx) % 4 ? dim : x < cx ? shine : steel) : y < hy - 2 ? shine : Math.abs(x - cx + 0.5) > 4 || y > hy + 7 ? steel : dusk)))
    if (!back) {
      for (const u of [-1, 1]) { p.rect(cx + u * 4.5 - 1.5, hy, 3, 2, amber); p.set(cx + u * 3.5 - 0.5, hy, INK); p.line(cx + u * 2 - 0.5, hy, cx + u * 7 - 0.5, hy - 2, INK) }
      before(p, q => q.poly([[cx - 3, hy + 1], [cx, hy - 2], [cx + 3, hy + 1], [cx + 4, hy + 5], [cx + 1, hy + 8], [cx, hy + 12], [cx - 1, hy + 8], [cx - 4, hy + 5]], (x, y) => (y < hy + 2 ? shine : y > hy + 7 ? INK : x < cx ? lit(horn, 1.45) : horn)))
    }
    before(p, q => bird(q, X(31), 60 - d, e, beat)); before(p, q => bird(q, X(-28), 66 + d, e, -beat))
  } },

  /** A vampire with a crown of pale horns and a close black beard, white fur to the elbows over black and navy, looking down with love at the long sword laid across his hands. */
  lordXander: { w: 72, h: 66, body: 36, paint(p, view, step) {
    const s = legs(step), d = sink(step), foot = 63, side = view === 'side', back = view === 'back', e = back ? -1 : 1, cx = side ? 28 : 36, X = (u: number) => cx + e * u
    const skin = hex('#e6c8b2'), bone = hex('#f0e2c6'), fur = hex('#f4f1ec'), ash = hex('#c9c4c8'), cape = hex('#a9a3ab'), night = hex('#262a4a'), black = hex('#1f1a2a'), red = hex('#a0222e'), hand = hex('#7c4a44'), steel = hex('#dfe3ec'), iron = hex('#8f95a8'), hairy = hex('#2a2024')
    /** Fur along a way, in tufts. */
    const fluff = (q: Pixels, at: Pt[], r: number) => { const c = curve(at, 6); c.forEach(([x, y], i) => { q.ellipse(x + (i % 2 ? 1 : -1) * 0.8, y, r, r, (a, b) => (a - x + (b - y) > r * 0.6 ? ash : fur)) }) }
    const crown = (q: Pixels, x: number, y: number) => {
      if (side) { q.rect(x - 5, y - 2, 9, 3, hairy); q.poly([[x + 1, y + 1], [x + 4.5, y - 14], [x + 5.5, y + 1]], lit(bone, 0.78)); q.poly([[x - 4, y + 1], [x - 3, y - 15], [x + 1, y + 1]], bone); q.poly([[x - 6, y + 3], [x - 8, y - 4], [x - 2, y + 1]], ash); q.poly([[x + 3, y + 1], [x + 6, y - 5], [x + 6, y + 1]], bone); q.rect(x - 5, y, 11, 2, bone); return }
      q.rect(x - 4, y - 3, 8, 4, hairy)
      for (const u of [-1, 1]) { q.poly([[x + u * 2.5, y + 1], [x + u * 5.5, y - 15], [x + u * 6.5, y + 1]], u < 0 ? bone : lit(bone, 0.82)); q.poly([[x + u * 5, y + 3], [x + u * 9, y - 4], [x + u * 8, y + 4]], u < 0 ? bone : lit(bone, 0.82)) } q.poly([[x - 2, y + 1], [x - 1, y - 5], [x, y + 1]], bone); q.poly([[x, y + 1], [x + 1, y - 5], [x + 2, y + 1]], bone); q.rect(x - 6, y, 12, 2, bone)
    }
    const sword = (q: Pixels, [x0, y0]: Pt, [x1, y1]: Pt) => {
      const n = Math.hypot(x1 - x0, y1 - y0), u = (x1 - x0) / n, v = (y1 - y0) / n, at = (l: number, o: number): Pt => [x0 + u * l - v * o, y0 + v * l + u * o]
      q.poly([at(0, -1.8), at(n - 4, -1.6), at(n, 0), at(n - 4, 1.6), at(0, 1.8)], (x, y) => ((x - x0) * -v + (y - y0) * u > 0 === u > 0 ? iron : steel)); bar(q, at(-1, -4), at(-1, 4), 2, GOLD); bar(q, at(-1, 0), at(-9, 0), 2, hex('#6a4a3a')); bar(q, at(-8, -1), at(-12, -3), 2, steel, 3); bar(q, at(-8, 1), at(-12, 3), 2, steel, 3)
    }
    const grasp = (q: Pixels, [x, y]: Pt) => { q.ellipse(x, y, 3, 2.8, hand); q.rect(x - 2, y - 2, 1, 2, lit(hand, 1.4)); q.rect(x + 1, y - 2, 1, 2, lit(hand, 1.4)) }
    if (side) {
      const hx = cx + 3, hy = 24 + d
      for (const [u, k] of [[-s, 0.6], [s, 1]]) before(p, q => q.rect(cx - 2 + u * 4, foot - 3 - (u > 0 ? 1 : 0), 9, 3, lit(hex('#4a3a40'), k)))
      before(p, q => { q.poly([[cx - 4, 34 + d], [cx + 8, 34 + d], [cx + 9, 46 + d], [cx + 11 + s, foot - 2], [cx - 8 - s, foot - 2]], (x, y) => (x > cx + 7 ? night : (x + Math.floor(y / 9)) % 5 === 0 ? night : black)); q.rect(cx + 1, 47 + d, 8, 1, hex('#b99a62')) })
      before(p, q => { q.poly([[cx - 7, 36 + d], [cx + 3, 36 + d], [cx - 1, foot - 3], [cx - 14 - s * 2, foot - 2], [cx - 11, 46 + d]], (x, y) => ((x * 2 + Math.floor(y / 6)) % 9 < 2 ? lit(cape, 0.75) : cape)); q.rect(cx - 13 - s * 2, foot - 4, 12, 2, fur) })
      before(p, q => grasp(q, [cx + 20, 41 + d])); before(p, q => sword(q, [cx + 11, 43 + d], [cx + 41, 36 + d - s])); before(p, q => { q.rect(cx + 19, 41 + d, 5, 2, hand) })
      // The sleeve hangs open, red inside.
      before(p, q => { q.poly([[cx - 4, 36 + d], [cx + 5, 38 + d], [cx + 11, 43 + d], [cx + 8, 48 + d], [cx + 5 - s, 57 + d], [cx - 3 - s, 56 + d]], cape); q.poly([[cx + 6, 43 + d], [cx + 8, 46 + d], [cx + 4 - s, 55 + d], [cx + 2 - s, 53 + d]], red); fluff(q, [[cx + 9, 44 + d], [cx + 7, 50 + d], [cx + 3 - s, 57 + d], [cx - 2 - s, 56 + d]], 2) }); before(p, q => grasp(q, [cx + 12, 43 + d]))
      before(p, q => { fluff(q, [[cx + 8, 32 + d], [cx + 4, 37 + d], [cx - 3, 40 + d], [cx - 9, 39 + d]], 4); q.ellipse(cx - 1, 34 + d, 10, 7, (x, y) => ((x + y * 2) % 7 === 0 ? ash : fur)) })
      before(p, q => { q.rect(hx - 4, hy - 5, 9, 11, skin); q.rect(hx + 4, hy + 1, 3, 2, skin); q.rect(hx - 5, hy - 7, 9, 4, hairy); q.rect(hx - 6, hy - 5, 4, 9, hairy); q.poly([[hx - 2, hy + 3], [hx + 5, hy + 4], [hx + 6, hy + 8], [hx + 2, hy + 10], [hx - 2, hy + 7]], hairy) })
      p.rect(hx - 2, hy, 2, 3, skin); p.line(hx - 2, hy, hx - 5, hy - 3, skin); p.rect(hx + 2, hy, 3, 1, INK); p.set(hx + 3, hy + 1, red); p.rect(hx + 2, hy - 2, 4, 1, hairy); p.rect(hx + 3, hy + 4, 3, 1, lit(red, 1.1)); before(p, q => crown(q, hx, hy - 6))
      return
    }
    const hy = 24 + d
    for (const u of [-1, 1]) before(p, q => q.rect(cx + u * 4 - 3, foot - 3 - (u * s > 0 ? 1 : 0), 6, 3, hex('#4a3a40')))
    before(p, q => q.poly([[cx - 9, 34 + d], [cx + 9, 34 + d], [cx + 11 - s, foot - 2], [cx - 11 - s, foot - 2]], (x, y) => (y < 47 + d ? night : (x - cx + 60) % 6 === 0 ? night : black)))
    if (!back) { p.rect(cx - 8, 47 + d, 16, 1, hex('#b99a62')); p.rect(cx - 1, 48 + d, 1, 8, hex('#b99a62')); p.rect(cx + 2, 48 + d, 1, 6, hex('#b99a62')) }
    for (const u of [-1, 1]) if (!back) before(p, q => { q.poly([[cx + u * 6, 36 + d], [cx + u * 15, 38 + d], [cx + u * 15 - s, foot - 4], [cx + u * 8 - s, foot - 8]], (x, y) => ((x * 2 + Math.floor(y / 6)) % 9 < 2 ? lit(cape, 0.75) : u < 0 ? lit(cape, 1.15) : cape)) })
    else before(p, q => q.poly([[cx - 13, 36 + d], [cx + 13, 36 + d], [cx + 17 - s, foot - 2], [cx - 17 - s, foot - 2]], (x, y) => (y > foot - 6 ? fur : (x - cx + 60) % 8 < 2 ? lit(cape, 0.72) : x < cx - 6 ? lit(cape, 1.15) : cape)))
    const lo: Pt = [X(-17), 47 + d + s], hi: Pt = [X(17), 38 + d - s]
    const sleeve = (q: Pixels, [x, y]: Pt, u: number) => { q.poly([[cx + u * 9, 36 + d], [x - u * 2, y - 3], [x + u * 4, y + 1], [x + u * 3, y + 15], [x - u * 4, y + 13], [cx + u * 9, 43 + d]], cape); q.poly([[x - u * 1, y + 2], [x + u * 2, y + 3], [x + u * 1, y + 13], [x - u * 2, y + 11]], red); fluff(q, [[x + u * 4, y + 2], [x + u * 4, y + 9], [x, y + 15], [x - u * 4, y + 10], [x - u * 4, y + 3]], 1.9) }
    if (back) before(p, q => sword(q, hi, [X(-31), 51 + d + s]))
    before(p, q => sleeve(q, lo, -e)); before(p, q => sleeve(q, hi, e))
    before(p, q => { q.poly([[cx - 8, 30 + d], [cx + 8, 30 + d], [cx + 17, 38 + d], [cx + 13, 43 + d], [cx, back ? 47 + d : 36 + d], [cx - 13, 43 + d], [cx - 17, 38 + d]], (x, y) => ((y * 2 + Math.abs(x - cx)) % 9 < 2 ? ash : fur)); for (const u of [-1, 1]) fluff(q, [[cx + u * 9, 31 + d], [cx + u * 16, 37 + d], [cx + u * 12, 43 + d], [cx + u * (back ? 1 : 5), (back ? 46 : 41) + d]], 2.6) })
    if (!back) {
      p.poly([[cx - 4, 32 + d], [cx + 4, 32 + d], [cx + 3, 41 + d], [cx - 3, 41 + d]], night); p.rect(cx - 1, 34 + d, 2, 3, red); p.line(cx - 4, 33 + d, cx - 1, 41 + d, GOLD); p.line(cx + 3, 33 + d, cx, 41 + d, GOLD)
      before(p, q => sword(q, hi, [X(-31), 51 + d + s])); p.rect(cx - 2, 47 + d, 4, 3, GOLD)
      before(p, q => grasp(q, lo)); before(p, q => grasp(q, [hi[0] + 1, hi[1]]))
    }
    before(p, q => { q.rect(cx - 5, hy - 6, 10, 12, skin); q.rect(cx - 4, hy + 6, 8, 2, skin); for (const u of [-1, 1]) q.poly([[cx + u * 5, hy - 1], [cx + u * 9, hy - 4], [cx + u * 5, hy + 3]], skin); q.rect(cx - 5, hy - 8, 10, 4, hairy); if (back) q.rect(cx - 5, hy - 5, 10, 11, hairy); else { q.rect(cx + 3, hy - 4, 2, 9, lit(skin, 0.8)); q.rect(cx - 5, hy - 4, 1, 6, hairy); q.rect(cx + 4, hy - 4, 1, 6, hairy); q.poly([[cx - 5, hy + 2], [cx - 3, hy + 4], [cx + 3, hy + 4], [cx + 5, hy + 2], [cx + 4, hy + 8], [cx, hy + 11], [cx - 4, hy + 8]], hairy) } })
    if (!back) { for (const u of [-1, 1]) { p.line(cx + u * 1.5 - 0.5, hy - 1, cx + u * 4 - 0.5, hy - 2, hairy); p.rect(cx + u * 2.5 - 1, hy + 1, 2, 1, INK); p.set(cx + u * 2 - 0.5, hy + 2, red) } p.rect(cx - 0.5, hy, 1, 3, lit(skin, 0.75)); p.rect(cx - 1.5, hy + 5, 3, 1, lit(red, 1.15)) }
    before(p, q => crown(q, cx, hy - 6))
  } },
} satisfies Record<string, Beast>
