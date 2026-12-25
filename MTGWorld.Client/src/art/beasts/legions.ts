import { type Fill, hex, lit, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, GOLD, INK, legs, orb, sink, slab, STEEL, WHITE, WOOD } from './tools.ts'

type Pt = [number, number]
type Bead = [x: number, y: number, r: number]

/** A tapering, bending thing through several points, as thick as asked at each. */
const taper = (p: Pixels, at: Bead[], f: Fill) => at.forEach(([x, y, r], i) => {
  const [u, v, q] = at[i - 1] ?? [x, y, r], n = Math.max(1, Math.ceil(Math.hypot(x - u, y - v)))
  for (let k = 0; k <= n; k++) { const t = k / n, m = q + (r - q) * t; p.ellipse(u + (x - u) * t, v + (y - v) * t, m, m, f) }
})
/** The same, round to the eye: lit from above and the left. */
const limb = (p: Pixels, at: Bead[], f: RGB, hi = lit(f, 1.25), lo = lit(f, 0.66)) => {
  taper(p, at, lo)
  taper(p, at.map(([x, y, r]) => [x - r * 0.2, y - r * 0.2, Math.max(0.6, r * 0.78)]), f)
  taper(p, at.map(([x, y, r]) => [x - r * 0.4, y - r * 0.42, Math.max(0.5, r * 0.3)]), hi)
}
/** Something in front of what is painted already, with a dark edge where the two meet to tell them apart. */
const before = (p: Pixels, draw: (q: Pixels) => void) => {
  const q = new Pixels(p.w, p.h), own = new Pixels(p.w, p.h)
  draw(q); own.data.set(q.data); q.outline()
  for (let y = 0; y < q.h; y++) for (let x = 0; x < q.w; x++) if (own.solid(x, y) || (q.solid(x, y) && p.solid(x, y))) { const k = (y * q.w + x) * 4; p.set(x, y, [q.data[k], q.data[k + 1], q.data[k + 2]]) }
}
/** A horn or a thorn: wide where it grows, bent toward a third point, sharp at the tip. */
const horn = (p: Pixels, [x, y]: Pt, [u, v]: Pt, [a, b]: Pt, wide: number, f: RGB) => {
  const n = Math.ceil(Math.hypot(a - x, b - y) * 1.3)
  for (let i = 0; i <= n; i++) { const t = i / n, r = Math.max(0.6, wide * (1 - t)), k = (1 - t) ** 2, l = 2 * t * (1 - t), cx = k * x + l * u + t * t * a, cy = k * y + l * v + t * t * b; p.ellipse(cx, cy, r, r, (m) => (m + 0.5 < cx ? lit(f, 1.2) : t < 0.3 ? lit(f, 0.7) : lit(f, 0.86))) }
}
const deg = (a: number) => (a * Math.PI) / 180

const AMBER = hex('#f3c355'), HONEY = hex('#c98228'), CREAM = hex('#fff0bd'), JEWEL = hex('#2fb4c6')
/** One of Akroma's wings: long amber quills fanned from hanging to pointing up and out, paler ones over them, and a jeweled band where it bends. */
const wing = (p: Pixels, x: number, y: number, dir: number, up: number, tone: number, span = 1) => {
  const at = (t: number): Pt => [x + dir * (2 + 21 * t) * span, y - 17 * Math.sin(t * 1.75) - up * t]
  const plume = ([u, v]: Pt, a: number, long: number, wide: number, f: RGB) => {
    const c = Math.cos(a) * dir, s = Math.sin(a), tip = lit(f, 0.8), edge = lit(f, 0.62)
    for (let k = 0; k <= long; k++) { const r = wide * Math.min(1, (long - k) / 4 + 0.35); p.ellipse(u + c * k - s * dir * 0.9 * dir, v + s * k + Math.abs(c) * 1.1, r, r, edge) }
    for (let k = 0; k <= long; k++) { const r = wide * Math.min(1, (long - k) / 4 + 0.35); p.ellipse(u + c * k, v + s * k, r, r, k > long * 0.72 ? tip : f) }
  }
  for (let i = 10; i >= 0; i--) { const t = i / 10; plume(at(t), deg(84 - 112 * t - up * 2 * t), (11 + 8 * Math.sin(t * 2.4)) * (0.5 + span / 2), 1.9, lit(i % 2 ? AMBER : lit(AMBER, 0.9), tone)) }
  for (let i = 8; i >= 0; i--) { const t = i / 8; plume(at(t * 0.95), deg(80 - 100 * t - up * 2 * t), 7 + 3 * Math.sin(t * 2.4), 1.7, lit(CREAM, tone * (i % 2 ? 1 : 0.94))) }
  for (let i = 0; i <= 20; i++) { const [u, v] = at(i / 20); p.ellipse(u, v, 1.9, 1.9, lit(CREAM, tone)); p.set(u, v + 1, lit(HONEY, tone)) }
  const [u, v] = at(0.5); orb(p, u, v, 3, 3, lit(GOLD, tone)); p.rect(u - 1, v - 1, 2, 2, JEWEL); p.set(u - 1, v - 1, WHITE)
}

const CHROME = ['#f4fbff', '#a6d4e8', '#6c96ba', '#46568a', '#a05a92'].map(hex)
/** Polished shell: sky above, sea in the middle, and a blush of sunset from below. */
const chrome = (cx: number, cy: number, rx: number, ry: number, tone = 1): Fill => { const c = CHROME.map(f => lit(f, tone)); return (x, y) => { const t = ((x - cx) / rx) * 0.5 + ((y - cy) / ry) * 0.85; return c[t < -0.62 ? 0 : t < -0.25 ? 1 : t < 0.2 ? 2 : t < 0.62 ? 3 : 4] } }
const shell = (p: Pixels, x: number, y: number, rx: number, ry: number, tone = 1) => p.ellipse(x, y, rx, ry, chrome(x, y, rx, ry, tone))
const tube = (p: Pixels, at: Bead[], tone = 1) => { taper(p, at.map(([x, y, r]) => [x + r * 0.15, y + r * 0.3, r]), lit(CHROME[4], tone * 0.8)); taper(p, at, lit(CHROME[3], tone)); taper(p, at.map(([x, y, r]) => [x - r * 0.15, y - r * 0.2, r * 0.75]), lit(CHROME[2], tone)); taper(p, at.map(([x, y, r]) => [x - r * 0.35, y - r * 0.4, Math.max(0.5, r * 0.35)]), lit(CHROME[0], tone)) }
/** A pincer pointing some way, so far open: two saw-toothed fingers on a fat palm. */
const pincer = (p: Pixels, x: number, y: number, a: number, size: number, open: number, tone = 1) => {
  const c = Math.cos(a), s = Math.sin(a), at = (f: number, o: number, r: number): Bead => [x + c * f - s * o, y + s * f + c * o, r]
  for (const e of [1, -1]) {
    tube(p, [at(size * 0.3, e * size * 0.32, size * 0.3), at(size * 0.95, e * (size * 0.42 + open), size * 0.26), at(size * 1.6, e * (size * 0.16 + open * 0.8), 0.8)], tone)
    for (let i = 0; i < 4; i++) { const [u, v] = at(size * (0.75 + i * 0.22), e * (size * 0.12 + open * 0.8), 1); p.rect(Math.round(u), Math.round(v), 1, 1, i % 2 ? hex('#ffd6ea') : hex('#c8589a')) }
  }
  shell(p, x, y, size * 0.62, size * 0.56, tone)
}

const MAROON = hex('#a84a50'), WINE = hex('#5c2030'), ROSE = hex('#e39a86'), SPIT = hex('#cfeeff')
const HIDE = hex('#c98a44'), PITCH = hex('#2c2024'), SLATE = hex('#46566e'), TUSK = hex('#f1e2bd'), TURF = hex('#5f9a3c'), SOIL = hex('#6b4428')

