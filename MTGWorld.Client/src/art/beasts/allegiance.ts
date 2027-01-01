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
/** Points along a curve that bends toward the two middle ones. */
const bend = (a: Pt, m: Pt, k: Pt, b: Pt, n = 9): Pt[] => Array.from({ length: n + 1 }, (_, i) => { const t = i / n, u = 1 - t, c = [u * u * u, 3 * u * u * t, 3 * u * t * t, t * t * t]; return [0, 1].map(j => c[0] * a[j] + c[1] * m[j] + c[2] * k[j] + c[3] * b[j]) as Pt })
/** Something in front of what is painted already, with a dark edge where the two meet to tell them apart. */
const before = (p: Pixels, draw: (q: Pixels) => void) => {
  const q = new Pixels(p.w, p.h), own = new Pixels(p.w, p.h)
  draw(q); own.data.set(q.data); q.outline()
  for (let y = 0; y < q.h; y++) for (let x = 0; x < q.w; x++) if (own.solid(x, y) || (q.solid(x, y) && p.solid(x, y))) { const k = (y * q.w + x) * 4; p.set(x, y, [q.data[k], q.data[k + 1], q.data[k + 2]]) }
}
/** A woman's face, twelve high from the top of the brow, straight on or in profile to the right. */
const face = (q: Pixels, x: number, y: number, side: boolean, skin: RGB, eye: RGB, lip: RGB, brow: RGB) => {
  const dim = lit(skin, 0.84)
  if (side) {
    q.poly([[x - 4, y], [x + 4, y], [x + 5, y + 4], [x + 6.6, y + 7], [x + 5, y + 8], [x + 5, y + 10], [x + 3, y + 12], [x - 1, y + 12], [x - 4, y + 9]], (u, v) => (u < x - 1 || v > y + 10 ? dim : skin))
    q.rect(x + 2, y + 3, 3, 1, brow); q.rect(x + 2, y + 5, 1, 2, WHITE); q.rect(x + 3, y + 5, 1, 2, eye); q.rect(x + 3, y + 9, 2, 1, lip); return
  }
  q.poly([[x - 5, y], [x + 5, y], [x + 5, y + 7], [x + 2, y + 12], [x - 2, y + 12], [x - 5, y + 7]], u => (u >= x + 3 ? dim : skin))
  for (const u of [-1, 1]) { q.rect(x + (u < 0 ? -4 : 1), y + 3, 3, 1, brow); q.rect(x + (u < 0 ? -4 : 3), y + 5, 1, 2, WHITE); q.rect(x + (u < 0 ? -3 : 2), y + 5, 1, 2, eye) }
  q.rect(x - 1, y + 7, 1, 1, dim); q.rect(x - 1, y + 9, 2, 1, lip)
}

/** One head of the krasis: a blue and green skull with a crown of spines, over a gaping red mouth. */
const maw = (q: Pixels, x: number, y: number, dir: number, k: number, gape: number) => {
  const at = (pts: Pt[]) => pts.map(([u, v]) => [x + dir * u * k, y + v * k] as Pt), scale = hex('#3f86ad'), moss = hex('#6fb59a'), lip = hex('#a29aa6')
  for (const [u, v, a, b] of [[-3, -2, -9, -5], [0, -4, -5, -10], [4, -5, 1, -11], [8, -4, 7, -9]]) q.poly(at([[u - 2, v + 2], [a, b], [u + 2, v + 1]]), hex('#dcd6ee'))
  q.poly(at([[1, 1], [15, 1], [12, 8 + gape], [6, 9 + gape], [0, 5]]), hex('#b8281f')); q.poly(at([[3, 4], [10, 5 + gape], [11, 8 + gape], [6, 9 + gape]]), hex('#ef6a55'))
  q.poly(at([[-5, 0], [0, 2], [4, 8 + gape], [13, 8 + gape], [12, 11 + gape], [4, 12 + gape], [-5, 6]]), lip)
  for (const u of [6, 9.5]) q.poly(at([[u - 1.2, 8.5 + gape], [u, 5.5 + gape], [u + 1.2, 8.5 + gape]]), WHITE)
  q.poly(at([[-6, 2], [-5, -3], [0, -6], [6, -6], [10, -3], [16, -2], [17, 1], [15, 3], [4, 2]]), (u, v) => (v > y + 0.6 * k ? lip : (Math.floor(u) + Math.floor(v) * 2 + 90) % 5 === 0 ? moss : v < y - 4 * k ? lit(scale, 1.3) : scale))
  for (const u of [6, 10, 14]) q.poly(at([[u - 1.4, 2.4], [u, 6], [u + 1.4, 2.4]]), WHITE)
  const ex = x + dir * 5 * k - 1.5, ey = y - 3 * k; q.rect(ex, ey, 4, 3, hex('#f3ecb0')); q.rect(ex + (dir > 0 ? 2 : 1), ey, 1, 3, INK)
}

const PLUME = hex('#d23325')
/** One of the red feathery gills of the salamander. */
const gill = (q: Pixels, a: Pt, b: Pt) => {
  const n = Math.hypot(b[0] - a[0], b[1] - a[1]), u = (b[0] - a[0]) / n, v = (b[1] - a[1]) / n
  for (let i = 2; i < n; i += 3) for (const d of [-1, 1]) { const long = 5.4 * (1 - (i / n) * 0.4); bar(q, [a[0] + u * i, a[1] + v * i], [a[0] + u * (i + long) - v * d * long * 0.9, a[1] + v * (i + long) + u * d * long * 0.9], 2.4, d < 0 ? PLUME : lit(PLUME, 0.74), 0.8) }
  bar(q, a, b, 2.4, lit(PLUME, 1.3), 1)
}
/** A wing it walks on: skin between long knobbed fingers that all start from one wrist. */
const fan = (q: Pixels, wrist: Pt, tips: Pt[], far = 1) => {
  const rim: Pt[] = [wrist], slate = hex('#4a5570'), rust = hex('#c98a5c'), bone = lit(hex('#6fb7bd'), far)
  tips.forEach((t, i) => { rim.push(t); const n = tips[i + 1]; if (n) rim.push([(t[0] + n[0]) * 0.39 + wrist[0] * 0.22, (t[1] + n[1]) * 0.39 + wrist[1] * 0.22]) })
  q.poly(rim, (x, y) => { const d = Math.hypot(x - wrist[0], y - wrist[1]); return lit(d < 8 ? rust : d < 13 ? mix(rust, slate, 0.55) : d < 21 ? slate : lit(slate, 0.76), far) })
  for (const t of tips) { bar(q, wrist, t, 2.8, bone, 1.6); q.ellipse(t[0], t[1], 1.6, 1.6, lit(bone, 1.2)) }
  q.ellipse(wrist[0], wrist[1], 2.8, 2.8, lit(bone, 1.15))
}

