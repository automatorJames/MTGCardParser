import { type Fill, hex, lit, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, GOLD, INK, legs, orb, sink, slab, WHITE } from './tools.ts'

type Pt = [number, number]

/** A straight piece as thick one way as another, which may taper. */
const bar = (p: Pixels, [x0, y0]: Pt, [x1, y1]: Pt, wide: number, f: Fill, end = wide) => {
  const n = Math.hypot(x1 - x0, y1 - y0) || 1, u = -(y1 - y0) / n / 2, v = (x1 - x0) / n / 2
  p.poly([[x0 + u * wide, y0 + v * wide], [x1 + u * end, y1 + v * end], [x1 - u * end, y1 - v * end], [x0 - u * wide, y0 - v * wide]], f)
}
/** A limb through several joints, round at each, from one thickness to another. */
const limb = (p: Pixels, at: Pt[], wide: number, f: Fill, end = wide) => at.forEach((a, i) => {
  const w = (k: number) => wide + ((end - wide) * k) / Math.max(1, at.length - 1)
  p.ellipse(a[0], a[1], w(i) / 2, w(i) / 2, f); if (i) bar(p, at[i - 1], a, w(i - 1), f, w(i))
})
/** Something in front of what is painted already, with a dark edge where the two meet. */
const before = (p: Pixels, draw: (q: Pixels) => void) => {
  const q = new Pixels(p.w, p.h), own = new Pixels(p.w, p.h)
  draw(q); own.data.set(q.data); q.outline()
  for (let y = 0; y < q.h; y++) for (let x = 0; x < q.w; x++) if (own.solid(x, y) || (q.solid(x, y) && p.solid(x, y))) { const k = (y * q.w + x) * 4; p.set(x, y, [q.data[k], q.data[k + 1], q.data[k + 2]]) }
}
/** A smooth way through some points, as so many more of them. */
const curve = (at: Pt[], n = 6): Pt[] => {
  const out: Pt[] = []
  for (let i = 0; i + 1 < at.length; i++) {
    const a = at[Math.max(0, i - 1)], b = at[i], c = at[i + 1], e = at[Math.min(at.length - 1, i + 2)]
    for (let k = 0; k < n; k++) { const t = k / n, f = (j: 0 | 1) => 0.5 * (2 * b[j] + (c[j] - a[j]) * t + (2 * a[j] - 5 * b[j] + 4 * c[j] - e[j]) * t * t + (3 * b[j] - a[j] - 3 * c[j] + e[j]) * t ** 3); out.push([f(0), f(1)]) }
  }
  return [...out, at[at.length - 1]]
}
/** A point that sticks out: where it stands, which way, how far and how thick at its foot. */
const spike = (p: Pixels, x: number, y: number, u: number, v: number, wide: number, f: Fill) => { const n = Math.hypot(u, v) || 1, a = (-v / n) * wide / 2, b = (u / n) * wide / 2; p.poly([[x + a, y + b], [x + u, y + v], [x - a, y - b]], f) }

const BONE = hex('#dcc39a')

// Tiamat's five heads, each by its color: hide, throat, eye and what it breathes.
interface Head { hide: RGB; throat: RGB; eye: RGB; maw: RGB }
const HEADS = {
  black: { hide: hex('#494350'), throat: hex('#7d6f6c'), eye: hex('#ffd23c'), maw: hex('#a8b030') },
  green: { hide: hex('#55803a'), throat: hex('#a9a468'), eye: hex('#d8ff4a'), maw: hex('#8fd83a') },
  red: { hide: hex('#b32a2c'), throat: hex('#d97a4a'), eye: hex('#ffc23c'), maw: hex('#ff8a2c') },
  blue: { hide: hex('#4566b8'), throat: hex('#9aa2c8'), eye: hex('#dca8ff'), maw: hex('#8a6cf0') },
  white: { hide: hex('#d6ccc6'), throat: hex('#f3ece4'), eye: hex('#58b8f0'), maw: hex('#86d4ff') },
} satisfies Record<string, Head>
type Hue = keyof typeof HEADS

/** A neck in rings, the throat to one side and spines down the other. */
const neck = (p: Pixels, at: Pt[], wide: number, end: number, hue: Hue, k: number) => before(p, q => {
  const { hide, throat } = HEADS[hue], c = curve(at, 6), r = (i: number) => (wide + ((end - wide) * i) / (c.length - 1)) / 2
  for (let i = 2; i < c.length - 1; i += 3) { const [x, y] = c[i], [u, v] = c[i + 1], n = Math.hypot(u - x, v - y) || 1, a = ((v - y) / n) * k, b = (-(u - x) / n) * k; spike(q, x - Math.abs(a) * k * r(i) * 0.7, y + b * r(i) * -0.7 * Math.sign(a || 1), -Math.abs(a) * k * (r(i) + 1), -b * Math.sign(a || 1) * (r(i) + 1) - 1, 3, lit(hide, 0.8)) }
  limb(q, c, wide, hide, end)
  c.forEach(([x, y], i) => { q.ellipse(x - k * r(i) * 0.45, y - r(i) * 0.2, r(i) * 0.4, r(i) * 0.5, lit(hide, 1.18)) })
  c.forEach(([x, y], i) => { const s = r(i); q.ellipse(x + k * s * 0.42, y + s * 0.3, s * 0.52, s * 0.6, i % 3 ? throat : lit(throat, 0.72)) })
})

/** One of the heads from its side, looking along k, its jaw so far open. */
const headSide = (p: Pixels, x: number, y: number, k: number, hue: Hue, open: number, face = true) => before(p, q => {
  const { hide, eye, maw, throat } = HEADS[hue], dark = lit(hide, 0.68), light = lit(hide, 1.25), P = (u: number, v: number): Pt => [x + k * u, y + v], dot = (u: number, v: number, w: number, h: number, f: RGB) => q.rect(k > 0 ? x + u : x - u - w, y + v, w, h, f)
  const horn = (at: Pt[], w: number, f: RGB) => limb(q, curve(at.map(([u, v]) => P(u, v)), 5), w, f, 0.9)
  if (hue === 'black') { horn([[-3, -3], [-8, -8], [-4, -13], [4, -12]], 3.2, BONE) }
  if (hue === 'green') for (const [u, v] of [[-8, -6], [-10, -1], [-8, 4], [-3, -9]]) spike(q, ...P(-2, 0), k * u, v, 6, v % 2 ? dark : lit(hide, 0.85))
  if (hue === 'blue') { for (const [u, v] of [[-11, -4], [-10, 1], [-8, -9], [-3, -11]]) spike(q, ...P(-1, 0), k * u, v, 5, v % 2 ? dark : hide); spike(q, ...P(8, 0), k * 2, -7, 3, BONE) }
  if (hue === 'white') { spike(q, ...P(-1, -2), -k * 11, -4, 6, lit(hide, 0.8)); spike(q, ...P(0, 2), -k * 9, 2, 5, lit(hide, 0.7)) }
  if (hue === 'red') { for (const [u, v] of [[-10, 2], [-9, 7], [-4, 9]]) spike(q, ...P(-2, 1), k * u, v, 5, dark); horn([[-2, -3], [-7, -6], [-9, -12], [-5, -16]], 4, BONE) }
  // The jaw, the fire in the throat, and the skull over them.
  q.poly([P(-4, 2), P(1, 3), P(9, 4 + open), P(8, 6 + open), P(1, 7 + open * 0.6), P(-4, 5)], dark)
  if (face) q.poly([P(-1, 2), P(10, 2), P(9, 4 + open), P(1, 4 + open * 0.5)], maw)
  q.poly([P(-6, 3), P(-6, -2), P(-2, -5), P(3, -4), P(6, -2), P(11, -1), P(12, 1), P(11, 3), P(2, 3), P(-2, 6)], ball(hide, x + k, y, 9, 6))
  q.poly([P(-2, -5), P(3, -4), P(6, -2), P(3, -2), P(-2, -3)], light)
  if (face) { for (const u of [3, 6, 9]) dot(u, 3, 1, 2, WHITE); dot(7, 3 + open, 1, 1, WHITE); dot(1, -2, 3, 2, eye); dot(3, -2, 1, 2, INK); dot(1, -3, 4, 1, dark); dot(10, 0, 1, 1, dark) } else dot(-4, 0, 3, 2, throat)
})

/** A wing of skin: its root, its wrist, and the ends of the fingers from the top down. */
const wing = (p: Pixels, root: Pt, wrist: Pt, tips: Pt[], skin: RGB, rib: RGB) => before(p, q => {
  const rim: Pt[] = [root, wrist]
  tips.forEach((t, i) => { rim.push(t); const n = tips[i + 1] ?? root; rim.push([((t[0] + n[0]) / 2) * 0.82 + wrist[0] * 0.18, ((t[1] + n[1]) / 2) * 0.82 + wrist[1] * 0.18]) })
  q.poly(rim, (x, y) => { const a = Math.atan2(y - wrist[1], Math.abs(x - wrist[0])); return Math.floor(a * 9 + 90) % 3 === 0 ? lit(skin, 0.76) : Math.hypot(x - wrist[0], y - wrist[1]) > 38 ? lit(skin, 1.12) : skin })
  for (const t of tips) q.line(wrist[0], wrist[1], t[0], t[1], rib)
  limb(q, [root, wrist], 3.6, rib, 2.4); spike(q, wrist[0], wrist[1], 0, -4, 3, BONE)
})

