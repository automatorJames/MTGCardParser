import { type Fill, hex, lit, mix, Pixels, type RGB } from '../pixels.ts'
import { type Beast, INK, legs, sink, slab, WHITE } from './tools.ts'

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
/** A horn, claw or bone along a curve, from one thickness to another. */
const rope = (p: Pixels, at: Pt[], wide: number, end: number, f: RGB | ((t: number, i: number) => RGB)) => { const c = curve(at); c.forEach(([x, y], i) => { const t = i / (c.length - 1), r = Math.max(0.6, (wide + (end - wide) * t) / 2); p.ellipse(x, y, r, r, typeof f === 'function' ? f(t, i) : f) }) }
/** A long body along a curve, its hide laid on it like cloth on a pipe: `f` is asked how far along (in pixels and as a part of the whole) and how far across, -1 to 1; going right, 1 is underneath. Says where each part of it is, and which way is across. */
const tube = (p: Pixels, at: Pt[], wide: (t: number) => number, f: (s: number, v: number, t: number) => RGB) => {
  const c = curve(at, 24), on: { x: number; y: number; u: number; v: number; s: number; t: number; r: number }[] = []; let s = 0
  for (let i = 1; i < c.length; i++) {
    const a = c[Math.max(0, i - 4)], b = c[Math.min(c.length - 1, i + 4)], n = Math.hypot(b[0] - a[0], b[1] - a[1]) || 1, u = -(b[1] - a[1]) / n, v = (b[0] - a[0]) / n, d = Math.hypot(c[i][0] - c[i - 1][0], c[i][1] - c[i - 1][1]), m = Math.max(1, Math.ceil(d * 2.5)), t = i / (c.length - 1), r = wide(t) / 2
    for (let k = 1; k <= m; k++) { const x = c[i - 1][0] + ((c[i][0] - c[i - 1][0]) * k) / m, y = c[i - 1][1] + ((c[i][1] - c[i - 1][1]) * k) / m, z = s + (d * k) / m; for (let j = -r; j <= r; j += 0.4) p.set(x + u * j, y + v * j, f(z, j / r, t)) }
    s += d; on.push({ x: c[i][0], y: c[i][1], u, v, s, t, r })
  }
  return on
}
/** The same number for the same question, as good as chance. */
const chance = (i: number) => { const v = Math.sin(i * 127.1 + 3.7) * 43758.5453; return v - Math.floor(v) }
const wrap = (a: number, n: number) => ((a % n) + n) % n

/** The wing of a dragon of steel: long fingers from the wrist, and between them sheets that catch the light low down. */
const sail = (q: Pixels, arm: Pt[], tips: Pt[], k: number) => {
  const dark = hex('#2c241f'), umber = hex('#4a3b2c'), brass = hex('#8c6e3a'), root = arm[0], wrist = arm[arm.length - 1], rim: Pt[] = [...arm]
  tips.forEach((t, i) => { rim.push(t); const n = tips[i + 1]; if (n) rim.push([(t[0] + n[0]) / 2 * 0.8 + wrist[0] * 0.2, (t[1] + n[1]) / 2 * 0.8 + wrist[1] * 0.2]) })
  const far = Math.max(...tips.map(t => Math.hypot(t[0] - wrist[0], t[1] - wrist[1])))
  q.poly(rim, (x, y) => { const d = Math.hypot(x - wrist[0], y - wrist[1]) / far, a = Math.atan2(y - wrist[1], x - wrist[0]); return lit(d + Math.sin(a * 23) * 0.09 > 0.84 ? brass : d + Math.sin(a * 23) * 0.12 > 0.5 ? umber : dark, k) })
  for (const t of tips) { bar(q, wrist, t, 2.4, lit(hex('#15110f'), k), 1); q.line(wrist[0], wrist[1] - 1, t[0], t[1] - 1, lit(brass, k)) }
  const c = curve(arm, 10); c.forEach(([x, y], i) => { const r = 3.6 - (i / c.length) * 1.4; q.ellipse(x, y, r, r, lit(i % 5 === 0 ? INK : i % 5 < 3 ? hex('#b0905a') : hex('#5c4932'), k)) })
  q.poly([[wrist[0] - 2, wrist[1]], [wrist[0] + Math.sign(wrist[0] - root[0]) * 3, wrist[1] - 7], [wrist[0] + 2, wrist[1]]], lit(hex('#b0905a'), k))
}