const JET = hex('#2a2a38'), SLATE = hex('#4b4e63'), DOWN = hex('#e9e6e2')
/** A black wing from the shoulder, white at the top where the light falls through it. */
const pinion = (q: Pixels, x: number, y: number, dir: number, up: number, long = 1) => {
  const arm = bend([x, y], [x + dir * 4 * long, y - 15 - up], [x + dir * 12 * long, y - 27 - up], [x + dir * 27 * long, y - 22 - up * 1.3], 10)
  arm.forEach(([u, v], i) => { const t = i / 10, a = 0.12 + t * 0.85, n = 20 + Math.sin(t * 2.7) * 11; bar(q, [u, v], [u + dir * Math.sin(a) * n * 0.55 * long, v + Math.cos(a * 0.7) * n], 4.6, i % 2 ? JET : SLATE, 1.6); if (i % 3 === 1) bar(q, [u + dir * Math.sin(a) * n * 0.35 * long, v + Math.cos(a * 0.7) * n * 0.64], [u + dir * Math.sin(a) * n * 0.55 * long, v + Math.cos(a * 0.7) * n], 1.6, DOWN, 1) })
  arm.forEach(([u, v], i) => { if (i) bar(q, [u, v], [u + dir * i * 0.45, v + 7], 3.6, i % 2 ? hex('#777b8c') : hex('#c3c4cb'), 1.4) })
  limb(q, arm, 3.4, (_, v) => (v % 2 ? SLATE : lit(SLATE, 1.25)), 2)
}

