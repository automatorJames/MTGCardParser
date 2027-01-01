import { type Fill, hex, lit, mix, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, EMBER, FLAME, INK, legs, sink, slab, WHITE } from './tools.ts'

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

const SNOW = hex('#f6f1e4'), FROST = hex('#cfc8ba'), SLUSH = hex('#99928a'), MAW = hex('#5a1620'), GUM = hex('#c4484c')
/** White fur in strokes, darker toward the belly. */
const fur = (cy: number, ry: number): Fill => (x, y) => { const u = Math.floor(x), v = Math.floor(y), t = (y - cy) / ry, row = Math.floor((v + 400) / 5), k = (u + (v % 5 > 2 ? 1 : 0) + row * 5 + 400) % 11; return k < 1 && (v + 400) % 5 < 4 ? (t > 0.5 ? SLUSH : FROST) : t > 0.62 + 0.12 * Math.sin(u * 1.9) ? FROST : SNOW }
/** Tufts of it that stand out along an edge. */
const tufts = (q: Pixels, at: Pt[], [dx, dy]: Pt, f: RGB = SNOW) => at.forEach(([x, y]) => { const n = Math.hypot(dx, dy) || 1, u = (-dy / n) * 2.4, v = (dx / n) * 2.4; q.poly([[x - u, y - v], [x + u, y + v], [x + dx, y + dy]], f) })
const spike = (q: Pixels, [x, y]: Pt, [dx, dy]: Pt) => { const n = Math.hypot(dx, dy) || 1, u = (-dy / n) * 1.8, v = (dx / n) * 1.8; dx *= 1.25; dy *= 1.25; q.poly([[x - u, y - v], [x + u, y + v], [x + dx, y + dy]], hex('#5b606e')); q.line(x - u * 0.4, y - v * 0.4, x + dx * 0.7, y + dy * 0.7, hex('#aab0bf')) }

