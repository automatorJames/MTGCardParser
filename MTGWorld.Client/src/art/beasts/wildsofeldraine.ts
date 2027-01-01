import { type Fill, hex, lit, mix, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, INK, legs, orb, sink, slab, WHITE } from './tools.ts'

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
/** Where a smooth bend between four points has got to. */
const bend = ([a, b, c, d]: Pt[], t: number): Pt => { const u = 1 - t, k = [u * u * u, 3 * u * u * t, 3 * u * t * t, t * t * t]; return [a[0] * k[0] + b[0] * k[1] + c[0] * k[2] + d[0] * k[3], a[1] * k[0] + b[1] * k[1] + c[1] * k[2] + d[1] * k[3]] }
/** Something round and bendy along such a curve, lit from above and the left. */
const tube = (p: Pixels, at: Pt[], wide: number, f: RGB, end = wide) => {
  for (const [k, o, c] of [[1, 0, lit(f, 0.68)], [0.72, -0.14, f], [0.26, -0.24, lit(f, 1.28)]] as [number, number, RGB][])
    for (let i = 0; i <= 40; i++) { const [x, y] = bend(at, i / 40), w = wide + ((end - wide) * i) / 40; p.ellipse(x + w * o, y + w * o, Math.max(0.6, (w / 2) * k), Math.max(0.6, (w / 2) * k), c) }
}

// The goose of many heads.
const DOWN = hex('#ece4d6'), SHADE = hex('#a8a0b2'), BILL = hex('#e8783a'), GULLET = hex('#7c1c26'), WEB = hex('#dc5a62')
const plume = (t: number): RGB => (t > 0.5 ? mix(DOWN, WHITE, (t - 0.5) * 2) : mix(SHADE, DOWN, t * 2))
/** A great white wing held wide: long quills from the wrist, shorter ones along the arm. */
const swan = (p: Pixels, x: number, y: number, dir: number, wx: number, wy: number, turn: number, t = 1) => {
  const wrist: Pt = [x + dir * wx, y - wy], arm = (k: number): Pt => [wrist[0] + (x - wrist[0]) * k, wrist[1] + (y - wrist[1]) * k]
  const quill = (a: Pt, r: number, long: number, wide: number, f: RGB) => { const b: Pt = [a[0] + dir * Math.cos(r) * long, a[1] + Math.sin(r) * long]; bar(p, a, b, wide, lit(f, t), wide * 0.55); p.line(a[0], a[1], b[0], b[1], lit(f, t * 0.78)) }
  for (let i = 0; i < 8; i++) quill(wrist, turn + i * 0.19, 25 - i * 0.7, 5, plume(i % 2 ? 0.3 : 0.62))
  for (let i = 0; i < 6; i++) quill(arm(i / 6), turn + 1.45 + i * 0.03, 19 - i * 1.2, 5, plume(i % 2 ? 0.2 : 0.5))
  for (let i = 0; i < 5; i++) quill(wrist, turn + 0.1 + i * 0.3, 12, 4.4, plume(i % 2 ? 0.7 : 1))
  for (let i = 1; i < 6; i++) quill(arm(i / 6), turn + 1.45, 9 - i * 0.4, 4.4, plume(i % 2 ? 0.95 : 0.65))
  limb(p, [wrist, arm(0.5), [x, y]], 5, lit(plume(0.9), t), 7)
}
/** One of her heads: looking this way (0), or to the left or the right; honking, or drawing breath for it. */
const honker = (p: Pixels, x: number, y: number, way: number, open: boolean, back = false) => before(p, q => {
  q.ellipse(x, y, 5, 4.8, ball(plume(0.72), x, y, 5, 4.8)); if (back && !way) { q.rect(x - 1, y - 2, 1, 5, SHADE); return }
  if (!way) {
    if (open) { q.ellipse(x, y + 3, 3.6, 4.8, BILL); q.ellipse(x, y + 3.6, 2.4, 3.4, GULLET); q.rect(x - 1, y + 4, 2, 3, hex('#f08a86')); q.rect(x - 2, y - 1, 2, 1, lit(BILL, 1.3)) }
    else { q.poly([[x - 3, y], [x + 3, y], [x + 2, y + 6], [x, y + 7], [x - 2, y + 6]], BILL); q.rect(x - 2, y + 1, 1, 3, lit(BILL, 1.3)); q.set(x + 1, y + 2, GULLET) }
    for (const d of [-1, 1]) { const u = d < 0 ? x - 4 : x + 2; q.rect(u, y - 2, 2, 2, INK); q.set(u, y - 2, WHITE); q.line(d < 0 ? x - 4 : x + 3, y - 4, d < 0 ? x - 2 : x + 1, y - 3, lit(SHADE, 0.7)) } return
  }
  const X = (u: number) => x + way * u
  if (open) { q.poly([[X(3), y - 2], [X(10), y - 1], [X(10), y + 4], [X(3), y + 3]], GULLET); q.poly([[X(2), y - 3], [X(5), y - 4], [X(13), y - 3], [X(12), y - 1], [X(3), y]], BILL); q.poly([[X(2), y + 2], [X(5), y + 3], [X(11), y + 6], [X(9), y + 8], [X(2), y + 5]], lit(BILL, 0.84)); q.line(X(5), y + 2, X(8), y + 3, hex('#f08a86')) }
  else { q.poly([[X(2), y - 3], [X(6), y - 2], [X(12), y + 1], [X(11), y + 3], [X(2), y + 4]], BILL); q.line(X(4), y + 2, X(10), y + 2, GULLET) }
  q.rect(way > 0 ? x : x - 2, y - 2, 2, 2, INK); q.set(way > 0 ? x : x - 2, y - 2, WHITE); q.line(X(-1), y - 4, X(3), y - 3, lit(SHADE, 0.7))
})
/** A gosling that has only just learned to fly. */
const gosling = (p: Pixels, x: number, y: number, way: number, up: boolean) => before(p, q => { q.ellipse(x, y, 3.4, 2.2, plume(0.8)); q.ellipse(x + way * 3.4, y - 1.4, 2, 2, WHITE); q.rect(way > 0 ? x + 5 : x - 7, y - 2, 2, 1, BILL); q.set(x + way * 3.5, y - 2, INK); q.poly([[x - 2, y], [x + 2, y], [x - way * 3, y + (up ? -7 : 6)]], plume(0.45)) })

// The witch of the vile cauldron.
const GOWN = hex('#b3202a'), TRESS = hex('#2b2530'), PELT = hex('#5a4a40'), SKIN = hex('#d8bd8e'), BREW = hex('#57c94e'), POT = hex('#34383c')
/** A bone, knobbed at its upper end. */
const bone = (p: Pixels, a: Pt, b: Pt) => before(p, q => { const f = hex('#e8dfc4'); bar(q, a, b, 2.4, f); q.ellipse(b[0] - 1, b[1], 1.8, 1.8, f); q.ellipse(b[0] + 1.6, b[1] - 1, 1.8, 1.8, f) })
/** Her cauldron, thorny at the brim, which trots along on three clawed feet of its own. */
const cauldron = (p: Pixels, x: number, y: number, step: number) => {
  const s = legs(step)
  for (const [u, k] of [[-8, s], [8, -s], [0, 0]]) before(p, q => { const up = k > 0 ? 3 : 0; limb(q, [[x + u, y + 14], [x + u * 1.25 + s, y + 19 - up]], 4.4, u ? POT : lit(POT, 1.15), 3); q.poly([[x + u * 1.25 - 3 + s, y + 20 - up], [x + u * 1.25 + 4 + s, y + 20 - up], [x + u * 1.25 + 2 + s, y + 17 - up], [x + u * 1.25 - 2 + s, y + 17 - up]], lit(POT, 1.3)) })
  before(p, q => {
    for (const u of [-14, 14]) q.poly([[x + u * 0.8, y + 1], [x + u, y + 3], [x + u * 1.14, y - 7]], lit(POT, 1.2))
    q.ellipse(x, y + 7, 14, 10.5, ball(POT, x, y + 7, 14, 10.5)); for (const u of [-9, -3, 3, 9]) q.poly([[x + u - 2, y + 5], [x + u + 2, y + 5], [x + u * 0.9, y + 11]], hex('#767c80'))
    q.ellipse(x, y, 15, 5, lit(POT, 1.35)); q.ellipse(x, y + 0.4, 12.6, 3.7, lit(BREW, 0.72)); q.ellipse(x - 1, y + 0.7, 10.6, 2.7, BREW)
    for (let i = 0; i < 5; i++) { const u = x - 8 + ((i * 7 + step * 3) % 17), v = y - 1 + (i % 3); q.rect(u, v, 2, 2, hex('#c9ff9e')); q.set(u + 1, v + 1, lit(BREW, 0.8)) }
  })
  bone(p, [x + 5, y], [x + 9, y - 7])
}

