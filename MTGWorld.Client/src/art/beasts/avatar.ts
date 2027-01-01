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
/** A smooth way through points, each with a thickness: so many places between one and the next. */
const sweep = (at: [number, number, number][], n: number) => {
  const out: [number, number, number][] = []
  for (let i = 0; i + 1 < at.length; i++) for (let k = 0; k < n; k++) {
    const t = k / n, a = at[Math.max(0, i - 1)], b = at[i], c = at[i + 1], e = at[Math.min(at.length - 1, i + 2)]
    out.push([0, 1, 2].map(j => 0.5 * (2 * b[j] + (c[j] - a[j]) * t + (2 * a[j] - 5 * b[j] + 4 * c[j] - e[j]) * t * t + (3 * b[j] - a[j] - 3 * c[j] + e[j]) * t * t * t)) as [number, number, number])
  }
  return [...out, at[at.length - 1]]
}
/** A wing along its bone, shoulder to wrist to tip: quills that hang at the shoulder and spread like fingers at the end, each with a pale tip. */
const wing = (p: Pixels, at: Pt[], hang: Pt, out: Pt, long: number, f: RGB, pale: RGB, edge: RGB) => {
  const bone = sweep(at.map(([x, y]) => [x, y, 0]), 7), n = bone.length - 1
  for (let i = 0; i <= n; i++) {
    const t = i / n, k = t * t, u = hang[0] + (out[0] - hang[0]) * k, v = hang[1] + (out[1] - hang[1]) * k, l = long * (0.85 + 0.3 * Math.sin(t * 2.8)), [x, y] = bone[i], g = i % 2 ? f : lit(f, 0.68)
    bar(p, [x, y], [x + u * l, y + v * l], 4, g, 2.4); if (t < 0.8) bar(p, [x + u * l * 0.72, y + v * l * 0.72], [x + u * l, y + v * l], 3, i % 2 ? pale : lit(pale, 0.78), 2.4)
    bar(p, [x, y], [x + u * l * 0.38, y + v * l * 0.38], 4, lit(f, i % 2 ? 1.16 : 0.95))
  }
  // The fingers, each by itself against the sky.
  const [ex, ey] = bone[n], [fx, fy] = bone[n - 3], m = Math.hypot(ex - fx, ey - fy) || 1
  for (let k = 0; k < 4; k++) { const t = k / 3.2, u = ((ex - fx) / m) * (1 - t) + out[0] * t, v = ((ey - fy) / m) * (1 - t) + out[1] * t - 0.12; bar(p, [ex, ey], [ex + u * long * (0.95 + t * 0.2), ey + v * long * (0.95 + t * 0.2)], 4, k % 2 ? lit(f, 0.68) : f, 1.2) }
  for (let i = 0; i < n; i++) bar(p, [bone[i][0], bone[i][1]], [bone[i + 1][0], bone[i + 1][1]], 3, edge)
}
const GREEN = hex('#7cae4a')
/** A head of cabbage: round, pale ribs from the stalk, a leaf coming loose. */
const cabbage = (p: Pixels, x: number, y: number, r: number, turn = 1) => before(p, q => {
  q.ellipse(x, y, r, r * 0.94, ball(GREEN, x, y, r, r)); const rib = hex('#cfe39a')
  q.line(x - turn * r * 0.5, y + r * 0.7, x + turn * r * 0.3, y - r * 0.6, rib); q.line(x - turn * r * 0.2, y + r * 0.1, x - turn * r * 0.7, y - r * 0.3, rib); q.line(x - turn * r * 0.2, y + r * 0.3, x + turn * r * 0.7, y + r * 0.1, rib)
})

