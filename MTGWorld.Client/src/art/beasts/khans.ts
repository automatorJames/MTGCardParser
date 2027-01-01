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
/** A line through several points. */
const trail = (p: Pixels, at: Pt[], f: Fill, wide = 1) => at.forEach((a, i) => { if (i) p.line(at[i - 1][0], at[i - 1][1], a[0], a[1], f, wide) })
/** One of the Abzan's white scales in its red frame, five across and seven tall. */
const scale = (p: Pixels, x: number, y: number) => [1, 3, 5, 5, 5, 3, 1].forEach((w, j) => { const l = Math.round(x) - (w - 1) / 2; p.rect(l, Math.round(y) + j, w, 1, hex('#a8432f')); if (w > 2) p.rect(l + 1, Math.round(y) + j, w - 2, 1, hex(j < 4 ? '#fff6e6' : '#dcc9b0')) })
/** Long fur: a round of it in three tones, combed downward, with locks that stand out all about the rim. */
const shag = (p: Pixels, cx: number, cy: number, rx: number, ry: number, f: RGB, step = 0) => {
  const tone = ball(f, cx, cy, rx, ry) as (x: number, y: number) => RGB, n = Math.round((rx + ry) * 0.8)
  for (let i = 0; i < n; i++) { const a = (i / n) * Math.PI * 2, c = Math.cos(a), s = Math.sin(a), out = 2.5 + ((i * 7) % 3) + (i + step) % 2 * 0.6, x = cx + c * rx * 0.94, y = cy + s * ry * 0.94; p.poly([[x - s * 2.6, y + c * 2.6], [x + c * out, y + s * out + (c * c) * 2.5], [x + s * 2.6, y - c * 2.6]], tone(x, y)) }
  p.ellipse(cx, cy, rx, ry, (x, y) => ((x * 5 + Math.floor(y / 3) * 7 + 700) % 13 < 1 ? lit(tone(x, y), 0.8) : tone(x, y)))
}