export const SCARS = {
  /** A great coil of machine: pale plates like tiles outside, black rubbery belly with lines of sick green light within, and for a head a thistle of black blades about a mouth with a green star burning in it; two small eyes above, very interested. */
  wurmcoilEngine: { w: 116, h: 92, body: 44, glow: 0.08, paint(p, view, step) {
    const a = (step * Math.PI) / 2, back = view === 'back', side = view === 'side', bob = [0, 1.5, 0, -1.5][step % 4], open = [0, 1, 2, 1][step % 4]
    const tan = hex('#a8977a'), pale = hex('#d8ccae'), rust = hex('#7a5f48'), seam = hex('#3a2c26'), black = hex('#26221f'), soot = hex('#423a33'), lime = hex('#c8e22e'), glow = hex('#f0ff7a')
    const thick = (t: number) => (t < 0.3 ? 3 + t * 50 : t < 0.8 ? 18 + Math.sin((t - 0.3) * 6.28) * 5 : 18 - (t - 0.8) * 12)
    // Plates overlap like tiles; the belly is ribbed, each rib lit along a chevron.
    const hide = (flow: number) => (s: number, v: number, t: number): RGB => {
      if (!back && v > 0.05) { const k = wrap(s + Math.abs(v - 0.5) * 9 + flow, 8); return k < 1.5 ? (v > 0.9 ? hex('#7f9420') : lime) : k < 3 ? soot : black }
      const u = back ? Math.abs(v) : -v, k = wrap(s - u * 4 + flow, 8), dark = t > 0.66
      if (!back && v > -0.1) return seam
      return k < 1.3 ? seam : k > 6 ? (dark ? tan : pale) : u > 0.85 ? rust : dark ? (k > 3.5 ? rust : hex('#5c4638')) : k > 3.5 ? tan : lit(tan, 0.82)
    }
    const spikes = (q: Pixels, on: ReturnType<typeof tube>, gap: number) => { let last = -9; for (const o of on) if (o.t > 0.12 && o.t < 0.95 && o.s - last > gap) { last = o.s; const r = o.r - 1, l = o.t > 0.6 ? 8 : 5, x = o.x - o.u * r, y = o.y - o.v * r; q.poly([[x - o.v * 2.5, y + o.u * 2.5], [x - o.u * l - o.v * 4, y - o.v * l + o.u * 4], [x + o.v * 2.5, y - o.u * 2.5]], o.t > 0.6 ? black : rust) } }
    /** One blade of the mane, ribbed along its back. */
    const petal = (q: Pixels, x: number, y: number, ang: number, r0: number, r1: number, wide: number, bend: number, tone: RGB) => {
      const at = (r: number, o: number): Pt => [x + Math.cos(ang + o) * r, y + Math.sin(ang + o) * r]
      const c = curve([at(r0, 0), at((r0 + r1) / 2, bend * 0.5), at(r1, bend)], 16); c.forEach(([u, v], i) => { const t = i / (c.length - 1), w = Math.max(0.6, (wide / 2) * (1 - t ** 1.6)); q.ellipse(u, v, w, w, wrap(i, 7) < 2 && t < 0.8 ? lit(tone, 1.25) : tone) })
      q.line(at(r0, 0)[0], at(r0, 0)[1], at(r0 + (r1 - r0) * 0.7, bend * 0.6)[0], at(r0 + (r1 - r0) * 0.7, bend * 0.6)[1], hex('#8a7460'))
    }
    const star = (q: Pixels, x: number, y: number, rx: number, ry: number) => { q.ellipse(x, y, rx, ry, hex('#4d5c10')); q.ellipse(x, y, rx * 0.75, ry * 0.75, hex('#8aa31a')); for (let i = 0; i < 7; i++) { const g = (i / 7) * 6.28 + a * 0.4; bar(q, [x, y], [x + Math.cos(g) * rx * 0.95, y + Math.sin(g) * ry * 0.95], 3, lime, 1) } q.ellipse(x, y, rx * 0.4, ry * 0.4, glow) }
    if (side) {
      const hx = 80, hy = 46 + bob
      const way: Pt[] = [[110, 66 + bob], [101, 77], [74, 80], [42, 77], [22, 64], [20, 41], [38, 20 + bob * 0.5], [60, 22 + bob], [76, 40 + bob]]
      before(p, q => spikes(q, tube(q, way, thick, hide(-step * 2)), 9)); before(p, q => tube(q, way, thick, hide(-step * 2)))
      // Green thorns where plates and belly meet.
      for (let i = 0; i < 6; i++) { const [x, y] = ([[31, 60], [30, 48], [35, 37], [45, 31], [54, 32], [62, 38]] as Pt[])[i]; p.poly([[x - 2, y - 2], [x + 5, y + (i < 3 ? -3 : 5)], [x + 1, y + 2]], i % 2 ? lime : glow) }
      // The mane is swept back, the jaws reach forward around the star.
      before(p, q => { for (let i = 0; i < 9; i++) petal(q, hx - 1, hy, -2.1 - i * 0.27, 6, 25 + chance(i) * 6, 9, (i < 4 ? 0.25 : -0.25), i % 2 ? black : soot) })
      before(p, q => { q.poly([[hx - 2, hy - 8], [hx - 6, hy - 27], [hx + 3, hy - 20], [hx + 10, hy - 32], [hx + 12, hy - 23], [hx + 22, hy - 27], [hx + 15, hy - 16], [hx + 8, hy - 8]], (x, y) => (wrap(x - y * 0.4, 6) < 1.4 ? hex('#6d5a48') : black)) })
      before(p, q => { q.ellipse(hx, hy, 13, 13, (x, y) => (wrap(Math.hypot(x - hx - 12, y - hy), 5) < 1.5 ? hex('#6d5a48') : black)) })
      before(p, q => { q.ellipse(hx + 11, hy + 1, 8, 12, INK); star(q, hx + 12, hy + 1, 7.5, 10) })
      before(p, q => { for (const [g, b] of [[-1.25, 0.75], [-0.75, 0.4], [0.85, -0.4], [1.3, -0.75]]) petal(q, hx + 4, hy + 1, g * (1 + open * 0.05), 11, 29, 7, b, soot) })
      before(p, q => petal(q, hx + 4, hy + 2, 1.9, 8, 23 + open, 7, -0.5, black))
      before(p, q => { q.ellipse(hx + 1, hy - 6, 2.6, 2.6, INK); q.ellipse(hx + 1, hy - 6, 1.8, 1.8, glow); q.ellipse(hx + 8, hy - 10, 1.6, 1.8, glow) }); p.set(hx + 1, hy - 6, INK)
      return
    }
    const M = (at: Pt[]): Pt[] => (back ? at.map(([x, y]) => [116 - x, y] as Pt) : at), cx = 58
    if (back) {
      const hy = 42 + bob
      before(p, q => { for (const [x, v] of [[36, -24], [62, -27]]) q.poly([[x + 6, hy], [x - 6, hy + v + 3], [x + 2, hy + v + 6], [x + 7, hy + v], [x + 12, hy + v + 9], [x + 12, hy]], black) }); before(p, q => { for (let i = 0; i < 14; i++) petal(q, 50, hy + 3, (i / 14) * 6.28, 8, 32 + chance(i) * 7, 11, i % 2 ? 0.45 : -0.3, i % 2 ? black : soot) })
      before(p, q => { q.ellipse(50, hy + 3, 12, 12, black); for (let i = 0; i < 9; i++) petal(q, 50, hy + 3, (i / 9) * 6.28 + 0.3, 7, 20 + chance(i + 5) * 4, 9, 0.4, soot) })
      const way: Pt[] = [[7, 64 + bob], [16, 77], [46, 80], [80, 78], [95, 62], [90, 38], [71, 27 + bob * 0.5], [57, 35 + bob], [51, 46 + bob]]
      before(p, q => { const on = tube(q, way, t => thick(t) * 1.08, hide(-step * 2)); let last = -9; for (const o of on) if (o.t > 0.2 && o.t < 0.98 && o.s - last > 8) { last = o.s; q.poly([[o.x - 2, o.y + 2], [o.x + o.v * 2, o.y - 6], [o.x + 2.5, o.y + 2]], o.t > 0.45 ? lime : black) } })
      return
    }
    const hy = 53 + bob * 0.8, way = M([[109, 62 + bob], [103, 76], [72, 80], [36, 78], [20, 62], [22, 38], [42, 20 + bob * 0.5], [60, 24 + bob], [60, 44 + bob]])
    before(p, q => spikes(q, tube(q, way, thick, hide(-step * 2)), 9)); before(p, q => tube(q, way, thick, hide(-step * 2)))
    for (const [x, y] of [[30, 56], [33, 43], [42, 33]] as Pt[]) p.poly([[x - 2, y - 2], [x + 6, y + 2], [x, y + 3]], lime)
    for (let i = 0; i < 12; i++) { const j = (i * 5) % 12, g = (j / 12) * 6.28 - 1.3; before(p, q => petal(q, cx, hy, g, 9, (i % 2 ? 32 : 27) + chance(i + 3) * 4, 12, 0.35, i % 2 ? black : soot)) }
    for (const u of [-1, 1]) before(p, q => { const at: Pt[] = [[4, -12], [3, -25], [9, -35], [13, -26], [22, -34], [22, -24], [33, -25], [24, -15], [14, -7]]; q.poly(at.map(([x, v]) => [cx + u * x, hy + v] as Pt), black); for (const [x, v] of [[9, -33], [22, -32], [31, -24]]) q.line(cx + u * 9, hy - 10, cx + u * x, hy + v, hex('#8a7460')) })
    before(p, q => q.ellipse(cx, hy, 17, 16.5, (x, y) => (wrap(Math.hypot(x - cx, y - hy), 5) < 1.4 ? hex('#6d5a48') : black)))
    before(p, q => { q.ellipse(cx, hy + 4, 11, 10.5, INK); star(q, cx, hy + 4, 9, 8.5) })
    before(p, q => { for (let i = 0; i < 8; i++) { const g = (i / 8) * 6.28 + 0.39, r = 11.5 + open * 0.5; q.poly([[cx + Math.cos(g - 0.25) * 13, hy + 4 + Math.sin(g - 0.25) * 12], [cx + Math.cos(g) * (r - 6), hy + 4 + Math.sin(g) * (r - 6.5)], [cx + Math.cos(g + 0.25) * 13, hy + 4 + Math.sin(g + 0.25) * 12]], hex('#8a7460')) } })
    for (const u of [-1, 1]) { before(p, q => { q.ellipse(cx + u * 7, hy - 9.5, 3.4, 3, INK); q.ellipse(cx + u * 7, hy - 9.5, 2.5, 2.2, glow) }); p.rect(cx + u * 7 - 0.5, hy - 10, 1, 2, INK) }
  } },

  /** A dragon of dark bronze blades diving out of a yellow sky: the long neck hangs down before it, the jaw drops open on white fire, wings like the sails of a wreck, and small useless claws dangle beneath. */
  steelHellkite: { w: 128, h: 93, body: 46, flies: true, glow: 0.06, paint(p, view, step) {
    const a = (step * Math.PI) / 2, w = [0, 5, 0, -5][step % 4], back = view === 'back', bob = [0, 1, 2, 1][step % 4], gape = [0, 1, 2, 1][step % 4]
    const dark = hex('#2e2621'), steel = hex('#5a4a38'), brass = hex('#8f7344'), shine = hex('#d3b87e'), hot = hex('#fff6c8'), fire = hex('#ffd24a')
    const plate = (s: number, v: number): RGB => { const k = wrap(s + Math.abs(v) * 4, 7); return k < 1.3 ? INK : v < -0.72 ? shine : v < -0.3 ? (k > 5 ? shine : brass) : v < 0.3 ? steel : v > 0.55 && k > 4.5 ? brass : dark }
    const fins = (q: Pixels, on: ReturnType<typeof tube>, gap: number, l: number, from = 0, to = 1) => { let last = -9; for (const o of on) if (o.t >= from && o.t <= to && o.s - last > gap) { last = o.s; const r = o.r - 1, x = o.x - o.u * r, y = o.y - o.v * r; q.poly([[x - o.v * 3, y + o.u * 3], [x - o.u * l - o.v * 5, y - o.v * l + o.u * 5], [x + o.v * 3, y - o.u * 3]], brass) } }
    const claw = (q: Pixels, at: Pt[], k: number) => { limb(q, at, 6, lit(steel, k), 3); const [x, y] = at[at.length - 1]; for (const u of [-3, 0, 3]) rope(q, [[x, y], [x + u, y + 3], [x + u * 1.2 - 1, y + 7]], 2.2, 0.8, lit(brass, k)) }
    if (view === 'side') {
      const y = 42 + bob, hx = 102, hy = y + 20
      before(p, q => sail(q, [[70, y - 6], [78, 26 - w * 0.4], [94, 15 - w]], [[121, 10 - w * 0.5], [120, 20 - w], [108, 31 - w * 0.6], [90, 36]], 0.72))
      before(p, q => { const on = tube(q, [[22, 20 + bob], [10, 22 + w * 0.5], [7, 38 + w * 0.5], [20, 53], [38, y + 6]], t => 3 + t * 9, plate); fins(q, on, 7, 5, 0.1); q.poly([[20, 16 + bob], [31, 17 + bob], [22, 24 + bob]], brass) })
      before(p, q => claw(q, [[46, y + 8], [53, y + 17 + w * 0.3], [45, y + 27 + w * 0.4]], 0.7)); before(p, q => claw(q, [[72, y + 8], [79, y + 16 - w * 0.3], [73, y + 23 - w * 0.3]], 0.7))
      before(p, q => { const on = tube(q, [[28, y + 9], [44, y + 4], [60, y], [76, y - 1], [90, y + 3], [99, y + 13], [102, y + 22]], t => (t < 0.35 ? 11 + t * 34 : t < 0.5 ? 23 : 23 - (t - 0.5) * 27), plate); fins(q, on, 9, 7, 0.2, 0.95) })
      // The light comes through between its ribs.
      for (let i = 0; i < 4; i++) { const x = 53 + i * 6; p.line(x, y + 5, x - 2, y + 9, i % 2 === step % 2 ? WHITE : shine, 2) }
      before(p, q => claw(q, [[39, y + 10], [44, y + 20 - w * 0.3], [35, y + 31 - w * 0.4]], 1)); before(p, q => claw(q, [[66, y + 10], [72, y + 19 + w * 0.3], [65, y + 27 + w * 0.3]], 1))
      // Head: a long wedge pointed at the ground ahead, horns along its crown, the jaw hanging from it.
      before(p, q => { q.poly([[hx - 3, hy + 2], [hx - 9, hy + 11], [hx - 5, hy + 25 + gape], [hx - 1, hy + 28 + gape], [hx + 2, hy + 17], [hx + 5, hy + 6]], dark); q.poly([[hx - 1, hy + 8], [hx - 4, hy + 23 + gape], [hx, hy + 24 + gape], [hx + 15, hy + 20], [hx + 9, hy + 6]], fire); q.poly([[hx + 1, hy + 9], [hx - 1, hy + 21], [hx + 11, hy + 18], [hx + 7, hy + 8]], hot) })
      before(p, q => {
        for (const [x, y0, u, v] of [[-2, -3, -15, -9], [-5, 2, -18, 0], [2, -4, -6, -16]]) q.poly([[hx + x - 2, hy + y0 + 3], [hx + u, hy + v], [hx + x + 4, hy + y0]], brass)
        q.poly([[hx - 7, hy - 1], [hx + 1, hy - 7], [hx + 9, hy - 4], [hx + 17, hy + 6], [hx + 22, hy + 18], [hx + 20, hy + 24], [hx + 16, hy + 19], [hx + 9, hy + 10], [hx, hy + 8], [hx - 6, hy + 5]], (x, v) => { const k = (x - hx) * 0.72 - (v - hy) * 0.7; return k > 3.6 ? shine : k > 0 ? brass : wrap(x + v, 6) < 1.5 ? dark : steel })
        q.poly([[hx + 6, hy - 5], [hx + 4, hy - 12], [hx + 11, hy - 2]], brass); q.poly([[hx + 13, hy + 1], [hx + 14, hy - 5], [hx + 17, hy + 6]], brass)
        q.line(hx + 3, hy - 1, hx + 10, hy + 4, INK, 2); q.rect(hx + 5, hy + 1, 4, 2, hot); q.set(hx + 20, hy + 17, INK)
      })
      for (const [x, v, l] of [[10, 11, 4], [14, 16, 4], [18, 21, 5]]) p.poly([[hx + x - 2, hy + v], [hx + x - 2, hy + v + l], [hx + x + 1, hy + v]], WHITE)
      for (const v of [14, 18, 22]) p.poly([[hx - 3, hy + v - 1], [hx + 2, hy + v - 1], [hx - 3, hy + v + 2]], WHITE)
      before(p, q => sail(q, [[64, y - 6], [55, 23 - w * 0.5], [43, 14 - w]], [[6, 10 + w * 0.3], [3, 22 - w], [9, 37 - w], [24, 46 - w * 0.6], [43, 46]], 1))
      return
    }
    const cx = 64, y = 42 + bob, e = back ? -1 : 1, X = (u: number) => cx + e * u
    const wings = () => { for (const u of [-1, 1]) before(p, q => sail(q, [[cx + u * 7, y - 6], [cx + u * 20, 25 - w * 0.4], [cx + u * 33, 14 - w]], [[cx + u * 59, 12 + w * 0.3], [cx + u * 61, 27 - w], [cx + u * 53, 45 - w], [cx + u * 37, 54 - w * 0.6], [cx + u * 14, 51]], u * e < 0 ? 1 : 0.84)) }
    const tail = (q: Pixels, at: Pt[]) => { const on = tube(q, at, t => 3 + t * 9, plate); fins(q, on, 7, 5, 0.1); const [x, v] = at[0]; q.poly([[x - 4, v + 2], [x, v - 8], [x + 4, v + 2]], brass) }
    const body = () => before(p, q => { q.ellipse(cx, y + 2, 13, 14, (x, v) => { const k = wrap(v + Math.abs(x - cx) * (back ? 0.5 : -0.5), 6), h = (x - cx) * 0.05 + (v - y) * 0.05; return k < 1.3 ? INK : h < -0.5 ? shine : h < 0 ? brass : h < 0.5 ? steel : dark }) })
    if (back) {
      // Going away, the horns are what shows of the head, low between the shoulders.
      before(p, q => { q.ellipse(cx, y - 15, 7, 7, steel); for (const u of [-1, 1]) { q.poly([[cx + u * 3, y - 17], [cx + u * 12, y - 28], [cx + u * 7, y - 13]], brass); q.poly([[cx + u, y - 19], [cx + u * 4, y - 31], [cx + u * 5, y - 17]], brass) } })
      wings(); for (const u of [-1, 1]) before(p, q => claw(q, [[cx + u * 9, y + 10], [cx + u * 14, y + 18 + u * w * 0.2], [cx + u * 11, y + 29 + u * w * 0.3]], u < 0 ? 1 : 0.8))
      body(); before(p, q => { for (let i = 0; i < 4; i++) q.poly([[cx - 4 + i * 0.4, y - 3 + i * 5], [cx, y - 14 + i * 5], [cx + 4 - i * 0.4, y - 3 + i * 5]], i % 2 ? brass : shine) })
      before(p, q => tail(q, [[X(-25), 69 + w * 0.6], [X(-28), 80], [X(-14), 85 - bob], [X(0), 79], [X(0), y + 14]])); return
    }
    before(p, q => tail(q, [[X(23), 62 + w * 0.5], [X(30), 72 + w * 0.5], [X(22), 82], [X(10), 74], [X(4), y + 10]]))
    wings(); for (const u of [-1, 1]) before(p, q => claw(q, [[cx + u * 11, y + 8], [cx + u * 18, y + 15 + u * w * 0.2], [cx + u * 16, y + 24 + u * w * 0.3]], u < 0 ? 1 : 0.8))
    body()
    const hy = y + 12; before(p, q => tube(q, [[cx, y - 8], [cx + Math.sin(a) * 1.5, y], [cx, hy + 3]], () => 15, (s, v) => plate(s, v * 0.9 - 0.1)))
    before(p, q => { q.poly([[cx - 8, hy + 10], [cx + 8, hy + 10], [cx + 6, hy + 28 + gape], [cx + 2, hy + 34 + gape], [cx - 2, hy + 34 + gape], [cx - 6, hy + 28 + gape]], dark); q.poly([[cx - 6, hy + 12], [cx + 6, hy + 12], [cx + 4, hy + 28 + gape], [cx - 4, hy + 28 + gape]], fire); q.poly([[cx - 4, hy + 13], [cx + 4, hy + 13], [cx + 2, hy + 26 + gape], [cx - 2, hy + 26 + gape]], hot); for (const u of [-1, 1]) for (const v of [21, 25]) q.poly([[cx + u * 6, hy + v + gape], [cx + u * 2.5, hy + v - 3 + gape], [cx + u * 5, hy + v + 3 + gape]], WHITE) })
    before(p, q => {
      for (const u of [-1, 1]) { q.poly([[cx + u * 4, hy - 4], [cx + u * 15, hy - 17], [cx + u * 9, hy + 1]], brass); q.poly([[cx + u * 7, hy], [cx + u * 20, hy - 5], [cx + u * 8, hy + 6]], lit(brass, 0.8)); q.poly([[cx + u * 1, hy - 5], [cx + u * 5, hy - 17], [cx + u * 6, hy - 3]], shine) }
      q.poly([[cx - 9, hy + 1], [cx - 4, hy - 6], [cx + 4, hy - 6], [cx + 9, hy + 1], [cx + 9, hy + 8], [cx + 5, hy + 18], [cx, hy + 20], [cx - 5, hy + 18], [cx - 9, hy + 8]], (x, v) => { const d = Math.abs(x + 0.5 - cx); return d < 1.2 ? shine : d < 3.5 ? brass : wrap(v + d, 6) < 1.4 ? dark : x < cx ? hex('#75603f') : steel })
      for (const u of [-1, 1]) { q.line(cx + u * 8 - 0.5, hy + 1, cx + u * 2 - 0.5, hy + 5, INK, 1); q.rect(cx + (u < 0 ? -7 : 3), hy + 4, 4, 2, hot); q.set(cx + u * 2 - 0.5, hy + 16, INK); q.poly([[cx + u * 7, hy + 12], [cx + u * 5.5, hy + 19], [cx + u * 4, hy + 15]], WHITE) }
    })
  } },

  /** A dragon that has been dead some time and is proud of it: a long neck held straight, a horned head in profile with a sneer, rusty hide over bones, loose ribs sticking out in front, wings with no skin left on them, and a yellow-green fume where they begin. */
  skithiryx: { w: 120, h: 104, body: 46, glow: 0.05, spark(p, view, step) {
    // The fume goes behind: only where nothing is painted.
    const side = view === 'side', cx = side ? 44 : 60, cy = side ? 44 : 42
    for (let y = cy - 30; y < cy + 22; y++) for (let x = cx - 36; x < cx + 36; x++) { if (p.solid(x, y)) continue; const d = Math.hypot((x - cx) / (side ? 14 : 22), (y - cy) / 13) + Math.sin(x * 0.5 + step * 1.6 + y * 0.35) * 0.14; if (d < 0.5) p.set(x, y, hex('#f4fa9a')); else if (d < 0.85) p.set(x, y, hex('#d8e83e')); else if (d < 1.15 && (x + y) % 2 === 0) p.set(x, y, hex('#b4cc2e')) }
    for (let i = 0; i < 7; i++) { const x = cx - 20 + chance(i) * 40, y = cy - 8 - wrap(chance(i + 9) * 30 + step * 4, 28); if (!p.solid(x, y)) p.set(x, y, hex('#d4ea4a')) }
  }, paint(p, view, step) {
    const s = legs(step), d = sink(step), back = view === 'back', w = [0, 2.5, 0, -2.5][step % 4], foot = 102
    const rust = hex('#5e3c36'), raw = hex('#87503f'), dark = hex('#2e2328'), shin = hex('#4a3532'), moss = hex('#4f573f'), lime = hex('#a9c234'), bone = hex('#978f74'), deep = hex('#1d181d')
    const hide = (s0: number, v: number, t: number): RGB => { const k = wrap(s0 + v * 3, 6); if (t > 0.5 && v > 0.3) return k < 2 ? dark : v > 0.75 ? bone : raw; return v < -0.8 ? (wrap(s0, 9) < 5 ? lime : moss) : v < -0.4 ? moss : k < 1.4 ? dark : v > 0.45 ? dark : chance(Math.floor(s0 / 3) * 7 + Math.floor(v * 4)) > 0.75 ? raw : rust }
    const thorns = (q: Pixels, on: ReturnType<typeof tube>, gap: number, l: number) => { let last = -9; for (const o of on) if (o.t > 0.06 && o.s - last > gap) { last = o.s; const r = o.r - 0.6, x = o.x - o.u * r, y = o.y - o.v * r; q.poly([[x - o.v * 1.8, y + o.u * 1.8], [x - o.u * l - o.v * 3, y - o.v * l + o.u * 3], [x + o.v * 1.8, y - o.u * 1.8]], moss) } }
    /** Bare bone, knotted at the joints, with a thorn at the bend. */
    const wing = (q: Pixels, arm: Pt[], fingers: Pt[][], k: number) => {
      const f = (t: number, i: number): RGB => lit(i % 7 === 0 ? dark : t < 0.15 ? rust : moss, k)
      for (const g of fingers) { rope(q, g, 4, 1, (t, i) => lit(i % 9 === 0 ? dark : t > 0.7 ? bone : moss, k)); const m = curve(g)[14] ?? g[0]; q.ellipse(m[0], m[1], 2.2, 2.2, lit(bone, k)) }
      rope(q, arm, 6.5, 4, f); for (const [x, y] of arm.slice(1)) q.ellipse(x, y, 3, 3, lit(bone, k))
      const [x, y] = arm[arm.length - 1], r = Math.sign(x - arm[0][0]); q.poly([[x - 2, y], [x + r * 2, y - 10], [x + 2, y]], lit(bone, k))
    }
    const leg = (q: Pixels, a: Pt, knee: Pt, hock: Pt, f: Pt, k: number, way: number) => { limb(q, [a, knee], 12, lit(rust, k), 7); q.line(a[0] - 1, a[1] + 2, knee[0] - 1, knee[1] - 1, lit(moss, k), 2); limb(q, [knee, hock, [f[0], f[1] - 3]], 5, lit(shin, k), 4); q.ellipse(knee[0], knee[1], 3, 3, lit(bone, k)); for (const u of way ? [-2, 3, 7] : [-5, 0, 5]) rope(q, [[f[0], f[1] - 4], [f[0] + u, f[1] - 3], [f[0] + u * 1.35, f[1]]], 3, 1.4, lit(bone, k)) }
    const hand = (q: Pixels, at: Pt[], k: number, r: number) => { limb(q, at, 5, lit(rust, k), 3); const [x, y] = at[at.length - 1]; for (const u of [-1, 1, 3]) rope(q, [[x, y], [x + r * (u + 1), y + 3], [x + r * u, y + 7]], 1.8, 0.8, lit(bone, k)) }
    if (view === 'side') {
      const hx = 86, hy = 18 + d, sway = s * 2
      before(p, q => wing(q, [[60, 47 + d], [67, 24 + w], [56, 13 + w]], [[[56, 13 + w], [44, 10 + w], [35, 28 + w]], [[56, 13 + w], [49, 22 + w], [49, 42 + w]]], 0.62))
      before(p, q => leg(q, [44, 66 + d], [57 + s * 3, 74], [48 + s * 5, 88], [54 + s * 7, foot - (s > 0 ? 0 : s < 0 ? 3 : 0)], 0.66, 1)); before(p, q => hand(q, [[69, 54 + d], [79, 62 - s], [80, 70 - s * 2]], 0.66, 1))
      before(p, q => { for (let i = 0; i < 5; i++) { const t = i / 4; rope(q, [[75 - t * 12, 40 + t * 22 + d], [86 - t * 11, 43 + t * 24 + d], [95 - t * 16, 49 + t * 23 + d]], 3, 0.8, bone) } })
      before(p, q => { const on = tube(q, [[38, 100], [20, 97 - sway * 0.4], [14, 82 + sway], [22, 69], [42, 62 + d], [60, 52 + d], [72, 38 + d], [75, 25 + d], [79, 17 + d]], t => (t < 0.5 ? 1.5 + t * 34 : t < 0.68 ? 18.5 + Math.sin((t - 0.5) * 17) * 3.5 : 18 - (t - 0.68) * 20), hide); thorns(q, on, 6, 4.5) })
      // Holes worn in the flank, with what is left of the ribs across them.
      for (const [x, y] of [[49, 60], [56, 56], [38, 66]] as Pt[]) { p.ellipse(x, y + d, 3.2, 2.5, deep); p.line(x - 1, y - 2 + d, x, y + 2 + d, bone) }
      before(p, q => leg(q, [43, 67 + d], [54 - s * 3, 78], [43 - s * 5, 90], [49 - s * 7, foot - (s > 0 ? 3 : 0)], 1, 1)); before(p, q => hand(q, [[66, 56 + d], [74, 65 + s], [73, 74 + s * 2]], 1, 1))
      before(p, q => {
        q.poly([[hx - 8, hy - 3], [hx - 22, hy - 11], [hx - 7, hy - 9]], bone); q.poly([[hx - 8, hy + 2], [hx - 19, hy - 2], [hx - 6, hy - 4]], moss)
        q.poly([[hx - 6, hy + 4], [hx + 3, hy + 7], [hx + 13, hy + 11], [hx + 11, hy + 14], [hx + 2, hy + 12], [hx - 6, hy + 10]], raw)
        q.poly([[hx - 10, hy - 4], [hx - 4, hy - 9], [hx + 3, hy - 8], [hx + 10, hy - 2], [hx + 16, hy - 1], [hx + 19, hy + 3], [hx + 17, hy + 8], [hx + 13, hy + 7], [hx + 4, hy + 6], [hx - 4, hy + 8], [hx - 10, hy + 5]], (x, y) => (y < hy - 4 + Math.max(0, x - hx) * 0.34 ? moss : wrap(x * 0.6 + y, 7) < 1.2 ? dark : rust))
        q.poly([[hx - 1, hy - 7], [hx - 4, hy - 13], [hx + 4, hy - 7]], bone); q.line(hx - 1, hy - 4, hx + 7, hy - 1, INK, 2); q.rect(hx + 2, hy - 2, 4, 2, hex('#eaff6a')); q.set(hx + 5, hy - 1, INK); q.rect(hx + 16, hy + 1, 2, 1, INK); q.line(hx + 11, hy - 1, hx + 15, hy, lime); q.line(hx - 4, hy + 2, hx + 3, hy + 4, dark)
        for (const x of [5, 9, 13]) q.poly([[hx + x - 1, hy + 6], [hx + x, hy + 10], [hx + x + 2, hy + 6]], WHITE)
      })
      before(p, q => wing(q, [[54, 50 + d], [47, 27 + w], [24, 15 + w * 1.4]], [[[24, 15 + w * 1.4], [8, 25 + w * 1.5], [5, 56 + w]], [[24, 15 + w * 1.4], [17, 34 + w], [22, 60 + w]], [[47, 27 + w], [35, 36 + w], [37, 53 + w * 0.5]]], 1))
      return
    }
    const cx = 60, e = back ? -1 : 1
    const wings = () => { for (const u of [-1, 1]) { const X = (v: number) => cx + u * v; before(p, q => wing(q, [[X(7), 48 + d], [X(17), 25 + w], [X(35), 14 + w * 1.4]], [[[X(35), 14 + w * 1.4], [X(49), 21 + w * 1.5], [X(52), 48 + w]], [[X(35), 14 + w * 1.4], [X(41), 32 + w], [X(37), 57 + w]], [[X(17), 25 + w], [X(28), 36 + w], [X(25), 53 + w * 0.5]]], u * e < 0 ? 1 : 0.8)) } }
    const stand = () => { for (const u of [-1, 1]) { const m = u * s * e; before(p, q => leg(q, [cx + u * 7, 68 + d], [cx + u * 16, 77 - (m > 0 ? 2 : 0)], [cx + u * 11, 90 - (m > 0 ? 2 : 0)], [cx + u * 14, foot - (m > 0 ? 4 : 0)], u * e < 0 ? 1 : 0.8, 0)) } }
    const trail = () => before(p, q => { const on = tube(q, back ? [[cx - 34, 98], [cx - 22 - s * 2, 101], [cx - 4, 96], [cx + 3, 84], [cx, 68 + d]] : [[cx + 38, 90 + s], [cx + 32, 99], [cx + 18, 98], [cx + 5, 84], [cx, 70]], t => 2 + t * 11, hide); thorns(q, on, 6, 4) })
    const trunk = (v: number) => before(p, q => { q.poly([[cx - 6, 38 + d], [cx + 6, 38 + d], [cx + 13, 48 + d], [cx + 9, 62 + d], [cx + 11, 74 + d], [cx - 11, 74 + d], [cx - 9, 62 + d], [cx - 13, 48 + d]], (x, y) => { const k = Math.abs(x + 0.5 - cx); if (v) return k < 2 ? lime : wrap(y + k, 6) < 1.4 ? dark : k > 8 ? moss : rust; return k < 7 - (y - 40 - d) * 0.07 ? (wrap(y + k * 0.5, 5) < 1.6 ? dark : raw) : x < cx ? moss : rust }); if (!v) { q.ellipse(cx, 65 + d, 5, 5, deep); q.line(cx - 5, 64 + d, cx + 4, 64 + d, bone); q.line(cx - 4, 67 + d, cx + 3, 67 + d, bone) } })
    const neck = () => before(p, q => { const on = tube(q, [[cx, 48 + d], [cx + Math.sin(step * 1.57) * 1.5, 36 + d], [cx, 22 + d]], t => 15 - t * 4, (s0, v) => (back ? (Math.abs(v) < 0.2 ? lime : wrap(s0 - Math.abs(v) * 3, 5) < 1.4 ? dark : v < 0 ? rust : moss) : Math.abs(v) < 0.6 ? (wrap(s0, 4) < 1.4 ? dark : raw) : v < 0 ? moss : rust)); if (back) for (const o of on) if (Math.round(o.s * 2) % 12 === 0) q.poly([[o.x - 2, o.y + 2], [o.x, o.y - 5], [o.x + 2, o.y + 2]], lime) })
    const ribs = () => before(p, q => { for (const u of [-1, 1]) for (let i = 0; i < 4; i++) rope(q, [[cx + u * 5, 48 + i * 5 + d], [cx + u * (14 - i), 49 + i * 5 + d], [cx + u * (17 - i), 44 + i * 6 + d]], 2.8, 0.8, bone) })
    const hy = 17 + d, horns = (q: Pixels) => { for (const u of [-1, 1]) { q.poly([[cx + u * 4, hy - 4], [cx + u * 12, hy - 14], [cx + u * 9, hy]], bone); q.poly([[cx + u * 6, hy], [cx + u * 16, hy - 4], [cx + u * 7, hy + 5]], moss) } }
    if (back) { stand(); for (const u of [-1, 1]) before(p, q => hand(q, [[cx + u * 10, 50 + d], [cx + u * 17, 59 + u * s], [cx + u * 16, 66 + u * s]], 0.8, u)); trunk(1); wings(); trail(); neck(); before(p, q => { horns(q); q.ellipse(cx, hy, 8, 9, (x, y) => (Math.abs(x + 0.5 - cx) < 1.2 ? lime : wrap(y + Math.abs(x - cx), 6) < 1.4 ? dark : x < cx ? rust : moss)) }); return }
    wings(); trail(); stand(); trunk(0); ribs(); for (const u of [-1, 1]) before(p, q => hand(q, [[cx + u * 11, 50 + d], [cx + u * 18, 60 + u * s], [cx + u * 13, 68 + u * s * 1.5]], u < 0 ? 1 : 0.8, -u)); neck()
    before(p, q => {
      horns(q); q.poly([[cx - 5, hy + 9], [cx + 5, hy + 9], [cx + 4, hy + 18], [cx - 4, hy + 18]], raw)
      q.poly([[cx - 8, hy - 3], [cx - 4, hy - 9], [cx + 4, hy - 9], [cx + 8, hy - 3], [cx + 8, hy + 4], [cx + 5, hy + 9], [cx + 5, hy + 14], [cx + 2, hy + 16], [cx - 2, hy + 16], [cx - 5, hy + 14], [cx - 5, hy + 9], [cx - 8, hy + 4]], (x, y) => (Math.abs(x + 0.5 - cx) < 1.5 ? moss : y < hy - 5 ? moss : x < cx ? rust : lit(rust, 0.8)))
      for (const u of [-1, 1]) { q.line(cx + u * 8 - 0.5, hy - 2, cx + u * 2 - 0.5, hy + 2, INK, 1); q.rect(cx + (u < 0 ? -6 : 3), hy + 1, 3, 2, hex('#eaff6a')); q.set(cx + u * 3 - 0.5, hy + 2, INK); q.set(cx + u * 2 - 0.5, hy + 12, INK); q.poly([[cx + u * 5, hy + 13], [cx + u * 4, hy + 18], [cx + u * 2, hy + 15]], WHITE) }
    })
  } },

  /** A bird that is nothing but white-hot fire, wings as wide as a hill and ragged along the bottom, with one solid thing to it: a small head of dull brown metal, all beak, pointed proudly at the sky. */
  kuldothaPhoenix: { w: 132, h: 93, body: 46, flies: true, glow: 0.55, spark(p, _view, step) {
    for (let i = 0; i < 16; i++) { const x = 8 + chance(i) * 116, y = 90 - wrap(chance(i + 40) * 60 + step * 6, 50); if (!p.solid(x, y)) { p.set(x, y, i % 3 ? hex('#ffb03a') : hex('#fff0a0')); if (i % 4 === 0 && !p.solid(x + 1, y)) p.set(x + 1, y, hex('#ff8a2c')) } }
  }, paint(p, view, step) {
    const a = (step * Math.PI) / 2, back = view === 'back', side = view === 'side', w = [0, 5, 0, -5][step % 4], d = [0, 1, 2, 1][step % 4]
    const white = hex('#fffbe4'), pale = hex('#fff0a4'), gold = hex('#ffd04a'), orange = hex('#ff9c30'), deep = hex('#d9652a'), iron = hex('#8a5836'), shade = hex('#52352a'), edge = hex('#d08a4e')
    const heat = [white, pale, gold, orange, deep]
    /** One wing: tongues of fire from along the arm to a ragged hem, hottest at the shoulder and streaked all over, with a scorched upper edge. */
    const wing = (arm: Pt[], hem: Pt[], k: number, n = 34) => {
      const c = curve(arm, 20), h = curve(hem, 20)
      for (let i = n; i >= 0; i--) {
        const g = i / n, [x0, y0] = c[Math.round(g * (c.length - 1))], [x1, y1] = h[Math.round(g * (h.length - 1))], m = 0.82 + 0.13 * Math.sin(i * 2.4 + a) + (i % 3 ? 0 : 0.08), x2 = x0 + (x1 - x0) * m, y2 = y0 + (y1 - y0) * m, l = Math.hypot(x2 - x0, y2 - y0) || 1
        for (let j = 0; j <= l; j += 0.6) { const t = j / l, r = t < 0.16 ? 1.5 + t * 16 : 4 * (t < 0.6 ? 1 : Math.max(0.12, (1 - t) / 0.4)), b = Math.sin(t * 5 + i + a) * 1.2 * t, v = g * 0.9 + t * 1.9 + (chance(i * 13 + Math.floor((j - step * 3) / 5)) - 0.35) * 1.9 + k; p.ellipse(x0 + (x2 - x0) * t + b, y0 + (y2 - y0) * t, r, r, heat[Math.max(0, Math.min(3, Math.floor(v)))]) }
      }
      c.forEach(([x, y], i) => { const t = i / c.length; if (t > 0.12) { p.ellipse(x, y, 1.9, 1.7, t < 0.3 ? gold : orange); p.rect(x - 1, y - 2, 2, 1, t < 0.3 ? orange : deep) } })
    }
    /** Fire running back through what it is made of. */
    const streak = (x: number, y: number, u: number, v: number, i: number) => { const g = wrap(chance(i) + step * 0.25, 1); p.line(x + u * g, y + v * g, x + u * (g + 0.5), y + v * (g + 0.5), i % 3 ? pale : gold, 2) }
    /** The head, in metal: `f` puts a point of it on the canvas. */
    const metal: Pt[] = [[-7, 7], [-7, -1], [-4, -6], [3, -9], [10, -14], [17, -17], [13, -9], [7, -1], [5, 5], [2, 9], [-2, 6]]
    if (side) {
      const y = 46 + d
      wing([[74, y - 2], [84, 26 - w], [100, 11 - w]], [[125, 13 - w], [126, 34 - w], [114, 48], [88, y + 6]], 1, 26)
      // The tail streams out behind and below.
      for (let i = 0; i < 11; i++) { const u = (i * 7) % 11 - 5; rope(p, [[58, y + 6], [38, y + 17 + u * 1.6], [20 + Math.abs(u) * 2.5 + (i % 3) * 4, y + 30 + u * 2.6 + Math.sin(a + i) * 2]], 9, 1, t => heat[Math.min(3, Math.floor(t * 3 + chance(i) * 1.2))]) }
      for (let i = 0; i < 7; i++) rope(p, [[60 + i * 4, y + 10], [57 + i * 4, y + 17 + (i % 2) * 2], [50 + i * 4, y + 21 + (i % 3) * 4 + Math.sin(a + i * 2) * 2]], 7, 1, t => heat[Math.min(3, Math.floor(1 + t * 2.6))])
      p.ellipse(69, y + 4, 19, 10, (_x, v) => (v > y + 9 ? gold : v > y + 6 ? pale : white)); rope(p, [[80, y + 2], [90, y - 5], [95, y - 15]], 16, 10, t => (t > 0.75 ? pale : white)); for (let i = 0; i < 7; i++) streak(88 - i * 4, y - 3 + (i % 4) * 3, -12, 4, i)
      wing([[70, y], [56, 25 - w], [35, 11 - w]], [[7, 15 - w], [6, 38 - w], [16, 56 - w * 0.6], [38, 63], [60, y + 10]], 0)
      before(p, q => { const hx = 97, hy = y - 18; q.poly(metal.map(([u, v]) => [hx + u, hy + v] as Pt), (x, v) => { const k = (v - hy) * 0.8 + (x - hx) * 0.62; return k < -4 ? edge : k < 2 ? iron : shade }); q.line(hx + 4, hy - 2, hx + 11, hy - 9, shade); q.line(hx - 3, hy - 4, hx + 1, hy - 4, INK); q.rect(hx - 2, hy - 3, 3, 2, white); q.rect(hx, hy - 3, 1, 2, INK) })
      return
    }
    const cx = 66, y = 46 + d, e = back ? -1 : 1, X = (u: number) => cx + e * u
    // One wing is flung up and the other laid along the wind.
    wing([[X(-4), y - 2], [X(-22), 24 - w], [X(-42), 9 - w * 0.6]], [[X(-60), 8 - w * 0.4], [X(-61), 40 - w], [X(-46), 64 - w * 0.5], [X(-24), 72], [X(-5), y + 16]], 0)
    wing([[X(4), y - 2], [X(24), 31 - w], [X(46), 33 - w]], [[X(61), 42 - w], [X(61), 56 - w], [X(48), 70 - w * 0.5], [X(26), 74], [X(5), y + 16]], 0)
    for (let i = 0; i < 11; i++) { const u = ((i * 7) % 11 - 5) / 5, l = 39 - Math.abs(u) * 14 + Math.sin(i * 2.1 + a) * 3; rope(p, [[cx + u * 5, y + 8], [cx + u * 10 - e, y + 8 + l * 0.5], [cx + u * 15 - e * 3 + Math.sin(a + i) * 1.5, y + 4 + l]], 8, 1, t => heat[Math.min(3, Math.floor(t * 3 + chance(i) * 1.1))]) }
    for (const u of [-1, 1]) for (let i = 0; i < 4; i++) rope(p, [[cx + u * 3, y + 2 + i * 3], [cx + u * (11 - i), y + 9 + i * 4], [cx + u * (16 - i * 2), y + 17 + i * 4 + Math.sin(a + i) * 1.5]], 8, 1, t => heat[Math.min(3, Math.floor(t * 3.2))])
    p.poly([[cx - 4, y - 14], [cx + 4, y - 14], [cx + 6, y - 5], [cx + 11, y + 2], [cx + 8, y + 13], [cx + 2, y + 21], [cx - 2, y + 21], [cx - 8, y + 13], [cx - 11, y + 2], [cx - 6, y - 5]], (x, v) => (v > y + 14 || Math.abs(x + 0.5 - cx) > 8 ? pale : white)); for (let i = 0; i < 8; i++) streak(cx - 5 + i * 1.5, y + 1 + (i % 3) * 4, (i - 3.5) * 0.8, 10, i)
    // The head is turned aside, to be seen at its best.
    before(p, q => {
      const hx = X(-2), hy = y - 15, at = (u: number, v: number): Pt => [hx + e * (u * 0.94 - v * 0.12), hy + v * 1.06 - u * 0.18]
      q.poly(metal.map(([u, v]) => at(u, v)), (x, v) => { const k = (v - hy) * 0.8 + (x - hx) * e * 0.62; return k < -4 ? edge : k < 2 ? iron : shade })
      if (back) { const m = at(-2, 4), n = at(8, -9); q.line(m[0], m[1], n[0], n[1], shade); return }
      const m = at(4, -2), n = at(12, -11); q.line(m[0], m[1], n[0], n[1], shade); q.line(hx - 4, hy - 4, hx, hy - 3, INK); q.rect(hx - 3, hy - 3, 3, 2, white); q.rect(hx - 1, hy - 3, 1, 2, INK)
    })
  } },

  /** The rebel of the elves with his chin down and his eyes up: black braids pulled back from a long pale ear, a breastplate of copper leaves with a great green stone at the collar, bare arms, copper vambraces with a thorn at the elbow, and a thin sword held low and ready. */
  ezuri: { w: 84, h: 62, body: 48, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, s = legs(step), d = sink(step), cx = side ? 36 : back ? 40 : 44, foot = 60, hip = 42 + d, top = 24 + d, X = (u: number) => cx + e * u
    const skin = hex('#d3a888'), dim = hex('#a67860'), blush = hex('#e08c68'), black = hex('#231f28'), sheen = hex('#544c62'), copper = hex('#b8552e'), bright = hex('#ec9a62'), dusk = hex('#743020'), cloth = hex('#29302f'), green = hex('#1fa85a'), steel = hex('#dfe6e0')
    const leaf: Fill = (x, y) => { const k = wrap(y + Math.abs(x + 0.5 - cx) * 0.45, 5); return k < 1.1 ? dusk : k < 2.3 ? bright : x > cx + 3 ? lit(copper, 0.82) : copper }
    const braid = (q: Pixels, at: Pt[], i: number, wide = 2.6) => { const c = curve(at, 12); c.forEach(([x, y], k) => q.ellipse(x, y, wide / 2, wide / 2, wrap(k + i * 2, 6) < 2 ? sheen : black)) }
    const arm = (q: Pixels, at: [Pt, Pt, Pt], k: number, out: number) => {
      const [sh, el, ha] = at; limb(q, [sh, el], 6, lit(skin, k), 5); q.ellipse(sh[0], sh[1] - 1, 4.2, 3.6, lit(black, 1)); q.line(sh[0] - 3, sh[1] - 3, sh[0] + 2, sh[1] - 4, sheen)
      limb(q, [el, ha], 6.4, lit(copper, k), 5); const m: Pt = [(el[0] + ha[0]) / 2, (el[1] + ha[1]) / 2]; q.line(el[0] - 1, el[1], m[0] - 1, m[1], lit(bright, k), 2); q.ellipse(m[0] + 1, m[1] + 2, 1.5, 1, lit(dusk, k)); q.poly([[el[0] - 2, el[1] + 2], [el[0] + out * 5, el[1] - 6], [el[0] + 2, el[1] + 3]], lit(bright, k)); q.ellipse(ha[0], ha[1] + 1, 2.8, 2.8, lit(skin, k))
    }
    const sword = (q: Pixels, [x, y]: Pt, dir: number) => { const r = s * 0.5; bar(q, [x - dir * 5, y + 1.6], [x + dir * 2, y], 2.4, black); bar(q, [x + dir * 3, y - 0.5], [x + dir * 20, y - 5 + r], 2, steel, 0.9); bar(q, [x + dir * 2.6, y - 4], [x + dir * 3.4, y + 3], 2, bright) }
    const leg = (q: Pixels, a: Pt, knee: Pt, f: Pt, k: number) => { limb(q, [a, knee], 7.4, lit(cloth, k), 6); limb(q, [knee, [f[0], f[1] - 3]], 6, lit(hex('#4a3026'), k), 5); q.ellipse(knee[0], knee[1], 3.2, 3, lit(copper, k)); q.rect(knee[0] - 1, knee[1] - 2, 2, 1, lit(bright, k)); q.rect(f[0] - (side ? 3 : 4), f[1] - 3, side ? 9 : 7, 4, lit(hex('#4a3026'), k)); q.rect(f[0] - (side ? 3 : 4), f[1], side ? 9 : 7, 1, INK) }
    const gem = (q: Pixels, x: number, y: number, rx: number, ry: number) => { q.ellipse(x, y, rx + 1.3, ry + 1.3, bright); q.ellipse(x, y, rx, ry, (u, v) => (v < y - ry * 0.2 && u < x + 0.5 ? hex('#8ff0ac') : v > y + ry * 0.4 ? hex('#0d6a3c') : green)) }
    if (side) {
      const hx = cx + 4, hy = top - 9
      before(p, q => { const h: Pt = [cx + 19, top + 13 + s]; sword(q, h, 1); arm(q, [[cx + 3, top + 4], [cx + 9, top + 11], h], 0.76, -1) })
      before(p, q => leg(q, [cx + 1, hip], [cx + 4 - s * 4, hip + 8], [cx + 1 - s * 7, foot - (s > 0 ? 2 : 0)], 0.7)); before(p, q => leg(q, [cx - 1, hip], [cx + 3 + s * 4, hip + 8], [cx - 1 + s * 7, foot - (s < 0 ? 2 : 0)], 1))
      before(p, q => { q.poly([[cx - 6, top + 2], [cx - 1, top - 1], [cx + 5, top], [cx + 8, top + 6], [cx + 7, top + 12], [cx + 5, hip], [cx - 6, hip], [cx - 7, top + 10]], (x, y) => (x < cx - 2 ? cloth : wrap(y + (x - cx) * 0.4, 5) < 1.1 ? dusk : wrap(y + (x - cx) * 0.4, 5) < 2.3 ? bright : copper)); q.poly([[cx - 7, hip - 2], [cx + 6, hip - 2], [cx + 8 + s, hip + 6], [cx + 2, hip + 8], [cx - 3, hip + 5], [cx - 8 + s, hip + 7]], (x, y) => (y < hip ? bright : wrap(x, 4) < 1 ? dusk : copper)) })
      before(p, q => gem(q, cx + 7, top + 5, 1.8, 3.4))
      before(p, q => { for (let i = 0; i < 5; i++) braid(q, [[hx - 3 - i, hy - 3 + i], [cx - 4 - i * 1.1, top + 2], [cx - 5 - i * 1.2 - s, top + 11 + (i % 2) * 4]], i, 3) })
      before(p, q => {
        q.rect(hx - 4, hy + 5, 6, 5, dim); q.poly([[hx - 6, hy - 6], [hx + 5, hy - 7], [hx + 7, hy - 2], [hx + 7, hy], [hx + 10, hy + 3], [hx + 7, hy + 4], [hx + 7, hy + 6], [hx + 5, hy + 9], [hx, hy + 8], [hx - 5, hy + 4]], (x, y) => (y > hy + 4 && x < hx + 3 ? dim : skin))
        q.rect(hx + 3, hy - 1, 4, 2, WHITE); q.rect(hx + 5, hy - 1, 2, 2, hex('#2c4a38')); q.line(hx + 1, hy - 4, hx + 5, hy - 2, INK, 2); q.line(hx + 4, hy + 6, hx + 7, hy + 6, hex('#8c5646'))
        q.poly([[hx + 6, hy - 6], [hx + 2, hy - 10], [hx - 5, hy - 10], [hx - 10, hy - 5], [hx - 10, hy + 3], [hx - 6, hy + 7], [hx - 3, hy + 2], [hx - 2, hy - 4], [hx + 3, hy - 6]], (x, y) => (wrap(x * 0.4 + y, 4) < 1 ? sheen : black))
      })
      before(p, q => { q.poly([[hx - 1, hy + 4], [hx - 4, hy], [hx - 8, hy - 11], [hx + 1, hy - 3]], skin); q.line(hx - 5, hy - 5, hx - 2, hy + 1, blush, 2); q.rect(hx - 6, hy - 6, 3, 1, bright) }); before(p, q => braid(q, [[hx, hy + 2], [hx + 1, hy + 9], [hx + 2, hy + 18 - d]], 1, 2.4))
      before(p, q => arm(q, [[cx - 2, top + 4], [cx - 5 - s, top + 12], [cx + 1 - s * 3, top + 19]], 1, -1)); return
    }
    const hy = top - 9, hx = cx - e
    for (const u of [-1, 1]) { const m = u * s; before(p, q => leg(q, [cx + u * 4, hip], [cx + u * 6, hip + 8 - (m > 0 ? 2 : 0)], [cx + u * 7, foot - (m > 0 ? 3 : 0)], u < 0 ? 1 : 0.82)) }
    const armed = () => before(p, q => { const h: Pt = [X(-21), top + 16 + s]; sword(q, h, -e); arm(q, [[X(-9), top + 4], [X(-14), top + 11], h], 1, -e) }), other = () => before(p, q => arm(q, [[X(9), top + 4], [X(15), top + 11], [X(13 + s), top + 20]], 0.86, e))
    if (back) { armed(); other() }
    if (!back) before(p, q => { for (let i = 0; i < 4; i++) braid(q, [[hx + 5, hy - 4 + i], [hx + 9 + i, hy + 5], [hx + 9 + i * 1.5 - s * 0.5, top + 11 - i * 2]], i, 3) })
    before(p, q => {
      q.poly([[cx - 9, top + 2], [cx - 4, top - 1], [cx + 4, top - 1], [cx + 9, top + 2], [cx + 7, top + 10], [cx + 7, hip], [cx - 7, hip], [cx - 7, top + 10]], back ? slab(cloth, cx - 9, 18) : (x, y) => (Math.abs(x + 0.5 - cx) > 6.5 ? cloth : (leaf as (x: number, y: number) => RGB)(x, y)))
      if (back) { q.line(cx - 7, top + 2, cx + 5, hip - 4, copper, 2); q.line(cx + 6, top + 2, cx - 6, hip - 4, copper, 2) }
      q.poly([[cx - 8, hip - 2], [cx + 8, hip - 2], [cx + 9 + s, hip + 5], [cx + 4, hip + 8], [cx, hip + 5], [cx - 4, hip + 8], [cx - 9 + s, hip + 5]], (x, y) => (y < hip ? bright : wrap(x - cx, 4) < 1 ? dusk : copper))
    })
    if (back) { before(p, q => { for (const u of [-1, 1]) { q.poly([[hx + u * 6, hy + 3], [hx + u * 14, hy - 9], [hx + u * 5, hy - 3]], skin); q.line(hx + u * 7, hy, hx + u * 11, hy - 5, dim) } q.ellipse(hx, hy - 1, 8.5, 9.5, (x, y) => (wrap(y - Math.abs(x - hx) * 0.6, 4) < 1 ? sheen : black)) }); before(p, q => { for (let i = 0; i < 7; i++) { const u = i - 3; braid(q, [[hx + u * 2.2, hy], [hx + u * 2.8, top + 4], [hx + u * 2.7 - s, top + 15 - Math.abs(u) * 2]], i, 3) } }); return }
    before(p, q => { gem(q, cx - 3, top + 6, 2.8, 3.8) }); before(p, q => gem(q, cx + 3, top + 5, 1.2, 1.4))
    armed(); other()
    before(p, q => {
      q.poly([[hx - 5, hy + 1], [hx - 11, hy - 9], [hx - 5, hy - 5]], lit(skin, 0.95)); q.rect(hx - 3, hy + 7, 7, 4, dim); q.poly([[hx - 7, hy - 7], [hx + 7, hy - 7], [hx + 7, hy + 2], [hx + 4, hy + 7], [hx + 1, hy + 9], [hx - 2, hy + 9], [hx - 5, hy + 7], [hx - 7, hy + 2]], (x, y) => (x > hx + 3 || y > hy + 7 ? mix(skin, dim, 0.55) : skin))
      q.poly([[hx - 8, hy + 1], [hx - 8, hy - 7], [hx - 4, hy - 11], [hx + 4, hy - 11], [hx + 8, hy - 7], [hx + 8, hy + 2], [hx + 6, hy - 3], [hx + 3, hy - 6], [hx - 1, hy - 7], [hx - 5, hy - 5]], (x, y) => (wrap(y + Math.abs(x - hx + 2) * 0.7, 4) < 1 ? sheen : black))
      for (const u of [-1, 1]) { const x = hx + (u < 0 ? -5 : 2); q.rect(x, hy + 1, 4, 2, WHITE); q.rect(x + 1, hy + 1, 2, 2, hex('#2c4a38')); q.line(hx + u * 6 - 0.5, hy - 2, hx + u * 1.6 - 0.5, hy, INK, 1); q.line(hx + u * 6 - 0.5, hy - 1, hx + u * 2 - 0.5, hy + 0.6, INK, 1) } q.rect(hx, hy + 3, 1, 2, dim); q.rect(hx - 2, hy + 6, 4, 1, hex('#8c5646'))
    })
    before(p, q => { q.poly([[hx + 6, hy + 3], [hx + 15, hy - 11], [hx + 8, hy - 6]], skin); q.line(hx + 8, hy - 1, hx + 12, hy - 7, blush, 2); q.rect(hx + 10, hy - 5, 3, 1, bright) }); before(p, q => { braid(q, [[hx + 7, hy + 2], [hx + 8, hy + 9], [hx + 9, hy + 19 - d]], 1, 2.4); braid(q, [[hx - 7, hy], [hx - 7, hy + 7], [hx - 7, hy + 12]], 0, 2.2) })
  } },
} satisfies Record<string, Beast>