/** Ravnica Allegiance. */
export const ALLEGIANCE = {
  /** A great blue jellyfish with the light of the sky in its bell, and under it five gray necks with the heads of a hydra, every mouth wide open. */
  hydroidKrasis: { w: 96, h: 82, body: 46, flies: true, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = side ? 46 : 48, beat = [0, 1, 2, 1][step % 4], w = (k: number) => Math.sin(step * Math.PI / 2 + k) * 2
    const hide = hex('#8d8290'), violet = hex('#6a559c'), blue = hex('#2c48b4'), deep = hex('#1b2468'), sky = hex('#8fb4f0'), rim = hex('#cfc8ee'), scale = hex('#3f86ad'), moss = hex('#6fb59a'), spine = hex('#dcd6ee')
    const neck = (q: Pixels, pts: Pt[], wide: number) => limb(q, pts, wide, (x, y) => ((Math.floor(x * 0.6 + y) + 90) % 4 === 0 ? lit(hide, 0.72) : hide), wide * 0.72)
    // A head that looks away: the blue shield of its skull, its spines, and the corners of the jaw.
    const nape = (q: Pixels, x: number, y: number, k: number, dir: number) => {
      const at = (pts: Pt[]) => pts.map(([u, v]) => [x + u * k + dir * (v < 0 ? -v * 0.5 : -v * 0.1), y + v * k] as Pt)
      q.poly(at([[-7, 1], [-5, 8], [0, 10], [5, 8], [7, 1]]), hex('#a29aa6')); q.poly(at([[-7, 3], [-6, -4], [-3, -8], [3, -8], [6, -4], [7, 3], [3, 6], [0, 8], [-3, 6]]), (u, v) => (v < y - 5 * k ? lit(scale, 1.3) : (Math.floor(u) + Math.floor(v) * 2 + 90) % 5 === 0 ? moss : u > x + 4 * k ? lit(scale, 0.8) : scale))
      for (const [u, v] of [[-5, 1], [5, 1], [0, 5], [-3, -3], [3, -3]]) q.poly(at([[u - 1.6, v + 1.6], [u * 1.5, v - 5], [u + 1.6, v + 1.6]]), spine)
    }
    const feeler = (q: Pixels, pts: Pt[]) => limb(q, pts, 4.4, (_, y) => (y % 4 < 1 ? lit(violet, 1.25) : violet), 1.6)
    const root: Pt = [cx, 36]
    if (side) {
      before(p, q => feeler(q, bend(root, [cx - 18, 46], [cx - 48, 54 + w(0)], [cx - 38, 30 + w(1)]))); before(p, q => feeler(q, bend(root, [cx - 2, 70], [cx + 12, 84], [cx + 20, 74 + w(2)])))
      const five: [Pt, Pt, Pt, number, number][] = [[[cx + 10, 46], [cx + 16, 48], [cx + 28, 41 + w(1) * 0.5], 0.85, 0], [[cx - 12, 62], [cx - 42, 64], [cx - 29, 47 + w(4) * 0.6], 0.9, 1], [[cx + 2, 50], [cx + 2, 48], [cx + 7, 45 + w(3) * 0.5], 0.9, 1], [[cx, 66], [cx + 12, 60], [cx + 23, 59 + w(2) * 0.6], 1.1, step % 2], [[cx - 10, 66], [cx - 20, 70], [cx - 5, 64 + w(0) * 0.5], 1.1, 1 - step % 2]]
      for (const [a, b, h, k, g] of five) { before(p, q => neck(q, bend(root, a, b, [h[0] - 3, h[1] + 1]), 8 * k)); before(p, q => maw(q, h[0], h[1], 1, k, g)) }
    } else {
      for (const d of [-1, 1]) before(p, q => feeler(q, bend(root, [cx + d * 8, 66], [cx + d * 30, 84], [cx + d * 20, 75 + w(d)])))
      for (const d of [-1, 1]) for (const [a, b, h, k] of [[[12, 52], [18, 50], [27, 43 + w(d) * 0.6], 0.95], [[2, 62], [12, 64], [18, 60 + w(d + 2) * 0.6], 1.05]] as [Pt, Pt, Pt, number][]) {
        before(p, q => neck(q, bend(root, [cx + d * a[0], a[1]], [cx + d * b[0], b[1]], [cx + d * (h[0] - 2), h[1] + 1]), 8 * k)); before(p, q => { if (back) nape(q, cx + d * (h[0] + 2), h[1], k, d); else maw(q, cx + d * h[0], h[1], d, k, d > 0 ? step % 2 : 1 - step % 2) })
      }
      const y = 60 + w(0) * 0.5; before(p, q => neck(q, bend(root, [cx - 8, 44], [cx + 8, 50], [cx, y - 1]), 9))
      if (back) before(p, q => nape(q, cx, y + 4, 1.2, 0)); else before(p, q => {
        for (const u of [-6, -2, 2, 6]) q.poly([[cx + u - 2, y - 3], [cx + u * 1.6, y - 13], [cx + u + 2, y - 3]], spine)
        q.ellipse(cx, y + 9, 7.5, 8, hide); q.ellipse(cx, y + 7, 6.4, 7.4, hex('#b8281f')); q.ellipse(cx, y + 11, 3.4, 3.6, hex('#ef6a55')); for (const u of [-5, 3]) q.poly([[cx + u, y + 14], [cx + u + 1, y + 9], [cx + u + 2, y + 14]], WHITE)
        q.poly([[cx - 9, y - 1], [cx - 6, y - 6], [cx + 6, y - 6], [cx + 9, y - 1], [cx + 7, y + 4], [cx - 7, y + 4]], (u, v) => (v >= y + 2 ? hex('#a29aa6') : (Math.floor(u) + Math.floor(v) * 2 + 90) % 5 === 0 ? moss : v < y - 4 ? lit(scale, 1.3) : scale))
        for (const u of [-7, -3, 2, 6]) q.poly([[cx + u - 1, y + 4], [cx + u + 0.5, y + 8], [cx + u + 2, y + 4]], WHITE); for (const u of [-7, 4]) { q.rect(cx + u, y - 2, 3, 3, hex('#f3ecb0')); q.rect(cx + u + 1, y - 2, 1, 3, INK) }
      })
    }
    // The bell: clear at its edge, with dark shapes adrift in it, and it draws in and fills as it swims.
    before(p, q => {
      const rx = 27 - beat, top = 2 + (beat > 1 ? 0 : 1), low = 29, by = 18
      for (let i = -3; i <= 3; i++) q.ellipse(cx + i * 7 * (rx / 27), low + 2 + (3 - Math.abs(i)) * 1.1 + (i + step & 1), 4.8, 4.4, i % 2 ? violet : lit(violet, 1.2))
      const inside = (x: number, y: number) => { const v = y < by ? (by - y) / (by - top) : (y - by) / (low - by + 2), u = (x - cx) / rx; return u * u + (y < by ? v * v : v * v * v) }
      q.rect(cx - rx, top, rx * 2, low - top + 3, (x, y) => {
        const r = inside(x + 0.5, y + 0.5); if (r > 1) return null; if (r > 0.87) return rim; if (r > 0.73) return hex('#6f86dc')
        const a = Math.sin((x - cx) * 0.21 + step * 0.35) * 3 + Math.sin((x - cx) * 0.47) * 1.6, t = y - 19 - a; return t > 0 && t < 7.5 * (1 - ((x - cx - 1) / 19) ** 2) ? deep : t >= 6.5 || (t > -3.5 && t < -1.8) ? hex('#3a5cc8') : blue
      })
      q.poly([[cx - 21, 15], [cx - 18, 9], [cx - 11, 5], [cx - 4, 4.4], [cx - 11, 8.5], [cx - 16, 15]], sky); q.rect(cx - 15, 8, 4, 2, WHITE); q.ellipse(cx + 16, 12, 3, 4, hex('#5b78e0')); q.rect(cx + 16, 9, 2, 2, sky)
    })
  } },

  /** The star of the show: a white face under a wide black horned crown, red feathers on her arms, a dagger in one hand and a spiked chain in the other, borne along on the shoulders of two horned players. */
  judith: { w: 82, h: 82, body: 46, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = side ? 38 : 41, foot = 79, s = legs(step), d = sink(step), X = (u: number) => cx + e * u, Y = (v: number) => v + d
    const skin = hex('#f2e3dc'), black = hex('#2c222c'), horn = hex('#4d3d46'), red = hex('#c9281c'), dark = hex('#7d1517'), hem = hex('#7a5a94'), maroon = hex('#5a2226'), iron = hex('#8f8a98')
    const bearer = (q: Pixels, x: number, dir: number, t: number) => {
      const y = 47 + d, turn = side ? 1 : 0
      for (const [u, k, f] of side ? [[-2 - t * 3, t > 0, 0.66], [-1 + t * 3, t < 0, 1]] as [number, boolean, number][] : [[-4, t > 0, 1], [1, t < 0, 0.75]] as [number, boolean, number][]) { bar(q, [x + 1, y + 19], [x + u + 1.5, foot - 2 - (k ? 2 : 0)], 4, lit(black, f * 1.25)); q.rect(x + u - 0.5, foot - 2 - (k ? 2 : 0), side ? 6 : 4, 3, lit(maroon, f)) }
      q.poly([[x - 6, y + 9], [x + 6, y + 9], [x + 4, y + 21], [x - 4, y + 21]], slab(maroon, x - 6, 12)); q.rect(x - 4, y + 18, 9, 2, hex('#c08a3c')); q.line(x - 5, y + 10, x + 4, y + 17, black, 2)
      for (const [u, v, a, b] of [[-3, -3, -9, -8], [-1, -5, -5, -12], [1, -5, 3, -12], [3, -3, 9, -8]]) q.poly([[x + u - 1.6, y + v + 3], [x + a, y + b], [x + u + 1.6, y + v + 3]], horn)
      q.ellipse(x, y + 3, 5.4, 6, ball(black, x, y + 3, 5.4, 6)); if (back) return
      q.poly([[x - 3 + turn * 3, y + 1], [x + 4 + turn * 2, y + 1], [x + 2 + turn * 2, y + 8], [x - 1 + turn * 3, y + 8]], hex('#a33a2c')); if (!side) q.rect(x - 2, y + 3, 2, 1, hex('#ffc24a')); q.rect(x + 2 + turn, y + 3, 2, 1, hex('#ffc24a')); if (dir) q.set(x, y + 6, INK)
    }
    const hold = (q: Pixels, x: number, dir: number) => { limb(q, [[x, Y(58)], [x + dir * 7, Y(63)], [x + dir * 5, Y(54)]], 4, maroon, 3); q.ellipse(x + dir * 4.6, Y(52), 2.2, 2.2, hex('#b0704e')) }
    // Long feathers from the sleeve, which wave behind her.
    const mantle = (q: Pixels, from: Pt, to: Pt, long: number, lean: number) => { for (let i = 0; i < 9; i++) { const t = 1 - i / 8, x = from[0] + (to[0] - from[0]) * t, y = from[1] + (to[1] - from[1]) * t, n = long * (1 - t * 0.35), k = Math.sin(step * Math.PI / 2 + i) * 1.4; bar(q, [x, y], [x + lean * n + k, y + n * (i % 2 ? 1 : 0.78)], 5, i % 3 === 1 ? dark : i % 3 ? red : lit(red, 1.15), 1) } }
    const dagger = (q: Pixels, x: number, y: number, dir: number) => { q.line(x, y - 3, x + dir * 4, y + 3, horn, 2); q.poly([[x + dir * 1, y + 2], [x + dir * 3.5, y - 1], [x + dir * 12, y + 10], [x + dir * 7, y + 7]], u => ((u - x) * dir > 7 ? hex('#d3d8e2') : iron)); q.line(x - 1, y - 2, x + dir * 3, y + 4, horn, 2) }
    const whip = (q: Pixels, x: number, y: number, dir: number) => {
      bar(q, [x - dir * 9, y + 5], [x + dir * 8, y - 6], 3, horn); q.ellipse(x + dir * 8, y - 6, 2.4, 2.4, iron)
      bend([x + dir * 9, y - 5], [x + dir * 12, y + 6], [x + dir * 7 + s * 3, y + 14], [x + dir * 4 + s * 4, y + 23], 11).forEach(([u, v], i) => { q.rect(u - 1, v, 2, 2, i % 2 ? iron : horn); if (i % 3 === 2) { q.rect(u - 3, v, 2, 1, iron); q.rect(u + 1, v + 1, 2, 1, iron) } })
    }
    const fist = (q: Pixels, x: number, y: number) => q.ellipse(x, y, 2.6, 2.4, skin)
    const tiers = (x0: number, w0: number, w1: number, y0: number, y1: number, q: Pixels) => { for (let i = 3; i >= 0; i--) { const t = (i + 1) / 4, y = y0 + (y1 - y0) * t, w = w0 + (w1 - w0) * t, n = 6; const pts: Pt[] = [[x0 - w0, y0], [x0 + w0, y0]]; for (let j = 0; j <= n; j++) pts.push([x0 + w - (2 * w * j) / n, y + ((j + i) % 2 ? 2 : -1)]); q.poly(pts, hem); q.poly(pts.map(([a, b]) => [a, b === y0 ? b : b - 2] as Pt), u => ((Math.floor(u) + i * 2 + 90) % 6 < 2 ? dark : u < x0 - w * 0.2 ? lit(red, 1.1) : u > x0 + w * 0.5 ? lit(red, 0.8) : red)) } }
    const crown = (q: Pixels, x: number, y: number) => {
      if (side) { limb(q, bend([x - 1, y + 2], [x + 6, y + 2], [x + 11, y + 2], [x + 14, y - 5]), 4.4, horn, 1); limb(q, bend([x - 3, y + 1], [x - 5, y - 2], [x - 5, y - 5], [x - 2, y - 9]), 3, lit(horn, 1.25), 1); q.poly([[x - 6, y + 12], [x - 6, y + 2], [x - 2, y - 1], [x + 4, y], [x + 5, y + 3], [x, y + 4], [x - 1, y + 12], [x - 5, y + 15]], (u, v) => (Math.abs(u - x + 2 + (v - y) * 0.15) < 1.2 ? dark : black)); return }
      for (const u of [-1, 1]) { limb(q, bend([x + u * 4, y + 3], [x + u * 10, y + 4], [x + u * 16, y + 4], [x + u * 18, y - 4]), 4.6, (_, v) => (v < y + 1.4 ? lit(horn, 1.35) : horn), 1); limb(q, bend([x + u * 2, y + 1], [x + u * 5, y - 2], [x + u * 5, y - 5], [x + u * 2.4, y - 8]), 2.6, lit(horn, 1.25), 1) }
      q.poly([[x - 6, y + 10], [x - 6, y + 2], [x - 2, y - 1], [x + 2, y - 1], [x + 6, y + 2], [x + 6, y + 10], ...(back ? [[x + 4, y + 14], [x - 4, y + 14]] as Pt[] : [[x + 5, y + 10], [x + 5, y + 4], [x + 2, y + 2], [x, y + 4], [x - 2, y + 2], [x - 5, y + 4], [x - 5, y + 10]] as Pt[])], u => (Math.abs(u - x) < 2 ? dark : black))
    }
    if (side) {
      before(p, q => bearer(q, cx + 10, 0, -s)); before(p, q => mantle(q, [cx - 5, Y(28)], [cx - 18, Y(24)], 20, -0.5)); before(p, q => { limb(q, [[cx - 2, Y(28)], [cx - 11, Y(28)], [cx - 19, Y(23)]], 3.6, dark); whip(q, cx - 20, Y(21), -1); fist(q, cx - 20, Y(21)) })
      before(p, q => bearer(q, cx - 10, 0, s)); before(p, q => { tiers(cx + 1, 6, 12, Y(41), Y(68), q); bar(q, [cx + 9, Y(62)], [cx + 11, Y(72)], 4, skin); q.rect(cx + 9, Y(72), 6, 2, dark) })
      before(p, q => { q.poly([[cx - 5, Y(26)], [cx + 3, Y(25)], [cx + 7, Y(30)], [cx + 4, Y(37)], [cx + 6, Y(43)], [cx - 6, Y(43)], [cx - 4, Y(37)]], slab(black, cx - 6, 13)); q.line(cx + 3, Y(30), cx + 3, Y(41), dark); q.rect(cx - 2, Y(22), 4, 5, black) })
      before(p, q => { face(q, cx, Y(11), true, skin, INK, red, black); q.rect(cx + 3, Y(18), 1, 1, black); crown(q, cx, Y(11)) })
      before(p, q => mantle(q, [cx - 3, Y(28)], [cx + 9, Y(30)], 11, -0.25)); before(p, q => { limb(q, [[cx - 1, Y(28)], [cx + 9, Y(31)]], 4, black, 3.4); limb(q, [[cx + 9, Y(31)], [cx + 20, Y(28)]], 3.4, skin, 3); dagger(q, cx + 22, Y(28), 1); fist(q, cx + 21, Y(28)) })
      before(p, q => hold(q, cx - 10, 1)); return
    }
    for (const u of [-1, 1]) before(p, q => bearer(q, cx + u * 15, 1, s * u)); before(p, q => { mantle(q, [X(7), Y(27)], [X(23), Y(24)], 20, e * 0.45); mantle(q, [X(-7), Y(27)], [X(-19), Y(28)], 14, e * -0.15) })
    before(p, q => { limb(q, [[X(-5), Y(28)], [X(-13), Y(30)]], 4, black, 3.4); limb(q, [[X(-13), Y(30)], [X(-22), Y(27)]], 3.4, skin, 3); dagger(q, X(-25), Y(27), -e); fist(q, X(-24), Y(27)) })
    before(p, q => { limb(q, [[X(5), Y(28)], [X(14), Y(29)], [X(22), Y(24)]], 4, (x, y) => ((Math.floor(x) + Math.floor(y)) % 3 ? dark : black), 3.4); whip(q, X(24), Y(22) + s * 0.5, e); fist(q, X(24), Y(22) + s * 0.5) })
    before(p, q => { tiers(cx, 6, 13, Y(41), Y(70), q); if (!back) { q.poly([[cx - 1, Y(50)], [cx + 3, Y(50)], [cx + 4, Y(72)], [cx - 4, Y(72)]], dark); bar(q, [cx, Y(59)], [cx - 1 + s, Y(72)], 4, x => (x > cx ? lit(skin, 0.84) : skin), 3); q.rect(cx - 3 + s, Y(72), 5, 4, dark); q.rect(cx - 3 + s, Y(72), 5, 1, hem) } })
    before(p, q => {
      q.poly([[cx - 7, Y(26)], [cx + 7, Y(26)], [cx + 6, Y(32)], [cx + 4, Y(37)], [cx + 7, Y(44)], [cx, Y(47)], [cx - 7, Y(44)], [cx - 4, Y(37)], [cx - 6, Y(32)]], slab(black, cx - 7, 14)); q.rect(cx - 2, Y(22), 4, 5, black); for (const u of [-1, 1]) for (const k of [5, 8, 11]) q.poly([[cx + u * k - 1.6, Y(27)], [cx + u * (k + 1), Y(22)], [cx + u * k + 1.6, Y(28)]], horn)
      for (let y = 30; y < 43; y += 3) { q.rect(cx - 2, Y(y), 1, 1, red); q.rect(cx + 1, Y(y), 1, 1, red); q.rect(cx - 1, Y(y + 1), 2, 1, red) }
    })
    before(p, q => { if (!back) { face(q, cx, Y(11), false, skin, INK, red, black); for (const u of [-3, 2]) { q.rect(cx + u, Y(18), 1, 1, black); q.rect(cx + u, Y(19), 1, 1, red) } } crown(q, cx, Y(11)) })
    for (const u of [-1, 1]) before(p, q => hold(q, cx + u * 15, -u))
  } },

  /** A lawmage in hiding: short dark hair in a deep blue hood she holds shut against the rain, and one arm in bright plate with a steel star at the shoulder, the hand on her sword. */
  lavinia: { w: 50, h: 64, body: 46, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = 25, s = legs(step), d = sink(step), X = (u: number) => cx + e * u, Y = (v: number) => v + d
    const blue = hex('#2f5d95'), pale = hex('#5688ba'), navy = hex('#1c355c'), black = hex('#2a2a35'), skin = hex('#efc0a4'), plate = hex('#c5c6c2'), dim = hex('#85868a'), hairs = hex('#33241f'), leather = hex('#4c3b30')
    const cloth = (x0: number, w: number): Fill => (x, y) => { const t = (x - x0) / w; return (Math.floor(x + y * 0.25) + 90) % 7 === 0 ? navy : t < 0.28 ? pale : t > 0.72 ? navy : blue }
    const boots = (q: Pixels) => { for (const [u, k, f] of side ? [[-3 - s * 4, s > 0, 0.72], [-2 + s * 4, s < 0, 1]] as [number, boolean, number][] : [[-6, s > 0, 1], [1, s < 0, 0.8]] as [number, boolean, number][]) { bar(q, [cx + (side ? 0 : u + 2.5), Y(44)], [cx + u + 2.5, 57 - (k ? 2 : 0)], 5, lit(black, f * 1.15)); q.rect(cx + u, 54 - (k ? 2 : 0), 5, 7, lit(leather, f)); q.rect(cx + u, 59 - (k ? 2 : 0), side ? 7 : 5, 2, lit(leather, f * 0.7)); q.rect(cx + u, 54 - (k ? 2 : 0), 5, 1, lit(leather, f * 1.3)) } }
    /** The steel arm, in rings, from the shoulder to the hand. */
    const steel = (q: Pixels, a: Pt, b: Pt, c: Pt) => { const f: Fill = (x, y) => ((Math.floor(y + x * 0.5) + 90) % 4 === 0 ? dim : x < (a[0] + b[0]) / 2 ? hex('#e6e7ea') : plate); limb(q, [a, b], 6, f, 5.4); limb(q, [b, c], 5.4, f, 4.4); q.ellipse(b[0], b[1], 3.2, 3.2, plate); q.rect(b[0] - 1, b[1] - 1, 2, 2, dim) }
    const star = (q: Pixels, x: number, y: number) => { for (let i = 0; i < 5; i++) { const a = -1.2 + i * 1.257; q.poly([[x + Math.cos(a - 0.7) * 2, y + Math.sin(a - 0.7) * 2], [x + Math.cos(a) * 6.4, y + Math.sin(a) * 6.4], [x + Math.cos(a + 0.7) * 3, y + Math.sin(a + 0.7) * 3]], i % 2 ? plate : hex('#eceae2')) } q.ellipse(x, y, 2, 2, dim); q.rect(x - 1, y - 1, 1, 1, WHITE) }
    const hilt = (q: Pixels, x: number, y: number, dir: number) => { bar(q, [x, y], [x - dir * 9, y - 4], 2.4, u => (Math.floor(u) % 2 ? leather : lit(leather, 1.5))); q.ellipse(x - dir * 10, y - 4.4, 1.8, 1.8, plate); bar(q, [x - dir * 1, y - 4], [x + dir * 1, y + 4], 2, plate) }
    const bracer = (q: Pixels, a: Pt, b: Pt, c: Pt) => { limb(q, [a, b], 5.4, black, 4.6); limb(q, [b, c], 4.8, (_, y) => (Math.floor(y) % 4 === 0 ? hex('#8a7a58') : leather), 3.6) }
    const grip = (q: Pixels, x: number, y: number) => { q.ellipse(x, y, 2.6, 2.6, skin); q.rect(x - 1, y, 3, 1, lit(skin, 0.78)) }
    if (side) {
      before(p, q => q.poly([[cx - 8, Y(26)], [cx + 1, Y(26)], [cx, Y(46)], [cx - 5, 57], [cx - 14 - s, 56 - d], [cx - 11, Y(42)]], cloth(cx - 13, 14)))
      before(p, boots); before(p, q => bar(q, [cx + 3, Y(42)], [cx - 13, Y(51)], 3, black, 2)); before(p, q => { q.poly([[cx - 5, Y(26)], [cx + 5, Y(26)], [cx + 6, Y(40)], [cx + 6, Y(48)], [cx - 6, Y(48)], [cx - 5, Y(40)]], slab(black, cx - 6, 12)); q.rect(cx - 5, Y(40), 11, 2, leather) })
      before(p, q => hilt(q, cx + 7, Y(42), -1)); before(p, q => { steel(q, [cx + 4, Y(30)], [cx + 9, Y(36)], [cx + 9, Y(42)]); q.ellipse(cx + 9, Y(43), 2.6, 2.4, leather) })
      before(p, q => q.poly([[cx - 9, Y(36)], [cx - 9, Y(26)], [cx - 5, Y(22)], [cx + 5, Y(22)], [cx + 8, Y(27)], [cx + 7, Y(33)], [cx + 1, Y(36)]], cloth(cx - 9, 17))); before(p, q => star(q, cx + 7, Y(29)))
      before(p, q => { q.poly([[cx - 9, Y(25)], [cx - 9, Y(12)], [cx - 6, Y(5)], [cx, Y(3)], [cx + 6, Y(5)], [cx + 6, Y(11)], [cx + 3, Y(24)]], cloth(cx - 9, 17)); face(q, cx + 1, Y(9), true, skin, hex('#5a4630'), hex('#c04848'), hairs); q.poly([[cx - 3, Y(8)], [cx + 5, Y(7)], [cx + 7, Y(11)], [cx + 4, Y(12)], [cx + 1, Y(11)], [cx, Y(16)], [cx - 3, Y(17)]], hairs); q.poly([[cx - 4, Y(24)], [cx - 4, Y(9)], [cx - 2, Y(6)], [cx + 6, Y(5)], [cx + 6, Y(7)], [cx, Y(8)], [cx - 2, Y(11)], [cx - 2, Y(20)], [cx + 1, Y(24)]], pale) })
      before(p, q => bracer(q, [cx - 2, Y(30)], [cx + 5, Y(31) + s], [cx - 1, Y(20)])); before(p, q => grip(q, cx - 1, Y(17))); return
    }
    before(p, q => q.poly([[cx - 10, Y(28)], [cx + 10, Y(28)], [X(14), Y(44)], [X(15) + s, 57 - d], [X(9), 58], [X(4), 56], [X(-3), 57], [X(-9), 55], [X(-11), Y(42)]], cloth(cx - 14, 28))); if (back) before(p, q => hilt(q, X(-10), Y(42), e)); before(p, boots)
    if (back) {
      before(p, q => bracer(q, [X(-8), Y(28)], [X(-15), Y(31) + s], [X(-10), Y(19)])); before(p, q => grip(q, X(-9), Y(16))); before(p, q => steel(q, [X(11), Y(30)], [X(14), Y(38)], [X(10), Y(43)]))
      before(p, q => q.poly([[cx - 10, Y(26)], [cx + 10, Y(26)], [X(13), Y(44)], [X(14) + s, 56], [X(9), 58], [X(4), 55], [X(-3), 57], [X(-9), 54], [X(-10), Y(42)]], cloth(cx - 13, 26))); before(p, q => star(q, X(12), Y(30)))
    } else {
      before(p, q => bar(q, [cx + 2, Y(43)], [cx + 15, Y(51)], 3, black, 2)); before(p, q => { q.poly([[cx - 7, Y(26)], [cx + 7, Y(26)], [cx + 6, Y(40)], [cx + 7, Y(49)], [cx - 7, Y(49)], [cx - 6, Y(40)]], slab(black, cx - 7, 14)); q.rect(cx - 6, Y(40), 12, 2, leather) })
      before(p, q => hilt(q, cx - 1, Y(44), 1)); before(p, q => steel(q, [cx + 11, Y(30)], [cx + 14, Y(40)], [cx + 3, Y(44)])); before(p, q => q.ellipse(cx + 1, Y(43.5), 2.8, 2.6, leather))
    }
    before(p, q => q.poly([[X(-11), Y(33)], [X(-11), Y(26)], [X(-6), Y(21)], [X(6), Y(21)], [X(12), Y(26)], [X(13), Y(32)], [X(6), Y(back ? 37 : 31)], [X(0), Y(36)], [X(-6), Y(37)]], cloth(cx - 12, 25))); if (!back) before(p, q => star(q, cx + 12, Y(29)))
    before(p, q => {
      q.poly([[cx - 9, Y(24)], [cx - 9, Y(12)], [cx - 6, Y(5)], [cx - 1, Y(3)], [cx + 2, Y(3)], [cx + 6, Y(5)], [cx + 8, Y(12)], [cx + 8, Y(24)], [cx, Y(28)]], cloth(cx - 9, 17)); if (back) { q.line(cx, Y(4), cx, Y(25), navy); return }
      q.poly([[cx - 7, Y(22)], [cx - 7, Y(12)], [cx - 4, Y(7)], [cx + 4, Y(7)], [cx + 6, Y(12)], [cx + 6, Y(21)], [cx, Y(25)]], navy); q.rect(cx - 2, Y(20), 4, 4, lit(skin, 0.75)); face(q, cx, Y(9), false, skin, hex('#5a4630'), hex('#c04848'), hairs)
      q.poly([[cx - 6, Y(15)], [cx - 6, Y(10)], [cx - 3, Y(7)], [cx + 3, Y(7)], [cx + 6, Y(10)], [cx + 6, Y(15)], [cx + 5, Y(15)], [cx + 4, Y(10)], [cx + 2, Y(11)], [cx + 1, Y(9)], [cx - 2, Y(11)], [cx - 4, Y(10)], [cx - 5, Y(15)]], hairs)
    })
    if (!back) { before(p, q => bracer(q, [cx - 9, Y(30)], [cx - 15, Y(32) + s], [cx - 10, Y(20)])); before(p, q => grip(q, cx - 9, Y(17))) }
  }, spark(p, _, step) {
    // It rains wherever she goes.
    for (const [x, y] of [[4, 6], [13, 1], [40, 3], [45, 17], [3, 30], [46, 38]]) { const v = (y + step * 5) % 52; if (!p.solid(x, v) && !p.solid(x, v + 2)) { p.rect(x, v, 1, 3, hex('#a9c6e6')) } }
  } },

  /** A blue salamander spotted with red, a ruff of red feathery gills about its wide flat head, and wings it walks on like a bat: long knobbed fingers with dark skin between them. */
  pteramander: { w: 80, h: 50, body: 36, flies: true, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = side ? 39 : 40, foot = 46, s = legs(step), d = sink(step), w = Math.sin(step * Math.PI / 2) * 2
    const blue = hex('#5f9fc2'), teal = hex('#4b8fa4'), spot = hex('#b04a6a'), belly = hex('#c79a5c'), fin = hex('#5560c4'), eye = hex('#f5f2d2')
    const wet = (x: number, y: number, rx: number, ry: number, f = blue): Fill => { const b = ball(f, x, y, rx, ry) as (u: number, v: number) => RGB; return (u, v) => ((Math.floor(u) * 5 + Math.floor(v) * 3 + 900) % 17 < 2 && v < y + 1 ? spot : b(u, v)) }
    const tail = (q: Pixels, pts: Pt[]) => { pts.forEach(([x, y], i) => { if (i > 1 && i % 2 === 0) q.poly([[x - 2, y - 1], [x - 5, y - 8 + i * 0.3], [x + 4, y - 1]], i % 4 ? fin : lit(fin, 1.25)) }); limb(q, pts, 8, (x, y) => ((Math.floor(x) + Math.floor(y)) % 6 === 0 ? spot : teal), 2); const [x, y] = pts[pts.length - 1]; q.poly([[x + 3, y - 2], [x - 5, y - 7], [x - 3, y], [x - 6, y + 4], [x + 3, y + 2]], fin) }
    if (side) {
      before(p, q => fan(q, [cx + 15, 15 - d - s], [[cx + 17, 4 - s], [cx + 31, 22 - s], [cx + 30 - s * 2, foot - (s < 0 ? 3 : 0)], [cx + 19 - s * 3, foot - (s < 0 ? 4 : 0)]], 0.72))
      before(p, q => tail(q, bend([cx - 8, 31 + d], [cx - 18, 36], [cx - 26, 38 + w], [cx - 30, 28 + w])))
      before(p, q => { limb(q, [[cx - 8, 34 + d], [cx - 13 - s * 2, 39], [cx - 9 - s * 3, foot - 1]], 4.4, teal, 3); q.rect(cx - 10 - s * 3, foot - 1, 6, 2, lit(teal, 1.3)) })
      before(p, q => { q.ellipse(cx, 29 + d, 14, 7.6, wet(cx, 29 + d, 14, 7.6)); q.ellipse(cx + 2, 33 + d, 10, 3.6, belly); for (let x = -7; x < 11; x += 3) q.rect(cx + x, 31 + d, 1, 5, lit(belly, 0.78)) })
      const hx = cx + 20, hy = 26 + d
      before(p, q => { gill(q, [hx - 5, hy - 3], [hx - 7 + w * 0.5, hy - 15]); gill(q, [hx - 6, hy], [hx - 17, hy - 9 + w * 0.5]) })
      before(p, q => { q.poly([[hx - 9, hy - 1], [hx - 5, hy - 7], [hx + 3, hy - 7], [hx + 11, hy - 2], [hx + 13, hy + 2], [hx + 9, hy + 5], [hx - 6, hy + 6]], (x, y) => (y > hy + 3 ? belly : (wet(hx, hy, 11, 7) as (u: number, v: number) => RGB)(x, y))); q.line(hx, hy + 3, hx + 12, hy + 2, INK); q.line(hx - 2, hy + 2, hx, hy + 3, INK); q.ellipse(hx + 4, hy - 4, 2.6, 2.6, eye); q.rect(hx + 4, hy - 5, 2, 2, INK); q.set(hx + 11, hy - 1, INK) })
      before(p, q => gill(q, [hx - 6, hy + 3], [hx - 13, hy + 11 + w * 0.5]))
      before(p, q => { limb(q, [[cx + 6, 28 + d], [cx - 3, 14 - d + s]], 5, blue, 4); fan(q, [cx - 3, 13 - d + s], [[cx - 2, 5 + s], [cx - 24, 17 + s * 2], [cx - 21 + s * 2, foot - (s > 0 ? 4 : 1)], [cx - 9 + s * 3, foot - (s > 0 ? 3 : 0)], [cx + 4 + s * 3, foot - (s > 0 ? 4 : 1)]]) }); return
    }
    const wings = () => { for (const u of [-1, 1]) before(p, q => { const k = s * u, up = k > 0 ? 3 : 0; limb(q, [[cx + u * 7, 27 + d], [cx + u * 17, 17 - k]], 5, blue, 4); fan(q, [cx + u * 18, 16 - k], [[cx + u * 21, 4 - k], [cx + u * 35, 20 - k * 2], [cx + u * 34, foot - 4 - up], [cx + u * 24, foot - up], [cx + u * 13, foot - up]]) }) }
    const ruff = (hx: number, hy: number) => { for (const u of [-1, 1]) before(p, q => { gill(q, [hx + u * 7, hy - 5], [hx + u * 14, hy - 15 + w * 0.5 * u]); gill(q, [hx + u * 9, hy - 1], [hx + u * 22, hy - 6 - w * 0.5]); gill(q, [hx + u * 8, hy + 3], [hx + u * 17, hy + 10 + w * 0.4 * u]) }) }
    if (!back) before(p, q => tail(q, bend([cx + 2, 33], [cx - 8, 36], [cx - 6, 44], [cx - 10 + w, 42])))
    wings()
    for (const u of [-1, 1]) before(p, q => { const k = s * u < 0 ? 2 : 0; limb(q, [[cx + u * 5, 36 + d], [cx + u * 8, 40], [cx + u * 6, foot - 1 - k]], 4, teal, 3); q.rect(cx + u * 6 - 3, foot - 1 - k, 6, 2, lit(teal, 1.3)) })
    if (back) ruff(cx, 20 + d)
    if (back) before(p, q => q.ellipse(cx, 19 + d, 11, 7, wet(cx, 19 + d, 11, 7)))
    before(p, q => { q.ellipse(cx, 31 + d, 8.4, 9.4, back ? wet(cx, 31 + d, 8.4, 9.4) : belly); if (!back) for (let y = 34; y < 41; y += 2) q.rect(cx - 6, y + d, 12, 1, lit(belly, 0.78)); else for (let y = 24; y < 38; y += 4) q.poly([[cx - 2, y + 3 + d], [cx, y - 1 + d], [cx + 2, y + 3 + d]], fin) })
    if (back) { before(p, q => tail(q, bend([cx, 37 + d], [cx + 2, 44], [cx + 7, 45], [cx + 10 + w, 40]))); return }
    const hy = 23 + d; ruff(cx, hy)
    before(p, q => {
      q.poly([[cx - 13, hy + 2], [cx - 11, hy - 4], [cx - 6, hy - 8], [cx + 6, hy - 8], [cx + 11, hy - 4], [cx + 13, hy + 2], [cx + 8, hy + 7], [cx - 8, hy + 7]], (x, y) => (y > hy + 3.5 ? belly : (wet(cx, hy, 13, 8) as (u: number, v: number) => RGB)(x, y)))
      q.line(cx - 10, hy + 2, cx - 7, hy + 4, INK); q.line(cx - 7, hy + 4, cx + 7, hy + 4, INK); q.line(cx + 7, hy + 4, cx + 10, hy + 2, INK); for (const u of [-1, 1]) { q.ellipse(cx + u * 8, hy - 3, 2.8, 2.8, eye); q.rect(cx + u * 8 - 1, hy - 4, 2, 2, INK); q.set(cx + u * 2, hy + 1, INK) }
    })
  }, spark(p, view, step) {
    // Little bubbles, as if it had only now left its tank.
    if (view !== 'back') for (const [u, v] of [[-3, 0], [4, 5], [0, 9]]) { const x = (view === 'side' ? 58 : 40) + u, y = 12 - ((v + step * 3) % 11); p.rect(x, y, 2, 2, hex('#8fe0d8')); p.set(x, y, WHITE) }
  } },

  /** An angel with long black hair and wings of black and white, one half of her in a dark gown and the other in cream and gold, who holds up a great pair of golden scales that will not come to rest. */
  seraphOfTheScales: { w: 96, h: 74, body: 46, flies: true, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = side ? 54 : 48, s = Math.round(Math.sin(step * Math.PI / 2) * 2), up = [0, 3, 1, -3][step % 4], X = (u: number) => cx + e * u
    const skin = hex('#d9a27c'), gown = hex('#33364a'), night = hex('#1f202c'), cream = hex('#f0dfc0'), gold = hex('#e0a63a'), bright = hex('#ffdf7e'), bronze = hex('#96631f'), locks = hex('#241d24')
    const metal: Fill = (x, y) => ((Math.floor(x) + Math.floor(y)) % 5 === 0 ? bright : gold)
    const scales = (q: Pixels, x: number, y: number) => {
      const t = s * 1.3
      for (const u of [-1, 1]) { const px = x + u * 9, top = y + u * t + 1, low = top + 17; for (const k of [-4, 4]) { const n = 9; for (let i = 0; i <= n; i++) q.rect(px + (k * i) / n, top + ((low - top) * i) / n, 1, 2, i % 2 ? bright : bronze) } q.poly([[px - 6, low], [px + 6, low], [px + 4, low + 4], [px - 4, low + 4]], (_, v) => (v < low + 1 ? bright : v > low + 3 ? bronze : gold)) }
      bar(q, [x - 9, y - t], [x + 9, y + t], 3, gold); for (const u of [-1, 1]) q.ellipse(x + u * 9, y + u * t - 1, 2, 2, bright); q.poly([[x - 3, y - 4], [x, y - 7], [x + 3, y - 4], [x + 2, y + 4], [x, y + 9], [x - 2, y + 4]], u => (u < x ? bright : bronze))
    }
    const beads = (q: Pixels, pts: Pt[]) => pts.forEach(([x, y], i) => { q.rect(x - 1, y - 1, 2, 2, i % 2 ? gold : bright) })
    const skirt = (q: Pixels, pts: Pt[]) => q.poly(pts, (x, y) => ((Math.floor(x + (y - 40) * (x < cx ? 0.3 : -0.3)) + 90) % 6 < 2 ? night : x < cx ? lit(gown, 1.2) : gown))
    if (side) {
      before(p, q => pinion(q, cx + 1, 29, -1, up * 0.6 + 1, 0.8)); before(p, q => pinion(q, cx - 3, 31, -1, up, 1.15))
      before(p, q => { q.rect(cx - 1 + s, 68, 6, 2, skin); skirt(q, [[cx - 5, 40], [cx + 6, 40], [cx + 9, 54], [cx + 13 + s, 65], [cx + 6, 69], [cx + 2, 67], [cx - 4, 70], [cx - 9, 66], [cx - 18 - s, 67], [cx - 11, 54]]); q.poly([[cx + 2, 40], [cx + 7, 40], [cx + 11, 54], [cx + 14 + s, 64], [cx + 8, 63], [cx + 5, 52]], x => ((Math.floor(x) + 90) % 4 ? cream : lit(cream, 0.76))) })
      before(p, q => { q.poly([[cx - 5, 27], [cx + 3, 26], [cx + 7, 31], [cx + 5, 37], [cx + 6, 42], [cx - 6, 42], [cx - 4, 36]], slab(gown, cx - 6, 13)); q.poly([[cx + 1, 29], [cx + 7, 30], [cx + 5, 37], [cx + 7, 43], [cx + 1, 43]], metal); q.rect(cx - 1, 22, 4, 6, lit(skin, 0.82)) })
      before(p, q => { q.poly([[cx - 4, 26], [cx + 4, 25], [cx + 10, 30], [cx + 13 + s, 35], [cx + 5, 33], [cx - 2, 31]], (_, y) => (y > 31 ? lit(cream, 0.8) : cream)); beads(q, bend([cx + 2, 27], [cx + 9, 33], [cx + 17, 28], [cx + 18 + s, 42], 13)) })
      before(p, q => { q.poly([[cx - 6, 11], [cx - 2, 8], [cx + 3, 8], [cx + 5, 12], [cx, 14], [cx, 24], [cx - 6, 29], [cx - 15 - s, 31], [cx - 11, 26], [cx - 16 - s, 24], [cx - 9, 20]], (x, y) => ((Math.floor(x + y) + 90) % 5 ? locks : hex('#54434c'))); face(q, cx + 1, 11, true, skin, INK, hex('#b2524a'), locks); q.poly([[cx - 4, 10], [cx + 5, 9], [cx + 5, 12], [cx + 1, 13], [cx, 21], [cx - 5, 25]], locks); q.rect(cx + 2, 12, 4, 1, bright) })
      before(p, q => { limb(q, [[cx - 1, 30], [cx - 9, 31]], 4.4, skin, 4); limb(q, [[cx - 9, 31], [cx - 19, 22]], 4, skin, 3); q.ellipse(cx - 10, 30, 2.6, 2.6, gold) }); before(p, q => scales(q, cx - 22, 21)); before(p, q => q.ellipse(cx - 21, 20, 2.6, 2.4, skin)); return
    }
    const wings = () => { for (const u of [-1, 1]) before(p, q => pinion(q, cx + u * 4, 33, u, up, 1.05)) }
    if (!back) wings()
    before(p, q => { q.rect(cx - 4 + (s > 0 ? 1 : 0), 68, 4, 3, skin); q.rect(cx + 1, 68 - (s > 0 ? 1 : 0), 4, 3, lit(skin, 0.85)); skirt(q, [[cx - 6, 40], [cx + 6, 40], [X(9), 52], [X(12) + s, 66], [X(7), 69], [X(2), 67], [X(-4), 70], [X(-9), 66], [X(-17) + s, 68], [X(-11), 54]]); q.poly([[X(1), 40], [X(7), 40], [X(10), 52], [X(13) + s, 64], [X(8), 66], [X(4), 62], [X(2), 52]], x => ((Math.floor(x) + 90) % 4 ? cream : lit(cream, 0.76))) })
    before(p, q => { limb(q, [[X(7), 29], [X(13), 36]], 4.4, skin, 4); limb(q, [[X(13), 36], [X(15) + s * 0.5, 44]], 4.6, metal, 3.6); q.ellipse(X(15) + s * 0.5, 46, 2.4, 2.8, skin) })
    before(p, q => { q.poly([[cx - 7, 27], [cx + 7, 27], [cx + 6, 34], [cx + 5, 38], [cx + 7, 43], [cx - 7, 43], [cx - 5, 38], [cx - 6, 34]], slab(gown, cx - 7, 14)); q.poly([[X(0), 28], [X(7), 28], [X(6), 34], [X(5), 38], [X(7), 44], [X(1), 46]], metal); q.rect(cx - 2, 22, 4, 6, lit(skin, 0.8)); if (!back) q.poly([[cx - 2, 27], [cx + 2, 27], [cx, 30]], skin) })
    if (back) wings()
    before(p, q => { q.poly([[X(-3), 26], [X(4), 25], [X(11), 28], [X(16) + s * 0.5, 36], [X(9), 35], [X(3), 31]], (_, y) => (y > 32 ? lit(cream, 0.8) : cream)); if (!back) beads(q, bend([cx - 6, 28], [cx - 2, 36], [cx + 8, 36], [cx + 9, 29], 9)); beads(q, bend([X(9), 30], [X(18), 34], [X(21) + s, 42], [X(17) + s, 50], 8)) })
    const arm = () => { before(p, q => { limb(q, [[X(-6), 29], [X(-13), 27]], 4.4, skin, 4); limb(q, [[X(-13), 27], [X(-20), 17]], 4, skin, 3); q.ellipse(X(-13), 27, 2.6, 2.6, gold) }); before(p, q => scales(q, X(-24), 15)); before(p, q => q.ellipse(X(-22), 15, 2.6, 2.4, skin)) }
    if (back) arm()
    before(p, q => {
      if (back) q.poly([[cx - 6, 11], [cx - 3, 8], [cx + 3, 8], [cx + 6, 11], [cx + 7, 27], [cx - 7, 27]], locks)
      q.poly([[X(6), 20], [X(6), 11], [X(3), 8], [X(-3), 8], [X(-6), 11], [X(-11), 13], [X(-9), 18], [X(-15) - e * s * 0.5, 22], [X(-9), 24], [X(-14) - e * s * 0.5, 29], [X(-8), 29], [X(-9) - e * s * 0.5, 34], [X(-2), back ? 33 : 24], [X(3), back ? 31 : 24], [X(7), 27]], (x, y) => ((Math.floor(x + y * 0.5) + 90) % 5 ? locks : hex('#54434c'))); if (back) return
      face(q, cx, 11, false, skin, INK, hex('#b2524a'), locks); q.poly([[cx - 6, 20], [cx - 6, 10], [cx - 3, 8], [cx + 3, 8], [cx + 6, 10], [cx + 6, 20], [cx + 5, 20], [cx + 4, 13], [cx, 10], [cx - 4, 13], [cx - 5, 20]], locks); q.rect(cx - 3, 12, 6, 1, bright); q.rect(cx - 1, 12, 2, 2, gold)
    })
    if (!back) arm()
  }, spark(p, _, step) {
    // A black feather falls for every white one.
    for (const [x, y, k] of [[12, 48, 0], [82, 42, 1], [75, 56, 0], [23, 58, 1]]) { const v = y + ((step * 3 + k * 5) % 12), u = x + (step % 2); if (!p.solid(u, v) && !p.solid(u + 2, v + 1)) { p.rect(u, v, 3, 1, k ? JET : WHITE); p.rect(u + 2, v + 1, 2, 1, k ? JET : DOWN) } }
  } },
} satisfies Record<string, Beast>