/** Khans of Tarkir. */
export const KHANS = {
  /** A rhinoceros as big as a house, and with one on it: a tent on a wooden deck, banners on poles behind, a rider with a curved sword, and strings of white scales in red frames over its neck. It bellows. */
  siegeRhino: { w: 102, h: 88, body: 30, paint(p, view, step) {
    const back = view === 'back', e = back ? -1 : 1, cx = 50, foot = 86, s = legs(step), d = sink(step) + 2, X = (u: number) => cx + e * u
    const hide = hex('#a5835c'), dim = hex('#6d5138'), horn = hex('#d9c6a0'), wood = hex('#6e4526'), tent = hex('#b98a52'), rope = hex('#3b2a24'), red = hex('#a8432f'), maw = hex('#6b1f22')
    const leg = (q: Pixels, x: number, go: number, lift: number, f: RGB) => { const b = foot - lift; bar(q, [x, 58 + d], [x + go * 0.5, 74 - lift], 15, slab(f, x + go * 0.25 - 7, 15), 12); bar(q, [x + go * 0.5, 73 - lift], [x + go, b - 1], 12, slab(f, x + go - 6, 12), 14); q.line(x + go * 0.5 - 5, 72 - lift, x + go * 0.5 + 4, 73 - lift, lit(f, 0.66)); for (const u of [-6, -2, 2]) q.rect(x + go + u, b - 3, 3, 3, lit(horn, f === dim ? 0.6 : 0.95)) }
    const banner = (q: Pixels, x0: number, y0: number, x: number, y: number, sway: number) => { q.line(x0, y0 + d, x, y + d, wood); q.poly([[x - 2, y + d], [x + 3, y + d], [x + 3 + sway, y + 17 + d], [x + 0.5 + sway, y + 21 + d], [x - 2 + sway, y + 17 + d]], (_, v) => (v < y + d + 2 || v > y + d + 15 ? red : hex('#f3e3cf'))); q.rect(x + sway * 0.5, y + 5 + d, 1, 8, red) }
    const house = (q: Pixels, x: number, w: number) => {
      const at = (t: number, k: number): Pt => [x + w * t * (1 - 0.28 * Math.sin(k * 2.4)), 29 + d - k * (13 + 5 * t * t)]
      q.poly([at(-1, 0), at(-1, 0.35), at(-1, 0.7), at(-1, 1), [x - w * 0.5, 13 + d], [x, 3 + d], [x + w * 0.5, 13 + d], at(1, 1), at(1, 0.7), at(1, 0.35), at(1, 0)], (a, b) => (b - d < 16 && Math.abs(a - x) < (b - d - 2) * 0.9 ? (a < x ? hex('#e2c592') : hex('#ad8654')) : a < x ? lit(wood, 1.3) : wood))
      for (const t of [-1, -0.66, -0.33, 0, 0.33, 0.66, 1]) trail(q, [at(t, 0), at(t, 0.35), at(t, 0.7), at(t, 1)], t > 0.5 ? tent : hex('#d9ab68'), 2)
      trail(q, [at(-1, 0.45), at(0, 0.45), at(1, 0.45)], rope); trail(q, [at(-1, 1), [x - w * 0.5, 14 + d], [x, 16 + d], [x + w * 0.5, 14 + d], at(1, 1)], rope); q.rect(x - 0.5, 1 + d, 1, 3, wood)
    }
    const deck = (q: Pixels, x: number, w: number) => { q.rect(x - w, 29 + d, w * 2, 3, (a, b) => (b === 29 + d ? hex('#a97443') : Math.floor(a) % 5 ? wood : rope)) }
    const rider = (q: Pixels, x: number, face: number) => {
      const y = 15 + d; q.poly([[x - 4, y + 7], [x + 4, y + 7], [x + 5, y + 16], [x - 5, y + 16]], slab(hex('#4b4248'), x - 4, 9)); q.rect(x - 4, y + 11, 8, 1, red); q.rect(x - 3, y, 7, 7, hex('#c98f62')); q.rect(x - 4, y - 1, 9, 3, hex('#8d94a3')); q.rect(x - 4, y + 1, 2, 5, hex('#8d94a3')); q.rect(x - 1, y - 3, 2, 2, red)
      if (back) q.rect(x - 4, y - 1, 9, 8, hex('#767d8c')); else if (face) q.rect(x + 2, y + 3, 1, 2, INK); else for (const u of [-1, 2]) q.rect(x + u, y + 3, 1, 2, INK)
      const h: Pt = [x + e * 7, y + 5 - s]; limb(q, [[x + e * 4, y + 9], h], 3, hex('#4b4248')); q.rect(h[0] - 1, h[1] - 1, 3, 2, hex('#c98f62')); trail(q, [h, [h[0] + e * 5, h[1] - 2], [h[0] + e * 9, h[1] - 6]], hex('#e9eef5'), 2)
    }
    if (view === 'side') {
      leg(p, 27, -s * 5, s < 0 ? 2 : 0, dim); leg(p, 61, s * 5, s > 0 ? 2 : 0, dim)
      banner(p, 22, 31, 13, 11, s); banner(p, 20, 31, 5, 17, -s)
      before(p, q => house(q, 31, 15))
      before(p, q => { // The bulk of it: rump, belly and the hump of its shoulders.
        q.poly([[14, 46 + d], [18, 35 + d], [30, 32 + d], [44, 33 + d], [55, 27 + d], [66, 29 + d], [74, 38 + d], [73, 54 + d], [64, 64 + d], [40, 67 + d], [20, 65 + d], [13, 57 + d]], (x, y) => { const t = (x - 44) / 32 * 0.3 + (y - d - 47) / 20; return t < -0.5 ? lit(hide, 1.25) : t > 0.45 ? dim : (x * 3 + y * 11) % 37 < 2 ? lit(hide, 0.82) : hide })
        trail(q, [[14, 42 + d], [10, 49 + d], [9 + s, 58 + d]], dim, 2); q.rect(8 + s, 58 + d, 3, 4, rope)
      })
      before(p, q => leg(q, 22, s * 5, s > 0 ? 2 : 0, hide)); before(p, q => leg(q, 55, -s * 5, s < 0 ? 2 : 0, hide))
      before(p, q => deck(q, 31, 18)); trail(p, [[20, 32 + d], [27, 46 + d], [38, 32 + d]], rope); trail(p, [[28, 46 + d], [44, 50 + d], [48, 33 + d]], rope)
      before(p, q => rider(q, 51, 1))
      const n = step % 2, y = 2 * n + d
      before(p, q => { // The head, low and forward, with the mouth wide open.
        q.poly([[64, 30 + y], [68, 24 + y], [71, 33 + y]], dim)
        q.poly([[74, 54 + y], [84, 58 + y], [87, 64 + y + n], [79, 65 + y + n], [70, 58 + y]], lit(hide, 0.8)); q.poly([[77, 53 + y], [90, 54 + y], [86, 61 + y + n], [79, 60 + y + n]], maw); q.poly([[80, 58 + y + n], [85, 59 + y + n], [84, 61 + y + n], [80, 61 + y + n]], hex('#c9686a')); for (const u of [83, 86]) q.rect(u, 60 + y + n, 2, 2, horn)
        q.poly([[60, 36 + y], [68, 32 + y], [77, 36 + y], [88, 43 + y], [93, 48 + y], [92, 54 + y], [84, 55 + y], [76, 54 + y], [68, 58 + y], [61, 54 + y]], (a, b) => { const t = b - y - 36 - (a - 62) * 0.3; return t < 4 ? lit(hide, 1.22) : t > 14 ? lit(hide, 0.76) : hide })
        q.poly([[84, 43 + y], [93, 48 + y], [96, 35 + y], [95, 23 + y], [91, 34 + y]], (a, b) => (a < 88 + (48 - b + y) * 0.16 ? WHITE : b - y > 42 ? lit(horn, 0.75) : horn)); q.poly([[77, 38 + y], [83, 41 + y], [83, 30 + y]], horn)
        q.rect(77, 42 + y, 3, 3, INK); q.rect(78, 42 + y, 1, 1, WHITE); q.line(75, 41 + y, 80, 41 + y, dim); q.rect(90, 50 + y, 2, 2, maw); for (const u of [80, 83, 86]) q.rect(u, 54 + y, 2, 2, horn)
        q.line(70, 47 + y, 74, 53 + y, dim)
      })
      before(p, q => { q.poly([[64, 36 + y], [65, 25 + y], [71, 28 + y], [72, 35 + y]], hide); q.poly([[66, 34 + y], [67, 28 + y], [70, 31 + y], [70, 35 + y]], dim) })
      trail(p, [[50, 34 + d], [57, 42 + d], [66, 41 + y], [75, 37 + y], [85, 46 + y]], rope); trail(p, [[46, 40 + d], [56, 51 + d], [66, 50 + y], [72, 42 + y]], rope)
      for (const [x, v] of [[53, 29], [59, 27], [50, 34], [56, 34], [62, 34]]) scale(p, x, v + d)
      for (const [x, v] of [[48, 41], [53, 46], [59, 49], [65, 47], [70, 42]]) scale(p, x, v + y); for (const x of [17, 23, 29]) scale(p, x, 47 + d + (x - 17) / 6); return
    }
    const fl = s > 0 ? 3 : 0, fr = s < 0 ? 3 : 0
    for (const k of [-1, 1]) banner(p, X(k * 14), 30, X(k * 30), 10, k * s); banner(p, X(-16), 32, X(-39), 17, -s)
    before(p, q => house(q, cx, 17))
    if (!back) { leg(p, X(-11), 0, fr, dim); leg(p, X(11), 0, fl, dim) }
    before(p, q => q.ellipse(cx, 49 + d, 27, 20, ball(hide, cx, 49 + d, 27, 20)))
    before(p, q => leg(q, X(-15), 0, fl, hide)); before(p, q => leg(q, X(15), 0, fr, lit(hide, 0.88)))
    if (back) {
      before(p, q => q.ellipse(cx - 10, 52 + d, 13, 15, ball(hide, cx - 10, 52 + d, 13, 15))); before(p, q => q.ellipse(cx + 10, 52 + d, 13, 15, ball(lit(hide, 0.93), cx + 10, 52 + d, 13, 15)))
      before(p, q => { trail(q, [[cx - 1, 42 + d], [cx - 1 + s, 54 + d], [cx - 1 + s * 4, 64 + d]], dim, 3); q.rect(cx - 2 + s * 4, 64 + d, 5, 6, rope) })
      before(p, q => deck(q, cx, 21)); trail(p, [[cx - 20, 32 + d], [cx - 10, 42 + d], [cx, 33 + d], [cx + 10, 42 + d], [cx + 20, 32 + d]], rope)
      for (const u of [-20, -14, -8, 8, 14, 20]) scale(p, cx + u, 47 + d - Math.abs(u) * 0.25); return
    }
    before(p, q => deck(q, cx, 21)); before(p, q => rider(q, cx + 7, 0))
    for (const k of [-1, 1]) { trail(p, [[cx + k * 9, 33 + d], [cx + k * 17, 46 + d], [cx + k * 23, 40 + d]], rope); for (const [u, v] of [[14, 34], [20, 38], [17, 44], [22, 47]]) scale(p, cx + k * u, v + d) }
    const y = d + (step % 2) * 2, n = step % 2
    before(p, q => {
      for (const k of [-1, 1]) { q.poly([[cx + k * 7, 40 + y], [cx + k * 12, 28 + y], [cx + k * 17, 32 + y], [cx + k * 13, 43 + y]], k < 0 ? lit(hide, 1.15) : hide); q.poly([[cx + k * 10, 39 + y], [cx + k * 13, 32 + y], [cx + k * 15, 34 + y], [cx + k * 12, 41 + y]], dim) }
      q.poly([[cx - 8, 60 + y], [cx + 8, 60 + y], [cx + 7, 74 + y + n], [cx + 3, 77 + y + n], [cx - 3, 77 + y + n], [cx - 7, 74 + y + n]], lit(hide, 0.8)); q.rect(cx - 6, 62 + y, 12, 11 + n, maw); q.ellipse(cx, 72 + y, 4, 3, hex('#c9686a')); for (const u of [-5, 3]) q.rect(cx + u, 71 + y + n, 2, 3, horn)
      q.poly([[cx - 9, 37 + y], [cx + 9, 37 + y], [cx + 13, 45 + y], [cx + 10, 55 + y], [cx + 11, 62 + y], [cx + 7, 65 + y], [cx - 7, 65 + y], [cx - 11, 62 + y], [cx - 10, 55 + y], [cx - 13, 45 + y]], (a, b) => (a < cx - 6 || b - y < 40 ? lit(hide, 1.22) : a > cx + 6 ? lit(hide, 0.78) : hide))
      for (const k of [-1, 1]) { const x = cx + k * 9 - (k > 0 ? 2 : 1); q.rect(x, 47 + y, 3, 3, INK); q.rect(x, 47 + y, 1, 1, WHITE); q.line(x - 1, 46 + y - (k < 0 ? 1 : 0), x + 3, 46 + y - (k > 0 ? 1 : 0), dim); q.rect(cx + k * 7 - 1, 60 + y, 2, 2, maw) }
    })
    trail(p, [[cx - 11, 42 + y], [cx - 4, 47 + y], [cx + 4, 47 + y], [cx + 11, 42 + y]], rope)
    before(p, q => q.poly([[cx - 3, 46 + y], [cx, 37 + y], [cx + 3, 46 + y]], horn)); before(p, q => { q.poly([[cx - 5, 62 + y], [cx - 4, 52 + y], [cx, 39 + y], [cx + 4, 52 + y], [cx + 5, 62 + y]], (a, b) => (b - y > 58 ? lit(horn, 0.78) : a < cx - 1 ? WHITE : a > cx + 1 ? lit(horn, 0.84) : horn)) })
    for (const u of [-9, 9]) scale(p, cx + u, 36 + y)
  } },

  /** A mantis the color of cream with long gauzy wings, a harness on its egg of a head, and one huge foreleg folded and one hooked; on its neck a bald monk in yellow, with a spear that flies a pennant. */
  mantisRider: { w: 98, h: 90, body: 36, flies: true, paint(p, view, step) {
    const back = view === 'back', e = back ? -1 : 1, cx = 49, s = legs(step), d = sink(step) * 2, X = (u: number) => cx + e * u
    const shell = hex('#e3c8a4'), dim = hex('#a47e5e'), pale = hex('#fbeed6'), strap = hex('#4a352c'), robe = hex('#e0a62c'), skin = hex('#c98f62'), blue = hex('#35506e'), red = hex('#bf3d2a')
    const wing = (q: Pixels, x: number, y: number, dx: number, dy: number, t: number) => { const n = Math.hypot(dx, dy), u = -dy / n, v = dx / n, at = (k: number, w: number): Pt => [x + dx * k + u * w, y + dy * k + v * w]
      q.poly([at(0, -2), at(0.3, -5), at(0.7, -7), at(0.94, -5), at(1, 0), at(0.9, 5), at(0.6, 6), at(0.25, 3), at(0, 2)], (a, b) => { const k = ((a - x) * dx + (b - y) * dy) / n / n, w = (a - x) * u + (b - y) * v; return Math.abs(w - 2 * k) < 0.5 || Math.abs(w + 3.5 * k) < 0.5 ? lit(hex('#c99a78'), t) : Math.floor(k * 9) % 3 === 0 && (Math.floor(a) + Math.floor(b)) % 2 ? lit(hex('#e8c9ae'), t) : k < 0.3 ? lit(hex('#f0c9ae'), t) : lit(hex('#f7ecd4'), t) }) }
    const thin = (q: Pixels, at: Pt[], t = 1) => { trail(q, at, lit(hex('#c49a74'), t), 2); const l = at[1]; q.rect(l[0], l[1], 2, 2, lit(dim, t)) }
    /** The spear, from its foot to its head, and the cloth that flies from it. */
    const spear = (q: Pixels, a: Pt, b: Pt) => { const n = Math.hypot(b[0] - a[0], b[1] - a[1]), u = (b[0] - a[0]) / n, v = (b[1] - a[1]) / n; bar(q, a, b, 2, hex('#5d3a28')); q.poly([[b[0] - v * 2.5, b[1] + u * 2.5], [b[0] + u * 8, b[1] + v * 8], [b[0] + v * 2.5, b[1] - u * 2.5]], hex('#e9eef5')); const w = Math.sign(u) || 1; q.poly([[b[0], b[1]], [b[0] - w * 4, b[1] + 8 + s], [b[0] + w * 4, b[1] + 11 - s], [b[0] + w * 4, b[1] + 4]], hex('#d8cba8')); trail(q, [a, [a[0] - w * 4, a[1] + 2 + s], [a[0] - w * 8, a[1] + 1 - s]], red, 2) }
    const monk = (q: Pixels, x: number, y: number, side: boolean) => {
      q.poly([[x - 6, y + 9], [x + 6, y + 9], [x + 6, y + 18], [x + 9, y + 26], [x - 9, y + 26], [x - 6, y + 18]], (a, b) => (b > y + 16 && b < y + 19 ? blue : a < x - 2 ? lit(robe, 1.25) : a > x + 2 ? lit(robe, 0.72) : robe)); if (!back) q.line(x - 4, y + 9, x + 2, y + 16, lit(robe, 0.6))
      q.rect(x - 4, y, 9, 9, (a, b) => (a < x - 1 && b < y + 3 ? lit(skin, 1.3) : a > x + 2 ? lit(skin, 0.8) : skin)); q.rect(x - 3, y - 1, 7, 1, lit(skin, 1.25)); if (back) return
      if (side) { q.rect(x + 3, y + 4, 1, 2, INK); q.rect(x + 2, y + 2, 3, 1, strap); q.rect(x + 3, y + 8, 2, 3, strap); q.rect(x - 1, y + 4, 2, 2, lit(skin, 0.7)) } else { for (const k of [-2, 2]) { q.rect(x + k, y + 4, 1, 2, INK); q.rect(x + k - (k < 0 ? 1 : 0), y + 3, 2, 1, strap) } q.rect(x, y + 8, 1, 3, strap); q.rect(x - 1, y + 7, 3, 1, strap) }
    }
    const sharp = (q: Pixels, a: Pt, b: Pt, n: number, out: number) => { for (let i = 0; i < n; i++) { const t = (i + 0.5) / n, x = a[0] + (b[0] - a[0]) * t, y = a[1] + (b[1] - a[1]) * t; q.poly([[x - 1.5, y], [x + 1.5, y], [x - 0.5, y + out]], strap) } }
    const round = (c: number, w: number): Fill => x => (x < c - w * 0.2 ? pale : x > c + w * 0.25 ? lit(shell, 0.74) : shell)
    if (view === 'side') {
      const f = s * 5
      wing(p, 40, 50 + d, -14, -40 - f, 0.78); wing(p, 40, 50 + d, -34, -20 + f, 0.78)
      thin(p, [[38, 62 + d], [44, 70 + d], [40 - s, 86]], 0.7); thin(p, [[30, 64 + d], [24, 70 + d], [18 + s, 86]], 0.7)
      before(p, q => { q.poly([[46, 54 + d], [40, 68 + d], [26, 75 + d + s], [12, 76 + d + s], [7, 72 + d + s], [18, 64 + d], [34, 54 + d]], (x, y) => ((x + Math.floor(y / 2) + 60) % 7 < 1 ? dim : y - d > 69 - (x - 20) * 0.2 ? lit(shell, 0.76) : y - d < 62 - (x - 20) * 0.3 ? pale : shell)) })
      before(p, q => limb(q, [[66, 50 + d], [74, 61 + d + s], [86, 58 + d + s], [87, 71 + d + s]], 6, lit(shell, 0.66), 4))
      before(p, q => bar(q, [42, 60 + d], [66, 41 + d], 13, (x, y) => (x + y * 0.3 - d * 0.3 > 78 ? lit(shell, 0.8) : (x - y + 200) % 9 < 1 ? dim : y - d < 74 - x * 0.5 ? pale : shell), 10))
      before(p, q => wing(q, 42, 50 + d, -25, -37 - f, 1)); before(p, q => wing(q, 40, 54 + d, -38, -6 + f, 1))
      before(p, q => monk(q, 53, 15 + d, true)); before(p, q => { q.poly([[48, 38 + d], [59, 36 + d], [62, 48 + d], [57, 50 + d]], lit(robe, 0.85)); q.rect(57, 49 + d, 6, 3, strap) })
      before(p, q => spear(q, [44, 37 + d], [72, 8 + d])); before(p, q => { limb(q, [[51, 26 + d], [57, 30 + d], [62, 20 + d]], 4, robe, 3.4); q.rect(61, 17 + d, 3, 3, skin) })
      thin(p, [[44, 62 + d], [36, 72 + d], [33 - s, 87]]); thin(p, [[48, 60 + d], [54, 74 + d], [50 + s, 87]])
      before(p, q => { q.ellipse(75, 40 + d, 11, 6.5, (_, y) => (y - d < 38 ? pale : y - d > 42 ? lit(shell, 0.78) : shell)); q.poly([[81, 36 + d], [89, 42 + d], [85, 47 + d], [78, 46 + d]], shell); q.rect(85, 46 + d, 3, 2, dim); q.ellipse(80, 39 + d, 3, 2.6, hex('#5b3c46')); q.rect(79, 37 + d, 2, 1, WHITE); trail(q, [[72, 34 + d], [74, 40 + d], [73, 46 + d]], strap); q.line(74, 41 + d, 84, 44 + d, strap) })
      trail(p, [[82, 35 + d], [88, 29 + d + s], [95, 31 + d + s]], pale); trail(p, [[79, 34 + d], [84, 26 + d - s], [92, 25 + d - s]], shell)
      trail(p, [[72, 46 + d], [66, 45 + d], [60, 36 + d]], strap)
      before(p, q => { const y = d - s; sharp(q, [66, 70 + y], [80, 66 + y], 4, 5); sharp(q, [82, 74 + y], [84, 80 + y], 1, 3); limb(q, [[58, 50 + d], [61, 64 + y]], 7, shell, 8); bar(q, [60, 65 + y], [82, 61 + y], 10, (_, b) => (b - y < 61 ? pale : b - y > 65 ? lit(shell, 0.74) : shell), 9); q.ellipse(83, 61 + y, 5, 5, pale); limb(q, [[85, 63 + y], [87, 73 + y], [81, 82 + y]], 6, round(85, 6), 2) }); return
    }
    const f = s * 4
    for (const k of [-1, 1]) { const g = back ? 1 : 0.9; wing(p, cx + k * 5, 48 + d, k * 27, -36 - f, g); wing(p, cx + k * 5, 50 + d, k * 39, -19 - f * 0.5, g * 0.94); thin(p, [[cx + k * 6, 62 + d], [cx + k * 18, 58 + d], [cx + k * 25 + s, 86]], 0.8); thin(p, [[cx + k * 4, 66 + d], [cx + k * 12, 70 + d], [cx + k * 14 - s, 87]], 0.8) }
    const fore = (q: Pixels) => { // The folded one, a pillar as in the painting, and the hooked one.
      const a = X(-22), y = d + s, z = d - s
      limb(q, [[X(-5), 53 + d], [X(-14), 60 + d]], 7, lit(shell, 0.8), 6); q.ellipse(a, 51 + y, 6, 7, round(a, 12)); q.poly([[a - 6, 51 + y], [a + 6, 51 + y], [a + 5, 76 + y], [a + 2, 83 + y], [a - 3, 83 + y], [a - 5, 74 + y]], round(a, 12)); q.line(a + 1, 50 + y, a + 2, 80 + y, dim)
      sharp(q, [X(14), 67 + z], [X(30), 66 + z], 4, 5); limb(q, [[X(5), 53 + d], [X(10), 63 + z]], 7, lit(shell, 0.85), 8); bar(q, [X(9), 63 + z], [X(34), 60 + z], 10, (_, v) => (v - z < 60 ? pale : v - z > 64 ? lit(shell, 0.74) : shell), 9); q.ellipse(X(35), 61 + z, 5, 5, shell); limb(q, [[X(37), 64 + z], [X(38), 74 + z], [X(31), 82 + z]], 6, round(X(37), 6), 2)
    }
    if (back) {
      fore(p); before(p, q => spear(q, [X(-9), 33 + d], [X(20), 7 + d]))
      before(p, q => { q.ellipse(cx, 37 + d, 11, 6, shell) }); before(p, q => monk(q, cx, 16 + d, false)); before(p, q => { limb(q, [[X(5), 27 + d], [X(9), 29 + d], [X(12), 18 + d]], 4, lit(robe, 0.85), 3.4); q.rect(X(12) - 1, 14 + d, 3, 3, skin) })
      before(p, q => { q.poly([[cx - 7, 43 + d], [cx + 7, 43 + d], [cx + 8, 58 + d], [cx + 6, 74 + d], [cx, 85 + d * 0.5], [cx - 6, 74 + d], [cx - 8, 58 + d]], (x, y) => (Math.floor(y - d) % 6 === 0 ? dim : x < cx - 2 ? pale : x > cx + 3 ? lit(shell, 0.76) : shell)); q.rect(cx - 7, 42 + d, 14, 2, strap) })
      before(p, q => { for (const k of [-1, 1]) q.poly([[cx + k, 47 + d], [cx + k * 8, 46 + d], [cx + k * 10, 54 + d], [cx + k * 5, 60 + d]], hex('#f0c9ae')) }); return
    }
    before(p, q => q.poly([[cx - 6, 62 + d], [cx + 6, 62 + d], [cx + 5, 76 + d], [cx, 84 + d * 0.5], [cx - 5, 76 + d]], (x, y) => (Math.floor(y - d) % 5 === 0 ? dim : x < cx ? shell : lit(shell, 0.76))))
    before(p, q => q.poly([[cx - 5, 40 + d], [cx + 5, 40 + d], [cx + 8, 54 + d], [cx + 5, 68 + d], [cx - 5, 68 + d], [cx - 8, 54 + d]], (x, y) => (Math.floor(y - d) % 8 === 0 ? dim : x < cx - 3 ? pale : x > cx + 3 ? lit(shell, 0.74) : shell)))
    before(p, q => monk(q, cx, 9 + d, false)); before(p, q => spear(q, [cx - 13, 33 + d], [cx + 19, 7 + d])); before(p, q => { limb(q, [[cx - 6, 21 + d], [cx - 11, 26 + d], [cx - 7, 29 + d]], 4, lit(robe, 1.15), 3.4); q.rect(cx - 8, 27 + d, 3, 3, skin); limb(q, [[cx + 6, 21 + d], [cx + 11, 21 + d], [cx + 13, 15 + d]], 4, lit(robe, 0.85), 3.4); q.rect(cx + 12, 11 + d, 3, 3, skin) })
    before(p, fore)

    before(p, q => { q.poly([[cx - 13, 38 + d], [cx - 8, 33 + d], [cx + 8, 33 + d], [cx + 13, 38 + d], [cx + 9, 45 + d], [cx + 3, 51 + d], [cx - 3, 51 + d], [cx - 9, 45 + d]], (x, y) => (y - d < 36 ? pale : x > cx + 5 ? lit(shell, 0.78) : shell)); for (const k of [-1, 1]) { q.ellipse(cx + k * 10, 39 + d, 4, 4.4, hex('#5b3c46')); q.rect(cx + k * 10 - 2, 36 + d, 2, 2, WHITE) } trail(q, [[cx - 6, 34 + d], [cx - 3, 40 + d], [cx - 7, 45 + d]], strap); trail(q, [[cx + 5, 34 + d], [cx + 2, 40 + d], [cx + 6, 45 + d]], strap); q.line(cx - 3, 40 + d, cx + 2, 40 + d, strap); q.rect(cx - 2, 46 + d, 4, 1, dim); q.rect(cx - 2, 49 + d, 1, 3, dim); q.rect(cx + 1, 49 + d, 1, 3, dim) })
    before(p, q => { trail(q, [[cx - 4, 34 + d], [cx - 13, 29 + d + s], [cx - 23, 31 + d + s], [cx - 29, 37 + d + s]], pale); trail(q, [[cx + 3, 34 + d], [cx + 14, 29 + d - s], [cx + 24, 32 + d - s], [cx + 30, 39 + d - s]], pale) })
  } },

  /** A monk at a run: black hair and one long braid flying behind, a white horn at the temple, a bronze wing of a shoulder plate, a wine-red coat with cream sleeves and sash, and a spear held low with ribbons on it. */
  monasterySwiftspear: { w: 84, h: 62, body: 48, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = 42, s = legs(step), d = sink(step), X = (u: number) => cx + e * u, w = [0, 1, 0, -1][step]
    const skin = hex('#f0bd92'), hair = hex('#2c1d26'), shine = hex('#5c3b46'), coat = hex('#7a2f2c'), cream = hex('#f2d685'), bronze = hex('#a8622f'), boot = hex('#8f5a2c'), ribbon = hex('#d9693a'), wood = hex('#4f2f2a')
    const P = (q: Pixels, pts: Pt[], f: Fill) => q.poly(pts.map(([u, v]) => [X(u), v + d] as Pt), f)
    /** A ribbon from one place toward another, in waves that run along it. */
    const wave = (q: Pixels, a: Pt, b: Pt, high: number, f: RGB) => { const n = Math.hypot(b[0] - a[0], b[1] - a[1]), at: Pt[] = []; for (let i = 0; i <= 16; i++) { const t = i / 16, k = Math.sin(t * 9 - step * 1.57) * high * Math.min(1, t * 2.5); at.push([X(a[0] + (b[0] - a[0]) * t - ((b[1] - a[1]) / n) * k), a[1] + d + (b[1] - a[1]) * t + ((b[0] - a[0]) / n) * k]) } trail(q, at, f) }
    /** A leg in wide trousers, tied in below the knee. */
    const leg = (q: Pixels, hip: Pt, knee: Pt, ankle: Pt, t: number) => { limb(q, [hip, knee], 8, (x, y) => (x + y * 0.4 < (hip[0] + knee[0]) / 2 + (hip[1] + knee[1]) * 0.2 - 2 ? lit(cream, 1.3 * t) : (x + y) % 6 < 1 ? lit(cream, 0.7 * t) : lit(cream, t)), 9); limb(q, [[knee[0], knee[1] + 2], ankle], 5, (_, y) => (Math.floor(y) % 3 ? lit(boot, t) : lit(boot, 0.6 * t)), 4); q.rect(ankle[0] - 2, ankle[1], side ? 7 : 5, 3, lit(hex('#5b3524'), t)) }
    const lance = (q: Pixels, a: Pt, b: Pt) => { const A: Pt = [X(a[0]), a[1] + d], B: Pt = [X(b[0]), b[1] + d], n = Math.hypot(B[0] - A[0], B[1] - A[1]), u = (B[0] - A[0]) / n, v = (B[1] - A[1]) / n; bar(q, A, B, 2, wood); q.poly([[B[0] - v * 3, B[1] + u * 3], [B[0] + u * 10, B[1] + v * 10], [B[0] + v * 3, B[1] - u * 3]], (x, y) => ((x - B[0]) * -v + (y - B[1]) * u < 0 ? WHITE : hex('#b9c4d6'))); bar(q, [B[0] - u * 3, B[1] - v * 3], B, 4, ribbon) }
    /** All that flies from her head: the loose hair, and the braid in a loop above it, out along u from (0, 0). */
    const mane = (q: Pixels, x: number, y: number, k: number) => {
      const at = (u: number, v: number): Pt => [x + k * u, y + d + v]
      for (const [v, l, z] of [[-1, 17, -3], [2, 20, 1], [5, 19, 5], [8, 14, 10]]) q.poly([at(0, v - 3), at(l * 0.55, v - 2 + w), at(l, v + z * 0.5 - w), at(l * 0.5, v + 3 + w), at(0, v + 4)], v % 2 ? hair : shine)
      const b: Pt[] = [at(-2, -5), at(4, -9 - w), at(11, -9), at(15, -4 + w), at(20, -2 + w), at(25, -5 - w)]; limb(q, b, 4, (a, c) => ((Math.floor(a) + Math.floor(c)) % 4 < 1 ? shine : hair), 2.6); const t = b[5]; q.line(t[0], t[1], t[0] + k * 3, t[1] - 1, bronze, 2); q.ellipse(at(3, -9 - w)[0], at(3, -9 - w)[1], 1.6, 2, bronze)
    }
    if (side) {
      before(p, q => mane(q, cx - 1, 15, -1))
      leg(p, [cx - 2, 38 + d], [cx - 2 - s * 7, 45 + d], [cx - 4 - s * 11, s > 0 ? 53 : 57], 0.68)
      before(p, q => leg(q, [cx, 38 + d], [cx + 2 + s * 7, 45 + d], [cx + s * 11, s < 0 ? 53 : 57], 1))
      before(p, q => lance(q, [-23, 29], [27, 39]))
      before(p, q => { P(q, [[-6, 32], [-3, 36], [-15, 42 + w], [-22, 39 - w], [-14, 37]], cream); P(q, [[-5, 34], [-2, 38], [-10, 47 - w], [-16, 46 + w]], lit(coat, 0.8)) })
      before(p, q => { P(q, [[-5, 21], [4, 21], [6, 27], [4, 33], [6, 41], [0, 39], [-5, 42], [-5, 33]], (x, y) => (y - d > 30 && y - d < 34 ? (y - d > 32 ? lit(cream, 0.8) : cream) : x < cx - 2 ? lit(coat, 1.2) : x > cx + 2 ? lit(coat, 0.75) : coat)); q.line(cx + 4, 21 + d, cx, 30 + d, cream) })
      before(p, q => { P(q, [[-4, 24], [2, 23], [11, 31], [8, 34], [2, 33], [-1, 41 + w], [-4, 36], [-8, 39 - w], [-5, 30]], (x, y) => ((x * 2 + y) % 9 < 2 ? lit(cream, 0.72) : x < cx ? lit(cream, 1.25) : cream)); P(q, [[8, 30], [13, 33], [12, 37], [8, 35]], boot); q.rect(cx + 12, 34 + d, 3, 3, skin) })
      before(p, q => P(q, [[-9, 18], [-3, 19], [4, 21], [4, 26], [-2, 28], [-7, 24]], (x, y) => ((x + y) % 4 < 1 ? lit(bronze, 0.6) : y - d < 21 ? lit(bronze, 1.3) : bronze)))
      before(p, q => {
        q.rect(cx - 1, 18 + d, 4, 4, lit(skin, 0.8)); q.rect(cx - 4, 8 + d, 11, 11, skin); q.rect(cx + 7, 14 + d, 1, 2, skin); q.rect(cx - 2, 18 + d, 8, 1, lit(skin, 0.85)); q.rect(cx - 5, 6 + d, 10, 4, hair); q.rect(cx - 6, 8 + d, 6, 9, hair); q.rect(cx - 3, 6 + d, 6, 1, shine); q.rect(cx + 1, 8 + d, 5, 2, hair)
        q.rect(cx + 4, 12 + d, 2, 3, INK); q.rect(cx + 4, 12 + d, 1, 1, WHITE); q.rect(cx + 3, 10 + d, 4, 1, hair); q.rect(cx + 5, 17 + d, 2, 1, hex('#b53b3b')); q.rect(cx, 14 + d, 2, 3, lit(skin, 0.8)); q.poly([[cx - 2, 12 + d], [cx + 1, 9 + d], [cx + 4, 8 + d], [cx + 1, 12 + d]], WHITE)
      })
      before(p, q => { wave(q, [26, 37], [6, 22], 2.5, ribbon); wave(q, [26, 40], [10, 47], 2, ribbon) }); return
    }
    if (!back) before(p, q => mane(q, cx + 2, 14, 1))
    const fl = s > 0 ? 3 : 0, fr = s < 0 ? 3 : 0
    if (!back) before(p, q => P(q, [[3, 32], [7, 33], [16, 42 + w], [14, 47], [7, 42]], lit(coat, 0.75)))
    leg(p, [X(-4), 38 + d], [X(-7), 45 + d - fl], [X(-9), 57 - fl], back ? 0.85 : 1); before(p, q => leg(q, [X(4), 38 + d], [X(8), 45 + d - fr], [X(9), 57 - fr], back ? 1 : 0.85))
    const spear = (q: Pixels) => { lance(q, [25, 28], [-26, 40]); wave(q, [-24, 38], [-27, 10], 3, ribbon); wave(q, [-22, 39], [-16, 8], 2.5, lit(ribbon, 1.3)) }
    const arms = () => {
      before(p, q => { P(q, [[7, 22], [11, 26], [12, 32], [7, 33], [5, 27]], back ? cream : lit(cream, 0.8)); q.rect(X(10) - 1, 31 + d, 3, 3, skin); P(q, [[9, 27], [13, 30], [17, 39 - w], [11, 35]], lit(cream, 0.9)) })
      before(p, q => { P(q, [[-6, 23], [-10, 24], [-17, 31], [-19, 34], [-16, 36], [-15, 43 + w], [-11, 36 - w], [-9, 39 + w], [-5, 31]], (x, y) => ((x * 2 + y) % 9 < 2 ? lit(cream, 0.72) : y - d < 30 ? lit(cream, 1.25) : cream)); P(q, [[-16, 31], [-20, 33], [-20, 37], [-15, 36]], boot); q.rect(X(-20) - 1, 35 + d, 3, 3, skin) })
      before(p, q => P(q, [[-4, 20], [-9, 19], [-15, 15], [-14, 22], [-10, 27], [-5, 26]], (x, y) => ((x + y) % 4 < 1 ? lit(bronze, 0.6) : y - d < 21 ? lit(bronze, 1.3) : bronze)))
    }
    before(p, spear); if (back) arms()
    before(p, q => {
      P(q, [[-6, 20], [6, 20], [6, 27], [5, 31], [7, 40], [2, 37], [0, 40], [-3, 37], [-7, 40], [-5, 31]], (x, y) => (y - d > 29 && y - d < 34 ? (y - d > 32 ? lit(cream, 0.75) : cream) : x < cx - 2 ? lit(coat, 1.2) : x > cx + 2 ? lit(coat, 0.75) : coat))
      if (!back) { q.poly([[cx - 2, 20 + d], [cx + 2, 20 + d], [cx, 23 + d]], skin); q.line(cx - 4, 20 + d, cx + 2, 28 + d, cream); q.line(cx + 4, 20 + d, cx + 1, 25 + d, cream) } P(q, [[-3, 33], [1, 33], [-1, 46 + w], [-5, 44]], cream)
    })
    if (!back) arms()
    before(p, q => {
      q.rect(cx - 6, 8 + d, 12, 11, (x, _) => (x > cx + 3 ? lit(skin, 0.84) : skin)); q.rect(cx - 4, 19 + d, 8, 1, lit(skin, 0.85)); q.rect(cx - 6, 5 + d, 12, 4, hair); q.rect(cx - 4, 4 + d, 8, 1, shine); q.rect(cx - 7, 7 + d, 2, 9, hair); q.rect(cx + 5, 7 + d, 3, 11, hair)
      if (back) { q.rect(cx - 7, 6 + d, 14, 13, (x, y) => ((x * 3 + Math.floor(y / 4)) % 7 < 1 ? shine : hair)); return }
      q.rect(cx - 5, 9 + d, 3, 1, hair); q.rect(cx + 3, 9 + d, 2, 1, hair); for (const u of [-4, 2]) { q.rect(cx + u, 12 + d, 2, 3, INK); q.rect(cx + u, 12 + d, 1, 1, WHITE); q.rect(cx + u - (u < 0 ? 1 : 0), 11 + d, 3, 1, hair) } q.rect(cx - 1, 17 + d, 2, 1, hex('#b53b3b')); q.poly([[cx + 4, 12 + d], [cx + 4, 8 + d], [cx + 8, 4 + d], [cx + 7, 10 + d]], WHITE)
    })
    if (back) before(p, q => mane(q, cx, 14, -1))
  } },

  /** A great white shaggy ogre of the snows with a purple face that is mostly mouth and tusks, bare purple arms, an orange disc strapped to one shoulder, skulls at its belt, and a long black blade in each fist. It snows on it. */
  savageKnuckleblade: { w: 104, h: 82, body: 37, paint(p, view, step) {
    const back = view === 'back', e = back ? -1 : 1, cx = 52, foot = 80, s = legs(step), d = sink(step), X = (u: number) => cx + e * u
    const fur = hex('#dfe5e8'), grey = hex('#93a5b2'), skin = hex('#9a5f6c'), deep = hex('#5f3646'), tusk = hex('#f3dfae'), black = hex('#33323e'), edge = hex('#7e8799'), disc = hex('#e0762f'), maw = hex('#4d1420')
    const arm = (q: Pixels, at: Pt[], t: number, wide = 11) => limb(q, at, wide, (x, y) => { const k = (x * 2 + y * 3) % 23; return k < 2 ? lit(skin, 0.75 * t) : y < at[0][1] - 1 || x < at[1][0] - 2 ? lit(skin, 1.18 * t) : lit(skin, t) }, 8)
    /** A fist about a grip, and the blade that runs out of the bottom of it. */
    const fist = (q: Pixels, [x, y]: Pt, dx: number, dy: number, t = 1) => {
      const n = Math.hypot(dx, dy), u = dx / n, v = dy / n, at = (a: number, b: number): Pt => [x + u * a - v * b, y + v * a + u * b], k = Math.sign(dx) || 1
      q.poly([at(-7, -3), at(6, -3), at(n * 0.55, -3.5), at(n, k * 2.5), at(n * 0.5, 2.5), at(6, 3), at(-7, 2)], (a, b) => { const w = ((a - x) * -v + (b - y) * u) * k; return w < -1.6 ? lit(edge, t) : (Math.floor(a) * 3 + Math.floor(b) * 5) % 11 < 1 ? lit(black, 0.6 * t) : lit(black, t) })
      q.ellipse(x, y, 5.5, 5, lit(skin, 1.1 * t)); for (const a of [-3, 0, 3]) { const c = at(a, 0); q.line(c[0] - v * 3, c[1] + u * 3, c[0] + v * 2, c[1] - u * 2, lit(deep, t)) }
    }
    const foot1 = (q: Pixels, x: number, lift: number, t: number, go = 0) => { const f = foot - lift; shag(q, x + go * 0.4, 63 - lift + d, 8.5, 11, lit(grey, t), step); q.ellipse(x + go, f - 2.5, 8, 3.5, lit(skin, t)); for (const u of [-6, -1, 4]) q.rect(x + go + u + (view === 'side' ? 2 : 0), f - 2, 2, 2, lit(tusk, t)) }
    const skull = (q: Pixels, x: number, y: number) => { q.rect(x - 2, y, 6, 4, hex('#d6cdb4')); q.rect(x - 1, y + 4, 4, 2, hex('#b0a68c')); q.rect(x - 1, y + 2, 1, 2, INK); q.rect(x + 2, y + 2, 1, 2, INK) }
    const badge = (q: Pixels, x: number, y: number, rx = 5) => { q.ellipse(x, y, rx, 5, hex('#8f6b3c')); q.ellipse(x, y, rx - 1, 4, disc); q.rect(x - 2, y - 2, 2, 1, lit(disc, 1.5)); q.rect(x, y + 1, 2, 1, lit(disc, 0.7)) }
    const wide = step % 2
    if (view === 'side') {
      before(p, q => { arm(q, [[60, 34 + d], [77, 41 + d], [88, 28 + d - s]], 0.78, 10); fist(q, [88, 23 + d - s], 11, 25, 0.8) })
      before(p, q => shag(q, 77, 43 + d, 5, 5, lit(grey, 0.8), step))
      before(p, q => foot1(q, 50, s < 0 ? 3 : 0, 0.7, -s * 9)); before(p, q => foot1(q, 48, s > 0 ? 3 : 0, 1, s * 9))
      before(p, q => { shag(q, 47, 44 + d, 15, 18, grey, step); shag(q, 48, 32 + d, 17, 15, fur, step) })
      before(p, q => { q.line(40, 57 + d, 62, 53 + d, deep, 2); skull(q, 60, 54 + d) })
      before(p, q => shag(q, 60, 23 + d, 10, 12, fur, step))
      before(p, q => { const y = d; // The face in profile: brow, snub nose, and a jaw that drops.
        q.poly([[59, 16 + y], [68, 15 + y], [74, 21 + y], [72, 25 + y], [63, 27 + y], [62, 34 + y + wide], [72, 35 + y + wide], [71, 39 + y + wide], [61, 40 + y + wide], [57, 32 + y]], (a, b) => (b - y < 19 ? lit(skin, 1.25) : a < 62 ? lit(skin, 0.8) : skin)); q.poly([[62, 26 + y], [72, 25 + y], [71, 35 + y + wide], [63, 35 + y + wide]], maw); q.rect(64, 33 + y + wide, 5, 2, hex('#b0505c'))
        q.rect(66, 20 + y, 3, 2, hex('#bfe9ff')); q.rect(68, 20 + y, 1, 2, INK); q.line(63, 17 + y, 70, 19 + y, deep, 2); q.line(63, 16 + y, 70, 18 + y, deep); q.rect(72, 22 + y, 1, 2, deep); q.line(61, 23 + y, 65, 25 + y, deep); q.poly([[69, 25 + y], [73, 25 + y], [72, 31 + y]], tusk); q.poly([[69, 36 + y + wide], [73, 36 + y + wide], [74, 29 + y + wide]], tusk); q.rect(65, 25 + y, 2, 3, tusk)
      })
      before(p, q => { arm(q, [[47, 29 + d], [44 - s * 2, 43 + d], [57 - s * 4, 50 + d]], 1, 12); q.line(40, 32 + d, 53, 33 + d, deep, 2) }); before(p, q => shag(q, 44 - s * 2, 45 + d, 5, 5, fur, step))
      before(p, q => shag(q, 46, 21 + d, 9, 5, fur, step)); before(p, q => badge(q, 47, 28 + d)); before(p, q => fist(q, [60 - s * 4, 51 + d], 25, 13)); return
    }
    const fl = s > 0 ? 3 : 0, fr = s < 0 ? 3 : 0
    const low = () => { const w = d + s * 2; before(p, q => arm(q, [[X(-21), 29 + d], [X(-31), 41 + w], [X(-20), 50 + w]], back ? 0.88 : 1.05, 13)); before(p, q => shag(q, X(-32), 46 + w, 4.5, 5, fur, step)); before(p, q => fist(q, [X(-17), 50 + w], e * -28, 15, back ? 0.88 : 1)) }
    const high = () => { const w = d - s * 2; before(p, q => arm(q, [[X(20), 27 + d], [X(32), 28 + w], [X(33), 15 + w]], back ? 1.05 : 0.88, 12)); before(p, q => shag(q, X(33), 32 + w, 5, 5, fur, step)); before(p, q => fist(q, [X(33), 11 + w], e * 14, 27, back ? 1 : 0.9)) }
    before(p, q => foot1(q, X(-11), fl, back ? 0.9 : 1)); before(p, q => foot1(q, X(11), fr, back ? 1 : 0.88))
    if (back) { low(); high() }
    before(p, q => { shag(q, cx, 46 + d, 18, 17, back ? lit(fur, 0.9) : grey, step); shag(q, cx, 33 + d, 22, 15, fur, step) })
    if (!back) { before(p, q => { q.line(cx - 14, 58 + d, cx + 14, 56 + d, deep, 2); q.line(cx - 14, 59 + d, cx + 14, 57 + d, deep, 2) }); before(p, q => skull(q, cx + 3, 58 + d)); before(p, q => skull(q, cx + 11, 56 + d)) }
    else before(p, q => q.line(cx - 15, 58 + d, cx + 15, 58 + d, deep, 3))
    before(p, q => { q.poly([[cx - 9, 14 + d], [cx - 6, 6 + d], [cx - 3, 8 + d], [cx, 2 + d], [cx + 3, 7 + d], [cx + 7, 5 + d], [cx + 9, 14 + d]], lit(fur, 1.2)); shag(q, cx, 25 + d, 14, 15, back ? lit(fur, 1.1) : fur, step) })
    if (!back) before(p, q => { const y = d, j = y + wide
      q.poly([[cx - 8, 15 + y], [cx + 8, 15 + y], [cx + 10, 22 + y], [cx + 9, 38 + j], [cx + 5, 42 + j], [cx - 5, 42 + j], [cx - 9, 38 + j], [cx - 10, 22 + y]], (a, b) => (b - y < 18 ? lit(skin, 1.3) : a > cx + 5 ? lit(skin, 0.78) : skin))
      q.poly([[cx - 7, 27 + y], [cx + 7, 27 + y], [cx + 7, 37 + j], [cx + 4, 39 + j], [cx - 4, 39 + j], [cx - 7, 37 + j]], maw); q.ellipse(cx, 37 + j, 4, 2, hex('#b0505c'))
      for (const k of [-1, 1]) { const x = cx + k * 5; q.rect(x - 1, 20 + y, 3, 2, hex('#bfe9ff')); q.rect(x, 20 + y, 1, 2, INK); q.line(cx + k * 8, 17 + y, cx + k * 2, 20 + y, deep, 1); q.line(cx + k * 8, 16 + y, cx + k * 2, 19 + y, deep); q.poly([[cx + k * 7, 26 + y], [cx + k * 3, 26 + y], [cx + k * 5, 33 + y]], tusk); q.poly([[cx + k * 8, 40 + j], [cx + k * 4, 40 + j], [cx + k * 8.5, 31 + j]], tusk) }
      q.rect(cx - 3, 23 + y, 6, 3, lit(skin, 1.15)); q.rect(cx - 2, 25 + y, 1, 1, deep); q.rect(cx + 1, 25 + y, 1, 1, deep); q.rect(cx - 1, 27 + y, 2, 2, tusk)
    })
    if (!back) { low(); high() }
    for (const k of [-1, 1]) before(p, q => shag(q, cx + k * 19, 20 + d, 8, 5, fur, step))
    before(p, q => { q.line(X(-27), 33 + d, X(-15), 33 + d, deep, 2); badge(q, X(-22), 28 + d, 6) })
  }, spark(p, _, step) { for (const [i, x] of [9, 24, 40, 63, 78, 94].entries()) { const y = (i * 29 + step * 20.5) % 78; p.rect(x + ((step + i) % 2), y, 2, i % 2 ? 2 : 1, hex('#f4fbff')) } } },

  /** A huge grey orc who never stops shouting: pointed ears, a black crest of hair, red scale armor with fur at the collar, a bare chest, a belt of flying hides, wide trousers, one hand out to grab and in the other a pole with a broad red blade. */
  zurgoHelmsmasher: { w: 104, h: 74, body: 38, paint(p, view, step) {
    const back = view === 'back', e = back ? -1 : 1, cx = 50, foot = 72, s = legs(step), d = sink(step), X = (u: number) => cx + e * u, wide = step % 2
    const skin = hex('#9c9a98'), dark = hex('#5d5a60'), red = hex('#a63a2a'), fur = hex('#c8a878'), brown = hex('#5b3a26'), hideC = hex('#cf9f4d'), cloth = hex('#a08a58'), gold = hex('#dfae4c'), hair = hex('#29222a'), maw = hex('#5d1a20'), tooth = hex('#f5e8c6')
    const P = (q: Pixels, pts: Pt[], f: Fill) => q.poly(pts.map(([u, v]) => [X(u), v + d] as Pt), f)
    /** Lacquered scales in rows. */
    const mail = (t = 1): Fill => (x, y) => { const r = Math.floor(y / 4), v = ((Math.floor(y) % 4) + 4) % 4, k = (((Math.floor(x) + (r % 2) * 3) % 6) + 6) % 6; return k === 0 || (v === 3 && (k < 2 || k > 4)) ? lit(red, 0.5 * t) : v === 0 && (r + Math.floor((x + (r % 2) * 3) / 6)) % 3 === 0 && k > 1 && k < 5 ? lit(gold, t) : lit(red, (v < 2 && k < 3 ? 1.25 : 0.95) * t) }
    const flesh = (x0: number, w: number, t = 1): Fill => x => (x < x0 + w * 0.3 ? lit(skin, 1.25 * t) : x > x0 + w * 0.72 ? lit(skin, 0.72 * t) : lit(skin, t))
    const leg = (q: Pixels, x: number, go: number, lift: number, t: number) => { const f = foot - lift; q.poly([[x - 6, 46 + d], [x + 6, 46 + d], [x + 8 + go * 0.5, 58 + d], [x + 6 + go, 66 - lift], [x - 6 + go, 66 - lift], [x - 8 + go * 0.5, 58 + d]], (a, b) => ((a * 2 + b) % 11 < 2 ? lit(cloth, 0.68 * t) : a < x - 2 + go * 0.5 ? lit(cloth, 1.2 * t) : lit(cloth, t))); q.rect(x - 6 + go, 64 - lift, 12, 2, lit(gold, 0.8 * t)); const l = x + go; q.poly(view === 'side' ? [[l - 6, f - 6], [l + 5, f - 6], [l + 7, f - 4], [l + 12, f - 3], [l + 13, f], [l - 6, f]] : [[l - 6, f - 6], [l + 6, f - 6], [l + 8, f - 2], [l + 8, f], [l - 8, f], [l - 8, f - 2]], (_, b) => lit(brown, (b > f - 2 ? 0.6 : b < f - 4 ? 1.25 : 1) * t)) }
    const pole = (q: Pixels, a: Pt, b: Pt) => { const n = Math.hypot(b[0] - a[0], b[1] - a[1]), u = (b[0] - a[0]) / n, v = (b[1] - a[1]) / n, k = Math.sign(u) || 1, at = (l: number, w: number): Pt => [b[0] + u * l - v * w * k, b[1] + v * l + u * w * k]; bar(q, a, b, 3, hex('#8a6a48')); q.poly([at(-2, -2), at(5, -4), at(13, -4), at(22, -9), at(19, 1), at(11, 6), at(2, 5), at(-3, 2)], (x, y) => { const w = ((x - b[0]) * -v + (y - b[1]) * u) * k; return w > 2.5 ? hex('#e7d8d0') : w < -2.5 ? hex('#6f2620') : hex('#b9402f') }); bar(q, at(-4, 0), at(0, 0), 5, gold) }
    const bracer = (q: Pixels, a: Pt, b: Pt, t = 1) => { bar(q, a, b, 10, mail(t), 8); bar(q, b, [b[0] + (b[0] - a[0]) * 0.18, b[1] + (b[1] - a[1]) * 0.18], 9, lit(gold, t)) }
    const claw = (q: Pixels, [x, y]: Pt, k: number, t = 1) => { q.ellipse(x, y, 4.5, 4, lit(skin, t)); for (const [u, v, a, b] of [[4, -3, 8, -2], [5, 0, 9, 3], [4, 3, 7, 7], [-1, 4, 0, 8]]) { bar(q, [x + k * u * 0.5, y + v * 0.5], [x + k * u, y + v], 3, lit(skin, 1.12 * t)); bar(q, [x + k * u, y + v], [x + k * a, y + b], 2.4, lit(skin, 0.85 * t), 1.4) } }
    if (view === 'side') {
      const g: Pt = [cx + 24, 38 + d - s]
      before(p, q => { limb(q, [[cx + 6, 27 + d], [cx + 17, 31 + d]], 9, lit(skin, 0.7)); bracer(q, [cx + 15, 31 + d], [cx + 25, 26 + d + s], 0.75); claw(q, [cx + 30, 24 + d + s], 1, 0.78) })
      before(p, q => leg(q, cx - 2, -s * 9, s < 0 ? 3 : 0, 0.7)); before(p, q => leg(q, cx - 1, s * 9, s > 0 ? 3 : 0, 1))
      before(p, q => { P(q, [[-8, 41], [-3, 47], [-15, 55 + s], [-29, 53 - s], [-33, 46 - s], [-22, 47]], (x, y) => ((x + Math.floor(y * 1.5)) % 7 < 1 ? lit(hideC, 0.72) : y - d > 51 ? red : hideC)); P(q, [[-7, 42], [7, 42], [9, 56], [3, 53], [-1, 60 + s], [-6, 54]], (x, y) => (y - d > 52 ? brown : y - d < 46 ? hideC : (x + y) % 5 < 1 ? gold : red)) })
      before(p, q => { P(q, [[-10, 24], [-4, 18], [8, 19], [13, 26], [11, 34], [8, 43], [-8, 43], [-10, 34]], flesh(cx - 6, 25)); q.line(cx + 4, 33 + d, cx + 12, 32 + d, dark); q.line(cx + 5, 38 + d, cx + 9, 38 + d, dark); q.rect(cx - 8, 41 + d, 17, 3, brown); q.rect(cx + 5, 41 + d, 4, 3, gold) })
      before(p, q => { const x = cx + 7, y = 5 + d // The head thrust forward, the jaw hanging.
        q.poly([[x - 6, y + 1], [x + 5, y], [x + 9, y + 6], [x + 8, y + 9], [x + 3, y + 10], [x + 4, y + 14 + wide], [x + 8, y + 14 + wide], [x + 7, y + 18 + wide], [x - 2, y + 18 + wide], [x - 7, y + 12]], (a, b) => (b < y + 3 ? lit(skin, 1.25) : a < x - 2 ? lit(skin, 0.8) : skin)); q.poly([[x + 1, y + 9], [x + 8, y + 9], [x + 7, y + 15 + wide], [x + 2, y + 15 + wide]], maw); q.rect(x + 6, y + 9, 2, 2, tooth); q.rect(x + 3, y + 9, 1, 2, tooth); q.rect(x + 5, y + 12 + wide, 2, 3, tooth)
        q.rect(x + 4, y + 4, 3, 2, hex('#ff8a2c')); q.rect(x + 5, y + 4, 1, 2, INK); q.line(x + 2, y + 2, x + 7, y + 4, dark); q.poly([[x - 8, y - 1], [x - 2, y - 3], [x + 5, y - 2], [x + 4, y + 1], [x - 3, y + 3], [x - 6, y + 11], [x - 9, y + 12]], hair)
        before(q, z => { z.poly([[x - 5, y + 10], [x - 1, y + 8], [x - 1, y + 4], [x - 11, y]], lit(skin, 1.2)); z.line(x - 3, y + 7, x - 7, y + 3, dark) }); q.rect(x - 4, y + 11, 2, 2, gold)
      })
      before(p, q => pole(q, [cx + 8, 50 + d - s], [cx + 37, 24 + d - s]))
      before(p, q => { limb(q, [[cx - 4, 28 + d], [cx + 2, 40 + d]], 10, flesh(cx - 6, 12), 9); bracer(q, [cx + 2, 41 + d], [cx + 17, 40 + d - s]); q.ellipse(g[0] - 2, g[1] + 1, 4.5, 4, skin); for (const u of [-3, 0]) q.rect(g[0] + u - 1, g[1] - 1, 1, 4, dark) })
      before(p, q => q.ellipse(cx - 5, 26 + d, 9, 8, mail())); before(p, q => shag(q, cx - 4, 18 + d, 8, 3, fur, step)); return
    }
    const fl = s > 0 ? 3 : 0, fr = s < 0 ? 3 : 0
    before(p, q => leg(q, X(-9), e * -3, fl, back ? 0.88 : 1)); before(p, q => leg(q, X(9), e * 3, fr, back ? 1 : 0.88))
    before(p, q => P(q, [[7, 41], [13, 42], [22, 50 - s], [31, 49 + s], [27, 56], [16, 57 + s], [8, 52]], (x, y) => (y - d > 53 ? red : (x + Math.floor(y / 2)) % 6 < 1 ? lit(hideC, 0.62) : lit(hideC, 0.85))))
    before(p, q => P(q, [[-7, 41], [-15, 42], [-24, 45 + s], [-35, 40 - s], [-33, 48 - s], [-24, 57 + s], [-12, 56]], (x, y) => { const t = (y - d) + (x - X(0)) * e * 0.25; return t > 48.5 ? red : t > 47 ? gold : (x - Math.floor(y / 2) + 60) % 7 < 1 ? lit(hideC, 0.72) : t < 40 ? lit(hideC, 1.25) : hideC }))
    const grab = () => { const w = d + s * 2; before(p, q => { limb(q, [[X(-18), 27 + d], [X(-25), 34 + d]], 10, flesh(X(-22) - 7, 14, back ? 0.9 : 1.05)); bracer(q, [X(-24), 34 + d], [X(-35), 35 + w]); claw(q, [X(-40), 37 + w], -e, 1.05) }) }
    const hold = () => { const w = d - s; before(p, q => pole(q, [X(18), 52 + w], [X(36), 25 + w])); before(p, q => { limb(q, [[X(17), 27 + d], [X(18), 38 + d]], 9, flesh(X(17) - 6, 12, 0.92), 8); bracer(q, [X(16), 39 + d], [X(25), 38 + w], 0.9); q.ellipse(X(28), 37 + w, 4.5, 4, lit(skin, 1.05)); for (const u of [-2, 1]) q.rect(X(28) + u, 35 + w, 1, 4, dark) }) }
    if (back) { grab(); hold() }
    before(p, q => {
      P(q, [[-17, 24], [-8, 18], [8, 18], [17, 24], [15, 32], [10, 43], [-10, 43], [-15, 32]], flesh(cx - 17, 34))
      if (back) { P(q, [[-17, 20], [17, 20], [15, 34], [5, 38], [-5, 38], [-15, 34]], mail(0.95)); q.rect(cx - 1, 38 + d, 1, 4, dark) } else { q.line(cx, 24 + d, cx, 40 + d, dark); for (const k of [-1, 1]) { q.line(cx + k * 2, 32 + d, cx + k * 9, 31 + d, dark); q.line(cx + k * 9, 31 + d, cx + k * 13, 28 + d, dark) } q.rect(cx - 5, 35 + d, 10, 1, lit(skin, 0.72)); q.rect(cx - 5, 38 + d, 10, 1, lit(skin, 0.72)) }
      q.rect(cx - 11, 41 + d, 22, 4, (_, y) => (y - d < 42 ? lit(brown, 1.3) : brown))
    })
    before(p, q => { P(q, [[-5, 44], [5, 44], [6, 57], [3, 55 + s], [0, 61], [-3, 56 - s], [-6, 58]], (x, y) => ((x + Math.floor(y / 4)) % 3 < 1 ? lit(brown, 1.35) : brown)); if (!back) { q.ellipse(cx, 43 + d, 4, 3, gold); q.rect(cx - 1, 42 + d, 2, 2, brown) } })
    if (!back) { grab(); hold() }
    before(p, q => q.ellipse(X(-18), 25 + d, 10, 8.5, mail())); before(p, q => q.ellipse(X(17), 26 + d, 7.5, 7.5, mail(0.9)))
    before(p, q => { shag(q, X(-14), 18 + d, 9, 3.5, fur, step); shag(q, X(13), 19 + d, 7, 3, lit(fur, 0.88), step) })
    before(p, q => { const y = 4 + d, j = y + wide
      for (const k of [-1, 1]) { q.poly([[cx + k * 6, y + 10], [cx + k * 7, y + 5], [cx + k * 14, y + 1], [cx + k * 11, y + 9]], lit(skin, k < 0 ? 1.2 : 0.85)); if (!back) q.line(cx + k * 8, y + 7, cx + k * 11, y + 4, dark); q.rect(cx + k * 10 - 1, y + 8, 2, 3, gold) }
      q.poly([[cx - 7, y + 2], [cx + 7, y + 2], [cx + 8, y + 9], [cx + 7, j + 17], [cx + 4, j + 20], [cx - 4, j + 20], [cx - 7, j + 17], [cx - 8, y + 9]], flesh(cx - 8, 16))
      q.poly([[cx - 7, y + 4], [cx - 7, y], [cx - 3, y - 2], [cx + 4, y - 2], [cx + 7, y], [cx + 7, y + 4], [cx + 3, y + 2], [cx, y + 4], [cx - 3, y + 2]], hair)
      if (back) { q.poly([[cx - 8, y + 1], [cx + 8, y + 1], [cx + 7, y + 14], [cx + 2, y + 17], [cx, y + 21], [cx - 2, y + 17], [cx - 7, y + 14]], (x, v) => ((x * 3 + Math.floor(v / 4)) % 7 < 1 ? lit(hair, 1.25) : hair)); return }
      for (const k of [-1, 1]) { q.rect(cx + (k < 0 ? -5 : 2), y + 6, 3, 2, hex('#ff8a2c')); q.rect(cx + k * 3 - (k > 0 ? 0 : 1), y + 6, 1, 2, INK); q.line(cx + k * 6, y + 4, cx + k * 2, y + 5, dark) }
      q.rect(cx - 2, y + 8, 4, 2, lit(skin, 1.2)); q.poly([[cx - 5, y + 11], [cx + 5, y + 11], [cx + 5, j + 17], [cx + 3, j + 18], [cx - 3, j + 18], [cx - 5, j + 17]], maw); q.ellipse(cx, j + 17, 3, 1.5, hex('#b5505a')); for (const u of [-4, -1, 2]) q.rect(cx + u, y + 11, 2, 2, tooth); q.rect(cx - 5, j + 14, 2, 4, tooth); q.rect(cx + 3, j + 14, 2, 4, tooth)
    })
  } },
} satisfies Record<string, Beast>
