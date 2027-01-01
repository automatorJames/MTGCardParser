import { type Fill, hex, lit, mix, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, INK, legs, orb, sink, slab, WHITE } from './tools.ts'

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
/** A line of beads along a hanging thread. */
const beads = (p: Pixels, [x, y]: Pt, [u, v]: Pt, sag: number, f: RGB, wide = 1) => { const n = Math.round((Math.hypot(u - x, v - y) + sag) / (wide + 1)); for (let i = 0; i <= n; i++) { const t = i / n, a = Math.round(x + (u - x) * t), b = Math.round(y + (v - y) * t + Math.sin(t * Math.PI) * sag); p.rect(a, b, wide, wide, i % 2 ? f : lit(f, 0.6)); if (wide > 1) p.rect(a, b, 1, 1, lit(f, 1.5)) } }
const deg = (a: number) => (a * Math.PI) / 180

const UMBER = hex('#8a4520'), SOOT = hex('#35160f'), RIM = hex('#f0912f'), COPPER = hex('#c4561c'), GILT = hex('#ffcb52'), EMERALD = hex('#35d07c'), SILVER = hex('#d5d3d6'), LEAD = hex('#77727f')
/** A wing of Akroma's that hangs from its clasp: long brown quills barred with black, a spark of red at each tip. Turned by so many degrees as it beats. */
const quills = (p: Pixels, [x, y]: Pt, dir: number, root: Pt, beat: number, tone: number, span = 1) => {
  const plume = (u: number, v: number, a: number, long: number, wide: number, bars: boolean) => {
    const c = Math.cos(a) * dir, s = Math.sin(a), f = lit(UMBER, tone)
    for (const edge of [true, false]) for (let k = 0; k <= long; k++) {
      const r = wide * Math.min(1, (long - k) / 5 + 0.3), t = k / long
      p.ellipse(u + c * k + (edge ? dir * 0.9 : 0), v + s * k + (edge ? -0.7 : 0), r, r, edge ? lit(RIM, tone * (t > 0.5 ? 0.95 : 0.7)) : bars && (t > 0.86 || (t > 0.4 && Math.floor(k) % 6 < 2)) ? lit(SOOT, tone) : t < 0.35 ? lit(f, 0.8) : f)
    }
    if (bars) p.rect(u + c * (long - 2.5), v + s * (long - 2.5), 1, 1, hex('#ff5a2c'))
  }
  for (let i = 0; i <= 6; i++) { const t = i / 6; plume(root[0] + (x - root[0]) * t, root[1] + (y - root[1]) * t, deg(94 - 54 * t - beat * (0.4 + t)), (22 + 17 * Math.sin(0.25 + t * 1.75)) * span, 2.5, true) }
  for (let i = 0; i <= 5; i++) { const t = i / 5; plume(root[0] + (x - root[0]) * t, root[1] + (y - root[1]) * t, deg(88 - 42 * t - beat * (0.4 + t)), (12 + 4 * Math.sin(t * 3)) * span, 2.2, false) }
}
/** The clasp a wing hangs from: copper flames edged in gold, the outer one tall and the inner one short, with a green stone in each, and gold that runs down over the quills. */
const clasp = (p: Pixels, [x, y]: Pt, dir: number, tone: number) => before(p, q => {
  const c = lit(COPPER, tone), g = lit(GILT, tone), e = lit(EMERALD, tone), at = (pts: Pt[]): Pt[] => pts.map(([a, b]) => [x + dir * a, y + b])
  q.poly(at([[-9, -2], [-8, -8], [-4, -5], [0, -3], [2, -10], [7, -17], [7, -10], [10, -6], [10, 0], [9, 7], [6, 3], [4, 10], [1, 4], [-2, 8], [-4, 3], [-9, 5]]), g)
  q.poly(at([[-7, -2], [-6.5, -5], [-3, -3], [1, -1], [3.5, -8], [5.6, -12], [5.6, -8], [8.5, -5], [8, 1], [4, 2], [1, 1], [-3, 2], [-7, 2]]), c)
  const [[a, b], [u, v]] = at([[5, -8], [-5, -2]]); q.rect(a - 1, b, 2, 3, e); q.set(a - 1, b, WHITE); q.rect(u - 1, v, 2, 2, e); q.line(x + dir * 1, y - 1, x + dir * 7, y - 2, lit(c, 1.3))
})

const BARK = hex('#6a4630'), PITH = hex('#3a2620'), LIME = hex('#b9dc3c'), GLARE = hex('#eaff7a'), GRASS = hex('#6f9a2c'), SUNLIT = hex('#b9713a'), LEAF = hex('#4b8040')
/** A strip of Timbermare: bent wood with its grain, and a thorn where asked. */
const strip = (p: Pixels, at: Bead[], f: RGB, thorn?: [Pt, Pt]) => before(p, q => {
  if (thorn) { const [[x, y], [u, v]] = thorn, n = Math.hypot(u, v), a = (-v / n) * 2.2, b = (u / n) * 2.2; q.poly([[x - a, y - b], [x + a, y + b], [x + u, y + v]], lit(f, 1.1)) }
  limb(q, at, f); taper(q, at.map(([x, y, r]) => [x + r * 0.3, y + r * 0.3, 0.5]), lit(f, 0.5))
})
/** A sprig of leaves. */
const sprig = (p: Pixels, x: number, y: number, f = LEAF) => { p.rect(x, y, 3, 2, f); p.rect(x - 1, y + 1, 2, 2, lit(f, 0.75)); p.rect(x + 1, y - 1, 2, 1, lit(f, 1.3)) }
/** The leaf that is its mane: a thin lime web between thorny ribs, with a few holes worn in it. */
const mane = (p: Pixels, roots: Pt[], tips: Pt[], holes: Pt[]) => {
  const rim: Pt[] = []; tips.forEach((t, i) => { rim.push(t); const n = tips[i + 1], a = roots[i], b = roots[i + 1]; if (n) rim.push([((t[0] + n[0]) / 2) * 0.84 + ((a[0] + b[0]) / 2) * 0.16, ((t[1] + n[1]) / 2) * 0.84 + ((a[1] + b[1]) / 2) * 0.16]) })
  const deep = (x: number, y: number) => Math.min(...roots.map(r => Math.hypot(x - r[0], y - r[1])))
  before(p, q => {
    q.poly([...rim, ...[...roots].reverse()], (x, y) => { const k = deep(x, y); return k > 15 ? hex('#d6ea6c') : k > 8 ? LIME : hex('#94b832') })
    for (const [x, y] of holes) { q.rect(x, y, 4, 2, hex('#5f7a26')); q.rect(x + 1, y + 2, 2, 1, hex('#7f9c2c')) }
    roots.forEach((r, i) => { const t = tips[i], dx = t[0] - r[0], dy = t[1] - r[1]; q.line(r[0], r[1], t[0], t[1], PITH); q.line(r[0], r[1], r[0] + dx * 0.4, r[1] + dy * 0.4, PITH, 2); for (const k of [0.55, 0.8]) q.rect(r[0] + dx * k + 1, r[1] + dy * k, 1, 1, PITH) })
  })
}

const BONE = hex('#cdb78c'), MARROW = hex('#f0e3bd'), DUST = hex('#8f7853'), TAN = hex('#5f4c38'), PINK = hex('#d92c74'), BLUSH = hex('#ff7db4')
/** Where Calciderm is no longer quite there: a limb that ends in rose lightning, in ragged streamers with white-hot threads. */
const fade = (p: Pixels, [x, y]: Pt, [dx, dy]: Pt, step: number) => {
  const n = Math.hypot(dx, dy), u = -dy / n, v = dx / n, a = dx / n, b = dy / n
  // The limb itself comes apart first.
  for (let j = -7; j < 5; j++) for (let i = -5; i <= 5; i++) { const c = Math.round(x + a * j + u * i), e = Math.round(y + b * j + v * i); if (p.solid(c, e) && ((c + e + step) % 2 === 0 ? j > -7 : j > -2)) p.set(c, e, j > -3 ? PINK : hex('#e27a90')) }
  for (const [o, l, w] of [[-1, 0.7, 1.4], [1, 0.8, 1.4], [-0.5, 1, 1.9], [0.55, 0.92, 1.9], [0, 1.15, 2.2]]) {
    const k = l * (0.9 + 0.18 * Math.sin(step * 1.57 + o * 9)), j = ((step + Math.round(o * 4) + 8) % 4) - 1.5
    taper(p, [[x + u * o * 2, y + v * o * 2, w], [x + dx * k * 0.35 + u * (o * 6 + j), y + dy * k * 0.35 + v * (o * 6 + j), w], [x + dx * k * 0.65 + u * (o * 7 - j), y + dy * k * 0.65 + v * (o * 7 - j), w * 0.7], [x + dx * k + u * (o * 11 + j), y + dy * k + v * (o * 11 + j), 0.5]], Math.abs(o) === 1 ? hex('#a81f62') : PINK)
  }
  taper(p, [[x, y, 1.8], [x + dx * 0.5, y + dy * 0.5, 0.8]], BLUSH)
  for (const o of [-1, 1]) { let c = x, e = y; for (let i = 1; i <= 5; i++) { const t = i / 5, j = ((i * 7 + step * 5 + (o > 0 ? 3 : 0)) % 5) - 2, f = x + dx * t * 1.05 + u * (j + o * t * 5), g = y + dy * t * 1.05 + v * (j + o * t * 5); p.line(c, e, f, g, i % 2 ? hex('#ffe3f0') : hex('#ff8fbe')); c = f; e = g } }
}
/** Hide like old chalk: dry cracks over bone. */
const chalk = (cx: number, cy: number, rx: number, ry: number): Fill => { const f = ball(BONE, cx, cy, rx, ry); return (x, y) => { const c = typeof f === 'function' ? f(x, y)! : f; return (Math.floor(x) * 5 + Math.floor(y) * 3 + 300) % 17 === 0 ? lit(c, 0.74) : c } }
const fang = (p: Pixels, x: number, y: number, l: number, f = WHITE) => { for (let i = 0; i < Math.abs(l); i++) p.rect(x, y + Math.sign(l) * i, i < Math.abs(l) / 2 ? 2 : 1, 1, f) }