/** Champions of Kamigawa. */
export const CHAMPIONS = {
  /** A great shaggy white dog in the middle of a bark that is most of its head: eyes squeezed shut, every tooth on show, and an iron collar of spikes with a handle for whoever dares to hold it. */
  isamaru: { w: 80, h: 60, body: 42, paint(p, view, step) {
    const s = legs(step), d = sink(step), foot = 58, iron = hex('#3d414d'), g = d * 2
    const leg = (q: Pixels, x: number, y: number, x1: number, lift: number, t: number, hind: boolean) => { const f = foot - lift; limb(q, [[x, y], [hind ? x - 3 + (x1 - x) * 0.3 : (x + x1) / 2 + 1, (y + f) / 2 + 1], [x1, f - 3]], 9, lit(SNOW, t), 5); q.rect(x1 - 3, f - 3, 8, 3, lit(SNOW, t)); q.rect(x1 - 2, f - 4, 5, 1, lit(SNOW, t)); for (const u of [1, 3]) q.rect(x1 + u, f - 2, 1, 2, lit(SLUSH, t)) }
    const ring = (q: Pixels, x: number, y: number, rx: number, ry: number) => { q.ellipse(x, y, rx, ry, (a, b) => { const u = (a + 0.5 - x) / (rx - 2), v = (b + 0.5 - y) / (ry - 2); return u * u + v * v < 1 ? null : b < y ? hex('#8b91a2') : iron }) }
    if (view === 'side') {
      const y = 35 + d
      before(p, q => { const t = curve([[17, y - 1], [10, y - 5], [8 - s, y - 13], [13 - s, y - 18], [17 - s, y - 15]]); t.forEach(([a, b], i) => q.ellipse(a, b, 2.6 + Math.sin(i / 17) * 1.6, 2.6 + Math.sin(i / 17) * 1.6, i % 7 < 2 ? FROST : SNOW)); tufts(q, [[7 - s, y - 8], [7 - s, y - 13]], [-3, -3]) })
      before(p, q => leg(q, 23, y + 4, 23 - s * 5, s < 0 ? 2 : 0, 0.74, true)); before(p, q => leg(q, 44, y + 5, 46 + s * 5, s > 0 ? 2 : 0, 0.74, false))
      before(p, q => {
        q.ellipse(23, y + 1, 10, 9.5, fur(y, 10)); q.poly([[21, y - 8], [38, y - 13], [48, y - 12], [52, y + 4], [46, y + 12], [34, y + 10], [22, y + 9]], fur(y, 12)); q.ellipse(44, y, 9.5, 12, fur(y, 12))
        tufts(q, [[30, y + 9], [36, y + 10], [41, y + 11]], [-2, 5], FROST); tufts(q, [[51, y + 4], [50, y + 8]], [3, 4]); tufts(q, [[22, y - 7], [29, y - 9]], [-5, -1])
      })
      before(p, q => leg(q, 19, y + 5, 18 + s * 5, s > 0 ? 2 : 0, 1, true)); before(p, q => leg(q, 41, y + 7, 42 - s * 5, s < 0 ? 2 : 0, 1, false)); p.line(37, y + 4, 39, y + 10, FROST); p.line(24, y + 3, 26, y + 8, FROST)
      const hy = 20 + d
      before(p, q => { q.poly([[33, hy - 4], [44, hy - 13], [56, hy + 4], [57, hy + 21], [46, hy + 20], [37, hy + 11]], fur(hy + 4, 18)) })
      before(p, q => { const c = curve([[34, hy - 4], [38, hy + 7], [45, hy + 16], [54, hy + 21]]); for (const a of c) q.ellipse(a[0], a[1], 2, 2, iron); for (const [a, b] of [[2, [-5, -4]], [12, [-6, 0]], [22, [-4, 4]], [31, [-2, 6]], [39, [1, 6]]] as [number, Pt][]) spike(q, c[a], b) }); before(p, q => ring(q, 34, hy - 9, 5, 4))
      // The head thrown back: a jaw above, a jaw below, and the bark between them.
      before(p, q => {
        q.poly([[48, hy - 1], [68, hy - 8 - g * 0.5], [70, hy - 3], [64, hy + 13 + g], [55, hy + 15 + g], [48, hy + 8]], MAW)
        q.poly([[53, hy + 7], [62, hy + 3], [65, hy + 7 + g], [59, hy + 11 + g], [54, hy + 11]], GUM); q.line(56, hy + 6, 62, hy + 5, hex('#e88a88'))
        q.poly([[44, hy + 2], [50, hy + 1], [54, hy + 9], [57, hy + 11 + g], [66, hy + 10 + g], [66, hy + 14 + g], [60, hy + 18 + g], [51, hy + 15 + g * 0.5], [44, hy + 9]], fur(hy + 6, 12))
        q.poly([[40, hy + 4], [41, hy - 7], [47, hy - 13], [55, hy - 14], [60, hy - 14 - g * 0.5], [70, hy - 13 - g], [73, hy - 9 - g], [71, hy - 5 - g * 0.5], [60, hy - 3], [53, hy + 1], [51, hy + 6], [45, hy + 9]], fur(hy - 3, 14))
        q.rect(70, hy - 13 - g, 4, 4, INK); q.rect(70, hy - 13 - g, 2, 1, SLUSH)
        for (const [x, y0, l] of [[55, 0, 3], [58, -1, 3], [61, -2, 3], [64, -3, 3], [68, -4, 6]]) q.poly([[x - 1.5, hy + y0 - (x > 62 ? g * 0.5 : 0) - 1], [x + 1.5, hy + y0 - (x > 62 ? g * 0.5 : 0) - 1], [x, hy + y0 + l]], WHITE)
        for (const [x, l] of [[59, 3], [62, 3], [65, 6]]) q.poly([[x - 1.5, hy + 12 + g], [x + 1.5, hy + 12 + g], [x, hy + 11 + g - l]], WHITE)
        q.line(54, hy - 9, 59, hy - 7, INK); q.line(54, hy - 5, 59, hy - 7, INK); q.line(52, hy - 12, 58, hy - 11, SLUSH); q.line(62, hy - 9, 64, hy - 6, FROST); q.line(65, hy - 10, 67, hy - 7, FROST)
      })
      before(p, q => { q.poly([[45, hy - 11], [38, hy - 12 + d], [34, hy - 6 + d], [40, hy - 5], [46, hy - 6]], SNOW); q.poly([[43, hy - 9], [38, hy - 10 + d], [37, hy - 7 + d], [42, hy - 7]], hex('#d8a79c')) })
      return
    }
    const back = view === 'back', cx = 40, y = 37 + d
    const pair = (q: Pixels, x: number, lift: number, t: number) => { const f = foot - lift; bar(q, [x, y + 4], [x, f - 2], 9, lit(SNOW, t), 7); q.rect(x - 4, f - 4, 9, 4, lit(SNOW, t)); for (const u of [-2, 1]) q.rect(x + u, f - 2, 1, 2, lit(SLUSH, t)) }
    if (back) {
      const hy = 16 + d
      before(p, q => { q.ellipse(cx, hy + 1, 12, 11, fur(hy, 12)); tufts(q, [[cx - 11, hy + 4], [cx - 9, hy + 9]], [-4, 3]); tufts(q, [[cx + 11, hy + 4], [cx + 9, hy + 9]], [4, 3]) })
      for (const u of [-1, 1]) before(p, q => q.poly([[cx + u * 5, hy - 9], [cx + u * 12, hy - 10 + d], [cx + u * 20, hy - 4 + d * 2], [cx + u * 10, hy]], u > 0 ? FROST : SNOW))
      before(p, q => { q.ellipse(cx, hy + 13, 13, 4, iron); for (const u of [-13, -8, 8, 13]) spike(q, [cx + u * 0.9, hy + 12], [u * 0.4, -3]) }); 
      for (const u of [-1, 1]) before(p, q => pair(q, cx + u * 8, u * s > 0 ? 3 : 0, u > 0 ? 0.86 : 1))
      before(p, q => { q.ellipse(cx, y + 2, 14, 13, fur(y, 13)); tufts(q, [[cx - 13, y + 4], [cx - 11, y + 9]], [-3, 4]); tufts(q, [[cx + 13, y + 4], [cx + 11, y + 9]], [3, 4]); tufts(q, [[cx - 4, y + 13], [cx + 4, y + 13]], [0, 4], FROST) }); before(p, q => ring(q, cx, hy + 9, 6.5, 5.5))
      before(p, q => { const t = curve([[cx, y + 5], [cx + 7 + s, y + 3], [cx + 16 + s * 2, y - 3], [cx + 19 + s * 3, y - 11], [cx + 14 + s * 3, y - 14]]); t.forEach(([a, b], i) => q.ellipse(a, b, 3 + Math.sin(i / 17) * 1.5, 3 + Math.sin(i / 17) * 1.5, i % 8 < 2 ? FROST : SNOW)) })
      return
    }
    before(p, q => { const t = curve([[cx + 10, y], [cx + 20 + s, y - 4], [cx + 22 + s * 2, y - 12], [cx + 17 + s * 2, y - 14]]); for (const [a, b] of t) q.ellipse(a, b, 3.4, 3.4, FROST) })
    for (const u of [-1, 1]) before(p, q => pair(q, cx + u * 11, u * s < 0 ? 2 : 0, 0.74))
    before(p, q => { q.ellipse(cx, y, 14, 13, fur(y, 13)); tufts(q, [[cx - 13, y + 1], [cx - 12, y + 7]], [-4, 3]); tufts(q, [[cx + 13, y + 1], [cx + 12, y + 7]], [4, 3]) })
    for (const u of [-1, 1]) before(p, q => pair(q, cx + u * 6, u * s > 0 ? 3 : 0, u > 0 ? 0.88 : 1)); before(p, q => { q.ellipse(cx, y + 2, 10, 9, fur(y, 13)); tufts(q, [[cx - 6, y + 8], [cx, y + 10], [cx + 6, y + 8]], [0, 6]) })
    before(p, q => { const c = curve([[cx - 15, y - 9], [cx - 9, y - 1], [cx, y + 2], [cx + 9, y - 1], [cx + 15, y - 9]]); for (const a of c) q.ellipse(a[0], a[1], 2.2, 2.2, iron); for (const [a, b] of [[3, [-7, 1]], [14, [-5, 5]], [28, [0, 7]], [42, [5, 5]], [53, [7, 1]]] as [number, Pt][]) spike(q, c[a], b) })
    const hy = 19 + d
    for (const u of [-1, 1]) before(p, q => { q.poly([[cx + u * 6, hy - 11], [cx + u * 13, hy - 12 + d], [cx + u * 21, hy - 6 + d * 2], [cx + u * 11, hy - 2]], u > 0 ? FROST : SNOW); q.poly([[cx + u * 11, hy - 8], [cx + u * 14, hy - 9 + d], [cx + u * 18, hy - 6 + d * 2], [cx + u * 12, hy - 4]], hex('#d8a79c')) })
    before(p, q => {
      q.ellipse(cx, hy - 1, 13, 13, fur(hy - 2, 16)); q.poly([[cx - 12, hy], [cx + 12, hy], [cx + 9, hy + 15 + g], [cx + 4, hy + 18 + g], [cx - 4, hy + 18 + g], [cx - 9, hy + 15 + g]], fur(hy, 18)); tufts(q, [[cx - 11, hy + 3], [cx - 10, hy + 9]], [-4, 3]); tufts(q, [[cx + 11, hy + 3], [cx + 10, hy + 9]], [4, 3])
      q.ellipse(cx, hy + 7 + g / 2, 8.4, 8.6 + g / 2, MAW); q.ellipse(cx, hy + 11 + g, 4.6, 4.2, GUM); q.rect(cx, hy + 8 + g, 1, 5, hex('#8e2b34'))
      for (const [u, l] of [[-6, 6], [-3, 3], [0, 3], [3, 3], [6, 6]]) q.poly([[cx + u - 1.5, hy + (u && Math.abs(u) > 4 ? 1 : 0)], [cx + u + 1.5, hy + (u && Math.abs(u) > 4 ? 1 : 0)], [cx + u, hy + l + 1]], WHITE)
      for (const u of [-5, 5]) q.poly([[cx + u - 1.5, hy + 14 + g], [cx + u + 1.5, hy + 14 + g], [cx + u, hy + 9 + g]], WHITE); for (const u of [-2, 1]) q.rect(cx + u, hy + 14 + g, 2, 2, WHITE)
      q.poly([[cx - 8, hy + 1], [cx - 5, hy - 5], [cx + 5, hy - 5], [cx + 8, hy + 1], [cx + 4, hy], [cx - 4, hy]], SNOW); q.rect(cx - 3, hy - 6, 6, 4, INK); q.rect(cx - 2, hy - 6, 2, 1, SLUSH); for (const u of [-6, 5]) { q.rect(cx + u, hy - 2, 1, 1, SLUSH); q.rect(cx + u * 0.8, hy, 1, 1, SLUSH) }
      // Shut tight.
      for (const u of [-1, 1]) { const x = cx - 0.5; q.line(x + u * 9, hy - 9, x + u * 4, hy - 6, INK); q.line(x + u * 9, hy - 4, x + u * 4, hy - 6, INK); q.line(x + u * 8, hy - 11, x + u * 3, hy - 9, SLUSH) }
    })
  }, spark(p, view, step) {
    // What flies when it barks.
    if (view === 'back' || step % 2 === 0) return
    for (const [x, y] of view === 'side' ? [[74, 20], [76, 26], [73, 31]] : [[23, 34], [57, 32], [54, 39]]) p.rect(x, y, x % 2 ? 1 : 2, x % 2 ? 1 : 2, WHITE)
  } },

  /** A moonfolk lady with no time for you: mauve hair in great lobes and long ears looped beside a pale face with ink on its brow, a collar like two dark leaves edged in gold, a red cloth over one arm, claws, and a mirror of orange cloud in a golden scroll behind her head. */
  meloku: { w: 72, h: 78, body: 48, flies: true, glow: 0.08, paint(p, view, step) {
    const s = legs(step), d = sink(step), back = view === 'back', side = view === 'side', w = [0, 1, 0, -1][step % 4], foot = 75
    const mauve = hex('#9a8296'), deep = hex('#5f4a62'), pale = hex('#e2cfd8'), dusk = hex('#b499ac'), blue = hex('#3f4d86'), navy = hex('#262c56'), red = hex('#b93224'), wine = hex('#7c1c1e'), leaf = hex('#2f3f2c'), gilt = hex('#d9b53c'), teal = hex('#7fd8d8'), claw = hex('#4a3040')
    const cx = side ? 36 : 36, hy = 24 + d, top = 37 + d
    // The mirror: scrolls of gold about a cloud lit from behind.
    const cloud: Fill = (x, y) => { const t = Math.hypot(x - cx - w, (y - hy + 1) * 1.05), k = Math.sin(x * 0.5 + step) + Math.sin(y * 0.6 - x * 0.2); return t + k * 1.5 < 9 ? hex('#ffd77a') : t + k * 1.5 < 15 ? hex('#f59a3c') : hex('#d9602a') }
    const rim = (q: Pixels, rx: number, x0: number, glass: Fill | null) => {
      const at: Pt[] = []; for (let i = 0; i <= 96; i++) { const a = (i / 96) * 6.283, r = 1 + 0.07 * Math.abs(Math.sin(a * 4)); at.push([x0 + Math.cos(a) * rx * r, hy - 1 + Math.sin(a) * 18.5 * r]) }
      if (glass) q.poly(at, glass); at.forEach(([x, y], i) => q.rect(Math.round(x - 1), Math.round(y - 1), 2, 2, i % 12 < 6 ? gilt : hex('#f6e07a')))
      for (const a of [0.1, 0.9, 2.24, 3.04, 3.9, 5.5]) { const x = x0 + Math.cos(a) * rx * 1.05, y = hy - 1 + Math.sin(a) * 19.4; q.ellipse(x, y, Math.min(2.6, rx * 0.5), 2.6, gilt); q.rect(x - 0.5, y - 0.5, 1, 1, wine) }
    }
    const robe = (q: Pixels, l: number, r: number, wide: number) => q.poly([[l, top + 3], [r, top + 3], [r + 1, top + 18], [cx + wide + w, foot - 1], [cx + wide * 0.5 + w, foot + 1], [cx + w * 2, foot - 1], [cx - wide * 0.5 + w, foot + 1], [cx - wide + w, foot - 1], [l - 1, top + 18]], (x, y) => { const k = (Math.round(x + (y > top + 18 ? (x - cx) * -0.02 * (y - top) : 0)) + 90 + (y > 58 ? s : 0)) % 7; return y > foot - 4 ? gilt : k < 2 ? navy : k === 4 ? lit(blue, 1.15) : blue })
    const petal = (q: Pixels, a: Pt, b: Pt, wide: number) => { const mx = a[0] * 0.45 + b[0] * 0.55, my = a[1] * 0.45 + b[1] * 0.55, n = Math.hypot(b[0] - a[0], b[1] - a[1]), u = (-(b[1] - a[1]) / n) * wide, v = ((b[0] - a[0]) / n) * wide; q.poly([a, [mx + u, my + v], b, [mx - u, my - v]], gilt); q.poly([[a[0] * 0.9 + mx * 0.1, a[1] * 0.9 + my * 0.1], [mx + u * 0.72, my + v * 0.72], [b[0] * 0.85 + mx * 0.15, b[1] * 0.85 + my * 0.15], [mx - u * 0.72, my - v * 0.72]], (x, y) => ((Math.round(x * 2 + y) + 90) % 7 < 2 ? hex('#8c8a34') : leaf)) }
    const hand = (q: Pixels, x: number, y: number, e: number) => { q.ellipse(x, y, 3, 2.4, pale); for (let i = 0; i < 3; i++) { const u = x - e * (5 - i * 3), l = 5 + i + (i === step ? -2 : 0); q.line(x - e * (2 - i), y, u, y + 2, pale, 1); q.line(u, y + 2, u - e * (i < 2 ? 1 : 0), y + 4, dusk, 1); q.line(u - e * (i < 2 ? 1 : 0), y + 5, u, y + 3 + l, claw, 1) } }
    const cloth = (q: Pixels, x: number, y: number, wide: number, tall: number) => { q.poly([[x, y], [x + wide, y + 1], [x + wide + 1 + w, y + tall], [x + 1 + w, y + tall + 1]], (a, b) => { const u = a - x - wide * 0.45, v = b - y - tall * 0.45, r = Math.hypot(u, v); return (r > 4 && r < 5) || r < 1.3 ? wine : (Math.round(a) * 3 + Math.round(b) * 5 + 90) % 13 < 1 ? hex('#e0662e') : red }); q.line(x, y, x + 1 + w, y + tall, gilt, 2); q.line(x + 1 + w, y + tall, x + wide + w, y + tall - 1, gilt, 1) }
    const lobe = (q: Pixels, x: number, y: number, rx: number, ry: number, t = 1) => { q.ellipse(x, y, rx, ry, ball(lit(mauve, t), x, y, rx, ry)); q.line(x - rx * 0.4, y - ry * 0.5, x - rx * 0.1, y + ry * 0.6, lit(deep, 1.2)) }
    // An ear: long, looped, and pale inside, with a clasp of gold at its end.
    const ear = (q: Pixels, x: number, y: number, e: number, long: number) => { const c = curve([[x, y], [x + e * 2, y + long * 0.45], [x - e * 1, y + long * 0.85], [x - e * 2, y + long]]); c.forEach(([a, b], i) => q.ellipse(a, b, 2.5 - (i / c.length) * 0.6, 2.5, pale)); c.forEach(([a, b], i) => { if (i % 3 === 0 && i > 6) q.rect(a, b, 1, 1, dusk) }); q.rect(x - e * 1.6 - 1.5, y + long * 0.72, 4, 3, gilt) }
    if (side) {
      before(p, q => rim(q, 4.5, cx - 15, cloud))
      before(p, q => { q.poly([[cx - 3, top + 6], [cx + 8, top + 8], [cx + 15, top + 12], [cx + 12, top + 26], [cx + 4, top + 22]], navy) })
      before(p, q => robe(q, cx - 7, cx + 7, 13)); before(p, q => { q.poly([[cx - 3, top - 4], [cx + 4, top - 4], [cx + 6, top + 6], [cx - 4, top + 5]], red); q.line(cx - 3, top, cx + 4, top + 1, wine) })
      before(p, q => petal(q, [cx + 8, top + 11], [cx - 15, top - 6], 6)); p.ellipse(cx + 7, top + 10, 1.8, 2.4, teal)
      before(p, q => hand(q, cx + 19, top + 14 + w, -1)); before(p, q => { q.poly([[cx - 6, top + 8], [cx + 2, top + 9], [cx + 17, top + 12 + w], [cx + 17, top + 17 + w], [cx + 2, top + 21], [cx - 6, top + 17]], slab(blue, cx - 6, 22)); cloth(q, cx + 4, top + 12 + w * 0.5, 13, 17); q.line(cx + 17, top + 12 + w, cx + 18, top + 28, gilt, 1) })
      before(p, q => { lobe(q, cx - 10, hy - 3, 7, 7.5, 0.9) }); before(p, q => { q.poly([[cx - 5, hy - 7], [cx + 6, hy - 7], [cx + 8, hy - 2], [cx + 8, hy + 1], [cx + 10, hy + 3], [cx + 8, hy + 5], [cx + 7, hy + 9], [cx + 3, hy + 12], [cx - 4, hy + 8]], (x, y) => (x < cx + 1 || y > hy + 8 ? dusk : pale)); q.rect(cx + 5, hy, 3, 1, INK); q.rect(cx + 6, hy + 1, 1, 1, INK); q.line(cx + 5, hy - 2, cx + 8, hy - 1, claw); q.rect(cx + 5, hy - 5, 2, 2, claw); q.rect(cx + 7, hy + 6, 2, 1, hex('#7c3a50')) })
      before(p, q => { lobe(q, cx + 1, hy - 11, 8, 5.5); lobe(q, cx - 5, hy - 9, 7, 7) }); before(p, q => { q.rect(cx + 5, hy - 9, 3, 3, gilt) }); before(p, q => ear(q, cx - 4, hy - 4, -1, 15 + d)); before(p, q => lobe(q, cx - 5, hy - 6, 5, 4.5)); return
    }
    const e = back ? -1 : 1, X = (u: number) => cx + e * u
    if (!back) p.ellipse(cx, hy, 1, 1, pale), before(p, q => rim(q, 21, cx, cloud))
    before(p, q => robe(q, cx - 9, cx + 9, 17))
    if (!back) {
      // Her other sleeve, and the collar over both shoulders.
      before(p, q => q.poly([[cx + 7, top + 4], [cx + 14, top + 8], [cx + 17, top + 22], [cx + 13, top + 30], [cx + 6, top + 24]], slab(blue, cx + 4, 14)))
      before(p, q => { q.poly([[cx - 4, top - 4], [cx + 4, top - 4], [cx + 6, top + 5], [cx, top + 11], [cx - 6, top + 5]], red); q.line(cx - 4, top, cx + 3, top, wine); q.ellipse(cx, top + 2.5, 2, 2, gilt) })
      for (const u of [-1, 1]) before(p, q => petal(q, [cx + u, top + 12], [cx + u * 29, top - 7], 6)); before(p, q => { q.ellipse(cx, top + 11, 2, 2.8, teal); q.rect(cx - 1, top + 9, 1, 2, WHITE) })
      before(p, q => hand(q, cx - 16, top + 13 + w, 1)); before(p, q => { q.poly([[cx - 14, top + 11 + w], [cx - 12, top + 17 + w], [cx - 7, top + 20], [cx - 4, top + 14]], blue); cloth(q, cx - 13, top + 14 + w * 0.5, 22, 17) })
    } else {
      for (const u of [-1, 1]) before(p, q => q.poly([[cx + u * 7, top + 4], [cx + u * 13, top + 8], [cx + u * 15, top + 20], [cx + u * 12, top + 25], [cx + u * 6, top + 22]], u > 0 ? blue : lit(blue, 0.85))); before(p, q => hand(q, X(-17), top + 14 + w, -1)); before(p, q => q.poly([[X(-10), top + 12], [X(-15), top + 13 + w], [X(-15), top + 29], [X(-10), top + 27]], red))
      for (const u of [-1, 1]) before(p, q => petal(q, [cx + u, top + 9], [cx + u * 29, top - 7], 6))
    }
    for (const u of [-1, 1]) before(p, q => lobe(q, cx + u * 12, hy - 5, 7.5, 7, u > 0 ? 0.88 : 1))
    for (const u of [-1, 1]) before(p, q => ear(q, cx + u * 11, hy - 2, u, 13 + (u * s > 0 ? 1 : 0)))
    if (!back) before(p, q => {
      q.poly([[cx - 6, hy - 8], [cx + 6, hy - 8], [cx + 7, hy], [cx + 5, hy + 7], [cx + 1, hy + 12], [cx - 1, hy + 12], [cx - 5, hy + 7], [cx - 7, hy]], x => (x > cx + 3 ? dusk : pale))
      // The ink on her brow, and the look below it.
      q.rect(cx - 1, hy - 5, 2, 6, claw); q.rect(cx - 3, hy - 4, 1, 2, claw); q.rect(cx + 2, hy - 4, 1, 2, claw); q.rect(cx - 2, hy - 2, 1, 1, claw); q.rect(cx + 1, hy - 2, 1, 1, claw)
      for (const u of [-1, 1]) { const x = u < 0 ? cx - 6 : cx + 2; q.rect(x, hy, 4, 1, claw); q.rect(u < 0 ? x : x + 3, hy - 1, 1, 1, claw); q.rect(x, hy + 1, 4, 1, WHITE); q.rect(u < 0 ? x + 2 : x + 1, hy + 1, 1, 1, INK); q.rect(x, hy + 2, 4, 1, dusk); q.set(u < 0 ? x + 1 : x + 2, hy + 4, claw) }
      q.rect(cx, hy + 3, 1, 3, dusk); q.rect(cx - 2, hy + 7, 4, 1, hex('#7c3a50')); q.rect(cx - 1, hy + 8, 2, 1, hex('#a8607a'))
    })
    else before(p, q => { q.ellipse(cx, hy, 9, 11, mauve); for (const u of [-5, -1, 3]) q.line(cx + u, hy - 6, cx + u * 1.1, hy + 9, deep) })
    for (const u of [-1, 1]) before(p, q => lobe(q, cx + u * 5, hy - 11, 5.6, 6, u > 0 ? 0.88 : 1)); before(p, q => { q.ellipse(cx, hy - 9, 2.4, 2.8, gilt); if (!back) { q.rect(cx - 1, hy - 10, 1, 1, INK); q.rect(cx + 1, hy - 10, 1, 1, INK) } })
    if (back) {
      // From behind she is seen through the mirror.
      const q = new Pixels(p.w, p.h); rim(q, 21, cx, cloud)
      for (let y = 0; y < p.h; y++) for (let x = 0; x < p.w; x++) if (q.solid(x, y)) { const k = (y * p.w + x) * 4, c: RGB = [q.data[k], q.data[k + 1], q.data[k + 2]], under: RGB = [p.data[k], p.data[k + 1], p.data[k + 2]], edge = Math.hypot((x - cx) / 21, (y - hy + 1) / 18.5) > 0.93; p.set(x, y, edge || !p.solid(x, y) ? c : mix(under, c, 0.24)) }
    }
  } },

  /** A black star of a dragon: one long violet coil in the air, thorns all along its back and red jewels along its belly, a crown of horns, whiskers, and a yellow mist where its tail ought to be. */
  kokusho: { w: 106, h: 82, body: 42, flies: true, glow: 0.08, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', plum = hex('#83607f'), night = hex('#2a1c30'), rose = hex('#b98f9c'), belly = hex('#4a2e48'), ruby = hex('#f0384a'), a = (step * Math.PI) / 2
    const wave = (at: Pt[]): Pt[] => at.map(([x, y], i) => [x + Math.sin(a + i * 1.3) * 1.2, y + Math.cos(a + i * 1.1) * 1.8])
    // A stretch of the coil, in scales; thorns stand on whichever side is up, jewels sit on the other.
    const coil = (c: Pt[], wide: (t: number) => number) => before(p, q => {
      const n = c.length - 1, lo = 0, hi = n, at = (i: number) => { const u = c[Math.max(0, i - 1)], v = c[Math.min(n, i + 1)], l = Math.hypot(v[0] - u[0], v[1] - u[1]) || 1; let nx = -(v[1] - u[1]) / l, ny = (v[0] - u[0]) / l; if (ny > 0) { nx = -nx; ny = -ny } return { x: c[i][0], y: c[i][1], nx, ny, r: wide(i / n) / 2 } }
      for (let i = lo; i <= hi; i++) { const o = at(i); if (i % 5 === 0 && o.ny < -0.3) { const l = (i % 15 === 0 ? 8 : 4.5) * Math.min(1, o.r / 3.4); q.poly([[o.x - o.ny * 2 + o.nx * o.r * 0.6, o.y + o.nx * 2 + o.ny * o.r * 0.6], [o.x + o.ny * 2 + o.nx * o.r * 0.6, o.y - o.nx * 2 + o.ny * o.r * 0.6], [o.x + o.nx * (o.r + l) - 1, o.y + o.ny * (o.r + l)]], night) } }
      for (let i = lo; i <= hi; i++) { const o = at(i); q.ellipse(o.x, o.y, o.r, o.r, plum) }
      for (let i = lo; i <= hi; i++) { const o = at(i); for (let k = -o.r; k <= o.r - 0.5; k += 0.5) { const t = k / o.r; if (Math.abs(t) > 0.95) continue; const row = Math.round(k / 2), net = (i + (row % 2 ? 2 : 0)) % 4 === 0 || Math.abs(k / 2 - row) < 0.05; q.set(o.x - o.nx * k, o.y - o.ny * k, t > 0.3 ? belly : t < -0.55 ? rose : net ? hex('#61435f') : plum) } }
      for (let i = lo; i <= hi * 0.62; i++) if (i % 6 === 3) { const o = at(i); if (o.r > 3.5) { const x = Math.round(o.x - o.nx * o.r * 0.62 - 1), y = Math.round(o.y - o.ny * o.r * 0.62 - 1); q.rect(x, y, 2, 2, ruby); q.set(x, y, hex('#ffb0a0')) } }
    })
    // The mist has a face in it, as such mists do.
    const mist = (x: number, y: number, k: number) => before(p, q => {
      for (const [u, v, r] of [[-9, 3, 4.5], [0, 5, 5], [9, 3, 5], [-5, -3, 5.5], [4, -4, 6.5], [0, 0, 7]]) q.ellipse(x + (u + Math.sin(a + u)) * k, y + (v + Math.cos(a + v)) * k, r * k, r * k, (m, b) => { const t = b - y + Math.sin(m * 0.8) * 1.6 + (m - x) * 0.3; return t < -4 * k ? hex('#f1e9a8') : t > 4 * k ? hex('#a39a58') : hex('#d3c97e') })
      for (const u of [-3, 2]) q.rect(x + u, y - 3, 2, 3, hex('#6f6836')); q.rect(x - 1, y + 2, 3, 2, hex('#6f6836'))
    })
    const horns = (q: Pixels, x: number, y: number, list: [number, number, number, number][]) => { for (const [u, v, du, dv] of list) bar(q, [x + u, y + v], [x + u + du, y + v + dv], 3.4, night, 0.8) }
    if (side) {
      const c = curve(wave([[95, 62], [96, 48], [88, 40], [78, 44], [70, 58], [55, 69], [36, 72], [18, 65], [13, 50], [23, 39], [39, 41], [54, 44], [62, 34], [57, 24], [66, 19]])), wide = (t: number) => (t < 0.35 ? 4 + t * 22 : t < 0.6 ? 11.7 : 11.7 - (t - 0.6) * 9)
      coil(c, wide); mist(88, 68, 1)
      const x = c[c.length - 1][0] + 4, y = c[c.length - 1][1] - 1, g = sink(step) * 1.5
      before(p, q => { horns(q, x - 2, y - 2, [[0, -3, -12, -8], [-2, 0, -14, -3], [-2, 2, -12, 3], [3, -4, -7, -9], [1, 4, -8, 7]]); for (const [u, v] of [[-9, -5], [-11, -1], [-8, 3]]) q.rect(x + u, y + v, 3, 1, rose) })
      before(p, q => { q.poly([[x - 2, y + 2], [x + 6, y + 3], [x + 15, y + 7 + g], [x + 13, y + 10 + g], [x + 4, y + 9], [x - 3, y + 6]], lit(plum, 0.8)); q.poly([[x + 2, y + 2], [x + 16, y + 3], [x + 14, y + 7 + g], [x + 5, y + 5]], hex('#e0662e')) })
      before(p, q => { q.poly([[x - 6, y - 4], [x, y - 7], [x + 6, y - 5], [x + 9, y - 2], [x + 17, y - 1], [x + 20, y + 2], [x + 18, y + 4], [x + 8, y + 3], [x + 2, y + 6], [x - 5, y + 5]], (_, v) => (v < y - 2 ? rose : plum)); horns(q, x + 5, y - 5, [[0, 0, -4, -6]]); q.rect(x + 5, y - 2, 3, 2, FLAME); q.rect(x + 7, y - 2, 1, 2, INK); q.line(x + 3, y - 4, x + 8, y - 2, night); q.rect(x + 18, y, 1, 1, night); q.rect(x + 18, y + 4, 1, 3, WHITE); q.rect(x + 14, y + 4, 1, 2, WHITE); q.rect(x + 11, y + 4, 1, 2, WHITE) })
      for (const [u, v, t] of [[18, 0, 1], [14, 9 + g, 0]]) { const l = curve([[x + u, y + v], [x + u + 5, y + v - t * 3 + 3], [x + u + 8 + Math.sin(a), y + v + (t ? -7 : 4)]], 8); for (const m of l) p.set(m[0], m[1], night) }
      return
    }
    const M = (at: Pt[]): Pt[] => (back ? at.map(([x, y]) => [106 - x, y]) : at)
    const c = curve(wave(M([[92, 32], [84, 28], [82, 38], [93, 52], [80, 68], [53, 73], [27, 70], [13, 56], [22, 42], [39, 42], [53, 48], [63, 40], [58, 30], [53, 25]]))), wide = (t: number) => (t < 0.35 ? 4 + t * 24 : t < 0.6 ? 12.4 : 12.4 - (t - 0.6) * 9)
    const [x, y] = [c[c.length - 1][0], c[c.length - 1][1] - 2], tail = c[0]
    if (back) before(p, q => q.ellipse(x, y, 7, 7, plum))
    coil(c, wide); mist(tail[0] + (back ? 1 : -1), tail[1] - 5, 0.8)
    before(p, q => { for (const u of [-1, 1]) horns(q, x, y, [[u * 4, -5, u * 12, -10], [u * 6, -2, u * 15, -4], [u * 6, 2, u * 13, 3], [u * 2, -5, u * 5, -11]]); horns(q, x, y, [[0, -5, 0, -9]]) })
    if (back) { before(p, q => { q.ellipse(x, y, 8, 8, ball(plum, x, y, 8, 8)); for (const v of [-7, -2, 3]) { q.poly([[x - 3, y + v], [x + 3, y + v], [x, y + v + 6]], night); q.rect(x - 1, y + v, 2, 2, rose) } }); return }
    const g = sink(step) * 1.5
    before(p, q => {
      q.poly([[x - 5, y + 5], [x + 5, y + 5], [x + 4, y + 13 + g], [x - 4, y + 13 + g]], lit(plum, 0.75)); q.rect(x - 3, y + 7, 7, 5 + g, hex('#e0662e')); q.rect(x - 1, y + 9 + g, 3, 3, ruby)
      q.poly([[x - 8, y - 4], [x - 3, y - 8], [x + 3, y - 8], [x + 8, y - 4], [x + 7, y + 2], [x + 5, y + 8], [x - 5, y + 8], [x - 7, y + 2]], (u, v) => (v < y - 4 ? rose : u > x + 3 ? lit(plum, 0.82) : plum))
      q.rect(x - 4, y + 8, 1, 3, WHITE); q.rect(x + 3, y + 8, 1, 3, WHITE); q.rect(x - 2, y + 8, 1, 1, WHITE); q.rect(x + 1, y + 8, 1, 1, WHITE); q.rect(x - 3, y + 5, 2, 1, night); q.rect(x + 1, y + 5, 2, 1, night); q.rect(x - 1, y - 3, 2, 7, rose)
      for (const u of [-1, 1]) { const l = u < 0 ? x - 6 : x + 3; q.rect(l, y - 1, 3, 2, FLAME); q.rect(u < 0 ? l + 2 : l, y - 1, 1, 2, INK); q.line(x + u * 7, y - 4, x + u * 2, y - 1, night) }
    })
    for (const u of [-1, 1]) for (const m of curve([[x + u * 5, y + 7], [x + u * 11, y + 9], [x + u * (13 + Math.sin(a)), y + 17]], 9)) p.set(m[0], m[1], night)
  }, spark(p, _view, step) {
    for (let i = 0; i < 5; i++) { const x = (i * 23 + step * 3 + 7) % 92 + 4, y = (i * 17 + 30 - step * 2) % 60 + 6; if (!p.solid(x, y)) { p.set(x, y, hex('#fff3c0')); p.set(x + 1, y, hex('#e7cf7a')) } }
  } },

  /** An akki the color of rust, down on his knuckles under a knobbly shell, pointing at something you own: a nose like a spike, a grin to either side of it, pale blue eyes, and a flame on each of his two long feelers. */
  kikiJiki: { w: 78, h: 60, body: 44, glow: 0.06, paint(p, view, step) {
    const s = legs(step), d = sink(step), back = view === 'back', e = back ? -1 : 1, foot = 58, cx = back ? 40 : 37, rust = hex('#b85a22'), hot = hex('#e8924a'), dark = hex('#6b2a14'), ember = hex('#8e3e18'), bone = hex('#f3e6c0')
    const X = (u: number) => cx + e * u
    const claws = (q: Pixels, x: number, y: number, dir: number, t: number) => { q.ellipse(x, y, 3.6, 3, lit(rust, t)); for (const u of [-3, 0, 3]) { bar(q, [x + u * 0.7, y], [x + u * 1.5 + dir * 2, y + 4], 2.4, lit(hot, t), 1.4); q.rect(x + u * 1.5 + dir * 2, y + 4, 1, 1, dark) } }
    const leg = (q: Pixels, a: Pt, b: Pt, c: Pt, t: number, dir = 0) => { limb(q, [a, b, c], 7, lit(rust, t), 4.4); q.ellipse(b[0], b[1], 2.6, 2.6, lit(mix(rust, hot, 0.5), t)); q.rect(c[0] - 4 + dir * 2, c[1] - 1, 9, 3, lit(rust, t)); for (const u of [-4, 0, 4]) q.rect(c[0] + u + dir * 2, c[1] + 1, 1, 1, dark) }
    const shell = (q: Pixels, x: number, y: number, rx: number, ry: number, lean: number) => {
      q.ellipse(x, y, rx, ry, ball(rust, x, y, rx, ry))
      for (const [v, n] of [[0.5, 5], [0.05, 4], [-0.42, 3]]) for (let i = 0; i < n; i++) { const u = ((i + 0.5) / n - 0.5) * 2 * Math.sqrt(1 - v * v) * 0.92, a = x + u * rx + lean * v, b = y + v * ry, r = rx * 0.27; q.poly([[a - r, b + r * 0.6], [a - r * 0.5, b - r * 0.8], [a + r * 0.5, b - r * 0.8], [a + r, b + r * 0.6], [a, b + r * 1.2]], (m, k) => (k > b + r * 0.55 || m > a + r * 0.78 ? dark : m < a - r * 0.1 ? hot : m > a + r * 0.55 ? ember : rust)) }
    }
    const feeler = (q: Pixels, at: Pt[]) => { for (let i = 0; i + 1 < at.length; i++) bar(q, at[i], at[i + 1], 2, i ? dark : ember) }
    const nose = (q: Pixels, a: Pt, b: Pt, wide: number) => { bar(q, a, b, wide, rust, 1); q.line(a[0] - wide * 0.2, a[1], b[0], b[1] - 2, hot, 2) }
    const point = (q: Pixels, at: Pt[], tip: Pt, t: number) => { limb(q, at, 6.4, lit(rust, t), 5.4); const h = at[at.length - 1], m = at[1]; q.ellipse(m[0] - 0.5, m[1] - 1, 2.8, 2.6, lit(mix(rust, hot, 0.7), t)); q.line(m[0], m[1] + 2, h[0], h[1] + 1, lit(ember, t)); q.ellipse(h[0], h[1], 4.4, 3.8, lit(rust, t)); for (const u of [-2, 1]) q.rect(h[0] + u, h[1] + 1, 2, 3, lit(ember, t)); bar(q, h, tip, 3.4, lit(hot, t), 1.2); q.rect(tip[0] - 0.5, tip[1] - 0.5, 1, 1, bone) }
    if (view === 'side') {
      const y = 30 + d
      before(p, q => leg(q, [24, y + 8], [32 - s, y + 15], [26 - s * 5, foot - 2 - (s < 0 ? 2 : 0)], 0.7, 1))
      before(p, q => { limb(q, [[40, y + 2], [42 - s * 2, y + 13], [45 - s * 3, foot - 6 - (s > 0 ? 2 : 0)]], 6, lit(rust, 0.7), 4.4); claws(q, 45 - s * 3, foot - 5 - (s > 0 ? 2 : 0), 1, 0.7) })
      before(p, q => { q.ellipse(28, y + 5, 11, 9, ember); q.ellipse(38, y + 4, 8, 8, ember) }); before(p, q => leg(q, [22, y + 9], [31 + s, y + 15], [22 + s * 5, foot - 2 - (s > 0 ? 2 : 0)], 1, 1))
      before(p, q => { shell(q, 27, y - 3, 16, 12.5, -3); for (const [a, b] of [[12, -7], [18, -13], [26, -16], [35, -14]]) q.poly([[a - 2, y + b + 4], [a + 3, y + b + 3], [a - 1, y + b - 2]], hot) })
      const hx = 47, hy = y - 2
      before(p, q => feeler(q, [[hx - 2, hy - 6], [hx + 1, hy - 14], [hx + 9 + s, hy - 19]]))
      before(p, q => { q.poly([[hx - 9, hy - 4], [hx - 2, hy - 9], [hx + 6, hy - 6], [hx + 9, hy], [hx + 7, hy + 7], [hx - 2, hy + 9], [hx - 9, hy + 5]], (a, b) => (b < hy - 5 ? hot : a < hx - 5 ? ember : rust)); q.poly([[hx - 4, hy + 3], [hx + 7, hy + 4], [hx + 6, hy + 8], [hx - 1, hy + 8]], INK); for (let i = 0; i < 4; i++) { q.rect(hx - 2 + i * 2.5, hy + 4, 1, 2, bone); q.rect(hx - 1 + i * 2.5, hy + 7, 1, 1, bone) } })
      before(p, q => nose(q, [hx + 6, hy - 1], [hx + 16, hy + 15], 7.5)); p.poly([[hx + 1, hy - 1], [hx + 7, hy + 1], [hx + 2, hy + 2]], hex('#a8e4ff')); p.rect(hx + 4, hy, 2, 2, WHITE); p.line(hx, hy - 3, hx + 7, hy, dark, 1); p.line(hx, hy - 2, hx + 5, hy, dark, 1)
      before(p, q => { q.poly([[hx - 7, hy - 5], [hx - 4, hy - 7], [hx - 7, hy - 13]], dark); feeler(q, [[hx - 5, hy - 6], [hx - 5, hy - 15], [hx + 1 - s, hy - 20]]) })
      before(p, q => { point(q, [[35, y + 4], [44, y + 14], [56, y + 12 - s]], [68, y + 15 - s], 1); q.ellipse(34, y + 3, 5.5, 5, ball(hot, 34, y + 3, 6, 5)); q.line(30, y + 6, 37, y + 7, dark) }); return
    }
    const y = 29 + d
    const planted = (q: Pixels) => { const l = s > 0 ? 2 : 0; limb(q, [[X(-14), y - 3], [X(-24), y - 7 - l], [X(-28), y + 6], [X(-30), foot - 7 - l]], 7, rust, 4); q.ellipse(X(-25) - 0.5, y - 7 - l, 2.8, 2.6, mix(rust, hot, 0.7)); q.line(X(-27) - 1, y + 3, X(-29) - 1, y + 15, hot); claws(q, X(-30), foot - 6 - l, 0, 1) }
    const aimed = (q: Pixels) => point(q, [[X(14), y - 2], [X(24), y + 4], [X(27), y + 15 - s]], back ? [X(33), y + 13 - s] : [X(33), y + 25 - s], 0.94)
    const stance = (q: Pixels) => { leg(q, [cx - 6, y + 11], [cx - 13, y + 17], [cx - 10, foot - 2 - (s > 0 ? 3 : 0)], 0.86); leg(q, [cx + 6, y + 11], [cx + 13, y + 17], [cx + 10, foot - 2 - (s < 0 ? 3 : 0)], 0.76) }
    const feelers = (q: Pixels, v: number) => { feeler(q, [[X(-7), v], [X(-14), v - 9], [X(-9) - s, v - 16]]); feeler(q, [[X(7), v], [X(8), v - 10], [X(15) + s, v - 16]]) }
    if (back) { before(p, q => feelers(q, y - 6)); before(p, aimed); before(p, planted); before(p, stance); before(p, q => { q.ellipse(cx, y + 9, 10, 8, ember) }); before(p, q => { for (const u of [-1, 1]) q.ellipse(cx + u * 15, y - 2, 6, 5, ball(hot, cx + u * 15, y - 2, 6, 5)) }); before(p, q => shell(q, cx, y - 1, 17, 14, 0)); return }
    before(p, stance); before(p, q => q.ellipse(cx, y + 6, 11, 10, ember)); before(p, q => shell(q, cx, y - 6, 17, 13, 0)); before(p, planted); before(p, aimed)
    for (const u of [-1, 1]) before(p, q => { q.ellipse(cx + u * 15, y - 2, 6, 5, ball(hot, cx + u * 15, y - 2, 6, 5)); q.line(cx + u * 15 - 4, y + 1, cx + u * 15 + 3, y + 1, dark) })
    before(p, q => feelers(q, y - 2))
    const hy = y + 5
    before(p, q => {
      for (const u of [-1, 1]) { q.poly([[cx + u * 6, hy - 6], [cx + u * 10, hy - 5], [cx + u * 11, hy - 14]], dark); q.poly([[cx + u * 9, hy - 3], [cx + u * 17, hy - 2], [cx + u * 10, hy + 5]], rust); q.line(cx + u * 10, hy, cx + u * 15, hy - 1, dark) }
      q.poly([[cx - 11, hy - 5], [cx - 5, hy - 9], [cx, hy - 7], [cx + 5, hy - 9], [cx + 11, hy - 5], [cx + 12, hy + 3], [cx + 9, hy + 8], [cx + 3, hy + 13], [cx - 3, hy + 13], [cx - 9, hy + 8], [cx - 12, hy + 3]], (a, b) => (b < hy - 5 ? hot : a > cx + 7 ? ember : rust)); q.rect(cx - 1, hy - 8, 2, 7, hot)
      q.poly([[cx - 12, hy + 1], [cx, hy + 6], [cx + 12, hy + 1], [cx + 9, hy + 7], [cx, hy + 12], [cx - 9, hy + 7]], INK); for (const u of [-1, 1]) for (let i = 1; i < 5; i++) { const t = cx + u * (i * 2.4 + 1) - 0.5, v = hy + 5.5 - i * 1.0; q.rect(t, v, 1, 2, bone); if (i < 4) q.rect(t + u, v + 4, 1, 2, bone) }
      for (const u of [-1, 1]) { q.poly([[cx + u * 10, hy - 4], [cx + u * 2, hy], [cx + u * 7, hy + 2], [cx + u * 10, hy]], hex('#a8e4ff')); q.rect(u < 0 ? cx - 6 : cx + 4, hy - 1, 2, 2, hex('#1d4f8c')); q.line(cx + u * 11 - 0.5, hy - 5, cx + u * 2 - 0.5, hy - 1, dark, 1); q.line(cx + u * 11 - 0.5, hy - 4, cx + u * 3 - 0.5, hy - 1, dark, 1) }
    })
    before(p, q => nose(q, [cx, hy - 3], [cx + 0.5, hy + 19], 9))
  }, spark(p, view, step) {
    const s = legs(step), d = sink(step), at: Pt[] = view === 'side' ? [[56 + s, 7 + d], [48 - s, 6 + d]] : view === 'back' ? [[49 - s, 6 + d], [25 + s, 6 + d]] : [[28 - s, 9 + d], [52 + s, 9 + d]]
    at.forEach(([x, y], i) => { const t = (step + i) % 2; p.ellipse(x, y, 3, 3, hex('#e2501e')); p.poly([[x - 3, y], [x + 3, y], [x + 2 + t, y - 6 - t]], hex('#e2501e')); p.ellipse(x, y, 2, 2.4, EMBER); p.poly([[x - 1, y], [x + 2, y], [x + 1 + t, y - 4]], EMBER); p.rect(x - 1, y - 1, 2, 3, FLAME); p.rect(x - 1, y, 1, 1, WHITE) })
  } },

  /** An old snake of the woods with four arms and a tortoise's bald head, bent nearly double, rags around his wrists, who leans on two crooked sticks with two hands to each and has been expecting you. */
  sakuraTribeElder: { w: 70, h: 64, body: 46, paint(p, view, step) {
    const s = legs(step), d = sink(step), back = view === 'back', side = view === 'side', foot = 62, skin = hex('#c6c48c'), pale = hex('#efeac0'), moss = hex('#858654'), rag = hex('#84463a'), rot = hex('#57291f'), sack = hex('#6b5836'), mud = hex('#43361f'), stick = hex('#b0602e'), bark = hex('#6d3517')
    // A stick with a wriggle at the top of it, like a snake that thought better of it.
    const staff = (q: Pixels, x: number, lift: number, e: number, lean = 0) => { const t = 7 + d - lift, at: Pt[] = [[x - lean, foot - 1 - lift], [x, t + 19], [x + e * 3, t + 16], [x - e * 2, t + 12], [x + e * 1, t + 8], [x - e * 4, t + 4], [x - e * 3, t], [x + e * 2, t - 2]]; for (let i = 0; i + 1 < at.length; i++) { bar(q, at[i], at[i + 1], 2.8, stick); q.ellipse(at[i + 1][0], at[i + 1][1], 1.4, 1.4, stick) } q.line(at[0][0], at[0][1], at[1][0], at[1][1], bark); for (let i = 1; i < 7; i++) q.set(at[i][0], at[i][1] + 1, bark) }
    const arm = (q: Pixels, at: Pt[], t: number) => {
      limb(q, at, 7, lit(moss, t), 4.4); limb(q, at.map(([x, y]): Pt => [x - 0.6, y - 1]), 5.4, lit(skin, t), 3); const [, b, c] = at, m: Pt = [b[0] + (c[0] - b[0]) * 0.3, b[1] + (c[1] - b[1]) * 0.3], k: Pt = [b[0] + (c[0] - b[0]) * 0.78, b[1] + (c[1] - b[1]) * 0.78]
      bar(q, m, k, 6, x => ((Math.floor(x) + 90) % 3 < 1 ? lit(rot, t) : lit(rag, t)), 5); q.ellipse(c[0], c[1], 3, 2.6, lit(pale, t)); for (const v of [-1, 1]) q.rect(c[0] - 2, c[1] + v, 4, 1, lit(moss, t))
    }
    const leg = (q: Pixels, x: number, y: number, x1: number, lift: number, t: number, dir: number) => { const f = foot - lift; limb(q, [[x, y], [(x + x1) / 2 + dir * 2, (y + f) / 2], [x1, f - 3]], 6.4, lit(skin, t), 4.6); q.rect(x1 - 2.5, f - 9, 5, 5, (_, v) => ((v | 0) % 2 ? lit(rot, t) : lit(rag, t))); q.rect(x1 - 3 + dir, f - 3, 8, 3, lit(skin, t)); for (const u of [0, 3]) q.rect(x1 - 2 + dir + u, f - 2, 1, 2, lit(moss, t)) }
    const kilt: Fill = (x, y) => ((x + (y > 44 ? s : 0) + 90) % 6 < 1 ? mud : (Math.floor(x) + (y > 44 ? s : 0) + 90) % 6 < 2 ? lit(sack, 1.15) : sack)
    if (side) {
      const y = 28 + d, lx = 39 + (step === 1 ? 2 : step === 3 ? -2 : 0)
      before(p, q => leg(q, 25, 46, 26 - s * 5, s < 0 ? 2 : 0, 0.72, 1)); before(p, q => staff(q, 51, s > 0 ? 2 : 0, 1, s)); before(p, q => arm(q, [[34, y], [44, y + 7], [51, y - 1 - (s > 0 ? 2 : 0)]], 0.8)); before(p, q => arm(q, [[32, y + 9], [42, y + 17], [51, y + 12 - (s > 0 ? 2 : 0)]], 0.8))
      before(p, q => leg(q, 24, 46, 24 + s * 5, s > 0 ? 2 : 0, 1, 1)); before(p, q => q.poly([[16, y + 14], [33, y + 14], [34, 51], [29, 55], [24, 52], [18, 55], [14, 51 - d]], kilt))
      // The bend of his back, and a strap over it.
      before(p, q => { q.poly([[15, y + 17], [12, y + 6], [14, y - 5], [22, y - 12], [33, y - 12], [40, y - 5], [39, y + 5], [34, y + 16]], (a, b) => (b < y - 7 ? pale : a < 16 ? moss : b > y + 8 ? moss : skin)); q.poly([[13, y + 3], [15, y - 6], [23, y - 13], [29, y - 12], [22, y - 2], [18, y + 12], [14, y + 16]], kilt); q.poly([[30, y - 1], [39, y + 2], [37, y + 11], [31, y + 13]], mud) })
      const hx = 47, hy = y - 8 + d
      before(p, q => { limb(q, [[34, y - 5], [42, hy + 3]], 9, moss, 8) }); before(p, q => {
        q.poly([[hx - 8, hy + 2], [hx - 7, hy - 6], [hx - 1, hy - 10], [hx + 7, hy - 8], [hx + 12, hy - 2], [hx + 14, hy + 3], [hx + 12, hy + 7], [hx + 4, hy + 9], [hx - 4, hy + 7]], (_, b) => (b < hy - 4 ? pale : b > hy + 5 ? moss : skin)); q.ellipse(hx + 4, hy, 3.6, 3, moss); q.ellipse(hx + 4, hy, 2.5, 2.2, hex('#f6ecc4')); q.rect(hx + 4, hy - 1, 2, 2, rot); q.rect(hx, hy - 3, 8, 1, mud); q.line(hx + 3, hy + 6, hx + 13, hy + 5, mud); q.rect(hx + 2, hy + 7, 1, 1, mud); q.rect(hx + 12, hy + 1, 1, 1, mud); q.line(hx - 3, hy + 3, hx, hy + 6, moss); q.line(hx - 5, hy, hx - 4, hy + 4, moss)
      })
      if (step === 2) { p.rect(hx + 13, hy + 6, 4, 1, hex('#c4484c')); p.set(hx + 17, hy + 5, hex('#c4484c')); p.set(hx + 17, hy + 7, hex('#c4484c')) }
      const up = s < 0 ? 2 : 0
      before(p, q => staff(q, lx, up, 1, -s)); before(p, q => arm(q, [[24, y + 8], [26, y + 20], [lx, y + 15 - up]], 1)); before(p, q => { arm(q, [[23, y - 3], [30, y + 9], [lx, y + 2 - up]], 1); q.ellipse(22, y - 4, 5.5, 5, ball(pale, 22, y - 4, 6, 5)) }); return
    }
    const cx = 35, y = 28 + d, e = back ? -1 : 1, lift = (u: number) => (u * s > 0 ? 2 : 0)
    const limbs = (u: number) => { const l = lift(u * e), t = u * e > 0 ? 0.88 : 1; before(p, q => staff(q, cx + u * (back ? 20 : 17), l, e)); before(p, q => arm(q, [[cx + u * 11, y + 7], [cx + u * 23, y + 19], [cx + u * (back ? 20 : 17), y + 17 - l]], t)); before(p, q => arm(q, [[cx + u * 12, y - 3], [cx + u * 25, y + 6], [cx + u * (back ? 20 : 17), y + 4 - l]], t)) }
    if (back) for (const u of [-1, 1]) limbs(u)
    before(p, q => { leg(q, cx - 5, 46, cx - 6, lift(-1), back ? 0.85 : 1, 0); leg(q, cx + 5, 46, cx + 6, lift(1), back ? 1 : 0.85, 0) })
    if (back) before(p, q => q.ellipse(cx, y - 10, 8, 7, ball(pale, cx, y - 10, 8, 7)))
    before(p, q => q.poly([[cx - 9, y + 13], [cx + 9, y + 13], [cx + 11, 51], [cx + 6, 55], [cx + 1, 52], [cx - 5, 55], [cx - 11, 51]], kilt))
    before(p, q => { q.poly([[cx - 10, y + 17], [cx - 15, y + 2], [cx - 13, y - 8], [cx - 6, y - 13], [cx + 6, y - 13], [cx + 13, y - 8], [cx + 15, y + 2], [cx + 10, y + 17]], back ? kilt : (_, b) => (b < y - 8 ? pale : b > y + 8 ? moss : skin)); if (back) { for (let i = 0; i < 5; i++) q.rect(cx - 1, y - 9 + i * 5, 2, 3, lit(sack, 1.3)) } else { q.poly([[cx - 8, y + 3], [cx + 8, y + 3], [cx + 9, y + 15], [cx - 9, y + 15]], mud); for (const u of [-5, 0, 5]) q.rect(cx + u - 1, y + 9, 3, 3, sack) } })
    for (const u of [-1, 1]) before(p, q => { q.ellipse(cx + u * 13, y - 4, 5.4, 5, ball(u > 0 ? skin : pale, cx + u * 13, y - 4, 6, 5)) })
    if (back) return
    before(p, q => q.poly([[cx - 13, y - 8], [cx - 8, y - 11], [cx - 3, y + 6], [cx - 8, y + 6]], sack)); for (const u of [-1, 1]) limbs(u)
    const hy = y - 4 + d
    before(p, q => {
      q.poly([[cx - 10, hy], [cx - 9, hy - 7], [cx - 4, hy - 11], [cx + 4, hy - 11], [cx + 9, hy - 7], [cx + 10, hy], [cx + 8, hy + 7], [cx + 3, hy + 10], [cx - 3, hy + 10], [cx - 8, hy + 7]], (a, b) => (b < hy - 5 ? pale : a > cx + 6 || b > hy + 6 ? moss : skin))
      for (const u of [-1, 1]) { const x = cx + u * 5; q.ellipse(x, hy, 3.8, 3.4, moss); q.ellipse(x, hy, 2.8, 2.4, hex('#f6ecc4')); q.rect(x - 1, hy - 1, 2, 2, rot); q.set(x - 1, hy - 1, hex('#c07a3a')); q.rect(u < 0 ? cx - 9 : cx + 1, hy - 3, 8, 2, moss); q.line(cx + u * 9 - 0.5, hy - 2, cx + u * 2 - 0.5, hy - 1, mud) }
      q.rect(cx - 2, hy + 4, 1, 1, mud); q.rect(cx + 1, hy + 4, 1, 1, mud); q.rect(cx - 5, hy + 7, 10, 1, mud); q.rect(cx - 6, hy + 8, 1, 1, mud); q.rect(cx + 5, hy + 8, 1, 1, mud); q.rect(cx - 3, hy - 7, 6, 1, skin)
    })
    if (step === 2) { p.rect(cx, hy + 8, 1, 4, hex('#c4484c')); p.set(cx - 1, hy + 12, hex('#c4484c')); p.set(cx + 1, hy + 12, hex('#c4484c')) }
  } },
} satisfies Record<string, Beast>
