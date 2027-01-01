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
  out.push(at[at.length - 1])
  return out
}
/** A rope, horn or tail along a curve, from one thickness to another; `f` may band it along its length. */
const rope = (p: Pixels, at: Pt[], wide: number, end: number, f: RGB | ((t: number, i: number) => RGB)) => { const c = curve(at); c.forEach(([x, y], i) => { const t = i / (c.length - 1), r = Math.max(0.6, (wide + (end - wide) * t) / 2); p.ellipse(x, y, r, r, typeof f === 'function' ? f(t, i) : f) }) }
/** Points given for the right half, put on either side of a middle. */
const on = (cx: number, u: number, at: Pt[]): Pt[] => at.map(([x, y]) => [cx + u * x, y])
/** A wing of quills: each from somewhere along the arm to its own tip, the first from the wrist and the last from the shoulder, a darker spine between each and the next. */
const quills = (q: Pixels, arm: Pt[], tips: Pt[], wide: number, f: (t: number, i: number) => RGB, far = 1, m = tips.length * 2 - 1) => {
  const a = curve(arm).reverse(), c = curve(tips, 8)
  for (let i = 0; i < m; i++) {
    const g = i / (m - 1), [x0, y0] = a[Math.round(g * (a.length - 1))], [x1, y1] = c[Math.round(g * (c.length - 1))], k = (i % 2 ? 0.88 : 1) * far, x2 = x0 + (x1 - x0) * k, y2 = y0 + (y1 - y0) * k, l = Math.hypot(x2 - x0, y2 - y0) || 1, nx = -(y2 - y0) / l, ny = (x2 - x0) / l
    for (let j = 0; j <= l; j += 0.5) { const t = j / l, r = (wide / 2) * (t < 0.72 ? 0.75 + t * 0.35 : Math.max(0.12, (1 - t) / 0.28)); for (let v = -r; v <= r; v += 0.5) q.set(x0 + ((x2 - x0) * j) / l + nx * v, y0 + ((y2 - y0) * j) / l + ny * v, v > r - 0.9 ? lit(f(t, i), 0.58) : f(t, i)) }
  }
}
/** A bat's wing: skin hung between long fingers that spread from the wrist. */
const bat = (q: Pixels, root: Pt, wrist: Pt, tips: Pt[], heel: Pt, skin: RGB, rib: RGB) => {
  const rim: Pt[] = [root, wrist]; const all = [...tips, heel]
  all.forEach((e, i) => { rim.push(e); const n = all[i + 1]; if (n) rim.push([((e[0] + n[0]) / 2) * 0.8 + wrist[0] * 0.2, ((e[1] + n[1]) / 2) * 0.8 + wrist[1] * 0.2]) })
  q.poly(rim, (x, y) => { const a = Math.atan2(y - wrist[1], Math.abs(x - wrist[0])), k = Math.floor(a * 9); return k % 2 ? skin : lit(skin, 0.78) })
  for (const e of tips) { const c = curve([wrist, [(wrist[0] + e[0]) / 2 + (e[0] - wrist[0]) * 0.03, (wrist[1] + e[1]) / 2], e]); c.forEach(([x, y], i) => q.rect(x, y, i < c.length * 0.5 ? 2 : 1, 1, rib)) }
  bar(q, root, wrist, 4, rib, 3); q.ellipse(wrist[0], wrist[1], 2.2, 2.2, lit(rib, 1.15)); q.poly([[wrist[0] - 1.5, wrist[1]], [wrist[0] + 1.5, wrist[1]], [wrist[0], wrist[1] - 5]], lit(rib, 1.35))
}
/** A chain from one place to another, hanging as much as it is told. */
const chain = (q: Pixels, a: Pt, b: Pt, sag: number) => { const n = Math.ceil(Math.hypot(b[0] - a[0], b[1] - a[1] + sag) / 1.5); for (let i = 0; i <= n; i++) { const t = i / n, x = a[0] + (b[0] - a[0]) * t, y = a[1] + (b[1] - a[1]) * t + Math.sin(t * Math.PI) * sag; if (i % 2) q.rect(x, y, 1, 1, hex('#5e5660')); else q.rect(x - 0.5, y, 2, 2, hex('#c4bcc0')) } }

