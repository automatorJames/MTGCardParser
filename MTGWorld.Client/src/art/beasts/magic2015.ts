import { type Fill, hex, lit, mix, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, INK, legs, sink, WHITE } from './tools.ts'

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
const tube = (q: Pixels, at: Pt[], wide: number, end: number, f: RGB, mark?: (t: number) => RGB | null) => {
  const c = curve(at), r = (t: number) => (wide + (end - wide) * t) / 2
  for (const [x, y, t] of c) dot(q, x, y, r(t), lit(mark?.(t) ?? f, 0.66))
  for (const [x, y, t] of c) dot(q, x - r(t) * 0.25, y - r(t) * 0.25, r(t) * 0.76, mark?.(t) ?? f)
  for (const [x, y, t] of c) if (r(t) > 1.6) dot(q, x - r(t) * 0.45, y - r(t) * 0.45, r(t) * 0.28, lit(mark?.(t) ?? f, 1.28))
}
/** A horn, a claw or a thorn: wide at the root, a point at the end. */
const spike = (q: Pixels, [x0, y0]: Pt, [x1, y1]: Pt, wide: number, f: Fill) => {
  const n = Math.hypot(x1 - x0, y1 - y0) || 1, u = (-(y1 - y0) / n) * wide / 2, v = ((x1 - x0) / n) * wide / 2
  q.poly([[x0 + u, y0 + v], [x1, y1], [x0 - u, y0 - v]], f); q.line(x0, y0, x1, y1, f)
}

/** Where a stroke of hair or a scratch falls on something rough: short ones, straight down, out of step with each other. */
const rough = (x: number, y: number, n = 9) => { x = Math.floor(x); y = Math.floor(y); return (x * 5 + Math.floor((y + ((x * 3) % 5)) / 4) * 7) % n < 2 }

/** A long narrow wing: a pale front edge along a curve, small feathers under it, and quills that end in teeth. */
const sail = (q: Pixels, at: Pt[], d0: Pt, d1: Pt, chord: number, f: RGB, edge: RGB, quills = 15) => {
  const dark = lit(f, 0.62), mid = lit(f, 0.82), pale = lit(f, 1.25)
  for (const [x, y, t] of curve(at)) {
    const k = t * quills, part = k - Math.floor(k), dx = d0[0] + (d1[0] - d0[0]) * t, dy = d0[1] + (d1[1] - d0[1]) * t, n = Math.hypot(dx, dy)
    const long = chord * (0.72 + 0.5 * Math.sin(t * 2.5)) * (t > 0.62 ? 1 - (t - 0.62) * 1.9 : 1) * (0.84 + 0.2 * part)
    for (let m = 0; m <= long; m += 0.4) { const u = m / chord; q.set(x + (dx / n) * m, y + (dy / n) * m, u < 0.17 ? edge : u < 0.42 ? (Math.floor(k * 1.7) % 2 ? mid : dark) : part < 0.3 ? dark : u > 0.85 ? pale : f) }
  }
}

/** The shading of something round, to look up a pixel at a time. */
const round = (f: RGB, cx: number, cy: number, rx: number, ry: number) => ball(f, cx, cy, rx, ry) as (x: number, y: number) => RGB

/** A wasp no bigger than a hand, for the swarm about its queen. */
const wasp = (q: Pixels, x: number, y: number, dir: number, up: boolean) => {
  const gold = hex('#d89a24'), dark = hex('#3a2410'), veil = hex('#e8cf86')
  x = Math.round(x); y = Math.round(y)
  q.line(x - dir, y - 1, x - dir * 4, y - (up ? 5 : 2), veil, 2); q.line(x, y - 1, x + dir * 2, y - (up ? 5 : 3), veil)
  q.rect(x - 1, y - 1, 3, 3, dark); q.rect(x + dir * 2, y - 1, 2, 2, hex('#c8401c'))
  q.rect(x - dir * 2, y, 2, 3, gold); q.rect(x - dir * 3, y + 2, 2, 2, dark); q.rect(x - dir * 4, y + 3, 2, 2, gold); q.set(x - dir * 5, y + 5, dark)
  q.set(x, y + 3, dark); q.set(x + dir * 2, y + 2, dark)
}

