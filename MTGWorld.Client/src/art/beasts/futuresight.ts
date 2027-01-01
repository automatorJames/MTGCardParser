import { type Fill, hex, lit, mix, Pixels, type RGB } from '../pixels.ts'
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
/** A smooth way through the points, in small steps. */
const curve = (at: Pt[], fine = 14): Pt[] => {
  const out: Pt[] = []
  for (let i = 0; i + 1 < at.length; i++) {
    const a = at[Math.max(0, i - 1)], b = at[i], c = at[i + 1], d = at[Math.min(at.length - 1, i + 2)]
    for (let k = 0; k < fine; k++) { const t = k / fine, f = (j: 0 | 1) => 0.5 * (2 * b[j] + (c[j] - a[j]) * t + (2 * a[j] - 5 * b[j] + 4 * c[j] - d[j]) * t * t + (3 * b[j] - a[j] - 3 * c[j] + d[j]) * t * t * t); out.push([f(0), f(1)]) }
  }
  out.push(at[at.length - 1]); return out
}
/** Something long that bends, from one thickness to another. */
const rope = (p: Pixels, at: Pt[], wide: number, f: Fill, end = wide) => { const c = curve(at); c.forEach(([x, y], i) => { const r = (wide + ((end - wide) * i) / c.length) / 2; p.ellipse(x, y, r, r, f) }) }
/** Light laid over what is there: thick on something solid, in loose pixels on nothing. */
const shine = (p: Pixels, x: number, y: number, c: RGB, t: number) => {
  x = Math.round(x); y = Math.round(y)
  if (x < 1 || y < 1 || x >= p.w - 1 || y >= p.h) return
  const k = (y * p.w + x) * 4
  p.set(x, y, p.solid(x, y) ? mix([p.data[k], p.data[k + 1], p.data[k + 2]], c, t) : c)
}

const HIDE = hex('#5a4234'), PEAT = hex('#2e2223'), SINEW = hex('#a98e62'), LICHEN = hex('#c9cd78'), SLATE = hex('#7f9496'), HOOK = hex('#25222c')
/** Sinew wound about something round, in strokes that break off, lit a sickly green from above. */
const wound = (cx: number, cy: number, rx: number, ry: number, e: number, sore = true): Fill => (x, y) => {
  const u = (x - cx) / rx, v = (y - cy) / ry, a = Math.atan2(v - 0.42, (u - e * 0.5) * 0.95), t = Math.hypot((u - e * 0.5) * 0.95, v - 0.42) + Math.sin(a * 3 + 1) * 0.05
  if (sore && t < 0.27) return t < 0.14 ? hex('#9a5646') : hex('#6f4038')
  const ring = t * 4.6 + a * 0.55, n = Math.floor(ring), k = ring - n, gap = Math.sin(a * 5 + n * 2.3)
  if (k < 0.3) return PEAT
  if (k > 0.68 && gap > -0.35) return v < -0.3 ? (gap > 0.35 ? LICHEN : SINEW) : v < 0.35 ? SINEW : lit(SINEW, 0.66)
  return v > 0.4 ? lit(HIDE, 0.76) : HIDE
}
/** A limb of long cords that run the way it goes. */
const cords = (p: Pixels, at: Pt[], wide: number, t: number, end = wide) => { for (let i = 0; i + 1 < at.length; i++) {
  const [a, b] = [at[i], at[i + 1]], n = Math.hypot(b[0] - a[0], b[1] - a[1]) || 1, dx = (b[0] - a[0]) / n, dy = (b[1] - a[1]) / n, w = (k: number) => wide + ((end - wide) * k) / (at.length - 1)
  limb(p, [a, b], w(i), (x, y) => { const o = (x + 0.5 - a[0]) * -dy + (y + 0.5 - a[1]) * dx, l = (x - a[0]) * dx + (y - a[1]) * dy, r = Math.round(o / 1.6), up = dx >= 0 ? -o : o; return lit(up > w(i) * 0.24 && Math.sin(l * 0.5 + i) > -0.6 ? SINEW : ((r % 2) + 2) % 2 && Math.sin(l * 0.45 + r * 2) > -0.4 ? PEAT : HIDE, t) }, w(i + 1))
} }