/** Legions. */
export const LEGIONS = {
  /** The angel a grieving man dreamed up: violet hair on the wind, gold and turquoise armor, a violet train, and a sword as long as she is. */
  akroma: { w: 96, h: 70, body: 42, flies: true, glow: 0.12, paint(p, view, step) {
    const cx = 48, s = legs(step), d = [0, 1, 0, -1][step], up = [0, 4, 1, -4][step], side = view === 'side', back = view === 'back'
    const skin = hex('#f3c79c'), blush = hex('#d39468'), hair = hex('#5b35a4'), dusk = hex('#3a1f74'), shine = hex('#9a78e0'), white = hex('#fbeecb'), train = hex('#4a2a92'), night = hex('#2c1760')
    const jewel = (q: Pixels, x: number, y: number) => { q.rect(x - 1, y - 1, 4, 4, GOLD); q.rect(x, y, 2, 2, JEWEL); q.set(x, y, WHITE) }
    const sword = (q: Pixels, x: number, y: number, dx: number, dy: number) => {
      const n = Math.hypot(dx, dy), u = dx / n, v = dy / n
      q.poly([[x - v * 2.6, y + u * 2.6], [x + v * 2.6, y - u * 2.6], [x + dx * 0.86 + v * 2.2, y + dy * 0.86 - u * 2.2], [x + dx, y + dy], [x + dx * 0.86 - v * 2.2, y + dy * 0.86 + u * 2.2]], hex('#aab6c8'))
      q.poly([[x, y], [x + v * 2.6, y - u * 2.6], [x + dx * 0.86 + v * 2.2, y + dy * 0.86 - u * 2.2], [x + dx, y + dy]], hex('#eef4fb')); q.line(x, y, x + dx * 0.8, y + dy * 0.8, hex('#7c8aa2'))
      taper(q, [[x - v * 5 + u, y + u * 5 + v, 1.3], [x, y, 1.8], [x + v * 5 + u, y - u * 5 + v, 1.3]], hex('#d9702c')); q.line(x, y, x - u * 5, y - v * 5, WOOD, 2); jewel(q, Math.round(x - 1), Math.round(y - 1))
    }
    const leg = (q: Pixels, at: Bead[], tone: number) => { limb(q, at, lit(white, tone)); const [a, b] = [at[1], at[2]]; taper(q, [[a[0], a[1], 2.6], [(a[0] + b[0]) / 2, (a[1] + b[1]) / 2, 2.3]], lit(GOLD, tone)); q.rect(a[0] - 1, a[1] - 1, 2, 2, JEWEL) }
    const wave = (q: Pixels, at: Pt[], wide: number) => { for (let i = 0; i < at.length - 1; i++) { const [x, y] = at[i], [u, v] = at[i + 1], a = wide * (0.6 + i * 0.28), b = wide * (0.88 + i * 0.28); q.poly([[x, y - a / 2], [u, v - b / 2], [u, v + b / 2], [x, y + a / 2]], (m, n) => ((n - y + (m - x) * 0.3 + 40) % 5 < 1.6 ? night : (n - y + (m - x) * 0.3 + 40) % 5 < 2.6 ? hex('#7650c8') : train)) } }
    if (side) {
      const x = cx + 4, y = 29 + d
      wing(p, x - 2, y + 5, -1, up + 1, 0.72, 0.8)
      wave(p, [[x - 5, y + 17], [x - 14, y + 20 + s], [x - 23, y + 19 - s], [x - 33, y + 25 + s * 2]], 7)
      leg(p, [[x - 4, y + 18, 3.6], [x + 1, y + 26, 2.8], [x - 7 - s, y + 33, 1.6]], 0.76)
      before(p, q => leg(q, [[x - 3, y + 18, 3.8], [x - 2, y + 28, 2.9], [x - 9 + s, y + 38, 1.6]], 1))
      before(p, q => { q.poly([[x - 5, y + 1], [x + 3, y], [x + 6, y + 6], [x + 3, y + 12], [x + 4, y + 20], [x - 8, y + 20], [x - 4, y + 12]], slab(white, x - 7, 14)); q.poly([[x - 5, y + 2], [x + 3, y + 1], [x + 6, y + 6], [x + 3, y + 11], [x - 4, y + 11]], slab(GOLD, x - 5, 11)); q.rect(x - 6, y + 13, 9, 2, GOLD) }); jewel(p, x + 2, y + 5); p.poly([[x - 7, y + 16], [x + 3, y + 16], [x - 4, y + 24], [x - 10, y + 22]], train)
      before(p, q => wing(q, x - 4, y + 5, -1, up, 1, 1.12))
      const hx = x + 3, hy = y - 7
      before(p, q => { taper(q, [[hx - 1, hy - 3, 6], [hx - 7, hy - 1, 5], [hx - 13, hy + 1 + s, 3], [hx - 18, hy - 1 - s, 1]], dusk); taper(q, [[hx - 1, hy - 4, 5], [hx - 7, hy - 3, 3.6], [hx - 13, hy - 1 + s, 1.6]], hair) })
      before(p, q => { q.poly([[hx - 3, hy - 4], [hx + 5, hy - 4], [hx + 5, hy - 1], [hx + 7, hy + 1], [hx + 5, hy + 2], [hx + 4, hy + 6], [hx - 1, hy + 6], [hx - 3, hy + 2]], skin) })
      taper(p, [[hx - 3, hy - 5, 2.6], [hx + 3, hy - 6, 2.4]], hair); p.line(hx - 4, hy - 6, hx + 3, hy - 8, shine); p.line(hx - 10, hy - 3, hx - 5, hy - 5, shine); p.rect(hx - 4, hy - 3, 3, 5, hair)
      p.rect(hx + 3, hy - 1, 1, 2, INK); p.rect(hx + 2, hy - 2, 3, 1, dusk); p.rect(hx + 3, hy + 4, 2, 1, hex('#a83e4c')); p.rect(x - 2, y - 1, 6, 2, GOLD)
      before(p, q => { limb(q, [[x - 1, y + 4, 2.8], [x + 5, y + 11, 2.4], [x + 12, y + 12 - s, 2]], skin); taper(q, [[x + 6, y + 11.4, 3], [x + 10, y + 12 - s * 0.6, 2.8]], GOLD); q.rect(x + 7, y + 10, 2, 2, JEWEL); orb(q, x - 1, y + 3, 3.4, 3, GOLD) })
      before(p, q => { sword(q, x + 15, y + 14 - s, 17, 17); q.rect(x + 12, y + 10 - s, 3, 4, skin) })
      return
    }
    const y = 30 + d, m = back ? -1 : 1
    const tail = () => wave(p, [[cx + m * 4, y + 18], [cx + m * 13, y + 21 + s], [cx + m * 22, y + 20 - s], [cx + m * 33, y + 27 + s * 2]], 8)
    const wings = () => { wing(p, cx + 4, y + 5, 1, up, m > 0 ? 0.9 : 1, 1.12); wing(p, cx - 4, y + 5, -1, up, m > 0 ? 1 : 0.9, 1.12) }
    if (!back) { wings(); tail() }
    before(p, q => { leg(q, [[cx + m * 4, y + 19, 3.8], [cx + m * 6, y + 28 - s, 3], [cx + m * 4, y + 33 + s, 1.8]], 0.82); leg(q, [[cx - m * 4, y + 19, 3.8], [cx - m * 4, y + 29 + s, 3], [cx - m * 2, y + 38 + s * 0.5, 1.7]], 1) })
    before(p, q => {
      q.poly([[cx - 7, y + 1], [cx + 7, y + 1], [cx + 5, y + 12], [cx + 8, y + 21], [cx - 8, y + 21], [cx - 5, y + 12]], slab(white, cx - 8, 16))
      q.poly([[cx - 7, y + 2], [cx + 7, y + 2], [cx + 6, y + 8], [cx + 4, y + 12], [cx - 4, y + 12], [cx - 6, y + 8]], slab(GOLD, cx - 7, 14)); q.rect(cx - 6, y + 14, 12, 2, GOLD)
      q.poly([[cx - 3, y + 16], [cx + 4, y + 16], [cx + 3 + s, y + 26], [cx - 2 + s, y + 26]], (u) => (u < cx ? hex('#6a45bc') : train))
    })
    if (back) { p.line(cx, y + 3, cx, y + 11, HONEY) } else { p.rect(cx - 6, y + 5, 2, 1, HONEY); p.rect(cx + 4, y + 5, 2, 1, HONEY); p.line(cx - 5, y + 3, cx - 1, y + 7, CREAM); p.line(cx + 4, y + 3, cx + 1, y + 7, CREAM); jewel(p, cx - 1, y + 8); p.rect(cx - 2, y + 1, 4, 2, skin) }
    // One arm bears the sword, the other keeps the world at its distance.
    const arm = (q: Pixels, e: number, at: Bead[]) => { limb(q, at, lit(skin, e * m < 0 ? 1 : 0.92)); const [a, b] = [at[1], at[2]]; taper(q, [[a[0] * 0.8 + b[0] * 0.2, a[1] * 0.8 + b[1] * 0.2, 3], [a[0] * 0.3 + b[0] * 0.7, a[1] * 0.3 + b[1] * 0.7, 2.7]], GOLD); q.rect(Math.round((a[0] + b[0]) / 2) - 1, Math.round((a[1] + b[1]) / 2) - 1, 2, 2, JEWEL); orb(q, at[0][0], at[0][1] - 1, 3.6, 3, GOLD) }
    if (back) tail()
    before(p, q => arm(q, m, [[cx + m * 8, y + 4, 2.6], [cx + m * 14, y + 9 - s, 2.4], [cx + m * 20, y + 6 - s, 1.9]]))
    before(p, q => arm(q, -m, [[cx - m * 8, y + 4, 2.6], [cx - m * 13, y + 11, 2.4], [cx - m * 14, y + 18 + s, 2]]))
    before(p, q => { sword(q, cx - m * 15, y + 21 + s, -m * 16, 16); q.rect(cx - m * 14 - 2, y + 17 + s, 4, 3, skin) })
    if (back) wings()
    const hy = y - 7
    before(p, q => { q.ellipse(cx, hy - 1, 8, 8, dusk); taper(q, [[cx + m * 4, hy - 3, 5], [cx + m * 9, hy + 1, 3.6], [cx + m * 14, hy - s, 1.4]], dusk); taper(q, [[cx + m * 5, hy + 2, 4], [cx + m * 10, hy + 6, 2.8], [cx + m * 14, hy + 7 + s, 1]], dusk); taper(q, [[cx - m * 6, hy, 3], [cx - m * 8, hy + 5, 2], [cx - m * 7, hy + 8, 1]], dusk); q.ellipse(cx - 0.5, hy - 2.5, 7, 6.4, hair); taper(q, [[cx + m * 5, hy - 3, 3.4], [cx + m * 11, hy, 2], [cx + m * 16, hy - 2 - s, 0.8]], hair); taper(q, [[cx + m * 6, hy + 2, 2], [cx + m * 11, hy + 5, 1.2]], hair); if (back) taper(q, [[cx, hy + 2, 6], [cx + m * 2, hy + 9, 4], [cx + m * 5, hy + 13 + s, 1.6]], hair) })
    p.line(cx - 5, hy - 6, cx, hy - 8, shine); p.line(cx + 1, hy - 7, cx + 5, hy - 5, shine)
    if (back) { p.line(cx - 3, hy - 3, cx - 2, hy + 8, dusk); p.line(cx + 3, hy - 3, cx + 1, hy + 9, dusk); return }
    p.rect(cx - 4, hy - 3, 9, 8, skin); p.rect(cx - 3, hy + 5, 7, 2, skin); p.rect(cx + 3, hy - 2, 2, 7, lit(skin, 0.86)); p.rect(cx - 5, hy - 5, 10, 3, hair); p.poly([[cx - 1, hy - 5], [cx + 5, hy - 5], [cx + 6, hy + 1]], hair); p.line(cx - 4, hy - 3, cx - 1, hy - 5, shine)
    p.rect(cx - 3, hy, 2, 2, INK); p.rect(cx + 2, hy, 2, 2, INK); p.set(cx - 3, hy, hex('#4fd0e0')); p.set(cx + 2, hy, hex('#4fd0e0')); p.line(cx - 4, hy - 2, cx - 2, hy - 1, dusk); p.line(cx + 4, hy - 2, cx + 2, hy - 1, dusk); p.rect(cx, hy + 4, 2, 1, hex('#a83e4c')); p.set(cx - 3, hy + 3, blush)
  } },

  /** A spiny crab polished like a new car, with too many blue eyes, which has just come by a spear and wonders what you have. */
  chromeshellCrab: { w: 80, h: 60, body: 36, paint(p, view, step) {
    const cx = 40, foot = 57, s = legs(step), d = sink(step), side = view === 'side', back = view === 'back'
    const eye = (x: number, y: number, r = 2) => { p.ellipse(x, y, r + 1, r + 1, INK); p.ellipse(x, y, r, r, hex('#3f8cff')); p.set(x - 1, y - 1, WHITE); p.set(x, y, hex('#0c1c4c')) }
    const quill = (q: Pixels, x: number, y: number, a: number, long: number, i: number, bend = 0) => { const c = Math.cos(a), n = Math.sin(a), f = [hex('#3f7f98'), hex('#4a5490'), hex('#7a4a86')][i % 3], tip: Pt = [x + c * long + bend, y + n * long]; before(q, o => { horn(o, [x, y], [x + c * long * 0.6, y + n * long * 0.6], tip, 3, f); o.line(tip[0] - c * long * 0.3 - bend * 0.3, tip[1] - n * long * 0.3, tip[0], tip[1], i % 3 === 2 ? hex('#f0b4dc') : CHROME[1]) }) }
    const foots = (q: Pixels, x: number, y: number, e: number, i: number, tone: number) => { const lift = (i % 2 ? s : -s) > 0 ? 2 : 0, r = 7 + i * 4; tube(q, [[x, y, 2.6], [x + e * r * 0.7, y - 4 + i - lift, 2.2], [x + e * r, foot - 1 - lift, 0.8]], tone) }
    const spear = (q: Pixels, x: number, y: number, a: number, long: number) => { const c = Math.cos(a), n = Math.sin(a); q.line(x - c * long * 0.45, y - n * long * 0.45, x + c * long * 0.55, y + n * long * 0.55, WOOD, 2); const u = x + c * long * 0.55, v = y + n * long * 0.55; q.poly([[u - n * 3, v + c * 3], [u + n * 3, v - c * 3], [u + c * 8, v + n * 8]], STEEL); q.rect(u - 1, v - 1, 3, 3, hex('#d9702c')) }
    if (side) {
      const x = 32, y = 39 + d
      for (let i = 0; i < 3; i++) foots(p, x + 6 - i * 6, y + 5, i ? -1 : 1, i ? i - 1 : 1, 0.62)
      before(p, q => { tube(q, [[x + 12, y + 1, 3], [x + 20, y - 5, 2.8], [x + 24, y - 9 + s, 2.6]], 0.7); pincer(q, x + 27, y - 12 + s, deg(-20), 7, s > 0 ? 2.4 : 0.6, 0.72) })
      before(p, q => { for (let r = 0; r < 3; r++) for (let i = 0; i < 7; i++) quill(q, x - 1 + r * 2, y - 1, deg(196 + i * 14.5 + r * 7 + (i % 2 ? s : -s)), 28 - r * 7 - (i > 5 ? 5 : 0) + 2 * Math.sin(i * 2.1), i + r, -3) })
      before(p, q => { shell(q, x, y, 16, 9.5); shell(q, x + 9, y + 2, 8, 6) })
      for (let i = 0; i < 6; i++) before(p, q => quill(q, x - 11 + i * 4, y - 3 - (i % 2) * 2, deg(214 + i * 9), 9, i + 1, -1))
      for (let i = 0; i < 3; i++) before(p, q => foots(q, x + 5 - i * 6, y + 6, i ? -1 : 1, i ? i : 0, 1))
      for (let i = 0; i < 4; i++) p.line(x + 15, y + 3 + i, x + 18 + (i + step) % 2, y + 6 + i, hex('#b56a78'))
      before(p, q => { tube(q, [[x + 12, y - 4, 1.6], [x + 14, y - 10, 1.3]]); tube(q, [[x + 15, y - 2, 1.6], [x + 19, y - 6, 1.3]]) }); eye(x + 14, y - 12); eye(x + 20, y - 7); eye(x + 16, y - 1, 1)
      before(p, q => { spear(q, x + 26, y + 2 - s, deg(-82), 34) })
      before(p, q => { tube(q, [[x + 9, y + 5, 3.4], [x + 16, y + 10, 3], [x + 21, y + 8 - s, 2.8]]); pincer(q, x + 23, y + 6 - s, deg(-12), 8.5, s < 0 ? 1.6 : 0.6) })
      return
    }
    const y = 39 + d
    for (const e of [-1, 1]) for (let i = 2; i >= 0; i--) before(p, q => foots(q, cx + e * 9, y + 3, e, i, i ? 0.72 : 0.9))
    const m = back ? -1 : 1
    const arms = () => { for (const e of [-1, 1]) {
      const h = e * m < 0 ? s : -s
      before(p, q => tube(q, [[cx + e * 10, y + 1, 3.2], [cx + e * 19, y + 3, 3], [cx + e * 24, y - 3 + h, 2.8]], back ? 0.8 : 1))
      if (e * m < 0) before(p, q => spear(q, cx + e * 25, y - 6 + h, deg(back ? -80 : -100), 38))
      before(p, q => pincer(q, cx + e * 24, y - 6 + h, deg(e < 0 ? -78 : -102), 8.6, h > 0 ? 2.2 : 0.7, back ? 0.84 : 1))
    } }
    if (back) arms()
    before(p, q => { for (let r = 0; r < 3; r++) for (let i = 0; i < 9 - (r % 2); i++) quill(q, cx, y - 1, deg(204 + i * 16.5 + (r % 2) * 8 + (i % 2 ? s : -s)), 31 - r * 7 + 2 * Math.sin(i * 2.3), i + r) })
    before(p, q => shell(q, cx, y + (back ? 0 : 1), 15, back ? 11 : 9))
    if (back) {
      for (let r = 0; r < 3; r++) for (let i = 0; i < 5 - r % 2; i++) before(p, q => quill(q, cx - 9 + (r % 2) * 2.4 + i * 4.6, y - 5 + r * 5, deg(250 + i * 10), 9, i + r))
      return
    }
    for (let i = 0; i < 5; i++) before(p, q => quill(q, cx - 10 + i * 5, y - 5, deg(236 + i * 17), 8, i + 1))
    for (const e of [-1, 1]) { before(p, q => { tube(q, [[cx + e * 3, y - 2, 1.6], [cx + e * 4, y - 9 + (e * s > 0 ? 1 : 0), 1.3]]); tube(q, [[cx + e * 7, y - 1, 1.6], [cx + e * 11, y - 6, 1.3]]) }); eye(cx + e * 4, y - 10 + (e * s > 0 ? 1 : 0), 3); eye(cx + e * 11, y - 7); eye(cx + e * 2, y - 1, 1) }
    for (let i = -3; i <= 3; i++) p.line(cx + i * 1.6, y + 4, cx + i * 2 + ((i + step) % 2), y + 9, i % 2 ? hex('#7c3f5a') : hex('#d58a94')); p.rect(cx - 3, y + 3, 6, 2, hex('#3c2038'))
    arms()
  } },

  /** The Cabal's champion, whose touch is the end of things: red-tipped hair in a gold-ringed tail, a white painted face, bronze and black, a plum sash, and one long finger pointed at you. */
  phage: { w: 62, h: 62, body: 40, paint(p, view, step) {
    const cx = 31, foot = 59, s = legs(step), d = sink(step), side = view === 'side', back = view === 'back'
    const pale = hex('#ece6e2'), ash = hex('#b8aeb4'), black = hex('#3a2c3a'), jet = hex('#221824'), bronze = hex('#c5743a'), moss = hex('#4f8a5c'), plum = hex('#8a3a7c'), deep = hex('#5a2456'), red = hex('#d8402c'), lining = hex('#8c2c3a')
    const boot = (q: Pixels, at: Bead[], tone: number, toe: number) => { limb(q, at, lit(black, tone), lit(hex('#6c5a72'), tone)); const [k, f] = [at[1], at[2]]; q.ellipse(k[0], k[1], 2.4, 2.8, lit(moss, tone)); q.set(k[0] - 1, k[1] - 1, hex('#b6e6b4')); q.ellipse((k[0] + f[0]) / 2, (k[1] + f[1]) / 2 + 1, 1.4, 1.8, lit(moss, tone * 0.9)); q.rect(f[0] - (toe > 0 ? 2 : toe < 0 ? 4 : 3), f[1] - 1, 6, 3, lit(jet, tone)) }
    const claw = (q: Pixels, x: number, y: number, dir: number) => { q.rect(x - 1, y - 2, 4, 4, pale); q.rect(x + (dir > 0 ? 3 : -2), y - 2, 2, 1, pale); q.line(x + (dir > 0 ? 4 : -3), y - 2, x + dir * 7 + (dir > 0 ? 0 : 1), y - 2, jet); q.line(x + (dir > 0 ? 3 : -2), y, x + dir * 4 + (dir > 0 ? 0 : 1), y + 2, ash); q.line(x + (dir > 0 ? 2 : -1), y + 1, x + dir * 2 + (dir > 0 ? 0 : 1), y + 3, ash) }
    const glove = (q: Pixels, at: Bead[], tone = 1) => { limb(q, [at[0], at[1]], lit(pale, tone)); taper(q, [[at[0][0] * 0.55 + at[1][0] * 0.45, at[0][1] * 0.55 + at[1][1] * 0.45, 2.4], at[1], at[2]], lit(jet, tone)); taper(q, [[at[1][0] - 0.6, at[1][1] - 0.8, 1.2], [at[2][0], at[2][1] - 0.8, 0.9]], lit(hex('#6c5a72'), tone)) }
    const sash = (at: Pt[], wide: number) => before(p, q => { for (let i = 0; i < at.length - 1; i++) { const [x, y] = at[i], [u, v] = at[i + 1], a = wide * (0.5 + i * 0.3), b = wide * (0.8 + i * 0.3); q.poly([[x, y - a / 2], [u, v - b / 2], [u, v + b / 2], [x, y + a / 2]], (m, n) => { const t = (n - y - (m - x) * ((v - y) / ((u - x) || 1)) + 60) % 4; return t < 1.2 ? deep : t < 2.2 ? hex('#b860a4') : plum }) } })
    const spikes = (q: Pixels, x: number, y: number, e: number) => { horn(q, [x, y], [x + e * 3, y - 2], [x + e * 5, y - 8], 1.6, bronze); horn(q, [x + e, y + 2], [x + e * 5, y + 1], [x + e * 8, y - 3], 1.4, bronze) }
    const y = 25 + d
    if (side) {
      const x = cx - 2
      p.poly([[x - 5, y + 2], [x, y + 1], [x - 1, y + 14], [x - 5 - s, y + 31], [x - 15 - s * 2, y + 28], [x - 9, y + 12]], (u) => (u < x - 9 - s ? jet : u < x - 5 ? hex('#2e2030') : lining))
      sash([[x - 2, y + 14], [x - 11, y + 16 + s], [x - 18, y + 14 - s], [x - 26, y + 19 + s * 2]], 6)
      boot(p, [[x - 1, y + 15, 3.4], [x + 1 - s * 5, y + 23, 2.8], [x - 1 - s * 7, foot - 2 - (s > 0 ? 1 : 0), 2]], 0.66, 1)
      before(p, q => boot(q, [[x, y + 15, 3.6], [x + 3 + s * 5, y + 23, 3], [x + 1 + s * 7, foot - 2 - (s < 0 ? 1 : 0), 2.1]], 1, 1))
      before(p, q => { q.poly([[x - 4, y + 1], [x + 3, y], [x + 6, y + 6], [x + 3, y + 11], [x + 4, y + 17], [x - 4, y + 17], [x - 4, y + 9]], slab(black, x - 5, 11)); q.ellipse(x + 3, y + 5, 3, 3, moss); q.line(x, y + 2, x + 5, y + 8, bronze, 1); q.line(x - 3, y + 8, x + 3, y + 9, bronze); q.set(x + 2, y + 4, hex('#b6e6b4')); q.poly([[x - 4, y + 11], [x + 4, y + 12], [x + 4, y + 15], [x - 5, y + 16]], plum) })
      before(p, q => { q.poly([[x + 3, y + 16], [x + 6, y + 17], [x + 6 + s, y + 23], [x + 3 + s, y + 25], [x + 1, y + 20]], moss); q.set(x + 4, y + 19, jet) })
      const hx = x + 2, hy = y - 7
      before(p, q => { taper(q, [[hx - 3, hy - 3, 3.4], [hx - 8, hy - 2, 2.2], [hx - 12 - d, hy + 2 + s, 2.6], [hx - 15 - d, hy + 7 + s, 1]], hex('#5a2028')); q.rect(hx - 8, hy - 4, 2, 5, GOLD); q.ellipse(hx - 1, hy - 3, 6, 5.4, hex('#5a2028')) })
      before(p, q => { q.poly([[hx - 2, hy - 4], [hx + 5, hy - 4], [hx + 5, hy - 1], [hx + 7, hy + 1], [hx + 5, hy + 2], [hx + 4, hy + 6], [hx - 1, hy + 6], [hx - 2, hy + 2]], pale); for (let i = 0; i < 6; i++) horn(q, [hx - 4 + i * 1.7, hy - 4], [hx - 6 + i * 1.7, hy - 9], [hx - 11 + i * 2, hy - 8 - Math.min(i, 3) * 1.3], 2.4, i % 2 ? red : hex('#7a2830')) })
      p.rect(hx + 3, hy - 1, 1, 2, INK); p.rect(hx + 1, hy - 3, 4, 1, hex('#e8803c')); p.line(hx + 2, hy + 1, hx + 2, hy + 4, jet); p.set(hx + 4, hy + 2, jet); p.rect(hx + 3, hy + 4, 2, 1, jet)
      before(p, q => { spikes(q, x, y + 2, -1); glove(q, [[x, y + 4, 2.4], [x + 8, y + 5, 2.2], [x + 17, y + 2 - d, 1.8]]); claw(q, x + 18, y + 2 - d, 1) })
      return
    }
    const m = back ? -1 : 1, cape = () => before(p, q => q.poly([[cx - 7, y + 2], [cx + 7, y + 2], [cx + 13 + s, y + 28], [cx + 7 + s, y + 31], [cx + 2 + s, y + 28], [cx - 5 + s, y + 31], [cx - 13 + s, y + 27]], (u, v) => (back ? ((u + (v >> 3)) % 6 < 2 ? jet : hex('#33243a')) : (u + (v >> 3)) % 6 < 2 ? hex('#5e1c2a') : lining)))
    if (!back) cape()
    const trail = () => sash([[cx - m * 4, y + 15], [cx - m * 12, y + 18 + s], [cx - m * 18, y + 16 - s], [cx - m * 27, y + 22 + s * 2]], 6)
    if (!back) trail()
    before(p, q => boot(q, [[cx + m * 4, y + 16, 3.6], [cx + m * 6, y + 24 - (s < 0 ? 2 : 0), 3], [cx + m * 6, foot - 2 - (s < 0 ? 2 : 0), 2.2]], 0.8, 0))
    before(p, q => boot(q, [[cx - m * 4, y + 16, 3.6], [cx - m * 6, y + 24 - (s > 0 ? 2 : 0), 3], [cx - m * 6, foot - 2 - (s > 0 ? 2 : 0), 2.2]], 1, 0))
    before(p, q => { q.poly([[cx - 7, y + 1], [cx + 7, y + 1], [cx + 5, y + 10], [cx + 7, y + 18], [cx - 7, y + 18], [cx - 5, y + 10]], slab(black, cx - 7, 14)); q.poly([[cx - 6, y + 11], [cx + 6, y + 10], [cx + 7, y + 15], [cx - 7, y + 16]], (u, v) => ((u + v * 2) % 5 < 2 ? deep : plum)) })
    if (!back) {
      for (const e of [-1, 1]) { p.ellipse(cx + e * 3.5, y + 6, 2.9, 2.6, e < 0 ? moss : lit(moss, 0.8)); p.set(cx + e * 3.5 - 1, y + 5, hex('#b6e6b4')) }
      p.line(cx - 6, y + 2, cx - 1, y + 5, bronze); p.line(cx + 5, y + 2, cx, y + 5, bronze); p.line(cx - 6, y + 9, cx, y + 8, bronze); p.line(cx + 5, y + 9, cx, y + 8, bronze); p.rect(cx - 1, y + 4, 2, 6, bronze); p.rect(cx - 2, y - 1, 4, 3, pale)
      before(p, q => { q.poly([[cx + 3, y + 15], [cx + 8, y + 15], [cx + 8 + s, y + 22], [cx + 5 + s, y + 25], [cx + 3 + s, y + 21]], moss); q.set(cx + 4, y + 18, jet); q.set(cx + 6, y + 18, jet) })
    }
    before(p, q => { spikes(q, cx - 7, y + 3, -1); spikes(q, cx + 7, y + 3, 1) })
    before(p, q => { glove(q, [[cx - m * 7, y + 4, 2.4], [cx - m * 12, y + 10, 2.2], [cx - m * 13, y + 16 + s, 1.8]]); q.ellipse(cx - m * 13, y + 18 + s, 2.4, 2.4, pale); q.line(cx - m * 13 - 1, y + 19 + s, cx - m * 13 + 1, y + 19 + s, ash) })
    before(p, q => { glove(q, [[cx + m * 7, y + 4, 2.4], [cx + m * 13, y + 5, 2.2], [cx + m * 19, y + 1 - d, 1.8]], 1); claw(q, cx + m * 21 - (m < 0 ? 1 : 0), y + 1 - d, m) })
    if (back) { cape(); trail() }
    const hy = y - 7
    before(p, q => { taper(q, [[cx - m * 4, hy - 2, 3], [cx - m * 10, hy - 1, 2], [cx - m * 14, hy + 3 + s, 2.6], [cx - m * 16, hy + 8 + s, 1]], hex('#5a2028')); q.rect(cx - m * 10 - 1, hy - 3, 2, 5, GOLD); q.ellipse(cx, hy - 2, 7, 6.4, hex('#5a2028')); if (back) q.ellipse(cx, hy + 1, 6, 5, hex('#46161e')) })
    before(p, q => { for (const [i, k] of [[0, 0], [6, 1], [1, 1], [5, 0], [2, 0], [4, 1], [3, 0]]) horn(q, [cx - 5 + i * 1.6, hy - 4], [cx - 7 + i * 2.2 - m * 2, hy - 8], [cx - 9 + i * 2.6 - m * 4, hy - 8 - (3 - Math.abs(i - 3)) * 1.2 - k], 2.4, k ? red : hex('#7a2830')) })
    if (back) return
    p.rect(cx - 5, hy - 4, 10, 8, pale); p.rect(cx - 4, hy + 4, 8, 2, pale); p.rect(cx - 2, hy + 6, 4, 1, pale); p.rect(cx + 3, hy - 3, 2, 7, hex('#cfc4ca')); p.poly([[cx - 6, hy - 5], [cx + 6, hy - 5], [cx + 2, hy - 3], [cx, hy - 2], [cx - 3, hy - 3]], hex('#5a2028'))
    p.rect(cx - 4, hy - 1, 3, 1, hex('#e8803c')); p.rect(cx + 2, hy - 1, 3, 1, hex('#e8803c')); p.rect(cx - 3, hy, 2, 2, INK); p.rect(cx + 2, hy, 2, 2, INK); p.set(cx - 3, hy + 3, jet); p.set(cx - 3, hy + 2, jet); p.set(cx + 3, hy + 2, jet); p.set(cx + 3, hy + 3, jet); p.set(cx, hy - 2, jet); p.set(cx, hy - 1, jet); p.rect(cx - 1, hy + 4, 3, 1, jet)
  }, spark(p, view, step) {
    // What her finger has just been near isn't well.
    const x = view === 'side' ? 52 : view === 'front' ? 56 : 5, rot = [hex('#9fd06a'), hex('#6fa05a'), hex('#c8e88a')]
    for (let i = 0; i < 4; i++) p.rect(x + ((i * 5 + step) % 4) - 2, 21 - ((i * 4 + step * 3) % 14), 1 + (i % 2), 1 + (i % 2), rot[i % 3])
  } },

  /** Something between a scorpion and a bad dream, wine red: a hooked tail reared over its back, scythes for hands, an eyeless crested head on a jointed neck, and a wet, toothy grin. */
  clickslither: { w: 72, h: 66, body: 38, paint(p, view, step) {
    const cx = 36, foot = 63, s = legs(step), d = sink(step), side = view === 'side', back = view === 'back'
    const rings = (q: Pixels, at: Bead[], tone = 1) => at.forEach(([x, y, r], i) => { const [u, v] = at[i + 1] ?? at[i - 1]; q.ellipse(x + (u - x) * 0.3, y + (v - y) * 0.3 + 0.6, r + 0.4, r + 0.4, lit(WINE, tone)); orb(q, x, y, r, r * 0.92, lit(MAROON, tone)); q.rect(x - r * 0.5, y - r * 0.62, Math.max(1, r * 0.7), 1, lit(ROSE, tone)) })
    const stilt = (q: Pixels, hip: Pt, knee: Pt, tip: Pt, tone: number) => { limb(q, [[...hip, 2.4], [...knee, 1.9]], lit(MAROON, tone)); q.ellipse(knee[0], knee[1], 2.2, 2.2, lit(ROSE, tone * 0.9)); limb(q, [[...knee, 1.7], [tip[0], tip[1], 0.7]], lit(MAROON, tone * 0.9)) }
    const scythe = (q: Pixels, sh: Pt, el: Pt, wr: Pt, tip: Pt, tone: number) => { limb(q, [[...sh, 2.4], [...el, 2], [...wr, 2.2]], lit(MAROON, tone)); q.ellipse(el[0], el[1], 2.3, 2.3, lit(ROSE, tone * 0.85)); horn(q, wr, [wr[0] * 0.4 + tip[0] * 0.6 + (tip[0] > wr[0] ? 2 : -2), wr[1]], tip, 2.6, lit(hex('#7a2c3a'), tone)) }
    const fan = (q: Pixels, x: number, y: number, e: number) => { for (let i = 0; i < 2; i++) horn(q, [x, y], [x + e * (8 + i * 4), y - 18 + i * 6], [x + e * (22 + i * 2), y - 16 + i * 9 + s], 3.4, hex('#3c1826')) }
    if (side) {
      const x = 30, y = 40 + d
      before(p, q => fan(q, x - 6, y - 4, -1))
      for (const [i, h] of [[0, -9], [1, 6]] as Pt[]) stilt(p, [x + h * 0.7, y + 1], [x + h - 2 + (i ? s : -s) * 2, y + 7], [x + h - 5 + (i ? s : -s) * 5, foot - ((i ? s : -s) > 0 ? 2 : 0)], 0.6)
      scythe(p, [x + 11, y - 3], [x + 17, y - 9 + s], [x + 25, y - 1 + s], [x + 31, y + 12 + s], 0.62)
      before(p, q => rings(q, [[x - 8, y - 2, 5], [x - 11, y - 9, 4.8], [x - 11, y - 16, 4.4], [x - 8 + s * 0.4, y - 22, 3.9], [x - 3 + s * 0.8, y - 27, 3.4], [x + 3 + s, y - 30, 2.9], [x + 9 + s, y - 29, 2.5]]))
      before(p, q => horn(q, [x + 11 + s, y - 29], [x + 21 + s, y - 29], [x + 20 + s * 2, y - 15], 3, hex('#7a2c3a')))
      before(p, q => { rings(q, [[x - 5, y, 6.4], [x + 2, y - 1, 6.8], [x + 9, y - 2, 6.2]]) }); for (let i = 0; i < 3; i++) before(p, q => horn(q, [x - 5 + i * 6, y - 6], [x - 7 + i * 6, y - 9], [x - 10 + i * 6, y - 12], 1.8, hex('#7a2c3a')))
      before(p, q => rings(q, [[x + 12, y - 6, 5], [x + 15, y - 11, 4.4], [x + 20, y - 14, 4], [x + 25, y - 13, 3.8]])); for (let i = 0; i < 3; i++) before(p, q => horn(q, [x + 12 + i * 4.5, y - 13 - (i ? 4 : 0)], [x + 11 + i * 4, y - 17 - (i ? 3 : 0)], [x + 7 + i * 4.5, y - 19 - (i ? 3 : 0)], 1.5, hex('#7a2c3a')))
      for (const [i, h] of [[0, -4], [1, 8]] as Pt[]) before(p, q => stilt(q, [x + h, y + 3], [x + h + 2 + (i ? -s : s) * 2, y + 9], [x + h - 1 + (i ? -s : s) * 5, foot - ((i ? -s : s) > 0 ? 2 : 0)], 1))
      const hx = x + 29, hy = y - 10
      before(p, q => { q.poly([[hx - 5, hy - 4], [hx - 7, hy - 13], [hx, hy - 6], [hx + 5, hy - 3], [hx + 9, hy + 2], [hx + 8, hy + 5], [hx, hy + 4], [hx - 5, hy + 3]], ball(MAROON, hx, hy - 1, 9, 8)); q.poly([[hx - 4, hy + 3], [hx + 1, hy + 6], [hx + 7, hy + 8 + d], [hx + 6, hy + 11 + d], [hx - 1, hy + 10 + d], [hx - 5, hy + 5]], lit(MAROON, 0.75)) })
      p.poly([[hx - 2, hy + 4], [hx + 8, hy + 5], [hx + 6, hy + 8 + d], [hx, hy + 6 + d]], hex('#3a0f1a')); for (let i = 0; i < 4; i++) p.rect(hx + 1 + i * 2, hy + 4, 1, 2 + (i % 2), WHITE); for (let i = 0; i < 3; i++) p.rect(hx + 2 + i * 2, hy + 7 + d, 1, 1, WHITE)
      p.line(hx - 5, hy - 9, hx + 5, hy - 2, ROSE); p.line(hx - 2, hy + 1, hx + 4, hy + 2, WINE)
      before(p, q => scythe(q, [x + 10, y], [x + 15, y - 5 - s], [x + 21, y + 5 - s], [x + 28, y + 18 - s], 1))
      return
    }
    const m = back ? -1 : 1, y = 41 + d
    const tail = (tone: number) => { before(p, q => rings(q, [[cx, y - 4, 5.6], [cx - m * 3, y - 12, 5], [cx - m * 5, y - 19, 4.5], [cx - m * 4 + s * 0.5, y - 26, 4], [cx + s, y - 31, 3.4], [cx + m * 6 + s, y - 33, 2.9]], tone)); before(p, q => horn(q, [cx + m * 8 + s, y - 33], [cx + m * 18 + s, y - 34], [cx + m * 17 + s * 2, y - 19], 3, lit(hex('#7a2c3a'), tone))) }
    before(p, q => { fan(q, cx - 7, y - 6, -1); fan(q, cx + 7, y - 6, 1) })
    if (!back) tail(0.86)
    for (const e of [-1, 1]) for (const i of [1, 0]) { const l = (i ? e : -e) * s > 0 ? 2 : 0; before(p, q => stilt(q, [cx + e * 6, y + 2], [cx + e * (i ? 13 : 10), y + (i ? 3 : 6) - l], [cx + e * (i ? 17 : 10), foot - (i ? 2 : 0) - l], i ? 0.72 : 1)) }
    const blades = () => { for (const e of [-1, 1]) before(p, q => scythe(q, [cx + e * 7, y - 4], [cx + e * 15, y - 9 + e * s], [cx + e * 23, y - 5 + e * s], [cx + e * 19, y + 15 + e * s], back ? 0.7 : e < 0 ? 1 : 0.86)) }
    if (back) blades()
    before(p, q => { orb(q, cx, y, 9, 7.4, MAROON); q.rect(cx - 6, y + 3, 12, 1, WINE); q.rect(cx - 7, y, 14, 1, WINE) })
    if (back) { tail(1); return }
    blades()
    before(p, q => rings(q, [[cx, y - 6, 6], [cx, y - 9, 5.6]])); for (const e of [-1, 1]) before(p, q => horn(q, [cx + e * 4, y - 12], [cx + e * 7, y - 15], [cx + e * 9, y - 18], 1.7, hex('#7a2c3a')))
    const hy = y - 3 + (s ? 1 : 0)
    before(p, q => { q.poly([[cx - 5, hy - 4], [cx, hy - 14], [cx + 5, hy - 4], [cx + 7, hy + 1], [cx + 5, hy + 5], [cx - 5, hy + 5], [cx - 7, hy + 1]], ball(MAROON, cx, hy - 2, 8, 9)); q.poly([[cx - 6, hy + 4], [cx + 6, hy + 4], [cx + 5, hy + 11 + d], [cx + 2, hy + 13 + d], [cx - 2, hy + 13 + d], [cx - 5, hy + 11 + d]], lit(MAROON, 0.75)) })
    p.poly([[cx - 5, hy + 4], [cx + 5, hy + 4], [cx + 4, hy + 10 + d], [cx - 4, hy + 10 + d]], hex('#3a0f1a')); for (const u of [-5, -3, -1, 1, 3]) p.rect(cx + u, hy + 4, 1, u % 3 ? 2 : 3, WHITE); for (const u of [-4, -2, 0, 2]) p.rect(cx + u, hy + 9 + d, 1, 2, WHITE); p.rect(cx - 5, hy + 3, 10, 1, WINE)
    p.line(cx - 1, hy - 11, cx - 1, hy - 1, ROSE); p.line(cx - 5, hy - 2, cx - 3, hy + 1, WINE); p.line(cx + 4, hy - 2, cx + 2, hy + 1, WINE)
  }, spark(p, view, step) {
    if (view === 'back') return
    const d = sink(step); if (view === 'side') { p.rect(64, 41 + d, 1, 3 + step, SPIT); p.rect(61, 42 + d, 1, 2 + ((step + 2) % 4), SPIT) } else { p.rect(33, 53 + d, 1, 2 + step, SPIT); p.rect(38, 52 + d, 1, 2 + ((step + 2) % 4), SPIT) }
  } },

  /** The biggest thing there is: a shaggy, four-armed hill of a beast with a mask of bone and ivory horns all over, which has picked up a bit of meadow, tree and all, to see what is under it. */
  krosanCloudscraper: { w: 98, h: 84, body: 38, paint(p, view, step) {
    const cx = 49, foot = 81, s = legs(step), d = sink(step), side = view === 'side', back = view === 'back'
    const fist = (q: Pixels, x: number, y: number, tone: number, r = 5) => { orb(q, x, y, r, r * 0.86, lit(SLATE, tone)); for (let i = 0; i < 3; i++) { q.ellipse(x - r * 0.7 + i * r * 0.7, y + r * 0.6, 1.6, 1.5, lit(SLATE, tone * (0.95 - i * 0.12))); q.rect(x - r * 0.7 + i * r * 0.7 - 1, y + r * 0.6, 1, 1, lit(SLATE, tone * 1.35)) } }
    const thorn = (q: Pixels, x: number, y: number, dx: number, dy: number, w = 2.2) => horn(q, [x, y], [x + dx * 0.4, y + dy * 0.7], [x + dx, y + dy], w, TUSK)
    /** Upper arm in hide, forearm and hand in slate, and horns at the elbow. */
    const arm = (q: Pixels, sh: Bead, el: Bead, wr: Bead, tone: number, out: number) => { limb(q, [sh, el], lit(HIDE, tone)); limb(q, [[(sh[0] + el[0] * 3) / 4, (sh[1] + el[1] * 3) / 4, el[2]], [el[0], el[1], el[2]], wr], lit(SLATE, tone), lit(hex('#8aa0bc'), tone)); for (const [t, w] of [[0.35, 2.2], [0.95, 3.2]]) thorn(q, sh[0] + (el[0] - sh[0]) * t + out * el[2] * 0.75, sh[1] + (el[1] - sh[1]) * t - (Math.abs(el[0] - sh[0]) > 9 ? el[2] * 0.6 : 0), out * (t > 0.5 ? 6 : 3), t > 0.5 ? -8 : -6, w); for (const t of [0.3, 0.55]) { const u = sh[0] + (el[0] - sh[0]) * t, v = sh[1] + (el[1] - sh[1]) * t; q.line(u - 1, v + 1, u + sh[2] * 0.55, v - 1, lit(HIDE, tone * 0.6)) } }
    const grasp = (q: Pixels, x: number, y: number, e: number, tone: number) => { orb(q, x, y, 4.6, 4.2, lit(SLATE, tone)); for (let i = 0; i < 4; i++) horn(q, [x - 4 + i * 2.6, y - 2], [x - 6 + i * 4, y - 7], [x - 5 + i * 3.4 + e * 2 + (i + step) % 2, y - 10 + Math.abs(i - 1.5)], 1.7, lit(SLATE, tone * 1.1)) }
    const meadow = (q: Pixels, x: number, y: number) => { for (let i = 0; i < 6; i++) q.line(x - 8 + i * 3, y + 2, x - 8 + i * 3 + ((i + step) % 2), y + 7 + ((i * 5) % 5), i % 2 ? SOIL : lit(SOIL, 0.7)); q.poly([[x - 11, y - 1], [x + 11, y - 1], [x + 7, y + 4], [x, y + 6], [x - 7, y + 4]], (u, v) => ((u * 3 + v * 5) % 7 < 2 ? lit(SOIL, 0.75) : SOIL)); q.ellipse(x, y - 1, 11, 2.6, ball(TURF, x, y - 1, 11, 3)); q.rect(x + 2, y - 7, 2, 6, WOOD); orb(q, x + 3, y - 10, 4.6, 4, hex('#4b8a3a')); q.set(x - 6, y - 3, hex('#ffd84a')); q.set(x - 3, y - 4, hex('#f4a0c0')); for (let i = 0; i < 7; i++) q.set(x - 9 + i * 2.6, y - 4, TURF) }
    const mane = (q: Pixels, x: number, y: number, rx: number, ry: number, from: number, to: number) => { q.ellipse(x, y, rx, ry, PITCH); for (let i = 0; i <= 22; i++) { const a = deg(from + (to - from) * i / 22), l = 1.18 + 0.1 * Math.sin(i * 2.7 + step), u = x + Math.cos(a) * rx * 0.7, v = y + Math.sin(a) * ry * 0.7; horn(q, [u, v], [x + Math.cos(a) * rx, y + Math.sin(a) * ry + 1], [x + Math.cos(a) * rx * l, y + Math.sin(a) * ry * l + 2], 2.2, i % 3 ? PITCH : hex('#6b4a34')) } }
    const y = 44 + d
    if (side) {
      const x = 40
      // The far pair of arms: one up in the clouds, one on the ground.
      before(p, q => { arm(q, [x + 9, y - 14, 5.4], [x + 24, y - 20 - s, 4.4], [x + 33, y - 29 - s, 3.4], 0.66, 1); grasp(q, x + 35, y - 30 - s, 1, 0.74) })
      before(p, q => { const l = s > 0 ? 3 : 0; arm(q, [x + 13, y - 4, 6], [x + 22 + s * 3, y + 12 - l, 5], [x + 20 + s * 5, foot - 7 - l, 4.4], 0.62, 1); fist(q, x + 21 + s * 5, foot - 4 - l, 0.66, 5.4) })
      limb(p, [[x - 12, y + 10, 7], [x - 10 - s * 3, y + 21, 5], [x - 14 - s * 4, foot - 5 - (s < 0 ? 2 : 0), 4]], lit(HIDE, 0.6)); fist(p, x - 11 - s * 4, foot - 3 - (s < 0 ? 2 : 0), 0.6, 5)
      before(p, q => { taper(q, [[x - 16, y + 6, 9], [x - 6, y - 2, 13], [x + 6, y - 6, 14]], lit(HIDE, 0.7)); taper(q, [[x - 17, y + 4, 7.6], [x - 7, y - 4, 11], [x + 5, y - 8, 12]], HIDE); taper(q, [[x - 18, y, 3], [x - 8, y - 10, 4], [x + 2, y - 15, 4]], lit(HIDE, 1.2)) })
      for (let i = 0; i < 4; i++) p.line(x - 9 + i * 4, y + 1, x - 11 + i * 4, y + 7, lit(HIDE, 0.7))
      before(p, q => { const l = s > 0 ? 2 : 0; limb(q, [[x - 15, y + 10, 8.4], [x - 11 + s * 3, y + 22 - l, 5.8], [x - 16 + s * 4, foot - 5 - l, 4.4]], HIDE); fist(q, x - 13 + s * 4, foot - 3 - l, 1, 5.6); thorn(q, x - 7 + s * 3, y + 20 - l, 4, -5) })
      before(p, q => mane(q, x + 11, y - 10, 13, 13, 100, 330))
      for (let i = 0; i < 7; i++) before(p, q => thorn(q, x - 20 + i * 5.4, y - 3 - Math.sin((i + 1) * 0.42) * 17, -5, -9 - (i > 2 ? 2 : 0), 2.8))
      const hx = x + 25, hy = y - 6
      before(p, q => { q.ellipse(hx - 4, hy + 1, 8, 9, PITCH); q.poly([[hx - 6, hy - 8], [hx + 2, hy - 9], [hx + 7, hy - 4], [hx + 11, hy], [hx + 10, hy + 4], [hx + 3, hy + 4], [hx - 3, hy + 3], [hx - 7, hy - 1]], ball(hex('#e0bd78'), hx, hy - 2, 10, 8)); q.poly([[hx - 5, hy + 5], [hx + 2, hy + 8], [hx + 9, hy + 10 + d], [hx + 7, hy + 14 + d], [hx, hy + 14 + d], [hx - 6, hy + 9]], hex('#b98a4c')) })
      p.poly([[hx - 2, hy + 4], [hx + 10, hy + 4], [hx + 8, hy + 10 + d], [hx, hy + 9 + d]], hex('#4a1424')); p.rect(hx + 2, hy + 8 + d, 5, 2, hex('#c8546a')); p.poly([[hx + 7, hy + 3], [hx + 10, hy + 3], [hx + 8, hy + 12]], TUSK); for (const u of [0, 3, 5]) p.rect(hx + u, hy + 4, 1, 2, WHITE); thorn(p, hx + 6, hy + 13 + d, 3, 4, 1.6); for (let i = 0; i < 3; i++) thorn(p, hx + i * 3, hy + 13 + d, 0, 3, 1.2)
      p.rect(hx + 2, hy - 4, 4, 3, INK); p.rect(hx + 3, hy - 3, 2, 2, hex('#ff9a30')); p.line(hx + 1, hy - 5, hx + 7, hy - 3, hex('#9a6a34')); p.set(hx + 9, hy, INK)
      before(p, q => { const l = s < 0 ? 3 : 0; arm(q, [x + 8, y - 1, 7.4], [x + 13 - s * 3, y + 14 - l, 6], [x + 10 - s * 5, foot - 7 - l, 5], 1, -1); fist(q, x + 11 - s * 5, foot - 4 - l, 1, 6.2) })
      before(p, q => { arm(q, [x - 1, y - 11, 6], [x - 12, y - 21 + s, 4.8], [x - 21, y - 23 + s, 3.6], 1, -1) }); before(p, q => meadow(q, x - 24, y - 26 + s)); before(p, q => fist(q, x - 23, y - 22 + s, 1, 4.4))
      return
    }
    const m = back ? -1 : 1
    const high = () => {
      before(p, q => { arm(q, [cx + m * 13, y - 12, 6], [cx + m * 27, y - 17 - s, 4.8], [cx + m * 34, y - 28 - s, 3.6], m > 0 ? 0.84 : 1, m); grasp(q, cx + m * 36, y - 31 - s, -m, 1) })
      before(p, q => arm(q, [cx - m * 13, y - 12, 6], [cx - m * 27, y - 15 + s, 4.8], [cx - m * 34, y - 21 + s, 3.6], m > 0 ? 1 : 0.84, -m)); before(p, q => meadow(q, cx - m * 35, y - 25 + s)); before(p, q => fist(q, cx - m * 35, y - 21 + s, 1, 4.6))
    }
    const low = (tone: number) => { for (const e of [-1, 1]) before(p, q => { const l = e * s > 0 ? 3 : 0, t = tone * (e < 0 ? 1 : 0.86); arm(q, [cx + e * 16, y - 2, 7.6], [cx + e * 24, y + 14 - l, 6.2], [cx + e * 21, foot - 8 - l, 5.2], t, e); fist(q, cx + e * 21, foot - 4 - l, t, 6.6) }) }
    high()
    if (back) low(0.8)
    for (const e of [-1, 1]) before(p, q => { const l = e * s < 0 ? 2 : 0; limb(q, [[cx + e * 8, y + 10, 8], [cx + e * 10, y + 22 - l, 5.8], [cx + e * 9, foot - 5 - l, 4.6]], lit(HIDE, back ? 1 : 0.7)); fist(q, cx + e * 9, foot - 3 - l, back ? 0.95 : 0.7, 5.6) })
    before(p, q => { orb(q, cx, y + 1, 18, 17, HIDE) })
    if (back) {
      p.line(cx, y - 8, cx, y + 14, lit(HIDE, 0.6), 2); for (const e of [-1, 1]) { p.line(cx + e * 5, y + 1, cx + e * 13, y - 3, lit(HIDE, 0.72)); p.line(cx + e * 5, y + 8, cx + e * 12, y + 6, lit(HIDE, 0.72)) }
      before(p, q => mane(q, cx, y - 12, 17, 13, 10, 370))
      for (const [u, v] of [[-13, -10], [13, -10], [-8, -18], [8, -18], [-6, -5], [6, -5], [0, -13], [0, -1], [0, 9]] as Pt[]) before(p, q => thorn(q, cx + u, y + v, u * 0.35, -9, 2.7))
      return
    }
    for (let i = 0; i < 3; i++) { p.line(cx - 6, y + 9 + i * 3, cx - 1, y + 10 + i * 3, lit(HIDE, 0.7)); p.line(cx + 5, y + 9 + i * 3, cx + 1, y + 10 + i * 3, lit(HIDE, 0.6)) }
    for (const [u, v] of [[-15, -14], [15, -14], [-9, -21], [9, -21], [-3, -23], [3, -23]] as Pt[]) before(p, q => thorn(q, cx + u, y + v, u * 0.5, -10, 2.8))
    before(p, q => mane(q, cx, y - 9, 17, 14, 0, 360))
    low(1)
    const hy = y - 9
    before(p, q => { q.poly([[cx - 8, hy - 7], [cx - 3, hy - 10], [cx + 3, hy - 10], [cx + 8, hy - 7], [cx + 10, hy], [cx + 7, hy + 5], [cx - 7, hy + 5], [cx - 10, hy]], ball(hex('#e0bd78'), cx, hy - 2, 11, 9)); q.poly([[cx - 8, hy + 5], [cx + 8, hy + 5], [cx + 7, hy + 14 + d], [cx + 3, hy + 17 + d], [cx - 3, hy + 17 + d], [cx - 7, hy + 14 + d]], slab(hex('#b98a4c'), cx - 8, 16)) })
    p.poly([[cx - 7, hy + 4], [cx + 7, hy + 4], [cx + 6, hy + 12 + d], [cx - 6, hy + 12 + d]], hex('#4a1424')); p.ellipse(cx, hy + 11 + d, 4, 2, hex('#c8546a')); for (const e of [-1, 1]) { p.poly([[cx + e * 7, hy + 3], [cx + e * 3.5, hy + 3], [cx + e * 5.5, hy + 13]], TUSK); p.rect(cx + e * 2 - 1, hy + 4, 1, 2, WHITE); thorn(p, cx + e * 5, hy + 14 + d, e * 2, 4, 1.7) } thorn(p, cx, hy + 16 + d, 0, 4, 1.6)
    p.rect(cx - 2, hy + 1, 1, 2, INK); p.rect(cx + 1, hy + 1, 1, 2, INK); p.line(cx, hy - 9, cx, hy - 2, lit(hex('#e0bd78'), 1.3)); for (const e of [-1, 1]) { const u = e < 0 ? cx - 7 : cx + 3; p.rect(u, hy - 4, 4, 3, INK); p.rect(u + 1, hy - 3, 2, 2, hex('#ff9a30')); p.line(cx + e * 8 - (e > 0 ? 1 : 0), hy - 6, cx + e * 2, hy - 3, hex('#9a6a34')) }
  } },
} satisfies Record<string, Beast>