// The king under the city.
const FUR = hex('#68656c'), ROBE = hex('#a82c40'), TRIM = hex('#aeb2ba'), SNOUT = hex('#e0957a'), BELL = hex('#e0a63a')
/** Tufts on a coat. */
const tufts = (p: Pixels, x: number, y: number, rx: number, ry: number, f: RGB) => { for (let i = 0; i < rx * ry * 0.16; i++) { const a = i * 2.4, r = Math.sqrt((i + 0.5) / (rx * ry * 0.16)) * 0.86, u = Math.floor(x + Math.cos(a) * r * rx), v = Math.floor(y + Math.sin(a) * r * ry); if (p.solid(u, v)) p.line(u, v, u - 1, v + 3, lit(f, i % 3 ? 0.72 : 1.35)) } }
/** A shaggy edge of gray fur along a line. */
const shag = (p: Pixels, at: Pt[], wide: number) => before(p, q => { for (let i = 1; i < at.length; i++) { const [a, b] = [at[i - 1], at[i]], n = Math.ceil(Math.hypot(b[0] - a[0], b[1] - a[1]) / 2.2); for (let k = 0; k <= n; k++) { const x = a[0] + ((b[0] - a[0]) * k) / n, y = a[1] + ((b[1] - a[1]) * k) / n; q.ellipse(x, y, wide / 2, wide / 2, k % 2 ? TRIM : lit(TRIM, 0.82)); q.line(x - 1, y, x - 2 + (k % 3), y + wide * 0.8, k % 2 ? lit(TRIM, 1.4) : TRIM) } } })
/** A small rat up on its hind legs, or sitting on him. */
const ratling = (p: Pixels, x: number, y: number, way: number, f: RGB, hop: number) => {
  const X = (u: number) => x + way * u
  p.line(X(-3), y - 1, X(-8), y - 2 - hop, hex('#d98a94'), 1); p.line(X(-8), y - 2 - hop, X(-10), y - 5, hex('#d98a94'), 1)
  before(p, q => { q.ellipse(x, y - 4, 3.6, 4.4, ball(f, x, y - 4, 3.6, 4.4)); q.ellipse(X(1), y - 9 - hop, 3.2, 2.8, lit(f, 1.1)); q.poly([[X(2), y - 11 - hop], [X(8), y - 10 - hop], [X(3), y - 7 - hop]], lit(f, 1.1)); q.set(way > 0 ? x + 7 : x - 8, y - 10 - hop, hex('#e88a94')); q.ellipse(X(-1), y - 12 - hop, 1.8, 1.8, hex('#e59a9c')); q.rect(way > 0 ? x + 2 : x - 3, y - 10 - hop, 1, 1, INK); q.rect(X(2) - 1, y - 5, 3, 1, hex('#e59a9c')); q.rect(x - 2, y - 1, 5, 1, hex('#e59a9c')) })
}
/** His long pink fingers. */
const claws = (p: Pixels, x: number, y: number, way: number) => { const f = hex('#eba69a'); p.ellipse(x, y, 3, 2.6, f); for (const k of [-1, 1, 3]) { p.line(x + way * k, y, x + way * (k + 2), y + 3, f, 1); p.set(x + way * (k + 2), y + 4, hex('#f6ecd8')) } }
/** Gold bells on a string, which swing. */
const bells = (p: Pixels, at: Pt[], s: number) => { for (let i = 1; i < at.length; i++) p.line(at[i - 1][0], at[i - 1][1] - 2, at[i][0], at[i][1] - 2, lit(BELL, 0.7), 2); at.forEach(([x, y], i) => before(p, q => { const u = x + (i % 2 ? s : 0) * 0.6; q.ellipse(u, y + 1, 2.7, 2.7, ball(BELL, u, y + 1, 2.7, 2.7)); q.rect(u - 1, y + 2, 2, 1, hex('#5a3814')) })) }
const ear = (p: Pixels, x: number, y: number, tx: number, ty: number) => before(p, q => { const mx = (x + tx) / 2, my = (y + ty) / 2; q.ellipse(mx, my, 4.4, 4.8, hex('#d98d80')); q.ellipse(mx - 0.4, my + 0.6, 2.5, 3, hex('#a8554f')) })

// The lord of the fair folk.
const PALL = hex('#2c2a3a'), GAUZE = hex('#46557c'), HORN = hex('#a8988a'), ICE = hex('#8fd0ff'), PALE = hex('#dccbc4')
/** A wing like a torn leaf of night: long, level and jagged. */
const shard = (p: Pixels, x: number, y: number, dir: number, long: number, rise: number, deep: number, t = 1) => before(p, q => {
  const low: Pt[] = []; for (let i = 6; i >= 1; i--) { const k = i / 6; low.push([x + dir * long * k * 0.95, y - rise * k + deep * Math.sin(k * 2.6) * 0.9 + 1]); low.push([x + dir * long * (k - 0.1), y - rise * (k - 0.1) + deep * Math.sin(k * 2.6) * 0.45]) }
  q.poly([[x, y - 2], [x + dir * long * 0.5, y - rise * 0.5 - deep * 0.34], [x + dir * long, y - rise], ...low, [x, y + 3]], (u, v) => lit(GAUZE, t * ((u * dir + v * 2 + 200) % 9 < 2 ? 0.7 : 1)))
  for (const k of [0.1, 0.5]) q.line(x, y, x + dir * long * (0.92 - k * 0.3), y - rise * 0.9 + deep * k, lit(ICE, t * 0.72))
})
/** Half of the antlers, with their pale lamps. */
const antler = (p: Pixels, x: number, y: number, dir: number, t = 1) => {
  const f = lit(HORN, t), X = (u: number) => x + dir * u
  limb(p, [[X(2), y], [X(7), y - 3], [X(10), y - 9], [X(8), y - 15]], 2.8, f, 1.4); limb(p, [[X(9), y - 6], [X(14), y - 9], [X(15), y - 14]], 2, f, 1.2); limb(p, [[X(2), y - 2], [X(3), y - 8], [X(2), y - 13]], 2.2, f, 1.2); limb(p, [[X(6), y - 2], [X(12), y - 1], [X(15), y - 4]], 2, f, 1.2)
}
const lamp = (p: Pixels, x: number, y: number) => { p.ellipse(x, y, 2.9, 2.9, hex('#a9c8ee')); p.ellipse(x - 0.4, y - 0.4, 1.9, 1.9, WHITE) }
/** A butterfly made of blue light. */
const flutter = (p: Pixels, x: number, y: number, open: boolean, big = 1) => { const w = open ? 3 * big : 1.5 * big, a = hex('#5aa8ff'), b = hex('#c8ecff'); for (const d of [-1, 1]) { p.line(x + d, y, x + d * w, y - 2 * big, a, 1); p.line(x + d, y - 1, x + d * (w - 1), y - 1 - big, b, 1); p.line(x + d, y + 1, x + d * (w - 1), y + 1 * big, a, 1) } p.rect(x, y - 1, 1, 3, WHITE) }

// The reveler.
const SCARLET = hex('#c4232a'), COAT = hex('#7c1c2c'), GILT = hex('#d9a440'), SCALE = hex('#b07c34'), TAN = hex('#d79f74'), LOCKS = hex('#4a2f22')
const boot = (p: Pixels, hip: Pt, x: number, y: number, side: boolean, t = 1) => before(p, q => { const f = lit(hex('#3c2c30'), t), k: Pt = [(hip[0] + x) / 2 + (side ? 1 : 0), (hip[1] + y) / 2]; limb(q, [hip, k, [x, y - 4]], 6.4, f, 5); q.rect(x - 3, y - 9, 6, 8, slab(lit(hex('#6b4024'), t), x - 3, 6)); q.rect(x - 3, y - 9, 6, 1, lit(GILT, t)); q.rect(x - 3, y - 1, side ? 9 : 6, 2, lit(hex('#4a2a1a'), t)) })
const scales = (p: Pixels, x: number, y: number, w: number, h: number) => p.rect(x, y, w, h, (u, v) => { const r = (v - y) % 4, k = (u + (Math.floor((v - y) / 4) % 2) * 2 + 40) % 4; return r === 3 || (r === 2 && k === 0) ? lit(SCALE, 0.58) : r === 0 ? lit(SCALE, 1.4) : SCALE })