/** Future Sight. */
export const FUTURESIGHT = {
  /** A hill of wound sinew that came up out of a graveyard: a small gnarled head under its own hump, gray cords from jaw to chest, a rag of pink skin, arms in slats like ribs, black sickles, and a knee thrown up behind it like a spider's. */
  tarmogoyf: { w: 108, h: 78, body: 46, paint(p, view, step) {
    const s = legs(step), d = sink(step), foot = 75
    const claws = (q: Pixels, x: number, y: number, e: number, t = 1) => { for (const [u, v, l] of [[-4, 0, 8], [0, 1, 10], [4, -2, 9]]) { const c = curve([[x + e * u, y + v], [x + e * (u + 1), y + v + l * 0.65], [x + e * (u + 8), y + v + l]], 9); c.forEach(([a, b], i) => q.ellipse(a, b, 2.4 - i * 0.1, 2.4 - i * 0.1, lit(HOOK, t))); q.line(x + e * u, y + v, x + e * (u + 1), y + v + l * 0.6, lit(hex('#6a7078'), t)) } }
    // An arm, with slats across the lower half, each ending in a barb.
    const arm = (q: Pixels, at: Pt[], e: number, t: number) => { cords(q, at, 14, t, 10); const [a, b] = [at[1], at[2]]; for (let i = 0; i < 4; i++) { const k = i / 3.6, x = a[0] + (b[0] - a[0]) * k, y = a[1] + (b[1] - a[1]) * k; bar(q, [x + e * 5, y - 2], [x - e * 6, y + 2], 3, lit(HOOK, t)); bar(q, [x + e * 5, y - 2.4], [x - e * 3, y + 0.6], 1.5, lit(i % 2 ? SINEW : SLATE, t)) } }
    const hind = (q: Pixels, at: Pt[], e: number, t: number) => { const [x, y] = at[2]; for (const u of [-4, 0, 4]) { const f = foot + 1 - (foot - y > 4 ? 2 : 0); q.poly([[x + e * u * 0.6 - 2, y - 2], [x + e * u * 0.6 + 2, y - 2], [x + e * (u * 1.3 + 1), f]], lit(HOOK, t)) } cords(q, at, 11, t, 5); const [a, b] = at[1]; q.line(a - 4, b - 4, a + 3, b - 5, lit(LICHEN, t), 2); q.line(a - e * -5, b - 2, a - e * -4, b + 5, lit(SINEW, t)) }
    const scythe = (q: Pixels, x: number, y: number, e: number) => { q.poly(curve([[x - e * 6, y], [x - e * 8, y + 13], [x - e * 2, y + 23], [x + e * 9, y + 23], [x + e * 17, y + 15]], 8).concat(curve([[x + e * 17, y + 15], [x + e * 9, y + 17], [x + e * 5, y + 11], [x + e * 6, y]], 8)), HOOK); curve([[x - e * 5, y + 2], [x - e * 6, y + 13], [x - e * 1, y + 21], [x + e * 8, y + 21]], 9).forEach(([a, b]) => q.set(a, b, hex('#77806c'))) }
    const rag = (q: Pixels, x: number, y: number, e: number) => { const w = e * s, X = (u: number) => x + e * u; q.poly([[X(-5), y], [X(4), y - 2], [X(7), y + 5], [X(5) + w, y + 9], [X(10) + w, y + 16], [X(4) + w, y + 13], [X(1) + w, y + 20], [X(-2), y + 11]], (a, b) => ((Math.round(a * e - b * 0.6) + 90) % 5 < 1 ? hex('#8e4a44') : b < y + 7 ? hex('#e3aa8e') : hex('#c07264'))) }
    const grain: Fill = (x, y) => { const k = (((Math.round(y * 0.8 + Math.sin(x * 0.25) * 3) % 6) + 6) % 6); return k < 2 ? PEAT : k === 4 ? lit(SINEW, 0.6) : lit(HIDE, 0.7) }
    if (view === 'side') {
      before(p, q => hind(q, [[42, 52], [27 - s * 2, 43], [26 - s * 5, foot - 4 - (s < 0 ? 3 : 0)]], -1, 0.6))
      before(p, q => { const at: Pt[] = [[72, 44 + d], [81 - s * 2, 50], [86 - s * 3, 62 - (s < 0 ? 2 : 0)]]; claws(q, at[2][0], at[2][1] + 1, 1, 0.8); arm(q, at, 1, 0.58) })
      before(p, q => hind(q, [[42, 54 + d], [14 + s, 38 - Math.abs(s)], [12 + s * 5, foot - 4 - (s > 0 ? 3 : 0)]], -1, 1))
      before(p, q => { q.poly([[32, 44 + d], [74, 40 + d], [72, 56 + d], [58, 62 + d], [38, 60 + d]], grain) })
      before(p, q => scythe(q, 55 - s * 2, 49 + d, 1))
      // The hump, highest just behind the head.
      before(p, q => { q.poly(curve([[28, 44], [21, 32], [26, 17], [39, 7], [56, 4], [70, 9], [77, 19], [75, 33], [66, 43], [48, 50], [28, 44]].map(([x, y]) => [x, y + d] as Pt), 8), wound(48, 27 + d, 29, 24, 0.5)); for (const [x, y, u, v] of [[27, 17, -3, -3], [38, 8, -2, -4], [52, 5, 1, -3]]) q.poly([[x - 3, y + d + 3], [x + 3, y + d + 1], [x + u, y + v + d]], SINEW) })
      const hx = 83 + (s ? 1 : 0), hy = 17 + d * 2
      before(p, q => { for (const [x, y, u, v, c] of [[-10, 6, -16, 27, 0.55], [-7, 8, -11, 29, 0.8], [-3, 9, -7, 27, 0.66], [1, 9, -3 + s, 23, 0.95]]) rope(q, [[hx + x, hy + y], [hx + (x + u) / 2 + 4, hy + (y + v) / 2], [hx + u, hy + v]], 6, lit(SLATE, c), 3); curve([[hx - 6, hy + 11], [hx - 5, hy + 18], [hx - 9, hy + 26]], 7).forEach(([a, b]) => q.set(a, b, hex('#c6d6d2'))); curve([[hx + 1, hy + 11], [hx + 1, hy + 16], [hx - 3, hy + 22]], 7).forEach(([a, b]) => q.set(a, b, hex('#c6d6d2'))) })
      before(p, q => rag(q, 62, 34 + d, -1))
      before(p, q => {
        q.poly([[hx - 11, hy - 8], [hx - 3, hy - 9], [hx + 3, hy - 7], [hx + 8, hy - 4], [hx + 7, hy], [hx + 13, hy + 4], [hx + 12, hy + 8], [hx + 5, hy + 12 + d], [hx - 3, hy + 11], [hx - 10, hy + 6]], (x, y) => ((Math.round(x * 0.7 + y * 1.3 + Math.sin(x)) + 90) % 6 < 2 ? HIDE : y < hy - 5 ? LICHEN : y > hy + 6 ? lit(SINEW, 0.7) : SINEW))
        q.poly([[hx - 4, hy - 8], [hx + 4, hy - 9], [hx + 10, hy - 3], [hx + 3, hy - 3]], SINEW); q.line(hx - 3, hy - 9, hx + 4, hy - 9, LICHEN); q.rect(hx + 1, hy - 3, 7, 4, INK); q.rect(hx + 4, hy - 2, 2, 2, hex('#ffe45a')); q.line(hx + 2, hy + 7, hx + 11, hy + 6, INK, 1); q.rect(hx + 4, hy + 8, 1, 3, WHITE); q.rect(hx + 7, hy + 8, 1, 2, WHITE); q.rect(hx + 10, hy + 7, 1, 2, WHITE); q.rect(hx + 11, hy + 4, 1, 1, INK); q.line(hx - 5, hy - 3, hx - 2, hy + 7, PEAT)
      })
      before(p, q => { const at: Pt[] = [[68, 39 + d], [74 + s * 2, 51], [80 + s * 5, 62 - (s > 0 ? 3 : 0)]]; claws(q, at[2][0], at[2][1] + 1, 1); arm(q, at, 1, 1) })
      return
    }
    const back = view === 'back', cx = 54
    for (const u of [-1, 1]) before(p, q => hind(q, [[cx + u * 16, 50 + d], [cx + u * 39, 35 - (u * s > 0 ? 2 : 0)], [cx + u * 43, foot - 4 - (u * s > 0 ? 3 : 0)]], u, u > 0 ? 0.8 : 0.95))
    const arms = () => { for (const u of [-1, 1]) before(p, q => { const k = u * s < 0 ? 3 : 0, at: Pt[] = [[cx + u * 19, 38 + d], [cx + u * 28, 50], [cx + u * 24, 62 - k]]; claws(q, at[2][0], at[2][1] + 1, u); arm(q, at, u, u > 0 ? 0.82 : 1) }) }
    const hump = () => before(p, q => { q.poly(curve([[-22, 45], [-28, 32], [-25, 17], [-14, 7], [2, 4], [17, 8], [27, 20], [27, 35], [20, 46], [0, 52], [-22, 45]].map(([x, y]) => [cx + (back ? -x : x), y + d] as Pt), 8), wound(cx, 28 + d, 28, 25, back ? 0.1 : 0.4, !back)); for (const [x, y, u, v] of [[-21, 14, -25, 9], [-9, 7, -10, 2], [9, 7, 11, 2], [20, 14, 25, 10]]) q.poly([[cx + x - 3, y + d + 3], [cx + x + 3, y + d + 3], [cx + u, y + (v - y) + d]], SINEW) })
    if (back) {
      arms(); before(p, q => q.poly([[cx - 18, 42 + d], [cx + 18, 42 + d], [cx + 13, 62 + d], [cx, 66 + d], [cx - 13, 62 + d]], grain)); hump()
      before(p, q => { for (let i = 0; i < 6; i++) { const y = 10 + i * 7 + d, w = 4.5 - i * 0.35; q.poly([[cx, y - 1], [cx + w + 1, y + 3], [cx + w * 0.4, y + 4], [cx, y + 8], [cx - w * 0.4, y + 4], [cx - w - 1, y + 3]], i < 2 ? LICHEN : SINEW); q.rect(cx - 1, y + 3, 2, 3, PEAT) } }); return
    }
    before(p, q => q.poly([[cx - 18, 42 + d], [cx + 18, 42 + d], [cx + 13, 60 + d], [cx, 64 + d], [cx - 13, 60 + d]], grain))
    hump(); arms(); before(p, q => scythe(q, cx + 1 - s, 50 + d, 1))
    const hy = 27 + d * 2
    before(p, q => { for (const [x, u, v, c] of [[-9, -14, 21, 0.55], [9, 13, 20, 0.5], [-5, -8, 27, 0.8], [5, 7, 26, 0.66], [0, -1, 30, 0.95]]) { rope(q, [[cx + x, hy + 7], [cx + x * 1.25, hy + 14], [cx + u + s, hy + v]], 6.5, lit(SLATE, c), 3); q.line(cx + x - 1, hy + 13, cx + (x + u) / 2 - 1, hy + 19, lit(hex('#c6d6d2'), Math.min(1, c + 0.1))) } })
    before(p, q => rag(q, cx + 17, 31 + d, 1))
    before(p, q => {
      q.poly([[cx - 10, hy - 6], [cx - 7, hy - 9], [cx - 2, hy - 8], [cx + 4, hy - 10], [cx + 10, hy - 7], [cx + 12, hy], [cx + 8, hy + 7], [cx + 6, hy + 12 + d], [cx - 4, hy + 13 + d], [cx - 8, hy + 7], [cx - 12, hy]], (x, y) => ((Math.round(Math.abs(x - cx) * 0.8 - y * 1.2 + Math.sin(x)) + 190) % 6 < 2 ? HIDE : x > cx + 5 ? lit(SINEW, 0.72) : SINEW))
      for (const u of [-1, 1]) { const x = u < 0 ? cx - 9 : cx + 2; q.rect(x, hy - 3, 7, 4, INK); q.rect(x + (u < 0 ? 3 : 2), hy - 2, 2, 2, hex('#ffe45a')); q.line(cx + u * 11, hy - 7, cx + u * 2, hy - 3, SINEW, 2); q.line(cx + u * 11, hy - 8, cx + u * 2, hy - 4, LICHEN) }
      q.rect(cx - 2, hy + 2, 1, 2, INK); q.rect(cx + 1, hy + 2, 1, 2, INK); q.poly([[cx - 7, hy + 9], [cx, hy + 5], [cx + 7, hy + 9], [cx + 4, hy + 11 + d], [cx - 4, hy + 11 + d]], INK); for (const u of [-5, -2, 1, 4]) q.rect(cx + u, hy + 7 + (Math.abs(u) > 3 ? 1 : 0), 1, 3, WHITE)
    })
  } },

  /** All cables and rust: locks of it standing off a head with no face to speak of, loops of it springing like petals from a round glass eye at the throat, blades for a skirt, blue arms, a staff that spits lightning, and a small red moon that follows wherever this one goes. */
  magusOfTheMoon: { w: 92, h: 88, body: 52, glow: 0.12, paint(p, view, step) {
    const s = legs(step), d = sink(step), foot = 85, back = view === 'back', side = view === 'side', a = (step * Math.PI) / 2
    const rust = hex('#a23c24'), umber = hex('#4a1d1c'), coal = hex('#26141b'), ember = hex('#e06a3c'), skin = hex('#5b7fc0'), steel = hex('#aebccd')
    const cx = side ? 42 : 46, top = 41 + d, hy = 32 + d
    const moon = (x: number, y: number, r: number) => before(p, q => { q.ellipse(x, y, r, r, (m, n) => { const t = (m - x) * 0.5 + (n - y) * 0.8; return t < -r * 0.5 ? hex('#ffc08a') : t > r * 0.5 ? hex('#b92c1e') : hex('#ee5a34') }); for (const [u, v, k] of [[-0.35, -0.3, 0.27], [0.4, -0.45, 0.17], [0.35, 0.3, 0.24], [-0.4, 0.45, 0.16], [0.02, 0.03, 0.1]]) { q.ellipse(x + u * r, y + v * r, k * r + 0.8, k * r + 0.8, hex('#ffd0a0')); q.ellipse(x + u * r + 0.5, y + v * r + 0.5, k * r, k * r, hex('#a82a1e')) } })
    // A cable is ringed all along.
    const cable = (q: Pixels, at: Pt[], f: RGB, wide = 2.6) => { const c = curve(at); c.forEach(([x, y], i) => q.ellipse(x, y, wide / 2, wide / 2, i % 5 < 2 ? lit(f, 0.66) : f)) }
    const locks = (list: number[][], f: RGB) => before(p, q => list.forEach(([x, u, v], i) => { const w = Math.sin(a + i * 1.7) * 1.6; const c: Pt[] = [[cx + x, hy - 3], [cx + x + u * 0.25 - 1, hy - 4 + v * 0.5], [cx + x + u * 0.8 + w * 0.5, hy - 4 + v * 0.85], [cx + x + u * 1.15 + w, hy - 4 + v - (v < 0 ? 0 : -1)]]; cable(q, c, i % 3 === 1 ? rust : i % 3 ? hex('#6a2a22') : f, 2.4); q.rect(cx + x + u * 1.15 + w - 1, hy - 5 + v, 1, 1, ember) }))
    const petals = (x: number, y: number, list: number[][]) => { for (const [u, v, k] of list) { const n = Math.hypot(u, v), px = (-v / n) * k, py = (u / n) * k, w = Math.sin(a + u) * 0.8; before(p, q => cable(q, [[x, y], [x + u * 0.6 + px, y + v * 0.6 + py + w], [x + u, y + v + w], [x + u * 0.6 - px, y + v * 0.6 - py + w], [x, y]], hex('#dd6a45'), 1.9)) } }
    const glass = (x: number, y: number, r: number) => before(p, q => { q.ellipse(x, y, r, 5, steel); q.ellipse(x, y, r - 1.6, 3.4, hex('#16202f')); q.rect(x - 1.5, y - 2, 2, 1, WHITE); q.rect(x, y + 1, 1, 1, hex('#5f8fd0')) })
    const boot = (x: number, lift: number, t: number) => before(p, q => { bar(q, [x, 66], [x, foot - 3 - lift], 7, lit(umber, t), 6); q.rect(x - 3, foot - 4 - lift, side ? 9 : 7, 4, lit(hex('#351a20'), t)); for (const v of [70, 74]) q.rect(x - 3, v - lift, 6, 1, lit(rust, t)) })
    // Blades in a fan, each with a worn edge and a coin stamped in it.
    const blade = (q: Pixels, x0: number, x1: number, y0: number, x2: number, y1: number, t: number) => { q.poly([[x0, y0], [x1, y0], [x2 + 6, y1 - 2], [x2, y1 + 1], [x2 - 6, y1 - 2]], (x, y) => (y > y1 - 3 ? lit(ember, t) : x < x2 - 2 ? lit(rust, t * 1.1) : lit(rust, t * 0.8))); q.ellipse(x2, y1 - 6, 2, 2, lit(umber, t)); q.rect(x2 - 1, y1 - 7, 1, 1, lit(ember, t)) }
    const skirt = (half: number) => { for (const [n, y, l, w, t] of [[4, 58, 72, half + 7, 0.72], [3, 55, 65, half + 3, 1]]) for (const i of n === 4 ? [0, 3, 1, 2] : [0, 2, 1]) before(p, q => { const k = (i / (n - 1)) * 2 - 1; blade(q, cx + k * half * 0.6 - 4, cx + k * half * 0.6 + 4, y + d, cx + k * w + s * (i % 2 ? 1 : -1), l + d + (k === 0 ? 1 : 0), t) }) }
    const staff = (x: number, y: number) => { before(p, q => {
      limb(q, [[x + 4, foot - 4], [x, y - 12]], 3, umber); q.line(x + 3, foot - 6, x, y - 12, rust)
      cable(q, [[x + 2, y + 4], [x - 7, y - 6], [x - 5, y - 15], [x, y - 20]], rust, 2.4); cable(q, [[x + 2, y + 2], [x + 7, y - 7], [x + 5, y - 16], [x, y - 20]], rust, 2.4); cable(q, [[x + 1, y + 16], [x - 4, y + 10], [x + 3, y + 2], [x, y - 4]], rust, 2)
      for (const [u, v] of [[-5, -3], [-3, -6], [1, -6], [5, -3], [5, 1], [-5, 1]]) bar(q, [x, y - 21], [x + u, y - 21 + v], 2.4, hex('#d8c0b8'), 0.8); q.ellipse(x, y - 21, 4, 4, ball(rust, x, y - 21, 4, 4))
    }) }
    const pauldron = (x: number, e: number, t: number) => before(p, q => { q.poly([[x - e * 4, top - 1], [x + e * 3, top - 5], [x + e * 9, top - 3], [x + e * 10, top + 5], [x + e * 3, top + 8], [x - e * 3, top + 6]], (_, y) => lit(y < top - 1 ? ember : rust, t)); q.rect(x + e * 3 - 1, top, 3, 3, lit(umber, t)); q.line(x - e * 2, top + 5, x + e * 9, top + 4, lit(umber, t)) })
    const hang = (at: Pt[], t: number) => before(p, q => { limb(q, at, 6, lit(skin, t), 5); q.line(at[0][0] - 1, at[0][1], at[1][0] - 1, at[1][1], lit(skin, 1.3 * t)); const [x, y] = at[2]; bar(q, [(at[1][0] + x) / 2, (at[1][1] + y) / 2], [x, y - 1], 7, coal); q.ellipse(x, y + 2, 3, 3, lit(hex('#8ab4ee'), t)); for (const u of [-2, 0, 2]) q.line(x + u, y + 3, x + u + (u > 0 ? 0 : -1), y + 7, lit(hex('#8ab4ee'), t), 1) })
    const mask = () => before(p, q => {
      if (side) { q.poly([[cx - 6, hy - 6], [cx + 4, hy - 7], [cx + 8, hy - 2], [cx + 8, hy + 3], [cx + 5, hy + 9], [cx - 4, hy + 8]], coal); q.poly([[cx + 2, hy - 2], [cx + 9, hy - 1], [cx + 7, hy + 2]], umber); q.rect(cx + 5, hy, 3, 1, hex('#ff7a3c')); q.rect(cx + 4, hy + 4, 4, 1, rust); q.rect(cx + 4, hy + 6, 3, 1, rust); return }
      q.ellipse(cx, hy, 8, 9.5, back ? umber : coal); if (back) return
      for (const u of [-1, 1]) { q.poly([[cx + u * 7, hy - 4], [cx + u, hy], [cx + u * 2, hy + 3], [cx + u * 7, hy + 1]], umber); q.line(cx - 0.5 + u * 5.5, hy - 1, cx - 0.5 + u * 2.5, hy + 1, hex('#ff7a3c')) } for (const v of [4, 6, 8]) q.rect(cx - 3 + (v > 7 ? 1 : 0), hy + v, v > 7 ? 4 : 6, 1, rust)
    })
    const bob = Math.sin(a) * 1.5, torso = (w: number) => before(p, q => { q.poly([[cx - w, top], [cx + w, top], [cx + w - 2, 60 + d], [cx - w + 2, 60 + d]], slab(umber, cx - w, w * 2)); for (const v of [7, 11, 15]) q.line(cx - w + 2, top + v, cx + w - 3, top + v, rust) })
    if (side) {
      moon(20, 21 + bob, 16); boot(cx + 1 - s * 5, s > 0 ? 0 : s ? 2 : 0, 0.75); hang([[cx + 4, top + 5], [cx + 11 - s * 2, top + 12], [cx + 15 - s * 3, top + 21]], 0.8); boot(cx - 1 + s * 5, s > 0 ? 2 : 0, 1)
      torso(8); skirt(7)
      locks([[-4, -12, 3], [-5, -13, -4], [-5, -12, -10], [-4, -9, -15], [-2, -6, -19], [0, -2, -22], [2, 2, -21], [4, 5, -17], [5, 7, -11], [-3, -6, -11], [1, 1, -14]], umber)
      mask(); locks([[-3, -5, 15], [1, -1, 13], [-6, -6, 10]], umber)
      staff(cx + 26, 46 + s); before(p, q => { limb(q, [[cx, top + 8], [cx + 11, top + 15], [cx + 24, top + 7 + s]], 6.5, skin, 5); q.line(cx, top + 6, cx + 11, top + 13, lit(skin, 1.3)); bar(q, [cx + 15, top + 12], [cx + 21, top + 9 + s], 7, coal); q.rect(cx + 23, top + 4 + s, 5, 6, hex('#8ab4ee')); q.rect(cx + 23, top + 7 + s, 5, 1, skin) }); pauldron(cx - 4, 1, 0.75); petals(cx + 8, top + 2, [[-20, -9, 5], [-23, 5, 5], [-12, 15, 4.5], [9, -9, 3.4], [9, 9, 3.4]]); glass(cx + 9, top + 2, 3.8); return
    }
    const e = back ? -1 : 1
    if (!back) moon(cx + 20, 21 + bob, 17)
    for (const u of [-1, 1]) boot(cx + u * 6, u * s > 0 ? 3 : 0, u > 0 ? 0.8 : 1)
    const reach = () => { staff(cx - e * 29, 42 + s); before(p, q => { const w = -e; limb(q, [[cx + w * 10, top + 6], [cx + w * 19, top + 12], [cx + w * 28, top + 3 + s]], 6.5, skin, 5); q.line(cx + w * 11, top + 4, cx + w * 19, top + 10, lit(skin, 1.3)); bar(q, [cx + w * 21, top + 10], [cx + w * 25, top + 6 + s], 7, coal); q.rect(cx + w * 29 - 2, top + s, 5, 6, hex('#8ab4ee')); q.rect(cx + w * 29 - 2, top + 3 + s, 5, 1, skin) }) }
    if (back) reach()
    torso(11); skirt(11); hang([[cx + e * 12, top + 6], [cx + e * 19, top + 16], [cx + e * 21, top + 25 + s]], 1); pauldron(cx - 9, -1, 0.75); pauldron(cx + 9, 1, 0.65); if (!back) reach()
    const crown = [[-7, -11, 1], [7, 11, 1], [-7, -13, -6], [7, 13, -7], [-6, -11, -13], [6, 12, -14], [-4, -8, -18], [4, 7, -19], [-2, -4, -22], [2, 4, -23], [0, 0, -19], [-5, -5, -10], [5, 6, -10]]
    if (back) { petals(cx, top + 4, [[-22, -11, 5], [22, -11, 5], [-23, 5, 5], [23, 5, 5]]); mask(); locks(crown, umber); locks([[-5, -3, 12], [0, 0, 15], [5, 3, 12]], umber); before(p, q => { q.ellipse(cx, top + 9, 4.5, 4.5, steel); q.ellipse(cx, top + 9, 2.6, 2.6, umber) }); moon(cx - 24, 21 + bob, 17); return }
    locks(crown, umber); mask(); locks([[-7, -2, 12], [7, 2, 12], [-5, -1, 9]], umber); petals(cx, top + 5, [[-23, -12, 5], [23, -12, 5], [-25, 3, 5], [25, 3, 5], [-15, 16, 4.5], [15, 16, 4.5]]); glass(cx, top + 5, 5.6)
  }, spark(p, view, step) {
    const s = legs(step), side = view === 'side', x = side ? 68 : view === 'back' ? 75 : 17, y = (side ? 25 : 21) + s, hot = hex('#dff0ff'), cool = hex('#7fa8ff')
    const bolts: Pt[][] = [[[-4, -3], [-7, -6], [-6, -9], [-10, -12]], [[3, -4], [5, -8], [3, -11], [6, -15]], [[5, 1], [9, -1], [10, 3], [13, 2]], [[-5, 2], [-9, 1], [-10, 5], [-13, 6]]]
    bolts.forEach((b, i) => { if ((i + step) % 3) for (let k = 0; k + 1 < b.length; k++) p.line(x + b[k][0], y + b[k][1], x + b[k + 1][0], y + b[k + 1][1], k < 1 ? cool : hot) })
    p.rect(x - 1, y - 1, 2, 2, WHITE)
  } },

  /** The heir of the black blade: a dead lord as wide as a gate in black plate piped with gold, horns on his helm, a skull in it, other skulls on his belt and on poles behind him, and a great dark sword with pale cracks all through it. */
  korlash: { w: 116, h: 90, body: 52, paint(p, view, step) {
    const s = legs(step), d = sink(step), foot = 87, back = view === 'back', side = view === 'side'
    const plate = hex('#3f3540'), night = hex('#241e29'), gloss = hex('#8f7f88'), gilt = hex('#d8ac3e'), bone = hex('#96704c'), horn = hex('#8d8083'), wine = hex('#4a2530')
    const cx = side ? 52 : 58, top = 39 + d, hy = (side ? 25 : 29) + d
    const skull = (q: Pixels, x: number, y: number, t = 1) => { q.ellipse(x, y, 3.6, 3.4, lit(bone, t)); q.rect(x - 2, y + 2, 4, 3, lit(bone, t * 0.85)); q.rect(x - 2, y, 1, 2, INK); q.rect(x + 1, y, 1, 2, INK); q.rect(x - 1, y + 4, 1, 1, INK); q.rect(x + 1, y + 4, 1, 1, INK) }
    const pole = (x: number, y: number, x1: number, y1: number, on: boolean) => before(p, q => { bar(q, [x, y], [x1, y1], 3.4, wine, 1.6); if (on) { const w = s; for (const u of [-3, 0, 3]) q.line(x1 + u, y1 + 2, x1 + u * 1.5 + w, y1 + 10, hex('#5d3a34')); skull(q, x1, y1 + 2, 1.05) } })
    // A plate that laps over the next, piped along its lower edge.
    const lame = (q: Pixels, x: number, y: number, rx: number, ry: number, t = 1) => { q.ellipse(x, y, rx, ry, lit(gilt, t)); q.ellipse(x, y - 1.6, rx - 0.6, ry - 0.6, (u, v) => { const k = ((u - x) / rx) * 0.5 + ((v - y) / ry) * 0.85; return lit(k < -0.62 ? gloss : k > 0.25 ? night : plate, t) }) }
    // The plate at the shoulder runs out to a point, as if it were a shield of its own.
    const guard = (x: number, y: number, e: number, t = 1) => before(p, q => { const at = (k: number): Pt[] => [[-11, -5], [-4, -10], [6, -8], [12, 0], [10, 6], [3, 8], [-3, 14], [-9, 6]].map(([u, v]) => [x + e * u * k, y + v * k] as Pt); q.poly(at(1), lit(gilt, t)); q.poly(at(0.84), (u, v) => { const k = ((u - x) / 11) * 0.5 + ((v - y) / 11) * 0.85; return lit(k < -0.5 ? gloss : k > 0.3 ? night : plate, t) }); q.line(x - e * 7, y + 3, x + e * 6, y - 3, lit(night, t)) })
    const leg = (x: number, lift: number, t: number) => before(p, q => { bar(q, [x, 62], [x, foot - 4 - lift], 11, lit(plate, t), 9); q.ellipse(x, 69 - lift * 0.5, 5.5, 4, lit(gilt, t)); q.ellipse(x, 68 - lift * 0.5, 5, 3.6, lit(plate, t * 1.15)); q.rect(x - 5, foot - 5 - lift, side ? 13 : 10, 5, lit(night, t)); q.rect(x - 5, foot - 5 - lift, side ? 11 : 10, 1, lit(gilt, t)); q.line(x - 3, 72 - lift, x - 3, 78 - lift, lit(gloss, t * 0.8)) })
    const tassets = (half: number) => before(p, q => { q.poly([[cx - half, 58 + d], [cx + half, 58 + d], [cx + half + 2, 74 + d], [cx + half * 0.4 + s, 77 + d], [cx, 74 + d], [cx - half * 0.4 + s, 78 + d], [cx - half - 2, 74 + d]], x => { const k = (Math.round(x - cx) + 90) % 6; return k < 1 ? hex('#16121c') : k === 3 ? hex('#57424e') : hex('#3a2c38') }) })
    // The sword: cracked as old mud is, thorned at the guard and again a third of the way up, and bent at its tip.
    const sword = (x: number, y: number, e: number) => before(p, q => {
      const X = (u: number, v: number): Pt => [x + e * u, y + v]
      q.poly([X(-5, -5), X(3, -7), X(-9, -33), X(-13, -38), X(-22, -41), X(-20, -36), X(-17, -29)], (a, b) => { const u = (a - x) * e, t = (b - y) * 0.42 - u - 1.5; return t > 3.4 ? hex('#5e5160') : hex('#241d2a') })
      for (const [u, v, u1, v1] of [[-3, -8, -6, -13], [-6, -13, -4, -15], [-6, -13, -9, -18], [-9, -18, -7, -21], [-9, -18, -12, -22], [-10, -23, -12, -28], [-12, -28, -10, -30], [-12, -28, -15, -33], [-15, -34, -17, -38], [0, -8, -3, -13], [-3, -13, -4, -18], [-4, -18, -7, -21], [-7, -24, -8, -29], [-8, -29, -12, -33]]) q.line(x + e * u, y + v, x + e * u1, y + v1, hex('#d8c9b4'))
      for (const [v, u, k] of [[-5, -1, 9], [-23, -9.5, 7]]) { q.poly([X(u - k, v + 4), X(u - 3, v - 1), X(u + 3, v - 3), X(u + k, v - 5), X(u + k - 2, v - 1), X(u + 3, v + 1), X(u - 3, v + 3)], horn); q.line(x + e * (u - 3), y + v + 1, x + e * (u + 3), y + v - 1, lit(horn, 1.3)) }
      bar(q, X(0, -3), X(4, 7), 3.4, wine); q.ellipse(x + e * 4, y + 7, 2.4, 2.4, horn)
    })
    const fist = (x: number, y: number) => before(p, q => { q.ellipse(x, y, 4.5, 4, plate); for (const u of [-3, -1, 1]) q.rect(x + u, y, 1, 3, INK); q.rect(x - 3, y - 2, 6, 1, gloss) })
    const spikes = (list: number[][]) => before(p, q => { for (const [x, y, u, v] of list) bar(q, [cx + x, y + d], [cx + u, v + d], 4, wine, 0.8) })
    const horns = (q: Pixels, x: number, e: number, k = 1) => { const c = curve([[x, hy - 1], [x + e * 8 * k, hy + 1], [x + e * 13 * k, hy - 5], [x + e * 12 * k, hy - 13], [x + e * 9 * k, hy - 19]]); c.forEach(([a, b], i) => { const r = 3.6 - (i / c.length) * 3; q.ellipse(a, b, r, r, (_, v) => (i % 9 < 1 && i < 40 ? hex('#5f5459') : v < b - r * 0.2 ? lit(horn, 1.25) : horn)) }) }
    if (side) {
      spikes([[-8, 40, -20, 24], [-8, 44, -24, 32], [-9, 50, -25, 43]]); pole(cx - 9, 46 + d, cx - 17, 14 + d, true); pole(cx - 3, 44 + d, cx - 7, 8 + d, false)
      leg(cx + 2 - s * 6, s < 0 ? 3 : 0, 0.72); before(p, q => { limb(q, [[cx + 4, top + 10], [cx + 12 - s * 2, top + 20], [cx + 17 - s * 3, top + 27]], 9, lit(plate, 0.7), 7) }); leg(cx - 1 + s * 6, s > 0 ? 3 : 0, 1); tassets(10)
      before(p, q => { q.ellipse(cx + 1, 50 + d, 14, 15, gilt); q.ellipse(cx + 1, 48.5 + d, 13.6, 14.5, (x, y) => { const k = (x - cx - 1) * 0.05 - (y - 46) * 0.06; return (Math.round(y - x * 0.4) + 90) % 7 < 1 ? night : k > 0.62 ? gloss : x < cx - 4 ? night : plate }) })
      before(p, q => { skull(q, cx - 5, 62 + d); skull(q, cx + 3, 64 + d, 0.9) })
      before(p, q => horns(q, cx + 8, 1, 0.55)); before(p, q => { q.rect(cx, hy + 4, 8, 9, night); q.ellipse(cx + 5, hy, 8, 8, ball(plate, cx + 5, hy, 8, 8)); q.rect(cx + 5, hy, 8, 9, bone); q.rect(cx + 12, hy + 1, 2, 3, bone); q.rect(cx + 8, hy + 1, 3, 3, INK); q.rect(cx + 9, hy + 2, 1, 1, hex('#ff9a3c')); q.rect(cx + 7, hy + 6, 6, 1, INK); q.rect(cx + 9, hy + 6, 1, 3, INK); q.rect(cx + 11, hy + 6, 1, 3, INK); q.rect(cx + 3, hy - 1, 11, 2, night); q.rect(cx + 12, hy + 4, 1, 1, INK) }); before(p, q => horns(q, cx + 3, -1, 0.72))
      sword(cx + 33, 47 + s, -1)
      before(p, q => { lame(q, cx + 23, 49 + d + s, 7.5, 5); lame(q, cx + 16, 50 + d, 8, 6.5) }); fist(cx + 33, 48 + s); before(p, q => lame(q, cx + 8, 50 + d, 9, 8)); guard(cx, 45 + d, 1); return
    }
    const e = back ? -1 : 1, W = (u: number) => cx - e * u
    const trophies = () => { spikes([[-16, 42, -27, 27], [-13, 40, -19, 20], [14, 42, 27, 25], [11, 40, 20, 19]]); pole(W(13), 44 + d, W(23), 10 + d, true); pole(W(-7), 42 + d, W(-17), 12 + d, true) }
    if (!back) trophies()
    for (const u of [-1, 1]) leg(cx + u * 9, u * s > 0 ? 3 : 0, u > 0 ? 0.82 : 1)
    tassets(13)
    // His empty arm, at his side.
    const idle = () => { before(p, q => { limb(q, [[W(-18), top + 12], [W(-24), top + 20], [W(-23), top + 28 - s]], 9, plate, 8); q.ellipse(W(-23), top + 31 - s, 4.5, 4, night); q.rect(W(-23) - 5, top + 24 - s, 10, 1, gilt) }); before(p, q => lame(q, W(-22), top + 11, 7.5, 6.5, 0.85)); guard(W(-17), top + 5, back ? -1 : 1, 0.9) }
    const armed = () => { sword(W(35), 45 + s, back ? -1 : 1); before(p, q => { lame(q, W(29), 47 + d + s, 7, 5); lame(q, W(24), 47 + d, 7.5, 6.5) }); fist(W(35), 46 + s); before(p, q => lame(q, W(20), 43 + d, 8.5, 8)); guard(W(16), 43 + d, back ? 1 : -1) }
    before(p, q => { q.ellipse(cx, 49 + d, 18, 17, gilt); q.ellipse(cx, 47.5 + d, 17.6, 16.5, (x, y) => { const u = x - cx, v = y - 46 - d, r = (Math.round(v + Math.abs(u) * 0.5) + 90) % 7; return back ? (Math.abs(u) < 1 ? night : r < 1 ? night : plate) : u * u * 1.4 + (v + 4) * (v + 4) < 14 - u ? gloss : r < 1 ? night : u > 8 ? night : plate }) })
    if (!back) before(p, q => { q.poly([[cx - 12, top - 2], [cx + 12, top - 2], [cx + 3, top + 5], [cx, top + 7], [cx - 3, top + 5]], gilt); q.poly([[cx - 10, top - 3], [cx + 10, top - 3], [cx + 2, top + 3], [cx, top + 5], [cx - 2, top + 3]], night) })
    before(p, q => { skull(q, W(12), 58 + d); skull(q, W(16), 65 + d, 0.9); skull(q, W(8), 66 + d, 1.1) })
    idle(); armed()
    for (const u of [-1, 1]) before(p, q => horns(q, cx + u * 5, u))
    before(p, q => {
      q.ellipse(cx, hy, 8.5, 9, ball(plate, cx, hy, 8.5, 9)); q.rect(cx - 1, hy - 9, 2, back ? 17 : 7, back ? night : gloss); if (back) { q.rect(cx - 8, hy + 4, 16, 1, gilt); return }
      q.poly([[cx - 6, hy - 1], [cx + 6, hy - 1], [cx + 6, hy + 5], [cx + 4, hy + 10], [cx - 4, hy + 10], [cx - 6, hy + 5]], x => (x > cx + 2 ? lit(bone, 0.75) : bone)); q.rect(cx - 8, hy - 3, 16, 2, night)
      for (const u of [-5, 2]) { q.rect(cx + u, hy, 3, 3, INK); q.rect(cx + u + 1, hy + 1, 1, 1, hex('#ff9a3c')) } q.rect(cx - 1, hy + 3, 2, 2, INK); q.rect(cx - 4, hy + 6, 8, 1, INK); for (const u of [-3, -1, 1, 3]) q.rect(cx + u, hy + 6, 1, 3, INK)
    })
    if (back) trophies()
  } },

  /** An artificer caught halfway out of somewhere: a brown steel helm with a comb of thorns and two red eyes, bare arms in blue gloves thrown up, each in a ball of white light, a square of the same light in his breastplate, little panes of it wheeling about him, and a torn red cloak in a wind nobody else feels. */
  venser: { w: 100, h: 84, body: 52, glow: 0.12, paint(p, view, step) {
    const s = legs(step), d = sink(step), foot = 81, back = view === 'back', side = view === 'side', a = (step * Math.PI) / 2
    const helm = hex('#82694a'), shade = hex('#463730'), sheen = hex('#ecd49c'), flesh = hex('#c98d5c'), blue = hex('#5f9fe0'), robe = hex('#4b3a30'), dark = hex('#2b2220'), red = hex('#9a3b25'), lava = hex('#d9662e')
    const cx = side ? 46 : 50, top = 35 + d, hy = 25 + d
    const cloth: Fill = (x, y) => { const k = (((Math.round(x * 0.5 + y + Math.sin(x * 0.3) * 2) % 9) + 9) % 9); return k < 3 ? hex('#6a2419') : k === 5 && Math.sin(x * 0.35 + y * 0.9) > 0 ? lava : k > 6 ? hex('#842f20') : red }
    const cloak = (e: number, wide: number) => before(p, q => { const w = (i: number) => Math.sin(a + i) * 2; q.poly([[cx - e * 6, top], [cx + e * 10, top + 1], [cx + e * (wide * 0.6), top + 7 + w(0)], [cx + e * wide, top + 8 + w(1)], [cx + e * (wide - 6), top + 14 + w(2)], [cx + e * (wide + 1), top + 20 + w(3)], [cx + e * (wide - 9), top + 23 + w(4)], [cx + e * (wide - 5), top + 32 + w(5)], [cx + e * (wide * 0.5), top + 31 + w(1)], [cx + e * 9, top + 38], [cx - e * 7, top + 28]], cloth) })
    const gown = (l: number, r: number) => before(p, q => q.poly([[cx - l, 52 + d], [cx + l, 52 + d], [cx + r + s, foot - 4], [cx + r - 4 + s, foot - 1], [cx + r * 0.4, foot - 5], [cx + s * 2, foot], [cx - r * 0.5, foot - 4], [cx - r + 2 + s, foot], [cx - r + s, foot - 6]], (x, y) => { const k = (Math.round(x - (x - cx) * (y - 52) * 0.012) + 90 + (y > 64 ? s : 0)) % 7; return k < 2 ? dark : k === 4 ? hex('#7a5c40') : robe }))
    const shoe = (x: number, lift: number) => before(p, q => { q.rect(x - 3, foot - 4 - lift, side ? 9 : 7, 4, shade); q.rect(x - 3, foot - 4 - lift, side ? 7 : 6, 1, helm) })
    const chest = (w: number) => before(p, q => { q.poly([[cx - w, top], [cx + w, top], [cx + w - 1, top + 11], [cx + w - 4, top + 20], [cx - w + 4, top + 20], [cx - w + 1, top + 11]], (x, y) => { const k = (Math.round(y + Math.abs(x - cx) * 0.5) + 90) % 6; return k < 1 ? dark : x < cx - w * 0.3 ? helm : x > cx + w * 0.5 ? shade : lit(helm, 0.8) }) })
    const shell = (x: number, y: number, t: number, e = 1) => { for (const [u, v, k] of [[3, 4, 0.62], [1, 1, 0.8], [-1, -2, 1]]) before(p, q => { q.poly([[x + e * (u - 7), y + v - 3], [x + e * (u - 1), y + v - 5], [x + e * (u + 6), y + v - 2], [x + e * (u + 8), y + v + 4], [x + e * (u + 1), y + v + 2], [x + e * (u - 6), y + v + 3]], lit(helm, k * t * 1.1)); q.line(x + e * (u - 5), y + v - 3, x + e * (u + 4), y + v - 3, lit(k > 0.9 ? sheen : helm, t)) }) }
    // Bare to the elbow, then a bracer with thorns, then a blue glove with its fingers spread.
    const arm = (at: Pt[], open: Pt, t = 1) => before(p, q => {
      limb(q, at, 7, lit(flesh, t), 5.5); const [u, v] = [at[1], at[2]], n = Math.hypot(v[0] - u[0], v[1] - u[1]), dx = (v[0] - u[0]) / n, dy = (v[1] - u[1]) / n
      bar(q, [u[0] + dx * n * 0.3, u[1] + dy * n * 0.3], [u[0] + dx * n * 0.85, u[1] + dy * n * 0.85], 8, lit(shade, t), 8); for (const k of [0.4, 0.6, 0.8]) { bar(q, [u[0] + dx * n * k - dy * 4, u[1] + dy * n * k + dx * 4], [u[0] + dx * n * k + dy * 4, u[1] + dy * n * k - dx * 4], 1.3, lit(helm, t)) }
      q.ellipse(v[0], v[1], 3.6, 3.6, lit(blue, t)); for (const k of [-0.9, -0.35, 0.2, 0.75]) { const c = Math.cos(k), m = Math.sin(k), fx = open[0] * c - open[1] * m, fy = open[0] * m + open[1] * c; bar(q, v, [v[0] + fx * 8, v[1] + fy * 8], 2.4, lit(blue, t * 1.15), 1.6) } q.ellipse(v[0], v[1], 1.6, 1.6, hex('#bfe0ff'))
    })
    const head = () => before(p, q => {
      if (side) {
        for (const [x, y, u, v] of [[-7, -1, -11, -3], [-6, -6, -10, -10], [-1, -9, -3, -14], [4, -9, 5, -14]]) q.poly([[cx + x - 1.5, hy + y + 1.5], [cx + x + 1.5, hy + y - 1], [cx + u, hy + v]], shade)
        q.ellipse(cx, hy, 8.5, 10, ball(helm, cx, hy, 8.5, 10)); q.poly([[cx + 2, hy - 2], [cx + 9, hy - 1], [cx + 10, hy + 3], [cx + 8, hy + 10], [cx + 1, hy + 9]], flesh); q.rect(cx + 8, hy + 1, 3, 3, flesh); q.poly([[cx - 2, hy - 4], [cx + 9, hy - 5], [cx + 11, hy], [cx + 3, hy], [cx, hy + 10], [cx - 4, hy + 9]], helm); q.line(cx + 1, hy, cx + 1, hy + 8, dark); q.rect(cx + 6, hy, 3, 2, dark); q.rect(cx + 7, hy, 2, 2, hex('#ff3a24')); q.rect(cx + 6, hy + 6, 4, 1, dark); q.rect(cx - 2, hy - 7, 4, 1, sheen); return
      }
      for (const u of [-1, 1]) for (const [x, y, k, v] of [[8, 0, 12, -3], [7, -5, 11, -9], [4, -9, 6, -14]]) q.poly([[cx + u * x, hy + y + 2], [cx + u * (x - 2), hy + y - 1], [cx + u * k, hy + v]], shade)
      q.ellipse(cx, hy, 9, 11, ball(helm, cx, hy, 9, 11)); q.rect(cx - 1, hy - 11, 2, back ? 20 : 11, dark); q.ellipse(cx - 4, hy - 6, 1.2, 2.5, sheen); if (back) return
      q.poly([[cx - 6, hy - 1], [cx + 6, hy - 1], [cx + 5, hy + 7], [cx + 2, hy + 11], [cx - 2, hy + 11], [cx - 5, hy + 7]], x => (x > cx + 2 ? lit(flesh, 0.72) : flesh)); q.rect(cx - 7, hy - 2, 14, 2, shade); q.rect(cx - 1, hy - 2, 2, 7, helm)
      for (const u of [-5, 2]) { q.rect(cx + u, hy, 3, 4, dark); q.rect(cx + u, hy + 1, 3, 2, hex('#ff3a24')); q.rect(cx + u + 1, hy + 1, 1, 1, hex('#ffc08a')) } for (const u of [-7, 5]) q.rect(cx + u, hy, 2, 7, helm); q.rect(cx - 2, hy + 7, 4, 2, dark); q.rect(cx - 1, hy + 7, 2, 1, WHITE)
    })
    if (side) {
      arm([[cx + 2, top + 5], [cx + 18, top - 4], [cx + 21 + s, top - 18]], [0.3, -0.95], 0.78); cloak(-1, 34); shoe(cx - 2 - s * 5, s < 0 ? 2 : 0); shoe(cx + s * 5, s > 0 ? 2 : 0); gown(7, 12); chest(8); head()
      arm([[cx - 1, top + 6], [cx + 13, top + 9], [cx + 28, top + 3 + s]], [0.95, -0.3]); shell(cx - 2, top + 3, 1); return
    }
    const e = back ? -1 : 1; if (!back) cloak(1, 38)
    for (const u of [-1, 1]) shoe(cx + u * 5, u * s > 0 ? 2 : 0); gown(9, 15)
    chest(11)
    if (!back) before(p, q => { q.poly([[cx - 11, top + 2], [cx - 15, top + 4], [cx - 21, top + 14 + s], [cx - 16, top + 15], [cx - 17, top + 24 - s], [cx - 11, top + 18], [cx - 8, top + 22]], cloth) })
    arm([[cx - e * 11, top + 4], [cx - e * 24, top - 2], [cx - e * 25, top - 18 + s]], [e * 0.6, -0.8]); arm([[cx + e * 11, top + 4], [cx + e * 21, top + 1], [cx + e * 33, top - 9 - s]], [e * 0.9, -0.45], 0.92)
    shell(cx - 12, top + 3, 1, -1); shell(cx + 12, top + 3, 0.85)
    if (back) before(p, q => { const w = (i: number) => Math.sin(a + i) * 2; q.poly([[cx - 10, top], [cx + 10, top], [cx + 13, top + 14], [cx + 14 + w(0), top + 34], [cx + 7, top + 30 + w(1)], [cx + 3, top + 40], [cx - 4, top + 33 + w(2)], [cx - 12, top + 37 + w(0)], [cx - 19 + w(1), top + 30], [cx - 27, top + 30 + w(2)], [cx - 22, top + 23], [cx - 32, top + 18 + w(3)], [cx - 16, top + 11]], cloth) })
    head()
  }, spark(p, view, step) {
    const s = legs(step), d = sink(step), back = view === 'back', side = view === 'side', cx = side ? 46 : 50, top = 35 + d, e = back ? -1 : 1, ice = hex('#9fd4ff'), a = (step * Math.PI) / 2
    const globe = (x: number, y: number, r: number) => {
      for (let v = -r; v <= r; v++) for (let u = -r; u <= r; u++) { const t = Math.hypot(u, v) / r; if (t > 1) continue; const on = p.solid(Math.round(x + u), Math.round(y + v)); if (on) shine(p, x + u, y + v, hex('#cfe9ff'), t > 0.9 ? 0.9 : 0.22); else if (t > 0.9) shine(p, x + u, y + v, WHITE, 1); else if ((((Math.atan2(v, u) + t * 2.2 - a / 2) / 1.5708) % 1 + 1) % 1 < 0.3) shine(p, x + u, y + v, t > 0.55 ? WHITE : ice, 1); else if ((Math.round(x + u) + Math.round(y + v)) % 2 === 0) shine(p, x + u, y + v, hex('#8cc6f6'), 1) }
    }
    // Small square panes, which is how a place looks from outside.
    const pane = (x: number, y: number, k: number, c: RGB) => { const q: Pt[] = [[x - k, y + 1], [x + 1, y - k], [x + k + 1, y], [x, y + k + 1]]; q.forEach((m, i) => { const n = q[(i + 1) % 4], l = Math.ceil(Math.hypot(n[0] - m[0], n[1] - m[1])); for (let j = 0; j <= l; j++) shine(p, m[0] + ((n[0] - m[0]) * j) / l, m[1] + ((n[1] - m[1]) * j) / l, c, 0.9) }) }
    if (side) { globe(cx + 22 + s, top - 22, 10); globe(cx + 34, top + 2 + s, 12) } else { globe(cx - e * 23, top - 21 + s, 10); globe(cx + e * 36, top - 12 - s, 11) }
    const n = 9; for (let i = 0; i < n; i++) { const t = (i / n) * 6.283 + (step / 4) * (6.283 / n), x = cx + Math.cos(t) * 38, y = 46 + Math.sin(t) * 29; if (y > 20 && Math.abs(x - cx) > 15) pane(Math.round(x), Math.round(y), i % 2 ? 2 : 3, i % 3 ? ice : WHITE) }
    if (back) return
    const x = side ? cx + 7 : cx, y = top + 9
    for (let v = -4; v <= 4; v++) for (let u = -4; u <= 4; u++) { const t = Math.abs(u) + Math.abs(v); if (t <= 4) shine(p, x + u * (side ? 0.5 : 1), y + v, t < 2 ? hex('#3f8ce0') : t < 4 ? WHITE : ice, 1) }
  } },

  /** A healer of Samite, dark and calm: hair bound up high in a tan band with one braid looping over and one down her shoulder, a gold circlet strung with beads, worked bronze at her breast, wide brown sleeves falling from both forearms, and both palms turned up to a rosy spray of light. */
  oriss: { w: 88, h: 82, body: 50, glow: 0.1, paint(p, view, step) {
    const s = legs(step), d = sink(step), foot = 79, back = view === 'back', side = view === 'side', w = [0, 1, 0, -1][step % 4]
    const skin = hex('#9c6040'), warm = hex('#e09a66'), dusk = hex('#6b3c2c'), hair = hex('#40221f'), rust = hex('#94502e'), band = hex('#d8ac78'), gold = hex('#ecc868'), bronze = hex('#8a7a4c'), gown = hex('#7a5c40'), fold = hex('#4f382c'), sleeve = hex('#8a6434')
    const cx = side ? 40 : 44, top = 38 + d, hy = 28 + d
    const plait = (q: Pixels, at: Pt[], wide = 4.4) => curve(at).forEach(([x, y], i) => q.ellipse(x, y, wide / 2 - (i % 7 < 2 ? 0.6 : 0), wide / 2 - (i % 7 < 2 ? 0.6 : 0), i % 7 < 2 ? hair : i % 7 < 5 ? rust : lit(rust, 0.8)))
    const skirt = (l: number, r: number) => before(p, q => q.poly([[cx - l, 52 + d], [cx + l, 52 + d], [cx + r + w, foot - 2], [cx + r - 3, foot + 1], [cx - r + 3, foot + 1], [cx - r + w, foot - 2]], (x, y) => { const k = (Math.round(x - (x - cx) * (y - 52) * 0.014) + 90 + (y > 64 ? s : 0)) % 8; return y > foot - 3 ? gold : k < 2 ? fold : (Math.round(x) * 3 + Math.round(y) * 5) % 11 < 1 ? bronze : k > 5 ? lit(gown, 1.15) : gown }))
    const shoe = (x: number, lift: number) => before(p, q => q.rect(x - 2, foot - 2 - lift, side ? 8 : 6, 3, dusk))
    const bodice = (l: number) => before(p, q => {
      q.poly([[cx - l, top + 1], [cx + l, top + 1], [cx + l - 2, top + 15], [cx - l + 2, top + 15]], x => (x > cx + l * 0.4 ? lit(gown, 0.8) : gown)); q.rect(cx - l + 1, top + 14, l * 2 - 2, 2, gold); if (back) { q.line(cx, top + 2, cx, top + 13, fold); return }
      // The worked bronze, in scrolls.
      const pale = hex('#d2c28a'); q.poly([[cx - l, top + 4], [cx + l, top + 4], [cx + l - 1, top + 10], [cx, top + 12], [cx - l + 1, top + 10]], bronze); for (let i = -l + 2; i < l - 1; i += 4) { q.rect(cx + i, top + 5, 3, 1, pale); q.rect(cx + i, top + 6, 1, 3, pale); q.rect(cx + i + 2, top + 7, 1, 2, fold) } q.line(cx - l + 1, top + 10, cx, top + 12, gold); q.line(cx, top + 12, cx + l - 2, top + 10, gold)
    })
    // The arm bare above, with a band of bronze, and the sleeve hung from the forearm.
    const arm = (at: Pt[], drop: number, t = 1) => {
      const [u, v] = [at[1], at[2]], e = Math.sign(v[0] - u[0]) || 1
      before(p, q => q.poly([[u[0] - e * 4, u[1] - 2], [v[0] - e * 4, v[1]], [v[0] - e * 6, v[1] + drop * 0.35 + w], [(u[0] + v[0]) / 2, u[1] + drop * 0.7], [u[0] + e * 2 + w, u[1] + drop * 1.45], [u[0] + e, u[1] + drop * 1.1], [u[0] - e * 3 + w, u[1] + drop * 1.25], [u[0] - e * 5, u[1] + 6]], (x, y) => { const k = (((Math.round((x - u[0]) * e * (1 + (y - u[1]) * 0.035)) % 6) + 6) % 6); return lit(k < 2 ? fold : k === 4 ? hex('#b98a4a') : sleeve, t) }))
      before(p, q => { limb(q, at, 6, lit(skin, t), 4.5); q.line(at[0][0], at[0][1] - 2, u[0], u[1] - 2, lit(warm, t)); q.line(u[0], u[1] - 2, v[0], v[1] - 2, lit(warm, t)); const mx = (at[0][0] + u[0]) / 2, my = (at[0][1] + u[1]) / 2; bar(q, [mx - 2, my - 1], [mx + 2, my + 1], 7, lit(bronze, t)); q.rect(mx - 1, my - 2, 1, 4, lit(gold, t)); bar(q, [v[0] - e * 6, v[1] - 0.5], [v[0] - e * 3, v[1] - 0.5], 6, lit(gold, t)); q.rect(v[0] - e * 5, v[1] - 2, 1, 4, lit(bronze, 0.8 * t)) })
      // Palm up, fingers a little curled.
      before(p, q => { q.ellipse(v[0] + e, v[1], 3, 2.3, lit(skin, t)); for (const [a, b] of [[7, -3], [7, -1], [6, 1]]) q.line(v[0] + e * 2, v[1] + b * 0.5, v[0] + e * a, v[1] + b, lit(b === -3 ? warm : skin, t)); q.line(v[0], v[1] - 1, v[0] + e * 2, v[1] - 5, lit(warm, t), 1) })
    }
    // Hair bound high: the bun behind its band, and the braid that leaps out of it and back.
    const bun = (x: number, y: number, e: number) => {
      before(p, q => plait(q, [[x + e * 2, y - 2], [x + e * 8, y - 6 - d], [x + e * 14, y - 3], [x + e * 17 + w, y + 6], [x + e * 15 + w, y + 14], [x + e * 10 + w, y + 15], [x + e * 9, y + 9]], 3.8)); before(p, q => { q.ellipse(x, y, 6.5, 5.5, ball(hair, x, y, 6.5, 5.5)); q.line(x - 3, y - 3, x + 3, y - 2, rust); q.line(x - 4, y, x + 2, y + 1, rust) })
    }
    if (side) {
      arm([[cx + 1, top + 4], [cx + 9, top + 10], [cx + 22, top + 5 - s]], 12, 0.75); shoe(cx - 2 - s * 4, s < 0 ? 1 : 0); shoe(cx + s * 4, s > 0 ? 1 : 0); skirt(6, 11); bodice(6)
      before(p, q => { q.rect(cx - 2, top - 5, 5, 7, dusk) }); bun(cx - 8, hy - 11, -1)
      before(p, q => { q.poly([[cx - 2, hy - 7], [cx + 6, hy - 7], [cx + 8, hy - 2], [cx + 7, hy], [cx + 10, hy + 3], [cx + 8, hy + 5], [cx + 8, hy + 8], [cx + 5, hy + 11], [cx - 1, hy + 9], [cx - 3, hy + 2]], x => (x > cx + 6 ? warm : skin)); q.rect(cx + 5, hy, 3, 1, INK); q.rect(cx + 6, hy + 1, 1, 1, INK); q.line(cx + 4, hy - 3, cx + 7, hy - 2, hair); q.rect(cx + 7, hy + 6, 2, 1, hex('#a8443c')) })
      before(p, q => { q.poly([[cx + 6, hy - 8], [cx + 2, hy - 12], [cx - 4, hy - 13], [cx - 9, hy - 8], [cx - 9, hy], [cx - 5, hy + 6], [cx - 2, hy + 4], [cx, hy - 3], [cx + 7, hy - 5]], (x, y) => ((Math.round(x + y * 1.4) + 90) % 6 < 1 ? rust : hair)) }); before(p, q => bar(q, [cx - 1, hy - 14], [cx - 9, hy - 6], 4, band))
      before(p, q => { q.line(cx + 7, hy - 5, cx - 4, hy - 2, gold, 1); q.ellipse(cx + 5, hy - 6, 1.6, 1.6, gold); q.ellipse(cx - 2, hy + 1, 2, 2.8, skin) }); for (const [x, l] of [[2, 11], [-1, 14]]) for (let i = 0; i < l; i++) p.set(cx + x + (i > 8 ? w : 0), hy - 2 + i, i % 3 === 1 ? gold : i % 3 ? rust : band)
      before(p, q => plait(q, [[cx - 5, hy + 4], [cx - 5, top + 2], [cx - 3, top + 9], [cx - 2 + w, top + 17]], 4.4)); arm([[cx - 1, top + 5], [cx + 7, top + 13], [cx + 25, top + 10 + s]], 15); return
    }
    const e = back ? -1 : 1
    for (const u of [-1, 1]) shoe(cx + u * 5 - 1, u * s > 0 ? 1 : 0)
    skirt(9, 15); bodice(9); before(p, q => { q.ellipse(cx - 8, top + 3, 4, 3.5, skin); q.ellipse(cx + 8, top + 3, 4, 3.5, lit(skin, 0.85)); q.rect(cx - 3, top - 4, 6, 7, dusk) })
    arm([[cx - e * 9, top + 4], [cx - e * 20, top + 8], [cx - e * 32, top + 2 + s]], 17); arm([[cx + e * 9, top + 4], [cx + e * 17, top + 12], [cx + e * 31, top + 10 - s]], 15, 0.9)
    bun(cx + e * 3, hy - 14, e)
    if (back) {
      before(p, q => q.ellipse(cx, hy, 9, 11, (x, y) => ((Math.round(x + y * 0.5) + 90) % 5 < 1 ? rust : hair))); before(p, q => { q.poly([[cx - 8, hy - 9], [cx, hy - 13], [cx + 8, hy - 9], [cx + 8, hy - 6], [cx, hy - 9], [cx - 8, hy - 6]], band) }); p.line(cx - 8, hy - 1, cx, hy + 1, gold); p.line(cx, hy + 1, cx + 8, hy - 1, gold); before(p, q => plait(q, [[cx - 3, hy + 7], [cx - 5, top + 4], [cx - 9, top + 9], [cx - 8 + w, top + 18]], 4.6)); return
    }
    before(p, q => q.ellipse(cx, hy - 2, 9.5, 11, hair))
    before(p, q => {
      q.poly([[cx - 6, hy - 6], [cx + 6, hy - 6], [cx + 7, hy], [cx + 5, hy + 7], [cx + 2, hy + 11], [cx - 2, hy + 11], [cx - 5, hy + 7], [cx - 7, hy]], x => (x < cx - 4 ? warm : x > cx + 3 ? dusk : skin))
      for (const u of [-1, 1]) { const x = u < 0 ? cx - 6 : cx + 2; q.rect(x, hy, 4, 1, INK); q.rect(x + 1, hy + 1, 3, 1, WHITE); q.rect(u < 0 ? x + 2 : x + 1, hy + 1, 1, 1, INK); q.line(x, hy - 3, x + 3, hy - 3, hair) } q.rect(cx, hy + 3, 1, 2, dusk); q.rect(cx - 2, hy + 7, 4, 1, hex('#a8443c')); q.rect(cx - 1, hy + 8, 2, 1, hex('#c4685a'))
    })
    before(p, q => { q.poly([[cx - 8, hy - 1], [cx - 9, hy - 8], [cx - 4, hy - 13], [cx + 4, hy - 13], [cx + 9, hy - 8], [cx + 8, hy - 1], [cx + 5, hy - 6], [cx, hy - 8], [cx - 5, hy - 6]], (x, y) => ((Math.round(x - y * 0.6) + 90) % 5 < 1 ? rust : hair)) }); before(p, q => q.poly([[cx - 6, hy - 11], [cx - 2, hy - 15], [cx + 5, hy - 15], [cx + 8, hy - 10], [cx + 4, hy - 12], [cx - 2, hy - 12]], band))
    p.line(cx - 7, hy - 5, cx, hy - 6, gold); p.line(cx, hy - 6, cx + 7, hy - 5, gold); p.rect(cx - 1, hy - 8, 2, 4, gold); p.rect(cx - 3, hy - 7, 1, 1, gold); p.rect(cx + 2, hy - 7, 1, 1, gold)
    for (const x of [-8, 7]) for (let i = 0; i < 13; i++) p.rect(cx + x + (i > 8 ? w : 0), hy - 3 + i, 1, 1, i % 3 === 1 ? gold : i % 3 ? rust : band)
    // A chain at her throat, with a drop, and the long braid over one shoulder.
    p.line(cx - 4, top, cx, top + 3, gold); p.line(cx, top + 3, cx + 4, top, gold); p.rect(cx, top + 4, 1, 10, gold); p.rect(cx - 1, top + 5, 2, 2, WHITE)
    before(p, q => plait(q, [[cx + 9, hy + 8], [cx + 8, top + 3], [cx + 6, top + 10], [cx + 8 + w, top + 19]], 4.4))
  }, spark(p, view, step) {
    const s = legs(step), d = sink(step), back = view === 'back', side = view === 'side', cx = side ? 40 : 44, top = 38 + d, e = back ? -1 : 1, rose = hex('#ffb3a0'), blush = hex('#f58e8a'), cream = hex('#fff0dc')
    // A fountain: it goes up from the palm and falls to both sides.
    const spray = (x: number, y: number, k: number) => {
      for (let i = 0; i < 30; i++) { const t = ((i * 7 + step * 7.5) % 30) / 30, a = Math.sin(i * 2.4), u = a * t * 13 * k, v = -5 - Math.sin(t * 2.5) * (19 + 5 * Math.cos(i * 1.7)), c = i % 3 ? (i % 3 > 1 ? rose : blush) : cream; shine(p, x + u, y + v, c, 0.9); if (i % 2) shine(p, x + u, y + v + 1, c, 0.9); if (i % 5 === 0) { shine(p, x + u + 1, y + v, WHITE, 1); shine(p, x + u + 1, y + v + 1, c, 0.9) } }
      for (let v = -2; v <= 2; v++) for (let u = -2; u <= 2; u++) if (Math.abs(u) + Math.abs(v) < 3) shine(p, x + u, y - 4 + v, Math.abs(u) + Math.abs(v) < 2 ? WHITE : rose, 1)
    }
    if (side) { spray(cx + 29, top + 9 + s, 0.8); return }
    spray(cx - e * 35, top + 1 + s, 0.8); spray(cx + e * 34, top + 9 - s, 0.8)
  } },
} satisfies Record<string, Beast>
