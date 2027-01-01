import { type Fill, hex, lit, mix, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, EMBER, FLAME, INK, legs, sink, WHITE } from './tools.ts'

type Pt = [number, number]

/** Something in front of what is painted already, with a dark edge where the two meet to tell them apart. */
const before = (p: Pixels, draw: (q: Pixels) => void) => {
  const q = new Pixels(p.w, p.h), own = new Pixels(p.w, p.h)
  draw(q); own.data.set(q.data); q.outline()
  for (let y = 0; y < q.h; y++) for (let x = 0; x < q.w; x++) if (own.solid(x, y) || (q.solid(x, y) && p.solid(x, y))) { const k = (y * q.w + x) * 4; p.set(x, y, [q.data[k], q.data[k + 1], q.data[k + 2]]) }
}
/** The same picture seen the other way round, laid over what is there. */
const turned = (p: Pixels, draw: (q: Pixels) => void) => {
  const q = new Pixels(p.w, p.h); draw(q); const m = q.mirror()
  for (let y = 0; y < m.h; y++) for (let x = 0; x < m.w; x++) if (m.solid(x, y)) { const k = (y * m.w + x) * 4; p.set(x, y, [m.data[k], m.data[k + 1], m.data[k + 2]]) }
}
/** Points close together on a smooth curve through the ones given, and how far along each is. */
const curve = (at: Pt[]): [number, number, number][] => {
  const out: [number, number, number][] = [], n = at.length - 1
  for (let i = 0; i < n; i++) {
    const a = at[Math.max(0, i - 1)], b = at[i], c = at[i + 1], d = at[Math.min(n, i + 2)], m = Math.ceil(Math.hypot(c[0] - b[0], c[1] - b[1]) * 2) + 1
    const on = (k: 0 | 1, t: number) => 0.5 * (2 * b[k] + (c[k] - a[k]) * t + (2 * a[k] - 5 * b[k] + 4 * c[k] - d[k]) * t * t + (3 * b[k] - a[k] - 3 * c[k] + d[k]) * t * t * t)
    for (let j = 0; j <= m; j++) out.push([on(0, j / m), on(1, j / m), (i + j / m) / n])
  }
  return out
}
const dot = (q: Pixels, x: number, y: number, r: number, f: Fill) => { if (r < 0.9) q.rect(Math.round(x - 0.5), Math.round(y - 0.5), 1, 1, f); else q.ellipse(x, y, r, r, f) }
/** A round limb along a curve, from one thickness to another, lit from above and the left. */
const tube = (q: Pixels, at: Pt[], wide: number, end: number, f: RGB) => {
  const c = curve(at), r = (t: number) => (wide + (end - wide) * t) / 2
  for (const [x, y, t] of c) dot(q, x, y, r(t), lit(f, 0.66))
  for (const [x, y, t] of c) dot(q, x - r(t) * 0.25, y - r(t) * 0.25, r(t) * 0.76, f)
  for (const [x, y, t] of c) if (r(t) > 1.6) dot(q, x - r(t) * 0.45, y - r(t) * 0.45, r(t) * 0.28, lit(f, 1.28))
}
/** A horn, a claw or a tongue of flame: wide at the root, a point at the end. */
const spike = (q: Pixels, [x0, y0]: Pt, [x1, y1]: Pt, wide: number, f: Fill) => {
  const n = Math.hypot(x1 - x0, y1 - y0) || 1, u = (-(y1 - y0) / n) * wide / 2, v = ((x1 - x0) / n) * wide / 2
  q.poly([[x0 + u, y0 + v], [x1, y1], [x0 - u, y0 - v]], f); q.line(x0, y0, x1, y1, f)
}

const DEEP = hex('#1d1750'), DUSK = hex('#33298a'), HAZE = hex('#5a46b8'), STAR = hex('#b7aaff')
/** The night sky of Nyx at a pixel: dark, with clouds of violet light and stars that twinkle from step to step. */
const sky = (x: number, y: number, step: number, few = 1): { c: RGB; star: boolean } => {
  const h = (Math.imul(x + 31, 73856093) ^ Math.imul(y + 17, 19349663) ^ Math.imul(x * y + 5, 83492791)) >>> 9, k = h % Math.round(34 * few)
  if (k === 0) return { c: (h >> 6) % 4 === step ? STAR : WHITE, star: true }
  if (k === 1) return { c: (h >> 6) % 4 === step ? WHITE : STAR, star: true }
  const n = Math.sin(x * 0.31 + y * 0.17) + Math.sin(y * 0.29 - x * 0.13 + 1)
  return { c: n > 1 ? HAZE : n > -0.1 ? DUSK : DEEP, star: false }
}
/** Lets the night show through what is painted, as much as `much` says (0 not at all, 1 wholly), and keeps the shape's light and shade. */
const starry = (q: Pixels, step: number, much: (x: number, y: number) => number, few = 1) => {
  for (let y = 0; y < q.h; y++) for (let x = 0; x < q.w; x++) {
    if (!q.solid(x, y) || much(x, y) + ((x + y) % 2 ? 0.14 : -0.14) < 0.5) continue
    const k = (y * q.w + x) * 4, old: RGB = [q.data[k], q.data[k + 1], q.data[k + 2]], light = (old[0] + old[1] + old[2]) / 300, s = sky(x, y, step, few)
    q.set(x, y, s.star ? s.c : mix(lit(s.c, Math.max(0.7, Math.min(1.14, light))), old, 0.14))
  }
}
/** A large star, with four short rays. */
const gleam = (q: Pixels, x: number, y: number) => { for (const [u, v] of [[1, 0], [-1, 0], [0, 1], [0, -1]]) if (q.solid(x + u, y + v)) q.set(x + u, y + v, hex('#7a68f0')); if (q.solid(x, y)) q.set(x, y, WHITE) }
/** Strokes of hair, or the grain of something rough, where `on` says. */
const shag = (q: Pixels, on: (x: number, y: number) => boolean, dark: RGB, pale: RGB) => {
  for (let y = 0; y < q.h; y++) for (let x = 0; x < q.w; x++) { if (!q.solid(x, y) || !on(x, y)) continue; const u = x + Math.floor(y / 3) % 2, k = ((Math.imul(u + 7, 73856093) ^ Math.imul(Math.floor((y + (u * 5) % 7) / 4) + 3, 19349663)) >>> 7) % 10; if (k < 3) q.set(x, y, dark); else if (k < 5) q.set(x, y, pale) }
}
/** Lightning along jagged lines: a violet edge about a white heart. */
const bolt = (q: Pixels, runs: [Pt[], number][]) => {
  for (const [f, more] of [[hex('#8d4cf0'), 2], [hex('#dcb8ff'), 1], [WHITE, 0]] as [RGB, number][]) for (const [at, wide] of runs) {
    if (more === 1 && wide < 2) continue
    for (let i = 0; i + 1 < at.length; i++) { const [a, b] = at[i], [c, d] = at[i + 1]; q.line(a - (more + wide) / 2, b, c - (more + wide) / 2, d, f, wide + more) }
  }
}