export const MAGIC2015 = {
  /** Half a white heron, half a slim pale horse, banking over the roofs: a long thin neck, a black dagger of a beak, a dark harness, very long narrow brown wings, one up and one down, and hooves that dangle. */
  hushwingGryff: { w: 112, h: 78, body: 36, flies: true, paint(p, view, step) {
    const b = [0, 1, 0, -1][step % 4], s = legs(step), d = b
    const coat = hex('#d9c3a0'), cream = hex('#f6ecd8'), wing = hex('#b08a62'), edge = hex('#f0dcb8'), strap = hex('#4c3830'), hoof = hex('#3c2e2c'), beak = hex('#2c2630'), tail = hex('#ead8b8')
    const shank = (q: Pixels, at: Pt[], t: number) => { tube(q, at, 5, 2.4, lit(coat, t)); const [x, y] = at[at.length - 1]; q.rect(x - 1.5, y - 1, 3, 3, hoof) }
    const plume = (q: Pixels, at: Pt[]) => { for (const k of [-2, 2, 0]) tube(q, at.map(([x, y], i) => [x + k * (i < 3 ? i * 0.6 : 1), y - Math.abs(k) * (i ? 1 : 0)] as Pt), 4, k ? 2 : 1.4, k ? lit(tail, k < 0 ? 0.92 : 0.76) : tail) }
    const head = (q: Pixels, x: number, y: number) => {
      q.poly([[x + 3, y - 2], [x + 19, y + 1], [x + 3, y + 2.5]], beak); q.line(x + 4, y + 1, x + 13, y + 1, hex('#6a5c58'))
      q.ellipse(x, y, 4.6, 3.6, (_, v) => (v < y - 1 ? WHITE : cream)); q.line(x - 5, y - 2, x + 3, y - 1, beak); q.line(x - 8, y - 1, x - 4, y - 2, beak); q.rect(x + 1, y - 1, 2, 2, INK); q.set(x + 1, y - 1, hex('#ffd76a'))
    }
    if (view === 'side') {
      before(p, q => sail(q, [[61, 39 + d], [72, 24 - b * 2], [75, 6 + (1 - b) * 4]], [-0.2, 1], [-0.9, 0.3], 14, lit(wing, 0.78), lit(edge, 0.85)))
      before(p, q => { shank(q, [[42, 48 + d], [36 + s, 57], [39 - s * 2, 66], [34 - s * 3, 72]], 0.74); shank(q, [[62, 47 + d], [69 + s, 51], [67 + s * 2, 59]], 0.74) })
      before(p, q => plume(q, [[39, 43 + d], [30, 46 + d], [23, 54 - s], [20 - s * 2, 64]]))
      before(p, q => { tube(q, [[63, 42 + d], [72, 39 + d], [75, 31 + d], [82, 26 + d]], 10, 4.4, cream); head(q, 85, 25 + d) })
      before(p, q => { q.poly([[38, 40 + d], [46, 37 + d], [62, 36 + d], [68, 41 + d], [67, 47 + d], [60, 51 + d], [48, 49 + d], [39, 51 + d]], ball(coat, 52, 44 + d, 16, 8)) })
      before(p, q => { shank(q, [[44, 47 + d], [41 - s, 57], [46 + s * 2, 66], [42 + s * 3, 74]], 1); shank(q, [[62, 48 + d], [71 - s, 54], [68 - s * 2, 63]], 1) })
      p.line(64, 37 + d, 67, 48 + d, strap, 2); p.line(50, 38 + d, 51, 49 + d, strap, 2); p.line(51, 46 + d, 66, 45 + d, strap)
      before(p, q => sail(q, [[60, 41 + d], [48, 25 - b * 3], [30, 12 + (1 - b) * 4], [8, 7 + (1 - b) * 8]], [-0.4, 1], [-0.75, 0.6], 15, wing, edge)); return
    }
    const back = view === 'back'
    const body = (q: Pixels) => {
      const high = (o: Pixels) => sail(o, [[52, 40 + d], [44, 24 - b], [30, 13 + (1 - b) * 2], [7, 4 + (1 - b) * 4]], [-0.9, 0.9], [-0.7, 0.55], 15, back ? lit(wing, 1.15) : wing, edge)
      const low = (o: Pixels) => sail(o, [[61, 42 + d], [76, 41 - b * 2], [92, 49 - b * 4], [106, 62 - b * 6]], [-0.25, 1], [0.15, 1], 13, back ? lit(wing, 1.15) : wing, edge)
      const neck = (o: Pixels) => { tube(o, [[59, 44 + d], [65, 37 + d], [70, 34 + d], [75, 27 + d]], 9.5, 4.2, cream); head(o, 78, 25 + d) }
      if (back) before(q, neck); else { before(q, high); before(q, low) }
      if (!back) before(q, o => plume(o, [[46, 52 + d], [41, 58], [38, 66], [36 - s, 73]]))
      before(q, o => shank(o, [[53, 52 + d], [56 + s, 60], [54 - s, 67], [56 - s * 2, 73]], 0.78))
      if (!back) before(q, o => shank(o, [[61, 48 + d], [70 + s, 49 + d], [70 + s, 56 + d]], 0.8))
      before(q, o => o.poly([[52, 40 + d], [60, 38 + d], [65, 43 + d], [63, 50 + d], [55, 55 + d], [47, 58 + d], [43, 54 + d], [45, 48 + d]], ball(coat, 54, 47 + d, 12, 11)))
      before(q, o => shank(o, [[48, 54 + d], [46 - s, 62], [50 + s, 68], [47 + s * 2, 75]], 1))
      if (!back) { before(q, o => shank(o, [[60, 50 + d], [67 - s, 54 + d], [65 - s, 62 + d]], 1)); before(q, neck) }
      q.line(56, 39 + d, 65, 46 + d, strap, 2); q.line(48, 45 + d, 57, 54 + d, strap, 2)
      if (!back) return
      before(q, high); before(q, low); before(q, o => plume(o, [[47, 51 + d], [43, 58], [41, 66], [39 - s, 74]]))
    }
    if (back) turned(p, body); else body(p)
  } },

  /** Something out of the deep that should have stayed there: a shaggy hump with pale fur on it, a long rough muzzle that falls open on rows of little teeth, pink eyes, horns that curl, and thick dark tentacles to walk on, frayed at the ends. */
  chasmSkulker: { w: 108, h: 80, body: 38, paint(p, view, step) {
    const s = legs(step), d = sink(step), cx = 54
    const fur = hex('#6c5c64'), pale = hex('#b9aeaa'), deep = hex('#352e42'), arm = hex('#2f4764'), horn = hex('#8a8894'), maw = hex('#7c2c44'), gum = hex('#c0607a'), tooth = hex('#efe4cc'), sucker = hex('#8fb0b8')
    /** A tentacle to stand on: thick at the root, and frayed into thin ends that trail along the ground. */
    const foot = (q: Pixels, at: Pt[], wide: number, t: number, dir: number) => {
      const [x, y] = at[at.length - 1]
      for (const [u, v, h] of [[11, 1, -3], [7, -6, -7], [-7, 1, -2]]) tube(q, [[x, y - 5], [x + dir * u * 0.6, y - 1 + h * 0.3], [x + dir * u, y + v]], 3.6, 1, lit(arm, t * (v < 0 ? 0.8 : 1)))
      tube(q, at, wide, 4, lit(arm, t)); const c = curve(at)
      for (let i = Math.floor(c.length * 0.3); i < c.length - 6; i += 8) { const w = wide + (4 - wide) * (i / c.length); q.rect(c[i][0] + dir * w * 0.2 - 1, c[i][1], 2, 2, lit(sucker, t * 0.9)) }
      for (const k of [0.45, 0.7]) { const [u, v] = c[Math.floor(c.length * k)]; spike(q, [u + dir * 3, v], [u + dir * 9, v + 6], 3, lit(arm, t * 0.75)) }
    }
    const whip = (q: Pixels, at: Pt[], t: number, wide = 5) => tube(q, at, wide, 1, lit(arm, t))
    const curl = (q: Pixels, at: Pt[], t = 1) => tube(q, at, 6, 1.2, lit(horn, t), k => (Math.floor(k * 9) % 2 ? lit(horn, t) : lit(horn, t * 0.84)))
    /** Shag: locks laid in rows over a round hump, pale where the light falls. */
    const shag = (q: Pixels, x0: number, y0: number, rx: number, ry: number, lean: number) => {
      q.ellipse(x0, y0, rx, ry, (_, y) => (y < y0 - ry * 0.75 ? fur : deep))
      for (let r = 0; r < 7; r++) { const v = -0.96 + r * 0.25, half = Math.sqrt(1 - v * v) * rx + 1, n = Math.max(3, Math.round(half / 2.3)); for (let i = 0; i <= n; i++) {
        const u = (i / n) * 2 - 1, x = x0 + u * half, y = y0 + v * ry, h = (i * 7 + r * 5) % 4, t = u * 0.5 + v * 0.9
        spike(q, [x, y], [x + u * 4 + lean * 4, y + 7 + h], 5, t < -0.5 ? [pale, lit(pale, 1.4), pale, fur][h] : t < 0 ? [fur, pale, fur, lit(fur, 0.75)][h] : h % 2 ? lit(fur, 0.7) : lit(fur, 0.9))
      } }
    }
    if (view === 'side') {
      before(p, q => { whip(q, [[36, 42 + d], [22, 34], [14, 22 + s], [20, 10 + s * 2]], 0.8, 7); whip(q, [[34, 48 + d], [18, 46], [9, 54 - s], [4, 46 - s * 2]], 0.9, 6) })
      before(p, q => { foot(q, [[40, 46 + d], [30 - s, 56], [36 - s * 3, 67], [33 - s * 4, 76 - (s < 0 ? 2 : 0)]], 13, 0.7, 1); foot(q, [[64, 46 + d], [72 + s, 56], [66 + s * 3, 67], [70 + s * 4, 76 - (s > 0 ? 2 : 0)]], 12, 0.7, 1) })
      before(p, q => shag(q, 46, 36 + d, 23, 17, -0.6))
      before(p, q => foot(q, [[36, 44 + d], [22 + s, 54], [25 + s * 3, 66], [18 + s * 4, 76 - (s > 0 ? 2 : 0)]], 14, 1, 1)); before(p, q => foot(q, [[56, 44 + d], [61 - s, 57], [53 - s * 3, 67], [56 - s * 4, 77 - (s < 0 ? 2 : 0)]], 13, 1.1, 1))
      const x = 74, y = 32 + d, g = s ? 2 : 0
      before(p, q => { curl(q, [[x - 1, y - 8], [x + 3, y - 18], [x - 3, y - 27]], 0.75) })
      // The lower jaw hangs well down; the tongue and the teeth show between.
      before(p, q => { q.poly([[x - 6, y + 2], [x + 16, y + 8], [x + 9, y + 23 + g], [x + 2, y + 21 + g], [x - 7, y + 10]], maw); q.poly([[x - 1, y + 9], [x + 8, y + 12], [x + 6, y + 19 + g], [x + 1, y + 16 + g]], gum) })
      before(p, q => { q.poly([[x - 11, y + 4], [x - 4, y + 7], [x + 3, y + 19 + g], [x + 13, y + 22 + g], [x + 9, y + 27 + g], [x, y + 25 + g], [x - 8, y + 16]], fur); for (const [u, v] of [[-3, 10], [-1, 14], [2, 18], [6, 20], [10, 21]]) q.rect(x + u, y + v + g - 1, 1, 3, tooth); spike(q, [x + 1, y + 24 + g], [x - 3, y + 30 + g], 3, deep); spike(q, [x + 6, y + 25 + g], [x + 4, y + 31 + g], 3, fur) })
      before(p, q => {
        q.poly([[x - 12, y - 4], [x - 5, y - 11], [x + 5, y - 10], [x + 20, y - 2], [x + 24, y + 4], [x + 22, y + 10], [x + 14, y + 10], [x - 1, y + 6], [x - 11, y + 7]], (u, v) => (v < y - 4 || (u > x + 17 && v < y + 5) ? pale : rough(u, v) ? deep : rough(u + 2, v + 1, 11) ? pale : fur))
        for (const u of [2, 6, 10, 14, 18]) q.rect(x + u, y + 7 + u * 0.15, 1, 3, tooth); q.rect(x + 20, y + 1, 2, 2, deep); q.line(x + 1, y - 5, x + 10, y - 1, deep, 2)
        for (const [u, v] of [[-10, 5], [-6, 7]]) spike(q, [x + u, y + v], [x + u - 5, y + v + 7], 4, fur)
      })
      before(p, q => { curl(q, [[x - 7, y - 7], [x - 10, y - 18], [x - 18, y - 24], [x - 17, y - 29]]); whip(q, [[x + 19, y + 7], [x + 25, y + 11], [x + 24, y + 18 + s]], 1.2, 2) })
      p.rect(x + 3, y - 2, 4, 3, INK); return
    }
    const back = view === 'back', m = back ? -1 : 1, X = (u: number) => cx + m * u
    before(p, q => { whip(q, [[X(20), 40 + d], [X(36), 30], [X(44), 18 + s], [X(38), 7 + s * 2]], 0.8, 7); whip(q, [[X(-16), 36 + d], [X(-32), 30], [X(-42), 34 - s], [X(-47), 24 - s * 2]], 0.8, 6) })
    before(p, q => { foot(q, [[X(-16), 42 + d], [X(-33), 44], [X(-33), 60], [X(-39), 73 - (s > 0 ? 2 : 0)]], 12, 0.72, -m); foot(q, [[X(16), 42 + d], [X(33), 44], [X(33), 60], [X(40), 73 - (s < 0 ? 2 : 0)]], 12, 0.72, m) })
    if (back) before(p, q => { curl(q, [[X(-9), 24 + d], [X(-15), 13 + d], [X(-10), 4 + d]], 0.85); curl(q, [[X(8), 24 + d], [X(14), 13 + d], [X(22), 7 + d]], 0.85) })
    before(p, q => shag(q, cx, 38 + d, 25, 20, 0))
    before(p, q => { foot(q, [[X(-14), 46 + d], [X(-25), 54], [X(-17), 66], [X(-23), 77 - (s < 0 ? 3 : 0)]], 13, 1.05, -m); foot(q, [[X(14), 46 + d], [X(25), 54], [X(17), 66], [X(23), 77 - (s > 0 ? 3 : 0)]], 13, 1, m) })
    if (back) { before(p, q => { whip(q, [[cx, 50 + d], [cx - 5 - s, 62], [cx + 4 + s * 2, 74]], 0.9, 10) }); return }
    // The head comes low and a little to one side.
    const x = cx - 3, y = 36 + d, g = s ? 2 : 0
    before(p, q => { curl(q, [[x - 9, y - 9], [x - 16, y - 20], [x - 11, y - 31]]); curl(q, [[x + 9, y - 9], [x + 13, y - 21], [x + 22, y - 28]], 0.9); whip(q, [[x - 10, y + 2], [x - 20, y - 2], [x - 20, y - 9 + s]], 1.5, 3) })
    before(p, q => { q.poly([[x - 10, y + 6], [x + 10, y + 6], [x + 11, y + 18], [x + 6, y + 28 + g], [x - 5, y + 28 + g], [x - 10, y + 18]], fur); q.poly([[x - 8, y + 6], [x + 8, y + 6], [x + 9, y + 17], [x + 4, y + 25 + g], [x - 4, y + 25 + g], [x - 8, y + 17]], maw); q.ellipse(x, y + 19 + g, 4, 5, gum)
      for (const k of [0, 1, 2]) { q.rect(x - 8 + k, y + 14 + k * 4, 2, 2, tooth); q.rect(x + 7 - k, y + 14 + k * 4, 2, 2, tooth) } q.rect(x - 2, y + 24 + g, 1, 2, tooth); q.rect(x + 2, y + 24 + g, 1, 2, tooth); for (const u of [-7, 0, 6]) spike(q, [x + u, y + 27 + g - Math.abs(u) * 0.5], [x + u * 1.3, y + 34 + g - Math.abs(u) * 0.4], 3, deep) })
    before(p, q => {
      q.poly([[x - 15, y - 6], [x - 8, y - 12], [x + 8, y - 12], [x + 15, y - 6], [x + 14, y + 2], [x + 9, y + 11], [x + 5, y + 14], [x - 5, y + 14], [x - 9, y + 11], [x - 14, y + 2]], (u, v) => (u < x - 9 + (v % 3) || (Math.abs(u - x + 1) < 2 + (v % 2) && v > y - 2 && v < y + 8) ? pale : rough(u, v) ? deep : rough(u + 2, v + 1, 11) ? pale : fur))
      q.line(x - 13, y - 5, x - 4, y, deep, 2); q.line(x + 12, y - 5, x + 3, y, deep, 2); q.rect(x - 4, y + 9, 2, 2, deep); q.rect(x + 3, y + 9, 2, 2, deep); q.poly([[x - 13, y - 3], [x - 4, y], [x - 5, y + 4], [x - 12, y + 3]], deep); q.poly([[x + 12, y - 3], [x + 3, y], [x + 4, y + 4], [x + 11, y + 3]], deep)
      for (const u of [-7, -4, -1, 2, 5]) q.rect(x + u, y + 13, 1, u % 2 ? 3 : 2, tooth); for (const u of [-1, 1]) { spike(q, [x + u * 13, y - 1], [x + u * 19, y + 6], 5, fur); spike(q, [x + u * 11, y + 5], [x + u * 15, y + 13], 4, lit(fur, 0.75)) }
    })
    p.rect(x - 11, y - 2, 5, 3, INK); p.rect(x + 6, y - 2, 5, 3, INK)
  }, spark(p, view, step) {
    const d = sink(step), pink = hex('#ff3f78'), hot = hex('#ffc0d4')
    if (view === 'side') { p.rect(77, 30 + d, 3, 2, pink); p.set(78, 30 + d, hot) }
    if (view === 'front') for (const x of [41, 58]) { p.rect(x, 34 + d, 3, 2, pink); p.set(x + 1, 34 + d, hot) }
    for (const [x, y] of [[16, 60], [90, 20], [30, 12], [97, 46]]) { const v = y - step * 3; p.set(x + (step % 2), v, hex('#8fd0d8')); p.set(x + 3, v - 5, hex('#4f94a4')) }
  } },

  /** The demon with his chains off: orange hide cracked with fire across the chest, a crown of great dark horns, black thorns on the shoulders, rust red wings hung about him like a cloak, one fist low and one claw out. */
  obNixilisUnshackled: { w: 112, h: 98, body: 46, glow: 0.1, paint(p, view, step) {
    const s = legs(step), d = sink(step), cx = 56, back = view === 'back', b = [0, 1, 0, -1][step % 4]
    const hide = hex('#b8582c'), dusk = hex('#6e2c20'), horn = hex('#6c5068'), skin = hex('#94381f'), dark = hex('#55201c'), rib = hex('#33202c'), rim = hex('#9a8a9c'), thorn = hex('#2c2028'), fur = hex('#4c2a24'), claw = hex('#2a1c22'), eye = hex('#ffcf3a')
    /** One wing: up from the shoulder to the wrist and down again as a cloak of three panels. */
    const wing = (q: Pixels, x: number, y: number, dir: number, t: number, wide = 1) => {
      const P = (u: number, v: number): Pt => [x + dir * u * wide, y + v], k = b * 2, wrist = P(24, -27 - k), ends = [P(41 + b, 27 - k), P(29, 33), P(17, 31), P(4, 20)]
      q.poly([P(0, 0), P(10, -15 - k), wrist, P(33 + b, -14 - k), P(40 + b, 6 - k), ends[0], P(35, 21), ends[1], P(23, 21), ends[2], P(11, 17), ends[3]], (u, v) => { const a = (Math.abs(u - wrist[0]) * 2.6 + 400 - (v - wrist[1]) * 0.55) % 17; return lit(back ? mix(skin, dark, 0.45) : skin, t * (a < 5 ? 0.66 : a < 8 ? 1.2 : v < y - 12 ? 0.82 : 1)) })
      for (const e of ends.slice(0, 3)) for (const [u, v, f] of curve([wrist, [(wrist[0] + e[0]) / 2 + dir * 3 * wide, (wrist[1] + e[1]) / 2 - 3], e])) q.rect(u, v, f < 0.4 ? 2 : 1, 1, lit(rib, t * 1.2))
      tube(q, [P(0, 1), P(10, -15 - k), wrist], 6, 3, lit(rib, t * 1.25)); for (const [u, v] of curve([wrist, P(33 + b, -14 - k), P(40 + b, 6 - k), ends[0]])) q.rect(u, v, 1, 2, lit(rim, t * 0.9)); spike(q, wrist, [wrist[0] - dir * 3, wrist[1] - 6], 3, rim)
    }
    const big = (q: Pixels, at: Pt[], wide: number, t = 1) => tube(q, at, wide, 1, lit(horn, t), k => (k > 0.72 ? lit(hex('#a88c9c'), t) : lit(horn, t)))
    const leg = (q: Pixels, x: number, at: number, lift: number, t: number, dir: number) => {
      const f = 95 - lift, c = lit(fur, t); tube(q, [[x, 62 + d], [x + dir * 4, 72], [at - dir * 3, 83], [at, f - 2]], 17, 6, c)
      for (let i = 0; i < 9; i++) { const u = x - 6 + ((i * 5) % 13), v = 64 + i * 1.9; spike(q, [u, v], [u + dir * 2, v + 8], 4, i % 2 ? lit(fur, t * 1.3) : lit(thorn, t * 1.2)) }
      for (const v of [66, 72, 78]) spike(q, [x + dir * (7 - (v - 66) * 0.25), v], [x + dir * 13, v - 2], 4, lit(thorn, t * 1.3))
      for (const u of [-1, 0, 1]) { tube(q, [[at, f - 3], [at + u * 5, f]], 4, 3, lit(hide, t * 0.7)); spike(q, [at + u * 5, f - 1], [at + u * 7 + (view === 'side' ? 3 : 0), f + 1], 3, lit(rim, t)) }
    }
    const thorns = (q: Pixels, x: number, y: number, dir: number) => { for (const [u, v, l] of [[-4, 0, 7], [0, -2, 9], [4, 0, 8], [7, 4, 7]]) spike(q, [x + dir * u, y + v], [x + dir * (u + l * 0.65), y + v - l], 4, thorn) }
    const talons = (q: Pixels, x: number, y: number, dir: number, t: number) => { q.ellipse(x, y, 5, 4.4, lit(hide, t)); for (const [u, v] of [[6, 2], [5, 7], [0, 8], [-4, 6]]) { q.line(x + dir * u * 0.5, y + v * 0.4, x + dir * u, y + v * 0.8, lit(hide, t * 0.9), 2); spike(q, [x + dir * u, y + v * 0.8], [x + dir * (u + 1), y + v + 4], 3, claw) } }
    if (view === 'side') {
      before(p, q => wing(q, 48, 44 + d, -1, 0.62, 0.72)); before(p, q => leg(q, 53, 54 - s * 9, s < 0 ? 3 : 0, 0.75, -1))
      before(p, q => { tube(q, [[60, 42 + d], [70, 50 + d], [82, 46 + d - s]], 9, 7, lit(hide, 0.75)); talons(q, 85, 46 + d - s, 1, 0.8) })
      before(p, q => leg(q, 54, 55 + s * 9, s > 0 ? 3 : 0, 1, -1))
      before(p, q => { q.poly([[43, 36 + d], [52, 31 + d], [64, 33 + d], [69, 42 + d], [65, 53 + d], [62, 66 + d], [47, 67 + d], [44, 52 + d]], ball(hide, 57, 48 + d, 15, 20)); q.poly([[46, 60 + d], [63, 60 + d], [65, 70 + d], [60, 67 + d], [56, 73 + d], [51, 68 + d], [46, 72 + d]], fur) })
      const x = 64, y = 28 + d
      before(p, q => { big(q, [[x + 2, y - 5], [x + 9, y - 12], [x + 8, y - 21]], 6, 0.8); big(q, [[x - 2, y - 6], [x + 2, y - 13], [x, y - 20]], 5, 0.9) })
      before(p, q => { q.poly([[x - 9, y + 9], [x - 9, y - 3], [x - 4, y - 8], [x + 4, y - 8], [x + 8, y - 4], [x + 10, y], [x + 15, y + 6], [x + 10, y + 7], [x + 11, y + 13], [x + 12, y + 18], [x + 5, y + 17], [x - 4, y + 11]], (u, v) => (u < x - 4 ? dusk : v < y - 3 ? lit(hide, 1.15) : hide)); q.poly([[x + 1, y + 8], [x + 11, y + 7], [x + 11, y + 14], [x + 4, y + 13]], INK); q.rect(x + 9, y + 7, 1, 3, WHITE); q.rect(x + 5, y + 8, 1, 2, WHITE); q.rect(x + 9, y + 12, 1, 2, WHITE); q.rect(x + 6, y + 11, 1, 2, WHITE); q.set(x + 12, y + 5, INK); q.line(x + 2, y - 3, x + 9, y - 1, thorn, 2); q.rect(x + 5, y, 3, 2, eye); for (const [u, v] of [[9, 17], [5, 16], [0, 13]]) spike(q, [x + u, y + v], [x + u - 1, y + v + 7], 5, thorn); spike(q, [x - 3, y + 3], [x - 11, y], 5, lit(hide, 1.2)) })
      before(p, q => { q.poly([[x - 7, y - 2], [x - 6, y - 9], [x + 3, y - 10], [x + 9, y - 3], [x + 2, y - 4]], horn); big(q, [[x, y - 6], [x - 10, y - 9], [x - 14, y - 16], [x - 8, y - 26]], 7.5); big(q, [[x - 5, y - 2], [x - 13, y - 1], [x - 19, y - 6], [x - 20, y - 13]], 5.5, 0.88) })
      p.line(x + 1, y - 3, x + 9, y, thorn, 2); p.rect(x + 5, y + 1, 4, 2, eye); p.rect(x + 8, y + 2, 1, 1, INK); before(p, q => wing(q, 46, 46 + d, -1, 1, 0.95)); before(p, q => thorns(q, 50, 37 + d, -1))
      before(p, q => { tube(q, [[53, 42 + d], [50 - s, 54 + d], [58 - s * 3, 64 + d]], 12, 8, hide); q.ellipse(59 - s * 3, 66 + d, 5, 4.8, ball(hide, 59 - s * 3, 66 + d, 5, 5)); q.line(57 - s * 3, 67 + d, 62 - s * 3, 67 + d, dusk) }); return
    }
    const m = back ? -1 : 1, X = (u: number) => cx + m * u
    if (!back) { before(p, q => wing(q, cx - 12, 46 + d, -1, 1)); before(p, q => wing(q, cx + 12, 46 + d, 1, 0.9)) }
    before(p, q => leg(q, cx - 8, cx - 12, s > 0 ? 4 : 0, 1, -1)); before(p, q => leg(q, cx + 8, cx + 12, s < 0 ? 4 : 0, 0.85, 1))
    const fist = (q: Pixels) => { const y = 65 + d + s * 2; tube(q, [[X(-15), 42 + d], [X(-22), 53 + d], [X(-20), y - 2]], 12, 8, hide); q.ellipse(X(-20), y, 5.4, 5, ball(hide, X(-20), y, 5, 5)); for (const u of [-3, 0, 3]) q.rect(X(-20) + u, y + 1, 1, 3, dusk) }
    const grab = (q: Pixels) => { const y = 55 + d - s * 2; tube(q, [[X(15), 42 + d], [X(25), 49 + d], [X(28), y - 2]], 12, 8, lit(hide, 0.92)); talons(q, X(28), y, m, 1) }
    if (back) { before(p, fist); before(p, grab) }
    before(p, q => {
      q.poly([[cx - 17, 41 + d], [cx - 8, 36 + d], [cx + 8, 36 + d], [cx + 17, 41 + d], [cx + 14, 52 + d], [cx + 10, 66 + d], [cx - 10, 66 + d], [cx - 14, 52 + d]], back ? ball(dusk, cx, 48 + d, 17, 20) : ball(hide, cx, 48 + d, 17, 20))
      if (!back) { q.line(cx - 12, 49 + d, cx - 2, 51 + d, dusk); q.line(cx + 2, 51 + d, cx + 12, 49 + d, dusk); q.line(cx - 7, 57 + d, cx + 7, 57 + d, dusk); q.line(cx, 42 + d, cx, 62 + d, dusk) }
      q.poly([[cx - 11, 62 + d], [cx + 11, 62 + d], [cx + 13, 74 + d], [cx + 7, 69 + d], [cx + 3, 77 + d], [cx - 2, 70 + d], [cx - 7, 76 + d], [cx - 13, 71 + d]], fur)
    })
    if (back) { before(p, q => wing(q, cx - 7, 46 + d, -1, 1)); before(p, q => wing(q, cx + 7, 46 + d, 1, 0.9)); for (const v of [40, 46, 52, 58]) before(p, q => spike(q, [cx, v + 4 + d], [cx, v - 3 + d], 5, thorn)) }
    before(p, q => { thorns(q, cx - 16, 39 + d, -1); thorns(q, cx + 16, 39 + d, 1) })
    if (!back) { before(p, fist); before(p, grab) }
    const x = cx - m * 2, y = 29 + d
    const crown = (q: Pixels) => { for (const u of [-1, 1]) { const t = u < 0 ? 1.1 : 0.9; big(q, [[x + u * 7, y - 5], [x + u * 14, y - 7], [x + u * 18, y - 15], [x + u * 12, y - 26]], 7.5, t); big(q, [[x + u * 8, y - 1], [x + u * 15, y], [x + u * 21, y - 4], [x + u * 23, y - 11]], 5.5, t * 0.92) } }
    const brow = (q: Pixels) => { q.poly([[x - 9, y - 3], [x - 8, y - 8], [x, y - 10], [x + 8, y - 8], [x + 9, y - 3], [x + 4, y - 4], [x, y - 1], [x - 4, y - 4]], horn); for (const u of [1, -1]) { big(q, [[x + u * 5, y - 7], [x + u * 9, y - 13], [x + u * 8, y - 22]], 5.5, u < 0 ? 1.05 : 0.88); big(q, [[x + u * 1.5, y - 7], [x + u * 3, y - 12], [x + u * 2.5, y - 18]], 4, u < 0 ? 1.15 : 0.95) } }
    if (back) { before(p, q => q.ellipse(x, y + 2, 8.5, 9.5, ball(horn, x, y + 2, 9, 10))); before(p, crown); before(p, brow); return }
    before(p, crown)
    before(p, q => {
      for (const u of [-1, 1]) spike(q, [x + u * 8, y + 2], [x + u * 15, y + 1], 5, u < 0 ? hide : dusk)
      for (const u of [-7, 7, -3, 3, 0]) spike(q, [x + u, y + 12 - Math.abs(u) * 0.6], [x + u * 1.3, y + 22 - Math.abs(u) * 0.8], 5, thorn)
      q.poly([[x - 9, y - 6], [x + 9, y - 6], [x + 9, y + 3], [x + 6, y + 10], [x + 2, y + 15], [x - 2, y + 15], [x - 6, y + 10], [x - 9, y + 3]], (u, v) => (u > x + 5 || v > y + 12 ? dusk : u < x - 6 ? lit(hide, 1.25) : hide))
      q.poly([[x - 6, y + 6], [x + 6, y + 6], [x + 4, y + 12], [x - 4, y + 12]], INK); q.rect(x - 2, y + 9, 4, 2, hex('#8c2420')); for (const u of [-5, 4]) q.rect(x + u, y + 6, 1, 3, WHITE); for (const u of [-3, 2]) q.rect(x + u, y + 10, 1, 2, WHITE); for (const u of [-2, 1]) q.rect(x + u, y + 6, 1, 1, WHITE)
      q.poly([[x - 1, y - 2], [x + 1, y - 2], [x + 3, y + 4], [x - 3, y + 4]], lit(hide, 1.2)); q.rect(x - 2, y + 4, 1, 1, INK); q.rect(x + 1, y + 4, 1, 1, INK)
      q.rect(x - 7, y, 5, 3, eye); q.rect(x + 2, y, 5, 3, eye); q.rect(x - 4, y + 1, 1, 2, INK); q.rect(x + 3, y + 1, 1, 2, INK); q.line(x - 9, y - 3, x - 2, y + 1, thorn, 2); q.line(x + 8, y - 3, x + 1, y + 1, thorn, 2)
    }); before(p, brow)
  }, spark(p, view, step) {
    const d = sink(step), hot = step % 2 ? hex('#ffd95a') : hex('#ffc23a'), glow = hex('#ff8420'), core = hex('#fff3b0')
    const crack = (at: Pt[], bright = true) => at.slice(1).forEach((e, i) => { const a = at[i]; p.line(a[0], a[1] + d + 1, e[0], e[1] + d + 1, glow); p.line(a[0], a[1] + d, e[0], e[1] + d, bright ? hot : glow) })
    if (view === 'front') { crack([[48, 46], [50, 49], [49, 53], [53, 59], [55, 64]]); crack([[49, 53], [55, 55], [62, 52], [68, 50]]); crack([[60, 46], [61, 50]]); crack([[62, 53], [60, 59], [55, 64]]); crack([[62, 72], [64, 77], [66, 84]], false); p.rect(49, 52 + d, 2, 2, core); p.rect(54, 63 + d, 2, 2, core) }
    if (view === 'side') { crack([[61, 42], [63, 47], [62, 53], [60, 59]]); crack([[62, 52], [66, 50]]); p.rect(62, 51 + d, 2, 2, core); crack([[57, 72], [58, 79]], false) }
  } },

  /** The goblin at the front of the charge, bellowing: a helmet and coat of ragged plates like bark, a great green bulb of a nose over an open mouth, a great axe of two stone blades shaken in one fist, and his rabble running beside him with their beaks and knives. */
  goblinRabblemaster: { w: 104, h: 74, body: 37, paint(p, view, step) {
    const s = legs(step), d = sink(step), back = view === 'back', m = back ? -1 : 1, foot = 72
    const skin = hex('#a8a24a'), nose = hex('#c9c267'), bark = hex('#6a5654'), edge = hex('#a8948c'), dark = hex('#3c3036'), hose = hex('#a8803a'), boot = hex('#57463c'), steel = hex('#a8b0b4'), stone = hex('#9c9a98'), glove = hex('#4c5470'), lip = hex('#7c2424'), tooth = hex('#f2e6c0'), strap = hex('#2e2630'), yolk = hex('#ffd84a')
    /** Ragged slabs in a row, each with a worn bright edge. */
    const slabs = (q: Pixels, x0: number, x1: number, y: number, tall: number, n: number, t = 1) => {
      const w = (x1 - x0) / n
      for (let i = 0; i < n; i++) before(q, o => {
        const k = (i * 2) % n, a = x0 + (n % 2 ? k : i) * w, j = (k * 5 + Math.round(y)) % 3, lean = (j - 1) * 2, c = lit([bark, hex('#7f6862'), hex('#5a4a52')][j], t)
        q.rect(a, y, w, 2, lit(dark, t)); o.poly([[a - 0.5, y + (j === 1 ? 1 : 0)], [a + w, y - (j === 2 ? 1 : 0)], [a + w + 0.5, y + tall - 3 + j], [a + w * 0.5 + lean, y + tall + 2 + j], [a, y + tall - 2]], (u, v) => (v < y + 2 || u < a + 1 ? lit(edge, t) : v > y + tall - 2 ? lit(c, 0.78) : c))
      })
    }
    /** One of the rabble: a bald head with a beak of a nose, a rag of a coat, a knife. */
    const mate = (q: Pixels, x: number, f: number, dir: number, kind: number, run: number, look: BeastLook) => {
      const c = kind ? hex('#a08c58') : hex('#8f9a48'), y = f - 11 + (run ? 1 : 0), coat = kind ? hex('#5a4a44') : hex('#4e4a52')
      q.line(x - 2, y + 3, x - 2 - run * 3, f - (run > 0 ? 2 : 0), c, 2); q.line(x + 2, y + 3, x + 2 + run * 3, f - (run < 0 ? 2 : 0), lit(c, 0.8), 2)
      q.poly([[x - 4, y - 5], [x + 5, y - 5], [x + 6, y + 4], [x + 3, y + 3], [x + 1, y + 6], [x - 2, y + 3], [x - 5, y + 5]], (u, v) => (rough(u, v, 7) ? lit(coat, 1.35) : coat))
      const hx = x + dir * 6, hy = y - 2 - run; q.line(x + dir * 3, y - 3, hx, hy, c, 2); q.line(hx + dir, hy - 1, hx + dir * 7, hy - 7, steel, 2); q.rect(hx, hy - 1, 2, 3, hex('#7a5230'))
      for (const u of look === 'side' ? [-dir] : [-1, 1]) spike(q, [x + u * 4, y - 11], [x + u * 10, y - 15], 4, lit(c, 0.9))
      q.ellipse(x + 0.5, y - 11, 6, 6, ball(c, x, y - 11, 6, 6)); if (look === 'back') return
      const n = look === 'side' ? dir * 4 : dir; q.rect(x - 1, y - 7, 5, 2, lip); q.poly([[x + n - 2, y - 12], [x + n + 3, y - 12], [x + n + (look === 'side' ? dir * 6 : 1), y - 4]], lit(c, 1.3)); if (look === 'side') q.rect(x + dir * 2, y - 13, 2, 2, yolk); else { q.rect(x - 4, y - 13, 2, 2, yolk); q.rect(x + 4, y - 13, 2, 2, yolk); q.set(x - 3, y - 12, INK); q.set(x + 4, y - 12, INK) }
    }
    const leg = (q: Pixels, at: Pt[], t: number, toe: number) => { const [x, y] = at[2]; tube(q, [at[0], at[1], [x, y - 5]], 9, 7, lit(hose, t), k => (Math.floor(k * 7) % 3 === 1 ? lit(hose, t * 0.68) : null)); q.poly([[x - 4, y - 5], [x + 4, y - 5], [x + 5 + Math.max(0, toe), y + 1], [x - 5 + Math.min(0, toe), y + 1]], lit(boot, t)); q.rect(x - 4, y - 6, 8, 2, lit(edge, t * 0.8)); q.rect(x - 4, y - 2, 8, 1, lit(dark, t)) }
    /** Two rounded blades of pale stone on a thick black haft, which leans in over his head. */
    const axe = (q: Pixels, x: number, y: number, dir: number, lean: number) => {
      const u = x - dir * (4 - lean), v = y - 13
      for (const k of [-1, 1]) q.poly([[u, v - 2], [u + k * 6, v - 6], [u + k * 11, v - 3], [u + k * 13, v + 2], [u + k * 11, v + 6], [u + k * 5, v + 5], [u, v + 3]], (i, j) => (Math.abs(i - u) > 9.5 || j < v - 3 ? lit(stone, 1.45) : rough(i, j, 13) ? lit(stone, 0.75) : k * dir > 0 ? stone : lit(stone, 0.86)))
      tube(q, [[x + dir * 2, y + 7], [u - dir, v - 4]], 4, 5, hex('#3a2f38')); q.line(u - 3, v + 2, u + 3, v, hex('#7a5c40'))
    }
    const hand = (q: Pixels, x: number, y: number, f: RGB) => { q.ellipse(x, y, 4.6, 4.4, ball(f, x, y, 4.6, 4.4)); for (const v of [-2, 0, 2]) q.rect(x - 2, y + v, 5, 1, v === 0 ? lit(f, 0.7) : f) }
    const pad = (q: Pixels, x: number, y: number, dir: number, t: number) => { for (const [u, v, l, a] of [[0, 4, 9, 0.5], [1, 1, 10, 0.05], [0, -2, 9, -0.5]]) spike(q, [x + dir * u, y + v], [x + dir * (u + l * Math.cos(a)), y + v + l * Math.sin(a)], 7, lit(v === 1 ? edge : bark, t)); q.ellipse(x, y, 5.5, 5.5, (i, j) => (j < y - 2 ? lit(edge, t) : rough(j, i) ? lit(dark, t * 1.5) : lit(bark, t))) }
    if (view === 'side') {
      const x0 = 50
      before(p, q => mate(q, 84, 68, 1, 0, -s, 'side')); before(p, q => mate(q, 15, 70, 1, 1, s, 'side'))
      before(p, q => { axe(q, x0 + 20, 23 + d - s, 1, s * 0.8); tube(q, [[x0 + 2, 42 + d], [x0 + 13, 39 + d], [x0 + 20, 26 + d - s]], 8, 7, lit(bark, 0.85)); hand(q, x0 + 20, 23 + d - s, skin) })
      before(p, q => leg(q, [[x0 - 1, 55 + d], [x0 + 2 - s * 5, 62], [x0 - 2 - s * 10, foot - 1 - (s < 0 ? 3 : 0)]], 0.75, 3)); before(p, q => leg(q, [[x0, 55 + d], [x0 + 4 + s * 5, 62], [x0 + 1 + s * 10, foot - 1 - (s > 0 ? 3 : 0)]], 1, 3))
      before(p, q => { slabs(q, x0 - 11, x0 + 9, 51 + d, 9, 3, 0.9); slabs(q, x0 - 10, x0 + 9, 44 + d, 6, 3); slabs(q, x0 - 9, x0 + 9, 37 + d, 7, 2, 1.1); q.rect(x0 - 10, 51 + d, 19, 2, strap); q.rect(x0 + 4, 50 + d, 3, 4, steel); spike(q, [x0 - 9, 42 + d], [x0 - 16, 37 + d], 6, bark); spike(q, [x0 - 9, 49 + d], [x0 - 16, 46 + d], 6, edge) })
      const x = x0 + 6, y = 31 + d
      before(p, q => {
        q.ellipse(x, y, 10, 9.5, ball(skin, x, y, 10, 9.5)); q.poly([[x + 2, y + 3], [x + 12, y + 3], [x + 10, y + 11], [x + 3, y + 10]], lip); q.poly([[x - 2, y + 7], [x + 3, y + 10], [x + 11, y + 10], [x + 10, y + 13], [x + 1, y + 13]], skin); q.rect(x + 5, y + 3, 1, 3, tooth); q.rect(x + 8, y + 3, 1, 2, tooth); q.rect(x + 7, y + 9, 1, 2, tooth); q.rect(x + 10, y + 9, 1, 2, tooth)
        q.ellipse(x + 11, y + 1, 5.4, 4.8, ball(nose, x + 11, y + 1, 5.4, 4.8)); q.rect(x + 4, y - 3, 4, 3, yolk); q.rect(x + 6, y - 2, 2, 2, INK)
      })
      before(p, q => { q.poly([[x - 11, y + 4], [x - 12, y - 4], [x - 7, y - 11], [x + 1, y - 13], [x + 8, y - 9], [x + 12, y - 3], [x + 3, y - 4], [x - 3, y - 1], [x - 5, y + 6]], bark); slabs(q, x - 11, x + 10, y - 7, 4, 3); slabs(q, x - 8, x + 5, y - 13, 6, 2, 1.1); spike(q, [x - 3, y - 11], [x - 7, y - 16], 5, edge) })
      before(p, q => { spike(q, [x - 5, y], [x - 17, y - 9 + s], 8, nose); spike(q, [x - 6, y], [x - 14, y - 6 + s], 4, hex('#a86a3c')) })
      before(p, q => { const hx = x0 + 15 + s * 2, hy = 51 + d; tube(q, [[x0 - 2, 43 + d], [x0 + 3, 51 + d], [hx - 3, hy]], 8, 7, glove); hand(q, hx, hy, hex('#a8683c')) }); before(p, q => pad(q, x0 - 3, 41 + d, -1, 1)); return
    }
    const cx = 50, X = (u: number) => cx + m * u
    before(p, q => mate(q, back ? 88 : 15, 71, -m, 1, s, view)); before(p, q => mate(q, back ? 16 : 87, 70, m, 0, -s, view))
    const near = (q: Pixels) => leg(q, [[X(5), 55 + d], [X(8), 62], [X(7), foot - 1 - (s < 0 ? 4 : 0)]], 1, m), far = (q: Pixels) => leg(q, [[X(-5), 55 + d], [X(-9), 62], [X(-9), foot - 1 - (s > 0 ? 4 : 0)]], 0.85, -m)
    before(p, far); before(p, near)
    const up = (q: Pixels) => { axe(q, X(25), 22 + d - s * 2, m, s * 0.8); tube(q, [[X(10), 40 + d], [X(21), 36 + d], [X(25), 26 + d - s * 2]], 8, 7, bark, k => (Math.floor(k * 8) % 2 ? edge : bark)); hand(q, X(25), 23 + d - s * 2, nose) }
    const out = (q: Pixels) => { const hy = 46 + d + s * 2; tube(q, [[X(-10), 41 + d], [X(-16), 48 + d], [X(-22), hy]], 8, 6.5, glove); hand(q, X(-24), hy, hex('#a8683c')) }
    if (back) { before(p, up); before(p, out) }
    before(p, q => {
      slabs(q, cx - 13, cx + 13, 51 + d, 10, 4, 0.9); slabs(q, cx - 11, cx + 11, 44 + d, 6, 3); slabs(q, cx - 10, cx + 10, 37 + d, 7, 3, 1.1); q.rect(cx - 12, 51 + d, 24, 2, strap)
      if (back) for (const [u, v] of [[-5, 41], [3, 43], [-2, 48]]) spike(q, [cx + u, v + d], [cx + u - 1, v - 6 + d], 5, edge); else { q.line(cx - 9, 40 + d, cx + 8, 48 + d, strap, 2); q.rect(cx - 2, 50 + d, 5, 4, steel); q.rect(cx - 1, 51 + d, 3, 2, strap) }
    })
    if (!back) { before(p, up); before(p, out) }
    before(p, q => { pad(q, X(-11), 40 + d, -m, 1); pad(q, X(11), 40 + d, m, 0.9) })
    const x = cx, y = 29 + d
    before(p, q => { for (const u of [-1, 1]) { spike(q, [x + u * 7, y], [x + u * 21, y - 11 + s * u], 9, u < 0 ? nose : skin); if (!back) spike(q, [x + u * 8, y], [x + u * 17, y - 7 + s * u], 4, hex('#a86a3c')) } })
    if (back) { before(p, q => { q.ellipse(x, y, 11, 11.5, bark); slabs(q, x - 10, x + 10, y + 3, 7, 3, 0.9); slabs(q, x - 11, x + 11, y - 4, 7, 3); slabs(q, x - 8, x + 8, y - 11, 7, 2, 1.1); spike(q, [x - 1, y - 9], [x - 3, y - 16], 6, edge) }); return }
    before(p, q => {
      q.poly([[x - 11, y - 5], [x + 11, y - 5], [x + 11, y + 3], [x + 8, y + 12], [x + 3, y + 15], [x - 3, y + 15], [x - 8, y + 12], [x - 11, y + 3]], (u, v) => (u > x + 6 ? lit(skin, 0.72) : u < x - 7 || v > y + 13 ? lit(skin, 1.2) : skin))
      q.poly([[x - 8, y + 4], [x + 8, y + 4], [x + 6, y + 12], [x + 2, y + 13], [x - 2, y + 13], [x - 6, y + 12]], lip); q.ellipse(x, y + 12, 3, 1.8, hex('#c8585a')); for (const u of [-7, -4, 4, 6]) q.rect(x + u, y + 5, 1, u % 2 ? 3 : 2, tooth); for (const u of [-5, 4]) q.rect(x + u, y + 10, 1, 2, tooth)
      for (const u of [-1, 1]) { q.rect(x + u * 6 - 2, y - 3, 4, 3, yolk); q.rect(x + u * 5 - 1, y - 2, 2, 2, INK) }
    })
    before(p, q => q.poly([[x - 2, y - 4], [x + 2, y - 4], [x + 5, y + 2], [x + 4, y + 7], [x, y + 9], [x - 4, y + 7], [x - 5, y + 2]], ball(nose, x, y + 3, 6, 7)))
    before(p, q => { q.poly([[x - 13, y - 1], [x - 12, y - 8], [x - 7, y - 13], [x, y - 15], [x + 7, y - 13], [x + 12, y - 8], [x + 13, y - 1], [x + 7, y - 4], [x, y - 2], [x - 7, y - 4]], bark); slabs(q, x - 12, x + 12, y - 8, 4, 3); slabs(q, x - 8, x + 8, y - 14, 6, 2, 1.12); spike(q, [x - 6, y - 11], [x - 9, y - 16], 5, edge); spike(q, [x + 4, y - 12], [x + 6, y - 17], 5, edge) })
  } },

  /** The mother of hornets, straight at you: two great red eyes in a gold face, a fat round belly ringed in gold, black and red that curls up under her with the sting out like a lance, long glassy wings full of veins, thin jointed legs, and her daughters round about. */
  hornetQueen: { w: 116, h: 84, body: 40, flies: true, paint(p, view, step) {
    const b = [1, -1, 1, -1][step % 4], d = [0, 1, 0, -1][step % 4], s = legs(step), back = view === 'back'
    const gold = hex('#d8a02c'), pale = hex('#f6d67a'), dark = hex('#3c2814'), red = hex('#c83c1e'), ember = hex('#f0703a'), veil = hex('#d8b468'), vein = hex('#5e4220'), shell = hex('#6a4a1c')
    /** A wing of glass: a dark front edge, a net of veins, and panes that catch the light. */
    const glass = (q: Pixels, [x, y]: Pt, [u, v]: Pt, chord: number, t: number) => {
      const n = Math.hypot(u - x, v - y), ax = (u - x) / n, ay = (v - y) / n, k = ax > 0 ? 1 : -1, bx = -ay * k, by = ax * k
      for (let i = 0; i <= n; i += 0.5) { const f = i / n, c = chord * (f < 0.75 ? 0.25 + f : 1) * (f > 0.8 ? Math.sqrt(Math.max(0, 1 - ((f - 0.8) / 0.2) ** 2)) : 1); for (let j = 0; j <= c; j += 0.5) { const edge = j < 1.3, cell = Math.abs(j - c * 0.5) < 0.5 || (i + (j > c * 0.5 ? 4 : 0) + j * 0.5) % 9 < 0.8 || j > c - 0.9; q.set(x + ax * i + bx * j, y + ay * i + by * j, lit(edge ? dark : cell ? vein : f > 0.55 && j < c * 0.5 ? lit(veil, 1.5) : veil, edge ? t : t)) } }
    }
    const leg = (q: Pixels, at: Pt[], t: number) => { tube(q, at.slice(0, 2), 4.6, 3, lit(red, t * 0.8)); tube(q, at.slice(1), 3, 1.4, lit(shell, t)); for (let i = 1; i < at.length - 1; i++) q.rect(at[i][0] - 1, at[i][1] - 1, 3, 3, lit(gold, t)) }
    /** The belly: rings about a point, gold, with black seams and a red patch. */
    const rings = (q: Pixels, x: number, y: number, r: number, cxx: number, cyy: number) => q.ellipse(x, y, r, r * 1.02, (u, v) => { const a = Math.hypot(u - cxx, (v - cyy) * 1.1), k = a % 5; const c = k < 1.5 ? dark : (Math.floor(a / 5) % 2 && u < cxx - 1) || (k > 3.6 && u > cxx) ? red : gold; return u + v < x + y - r * 0.85 && c !== dark ? pale : u + v > x + y + r * 0.8 ? lit(c, 0.62) : c })
    const swarm = (q: Pixels) => { const at: [number, number, number][] = view === 'side' ? [[12, 46, 1], [98, 66, 1], [100, 10, 1]] : back ? [[18, 56, 1], [30, 12, 1], [104, 64, -1]] : [[92, 12, -1], [101, 52, -1], [14, 67, 1]]; at.forEach(([x, y, dir], i) => wasp(q, x + Math.round(Math.cos(step * 1.57 + i * 2) * 2), y + Math.round(Math.sin(step * 1.57 + i * 2) * 2), dir, (step + i) % 2 === 0)) }
    before(p, swarm)
    if (view === 'side') {
      before(p, q => glass(q, [58, 26 + d], [88, 5 + (b + 1) * 2.5], 10, 0.72)); before(p, q => { leg(q, [[66, 38 + d], [78, 42 + d], [84, 54 - s], [92, 58 - s]], 0.7); leg(q, [[56, 38 + d], [48, 50], [34, 56 + s], [28, 70 + s]], 0.7) })
      // The belly hangs back from a thread of a waist and curls forward under her.
      before(p, q => { const c = curve([[46, 32 + d], [37, 41 + d], [39, 53 + d], [53, 58 + d]]), r = (t: number) => 5 + Math.sin(Math.min(1, t * 1.15) * Math.PI) * 7.5; for (const [x, y, t] of c) { const k = (t * 7) % 1, f = k < 0.28 ? dark : Math.floor(t * 7) % 2 ? gold : hex('#c8902a'); q.ellipse(x, y, r(t), r(t), u => (f === dark ? dark : u < x - r(t) * 0.45 ? pale : u > x + r(t) * 0.35 ? red : f)) } })
      before(p, q => q.ellipse(58, 31 + d, 12, 10, (u, v) => { const t = round(shell, 58, 31 + d, 12, 10)(u, v); return rough(u, v) && v < 34 + d ? gold : t })); before(p, q => q.poly([[62, 23 + d], [68, 25 + d], [68, 37 + d], [63, 39 + d]], gold))
      before(p, q => { const x = 76, y = 31 + d; q.poly([[x - 7, y - 6], [x, y - 9], [x + 6, y - 5], [x + 8, y + 4], [x + 5, y + 11], [x - 1, y + 9], [x - 7, y + 3]], (u) => (u > x + 4 ? pale : gold)); q.ellipse(x, y - 1, 5.4, 7, ball(red, x, y - 1, 5.4, 7)); q.ellipse(x - 1, y - 4, 2, 2.4, ember); q.set(x - 1, y - 5, WHITE); q.line(x + 4, y + 9, x + 8, y + 13, dark, 2); q.line(x + 2, y + 10, x + 3, y + 14, dark, 2) })
      before(p, q => { for (const [x, y] of curve([[80, 24 + d], [87, 17 + d], [95, 20 + d + s], [99, 28 + d + s]])) q.rect(x, y, 2, 1, dark) })
      before(p, q => { leg(q, [[67, 39 + d], [72, 50 + d], [68, 62 + s], [76, 74 + s]], 1); leg(q, [[61, 40 + d], [62, 53 + d], [52, 68 - s], [54, 81 - s]], 1) }); before(p, q => { q.poly([[52, 55 + d], [91, 50 + d], [54, 60 + d]], dark); q.line(56, 57 + d, 78, 53 + d, pale); q.ellipse(53, 58 + d, 3.5, 3.5, red) }); before(p, q => glass(q, [57, 25 + d], [10, 8 + (b + 1) * 5], 13, 1)); return
    }
    const m = back ? -1 : 1, X = (u: number) => 58 + m * u
    before(p, q => { glass(q, [X(-10), 24 + d], [X(-52), 3 + (b + 1) * 3], 14, 1); glass(q, [X(12), 29 + d], [X(54), 21 + (b + 1) * 3], 14, 0.92) })
    before(p, q => {
      leg(q, [[X(-9), 36 + d], [X(-22), 31 + d], [X(-36), 36 - s], [X(-51), 33 - s]], 0.95); leg(q, [[X(-10), 41 + d], [X(-25), 43 + d], [X(-35), 55 + s], [X(-49), 52 + s]], 0.85)
      leg(q, [[X(9), 42 + d], [X(24), 47 + d], [X(31), 61 - s], [X(45), 69 - s]], 0.85); leg(q, [[X(6), 44 + d], [X(18), 54 + d], [X(24), 70 + s], [X(34), 81 - Math.abs(s)]], 1)
    })
    const belly = (q: Pixels) => rings(q, X(-7), 60 + d, 16, back ? X(-7) : X(-3), back ? 40 + d : 63 + d)
    if (back) {
      before(p, belly); before(p, q => q.poly([[X(-5), 74 + d], [X(-1), 74 + d], [X(3), 82]], dark)); before(p, q => q.ellipse(X(0), 22 + d, 11, 9, ball(gold, X(0), 22 + d, 11, 9))); for (const u of [-1, 1]) before(p, q => { q.ellipse(X(u * 9), 21 + d, 4, 6, ball(red, X(u * 9), 21 + d, 4, 6)); for (const [x, y] of curve([[X(u * 4), 15 + d], [X(u * 9), 8 + d], [X(u * 16), 9 + d + s * u]])) q.rect(x, y, 2, 1, dark) })
      before(p, q => { q.ellipse(X(-1), 37 + d, 13, 12, (u, v) => { const f = round(shell, X(-1), 37 + d, 13, 12)(u, v); return Math.abs(v - 31 - d) < 1.5 || rough(u, v) ? gold : f }); q.line(X(-1), 27 + d, X(-1), 47 + d, dark, 2) }); return
    }
    before(p, belly)
    before(p, q => q.ellipse(55, 36 + d, 14, 12, (u, v) => { const f = round(shell, 55, 36 + d, 14, 12)(u, v); return rough(u, v) ? gold : f }))
    before(p, q => { q.poly([[54, 65 + d], [56, 60 + d], [80, 43 + d]], dark); q.line(57, 61 + d, 76, 46 + d, pale); q.ellipse(54.5, 62.5 + d, 3.6, 3.4, red) })
    const x = 60, y = 27 + d
    before(p, q => { for (const u of [-1, 1]) for (const [i, j] of curve([[x + u * 3, y - 8], [x + u * 10, y - 16], [x + u * 18, y - 11 + s], [x + u * 20, y - 4 + s]])) q.rect(i, j, 2, 1, dark) })
    before(p, q => q.poly([[x - 9, y - 9], [x + 9, y - 9], [x + 13, y - 1], [x + 9, y + 10], [x + 4, y + 15], [x - 4, y + 15], [x - 9, y + 10], [x - 13, y - 1]], (u, v) => (u < x - 7 || v < y - 7 ? pale : u > x + 7 ? hex('#a87420') : gold)))
    for (const u of [-1, 1]) before(p, q => { q.ellipse(x + u * 7.5, y - 1, 6, 8.5, ball(red, x + u * 7.5, y - 1, 6, 8.5)); q.ellipse(x + u * 7.5 - 1.5, y - 4, 2.4, 3, ember); q.rect(x + u * 7.5 - 2, y - 6, 2, 2, WHITE) })
    p.poly([[x - 2, y - 5], [x + 2, y - 5], [x + 3, y + 6], [x - 3, y + 6]], pale); p.rect(x - 1, y - 4, 2, 2, dark); p.rect(x - 4, y + 9, 8, 1, dark); before(p, q => { for (const u of [-1, 1]) { spike(q, [x + u * 4, y + 12], [x + u * 2, y + 19], 4, dark) } })
  } },
} satisfies Record<string, Beast>

type BeastLook = 'front' | 'side' | 'back'
