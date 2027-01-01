import { type Fill, hex, lit, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, EMBER, FLAME, INK, legs, sink, slab, STEEL, WHITE } from './tools.ts'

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
/** A smooth way through some points, as so many more of them. */
const curve = (at: Pt[], n = 6): Pt[] => {
  const out: Pt[] = []
  for (let i = 0; i + 1 < at.length; i++) {
    const a = at[Math.max(0, i - 1)], b = at[i], c = at[i + 1], e = at[Math.min(at.length - 1, i + 2)]
    for (let k = 0; k < n; k++) { const t = k / n, f = (j: 0 | 1) => 0.5 * (2 * b[j] + (c[j] - a[j]) * t + (2 * a[j] - 5 * b[j] + 4 * c[j] - e[j]) * t * t + (3 * b[j] - a[j] - 3 * c[j] + e[j]) * t ** 3); out.push([f(0), f(1)]) }
  }
  return [...out, at[at.length - 1]]
}
/** A fan of quills about a point, `k` the way it opens, from one angle to another (0 is outward, 90 down); `tone` colors it by how far out it is. */
const fan = (p: Pixels, x: number, y: number, k: number, from: number, to: number, n: number, long: (i: number) => number, tone: (t: number, i: number) => RGB, sharp = 0.16) => {
  const turn = Math.PI * 2, a = (from / 360) * turn, span = ((to - from) / 360) * turn
  for (let v = 0; v < p.h; v++) for (let u = 0; u < p.w; u++) {
    const dx = (u + 0.5 - x) * k, dy = v + 0.5 - y, r = (((Math.atan2(dy, dx) - a) % turn) + turn) % turn
    if (r >= span) continue
    const at = (r / span) * n, i = Math.floor(at), f = at - i, d = Math.hypot(dx, dy), reach = long(i) * (1 - sharp * Math.abs(2 * f - 1) ** 1.6)
    if (d <= reach) { const c = tone(d / long(i), i); p.set(u, v, Math.min(f, 1 - f) * (span / n) * d < 0.5 ? lit(c, 0.72) : c) }
  }
}
/** A horn or tusk along a bend, thick at the root and sharp at the end, lit along one side. */
const horn = (p: Pixels, at: Pt[], wide: number, f: RGB, tip = lit(f, 1.5)) => {
  const c = curve(at, 7), n = c.length
  c.forEach((a, i) => { if (i) bar(p, c[i - 1], a, wide * (1 - (i - 1) / n) + 0.5, i > n * 0.66 ? tip : f, wide * (1 - i / n) + 0.5) })
  if (wide > 5) c.forEach((a, i) => { if (i && i < n * 0.66) { const o = wide * (1 - i / n) * 0.22; p.line(c[i - 1][0] - o, c[i - 1][1] - o, a[0] - o, a[1] - o, lit(f, 1.25)) } })
}