export const NYX = {
  /** A reveler made of bonfire: arms flung wide, hands white-hot, head thrown back with a shock of flames for hair, a body that fades to violet starlight, and the burning sticks it rose out of. Comets of fire fly off it. */
  eidolonOfTheGreatRevel: { w: 92, h: 86, body: 38, glow: 0.55, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', b = [0, 1, 0, -1][step % 4], lick = (i: number) => Math.sin(i * 2.3 + step * 1.57)
    const red = hex('#d8421a'), cream = hex('#fff6cc'), stick = hex('#4a2418')
    const figure = (q: Pixels) => {
      const cx = 46, tongues: [Pt, Pt, number][] = []
      // the fire behind and about it
      for (let i = 0; i < 9; i++) { const x = cx - 20 + i * 5; tongues.push([[x, 79], [x + (i - 4) * 1.5 + lick(i), 62 - (4 - Math.abs(i - 4)) * 3 - lick(i + 3) * 3], 8]) }
      for (const [a, z, w] of tongues) spike(q, a, z, w, red)
      for (const [a, z, w] of tongues) spike(q, a, [a[0] + (z[0] - a[0]) * 0.7, a[1] + (z[1] - a[1]) * 0.72], w * 0.75, EMBER)
      // the body, a column of starlight
      const wide = side ? 6 : 8, neck: Pt = [cx + (side ? 1 : 0), 33]
      for (const [x, m, f] of [[cx - wide, -1, red], [cx + wide, 1, red]] as [number, number, RGB][]) for (let i = 0; i < 4; i++) spike(q, [x - m * 2, 44 + i * 7], [x + m * (6 + lick(i + m) * 2), 36 + i * 7], 6, i % 2 ? EMBER : f)
      q.poly([[cx - wide, 36], [cx + wide, 36], [cx + wide * 0.62, 52], [cx + wide * 1.25, 74], [cx - wide * 1.25, 74], [cx - wide * 0.62, 52]], (x, y) => {
        const h = sky(Math.floor(x), Math.floor(y), step, 0.6), t = (y - 36 + Math.sin(x * 1.1 + step * 1.57) * 2.5) / 38, e = Math.abs(x - cx) / wide
        if (t < 0.14) return cream
        if (e > 0.84 + Math.sin(y * 0.9 + step * 1.57) * 0.14) return hex('#ffb070')
        if (h.star) return WHITE
        const n = Math.sin(x * 0.5 + y * 0.3 + step * 0.8)
        return t < 0.3 ? (n > 0 ? hex('#ffe0f4') : hex('#f0b4f0')) : t < 0.68 ? (n > 0.3 ? hex('#c89cf8') : n > -0.5 ? hex('#8d68e4') : hex('#5a48c4')) : n > 0.1 ? hex('#64d0d8') : hex('#3c78c0')
      })
      // the front of the fire, and the sticks
      for (let i = 0; i < 8; i++) { const x = cx - 18 + i * 5, t = 8 + lick(i * 1.7 + 1) * 3; spike(q, [x, 83], [x + lick(i) * 2, 82 - t], 6, EMBER); spike(q, [x, 83], [x, 83 - t * 0.55], 4, FLAME) }
      for (const [x0, x1] of [[-21, 5], [21, -5], [-9, 14], [9, -14]]) { q.line(cx + x0, 82, cx + x1, 70, stick, 3); q.line(cx + x0, 81, cx + x1, 69, hex('#8a4a28')) }
      // arms: the left held out and drooping at the wrist, the right flung up
      const arm = (at: Pt[], m: number) => {
        const c = curve(at)
        for (let i = 0; i < 5; i++) { const [x, y] = c[Math.floor((c.length - 1) * (0.14 + i * 0.17))]; spike(q, [x, y], [x - m * (2 + lick(i)), y - 8 - lick(i + m) * 2], 5, i % 2 ? red : EMBER); spike(q, [x, y], [x - m * 3, y + 7 + lick(i + 1)], 4, EMBER) }
        for (const [w, f] of [[8, EMBER], [6, FLAME], [3.6, cream]] as [number, RGB][]) for (const [x, y, t] of c) dot(q, x, y, (w * (1 - t * 0.35)) / 2, f)
        const [x, y] = at[at.length - 1], [u, v] = at[at.length - 2], a = Math.atan2(y - v, x - u)
        for (const k of [-0.75, -0.25, 0.25, 0.7]) q.line(x, y, x + Math.cos(a + k) * 6, y + Math.sin(a + k) * 6, k < 0 ? cream : FLAME, 2)
      }
      if (side) { arm([[46, 38], [55, 33 - b], [62, 24 - b * 2], [67, 18 - b * 2]], 1); arm([[45, 38], [36, 36 + b], [27, 32 + b * 2], [21, 33 + b * 3]], -1) }
      else { arm([[41, 38], [31, 34 + b], [21, 28 + b * 2], [13, 30 + b * 3]], -1); arm([[51, 38], [61, 33 - b], [68, 23 - b * 2], [76, 18 - b * 2]], 1) }
      for (const [r, f] of [[side ? 7 : 9, FLAME], [side ? 5 : 7, cream]] as [number, RGB][]) q.ellipse(cx, 39, r, r * 0.66, f)
      // the head, thrown back, in its blaze
      const hx = neck[0] + (side ? 0 : 0), hy = 25
      for (const [reach, w, f] of [[1, 7, red], [0.74, 6, EMBER], [0.5, 5, FLAME]] as [number, number, RGB][]) for (let i = 0; i < 7; i++) { const a = -Math.PI / 2 + (i - 3) * 0.42 - (side ? 0.5 : 0), l = (17 + lick(i) * 3 - Math.abs(i - 3)) * reach; spike(q, [hx + Math.cos(a) * 2, hy + Math.sin(a) * 2], [hx + Math.cos(a) * l, hy + Math.sin(a) * l], w, f) }
      q.rect(hx - 2, hy + 4, 4, 6, cream)
      q.ellipse(hx, hy, 5.6, 6.2, FLAME); if (!back) q.ellipse(hx + (side ? 1 : 0), hy + 1, 4.6, 5, cream)
      if (back) { spike(q, [hx - 2, hy + 4], [hx - 3, hy - 7], 4, EMBER); spike(q, [hx + 2, hy + 5], [hx + 3, hy - 6], 4, EMBER); return }
      if (side) { q.rect(hx + 5, hy, 2, 2, cream); q.rect(hx + 2, hy - 1, 2, 1, red); q.rect(hx + 3, hy + 3, 3, 2, red) }
      else { for (const u of [-4, 1]) { q.rect(hx + u, hy, 3, 1, red); q.set(hx + u + 1, hy - 1, red); q.set(hx + u + 1, hy, cream) } q.rect(hx - 2, hy + 3, 4, 1, red); q.rect(hx - 1, hy + 4, 2, 1, EMBER) }
    }
    if (back) turned(p, figure); else figure(p)
  }, spark(p, view, step) {
    // each comet on its own path away from the fire, its tail behind it
    for (const [x, y, dx, dy, big] of [[25, 20, -4, -2, 0], [13, 44, -2, 5, 1], [7, 14, -1, 2, 0], [20, 56, -3, 4, 0], [60, 8, 4, -1, 0], [80, 8, 3, 2, 1], [78, 36, 3, 3, 0], [72, 50, 3, 4, 1], [84, 54, 1, 4, 0], [32, 8, -3, -1, 0]]) {
      const t = ((step + x) % 4) * 0.5, u = x + dx * t, v = y + dy * t, m = (q: number) => Math.round(view === 'back' ? 91 - q : q)
      for (let i = 5 + big * 2; i >= 0; i--) { const a = m(u - dx * i * 0.36), c = Math.round(v - dy * i * 0.36 + i * i * 0.03); if (a < 2 || a > 88 || c < 2) continue; p.set(a, c, i > 3 ? hex('#c83c18') : i > 1 ? EMBER : FLAME); if (big && i < 4) { p.set(a + 1, c, i > 1 ? EMBER : FLAME); p.set(a, c + 1, i ? EMBER : hex('#fff6cc')); p.set(a + 1, c + 1, EMBER) } }
    }
  } },

  /** The storm god, a bare-chested giant of violet night with the glow of his own thunder on his chest: his hair a cloud of stars, a long beard, a chain for a belt over a mauve wrap, and in one raised fist a lightning bolt that reaches from the sky to the ground. */
  keranosGodOfStorms: { w: 88, h: 96, body: 40, glow: 0.2, paint(p, view, step) {
    const s = legs(step), d = sink(step), skin = hex('#62468e'), warm = hex('#d2936e'), hot = hex('#ffdcae'), wrap = hex('#8b6aa6'), pale = hex('#d8d0c4'), beard = hex('#3a2358'), chain = hex('#c6c2d2')
    const cloud = (q: Pixels, at: [number, number, number][]) => {
      for (const [x, y, r] of at) q.ellipse(x, y, r, r * 0.86, (u, v) => {
        const h = sky(Math.floor(u) + 9, Math.floor(v), step, 1.2), g = u + Math.sin(v * 0.35) * 4, n = Math.sin(g * 0.2 + v * 0.44 + step * 0.35) + Math.sin(g * 0.52 - v * 0.24 + 2) * 0.8
        return h.star ? WHITE : n > 1.2 ? hex('#f0a4f4') : n > 0.1 ? hex('#b45cd8') : n > -0.8 ? hex('#7a3cb4') : hex('#50308c')
      })
    }
    const curls = (u: number, v: number) => (Math.sin(u * 1.5 + Math.sin(v * 0.7) * 1.4) > 0.45 ? hex('#8452ac') : beard)
    const links = (q: Pixels, [x0, y0]: Pt, [x1, y1]: Pt, n: number) => { for (let i = 0; i <= n; i++) { const t = i / n, x = Math.round(x0 + (x1 - x0) * t), y = Math.round(y0 + (y1 - y0) * t + Math.sin(t * 3.14) * 2); q.rect(x - 1, y - 1, 3, 3, i % 2 ? lit(chain, 0.66) : chain); q.set(x, y, INK) } }
    const foot = (q: Pixels, x: number, lift: number, dir = 0) => { q.ellipse(x + dir * 2, 91 - lift, 5 + dir, 2.8, lit(skin, 0.95)); for (const k of [-2, 0, 2]) q.set(x + dir * 5 + k, 92 - lift, lit(skin, 1.4)) }
    if (view === 'side') {
      const y = d
      before(p, q => { const k = s * 4; tube(q, [[50, 38 + y], [56 - k * 0.6, 49 + y], [57 - k, 59 + y]], 9, 6, lit(skin, 0.75)); starry(q, step, () => 1); q.ellipse(57 - k, 63 + y, 3.4, 4, lit(skin, 0.72)) })
      foot(p, 44 + s * 5, s > 0 ? 0 : d, 1); foot(p, 38 - s * 5, s < 0 ? 0 : d, 1)
      before(p, q => { q.poly([[32, 56 + y], [53, 56 + y], [56 + s, 74], [57 + Math.abs(s) * 4, 88], [27 - Math.abs(s) * 3, 88], [30, 72]], (u, v) => { const k = Math.sin((u - 42) * (0.75 - (v - 56) * 0.008) + s * 0.6); return k > 0.5 ? lit(wrap, 1.25) : k < -0.45 ? lit(wrap, 0.68) : wrap }) })
      before(p, q => { q.poly([[31, 38 + y], [36, 32 + y], [48, 31 + y], [56, 37 + y], [56, 44 + y], [52, 50 + y], [53, 58 + y], [33, 58 + y], [34, 48 + y]], ball(skin, 42, 44 + y, 14, 14)); starry(q, step, x => (49 - x) / 14, 1.2); q.ellipse(52, 40 + y, 3.6, 4.4, warm); q.ellipse(53, 38.5 + y, 2, 2, hot); for (const k of [48, 52]) q.ellipse(51, k + y, 2, 1.4, warm) })
      links(p, [33, 57 + y], [53, 59 + y], 7)
      before(p, q => cloud(q, [[30, 24 + y, 8], [36, 16 + y, 10], [25, 17 + y, 8], [42, 12 + y, 7], [30, 31 + y, 7], [21, 11 + y, 5], [20, 25 + y, 5], [31, 10 + y, 6]]))
      before(p, q => {
        q.rect(40, 28 + y, 8, 7, lit(skin, 0.7)); q.ellipse(47, 22 + y, 7, 8, ball(hex('#8a66a8'), 47, 22 + y, 7, 8)); q.rect(53, 21 + y, 3, 4, hex('#a87c9c')); q.rect(54, 23 + y, 2, 2, warm)
        q.poly([[43, 25 + y], [54, 25 + y], [55, 31 + y], [52, 39 + y], [48, 42 + y], [44, 33 + y]], curls); q.rect(50, 19 + y, 5, 1, INK); q.rect(51, 20 + y, 2, 1, hex('#e8d4ff')); q.rect(52, 27 + y, 3, 1, INK)
      })
      before(p, q => cloud(q, [[42, 14 + y, 5], [39, 21 + y, 5]]))
      before(p, q => { tube(q, [[41, 39 + y], [53, 45 + y], [64, 31]], 11, 7.5, skin); starry(q, step, () => 1, 1.1) })
      return
    }
    const back = view === 'back', y = d
    const god = (q: Pixels) => {
      if (back) before(q, o => { tube(o, [[26, 38 + y], [17, 37], [16, 27]], 10, 7.5, skin); starry(o, step, () => 1); o.ellipse(16, 24, 5, 5, lit(skin, 0.9)) })
      foot(q, 36, s > 0 ? 3 : 0); foot(q, 53, s < 0 ? 3 : 0)
      before(q, o => {
        o.poly([[32, 56 + y], [57, 56 + y], [61, 74], [63, 88 - (s < 0 ? 2 : 0)], [45, 89], [26, 88 - (s > 0 ? 2 : 0)], [28, 72]], (u, v) => { const k = Math.sin((u - 44) * (0.72 - (v - 56) * 0.008) + s * 0.5 + v * 0.03); return k > 0.5 ? lit(wrap, 1.28) : k < -0.45 ? lit(wrap, 0.66) : wrap })
        if (!back) { o.poly([[52, 55 + y], [59, 52 + y], [62, 66], [60 + s, 80], [56 + s, 73], [53 + s, 79], [52, 66]], (u, v) => ((u + Math.floor(v / 9)) % 4 ? pale : lit(pale, 0.72))) }
      })
      before(q, o => {
        o.poly([[22, 38 + y], [28, 33 + y], [40, 31 + y], [52, 31 + y], [63, 34 + y], [66, 40 + y], [60, 48 + y], [57, 59 + y], [32, 59 + y], [30, 48 + y]], ball(skin, 44, 43 + y, 22, 15))
        starry(o, step, (x, v) => (back ? 1 : Math.hypot((x - 41) / 15, (v - 46 - y) / 14)), 1.3)
        if (back) { o.line(44, 36 + y, 44, 57 + y, DEEP, 2); o.line(32, 42 + y, 39, 46 + y, DEEP); o.line(57, 42 + y, 50, 46 + y, DEEP); return }
        const brawn = lit(warm, 0.7)
        o.ellipse(37, 41 + y, 7, 5, brawn); o.ellipse(51, 41 + y, 7, 5, lit(skin, 1.05)); o.ellipse(36.5, 40 + y, 6, 4, warm); o.ellipse(36, 39 + y, 3.4, 2, hot); o.ellipse(51, 40 + y, 5, 3, hex('#9a6a8a')); o.ellipse(50, 39 + y, 2, 1.2, warm)
        for (const v of [48, 52, 56]) { o.ellipse(41, v + y, 3, 1.7, v < 53 ? warm : brawn); o.ellipse(48, v + y, 3, 1.7, hex('#8a5c86')) }
        o.line(44, 39 + y, 44, 57 + y, hex('#3a2050'))
      })
      links(q, [33, 56 + y], [57, 60 + y], 8)
      before(q, o => { const k = s * 2; tube(o, [[62, 38 + y], [68, 49 + y], [71, 59 + y + k]], 10.5, 6.5, skin); starry(o, step, () => 1, 1.1); o.ellipse(72, 63 + y + k, 4, 4, skin); for (const i of [-3, -1, 1, 3]) o.line(72 + i, 65 + y + k, 71 + i * 1.4, 70 + y + k - Math.abs(i) * 0.4, i % 4 === 1 ? lit(skin, 1.2) : lit(skin, 0.85)); o.line(68, 62 + y + k, 66, 66 + y + k, skin) })
      if (!back) {
        before(q, o => cloud(o, [[38, 14 + y, 9], [30, 20 + y, 9], [46, 11 + y, 7], [27, 13 + y, 7], [32, 29 + y, 7], [52, 16 + y, 4], [33, 9 + y, 5]]))
        before(q, o => {
          o.ellipse(46, 21 + y, 7, 8.4, ball(hex('#8a66a8'), 46, 21 + y, 7, 8)); o.poly([[39, 25 + y], [43, 26 + y], [49, 26 + y], [53, 25 + y], [53, 30 + y], [50, 36 + y], [47, 44 + y], [45, 41 + y], [41, 35 + y], [39, 30 + y]], curls); o.rect(43, 25 + y, 7, 1, beard)
          o.rect(40, 18 + y, 5, 2, INK); o.rect(48, 18 + y, 5, 2, INK); o.rect(42, 20 + y, 2, 1, hex('#e8d4ff')); o.rect(49, 20 + y, 2, 1, hex('#e8d4ff')); o.rect(45, 20 + y, 3, 4, hex('#a87c9c')); o.rect(45, 23 + y, 2, 1, warm); o.rect(41, 16 + y, 4, 1, warm); o.rect(44, 27 + y, 5, 1, hex('#c08a90'))
        })
        before(q, o => cloud(o, [[43, 12 + y, 5], [37, 17 + y, 4]]))
        before(q, o => { tube(o, [[26, 38 + y], [17, 38], [16, 28]], 10.5, 7.5, skin); starry(o, step, () => 1) })
      } else before(q, o => cloud(o, [[46, 20 + y, 9], [38, 16 + y, 9], [30, 20 + y, 8], [47, 11 + y, 7], [24, 13 + y, 5], [38, 27 + y, 8], [45, 32 + y, 5]]))
    }
    if (back) turned(p, god); else god(p)
  }, spark(p, view, step) {
    const j = [0, 2, -1, 1][step % 4], k = [0, -1, 2, -2][step % 4], m = (at: Pt[]) => at.map(([x, y]) => [view === 'back' ? 88 - x : x, y] as Pt), skin = hex('#62468e')
    const side = view === 'side', hand: Pt = side ? [65, 25] : [16, 24]
    if (side) bolt(p, [[m([[57 + j, 3], [67, 9], [61 + k, 15], [65, 24], [63, 36], [70 + j, 46], [64 + k, 60], [72 + j, 74], [67, 91]]), 3], [m([[70 + j, 46], [78 + k, 54], [75, 64], [82 + j, 76], [80, 88]]), 1], [m([[64 + k, 60], [57 + j, 70], [60, 80], [54, 90]]), 1]])
    else if (view === 'front') bolt(p, [[m([[7 + j, 3], [20, 9], [12 + k, 15], [16, 24], [17, 36], [24 + j, 47], [22 + k, 60], [30 + j, 74], [33, 91]]), 3], [m([[24 + j, 47], [38, 52 + k], [49 + j, 64], [47, 76], [55 + k, 91]]), 2], [m([[22 + k, 60], [11, 64 + j], [13, 75], [6 + j, 88]]), 1]])
    else bolt(p, [[m([[7 + j, 3], [20, 9], [12 + k, 15], [16, 24], [17, 36], [21 + j, 47], [15 + k, 60], [22 + j, 74], [18, 91]]), 3], [m([[15 + k, 60], [8, 66 + j], [11, 76], [5 + j, 88]]), 1]])
    // his hair goes off into the sky as sparks of stars
    for (const [i, [x, y]] of ([[12, 6], [20, 3], [27, 3], [35, 2], [44, 2], [14, 12], [10, 20], [54, 6], [23, 7], [16, 17], [50, 3], [12, 27]] as Pt[]).entries()) { const a = m([[x + (side ? 0 : 6) + (i + step) % 2, y + ((i + step) % 4 > 1 ? 1 : 0)]])[0]; p.set(a[0], Math.max(2, a[1]), i % 3 ? hex('#c86ce8') : WHITE) }
    const [x, y] = m([hand])[0]
    before(p, q => { q.ellipse(x, y, 5, 4.6, ball(skin, x, y, 5, 5)); for (const v of [-2, 0, 2]) q.rect(x - 4, y + v, 7, 1, v ? lit(skin, 0.62) : lit(skin, 1.3)) })
  } },

  /** The fat demon who floats over the table: golden bull's horns, a grin, plates of gold laid on his great belly, flared gold cuffs, big greedy claws held out to either side, little dangling legs, and the night sky in his wings and all down one side of him. */
  masterOfTheFeast: { w: 120, h: 88, body: 38, flies: true, paint(p, view, step) {
    const b = [0, 1, 0, -1][step % 4], s = legs(step), skin = hex('#8e6a48'), gold = hex('#e0aa3c'), shine = hex('#ffe9a0'), claw = hex('#2c2228'), web = hex('#3c3650'), rib = hex('#6c5f74')
    const wing = (q: Pixels, x: number, y: number, m: number, beat: number, big = 1) => {
      const at = (u: number, v: number, k: number): Pt => [x + m * u * big, y + v * big + beat * k]
      const wrist = at(18, -22, 2), tips = [at(44, -21, 5), at(43, -2, 4), at(34, 10, 3), at(18, 14, 1)], rim: Pt[] = [[x, y], wrist, at(32, -27, 4)]
      tips.forEach((t, i) => { rim.push(t); const n = tips[i + 1]; if (n) rim.push([(t[0] + n[0]) / 2 * 0.76 + wrist[0] * 0.24, (t[1] + n[1]) / 2 * 0.76 + wrist[1] * 0.24]) })
      q.poly(rim, (u, v) => ((u * m * 0.6 + v) % 11 < 4 ? lit(web, 0.72) : web))
      for (let v = 0; v < q.h; v++) for (let u = 0; u < q.w; u++) if (q.solid(u, v)) { const h = sky(u, v, step, 1.8); if (h.star) q.set(u, v, h.c); else if (h.c === HAZE) q.set(u, v, hex('#463a86')) }
      q.line(x, y, wrist[0], wrist[1], rib, 3); q.line(wrist[0], wrist[1], rim[2][0], rim[2][1], rib, 2); q.line(rim[2][0], rim[2][1], tips[0][0], tips[0][1], rib)
      for (const t of tips.slice(1)) q.line(wrist[0], wrist[1], t[0], t[1], rib)
      spike(q, wrist, [wrist[0] - m * 3, wrist[1] - 6], 4, rib)
      for (const [u, v] of [[24, -16], [38, -14], [30, -2], [15, 2]]) { const [a, c] = at(u, v, 2); gleam(q, Math.round(a), Math.round(c)) }
    }
    /** An arm, its flared cuff, and a hand with long hooked fingers. */
    const arm = (q: Pixels, at: Pt[], turn: number, night: number, t = 1) => {
      tube(q, at, 11, 7.5, lit(skin, t)); const [x, y] = at[at.length - 1], [u, v] = at[at.length - 2], a = Math.atan2(y - v, x - u), c = Math.cos(a), e = Math.sin(a)
      q.ellipse(x + c * 4, y + e * 4, 5, 4.6, ball(lit(skin, t), x + c * 4, y + e * 4, 5, 5))
      const fingers = [-0.95, -0.4, 0.15, 0.7]
      for (const k of fingers) { const r = a + k, x1 = x + c * 4 + Math.cos(r) * 9, y1 = y + e * 4 + Math.sin(r) * 9; q.line(x + c * 4, y + e * 4, x1, y1, lit(skin, t * (k < 0 ? 1.1 : 0.82)), 2) }
      if (night) starry(q, step, () => 1)
      for (const k of fingers) { const r = a + k, x1 = x + c * 4 + Math.cos(r) * 9, y1 = y + e * 4 + Math.sin(r) * 9; q.line(x1, y1, x1 + Math.cos(r + turn) * 4, y1 + Math.sin(r + turn) * 4, night ? hex('#9a8cf0') : claw, 2) }
      const w = (k: number, r: number): Pt => [x - c * k - e * r, y - e * k + c * r]
      q.poly([w(-1, -4.6), w(-1, 4.6), w(10, 7.6), w(10, -7.6)], (m, n) => { const r = (m - x) * -e + (n - y) * c; return r < -3 ? shine : r > 3 ? lit(gold, 0.62) : gold }); q.line(...w(9.4, -7), ...w(9.4, 7), shine)
    }
    const horn = (q: Pixels, at: Pt[], t = 1) => { for (const [x, y, k] of curve(at)) dot(q, x, y, 3 * (1 - k * 0.78), lit(gold, 0.68 * t)); for (const [x, y, k] of curve(at)) dot(q, x - 0.5, y - 0.6, 2.2 * (1 - k * 0.8), lit(k > 0.8 ? shine : gold, t)); for (const [x, y, k] of curve(at)) if (Math.floor(k * 30) % 5 === 0 && k < 0.7) q.set(x, y, lit(gold, 0.6 * t)) }
    const leg = (q: Pixels, at: Pt[], night: boolean, t = 1) => { tube(q, at, 12, 4.5, lit(skin, t)); if (night) starry(q, step, () => 1); const [x, y] = at[at.length - 1]; q.poly([[x - 3, y - 3], [x + 3, y - 3], [x + 2, y + 5], [x - 1, y + 5]], claw); q.line(x, y - 2, x, y + 4, lit(skin, 0.6)) }
    /** A plate of gold that tapers to a point. */
    const plate = (q: Pixels, a: Pt, c: Pt, z: Pt, w: number) => { for (const [f, k] of [[lit(gold, 0.55), 1.3], [gold, 0.9], [shine, 0.3]] as [RGB, number][]) for (const [x, y, t] of curve([a, c, z])) dot(q, x, y - (k < 0.5 ? 1 : 0), (w * k * (1 - t * 0.8)) / 2, f) }
    if (view === 'side') {
      const y = b
      before(p, q => wing(q, 52, 36 + y, 1, -b * 1.2, 0.78)); before(p, q => arm(q, [[66, 38 + y], [79, 35 + y], [90, 29 + y - b]], 1.1, 1, 0.8)); before(p, q => leg(q, [[64, 60 + y], [71 + s, 67 + y], [66 + s * 2, 73 + y], [67 + s * 3, 78]], true, 0.8))
      before(p, q => { q.poly([[46, 32 + y], [56, 27 + y], [68, 30 + y], [75, 40 + y], [80, 50 + y], [78, 60 + y], [70, 67 + y], [54, 67 + y], [45, 60 + y], [42, 46 + y]], ball(skin, 62, 47 + y, 19, 20)); starry(q, step, (x, v) => (x < 56 ? (57 - x) / 10 : (v - 58 - y) / 8)); for (const i of [0, 1, 2]) plate(q, [57 - i, 44 + i * 7 + y], [67, 42 + i * 8 + y], [77 - Math.abs(i - 1), 46 + i * 6 + y], 5); gleam(q, 48, 48 + y); gleam(q, 52, 60 + y) })
      before(p, q => horn(q, [[69, 18 + y], [75, 17 + y], [81, 11 + y], [80, 4 + y]], 0.8))
      before(p, q => { q.ellipse(68, 24 + y, 7, 7.4, ball(skin, 68, 24 + y, 7, 7)); q.rect(73, 23 + y, 4, 3, skin); q.poly([[68, 26 + y], [77, 26 + y], [75, 32 + y], [68, 31 + y]], lit(skin, 0.9)); q.rect(70, 28 + y, 6, 2, INK); for (const k of [70, 72, 74]) q.set(k, 28 + y, WHITE); q.rect(70, 20 + y, 5, 1, lit(skin, 0.5)); q.rect(71, 21 + y, 3, 2, hex('#d9ccff')); q.set(73, 22 + y, INK) })
      before(p, q => horn(q, [[65, 18 + y], [58, 17 + y], [54, 11 + y], [57, 4 + y]])); before(p, q => wing(q, 50, 38 + y, -1, b * 1.6)); before(p, q => leg(q, [[56, 60 + y], [63 - s, 69 + y], [57 - s * 2, 75 + y], [59 - s * 3, 80]], false))
      before(p, q => arm(q, [[57, 38 + y], [70, 47 + y], [86, 46 + y + b]], 1.1, 0)); return
    }
    const back = view === 'back', y = b
    const demon = (q: Pixels) => {
      const wings = () => { before(q, o => wing(o, 48, 38 + y, -1, b * 1.6)); before(q, o => wing(o, 72, 38 + y, 1, b * 1.6)) }
      const arms = () => { before(q, o => arm(o, [[46, 37 + y], [36, 44 + y], [24, 48 + y + b]], -1.1, 0)); before(q, o => arm(o, [[74, 37 + y], [86, 40 + y], [97, 35 + y - b]], 1.1, 1)) }
      const shanks = () => { before(q, o => leg(o, [[46, 59 + y], [40 - s, 66 + y], [46, 73 + y + s], [47, 80 + s]], false)); before(q, o => leg(o, [[74, 59 + y], [80 + s, 65 + y], [74, 71 + y - s], [74, 77 - s]], true)) }
      if (back) { arms(); shanks() } else wings()
      const head = () => {
        before(q, o => horn(o, [[54, 19 + y], [46, 20 + y], [40, 14 + y], [41, 5 + y]])); before(q, o => horn(o, [[66, 19 + y], [74, 20 + y], [80, 14 + y], [79, 5 + y]]))
        before(q, o => {
          o.ellipse(60, 24 + y, 7.6, 7.4, ball(skin, 60, 24 + y, 7.6, 7.4)); starry(o, step, x => (x - 58) / 6, 1.2); if (back) return
          o.rect(54, 19 + y, 5, 2, lit(skin, 0.45)); o.rect(62, 19 + y, 5, 2, DEEP); o.rect(55, 21 + y, 3, 2, hex('#d9ccff')); o.rect(62, 21 + y, 3, 2, hex('#d9ccff')); o.set(57, 22 + y, INK); o.set(62, 22 + y, INK); o.rect(59, 23 + y, 2, 2, lit(skin, 1.3))
          o.rect(55, 26 + y, 10, 3, INK); for (const k of [55, 57, 59, 61, 63]) o.set(k, 26 + y, WHITE); for (const k of [56, 58, 62, 64]) o.set(k, 28 + y, WHITE); o.set(54, 25 + y, INK); o.set(65, 25 + y, INK)
        })
      }
      if (back) head()
      before(q, o => {
        o.ellipse(60, 37 + y, 19, 9, ball(skin, 60, 37 + y, 19, 9)); o.ellipse(60, 52 + y, 20, 19, ball(skin, 60, 52 + y, 20, 19))
        starry(o, step, (x, v) => (x - 58 + (v - 48 - y) * 0.25) / 16); for (const [u, v] of [[74, 46], [70, 62], [76, 54], [68, 36]]) gleam(o, u, v + y)
        if (back) { o.line(60, 34 + y, 60, 62 + y, lit(skin, 0.5)); return }
        o.line(50, 38 + y, 59, 40 + y, lit(skin, 0.6)); o.line(61, 40 + y, 70, 38 + y, DEEP)
        for (const i of [0, 1, 2]) { plate(o, [43 + (i === 2 ? 3 : 0), 43 + i * 7 + y], [51, 43 + i * 7 + y], [58, 48 + i * 7 + y], 5.4); plate(o, [76 - (i === 2 ? 3 : 0), 43 + i * 7 + y], [69, 43 + i * 7 + y], [62, 48 + i * 7 + y], 4.6) }
      })
      if (back) wings(); else { shanks(); arms(); head() }
    }
    if (back) turned(p, demon); else demon(p)
  } },

  /** The giant as big as a hill, gray and shaggy, stooping so low that he goes on his hands: one enormous crumbling arm planted in front of him, a small solemn face far up, long hair blown back by the wind, the stars shining in the hollow of his body, and dust about his feet. */
  doomwakeGiant: { w: 116, h: 98, body: 36, paint(p, view, step) {
    const s = legs(step), d = sink(step), hide = hex('#85767f'), dark = hex('#4a3f4c'), pale = hex('#b5a7a8'), face = hex('#cbb3a2'), hair = hex('#5e5358'), nail = hex('#d8c6bc'), plum = hex('#7d6680')
    const mane = (q: Pixels, x: number, y: number, n: number) => { for (let i = 0; i < n; i++) { const w = Math.sin(i * 1.7 + step * 1.57) * 1.6, f = i % 3 === 0 ? pale : i % 3 === 1 ? hair : lit(hair, 0.72); for (const [u, v, t] of curve([[x + 4 - i * 0.5, y + i * 1.1], [x - 9, y + 1 + i * 2], [x - 21, y + 3 + i * 2.6 + w], [x - 33 + (i % 4) * 3, y + 2 + i * 2.8 - w]])) q.rect(u, v, 1, t < 0.75 ? 2 : 1, f) } }
    /** The great arm: shaggy, with bits of it breaking off behind, and a hand as broad as a door. */
    const great = (q: Pixels, at: Pt[], m: number, lift: number) => {
      for (let i = 0; i < 9; i++) { const [x, y] = curve(at)[Math.floor((curve(at).length - 1) * (0.12 + i * 0.08))]; const k = 13 + (i % 3) * 3 + Math.sin(i + step * 1.57); q.line(x - m * 4, y, x - m * k, y + 5 + (i % 2) * 2, i % 2 ? dark : hair, 2) }
      tube(q, at, 28, 20, hide); const [x, y] = at[at.length - 1]
      shag(q, (_, v) => v < y + 1, dark, pale)
      q.ellipse(x, y + 4, 12, 8, ball(plum, x, y + 4, 12, 9))
      for (const [u, l] of [[-10, 8], [-4, 11], [3, 11], [9, 8]]) { const h = Math.round(y + 2), v = Math.min(95 - lift, h + l); before(q, o => { o.rect(x + u - 3, h, 6, v - h, ball(hex('#98808c'), x + u, h + 3, 4, 8)); o.rect(x + u - 2, v, 4, 1, plum); o.rect(x + u - 2, v - 4, 4, 4, nail); o.rect(x + u - 2, h + 2, 4, 1, dark) }) }
    }
    const leg = (q: Pixels, at: Pt[], t: number, dir = 0) => { tube(q, at, 17, 12, lit(plum, t)); starry(q, step, (_, v) => (82 - v) / 20); const [x, y] = at[at.length - 1]; q.ellipse(x + dir, y + 3, 9, 4, lit(plum, t * 0.9)) }
    if (view === 'side') {
      const y = d
      before(p, q => { tube(q, [[74, 42 + y], [84 - s * 3, 62], [82 - s * 7, 84 - (s < 0 ? 3 : 0)]], 17, 12, lit(plum, 0.72)); q.ellipse(84 - s * 7, 89 - (s < 0 ? 3 : 0), 8, 5, lit(plum, 0.66)) })
      before(p, q => leg(q, [[42, 60 + y], [44 + s * 3, 73], [42 + s * 6, 89 - (s > 0 ? 2 : 0)]], 0.7, 2))
      before(p, q => { q.poly([[28, 62 + y], [30, 50 + y], [40, 40 + y], [56, 28 + y], [72, 24 + y], [84, 30 + y], [88, 42 + y], [82, 54 + y], [66, 60 + y], [52, 68 + y], [36, 70 + y]], ball(hide, 58, 46 + y, 32, 24)); starry(q, step, (x, v) => (v - 45 - y + (x - 56) * 0.28) / 8, 0.8); shag(q, (x, v) => v < 44 + y - (x - 56) * 0.28, dark, pale); gleam(q, 52, 60 + y); gleam(q, 78, 50 + y) })
      before(p, q => leg(q, [[36, 62 + y], [33 - s * 3, 75], [32 - s * 6, 90 - (s < 0 ? 2 : 0)]], 1, 2))
      before(p, q => { tube(q, [[78, 32 + y], [86, 24 + y]], 14, 11, hide); shag(q, () => true, dark, pale) })
      before(p, q => mane(q, 84, 8 + y, 11))
      before(p, q => {
        q.ellipse(88, 17 + y, 8, 9.5, ball(face, 88, 17 + y, 8, 9.5)); q.rect(95, 15 + y, 2, 5, face); q.rect(96, 18 + y, 2, 2, lit(face, 0.85)); q.rect(91, 13 + y, 5, 2, lit(face, 0.55)); q.rect(92, 15 + y, 2, 2, INK); q.rect(92, 22 + y, 4, 1, hex('#6a4a4a'))
        for (let i = 0; i < 5; i++) q.line(91 - i * 2, 6 + y + (i > 2 ? 1 : 0), 82 - i, 12 + y + i * 3, i % 2 ? hair : lit(hair, 1.25), 2)
      })
      before(p, q => great(q, [[66, 40 + y], [66 + s * 2, 58], [66 + s * 7, 82 - (s > 0 ? 3 : 0)]], 1, s > 0 ? 2 : 0)); return
    }
    const back = view === 'back', y = d, up = s > 0 ? 3 : 0, up2 = s < 0 ? 3 : 0
    const giant = (q: Pixels) => {
      const far = () => before(q, o => { tube(o, [[88, 42 + y], [95, 62], [92, 84 - up2]], 18, 13, plum); shag(o, (_, v) => v < 56, dark, pale); for (const u of [-5, 0, 5]) { o.rect(90 + u, 86 - up2, 4, 8, lit(plum, u ? 0.8 : 1.1)); o.rect(91 + u, 91 - up2, 2, 3, nail) } })
      const near = () => before(q, o => great(o, [[36, 46 + y], [27, 62], [27, 82 - up]], 1, up ? 2 : 0))
      const thighs = () => { before(q, o => leg(o, [[54, 62 + y], [52, 76], [51, 89 - up2]], 0.85)); before(q, o => leg(o, [[74, 62 + y], [75, 76], [75, 89 - up]], 0.72)) }
      const trunk = () => before(q, o => {
        o.poly([[24, 50 + y], [28, 38 + y], [44, 27 + y], [62, 22 + y], [80, 24 + y], [94, 34 + y], [98, 46 + y], [90, 58 + y], [84, 70 + y], [46, 71 + y], [40, 62 + y]], ball(hide, 62, 46 + y, 36, 24))
        shag(o, () => true, dark, pale); starry(o, step, (x, v) => 1.7 - Math.hypot((x - 64 + (v - 54 - y) * 0.3) / (back ? 17 : 21), (v - 56 - y) / (back ? 13 : 19)) * 1.3, 0.8)
        for (const [u, v] of [[54, 58], [66, 64], [76, 57], [62, 51]]) gleam(o, u, v + y)
        if (!back) { o.line(62, 44 + y, 74, 47 + y, dark); o.line(76, 47 + y, 88, 44 + y, dark) }
      })
      const head = () => {
        before(q, o => mane(o, 73, 7 + y, 12)); if (back) { before(q, o => { o.ellipse(76, 16 + y, 9, 10, ball(hair, 76, 16 + y, 9, 10)); shag(o, () => true, dark, pale); for (let i = 0; i < 6; i++) o.line(70 + i * 2, 20 + y, 58 + i * 2 - (i % 2), 34 + y - i, i % 2 ? hair : pale, 2) }); return }
        before(q, o => {
          o.rect(70, 23 + y, 13, 7, hide); shag(o, () => true, dark, pale); o.ellipse(77, 16 + y, 8, 10.4, ball(face, 77, 16 + y, 8, 10.4)); o.rect(72, 12 + y, 5, 2, lit(face, 0.5)); o.rect(79, 12 + y, 5, 2, lit(face, 0.5)); o.rect(74, 14 + y, 2, 2, INK); o.rect(81, 14 + y, 2, 2, INK); o.rect(78, 14 + y, 2, 5, lit(face, 1.2)); o.rect(77, 19 + y, 4, 1, lit(face, 0.7)); o.rect(75, 22 + y, 7, 1, hex('#6a4a4a')); o.rect(76, 24 + y, 5, 1, lit(face, 0.75))
          for (let i = 0; i < 5; i++) o.line(80 - i * 2, 5 + y + (i > 2 ? 1 : 0), 69 - (i % 2), 9 + y + i * 4, i % 2 ? hair : lit(hair, 1.25), 2); o.line(81, 5 + y, 85, 12 + y, hair, 2)
        })
      }
      if (back) { head(); far(); near(); thighs(); trunk(); before(q, o => { mane(o, 70, 11 + y, 9) }) } else { thighs(); far(); trunk(); head(); near() }
    }
    if (back) turned(p, giant); else giant(p)
  }, spark(p, _, step) {
    for (const [i, [x, r]] of [[10, 4], [17, 3], [41, 4], [48, 3], [63, 4], [70, 3], [84, 3], [101, 4], [107, 3]].entries()) { const u = x + [0, 1, 2, 1][(step + i) % 4], k = r + ((step + i) % 2) * 0.8; p.ellipse(u, 96, k, k, (a, b) => (b > 95 ? null : a < u && b < 95 - k * 0.3 ? hex('#efe6da') : hex('#c9bbb0'))) }
  } },

  /** A woman with a flower for a head: a great wilting bloom of brown and gold with light in its throat, one bare pale arm hanging, a yellow-green gown tied with a sash, its folds falling into darkness and stars on one side, and motes of golden light about her. */
  eidolonOfBlossoms: { w: 64, h: 84, body: 37, glow: 0.2, paint(p, view, step) {
    const s = legs(step), d = sink(step), pale = hex('#c4dba6'), gown = hex('#7fa436'), light = hex('#bccf56'), fold = hex('#3d5a22'), shade = hex('#3a2438'), top = hex('#cbbb4a'), sash = hex('#a98a72'), bark = hex('#7d4c34'), plum = hex('#573246'), gold = hex('#e8a936'), glow = hex('#ffe58c')
    /** A petal from its root along a curve: widest past the middle, with a ridge and a pale lip. */
    const petal = (q: Pixels, at: Pt[], wide: number, f: RGB, lip: RGB) => { const r = (t: number) => Math.max(0.7, wide * Math.sin(Math.min(1, 0.16 + t * 0.92) * 3.0) ** 0.8); for (const [x, y, t] of curve(at)) dot(q, x, y, r(t), lip); for (const [x, y, t] of curve(at)) dot(q, x + 0.4, y + 0.9, r(t) - 1, f); curve(at).forEach(([x, y, t], i) => { if (t > 0.15 && t < 0.85 && i % 7 < 5) q.set(x, y + 1, lit(f, 0.7)) }) }
    const skirt = (q: Pixels, l: number, r: number, hl: number, hr: number, cx: number) => {
      q.poly([[l, 42 + d], [r, 42 + d], [r + 4, 56], [hr, 79 - (s < 0 ? 1 : 0)], [cx + 6, 81], [cx - 3 + s, 79], [hl, 81 - (s > 0 ? 1 : 0)], [l - 5, 58]], (x, v) => { const t = (v - 42) / 38, k = ((x - cx) / (6 + t * 13)) * 3.6 + s * 0.28 * t, n = Math.sin(k * 2.1); return n > 0.62 ? light : n > -0.2 ? gown : n > -0.72 ? fold : shade })
    }
    const arm = (q: Pixels, at: Pt[], t = 1) => { tube(q, at, 6.4, 4, lit(pale, t)); const [x, y] = at[at.length - 1]; q.ellipse(x, y + 2, 2.4, 2.8, lit(pale, t)); for (const k of [-2, 0, 2]) q.line(x + k * 0.8, y + 3, x + k * 1.1 + 1, y + 7 - Math.abs(k) * 0.5, lit(pale, t * (k < 1 ? 1.08 : 0.8))) }
    const w = [0, 1, 0, -1][step % 4]
    if (view === 'side') {
      before(p, q => arm(q, [[35, 30 + d], [40, 38 + d], [42 - s * 2, 46 + d], [45 - s * 3, 51 + d]], 0.86))
      before(p, q => { skirt(q, 26, 37, 15 - Math.abs(s), 46 + Math.abs(s), 31); starry(q, step, (x, v) => (27 - x + (v - 60) * 0.12) / 7, 0.8) })
      before(p, q => { q.poly([[26, 28 + d], [36, 27 + d], [40, 33 + d], [37, 43 + d], [26, 43 + d], [25, 36 + d]], ball(top, 32, 35 + d, 8, 9)); q.rect(25, 41 + d, 13, 3, sash); q.rect(25, 43 + d, 13, 1, lit(sash, 0.6)) })
      before(p, q => { q.line(36, 44 + d, 39 + s, 50 + d, sash, 2); q.line(36, 44 + d, 35 + s, 53 + d, lit(sash, 0.8), 2) })
      // the near arm, lost in the dark folds of a petal
      before(p, q => { petal(q, [[32, 25 + d], [29, 33 + d], [27 + s, 42 + d], [25 + s * 2, 53 + d]], 5.5, plum, shade); starry(q, step, (_, v) => (v - 33) / 8, 0.8) })
      before(p, q => { petal(q, [[32, 25 + d], [29, 16], [35, 8], [43, 8 + w]], 5.5, bark, hex('#a87440')); petal(q, [[32, 25 + d], [25, 15], [16, 11], [10, 18 + w]], 7, plum, bark) })
      before(p, q => { q.poly([[31, 27 + d], [23, 16], [30, 11], [42, 11], [46, 17], [36, 27 + d]], (x, y) => { const k = Math.hypot(x - 37, y - 18) + Math.sin(x * 1.3 + y) * 1.2; return k < 4 ? WHITE : k < 7 ? glow : k < 11 ? gold : bark }) })
      before(p, q => { petal(q, [[34, 27 + d], [41, 24], [48, 18], [51, 26 + w]], 4.6, bark, gold); petal(q, [[32, 27 + d], [26, 23], [17, 21], [13, 29 + w]], 6, hex('#8d5a34'), hex('#c08a44')) }); return
    }
    const back = view === 'back'
    const lady = (q: Pixels) => {
      before(q, o => { skirt(o, 25, 38, 14 - Math.abs(s), 47 + Math.abs(s), 31); starry(o, step, (x, v) => (25 - x + (v - 56) * 0.2) / 8, 0.8) })
      before(q, o => { o.poly([[23, 29 + d], [31, 27 + d], [40, 28 + d], [41, 33 + d], [38, 43 + d], [25, 43 + d]], ball(top, 32, 35 + d, 9, 9)); for (const [a, b] of [[28, 31], [33, 33], [37, 36]]) o.line(a, 31 + d, b, 40 + d, lit(top, 0.72)); o.rect(24, 41 + d, 15, 3, sash); o.rect(24, 43 + d, 15, 1, lit(sash, 0.6)) })
      if (!back) before(q, o => { for (const [x, y] of curve([[35, 43 + d], [42, 47 + d], [43 + s, 53 + d], [36 + s, 52 + d]])) o.rect(x, y, 2, 1, sash); o.line(33, 43 + d, 31 + s, 54 + d, lit(sash, 0.85), 2); o.rect(32, 41 + d, 4, 4, lit(sash, 1.25)) })
      before(q, o => arm(o, [[41, 31 + d], [45, 39 + d], [45 + w * 0.5, 47 + d - s], [48 + w, 53 + d - s]]))
      before(q, o => { petal(o, [[30, 27 + d], [23, 32 + d], [19, 41 + d], [17 + w, 52 + d]], 5.5, plum, shade); starry(o, step, (_, v) => (v - 34) / 8, 0.8) })
      before(q, o => { petal(o, [[32, 26 + d], [28, 16], [28, 9], [36, 7 + w]], 6.5, bark, hex('#a87440')); petal(o, [[33, 26 + d], [39, 16], [45, 10], [51, 14 + w]], 5.5, bark, hex('#a87440')); petal(o, [[31, 26 + d], [23, 15], [15, 10], [9, 18 + w]], 6.5, plum, bark) })
      if (!back) before(q, o => o.poly([[30, 29 + d], [21, 17], [27, 11], [42, 11], [46, 16], [35, 29 + d]], (x, y) => { const k = Math.hypot((x - 33) * 0.8, (y - 20) * 0.8) + Math.sin(x * 1.3 + y) * 1.2; return k < 3.6 ? WHITE : k < 6 ? glow : k < 9.5 ? gold : bark }))
      before(q, o => { petal(o, [[34, 29 + d], [42, 24], [49, 21], [50, 28 + w]], 5, hex('#8d5a34'), gold); petal(o, [[31, 29 + d], [23, 23], [14, 21], [11, 30 + w]], 6.4, hex('#8d5a34'), hex('#c08a44')) })
      if (back) before(q, o => { petal(o, [[32, 29 + d], [30, 23], [32, 14], [36, 12 + w]], 8, hex('#8d5a34'), hex('#c08a44')) })
    }
    if (back) turned(p, lady); else lady(p)
  }, spark(p, view, step) {
    for (const [i, [x, y]] of ([[11, 40], [6, 52], [17, 62], [10, 72], [53, 64], [57, 44], [20, 34], [50, 76], [28, 70], [4, 62]] as Pt[]).entries()) { const t = (step + i) % 4, u = (view === 'back' ? 63 - x : x) + [0, 1, 0, -1][t], v = y - t; p.set(u, v, i % 3 ? hex('#ffd060') : hex('#ffeeb0')); if (i % 3 === 1) { p.set(u + 1, v, hex('#ffb040')); p.set(u, v + 1, hex('#ffb040')); p.set(u + 1, v + 1, hex('#e08828')) } }
  } },
} satisfies Record<string, Beast>