/** Wilds of Eldraine. */
export const WILDSOFELDRAINE = {
  /** A huge white goose with seven long necks, every head of it honking a different way, wings flung wide, red feet kicking, and goslings about her. */
  theGooseMother: { w: 106, h: 88, body: 40, flies: true, paint(p, view, step) {
    const s = legs(step), b = [0, 1, 0, -1][step % 4], flap = [3, 8, 2, -5][step % 4], cx = 53, back = view === 'back'
    const foot = (x: number, y: number, hip: Pt, t: number) => { limb(p, [hip, [x, y - 4]], 3, lit(WEB, t)); p.poly([[x - 1, y - 5], [x + 2, y - 5], [x + 6, y + 2], [x + 2, y + 1], [x, y + 3], [x - 2, y + 1], [x - 5, y + 2]], lit(WEB, t)); p.line(x, y - 3, x, y + 1, lit(WEB, t * 0.7)) }
    const head = (i: number, from: Pt, x: number, y: number, way: number, t = 1) => {
      const u = x + Math.round(Math.sin(step * 1.57 + i * 2) * 1.2), v = y + Math.round(Math.cos(step * 1.57 + i * 1.3) * 1.2)
      before(p, q => tube(q, [from, [from[0] + (u - from[0]) * 0.75, from[1] - 2], [u - way * 4, v + 16], [u - way * 1, v + 1]], 9, lit(plume(0.6), t), 6)); honker(p, u, v, way, (i + step) % 4 !== 0, back)
    }
    if (view === 'side') {
      before(p, q => swan(q, 52, 52 + b, -1, 10, 20 + flap, -0.35, 0.72))
      foot(50 - s * 2, 82, [50, 68 + b], 0.72); foot(41 + s * 3, 83, [43, 68 + b], 1)
      before(p, q => { q.poly([[30, 56 + b], [12, 53 + b + s], [9, 58 + b + s], [14, 61 + b + s], [12, 65 + b + s], [30, 68 + b]], (_x, y) => plume(y % 4 < 1 ? 0.1 : 0.6)) })
      const n: Pt = [64, 56 + b]
      head(0, n, 47, 22, -1, 0.9); head(1, n, 60, 11, 1); head(2, n, 74, 17, 1); head(3, n, 84, 32, 1)
      before(p, q => { orb(q, 44, 61 + b, 19, 10.5, plume(0.55)); orb(q, 59, 59 + b, 12, 12, plume(0.72)); q.ellipse(62, 56 + b, 7, 6, hex('#fff3cf')) })
      head(4, n, 88, 48, 1); head(5, [62, 58 + b], 64, 33, 0); head(6, [62, 60 + b], 81, 65, 1)
      before(p, q => swan(q, 46, 56 + b, -1, 17, 9 + flap, -0.05)); gosling(p, 24 + s, 22 - b * 2, 1, step % 2 > 0); gosling(p, 97 - s, 78 + b, 1, step % 2 < 1); return
    }
    const wings = () => { for (const d of [-1, 1]) before(p, q => swan(q, cx + d * 8, 58 + b, d, 17, 8 + flap * 0.9, -0.12 - flap * 0.035, d > 0 ? 0.94 : 1)) }
    const e = back ? -1 : 1, X = (u: number) => cx + e * u, n = (u: number): Pt => [X(u), 56 + b]
    const fan = () => { head(0, n(-3), X(-20), 20, -e); head(1, n(4), X(22), 22, e); head(2, n(-1), X(-7), 11, 0); head(3, n(3), X(8), 15, 0) }
    if (back) fan(); wings(); if (!back) fan()
    for (const d of [-1, 1]) foot(cx + d * 8 + s, 82 - d * s * 2, [cx + d * 5, 70 + b], d > 0 ? 0.85 : 1)
    if (back) { head(4, n(-6), X(-29), 37, -e); head(5, n(7), X(31), 39, e) }
    before(p, q => { orb(q, cx, 62 + b, 13, 13.5, plume(0.66)); if (!back) q.ellipse(cx - 1, 60 + b, 8, 8, hex('#fff3cf')) })
    if (back) { before(p, q => { for (const d of [-2, 2, -1, 1, 0]) bar(q, [cx, 64 + b], [cx + d * 4.4 + s, 80 + b - Math.abs(d) * 2], 5, plume(d % 2 ? 0.35 : 0.8), 4) }); gosling(p, 92, 79 - b, -1, step % 2 > 0); gosling(p, 11, 15 + b, 1, step % 2 < 1); return }
    head(4, n(-6), X(-29), 37, -1); head(5, n(7), X(31), 39, 1); head(6, [cx + 1, 62 + b], cx - 4, 41, 0)
    gosling(p, 14, 79 - b, 1, step % 2 > 0); gosling(p, 95, 15 + b, -1, step % 2 < 1)
  } },

  /** A grinning witch with eyes alight, black curls in a crown of thorns, a red gown with a frilled apron and a cleaver at the belt, who tastes from her ladle while the green cauldron trots beside her. */
  agathaOfTheVileCauldron: { w: 80, h: 74, body: 50, paint(p, view, step) {
    const s = legs(step), b = sink(step), side = view === 'side', back = view === 'back', e = back ? -1 : 1, cx = side ? 27 : back ? 28 : 52, X = (u: number) => cx + e * u, foot = 71, hy = 19 + b, pot = side ? 59 : X(-32)
    const wood = hex('#a8743c'), iron = hex('#aab2b8')
    const ladle = (a: Pt, c: Pt) => before(p, q => { bar(q, a, c, 2.6, wood); q.ellipse(a[0], a[1] + 1, 4, 2.6, lit(wood, 0.8)); q.ellipse(a[0], a[1], 2.8, 1.3, BREW) })
    const arm = (a: Pt, k: Pt, h: Pt, t = 1) => { before(p, q => { limb(q, [k, h], 3.8, lit(SKIN, t), 3); q.ellipse(h[0], h[1], 2.3, 2.3, lit(SKIN, t * 1.1)) }); before(p, q => { limb(q, [a, k], 7, lit(GOWN, t), 6.4); for (const u of [-3, 0, 3]) q.poly([[k[0] + u - 2, k[1] + 1], [k[0] + u + 2, k[1] + 1], [k[0] + u, k[1] + 6]], lit(GOWN, t * 0.8)) }) }
    const nails = (x: number, y: number) => { for (const u of [-2, 0, 2]) { p.rect(x + u, y + 1, 1, 2, SKIN); p.set(x + u, y + 3, hex('#d8202c')) } }
    if (back || !side) { if (back) { arm([X(8), 31 + b], [X(16), 34 + b], [X(12), 25 + b]); ladle([X(5), 27 + b], [X(18), 13 + b]) } }
    if (side) arm([cx + 1, 31 + b], [cx + 9, 37 + b], [cx + 22, 38 + b + s], 0.8)
    if (side) nails(cx + 23, 38 + b + s)
    // Shoes, and the torn red gown.
    for (const d of [-1, 1]) before(p, q => q.rect(side ? cx - 3 + d * s * 4 : cx + d * 5 - 3, foot - 3 - (d * s > 0 ? 2 : 0), side ? 8 : 6, 3, hex('#2c2026')))
    before(p, q => {
      const r = side ? 10 : 15, hem: Pt[] = []; for (let i = 0; i <= 8; i++) hem.push([cx + r - (i * r) / 4 + s, foot - (i % 2 ? 1 : 6)])
      q.poly([[cx - 6, 41 + b], [cx + 6, 41 + b], [cx + r - 3, 55], ...hem, [cx - r + 3, 55]], (x, y) => { const t = (x - cx - s * (y - 41) * 0.03) / (6 + (y - 41) * 0.34); return Math.abs(Math.sin(t * 5.4 + 0.5)) < 0.24 ? lit(GOWN, 0.62) : t < -0.4 ? lit(GOWN, 1.2) : t > 0.5 ? lit(GOWN, 0.78) : GOWN })
    })
    if (!back) before(p, q => { const a = side ? cx + 1 : cx - 7, c = side ? cx + 9 : cx + 2, cloth = hex('#e6dfd0'); q.poly([[a + 1, 42 + b], [c - 2, 42 + b], [c, 63], [a - 2 + s, 65]], slab(cloth, a - 2, 13)); for (let i = 0; i < 6; i++) q.ellipse(c - 1 - (5 - i) * 0.3, 45 + b + i * 3.4, 2, 1.8, i % 2 ? WHITE : lit(cloth, 0.85)) })
    before(p, q => { const r = side ? 5.5 : 8; q.poly([[cx - r, 28 + b], [cx + r, 28 + b], [cx + r - 1, 35 + b], [cx + 6, 42 + b], [cx - 6, 42 + b], [cx - r + 1, 35 + b]], slab(GOWN, cx - r, r * 2)); if (!back && !side) { for (const y of [34, 37]) { q.line(cx - 3, y + b, cx + 2, y + 2 + b, hex('#4a1420')); q.line(cx + 2, y + b, cx - 3, y + 2 + b, hex('#4a1420')) } q.poly([[cx - 4, 27 + b], [cx + 4, 27 + b], [cx, 33 + b]], SKIN); q.rect(cx - 1, 30 + b, 2, 3, hex('#dfe8ec')) } })
    p.rect(cx - 6, 41 + b, 13, 2, hex('#7a1420'))
    if (!back) { const u = side ? cx - 8 : X(4), v = b + (side ? 48 : 42); before(p, q => { q.rect(u, v, 11, 5, iron); q.rect(u, v + 4, 11, 1, WHITE); q.rect(u + 11, v, 4, 2, wood); q.set(u + 9, v + 1, INK) }); if (!side) for (const [x, l] of [[X(6), 8], [X(10), 6]]) before(p, q => { q.rect(x, 48 + b, 2, 2, wood); q.poly([[x - 1, 50 + b], [x + 3, 50 + b], [x + 1, 51 + l + b]], iron) }); if (!side) before(p, q => { q.poly([[X(-7), 42 + b], [X(-12), 40 + b], [X(-11), 46 + b]], lit(GOWN, 1.15)); q.poly([[X(-8), 43 + b], [X(-9) + s, 55], [X(-13) + s, 53]], lit(GOWN, 1.15)) }) }
    else before(p, q => { for (const d of [-1, 1]) { q.poly([[cx, 42 + b], [cx + d * 7, 39 + b], [cx + d * 6, 46 + b]], lit(GOWN, 1.2)); q.poly([[cx, 43 + b], [cx + d * 2, 43 + b], [cx + d * 5 + s, 58], [cx + d * 2 + s, 57]], lit(GOWN, 1.2)) } })
    // The pelt about her shoulders.
    const pelt = (at: Pt[]) => before(p, q => at.forEach(([x, y], i) => { q.ellipse(x, y, 3.2, 3, i % 2 ? PELT : lit(PELT, 0.8)); q.line(x - 1, y - 1, x - 2, y + 3, lit(PELT, 1.35)); q.line(x + 2, y, x + 2, y + 3, lit(PELT, 0.6)) }))
    if (side) pelt([[cx - 5, 28 + b], [cx - 2, 28 + b], [cx + 2, 29 + b], [cx + 4, 32 + b], [cx + 4, 35 + b], [cx + 3, 38 + b]])
    else if (back) pelt([[cx - 9, 30 + b], [cx - 6, 31 + b], [cx - 3, 33 + b], [cx, 34 + b], [cx + 3, 33 + b], [cx + 6, 31 + b], [cx + 9, 30 + b]])
    // Curls upon curls, and thorns through them.
    const curl = (q: Pixels, x: number, y: number, r: number) => { q.ellipse(x, y, r, r, ball(TRESS, x, y, r, r)); q.line(x - r * 0.5, y - r * 0.4, x + r * 0.2, y - r * 0.6, hex('#6c6478')) }
    const thorn = (q: Pixels, a: number) => { const u = Math.cos(a), v = Math.sin(a), x = cx + u * 7.6 - (side ? 1 : 0), y = hy - 3 + v * 8; q.poly([[x - v * 2, y + u * 2], [x + v * 2, y - u * 2], [x + u * 6, y + v * 6]], hex('#c4bfb2')) }
    before(p, q => { for (const a of [-2.75, -2.2, -1.57, -0.94, -0.39]) thorn(q, a) })
    before(p, q => { for (const [x, y, r] of side ? [[-7, 9, 4], [-9, 3, 4.6], [-8, -3, 5], [-3, -7, 5], [3, -6, 4.4], [-4, 1, 6], [-5, 7, 4.4]] : [[-9, 7, 4], [9, 7, 4], [-9, 1, 4.6], [9, 1, 4.6], [-7, -5, 5], [7, -5, 5], [0, -7, 5.6], [0, 0, 8], [-7, 11, 3], [8, 11, 3]]) curl(q, cx + x + (y > 5 ? s * 0.6 : 0), hy + y, r) })
    if (back) { before(p, q => { for (const [x, y, r] of [[-5, 8, 4.4], [5, 8, 4.4], [0, 10, 4.6], [-4, 2, 4.6], [4, 2, 4.6], [0, -3, 5]]) curl(q, cx + x + (y > 5 ? s * 0.6 : 0), hy + y, r) }); p.line(cx - 3, hy - 9, cx - 6, hy + 6, hex('#9c98a4'), 2) }
    else before(p, q => {
      const x = cx + (side ? 2 : 0), red = hex('#8c1420')
      q.ellipse(x, hy + 1, side ? 5 : 5.6, 6.8, u => (u > x + 2 && !side ? lit(SKIN, 0.82) : SKIN)); q.rect(x - 2, hy + 7, 4, 2, lit(SKIN, 0.8))
      if (side) { q.poly([[x + 4, hy], [x + 8, hy + 3], [x + 4, hy + 4]], SKIN); q.line(x + 1, hy - 3, x + 5, hy - 2, INK); q.rect(x + 2, hy - 1, 3, 2, hex('#ffe96a')); q.rect(x + 1, hy + 5, 4, 2, red); q.set(x + 3, hy + 5, WHITE); q.poly([[x - 2, hy + 3], [x, hy + 3], [x - 1, hy + 8]], hex('#e6ecf0')) }
      else { for (const d of [-1, 1]) { q.line(x + d * 4 - (d > 0 ? 1 : 0), hy - 4, x + d - (d > 0 ? 1 : 0), hy - 2, INK); q.rect(d < 0 ? x - 4 : x + 1, hy - 1, 3, 2, hex('#ffe96a')) } q.rect(x - 1, hy + 2, 2, 1, lit(SKIN, 0.7)); q.rect(x - 3, hy + 4, 6, 2, red); q.set(x - 4, hy + 3, red); q.set(x + 3, hy + 3, red); q.set(x - 2, hy + 4, WHITE); q.set(x + 1, hy + 4, WHITE); for (const d of [-7, 5]) q.poly([[x + d, hy + 3], [x + d + 2, hy + 3], [x + d + 1, hy + 8]], hex('#e6ecf0')) }
      q.line(x + 2, hy - 8, x + (side ? 4 : 6), hy - 4, hex('#9c98a4'), 2); q.ellipse(x - 2, hy - 5, 4, 2.4, TRESS)
    })
    if (side) { ladle([cx + 9, 26 + b], [cx + 1, 41 + b - 2]); arm([cx - 2, 32 + b], [cx - 1, 39 + b], [cx + 6, 32 + b]); p.set(cx + 7, 33 + b, hex('#d8202c')) }
    else if (!back) { ladle([X(6), 27 + b], [X(20), 11 + b]); arm([X(9), 32 + b], [X(17), 34 + b], [X(12), 21 + b]); for (const u of [-2, 0, 2]) { p.rect(X(8), 21 + b + u, 3, 1, lit(SKIN, 1.1)); p.set(X(7), 21 + b + u, hex('#d8202c')) } arm([X(-9), 32 + b], [X(-15), 37 + b], [X(-25), 37 + b + s]); nails(X(-26), 37 + b + s); pelt([[cx - 11, 30 + b], [cx - 8, 31 + b], [cx - 6, 34 + b], [cx - 5, 37 + b]]); pelt([[cx + 12, 30 + b], [cx + 9, 32 + b], [cx + 7, 35 + b], [cx + 6, 38 + b]]) }
    else { arm([X(-9), 32 + b], [X(-15), 37 + b], [X(-25), 37 + b + s]); nails(X(-26), 37 + b + s) }
    cauldron(p, pot, 51 + (step % 2), step)
  }, spark(p, view, step) {
    const pot = view === 'front' ? 20 : view === 'side' ? 59 : 60, lean = view === 'side' ? 0.1 : 0
    for (let i = 0; i < 36; i++) { const y = 47 - i, x = pot - 3 + Math.sin(i * 0.3 + step * 1.57) * (1.5 + i * 0.11) + lean * i; if (y > 2) { const w = i < 12 ? 3 : i < 26 ? 2 : 1; for (let k = 0; k < w; k++) p.set(x + k, y, mix(hex('#a4f58a'), hex('#3f9a48'), i / 36)) } }
    for (let i = 0; i < 4; i++) p.set(pot - 9 + i * 6, 46 - ((i * 5 + step * 3) % 9), hex('#d8ffb0'))
  } },

  /** A great gray rat bowed under a crimson robe with shaggy trim, a very long pink snout with one fang in its grin, gold bells on his neck, and little rats who go where he goes. */
  lordSkitterSewerKing: { w: 100, h: 80, body: 44, paint(p, view, step) {
    const s = legs(step), b = sink(step), foot = 77, pink = hex('#dd8f96'), red = (x: number, y: number) => ((x * 2 + y + 200) % 17 < 3 ? lit(ROBE, 0.66) : (x * 2 + y + 200) % 17 < 6 ? lit(ROBE, 1.18) : ROBE)
    const snout = (q: Pixels, x: number, y: number, long: number, drop: number) => {
      const t: Pt = [x + long, y + drop]
      q.poly([[x - 2, y - 6], [x + 7, y - 4], [t[0] - 2, t[1] - 3], [t[0] + 1, t[1]], [t[0] - 2, t[1] + 2], [x + 10, y + 7], [x - 2, y + 9]], (u, v) => { const k = (v - y - (drop * (u - x)) / long); return k < -2 ? lit(SNOUT, 1.2) : k > 3 ? lit(SNOUT, 0.74) : SNOUT })
      q.ellipse(t[0] - 1, t[1] - 1, 2.6, 2.2, hex('#4a2c34')); q.set(t[0] - 2, t[1] - 2, hex('#b88a90'))
      q.line(x + 1, y + 6, x + 8, y + 5, hex('#5c2420')); q.line(x + 8, y + 5, x + long * 0.66, y + 2 + drop * 0.7, hex('#5c2420')); q.line(x, y + 3, x + 1, y + 6, hex('#5c2420')); q.poly([[x + 8, y + 5], [x + 11, y + 5], [x + 9, y + 1]], hex('#fbf3dc'))
      for (const k of [0.3, 0.45]) q.line(x + long * k, y - 3 + drop * k, x + long * k + 2, y - 2 + drop * k, lit(SNOUT, 0.72))
    }
    const eye = (q: Pixels, x: number, y: number) => { q.rect(x, y, 3, 3, hex('#ffc24a')); q.rect(x + 1, y + 1, 2, 2, INK); q.line(x - 1, y - 2, x + 3, y - 1, hex('#3c3840'), 1) }
    const hole = (x: number, y: number) => before(p, q => { q.ellipse(x, y, 4, 3, lit(FUR, 0.6)); q.line(x - 3, y, x - 1, y + 2, FUR); q.line(x, y - 1, x + 1, y + 2, FUR) })
    const hind = (x: number, y: number, way: number, t: number) => before(p, q => { q.ellipse(x, y - 1, 7, 3, lit(pink, t)); for (const k of [3, 6, 9]) { q.rect(x + way * k - 1, y, 2, 2, lit(pink, t * 1.1)); q.set(x + way * (k + 1), y + 1, hex('#f6ecd8')) } })
    if (view === 'side') {
      before(p, q => tube(q, [[24, 69], [0, 84], [-2, 46 - s * 2], [13, 41 + s * 2]], 5.4, pink, 1.8))
      hind(42 - s * 3, foot - 1 - (s < 0 ? 2 : 0), 1, 0.72); before(p, q => { limb(q, [[61, 50 + b], [68 + s * 2, 57 + b], [72 + s * 3, 63 - (s > 0 ? 2 : 0)]], 6, lit(SNOUT, 0.74), 4); claws(q, 74 + s * 3, 64 - (s > 0 ? 2 : 0), 1) })
      before(p, q => { orb(q, 42, 49 + b, 23, 22, FUR); tufts(q, 42, 49 + b, 23, 22, FUR) }); hind(32 + s * 3, foot - 1 - (s > 0 ? 2 : 0), 1, 1)
      before(p, q => { orb(q, 57, 36 + b, 12, 12, FUR); tufts(q, 57, 36 + b, 12, 12, FUR) })
      // The robe, over the hump and down to the ground behind him.
      before(p, q => { q.poly([[55, 21 + b], [44, 18 + b], [32, 22 + b], [20, 35 + b], [13 - s, 55], [9 - s * 2, 73], [20 - s, 70], [30 - s, 74], [36, 62 + b], [43, 50 + b], [50, 36 + b]], red) })
      hole(33, 36 + b); shag(p, [[55, 22 + b], [50, 36 + b], [43, 50 + b], [36, 62 + b], [31 - s, 72]], 5); shag(p, [[9 - s, 71], [20 - s, 69], [29 - s, 73]], 4)
      ear(p, 66, 26 + b, 65, 18 + b)
      before(p, q => { orb(q, 66, 33 + b, 9.5, 9, lit(FUR, 1.15)); snout(q, 69, 33 + b, 28, 1 + s); tufts(q, 62, 32 + b, 6, 7, FUR); eye(q, 69, 27 + b) }); ear(p, 60, 29 + b, 57, 21 + b)
      bells(p, [[54, 44 + b], [59, 48 + b], [65, 49 + b], [70, 46 + b]], s)
      before(p, q => { limb(q, [[53, 51 + b], [55 - s * 2, 62 + b], [62 - s * 3, 70 - (s < 0 ? 2 : 0)]], 8, SNOUT, 4.4); claws(q, 64 - s * 3, 72 - (s < 0 ? 2 : 0), 1) }); before(p, q => { q.ellipse(53, 52 + b, 6, 6, ball(FUR, 53, 52 + b, 6, 6)); tufts(q, 53, 52 + b, 6, 7, FUR) })
      ratling(p, 84, foot + 1, -1, hex('#efe2c4'), step % 2); ratling(p, 36, 21 + b, 1, hex('#3c3a48'), step === 1 ? 1 : 0); return
    }
    const cx = 48, back = view === 'back', e = back ? -1 : 1, X = (u: number) => cx + e * u
    const tail = () => before(p, q => tube(q, [[X(-12), 71], [X(-36), 84], [X(-52), 54 + s * 2], [X(-36), 50 - s * 2]], 5.4, pink, 1.8))
    if (!back) tail()
    for (const d of [-1, 1]) hind(cx + d * 13, foot - 1 - (d * s > 0 ? 3 : 0), d, d > 0 ? 0.85 : 1)
    if (back) {
      ear(p, X(-9), 21 + b, X(-14), 12 + b); ear(p, X(8), 20 + b, X(12), 12 + b); before(p, q => { q.poly([[X(6), 18 + b], [X(6), 29 + b], [X(29), 35 + b + s], [X(31), 32 + b + s]], SNOUT); q.ellipse(X(31), 33 + b + s, 2.6, 2.2, hex('#4a2c34')); orb(q, cx, 24 + b, 12, 11, FUR); tufts(q, cx, 24 + b, 12, 11, FUR) })
      ratling(p, 14, foot + 1, 1, hex('#efe2c4'), step % 2)
      before(p, q => q.poly([[cx - 9, 24 + b], [cx + 9, 24 + b], [cx + 20, 35 + b], [cx + 25, 54], [cx + 28 + s, 72], [cx + 17 + s, 69], [cx + 8 + s, 74], [cx, 70], [cx - 9 + s, 74], [cx - 18 + s, 69], [cx - 28 + s, 72], [cx - 25, 54], [cx - 20, 35 + b]], (x, y) => { const t = (x - cx) / (12 + (y - 24) * 0.34); return Math.abs(Math.sin(t * 6 + 0.6)) < 0.24 ? lit(ROBE, 0.64) : t < -0.35 ? lit(ROBE, 1.2) : t > 0.5 ? lit(ROBE, 0.8) : ROBE }))
      hole(X(7), 46 + b); shag(p, [[cx - 20, 32 + b], [cx - 10, 28 + b], [cx, 31 + b], [cx + 10, 28 + b], [cx + 20, 32 + b]], 6); shag(p, [[cx - 27 + s, 71], [cx - 18 + s, 69], [cx - 9 + s, 73], [cx, 70], [cx + 8 + s, 73], [cx + 17 + s, 69], [cx + 27 + s, 71]], 4)
      tail(); ratling(p, X(-15), 29 + b, 1, hex('#3c3a48'), step === 1 ? 1 : 0); return
    }
    before(p, q => q.poly([[cx - 11, 22 + b], [cx + 9, 21 + b], [cx + 21, 34 + b], [cx + 26 + s, 72], [cx + 14, 69], [cx - 16, 69], [cx - 27 + s, 72], [cx - 22, 34 + b]], red))
    before(p, q => { orb(q, cx, 53 + b, 17, 19, FUR); tufts(q, cx, 52 + b, 17, 17, FUR); q.ellipse(cx, 60 + b, 9, 10, lit(FUR, 1.25)); tufts(q, cx, 60 + b, 8, 9, lit(FUR, 1.2)) })
    shag(p, [[cx - 9, 26 + b], [cx - 17, 36 + b], [cx - 19, 50 + b], [cx - 21 + s, 70]], 5.4); shag(p, [[cx + 9, 26 + b], [cx + 17, 36 + b], [cx + 19, 50 + b], [cx + 20 + s, 70]], 5.4)
    ear(p, cx - 9, 23 + b, cx - 14, 13 + b); ear(p, cx + 7, 20 + b, cx + 11, 11 + b)
    bells(p, [[cx - 11, 42 + b], [cx - 6, 46 + b], [cx, 48 + b], [cx + 6, 46 + b], [cx + 11, 42 + b]], s)
    before(p, q => { orb(q, cx - 1, 27 + b, 12, 11, lit(FUR, 1.15)); q.ellipse(cx + 1, 30 + b, 8, 7, SNOUT); snout(q, cx + 2, 30 + b, 35, 7 + s); tufts(q, cx - 4, 23 + b, 8, 6, FUR); eye(q, cx - 5, 23 + b); eye(q, cx + 4, 22 + b) })
    for (const d of [-1, 1]) { const k = d * s * 2; before(p, q => { limb(q, [[cx + d * 14, 48 + b], [cx + d * 17, 57 + b], [cx + d * 9, 60 + b + k]], 7, lit(SNOUT, d > 0 ? 0.84 : 1), 4.2); claws(q, cx + d * 7, 61 + b + k, -d) }); before(p, q => { q.ellipse(cx + d * 14, 48 + b, 4.6, 5.4, ball(FUR, cx + d * 14, 48 + b, 4.6, 5.4)); tufts(q, cx + d * 14, 48 + b, 5, 6, FUR) }) }
    ratling(p, 82, foot + 1, -1, hex('#efe2c4'), step % 2); ratling(p, cx - 17, 29 + b, 1, hex('#3c3a48'), step === 1 ? 1 : 0)
  } },

  /** A pale lord of the fair folk, arms held wide so that the black robe hangs from them like curtains, jagged wings of night behind, antlers hung with white lamps, bare legs bound in thorns that touch no ground, and butterflies of blue light. */
  talionTheKindlyLord: { w: 108, h: 92, body: 56, flies: true, glow: 0.14, paint(p, view, step) {
    const s = legs(step), b = [0, 1, 0, -1][step % 4], f = [0, 4, 1, -3][step % 4], back = view === 'back', e = back ? -1 : 1, cx = 54, X = (u: number) => cx + e * u, hy = 24 + b, thorn = hex('#5c5258')
    const fold = (x0: number, wide: number) => (x: number, y: number) => { const t = (x - x0) / wide + (y - 34) * 0.004; return Math.abs(Math.sin(t * 9)) < 0.28 ? lit(PALL, 0.55) : Math.abs(Math.sin(t * 9 + 0.7)) < 0.22 ? hex('#565272') : PALL }
    const leg = (x: number, tx: number, ty: number, t: number) => before(p, q => { limb(q, [[x, 51 + b], [(x + tx) / 2 + 0.5, 62 + b], [tx, ty]], 5.4, lit(PALE, t), 2.4); q.poly([[tx - 1, ty], [tx + 2, ty], [tx + 1, ty + 5]], thorn); for (let i = 0; i < 4; i++) { const y = 62 + b + i * 3.6, u = x + ((tx - x) * (y - 51 - b)) / (ty - 51 - b); q.line(u - 3, y + 1, u + 3, y - 1, thorn, 1); q.set(u + (i % 2 ? 4 : -4), y - 1, thorn) } })
    const face = (x: number, side: boolean) => {
      before(p, q => { antler(q, x, hy - 5, side ? -1 : 1, side ? 0.8 : 1); antler(q, side ? x + 1 : x, hy - 5, side ? 1 : -1, side ? 1 : 1) })
      for (const d of side ? [-5] : [-7, 7]) before(p, q => { lamp(q, x + d, hy - 4); lamp(q, x + d * 0.72, hy - 9) })
      before(p, q => {
        q.ellipse(x, hy, side ? 4.6 : 4.8, 6, u => (u > x + 2 && !side ? lit(PALE, 0.84) : PALE)); q.rect(x - 1, hy + 5, 3, 3, lit(PALE, 0.76)); q.ellipse(x, hy - 4, 5, 2.6, HORN); q.poly([[x - 2, hy - 5], [x + 2, hy - 5], [x, hy - 1]], lit(HORN, 1.2)); q.rect(x - 1, hy - 4, 2, 2, ICE)
        if (back) { q.ellipse(x, hy - 1, 5, 6, ball(hex('#c8cede'), x, hy - 1, 5, 6)); for (const u of [-2, 1]) q.line(x + u, hy - 4, x + u, hy + 4, hex('#8f96b4')); return }
        if (side) { q.rect(x - 5, hy - 3, 4, 8, hex('#c8cede')); q.rect(x + 4, hy + 1, 2, 2, PALE); q.rect(x + 2, hy, 2, 1, INK); q.rect(x + 2, hy + 1, 2, 1, ICE); q.rect(x + 2, hy + 4, 2, 1, hex('#7c4a5c')) }
        else { for (const d of [-3, 1]) { q.rect(x + d, hy - 1, 2, 1, INK); q.rect(x + d, hy, 2, 1, hex('#5aa8ff')) } q.rect(x - 1, hy + 4, 2, 1, hex('#7c4a5c')); for (const d of [-5, 4]) q.rect(x + d, hy - 2, 1, 6, hex('#c8cede')) }
      })
    }
    const coil = (at: Pt[]) => before(p, q => tube(q, at, 3, HORN, 1.6))
    const hand = (x: number, y: number, d: number) => before(p, q => { q.ellipse(x, y, 2.2, 2, PALE); for (const k of [-1, 0, 1]) q.line(x + d, y - 1, x + d * (3 - Math.abs(k)), y - 3 + k, PALE) })
    if (view === 'side') {
      shard(p, cx - 4, 39 + b, -1, 44, 14 + f, 9, 0.72); shard(p, cx - 4, 42 + b, -1, 47, 4 + f, 11); shard(p, cx - 4, 47 + b, -1, 38, -9 + f * 0.6, 9, 0.85)
      leg(cx + 1, cx + 5 + s * 2, 78 + b, 0.75); leg(cx - 1, cx - 1 - s * 2, 80 + b, 1)
      before(p, q => { q.poly([[cx - 6, 34 + b], [cx + 5, 34 + b], [cx + 6, 44 + b], [cx + 6, 55 + b], [cx - 6, 55 + b]], slab(hex('#3c3848'), cx - 6, 12)); for (const y of [47, 51]) q.line(cx - 5, y + b, cx + 5, y + 1 + b, hex('#1c1a26')) })
      before(p, q => q.poly([[cx - 4, 32 + b], [cx - 9, 40 + b], [cx - 14 - s, 62], [cx - 21 - s * 2, 89], [cx - 12 - s, 85], [cx - 5 - s, 88], [cx - 4, 60], [cx + 1, 36 + b]], fold(cx, 12)))
      hand(cx + 31, 31 + b, 1)
      before(p, q => q.poly([[cx - 6, 32 + b], [cx + 8, 31 + b], [cx + 27, 30 + b], [cx + 30, 40 + b], [cx + 31 + s, 62], [cx + 36 + s * 2, 88], [cx + 27 + s, 84], [cx + 20 + s, 89], [cx + 15, 64], [cx + 7, 45 + b], [cx - 5, 42 + b]], fold(cx + 15, 16)))
      coil([[cx - 6, 40 + b], [cx + 1, 26 + b], [cx + 11, 46 + b], [cx + 15, 30 + b]]); coil([[cx - 7, 36 + b], [cx - 13, 27 + b], [cx - 1, 27 + b], [cx + 5, 37 + b]]); face(cx + 1, true); return
    }
    const wings = () => { for (const d of [-1, 1]) { const t = d > 0 ? 0.9 : 1; shard(p, cx + d * 6, 48 + b, d, 41, -6 + f * 0.6, 10, t * 0.85); shard(p, cx + d * 6, 40 + b, d, 46, 9 + f, 11, t) } }
    if (!back) wings(); else for (const d of [-1, 1]) hand(cx + d * 29, 32 + b, d)
    leg(X(3), X(1 + s * 2), 80 + b, 0.8); leg(X(-3), X(-1 - s * 2), 78 + b, 1)
    before(p, q => { q.poly([[cx - 7, 34 + b], [cx + 7, 34 + b], [cx + 5, 43 + b], [cx + 8, 54 + b], [cx + 2, 52 + b], [cx - 3, 54 + b], [cx - 8, 54 + b], [cx - 5, 43 + b]], slab(hex('#3c3848'), cx - 7, 15)); for (const y of [45, 48, 51]) q.line(cx - 6, y + b, cx + 6, y + 1 + b, hex('#1c1a26')) })
    for (const d of [-1, 1]) before(p, q => q.poly([[cx, 33 + b], [cx + d * 13, 32 + b], [cx + d * 27, 31 + b], [cx + d * 30, 46 + b], [cx + d * 33 + s, 66], [cx + d * 41 + s * 2, 88], [cx + d * 32 + s, 84], [cx + d * 25 + s, 89], [cx + d * 19 + s, 84], [cx + d * 15, 64], [cx + d * 8, 44 + b], [cx, 41 + b]], fold(cx + d * 20, d * 18)))
    if (back) { before(p, q => q.poly([[cx - 11, 33 + b], [cx + 11, 33 + b], [cx + 9, 46 + b], [cx + s, 60 + b], [cx - 9, 46 + b]], fold(cx, 12))); wings() } else for (const d of [-1, 1]) hand(cx + d * 29, 29 + b, d)
    for (const d of [-1, 1]) { coil([[cx + d * 3, 39 + b], [cx + d * 9, 29 + b], [cx + d * 14, 44 + b], [cx + d * 20, 30 + b]]); coil([[cx + d * 6, 35 + b], [cx + d * 12, 25 + b], [cx + d * 17, 28 + b], [cx + d * 13, 37 + b]]) }
    face(cx, false)
  }, spark(p, view, step) {
    const b = [0, 1, 0, -1][step % 4], hx = view === 'side' ? 87 : view === 'front' ? 86 : 22, open = step % 2 < 1
    for (let i = 0; i < 9; i++) p.set(hx + Math.sin(i * 0.8 + step * 1.57) * 2, 30 + b + i * 2, i % 2 ? ICE : hex('#4a86e8')); flutter(p, hx, 22 + b, open, 1.8)
    const at: Pt[] = view === 'side' ? [[24, 74], [99, 62], [33, 14]] : [[9, 66], [97, 72], [view === 'back' ? 86 : 20, 14]]; at.forEach(([x, y], i) => flutter(p, x + Math.round(Math.sin(step * 1.57 + i * 2) * 2), y + Math.round(Math.cos(step * 1.57 + i * 2) * 2), (step + i) % 2 > 0, 1.2))
  } },

  /** A handsome lord with wind in his hair, a silver circlet, a scarlet cloak blowing off one shoulder, a crimson coat edged with gold over a vest of gilded scales, holding out a hand to you; his eyes give the dragon away. */
  goddricCloakedReveler: { w: 82, h: 74, body: 51, paint(p, view, step) {
    const s = legs(step), b = sink(step), side = view === 'side', back = view === 'back', e = back ? -1 : 1, cx = side ? 46 : back ? 48 : 34, X = (u: number) => cx + e * u, foot = 71, hy = 17 + b, w = [0, 2, 3, 1][step % 4]
    const cloth = (x: number, y: number) => { const u = x - (side ? cx + 2 : X(-2)), v = y - 20 - b, a = Math.atan2(v, side ? -u : e * u), t = Math.sin(a * (side ? 15 : 11) + Math.hypot(u, v) * 0.05 - w * 0.35); return t < -0.72 ? lit(SCARLET, 0.58) : t > 0.55 ? lit(SCARLET, 1.18) : t < -0.2 ? lit(SCARLET, 0.82) : SCARLET }
    const cuff = (x: number, y: number) => before(p, q => { q.poly([[x - 4, y - 4], [x + 3, y - 3], [x + 3, y + 3], [x - 4, y + 4]], ball(GILT, x, y, 5, 5)); q.line(x - 1, y - 2, x + 1, y + 2, lit(GILT, 0.6)) })
    const head = () => before(p, q => {
      const x = cx + (side ? 1 : 0), dark = lit(LOCKS, 0.66), silver = hex('#dfe5ee')
      q.rect(x - 2, hy + 5, 5, 4, lit(TAN, 0.76)); q.ellipse(x, hy, 6, 7, u => (u > x + 2 && !side ? lit(TAN, 0.82) : TAN)); if (!back) { q.rect(x - 4 + (side ? 2 : 0), hy + 4, 8, 2, lit(TAN, 0.78)); q.rect(x - 2 + (side ? 2 : 0), hy + 6, 5, 1, lit(TAN, 0.7)) }
      q.poly([[x - 7, hy + 1], [x - 8, hy - 4], [x - 10 - w * 0.4, hy - 6], [x - 6, hy - 8], [x - 6 - w * 0.4, hy - 12], [x - 1, hy - 10], [x + 2, hy - 13], [x + 4, hy - 9], [x + 8, hy - 9], [x + 7, hy - 4], [x + (side ? 4 : 6), hy - 3], [x + 3, hy - 5], [x - 3, hy - 4], [x - 5, hy + 1]], (u, v) => ((u * 2 + v + 100) % 7 < 2 ? dark : v < hy - 8 ? lit(LOCKS, 1.3) : LOCKS))
      if (back) { q.ellipse(x, hy - 1, 6.6, 7, ball(LOCKS, x, hy - 1, 6.6, 7)); for (const u of [-4, -1, 2]) q.line(x + u, hy - 5, x + u - 1, hy + 5, dark); q.rect(x - 6, hy - 3, 13, 1, silver); return }
      if (side) { q.rect(x - 6, hy - 4, 4, 8, LOCKS); q.rect(x - 2, hy, 2, 3, lit(TAN, 0.84)); q.poly([[x + 5, hy - 1], [x + 8, hy + 2], [x + 5, hy + 3]], TAN); q.line(x - 4, hy - 3, x + 6, hy - 3, silver, 1); q.rect(x + 4, hy - 5, 2, 2, silver); q.rect(x + 2, hy - 2, 4, 1, dark); q.rect(x + 3, hy - 1, 2, 2, hex('#ffb52e')); q.rect(x + 3, hy + 4, 3, 1, hex('#7c3a2c')) }
      else { q.line(x - 6, hy - 3, x - 2, hy - 4, silver); q.line(x + 5, hy - 3, x + 2, hy - 4, silver); q.rect(x - 1, hy - 3, 2, 2, silver); q.set(x - 6, hy - 2, silver); q.set(x + 5, hy - 2, silver); q.set(x - 4, hy - 5, silver); q.set(x + 3, hy - 5, silver); for (const d of [-4, 1]) { q.rect(x + d, hy - 1, 3, 1, dark); q.rect(x + d, hy, 3, 2, WHITE); q.rect(x + d + 1, hy, 2, 2, hex('#f08a1e')) } q.rect(x, hy + 1, 1, 2, lit(TAN, 0.7)); q.rect(x - 1, hy + 4, 4, 1, hex('#7c3a2c')); q.set(x + 3, hy + 3, hex('#7c3a2c')) }
    })
    const palm = (x: number, y: number, d: number) => before(p, q => { q.ellipse(x, y, 2.8, 2.2, TAN); for (const k of [0, 1, 2]) q.line(x + d, y - 1 + k, x + d * (5 - k), y - 2 + k, lit(TAN, k ? 0.88 : 1.1)); q.line(x, y - 1, x + d, y - 4, TAN) })
    const fringe = (x: number, y: number) => before(p, q => { q.ellipse(x, y, 5, 2.8, ball(GILT, x, y, 5, 2.8)); for (let i = -4; i < 5; i++) q.rect(x + i, y + 2, 1, 4 + (i % 2 ? 1 : 0), i % 2 ? lit(GILT, 1.25) : lit(GILT, 0.7)) })
    if (side) {
      before(p, q => limb(q, [[cx + 2, 32 + b], [cx + 7, 38 + b]], 6, lit(COAT, 0.7)))
      boot(p, [cx, 50 + b], cx - s * 7, foot - 1 - (s > 0 ? 2 : 0), true, 0.7); boot(p, [cx, 50 + b], cx + 1 + s * 7, foot - 1 - (s < 0 ? 2 : 0), true)
      before(p, q => { q.poly([[cx - 5, 27 + b], [cx + 5, 27 + b], [cx + 6, 42 + b], [cx + 5, 51 + b], [cx - 6, 51 + b]], COAT); scales(q, cx + 1, 29 + b, 5, 20) }); before(p, q => { q.poly([[cx - 6, 28 + b], [cx + 1, 28 + b], [cx + 2, 42 + b], [cx + 4 + s, 58 + b], [cx - 5 - s, 62 + b], [cx - 13 - s, 58 + b], [cx - 6, 42 + b]], slab(COAT, cx - 11, 15)); q.line(cx + 1, 29 + b, cx + 2, 43 + b, GILT, 2); q.line(cx + 2, 43 + b, cx + 3 + s, 57 + b, GILT, 2); q.line(cx + 3 + s, 58 + b, cx - 5 - s, 61 + b, GILT); q.line(cx - 5 - s, 61 + b, cx - 12 - s, 58 + b, GILT); q.rect(cx - 5, 42 + b, 7, 2, hex('#3c2026')) })
      before(p, q => q.poly([[cx + 4, 26 + b], [cx + 2, 33 + b], [cx - 5, 36 + b], [cx - 10, 46 + b], [cx - 17, 57 + w], [cx - 24, 55 - w], [cx - 31, 62 + w], [cx - 38, 55 - w], [cx - 34, 46 + w], [cx - 24, 38 - w * 0.5], [cx - 12, 27 + b], [cx - 3, 24 + b]], cloth))
      head(); before(p, q => q.poly([[cx - 6, 21 + b], [cx - 3, 28 + b], [cx + 4, 28 + b], [cx + 2, 25 + b]], mix(COAT, SCARLET, 0.35))); p.rect(cx + 2, 26 + b, 3, 3, GILT)
      before(p, q => limb(q, [[cx - 1, 32 + b], [cx + 4, 39 + b], [cx + 13, 37 + b - s]], 7, slab(COAT, cx - 4, 16), 5.6)); fringe(cx - 1, 30 + b); cuff(cx + 16, 36 + b - s); palm(cx + 22, 35 + b - s, 1); return
    }
    const cape = (at: Pt[]) => before(p, q => q.poly(at.map(([u, v]) => [X(u), v]), cloth))
    if (!back) cape([[2, 26 + b], [12, 25 + b], [22, 30 + b], [32, 29 + w], [38, 36 - w], [33, 41 + w], [42, 48 - w], [37, 56 + w], [28, 54 - w], [20, 63 + w], [11, 58], [4, 46]])
    if (back) { before(p, q => limb(q, [[X(8), 32 + b], [X(15), 37 + b], [X(22), 35 + b]], 7, COAT, 5.4)); cuff(X(25), 34 + b + s); palm(X(31), 33 + b + s, e) }
    boot(p, [X(-3), 50 + b], X(-5), foot - 1 - (s > 0 ? 3 : 0), false); boot(p, [X(4), 50 + b], X(5), foot - 1 - (s < 0 ? 3 : 0), false, 0.84)
    if (!back) { before(p, q => { scales(q, cx - 6, 28 + b, 12, 21); for (let i = 0; i < 4; i++) q.poly([[cx - 6 + i * 3, 49 + b], [cx - 3 + i * 3, 49 + b], [cx - 5 + i * 3 + 0.5, 53 + b]], lit(SCALE, 1.2)); q.rect(cx - 6, 41 + b, 12, 2, hex('#3c2026')); q.rect(cx - 1, 41 + b, 3, 2, GILT); q.line(cx, 29 + b, cx, 40 + b, hex('#5c3a1a')) })
      for (const d of [-1, 1]) before(p, q => { const k = d * s; q.poly([[cx + d * 5, 27 + b], [cx + d * 10, 28 + b], [cx + d * 8, 42 + b], [cx + d * 13 + k, 60 + b], [cx + d * 6 + k, 62 + b], [cx + d * 6, 43 + b]], d < 0 ? lit(COAT, 1.12) : lit(COAT, 0.9)); for (let i = 0; i < 9; i++) { const y = 29 + i * 3.8, x = y < 43 ? cx + d * 6 : cx + d * (6 + (y - 43) * 0.04) + k * (y - 43) * 0.05; q.ellipse(x, y + b, 1.5, 1.9, i % 2 ? GILT : lit(GILT, 1.25)) } q.line(cx + d * 12 + k, 59 + b, cx + d * 6 + k, 61 + b, GILT, 2) })
      // One hand behind his back; the other is for you.
      before(p, q => limb(q, [[cx - 9, 32 + b], [cx - 14, 39 + b], [cx - 9, 45 + b]], 6.4, lit(COAT, 1.1), 5)); fringe(cx - 10, 30 + b)
      cape([[-4, 27 + b], [5, 25 + b], [13, 27 + b], [16, 33 + b], [9, 36 + b], [2, 33 + b]]); before(p, q => limb(q, [[cx + 10, 34 + b], [cx + 15, 39 + b], [cx + 20, 38 + b]], 7, COAT, 5.4)); cuff(cx + 23, 37 + b + s); palm(cx + 29, 36 + b + s, 1)
      before(p, q => { for (const d of [-1, 1]) q.poly([[cx + d * 2, 28 + b], [cx + d * 7, 21 + b], [cx + d * 8, 27 + b]], mix(COAT, SCARLET, 0.35)) }); head(); p.line(cx - 6, 29 + b, cx + 3, 31 + b, GILT, 2); before(p, q => { q.rect(cx + 2, 30 + b, 4, 4, GILT); q.rect(cx + 3, 34 + b, 2, 6, SCARLET) }); return
    }
    before(p, q => q.poly([[cx - 8, 28 + b], [cx + 8, 28 + b], [cx + 8, 42 + b], [cx + 12 + s, 61 + b], [cx - 12 + s, 61 + b], [cx - 8, 42 + b]], slab(COAT, cx - 12, 24))); p.rect(cx - 11 + s, 59 + b, 23, 2, GILT); before(p, q => limb(q, [[X(-9), 32 + b], [X(-13), 40 + b], [X(-5), 45 + b]], 6.4, COAT, 5)); fringe(X(-10), 30 + b)
    cape([[-7, 26 + b], [6, 25 + b], [14, 28 + b], [18, 35 + b], [25, 42 + w], [36, 41 - w], [41, 49 + w], [34, 54 - w], [36, 61 + w], [25, 59 - w], [18, 66 + w], [9, 62], [0, 65], [-7, 58], [-6, 42]]); before(p, q => q.poly([[cx - 8, 21 + b], [cx + 8, 21 + b], [cx + 6, 29 + b], [cx - 6, 29 + b]], mix(COAT, SCARLET, 0.35))); head()
  }, spark(p, view, step) { const cols = [hex('#ffd25a'), hex('#ff8a2c'), hex('#ffe9a8')]; for (let i = 0; i < 7; i++) { const x = view === 'side' ? 6 + i * 11 : 5 + i * 11, y = 4 + ((i * 29 + step * 5) % 60); if (!p.solid(x, y)) p.set(x, y, cols[i % 3]) } } },
} satisfies Record<string, Beast>
