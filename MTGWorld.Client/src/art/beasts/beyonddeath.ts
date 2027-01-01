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
/** The same color in another light. */
const shade = (f: Fill, t: number): Fill => (x, y) => { const c = typeof f === 'function' ? f(x, y) : f; return c && lit(c, t) }
/** Links of iron along a line through several points: a ring, then one seen on edge, and so on. */
const chain = (p: Pixels, at: Pt[], t = 1) => {
  const pale = lit(hex('#8f93a8'), t), dark = lit(hex('#4a4c60'), t); let run = 0
  at.forEach((b, i) => {
    if (!i) return
    const a = at[i - 1], n = Math.hypot(b[0] - a[0], b[1] - a[1])
    for (let k = 0; k < n; k++, run++) {
      const x = Math.round(a[0] + ((b[0] - a[0]) * k) / n), y = Math.round(a[1] + ((b[1] - a[1]) * k) / n)
      if (run % 5 === 1) { p.rect(x - 1, y - 2, 3, 4, dark); p.rect(x - 1, y - 2, 2, 1, pale); p.rect(x - 1, y - 1, 1, 2, pale); p.rect(x, y - 1, 1, 2, INK) } else if (run % 5 === 4) p.rect(x - 1, y - 1, 2, 2, pale)
    }
  })
}
/** The night sky of Nyx, which shows wherever a god's own shape does. */
const nyx: Fill = (x, y) => { const h = (((x * 37 + y * 91 + x * y * 13) % 67) + 67) % 67; return h === 0 ? WHITE : h === 1 ? hex('#f0a0f0') : h === 2 ? hex('#a98cff') : (Math.floor(x + y * 1.6) % 13 + 13) % 13 < 4 ? hex('#3a1f78') : hex('#54309c') }

const VINE = ['#274a30', '#3d7044', '#2f5a3e', '#5f9650', '#3d7044', '#8fb65a', '#2f5a3e'].map(hex)
/** A tangle of vines that all grow out from one spot. */
const tangle = (cx: number, cy: number, n = 8): Fill => (x, y) => { const a = Math.atan2(y - cy, x - cx), r = Math.hypot(x - cx, y - cy), k = Math.floor(a * n + Math.sin(r * 0.3 + a * 3) * 0.9 + 70); return VINE[(k * 5) % 7] }