/** Planar Chaos. */
export const PLANARCHAOS = {
  /** The angel as she would have been in red: hair that stands up like a flame, brown wings that hang from clasps of copper with green stones, a train like the hem of a fire, silver on her hands and feet, and a jagged spear. */
  akromaAngelOfFury: { w: 124, h: 94, body: 46, flies: true, glow: 0.22, paint(p, view, step) {
    const s = legs(step), d = [0, 1, 0, -1][step], beat = [0, 10, 2, -8][step], side = view === 'side', back = view === 'back'
    const skin = hex('#cc8548'), shade = hex('#96522a'), hair = hex('#8c2a14'), ash = hex('#4a1510'), lick = hex('#f0842a')
    const train = (q: Pixels, at: Bead[]) => { const ink: Fill = (x, y) => { const k = (Math.round(x * 0.9 - y * 0.42 + 200)) % 6, t = Math.min(1, Math.max(0, (y - at[0][1]) / (at[at.length - 1][1] - at[0][1]))), c = mix(hex('#c9481a'), hex('#ffbe50'), t); return k < 1 ? lit(c, 0.66) : k === 3 ? lit(c, 1.2) : c }; taper(q, at, ink); const [x, y, r] = at[at.length - 1], [u, v] = at[at.length - 2], w = Math.sign(x - u); q.poly([[x - w * r, y - r], [x + w * (r + 4), y - 5 + s], [x + w * (r + 7), y + 1 + s], [x + w * r * 0.9, y + r - 2], [x, y + r - 1], [x - w * r * 1.4, v + 9], [x - w * r * 2.4, v + 11], [u, v]], ink) }
    const spear = (q: Pixels, [x, y]: Pt, [u, v]: Pt) => {
      q.line(x, y, u, v, hex('#7a3514'), 2); q.line(x, y, u, v, hex('#d0702c'))
      const n = Math.hypot(u - x, v - y), a = (u - x) / n, b = (v - y) / n
      q.poly([[u - a * 8 - b * 3, v - b * 8 + a * 3], [u + a * 5, v + b * 5], [u - a * 8 + b * 3, v - b * 8 - a * 3]], SILVER)
      for (const [k, e] of [[7, 1], [11, -1], [16, 1], [21, -1]]) { const m = u - a * k, o = v - b * k; q.poly([[m + a * 3, o + b * 3], [m - b * e * 7 + a * 4, o + a * e * 7 + b * 4], [m - a * 4, o - b * 4]], e > 0 ? SILVER : LEAD) }
    }
    const glove = (q: Pixels, [x, y]: Pt, [u, v]: Pt) => { limb(q, [[x, y, 3.4], [u, v, 2.7]], SILVER, WHITE, LEAD); q.poly([[x - 3.5, y], [x - 4.5, y - 6], [x, y - 2], [x + 3.5, y - 5], [x + 3, y + 1]], SILVER); q.rect(x - 1, y, 2, 2, EMERALD) }
    const shin = (q: Pixels, at: Bead[], tone: number) => { limb(q, at, lit(skin, tone)); const [, b, c] = at; for (const k of [0.15, 0.4]) q.rect(b[0] + (c[0] - b[0]) * k - 2, b[1] + (c[1] - b[1]) * k, 5, 1, SOOT); limb(q, [[(b[0] + c[0]) / 2, (b[1] + c[1]) / 2 + 1, 2.3], [c[0], c[1], 1.7]], lit(SILVER, tone), WHITE, LEAD) }
    if (side) {
      const x = 68, y = 40 + d, hx = x + 3, hy = y - 10
      quills(p, [x - 21, y + 1], -1, [x - 5, y + 3], beat * 0.8 + 10, 0.6, 0.86); clasp(p, [x - 20, y - 2], -1, 0.72)
      before(p, q => train(q, [[x - 2, y + 20, 6], [x - 8, y + 31, 9 ], [x - 15 - s, y + 41, 9], [x - 27 - s * 2, y + 47 - s, 4]]))
      before(p, q => shin(q, [[x, y + 20, 3.8], [x + 5, y + 31, 3], [x - 1 - s, y + 43, 1.8]], 0.78))
      before(p, q => { spear(q, [x + 15, y + 34], [x + 21, y - 28]) }); before(p, q => limb(q, [[x + 3, y + 5, 2.5], [x + 10, y + 12, 2.2], [x + 16, y + 9, 2]], lit(skin, 0.8))); before(p, q => glove(q, [x + 14, y + 10], [x + 18, y + 9]))
      before(p, q => shin(q, [[x - 2, y + 20, 4], [x + 1, y + 32, 3.1], [x - 5 + s, y + 46, 1.9]], 1))
      before(p, q => {
        q.poly([[x - 6, y + 1], [x + 3, y], [x + 7, y + 6], [x + 3, y + 13], [x + 5, y + 21], [x - 7, y + 22], [x - 4, y + 12]], slab(hex('#7c3212'), x - 7, 14)); q.poly([[x - 6, y + 1], [x + 3, y], [x + 7, y + 6], [x + 3, y + 11], [x - 5, y + 11]], slab(COPPER, x - 6, 13)); q.line(x - 5, y + 11, x + 3, y + 11, GILT); q.line(x + 3, y + 1, x + 7, y + 6, GILT); q.rect(x + 3, y + 5, 2, 2, EMERALD)
        q.poly([[x - 7, y + 17], [x + 5, y + 17], [x + 3, y + 21], [x - 1, y + 26], [x - 9, y + 23]], hex('#d9591c')); q.line(x - 7, y + 17, x + 5, y + 17, GILT)
      })
      before(p, q => quills(q, [x - 24, y + 4], -1, [x - 6, y + 4], beat, 1)); clasp(p, [x - 23, y], -1, 1)
      before(p, q => {
        taper(q, [[hx, hy - 1, 7.4], [hx - 5, hy - 7, 6.6], [hx - 12 - s, hy - 12, 5], [hx - 14 - s, hy - 18, 3], [hx - 9 - s * 2, hy - 23, 1.6], [hx - 11 - s * 2, hy - 26, 0.6]], ash); taper(q, [[hx - 5, hy + 1, 5.4], [hx - 13, hy - 1 + s, 3.4], [hx - 20, hy - 5 - s, 2], [hx - 25, hy - 3 + s, 0.6]], ash); taper(q, [[hx - 5, hy + 4, 4], [hx - 12, hy + 6 - s, 2], [hx - 17, hy + 4 - s, 0.6]], ash)
        taper(q, [[hx + 1, hy - 4, 5], [hx - 5, hy - 9, 4.6], [hx - 11 - s, hy - 13, 3], [hx - 13 - s, hy - 18, 1.5]], hair); taper(q, [[hx - 5, hy, 2.4], [hx - 13, hy - 2 + s, 1.5], [hx - 19, hy - 5 - s, 0.6]], hair)
        for (const [a, b] of [[0, 0], [3, 3], [5, 7]]) taper(q, [[hx + 2 - a, hy - 8 + b * 1.2, 1], [hx - 6 - a, hy - 10 + b * 1.1, 1.1], [hx - 12 - a * 0.6 - s, hy - 15 + b * 1.4, 0.8], [hx - 12 - a * 1.6 - s * 2, hy - 20 + b * 2, 0.5]], a === 3 ? hex('#d85a20') : lick)
      })
      before(p, q => { q.poly([[hx - 3, hy - 4], [hx + 5, hy - 5], [hx + 6, hy - 1], [hx + 8, hy + 2], [hx + 6, hy + 3], [hx + 5, hy + 7], [hx, hy + 8], [hx - 3, hy + 3]], skin); q.poly([[hx - 3, hy - 1], [hx - 1, hy], [hx + 2, hy + 7], [hx, hy + 8], [hx - 3, hy + 3]], shade) })
      taper(p, [[hx - 2, hy - 1, 2], [hx - 1, hy - 5, 2.4], [hx + 3, hy - 6, 1.4]], hair); p.line(hx - 3, hy + 2, hx, hy - 4, lick); p.line(hx + 2, hy - 3, hx + 6, hy - 1, INK); p.rect(hx + 4, hy, 2, 1, hex('#ffe27a')); p.rect(hx + 5, hy + 5, 2, 1, hex('#6a1f18')); p.rect(hx + 5, hy - 4, 1, 2, GILT)
      before(p, q => { q.poly([[x - 3, y - 2], [x + 5, y - 3], [x + 6, y + 2], [x - 4, y + 2]], SILVER); q.line(x - 3, y, x + 5, y, LEAD) })
      before(p, q => limb(q, [[x - 1, y + 5, 2.8], [x - 3, y + 14, 2.4], [x + 4, y + 20 - s, 2]], skin)); before(p, q => glove(q, [x + 2, y + 18 - s], [x + 8, y + 21 - s]))
      before(p, q => { orb(q, x - 1, y + 3, 4.6, 3.8, COPPER); q.poly([[x - 5, y + 1], [x - 7, y - 5], [x - 1, y]], GILT); q.poly([[x - 1, y], [x + 1, y - 5], [x + 4, y + 1]], GILT); q.line(x - 5, y + 6, x + 3, y + 6, GILT) })
      return
    }
    const cx = 62, e = back ? -1 : 1, y = 40 + d, hy = y - 11
    const wings = () => { for (const u of [-1, 1]) { before(p, q => quills(q, [cx + u * 24, y + 2], u, [cx + u * 7, y + 5], beat, u > 0 ? 0.86 : 1)); clasp(p, [cx + u * 24, y - 1], u, u > 0 ? 0.9 : 1) } }
    const cloth = () => before(p, q => train(q, [[cx, y + 20, 8], [cx + e * 1, y + 31, 13], [cx + e * (7 + s), y + 41, 12], [cx + e * (19 + s * 2), y + 46, 6]]))
    if (!back) { wings(); cloth() }
    before(p, q => shin(q, [[cx + e * 3, y + 20, 4], [cx + e * 6, y + 31 - s, 3.2], [cx + e * 3, y + 43 + s, 1.9]], 0.84)); before(p, q => shin(q, [[cx - e * 3, y + 20, 4], [cx - e * 4, y + 31 + s, 3.2], [cx - e * 1, y + 46 - s, 1.9]], 1))
    before(p, q => {
      q.poly([[cx - 8, y + 1], [cx + 8, y + 1], [cx + 5, y + 12], [cx + 8, y + 21], [cx - 8, y + 21], [cx - 5, y + 12]], slab(hex('#7c3212'), cx - 8, 16)); q.poly([[cx - 8, y + 1], [cx + 8, y + 1], [cx + 6, y + 10], [cx, y + 12], [cx - 6, y + 10]], slab(COPPER, cx - 8, 16))
      if (!back) { q.line(cx - 7, y + 3, cx - 1, y + 7, GILT); q.line(cx + 6, y + 3, cx, y + 7, GILT); q.line(cx - 6, y + 10, cx, y + 12, GILT); q.line(cx + 5, y + 10, cx, y + 12, GILT); q.rect(cx - 1, y + 8, 2, 3, EMERALD) }
      q.poly([[cx - 8, y + 17], [cx + 8, y + 17], [cx + 10, y + 24], [cx + 3, y + 23], [cx, y + 29], [cx - 3, y + 23], [cx - 10, y + 24]], hex('#d9591c')); q.line(cx - 8, y + 17, cx + 7, y + 17, GILT); q.line(cx - 9, y + 23, cx - 3, y + 22, GILT); q.line(cx + 2, y + 22, cx + 8, y + 23, GILT)
    })
    if (back) cloth()
    // The spear stands in her left hand; the right is a silver fist at her side.
    const hold = () => { before(p, q => spear(q, [cx + e * 14, y + 36], [cx + e * 21, y - 28])); before(p, q => limb(q, [[cx + e * 8, y + 5, 2.7], [cx + e * 13, y + 13, 2.3], [cx + e * 17, y + 10, 2]], lit(skin, 0.86))); before(p, q => glove(q, [cx + e * 17, y + 13], [cx + e * 17, y + 7])) }
    const fist = () => { before(p, q => limb(q, [[cx - e * 8, y + 5, 2.8], [cx - e * 13, y + 11, 2.4], [cx - e * 15, y + 17 + s, 2]], skin)); before(p, q => glove(q, [cx - e * 15, y + 17 + s], [cx - e * 16, y + 22 + s])) }
    hold(); fist(); if (back) wings()
    for (const u of [-1, 1]) before(p, q => { orb(q, cx + u * 8, y + 3, 4.6, 3.8, COPPER); q.poly([[cx + u * 5, y + 1], [cx + u * 7, y - 5], [cx + u * 9, y + 1]], GILT); q.poly([[cx + u * 9, y + 1], [cx + u * 13, y - 4], [cx + u * 12, y + 4]], GILT) })
    before(p, q => { q.poly([[cx - 4, y - 3], [cx + 4, y - 3], [cx + 6, y + 3], [cx, y + 5], [cx - 6, y + 3]], SILVER); q.line(cx - 4, y + 1, cx + 3, y + 1, LEAD) })
    before(p, q => {
      const X = (u: number) => cx + e * u
      taper(q, [[X(1), hy - 1, 9.8], [X(5), hy - 8, 7.6], [X(9 + s), hy - 14, 5], [X(7 + s), hy - 19, 3.4], [X(1 + s * 2), hy - 23, 1.8], [X(3 + s * 2), hy - 26, 0.6]], ash); taper(q, [[X(7), hy, 5.4], [X(14 + s), hy + 3, 4], [X(19 + s), hy - 1, 2.4], [X(21 + s), hy - 6, 0.7]], ash); taper(q, [[X(-7), hy, 3.6], [X(-10), hy + 5, 2.4], [X(-14 - s), hy + 4, 0.7]], ash); taper(q, [[X(7), hy - 9, 4], [X(14 + s), hy - 12, 2.4], [X(16 + s), hy - 17, 0.7]], ash)
      taper(q, [[X(0), hy - 5, 6.6], [X(5), hy - 9, 5.2], [X(9 + s), hy - 14, 3.2], [X(7 + s), hy - 19, 1.8]], hair); taper(q, [[X(8), hy - 1, 2.6], [X(14 + s), hy + 2, 2], [X(19 + s), hy - 2, 0.8]], hair)
      for (const [a, c] of [[0, lick], [4, hex('#d85a20')], [7, lick]] as [number, RGB][]) taper(q, [[X(-6 + a * 1.4), hy - 5 - a * 0.1, 1], [X(a * 0.9), hy - 10 + a * 0.3, 1.2], [X(7 + s + a * 0.5), hy - 14 + a * 0.4, 1], [X(5 + s + a * 0.6), hy - 20 + a * 0.6, 0.6]], c)
      taper(q, [[X(8), hy - 3, 1], [X(13 + s), hy + 1, 1], [X(18 + s), hy - 2, 0.6]], lick); taper(q, [[X(-7), hy - 2, 0.9], [X(-9), hy + 3, 0.9], [X(-12), hy + 4, 0.5]], hex('#d85a20'))
      if (back) for (const u of [-5, -1, 3]) q.line(cx + u, hy - 5, cx + u * 1.3, hy + 6, u < 0 ? hair : hex('#b8441c'))
    })
    if (back) return
    before(p, q => { q.poly([[cx - 6, hy - 4], [cx - 3, hy - 6], [cx + 3, hy - 6], [cx + 6, hy - 4], [cx + 6, hy + 3], [cx + 2, hy + 8], [cx - 2, hy + 8], [cx - 6, hy + 3]], x => (x > cx + 2 ? shade : skin)) })
    p.poly([[cx - 7, hy - 7], [cx + 6, hy - 7], [cx + 7, hy - 1], [cx + 4, hy - 4], [cx + 1, hy - 5], [cx - 3, hy - 4], [cx - 7, hy]], hair); p.line(cx - 5, hy - 6, cx + 1, hy - 7, lick)
    // Gold on her brow, and a look that would set fire to you.
    p.rect(cx - 1, hy - 4, 2, 2, GILT); p.rect(cx - 2, hy - 2, 1, 1, GILT); p.rect(cx + 1, hy - 2, 1, 1, GILT)
    for (const u of [-1, 1]) { const a = u < 0 ? cx - 5 : cx + 2; p.line(u < 0 ? a : a + 2, hy - 2, u < 0 ? a + 3 : a - 1, hy, INK); p.rect(a, hy + 1, 3, 1, hex('#ffe27a')); p.rect(u < 0 ? a + 2 : a, hy + 1, 1, 1, INK) }
    p.rect(cx - 2, hy + 5, 4, 1, hex('#6a1f18'))
  }, spark(p, view, step) {
    // Embers off her hair.
    const at: Pt[] = view === 'side' ? [[46, 14], [42, 22], [52, 7]] : view === 'front' ? [[82, 10], [70, 5], [56, 7]] : [[42, 10], [54, 5], [68, 7]]
    at.forEach(([x, y], i) => { if ((i + step) % 3) p.rect(x + (step % 2), y - step, (i + step) % 2 ? 1 : 2, 1, hex('#ffd76a')) })
  } },

  /** Mirri as a vampire: a black cat with a tan face and forearms, blank white eyes, far too many teeth, a great dark disc on one shoulder, loops of beads, and a claw she is admiring. */
  mirriTheCursed: { w: 66, h: 72, body: 43, paint(p, view, step) {
    const s = legs(step), d = sink(step), foot = 69, side = view === 'side', back = view === 'back', black = hex('#2a222e'), sheen = hex('#574a66'), tan = hex('#c5863a'), pale = hex('#e6bd78'), fleck = hex('#6a3f1e'), plum = hex('#7c5496'), tin = hex('#c9c6cc'), maw = hex('#8c2430')
    const dark = (q: Pixels, at: Bead[], t = 1) => limb(q, at, lit(black, t), sheen, hex('#17121c'))
    const tail = (q: Pixels, at: Bead[]) => dark(q, at)
    const bands = (q: Pixels, x: number, y: number, n: number) => { for (let i = 0; i < n; i++) { q.rect(x - 3, y - i * 2, 6, 1, tin); q.rect(x - 2, y - i * 2, 1, 1, WHITE) } }
    const claw = (q: Pixels, x: number, y: number, e: number, up: number) => { q.ellipse(x, y, 3, 2.6, black); for (const k of [0, 1, 2]) { const a = x + e * (k * 2 - 1), b = y + up * (4 + (k === 1 ? 1 : 0) - (k === step ? 1 : 0)); q.line(a, y, a + e, b, black, 2); q.rect(a + e * 2, b + up, 1, 1, tin) } }
    const disc = (q: Pixels, x: number, y: number, rx: number) => { q.ellipse(x, y, rx, 8.5, hex('#9b98a4')); q.ellipse(x + rx * 0.08, y + 0.6, rx * 0.86, 7.2, ball(hex('#5d5a68'), x, y, rx, 8)); for (let i = 0; i < 5; i++) { const a = 0.4 + i * 0.58; q.rect(Math.round(x + Math.cos(a) * rx * 0.55 - 1), Math.round(y + Math.sin(a) * 4.6), rx > 5 ? 2 : 1, 2, hex('#a9a6b4')) } q.rect(x - rx * 0.4, y - 4, rx * 0.6, 1, hex('#c9c6d4')); q.rect(x - 1, y - 1, 2, 2, hex('#2c2a36')) }
    const leg = (q: Pixels, x: number, y: number, x1: number, lift: number, e: number, t: number) => { const f = foot - lift; limb(q, [[x, y, 5.6], [x + e * 4, y + 9 - lift * 0.5, 4.6]], lit(tan, t)); dark(q, [[x + e * 4, y + 10 - lift * 0.5, 4], [x1 - (side ? 3 : 0), f - 7, 2.6], [x1, f - 2, 2.6]], t); q.rect(x1 - 3, f - 2, side ? 9 : 7, 3, lit(black, t)); q.rect(x1 - 3, f - 2, side ? 6 : 4, 1, sheen); for (const u of side ? [2, 4] : [-2, 0, 2]) q.rect(x1 + u, f, 1, 1, tin); for (const [u, v] of [[-3, 1], [0, 4], [2, 0], [-1, 7]]) q.rect(x + u, y + v, 2, 1, lit(fleck, t)) }
    if (side) {
      const x = 27, y = 30 + d, hx = 42, hy = 20 + d
      before(p, q => tail(q, [[x - 6, y + 18, 2.6], [x - 15, y + 22, 2.2], [x - 20 - s, y + 14, 2], [x - 16 - s * 2, y + 5, 1.8], [x - 20 - s * 2, y - 1, 1.3]]))
      before(p, q => leg(q, x + 2, y + 19, x + 3 + s * 6, s > 0 ? 2 : 0, 1, 0.72))
      before(p, q => { dark(q, [[x + 10, y + 6, 3.2], [x + 15, y + 13, 2.8]], 0.8); limb(q, [[x + 15, y + 13, 3], [x + 23, y + 12 + s, 2.4]], lit(tan, 0.78)); q.rect(x + 20, y + 9 + s, 1, 6, tin); claw(q, x + 25, y + 11 + s, 1, -1) })
      before(p, q => leg(q, x - 1, y + 19, x - 1 - s * 6, s < 0 ? 2 : 0, 1, 1))
      before(p, q => { q.poly([[x - 8, y + 18], [x - 5, y + 4], [x + 3, y - 5], [x + 13, y - 3], [x + 14, y + 7], [x + 7, y + 13], [x + 7, y + 20], [x - 5, y + 23]], (a, b) => (a < x - 3 + (b < y ? 5 : 0) ? sheen : black)); q.poly([[x + 9, y], [x + 14, y + 1], [x + 14, y + 7], [x + 7, y + 12], [x + 5, y + 7]], slab(plum, x + 5, 10)); q.line(x + 5, y + 7, x + 14, y, tin) })
      for (const k of [0, 3]) beads(p, [x - 7, y + 17 + k], [x + 7, y + 17 + k], 2.5, tin, 2)
      before(p, q => { q.poly([[hx - 6, hy - 7], [hx - 11, hy - 13 + d], [hx - 2, hy - 9]], black) })
      // Head low and forward, mouth wide.
      before(p, q => { q.ellipse(hx - 4, hy - 1, 9, 8.6, black); q.poly([[hx - 10, hy - 3], [hx - 14, hy + 9], [hx - 4, hy + 10], [hx + 1, hy + 4]], black); q.line(hx - 9, hy - 5, hx - 12, hy + 5, sheen) })
      before(p, q => {
        q.poly([[hx + 1, hy + 2], [hx + 10, hy + 2], [hx + 8, hy + 10 + d], [hx + 1, hy + 8]], maw); q.rect(hx + 3, hy + 7 + d, 4, 2, hex('#d8656a'))
        q.poly([[hx - 2, hy + 5], [hx + 3, hy + 9 + d], [hx + 9, hy + 9 + d], [hx + 8, hy + 12 + d], [hx + 2, hy + 13 + d], [hx - 3, hy + 9]], pale)
        q.poly([[hx - 4, hy - 8], [hx + 3, hy - 9], [hx + 7, hy - 6], [hx + 8, hy - 3], [hx + 12, hy - 2], [hx + 12, hy + 3], [hx + 9, hy + 4], [hx + 5, hy + 3], [hx + 1, hy + 7], [hx - 4, hy + 6]], tan); q.poly([[hx + 6, hy], [hx + 12, hy], [hx + 12, hy + 4], [hx + 5, hy + 4]], pale); q.rect(hx + 10, hy - 3, 3, 3, INK)
        q.rect(hx + 9, hy + 4, 2, 3, WHITE); q.rect(hx + 9, hy + 7, 1, 2, WHITE); q.rect(hx + 6, hy + 4, 1, 2, WHITE); q.rect(hx + 4, hy + 4, 1, 1, WHITE); q.rect(hx + 7, hy + 6 + d, 1, 4, WHITE); q.rect(hx + 3, hy + 8 + d, 1, 2, WHITE)
        for (const [a, b] of [[-3, 0], [0, 3], [-3, 4], [-1, 1], [0, -8], [-2, -6]]) q.rect(hx + a, hy + b, 2, 1, fleck); for (const u of [7, 9]) q.rect(hx + u, hy + 2, 1, 1, fleck)
      })
      p.line(hx + 1, hy - 6, hx + 8, hy - 2, INK); p.line(hx + 1, hy - 5, hx + 7, hy - 2, INK); p.line(hx + 2, hy - 4, hx + 6, hy - 2, WHITE); p.line(hx + 2, hy - 3, hx + 5, hy - 1, WHITE)
      before(p, q => { q.poly([[hx - 8, hy - 2], [hx - 14, hy - 12 + d], [hx - 12, hy - 15 + d], [hx + 1, hy - 7]], tan); q.poly([[hx - 7, hy - 5], [hx - 11, hy - 12 + d], [hx - 2, hy - 7]], fleck) })
      before(p, q => { q.rect(x + 8, y - 3, 8, 3, tin); q.rect(x + 8, y - 1, 8, 1, hex('#55525e')) })
      for (const k of [6, 10]) beads(p, [x - 1, y + 5], [x + 9, y + 5], k + s, tin)
      before(p, q => { dark(q, [[x + 4, y + 5, 3.6], [x + 3 - s, y + 13, 3]]); limb(q, [[x + 3 - s, y + 14, 3.2], [x + 12 - s * 3, y + 20, 2.5]], tan); q.rect(x + 9 - s * 3, y + 16, 1, 6, tin); q.rect(x + 11 - s * 3, y + 17, 1, 6, tin); claw(q, x + 15 - s * 3, y + 20, 1, -1) })
      before(p, q => disc(q, x + 3, y + 1, 8.5))
      return
    }
    const cx = 33, e = back ? -1 : 1, y = 30 + d, hy = 19 + d
    if (!back) before(p, q => tail(q, [[cx + 5, y + 19, 2.4], [cx + 18, y + 23, 2.2], [cx + 24 + s, y + 15, 2], [cx + 21 + s * 2, y + 7, 1.6]]))
    for (const u of [-1, 1]) before(p, q => leg(q, cx + u * 6, y + 20, cx + u * 9, u * s > 0 ? 3 : 0, u, u * e > 0 ? 0.8 : 1))
    before(p, q => {
      q.poly([[cx - 11, y], [cx + 11, y], [cx + 11, y + 6], [cx + 6, y + 13], [cx + 9, y + 21], [cx, y + 25], [cx - 9, y + 21], [cx - 6, y + 13], [cx - 11, y + 6]], a => (a < cx - 6 ? sheen : black))
      if (!back) { q.poly([[cx - 9, y + 2], [cx, y + 5], [cx + 9, y + 2], [cx + 8, y + 9], [cx + 1, y + 13], [cx - 7, y + 10]], slab(plum, cx - 9, 18)); q.line(cx, y + 5, cx, y + 12, lit(plum, 0.5)); beads(q, [cx - 9, y + 2], [cx + 8, y + 2], 3, tin) } else { q.line(cx, y + 6, cx, y + 18, sheen); q.line(cx - 9, y + 6, cx + 8, y + 6, plum, 1); q.line(cx - 9, y + 7, cx + 8, y + 7, plum, 1) }
    })
    for (const k of [0, 4]) beads(p, [cx - 9, y + 17 + k], [cx + 8, y + 17 + k], 2.5, tin, 2)
    if (back) before(p, q => tail(q, [[cx, y + 21, 2.8], [cx - 8, y + 28, 2.4], [cx - 17, y + 24 + s, 2.2], [cx - 21 + s, y + 14, 2], [cx - 18 + s * 2, y + 7, 1.5]]))
    // Her left arm hangs; the right brings its claw up to be looked at.
    const gx = cx + e * 12
    before(p, q => { dark(q, [[gx, y + 3, 4.6], [gx + e * 4, y + 11, 3.2]]); limb(q, [[gx + e * 4, y + 12, 3.4], [gx + e * 3, y + 21 - s, 2.5]], lit(tan, 0.84)); for (const [u, v] of [[3, 12], [5, 15], [3, 17]]) q.rect(gx + e * u, y + v, 2, 1, fleck); bands(q, gx + e * 3, y + 22 - s, 3); claw(q, gx + e * 3, y + 25 - s, e, 1) })
    const ax = cx - e * 12
    const arm = () => before(p, q => { dark(q, [[ax, y + 5, 4], [ax - e * 3, y + 13, 3.2]]); if (back) { limb(q, [[ax - e * 3, y + 13, 3.4], [ax + e * 1, y + 20, 2.5]], tan); return } limb(q, [[ax - e * 3, y + 14, 3.6], [cx + e, y + 18 + s, 2.5]], tan); for (const [u, v] of [[-2, 13], [1, 15], [4, 14]]) q.rect(ax + e * u, y + v, 2, 1, fleck); for (const u of [-3, -1, 1]) { q.rect(cx + u, y + 15 + s, 1, 6, tin); q.rect(cx + u, y + 15 + s, 1, 2, WHITE) } claw(q, cx + 5, y + 17 + s, 1, -1) })
    arm(); for (const k of [3, 7]) { beads(p, [ax + e * 5, y + 7], [ax - e * 9, y + 6], k + 2 + s * 0.5, tin); beads(p, [gx - e * 3, y + 6], [gx + e * 6, y + 4], k + s * 0.5, tin) }
    before(p, q => disc(q, ax - e * 2, y + 1, 8.5))
    // The head: wide ears, one in the light and one in the dark.
    const ear = (u: number) => before(p, q => { const lightOne = u * e < 0 && !back; q.poly([[cx + u * 2, hy - 7], [cx + u * 10, hy - 11 + d * 0.5], [cx + u * 20, hy - 13 + d], [cx + u * 16, hy - 6 + d], [cx + u * 9, hy + 2]], lightOne ? tan : black); q.poly([[cx + u * 7, hy - 6], [cx + u * 17, hy - 11 + d], [cx + u * 13, hy - 6 + d], [cx + u * 9, hy - 2]], lightOne ? fleck : back ? black : hex('#4a3a44')) })
    ear(-1); ear(1)
    before(p, q => { q.ellipse(cx, hy, 13, 11.5, back ? (a, b) => ((a - cx) * 0.5 + (b - hy) < -7 ? sheen : black) : black); q.ellipse(cx, hy + 5, 12, 8.5, black); if (back) for (const [u, v] of [[-6, 0], [-2, 3], [2, -1], [5, 4]]) q.line(cx + u, hy + v, cx + u * 1.1, hy + v + 5, sheen) })
    if (back) return
    before(p, q => {
      q.poly([[cx - 10, hy - 4], [cx - 5, hy - 8], [cx + 2, hy - 9], [cx + 5, hy - 5], [cx + 9, hy - 3], [cx + 10, hy + 3], [cx + 7, hy + 9], [cx + 5, hy + 12 + d], [cx, hy + 14 + d], [cx - 5, hy + 12 + d], [cx - 7, hy + 9], [cx - 11, hy + 3]], a => (a > cx + 4 ? lit(tan, 0.62) : a < cx - 6 ? lit(tan, 1.15) : tan))
      q.poly([[cx - 6, hy + 5], [cx + 6, hy + 5], [cx + 4, hy + 11 + d], [cx, hy + 12 + d], [cx - 4, hy + 11 + d]], maw); q.poly([[cx - 7, hy + 3], [cx - 3, hy], [cx + 3, hy], [cx + 7, hy + 3], [cx + 6, hy + 6], [cx + 2, hy + 4], [cx - 2, hy + 4], [cx - 6, hy + 6]], a => (a > cx + 3 ? lit(pale, 0.72) : pale)); q.rect(cx - 2, hy, 4, 2, INK); q.rect(cx - 1, hy + 2, 2, 2, INK); q.rect(cx - 2, hy + 9 + d, 4, 2, hex('#d8656a'))
      for (const u of [-5, 4]) { q.rect(cx + u, hy + 5, 2, 3, WHITE); q.rect(cx + u + (u < 0 ? 1 : 0), hy + 8, 1, 3, WHITE) } for (const u of [-2, 1]) q.rect(cx + u, hy + 4, 1, 2, WHITE); for (const u of [-3, 2]) q.rect(cx + u, hy + 9 + d, 1, 3, WHITE)
      for (const [a, b] of [[-4, -7], [0, -8], [-2, -5], [-10, 1], [7, 1], [-9, 4], [6, 4], [-7, -5]]) q.rect(cx + a, hy + b, 2, 1, fleck); q.line(cx - 2, hy - 4, cx - 1, hy - 1, fleck); q.line(cx + 1, hy - 4, cx, hy - 1, fleck)
    })
    for (const u of [-1, 1]) { const a = cx - 0.5; p.line(a + u * 9, hy - 5, a + u * 2, hy - 2, INK, 1); p.line(a + u * 8, hy - 4, a + u * 2, hy - 1, INK, 1); p.line(a + u * 8, hy - 3, a + u * 3, hy - 1, WHITE); p.line(a + u * 8, hy - 2, a + u * 4, hy, WHITE); for (const k of [3, 4, 5, 6, 7]) p.rect(a + u * k, hy - (k > 5 ? 2 : 1), 1, 2, WHITE); p.line(a + u * 8, hy - 1, a + u * 4, hy + 1, fleck) }
  } },

  /** The girl with the goggles: two long brown braids, a straight fringe, blue lenses pushed up on it, a stitched navy collar over an olive jacket, and one eyebrow that doubts you. */
  braids: { w: 56, h: 72, body: 46, paint(p, view, step) {
    const s = legs(step), d = sink(step), foot = 69, side = view === 'side', back = view === 'back', brown = hex('#5a2f22'), deep = hex('#321a18'), gleam = hex('#94543a'), skin = hex('#f2cdb0'), blush = hex('#d09a80'), olive = hex('#6f7040'), moss = hex('#45472a'), khaki = hex('#98965c'), navy = hex('#33466a'), lens = hex('#4a63c8'), steel = hex('#9aa2b4'), brass = hex('#d2a544'), eye = hex('#5fb2dc')
    const cx = 28, hy = 22 + d, top = 37 + d
    const braid = (x: number, y: number, n: number, sway: number) => before(p, q => { for (let i = 0; i < n; i++) { const u = x + Math.round(sway * (i / n) ** 1.5), v = y + i * 4; q.ellipse(u, v, 2.9, 2.5, brown); q.line(u - 2, v - 1, u, v + 1, gleam); q.line(u + 1, v - 1, u, v + 2, deep) } const u = x + sway, v = y + n * 4 - 2; q.rect(u - 2, v, 4, 2, brass); q.rect(u - 2, v, 1, 1, lit(brass, 1.5)); q.poly([[u - 2, v + 2], [u + 2, v + 2], [u + 3, v + 5], [u, v + 8], [u - 2, v + 5]], brown) })
    const boot = (x: number, lift: number, t: number) => before(p, q => { const f = foot - lift; q.rect(x - 3, 53 + d, 6, f - 53 - d, lit(hex('#4e4a44'), t)); q.rect(x - 3, f - 9, side ? 6 : 7, 9, lit(hex('#6b4630'), t)); q.rect(x - 3, f - 3, side ? 9 : 7, 3, lit(hex('#6b4630'), t)); q.rect(x - 3, f - 9, side ? 6 : 7, 1, lit(khaki, t)); q.rect(x - 3, f, side ? 9 : 7, 1, lit(deep, t)) })
    const sleeve = (x: number, y: number, u: number, v: number, t: number) => before(p, q => { limb(q, [[x, y, 3.8], [(x + u) / 2 - (side ? 2 : 0), (y + v) / 2, 3.3], [u, v - 2, 2.8]], lit(olive, t)); q.rect(u - 3, v - 3, 6, 2, lit(khaki, t)); q.ellipse(u, v + 1, 2.3, 2.3, lit(skin, t)) })
    const stitched = (q: Pixels, at: Pt[], seams: Pt[]) => { q.poly(at, (_, b) => (b < top ? lit(navy, 1.35) : b > top + 4 ? lit(navy, 0.7) : navy)); for (const [x, y] of seams) q.rect(x, y, 1, 2, steel) }
    if (side) {
      const x = 27
      boot(x + 1 + s * 4, s < 0 ? 0 : s ? 1 : 0, 0.7); sleeve(x + 2, top + 5, x + 4 + s * 4, top + 19, 0.7); boot(x - 1 - s * 4, s < 0 ? 1 : 0, 1)
      before(p, q => { q.poly([[x - 6, top + 1], [x + 6, top + 1], [x + 7, top + 11], [x + 9, top + 23], [x - 8 - d, top + 23], [x - 6, top + 11]], slab(olive, x - 8, 17)); q.rect(x - 6, top + 12, 13, 2, moss); q.rect(x + 5, top + 12, 2, 2, brass); q.line(x + 7, top + 14, x + 8, top + 22, khaki); q.line(x - 7, top + 21, x + 8, top + 21, moss) })
      sleeve(x - 1, top + 6, x - s * 4, top + 20, 1)
      before(p, q => stitched(q, [[x - 9, top + 2], [x - 7, top - 4], [x + 4, top - 3], [x + 7, top + 1], [x + 6, top + 5], [x - 7, top + 6]], [[x - 6, top + 2], [x - 3, top + 3], [x, top + 3], [x + 3, top + 2]]))
      before(p, q => { q.ellipse(x - 1, hy - 1, 11.5, 12, (a, b) => { const t = (a - x) * 0.5 + b - hy; return t < -10 && (a + b) % 4 < 2 ? gleam : t > 8 ? deep : brown }); q.poly([[x - 12, hy], [x - 9, hy + 13], [x + 1, hy + 13], [x + 2, hy]], brown); for (const u of [-9, -5]) q.line(x + u, hy - 3, x + u + 1, hy + 10, deep) })
      before(p, q => { q.poly([[x, hy - 6], [x + 9, hy - 7], [x + 10, hy - 1], [x + 12, hy + 3], [x + 10, hy + 4], [x + 10, hy + 7], [x + 8, hy + 11], [x + 3, hy + 11], [x - 1, hy + 6]], (a, b) => (a < x + 3 || b > hy + 9 ? blush : skin)) })
      p.poly([[x - 2, hy - 10], [x + 8, hy - 10], [x + 11, hy - 3], [x + 7, hy - 3], [x + 2, hy - 2], [x, hy + 3], [x - 3, hy + 3]], brown); for (const u of [3, 6, 8]) p.line(x + u - 1, hy - 8, x + u, hy - 4, u === 6 ? gleam : deep)
      p.rect(x + 7, hy, 3, 3, WHITE); p.rect(x + 8, hy, 2, 3, eye); p.rect(x + 9, hy + 1, 1, 1, INK); p.line(x + 6, hy - 1, x + 9, hy - 1, INK); p.rect(x + 8, hy + 7, 3, 1, hex('#a8503e')); p.rect(x + 6, hy + 5, 2, 1, hex('#eaae98'))
      before(p, q => { q.line(x - 12, hy - 5, x + 4, hy - 9, moss, 1); q.line(x - 12, hy - 4, x + 4, hy - 8, steel, 1); q.poly([[x + 3, hy - 11], [x + 9, hy - 12], [x + 13, hy - 10], [x + 12, hy - 5], [x + 5, hy - 5]], steel); q.poly([[x + 6, hy - 11], [x + 11, hy - 11], [x + 11, hy - 6], [x + 7, hy - 6]], lens); q.rect(x + 7, hy - 10, 2, 2, hex('#c4d4ff')) })
      braid(x + 1, hy + 4, 7, -s * 3)
      return
    }
    const e = back ? -1 : 1
    for (const u of [-1, 1]) boot(cx + u * 5, u * s > 0 ? 3 : 0, u > 0 ? 0.8 : 1)
    for (const u of [-1, 1]) sleeve(cx + u * 11, top + 6, cx + u * 16, top + 20 + u * s * 1.5, u > 0 ? 0.84 : 1)
    before(p, q => {
      q.poly([[cx - 9, top + 1], [cx + 9, top + 1], [cx + 8, top + 11], [cx + 11, top + 23], [cx - 11, top + 23], [cx - 8, top + 11]], slab(olive, cx - 11, 22)); q.rect(cx - 8, top + 12, 16, 2, moss); q.line(cx - 10, top + 21, cx + 9, top + 21, moss)
      if (!back) { q.line(cx, top + 4, cx, top + 22, moss); q.line(cx - 2, top + 4, cx - 2, top + 11, khaki); q.rect(cx - 1, top + 12, 3, 2, brass); for (const u of [-7, 4]) { q.rect(cx + u, top + 15, 4, 4, khaki); q.rect(cx + u, top + 15, 4, 1, moss) } q.poly([[cx - 4, top], [cx + 4, top], [cx, top + 7]], hex('#8d9270')); q.poly([[cx - 2, top - 3], [cx + 2, top - 3], [cx, top + 4]], blush) } else q.line(cx, top + 14, cx, top + 22, moss)
    })
    if (back) before(p, q => stitched(q, [[cx - 17, top + 4], [cx - 14, top - 3], [cx + 14, top - 3], [cx + 17, top + 4], [cx + 13, top + 8], [cx - 13, top + 8]], [-13, 12, -9, -5, -1, 3, 7].map(u => [cx + u, top + 5] as Pt)))
    else for (const u of [-1, 1]) before(p, q => stitched(q, [[cx + u * 17, top + 4], [cx + u * 14, top - 3], [cx + u * 4, top - 4], [cx + u * 3, top + 3], [cx + u * 9, top + 7], [cx + u * 16, top + 7]], [[cx + u * 14, top + 2], [cx + u * 7, top + 3], [cx + u * 5, top + 2]]))
    before(p, q => { q.ellipse(cx, hy - 1, 12.5, 12.5, (a, b) => { const t = (a - cx) * 0.5 + b - hy; return t < -10 && (a + b) % 4 < 2 ? gleam : t > 9 ? deep : brown }); q.poly([[cx - 12, hy], [cx - 10, hy + 11], [cx + 10, hy + 11], [cx + 12, hy]], brown) })
    if (back) {
      // A parting down the middle, and a strap about it all.
      p.line(cx, hy - 12, cx, hy + 10, gleam); for (const u of [-8, -4, 4, 8]) p.line(cx + u * 0.5, hy - 8, cx + u, hy + 9, deep)
      before(p, q => { q.rect(cx - 12, hy - 7, 24, 3, moss); q.rect(cx - 12, hy - 7, 24, 1, steel); q.rect(cx - 2, hy - 8, 4, 5, steel); q.rect(cx - 1, hy - 7, 2, 3, moss) })
      for (const u of [-1, 1]) braid(cx + u * 11, hy + 9, 4, u * (1 + d))
      return
    }
    before(p, q => q.poly([[cx - 8, hy - 7], [cx + 8, hy - 7], [cx + 9, hy + 2], [cx + 6, hy + 8], [cx + 2, hy + 12], [cx - 2, hy + 12], [cx - 6, hy + 8], [cx - 9, hy + 2]], a => (a > cx + 5 ? blush : skin)))
    // The fringe.
    p.poly([[cx - 9, hy - 9], [cx + 9, hy - 9], [cx + 10, hy + 1], [cx + 8, hy - 2], [cx - 8, hy - 2], [cx - 10, hy + 1]], brown); for (const u of [-7, -4, -1, 2, 5, 7]) { p.line(cx + u, hy - 8, cx + u, hy - 3, u % 2 ? deep : gleam); if (u % 2) p.rect(cx + u, hy - 2, 2, 1, brown) }
    for (const u of [-1, 1]) { const a = u < 0 ? cx - 7 : cx + 3; p.rect(a, hy + 2, 4, 3, WHITE); p.rect(a + 1, hy + 2, 2, 3, eye); p.rect(a + 1, hy + 3, 1, 1, INK); p.rect(a + 2, hy + 2, 1, 1, hex('#d8f4ff')); p.rect(a, hy + 1, 4, 1, INK); p.set(u < 0 ? a - 1 : a + 4, hy + 2, INK); if (u < 0) p.line(a, hy - 1, a + 3, hy, deep); else p.line(a, hy, a + 4, hy - 2, deep) }
    p.rect(cx, hy + 5, 1, 2, blush); p.rect(cx - 1, hy + 7, 2, 1, blush); p.rect(cx - 2, hy + 9, 5, 1, hex('#a8503e')); p.set(cx + 3, hy + 8, hex('#a8503e')); p.rect(cx - 1, hy + 10, 2, 1, hex('#d98a78')); p.rect(cx - 7, hy + 6, 2, 1, hex('#eaae98')); p.rect(cx + 5, hy + 6, 2, 1, hex('#d98f7c'))
    before(p, q => { q.rect(cx - 12, hy - 8, 24, 2, moss); for (const u of [-1, 1]) { q.ellipse(cx + u * 6, hy - 8, 5.6, 4.4, steel); q.ellipse(cx + u * 6, hy - 8, 4.2, 3.2, lens); q.ellipse(cx + u * 6, hy - 6.6, 3, 1.4, hex('#2c3c8c')); const g = step === 2 ? 1 : 0; q.rect(cx + u * 6 - 3 + g, hy - 10, 2 + g, 2, hex('#c4d4ff')) } q.rect(cx - 1, hy - 9, 2, 2, steel) })
    for (const u of [-1, 1]) braid(cx + u * 10, hy + 6, 6, u * 1 + e * s * 2)
  } },

  /** A horse the forest made in a hurry: twisted planks with green light between them, a mane that is one great lime leaf on thorny ribs, a tail of briars, a burning green eye. */
  timbermare: { w: 92, h: 78, body: 40, glow: 0.1, paint(p, view, step) {
    const s = legs(step), d = sink(step), foot = 75, side = view === 'side', back = view === 'back'
    const core: Fill = (x, y) => ((Math.floor(x / 2) * 3 + Math.floor(y / 2) * 5 + step) % 7 < 2 ? GLARE : (x + y) % 5 < 1 ? GRASS : LIME)
    const hoof = (q: Pixels, x: number, y: number, t: number) => { q.poly([[x - 4, y - 4], [x + 3, y - 4], [x + 5, y + 1], [x - 5, y + 1]], lit(hex('#3b2b2c'), t)); q.rect(x - 3, y - 4, 2, 2, lit(BARK, t)); for (const u of [-5, 4]) q.line(x + u, y - 5, x + u * 0.5, y - 2, lit(hex('#3b2b2c'), t)) }
    if (side) {
      const y = 38 + d
      const slit = (a: Pt, b: Pt) => { const n = Math.hypot(b[0] - a[0], b[1] - a[1]), u = (-(b[1] - a[1]) / n) * 1.7, v = ((b[0] - a[0]) / n) * 1.7, m: Pt = [a[0] * 0.6 + b[0] * 0.4, a[1] * 0.6 + b[1] * 0.4]; before(p, q => q.poly([a, [m[0] + u, m[1] + v], b, [m[0] - u, m[1] - v]], (x, y) => (Math.hypot(x - m[0], y - m[1]) < n * 0.3 ? GLARE : LIME))) }
      const hind = (x: number, f: number, lift: number, t: number) => { const b = foot - lift; strip(p, [[x, y + 2, 7], [x - 4 + (f - x) * 0.3, y + 15, 4.6]], lit(BARK, t)); before(p, q => q.ellipse(x - 5 + (f - x) * 0.35, y + 17, 2.4, 2.4, LIME)); strip(p, [[x - 5 + (f - x) * 0.35, y + 18, 3.6], [f - 1, b - 5, 2.8]], lit(BARK, t * 0.92), [[x - 6 + (f - x) * 0.35, y + 17], [-5, -2]]); before(p, q => hoof(q, f, b, t)) }
      const fore = (x: number, f: number, lift: number, t: number) => { const b = foot - lift, k: Pt = [(x + f) / 2 + 2 + lift, y + 18 - lift * 0.5]; strip(p, [[x, y + 4, 5.4], [k[0], k[1], 3.6]], lit(mix(BARK, SUNLIT, 0.4), t)); before(p, q => q.ellipse(k[0], k[1] + 1, 2.2, 2.2, LIME)); strip(p, [[k[0], k[1] + 3, 3.2], [f, b - 5, 2.7]], lit(mix(BARK, SUNLIT, 0.3), t), [[k[0] + 1, k[1]], [5, -1]]); before(p, q => hoof(q, f, b, t)) }
      // Briars for a tail.
      for (const [i, [u, v]] of ([[-4, -14], [1, -17], [7, -18], [11, -13]] as Pt[]).entries()) { const w = s * (i % 2 ? 1.5 : -1); before(p, q => { taper(q, [[20, y - 4, 1.8], [10, y + 2, 1.7], [5, y - 6, 1.4], [8 + u * 0.5 + w, y - 15, 1.1], [10 + u + w * 1.5, y - 10 + v * 0.8, 0.7]], i % 2 ? PITH : hex('#7a4a34')); for (const [a, b] of [[8 + u * 0.5 + w + 2, y - 16], [4, y - 9], [9 + u * 0.8 + w - 2, y - 20]]) q.rect(a, b, 1, 1, SUNLIT) }) }
      hind(27, 30 - s * 7, s < 0 ? 3 : 0, 0.66); fore(54, 56 + s * 8, s > 0 ? 4 : 0, 0.66)
      mane(p, [[34, y - 9], [41, y - 12], [48, y - 15], [55, y - 18], [61, y - 18], [66, y - 15]], [[24 - s, y - 22 + d], [34 - s, y - 31], [47, y - 36 + d], [60 + s, y - 34], [72 + s, y - 28 + d], [79 + s, y - 18]], [[38, y - 21], [46, y - 27], [55, y - 27], [62, y - 25], [47, y - 21]])
      before(p, q => { q.ellipse(27, y + 1, 10.5, 10, core); q.ellipse(42, y + 1, 14, 9.5, core); q.ellipse(54, y, 9.5, 11, core); q.poly([[44, y - 8], [56, y - 17], [68, y - 15], [68, y - 4], [60, y + 8]], core) })
      // The planks that make the body.
      strip(p, [[21, y + 6, 2], [30, y + 10, 2], [42, y + 10, 1.8], [51, y + 9, 1.4]], PITH); strip(p, [[33, y, 1.2], [40, y + 4, 1.7], [48, y + 3, 1.3]], BARK); strip(p, [[18, y - 2, 2.6], [26, y - 8, 3], [36, y - 8, 2.8], [45, y - 10, 2]], BARK, [[28, y - 9], [-6, -5]]); strip(p, [[32, y - 4, 1.4], [41, y - 3, 1.7], [47, y - 5, 1.3]], hex('#7d5238'), [[38, y - 5], [-5, -3]])
      strip(p, [[46, y - 7, 2.6], [55, y - 14, 3], [65, y - 15, 2.6]], BARK, [[50, y - 12], [-5, -5]]); strip(p, [[50, y - 2, 2.6], [58, y - 8, 2.8], [66, y - 9, 2.4]], hex('#7d5238'), [[56, y - 8], [-3, -5]]); strip(p, [[57, y + 5, 2.8], [62, y - 1, 2.6], [67, y - 4, 2]], SUNLIT)
      hind(24, 20 + s * 7, s > 0 ? 3 : 0, 1); fore(51, 50 - s * 8, s < 0 ? 4 : 0, 1); slit([27, y - 1], [24 + s, y + 11]); slit([22, y + 3], [20 + s, y + 12]); slit([33, y + 1], [44, y + 1]); slit([34, y + 7], [43, y + 7]); slit([30, y - 5], [41, y - 7]); slit([57, y - 11], [64, y - 13])
      before(p, q => { limb(q, [[49, y - 4, 4.6], [52, y + 5, 4.4]], hex('#74503c')); for (const u of [-2, 0, 2]) q.line(50 + u, y - 7, 52 + u, y + 8, PITH) }); sprig(p, 40, y - 7); sprig(p, 30, y + 3, GRASS); sprig(p, 45, y + 6); sprig(p, 22, y - 5, LIME); sprig(p, 58, y - 3, GRASS)
      // The ruff of leaves, then the long face hung low before it.
      for (const [u, v] of [[61, -17], [65, -18], [60, -12], [64, -11], [68, -16], [62, -7]]) before(p, q => q.poly([[u - 3, y + v - 2], [u + 2, y + v - 3], [u + 1, y + v + 5], [u - 2, y + v + 3]], (_, b) => (b < y + v ? hex('#6fa04c') : LEAF)))
      const X = (u: number) => 66 + u, Y = (v: number) => y - 15 + v
      before(p, q => { q.poly([[X(0), Y(0)], [X(10), Y(-1)], [X(15), Y(8)], [X(19), Y(21)], [X(17), Y(26)], [X(10), Y(26)], [X(7), Y(16)], [X(0), Y(10)]], core) })
      strip(p, [[X(2), Y(9), 3], [X(6), Y(13), 2.8], [X(9), Y(19), 1.8]], hex('#7d5238'), [[X(1), Y(10)], [-5, 3]]); strip(p, [[X(8), Y(23), 1.4], [X(13), Y(27 + d), 1.6]], BARK)
      strip(p, [[X(5), Y(1), 3.4], [X(11), Y(5), 3.2], [X(15), Y(13), 3], [X(18), Y(22), 2.8]], SUNLIT, [[X(12), Y(3)], [7, -2]]); strip(p, [[X(12), Y(18), 2], [X(15), Y(23), 2.4]], lit(SUNLIT, 0.8))
      strip(p, [[X(6), Y(-1), 2.6], [X(12), Y(-5 + d), 1.9], [X(18), Y(-8 + d), 0.6]], SUNLIT); strip(p, [[X(1), Y(-1), 2.6], [X(3), Y(-7 + d), 1.9], [X(7), Y(-12 + d), 0.6]], BARK)
      before(p, q => { q.ellipse(X(8.5), Y(9.5), 3.6, 3.6, LEAF); q.ellipse(X(8.5), Y(9.5), 2.5, 2.5, GLARE); q.rect(X(8), Y(9), 1, 1, WHITE) }); p.rect(X(18), Y(21), 2, 2, LIME); p.line(X(12), Y(25), X(18), Y(26), LIME)
      return
    }
    const cx = 46, y = 40 + d
    const post = (u: number, lift: number, t: number, w: number) => { const b = foot - lift, x = cx + u; strip(p, [[x, y + 2, w], [x + Math.sign(u) * 2, y + 17 - lift, w * 0.68]], lit(back ? BARK : mix(BARK, SUNLIT, 0.35), t)); before(p, q => q.ellipse(x + Math.sign(u) * 2, y + 18 - lift, 2.4, 2, LIME)); strip(p, [[x + Math.sign(u) * 2, y + 20 - lift, 3], [x + Math.sign(u), b - 5, 2.8]], lit(BARK, t), [[x + Math.sign(u) * 3, y + 19 - lift], [Math.sign(u) * 5, -2]]); before(p, q => hoof(q, x + Math.sign(u), b, t)) }
    const fan = (top: number) => mane(p, [[cx - 6, top + 3], [cx - 4, top], [cx - 1, top - 2], [cx + 2, top - 2], [cx + 4, top], [cx + 6, top + 3]], [[cx - 25 - s, top - 3 + d], [cx - 19 - s, top - 15], [cx - 7, top - 23 + d], [cx + 8, top - 23 + d], [cx + 19 + s, top - 15], [cx + 25 + s, top - 3 + d]], [[cx - 14, top - 8], [cx - 6, top - 14], [cx + 4, top - 11], [cx + 11, top - 9]])
    if (back) {
      for (const u of [-1, 1]) post(u * 7, 0, 0.6, 4)
      fan(y - 15); before(p, q => { q.ellipse(cx, y - 14, 6, 7, core) }); strip(p, [[cx - 4, y - 8, 2.6], [cx - 2, y - 20, 2.4]], BARK); strip(p, [[cx + 4, y - 8, 2.6], [cx + 2, y - 20, 2.4]], hex('#7d5238')); for (const u of [-1, 1]) strip(p, [[cx + u * 4, y - 21, 2.2], [cx + u * 8, y - 27 + d, 0.7]], BARK)
      before(p, q => q.ellipse(cx, y - 1, 15, 13, core))
      for (const u of [-1, 1]) { strip(p, [[cx + u * 2, y - 12, 2.4], [cx + u * 9, y - 9, 3], [cx + u * 14, y - 1, 2.6]], u < 0 ? BARK : hex('#5d3d2c'), [[cx + u * 9, y - 10], [u * 5, -6]]); strip(p, [[cx + u * 3, y - 6, 2.2], [cx + u * 7, y - 2, 2.4], [cx + u * 8, y + 7, 2.4]], hex('#7d5238')) }
      for (const u of [-1, 1]) { post(u * 10, u * s > 0 ? 4 : 0, u > 0 ? 0.82 : 1, 6); before(p, q => taper(q, [[cx + u * 9, y, 0.5], [cx + u * 12, y + 5, 1.5], [cx + u * 12, y + 12, 0.5]], GLARE)) }
      for (const [i, u] of [-7, -2, 3, 8].entries()) before(p, q => { const w = s * (i % 2 ? 2 : -1.5); taper(q, [[cx, y - 8, 2], [cx + u * 0.5, y + 2, 1.6], [cx + u + w, y + 13, 1.3], [cx + u * 1.5 + w * 1.5, y + 23 - (i % 2) * 3, 0.7]], i % 2 ? PITH : hex('#7a4a34')); for (const v of [4, 11, 17]) q.rect(cx + u * (0.5 + v / 24) + w * 0.6 + (i % 2 ? 2 : -2), y + v, 1, 1, SUNLIT) })
      sprig(p, cx - 11, y - 6); sprig(p, cx + 8, y - 4, GRASS); sprig(p, cx - 3, y - 13, LIME); return
    }
    for (const u of [-1, 1]) post(u * 11, u * s < 0 ? 3 : 0, 0.6, 5); fan(y - 15)
    before(p, q => { q.ellipse(cx, y - 1, 14, 13, core); q.ellipse(cx, y - 12, 8, 9, core) })
    for (const u of [-1, 1]) { strip(p, [[cx + u * 7, y - 16, 2.4], [cx + u * 11, y - 8, 3], [cx + u * 14, y, 2.6]], u < 0 ? BARK : hex('#5d3d2c'), [[cx + u * 11, y - 9], [u * 6, -5]]); strip(p, [[cx + u * 13, y + 3, 2.4], [cx + u * 7, y + 9, 2.6], [cx + u, y + 11, 2]], PITH) }
    for (const u of [-1, 1]) { post(u * 9, u * s > 0 ? 4 : 0, u > 0 ? 0.84 : 1, 4); before(p, q => taper(q, [[cx + u * 9, y + 3, 0.5], [cx + u * 10, y + 8, 1.4], [cx + u * 10, y + 13, 0.5]], GLARE)) }
    for (const [u, v] of [[-9, -17], [9, -17], [-10, -11], [10, -11], [-5, -21], [5, -21]]) before(p, q => q.poly([[cx + u - 3, y + v - 2], [cx + u + 3, y + v - 2], [cx + u + u * 0.3, y + v + 6]], (_, b) => (b < y + v ? hex('#6fa04c') : LEAF)))
    const hy = y - 14
    for (const u of [-1, 1]) strip(p, [[cx + u * 5, hy - 3, 2.8], [cx + u * 9, hy - 9 + d, 2], [cx + u * 12, hy - 14 + d, 0.6]], u < 0 ? SUNLIT : lit(SUNLIT, 0.8))
    before(p, q => q.poly([[cx - 8, hy - 3], [cx + 8, hy - 3], [cx + 8, hy + 7], [cx + 5, hy + 21], [cx + 4, hy + 26 + d], [cx - 4, hy + 26 + d], [cx - 5, hy + 21], [cx - 8, hy + 7]], core))
    strip(p, [[cx - 4, hy + 25 + d, 1.6], [cx + 4, hy + 25 + d, 1.6]], BARK)
    for (const u of [-1, 1]) { const c = u < 0 ? SUNLIT : lit(SUNLIT, 0.8); strip(p, [[cx + u * 7, hy + 10, 2.4], [cx + u * 5, hy + 17, 2]], lit(c, 0.8), [[cx + u * 7, hy + 10], [u * 6, 3]]); strip(p, [[cx + u * 6, hy - 1, 3], [cx + u * 2.5, hy + 5, 2.6], [cx + u * 2.5, hy + 13, 2.6], [cx + u * 3, hy + 21, 2.8]], c, [[cx + u * 6, hy - 1], [u * 6, -3]]) }
    for (const u of [-1, 1]) { before(p, q => { q.ellipse(cx + u * 6.5, hy + 6, 3.2, 3.2, LEAF); q.ellipse(cx + u * 6.5, hy + 6, 2.2, 2.2, GLARE) }); p.rect(cx + u * 6 - 0.5, hy + 5, 1, 1, WHITE); p.rect(cx + (u < 0 ? -4 : 2), hy + 20, 2, 2, GLARE) }
    sprig(p, cx - 13, y - 2); sprig(p, cx + 11, y - 1, GRASS)
  }, spark(p, view, step) {
    // Green breath, and a shred of leaf that got loose.
    if (view === 'back') return
    const at: Pt[] = view === 'side' ? [[86, 50], [88, 54], [84, 55]] : [[38, 54], [53, 54], [45, 56]]
    at.forEach(([x, y], i) => { if ((i + step) % 2) p.rect(x, y + step, 2, 1, GLARE) })
  } },

  /** A starved giant the color of chalk, on its way out of the world: a crest like a broken fan, jaws gaping on a red tongue, one long arm planted, and the rest of it coming apart in rose lightning. */
  calciderm: { w: 108, h: 84, body: 40, paint(p, view, step) {
    const s = legs(step), d = sink(step), foot = 81, side = view === 'side', back = view === 'back', maw = hex('#4c1a20'), red = hex('#cf2f38')
    const arm = (q: Pixels, at: Bead[], t = 1) => { limb(q, at, lit(BONE, t), lit(MARROW, t), lit(DUST, t)); at.slice(1, 2).forEach(([x, y]) => q.rect(x - 2, y - 1, 2, 1, lit(TAN, t))); for (let i = 0; i + 1 < at.length; i++) { const [a, b] = at[i], [u, v] = at[i + 1]; q.line(a + (u - a) * 0.25 + 1, b + (v - b) * 0.25, a + (u - a) * 0.7 + 1, b + (v - b) * 0.7, lit(DUST, t)) } }
    const hand = (q: Pixels, x: number, y: number, t = 1) => { q.ellipse(x, y - 2, 4.4, 2.8, lit(BONE, t)); for (const u of [-5, -2, 1, 4]) { q.rect(x + u, y - 2, 2, 3, lit(u < 0 ? MARROW : BONE, t)); q.rect(x + u + (u > 0 ? 1 : 0), y, 1, 1, lit(TAN, t)) } }
    const spine = (q: Pixels, x: number, y: number, u: number, v: number, w = 2.4) => { const n = Math.hypot(u, v), a = (-v / n) * w, b = (u / n) * w; q.poly([[x - a, y - b], [x + a, y + b], [x + u, y + v]], TAN); q.line(x, y, x + u * 0.8, y + v * 0.8, BONE) }
    if (side) {
      const y = 38 + d
      // The far arm thrown back, and the tail.
      before(p, q => { arm(q, [[62, y - 7, 4.4], [47, y - 20, 3.4], [33 - s * 2, y - 16 - s, 3]], 0.82) })
      before(p, q => { limb(q, [[33, y + 4, 3.4], [22, y + 1, 2.4], [17 - s, y - 7, 1.8], [20 - s * 2, y - 15, 0.8]], lit(BONE, 0.86), MARROW, DUST) })
      before(p, q => arm(q, [[40, y + 8, 6], [50 + s * 4, y + 18, 3.8], [45 + s * 6, y + 28, 2.8]], 0.78))
      before(p, q => {
        taper(q, [[36, y + 5, 9], [50, y + 2, 9], [63, y - 4, 11], [72, y - 10, 7]], chalk(54, y, 24, 14))
        for (let i = 0; i < 4; i++) q.line(50 + i * 4, y - 1 - i, 48 + i * 4, y + 7 - i, DUST); q.line(40, y - 3, 58, y - 9, MARROW); q.line(44, y + 9, 52, y + 10, TAN)
        for (const [a, b, u, v] of [[35, -4, -4, -4], [43, -6, -4, -4], [51, -8, -4, -5]]) spine(q, a, y + b, u, v, 2)
      })
      before(p, q => arm(q, [[35, y + 7, 7.6], [33 - s * 3, y + 19, 4.4], [25 - s * 6, y + 25, 3]]))
      // The shoulder bristles.
      before(p, q => { for (const [a, b, u, v] of [[60, -13, -8, -6], [65, -15, -5, -10], [70, -16, -1, -10]]) spine(q, a, y + b, u, v) })
      before(p, q => { arm(q, [[64, y - 3, 7], [70 + s, y + 14, 4.2], [72 + s * 5, foot - 10, 3.2], [72 + s * 5, foot - 3, 2.8]]); hand(q, 74 + s * 5, foot) })
      const X = (u: number) => 76 + u, Y = (v: number) => y - 16 + v
      before(p, q => { const f: Pt[] = [[-3, 2], [-13, -6], [-8, -7], [-10, -15], [-3, -11], [1, -19 + d], [5, -10], [9, -15 + d], [9, -3]]; q.poly(f.map(([a, b]) => [X(a), Y(b)] as Pt), (a, b) => ((a * 2 + b) % 7 < 2 ? DUST : BONE)); for (const [a, b] of [[-12, -6], [-9, -14], [1, -17 + d], [8, -13 + d]]) q.line(X(2), Y(0), X(a), Y(b), TAN) })
      before(p, q => {
        // Both jaws, and everything in between.
        q.poly([[X(2), Y(3)], [X(25), Y(-1)], [X(20), Y(16 + d)], [X(4), Y(14)]], maw)
        taper(q, [[X(7), Y(12), 2], [X(14), Y(9), 2], [X(20), Y(9 + s), 1.5], [X(25), Y(13 + s), 0.9], [X(28), Y(12 + s), 0.6]], red)
        q.poly([[X(-2), Y(4)], [X(5), Y(12)], [X(12), Y(16 + d)], [X(21), Y(16 + d * 2)], [X(22), Y(20 + d * 2)], [X(10), Y(21 + d)], [X(1), Y(15)], [X(-5), Y(8)]], BONE); q.line(X(2), Y(14), X(12), Y(20 + d), DUST)
        q.poly([[X(-5), Y(2)], [X(-2), Y(-5)], [X(6), Y(-7)], [X(14), Y(-5)], [X(25), Y(-5)], [X(28), Y(-2)], [X(26), Y(2)], [X(14), Y(3)], [X(7), Y(5)], [X(1), Y(9)]], chalk(X(10), Y(-1), 16, 7)); q.line(X(12), Y(-3), X(25), Y(-3), MARROW); q.rect(X(25), Y(-4), 2, 1, TAN); q.line(X(-1), Y(5), X(5), Y(1), DUST)
        for (const [a, l] of [[24, 5], [21, 3], [18, 4], [15, 3], [12, 3], [9, 2]]) fang(q, X(a), Y(2), l); for (const [a, l] of [[20, -5], [17, -3], [14, -4], [11, -3]]) fang(q, X(a), Y(15 + d), l)
        q.ellipse(X(8), Y(-2), 3.2, 2.8, TAN); q.rect(X(7), Y(-3), 3, 2, hex('#ffe9a0')); q.rect(X(9), Y(-3), 1, 2, INK); q.line(X(4), Y(-6), X(12), Y(-4), MARROW)
      })
      return
    }
    const cx = 54, e = back ? -1 : 1, y = 42 + d
    const planted = () => before(p, q => { const x = cx - e * (26 + s); arm(q, [[cx - e * 11, y - 7, 6.4], [cx - e * 24, y + 9, 4], [x, foot - 10, 3.2], [x, foot - 3, 2.8]]); hand(q, x, foot - (s < 0 ? 2 : 0)) })
    const flung = () => { const h: Pt = [cx + e * 31, y - 16 + s * 2]; before(p, q => arm(q, [[cx + e * 11, y - 7, 6], [cx + e * 24, y - 3 + s, 3.8], [h[0], h[1], 3]], 0.88)) }
    const hind = (u: number, t: number) => { const l = u * s > 0 ? 4 : 0, k: Pt = [cx + u * 12, y + 24 - l]; before(p, q => arm(q, [[cx + u * 6, y + 10, 6.4], [cx + u * 14, y + 17 - l, 4.2], [k[0], k[1], 3]], t)) }
    const tail = () => before(p, q => limb(q, [[cx, y + 12, 3.6], [cx - e * 4, y + 22, 2.8], [cx - e * (3 + s * 2), y + 29, 2], [cx + e * (3 - s * 3), y + 32, 0.9]], BONE, MARROW, DUST))
    hind(-1, back ? 1 : 0.8); hind(1, back ? 0.9 : 0.74)
    if (!back) flung()
    const body = () => before(p, q => {
      taper(q, [[cx, y + 10, 8], [cx, y + 2, 9], [cx, y - 7, 11]], chalk(cx, y - 2, 13, 17)); q.ellipse(cx, y - 7, 15, 8, chalk(cx, y - 4, 15, 12)); if (!back) q.ellipse(cx, y - 3, 10, 8, DUST)
      if (back) { for (let i = 0; i < 6; i++) spine(q, cx, y + 13 - i * 4, 0, -5, 2); for (const u of [-1, 1]) q.line(cx + u * 5, y - 8, cx + u * 8, y + 1, DUST) } else for (const u of [-1, 1]) { for (let i = 0; i < 4; i++) q.line(cx + u * 2, y - 1 + i * 3, cx + u * (8 - i * 0.6), y - 3 + i * 3, DUST); q.line(cx + u * 2, y - 4, cx + u * 9, y - 5, MARROW) }
    })
    const bristles = () => { for (const u of [-1, 1]) before(p, q => { for (const [a, b, c, f] of [[9, -13, 2, -9], [13, -11, 7, -8], [16, -8, 8, -3]]) spine(q, cx + u * a, y + b, u * c, f) }) }
    const hy = y - 17
    const crest = () => before(p, q => { const f: Pt[] = [[-8, 1], [-16, -5], [-10, -7], [-12, -15 + d], [-5, -12], [0, -22 + d], [5, -12], [12, -15 + d], [10, -7], [16, -5], [8, 1]]; q.poly(f.map(([a, b]) => [cx + a, hy + b] as Pt), a => (a % 5 < 1 ? DUST : BONE)); for (const [a, b] of [[-15, -5], [-11, -14 + d], [0, -20 + d], [11, -14 + d], [15, -5]]) q.line(cx + a * 0.3, hy, cx + a, hy + b, TAN) })
    if (back) {
      // The head is beyond the shoulders: a crest, and the nape.
      crest(); before(p, q => q.ellipse(cx, hy + 1, 8.5, 8, chalk(cx, hy, 9, 9))); flung(); planted(); body(); bristles(); tail(); return
    }
    planted(); bristles(); body(); crest()
    const g = d * 2
    before(p, q => {
      q.poly([[cx - 8, hy + 2], [cx + 8, hy + 2], [cx + 9, hy + 10 + g], [cx + 6, hy + 18 + g], [cx, hy + 22 + g], [cx - 6, hy + 18 + g], [cx - 9, hy + 10 + g]], BONE); q.poly([[cx - 6, hy + 3], [cx + 6, hy + 3], [cx + 5, hy + 16 + g], [cx, hy + 19 + g], [cx - 5, hy + 16 + g]], maw)
      taper(q, [[cx, hy + 11, 2.6], [cx + 1, hy + 17 + g, 2.3], [cx + 3 + s, hy + 22 + g, 1.6], [cx + 1 + s * 2, hy + 27 + g, 0.8]], red)
      q.poly([[cx - 10, hy - 3], [cx - 5, hy - 8], [cx + 5, hy - 8], [cx + 10, hy - 3], [cx + 8, hy + 3], [cx + 5, hy + 7], [cx - 5, hy + 7], [cx - 8, hy + 3]], chalk(cx, hy, 10, 8)); q.rect(cx - 3, hy + 3, 2, 1, TAN); q.rect(cx + 2, hy + 3, 2, 1, TAN); q.line(cx, hy - 6, cx, hy + 1, MARROW)
      for (const [u, l] of [[-5, 5], [-2, 3], [1, 3], [4, 5]]) fang(q, cx + u, hy + 7, l); for (const [u, l] of [[-5, -5], [-3, -3], [2, -3], [4, -5]]) fang(q, cx + u, hy + 17 + g, l)
      for (const u of [-1, 1]) { q.ellipse(cx + u * 6, hy - 2, 2.8, 2.5, TAN); q.rect(cx + (u < 0 ? -7 : 5), hy - 2, 2, 2, hex('#ffe9a0')); q.rect(cx + (u < 0 ? -6 : 5), hy - 1, 1, 1, INK); q.line(cx + u * 10 - 0.5, hy - 6, cx + u * 3 - 0.5, hy - 3, MARROW); q.line(cx + u * 9 - 0.5, hy - 4, cx + u * 3 - 0.5, hy - 2, TAN) }
    })
  }, spark(p, view, step) {
    const s = legs(step), d = sink(step)
    if (view === 'side') { const y = 38 + d; fade(p, [30 - s * 2, y - 16 - s], [-22, -4], step); fade(p, [25 - s * 6, y + 25], [-12, 15 - (s < 0 ? 4 : 0)], step + 1); fade(p, [45 + s * 6, y + 28], [-10, 12 - (s > 0 ? 3 : 0)], step + 2); return }
    const e = view === 'back' ? -1 : 1, y = 42 + d
    fade(p, [54 + e * 31, y - 16 + s * 2], [e * 17, -13], step); for (const u of [-1, 1]) fade(p, [54 + u * 12, y + 24 - (u * s > 0 ? 4 : 0)], [u * 5, 15], step + u + 1)
  } },
} satisfies Record<string, Beast>