export const FORGOTTENREALMS = {
  /** Five dragons on one body: black, green, red, blue and white, each neck of its own color over a red-brown bulk with great dark wings; the red one in the middle hangs low with a furnace for a mouth, and the white one breathes frost. */
  tiamat: { w: 104, h: 84, body: 44, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', foot = 82, s = legs(step), d = sink(step), sw = [0, 1, 0, -1][step % 4], up = [0, -2, 1, 4][step % 4]
    const bulk = hex('#8f3f33'), deep = lit(bulk, 0.7), belly = hex('#cf8350'), skin = hex('#74302f'), rib = hex('#4b2430'), claw = BONE
    const leg = (q: Pixels, hip: Pt, x: number, y: number, k: number, f: RGB) => { limb(q, [hip, [x - k * 2, (hip[1] + y) / 2 + 1], [x, y - 3]], 10, ball(f, hip[0], hip[1] + 4, 8, 12), 7); q.ellipse(x + k * 1.5, y - 2, 6, 3, f); for (const u of [-4, 0, 4]) q.poly([[x + k * 1.5 + u - 1, y - 2], [x + k * 1.5 + u + 1.5, y - 2], [x + k * 2.5 + u, y + 1]], claw) }
    const tail = (at: Pt[]) => before(p, q => { const c = curve(at, 8); limb(q, c, 9, bulk, 2); c.forEach(([x, y], i) => { if (i % 2) q.rect(x - 1, y, 2, 1, belly) }); const [x, y] = c[c.length - 1]; spike(q, x, y, -3, -4, 5, deep); spike(q, x, y, 4, -3, 4, deep) })
    if (side) {
      wing(p, [48, 47], [39, 8 + up], [[20, 10 + up], [20, 26 + up], [30, 46]], lit(skin, 0.72), lit(rib, 0.8))
      tail([[28, 62 + d], [14, 68], [5, 58 + sw], [8, 46 + sw], [16, 47 + sw]])
      before(p, q => { leg(q, [34, 60 + d], 30 - s * 4, foot - (s < 0 ? 2 : 0), 1, deep); leg(q, [56, 58 + d], 58 + s * 4, foot - (s > 0 ? 2 : 0), 1, deep) })
      neck(p, [[58, 56 + d], [70, 58 + d], [78, 56], [84, 57 + sw]], 11, 7, 'white', 1)
      neck(p, [[56, 48 + d], [68, 38 + d], [72, 24], [78, 17 - sw]], 11, 7, 'blue', 1)
      before(p, q => { orb(q, 44, 56 + d, 19, 13, bulk); q.ellipse(50, 63 + d, 12, 5, belly); for (let i = 0; i < 6; i++) q.rect(41 + i * 4, 59 + d, 1, 9, lit(belly, 0.72)); q.ellipse(44, 57 + d, 16, 7, ball(bulk, 44, 54, 19, 13)) })
      headSide(p, 88, 57 + sw + d, 1, 'white', 4); headSide(p, 81, 16 - sw + d, 1, 'blue', 1)
      neck(p, [[56, 50 + d], [68, 46 + d], [72, 36 + d], [80, 34 + d]], 13, 9, 'red', 1); headSide(p, 86, 36 + d + sw, 1, 'red', 3)
      neck(p, [[52, 47 + d], [60, 36 + d], [54, 24], [58, 16 + sw]], 11, 7, 'green', 1); headSide(p, 60, 15 + sw + d, 1, 'green', 1)
      neck(p, [[54, 54 + d], [63, 55 + d], [64, 46 + d], [67, 42]], 11, 7, 'black', 1); headSide(p, 69, 46 - sw + d, 1, 'black', 2)
      before(p, q => leg(q, [34, 60 + d], 31 + s * 4, foot - (s > 0 ? 2 : 0), 1, bulk)); before(p, q => leg(q, [54, 60 + d], 56 - s * 4, foot - (s < 0 ? 2 : 0), 1, bulk))
      wing(p, [44, 48 + d], [24, 8 + up], [[3, 14 + up], [4, 32 + up], [12, 48 + up * 0.6], [28, 54]], skin, rib)
      return
    }
    const e = back ? -1 : 1, cx = 52, X = (u: number) => cx + e * u, P = (u: number, v: number): Pt => [X(u), v]
    const wings = () => { for (const k of [-1, 1]) wing(p, [cx + k * 9, 48 + d], [cx + k * 27, 8 + up], [[cx + k * 48, 15 + up], [cx + k * 49, 34 + up], [cx + k * 42, 52 + up * 0.7], [cx + k * 24, 62]], k < 0 ? skin : lit(skin, 0.84), rib) }
    const heads = () => {
      neck(p, [P(-5, 52 + d), P(-16, 38 + d), P(-15, 26), P(-18, 18 + sw)], 11, 7, 'green', -e); headSide(p, X(-20), 17 + sw + d, -e, 'green', 1, !back)
      neck(p, [P(5, 52 + d), P(17, 38 + d), P(15, 26), P(18, 17 - sw)], 11, 7, 'blue', e); headSide(p, X(21), 16 - sw + d, e, 'blue', 1, !back)
      neck(p, [P(-8, 56 + d), P(-19, 55 + d), P(-22, 46 + d), P(-28, 43 - sw)], 11, 7, 'black', -e); headSide(p, X(-31), 44 - sw + d, -e, 'black', 2, !back)
      neck(p, [P(8, 57 + d), P(19, 57 + d), P(23, 50 + d), P(28, 49 + sw)], 11, 7, 'white', e); headSide(p, X(31), 50 + sw + d, e, 'white', 4, !back)
    }
    const bodyAt = () => {
      for (const k of [-1, 1]) before(p, q => leg(q, [cx + k * 9, 62 + d], cx + k * 13, foot - (s * k > 0 ? 3 : 0), k * 0.6, k < 0 ? bulk : lit(bulk, 0.82)))
      before(p, q => { orb(q, cx, 60 + d, 15, 13, bulk); if (!back) { q.ellipse(cx, 63 + d, 9, 10, belly); for (let i = 0; i < 5; i++) q.rect(cx - 8, 56 + i * 4 + d, 16, 1, (x, y) => (q.solid(x, y) ? lit(belly, 0.7) : null)) } })
    }
    if (back) {
      // From behind: the heads first, as they are farthest off, then the red neck, the body and its tail, and the wings.
      const hx = cx, hy = 22 + d
      before(p, q => { for (const k of [-1, 1]) { limb(q, curve([[hx + k * 5, hy - 3], [hx + k * 11, hy - 5], [hx + k * 13, hy - 12]], 5), 4.4, BONE, 1); for (const [u, v] of [[9, 2], [8, 7]]) spike(q, hx + k * 3, hy + 1, k * u, v, 5, lit(HEADS.red.hide, 0.66)) } orb(q, hx, hy, 7, 7, HEADS.red.hide) })
      heads(); before(p, q => { const c = curve([[cx, hy + 3], [cx + sw, 36], [cx, 54]], 7); limb(q, c, 10, HEADS.red.hide, 15); c.forEach(([x, y], i) => { if (i % 3 === 1) spike(q, x, y + 2, 0, -6, 5, lit(HEADS.red.hide, 0.62)) }) })
      bodyAt(); for (let i = 0; i < 3; i++) spike(p, cx, 56 + i * 6 + d, 0, -6, 5, deep)
      wings(); tail([[cx, 66 + d], [cx + 2 * sw, 73], [cx - 9, 77], [cx - 18, 72 + sw], [cx - 17, 66 + sw]]); return
    }
    tail([[cx - 8, 68], [cx - 24, 73], [cx - 35, 68 + sw], [cx - 34, 60 + sw], [cx - 27, 61 + sw]]); wings(); bodyAt(); heads()
    // The red one: up over the chest in an arch, and down to look at you.
    const { hide, throat, eye } = HEADS.red, hx = cx, hy = 44 + d + sw
    neck(p, [[cx + 6, 58 + d], [cx + 10, 42 + d], [cx + 7, 29 + d], [cx - 2, 25 + d], [cx - 5, 34 + d], [cx - 1, 42 + d]], 15, 12, 'red', -1)
    before(p, q => {
      for (const k of [-1, 1]) { for (const [u, v] of [[13, -2], [14, 4], [11, 10], [7, 14]]) spike(q, hx + k * 3, hy + 1, k * u, v, 6, v % 4 ? lit(hide, 0.62) : lit(hide, 0.8)); limb(q, curve([[hx + k * 5, hy - 5], [hx + k * 12, hy - 6], [hx + k * 15, hy - 13]], 5), 4.4, BONE, 1) }
      q.poly([[hx - 8, hy - 5], [hx - 4, hy - 8], [hx + 4, hy - 8], [hx + 8, hy - 5], [hx + 8, hy + 3], [hx + 6, hy + 12], [hx, hy + 15], [hx - 6, hy + 12], [hx - 8, hy + 3]], ball(hide, hx, hy + 2, 9, 11))
      q.poly([[hx - 2, hy - 7], [hx + 2, hy - 7], [hx + 3, hy + 2], [hx - 3, hy + 2]], throat); q.rect(hx - 3, hy + 2, 2, 1, INK); q.rect(hx + 1, hy + 2, 2, 1, INK)
      for (const k of [-1, 1]) { const x = k < 0 ? hx - 7 : hx + 4; q.rect(x, hy - 2, 3, 2, eye); q.rect(k < 0 ? x + 2 : x, hy - 2, 1, 2, INK); q.line(hx + k * 7, hy - 5, hx + k * 2, hy - 3, lit(hide, 0.5), 1) }
    })
  }, spark(p, view, step) {
    const d = sink(step), sw = [0, 1, 0, -1][step % 4], hot = [hex('#ff7a22'), hex('#ffb63a'), hex('#fff0a0')]
    if (view === 'back') return
    // A heart of fire in the red one's mouth.
    if (view === 'front') { const x = 52, y = 44 + d + sw; [5.5, 4, 2].forEach((r, i) => p.poly([[x - r, y + 5 + i], [x - r * 0.5, y + 3.5 + i], [x, y + 5 + i], [x + r * 0.5, y + 3.5 + i], [x + r, y + 5 + i], [x + r * 0.7, y + 8], [x, y + 13 - i]], hot[i])); for (const u of [-3, 2]) { p.rect(x + u, y + 4, 1, 2, WHITE); p.rect(x + u, y + 9, 1, 1, WHITE) } }
    const [x, y] = view === 'side' ? [96, 62 + sw + d] : [91, 55 + sw + d], ice = [hex('#8fd4ff'), hex('#d8f4ff'), WHITE]
    for (let i = 0; i < 44; i++) { const t = ((i * 0.37 + step * 0.25) % 1), u = (i % 5) - 2; p.rect(x + t * (view === 'side' ? 6 : 10) - 2, y - 1 + u * (0.6 + t * 1.8) + t * 4, t > 0.5 ? 2 : 1, 1, ice[i % 3]) }
  } },

  /** The dark elf with white hair and violet eyes, in a green cloak and brown leather, a curved blade in each hand; at his side pads Guenhwyvar, the black panther, twice his length and roaring. */
  drizztDoUrden: { w: 96, h: 62, body: 39, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', foot = 60, s = legs(step), d = sink(step), sw = [0, 1, 0, -1][step % 4], e = back ? -1 : 1
    const skin = hex('#6d6284'), hair = hex('#f2f0f6'), grey = hex('#bcb8cc'), cloak = hex('#1f7a5c'), fold = hex('#14523f'), hide = hex('#8c4a38'), dark = hex('#56302c'), cloth = hex('#4a5166'), boot = hex('#6b4636'), fur = hex('#c9bfae'), mail = hex('#8f95a8'), eye = hex('#d79bff')
    const coat = hex('#3c3648'), gloss = hex('#625a78'), night = hex('#262130'), maw = hex('#c23c4c'), claw = hex('#e8d07a')
    // A scimitar: from the hand along a bend, bright on its outer edge.
    const scimitar = (q: Pixels, [x, y]: Pt, [u, v]: Pt, bend: number) => {
      const n = Math.hypot(u, v), a = -v / n, b = u / n, c = Array.from({ length: 17 }, (_, i): Pt => { const t = i / 16, h = Math.sin(t * Math.PI * 0.9) * bend; return [x + u * t + a * h, y + v * t + b * h] })
      limb(q, c, 3.2, hex('#dfe6f0'), 1.2); c.forEach(([i, j], k) => { if (k > 1 && k < c.length - 2) q.set(i - a * Math.sign(bend) * 0.9, j - b * Math.sign(bend) * 0.9, hex('#97a0b8')) })
      bar(q, [x - a * 3 + u / n, y - b * 3 + v / n], [x + a * 3 + u / n, y + b * 3 + v / n], 1.8, GOLD); bar(q, [x, y], [x - (u / n) * 4, y - (v / n) * 4], 2, dark)
    }
    const paw = (q: Pixels, at: Pt[], f: Fill) => { limb(q, at, 7, f, 4.6); const [x, y] = at[at.length - 1]; q.ellipse(x + (side ? 1.5 : 0), y, 3.8, 2.6, f); for (const u of side ? [2, 4] : [-2, 0, 2]) q.rect(x + u, y + 1, 1, 1, claw) }
    if (side) {
      // The cat in full stride behind him.
      const y = 36 + d, g = [0, 1, 0, -1][step % 4]
      before(p, q => limb(q, curve([[22, y], [12, y - 1], [6, y - 9 + sw], [9, y - 17 + sw], [5, y - 21]], 6), 4, coat, 3))
      before(p, q => { paw(q, [[27, y + 2], [30 - g * 4, y + 10], [25 - g * 6, foot - 2 - (g < 0 ? 2 : 0)]], night); paw(q, [[66, y + 2], [68 + g * 4, y + 10], [70 + g * 6, foot - 2 - (g > 0 ? 2 : 0)]], night) })
      before(p, q => { q.ellipse(48, y, 26, 8.6, ball(coat, 48, y, 26, 9)); q.ellipse(26, y, 9, 9, ball(coat, 27, y, 11, 10)); q.ellipse(66, y - 2, 10, 9.6, ball(coat, 66, y, 11, 11)); q.line(30, y - 7, 60, y - 8, gloss); q.line(58, y + 3, 64, y + 4, gloss) })
      before(p, q => { paw(q, [[25, y + 3], [29 + g * 4, y + 12], [22 + g * 6, foot - 2 - (g > 0 ? 2 : 0)]], coat); paw(q, [[67, y + 3], [69 - g * 5, y + 11], [68 - g * 7, foot - 2 - (g < 0 ? 2 : 0)]], coat) })
      const hx = 79, hy = 27 + d
      before(p, q => {
        limb(q, [[69, y - 4], [hx - 2, hy]], 14, coat, 12); q.poly([[hx - 7, hy - 4], [hx - 8, hy - 10], [hx - 2, hy - 7]], coat); q.poly([[hx - 3, hy - 5], [hx - 3, hy - 11], [hx + 2, hy - 6]], night)
        q.poly([[hx - 2, hy + 2], [hx + 11, hy], [hx + 9, hy + 8 + d], [hx, hy + 8]], maw); q.ellipse(hx + 4, hy + 6 + d, 3, 1.4, hex('#e98a92'))
        q.poly([[hx - 6, hy + 3], [hx, hy + 6], [hx + 9, hy + 8 + d], [hx + 8, hy + 11 + d], [hx - 2, hy + 10]], coat)
        q.poly([[hx - 7, hy + 3], [hx - 6, hy - 5], [hx, hy - 7], [hx + 5, hy - 5], [hx + 13, hy - 3], [hx + 13, hy + 1], [hx + 4, hy + 2], [hx, hy + 4]], ball(coat, hx + 1, hy, 9, 8))
        q.rect(hx + 11, hy - 3, 2, 2, hex('#8a6678')); q.rect(hx + 10, hy + 1, 1, 4, WHITE); q.rect(hx + 7, hy + 1, 1, 2, WHITE); q.rect(hx + 8, hy + 6 + d, 1, 2, WHITE); q.rect(hx + 3, hy - 3, 3, 2, hex('#ffd84a')); q.rect(hx + 5, hy - 3, 1, 2, INK)
      })
    }
    const cx = side ? 45 : 48 - e * 13, X = (u: number) => cx + e * u
    const cape = (q: Pixels) => {
      if (side) q.poly([[cx + 3, 26 + d], [cx - 5, 25 + d], [cx - 15, 29 + sw + d], [cx - 24, 24 + sw * 2], [cx - 22, 35 + sw], [cx - 26, 41 - sw], [cx - 14, 44 + sw], [cx - 6, 48 + d], [cx + 1, 40]], (x, y) => ((x + y * 2 + 80) % 9 < 3 ? fold : cloak))
      else q.poly([[cx - 8, 26 + d], [cx + 8, 26 + d], [X(-1) + 11, 40], [X(0) + 11 + sw, 52], [X(0) + 5, 50 - sw], [cx, 54 + sw], [cx - 6, 51 + sw], [cx - 12 + sw, 53], [cx - 11, 40]], (x, y) => ((x * 2 + Math.floor(y / 5) + 80) % 9 < 3 ? fold : cloak))
    }
    const leather = (q: Pixels, w: number) => {
      q.poly([[cx - w, 27 + d], [cx + w, 27 + d], [cx + w - 1, 38 + d], [cx + w + 1, 46 + d], [cx - w - 1, 46 + d], [cx - w + 1, 38 + d]], slab(hide, cx - w, w * 2)); q.rect(cx - w, 38 + d, w * 2, 2, dark)
      for (let i = 0; i < 3; i++) q.rect(cx - w + 1, 29 + i * 3 + d, w * 2 - 2, 1, lit(hide, 0.7)); q.line(cx - w, 45 + d, cx + w, 45 + d, dark)
    }
    const legs2 = (q: Pixels, x0: number, x1: number, lift: number, f: number) => { limb(q, [[x0, 44 + d], [x1, 54 - lift]], 5.4, lit(cloth, f), 4.4); q.rect(x1 - 2.5, 53 - lift, 5, 4, lit(boot, f)); q.rect(x1 - 2.5 - (side ? 0 : 0.5), foot - 3 - lift, side ? 7 : 6, 3, lit(boot, f)) }
    const sleeve = (q: Pixels, at: Pt[]) => { limb(q, at, 4.6, mail, 3.8); const [x, y] = at[at.length - 1], [u, v] = at[at.length - 2]; bar(q, [(x + u) / 2, (y + v) / 2], [x, y], 4.4, dark); q.ellipse(x, y, 2.2, 2.2, skin) }
    if (side) {
      const hx = cx + 2, hy = 17 + d
      before(p, q => { const h: Pt = [cx + 13, 38 + d + s]; scimitar(q, h, [19, 0], 5); sleeve(q, [[cx + 2, 30 + d], [cx + 6, 36 + d], h]) })
      before(p, cape); before(p, q => legs2(q, cx - 1, cx - 1 - s * 6, s > 0 ? 2 : 0, 0.76)); before(p, q => legs2(q, cx + 1, cx + 1 + s * 6, s < 0 ? 2 : 0, 1)); before(p, q => leather(q, 5))
      before(p, q => { limb(q, [[cx - 4, 27 + d], [cx + 4, 28 + d]], 5, fur) })
      before(p, q => { const h: Pt = [cx - 9, 27 + d - s]; scimitar(q, h, [-19, -14], 5); sleeve(q, [[cx - 1, 30 + d], [cx - 3, 36 + d], h]) })
      before(p, q => {
        for (let i = 0; i < 6; i++) limb(q, curve([[hx - 1, hy - 5 + i * 1.5], [hx - 8, hy - 5 + i * 2.6], [hx - 13 + i, hy - 6 + i * 3.6 + Math.sin(i * 2 + step * 1.57)]], 5), 3.4, i % 2 ? grey : hair, 1.2)
        orb(q, hx + 1, hy + 1, 6, 7, skin); q.rect(hx + 7, hy + 1, 2, 2, skin); q.poly([[hx - 7, hy + 3], [hx - 6, hy - 6], [hx, hy - 9], [hx + 6, hy - 7], [hx + 7, hy - 3], [hx + 2, hy - 4], [hx, hy + 1], [hx - 2, hy + 8]], (x, y) => ((x + y) % 4 === 0 ? grey : hair))
        q.poly([[hx - 1, hy + 3], [hx - 8, hy - 2], [hx + 1, hy]], lit(skin, 1.12)); q.rect(hx + 4, hy, 2, 2, eye); q.rect(hx + 3, hy - 2, 4, 1, hair); q.rect(hx + 5, hy + 5, 2, 1, lit(skin, 0.6))
      })
      return
    }
    // The cat beside him, from before or behind.
    const gx = X(28), gy = 40 + d
    const cat = () => {
      if (!back) before(p, q => limb(q, curve([[X(33), gy], [X(40), gy - 6], [X(37), gy - 16 + sw], [X(41), gy - 22 + sw]], 6), 3.8, coat, 3))
      before(p, q => { for (const k of [-1, 1]) { const u = k * s > 0 ? 2 : 0; paw(q, [[gx + k * 6, gy + 4], [gx + k * 7, gy + 11], [gx + k * 6, foot - 2 - u]], k < 0 ? coat : night) } })
      before(p, q => { q.ellipse(gx, gy + 1, 10.5, 10, ball(coat, gx, gy, 11, 10)) })
      if (back) {
        before(p, q => { q.ellipse(gx, gy - 7, 7, 6, ball(coat, gx, gy - 7, 7, 6)); for (const k of [-1, 1]) q.poly([[gx + k * 6, gy - 9], [gx + k * 6, gy - 16], [gx + k, gy - 12]], coat) }); before(p, q => q.ellipse(gx, gy + 2, 10, 9, ball(coat, gx, gy, 11, 10)))
        before(p, q => limb(q, curve([[gx, gy + 2], [gx - 3, gy + 8], [gx - 10, gy + 6 + sw], [gx - 12, gy - 4 + sw], [gx - 9, gy - 9 + sw]], 6), 4, lit(coat, 1.12), 3)); return
      }
      const hy = gy - 9
      before(p, q => {
        for (const k of [-1, 1]) { q.poly([[gx + k * 9, hy - 2], [gx + k * 9, hy - 10], [gx + k * 2, hy - 6]], coat); q.poly([[gx + k * 8, hy - 4], [gx + k * 8, hy - 8], [gx + k * 4, hy - 5]], hex('#8a6678')) }
        q.ellipse(gx, hy + 1, 9.4, 8, ball(coat, gx, hy, 9, 8)); q.ellipse(gx, hy + 9 + d, 6, 5, coat); q.ellipse(gx, hy + 7.5 + d * 0.5, 5.4, 4.6, maw); q.ellipse(gx, hy + 10 + d, 3, 1.8, hex('#e98a92'))
        q.ellipse(gx - 3, hy + 3, 3.4, 2.4, gloss); q.ellipse(gx + 3, hy + 3, 3.4, 2.4, gloss); q.rect(gx - 1.5, hy + 1, 3, 2, hex('#a06a7c')); for (const u of [-4, 3]) { q.rect(gx + u, hy + 5, 1, 3, WHITE); q.rect(gx + u * 0.75, hy + 10 + d, 1, 1, WHITE) }
        for (const k of [-1, 1]) { const x = k < 0 ? gx - 6 : gx + 3; q.rect(x, hy - 2, 3, 2, hex('#ffd84a')); q.rect(x + 1, hy - 2, 1, 2, INK); q.line(gx + k * 7, hy - 4, gx + k * 3, hy - 3, night) }
      })
    }
    cat()
    const hx = cx, hy = 17 + d
    const high = (q: Pixels) => { const h: Pt = [X(-17), 29 + d - s]; scimitar(q, h, [e * 1, -23], -e * 5); sleeve(q, [[X(-7), 30 + d], [X(-13), 35 + d], h]) }
    const low = (q: Pixels) => { const h: Pt = [X(10), 40 + d + s]; scimitar(q, h, [-e * 21, -2], -e * 5); sleeve(q, [[X(7), 30 + d], [X(12), 36 + d], h]) }
    if (back) { before(p, high); before(p, low) } else before(p, cape)
    for (const k of [-1, 1]) before(p, q => legs2(q, cx + k * 3, cx + k * 4, s * k > 0 ? 2 : 0, k < 0 ? 1 : 0.82))
    before(p, q => leather(q, 7)); if (back) before(p, cape); else { p.line(cx - 6, 29 + d, cx + 5, 37 + d, dark, 2); p.rect(cx - 1, 38 + d, 3, 2, GOLD) }
    before(p, q => { limb(q, [[cx - 7, 28 + d], [cx, 29 + d], [cx + 7, 28 + d]], 5, (x, y) => ((x + y * 2) % 5 === 0 ? lit(fur, 0.76) : fur)); if (!back) q.ellipse(cx, 30 + d, 1.6, 1.6, hex('#35c98f')) })
    if (!back) { before(p, high); before(p, low) }
    before(p, q => {
      const lock = (x0: number, y0: number, x1: number, y1: number, i: number) => limb(q, curve([[x0, y0], [(x0 + x1) / 2 + Math.sign(x1 - cx), (y0 + y1) / 2 - 1], [x1, y1 + Math.sin(i * 2 + step * 1.57)]], 5), 3.6, i % 2 ? grey : hair, 1.4)
      if (back) { orb(q, hx, hy, 8, 8, hair); for (let i = 0; i < 9; i++) lock(hx + (i - 4) * 1.5, hy - 1, hx + (i - 4) * 2.2, hy + 15 - Math.abs(i - 4) * 1.3, i); return }
      for (const k of [-1, 1]) for (let i = 0; i < 4; i++) lock(hx + k * 5, hy - 4 + i, hx + k * (13 - i * 1.5), hy - 1 + i * 4, i)
      for (const k of [-1, 1]) q.poly([[hx + k * 5, hy], [hx + k * 12, hy - 4], [hx + k * 6, hy + 4]], lit(skin, 1.15))
      q.ellipse(hx, hy + 1, 6.6, 7.6, ball(skin, hx, hy, 8, 9)); q.poly([[hx - 8, hy + 3], [hx - 8, hy - 5], [hx - 3, hy - 10], [hx + 4, hy - 9], [hx + 8, hy - 4], [hx + 8, hy + 3], [hx + 6, hy - 2], [hx + 2, hy - 5], [hx - 1, hy - 3], [hx - 3, hy - 5], [hx - 6, hy - 1]], (x, y) => (y > hy - 7 && (x + Math.floor((y + 40) / 3) * (x < hx ? 1 : 3)) % 4 === 0 ? grey : hair))
      for (const k of [-1, 1]) { const x = k < 0 ? hx - 5 : hx + 2; q.rect(x, hy, 3, 2, eye); q.rect(k < 0 ? x + 2 : x, hy, 1, 2, hex('#5a1f8a')); q.line(hx + k * 5 - 0.5, hy - 2, hx + k * 2 - 0.5, hy - 1, hair) } q.rect(hx - 1, hy + 5, 3, 1, lit(skin, 0.58))
    })
  } },

  /** A great floating ball of a head, slate blue over flesh brown: one red eye, a grin from side to side, and ten eyestalks in gold rings; with him goes, and woe to whoever spills it, the bowl with his goldfish. */
  xanatharGuildKingpin: { w: 92, h: 80, body: 42, flies: true, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', d = sink(step), w = [0, 1, 0, -1][step % 4], e = back ? -1 : 1, cx = 46 - e * 4, cy = 50 + d, X = (u: number) => cx + e * u
    const slate = hex('#66829a'), deep = hex('#41566f'), flesh = hex('#8a5f56'), dusk = hex('#5f3f45'), lip = hex('#c4473c'), gum = hex('#7a1f2a'), tooth = hex('#f2e3b8'), amber = hex('#e8862e'), R = 25
    const hideAt: Fill = (x, y) => {
      const u = (x - cx) / R, v = (y - cy) / R, t = Math.hypot(u + 0.4, v + 0.5), low = v > 0.1 + Math.sin(x * 0.45) * 0.06, spot = (x * 7 + y * 13) % 29 === 0 || (x * 5 + y * 11) % 37 === 0
      const c = low ? (t > 1.12 ? dusk : flesh) : t < 0.42 ? lit(slate, 1.25) : t > 1.0 ? deep : slate
      return spot ? lit(c, 0.78) : c
    }
    // A stalk: out, a bend, a gold ring, and an eye that looks where it likes.
    const stalk = (from: Pt, mid: Pt, to: Pt, i: number, far = false) => before(p, q => {
      const t: Pt = [to[0] + Math.sin(i * 1.9 + step * 1.57) * 1.4, to[1] + Math.cos(i * 2.3 + step * 1.57) * 1.4], c = curve([from, mid, t], 7), f = far ? deep : slate
      limb(q, c, 6, f, 4); if (!far) c.forEach(([x, y], k) => { if (k < c.length - 3) q.rect(x - 1, y - 2, 2, 1, lit(slate, 1.3)) })
      const a = c[c.length - 4], n = Math.hypot(t[0] - a[0], t[1] - a[1]) || 1, u = (t[0] - a[0]) / n, v = (t[1] - a[1]) / n
      bar(q, [t[0] - u * 4, t[1] - v * 4], [t[0] - u * 2, t[1] - v * 2], 6, GOLD); q.ellipse(t[0], t[1], 3.4, 3.4, back ? f : hex('#e7d8b4')); if (!back) { const g = side ? 1 : Math.sign(t[0] - cx) * 0.8; q.ellipse(t[0] + g, t[1] + 0.5, 1.9, 1.9, amber); q.rect(Math.floor(t[0] + g), Math.floor(t[1] - 0.5), 1, 2, INK) }
    })
    const S: [Pt, Pt, Pt][] = [[[-20, -10], [-31, -8], [-34, -19]], [[-17, -17], [-27, -19], [-29, -31]], [[-9, -22], [-16, -31], [-13, -41]], [[1, -24], [-4, -36], [4, -43]], [[9, -22], [15, -31], [21, -41]], [[17, -17], [27, -20], [32, -31]], [[20, -10], [31, -8], [37, -16]], [[-23, 0], [-32, 5], [-35, -3]], [[-6, -23], [-6, -29], [-4, -34]], [[13, -20], [20, -24], [21, -31]]]
    const at = ([u, v]: Pt): Pt => [X(u), cy + v]
    S.forEach(([a, b, c], i) => { if (i % 2 || i > 7) stalk(at(a), at(b), at(c), i, true) })
    before(p, q => q.ellipse(cx, cy, R, R, hideAt))
    S.forEach(([a, b, c], i) => { if (i % 2 === 0 && i < 8) stalk(at(a), at(b), at(c), i) })
    for (const k of [-1, 1]) if (!side || k < 0) before(p, q => spike(q, cx + k * 20, cy - 12, k * 5, -5, 5, amber))
    if (back) {
      for (const [u, v, r] of [[-9, -6, 3], [7, -11, 2.4], [10, 5, 3], [-5, 9, 2.6], [1, -1, 2]]) { p.ellipse(cx + u, cy + v, r, r, deep); p.ellipse(cx + u - 0.6, cy + v - 0.8, r * 0.6, r * 0.5, lit(slate, 1.15)) }
    } else if (side) {
      const open = d * 2
      before(p, q => { q.poly([[cx + 2, cy + 2], [cx + 14, cy + 6], [cx + 26, cy + 3], [cx + 25, cy + 12 + open], [cx + 18, cy + 18 + open], [cx + 7, cy + 13], [cx, cy + 5]], lip) }); p.poly([[cx + 4, cy + 5], [cx + 14, cy + 8], [cx + 25, cy + 6], [cx + 24, cy + 11 + open], [cx + 17, cy + 15 + open], [cx + 8, cy + 11]], gum)
      for (let i = 0; i < 6; i++) { const u = 6 + i * 3.4, y = cy + 5 + Math.sin((i / 5) * 3.1) * 2; p.poly([[cx + u, y], [cx + u + 3, y], [cx + u + 1.5, y + 5]], tooth); if (i) p.poly([[cx + u - 2, cy + 15 + open - Math.abs(i - 4)], [cx + u + 1, cy + 15 + open - Math.abs(i - 4)], [cx + u - 0.5, cy + 10 + open]], tooth) }
      before(p, q => { q.ellipse(cx + 18, cy - 7, 9, 7.4, lip); q.ellipse(cx + 20, cy - 7, 7, 5.6, hex('#e87848')); q.ellipse(cx + 22.5, cy - 7, 4, 4.6, hex('#a82a20')); q.rect(cx + 23, cy - 10, 2, 7, INK); q.rect(cx + 21, cy - 10, 2, 2, hex('#ffe9c8')) })
      before(p, q => limb(q, [[cx + 6, cy - 13], [cx + 15, cy - 15], [cx + 25, cy - 11]], 5, slate, 4))
    } else {
      const blink = step === 2 ? 1 : 0, open = d * 2
      before(p, q => q.poly([[cx - 23, cy + 1], [cx - 14, cy + 6], [cx, cy + 8], [cx + 14, cy + 6], [cx + 23, cy + 1], [cx + 20, cy + 12 + open], [cx + 10, cy + 19 + open], [cx - 10, cy + 19 + open], [cx - 20, cy + 12 + open]], lip))
      p.poly([[cx - 20, cy + 5], [cx - 12, cy + 8], [cx, cy + 10], [cx + 12, cy + 8], [cx + 20, cy + 5], [cx + 17, cy + 11 + open], [cx + 9, cy + 16 + open], [cx - 9, cy + 16 + open], [cx - 17, cy + 11 + open]], gum)
      for (let i = -4; i <= 4; i++) { const y = cy + 9 - Math.abs(i) * 0.9, y1 = cy + 17 + open - Math.abs(i) * 1.3, x = cx + i * 4; p.poly([[x - 2, y], [x + 2, y], [x, y + 5]], tooth); if (Math.abs(i) < 4) p.poly([[x, y1], [x + 4, y1], [x + 2, y1 - 4]], lit(tooth, 0.86)) }
      before(p, q => { q.ellipse(cx, cy - 6, 14, 8.4, lip); q.ellipse(cx, cy - 5.5, 12, 6.8, hex('#e87848')) }); p.ellipse(cx + w, cy - 5.5, 6, 6, hex('#a82a20')); p.ellipse(cx + w, cy - 5.5, 4, 4.6, hex('#d8402a')); p.rect(cx + w - 1, cy - 10, 2, 9, INK); p.rect(cx + w - 4, cy - 9, 2, 2, hex('#ffe9c8'))
      for (const [u, v] of [[-10, -6], [-9, -4], [8, -6], [9, -4]]) p.rect(cx + u, cy + v, 2, 1, lip)
      before(p, q => limb(q, [[cx - 14, cy - 9 + blink], [cx, cy - 13 + blink * 2], [cx + 14, cy - 9 + blink]], 5.4, (_, y) => (y < cy - 14 ? lit(slate, 1.25) : slate)))
    }
    // The bowl: gold foot, gold lid, green water and the fish going round in it.
    const bx = side ? 80 : X(33), by = 64 - w, glass = hex('#8fe0d2'), pool = hex('#4fb8ae')
    before(p, q => {
      q.rect(bx - 5, by + 9, 10, 3, GOLD); q.rect(bx - 7, by + 12, 14, 2, lit(GOLD, 0.76)); q.ellipse(bx, by, 10, 10, (x, y) => (y < by - 5 ? hex('#d2f4ea') : (x - bx) * 0.6 + (y - by) > 7 ? lit(pool, 0.84) : x < bx - 6 ? glass : pool)); q.rect(bx - 6, by - 10, 12, 2, GOLD); q.ellipse(bx, by - 11.5, 4, 2, lit(GOLD, 0.84)); q.rect(bx - 1, by - 15, 2, 2, GOLD)
      const k = (step < 2 ? 1 : -1) * e, fx = bx + [1, -1, -1, 1][step % 4], fy = by + 1, f = hex('#ff8f2a')
      q.ellipse(fx, fy, 4.2, 2.6, f); q.poly([[fx - k * 3, fy], [fx - k * 7, fy - 3], [fx - k * 6, fy], [fx - k * 7, fy + 3]], hex('#ffc04a')); spike(q, fx, fy - 1, -k, -4, 4, hex('#ffc04a')); q.rect(fx + k * 2 - 0.5, fy - 1, 1, 1, INK)
      q.rect(bx - 6, by - 5, 2, 3, WHITE); q.set(bx + 5, by - 3 - step, WHITE); q.set(bx + 4, by - 1 - ((step + 2) % 4), WHITE)
    })
  } },

  /** As tall as the steeples: a beast of orange-gold scale and spikes on two legs, two great horns swept up from its brow, its mouth wide open and violet inside, a pale plated throat, and a tail that ends in a fan of thorns. */
  theTarrasque: { w: 100, h: 92, body: 42, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', s = legs(step), d = sink(step), w = [0, 1.5, 0, -1.5][step % 4], e = back ? -1 : 1
    const hide = hex('#c8743a'), dark = hex('#8a4528'), light = hex('#eda660'), plate = hex('#ecc389'), seam = hex('#b98350'), horn = hex('#b5542c'), tip = hex('#f0cf9a'), maw = hex('#7c3264'), tongue = hex('#d26a8e'), tooth = hex('#fff3d6')
    const scaly = (cx: number, cy: number, rx: number, ry: number): Fill => { const b = ball(hide, cx, cy, rx, ry) as (x: number, y: number) => RGB; return (x, y) => ((x + (Math.floor(y / 3) % 2) * 3) % 6 === 0 && Math.floor(y) % 3 !== 0 ? lit(b(x, y), 0.8) : b(x, y)) }
    const thorn = (q: Pixels, x: number, y: number, u: number, v: number, wide: number) => { spike(q, x, y, u, v, wide, dark); spike(q, x, y, u * 0.96, v * 0.96, wide * 0.55, light) }
    const horns = (q: Pixels, at: Pt[], wide: number) => { const c = curve(at, 7); limb(q, c, wide, horn, 1); c.forEach(([x, y], i) => { if (i % 3 === 1) q.rect(x - 1, y, 3, 1, lit(horn, 1.25)) }); limb(q, c.slice(-5), wide * 0.35, tip, 1) }
    const leg = (q: Pixels, at: Pt[], f: Fill) => { limb(q, at, 15, f, 9); const [x, y] = at[at.length - 1], u = side ? 3 : 0; q.ellipse(x + u, y, 8.5, 4, f); for (const k of [-5, 0, 5]) q.poly([[x + u + k - 2, y], [x + u + k + 2, y], [x + u + k + (side ? 2 : 0), y + 4]], tooth) }
    const arm = (q: Pixels, at: Pt[], f: Fill) => { limb(q, at, 8, f, 5); const [x, y] = at[at.length - 1], k = side ? 1 : Math.sign(x - 50); for (const u of [-3, 0, 3]) limb(q, curve([[x + u * 0.7, y + 1], [x + u * 1.4 + k * 1.5, y + 5], [x + u * 1.5, y + 9]], 4), 2, tip, 0.8); q.ellipse(x, y + 0.5, 4, 3, f) }
    const fan = (q: Pixels, x: number, y: number, k: number) => { for (const [u, v] of [[-10, 1], [-9, -7], [-3, -13], [5, -11]]) { thorn(q, x, y, u * k, v, 5) } }
    if (side) {
      const y = d
      before(p, q => arm(q, [[62, 50 + y], [70, 57 + y], [77, 55 + y - s * 2]], dark))
      before(p, q => leg(q, [[42, 66 + y], [47 - s * 4, 74], [41 - s * 8, 86 - (s > 0 ? 2 : 0)]], dark))
      before(p, q => { const c = curve([[38, 62 + y], [24, 70 + y], [13, 66 + w], [8, 56 + w]], 8); fan(q, 10, 58 + w, 1); c.forEach(([x, v], i) => { if (i % 4 === 2) thorn(q, x, v - 3, -4, -9 + i * 0.16, 6) }); limb(q, c, 17, hide, 4); c.forEach(([x, v], i) => { if (i % 3 === 0 && i < 20) q.line(x - 2, v + 1, x + 1, v + 6 - i * 0.2, dark) }) })
      // The back with its thorns, then the body, and the pale plates down its front.
      before(p, q => { for (const [x, v, a, b] of [[30, 54, -9, -7], [34, 47, -10, -10], [41, 40, -10, -13], [48, 33, -9, -14], [55, 27, -10, -11]]) thorn(q, x + 4, v + 4 + y, a, b, 9); limb(q, [[42, 62 + y], [54, 48 + y], [62, 34 + y]], 32, scaly(50, 50 + y, 20, 24), 19) })
      before(p, q => { q.poly([[66, 32 + y], [72, 38 + y], [70, 50 + y], [63, 63 + y], [52, 74 + y], [47, 72 + y], [56, 60 + y], [62, 46 + y]], plate); for (let i = 0; i < 6; i++) { const u = curve([[64, 37 + y], [62, 47 + y], [58, 57 + y], [49, 70 + y]], 2)[i]; q.line(u[0], u[1], u[0] + 9, u[1] + 4, (x, v) => (q.solid(x, v) ? seam : null)) } })
      before(p, q => leg(q, [[41, 66 + y], [48 + s * 4, 74], [42 + s * 8, 86 - (s < 0 ? 2 : 0)]], scaly(44, 70, 14, 16)))
      before(p, q => { thorn(q, 54, 45 + y, -8, -4, 7); arm(q, [[57, 48 + y], [61, 59 + y], [70, 60 + y + s * 2]], scaly(60, 54, 10, 10)); thorn(q, 61, 60 + y, -6, 4, 5) })
      const hx = 70, hy = 24 + y, o = d * 2
      before(p, q => horns(q, [[hx + 1, hy - 7], [hx + 4, hy - 15], [hx + 14, hy - 20]], 5.4))
      before(p, q => {
        for (const [u, v] of [[-13, -5], [-14, 2], [-11, 9], [-4, 14]]) thorn(q, hx - 3, hy + 3, u, v, 7)
        q.poly([[hx, hy + 2], [hx + 22, hy - 7], [hx + 20, hy + 10 + o], [hx + 5, hy + 11]], maw); limb(q, curve([[hx + 4, hy + 8], [hx + 11, hy + 6 + o], [hx + 18, hy + 7 + o]], 5), 4, tongue, 2)
        q.poly([[hx - 6, hy + 4], [hx + 3, hy + 7], [hx + 12, hy + 11 + o], [hx + 21, hy + 9 + o], [hx + 20, hy + 14 + o], [hx + 10, hy + 18 + o], [hx - 3, hy + 13]], hide); q.poly([[hx + 2, hy + 13], [hx + 11, hy + 15 + o], [hx + 19, hy + 12 + o], [hx + 10, hy + 18 + o], [hx, hy + 14]], plate)
        q.poly([[hx - 9, hy + 6], [hx - 8, hy - 5], [hx - 1, hy - 10], [hx + 8, hy - 10], [hx + 16, hy - 12], [hx + 23, hy - 10], [hx + 23, hy - 5], [hx + 12, hy - 1], [hx + 4, hy + 3], [hx, hy + 8]], scaly(hx + 4, hy - 3, 15, 10))
        for (const u of [6, 10, 14, 18, 21]) q.poly([[hx + u - 1, hy + 1 - u * 0.34], [hx + u + 2, hy - u * 0.34], [hx + u + 1, hy + 6 - u * 0.34]], tooth); for (const u of [8, 12, 16, 19]) q.poly([[hx + u - 1, hy + 11 + o], [hx + u + 2, hy + 11 + o], [hx + u + 1, hy + 6 + o]], tooth)
        thorn(q, hx + 18, hy - 11, 4, -7, 5); q.rect(hx + 5, hy - 7, 4, 3, hex('#ffe24a')); q.rect(hx + 7, hy - 7, 1, 3, INK); q.line(hx + 3, hy - 9, hx + 9, hy - 7, dark, 1); q.rect(hx + 20, hy - 9, 2, 1, INK)
      })
      before(p, q => horns(q, [[hx - 4, hy - 6], [hx - 7, hy - 15], [hx - 1, hy - 22]], 7)); return
    }
    const cx = 50, X = (u: number) => cx + e * u, y = d
    const tail = () => before(p, q => { const c = curve([[X(4), 70 + y], [X(20), 78], [X(34), 73 + w], [X(40), 61 + w]], 8); fan(q, X(39), 63 + w, -e); c.forEach(([x, v], i) => { if (i % 4 === 2) thorn(q, x, v - 2, e * 2, -9 + i * 0.16, 6) }); limb(q, c, 15, scaly(X(20), 74, 20, 10), 4) })
    if (!back) tail()
    for (const k of [-1, 1]) before(p, q => leg(q, [[cx + k * 11, 66 + y], [cx + k * 15, 75], [cx + k * 15, 86 - (s * k > 0 ? 3 : 0)]], scaly(cx + k * 13, 72, 12, 16)))
    before(p, q => { for (const k of [-1, 1]) for (const [u, v, a, b] of [[14, 48, 11, -8], [17, 57, 11, -3], [9, 42, 10, -12]]) thorn(q, cx + k * u, v + y, k * a, b, 8); q.poly([[cx - 15, 44 + y], [cx + 15, 44 + y], [cx + 19, 58 + y], [cx + 15, 74 + y], [cx, 78 + y], [cx - 15, 74 + y], [cx - 19, 58 + y]], scaly(cx, 58 + y, 19, 18)) })
    if (!back) before(p, q => { q.poly([[cx - 9, 42 + y], [cx + 9, 42 + y], [cx + 11, 58 + y], [cx + 6, 75 + y], [cx - 6, 75 + y], [cx - 11, 58 + y]], plate); for (let i = 0; i < 6; i++) q.line(cx - 11, 50 + i * 4 + y, cx + 10, 50 + i * 4 + y, (x, v) => (q.solid(x, v) ? seam : null)) })
    for (const k of [-1, 1]) before(p, q => { arm(q, [[cx + k * 16, 50 + y], [cx + k * 25, 57 + y], [cx + k * 24, 65 + y + s * k * 2]], scaly(cx + k * 21, 56, 9, 10)); thorn(q, cx + k * 25, 57 + y, k * 7, -2, 5) })
    const hx = cx, hy = 27 + y, o = d * 2
    before(p, q => { for (const k of [-1, 1]) horns(q, [[hx + k * 8, hy - 7], [hx + k * 17, hy - 12], [hx + k * 15, hy - 24]], 7) })
    before(p, q => { for (const k of [-1, 1]) for (const [u, v] of [[21, -7], [25, 1], [24, 9], [19, 17]]) thorn(q, hx + k * 5, hy + 3, k * u, v, 9) })
    if (back) {
      before(p, q => { q.ellipse(hx, hy + 1, 14, 13, scaly(hx, hy, 14, 13)); limb(q, [[hx, hy + 8], [hx, 46 + y]], 22, scaly(hx, hy + 8, 14, 16), 28) })
      before(p, q => { for (let i = 0; i < 7; i++) for (const u of [-8, 0, 8]) if (!u || (i > 1 && i < 6)) thorn(q, cx + u, hy + 2 + i * 8, u * 0.5, -9, u ? 5 : 7) }); tail(); return
    }
    before(p, q => {
      q.poly([[hx - 17, hy + 2], [hx + 17, hy + 2], [hx + 17, hy + 12 + o], [hx + 9, hy + 23 + o], [hx - 9, hy + 23 + o], [hx - 17, hy + 12 + o]], slab(hide, hx - 17, 34)); q.ellipse(hx, hy + 10 + o * 0.5, 13.5, 10 + o * 0.5, maw); q.ellipse(hx, hy + 15 + o, 5.5, 4, tongue); q.rect(hx - 0.5, hy + 13 + o, 1, 5, lit(tongue, 0.7))
      for (const u of [-10, -6, 0, 6, 10]) { const v = hy + 21 + o - Math.abs(u) * 0.55; if (u) q.poly([[hx + u - 2, v], [hx + u + 2, v], [hx + u, v - 5]], tooth) }
      q.poly([[hx - 18, hy + 6], [hx - 16, hy - 2], [hx - 12, hy - 8], [hx - 5, hy - 12], [hx + 5, hy - 12], [hx + 12, hy - 8], [hx + 16, hy - 2], [hx + 18, hy + 6], [hx + 9, hy + 3], [hx, hy + 5], [hx - 9, hy + 3]], scaly(hx, hy - 3, 18, 10))
      for (const u of [-12, -7, -2.5, 2.5, 7, 12]) q.poly([[hx + u - 2, hy + 3.5], [hx + u + 2, hy + 3.5], [hx + u, hy + 11 - Math.abs(Math.abs(u) - 7) * 0.7]], tooth)
      for (const k of [-1, 1]) { const x = k < 0 ? hx - 10 : hx + 6; q.rect(x, hy - 4, 4, 3, hex('#ffe24a')); q.rect(k < 0 ? x + 2 : x + 1, hy - 4, 1, 3, INK); bar(q, [hx + k * 12, hy - 7], [hx + k * 4, hy - 4], 2.4, dark); q.rect(hx + k * 3 - 1, hy, 2, 1, INK) } thorn(q, hx, hy, 0, -11, 6)
    })
  } },

  /** A dwarf king in a gold helm with one horn whole and the other broken off: an orange beard in braids with round silver rings, a red coat with a black fur hem, a notched axe, and the foaming mug of his clan on his shield. */
  bruenorBattlehammer: { w: 84, h: 60, body: 41, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', foot = 58, s = legs(step), d = sink(step), w = [0, 1, 0, -1][step % 4], e = back ? -1 : 1, cx = side ? 36 : 42, X = (u: number) => cx + e * u
    const skin = hex('#e0a07c'), red = hex('#a82c30'), wine = hex('#6e1e28'), fire = hex('#f0702a'), glow = hex('#ffa34a'), rust = hex('#b8461e'), gold = hex('#d9ab45'), brass = hex('#8f6a2c'), iron = hex('#4b4f5e'), steel = hex('#8b92a3'), silver = hex('#dfe6ee'), fur = hex('#3a3236'), horn = hex('#b98c50'), pale = hex('#ecd29a'), wood = hex('#9a7a42'), boot = hex('#5a4036')
    const hairy: Fill = (x, y) => { const k = (x * 2 + Math.floor(Math.sin(y * 0.5) * 2) + 80) % 7; return k < 2 ? rust : k > 5 ? glow : fire }
    const braid = (q: Pixels, at: Pt[], wide: number) => { const c = curve(at, 6), [x, y] = c[c.length - 1], [u, v] = c[c.length - 3], n = Math.hypot(x - u, y - v) || 1; bar(q, [x, y], [x + ((x - u) / n) * 5, y + ((y - v) / n) * 5], 2.6, fire, 4); limb(q, c, wide, fire, wide * 0.7); c.forEach(([a, b], i) => { if (i % 2) q.line(a - wide * 0.3, b - 1, a + wide * 0.2, b + 1, i % 4 === 1 ? rust : glow) }); q.ellipse(x, y, 2.9, 2.9, silver); q.ellipse(x, y, 1.6, 1.6, steel); q.rect(x - 0.5, y - 2, 1, 4, silver) }
    const axe = (q: Pixels, [x0, y0]: Pt, [x1, y1]: Pt, k: number) => {
      const n = Math.hypot(x1 - x0, y1 - y0), a = (x1 - x0) / n, b = (y1 - y0) / n, P = (u: number, v: number): Pt => [x1 + a * u - b * v * k, y1 + b * u + a * v * k]
      bar(q, [x0, y0], P(3, 0), 2.8, (x, y) => ((x + y) % 7 < 2 ? lit(wood, 0.7) : wood)); q.ellipse(x0, y0, 2.4, 2.4, steel); q.poly([P(4, 3), P(4, -4), P(-4, -4), P(-4, 3)], steel); q.poly([P(4, -2), P(4, -4), P(-4, -4), P(-4, -2)], iron)
      q.poly([P(3, 3), P(6, 9), P(9, 14), P(3, 15), P(2, 13), P(0, 15.5), P(-5, 14), P(-11, 10), P(-5, 8), P(-3, 3)], iron); for (const [u, v, i, j] of [[9, 13.6, 3, 14.6], [0, 15, -5, 13.6], [-5, 13.6, -10.6, 10]]) bar(q, P(u, v), P(i, j), 1.8, silver); q.line(...P(1, 5), ...P(1, 10), steel)
    }
    const glove = (q: Pixels, at: Pt[]) => { limb(q, at, 6, iron, 5); const [x, y] = at[at.length - 1], [u, v] = at[at.length - 2]; bar(q, [(x + u) / 2, (y + v) / 2], [x, y], 6, boot); q.ellipse(x, y, 3.2, 3, fur) }
    const plate = (q: Pixels, x: number, y: number, k: number) => { q.poly([[x - 6, y + 4], [x - 5, y - 3], [x, y - 5], [x + 5, y - 3], [x + 6, y + 4]], gold); q.poly([[x - 4, y + 3], [x - 4, y - 2], [x, y - 3], [x + 4, y - 2], [x + 4, y + 3]], iron); q.poly([[x - 2 * k, y + 3], [x, y - 1], [x + 2 * k, y + 3]], gold) }
    const shield = (q: Pixels, x: number, y: number, rx: number, ry: number, inside: boolean) => {
      q.ellipse(x, y, rx, ry, iron); q.ellipse(x, y, rx - 1.6, ry - 1.6, (i, j) => (Math.floor(i) % 5 === 0 ? brass : (i - x) + (j - y) < -4 ? lit(gold, 1.2) : gold))
      if (inside) { bar(q, [x - rx + 2, y - 3], [x + rx - 2, y - 1], 3, boot); bar(q, [x - rx + 2, y + 4], [x + rx - 2, y + 5], 3, boot); q.rect(x - 1, y - 3, 2, 2, silver); q.rect(x - 1, y + 3, 2, 2, silver); return }
      const m = rx / ry; q.rect(x - 4 * m, y - 2, 7 * m, 7, wine); q.rect(x + 3 * m, y - 1, 2 * m, 1, wine); q.rect(x + 4 * m + (m < 1 ? 0 : 1), y, 1, 3, wine); q.rect(x + 3 * m, y + 3, 2 * m, 1, wine); q.ellipse(x - 0.5, y - 3, 5 * m, 2.2, WHITE); q.rect(x - 4 * m, y - 2, 2 * m, 3 + (step % 2), WHITE)
    }
    const leg = (q: Pixels, x: number, lift: number, f: number) => { q.rect(x - 3.5, 47, 7, 9 - lift, lit(fur, f * 1.1)); q.rect(x - 3.5 - (side ? 0 : 0.5), foot - 5 - lift, side ? 10 : 8, 5, lit(boot, f)); q.rect(x - 3.5, foot - 5 - lift, 7, 1, lit(steel, f)) }
    const coat = (q: Pixels, r: number) => {
      q.poly([[cx - r, 27 + d], [cx + r, 27 + d], [cx + r + 1, 38 + d], [cx + r + 3, 49 + d], [cx - r - 3, 49 + d], [cx - r - 1, 38 + d]], slab(red, cx - r, r * 2)); for (let i = 0; i < 9; i++) { const x = cx - r - 3 + (i * (r * 2 + 6)) / 8; spike(q, x, 48 + d, w * 0.5, 6 - (i % 2) * 2, 4.4, fur) } q.rect(cx - r - 3, 47 + d, r * 2 + 6, 2, fur)
      q.rect(cx - r - 2, 45 + d, r * 2 + 4, 1, gold); q.rect(cx - r - 1, 38 + d, r * 2 + 2, 3, boot); for (const u of [-0.6, 0.6]) for (const v of [42, 44]) q.rect(cx + u * r, v + d, 1, 1, silver)
    }
    const helm = (q: Pixels, hx: number, hy: number) => {
      // The whole horn, and the one that is a stump.
      const whole = (k: number) => { const c = curve([[hx + k * 7, hy - 3], [hx + k * 15, hy - 4], [hx + k * 16, hy - 12], [hx + k * 13, hy - 16]], 6); limb(q, c, 6, horn, 1.2); c.forEach(([x, y], i) => { if (i % 3 === 0) q.rect(x - 1, y - 1, 2, 1, pale) }) }
      const stump = (k: number) => { bar(q, [hx + k * 6, hy - 3], [hx + k * 13, hy - 4], 6, horn); q.poly([[hx + k * 12, hy - 7], [hx + k * 15, hy - 7], [hx + k * 13, hy - 5], [hx + k * 15, hy - 3], [hx + k * 12, hy - 1]], pale); bar(q, [hx + k * 9, hy - 3.4], [hx + k * 11, hy - 3.7], 7, gold) }
      if (!side) { whole(e); stump(-e) }
      q.poly([[hx - 8, hy], [hx - 8, hy - 5], [hx - 4, hy - 10], [hx + 4, hy - 10], [hx + 8, hy - 5], [hx + 8, hy]], (x, y) => ((x - hx) * 0.5 + (y - hy) < -8 ? lit(gold, 1.3) : x > hx + 4 ? brass : gold)); q.rect(hx - 8, hy - 2, 16, 2, brass); q.rect(hx - 1, hy - 10, 2, 8, lit(gold, 1.3)); for (const u of [-6, -3, 3, 5]) q.rect(hx + u, hy - 2, 1, 1, pale)
      if (side) { stump(-0.6); q.ellipse(hx - 2, hy - 3, 3, 3, gold) }
    }
    if (side) {
      const hx = cx + 4, hy = 22 + d
      before(p, q => { const c = curve([[hx + 2, hy - 4], [hx + 10, hy - 6], [hx + 12, hy - 13], [hx + 9, hy - 18]], 6); limb(q, c, 5, lit(horn, 0.85), 1.2) })
      before(p, q => { glove(q, [[cx + 2, 32 + d], [cx + 12, 38 + d]]); shield(q, cx + 17, 37 + d - s, 5, 11, false) })
      before(p, q => leg(q, cx - 2 - s * 5, s > 0 ? 2 : 0, 0.75)); before(p, q => leg(q, cx + s * 5, s < 0 ? 2 : 0, 1)); before(p, q => coat(q, 8))
      before(p, q => { orb(q, hx, hy + 2, 7, 7, skin); q.ellipse(hx + 7.5, hy + 3, 2.4, 2.2, lit(skin, 1.1)) })
      before(p, q => { braid(q, [[hx + 4, hy + 11], [hx + 9, hy + 17], [hx + 9 - w, hy + 21]], 5); braid(q, [[hx - 1, hy + 11], [hx + 1, hy + 18], [hx + 1 - w, hy + 23]], 5); q.poly([[hx - 5, hy], [hx - 2, hy + 1], [hx + 2, hy + 6], [hx + 10, hy + 5], [hx + 12, hy + 10], [hx + 9, hy + 17], [hx + 1, hy + 18], [hx - 5, hy + 11]], hairy); q.rect(hx + 6, hy + 7, 3, 1, wine) })
      p.rect(hx + 3, hy + 1, 3, 3, WHITE); p.rect(hx + 5, hy + 1, 1, 3, INK); before(p, q => helm(q, hx, hy)); p.rect(hx + 2, hy, 5, 1, rust)
      before(p, q => { const h: Pt = [cx + 7, 43 + d + s]; axe(q, [cx + 1, 53 + d + s], [cx + 21, 20 + d + s], 1); glove(q, [[cx - 4, 32 + d], [cx - 3, 40 + d], h]) }); before(p, q => plate(q, cx - 4, 31 + d, 1)); return
    }
    const hx = cx, hy = 22 + d, ah: Pt = [X(-20), 38 + d - s], sh: Pt = [X(21), 37 + d + s]
    const axeArm = (q: Pixels) => { axe(q, [X(-17), 53 + d - s], [X(-22), 19 + d - s], -e); glove(q, [[X(-11), 32 + d], [X(-17), 39 + d], ah]) }
    const guard = (q: Pixels) => { if (!back) glove(q, [[X(11), 32 + d], [X(18), 38 + d]]); shield(q, sh[0], sh[1], 11, 11, back); if (back) glove(q, [[X(11), 32 + d], [X(17), 38 + d], sh]) }
    if (back) { before(p, axeArm); before(p, guard) }
    for (const k of [-1, 1]) before(p, q => leg(q, cx + k * 5, s * k > 0 ? 2 : 0, k < 0 ? 1 : 0.8))
    before(p, q => coat(q, 11)); for (const k of [-1, 1]) before(p, q => plate(q, cx + k * 14, 31 + d, k))
    if (back) {
      before(p, q => { q.poly([[hx - 8, hy - 2], [hx + 8, hy - 2], [hx + 9, hy + 9], [hx + 5, hy + 14], [hx, hy + 12 + w], [hx - 5, hy + 14], [hx - 9, hy + 9]], hairy) }); before(p, q => helm(q, hx, hy + 1)); return
    }
    before(p, axeArm); before(p, guard)
    before(p, q => orb(q, hx, hy + 2, 8, 7, skin))
    before(p, q => {
      braid(q, [[hx - 5, hy + 12], [hx - 7, hy + 18], [hx - 7 + w, hy + 22]], 5); braid(q, [[hx + 5, hy + 12], [hx + 7, hy + 18], [hx + 7 + w, hy + 22]], 5); q.poly([[hx - 9, hy], [hx - 6, hy + 4], [hx, hy + 5], [hx + 6, hy + 4], [hx + 9, hy], [hx + 11, hy + 9], [hx + 8, hy + 16], [hx, hy + 21], [hx - 8, hy + 16], [hx - 11, hy + 9]], hairy)
    })
    before(p, q => { for (const k of [-1, 1]) braid(q, [[hx + k * 1.5, hy + 6], [hx + k * 7, hy + 8], [hx + k * 11, hy + 14 - w * k]], 4); q.ellipse(hx, hy + 4, 2.8, 2.4, lit(skin, 1.12)) })
    p.rect(hx - 2, hy + 8, 4, 2, wine); p.rect(hx - 1, hy + 8, 3, 1, WHITE)
    for (const k of [-1, 1]) { const x = k < 0 ? hx - 5 : hx + 3; p.rect(x, hy, 3, 2, WHITE); p.rect(k < 0 ? x + 1 : x + 1, hy, 1, 2, INK); p.line(hx + k * 6 - 0.5, hy - 1, hx + k * 2 - 0.5, hy, rust) }
    before(p, q => helm(q, hx, hy))
  } },
} satisfies Record<string, Beast>