/** Avatar: The Last Airbender. */
export const AVATAR = {
  /** A russet cub all hunched over, blind eyes aglow like coals in a badger's mask, one broad white stripe from nose to tail, claws too long for it, and stones with green crystals hopping where it treads. */
  badgermoleCub: { w: 76, h: 46, body: 38, glow: 0.05, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', foot = 44, s = legs(step), d = sink(step)
    const coat = hex('#a84e2c'), dark = hex('#3e2226'), white = hex('#f4ead8'), pink = hex('#d98e84'), gray = hex('#b9a79e'), straw = hex('#d8bd86')
    const paw = (q: Pixels, x: number, lift: number, dir: number, t = 1) => { const f = foot - lift; q.rect(x - 3, f - 3, 7, 3, lit(pink, t)); for (const u of dir ? [1, 4] : [-3, 0, 3]) { q.line(x + u, f - 2, x + u + (dir ? 3 : Math.sign(u)), f - 0.6, INK, dir ? 2 : 1); if (dir) q.set(x + u + 1, f - 3, hex('#85727c')) }; if (!dir) for (const u of [-1, 2]) q.rect(x + u, f - 3, 1, 2, lit(pink, t * 0.75)) }
    const stone = (x: number, up: number, big: number) => { const y = foot - up; p.poly([[x - big, y + 1], [x - big + 1, y - big], [x + 1, y - big - 1], [x + big, y - 1], [x + big - 1, y + 1]], ball(hex('#6c7370'), x, y - 1, big, big)) }
    const hop = [0, 2, 1, 3]
    stone(side ? 70 : 10, hop[step % 4], 3); stone(side ? 5 : 65, hop[(step + 2) % 4], 3)
    if (side) {
      const cx = 33, y = 24 + d, hx = 51, hy = 29 + d
      const tail = sweep([[cx - 16, 31 + d, 3], [cx - 21, 34 + s, 3], [cx - 19, 39, 2], [cx - 23, 42 - d, 2]], 5); for (let i = 1; i < tail.length; i++) bar(p, [tail[i - 1][0], tail[i - 1][1]], [tail[i][0], tail[i][1]], 2.4, straw)
      limb(p, [[cx - 7, 34], [cx - 8 - s * 3, 41]], 8, lit(coat, 0.6)); paw(p, cx - 7 - s * 3, s < 0 ? 2 : 0, 1, 0.7); limb(p, [[cx + 12, 33], [cx + 13 + s * 3, 41]], 7, lit(dark, 0.9)); paw(p, cx + 14 + s * 3, s > 0 ? 2 : 0, 1, 0.7)
      before(p, q => q.ellipse(cx, y, 18, 15.5, (x, v) => { const r = Math.hypot((x + 0.5 - cx) / 18, (v + 0.5 - y) / 15.5), a = (v - y) / 15.5; return a < 0.1 && r > 0.8 ? white : a < 0.2 && r > 0.68 ? dark : a > 0.55 ? lit(coat, 0.66) : a < -0.2 && x < cx ? lit(coat, 1.18) : coat }))
      before(p, q => { limb(q, [[cx - 9, 32 + d], [cx - 10 + s * 3, 41 - (s > 0 ? 2 : 0)]], 10, lit(coat, 0.92), 7); paw(q, cx - 8 + s * 3, s > 0 ? 2 : 0, 1) })
      before(p, q => { limb(q, [[cx + 9, 30 + d], [cx + 9 - s * 3, 41 - (s < 0 ? 2 : 0)]], 9, dark, 7); paw(q, cx + 11 - s * 3, s < 0 ? 2 : 0, 1) })
      before(p, q => { q.poly([[hx - 3, hy - 8], [hx + 1, hy - 15], [hx + 4, hy - 7]], lit(coat, 0.7)) })
      before(p, q => {
        q.poly([[hx - 11, hy - 3], [hx - 7, hy - 9], [hx, hy - 10], [hx + 6, hy - 6], [hx + 12, hy + 2], [hx + 13, hy + 5], [hx + 10, hy + 7], [hx + 1, hy + 8], [hx - 8, hy + 6]], (x, v) => (v > hy + 4 ? gray : x < hx - 6 ? lit(coat, 0.85) : coat))
        q.poly([[hx - 7, hy - 9], [hx, hy - 10], [hx + 6, hy - 6], [hx + 12, hy + 2], [hx + 10, hy + 3], [hx + 4, hy - 3], [hx - 1, hy - 7], [hx - 7, hy - 6]], white); q.line(hx - 6, hy - 6, hx - 1, hy - 6, dark); q.line(hx - 1, hy - 6, hx + 8, hy + 2, dark, 2)
        q.poly([[hx - 2, hy - 2], [hx + 5, hy], [hx + 9, hy + 3], [hx + 5, hy + 5], [hx, hy + 4]], gray); q.rect(hx + 1, hy, 5, 4, dark); q.rect(hx + 11, hy + 3, 3, 3, INK); q.line(hx + 5, hy + 7, hx + 10, hy + 6, dark)
      })
      before(p, q => { q.poly([[hx - 10, hy - 3], [hx - 9, hy - 13], [hx - 3, hy - 5], [hx - 5, hy - 1]], coat); q.poly([[hx - 9, hy - 13], [hx - 9, hy - 9], [hx - 6, hy - 9]], INK); q.poly([[hx - 8, hy - 4], [hx - 8, hy - 8], [hx - 5, hy - 4]], gray) })
      return
    }
    const cx = 38, y = 21 + d, hy = back ? 16 + d : 27 + d
    if (!back) { for (const u of [-1, 1]) p.ellipse(cx + u * 13, 35, 6, 7, lit(coat, u < 0 ? 0.8 : 0.62)) }
    const ear = (q: Pixels, u: number) => { const x = cx + u * 10; q.poly([[x - u * 4, hy - 7], [x + u * 5, hy - 14], [x + u * 5, hy - 4], [x + u, hy - 1]], lit(coat, u < 0 ? 1 : 0.85)); q.poly([[x + u * 2, hy - 11.5], [x + u * 5, hy - 14], [x + u * 5, hy - 9]], INK); if (!back) q.poly([[x, hy - 6], [x + u * 4, hy - 9], [x + u * 3, hy - 3]], gray) }
    const striped = (rx: number, ry: number, x0: number, y0: number, w: number): Fill => { const f = ball(coat, x0, y0, rx, ry) as (x: number, y: number) => RGB; return (x, v) => { const u = Math.abs(x + 0.5 - x0); return u < w ? (x > x0 + w - 2 ? lit(white, 0.86) : white) : u < w + 2 ? dark : f(x, v) } }
    if (back) {
      before(p, q => { ear(q, -1); ear(q, 1) }); before(p, q => q.ellipse(cx, hy, 12, 9, striped(12, 9, cx, hy, 3)))
      for (const u of [-1, 1]) before(p, q => { const l = u * s > 0 ? 2 : 0; q.ellipse(cx + u * 11, 35 - l, 6, 7, lit(coat, u < 0 ? 0.9 : 0.7)); paw(q, cx + u * 12, l, 0) })
      before(p, q => q.ellipse(cx, 25 + d, 16.5, 14.5, striped(16.5, 14.5, cx, 25 + d, 4)))
      before(p, q => { const t = sweep([[cx, 35 + d, 3], [cx + 5 + s, 37, 3], [cx + 3 + s, 41, 2], [cx + 10 + s * 2, 43, 2]], 5); for (let i = 1; i < t.length; i++) bar(q, [t[i - 1][0], t[i - 1][1]], [t[i][0], t[i][1]], 2, straw) })
      return
    }
    before(p, q => q.ellipse(cx, y, 17.5, 16, striped(17.5, 16, cx, y, 4)))
    for (const u of [-1, 1]) before(p, q => { const l = u * s > 0 ? 2 : 0; limb(q, [[cx + u * 12, 30 + d], [cx + u * 12, 39 - l]], 9, lit(dark, u < 0 ? 1.1 : 0.9), 7); paw(q, cx + u * 12, l, 0) })
    before(p, q => { ear(q, -1); ear(q, 1) })
    before(p, q => {
      q.poly([[cx - 13, hy - 2], [cx - 9, hy - 9], [cx, hy - 11], [cx + 9, hy - 9], [cx + 13, hy - 2], [cx + 10, hy + 6], [cx + 4, hy + 11], [cx - 4, hy + 11], [cx - 10, hy + 6]], (x, v) => (v > hy + 6 ? gray : x > cx + 8 ? lit(coat, 0.8) : coat))
      for (const u of [-1, 1]) { q.poly([[cx + u * 2, hy], [cx + u * 12, hy - 2], [cx + u * 10, hy + 6], [cx + u * 4, hy + 9]], gray); q.poly([[cx + u * 3, hy + 5], [cx + u * 3, hy], [cx + u * 7, hy - 6], [cx + u * 7, hy], [cx + u * 10, hy - 1], [cx + u * 9, hy + 4], [cx + u * 5, hy + 6]], dark) }
      q.poly([[cx - 5, hy - 11], [cx + 5, hy - 11], [cx + 3, hy + 1], [cx + 2, hy + 9], [cx - 2, hy + 9], [cx - 3, hy + 1]], white); q.line(cx - 6, hy - 10, cx - 4, hy, dark, 2); q.line(cx + 5, hy - 10, cx + 3, hy, dark, 2)
      q.rect(cx - 2, hy + 7, 4, 3, INK); q.rect(cx - 1, hy + 7, 1, 1, gray)
    })
  }, spark(p, view, step) {
    const d = sink(step), hot = hex('#ffb35c'), red = hex('#e8622a'), mint = hex('#3fe0a8'), deep = hex('#168a78'), hop = [0, 2, 1, 3]
    const eye = (x: number, y: number) => { p.rect(x, y, 4, 3, red); p.rect(x + 1, y, 2, 2, hot); p.set(x + 1, y, WHITE) }
    if (view === 'front') { eye(31, 28 + d); eye(41, 28 + d); for (const u of [-1, 1]) for (const v of [0, 2]) p.line(38 + u * 5, 36 + d, 38 + u * 12, 36 + d + v, INK) } else if (view === 'side') { eye(53, 29 + d); p.line(60, 35 + d, 55, 38 + d, INK) }
    for (const [x, k] of view === 'side' ? [[70, 0], [5, 2]] : [[10, 0], [65, 2]]) { const y = 40 - hop[(step + k) % 4]; p.poly([[x - 2, y], [x - 4, y - 4], [x - 3, y - 6], [x, y - 3], [x, y]], deep); p.rect(x - 3, y - 4, 1, 3, mint); p.poly([[x - 1, y], [x - 1, y - 7], [x + 1, y - 9], [x + 2, y - 7], [x + 2, y]], mint); p.rect(x + 1, y - 7, 1, 7, deep); p.rect(x - 1, y - 6, 1, 3, hex('#b8ffe4')); p.poly([[x + 2, y], [x + 3, y - 4], [x + 4, y - 4], [x + 4, y]], deep); p.rect(x + 3, y - 3, 1, 3, mint) }
  } },

  /** A great pale seal with a white tiger's head thrown back to roar at the lights in the sky: dark stripes down to a forked tail, flippers like oars, and the cub at its side doing the same, only smaller. */
  tigerSeal: { w: 104, h: 68, body: 38, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', foot = 66, s = legs(step), d = sink(step)
    const fur = hex('#d9c4c8'), dark = hex('#4b3048'), dim = hex('#a98c9c'), pale = hex('#f6ecea'), maw = hex('#7a2238'), tongue = hex('#e0708a'), eyes = hex('#8fe0f0')
    // The whole of one from the side: where its chest is, how big, and how wide the mouth.
    const seal = (q0: Pixels, x0: number, big: number, hitch: number, gape: number) => {
      const X = (u: number) => x0 + u * big, Y = (v: number) => foot - v * big, P = (q: Pixels, at: Pt[], f: Fill) => q.poly(at.map(([u, v]) => [X(u), Y(v)] as Pt), f)
      const path = sweep([[-36, 5, 5], [-25, 7 + hitch, 11], [-11, 13 + hitch, 19], [3, 24, 21], [9, 37, 17], [10, 47, 13]], 8).map(([u, v, w]) => [X(u), Y(v), w * big] as [number, number, number])
      P(q0, [[-35, 7], [-37, 3], [-45, 0], [-34, 0], [-31, 4]], lit(dim, 0.85)); P(q0, [[-35, 7], [-42, 9], [-48, 5 + hitch], [-46, 3], [-39, 3], [-32, 4]], dim)
      before(q0, q => P(q, [[6, 24], [14, 18], [26 - s * 3, 3], [29 - s * 3, 0], [18 - s * 3, 0], [6, 12]], lit(dim, 0.85)))
      before(q0, q => {
        for (const [x, y, w] of path) q.ellipse(x, y, w / 2, w / 2, fur)
        path.forEach(([x, y, w], i) => { if (!i) return; const a = path[i - 1], n = Math.hypot(x - a[0], y - a[1]) || 1, u = -(y - a[1]) / n, v = (x - a[0]) / n; q.ellipse(x + u * w * 0.3, y + v * w * 0.3, w * 0.2, w * 0.2, pale); if (i % 3 === 0 && i < path.length - 2) { const top: Pt = [x - u * w * 0.48, y - v * w * 0.48], mid: Pt = [x - u * w * 0.05 + v * w * 0.1, y - v * w * 0.05 - u * w * 0.1]; bar(q, top, mid, Math.max(1.4, 3.2 * big), dark, 1); if (big > 0.6 && i % 2) bar(q, mid, [mid[0] + u * w * 0.2, mid[1] + v * w * 0.2], 1.3, dark) } })
      })
      // The head, looking up.
      before(q0, q => {
        P(q, [[2, 51], [2, 59], [7, 55]], fur); q.ellipse(X(10), Y(52), 8 * big, 7 * big, fur)
        P(q, [[10, 45], [18, 43 - gape], [21, 46 - gape], [20, 49 - gape], [12, 51]], pale); P(q, [[11, 51], [13, 48], [19, 48 - gape], [20, 59], [13, 56]], maw); if (big > 0.6) P(q, [[12, 49], [17, 48 - gape], [18, 51 - gape], [13, 53]], tongue)
        P(q, [[5, 57], [11, 60], [18, 64], [22, 62], [21, 58], [14, 54], [9, 53]], fur); P(q, [[15, 60], [18, 64], [22, 62], [21, 58], [16, 56]], pale)
        if (big > 0.6) { P(q, [[19, 64], [22, 64], [22, 61], [20, 61]], hex('#c76a7c')); P(q, [[17, 58], [20, 59], [19.5, 53.5]], WHITE); P(q, [[18, 47 - gape], [20.4, 48 - gape], [19.6, 52 - gape]], WHITE); for (const [a, b, c, e] of [[6, 58, 7, 54], [9, 59, 9.5, 56], [4, 52, 8, 51], [5, 48, 9, 48]]) q.line(X(a), Y(b), X(c), Y(e), dark, 2); q.rect(X(12), Y(60), 4, 3, dark); q.rect(X(13), Y(59), 2, 2, eyes); q.line(X(2), Y(58), X(3), Y(54), dark) } else { q.rect(X(12), Y(59), 2, 2, INK); q.set(X(21), Y(63), INK); q.line(X(5), Y(56), X(7), Y(53), dark) }
      })
      before(q0, q => { P(q, [[-3, 24], [5, 27], [9, 20], [12 + s * 4, 7], [17 + s * 4, 0], [5 + s * 4, 0], [0, 9]], (x, y) => (y > Y(3) ? dim : x < X(2) ? fur : lit(fur, 0.88))); if (big > 0.6) for (const v of [19, 14, 9]) q.line(X(-1 + (19 - v) * 0.3), Y(v), X(4 + (19 - v) * 0.3), Y(v - 2), dark, 2) })
    }
    if (side) { seal(p, 72, 0.98, d * 3, d * 2); before(p, q => seal(q, 24, 0.46, 3 - d * 3, 2 - d * 2)); return }
    const cx = back ? 57 : 47, e = back ? -1 : 1, hy = 18 + d
    // From the front or behind it is a great pear, with an oar to either side.
    const fluke = (q: Pixels, x: number, y: number) => { for (const u of [-1, 1]) q.poly([[x - u, y - 5], [x + u * 5, y - 4], [x + u * 13, y - 1 - s * u], [x + u * 11, y + 2], [x + u * 3, y + 1]], u < 0 ? dim : lit(dim, 0.85)) }
    if (!back) { p.poly([[cx - 12, foot - 14], [cx - 22, foot - 12], [cx - 24, foot - 8], [cx - 12, foot - 4]], lit(fur, 0.8)); fluke(p, cx - 25, foot - 10 + s) }
    for (const u of [-1, 1]) { const l = u * s > 0 ? 3 : 0; before(p, q => { q.poly([[cx + u * 8, 32 + d], [cx + u * 15, 36 + d], [cx + u * 22, foot - 7 - l], [cx + u * 29, foot - l], [cx + u * 16, foot - l], [cx + u * 9, foot - 12]], (_, y) => (y > foot - 5 - l ? dim : lit(fur, u < 0 ? 0.98 : 0.82))); for (const k of [0, 1, 2]) q.line(cx + u * (15 + k * 2) - 1, 43 + k * 5 + d, cx + u * (11 + k * 2) - 1, 45 + k * 5 + d, dark, 2) }) }
    before(p, q => {
      const hull = sweep([[cx, hy, 14], [cx, 30 + d, 18], [cx, 43 + d, 25], [cx, 53, 26]], 8); for (const [x, y, w] of hull) q.ellipse(x, y, w / 2, Math.min(w / 2, 10), (a, b) => (!back && Math.abs(a + 0.5 - x) < w * 0.27 && b > hy + 9 ? pale : a > x + w * 0.27 ? lit(fur, 0.84) : fur))
      for (let i = 0; i < 7; i++) { const y = hy + 10 + i * 5, w = 7.5 + i * 0.9; for (const u of [-1, 1]) { bar(q, [cx + u * (w + 1), y - 1], [cx + u * (back ? 1.5 : w * 0.45), y + 2], 2.6, dark, 1) } }
    })
    if (back) { p.ellipse(cx, foot - 7, 6, 5, lit(fur, 0.9)); before(p, q => fluke(q, cx, foot - 2)) }
    before(p, q => { for (const u of [-1, 1]) { q.ellipse(cx + u * 8, hy - 7, 3.4, 3.4, u < 0 ? fur : lit(fur, 0.85)); q.ellipse(cx + u * 8, hy - 7, 1.8, 1.8, back ? dark : tongue) } })
    before(p, q => {
      q.ellipse(cx, hy, 11, 10, ball(fur, cx, hy, 11, 10))
      if (back) { for (const v of [-6, -2, 2, 6]) for (const u of [-1, 1]) bar(q, [cx + u * 9, hy + v - 1], [cx + u * 2, hy + v + 1], 2.2, dark, 1); q.rect(cx - 1, hy - 9, 2, 5, dark); return }
      for (const u of [-1, 1]) { q.ellipse(cx + u * 5, hy + 2, 4.5, 4, pale); bar(q, [cx + u * 10.5, hy - 1], [cx + u * 7.5, hy], 2, dark, 1); bar(q, [cx + u * 10, hy + 4], [cx + u * 7.5, hy + 4], 2, dark, 1); q.rect(cx + u * 3 - 0.5, hy - 9, 1, 2, dark); q.rect(cx + u * 5 - 2, hy - 5, 4, 4, dark); q.rect(cx + u * 5 - 1, hy - 4, 2, 2, eyes); q.set(cx + u * 5 - 1, hy - 4, WHITE) }
      q.rect(cx - 1, hy - 9, 2, 3, dark); q.rect(cx - 2, hy - 3, 4, 2, hex('#c76a7c')); q.ellipse(cx, hy + 6, 6, 6 - d, pale); q.ellipse(cx, hy + 5.5, 5, 5 - d, maw); q.ellipse(cx, hy + 7.5 - d, 3, 2, tongue); for (const u of [-1, 1]) { q.poly([[cx + u * 4.4, hy + 1], [cx + u * 2, hy + 1], [cx + u * 3, hy + 5]], WHITE); q.rect(cx + u * 3 - 0.5, hy + 7 - d, 1, 2, WHITE) }
    })
    // The cub.
    const u = cx + e * 30, v = foot - 15 + 1 - d
    before(p, q => { q.ellipse(u, foot - 6, 6, 6, fur); for (const k of [-1, 1]) q.poly([[u + k * 3, foot - 8], [u + k * 9, foot - (k * s > 0 ? 1 : 0)], [u + k * 3, foot]], dim); if (!back) q.ellipse(u, foot - 5, 3, 4, pale); for (const k of [-1, 1]) for (const y of [8, 4]) q.line(u + k * 5 - 0.5, foot - y, u + k * 3 - 0.5, foot - y + 1, dark) })
    before(p, q => { for (const k of [-1, 1]) q.ellipse(u + k * 4, v - 4, 2, 2, fur); q.ellipse(u, v, 6, 5.4, ball(fur, u, v, 6, 5.4)); q.rect(u - 0.5, v - 5, 1, 3, dark); if (back) { q.rect(u - 2, v - 1, 4, 1, dark); q.rect(u - 3, v + 2, 6, 1, dark); return } for (const k of [-1, 1]) { q.rect(u + k * 3 - 1, v - 2, 2, 2, INK); q.line(u + k * 5, v + 1, u + k * 4, v + 1, dark) } q.ellipse(u, v + 2.5, 2.6, 2.4, d ? pale : maw); q.rect(u - 1, v, 2, 1, hex('#c76a7c')) })
  }, spark(p, view, step) {
    const d = sink(step), w = hex('#f6ecea')
    if (view === 'side') for (const [u, v] of [[3, -5], [6, -3], [-3, -5]]) p.line(92, 6, 92 + u, 6 + v * 0.8 + d, w)
    else if (view === 'front') for (const u of [-1, 1]) for (const v of [-1, 1, 3]) p.line(47 + u * 8, 20 + d + v * 0.5, 47 + u * 14, 20 + d + v * 1.5, w)
  } },

  /** All wing: a russet eagle with a raven's tuft on its white head, a yellow beak held high, feathers like spread fingers, and yellow feet that hang ready to take something. */
  ravenEagle: { w: 108, h: 66, body: 38, flies: true, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', beat = [0, 9, 3, -9][step % 4], d = [0, -1, 0, 1][step % 4]
    const rust = hex('#7c3020'), dark = hex('#42191c'), gold = hex('#d98a3c'), pale = hex('#b87862'), head = hex('#f3e4dc'), rose = hex('#cfa49e'), horn = hex('#f2c244'), tawny = hex('#b5602e')
    const foot = (q: Pixels, x: number, y: number, t: number) => { const c = lit(horn, t); q.rect(x - 1, y - 9, 3, 7, c); for (const u of [-3, 0, 3]) { q.line(x, y - 3, x + u, y - 1, c, 2); q.rect(x + u + (u > 0 ? 1 : 0), y, 1, 2, INK) } }
    if (side) {
      const cx = 52, y = 38 + d
      wing(p, [[cx + 6, y - 4], [cx + 11, y - 15 - beat * 0.8], [cx + 3, y - 24 - beat], [cx - 9, y - 27 - beat * 0.6]], [-0.9, 0.35], [-0.95, 0.1], 17, lit(rust, 0.72), lit(pale, 0.7), lit(gold, 0.7))
      before(p, q => { for (let i = -2; i <= 2; i++) bar(q, [cx - 12, y + 3], [cx - 30, y + 7 + i * 3 + beat * 0.15], 4, i % 2 ? rust : dark, 5) })
      before(p, q => foot(q, cx + 5, 62, 0.75))
      before(p, q => { q.poly([[cx - 16, y + 3], [cx - 7, y - 7], [cx + 8, y - 9], [cx + 17, y - 6], [cx + 14, y + 4], [cx + 4, y + 10], [cx - 8, y + 9]], (x, v) => (v > y + 4 || x < cx - 6 ? dark : (x * 3 + v * 2) % 7 < 2 ? rust : tawny)); q.poly([[cx - 4, y + 5], [cx + 5, y + 5], [cx + 3, y + 15], [cx - 2, y + 15]], dark) })
      before(p, q => foot(q, cx, 63, 1))
      const hx = cx + 21, hy = y - 11
      before(p, q => {
        for (const [u, v] of [[-10, -8], [-12, -4], [-7, -11]]) bar(q, [hx - 2, hy - 2], [hx + u, hy + v], 4, u === -12 ? rose : dark, 1)
        q.poly([[hx - 9, hy + 11], [hx - 7, hy], [hx - 2, hy - 6], [hx + 5, hy - 6], [hx + 9, hy - 1], [hx + 7, hy + 5], [hx, hy + 9], [hx - 3, hy + 15]], (x, v) => (v > hy + 4 || x < hx - 5 ? ((x + v) % 4 < 2 ? rose : head) : head))
        q.poly([[hx + 5, hy - 5], [hx + 13, hy - 4], [hx + 17, hy - 1], [hx + 16, hy + 4], [hx + 13, hy + 1], [hx + 6, hy + 3]], horn); q.line(hx + 6, hy + 1, hx + 13, hy, lit(horn, 0.6)); q.rect(hx + 1, hy - 3, 4, 3, INK); q.rect(hx + 3, hy - 2, 1, 1, horn); q.line(hx, hy - 4, hx + 5, hy - 3, INK)
      })
      before(p, q => wing(q, [[cx + 4, y - 3], [cx + 3, y - 14 - beat], [cx - 8, y - 20 - beat * 1.4], [cx - 24, y - 21 - beat * 1.1]], [-0.55, 0.85], [-0.98, 0.15], 19, rust, pale, gold)); return
    }
    const cx = 54, y = 33 + d
    for (const u of [-1, 1]) wing(p, [[cx + u * 5, y - 4], [cx + u * 15, y - 10 - beat * 0.7], [cx + u * 27, y - 11 - beat * 0.9], [cx + u * 36, y - 10 - beat * 0.6]], [u * 0.1, 1], [u * 0.5, 0.85], 17, lit(rust, u < 0 ? 1 : 0.9), back ? lit(rust, 0.55) : pale, back ? tawny : gold)
    before(p, q => { for (let i = -3; i <= 3; i++) bar(q, [cx + i, y + 10], [cx + i * 4, y + 25 - Math.abs(i)], 4, i % 2 ? rust : dark, 5) })
    for (const u of [-1, 1]) (back ? (f: (q: Pixels) => void) => f(p) : (f: (q: Pixels) => void) => before(p, f))(q => foot(q, cx + u * 5, 63 - (u * legs(step) > 0 ? 2 : 0), u < 0 ? 1 : 0.85))
    before(p, q => { q.ellipse(cx, y + 5, 9, 13, (x, v) => (v > y + 10 ? dark : (x * 3 + v * 5) % 8 < 2 ? rust : x > cx + 4 ? lit(tawny, 0.75) : back ? rust : tawny)); if (!back) for (const u of [-1, 1]) q.poly([[cx + u * 2, y + 13], [cx + u * 8, y + 11], [cx + u * 7, y + 21], [cx + u * 4, y + 21]], dark) })
    const hy = y - 12
    before(p, q => {
      const t = back ? -1 : 1; bar(q, [cx - t * 2, hy - 4], [cx - t * 5, hy - 12 - d], 5, rose, 1); bar(q, [cx + t * 3, hy - 4], [cx + t * 9, hy - 11 + d], 5, rose, 1); bar(q, [cx, hy - 4], [cx + t * 3, hy - 15 + d], 6, dark, 1)
      q.poly([[cx - 8, hy], [cx - 5, hy - 7], [cx + 5, hy - 7], [cx + 8, hy], [cx + 8, hy + 8], [cx + 4, hy + 13], [cx, hy + 11], [cx - 4, hy + 13], [cx - 8, hy + 8]], (x, v) => (v > hy + 4 ? ((x + v) % 4 < 2 ? rose : head) : x > cx + 4 ? lit(head, 0.85) : head))
      if (back) { for (const v of [-3, 1, 5]) q.line(cx - 3, hy + v, cx + 2, hy + v, rose); return }
      for (const u of [-1, 1]) { q.rect(cx + u * 5 - 1.5, hy - 2, 3, 3, INK); q.rect(cx + u * 5 - 0.5, hy - 1, 1, 1, horn); bar(q, [cx + u * 8, hy - 4], [cx + u * 2, hy - 1.5], 2, INK) }
      q.poly([[cx - 3, hy - 2], [cx + 3, hy - 2], [cx + 4, hy + 3], [cx, hy + 9], [cx - 4, hy + 3]], horn); q.rect(cx + 1, hy - 1, 2, 6, lit(horn, 0.78)); q.line(cx - 3, hy + 3, cx + 2, hy + 3, lit(horn, 0.55))
    })
  } },

  /** A girl at practice, shouting the count: pale jacket, wine-red sash, a black ponytail that swings like a whip, one fist at the hip and one open palm out, and a hoop of fire sweeping round after it. */
  firebendingStudent: { w: 76, h: 60, body: 36, glow: 0.12, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = 36, foot = 58, s = legs(step), d = sink(step), X = (u: number) => (back ? 76 - (cx + u) : cx + u)
    const robe = hex('#e6d8c8'), shade = hex('#b9a294'), wine = hex('#8c2f38'), brown = hex('#7c5d50'), skin = hex('#eeb890'), black = hex('#2c2430'), gloss = hex('#6b6478')
    const P = (q: Pixels, at: Pt[], f: Fill) => q.poly(at.map(([u, v]) => [X(u), v] as Pt), f), L = (q: Pixels, at: Pt[], w: number, f: Fill, end = w) => limb(q, at.map(([u, v]) => [X(u), v] as Pt), w, f, end)
    const tail = (q: Pixels) => { const t = sweep([[side ? -5 : 2, 10 + d, 4], [side ? -9 : 8, 6 + d, 6], [side ? -17 : 16, 8 + d + s, 7], [side ? -21 : 20, 16 + s * 2, 5], [side ? -18 - s : 16 + s, 24 + s, 1.5]], 7); t.forEach(([u, v, w], i) => { q.ellipse(X(u), v, w / 2, w / 2, black); if (i > 6 && i < 20) q.rect(X(u) - 1, v - w / 4, 2, 1, gloss) }) }
    const palm = (q: Pixels, u: number, v: number) => { const x = X(u); if (side) { q.rect(x - 1, v - 4, 4, 7, skin); q.rect(x - 1, v - 7, 2, 4, skin); q.rect(x + 1, v - 8, 2, 5, lit(skin, 0.88)); q.rect(x - 3, v - 2, 2, 2, skin) } else { q.rect(x - 3, v - 3, 7, 6, skin); for (const k of [-3, -1, 1, 3]) q.rect(x + k, v - 8 + Math.abs(k - 0.5) * 0.6, 1, 6, skin); for (const k of [-2, 0, 2]) q.rect(x + k, v - 6, 1, 3, lit(skin, 0.72)); q.rect(x - e * 5 + (back ? 0 : 1), v - 1, 2, 2, skin) } }
    if (side) {
      tail(p)
      before(p, q => { L(q, [[2, 29 + d], [10, 26 + d], [17 + s, 24]], 6, shade, 7); L(q, [[18 + s, 24], [22 + s, 23]], 3.5, skin); palm(q, 24 + s, 22) })
      before(p, q => { P(q, [[-3, 40], [5, 40], [11 - s * 2, 53], [4 - s * 2, 53]], shade); P(q, [[4 - s * 2, 53], [10 - s * 2, 53], [13 - s * 2, foot - (s < 0 ? 2 : 0)], [4 - s * 2, foot - (s < 0 ? 2 : 0)]], black) })
      before(p, q => { P(q, [[-5, 40], [4, 40], [-3 + s * 3, 54], [-12 + s * 3, 54]], robe); P(q, [[-11 + s * 3, 54], [-4 + s * 3, 54], [-2 + s * 3, foot - (s > 0 ? 2 : 0)], [-11 + s * 3, foot - (s > 0 ? 2 : 0)]], black) })
      before(p, q => { P(q, [[-5, 26 + d], [4, 26 + d], [6, 32 + d], [5, 42], [-6, 42]], (x, v) => (x < cx - 3 ? shade : v > 39 ? shade : robe)); q.rect(cx - 6, 36 + d, 12, 3, wine); P(q, [[1, 39 + d], [6, 39 + d], [8, 50], [2, 50]], brown); q.line(cx + 2, 27 + d, cx + 5, 32 + d, shade) })
      before(p, q => { L(q, [[-3, 36 + d], [1, 36 + d]], 3.5, skin); q.rect(cx, 34 + d, 4, 4, skin); q.rect(cx + 2, 35 + d, 1, 1, lit(skin, 0.7)); L(q, [[-2, 29 + d], [-9, 34 + d], [-6, 35 + d]], 6, robe, 6.5); q.line(cx - 8, 37 + d, cx - 4, 37 + d, shade) })
    } else {
      if (!back) tail(p)
      if (back) before(p, q => { L(q, [[6, 29 + d], [13, 27 + d], [20, 25 + s]], 6, robe, 8); L(q, [[21, 24 + s], [25, 22 + s]], 4, skin); palm(q, 27, 19 + s) })
      for (const u of [-1, 1]) before(p, q => { const l = u * s > 0 ? 2 : 0, f = u < 0 ? robe : lit(robe, 0.86); P(q, [[u * 0.5, 40], [u * 7, 39], [u * 15, 49 - l], [u * 14, 54 - l], [u * 6, 54 - l]], f); q.line(X(u * 4), 44, X(u * 9), 52 - l, shade); P(q, [[u * 7, 54 - l], [u * 13, 54 - l], [u * 16, foot - l], [u * 7, foot - l]], black) })
      before(p, q => { P(q, [[-7, 26 + d], [7, 26 + d], [8, 33 + d], [7, 42], [-7, 42]], (x) => ((x - X(0)) * e > 4 ? shade : robe)); if (!back) { P(q, [[-2, 25 + d], [3, 25 + d], [0, 30 + d]], skin); q.line(X(3), 26 + d, X(-3), 35 + d, shade); q.line(X(-3), 25 + d, X(0), 30 + d, shade) } else q.line(X(0), 28 + d, X(0), 35 + d, shade); q.rect(X(0) - 7, 36 + d, 15, 3, wine); q.rect(X(0) - 7, 38 + d, 15, 1, lit(wine, 0.7)); P(q, [[-3, 39 + d], [4, 39 + d], [6 + s, 51], [-4 + s, 51]], brown); q.line(X(0), 40 + d, X(s), 49, lit(brown, 0.75)) })
      // The fist at the hip.
      before(p, q => { L(q, [[-7, 29 + d], [-14, 34 + d]], 6, robe, 7); L(q, [[-13, 36 + d], [-9, 35 + d]], 4, skin); q.rect(X(-9) - 2, 33 + d, 5, 4, skin); if (!back) for (const k of [-1, 1]) q.rect(X(-9) + k, 34 + d, 1, 2, lit(skin, 0.72)) })
      if (!back) before(p, q => { L(q, [[6, 29 + d], [13, 27 + d], [20, 25 + s]], 6, lit(robe, 0.94), 8); q.line(X(9), 31 + d, X(18), 29 + s, shade); L(q, [[22, 24 + s], [25, 22 + s]], 4, skin); palm(q, 27, 19 + s) })
    }
    const hx = X(side ? 1 : 0), hy = 18 + d
    before(p, q => {
      q.ellipse(hx, hy, 8, 8, skin); q.ellipse(hx + e * 1.5, hy + 3, 5, 5.5, skin)
      if (back) { q.ellipse(hx, hy - 0.5, 8.5, 8.5, ball(black, hx, hy, 9, 9)); q.rect(hx - 2, hy + 7, 4, 2, skin); return }
      if (side) { q.poly([[hx - 9, hy], [hx - 7, hy - 7], [hx, hy - 9], [hx + 6, hy - 7], [hx + 7, hy - 3], [hx + 2, hy - 3], [hx, hy + 4], [hx - 4, hy + 6]], black); q.line(hx - 6, hy - 6, hx + 1, hy - 7, gloss); q.rect(hx - 2, hy, 2, 3, lit(skin, 0.8)); q.rect(hx + 4, hy - 1, 2, 4, hex('#6b3d2c')); q.rect(hx + 5, hy - 1, 1, 1, WHITE); q.line(hx + 3, hy - 3, hx + 6, hy - 2, black); q.rect(hx + 5, hy + 5, 2, 2, wine); q.set(hx + 8, hy + 2, skin); return }
      q.poly([[hx - 9, hy + 5], [hx - 9, hy - 3], [hx - 5, hy - 8], [hx + 5, hy - 8], [hx + 9, hy - 3], [hx + 9, hy + 5], [hx + 7, hy + 6], [hx + 7, hy - 1], [hx + 1, hy - 5], [hx - 1, hy - 5], [hx - 7, hy - 1], [hx - 7, hy + 6]], black); q.line(hx - 5, hy - 7, hx - 1, hy - 8, gloss, 2); q.line(hx + 3, hy - 7, hx + 5, hy - 6, gloss)
      for (const u of [-1, 1]) { const x = hx + u * 4; q.rect(x - 2, hy - 1, 4, 4, WHITE); q.rect(x - 1, hy - 1, 2, 4, hex('#6b3d2c')); q.rect(x - 1, hy, 2, 2, INK); q.rect(x - 1, hy, 1, 1, WHITE); q.rect(x - 2, hy - 2, 4, 1, INK); q.line(x - u * 2, hy - 3, x + u * 2, hy - 4, black) }
      q.rect(hx - 1, hy + 5, 3, 3 - d, hex('#7a2230')); q.rect(hx - 1, hy + 5, 3, 1, WHITE)
    })
    before(p, q => { const x = side ? hx - 5 : X(1); q.ellipse(x, hy - 9, 3, 2.5, black); q.rect(x - 2, hy - 8, 5, 2, wine) })
    if (back) before(p, tail)
  }, spark(p, view, step) {
    // The hoop: behind them where it is far, in front where it is near, thickest just behind the hand.
    const e = view === 'back' ? -1 : 1, hot = hex('#fff3b8'), mid = hex('#ffc552'), low = hex('#f0812e'), n = 120
    const own = new Pixels(p.w, p.h); own.data.set(p.data)
    for (const layer of [0, 1, 2]) for (let i = 0; i < n; i++) {
      const a = (i / n) * Math.PI * 2, near = view === 'back' ? Math.sin(a) < 0 : Math.sin(a) > 0, flick = Math.sin(i * 0.9 + step * 1.57) * 0.6 + Math.sin(i * 0.37 - step * 1.57) * 0.9
      const x = 38 + e * Math.cos(a) * 32, y = 42 + Math.sin(a) * 9 - Math.cos(a) * 7 + flick * 0.6, t = ((a + 0.9) % (Math.PI * 2)) / (Math.PI * 2), w = [4.4, 2.8, 1.3][layer] * (1 - t * 0.75) + flick * 0.35
      if (w < 0.7) continue
      for (let v = -w / 2; v < w / 2; v++) for (let u = -w / 2; u < w / 2; u++) if (near || !own.solid(Math.floor(x + u), Math.floor(y + v))) p.set(x + u, y + v, [low, mid, hot][layer])
    }
    // Scraps of it that fly up past the palm.
    for (let i = 0; i < 10; i++) { const k = (i * 5 + step * 4) % 16, x = 38 + e * (30 + Math.sin(i * 2.1 + step) * 5), y = 28 - k * 1.5; if (own.solid(Math.floor(x), Math.floor(y))) continue; const u = i % 2 ? 1 : -1, c = k > 10 ? low : mid; p.rect(x - 1, y, 3, 1, c); p.rect(x - 1 + (u < 0 ? 0 : 1), y + 1, 2, 1, low); p.rect(x + u, y - 1, 1, 1, c); p.rect(x + u * 2, y - 2, 1, 1, low); if (k < 11) p.set(x, y, hot) }
  } },

  /** A rabbit built like a kangaroo, caught with the whole cabbage cart: an armful hugged to the chest and one more in the teeth, lop ears streaming behind, two young in the pouch looking out at it all, and feet as long as its shins. */
  rabarooTroop: { w: 76, h: 72, body: 38, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', foot = 70, s = legs(step), up = [0, -2, 0, 2][step % 4], flap = [0, 3, 1, -2][step % 4]
    const brown = hex('#94694a'), dark = hex('#5f4034'), cream = hex('#f0e0c6'), tan = hex('#c9a380'), pink = hex('#d99a8c')
    const joey = (q0: Pixels, x: number, y: number, f: RGB, dir: number, shut: boolean) => { before(q0, q => { q.poly([[x - dir * 2, y - 3], [x - dir * 8, y - 2 + flap * 0.4], [x - dir * 8, y + 1 + flap * 0.4], [x - dir * 3, y + 1]], lit(f, 0.7)); q.ellipse(x, y, 5, 4.5, f); q.ellipse(x + dir * 1.5, y + 1.5, 3, 2.6, cream); for (const u of [-1.5, 3]) q.rect(x + dir * u - (shut ? 0.5 : 0), y - (shut ? 0 : 1.5), shut ? 2 : 1, shut ? 1 : 2, INK); q.rect(x + dir * 1.5 - 0.5, y + 1, 2, 1, pink) }) }
    const toes = (q: Pixels, x: number, y: number, t: number) => { for (const u of [-3, 0, 3]) q.ellipse(x + u, y - 1.5, 2, 2, lit(cream, t)); for (const u of [-3, 0, 3]) q.rect(x + u, y - 1, 1, 1, dark) }
    if (side) {
      const cx = 32, y = 35 + up, hx = 52, hy = 17 + up
      const t = sweep([[cx - 14, y + 11, 8], [cx - 22, 57, 6], [cx - 26, 63 - flap, 5], [cx - 20, 66 - flap, 4], [cx - 18, 61 - flap, 2]], 7); for (const [a, b, w] of t) p.ellipse(a, b, w / 2, w / 2, a < cx - 22 ? tan : brown)
      const leg = (q: Pixels, x: number, k: number, c: RGB) => { const f = foot - (k > 0 ? 2 : 0), m = x + k * 3; q.ellipse(x, y + 14, 9, 11, ball(c, x, y + 14, 9, 11)); limb(q, [[x - 2, y + 20], [x - 7 + k, f - 8], [m - 3, f - 4]], 8, c, 6); limb(q, [[m - 4, f - 3], [m + 9, f - 3]], 6, lit(tan, c === dark ? 0.95 : 0.8)); toes(q, m + 11, f, c === dark ? 1 : 0.8) }
      leg(p, cx + 7, -s, lit(brown, 0.75))
      before(p, q => limb(q, [[cx + 11, y - 9], [cx + 17, y + 2], [cx + 26, y - 1]], 7, lit(brown, 0.75), 5))
      before(p, q => { q.ellipse(cx, y, 17, 19, (x, v) => { const u = (x - cx) / 17, w = (v - y) / 19; return u * 0.9 + w * 0.5 < -0.42 ? (u * 0.9 + w * 0.5 < -0.7 ? lit(brown, 1.15) : brown) : w > 0.6 ? lit(cream, 0.85) : cream }); q.poly([[cx + 2, y - 17], [cx + 14, y - 22], [cx + 18, y - 12], [cx + 15, y]], cream) })
      cabbage(p, hx - 1, y - 4, 7.5); cabbage(p, hx + 8, y + 1, 7, -1); cabbage(p, hx - 1, y + 5, 7)
      before(p, q => { limb(q, [[cx + 8, y - 8], [cx + 10, y + 5], [hx + 1, y + 9 + s * 0.5]], 7.5, cream, 5); limb(q, [[hx - 5, y + 8], [hx + 2, y + 9 + s * 0.5]], 5, tan); for (const k of [0, 2, 4]) q.line(hx + 2, y + 7 + k, hx + 7, y + 6 + k + s * 0.5, dark, 2) })
      // The ears go back along the wind.
      before(p, q => limb(q, [[hx - 4, hy - 7], [hx - 17, hy - 9 - flap * 0.2], [hx - 31, hy - 6 - flap * 0.6]], 6, dark, 7))
      cabbage(p, hx + 12, hy + 2, 7.5)
      before(p, q => { q.poly([[hx - 9, hy + 4], [hx - 8, hy - 6], [hx - 1, hy - 11], [hx + 8, hy - 10], [hx + 16, hy - 6], [hx + 18, hy - 2], [hx + 12, hy - 1], [hx + 7, hy + 1], [hx + 7, hy + 7], [hx + 12, hy + 10], [hx + 6, hy + 11], [hx - 3, hy + 10]], (x, v) => (x > hx + 9 || v > hy + 4 ? cream : x < hx - 5 ? lit(brown, 0.8) : brown)); q.ellipse(hx + 5, hy - 5, 3.2, 3.2, cream); q.ellipse(hx + 5, hy - 5, 2.4, 2.6, INK); q.rect(hx + 5, hy - 7, 2, 1, WHITE); q.rect(hx + 16, hy - 6, 3, 2, pink); q.rect(hx + 14, hy - 1, 3, 4, WHITE); q.rect(hx + 15, hy - 1, 1, 4, lit(cream, 0.8)) })
      before(p, q => limb(q, [[hx - 3, hy - 5], [hx - 14, hy - 5 + flap * 0.4], [hx - 27, hy + 1 + flap]], 6.5, brown, 7.5)); before(p, q => limb(q, [[hx - 12, hy - 4 + flap * 0.4], [hx - 25, hy + 1.5 + flap]], 2.5, pink))
      joey(p, cx + 7, y + 7, brown, 1, false); joey(p, cx + 13, y + 14, tan, 1, true); before(p, q => q.poly([[cx + 1, y + 11], [cx + 8, y + 13], [cx + 17, y + 18], [cx + 10, y + 21], [cx, y + 19]], lit(cream, 0.9)))
      before(p, q => leg(q, cx - 5, s, dark)); return
    }
    const cx = 38, y = 41 + up, hy = 17 + up
    if (!back) before(p, q => { const t = sweep([[cx - 12, 58, 7], [cx - 22, 62, 6], [cx - 28, 57 - flap, 5], [cx - 24, 52 - flap, 3]], 7); for (const [a, b, w] of t) q.ellipse(a, b, w / 2, w / 2, a < cx - 24 ? tan : brown) })
    const ears = () => { for (const u of [-1, 1]) before(p, q => { const at: Pt[] = [[cx + u * 5, hy - 8], [cx + u * 14, hy - 10 + flap * 0.3], [cx + u * 24, hy - 2 + flap]]; limb(q, at, 6, u < 0 ? brown : lit(brown, 0.82), 8); if (!back) limb(q, [[cx + u * 13, hy - 9 + flap * 0.3], [cx + u * 23, hy - 2 + flap]], 2.4, pink, 3.4) }) }
    const leg = (u: number) => before(p, q => { const l = u * s > 0 ? 2 : 0; q.ellipse(cx + u * 13, y + 13, 7, 11, lit(u < 0 ? dark : brown, u < 0 ? 1 : 0.85)); q.rect(cx + u * 14 - 3, y + 17, 7, foot - l - y - 20, lit(u < 0 ? dark : brown, 0.9)); if (back) { q.ellipse(cx + u * 14, foot - 3 - l, 5, 3, tan) } else { q.ellipse(cx + u * 15, foot - 4 - l, 6.5, 4, lit(cream, 0.9)); toes(q, cx + u * 15, foot - l, 1) } })
    if (back) ears()
    if (back) before(p, q => { for (const u of [-1, 1]) cabbage(q, cx + u * 15, y - 7, 6, u) })
    before(p, q => { q.ellipse(cx, y, 15.5, 20, back ? ball(brown, cx, y, 15.5, 20) : (x, v) => (Math.abs(x + 0.5 - cx) > 11.5 ? brown : v > y + 13 ? lit(cream, 0.85) : cream)); if (back) { q.ellipse(cx, y + 3, 7, 14, lit(brown, 0.84)); q.ellipse(cx, y - 15, 6, 4, cream) } })
    leg(-1); leg(1)
    if (back) {
      before(p, q => { const t = sweep([[cx, y + 15, 9], [cx + 3 + s, 60, 7], [cx + 12, 61 - flap * 0.5, 6], [cx + 24, 57 - flap, 5], [cx + 28, 49 - flap, 3]], 8); for (const [a, b, w] of t) q.ellipse(a, b, w / 2, w / 2, a > cx + 20 ? tan : brown) })
      before(p, q => { q.ellipse(cx, hy, 10, 10, ball(brown, cx, hy, 10, 10)); q.ellipse(cx, hy - 4, 3, 4, cream) }); return
    }
    joey(p, cx - 6, y + 8.5, lit(brown, 1.1), 1, false); joey(p, cx + 6, y + 9.5, tan, -1, true)
    before(p, q => q.poly([[cx - 12, y + 12], [cx - 6, y + 14], [cx + 6, y + 14], [cx + 12, y + 12], [cx + 11, y + 18], [cx + 6, y + 22], [cx - 6, y + 22], [cx - 11, y + 18]], (_, v) => (v > y + 19 ? lit(cream, 0.85) : cream)))
    cabbage(p, cx - 10, y - 8, 7); cabbage(p, cx + 10, y - 8, 7, -1); cabbage(p, cx, y - 5, 7)
    for (const u of [-1, 1]) before(p, q => { const c = u < 0 ? 1 : 0.86; limb(q, [[cx + u * 14, y - 11], [cx + u * 18, y - 4], [cx + u * 10, y - 1 + u * s * 0.5]], 7, lit(u < 0 ? cream : tan, c), 5); for (const k of [0, 2, 4]) q.line(cx + u * 9, y + k - 4, cx + u * 4, y + k - 4, dark, 1) })
    ears()
    before(p, q => { q.ellipse(cx, hy, 11, 10, (x) => (Math.abs(x + 0.5 - cx) < 2.5 ? cream : x > cx + 6 ? lit(brown, 0.82) : brown)); q.ellipse(cx, hy + 4, 8.5, 5.5, cream); for (const u of [-1, 1]) { q.ellipse(cx + u * 7, hy - 3, 3, 3.4, cream); q.ellipse(cx + u * 7, hy - 3, 2.3, 2.8, INK); q.rect(cx + u * 7 - 1, hy - 5, 2, 1, WHITE) } q.rect(cx - 2, hy, 4, 2, pink) })
    cabbage(p, cx, hy + 10, 6.8); before(p, q => { q.rect(cx - 2, hy + 3, 4, 4, WHITE) }); p.rect(cx, hy + 3, 1, 4, lit(cream, 0.75))
  } },
} satisfies Record<string, Beast>