/** Theros Beyond Death. */
export const BEYONDDEATH = {
  /** A mountain of vines up to its knees in surf: a great mossy face with pale eyes and round lips, a beard that trails on the water, hands with long drooping fingers, broken chains, and a small ship it hasn't noticed yet on one ankle. */
  uroTitan: { w: 100, h: 86, body: 37, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = 50, foot = 84, s = legs(step), d = sink(step), w = [0, 1.5, 0, -1.5][step % 4], X = (u: number) => cx + e * u
    const moss = hex('#8fb65a'), deep = hex('#1d3826'), leaf = hex('#b9d47a'), iron = hex('#4a4c60')
    const bark: Fill = (x, y) => VINE[[0, 1, 2, 1, 4, 3, 2][(((Math.round(x + Math.sin(y * 0.35) * 1.4)) % 7) + 7) % 7]]
    const leg = (q: Pixels, x: number, x1: number, lift: number, t: number) => { const f = foot - lift; q.poly([[x - 8, 50], [x + 8, 50], [x1 + 6, f - 10], [x1 + 8, f - 3], [x1 + 11, f], [x1 - 11, f], [x1 - 8, f - 3], [x1 - 6, f - 10]], shade(bark, t)); q.rect(x1 - 7, f - 11, 14, 4, lit(iron, t)); q.rect(x1 - 7, f - 11, 14, 1, lit(hex('#8f93a8'), t)) }
    // A small ship, on its side, with what is left of its sails.
    const ship = (q: Pixels, x: number, dir: number) => { const y = foot - 1 - (step % 2); q.line(x - dir * 2, y - 5, x - dir * 6, y - 17, hex('#6a4a34'), 2); q.poly([[x - dir * 3, y - 8], [x - dir * 6, y - 16], [x - dir * 12, y - 12], [x - dir * 9, y - 10], [x - dir * 11, y - 7]], hex('#a8503a')); q.poly([[x - dir * 10, y - 7], [x - dir * 4, y - 4], [x + dir * 5, y - 4], [x + dir * 9, y - 8], [x + dir * 7, y], [x - dir * 7, y]], (_, v) => (v < y - 3 ? hex('#b98050') : hex('#7d5234'))) }
    const strand = (q: Pixels, x: number, y: number, long: number, i: number, c: RGB = VINE[3]) => { for (let k = 0; k < long; k++) { const u = Math.round(x + Math.sin(k * 0.45 + i + step * 1.57) * (k / long) * 1.8); q.rect(u, y + k, k < long * 0.55 ? 2 : 1, 1, i % 2 ? c : VINE[1]); if (k % 4 === i % 4) q.rect(u + (k % 8 < 4 ? -1 : 1), y + k, 1, 1, leaf) } }
    /** An arm as thick as an oak, and a hand that hangs from it like a willow. */
    const arm = (q: Pixels, at: Pt[], dir: number, t: number) => {
      const [a, b, c] = at; limb(q, at, 17, shade(tangle(a[0], a[1] - 30, 11), t), 9)
      bar(q, [(b[0] + c[0] * 2) / 3, (b[1] + c[1] * 2) / 3], c, 11, lit(iron, t)); q.ellipse(c[0], c[1] + 2, 8, 5.5, shade(ball(VINE[3], c[0], c[1] + 2, 9, 7), t))
      for (const [u, v, l] of [[-6, 9, 0], [-2, 14, 1], [2.5, 15, 2], [6.5, 11, 3]]) { const x = c[0] + u * dir; limb(q, [[x * 0.9 + c[0] * 0.1, c[1] + 4], [x + dir * 1.4, c[1] + 4 + v * 0.5], [x + dir * 0.6 + w * 0.5, c[1] + 4 + v]], 4.6, lit(VINE[l % 2 ? 1 : 3], t), 2); q.line(x - 1, c[1] + 5, x + dir * 1.4 - 1, c[1] + 4 + v * 0.5, lit(moss, t)) }
    }
    const tufts = (q: Pixels, list: [number, number, number, number][]) => list.forEach(([x, y, u, v], i) => { bar(q, [x, y], [x + u + w * 0.5, y + v], 4, VINE[[1, 3, 5][i % 3]], 1.2) })
    if (side) {
      ship(p, 15 - s, -1); chain(p, [[18, foot - 4], [30, foot - 7], [40 - s * 6, foot - 8]])
      before(p, q => leg(q, cx - 2, cx + 2 - s * 9, s < 0 ? 3 : 0, 0.7)); before(p, q => arm(q, [[cx + 8, 32 + d], [cx + 24 - s * 2, 36 + d], [cx + 34 - s * 3, 52 + d]], 1, 0.72))
      before(p, q => leg(q, cx - 9, cx - 8 + s * 9, s > 0 ? 3 : 0, 1))
      before(p, q => { q.ellipse(cx - 9, 37 + d, 21, 22, tangle(cx + 8, 20 + d, 11)); tufts(q, [[cx - 22, 24 + d, -6, -5], [cx - 14, 18 + d, -5, -7], [cx - 5, 17 + d, -3, -8]]); for (let i = 0; i < 7; i++) strand(q, cx - 27 + i * 5, 48 + d + (i % 3) * 3, 11, i) })
      const hx = cx + 15, hy = 27 + d
      before(p, q => {
        for (let i = 0; i < 8; i++) strand(q, hx - 11 + i * 3, hy + 14 + (i % 2) * 3, 24 - Math.abs(i - 4) * 3, i)
        q.poly([[hx - 15, hy + 4], [hx + 13, hy + 8], [hx + 10, hy + 20], [hx + 3, hy + 29], [hx - 4, hy + 24], [hx - 11, hy + 17]], tangle(hx, hy - 10, 11)); q.ellipse(hx, hy, 17, 18, tangle(hx + 6, hy - 2, 7)); tufts(q, [[hx - 10, hy - 12, -7, -4], [hx - 5, hy - 15, -6, -6], [hx + 1, hy - 16, -3, -7], [hx + 7, hy - 15, 1, -6]])
        // The brow, the nose, and the lips, which go first.
        q.poly([[hx + 8, hy - 9], [hx + 18, hy - 7], [hx + 17, hy - 2], [hx + 21, hy + 5], [hx + 16, hy + 8], [hx + 8, hy + 6]], (x, y) => (x + y * 2 + 200) % 7 < 2 ? VINE[5] : VINE[3]); q.poly([[hx + 4, hy - 8], [hx + 18, hy - 8], [hx + 17, hy - 4], [hx + 6, hy - 4]], deep)
        q.ellipse(hx + 15, hy + 9.5, 6, 3, moss); q.ellipse(hx + 14, hy + 14.5 + d * 0.6, 5.6, 2.6, VINE[3]); q.rect(hx + 11, hy + 11, 10, 2 + d, deep); q.line(hx + 11, hy + 7, hx + 18, hy + 7, leaf)
      })
      p.rect(hx + 9, hy - 5, 6, 4, hex('#d8f0ee')); p.rect(hx + 12, hy - 5, 3, 3, hex('#4f8f96')); p.rect(hx + 13, hy - 4, 1, 1, INK)
      chain(p, [[hx + 3, hy + 17], [hx + 4 + w, hy + 27], [hx + 2 + w * 2, hy + 39]]); before(p, q => arm(q, [[cx - 10, 31 + d], [cx - 15 + s * 2, 46 + d], [cx - 8 + s * 5, 57 + d]], 1, 1.05)); return
    }
    before(p, q => { leg(q, X(-12), X(-13), s > 0 ? 3 : 0, back ? 0.8 : 1); leg(q, X(12), X(13), s < 0 ? 3 : 0, back ? 1 : 0.8) })
    const bulk = (q: Pixels) => { q.ellipse(cx, 37 + d, 30, 23, tangle(cx, 12 + d, 11)); q.ellipse(cx - 20, 31 + d, 13, 13, tangle(cx - 4, 16 + d, 11)); q.ellipse(cx + 20, 31 + d, 13, 13, shade(tangle(cx + 4, 16 + d, 11), 0.85)); for (let i = 0; i < 10; i++) strand(q, cx - 24 + i * 5, 53 + d + (i % 3) * 2, 11, i) }
    // One hand hangs; the other is held out, as if to see what is stuck to it.
    const low = (q: Pixels) => arm(q, [[X(-25), 33 + d], [X(-36), 44 + d], [X(-35), 52 + d - s * 2]], -e, back ? 0.85 : 1.05), high = (q: Pixels) => arm(q, [[X(25), 31 + d], [X(38), 35 + d], [X(36), 41 + d + s * 2]], e, back ? 1.05 : 0.9)
    if (back) {
      before(p, low); before(p, high); before(p, q => { q.ellipse(cx, 24 + d, 15, 17, tangle(cx, 30 + d, 7)); tufts(q, [[cx - 9, 12 + d, -5, -6], [cx - 3, 9 + d, -2, -6], [cx + 3, 9 + d, 2, -6], [cx + 9, 12 + d, 5, -6]]) })
      before(p, q => { bulk(q); q.ellipse(cx, 31 + d, 17, 13, tangle(cx, 10 + d, 12)); for (let i = 0; i < 7; i++) strand(q, cx - 15 + i * 5, 36 + d + (i % 2) * 4, 14, i + 2, VINE[5]) })
      chain(p, [[cx - 23, 24 + d], [cx - 6, 36 + d], [cx + 12, 46 + d], [cx + 24, 47 + d]]); chain(p, [[cx + 23, 25 + d], [cx + 5, 38 + d], [cx - 9 + w, 54 + d]]); before(p, q => ship(q, X(-29), e)); return
    }
    before(p, bulk); chain(p, [[28, 26 + d], [30, 44 + d], [34 + w, 60 + d]]); chain(p, [[72, 26 + d], [70, 44 + d], [64 + w, 56 + d]]); before(p, low); before(p, high)
    const hy = 28 + d
    before(p, q => {
      for (let i = 0; i < 11; i++) strand(q, cx - 16 + i * 3, hy + 14, 31 - Math.abs(i - 5) * 4, i)
      q.poly([[cx - 18, hy + 3], [cx + 18, hy + 3], [cx + 14, hy + 17], [cx + 6, hy + 26], [cx + 1, hy + 32], [cx - 5, hy + 26], [cx - 14, hy + 17]], tangle(cx, hy - 14, 11)); q.ellipse(cx, hy - 2, 19, 18, tangle(cx, hy + 4, 7)); tufts(q, [[cx - 14, hy - 12, -7, -4], [cx - 9, hy - 16, -5, -6], [cx - 3, hy - 18, -2, -6], [cx + 3, hy - 18, 2, -6], [cx + 9, hy - 16, 5, -6], [cx + 14, hy - 12, 7, -4]])
      q.poly([[cx - 14, hy - 8], [cx - 3, hy - 4], [cx + 3, hy - 4], [cx + 14, hy - 8], [cx + 13, hy], [cx - 13, hy]], deep); q.poly([[cx - 3, hy - 9], [cx + 3, hy - 9], [cx + 6, hy + 5], [cx - 6, hy + 5]], x => (x < cx - 1 ? VINE[5] : x < cx + 2 ? VINE[3] : VINE[1])); q.rect(cx - 4, hy + 4, 2, 1, deep); q.rect(cx + 2, hy + 4, 2, 1, deep)
      for (const u of [-1, 1]) q.ellipse(cx + u * 11, hy + 4, 5, 3.4, VINE[3])
      q.ellipse(cx, hy + 11, 9, 5.4, moss); q.line(cx - 6, hy + 7, cx + 5, hy + 7, leaf); q.ellipse(cx, hy + 11, 5.6, 2.4 + d * 0.7, deep); q.line(cx - 6, hy + 15, cx + 5, hy + 15, VINE[1])
    })
    for (const u of [-11, 5]) { p.rect(cx + u, hy - 5, 6, 4, hex('#d8f0ee')); p.rect(cx + u + 2, hy - 5, 3, 3, hex('#4f8f96')); p.rect(cx + u + 3, hy - 4, 1, 1, INK) }
    chain(p, [[cx - 9, hy + 18], [cx - 10 + w, hy + 29], [cx - 7 + w * 2, hy + 40]]); chain(p, [[cx + 8, hy + 19], [cx + 9 + w, hy + 32]]); before(p, q => ship(q, 21, 1))
  }, spark(p, view, step) {
    const side = view === 'side'
    for (let x = side ? 8 : 12; x < (side ? 82 : 88); x++) { const k = Math.sin(x * 0.55 + step * 1.57) + Math.sin(x * 0.23 - step * 1.57) * 0.8; if (k > -0.5) { p.set(x, 84, hex('#6fb4c0')); p.set(x, 83 - (k > 0.6 ? 1 : 0), WHITE); if (k > 0.6) p.set(x, 83, hex('#bfe6e2')); if (k > 1.3) p.set(x, 81, WHITE) } }
  } },

  /** Hunger, mostly: a gaunt grey giant whose head is only a round mouth, with a second and far larger one where the belly should be, glowing like an oven, and broken chains over all of it. */
  kroxaTitan: { w: 100, h: 98, body: 38, glow: 0.04, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = 50, foot = 96, s = legs(step), d = sink(step), w = [0, 1.5, 0, -1.5][step % 4], X = (u: number) => cx + e * u
    const skin = hex('#b3a6ac'), dim = hex('#7c6e7c'), night = hex('#3c3044'), pale = hex('#ddd2cc'), iron = hex('#4a4c60'), rag = hex('#3a3040')
    const hide: Fill = (x, y) => { const k = (Math.round(x * 0.7 + y + Math.sin(x * 0.5) * 2) % 11 + 11) % 11; return k < 1 ? dim : k === 5 ? pale : skin }
    const cuff = (q: Pixels, [x, y]: Pt, t: number) => { q.rect(x - 4, y - 3, 8, 5, lit(iron, t)); q.rect(x - 4, y - 3, 8, 1, lit(hex('#8f93a8'), t)) }
    const leg = (q: Pixels, x: number, x1: number, lift: number, t: number) => {
      const f = foot - lift, k: Pt = [(x + x1) / 2 + (side ? 5 : Math.sign(x - cx) * 3), 75 - lift]; limb(q, [[x, 58 + d], k], 9, shade(hide, t), 7); limb(q, [k, [x1, f - 4]], 6.4, shade(hide, t), 5); q.ellipse(k[0], k[1], 5.4, 5, shade(ball(skin, k[0], k[1], 5.4, 5), t)); q.ellipse(k[0] + 0.5, k[1] + 0.5, 2, 2, lit(dim, t)); q.line(k[0] - 2, k[1] + 6, x1 - 2, f - 5, lit(pale, t))
      const l = side ? x1 - 4 : x1 - 6; q.poly([[l + 2, f - 5], [l + 8, f - 5], [l + (side ? 15 : 12), f], [l, f]], lit(skin, t)); for (const u of side ? [8, 11] : [3, 6, 9]) q.rect(l + u, f - 2, 1, 2, lit(night, t))
    }
    const arm = (q: Pixels, a: Pt, b: Pt, c: Pt, grab: Pt[], t: number) => {
      limb(q, [a, b], 7, shade(hide, t), 5.4); limb(q, [b, c], 5.4, shade(hide, t), 4.6); q.ellipse(b[0], b[1], 3.6, 3.6, lit(skin, t)); q.line(a[0] - 2, a[1], b[0] - 2, b[1], lit(pale, t)); q.ellipse(c[0], c[1], 5, 4.4, shade(ball(skin, c[0], c[1], 5, 4.4), t))
      for (const [u, v] of grab) { const m: Pt = [c[0] + u * 0.6, c[1] + v * 0.5]; limb(q, [[c[0] + u * 0.25, c[1] + v * 0.2], m, [c[0] + u * 0.85, c[1] + v]], 3, lit(skin, t), 2); q.rect(c[0] + u * 0.85 - 1, c[1] + v, 2, 2, lit(night, t)) }
      cuff(q, [b[0] + (c[0] - b[0]) * 0.72, b[1] + (c[1] - b[1]) * 0.72], t)
    }
    /** A round mouth with teeth all the way about. */
    const maw = (q: Pixels, x: number, y: number, rx: number, ry: number, hot: number, n: number) => {
      q.ellipse(x, y, rx + 2, ry + 2, pale); q.ellipse(x + 0.5, y + 0.8, rx + 1.2, ry + 1.2, dim); q.ellipse(x, y, rx, ry, (a, b) => { const k = Math.hypot((a + 0.5 - x + rx * 0.35) / rx, (b + 0.5 - y - ry * 0.25) / ry); return hot && k < 0.34 ? hex('#ffb04a') : hot && k < 0.6 ? hex('#f0601e') : hot && k < 0.9 ? hex('#9c2c1c') : hex('#2a1420') })
      for (let i = 0; i < n; i++) { const a = (i / n) * 6.283 + 0.2, u = Math.cos(a), v = Math.sin(a); q.line(x + u * (rx - 0.6) - 0.5, y + v * (ry - 0.6) - 0.5, x + u * (rx - (rx > 8 ? 3.2 : 1.6)) - 0.5, y + v * (ry - (rx > 8 ? 3.2 : 1.6)) - 0.5, hex('#f6ecd8')) }
    }
    const ring = (q: Pixels, x: number, y: number) => { q.ellipse(x, y, 3.6, 4.4, hex('#8f93a8')); q.ellipse(x + 0.5, y + 0.5, 3, 3.8, iron); q.ellipse(x, y, 1.6, 2.4, INK) }
    const cloth = (q: Pixels, l: number, r: number) => q.poly([[l, 54 + d], [r, 54 + d], [r + 2, 65 + d], [r - 1 + s, 70 + d], [(l + r) / 2 + 3, 65 + d], [(l + r) / 2 + s, 73 + d], [(l + r) / 2 - 3, 66 + d], [l + 1 + s, 71 + d], [l - 2, 64 + d]], x => ((x - s + 200) % 5 < 1 ? lit(rag, 1.3) : rag))
    const chew = d * 1.5
    if (side) {
      before(p, q => arm(q, [cx + 6, 29 + d], [cx + 20 - s, 38 + d], [cx + 33 - s * 2, 31 + d], [[8, -6], [12, -1], [11, 5], [3, 8]], 0.74)); before(p, q => leg(q, cx - 4, cx - 4 - s * 9, s < 0 ? 3 : 0, 0.72)); before(p, q => leg(q, cx - 3, cx - 2 + s * 9, s > 0 ? 3 : 0, 1))
      before(p, q => cloth(q, cx - 11, cx + 6))
      before(p, q => { q.poly([[cx - 15, 33 + d], [cx - 12, 24 + d], [cx - 2, 20 + d], [cx + 9, 22 + d], [cx + 16, 29 + d], [cx + 17, 39 + d], [cx + 13, 50 + d], [cx + 5, 57 + d], [cx - 11, 57 + d], [cx - 12, 46 + d]], hide); for (let i = 0; i < 4; i++) { q.line(cx - 13 + i * 0.6, 32 + d + i * 5, cx - 3, 35 + d + i * 5, dim); q.rect(cx - 16 + i, 28 + d + i * 6, 3, 2, pale) } })
      before(p, q => maw(q, cx + 10, 40 + d, 7.5, 12 + chew, 1, 14))
      before(p, q => { limb(q, [[cx - 1, 24 + d], [cx + 5, 17 + d], [cx + 13, 12 + d]], 10, hide, 10); q.line(cx - 2, 19 + d, cx + 8, 9 + d, pale); maw(q, cx + 17, 11 + d, 4, 6.5 + d * 0.5, 0, 11) })
      chain(p, [[cx + 2, 18 + d], [cx - 7, 24 + d], [cx - 3, 36 + d], [cx + 2 + w, 52 + d]]); ring(p, cx + 2 + w, 56 + d); chain(p, [[cx + 5, 19 + d], [cx + 13, 27 + d]])
      before(p, q => arm(q, [cx - 7, 28 + d], [cx - 14 - s * 2, 46 + d], [cx - 2 - s * 6, 62 + d], [[-5, 8], [0, 10], [5, 9], [9, 3]], 1.05)); chain(p, [[cx - 7 - s * 5, 58 + d], [cx - 12 - s * 4, 68 + d], [cx - 11 + w, 78 + d]]); return
    }
    before(p, q => { leg(q, X(-7), X(-12), s > 0 ? 3 : 0, back ? 0.82 : 1); leg(q, X(7), X(12), s < 0 ? 3 : 0, back ? 1 : 0.82) }); before(p, q => cloth(q, cx - 10, cx + 10))
    // One arm flung out behind, the other feeling for something to eat.
    const far = (q: Pixels) => arm(q, [X(-17), 28 + d], [X(-31), 34 + d], [X(-39), 46 + d - s * 2], [[-e * 6, 7], [-e * 1, 10], [e * 4, 9], [e * 8, 4]], back ? 0.85 : 1), near = (q: Pixels) => arm(q, [X(17), 28 + d], [X(28), 44 + d], [X(34), 61 + d + s * 2], [[-e * 6, 7], [-e * 2, 11], [e * 3, 11], [e * 7, 7]], back ? 1 : 0.9)
    const loose = () => { chain(p, [[X(-36), 41 + d - s * 2], [X(-31), 50 + d], [X(-32) + w, 62 + d]]); chain(p, [[X(32), 56 + d + s * 2], [X(25), 64 + d], [X(25) + w, 76 + d]]) }
    const trunk = (q: Pixels) => { q.poly([[cx - 21, 29 + d], [cx - 17, 22 + d], [cx - 6, 20 + d], [cx + 6, 20 + d], [cx + 17, 22 + d], [cx + 21, 29 + d], [cx + 17, 41 + d], [cx + 13, 50 + d], [cx + 10, 58 + d], [cx - 10, 58 + d], [cx - 13, 50 + d], [cx - 17, 41 + d]], hide); q.poly([[cx + 12, 22 + d], [cx + 21, 29 + d], [cx + 17, 41 + d], [cx + 10, 58 + d], [cx + 7, 58 + d], [cx + 13, 41 + d]], dim) }
    if (back) {
      before(p, far); before(p, near); before(p, q => { limb(q, [[cx, 24 + d], [X(3), 17 + d], [X(8), 12 + d]], 10, hide, 12); q.ellipse(X(10), 10 + d, 6, 7, ball(skin, X(10), 10 + d, 6, 7)) }); before(p, trunk)
      for (let i = 0; i < 6; i++) { p.rect(cx - 2, 24 + d + i * 6, 4, 3, pale); p.rect(cx, 25 + d + i * 6, 2, 3, dim) } for (const u of [-1, 1]) for (let i = 0; i < 5; i++) p.line(cx + u * 4 - 0.5, 29 + d + i * 5, cx + u * (14 - i) - 0.5, 33 + d + i * 5, dim)
      for (const u of [-1, 1]) before(p, q => q.poly([[cx + u * 5, 27 + d], [cx + u * 15, 24 + d], [cx + u * 16, 31 + d], [cx + u * 8, 39 + d]], u < 0 ? skin : lit(skin, 0.82)))
      chain(p, [[cx - 17, 23 + d], [cx - 4, 34 + d], [cx + 9, 43 + d], [cx + 16, 41 + d]]); chain(p, [[cx + 16, 23 + d], [cx + 5, 30 + d], [cx - 6, 46 + d], [cx - 8 + w, 62 + d]]); ring(p, cx - 8 + w, 66 + d); loose(); return
    }
    before(p, far); before(p, near); before(p, trunk); for (const u of [-1, 1]) for (let i = 0; i < 3; i++) p.line(cx + u * 13 - 0.5, 34 + d + i * 6, cx + u * (17 - i * 1.6) - 0.5, 32 + d + i * 6, dim)
    before(p, q => maw(q, cx, 42 + d, 11, 12 + chew, 1, 20))
    before(p, q => { limb(q, [[cx, 24 + d], [cx + 3, 17 + d], [cx + 7, 12 + d]], 10, hide, 12); maw(q, cx + 9, 10 + d, 5.4, 6 + d * 0.5, 0, 13) })
    chain(p, [[cx - 17, 23 + d], [cx - 7, 27 + d], [cx + 5, 26 + d], [cx + 16, 23 + d]]); chain(p, [[cx - 14, 24 + d], [cx - 15, 38 + d], [cx - 11 + w, 56 + d]]); chain(p, [[cx + 15, 24 + d], [cx + 16, 40 + d], [cx + 15 + w, 58 + d]]); ring(p, cx + 15 + w, 62 + d); loose()
  }, spark(p, view, step) {
    if (view === 'back') return
    const x = view === 'side' ? 61 : 47, hot = [hex('#ffd06a'), hex('#ff8a2c')]
    for (let i = 0; i < 7; i++) { const k = (i * 5 + step * 4) % 16; p.set(x + Math.round(Math.sin(i * 2.3 + k * 0.4) * 5), 50 - k, hot[i % 2]) }
  } },

  /** The sun god as he would like to be painted: two golden horns of laurel, hair and beard in order, robes of saffron lined with the night sky and blown out behind him, and a spear whose head is a small sunrise. */
  heliodSunCrowned: { w: 96, h: 78, body: 43, glow: 0.12, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = side ? 46 : 48, foot = 76, s = legs(step), d = sink(step), w = [0, 2, 0, -2][step % 4], top = foot - 36 + d, hip = foot - 18, X = (u: number) => cx + e * u
    const robe = hex('#e8962a'), deep = hex('#b8641c'), sun = hex('#ffc454'), skin = hex('#c98a5e'), dark = hex('#8f5a3c'), locks = hex('#54363a'), grey = hex('#86686a'), beard = hex('#7a4c38'), gold = hex('#f2c84c'), shaft = hex('#b03a4e')
    const P = (q: Pixels, pts: Pt[], f: Fill) => q.poly(pts.map(([u, v]) => [X(u), v] as Pt), f)
    const fold = (k: number, lean = 0.4): Fill => (x, y) => { const v = ((Math.round(e * (x - cx) + y * lean) + k) % 8 + 80) % 8; return v < 1 ? deep : v === 3 || v === 4 ? sun : robe }
    /** The spear, from its butt to its point. */
    const spear = (q: Pixels, a: Pt, b: Pt) => {
      const n = Math.hypot(b[0] - a[0], b[1] - a[1]), u: Pt = [(b[0] - a[0]) / n, (b[1] - a[1]) / n], at = (k: number, o: number): Pt => [a[0] + u[0] * k - u[1] * o, a[1] + u[1] * k + u[0] * o], h = n - 23
      bar(q, a, at(h, 0), 2.6, shaft); bar(q, at(2, -0.6), at(h * 0.6, -0.6), 1, hex('#e87878')); for (const k of [h * 0.55, h - 7]) bar(q, at(k, 0), at(k + 4, 0), 4.4, gold)
      q.poly([at(h - 2, -2), at(h + 3, -7), at(h + 1, -2)], gold); q.poly([at(h - 2, 2), at(h + 3, 7), at(h + 1, 2)], gold); q.poly([at(h, 0), at(h + 7, -7.5), at(n, 0), at(h + 7, 7.5)], gold); q.poly([at(h + 3, 0), at(h + 8, -4.4), at(n - 5, 0), at(h + 8, 4.4)], hex('#fff3b8')); bar(q, at(h + 3, 0), at(n - 5, 0), 1.2, hex('#ffb52e'))
    }
    const horn = (q: Pixels, x: number, y: number, dir: number, t: number) => { limb(q, [[x, y], [x + dir * 4, y - 3], [x + dir * 5.5, y - 7], [x + dir * 4, y - 11], [x + dir * 6, y - 15]], 3, lit(gold, t), 1); q.line(x + dir * 2 - 0.5, y - 2, x + dir * 4 - 0.5, y - 5, lit(hex('#fff0a8'), t)) }
    const shoe = (q: Pixels, x: number, lift: number, t: number) => { const f = foot - lift, l = side ? x - 3 : x - 4; q.rect(l + 1, f - 5, 5, 4, lit(skin, t)); q.rect(l, f - 2, side ? 9 : 7, 2, lit(skin, t)); q.rect(l, f, side ? 9 : 7, 1, hex('#7a4a28')); q.rect(l + 1, f - 3, 5, 1, gold) }
    if (side) {
      // All that cloth goes where the wind takes it.
      p.poly([[cx - 2, top + 4], [cx - 14, top + 9 + w], [cx - 27, top + 11 - w], [cx - 39, top + 20 + w], [cx - 33, top + 23 + w], [cx - 41, foot - 8 + w * 0.5], [cx - 24, foot - 6 - w * 0.5], [cx - 8, foot - 3], [cx + 2, foot - 6]], fold(0, 1)); before(p, q => q.poly([[cx - 2, top + 3], [cx - 12, top + 4 + w], [cx - 22, top + 8 - w], [cx - 32, top + 7 + w], [cx - 27, top + 15], [cx - 16, top + 18 + w], [cx - 3, top + 18]], nyx))
      shoe(p, cx - 1 - s * 5, s < 0 ? 2 : 0, 0.78); shoe(p, cx + 1 + s * 5, s > 0 ? 2 : 0, 1)
      before(p, q => { limb(q, [[cx + 3, top + 6], [cx + 10, top + 13], [cx + 17, top + 15]], 5, lit(skin, 0.82), 4) })
      before(p, q => { q.poly([[cx - 7, top + 1], [cx + 5, top], [cx + 8, top + 7], [cx + 6, hip - 2], [cx + 10 + s, foot - 4], [cx - 10 + s, foot - 3], [cx - 7, hip - 2]], fold(2, 0.2)); q.poly([[cx - 7, hip - 4], [cx + 7, hip - 6], [cx + 7, hip - 1], [cx - 7, hip + 1]], nyx) })
      const hx = cx + 2, hy = top - 8
      before(p, q => {
        q.poly([[hx - 4, hy - 9], [hx + 4, hy - 9], [hx + 3, hy], [hx, hy + 6], [hx - 3, hy + 15], [hx - 11, hy + 16], [hx - 8, hy]], (x, y) => ((x - hx + Math.round(y * 0.3) + 90) % 4 < 1 ? grey : locks)); q.poly([[hx, hy - 6], [hx + 7, hy - 6], [hx + 8, hy - 1], [hx + 10, hy + 2], [hx + 8, hy + 4], [hx + 7, hy + 8], [hx, hy + 6]], skin); q.rect(hx - 1, hy - 1, 2, 3, dark)
        q.poly([[hx, hy + 3], [hx + 9, hy + 4], [hx + 9, hy + 8], [hx + 5, hy + 11], [hx, hy + 8]], beard); q.rect(hx + 5, hy + 5, 4, 1, hex('#8c4a40')); q.rect(hx + 3, hy - 4, 5, 2, locks); q.rect(hx + 5, hy - 2, 2, 2, WHITE); q.rect(hx + 6, hy - 2, 1, 2, INK); q.line(hx - 6, hy - 5, hx + 7, hy - 7, gold, 1)
      })
      before(p, q => horn(q, hx + 3, hy - 7, 1, 0.85)); before(p, q => horn(q, hx - 2, hy - 7, -1, 1)); before(p, q => spear(q, [cx - 12, top + 4 - s], [cx + 45, foot - 8 + s]))
      before(p, q => { limb(q, [[cx - 2, top + 5], [cx - 4, top + 13]], 7.5, robe, 6.5); q.rect(cx - 7, top + 13, 7, 2, hex('#54309c')); limb(q, [[cx - 3, top + 15], [cx + 3, top + 14 - s * 0.4]], 4.6, skin, 4.2); q.ellipse(cx + 5, top + 12.5 - s * 0.6, 3, 3, skin); q.ellipse(cx + 17, top + 18, 3, 3, lit(skin, 0.85)) }); return
    }
    const cape = (q: Pixels) => { P(q, [[3, top + 4], [16, top + 9], [27, top + 14 + w], [41, top + 12 - w], [37, top + 22 - w], [42, foot - 13 + w], [30, foot - 8 - w * 0.5], [14, foot - 4], [-2, foot - 5]], fold(0, -0.9)) }, lining = (q: Pixels) => P(q, [[5, top + 2], [15, top + 4], [26, top + 7 + w], [37, top + 4 - w], [31, top + 14], [20, top + 19 + w], [7, top + 18]], nyx)
    const hy = top - 8, butt: Pt = [X(-27), top - 2 - s], tip: Pt = [X(36), foot - 5 + s]
    if (!back) { cape(p); before(p, lining) } else before(p, q => spear(q, butt, tip))
    shoe(p, cx - 5, s > 0 ? 2 : 0, back ? 0.8 : 1); shoe(p, cx + 6, s < 0 ? 2 : 0, back ? 1 : 0.8)
    before(p, q => { P(q, [[-9, top + 1], [9, top + 1], [8, hip - 3], [13, foot - 4], [-14, foot - 3], [-8, hip - 3]], fold(3, 0.15)) })
    if (back) {
      for (const [a, b, c] of [[[-9, top + 5], [-14, top + 12], [-12, top + 8]], [[9, top + 5], [14, top + 13], [11, top + 15]]] as [Pt, Pt, Pt][]) before(p, q => { limb(q, [[X(b[0]), b[1]], [X(c[0]), c[1]]], 4.6, skin); limb(q, [[X(a[0]), a[1]], [X(b[0]), b[1]]], 7.6, robe, 6.4) })
      before(p, cape); before(p, lining); before(p, q => P(q, [[-10, top + 1], [10, top + 1], [14, top + 8], [10, hip + 2], [5, foot - 9 + w * 0.5], [-10, foot - 7], [-10, hip]], fold(5, 0.3)))
      before(p, q => { q.ellipse(cx, hy, 9, 9, locks); q.poly([[cx - 9, hy], [cx + 9, hy], [cx + 10 + s * 0.5, hy + 13], [cx + 4, hy + 17], [cx - 4, hy + 17], [cx - 10 + s * 0.5, hy + 13]], (x, y) => ((x - cx + Math.round(Math.sin(y * 0.5)) + 90) % 4 < 1 ? grey : y > hy + 11 && (x * 7 + y * 5) % 11 === 0 ? hex('#a98cff') : locks)); q.rect(cx - 8, hy - 4, 16, 2, gold) }); before(p, q => { horn(q, cx - 5, hy - 7, -1, 1); horn(q, cx + 5, hy - 7, 1, 0.9) }); return
    }
    p.poly([[cx - 4, top], [cx + 4, top], [cx + 1, top + 6]], skin); before(p, q => P(q, [[-9, top + 1], [-4, top + 1], [8, hip - 7], [9, hip - 1], [4, hip], [-9, top + 9]], fold(1, -0.8))); p.poly([[cx - 8, hip - 5], [cx + 1, hip - 2], [cx + 8, hip - 3], [cx + 8, hip], [cx, hip + 2], [cx - 8, hip]], nyx)
    before(p, q => { limb(q, [[X(13), top + 13], [X(7), top + 16]], 4.6, skin, 4.4); q.ellipse(X(5), top + 16, 3, 3, skin); q.rect(X(8), top + 13, 2, 6, gold); limb(q, [[X(9), top + 5], [X(13), top + 12]], 7.6, robe, 6.6) })
    before(p, q => spear(q, butt, tip)); before(p, q => { limb(q, [[X(-9), top + 5], [X(-15), top + 13]], 7.6, robe, 6.6); q.poly([[cx - 19, top + 12], [cx - 11, top + 15], [cx - 13, top + 24 + w], [cx - 19, top + 21]], nyx); limb(q, [[X(-15), top + 13], [X(-15), top + 7 - s * 0.6]], 4.6, skin, 4.2); q.ellipse(X(-15), top + 6 - s * 0.6, 3.2, 3, skin); q.rect(X(-16), top + 5 - s * 0.6, 3, 1, dark) })
    before(p, q => {
      q.ellipse(cx, hy - 1, 9.5, 9, locks); q.poly([[cx - 9, hy - 2], [cx + 9, hy - 2], [cx + 12 + s * 0.5, hy + 13], [cx + 6, hy + 14], [cx + 5, hy + 7], [cx - 5, hy + 7], [cx - 6, hy + 14], [cx - 12 + s * 0.5, hy + 13]], (x, y) => ((x - cx + Math.round(y * 0.3) + 90) % 4 < 1 ? grey : locks))
      q.poly([[cx - 6, hy - 6], [cx + 6, hy - 6], [cx + 6, hy + 5], [cx + 3, hy + 9], [cx - 3, hy + 9], [cx - 6, hy + 5]], slab(skin, cx - 6, 12)); q.poly([[cx - 6, hy + 2], [cx - 3, hy + 4], [cx + 3, hy + 4], [cx + 6, hy + 2], [cx + 5, hy + 8], [cx + 2, hy + 11], [cx - 2, hy + 11], [cx - 5, hy + 8]], beard); q.rect(cx - 2, hy + 6, 4, 1, hex('#a8604e')); q.rect(cx - 1, hy, 2, 4, dark); q.rect(cx - 1, hy - 1, 1, 4, lit(skin, 1.3))
      for (const u of [-5, 2]) { q.rect(cx + u, hy - 1, 3, 2, WHITE); q.rect(cx + u + 1, hy - 1, 1, 2, INK) } q.line(cx - 6, hy - 4, cx - 2, hy - 2, locks); q.line(cx + 5, hy - 4, cx + 1, hy - 2, locks); q.line(cx - 8, hy - 5, cx - 4, hy - 7, gold, 2); q.line(cx + 3, hy - 7, cx + 7, hy - 5, gold, 2); q.rect(cx - 4, hy - 7, 8, 2, gold); q.rect(cx - 1, hy - 8, 2, 3, hex('#fff0a8'))
    })
    before(p, q => { horn(q, cx - 5, hy - 7, -1, 1); horn(q, cx + 5, hy - 7, 1, 0.9) })
  }, spark(p, view, step) {
    const s = legs(step), back = view === 'back', x = view === 'side' ? 80 : back ? 14 : 74, y = (back ? 70 : 62) + s, r = (step % 2 ? 5 : 3) - (back ? 2 : 0)
    for (let i = -r; i <= r; i++) { p.set(x + i, y, WHITE); p.set(x, y + i, WHITE) } if (!back) p.rect(x - 1, y - 1, 3, 3, WHITE)
  } },

  /** She lives deep down and sees everything in a pearl: blue scales over a pale throat, blind eyes of mother-of-pearl, coral for antlers, a conch over one ear, and a great yellow fin behind her like a sail with spines. */
  thassasOracle: { w: 80, h: 72, body: 41, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = side ? 43 : 40, foot = 70, s = legs(step), d = sink(step), w = [0, 1.5, 0, -1.5][step % 4], top = foot - 32 + d, hip = foot - 16, X = (u: number) => cx + e * u
    const scale = hex('#3f86b0'), deep = hex('#235a8c'), pale = hex('#a9cfa8'), cream = hex('#dfe6b0'), web = hex('#d0a23e'), webdim = hex('#a87c30'), coral = hex('#cfc84e'), shell = hex('#b87e5a'), pink = hex('#dc92a4'), kelp = hex('#2f7050'), dark = hex('#1b4a42'), mauve = hex('#b9a0b4'), pearl = hex('#eee4ff')
    const scales: Fill = (x, y) => ((x + (Math.floor(y / 2) % 2) * 2 + 80) % 4 === 0 && y % 2 === 0 ? deep : (x * 3 + y * 7) % 19 === 0 ? pale : scale)
    /** A fin: skin between spines that run out past it. */
    const fin = (q: Pixels, [x, y]: Pt, tips: Pt[], f: RGB, g: RGB, spine: RGB) => {
      for (let i = 0; i + 1 < tips.length; i++) { const a = tips[i], b = tips[i + 1]; q.poly([[x, y], [x + a[0] * 0.86, y + a[1] * 0.86], [x + (a[0] + b[0]) * 0.36, y + (a[1] + b[1]) * 0.36], [x + b[0] * 0.86, y + b[1] * 0.86]], (u, v) => ((u * 2 + v * 3 + 300) % 9 < 2 ? g : f)) }
      for (const a of tips) bar(q, [x, y], [x + a[0], y + a[1]], 2.4, spine, 1)
    }
    const drop = (q: Pixels, x: number, y: number, r: number) => { q.ellipse(x, y, r, r, hex('#bfa6e0')); q.ellipse(x - 0.4, y - 0.4, r * 0.75, r * 0.75, pearl); q.rect(x - 1, y - 1.5, 1, 1, WHITE) }
    const leg = (q: Pixels, x: number, x1: number, lift: number, t: number) => { const f = foot - lift; limb(q, [[x, hip], [(x + x1) / 2 + (side ? 1.5 : 0), hip + 6], [x1, f - 4]], 6, shade(scales, t), 4); const l = side ? x1 - 3 : x1 - 5; q.poly([[l + 2, f - 4], [l + 7, f - 4], [l + (side ? 12 : 10), f], [l - 1, f]], lit(pale, t)); for (const u of [2, 5, 8]) q.line(l + u, f - 2, l + u, f, lit(deep, t)) }
    const weed = (q: Pixels, list: [number, number, number][]) => list.forEach(([x, y, l], i) => { for (let k = 0; k < l; k++) q.rect(Math.round(x + Math.sin(k * 0.5 + i * 1.7 + step * 1.57) * 1.3), y + k, k > l - 3 ? 2 : 3 + ((k + i) % 4 < 2 ? 1 : 0), 1, (k + i * 2) % 5 === 0 ? lit(kelp, 1.3) : i % 2 ? dark : kelp) })
    const antler = (q: Pixels, x: number, y: number, dir: number, t: number) => { limb(q, [[x, y], [x + dir * 2, y - 6], [x + dir * 2, y - 11]], 3, lit(coral, t), 2.4); limb(q, [[x + dir * 1.5, y - 6], [x + dir * 6, y - 9], [x + dir * 7, y - 13]], 2.4, lit(coral, t), 1.8); q.line(x + dir * 2 - 1, y - 11, x + dir - 1, y - 14, lit(coral, t), 2); q.rect(x + dir * 2 - 1, y - 5, 1, 3, lit(hex('#f4f0a0'), t)) }
    // A conch, from its wide end to its point, with knobs.
    const conch = (q: Pixels, x: number, y: number, dir: number) => { for (let i = 0; i < 5; i++) { const r = 4.8 - i * 0.85, u = x + dir * i * 3; q.ellipse(u, y - i * 0.7, 2.6, r, i % 2 ? shell : lit(shell, 1.35)); q.rect(u - 0.5, y - i * 0.7 - r - 1, 2, 2, hex('#e8c8a0')) } }
    const scallop = (q: Pixels, x: number, y: number, t: number) => { q.ellipse(x, y, 6, 5, lit(mauve, t)); for (const u of [-4, -1, 2, 5]) q.line(x + u * 0.4 - 0.5, y - 4, x + u - 0.5, y + 4, lit(hex('#7c6880'), t)); q.line(x - 4, y - 3, x + 2, y - 4, lit(hex('#eedce4'), t)) }
    const arm = (q: Pixels, at: Pt[], t: number) => { limb(q, at, 5, shade(scales, t), 3.8); const [, b, c] = at; q.poly([[b[0] - e * 1, b[1] - 1], [b[0] + e * 5, b[1] + 5], [b[0] - e * 1, b[1] + 3]], lit(pink, t)); q.ellipse(c[0], c[1], 2.8, 2.6, lit(pale, t)); const m: Pt = [b[0] + (c[0] - b[0]) * 0.55, b[1] + (c[1] - b[1]) * 0.55]; q.rect(m[0] - 3, m[1] - 1, 6, 3, lit(shell, t)) }
    const sail: Pt[] = [[-10, -19], [-20, -18 + w], [-27, -12 + w], [-30, -3 + w], [-27, 7 + w], [-20, 14 + w]]
    if (side) {
      const hx = cx + 1, hy = top - 8
      fin(p, [hx - 2, hy + 2], sail, web, webdim, deep)
      before(p, q => weed(q, [[cx - 20, top + 9, 17], [cx - 16, top + 6, 23], [cx - 12, top + 4, 26], [cx - 8, top + 4, 27]]))
      before(p, q => leg(q, cx - 2, cx - 2 - s * 5, s < 0 ? 2 : 0, 0.74)); before(p, q => leg(q, cx - 1, cx - 1 + s * 5, s > 0 ? 2 : 0, 1))
      before(p, q => { arm(q, [[cx + 4, top + 5], [cx + 15, top + 9], [cx + 15, top - 3 - s]], 0.9); for (const u of [-2, 1]) q.line(cx + 15 + u, top - 5 - s, cx + 15 + u * 1.5, top - 9 - s, pale, 2) }); drop(p, cx + 15, top - 11 - s, 3.3)
      before(p, q => { q.poly([[cx - 6, top + 1], [cx + 3, top], [cx + 6, top + 6], [cx + 4, hip + 1], [cx - 6, hip + 1]], scales); q.poly([[cx + 1, top], [cx + 4, top], [cx + 6, top + 6], [cx + 4, hip], [cx + 1, hip]], (_, y) => (y % 3 === 0 ? pale : cream)) }); before(p, q => weed(q, [[cx - 7, hip - 3, 11], [cx - 3, hip - 3, 9], [cx + 1, hip - 3, 10]]))
      before(p, q => { q.ellipse(hx, hy, 8, 8.5, scales); q.poly([[hx + 1, hy - 6], [hx + 7, hy - 5], [hx + 8, hy], [hx + 11, hy + 3], [hx + 8, hy + 4], [hx + 9, hy + 6], [hx + 6, hy + 9], [hx - 2, hy + 9], [hx - 1, hy + 3]], pale); q.poly([[hx + 1, hy + 5], [hx + 8, hy + 6], [hx + 6, hy + 9], [hx - 2, hy + 9]], cream); q.rect(hx + 7, hy + 5, 3, 1, hex('#8c5a78')); q.ellipse(hx + 5, hy, 3, 2.6, deep); q.ellipse(hx + 5.5, hy, 2.2, 2, pearl); q.rect(hx + 6, hy, 1, 2, hex('#a9a0e0')); q.rect(hx + 5, hy - 1, 1, 1, WHITE); q.rect(hx + 2, hy - 6, 5, 2, deep) })
      before(p, q => fin(q, [hx - 2, hy + 5], [[-16, -5 + w * 0.6], [-19, 2 + w * 0.6], [-15, 9 + w * 0.6]], pink, hex('#b0708c'), deep)); before(p, q => { antler(q, hx + 4, hy - 7, 1, 0.84) }); before(p, q => antler(q, hx - 1, hy - 7, -1, 1)); before(p, q => conch(q, hx - 3, hy - 3, -1)); before(p, q => scallop(q, cx - 3, top + 4, 1))
      before(p, q => arm(q, [[cx - 3, top + 7], [cx - 2, top + 15], [cx + 9, top + 13 + s * 0.6]], 1.08)); for (const [u, v] of [[8, 9], [11, 10], [10, 7]]) drop(p, cx + u, top + v + s * 0.6, 1.9); return
    }
    const hy = top - 8, sails = () => { for (const u of [-1, 1]) fin(p, [cx + u * 2, hy + 3], sail.map(([a, b]) => [-u * a, b] as Pt), u < 0 ? web : lit(web, 0.9), webdim, deep) }
    const up = (q: Pixels) => { arm(q, [[X(8), top + 5], [X(19), top + 11], [X(17), top - 1 - s]], back ? 1 : 0.92); for (const u of [-2, 1]) q.line(X(17) + u, top - 3 - s, X(17) + u * 1.5, top - 7 - s, pale, 2) }
    const cupped = (q: Pixels) => arm(q, [[X(-8), top + 5], [X(-13), top + 13], [X(-5), top + 15 + s * 0.6]], back ? 0.9 : 1)
    if (back) {
      before(p, q => { leg(q, cx - 4, cx - 5, s > 0 ? 2 : 0, 0.85); leg(q, cx + 4, cx + 5, s < 0 ? 2 : 0, 1) }); before(p, up); drop(p, X(17), top - 9 - s, 3.3); before(p, cupped); p.poly([[cx - 8, top], [cx + 8, top], [cx + 6, hip + 1], [cx - 6, hip + 1]], scales)
      before(p, q => antler(q, cx - 4, hy - 7, -1, 1)); before(p, q => antler(q, cx + 4, hy - 7, 1, 0.9)); before(p, q => q.ellipse(cx, hy, 9, 9, scales)); before(p, q => conch(q, X(-8), hy - 2, -e))
      sails(); before(p, q => { scallop(q, cx - 11, top + 3, 1); scallop(q, cx + 11, top + 3, 0.88) }); for (let i = 0; i < 5; i++) { p.rect(cx - 1, hy - 7 + i * 4, 3, 2, pale) } before(p, q => weed(q, [[cx - 12, top + 2, 22], [cx - 8, top, 26], [cx - 4, top - 1, 28], [cx, top - 1, 27], [cx + 4, top, 26], [cx + 8, top + 2, 22]])); return
    }
    sails(); weed(p, [[cx - 13, top + 4, 20], [cx - 10, top + 2, 25], [cx + 7, top + 2, 25], [cx + 10, top + 4, 20]]); before(p, q => { leg(q, cx - 4, cx - 5, s > 0 ? 2 : 0, 1); leg(q, cx + 4, cx + 5, s < 0 ? 2 : 0, 0.85) })
    before(p, q => { q.poly([[cx - 8, top], [cx + 8, top], [cx + 6, hip + 1], [cx - 6, hip + 1]], scales); q.poly([[cx - 4, top], [cx + 4, top], [cx + 3, hip], [cx - 3, hip]], (_, y) => (y % 3 === 0 ? pale : cream)) }); before(p, q => weed(q, [[cx - 8, hip - 3, 10], [cx - 4, hip - 2, 8], [cx, hip - 2, 9], [cx + 4, hip - 3, 10]]))
    before(p, up); before(p, q => { scallop(q, cx - 10, top + 3, 1); scallop(q, cx + 10, top + 3, 0.88) }); before(p, cupped); for (const [u, v] of [[-7, 11], [-3, 12], [-5, 9]]) drop(p, X(u), top + v + s * 0.6, 1.9)
    for (const u of [-1, 1]) before(p, q => fin(q, [cx + u * 6, hy + 4], [[u * 12, -5 + w * 0.5], [u * 14, 2 + w * 0.5], [u * 10, 8 + w * 0.5]], pink, hex('#b0708c'), deep))
    before(p, q => {
      q.ellipse(cx, hy, 9.5, 9, scales); q.poly([[cx - 7, hy - 2], [cx - 3, hy - 4], [cx + 3, hy - 4], [cx + 7, hy - 2], [cx + 6, hy + 5], [cx + 2, hy + 9], [cx - 2, hy + 9], [cx - 6, hy + 5]], pale); q.poly([[cx - 4, hy + 5], [cx + 4, hy + 5], [cx + 2, hy + 9], [cx - 2, hy + 9]], cream); for (const u of [-3, 0, 3]) q.rect(cx + u - 1, hy - 7 + Math.abs(u) * 0.4, 2, 2, lit(scale, 1.5))
      for (const u of [-1, 1]) { const x = cx + u * 4; q.ellipse(x, hy + 0.5, 3.2, 2.8, deep); q.ellipse(x, hy + 0.5, 2.4, 2.1, pearl); q.rect(x - 1, hy, 2, 2, hex('#a9a0e0')); q.rect(x - 1, hy - 1, 1, 1, WHITE) } q.rect(cx - 1, hy + 3, 2, 1, lit(deep, 1.3)); q.rect(cx - 2, hy + 6, 4, 1, hex('#8c5a78'))
    })
    before(p, q => antler(q, cx - 4, hy - 7, -1, 1)); before(p, q => antler(q, cx + 4, hy - 7, 1, 0.9)); before(p, q => conch(q, cx - 11, hy - 5, -1)); drop(p, X(17), top - 9 - s, 3.3)
  }, spark(p, view, step) {
    const x = view === 'side' ? 58 : view === 'front' ? 57 : 23, y = 29 + sink(step) - legs(step), r = 5 + (step % 2)
    for (const [u, v] of [[0, -r], [r, 0], [-r, 0], [r - 2, -r + 2], [2 - r, 2 - r]]) p.set(x + u, y + v, hex('#f4ecff'))
  } },

  /** A hero who was good with a hammer and is better with an axe: a helm with a great golden crest, a golden breastplate, a red cloth over one shoulder, stars in his skin, and a double axe straight from the coals. */
  anaxHardened: { w: 92, h: 78, body: 42, glow: 0.05, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = side ? 42 : 46, foot = 76, s = legs(step), d = sink(step), w = [0, 2, 0, -2][step % 4], top = foot - 35 + d, hip = foot - 17, X = (u: number) => cx + e * u
    const gold = hex('#dca03c'), bright = hex('#ffe08a'), dim = hex('#8f5a22'), red = hex('#c42a24'), wine = hex('#7c1620'), flesh = hex('#8a6a7c'), dusk = hex('#54309c'), linen = hex('#dde8f6'), blue = hex('#9ab6dc')
    const P = (q: Pixels, pts: Pt[], f: Fill) => q.poly(pts.map(([u, v]) => [X(u), v] as Pt), f)
    const skin: Fill = (x, y) => { const h = (((x * 37 + y * 91 + x * y * 13) % 31) + 31) % 31; return h === 0 ? WHITE : h === 1 ? hex('#f0a0f0') : h < 9 ? dusk : flesh }
    const cloth: Fill = (x, y) => { const k = ((Math.round(x * e + y * 1.3) % 7) + 7) % 7; return k < 2 ? wine : k === 4 ? hex('#e8503c') : red }
    const leg = (q: Pixels, x: number, x1: number, lift: number, t: number) => { const f = foot - lift, k: Pt = [(x + x1) / 2 + (side ? 2 : 0), hip + 8]; limb(q, [[x, hip - 1], k], 7.6, shade(skin, t), 6.4); limb(q, [k, [x1, f - 4]], 6.4, shade(ball(gold, x1, hip + 9, 5, 9), t), 5); q.ellipse(k[0], k[1], 3.2, 2.6, lit(bright, t)); const l = side ? x1 - 3 : x1 - 4; q.rect(l, f - 3, side ? 9 : 8, 3, lit(flesh, t)); q.rect(l, f, side ? 9 : 8, 1, lit(dim, t)); q.rect(l + 2, f - 3, 2, 3, lit(gold, t)) }
    const skirt = (q: Pixels, l: number, r: number) => { const y0 = hip - 6 + d, y1 = hip + 3 + d; q.poly([[l, y0], [r, y0], [r + 3, y1], [l - 3 - (side ? s : 0), y1]], (x, y) => { const u = (((x - l + 40) % 8) + 8) % 8, v = y - y0 - 5; return Math.abs(u - 3.5) + Math.abs(v) * 0.8 < 2.6 ? gold : y > y1 - 2 || u < 1 ? blue : linen }); q.rect(l, y0 - 1, r - l, 2, dim) }
    const arm = (q: Pixels, a: Pt, b: Pt, c: Pt, t: number) => {
      limb(q, [a, b, c], 6.6, shade(skin, t), 5); const m: Pt = [b[0] + (c[0] - b[0]) * 0.15, b[1] + (c[1] - b[1]) * 0.15], n: Pt = [b[0] + (c[0] - b[0]) * 0.78, b[1] + (c[1] - b[1]) * 0.78]; bar(q, m, n, 6.6, lit(gold, t)); bar(q, [m[0] - 1, m[1] - 1], [n[0] - 1, n[1] - 1], 1.4, lit(bright, t)); q.poly([[m[0] - 3, m[1]], [m[0] - Math.sign(c[0] - b[0] || 1) * 4, m[1] - 7], [m[0] + 3, m[1] - 1]], lit(gold, t)); q.ellipse(c[0], c[1], 3.2, 3.2, lit(flesh, t * 1.1))
    }
    const pauldron = (q: Pixels, x: number, y: number, t: number) => { q.ellipse(x, y, 5.6, 5, shade(ball(gold, x, y, 5.6, 5), t)); q.line(x - 4, y, x + 3, y, lit(dim, t)); q.line(x - 4, y + 2, x + 3, y + 2, lit(dim, t)) }
    /** The axe, by its butt and its top: two square blades of glowing iron with curls cut in them. */
    const axe = (q: Pixels, a: Pt, b: Pt) => {
      const n = Math.hypot(b[0] - a[0], b[1] - a[1]), u: Pt = [(b[0] - a[0]) / n, (b[1] - a[1]) / n], at = (k: number, o: number): Pt => [a[0] + u[0] * k - u[1] * o, a[1] + u[1] * k + u[0] * o]
      for (const o of [-1, 1]) {
        const face: Fill = (x, y) => { const k = (x - a[0]) * u[0] + (y - a[1]) * u[1] - n + 5, v = Math.abs((y - a[1]) * u[0] - (x - a[0]) * u[1]); return v > 13 ? hex('#ffb04a') : Math.abs(k) < 1.4 && v < 9 ? hex('#ffe27a') : Math.abs(k) < 2.6 && v < 10 ? hex('#ff7a2a') : Math.abs(Math.hypot(Math.abs(k) - 5, v - 9) - 2.4) < 0.7 ? hex('#5c0f14') : hex('#c8281c') }
        q.poly([at(n - 8, o), at(n - 13, o * 9), at(n - 15, o * 15), at(n + 5, o * 15), at(n + 3, o * 9), at(n - 2, o)], face)
      }
      bar(q, a, b, 3.2, hex('#a8482c')); bar(q, [a[0] - 0.7, a[1] - 0.7], [b[0] - 0.7, b[1] - 0.7], 1, gold); q.ellipse(a[0], a[1], 2.4, 2.4, gold); q.poly([at(n - 1, -2), at(n + 5, 0), at(n - 1, 2)], gold); bar(q, at(n - 10, 0), at(n - 1, 0), 4.6, gold)
    }
    // Openwork: dark curls in the gold.
    const crest = (x0: number, y0: number, r0: number, r1: number): Fill => (x, y) => { const r = Math.hypot(x - x0, y - y0), a = Math.atan2(y - y0, x - x0); return r > r1 - 1.6 ? bright : r < r0 + 1.4 ? gold : Math.abs(r - (r0 + r1) / 2) < 3 && Math.sin(a * 13 - r * 0.5) > 0.1 ? hex('#4a2c1c') : gold }
    const fan = (q: Pixels, x: number, y: number, r0: number, r1: number, a0: number, a1: number, wide = 1) => { const f = crest(x, y, r0, r1), pts: Pt[] = []; for (let i = 0; i <= 12; i++) { const a = a0 + ((a1 - a0) * i) / 12; pts.push([x + Math.cos(a) * r1 * wide, y + Math.sin(a) * r1]) } for (let i = 12; i >= 0; i--) { const a = a0 + ((a1 - a0) * i) / 12; pts.push([x + Math.cos(a) * r0 * wide, y + Math.sin(a) * r0]) } q.poly(pts, f) }
    const hy = top - 9
    if (side) {
      before(p, q => q.poly([[cx - 3, hip - 7], [cx - 14, hip - 5 + w], [cx - 25, hip - 7 - w], [cx - 34, hip - 1 + w], [cx - 24, hip + 2], [cx - 12, hip + 3 + w], [cx - 2, hip]], cloth))
      before(p, q => leg(q, cx - 2, cx - 3 - s * 7, s < 0 ? 2 : 0, 0.72)); before(p, q => axe(q, [cx + 14, top + 24 + s], [cx + 29, top - 5 + s])); before(p, q => leg(q, cx, cx + 1 + s * 7, s > 0 ? 2 : 0, 1)); before(p, q => skirt(q, cx - 7, cx + 6))
      before(p, q => { q.poly([[cx - 7, top + 1], [cx + 5, top], [cx + 9, top + 6], [cx + 6, hip - 5], [cx - 6, hip - 5]], slab(gold, cx - 7, 16)); q.line(cx + 2, top + 8, cx + 8, top + 7, dim); q.poly([[cx - 2, top], [cx + 6, top], [cx + 8, top + 6], [cx + 1, top + 13], [cx - 7, hip - 4], [cx - 7, top + 13], [cx - 2, top + 7]], cloth) })
      const hx = cx + 3
      before(p, q => fan(q, hx - 2, hy + 1, 8, 17, -4.0, -0.75))
      before(p, q => {
        q.ellipse(hx, hy - 1, 8, 8.5, ball(gold, hx, hy - 1, 8, 9)); q.poly([[hx - 7, hy], [hx + 1, hy], [hx - 1, hy + 9], [hx - 9, hy + 9]], gold); q.poly([[hx - 1, hy], [hx + 8, hy - 3], [hx + 8, hy + 7], [hx + 5, hy + 12], [hx, hy + 8]], slab(gold, hx - 1, 9)); q.poly([[hx + 3, hy - 1], [hx + 9, hy - 2], [hx + 8, hy + 2], [hx + 3, hy + 1]], INK); q.rect(hx + 5, hy - 1, 2, 2, hex('#ff70d8')); q.rect(hx + 7, hy - 2, 2, 6, bright); q.line(hx - 5, hy - 5, hx + 6, hy - 5, dim); q.poly([[hx + 5, hy + 5], [hx + 8, hy + 4], [hx + 7, hy + 10]], flesh)
      })
      before(p, q => { arm(q, [cx - 2, top + 5], [cx + 4, top + 15], [cx + 18, top + 15 + s], 1.05); pauldron(q, cx - 3, top + 4, 1) }); return
    }
    const tail = (q: Pixels) => P(q, [[-4, hip - 8], [-13, hip - 7 + w], [-24, hip - 8 - w], [-35, hip - 1 + w], [-25, hip + 2], [-13, hip + 2 + w], [-5, hip - 2]], cloth), axeAt = (q: Pixels) => axe(q, [X(18), top + 25 + s], [X(27), top - 3 + s]), free = (q: Pixels) => { arm(q, [X(-10), top + 5], [X(-20), top + 11], [X(-24), top + 20 - s], back ? 0.88 : 1); for (const u of [-3, 0, 3]) q.line(X(-24) + u - 1, top + 22 - s, X(-24) + u * 1.3 - 1, top + 26 - s, flesh, 2) }, grip = (q: Pixels) => arm(q, [X(10), top + 5], [X(15), top + 13], [X(21), top + 15 + s], back ? 1 : 0.92)
    if (back) { before(p, axeAt); before(p, grip) } else before(p, tail)
    before(p, q => { leg(q, cx - 5, cx - 7, s > 0 ? 3 : 0, back ? 0.85 : 1); leg(q, cx + 5, cx + 7, s < 0 ? 3 : 0, back ? 1 : 0.85) }); before(p, free); before(p, q => skirt(q, cx - 8, cx + 8))
    before(p, q => { q.poly([[cx - 10, top + 1], [cx + 10, top + 1], [cx + 7, hip - 5], [cx - 7, hip - 5]], slab(gold, cx - 9, 18)); if (back) { q.rect(cx - 1, top + 2, 1, 14, dim); q.line(cx - 7, top + 6, cx - 3, top + 9, dim); q.line(cx + 6, top + 6, cx + 2, top + 9, dim) } else { q.line(cx - 7, top + 8, cx - 1, top + 9, dim); q.rect(cx - 1, top + 3, 1, 12, dim); q.line(cx - 6, top + 5, cx - 3, top + 4, bright); for (const v of [11, 13]) q.line(cx - 6, top + v, cx - 2, top + v, dim) } })
    before(p, q => P(q, back ? [[2, top], [10, top], [12, top + 8], [2, top + 16], [-9, hip - 2], [-9, hip - 9], [0, top + 9]] : [[3, top], [10, top], [12, top + 7], [5, top + 13], [-8, hip - 4], [-8, hip - 9], [2, top + 8]], cloth)); if (back) before(p, tail)
    before(p, q => { pauldron(q, X(-10), top + 4, back ? 0.88 : 1) }); if (!back) { before(p, axeAt); before(p, grip) }
    // The crest runs from brow to nape; he always turns his head a little, so that you see it.
    before(p, q => (e > 0 ? fan(q, cx - 3, hy, 7, 17, -3.5, -1.0, 0.86) : fan(q, cx + 3, hy, 7, 17, -2.14, 0.36, 0.86)))
    before(p, q => {
      q.ellipse(cx, hy - 1, 8.5, 9, ball(gold, cx, hy - 1, 9, 9)); if (back) { q.poly([[cx - 8, hy], [cx + 8, hy], [cx + 9, hy + 9], [cx - 9, hy + 9]], slab(gold, cx - 8, 17)); q.rect(cx - 8, hy + 7, 16, 1, dim); q.line(cx - 7, hy - 3, cx + 6, hy - 3, dim); return }
      q.poly([[cx - 8, hy - 2], [cx + 8, hy - 2], [cx + 7, hy + 7], [cx + 3, hy + 12], [cx - 3, hy + 12], [cx - 7, hy + 7]], slab(gold, cx - 8, 16)); q.rect(cx - 1, hy + 3, 3, 9, hex('#3a2030')); q.rect(cx - 2, hy + 7, 4, 2, flesh); q.rect(cx - 1, hy + 9, 3, 1, hex('#5c2c3c')); q.poly([[cx - 7, hy - 1], [cx - 1, hy + 1], [cx - 1, hy + 3], [cx - 6, hy + 3]], INK); q.poly([[cx + 7, hy - 1], [cx + 1, hy + 1], [cx + 1, hy + 3], [cx + 6, hy + 3]], INK); q.rect(cx - 5, hy + 1, 2, 2, hex('#ff70d8')); q.rect(cx + 3, hy + 1, 2, 2, hex('#ff70d8')); q.rect(cx - 1, hy - 4, 2, 9, bright); q.line(cx - 7, hy - 4, cx - 2, hy - 2, dim); q.line(cx + 6, hy - 4, cx + 1, hy - 2, dim)
    })
  }, spark(p, view, step) {
    const x = view === 'side' ? 71 : view === 'front' ? 73 : 19, grey = [hex('#d8d4dc'), hex('#a8a4b0')]
    for (let i = 0; i < 9; i++) { const k = (i * 4 + step * 3) % 24, u = x + [-10, 2, 11][i % 3] + Math.round(Math.sin(k * 0.35 + i) * 2), y = 27 - k; if (y > 3) { const z = k < 9 ? 3 : k < 17 ? 2 : 1; p.rect(u, y, z, z > 1 ? 2 : 1, grey[1]); p.rect(u, y - 1, z > 1 ? z - 1 : 1, 1, grey[0]) } }
  } },
} satisfies Record<string, Beast>