export const RIVALSOFIXALAN = {
  /** An owl of fire: a dark violet body and face, burning eyes under a blazing crest, two great round wings held high, banded from violet through red to bright gold at the tips, and a tail that fans out over the ground like a skirt of flame. */
  rekindlingPhoenix: { w: 92, h: 68, body: 43, flies: true, glow: 0.35, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = 46, d = sink(step), turn = [0, -9, 2, 15][step % 4]
    const night = hex('#2e1a40'), plum = hex('#54245a'), wine = hex('#8e2544'), red = hex('#dc431f'), pale = hex('#fff1a6')
    const wing = (t: number, i: number): RGB => (t < 0.3 ? night : t < 0.36 ? plum : t < 0.46 ? night : t < 0.53 ? plum : t < 0.6 ? wine : t < 0.71 ? red : t < 0.76 ? wine : t < 0.86 ? EMBER : t > 0.95 && (i + step) % 2 ? pale : FLAME)
    const skirt = (t: number, i: number): RGB => (t < 0.35 ? plum : t < 0.5 ? wine : t < 0.68 ? red : t < 0.84 ? EMBER : (i + step) % 3 ? FLAME : pale)
    const body: Fill = (x, y) => (x + y * 0.5 < 54 + d ? hex('#45285e') : x + y * 0.5 > 70 + d ? hex('#201029') : night)
    const dim = (f: (t: number, i: number) => RGB) => (t: number, i: number) => lit(f(t, i), 0.74)
    const flame = (q: Pixels, x: number, y: number, r: number, lean: number) => {
      for (const [f, k] of [[EMBER, 1], [FLAME, 0.72], [pale, 0.42]] as [RGB, number][]) for (let i = 0; i < 9; i++) { const a = Math.PI * (1.08 - (i / 8) * 1.16), long = r * k * (1.25 + 0.3 * Math.sin(i * 2.3 + step * 1.7)); bar(q, [x + Math.cos(a) * r * 0.3, y], [x + Math.cos(a) * long * 0.95 + lean * k, y - Math.sin(a) * long - 1], 4.5 * k + 1, f, 1) }
    }
    const plumes = (q: Pixels, x: number, y0: number, y1: number, wide: number) => { for (let y = y0; y < y1; y += 4) for (let u = -wide; u <= wide; u += 4) { const o = ((y - y0) / 4) % 2 ? 2 : 0; q.line(x + u + o - 1, y, x + u + o, y + 1, wine); q.line(x + u + o, y + 1, x + u + o + 1, y, wine) } }
    if (side) {
      const hx = cx + 13, hy = 21 + d
      fan(p, cx + 5, 33 + d, 1, -112 - turn, -32 - turn, 7, () => 26, dim(wing))
      fan(p, cx - 7, 42 + d, -1, 12 + d * 3, 98, 8, i => 24 - Math.abs(i - 4) * 0.6, skirt)
      before(p, q => { for (const u of [0, 5]) { limb(q, [[cx + u - 1, 44 + d], [cx + u + 2, 50 + d + (step % 2 ? u / 3 : 0)]], 2.4, EMBER); for (const v of [0, 2, 4]) q.line(cx + u + 1, 50 + d, cx + u + v, 53 + d, FLAME) } })
      before(p, q => { q.poly([[hx - 4, hy], [hx + 5, hy + 5], [cx + 15, 33 + d], [cx + 8, 43 + d], [cx - 6, 49 + d], [cx - 12, 46 + d], [cx - 6, 36 + d], [cx + 4, 25 + d]], (x, y) => (x - y * 0.6 < 21 ? hex('#45285e') : night)); q.poly([[cx + 13, 28 + d], [cx + 16, 33 + d], [cx + 9, 41 + d], [cx + 10, 34 + d]], red); q.poly([[cx + 14, 30 + d], [cx + 15, 33 + d], [cx + 11, 37 + d]], EMBER) })
      for (const [x, y] of [[cx + 7, 31], [cx + 3, 36], [cx + 8, 37], [cx - 2, 41], [cx + 3, 42], [cx - 6, 45]]) { p.line(x - 1, y + d, x, y + 1 + d, wine); p.line(x, y + 1 + d, x + 1, y + d, wine) }
      before(p, q => fan(q, cx, 34 + d, -1, -98 - turn, 18 - turn, 11, i => 31 - Math.max(0, i - 7) * 2, wing))
      before(p, q => { flame(q, hx - 1, hy - 1, 9, -5); q.ellipse(hx + 1, hy, 6.5, 6.5, night); q.poly([[hx + 6, hy - 1], [hx + 10, hy + 1], [hx + 9, hy + 5], [hx + 6, hy + 3]], hex('#e79a3a')) })
      p.line(hx, hy - 5, hx + 6, hy - 2, EMBER); p.line(hx - 3, hy - 3, hx - 3, hy + 3, plum, 1); p.rect(hx + 2, hy - 1, 3, 3, red); p.rect(hx + 3, hy - 1, 2, 2, pale); p.rect(hx + 2, hy - 1, 1, 1, night)
      return
    }
    const hy = 21 + d, wings = (q: Pixels) => { for (const k of [-1, 1]) fan(q, cx + k * 8, 35 + d, k, -88 - turn, 34 - turn, 11, i => 32 - (i === 0 ? 2 : 0) - Math.max(0, i - 7) * 2, wing) }
    const tail = (q: Pixels) => fan(q, cx, 42 + d, 1, 22 - d * 4, 158 + d * 4, 11, i => 24 - Math.abs(i - 5) * 0.5, skirt)
    if (!back) { wings(p); before(p, tail) }
    before(p, q => q.poly([[cx - 4, 24 + d], [cx + 4, 24 + d], [cx + 9, 30 + d], [cx + 8, 39 + d], [cx + 5, 49 + d], [cx, 53 + d], [cx - 5, 49 + d], [cx - 8, 39 + d], [cx - 9, 30 + d]], body))
    plumes(p, cx, 32 + d, 49 + d, 4)
    if (back) { before(p, wings); before(p, tail); before(p, q => q.poly([[cx - 5, 27 + d], [cx + 5, 27 + d], [cx + 6, 35 + d], [cx + 3, 46 + d], [cx, 50 + d], [cx - 3, 46 + d], [cx - 6, 35 + d]], night)); plumes(p, cx, 31 + d, 46 + d, 2) }
    else {
      p.poly([[cx - 3, 27 + d], [cx + 3, 27 + d], [cx + 2, 34 + d], [cx, 39 + d], [cx - 2, 34 + d]], red); p.poly([[cx - 1, 27 + d], [cx + 2, 27 + d], [cx + 0.5, 35 + d]], EMBER)
      for (const k of [-1, 1]) before(p, q => { const y = 47 + d + (step === (k > 0 ? 1 : 3) ? 2 : 0); q.rect(cx + k * 4 - 1, y - 2, 3, 3, EMBER); for (const u of [-2, 0, 2]) q.line(cx + k * 4 + u * 0.5, y, cx + k * 4 + u, y + 3, FLAME) })
    }
    before(p, q => { flame(q, cx, hy - 2, 8.5, 0); if (back) { q.ellipse(cx, hy, 6, 5, EMBER); for (let i = 0; i < 5; i++) { const x = cx - 6 + i * 3; bar(q, [x, hy], [x + Math.sin(i + step) * 1, hy + 8 - Math.abs(i - 2)], 3.5, i % 2 ? EMBER : FLAME, 1) } return } q.ellipse(cx - 3.4, hy, 5, 5.6, night); q.ellipse(cx + 3.4, hy, 5, 5.6, night); q.poly([[cx - 6, hy + 3], [cx + 6, hy + 3], [cx + 1, hy + 9], [cx - 1, hy + 9]], night) })
    if (back) return
    for (const k of [-1, 1]) { p.line(cx - 0.5 + k, hy - 1, cx - 0.5 + k * 6, hy - 4, EMBER); p.line(cx - 0.5 + k * 7, hy + 2, cx - 0.5 + k * 3, hy + 6, plum); const x = k < 0 ? cx - 6 : cx + 2; p.rect(x, hy - 1, 4, 4, red); p.rect(x + 1, hy - 1, 2, 3, FLAME); p.rect(x + 1, hy, 2, 1, WHITE); p.set(k < 0 ? x : x + 3, hy - 1, night); p.set(k < 0 ? x : x + 3, hy + 2, night) }
    p.poly([[cx - 2, hy + 2], [cx + 2, hy + 2], [cx, hy + 7]], hex('#e79a3a')); p.rect(cx, hy + 3, 1, 2, lit(hex('#e79a3a'), 0.6))
  }, spark(p, _view, step) {
    for (let i = 0; i < 9; i++) { const x = 8 + ((i * 37 + step * 3) % 76), y = 62 - ((i * 23 + step * 7) % 34); if (!p.solid(x, y)) { p.set(x, y, i % 2 ? FLAME : EMBER); if (i % 3 === 0) p.set(x, y - 1, hex('#fff1a6')) } }
  } },

  /** The greatest of all the tyrants: deep green, a rose stripe edged in cream from the nose to the tip of the tail, yellow feathers at the nape, elbows and thighs, black horns over eye and nose, arms far too small, and jaws wide open. */
  ghaltaPrimalHunger: { w: 108, h: 70, body: 40, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = 54, s = legs(step), d = sink(step), w = [0, 2, 0, -2][step % 4], foot = 68
    const green = hex('#47765a'), deep = hex('#2b4a3c'), moss = hex('#6d9c72'), rose = hex('#b04c66'), cream = hex('#e6e0a8'), gold = hex('#e6b32f'), black = hex('#2c2628'), maw = hex('#8c2338'), tongue = hex('#e07a80'), claw = hex('#d8cfae')
    const hide = (x: number, y: number, rx: number, ry: number, f = green): Fill => { const b = ball(f, x, y, rx, ry) as (u: number, v: number) => RGB; return (u, v) => { const c = b(u, v); return (u * 7 + v * 5) % 23 === 0 ? lit(c, 0.8) : c } }
    const stripe = (q: Pixels, at: Pt[], wide: number, end = wide) => { const c = curve(at, 6); limb(q, c, wide, cream, end); limb(q, c, wide * 0.52, rose, end * 0.5) }
    const tuft = (q: Pixels, x: number, y: number, a: number, n: number, long: number) => { for (let i = 0; i < n; i++) { const b = ((a + (i - (n - 1) / 2) * 22) * Math.PI) / 180; bar(q, [x + (i - (n - 1) / 2) * 1.4, y], [x + Math.cos(b) * (long + (i % 2)), y + Math.sin(b) * (long + (i % 2))], 2.8, i % 2 ? lit(gold, 0.78) : gold, 1) } }
    const toes = (q: Pixels, x: number, y: number, f: RGB, k: number) => { q.poly([[x - 5, y], [x - 4, y - 5], [x + 4, y - 5], [x + 6 + k * 3, y - 2], [x + 6 + k * 3, y]], f); for (const u of [-4, 0, 4]) q.rect(x + u + k * 4, y - 2, 2, 2, claw) }
    const teeth = (q: Pixels, from: Pt, to: Pt, n: number, long: number) => { for (let i = 0; i < n; i++) { const t = (i + 0.5) / n, x = from[0] + (to[0] - from[0]) * t, y = from[1] + (to[1] - from[1]) * t; q.poly([[x - 1.4, y], [x + 1.4, y], [x, y + long]], WHITE) } }
    if (side) {
      const jaw = [0, 2, 1, 3][step % 4], hx = 80, hy = 20 + d
      const leg = (q: Pixels, k: number, f: RGB) => { const up = k > 0 && step % 2 ? 2 : 0, x = 48 + k * 9; limb(q, [[46, 37 + d], [51 + k * 5, 49 + d - up], [x - 4, 57 - up], [x - 1, 64 - up]], 17, hide(48, 46, 12, 16, f), 7); toes(q, x, foot - up, f, 1); tuft(q, 42 + k * 2, 47 + d - up, 150, 4, 8) }
      leg(p, s === 0 ? -0.7 : -s, deep)
      before(p, q => { limb(q, curve([[50, 32 + d], [34, 29 + d], [20, 20 - w * 0.5], [10, 11 - w], [4, 5 - w]], 6), 23, hide(28, 24, 26, 16), 3); limb(q, [[48, 33 + d], [66, 32 + d]], 27, hide(54, 33 + d, 22, 14), 20); limb(q, [[65, 31 + d], [77, 22 + d]], 19, hide(70, 28 + d, 14, 14), 16) })
      p.ellipse(62, 41 + d, 9, 3.4, (x, y) => (p.solid(x, y) && y < 43 + d ? moss : null))
      stripe(p, [[5, 5 - w], [11, 11 - w], [21, 16 - w * 0.5], [35, 22 + d], [50, 22 + d], [63, 21 + d], [72, 15 + d]], 3, 7)
      before(p, q => { limb(q, [[72, 36 + d], [77, 42 + d - s], [75, 47 + d - s]], 4.6, green, 2.6); for (const u of [0, 2]) q.line(74 + u, 47 + d - s, 76 + u, 50 + d - s, claw) }); before(p, q => tuft(q, 71, 38 + d, 125, 3, 7))
      before(p, q => leg(q, s === 0 ? 0.7 : s, green))
      // The head: the lower jaw hangs and snaps, the upper one wears the horns.
      before(p, q => { q.poly([[hx - 6, hy + 2], [hx + 4, hy + 2], [hx + 22, hy + 3], [hx + 17, hy + 12 + jaw], [hx, hy + 10]], maw); q.poly([[hx + 2, hy + 8], [hx + 15, hy + 9 + jaw], [hx + 9, hy + 11 + jaw], [hx, hy + 10]], tongue); teeth(q, [hx + 7, hy + 11 + jaw * 0.6], [hx + 18, hy + 14 + jaw], 4, -5); q.poly([[hx - 7, hy + 3], [hx, hy + 6], [hx + 6, hy + 11 + jaw * 0.6], [hx + 19, hy + 13 + jaw], [hx + 20, hy + 16 + jaw], [hx + 15, hy + 18 + jaw], [hx + 3, hy + 16 + jaw * 0.6], [hx - 6, hy + 11]], hide(hx + 4, hy + 9, 13, 8)) })
      before(p, q => { tuft(q, hx - 7, hy - 3, 215, 5, 12); tuft(q, hx - 7, hy + 12, 115, 3, 6) })
      before(p, q => { for (const [x, y, u, v] of [[-3, -6, -6, -14], [2, -7, 0, -16], [7, -6, 8, -13], [17, -4, 15, -11], [22, -1, 23, -9]]) horn(q, [[hx + x, hy + y + 1], [hx + (x + u) / 2 - 1, hy + (y + v) / 2], [hx + u, hy + v]], 4, black, hex('#6a5f5a')) })
      before(p, q => { teeth(q, [hx + 5, hy + 4], [hx + 24, hy + 5], 6, 4); q.poly([[hx - 8, hy + 5], [hx - 8, hy - 3], [hx - 2, hy - 8], [hx + 7, hy - 8], [hx + 15, hy - 5], [hx + 23, hy - 3], [hx + 25, hy + 1], [hx + 24, hy + 5], [hx + 13, hy + 4], [hx + 4, hy + 5], [hx - 1, hy + 9]], hide(hx + 6, hy, 17, 8)) })
      p.poly([[hx - 7, hy - 2], [hx, hy - 7], [hx + 8, hy - 7], [hx + 17, hy - 4], [hx + 22, hy - 2], [hx + 20, hy], [hx + 9, hy - 3], [hx, hy - 2], [hx - 7, hy + 3]], cream); p.poly([[hx - 7, hy], [hx, hy - 5], [hx + 8, hy - 5], [hx + 17, hy - 2], [hx + 9, hy - 4], [hx, hy - 3], [hx - 7, hy + 1]], rose); p.line(hx - 6, hy - 1, hx + 1, hy - 5, rose, 2); p.line(hx + 1, hy - 5, hx + 16, hy - 3, rose, 1)
      p.rect(hx + 5, hy - 2, 4, 3, INK); p.rect(hx + 6, hy - 1, 2, 2, FLAME); p.set(hx + 7, hy - 1, INK); p.rect(hx + 22, hy, 1, 1, INK)
      return
    }
    const feet = (q: Pixels) => { for (const k of [-1, 1]) { const up = s * k > 0 ? 3 : 0, f = k < 0 ? green : lit(green, 0.86); before(q, r => { limb(r, [[cx + k * 13, 42 + d], [cx + k * 18, 51 + d - up], [cx + k * 15, 63 - up]], 17, hide(cx + k * 15, 48, 13, 15, f), 8); const x = cx + k * 15, y = foot - up; r.poly([[x - 7, y], [x - 5, y - 5], [x + 5, y - 5], [x + 7, y]], f); if (!back) for (const u of [-6, -1, 4]) r.rect(x + u, y - 2, 2, 2, claw) }); before(q, r => tuft(r, cx + k * 23, 48 + d - up, k > 0 ? 40 : 140, 3, 6)) } }
    const hx = cx, hy = (back ? 16 : 17) + d
    if (back) {
      // From behind: the horned crown over the shoulders, and the tail coming down toward whoever follows.
      before(p, q => { for (const k of [-1, 1]) { horn(q, [[hx + k * 5, hy - 5], [hx + k * 8, hy - 9], [hx + k * 7, hy - 14]], 4, black, hex('#6a5f5a')); horn(q, [[hx + k * 9, hy - 2], [hx + k * 13, hy - 5], [hx + k * 14, hy - 10]], 4, black, hex('#6a5f5a')) } q.poly([[hx - 10, hy + 8], [hx - 11, hy], [hx - 7, hy - 7], [hx + 7, hy - 7], [hx + 11, hy], [hx + 10, hy + 8]], hide(hx, hy, 12, 10)) })
      before(p, q => { for (const k of [-1, 1]) tuft(q, hx + k * 10, hy + 7, k > 0 ? -15 : 195, 4, 9) })
      before(p, q => { limb(q, [[cx, 24 + d], [cx, 40 + d]], 25, hide(cx, 35, 18, 18), 32) })
      feet(p)
      before(p, q => { limb(q, curve([[cx, 42 + d], [cx - 3, 53 + d], [cx - 15 + w, 60], [cx - 31 + w, 61], [cx - 42 + w * 2, 54]], 7), 22, hide(cx - 12, 52, 24, 13), 3) })
      stripe(p, [[hx, hy - 6], [hx, hy + 6], [cx, 34 + d], [cx, 44 + d], [cx - 4, 51 + d], [cx - 16 + w, 57], [cx - 31 + w, 59.5], [cx - 41 + w * 2, 54]], 8, 2)
      before(p, q => { tuft(q, hx, hy + 11, 90, 5, 8) })
      return
    }
    before(p, q => { limb(q, curve([[cx + 6, 38 + d], [cx + 24, 34 + d], [cx + 37 + w, 23], [cx + 46 + w, 9]], 7), 21, hide(cx + 22, 32, 24, 14, lit(green, 0.86)), 3) }); stripe(p, [[cx + 20, 28 + d], [cx + 30 + w, 22], [cx + 39 + w, 15], [cx + 45 + w, 9]], 5, 2)
    feet(p)
    before(p, q => { q.ellipse(cx, 41 + d, 17, 17, hide(cx, 41, 17, 17)); q.ellipse(cx, 46 + d, 11, 11, moss); for (let y = 49; y < 57; y += 3) q.rect(cx - 8 + (y - 49) * 0.4, y + d, 16 - (y - 49) * 0.8, 1, lit(moss, 0.78)) })
    for (const k of [-1, 1]) { before(p, q => { limb(q, [[cx + k * 14, 40 + d], [cx + k * 17, 46 + d - s * k], [cx + k * 12, 50 + d - s * k]], 4.6, green, 2.8); for (const u of [0, 2]) q.line(cx + k * (11 - u), 50 + d - s * k, cx + k * (10 - u), 53 + d - s * k, claw) }); before(p, q => tuft(q, cx + k * 16, 40 + d, k > 0 ? 50 : 130, 3, 7)) }
    before(p, q => { for (const k of [-1, 1]) { tuft(q, hx + k * 9, hy + 2, k > 0 ? -18 : 198, 6, 12); tuft(q, hx + k * 10, hy + 14, k > 0 ? 20 : 160, 4, 8) } })
    const jaw = [0, 2, 1, 3][step % 4]
    before(p, q => { q.poly([[hx - 10, hy + 9], [hx + 10, hy + 9], [hx + 10, hy + 19 + jaw], [hx + 6, hy + 24 + jaw], [hx - 6, hy + 24 + jaw], [hx - 10, hy + 19 + jaw]], hide(hx, hy + 17, 11, 9)); q.poly([[hx - 8, hy + 9], [hx + 8, hy + 9], [hx + 7, hy + 20 + jaw], [hx - 7, hy + 20 + jaw]], maw); q.ellipse(hx, hy + 18 + jaw, 4, 3.4, tongue); q.rect(hx, hy + 16 + jaw, 1, 4, lit(tongue, 0.8)); teeth(q, [hx - 8, hy + 21 + jaw], [hx + 8, hy + 21 + jaw], 5, -4) })
    before(p, q => { for (const k of [-1, 1]) { horn(q, [[hx + k * 7, hy - 5], [hx + k * 10, hy - 9], [hx + k * 9, hy - 14]], 5, black, hex('#6a5f5a')); horn(q, [[hx + k * 11, hy - 1], [hx + k * 15, hy - 4], [hx + k * 16, hy - 9]], 4, black, hex('#6a5f5a')) } })
    before(p, q => { teeth(q, [hx - 9, hy + 11], [hx + 9, hy + 11], 6, 5); q.poly([[hx - 12, hy + 5], [hx - 12, hy - 2], [hx - 7, hy - 7], [hx + 7, hy - 7], [hx + 12, hy - 2], [hx + 12, hy + 5], [hx + 10, hy + 12], [hx + 4, hy + 13], [hx - 4, hy + 13], [hx - 10, hy + 12]], hide(hx, hy + 2, 13, 11)) })
    p.poly([[hx - 5, hy - 7], [hx + 5, hy - 7], [hx + 4, hy + 2], [hx + 5, hy + 8], [hx - 5, hy + 8], [hx - 4, hy + 2]], cream); p.poly([[hx - 3, hy - 7], [hx + 3, hy - 7], [hx + 2, hy + 2], [hx + 3, hy + 8], [hx - 3, hy + 8], [hx - 2, hy + 2]], rose)
    before(p, q => { for (const k of [-1, 1]) horn(q, [[hx + k * 9, hy + 9], [hx + k * 12, hy + 8], [hx + k * 14, hy + 4]], 3, black, hex('#6a5f5a')) })
    for (const k of [-1, 1]) { const x = k < 0 ? hx - 10 : hx + 6; p.rect(x, hy - 1, 4, 1, INK); p.rect(x, hy, 4, 3, FLAME); p.rect(k < 0 ? x + 2 : x + 1, hy, 1, 3, INK); p.set(k < 0 ? x : x + 3, hy + 2, INK); p.line(hx + k * 11 - 0.5, hy - 3, hx + k * 5 - 0.5, hy - 1, deep, 1); p.rect(hx + k * 7 - 0.5, hy + 9, 2, 1, INK) }
  } },

  /** A walking hill of horns: two great ones curving up like a gate, one more from the snout, tusks from the jaw, a mane of golden quills standing out all about them, and a tail like a pincushion held up behind. */
  tetzimocPrimalDeath: { w: 104, h: 74, body: 41, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = 52, e = back ? -1 : 1, s = legs(step), d = sink(step), w = [0, 1.6, 0, -1.6][step % 4]
    const hide = hex('#7b7463'), dark = hex('#4b453f'), brown = hex('#9a673f'), tip = hex('#e0b57c'), root = hex('#5c4232'), gold = hex('#e2a932'), pale = hex('#f8de86'), umber = hex('#8f5f26'), moss = hex('#55804c'), maw = hex('#b8323c'), nail = hex('#3a3230')
    const skin = (x: number, y: number, rx: number, ry: number, f = hide): Fill => { const b = ball(f, x, y, rx, ry) as (u: number, v: number) => RGB; return (u, v) => { const c = b(u, v), t = (u * 5 + v * 11 + Math.floor(u / 7) * 3) % 31; return t < 2 ? lit(c, 0.76) : t === 9 ? lit(c, 1.14) : c } }
    const quills = (q: Pixels, x: number, y: number, from: number, to: number, n: number, inner: number, long: number, sway = 0) => { for (const row of [0, 1]) for (let i = row; i < n; i += 2) { const a = ((from + ((to - from) * i) / (n - 1) + sway * ((i % 3) - 1)) * Math.PI) / 180, r = long * (row ? 0.84 : 1) * (0.9 + 0.1 * Math.sin(i * 2.7)), c = Math.cos(a), v = Math.sin(a); bar(q, [x + c * inner, y + v * inner], [x + c * r, y + v * r], 2.8, row ? gold : umber, 1); bar(q, [x + c * r * 0.72, y + v * r * 0.72], [x + c * r, y + v * r], 1.6, pale, 1) } }
    const club = (q: Pixels, at: Pt[], x: number, y: number) => { limb(q, curve(at, 6), 11, skin(x, y + 6, 12, 14), 7); quills(q, x, y + 4, -150, -22, 13, 4, 18.5, step % 2 ? 6 : 0); q.ellipse(x, y + 4, 6.4, 8, ball(root, x, y + 4, 6.4, 8)); for (const [u, v] of [[-3, 2], [1, 0], [3, 5], [-1, 7], [-2, -3], [2, -4]]) bar(q, [x + u, y + 4 + v], [x + u * 2.1, y + v - 1], 2.2, v > 1 ? gold : umber, 1) }
    const leg = (q: Pixels, at: Pt[], f: RGB, wide: number) => { const [x, y] = at[at.length - 1]; limb(q, at, wide, skin(x, y - 10, wide, 16, f), wide * 0.82); q.poly([[x - wide * 0.5, y + 4], [x - wide * 0.45, y - 1], [x + wide * 0.45, y - 1], [x + wide * 0.56, y + 4]], f); for (let i = -1; i < 2; i++) q.rect(x + i * wide * 0.33 - 1, y + 2, 3, 2, nail) }
    const frill = (q: Pixels, x: number, y: number, k: number) => { for (let i = 0; i < 4; i++) bar(q, [x, y + i * 3], [x + k * (5 - (i % 2)), y + i * 3 + 3], 2.6, i % 2 ? moss : gold, 1) }
    if (side) {
      const hx = 76, hy = 45 + d, gape = [0, 1, 1, 2][step % 4]
      for (const [x, k] of [[26, -s], [62, s]]) leg(p, [[x + 2, 46 + d], [x + 1 + k * 2, 57], [x + k * 5, 68 - (k > 0 ? 2 : 0)]], dark, 12)
      before(p, q => club(q, [[24, 42 + d], [12, 38 + d], [11, 26 + w]], 16.5, 19 + w))
      before(p, q => quills(q, 54, 40 + d, -172, -50, 21, 14, 34, step % 2 ? 2 : 0))
      before(p, q => { q.ellipse(40, 43 + d, 24, 14.5, skin(40, 43 + d, 24, 15)); q.ellipse(58, 42 + d, 17, 15, skin(54, 42 + d, 24, 16)) })
      for (let i = 0; i < 7; i++) before(p, q => q.poly([[20 + i * 5, 34 + d - Math.sin(i * 0.5) * 5], [25 + i * 5, 33 + d - Math.sin(i * 0.5) * 5], [18 + i * 5, 26 + d - Math.sin(i * 0.5) * 6]], i % 2 ? brown : root))
      for (const [x, k] of [[20, s], [55, -s]]) before(p, q => { leg(q, [[x + 2, 47 + d], [x + k * 2, 58], [x + k * 5, 68 - (k > 0 ? 2 : 0)]], hide, 14); frill(q, x - 5, 50 + d, -1) })
      before(p, q => horn(q, [[hx - 1, hy - 9], [hx + 9, hy - 16], [hx + 13, hy - 27], [hx + 8, hy - 36]], 7, root, brown))
      before(p, q => quills(q, hx - 7, hy - 1, -230, -75, 15, 5, 20, step % 2 ? 3 : 0))
      before(p, q => { q.poly([[hx - 7, hy + 4], [hx + 14, hy + 5], [hx + 12, hy + 13 + gape], [hx - 2, hy + 12]], maw); for (const u of [4, 8]) q.poly([[hx + u, hy + 12 + gape], [hx + u + 3, hy + 12 + gape], [hx + u + 1, hy + 8 + gape]], WHITE); q.poly([[hx - 8, hy + 5], [hx, hy + 11 + gape], [hx + 13, hy + 11 + gape], [hx + 12, hy + 15 + gape], [hx + 2, hy + 17 + gape], [hx - 8, hy + 13]], skin(hx, hy + 11, 13, 7)) })
      before(p, q => horn(q, [[hx + 5, hy + 15 + gape], [hx + 15, hy + 17 + gape], [hx + 21, hy + 10 + gape]], 5, brown, tip))
      before(p, q => { q.poly([[hx - 10, hy + 6], [hx - 9, hy - 7], [hx - 2, hy - 11], [hx + 6, hy - 8], [hx + 14, hy - 2], [hx + 17, hy + 3], [hx + 14, hy + 7], [hx + 4, hy + 6], [hx - 3, hy + 9]], skin(hx + 2, hy, 15, 11)); for (const u of [3, 7, 11]) q.poly([[hx + u, hy + 6], [hx + u + 2, hy + 6], [hx + u + 1, hy + 9]], WHITE) })
      before(p, q => { horn(q, [[hx + 12, hy], [hx + 22, hy - 4], [hx + 24, hy - 12], [hx + 19, hy - 19]], 7, brown, tip); horn(q, [[hx - 5, hy + 3], [hx - 13, hy + 6], [hx - 19, hy + 2]], 5, brown, tip) })
      before(p, q => horn(q, [[hx - 5, hy - 7], [hx + 3, hy - 16], [hx + 5, hy - 28], [hx - 3, hy - 38]], 9, brown, tip)); before(p, q => horn(q, [[hx + 2, hy - 8], [hx + 7, hy - 12], [hx + 7, hy - 17]], 4, brown, tip))
      p.rect(hx + 3, hy - 4, 5, 3, INK); p.rect(hx + 5, hy - 3, 2, 2, EMBER); p.line(hx + 2, hy - 5, hx + 8, hy - 3, dark)
      return
    }
    const X = (u: number) => cx + e * u, rear = (q: Pixels) => { for (const k of [-1, 1]) leg(q, [[cx + k * 13, 46 + d], [cx + k * 15, 58], [cx + k * 15, 67 - (s * k < 0 ? 2 : 0)]], back ? hide : dark, back ? 15 : 11) }
    const fore = (q: Pixels) => { for (const k of [-1, 1]) before(q, r => { leg(r, [[cx + k * 20, 40 + d], [cx + k * 29, 50 + d], [cx + k * 27, 68 - (s * k > 0 ? 3 : 0)]], back ? dark : k < 0 ? hide : lit(hide, 0.88), 14); frill(r, cx + k * 33, 48 + d, k) }) }
    const gate = (q: Pixels, y: number) => { for (const k of [-1, 1]) horn(q, [[cx + k * 7, y], [cx + k * 19, y - 7], [cx + k * 23, y - 20], [cx + k * 14, y - 32]], 9, brown, tip) }
    if (back) {
      before(p, q => gate(q, 36 + d)); fore(p); before(p, q => quills(q, cx, 42 + d, -172, -8, 27, 12, 33, step % 2 ? 2 : 0))
      before(p, q => q.ellipse(cx, 44 + d, 23, 15, skin(cx, 44 + d, 23, 16)))
      for (let i = 0; i < 4; i++) before(p, q => { const y = 31 + i * 5 + d; for (const k of [-1, 0, 1]) q.poly([[cx + k * 10 - 3, y + 5 + Math.abs(k) * 2], [cx + k * 10 + 3, y + 5 + Math.abs(k) * 2], [cx + k * 11, y - 2 + Math.abs(k) * 2]], (i + k) % 2 ? brown : root) })
      before(p, rear); before(p, q => club(q, [[cx, 54 + d], [X(-12), 58 + d], [X(-30), 52 + d], [X(-36), 38 + w]], X(-36), 31 + w))
      return
    }
    before(p, q => club(q, [[X(-16), 44 + d], [X(-30), 42 + d], [X(-37), 30 + w]], X(-35.5), 21 + w)); rear(p)
    before(p, q => quills(q, cx, 42 + d, -178, -2, 31, 12, 36, step % 2 ? 2 : 0))
    before(p, q => q.ellipse(cx, 42 + d, 24, 13, skin(cx, 42 + d, 24, 14))); fore(p)
    const hy = 46 + d, gape = [0, 1, 1, 2][step % 4]
    before(p, q => quills(q, cx, hy, -200, 20, 21, 8, 21, step % 2 ? 3 : 0))
    before(p, q => gate(q, hy - 9))
    for (const [u, v, x, y] of [[-5, -8, -9, -21], [5, -8, 9, -21], [0, -8, 0, -25]]) before(p, q => horn(q, [[cx + u, hy + v], [cx + x * 0.9, hy + (v + y) / 2], [cx + x, hy + y]], 5, root, brown))
    before(p, q => { q.poly([[cx - 9, hy + 6], [cx + 9, hy + 6], [cx + 8, hy + 15 + gape], [cx + 4, hy + 18 + gape], [cx - 4, hy + 18 + gape], [cx - 8, hy + 15 + gape]], skin(cx, hy + 12, 10, 8)); q.poly([[cx - 7, hy + 6], [cx + 7, hy + 6], [cx + 6, hy + 14 + gape], [cx - 6, hy + 14 + gape]], maw); q.ellipse(cx, hy + 13 + gape, 3, 2, hex('#e88488')); for (const u of [-5, 4]) q.poly([[cx + u - 1, hy + 15 + gape], [cx + u + 2, hy + 15 + gape], [cx + u + 0.5, hy + 11 + gape]], WHITE) })
    for (const k of [-1, 1]) before(p, q => horn(q, [[cx + k * 7, hy + 14 + gape], [cx + k * 15, hy + 15 + gape], [cx + k * 19, hy + 7 + gape]], 5, brown, tip))
    before(p, q => { q.poly([[cx - 13, hy], [cx - 11, hy - 8], [cx - 4, hy - 11], [cx + 4, hy - 11], [cx + 11, hy - 8], [cx + 13, hy], [cx + 8, hy + 6], [cx + 6, hy + 9], [cx - 6, hy + 9], [cx - 8, hy + 6]], skin(cx, hy - 1, 14, 11)); for (const u of [-5, -2, 2, 5]) q.poly([[cx + u - 1, hy + 9], [cx + u + 1, hy + 9], [cx + u, hy + 12]], WHITE) })
    for (const k of [-1, 1]) before(p, q => horn(q, [[cx + k * 11, hy - 1], [cx + k * 19, hy + 1], [cx + k * 25, hy - 4]], 5, brown, tip))
    for (const k of [-1, 1]) { const x = k < 0 ? cx - 10 : cx + 5; p.rect(x, hy - 3, 5, 3, INK); p.rect(x + (k < 0 ? 2 : 1), hy - 2, 2, 2, EMBER); p.line(cx + k * 11 - 0.5, hy - 5, cx + k * 5 - 0.5, hy - 3, dark, 1) }
    before(p, q => horn(q, [[cx, hy + 6], [cx - 1, hy - 2], [cx - 5, hy - 9], [cx - 12, hy - 13]], 8, brown, tip))
    for (const k of [-1, 1]) p.rect(cx - 0.5 + k * 5, hy + 6, 1, 1, INK)
  } },

  /** The first of the vampires and the gentlest: black hair in long waves on a wind nobody else feels, a white ruff, a sash of white and gold over golden armor with a black rose at the shoulder, dark gloves, and a long curved blade held low. */
  elendaTheDuskRose: { w: 78, h: 60, body: 43, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = side ? 38 : back ? 38 : 40, e = back ? -1 : 1, foot = 58, s = legs(step), d = sink(step), w = [0, 1.5, 0, -1.5][step % 4], X = (u: number) => cx + e * u
    const skin = hex('#9a6450'), hair = hex('#231a24'), sheen = hex('#4a3340'), white = hex('#f2e8d2'), fold = hex('#cdb193'), rosy = hex('#b98478'), gold = hex('#e0a636'), bronze = hex('#99641f'), glove = hex('#43293a'), boot = hex('#4c2e32'), amber = hex('#ffc23c')
    const silk: Fill = (x, y) => { const k = (x * 1.3 + Math.sin(y * 0.25) * 2 + 90) % 7; return k < 1.6 ? fold : white }, lining: Fill = (x, y) => ((x * 1.1 + y * 0.3 + 90) % 6 < 1.8 ? lit(rosy, 0.76) : rosy)
    const lock = (q: Pixels, from: Pt, to: Pt, i: number) => { const n = 16, at: Pt[] = []; for (let k = 0; k <= n; k++) { const t = k / n; at.push([from[0] + (to[0] - from[0]) * t, from[1] + (to[1] - from[1]) * t + Math.sin(t * 15 + i * 0.5 - step * 1.57) * (0.5 + 1.9 * t) - Math.sin(t * 3.1) * 1.5]) } limb(q, at, 4, i % 2 ? sheen : hair, 2) }
    const saber = (q: Pixels, x: number, y: number, k: number) => { const c = curve([[x, y], [x + k * 7, y + 5], [x + k * 14, y + 7.5], [x + k * 21, y + 7]], 8); limb(q, c, 3, STEEL, 1); c.forEach(([u, v], i) => { if (i > 1 && i < c.length - 3) q.set(u, v + 1, hex('#e29a48')) }); q.ellipse(x, y, 2.6, 2.6, gold); limb(q, curve([[x - k * 4, y - 3], [x - k, y + 4], [x + k * 2, y + 1]], 4), 1.2, gold) }
    const leg1 = (q: Pixels, x: number, k: number, f: RGB) => { const y = foot - (k > 0 ? 2 : 0); q.poly([[x - 3, 40 + d], [x + 3, 40 + d], [x + 2, y - 3], [x + (side ? 5 : 3), y], [x - 3, y], [x - 2, y - 3]], slab(f, x - 3, 6)); q.poly([[x - 4, 46 + d], [x + 4, 46 + d], [x + 3, 50 + d], [x - 3, 50 + d]], lit(f, 1.2)); q.rect(x - 4, 46 + d, 8, 1, gold); q.rect(x - 2, y - 4, 4, 1, bronze) }
    if (side) {
      const hx = cx + 3, hy = 16 + d
      p.poly([[cx - 5, 30 + d], [cx + 2, 34 + d], [cx + 1, 50], [cx - 8 - w, 55], [cx - 17 - w, 50], [cx - 9, 40]], lining)
      leg1(p, cx - s * 4 + 1, -s, lit(boot, 0.75)); before(p, q => leg1(q, cx + s * 4, s, boot))
      before(p, q => { limb(q, [[cx + 3, 30 + d], [cx + 6, 36 + d], [cx + 7 - s, 42 + d]], 4.4, lit(glove, 0.8), 3.8) })
      before(p, q => { q.poly([[cx - 4, 26 + d], [cx + 4, 26 + d], [cx + 6, 31 + d], [cx + 3, 38 + d], [cx - 4, 38 + d]], slab(gold, cx - 5, 11)) }); for (let y = 32; y < 38; y += 2) p.rect(cx - 2, y + d, 6, 1, bronze)
      before(p, q => { q.poly([[cx - 5, 37 + d], [cx + 4, 37 + d], [cx + 7 + s, 46 + d], [cx + 2, 47 + d], [cx - 2, 51 + w], [cx - 9 - w, 52]], silk); q.line(cx - 8 - w, 51, cx - 2, 50 + w, gold); q.line(cx + 2, 46 + d, cx + 6 + s, 45 + d, gold) })
      before(p, q => { q.poly([[cx - 5, 26 + d], [cx + 2, 25 + d], [cx + 6, 29 + d], [cx, 33 + d], [cx - 4, 39 + d], [cx - 5 - w, 47], [cx - 9 - w, 47], [cx - 8, 36 + d]], silk) }); p.ellipse(cx + 4, 29 + d, 2.2, 2.2, INK); p.set(cx + 3, 28 + d, rosy)
      before(p, q => { for (let i = 0; i < 7; i++) lock(q, [hx - 4 + (i % 2), hy - 4 + i * 1.6], [hx - 29 + Math.abs(i - 3) * 2, hy - 3 + i * 4.6 + w * 0.5], i) })
      before(p, q => saber(q, cx + 8, 41 + d + s, 1)); before(p, q => { limb(q, [[cx - 1, 29 + d], [cx - 2, 35 + d]], 5, gold, 4.6); limb(q, [[cx - 2, 36 + d], [cx + 2, 40 + d], [cx + 7, 41 + d + s]], 4.8, glove, 4.4) }); for (let i = 0; i < 3; i++) p.rect(cx - 3 + i * 2, 31 + d, 1, 3, bronze)
      before(p, q => { q.ellipse(hx - 1, hy - 1, 8, 8.4, hair); q.poly([[hx, hy - 4], [hx + 5, hy - 5], [hx + 6.5, hy], [hx + 8, hy + 3], [hx + 6, hy + 4], [hx + 5, hy + 7], [hx, hy + 7], [hx - 2, hy + 2]], skin); q.ellipse(hx - 3, hy + 3, 3, 5, hair) })
      p.line(hx - 4, hy - 7, hx + 2, hy - 8, sheen); p.rect(hx + 3, hy - 1, 3, 2, INK); p.rect(hx + 4, hy, 2, 1, amber); p.rect(hx + 5, hy + 4, 2, 1, hex('#5e2430')); p.line(hx - 3, hy + 1, hx - 5, hy - 1, skin)
      before(p, q => { for (let i = 0; i < 5; i++) q.ellipse(hx - 4 + i * 2.3, 25 + d + (i % 2), 1.9, 1.9, i % 2 ? fold : WHITE) })
      return
    }
    const hx = cx, hy = 16 + d, locks = (q: Pixels) => { for (let i = 0; i < 8; i++) lock(q, [X(-4 + (i % 3)), hy - 5 + i * 1.8], [X(-31 + Math.abs(i - 3) * 2), hy - 4 + i * 4.3 + w * 0.5], i); for (let i = 0; i < 3; i++) lock(q, [X(5), hy + i * 2], [X(11 - i), hy + 11 + i * 4], i + 1) }
    // Her coat behind her, blown the way of the hair's other side.
    before(p, q => q.poly([[cx - 9, 29 + d], [cx + 9, 29 + d], [X(13), 40], [X(21 + w), 51], [X(13 + w), 54], [X(4), 50], [X(-8), 54], [X(-12 + w), 52], [X(-10), 40]], back ? silk : lining))
    if (!back) before(p, locks)
    for (const k of [-1, 1]) before(p, q => leg1(q, cx + k * 4, s * k, k < 0 ? boot : lit(boot, 0.85)))
    const swordArm = (q: Pixels) => { limb(q, [[X(7), 29 + d], [X(10), 35 + d]], 5, gold, 4.6); limb(q, [[X(10), 35 + d], [X(13), 41 + d + s]], 4.8, glove, 4.4) }, sword = (q: Pixels) => saber(q, X(15), 42 + d + s, e)
    const free = (q: Pixels) => { limb(q, [[X(-7), 29 + d], [X(-11), 35 + d]], 5, gold, 4.6); limb(q, [[X(-11), 35 + d], [X(-12), 41 + d - s]], 4.8, glove, 4); q.ellipse(X(-12), 42 + d - s, 2.6, 2.6, glove) }
    before(p, sword)
    if (back) {
      before(p, swordArm); before(p, free)
      before(p, q => q.poly([[cx - 7, 27 + d], [cx + 7, 27 + d], [cx + 6, 37 + d], [X(12), 46], [X(17 + w), 52], [X(5), 49 + d], [cx, 53], [X(-6), 49 + d], [X(-11 + w), 52], [X(-9), 44], [cx - 6, 37 + d]], silk)); p.rect(cx - 6, 37 + d, 12, 1, gold); p.line(cx, 53, X(5), 49 + d, gold); p.line(cx, 53, X(-6), 49 + d, gold)
      before(p, q => { for (let i = 0; i < 5; i++) q.ellipse(hx - 5 + i * 2.5, 25 + d + (i % 2), 1.9, 1.9, WHITE) })
      before(p, q => { locks(q); q.ellipse(hx, hy, 8.4, 9, hair); for (let i = 0; i < 5; i++) lock(q, [X(4 - i * 2), hy + 2], [X(3 - i * 5), hy + 20 - Math.abs(i - 2)], i) }); p.line(hx - 4, hy - 6, hx + 2, hy - 7, sheen); p.line(hx - 6, hy - 1, hx - 4, hy - 4, sheen)
      return
    }
    before(p, free); before(p, swordArm); for (const k of [-1, 1]) for (let i = 0; i < 3; i++) p.rect(cx + k * (8 + i) - (i - 1), 32 + d + i * 0, 1, 3, bronze)
    before(p, q => q.poly([[cx - 7, 27 + d], [cx + 7, 27 + d], [cx + 5, 37 + d], [cx - 5, 37 + d]], slab(gold, cx - 7, 14))); for (let y = 33; y < 37; y += 2) p.rect(cx - 4, y + d, 9, 1, bronze)
    // The skirt of the tunic, open in the middle.
    before(p, q => { q.poly([[cx - 5, 37 + d], [cx + 1, 37 + d], [cx, 48 + d], [cx - 5, 51 + d], [cx - 10, 49 + d]], silk); q.poly([[cx, 37 + d], [cx + 5, 37 + d], [cx + 11, 48 + d], [cx + 6, 51 + d], [cx + 1, 48 + d]], silk); q.line(cx - 5, 50 + d, cx - 1, 47 + d, gold); q.line(cx + 1, 47 + d, cx + 5, 50 + d, gold); q.line(cx + 6, 50 + d, cx + 10, 47 + d, gold) }); p.rect(cx - 5, 37 + d, 11, 1, bronze)
    // The sash from one shoulder over the other, and down in front.
    before(p, q => { q.poly([[cx - 8, 26 + d], [cx - 3, 26 + d], [cx - 3, 38 + d], [cx - 4 + w, 53], [cx - 9 + w, 53], [cx - 8, 38 + d]], silk); q.poly([[cx + 8, 26 + d], [cx + 8, 29 + d], [cx - 3, 36 + d], [cx - 7, 34 + d], [cx + 2, 27 + d]], silk); q.rect(cx - 9 + w, 51, 5, 1, gold) })
    before(p, q => q.ellipse(cx + 5, 29 + d, 2.4, 2.4, INK)); p.set(cx + 4, 28 + d, rosy); p.set(cx + 5, 29 + d, hex('#6a3a4a'))
    before(p, q => { q.ellipse(hx, hy - 1, 8.4, 8.6, hair); q.poly([[hx - 5, hy - 2], [hx - 1, hy - 6], [hx + 4, hy - 4], [hx + 6, hy], [hx + 5, hy + 5], [hx + 2, hy + 8], [hx - 2, hy + 8], [hx - 5, hy + 5]], skin); q.rect(hx + 4, hy, 2, 5, lit(skin, 0.8)); q.rect(hx - 7, hy + 2, 2, 7, hair); q.rect(hx + 6, hy + 2, 2, 7, hair) })
    p.line(hx - 6, hy - 5, hx - 1, hy - 8, sheen); for (const k of [-1, 1]) { const x = k < 0 ? hx - 4 : hx + 2; p.rect(x, hy, 3, 1, INK); p.rect(x, hy + 1, 3, 2, amber); p.rect(x + 1, hy + 1, 1, 2, INK) } p.rect(hx, hy + 3, 1, 1, lit(skin, 0.7)); p.rect(hx - 1, hy + 5, 3, 1, hex('#6a2434')); p.set(hx + 2, hy + 4, hex('#6a2434'))
    before(p, q => { for (let i = 0; i < 6; i++) q.ellipse(hx - 5 + i * 2.1, 25 + d + (i % 2), 1.9, 1.9, i % 2 ? fold : WHITE) })
  } },

  /** A shaman of the River Heralds, wading in a green mist of her own making: violet skin, a great finned crest from purple to yellow, a collar and belt of jade, and a pale staff with a knot of jade at its head. */
  merfolkMistbinder: { w: 70, h: 64, body: 43, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = side ? 33 : back ? 32 : 38, e = back ? -1 : 1, foot = 61, s = legs(step), d = sink(step), w = [0, 1.5, 0, -1.5][step % 4], X = (u: number) => cx + e * u
    const skin = hex('#8478bd'), face = hex('#b9bfd8'), violet = hex('#63309a'), pink = hex('#c23fa6'), yellow = hex('#f2c94a'), jade = hex('#2fb37c'), glint = hex('#a4f0bf'), deep = hex('#14654c'), plum = hex('#44265c'), night = hex('#2c1a42'), lime = hex('#c4da72'), shaft = hex('#dfe59a')
    const crest = (t: number, i: number): RGB => (t < 0.55 ? violet : i < 3 ? (t < 0.75 ? hex('#8d3bb0') : pink) : t < 0.72 ? pink : yellow)
    const scales = (f: RGB): Fill => (x, y) => ((x + (y % 4 < 2 ? 0 : 2)) % 4 === 0 && y % 2 === 0 ? lit(f, 0.78) : f)
    const cloth: Fill = (x, y) => { const k = (x * 1.2 + Math.sin(y * 0.2) * 2 + 90) % 7; return k < 2 ? night : k > 6 ? lit(plum, 1.2) : plum }
    const staff = (q: Pixels, x: number, y0: number, y1: number, k: number) => {
      bar(q, [x + k * 2, y1], [x, y0 + 8], 2.4, (u, v) => (v % 9 === 0 ? lime : u > x ? lit(shaft, 0.8) : shaft))
      // The knot: a ring of jade with a leaf to either side and two beads beneath.
      for (const u of [-1, 1]) { q.poly([[x + u * 2, y0 + 10], [x + u * 6, y0 + 8], [x + u * 7.5, y0 + 2], [x + u * 4, y0 + 5]], u * k > 0 ? deep : jade); q.poly([[x + u * 0.5, y0 + 3], [x + u * 4, y0 + 3], [x + u * 3, y0 - 1]], u * k > 0 ? deep : jade) }
      q.ellipse(x, y0 + 6, 4.6, 4.6, (a, b) => (Math.hypot(a + 0.5 - x, b + 0.5 - y0 - 6) < 1.9 ? shaft : a < x - 1 && b < y0 + 5 ? glint : a > x + 1 && b > y0 + 6 ? deep : jade)); q.ellipse(x, y0 + 11.5, 3, 1.6, jade); q.ellipse(x, y0 + 14, 2.4, 1.6, deep); q.set(x - 1, y0 + 10, glint)
    }
    const cuff = (q: Pixels, x: number, y: number, k: number) => { for (const [u, v] of [[9, -5], [9, 0], [7, 5]]) q.poly([[x - k, y - 3], [x + k * u, y + v], [x + k * 2, y + 4], [x - k, y + 4]], (a, b) => (Math.abs(a - x) < 3 ? lime : Math.abs(a - x) < 5 && (a + b) % 2 ? lime : yellow)) }
    const legs2 = (q: Pixels) => { for (const k of [-1, 1]) { const x = side ? cx + k * s * 4 + k : cx + k * 4, up = s * k > 0 ? 2 : 0; limb(q, [[side ? cx : cx + k * 3, 42 + d], [x, 50], [x, foot - 3 - up]], 5, scales(skin), 4); q.poly([[x - 3, foot - 4 - up], [x + 2, foot - 4 - up], [x + (side ? 6 : 4), foot - up], [x - 4, foot - up]], lime) } }
    if (side) {
      const hx = cx + 6, hy = 22 + d
      before(p, q => { limb(q, [[cx + 2, 32 + d], [cx + 16, 36 + d]], 4.4, lit(skin, 0.8), 3.6); staff(q, cx + 19, 4 + d + s, foot - 2, -1); q.ellipse(cx + 18.5, 36 + d, 2.4, 2.4, lime) })
      before(p, legs2)
      before(p, q => q.poly([[cx - 6, 41 + d], [cx + 5, 41 + d], [cx + 5 + s * 2, 51], [cx, 53], [cx - 11 - w, 56], [cx - 16 - w, 52], [cx - 9, 46]], cloth)); p.line(cx - 15 - w, 52, cx - 10 - w, 55, lime, 2)
      before(p, q => q.poly([[cx - 3, 29 + d], [cx + 5, 29 + d], [cx + 6, 34 + d], [cx + 4, 42 + d], [cx - 6, 42 + d], [cx - 6, 34 + d]], (x, y) => (y < 31 + d ? skin : slab(plum, cx - 6, 12) instanceof Function ? (slab(plum, cx - 6, 12) as (u: number, v: number) => RGB)(x, y) : plum))); before(p, q => { q.rect(cx - 7, 40 + d, 13, 3, jade); for (let i = 0; i < 6; i++) q.set(cx - 6 + i * 2, 41 + d, i % 2 ? deep : glint) })
      before(p, q => fan(q, hx - 1, hy, -1, -108 + w, 48 + w, 9, i => [15, 19, 21, 23, 23, 21, 18, 15, 12][i], crest, 0.42))
      before(p, q => { q.poly([[hx - 5, hy - 5], [hx, hy - 8], [hx + 5, hy - 6], [hx + 7, hy - 1], [hx + 8, hy + 2], [hx + 6, hy + 3], [hx + 5, hy + 7], [hx, hy + 8], [hx - 5, hy + 4]], face); q.poly([[hx - 5, hy - 5], [hx, hy - 8], [hx + 5, hy - 6], [hx + 5, hy - 4], [hx, hy - 4], [hx - 3, hy + 4], [hx - 5, hy + 4]], violet) })
      p.rect(hx + 3, hy - 2, 4, 1, night); p.rect(hx + 4, hy - 1, 2, 2, WHITE); p.set(hx + 5, hy, hex('#2f6f9a')); p.rect(hx + 4, hy + 4, 2, 1, hex('#5a2f7a')); for (const u of [0, 2]) p.line(hx - 2 + u, hy + 2, hx - 1 + u, hy + 5, skin)
      before(p, q => { for (let i = 0; i < 4; i++) q.ellipse(cx - 1 + i * 2.6, 30 + d + (i % 2), 2, 1.9, i % 2 ? deep : jade) })
      before(p, q => { limb(q, [[cx - 1, 33 + d], [cx - 3, 40 + d], [cx + 4, 45 + d + s]], 4.8, scales(skin), 3.8); cuff(q, cx - 1, 42 + d, -1); q.ellipse(cx + 5, 46 + d + s, 2.4, 2.2, lime) })
      return
    }
    const hx = cx, hy = 22 + d
    const pole = (q: Pixels) => { staff(q, X(-22), 3 + d - s, foot - 2, e) }, hold = (q: Pixels) => { limb(q, [[X(-7), 32 + d], [X(-13), 39 + d], [X(-21), 35 + d - s]], 4.8, scales(skin), 3.8); cuff(q, X(-13), 39 + d, -e); q.ellipse(X(-21), 34 + d - s, 2.5, 2.4, lime) }
    const reach = (q: Pixels) => { limb(q, [[X(7), 32 + d], [X(13), 39 + d], [X(17), 46 + d + s]], 4.8, scales(skin), 3.6); cuff(q, X(14), 41 + d, e); q.ellipse(X(18), 47 + d + s, 2.3, 2.3, lime); for (const u of [-1, 1, 3]) q.line(X(18) + u - 1, 48 + d + s, X(18) + u * 1.5 - 1, 51 + d + s, lime) }
    if (back) { before(p, pole); before(p, hold); before(p, reach) }
    before(p, legs2)
    before(p, q => q.poly([[cx - 6, 41 + d], [cx + 6, 41 + d], [X(8), 50], [X(5), 55], [cx, 52], [X(-8 - w), 57], [X(-15 - w), 53], [X(-8), 47]], cloth)); p.line(X(-14 - w), 53, X(-8 - w), 56, lime, 2)
    before(p, q => { q.poly([[cx - 7, 29 + d], [cx + 7, 29 + d], [cx + 5, 42 + d], [cx - 5, 42 + d]], slab(plum, cx - 7, 14)); q.rect(cx - 3, 28 + d, 6, 3, skin) }); before(p, q => { q.rect(cx - 6, 40 + d, 12, 3, jade); for (let i = 0; i < 6; i++) q.set(cx - 5 + i * 2, 41 + d, i % 2 ? deep : glint); if (!back) q.poly([[cx - 2, 43 + d], [cx + 2, 43 + d], [cx, 48 + d]], jade) })
    if (!back) { before(p, pole); before(p, hold); before(p, reach) }
    const fin = (q: Pixels) => { fan(q, hx, hy, 1, -90, 22 + w, 6, i => [19, 20, 20, 20, 17, 13][i], crest, 0.42); fan(q, hx, hy, -1, -90, 22 - w, 6, i => [19, 20, 20, 20, 17, 13][i], crest, 0.42) }
    if (!back) before(p, fin)
    before(p, q => { for (let i = 0; i < 6; i++) q.ellipse(cx - 6.5 + i * 2.6, 30 + d + (i > 0 && i < 5 ? 1 : 0), 2, 2, i % 2 ? deep : jade) })
    if (back) { before(p, fin); before(p, q => { q.ellipse(hx, hy, 7, 8, violet) }); for (let y = -6; y < 7; y += 3) p.rect(hx - 1, hy + y, 2, 2, pink); return }
    before(p, q => { q.poly([[hx - 7, hy - 3], [hx - 4, hy - 8], [hx + 4, hy - 8], [hx + 7, hy - 3], [hx + 6, hy + 4], [hx + 2, hy + 9], [hx - 2, hy + 9], [hx - 6, hy + 4]], (x, y) => (x > hx + 3 ? lit(face, 0.84) : y < hy - 5 ? violet : face)); q.poly([[hx - 4, hy - 8], [hx + 4, hy - 8], [hx, hy + 1]], violet); q.rect(hx - 1, hy - 8, 2, 5, pink) })
    for (const k of [-1, 1]) { const x = k < 0 ? hx - 5 : hx + 2; p.line(hx + k * 6 - 0.5, hy - 2, hx + k * 2 - 0.5, hy, night, 1); p.rect(x, hy + 1, 3, 2, WHITE); p.rect(k < 0 ? x + 1 : x + 1, hy + 1, 1, 2, hex('#2f6f9a')); p.rect(hx + k * 5 - 0.5, hy + 4, 1, 2, skin) } p.rect(hx - 1, hy + 6, 3, 1, hex('#5a2f7a'))
  }, spark(p, _view, step) {
    // The mist: it lies about her in curls, thick on the ground and thin above, and drifts; nothing in it has an edge.
    const tones = [hex('#a8f5c4'), hex('#5fd89a'), hex('#37b38a'), hex('#2a8d8c')]
    for (let x = 2; x < 68; x++) {
      const u = x - 35, top = 54 + (u * u) / 190 + Math.sin(x * 0.42 + step * 1.57) * 2 + Math.sin(x * 0.19 - step * 1.57) * 1.6
      for (let y = Math.floor(top); y < 63; y++) { const t = y - top, swirl = Math.sin(x * 0.34 + Math.sin(y * 0.8 + step * 1.57) * 1.3 - y * 0.7), edge = Math.abs(u) > 29 || t < 1.2; if (edge && (x + y) % 2) continue; if (t < 4 && swirl < -0.55) continue; p.set(x, y, tones[swirl > 0.72 || t < 1 ? 0 : swirl > 0.1 ? 1 : swirl > -0.5 ? 2 : 3]) }
    }
    for (const [x, y, k] of [[9, 47, 1], [61, 45, -1], [52, 52, 1]]) for (let i = 0; i < 15; i++) { const a = i * 0.48 + step * 1.57 * k, r = 0.7 + i * 0.36, u = x + Math.cos(a) * r, v = y + Math.sin(a) * r * 0.8; if (!p.solid(u, v)) p.set(u, v, tones[i < 5 ? 0 : i < 11 ? 1 : 2]) }
  } },
} satisfies Record<string, Beast>