/** Dissension. */
export const DISSENSION = {
  /** The demon of the Cult in the middle of his own fire: red and roaring, four horns and a crown of flame, a skull on his chest in a tangle of chains, a ragged black kilt, and a carved sickle that draws an arc of fire from one side of him to the other. */
  rakdosTheDefiler: { w: 108, h: 92, body: 42, glow: 0.18, paint(p, view, step) {
    const s = legs(step), d = sink(step), foot = 90, cx = 54, back = view === 'back', side = view === 'side', w = [0, 1.5, 0, -1.5][step % 4]
    const red = hex('#b2402a'), hi = hex('#e27a48'), lo = hex('#74201e'), skin = hex('#5c2a26'), rib = hex('#8a4636'), horn = hex('#c9694a'), black = hex('#2a2024'), iron = hex('#b9b2b8'), gilt = hex('#d98f3a')
    const flesh = (x: number, y: number, rx: number, ry: number, t = 1) => { const a = lit(hi, t), b = lit(red, t), c = lit(lo, t); return (u: number, v: number): RGB => { const k = ((u - x) / rx) * 0.5 + ((v - y) / ry) * 0.8; return k < -0.4 ? a : k > 0.45 ? c : b } }
    const leg = (q: Pixels, x: number, x1: number, lift: number, t: number, toe: number) => {
      const f = foot - lift, kx = (x + x1) / 2 + toe * 3, ky = 70 + d
            limb(q, [[x, 60 + d], [kx, ky], [x1, f - 5]], 13, (u, v) => v < 76 + d ? flesh(x, 68, 9, 9, t)(u, v) : lit((Math.round(u * 2 + v) + 90) % 5 < 2 ? hex('#6e3a2a') : hex('#8f4e34'), t), 8); q.rect(x1 - 5 + toe, f - 4, 11, 4, lit(hex('#6e3a2a'), t)); for (const u of [-4, 0, 4]) q.rect(x1 + u + toe, f - 2, 2, 2, lit(hex('#e8d9b8'), t))
    }
    const kilt = (q: Pixels, l: number, r: number, y: number, long: number) => { const at: Pt[] = [[l, y], [r, y]]; const n = 6; for (let i = 0; i <= n; i++) { const x = r + 4 - ((r - l + 8) * i) / n, k = [0.75, 1.02, 0.84, 1.12, 0.8, 1, 0.7][i]; at.push([x + w * 0.7, y + long * k]); if (i < n) at.push([x - (r - l + 8) / n / 2 + w * 0.5, y + long * k - 7]) } q.poly(at, (x, v) => ((Math.round(x + v * 0.2) + 90) % 6 < 2 ? hex('#4a3a3c') : black)) }
    const skull = (q: Pixels, x: number, y: number) => { q.poly([[x - 9, y - 4], [x - 3, y - 1], [x + 3, y - 1], [x + 9, y - 4], [x + 5, y + 2], [x - 5, y + 2]], lit(iron, 0.7)); q.rect(x - 3, y - 3, 7, 5, iron); q.rect(x - 2, y + 2, 5, 2, iron); q.rect(x - 2, y - 1, 2, 2, INK); q.rect(x + 1, y - 1, 2, 2, INK); q.rect(x, y + 2, 1, 2, INK) }
    const blade = (q: Pixels, at: Pt[]) => { const c = curve(at), n = c.length - 1; c.forEach(([x, y], i) => { const t = i / n, r = t < 0.34 ? 1.5 : t < 0.5 ? 1.5 + (t - 0.34) * 14 : Math.max(0.7, 3.8 * (1 - (t - 0.5) * 1.7)); q.ellipse(x, y, r, r, t < 0.34 ? (i % 4 < 2 ? hex('#8a5424') : gilt) : gilt) }); c.forEach(([x, y], i) => { const t = i / n; if (t > 0.42 && t < 0.9 && i % 5 < 2) q.rect(x - 0.5, y - 0.5, 2, 1, hex('#7c3a1a')) }) }
    const ring = (_t: number, i: number): RGB => (i % 7 < 2 ? lit(horn, 0.66) : i % 7 === 4 ? lit(horn, 1.2) : horn)
    const blaze = (q: Pixels, x: number, y: number, k: number) => { for (const [f, r, h] of [[hex('#e2501e'), 9, 15], [hex('#ff8a2c'), 6.5, 11], [hex('#ffd84a'), 4, 7]] as [RGB, number, number][]) q.poly([[x - r, y], [x - r * 0.9 + w * 0.5, y - h * 0.55 * k], [x - r * 0.45, y - h * 0.4], [x - r * 0.1 + w, y - h * k], [x + r * 0.35, y - h * 0.5], [x + r * 0.8 + w * 0.6, y - h * 0.75 * k], [x + r, y]], f) }
    const mantle = (q: Pixels, x: number, y: number, e: number) => { for (let i = 0; i < 6; i++) { const u = i - 1.5; q.poly([[x - e * (u * 2.5 - 2), y - 4 + i], [x - e * (u * 2.5 + 2), y - 3 + i * 1.5], [x - e * (u * 3.4 + 4), y + 7 + i * 1.6 + (i % 2) * 3]], i % 2 ? hex('#4c3430') : black) } q.ellipse(x, y - 2, 7, 4, hex('#4c3430')); for (let i = 0; i < 4; i++) q.poly([[x - e * (i * 3 - 5), y - 4], [x - e * (i * 3 - 3), y - 3], [x - e * (i * 3 + 1), y - 9 + i]], hex('#d8c4a0')) }
    if (side) {
      const x = 50, hx = 64, hy = 27 + d
      before(p, q => bat(q, [x - 2, 40 + d], [x + 2, 8 + w], [[x - 18, 6 + w * 2], [x - 26, 22 + w * 2], [x - 22, 40 + w]], [x - 8, 52], lit(skin, 0.8), lit(rib, 0.8)))
      before(p, q => leg(q, x + 2, x + 4 + s * 9, s > 0 ? 2 : 0, 0.66, 2))
      before(p, q => { limb(q, [[x + 9, 44 + d], [x + 18, 52 + d], [x + 26, 46 + d - s]], 8, flesh(x + 18, 50, 9, 7, 0.7), 7); q.ellipse(x + 27, 45 + d - s, 4, 4, flesh(x + 27, 45 - s, 4, 4, 0.8)) })
      before(p, q => { q.poly([[x - 9, 38 + d], [x + 4, 33 + d], [x + 14, 40 + d], [x + 14, 50 + d], [x + 8, 62 + d], [x - 6, 62 + d], [x - 10, 50 + d]], flesh(x + 1, 47 + d, 13, 14)); q.line(x + 5, 52 + d, x + 13, 50 + d, lo); q.line(x + 6, 57 + d, x + 10, 56 + d, lo) })
      before(p, q => kilt(q, x - 8, x + 9, 60 + d, 20)); before(p, q => leg(q, x - 1, x - 3 - s * 9, s < 0 ? 2 : 0, 1, 2)); before(p, q => kilt(q, x - 9, x + 3, 59 + d, 13))
      before(p, q => { q.poly([[x + 10, 43 + d], [x + 16, 41 + d], [x + 17, 47 + d], [x + 12, 49 + d]], iron); q.rect(x + 14, 44 + d, 2, 2, INK); chain(q, [x + 11, 49 + d], [x - 4, 60 + d], 3); chain(q, [x + 10, 50 + d], [x + 8 + w, 74 + d], 0); chain(q, [x + 2, 60 + d], [x + 1 + w, 71 + d], 0) })
      before(p, q => bat(q, [x - 6, 42 + d], [x - 15, 9 + w], [[x - 38, 15 + w * 2], [x - 46, 38 + w * 2], [x - 34, 58 + w]], [x - 12, 60], skin, rib))
      before(p, q => blaze(q, hx - 3, hy - 8, 1 + (step % 2) * 0.15))
      before(p, q => rope(q, [[hx + 3, hy - 8], [hx + 6, hy - 14], [hx + 1, hy - 20], [hx - 6, hy - 21]], 5, 1.2, (t, i) => lit(ring(t, i), 0.75)))
      before(p, q => {
        q.poly([[hx - 9, hy - 5], [hx - 4, hy - 11], [hx + 5, hy - 11], [hx + 11, hy - 6], [hx + 14, hy - 2], [hx + 12, hy + 1], [hx + 4, hy + 3], [hx + 12, hy + 9 + d], [hx + 9, hy + 13 + d], [hx - 2, hy + 11], [hx - 9, hy + 6]], flesh(hx, hy, 13, 13))
        q.poly([[hx + 2, hy], [hx + 12, hy], [hx + 11, hy + 9 + d], [hx + 5, hy + 8]], hex('#4a0f14')); q.rect(hx + 5, hy + 7, 5, 2, hex('#d9584a')); for (const u of [4, 7, 10]) q.poly([[hx + u - 1, hy], [hx + u + 2, hy], [hx + u + 0.5, hy + 4]], WHITE); q.rect(hx + 8, hy + 6 + d, 1, 3, WHITE); q.rect(hx + 11, hy + 6 + d, 1, 3, WHITE)
        q.rect(hx + 5, hy - 5, 4, 2, hex('#ffe45a')); q.line(hx + 3, hy - 8, hx + 10, hy - 5, lo); q.rect(hx + 12, hy - 3, 1, 1, lo)
      })
      before(p, q => rope(q, [[hx - 1, hy - 7], [hx - 8, hy - 9], [hx - 15, hy - 13], [hx - 15, hy - 20]], 6.5, 1.4, ring)); before(p, q => rope(q, [[hx - 3, hy - 3], [hx - 10, hy], [hx - 9, hy + 9], [hx - 1, hy + 11], [hx + 4, hy + 15]], 6, 1.4, ring))
      before(p, q => mantle(q, x + 1, 41 + d, 1))
      const h: Pt = [x + 16 + s * 2, 60 + d]
      before(p, q => blade(q, [[h[0] - 7, h[1] - 7], h, [h[0] + 8, h[1] + 8], [h[0] + 21, h[1] + 6], [h[0] + 27, h[1] - 8]])); before(p, q => { limb(q, [[x + 2, 43 + d], [x + 2 + s, 54 + d], h], 10, flesh(x + 4, 50 + d, 9, 10), 7); q.ellipse(h[0], h[1], 4, 4, flesh(h[0], h[1], 4, 4)); bar(q, [x + 6 + s, 54 + d], [x + 11 + s, 57 + d], 8, black) }); return
    }
    const e = back ? -1 : 1, X = (u: number) => cx + e * u, hx = cx + e, hy = 28 + d
    const wings = () => { for (const u of [-1, 1]) before(p, q => bat(q, [cx + u * 9, 42 + d], [cx + u * 27, 9 + w * 0.8], [[cx + u * 46, 20 + w * 1.6], [cx + u * (51 - Math.abs(w) * 0.5), 42 + w * 1.6], [cx + u * 42, 60 + w]], [cx + u * 14, 62], u > 0 ? lit(skin, 0.9) : skin, rib)) }
    const arms = () => {
      // The fist, and the hand with the sickle.
      before(p, q => { limb(q, [[X(16), 43 + d], [X(26), 53 + d], [X(24), 63 + d + s]], 11, flesh(X(20), 52 + d, 11, 12, 0.9), 8); q.ellipse(X(24), 65 + d + s, 4.6, 4.4, flesh(X(24), 65 + d + s, 5, 5, 0.9)); bar(q, [X(26), 54 + d], [X(25), 60 + d + s], 10, black) })
      const h: Pt = [X(-25), 65 + d - s]
      before(p, q => blade(q, [[h[0] + e * 6, h[1] - 9], h, [h[0] - e * 6, h[1] + 9], [h[0] - e * 17, h[1] + 9], [h[0] - e * 25, h[1] - 6]]))
      before(p, q => { limb(q, [[X(-16), 43 + d], [X(-26), 53 + d], h], 11, flesh(X(-20), 52 + d, 11, 12), 8); q.ellipse(h[0], h[1], 4.6, 4.4, flesh(h[0], h[1], 5, 5)); bar(q, [X(-26), 54 + d], [X(-25), 60 + d - s], 10, black); for (let i = 0; i < 3; i++) if (!back) q.rect(h[0] - 3, h[1] - 2 + i * 2, 5, 1, lo) })
    }
    const ribs = (q: Pixels) => q.poly([[cx - 18, 39 + d], [cx - 8, 35 + d], [cx + 8, 35 + d], [cx + 18, 39 + d], [cx + 15, 51 + d], [cx + 10, 63 + d], [cx - 10, 63 + d], [cx - 15, 51 + d]], flesh(cx, 48 + d, 18, 15))
    const shins = () => { for (const u of [-1, 1]) before(p, q => leg(q, cx + u * 8, cx + u * 17, u * s > 0 ? 3 : 0, u * e > 0 ? 0.88 : 1, u * 1.5)) }
    const horns = () => { for (const u of [-1, 1]) { before(p, q => rope(q, [[hx + u * 6, hy - 7], [hx + u * 13, hy - 9], [hx + u * 20, hy - 14], [hx + u * 18, hy - 22]], 6.5, 1.4, ring)); before(p, q => rope(q, [[hx + u * 7, hy - 4], [hx + u * 14, hy - 2], [hx + u * 14, hy + 8], [hx + u * 9, hy + 11], [hx + u * 15, hy + 16]], 6, 1.4, ring)) } }
    if (back) {
      shins(); before(p, q => ribs(q)); before(p, q => kilt(q, cx - 12, cx + 12, 59 + d, 23)); before(p, q => { chain(q, [cx - 12, 59 + d], [cx + 12, 59 + d], 4); chain(q, [cx - 14, 46 + d], [cx + 11, 58 + d], 3); chain(q, [cx + 6, 62 + d], [cx + 7 + w, 75 + d], 0) })
      arms(); wings(); before(p, q => mantle(q, X(-15), 42 + d, e)); before(p, q => blaze(q, hx, hy - 8, 1 + (step % 2) * 0.15)); horns(); before(p, q => { q.ellipse(hx, hy, 9.5, 11, flesh(hx, hy, 10, 12)); for (const v of [-6, 0, 6]) { q.poly([[hx - 3, hy + v - 2], [hx + 3, hy + v - 2], [hx, hy + v + 4]], lo); q.rect(hx - 1, hy + v - 2, 2, 3, hex('#d8c4a0')) } }); return
    }
    wings(); shins(); before(p, q => { ribs(q); q.rect(cx - 0.5, 50 + d, 1, 11, lo); for (const v of [54, 58]) { q.rect(cx - 6, v + d, 4, 1, lo); q.rect(cx + 3, v + d, 4, 1, lo) } })
    before(p, q => kilt(q, cx - 12, cx + 12, 61 + d, 22)); before(p, q => { chain(q, [cx - 5, 50 + d], [cx - 13, 62 + d], 2); chain(q, [cx + 5, 50 + d], [cx + 13, 62 + d], 2); chain(q, [cx - 11, 62 + d], [cx - 12 + w, 77 + d], 0); chain(q, [cx + 11, 62 + d], [cx + 13 + w, 79 + d], 0); chain(q, [cx + 4, 64 + d], [cx + 4 + w, 80 + d], 0); chain(q, [cx - 4, 64 + d], [cx - 5 + w, 75 + d], 0) })
    before(p, q => skull(q, cx, 62 + d)); before(p, q => skull(q, cx, 50 + d)); arms(); before(p, q => mantle(q, X(-16), 42 + d, e)); before(p, q => blaze(q, hx, hy - 8, 1 + (step % 2) * 0.15)); horns()
    before(p, q => {
      const g = d
      q.poly([[hx - 9, hy - 6], [hx - 5, hy - 11], [hx + 5, hy - 11], [hx + 9, hy - 6], [hx + 8, hy + 5], [hx + 5, hy + 13 + g], [hx - 5, hy + 13 + g], [hx - 8, hy + 5]], flesh(hx, hy + 1, 11, 14))
      q.poly([[hx - 6, hy + 1], [hx + 6, hy + 1], [hx + 5, hy + 10 + g], [hx - 5, hy + 10 + g]], hex('#4a0f14')); q.rect(hx - 3, hy + 7 + g, 6, 3, hex('#d9584a')); for (const u of [-5, -2, 1, 4]) q.poly([[hx + u - 1, hy + 1], [hx + u + 2, hy + 1], [hx + u + 0.5, hy + (Math.abs(u + 0.5) > 3 ? 6 : 4)]], WHITE); for (const u of [-5, 4]) q.rect(hx + u, hy + 7 + g, 1, 3, WHITE)
      for (const u of [-1, 1]) { const l = u < 0 ? hx - 6 : hx + 2; q.rect(l, hy - 4, 4, 2, hex('#ffe45a')); q.line(hx + u * 7, hy - 8, hx + u * 1.5, hy - 4.5, lo, 1) } q.rect(hx - 1, hy - 2, 1, 1, lo); q.rect(hx + 1, hy - 2, 1, 1, lo)
    })
  }, spark(p, view, step) {
    // The arc the sickle drew, which ends in a great splash of flame.
    const d = sink(step), e = view === 'back' ? -1 : 1, X = (u: number) => 54 + e * u, side = view === 'side'
    const c = side ? curve([[93, 52 + d], [88, 42], [76, 39 + d], [60, 44 + d], [40, 52], [22, 62], [5, 68]], 18) : curve([[X(-50), 58 + d], [X(-43), 47], [X(-26), 41 + d], [X(-6), 42 + d], [X(14), 44 + d], [X(34), 52], [X(50), 65]], 18), n = c.length - 1
    for (const [f, k, j] of [[hex('#e2501e'), 1, 0], [hex('#ff9a34'), 0.72, 1], [hex('#ffe27a'), 0.45, 2], [hex('#fffbe0'), 0.2, 3]] as [RGB, number, number][]) c.forEach(([x, y], i) => {
      const hide = view === 'back' ? Math.min(1, Math.max(0, (Math.abs(x - 54) - 27) / 9)) : 1
      if (!hide) return
      const t = i / n, wide = (t < 0.12 ? t * 14 : t < 0.55 ? 1.8 : 1.8 + (t - 0.55) * 19) * k * hide * Math.sqrt(Math.min(1, (1 - t) * 7)), lick = t > 0.5 ? Math.max(0, Math.sin(i * 0.85 + step * 1.57)) * (t - 0.4) * 21 * k * hide * Math.min(1, (1 - t) * 9) : Math.max(0, Math.sin(i * 0.7 - step * 1.57)) * 1.6 * k
      if (wide + lick < 0.5 || (t > 0.96 && j > 1)) return
      for (let v = -wide - lick; v <= wide; v += 1) if (x + 0 > 1 && x < 105 && y + v < 90) p.rect(x, y + v, 2, 1, f)
    })
  } },

  /** The judge who never leaves his seat: a masked face deep in a stone-blue cowl, a round buttoned throne at his back, a mace held up, a lamp burning gold beneath his knees, and the whole court, two old lawmages with staffs included, adrift on a slab hung with bronze cups. */
  grandArbiterAugustin: { w: 104, h: 92, body: 52, flies: true, glow: 0.12, paint(p, view, step) {
    const d = sink(step), back = view === 'back', side = view === 'side', e = back ? -1 : 1, w = [0, 1, 0, -1][step % 4]
    const robe = hex('#5f8fa3'), pale = hex('#9cc3c6'), deep = hex('#2f5570'), night = hex('#1d3350'), lamp = hex('#ffd75a'), bronze = hex('#a8713a'), stone = hex('#4f78a8'), mask = hex('#c3ccc4'), cx = 52, top = 72
    // Cloth, and how the lamp's gold falls on it.
    const cloth = (lx: number, ly: number, reach: number, every = 6): Fill => (x, y) => { const g = Math.max(0, 1 - Math.hypot(x - lx, (y - ly) * 0.8) / reach), k = (Math.round(x + (x - cx) * (y - 50) * -0.006) + 120) % every, c = k < 1 ? night : k < 2 ? deep : k === every - 2 ? pale : robe; return g > 0 ? mix(c, hex('#e8c94a'), Math.floor(g * 4) / 4 * 0.85) : c }
    const cup = (x: number, y: number) => before(p, q => { q.ellipse(x, y, 5, 2, lit(bronze, 1.3)); q.poly([[x - 5, y], [x + 5, y], [x + 3, y + 6], [x + 1, y + 8], [x - 1, y + 8], [x - 3, y + 6]], slab(bronze, x - 5, 10)); q.rect(x - 1, y + 7, 2, 4, lit(bronze, 0.75)); q.rect(x - 3, y + 1, 1, 4, hex('#f0c27a')) })
    const platform = (l: number, r: number) => before(p, q => { q.poly([[l + 6, top - 5], [r - 6, top - 5], [r, top + 2], [l, top + 2]], (x, y) => (Math.abs(x - cx) < 16 && y > top - 3 ? hex('#c9b45a') : hex('#7ea6c4'))); q.rect(l, top + 2, r - l, 2, hex('#c8dcdc')); q.rect(l, top + 4, r - l, 3, stone); for (let x = l + 2; x < r - 1; x += 6) q.rect(x, top + 5, 3, 1, night); q.rect(l + 3, top + 7, r - l - 6, 2, deep) })
    // One of the two old men, whose part is to stand there and nod.
    const elder = (x: number, k: number, dir: number, beard: RGB, t: number) => {
      const n = k ? d : 1 - d, y = 40 + n, f = (c: RGB) => lit(c, t), hold = x + dir * 7
      before(p, q => { q.poly([[x - 5, y + 8], [x + 5, y + 8], [x + 8, top], [x - 8, top]], (a, b) => f(((Math.round(a) + 120) % 5 < 1 ? deep : b > top - 3 ? pale : robe) as RGB)) })
      before(p, q => { q.poly([[x - 6, y + 9], [x - 5, y - 2], [x - 1, y - 6], [x + 3, y - 5], [x + 6, y], [x + 7, y + 9]], f(robe)); q.line(x - 4, y - 1, x - 1, y - 5, f(pale)) })
      if (!back) before(p, q => { const a = x + (side ? 3 : dir); q.rect(a - 3, y, 6, 6, hex('#3a3340')); q.rect(a - 3, y + 1, 6, 4, f(hex('#c9a98c'))); q.rect(a - 3, y + 1, 6, 1, beard); q.rect(a - 2, y + 2, 1, 1, INK); q.rect(a + 1, y + 2, 1, 1, INK); q.poly([[a - 3, y + 4], [a + 3, y + 4], [a + 2, y + 12], [a, y + 15], [a - 2, y + 11]], beard) })
      before(p, q => { const g = k ? 0 : d; q.rect(hold, y - 1 - g, 1, top - y - 1, f(hex('#8a7a5a'))); q.ellipse(hold + 0.5, y - 3 - g, 2, 2.5, f(hex('#c9a95a'))); q.rect(hold - 1, y + 6 - g, 3, 1, f(hex('#c9a95a'))) }); before(p, q => { q.poly([[x, y + 9], [hold + 1, y + 10], [hold + 1, y + 14], [x - 1, y + 17]], f(robe)); q.rect(hold - 1, y + 11, 3, 2, f(hex('#c9a98c'))) })
    }
    const button = (q: Pixels, x: number, y: number) => { q.rect(x - 1, y - 1, 2, 2, pale); q.rect(x, y, 1, 1, night) }
    const lantern = (x: number, y: number) => { before(p, q => { q.poly([[x - 10, y - 5], [x + 10, y - 5], [x + 7, y], [x + 4, y + 2], [x - 4, y + 2], [x - 7, y]], (a, b) => (b < y - 4 ? pale : (Math.round(a) + 120) % 4 < 1 ? bronze : hex('#3c4a58'))) }); before(p, q => { q.poly([[x - 5 + w, y + 2], [x + 5 + w, y + 2], [x + 5 + w, y + 6], [x + 2 + w, y + 10], [x - 2 + w, y + 10], [x - 5 + w, y + 6]], lamp); q.rect(x - 2 + w, y + 3, 4, 4, WHITE); q.rect(x - 5 + w, y + 2, 1, 5, bronze); q.rect(x + 4 + w, y + 2, 1, 5, bronze); q.rect(x - 1 + w, y + 10, 2, 4, bronze); q.rect(x - 2 + w, y + 10, 4, 1, lit(bronze, 1.3)) }) }
    const mace = (x: number, y: number, dx: number, dy: number) => before(p, q => { q.line(x - dx * 0.35, y - dy * 0.35, x + dx, y + dy, hex('#c8c0a0'), 2); q.line(x - dx * 0.35, y - dy * 0.35 + 1, x + dx, y + dy + 1, hex('#6d6a68'), 1); q.ellipse(x + dx, y + dy, 4, 4, ball(hex('#d9d2b4'), x + dx, y + dy, 4, 4)); q.rect(x + dx - 2, y + dy - 2, 2, 1, WHITE) })
    if (side) {
      const hx = 55, hy = 23 + d
      elder(17, 0, 1, hex('#e6e2d2'), 1); platform(4, 94)
      // The throne from its edge: a great curved shell, buttoned within.
      before(p, q => { q.poly(curve([[40, 54], [33, 52], [29, 42], [28, 28], [32, 15], [40, 8], [46, 9], [47, 15], [44, 26], [43, 40], [46, 54]]), (x, y) => ((Math.round(x + y * 0.7) + 90) % 9 < 1 ? night : x < 35 ? deep : stone)); for (const [x, y] of curve([[29, 42], [28, 28], [32, 15], [40, 8], [46, 9]])) q.rect(x, y, 2, 2, pale); for (const y of [20, 29, 38]) button(q, 40, y) })
      before(p, q => q.poly([[34, 50], [66, 50], [72, top], [28, top]], cloth(74, 62, 30)))
      before(p, q => q.poly([[40, 46], [43, 33 + d], [51, 27 + d], [60, 30 + d], [63, 38 + d], [73, 43], [75, 49], [72, 56], [44, 56]], cloth(76, 62, 20, 7)))
      lantern(72, 57)
      before(p, q => { limb(q, [[56, 36 + d], [63, 43 + d], [71, 42]], 6, lit(robe, 0.8), 4); q.ellipse(73, 42, 2.5, 2, pale) })
      before(p, q => { q.poly([[hx - 9, hy + 12], [hx - 9, hy], [hx - 5, hy - 7], [hx + 2, hy - 9], [hx + 8, hy - 5], [hx + 8, hy - 1], [hx + 5, hy + 3], [hx + 7, hy + 11], [hx + 2, hy + 16], [hx - 6, hy + 15]], (x, y) => (x + y * 0.4 < hx + hy * 0.4 - 5 ? pale : (Math.round(x - y * 0.6) + 90) % 7 < 1 ? deep : robe)) })
      before(p, q => { q.poly([[hx + 2, hy - 5], [hx + 8, hy - 5], [hx + 10, hy + 1], [hx + 10, hy + 3], [hx + 8, hy + 8], [hx + 4, hy + 9], [hx + 2, hy + 4]], (x) => (x < hx + 5 ? lit(mask, 0.7) : mask)); q.rect(hx + 5, hy - 1, 5, 2, INK); q.rect(hx + 8, hy - 1, 1, 1, lamp); q.rect(hx + 6, hy + 5, 4, 1, deep) })
      mace(66, 32 + d - w, 14, -15 - w); before(p, q => { q.poly([[48, 32 + d], [55, 32 + d], [60, 37 + d], [67, 29 + d - w], [70, 33 + d - w], [66, 46 + d], [56, 48 + d], [47, 42 + d]], cloth(0, 0, 1, 5)); q.ellipse(67, 31 + d - w, 3, 3, hex('#b8c8bc')) })
      for (const x of [10, 49, 88]) cup(x, top + 7); return
    }
    const X = (u: number) => cx + e * u, hx = cx + e * 2, hy = 26 + d
    if (back) {
      platform(4, 100)
      mace(X(-14), 30 - w, e * -15, -15 - w); before(p, q => q.ellipse(X(-16), 31 - w, 5, 5, robe))
      before(p, q => q.poly([[cx - 17, 40], [cx + 17, 40], [cx + 21, top], [cx - 21, top]], cloth(cx, 90, 12)))
      before(p, q => q.ellipse(hx, 15 + d, 9, 9, ball(robe, hx, 15 + d, 9, 9)))
      before(p, q => { q.ellipse(cx, 32, 20, 21, pale); q.ellipse(cx, 33, 18, 19, (x, y) => { const k = (Math.round(x + y) + 120) % 12, j = (Math.round(x - y) + 120) % 12; return k < 1 || j < 1 ? night : x > cx + 8 ? deep : stone }); for (const [x, y] of [[0, 0], [-12, 0], [12, 0], [-6, -6], [6, -6], [-6, 6], [6, 6], [0, -12], [0, 12]]) button(q, cx + x, 33 + y) })
    } else {
      platform(4, 100)
      before(p, q => { q.ellipse(cx, 30, 21, 23, pale); q.ellipse(cx, 31, 19, 21, (x, y) => { const k = (Math.round(x + y) + 120) % 12, j = (Math.round(x - y) + 120) % 12; return k < 1 || j < 1 ? night : x > cx + 6 ? deep : stone }); for (const [x, y] of [[-12, -5], [12, -5], [-14, 7], [14, 7], [-6, -15], [6, -15]]) button(q, cx + x, 31 + y) })
      before(p, q => q.poly([[cx - 17, 48], [cx + 17, 48], [cx + 23, top + 1], [cx - 23, top + 1]], cloth(cx, 62, 25)))
      before(p, q => q.poly([[cx - 14, 52], [cx - 14, 38 + d], [cx - 6, 32 + d], [cx + 9, 32 + d], [cx + 15, 38 + d], [cx + 17, 51], [cx + 12, 55], [cx - 13, 55]], cloth(cx, 62, 16, 7)))
      lantern(cx, 57)
    }
    elder(X(-38), 0, e, hex('#e6e2d2'), 1); elder(X(38), 1, -e, hex('#4a5664'), 0.78)
    if (!back) {
      before(p, q => { limb(q, [[cx + 12, 40 + d], [cx + 16, 47 + d], [cx + 7, 50]], 7, lit(robe, 0.9), 5); q.ellipse(cx + 6, 50, 3, 2.4, hex('#b8c8bc')); for (const u of [3, 5]) q.rect(cx + u, 50, 1, 2, deep) })
      // The cowl, with no more to be seen in it than a mask.
      before(p, q => { q.poly([[hx - 11, hy + 13], [hx - 10, hy - 2], [hx - 6, hy - 10], [hx, hy - 12], [hx + 6, hy - 10], [hx + 10, hy - 2], [hx + 11, hy + 13], [hx + 3, hy + 18], [hx - 5, hy + 17]], (x, y) => (x < hx - 5 || y < hy - 9 ? pale : (Math.round(x - y * 0.5) + 90) % 7 < 1 ? deep : robe)); q.ellipse(hx, hy, 7, 9, night) })
      before(p, q => { q.poly([[hx - 5, hy - 5], [hx - 2, hy - 7], [hx + 2, hy - 7], [hx + 5, hy - 5], [hx + 5, hy + 3], [hx + 2, hy + 9], [hx - 2, hy + 9], [hx - 5, hy + 3]], x => (x > hx + 2 ? lit(mask, 0.72) : mask)); q.rect(hx - 5, hy - 1, 4, 2, INK); q.rect(hx + 1, hy - 1, 4, 2, INK); q.rect(hx - 3, hy - 1, 1, 1, lamp); q.rect(hx + 2, hy - 1, 1, 1, lamp); q.rect(hx - 5, hy - 3, 10, 1, lit(mask, 0.6)); q.rect(hx - 1, hy, 2, 4, lit(mask, 1.3)); q.rect(hx - 2, hy + 6, 4, 1, deep) })
      for (const [x, y] of [[-8, 12], [-4, 15], [2, 15]]) p.line(hx + x, hy + y, hx + x + 6, hy + y + 1, pale)
      mace(cx - 17, 31 + d - w, -15, -17 - w); before(p, q => { q.poly([[cx - 11, 36 + d], [cx - 15, 29 + d - w], [cx - 19, 30 + d - w], [cx - 19, 46 + d], [cx - 13, 52 + d], [cx - 6, 46 + d]], cloth(0, 0, 1, 5)); q.ellipse(cx - 17, 30 + d - w, 3.4, 3, hex('#b8c8bc')); q.rect(cx - 19, 30 + d - w, 4, 1, deep) })
    }
    // A cloth somebody left over the edge.
    before(p, q => { const x = X(-38); q.poly([[x - 9, top], [x + 9, top], [x + 8 + w, top + 11], [x + 2 + w, top + 9], [x - 4 + w, top + 14], [x - 8, top + 9]], (a, b) => ((Math.round(a + b * 0.3) + 90) % 6 < 1 ? robe : pale)) })
    for (const x of [12, 52, 92]) if (X(-40) !== x) cup(x, top + 7)
  }, spark(p, view, step) {
    // Motes in the light of the lamp.
    if (view === 'back') return
    const x = view === 'side' ? 72 : 52; for (let i = 0; i < 6; i++) { const t = i * 1.05 + step * 0.4; p.set(x + Math.cos(t) * (9 + (i % 3) * 2), 63 + Math.sin(t) * (5 + (i % 2) * 2), i % 2 ? hex('#fff3b0') : hex('#ffd75a')) }
  } },

  /** The maker, glowering over his work: a long bald head and longer ears, blue armor of dials and hoses, and two very long arms spread wide to the rim of a vat of something that stirs. The vat has grown feet and the lamps have grown stalks, so the laboratory comes along. */
  momirVig: { w: 104, h: 84, body: 54, glow: 0.14, paint(p, view, step) {
    const s = legs(step), d = sink(step), back = view === 'back', side = view === 'side', w = [0, 1, 0, -1][step % 4], foot = 82, a = (step * Math.PI) / 2
    const skin = hex('#b0764e'), dim = hex('#7c4a34'), shine = hex('#e2b184'), blue = hex('#34509a'), navy = hex('#1f2d5c'), light = hex('#7f9fd8'), steel = hex('#8f9fae'), brass = hex('#d9a548'), sea = hex('#2f9c94'), foam = hex('#a8f0dc'), moss = hex('#3d5a34'), vine = hex('#2a3d28'), glow = hex('#f2f27a')
    const vat = (x: number, y: number, rx: number, ry: number, deep = 16) => {
      for (const u of [-0.8, -0.3, 0.3, 0.8]) { const k = u < 0 === (u % 0.6 === 0) ? 1 : -1, lift = k * s > 0 ? 2 : 0, fx = x + u * rx + (side ? k * s * 3 : 0); before(p, q => { rope(q, [[x + u * rx * 0.8, y + 9], [x + u * rx * 0.95, y + 13], [fx, foot - lift]], 7, 5, vine); q.rect(fx - 4, foot - 1 - lift, 9, 2, moss); q.rect(fx - 4, foot - 1 - lift, 2, 1, hex('#7f9a5a')) }) }
      before(p, q => { q.poly([[x - rx, y], [x + rx, y], [x + rx * 0.84, y + deep - 3], [x + rx * 0.5, y + deep], [x - rx * 0.5, y + deep], [x - rx * 0.84, y + deep - 3]], (u, v) => { const t = (u - x) / rx, k = Math.sin(t * 16 + v * 0.3); return k > 0.75 ? hex('#6d8f52') : k < -0.6 ? vine : t > 0.5 ? lit(moss, 0.8) : moss }); q.ellipse(x, y, rx, ry, hex('#1f4a5c')); q.ellipse(x, y, rx - 2, ry - 1.5, (u, v) => { const k = Math.sin((u - x) * 0.28 + Math.sin((v - y) * 0.9 + a) * 1.5 + a) + Math.sin((v - y) * 1.1 - (u - x) * 0.1 - a); return k > 1.25 ? WHITE : k > 0.75 ? foam : k > -0.5 ? hex('#58c8b4') : sea }); for (const u of [-0.55, 0, 0.55]) { q.ellipse(x + u * rx, y + deep - 4, 2.4, 2.4, hex('#1f2f24')); q.ellipse(x + u * rx, y + deep - 4, 1.4, 1.4, glow) } })
    }
    // A lamp like a seed pod, bright at its windows.
    const pod = (x0: number, y0: number, x: number, y: number, u: number) => { before(p, q => { const c: Pt[] = [[x0, y0], [x0 + u * 6, y0 - 14], [x + u * 3, y + 16], [x, y + 7]]; rope(q, c, 4, 3, (_t, i) => (i % 6 < 2 ? vine : moss)) }); before(p, q => { q.ellipse(x, y, 7, 8, ball(moss, x, y, 7, 8)); for (const [i, j, r] of [[-3, -1, 2], [2, -3, 2.2], [1, 3, 2.4], [-3, 4, 1.4]]) { q.ellipse(x + i, y + j, r, r + 0.8, glow); q.rect(x + i - 1, y + j - 1, 1, 2, WHITE) } q.poly([[x - 3, y - 7], [x + 3, y - 7], [x + u, y - 11]], vine) }) }
    const arm = (at: Pt[], t: number, u: number) => { before(p, q => { limb(q, at.slice(0, 2), 8, lit(blue, t), 6.5); limb(q, at.slice(1), 6.5, lit(blue, t), 5); const [m, n] = [at[1], at[2]]; for (const k of [0.3, 0.55, 0.8]) { const x = m[0] + (n[0] - m[0]) * k, y = m[1] + (n[1] - m[1]) * k; q.rect(x - 1, y - 2, 1, 5, lit(navy, t)) } q.line(at[0][0], at[0][1] - 3, m[0], m[1] - 2, light); q.ellipse(m[0], m[1], 4, 4, lit(steel, t)); q.ellipse(m[0], m[1], 1.6, 1.6, brass) }); before(p, q => { const [x, y] = at[2]; q.ellipse(x, y, 3, 2.4, lit(hex('#a89a86'), t)); for (let i = 0; i < 3; i++) q.line(x + u * 1, y - 1 + i, x + u * (5 + (i === 1 ? 1 : 0) - (i === step % 3 ? 1 : 0)), y + i * 1.6, lit(hex('#a89a86'), t)) }) }
    const socket = (x: number, y: number, t = 1) => before(p, q => { q.ellipse(x, y, 6, 5.4, ball(lit(steel, t), x, y, 6, 5.4)); q.ellipse(x, y, 2.6, 2.6, navy); q.rect(x - 1, y - 1, 2, 2, brass); q.rect(x - 4, y - 5, 2, 2, brass); q.rect(x + 3, y - 4, 2, 2, brass) })
    const hose = (at: Pt[], f = steel) => before(p, q => rope(q, at, 2.6, 2.6, (_t, i) => (i % 4 < 2 ? f : lit(f, 0.55))))
    if (side) {
      const cx = 32, hx = 41, hy = 21 + d
      for (const [k, t] of [[-1, 0.7], [1, 1]]) before(p, q => { const f = foot - (k * s > 0 ? 2 : 0), x = cx - 7 + k * s * 5; limb(q, [[cx - 4, 56], [(cx - 5 + x) / 2 + 2, 68], [x, f - 3]], 8, lit(navy, t), 6); q.rect(x - 4, f - 3, 10, 4, lit(steel, t * 0.8)) })
      arm([[cx + 8, 38 + d], [cx + 21, 46 + d], [cx + 35, 56]], 0.7, 1)
      before(p, q => { q.poly([[cx - 8, 40 + d], [cx, 33 + d], [cx + 10, 34 + d], [cx + 12, 44 + d], [cx + 5, 58], [cx - 7, 58]], slab(blue, cx - 8, 20)); q.ellipse(cx + 8, 42 + d, 4, 6, light); q.ellipse(cx + 9, 42 + d, 2, 3, hex('#4f6fb4')) })
      hose([[cx - 2, 32 + d], [cx - 12, 36 + d], [cx - 11, 48 + d], [cx - 3, 53 + d]]); hose([[cx + 8, 46 + d], [cx + 9, 53 + d], [cx, 54 + d]], brass)
      pod(63, 60, 70, 14 - w, 1); pod(87, 62, 91, 17 + w, 1); vat(70, 61, 31, 7)
      arm([[cx + 1, 38 + d], [cx + 12, 50 + d], [cx + 27, 62]], 1, 1); socket(cx + 1, 37 + d)
      before(p, q => { q.poly([[hx - 8, hy + 11], [hx, hy + 9], [hx + 2, hy + 14], [hx - 7, hy + 17]], steel); q.rect(hx - 7, hy + 13, 8, 1, navy) })
      before(p, q => { q.poly([[hx - 9, hy - 3], [hx - 6, hy - 10], [hx, hy - 12], [hx + 6, hy - 9], [hx + 7, hy - 3], [hx + 10, hy + 2], [hx + 7, hy + 4], [hx + 7, hy + 9], [hx + 4, hy + 13], [hx - 1, hy + 11], [hx - 5, hy + 5]], ball(skin, hx - 1, hy, 9, 12)); q.line(hx - 3, hy - 10, hx + 2, hy - 11, shine); q.line(hx + 2, hy - 3, hx + 7, hy - 1, dim, 1); q.rect(hx + 4, hy, 3, 1, glow); q.rect(hx + 5, hy, 1, 1, INK); q.line(hx + 3, hy - 6, hx + 6, hy - 6, dim); q.line(hx + 2, hy + 4, hx + 4, hy + 8, dim); q.rect(hx + 4, hy + 8, 3, 1, dim) })
      before(p, q => { q.poly([[hx - 1, hy + 3], [hx - 4, hy - 1], [hx - 16, hy - 8 - w], [hx - 9, hy + 2], [hx - 4, hy + 5]], skin); q.line(hx - 3, hy + 2, hx - 12, hy - 5 - w, dim) }); return
    }
    const cx = 52, hy = 23 + d
    if (back) vat(cx, 60, 42, 7)
    for (const u of [-1, 1]) pod(cx + u * 36, 61, cx + u * 30, 14 + w * u, u)
    if (back) for (const u of [-1, 1]) before(p, q => { const f = foot - (u * s > 0 ? 2 : 0); limb(q, [[cx + u * 5, 58], [cx + u * 6, 69], [cx + u * 6, f - 3]], 8, u > 0 ? lit(navy, 0.85) : navy, 6.5); q.rect(cx + u * 6 - 4, f - 4, 9, 5, lit(steel, 0.75)) })
    before(p, q => { q.poly([[cx - 12, 36 + d], [cx - 6, 33 + d], [cx + 6, 33 + d], [cx + 12, 36 + d], [cx + 9, 50 + d], [cx + 8, 62], [cx - 8, 62], [cx - 9, 50 + d]], slab(blue, cx - 12, 24)); q.rect(cx - 8, 55 + d, 16, 2, navy) })
    if (!back) {
      before(p, q => { q.poly([[cx - 9, 38 + d], [cx + 9, 38 + d], [cx + 8, 48 + d], [cx + 4, 52 + d], [cx - 4, 52 + d], [cx - 8, 48 + d]], light); q.poly([[cx - 7, 40 + d], [cx + 7, 40 + d], [cx + 6, 47 + d], [cx - 6, 47 + d]], hex('#4f6fb4')); for (const [x, y] of [[-5, 42], [-5, 46], [0, 41]]) { q.rect(cx + x - 1, y + d, 3, 3, navy); q.rect(cx + x, y + d + 1, 1, 1, foam) } q.ellipse(cx + 5, 46 + d, 3.4, 3.4, steel); q.ellipse(cx + 5, 46 + d, 1.8, 1.8, brass) })
      hose([[cx + 5, 50 + d], [cx, 56 + d], [cx + 10, 57 + d], [cx + 13, 48 + d], [cx + 10, 40 + d]]); hose([[cx - 9, 40 + d], [cx - 14, 45 + d], [cx - 10, 53 + d]], brass); vat(cx, 63, 42, 8, 13)
    } else { before(p, q => { q.ellipse(cx, 45 + d, 7, 8, ball(steel, cx, 45 + d, 7, 8)); q.ellipse(cx, 45 + d, 3, 3.6, navy); q.ellipse(cx, 45 + d, 1.6, 2, foam) }); hose([[cx - 5, 50 + d], [cx - 13, 54 + d], [cx - 13, 42 + d], [cx - 8, 36 + d]]); hose([[cx + 5, 50 + d], [cx + 13, 54 + d], [cx + 13, 42 + d], [cx + 8, 36 + d]], brass) }
    for (const u of [-1, 1]) { arm([[cx + u * 13, 38 + d], [cx + u * 25, 48 + d + (u * s > 0 ? 1 : 0)], [cx + u * 37, back ? 60 : 58]], u > 0 ? 0.88 : 1, u); socket(cx + u * 13, 37 + d, u > 0 ? 0.9 : 1) }
    for (const u of [-1, 1]) before(p, q => { q.poly([[cx + u * 6, hy + 3], [cx + u * 7, hy - 3], [cx + u * 18, hy - 9 - (u * s > 0 ? 1 : 0)], [cx + u * 12, hy + 1], [cx + u * 8, hy + 6]], u > 0 ? lit(skin, 0.85) : skin); q.line(cx + u * 8, hy + 1, cx + u * 14, hy - 5, dim) })
    before(p, q => { q.poly([[cx - 6, hy + 10], [cx + 6, hy + 10], [cx + 8, hy + 15], [cx - 8, hy + 15]], steel); q.rect(cx - 7, hy + 13, 14, 1, navy) })
    before(p, q => {
      q.poly([[cx - 8, hy - 3], [cx - 6, hy - 10], [cx - 2, hy - 13], [cx + 2, hy - 13], [cx + 6, hy - 10], [cx + 8, hy - 3], [cx + 7, hy + 5], [cx + 3, hy + 13], [cx - 3, hy + 13], [cx - 7, hy + 5]], ball(skin, cx, hy, 9, 13)); q.rect(cx - 4, hy - 11, 4, 1, shine); q.rect(cx - 5, hy - 10, 1, 3, shine)
      if (back) { q.line(cx, hy - 8, cx, hy + 9, dim); return }
      for (const v of [-7, -5]) q.rect(cx - 3, hy + v, 6, 1, dim); for (const u of [-1, 1]) { const x = cx - 0.5; q.line(x + u * 7, hy - 4, x + u * 1.5, hy - 1, dim, 1); q.line(x + u * 7, hy - 3, x + u * 2, hy, INK, 1); q.rect(u < 0 ? cx - 6 : cx + 3, hy + 1, 3, 1, glow); q.rect(u < 0 ? cx - 4 : cx + 3, hy + 1, 1, 1, INK); q.line(x + u * 5, hy + 4, x + u * 3.5, hy + 9, dim) }
      q.rect(cx - 1, hy + 1, 2, 5, shine); q.rect(cx - 2, hy + 6, 4, 1, dim); q.rect(cx - 3, hy + 9, 6, 1, dim); q.rect(cx - 1, hy + 11, 2, 1, shine)
    })
  }, spark(p, view, step) {
    for (let i = 0; i < 5; i++) { const x = (view === 'side' ? 48 : 20) + ((i * 29) % (view === 'side' ? 44 : 64)), y = 64 - ((i * 7 + step * 4) % 16); p.set(x, y, hex('#c8ffe8')); if (i % 2) p.set(x + 1, y, WHITE) }
  } },

  /** A sphinx stepping off the edge of a roof: gold in the breast and dark behind, a thin watchful face under a helm of chased gold, auburn hair blowing out before her, and two great wings flung up, amber at the root and teal to black at the tips. */
  isperia: { w: 112, h: 94, body: 46, flies: true, paint(p, view, step) {
    const s = legs(step), d = sink(step), back = view === 'back', side = view === 'side', w = [0, 2, 0, -2][step % 4], foot = 91
    const gold = hex('#d98d3e'), sun = hex('#f6c878'), tan = hex('#a85f2c'), dark = hex('#35242a'), umber = hex('#5e382c'), teal = hex('#2b6a68'), ink = hex('#1c2430'), helm = hex('#f0c455'), face = hex('#f2c69a'), hair = hex('#7a2f22'), lock = hex('#b3512e')
    const plume = (t: number, i: number): RGB => (t < 0.22 ? (i % 4 < 2 ? sun : gold) : t < 0.42 ? (i % 2 ? gold : tan) : t < 0.58 ? umber : t < 0.84 ? (i % 3 ? teal : hex('#3f8a7c')) : ink)
    const far = (t: number, i: number): RGB => (t < 0.25 ? tan : t < 0.5 ? umber : i % 3 ? hex('#2a3238') : ink)
    // Over the long quills two shorter rows, and a bright edge along the arm.
    const wing = (arm: Pt[], tips: Pt[], t0: number) => { before(p, q => quills(q, arm, tips, 6.5, (t, i) => lit(plume(t, i), t0), 1, 17)); before(p, q => quills(q, arm, tips, 6, (t, i) => lit(t > 0.8 ? umber : t > 0.55 ? tan : i % 2 ? gold : hex('#c67a34'), t0), 0.56, 13)); before(p, q => { quills(q, arm, tips, 5, (t, i) => lit(t > 0.75 ? gold : i % 2 ? sun : hex('#eab060'), t0), 0.3, 11); rope(q, arm, 4, 2.6, (_t, i) => lit(i % 5 < 2 ? gold : sun, t0)) }) }
    const tail = (at: Pt[]) => before(p, q => { rope(q, at, 4.4, 2.6, dark); const [x, y] = at[at.length - 1], [x1, y1] = at[at.length - 2], n = Math.hypot(x - x1, y - y1), u = (x - x1) / n, v = (y - y1) / n; q.ellipse(x, y, 3.4, 3.4, ink); q.poly([[x - v * 3.4, y + u * 3.4], [x + v * 3.4, y - u * 3.4], [x + u * 9, y + v * 9]], ink) })
    const paw = (q: Pixels, x: number, y: number, f: RGB) => { q.ellipse(x, y, 4, 3.2, f); for (const u of [0, 2]) q.rect(x + u, y + 1, 1, 2, lit(f, 0.6)) }
    if (side) {
      const hx = 84, hy = 36 + d
      tail([[30, 64 + d], [18, 69 + d], [10, 60], [13 + w * 0.5, 46], [10 + w, 34]])
      before(p, q => quills(q, [[88, 22 - w], [80, 34 - w], [72, 50 + d]], [[60, 30 + w], [62, 14 + w], [72, 7 + w], [84, 4], [95, 6 - w], [103, 14 - w]], 5.5, far, 1, 15))
      before(p, q => { limb(q, [[38, 66 + d], [46, 76], [36 - s * 3, 83], [41 - s * 4, foot - 2]], 11, lit(dark, 0.8), 5); paw(q, 43 - s * 4, foot - 2, lit(dark, 0.8)) })
      before(p, q => { limb(q, [[76, 62 + d], [86, 70 + d + s * 2], [88 + s * 2, 79 + d + s * 2]], 8, tan, 6); paw(q, 90 + s * 2, 80 + d + s * 2, tan) })
      before(p, q => { const f: Fill = (x, y) => { const t = (x - 30) / 52 + Math.sin(y * 0.9) * 0.05, k = (Math.round(x * 1.5 + y) + 90) % 9 < 1; return t < 0.28 ? (k ? umber : dark) : t < 0.5 ? (k ? dark : umber) : t < 0.72 ? (k ? umber : tan) : y < 56 && !k ? sun : k ? tan : gold }; q.poly([[28, 62 + d], [34, 55 + d], [50, 53 + d], [66, 44 + d], [78, 42 + d], [84, 50 + d], [83, 62 + d], [74, 70 + d], [58, 68 + d], [44, 72 + d], [32, 72 + d]], f); q.ellipse(36, 65 + d, 10, 10, f); q.ellipse(74, 57 + d, 11, 13, f) })
      before(p, q => { limb(q, [[34, 66 + d], [44, 77], [30 + s * 3, 83], [34 + s * 4, foot - 1]], 13, (x, y) => ((Math.round(x + y) + 90) % 8 < 1 ? umber : dark), 5); paw(q, 36 + s * 4, foot - 1, umber) })
      before(p, q => { limb(q, [[72, 64 + d], [83, 73 + d - s * 2], [79 - s * 2, 83 + d - s * 2]], 10, (x, y) => (x + y < 150 ? sun : gold), 6.5); paw(q, 81 - s * 2, 84 + d - s * 2, sun) })
      const arm: Pt[] = [[69, 55 + d], [66, 41 + w * 0.5], [60, 29 + w]]
      wing(arm, [[50, 5 + w], [40, 5 + w], [30, 9 + w], [23, 17 + w], [20, 28 + w], [23, 40 + w], [34, 50 + w], [50, 58]], 1)
      // Her hair goes ahead of her, as it does off a ledge.
      before(p, q => { q.poly([[hx - 9, hy - 2], [hx - 2, hy + 3], [hx + 2, hy + 12], [hx - 4, hy + 23], [hx - 11, hy + 18], [hx - 13, hy + 7]], (x, y) => ((Math.round(x * 2 - y * 0.6) + 90) % 7 < 2 ? lock : hair)); for (const [x, y, k] of [[14, 13, 0], [18, 17, 1], [12, 21, 2]]) rope(q, [[hx - 2, hy + 9 + k * 2], [hx + x * 0.5, hy + y + 2], [hx + x + w * 0.5, hy + y - 3]], 3, 1, k % 2 ? lock : hair) })
      before(p, q => { q.poly([[hx - 5, hy - 5], [hx + 7, hy - 5], [hx + 8, hy], [hx + 11, hy + 3], [hx + 8, hy + 5], [hx + 8, hy + 9], [hx + 4, hy + 12], [hx - 2, hy + 9], [hx - 6, hy + 3]], x => (x < hx ? lit(face, 0.82) : face)); q.rect(hx + 4, hy + 1, 4, 2, hex('#4a2a20')); q.rect(hx + 6, hy + 1, 1, 1, sun); q.rect(hx + 6, hy + 7, 3, 1, hex('#9c3f30')) })
      before(p, q => { q.poly([[hx - 10, hy + 1], [hx - 8, hy - 8], [hx - 1, hy - 12], [hx + 7, hy - 9], [hx + 12, hy], [hx + 9, hy], [hx + 4, hy - 2], [hx - 2, hy + 2]], (x, y) => (y < hy - 9 ? hex('#fff0b0') : (Math.round(x * 2 + y * 3) + 90) % 7 < 1 ? hex('#a86a28') : helm)); q.line(hx - 9, hy, hx + 10, hy - 1 - 1, hex('#a86a28')) })
      before(p, q => { q.poly([[hx - 1, hy + 5], [hx - 3, hy - 1], [hx - 15, hy - 9 - d], [hx - 10, hy + 1], [hx - 6, hy + 6]], face); q.line(hx - 3, hy + 2, hx - 11, hy - 5 - d, lit(tan, 1)) }); return
    }
    const cx = 56, e = back ? -1 : 1, hy = 38 + d, X = (u: number) => cx + e * u
    const wings = () => { for (const u of [-1, 1]) { const f = u * w * 0.5, arm = on(cx, u, [[8, 54 + d], [14, 40 + f], [22, 29 + f]]); wing(arm, on(cx, u, [[27, 3 + f], [37, 4 + f], [46, 10 + f], [51, 20 + f], [51, 32 + f], [44, 44 + f], [30, 54]]), u > 0 ? 0.9 : 1) } }
    const hind = (t: number) => { for (const u of [-1, 1]) before(p, q => { const l = u * s > 0 ? 3 : 0; limb(q, [[cx + u * 8, 70 + d], [cx + u * 13, 78 + d], [cx + u * 11, foot - 4 - l]], 11, lit(dark, t), 6); paw(q, cx + u * 11, foot - 2 - l, lit(umber, t)) }) }
    const ears = () => { for (const u of [-1, 1]) before(p, q => { q.poly([[cx + u * 6, hy + 4], [cx + u * 7, hy - 3], [cx + u * 19, hy - 10 - d], [cx + u * 13, hy + 2]], u > 0 ? lit(face, 0.85) : face); q.line(cx + u * 8, hy + 1, cx + u * 15, hy - 6 - d, tan) }) }
    if (back) {
      hind(0.9); before(p, q => q.ellipse(cx, 58 + d, 12, 14, ball(tan, cx, 58 + d, 12, 14))); before(p, q => { q.ellipse(cx, 69 + d, 13, 12, (x, y) => ((Math.round(x + y * 2) + 90) % 9 < 1 ? umber : y < 62 + d ? umber : dark)) }); wings()
      ears(); before(p, q => { q.poly([[cx - 8, hy], [cx + 8, hy], [cx + 10, hy + 16], [cx + 5 + w * 0.5, hy + 25], [cx + 1, hy + 20], [cx - 4 + w * 0.5, hy + 26], [cx - 10, hy + 16]], x => ((Math.round(x * 2) + 90) % 7 < 2 ? lock : hair)) })
      before(p, q => { q.ellipse(cx, hy - 3, 9.5, 9, (x, y) => (y < hy - 8 ? hex('#fff0b0') : (Math.round(x * 2 + y * 3) + 90) % 7 < 1 ? hex('#a86a28') : helm)); q.rect(cx - 8, hy + 2, 16, 1, hex('#a86a28')) })
      tail([[cx, 76 + d], [X(-9), 80 + d], [X(-19), 75 + d], [X(-22 - w * 0.5), 64], [X(-27 - w), 57]]); return
    }
    tail([[cx, 72 + d], [X(18), 76 + d], [X(27), 68], [X(26 + w * 0.5), 58], [X(31 + w), 50]]); wings(); hind(1)
    before(p, q => { q.ellipse(cx, 60 + d, 14, 12, ball(gold, cx, 60 + d, 14, 12)); q.poly([[cx - 9, 54 + d], [cx + 9, 54 + d], [cx + 9, 66 + d], [cx + 5, 69 + d], [cx - 5, 69 + d], [cx - 9, 66 + d]], (x, y) => ((Math.round(x * 2 + y * 3) + 90) % 8 < 1 ? gold : sun)) })
    for (const u of [-1, 1]) before(p, q => { const l = u * s * 2.5; limb(q, [[cx + u * 9, 64 + d], [cx + u * 12, 73 + d - l], [cx + u * 8, 81 + d - l]], 9, u > 0 ? lit(gold, 0.88) : gold, 7); paw(q, cx + u * 8 - 1, 83 + d - l, u > 0 ? gold : sun) })
    before(p, q => { for (const u of [-1, 1]) { q.poly([[cx + u * 2, hy - 2], [cx + u * 9, hy - 1], [cx + u * 12, hy + 12], [cx + u * 10 + w * 0.5, hy + 24], [cx + u * 7, hy + 18], [cx + u * 4 + w * 0.5, hy + 22], [cx + u * 3, hy + 8]], x => ((Math.round(x * 2) + 90) % 7 < 2 ? lock : hair)); rope(q, [[cx + u * 9, hy + 10], [cx + u * 15, hy + 17], [cx + u * 21 + w, hy + 13]], 3, 1, lock) } }); ears()
    before(p, q => { q.poly([[cx - 7, hy - 4], [cx + 7, hy - 4], [cx + 7, hy + 4], [cx + 3, hy + 12], [cx - 3, hy + 12], [cx - 7, hy + 4]], x => (x > cx + 3 ? lit(face, 0.84) : face)); for (const u of [-1, 1]) { const l = u < 0 ? cx - 6 : cx + 2; q.rect(l, hy + 1, 4, 1, hex('#4a2a20')); q.rect(l, hy + 2, 4, 2, sun); q.rect(u < 0 ? l + 2 : l + 1, hy + 2, 1, 2, INK) } q.rect(cx - 1, hy + 3, 2, 4, lit(face, 0.8)); q.rect(cx - 2, hy + 8, 4, 1, hex('#9c3f30')) })
    before(p, q => { q.poly([[cx - 9, hy], [cx - 9, hy - 5], [cx - 5, hy - 11], [cx, hy - 13], [cx + 5, hy - 11], [cx + 9, hy - 5], [cx + 9, hy], [cx + 5, hy - 1], [cx, hy + 2], [cx - 5, hy - 1]], (x, y) => (y < hy - 10 || x < cx - 6 ? hex('#fff0b0') : (Math.round(Math.abs(x - cx) * 2 + y * 3) + 90) % 7 < 1 ? hex('#a86a28') : helm)); q.rect(cx - 1, hy - 7, 2, 5, hex('#c0392b')) })
  } },

  /** What the two halves of a soul quarrel over: a red beaked mask with one white eye in its brow and great lyre horns, a black gown that frays into tendrils, a demon's arm with three hooks for a hand and a pale arm with a cleaver, black wings, and red ribbons on a wind of its own. */
  avatarOfDiscord: { w: 112, h: 98, body: 46, flies: true, paint(p, view, step) {
    const d = sink(step), back = view === 'back', side = view === 'side', w = [0, 1.5, 0, -1.5][step % 4], foot = 95, a = (step * Math.PI) / 2
    const mask = hex('#c4452a'), blood = hex('#7e2418'), ember = hex('#ec7a48'), bone = hex('#ecd6cc'), shade = hex('#b394a0'), gown = hex('#2a2026'), fold = hex('#463238'), crow = hex('#343846'), slate = hex('#565d72'), horn = hex('#4a342e'), demon = hex('#6e4238'), steel = hex('#a9b0b4'), gilt = hex('#dcae52'), rag = hex('#b43a26')
    const pen = (t: number, i: number): RGB => (t < 0.25 ? hex('#15131c') : i % 3 === 1 ? slate : t > 0.88 ? hex('#15131c') : crow)
    const ribbon = (at: Pt[]) => before(p, q => { const c = curve(at.map(([x, y], i) => [x + Math.sin(a + i * 1.4) * (i ? 1.5 : 0), y + Math.cos(a + i * 1.4) * (i ? 2 : 0)] as Pt)); c.forEach(([x, y], i) => { const r = (0.7 + 2 * Math.abs(Math.sin(i * 0.11 + 0.9))) * Math.min(1, 0.25 + (c.length - i) / 14); q.ellipse(x, y, Math.max(0.6, r * 0.8), Math.max(0.6, r), Math.floor((i * 0.11 + 0.9) / Math.PI) % 2 ? blood : rag) }) })
    const antler = (at: Pt[], t = 1) => before(p, q => rope(q, at, 7.5, 1.4, (_u, i) => lit(i % 6 < 2 ? hex('#2c1e1e') : i % 6 === 4 ? hex('#7d5a48') : horn, t)))
    // The gown, and the threads it comes to.
    const skirt = (x: number, y: number, half: number) => {
      before(p, q => { for (let i = 0; i < 13; i++) { const u = (i - 6) / 6, x0 = x + u * half * 0.8, long = [5, 13, 8, 17, 10, 19, 12, 18, 9, 16, 11, 14, 6][i], k = Math.sin(a + i * 1.9); rope(q, [[x0, y + 16], [x + u * (half + 2), y + 25], [x + u * (half + 7) + k * 1.5, y + 21 + long * 0.7], [x + u * (half + 15) + k * 3, Math.min(foot, y + 20 + long)]], 3.4, 0.8, i % 3 === 1 ? hex('#5c4446') : hex('#1f171d')) } })
      before(p, q => { const at: Pt[] = [[x - half * 0.62, y], [x + half * 0.62, y], [x + half, y + 9], [x + half, y + 17]]; for (let i = 0; i < 7; i++) at.push([x + half * (0.95 - i * 0.317), y + (i % 2 ? 20 : 29 - Math.abs(i - 3))]); at.push([x - half, y + 17], [x - half, y + 9]); q.poly(at, (u, v) => { const t = (u - x) / half; return (Math.round(u - t * (v - y) * 0.15) + 90) % 6 < 1 ? hex('#17101a') : t > -0.6 && t < -0.25 ? hex('#7a5850') : t < 0.15 ? fold : gown }) })
    }
    const pad = (x: number, y: number, e: number) => { before(p, q => { for (const [u, v] of [[10, -10], [14, -4], [13, 3], [9, 8], [4, -11]]) q.poly([[x - 3, y - 2], [x + 3, y + 3], [x + e * u, y + v + w * 0.4]], v % 2 ? crow : hex('#1a1820')); q.ellipse(x, y, 6, 5, crow) }); if (!back) before(p, q => { q.ellipse(x, y, 3.6, 3.4, mask); q.rect(x - 2, y + 2, 4, 3, blood); q.rect(x - 2, y - 1, 1, 2, INK); q.rect(x + 1, y - 1, 1, 2, INK); q.poly([[x - 4, y - 1], [x - 2, y - 3], [x - 5, y - 6]], ember); q.poly([[x + 4, y - 1], [x + 2, y - 3], [x + 5, y - 6]], ember) }) }
    const claw = (at: Pt[], e: number) => { before(p, q => { limb(q, at, 8, (x, y) => ((Math.round(x * 2 - y) + 120) % 9 < 2 ? hex('#452722') : (Math.round(x + y * 2) + 120) % 11 < 1 ? hex('#a0705a') : demon), 9); const m = at[1]; q.poly([[m[0] - 2, m[1] - 3], [m[0] + 3, m[1]], [m[0] - e * -7, m[1] + 3]], hex('#a0705a')) }); const [x, y] = at[at.length - 1]; for (const [u, v, k] of [[-4, 2, 0], [0, 5, 1], [5, 5, 2]]) before(p, q => rope(q, [[x - e * -u * 0.6, y + v * 0.6], [x + e * (u * 1.4 - 2), y + v + 5], [x + e * (u * 1.3 - 6) - (k === step % 3 ? e : 0), y + v + 13]], 5, 1, (t) => (t < 0.25 ? demon : t < 0.5 ? slate : hex('#1a1820')))) }
    const cleaver = (x: number, y: number, e: number) => before(p, q => { q.poly([[x - e * 3, y - 5], [x + e * 3, y - 5], [x + e * 6, y - 16], [x + e * 7, y - 26], [x + e * 4, y - 34], [x - e * 2, y - 40], [x - e * 4, y - 30], [x - e * 3, y - 18]], (u, v) => { const t = (u - x) * e; return t > 3.5 - Math.abs(v - y + 22) * 0.05 ? WHITE : t < -1 ? hex('#6f767e') : steel }); for (const v of [-12, -17, -22]) q.rect(x - 1, y + v, 2, 2, hex('#5a5f68')); q.poly([[x - 8, y - 8], [x - 2, y - 5], [x + 2, y - 5], [x + 8, y - 8], [x + 5, y - 3], [x - 5, y - 3]], gilt); q.rect(x - 1, y - 3, 3, 11, hex('#3a2420')); q.rect(x - 1, y + 8, 3, 2, gilt) })
    const brooch = (q: Pixels, x: number, y: number) => { q.ellipse(x, y, 3.4, 3.6, gilt); q.ellipse(x, y, 2.4, 2.8, hex('#f6e0a0')); q.rect(x - 1, y - 1, 1, 1, INK); q.rect(x + 1, y - 1, 1, 1, INK); q.rect(x - 0.5, y + 1, 1, 1, blood) }
    if (side) {
      const x = 58, hx = 63, hy = 31 + d
      ribbon([[x - 4, 56], [x - 18, 66], [x - 30, 78], [x - 42, 74], [x - 50, 82]]); before(p, q => quills(q, [[x, 42 + d], [x - 8, 28 + w], [x - 14, 22 + w]], [[x - 20, 8 + w], [x - 30, 14 + w], [x - 36, 26 + w], [x - 36, 40 + w]], 6, (t, i) => lit(pen(t, i), 0.75)))
      before(p, q => { limb(q, [[x + 3, 45 + d], [x + 14, 54 + d], [x + 29, 51 + d - w]], 6, bone, 6); limb(q, [[x + 20, 53 + d], [x + 29, 51 + d - w]], 6.5, hex('#3a2420')) }); cleaver(x + 31, 50 + d - w, 1)
      skirt(x - 2, 56 + d, 10); before(p, q => { q.poly([[x - 7, 42 + d], [x + 4, 39 + d], [x + 9, 44 + d], [x + 9, 50 + d], [x + 4, 58 + d], [x - 7, 58 + d]], slab(fold, x - 8, 20)); q.poly([[x, 39 + d], [x + 6, 39 + d], [x + 9, 44 + d], [x + 3, 45 + d]], bone); brooch(q, x + 7, 49 + d) })
      before(p, q => quills(q, [[x - 3, 45 + d], [x - 16, 33 + w], [x - 26, 30 + w]], [[x - 40, 30 + w * 1.5], [x - 47, 42 + w * 1.5], [x - 48, 56 + w * 1.5], [x - 42, 69 + w], [x - 32, 76 + w], [x - 20, 72]], 6.5, pen, 1, 17)); before(p, q => quills(q, [[x - 3, 45 + d], [x - 16, 33 + w], [x - 26, 30 + w]], [[x - 40, 30 + w * 1.5], [x - 47, 46 + w * 1.5], [x - 42, 66 + w], [x - 20, 72]], 6, (t, i) => (t > 0.8 ? hex('#15131c') : i % 2 ? hex('#262934') : hex('#3f4454')), 0.5, 11))
      ribbon([[hx - 8, hy + 2], [hx - 18, hy - 8], [hx - 27, hy - 12], [hx - 36, hy - 20], [hx - 44, hy - 15]])
      before(p, q => { q.poly([[hx - 7, hy - 7], [hx + 1, hy - 8], [hx + 2, hy + 8], [hx - 6, hy + 14], [hx - 13, hy + 8 + w], [hx - 11, hy]], hex('#1a1620')) })
      antler([[hx + 2, hy - 6], [hx + 9, hy - 12], [hx + 11, hy - 20], [hx + 7, hy - 27]], 0.75)
      before(p, q => { q.poly([[hx - 5, hy - 6], [hx, hy - 10], [hx + 6, hy - 8], [hx + 8, hy - 2], [hx + 17, hy + 8], [hx + 18, hy + 13], [hx + 13, hy + 9], [hx + 4, hy + 8], [hx - 3, hy + 5]], (u, v) => (v < hy - 5 ? ember : v > hy + 5 || u < hx - 2 ? blood : mask)); q.ellipse(hx + 4, hy - 5, 2.4, 2, WHITE); q.rect(hx + 5, hy - 6, 1, 2, INK); q.line(hx + 1, hy, hx + 6, hy + 2, INK, 1); q.rect(hx + 4, hy + 2, 2, 1, INK); q.line(hx + 8, hy + 5, hx + 14, hy + 9, blood) })
      antler([[hx, hy - 7], [hx - 4, hy - 13], [hx - 3, hy - 21], [hx - 8, hy - 27]])
      pad(x - 1, 42 + d, -1); claw([[x + 1, 48 + d], [x + 8, 60 + d], [x + 20, 65 + d + w]], -1); return
    }
    const e = back ? -1 : 1, mx = back ? 58 : 54, X = (u: number) => mx + e * u, hy = 30 + d
    const wings = () => { for (const u of [-1, 1]) before(p, q => { quills(q, on(mx, e * u, [[6, 46 + d], [20, 31 + w], [30, 30 + w]]), on(mx, e * u, u > 0 ? [[40, 26 + w * 1.5], [49, 38 + w * 1.5], [53, 54 + w * 1.5], [52, 70 + w], [43, 82 + w], [32, 86], [18, 72]] : [[36, 24 + w * 1.5], [45, 33 + w * 1.5], [49, 46 + w * 1.5], [46, 58 + w], [37, 64 + w], [26, 64], [16, 60]]), 6.5, pen, 1, 17); quills(q, on(mx, e * u, [[6, 46 + d], [20, 31 + w], [30, 30 + w]]), on(mx, e * u, [[38, 27 + w * 1.5], [47, 40 + w * 1.5], [47, 58 + w], [34, 68 + w], [16, 62]]), 6, (t, i) => (t > 0.8 ? hex('#15131c') : i % 2 ? hex('#262934') : hex('#3f4454')), 0.5, 11) }) }
    const arms = () => { before(p, q => { limb(q, [[X(11), 45 + d], [X(17), 57 + d], [X(26), 50 + d - w]], 6.5, back ? shade : bone, 6); q.rect(X(15) - 3, 51 + d, 6, 2, gilt); limb(q, [[X(22), 54 + d], [X(26), 50 + d - w]], 7, hex('#3a2420')) }); cleaver(X(26), 47 + d - w, e); before(p, q => { q.ellipse(X(26), 49 + d - w, 3.6, 3.4, hex('#53352c')); if (!back) for (const v of [-1, 1]) q.rect(X(26) - 3, 49 + d - w + v, 5, 1, INK) }); claw([[X(-13), 46 + d], [X(-22), 54 + d], [X(-30), 62 + d + w]], e) }
    const bodice = (q: Pixels) => q.poly([[mx - 10, 42 + d], [mx - 4, 39 + d], [mx + 4, 39 + d], [mx + 10, 42 + d], [mx + 9, 50 + d], [mx + 6, 58 + d], [mx - 6, 58 + d], [mx - 9, 50 + d]], slab(fold, mx - 10, 20))
    const locks = () => before(p, q => { for (const u of [-1, 1]) for (const k of [0, 1, 2]) rope(q, [[mx + u * 4, hy - 4], [mx + u * (10 + k), hy + 2 + k * 3], [mx + u * (13 - k) + w * 0.6, hy + 10 + k * 3]], 4, 1, hex('#1a1620')) })
    const lyre = () => { for (const u of [-1, 1]) antler(on(mx, u, [[3, hy - 7], [11, hy - 10], [16, hy - 17], [14, hy - 23], [18, hy - 27]]), u * e > 0 ? 0.85 : 1) }
    const tails = () => { if (!back) ribbon([[X(6), hy + 2], [X(20), hy - 4], [X(30), hy - 16], [X(40), hy - 15], [X(50), hy - 23]]); ribbon([[X(5), 58], [X(14), 72], [X(30), 78], [X(38), 90], [X(50), 92]]) }
    if (back) { ribbon([[X(6), hy + 2], [X(20), hy - 4], [X(30), hy - 16], [X(40), hy - 15], [X(50), hy - 23]]); arms(); skirt(mx, 56 + d, 12); before(p, bodice); before(p, q => { q.poly([[mx - 5, 40 + d], [mx + 5, 40 + d], [mx, 52 + d]], shade); for (const v of [44, 47]) q.rect(mx - 2, v + d, 4, 1, gown) }); wings(); tails(); pad(X(-12), 43 + d, -e); pad(X(12), 43 + d, e); lyre(); before(p, q => { q.poly([[mx - 7, hy - 7], [mx, hy - 11], [mx + 7, hy - 7], [mx + 9, hy + 4], [mx + 6, hy + 14 + w], [mx + 1, hy + 9], [mx - 4, hy + 16 - w], [mx - 9, hy + 4]], (x, y) => ((Math.round(x * 2 + y * 0.4) + 90) % 7 < 2 ? hex('#3c3644') : hex('#1a1620'))); q.rect(mx - 7, hy - 4, 14, 2, mask) }); return }
    wings(); tails(); skirt(mx, 56 + d, 12)
    before(p, q => { bodice(q); q.poly([[mx - 10, 42 + d], [mx - 4, 38 + d], [mx + 4, 38 + d], [mx + 10, 42 + d], [mx + 7, 45 + d], [mx, 46 + d], [mx - 7, 45 + d]], bone); q.rect(mx + 2, 42 + d, 2, 1, blood); q.rect(mx - 0.5, 48 + d, 1, 9, INK); for (const v of [50, 53, 56]) q.rect(mx - 2, v + d, 4, 1, INK); brooch(q, mx - 5, 49 + d); brooch(q, mx + 6, 49 + d) })
    arms(); pad(X(-15), 42 + d, -1); pad(X(15), 42 + d, 1); locks(); lyre()
    before(p, q => {
      q.poly([[mx - 7, hy - 6], [mx - 3, hy - 10], [mx + 3, hy - 10], [mx + 7, hy - 6], [mx + 7, hy], [mx + 3, hy + 7], [mx, hy + 13], [mx - 3, hy + 7], [mx - 7, hy]], (x, y) => (x > mx + 2 ? blood : y < hy - 7 ? ember : mask)); q.ellipse(mx, hy - 5, 2.8, 2.4, WHITE); q.rect(mx - 1, hy - 6, 2, 2, INK)
      for (const u of [-1, 1]) { const x = mx - 0.5; q.line(x + u * 6, hy - 2, x + u * 2, hy + 1, INK, 1); q.line(x + u * 6, hy - 1, x + u * 3, hy + 1, INK, 1); q.rect(u < 0 ? mx - 5 : mx + 4, hy, 1, 1, hex('#ffd84a')); q.line(x + u * 2, hy + 5, x + u * 1, hy + 10, u < 0 ? ember : hex('#a03522')) } q.rect(mx - 1, hy + 1, 1, 9, ember)
    })
  }, spark(p, view, step) {
    // Now and then the weather about it joins in.
    if (step !== 1 && step !== 2) return
    const at: Pt[] = view === 'side' ? [[98, 58], [95, 64], [99, 67], [94, 75]] : view === 'back' ? [[92, 76], [97, 82], [92, 85], [98, 92]] : [[20, 76], [15, 82], [20, 85], [14, 92]]
    at.forEach((m, i) => { if (i) p.line(at[i - 1][0], at[i - 1][1], m[0], m[1], step === 1 ? WHITE : hex('#9cc8ff')) })
  } },
} satisfies Record<string, Beast>
